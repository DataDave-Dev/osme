// SPDX-License-Identifier: LGPL-3.0-or-later
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Logging;

namespace Osme.Tests;

/// <summary>
/// Accounts, the installation setting of sessions and the access events in the log, through the
/// real server (specs/sesion-y-cuentas; change 0-2-1, decisions 10, 11 and 15).
/// </summary>
public class UsersApiTests
{
    private const string Users = "/api/users";
    private const string Roles = "/api/roles";
    private const string Session = "/api/session";
    private const string Settings = "/api/settings/access";
    private const string Tickets = "/api/docs/itdesk.ticket";
    private const string Temporary = "Tempor4l!";
    private const string Fresh = "Qwerty2#";
    private static readonly HttpMethod Patch = HttpMethod.Patch;

    private sealed record Server(TestDatabase Database, OsmeApp App, HttpClient Administrator) : IAsyncDisposable
    {
        public async ValueTask DisposeAsync()
        {
            await App.DisposeAsync();
            await Database.DisposeAsync();
        }

        public async Task<string> RoleIdAsync(string name) =>
            (await ApiTests.Send(Administrator, HttpMethod.Get, Roles)).Body.GetProperty("data").EnumerateArray()
                .Single(r => r.GetProperty("name").GetString() == (name == "core.administrator" ? "Administrador" : name)).GetProperty("id").GetString()!;

        /// <summary>Creates an account through the API, as the administrator, and returns it.</summary>
        public async Task<JsonElement> CreateAsync(string username, params string[] roleNames)
        {
            var roles = new List<string>();
            foreach (var name in roleNames) roles.Add(await RoleIdAsync(name));
            var created = await ApiTests.Send(Administrator, HttpMethod.Post, Users,
                new { username, given_name = " Name ", first_surname = $"Of {username}", second_surname = " ", password = Temporary, roles });
            Assert.Equal(HttpStatusCode.Created, created.Status);
            return created.Body.GetProperty("data");
        }

        /// <summary>An account created through the API that already replaced its temporary password by <see cref="Fresh"/>.</summary>
        public async Task<(string Id, HttpClient Browser)> ReadyAsync(string username, params string[] roleNames)
        {
            var id = (await CreateAsync(username, roleNames)).GetProperty("id").GetString()!;
            var browser = App.Browser();
            await OsmeApp.SignInAsync(browser, username, Temporary);
            var changed = await ApiTests.Send(browser, HttpMethod.Post, "/api/session/password",
                new { current_password = Temporary, password = Fresh });
            Assert.Equal(HttpStatusCode.OK, changed.Status);
            return (id, browser);
        }

        public async Task<JsonElement> UserAsync(string username) =>
            (await ApiTests.Send(Administrator, HttpMethod.Get, Users)).Body.GetProperty("data").EnumerateArray()
                .Single(u => u.GetProperty("username").GetString() == username);

        /// <summary>A role that grants the Users view and nothing else, for acting without being administrator.</summary>
        public async Task<(string Id, HttpClient Browser)> UserKeeperAsync(string username = "keeper")
        {
            await ApiTests.Send(Administrator, HttpMethod.Post, Roles,
                new { name = "User keeper", permissions = new[] { new { key = "core.users", scope = "all" } } });
            return await ReadyAsync(username, "User keeper");
        }
    }

    private static async Task<Server> StartAsync()
    {
        var database = await TestDatabase.CreateAsync();
        var app = new OsmeApp(database.ConnectionString, Repo.Packages);
        return new Server(database, app, await app.AdministratorAsync());
    }

    private static string? CodeOf((HttpStatusCode Status, JsonElement Body) response) =>
        response.Body.GetProperty("error").GetProperty("code").GetString();

    private static IEnumerable<(string?, string?)> FieldsOf((HttpStatusCode Status, JsonElement Body) response) =>
        response.Body.GetProperty("error").GetProperty("fields").EnumerateArray()
            .Select(e => (e.GetProperty("field").GetString(), e.GetProperty("code").GetString()));

    private static string[] RolesOf(JsonElement account) =>
        [.. account.GetProperty("roles").EnumerateArray().Select(r => r.GetProperty("name").GetString()!).Order(StringComparer.Ordinal)];

    private static async Task<string?> StateAsync(HttpClient browser) =>
        (await ApiTests.Send(browser, HttpMethod.Get, Session)).Body.GetProperty("data").GetProperty("state").GetString();

    // ---- 6.1 Creating accounts and giving them roles ----

    [Fact]
    public async Task An_account_is_created_with_its_roles_shows_up_in_the_list_and_gets_in_with_the_temporary_password()
    {
        await using var server = await StartAsync();

        var created = await server.CreateAsync(" MLopez ", "Técnico de sistemas");

        Assert.Equal(("mlopez", "Name Of  MLopez", true, true, false), (
            created.GetProperty("username").GetString(), created.GetProperty("name").GetString(),
            created.GetProperty("isActive").GetBoolean(), created.GetProperty("mustChangePassword").GetBoolean(),
            created.GetProperty("isLocked").GetBoolean()));
        Assert.Equal(7, created.GetProperty("id").GetGuid().Version);
        Assert.Equal(["Técnico de sistemas"], RolesOf(created));
        Assert.Equal(created.GetRawText(), (await server.UserAsync("mlopez")).GetRawText());

        var entered = await OsmeApp.SignInAsync(server.App.Browser(), "mlopez", Temporary);
        Assert.Equal(HttpStatusCode.OK, entered.Status);
        Assert.True(entered.Body.GetProperty("data").GetProperty("account").GetProperty("mustChangePassword").GetBoolean());
    }

    [Fact]
    public async Task The_list_brings_every_account_and_nothing_of_any_password()
    {
        await using var server = await StartAsync();
        await server.CreateAsync("mlopez", "Solicitante");
        await server.CreateAsync("noroles");

        var list = await ApiTests.Send(server.Administrator, HttpMethod.Get, Users);

        Assert.Equal(["admin", "mlopez", "noroles", "system"], list.Body.GetProperty("data").EnumerateArray().Select(u => u.GetProperty("username").GetString()));
        Assert.Equal(
            ["id", "isActive", "isLocked", "isSystem", "mustChangePassword", "name", "roles", "username"],
            list.Body.GetProperty("data")[0].EnumerateObject().Select(p => p.Name).Order(StringComparer.Ordinal));
        var raw = list.Body.GetRawText();
        Assert.DoesNotContain(Temporary, raw);
        Assert.DoesNotContain(OsmeApp.Password, raw);
        Assert.DoesNotContain(OsmeApp.SystemPassword, raw);
        Assert.DoesNotContain(server.App.TemporaryPassword()!, raw);
        Assert.DoesNotContain("argon2", raw);
        Assert.DoesNotContain("hash", raw, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("password\"", raw.Replace("mustChangePassword\"", ""), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Creating_or_changing_an_account_answers_nothing_of_the_password()
    {
        await using var server = await StartAsync();

        var created = await ApiTests.Send(server.Administrator, HttpMethod.Post, Users,
            new { username = "mlopez", given_name = "María", first_surname = "López", password = Temporary, roles = Array.Empty<string>() });
        var changed = await ApiTests.Send(server.Administrator, Patch, $"{Users}/{created.Body.GetProperty("data").GetProperty("id").GetString()}",
            new { password = Fresh });

        Assert.DoesNotContain(Temporary, created.Body.GetRawText());
        Assert.DoesNotContain(Fresh, changed.Body.GetRawText());
        Assert.DoesNotContain("argon2", created.Body.GetRawText() + changed.Body.GetRawText());
    }

    [Fact]
    public async Task The_name_is_stored_in_its_parts_and_shown_whole_with_or_without_a_second_surname()
    {
        await using var server = await StartAsync();

        var two = await ApiTests.Send(server.Administrator, HttpMethod.Post, Users, new
        {
            username = "rsoto", given_name = " Rosa ", first_surname = " Soto ", second_surname = " Díaz ", password = Temporary, roles = Array.Empty<string>(),
        });
        var one = await ApiTests.Send(server.Administrator, HttpMethod.Post, Users, new
        {
            username = "jsmith", given_name = "John", first_surname = "Smith", password = Temporary, roles = Array.Empty<string>(),
        });

        Assert.Equal("Rosa Soto Díaz", two.Body.GetProperty("data").GetProperty("name").GetString());
        Assert.Equal("John Smith", one.Body.GetProperty("data").GetProperty("name").GetString());
        Assert.Equal("Rosa|Soto|Díaz", await server.Database.ScalarAsync<string>(
            "SELECT concat_ws('|', given_name, first_surname, second_surname) FROM core.user_account WHERE username = 'rsoto'"));
        Assert.True(await server.Database.ScalarAsync<bool>("SELECT second_surname IS NULL FROM core.user_account WHERE username = 'jsmith'"));
        var entered = await OsmeApp.SignInAsync(server.App.Browser(), "rsoto", Temporary);
        Assert.Equal("Rosa Soto Díaz", entered.Body.GetProperty("data").GetProperty("account").GetProperty("name").GetString());
    }

    [Theory]
    [InlineData("""{"username":"mlopez","given_name":7,"first_surname":"López","password":"x","roles":[]}""")]
    [InlineData("""{"username":"mlopez","given_name":"María","first_surname":"López","second_surname":7,"password":"x","roles":[]}""")]
    public async Task A_part_of_the_name_that_is_not_text_is_refused_as_a_malformed_request(string body)
    {
        await using var server = await StartAsync();

        using var response = await server.Administrator.PostAsync(Users, new StringContent(body, System.Text.Encoding.UTF8, "application/json"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(1L, await server.Database.ScalarAsync<long>("SELECT count(*) FROM core.user_account WHERE NOT is_system"));
    }

    public static TheoryData<string, string, string, string, string> Rejections() => new()
    {
        { "mlopez", "María| |", Temporary, "first_surname", "required" },
        { "mlopez", $"María|{new string('x', 101)}|", Temporary, "first_surname", "too_long" },
        { "mlopez", $"María|López|{new string('x', 101)}", Temporary, "second_surname", "too_long" },
        { "ADMIN", "María", Temporary, "username", "taken" },
        { " Admin ", "María", Temporary, "username", "taken" },
        { "ml", "María", Temporary, "username", "too_short" },
        { "m lopez", "María", Temporary, "username", "invalid_format" },
        { "maría", "María", Temporary, "username", "invalid_format" },
        { new string('a', 51), "María", Temporary, "username", "too_long" },
        { "mlopez", "  ", Temporary, "given_name", "required" },
        { "mlopez", new string('x', 101), Temporary, "given_name", "too_long" },
        { "mlopez", "María", "Abcdefg1", "password", "missing_symbol" },
        { "mlopez", "María", "", "password", "too_short" },
    };

    [Theory]
    [MemberData(nameof(Rejections))]
    public async Task What_breaks_the_rules_of_an_account_is_refused_naming_the_field_and_no_account_is_created(
        string username, string name, string password, string field, string code)
    {
        await using var server = await StartAsync();

        // A name alone is a given name with a valid first surname; "given|first|second" spells the three parts.
        var parts = name.Contains('|') ? name.Split('|') : [name, "López", ""];
        var refused = await ApiTests.Send(server.Administrator, HttpMethod.Post, Users, new
        {
            username, given_name = parts[0], first_surname = parts[1], second_surname = parts[2], password, roles = Array.Empty<string>(),
        });

        Assert.Equal(HttpStatusCode.UnprocessableEntity, refused.Status);
        Assert.Equal("validation", CodeOf(refused));
        Assert.Contains((field, code), FieldsOf(refused));
        Assert.All(FieldsOf(refused), e => Assert.Equal(field, e.Item1));
        Assert.Equal(1L, await server.Database.ScalarAsync<long>("SELECT count(*) FROM core.user_account WHERE NOT is_system"));
    }

    [Fact]
    public async Task Only_active_roles_that_exist_can_be_assigned()
    {
        await using var server = await StartAsync();
        var requester = await server.RoleIdAsync("Solicitante");
        var technician = await server.RoleIdAsync("Técnico de sistemas");
        await ApiTests.Send(server.Administrator, Patch, $"{Roles}/{technician}", new { is_active = false });
        const string ghost = "019a0000-0000-7000-8000-000000000000";

        var refused = await ApiTests.Send(server.Administrator, HttpMethod.Post, Users,
            new { username = "mlopez", given_name = "María", first_surname = "López", password = Temporary, roles = new[] { requester, technician, ghost, "not-an-id" } });

        Assert.Equal(HttpStatusCode.UnprocessableEntity, refused.Status);
        var error = Assert.Single(refused.Body.GetProperty("error").GetProperty("fields").EnumerateArray());
        Assert.Equal(("roles", "unknown_role"), (error.GetProperty("field").GetString(), error.GetProperty("code").GetString()));
        Assert.Equal([technician, ghost, "not-an-id"], error.GetProperty("values").EnumerateArray().Select(v => v.GetString()));
        Assert.Equal(1L, await server.Database.ScalarAsync<long>("SELECT count(*) FROM core.user_account WHERE NOT is_system"));
    }

    [Fact]
    public async Task Changing_the_roles_of_an_account_holds_from_its_next_request()
    {
        await using var server = await StartAsync();
        var (id, browser) = await server.ReadyAsync("mlopez", "Técnico de sistemas");
        Assert.Equal(HttpStatusCode.OK, (await ApiTests.Send(browser, HttpMethod.Get, Tickets)).Status);

        var changed = await ApiTests.Send(server.Administrator, Patch, $"{Users}/{id}", new { roles = Array.Empty<string>() });

        Assert.Equal(HttpStatusCode.OK, changed.Status);
        Assert.Empty(RolesOf(changed.Body.GetProperty("data")));
        Assert.Equal(HttpStatusCode.NotFound, (await ApiTests.Send(browser, HttpMethod.Get, Tickets)).Status);

        // The administrator role can be given and taken like any other.
        var promoted = await ApiTests.Send(server.Administrator, Patch, $"{Users}/{id}",
            new { roles = new[] { await server.RoleIdAsync("core.administrator"), await server.RoleIdAsync("Solicitante") } });
        Assert.Equal(["Administrador", "Solicitante"], RolesOf(promoted.Body.GetProperty("data")));
        Assert.Equal(HttpStatusCode.OK, (await ApiTests.Send(browser, HttpMethod.Get, Users)).Status);
    }

    [Fact]
    public async Task What_a_change_does_not_mention_stays_as_it_was()
    {
        await using var server = await StartAsync();
        var (id, browser) = await server.ReadyAsync("mlopez", "Solicitante");

        var changed = await ApiTests.Send(server.Administrator, Patch, $"{Users}/{id}", new { unlock = true });

        var account = changed.Body.GetProperty("data");
        Assert.Equal((true, false), (account.GetProperty("isActive").GetBoolean(), account.GetProperty("mustChangePassword").GetBoolean()));
        Assert.Equal(["Solicitante"], RolesOf(account));
        Assert.Equal("signed_in", await StateAsync(browser));
    }

    [Fact]
    public async Task The_assignment_of_a_deactivated_role_is_not_shown_and_survives_a_change_of_roles()
    {
        await using var server = await StartAsync();
        var (id, _) = await server.ReadyAsync("mlopez", "Solicitante", "Técnico de sistemas");
        var technician = await server.RoleIdAsync("Técnico de sistemas");
        await ApiTests.Send(server.Administrator, Patch, $"{Roles}/{technician}", new { is_active = false });
        Assert.Equal(["Solicitante"], RolesOf(await server.UserAsync("mlopez")));

        await ApiTests.Send(server.Administrator, Patch, $"{Users}/{id}", new { roles = Array.Empty<string>() });
        await ApiTests.Send(server.Administrator, Patch, $"{Roles}/{technician}", new { is_active = true });

        Assert.Equal(["Técnico de sistemas"], RolesOf(await server.UserAsync("mlopez")));
    }

    [Theory]
    [InlineData("GET", Users)]
    [InlineData("POST", Users)]
    [InlineData("PATCH", Users + "/{admin}")]
    public async Task Without_the_Users_view_nothing_of_accounts_answers_and_nothing_changes(string method, string url)
    {
        await using var server = await StartAsync();
        var (_, outsider) = await server.ReadyAsync("mlopez", "Técnico de sistemas");
        var admin = (await server.UserAsync("admin")).GetProperty("id").GetString()!;

        var refused = await ApiTests.Send(outsider, new HttpMethod(method), url.Replace("{admin}", admin), method == "GET" ? null : new
        {
            username = "intruder", given_name = "Intruder", first_surname = "Here", password = Temporary, roles = Array.Empty<string>(), is_active = false,
        });

        Assert.Equal(HttpStatusCode.Forbidden, refused.Status);
        Assert.Equal("""{"ok":false,"data":null,"error":{"code":"forbidden","fields":null}}""", refused.Body.GetRawText());
        Assert.Equal("admin|mlopez", await server.Database.ScalarAsync<string>(
            "SELECT string_agg(username, '|' ORDER BY username) FROM core.user_account WHERE is_active AND NOT is_system"));
    }

    [Theory]
    [InlineData("GET", Users)]
    [InlineData("POST", Users)]
    [InlineData("PATCH", Users + "/019a0000-0000-7000-8000-000000000000")]
    [InlineData("GET", Settings)]
    [InlineData("PATCH", Settings)]
    public async Task Without_a_session_nothing_of_accounts_nor_settings_answers(string method, string url)
    {
        await using var server = await StartAsync();

        var refused = await ApiTests.Send(server.App.Browser(), new HttpMethod(method), url, method == "GET" ? null : new { name = "x" });

        Assert.Equal((HttpStatusCode.Unauthorized, "unauthenticated"), (refused.Status, CodeOf(refused)));
        // The refusal and nothing else: no data comes back.
        Assert.Equal("""{"ok":false,"data":null,"error":{"code":"unauthenticated","fields":null}}""", refused.Body.GetRawText());
    }

    [Theory]
    [InlineData("019a0000-0000-7000-8000-000000000000")]
    [InlineData("not-an-id")]
    public async Task An_account_that_does_not_exist_is_not_found(string id)
    {
        await using var server = await StartAsync();

        var response = await ApiTests.Send(server.Administrator, Patch, $"{Users}/{id}", new { is_active = false });

        Assert.Equal((HttpStatusCode.NotFound, "not_found"), (response.Status, CodeOf(response)));
    }

    [Theory]
    [InlineData("""{"roles":"all"}""")]
    [InlineData("""{"roles":[7]}""")]
    [InlineData("""{"is_active":"no"}""")]
    [InlineData("""{"unlock":"yes"}""")]
    [InlineData("""{"password":7}""")]
    [InlineData("""[]""")]
    public async Task A_change_with_the_wrong_shape_is_an_invalid_body(string json)
    {
        await using var server = await StartAsync();
        var id = (await server.CreateAsync("mlopez")).GetProperty("id").GetString();

        using var response = await server.Administrator.PatchAsync(
            $"{Users}/{id}", new StringContent(json, System.Text.Encoding.UTF8, "application/json"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task The_users_screen_is_offered_the_active_roles_by_name_and_nothing_of_what_they_grant()
    {
        await using var server = await StartAsync();
        var (_, keeper) = await server.UserKeeperAsync();
        await ApiTests.Send(server.Administrator, Patch, $"{Roles}/{await server.RoleIdAsync("Solicitante")}", new { is_active = false });

        var offered = await ApiTests.Send(keeper, HttpMethod.Get, $"{Users}/roles");

        Assert.Equal(HttpStatusCode.OK, offered.Status);
        Assert.Equal(["Administrador", "Técnico de sistemas", "User keeper"],
            offered.Body.GetProperty("data").EnumerateArray().Select(r => r.GetProperty("name").GetString()));
        Assert.Equal(["id", "name"], offered.Body.GetProperty("data")[0].EnumerateObject().Select(p => p.Name));
        Assert.DoesNotContain("permission", offered.Body.GetRawText());
        // The Roles view is still closed to this account.
        Assert.Equal(HttpStatusCode.Forbidden, (await ApiTests.Send(keeper, HttpMethod.Get, Roles)).Status);
    }

    [Fact]
    public async Task Without_the_Users_view_the_roles_to_assign_are_not_offered()
    {
        await using var server = await StartAsync();
        var (_, outsider) = await server.ReadyAsync("mlopez", "Técnico de sistemas");

        var refused = await ApiTests.Send(outsider, HttpMethod.Get, $"{Users}/roles");

        Assert.Equal((HttpStatusCode.Forbidden, "forbidden"), (refused.Status, CodeOf(refused)));
    }

    // ---- 6.2 Temporary passwords, deactivating, unlocking ----

    [Fact]
    public async Task With_the_temporary_password_one_can_only_change_it_and_then_it_stops_working()
    {
        await using var server = await StartAsync();
        await server.CreateAsync("mlopez", "Técnico de sistemas");
        var browser = server.App.Browser();
        await OsmeApp.SignInAsync(browser, "mlopez", Temporary);

        var before = await ApiTests.Send(browser, HttpMethod.Get, Tickets);
        Assert.Equal((HttpStatusCode.Forbidden, "password_change_required"), (before.Status, CodeOf(before)));

        await ApiTests.Send(browser, HttpMethod.Post, "/api/session/password", new { current_password = Temporary, password = Fresh });

        Assert.Equal(HttpStatusCode.OK, (await ApiTests.Send(browser, HttpMethod.Get, Tickets)).Status);
        Assert.Equal("invalid_credentials", CodeOf(await OsmeApp.SignInAsync(server.App.Browser(), "mlopez", Temporary)));
        Assert.False((await server.UserAsync("mlopez")).GetProperty("mustChangePassword").GetBoolean());
    }

    [Fact]
    public async Task A_new_temporary_password_ends_the_sessions_of_the_account_and_the_old_password_stops_working()
    {
        await using var server = await StartAsync();
        var (id, browser) = await server.ReadyAsync("mlopez", "Técnico de sistemas");

        var reset = await ApiTests.Send(server.Administrator, Patch, $"{Users}/{id}", new { password = Temporary });

        Assert.True(reset.Body.GetProperty("data").GetProperty("mustChangePassword").GetBoolean());
        Assert.Equal("signed_out", await StateAsync(browser));
        Assert.Equal("invalid_credentials", CodeOf(await OsmeApp.SignInAsync(server.App.Browser(), "mlopez", Fresh)));
        var entered = await OsmeApp.SignInAsync(server.App.Browser(), "mlopez", Temporary);
        Assert.True(entered.Body.GetProperty("data").GetProperty("account").GetProperty("mustChangePassword").GetBoolean());
    }

    [Fact]
    public async Task A_temporary_password_must_follow_the_rules_too()
    {
        await using var server = await StartAsync();
        var (id, browser) = await server.ReadyAsync("mlopez");

        var refused = await ApiTests.Send(server.Administrator, Patch, $"{Users}/{id}", new { password = "cambiame1" });

        Assert.Equal([("password", "missing_uppercase"), ("password", "missing_symbol")], FieldsOf(refused));
        Assert.Equal("signed_in", await StateAsync(browser));
        Assert.Equal(HttpStatusCode.OK, (await OsmeApp.SignInAsync(server.App.Browser(), "mlopez", Fresh)).Status);
    }

    [Fact]
    public async Task Deactivating_an_account_ends_its_sessions_refuses_its_sign_in_and_keeps_what_it_created()
    {
        await using var server = await StartAsync();
        var (id, browser) = await server.ReadyAsync("mlopez", "Técnico de sistemas");
        await ApiTests.Send(browser, HttpMethod.Post, Tickets, new { title = "Raised before leaving" });

        var deactivated = await ApiTests.Send(server.Administrator, Patch, $"{Users}/{id}", new { is_active = false });

        Assert.False(deactivated.Body.GetProperty("data").GetProperty("isActive").GetBoolean());
        var next = await ApiTests.Send(browser, HttpMethod.Get, Tickets);
        Assert.Equal((HttpStatusCode.Unauthorized, "unauthenticated"), (next.Status, CodeOf(next)));
        Assert.Equal(0L, await server.Database.ScalarAsync<long>(
            "SELECT count(*) FROM core.session s JOIN core.user_account u ON u.id = s.user_account_id WHERE u.username = 'mlopez'"));
        Assert.Equal("invalid_credentials", CodeOf(await OsmeApp.SignInAsync(server.App.Browser(), "mlopez", Fresh)));
        // The account stays, with its roles and with what it created.
        Assert.Equal(["Técnico de sistemas"], RolesOf(await server.UserAsync("mlopez")));
        var tickets = await ApiTests.Send(server.Administrator, HttpMethod.Get, Tickets);
        Assert.Equal("Raised before leaving", tickets.Body.GetProperty("data")[0].GetProperty("title").GetString());
    }

    [Fact]
    public async Task A_reactivated_account_gets_in_again_with_its_same_roles_and_password()
    {
        await using var server = await StartAsync();
        var (id, _) = await server.ReadyAsync("mlopez", "Técnico de sistemas");
        await ApiTests.Send(server.Administrator, Patch, $"{Users}/{id}", new { is_active = false });

        await ApiTests.Send(server.Administrator, Patch, $"{Users}/{id}", new { is_active = true });

        var browser = server.App.Browser();
        Assert.Equal(HttpStatusCode.OK, (await OsmeApp.SignInAsync(browser, "mlopez", Fresh)).Status);
        Assert.Equal(HttpStatusCode.OK, (await ApiTests.Send(browser, HttpMethod.Get, Tickets)).Status);
    }

    [Fact]
    public async Task An_account_locked_before_the_clock_was_set_back_does_not_show_as_locked()
    {
        await using var server = await StartAsync();
        await server.ReadyAsync("mlopez");
        for (var i = 0; i < 5; i++) await OsmeApp.SignInAsync(server.App.Browser(), "mlopez", "Wrong000!");
        Assert.True((await server.UserAsync("mlopez")).GetProperty("isLocked").GetBoolean());

        server.App.Clock.Now -= TimeSpan.FromHours(6);

        Assert.False((await server.UserAsync("mlopez")).GetProperty("isLocked").GetBoolean());
    }

    [Fact]
    public async Task A_locked_account_shows_as_locked_and_unlocked_it_gets_in_at_once()
    {
        await using var server = await StartAsync();
        var (id, _) = await server.ReadyAsync("mlopez");
        for (var i = 0; i < 5; i++) await OsmeApp.SignInAsync(server.App.Browser(), "mlopez", "Wrong000!");
        Assert.True((await server.UserAsync("mlopez")).GetProperty("isLocked").GetBoolean());
        Assert.Equal("invalid_credentials", CodeOf(await OsmeApp.SignInAsync(server.App.Browser(), "mlopez", Fresh)));

        var unlocked = await ApiTests.Send(server.Administrator, Patch, $"{Users}/{id}", new { unlock = true });

        Assert.False(unlocked.Body.GetProperty("data").GetProperty("isLocked").GetBoolean());
        Assert.Equal(HttpStatusCode.OK, (await OsmeApp.SignInAsync(server.App.Browser(), "mlopez", Fresh)).Status);
        // The count starts from zero: four more failures do not lock. From another machine, so
        // this address stays under its ten sign-ins a minute.
        for (var i = 0; i < 4; i++) await OsmeApp.SignInAsync(server.App.Browser(from: OsmeApp.OtherMachine), "mlopez", "Wrong000!");
        Assert.Equal(HttpStatusCode.OK, (await OsmeApp.SignInAsync(server.App.Browser(), "mlopez", Fresh)).Status);
    }

    [Fact]
    public async Task A_new_temporary_password_also_unlocks_the_account()
    {
        await using var server = await StartAsync();
        var (id, _) = await server.ReadyAsync("mlopez");
        for (var i = 0; i < 5; i++) await OsmeApp.SignInAsync(server.App.Browser(), "mlopez", "Wrong000!");

        await ApiTests.Send(server.Administrator, Patch, $"{Users}/{id}", new { password = Temporary });

        Assert.Equal(HttpStatusCode.OK, (await OsmeApp.SignInAsync(server.App.Browser(), "mlopez", Temporary)).Status);
    }

    // ---- 6.3 The own account ----

    [Theory]
    [InlineData("""{"roles":[]}""")]
    [InlineData("""{"is_active":false}""")]
    [InlineData("""{"password":"Tempor4l!"}""")]
    [InlineData("""{"unlock":true}""")]
    public async Task Nobody_changes_their_own_account_from_the_users_screen_even_with_other_administrators(string json)
    {
        await using var server = await StartAsync();
        await server.ReadyAsync("second", "core.administrator");
        var own = (await server.UserAsync("admin")).GetProperty("id").GetString();
        var before = (await server.UserAsync("admin")).GetRawText();

        using var response = await server.Administrator.PatchAsync(
            $"{Users}/{own}", new StringContent(json, System.Text.Encoding.UTF8, "application/json"));
        var body = await System.Net.Http.Json.HttpContentJsonExtensions.ReadFromJsonAsync<JsonElement>(response.Content);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("""{"ok":false,"data":null,"error":{"code":"own_account","fields":null}}""", body.GetRawText());
        Assert.Equal(before, (await server.UserAsync("admin")).GetRawText());
        Assert.Equal(HttpStatusCode.OK, (await OsmeApp.SignInAsync(server.App.Browser(), "admin")).Status);
    }

    // ---- Change 0-2-2: the system account stays, so the rule of the last administrator is gone ----

    [Theory]
    [InlineData("""{"is_active":false}""")]
    [InlineData("""{"roles":[]}""")]
    public async Task The_only_person_who_is_administrator_can_be_deactivated_or_lose_the_role_and_system_stays(string json)
    {
        await using var server = await StartAsync();
        var (_, keeper) = await server.UserKeeperAsync();
        var admin = (await server.UserAsync("admin")).GetProperty("id").GetString();

        using var response = await keeper.PatchAsync(
            $"{Users}/{admin}", new StringContent(json, System.Text.Encoding.UTF8, "application/json"));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        // The person lost the administration; the system account is still active and administrator.
        Assert.NotEqual(HttpStatusCode.OK, (await ApiTests.Send(server.Administrator, HttpMethod.Get, Users)).Status);
        Assert.Equal("true|core.administrator", await server.Database.ScalarAsync<string>("""
            SELECT u.is_active || '|' || r.origin FROM core.user_account u
            JOIN core.role_user_account ru ON ru.user_account_id = u.id JOIN core.role r ON r.id = ru.role_id
            WHERE u.is_system
            """));
        Assert.Equal(HttpStatusCode.OK, (await ApiTests.Send(await server.App.SystemAsync(), HttpMethod.Get, Users)).Status);
    }

    [Fact]
    public async Task The_system_account_is_listed_marked_as_such_and_without_a_name_of_a_person()
    {
        await using var server = await StartAsync();

        var system = await server.UserAsync("system");

        Assert.Equal((true, JsonValueKind.Null, true, false, false), (
            system.GetProperty("isSystem").GetBoolean(), system.GetProperty("name").ValueKind, system.GetProperty("isActive").GetBoolean(),
            system.GetProperty("mustChangePassword").GetBoolean(), system.GetProperty("isLocked").GetBoolean()));
        Assert.Equal(["Administrador"], RolesOf(system));
        Assert.False((await server.UserAsync("admin")).GetProperty("isSystem").GetBoolean());
    }

    [Theory]
    [InlineData("system")]
    [InlineData("System")]
    [InlineData(" SYSTEM ")]
    public async Task An_account_with_the_reserved_username_is_refused_pointing_at_it_and_none_is_created(string username)
    {
        await using var server = await StartAsync();

        var refused = await ApiTests.Send(server.Administrator, HttpMethod.Post, Users, new
        {
            username, given_name = "María", first_surname = "López", password = Temporary, roles = Array.Empty<string>(),
        });

        Assert.Equal(HttpStatusCode.UnprocessableEntity, refused.Status);
        Assert.Equal([("username", "reserved")], FieldsOf(refused));
        Assert.Equal(1L, await server.Database.ScalarAsync<long>("SELECT count(*) FROM core.user_account WHERE NOT is_system"));
    }

    private const string SystemRow = """
        SELECT concat_ws('|', u.is_active, u.must_change_password, u.password_hash, u.failed_attempts, u.locked_until, u.version,
            (SELECT string_agg(r.origin, ',') FROM core.role_user_account ru JOIN core.role r ON r.id = ru.role_id WHERE ru.user_account_id = u.id))
        FROM core.user_account u WHERE u.is_system
        """;

    [Theory]
    [InlineData("""{"roles":[]}""")]
    [InlineData("""{"is_active":false}""")]
    [InlineData("""{"password":"Tempor4l!"}""")]
    [InlineData("""{"unlock":true}""")]
    public async Task Nobody_changes_the_system_account_from_the_users_screen_not_even_itself(string json)
    {
        await using var server = await StartAsync();
        var (_, keeper) = await server.UserKeeperAsync();
        var itself = await server.App.SystemAsync(from: OsmeApp.OtherMachine);
        var system = (await server.UserAsync("system")).GetProperty("id").GetString();
        // Locked, so that unlocking it would show.
        await server.Database.ScalarAsync<object>(
            "UPDATE core.user_account SET locked_until = now() + interval '1 day', failed_attempts = 2 WHERE is_system");
        var before = await server.Database.ScalarAsync<string>(SystemRow);
        var sessions = await server.Database.ScalarAsync<long>("SELECT count(*) FROM core.session");

        foreach (var who in new[] { server.Administrator, keeper, itself })
        {
            using var response = await who.PatchAsync(
                $"{Users}/{system}", new StringContent(json, System.Text.Encoding.UTF8, "application/json"));
            var body = await System.Net.Http.Json.HttpContentJsonExtensions.ReadFromJsonAsync<JsonElement>(response.Content);

            Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
            Assert.Equal("""{"ok":false,"data":null,"error":{"code":"system_account","fields":null}}""", body.GetRawText());
        }
        Assert.Equal(before, await server.Database.ScalarAsync<string>(SystemRow));
        Assert.Equal(sessions, await server.Database.ScalarAsync<long>("SELECT count(*) FROM core.session"));
    }

    [Fact]
    public async Task System_changes_its_own_password_presenting_the_current_one()
    {
        await using var server = await StartAsync();
        var system = await server.App.SystemAsync();

        var changed = await ApiTests.Send(system, HttpMethod.Post, "/api/session/password",
            new { current_password = OsmeApp.SystemPassword, password = Fresh });

        Assert.Equal(HttpStatusCode.OK, changed.Status);
        Assert.Equal(HttpStatusCode.OK, (await OsmeApp.SignInAsync(server.App.Browser(), "system", Fresh)).Status);
    }

    [Fact]
    public async Task After_a_reset_from_the_server_system_gets_in_only_to_change_its_password_and_the_rest_is_as_it_was()
    {
        await using var server = await StartAsync();
        await server.ReadyAsync("mlopez", "Solicitante");
        const string rest = """
            SELECT (SELECT string_agg(concat_ws('|', username, version, is_active), ',' ORDER BY username) FROM core.user_account WHERE NOT is_system)
                || ' ' || (SELECT string_agg(name, ',') FROM core.company) || ' ' || (SELECT count(*) FROM core.role_user_account)
            """;
        var before = await server.Database.ScalarAsync<string>(rest);

        // What a start with the argument does, on the database of a running installation.
        var temporary = await Osme.Core.Access.SystemAccount.EnsureAsync(server.Database.DataSource, server.App.Clock, resetPassword: true);
        var browser = server.App.Browser();
        var entered = await OsmeApp.SignInAsync(browser, "system", temporary!);

        Assert.Equal(HttpStatusCode.OK, entered.Status);
        Assert.True(entered.Body.GetProperty("data").GetProperty("account").GetProperty("mustChangePassword").GetBoolean());
        Assert.Equal("password_change_required", CodeOf(await ApiTests.Send(browser, HttpMethod.Get, Users)));
        Assert.Equal("invalid_credentials", CodeOf(await OsmeApp.SignInAsync(server.App.Browser(), "system", OsmeApp.SystemPassword)));
        Assert.Equal(before, await server.Database.ScalarAsync<string>(rest));
    }

    [Fact]
    public async Task With_another_active_administrator_one_of_them_can_be_deactivated_or_lose_the_role()
    {
        await using var server = await StartAsync();
        var (second, _) = await server.ReadyAsync("second", "core.administrator");
        var (third, _) = await server.ReadyAsync("third", "core.administrator");

        var demoted = await ApiTests.Send(server.Administrator, Patch, $"{Users}/{second}", new { roles = Array.Empty<string>() });
        var deactivated = await ApiTests.Send(server.Administrator, Patch, $"{Users}/{third}", new { is_active = false });

        Assert.Equal((HttpStatusCode.OK, HttpStatusCode.OK), (demoted.Status, deactivated.Status));
    }

    [Fact]
    public async Task Whoever_has_the_Users_view_manages_accounts_and_can_name_administrators()
    {
        await using var server = await StartAsync();
        var (_, keeper) = await server.UserKeeperAsync();

        var created = await ApiTests.Send(keeper, HttpMethod.Post, Users, new
        {
            username = "newboss", given_name = "New", first_surname = "Boss", password = Temporary, roles = new[] { await server.RoleIdAsync("core.administrator") },
        });

        Assert.Equal(HttpStatusCode.Created, created.Status);
        Assert.Equal(["Administrador"], RolesOf(created.Body.GetProperty("data")));
        Assert.Contains(server.App.Log.Entries, e =>
            e.Level == LogLevel.Warning && e.Message.Contains("keeper gave the administrator role to newboss"));
    }

    // ---- 6.4 Several sessions at once ----

    [Fact]
    public async Task Out_of_the_box_an_account_can_be_signed_in_on_two_devices()
    {
        await using var server = await StartAsync();
        var phone = await server.App.AdministratorAsync();

        var setting = await ApiTests.Send(server.Administrator, HttpMethod.Get, Settings);

        Assert.Equal("""{"allowMultipleSessions":true}""", setting.Body.GetProperty("data").GetRawText());
        Assert.Equal(("signed_in", "signed_in"), (await StateAsync(server.Administrator), await StateAsync(phone)));
    }

    [Fact]
    public async Task When_the_installation_allows_a_single_session_signing_in_elsewhere_ends_the_first_one_without_restarting()
    {
        await using var server = await StartAsync();

        var changed = await ApiTests.Send(server.Administrator, Patch, Settings, new { allow_multiple_sessions = false });
        var phone = await server.App.AdministratorAsync();

        Assert.Equal(HttpStatusCode.OK, changed.Status);
        Assert.Equal("""{"allowMultipleSessions":false}""", changed.Body.GetProperty("data").GetRawText());
        var first = await ApiTests.Send(server.Administrator, HttpMethod.Get, Tickets);
        Assert.Equal((HttpStatusCode.Unauthorized, "unauthenticated"), (first.Status, CodeOf(first)));
        Assert.Equal("""{"allowMultipleSessions":false}""",
            (await ApiTests.Send(phone, HttpMethod.Get, Settings)).Body.GetProperty("data").GetRawText());
    }

    [Fact]
    public async Task Without_the_Access_settings_view_the_setting_is_neither_read_nor_changed()
    {
        await using var server = await StartAsync();
        var (_, keeper) = await server.UserKeeperAsync();

        var read = await ApiTests.Send(keeper, HttpMethod.Get, Settings);
        var changed = await ApiTests.Send(keeper, Patch, Settings, new { allow_multiple_sessions = false });

        Assert.Equal((HttpStatusCode.Forbidden, "forbidden"), (read.Status, CodeOf(read)));
        Assert.Equal((HttpStatusCode.Forbidden, "forbidden"), (changed.Status, CodeOf(changed)));
        Assert.Equal("""{"allowMultipleSessions":true}""",
            (await ApiTests.Send(server.Administrator, HttpMethod.Get, Settings)).Body.GetProperty("data").GetRawText());
    }

    [Theory]
    [InlineData("""{}""")]
    [InlineData("""{"allow_multiple_sessions":"no"}""")]
    [InlineData("""{"allow_multiple_sessions":null}""")]
    public async Task A_change_to_the_setting_without_a_yes_or_no_is_an_invalid_body(string json)
    {
        await using var server = await StartAsync();

        using var response = await server.Administrator.PatchAsync(Settings, new StringContent(json, System.Text.Encoding.UTF8, "application/json"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    // ---- 6.5 Access events in the log of the server ----

    private static string[] AccessLog(Server server) =>
        [.. server.App.Log.Entries.Where(e => e.Message.StartsWith("Access: ")).Select(e => $"{e.Level}: {e.Message}")];

    [Fact]
    public async Task A_failed_sign_in_is_logged_with_the_account_and_the_address_and_never_the_password()
    {
        await using var server = await StartAsync();
        const string typedPassword = "S3cret-typed!";
        var elsewhere = server.App.Browser(from: OsmeApp.OtherMachine);

        await OsmeApp.SignInAsync(elsewhere, "ADMIN", typedPassword);

        Assert.Contains($"Warning: Access: sign-in failed for admin from {OsmeApp.OtherMachine}", AccessLog(server));
        Assert.DoesNotContain(server.App.Log.Entries, e => e.Message.Contains(typedPassword));
    }

    [Fact]
    public async Task What_was_typed_as_a_user_that_does_not_exist_is_not_written_to_the_log()
    {
        await using var server = await StartAsync();
        // Somebody typed their password in the user field.
        const string slip = "MyP4ssword!InTheWrongField";

        await OsmeApp.SignInAsync(server.App.Browser(from: OsmeApp.OtherMachine), slip, "whatever");

        Assert.Contains($"Warning: Access: sign-in failed for unknown user from {OsmeApp.OtherMachine}", AccessLog(server));
        Assert.DoesNotContain(server.App.Log.Entries, e => e.Message.Contains(slip, StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task Entries_locks_exits_and_changes_to_accounts_roles_and_settings_are_logged_without_secrets()
    {
        await using var server = await StartAsync();
        var (id, _) = await server.ReadyAsync("mlopez", "Solicitante");
        for (var i = 0; i < 5; i++) await OsmeApp.SignInAsync(server.App.Browser(), "mlopez", "Wrong000!");
        await ApiTests.Send(server.Administrator, Patch, $"{Users}/{id}", new { unlock = true });
        await ApiTests.Send(server.Administrator, Patch, $"{Users}/{id}", new { password = Temporary });
        await ApiTests.Send(server.Administrator, Patch, $"{Users}/{id}", new { roles = new[] { await server.RoleIdAsync("core.administrator") } });
        await ApiTests.Send(server.Administrator, Patch, $"{Users}/{id}", new { is_active = false });
        await ApiTests.Send(server.Administrator, Patch, $"{Users}/{id}", new { is_active = true });
        await ApiTests.Send(server.Administrator, HttpMethod.Post, Roles, new { name = "Watcher", permissions = Array.Empty<object>() });
        var (watcher, requester) = (await server.RoleIdAsync("Watcher"), await server.RoleIdAsync("Solicitante"));
        await ApiTests.Send(server.Administrator, Patch, $"{Roles}/{requester}", new { name = "TicketRequester" });
        await ApiTests.Send(server.Administrator, Patch, Settings, new { allow_multiple_sessions = false });
        await ApiTests.Send(server.Administrator, HttpMethod.Delete, Session);

        var log = AccessLog(server);
        Assert.Contains("Information: Access: initial setup done by system, admin is the administrator", log);
        Assert.Contains("Information: Access: admin created account mlopez", log);
        Assert.Contains("Information: Access: signed in mlopez from 127.0.0.1", log);
        Assert.Contains("Information: Access: mlopez changed their password", log);
        Assert.Contains("Warning: Access: sign-in failed for mlopez from 127.0.0.1", log);
        Assert.Contains("Warning: Access: account mlopez locked for 15 minutes", log);
        Assert.Contains("Information: Access: admin unlocked account mlopez", log);
        Assert.Contains("Information: Access: admin set a temporary password for mlopez", log);
        Assert.Contains("Information: Access: admin changed the roles of mlopez", log);
        Assert.Contains("Warning: Access: admin gave the administrator role to mlopez", log);
        Assert.Contains("Information: Access: admin deactivated account mlopez", log);
        Assert.Contains("Information: Access: admin reactivated account mlopez", log);
        Assert.Contains($"Information: Access: admin created role 'Watcher' ({watcher})", log);
        Assert.Contains($"Information: Access: admin changed role 'TicketRequester' ({requester})", log);
        Assert.Contains("Information: Access: admin set allow_multiple_sessions to false", log);
        Assert.Contains("Information: Access: signed out admin", log);

        // No password and no session token anywhere in the log.
        var everything = string.Join("\n", server.App.Log.Entries.Select(e => e.Message));
        foreach (var secret in new[] { OsmeApp.Password, OsmeApp.SystemPassword, Temporary, Fresh, "Wrong000!", "argon2" })
            Assert.DoesNotContain(secret, everything);
        // The temporary password of the system account is the one exception, in the one line that hands it over.
        Assert.Single(server.App.Log.Entries, e => e.Message.Contains(server.App.TemporaryPassword()!));
        using var entered = await server.App.Browser().PostAsJsonAsync(Session, new { username = "admin", password = OsmeApp.Password });
        var token = entered.Headers.GetValues("Set-Cookie").Single().Split(';')[0].Split('=')[1];
        Assert.Equal(43, token.Length);
        Assert.DoesNotContain(token, string.Join("\n", server.App.Log.Entries.Select(e => e.Message)));
    }
}
