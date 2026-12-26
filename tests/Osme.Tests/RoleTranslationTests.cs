// SPDX-License-Identifier: LGPL-3.0-or-later
using System.Net;
using System.Text.Json;
using Microsoft.Extensions.Logging;

namespace Osme.Tests;

public sealed class RoleTranslationTests
{
    private static Task<(HttpStatusCode Status, JsonElement Body)> SendWithLang(
        HttpClient client, HttpMethod method, string url, string lang, object? body = null) =>
        ApiTests.Send(client, method, url, body, lang);

    [Fact]
    public async Task Factory_and_system_roles_translate_while_not_renamed_and_keep_client_name_once_renamed()
    {
        await using var database = await TestDatabase.CreateAsync();
        await using var app = new OsmeApp(database.ConnectionString, Repo.Packages);
        var admin = await app.AdministratorAsync();

        // 1. GET /api/roles in English
        var (rolesStatus, rolesBody) = await SendWithLang(admin, HttpMethod.Get, "/api/roles", "en");
        Assert.Equal(HttpStatusCode.OK, rolesStatus);
        var roles = rolesBody.GetProperty("data").EnumerateArray().ToList();
        Assert.Contains(roles, r => r.GetProperty("origin").GetString() == "core.administrator" && r.GetProperty("name").GetString() == "Administrator");
        Assert.Contains(roles, r => r.GetProperty("origin").GetString() == "itdesk.technician" && r.GetProperty("name").GetString() == "IT Technician");
        Assert.Contains(roles, r => r.GetProperty("origin").GetString() == "itdesk.requester" && r.GetProperty("name").GetString() == "Requester");

        // 2. GET /api/session in English
        var (_, sessionEn) = await SendWithLang(admin, HttpMethod.Get, "/api/session", "en");
        Assert.Equal("Administrator", sessionEn.GetProperty("data").GetProperty("roles")[0].GetProperty("name").GetString());

        // 3. GET /api/users in English
        var (_, usersEn) = await SendWithLang(admin, HttpMethod.Get, "/api/users", "en");
        var adminUser = usersEn.GetProperty("data").EnumerateArray().First(u => u.GetProperty("roles").GetArrayLength() > 0);
        Assert.Equal("Administrator", adminUser.GetProperty("roles")[0].GetProperty("name").GetString());

        // 4. Editing permissions of IT Technician in English sending "IT Technician" does NOT mark is_renamed
        var tech = roles.Single(r => r.GetProperty("origin").GetString() == "itdesk.technician");
        var techId = tech.GetProperty("id").GetString()!;
        var (patchStatus, patched) = await SendWithLang(admin, HttpMethod.Patch, $"/api/roles/{techId}", "en",
            new { name = "IT Technician", permissions = new[] { new { key = "itdesk.ticket.read", scope = "all" } } });
        Assert.Equal(HttpStatusCode.OK, patchStatus);
        Assert.Equal(["itdesk.ticket.read"], patched.GetProperty("data").GetProperty("permissions").EnumerateArray().Select(p => p.GetProperty("key").GetString()));

        var (_, rolesEsAfter) = await SendWithLang(admin, HttpMethod.Get, "/api/roles", "es");
        Assert.Contains(rolesEsAfter.GetProperty("data").EnumerateArray(),
            r => r.GetProperty("origin").GetString() == "itdesk.technician" && r.GetProperty("name").GetString() == "Técnico de sistemas");

        // 5. Creating another role with English factory name "Requester" (still unrenamed) is rejected with taken
        var (dupStatus, dupBody) = await SendWithLang(admin, HttpMethod.Post, "/api/roles", "en",
            new { name = "Requester", permissions = Array.Empty<object>() });
        Assert.Equal(HttpStatusCode.UnprocessableEntity, dupStatus);
        Assert.Equal("taken", dupBody.GetProperty("error").GetProperty("fields")[0].GetProperty("code").GetString());

        // 6. Renaming IT Technician to custom name marks is_renamed and shows custom name in both languages
        var (renStatus, _) = await SendWithLang(admin, HttpMethod.Patch, $"/api/roles/{techId}", "en",
            new { name = "Soporte N2" });
        Assert.Equal(HttpStatusCode.OK, renStatus);

        Assert.Equal("Soporte N2", await NameOfAsync(admin, "itdesk.technician", "en"));
        Assert.Equal("Soporte N2", await NameOfAsync(admin, "itdesk.technician", "es"));

        // 7. The name the customer gave is taken for any other role
        Assert.Equal((HttpStatusCode.UnprocessableEntity, "taken"), await CreateAsync(admin, "soporte n2"));
    }

    private static async Task<(HttpStatusCode, string?)> CreateAsync(HttpClient admin, string name)
    {
        var (status, body) = await SendWithLang(admin, HttpMethod.Post, "/api/roles", "en", new { name, permissions = Array.Empty<object>() });
        return (status, status == HttpStatusCode.Created ? null : body.GetProperty("error").GetProperty("fields")[0].GetProperty("code").GetString());
    }

    private static async Task<string?> NameOfAsync(HttpClient admin, string origin, string lang) =>
        (await SendWithLang(admin, HttpMethod.Get, "/api/roles", lang)).Body.GetProperty("data").EnumerateArray()
            .Single(r => r.GetProperty("origin").GetString() == origin).GetProperty("name").GetString();

    [Theory]
    [InlineData("Administrador")]
    [InlineData("administrator")]
    public async Task No_other_role_takes_the_name_of_the_administrator_in_any_language(string name)
    {
        await using var database = await TestDatabase.CreateAsync();
        await using var app = new OsmeApp(database.ConnectionString, Repo.Packages);
        var admin = await app.AdministratorAsync();

        Assert.Equal((HttpStatusCode.UnprocessableEntity, "taken"), await CreateAsync(admin, name));
        Assert.Equal(0, await database.ScalarAsync<long>("SELECT count(*) FROM core.role WHERE origin IS NULL"));
    }

    [Fact]
    public async Task A_role_of_the_customer_named_like_a_factory_one_that_came_later_can_still_be_edited()
    {
        await using var database = await TestDatabase.CreateAsync();
        await using var app = new OsmeApp(database.ConnectionString, Repo.Packages);
        var admin = await app.AdministratorAsync();
        // As it was before factory roles had a name in English.
        const string id = "00000000-0000-7000-8000-000000000001";
        await database.ScalarAsync<object>($"INSERT INTO core.role (id, name, created_at, updated_at) VALUES ('{id}', 'Requester', now(), now())");

        var (status, body) = await SendWithLang(admin, HttpMethod.Patch, $"/api/roles/{id}", "en",
            new { name = "Requester", permissions = new[] { new { key = "itdesk.ticket.read", scope = "own" } } });

        Assert.Equal(HttpStatusCode.OK, status);
        Assert.Equal("own", body.GetProperty("data").GetProperty("permissions")[0].GetProperty("scope").GetString());
        Assert.Equal("Requester", body.GetProperty("data").GetProperty("name").GetString());
        Assert.Equal("Requester", await database.ScalarAsync<string>($"SELECT name FROM core.role WHERE id = '{id}'"));
    }

    [Fact]
    public async Task Changing_only_the_letter_case_of_a_factory_name_is_a_name_of_the_customer()
    {
        await using var database = await TestDatabase.CreateAsync();
        await using var app = new OsmeApp(database.ConnectionString, Repo.Packages);
        var admin = await app.AdministratorAsync();
        var id = await database.ScalarAsync<Guid>("SELECT id FROM core.role WHERE origin = 'itdesk.requester'");

        var (status, _) = await SendWithLang(admin, HttpMethod.Patch, $"/api/roles/{id}", "es", new { name = "SOLICITANTE" });

        Assert.Equal(HttpStatusCode.OK, status);
        Assert.Equal("SOLICITANTE", await NameOfAsync(admin, "itdesk.requester", "en"));
        Assert.Equal("SOLICITANTE", await NameOfAsync(admin, "itdesk.requester", "es"));
    }

    [Fact]
    public async Task A_name_is_compared_as_it_is_seen()
    {
        await using var database = await TestDatabase.CreateAsync();
        await using var app = new OsmeApp(database.ConnectionString, Repo.Packages);
        var admin = await app.AdministratorAsync();

        Assert.Equal((HttpStatusCode.UnprocessableEntity, "invalid_format"), await CreateAsync(admin, "Front\u200Bdesk"));
        Assert.Equal((HttpStatusCode.UnprocessableEntity, "invalid_format"), await CreateAsync(admin, "Front\u0007desk"));
        Assert.Equal((HttpStatusCode.Created, null), await CreateAsync(admin, "Front desk"));
        Assert.Equal((HttpStatusCode.UnprocessableEntity, "taken"), await CreateAsync(admin, " Front   desk "));
    }

    [Fact]
    public async Task Roles_come_in_the_order_of_the_names_that_are_shown()
    {
        await using var database = await TestDatabase.CreateAsync();
        await using var app = new OsmeApp(database.ConnectionString, Repo.Packages);
        var admin = await app.AdministratorAsync();
        await CreateAsync(admin, "Óptica");
        await CreateAsync(admin, "Ñandú");

        async Task<string[]> NamesAsync(string url, string lang) =>
            [.. (await SendWithLang(admin, HttpMethod.Get, url, lang)).Body.GetProperty("data").EnumerateArray().Select(r => r.GetProperty("name").GetString()!)];

        foreach (var url in new[] { "/api/roles", "/api/users/roles" })
        {
            Assert.Equal(["Administrador", "Ñandú", "Óptica", "Solicitante", "Técnico de sistemas"], await NamesAsync(url, "es"));
            Assert.Equal(["Administrator", "IT Technician", "Ñandú", "Óptica", "Requester"], await NamesAsync(url, "en"));
        }
    }

    [Fact]
    public async Task The_roles_of_whoever_is_inside_come_in_the_order_of_the_names_that_are_shown()
    {
        await using var database = await TestDatabase.CreateAsync();
        await using var app = new OsmeApp(database.ConnectionString, Repo.Packages);
        await app.AdministratorAsync();
        var account = await database.AddAccountAsync("both");
        await database.GiveRoleAsync(account, "Solicitante");
        await database.GiveRoleAsync(account, "Técnico de sistemas");
        var browser = app.Browser();
        Assert.Equal(HttpStatusCode.OK, (await OsmeApp.SignInAsync(browser, "both")).Status);

        async Task<string[]> NamesAsync(string lang) =>
            [.. (await SendWithLang(browser, HttpMethod.Get, "/api/session", lang)).Body.GetProperty("data").GetProperty("roles").EnumerateArray().Select(r => r.GetProperty("name").GetString()!)];

        Assert.Equal(["Solicitante", "Técnico de sistemas"], await NamesAsync("es"));
        Assert.Equal(["IT Technician", "Requester"], await NamesAsync("en"));
    }

    [Fact]
    public async Task An_account_that_is_created_or_changed_comes_back_with_its_roles_in_the_requested_language()
    {
        await using var database = await TestDatabase.CreateAsync();
        await using var app = new OsmeApp(database.ConnectionString, Repo.Packages);
        var admin = await app.AdministratorAsync();
        var role = await database.ScalarAsync<Guid>("SELECT id FROM core.role WHERE origin = 'itdesk.requester'");

        var (created, account) = await SendWithLang(admin, HttpMethod.Post, "/api/users", "en",
            new { username = "rsoto", given_name = "Rosa", first_surname = "Soto", password = OsmeApp.Password, roles = new[] { role } });
        Assert.Equal(HttpStatusCode.Created, created);
        Assert.Equal("Requester", account.GetProperty("data").GetProperty("roles")[0].GetProperty("name").GetString());

        var id = account.GetProperty("data").GetProperty("id").GetString();
        var (changed, off) = await SendWithLang(admin, HttpMethod.Patch, $"/api/users/{id}", "en", new { is_active = false });
        Assert.Equal(HttpStatusCode.OK, changed);
        Assert.Equal("Requester", off.GetProperty("data").GetProperty("roles")[0].GetProperty("name").GetString());
    }

    [Fact]
    public async Task The_log_of_the_server_says_which_role_whatever_the_language_of_whoever_changed_it()
    {
        await using var database = await TestDatabase.CreateAsync();
        await using var app = new OsmeApp(database.ConnectionString, Repo.Packages);
        var admin = await app.AdministratorAsync();
        var id = await database.ScalarAsync<Guid>("SELECT id FROM core.role WHERE origin = 'itdesk.requester'");

        await SendWithLang(admin, HttpMethod.Patch, $"/api/roles/{id}", "en", new { is_active = false });

        // As it is stored, and by its identifier.
        Assert.Contains(app.Log.Entries, e => e.Message.Contains($"changed role 'Solicitante' ({id})"));
    }

    [Fact]
    public async Task An_installation_of_before_tells_once_which_factory_roles_the_customer_had_renamed()
    {
        await using var database = await TestDatabase.CreateAsync();
        await using (var before = new OsmeApp(database.ConnectionString, Repo.Packages)) await before.AdministratorAsync();
        await database.ScalarAsync<object>("""
            ALTER TABLE core.role DROP COLUMN is_renamed;
            UPDATE core.role SET name = 'Mesa de ayuda' WHERE origin = 'itdesk.technician';
            """);

        await using (var app = new OsmeApp(database.ConnectionString, Repo.Packages))
        {
            var admin = await app.AdministratorAsync();
            Assert.Equal("Mesa de ayuda", await NameOfAsync(admin, "itdesk.technician", "en"));
            Assert.Equal("Mesa de ayuda", await NameOfAsync(admin, "itdesk.technician", "es"));
            Assert.Equal("Requester", await NameOfAsync(admin, "itdesk.requester", "en"));
            Assert.Equal("Administrator", await NameOfAsync(admin, "core.administrator", "en"));
        }

        // From then on, a role nobody touched keeps its name in each language even if its package words it otherwise.
        await database.ScalarAsync<object>("UPDATE core.role SET name = 'Quien pide' WHERE origin = 'itdesk.requester'");
        await using var later = new OsmeApp(database.ConnectionString, Repo.Packages);
        Assert.Equal("Solicitante", await NameOfAsync(await later.AdministratorAsync(), "itdesk.requester", "es"));
    }

    [Fact]
    public async Task A_factory_role_whose_name_in_another_language_is_taken_arrives_with_its_package_in_brackets()
    {
        await using var database = await TestDatabase.CreateAsync();
        await using (var before = new OsmeApp(database.ConnectionString, Repo.RolePackages))
            Assert.Equal((HttpStatusCode.Created, null), await CreateAsync(await before.AdministratorAsync(), "requester"));

        await using var app = new OsmeApp(database.ConnectionString, Repo.MixedPackages);
        var admin = await app.AdministratorAsync();

        Assert.Equal("Solicitante (itdesk)", await NameOfAsync(admin, "itdesk.requester", "en"));
        Assert.Equal("Solicitante (itdesk)", await NameOfAsync(admin, "itdesk.requester", "es"));
        Assert.Equal("IT Technician", await NameOfAsync(admin, "itdesk.technician", "en"));
        Assert.Contains(app.Log.Entries, e => e.Level == LogLevel.Warning
            && e.Message.Contains("itdesk.requester") && e.Message.Contains("'Solicitante (itdesk)'") && e.Message.Contains("already taken"));
    }
}
