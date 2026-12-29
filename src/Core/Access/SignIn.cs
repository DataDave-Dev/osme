// SPDX-License-Identifier: LGPL-3.0-or-later
using Npgsql;

namespace Osme.Core.Access;

/// <summary>A sign-in that worked.</summary>
public sealed record SignInResult(string Token, Guid UserAccountId, bool MustChangePassword);

/// <summary>Signing in with username and password, and the brake on repeated failures.</summary>
public sealed class SignIn(NpgsqlDataSource dataSource, Sessions sessions, TimeProvider clock, AccessLog? log = null)
{
    public const int MaxFailedAttempts = 5;
    public static readonly TimeSpan LockTime = TimeSpan.FromMinutes(15);

    /// <summary>
    /// Whether an account is in its wait. One that ends later than a wait lasts was set before the
    /// clock of the machine was set back, and does not count: it would keep the account out for
    /// hours. As with the records, a minute is taken for an adjustment. Decided by David De Leon
    /// (DataDave-Dev) on 2026-12-29.
    /// </summary>
    internal static bool IsWaiting(DateTimeOffset? lockedUntil, DateTimeOffset now) =>
        lockedUntil > now && lockedUntil <= now + LockTime + TimeSpan.FromMinutes(1);

    /// <summary>How many sign-ins one network address may try in <see cref="AttemptsWindow"/>, right or wrong.</summary>
    public const int MaxAttemptsPerAddress = 10;
    public static readonly TimeSpan AttemptsWindow = TimeSpan.FromMinutes(1);

    // ponytail: kept in memory, per server. With several servers behind one name each counts its
    // own; a shared count belongs in the database when that day comes.
    private const int AddressesBeforeSweep = 10_000;
    // Timestamps and not hours: a machine whose clock is set back would keep the attempts made
    // before that in its future, and an address out for hours.
    private readonly Dictionary<string, Queue<long>> _attempts = [];
    private long? _sweptAt;

    private bool IsRecent(long at) => clock.GetElapsedTime(at) < AttemptsWindow;

    /// <summary>How many addresses are being remembered: for the tests of the sweep.</summary>
    internal int CountedAddresses
    {
        get
        {
            lock (_attempts) return _attempts.Count;
        }
    }

    /// <summary>Whether an address still has an attempt in this minute, without counting one.</summary>
    public bool HasAttemptsLeft(string? from)
    {
        lock (_attempts)
        {
            return !_attempts.TryGetValue(from ?? "", out var recent)
                || recent.Count(IsRecent) < MaxAttemptsPerAddress;
        }
    }

    /// <summary>
    /// Counts an attempt from an address and says whether it may go on. The eleventh within a
    /// minute may not, and is not counted: once the oldest is a minute old there is room again.
    /// Asked once the attempt has arrived whole; <see cref="HasAttemptsLeft"/> is what refuses,
    /// before anything is read, the ones of an address that has none left.
    /// </summary>
    public bool TryCountAttempt(string? from)
    {
        var address = from ?? "";
        lock (_attempts)
        {
            // Addresses that stopped trying are forgotten, so the list cannot grow without end.
            // At most once per window: with that many addresses all still trying, a sweep removes nothing.
            if (_attempts.Count >= AddressesBeforeSweep && !(_sweptAt is { } swept && IsRecent(swept)))
            {
                _sweptAt = clock.GetTimestamp();
                foreach (var idle in _attempts.Where(a => !a.Value.Any(IsRecent)).Select(a => a.Key).ToList())
                    _attempts.Remove(idle);
            }

            if (!_attempts.TryGetValue(address, out var recent)) _attempts[address] = recent = new Queue<long>();
            while (recent.TryPeek(out var oldest) && !IsRecent(oldest)) recent.Dequeue();
            if (recent.Count >= MaxAttemptsPerAddress) return false;
            recent.Enqueue(clock.GetTimestamp());
            return true;
        }
    }

    /// <summary>First key of the advisory lock that puts the attempts on one username in line ("OSMU").</summary>
    public const int UsernameLock = 0x4F534D55;

    /// <summary>
    /// Null when the sign-in is refused. An unknown user, a wrong password, a deactivated account
    /// and a locked one get the same answer after the same work, so nothing tells them apart.
    /// </summary>
    /// <param name="from">Where the attempt comes from, for the log.</param>
    public async Task<SignInResult?> SignInAsync(
        string username, string password, string? from = null, CancellationToken cancel = default)
    {
        var address = from ?? "an unknown address";
        username = UsernameRules.Normalize(username);
        Guid id;
        bool mustChangePassword;
        string token;

        await using (var connection = await dataSource.OpenConnectionAsync(cancel))
        await using (var transaction = await connection.BeginTransactionAsync(cancel))
        {
            // Attempts on one username go one at a time whether the account exists or not: the row
            // lock below only exists for a real account, and that difference could be timed.
            await using (var line = new NpgsqlCommand(
                "SELECT pg_advisory_xact_lock($1, hashtext($2))", connection, transaction))
            {
                line.Parameters.AddWithValue(UsernameLock);
                line.Parameters.AddWithValue(username);
                await line.ExecuteNonQueryAsync(cancel);
            }

            string hash;
            bool isActive;
            int failedAttempts;
            DateTimeOffset? lockedUntil;

            // The row stays locked while the password is checked: parallel guesses cannot skip the count.
            await using (var find = new NpgsqlCommand("""
                SELECT id, password_hash, is_active, must_change_password, failed_attempts, locked_until
                FROM core.user_account WHERE username = $1 FOR UPDATE
                """, connection, transaction))
            {
                find.Parameters.AddWithValue(username);
                await using var reader = await find.ExecuteReaderAsync(cancel);
                var exists = await reader.ReadAsync(cancel);
                id = exists ? reader.GetGuid(0) : Guid.Empty;
                hash = exists ? reader.GetString(1) : "";
                isActive = exists && reader.GetBoolean(2);
                mustChangePassword = exists && reader.GetBoolean(3);
                failedAttempts = exists ? reader.GetInt32(4) : 0;
                lockedUntil = exists && !reader.IsDBNull(5) ? reader.GetFieldValue<DateTimeOffset>(5) : null;
            }

            // Asked with the row locked: an attempt that stood in line for it knows a wait set meanwhile.
            var now = clock.GetUtcNow();

            // An unknown user, and a deactivated or waiting account, are refused without counting
            // or extending the wait.
            if (!isActive || IsWaiting(lockedUntil, now))
            {
                await PasswordHasher.VerifyAgainstNothingAsync(password, cancel);
                await CommitAsWrittenAsync(connection, transaction, cancel);
                // For an unknown user, not the text that was typed: it may be a password in the wrong field.
                if (id == Guid.Empty) log?.Warn("sign-in failed for unknown user from {Address}", address);
                else log?.Warn("sign-in failed for {Username} from {Address}", username, address);
                return null;
            }

            var (isRight, locked) = await VerifyCountingAsync(
                connection, transaction, id, hash, failedAttempts, lockedUntil, password, now, cancel);

            if (!isRight)
            {
                // Committed: a failure has to keep its count.
                await transaction.CommitAsync(cancel);
                log?.Warn("sign-in failed for {Username} from {Address}", username, address);
                if (locked) log?.Warn("account {Username} locked for {Minutes} minutes", username, (int)LockTime.TotalMinutes);
                return null;
            }

            // The session is born with the row still locked: whoever deactivates the account or
            // gives it a new password right after finds it and ends it.
            token = await sessions.CreateAsync(connection, transaction, id, cancel);
            await transaction.CommitAsync(cancel);
        }

        log?.Info("signed in {Username} from {Address}", username, address);
        return new SignInResult(token, id, mustChangePassword);
    }

    /// <summary>
    /// Ends an attempt that changed nothing the way one that counted a failure ends: as a
    /// transaction that wrote, whose commit waits for the disk. A password too long to hash is
    /// refused at once, and without this the wait for the disk alone told a real account from
    /// none (change 0-2-1, decision 31). What is left apart is the write of one row, not the wait.
    /// </summary>
    private static async Task CommitAsWrittenAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, CancellationToken cancel)
    {
        // A shared lock on the row of the company is written to the log of the database, which
        // is what makes a commit wait; it changes nothing and many hold it at once. Asking for the
        // number of the transaction is not enough: measured, that commit does not wait. Without a
        // company there is no row and nothing waits: until the initial setup the only account is the
        // one of the system, whose username is no secret.
        await using (var mark = new NpgsqlCommand("SELECT 1 FROM core.company LIMIT 1 FOR KEY SHARE", connection, transaction))
            await mark.ExecuteScalarAsync(cancel);
        await transaction.CommitAsync(cancel);
    }

    /// <summary>
    /// Checks a password against an account that is not waiting and keeps its count of failures:
    /// the fifth in a row starts the wait, a right one starts the count again. The caller holds
    /// the row locked and commits. Says too whether this failure started the wait.
    /// </summary>
    internal static async Task<(bool IsRight, bool Locked)> VerifyCountingAsync(
        NpgsqlConnection connection, NpgsqlTransaction transaction, Guid id, string hash,
        int failedAttempts, DateTimeOffset? lockedUntil, string password, DateTimeOffset now, CancellationToken cancel)
    {
        var isRight = await PasswordHasher.VerifyAsync(password, hash, cancel);

        // Once a wait is over the count starts from zero.
        var failures = isRight ? 0 : (lockedUntil is null ? failedAttempts : 0) + 1;
        var locks = failures >= MaxFailedAttempts;

        await using var update = new NpgsqlCommand(
            "UPDATE core.user_account SET failed_attempts = $2, locked_until = $3 WHERE id = $1", connection, transaction);
        update.Parameters.AddWithValue(id);
        update.Parameters.AddWithValue(locks ? 0 : failures);
        update.Parameters.AddWithValue(locks ? now + LockTime : DBNull.Value);
        await update.ExecuteNonQueryAsync(cancel);
        return (isRight, locks);
    }
}
