// SPDX-License-Identifier: LGPL-3.0-or-later
using System.Globalization;
using Microsoft.Extensions.Logging;
using Npgsql;
using Osme.Core.Documents;
using Osme.Core.Packages;

namespace Osme.Core.Access;

/// <summary>A role as it is shown: only with the permissions the loaded packages give meaning to.</summary>
public sealed record Role(Guid Id, string Name, bool IsActive, bool IsSystem, string? Origin, IReadOnlyList<Grant> Permissions);

public enum RoleChangeStatus
{
    Done,
    Invalid,
    NotFound,
    /// <summary>The administrator role is never edited, renamed nor deactivated.</summary>
    SystemRole,
}

/// <summary>How a change ended. The stored name is for the log of the server, which does not follow the language of whoever changed it.</summary>
public sealed record RoleChange(RoleChangeStatus Status, Role? Role, IReadOnlyList<FieldError> Errors, string? StoredName = null);

/// <summary>
/// Roles are data the customer edits (core.role, core.role_permission). A package only brings
/// factory roles, copied here the first time it loads and never written again.
/// </summary>
public sealed class Roles(NpgsqlDataSource dataSource, PermissionCatalog catalog, TimeProvider clock)
{
    public const int NameMaxLength = 100;

    // Arbitrary, fixed number: two servers starting at once take turns to create the factory roles.
    internal const long SeedLock = 0x4F534D45_524F4C45; // "OSMEROLE"

    private const string UniqueViolation = "23505";

    private IReadOnlyDictionary<string, PackageTranslations> _translations = new Dictionary<string, PackageTranslations>();

    public void SetTranslations(IEnumerable<LoadedPackage> packages) =>
        _translations = packages.ToDictionary(p => p.Manifest.Name, p => p.EffectiveTranslations, StringComparer.Ordinal);

    private string TranslateRoleName(string? origin, bool isSystem, bool isRenamed, string storedName, string lang)
    {
        if (isSystem && origin == CoreSchema.AdministratorRole && _translations.TryGetValue("core", out var coreTr))
            return coreTr.Get(lang, "roles.administrator.label", storedName);
        if (isRenamed || string.IsNullOrEmpty(origin)) return storedName;
        var dot = origin.IndexOf('.');
        if (dot <= 0) return storedName;
        var pkg = origin[..dot];
        var roleKey = origin[(dot + 1)..];
        return _translations.TryGetValue(pkg, out var tr) ? tr.Get(lang, $"roles.{roleKey}.label", storedName) : storedName;
    }

    /// <summary>The names a factory role is shown by, one for each language its package brings.</summary>
    private IEnumerable<string> FactoryNames(string origin)
    {
        var dot = origin.IndexOf('.');
        return dot > 0 && _translations.TryGetValue(origin[..dot], out var tr) ? tr.AllTranslationsOf($"roles.{origin[(dot + 1)..]}.label") : [];
    }

    private async Task<bool> HasFactoryNameConflictAsync(
        NpgsqlConnection connection, NpgsqlTransaction transaction, string name, Guid? excludeId, CancellationToken cancel)
    {
        await using var cmd = new NpgsqlCommand(
            "SELECT origin FROM core.role WHERE origin IS NOT NULL AND NOT is_renamed"
            + (excludeId is null ? "" : " AND id <> $1"),
            connection, transaction);
        if (excludeId is { } id) cmd.Parameters.AddWithValue(id);
        await using var reader = await cmd.ExecuteReaderAsync(cancel);
        while (await reader.ReadAsync(cancel))
        {
            if (FactoryNames(reader.GetString(0)).Contains(name, StringComparer.OrdinalIgnoreCase)) return true;
        }
        return false;
    }

    /// <summary>
    /// Creates the factory roles that were never created. One that exists, by origin, is left
    /// alone whatever the customer did to it: renamed, edited or deactivated.
    /// </summary>
    public async Task SeedAsync(IEnumerable<FactoryRole> factoryRoles, ILogger logger, CancellationToken cancel = default)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancel);
        await using var transaction = await connection.BeginTransactionAsync(cancel);
        await ExecuteAsync(connection, transaction, "SELECT pg_advisory_xact_lock($1)", cancel, SeedLock);
        IReadOnlyList<FactoryRole> factories = [.. factoryRoles];
        await EnsureIsRenamedAsync(connection, transaction, factories, cancel);

        async Task<bool> IsAnyTakenAsync(IEnumerable<string> names)
        {
            foreach (var name in names)
                if (await IsNameTakenAsync(connection, transaction, name, null, cancel)
                    || await HasFactoryNameConflictAsync(connection, transaction, name, null, cancel)) return true;
            return false;
        }

        foreach (var factory in factories)
        {
            if (await ExistsAsync(connection, transaction, "SELECT 1 FROM core.role WHERE origin = $1", cancel, factory.Origin)) continue;

            // A name is never repeated, in any language: when one of its names is taken, the role arrives with its package in brackets.
            var name = factory.Label;
            var isTaken = await IsAnyTakenAsync([factory.Label, .. FactoryNames(factory.Origin)]);
            for (var attempt = 1; isTaken; attempt++)
            {
                name = attempt == 1 ? $"{factory.Label} ({factory.Package})" : $"{factory.Label} ({factory.Package} {attempt})";
                isTaken = await IsAnyTakenAsync([name]);
            }

            var now = clock.GetUtcNow();
            var id = Guid.CreateVersion7(now);
            var isRenamed = name != factory.Label;
            await ExecuteAsync(connection, transaction,
                "INSERT INTO core.role (id, name, origin, is_renamed, created_at, updated_at) VALUES ($1, $2, $3, $4, $5, $5)",
                cancel, id, name, factory.Origin, isRenamed, now);
            await InsertGrantsAsync(connection, transaction, id, factory.Grants, null, now, cancel);

            if (name == factory.Label)
                logger.LogInformation("Created factory role {Origin} as '{Name}'", factory.Origin, name);
            else
                logger.LogWarning(
                    "Created factory role {Origin} as '{Name}': the name '{Label}', or its translation, was already taken", factory.Origin, name, factory.Label);
        }

        await transaction.CommitAsync(cancel);
    }

    /// <summary>
    /// An installation of before change 0-4-1 gains is_renamed, and with it, that once, which factory
    /// roles the customer had renamed: the ones not named as their package declares. One whose package
    /// is not loaded counts as renamed, so a name of the customer is never hidden behind a translation.
    /// </summary>
    private static async Task EnsureIsRenamedAsync(
        NpgsqlConnection connection, NpgsqlTransaction transaction, IEnumerable<FactoryRole> factoryRoles, CancellationToken cancel)
    {
        if (await ExistsAsync(connection, transaction,
            "SELECT 1 FROM information_schema.columns WHERE table_schema = 'core' AND table_name = 'role' AND column_name = 'is_renamed'", cancel))
            return;
        await ExecuteAsync(connection, transaction, "ALTER TABLE core.role ADD COLUMN is_renamed boolean NOT NULL DEFAULT false", cancel);
        await ExecuteAsync(connection, transaction, "UPDATE core.role SET is_renamed = true WHERE origin IS NOT NULL AND NOT is_system", cancel);
        foreach (var factory in factoryRoles)
            await ExecuteAsync(connection, transaction,
                "UPDATE core.role SET is_renamed = false WHERE origin = $1 AND name = $2", cancel, factory.Origin, factory.Label);
    }

    /// <summary>Every role, active or not, by the name it is shown by.</summary>
    public async Task<IReadOnlyList<Role>> ListAsync(CancellationToken cancel = default, string lang = PackageTranslations.Spanish)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancel);
        return await ReadAsync(connection, null, null, cancel, lang);
    }

    /// <summary>What names the roles of an account in a language, in the order of those names.</summary>
    public async Task<Func<IEnumerable<AccountRole>, IReadOnlyList<AccountRole>>> NamedInAsync(string lang, CancellationToken cancel = default)
    {
        var all = await ListAsync(cancel, lang);
        return given =>
        {
            var held = given.Select(r => r.Id).ToHashSet();
            return [.. all.Where(r => held.Contains(r.Id)).Select(r => new AccountRole(r.Id, r.Name))];
        };
    }

    public async Task<RoleChange> CreateAsync(
        string name, IReadOnlyList<Grant> permissions, Guid? by, CancellationToken cancel = default, string lang = PackageTranslations.Spanish)
    {
        name = Clean(name);
        await using var connection = await dataSource.OpenConnectionAsync(cancel);
        await using var transaction = await connection.BeginTransactionAsync(cancel);

        var errors = new List<FieldError>();
        await CheckNameAsync(connection, transaction, errors, name, null, cancel);
        if (errors.Count == 0 && await HasFactoryNameConflictAsync(connection, transaction, name, null, cancel))
            errors.Add(new FieldError("name", "taken"));
        var grants = CheckGrants(errors, permissions);
        if (errors.Count > 0) return new RoleChange(RoleChangeStatus.Invalid, null, errors);

        var now = clock.GetUtcNow();
        var id = Guid.CreateVersion7(now);
        try
        {
            await ExecuteAsync(connection, transaction, """
                INSERT INTO core.role (id, name, created_at, created_by, updated_at, updated_by) VALUES ($1, $2, $3, $4, $3, $4)
                """, cancel, id, name, now, (object?)by ?? DBNull.Value);
        }
        catch (PostgresException taken) when (taken.SqlState == UniqueViolation)
        {
            // Two people creating the same name at once: the index decides.
            return new RoleChange(RoleChangeStatus.Invalid, null, [new FieldError("name", "taken")]);
        }
        await InsertGrantsAsync(connection, transaction, id, grants, by, now, cancel);

        var role = (await ReadAsync(connection, transaction, id, cancel, lang)).Single();
        await transaction.CommitAsync(cancel);
        return new RoleChange(RoleChangeStatus.Done, role, []);
    }

    /// <summary>What comes as null stays as it was. The permissions, when they come, replace the whole set.</summary>
    public async Task<RoleChange> UpdateAsync(
        Guid id, string? name, IReadOnlyList<Grant>? permissions, bool? isActive, Guid? by, CancellationToken cancel = default,
        string lang = PackageTranslations.Spanish)
    {
        name = name is null ? null : Clean(name);
        await using var connection = await dataSource.OpenConnectionAsync(cancel);
        await using var transaction = await connection.BeginTransactionAsync(cancel);

        bool isSystem, currentIsRenamed;
        string currentName;
        string? currentOrigin;
        await using (var find = new NpgsqlCommand("SELECT is_system, name, origin, is_renamed FROM core.role WHERE id = $1 FOR UPDATE", connection, transaction))
        {
            find.Parameters.AddWithValue(id);
            await using var reader = await find.ExecuteReaderAsync(cancel);
            if (!await reader.ReadAsync(cancel)) return new RoleChange(RoleChangeStatus.NotFound, null, []);
            isSystem = reader.GetBoolean(0);
            currentName = reader.GetString(1);
            currentOrigin = reader.IsDBNull(2) ? null : reader.GetString(2);
            currentIsRenamed = reader.GetBoolean(3);
        }
        if (isSystem) return new RoleChange(RoleChangeStatus.SystemRole, null, []);

        // The name it already has is no change, nor is the one of an untouched factory role in any of its languages.
        if (name is not null
            && (name == currentName || (!currentIsRenamed && currentOrigin is not null && FactoryNames(currentOrigin).Contains(name))))
        {
            name = null;
        }

        var errors = new List<FieldError>();
        if (name is not null)
        {
            await CheckNameAsync(connection, transaction, errors, name, id, cancel);
            if (errors.Count == 0 && await HasFactoryNameConflictAsync(connection, transaction, name, id, cancel))
                errors.Add(new FieldError("name", "taken"));
        }
        var grants = permissions is null ? null : CheckGrants(errors, permissions);
        if (errors.Count > 0) return new RoleChange(RoleChangeStatus.Invalid, null, errors);

        var now = clock.GetUtcNow();
        try
        {
            await ExecuteAsync(connection, transaction, """
                UPDATE core.role
                SET name = coalesce($2, name),
                    is_renamed = CASE WHEN $2 IS NOT NULL AND origin IS NOT NULL THEN true ELSE is_renamed END,
                    is_active = coalesce($3, is_active),
                    updated_at = $4, updated_by = $5, version = version + 1
                WHERE id = $1
                """, cancel, id, (object?)name ?? DBNull.Value, (object?)isActive ?? DBNull.Value, now, (object?)by ?? DBNull.Value);
        }
        catch (PostgresException taken) when (taken.SqlState == UniqueViolation)
        {
            return new RoleChange(RoleChangeStatus.Invalid, null, [new FieldError("name", "taken")]);
        }

        if (grants is not null)
        {
            // Only what the catalog knows is replaced: permissions of a package that is not loaded
            // are not shown, so they are kept for when it comes back.
            await ExecuteAsync(connection, transaction,
                "DELETE FROM core.role_permission WHERE role_id = $1 AND permission = ANY($2)",
                cancel, id, catalog.All.Select(g => g.Key).ToArray());
            await InsertGrantsAsync(connection, transaction, id, grants, by, now, cancel);
        }

        var role = (await ReadAsync(connection, transaction, id, cancel, lang)).Single();
        await transaction.CommitAsync(cancel);
        return new RoleChange(RoleChangeStatus.Done, role, [], name ?? currentName);
    }

    // Like a value of a catalog, single spaces inside; but what nobody sees, a line break too, is left for the check to refuse.
    private static string Clean(string name) =>
        DocumentModelBuilder.HasUnseen(name.Trim()) ? name.Trim() : DocumentModelBuilder.CleanName(name);

    private static async Task CheckNameAsync(
        NpgsqlConnection connection, NpgsqlTransaction transaction, List<FieldError> errors, string name, Guid? self,
        CancellationToken cancel)
    {
        if (name.Length == 0) errors.Add(new FieldError("name", DocumentValidator.Required));
        else if (name.Length > NameMaxLength) errors.Add(new FieldError("name", DocumentValidator.TooLong, MaxLength: NameMaxLength));
        // A name is one line, and all of it is seen: it is written to the log of the server and shown in lists.
        else if (DocumentModelBuilder.HasUnseen(name)) errors.Add(new FieldError("name", DocumentValidator.InvalidFormat));
        else if (await IsNameTakenAsync(connection, transaction, name, self, cancel)) errors.Add(new FieldError("name", "taken"));
    }

    /// <summary>Checks a set of permissions against the catalog and returns it without repetitions.</summary>
    private List<Grant> CheckGrants(List<FieldError> errors, IReadOnlyList<Grant> permissions)
    {
        var unknown = permissions.Where(p => !catalog.Contains(p.Key)).Select(p => p.Key).Distinct().ToList();
        if (unknown.Count > 0) errors.Add(new FieldError("permissions", "unknown_permission", Values: unknown));

        // Only reading can be narrowed to one's own records.
        var known = permissions.Where(p => catalog.Contains(p.Key)).ToList();
        var badScope = known
            .Where(p => p.Scope != Grant.All && !(p.Scope == Grant.Own && catalog.IsRead(p.Key)))
            .Select(p => p.Key).Distinct().ToList();
        if (badScope.Count > 0) errors.Add(new FieldError("permissions", "invalid_scope", Values: badScope));

        // Creating, changing or reading the history of a document requires seeing it, at least
        // one's own; exporting the change log requires its view.
        var keys = known.Select(p => p.Key).ToHashSet();
        var blind = known
            .Select(p => catalog.RequirementOf(p.Key))
            .Where(requirement => requirement is not null && !keys.Contains(requirement.Permission))
            .Select(requirement => requirement!).Distinct()
            .GroupBy(requirement => requirement.Code);
        foreach (var missing in blind)
            errors.Add(new FieldError("permissions", missing.Key, Values: [.. missing.Select(r => r.Names)]));

        // The same permission twice: the widest scope stays.
        return [.. known.GroupBy(p => p.Key).Select(g => new Grant(g.Key, g.Any(p => p.Scope == Grant.All) ? Grant.All : Grant.Own))];
    }

    private async Task<List<Role>> ReadAsync(
        NpgsqlConnection connection, NpgsqlTransaction? transaction, Guid? only, CancellationToken cancel,
        string lang = PackageTranslations.Spanish)
    {
        var granted = new Dictionary<Guid, List<Grant>>();
        await using (var list = new NpgsqlCommand(
            "SELECT role_id, permission, scope FROM core.role_permission WHERE $1::uuid IS NULL OR role_id = $1", connection, transaction))
        {
            list.Parameters.AddWithValue((object?)only ?? DBNull.Value);
            await using var reader = await list.ExecuteReaderAsync(cancel);
            while (await reader.ReadAsync(cancel))
            {
                var key = reader.GetString(1);
                if (!catalog.Contains(key)) continue;
                if (!granted.TryGetValue(reader.GetGuid(0), out var grants)) granted[reader.GetGuid(0)] = grants = [];
                grants.Add(new Grant(key, reader.GetString(2)));
            }
        }

        var roles = new List<Role>();
        await using (var list = new NpgsqlCommand("""
            SELECT id, name, is_active, is_system, origin, is_renamed FROM core.role
            WHERE $1::uuid IS NULL OR id = $1
            """, connection, transaction))
        {
            list.Parameters.AddWithValue((object?)only ?? DBNull.Value);
            await using var reader = await list.ExecuteReaderAsync(cancel);
            while (await reader.ReadAsync(cancel))
            {
                var id = reader.GetGuid(0);
                var isSystem = reader.GetBoolean(3);
                var origin = reader.IsDBNull(4) ? null : reader.GetString(4);
                var isRenamed = reader.GetBoolean(5);
                var shownName = TranslateRoleName(origin, isSystem, isRenamed, reader.GetString(1), lang);
                roles.Add(new Role(
                    id, shownName, reader.GetBoolean(2), isSystem, origin,
                    // The administrator grants everything, whatever is loaded.
                    isSystem ? catalog.All : granted.GetValueOrDefault(id) ?? []));
            }
        }
        return [.. roles.OrderBy(r => r.Name, StringComparer.Create(CultureInfo.GetCultureInfo(lang), ignoreCase: true))];
    }

    private static async Task InsertGrantsAsync(
        NpgsqlConnection connection, NpgsqlTransaction transaction, Guid roleId, IEnumerable<Grant> grants, Guid? by,
        DateTimeOffset now, CancellationToken cancel)
    {
        foreach (var grant in grants)
            await ExecuteAsync(connection, transaction, """
                INSERT INTO core.role_permission (id, role_id, permission, scope, created_at, created_by) VALUES ($1, $2, $3, $4, $5, $6)
                """, cancel, Guid.CreateVersion7(now), roleId, grant.Key, grant.Scope, now, (object?)by ?? DBNull.Value);
    }

    private static Task<bool> IsNameTakenAsync(
        NpgsqlConnection connection, NpgsqlTransaction transaction, string name, Guid? self, CancellationToken cancel) =>
        ExistsAsync(connection, transaction,
            "SELECT 1 FROM core.role WHERE lower(name) = lower($1) AND ($2::uuid IS NULL OR id <> $2)",
            cancel, name, (object?)self ?? DBNull.Value);

    private static async Task<bool> ExistsAsync(
        NpgsqlConnection connection, NpgsqlTransaction transaction, string sql, CancellationToken cancel, params object[] values)
    {
        await using var command = new NpgsqlCommand(sql, connection, transaction);
        foreach (var value in values) command.Parameters.AddWithValue(value);
        return await command.ExecuteScalarAsync(cancel) is not null;
    }

    private static async Task ExecuteAsync(
        NpgsqlConnection connection, NpgsqlTransaction transaction, string sql, CancellationToken cancel, params object[] values)
    {
        await using var command = new NpgsqlCommand(sql, connection, transaction);
        foreach (var value in values) command.Parameters.AddWithValue(value);
        await command.ExecuteNonQueryAsync(cancel);
    }
}
