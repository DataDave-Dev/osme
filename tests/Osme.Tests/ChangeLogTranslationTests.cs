// SPDX-License-Identifier: LGPL-3.0-or-later
using System.IO.Compression;
using System.Net;
using System.Text.Json;
using System.Xml.Linq;

namespace Osme.Tests;

/// <summary>The history, the change log and its exports in the language and the time zone asked for (specs/bitacora-de-cambios).</summary>
public sealed class ChangeLogTranslationTests
{
    /// <summary>A server with one ticket raised, at the turn of a day in Mexico City (UTC-6 all year).</summary>
    private sealed record Server(TestDatabase Database, OsmeApp App, HttpClient Admin, string Ticket) : IAsyncDisposable
    {
        public static async Task<Server> StartAsync()
        {
            var database = await TestDatabase.CreateAsync();
            var app = new OsmeApp(database.ConnectionString, Repo.Packages);
            app.Clock.Now = new DateTimeOffset(DateTimeOffset.UtcNow.Year + 1, 7, 2, 3, 30, 0, TimeSpan.Zero);
            var admin = await app.AdministratorAsync();
            var (status, body) = await ApiTests.Send(admin, HttpMethod.Post, "/api/docs/itdesk.ticket", new { title = "Impresora sin tóner" });
            Assert.Equal(HttpStatusCode.Created, status);
            return new Server(database, app, admin, body.GetProperty("data").GetProperty("id").GetString()!);
        }

        /// <summary>The day before the one of UTC, in Mexico City.</summary>
        public string LocalDay => $"{App.Clock.Now.Year}-07-01";

        public async Task<(string Name, byte[] Bytes)> DownloadAsync(string file, string query)
        {
            using var response = await Admin.GetAsync($"/api/change-log/{file}?{query}");
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var disposition = response.Content.Headers.ContentDisposition!;
            return ((disposition.FileNameStar ?? disposition.FileName!).Trim('"'), await response.Content.ReadAsByteArrayAsync());
        }

        public async Task<(string Name, string[] Lines)> CsvAsync(string query)
        {
            var (name, bytes) = await DownloadAsync("export", query);
            return (name, System.Text.Encoding.UTF8.GetString(bytes).TrimStart('\uFEFF').Split("\r\n", StringSplitOptions.RemoveEmptyEntries));
        }

        /// <summary>The rows of the sheet as the texts of their cells; a date goes as the number of days it is stored as.</summary>
        public async Task<(string Name, List<string[]> Rows)> WorkbookAsync(string query)
        {
            var (name, bytes) = await DownloadAsync("export.xlsx", query);
            using var zip = new ZipArchive(new MemoryStream(bytes), ZipArchiveMode.Read);
            await using var part = zip.GetEntry("xl/worksheets/sheet1.xml")!.Open();
            XNamespace ns = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
            var sheet = await XDocument.LoadAsync(part, LoadOptions.None, default);
            return (name, [.. sheet.Descendants(ns + "row").Select(row => row.Elements(ns + "c")
                .Select(c => (string?)c.Descendants(ns + "t").FirstOrDefault() ?? (string?)c.Element(ns + "v") ?? "").ToArray())]);
        }

        public async ValueTask DisposeAsync()
        {
            await App.DisposeAsync();
            await Database.DisposeAsync();
        }
    }

    private const string Mexico = "tz=America/Mexico_City";

    private static Dictionary<string, (string? Label, string? New)> Changes(JsonElement entry) =>
        entry.GetProperty("changes").EnumerateArray().ToDictionary(
            c => c.GetProperty("field").GetString()!, c => (c.GetProperty("label").GetString(), c.GetProperty("new").GetString()));

    private static void AssertInEnglish(JsonElement entry)
    {
        var changes = Changes(entry);
        // What a person wrote stays as it was written.
        Assert.Equal(("Title", "Impresora sin tóner"), changes["title"]);
        Assert.Equal(("Priority", "Medium"), changes["priority_id"]);
        Assert.Equal(("Status", "Open"), changes["status"]);
    }

    [Fact]
    public async Task The_history_of_a_record_is_told_in_the_requested_language()
    {
        await using var server = await Server.StartAsync();

        var (status, body) = await ApiTests.Send(server.Admin, HttpMethod.Get, $"/api/docs/itdesk.ticket/{server.Ticket}/history", lang: "en");

        Assert.Equal(HttpStatusCode.OK, status);
        AssertInEnglish(body.GetProperty("data")[0]);
    }

    [Fact]
    public async Task The_change_log_is_told_in_the_requested_language()
    {
        await using var server = await Server.StartAsync();

        var (status, body) = await ApiTests.Send(server.Admin, HttpMethod.Get, "/api/change-log", lang: "en");

        Assert.Equal(HttpStatusCode.OK, status);
        var data = body.GetProperty("data");
        Assert.Equal(["Priority", "Ticket"], data.GetProperty("documents").EnumerateArray().Select(d => d.GetProperty("label").GetString()));
        var raised = data.GetProperty("entries").EnumerateArray().Single(e => e.GetProperty("recordId").GetString() == server.Ticket);
        Assert.Equal("Ticket", raised.GetProperty("document").GetProperty("label").GetString());
        AssertInEnglish(raised);
    }

    [Fact]
    public async Task The_name_of_a_factory_value_is_told_in_the_requested_language_until_the_customer_renames_it()
    {
        await using var server = await Server.StartAsync();
        var high = await server.Database.ScalarAsync<Guid>("SELECT id FROM itdesk.priority WHERE origin = 'itdesk.priority.high'");
        var renamed = await ApiTests.Send(server.Admin, HttpMethod.Patch, $"/api/docs/itdesk.priority/{high}", new { name = "Para hoy", version = 1 });
        Assert.Equal(HttpStatusCode.OK, renamed.Status);

        async Task<(string? Old, string? New)[]> NamesAsync(string lang)
        {
            var (_, body) = await ApiTests.Send(server.Admin, HttpMethod.Get, "/api/change-log?document=itdesk.priority", lang: lang);
            return [.. body.GetProperty("data").GetProperty("entries").EnumerateArray()
                .SelectMany(e => e.GetProperty("changes").EnumerateArray()).Where(c => c.GetProperty("field").GetString() == "name")
                .Select(c => (c.GetProperty("old").GetString(), c.GetProperty("new").GetString()))
                .OrderBy(name => name.Item2, StringComparer.Ordinal)];
        }

        // The one the customer renamed is told as it was stored, before and after, the same in every language.
        Assert.Equal([(null, "Alta"), (null, "Critical"), (null, "Low"), (null, "Medium"), ("Alta", "Para hoy")], await NamesAsync("en"));
        Assert.Equal([(null, "Alta"), (null, "Baja"), (null, "Crítica"), (null, "Media"), ("Alta", "Para hoy")], await NamesAsync("es"));
        Assert.Contains((await server.CsvAsync($"lang=en&{Mexico}")).Lines, line => line.EndsWith(",\"Create\",\"Name\",\"\",\"Critical\""));
    }

    [Fact]
    public async Task The_csv_comes_in_the_language_and_the_time_zone_asked_for()
    {
        await using var server = await Server.StartAsync();

        var (name, lines) = await server.CsvAsync($"lang=en&{Mexico}&document=itdesk.ticket");

        Assert.Equal($"change-log-{server.LocalDay}.csv", name);
        Assert.Equal("\"Date (America/Mexico_City)\",\"Account\",\"Document\",\"Record\",\"Action\",\"Field\",\"Before\",\"After\"", lines[0]);
        Assert.All(lines[1..], line => Assert.StartsWith($"\"{server.LocalDay}T21:30:00-06:00\",\"Ana Admin\",\"Ticket\",\"{server.Ticket}\",\"Create\",", line));
        Assert.Contains(lines, line => line.EndsWith(",\"Title\",\"\",\"Impresora sin tóner\""));
        Assert.Contains(lines, line => line.EndsWith(",\"Priority\",\"\",\"Medium\""));

        var (spanish, inSpanish) = await server.CsvAsync($"lang=es&{Mexico}&document=itdesk.ticket");
        Assert.Equal($"bitacora-{server.LocalDay}.csv", spanish);
        Assert.StartsWith("\"Fecha (America/Mexico_City)\",\"Cuenta\",\"Documento\",\"Registro\",\"Acción\",\"Campo\",\"Antes\",\"Después\"", inSpanish[0]);
    }

    [Fact]
    public async Task The_workbook_comes_in_the_language_and_the_time_zone_asked_for()
    {
        await using var server = await Server.StartAsync();
        var since = Uri.EscapeDataString(server.App.Clock.Now.AddHours(-1).ToString("O"));

        var (name, rows) = await server.WorkbookAsync($"lang=en&{Mexico}&document=itdesk.ticket&from={since}");

        Assert.Equal($"change-log-{server.LocalDay}.xlsx", name);
        var texts = rows.SelectMany(row => row).ToList();
        Assert.Contains("Change log", texts);
        Assert.Contains($"Document: Ticket, from {server.LocalDay} 20:30", texts);
        Assert.Contains($"Generated: {server.LocalDay} 21:30 (America/Mexico_City)", texts);
        var header = rows.FindIndex(row => row.Contains("Field"));
        Assert.Equal(["Date (America/Mexico_City)", "Account", "Document", "Record", "Action", "Field", "Before", "After"], rows[header]);
        Assert.All(rows[(header + 1)..], row =>
        {
            Assert.Equal("Create", row[4]);
            var at = DateTime.FromOADate(double.Parse(row[0], System.Globalization.CultureInfo.InvariantCulture));
            Assert.Equal($"{server.LocalDay} 21:30", at.ToString("yyyy-MM-dd HH:mm"));
        });
    }

    [Theory]
    [InlineData("Invalid/Zone")]
    [InlineData("")]
    [InlineData("America//Mexico_City")]
    [InlineData("../../etc/passwd")]
    [InlineData("Central Standard Time (Mexico)")]
    [InlineData("UTC-11")]
    [InlineData("UTC+12")]
    [InlineData("posixrules")]
    [InlineData("localtime")]
    [InlineData("posix/America/Tijuana")]
    [InlineData("right/America/Tijuana")]
    public async Task A_time_zone_nobody_knows_is_the_one_of_the_server(string zone)
    {
        await using var server = await Server.StartAsync();

        var (_, lines) = await server.CsvAsync($"lang=es&document=itdesk.ticket&tz={Uri.EscapeDataString(zone)}");

        var local = TimeZoneInfo.ConvertTime(server.App.Clock.Now, TimeZoneInfo.Local);
        Assert.StartsWith($"\"{local:yyyy-MM-dd'T'HH:mm:sszzz}\",", lines[1]);
        // By its name, which holds the whole year, and not by the difference it has today.
        if (TimeZoneInfo.Local.HasIanaId) Assert.StartsWith($"\"Fecha ({TimeZoneInfo.Local.Id})\",", lines[0]);
    }

    [Fact]
    public async Task The_size_of_a_file_is_written_as_the_language_does()
    {
        await using var server = await Server.StartAsync();
        await server.Database.ScalarAsync<object>($$"""
            INSERT INTO core.change_log (id, occurred_at, document_key, record_id, action, changes)
            VALUES (gen_random_uuid(), now(), 'itdesk.ticket', '{{server.Ticket}}', 'attach', '[{"field":"attachment","old":null,"new":"foto.png","size":1587}]')
            """);

        async Task<string?> ToldAsync(string lang) =>
            (await ApiTests.Send(server.Admin, HttpMethod.Get, $"/api/docs/itdesk.ticket/{server.Ticket}/history", lang: lang)).Body.GetProperty("data")
                .EnumerateArray().Where(e => e.GetProperty("action").GetString() == "attach").Select(e => e.GetProperty("changes")[0].GetProperty("new").GetString()).Single();

        Assert.Equal("foto.png (1,5 KB)", await ToldAsync("es"));
        Assert.Equal("foto.png (1.5 KB)", await ToldAsync("en"));
    }
}
