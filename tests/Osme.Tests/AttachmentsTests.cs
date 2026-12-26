// SPDX-License-Identifier: LGPL-3.0-or-later
using System.IO.Compression;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Osme.Tests;

/// <summary>
/// Files attached to a record or to a comment, kept by the core for any document that says it
/// takes them (specs/adjuntos; change 0-3-3, decisions 3, 8, 10 to 13, 17, 18 and 21). talk
/// brings the case, which takes comments and attachments; folder takes only attachments and memo
/// only comments.
/// </summary>
public class AttachmentsTests
{
    private const string Cases = "/api/docs/talk.case";
    private const string Folders = "/api/docs/talk.folder";
    private const string Memos = "/api/docs/talk.memo";
    private const int MaxFileBytes = 10 * 1024 * 1024;

    internal sealed record Server(TestDatabase Database, OsmeApp App, HttpClient Administrator) : IAsyncDisposable
    {
        public static async Task<Server> StartAsync()
        {
            var database = await TestDatabase.CreateAsync();
            var app = new OsmeApp(database.ConnectionString, Repo.TalkPackages);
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

        /// <summary>The files the server keeps on disk, temporary ones included.</summary>
        public string[] FilesOnDisk()
        {
            var folder = Path.Combine(App.DataPath, "attachments");
            return Directory.Exists(folder) ? Directory.GetFiles(folder, "*", SearchOption.AllDirectories) : [];
        }

        public Task<long> StoredAsync() => Database.ScalarAsync<long>("SELECT count(*) FROM core.attachment");

        public async ValueTask DisposeAsync()
        {
            await App.DisposeAsync();
            await Database.DisposeAsync();
        }
    }

    // ---- Contents of each allowed kind ----

    internal static byte[] Padded(byte[] start, int size = 64)
    {
        var bytes = new byte[Math.Max(size, start.Length)];
        Array.Fill(bytes, (byte)'x');
        start.CopyTo(bytes, 0);
        return bytes;
    }

    internal static readonly byte[] Png = Padded([0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]);
    private static readonly byte[] Jpg = Padded([0xFF, 0xD8, 0xFF, 0xE0]);
    private static readonly byte[] Gif = Padded("GIF89a"u8.ToArray());
    private static readonly byte[] Webp = Padded([.. "RIFF"u8, 0x24, 0, 0, 0, .. "WEBP"u8]);
    private static readonly byte[] Pdf = Padded("%PDF-1.7\n"u8.ToArray());
    private static readonly byte[] Text = Encoding.UTF8.GetBytes("línea uno\nlínea dos\n");
    private static readonly byte[] Executable = Padded([0x4D, 0x5A, 0x90, 0x00]);

    private static byte[] Zip(params string[] entries)
    {
        using var stream = new MemoryStream();
        using (var archive = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true))
            foreach (var entry in entries)
            {
                using var writer = new StreamWriter(archive.CreateEntry(entry).Open());
                writer.Write("content of " + entry);
            }
        return stream.ToArray();
    }

    private static readonly byte[] PlainZip = Zip("notes.txt");
    private static readonly byte[] Docx = Zip("[Content_Types].xml", "word/document.xml");
    private static readonly byte[] Xlsx = Zip("[Content_Types].xml", "xl/workbook.xml");

    // ---- What the tests do through the API ----

    internal static async Task<string> CreateAsync(HttpClient browser, string document = Cases)
    {
        var created = await ApiTests.Send(browser, HttpMethod.Post, document, new { title = "A record" });
        Assert.True(created.Status == HttpStatusCode.Created, created.Body.GetRawText());
        return created.Body.GetProperty("data").GetProperty("id").GetString()!;
    }

    internal static async Task<(HttpStatusCode Status, JsonElement Body)> UploadAsync(
        HttpClient browser, string id, string name, byte[] content, bool pending = false, string document = Cases)
    {
        using var form = new MultipartFormDataContent();
        var file = new ByteArrayContent(content);
        file.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
        if (name.Contains('"'))
        {
            // The form of .NET refuses to write a quote in a name: it goes in the extended parameter, which takes any.
            file.Headers.ContentDisposition = new ContentDispositionHeaderValue("form-data") { Name = "\"file\"", FileNameStar = name };
            form.Add(file);
        }
        else form.Add(file, "file", name);
        using var response = await browser.PostAsync($"{document}/{id}/attachments{(pending ? "?pending=true" : "")}", form);
        return (response.StatusCode, await response.Content.ReadFromJsonAsync<JsonElement>());
    }

    internal static async Task<string> UploadedAsync(HttpClient browser, string id, string name, byte[] content, bool pending = false, string document = Cases)
    {
        var uploaded = await UploadAsync(browser, id, name, content, pending, document);
        Assert.True(uploaded.Status == HttpStatusCode.Created, uploaded.Body.GetRawText());
        return uploaded.Body.GetProperty("data").GetProperty("id").GetString()!;
    }

    internal static async Task<JsonElement[]> ListedAsync(HttpClient browser, string id, string document = Cases)
    {
        var listed = await ApiTests.Send(browser, HttpMethod.Get, $"{document}/{id}/attachments");
        Assert.True(listed.Status == HttpStatusCode.OK, listed.Body.GetRawText());
        return [.. listed.Body.GetProperty("data").EnumerateArray()];
    }

    private static Task<HttpResponseMessage> DownloadAsync(HttpClient browser, string id, string attachment, string document = Cases) =>
        browser.GetAsync($"{document}/{id}/attachments/{attachment}");

    internal static Task<(HttpStatusCode Status, JsonElement Body)> RemoveAsync(HttpClient browser, string id, string attachment) =>
        ApiTests.Send(browser, HttpMethod.Delete, $"{Cases}/{id}/attachments/{attachment}");

    internal static Task<(HttpStatusCode Status, JsonElement Body)> PublishAsync(
        HttpClient browser, string id, string? text, string[] attachments, bool isInternal = false, string document = Cases) =>
        ApiTests.Send(browser, HttpMethod.Post, $"{document}/{id}/comments", new { body = text, @internal = isInternal, attachments });

    internal static async Task<JsonElement> PublishedAsync(HttpClient browser, string id, string? text, string[] attachments, bool isInternal = false)
    {
        var published = await PublishAsync(browser, id, text, attachments, isInternal);
        Assert.True(published.Status == HttpStatusCode.Created, published.Body.GetRawText());
        return published.Body.GetProperty("data");
    }

    internal static async Task CloseAsync(HttpClient browser, string id)
    {
        foreach (var (version, status) in new[] { (1, "done"), (2, "closed") })
            Assert.Equal(HttpStatusCode.OK, (await ApiTests.Send(browser, HttpMethod.Patch, $"{Cases}/{id}", new { version, status })).Status);
    }

    internal static string Code((HttpStatusCode Status, JsonElement Body) response) =>
        response.Body.GetProperty("error").GetProperty("code").GetString()!;

    private static (string?, string?)[] Fields((HttpStatusCode Status, JsonElement Body) response) =>
        [.. response.Body.GetProperty("error").GetProperty("fields").EnumerateArray()
            .Select(f => (f.GetProperty("field").GetString(), f.GetProperty("code").GetString()))];

    private static void AssertRefusedFile((HttpStatusCode Status, JsonElement Body) response, string code)
    {
        Assert.True(response.Status == HttpStatusCode.UnprocessableEntity, response.Body.GetRawText());
        Assert.Equal("validation", Code(response));
        Assert.Equal([("file", code)], Fields(response));
    }

    private static async Task AssertNotFoundAsync(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("not_found", (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("error").GetProperty("code").GetString());
    }

    // ---- 4.1 Table and folder ----

    [Fact]
    public async Task The_table_of_attachments_has_the_agreed_columns_keys_and_indexes()
    {
        await using var server = await Server.StartAsync();

        var columns = await server.Database.ScalarAsync<string>("""
            SELECT string_agg(column_name, ',' ORDER BY column_name)
            FROM information_schema.columns WHERE table_schema = 'core' AND table_name = 'attachment'
            """);
        // PostgreSQL 18 also lists every NOT NULL here, as type 'n'; earlier versions do not.
        var constraints = await server.Database.ScalarAsync<string>("""
            SELECT string_agg(conname, ',' ORDER BY conname) FROM pg_constraint
            WHERE conrelid = 'core.attachment'::regclass AND contype <> 'n'
            """);
        var indexes = await server.Database.ScalarAsync<string>("""
            SELECT string_agg(indexname, ',' ORDER BY indexname) FROM pg_indexes WHERE schemaname = 'core' AND tablename = 'attachment'
            """);

        Assert.Equal(
            "comment_id,company_id,content_type,created_at,created_by,document_key,id,is_pending,original_name,record_id,removed_at,removed_by,sha256,size_bytes",
            columns);
        Assert.Equal(
            "fk_attachment__comment_id,fk_attachment__company_id,fk_attachment__created_by,fk_attachment__removed_by,pk_attachment",
            constraints);
        Assert.Equal(
            "ix_attachment__comment_id,ix_attachment__company_id,ix_attachment__created_by,ix_attachment__document_key_record_id,ix_attachment__removed_by,pk_attachment",
            indexes);
    }

    [Fact]
    public async Task The_folder_of_attachments_is_made_inside_the_data_folder_at_the_start()
    {
        await using var server = await Server.StartAsync();

        Assert.True(Directory.Exists(Path.Combine(server.App.DataPath, "attachments")));
        Assert.Empty(server.FilesOnDisk());
    }

    // ---- 4.2 The upload and its limit ----

    [Fact]
    public async Task An_attachment_is_kept_with_its_name_kind_size_fingerprint_author_and_time_and_the_record_is_not_edited()
    {
        await using var server = await Server.StartAsync();
        var agent = await server.AccountAsync("agent", "Agent");
        var id = await CreateAsync(agent);
        const string stamp = "SELECT version || ' ' || updated_at FROM talk.\"case\"";
        var before = await server.Database.ScalarAsync<string>(stamp);
        server.App.Clock.MoveToSecond(TimeSpan.FromHours(1));

        var uploaded = await UploadAsync(agent, id, "captura de pantalla.png", Png);

        Assert.Equal(HttpStatusCode.Created, uploaded.Status);
        var attachment = uploaded.Body.GetProperty("data");
        Assert.Equal(
            ("captura de pantalla.png", (long)Png.Length, "agent Test", false),
            (attachment.GetProperty("name").GetString(), attachment.GetProperty("size").GetInt64(),
             attachment.GetProperty("by").GetString(), attachment.GetProperty("isRemoved").GetBoolean()));
        Assert.Equal(server.App.Clock.Now, attachment.GetProperty("createdAt").GetDateTimeOffset());
        Assert.Equal(
            $"captura de pantalla.png|image/png|{Png.Length}|{Convert.ToHexStringLower(SHA256.HashData(Png))}|false",
            await server.Database.ScalarAsync<string>(
                "SELECT original_name || '|' || content_type || '|' || size_bytes || '|' || sha256 || '|' || is_pending FROM core.attachment"));
        Assert.Equal(before, await server.Database.ScalarAsync<string>(stamp));

        // On disk it goes by a name the server made up: nothing of the original one, no extension.
        var file = Assert.Single(server.FilesOnDisk());
        Assert.Equal(attachment.GetProperty("id").GetString(), Path.GetFileName(file));
        Assert.Equal(Png, await File.ReadAllBytesAsync(file));
    }

    [Fact]
    public async Task A_file_of_exactly_ten_megabytes_fits_and_one_byte_more_does_not()
    {
        await using var server = await Server.StartAsync();
        var id = await CreateAsync(server.Administrator);

        var fits = await UploadAsync(server.Administrator, id, "grande.png", Padded(Png, MaxFileBytes));
        var over = await UploadAsync(server.Administrator, id, "demasiado.png", Padded(Png, MaxFileBytes + 1));

        Assert.Equal(HttpStatusCode.Created, fits.Status);
        Assert.Equal((HttpStatusCode.RequestEntityTooLarge, "file_too_large"), (over.Status, Code(over)));
        Assert.Equal(1L, await server.StoredAsync());
        Assert.Single(server.FilesOnDisk());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task A_body_over_eleven_megabytes_is_refused_whether_it_says_its_size_or_not(bool declaresSize)
    {
        await using var server = await Server.StartAsync();
        var id = await CreateAsync(server.Administrator);
        var body = new byte[12 * 1024 * 1024];

        using var form = new MultipartFormDataContent();
        HttpContent file = declaresSize ? new ByteArrayContent(body) : new StreamContent(new UnknownLengthStream(body));
        form.Add(file, "file", "enorme.png");
        using var request = new HttpRequestMessage(HttpMethod.Post, $"{Cases}/{id}/attachments") { Content = form };
        if (!declaresSize) request.Headers.TransferEncodingChunked = true;
        using var response = await server.Administrator.SendAsync(request);

        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, response.StatusCode);
        // Declared, it is refused before reading a byte; undeclared, reading stops at the limit of the file, short of the body.
        Assert.Equal(
            declaresSize ? "body_too_large" : "file_too_large",
            (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("error").GetProperty("code").GetString());
        Assert.Equal(0L, await server.StoredAsync());
        Assert.Empty(server.FilesOnDisk());
    }

    [Fact]
    public async Task A_file_over_the_limit_is_refused_without_reading_what_is_left_of_it()
    {
        var folder = Directory.CreateTempSubdirectory("osme-upload-").FullName;
        try
        {
            byte[] body =
            [
                .. Encoding.ASCII.GetBytes("--orilla\r\nContent-Disposition: form-data; name=\"file\"; filename=\"enorme.png\"\r\n\r\n"),
                .. Padded(Png, 30 * 1024 * 1024),
                .. Encoding.ASCII.GetBytes("\r\n--orilla--\r\n"),
            ];
            var counted = new CountingStream(body);
            var context = new Microsoft.AspNetCore.Http.DefaultHttpContext();
            context.Request.ContentType = "multipart/form-data; boundary=orilla";
            context.Request.Body = counted;

            var upload = await Osme.Host.Uploads.ReceiveAsync(context.Request, () => Path.Combine(folder, "incoming-test"), CancellationToken.None);

            Assert.Equal(Osme.Core.Documents.AttachmentRules.TooLarge, upload.Refusal);
            // Thirty megabytes were sent; reading stopped just past the ten a file may have.
            Assert.InRange(counted.Position, MaxFileBytes, MaxFileBytes + 1024 * 1024);
            Assert.Empty(Directory.GetFiles(folder));
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public async Task A_file_that_cannot_be_written_is_a_failure_of_the_server_and_not_a_body_badly_made()
    {
        byte[] body =
        [
            .. Encoding.ASCII.GetBytes("--orilla\r\nContent-Disposition: form-data; name=\"file\"; filename=\"foto.png\"\r\n\r\n"),
            .. Png,
            .. Encoding.ASCII.GetBytes("\r\n--orilla--\r\n"),
        ];
        var context = new Microsoft.AspNetCore.Http.DefaultHttpContext();
        context.Request.ContentType = "multipart/form-data; boundary=orilla";
        context.Request.Body = new MemoryStream(body);
        // A folder that is not there: what a full or broken disk does to whoever writes.
        var nowhere = Path.Combine(Path.GetTempPath(), "osme-" + Guid.NewGuid().ToString("N"), "incoming-test");

        var failure = await Assert.ThrowsAsync<Osme.Host.StorageFailedException>(
            () => Osme.Host.Uploads.ReceiveAsync(context.Request, () => nowhere, CancellationToken.None));

        Assert.IsAssignableFrom<IOException>(failure.InnerException);
    }

    [Fact]
    public async Task An_upload_the_disk_does_not_take_is_answered_as_a_failure_of_the_server_and_written_down()
    {
        await using var server = await Server.StartAsync();
        var id = await CreateAsync(server.Administrator);
        // The folder goes away under the server: what a broken disk does to whoever writes.
        Directory.Delete(Path.Combine(server.App.DataPath, "attachments"), recursive: true);

        var refused = await UploadAsync(server.Administrator, id, "foto.png", Png);

        Assert.Equal(HttpStatusCode.InternalServerError, refused.Status);
        Assert.NotEqual("invalid_body", Code(refused));
        Assert.Contains(server.App.Log.Entries, entry => entry.Level == Microsoft.Extensions.Logging.LogLevel.Error && entry.Message.Contains("/attachments"));
    }

    [Fact]
    public async Task The_data_folder_is_of_one_server_at_a_time()
    {
        await using var server = await Server.StartAsync();
        _ = server.App.Attachments; // started

        // The one that runs has it: a second one is told so, and touches nothing.
        var refused = Assert.Throws<InvalidOperationException>(() => Osme.Host.DataFolder.Hold(server.App.DataPath));
        Assert.Contains(server.App.DataPath, refused.Message);

        // A second server on that folder does not start, and leaves in it even what it would clear as left over.
        var folder = Path.Combine(server.App.DataPath, "attachments");
        File.WriteAllBytes(Path.Combine(folder, "incoming-of-the-first"), Png);
        File.WriteAllBytes(Path.Combine(folder, "suelto.txt"), Png);
        var before = Directory.GetFiles(server.App.DataPath, "*", SearchOption.AllDirectories).Order().ToArray();
        await using (var second = new OsmeApp(server.Database.ConnectionString, Repo.TalkPackages, server.App.DataPath))
        {
            var stopped = Assert.ThrowsAny<Exception>(() => second.Services);
            Assert.Contains("Another server is already running", stopped.ToString());
        }
        Assert.Equal(before, Directory.GetFiles(server.App.DataPath, "*", SearchOption.AllDirectories).Order());
        // And the first goes on as it was.
        Assert.Equal(HttpStatusCode.Created, (await UploadAsync(server.Administrator, await CreateAsync(server.Administrator), "foto.png", Png)).Status);

        // Free, it is taken; and free again once let go.
        var free = Path.Combine(Path.GetTempPath(), "osme-" + Guid.NewGuid().ToString("N"));
        try
        {
            using (Osme.Host.DataFolder.Hold(free))
                Assert.Throws<InvalidOperationException>(() => Osme.Host.DataFolder.Hold(free));
            Osme.Host.DataFolder.Hold(free).Dispose();
        }
        finally
        {
            Directory.Delete(free, recursive: true);
        }
    }

    /// <summary>A body that knows how much of it was read.</summary>
    private sealed class CountingStream(byte[] content) : MemoryStream(content);

    /// <summary>A stream that does not say how long it is, so the request cannot declare its size.</summary>
    private sealed class UnknownLengthStream(byte[] content) : MemoryStream(content)
    {
        public override bool CanSeek => false;
        public override long Length => throw new NotSupportedException();
    }

    [Fact]
    public async Task Without_a_session_a_file_is_refused_and_nothing_is_kept()
    {
        await using var server = await Server.StartAsync();
        var id = await CreateAsync(server.Administrator);

        var refused = await UploadAsync(server.App.Browser(), id, "grande.png", Padded(Png, MaxFileBytes));

        Assert.Equal(HttpStatusCode.Unauthorized, refused.Status);
        Assert.Equal(0L, await server.StoredAsync());
        Assert.Empty(server.FilesOnDisk());
    }

    [Fact]
    public async Task A_file_from_another_site_is_refused()
    {
        await using var server = await Server.StartAsync();
        var id = await CreateAsync(server.Administrator);
        var elsewhere = server.App.Browser(origin: "https://evil.example");
        Assert.Equal(HttpStatusCode.Forbidden, (await OsmeApp.SignInAsync(elsewhere, OsmeApp.AdministratorUsername)).Status);

        var refused = await UploadAsync(elsewhere, id, "foto.png", Png);

        Assert.Equal((HttpStatusCode.Forbidden, "invalid_origin"), (refused.Status, Code(refused)));
        Assert.Equal(0L, await server.StoredAsync());
    }

    [Fact]
    public async Task Only_the_upload_takes_more_than_one_megabyte()
    {
        await using var server = await Server.StartAsync();
        var id = await CreateAsync(server.Administrator);
        var large = new string('a', 1024 * 1024 + 1);

        var comment = await ApiTests.Send(server.Administrator, HttpMethod.Post, $"{Cases}/{id}/comments", new { body = large });
        var record = await ApiTests.Send(server.Administrator, HttpMethod.Post, Cases, new { title = large });
        using var form = new MultipartFormDataContent { { new ByteArrayContent(Padded(Png, 2 * 1024 * 1024)), "file", "foto.png" } };
        using var elsewhere = await server.Administrator.PostAsync($"{Cases}/{id}/comments", form);

        Assert.Equal((HttpStatusCode.RequestEntityTooLarge, "body_too_large"), (comment.Status, Code(comment)));
        Assert.Equal((HttpStatusCode.RequestEntityTooLarge, "body_too_large"), (record.Status, Code(record)));
        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, elsewhere.StatusCode);
    }

    [Fact]
    public async Task A_form_without_a_file_or_with_two_is_refused()
    {
        await using var server = await Server.StartAsync();
        var id = await CreateAsync(server.Administrator);

        using var empty = new MultipartFormDataContent { { new StringContent("nothing"), "note" } };
        using var none = await server.Administrator.PostAsync($"{Cases}/{id}/attachments", empty);
        using var two = new MultipartFormDataContent
        {
            { new ByteArrayContent(Png), "file", "una.png" }, { new ByteArrayContent(Png), "file", "otra.png" },
        };
        using var both = await server.Administrator.PostAsync($"{Cases}/{id}/attachments", two);
        var json = await ApiTests.Send(server.Administrator, HttpMethod.Post, $"{Cases}/{id}/attachments", new { file = "foto.png" });

        Assert.Equal(HttpStatusCode.BadRequest, none.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, both.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, json.Status);
        Assert.Equal(0L, await server.StoredAsync());
        Assert.Empty(server.FilesOnDisk());
    }

    [Fact]
    public async Task A_form_broken_after_its_file_is_refused_and_leaves_no_temporary_file()
    {
        await using var server = await Server.StartAsync();
        var id = await CreateAsync(server.Administrator);
        // The file arrives whole; the field after it never ends.
        byte[] body =
        [
            .. Encoding.ASCII.GetBytes("--orilla\r\nContent-Disposition: form-data; name=\"file\"; filename=\"foto.png\"\r\n\r\n"),
            .. Padded(Png, 300_000),
            .. Encoding.ASCII.GetBytes("\r\n--orilla\r\nContent-Disposition: form-data; name=\"note\"\r\n\r\nsin terminar"),
        ];
        using var content = new ByteArrayContent(body);
        content.Headers.ContentType = MediaTypeHeaderValue.Parse("multipart/form-data; boundary=orilla");

        using var response = await server.Administrator.PostAsync($"{Cases}/{id}/attachments", content);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("invalid_body", (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("error").GetProperty("code").GetString());
        Assert.Equal(0L, await server.StoredAsync());
        Assert.Empty(server.FilesOnDisk());
    }

    [Theory]
    [InlineData("True")]
    [InlineData("1")]
    [InlineData("")]
    [InlineData("yes")]
    public async Task Whether_a_file_waits_is_said_with_true_or_false_and_nothing_else(string value)
    {
        await using var server = await Server.StartAsync();
        var id = await CreateAsync(server.Administrator);
        using var form = new MultipartFormDataContent { { new ByteArrayContent(Png), "file", "foto.png" } };

        using var response = await server.Administrator.PostAsync($"{Cases}/{id}/attachments?pending={value}", form);

        // Never taken for "no": the file would be left in sight of everybody.
        var refused = (response.StatusCode, await response.Content.ReadFromJsonAsync<JsonElement>());
        Assert.Equal(HttpStatusCode.UnprocessableEntity, refused.StatusCode);
        Assert.Equal([("pending", "invalid_type")], Fields(refused));
        Assert.Equal(0L, await server.StoredAsync());
        Assert.Empty(server.FilesOnDisk());
    }

    [Fact]
    public async Task Saying_that_a_file_does_not_wait_leaves_it_in_the_record()
    {
        await using var server = await Server.StartAsync();
        var id = await CreateAsync(server.Administrator);
        using var form = new MultipartFormDataContent { { new ByteArrayContent(Png), "file", "foto.png" } };

        using var response = await server.Administrator.PostAsync($"{Cases}/{id}/attachments?pending=false", form);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Single(await ListedAsync(server.Administrator, id));
    }

    [Fact]
    public async Task A_record_in_a_final_state_refuses_a_file_before_reading_it()
    {
        await using var server = await Server.StartAsync();
        var agent = await server.AccountAsync("agent", "Agent");
        var id = await CreateAsync(agent);
        await CloseAsync(agent, id);

        // One byte over the limit: had it been read, the answer would be that it is too large.
        var refused = await UploadAsync(agent, id, "enorme.png", Padded(Png, MaxFileBytes + 1));

        Assert.Equal((HttpStatusCode.Conflict, "final"), (refused.Status, Code(refused)));
        Assert.Empty(server.FilesOnDisk());
    }

    // ---- 4.4 What is asked of a file ----

    public static TheoryData<string, byte[]> AllowedFiles => new()
    {
        { "foto.jpg", Jpg }, { "foto.jpeg", Jpg }, { "captura.png", Png }, { "animación.gif", Gif }, { "imagen.webp", Webp },
        { "manual.pdf", Pdf }, { "notas.txt", Text }, { "datos.csv", Text }, { "servidor.log", Text },
        { "informe.docx", Docx }, { "hoja.xlsx", Xlsx }, { "todo.zip", PlainZip }, { "FOTO.PNG", Png },
        // A log in the old Windows encoding: no null bytes, and not valid UTF-8.
        { "viejo.log", [0x63, 0x61, 0x66, 0xE9, 0x0D, 0x0A] },
    };

    [Theory]
    [MemberData(nameof(AllowedFiles))]
    public async Task Each_allowed_kind_is_kept_when_its_content_is_of_that_kind(string name, byte[] content)
    {
        await using var server = await Server.StartAsync();
        var id = await CreateAsync(server.Administrator);

        var attachment = await UploadedAsync(server.Administrator, id, name, content);

        using var download = await DownloadAsync(server.Administrator, id, attachment);
        Assert.Equal(content, await download.Content.ReadAsByteArrayAsync());
        Assert.Equal(name, Assert.Single(await ListedAsync(server.Administrator, id)).GetProperty("name").GetString());
    }

    public static TheoryData<string, byte[], string> RefusedFiles => new()
    {
        { "programa.exe", Executable, "file_type_not_allowed" },
        { "dibujo.svg", Encoding.UTF8.GetBytes("<svg xmlns=\"http://www.w3.org/2000/svg\"/>"), "file_type_not_allowed" },
        { "pagina.html", Encoding.UTF8.GetBytes("<html></html>"), "file_type_not_allowed" },
        { "sin_extension", Png, "file_type_not_allowed" },
        { "foto.png.exe", Png, "file_type_not_allowed" },
        { "foto.png", Executable, "file_content_mismatch" },
        { "foto.jpg", Png, "file_content_mismatch" },
        { "manual.pdf", Text, "file_content_mismatch" },
        { "informe.docx", PlainZip, "file_content_mismatch" },
        { "hoja.xlsx", Docx, "file_content_mismatch" },
        { "todo.zip", Text, "file_content_mismatch" },
        { "informe.docx", Padded([0x50, 0x4B, 0x03, 0x04]), "file_content_mismatch" },
        { "servidor.log", [0x61, 0x00, 0x62], "file_content_mismatch" },
        { "notas.txt", Executable, "file_content_mismatch" },
        { "vacio.png", [], "file_empty" },
        { "vacio.txt", [], "file_empty" },
    };

    [Theory]
    [MemberData(nameof(RefusedFiles))]
    public async Task A_file_of_another_kind_or_whose_content_is_not_what_its_name_says_is_refused_and_leaves_nothing(
        string name, byte[] content, string code)
    {
        await using var server = await Server.StartAsync();
        var id = await CreateAsync(server.Administrator);

        var refused = await UploadAsync(server.Administrator, id, name, content);

        AssertRefusedFile(refused, code);
        Assert.Equal(0L, await server.StoredAsync());
        Assert.Empty(server.FilesOnDisk());
    }

    [Theory]
    [InlineData("../../servidor.png")]
    [InlineData("carpeta/foto.png")]
    [InlineData("carpeta\\foto.png")]
    [InlineData("C:\\Windows\\foto.png")]
    [InlineData("salto\nde línea.png")]
    [InlineData("campana\u0007.png")]
    // Characters that deceive: one that draws the name backwards ("informe" + "piz.pdf" on screen),
    // invisible ones no writing needs, and the invisible "tags" beyond the basic plane.
    [InlineData("informe\u202Efdp.zip")]
    [InlineData("aislado\u2066.png")]
    [InlineData("invisible\u200B.png")]
    [InlineData("unido\u2060.png")]
    [InlineData("marca\uFEFF.png")]
    [InlineData("factura\U000E0070\U000E0064\U000E0066.zip")]
    // The two ends of each range, and the ones that break a line or take room without being seen (decision 29).
    [InlineData("a\u202Ab.png")]
    [InlineData("a\u2069b.png")]
    [InlineData("a\U000E0001b.png")]
    [InlineData("a\U000E007Fb.png")]
    [InlineData("dos\u2028renglones.png")]
    [InlineData("dos\u2029párrafos.png")]
    [InlineData("a\u061Cb.png")]
    [InlineData("a\u180Eb.png")]
    [InlineData("a\u2061b.png")]
    [InlineData("a\u2064b.png")]
    [InlineData("a\uFFF9b.png")]
    [InlineData("a\uFFFBb.png")]
    [InlineData("a\u115Fb.png")]
    [InlineData("a\u1160b.png")]
    [InlineData("a\u3164b.png")]
    [InlineData(".png")]
    public async Task A_name_with_a_path_or_control_characters_or_nothing_before_the_extension_is_refused(string name)
    {
        await using var server = await Server.StartAsync();
        var id = await CreateAsync(server.Administrator);

        var refused = await UploadAsync(server.Administrator, id, name, Png);

        AssertRefusedFile(refused, "file_name_invalid");
        Assert.Equal(0L, await server.StoredAsync());
        Assert.Empty(server.FilesOnDisk());
        // Nothing was written anywhere else under the data folder either.
        Assert.DoesNotContain(Directory.GetFiles(server.App.DataPath, "*", SearchOption.AllDirectories), f => f.EndsWith(".png", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task An_office_document_is_looked_for_its_main_part_among_two_thousand_entries_and_no_more()
    {
        await using var server = await Server.StartAsync();
        var id = await CreateAsync(server.Administrator);
        string[] Filler(int count) => [.. Enumerable.Range(1, count).Select(i => $"relleno/{i}.xml")];

        var fits = await UploadAsync(server.Administrator, id, "justo.docx", Zip([.. Filler(1999), "word/document.xml"]));
        var over = await UploadAsync(server.Administrator, id, "pasado.docx", Zip([.. Filler(2000), "word/document.xml"]));
        var sheet = await UploadAsync(server.Administrator, id, "pasado.xlsx", Zip([.. Filler(2000), "xl/workbook.xml"]));

        Assert.True(fits.Status == HttpStatusCode.Created, fits.Body.GetRawText());
        AssertRefusedFile(over, "file_content_mismatch");
        AssertRefusedFile(sheet, "file_content_mismatch");
        Assert.Single(server.FilesOnDisk());
    }

    [Theory]
    [InlineData("می\u200Cخواهم.pdf")]      // Persian, with the joiner its spelling asks for
    [InlineData("equipo 👩\u200D💻.png")]    // an emoji made of two
    [InlineData("co\u00ADope\u00ADra.txt")]  // soft hyphens, as copied from a page
    [InlineData("\u200E2026-12-02\u200F.txt")] // the direction marks Windows leaves around a copied date
    public async Task A_name_with_the_invisible_characters_a_writing_needs_is_kept_as_it_came(string name)
    {
        await using var server = await Server.StartAsync();
        var id = await CreateAsync(server.Administrator);
        var content = name.EndsWith(".png") ? Png : name.EndsWith(".pdf") ? Pdf : Text;

        var kept = await UploadAsync(server.Administrator, id, name, content);

        Assert.True(kept.Status == HttpStatusCode.Created, kept.Body.GetRawText());
        Assert.Equal(name, kept.Body.GetProperty("data").GetProperty("name").GetString());
    }

    [Fact]
    public async Task A_name_fits_up_to_255_characters_and_not_one_more()
    {
        await using var server = await Server.StartAsync();
        var id = await CreateAsync(server.Administrator);

        var fits = await UploadAsync(server.Administrator, id, new string('a', 251) + ".png", Png);
        var over = await UploadAsync(server.Administrator, id, new string('a', 252) + ".png", Png);

        Assert.Equal(HttpStatusCode.Created, fits.Status);
        AssertRefusedFile(over, "file_name_invalid");
    }

    [Fact]
    public async Task Two_files_with_the_same_name_are_both_kept_each_with_its_own_content()
    {
        await using var server = await Server.StartAsync();
        var id = await CreateAsync(server.Administrator);

        var first = await UploadedAsync(server.Administrator, id, "captura.png", Png);
        var second = await UploadedAsync(server.Administrator, id, "captura.png", Padded(Png, 200));

        using var one = await DownloadAsync(server.Administrator, id, first);
        using var other = await DownloadAsync(server.Administrator, id, second);
        Assert.Equal(Png.Length, (await one.Content.ReadAsByteArrayAsync()).Length);
        Assert.Equal(200, (await other.Content.ReadAsByteArrayAsync()).Length);
    }

    // ---- 4.6 Permissions and limits ----

    [Fact]
    public async Task Seeing_a_record_is_not_being_able_to_attach_to_it_and_changing_it_is_not_either()
    {
        await using var server = await Server.StartAsync();
        var id = await CreateAsync(server.Administrator);

        foreach (var (username, role) in new[] { ("reader", "Reader"), ("editor", "Editor") })
        {
            var refused = await UploadAsync(await server.AccountAsync(username, role), id, "foto.png", Png);

            Assert.Equal((HttpStatusCode.Forbidden, "forbidden"), (refused.Status, Code(refused)));
        }
        Assert.Equal(0L, await server.StoredAsync());
        Assert.Empty(server.FilesOnDisk());
    }

    [Fact]
    public async Task A_record_somebody_else_created_takes_no_file_from_whoever_sees_only_its_own()
    {
        await using var server = await Server.StartAsync();
        var theirs = await CreateAsync(server.Administrator);
        var attachment = await UploadedAsync(server.Administrator, theirs, "foto.png", Png);
        var client = await server.AccountAsync("client", "Client");

        var uploaded = await UploadAsync(client, theirs, "otra.png", Png);
        var listed = await ApiTests.Send(client, HttpMethod.Get, $"{Cases}/{theirs}/attachments");
        using var downloaded = await DownloadAsync(client, theirs, attachment);
        using var nowhere = await DownloadAsync(client, theirs, Guid.NewGuid().ToString());
        var removed = await RemoveAsync(client, theirs, attachment);

        Assert.Equal((HttpStatusCode.NotFound, "not_found"), (uploaded.Status, Code(uploaded)));
        Assert.Equal((HttpStatusCode.NotFound, "not_found"), (listed.Status, Code(listed)));
        await AssertNotFoundAsync(downloaded);
        Assert.Equal(await nowhere.Content.ReadAsStringAsync(), await downloaded.Content.ReadAsStringAsync());
        Assert.Equal((HttpStatusCode.NotFound, "not_found"), (removed.Status, Code(removed)));
        Assert.Equal(1L, await server.StoredAsync());
    }

    [Fact]
    public async Task A_document_that_does_not_take_attachments_takes_none_and_one_that_takes_only_them_does()
    {
        await using var server = await Server.StartAsync();
        var memo = await CreateAsync(server.Administrator, Memos);
        var folder = await CreateAsync(server.Administrator, Folders);

        var refused = await UploadAsync(server.Administrator, memo, "foto.png", Png, document: Memos);
        var pending = await UploadAsync(server.Administrator, memo, "foto.png", Png, pending: true, document: Memos);
        var listed = await ApiTests.Send(server.Administrator, HttpMethod.Get, $"{Memos}/{memo}/attachments");
        var kept = await UploadAsync(server.Administrator, folder, "foto.png", Png, document: Folders);
        // There is no comment to wait for where the document takes no comments.
        var waiting = await UploadAsync(server.Administrator, folder, "foto.png", Png, pending: true, document: Folders);

        Assert.Equal((HttpStatusCode.NotFound, "not_found"), (refused.Status, Code(refused)));
        Assert.Equal((HttpStatusCode.NotFound, "not_found"), (pending.Status, Code(pending)));
        Assert.Equal((HttpStatusCode.NotFound, "not_found"), (listed.Status, Code(listed)));
        Assert.Equal(HttpStatusCode.Created, kept.Status);
        Assert.Equal((HttpStatusCode.NotFound, "not_found"), (waiting.Status, Code(waiting)));
        Assert.Single(server.FilesOnDisk());
    }

    [Fact]
    public async Task A_record_in_a_final_state_takes_no_file_and_lets_none_be_removed_but_keeps_delivering_them()
    {
        await using var server = await Server.StartAsync();
        var id = await CreateAsync(server.Administrator);
        var attachment = await UploadedAsync(server.Administrator, id, "antes.png", Png);
        await CloseAsync(server.Administrator, id);

        var uploaded = await UploadAsync(server.Administrator, id, "despues.png", Png);
        var removed = await RemoveAsync(server.Administrator, id, attachment);

        Assert.Equal((HttpStatusCode.Conflict, "final"), (uploaded.Status, Code(uploaded)));
        Assert.Equal((HttpStatusCode.Conflict, "final"), (removed.Status, Code(removed)));
        using var download = await DownloadAsync(server.Administrator, id, attachment);
        Assert.Equal(Png, await download.Content.ReadAsByteArrayAsync());
        Assert.Single(server.FilesOnDisk());
    }

    [Fact]
    public async Task A_record_takes_twenty_attachments_and_removing_one_makes_room()
    {
        await using var server = await Server.StartAsync();
        var id = await CreateAsync(server.Administrator);
        var first = "";
        for (var i = 1; i <= 20; i++)
        {
            var attachment = await UploadedAsync(server.Administrator, id, $"foto {i}.png", Png);
            if (i == 1) first = attachment;
        }

        var over = await UploadAsync(server.Administrator, id, "una más.png", Png);
        Assert.Equal((HttpStatusCode.Conflict, "too_many_attachments"), (over.Status, Code(over)));
        Assert.Equal(20, server.FilesOnDisk().Length);

        Assert.Equal(HttpStatusCode.OK, (await RemoveAsync(server.Administrator, id, first)).Status);
        var room = await UploadAsync(server.Administrator, id, "una más.png", Png);
        Assert.Equal(HttpStatusCode.Created, room.Status);
    }

    [Fact]
    public async Task A_record_takes_a_hundred_files_in_all_counting_the_removed_ones()
    {
        await using var server = await Server.StartAsync();
        var id = await CreateAsync(server.Administrator);
        // One left waiting and discarded leaves no row: it never counts.
        var discarded = await UploadedAsync(server.Administrator, id, "descartada.png", Png, pending: true);
        Assert.Equal(HttpStatusCode.OK, (await RemoveAsync(server.Administrator, id, discarded)).Status);
        var first = await UploadedAsync(server.Administrator, id, "una.png", Png);
        Assert.Equal(HttpStatusCode.OK, (await RemoveAsync(server.Administrator, id, first)).Status);
        // Ninety-eight more marks of removed files, as that one left its own.
        await server.Database.ScalarAsync<object>($"""
            INSERT INTO core.attachment
                (id, document_key, record_id, company_id, original_name, content_type, size_bytes, sha256, created_at, created_by, removed_at, removed_by)
            SELECT gen_random_uuid(), document_key, record_id, company_id, original_name, content_type, size_bytes, sha256, created_at, created_by, removed_at, removed_by
            FROM core.attachment, generate_series(1, 98) WHERE id = '{first}'
            """);

        // After ninety-nine there is room for one; the hundredth closes it, also for a file that waits.
        var last = await UploadedAsync(server.Administrator, id, "otra.png", Png);
        var over = await UploadAsync(server.Administrator, id, "una más.png", Png);
        var waiting = await UploadAsync(server.Administrator, id, "en espera.png", Png, pending: true);

        Assert.Equal((HttpStatusCode.Conflict, "too_many_attachments"), (over.Status, Code(over)));
        Assert.Equal((HttpStatusCode.Conflict, "too_many_attachments"), (waiting.Status, Code(waiting)));
        // Removing is never refused for it, and makes no room: there are never more than a hundred removed.
        Assert.Equal(HttpStatusCode.OK, (await RemoveAsync(server.Administrator, id, last)).Status);
        Assert.Equal("too_many_attachments", Code(await UploadAsync(server.Administrator, id, "una más.png", Png)));
        Assert.Equal(100L, await server.Database.ScalarAsync<long>($"SELECT count(*) FROM core.attachment WHERE record_id = '{id}' AND removed_at IS NOT NULL"));
        Assert.Empty(server.FilesOnDisk());
        // Another record is not touched by it.
        Assert.Equal(HttpStatusCode.Created, (await UploadAsync(server.Administrator, await CreateAsync(server.Administrator), "foto.png", Png)).Status);
    }

    [Fact]
    public async Task The_limit_counts_what_is_not_seen_and_what_is_waiting_without_saying_how_many_there_are()
    {
        await using var server = await Server.StartAsync();
        var client = await server.AccountAsync("client", "Client");
        var agent = await server.AccountAsync("agent", "Agent");
        var id = await CreateAsync(client);
        for (var i = 1; i <= 14; i++) await UploadedAsync(agent, id, $"foto {i}.png", Png);
        var hidden = new List<string>();
        for (var i = 1; i <= 5; i++) hidden.Add(await UploadedAsync(agent, id, $"interna {i}.png", Png, pending: true));
        await PublishedAsync(agent, id, "Between us", [.. hidden], isInternal: true);
        await UploadedAsync(agent, id, "pendiente.png", Png, pending: true);

        var over = await UploadAsync(client, id, "una más.png", Png);

        Assert.Equal((HttpStatusCode.Conflict, "too_many_attachments"), (over.Status, Code(over)));
        Assert.Equal("""{"ok":false,"data":null,"error":{"code":"too_many_attachments","fields":null}}""", over.Body.GetRawText());
        Assert.Equal(14, (await ListedAsync(client, id)).Length);
    }

    [Fact]
    public async Task A_file_whose_row_cannot_be_kept_does_not_stay_on_disk()
    {
        await using var server = await Server.StartAsync();
        var id = await CreateAsync(server.Administrator);
        // From here on the base refuses every new row of the table.
        await server.Database.ScalarAsync<object>("ALTER TABLE core.attachment ADD CONSTRAINT ck_attachment__refused CHECK (false) NOT VALID");

        var failed = await UploadAsync(server.Administrator, id, "foto.png", Png);

        Assert.Equal((HttpStatusCode.InternalServerError, "internal"), (failed.Status, Code(failed)));
        Assert.Equal(0L, await server.StoredAsync());
        Assert.Empty(server.FilesOnDisk());
    }

    [Fact]
    public async Task At_the_start_the_files_no_attachment_in_force_names_are_deleted_and_the_rest_stay()
    {
        await using var server = await Server.StartAsync();
        var id = await CreateAsync(server.Administrator);
        var kept = await UploadedAsync(server.Administrator, id, "foto.png", Png);
        var removed = await UploadedAsync(server.Administrator, id, "otra.png", Png);
        Assert.Equal(HttpStatusCode.OK, (await RemoveAsync(server.Administrator, id, removed)).Status);

        // Another server on the same base, whose folder has the file in force, the one of the removed
        // attachment that could not be deleted then, an upload cut short and a file nobody knows.
        await using var restarted = new OsmeApp(server.Database.ConnectionString, Repo.TalkPackages);
        var folder = Directory.CreateDirectory(Path.Combine(restarted.DataPath, "attachments")).FullName;
        foreach (var name in new[] { kept, removed, "incoming-0123", "suelto.txt" }) File.WriteAllBytes(Path.Combine(folder, name), Png);

        _ = restarted.Attachments; // starts it

        Assert.Equal([kept], Directory.GetFiles(folder).Select(Path.GetFileName));
    }

    [Fact]
    public async Task At_the_start_only_what_was_arriving_is_deleted_when_the_base_knows_no_attachment_at_all()
    {
        // A base that is not the one of this folder (another one, an empty one): its files are not its to delete.
        await using var server = await Server.StartAsync();
        await using var restarted = new OsmeApp(server.Database.ConnectionString, Repo.TalkPackages);
        var folder = Directory.CreateDirectory(Path.Combine(restarted.DataPath, "attachments")).FullName;
        string[] names = [Guid.CreateVersion7().ToString("D"), "incoming-0123", "suelto.txt"];
        foreach (var name in names) File.WriteAllBytes(Path.Combine(folder, name), Png);

        _ = restarted.Attachments; // starts it

        // What was arriving when a server stopped is of no attachment, whatever the base: it goes.
        Assert.Equal(names.Where(n => !n.StartsWith("incoming-")).Order(), Directory.GetFiles(folder).Select(Path.GetFileName).Order());
    }

    // ---- 4.7 Waiting for a comment ----

    [Fact]
    public async Task The_files_of_a_comment_go_up_before_it_and_are_seen_with_it_once_published()
    {
        await using var server = await Server.StartAsync();
        var agent = await server.AccountAsync("agent", "Agent");
        var client = await server.AccountAsync("client", "Client");
        var id = await CreateAsync(client);
        var first = await UploadedAsync(client, id, "una.png", Png, pending: true);
        var second = await UploadedAsync(client, id, "otra.pdf", Pdf, pending: true);

        // While they wait nobody else sees them, among the attachments, the comments or by their address.
        Assert.Empty(await ListedAsync(agent, id));
        Assert.Empty(await ListedAsync(client, id));
        using (var early = await DownloadAsync(agent, id, first)) await AssertNotFoundAsync(early);
        using (var own = await DownloadAsync(client, id, first)) Assert.Equal(Png, await own.Content.ReadAsByteArrayAsync());

        var comment = await PublishedAsync(client, id, "Look at this", [first, second]);

        Assert.Equal(["una.png", "otra.pdf"], comment.GetProperty("attachments").EnumerateArray().Select(a => a.GetProperty("name").GetString()));
        var read = (await ApiTests.Send(agent, HttpMethod.Get, $"{Cases}/{id}/comments")).Body.GetProperty("data").GetProperty("items")[0];
        Assert.Equal([first, second], read.GetProperty("attachments").EnumerateArray().Select(a => a.GetProperty("id").GetString()));
        using var late = await DownloadAsync(agent, id, second);
        Assert.Equal(Pdf, await late.Content.ReadAsByteArrayAsync());
        // They are of the comment, not of the record.
        Assert.Empty(await ListedAsync(agent, id));
        Assert.Equal(0L, await server.Database.ScalarAsync<long>("SELECT count(*) FROM core.attachment WHERE is_pending OR comment_id IS NULL"));
    }

    [Fact]
    public async Task A_comment_may_carry_only_attachments_and_up_to_five()
    {
        await using var server = await Server.StartAsync();
        var id = await CreateAsync(server.Administrator);
        var files = new List<string>();
        for (var i = 1; i <= 6; i++) files.Add(await UploadedAsync(server.Administrator, id, $"foto {i}.png", Png, pending: true));

        var six = await PublishAsync(server.Administrator, id, null, [.. files]);
        var five = await PublishAsync(server.Administrator, id, "  ", [.. files.Take(5)]);

        Assert.Equal((HttpStatusCode.Conflict, "too_many_attachments"), (six.Status, Code(six)));
        Assert.Equal(HttpStatusCode.Created, five.Status);
        Assert.Null(five.Body.GetProperty("data").GetProperty("body").GetString());
        Assert.Equal(5, five.Body.GetProperty("data").GetProperty("attachments").GetArrayLength());
        Assert.Equal(1L, await server.Database.ScalarAsync<long>("SELECT count(*) FROM core.comment"));
        Assert.Equal(1L, await server.Database.ScalarAsync<long>("SELECT count(*) FROM core.attachment WHERE is_pending"));
    }

    [Fact]
    public async Task A_comment_is_not_published_with_a_file_of_somebody_else_of_another_record_already_published_or_unknown()
    {
        await using var server = await Server.StartAsync();
        var agent = await server.AccountAsync("agent", "Agent");
        var id = await CreateAsync(server.Administrator);
        var other = await CreateAsync(server.Administrator);
        var theirs = await UploadedAsync(agent, id, "ajena.png", Png, pending: true);
        var elsewhere = await UploadedAsync(server.Administrator, other, "otro registro.png", Png, pending: true);
        var published = await UploadedAsync(server.Administrator, id, "del registro.png", Png);
        var used = await UploadedAsync(server.Administrator, id, "usada.png", Png, pending: true);
        await PublishedAsync(server.Administrator, id, "First", [used]);

        foreach (var attachment in new[] { theirs, elsewhere, published, used, Guid.NewGuid().ToString(), "not-an-id" })
        {
            var refused = await PublishAsync(server.Administrator, id, "With a file", [attachment]);

            Assert.True(refused.Status == HttpStatusCode.UnprocessableEntity, $"{attachment}: {refused.Body.GetRawText()}");
            Assert.Equal([("attachments", "invalid_attachment")], Fields(refused));
        }
        var twice = await PublishAsync(server.Administrator, id, "Twice", [.. Enumerable.Repeat(await UploadedAsync(server.Administrator, id, "doble.png", Png, pending: true), 2)]);
        Assert.Equal([("attachments", "invalid_attachment")], Fields(twice));

        Assert.Equal(1L, await server.Database.ScalarAsync<long>("SELECT count(*) FROM core.comment"));
        Assert.Equal(1L, await server.Database.ScalarAsync<long>("SELECT count(*) FROM core.attachment WHERE comment_id IS NOT NULL"));
    }

    [Fact]
    public async Task A_comment_of_a_document_without_attachments_carries_none()
    {
        await using var server = await Server.StartAsync();
        var memo = await CreateAsync(server.Administrator, Memos);
        var id = await CreateAsync(server.Administrator);
        var file = await UploadedAsync(server.Administrator, id, "foto.png", Png, pending: true);

        var refused = await PublishAsync(server.Administrator, memo, "With a file", [file], document: Memos);

        Assert.Equal([("attachments", "invalid_attachment")], Fields(refused));
        Assert.Equal(0L, await server.Database.ScalarAsync<long>("SELECT count(*) FROM core.comment"));
    }

    [Fact]
    public async Task Whoever_left_a_file_waiting_discards_it_and_nobody_else_does()
    {
        await using var server = await Server.StartAsync();
        var agent = await server.AccountAsync("agent", "Agent");
        var id = await CreateAsync(server.Administrator);
        var waiting = await UploadedAsync(agent, id, "me arrepentí.png", Png, pending: true);

        var byAnother = await RemoveAsync(server.Administrator, id, waiting);
        Assert.Equal((HttpStatusCode.NotFound, "not_found"), (byAnother.Status, Code(byAnother)));
        Assert.Single(server.FilesOnDisk());

        var byItself = await RemoveAsync(agent, id, waiting);
        Assert.Equal(HttpStatusCode.OK, byItself.Status);
        Assert.Equal(0L, await server.StoredAsync());
        Assert.Empty(server.FilesOnDisk());
    }

    [Fact]
    public async Task A_file_left_waiting_is_not_in_the_comments_of_anybody_and_once_discarded_stops_counting()
    {
        await using var server = await Server.StartAsync();
        var agent = await server.AccountAsync("agent", "Agent");
        var id = await CreateAsync(server.Administrator);
        await PublishedAsync(server.Administrator, id, "Algo dicho", []);
        for (var i = 1; i <= 19; i++) await UploadedAsync(server.Administrator, id, $"foto {i}.png", Png);
        var waiting = await UploadedAsync(agent, id, "en espera.png", Png, pending: true);

        // Asking for the comments while it waits delivers nothing of it, to another account or to its own.
        foreach (var browser in new[] { server.Administrator, agent })
        {
            var comments = await ApiTests.Send(browser, HttpMethod.Get, $"{Cases}/{id}/comments");
            Assert.DoesNotContain(waiting, comments.Body.GetRawText());
            Assert.DoesNotContain("en espera.png", comments.Body.GetRawText());
        }

        // It fills the record while it waits, and makes room once discarded.
        Assert.Equal("too_many_attachments", Code(await UploadAsync(server.Administrator, id, "una más.png", Png)));
        Assert.Equal(HttpStatusCode.OK, (await RemoveAsync(agent, id, waiting)).Status);
        Assert.Equal(HttpStatusCode.Created, (await UploadAsync(server.Administrator, id, "una más.png", Png)).Status);
    }

    [Fact]
    public async Task Whoever_left_files_waiting_is_told_which_ones_and_nobody_else_is()
    {
        await using var server = await Server.StartAsync();
        var agent = await server.AccountAsync("agent", "Agent");
        var id = await CreateAsync(server.Administrator);
        var other = await CreateAsync(server.Administrator);
        var first = await UploadedAsync(agent, id, "una.png", Png, pending: true);
        var second = await UploadedAsync(agent, id, "dos.png", Png, pending: true);
        var published = await UploadedAsync(agent, id, "publicado.png", Png, pending: true);
        await PublishedAsync(agent, id, "Va", [published]);
        await UploadedAsync(agent, id, "del registro.png", Png);
        await UploadedAsync(agent, other, "de otro registro.png", Png, pending: true);
        await UploadedAsync(server.Administrator, id, "de otra cuenta.png", Png, pending: true);
        var discarded = await UploadedAsync(agent, id, "descartado.png", Png, pending: true);
        Assert.Equal(HttpStatusCode.OK, (await RemoveAsync(agent, id, discarded)).Status);

        var mine = await ApiTests.Send(agent, HttpMethod.Get, $"{Cases}/{id}/attachments?pending=true");

        Assert.Equal(HttpStatusCode.OK, mine.Status);
        var items = mine.Body.GetProperty("data").EnumerateArray().ToArray();
        // Oldest first, each one removable by whoever left it, in the shape of every attachment.
        Assert.Equal([(first, "una.png", true), (second, "dos.png", true)],
            items.Select(f => (f.GetProperty("id").GetString()!, f.GetProperty("name").GetString()!, f.GetProperty("canRemove").GetBoolean())));
        Assert.Equal(
            ["by", "canRemove", "createdAt", "id", "isRemoved", "name", "removedAt", "removedBy", "size"],
            items[0].EnumerateObject().Select(p => p.Name).Order());
        // The list of the record keeps leaving them out.
        Assert.Equal(["del registro.png"], (await ListedAsync(agent, id)).Select(f => f.GetProperty("name").GetString()));
        // Asked with anything but "true" or "false", it is refused: never taken for the list of the record.
        var unclear = await ApiTests.Send(agent, HttpMethod.Get, $"{Cases}/{id}/attachments?pending=yes");
        Assert.Equal(HttpStatusCode.UnprocessableEntity, unclear.Status);
        Assert.Equal([("pending", "invalid_type")], Fields(unclear));
        // Without a session, nothing; in a record that is not seen, as if it did not exist.
        Assert.Equal(HttpStatusCode.Unauthorized, (await ApiTests.Send(server.App.Browser(), HttpMethod.Get, $"{Cases}/{id}/attachments?pending=true")).Status);
        var client = await server.AccountAsync("client", "Client");
        var unseen = await ApiTests.Send(client, HttpMethod.Get, $"{Cases}/{id}/attachments?pending=true");
        Assert.Equal((HttpStatusCode.NotFound, "not_found"), (unseen.Status, Code(unseen)));
    }

    [Fact]
    public async Task A_file_left_waiting_for_twenty_four_hours_is_gone_and_stops_counting()
    {
        await using var server = await Server.StartAsync();
        var id = await CreateAsync(server.Administrator);
        var kept = await UploadedAsync(server.Administrator, id, "del registro.png", Png);
        for (var i = 1; i <= 19; i++) await UploadedAsync(server.Administrator, id, $"en espera {i}.png", Png, pending: true);
        Assert.Equal(20, server.FilesOnDisk().Length);

        // One minute short of a day they are all still there.
        server.App.Clock.Advance(TimeSpan.FromHours(23) + TimeSpan.FromMinutes(59));
        await server.App.Attachments.PurgeExpiredAsync();
        Assert.Equal(20L, await server.StoredAsync());
        // A day without a request ended the session, which has nothing to do with the files: the administrator signs in again.
        var full = await UploadAsync(await server.App.AdministratorAsync(), id, "una más.png", Png);
        Assert.Equal("too_many_attachments", Code(full));

        // Past the day, the hourly cleaning takes them without anybody asking.
        server.App.Clock.Advance(TimeSpan.FromHours(2));
        await server.App.Attachments.Idle;

        Assert.Equal(1L, await server.StoredAsync());
        Assert.Equal(kept, Path.GetFileName(Assert.Single(server.FilesOnDisk())));
        Assert.Equal(HttpStatusCode.Created, (await UploadAsync(await server.App.AdministratorAsync(), id, "una más.png", Png)).Status);
    }

    // ---- 4.9 Listing and downloading ----

    [Theory]
    [InlineData("captura.png")]
    [InlineData("manual.pdf")]
    [InlineData("año \"nuevo\"; día.txt")]
    public async Task A_download_is_always_a_file_to_save_with_its_own_name_and_no_kind_a_browser_would_open(string name)
    {
        await using var server = await Server.StartAsync();
        var id = await CreateAsync(server.Administrator);
        var content = name.EndsWith(".png") ? Png : name.EndsWith(".pdf") ? Pdf : Text;
        var attachment = await UploadedAsync(server.Administrator, id, name, content);
        var reader = await server.AccountAsync("reader", "Reader");

        using var download = await DownloadAsync(reader, id, attachment);

        Assert.Equal(HttpStatusCode.OK, download.StatusCode);
        Assert.Equal(content, await download.Content.ReadAsByteArrayAsync());
        Assert.Equal("application/octet-stream", download.Content.Headers.ContentType?.ToString());
        var disposition = download.Content.Headers.ContentDisposition!;
        Assert.Equal("attachment", disposition.DispositionType);
        Assert.Equal(name, disposition.FileNameStar ?? disposition.FileName?.Trim('"'));
        Assert.Equal("nosniff", Assert.Single(download.Headers.GetValues("X-Content-Type-Options")));
        // Even a browser that opened it would run nothing of it.
        Assert.Equal("sandbox", Assert.Single(download.Headers.GetValues("Content-Security-Policy")));
        Assert.Equal("no-store", download.Headers.CacheControl?.ToString());
    }

    [Fact]
    public async Task The_attachments_of_a_record_are_listed_oldest_first_with_the_name_of_whoever_added_each()
    {
        await using var server = await Server.StartAsync();
        var agent = await server.AccountAsync("agent", "Agent");
        var id = await CreateAsync(server.Administrator);
        await UploadedAsync(server.Administrator, id, "primera.png", Png);
        await UploadedAsync(agent, id, "segunda.pdf", Pdf);
        var reader = await server.AccountAsync("reader", "Reader");

        var listed = await ListedAsync(reader, id);

        Assert.Equal(
            [("primera.png", OsmeApp.AdministratorName, (long)Png.Length), ("segunda.pdf", "agent Test", (long)Pdf.Length)],
            listed.Select(a => (a.GetProperty("name").GetString(), a.GetProperty("by").GetString(), a.GetProperty("size").GetInt64())));
        Assert.Equal(
            ["by", "canRemove", "createdAt", "id", "isRemoved", "name", "removedAt", "removedBy", "size"],
            listed[0].EnumerateObject().Select(p => p.Name).Order(StringComparer.Ordinal));
        Assert.DoesNotContain(OsmeApp.AdministratorUsername, listed[0].GetRawText());
    }

    [Fact]
    public async Task Without_a_session_nothing_is_listed_nor_downloaded_and_no_other_address_delivers_the_file()
    {
        await using var server = await Server.StartAsync();
        var id = await CreateAsync(server.Administrator);
        var attachment = await UploadedAsync(server.Administrator, id, "foto.png", Png);
        var nobody = server.App.Browser();

        var listed = await ApiTests.Send(nobody, HttpMethod.Get, $"{Cases}/{id}/attachments");
        using var downloaded = await DownloadAsync(nobody, id, attachment);

        Assert.Equal(HttpStatusCode.Unauthorized, listed.Status);
        Assert.Equal(HttpStatusCode.Unauthorized, downloaded.StatusCode);
        foreach (var address in new[] { $"/attachments/{attachment}", $"/data/attachments/{attachment}", $"/api/attachments/{attachment}", $"/{attachment}" })
        {
            using var other = await server.Administrator.GetAsync(address);
            Assert.NotEqual(Png, await other.Content.ReadAsByteArrayAsync());
        }
        // Nor through another record the account also sees.
        var another = await CreateAsync(server.Administrator);
        using var crossed = await DownloadAsync(server.Administrator, another, attachment);
        await AssertNotFoundAsync(crossed);
        // Nor one that never existed.
        using var unknown = await DownloadAsync(server.Administrator, id, Guid.NewGuid().ToString());
        await AssertNotFoundAsync(unknown);
    }

    [Fact]
    public async Task The_file_of_an_internal_note_does_not_exist_for_whoever_sees_only_its_own()
    {
        await using var server = await Server.StartAsync();
        var client = await server.AccountAsync("client", "Client");
        var agent = await server.AccountAsync("agent", "Agent");
        var advisor = await server.AccountAsync("advisor", "Advisor");
        var id = await CreateAsync(client);
        var secret = await UploadedAsync(agent, id, "entre nosotros.png", Png, pending: true);
        await PublishedAsync(agent, id, "Between us", [secret], isInternal: true);

        using var asked = await DownloadAsync(client, id, secret);
        var comments = await ApiTests.Send(client, HttpMethod.Get, $"{Cases}/{id}/comments");
        var removed = await RemoveAsync(client, id, secret);

        await AssertNotFoundAsync(asked);
        Assert.Empty(await ListedAsync(client, id));
        Assert.DoesNotContain("entre nosotros", comments.Body.GetRawText());
        Assert.Equal((HttpStatusCode.NotFound, "not_found"), (removed.Status, Code(removed)));
        // Whoever sees every record reads the note and takes its file.
        using var seen = await DownloadAsync(advisor, id, secret);
        Assert.Equal(Png, await seen.Content.ReadAsByteArrayAsync());
    }

    // ---- 4.11 Removing ----

    [Fact]
    public async Task Whoever_added_an_attachment_removes_it_and_it_leaves_a_mark_in_its_place()
    {
        await using var server = await Server.StartAsync();
        var client = await server.AccountAsync("client", "Client");
        var id = await CreateAsync(client);
        var attachment = await UploadedAsync(client, id, "me equivoqué.png", Png);
        const string stamp = "SELECT version || ' ' || updated_at FROM talk.\"case\"";
        var before = await server.Database.ScalarAsync<string>(stamp);
        server.App.Clock.MoveToSecond(TimeSpan.FromHours(1));

        var removed = await RemoveAsync(client, id, attachment);

        Assert.Equal(HttpStatusCode.OK, removed.Status);
        var mark = Assert.Single(await ListedAsync(client, id));
        Assert.True(mark.GetProperty("isRemoved").GetBoolean());
        Assert.Equal("client Test", mark.GetProperty("removedBy").GetString());
        Assert.Equal(server.App.Clock.Now, mark.GetProperty("removedAt").GetDateTimeOffset());
        // What it was called stays in the change log, not in its place.
        Assert.Equal(JsonValueKind.Null, mark.GetProperty("name").ValueKind);
        using var download = await DownloadAsync(client, id, attachment);
        await AssertNotFoundAsync(download);
        Assert.Empty(server.FilesOnDisk());
        Assert.Equal(before, await server.Database.ScalarAsync<string>(stamp));
        // Removing twice finds nothing to remove.
        Assert.Equal(HttpStatusCode.NotFound, (await RemoveAsync(client, id, attachment)).Status);
    }

    [Fact]
    public async Task Whoever_may_change_the_record_removes_the_attachment_of_another_and_whoever_only_comments_does_not()
    {
        await using var server = await Server.StartAsync();
        var client = await server.AccountAsync("client", "Client");
        var advisor = await server.AccountAsync("advisor", "Advisor");
        var editor = await server.AccountAsync("editor", "Editor");
        var id = await CreateAsync(client);
        var first = await UploadedAsync(client, id, "una.png", Png);
        var second = await UploadedAsync(advisor, id, "otra.png", Png);

        var byCommenter = await RemoveAsync(advisor, id, first);
        var byRequester = await RemoveAsync(client, id, second);
        Assert.Equal((HttpStatusCode.Forbidden, "forbidden"), (byCommenter.Status, Code(byCommenter)));
        Assert.Equal((HttpStatusCode.Forbidden, "forbidden"), (byRequester.Status, Code(byRequester)));
        Assert.Equal(2, server.FilesOnDisk().Length);
        // What was not removed keeps being downloaded.
        using (var still = await DownloadAsync(client, id, second)) Assert.Equal(Png, await still.Content.ReadAsByteArrayAsync());

        // Editor changes cases without commenting them: it removes any it sees.
        Assert.Equal(HttpStatusCode.OK, (await RemoveAsync(editor, id, first)).Status);
        Assert.Single(server.FilesOnDisk());
    }

    [Fact]
    public async Task Each_attachment_says_whether_whoever_asks_may_remove_it()
    {
        await using var server = await Server.StartAsync();
        var client = await server.AccountAsync("client", "Client");
        var advisor = await server.AccountAsync("advisor", "Advisor");
        var editor = await server.AccountAsync("editor", "Editor");
        var reader = await server.AccountAsync("reader", "Reader");
        var agent = await server.AccountAsync("agent", "Agent");
        var id = await CreateAsync(client);
        await UploadedAsync(client, id, "del cliente.png", Png);
        var waiting = await UploadAsync(advisor, id, "del asesor.png", Png, pending: true);
        // Whoever left a file waiting may discard it.
        Assert.True(waiting.Body.GetProperty("data").GetProperty("canRemove").GetBoolean());
        var comment = await PublishedAsync(advisor, id, "Mira", [waiting.Body.GetProperty("data").GetProperty("id").GetString()!]);
        Assert.True(comment.GetProperty("attachments")[0].GetProperty("canRemove").GetBoolean());

        async Task<(bool OfRecord, bool OfComment)> MayRemoveAsync(HttpClient browser)
        {
            var ofRecord = (await ListedAsync(browser, id))[0];
            var ofComment = (await ApiTests.Send(browser, HttpMethod.Get, $"{Cases}/{id}/comments")).Body
                .GetProperty("data").GetProperty("items")[0].GetProperty("attachments")[0];
            return (ofRecord.GetProperty("canRemove").GetBoolean(), ofComment.GetProperty("canRemove").GetBoolean());
        }

        // Its own, for whoever comments; any, for whoever changes the record; none, for whoever only reads.
        Assert.Equal((true, false), await MayRemoveAsync(client));
        Assert.Equal((false, true), await MayRemoveAsync(advisor));
        Assert.Equal((true, true), await MayRemoveAsync(editor));
        Assert.Equal((false, false), await MayRemoveAsync(reader));

        // Nothing is removed from a record in a final state, nor what was already removed.
        await CloseAsync(agent, id);
        Assert.Equal((false, false), await MayRemoveAsync(editor));
    }

    [Fact]
    public async Task Whoever_lost_the_permission_to_comment_no_longer_removes_what_it_added()
    {
        await using var server = await Server.StartAsync();
        var client = await server.AccountAsync("client", "Client");
        var id = await CreateAsync(client);
        var attachment = await UploadedAsync(client, id, "mía.png", Png);
        await server.Database.ScalarAsync<object>(
            "DELETE FROM core.role_permission WHERE permission = 'talk.case.comment' AND role_id = (SELECT id FROM core.role WHERE name = 'Client')");

        var refused = await RemoveAsync(client, id, attachment);

        Assert.Equal((HttpStatusCode.Forbidden, "forbidden"), (refused.Status, Code(refused)));
        Assert.Single(server.FilesOnDisk());
        using var still = await DownloadAsync(client, id, attachment);
        Assert.Equal(HttpStatusCode.OK, still.StatusCode);
        Assert.Equal(Png, await still.Content.ReadAsByteArrayAsync());
    }

    [Fact]
    public async Task Removing_the_only_attachment_of_a_comment_without_text_leaves_the_comment_with_the_mark()
    {
        await using var server = await Server.StartAsync();
        var id = await CreateAsync(server.Administrator);
        var file = await UploadedAsync(server.Administrator, id, "sola.png", Png, pending: true);
        await PublishedAsync(server.Administrator, id, null, [file]);

        Assert.Equal(HttpStatusCode.OK, (await RemoveAsync(server.Administrator, id, file)).Status);

        var comment = (await ApiTests.Send(server.Administrator, HttpMethod.Get, $"{Cases}/{id}/comments")).Body.GetProperty("data").GetProperty("items")[0];
        Assert.True(Assert.Single(comment.GetProperty("attachments").EnumerateArray().ToArray()).GetProperty("isRemoved").GetBoolean());
        Assert.Equal(1L, await server.Database.ScalarAsync<long>("SELECT count(*) FROM core.comment"));
    }
}
