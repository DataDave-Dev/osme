// SPDX-License-Identifier: LGPL-3.0-or-later
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace Osme.Tests;

public sealed class TranslationApiTests
{
    private static async Task<(HttpStatusCode Status, JsonElement Body)> GetWithLang(HttpClient client, string url, string lang)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.AcceptLanguage.ParseAdd(lang);
        using var response = await client.SendAsync(request);
        return (response.StatusCode, await response.Content.ReadFromJsonAsync<JsonElement>());
    }

    [Fact]
    public async Task Packages_and_permissions_are_delivered_in_the_requested_language()
    {
        await using var database = await TestDatabase.CreateAsync();
        await using var app = new OsmeApp(database.ConnectionString, Repo.Packages);

        var admin = await app.AdministratorAsync();

        // Unauthenticated
        var (unauthStatus, _) = await GetWithLang(app.CreateClient(), "/api/packages", "en");
        Assert.Equal(HttpStatusCode.Unauthorized, unauthStatus);

        var (pkgStatus, pkgBody) = await GetWithLang(admin, "/api/packages", "en");
        Assert.Equal(HttpStatusCode.OK, pkgStatus);
        var itdeskPkg = pkgBody.GetProperty("data").EnumerateArray().Single(p => p.GetProperty("name").GetString() == "itdesk");
        Assert.Equal("IT Desk", itdeskPkg.GetProperty("label").GetString());

        var (permStatus, permBody) = await GetWithLang(admin, "/api/permissions", "en");
        Assert.Equal(HttpStatusCode.OK, permStatus);
        var permPkg = permBody.GetProperty("data").GetProperty("packages").EnumerateArray().Single(p => p.GetProperty("name").GetString() == "itdesk");
        Assert.Equal("IT Desk", permPkg.GetProperty("label").GetString());
        var ticketPerm = permPkg.GetProperty("documents").EnumerateArray().Single(d => d.GetProperty("key").GetString() == "itdesk.ticket");
        Assert.Equal("Ticket", ticketPerm.GetProperty("label").GetString());

        // Unauthenticated
        var (permUnauthStatus, _) = await GetWithLang(app.CreateClient(), "/api/permissions", "en");
        Assert.Equal(HttpStatusCode.Unauthorized, permUnauthStatus);
    }

    [Fact]
    public async Task Document_metadata_is_delivered_in_the_requested_language_keeping_internal_keys()
    {
        await using var database = await TestDatabase.CreateAsync();
        await using var app = new OsmeApp(database.ConnectionString, Repo.Packages);
        var admin = await app.AdministratorAsync();

        var (metaStatus, metaBody) = await GetWithLang(admin, "/api/meta/itdesk.ticket", "en");
        Assert.Equal(HttpStatusCode.OK, metaStatus);
        var data = metaBody.GetProperty("data");
        Assert.Equal("Ticket", data.GetProperty("label").GetString());
        Assert.Equal("Tickets", data.GetProperty("pluralLabel").GetString());
        Assert.Equal("Requests submitted to IT.", data.GetProperty("description").GetString());

        var fields = data.GetProperty("fields").EnumerateArray().ToDictionary(f => f.GetProperty("name").GetString()!);
        Assert.Equal("Title", fields["title"].GetProperty("label").GetString());
        Assert.Equal("Created at", fields["created_at"].GetProperty("label").GetString());
        Assert.Equal("Status", fields["status"].GetProperty("label").GetString());

        var states = data.GetProperty("states").EnumerateArray().ToDictionary(s => s.GetProperty("value").GetString()!);
        Assert.Equal("In progress", states["in_progress"].GetProperty("label").GetString());

        var transitions = data.GetProperty("transitions").EnumerateArray().ToList();
        Assert.Contains(transitions, t => t.GetProperty("from").GetString() == "open" && t.GetProperty("to").GetString() == "in_progress" && t.GetProperty("label").GetString() == "Start");

        // Catalog metadata in English
        var (prioStatus, prioBody) = await GetWithLang(admin, "/api/meta/itdesk.priority", "en");
        Assert.Equal(HttpStatusCode.OK, prioStatus);
        var prioData = prioBody.GetProperty("data");
        Assert.Equal("Priorities", prioData.GetProperty("pluralLabel").GetString());
        var prioFields = prioData.GetProperty("fields").EnumerateArray().ToDictionary(f => f.GetProperty("name").GetString()!);
        Assert.Equal("Name", prioFields["name"].GetProperty("label").GetString());
        Assert.Equal("Tone", prioFields["tone"].GetProperty("label").GetString());
        var toneOptions = prioFields["tone"].GetProperty("options").EnumerateArray().ToDictionary(o => o.GetProperty("value").GetString()!);
        Assert.Equal("Warning", toneOptions["warning"].GetProperty("label").GetString());
    }
}
