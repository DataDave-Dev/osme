// SPDX-License-Identifier: LGPL-3.0-or-later
using Npgsql;
using Osme.Core.Documents;

namespace Osme.Core.Access;

public sealed record AccountRole(Guid Id, string Name);

/// <summary>An account as a record that points at it shows it: who it is, and nothing else of the account.</summary>
/// <param name="Name">The full name of the person; null for the system account, which has none.</param>
public sealed record AccountReference(Guid Id, string? Name);

/// <summary>
/// An account as the rest of the server sees it. Never carries the password nor its hash. The
/// system account has no name of a person: the interface names it.
/// </summary>
public sealed record Account(
    Guid Id, string Username, string? Name, bool IsActive, bool MustChangePassword, bool IsSystem,
    bool IsAdministrator, IReadOnlyList<AccountRole> Roles, IReadOnlyList<Grant> Permissions)
{
    /// <summary>The scope the account has a permission with, or null when no active role of its grants it.</summary>
    public string? ScopeOf(string permission) => Permissions.FirstOrDefault(p => p.Key == permission)?.Scope;

    public bool Can(string permission) => ScopeOf(permission) is not null;
}

/// <summary>Accounts (core.user_account) and what their owner can do with their own.</summary>
public sealed class Accounts(
    NpgsqlDataSource dataSource, Sessions sessions, PermissionCatalog catalog, TimeProvider clock, AccessLog? log = null)
{
    /// <summary>The full name of a person as one text; null for the system account, which has none.</summary>
    internal const string NameSql = "CASE WHEN is_system THEN NULL ELSE concat_ws(' ', given_name, first_surname, second_surname) END";

    /// <summary>
    /// The account with its active roles and what they add up to, or null when it does not exist.
    /// Read on every request, so a change to a role or to an account holds from the next one.
    /// </summary>
    public async Task<Account?> FindAsync(Guid id, CancellationToken cancel = default)
    {
        string username;
        string? name;
        bool isActive, mustChangePassword, isSystem;
        await using (var find = dataSource.CreateCommand($"SELECT username, {NameSql}, is_active, must_change_password, is_system FROM core.user_account WHERE id = $1"))
        {
            find.Parameters.AddWithValue(id);
            await using var reader = await find.ExecuteReaderAsync(cancel);
            if (!await reader.ReadAsync(cancel)) return null;
            username = reader.GetString(0);
            name = reader.IsDBNull(1) ? null : reader.GetString(1);
            isActive = reader.GetBoolean(2);
            mustChangePassword = reader.GetBoolean(3);
            isSystem = reader.GetBoolean(4);
        }

        var roles = new List<AccountRole>();
        var isAdministrator = false;
        await using (var list = dataSource.CreateCommand("""
            SELECT r.id, r.name, r.origin FROM core.role_user_account ru
            JOIN core.role r ON r.id = ru.role_id
            WHERE ru.user_account_id = $1 AND r.is_active
            ORDER BY lower(r.name)
            """))
        {
            list.Parameters.AddWithValue(id);
            await using var reader = await list.ExecuteReaderAsync(cancel);
            while (await reader.ReadAsync(cancel))
            {
                roles.Add(new AccountRole(reader.GetGuid(0), reader.GetString(1)));
                if (!reader.IsDBNull(2) && reader.GetString(2) == CoreSchema.AdministratorRole) isAdministrator = true;
            }
        }

        var permissions = isAdministrator ? catalog.All : await PermissionsOfAsync(id, cancel);
        return new Account(id, username, name, isActive, mustChangePassword, isSystem, isAdministrator, roles, permissions);
    }

    /// <summary>
    /// An active account of a person that has the permission $1: through an active role that
    /// grants it, or through the administrator role ($2), which grants everything. The system
    /// account is for installing and recovering, not for attending: it is never one of them
    /// (change 0-3-1, decision 16.4).
    /// </summary>
    private const string HoldsSql = """
        u.is_active AND NOT u.is_system AND EXISTS (
            SELECT 1 FROM core.role_user_account ru
            JOIN core.role r ON r.id = ru.role_id AND r.is_active
            WHERE ru.user_account_id = u.id AND (r.origin = $2 OR EXISTS (
                SELECT 1 FROM core.role_permission rp WHERE rp.role_id = r.id AND rp.permission = $1)))
        """;

    /// <summary>The accounts a permission makes eligible, by name: see <see cref="HoldsSql"/>.</summary>
    public async Task<IReadOnlyList<AccountReference>> ListWithAsync(string permission, CancellationToken cancel = default)
    {
        var accounts = new List<AccountReference>();
        await using var list = dataSource.CreateCommand(
            $"SELECT u.id, {NameSql} FROM core.user_account u WHERE {HoldsSql} ORDER BY lower({NameSql}), u.id");
        list.Parameters.AddWithValue(permission);
        list.Parameters.AddWithValue(CoreSchema.AdministratorRole);
        await using var reader = await list.ExecuteReaderAsync(cancel);
        while (await reader.ReadAsync(cancel))
            accounts.Add(new AccountReference(reader.GetGuid(0), reader.IsDBNull(1) ? null : reader.GetString(1)));
        return accounts;
    }

    /// <summary>
    /// Whether one account is eligible, asked inside the transaction that is about to point at it:
    /// no second connection is taken while a row is locked, and the account cannot be
    /// deactivated between the question and the commit.
    /// </summary>
    internal static async Task<bool> HoldsAsync(
        NpgsqlConnection connection, NpgsqlTransaction transaction, Guid account, string permission, CancellationToken cancel)
    {
        await using var find = new NpgsqlCommand(
            $"SELECT 1 FROM core.user_account u WHERE u.id = $3 AND {HoldsSql} FOR SHARE OF u", connection, transaction);
        find.Parameters.AddWithValue(permission);
        find.Parameters.AddWithValue(CoreSchema.AdministratorRole);
        find.Parameters.AddWithValue(account);
        return await find.ExecuteScalarAsync(cancel) is not null;
    }

    /// <summary>
    /// How the accounts of people are named where a record points at them, all of them at once:
    /// few accounts, asked for before a long answer starts instead of during it.
    /// </summary>
    public async Task<IReadOnlyDictionary<Guid, string>> NamesAsync(CancellationToken cancel = default)
    {
        var names = new Dictionary<Guid, string>();
        await using var list = dataSource.CreateCommand($"SELECT id, {NameSql} FROM core.user_account WHERE NOT is_system");
        await using var reader = await list.ExecuteReaderAsync(cancel);
        while (await reader.ReadAsync(cancel)) names[reader.GetGuid(0)] = reader.GetString(1);
        return names;
    }

    /// <summary>
    /// The sum of the active roles of an account. A role never takes away what another gives:
    /// with two scopes on the same permission the widest holds. What no loaded package gives
    /// meaning to grants nothing.
    /// </summary>
    private async Task<IReadOnlyList<Grant>> PermissionsOfAsync(Guid id, CancellationToken cancel)
    {
        var widest = new Dictionary<string, string>();
        await using var list = dataSource.CreateCommand("""
            SELECT rp.permission, rp.scope FROM core.role_user_account ru
            JOIN core.role r ON r.id = ru.role_id AND r.is_active
            JOIN core.role_permission rp ON rp.role_id = r.id
            WHERE ru.user_account_id = $1
            """);
        list.Parameters.AddWithValue(id);
        await using var reader = await list.ExecuteReaderAsync(cancel);
        while (await reader.ReadAsync(cancel))
        {
            var key = reader.GetString(0);
            if (!catalog.Contains(key)) continue;
            if (reader.GetString(1) == Grant.All || !widest.ContainsKey(key)) widest[key] = reader.GetString(1);
        }
        return [.. widest.Select(p => new Grant(p.Key, p.Value))];
    }

    /// <summary>
    /// The owner changes their own password presenting the current one. Empty when it was changed;
    /// then every other session of the account is closed and the one that asked stays.
    /// </summary>
    public async Task<IReadOnlyList<FieldError>> ChangeOwnPasswordAsync(
        Guid accountId, Guid sessionId, string currentPassword, string password, CancellationToken cancel = default)
    {
        var errors = new List<FieldError>();
        string username;

        await using (var connection = await dataSource.OpenConnectionAsync(cancel))
        await using (var transaction = await connection.BeginTransactionAsync(cancel))
        {
            string hash;
            int failedAttempts;
            DateTimeOffset? lockedUntil;
            await using (var find = new NpgsqlCommand(
                "SELECT password_hash, failed_attempts, locked_until, username FROM core.user_account WHERE id = $1 FOR UPDATE",
                connection, transaction))
            {
                find.Parameters.AddWithValue(accountId);
                await using var reader = await find.ExecuteReaderAsync(cancel);
                if (!await reader.ReadAsync(cancel)) throw new InvalidOperationException("The account of a session must exist.");
                hash = reader.GetString(0);
                failedAttempts = reader.GetInt32(1);
                lockedUntil = reader.IsDBNull(2) ? null : reader.GetFieldValue<DateTimeOffset>(2);
                username = reader.GetString(3);
            }

            // Asked with the row locked, as when signing in.
            var now = clock.GetUtcNow();

            // A wrong current password counts as a failed attempt, in the same count as signing in;
            // while the account waits nothing is accepted, and the answer does not tell the two apart.
            bool isRight;
            if (SignIn.IsWaiting(lockedUntil, now))
            {
                await PasswordHasher.VerifyAgainstNothingAsync(currentPassword, cancel);
                isRight = false;
            }
            else
            {
                (isRight, var locked) = await SignIn.VerifyCountingAsync(
                    connection, transaction, accountId, hash, failedAttempts, lockedUntil, currentPassword, now, cancel);
                if (locked) log?.Warn("account {Username} locked for {Minutes} minutes", username, (int)SignIn.LockTime.TotalMinutes);
            }
            if (!isRight) log?.Warn("{Username} gave a wrong current password when changing it", username);

            if (!isRight) errors.Add(new FieldError("current_password", "wrong_password"));
            errors.AddRange(PasswordRules.Check(password).Select(code => new FieldError("password", code)));
            // Only said to who proved knowing the current one.
            if (isRight && password == currentPassword) errors.Add(new FieldError("password", "same_as_current"));

            if (errors.Count == 0)
            {
                await using var update = new NpgsqlCommand("""
                    UPDATE core.user_account
                    SET password_hash = $2, must_change_password = false, updated_at = $3, updated_by = $1, version = version + 1
                    WHERE id = $1
                    """, connection, transaction);
                update.Parameters.AddWithValue(accountId);
                update.Parameters.AddWithValue(await PasswordHasher.HashAsync(password, cancel));
                update.Parameters.AddWithValue(now);
                await update.ExecuteNonQueryAsync(cancel);

                // The sessions on other devices end with the change, in the same transaction.
                await sessions.CloseAllAsync(connection, transaction, accountId, except: sessionId, cancel);
            }

            // Committed either way: a failure has to keep its count.
            await transaction.CommitAsync(cancel);
        }

        if (errors.Count == 0) log?.Info("{Username} changed their password", username);
        return errors;
    }
}
