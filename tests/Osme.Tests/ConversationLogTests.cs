// SPDX-License-Identifier: LGPL-3.0-or-later
using System.IO.Compression;
using System.Net;
using System.Text;
using System.Text.Json;
using Npgsql;
using Osme.Core.Documents;
using static Osme.Tests.AttachmentsTests;

namespace Osme.Tests;

/// <summary>
/// What a comment, an attachment and its removal leave in the change log, and who is told
/// (specs/bitacora-de-cambios; change 0-3-3, decisions 9, 21.10 and 22). On the talk package.
/// </summary>
public class ConversationLogTests
{
    private const string Cases = "/api/docs/talk.case";
    private const string Secret = "Texto que la bitácora no guarda";

    /// <summary>The movements of a record, oldest first, as the base keeps them.</summary>
    private static async Task<JsonElement[]> LoggedAsync(Server server, string id)
    {
        var rows = await server.Database.ScalarAsync<string>($"""
            SELECT coalesce(json_agg(json_build_object('action', action, 'changes', changes, 'by', user_account_id, 'at', occurred_at) ORDER BY occurred_at, id), '[]')::text
            FROM core.change_log WHERE record_id = '{Guid.Parse(id)}'
            """);
        return [.. JsonDocument.Parse(rows!).RootElement.EnumerateArray()];
    }

    private static string[] Actions(IEnumerable<JsonElement> entries) => [.. entries.Select(e => e.GetProperty("action").GetString()!)];

    /// <summary>The one change of a movement, as (field, old, new, size, internal).</summary>
    private static (string?, string?, string?, long?, bool) Change(JsonElement entry)
    {
        var change = Assert.Single(entry.GetProperty("changes").EnumerateArray().ToArray());
        return (
            change.GetProperty("field").GetString(), change.GetProperty("old").GetString(), change.GetProperty("new").GetString(),
            change.TryGetProperty("size", out var size) ? size.GetInt64() : null,
            change.TryGetProperty("internal", out var mark) && mark.GetBoolean());
    }

    private static async Task<JsonElement[]> HistoryAsync(HttpClient browser, string id)
    {
        var history = await ApiTests.Send(browser, HttpMethod.Get, $"{Cases}/{id}/history");
        Assert.True(history.Status == HttpStatusCode.OK, history.Body.GetRawText());
        return [.. history.Body.GetProperty("data").EnumerateArray()];
    }

    // ---- 5.1 A base that already exists ----

    [Fact]
    public async Task A_base_made_before_takes_the_three_new_actions_after_the_start_and_still_refuses_every_change()
    {
        await using var server = await Server.StartAsync();
        const string insert = """
            INSERT INTO core.change_log (id, occurred_at, document_key, record_id, action, changes)
            VALUES (gen_random_uuid(), now(), 'talk.case', gen_random_uuid(), '{0}', '[]')
            """;
        // As the change 0-3-1 left it: only altas and editions.
        await server.Database.ScalarAsync<object>("""
            ALTER TABLE core.change_log DROP CONSTRAINT ck_change_log__action;
            ALTER TABLE core.change_log ADD CONSTRAINT ck_change_log__action CHECK (action IN ('create', 'update'));
            """);
        await Assert.ThrowsAsync<PostgresException>(() => server.Database.ScalarAsync<object>(string.Format(insert, "comment")));

        await using var restarted = new OsmeApp(server.Database.ConnectionString, Repo.TalkPackages);
        _ = restarted.Attachments; // starts it

        foreach (var action in new[] { "create", "update", "comment", "attach", "detach" })
            await server.Database.ScalarAsync<object>(string.Format(insert, action));
        await Assert.ThrowsAsync<PostgresException>(() => server.Database.ScalarAsync<object>(string.Format(insert, "other")));
        foreach (var change in new[] { "UPDATE core.change_log SET action = 'update'", "DELETE FROM core.change_log", "TRUNCATE core.change_log" })
        {
            var refused = await Assert.ThrowsAsync<PostgresException>(() => server.Database.ScalarAsync<object>(change));
            Assert.Contains("append-only", refused.MessageText);
        }
    }

    // ---- 5.2 What is written ----

    [Fact]
    public async Task A_comment_an_attachment_and_its_removal_each_leave_a_movement_without_the_text()
    {
        await using var server = await Server.StartAsync();
        var agent = await server.AccountAsync("agent", "Agent");
        var id = await CreateAsync(agent);

        await PublishedAsync(agent, id, Secret, []);
        var file = await UploadedAsync(agent, id, "foto.png", Png);
        Assert.Equal(HttpStatusCode.OK, (await RemoveAsync(agent, id, file)).Status);

        var logged = await LoggedAsync(server, id);
        Assert.Equal(["create", "comment", "attach", "detach"], Actions(logged));
        Assert.Equal(("comment", null, "public", null, false), Change(logged[1]));
        Assert.Equal(("attachment", null, "foto.png", (long)Png.Length, false), Change(logged[2]));
        Assert.Equal(("attachment", "foto.png", null, (long)Png.Length, false), Change(logged[3]));
        // Who did it is who was signed in, each time.
        Assert.Single(logged.Select(e => e.GetProperty("by").GetString()).Distinct());
        // When: the instant of the clock of the server, each one after the one before.
        var instants = logged.Select(e => e.GetProperty("at").GetDateTimeOffset()).ToArray();
        Assert.All(instants, at => Assert.InRange(at - server.App.Clock.GetUtcNow(), TimeSpan.FromSeconds(-1), TimeSpan.FromSeconds(1)));
        Assert.Equal(instants.Distinct().Order(), instants);
        Assert.DoesNotContain(Secret, string.Concat(logged.Select(e => e.GetRawText())));
    }

    [Fact]
    public async Task The_files_of_a_comment_leave_nothing_while_they_wait_and_one_movement_each_when_it_is_published()
    {
        await using var server = await Server.StartAsync();
        var agent = await server.AccountAsync("agent", "Agent");
        var id = await CreateAsync(agent);
        var first = await UploadedAsync(agent, id, "una.png", Png, pending: true);
        var second = await UploadedAsync(agent, id, "otra.png", Png, pending: true);
        Assert.Equal(["create"], Actions(await LoggedAsync(server, id)));

        await PublishedAsync(agent, id, Secret, [first, second], isInternal: true);

        var logged = await LoggedAsync(server, id);
        Assert.Equal(["create", "comment", "attach", "attach"], Actions(logged));
        Assert.Equal(("comment", null, "internal", null, false), Change(logged[1]));
        Assert.Equal(("attachment", null, "una.png", (long)Png.Length, true), Change(logged[2]));
        Assert.Equal(("attachment", null, "otra.png", (long)Png.Length, true), Change(logged[3]));

        // Removing the file of an internal note is as internal as the note.
        Assert.Equal(HttpStatusCode.OK, (await RemoveAsync(agent, id, first)).Status);
        Assert.Equal(("attachment", "una.png", null, (long)Png.Length, true), Change((await LoggedAsync(server, id))[4]));
    }

    [Fact]
    public async Task What_is_refused_leaves_no_movement()
    {
        await using var server = await Server.StartAsync();
        var agent = await server.AccountAsync("agent", "Agent");
        var reader = await server.AccountAsync("reader", "Reader");
        var client = await server.AccountAsync("client", "Client");
        var id = await CreateAsync(agent);
        var waiting = await UploadedAsync(agent, id, "de otro.png", Png, pending: true);

        Assert.Equal(HttpStatusCode.Forbidden, (await PublishAsync(reader, id, "No", [])).Status);
        Assert.Equal(HttpStatusCode.Forbidden, (await UploadAsync(reader, id, "no.png", Png)).Status);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await PublishAsync(agent, id, "  ", [])).Status);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await UploadAsync(agent, id, "programa.exe", Png)).Status);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await PublishAsync(server.Administrator, id, "Con el de otro", [waiting])).Status);
        Assert.Equal(HttpStatusCode.NotFound, (await PublishAsync(client, id, "Ajeno", [])).Status);
        Assert.Equal(HttpStatusCode.NotFound, (await RemoveAsync(agent, id, Guid.NewGuid().ToString())).Status);
        var kept = await UploadedAsync(agent, id, "queda.png", Png);
        await CloseAsync(agent, id);
        var before = await LoggedAsync(server, id);
        Assert.Equal(HttpStatusCode.Conflict, (await PublishAsync(agent, id, "Tarde", [])).Status);
        Assert.Equal(HttpStatusCode.Conflict, (await UploadAsync(agent, id, "tarde.png", Png)).Status);
        Assert.Equal(HttpStatusCode.Conflict, (await RemoveAsync(agent, id, kept)).Status);

        var logged = await LoggedAsync(server, id);
        Assert.Equal(["create", "attach", "update", "update"], Actions(logged));
        Assert.Equal(before.Length, logged.Length);
    }

    [Fact]
    public async Task What_is_refused_for_lack_of_room_leaves_no_movement()
    {
        await using var server = await Server.StartAsync();
        var agent = await server.AccountAsync("agent", "Agent");
        var full = await CreateAsync(agent);
        for (var i = 1; i <= 20; i++) await UploadedAsync(agent, full, $"foto {i}.png", Png);
        var crowded = await CreateAsync(agent);
        var six = new List<string>();
        for (var i = 1; i <= 6; i++) six.Add(await UploadedAsync(agent, crowded, $"foto {i}.png", Png, pending: true));

        Assert.Equal("too_many_attachments", Code(await UploadAsync(agent, full, "la 21.png", Png)));
        Assert.Equal("too_many_attachments", Code(await PublishAsync(agent, crowded, "Con seis", [.. six])));

        var (ofFull, ofCrowded) = (Actions(await LoggedAsync(server, full)), Actions(await LoggedAsync(server, crowded)));
        Assert.Equal(["create", .. Enumerable.Repeat("attach", 20)], ofFull);
        Assert.Equal(["create"], ofCrowded);
    }

    [Fact]
    public async Task A_file_left_waiting_that_is_discarded_or_expires_never_leaves_a_movement()
    {
        await using var server = await Server.StartAsync();
        var id = await CreateAsync(server.Administrator);
        var discarded = await UploadedAsync(server.Administrator, id, "descartado.png", Png, pending: true);
        await UploadedAsync(server.Administrator, id, "caduca.png", Png, pending: true);

        Assert.Equal(HttpStatusCode.OK, (await RemoveAsync(server.Administrator, id, discarded)).Status);
        server.App.Clock.Advance(TimeSpan.FromHours(25));
        await server.App.Attachments.Idle;

        Assert.Equal(0L, await server.StoredAsync());
        Assert.Equal(["create"], Actions(await LoggedAsync(server, id)));
    }

    // ---- 5.2 Who is told ----

    [Fact]
    public async Task The_history_keeps_what_is_of_an_internal_note_from_whoever_sees_only_its_own_and_marks_it_for_the_rest()
    {
        await using var server = await Server.StartAsync();
        var watcher = await server.AccountAsync("watcher", "Watcher");
        var agent = await server.AccountAsync("agent", "Agent");
        var id = await CreateAsync(watcher);
        await PublishedAsync(watcher, id, "Does not work", []);
        var file = await UploadedAsync(agent, id, "entre nosotros.png", Png, pending: true);
        await PublishedAsync(agent, id, Secret, [file], isInternal: true);
        Assert.Equal(HttpStatusCode.OK, (await RemoveAsync(agent, id, file)).Status);

        var own = await HistoryAsync(watcher, id);
        var all = await HistoryAsync(agent, id);

        Assert.Equal(["comment", "create"], Actions(own));
        Assert.DoesNotContain("entre nosotros", string.Concat(own.Select(e => e.GetRawText())));
        Assert.All(own, entry => Assert.False(entry.GetProperty("isInternal").GetBoolean()));
        Assert.Equal(["detach", "attach", "comment", "comment", "create"], Actions(all));
        Assert.Equal([true, true, true, false, false], all.Select(e => e.GetProperty("isInternal").GetBoolean()));
        Assert.DoesNotContain(Secret, string.Concat(all.Select(e => e.GetRawText())));
    }

    [Fact]
    public async Task What_is_of_an_internal_note_does_not_count_towards_the_limit_of_whoever_does_not_see_it()
    {
        await using var server = await Server.StartAsync();
        var agent = await server.AccountAsync("agent", "Agent");
        var id = await CreateAsync(agent);
        await PublishedAsync(agent, id, "Seen by all", []);
        for (var i = 0; i < 3; i++) await PublishedAsync(agent, id, Secret, [], isInternal: true);
        var log = new ChangeLog(server.Database.DataSource);

        var withThem = await log.ListAsync(new ChangeLogFilter("talk.case", Guid.Parse(id)), limit: 2);
        var withoutThem = await log.ListAsync(new ChangeLogFilter("talk.case", Guid.Parse(id), WithInternal: false), limit: 2);

        Assert.All(withThem, entry => Assert.True(entry.IsInternal));
        Assert.Equal(["comment", "create"], withoutThem.Select(e => e.Action));
        Assert.All(withoutThem, entry => Assert.False(entry.IsInternal));
    }

    [Fact]
    public async Task The_change_log_view_and_its_two_exports_show_that_it_happened_and_never_the_text()
    {
        await using var server = await Server.StartAsync();
        var id = await CreateAsync(server.Administrator);
        var file = await UploadedAsync(server.Administrator, id, "entre nosotros.png", Png, pending: true);
        await PublishedAsync(server.Administrator, id, Secret, [file], isInternal: true);
        await PublishedAsync(server.Administrator, id, Secret, []);
        Assert.Equal(HttpStatusCode.OK, (await RemoveAsync(server.Administrator, id, file)).Status);

        var view = await ApiTests.Send(server.Administrator, HttpMethod.Get, "/api/change-log");
        var csv = await server.Administrator.GetStringAsync("/api/change-log/export");
        var xlsx = await server.Administrator.GetByteArrayAsync("/api/change-log/export.xlsx");

        // Newest first: the removal, the public comment, the file of the note, the note, the alta.
        var shown = view.Body.GetProperty("data").GetProperty("entries").EnumerateArray()
            .Select(e => (e.GetProperty("action").GetString(), e.GetProperty("changes").EnumerateArray().Select(c =>
                (c.GetProperty("label").GetString(), c.GetProperty("old").GetString(), c.GetProperty("new").GetString())).FirstOrDefault()))
            .Take(4).ToArray();
        Assert.Equal(
            [
                ("detach", ("Adjunto", "entre nosotros.png (64 B)", null)),
                ("comment", ("Comentario", null, "Público")),
                ("attach", ("Adjunto", null, "entre nosotros.png (64 B)")),
                ("comment", ("Comentario", null, "Nota interna")),
            ],
            shown);
        Assert.DoesNotContain(Secret, view.Body.GetRawText());

        foreach (var text in new[] { "\"Comentario\",\"Comentario\",\"\",\"Nota interna\"", "\"Adjunto\",\"Adjunto\",\"\",\"entre nosotros.png (64 B)\"", "\"Adjunto quitado\",\"Adjunto\",\"entre nosotros.png (64 B)\",\"\"" })
            Assert.Contains(text, csv);
        Assert.DoesNotContain(Secret, csv);

        var book = new StringBuilder();
        using (var archive = new ZipArchive(new MemoryStream(xlsx)))
            foreach (var entry in archive.Entries.Where(e => e.FullName.EndsWith(".xml")))
            {
                using var part = new StreamReader(entry.Open());
                book.Append(part.ReadToEnd());
            }
        foreach (var text in new[] { "Adjunto quitado", "Nota interna", "Público", "entre nosotros.png (64 B)" }) Assert.Contains(text, book.ToString());
        Assert.DoesNotContain(Secret, book.ToString());
    }
}
