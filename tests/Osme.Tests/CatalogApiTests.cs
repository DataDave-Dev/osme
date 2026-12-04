// SPDX-License-Identifier: LGPL-3.0-or-later
using System.Net;
using System.Text.Json;

namespace Osme.Tests;

/// <summary>
/// A catalog and a reference to it through the uniform API (specs/catalogos; specs/motor-de-documentos,
/// "Un campo puede apuntar a un valor de un catálogo"; specs/permisos-por-modulo; change 0-3-2).
/// shelf brings Keeper (runs kind and item), Clerk (works with items, nothing on the catalog),
/// Visitor (sees items), Lister (sees the catalog) and Adder (sees it and adds to it).
/// </summary>
public class CatalogApiTests
{
    private const string Kinds = "/api/docs/shelf.kind";
    private const string Items = "/api/docs/shelf.item";
    private const string Offered = "/api/docs/shelf.item/fields/kind_id/values";

    private sealed record Server(TestDatabase Database, OsmeApp App, HttpClient Administrator) : IAsyncDisposable
    {
        public static async Task<Server> StartAsync()
        {
            var database = await TestDatabase.CreateAsync();
            var app = new OsmeApp(database.ConnectionString, Repo.ShelfPackages);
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

    private static string Id(JsonElement record) => record.GetProperty("id").GetString()!;
    private static int Version(JsonElement record) => record.GetProperty("version").GetInt32();
    private static string Code((HttpStatusCode Status, JsonElement Body) response) =>
        response.Body.GetProperty("error").GetProperty("code").GetString()!;

    private static (string?, string?)[] Fields((HttpStatusCode Status, JsonElement Body) response) =>
        [.. response.Body.GetProperty("error").GetProperty("fields").EnumerateArray()
            .Select(f => (f.GetProperty("field").GetString(), f.GetProperty("code").GetString()))];

    private static async Task<JsonElement[]> ListAsync(HttpClient browser, string url = Kinds) =>
        [.. (await ApiTests.Send(browser, HttpMethod.Get, url)).Body.GetProperty("data").EnumerateArray()];

    private static async Task<string[]> NamesAsync(HttpClient browser) =>
        [.. (await ListAsync(browser)).Select(v => v.GetProperty("name").GetString()!)];

    private static async Task<JsonElement> KindAsync(HttpClient browser, string name) =>
        (await ListAsync(browser)).Single(v => v.GetProperty("name").GetString() == name);

    private static Task<(HttpStatusCode Status, JsonElement Body)> AddAsync(HttpClient browser, string? name, string tone = "neutral") =>
        ApiTests.Send(browser, HttpMethod.Post, Kinds, new { name, tone });

    private static Task<(HttpStatusCode Status, JsonElement Body)> ActAsync(
        HttpClient browser, JsonElement value, string action, string? direction = null) =>
        ApiTests.Send(browser, HttpMethod.Post, $"{Kinds}/{Id(value)}/{action}",
            direction is null ? new { version = Version(value) } : new { version = Version(value), direction });

    private static async Task<JsonElement> DoneAsync(HttpClient browser, string name, string action, string? direction = null)
    {
        var done = await ActAsync(browser, await KindAsync(browser, name), action, direction);
        Assert.Equal(HttpStatusCode.OK, done.Status);
        return done.Body.GetProperty("data");
    }

    private static Task<(HttpStatusCode Status, JsonElement Body)> NewItemAsync(HttpClient browser, object body) =>
        ApiTests.Send(browser, HttpMethod.Post, Items, body);

    private static async Task<JsonElement[]> HistoryAsync(HttpClient browser, string id) =>
        [.. (await ApiTests.Send(browser, HttpMethod.Get, $"{Kinds}/{id}/history")).Body.GetProperty("data").EnumerateArray()];

    private static (string?, string?, string?) Change(JsonElement entry) =>
        (entry.GetProperty("changes")[0].GetProperty("field").GetString(),
         entry.GetProperty("changes")[0].GetProperty("old").GetString(),
         entry.GetProperty("changes")[0].GetProperty("new").GetString());

    // ---- The name of a value is never repeated

    [Theory]
    [InlineData("Small")]
    [InlineData("SMALL")]
    [InlineData("  small  ")]
    public async Task A_name_the_catalog_already_has_is_refused_letter_case_and_spaces_aside(string name)
    {
        await using var server = await Server.StartAsync();

        var refused = await AddAsync(server.Administrator, name);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, refused.Status);
        Assert.Equal([("name", "name_taken")], Fields(refused));
        Assert.Equal(3, (await ListAsync(server.Administrator)).Length);
    }

    [Fact]
    public async Task The_name_of_a_deactivated_value_is_still_taken()
    {
        await using var server = await Server.StartAsync();
        await DoneAsync(server.Administrator, "Small", "deactivate");

        Assert.Equal([("name", "name_taken")], Fields(await AddAsync(server.Administrator, "small")));
    }

    [Fact]
    public async Task Renaming_a_value_to_the_name_of_another_is_refused_and_to_its_own_name_in_other_case_is_not()
    {
        await using var server = await Server.StartAsync();
        var small = await KindAsync(server.Administrator, "Small");

        var refused = await ApiTests.Send(server.Administrator, HttpMethod.Patch, $"{Kinds}/{Id(small)}", new { name = "BIG", version = 1 });
        var own = await ApiTests.Send(server.Administrator, HttpMethod.Patch, $"{Kinds}/{Id(small)}", new { name = "SMALL", version = 1 });

        Assert.Equal([("name", "name_taken")], Fields(refused));
        Assert.Equal((HttpStatusCode.OK, "SMALL"), (own.Status, own.Body.GetProperty("data").GetProperty("name").GetString()));
    }

    [Fact]
    public async Task Two_values_added_at_once_with_one_name_leave_a_single_one()
    {
        await using var server = await Server.StartAsync();

        var added = await Task.WhenAll(Enumerable.Range(0, 6).Select(_ => AddAsync(server.Administrator, "Twin")));

        Assert.Equal(1, added.Count(a => a.Status == HttpStatusCode.Created));
        Assert.All(added.Where(a => a.Status != HttpStatusCode.Created), a => Assert.Equal([("name", "name_taken")], Fields(a)));
        // Each one in its own place.
        var positions = (await ListAsync(server.Administrator)).Select(v => v.GetProperty("position").GetInt32());
        Assert.Equal([1, 2, 3, 4], positions);
    }

    [Fact]
    public async Task A_name_is_stored_without_the_spaces_around_and_with_single_ones_inside()
    {
        await using var server = await Server.StartAsync();

        var added = await AddAsync(server.Administrator, "  Very \t  odd   one ");

        Assert.Equal("Very odd one", added.Body.GetProperty("data").GetProperty("name").GetString());
        Assert.Equal([("name", "name_taken")], Fields(await AddAsync(server.Administrator, "very  odd one")));
    }

    [Fact]
    public async Task A_name_over_the_maximum_of_the_catalog_or_empty_is_refused()
    {
        await using var server = await Server.StartAsync();

        var tooLong = await AddAsync(server.Administrator, new string('a', 21));
        var atMaximum = await AddAsync(server.Administrator, new string('b', 20));
        var empty = await AddAsync(server.Administrator, "   ");

        Assert.Equal([("name", "too_long")], Fields(tooLong));
        Assert.Equal(20, tooLong.Body.GetProperty("error").GetProperty("fields")[0].GetProperty("maxLength").GetInt32());
        Assert.Equal(HttpStatusCode.Created, atMaximum.Status);
        Assert.Equal([("name", "required")], Fields(empty));
    }

    [Fact]
    public async Task A_new_value_is_born_active_last_and_not_default_whatever_is_sent()
    {
        await using var server = await Server.StartAsync();

        var added = await ApiTests.Send(server.Administrator, HttpMethod.Post, Kinds, new { name = "Odd", tone = "neutral" });
        var forced = await ApiTests.Send(server.Administrator, HttpMethod.Post, Kinds,
            new { name = "Forced", tone = "neutral", is_default = "true", position = "1", is_active = "false" });

        var value = added.Body.GetProperty("data");
        Assert.Equal(
            (true, false, 4),
            (value.GetProperty("is_active").GetBoolean(), value.GetProperty("is_default").GetBoolean(), value.GetProperty("position").GetInt32()));
        // What the engine keeps of a value is not a field anyone sends.
        Assert.Equal(HttpStatusCode.UnprocessableEntity, forced.Status);
        Assert.Equal(
            [("is_active", "unknown_field"), ("is_default", "unknown_field"), ("position", "unknown_field")],
            Fields(forced).OrderBy(f => f.Item1));
        Assert.DoesNotContain("Forced", await NamesAsync(server.Administrator));
    }

    [Fact]
    public async Task A_server_started_over_a_document_with_records_now_declared_a_catalog_leaves_its_package_out_and_says_so()
    {
        await using var database = await TestDatabase.CreateAsync();
        // The kinds from when they were a plain document, with one record.
        await database.ScalarAsync<object>(
            "CREATE SCHEMA shelf; CREATE TABLE shelf.kind (id uuid PRIMARY KEY); INSERT INTO shelf.kind VALUES (gen_random_uuid())");

        await using var app = new OsmeApp(database.ConnectionString, Repo.ShelfPackages);
        var meta = await ApiTests.Send(await app.AdministratorAsync(), HttpMethod.Get, "/api/meta");

        Assert.Equal(HttpStatusCode.OK, meta.Status);
        Assert.DoesNotContain("shelf.", meta.Body.ToString());
        Assert.Contains(app.Log.Entries, e =>
            e.Level == Microsoft.Extensions.Logging.LogLevel.Warning && e.Message.Contains("shelf") && e.Message.Contains("kind")
            && e.Message.Contains("already has records"));
        Assert.Equal(1L, await database.ScalarAsync<long>("SELECT count(*) FROM shelf.kind"));
    }

    // ---- Deactivate and reactivate

    [Fact]
    public async Task A_value_in_use_is_deactivated_and_the_records_that_have_it_keep_it()
    {
        await using var server = await Server.StartAsync();
        var big = await KindAsync(server.Administrator, "Big");
        var item = (await NewItemAsync(server.Administrator, new { title = "Crate", kind_id = Id(big) })).Body.GetProperty("data");

        var off = await DoneAsync(server.Administrator, "Big", "deactivate");

        Assert.Equal((false, 2), (off.GetProperty("is_active").GetBoolean(), Version(off)));
        var kept = (await ApiTests.Send(server.Administrator, HttpMethod.Get, $"{Items}/{Id(item)}")).Body.GetProperty("data").GetProperty("kind_id");
        Assert.Equal((Id(big), "Big", "danger"), (kept.GetProperty("id").GetString(), kept.GetProperty("name").GetString(), kept.GetProperty("tone").GetString()));
        // It stays in the list of the catalog, in its place.
        Assert.Equal(["Small", "Regular", "Big"], await NamesAsync(server.Administrator));
    }

    [Fact]
    public async Task A_deactivated_value_is_reactivated_and_can_be_chosen_again()
    {
        await using var server = await Server.StartAsync();
        await DoneAsync(server.Administrator, "Big", "deactivate");

        var on = await DoneAsync(server.Administrator, "Big", "activate");

        Assert.Equal((true, 3), (on.GetProperty("is_active").GetBoolean(), Version(on)));
        Assert.Equal(HttpStatusCode.Created, (await NewItemAsync(server.Administrator, new { title = "Crate", kind_id = Id(on) })).Status);
    }

    [Fact]
    public async Task Deactivating_what_is_off_or_activating_what_is_on_changes_nothing()
    {
        await using var server = await Server.StartAsync();

        var same = await DoneAsync(server.Administrator, "Big", "activate");

        Assert.Equal(1, Version(same));
        Assert.Single(await HistoryAsync(server.Administrator, Id(same)));
    }

    [Fact]
    public async Task There_is_no_way_to_delete_a_value_through_the_api()
    {
        await using var server = await Server.StartAsync();
        var big = await KindAsync(server.Administrator, "Big");

        var deleted = await ApiTests.Send(server.Administrator, HttpMethod.Delete, $"{Kinds}/{Id(big)}");

        // No route takes it: the answer is the one of anything that is not there.
        Assert.Contains(deleted.Status, new[] { HttpStatusCode.NotFound, HttpStatusCode.MethodNotAllowed });
        Assert.Equal(3, (await ListAsync(server.Administrator)).Length);
    }

    [Theory]
    [InlineData("deactivate")]
    [InlineData("activate")]
    [InlineData("make-default")]
    [InlineData("move")]
    public async Task An_action_asks_for_the_permission_to_modify_the_catalog_and_no_other(string action)
    {
        await using var server = await Server.StartAsync();
        var lister = await server.AccountAsync("lister", "Lister");
        var adder = await server.AccountAsync("adder", "Adder");
        var clerk = await server.AccountAsync("clerk", "Clerk");
        var big = await KindAsync(server.Administrator, "Big");
        var direction = action == "move" ? "up" : null;

        Assert.Equal((HttpStatusCode.Forbidden, "forbidden"), ((await ActAsync(lister, big, action, direction)).Status, Code(await ActAsync(lister, big, action, direction))));
        Assert.Equal(HttpStatusCode.Forbidden, (await ActAsync(adder, big, action, direction)).Status);
        // Whoever does not see the catalog is told it is not there.
        Assert.Equal(HttpStatusCode.NotFound, (await ActAsync(clerk, big, action, direction)).Status);
        Assert.Equal(HttpStatusCode.Unauthorized, (await ActAsync(server.App.Browser(), big, action, direction)).Status);
        var after = await KindAsync(server.Administrator, "Big");
        Assert.Equal((1, true, false, 3), (Version(after), after.GetProperty("is_active").GetBoolean(), after.GetProperty("is_default").GetBoolean(), after.GetProperty("position").GetInt32()));
    }

    [Fact]
    public async Task Whoever_only_adds_to_the_catalog_adds_and_cannot_deactivate_what_was_added()
    {
        await using var server = await Server.StartAsync();
        var adder = await server.AccountAsync("adder", "Adder");

        var added = await AddAsync(adder, "Odd");

        Assert.Equal(HttpStatusCode.Created, added.Status);
        Assert.Equal(HttpStatusCode.Forbidden, (await ActAsync(adder, added.Body.GetProperty("data"), "deactivate")).Status);
    }

    [Theory]
    [InlineData("deactivate")]
    [InlineData("make-default")]
    [InlineData("move")]
    public async Task An_action_with_a_version_that_is_no_longer_the_one_of_the_value_is_a_conflict(string action)
    {
        await using var server = await Server.StartAsync();
        var big = await KindAsync(server.Administrator, "Big");
        await ApiTests.Send(server.Administrator, HttpMethod.Patch, $"{Kinds}/{Id(big)}", new { note = "Changed", version = 1 });

        var late = await ActAsync(server.Administrator, big, action, action == "move" ? "up" : null);

        Assert.Equal((HttpStatusCode.Conflict, "conflict"), (late.Status, Code(late)));
        var after = await KindAsync(server.Administrator, "Big");
        Assert.Equal((2, true, false, 3), (Version(after), after.GetProperty("is_active").GetBoolean(), after.GetProperty("is_default").GetBoolean(), after.GetProperty("position").GetInt32()));
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("""{"version":"1"}""")]
    [InlineData("""{"version":1}""", "move")]
    [InlineData("""{"version":1,"direction":"sideways"}""", "move")]
    [InlineData("""{"version":1,"direction":7}""", "move")]
    public async Task An_action_without_the_version_read_or_a_move_without_a_direction_is_refused(string body, string action = "deactivate")
    {
        await using var server = await Server.StartAsync();
        var big = await KindAsync(server.Administrator, "Big");

        var refused = await ApiTests.Send(
            server.Administrator, HttpMethod.Post, $"{Kinds}/{Id(big)}/{action}", JsonSerializer.Deserialize<JsonElement>(body));

        Assert.Equal(HttpStatusCode.UnprocessableEntity, refused.Status);
        Assert.Equal(1, Version(await KindAsync(server.Administrator, "Big")));
    }

    [Fact]
    public async Task An_action_on_a_value_that_is_not_there_or_on_a_document_that_is_no_catalog_is_not_found()
    {
        await using var server = await Server.StartAsync();
        var item = (await NewItemAsync(server.Administrator, new { title = "Crate" })).Body.GetProperty("data");

        var missing = await ApiTests.Send(server.Administrator, HttpMethod.Post, $"{Kinds}/{Guid.CreateVersion7()}/deactivate", new { version = 1 });
        var malformed = await ApiTests.Send(server.Administrator, HttpMethod.Post, $"{Kinds}/nothing/deactivate", new { version = 1 });
        var notCatalog = await ApiTests.Send(server.Administrator, HttpMethod.Post, $"{Items}/{Id(item)}/deactivate", new { version = 1 });

        Assert.Equal(
            (HttpStatusCode.NotFound, HttpStatusCode.NotFound, HttpStatusCode.NotFound),
            (missing.Status, malformed.Status, notCatalog.Status));
    }

    [Fact]
    public async Task Deactivating_and_reactivating_stay_in_the_change_log_with_who_did_it()
    {
        await using var server = await Server.StartAsync();
        await DoneAsync(server.Administrator, "Big", "deactivate");
        var big = await DoneAsync(server.Administrator, "Big", "activate");

        var history = await HistoryAsync(server.Administrator, Id(big));

        Assert.Equal(["update", "update", "create"], history.Select(e => e.GetProperty("action").GetString()));
        // As a person reads it, not as it is kept (change 0-3-2, decision 18).
        Assert.Equal(("is_active", "No", "Sí"), Change(history[0]));
        Assert.Equal(("is_active", "Sí", "No"), Change(history[1]));
        Assert.Equal("Activo", history[0].GetProperty("changes")[0].GetProperty("label").GetString());
        Assert.Equal(OsmeApp.AdministratorName, history[0].GetProperty("by").GetString());
    }

    // ---- Exactly one default

    [Fact]
    public async Task Making_another_value_the_default_leaves_a_single_one_and_both_changes_in_the_log()
    {
        await using var server = await Server.StartAsync();
        var regular = await KindAsync(server.Administrator, "Regular");

        var big = await DoneAsync(server.Administrator, "Big", "make-default");

        Assert.Equal((true, 2), (big.GetProperty("is_default").GetBoolean(), Version(big)));
        var values = await ListAsync(server.Administrator);
        Assert.Equal(["Big"], values.Where(v => v.GetProperty("is_default").GetBoolean()).Select(v => v.GetProperty("name").GetString()));
        Assert.Equal(2, Version(values.Single(v => Id(v) == Id(regular))));
        var made = (await HistoryAsync(server.Administrator, Id(big)))[0];
        Assert.Equal(("is_default", "No", "Sí"), Change(made));
        Assert.Equal("Predeterminado", made.GetProperty("changes")[0].GetProperty("label").GetString());
        Assert.Equal(("is_default", "Sí", "No"), Change((await HistoryAsync(server.Administrator, Id(regular)))[0]));
        // A record born without saying which one takes the new default.
        var item = (await NewItemAsync(server.Administrator, new { title = "Crate" })).Body.GetProperty("data");
        Assert.Equal("Big", item.GetProperty("kind_id").GetProperty("name").GetString());
    }

    [Fact]
    public async Task The_default_cannot_be_deactivated()
    {
        await using var server = await Server.StartAsync();

        var refused = await ActAsync(server.Administrator, await KindAsync(server.Administrator, "Regular"), "deactivate");

        Assert.Equal((HttpStatusCode.Conflict, "is_default"), (refused.Status, Code(refused)));
        var regular = await KindAsync(server.Administrator, "Regular");
        Assert.Equal((true, true, 1), (regular.GetProperty("is_active").GetBoolean(), regular.GetProperty("is_default").GetBoolean(), Version(regular)));
    }

    [Fact]
    public async Task A_deactivated_value_cannot_be_made_the_default()
    {
        await using var server = await Server.StartAsync();
        var off = await DoneAsync(server.Administrator, "Big", "deactivate");

        var refused = await ActAsync(server.Administrator, off, "make-default");

        Assert.Equal((HttpStatusCode.Conflict, "inactive"), (refused.Status, Code(refused)));
        Assert.True((await KindAsync(server.Administrator, "Regular")).GetProperty("is_default").GetBoolean());
    }

    [Fact]
    public async Task Two_changes_of_default_at_once_leave_exactly_one()
    {
        await using var server = await Server.StartAsync();
        var small = await KindAsync(server.Administrator, "Small");
        var big = await KindAsync(server.Administrator, "Big");

        var done = await Task.WhenAll(ActAsync(server.Administrator, small, "make-default"), ActAsync(server.Administrator, big, "make-default"));

        Assert.All(done, d => Assert.Equal(HttpStatusCode.OK, d.Status));
        Assert.Single((await ListAsync(server.Administrator)), v => v.GetProperty("is_default").GetBoolean());
    }

    // ---- The order

    [Fact]
    public async Task Moving_a_value_up_swaps_it_with_the_one_before_and_both_stay_in_the_log()
    {
        await using var server = await Server.StartAsync();
        var regular = await KindAsync(server.Administrator, "Regular");

        var big = await DoneAsync(server.Administrator, "Big", "move", "up");

        Assert.Equal((2, 2), (big.GetProperty("position").GetInt32(), Version(big)));
        Assert.Equal(["Small", "Big", "Regular"], await NamesAsync(server.Administrator));
        var moved = (await HistoryAsync(server.Administrator, Id(big)))[0];
        Assert.Equal(("position", "3", "2"), Change(moved));
        Assert.Equal("Lugar", moved.GetProperty("changes")[0].GetProperty("label").GetString());
        Assert.Equal(("position", "2", "3"), Change((await HistoryAsync(server.Administrator, Id(regular)))[0]));
    }

    [Fact]
    public async Task The_first_does_not_go_up_nor_the_last_down()
    {
        await using var server = await Server.StartAsync();

        var first = await DoneAsync(server.Administrator, "Small", "move", "up");
        var last = await DoneAsync(server.Administrator, "Big", "move", "down");

        Assert.Equal((1, 1), (Version(first), Version(last)));
        Assert.Equal(["Small", "Regular", "Big"], await NamesAsync(server.Administrator));
    }

    [Fact]
    public async Task Two_moves_at_once_leave_every_value_in_a_place_of_its_own()
    {
        await using var server = await Server.StartAsync();
        var small = await KindAsync(server.Administrator, "Small");
        var big = await KindAsync(server.Administrator, "Big");

        await Task.WhenAll(ActAsync(server.Administrator, small, "move", "down"), ActAsync(server.Administrator, big, "move", "up"));

        var positions = (await ListAsync(server.Administrator)).Select(v => v.GetProperty("position").GetInt32());
        Assert.Equal([1, 2, 3], positions);
    }

    [Fact]
    public async Task A_factory_value_that_only_changes_place_is_not_marked_as_renamed()
    {
        await using var server = await Server.StartAsync();

        await DoneAsync(server.Administrator, "Big", "move", "up");

        Assert.False(await server.Database.ScalarAsync<bool>("SELECT bool_or(is_renamed) FROM shelf.kind"));
    }

    [Fact]
    public async Task The_values_a_field_offers_come_in_the_order_of_the_catalog_without_the_deactivated_ones()
    {
        await using var server = await Server.StartAsync();
        await DoneAsync(server.Administrator, "Big", "move", "up");
        await DoneAsync(server.Administrator, "Small", "deactivate");

        var values = await ListAsync(server.Administrator, $"{Items}/fields/kind_id/values");

        Assert.Equal(["Big", "Regular"], values.Select(v => v.GetProperty("name").GetString()));
        Assert.Equal(["danger", "neutral"], values.Select(v => v.GetProperty("tone").GetString()));
        Assert.Equal([false, true], values.Select(v => v.GetProperty("isDefault").GetBoolean()));
        // Of each value, what is needed to choose it and nothing else.
        Assert.Equal(["id", "isDefault", "name", "tone"], values[0].EnumerateObject().Select(p => p.Name).Order(StringComparer.Ordinal));
    }

    // ---- Who gets the values of a field

    [Fact]
    public async Task Whoever_can_create_the_document_gets_the_values_without_any_permission_on_the_catalog()
    {
        await using var server = await Server.StartAsync();
        var clerk = await server.AccountAsync("clerk", "Clerk");

        var values = await ApiTests.Send(clerk, HttpMethod.Get, $"{Items}/fields/kind_id/values");

        Assert.Equal(HttpStatusCode.OK, values.Status);
        Assert.Equal(3, values.Body.GetProperty("data").GetArrayLength());
        // Choosing opens nothing of the catalog.
        var small = await KindAsync(server.Administrator, "Small");
        Assert.Equal(HttpStatusCode.NotFound, (await ApiTests.Send(clerk, HttpMethod.Get, Kinds)).Status);
        Assert.Equal(HttpStatusCode.NotFound, (await ApiTests.Send(clerk, HttpMethod.Get, $"{Kinds}/{Id(small)}")).Status);
        Assert.Equal(HttpStatusCode.NotFound, (await ApiTests.Send(clerk, HttpMethod.Get, $"{Kinds}/{Id(small)}/history")).Status);
        Assert.Equal(HttpStatusCode.NotFound, (await ApiTests.Send(clerk, HttpMethod.Get, "/api/meta/shelf.kind")).Status);
    }

    [Fact]
    public async Task Whoever_only_sees_the_document_or_has_no_session_gets_no_values()
    {
        await using var server = await Server.StartAsync();
        var visitor = await server.AccountAsync("visitor", "Visitor");
        var lister = await server.AccountAsync("lister", "Lister");

        var onlySees = await ApiTests.Send(visitor, HttpMethod.Get, $"{Items}/fields/kind_id/values");
        var seesTheCatalogOnly = await ApiTests.Send(lister, HttpMethod.Get, $"{Items}/fields/kind_id/values");
        var nobody = await ApiTests.Send(server.App.Browser(), HttpMethod.Get, $"{Items}/fields/kind_id/values");

        Assert.Equal((HttpStatusCode.Forbidden, "forbidden"), (onlySees.Status, Code(onlySees)));
        Assert.True(!onlySees.Body.TryGetProperty("data", out var given) || given.ValueKind == JsonValueKind.Null);
        Assert.Equal(HttpStatusCode.NotFound, seesTheCatalogOnly.Status);
        Assert.Equal(HttpStatusCode.Unauthorized, nobody.Status);
    }

    [Theory]
    [InlineData("title")]
    [InlineData("nothing")]
    public async Task A_field_that_is_no_reference_has_no_values(string field)
    {
        await using var server = await Server.StartAsync();

        Assert.Equal(HttpStatusCode.NotFound, (await ApiTests.Send(server.Administrator, HttpMethod.Get, $"{Items}/fields/{field}/values")).Status);
    }

    // ---- A field points at a value of a catalog

    [Fact]
    public async Task A_record_is_stored_with_an_active_value_and_shows_its_name_and_tone()
    {
        await using var server = await Server.StartAsync();
        var clerk = await server.AccountAsync("clerk", "Clerk");
        var big = await KindAsync(server.Administrator, "Big");

        var created = await NewItemAsync(clerk, new { title = "Crate", kind_id = Id(big) });

        Assert.Equal(HttpStatusCode.Created, created.Status);
        var item = created.Body.GetProperty("data");
        var kind = item.GetProperty("kind_id");
        Assert.Equal((Id(big), "Big", "danger"), (kind.GetProperty("id").GetString(), kind.GetProperty("name").GetString(), kind.GetProperty("tone").GetString()));
        Assert.Equal(JsonValueKind.Null, item.GetProperty("second_kind_id").ValueKind);
        var listed = (await ListAsync(clerk, Items)).Single();
        Assert.Equal("Big", listed.GetProperty("kind_id").GetProperty("name").GetString());
    }

    [Theory]
    [InlineData("0197f0aa-0000-7000-8000-000000000001")]
    [InlineData("not-an-identifier")]
    public async Task An_identifier_that_is_of_no_value_of_the_catalog_is_refused(string identifier)
    {
        await using var server = await Server.StartAsync();

        var refused = await NewItemAsync(server.Administrator, new { title = "Crate", kind_id = identifier });
        var optional = await NewItemAsync(server.Administrator, new { title = "Crate", second_kind_id = identifier });

        Assert.Equal(HttpStatusCode.UnprocessableEntity, refused.Status);
        Assert.Equal([("kind_id", "not_found_reference")], Fields(refused));
        Assert.Equal([("second_kind_id", "not_found_reference")], Fields(optional));
        Assert.Empty(await ListAsync(server.Administrator, Items));
    }

    [Fact]
    public async Task The_identifier_of_a_record_of_another_document_is_refused()
    {
        await using var server = await Server.StartAsync();
        var item = (await NewItemAsync(server.Administrator, new { title = "Crate" })).Body.GetProperty("data");

        Assert.Equal([("kind_id", "not_found_reference")], Fields(await NewItemAsync(server.Administrator, new { title = "Box", kind_id = Id(item) })));
    }

    [Fact]
    public async Task A_deactivated_value_is_refused_in_a_new_record()
    {
        await using var server = await Server.StartAsync();
        var off = await DoneAsync(server.Administrator, "Big", "deactivate");

        var refused = await NewItemAsync(server.Administrator, new { title = "Crate", kind_id = Id(off) });

        Assert.Equal([("kind_id", "inactive")], Fields(refused));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task A_required_reference_that_comes_empty_takes_the_default_and_an_optional_one_stays_empty(bool sentAsNull)
    {
        await using var server = await Server.StartAsync();

        object body = sentAsNull ? new { title = "Crate", kind_id = (string?)null, second_kind_id = (string?)null } : new { title = "Crate" };
        var item = (await NewItemAsync(server.Administrator, body)).Body.GetProperty("data");

        Assert.Equal("Regular", item.GetProperty("kind_id").GetProperty("name").GetString());
        Assert.Equal(JsonValueKind.Null, item.GetProperty("second_kind_id").ValueKind);
    }

    [Fact]
    public async Task Emptying_a_required_reference_in_an_edit_takes_the_default()
    {
        await using var server = await Server.StartAsync();
        var big = await KindAsync(server.Administrator, "Big");
        var item = (await NewItemAsync(server.Administrator, new { title = "Crate", kind_id = Id(big), second_kind_id = Id(big) })).Body.GetProperty("data");

        var changed = await ApiTests.Send(server.Administrator, HttpMethod.Patch, $"{Items}/{Id(item)}",
            new { kind_id = (string?)null, second_kind_id = (string?)null, version = 1 });

        var after = changed.Body.GetProperty("data");
        Assert.Equal("Regular", after.GetProperty("kind_id").GetProperty("name").GetString());
        Assert.Equal(JsonValueKind.Null, after.GetProperty("second_kind_id").ValueKind);
    }

    [Fact]
    public async Task A_record_whose_value_was_deactivated_is_edited_without_touching_it_and_cannot_move_to_another_deactivated_one()
    {
        await using var server = await Server.StartAsync();
        var big = await KindAsync(server.Administrator, "Big");
        var small = await KindAsync(server.Administrator, "Small");
        var item = (await NewItemAsync(server.Administrator, new { title = "Crate", kind_id = Id(big) })).Body.GetProperty("data");
        await DoneAsync(server.Administrator, "Big", "deactivate");
        await DoneAsync(server.Administrator, "Small", "deactivate");

        // The form sends every field back, the reference as it was.
        var saved = await ApiTests.Send(server.Administrator, HttpMethod.Patch, $"{Items}/{Id(item)}",
            new { title = "Crate, wooden", kind_id = Id(big), version = 1 });
        var refused = await ApiTests.Send(server.Administrator, HttpMethod.Patch, $"{Items}/{Id(item)}",
            new { kind_id = Id(small), version = 2 });

        Assert.Equal(HttpStatusCode.OK, saved.Status);
        Assert.Equal("Big", saved.Body.GetProperty("data").GetProperty("kind_id").GetProperty("name").GetString());
        Assert.Equal(HttpStatusCode.UnprocessableEntity, refused.Status);
        Assert.Equal([("kind_id", "inactive")], Fields(refused));
    }

    [Fact]
    public async Task A_record_shows_the_name_and_the_tone_its_value_has_now_and_its_log_the_name()
    {
        await using var server = await Server.StartAsync();
        var big = await KindAsync(server.Administrator, "Big");
        var small = await KindAsync(server.Administrator, "Small");
        var item = (await NewItemAsync(server.Administrator, new { title = "Crate", kind_id = Id(big) })).Body.GetProperty("data");
        await ApiTests.Send(server.Administrator, HttpMethod.Patch, $"{Items}/{Id(item)}", new { kind_id = Id(small), version = 1 });

        await ApiTests.Send(server.Administrator, HttpMethod.Patch, $"{Kinds}/{Id(small)}", new { name = "Tiny", tone = "success", version = 1 });

        var kind = (await ApiTests.Send(server.Administrator, HttpMethod.Get, $"{Items}/{Id(item)}")).Body.GetProperty("data").GetProperty("kind_id");
        Assert.Equal(("Tiny", "success"), (kind.GetProperty("name").GetString(), kind.GetProperty("tone").GetString()));
        // The log of the record never shows an identifier.
        var history = (await ApiTests.Send(server.Administrator, HttpMethod.Get, $"{Items}/{Id(item)}/history")).Body.GetProperty("data");
        Assert.Equal(("kind_id", "Big", "Tiny"), Change(history[0]));
    }

    [Fact]
    public async Task Records_created_while_their_value_is_deactivated_get_in_or_are_told_it_is_off()
    {
        // That none gets in after the value is off is proved against the store, where the order
        // can be held: CatalogStoreTests, "A record waits for a value that is being turned off".
        await using var server = await Server.StartAsync();
        var big = await KindAsync(server.Administrator, "Big");

        var created = Enumerable.Range(0, 12).Select(i => NewItemAsync(server.Administrator, new { title = $"Crate {i}", kind_id = Id(big) })).ToList();
        var off = ActAsync(server.Administrator, big, "deactivate");
        var results = await Task.WhenAll(created);
        Assert.Equal(HttpStatusCode.OK, (await off).Status);

        Assert.All(results, r => Assert.True(
            r.Status == HttpStatusCode.Created || (r.Status == HttpStatusCode.UnprocessableEntity && Fields(r).SequenceEqual([("kind_id", "inactive")])),
            r.Body.ToString()));
        Assert.Equal(results.Count(r => r.Status == HttpStatusCode.Created), (await ListAsync(server.Administrator, Items)).Length);
    }

    [Fact]
    public async Task More_records_at_once_than_the_server_has_connections_are_all_stored()
    {
        // Each one holds its value while it is stored: if it asked for a second connection to do
        // so, the ten that got in first would wait for ever for the ones they themselves hold.
        await using var database = await TestDatabase.CreateAsync();
        var few = new Npgsql.NpgsqlConnectionStringBuilder(database.ConnectionString) { MaxPoolSize = 10, Timeout = 5 }.ToString();
        await using var app = new OsmeApp(few, Repo.ShelfPackages);
        var administrator = await app.AdministratorAsync();
        var big = await KindAsync(administrator, "Big");

        var answers = await Task.WhenAll(Enumerable.Range(0, 40).Select(i =>
            NewItemAsync(administrator, i % 2 == 0 ? new { title = $"Crate {i}", kind_id = (string?)Id(big) } : new { title = $"Crate {i}", kind_id = (string?)null })));

        Assert.All(answers, answer => Assert.Equal(HttpStatusCode.Created, answer.Status));
        Assert.Equal(40L, await database.ScalarAsync<long>("SELECT count(*) FROM shelf.item WHERE kind_id IS NOT NULL"));
    }

    // ---- What the reviews of the change asked for (tasks.md, "Hallazgos de las revisiones"; design.md, decision 21)

    [Fact]
    public async Task Renaming_a_value_while_it_is_moved_never_fails_either_of_the_two()
    {
        await using var server = await Server.StartAsync();
        var id = Id(await KindAsync(server.Administrator, "Regular"));

        for (var round = 0; round < 12; round++)
        {
            var value = (await ApiTests.Send(server.Administrator, HttpMethod.Get, $"{Kinds}/{id}")).Body.GetProperty("data");
            var renamed = ApiTests.Send(server.Administrator, HttpMethod.Patch, $"{Kinds}/{id}", new { name = $"Regular {round}", version = Version(value) });
            var moved = ActAsync(server.Administrator, value, "move", round % 2 == 0 ? "up" : "down");

            // Both read the same version: one goes through and the other may be told so. Neither breaks.
            Assert.All(await Task.WhenAll(renamed, moved), answer =>
                Assert.True(answer.Status is HttpStatusCode.OK or HttpStatusCode.Conflict, answer.Body.ToString()));
        }
    }

    [Theory]
    [InlineData("Me\u200bdium")]   // zero width space
    [InlineData("Me\u202edium")]   // right-to-left override
    [InlineData("Me\tdium\u0007")]
    [InlineData("Me\u200ddium")]            // zero width joiner
    [InlineData("Me\u200cdium")]            // zero width non-joiner
    [InlineData("Media\uDB40\uDC61")]       // a tag character, outside the basic plane
    [InlineData("Media\uFE0F")]             // a variation selector
    [InlineData("Me\u3164dia")]             // a filler that is a letter and shows nothing
    [InlineData("Media\uFFFE")]             // what is no character at all
    [InlineData("Media\uFDD0")]             // nor this one
    [InlineData("Media\uD83F\uDFFF")]       // nor the last of a plane
    public async Task A_name_with_characters_nobody_sees_is_refused(string name)
    {
        await using var server = await Server.StartAsync();

        var refused = await AddAsync(server.Administrator, name);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, refused.Status);
        Assert.Equal([("name", "invalid_format")], Fields(refused));
        Assert.Equal(3, (await NamesAsync(server.Administrator)).Length);
    }

    [Fact]
    public async Task A_name_written_with_combining_marks_is_the_same_name_as_the_one_written_whole()
    {
        await using var server = await Server.StartAsync();
        Assert.Equal(HttpStatusCode.Created, (await AddAsync(server.Administrator, "Cr\u00edtica")).Status);

        var again = await AddAsync(server.Administrator, "Cri\u0301tica");
        var other = await AddAsync(server.Administrator, "Ma\u0301xima");

        Assert.Equal([("name", "name_taken")], Fields(again));
        // And what is stored is the whole letter.
        Assert.Equal("M\u00e1xima", other.Body.GetProperty("data").GetProperty("name").GetString());
    }

    [Fact]
    public async Task A_catalog_is_listed_whole_and_offered_whole_however_long_it_is()
    {
        await using var server = await Server.StartAsync();
        await server.Database.ScalarAsync<object>("""
            INSERT INTO shelf.kind (id, created_at, updated_at, name, tone, position)
            SELECT gen_random_uuid(), now(), now(), 'Extra ' || n, 'neutral', 3 + n FROM generate_series(1, 150) n
            """);

        var listed = await ListAsync(server.Administrator);
        var offered = await ListAsync(server.Administrator, Offered);

        Assert.Equal(153, listed.Length);
        Assert.Equal(153, offered.Length);
        Assert.Equal("Extra 150", listed[^1].GetProperty("name").GetString());
    }

    [Fact]
    public async Task A_grant_of_only_ones_own_on_a_catalog_that_got_into_the_database_grants_nothing()
    {
        // No role can be saved with it; this is what happens if a row with it is ever there.
        await using var server = await Server.StartAsync();
        var reader = await server.AccountAsync("reader", "Lister");
        var small = await KindAsync(server.Administrator, "Small");
        await server.Database.ScalarAsync<object>(
            "UPDATE core.role_permission SET scope = 'own' WHERE permission = 'shelf.kind.read' AND role_id = (SELECT id FROM core.role WHERE name = 'Lister')");

        var list = await ApiTests.Send(reader, HttpMethod.Get, Kinds);
        var one = await ApiTests.Send(reader, HttpMethod.Get, $"{Kinds}/{Id(small)}");
        var act = await ActAsync(reader, small, "deactivate");

        Assert.Equal((HttpStatusCode.NotFound, HttpStatusCode.NotFound, HttpStatusCode.NotFound), (list.Status, one.Status, act.Status));
    }

    [Fact]
    public async Task The_description_of_a_document_does_not_say_what_a_field_replaced()
    {
        await using var server = await Server.StartAsync();

        var item = (await ApiTests.Send(server.Administrator, HttpMethod.Get, "/api/meta/shelf.item")).Body.GetProperty("data");

        Assert.All(item.GetProperty("fields").EnumerateArray(), field => Assert.False(field.TryGetProperty("replaces", out _)));
    }

    // ---- What the traceability of the change found unproved (trazabilidad.md)

    [Fact]
    public async Task Adding_a_value_stays_in_the_change_log_with_who_and_when()
    {
        await using var server = await Server.StartAsync();
        var before = DateTimeOffset.UtcNow.AddSeconds(-5);

        var added = (await AddAsync(server.Administrator, "Odd", "warning")).Body.GetProperty("data");

        var entry = Assert.Single(await HistoryAsync(server.Administrator, Id(added)));
        Assert.Equal(("create", OsmeApp.AdministratorName), (entry.GetProperty("action").GetString(), entry.GetProperty("by").GetString()));
        Assert.InRange(entry.GetProperty("occurredAt").GetDateTimeOffset(), before, DateTimeOffset.UtcNow.AddSeconds(5));
        Assert.Contains(entry.GetProperty("changes").EnumerateArray(), c => c.GetProperty("field").GetString() == "name" && c.GetProperty("new").GetString() == "Odd");
    }

    [Theory]
    [InlineData("{\"tone\":\"neutral\"}")]
    [InlineData("{\"name\":null,\"tone\":\"neutral\"}")]
    [InlineData("{\"name\":\"\",\"tone\":\"neutral\"}")]
    public async Task A_value_without_a_name_is_refused_and_nothing_is_stored(string body)
    {
        await using var server = await Server.StartAsync();

        var refused = await ApiTests.Send(server.Administrator, HttpMethod.Post, Kinds, JsonDocument.Parse(body).RootElement);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, refused.Status);
        Assert.Equal([("name", "required")], Fields(refused));
        Assert.Equal(3L, await server.Database.ScalarAsync<long>("SELECT count(*) FROM shelf.kind"));
    }

    [Fact]
    public async Task Refusing_the_name_of_a_deactivated_value_leaves_it_deactivated()
    {
        await using var server = await Server.StartAsync();
        await DoneAsync(server.Administrator, "Big", "deactivate");

        var refused = await AddAsync(server.Administrator, "big");

        Assert.Equal([("name", "name_taken")], Fields(refused));
        Assert.False((await KindAsync(server.Administrator, "Big")).GetProperty("is_active").GetBoolean());
        Assert.Equal(3, (await NamesAsync(server.Administrator)).Length);
    }

    [Fact]
    public async Task A_reactivated_value_is_offered_again_in_the_place_it_had()
    {
        await using var server = await Server.StartAsync();
        static string[] Names(JsonElement[] values) => [.. values.Select(v => v.GetProperty("name").GetString()!)];
        await DoneAsync(server.Administrator, "Small", "deactivate");
        var without = Names(await ListAsync(server.Administrator, Offered));

        await DoneAsync(server.Administrator, "Small", "activate");

        Assert.Equal(["Regular", "Big"], without);
        Assert.Equal(["Small", "Regular", "Big"], Names(await ListAsync(server.Administrator, Offered)));
    }

    [Fact]
    public async Task Deactivating_and_reactivating_say_in_the_log_who_and_when_each_time()
    {
        await using var server = await Server.StartAsync();
        var before = DateTimeOffset.UtcNow.AddSeconds(-5);
        await DoneAsync(server.Administrator, "Big", "deactivate");
        var big = await DoneAsync(server.Administrator, "Big", "activate");

        var history = await HistoryAsync(server.Administrator, Id(big));

        Assert.All(history.Take(2), entry =>
        {
            Assert.Equal(OsmeApp.AdministratorName, entry.GetProperty("by").GetString());
            Assert.InRange(entry.GetProperty("occurredAt").GetDateTimeOffset(), before, DateTimeOffset.UtcNow.AddSeconds(5));
        });
    }

    [Fact]
    public async Task A_record_refused_for_pointing_at_a_deactivated_value_stores_nothing()
    {
        await using var server = await Server.StartAsync();
        var big = await DoneAsync(server.Administrator, "Big", "deactivate");

        var refused = await NewItemAsync(server.Administrator, new { title = "Crate", kind_id = Id(big) });

        Assert.Equal([("kind_id", "inactive")], Fields(refused));
        Assert.Equal(0L, await server.Database.ScalarAsync<long>("SELECT count(*) FROM shelf.item"));
        Assert.Equal(0L, await server.Database.ScalarAsync<long>("SELECT count(*) FROM core.change_log WHERE document_key = 'shelf.item'"));
    }

    [Fact]
    public async Task Asking_for_values_without_a_session_says_the_same_whether_the_document_and_the_field_exist_or_not()
    {
        await using var server = await Server.StartAsync();
        var nobody = server.App.Browser();

        var real = await ApiTests.Send(nobody, HttpMethod.Get, Offered);
        var noField = await ApiTests.Send(nobody, HttpMethod.Get, "/api/docs/shelf.item/fields/nothing_id/values");
        var noDocument = await ApiTests.Send(nobody, HttpMethod.Get, "/api/docs/shelf.nothing/fields/kind_id/values");

        Assert.Equal(HttpStatusCode.Unauthorized, real.Status);
        Assert.Equal((real.Status, real.Body.ToString()), (noField.Status, noField.Body.ToString()));
        Assert.Equal((real.Status, real.Body.ToString()), (noDocument.Status, noDocument.Body.ToString()));
    }

    [Fact]
    public async Task A_role_that_grants_one_catalog_does_nothing_in_another()
    {
        await using var server = await Server.StartAsync();
        Assert.Equal(HttpStatusCode.Created, (await RoleAsync(
            server.Administrator, "Kinds", ("shelf.kind.read", "all"), ("shelf.kind.create", "all"), ("shelf.kind.update", "all"))).Status);
        var runner = await server.AccountAsync("runner", "Kinds");
        const string grades = "/api/docs/shelf.grade";
        var plain = (await ListAsync(server.Administrator, grades)).Single();

        var list = await ApiTests.Send(runner, HttpMethod.Get, grades);
        var added = await ApiTests.Send(runner, HttpMethod.Post, grades, new { name = "Fine" });
        var renamed = await ApiTests.Send(runner, HttpMethod.Patch, $"{grades}/{Id(plain)}", new { name = "Bare", version = 1 });
        var moved = await ApiTests.Send(runner, HttpMethod.Post, $"{grades}/{Id(plain)}/move", new { version = 1, direction = "up" });

        Assert.All(new[] { list, added, renamed, moved }, answer =>
            Assert.True(answer.Status is HttpStatusCode.NotFound or HttpStatusCode.Forbidden, $"{answer.Status} {answer.Body}"));
        Assert.Equal(["Plain:1"], (await ListAsync(server.Administrator, grades)).Select(v => $"{v.GetProperty("name").GetString()}:{Version(v)}"));
    }

    // ---- A catalog is granted like any other document (specs/permisos-por-modulo)

    private static Task<(HttpStatusCode Status, JsonElement Body)> RoleAsync(HttpClient administrator, string name, params (string Key, string Scope)[] permissions) =>
        ApiTests.Send(administrator, HttpMethod.Post, "/api/roles", new
        {
            name, permissions = permissions.Select(p => new { key = p.Key, scope = p.Scope }),
        });

    [Fact]
    public async Task The_role_editor_is_offered_each_catalog_and_told_that_reading_it_takes_no_scope_of_own()
    {
        await using var server = await Server.StartAsync();

        var offered = (await ApiTests.Send(server.Administrator, HttpMethod.Get, "/api/permissions")).Body.GetProperty("data");

        var documents = offered.GetProperty("packages").EnumerateArray().Single(p => p.GetProperty("name").GetString() == "shelf")
            .GetProperty("documents").EnumerateArray().ToDictionary(d => d.GetProperty("key").GetString()!);
        Assert.Equal((false, true), (documents["shelf.kind"].GetProperty("readOwn").GetBoolean(), documents["shelf.item"].GetProperty("readOwn").GetBoolean()));
        Assert.Equal("shelf.kind.update", documents["shelf.kind"].GetProperty("update").GetString());
    }

    [Fact]
    public async Task A_role_cannot_grant_reading_only_ones_own_values_of_a_catalog()
    {
        await using var server = await Server.StartAsync();

        var refused = await RoleAsync(server.Administrator, "Own kinds", ("shelf.kind.read", "own"));

        Assert.Equal(HttpStatusCode.UnprocessableEntity, refused.Status);
        Assert.Equal([("permissions", "invalid_scope")], Fields(refused));
    }

    [Fact]
    public async Task A_role_made_to_measure_runs_the_catalog_it_grants()
    {
        await using var server = await Server.StartAsync();
        Assert.Equal(HttpStatusCode.Created, (await RoleAsync(
            server.Administrator, "Kinds", ("shelf.kind.read", "all"), ("shelf.kind.create", "all"), ("shelf.kind.update", "all"))).Status);
        var runner = await server.AccountAsync("runner", "Kinds");

        var added = (await AddAsync(runner, "Odd")).Body.GetProperty("data");
        var renamed = await ApiTests.Send(runner, HttpMethod.Patch, $"{Kinds}/{Id(added)}", new { name = "Strange", version = 1 });
        var moved = await ActAsync(runner, renamed.Body.GetProperty("data"), "move", "up");
        var off = await ActAsync(runner, moved.Body.GetProperty("data"), "deactivate");

        Assert.Equal(
            (HttpStatusCode.OK, HttpStatusCode.OK, HttpStatusCode.OK),
            (renamed.Status, moved.Status, off.Status));
        Assert.Equal(["Small", "Regular", "Strange", "Big"], await NamesAsync(runner));
        // The role grants no history of the catalog, and nothing of the items.
        Assert.Equal(HttpStatusCode.Forbidden, (await ApiTests.Send(runner, HttpMethod.Get, $"{Kinds}/{Id(added)}/history")).Status);
        Assert.Equal(HttpStatusCode.NotFound, (await ApiTests.Send(runner, HttpMethod.Get, Items)).Status);
    }

    // ---- What the review of the corrections asked for (tasks.md, R1 to R12)

    [Fact]
    public async Task A_catalog_that_got_into_the_database_granted_as_only_ones_own_is_not_listed_among_the_documents()
    {
        await using var server = await Server.StartAsync();
        var reader = await server.AccountAsync("reader", "Lister");
        await server.Database.ScalarAsync<object>(
            "UPDATE core.role_permission SET scope = 'own' WHERE permission = 'shelf.kind.read' AND role_id = (SELECT id FROM core.role WHERE name = 'Lister')");

        var meta = await ApiTests.Send(reader, HttpMethod.Get, "/api/meta");

        Assert.DoesNotContain("shelf.kind", meta.Body.ToString());
    }
}
