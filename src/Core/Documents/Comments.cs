// SPDX-License-Identifier: LGPL-3.0-or-later
using Npgsql;
using NpgsqlTypes;

namespace Osme.Core.Documents;

/// <summary>A comment of a record. Of its author, the identifier: who reads it gets only a name.</summary>
public sealed record Comment(Guid Id, DateTimeOffset CreatedAt, Guid CreatedBy, string? Body, bool IsInternal);

public enum PublishStatus
{
    Done,

    /// <summary>No such record, or not one the caller may see: the answer does not tell them apart.</summary>
    NotFound,

    /// <summary>The record is in a final state: it takes no change, and no comment either.</summary>
    Final,

    /// <summary>A file named by the comment is not one its author left waiting in that record.</summary>
    InvalidAttachment,

    /// <summary>More files than a comment carries.</summary>
    TooManyAttachments,
}

public sealed record PublishOutcome(PublishStatus Status, Comment? Comment = null);

/// <summary>
/// The comments and internal notes of the records of any document that says it takes them
/// (core.comment). A piece of the core: no package writes tables nor rules for them. A comment
/// is never changed nor deleted, and the database refuses it too (change 0-3-3, decisions 1, 5
/// and 19).
/// </summary>
public sealed class Comments(NpgsqlDataSource dataSource, TimeProvider? clock = null)
{
    /// <summary>The longest text of a comment, as the description of a ticket (change 0-3-3, decision 10).</summary>
    public const int MaxLength = 10_000;

    /// <summary>How many comments a record delivers at most, the newest ones (change 0-3-3, decision 16).</summary>
    public const int ListLimit = 200;

    private readonly TimeProvider _clock = clock ?? TimeProvider.System;
    private readonly Lock _instants = new();
    private DateTimeOffset _last;

    /// <summary>The instant of the clock, and always after the one before: "newest first" never depends on two falling together.</summary>
    private DateTimeOffset Now()
    {
        lock (_instants)
        {
            var now = _clock.GetUtcNow();
            // PostgreSQL keeps microseconds: ten ticks is the smallest step it tells apart.
            _last = now > _last ? now : _last.AddTicks(10);
            return _last;
        }
    }

    /// <summary>
    /// Publishes a comment in a record, as <paramref name="author"/> and at the time of the
    /// server, with the files that author left waiting for it. The record is held while it is
    /// written, so it cannot reach a final state in between. Its version and its date of change
    /// are not touched: commenting is not editing (change 0-3-3, decision 14).
    /// </summary>
    public async Task<PublishOutcome> PublishAsync(
        DocumentDescription document, Guid recordId, Guid? onlyCreatedBy, Author author, string? body, bool isInternal,
        IReadOnlyList<Guid> attachments, CancellationToken cancel = default)
    {
        if (attachments.Count > Attachments.MaxPerComment) return new PublishOutcome(PublishStatus.TooManyAttachments);
        if (attachments.Count > 0 && (!document.Attachments || attachments.Distinct().Count() != attachments.Count))
            return new PublishOutcome(PublishStatus.InvalidAttachment);

        await using var connection = await dataSource.OpenConnectionAsync(cancel);
        await using var transaction = await connection.BeginTransactionAsync(cancel);

        switch (await DocumentStore.HoldAsync(connection, transaction, document, recordId, onlyCreatedBy, cancel))
        {
            case null: return new PublishOutcome(PublishStatus.NotFound);
            case true: return new PublishOutcome(PublishStatus.Final);
        }

        var now = Now();
        var comment = new Comment(Guid.CreateVersion7(now), now, author.UserAccountId, body, isInternal);
        await using (var insert = new NpgsqlCommand("""
            INSERT INTO core.comment (id, document_key, record_id, company_id, body, is_internal, created_at, created_by)
            VALUES ($1, $2, $3, $4, $5, $6, $7, $8)
            """, connection, transaction))
        {
            insert.Parameters.AddWithValue(comment.Id);
            insert.Parameters.AddWithValue(document.Key);
            insert.Parameters.AddWithValue(recordId);
            insert.Parameters.AddWithValue(author.CompanyId);
            insert.Parameters.Add(new NpgsqlParameter { NpgsqlDbType = NpgsqlDbType.Text, Value = (object?)body ?? DBNull.Value });
            insert.Parameters.AddWithValue(isInternal);
            insert.Parameters.AddWithValue(comment.CreatedAt);
            insert.Parameters.AddWithValue(author.UserAccountId);
            await insert.ExecuteNonQueryAsync(cancel);
        }

        // All of them or none: leaving the transaction without confirming it publishes nothing.
        if (attachments.Count > 0
            && !await Attachments.TieAsync(connection, transaction, document, recordId, comment.Id, attachments, author.UserAccountId, cancel))
            return new PublishOutcome(PublishStatus.InvalidAttachment);

        await transaction.CommitAsync(cancel);
        return new PublishOutcome(PublishStatus.Done, comment);
    }

    /// <summary>
    /// The newest comments of a record, newest first, and whether there are more than those.
    /// Without <paramref name="withInternal"/> the internal notes are not read at all: they are
    /// neither delivered nor counted (change 0-3-3, decision 2).
    /// </summary>
    public async Task<(List<Comment> Comments, bool HasMore)> ListAsync(
        DocumentDescription document, Guid recordId, bool withInternal, CancellationToken cancel = default)
    {
        await using var command = dataSource.CreateCommand($"""
            SELECT id, created_at, created_by, body, is_internal FROM core.comment
            WHERE document_key = $1 AND record_id = $2{(withInternal ? "" : " AND NOT is_internal")}
            ORDER BY created_at DESC, id DESC LIMIT {ListLimit + 1}
            """);
        command.Parameters.AddWithValue(document.Key);
        command.Parameters.AddWithValue(recordId);

        var comments = new List<Comment>();
        await using var reader = await command.ExecuteReaderAsync(cancel);
        while (await reader.ReadAsync(cancel))
            comments.Add(new Comment(
                reader.GetGuid(0), reader.GetFieldValue<DateTimeOffset>(1), reader.GetGuid(2),
                reader.IsDBNull(3) ? null : reader.GetString(3), reader.GetBoolean(4)));

        var hasMore = comments.Count > ListLimit;
        if (hasMore) comments.RemoveAt(ListLimit);
        return (comments, hasMore);
    }
}
