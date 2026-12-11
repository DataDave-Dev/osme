// SPDX-License-Identifier: LGPL-3.0-or-later
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace Osme.Tests;

public sealed class CatalogTranslationTests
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
        var (patchStatus, _) = await SendWithLang(admin, HttpMethod.Patch, $"/api/docs/itdesk.priority/{lowId}", "en",
            new { name = "Low", tone = "success", version = lowVersion });
        Assert.Equal(HttpStatusCode.OK, patchStatus);

        var (_, detEsAfterTone) = await SendWithLang(admin, HttpMethod.Get, $"/api/docs/itdesk.priority/{lowId}", "es");
        Assert.Equal("Baja", detEsAfterTone.GetProperty("data").GetProperty("name").GetString());

        // 6. Creating another value with English factory name "High" (still unrenamed) is rejected with name_taken
        var (dupStatus, dupBody) = await SendWithLang(admin, HttpMethod.Post, "/api/docs/itdesk.priority", "en",
            new { name = "High", tone = "neutral" });
        Assert.Equal(HttpStatusCode.UnprocessableEntity, dupStatus);
        Assert.Equal("name_taken", dupBody.GetProperty("error").GetProperty("fields")[0].GetProperty("code").GetString());

        // 7. Renaming Low to a custom name marks is_renamed = true and shows custom name in both languages
        var (renStatus, _) = await SendWithLang(admin, HttpMethod.Patch, $"/api/docs/itdesk.priority/{lowId}", "en",
            new { name = "Urgentísimo", tone = "success", version = lowVersion + 1 });
        Assert.Equal(HttpStatusCode.OK, renStatus);

        var (_, detEnCustom) = await SendWithLang(admin, HttpMethod.Get, $"/api/docs/itdesk.priority/{lowId}", "en");
        Assert.Equal("Urgentísimo", detEnCustom.GetProperty("data").GetProperty("name").GetString());
        var (_, detEsCustom) = await SendWithLang(admin, HttpMethod.Get, $"/api/docs/itdesk.priority/{lowId}", "es");
        Assert.Equal("Urgentísimo", detEsCustom.GetProperty("data").GetProperty("name").GetString());
    }
}
