// SPDX-License-Identifier: LGPL-3.0-or-later
using Microsoft.Extensions.Logging;
using Osme.Core.Access;
using Osme.Core.Documents;
using Osme.Core.Packages;

namespace Osme.Tests;

/// <summary>
/// The table of a catalog and the values it arrives with (specs/catalogos, "Un paquete trae
/// valores de fábrica"; change 0-3-2, decisions 4 and 16). Against the documents of shelf: the
/// catalog kind and the document item, which points at it.
/// </summary>
public class CatalogStoreTests
{
    private static readonly IReadOnlyList<DocumentDescription> Shelf =
        PackageLoader.Load(Repo.ShelfPackages, new CapturingLogger()).Single(p => p.Manifest.Name == "shelf").Documents;

    private static DocumentDescription Kind => Shelf.Single(d => d.Name == "kind");

    private static async Task<TestDatabase> CoreDatabaseAsync()
    {
        var database = await TestDatabase.CreateAsync();
        await CoreSchema.EnsureAsync(database.DataSource);
        return database;
    }

    /// <summary>The values of the catalog as "name:position:default:active:origin", in their order.</summary>
    private static async Task<string[]> ValuesAsync(TestDatabase database) => (await database.ScalarAsync<string>("""
        SELECT coalesce(string_agg(name || ':' || position || ':' || is_default || ':' || is_active || ':' || coalesce(origin, '-'), ','
            ORDER BY position), '') FROM shelf.kind
        """))!.Split(',', StringSplitOptions.RemoveEmptyEntries);

    private static DocumentDescription With(DocumentDescription kind, params FactoryValue[] more) =>
        kind with { Catalog = kind.Catalog! with { FactoryValues = [.. kind.Catalog.FactoryValues, .. more] } };

    private static FactoryValue Factory(string key, string name) =>
        new(key, name, new Dictionary<string, string> { ["tone"] = "neutral" });

    [Fact]
    public async Task The_table_of_a_catalog_has_its_columns_and_its_unique_indexes_and_a_reference_points_at_it()
    {
        await using var database = await CoreDatabaseAsync();

        await new DocumentStore(database.DataSource).EnsureStructureAsync(Shelf);

        var columns = await database.ScalarAsync<string>("""
            SELECT string_agg(column_name || ':' || data_type || ':' || is_nullable, ',' ORDER BY column_name)
            FROM information_schema.columns WHERE table_schema = 'shelf' AND table_name = 'kind'
            """);
        Assert.Equal(
            "company_id:uuid:YES,created_at:timestamp with time zone:NO,created_by:uuid:YES,custom:jsonb:NO,id:uuid:NO,"
            + "is_active:boolean:NO,is_default:boolean:NO,is_renamed:boolean:NO,name:text:NO,note:text:YES,origin:text:YES,"
            + "position:integer:NO,tone:text:NO,updated_at:timestamp with time zone:NO,updated_by:uuid:YES,version:integer:NO",
            columns);
        var indexes = await database.ScalarAsync<string>("""
            SELECT string_agg(indexname || '=' || substring(indexdef from 'USING btree (.*)$'), ';' ORDER BY indexname)
            FROM pg_indexes WHERE schemaname = 'shelf' AND tablename = 'kind' AND indexname LIKE 'uq_%'
            """);
        Assert.Equal("uq_kind__is_default=(is_default) WHERE is_default;uq_kind__name=(lower(name))", indexes);

        var item = await database.ScalarAsync<string>("""
            SELECT string_agg(column_name || ':' || data_type || ':' || is_nullable, ',' ORDER BY column_name)
            FROM information_schema.columns WHERE table_schema = 'shelf' AND table_name = 'item' AND column_name LIKE '%kind%'
            """);
        Assert.Equal("kind_id:uuid:NO,second_kind_id:uuid:YES", item);
        var foreignKeys = await database.ScalarAsync<string>("""
            SELECT string_agg(conname || '>' || confrelid::regclass, ',' ORDER BY conname) FROM pg_constraint
            WHERE conrelid = 'shelf.item'::regclass AND contype = 'f' AND conname LIKE '%kind%'
            """);
        Assert.Equal("fk_item__kind_id>shelf.kind,fk_item__second_kind_id>shelf.kind", foreignKeys);
        Assert.Equal(2L, await database.ScalarAsync<long>(
            "SELECT count(*) FROM pg_indexes WHERE schemaname = 'shelf' AND indexname IN ('ix_item__kind_id', 'ix_item__second_kind_id')"));
    }

    [Fact]
    public async Task The_first_load_creates_the_factory_values_in_order_active_and_one_of_them_default()
    {
        await using var database = await CoreDatabaseAsync();

        await new DocumentStore(database.DataSource).EnsureStructureAsync(Shelf);

        Assert.Equal(
            ["Small:1:false:true:shelf.kind.small", "Regular:2:true:true:shelf.kind.regular", "Big:3:false:true:shelf.kind.big"],
            await ValuesAsync(database));
        Assert.Equal("info,neutral,danger", await database.ScalarAsync<string>("SELECT string_agg(tone, ',' ORDER BY position) FROM shelf.kind"));
        Assert.Equal("Heavy", await database.ScalarAsync<string>("SELECT note FROM shelf.kind WHERE name = 'Big'"));
        // Nobody created them: each one is in the change log as a creation without an account.
        Assert.Equal(3L, await database.ScalarAsync<long>(
            "SELECT count(*) FROM core.change_log WHERE document_key = 'shelf.kind' AND action = 'create' AND user_account_id IS NULL"));
    }

    [Fact]
    public async Task A_second_start_creates_nothing_again_and_writes_nothing_over_what_the_customer_changed()
    {
        await using var database = await CoreDatabaseAsync();
        var store = new DocumentStore(database.DataSource);
        await store.EnsureStructureAsync(Shelf);
        var small = (await store.ListAsync(Kind)).Single(v => (string)v["name"]! == "Small");
        var big = (await store.ListAsync(Kind)).Single(v => (string)v["name"]! == "Big");

        // Renamed, and another one only with a new tone: its name is as it came.
        await store.UpdateAsync(Kind, (Guid)small["id"]!, 1,
            (_, _, _) => new(new Dictionary<string, string?> { ["name"] = "Tiny" }));
        await store.UpdateAsync(Kind, (Guid)big["id"]!, 1,
            (_, _, _) => new(new Dictionary<string, string?> { ["tone"] = "warning" }));
        await database.DataSource.CreateCommand("UPDATE shelf.kind SET is_active = false WHERE name = 'Big'").ExecuteNonQueryAsync();
        await store.EnsureStructureAsync(Shelf);

        Assert.Equal(
            ["Tiny:1:false:true:shelf.kind.small", "Regular:2:true:true:shelf.kind.regular", "Big:3:false:false:shelf.kind.big"],
            await ValuesAsync(database));
        Assert.Equal("true,false,false", await database.ScalarAsync<string>(
            "SELECT string_agg(is_renamed::text, ',' ORDER BY position) FROM shelf.kind"));
        Assert.Equal("warning", await database.ScalarAsync<string>("SELECT tone FROM shelf.kind WHERE name = 'Big'"));
    }

    [Fact]
    public async Task A_new_factory_value_of_a_later_version_is_created_last_and_the_default_stays()
    {
        await using var database = await CoreDatabaseAsync();
        var store = new DocumentStore(database.DataSource);
        await store.EnsureStructureAsync(Shelf);

        // The later version even says its new value is the default: there is one already.
        var later = With(Kind, Factory("huge", "Huge") with { IsDefault = true });
        await store.EnsureStructureAsync([later, Shelf.Single(d => d.Name == "item")]);

        Assert.Equal(
            ["Small:1:false:true:shelf.kind.small", "Regular:2:true:true:shelf.kind.regular", "Big:3:false:true:shelf.kind.big",
             "Huge:4:false:true:shelf.kind.huge"],
            await ValuesAsync(database));
    }

    [Fact]
    public async Task A_new_factory_value_whose_name_the_customer_already_uses_is_not_created_and_the_log_says_so()
    {
        await using var database = await CoreDatabaseAsync();
        var store = new DocumentStore(database.DataSource);
        await store.EnsureStructureAsync(Shelf);
        await store.InsertAsync(Kind, new Dictionary<string, string?> { ["name"] = "Urgent", ["tone"] = "danger" });
        var logger = new CapturingLogger();

        await store.EnsureStructureAsync([With(Kind, Factory("urgent", "URGENT")), Shelf.Single(d => d.Name == "item")], logger);

        Assert.Equal(
            ["Small:1:false:true:shelf.kind.small", "Regular:2:true:true:shelf.kind.regular", "Big:3:false:true:shelf.kind.big",
             "Urgent:4:false:true:-"],
            await ValuesAsync(database));
        Assert.Contains(logger.Entries, e =>
            e.Level == LogLevel.Warning && e.Message.Contains("shelf.kind.urgent") && e.Message.Contains("URGENT"));
    }

    [Fact]
    public async Task Two_servers_that_load_the_catalog_at_once_create_each_factory_value_once()
    {
        await using var database = await CoreDatabaseAsync();

        await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => new DocumentStore(database.DataSource).EnsureStructureAsync(Shelf)));

        Assert.Equal(3, (await ValuesAsync(database)).Length);
    }

    [Fact]
    public async Task A_value_the_customer_adds_is_born_active_last_and_not_default()
    {
        await using var database = await CoreDatabaseAsync();
        var store = new DocumentStore(database.DataSource);
        await store.EnsureStructureAsync(Shelf);

        var added = await store.InsertAsync(Kind, new Dictionary<string, string?> { ["name"] = "Odd", ["tone"] = "neutral" });

        Assert.Equal((true, false, 4), ((bool)added["is_active"]!, (bool)added["is_default"]!, (int)added["position"]!));
        Assert.Equal("Odd:4:false:true:-", (await ValuesAsync(database))[3]);
    }

    [Fact]
    public async Task The_list_of_a_catalog_comes_in_its_order_not_by_date()
    {
        await using var database = await CoreDatabaseAsync();
        var store = new DocumentStore(database.DataSource);
        await store.EnsureStructureAsync(Shelf);
        await store.InsertAsync(Kind, new Dictionary<string, string?> { ["name"] = "Odd", ["tone"] = "neutral" });

        Assert.Equal(["Small", "Regular", "Big", "Odd"], (await store.ListAsync(Kind)).Select(v => (string)v["name"]!));
    }

    // ---- What the reviews of the change asked for (tasks.md, "Hallazgos de las revisiones"; design.md, decision 21)

    private static DocumentDescription Item => Shelf.Single(d => d.Name == "item");

    private static Dictionary<string, string?> Crate(string? kind = null) => new() { ["title"] = "Crate", ["kind_id"] = kind };

    [Fact]
    public async Task A_record_waits_for_a_value_that_is_being_turned_off_and_is_then_refused()
    {
        await using var database = await CoreDatabaseAsync();
        var store = new DocumentStore(database.DataSource);
        await store.EnsureStructureAsync(Shelf);
        var big = await database.ScalarAsync<Guid>("SELECT id FROM shelf.kind WHERE name = 'Big'");

        // Somebody is turning the value off and has not finished.
        await using var connection = await database.DataSource.OpenConnectionAsync();
        await using var turningOff = await connection.BeginTransactionAsync();
        await using (var hold = new Npgsql.NpgsqlCommand("SELECT 1 FROM shelf.kind WHERE id = $1 FOR UPDATE", connection, turningOff))
        {
            hold.Parameters.AddWithValue(big);
            await hold.ExecuteNonQueryAsync();
        }
        var created = store.InsertAsync(Item, Crate(big.ToString()));

        // The record does not get in ahead of it...
        Assert.NotSame(created, await Task.WhenAny(created, Task.Delay(TimeSpan.FromMilliseconds(700))));
        await using (var off = new Npgsql.NpgsqlCommand("UPDATE shelf.kind SET is_active = false WHERE id = $1", connection, turningOff))
        {
            off.Parameters.AddWithValue(big);
            await off.ExecuteNonQueryAsync();
        }
        await turningOff.CommitAsync();

        // ...and once the value is off, it is told so.
        var refused = await Assert.ThrowsAsync<DocumentRejectedException>(() => created);
        Assert.Equal([("kind_id", DocumentValidator.Inactive)], refused.Errors.Select(e => (e.Field, e.Code)));
        Assert.Equal(0L, await database.ScalarAsync<long>("SELECT count(*) FROM shelf.item"));
    }

    [Fact]
    public async Task A_required_reference_left_empty_is_refused_when_the_catalog_has_no_default_at_hand()
    {
        await using var database = await CoreDatabaseAsync();
        var store = new DocumentStore(database.DataSource);
        await store.EnsureStructureAsync(Shelf);
        await database.ScalarAsync<object>("UPDATE shelf.kind SET is_default = false");

        var refused = await Assert.ThrowsAsync<DocumentRejectedException>(() => store.InsertAsync(Item, Crate()));

        Assert.Equal([("kind_id", DocumentValidator.Required)], refused.Errors.Select(e => (e.Field, e.Code)));
        Assert.Equal(0L, await database.ScalarAsync<long>("SELECT count(*) FROM shelf.item"));
    }

    [Fact]
    public async Task A_document_that_already_has_records_is_told_apart_when_it_is_declared_a_catalog()
    {
        await using var database = await CoreDatabaseAsync();
        var store = new DocumentStore(database.DataSource);
        // The kinds as a plain document, with one record and with none; then declared as the catalog they are now.
        var plain = Kind with { Catalog = null };
        var grade = Shelf.Single(d => d.Name == "grade");
        await store.EnsureStructureAsync([plain, grade with { Catalog = null }]);
        await store.InsertAsync(plain, new Dictionary<string, string?> { ["name"] = "Loose", ["tone"] = "neutral" });

        var cannot = await store.WithRecordsBeforeBeingCatalogsAsync(Shelf);

        // The one without records becomes a catalog like a new one; a catalog that already is one is no trouble either.
        Assert.Equal(["shelf.kind"], cannot.Select(d => d.Key));
        await store.EnsureStructureAsync([grade]);
        Assert.Empty(await store.WithRecordsBeforeBeingCatalogsAsync(Shelf.Where(d => d.Name == "grade")));
    }

    [Fact]
    public async Task A_store_asked_for_records_whose_catalog_it_was_never_given_says_so()
    {
        await using var database = await CoreDatabaseAsync();
        await new DocumentStore(database.DataSource).EnsureStructureAsync(Shelf);

        var failure = await Assert.ThrowsAsync<InvalidOperationException>(() => new DocumentStore(database.DataSource).ListAsync(Item));

        Assert.Contains("shelf.kind", failure.Message);
    }

    [Fact]
    public async Task A_start_over_a_structure_that_is_already_there_writes_nothing_to_the_records()
    {
        await using var database = await CoreDatabaseAsync();
        var store = new DocumentStore(database.DataSource);
        await store.EnsureStructureAsync(Shelf);
        await store.InsertAsync(Item, Crate());
        // Whatever is written to an item from here on fails.
        await database.ScalarAsync<object>("""
            CREATE FUNCTION shelf.refuse() RETURNS trigger LANGUAGE plpgsql AS $$ BEGIN RAISE EXCEPTION 'nothing is written here'; END $$;
            CREATE TRIGGER refuse BEFORE UPDATE ON shelf.item FOR EACH STATEMENT EXECUTE FUNCTION shelf.refuse();
            """);

        await new DocumentStore(database.DataSource).EnsureStructureAsync(Shelf);

        Assert.Equal(1L, await database.ScalarAsync<long>("SELECT count(*) FROM shelf.item WHERE kind_id IS NOT NULL"));
    }

    // ---- What the review of the corrections asked for (tasks.md, R1 to R12)

    [Fact]
    public async Task A_start_with_nothing_to_change_does_not_wait_for_whoever_is_writing_records()
    {
        await using var database = await CoreDatabaseAsync();
        await new DocumentStore(database.DataSource).EnsureStructureAsync(Shelf);
        // A request of another server, half way: it has written to both tables.
        await using var connection = await database.DataSource.OpenConnectionAsync();
        await using var writing = await connection.BeginTransactionAsync();
        await new Npgsql.NpgsqlCommand(
            "LOCK TABLE shelf.item, shelf.kind, shelf.grade IN ROW EXCLUSIVE MODE", connection, writing).ExecuteNonQueryAsync();

        var start = new DocumentStore(database.DataSource).EnsureStructureAsync(Shelf);

        Assert.Same(start, await Task.WhenAny(start, Task.Delay(TimeSpan.FromSeconds(5))));
        await start;
    }

    [Fact]
    public async Task A_required_reference_left_empty_waits_for_whoever_is_changing_the_default_and_takes_the_new_one()
    {
        await using var database = await CoreDatabaseAsync();
        var store = new DocumentStore(database.DataSource);
        await store.EnsureStructureAsync(Shelf);
        var big = await database.ScalarAsync<Guid>("SELECT id FROM shelf.kind WHERE name = 'Big'");
        await using var connection = await database.DataSource.OpenConnectionAsync();
        await using var changing = await connection.BeginTransactionAsync();
        await new Npgsql.NpgsqlCommand(
            "LOCK TABLE shelf.kind IN SHARE ROW EXCLUSIVE MODE; UPDATE shelf.kind SET is_default = false", connection, changing).ExecuteNonQueryAsync();

        var created = store.InsertAsync(Item, Crate());
        Assert.NotSame(created, await Task.WhenAny(created, Task.Delay(TimeSpan.FromMilliseconds(500))));
        await using (var other = new Npgsql.NpgsqlCommand("UPDATE shelf.kind SET is_default = true WHERE id = $1", connection, changing))
        {
            other.Parameters.AddWithValue(big);
            await other.ExecuteNonQueryAsync();
        }
        await changing.CommitAsync();

        await created;
        Assert.Equal(big, await database.ScalarAsync<Guid>("SELECT kind_id FROM shelf.item"));
    }

    [Fact]
    public async Task A_reference_that_is_no_longer_required_may_be_left_empty()
    {
        await using var database = await CoreDatabaseAsync();
        await new DocumentStore(database.DataSource).EnsureStructureAsync(Shelf);
        var loose = Item with { Fields = [.. Item.Fields.Select(f => f.Name == "kind_id" ? f with { Required = false } : f)] };
        var store = new DocumentStore(database.DataSource);

        await store.EnsureStructureAsync([.. Shelf.Where(d => d.Name != "item"), loose]);
        await store.InsertAsync(loose, Crate());

        Assert.Equal(1L, await database.ScalarAsync<long>("SELECT count(*) FROM shelf.item WHERE kind_id IS NULL"));
    }

    [Fact]
    public async Task A_plain_document_with_a_place_of_its_own_and_records_is_still_told_apart_when_declared_a_catalog()
    {
        await using var database = await CoreDatabaseAsync();
        await database.ScalarAsync<object>(
            "CREATE SCHEMA shelf; CREATE TABLE shelf.kind (id uuid PRIMARY KEY, position integer); INSERT INTO shelf.kind VALUES (gen_random_uuid(), 1)");

        var cannot = await new DocumentStore(database.DataSource).WithRecordsBeforeBeingCatalogsAsync(Shelf);

        Assert.Equal(["shelf.kind"], cannot.Select(d => d.Key));
    }

    // ---- What the last check of the corrections asked for (tasks.md, A1 to A7)

    [Fact]
    public async Task A_record_that_waited_for_a_change_of_default_holds_nothing_the_next_change_needs()
    {
        await using var database = await CoreDatabaseAsync();
        var store = new DocumentStore(database.DataSource);
        await store.EnsureStructureAsync(Shelf);
        var regular = await database.ScalarAsync<Guid>("SELECT id FROM shelf.kind WHERE is_default");
        var big = await database.ScalarAsync<Guid>("SELECT id FROM shelf.kind WHERE name = 'Big'");
        static async Task RunAsync(Npgsql.NpgsqlConnection connection, Npgsql.NpgsqlTransaction transaction, string sql, params Guid[] ids)
        {
            await using var command = new Npgsql.NpgsqlCommand(sql, connection, transaction) { CommandTimeout = 20 };
            foreach (var id in ids) command.Parameters.AddWithValue(id);
            await command.ExecuteNonQueryAsync();
        }

        // Somebody is making Big the default...
        await using var first = await database.DataSource.OpenConnectionAsync();
        await using var changing = await first.BeginTransactionAsync();
        await RunAsync(first, changing, "LOCK TABLE shelf.kind IN SHARE ROW EXCLUSIVE MODE");
        await RunAsync(first, changing, "UPDATE shelf.kind SET is_default = false WHERE id = $1", regular);
        await RunAsync(first, changing, "UPDATE shelf.kind SET is_default = true WHERE id = $1", big);
        // ...a record without a kind waits for them, and somebody else waits to act on the catalog next.
        var created = store.InsertAsync(Item, Crate());
        await using var second = await database.DataSource.OpenConnectionAsync();
        await using var next = await second.BeginTransactionAsync();
        var taken = RunAsync(second, next, "LOCK TABLE shelf.kind IN SHARE ROW EXCLUSIVE MODE");
        // Until both are seen waiting: the record for the value, the other for the catalog.
        for (var tries = 0; await database.ScalarAsync<long>(
                 "SELECT count(*) FROM pg_stat_activity WHERE datname = current_database() AND wait_event_type = 'Lock'") < 2; tries++)
        {
            Assert.True(tries < 200, "The record and the next change never got to wait.");
            await Task.Delay(TimeSpan.FromMilliseconds(50));
        }
        await changing.CommitAsync();
        await taken;

        // The next one acts on the value that was the default: the record that waited is not in its way.
        await RunAsync(second, next, "SELECT 1 FROM shelf.kind WHERE id = $1 FOR UPDATE", regular);
        await next.CommitAsync();
        await created;

        Assert.Equal(big, await database.ScalarAsync<Guid>("SELECT kind_id FROM shelf.item"));
    }

    [Fact]
    public async Task A_field_named_like_an_index_of_its_table_gets_its_column_all_the_same()
    {
        await using var database = await CoreDatabaseAsync();
        await new DocumentStore(database.DataSource).EnsureStructureAsync(Shelf);
        var more = Item with { Fields = [.. Item.Fields, new FieldDescription("pk_item", "Odd", FieldType.Text, MaxLength: 20)] };

        await new DocumentStore(database.DataSource).EnsureStructureAsync([.. Shelf.Where(d => d.Name != "item"), more]);

        Assert.Equal(1L, await database.ScalarAsync<long>(
            "SELECT count(*) FROM information_schema.columns WHERE table_schema = 'shelf' AND table_name = 'item' AND column_name = 'pk_item'"));
    }
}
