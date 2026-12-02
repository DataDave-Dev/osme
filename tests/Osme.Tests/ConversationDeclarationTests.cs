// SPDX-License-Identifier: LGPL-3.0-or-later
using System.Net;
using Microsoft.Extensions.Logging;
using Osme.Core.Access;
using Osme.Core.Contracts;
using Osme.Core.Documents;
using Osme.Core.Packages;

namespace Osme.Tests;

/// <summary>
/// A document says whether its records take comments and attachments, and from that comes the
/// permission to comment them (specs/comentarios, specs/adjuntos and specs/permisos-por-modulo;
/// change 0-3-3, decisions 6, 19 and 21). talk brings four documents: case takes both, memo only
/// comments, folder only attachments and plain neither.
/// </summary>
public class ConversationDeclarationTests
{
    [Document("Both", Comments = true, Attachments = true)]
    private sealed class Both
    {
        [Field("Title")]
        public string? Title { get; set; }
    }

    [Document("Neither")]
    private sealed class Neither
    {
        [Field("Title")]
        public string? Title { get; set; }
    }

    [Document("Only comments", Comments = true)]
    private sealed class OnlyComments
    {
        [Field("Title")]
        public string? Title { get; set; }
    }

    [Document("Only attachments", Attachments = true)]
    private sealed class OnlyAttachments
    {
        [Field("Title")]
        public string? Title { get; set; }
    }

    private static PermissionCatalog Catalog() => new(PackageLoader.Load(Repo.TalkPackages, new CapturingLogger()));

    [Theory]
    [InlineData(typeof(Both), true, true)]
    [InlineData(typeof(OnlyComments), true, false)]
    [InlineData(typeof(OnlyAttachments), false, true)]
    [InlineData(typeof(Neither), false, false)]
    public void A_document_declares_on_its_own_whether_it_takes_comments_and_attachments(Type type, bool comments, bool attachments)
    {
        var document = DocumentModelBuilder.FromType("sample", type);

        Assert.Equal((comments, attachments), (document.Comments, document.Attachments));
    }

    [Fact]
    public async Task The_description_says_whether_the_document_takes_comments_and_attachments_and_whether_the_account_may_comment()
    {
        await using var database = await TestDatabase.CreateAsync();
        await using var app = new OsmeApp(database.ConnectionString, Repo.TalkPackages);
        var administrator = await app.AdministratorAsync();
        var reader = await database.AddAccountAsync("reader");
        await database.GiveRoleAsync(reader, "Reader");
        var browser = app.Browser();
        Assert.Equal(HttpStatusCode.OK, (await OsmeApp.SignInAsync(browser, "reader")).Status);

        (bool, bool, bool) Shown(System.Text.Json.JsonElement data) =>
            (data.GetProperty("comments").GetBoolean(), data.GetProperty("attachments").GetBoolean(), data.GetProperty("canComment").GetBoolean());
        async Task<(bool, bool, bool)> DescribedAsync(HttpClient client, string key) =>
            Shown((await ApiTests.Send(client, HttpMethod.Get, $"/api/meta/{key}")).Body.GetProperty("data"));

        Assert.Equal((true, true, true), await DescribedAsync(administrator, "talk.case"));
        Assert.Equal((true, false, true), await DescribedAsync(administrator, "talk.memo"));
        Assert.Equal((false, true, true), await DescribedAsync(administrator, "talk.folder"));
        // Nobody comments what takes neither, not even who is allowed everything.
        Assert.Equal((false, false, false), await DescribedAsync(administrator, "talk.plain"));
        // Seeing is not commenting.
        Assert.Equal((true, true, false), await DescribedAsync(browser, "talk.case"));
    }

    [Fact]
    public void Only_a_document_that_takes_comments_or_attachments_gets_the_permission_to_comment()
    {
        var catalog = Catalog();

        var documents = Assert.Single(catalog.Packages).Documents.ToDictionary(d => d.Key);
        Assert.Equal("talk.case.comment", documents["talk.case"].Comment);
        Assert.Equal("talk.memo.comment", documents["talk.memo"].Comment);
        Assert.Equal("talk.folder.comment", documents["talk.folder"].Comment);
        Assert.Null(documents["talk.plain"].Comment);

        Assert.True(catalog.Contains("talk.case.comment"));
        Assert.False(catalog.Contains("talk.plain.comment"));
        // What the administrator has: every permission that exists, and none that does not.
        Assert.Contains(catalog.All, p => p.Key == "talk.folder.comment");
        Assert.DoesNotContain(catalog.All, p => p.Key == "talk.plain.comment");
    }

    [Fact]
    public async Task The_catalog_the_role_editor_is_drawn_from_offers_commenting_only_where_there_is_something_to_comment()
    {
        await using var database = await TestDatabase.CreateAsync();
        await using var app = new OsmeApp(database.ConnectionString, Repo.TalkPackages);
        var administrator = await app.AdministratorAsync();

        var catalog = (await ApiTests.Send(administrator, HttpMethod.Get, "/api/permissions")).Body.GetProperty("data");

        var documents = catalog.GetProperty("packages").EnumerateArray().Single().GetProperty("documents").EnumerateArray()
            .ToDictionary(d => d.GetProperty("key").GetString()!, d => d.GetProperty("comment").GetString());
        Assert.Equal("talk.case.comment", documents["talk.case"]);
        Assert.Equal("talk.folder.comment", documents["talk.folder"]);
        Assert.Null(documents["talk.plain"]);
    }

    [Fact]
    public void Commenting_needs_reading_and_takes_no_scope_of_its_own()
    {
        var catalog = Catalog();

        Assert.Equal(new Requirement("talk.case.read", "comment_without_read", "talk.case"), catalog.RequirementOf("talk.case.comment"));
        Assert.False(catalog.IsRead("talk.case.comment"));
    }

    [Fact]
    public void A_factory_role_declares_what_it_comments()
    {
        var talk = PackageLoader.Load(Repo.TalkPackages, new CapturingLogger()).Single(p => p.Manifest.Name == "talk");

        var client = talk.FactoryRoles.Single(r => r.Name == "client");
        Assert.Equal(
            ["talk.case.comment:all", "talk.case.create:all", "talk.case.read:own"],
            client.Grants.Select(g => $"{g.Key}:{g.Scope}").Order(StringComparer.Ordinal));
        Assert.DoesNotContain(talk.FactoryRoles.Single(r => r.Name == "reader").Grants, g => g.Key == "talk.case.comment");
    }

    [Fact]
    public void A_factory_role_that_comments_a_document_which_takes_neither_does_not_load()
    {
        var logger = new CapturingLogger();

        var loaded = PackageLoader.Load(Repo.BadRolePackages, logger);

        Assert.DoesNotContain(loaded, p => p.Manifest.Name == "mute_commenter");
        Assert.Contains(logger.Entries, e =>
            e.Level == LogLevel.Warning && e.Message.Contains("mute_commenter") && e.Message.Contains("chatter") && e.Message.Contains("ledger"));
    }

    [Fact]
    public async Task A_role_does_not_keep_commenting_without_reading_nor_with_the_scope_of_ones_own_nor_on_a_document_that_takes_neither()
    {
        await using var db = await RolesDatabase.CreateAsync(Repo.TalkPackages);
        var before = (await db.Roles.ListAsync()).Count;

        var blind = await db.Roles.CreateAsync("Blind", [new("talk.case.comment", "all")], null);
        var narrow = await db.Roles.CreateAsync("Narrow", [new("talk.case.read", "own"), new("talk.case.comment", "own")], null);
        var mute = await db.Roles.CreateAsync("Mute", [new("talk.plain.read", "all"), new("talk.plain.comment", "all")], null);

        Assert.Equal([("permissions", "comment_without_read", "talk.case")], Shown(blind));
        Assert.Equal([("permissions", "invalid_scope", "talk.case.comment")], Shown(narrow));
        Assert.Equal([("permissions", "unknown_permission", "talk.plain.comment")], Shown(mute));
        Assert.Equal(before, (await db.Roles.ListAsync()).Count);
    }

    [Fact]
    public async Task A_role_keeps_commenting_together_with_reading_at_least_ones_own()
    {
        await using var db = await RolesDatabase.CreateAsync(Repo.TalkPackages);

        var change = await db.Roles.CreateAsync("Chatty", [new("talk.case.read", "own"), new("talk.case.comment", "all")], null);

        Assert.Empty(change.Errors);
        var account = await db.AccountWithAsync("chatty", "Chatty");
        Assert.Equal(["talk.case.comment:all", "talk.case.read:own"], await db.PermissionsOfAsync(account));
    }

    [Fact]
    public async Task A_factory_role_created_before_does_not_receive_the_permission_to_comment()
    {
        // The roles of a package are written once: a start with a newer package leaves them as they are
        // (change 0-3-3, decision 15).
        await using var db = await RolesDatabase.CreateAsync(Repo.TalkPackages);
        var client = await db.RoleAsync("Client");
        await db.Roles.UpdateAsync(client.Id, null, [new("talk.case.read", "own"), new("talk.case.create", "all")], null, null);

        await db.StartAsync(Repo.TalkPackages);

        Assert.DoesNotContain((await db.RoleAsync("Client")).Permissions, p => p.Key == "talk.case.comment");
    }

    private static (string, string, string)[] Shown(RoleChange change) =>
        [.. change.Errors.Select(e => (e.Field, e.Code, string.Join(",", e.Values ?? [])))];
}
