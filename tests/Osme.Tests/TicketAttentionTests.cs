// SPDX-License-Identifier: LGPL-3.0-or-later
using System.Net;
using System.Text.Json;

namespace Osme.Tests;

/// <summary>
/// A ticket is taken, assigned, moved and closed with its solution (specs/tickets-de-ti; change
/// 0-3-1, decisions 3, 10 to 13 and 15). The module only declares it: the core enforces everything.
/// </summary>
public class TicketAttentionTests
{
    private const string Tickets = "/api/docs/itdesk.ticket";
    private const string Assignable = Tickets + "/fields/assignee_id/accounts";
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

        public async Task<(HttpClient Browser, Guid Id)> AccountAsync(string username, string role)
        {
            var account = await Database.AddAccountAsync(username);
            await Database.GiveRoleAsync(account, role);
            var browser = App.Browser();
            Assert.Equal(HttpStatusCode.OK, (await OsmeApp.SignInAsync(browser, username)).Status);
            return (browser, account);
        }

        public async ValueTask DisposeAsync()
        {
            await App.DisposeAsync();
            await Database.DisposeAsync();
        }
    }

    private static async Task<JsonElement> RaiseAsync(HttpClient browser, string title = "Printer down")
    {
        var raised = await ApiTests.Send(browser, HttpMethod.Post, Tickets, new { title });
        Assert.Equal(HttpStatusCode.Created, raised.Status);
        return raised.Body.GetProperty("data");
    }

    private static string Id(JsonElement ticket) => ticket.GetProperty("id").GetString()!;
    private static string? Status(JsonElement ticket) => ticket.GetProperty("status").GetString();
    private static string? Assignee(JsonElement ticket) =>
        ticket.GetProperty("assignee_id").ValueKind == JsonValueKind.Null ? null : ticket.GetProperty("assignee_id").GetProperty("name").GetString();

    private static Task<(HttpStatusCode Status, JsonElement Body)> PatchAsync(HttpClient browser, JsonElement ticket, object body) =>
        ApiTests.Send(browser, HttpMethod.Patch, $"{Tickets}/{Id(ticket)}", body);

    /// <summary>Applies a change that must be accepted and returns the ticket as it was left.</summary>
    private static async Task<JsonElement> ChangeAsync(HttpClient browser, JsonElement ticket, Dictionary<string, object?> changes)
    {
        changes["version"] = ticket.GetProperty("version").GetInt32();
        var changed = await PatchAsync(browser, ticket, changes);
        Assert.True(changed.Status == HttpStatusCode.OK, changed.Body.GetRawText());
        return changed.Body.GetProperty("data");
    }

    private static Task<JsonElement> MoveAsync(HttpClient browser, JsonElement ticket, string status, string? solution = null) =>
        ChangeAsync(browser, ticket, solution is null ? new() { ["status"] = status } : new() { ["status"] = status, ["solution"] = solution });

    private static async Task<JsonElement> ReadAsync(HttpClient browser, JsonElement ticket) =>
        (await ApiTests.Send(browser, HttpMethod.Get, $"{Tickets}/{Id(ticket)}")).Body.GetProperty("data");

    private static string Code((HttpStatusCode Status, JsonElement Body) response) =>
        response.Body.GetProperty("error").GetProperty("code").GetString()!;

    private static void AssertInvalid((HttpStatusCode Status, JsonElement Body) response, string field, string code)
    {
        Assert.Equal((HttpStatusCode.UnprocessableEntity, "validation"), (response.Status, Code(response)));
        var refused = Assert.Single(response.Body.GetProperty("error").GetProperty("fields").EnumerateArray());
        Assert.Equal((field, code), (refused.GetProperty("field").GetString(), refused.GetProperty("code").GetString()));
    }

    private static async Task<string[]> HistoryAsync(HttpClient browser, JsonElement ticket) =>
        [.. (await ApiTests.Send(browser, HttpMethod.Get, $"{Tickets}/{Id(ticket)}/history")).Body.GetProperty("data").EnumerateArray()
            .Select(e => $"{e.GetProperty("by").GetString()}: " + string.Join("; ", e.GetProperty("changes").EnumerateArray()
                .Select(c => $"{c.GetProperty("label").GetString()} {c.GetProperty("old").GetString()}>{c.GetProperty("new").GetString()}")))];

    [Fact]
    public async Task The_ticket_declares_its_four_states_its_transitions_the_solution_and_who_it_is_assigned_to()
    {
        await using var desk = await Desk.StartAsync();

        var ticket = (await ApiTests.Send(desk.Administrator, HttpMethod.Get, "/api/meta/itdesk.ticket")).Body.GetProperty("data");

        Assert.Equal(
            ["open|Abierto|info|True|False", "in_progress|En proceso|warning|False|False",
             "resolved|Resuelto|success|False|False", "closed|Cerrado|neutral|False|True"],
            ticket.GetProperty("states").EnumerateArray().Select(s =>
                $"{s.GetProperty("value").GetString()}|{s.GetProperty("label").GetString()}|{s.GetProperty("tone").GetString()}|"
                + $"{s.GetProperty("isInitial").GetBoolean()}|{s.GetProperty("isFinal").GetBoolean()}"));
        Assert.Equal(
            ["open>in_progress Iniciar", "in_progress>resolved Resolver", "resolved>closed Cerrar", "resolved>in_progress Reabrir"],
            ticket.GetProperty("transitions").EnumerateArray().Select(t =>
                $"{t.GetProperty("from").GetString()}>{t.GetProperty("to").GetString()} {t.GetProperty("label").GetString()}"));
        var fields = ticket.GetProperty("fields").EnumerateArray().ToDictionary(f => f.GetProperty("name").GetString()!);
        Assert.Equal(["title", "description", "priority_id", "solution", "assignee_id", "status", "created_at"], fields.Keys);
        Assert.Equal(
            ("Solución", "long_text", 10_000, false, "resolved"),
            (fields["solution"].GetProperty("label").GetString(), fields["solution"].GetProperty("type").GetString(),
                fields["solution"].GetProperty("maxLength").GetInt32(), fields["solution"].GetProperty("required").GetBoolean(),
                fields["solution"].GetProperty("requiredIn")[0].GetString()));
        Assert.Equal(
            ("Asignado a", "account", false),
            (fields["assignee_id"].GetProperty("label").GetString(), fields["assignee_id"].GetProperty("type").GetString(),
                fields["assignee_id"].GetProperty("required").GetBoolean()));
        // The list shows the state and who attends each ticket.
        Assert.True(fields["status"].GetProperty("inList").GetBoolean());
        Assert.True(fields["assignee_id"].GetProperty("inList").GetBoolean());
    }

    [Fact]
    public async Task A_ticket_goes_from_open_to_closed_and_its_history_shows_each_change_of_state_with_who_made_it()
    {
        await using var desk = await Desk.StartAsync();
        var (requester, _) = await desk.AccountAsync("requester", Requester);
        var (technician, _) = await desk.AccountAsync("technician", Technician);
        var ticket = await RaiseAsync(requester);
        Assert.Equal(("open", null), (Status(ticket), Assignee(ticket)));

        ticket = await MoveAsync(technician, ticket, "in_progress");
        ticket = await MoveAsync(technician, ticket, "resolved", "Replaced the toner");
        ticket = await MoveAsync(technician, ticket, "closed");

        Assert.Equal(("closed", "Replaced the toner"), (Status(ticket), ticket.GetProperty("solution").GetString()));
        var history = await HistoryAsync(technician, ticket);
        Assert.Equal(
            ["technician Test: Estado Resuelto>Cerrado", "technician Test: Solución >Replaced the toner; Estado En proceso>Resuelto",
             "technician Test: Estado Abierto>En proceso"],
            history[..3]);
        Assert.StartsWith("requester Test: ", history[3]);
    }

    [Fact]
    public async Task A_resolved_ticket_goes_back_to_in_progress_keeping_its_solution_which_can_be_corrected()
    {
        await using var desk = await Desk.StartAsync();
        var (technician, _) = await desk.AccountAsync("technician", Technician);
        var ticket = await MoveAsync(technician, await MoveAsync(technician, await RaiseAsync(technician), "in_progress"), "resolved", "First try");

        ticket = await MoveAsync(technician, ticket, "in_progress");
        Assert.Equal(("in_progress", "First try"), (Status(ticket), ticket.GetProperty("solution").GetString()));

        ticket = await ChangeAsync(technician, ticket, new() { ["solution"] = "Second try" });
        Assert.Equal("Second try", ticket.GetProperty("solution").GetString());
    }

    [Theory]
    [InlineData("resolved", "in_progress")]
    [InlineData("closed", "in_progress")]
    public async Task From_open_one_only_goes_to_in_progress(string skipped, string allowed)
    {
        await using var desk = await Desk.StartAsync();
        var ticket = await RaiseAsync(desk.Administrator);

        var refused = await PatchAsync(desk.Administrator, ticket, new { status = skipped, solution = "Done at once", version = 1 });

        AssertInvalid(refused, "status", "invalid_transition");
        Assert.Equal([allowed], refused.Body.GetProperty("error").GetProperty("fields")[0].GetProperty("options").EnumerateArray().Select(o => o.GetString()));
        Assert.Equal("open", Status(await ReadAsync(desk.Administrator, ticket)));
    }

    [Fact]
    public async Task A_closed_ticket_takes_no_change_of_state_data_nor_assignment()
    {
        await using var desk = await Desk.StartAsync();
        var (technician, technicianId) = await desk.AccountAsync("technician", Technician);
        var ticket = await RaiseAsync(technician);
        foreach (var (status, solution) in new[] { ("in_progress", null), ("resolved", "Fixed"), ("closed", (string?)null) })
            ticket = await MoveAsync(technician, ticket, status, solution);
        var version = ticket.GetProperty("version").GetInt32();

        foreach (var body in new object[]
        {
            new { status = "in_progress", version }, new { status = "open", version }, new { title = "Rewritten", version },
            new { assignee_id = technicianId, version }, new { solution = "Another", version },
        })
        {
            var refused = await PatchAsync(technician, ticket, body);
            Assert.Equal((HttpStatusCode.Conflict, "final"), (refused.Status, Code(refused)));
        }
        var after = await ReadAsync(technician, ticket);
        Assert.Equal(("closed", "Printer down", null, "Fixed"), (Status(after), after.GetProperty("title").GetString(), Assignee(after), after.GetProperty("solution").GetString()));
    }

    [Fact]
    public async Task A_ticket_is_not_resolved_without_its_solution_nor_left_resolved_without_one()
    {
        await using var desk = await Desk.StartAsync();
        var (technician, _) = await desk.AccountAsync("technician", Technician);
        var ticket = await MoveAsync(technician, await RaiseAsync(technician), "in_progress");

        AssertInvalid(await PatchAsync(technician, ticket, new { status = "resolved", version = 2 }), "solution", "required");
        Assert.Equal("in_progress", Status(await ReadAsync(technician, ticket)));

        ticket = await MoveAsync(technician, ticket, "resolved", "Replaced the toner");
        AssertInvalid(await PatchAsync(technician, ticket, new { solution = " ", version = 3 }), "solution", "required");
        Assert.Equal("Replaced the toner", (await ReadAsync(technician, ticket)).GetProperty("solution").GetString());
    }

    [Fact]
    public async Task The_solution_takes_up_to_ten_thousand_characters()
    {
        await using var desk = await Desk.StartAsync();
        var ticket = await RaiseAsync(desk.Administrator);

        var over = await PatchAsync(desk.Administrator, ticket, new { solution = new string('a', 10_001), version = 1 });
        var at = await PatchAsync(desk.Administrator, ticket, new { solution = new string('a', 10_000), version = 1 });

        AssertInvalid(over, "solution", "too_long");
        Assert.Equal(10_000, over.Body.GetProperty("error").GetProperty("fields")[0].GetProperty("maxLength").GetInt32());
        Assert.Equal(HttpStatusCode.OK, at.Status);
    }

    [Fact]
    public async Task A_technician_takes_a_ticket_assigns_it_to_a_colleague_and_leaves_it_unassigned_without_moving_its_state()
    {
        await using var desk = await Desk.StartAsync();
        var (technician, technicianId) = await desk.AccountAsync("technician", Technician);
        var (_, colleagueId) = await desk.AccountAsync("colleague", Technician);
        var ticket = await RaiseAsync(technician);

        var taken = await ChangeAsync(technician, ticket, new() { ["assignee_id"] = technicianId });
        var passed = await ChangeAsync(technician, taken, new() { ["assignee_id"] = colleagueId });
        var freed = await ChangeAsync(technician, passed, new() { ["assignee_id"] = null });

        Assert.Equal(
            [("technician Test", "open"), ("colleague Test", "open"), (null, "open")],
            new[] { taken, passed, freed }.Select(t => (Assignee(t), Status(t))));
        Assert.Equal(
            ["technician Test: Asignado a colleague Test>", "technician Test: Asignado a technician Test>colleague Test",
             "technician Test: Asignado a >technician Test"],
            (await HistoryAsync(technician, ticket))[..3]);
    }

    [Fact]
    public async Task A_ticket_is_assigned_only_to_an_active_account_that_can_change_tickets()
    {
        await using var desk = await Desk.StartAsync();
        var (technician, _) = await desk.AccountAsync("technician", Technician);
        var (_, requesterId) = await desk.AccountAsync("requester", Requester);
        var ticket = await RaiseAsync(technician);

        AssertInvalid(await PatchAsync(technician, ticket, new { assignee_id = requesterId, version = 1 }), "assignee_id", "invalid_account");
        Assert.Null(Assignee(await ReadAsync(technician, ticket)));
    }

    [Fact]
    public async Task A_requester_sees_the_state_who_attends_and_the_solution_of_their_ticket_and_can_do_nothing_to_it()
    {
        await using var desk = await Desk.StartAsync();
        var (requester, _) = await desk.AccountAsync("requester", Requester);
        var (technician, technicianId) = await desk.AccountAsync("technician", Technician);
        var ticket = await RaiseAsync(requester);
        ticket = await ChangeAsync(technician, ticket, new() { ["assignee_id"] = technicianId, ["status"] = "in_progress" });
        ticket = await MoveAsync(technician, ticket, "resolved", "Replaced the toner");

        var seen = await ReadAsync(requester, ticket);
        Assert.Equal(("resolved", "technician Test", "Replaced the toner"), (Status(seen), Assignee(seen), seen.GetProperty("solution").GetString()));
        // Of whoever attends it, the name and the identifier: no username nor anything else.
        Assert.Equal(["id", "name"], seen.GetProperty("assignee_id").EnumerateObject().Select(p => p.Name));
        var listed = (await ApiTests.Send(requester, HttpMethod.Get, Tickets)).Body.GetProperty("data")[0];
        Assert.Equal(("resolved", "technician Test"), (Status(listed), Assignee(listed)));

        var description = (await ApiTests.Send(requester, HttpMethod.Get, "/api/meta/itdesk.ticket")).Body.GetProperty("data");
        Assert.Equal((false, false), (description.GetProperty("canUpdate").GetBoolean(), description.GetProperty("canReadHistory").GetBoolean()));
        var version = ticket.GetProperty("version").GetInt32();
        foreach (var body in new object[] { new { title = "Mine, rewritten", version }, new { status = "closed", version }, new { assignee_id = (string?)null, version } })
            Assert.Equal(HttpStatusCode.Forbidden, (await PatchAsync(requester, ticket, body)).Status);
        Assert.Equal(HttpStatusCode.Forbidden, (await ApiTests.Send(requester, HttpMethod.Get, $"{Tickets}/{Id(ticket)}/history")).Status);
        var accounts = await ApiTests.Send(requester, HttpMethod.Get, Assignable);
        Assert.Equal((HttpStatusCode.Forbidden, JsonValueKind.Null), (accounts.Status, accounts.Body.GetProperty("data").ValueKind));
    }

    [Fact]
    public async Task A_ticket_is_born_unassigned_and_without_solution_whatever_whoever_raises_it_sends()
    {
        await using var desk = await Desk.StartAsync();
        var (requester, _) = await desk.AccountAsync("requester", Requester);
        var (_, technicianId) = await desk.AccountAsync("technician", Technician);

        var raised = await ApiTests.Send(requester, HttpMethod.Post, Tickets, new
        {
            title = "Printer down", assignee_id = technicianId, solution = "Solved before it was seen", status = "resolved",
        });

        Assert.Equal(HttpStatusCode.Created, raised.Status);
        var ticket = raised.Body.GetProperty("data");
        Assert.Equal(("open", null, JsonValueKind.Null), (Status(ticket), Assignee(ticket), ticket.GetProperty("solution").ValueKind));
    }

    [Fact]
    public async Task Editing_follows_the_rules_of_creating_an_option_that_does_not_exist_is_refused_and_an_empty_one_goes_back_to_its_default()
    {
        await using var desk = await Desk.StartAsync();
        // The option field of the module is now the tone of a priority (change 0-3-2).
        const string priorities = "/api/docs/itdesk.priority";
        var added = await ApiTests.Send(desk.Administrator, HttpMethod.Post, priorities, new { name = "Puede esperar", tone = "info" });
        var priority = added.Body.GetProperty("data");
        var id = priority.GetProperty("id").GetString();

        var refused = await ApiTests.Send(desk.Administrator, HttpMethod.Patch, $"{priorities}/{id}", new { tone = "loud", version = 1 });
        AssertInvalid(refused, "tone", "invalid_option");
        Assert.Equal(
            ["neutral", "info", "success", "warning", "danger"],
            refused.Body.GetProperty("error").GetProperty("fields")[0].GetProperty("options").EnumerateArray().Select(o => o.GetString()));

        // Empty means the default, when creating and when editing (change 0-3-1, decision 16.10).
        var emptied = await ApiTests.Send(desk.Administrator, HttpMethod.Patch, $"{priorities}/{id}", new { tone = "", version = 1 });
        Assert.Equal("neutral", emptied.Body.GetProperty("data").GetProperty("tone").GetString());
    }

    [Fact]
    public async Task A_technician_gets_the_accounts_a_ticket_can_be_assigned_to()
    {
        await using var desk = await Desk.StartAsync();
        var (technician, _) = await desk.AccountAsync("technician", Technician);
        await desk.AccountAsync("colleague", Technician);
        await desk.AccountAsync("requester", Requester);

        var accounts = (await ApiTests.Send(technician, HttpMethod.Get, Assignable)).Body.GetProperty("data");

        Assert.Equal(
            ["Ana Admin", "colleague Test", "technician Test"],
            accounts.EnumerateArray().Select(a => a.GetProperty("name").GetString()).Order(StringComparer.Ordinal));
    }

    [Fact]
    public async Task Tickets_raised_before_there_were_states_show_up_open_and_unassigned_with_their_data_as_it_was()
    {
        await using var database = await TestDatabase.CreateAsync();
        // The table as the change 0-2-6 left it, with one ticket in it.
        await Osme.Core.Access.CoreSchema.EnsureAsync(database.DataSource);
        await database.ScalarAsync<object>("""
            CREATE SCHEMA itdesk;
            CREATE TABLE itdesk.ticket (
                id uuid NOT NULL, company_id uuid, created_at timestamptz NOT NULL, created_by uuid, updated_at timestamptz NOT NULL,
                updated_by uuid, version integer NOT NULL DEFAULT 1, custom jsonb NOT NULL DEFAULT '{}',
                title text NOT NULL, description text,
                priority text NOT NULL DEFAULT 'normal' CONSTRAINT ck_ticket__priority CHECK (priority IN ('low', 'normal', 'high')),
                CONSTRAINT pk_ticket PRIMARY KEY (id));
            INSERT INTO itdesk.ticket (id, title, description, priority, created_at, updated_at)
            VALUES (gen_random_uuid(), 'From before', 'As it was', 'high', now(), now());
            """);

        await using var app = new OsmeApp(database.ConnectionString, Repo.Packages);
        var administrator = await app.AdministratorAsync();
        var ticket = (await ApiTests.Send(administrator, HttpMethod.Get, Tickets)).Body.GetProperty("data")[0];

        Assert.Equal(
            ("From before", "As it was", "Alta", "open", null, 1),
            (ticket.GetProperty("title").GetString(), ticket.GetProperty("description").GetString(),
                ticket.GetProperty("priority_id").GetProperty("name").GetString(),
                Status(ticket), Assignee(ticket), ticket.GetProperty("version").GetInt32()));
        Assert.Equal(JsonValueKind.Null, ticket.GetProperty("solution").ValueKind);
        // And it can be attended like any other.
        Assert.Equal("in_progress", Status(await MoveAsync(administrator, ticket, "in_progress")));
    }
}
