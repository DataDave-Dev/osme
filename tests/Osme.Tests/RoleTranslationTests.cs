// SPDX-License-Identifier: LGPL-3.0-or-later
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace Osme.Tests;

public sealed class RoleTranslationTests
{
    private static async Task<(HttpStatusCode Status, JsonElement Body)> SendWithLang(
        HttpClient client, HttpMethod method, string url, string lang, object? body = null)
    {
        using var request = new HttpRequestMessage(method, url) { Content = body is null ? null : JsonContent.Create(body) };
        request.Headers.AcceptLanguage.ParseAdd(lang);
        using var response = await client.SendAsync(request);
        return (response.StatusCode, await response.Content.ReadFromJsonAsync<JsonElement>());
    }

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
        var (patchStatus, _) = await SendWithLang(admin, HttpMethod.Patch, $"/api/roles/{techId}", "en",
            new { name = "IT Technician", permissions = new[] { new { key = "itdesk.ticket.read", scope = "all" } } });
        Assert.Equal(HttpStatusCode.OK, patchStatus);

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

        var (_, rolesEnCustom) = await SendWithLang(admin, HttpMethod.Get, "/api/roles", "en");
        Assert.Contains(rolesEnCustom.GetProperty("data").EnumerateArray(),
            r => r.GetProperty("origin").GetString() == "itdesk.technician" && r.GetProperty("name").GetString() == "Soporte N2");
    }
}
