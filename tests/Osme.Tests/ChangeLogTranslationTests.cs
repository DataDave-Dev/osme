// SPDX-License-Identifier: LGPL-3.0-or-later
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace Osme.Tests;

public sealed class ChangeLogTranslationTests
{
    [Fact]
    public async Task History_change_log_and_exports_are_translated_and_use_requested_timezone()
    {
        await using var database = await TestDatabase.CreateAsync();
        await using var app = new OsmeApp(database.ConnectionString, Repo.Packages);
        var admin = await app.AdministratorAsync();

        // Create a ticket
        using var createRes = await admin.PostAsJsonAsync("/api/docs/itdesk.ticket", new { title = "Printer broken" });
        Assert.Equal(HttpStatusCode.Created, createRes.StatusCode);
        var ticketId = (await createRes.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("data").GetProperty("id").GetString()!;

        // 1. History in English
        using var histReq = new HttpRequestMessage(HttpMethod.Get, $"/api/docs/itdesk.ticket/{ticketId}/history");
        histReq.Headers.AcceptLanguage.ParseAdd("en");
        using var histRes = await admin.SendAsync(histReq);
        Assert.Equal(HttpStatusCode.OK, histRes.StatusCode);
        var histData = (await histRes.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("data");
        var changes = histData[0].GetProperty("changes").EnumerateArray().ToDictionary(c => c.GetProperty("field").GetString()!);
        Assert.Equal("Title", changes["title"].GetProperty("label").GetString());
        Assert.Equal("Priority", changes["priority_id"].GetProperty("label").GetString());
        Assert.Equal("Medium", changes["priority_id"].GetProperty("new").GetString());
        Assert.Equal("Status", changes["status"].GetProperty("label").GetString());
        Assert.Equal("Open", changes["status"].GetProperty("new").GetString());

        // 2. Change log in English
        using var logReq = new HttpRequestMessage(HttpMethod.Get, "/api/change-log");
        logReq.Headers.AcceptLanguage.ParseAdd("en");
        using var logRes = await admin.SendAsync(logReq);
        Assert.Equal(HttpStatusCode.OK, logRes.StatusCode);
        var logData = (await logRes.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("data");
        Assert.Contains(logData.GetProperty("documents").EnumerateArray(), d => d.GetProperty("key").GetString() == "itdesk.priority" && d.GetProperty("label").GetString() == "Priority");

        // 3. CSV export in English with valid timezone
        using var csvRes = await admin.GetAsync("/api/change-log/export?lang=en&tz=America/Mexico_City");
        Assert.Equal(HttpStatusCode.OK, csvRes.StatusCode);
        var fileName = csvRes.Content.Headers.ContentDisposition?.FileNameStar ?? csvRes.Content.Headers.ContentDisposition?.FileName;
        Assert.StartsWith("change-log-", fileName?.Trim('"'));
        var csv = await csvRes.Content.ReadAsStringAsync();
        Assert.Contains("\"Date\",\"Account\",\"Document\",\"Record\",\"Action\",\"Field\",\"Before\",\"After\"", csv);
        Assert.Contains(",\"Create\",", csv);

        // 4. CSV export with invalid timezone falls back without error
        using var csvBadTz = await admin.GetAsync("/api/change-log/export?lang=es&tz=Invalid/Zone");
        Assert.Equal(HttpStatusCode.OK, csvBadTz.StatusCode);
        var csvEs = await csvBadTz.Content.ReadAsStringAsync();
        Assert.Contains("\"Fecha\",\"Cuenta\",\"Documento\",\"Registro\",\"Acción\",\"Campo\",\"Antes\",\"Después\"", csvEs);

        // 5. XLSX export in English
        using var xlsxRes = await admin.GetAsync("/api/change-log/export.xlsx?lang=en&tz=America/Mexico_City");
        Assert.Equal(HttpStatusCode.OK, xlsxRes.StatusCode);
        var xlsxName = xlsxRes.Content.Headers.ContentDisposition?.FileNameStar ?? xlsxRes.Content.Headers.ContentDisposition?.FileName;
        Assert.StartsWith("change-log-", xlsxName?.Trim('"'));
    }
}
