// SPDX-License-Identifier: LGPL-3.0-or-later
using Osme.Core.Access;

namespace Osme.Tests;

public class SignInTests
{
    private const string Right = AccessDatabase.Password;
    private const string Wrong = "Abcdef1?";
    private static readonly TimeSpan Wait = TimeSpan.FromMinutes(15);

    [Fact]
    public async Task The_right_username_and_password_start_a_session()
    {
        await using var access = await AccessDatabase.CreateAsync();
        var account = await access.AddAccountAsync("mlopez");

        var result = await access.SignIn.SignInAsync("mlopez", Right);

        Assert.Equal(account, result!.UserAccountId);
        Assert.Equal(account, (await access.Sessions.ResolveAsync(result.Token))?.UserAccountId);
    }

    [Theory]
    [InlineData("MLopez")]
    [InlineData("  mlopez ")]
    public async Task The_username_ignores_case_and_surrounding_spaces(string typed)
    {
        await using var access = await AccessDatabase.CreateAsync();
        await access.AddAccountAsync("mlopez");

        Assert.NotNull(await access.SignIn.SignInAsync(typed, Right));
    }

    [Fact]
    public async Task A_wrong_password_an_unknown_user_and_a_deactivated_account_get_the_same_refusal()
    {
        await using var access = await AccessDatabase.CreateAsync();
        await access.AddAccountAsync("mlopez");
        await access.AddAccountAsync("gone", isActive: false);

        Assert.Null(await access.SignIn.SignInAsync("mlopez", Wrong));
        Assert.Null(await access.SignIn.SignInAsync("nobody", Right));
        Assert.Null(await access.SignIn.SignInAsync("gone", Right));
        Assert.Equal(0L, await access.SessionCountAsync());
    }

    [Fact]
    public async Task The_password_is_not_trimmed_nor_case_folded()
    {
        await using var access = await AccessDatabase.CreateAsync();
        await access.AddAccountAsync("mlopez");

        Assert.Null(await access.SignIn.SignInAsync("mlopez", Right + " "));
        Assert.Null(await access.SignIn.SignInAsync("mlopez", Right.ToUpperInvariant()));
    }

    [Fact]
    public async Task After_five_failures_in_a_row_even_the_right_password_is_refused()
    {
        await using var access = await AccessDatabase.CreateAsync();
        await access.AddAccountAsync("mlopez");

        for (var i = 0; i < 5; i++) await access.SignIn.SignInAsync("mlopez", Wrong);

        Assert.Null(await access.SignIn.SignInAsync("mlopez", Right));
    }

    [Fact]
    public async Task Once_the_fifteen_minutes_pass_the_right_password_works()
    {
        await using var access = await AccessDatabase.CreateAsync();
        await access.AddAccountAsync("mlopez");
        for (var i = 0; i < 5; i++) await access.SignIn.SignInAsync("mlopez", Wrong);

        access.Clock.Advance(Wait - TimeSpan.FromSeconds(1));
        Assert.Null(await access.SignIn.SignInAsync("mlopez", Right));
        access.Clock.Advance(TimeSpan.FromSeconds(2));

        Assert.NotNull(await access.SignIn.SignInAsync("mlopez", Right));
    }

    [Theory]
    [InlineData("00:00:30", false)]
    [InlineData("00:01:00", false)]
    [InlineData("00:01:01", true)]
    [InlineData("06:00:00", true)]
    public async Task A_wait_set_before_the_clock_was_set_back_more_than_a_minute_does_not_count(string back, bool goesIn)
    {
        await using var access = await AccessDatabase.CreateAsync();
        await access.AddAccountAsync("mlopez");
        for (var i = 0; i < 5; i++) await access.SignIn.SignInAsync("mlopez", Wrong);

        access.Clock.Now -= TimeSpan.Parse(back, System.Globalization.CultureInfo.InvariantCulture);

        Assert.Equal(goesIn, await access.SignIn.SignInAsync("mlopez", Right) is not null);
    }

    [Fact]
    public async Task Whoever_keeps_failing_after_the_clock_was_set_back_waits_again()
    {
        await using var access = await AccessDatabase.CreateAsync();
        await access.AddAccountAsync("mlopez");
        for (var i = 0; i < 5; i++) await access.SignIn.SignInAsync("mlopez", Wrong);
        access.Clock.Now -= TimeSpan.FromHours(6);

        for (var i = 0; i < 5; i++) await access.SignIn.SignInAsync("mlopez", Wrong);

        Assert.Null(await access.SignIn.SignInAsync("mlopez", Right));
        access.Clock.Advance(Wait);
        Assert.NotNull(await access.SignIn.SignInAsync("mlopez", Right));
    }

    [Fact]
    public async Task Four_failures_do_not_lock_and_a_success_starts_the_count_again()
    {
        await using var access = await AccessDatabase.CreateAsync();
        await access.AddAccountAsync("mlopez");

        for (var i = 0; i < 4; i++) await access.SignIn.SignInAsync("mlopez", Wrong);
        Assert.NotNull(await access.SignIn.SignInAsync("mlopez", Right));
        for (var i = 0; i < 4; i++) await access.SignIn.SignInAsync("mlopez", Wrong);

        Assert.NotNull(await access.SignIn.SignInAsync("mlopez", Right));
    }

    [Fact]
    public async Task Attempts_during_the_wait_neither_count_nor_extend_it_and_afterwards_the_count_starts_from_zero()
    {
        await using var access = await AccessDatabase.CreateAsync();
        await access.AddAccountAsync("mlopez");
        for (var i = 0; i < 5; i++) await access.SignIn.SignInAsync("mlopez", Wrong);

        access.Clock.Advance(TimeSpan.FromMinutes(14));
        for (var i = 0; i < 10; i++) await access.SignIn.SignInAsync("mlopez", Wrong);
        access.Clock.Advance(TimeSpan.FromMinutes(2));

        for (var i = 0; i < 4; i++) await access.SignIn.SignInAsync("mlopez", Wrong);
        Assert.NotNull(await access.SignIn.SignInAsync("mlopez", Right));
    }

    [Fact]
    public async Task Failures_on_a_deactivated_account_change_nothing()
    {
        await using var access = await AccessDatabase.CreateAsync();
        await access.AddAccountAsync("gone", isActive: false);

        for (var i = 0; i < 6; i++) await access.SignIn.SignInAsync("gone", Wrong);

        Assert.Equal("0|", await access.Database.ScalarAsync<string>(
            "SELECT failed_attempts || '|' || coalesce(locked_until::text, '') FROM core.user_account"));
    }

    [Fact]
    public async Task The_result_says_when_the_password_must_be_changed()
    {
        await using var access = await AccessDatabase.CreateAsync();
        await access.AddAccountAsync("mlopez");
        Assert.False((await access.SignIn.SignInAsync("mlopez", Right))!.MustChangePassword);

        await access.Database.ScalarAsync<object>("UPDATE core.user_account SET must_change_password = true");

        Assert.True((await access.SignIn.SignInAsync("mlopez", Right))!.MustChangePassword);
    }

    [Theory]
    [InlineData("mlopez")]
    [InlineData("nobody")]
    public async Task Attempts_on_the_same_username_wait_in_line_whether_the_account_exists_or_not(string username)
    {
        await using var access = await AccessDatabase.CreateAsync();
        await access.AddAccountAsync("mlopez");

        // Someone else is in the middle of an attempt on that username.
        await using var connection = await access.Database.DataSource.OpenConnectionAsync();
        await using var transaction = await connection.BeginTransactionAsync();
        await using (var hold = new Npgsql.NpgsqlCommand(
            "SELECT pg_advisory_xact_lock($1, hashtext($2))", connection, transaction))
        {
            hold.Parameters.AddWithValue(Osme.Core.Access.SignIn.UsernameLock);
            hold.Parameters.AddWithValue(username);
            await hold.ExecuteNonQueryAsync();
        }

        var attempt = access.SignIn.SignInAsync(username.ToUpperInvariant(), "Wrong-1234");
        await Task.Delay(TimeSpan.FromSeconds(1));
        Assert.False(attempt.IsCompleted);

        await transaction.CommitAsync();
        Assert.Null(await attempt.WaitAsync(TimeSpan.FromSeconds(30)));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task An_attempt_that_stood_in_line_for_the_account_knows_a_wait_set_meanwhile(bool changesPassword)
    {
        await using var access = await AccessDatabase.CreateAsync();
        var account = await access.AddAccountAsync("mlopez");
        var accounts = new Accounts(access.Database.DataSource, access.Sessions, new PermissionCatalog([]), access.Clock);
        async Task<bool> GoesInAsync() => changesPassword
            ? (await accounts.ChangeOwnPasswordAsync(account, Guid.Empty, Right, "Another-2!")).Count == 0
            : await access.SignIn.SignInAsync("mlopez", Right) is not null;

        await using var connection = await access.Database.DataSource.OpenConnectionAsync();
        await using var transaction = await connection.BeginTransactionAsync();
        await using (var hold = new Npgsql.NpgsqlCommand("SELECT 1 FROM core.user_account WHERE id = $1 FOR UPDATE", connection, transaction))
        {
            hold.Parameters.AddWithValue(account);
            await hold.ExecuteNonQueryAsync();
        }
        var attempt = GoesInAsync();
        for (var tries = 0; tries < 300 && await access.Database.ScalarAsync<long>(
            "SELECT count(*) FROM pg_stat_activity WHERE datname = current_database() AND wait_event_type = 'Lock'") == 0; tries++)
            await Task.Delay(100);
        Assert.False(attempt.IsCompleted);

        // Long enough for that wait to look, from the hour the attempt began, like one set with another clock.
        access.Clock.Advance(TimeSpan.FromMinutes(5));
        await using (var set = new Npgsql.NpgsqlCommand("UPDATE core.user_account SET locked_until = $2 WHERE id = $1", connection, transaction))
        {
            set.Parameters.AddWithValue(account);
            set.Parameters.AddWithValue(access.Clock.Now + Osme.Core.Access.SignIn.LockTime);
            await set.ExecuteNonQueryAsync();
        }
        await transaction.CommitAsync();

        Assert.False(await attempt.WaitAsync(TimeSpan.FromSeconds(30)));
    }

    [Fact]
    public async Task A_sign_in_opens_its_session_in_the_same_step_that_checks_the_password()
    {
        await using var access = await AccessDatabase.CreateAsync();
        var account = await access.AddAccountAsync("mlopez");

        // While the row of the account is held, a sign-in can neither check the password nor leave a session behind.
        await using var connection = await access.Database.DataSource.OpenConnectionAsync();
        await using var transaction = await connection.BeginTransactionAsync();
        await using (var hold = new Npgsql.NpgsqlCommand(
            "UPDATE core.user_account SET is_active = false WHERE id = $1", connection, transaction))
        {
            hold.Parameters.AddWithValue(account);
            await hold.ExecuteNonQueryAsync();
        }
        await access.Sessions.CloseAllAsync(connection, transaction, account);

        var attempt = access.SignIn.SignInAsync("mlopez", Right);
        await Task.Delay(TimeSpan.FromSeconds(1));
        Assert.False(attempt.IsCompleted);

        await transaction.CommitAsync();
        Assert.Null(await attempt.WaitAsync(TimeSpan.FromSeconds(30)));
        Assert.Equal(0L, await access.SessionCountAsync());
    }
}

/// <summary>The limits on signing in that do not depend on the account (change 0-2-1, decision 29).</summary>
public class SignInLimitsTests
{
    private const string Address = "192.168.1.50";
    // Never touches the database: counting attempts needs only the clock.
    private static (Osme.Core.Access.SignIn SignIn, TestClock Clock) Counter()
    {
        var clock = new TestClock();
        return (new Osme.Core.Access.SignIn(null!, null!, clock), clock);
    }

    [Fact]
    public void Ten_attempts_from_an_address_go_on_and_the_eleventh_does_not()
    {
        var (signIn, _) = Counter();

        for (var i = 0; i < 10; i++) Assert.True(signIn.TryCountAttempt(Address));

        Assert.False(signIn.TryCountAttempt(Address));
        Assert.False(signIn.TryCountAttempt(Address));
    }

    [Fact]
    public void Each_address_has_its_own_count_and_the_unknown_one_too()
    {
        var (signIn, _) = Counter();
        for (var i = 0; i < 10; i++) signIn.TryCountAttempt(Address);

        Assert.True(signIn.TryCountAttempt("192.168.1.51"));
        for (var i = 0; i < 10; i++) Assert.True(signIn.TryCountAttempt(null));
        Assert.False(signIn.TryCountAttempt(null));
    }

    [Fact]
    public void An_attempt_stops_counting_a_minute_after_it_was_made_and_the_refused_ones_never_counted()
    {
        var (signIn, clock) = Counter();
        signIn.TryCountAttempt(Address);
        clock.Advance(TimeSpan.FromSeconds(30));
        for (var i = 0; i < 9; i++) signIn.TryCountAttempt(Address);
        for (var i = 0; i < 50; i++) Assert.False(signIn.TryCountAttempt(Address));

        clock.Advance(TimeSpan.FromSeconds(29));
        Assert.False(signIn.TryCountAttempt(Address));
        clock.Advance(TimeSpan.FromSeconds(1));

        // Only the first one is a minute old: there is room for one, not for ten.
        Assert.True(signIn.TryCountAttempt(Address));
        Assert.False(signIn.TryCountAttempt(Address));
    }

    [Theory]
    [InlineData(-6)]
    [InlineData(6)]
    public void Setting_the_clock_of_the_machine_neither_keeps_an_address_out_nor_lets_it_in(int hours)
    {
        var (signIn, clock) = Counter();
        for (var i = 0; i < 10; i++) signIn.TryCountAttempt(Address);

        clock.Now += TimeSpan.FromHours(hours);
        Assert.False(signIn.HasAttemptsLeft(Address));
        Assert.False(signIn.TryCountAttempt(Address));

        clock.Advance(TimeSpan.FromMinutes(1));
        Assert.True(signIn.HasAttemptsLeft(Address));
        Assert.True(signIn.TryCountAttempt(Address));
    }
}

/// <summary>
/// The turns of the password hasher are one set for the whole process, so the tests that take
/// them all run alone: with the line full, a sign-in of any other test would be turned away.
/// </summary>
[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class PasswordTurns
{
    public const string Name = "Password hasher turns";
}

[Collection(PasswordTurns.Name)]
public class PasswordTurnsTests
{
    private static readonly string TooLong = AccessDatabase.Password + new string('x', 121); // 129 characters

    private static async Task TakeAsync(int turns)
    {
        for (var i = 0; i < turns; i++) await PasswordHasher.Turns.WaitAsync();
    }

    [Fact]
    public async Task Four_hashes_run_at_once_and_the_fifth_waits_its_turn()
    {
        Assert.Equal(4, PasswordHasher.MaxAtOnce);
        var hash = PasswordHasher.Hash(AccessDatabase.Password);

        // Three hashes are being computed: there is one turn left, and it is enough.
        await TakeAsync(3);
        var taken = 3;
        Task<bool> fifth;
        Task<string> hashing;
        try
        {
            Assert.True(await PasswordHasher.VerifyAsync(AccessDatabase.Password, hash).WaitAsync(TimeSpan.FromSeconds(30)));

            // With four, a check and a new hash both wait.
            await TakeAsync(1);
            taken = 4;
            fifth = PasswordHasher.VerifyAsync(AccessDatabase.Password, hash);
            hashing = PasswordHasher.HashAsync(AccessDatabase.Password);
            await Task.Delay(TimeSpan.FromMilliseconds(500));
            Assert.False(fifth.IsCompleted);
            Assert.False(hashing.IsCompleted);
        }
        finally
        {
            PasswordHasher.Turns.Release(taken);
        }

        Assert.True(await fifth.WaitAsync(TimeSpan.FromSeconds(30)));
        Assert.StartsWith("$argon2id$", await hashing.WaitAsync(TimeSpan.FromSeconds(30)));
    }

    [Fact]
    public async Task A_password_over_128_characters_is_refused_without_computing_a_hash_and_counts_as_a_failure()
    {
        await using var access = await AccessDatabase.CreateAsync();
        await access.AddAccountAsync("mlopez");

        // No turn is free: whatever answers now did not compute a hash.
        await TakeAsync(4);
        try
        {
            for (var i = 0; i < 5; i++)
                Assert.Null(await access.SignIn.SignInAsync("mlopez", TooLong).WaitAsync(TimeSpan.FromSeconds(30)));
            Assert.Null(await access.SignIn.SignInAsync("nobody", TooLong).WaitAsync(TimeSpan.FromSeconds(30)));
            Assert.False(await PasswordHasher.VerifyAgainstNothingAsync(TooLong).WaitAsync(TimeSpan.FromSeconds(30)));
        }
        finally
        {
            PasswordHasher.Turns.Release(4);
        }

        // Five failures: the account waits, and the right password is refused.
        Assert.NotNull(await access.Database.ScalarAsync<object>("SELECT locked_until FROM core.user_account"));
        Assert.Null(await access.SignIn.SignInAsync("mlopez", AccessDatabase.Password));
    }

    // Alone on the server (this collection runs by itself): whatever is left to reach the disk is of this attempt.
    [Theory]
    [InlineData("nobody", AccessDatabase.Password)]
    [InlineData("nobody", "long")]
    [InlineData(OsmeApp.AdministratorUsername, "wrong")]
    [InlineData(OsmeApp.AdministratorUsername, "long")]
    [InlineData("gone", "long")]    // deactivated
    [InlineData("waiting", "long")] // locked after five failures
    public async Task A_refused_sign_in_ends_having_waited_for_the_disk_whether_the_account_exists_or_not(string username, string password)
    {
        // It looks at the whole database server, so anything else writing to it in that
        // millisecond (the development server, another run of the tests) makes it fail.
        await using var database = await TestDatabase.CreateAsync();
        await using var app = new OsmeApp(database.ConnectionString, Repo.Packages);
        await app.AdministratorAsync();
        await database.AddAccountAsync("gone", isActive: false);
        await database.AddAccountAsync("waiting");
        await using (var locking = database.DataSource.CreateCommand(
            "UPDATE core.user_account SET locked_until = now() + interval '10 minutes' WHERE username = 'waiting'"))
            await locking.ExecuteNonQueryAsync();
        if (password == "long") password = TooLong;

        // Asked over a connection opened beforehand: opening one tidies the catalog, and that is written too.
        await using var probe = await database.DataSource.OpenConnectionAsync();
        await using var measure = new Npgsql.NpgsqlCommand("SELECT pg_current_wal_insert_lsn() - pg_current_wal_flush_lsn()", probe);
        await measure.ExecuteScalarAsync();

        var refused = await OsmeApp.SignInAsync(app.Browser(from: OsmeApp.OtherMachine), username, password);
        var unwritten = (decimal)(await measure.ExecuteScalarAsync())!;

        Assert.Equal(System.Net.HttpStatusCode.Unauthorized, refused.Status);
        Assert.Equal(0m, unwritten);
    }

    [Fact]
    public async Task Whoever_stops_waiting_for_a_turn_neither_takes_one_nor_stays_in_the_line()
    {
        await TakeAsync(4);
        try
        {
            using var gone = new CancellationTokenSource();
            var waiting = PasswordHasher.HashAsync(AccessDatabase.Password, gone.Token);
            Assert.False(waiting.IsCompleted);

            gone.Cancel();

            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => waiting);
        }
        finally
        {
            PasswordHasher.Turns.Release(4);
        }

        Assert.Equal(PasswordHasher.MaxAtOnce, PasswordHasher.Turns.CurrentCount);
        // And the turn it did not take is there for the next one.
        Assert.StartsWith("$argon2id$", await PasswordHasher.HashAsync(AccessDatabase.Password).WaitAsync(TimeSpan.FromSeconds(30)));
    }

    [Fact]
    public async Task With_four_computing_and_twenty_waiting_the_next_to_check_a_password_is_turned_away_and_spends_no_attempt()
    {
        Assert.Equal((20, 24), (PasswordHasher.MaxWaiting, Osme.Host.AccessApi.MaxCheckingPasswords));
        await using var database = await TestDatabase.CreateAsync();
        await using var app = new OsmeApp(database.ConnectionString, Repo.Packages);
        var administrator = await app.AdministratorAsync();
        const string refusal = """{"ok":false,"data":null,"error":{"code":"too_many_attempts","fields":null}}""";
        static string Address(int i) => $"10.9.0.{i + 1}";

        // No turn is free: every sign-in that gets in stays under way, wherever it waits.
        await TakeAsync(4);
        var entering = Enumerable.Range(0, 30)
            .Select(i => OsmeApp.SignInAsync(app.Browser(from: Address(i)), $"nobody{i}")).ToList();
        var away = new List<int>();
        try
        {
            // Thirty ask and twenty-four fit: six are answered at once, the rest wait.
            for (var answered = 0; answered < 6; answered++)
            {
                var done = await Task.WhenAny(entering.Where(t => !away.Contains(entering.IndexOf(t)))).WaitAsync(TimeSpan.FromSeconds(30));
                away.Add(entering.IndexOf(done));
                Assert.Equal((System.Net.HttpStatusCode.TooManyRequests, refusal), ((await done).Status, (await done).Body.GetRawText()));
            }
            await Task.Delay(TimeSpan.FromMilliseconds(200));
            Assert.Equal(24, entering.Count(t => !t.IsCompleted));

            var changing = await ApiTests.Send(administrator, HttpMethod.Post, "/api/session/password",
                new { current_password = OsmeApp.Password, password = "Qwerty2#" }).WaitAsync(TimeSpan.FromSeconds(30));
            Assert.Equal((System.Net.HttpStatusCode.TooManyRequests, refusal), (changing.Status, changing.Body.GetRawText()));
            // What checks no password goes on.
            Assert.Equal(System.Net.HttpStatusCode.OK, (await ApiTests.Send(administrator, HttpMethod.Get, "/api/session")).Status);
        }
        finally
        {
            PasswordHasher.Turns.Release(4);
        }

        foreach (var waited in await Task.WhenAll(entering.Where((_, i) => !away.Contains(i))).WaitAsync(TimeSpan.FromSeconds(60)))
            Assert.Equal(System.Net.HttpStatusCode.Unauthorized, waited.Status);

        // Turned away because of the others, an address still has its ten attempts of the minute.
        var spared = app.Browser(from: Address(away[0]));
        for (var i = 0; i < 10; i++)
            Assert.Equal(System.Net.HttpStatusCode.Unauthorized, (await OsmeApp.SignInAsync(spared, "nobody")).Status);
        Assert.Equal(System.Net.HttpStatusCode.TooManyRequests, (await OsmeApp.SignInAsync(spared, "nobody")).Status);
    }

    [Fact]
    public async Task A_password_of_exactly_128_characters_is_checked_like_any_other()
    {
        var exact = AccessDatabase.Password + new string('x', 120);
        var hash = PasswordHasher.Hash(exact);

        Assert.True(await PasswordHasher.VerifyAsync(exact, hash));
        Assert.False(await PasswordHasher.VerifyAsync(exact + "x", hash));
    }
}

/// <summary>The count of sign-in attempts by address, and how it forgets (change 0-2-1, decisions 29 to 31).</summary>
public class AttemptCountTests
{
    private static string Address(int i) => $"10.{1 + i / 62_500}.{i / 250 % 250}.{i % 250}";

    [Fact]
    public async Task Addresses_that_stopped_trying_are_forgotten_at_most_once_a_minute_and_the_rest_keep_their_count()
    {
        await using var access = await AccessDatabase.CreateAsync();
        var signIn = access.SignIn;
        for (var i = 0; i < 10; i++) Assert.True(signIn.TryCountAttempt("192.168.1.50"));

        // Ten thousand more, all within the minute: nothing to forget yet.
        for (var i = 0; i < 10_000; i++) Assert.True(signIn.TryCountAttempt(Address(i)));
        Assert.Equal(10_001, signIn.CountedAddresses);
        Assert.False(signIn.TryCountAttempt("192.168.1.50"));

        // Half a minute later the first ones are still within their minute, and it has not been
        // a minute since the list was last gone through: it only grows.
        access.Clock.Advance(TimeSpan.FromSeconds(30));
        for (var i = 10_000; i < 10_100; i++) Assert.True(signIn.TryCountAttempt(Address(i)));
        Assert.Equal(10_101, signIn.CountedAddresses);

        // At the minute, whoever stopped trying is forgotten; the hundred of half a minute ago are not.
        access.Clock.Advance(TimeSpan.FromSeconds(30));
        Assert.True(signIn.TryCountAttempt("192.168.1.50"));
        Assert.Equal(101, signIn.CountedAddresses);
        for (var i = 0; i < 9; i++) Assert.True(signIn.TryCountAttempt(Address(10_000)));
        Assert.False(signIn.TryCountAttempt(Address(10_000)));
    }
}
