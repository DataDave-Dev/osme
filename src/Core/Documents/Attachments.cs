// SPDX-License-Identifier: LGPL-3.0-or-later
using Microsoft.Extensions.Logging;
using Npgsql;
using NpgsqlTypes;

namespace Osme.Core.Documents;

/// <summary>A file attached to a record, or to one of its comments. Of who added or removed it, the identifier.</summary>
public sealed record Attachment(
    Guid Id, Guid? CommentId, string Name, string ContentType, long Size, DateTimeOffset CreatedAt, Guid CreatedBy, bool IsPending,
    DateTimeOffset? RemovedAt, Guid? RemovedBy)
{
    public bool IsRemoved => RemovedAt is not null;
}

/// <summary>A file already received and checked, still under a temporary name.</summary>
public sealed record ReceivedFile(string TemporaryPath, string Name, string ContentType, long Size, string Sha256);

public enum AttachStatus
{
    Done,

    /// <summary>No such record, or not one the caller may see.</summary>
    NotFound,

    /// <summary>The record is in a final state.</summary>
    Final,

    /// <summary>The record already has all the attachments it takes.</summary>
    TooMany,
}

public sealed record AttachOutcome(AttachStatus Status, Attachment? Attachment = null);

public enum RemoveStatus { Done, NotFound, Forbidden, Final }

/// <summary>Told once the attachments of the server are ready: what a test moves the clock of.</summary>
public delegate void AttachmentsStarted(Attachments attachments);

/// <summary>
/// The files attached to the records of any document that says it takes them (core.attachment),
/// and where they are kept: a folder of the installation, each file under the identifier of its
/// row, with nothing of the name it came with. A piece of the core: no package writes tables,
/// paths nor rules for them (change 0-3-3, decisions 3, 10 to 13 and 21).
/// </summary>
public sealed class Attachments : IDisposable
{
    /// <summary>How many attachments a record takes, counting the ones of its comments and the ones waiting.</summary>
    public const int MaxPerRecord = 20;

    public const int MaxPerComment = 5;

    /// <summary>How long a file waits for its comment before it is deleted.</summary>
    public static readonly TimeSpan PendingLifetime = TimeSpan.FromHours(24);

    /// <summary>How often the files whose wait is over are looked for.</summary>
    public static readonly TimeSpan CleaningInterval = TimeSpan.FromHours(1);

    private const string TemporaryPrefix = "incoming-";

    private const string Columns =
        "a.id, a.comment_id, a.original_name, a.content_type, a.size_bytes, a.created_at, a.created_by, a.is_pending, a.removed_at, a.removed_by";

    private readonly NpgsqlDataSource _dataSource;
    private readonly string _folder;
    private readonly TimeProvider _clock;
    private readonly ILogger _logger;
    private readonly Lock _instants = new();
    private DateTimeOffset _last;
    private ITimer? _timer;
    private Task _cleaning = Task.CompletedTask;

    public Attachments(NpgsqlDataSource dataSource, string folder, TimeProvider? clock, ILogger logger)
    {
        (_dataSource, _folder, _clock, _logger) = (dataSource, Path.GetFullPath(folder), clock ?? TimeProvider.System, logger);
        Directory.CreateDirectory(_folder);
    }

    /// <summary>The cleaning under way, if any: what a test waits for after moving the clock.</summary>
    public Task Idle => _cleaning;

    /// <summary>The instant of the clock, and always after the one before, so the order of arrival is the order kept.</summary>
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

    /// <summary>Where a file is written while it arrives: inside the folder, so that keeping it is only a change of name.</summary>
    public string NewTemporaryPath() => Path.Combine(_folder, TemporaryPrefix + Guid.NewGuid().ToString("N"));

    /// <summary>Only an identifier ever becomes part of a path: nothing a person typed.</summary>
    private string PathOf(Guid id) => Path.Combine(_folder, id.ToString("D"));

    /// <summary>
    /// At the start of the server: what a stop left half done is cleared, the files whose wait is
    /// over go, and from then on they are looked for every hour.
    /// </summary>
    public async Task StartAsync(CancellationToken cancel = default)
    {
        await SweepAsync(cancel);
        await PurgeExpiredAsync(cancel);
        _timer = _clock.CreateTimer(_ => _cleaning = CleanAsync(), null, CleaningInterval, CleaningInterval);
    }

    private async Task CleanAsync()
    {
        try
        {
            await PurgeExpiredAsync();
        }
        catch (Exception failure)
        {
            // The next hour tries again; an upload is never stopped by this.
            _logger.LogError(failure, "The attachments left waiting could not be cleaned");
        }
    }

    /// <summary>
    /// Deletes every file of the folder that no attachment in force names: what arrived and was
    /// never kept, and what was removed and could not be deleted then. Only at the start, with
    /// nothing arriving.
    /// </summary>
    private async Task SweepAsync(CancellationToken cancel)
    {
        var kept = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        await using (var list = _dataSource.CreateCommand("SELECT id FROM core.attachment WHERE removed_at IS NULL"))
        await using (var reader = await list.ExecuteReaderAsync(cancel))
            while (await reader.ReadAsync(cancel)) kept.Add(reader.GetGuid(0).ToString("D"));

        foreach (var file in Directory.EnumerateFiles(_folder))
            if (!kept.Contains(Path.GetFileName(file)))
            {
                _logger.LogWarning("Deleted {File}: no attachment names it", Path.GetFileName(file));
                Delete(file);
            }
    }

    /// <summary>Deletes the attachments that waited for their comment longer than <see cref="PendingLifetime"/>, row and file.</summary>
    public async Task PurgeExpiredAsync(CancellationToken cancel = default)
    {
        var expired = new List<Guid>();
        await using (var delete = _dataSource.CreateCommand("DELETE FROM core.attachment WHERE is_pending AND created_at <= $1 RETURNING id"))
        {
            delete.Parameters.AddWithValue(_clock.GetUtcNow() - PendingLifetime);
            await using var reader = await delete.ExecuteReaderAsync(cancel);
            while (await reader.ReadAsync(cancel)) expired.Add(reader.GetGuid(0));
        }
        foreach (var id in expired) Delete(PathOf(id));
    }

    /// <summary>
    /// Keeps a received file as an attachment of the record: published at once, or
    /// <paramref name="pending"/> a comment of <paramref name="author"/>. The record is held and
    /// its attachments are counted with nobody else adding one in between. The temporary file is
    /// gone when this returns, kept or not.
    /// </summary>
    public async Task<AttachOutcome> AddAsync(
        DocumentDescription document, Guid recordId, Guid? onlyCreatedBy, Author author, ReceivedFile file, bool pending,
        CancellationToken cancel = default)
    {
        string? kept = null;
        try
        {
            await using var connection = await _dataSource.OpenConnectionAsync(cancel);
            await using var transaction = await connection.BeginTransactionAsync(cancel);

            switch (await DocumentStore.HoldAsync(connection, transaction, document, recordId, onlyCreatedBy, cancel))
            {
                case null: return new AttachOutcome(AttachStatus.NotFound);
                case true: return new AttachOutcome(AttachStatus.Final);
            }
            if (await CountAsync(connection, transaction, document, recordId, cancel) >= MaxPerRecord)
                return new AttachOutcome(AttachStatus.TooMany);

            var now = Now();
            var attachment = new Attachment(
                Guid.CreateVersion7(now), null, file.Name, file.ContentType, file.Size, now, author.UserAccountId, pending, null, null);
            await using (var insert = new NpgsqlCommand("""
                INSERT INTO core.attachment
                    (id, document_key, record_id, company_id, original_name, content_type, size_bytes, sha256, is_pending, created_at, created_by)
                VALUES ($1, $2, $3, $4, $5, $6, $7, $8, $9, $10, $11)
                """, connection, transaction))
            {
                insert.Parameters.AddWithValue(attachment.Id);
                insert.Parameters.AddWithValue(document.Key);
                insert.Parameters.AddWithValue(recordId);
                insert.Parameters.AddWithValue(author.CompanyId);
                insert.Parameters.AddWithValue(file.Name);
                insert.Parameters.AddWithValue(file.ContentType);
                insert.Parameters.AddWithValue(file.Size);
                insert.Parameters.AddWithValue(file.Sha256);
                insert.Parameters.AddWithValue(pending);
                insert.Parameters.AddWithValue(now);
                insert.Parameters.AddWithValue(author.UserAccountId);
                await insert.ExecuteNonQueryAsync(cancel);
            }

            // The file takes its name before the row is confirmed: a row never names a file that is
            // not there. If the row is lost after this, the start of the server clears the file.
            kept = PathOf(attachment.Id);
            File.Move(file.TemporaryPath, kept);
            await transaction.CommitAsync(cancel);
            kept = null;
            return new AttachOutcome(AttachStatus.Done, attachment);
        }
        finally
        {
            Delete(file.TemporaryPath);
            if (kept is not null) Delete(kept);
        }
    }

    /// <summary>
    /// How many attachments in force a record has: its own, the ones of every comment and the ones
    /// waiting, of anybody. Whoever counts holds the turn of that record until its transaction ends.
    /// </summary>
    internal static async Task<long> CountAsync(
        NpgsqlConnection connection, NpgsqlTransaction transaction, DocumentDescription document, Guid recordId, CancellationToken cancel)
    {
        await using (var turn = new NpgsqlCommand("SELECT pg_advisory_xact_lock(hashtextextended($1, 0))", connection, transaction))
        {
            turn.Parameters.AddWithValue($"core.attachment:{document.Key}:{recordId:D}");
            await turn.ExecuteNonQueryAsync(cancel);
        }
        await using var count = new NpgsqlCommand(
            "SELECT count(*) FROM core.attachment WHERE document_key = $1 AND record_id = $2 AND removed_at IS NULL", connection, transaction);
        count.Parameters.AddWithValue(document.Key);
        count.Parameters.AddWithValue(recordId);
        return (long)(await count.ExecuteScalarAsync(cancel))!;
    }

    /// <summary>
    /// Ties to a comment the files its author left waiting in that record, in the transaction
    /// that publishes it. False, tying none, unless every one of them is exactly that.
    /// </summary>
    internal static async Task<bool> TieAsync(
        NpgsqlConnection connection, NpgsqlTransaction transaction, DocumentDescription document, Guid recordId, Guid commentId,
        IReadOnlyList<Guid> ids, Guid author, CancellationToken cancel)
    {
        await using var tie = new NpgsqlCommand("""
            UPDATE core.attachment SET is_pending = false, comment_id = $1
            WHERE id = ANY($2) AND document_key = $3 AND record_id = $4 AND is_pending AND removed_at IS NULL AND created_by = $5
            """, connection, transaction);
        tie.Parameters.AddWithValue(commentId);
        tie.Parameters.Add(new NpgsqlParameter { NpgsqlDbType = NpgsqlDbType.Array | NpgsqlDbType.Uuid, Value = ids.ToArray() });
        tie.Parameters.AddWithValue(document.Key);
        tie.Parameters.AddWithValue(recordId);
        tie.Parameters.AddWithValue(author);
        return await tie.ExecuteNonQueryAsync(cancel) == ids.Count;
    }

    /// <summary>
    /// The published attachments of a record and of its comments, in the order they arrived, with
    /// the removed ones as the mark they left. Without <paramref name="withInternal"/>, the ones
    /// of an internal note are not read at all.
    /// </summary>
    public async Task<List<Attachment>> ListAsync(
        DocumentDescription document, Guid recordId, bool withInternal, CancellationToken cancel = default)
    {
        await using var command = _dataSource.CreateCommand($"""
            SELECT {Columns} FROM core.attachment a LEFT JOIN core.comment c ON c.id = a.comment_id
            WHERE a.document_key = $1 AND a.record_id = $2 AND NOT a.is_pending{(withInternal ? "" : " AND c.is_internal IS NOT TRUE")}
            ORDER BY a.created_at, a.id
            """);
        command.Parameters.AddWithValue(document.Key);
        command.Parameters.AddWithValue(recordId);

        var attachments = new List<Attachment>();
        await using var reader = await command.ExecuteReaderAsync(cancel);
        while (await reader.ReadAsync(cancel)) attachments.Add(Read(reader));
        return attachments;
    }

    /// <summary>
    /// An attachment <paramref name="viewer"/> may take, with where its file is; or null: removed,
    /// of another record, waiting for the comment of somebody else, or of an internal note the
    /// viewer does not see. The answer never tells those apart.
    /// </summary>
    public async Task<(Attachment Attachment, string Path)?> FindAsync(
        DocumentDescription document, Guid recordId, Guid id, Guid viewer, bool withInternal, CancellationToken cancel = default)
    {
        await using var command = _dataSource.CreateCommand($"""
            SELECT {Columns}, c.is_internal FROM core.attachment a LEFT JOIN core.comment c ON c.id = a.comment_id
            WHERE a.id = $1 AND a.document_key = $2 AND a.record_id = $3 AND a.removed_at IS NULL
            """);
        command.Parameters.AddWithValue(id);
        command.Parameters.AddWithValue(document.Key);
        command.Parameters.AddWithValue(recordId);

        await using var reader = await command.ExecuteReaderAsync(cancel);
        if (!await reader.ReadAsync(cancel)) return null;
        var attachment = Read(reader);
        var isInternal = !reader.IsDBNull(10) && reader.GetBoolean(10);
        if ((attachment.IsPending && attachment.CreatedBy != viewer) || (isInternal && !withInternal)) return null;
        return (attachment, PathOf(attachment.Id));
    }

    /// <summary>
    /// Removes an attachment: the one who added it while it may comment, or whoever may change
    /// the record. Its file is deleted and its row stays as the mark of who removed it and when.
    /// One still waiting is discarded whole by whoever left it, and by nobody else.
    /// </summary>
    public async Task<RemoveStatus> RemoveAsync(
        DocumentDescription document, Guid recordId, Guid? onlyCreatedBy, Guid id, Guid caller, bool canComment, bool canUpdate,
        bool withInternal, CancellationToken cancel = default)
    {
        await using var connection = await _dataSource.OpenConnectionAsync(cancel);
        await using var transaction = await connection.BeginTransactionAsync(cancel);

        if (await DocumentStore.HoldAsync(connection, transaction, document, recordId, onlyCreatedBy, cancel) is not { } isFinal)
            return RemoveStatus.NotFound;

        Guid createdBy;
        bool isPending, isInternal;
        await using (var find = new NpgsqlCommand("""
            SELECT a.created_by, a.is_pending, c.is_internal FROM core.attachment a LEFT JOIN core.comment c ON c.id = a.comment_id
            WHERE a.id = $1 AND a.document_key = $2 AND a.record_id = $3 AND a.removed_at IS NULL FOR UPDATE OF a
            """, connection, transaction))
        {
            find.Parameters.AddWithValue(id);
            find.Parameters.AddWithValue(document.Key);
            find.Parameters.AddWithValue(recordId);
            await using var reader = await find.ExecuteReaderAsync(cancel);
            if (!await reader.ReadAsync(cancel)) return RemoveStatus.NotFound;
            (createdBy, isPending, isInternal) = (reader.GetGuid(0), reader.GetBoolean(1), !reader.IsDBNull(2) && reader.GetBoolean(2));
        }

        if (isPending)
        {
            // Nobody else knows it exists, and nothing of it was ever published: it leaves no trace.
            if (createdBy != caller) return RemoveStatus.NotFound;
            await ExecuteAsync(connection, transaction, "DELETE FROM core.attachment WHERE id = $1", cancel, id);
        }
        else
        {
            if (isInternal && !withInternal) return RemoveStatus.NotFound;
            if (isFinal) return RemoveStatus.Final;
            if (!canUpdate && !(canComment && createdBy == caller)) return RemoveStatus.Forbidden;
            await ExecuteAsync(
                connection, transaction, "UPDATE core.attachment SET removed_at = $2, removed_by = $3 WHERE id = $1", cancel, id, Now(), caller);
        }

        await transaction.CommitAsync(cancel);
        // After the row says so: a file that could not be deleted now goes at the next start.
        Delete(PathOf(id));
        return RemoveStatus.Done;
    }

    private static async Task ExecuteAsync(
        NpgsqlConnection connection, NpgsqlTransaction transaction, string sql, CancellationToken cancel, params object[] values)
    {
        await using var command = new NpgsqlCommand(sql, connection, transaction);
        foreach (var value in values) command.Parameters.AddWithValue(value);
        await command.ExecuteNonQueryAsync(cancel);
    }

    private static Attachment Read(NpgsqlDataReader reader) => new(
        reader.GetGuid(0), reader.IsDBNull(1) ? null : reader.GetGuid(1), reader.GetString(2), reader.GetString(3), reader.GetInt64(4),
        reader.GetFieldValue<DateTimeOffset>(5), reader.GetGuid(6), reader.GetBoolean(7),
        reader.IsDBNull(8) ? null : reader.GetFieldValue<DateTimeOffset>(8), reader.IsDBNull(9) ? null : reader.GetGuid(9));

    /// <summary>Deletes a file if it is there. What cannot be deleted is said in the log and left for the next start.</summary>
    public void Delete(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (Exception failure) when (failure is IOException or UnauthorizedAccessException)
        {
            _logger.LogWarning(failure, "Could not delete {File}", Path.GetFileName(path));
        }
    }

    public void Dispose() => _timer?.Dispose();
}
