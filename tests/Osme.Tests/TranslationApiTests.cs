// SPDX-License-Identifier: LGPL-3.0-or-later
using System.Net;
using System.Text.Json;

namespace Osme.Tests;

public sealed class TranslationApiTests
{
    private static Task<(HttpStatusCode Status, JsonElement Body)> GetWithLang(HttpClient client, string url, string lang) =>
        ApiTests.Send(client, HttpMethod.Get, url, lang: lang);

    private static async Task<JsonElement> DataAsync(HttpClient client, string url, string lang)
    {
        var (status, body) = await GetWithLang(client, url, lang);
        Assert.Equal(HttpStatusCode.OK, status);
        return body.GetProperty("data");
    }

    /// <summary>The labels of a list as "key: label", in the order they come.</summary>
    private static string[] Labels(JsonElement owner, string list, params string[] key) =>
        [.. owner.GetProperty(list).EnumerateArray().Select(item =>
            $"{string.Join('>', key.Select(k => item.GetProperty(k).GetString()))}: {item.GetProperty("label").GetString()}")];

    private static JsonElement Field(JsonElement document, string name) =>
        document.GetProperty("fields").EnumerateArray().Single(f => f.GetProperty("name").GetString() == name);

    private static (string?, string?, string?) Names(JsonElement document) =>
        (document.GetProperty("label").GetString(), document.GetProperty("pluralLabel").GetString(), document.GetProperty("description").GetString());

    [Fact]
    public async Task Packages_and_permissions_are_delivered_in_the_requested_language()
    {
        await using var database = await TestDatabase.CreateAsync();
        await using var app = new OsmeApp(database.ConnectionString, Repo.Packages);
        var admin = await app.AdministratorAsync();

        foreach (var (lang, package, priority) in new[] { ("en", "IT Desk", "Priority"), ("es", "TI interno", "Prioridad") })
        {
            Assert.Contains($"itdesk: {package}", (await DataAsync(admin, "/api/packages", lang)).EnumerateArray()
                .Select(p => $"{p.GetProperty("name").GetString()}: {p.GetProperty("label").GetString()}"));
            var granted = (await DataAsync(admin, "/api/permissions", lang)).GetProperty("packages").EnumerateArray().Single(p => p.GetProperty("name").GetString() == "itdesk");
            Assert.Equal(package, granted.GetProperty("label").GetString());
            Assert.Equal([$"itdesk.priority: {priority}", "itdesk.ticket: Ticket"], Labels(granted, "documents", "key").Order());

            // Without a session nothing is told, in no language.
            foreach (var url in new[] { "/api/packages", "/api/permissions" })
            {
                var (status, body) = await GetWithLang(app.CreateClient(), url, lang);
                Assert.Equal(HttpStatusCode.Unauthorized, status);
                Assert.Equal(JsonValueKind.Null, body.GetProperty("data").ValueKind);
            }
        }
    }

    [Fact]
    public async Task A_document_is_described_whole_in_english_keeping_its_internal_keys()
    {
        await using var database = await TestDatabase.CreateAsync();
        await using var app = new OsmeApp(database.ConnectionString, Repo.Packages);
        var admin = await app.AdministratorAsync();

        var ticket = await DataAsync(admin, "/api/meta/itdesk.ticket", "en");
        Assert.Equal(("Ticket", "Tickets", "Requests submitted to IT."), Names(ticket));
        Assert.Equal(
            ["assignee_id: Assigned to", "created_at: Created at", "description: Description", "priority_id: Priority", "solution: Solution", "status: Status", "title: Title"],
            Labels(ticket, "fields", "name").Order());
        Assert.Equal(["open: Open", "in_progress: In progress", "resolved: Resolved", "closed: Closed"], Labels(ticket, "states", "value"));
        Assert.Equal(
            ["in_progress>resolved: Resolve", "open>in_progress: Start", "resolved>closed: Close", "resolved>in_progress: Reopen"],
            Labels(ticket, "transitions", "from", "to").Order());

        var priority = await DataAsync(admin, "/api/meta/itdesk.priority", "en");
        Assert.Equal(("Priority", "Priorities", "How soon a ticket needs attention."), Names(priority));
        Assert.Superset(new HashSet<string> { "name: Name", "tone: Tone" }, Labels(priority, "fields", "name").ToHashSet());
        Assert.Equal(["neutral: Neutral", "info: Info", "success: Good", "warning: Warning", "danger: Urgent"], Labels(Field(priority, "tone"), "options", "value"));
    }

    [Fact]
    public async Task A_document_is_described_whole_in_spanish()
    {
        await using var database = await TestDatabase.CreateAsync();
        await using var app = new OsmeApp(database.ConnectionString, Repo.Packages);
        var admin = await app.AdministratorAsync();

        var ticket = await DataAsync(admin, "/api/meta/itdesk.ticket", "es");

        Assert.Equal("Ticket", ticket.GetProperty("label").GetString());
        Assert.Equal(
            ["assignee_id: Asignado a", "created_at: Fecha de alta", "description: Descripción", "priority_id: Prioridad", "solution: Solución", "status: Estado", "title: Título"],
            Labels(ticket, "fields", "name").Order());
        Assert.Equal(["open: Abierto", "in_progress: En proceso", "resolved: Resuelto", "closed: Cerrado"], Labels(ticket, "states", "value"));
    }

    [Fact]
    public async Task A_new_package_with_its_texts_is_seen_in_english_without_touching_the_core()
    {
        await using var database = await TestDatabase.CreateAsync();
        await using var app = new OsmeApp(database.ConnectionString, Repo.PolyglotPackages);
        var admin = await app.AdministratorAsync();

        var installed = await DataAsync(admin, "/api/packages", "en");
        Assert.Contains(installed.EnumerateArray(), p => p.GetProperty("label").GetString() == "Polyglot EN");
        var notice = await DataAsync(admin, "/api/meta/polyglot.notice", "en");
        Assert.Equal(("Notice", "Notices", "What is told."), Names(notice));
        Assert.Superset(new HashSet<string> { "subject: Subject", "rush: Rush", "status: Status" }, Labels(notice, "fields", "name").ToHashSet());
        Assert.Equal(["calm: Calm", "rush: In a rush"], Labels(Field(notice, "rush"), "options", "value"));
        Assert.Equal(["written: Written", "sent: Sent"], Labels(notice, "states", "value"));
        Assert.Equal(["written>sent: Send"], Labels(notice, "transitions", "from", "to"));
    }

    [Fact]
    public async Task A_package_only_in_english_is_seen_in_english_by_whoever_uses_spanish_and_the_rest_in_spanish()
    {
        await using var database = await TestDatabase.CreateAsync();
        await using var app = new OsmeApp(database.ConnectionString, Repo.PolyglotPackages);
        var admin = await app.AdministratorAsync();

        var installed = (await DataAsync(admin, "/api/packages", "es")).EnumerateArray().Select(p => p.GetProperty("label").GetString()).ToList();
        Assert.Contains("Fruit shop", installed);
        Assert.Contains("Políglota ES", installed);
        var fruit = await DataAsync(admin, "/api/meta/anglo.fruit", "es");
        Assert.Equal(("Fruit", "Fruits", "What is sold today."), Names(fruit));
        // What the core puts in every document stays in Spanish.
        Assert.Superset(new HashSet<string> { "kind: Kind", "status: Estado", "created_at: Fecha de alta" }, Labels(fruit, "fields", "name").ToHashSet());
        Assert.Equal(["apple: Apple", "pear: Pear"], Labels(Field(fruit, "kind"), "options", "value"));
        Assert.Equal(["fresh: Fresh", "gone: Gone"], Labels(fruit, "states", "value"));
        Assert.Equal(["fresh>gone: Throw away"], Labels(fruit, "transitions", "from", "to"));
    }
}
