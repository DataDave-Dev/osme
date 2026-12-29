// SPDX-License-Identifier: LGPL-3.0-or-later
using System.Runtime.CompilerServices;
using System.Text.Json;
using Npgsql;
using NpgsqlTypes;
using Osme.Core.Access;

namespace Osme.Core.Documents;

/// <summary>
/// One field of a record, before and after a change. Null is "nothing there". Of an attached
/// file, its name and its <paramref name="Size"/> in bytes; <paramref name="Internal"/> when the
/// file is of an internal note (change 0-3-3, decision 22).
/// </summary>
public sealed record FieldChange(string Field, string? Old, string? New, long? Size = null, bool Internal = false);

/// <param name="AccountName">The full name of whoever made the change; null for the system account, which has none.</param>
public sealed record ChangeLogEntry(
    Guid Id, DateTimeOffset OccurredAt, Guid? UserAccountId, string? AccountName, string? Username, string DocumentKey,
    Guid RecordId, string Action, IReadOnlyList<FieldChange> Changes)
{
    /// <summary>Whether it is of an internal note: the note itself, or a file of one.</summary>
    public bool IsInternal =>
        Changes.Any(c => c.Internal) || (Action == ChangeLog.Comment && Changes.Any(c => c.New == ChangeLog.InternalNote));
}

/// <summary>
/// What to look at in the log. <paramref name="To"/> is not included. Without
/// <paramref name="WithInternal"/>, what is of an internal note is not read at all: neither
/// delivered nor counted.
/// </summary>
public sealed record ChangeLogFilter(
    string? DocumentKey = null, Guid? RecordId = null, DateTimeOffset? From = null, DateTimeOffset? To = null, bool WithInternal = true);

/// <summary>
/// The change log (core.change_log): who changed what and when, one row per creation or change
/// of a record. It only takes insertions: the database refuses the rest (decision 0034, point
/// 19; change 0-3-1, decisions 5 and 15.2).
/// </summary>
public sealed class ChangeLog(NpgsqlDataSource dataSource)
{
    public const string Create = "create";
    public const string Update = "update";

    /// <summary>A comment was published: of it, only whether it was an internal note. Never its text.</summary>
    public const string Comment = "comment";

    /// <summary>A file stayed in a record or in a published comment: its name and its size.</summary>
    public const string Attach = "attach";

    /// <summary>An attached file was removed.</summary>
    public const string Detach = "detach";

    /// <summary>The one field of the movement of a comment, and its two values.</summary>
    public const string CommentField = "comment";
    public const string InternalNote = "internal";
    public const string PublicComment = "public";

    /// <summary>The one field of the movement of an attached or removed file.</summary>
    public const string AttachmentField = "attachment";

    /// <summary>In the transaction of the change itself: the record and its row are stored together or not at all.</summary>
    internal static async Task AppendAsync(
        NpgsqlConnection connection, NpgsqlTransaction transaction, DocumentDescription document, Guid recordId, string action,
        IReadOnlyList<FieldChange> changes, Author? author, DateTimeOffset now, CancellationToken cancel)
    {
        await using var command = new NpgsqlCommand("""
            INSERT INTO core.change_log (id, occurred_at, user_account_id, company_id, document_key, record_id, action, changes)
            VALUES ($1, $2, $3, $4, $5, $6, $7, $8)
            """, connection, transaction);
        command.Parameters.AddWithValue(Guid.CreateVersion7(now));
        command.Parameters.AddWithValue(now);
        command.Parameters.Add(new NpgsqlParameter { NpgsqlDbType = NpgsqlDbType.Uuid, Value = (object?)author?.UserAccountId ?? DBNull.Value });
        command.Parameters.Add(new NpgsqlParameter { NpgsqlDbType = NpgsqlDbType.Uuid, Value = (object?)author?.CompanyId ?? DBNull.Value });
        command.Parameters.AddWithValue(document.Key);
        command.Parameters.AddWithValue(recordId);
        command.Parameters.AddWithValue(action);
        command.Parameters.Add(new NpgsqlParameter
        {
            NpgsqlDbType = NpgsqlDbType.Jsonb,
            Value = JsonSerializer.Serialize(changes.Select(Stored)),
        });
        await command.ExecuteNonQueryAsync(cancel);
    }

    /// <summary>A change as it is kept: the size and the mark of internal only where there is one.</summary>
    private static Dictionary<string, object?> Stored(FieldChange change)
    {
        var stored = new Dictionary<string, object?> { ["field"] = change.Field, ["old"] = change.Old, ["new"] = change.New };
        if (change.Size is { } size) stored["size"] = size;
        if (change.Internal) stored["internal"] = true;
        return stored;
    }

    /// <summary>That a comment was published and whether it was an internal note: nothing of what it says.</summary>
    internal static Task AppendCommentAsync(
        NpgsqlConnection connection, NpgsqlTransaction transaction, DocumentDescription document, Guid recordId, bool isInternal,
        Author author, DateTimeOffset now, CancellationToken cancel) =>
        AppendAsync(
            connection, transaction, document, recordId, Comment,
            [new FieldChange(CommentField, null, isInternal ? InternalNote : PublicComment)], author, now, cancel);

    /// <summary>That a file was attached or removed: its name, its size and whether it is of an internal note.</summary>
    internal static Task AppendAttachmentAsync(
        NpgsqlConnection connection, NpgsqlTransaction transaction, DocumentDescription document, Guid recordId, bool removed,
        string name, long size, bool isInternal, Author author, DateTimeOffset now, CancellationToken cancel) =>
        AppendAsync(
            connection, transaction, document, recordId, removed ? Detach : Attach,
            [new FieldChange(AttachmentField, removed ? name : null, removed ? null : name, size, isInternal)], author, now, cancel);

    /// <summary>Newest first, and no more than <paramref name="limit"/>.</summary>
    public async Task<List<ChangeLogEntry>> ListAsync(ChangeLogFilter filter, int limit, CancellationToken cancel = default)
    {
        var entries = new List<ChangeLogEntry>();
        await foreach (var entry in StreamAsync(filter, limit, cancel)) entries.Add(entry);
        return entries;
    }

    /// <summary>Newest first, read as it is consumed: an export of any size never sits whole in memory.</summary>
    public async IAsyncEnumerable<ChangeLogEntry> StreamAsync(
        ChangeLogFilter filter, int? limit = null, [EnumeratorCancellation] CancellationToken cancel = default)
    {
        // The identifier is a UUID version 7: its order is the order in which the changes happened,
        // except across a clock set back (OrderedClock).
        await using var command = dataSource.CreateCommand($"""
            SELECT l.id, l.occurred_at, l.user_account_id, {Accounts.NameSql}, u.username, l.document_key, l.record_id, l.action, l.changes::text
            FROM core.change_log l LEFT JOIN core.user_account u ON u.id = l.user_account_id
            WHERE ($1::text IS NULL OR l.document_key = $1) AND ($2::uuid IS NULL OR l.record_id = $2)
              AND ($3::timestamptz IS NULL OR l.occurred_at >= $3) AND ($4::timestamptz IS NULL OR l.occurred_at < $4)
              AND ($6 OR NOT ((l.changes->0->>'internal') IS NOT DISTINCT FROM 'true'
                              OR (l.action = 'comment' AND (l.changes->0->>'new') IS NOT DISTINCT FROM 'internal')))
            ORDER BY l.occurred_at DESC, l.id DESC LIMIT $5
            """);
        command.Parameters.Add(new NpgsqlParameter { NpgsqlDbType = NpgsqlDbType.Text, Value = (object?)filter.DocumentKey ?? DBNull.Value });
        command.Parameters.Add(new NpgsqlParameter { NpgsqlDbType = NpgsqlDbType.Uuid, Value = (object?)filter.RecordId ?? DBNull.Value });
        command.Parameters.Add(new NpgsqlParameter { NpgsqlDbType = NpgsqlDbType.TimestampTz, Value = (object?)filter.From?.ToUniversalTime() ?? DBNull.Value });
        command.Parameters.Add(new NpgsqlParameter { NpgsqlDbType = NpgsqlDbType.TimestampTz, Value = (object?)filter.To?.ToUniversalTime() ?? DBNull.Value });
        // LIMIT NULL is no limit.
        command.Parameters.Add(new NpgsqlParameter { NpgsqlDbType = NpgsqlDbType.Bigint, Value = (object?)(long?)limit ?? DBNull.Value });
        command.Parameters.AddWithValue(filter.WithInternal);

        await using var reader = await command.ExecuteReaderAsync(cancel);
        while (await reader.ReadAsync(cancel))
        {
            yield return new ChangeLogEntry(
                reader.GetGuid(0), reader.GetFieldValue<DateTimeOffset>(1),
                reader.IsDBNull(2) ? null : reader.GetGuid(2), reader.IsDBNull(3) ? null : reader.GetString(3),
                reader.IsDBNull(4) ? null : reader.GetString(4), reader.GetString(5), reader.GetGuid(6), reader.GetString(7),
                JsonSerializer.Deserialize<List<FieldChange>>(reader.GetString(8), StoredChanges) ?? []);
        }
    }

    private static readonly JsonSerializerOptions StoredChanges = new() { PropertyNameCaseInsensitive = true };
}
