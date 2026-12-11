// SPDX-License-Identifier: LGPL-3.0-or-later
using System.Collections.Concurrent;
using System.Text;
using Microsoft.Extensions.Logging;
using Npgsql;
using NpgsqlTypes;
using Osme.Core.Access;
using Osme.Core.Packages;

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

/// <param name="Errors">When the store itself refused: what it found wrong, field by field.</param>
/// <param name="Refusal">When the store refused the whole action: the code of why.</param>
public sealed record UpdateOutcome(
    UpdateStatus Status, Dictionary<string, object?>? Record = null, IReadOnlyList<FieldError>? Errors = null, string? Refusal = null);

/// <summary>What was sent cannot be stored, for something only the database knows: a name already taken, a value that is not there.</summary>
public sealed class DocumentRejectedException(IReadOnlyList<FieldError> errors) : Exception("The record was rejected.")
{
    public IReadOnlyList<FieldError> Errors { get; } = errors;
}

/// <summary>The value of a catalog a field points at, as whoever sees the record sees it: its name and its tone.</summary>
public sealed record ValueReference(Guid Id, string? Name, string? Tone);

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
public sealed partial class DocumentStore(NpgsqlDataSource dataSource, TimeProvider? clock = null)
{
    // Every instant after the one before: "newest first" never depends on two of them falling together.
    private readonly OrderedClock _clock = OrderedClock.Over(clock);

    // ponytail: fixed cap, newest first. Filters, sorting and paging arrive when a screen asks for them.
    // A catalog is given whole: its order is the point of it (change 0-3-2, decision 21); search and paging are of entrega 0.4.
    private const int ListLimit = 100;

    // Every document table points at the core, which is always installed (base-de-datos.md, section 6).
    private static readonly (string Column, string Target)[] CoreReferences =
    [
        ("company_id", "core.company"), ("created_by", "core.user_account"), ("updated_by", "core.user_account"),
    ];

    // The same one the factory roles are created under: two servers starting at once take turns.
    private const long StructureLock = Roles.SeedLock;

    // What this store has been told about: a record that points at a catalog shows the tone its catalog declares.
    private readonly ConcurrentDictionary<string, DocumentDescription> _known = new();
    private IReadOnlyDictionary<string, PackageTranslations> _translations = new Dictionary<string, PackageTranslations>();

    public void SetTranslations(IEnumerable<LoadedPackage> packages) =>
        _translations = packages.ToDictionary(p => p.Manifest.Name, p => p.EffectiveTranslations, StringComparer.Ordinal);

    private string TranslateOrigin(string? origin, bool isRenamed, string storedName, string lang)
    {
        if (isRenamed || string.IsNullOrEmpty(origin)) return storedName;
        var parts = origin.Split('.', 3);
        if (parts.Length != 3 || !_translations.TryGetValue(parts[0], out var tr)) return storedName;
        return tr.Get(lang, $"docs.{parts[1]}.values.{parts[2]}", storedName);
    }

    private bool MatchesAnyFactoryTranslation(string? origin, string candidate)
    {
        if (string.IsNullOrEmpty(origin)) return false;
        var parts = origin.Split('.', 3);
        if (parts.Length != 3 || !_translations.TryGetValue(parts[0], out var tr)) return false;
        var key = $"docs.{parts[1]}.values.{parts[2]}";
        return tr.AllTranslationsOf(key).Any(t => string.Equals(t, candidate, StringComparison.OrdinalIgnoreCase));
    }

    private async Task<bool> HasFactoryNameConflictAsync(
        NpgsqlConnection connection, NpgsqlTransaction transaction, DocumentDescription catalog, string name, Guid? excludeId, CancellationToken cancel)
    {
        await using var cmd = new NpgsqlCommand(
            $"SELECT {DocumentModelBuilder.Origin} FROM {Table(catalog)} "
            + $"WHERE {DocumentModelBuilder.Origin} IS NOT NULL AND NOT {DocumentModelBuilder.IsRenamed}"
            + (excludeId is null ? "" : " AND id <> $1"),
            connection, transaction);
        if (excludeId is { } id) cmd.Parameters.AddWithValue(id);
        await using var reader = await cmd.ExecuteReaderAsync(cancel);
        while (await reader.ReadAsync(cancel))
        {
            if (MatchesAnyFactoryTranslation(reader.GetString(0), name)) return true;
        }
        return false;
    }

    public Task EnsureStructureAsync(DocumentDescription document, CancellationToken cancel = default) =>
        EnsureStructureAsync([document], null, cancel);

    /// <summary>
    /// Creates the schema, the table, any missing column and the missing foreign keys of each
    /// document, each with its index; the catalogs first, with the values they arrive with, so
    /// what points at them finds them. Never drops or alters what exists, except the one field a
    /// reference says it replaces. All of it or nothing, and one server at a time.
    /// </summary>
    public async Task EnsureStructureAsync(
        IReadOnlyList<DocumentDescription> documents, ILogger? logger = null, CancellationToken cancel = default)
    {
        foreach (var document in documents) _known[document.Key] = document;

        await using var connection = await dataSource.OpenConnectionAsync(cancel);
        await using var transaction = await connection.BeginTransactionAsync(cancel);
        await using (var turn = new NpgsqlCommand("SELECT pg_advisory_xact_lock($1)", connection, transaction))
        {
            turn.Parameters.AddWithValue(StructureLock);
            await turn.ExecuteNonQueryAsync(cancel);
        }

        // What each step says it did is said once it is done for good.
        var done = new AfterCommit();
        try
        {
            foreach (var document in documents.OrderBy(d => !d.IsCatalog))
            {
                await EnsureTableAsync(connection, transaction, document, cancel);
                if (document.IsCatalog) await SeedAsync(connection, transaction, document, done, cancel);
                foreach (var field in References(document))
                    await EnsureReferenceAsync(connection, transaction, document, field, done, cancel);
            }
            await transaction.CommitAsync(cancel);
        }
        catch (Exception failure) when (failure is not OperationCanceledException)
        {
            // Nothing was changed; whoever starts the server reads why in its log.
            logger?.LogError(failure, "The structure of the documents was left as it was: {Reason}", failure.Message);
            throw;
        }
        // Outside: a log that fails now does not say that nothing was changed.
        done.SayTo(logger);
    }

    /// <summary>What a start did, kept until its transaction is committed: an undone step leaves no line saying it happened.</summary>
    private sealed class AfterCommit : ILogger
    {
        private readonly List<Action<ILogger>> _said = [];

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            _said.Add(logger => logger.Log(logLevel, eventId, state, exception, formatter));

        public void SayTo(ILogger? logger)
        {
            if (logger is null) return;
            foreach (var say in _said) say(logger);
        }
    }

    /// <summary>
    /// Only what is missing is asked of the database: a start with nothing to change takes no table,
    /// so it never waits for a request that is writing records, nor makes one wait.
    /// </summary>
    private const string IndexMark = "index ";

    private static async Task EnsureTableAsync(
        NpgsqlConnection connection, NpgsqlTransaction transaction, DocumentDescription document, CancellationToken cancel)
    {
        var table = Table(document);
        var has = new HashSet<string>();
        await using (var look = new NpgsqlCommand(
            "SELECT column_name::text FROM information_schema.columns WHERE table_schema = $1 AND table_name = $2 "
            // A column and an index may be named alike: the indexes go apart, behind a mark no name can have.
            + $"UNION ALL SELECT '{IndexMark}' || indexname FROM pg_indexes WHERE schemaname = $1 AND tablename = $2", connection, transaction))
        {
            look.Parameters.AddWithValue(document.Package);
            look.Parameters.AddWithValue(document.Name);
            await using var reader = await look.ExecuteReaderAsync(cancel);
            while (await reader.ReadAsync(cancel)) has.Add(reader.GetString(0));
        }
        {
            // A table without columns is no table of the engine: "id" tells whether it was there.
            var existed = has.Contains("id");

            var sql = new StringBuilder();
            if (!existed) sql.Append($"CREATE SCHEMA IF NOT EXISTS {Quote(document.Package)};");
            if (!existed) sql.Append($"""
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
            foreach (var field in Declared(document).Where(f => !has.Contains(f.Name)))
                sql.Append($"ALTER TABLE {table} ADD COLUMN IF NOT EXISTS {ColumnDefinition(document, field, existed)};");
            if (document.IsCatalog)
                foreach (var (_, piece) in CatalogStructure(document).Where(p => !has.Contains(p.Name))) sql.Append(piece);

            if (sql.Length > 0)
            {
                await using var ddl = new NpgsqlCommand(sql.ToString(), connection, transaction);
                await ddl.ExecuteNonQueryAsync(cancel);
            }
        }

        // The fields that point at an account or at a value of a catalog, like the fixed columns that point at the core.
        var references = CoreReferences
            .Concat(document.Fields.Where(f => f.Type == FieldType.Account).Select(f => (f.Name, "core.user_account")))
            .Concat(References(document).Select(f => (f.Name, TableOf(f.Reference!))));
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
    }

    /// <summary>
    /// The author and the company are filled here, from the session; the caller cannot set them.
    /// A value of a catalog is born active, last and not the default. What only the database
    /// can tell is wrong (a name already taken, a reference to no value) comes as a
    /// <see cref="DocumentRejectedException"/>, and nothing is stored.
    /// </summary>
    public async Task<Dictionary<string, object?>> InsertAsync(
        DocumentDescription document, IReadOnlyDictionary<string, string?> values, Author? author = null,
        CancellationToken cancel = default, string lang = PackageTranslations.Spanish)
    {
        var fields = Declared(document).ToList();
        var now = _clock.GetUtcNow();
        var id = Guid.CreateVersion7(now);

        await using var connection = await dataSource.OpenConnectionAsync(cancel);
        await using var transaction = await connection.BeginTransactionAsync(cancel);
        if (document.IsCatalog)
        {
            await TakeCatalogAsync(connection, transaction, document, cancel);
            if (values.TryGetValue(DocumentModelBuilder.Name, out var newName) && newName is not null
                && await HasFactoryNameConflictAsync(connection, transaction, document, newName, null, cancel))
            {
                throw new DocumentRejectedException([new FieldError(DocumentModelBuilder.Name, DocumentValidator.NameTaken)]);
            }
        }

        // What a reference ends up pointing at: what was sent, or the default of its catalog.
        var stored = new Dictionary<string, string?>(values);
        var errors = new List<FieldError>();
        foreach (var field in References(document).OrderBy(f => values.GetValueOrDefault(f.Name) is not null))
            stored[field.Name] = await PointedAsync(connection, transaction, field, values.GetValueOrDefault(field.Name), errors, cancel);
        if (errors.Count > 0) throw new DocumentRejectedException(errors);

        var columns = string.Concat(fields.Select(f => ", " + Quote(f.Name)));
        var parameters = string.Concat(fields.Select((_, i) => $", ${i + 5}"));
        var sql = $"INSERT INTO {Table(document)} (id, created_at, updated_at, created_by, updated_by, company_id{columns}"
            + $"{(document.IsCatalog ? $", {DocumentModelBuilder.Position}" : "")}) "
            + $"VALUES ($1, $2, $2, $3, $3, $4{parameters}{(document.IsCatalog ? $", ({NextPosition(document)})" : "")})";
        await using (var command = new NpgsqlCommand(sql, connection, transaction))
        {
            command.Parameters.AddWithValue(id);
            command.Parameters.AddWithValue(now);
            command.Parameters.Add(new NpgsqlParameter { NpgsqlDbType = NpgsqlDbType.Uuid, Value = (object?)author?.UserAccountId ?? DBNull.Value });
            command.Parameters.Add(new NpgsqlParameter { NpgsqlDbType = NpgsqlDbType.Uuid, Value = (object?)author?.CompanyId ?? DBNull.Value });
            foreach (var field in fields)
                command.Parameters.Add(Parameter(field, stored.GetValueOrDefault(field.Name)));
            try
            {
                await command.ExecuteNonQueryAsync(cancel);
            }
            catch (PostgresException taken) when (IsNameTaken(document, taken))
            {
                throw new DocumentRejectedException([new FieldError(DocumentModelBuilder.Name, DocumentValidator.NameTaken)]);
            }
        }

        // What the record was born with; what stayed empty is not a change.
        List<FieldChange> born = [.. fields
            .Where(f => stored.GetValueOrDefault(f.Name) is not null)
            .Select(f => new FieldChange(f.Name, null, stored[f.Name]))];
        await ChangeLog.AppendAsync(connection, transaction, document, id, ChangeLog.Create, born, author, now, cancel);

        var record = await ReadOneAsync(connection, transaction, document, id, cancel, lang);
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
        Author? author = null, CancellationToken cancel = default, string lang = PackageTranslations.Spanish)
    {
        var fields = Declared(document).ToList();
        await using var connection = await dataSource.OpenConnectionAsync(cancel);
        await using var transaction = await connection.BeginTransactionAsync(cancel);
        // Before its row, like every action on a catalog: taken the other way round, the two would wait for each other.
        if (document.IsCatalog) await TakeCatalogAsync(connection, transaction, document, cancel);

        var current = new Dictionary<string, string?>();
        string? currentOrigin = null;
        var currentIsRenamed = false;
        await using (var find = new NpgsqlCommand(
            $"SELECT version{string.Concat(fields.Select(f => ", " + Quote(f.Name)))}"
            + (document.IsCatalog ? $", {DocumentModelBuilder.Origin}, {DocumentModelBuilder.IsRenamed}" : "")
            + $" FROM {Table(document)} "
            + $"WHERE id = $1{(onlyCreatedBy is null ? "" : " AND created_by = $2")} FOR UPDATE", connection, transaction))
        {
            find.Parameters.AddWithValue(id);
            if (onlyCreatedBy is { } owner) find.Parameters.AddWithValue(owner);
            await using var reader = await find.ExecuteReaderAsync(cancel);
            if (!await reader.ReadAsync(cancel)) return new UpdateOutcome(UpdateStatus.NotFound);
            if (reader.GetInt32(0) != version) return new UpdateOutcome(UpdateStatus.Conflict);
            for (var i = 0; i < fields.Count; i++)
                current[fields[i].Name] = reader.IsDBNull(i + 1) ? null : reader.GetValue(i + 1).ToString();
            if (document.IsCatalog)
            {
                currentOrigin = reader.IsDBNull(fields.Count + 1) ? null : reader.GetString(fields.Count + 1);
                currentIsRenamed = reader.GetBoolean(fields.Count + 2);
            }
        }

        var permission = PermissionCatalog.UpdateOf(document);
        ValueTask<bool> Accepts(Guid account) => new(Accounts.HoldsAsync(connection, transaction, account, permission, cancel));
        if (await decide(current, Accepts, cancel) is not { } sent) return new UpdateOutcome(UpdateStatus.Refused);

        // A reference that changes ends up at an active value, or at the default of its catalog
        // when it is required and comes empty. What the record already pointed at is not looked at again.
        var decided = new Dictionary<string, string?>(sent);
        if (document.IsCatalog && !currentIsRenamed && currentOrigin is not null
            && decided.TryGetValue(DocumentModelBuilder.Name, out var sentName) && sentName is not null
            && (sentName == current[DocumentModelBuilder.Name] || MatchesAnyFactoryTranslation(currentOrigin, sentName)))
        {
            decided[DocumentModelBuilder.Name] = current[DocumentModelBuilder.Name];
        }
        var errors = new List<FieldError>();
        foreach (var field in References(document).OrderBy(f => sent.GetValueOrDefault(f.Name) is not null))
            if (decided.TryGetValue(field.Name, out var pointed) && pointed != current[field.Name])
                decided[field.Name] = await PointedAsync(connection, transaction, field, pointed, errors, cancel);
        if (errors.Count > 0) return new UpdateOutcome(UpdateStatus.Refused, Errors: errors);

        var changed = fields.Where(f => decided.TryGetValue(f.Name, out var value) && value != current[f.Name]).ToList();
        if (changed.Count > 0)
        {
            if (document.IsCatalog && changed.Any(f => f.Name == DocumentModelBuilder.Name)
                && decided[DocumentModelBuilder.Name] is { } updatedName
                && await HasFactoryNameConflictAsync(connection, transaction, document, updatedName, id, cancel))
            {
                return new UpdateOutcome(
                    UpdateStatus.Refused, Errors: [new FieldError(DocumentModelBuilder.Name, DocumentValidator.NameTaken)]);
            }
            var assignments = string.Concat(changed.Select((f, i) => $", {Quote(f.Name)} = ${i + 4}"));
            // A factory value whose name the customer changes is from then on a text of the customer (decision 0022, point 10).
            if (document.IsCatalog && changed.Any(f => f.Name == DocumentModelBuilder.Name))
                assignments += $", {DocumentModelBuilder.IsRenamed} = {DocumentModelBuilder.Origin} IS NOT NULL";
            await using var update = new NpgsqlCommand(
                $"UPDATE {Table(document)} SET updated_at = $2, updated_by = $3, version = version + 1{assignments} WHERE id = $1",
                connection, transaction);
            var now = _clock.GetUtcNow();
            update.Parameters.AddWithValue(id);
            update.Parameters.AddWithValue(now);
            update.Parameters.Add(new NpgsqlParameter { NpgsqlDbType = NpgsqlDbType.Uuid, Value = (object?)author?.UserAccountId ?? DBNull.Value });
            foreach (var field in changed)
                update.Parameters.Add(Parameter(field, decided[field.Name]));
            try
            {
                await update.ExecuteNonQueryAsync(cancel);
            }
            catch (PostgresException taken) when (IsNameTaken(document, taken))
            {
                return new UpdateOutcome(
                    UpdateStatus.Refused, Errors: [new FieldError(DocumentModelBuilder.Name, DocumentValidator.NameTaken)]);
            }

            List<FieldChange> changes = [.. changed.Select(f => new FieldChange(f.Name, current[f.Name], decided[f.Name]))];
            await ChangeLog.AppendAsync(connection, transaction, document, id, ChangeLog.Update, changes, author, now, cancel);
        }

        var record = await ReadOneAsync(connection, transaction, document, id, cancel, lang);
        await transaction.CommitAsync(cancel);
        return new UpdateOutcome(UpdateStatus.Done, record);
    }

    private async Task<Dictionary<string, object?>> ReadOneAsync(
        NpgsqlConnection connection, NpgsqlTransaction transaction, DocumentDescription document, Guid id, CancellationToken cancel,
        string lang = PackageTranslations.Spanish)
    {
        await using var read = new NpgsqlCommand($"{Select(document)} WHERE id = $1", connection, transaction);
        read.Parameters.AddWithValue(id);
        return (await ReadAsync(read, document, cancel, lang)).Single();
    }

    /// <summary>Every value of a declared field is kept as text, except the account or the value of a catalog a field points at.</summary>
    private static NpgsqlParameter Parameter(FieldDescription field, string? value) => field.Type is FieldType.Account or FieldType.Reference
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
        DocumentDescription document, Guid id, Guid? onlyCreatedBy = null, CancellationToken cancel = default, string lang = PackageTranslations.Spanish)
    {
        await using var command = dataSource.CreateCommand(
            $"{Select(document)} WHERE id = $1{(onlyCreatedBy is null ? "" : " AND created_by = $2")}");
        command.Parameters.AddWithValue(id);
        if (onlyCreatedBy is { } owner) command.Parameters.AddWithValue(owner);
        return (await ReadAsync(command, document, cancel, lang)).SingleOrDefault();
    }

    /// <summary>
    /// Newest first; the values of a catalog, in the order of the catalog. With
    /// <paramref name="onlyCreatedBy"/>, only the records that account created.
    /// </summary>
    public async Task<List<Dictionary<string, object?>>> ListAsync(
        DocumentDescription document, Guid? onlyCreatedBy = null, CancellationToken cancel = default, string lang = PackageTranslations.Spanish)
    {
        await using var command = dataSource.CreateCommand(
            $"{Select(document)}{(onlyCreatedBy is null ? "" : " WHERE created_by = $1")} "
            + $"ORDER BY {(document.IsCatalog ? $"{DocumentModelBuilder.Position}, id" : $"created_at DESC, id DESC LIMIT {ListLimit}")}");
        if (onlyCreatedBy is { } owner) command.Parameters.AddWithValue(owner);
        return await ReadAsync(command, document, cancel, lang);
    }

    private static IEnumerable<FieldDescription> Declared(DocumentDescription document) =>
        document.Fields.Where(f => !DocumentModelBuilder.FixedColumns.Contains(f.Name));

    private static IEnumerable<FieldDescription> AccountFields(DocumentDescription document) =>
        document.Fields.Where(f => f.Type == FieldType.Account);

    private static IEnumerable<FieldDescription> References(DocumentDescription document) =>
        document.Fields.Where(f => f.Type == FieldType.Reference);

    private static string AccountNameColumn(int index) => $"account_name_{index}";
    private static string ValueNameColumn(int index) => $"value_name_{index}";
    private static string ValueToneColumn(int index) => $"value_tone_{index}";
    private static string ValueOriginColumn(int index) => $"value_origin_{index}";
    private static string ValueRenamedColumn(int index) => $"value_renamed_{index}";
    private const string CatalogOriginColumn = "_catalog_origin";
    private const string CatalogRenamedColumn = "_catalog_renamed";

    /// <summary>
    /// The record, and next to each account or value of a catalog a field points at, its name
    /// (and of a value, its tone): whoever sees the record sees what it is, without the list of
    /// accounts nor the catalog. Of a value of a catalog, also where it stands in it.
    /// </summary>
    private string Select(DocumentDescription document) =>
        $"SELECT id, version, {string.Join(", ", document.Fields.Select(f => Quote(f.Name)))}"
        + (document.IsCatalog ? $", {DocumentModelBuilder.IsActive}, {DocumentModelBuilder.Position}, {DocumentModelBuilder.IsDefault}, {DocumentModelBuilder.Origin} AS {CatalogOriginColumn}, {DocumentModelBuilder.IsRenamed} AS {CatalogRenamedColumn}" : "")
        + string.Concat(AccountFields(document).Select((f, i) =>
            $", (SELECT {Accounts.NameSql} FROM core.user_account WHERE core.user_account.id = t.{Quote(f.Name)}) AS {AccountNameColumn(i)}"))
        + string.Concat(References(document).Select((f, i) =>
            $", (SELECT v.{DocumentModelBuilder.Name} FROM {TableOf(f.Reference!)} v WHERE v.id = t.{Quote(f.Name)}) AS {ValueNameColumn(i)}"
            + $", (SELECT v.{DocumentModelBuilder.Origin} FROM {TableOf(f.Reference!)} v WHERE v.id = t.{Quote(f.Name)}) AS {ValueOriginColumn(i)}"
            + $", (SELECT v.{DocumentModelBuilder.IsRenamed} FROM {TableOf(f.Reference!)} v WHERE v.id = t.{Quote(f.Name)}) AS {ValueRenamedColumn(i)}"
            + (ToneOf(f) is { } tone
                ? $", (SELECT v.{Quote(tone)} FROM {TableOf(f.Reference!)} v WHERE v.id = t.{Quote(f.Name)}) AS {ValueToneColumn(i)}"
                : "")))
        + $" FROM {Table(document)} t";

    /// <summary>The field of the catalog a reference points at that says the tone of each value. The store must have been given that catalog.</summary>
    private string? ToneOf(FieldDescription reference) =>
        (_known.GetValueOrDefault(reference.Reference!)
            ?? throw new InvalidOperationException($"The catalog '{reference.Reference}' was never given to this store (EnsureStructureAsync).")).Catalog?.ToneField;

    private async Task<List<Dictionary<string, object?>>> ReadAsync(
        NpgsqlCommand command, DocumentDescription document, CancellationToken cancel, string lang = PackageTranslations.Spanish)
    {
        var accounts = AccountFields(document).Select(f => f.Name).ToList();
        var references = References(document).Select(f => f.Name).ToList();
        var rows = new List<Dictionary<string, object?>>();
        await using var reader = await command.ExecuteReaderAsync(cancel);
        while (await reader.ReadAsync(cancel))
        {
            var row = new Dictionary<string, object?>(reader.FieldCount);
            for (var i = 0; i < reader.FieldCount; i++)
                row[reader.GetName(i)] = reader.IsDBNull(i) ? null : reader.GetValue(i);

            if (document.IsCatalog)
            {
                row.Remove(CatalogOriginColumn, out var catOrigin);
                row.Remove(CatalogRenamedColumn, out var catRenamed);
                if (row[DocumentModelBuilder.Name] is string storedName)
                    row[DocumentModelBuilder.Name] = TranslateOrigin(catOrigin as string, catRenamed is true, storedName, lang);
            }

            for (var i = 0; i < accounts.Count; i++)
            {
                row.Remove(AccountNameColumn(i), out var name);
                if (row[accounts[i]] is Guid id) row[accounts[i]] = new AccountReference(id, (string?)name);
            }
            for (var i = 0; i < references.Count; i++)
            {
                row.Remove(ValueNameColumn(i), out var name);
                row.Remove(ValueOriginColumn(i), out var origin);
                row.Remove(ValueRenamedColumn(i), out var renamed);
                row.Remove(ValueToneColumn(i), out var tone);
                if (row[references[i]] is Guid id)
                {
                    var shown = name is string s ? TranslateOrigin(origin as string, renamed is true, s, lang) : null;
                    row[references[i]] = new ValueReference(id, shown, (string?)tone);
                }
            }
            rows.Add(row);
        }
        return rows;
    }

    private static string ColumnDefinition(DocumentDescription document, FieldDescription field, bool tableExisted)
    {
        // A reference is made required once every record has one (EnsureReferenceAsync).
        if (field.Type is FieldType.Account or FieldType.Reference) return $"{Quote(field.Name)} uuid";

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

    /// <summary>The table of the document a key names (<c>package.document</c>).</summary>
    private static string TableOf(string key) => string.Join('.', key.Split('.').Select(Quote));

    private static string Quote(string identifier)
    {
        if (!DocumentModelBuilder.IsIdentifier(identifier))
            throw new ArgumentException($"'{identifier}' is not a valid database name.");
        return $"\"{identifier}\"";
    }

    // DDL cannot take parameters. These values come from package declarations, never from a request.
    private static string Literal(string value) => $"'{value.Replace("'", "''")}'";
}
