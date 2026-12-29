// SPDX-License-Identifier: LGPL-3.0-or-later
using Npgsql;
using Osme.Core.Documents;

namespace Osme.Core.Access;

/// <summary>An account as the users screen lists it. Never carries the password nor its hash.</summary>
public sealed record AccountSummary(
    Guid Id, string Username, string? Name, bool IsActive, bool MustChangePassword, bool IsLocked, bool IsSystem,
    IReadOnlyList<AccountRole> Roles);

public enum AccountChangeStatus
{
    Done,
    Invalid,
    NotFound,
    /// <summary>Nobody changes their own account from the users screen.</summary>
    OwnAccount,
    /// <summary>The system account is seen and not touched (change 0-2-2, decision 8).</summary>
    SystemAccount,
}

public sealed record AccountChange(AccountChangeStatus Status, AccountSummary? Account, IReadOnlyList<FieldError> Errors);

/// <summary>
/// What whoever has the Users view does to the accounts of others: create them, give and take
/// roles, deactivate, reactivate, unlock and set temporary passwords (change 0-2-1, decisions 10 and 15).
/// Any person may lose the administrator role or be deactivated: the system account stays (change 0-2-2, decision 10).
/// </summary>
public sealed class AccountAdministration(NpgsqlDataSource dataSource, Sessions sessions, TimeProvider clock, AccessLog? log = null)
{
    // Arbitrary, fixed number: changes to accounts take turns.
    private const long AccountsLock = 0x4F534D45_41434354; // "OSMEACCT"

    private const string UniqueViolation = "23505";

    /// <summary>Every account, active or not, by username, each with its active roles.</summary>
    public async Task<IReadOnlyList<AccountSummary>> ListAsync(CancellationToken cancel = default)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancel);
        return await ReadAsync(connection, null, null, cancel);
    }

    /// <summary>
    /// The roles that can be given to an account: the active ones, by name. Only their names: what
    /// each one grants is for whoever has the Roles view.
    /// </summary>
    public async Task<IReadOnlyList<AccountRole>> AssignableRolesAsync(CancellationToken cancel = default)
    {
        var roles = new List<AccountRole>();
        await using var list = dataSource.CreateCommand("SELECT id, name FROM core.role WHERE is_active ORDER BY lower(name)");
        await using var reader = await list.ExecuteReaderAsync(cancel);
        while (await reader.ReadAsync(cancel)) roles.Add(new AccountRole(reader.GetGuid(0), reader.GetString(1)));
        return roles;
    }

    /// <summary>The password given here is temporary: whoever gets in with it can only change it.</summary>
    public async Task<AccountChange> CreateAsync(
        string username, PersonName name, string password, IReadOnlyList<string> roles, Actor by, CancellationToken cancel = default)
    {
        username = UsernameRules.Normalize(username);
        name = name.Normalized();

        await using var connection = await dataSource.OpenConnectionAsync(cancel);
        await using var transaction = await connection.BeginTransactionAsync(cancel);
        await ExecuteAsync(connection, transaction, "SELECT pg_advisory_xact_lock($1)", cancel, AccountsLock);

        var errors = new List<FieldError>();
        var broken = UsernameRules.Check(username);
        errors.AddRange(broken.Select(code => new FieldError("username", code)));
        if (broken.Count == 0 && await ExistsAsync(connection, transaction, "SELECT 1 FROM core.user_account WHERE username = $1", cancel, username))
            errors.Add(new FieldError("username", "taken"));
        name.Check(errors, InitialSetup.PersonNameMaxLength);
        errors.AddRange(PasswordRules.Check(password).Select(code => new FieldError("password", code)));
        var assignable = await CheckRolesAsync(connection, transaction, errors, roles, cancel);
        if (errors.Count > 0) return new AccountChange(AccountChangeStatus.Invalid, null, errors);

        var now = clock.GetUtcNow();
        var id = Guid.CreateVersion7(now);
        try
        {
            await ExecuteAsync(connection, transaction, """
                INSERT INTO core.user_account
                    (id, username, given_name, first_surname, second_surname, password_hash, must_change_password,
                     created_at, created_by, updated_at, updated_by)
                VALUES ($1, $2, $3, $4, $5, $6, true, $7, $8, $7, $8)
                """, cancel, id, username, name.GivenName, name.FirstSurname, (object?)name.SecondSurname ?? DBNull.Value,
                await PasswordHasher.HashAsync(password, cancel), now, by.Id);
        }
        catch (PostgresException taken) when (taken.SqlState == UniqueViolation)
        {
            return new AccountChange(AccountChangeStatus.Invalid, null, [new FieldError("username", "taken")]);
        }
        await AssignAsync(connection, transaction, id, assignable.Select(r => r.Id), by.Id, now, cancel);

        var account = (await ReadAsync(connection, transaction, id, cancel)).Single();
        await transaction.CommitAsync(cancel);

        log?.Info("{Actor} created account {Username}", by.Username, username);
        if (assignable.Any(r => r.IsAdministrator))
            log?.Warn("{Actor} gave the administrator role to {Username}", by.Username, username);
        return new AccountChange(AccountChangeStatus.Done, account, []);
    }

    /// <summary>
    /// What comes as null stays as it was. The roles, when they come, replace the active ones the
    /// account has; an assignment to a deactivated role is not shown, so it is kept for when the
    /// role comes back. A new password is temporary, ends the sessions of the account and unlocks it.
    /// </summary>
    public async Task<AccountChange> UpdateAsync(
        Guid id, IReadOnlyList<string>? roles, bool? isActive, bool unlock, string? password, Actor by,
        CancellationToken cancel = default)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancel);
        await using var transaction = await connection.BeginTransactionAsync(cancel);
        await ExecuteAsync(connection, transaction, "SELECT pg_advisory_xact_lock($1)", cancel, AccountsLock);

        string username;
        bool wasActive, wasAdministrator, isSystem;
        await using (var find = new NpgsqlCommand("""
            SELECT u.username, u.is_active, u.is_system, EXISTS (
                SELECT 1 FROM core.role_user_account ru JOIN core.role r ON r.id = ru.role_id
                WHERE ru.user_account_id = u.id AND r.origin = $2)
            FROM core.user_account u WHERE u.id = $1 FOR UPDATE OF u
            """, connection, transaction))
        {
            find.Parameters.AddWithValue(id);
            find.Parameters.AddWithValue(CoreSchema.AdministratorRole);
            await using var reader = await find.ExecuteReaderAsync(cancel);
            if (!await reader.ReadAsync(cancel)) return new AccountChange(AccountChangeStatus.NotFound, null, []);
            username = reader.GetString(0);
            wasActive = reader.GetBoolean(1);
            isSystem = reader.GetBoolean(2);
            wasAdministrator = reader.GetBoolean(3);
        }

        // Whoever asks, itself included, and whatever is asked.
        if (isSystem) return new AccountChange(AccountChangeStatus.SystemAccount, null, []);

        // The own password has its own route, which asks for the current one.
        if (id == by.Id) return new AccountChange(AccountChangeStatus.OwnAccount, null, []);

        var errors = new List<FieldError>();
        if (password is not null) errors.AddRange(PasswordRules.Check(password).Select(code => new FieldError("password", code)));
        var assignable = roles is null ? null : await CheckRolesAsync(connection, transaction, errors, roles, cancel);
        if (errors.Count > 0) return new AccountChange(AccountChangeStatus.Invalid, null, errors);

        var staysActive = isActive ?? wasActive;
        var staysAdministrator = assignable?.Any(r => r.IsAdministrator) ?? wasAdministrator;
        var now = clock.GetUtcNow();
        if (assignable is not null)
        {
            await ExecuteAsync(connection, transaction, """
                DELETE FROM core.role_user_account ru USING core.role r
                WHERE r.id = ru.role_id AND r.is_active AND ru.user_account_id = $1
                """, cancel, id);
            await AssignAsync(connection, transaction, id, assignable.Select(r => r.Id), by.Id, now, cancel);
        }

        var clearsLock = unlock || password is not null;
        await ExecuteAsync(connection, transaction, """
            UPDATE core.user_account SET
                is_active = $2,
                password_hash = coalesce($3, password_hash),
                must_change_password = must_change_password OR $3 IS NOT NULL,
                failed_attempts = CASE WHEN $4 THEN 0 ELSE failed_attempts END,
                locked_until = CASE WHEN $4 THEN NULL ELSE locked_until END,
                updated_at = $5, updated_by = $6, version = version + 1
            WHERE id = $1
            """, cancel, id, staysActive, password is null ? DBNull.Value : await PasswordHasher.HashAsync(password, cancel), clearsLock, now, by.Id);

        // Whoever is deactivated or gets a new password is out on their next request: their
        // sessions end in this same transaction, so the change never stands without it.
        if (!staysActive || password is not null) await sessions.CloseAllAsync(connection, transaction, id, cancel: cancel);

        var account = (await ReadAsync(connection, transaction, id, cancel)).Single();
        await transaction.CommitAsync(cancel);

        if (assignable is not null)
        {
            log?.Info("{Actor} changed the roles of {Username}", by.Username, username);
            if (!wasAdministrator && staysAdministrator)
                log?.Warn("{Actor} gave the administrator role to {Username}", by.Username, username);
        }
        if (wasActive != staysActive)
            log?.Info(staysActive ? "{Actor} reactivated account {Username}" : "{Actor} deactivated account {Username}", by.Username, username);
        if (unlock) log?.Info("{Actor} unlocked account {Username}", by.Username, username);
        if (password is not null) log?.Info("{Actor} set a temporary password for {Username}", by.Username, username);
        return new AccountChange(AccountChangeStatus.Done, account, []);
    }

    private sealed record AssignableRole(Guid Id, bool IsAdministrator);

    /// <summary>The roles to assign, which must exist and be active; what is not is reported as it came.</summary>
    private static async Task<List<AssignableRole>> CheckRolesAsync(
        NpgsqlConnection connection, NpgsqlTransaction transaction, List<FieldError> errors, IReadOnlyList<string> roles,
        CancellationToken cancel)
    {
        var asked = roles.Select(text => Guid.TryParse(text, out var id) ? id : (Guid?)null).ToList();
        var found = new Dictionary<Guid, AssignableRole>();
        await using (var list = new NpgsqlCommand(
            "SELECT id, origin FROM core.role WHERE is_active AND id = ANY($1)", connection, transaction))
        {
            list.Parameters.AddWithValue(asked.OfType<Guid>().ToArray());
            await using var reader = await list.ExecuteReaderAsync(cancel);
            while (await reader.ReadAsync(cancel))
                found[reader.GetGuid(0)] = new AssignableRole(
                    reader.GetGuid(0), !reader.IsDBNull(1) && reader.GetString(1) == CoreSchema.AdministratorRole);
        }

        var unknown = roles.Where((_, i) => asked[i] is not { } id || !found.ContainsKey(id)).Distinct().ToList();
        if (unknown.Count > 0) errors.Add(new FieldError("roles", "unknown_role", Values: unknown));
        return [.. found.Values];
    }

    private static async Task AssignAsync(
        NpgsqlConnection connection, NpgsqlTransaction transaction, Guid accountId, IEnumerable<Guid> roleIds, Guid by,
        DateTimeOffset now, CancellationToken cancel)
    {
        foreach (var roleId in roleIds)
            await ExecuteAsync(connection, transaction, """
                INSERT INTO core.role_user_account (id, role_id, user_account_id, created_at, created_by) VALUES ($1, $2, $3, $4, $5)
                """, cancel, Guid.CreateVersion7(now), roleId, accountId, now, by);
    }

    private async Task<List<AccountSummary>> ReadAsync(
        NpgsqlConnection connection, NpgsqlTransaction? transaction, Guid? only, CancellationToken cancel)
    {
        var rolesOf = new Dictionary<Guid, List<AccountRole>>();
        await using (var list = new NpgsqlCommand("""
            SELECT ru.user_account_id, r.id, r.name FROM core.role_user_account ru
            JOIN core.role r ON r.id = ru.role_id AND r.is_active
            WHERE $1::uuid IS NULL OR ru.user_account_id = $1
            ORDER BY lower(r.name)
            """, connection, transaction))
        {
            list.Parameters.AddWithValue((object?)only ?? DBNull.Value);
            await using var reader = await list.ExecuteReaderAsync(cancel);
            while (await reader.ReadAsync(cancel))
            {
                if (!rolesOf.TryGetValue(reader.GetGuid(0), out var roles)) rolesOf[reader.GetGuid(0)] = roles = [];
                roles.Add(new AccountRole(reader.GetGuid(1), reader.GetString(2)));
            }
        }

        var now = clock.GetUtcNow();
        var accounts = new List<AccountSummary>();
        await using (var list = new NpgsqlCommand($"""
            SELECT id, username, {Accounts.NameSql}, is_active, must_change_password, locked_until, is_system FROM core.user_account
            WHERE $1::uuid IS NULL OR id = $1 ORDER BY username
            """, connection, transaction))
        {
            list.Parameters.AddWithValue((object?)only ?? DBNull.Value);
            await using var reader = await list.ExecuteReaderAsync(cancel);
            while (await reader.ReadAsync(cancel))
            {
                var id = reader.GetGuid(0);
                var isLocked = SignIn.IsWaiting(reader.IsDBNull(5) ? null : reader.GetFieldValue<DateTimeOffset>(5), now);
                accounts.Add(new AccountSummary(
                    id, reader.GetString(1), reader.IsDBNull(2) ? null : reader.GetString(2), reader.GetBoolean(3), reader.GetBoolean(4),
                    isLocked, reader.GetBoolean(6),
                    rolesOf.GetValueOrDefault(id) ?? []));
            }
        }
        return accounts;
    }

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
