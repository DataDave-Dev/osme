// SPDX-License-Identifier: LGPL-3.0-or-later
using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;

namespace Osme.Tests;

/// <summary>
/// What the server refuses before looking at what is asked: too many sign-ins, bodies that are
/// too large, texts no database can keep; and the headers every answer carries
/// (change 0-2-1, decision 29).
/// </summary>
public class ApiLimitsTests
{
    private const string Session = "/api/session";
    private const string Tickets = "/api/docs/itdesk.ticket";
    private const string Roles = "/api/roles";
    private const string Users = "/api/users";
    private const string PasswordRoute = "/api/session/password";
    private const int MaxBodyBytes = 1024 * 1024;

    private const string Nul = "\\u0000";
    private const string LoneSurrogate = "\\ud800";

    private static async Task<(TestDatabase Database, OsmeApp App, HttpClient Administrator)> StartAsync()
    {
        var database = await TestDatabase.CreateAsync();
        var app = new OsmeApp(database.ConnectionString, Repo.Packages);
        return (database, app, await app.AdministratorAsync());
    }

    private static async Task<(HttpStatusCode Status, JsonElement Body)> SendRawAsync(
        HttpClient client, HttpMethod method, string url, string json)
    {
        using var request = new HttpRequestMessage(method, url) { Content = new StringContent(json, Encoding.UTF8, "application/json") };
        using var response = await client.SendAsync(request);
        return (response.StatusCode, await response.Content.ReadFromJsonAsync<JsonElement>());
    }

    private static string? CodeOf((HttpStatusCode Status, JsonElement Body) response) =>
        response.Body.GetProperty("error").GetProperty("code").GetString();

    private static IEnumerable<(string?, string?)> FieldsOf((HttpStatusCode Status, JsonElement Body) response) =>
        response.Body.GetProperty("error").GetProperty("fields").EnumerateArray()
            .Select(e => (e.GetProperty("field").GetString(), e.GetProperty("code").GetString()));

    private static void AssertInvalidFormat((HttpStatusCode Status, JsonElement Body) response, string field)
    {
        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.Status);
        Assert.Equal("validation", CodeOf(response));
        Assert.Contains((field, "invalid_format"), FieldsOf(response));
    }

    // --- Sign-in attempts per address ---

    [Fact]
    public async Task The_eleventh_sign_in_of_a_minute_from_one_address_is_refused_even_with_the_right_password()
    {
        var (database, app, _) = await StartAsync();
        await using var __ = database; await using var ___ = app;
        var browser = app.Browser(from: OsmeApp.OtherMachine);

        for (var i = 0; i < 10; i++)
            Assert.Equal(HttpStatusCode.Unauthorized, (await OsmeApp.SignInAsync(browser, $"nobody{i}")).Status);
        var eleventh = await OsmeApp.SignInAsync(browser, OsmeApp.AdministratorUsername);

        Assert.Equal(HttpStatusCode.TooManyRequests, eleventh.Status);
        Assert.Equal("""{"ok":false,"data":null,"error":{"code":"too_many_attempts","fields":null}}""", eleventh.Body.GetRawText());
        // Another browser on the same address is the same address; another address is not.
        Assert.Equal(HttpStatusCode.TooManyRequests,
            (await OsmeApp.SignInAsync(app.Browser(from: OsmeApp.OtherMachine), OsmeApp.AdministratorUsername)).Status);
        Assert.Equal(HttpStatusCode.OK,
            (await OsmeApp.SignInAsync(app.Browser(from: "192.168.1.51"), OsmeApp.AdministratorUsername)).Status);
    }

    [Fact]
    public async Task Once_the_minute_has_passed_the_address_signs_in_again()
    {
        var (database, app, _) = await StartAsync();
        await using var __ = database; await using var ___ = app;
        var browser = app.Browser(from: OsmeApp.OtherMachine);
        for (var i = 0; i < 10; i++) await OsmeApp.SignInAsync(browser, $"nobody{i}");

        app.Clock.Advance(TimeSpan.FromSeconds(59));
        Assert.Equal(HttpStatusCode.TooManyRequests, (await OsmeApp.SignInAsync(browser, OsmeApp.AdministratorUsername)).Status);
        app.Clock.Advance(TimeSpan.FromSeconds(1));

        Assert.Equal(HttpStatusCode.OK, (await OsmeApp.SignInAsync(browser, OsmeApp.AdministratorUsername)).Status);
    }

    [Fact]
    public async Task The_public_IPv6_addresses_a_machine_gives_itself_within_its_network_count_as_one()
    {
        var (database, app, _) = await StartAsync();
        await using var __ = database; await using var ___ = app;

        for (var i = 1; i <= 10; i++)
            Assert.Equal(HttpStatusCode.Unauthorized, (await OsmeApp.SignInAsync(app.Browser(from: $"2001:db8:1:1::{i:x}"), "nobody")).Status);

        // Another address of the same /64 is the same machine; one of the /64 next to it is not.
        Assert.Equal(HttpStatusCode.TooManyRequests,
            (await OsmeApp.SignInAsync(app.Browser(from: "2001:db8:1:1:ffff:ffff:ffff:ffff"), OsmeApp.AdministratorUsername)).Status);
        Assert.Equal(HttpStatusCode.OK,
            (await OsmeApp.SignInAsync(app.Browser(from: "2001:db8:1:2::1"), OsmeApp.AdministratorUsername)).Status);
    }

    [Theory]
    [InlineData("fe80::")]    // link-local
    [InlineData("fd12:3456:789a:1::")] // unique local, the private ones
    public async Task In_a_local_network_every_IPv6_address_counts_alone_so_one_machine_cannot_shut_the_rest_out(string network)
    {
        var (database, app, _) = await StartAsync();
        await using var __ = database; await using var ___ = app;
        var loud = app.Browser(from: network + "1");
        for (var i = 0; i < 10; i++) await OsmeApp.SignInAsync(loud, "nobody");

        Assert.Equal(HttpStatusCode.TooManyRequests, (await OsmeApp.SignInAsync(loud, OsmeApp.AdministratorUsername)).Status);
        // Its neighbour, in the same /64 as every machine of that network, still gets in.
        Assert.Equal(HttpStatusCode.OK,
            (await OsmeApp.SignInAsync(app.Browser(from: network + "2"), OsmeApp.AdministratorUsername)).Status);
    }

    [Fact]
    public async Task An_IPv4_address_written_inside_an_IPv6_one_counts_with_the_IPv4_one()
    {
        var (database, app, _) = await StartAsync();
        await using var __ = database; await using var ___ = app;
        for (var i = 0; i < 10; i++) await OsmeApp.SignInAsync(app.Browser(from: OsmeApp.OtherMachine), "nobody");

        Assert.Equal(HttpStatusCode.TooManyRequests,
            (await OsmeApp.SignInAsync(app.Browser(from: "::ffff:" + OsmeApp.OtherMachine), OsmeApp.AdministratorUsername)).Status);
        // Its neighbour is another machine, not another address of the same one.
        Assert.Equal(HttpStatusCode.OK,
            (await OsmeApp.SignInAsync(app.Browser(from: "::ffff:192.168.1.51"), OsmeApp.AdministratorUsername)).Status);
    }

    /// <summary>A body that stops halfway until it is told to go on.</summary>
    private sealed class Dripping(string json, Task goOn) : HttpContent
    {
        protected override async Task SerializeToStreamAsync(Stream stream, TransportContext? context)
        {
            var bytes = Encoding.UTF8.GetBytes(json);
            await stream.WriteAsync(bytes.AsMemory(0, 5));
            await stream.FlushAsync();
            await goOn;
            await stream.WriteAsync(bytes.AsMemory(5));
        }

        protected override bool TryComputeLength(out long length)
        {
            length = 0;
            return false;
        }
    }

    [Fact]
    public async Task Sign_ins_whose_body_never_arrives_take_no_place_from_the_ones_that_do()
    {
        var (database, app, administrator) = await StartAsync();
        await using var __ = database; await using var ___ = app;
        var goOn = new TaskCompletionSource();

        // As many as fit in the line, none finishing what it sends. From as many addresses, so the
        // count of each one is not what stops them; one machine gets there too, ten a minute.
        var dripping = Enumerable.Range(0, Osme.Host.AccessApi.MaxCheckingPasswords).Select(i =>
        {
            var content = new Dripping($$"""{"username":"nobody{{i}}","password":"Abcdef1?"}""", goOn.Task);
            content.Headers.ContentType = new("application/json");
            // Straight to the server: the browsers of the other tests read a body whole before sending it.
            var slow = app.Server.CreateClient();
            slow.BaseAddress = new Uri(OsmeApp.Origin);
            var request = new HttpRequestMessage(HttpMethod.Post, Session) { Content = content };
            request.Headers.Add("Origin", OsmeApp.Origin);
            request.Headers.Add("X-Test-Remote-Address", $"203.0.113.{i + 1}");
            return slow.SendAsync(request);
        }).ToList();
        await Task.Delay(TimeSpan.FromMilliseconds(500));
        Assert.All(dripping, request => Assert.False(request.IsCompleted));

        try
        {
            // Everyone else gets in and changes their password as if they were not there.
            Assert.Equal(HttpStatusCode.OK,
                (await OsmeApp.SignInAsync(app.Browser(from: OsmeApp.OtherMachine), OsmeApp.AdministratorUsername).WaitAsync(TimeSpan.FromSeconds(30))).Status);
            var changed = await ApiTests.Send(administrator, HttpMethod.Post, PasswordRoute,
                new { current_password = OsmeApp.Password, password = "Qwerty2#" }).WaitAsync(TimeSpan.FromSeconds(30));
            Assert.Equal(HttpStatusCode.OK, changed.Status);
        }
        finally
        {
            goOn.SetResult();
        }

        // Once they arrive they are sign-ins like any other.
        foreach (var answer in await Task.WhenAll(dripping).WaitAsync(TimeSpan.FromSeconds(60)))
            Assert.Equal(HttpStatusCode.Unauthorized, answer.StatusCode);
    }

    [Fact]
    public async Task Only_signing_in_is_counted()
    {
        var (database, app, administrator) = await StartAsync();
        await using var _ = database; await using var __ = app;

        for (var i = 0; i < 15; i++)
            Assert.Equal(HttpStatusCode.OK, (await ApiTests.Send(administrator, HttpMethod.Get, Session)).Status);
    }

    // --- Password length at sign-in and as the current password ---

    private static readonly string TooLong = OsmeApp.Password + new string('x', 121); // 129 characters

    [Fact]
    public async Task A_password_over_128_characters_gets_the_answer_of_any_wrong_sign_in_and_counts_as_a_failure()
    {
        var (database, app, _) = await StartAsync();
        await using var __ = database; await using var ___ = app;
        var wrong = await OsmeApp.SignInAsync(app.Browser(from: "192.168.1.60"), OsmeApp.AdministratorUsername, "Abcdef1?");

        var browser = app.Browser(from: OsmeApp.OtherMachine);
        var tooLong = await OsmeApp.SignInAsync(browser, OsmeApp.AdministratorUsername, TooLong);
        for (var i = 0; i < 3; i++) await OsmeApp.SignInAsync(browser, OsmeApp.AdministratorUsername, TooLong);

        Assert.Equal(HttpStatusCode.Unauthorized, tooLong.Status);
        Assert.Equal(wrong.Body.GetRawText(), tooLong.Body.GetRawText());
        // One wrong and four too long: the account waits.
        Assert.Equal("invalid_credentials", CodeOf(await OsmeApp.SignInAsync(browser, OsmeApp.AdministratorUsername)));
        Assert.NotNull(await database.ScalarAsync<object>("SELECT locked_until FROM core.user_account WHERE username = 'admin'"));
    }

    [Fact]
    public async Task A_current_password_over_128_characters_is_a_wrong_one_and_counts_as_a_failure()
    {
        var (database, app, administrator) = await StartAsync();
        await using var _ = database; await using var __ = app;

        var refused = await ApiTests.Send(
            administrator, HttpMethod.Post, PasswordRoute, new { current_password = TooLong, password = "Qwerty2#" });

        Assert.Equal(HttpStatusCode.UnprocessableEntity, refused.Status);
        Assert.Equal([("current_password", "wrong_password")], FieldsOf(refused));
        Assert.Equal(1, await database.ScalarAsync<int>("SELECT failed_attempts FROM core.user_account WHERE username = 'admin'"));
    }

    // --- Body size ---

    private static ByteArrayContent Json(byte[] bytes)
    {
        var content = new ByteArrayContent(bytes);
        content.Headers.ContentType = new("application/json");
        return content;
    }

    /// <summary>A JSON ticket of exactly <paramref name="size"/> bytes.</summary>
    private static byte[] TicketOf(int size)
    {
        const string head = "{\"title\":\"x\",\"description\":\"", tail = "\"}";
        return Encoding.UTF8.GetBytes(head + new string('a', size - head.Length - tail.Length) + tail);
    }

    /// <summary>A body that does not say how long it is.</summary>
    private sealed class Unsized(byte[] bytes) : HttpContent
    {
        protected override Task SerializeToStreamAsync(Stream stream, TransportContext? context) => stream.WriteAsync(bytes).AsTask();

        protected override bool TryComputeLength(out long length)
        {
            length = 0;
            return false;
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task A_body_over_one_megabyte_is_refused_whether_it_says_its_size_or_not(bool sized)
    {
        var (database, app, administrator) = await StartAsync();
        await using var _ = database; await using var __ = app;
        var bytes = TicketOf(MaxBodyBytes + 1);
        using HttpContent content = sized ? Json(bytes) : new Unsized(bytes);
        content.Headers.ContentType = new("application/json");

        using var response = await administrator.PostAsync(Tickets, content);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();

        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, response.StatusCode);
        Assert.Equal("""{"ok":false,"data":null,"error":{"code":"body_too_large","fields":null}}""", body.GetRawText());
    }

    [Fact]
    public async Task A_body_of_exactly_one_megabyte_is_read()
    {
        var (database, app, administrator) = await StartAsync();
        await using var _ = database; await using var __ = app;

        using var response = await administrator.PostAsync(Tickets, Json(TicketOf(MaxBodyBytes)));
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();

        // Read and judged: what is wrong with it is the description, not its size.
        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        Assert.Equal("description", body.GetProperty("error").GetProperty("fields")[0].GetProperty("field").GetString());
    }

    [Fact]
    public async Task The_description_of_a_ticket_fits_in_10_000_characters()
    {
        var (database, app, administrator) = await StartAsync();
        await using var _ = database; await using var __ = app;

        var fits = await ApiTests.Send(administrator, HttpMethod.Post, Tickets, new { title = "x", description = new string('a', 10_000) });
        var tooLong = await ApiTests.Send(administrator, HttpMethod.Post, Tickets, new { title = "x", description = new string('a', 10_001) });

        Assert.Equal(HttpStatusCode.Created, fits.Status);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, tooLong.Status);
        var error = Assert.Single(tooLong.Body.GetProperty("error").GetProperty("fields").EnumerateArray());
        Assert.Equal(("description", "too_long", 10_000),
            (error.GetProperty("field").GetString(), error.GetProperty("code").GetString(), error.GetProperty("maxLength").GetInt32()));
    }

    // --- Texts no database can keep ---

    public static TheoryData<string, string, string, string> UnstorableTexts()
    {
        var cases = new TheoryData<string, string, string, string>();
        foreach (var bad in new[] { Nul, LoneSurrogate })
        {
            cases.Add("POST", Tickets, $$"""{"title":"a{{bad}}b"}""", "title");
            cases.Add("POST", Tickets, $$"""{"title":"x","description":"a{{bad}}b"}""", "description");
            cases.Add("POST", Roles, $$"""{"name":"a{{bad}}b","permissions":[]}""", "name");
            cases.Add("POST", Roles, $$"""{"name":"Clean","permissions":[{"key":"a{{bad}}b","scope":"all"}]}""", "permissions");
            cases.Add("POST", Users, $$"""{"username":"mlopez","given_name":"a{{bad}}b","first_surname":"López","password":"Abcdef1!","roles":[]}""", "given_name");
            cases.Add("POST", Users, $$"""{"username":"mlopez","given_name":"María","first_surname":"a{{bad}}b","password":"Abcdef1!","roles":[]}""", "first_surname");
            cases.Add("POST", Users, $$"""{"username":"mlopez","given_name":"María","first_surname":"López","second_surname":"a{{bad}}b","password":"Abcdef1!","roles":[]}""", "second_surname");
            cases.Add("POST", Users, $$"""{"username":"ml{{bad}}opez","given_name":"María","first_surname":"López","password":"Abcdef1!","roles":[]}""", "username");
            cases.Add("POST", Users, $$"""{"username":"mlopez","given_name":"María","first_surname":"López","password":"Abcdef1!","roles":["a{{bad}}b"]}""", "roles");
            cases.Add("POST", Session, $$"""{"username":"ad{{bad}}min","password":"Abcdef1!"}""", "username");
        }
        return cases;
    }

    [Theory]
    [MemberData(nameof(UnstorableTexts))]
    public async Task A_text_with_the_null_character_or_half_a_surrogate_pair_is_refused_naming_its_field(
        string method, string url, string json, string field)
    {
        var (database, app, administrator) = await StartAsync();
        await using var _ = database; await using var __ = app;
        const string kept = """
            SELECT (SELECT count(*) FROM itdesk.ticket) + (SELECT count(*) FROM core.role) + (SELECT count(*) FROM core.user_account)
                + (SELECT count(*) FROM core.change_log)
            """;
        var before = await database.ScalarAsync<long>(kept);

        AssertInvalidFormat(await SendRawAsync(administrator, new HttpMethod(method), url, json), field);
        // Nothing of it is stored: no ticket, role nor account, and no movement.
        Assert.Equal(before, await database.ScalarAsync<long>(kept));
    }

    [Theory]
    [InlineData(Nul)]
    [InlineData(LoneSurrogate)]
    [InlineData("\\n")]     // a line break
    [InlineData("\\u2028")] // a line separator
    public async Task Renaming_a_role_with_such_a_text_is_refused_too(string bad)
    {
        var (database, app, administrator) = await StartAsync();
        await using var _ = database; await using var __ = app;
        var created = await ApiTests.Send(administrator, HttpMethod.Post, Roles, new { name = "Clean", permissions = Array.Empty<object>() });
        var id = created.Body.GetProperty("data").GetProperty("id").GetString();

        AssertInvalidFormat(await SendRawAsync(administrator, HttpMethod.Patch, $"{Roles}/{id}", $$"""{"name":"a{{bad}}b"}"""), "name");
    }

    public static TheoryData<string, string> UnstorableSetups()
    {
        var cases = new TheoryData<string, string>();
        foreach (var bad in new[] { Nul, LoneSurrogate })
            foreach (var field in new[] { "company_name", "given_name", "first_surname", "second_surname", "username" })
                cases.Add(field, bad);
        return cases;
    }

    [Theory]
    [MemberData(nameof(UnstorableSetups))]
    public async Task The_initial_setup_refuses_such_a_text_naming_its_field_and_stays_undone(string field, string bad)
    {
        await using var database = await TestDatabase.CreateAsync();
        await using var app = new OsmeApp(database.ConnectionString, Repo.Packages);
        var values = new Dictionary<string, string>
        {
            ["company_name"] = "Acme", ["given_name"] = "Ana", ["first_surname"] = "Admin", ["second_surname"] = "",
            ["username"] = "admin", ["password"] = OsmeApp.Password,
        };
        values[field] = $"a{bad}b";
        var json = "{" + string.Join(",", values.Select(v => $"\"{v.Key}\":\"{v.Value}\"")) + "}";

        AssertInvalidFormat(await SendRawAsync(await app.SystemAsync(), HttpMethod.Post, "/api/setup", json), field);
        Assert.Equal(0L, await database.ScalarAsync<long>("SELECT count(*) FROM core.company"));
    }

    [Theory]
    [InlineData("POST", Tickets, """{"title":"a\u0000b"}""", "title")]
    [InlineData("POST", Tickets, """{"title":"x","description":"a\ud800b"}""", "description")]
    [InlineData("POST", Session, """{"username":"ad\u0000min","password":"Abcdef1!"}""", "username")]
    public async Task A_byte_order_mark_before_the_body_does_not_let_such_a_text_through(string method, string url, string json, string field)
    {
        var (database, app, administrator) = await StartAsync();
        await using var _ = database; await using var __ = app;
        using var request = new HttpRequestMessage(new HttpMethod(method), url) { Content = Json([0xEF, 0xBB, 0xBF, .. Encoding.UTF8.GetBytes(json)]) };

        using var response = await administrator.SendAsync(request);

        AssertInvalidFormat((response.StatusCode, await response.Content.ReadFromJsonAsync<JsonElement>()), field);
    }

    [Fact]
    public async Task A_field_whose_name_is_such_a_text_makes_the_body_invalid()
    {
        var (database, app, administrator) = await StartAsync();
        await using var _ = database; await using var __ = app;

        var refused = await SendRawAsync(administrator, HttpMethod.Post, Tickets, $$"""{"title":"x","a{{LoneSurrogate}}b":"y"}""");

        Assert.Equal((HttpStatusCode.BadRequest, "invalid_body"), (refused.Status, CodeOf(refused)));
    }

    [Theory]
    [InlineData("\n")]
    [InlineData("\r")]
    [InlineData("\u0085")] // next line
    [InlineData("\u2028")] // line separator
    [InlineData("\u2029")] // paragraph separator
    [InlineData("\v")]
    [InlineData("\f")]
    [InlineData("\u001b")] // escape: what a terminal obeys
    public async Task A_role_name_with_a_line_break_or_a_control_character_is_refused_as_an_invalid_format(string bad)
    {
        var (database, app, administrator) = await StartAsync();
        await using var _ = database; await using var __ = app;

        var refused = await ApiTests.Send(administrator, HttpMethod.Post, Roles, new { name = $"Front{bad}desk", permissions = Array.Empty<object>() });

        Assert.Equal(HttpStatusCode.UnprocessableEntity, refused.Status);
        Assert.Equal([("name", "invalid_format")], FieldsOf(refused));
    }

    // --- Headers ---

    private const string Policy =
        "default-src 'none'; script-src 'self'; style-src 'self'; img-src 'self'; font-src 'self'; connect-src 'self'; "
        + "base-uri 'none'; form-action 'self'; frame-ancestors 'none'";

    private static string? Header(HttpResponseMessage response, string name) =>
        response.Headers.TryGetValues(name, out var values) || response.Content.Headers.TryGetValues(name, out values)
            ? string.Join(", ", values)
            : null;

    [Theory]
    [InlineData("/")]
    [InlineData("/index.html")]
    [InlineData("/assets/not-there.js")]
    public async Task The_interface_is_served_with_its_security_headers(string path)
    {
        await using var database = await TestDatabase.CreateAsync();
        await using var app = new OsmeApp(database.ConnectionString, Repo.Packages);

        using var response = await app.Browser().GetAsync(path);

        Assert.Equal(Policy, Header(response, "Content-Security-Policy"));
        Assert.Equal("nosniff", Header(response, "X-Content-Type-Options"));
        Assert.Equal("no-referrer", Header(response, "Referrer-Policy"));
    }

    [Theory]
    [InlineData("GET", "/api/session")]
    [InlineData("GET", "/api/packages")]
    [InlineData("GET", "/api/docs/itdesk.ticket")]
    [InlineData("GET", "/api/not-a-route")]
    [InlineData("POST", "/api/session")]
    public async Task Nothing_the_API_answers_is_kept_by_the_browser(string method, string url)
    {
        var (database, app, administrator) = await StartAsync();
        await using var _ = database; await using var __ = app;

        // With a session, and without one (refused by the gate).
        foreach (var client in new[] { administrator, app.Browser() })
        {
            using var request = new HttpRequestMessage(new HttpMethod(method), url);
            if (method == "POST") request.Content = JsonContent.Create(new { username = "nobody", password = "Abcdef1?" });
            using var response = await client.SendAsync(request);

            Assert.Equal("no-store", Header(response, "Cache-Control"));
        }
    }
}
