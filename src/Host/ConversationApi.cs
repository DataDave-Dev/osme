// SPDX-License-Identifier: LGPL-3.0-or-later
using System.Text.Json;
using Osme.Core.Access;
using Osme.Core.Documents;

namespace Osme.Host;

/// <summary>
/// The conversation of a record of any document that says it takes one: comments, internal notes
/// and attached files. Who may read and who may write is decided here, once, for every package
/// (change 0-3-3, decisions 2, 5, 6, 8, 11 and 12).
/// </summary>
public sealed class ConversationApi(
    DocumentsApi documents, DocumentStore store, Comments comments, Attachments attachments, Accounts accounts)
{
    private const string Body = "body";
    private const string Internal = "internal";
    private const string AttachmentsField = "attachments";
    private const string FileField = "file";

    /// <summary>What a comment without text nor attachments is refused with.</summary>
    public const string EmptyComment = "empty_comment";

    /// <summary>The parameter of the address that says a file waits for its comment.</summary>
    public const string Pending = "pending";

    /// <summary>What a comment is refused with when it names a file that is not one its author left waiting there.</summary>
    public const string InvalidAttachment = "invalid_attachment";

    public const string TooManyAttachments = "too_many_attachments";

    public void MapRoutes(WebApplication app)
    {
        // Seeing the record is enough to read what was said in it; commenting has its own permission.
        app.MapGet("/api/docs/{key}/{id}/comments", async (string key, string id, HttpContext context, CancellationToken cancel) =>
        {
            if (await SeenAsync(context, key, id, d => d.Comments, cancel) is not var (access, record, isFinal)) return Api.NotFound();

            var (items, hasMore) = await comments.ListAsync(access.Document, record, SeesInternal(access), cancel);
            var files = access.Document.Attachments ? await attachments.ListAsync(access.Document, record, SeesInternal(access), cancel) : [];
            var names = await accounts.NamesAsync(cancel);
            var may = MayRemove(context, access, isFinal);
            return Api.Ok(new { Items = items.Select(comment => Shown(comment, files, names, may)), HasMore = hasMore });
        });

        app.MapPost("/api/docs/{key}/{id}/comments", async (string key, string id, HttpContext context, CancellationToken cancel) =>
        {
            // Somebody else's record does not exist, also for whoever may not comment: asked before the permission.
            if (await SeenAsync(context, key, id, d => d.Comments, cancel) is not var (access, record, isFinal)) return Api.NotFound();

            var account = AccessApi.CallerOf(context).Account;
            if (!account.Can(PermissionCatalog.CommentOf(access.Document)))
                return Api.Fail(StatusCodes.Status403Forbidden, "forbidden");

            if (await AccessApi.ReadObjectAsync(context.Request, cancel) is not { } read) return AccessApi.InvalidBody();
            using (read)
            {
                List<FieldError> errors = [];
                string? text = null;
                var isInternal = false;
                List<Guid> files = [];
                if (read.RootElement.TryGetProperty(Body, out var body) && body.ValueKind != JsonValueKind.Null)
                {
                    if (body.ValueKind == JsonValueKind.String) text = body.GetString();
                    else errors.Add(new FieldError(Body, DocumentValidator.InvalidType));
                }
                if (read.RootElement.TryGetProperty(Internal, out var mark) && mark.ValueKind != JsonValueKind.Null)
                {
                    if (mark.ValueKind is JsonValueKind.True or JsonValueKind.False) isInternal = mark.GetBoolean();
                    else errors.Add(new FieldError(Internal, DocumentValidator.InvalidType));
                }
                if (read.RootElement.TryGetProperty(AttachmentsField, out var named) && named.ValueKind != JsonValueKind.Null)
                {
                    if (named.ValueKind != JsonValueKind.Array) errors.Add(new FieldError(AttachmentsField, DocumentValidator.InvalidType));
                    else
                        foreach (var item in named.EnumerateArray())
                        {
                            if (item.ValueKind == JsonValueKind.String && Guid.TryParse(item.GetString(), out var file)) files.Add(file);
                            else if (!errors.Any(e => e.Field == AttachmentsField)) errors.Add(new FieldError(AttachmentsField, InvalidAttachment));
                        }
                }
                if (errors.Count > 0) return Api.Invalid(errors);

                // An internal note is only for whoever sees every record: nothing of it is kept otherwise.
                if (isInternal && !SeesInternal(access)) return Api.Fail(StatusCodes.Status403Forbidden, "forbidden");

                // A text of spaces alone says nothing; one that says something is kept as written.
                if (string.IsNullOrWhiteSpace(text))
                {
                    if (files.Count == 0) return Api.Invalid([new FieldError(Body, EmptyComment)]);
                    text = null;
                }
                if (text?.Length > Comments.MaxLength)
                    return Api.Invalid([new FieldError(Body, DocumentValidator.TooLong, MaxLength: Comments.MaxLength)]);

                var author = new Author(account.Id, await documents.CompanyIdAsync(cancel));
                var outcome = await comments.PublishAsync(access.Document, record, access.OnlyCreatedBy, author, text, isInternal, files, cancel);
                switch (outcome.Status)
                {
                    case PublishStatus.Final: return Api.Fail(StatusCodes.Status409Conflict, "final");
                    case PublishStatus.TooManyAttachments: return Api.Fail(StatusCodes.Status409Conflict, TooManyAttachments);
                    case PublishStatus.InvalidAttachment: return Api.Invalid([new FieldError(AttachmentsField, InvalidAttachment)]);
                    case PublishStatus.NotFound: return Api.NotFound();
                }

                var tied = files.Count > 0 ? await attachments.ListAsync(access.Document, record, withInternal: true, cancel) : [];
                return Api.Ok(
                    Shown(outcome.Comment!, tied, await accounts.NamesAsync(cancel), MayRemove(context, access, isFinal)),
                    StatusCodes.Status201Created);
            }
        });

        // The files of the record itself; the ones of a comment come with the comment.
        app.MapGet("/api/docs/{key}/{id}/attachments", async (string key, string id, HttpContext context, CancellationToken cancel) =>
        {
            // With "pending=true", the ones whoever asks left waiting for a comment: nobody else is told of them.
            if (PendingOf(context) is not { } pending) return InvalidPending();
            if (await SeenAsync(context, key, id, d => d.Attachments && (!pending || d.Comments), cancel) is not var (access, record, isFinal))
                return Api.NotFound();

            var files = pending
                ? await attachments.ListPendingAsync(access.Document, record, AccessApi.CallerOf(context).Account.Id, cancel)
                : await attachments.ListAsync(access.Document, record, SeesInternal(access), cancel);
            var names = await accounts.NamesAsync(cancel);
            var may = MayRemove(context, access, isFinal);
            return Api.Ok(files.Where(file => file.CommentId is null).Select(file => Shown(file, names, may)));
        });

        // One file per request, in a form. Who it is from and whether it may be added is settled
        // before a byte of the file is read (change 0-3-3, decision 13).
        app.MapPost("/api/docs/{key}/{id}/attachments", async (string key, string id, HttpContext context, CancellationToken cancel) =>
        {
            // Whether it waits is said with "true" or "false": anything else is never taken for "no",
            // which would leave in sight of everybody a file meant for an internal note.
            if (PendingOf(context) is not { } pending) return InvalidPending();
            // A file waits for a comment: there is nothing to wait for where the document takes none.
            if (await SeenAsync(context, key, id, d => d.Attachments && (!pending || d.Comments), cancel) is not var (access, record, isFinal))
                return Api.NotFound();

            var account = AccessApi.CallerOf(context).Account;
            if (!account.Can(PermissionCatalog.CommentOf(access.Document)))
                return Api.Fail(StatusCodes.Status403Forbidden, "forbidden");
            // Known before reading: a record that takes nothing is not sent ten megabytes to refuse them.
            if (isFinal) return Api.Fail(StatusCodes.Status409Conflict, "final");
            var author = new Author(account.Id, await documents.CompanyIdAsync(cancel));

            Upload upload;
            try
            {
                upload = await Uploads.ReceiveAsync(context.Request, attachments.NewTemporaryPath, cancel);
            }
            catch (BodyTooLargeException)
            {
                return Api.Fail(StatusCodes.Status413PayloadTooLarge, "body_too_large");
            }
            if (upload.IsMalformed) return AccessApi.InvalidBody();
            if (upload.Refusal == AttachmentRules.TooLarge) return Api.Fail(StatusCodes.Status413PayloadTooLarge, AttachmentRules.TooLarge);
            if (upload.File is not { } file) return Api.Invalid([new FieldError(FileField, upload.Refusal!)]);

            var outcome = await attachments.AddAsync(access.Document, record, access.OnlyCreatedBy, author, file, pending, cancel);
            return outcome.Status switch
            {
                AttachStatus.Done => Api.Ok(
                    Shown(outcome.Attachment!, await accounts.NamesAsync(cancel), MayRemove(context, access, isFinal)),
                    StatusCodes.Status201Created),
                AttachStatus.Final => Api.Fail(StatusCodes.Status409Conflict, "final"),
                // Only that there is no room: not how many there are, nor whose.
                AttachStatus.TooMany => Api.Fail(StatusCodes.Status409Conflict, TooManyAttachments),
                _ => Api.NotFound(),
            };
        });

        // Always a file to save, under its own name and with no kind a browser would open: nothing
        // that was uploaded is ever shown inside a page of the system (change 0-3-3, decision 18).
        app.MapGet("/api/docs/{key}/{id}/attachments/{attachment}", async (
            string key, string id, string attachment, HttpContext context, CancellationToken cancel) =>
        {
            if (await SeenAsync(context, key, id, d => d.Attachments, cancel) is not var (access, record, isFinal)
                || !Guid.TryParse(attachment, out var file)
                || await attachments.FindAsync(
                    access.Document, record, file, AccessApi.CallerOf(context).Account.Id, SeesInternal(access), cancel) is not var (found, path)
                || !File.Exists(path))
                return Api.NotFound();

            context.Response.Headers.XContentTypeOptions = "nosniff";
            // Should a browser open it all the same, nothing of it runs.
            context.Response.Headers.ContentSecurityPolicy = "sandbox";
            return Results.File(path, "application/octet-stream", fileDownloadName: found.Name);
        });

        app.MapDelete("/api/docs/{key}/{id}/attachments/{attachment}", async (
            string key, string id, string attachment, HttpContext context, CancellationToken cancel) =>
        {
            if (await SeenAsync(context, key, id, d => d.Attachments, cancel) is not var (access, record, isFinal)
                || !Guid.TryParse(attachment, out var file))
                return Api.NotFound();

            var account = AccessApi.CallerOf(context).Account;
            var status = await attachments.RemoveAsync(
                access.Document, record, access.OnlyCreatedBy, file, new Author(account.Id, await documents.CompanyIdAsync(cancel)),
                canComment: account.Can(PermissionCatalog.CommentOf(access.Document)),
                canUpdate: account.Can(PermissionCatalog.UpdateOf(access.Document)),
                withInternal: SeesInternal(access), cancel);
            return status switch
            {
                RemoveStatus.Done => Api.Ok(new { Id = file }),
                RemoveStatus.Final => Api.Fail(StatusCodes.Status409Conflict, "final"),
                RemoveStatus.Forbidden => Api.Fail(StatusCodes.Status403Forbidden, "forbidden"),
                _ => Api.NotFound(),
            };
        });
    }

    /// <summary>
    /// A record the caller sees, of a document that takes what is asked for. Null for a document
    /// nobody declares, one that does not take it, one the caller cannot read, and a record that
    /// does not exist or is somebody else's: the answer must not tell them apart.
    /// </summary>
    private async Task<(DocumentsApi.Access Access, Guid Record, bool IsFinal)?> SeenAsync(
        HttpContext context, string key, string id, Func<DocumentDescription, bool> takes, CancellationToken cancel)
    {
        if (documents.Readable(context, key) is not { } access || !takes(access.Document) || !Guid.TryParse(id, out var record)
            || await store.GetAsync(access.Document, record, access.OnlyCreatedBy, cancel) is not { } stored)
            return null;
        var status = stored.GetValueOrDefault(DocumentModelBuilder.Status) as string;
        return (access, record, access.Document.States?.Any(state => state.IsFinal && state.Value == status) == true);
    }

    /// <summary>
    /// Whether the caller may remove an attachment, so the interface offers it only then: the
    /// rule <see cref="Attachments.RemoveAsync"/> applies when it is asked to (change 0-3-3,
    /// decision 11). One still waiting is of whoever left it, whatever the state of the record.
    /// </summary>
    private static Func<Attachment, bool> MayRemove(HttpContext context, DocumentsApi.Access access, bool isFinal)
    {
        var account = AccessApi.CallerOf(context).Account;
        var canComment = account.Can(PermissionCatalog.CommentOf(access.Document));
        var canUpdate = account.Can(PermissionCatalog.UpdateOf(access.Document));
        return file => !file.IsRemoved
            && (file.IsPending ? file.CreatedBy == account.Id : !isFinal && (canUpdate || (canComment && file.CreatedBy == account.Id)));
    }

    /// <summary>Internal notes are of whoever sees every record of the document, not only its own.</summary>
    private static bool SeesInternal(DocumentsApi.Access access) => access.OnlyCreatedBy is null;

    /// <summary>What "pending" says in the address: absent is no; null when it is neither "true" nor "false".</summary>
    private static bool? PendingOf(HttpContext context) =>
        !context.Request.Query.TryGetValue(Pending, out var value) ? false
        : value.Count == 1 && value[0] is "true" or "false" ? value[0] == "true"
        : null;

    private static IResult InvalidPending() => Api.Invalid([new FieldError(Pending, DocumentValidator.InvalidType)]);

    /// <summary>A comment as it is delivered, with its files: of whoever wrote it, the name and nothing else.</summary>
    private static object Shown(
        Comment comment, IReadOnlyList<Attachment> files, IReadOnlyDictionary<Guid, string> names, Func<Attachment, bool> mayRemove) => new
    {
        comment.Id,
        comment.CreatedAt,
        By = names.GetValueOrDefault(comment.CreatedBy),
        comment.Body,
        comment.IsInternal,
        Attachments = files.Where(file => file.CommentId == comment.Id).Select(file => Shown(file, names, mayRemove)),
    };

    /// <summary>
    /// An attachment as it is delivered. Of a removed one only the mark stays: who removed it and
    /// when; what it was called is in the change log.
    /// </summary>
    private static object Shown(Attachment file, IReadOnlyDictionary<Guid, string> names, Func<Attachment, bool> mayRemove) => new
    {
        file.Id,
        Name = file.IsRemoved ? null : file.Name,
        Size = file.Size,
        file.CreatedAt,
        By = names.GetValueOrDefault(file.CreatedBy),
        file.IsRemoved,
        file.RemovedAt,
        RemovedBy = file.RemovedBy is { } remover ? names.GetValueOrDefault(remover) : null,
        CanRemove = mayRemove(file),
    };
}
