// SPDX-License-Identifier: LGPL-3.0-or-later
using System.Net;
using System.Text.Json;

namespace Osme.Tests;

/// <summary>
/// The priority of a ticket is a catalog the company configures (specs/tickets-de-ti, "La
/// prioridad del ticket es un catálogo que la empresa configura" and "Los tickets anteriores
/// conservan su prioridad"; change 0-3-2, decisions 2, 5, 6, 7 and 15).
/// </summary>
public class TicketPriorityTests
{
    private const string Tickets = "/api/docs/itdesk.ticket";
    private const string Priorities = "/api/docs/itdesk.priority";
    private const string Offered = $"{Tickets}/fields/priority_id/values";
    private const string Technician = "Técnico de sistemas";
    private const string Requester = "Solicitante";

    private sealed record Desk(TestDatabase Database, OsmeApp App, HttpClient Administrator) : IAsyncDisposable
    {
        public static async Task<Desk> StartAsync()
        {
            var database = await TestDatabase.CreateAsync();
            var app = new OsmeApp(database.ConnectionString, Repo.Packages);
            return new Desk(database, app, await app.AdministratorAsync());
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

    private static async Task<JsonElement[]> ListAsync(HttpClient browser, string url) =>
        [.. (await ApiTests.Send(browser, HttpMethod.Get, url)).Body.GetProperty("data").EnumerateArray()];

    private static async Task<JsonElement> PriorityAsync(HttpClient browser, string name) =>
        (await ListAsync(browser, Priorities)).Single(p => p.GetProperty("name").GetString() == name);

    private static async Task<JsonElement> RaiseAsync(HttpClient browser, string title, string? priority = null)
    {
        var raised = await ApiTests.Send(browser, HttpMethod.Post, Tickets, priority is null ? new { title } : new { title, priority_id = priority });
        Assert.Equal(HttpStatusCode.Created, raised.Status);
        return raised.Body.GetProperty("data");
    }

    private static (string?, string?) Priority(JsonElement ticket) =>
        (ticket.GetProperty("priority_id").GetProperty("name").GetString(), ticket.GetProperty("priority_id").GetProperty("tone").GetString());

    private static async Task ActAsync(HttpClient browser, string name, string action)
    {
        var priority = await PriorityAsync(browser, name);
        var done = await ApiTests.Send(browser, HttpMethod.Post, $"{Priorities}/{Id(priority)}/{action}", new { version = priority.GetProperty("version").GetInt32() });
        Assert.Equal(HttpStatusCode.OK, done.Status);
    }

    [Fact]
    public async Task A_new_installation_has_the_four_priorities_in_order_with_their_tones_and_medium_as_default()
    {
        await using var desk = await Desk.StartAsync();

        var priorities = await ListAsync(desk.Administrator, Priorities);

        Assert.Equal(
            [("Baja", "info", false), ("Media", "neutral", true), ("Alta", "warning", false), ("Crítica", "danger", false)],
            priorities.Select(p => (p.GetProperty("name").GetString(), p.GetProperty("tone").GetString(), p.GetProperty("is_default").GetBoolean())));
        Assert.Equal(
            "itdesk.priority.low,itdesk.priority.medium,itdesk.priority.high,itdesk.priority.critical",
            await desk.Database.ScalarAsync<string>("SELECT string_agg(origin, ',' ORDER BY position) FROM itdesk.priority"));
    }

    [Fact]
    public async Task The_catalog_describes_itself_with_a_name_of_sixty_and_five_tones()
    {
        await using var desk = await Desk.StartAsync();

        var meta = (await ApiTests.Send(desk.Administrator, HttpMethod.Get, "/api/meta/itdesk.priority")).Body.GetProperty("data");

        Assert.Equal(("Prioridad", "Prioridades", "flag"),
            (meta.GetProperty("label").GetString(), meta.GetProperty("pluralLabel").GetString(), meta.GetProperty("icon").GetString()));
        Assert.Equal("Qué tan pronto hay que atender un ticket.", meta.GetProperty("description").GetString());
        Assert.Equal((60, "tone"), (meta.GetProperty("catalog").GetProperty("nameMaxLength").GetInt32(), meta.GetProperty("catalog").GetProperty("toneField").GetString()));
        var fields = meta.GetProperty("fields").EnumerateArray().ToDictionary(f => f.GetProperty("name").GetString()!);
        Assert.Equal(["name", "tone", "created_at"], fields.Keys);
        Assert.Equal(("Nombre", 60), (fields["name"].GetProperty("label").GetString(), fields["name"].GetProperty("maxLength").GetInt32()));
        Assert.Equal("Tono", fields["tone"].GetProperty("label").GetString());
        Assert.Equal(
            ["neutral", "info", "success", "warning", "danger"],
            fields["tone"].GetProperty("options").EnumerateArray().Select(o => o.GetProperty("value").GetString()));
        Assert.Equal("neutral", fields["tone"].GetProperty("default").GetString());
    }

    [Fact]
    public async Task A_priority_without_a_tone_is_born_neutral_and_its_name_takes_sixty_characters()
    {
        await using var desk = await Desk.StartAsync();

        var added = await ApiTests.Send(desk.Administrator, HttpMethod.Post, Priorities, new { name = new string('p', 60) });
        var tooLong = await ApiTests.Send(desk.Administrator, HttpMethod.Post, Priorities, new { name = new string('q', 61) });

        Assert.Equal((HttpStatusCode.Created, "neutral"), (added.Status, added.Body.GetProperty("data").GetProperty("tone").GetString()));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, tooLong.Status);
    }

    [Fact]
    public async Task A_ticket_raised_without_priority_takes_the_default_one()
    {
        await using var desk = await Desk.StartAsync();

        Assert.Equal(("Media", "neutral"), Priority(await RaiseAsync(desk.Administrator, "No sound")));
    }

    [Theory]
    [InlineData("0197f0aa-0000-7000-8000-000000000001", "not_found_reference")]
    [InlineData("high", "not_found_reference")]
    public async Task A_priority_that_is_no_value_of_the_catalog_is_refused_and_nothing_is_stored(string priority, string code)
    {
        await using var desk = await Desk.StartAsync();

        var refused = await ApiTests.Send(desk.Administrator, HttpMethod.Post, Tickets, new { title = "No sound", priority_id = priority });

        Assert.Equal(HttpStatusCode.UnprocessableEntity, refused.Status);
        var field = refused.Body.GetProperty("error").GetProperty("fields")[0];
        Assert.Equal(("priority_id", code), (field.GetProperty("field").GetString(), field.GetProperty("code").GetString()));
        Assert.Empty(await ListAsync(desk.Administrator, Tickets));
    }

    [Fact]
    public async Task The_field_of_before_is_refused_as_unknown_when_raising_and_when_changing()
    {
        await using var desk = await Desk.StartAsync();
        var ticket = await RaiseAsync(desk.Administrator, "Kept");

        var raised = await ApiTests.Send(desk.Administrator, HttpMethod.Post, Tickets, new { title = "No sound", priority = "high" });
        var changed = await ApiTests.Send(desk.Administrator, HttpMethod.Patch, $"{Tickets}/{Id(ticket)}", new { priority = "high", version = 1 });

        foreach (var refused in new[] { raised, changed })
        {
            Assert.Equal(HttpStatusCode.UnprocessableEntity, refused.Status);
            var field = refused.Body.GetProperty("error").GetProperty("fields")[0];
            Assert.Equal(("priority", "unknown_field"), (field.GetProperty("field").GetString(), field.GetProperty("code").GetString()));
        }
        Assert.Single(await ListAsync(desk.Administrator, Tickets));
    }

    [Fact]
    public async Task A_priority_the_company_adds_is_offered_to_a_requester()
    {
        await using var desk = await Desk.StartAsync();
        var requester = await desk.AccountAsync("requester", Requester);

        var added = await ApiTests.Send(desk.Administrator, HttpMethod.Post, Priorities, new { name = "Puede esperar", tone = "info" });

        Assert.Equal(HttpStatusCode.Created, added.Status);
        Assert.Equal(
            ["Baja", "Media", "Alta", "Crítica", "Puede esperar"],
            (await ListAsync(requester, Offered)).Select(p => p.GetProperty("name").GetString()));
        Assert.Equal(("Puede esperar", "info"), Priority(await RaiseAsync(requester, "Whenever", Id(added.Body.GetProperty("data")))));
    }

    [Fact]
    public async Task When_the_company_changes_the_default_a_ticket_without_priority_takes_the_new_one()
    {
        await using var desk = await Desk.StartAsync();
        var requester = await desk.AccountAsync("requester", Requester);

        await ActAsync(desk.Administrator, "Baja", "make-default");

        Assert.Equal(("Baja", "info"), Priority(await RaiseAsync(requester, "No sound")));
    }

    [Fact]
    public async Task A_deactivated_priority_stays_in_the_tickets_that_have_it_and_is_offered_no_more()
    {
        await using var desk = await Desk.StartAsync();
        var critical = await PriorityAsync(desk.Administrator, "Crítica");
        var ticket = await RaiseAsync(desk.Administrator, "Server room on fire", Id(critical));
        var other = await RaiseAsync(desk.Administrator, "No sound");

        await ActAsync(desk.Administrator, "Crítica", "deactivate");

        var kept = (await ApiTests.Send(desk.Administrator, HttpMethod.Get, $"{Tickets}/{Id(ticket)}")).Body.GetProperty("data");
        Assert.Equal(("Crítica", "danger"), Priority(kept));
        Assert.Equal(["Baja", "Media", "Alta"], (await ListAsync(desk.Administrator, Offered)).Select(p => p.GetProperty("name").GetString()));
        var raised = await ApiTests.Send(desk.Administrator, HttpMethod.Post, Tickets, new { title = "Another fire", priority_id = Id(critical) });
        var edited = await ApiTests.Send(desk.Administrator, HttpMethod.Patch, $"{Tickets}/{Id(other)}", new { priority_id = Id(critical), version = 1 });
        Assert.Equal((HttpStatusCode.UnprocessableEntity, HttpStatusCode.UnprocessableEntity), (raised.Status, edited.Status));
        Assert.Equal("inactive", edited.Body.GetProperty("error").GetProperty("fields")[0].GetProperty("code").GetString());
    }

    [Fact]
    public async Task A_renamed_priority_shows_with_its_new_name_in_the_tickets_that_had_it()
    {
        await using var desk = await Desk.StartAsync();
        var high = await PriorityAsync(desk.Administrator, "Alta");
        var ticket = await RaiseAsync(desk.Administrator, "Printer down", Id(high));

        var renamed = await ApiTests.Send(desk.Administrator, HttpMethod.Patch, $"{Priorities}/{Id(high)}", new { name = "Urgente", version = 1 });

        Assert.Equal(HttpStatusCode.OK, renamed.Status);
        Assert.Equal(("Urgente", "warning"), Priority((await ListAsync(desk.Administrator, Tickets)).Single(t => Id(t) == Id(ticket))));
        Assert.True(await desk.Database.ScalarAsync<bool>("SELECT is_renamed FROM itdesk.priority WHERE origin = 'itdesk.priority.high'"));
    }

    [Fact]
    public async Task A_requester_chooses_a_priority_and_sees_it_in_the_ticket_without_seeing_the_catalog()
    {
        await using var desk = await Desk.StartAsync();
        var requester = await desk.AccountAsync("requester", Requester);
        var high = (await ListAsync(requester, Offered)).Single(p => p.GetProperty("name").GetString() == "Alta");

        var ticket = await RaiseAsync(requester, "Printer down", Id(high));

        Assert.Equal(("Alta", "warning"), Priority(ticket));
        Assert.Equal(("Alta", "warning"), Priority((await ApiTests.Send(requester, HttpMethod.Get, $"{Tickets}/{Id(ticket)}")).Body.GetProperty("data")));
        Assert.Equal(HttpStatusCode.NotFound, (await ApiTests.Send(requester, HttpMethod.Get, Priorities)).Status);
        Assert.Equal(HttpStatusCode.NotFound, (await ApiTests.Send(requester, HttpMethod.Get, $"{Priorities}/{Id(high)}")).Status);
        // The navigation is drawn from this: the catalog is not in it.
        var offered = (await ApiTests.Send(requester, HttpMethod.Get, "/api/meta")).Body.GetProperty("data");
        Assert.Equal(["itdesk.ticket"], offered.EnumerateArray().Select(d => d.GetProperty("key").GetString()));
    }

    [Fact]
    public async Task A_technician_neither_sees_nor_runs_the_catalog_of_priorities()
    {
        await using var desk = await Desk.StartAsync();
        var technician = await desk.AccountAsync("technician", Technician);
        var low = await PriorityAsync(desk.Administrator, "Baja");

        var added = await ApiTests.Send(technician, HttpMethod.Post, Priorities, new { name = "Mine" });
        var off = await ApiTests.Send(technician, HttpMethod.Post, $"{Priorities}/{Id(low)}/deactivate", new { version = 1 });

        Assert.Equal((HttpStatusCode.NotFound, HttpStatusCode.NotFound), (added.Status, off.Status));
        Assert.Equal(["itdesk.ticket"], (await ApiTests.Send(technician, HttpMethod.Get, "/api/meta")).Body.GetProperty("data")
            .EnumerateArray().Select(d => d.GetProperty("key").GetString()));
        Assert.Equal(4, (await ListAsync(desk.Administrator, Priorities)).Length);
        // Choosing one, yes.
        Assert.Equal(4, (await ListAsync(technician, Offered)).Length);
    }

    [Fact]
    public async Task The_factory_roles_bring_no_permission_on_the_catalog()
    {
        await using var desk = await Desk.StartAsync();

        Assert.Equal(0L, await desk.Database.ScalarAsync<long>(
            "SELECT count(*) FROM core.role_permission WHERE permission LIKE 'itdesk.priority.%'"));
    }

    [Fact]
    public async Task Tickets_from_when_the_priority_was_a_fixed_list_keep_it_and_nothing_else_of_them_changes()
    {
        await using var database = await TestDatabase.CreateAsync();
        // The table as the change 0-3-3 left it, with one ticket of each priority.
        await Osme.Core.Access.CoreSchema.EnsureAsync(database.DataSource);
        await database.ScalarAsync<object>("""
            CREATE SCHEMA itdesk;
            CREATE TABLE itdesk.ticket (
                id uuid NOT NULL, company_id uuid, created_at timestamptz NOT NULL, created_by uuid, updated_at timestamptz NOT NULL,
                updated_by uuid, version integer NOT NULL DEFAULT 1, custom jsonb NOT NULL DEFAULT '{}',
                title text NOT NULL, description text,
                priority text NOT NULL DEFAULT 'normal' CONSTRAINT ck_ticket__priority CHECK (priority IN ('low', 'normal', 'high')),
                solution text, assignee_id uuid, status text NOT NULL DEFAULT 'open',
                CONSTRAINT pk_ticket PRIMARY KEY (id));
            INSERT INTO itdesk.ticket (id, title, priority, status, solution, version, created_at, updated_at) VALUES
                (gen_random_uuid(), 'Was low', 'low', 'open', NULL, 1, now() - interval '3 days', now() - interval '3 days'),
                (gen_random_uuid(), 'Was normal', 'normal', 'in_progress', NULL, 2, now() - interval '2 days', now() - interval '1 day'),
                (gen_random_uuid(), 'Was high', 'high', 'resolved', 'Rebooted', 3, now() - interval '1 day', now() - interval '1 hour');
            """);
        const string stamps = "SELECT string_agg(title || ':' || status || ':' || coalesce(solution, '-') || ':' || version || ':' || updated_at, ',' ORDER BY title) FROM itdesk.ticket";
        var before = await database.ScalarAsync<string>(stamps);

        await using var app = new OsmeApp(database.ConnectionString, Repo.Packages);
        var tickets = await ListAsync(await app.AdministratorAsync(), Tickets);

        Assert.Equal(
            ["Was high>Alta", "Was low>Baja", "Was normal>Media"],
            tickets.Select(t => $"{t.GetProperty("title").GetString()}>{t.GetProperty("priority_id").GetProperty("name").GetString()}").Order());
        Assert.Equal(before, await database.ScalarAsync<string>(stamps));
        Assert.Equal(0L, await database.ScalarAsync<long>("SELECT count(*) FROM core.change_log WHERE document_key = 'itdesk.ticket'"));
        Assert.Equal(0L, await database.ScalarAsync<long>(
            "SELECT count(*) FROM information_schema.columns WHERE table_schema = 'itdesk' AND table_name = 'ticket' AND column_name = 'priority'"));
    }

    [Fact]
    public async Task A_ticket_from_before_keeps_who_attends_it_and_what_was_said_in_it()
    {
        await using var database = await TestDatabase.CreateAsync();
        await Osme.Core.Access.CoreSchema.EnsureAsync(database.DataSource);
        var attends = await database.AddAccountAsync("attends");
        await database.ScalarAsync<object>($"""
            CREATE SCHEMA itdesk;
            CREATE TABLE itdesk.ticket (
                id uuid NOT NULL, company_id uuid, created_at timestamptz NOT NULL, created_by uuid, updated_at timestamptz NOT NULL,
                updated_by uuid, version integer NOT NULL DEFAULT 1, custom jsonb NOT NULL DEFAULT '{"{}"}',
                title text NOT NULL, description text,
                priority text NOT NULL DEFAULT 'normal' CONSTRAINT ck_ticket__priority CHECK (priority IN ('low', 'normal', 'high')),
                solution text, assignee_id uuid, status text NOT NULL DEFAULT 'open',
                CONSTRAINT pk_ticket PRIMARY KEY (id));
            INSERT INTO itdesk.ticket (id, title, priority, assignee_id, created_at, updated_at)
                VALUES ('00000000-0000-7000-8000-000000000001', 'Was high', 'high', '{attends}', now(), now());
            INSERT INTO core.comment (id, document_key, record_id, body, created_at, created_by)
                VALUES (gen_random_uuid(), 'itdesk.ticket', '00000000-0000-7000-8000-000000000001', 'Said before', now(), '{attends}');
            """);

        await using var app = new OsmeApp(database.ConnectionString, Repo.Packages);
        var administrator = await app.AdministratorAsync();
        const string ticket = $"{Tickets}/00000000-0000-7000-8000-000000000001";
        var after = (await ApiTests.Send(administrator, HttpMethod.Get, ticket)).Body.GetProperty("data");
        var said = (await ApiTests.Send(administrator, HttpMethod.Get, $"{ticket}/comments")).Body.GetProperty("data");

        Assert.Equal("Alta", after.GetProperty("priority_id").GetProperty("name").GetString());
        Assert.Equal(attends, after.GetProperty("assignee_id").GetProperty("id").GetGuid());
        Assert.Contains("Said before", said.ToString());
        Assert.Equal(1L, await database.ScalarAsync<long>("SELECT count(*) FROM core.comment"));
    }
}
