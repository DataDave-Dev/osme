// SPDX-License-Identifier: LGPL-3.0-or-later
using System.IO.Compression;
using System.Net;
using System.Text;
using System.Xml.Linq;

namespace Osme.Tests;

/// <summary>
/// The change log as a formatted spreadsheet, next to the plain CSV (specs/bitacora-de-cambios;
/// change 0-3-1, decision 17): a real .xlsx with the brand of where it is exported from, written
/// with what .NET brings.
/// </summary>
public class ChangeLogXlsxTests
{
    private const string Jobs = "/api/docs/gamma.job";
    private const string Export = "/api/change-log/export.xlsx";
    private static readonly XNamespace Sheet = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";

    private sealed record Book(Dictionary<string, byte[]> Parts)
    {
        public XDocument Xml(string part) => XDocument.Parse(Encoding.UTF8.GetString(Parts[part]));

        /// <summary>The rows of the sheet as the texts of their cells; a number goes as it is written.</summary>
        public List<string[]> Rows() =>
            [.. Xml("xl/worksheets/sheet1.xml").Descendants(Sheet + "row")
                .Select(row => row.Elements(Sheet + "c").Select(c => (string?)c.Descendants(Sheet + "t").FirstOrDefault() ?? (string?)c.Element(Sheet + "v") ?? "").ToArray())];
    }

    private static async Task<(TestDatabase, OsmeApp, HttpClient)> StartAsync()
    {
        var database = await TestDatabase.CreateAsync();
        var app = new OsmeApp(database.ConnectionString, Repo.MixedPackages);
        return (database, app, await app.AdministratorAsync());
    }

    private static async Task<string> JobAsync(HttpClient browser, string title)
    {
        var created = await ApiTests.Send(browser, HttpMethod.Post, Jobs, new { title });
        Assert.Equal(HttpStatusCode.Created, created.Status);
        return created.Body.GetProperty("data").GetProperty("id").GetString()!;
    }

    private static async Task<Book> DownloadAsync(HttpClient browser, string query = "")
    {
        using var response = await browser.GetAsync(Export + query);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", response.Content.Headers.ContentType!.ToString());
        Assert.Equal("attachment", response.Content.Headers.ContentDisposition!.DispositionType);
        Assert.EndsWith(".xlsx", response.Content.Headers.ContentDisposition.FileNameStar ?? response.Content.Headers.ContentDisposition.FileName!.Trim('"'));

        var parts = new Dictionary<string, byte[]>();
        using var zip = new ZipArchive(new MemoryStream(await response.Content.ReadAsByteArrayAsync()), ZipArchiveMode.Read);
        foreach (var entry in zip.Entries)
        {
            using var content = new MemoryStream();
            await using (var stream = entry.Open()) await stream.CopyToAsync(content);
            parts[entry.FullName] = content.ToArray();
        }
        return new Book(parts);
    }

    [Fact]
    public async Task The_export_is_a_workbook_a_spreadsheet_opens_with_its_parts_in_place()
    {
        var (database, app, administrator) = await StartAsync();
        await using var _ = database; await using var __ = app;
        await JobAsync(administrator, "Paint the door");

        var book = await DownloadAsync(administrator);

        Assert.Superset(
            new HashSet<string>
            {
                "[Content_Types].xml", "_rels/.rels", "xl/workbook.xml", "xl/_rels/workbook.xml.rels", "xl/styles.xml",
                "xl/worksheets/sheet1.xml", "xl/worksheets/_rels/sheet1.xml.rels", "xl/drawings/drawing1.xml",
                "xl/drawings/_rels/drawing1.xml.rels", "xl/media/logo.png",
            },
            book.Parts.Keys.ToHashSet());
        // Every part that is XML is well formed, and the logo is a PNG image.
        foreach (var part in book.Parts.Keys.Where(name => name.EndsWith(".xml") || name.EndsWith(".rels"))) book.Xml(part);
        Assert.Equal(new byte[] { 0x89, 0x50, 0x4E, 0x47 }, book.Parts["xl/media/logo.png"][..4]);
    }

    [Fact]
    public async Task The_sheet_has_a_title_what_was_filtered_the_headers_and_one_row_per_changed_field_newest_first()
    {
        var (database, app, administrator) = await StartAsync();
        await using var _ = database; await using var __ = app;
        var id = await JobAsync(administrator, "Revisión del <servidor> & \"línea\" 2");
        Assert.Equal(HttpStatusCode.OK, (await ApiTests.Send(administrator, HttpMethod.Patch, $"{Jobs}/{id}", new { title = "Año nuevo", version = 1 })).Status);

        var rows = (await DownloadAsync(administrator, "?document=gamma.job")).Rows();

        Assert.Equal("Bitácora de cambios", rows[0].First(text => text.Length > 0));
        Assert.Contains(rows.Take(4), row => row.Any(text => text.Contains("Job")));
        var header = rows.FindIndex(row => row.Contains("Campo"));
        Assert.StartsWith("Fecha (", rows[header][0]);
        Assert.Equal(["Cuenta", "Documento", "Registro", "Acción", "Campo", "Antes", "Después"], rows[header][1..]);
        Assert.Equal(["Ana Admin", "Job", id, "Edición", "Title", "Revisión del <servidor> & \"línea\" 2", "Año nuevo"], rows[header + 1][1..]);
        Assert.Equal(["Ana Admin", "Job", id, "Alta", "Title", "", "Revisión del <servidor> & \"línea\" 2"], rows[header + 2][1..]);
        Assert.Equal(header + 3, rows.Count);
        // The date is a real date of the spreadsheet: a number of days, not a text.
        Assert.InRange(double.Parse(rows[header + 1][0], System.Globalization.CultureInfo.InvariantCulture), 40_000, 80_000);
    }

    [Theory]
    [InlineData("=1+1")]
    [InlineData("+52 81")]
    [InlineData("-2")]
    [InlineData("@SUM(A1)")]
    public async Task A_value_that_looks_like_a_formula_is_a_text_cell_never_a_formula(string title)
    {
        var (database, app, administrator) = await StartAsync();
        await using var _ = database; await using var __ = app;
        await JobAsync(administrator, title);

        var book = await DownloadAsync(administrator);

        var sheet = book.Xml("xl/worksheets/sheet1.xml");
        Assert.Empty(sheet.Descendants(Sheet + "f"));
        var cell = sheet.Descendants(Sheet + "c").Single(c => (string?)c.Descendants(Sheet + "t").FirstOrDefault() == title);
        Assert.Equal("inlineStr", (string?)cell.Attribute("t"));
    }

    [Fact]
    public async Task The_workbook_brings_everything_that_matches_the_filters_with_no_cap()
    {
        var (database, app, administrator) = await StartAsync();
        await using var _ = database; await using var __ = app;
        var job = await JobAsync(administrator, "A job");
        await database.ScalarAsync<object>("""
            INSERT INTO core.change_log (id, occurred_at, document_key, record_id, action, changes)
            SELECT gen_random_uuid(), now() - interval '1 year', 'gamma.report', gen_random_uuid(), 'update', '[{"field":"title","old":"a","new":"b"}]'
            FROM generate_series(1, 250)
            """);

        var reports = (await DownloadAsync(administrator, "?document=gamma.report")).Rows();
        var everything = (await DownloadAsync(administrator)).Rows();

        static int DataRows(List<string[]> rows) => rows.Count - rows.FindIndex(row => row.Contains("Campo")) - 1;
        Assert.Equal(250, DataRows(reports));
        Assert.DoesNotContain(reports, row => row.Contains(job));
        // The job, and the name and the tone of each of the four priorities the installation is born with.
        Assert.Equal(251 + 8, DataRows(everything));
    }

    [Fact]
    public async Task Without_the_permission_to_export_there_is_no_workbook()
    {
        var (database, app, administrator) = await StartAsync();
        await using var _ = database; await using var __ = app;
        Assert.Equal(HttpStatusCode.Created, (await ApiTests.Send(administrator, HttpMethod.Post, "/api/roles", new
        {
            name = "Log reader", permissions = new[] { new { key = "core.change_log", scope = "all" } },
        })).Status);
        var account = await database.AddAccountAsync("reader");
        await database.GiveRoleAsync(account, "Log reader");
        var reader = app.Browser();
        await OsmeApp.SignInAsync(reader, "reader");
        var nobody = await database.AddAccountAsync("nobody");
        var without = app.Browser();
        await OsmeApp.SignInAsync(without, "nobody");

        Assert.Equal(HttpStatusCode.Forbidden, (await ApiTests.Send(reader, HttpMethod.Get, Export)).Status);
        Assert.Equal(HttpStatusCode.Forbidden, (await ApiTests.Send(without, HttpMethod.Get, Export)).Status);
        Assert.Equal(HttpStatusCode.Unauthorized, (await ApiTests.Send(app.Browser(), HttpMethod.Get, Export)).Status);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await ApiTests.Send(administrator, HttpMethod.Get, Export + "?from=yesterday")).Status);
    }
}
