// SPDX-License-Identifier: LGPL-3.0-or-later
using System.Net;
using System.Text.Json;

namespace Osme.Tests;

/// <summary>
/// Changing a record through the uniform API (specs/motor-de-documentos; change 0-3-1, decisions
/// 3, 4 and 15.1). gamma brings Worker (reads its own jobs, creates jobs) and Auditor (reads
/// every job and report); neither changes anything.
/// </summary>
public class DocumentUpdateTests
{
    private const string Jobs = "/api/docs/gamma.job";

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

        /// <summary>A role made by the customer, as the role editor would.</summary>
        public async Task RoleAsync(string name, params (string Key, string Scope)[] permissions) =>
            Assert.Equal(HttpStatusCode.Created, (await ApiTests.Send(Administrator, HttpMethod.Post, "/api/roles", new
            {
                name, permissions = permissions.Select(p => new { key = p.Key, scope = p.Scope }),
            })).Status);

        public async ValueTask DisposeAsync()
        {
            await App.DisposeAsync();
            await Database.DisposeAsync();
        }
    }

    private static async Task<JsonElement> CreateAsync(HttpClient browser, string title)
    {
        var created = await ApiTests.Send(browser, HttpMethod.Post, Jobs, new { title });
        Assert.Equal(HttpStatusCode.Created, created.Status);
        return created.Body.GetProperty("data");
    }

    private static string Id(JsonElement record) => record.GetProperty("id").GetString()!;

    private static Task<(HttpStatusCode Status, JsonElement Body)> PatchAsync(HttpClient browser, string id, object body) =>
        ApiTests.Send(browser, HttpMethod.Patch, $"{Jobs}/{id}", body);

    private static async Task<JsonElement> ReadAsync(HttpClient browser, string id) =>
        (await ApiTests.Send(browser, HttpMethod.Get, $"{Jobs}/{id}")).Body.GetProperty("data");

    private static string Code((HttpStatusCode Status, JsonElement Body) response) =>
        response.Body.GetProperty("error").GetProperty("code").GetString()!;

    private static (string?, string?)[] Fields((HttpStatusCode Status, JsonElement Body) response) =>
        [.. response.Body.GetProperty("error").GetProperty("fields").EnumerateArray()
            .Select(f => (f.GetProperty("field").GetString(), f.GetProperty("code").GetString()))];

    [Fact]
    public async Task Changing_a_field_answers_the_record_with_the_new_value_and_the_next_version()
    {
        await using var server = await Server.StartAsync();
        var job = await CreateAsync(server.Administrator, "Paint the door");
        Assert.Equal(1, job.GetProperty("version").GetInt32());

        var changed = await PatchAsync(server.Administrator, Id(job), new { title = "  Paint the gate ", version = 1 });

        Assert.Equal(HttpStatusCode.OK, changed.Status);
        var data = changed.Body.GetProperty("data");
        Assert.Equal(("Paint the gate", 2, Id(job)), (data.GetProperty("title").GetString(), data.GetProperty("version").GetInt32(), Id(data)));
        Assert.Equal(job.GetProperty("created_at").GetString(), data.GetProperty("created_at").GetString());
        Assert.Equal("Paint the gate", (await ReadAsync(server.Administrator, Id(job))).GetProperty("title").GetString());
    }

    [Fact]
    public async Task A_change_records_who_made_it_and_when_and_keeps_the_author()
    {
        await using var server = await Server.StartAsync();
        await server.RoleAsync("Fixer", ("gamma.job.read", "all"), ("gamma.job.update", "all"));
        var worker = await server.AccountAsync("worker", "Worker");
        var fixer = await server.AccountAsync("fixer", "Fixer");
        var job = await CreateAsync(worker, "Mine");
        server.App.Clock.Advance(TimeSpan.FromMinutes(5));

        Assert.Equal(HttpStatusCode.OK, (await PatchAsync(fixer, Id(job), new { title = "Fixed", version = 1 })).Status);

        Assert.Equal("worker>fixer", await server.Database.ScalarAsync<string>("""
            SELECT c.username || '>' || u.username FROM gamma.job j
            JOIN core.user_account c ON c.id = j.created_by JOIN core.user_account u ON u.id = j.updated_by
            """));
        // The instant of the change is the one of the clock of the server when it was made. Two things
        // done at the same instant of the clock are kept microseconds apart, in their order: hence the margin.
        Assert.True(await server.Database.ScalarAsync<bool>(
            "SELECT updated_at - created_at >= interval '5 minutes' - interval '1 millisecond' FROM gamma.job"));
    }

    [Fact]
    public async Task What_the_server_assigns_cannot_be_changed_by_the_caller()
    {
        await using var server = await Server.StartAsync();
        var job = await CreateAsync(server.Administrator, "Kept");
        var other = await server.Database.AddAccountAsync("other");

        var changed = await PatchAsync(server.Administrator, Id(job), new
        {
            title = "Changed", version = 1, id = Guid.CreateVersion7(), created_by = other, updated_by = other,
            company_id = Guid.CreateVersion7(), created_at = "2001-01-01T00:00:00Z",
        });

        Assert.Equal(HttpStatusCode.OK, changed.Status);
        Assert.Equal(Id(job), Id(changed.Body.GetProperty("data")));
        Assert.Equal(job.GetProperty("created_at").GetString(), changed.Body.GetProperty("data").GetProperty("created_at").GetString());
        Assert.Equal("admin,admin", await server.Database.ScalarAsync<string>("""
            SELECT c.username || ',' || u.username FROM gamma.job j
            JOIN core.user_account c ON c.id = j.created_by JOIN core.user_account u ON u.id = j.updated_by
            """));
        Assert.Equal(1L, await server.Database.ScalarAsync<long>("SELECT count(*) FROM gamma.job j JOIN core.company c ON c.id = j.company_id"));
    }

    [Theory]
    [InlineData("""{"title":"","version":1}""", "title", "required")]
    [InlineData("""{"title":null,"version":1}""", "title", "required")]
    [InlineData("""{"title":7,"version":1}""", "title", "invalid_type")]
    [InlineData("""{"color":"red","version":1}""", "color", "unknown_field")]
    [InlineData("""{"title":"No version"}""", "version", "required")]
    [InlineData("""{"title":"Text version","version":"1"}""", "version", "required")]
    public async Task A_change_that_breaks_the_declaration_is_refused_naming_the_field_and_stores_nothing(
        string body, string field, string code)
    {
        await using var server = await Server.StartAsync();
        var job = await CreateAsync(server.Administrator, "As it was");

        var refused = await PatchAsync(server.Administrator, Id(job), JsonSerializer.Deserialize<JsonElement>(body));

        Assert.Equal(HttpStatusCode.UnprocessableEntity, refused.Status);
        Assert.Equal("validation", Code(refused));
        Assert.Equal([(field, code)], Fields(refused));
        var after = await ReadAsync(server.Administrator, Id(job));
        Assert.Equal(("As it was", 1), (after.GetProperty("title").GetString(), after.GetProperty("version").GetInt32()));
    }

    [Theory]
    [InlineData("019a0000-0000-7000-8000-000000000000")]
    [InlineData("not-an-id")]
    public async Task Changing_a_record_that_does_not_exist_is_not_found(string id)
    {
        await using var server = await Server.StartAsync();

        var missing = await PatchAsync(server.Administrator, id, new { title = "Nothing", version = 1 });

        Assert.Equal((HttpStatusCode.NotFound, "not_found"), (missing.Status, Code(missing)));
    }

    [Fact]
    public async Task Seeing_without_the_permission_to_change_is_forbidden_and_stores_nothing()
    {
        await using var server = await Server.StartAsync();
        var worker = await server.AccountAsync("worker", "Worker");
        var auditor = await server.AccountAsync("auditor", "Auditor");
        var job = await CreateAsync(worker, "Mine");

        foreach (var browser in new[] { worker, auditor })
        {
            var refused = await PatchAsync(browser, Id(job), new { title = "Changed", version = 1 });
            Assert.Equal((HttpStatusCode.Forbidden, "forbidden"), (refused.Status, Code(refused)));
        }
        Assert.Equal("Mine", (await ReadAsync(worker, Id(job))).GetProperty("title").GetString());
        // A refused change leaves nothing in the log: only the creation is there.
        Assert.Equal("create", await server.Database.ScalarAsync<string>("SELECT string_agg(action, ',') FROM core.change_log WHERE document_key = 'gamma.job'"));
    }

    [Fact]
    public async Task With_the_scope_of_ones_own_somebody_elses_record_is_as_absent_as_one_that_does_not_exist()
    {
        await using var server = await Server.StartAsync();
        await server.RoleAsync("Own fixer", ("gamma.job.read", "own"), ("gamma.job.create", "all"), ("gamma.job.update", "all"));
        var first = await server.AccountAsync("first", "Own fixer");
        var second = await server.AccountAsync("second", "Own fixer");
        var mine = await CreateAsync(first, "Of the first");
        var theirs = await CreateAsync(second, "Of the second");

        var own = await PatchAsync(first, Id(mine), new { title = "Still mine", version = 1 });
        var foreign = await PatchAsync(first, Id(theirs), new { title = "Taken", version = 1 });

        Assert.Equal(HttpStatusCode.OK, own.Status);
        Assert.Equal((HttpStatusCode.NotFound, "not_found"), (foreign.Status, Code(foreign)));
        Assert.Equal(
            """{"ok":false,"data":null,"error":{"code":"not_found","fields":null}}""", foreign.Body.GetRawText());
        Assert.Equal("Of the second", (await ReadAsync(second, Id(theirs))).GetProperty("title").GetString());
    }

    [Fact]
    public async Task Without_a_session_a_change_says_only_that_one_is_missing()
    {
        await using var server = await Server.StartAsync();
        var job = await CreateAsync(server.Administrator, "Mine");

        var existing = await PatchAsync(server.App.Browser(), Id(job), new { title = "Changed", version = 1 });
        var missing = await PatchAsync(server.App.Browser(), "019a0000-0000-7000-8000-000000000000", new { title = "Changed", version = 1 });

        Assert.Equal(HttpStatusCode.Unauthorized, existing.Status);
        Assert.Equal(existing.Body.GetRawText(), missing.Body.GetRawText());
    }

    [Fact]
    public async Task The_second_to_save_over_an_old_version_is_refused_and_the_first_change_stays()
    {
        await using var server = await Server.StartAsync();
        var job = await CreateAsync(server.Administrator, "Read by two");

        var first = await PatchAsync(server.Administrator, Id(job), new { title = "From the first", version = 1 });
        var second = await PatchAsync(server.Administrator, Id(job), new { title = "From the second", version = 1 });

        Assert.Equal(HttpStatusCode.OK, first.Status);
        Assert.Equal((HttpStatusCode.Conflict, "conflict"), (second.Status, Code(second)));
        var after = await ReadAsync(server.Administrator, Id(job));
        Assert.Equal(("From the first", 2), (after.GetProperty("title").GetString(), after.GetProperty("version").GetInt32()));
    }

    [Fact]
    public async Task Of_two_changes_that_arrive_at_once_with_the_same_version_one_is_stored()
    {
        await using var server = await Server.StartAsync();
        var job = await CreateAsync(server.Administrator, "Raced");

        var answers = await Task.WhenAll(Enumerable.Range(0, 8).Select(i =>
            PatchAsync(server.Administrator, Id(job), new { title = $"Racer {i}", version = 1 })));

        Assert.Single(answers, a => a.Status == HttpStatusCode.OK);
        Assert.Equal(7, answers.Count(a => a.Status == HttpStatusCode.Conflict));
        Assert.Equal(2, (await ReadAsync(server.Administrator, Id(job))).GetProperty("version").GetInt32());
    }

    [Fact]
    public async Task A_change_with_the_same_values_stores_nothing_and_keeps_the_version()
    {
        await using var server = await Server.StartAsync();
        var job = await CreateAsync(server.Administrator, "Same");

        var same = await PatchAsync(server.Administrator, Id(job), new { title = " Same ", version = 1 });

        Assert.Equal(HttpStatusCode.OK, same.Status);
        Assert.Equal(1, same.Body.GetProperty("data").GetProperty("version").GetInt32());
        Assert.True(await server.Database.ScalarAsync<bool>("SELECT updated_at = created_at FROM gamma.job"));
    }

    [Fact]
    public async Task The_description_says_whether_the_account_can_change_the_document_and_read_its_history()
    {
        await using var server = await Server.StartAsync();
        var auditor = await server.AccountAsync("auditor", "Auditor");

        var forAdministrator = (await ApiTests.Send(server.Administrator, HttpMethod.Get, "/api/meta/gamma.job")).Body.GetProperty("data");
        var forAuditor = (await ApiTests.Send(auditor, HttpMethod.Get, "/api/meta/gamma.job")).Body.GetProperty("data");

        Assert.Equal((true, true), (forAdministrator.GetProperty("canUpdate").GetBoolean(), forAdministrator.GetProperty("canReadHistory").GetBoolean()));
        Assert.Equal((false, false), (forAuditor.GetProperty("canUpdate").GetBoolean(), forAuditor.GetProperty("canReadHistory").GetBoolean()));
    }
}
