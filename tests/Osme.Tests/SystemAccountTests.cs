// SPDX-License-Identifier: LGPL-3.0-or-later
using Microsoft.Extensions.Logging;
using Osme.Core.Access;

namespace Osme.Tests;

/// <summary>
/// The system account as the start of the server leaves it, against a real database
/// (specs/sesion-y-cuentas, change 0-2-2).
/// </summary>
public class SystemAccountTests
{
    private const string Shape = "^[A-HJ-NP-Za-km-z2-9]{5}(-[A-HJ-NP-Za-km-z2-9]{5}){3}$";

    // core.user_account as the change 0-2-1 created it: no mark, and both names mandatory.
    private const string StructureOfTheFirstVersion = """
        CREATE SCHEMA core;
        CREATE TABLE core.user_account (
            id                   uuid        NOT NULL,
            username             text        NOT NULL,
            given_name           text        NOT NULL,
            first_surname        text        NOT NULL,
            second_surname       text,
            password_hash        text        NOT NULL,
            is_active            boolean     NOT NULL DEFAULT true,
            must_change_password boolean     NOT NULL DEFAULT false,
            failed_attempts      integer     NOT NULL DEFAULT 0,
            locked_until         timestamptz,
            created_at           timestamptz NOT NULL,
            created_by           uuid,
            updated_at           timestamptz NOT NULL,
            updated_by           uuid,
            version              integer     NOT NULL DEFAULT 1,
            custom               jsonb       NOT NULL DEFAULT '{}',
            CONSTRAINT pk_user_account PRIMARY KEY (id),
            CONSTRAINT uq_user_account__username UNIQUE (username),
            CONSTRAINT ck_user_account__username_lowercase CHECK (username = lower(username)),
            CONSTRAINT fk_user_account__created_by FOREIGN KEY (created_by) REFERENCES core.user_account (id),
            CONSTRAINT fk_user_account__updated_by FOREIGN KEY (updated_by) REFERENCES core.user_account (id)
        );
        INSERT INTO core.user_account (id, username, given_name, first_surname, password_hash, created_at, updated_at)
        VALUES (gen_random_uuid(), 'mlopez', 'María', 'López', 'x', now(), now());
        """;

    private const string PersonWithoutSurname = """
        INSERT INTO core.user_account (id, username, given_name, password_hash, created_at, updated_at)
        VALUES (gen_random_uuid(), 'nosurname', 'Someone', 'x', now(), now())
        """;

    private static Task<string?> SystemRowAsync(TestDatabase database) => database.ScalarAsync<string>("""
        SELECT concat_ws('|', u.username, u.is_system::text, u.is_active::text, u.must_change_password::text,
            coalesce(u.given_name, '-'), coalesce(u.first_surname, '-'), coalesce(u.created_by::text, '-'), coalesce(u.updated_by::text, '-'),
            (SELECT string_agg(r.origin, ',') FROM core.role_user_account ru JOIN core.role r ON r.id = ru.role_id WHERE ru.user_account_id = u.id))
        FROM core.user_account u WHERE u.is_system
        """);

    private static IEnumerable<string> Lines(CapturingLogger log) => log.Entries.Select(e => $"{e.Level}: {e.Message}");

    // --- 2.1 structure ---

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task The_structure_gains_the_mark_keeps_the_accounts_and_still_asks_a_person_for_their_surname(bool fromTheFirstVersion)
    {
        await using var database = await TestDatabase.CreateAsync();
        if (fromTheFirstVersion) await database.ScalarAsync<object>(StructureOfTheFirstVersion);

        await CoreSchema.EnsureAsync(database.DataSource);
        await CoreSchema.EnsureAsync(database.DataSource);

        Assert.Equal("boolean|NO|false", await database.ScalarAsync<string>("""
            SELECT data_type || '|' || is_nullable || '|' || column_default FROM information_schema.columns
            WHERE table_schema = 'core' AND table_name = 'user_account' AND column_name = 'is_system'
            """));
        Assert.Equal(fromTheFirstVersion ? "mlopez|María|López|false" : null, await database.ScalarAsync<string>(
            "SELECT concat_ws('|', username, given_name, first_surname, is_system::text) FROM core.user_account"));
        var refused = await Assert.ThrowsAsync<Npgsql.PostgresException>(() => database.ScalarAsync<object>(PersonWithoutSurname));
        Assert.Equal("ck_user_account__person_name", refused.ConstraintName);
    }

    [Fact]
    public async Task The_database_keeps_a_second_system_account_out()
    {
        await using var access = await AccessDatabase.CreateAsync();
        await access.SystemAsync();

        var refused = await Assert.ThrowsAsync<Npgsql.PostgresException>(() => access.Database.ScalarAsync<object>("""
            INSERT INTO core.user_account (id, username, is_system, password_hash, created_at, updated_at)
            VALUES (gen_random_uuid(), 'other', true, 'x', now(), now())
            """));

        Assert.Equal("uq_user_account__is_system", refused.ConstraintName);
    }

    // --- 2.2 the generated password ---

    [Fact]
    public void The_generated_password_is_four_groups_of_five_without_the_characters_that_look_alike()
    {
        for (var i = 0; i < 200; i++)
        {
            var password = SystemAccount.GeneratePassword();

            Assert.Matches(Shape, password);
            Assert.Equal(20, password.Count(c => c != '-'));
            Assert.DoesNotContain(password, c => "0O1Il".Contains(c));
            Assert.Empty(PasswordRules.Check(password));
        }
    }

    [Fact]
    public void Two_generated_passwords_differ()
    {
        Assert.Equal(50, Enumerable.Range(0, 50).Select(_ => SystemAccount.GeneratePassword()).Distinct().Count());
    }

    // --- 2.3 creation at the start ---

    [Fact]
    public async Task On_a_new_installation_the_start_creates_system_as_administrator_and_no_other_account()
    {
        await using var access = await AccessDatabase.CreateAsync();
        var log = new CapturingLogger();

        var password = await SystemAccount.EnsureAsync(access.Database.DataSource, access.Clock, new AccessLog(log));

        Assert.Matches(Shape, password!);
        Assert.Equal("system|true|true|true|-|-|-|-|core.administrator", await SystemRowAsync(access.Database));
        Assert.Equal(1L, await access.Database.ScalarAsync<long>("SELECT count(*) FROM core.user_account"));
        // The temporary password gets in, and is temporary.
        var entered = await access.SignIn.SignInAsync("system", password!);
        Assert.True(entered?.MustChangePassword);
    }

    [Fact]
    public async Task On_an_installation_that_already_had_a_company_the_start_adds_system_and_changes_nothing_else()
    {
        await using var access = await AccessDatabase.CreateAsync();
        var person = await access.AddAccountAsync("mlopez");
        await access.Database.ScalarAsync<object>(
            $"INSERT INTO core.company (id, name, created_at, updated_at, created_by) VALUES (gen_random_uuid(), 'Acme', now(), now(), '{person}')");
        const string others = "SELECT string_agg(concat_ws('|', username, version, updated_at), ',') FROM core.user_account WHERE NOT is_system";
        var before = await access.Database.ScalarAsync<string>(others);

        var password = await SystemAccount.EnsureAsync(access.Database.DataSource, access.Clock);

        Assert.NotNull(password);
        Assert.Equal("system|true|true|true|-|-|-|-|core.administrator", await SystemRowAsync(access.Database));
        Assert.Equal(before, await access.Database.ScalarAsync<string>(others));
        Assert.Equal("Acme", await access.Database.ScalarAsync<string>("SELECT string_agg(name, ',') FROM core.company"));
    }

    [Fact]
    public async Task A_second_start_leaves_one_system_account_with_the_same_password_and_writes_none()
    {
        await using var access = await AccessDatabase.CreateAsync();
        var first = await SystemAccount.EnsureAsync(access.Database.DataSource, access.Clock);
        var hash = await access.Database.ScalarAsync<string>("SELECT password_hash FROM core.user_account");
        var log = new CapturingLogger();

        var second = await SystemAccount.EnsureAsync(access.Database.DataSource, access.Clock, new AccessLog(log));

        Assert.Null(second);
        Assert.Equal(1L, await access.Database.ScalarAsync<long>("SELECT count(*) FROM core.user_account"));
        Assert.Equal(hash, await access.Database.ScalarAsync<string>("SELECT password_hash FROM core.user_account"));
        Assert.Empty(log.Entries);
        Assert.NotNull(await access.SignIn.SignInAsync("system", first!));
    }

    [Fact]
    public async Task The_password_is_written_once_in_a_single_line_and_the_events_carry_the_access_prefix()
    {
        await using var access = await AccessDatabase.CreateAsync();
        var log = new CapturingLogger();

        var password = await SystemAccount.EnsureAsync(access.Database.DataSource, access.Clock, new AccessLog(log));

        Assert.Equal(LogLevel.Critical, Assert.Single(log.Entries, e => e.Message.Contains(password!)).Level);
        Assert.All(log.Entries, e => Assert.StartsWith("Access: ", e.Message));
        Assert.Contains("Information: Access: system account system created with the administrator role", Lines(log));
    }

    // --- change 0-5-1: where a log is read by people who do not run the server ---

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Where_the_log_must_not_carry_it_the_password_stays_out_and_the_log_says_how_to_ask_for_one(bool reset)
    {
        await using var access = await AccessDatabase.CreateAsync();
        if (reset) await SystemAccount.EnsureAsync(access.Database.DataSource, access.Clock);
        var log = new CapturingLogger();

        var password = await SystemAccount.EnsureAsync(
            access.Database.DataSource, access.Clock, new AccessLog(log), resetPassword: reset, writesPassword: false);

        Assert.NotNull(await access.SignIn.SignInAsync("system", password!));
        Assert.DoesNotContain(log.Entries, e => e.Message.Contains(password!));
        Assert.Contains(log.Entries, e => e.Level == LogLevel.Critical && e.Message.Contains("--issue-system-password"));
    }

    // --- 2.4 the reserved username ---

    [Fact]
    public async Task With_a_person_called_system_the_start_stops_says_so_and_touches_nothing()
    {
        await using var access = await AccessDatabase.CreateAsync();
        await access.AddAccountAsync("system");
        const string row = "SELECT concat_ws('|', username, is_system::text, given_name, version, password_hash) FROM core.user_account";
        var before = await access.Database.ScalarAsync<string>(row);
        var log = new CapturingLogger();

        var stopped = await Assert.ThrowsAsync<InvalidOperationException>(
            () => SystemAccount.EnsureAsync(access.Database.DataSource, access.Clock, new AccessLog(log), resetPassword: true));

        Assert.Contains("system", stopped.Message);
        var entry = Assert.Single(log.Entries);
        Assert.Equal(LogLevel.Critical, entry.Level);
        Assert.StartsWith("Access: start stopped: the username system is reserved", entry.Message);
        Assert.Equal(1L, await access.Database.ScalarAsync<long>("SELECT count(*) FROM core.user_account"));
        Assert.Equal(before, await access.Database.ScalarAsync<string>(row));
    }

    // --- 4.3 the brake on failures ---

    [Fact]
    public async Task Five_failures_lock_system_for_fifteen_minutes_like_any_other_account()
    {
        await using var access = await AccessDatabase.CreateAsync();
        var password = await SystemAccount.EnsureAsync(access.Database.DataSource, access.Clock);

        for (var i = 0; i < SignIn.MaxFailedAttempts; i++) Assert.Null(await access.SignIn.SignInAsync("system", "Wrong000!"));

        Assert.Null(await access.SignIn.SignInAsync("system", password!));
        access.Clock.Advance(SignIn.LockTime + TimeSpan.FromSeconds(1));
        Assert.NotNull(await access.SignIn.SignInAsync("system", password!));
    }

    // --- 5.1 reset from the server ---

    [Fact]
    public async Task A_reset_gives_a_new_temporary_password_ends_the_sessions_and_lifts_the_lock()
    {
        await using var access = await AccessDatabase.CreateAsync();
        var old = await SystemAccount.EnsureAsync(access.Database.DataSource, access.Clock);
        var open = (await access.SignIn.SignInAsync("system", old!))!;
        for (var i = 0; i < SignIn.MaxFailedAttempts; i++) await access.SignIn.SignInAsync("system", "Wrong000!");
        Assert.Null(await access.SignIn.SignInAsync("system", old!));
        await access.Database.ScalarAsync<object>("UPDATE core.user_account SET must_change_password = false");
        var log = new CapturingLogger();

        var current = await SystemAccount.EnsureAsync(access.Database.DataSource, access.Clock, new AccessLog(log), resetPassword: true);

        Assert.Matches(Shape, current!);
        Assert.NotEqual(old, current);
        Assert.Null(await access.Sessions.ResolveAsync(open.Token));
        Assert.Null(await access.SignIn.SignInAsync("system", old!));
        // In at once, although it was locked; and only to change the password.
        Assert.True((await access.SignIn.SignInAsync("system", current!))?.MustChangePassword);
        Assert.Equal(1L, await access.Database.ScalarAsync<long>("SELECT count(*) FROM core.user_account"));
        Assert.Single(log.Entries, e => e.Message.Contains(current!));
        Assert.Contains("Warning: Access: password of the system account system reset from the server; its sessions were closed", Lines(log));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(false, "--Osme:Port=6000")]
    [InlineData(true, "--reset-system-password")]
    [InlineData(true, "--reset-system-password", "--Osme:Port=6000")]
    [InlineData(true, "--Osme:Port", "6000", "--reset-system-password")]
    public void The_reset_is_asked_by_its_argument_exactly_wherever_it_goes(bool asked, params string[] arguments)
    {
        Assert.Equal(asked, SystemAccount.IsResetAsked(arguments));
    }

    [Theory]
    [InlineData("--reset-system-password=true")]
    [InlineData("--Reset-System-Password")]
    [InlineData("--reset-system-passwords")]
    public void An_argument_that_only_looks_like_the_reset_stops_the_start_saying_how_it_is_written(string almost)
    {
        var stopped = Assert.Throws<ArgumentException>(() => SystemAccount.IsResetAsked(["--Osme:Port=6000", almost]));

        Assert.Contains(almost, stopped.Message);
        Assert.Contains("exactly '--reset-system-password'", stopped.Message);
    }

    [Fact]
    public async Task A_reset_on_the_first_start_writes_one_password_only()
    {
        await using var access = await AccessDatabase.CreateAsync();
        var log = new CapturingLogger();

        var password = await SystemAccount.EnsureAsync(access.Database.DataSource, access.Clock, new AccessLog(log), resetPassword: true);

        Assert.Single(log.Entries, e => e.Message.Contains(password!));
        Assert.NotNull(await access.SignIn.SignInAsync("system", password!));
    }

    [Fact]
    public async Task A_reset_leaves_the_company_the_other_accounts_and_the_roles_as_they_were()
    {
        await using var access = await AccessDatabase.CreateAsync();
        await SystemAccount.EnsureAsync(access.Database.DataSource, access.Clock);
        var person = await access.AddAccountAsync("mlopez");
        await access.Sessions.CreateAsync(person);
        const string rest = """
            SELECT (SELECT string_agg(concat_ws('|', username, version, password_hash), ',') FROM core.user_account WHERE NOT is_system)
                || ' ' || (SELECT count(*) FROM core.session) || ' ' || (SELECT count(*) FROM core.role_user_account)
            """;
        var before = await access.Database.ScalarAsync<string>(rest);

        await SystemAccount.EnsureAsync(access.Database.DataSource, access.Clock, resetPassword: true);

        Assert.Equal(before, await access.Database.ScalarAsync<string>(rest));
    }
}
