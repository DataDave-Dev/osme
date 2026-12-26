// SPDX-License-Identifier: LGPL-3.0-or-later
using System.Text;
using Microsoft.Extensions.Logging;
using Npgsql;
using NpgsqlTypes;
using Osme.Core.Packages;

namespace Osme.Core.Documents;

/// <summary>What is done to a value of a catalog that is not editing its fields.</summary>
public enum CatalogAction { Deactivate, Activate, MakeDefault, MoveUp, MoveDown }

/// <summary>A value a reference field accepts, as whoever chooses sees it.</summary>
public sealed record CatalogValue(Guid Id, string Name, string? Tone, bool IsDefault);

// What a catalog and a reference to one ask of the store (decision 0022; change 0-3-2).
public sealed partial class DocumentStore
{
    private const string IsActive = DocumentModelBuilder.IsActive;
    private const string Position = DocumentModelBuilder.Position;
    private const string IsDefault = DocumentModelBuilder.IsDefault;
    private const string Origin = DocumentModelBuilder.Origin;
    private const string NameColumn = DocumentModelBuilder.Name;

    private static string NameIndex(DocumentDescription catalog) => $"uq_{catalog.Name}__{NameColumn}";

    /// <summary>
    /// The columns the engine gives a catalog and what keeps its two promises: a name is never
    /// repeated, letter case aside, and there is a single default.
    /// </summary>
    private static IEnumerable<(string Name, string Sql)> CatalogStructure(DocumentDescription catalog)
    {
        var table = Table(catalog);
        (string Name, string Definition)[] columns =
        [
            (IsActive, "boolean NOT NULL DEFAULT true"), (Position, "integer NOT NULL"), (IsDefault, "boolean NOT NULL DEFAULT false"),
            (Origin, "text"), (DocumentModelBuilder.IsRenamed, "boolean NOT NULL DEFAULT false"),
        ];
        foreach (var (name, definition) in columns)
            yield return (name, $"ALTER TABLE {table} ADD COLUMN IF NOT EXISTS {name} {definition};");
        var byDefault = $"uq_{catalog.Name}__{IsDefault}";
        yield return (IndexMark + NameIndex(catalog), $"CREATE UNIQUE INDEX IF NOT EXISTS {Quote(NameIndex(catalog))} ON {table} (lower({NameColumn}));");
        yield return (IndexMark + byDefault, $"CREATE UNIQUE INDEX IF NOT EXISTS {Quote(byDefault)} ON {table} ({IsDefault}) WHERE {IsDefault};");
    }

    private static bool IsNameTaken(DocumentDescription document, PostgresException refused) =>
        document.IsCatalog && refused.SqlState == PostgresErrorCodes.UniqueViolation && refused.ConstraintName == NameIndex(document);

    private static string NextPosition(DocumentDescription catalog) => $"SELECT coalesce(max({Position}), 0) + 1 FROM {Table(catalog)}";

    /// <summary>
    /// One at a time changes the order, the default or the list of values of a catalog: two
    /// that arrive at once never leave two values in the same place nor two defaults.
    /// </summary>
    // ponytail: the whole table is held; a lock per catalog is plenty for lists of tens of values written by hand.
    private static async Task TakeCatalogAsync(
        NpgsqlConnection connection, NpgsqlTransaction transaction, DocumentDescription catalog, CancellationToken cancel)
    {
        await using var take = new NpgsqlCommand($"LOCK TABLE {Table(catalog)} IN SHARE ROW EXCLUSIVE MODE", connection, transaction);
        await take.ExecuteNonQueryAsync(cancel);
    }

    /// <summary>
    /// Creates the factory values that were never created, last in the order. One that exists, by
    /// origin, is left as the customer has it; one whose name the customer already uses is not
    /// created, and the log says so (change 0-3-2, decision 4).
    /// </summary>
    private async Task SeedAsync(
        NpgsqlConnection connection, NpgsqlTransaction transaction, DocumentDescription catalog, ILogger? logger, CancellationToken cancel)
    {
        var table = Table(catalog);
        var fields = Declared(catalog).ToList();
        var isTaken = false;
        foreach (var factory in catalog.Catalog!.FactoryValues)
        {
            var origin = $"{catalog.Key}.{factory.Key}";
            if (await ScalarAsync(connection, transaction, $"SELECT 1 FROM {table} WHERE {Origin} = $1", cancel, origin) is not null)
                continue;
            // Only when there is a value to create, like whoever adds one by hand: two never take the same
            // place. A start with nothing to create takes nothing, and waits for nobody.
            if (!isTaken) await TakeCatalogAsync(connection, transaction, catalog, cancel);
            isTaken = true;
            // In any language: two values are never shown by the same name.
            string? taken = null;
            foreach (var name in FactoryNames(origin).Prepend(factory.Name))
            {
                if (await ScalarAsync(connection, transaction, $"SELECT 1 FROM {table} WHERE lower({NameColumn}) = lower($1)", cancel, name) is null
                    && !await HasFactoryNameConflictAsync(connection, transaction, catalog, name, null, cancel)) continue;
                taken = name;
                break;
            }
            if (taken is not null)
            {
                logger?.LogWarning("Factory value {Origin} was not created: the catalog already has a value named '{Name}'", origin, taken);
                continue;
            }

            var now = _clock.GetUtcNow();
            var id = Guid.CreateVersion7(now);
            var values = new Dictionary<string, string?>(factory.Values.Select(v => KeyValuePair.Create(v.Key, (string?)v.Value)))
            {
                [NameColumn] = factory.Name,
            };
            // The default it declares, only while the catalog has none: the customer may have chosen another.
            await using var insert = new NpgsqlCommand(
                $"INSERT INTO {table} (id, created_at, updated_at, {Origin}, {IsDefault}, {Position}"
                + $"{string.Concat(fields.Select(f => ", " + Quote(f.Name)))}) VALUES ($1, $2, $2, $3, "
                + $"$4 AND NOT EXISTS (SELECT 1 FROM {table} WHERE {IsDefault}), ({NextPosition(catalog)})"
                + $"{string.Concat(fields.Select((_, i) => $", ${i + 5}"))})", connection, transaction);
            insert.Parameters.AddWithValue(id);
            insert.Parameters.AddWithValue(now);
            insert.Parameters.AddWithValue(origin);
            insert.Parameters.AddWithValue(factory.IsDefault);
            foreach (var field in fields)
                insert.Parameters.Add(Parameter(field, values.GetValueOrDefault(field.Name)));
            await insert.ExecuteNonQueryAsync(cancel);

            List<FieldChange> born = [.. fields
                .Where(f => values.GetValueOrDefault(f.Name) is not null)
                .Select(f => new FieldChange(f.Name, null, values[f.Name]))];
            await ChangeLog.AppendAsync(connection, transaction, catalog, id, ChangeLog.Create, born, null, now, cancel);
            logger?.LogInformation("Created factory value {Origin} as '{Name}'", origin, factory.Name);
        }
    }

    private static async Task<object?> ScalarAsync(
        NpgsqlConnection connection, NpgsqlTransaction transaction, string sql, CancellationToken cancel, params object[] parameters)
    {
        await using var command = new NpgsqlCommand(sql, connection, transaction);
        foreach (var parameter in parameters) command.Parameters.AddWithValue(parameter);
        var found = await command.ExecuteScalarAsync(cancel);
        return found is DBNull ? null : found;
    }

    /// <summary>
    /// Leaves a reference ready: the records of a field it replaces are moved over and that field
    /// is dropped, once; and a required reference is made so when every record has one, those
    /// that have none taking the default of the catalog.
    /// </summary>
    private async Task EnsureReferenceAsync(
        NpgsqlConnection connection, NpgsqlTransaction transaction, DocumentDescription document, FieldDescription field,
        ILogger? logger, CancellationToken cancel)
    {
        var table = Table(document);
        var target = TableOf(field.Reference!);
        var column = Quote(field.Name);
        var byDefault = $"(SELECT id FROM {target} WHERE {IsDefault})";

        var replaced = field.Replaces is { } old && await ScalarAsync(
            connection, transaction,
            "SELECT 1 FROM information_schema.columns WHERE table_schema = $1 AND table_name = $2 AND column_name = $3",
            cancel, document.Package, document.Name, old) is not null ? field.Replaces : null;
        if (replaced is not null)
        {
            // Nobody writes a record while its field is moved over: a server of before that is still up waits.
            await ExecuteAsync(connection, transaction, $"LOCK TABLE {table} IN ACCESS EXCLUSIVE MODE", cancel);
            var catalog = _known.GetValueOrDefault(field.Reference!)
                ?? throw new InvalidOperationException($"{document.Key}: the catalog '{field.Reference}' was not given with it.");
            // Each record ends up at the factory value that stands for its option of before...
            foreach (var factory in catalog.Catalog!.FactoryValues.Where(f => f.Replaces is not null))
                await ExecuteAsync(
                    connection, transaction,
                    $"UPDATE {table} SET {column} = (SELECT id FROM {target} WHERE {Origin} = $1) WHERE {Quote(replaced)} = $2 AND {column} IS NULL",
                    cancel, $"{catalog.Key}.{factory.Key}", factory.Replaces!);
            // ...and at the default, the ones whose option no value stands for; the log says how many.
            var orphans = await ExecuteAsync(
                connection, transaction,
                $"UPDATE {table} SET {column} = {byDefault} WHERE {column} IS NULL AND {Quote(replaced)} IS NOT NULL", cancel);
            if (orphans > 0)
                logger?.LogWarning(
                    "{Count} records of {Document} had in '{Replaced}' an option no factory value stands for: they took the default of {Catalog}",
                    orphans, document.Key, replaced, catalog.Key);
        }

        // Once it is required there is nothing left to do at each start.
        var isRequired = await ScalarAsync(
            connection, transaction,
            "SELECT 1 FROM information_schema.columns WHERE table_schema = $1 AND table_name = $2 AND column_name = $3 AND is_nullable = 'NO'",
            cancel, document.Package, document.Name, field.Name) is not null;
        // The declaration stopped requiring it: the column stops too, or an empty one could not be stored.
        if (!field.Required && isRequired)
            await ExecuteAsync(connection, transaction, $"ALTER TABLE {table} ALTER COLUMN {column} DROP NOT NULL", cancel);
        if (field.Required && !isRequired)
        {
            await ExecuteAsync(connection, transaction, $"UPDATE {table} SET {column} = {byDefault} WHERE {column} IS NULL", cancel);
            // Fails, and takes the whole start with it, if a record is still left without one.
            await ExecuteAsync(connection, transaction, $"ALTER TABLE {table} ALTER COLUMN {column} SET NOT NULL", cancel);
        }

        if (replaced is null) return;
        if (await ScalarAsync(
                connection, transaction, $"SELECT 1 FROM {table} WHERE {column} IS NULL AND {Quote(replaced)} IS NOT NULL LIMIT 1", cancel) is not null)
            throw new InvalidOperationException($"{document.Key}: records were left without '{field.Name}'; '{replaced}' is kept.");

        // The one thing the engine ever drops: a field a reference took the place of (change 0-3-2, decision 3).
        await ExecuteAsync(connection, transaction, $"ALTER TABLE {table} DROP COLUMN {Quote(replaced)}", cancel);
        logger?.LogInformation(
            "Moved '{Replaced}' of {Document} to '{Field}' and dropped it", replaced, document.Key, field.Name);
    }

    private static async Task<int> ExecuteAsync(
        NpgsqlConnection connection, NpgsqlTransaction transaction, string sql, CancellationToken cancel, params object[] parameters)
    {
        await using var command = new NpgsqlCommand(sql, connection, transaction);
        foreach (var parameter in parameters) command.Parameters.AddWithValue(parameter);
        return await command.ExecuteNonQueryAsync(cancel);
    }

    /// <summary>
    /// The catalogs among these whose table is there from when they were not one, with records in
    /// it: they cannot be made a catalog (change 0-3-2, decision 21). Whoever starts the server
    /// leaves their packages out.
    /// </summary>
    public async Task<List<DocumentDescription>> WithRecordsBeforeBeingCatalogsAsync(
        IEnumerable<DocumentDescription> documents, CancellationToken cancel = default)
    {
        var cannot = new List<DocumentDescription>();
        await using var connection = await dataSource.OpenConnectionAsync(cancel);
        await using var transaction = await connection.BeginTransactionAsync(cancel);
        foreach (var catalog in documents.Where(d => d.IsCatalog))
        {
            var isPlainTable = await ScalarAsync(
                connection, transaction,
                "SELECT 1 FROM information_schema.tables t WHERE t.table_schema = $1 AND t.table_name = $2 AND NOT EXISTS ("
                + "SELECT 1 FROM information_schema.columns c WHERE c.table_schema = $1 AND c.table_name = $2 AND c.column_name = $3)",
                cancel, catalog.Package, catalog.Name, IsActive) is not null;
            if (isPlainTable && await ScalarAsync(connection, transaction, $"SELECT 1 FROM {Table(catalog)} LIMIT 1", cancel) is not null)
                cannot.Add(catalog);
        }
        return cannot;
    }

    /// <summary>
    /// What a reference ends up pointing at: the default of its catalog when it is required and
    /// comes empty; otherwise what was sent, if it is an active value of the catalog. The value is
    /// held until the transaction ends, so nobody turns it off meanwhile.
    /// </summary>
    private static async Task<string?> PointedAsync(
        NpgsqlConnection connection, NpgsqlTransaction transaction, FieldDescription field, string? sent, List<FieldError> errors,
        CancellationToken cancel)
    {
        var target = TableOf(field.Reference!);
        if (sent is null)
        {
            if (!field.Required) return null;
            var byDefault = $"SELECT id FROM {target} WHERE {IsDefault} FOR SHARE";
            const string asked = "default_asked";
            await transaction.SaveAsync(asked, cancel);
            var id = await ScalarAsync(connection, transaction, byDefault, cancel);
            if (id is null)
            {
                // Somebody making another value the default just now leaves that answer empty, and the
                // value that was the default held: it is let go (back to before asking), they are waited
                // for, and it is asked again. The empty references are looked at first, so whoever gets
                // here holds no value of this catalog and the two never wait for each other.
                await transaction.RollbackAsync(asked, cancel);
                await transaction.ReleaseAsync(asked, cancel);
                await ExecuteAsync(connection, transaction, $"LOCK TABLE {target} IN SHARE MODE", cancel);
                id = await ScalarAsync(connection, transaction, byDefault, cancel);
            }
            // The usual case: the value stays held, and the record is not written inside a transaction of its own.
            else await transaction.ReleaseAsync(asked, cancel);
            if (id is null) errors.Add(new FieldError(field.Name, DocumentValidator.Required));
            return id?.ToString();
        }

        var isActive = Guid.TryParse(sent, out var pointed)
            ? await ScalarAsync(connection, transaction, $"SELECT {IsActive} FROM {target} WHERE id = $1 FOR SHARE", cancel, pointed)
            : null;
        if (isActive is not true)
            errors.Add(new FieldError(field.Name, isActive is null ? DocumentValidator.NotFoundReference : DocumentValidator.Inactive));
        return isActive is true ? pointed.ToString() : sent;
    }

    /// <summary>
    /// The name of every value of the given catalogs, by identifier: what the change log shows in
    /// place of one. With it, whether it is a factory value nobody has renamed.
    /// </summary>
    public async Task<Dictionary<Guid, (string Name, bool IsUntouched)>> ValueNamesAsync(
        IEnumerable<DocumentDescription> catalogs, CancellationToken cancel = default, string lang = PackageTranslations.Spanish)
    {
        var names = new Dictionary<Guid, (string, bool)>();
        var sql = string.Join(" UNION ALL ", catalogs.Select(c => $"SELECT id, {NameColumn}, {Origin}, {DocumentModelBuilder.IsRenamed} FROM {Table(c)}"));
        if (sql.Length == 0) return names;
        await using var command = dataSource.CreateCommand(sql);
        await using var reader = await command.ExecuteReaderAsync(cancel);
        while (await reader.ReadAsync(cancel))
        {
            var stored = reader.GetString(1);
            var origin = reader.IsDBNull(2) ? null : reader.GetString(2);
            var renamed = reader.GetBoolean(3);
            names[reader.GetGuid(0)] = (TranslateOrigin(origin, renamed, stored, lang), origin is not null && !renamed);
        }
        return names;
    }

    /// <summary>The active values of a catalog, in its order: what a reference to it offers.</summary>
    public async Task<List<CatalogValue>> ActiveValuesAsync(
        DocumentDescription catalog, CancellationToken cancel = default, string lang = PackageTranslations.Spanish)
    {
        var tone = catalog.Catalog!.ToneField is { } field ? Quote(field) : "NULL::text";
        await using var command = dataSource.CreateCommand(
            $"SELECT id, {NameColumn}, {tone}, {IsDefault}, {Origin}, {DocumentModelBuilder.IsRenamed} FROM {Table(catalog)} WHERE {IsActive} ORDER BY {Position}, id");
        var values = new List<CatalogValue>();
        await using var reader = await command.ExecuteReaderAsync(cancel);
        while (await reader.ReadAsync(cancel))
        {
            var stored = reader.GetString(1);
            var origin = reader.IsDBNull(4) ? null : reader.GetString(4);
            var renamed = reader.GetBoolean(5);
            values.Add(new CatalogValue(
                reader.GetGuid(0), TranslateOrigin(origin, renamed, stored, lang),
                reader.IsDBNull(2) ? null : reader.GetString(2), reader.GetBoolean(3)));
        }
        return values;
    }

    /// <summary>
    /// Turns a value off or on, makes it the default or moves it one place, only if it still has
    /// the version the caller read. Each value it touches goes up one version and into the change
    /// log. What already is as asked changes nothing.
    /// </summary>
    public async Task<UpdateOutcome> ActAsync(
        DocumentDescription catalog, Guid id, int version, CatalogAction action, Author? author = null, CancellationToken cancel = default, string lang = PackageTranslations.Spanish)
    {
        var table = Table(catalog);
        await using var connection = await dataSource.OpenConnectionAsync(cancel);
        await using var transaction = await connection.BeginTransactionAsync(cancel);
        await TakeCatalogAsync(connection, transaction, catalog, cancel);

        bool isActive, isDefault;
        int position;
        await using (var find = new NpgsqlCommand(
            $"SELECT version, {IsActive}, {IsDefault}, {Position} FROM {table} WHERE id = $1 FOR UPDATE", connection, transaction))
        {
            find.Parameters.AddWithValue(id);
            await using var reader = await find.ExecuteReaderAsync(cancel);
            if (!await reader.ReadAsync(cancel)) return new UpdateOutcome(UpdateStatus.NotFound);
            if (reader.GetInt32(0) != version) return new UpdateOutcome(UpdateStatus.Conflict);
            (isActive, isDefault, position) = (reader.GetBoolean(1), reader.GetBoolean(2), reader.GetInt32(3));
        }

        var now = _clock.GetUtcNow();
        Task Set(Guid value, string column, object old, object @new) =>
            SetAsync(connection, transaction, catalog, value, column, old, @new, author, now, cancel);

        switch (action)
        {
            case CatalogAction.Deactivate when isActive && isDefault:
                return new UpdateOutcome(UpdateStatus.Refused, Refusal: DocumentValidator.IsDefault);
            case CatalogAction.Deactivate when isActive:
                await Set(id, IsActive, true, false);
                break;
            case CatalogAction.Activate when !isActive:
                await Set(id, IsActive, false, true);
                break;
            case CatalogAction.MakeDefault when !isActive:
                return new UpdateOutcome(UpdateStatus.Refused, Refusal: DocumentValidator.Inactive);
            case CatalogAction.MakeDefault when !isDefault:
                // The one that was stops being it first: there is never more than one.
                if (await ScalarAsync(connection, transaction, $"SELECT id FROM {table} WHERE {IsDefault}", cancel) is Guid before)
                    await Set(before, IsDefault, true, false);
                await Set(id, IsDefault, false, true);
                break;
            case CatalogAction.MoveUp or CatalogAction.MoveDown:
                var up = action == CatalogAction.MoveUp;
                await using (var next = new NpgsqlCommand(
                    $"SELECT id, {Position} FROM {table} WHERE {Position} {(up ? "<" : ">")} $1 ORDER BY {Position} {(up ? "DESC" : "ASC")} LIMIT 1",
                    connection, transaction))
                {
                    next.Parameters.AddWithValue(position);
                    Guid other;
                    int place;
                    await using (var reader = await next.ExecuteReaderAsync(cancel))
                    {
                        // The first one does not go up nor the last one down.
                        if (!await reader.ReadAsync(cancel)) break;
                        (other, place) = (reader.GetGuid(0), reader.GetInt32(1));
                    }
                    await Set(other, Position, place, position);
                    await Set(id, Position, position, place);
                }
                break;
        }

        var record = await ReadOneAsync(connection, transaction, catalog, id, cancel, lang);
        await transaction.CommitAsync(cancel);
        return new UpdateOutcome(UpdateStatus.Done, record);
    }

    /// <summary>One column of the engine of one value, with its version, who and when, and its row in the change log.</summary>
    private static async Task SetAsync(
        NpgsqlConnection connection, NpgsqlTransaction transaction, DocumentDescription catalog, Guid id, string column,
        object old, object @new, Author? author, DateTimeOffset now, CancellationToken cancel)
    {
        await using var update = new NpgsqlCommand(
            $"UPDATE {Table(catalog)} SET updated_at = $2, updated_by = $3, version = version + 1, {column} = $4 WHERE id = $1",
            connection, transaction);
        update.Parameters.AddWithValue(id);
        update.Parameters.AddWithValue(now);
        update.Parameters.Add(new NpgsqlParameter { NpgsqlDbType = NpgsqlDbType.Uuid, Value = (object?)author?.UserAccountId ?? DBNull.Value });
        update.Parameters.AddWithValue(@new);
        await update.ExecuteNonQueryAsync(cancel);

        static string Text(object value) => value is bool yes ? (yes ? "true" : "false") : value.ToString()!;
        await ChangeLog.AppendAsync(
            connection, transaction, catalog, id, ChangeLog.Update, [new FieldChange(column, Text(old), Text(@new))], author, now, cancel);
    }
}
