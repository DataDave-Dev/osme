// SPDX-License-Identifier: LGPL-3.0-or-later
using System.Text;
using Npgsql;
using NpgsqlTypes;
using Osme.Core.Access;

namespace Osme.Core.Documents;

/// <summary>Who creates a record: the account of the session and the company of the installation.</summary>
public sealed record Author(Guid UserAccountId, Guid CompanyId);

public enum UpdateStatus
{
    Done,
    NotFound,
    /// <summary>The record already has another version than the one the caller read.</summary>
    Conflict,
    /// <summary>Whoever decides what changes refused the change; nothing was stored.</summary>
    Refused,
}

public sealed record UpdateOutcome(UpdateStatus Status, Dictionary<string, object?>? Record = null);

/// <summary>
/// Given the record as it is, with the row locked, what a change leaves different; null to refuse
/// it. <paramref name="accepts"/> answers, in the same transaction, whether an account may be
/// pointed at by a field of this document.
/// </summary>
public delegate ValueTask<IReadOnlyDictionary<string, string?>?> DecideChanges(
    IReadOnlyDictionary<string, string?> current, Func<Guid, ValueTask<bool>> accepts, CancellationToken cancel);

/// <summary>
/// The only place that writes SQL for documents. Names come from validated declarations and are
/// quoted; every value travels as a parameter.
/// </summary>
public sealed class DocumentStore(NpgsqlDataSource dataSource, TimeProvider? clock = null)
{
    private readonly TimeProvider _clock = clock ?? TimeProvider.System;
    private readonly Lock _instants = new();
    private DateTimeOffset _last;

    /// <summary>
    /// The instant of a creation or a change: the one of the clock, and always after the one
    /// before, so that "newest first" never depends on two of them falling on the same instant.
    /// </summary>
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

    // ponytail: fixed cap, newest first. Filters, sorting and paging arrive when a screen asks for them.
    private const int ListLimit = 100;

    // Every document table points at the core, which is always installed (base-de-datos.md, section 6).
    private static readonly (string Column, string Target)[] CoreReferences =
    [
        ("company_id", "core.company"), ("created_by", "core.user_account"), ("updated_by", "core.user_account"),
    ];

    /// <summary>
    /// Creates the schema, the table, any missing column and the missing foreign keys to the core,
    /// each with its index. Never drops or alters what exists; rows with those columns empty stay as they are.
    /// </summary>
    public async Task EnsureStructureAsync(DocumentDescription document, CancellationToken cancel = default)
    {
        var table = Table(document);
        await using var connection = await dataSource.OpenConnectionAsync(cancel);
        await using var transaction = await connection.BeginTransactionAsync(cancel);

        await using (var exists = new NpgsqlCommand("SELECT to_regclass($1) IS NOT NULL", connection, transaction))
        {
            exists.Parameters.AddWithValue(table);
            var existed = (bool)(await exists.ExecuteScalarAsync(cancel))!;

            var sql = new StringBuilder();
            sql.Append($"CREATE SCHEMA IF NOT EXISTS {Quote(document.Package)};");
            sql.Append($"""
                CREATE TABLE IF NOT EXISTS {table} (
                    id          uuid        NOT NULL,
                    company_id  uuid,
                    created_at  timestamptz NOT NULL,
                    created_by  uuid,
                    updated_at  timestamptz NOT NULL,
                    updated_by  uuid,
                    version     integer     NOT NULL DEFAULT 1,
                    custom      jsonb       NOT NULL DEFAULT '{"{}"}',
                    CONSTRAINT {Quote("pk_" + document.Name)} PRIMARY KEY (id)
                );
                """);
            foreach (var field in Declared(document))
                sql.Append($"ALTER TABLE {table} ADD COLUMN IF NOT EXISTS {ColumnDefinition(document, field, existed)};");

            await using var ddl = new NpgsqlCommand(sql.ToString(), connection, transaction);
            await ddl.ExecuteNonQueryAsync(cancel);
        }

        // The fields that point at an account, like the fixed columns that do.
        var references = CoreReferences.Concat(
            document.Fields.Where(f => f.Type == FieldType.Account).Select(f => (f.Name, "core.user_account")));
        foreach (var (column, target) in references)
        {
            // There is no ADD CONSTRAINT IF NOT EXISTS: look first.
            var constraint = $"fk_{document.Name}__{column}";
            await using (var find = new NpgsqlCommand(
                "SELECT 1 FROM pg_constraint WHERE conrelid = to_regclass($1) AND conname = $2", connection, transaction))
            {
                find.Parameters.AddWithValue(table);
                find.Parameters.AddWithValue(constraint);
                if (await find.ExecuteScalarAsync(cancel) is not null) continue;
            }

            await using var add = new NpgsqlCommand($"""
                ALTER TABLE {table} ADD CONSTRAINT {Quote(constraint)} FOREIGN KEY ({Quote(column)}) REFERENCES {target} (id);
                CREATE INDEX IF NOT EXISTS {Quote($"ix_{document.Name}__{column}")} ON {table} ({Quote(column)});
                """, connection, transaction);
            await add.ExecuteNonQueryAsync(cancel);
        }

        await transaction.CommitAsync(cancel);
    }

    /// <summary>The author and the company are filled here, from the session; the caller cannot set them.</summary>
    public async Task<Dictionary<string, object?>> InsertAsync(
        DocumentDescription document, IReadOnlyDictionary<string, string?> values, Author? author = null,
        CancellationToken cancel = default)
    {
        var fields = Declared(document).ToList();
        var now = Now();
        var id = Guid.CreateVersion7(now);

        var columns = string.Join(", ", fields.Select(f => Quote(f.Name)));
        var parameters = string.Join(", ", fields.Select((_, i) => $"${i + 5}"));
        var sql = $"INSERT INTO {Table(document)} (id, created_at, updated_at, created_by, updated_by, company_id"
            + $"{(fields.Count > 0 ? ", " + columns : "")}) "
            + $"VALUES ($1, $2, $2, $3, $3, $4{(fields.Count > 0 ? ", " + parameters : "")})";

        await using var connection = await dataSource.OpenConnectionAsync(cancel);
        await using var transaction = await connection.BeginTransactionAsync(cancel);
        await using (var command = new NpgsqlCommand(sql, connection, transaction))
        {
            command.Parameters.AddWithValue(id);
            command.Parameters.AddWithValue(now);
            command.Parameters.Add(new NpgsqlParameter { NpgsqlDbType = NpgsqlDbType.Uuid, Value = (object?)author?.UserAccountId ?? DBNull.Value });
            command.Parameters.Add(new NpgsqlParameter { NpgsqlDbType = NpgsqlDbType.Uuid, Value = (object?)author?.CompanyId ?? DBNull.Value });
            foreach (var field in fields)
                command.Parameters.Add(Parameter(field, values.GetValueOrDefault(field.Name)));
            await command.ExecuteNonQueryAsync(cancel);
        }

        // What the record was born with; what stayed empty is not a change.
        List<FieldChange> born = [.. fields
            .Where(f => values.GetValueOrDefault(f.Name) is not null)
            .Select(f => new FieldChange(f.Name, null, values[f.Name]))];
        await ChangeLog.AppendAsync(connection, transaction, document, id, ChangeLog.Create, born, author, now, cancel);

        var record = await ReadOneAsync(connection, transaction, document, id, cancel);
        await transaction.CommitAsync(cancel);
        return record;
    }

    /// <summary>
    /// Changes a record only if it still has the version the caller read. The row is locked while
    /// <paramref name="decide"/> looks at it, so of two changes that arrive at once the second
    /// finds the version of the first. With <paramref name="onlyCreatedBy"/>, somebody else's
    /// record is as absent as one that does not exist. A change that leaves everything as it was
    /// stores nothing.
    /// </summary>
    public async Task<UpdateOutcome> UpdateAsync(
        DocumentDescription document, Guid id, int version, DecideChanges decide, Guid? onlyCreatedBy = null,
        Author? author = null, CancellationToken cancel = default)
    {
        var fields = Declared(document).ToList();
        await using var connection = await dataSource.OpenConnectionAsync(cancel);
        await using var transaction = await connection.BeginTransactionAsync(cancel);

        var current = new Dictionary<string, string?>();
        await using (var find = new NpgsqlCommand(
            $"SELECT version{string.Concat(fields.Select(f => ", " + Quote(f.Name)))} FROM {Table(document)} "
            + $"WHERE id = $1{(onlyCreatedBy is null ? "" : " AND created_by = $2")} FOR UPDATE", connection, transaction))
        {
            find.Parameters.AddWithValue(id);
            if (onlyCreatedBy is { } owner) find.Parameters.AddWithValue(owner);
            await using var reader = await find.ExecuteReaderAsync(cancel);
            if (!await reader.ReadAsync(cancel)) return new UpdateOutcome(UpdateStatus.NotFound);
            if (reader.GetInt32(0) != version) return new UpdateOutcome(UpdateStatus.Conflict);
            for (var i = 0; i < fields.Count; i++)
                current[fields[i].Name] = reader.IsDBNull(i + 1) ? null : reader.GetValue(i + 1).ToString();
        }

        var permission = PermissionCatalog.UpdateOf(document);
        ValueTask<bool> Accepts(Guid account) => new(Accounts.HoldsAsync(connection, transaction, account, permission, cancel));
        if (await decide(current, Accepts, cancel) is not { } decided) return new UpdateOutcome(UpdateStatus.Refused);

        var changed = fields.Where(f => decided.TryGetValue(f.Name, out var value) && value != current[f.Name]).ToList();
        if (changed.Count > 0)
        {
            var assignments = string.Concat(changed.Select((f, i) => $", {Quote(f.Name)} = ${i + 4}"));
            await using var update = new NpgsqlCommand(
                $"UPDATE {Table(document)} SET updated_at = $2, updated_by = $3, version = version + 1{assignments} WHERE id = $1",
                connection, transaction);
            var now = Now();
            update.Parameters.AddWithValue(id);
            update.Parameters.AddWithValue(now);
            update.Parameters.Add(new NpgsqlParameter { NpgsqlDbType = NpgsqlDbType.Uuid, Value = (object?)author?.UserAccountId ?? DBNull.Value });
            foreach (var field in changed)
                update.Parameters.Add(Parameter(field, decided[field.Name]));
            await update.ExecuteNonQueryAsync(cancel);

            List<FieldChange> changes = [.. changed.Select(f => new FieldChange(f.Name, current[f.Name], decided[f.Name]))];
            await ChangeLog.AppendAsync(connection, transaction, document, id, ChangeLog.Update, changes, author, now, cancel);
        }

        var record = await ReadOneAsync(connection, transaction, document, id, cancel);
        await transaction.CommitAsync(cancel);
        return new UpdateOutcome(UpdateStatus.Done, record);
    }

    private static async Task<Dictionary<string, object?>> ReadOneAsync(
        NpgsqlConnection connection, NpgsqlTransaction transaction, DocumentDescription document, Guid id, CancellationToken cancel)
    {
        await using var read = new NpgsqlCommand($"{Select(document)} WHERE id = $1", connection, transaction);
        read.Parameters.AddWithValue(id);
        return (await ReadAsync(read, document, cancel)).Single();
    }

    /// <summary>Every value of a declared field is kept as text, except the account a field points at.</summary>
    private static NpgsqlParameter Parameter(FieldDescription field, string? value) => field.Type == FieldType.Account
        ? new NpgsqlParameter { NpgsqlDbType = NpgsqlDbType.Uuid, Value = value is null ? DBNull.Value : Guid.Parse(value) }
        : new NpgsqlParameter { NpgsqlDbType = NpgsqlDbType.Text, Value = (object?)value ?? DBNull.Value };

    /// <summary>
    /// Holds a record for what is added to it without changing it (a comment, an attachment):
    /// until the transaction ends nobody changes its state. Null when it does not exist or is not
    /// one <paramref name="onlyCreatedBy"/> created; otherwise, whether it is in a final state.
    /// </summary>
    internal static async Task<bool?> HoldAsync(
        NpgsqlConnection connection, NpgsqlTransaction transaction, DocumentDescription document, Guid id, Guid? onlyCreatedBy,
        CancellationToken cancel)
    {
        var hasStates = document.States is not null;
        await using var hold = new NpgsqlCommand(
            $"SELECT {(hasStates ? Quote(DocumentModelBuilder.Status) : "NULL::text")} FROM {Table(document)} "
            + $"WHERE id = $1{(onlyCreatedBy is null ? "" : " AND created_by = $2")} FOR SHARE", connection, transaction);
        hold.Parameters.AddWithValue(id);
        if (onlyCreatedBy is { } owner) hold.Parameters.AddWithValue(owner);

        await using var reader = await hold.ExecuteReaderAsync(cancel);
        if (!await reader.ReadAsync(cancel)) return null;
        var status = reader.IsDBNull(0) ? null : reader.GetString(0);
        return document.States?.Any(state => state.IsFinal && state.Value == status) == true;
    }

    /// <summary>
    /// The record, or null. With <paramref name="onlyCreatedBy"/>, only when that account created it:
    /// somebody else's record is as absent as one that does not exist.
    /// </summary>
    public async Task<Dictionary<string, object?>?> GetAsync(
        DocumentDescription document, Guid id, Guid? onlyCreatedBy = null, CancellationToken cancel = default)
    {
        await using var command = dataSource.CreateCommand(
            $"{Select(document)} WHERE id = $1{(onlyCreatedBy is null ? "" : " AND created_by = $2")}");
        command.Parameters.AddWithValue(id);
        if (onlyCreatedBy is { } owner) command.Parameters.AddWithValue(owner);
        return (await ReadAsync(command, document, cancel)).SingleOrDefault();
    }

    /// <summary>Newest first. With <paramref name="onlyCreatedBy"/>, only the records that account created.</summary>
    public async Task<List<Dictionary<string, object?>>> ListAsync(
        DocumentDescription document, Guid? onlyCreatedBy = null, CancellationToken cancel = default)
    {
        await using var command = dataSource.CreateCommand(
            $"{Select(document)}{(onlyCreatedBy is null ? "" : " WHERE created_by = $1")} ORDER BY created_at DESC, id DESC LIMIT {ListLimit}");
        if (onlyCreatedBy is { } owner) command.Parameters.AddWithValue(owner);
        return await ReadAsync(command, document, cancel);
    }

    private static IEnumerable<FieldDescription> Declared(DocumentDescription document) =>
        document.Fields.Where(f => !DocumentModelBuilder.FixedColumns.Contains(f.Name));

    private static IEnumerable<FieldDescription> AccountFields(DocumentDescription document) =>
        document.Fields.Where(f => f.Type == FieldType.Account);

    private static string AccountNameColumn(int index) => $"account_name_{index}";

    /// <summary>
    /// The record, and next to each account a field points at, its name: whoever sees the record
    /// sees who it is, without the list of accounts.
    /// </summary>
    private static string Select(DocumentDescription document) =>
        $"SELECT id, version, {string.Join(", ", document.Fields.Select(f => Quote(f.Name)))}"
        + string.Concat(AccountFields(document).Select((f, i) =>
            $", (SELECT {Accounts.NameSql} FROM core.user_account WHERE core.user_account.id = t.{Quote(f.Name)}) AS {AccountNameColumn(i)}"))
        + $" FROM {Table(document)} t";

    private static async Task<List<Dictionary<string, object?>>> ReadAsync(
        NpgsqlCommand command, DocumentDescription document, CancellationToken cancel)
    {
        var accounts = AccountFields(document).Select(f => f.Name).ToList();
        var rows = new List<Dictionary<string, object?>>();
        await using var reader = await command.ExecuteReaderAsync(cancel);
        while (await reader.ReadAsync(cancel))
        {
            var row = new Dictionary<string, object?>(reader.FieldCount);
            for (var i = 0; i < reader.FieldCount; i++)
                row[reader.GetName(i)] = reader.IsDBNull(i) ? null : reader.GetValue(i);

            for (var i = 0; i < accounts.Count; i++)
            {
                row.Remove(AccountNameColumn(i), out var name);
                if (row[accounts[i]] is Guid id) row[accounts[i]] = new AccountReference(id, (string?)name);
            }
            rows.Add(row);
        }
        return rows;
    }

    private static string ColumnDefinition(DocumentDescription document, FieldDescription field, bool tableExisted)
    {
        if (field.Type == FieldType.Account) return $"{Quote(field.Name)} uuid";

        var sql = new StringBuilder($"{Quote(field.Name)} text");

        // A column added to a table that already has rows can only be NOT NULL if it has a default.
        if (field.Required && (!tableExisted || field.Default is not null)) sql.Append(" NOT NULL");
        if (field.Default is not null) sql.Append($" DEFAULT {Literal(field.Default)}");

        // ponytail: the check is written once, with the column. Changing the options of a declared
        // field later needs a versioned migration (base-de-datos.md, section 11).
        // The states of a document get no check: the customer will add their own (entrega 0.5).
        if (field.Type == FieldType.Option && field.Options is { } options)
            sql.Append($" CONSTRAINT {Quote($"ck_{document.Name}__{field.Name}")} "
                + $"CHECK ({Quote(field.Name)} IN ({string.Join(", ", options.Select(o => Literal(o.Value)))}))");

        return sql.ToString();
    }

    private static string Table(DocumentDescription document) => $"{Quote(document.Package)}.{Quote(document.Name)}";

    private static string Quote(string identifier)
    {
        if (!DocumentModelBuilder.IsIdentifier(identifier))
            throw new ArgumentException($"'{identifier}' is not a valid database name.");
        return $"\"{identifier}\"";
    }

    // DDL cannot take parameters. These values come from package declarations, never from a request.
    private static string Literal(string value) => $"'{value.Replace("'", "''")}'";
}
