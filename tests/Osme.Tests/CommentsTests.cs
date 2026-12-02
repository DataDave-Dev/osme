// SPDX-License-Identifier: LGPL-3.0-or-later
using System.Net;
using System.Text.Json;
using Osme.Core.Access;

namespace Osme.Tests;

/// <summary>
/// Comments and internal notes, kept by the core for any document that says it takes them
/// (specs/comentarios; change 0-3-3, decisions 1, 2, 5, 6, 8, 10, 14 and 16). talk brings the
/// case: Agent sees every case and comments them, Client only its own, Reader sees every case
/// without commenting, Advisor sees and comments without changing, Editor changes without
/// commenting.
/// </summary>
public class CommentsTests
{
    private const string Cases = "/api/docs/talk.case";

    private sealed record Server(TestDatabase Database, OsmeApp App, HttpClient Administrator) : IAsyncDisposable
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

        public async ValueTask DisposeAsync()
        {
            await App.DisposeAsync();
            await Database.DisposeAsync();
        }
    }

    private static async Task<string> CreateAsync(HttpClient browser, string document = Cases)
    {
        var created = await ApiTests.Send(browser, HttpMethod.Post, document, new { title = "A case" });
        Assert.True(created.Status == HttpStatusCode.Created, created.Body.GetRawText());
        return created.Body.GetProperty("data").GetProperty("id").GetString()!;
    }

    private static Task<(HttpStatusCode Status, JsonElement Body)> PublishAsync(HttpClient browser, string id, object body, string document = Cases) =>
        ApiTests.Send(browser, HttpMethod.Post, $"{document}/{id}/comments", body);

    private static async Task<JsonElement> PublishedAsync(HttpClient browser, string id, string text, bool isInternal = false)
    {
        var published = await PublishAsync(browser, id, new { body = text, @internal = isInternal });
        Assert.True(published.Status == HttpStatusCode.Created, published.Body.GetRawText());
        return published.Body.GetProperty("data");
    }

    private static Task<(HttpStatusCode Status, JsonElement Body)> ListAsync(HttpClient browser, string id, string document = Cases) =>
        ApiTests.Send(browser, HttpMethod.Get, $"{document}/{id}/comments");

    private static async Task<(string?[] Texts, bool HasMore)> ReadAsync(HttpClient browser, string id)
    {
        var listed = await ListAsync(browser, id);
        Assert.True(listed.Status == HttpStatusCode.OK, listed.Body.GetRawText());
        var data = listed.Body.GetProperty("data");
        return ([.. data.GetProperty("items").EnumerateArray().Select(c => c.GetProperty("body").GetString())], data.GetProperty("hasMore").GetBoolean());
    }

    /// <summary>What an account reads of a record, newest first, when there is nothing beyond it.</summary>
    private static async Task AssertReadAsync(HttpClient browser, string id, params string?[] expected)
    {
        var (texts, hasMore) = await ReadAsync(browser, id);
        Assert.Equal(expected, texts);
        Assert.False(hasMore);
    }

    private static string Code((HttpStatusCode Status, JsonElement Body) response) =>
        response.Body.GetProperty("error").GetProperty("code").GetString()!;

    private static (string?, string?)[] Fields((HttpStatusCode Status, JsonElement Body) response) =>
        [.. response.Body.GetProperty("error").GetProperty("fields").EnumerateArray()
            .Select(f => (f.GetProperty("field").GetString(), f.GetProperty("code").GetString()))];

    private static Task<long> StoredAsync(Server server) => server.Database.ScalarAsync<long>("SELECT count(*) FROM core.comment");

    // ---- 3.1 The table ----

    private const string Row = """
        INSERT INTO core.comment (id, document_key, record_id, body, created_at, created_by)
        SELECT gen_random_uuid(), 'sample.request', gen_random_uuid(), 'A comment', now(), id FROM core.user_account LIMIT 1
        """;

    [Theory]
    [InlineData("UPDATE core.comment SET body = 'tampered'")]
    [InlineData("UPDATE core.comment SET is_internal = NOT is_internal")]
    [InlineData("DELETE FROM core.comment")]
    [InlineData("TRUNCATE core.comment CASCADE")]
    public async Task The_database_refuses_to_change_delete_or_empty_the_comments(string tampering)
    {
        await using var db = await AccessDatabase.CreateAsync();
        await CoreSchema.EnsureAsync(db.Database.DataSource);
        await db.AddAccountAsync("someone");
        await db.Database.ScalarAsync<object>(Row);
        await db.Database.ScalarAsync<object>(Row);

        var refused = await Assert.ThrowsAsync<Npgsql.PostgresException>(() => db.Database.ScalarAsync<object>(tampering));

        Assert.Contains("append-only", refused.MessageText);
        Assert.Equal(2L, await db.Database.ScalarAsync<long>("SELECT count(*) FROM core.comment WHERE body = 'A comment' AND NOT is_internal"));
    }

    // ---- 3.3 Publishing ----

    [Fact]
    public async Task Whoever_may_comment_publishes_in_a_record_it_sees_as_itself_and_at_the_time_of_the_server()
    {
        await using var server = await Server.StartAsync();
        var agent = await server.AccountAsync("agent", "Agent");
        var id = await CreateAsync(agent);
        server.App.Clock.Now = new DateTimeOffset(2026, 12, 1, 9, 30, 0, TimeSpan.Zero);

        var published = await PublishAsync(agent, id, new
        {
            body = "First line\nsecond line", created_by = Guid.NewGuid(), created_at = "2001-01-01T00:00:00Z", by = "Somebody else",
        });

        Assert.Equal(HttpStatusCode.Created, published.Status);
        var comment = published.Body.GetProperty("data");
        Assert.Equal("First line\nsecond line", comment.GetProperty("body").GetString());
        Assert.False(comment.GetProperty("isInternal").GetBoolean());
        Assert.Equal("agent Test", comment.GetProperty("by").GetString());
        Assert.Equal(server.App.Clock.Now, comment.GetProperty("createdAt").GetDateTimeOffset());
        await AssertReadAsync(server.Administrator, id, "First line\nsecond line");
    }

    [Theory]
    [InlineData("")]
    [InlineData("   \n\t ")]
    public async Task A_comment_without_text_and_without_attachments_is_refused(string text)
    {
        await using var server = await Server.StartAsync();
        var id = await CreateAsync(server.Administrator);

        var refused = await PublishAsync(server.Administrator, id, new { body = text });
        var missing = await PublishAsync(server.Administrator, id, new { });

        Assert.Equal((HttpStatusCode.UnprocessableEntity, "validation"), (refused.Status, Code(refused)));
        Assert.Equal([("body", "empty_comment")], Fields(refused));
        Assert.Equal([("body", "empty_comment")], Fields(missing));
        Assert.Equal(0L, await StoredAsync(server));
    }

    [Fact]
    public async Task The_text_fits_up_to_ten_thousand_characters_and_not_one_more()
    {
        await using var server = await Server.StartAsync();
        var id = await CreateAsync(server.Administrator);

        var fits = await PublishAsync(server.Administrator, id, new { body = new string('a', 10_000) });
        var over = await PublishAsync(server.Administrator, id, new { body = new string('a', 10_001) });

        Assert.Equal(HttpStatusCode.Created, fits.Status);
        Assert.Equal(10_000, fits.Body.GetProperty("data").GetProperty("body").GetString()!.Length);
        Assert.Equal((HttpStatusCode.UnprocessableEntity, "validation"), (over.Status, Code(over)));
        Assert.Equal([("body", "too_long")], Fields(over));
        Assert.Equal(1L, await StoredAsync(server));
    }

    [Theory]
    [InlineData("{\"body\": 7}", "body")]
    [InlineData("{\"body\": \"A comment\", \"internal\": \"yes\"}", "internal")]
    public async Task A_text_or_a_mark_of_another_kind_is_refused_naming_it(string json, string field)
    {
        await using var server = await Server.StartAsync();
        var id = await CreateAsync(server.Administrator);

        var refused = await PublishAsync(server.Administrator, id, JsonDocument.Parse(json).RootElement);

        Assert.Equal((HttpStatusCode.UnprocessableEntity, "validation"), (refused.Status, Code(refused)));
        Assert.Equal([(field, "invalid_type")], Fields(refused));
        Assert.Equal(0L, await StoredAsync(server));
    }

    [Fact]
    public async Task Seeing_a_record_is_not_being_able_to_comment_it_and_changing_it_is_not_either()
    {
        await using var server = await Server.StartAsync();
        var id = await CreateAsync(server.Administrator);

        foreach (var (username, role) in new[] { ("reader", "Reader"), ("editor", "Editor") })
        {
            var refused = await PublishAsync(await server.AccountAsync(username, role), id, new { body = "A comment" });

            Assert.Equal((HttpStatusCode.Forbidden, "forbidden"), (refused.Status, Code(refused)));
        }
        Assert.Equal(0L, await StoredAsync(server));
    }

    [Fact]
    public async Task Commenting_does_not_let_change_the_record()
    {
        await using var server = await Server.StartAsync();
        var id = await CreateAsync(server.Administrator);
        var advisor = await server.AccountAsync("advisor", "Advisor");

        var published = await PublishAsync(advisor, id, new { body = "A comment" });
        var edited = await ApiTests.Send(advisor, HttpMethod.Patch, $"{Cases}/{id}", new { version = 1, title = "Changed" });

        Assert.Equal(HttpStatusCode.Created, published.Status);
        Assert.Equal((HttpStatusCode.Forbidden, "forbidden"), (edited.Status, Code(edited)));
    }

    [Fact]
    public async Task A_record_somebody_else_created_does_not_exist_for_whoever_sees_only_its_own()
    {
        await using var server = await Server.StartAsync();
        var theirs = await CreateAsync(server.Administrator);
        var client = await server.AccountAsync("client", "Client");

        var published = await PublishAsync(client, theirs, new { body = "A comment" });
        var listed = await ListAsync(client, theirs);
        var nowhere = await PublishAsync(client, Guid.NewGuid().ToString(), new { body = "A comment" });

        Assert.Equal((HttpStatusCode.NotFound, "not_found"), (published.Status, Code(published)));
        Assert.Equal((HttpStatusCode.NotFound, "not_found"), (listed.Status, Code(listed)));
        Assert.Equal(published.Body.GetRawText(), nowhere.Body.GetRawText());
        Assert.Equal(0L, await StoredAsync(server));
    }

    [Fact]
    public async Task A_document_that_does_not_take_comments_takes_none_from_anybody()
    {
        await using var server = await Server.StartAsync();
        var folder = await CreateAsync(server.Administrator, "/api/docs/talk.folder");
        var plain = await CreateAsync(server.Administrator, "/api/docs/talk.plain");

        foreach (var (document, id) in new[] { ("/api/docs/talk.folder", folder), ("/api/docs/talk.plain", plain) })
        {
            var published = await PublishAsync(server.Administrator, id, new { body = "A comment" }, document);
            var listed = await ListAsync(server.Administrator, id, document);

            Assert.Equal((HttpStatusCode.NotFound, "not_found"), (published.Status, Code(published)));
            Assert.Equal((HttpStatusCode.NotFound, "not_found"), (listed.Status, Code(listed)));
        }
        Assert.Equal(0L, await StoredAsync(server));
    }

    [Fact]
    public async Task A_document_that_takes_only_comments_takes_them()
    {
        await using var server = await Server.StartAsync();
        var memo = await CreateAsync(server.Administrator, "/api/docs/talk.memo");

        var published = await PublishAsync(server.Administrator, memo, new { body = "A comment" }, "/api/docs/talk.memo");

        Assert.Equal(HttpStatusCode.Created, published.Status);
    }

    [Fact]
    public async Task A_record_in_a_final_state_takes_no_comment_and_keeps_the_ones_it_had()
    {
        await using var server = await Server.StartAsync();
        var id = await CreateAsync(server.Administrator);
        await PublishedAsync(server.Administrator, id, "Before closing");
        foreach (var (version, status) in new[] { (1, "done"), (2, "closed") })
            Assert.Equal(HttpStatusCode.OK, (await ApiTests.Send(server.Administrator, HttpMethod.Patch, $"{Cases}/{id}", new { version, status })).Status);

        var refused = await PublishAsync(server.Administrator, id, new { body = "After closing" });

        Assert.Equal((HttpStatusCode.Conflict, "final"), (refused.Status, Code(refused)));
        await AssertReadAsync(server.Administrator, id, "Before closing");
    }

    [Fact]
    public async Task Commenting_is_not_editing_the_record()
    {
        await using var server = await Server.StartAsync();
        var id = await CreateAsync(server.Administrator);
        const string stamp = "SELECT version || ' ' || updated_at || ' ' || updated_by FROM talk.\"case\"";
        var before = await server.Database.ScalarAsync<string>(stamp);
        server.App.Clock.Now += TimeSpan.FromHours(1);

        await PublishedAsync(await server.AccountAsync("agent", "Agent"), id, "A comment");

        Assert.Equal(before, await server.Database.ScalarAsync<string>(stamp));
        // Whoever had the record open to edit it saves without being told it changed.
        var saved = await ApiTests.Send(server.Administrator, HttpMethod.Patch, $"{Cases}/{id}", new { version = 1, title = "Changed" });
        Assert.Equal(HttpStatusCode.OK, saved.Status);
    }

    [Fact]
    public async Task The_api_offers_no_way_to_change_or_delete_a_comment()
    {
        await using var server = await Server.StartAsync();
        var id = await CreateAsync(server.Administrator);
        var comment = (await PublishedAsync(server.Administrator, id, "As written")).GetProperty("id").GetString();

        foreach (var method in new[] { HttpMethod.Patch, HttpMethod.Put, HttpMethod.Delete })
            foreach (var path in new[] { $"{Cases}/{id}/comments/{comment}", $"{Cases}/{id}/comments" })
            {
                var refused = await ApiTests.Send(server.Administrator, method, path, new { body = "Changed", @internal = true });

                Assert.True(refused.Status is HttpStatusCode.NotFound or HttpStatusCode.MethodNotAllowed, $"{method} {path}: {refused.Status}");
            }
        await AssertReadAsync(server.Administrator, id, "As written");
    }

    // ---- 3.5 Reading, and internal notes ----

    [Fact]
    public async Task The_comments_of_a_record_come_newest_first_to_whoever_sees_it_even_without_commenting()
    {
        await using var server = await Server.StartAsync();
        var id = await CreateAsync(server.Administrator);
        await PublishedAsync(server.Administrator, id, "First");
        await PublishedAsync(server.Administrator, id, "Second");
        var reader = await server.AccountAsync("reader", "Reader");

        await AssertReadAsync(reader, id, "Second", "First");
    }

    [Fact]
    public async Task Of_whoever_commented_only_the_name_is_delivered()
    {
        await using var server = await Server.StartAsync();
        var id = await CreateAsync(server.Administrator);
        await PublishedAsync(server.Administrator, id, "A comment");

        var comment = (await ListAsync(server.Administrator, id)).Body.GetProperty("data").GetProperty("items")[0];

        Assert.Equal(OsmeApp.AdministratorName, comment.GetProperty("by").GetString());
        Assert.Equal(
            ["attachments", "body", "by", "createdAt", "id", "isInternal"],
            comment.EnumerateObject().Select(p => p.Name).Order(StringComparer.Ordinal));
        Assert.DoesNotContain(OsmeApp.AdministratorUsername, comment.GetRawText());
    }

    [Fact]
    public async Task Only_the_two_hundred_newest_comments_are_delivered_and_the_answer_says_there_are_more()
    {
        await using var server = await Server.StartAsync();
        var id = await CreateAsync(server.Administrator);
        for (var i = 1; i <= 201; i++) await PublishedAsync(server.Administrator, id, $"Comment {i}");

        var (texts, hasMore) = await ReadAsync(server.Administrator, id);

        Assert.Equal(200, texts.Length);
        Assert.Equal(("Comment 201", "Comment 2"), (texts[0], texts[^1]));
        Assert.True(hasMore);
    }

    [Fact]
    public async Task Without_a_session_no_comment_is_delivered_nor_taken()
    {
        await using var server = await Server.StartAsync();
        var id = await CreateAsync(server.Administrator);
        await PublishedAsync(server.Administrator, id, "A comment");
        var nobody = server.App.Browser();

        var listed = await ListAsync(nobody, id);
        var published = await PublishAsync(nobody, id, new { body = "Another" });

        Assert.Equal(HttpStatusCode.Unauthorized, listed.Status);
        Assert.Equal(HttpStatusCode.Unauthorized, published.Status);
        Assert.DoesNotContain("A comment", listed.Body.GetRawText());
        Assert.Equal(1L, await StoredAsync(server));
    }

    [Fact]
    public async Task Whoever_sees_every_record_leaves_and_reads_internal_notes_also_without_changing_records()
    {
        await using var server = await Server.StartAsync();
        var id = await CreateAsync(server.Administrator);
        var advisor = await server.AccountAsync("advisor", "Advisor");
        var reader = await server.AccountAsync("reader", "Reader");

        var note = await PublishedAsync(advisor, id, "Between us", isInternal: true);

        Assert.True(note.GetProperty("isInternal").GetBoolean());
        var read = (await ListAsync(reader, id)).Body.GetProperty("data").GetProperty("items")[0];
        Assert.Equal(("Between us", true), (read.GetProperty("body").GetString(), read.GetProperty("isInternal").GetBoolean()));
    }

    [Fact]
    public async Task For_whoever_sees_only_its_own_an_internal_note_does_not_exist()
    {
        await using var server = await Server.StartAsync();
        var client = await server.AccountAsync("client", "Client");
        var agent = await server.AccountAsync("agent", "Agent");
        var id = await CreateAsync(client);
        await PublishedAsync(agent, id, "For everybody");
        await PublishedAsync(agent, id, "Between us", isInternal: true);

        var listed = await ListAsync(client, id);

        await AssertReadAsync(client, id, "For everybody");
        Assert.DoesNotContain("Between us", listed.Body.GetRawText());
        await AssertReadAsync(agent, id, "Between us", "For everybody");
    }

    [Fact]
    public async Task Whoever_sees_only_its_own_cannot_leave_an_internal_note_not_even_as_a_comment()
    {
        await using var server = await Server.StartAsync();
        var client = await server.AccountAsync("client", "Client");
        var id = await CreateAsync(client);

        var refused = await PublishAsync(client, id, new { body = "Between us", @internal = true });

        Assert.Equal((HttpStatusCode.Forbidden, "forbidden"), (refused.Status, Code(refused)));
        Assert.Equal(0L, await StoredAsync(server));
    }

    [Fact]
    public async Task What_is_not_seen_is_not_counted_when_saying_whether_there_are_more()
    {
        await using var server = await Server.StartAsync();
        var client = await server.AccountAsync("client", "Client");
        var agent = await server.AccountAsync("agent", "Agent");
        var id = await CreateAsync(client);
        for (var i = 1; i <= 200; i++) await PublishedAsync(agent, id, $"Comment {i}");
        await PublishedAsync(agent, id, "Between us", isInternal: true);

        var (seen, clientHasMore) = await ReadAsync(client, id);
        var (all, agentHasMore) = await ReadAsync(agent, id);

        Assert.Equal((200, "Comment 200", false), (seen.Length, seen[0], clientHasMore));
        Assert.Equal((200, "Between us", true), (all.Length, all[0], agentHasMore));
    }
}
