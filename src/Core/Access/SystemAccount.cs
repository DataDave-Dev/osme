// SPDX-License-Identifier: LGPL-3.0-or-later
using System.Security.Cryptography;
using Npgsql;

namespace Osme.Core.Access;

/// <summary>
/// Receives the temporary password of the system account when the start issues one. Nothing
/// registers it in a real server: it is how the tests get the password without reading the
/// console (change 0-2-2, decision 22).
/// </summary>
public delegate void SystemPasswordIssued(string password);

/// <summary>
/// The account every installation has: `system`, administrator, which nobody deactivates
/// (documents/decisiones/0029-cuenta-de-sistema.md; change 0-2-2). The server creates it at the
/// start when it is missing, with a generated temporary password it hands over once.
/// </summary>
public static class SystemAccount
{
    /// <summary>Reserved: no account of a person may have it.</summary>
    public const string Username = "system";

    /// <summary>Starting the server with this gives the system account a new temporary password.</summary>
    public const string ResetArgument = "--reset-system-password";

    /// <summary>
    /// With this the server only gives the system account a new temporary password, says it to
    /// whoever ran it and ends: nothing is served, and another server may be running on the same
    /// database (change 0-5-1, decisions 5 and 16).
    /// </summary>
    public const string IssueArgument = "--issue-system-password";

    /// <summary>
    /// Whether the arguments of this start ask for the reset. The argument goes alone and exactly
    /// as written: one that only looks like it stops the start, so that whoever meant a reset
    /// does not get a server that started without doing it.
    /// </summary>
    /// <exception cref="ArgumentException">An argument begins like the reset one and is not it.</exception>
    public static bool IsResetAsked(IReadOnlyCollection<string> arguments) => IsAsked(arguments, ResetArgument);

    /// <summary>Whether this start is only to say a new temporary password; written as strictly as the reset.</summary>
    /// <exception cref="ArgumentException">An argument begins like it and is not it.</exception>
    public static bool IsIssueAsked(IReadOnlyCollection<string> arguments) => IsAsked(arguments, IssueArgument);

    private static bool IsAsked(IReadOnlyCollection<string> arguments, string argument)
    {
        if (arguments.FirstOrDefault(a => a != argument && a.StartsWith(argument, StringComparison.OrdinalIgnoreCase)) is { } almost)
            throw new ArgumentException(
                $"'{almost}' is not an argument of the server. To give the system account a new temporary password, start it with exactly '{argument}', without a value.");
        return arguments.Contains(argument);
    }

    public const int PasswordGroups = 4;
    public const int PasswordGroupLength = 5;

    // Without the ones that look alike: 0, O, 1, I and l. The hyphen between groups is the symbol.
    private const string Uppercase = "ABCDEFGHJKLMNPQRSTUVWXYZ";
    private const string Lowercase = "abcdefghijkmnopqrstuvwxyz";
    private const string Digits = "23456789";

    // The same lock as CoreSchema.EnsureAsync: two servers starting at once take turns.
    private const long StartupLock = 0x4F534D45; // "OSME"

    /// <summary>Twenty random characters in four groups, with at least one of each class.</summary>
    public static string GeneratePassword()
    {
        while (true)
        {
            var characters = RandomNumberGenerator.GetString(Uppercase + Lowercase + Digits, PasswordGroups * PasswordGroupLength);
            // Drawn again, whole, when a class is missing: fixing one position would make it less random.
            if (!characters.Any(Uppercase.Contains) || !characters.Any(Lowercase.Contains) || !characters.Any(Digits.Contains)) continue;
            return string.Join('-', characters.Chunk(PasswordGroupLength).Select(group => new string(group)));
        }
    }

    /// <summary>
    /// Runs at every start, after <see cref="CoreSchema.EnsureAsync"/>. Creates the system account
    /// when it is missing; with <paramref name="resetPassword"/> gives the existing one a new
    /// temporary password, ends its sessions and lifts its lock. Returns the password it issued,
    /// or null. The log gets it in one line, once; the database only keeps its hash. Without
    /// <paramref name="writesPassword"/> the log says how to ask for one instead: the one of
    /// Windows is read by people who do not run the server (change 0-5-1, decision 6).
    /// </summary>
    /// <exception cref="InvalidOperationException">An account of a person has the reserved username: the server must not start.</exception>
    public static async Task<string?> EnsureAsync(
        NpgsqlDataSource dataSource, TimeProvider clock, AccessLog? log = null, bool resetPassword = false,
        bool writesPassword = true, CancellationToken cancel = default)
    {
        string? password = null;
        var created = false;

        await using (var connection = await dataSource.OpenConnectionAsync(cancel))
        await using (var transaction = await connection.BeginTransactionAsync(cancel))
        {
            await using (var guard = new NpgsqlCommand("SELECT pg_advisory_xact_lock($1)", connection, transaction))
            {
                guard.Parameters.AddWithValue(StartupLock);
                await guard.ExecuteNonQueryAsync(cancel);
            }

            Guid? id = null;
            await using (var find = new NpgsqlCommand(
                "SELECT id, is_system FROM core.user_account WHERE username = $1 OR is_system", connection, transaction))
            {
                find.Parameters.AddWithValue(Username);
                await using var reader = await find.ExecuteReaderAsync(cancel);
                while (await reader.ReadAsync(cancel))
                {
                    if (reader.GetBoolean(1))
                    {
                        id = reader.GetGuid(0);
                        continue;
                    }
                    // Only on installations older than the system account. The server does not
                    // rename nor take over the account of a person (change 0-2-2, decision 12).
                    log?.Critical(
                        "start stopped: the username {Username} is reserved for the system account and an account of a person has it; nothing was changed",
                        Username);
                    throw new InvalidOperationException(
                        $"The username '{Username}' is reserved for the system account and an account of a person has it. The server does not start.");
                }
            }

            var now = clock.GetUtcNow();
            if (id is null)
            {
                created = true;
                password = GeneratePassword();
                var accountId = Guid.CreateVersion7(now);

                // No name of a person, and no author: nobody created it.
                await using (var account = new NpgsqlCommand("""
                    INSERT INTO core.user_account (id, username, is_system, password_hash, must_change_password, created_at, updated_at)
                    VALUES ($1, $2, true, $3, true, $4, $4)
                    """, connection, transaction))
                {
                    account.Parameters.AddWithValue(accountId);
                    account.Parameters.AddWithValue(Username);
                    account.Parameters.AddWithValue(PasswordHasher.Hash(password));
                    account.Parameters.AddWithValue(now);
                    await account.ExecuteNonQueryAsync(cancel);
                }

                await using var role = new NpgsqlCommand("""
                    INSERT INTO core.role_user_account (id, role_id, user_account_id, created_at)
                    SELECT $1, id, $2, $3 FROM core.role WHERE origin = $4
                    """, connection, transaction);
                role.Parameters.AddWithValue(Guid.CreateVersion7(now));
                role.Parameters.AddWithValue(accountId);
                role.Parameters.AddWithValue(now);
                role.Parameters.AddWithValue(CoreSchema.AdministratorRole);
                if (await role.ExecuteNonQueryAsync(cancel) != 1)
                    throw new InvalidOperationException("The administrator role is missing: CoreSchema.EnsureAsync must run first.");
            }
            else if (resetPassword)
            {
                password = GeneratePassword();
                await using (var update = new NpgsqlCommand("""
                    UPDATE core.user_account
                    SET password_hash = $2, must_change_password = true, failed_attempts = 0, locked_until = NULL,
                        updated_at = $3, version = version + 1
                    WHERE id = $1
                    """, connection, transaction))
                {
                    update.Parameters.AddWithValue(id.Value);
                    update.Parameters.AddWithValue(PasswordHasher.Hash(password));
                    update.Parameters.AddWithValue(now);
                    await update.ExecuteNonQueryAsync(cancel);
                }

                await new Sessions(dataSource, clock).CloseAllAsync(connection, transaction, id.Value, cancel: cancel);
            }

            await transaction.CommitAsync(cancel);
        }

        if (password is null) return null;

        // Written once the account holds it: a password in the log that opens nothing would only confuse.
        if (created) log?.Info("system account {Username} created with the administrator role", Username);
        else log?.Warn("password of the system account {Username} reset from the server; its sessions were closed", Username);
        if (!writesPassword)
        {
            log?.Critical(
                "the temporary password of the system account {Username} is not written here; the server run with {Argument} gives a new one to whoever runs it",
                Username, IssueArgument);
            return password;
        }
        // The only line that ever carries a password: it is temporary, and whoever reads it has the server.
        // At the highest level: a log turned down to errors must not leave the installation without it.
        log?.Critical(
            "temporary password of the system account {Username}, written this once; whoever signs in with it must change it: {Password}",
            Username, password);
        return password;
    }
}
