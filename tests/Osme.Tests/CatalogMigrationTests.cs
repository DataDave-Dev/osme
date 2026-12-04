// SPDX-License-Identifier: LGPL-3.0-or-later
using System.Net;
using System.Text.Json;
using Osme.Core.Access;
using Osme.Core.Documents;
using Osme.Core.Packages;

namespace Osme.Tests;

/// <summary>
/// An option field gives way to a reference keeping the data (specs/motor-de-documentos, "Un
/// campo de opción se reemplaza por una referencia conservando los datos"; change 0-3-2,
/// decisions 3 and 16.18-19). The database is made by shelf as it was (a fixed list small,
/// normal, big, odd) and then started with shelf as it is (the catalog kind).
/// </summary>
public class CatalogMigrationTests
{
    private static IReadOnlyList<DocumentDescription> DocumentsOf(string path) =>
        PackageLoader.Load(path, new CapturingLogger()).Single(p => p.Manifest.Name == "shelf").Documents;

    private static readonly IReadOnlyList<DocumentDescription> Old = DocumentsOf(Repo.ShelfOldPackages);
    private static readonly IReadOnlyList<DocumentDescription> New = DocumentsOf(Repo.ShelfPackages);

    /// <summary>A database as the old version left it, with one item of each kind.</summary>
    private static async Task<TestDatabase> OldDatabaseAsync()
    {
        var database = await TestDatabase.CreateAsync();
        await CoreSchema.EnsureAsync(database.DataSource);
        var store = new DocumentStore(database.DataSource);
        await store.EnsureStructureAsync(Old);
        foreach (var kind in new[] { "small", "normal", "big", "odd" })
            await store.InsertAsync(Old.Single(), new Dictionary<string, string?> { ["title"] = $"A {kind} one", ["kind"] = kind });
        return database;
    }

    /// <summary>Each item as "title>name of its kind", by title.</summary>
    private static Task<string?> KindsAsync(TestDatabase database) => database.ScalarAsync<string>("""
        SELECT string_agg(i.title || '>' || coalesce(k.name, '-'), ',' ORDER BY i.title)
        FROM shelf.item i LEFT JOIN shelf.kind k ON k.id = i.kind_id
        """);

    private static Task<string?> ItemColumnsAsync(TestDatabase database) => database.ScalarAsync<string>("""
        SELECT string_agg(column_name || ':' || is_nullable, ',' ORDER BY column_name) FROM information_schema.columns
        WHERE table_schema = 'shelf' AND table_name = 'item' AND column_name LIKE '%kind%'
        """);

    private static Task<string?> StampsAsync(TestDatabase database) => database.ScalarAsync<string>(
        "SELECT string_agg(title || ':' || version || ':' || updated_at, ',' ORDER BY title) FROM shelf.item");

    [Fact]
    public async Task Old_records_end_up_at_the_factory_value_of_their_option_and_the_old_field_is_gone()
    {
        await using var database = await OldDatabaseAsync();
        var stamps = await StampsAsync(database);

        await new DocumentStore(database.DataSource).EnsureStructureAsync(New);

        // The one no factory value answers to takes the default.
        Assert.Equal("A big one>Big,A normal one>Regular,A odd one>Regular,A small one>Small", await KindsAsync(database));
        Assert.Equal("kind_id:NO,second_kind_id:YES", await ItemColumnsAsync(database));
        Assert.Equal(0L, await database.ScalarAsync<long>(
            "SELECT count(*) FROM pg_constraint WHERE conrelid = 'shelf.item'::regclass AND conname = 'ck_item__kind'"));
        // Nothing else of a record moved: neither its version nor when it was last changed.
        Assert.Equal(stamps, await StampsAsync(database));
        Assert.Equal(0L, await database.ScalarAsync<long>(
            "SELECT count(*) FROM core.change_log WHERE document_key = 'shelf.item' AND action = 'update'"));
    }

    [Fact]
    public async Task A_second_start_does_nothing_again_and_keeps_a_reference_changed_in_between()
    {
        await using var database = await OldDatabaseAsync();
        var store = new DocumentStore(database.DataSource);
        await store.EnsureStructureAsync(New);
        await database.DataSource.CreateCommand(
            "UPDATE shelf.item SET kind_id = (SELECT id FROM shelf.kind WHERE name = 'Big') WHERE title = 'A small one'").ExecuteNonQueryAsync();
        // The customer also chose another default: nothing is moved to it.
        await database.DataSource.CreateCommand("""
            UPDATE shelf.kind SET is_default = false WHERE name = 'Regular';
            UPDATE shelf.kind SET is_default = true WHERE name = 'Small';
            """).ExecuteNonQueryAsync();

        await store.EnsureStructureAsync(New);
        await new DocumentStore(database.DataSource).EnsureStructureAsync(New);

        Assert.Equal("A big one>Big,A normal one>Regular,A odd one>Regular,A small one>Big", await KindsAsync(database));
        Assert.Equal(3L, await database.ScalarAsync<long>("SELECT count(*) FROM shelf.kind"));
    }

    [Fact]
    public async Task A_new_database_is_born_with_the_reference_alone()
    {
        await using var database = await TestDatabase.CreateAsync();
        await CoreSchema.EnsureAsync(database.DataSource);

        await new DocumentStore(database.DataSource).EnsureStructureAsync(New);

        Assert.Equal("kind_id:NO,second_kind_id:YES", await ItemColumnsAsync(database));
    }

    [Fact]
    public async Task A_step_that_cannot_finish_leaves_the_database_as_it_was_and_says_why()
    {
        await using var database = await OldDatabaseAsync();
        // Something of the installation refuses the change of one record.
        await database.DataSource.CreateCommand("""
            CREATE FUNCTION shelf.refuse() RETURNS trigger LANGUAGE plpgsql AS $$
            BEGIN
                IF NEW.title = 'A big one' THEN RAISE EXCEPTION 'this one stays as it is'; END IF;
                RETURN NEW;
            END $$;
            CREATE TRIGGER refuse BEFORE UPDATE ON shelf.item FOR EACH ROW EXECUTE FUNCTION shelf.refuse();
            """).ExecuteNonQueryAsync();

        var failure = await Assert.ThrowsAnyAsync<Exception>(() => new DocumentStore(database.DataSource).EnsureStructureAsync(New));

        Assert.Contains("this one stays as it is", failure.Message);
        // Neither the catalog, nor the new column, nor a single record moved.
        Assert.Equal("kind:NO", await ItemColumnsAsync(database));
        Assert.False(await database.ScalarAsync<bool>("SELECT to_regclass('shelf.kind') IS NOT NULL"));
        Assert.Equal("big,normal,odd,small", await database.ScalarAsync<string>("SELECT string_agg(kind, ',' ORDER BY kind) FROM shelf.item"));
    }

    [Fact]
    public async Task A_server_that_cannot_do_the_step_does_not_start()
    {
        await using var database = await OldDatabaseAsync();
        await database.DataSource.CreateCommand("""
            CREATE FUNCTION shelf.refuse() RETURNS trigger LANGUAGE plpgsql AS $$ BEGIN RAISE EXCEPTION 'this one stays as it is'; END $$;
            CREATE TRIGGER refuse BEFORE UPDATE ON shelf.item FOR EACH ROW EXECUTE FUNCTION shelf.refuse();
            """).ExecuteNonQueryAsync();
        await using var app = new OsmeApp(database.ConnectionString, Repo.ShelfPackages);

        var failure = await Assert.ThrowsAnyAsync<Exception>(() => app.AdministratorAsync());

        Assert.Contains("this one stays as it is", failure.ToString());
        Assert.Equal("kind:NO", await ItemColumnsAsync(database));
    }

    [Fact]
    public async Task Servers_that_start_at_once_do_the_step_once_and_all_of_them_finish()
    {
        await using var database = await OldDatabaseAsync();

        await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => new DocumentStore(database.DataSource).EnsureStructureAsync(New)));

        Assert.Equal("A big one>Big,A normal one>Regular,A odd one>Regular,A small one>Small", await KindsAsync(database));
        Assert.Equal(3L, await database.ScalarAsync<long>("SELECT count(*) FROM shelf.kind"));
    }

    [Fact]
    public async Task A_field_that_leaves_the_declaration_with_nothing_replacing_it_keeps_its_column()
    {
        await using var database = await OldDatabaseAsync();
        var item = New.Single(d => d.Name == "item");
        // The same document, with a reference that says nothing of what it replaces.
        var silent = item with { Fields = [.. item.Fields.Select(f => f.Name == "kind_id" ? f with { Replaces = null, Required = false } : f)] };

        await new DocumentStore(database.DataSource).EnsureStructureAsync([New.Single(d => d.Name == "kind"), silent]);

        Assert.Equal("kind:NO,kind_id:YES,second_kind_id:YES", await ItemColumnsAsync(database));
        Assert.Equal("big,normal,odd,small", await database.ScalarAsync<string>("SELECT string_agg(kind, ',' ORDER BY kind) FROM shelf.item"));
    }

    [Fact]
    public async Task The_server_started_over_an_old_database_shows_each_old_record_with_its_kind()
    {
        await using var database = await OldDatabaseAsync();
        await using var app = new OsmeApp(database.ConnectionString, Repo.ShelfPackages);
        var administrator = await app.AdministratorAsync();

        var items = (await ApiTests.Send(administrator, HttpMethod.Get, "/api/docs/shelf.item")).Body.GetProperty("data");
        var old = await ApiTests.Send(administrator, HttpMethod.Post, "/api/docs/shelf.item", new { title = "Late", kind = "small" });

        Assert.Equal(
            ["A big one>Big", "A normal one>Regular", "A odd one>Regular", "A small one>Small"],
            items.EnumerateArray().Select(i => $"{i.GetProperty("title").GetString()}>{i.GetProperty("kind_id").GetProperty("name").GetString()}").Order());
        Assert.False(items[0].TryGetProperty("kind", out _));
        // The field of before is no field any more.
        Assert.Equal(HttpStatusCode.UnprocessableEntity, old.Status);
        Assert.Equal(("kind", "unknown_field"), (
            old.Body.GetProperty("error").GetProperty("fields")[0].GetProperty("field").GetString(),
            old.Body.GetProperty("error").GetProperty("fields")[0].GetProperty("code").GetString()));
    }

    // ---- What the reviews of the change asked for (tasks.md, "Hallazgos de las revisiones"; design.md, decision 21)

    [Fact]
    public async Task The_log_of_the_server_says_how_many_records_took_the_default_for_want_of_a_value()
    {
        await using var database = await OldDatabaseAsync();
        var logger = new CapturingLogger();

        await new DocumentStore(database.DataSource).EnsureStructureAsync(New, logger);

        // "odd" is the one no factory value answers to.
        Assert.Contains(logger.Entries, e =>
            e.Level == Microsoft.Extensions.Logging.LogLevel.Warning && e.Message.Contains("shelf.item") && e.Message.Contains("kind")
            && e.Message.Contains("1 records of shelf.item") && e.Message.Contains("default"));
    }

    [Fact]
    public async Task A_step_that_cannot_finish_says_why_in_the_log_of_the_server()
    {
        await using var database = await OldDatabaseAsync();
        await database.DataSource.CreateCommand("""
            CREATE FUNCTION shelf.refuse() RETURNS trigger LANGUAGE plpgsql AS $$ BEGIN RAISE EXCEPTION 'this one stays as it is'; END $$;
            CREATE TRIGGER refuse BEFORE UPDATE ON shelf.item FOR EACH ROW EXECUTE FUNCTION shelf.refuse();
            """).ExecuteNonQueryAsync();
        var logger = new CapturingLogger();

        await Assert.ThrowsAnyAsync<Exception>(() => new DocumentStore(database.DataSource).EnsureStructureAsync(New, logger));

        Assert.Contains(logger.Entries, e =>
            e.Level == Microsoft.Extensions.Logging.LogLevel.Error && e.Message.Contains("this one stays as it is"));
    }

    [Fact]
    public async Task The_history_of_before_the_step_reads_the_old_field_by_the_label_and_the_names_of_now()
    {
        await using var database = await TestDatabase.CreateAsync();
        string id;
        await using (var before = new OsmeApp(database.ConnectionString, Repo.ShelfOldPackages))
        {
            var administrator = await before.AdministratorAsync();
            var item = (await ApiTests.Send(administrator, HttpMethod.Post, "/api/docs/shelf.item", new { title = "Crate", kind = "big" })).Body.GetProperty("data");
            id = item.GetProperty("id").GetString()!;
            Assert.Equal(HttpStatusCode.OK, (await ApiTests.Send(
                administrator, HttpMethod.Patch, $"/api/docs/shelf.item/{id}", new { kind = "odd", version = 1 })).Status);
        }

        await using var app = new OsmeApp(database.ConnectionString, Repo.ShelfPackages);
        var history = (await ApiTests.Send(await app.AdministratorAsync(), HttpMethod.Get, $"/api/docs/shelf.item/{id}/history"))
            .Body.GetProperty("data").EnumerateArray().ToList();

        static (string?, string?, string?) Kind(JsonElement entry)
        {
            var change = entry.GetProperty("changes").EnumerateArray().Single(c => c.GetProperty("field").GetString() == "kind");
            return (change.GetProperty("label").GetString(), change.GetProperty("old").GetString(), change.GetProperty("new").GetString());
        }
        // What no factory value answers to stays as it was stored.
        Assert.Equal(("Kind", "Big", "odd"), Kind(history[0]));
        Assert.Equal(("Kind", null, "Big"), Kind(history[1]));
    }

    // ---- What the review of the corrections asked for (tasks.md, R1 to R12)

    [Fact]
    public async Task What_a_step_says_it_did_is_not_in_the_log_when_the_step_was_undone()
    {
        await using var database = await OldDatabaseAsync();
        // The move of the field fails at its very end: when the old column is dropped.
        await database.DataSource.CreateCommand(
            "CREATE VIEW shelf.kinds_of_before AS SELECT kind FROM shelf.item").ExecuteNonQueryAsync();
        var logger = new CapturingLogger();

        await Assert.ThrowsAnyAsync<Exception>(() => new DocumentStore(database.DataSource).EnsureStructureAsync(New, logger));

        Assert.DoesNotContain(logger.Entries, e => e.Message.Contains("Created factory value") || e.Message.Contains("took the default"));
        Assert.Contains(logger.Entries, e => e.Level == Microsoft.Extensions.Logging.LogLevel.Error);
        Assert.False(await database.ScalarAsync<bool>("SELECT to_regclass('shelf.kind') IS NOT NULL"));
    }
}
