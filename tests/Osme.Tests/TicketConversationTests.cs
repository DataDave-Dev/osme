// SPDX-License-Identifier: LGPL-3.0-or-later
using System.Net;
using System.Text.Json;
using static Osme.Tests.AttachmentsTests;

namespace Osme.Tests;

/// <summary>
/// The ticket is talked over: comments, internal notes and files, with the factory roles of a new
/// installation (specs/tickets-de-ti; change 0-3-3).
/// </summary>
public class TicketConversationTests
{
    private const string Tickets = "/api/docs/itdesk.ticket";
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

    private static Task<string> RaiseAsync(HttpClient browser) => CreateAsync(browser, Tickets);

    private static async Task<JsonElement> TicketAsync(HttpClient browser, string id) =>
        (await ApiTests.Send(browser, HttpMethod.Get, $"{Tickets}/{id}")).Body.GetProperty("data");

    private static async Task<JsonElement[]> CommentsAsync(HttpClient browser, string id)
    {
        var read = await ApiTests.Send(browser, HttpMethod.Get, $"{Tickets}/{id}/comments");
        Assert.True(read.Status == HttpStatusCode.OK, read.Body.GetRawText());
        return [.. read.Body.GetProperty("data").GetProperty("items").EnumerateArray()];
    }

    private static async Task<string> SaidAsync(HttpClient browser, string id, string text, string[]? files = null, bool isInternal = false)
    {
        var published = await PublishAsync(browser, id, text, files ?? [], isInternal, Tickets);
        Assert.True(published.Status == HttpStatusCode.Created, published.Body.GetRawText());
        return published.Body.GetProperty("data").GetProperty("id").GetString()!;
    }

    private static Task<HttpResponseMessage> DownloadAsync(HttpClient browser, string id, string file) =>
        browser.GetAsync($"{Tickets}/{id}/attachments/{file}");

    private static async Task MoveAsync(HttpClient browser, string id, string status, string? solution = null)
    {
        var version = (await TicketAsync(browser, id)).GetProperty("version").GetInt32();
        var moved = await ApiTests.Send(browser, HttpMethod.Patch, $"{Tickets}/{id}", new { version, status, solution });
        Assert.True(moved.Status == HttpStatusCode.OK, moved.Body.GetRawText());
    }

    [Fact]
    public async Task The_ticket_takes_comments_and_attachments_and_both_factory_roles_may_comment_it()
    {
        await using var desk = await Desk.StartAsync();
        var requester = await desk.AccountAsync("requester", Requester);
        var technician = await desk.AccountAsync("technician", Technician);

        foreach (var browser in new[] { requester, technician })
        {
            var meta = (await ApiTests.Send(browser, HttpMethod.Get, "/api/meta/itdesk.ticket")).Body.GetProperty("data");
            Assert.True(meta.GetProperty("comments").GetBoolean());
            Assert.True(meta.GetProperty("attachments").GetBoolean());
            Assert.True(meta.GetProperty("canComment").GetBoolean());
        }
    }

    [Fact]
    public async Task The_requester_explains_and_shows_the_problem_the_technician_answers_and_the_ticket_does_not_move()
    {
        await using var desk = await Desk.StartAsync();
        var requester = await desk.AccountAsync("requester", Requester);
        var technician = await desk.AccountAsync("technician", Technician);
        var id = await RaiseAsync(requester);
        var before = (await TicketAsync(technician, id)).GetRawText();

        var photo = await UploadedAsync(requester, id, "pantalla.png", Png, pending: true, Tickets);
        await SaidAsync(requester, id, "No enciende", [photo]);
        await UploadedAsync(requester, id, "factura.pdf", Padded("%PDF-1.7\n"u8.ToArray()), document: Tickets);
        await SaidAsync(technician, id, "Lo reviso hoy");

        // The technician reads what the requester said and takes its photo; the requester reads the answer.
        var read = await CommentsAsync(technician, id);
        Assert.Equal(["Lo reviso hoy", "No enciende"], read.Select(c => c.GetProperty("body").GetString()));
        Assert.Equal("pantalla.png", read[1].GetProperty("attachments")[0].GetProperty("name").GetString());
        using (var download = await DownloadAsync(technician, id, photo))
            Assert.Equal(Png, await download.Content.ReadAsByteArrayAsync());
        Assert.Equal(["Lo reviso hoy", "No enciende"], (await CommentsAsync(requester, id)).Select(c => c.GetProperty("body").GetString()));
        // Neither its state, nor who has it, nor its solution, nor its version.
        Assert.Equal(before, (await TicketAsync(technician, id)).GetRawText());
    }

    [Fact]
    public async Task Technicians_leave_each_other_internal_notes_the_requester_gets_no_sign_of()
    {
        await using var desk = await Desk.StartAsync();
        var requester = await desk.AccountAsync("requester", Requester);
        var technician = await desk.AccountAsync("technician", Technician);
        var colleague = await desk.AccountAsync("colleague", Technician);
        var id = await RaiseAsync(requester);
        var capture = await UploadedAsync(technician, id, "entre nosotros.png", Png, pending: true, Tickets);
        await SaidAsync(technician, id, "Es la fuente, ya van tres", [capture], isInternal: true);

        var note = Assert.Single(await CommentsAsync(colleague, id));
        Assert.True(note.GetProperty("isInternal").GetBoolean());
        using (var seen = await DownloadAsync(colleague, id, capture)) Assert.Equal(Png, await seen.Content.ReadAsByteArrayAsync());

        Assert.Empty(await CommentsAsync(requester, id));
        using (var asked = await DownloadAsync(requester, id, capture)) Assert.Equal(HttpStatusCode.NotFound, asked.StatusCode);
        var attachments = await ApiTests.Send(requester, HttpMethod.Get, $"{Tickets}/{id}/attachments");
        Assert.Equal("[]", attachments.Body.GetProperty("data").GetRawText());

        // Nor may the requester leave one.
        var refused = await PublishAsync(requester, id, "Nota mía", [], isInternal: true, Tickets);
        Assert.Equal((HttpStatusCode.Forbidden, "forbidden"), (refused.Status, Code(refused)));
        Assert.Equal(1L, await desk.Database.ScalarAsync<long>("SELECT count(*) FROM core.comment"));
    }

    [Fact]
    public async Task A_closed_ticket_takes_no_comment_nor_file_and_keeps_showing_them_and_a_reopened_one_takes_them_again()
    {
        await using var desk = await Desk.StartAsync();
        var technician = await desk.AccountAsync("technician", Technician);
        var id = await RaiseAsync(technician);
        var file = await UploadedAsync(technician, id, "evidencia.png", Png, document: Tickets);
        await SaidAsync(technician, id, "Antes de cerrar");
        await MoveAsync(technician, id, "in_progress");
        await MoveAsync(technician, id, "resolved", "Se cambió la fuente");

        // Resolved and reopened: it is talked over again.
        await MoveAsync(technician, id, "in_progress");
        await SaidAsync(technician, id, "Volvió a fallar");
        var again = await UploadedAsync(technician, id, "otra vez.png", Png, document: Tickets);
        await MoveAsync(technician, id, "resolved", "Se cambió la tarjeta");
        await MoveAsync(technician, id, "closed");

        var comment = await PublishAsync(technician, id, "Tarde", [], document: Tickets);
        var upload = await UploadAsync(technician, id, "tarde.png", Png, document: Tickets);
        var removal = await ApiTests.Send(technician, HttpMethod.Delete, $"{Tickets}/{id}/attachments/{file}");
        Assert.Equal((HttpStatusCode.Conflict, "final"), (comment.Status, Code(comment)));
        Assert.Equal((HttpStatusCode.Conflict, "final"), (upload.Status, Code(upload)));
        Assert.Equal((HttpStatusCode.Conflict, "final"), (removal.Status, Code(removal)));
        Assert.Equal(["Volvió a fallar", "Antes de cerrar"], (await CommentsAsync(technician, id)).Select(c => c.GetProperty("body").GetString()));
        using var download = await DownloadAsync(technician, id, file);
        Assert.Equal(Png, await download.Content.ReadAsByteArrayAsync());
        using var later = await DownloadAsync(technician, id, again);
        Assert.Equal(Png, await later.Content.ReadAsByteArrayAsync());
    }

    [Fact]
    public async Task A_role_made_to_measure_that_sees_every_ticket_and_comments_reads_and_leaves_internal_notes_without_changing_any()
    {
        await using var desk = await Desk.StartAsync();
        var created = await ApiTests.Send(desk.Administrator, HttpMethod.Post, "/api/roles", new
        {
            name = "Supervisor",
            permissions = new[] { new { key = "itdesk.ticket.read", scope = "all" }, new { key = "itdesk.ticket.comment", scope = "all" } },
        });
        Assert.True(created.Status == HttpStatusCode.Created, created.Body.GetRawText());
        var technician = await desk.AccountAsync("technician", Technician);
        var supervisor = await desk.AccountAsync("supervisor", "Supervisor");
        var id = await RaiseAsync(technician);
        await SaidAsync(technician, id, "Entre técnicos", isInternal: true);

        await SaidAsync(supervisor, id, "Visto", isInternal: true);

        Assert.Equal(["Visto", "Entre técnicos"], (await CommentsAsync(supervisor, id)).Select(c => c.GetProperty("body").GetString()));
        var meta = (await ApiTests.Send(supervisor, HttpMethod.Get, "/api/meta/itdesk.ticket")).Body.GetProperty("data");
        Assert.False(meta.GetProperty("canUpdate").GetBoolean());
        var change = await ApiTests.Send(supervisor, HttpMethod.Patch, $"{Tickets}/{id}", new { version = 1, status = "in_progress" });
        Assert.Equal((HttpStatusCode.Forbidden, "forbidden"), (change.Status, Code(change)));
    }
}
