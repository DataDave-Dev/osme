// SPDX-License-Identifier: LGPL-3.0-or-later
using System.Text.Json;
using Osme.Core.Access;
using Osme.Core.Documents;

namespace Osme.Host;

/// <summary>
/// The uniform API of every declared document. Who may do what is decided here, once, the same
/// way for every document of every package: no package writes an access check
/// (change 0-2-1, decisions 7 and 8).
/// </summary>
public sealed class DocumentsApi(
    IReadOnlyDictionary<string, DocumentDescription> documents, DocumentStore store, InitialSetup setup,
    ChangeLog changeLog, ChangeLogApi changeLogView, Accounts accounts, Translations? translations = null)
{
    /// <summary>How many movements the history of a record delivers at most (change 0-3-1, decision 16.3).</summary>
    public const int HistoryLimit = 200;

    // There is one company per installation in this change, and it never goes away.
    private Guid? _companyId;

    public void MapRoutes(WebApplication app)
    {
        // The interface does not know any document: this is how it learns which ones to offer.
        app.MapGet("/api/meta", (HttpContext context) =>
        {
            var lang = RequestLanguage.Resolve(context.Request);
            return Api.Ok(documents.Values
                .Where(d => Readable(context, d.Key) is not null)
                .Select(d => translations?.TranslateDocument(d, lang) ?? d)
                .Select(d => new { d.Key, d.Label, d.Package, d.PluralLabel, d.Icon, d.IsCatalog }));
        });

        // The description also says what this account may do with the document, so the interface offers only that.
        app.MapGet("/api/meta/{key}", (string key, HttpContext context) =>
        {
            if (Readable(context, key) is not { Document: var raw }) return Api.NotFound();
            var lang = RequestLanguage.Resolve(context.Request);
            var d = translations?.TranslateDocument(raw, lang) ?? raw;
            var account = AccessApi.CallerOf(context).Account;
            return Api.Ok(new
            {
                d.Package, d.Name, d.Label, d.Fields, d.PluralLabel, d.Description, d.Icon, d.Key, d.States, d.Transitions,
                d.Comments, d.Attachments,
                // What the interface needs of a catalog; what it arrived with is not shown.
                Catalog = d.Catalog is { } catalog ? new { catalog.NameMaxLength, catalog.ToneField } : null,
                CanUpdate = account.Can(PermissionCatalog.UpdateOf(d)),
                CanReadHistory = account.Can(PermissionCatalog.HistoryOf(d)),
                // Nothing to comment where the document takes neither comments nor attachments.
                CanComment = d.TakesConversation && account.Can(PermissionCatalog.CommentOf(d)),
            });
        });

        app.MapGet("/api/docs/{key}", async (string key, HttpContext context, CancellationToken cancel) =>
            Readable(context, key) is { } access
                ? Api.Ok(await store.ListAsync(access.Document, access.OnlyCreatedBy, cancel, RequestLanguage.Resolve(context.Request)))
                : Api.NotFound());

        app.MapGet("/api/docs/{key}/{id}", async (string key, string id, HttpContext context, CancellationToken cancel) =>
            Readable(context, key) is { } access
            && Guid.TryParse(id, out var guid)
            && await store.GetAsync(access.Document, guid, access.OnlyCreatedBy, cancel, RequestLanguage.Resolve(context.Request)) is { } record
                ? Api.Ok(record)
                : Api.NotFound());

        // Who changed what in a record, newest first. Seeing the record is not enough: it has its
        // own permission (change 0-3-1, decision 6). Of each account, its name and nothing else.
        app.MapGet("/api/docs/{key}/{id}/history", async (string key, string id, HttpContext context, CancellationToken cancel) =>
        {
            if (Readable(context, key) is not { } access || !Guid.TryParse(id, out var guid)
                || await store.GetAsync(access.Document, guid, access.OnlyCreatedBy, cancel) is null)
                return Api.NotFound();
            if (!AccessApi.CallerOf(context).Account.Can(PermissionCatalog.HistoryOf(access.Document)))
                return Api.Fail(StatusCodes.Status403Forbidden, "forbidden");

            // The newest ones; what came before them is in the change log of the installation.
            // What is of an internal note is of whoever sees every record: for the rest it is not there, nor counted.
            var lang = RequestLanguage.Resolve(context.Request);
            var entries = await changeLog.ListAsync(
                new ChangeLogFilter(access.Document.Key, guid, WithInternal: access.OnlyCreatedBy is null), HistoryLimit, cancel);
            var names = await changeLogView.NamesAsync(cancel, lang);
            return Api.Ok(entries.Select(entry => new
            {
                entry.Id, entry.OccurredAt, entry.Action, By = entry.AccountName, entry.IsInternal,
                Changes = changeLogView.Shown(entry, names, lang),
            }));
        });

        // The accounts a field accepts, for whoever can change the document: identifier and name,
        // without asking for the Users view (change 0-3-1, decisions 12 and 15.6).
        app.MapGet("/api/docs/{key}/fields/{field}/accounts", async (string key, string field, HttpContext context, CancellationToken cancel) =>
        {
            if (Readable(context, key) is not { } access
                || !access.Document.Fields.Any(f => f.Name == field && f.Type == FieldType.Account))
                return Api.NotFound();
            if (!AccessApi.CallerOf(context).Account.Can(PermissionCatalog.UpdateOf(access.Document)))
                return Api.Fail(StatusCodes.Status403Forbidden, "forbidden");
            return Api.Ok(await accounts.ListWithAsync(PermissionCatalog.UpdateOf(access.Document), cancel));
        });

        // The values a reference field accepts, for whoever can create or change the document:
        // the active ones, in the order of the catalog, with what is needed to choose one and
        // nothing else. No permission on the catalog is asked (change 0-3-2, decisions 7 and 17).
        app.MapGet("/api/docs/{key}/fields/{field}/values", async (string key, string field, HttpContext context, CancellationToken cancel) =>
        {
            if (Readable(context, key) is not { } access
                || access.Document.Fields.FirstOrDefault(f => f.Name == field && f.Type == FieldType.Reference) is not { } reference
                || !documents.TryGetValue(reference.Reference!, out var catalog))
                return Api.NotFound();
            var account = AccessApi.CallerOf(context).Account;
            if (!account.Can(PermissionCatalog.CreateOf(access.Document)) && !account.Can(PermissionCatalog.UpdateOf(access.Document)))
                return Api.Fail(StatusCodes.Status403Forbidden, "forbidden");
            return Api.Ok(await store.ActiveValuesAsync(catalog, cancel, RequestLanguage.Resolve(context.Request)));
        });

        // What is done to a value of a catalog besides editing it, with the version that was
        // read; all of it under the permission to modify the catalog (change 0-3-2, decisions 8 and 16.10).
        foreach (var (route, action) in new (string, CatalogAction?)[]
        {
            ("deactivate", CatalogAction.Deactivate), ("activate", CatalogAction.Activate),
            ("make-default", CatalogAction.MakeDefault), ("move", null),
        })
            app.MapPost($"/api/docs/{{key}}/{{id}}/{route}", async (string key, string id, HttpContext context, CancellationToken cancel) =>
            {
                if (Readable(context, key) is not { Document.IsCatalog: true } access || !Guid.TryParse(id, out var guid))
                    return Api.NotFound();
                var account = AccessApi.CallerOf(context).Account;
                if (!account.Can(PermissionCatalog.UpdateOf(access.Document)))
                    return Api.Fail(StatusCodes.Status403Forbidden, "forbidden");

                if (await AccessApi.ReadObjectAsync(context.Request, cancel) is not { } body) return AccessApi.InvalidBody();
                using (body)
                {
                    if (!body.RootElement.TryGetProperty(DocumentValidator.Version, out var read)
                        || read.ValueKind != JsonValueKind.Number || !read.TryGetInt32(out var version))
                        return Api.Invalid([new FieldError(DocumentValidator.Version, DocumentValidator.Required)]);

                    if ((action ?? Direction(body.RootElement)) is not { } what)
                        return Api.Invalid([new FieldError(DirectionField, DocumentValidator.InvalidOption, Options: [Up, Down])]);

                    var author = new Author(account.Id, await CompanyIdAsync(cancel));
                    var outcome = await store.ActAsync(access.Document, guid, version, what, author, cancel, RequestLanguage.Resolve(context.Request));
                    return outcome.Status switch
                    {
                        UpdateStatus.Done => Api.Ok(outcome.Record!),
                        UpdateStatus.Conflict => Api.Fail(StatusCodes.Status409Conflict, "conflict"),
                        UpdateStatus.Refused => Api.Fail(StatusCodes.Status409Conflict, outcome.Refusal!),
                        _ => Api.NotFound(),
                    };
                }
            });

        app.MapPost("/api/docs/{key}", async (string key, HttpContext context, CancellationToken cancel) =>
        {
            if (Readable(context, key) is not { } access) return Api.NotFound();

            var account = AccessApi.CallerOf(context).Account;
            if (!account.Can(PermissionCatalog.CreateOf(access.Document)))
                return Api.Fail(StatusCodes.Status403Forbidden, "forbidden");

            if (await AccessApi.ReadObjectAsync(context.Request, cancel) is not { } body) return AccessApi.InvalidBody();
            using (body)
            {
                var result = DocumentValidator.Validate(access.Document, body.RootElement);
                if (result.Errors.Count > 0) return Api.Invalid(result.Errors);

                var author = new Author(account.Id, await CompanyIdAsync(cancel));
                try
                {
                    return Api.Ok(await store.InsertAsync(access.Document, result.Values, author, cancel, RequestLanguage.Resolve(context.Request)), StatusCodes.Status201Created);
                }
                catch (DocumentRejectedException rejected)
                {
                    return Api.Invalid(rejected.Errors);
                }
            }
        });

        // Only the fields that change, with the version that was read (change 0-3-1, decision 15.1).
        app.MapPatch("/api/docs/{key}/{id}", async (string key, string id, HttpContext context, CancellationToken cancel) =>
        {
            if (Readable(context, key) is not { } access || !Guid.TryParse(id, out var guid)) return Api.NotFound();

            var account = AccessApi.CallerOf(context).Account;
            if (!account.Can(PermissionCatalog.UpdateOf(access.Document)))
                return Api.Fail(StatusCodes.Status403Forbidden, "forbidden");

            if (await AccessApi.ReadObjectAsync(context.Request, cancel) is not { } body) return AccessApi.InvalidBody();
            using (body)
            {
                if (!body.RootElement.TryGetProperty(DocumentValidator.Version, out var read)
                    || read.ValueKind != JsonValueKind.Number || !read.TryGetInt32(out var version))
                    return Api.Invalid([new FieldError(DocumentValidator.Version, DocumentValidator.Required)]);

                List<FieldError> errors = [];
                var isFinal = false;
                var author = new Author(account.Id, await CompanyIdAsync(cancel));
                var outcome = await store.UpdateAsync(access.Document, guid, version, async (current, accepts, _) =>
                {
                    var patch = DocumentValidator.ValidatePatch(access.Document, current, body.RootElement);
                    isFinal = patch.IsFinal;
                    errors = [.. patch.Errors];
                    // Only an account the field accepts, asked with the row still locked. What a
                    // record already had is not looked at again.
                    foreach (var field in access.Document.Fields.Where(f => f.Type == FieldType.Account))
                        if (patch.Changes.GetValueOrDefault(field.Name) is { } account && Guid.TryParse(account, out var id) && !await accepts(id))
                            errors.Add(new FieldError(field.Name, DocumentValidator.InvalidAccount));
                    return isFinal || errors.Count > 0 ? null : patch.Changes;
                }, access.OnlyCreatedBy, author, cancel, RequestLanguage.Resolve(context.Request));

                return outcome.Status switch
                {
                    UpdateStatus.Done => Api.Ok(outcome.Record!),
                    UpdateStatus.Conflict => Api.Fail(StatusCodes.Status409Conflict, "conflict"),
                    // A record in a final state takes no change at all, whatever was sent.
                    UpdateStatus.Refused when isFinal => Api.Fail(StatusCodes.Status409Conflict, "final"),
                    // What only the database could tell: a name already taken, a reference to no value.
                    UpdateStatus.Refused => Api.Invalid(outcome.Errors ?? errors),
                    _ => Api.NotFound(),
                };
            }
        });
    }

    private const string DirectionField = "direction";
    private const string Up = "up";
    private const string Down = "down";

    private static CatalogAction? Direction(JsonElement body) =>
        body.TryGetProperty(DirectionField, out var sent) && sent.ValueKind == JsonValueKind.String
            ? sent.GetString() switch { Up => CatalogAction.MoveUp, Down => CatalogAction.MoveDown, _ => null }
            : null;

    /// <summary>A document the caller may read, and whether only the records the caller created.</summary>
    public sealed record Access(DocumentDescription Document, Guid? OnlyCreatedBy);

    /// <summary>
    /// The one place that decides access to a document. Null both for a document nobody declares
    /// and for one the caller cannot read: the answer must not tell them apart.
    /// </summary>
    public Access? Readable(HttpContext context, string key)
    {
        if (!documents.TryGetValue(key, out var document)) return null;
        var account = AccessApi.CallerOf(context).Account;
        return account.ScopeOf(PermissionCatalog.ReadOf(document)) switch
        {
            Grant.All => new Access(document, null),
            // The values of a catalog are of nobody: a grant of one's own, which no role can be saved with, grants nothing.
            Grant.Own when document.IsCatalog => null,
            Grant.Own => new Access(document, account.Id),
            _ => null,
        };
    }

    public async ValueTask<Guid> CompanyIdAsync(CancellationToken cancel) =>
        _companyId ??= await setup.CompanyIdAsync(cancel)
            ?? throw new InvalidOperationException("A signed-in request implies a company.");
}
