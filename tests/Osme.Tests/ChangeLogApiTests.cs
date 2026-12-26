// SPDX-License-Identifier: LGPL-3.0-or-later
using System.Net;
using System.Text;
using System.Text.Json;

namespace Osme.Tests;

/// <summary>
/// Who reads the history of a record, who sees the change log of the installation and who
/// exports it (specs/bitacora-de-cambios; change 0-3-1, decisions 6, 7, 8, 15.9 and 15.10).
/// </summary>
public class ChangeLogApiTests
{
    private const string Jobs = "/api/docs/gamma.job";
    private const string Log = "/api/change-log";
    private const string Export = "/api/change-log/export";

    private sealed record Server(TestDatabase Database, OsmeApp App, HttpClient Administrator) : IAsyncDisposable
    {
        public static async Task<Server> StartAsync()
        {
            var database = await TestDatabase.CreateAsync();
            var app = new OsmeApp(database.ConnectionString, Repo.MixedPackages);
            return new Server(database, app, await app.AdministratorAsync());
        }

        public async Task<HttpClient> AccountAsync(string username, params string[] roles)
        {
            var account = await Database.AddAccountAsync(username);
            foreach (var role in roles) await Database.GiveRoleAsync(account, role);
            var browser = App.Browser();
            Assert.Equal(HttpStatusCode.OK, (await OsmeApp.SignInAsync(browser, username)).Status);
            return browser;
        }

        public async Task RoleAsync(string name, params (string Key, string Scope)[] permissions) =>
            Assert.Equal(HttpStatusCode.Created, (await ApiTests.Send(Administrator, HttpMethod.Post, "/api/roles", new
            {
                name, permissions = permissions.Select(p => new { key = p.Key, scope = p.Scope }),
            })).Status);

        public async Task<string> JobAsync(HttpClient browser, string title)
        {
            var created = await ApiTests.Send(browser, HttpMethod.Post, Jobs, new { title });
            Assert.Equal(HttpStatusCode.Created, created.Status);
            return created.Body.GetProperty("data").GetProperty("id").GetString()!;
        }

        public async Task RenameAsync(HttpClient browser, string id, string title, int version) =>
            Assert.Equal(HttpStatusCode.OK, (await ApiTests.Send(browser, HttpMethod.Patch, $"{Jobs}/{id}", new { title, version })).Status);

        public async Task<string> ExportAsync(HttpClient browser, string query = "")
        {
            using var response = await browser.GetAsync(Export + query);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Equal("text/csv; charset=utf-8", response.Content.Headers.ContentType!.ToString());
            Assert.Equal("attachment", response.Content.Headers.ContentDisposition!.DispositionType);
            var bytes = await response.Content.ReadAsByteArrayAsync();
            // The mark a spreadsheet needs to read the accents.
            Assert.Equal(new byte[] { 0xEF, 0xBB, 0xBF }, bytes[..3]);
            return Encoding.UTF8.GetString(bytes[3..]);
        }

        public async ValueTask DisposeAsync()
        {
            await App.DisposeAsync();
            await Database.DisposeAsync();
        }
    }

    private static string Code((HttpStatusCode Status, JsonElement Body) response) =>
        response.Body.GetProperty("error").GetProperty("code").GetString()!;

    private static void AssertRefused((HttpStatusCode Status, JsonElement Body) response, HttpStatusCode status, string code)
    {
        Assert.Equal((status, code), (response.Status, Code(response)));
        Assert.Equal(JsonValueKind.Null, response.Body.GetProperty("data").ValueKind);
    }

    // An installation is born with the four priorities of ItDesk in its log, with no account (change 0-3-2, decision 18).
    private const int FactoryValues = 4;
    private const string FactoryCatalog = "itdesk.priority";

    /// <summary>The entries of the log that are of what was done in the test, not of the values the installation arrives with.</summary>
    private static JsonElement[] Worked(JsonElement entries) =>
        [.. entries.EnumerateArray().Where(e => e.GetProperty("document").GetProperty("key").GetString() != FactoryCatalog)];

    private static string[] Movements(IEnumerable<JsonElement> entries) => [.. entries.Select(Movement)];

    private static string Movement(JsonElement e) =>
        $"{e.GetProperty("action").GetString()} {e.GetProperty("by").GetString()}: " + string.Join("; ", e.GetProperty("changes").EnumerateArray()
            .Select(c => $"{c.GetProperty("label").GetString()} {c.GetProperty("old").GetString()}>{c.GetProperty("new").GetString()}"));

    /// <summary>Each movement as "action by: field old>new; ...".</summary>
    private static string[] Movements(JsonElement entries) =>
        Movements(entries.EnumerateArray());

    [Fact]
    public async Task The_history_of_a_record_brings_each_movement_newest_first_with_who_when_and_what()
    {
        await using var server = await Server.StartAsync();
        var id = await server.JobAsync(server.Administrator, "Paint the door");
        await server.RenameAsync(server.Administrator, id, "Paint the gate", 1);
        await server.JobAsync(server.Administrator, "Another record");

        var history = await ApiTests.Send(server.Administrator, HttpMethod.Get, $"{Jobs}/{id}/history");

        Assert.Equal(HttpStatusCode.OK, history.Status);
        var entries = history.Body.GetProperty("data");
        Assert.Equal(
            ["update Ana Admin: Title Paint the door>Paint the gate", "create Ana Admin: Title >Paint the door"],
            Movements(entries));
        Assert.All(entries.EnumerateArray(), e => Assert.True(e.GetProperty("occurredAt").GetDateTimeOffset() > DateTimeOffset.UtcNow.AddMinutes(-5)));
        // Of whoever made the change, the name and nothing else of the account.
        Assert.DoesNotContain("\"admin\"", entries.GetRawText());
        Assert.All(entries.EnumerateArray(), e => Assert.Equal(
            ["action", "by", "changes", "id", "isInternal", "occurredAt"], e.EnumerateObject().Select(p => p.Name).Order(StringComparer.Ordinal)));
    }

    [Fact]
    public async Task Seeing_a_record_without_the_permission_to_read_its_history_is_forbidden()
    {
        await using var server = await Server.StartAsync();
        var auditor = await server.AccountAsync("auditor", "Auditor");
        var id = await server.JobAsync(server.Administrator, "Paint the door");

        AssertRefused(await ApiTests.Send(auditor, HttpMethod.Get, $"{Jobs}/{id}/history"), HttpStatusCode.Forbidden, "forbidden");
    }

    [Fact]
    public async Task The_history_of_a_record_the_account_cannot_see_is_as_absent_as_one_that_does_not_exist()
    {
        await using var server = await Server.StartAsync();
        await server.RoleAsync("Own historian", ("gamma.job.read", "own"), ("gamma.job.create", "all"), ("gamma.job.history", "all"));
        var historian = await server.AccountAsync("historian", "Own historian");
        var nobody = await server.AccountAsync("nobody");
        var mine = await server.JobAsync(historian, "Mine");
        var theirs = await server.JobAsync(server.Administrator, "Of the administrator");

        Assert.Equal(HttpStatusCode.OK, (await ApiTests.Send(historian, HttpMethod.Get, $"{Jobs}/{mine}/history")).Status);
        var foreign = await ApiTests.Send(historian, HttpMethod.Get, $"{Jobs}/{theirs}/history");
        var missing = await ApiTests.Send(historian, HttpMethod.Get, $"{Jobs}/019a0000-0000-7000-8000-000000000000/history");
        AssertRefused(foreign, HttpStatusCode.NotFound, "not_found");
        Assert.Equal(missing.Body.GetRawText(), foreign.Body.GetRawText());
        AssertRefused(await ApiTests.Send(nobody, HttpMethod.Get, $"{Jobs}/{theirs}/history"), HttpStatusCode.NotFound, "not_found");
        AssertRefused(await ApiTests.Send(historian, HttpMethod.Get, $"{Jobs}/not-an-id/history"), HttpStatusCode.NotFound, "not_found");
    }

    [Fact]
    public async Task The_change_log_view_shows_the_changes_of_every_document_newest_first()
    {
        await using var server = await Server.StartAsync();
        var id = await server.JobAsync(server.Administrator, "Paint the door");
        await server.RenameAsync(server.Administrator, id, "Paint the gate", 1);

        var log = await ApiTests.Send(server.Administrator, HttpMethod.Get, Log);

        Assert.Equal(HttpStatusCode.OK, log.Status);
        var entries = log.Body.GetProperty("data").GetProperty("entries");
        Assert.Equal(
            ["update Ana Admin: Title Paint the door>Paint the gate", "create Ana Admin: Title >Paint the door"], Movements(Worked(entries)));
        // Below them, what the installation was born with: by nobody.
        Assert.Equal(
            ["create : Nombre >Crítica; Tono >Urgente", "create : Nombre >Alta; Tono >Atención", "create : Nombre >Media; Tono >Neutro",
             "create : Nombre >Baja; Tono >Información"],
            Movements(entries.EnumerateArray().Skip(2)));
        Assert.All(Worked(entries), e => Assert.Equal(
            ("gamma.job", "Job", id),
            (e.GetProperty("document").GetProperty("key").GetString(), e.GetProperty("document").GetProperty("label").GetString(),
                e.GetProperty("recordId").GetString())));
        // What the filter offers: every document of the loaded packages.
        Assert.Equal(
            ["gamma.job", "gamma.report", "itdesk.priority", "itdesk.ticket"],
            log.Body.GetProperty("data").GetProperty("documents").EnumerateArray().Select(d => d.GetProperty("key").GetString()));
    }

    [Fact]
    public async Task Whoever_has_the_view_sees_the_changes_of_documents_they_cannot_read()
    {
        await using var server = await Server.StartAsync();
        await server.RoleAsync("Log reader", ("core.change_log", "all"));
        var reader = await server.AccountAsync("reader", "Log reader");
        await server.JobAsync(server.Administrator, "Out of reach");
        Assert.Equal(HttpStatusCode.NotFound, (await ApiTests.Send(reader, HttpMethod.Get, Jobs)).Status);

        var log = await ApiTests.Send(reader, HttpMethod.Get, Log);

        Assert.Equal(["create Ana Admin: Title >Out of reach"], Movements(Worked(log.Body.GetProperty("data").GetProperty("entries"))));
    }

    [Fact]
    public async Task Without_the_view_neither_the_change_log_nor_its_export_are_delivered()
    {
        await using var server = await Server.StartAsync();
        var auditor = await server.AccountAsync("auditor", "Auditor");
        await server.JobAsync(server.Administrator, "Paint the door");

        AssertRefused(await ApiTests.Send(auditor, HttpMethod.Get, Log), HttpStatusCode.Forbidden, "forbidden");
        AssertRefused(await ApiTests.Send(auditor, HttpMethod.Get, Export), HttpStatusCode.Forbidden, "forbidden");
        Assert.Equal(HttpStatusCode.Unauthorized, (await ApiTests.Send(server.App.Browser(), HttpMethod.Get, Log)).Status);
        Assert.Equal(HttpStatusCode.Unauthorized, (await ApiTests.Send(server.App.Browser(), HttpMethod.Get, Export)).Status);
    }

    [Fact]
    public async Task The_view_without_the_permission_to_export_delivers_no_file()
    {
        await using var server = await Server.StartAsync();
        await server.RoleAsync("Log reader", ("core.change_log", "all"));
        var reader = await server.AccountAsync("reader", "Log reader");
        await server.JobAsync(server.Administrator, "Paint the door");

        AssertRefused(await ApiTests.Send(reader, HttpMethod.Get, Export), HttpStatusCode.Forbidden, "forbidden");
    }

    [Fact]
    public async Task The_export_is_a_csv_with_one_row_per_changed_field_that_keeps_the_accents()
    {
        await using var server = await Server.StartAsync();
        var id = await server.JobAsync(server.Administrator, "Revisión del \"servidor\", línea 2");
        await server.RenameAsync(server.Administrator, id, "Año nuevo", 1);

        var csv = await server.ExportAsync(server.Administrator);

        var lines = csv.Split("\r\n", StringSplitOptions.RemoveEmptyEntries);
        // Whoever reads the dates is told in which time zone they are.
        Assert.StartsWith("\"Fecha (", lines[0]);
        Assert.EndsWith(")\",\"Cuenta\",\"Documento\",\"Registro\",\"Acción\",\"Campo\",\"Antes\",\"Después\"", lines[0]);
        // The heading, the two of the test and, of each factory value, its name and its tone.
        Assert.Equal(3 + FactoryValues * 2, lines.Length);
        Assert.EndsWith($",\"Ana Admin\",\"Job\",\"{id}\",\"Edición\",\"Title\",\"Revisión del \"\"servidor\"\", línea 2\",\"Año nuevo\"", lines[1]);
        Assert.EndsWith($",\"Ana Admin\",\"Job\",\"{id}\",\"Alta\",\"Title\",\"\",\"Revisión del \"\"servidor\"\", línea 2\"", lines[2]);
        Assert.Matches("^\"\\d{4}-\\d{2}-\\d{2}T\\d{2}:\\d{2}:\\d{2}(Z|[+-]\\d{2}:\\d{2})\",", lines[1]);
    }

    [Theory]
    [InlineData("=1+1")]
    [InlineData("+52 81")]
    [InlineData("-2")]
    [InlineData("@SUM(A1)")]
    public async Task A_value_that_looks_like_a_formula_is_written_as_text(string title)
    {
        await using var server = await Server.StartAsync();
        await server.JobAsync(server.Administrator, title);

        var csv = await server.ExportAsync(server.Administrator);

        Assert.Contains($",\"'{title}\"\r\n", csv);
        Assert.DoesNotContain($",\"{title}\"", csv);
    }

    // A spreadsheet that splits by semicolons starts a cell after each one, and after a tab or a line break;
    // the quotes at the start of a cell are eaten.
    [Theory]
    [InlineData("printer;=1+1;", "printer;'=1+1;")]
    [InlineData("a;+1;-2;@b", "a;'+1;'-2;'@b")]
    [InlineData("a\t=1+1", "a\t'=1+1")]
    [InlineData("a;\"=1+1\"", "a;\"\"'=1+1\"\"")]
    [InlineData("a\n=1+1", "a\n'=1+1")]
    [InlineData("a\r\n-1", "a\r\n'-1")]
    [InlineData("a; =1+1", "a; '=1+1")]
    [InlineData("a; \"=1+1\"", "a; \"\"'=1+1\"\"")]
    [InlineData("a;\u00a0=1+1", "a;\u00a0'=1+1")]
    [InlineData(" =1+1", " '=1+1")]
    [InlineData("\"=1+1\"", "\"\"'=1+1\"\"")]
    [InlineData(" a = b", " a = b")]
    [InlineData("5-3=2; a - b", "5-3=2; a - b")]
    public void A_value_that_would_be_a_formula_once_split_is_written_as_text(string value, string expected) =>
        Assert.Equal($"\"{expected}\"", Osme.Host.ChangeLogApi.Cell(value));

    [Fact]
    public async Task The_view_shows_the_hundred_newest_and_filters_by_document_and_dates_and_the_export_brings_everything_that_matches()
    {
        await using var server = await Server.StartAsync();
        var job = await server.JobAsync(server.Administrator, "A job");
        Assert.Equal(HttpStatusCode.Created, (await ApiTests.Send(server.Administrator, HttpMethod.Post, "/api/docs/gamma.report", new { title = "A report" })).Status);
        // 150 more changes of reports, a year ago.
        await server.Database.ScalarAsync<object>("""
            INSERT INTO core.change_log (id, occurred_at, document_key, record_id, action, changes)
            SELECT gen_random_uuid(), now() - interval '1 year', 'gamma.report', gen_random_uuid(), 'update', '[{"field":"title","old":"a","new":"b"}]'
            FROM generate_series(1, 150)
            """);

        static int Count((HttpStatusCode Status, JsonElement Body) log) => log.Body.GetProperty("data").GetProperty("entries").GetArrayLength();
        var recent = Uri.EscapeDataString(DateTimeOffset.UtcNow.AddDays(-1).ToString("O"));
        var tomorrow = Uri.EscapeDataString(DateTimeOffset.UtcNow.AddDays(1).ToString("O"));
        var old = Uri.EscapeDataString(DateTimeOffset.UtcNow.AddDays(-30).ToString("O"));

        Assert.Equal(100, Count(await ApiTests.Send(server.Administrator, HttpMethod.Get, Log)));
        Assert.Equal(100, Count(await ApiTests.Send(server.Administrator, HttpMethod.Get, $"{Log}?document=gamma.report")));
        Assert.Equal(1, Count(await ApiTests.Send(server.Administrator, HttpMethod.Get, $"{Log}?document=gamma.job")));
        Assert.Equal(2 + FactoryValues, Count(await ApiTests.Send(server.Administrator, HttpMethod.Get, $"{Log}?from={recent}&to={tomorrow}")));
        Assert.Equal(1, Count(await ApiTests.Send(server.Administrator, HttpMethod.Get, $"{Log}?document=gamma.report&from={recent}")));
        Assert.Equal(100, Count(await ApiTests.Send(server.Administrator, HttpMethod.Get, $"{Log}?to={old}")));
        Assert.Equal(0, Count(await ApiTests.Send(server.Administrator, HttpMethod.Get, $"{Log}?document=nothing.here")));

        static int Rows(string csv) => csv.Split("\r\n", StringSplitOptions.RemoveEmptyEntries).Length - 1;
        var reports = await server.ExportAsync(server.Administrator, "?document=gamma.report");
        Assert.Equal(151, Rows(reports));
        Assert.DoesNotContain(job, reports);
        Assert.Equal(150, Rows(await server.ExportAsync(server.Administrator, $"?document=gamma.report&to={old}")));
        Assert.Equal(152 + FactoryValues * 2, Rows(await server.ExportAsync(server.Administrator)));
    }

    [Theory]
    [InlineData("?from=yesterday")]
    [InlineData("?to=31/12/2026")]
    public async Task A_date_that_is_not_one_is_refused_naming_the_filter(string query)
    {
        await using var server = await Server.StartAsync();

        foreach (var url in new[] { Log + query, Export + query })
        {
            var refused = await ApiTests.Send(server.Administrator, HttpMethod.Get, url);
            AssertRefused(refused, HttpStatusCode.UnprocessableEntity, "validation");
        }
    }

    [Theory]
    [InlineData("PATCH", Log)]
    [InlineData("DELETE", Log)]
    [InlineData("PUT", Log)]
    [InlineData("POST", Log)]
    [InlineData("DELETE", Log + "/019a0000-0000-7000-8000-000000000000")]
    [InlineData("DELETE", Jobs + "/019a0000-0000-7000-8000-000000000000/history")]
    public async Task The_api_offers_nothing_that_changes_or_deletes_the_change_log(string method, string url)
    {
        await using var server = await Server.StartAsync();
        await server.JobAsync(server.Administrator, "Paint the door");

        var answer = await ApiTests.Send(server.Administrator, new HttpMethod(method), url, new { changes = "[]" });

        Assert.True(answer.Status is HttpStatusCode.NotFound or HttpStatusCode.MethodNotAllowed, answer.Status.ToString());
        Assert.Equal(1L + FactoryValues, await server.Database.ScalarAsync<long>("SELECT count(*) FROM core.change_log"));
    }
}
