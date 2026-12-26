// SPDX-License-Identifier: LGPL-3.0-or-later
using System.Net;
using System.Text.Json;

namespace Osme.Tests;

public sealed class CatalogTranslationTests
{
    private static Task<(HttpStatusCode Status, JsonElement Body)> SendWithLang(
        HttpClient client, HttpMethod method, string url, string lang, object? body = null) =>
        ApiTests.Send(client, method, url, body, lang);

    [Fact]
    public async Task Factory_catalog_values_translate_while_not_renamed_and_keep_client_name_once_renamed()
    {
        await using var database = await TestDatabase.CreateAsync();
        await using var app = new OsmeApp(database.ConnectionString, Repo.Packages);
        var admin = await app.AdministratorAsync();

        // 1. Catalog list in English
        var (listStatus, listBody) = await SendWithLang(admin, HttpMethod.Get, "/api/docs/itdesk.priority", "en");
        Assert.Equal(HttpStatusCode.OK, listStatus);
        var values = listBody.GetProperty("data").EnumerateArray().ToList();
        Assert.Equal(["Low", "Medium", "High", "Critical"], values.Select(v => v.GetProperty("name").GetString()!).ToArray());

        var low = values[0];
        var lowId = low.GetProperty("id").GetString()!;
        var lowVersion = low.GetProperty("version").GetInt32();

        // 2. Detail in English and Spanish
        var (_, detEn) = await SendWithLang(admin, HttpMethod.Get, $"/api/docs/itdesk.priority/{lowId}", "en");
        Assert.Equal("Low", detEn.GetProperty("data").GetProperty("name").GetString());
        var (_, detEs) = await SendWithLang(admin, HttpMethod.Get, $"/api/docs/itdesk.priority/{lowId}", "es");
        Assert.Equal("Baja", detEs.GetProperty("data").GetProperty("name").GetString());

        // 3. Field values endpoint in English
        var (_, fieldVals) = await SendWithLang(admin, HttpMethod.Get, "/api/docs/itdesk.ticket/fields/priority_id/values", "en");
        Assert.Equal("Low", fieldVals.GetProperty("data")[0].GetProperty("name").GetString());

        // 4. Ticket referencing Low shows "Low" in English and "Baja" in Spanish
        var (createStatus, created) = await SendWithLang(admin, HttpMethod.Post, "/api/docs/itdesk.ticket", "en", new { title = "Test", priority_id = lowId });
        Assert.Equal(HttpStatusCode.Created, createStatus);
        var ticketId = created.GetProperty("data").GetProperty("id").GetString()!;
        Assert.Equal("Low", created.GetProperty("data").GetProperty("priority_id").GetProperty("name").GetString());

        var (_, ticketEs) = await SendWithLang(admin, HttpMethod.Get, $"/api/docs/itdesk.ticket/{ticketId}", "es");
        Assert.Equal("Baja", ticketEs.GetProperty("data").GetProperty("priority_id").GetProperty("name").GetString());

        // 5. Editing only tone in English sending "Low" does NOT mark as renamed
        var (patchStatus, patched) = await SendWithLang(admin, HttpMethod.Patch, $"/api/docs/itdesk.priority/{lowId}", "en",
            new { name = "Low", tone = "success", version = lowVersion });
        Assert.Equal(HttpStatusCode.OK, patchStatus);
        Assert.Equal("success", patched.GetProperty("data").GetProperty("tone").GetString());

        var (_, detEsAfterTone) = await SendWithLang(admin, HttpMethod.Get, $"/api/docs/itdesk.priority/{lowId}", "es");
        Assert.Equal("Baja", detEsAfterTone.GetProperty("data").GetProperty("name").GetString());

        // 6. Creating another value with English factory name "High" (still unrenamed) is rejected with name_taken
        var (dupStatus, dupBody) = await SendWithLang(admin, HttpMethod.Post, "/api/docs/itdesk.priority", "en",
            new { name = "High", tone = "neutral" });
        Assert.Equal(HttpStatusCode.UnprocessableEntity, dupStatus);
        Assert.Equal("name_taken", dupBody.GetProperty("error").GetProperty("fields")[0].GetProperty("code").GetString());
        Assert.Equal(4, await database.ScalarAsync<long>("SELECT count(*) FROM itdesk.priority"));

        // 7. Renaming Low to a custom name marks is_renamed = true and shows custom name in both languages
        var (renStatus, _) = await SendWithLang(admin, HttpMethod.Patch, $"/api/docs/itdesk.priority/{lowId}", "en",
            new { name = "Urgentísimo", tone = "success", version = lowVersion + 1 });
        Assert.Equal(HttpStatusCode.OK, renStatus);

        var (_, detEnCustom) = await SendWithLang(admin, HttpMethod.Get, $"/api/docs/itdesk.priority/{lowId}", "en");
        Assert.Equal("Urgentísimo", detEnCustom.GetProperty("data").GetProperty("name").GetString());
        var (_, detEsCustom) = await SendWithLang(admin, HttpMethod.Get, $"/api/docs/itdesk.priority/{lowId}", "es");
        Assert.Equal("Urgentísimo", detEsCustom.GetProperty("data").GetProperty("name").GetString());
    }

    [Fact]
    public async Task Changing_only_the_letter_case_of_a_factory_name_is_a_name_of_the_customer()
    {
        await using var database = await TestDatabase.CreateAsync();
        await using var app = new OsmeApp(database.ConnectionString, Repo.Packages);
        var admin = await app.AdministratorAsync();
        var id = await database.ScalarAsync<Guid>("SELECT id FROM itdesk.priority WHERE origin = 'itdesk.priority.low'");

        var (status, _) = await SendWithLang(admin, HttpMethod.Patch, $"/api/docs/itdesk.priority/{id}", "es", new { name = "BAJA", version = 1 });

        Assert.Equal(HttpStatusCode.OK, status);
        var (_, english) = await SendWithLang(admin, HttpMethod.Get, $"/api/docs/itdesk.priority/{id}", "en");
        Assert.Equal("BAJA", english.GetProperty("data").GetProperty("name").GetString());
    }

    [Fact]
    public async Task A_factory_value_whose_name_in_another_language_is_taken_is_not_created_and_the_log_says_so()
    {
        await using var database = await TestDatabase.CreateAsync();
        await using (var before = new OsmeApp(database.ConnectionString, Repo.Packages)) await before.AdministratorAsync();
        // As if that value came in a new version, and the customer already had one with its name in English.
        await database.ScalarAsync<object>("UPDATE itdesk.priority SET name = 'high', origin = NULL WHERE origin = 'itdesk.priority.high'");

        await using var app = new OsmeApp(database.ConnectionString, Repo.Packages);
        await app.AdministratorAsync();

        Assert.Equal(4, await database.ScalarAsync<long>("SELECT count(*) FROM itdesk.priority"));
        Assert.Contains(app.Log.Entries, e =>
            e.Message.Contains("itdesk.priority.high") && e.Message.Contains("was not created") && e.Message.Contains("already"));
        // The one of the customer stays as it was.
        Assert.Equal("high", await database.ScalarAsync<string>("SELECT name FROM itdesk.priority WHERE origin IS NULL"));
    }

    [Theory]
    [InlineData("es")]
    [InlineData("en")]
    public async Task Whoever_has_nothing_to_do_with_a_catalog_receives_none_of_its_values_in_any_language(string lang)
    {
        await using var database = await TestDatabase.CreateAsync();
        await using var app = new OsmeApp(database.ConnectionString, Repo.Packages);
        var admin = await app.AdministratorAsync();
        var (status, _) = await ApiTests.Send(admin, HttpMethod.Post, "/api/roles",
            new { name = "Reader", permissions = new[] { new { key = "itdesk.ticket.read", scope = "all" } } });
        Assert.Equal(HttpStatusCode.Created, status);
        await database.GiveRoleAsync(await database.AddAccountAsync("reader"), "Reader");
        var browser = app.Browser();
        Assert.Equal(HttpStatusCode.OK, (await OsmeApp.SignInAsync(browser, "reader")).Status);

        var catalog = await SendWithLang(browser, HttpMethod.Get, "/api/docs/itdesk.priority", lang);
        Assert.Equal(HttpStatusCode.NotFound, catalog.Status);
        Assert.Equal(JsonValueKind.Null, catalog.Body.GetProperty("data").ValueKind);
        var values = await SendWithLang(browser, HttpMethod.Get, "/api/docs/itdesk.ticket/fields/priority_id/values", lang);
        Assert.NotEqual(HttpStatusCode.OK, values.Status);
        Assert.Equal(JsonValueKind.Null, values.Body.GetProperty("data").ValueKind);
    }
}
