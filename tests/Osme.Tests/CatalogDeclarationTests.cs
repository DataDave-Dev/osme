// SPDX-License-Identifier: LGPL-3.0-or-later
using System.Net;
using Microsoft.Extensions.Logging;
using Osme.Core.Contracts;
using Osme.Core.Documents;
using Osme.Core.Packages;

namespace Osme.Tests;

/// <summary>
/// How a package declares a catalog, its factory values and a field that points at one of its
/// values (specs/catalogos and specs/motor-de-documentos; change 0-3-2, decision 16).
/// shelf brings the catalog kind and the document item, which points at it.
/// </summary>
public class CatalogDeclarationTests
{
    [Document("Kind", Catalog = true, NameMaxLength = 20, Tone = "tone")]
    [FactoryValue("small", "Small", Set = ["tone=info"], Replaces = "small")]
    [FactoryValue("regular", "Regular", Default = true, Replaces = "normal")]
    [FactoryValue("big", "Big", Set = ["tone=danger", "note=Heavy"])]
    private sealed class Kind
    {
        [Field("Tone", Required = true, Options = ["neutral", "info", "success", "warning", "danger"], Default = "neutral")]
        public string Tone { get; set; } = "neutral";

        [Field("Note")]
        public string? Note { get; set; }
    }

    [Document("Item")]
    private sealed class Item
    {
        [Field("Title", Required = true)]
        public string Title { get; set; } = "";

        [Field("Kind", Required = true, Reference = "kind", Replaces = "kind")]
        public string KindId { get; set; } = "";

        [Field("Second kind", Reference = "kind")]
        public string? SecondKindId { get; set; }
    }

    [Fact]
    public void A_catalog_gains_a_required_name_before_its_own_fields_and_says_its_maximum_and_its_tone()
    {
        var kind = DocumentModelBuilder.FromType("sample", typeof(Kind));

        Assert.True(kind.IsCatalog);
        Assert.Equal((20, "tone"), (kind.Catalog!.NameMaxLength, kind.Catalog.ToneField));
        Assert.Equal(["name", "tone", "note", "created_at"], kind.Fields.Select(f => f.Name));
        var name = kind.Fields[0];
        Assert.Equal((FieldType.Text, true, false, 20, true), (name.Type, name.Required, name.ReadOnly, name.MaxLength, name.InCreate));
    }

    [Fact]
    public void A_catalog_carries_its_factory_values_in_the_order_declared()
    {
        var values = DocumentModelBuilder.FromType("sample", typeof(Kind)).Catalog!.FactoryValues;

        Assert.Equal(["small", "regular", "big"], values.Select(v => v.Key));
        Assert.Equal(["Small", "Regular", "Big"], values.Select(v => v.Name));
        Assert.Equal([false, true, false], values.Select(v => v.IsDefault));
        Assert.Equal(["small", "normal", null], values.Select(v => v.Replaces));
        // What a factory value does not say is the default of the field.
        Assert.Equal(["info", "neutral", "danger"], values.Select(v => v.Values["tone"]));
        Assert.Equal("Heavy", values[2].Values["note"]);
        Assert.False(values[0].Values.ContainsKey("note"));
    }

    [Fact]
    public void A_document_that_is_not_a_catalog_has_no_name_of_its_own_nor_factory_values()
    {
        var item = DocumentModelBuilder.FromType("sample", typeof(Item));

        Assert.False(item.IsCatalog);
        Assert.Null(item.Catalog);
        Assert.Equal(["title", "kind_id", "second_kind_id", "created_at"], item.Fields.Select(f => f.Name));
    }

    [Fact]
    public void A_reference_field_is_its_own_type_and_says_which_catalog_it_points_at_and_what_it_replaces()
    {
        var item = DocumentModelBuilder.FromType("sample", typeof(Item));

        var kind = item.Fields.Single(f => f.Name == "kind_id");
        Assert.Equal((FieldType.Reference, true, "sample.kind", "kind", true, true),
            (kind.Type, kind.Required, kind.Reference, kind.Replaces, kind.InCreate, kind.InList));
        var second = item.Fields.Single(f => f.Name == "second_kind_id");
        Assert.Equal((FieldType.Reference, false, "sample.kind", null), (second.Type, second.Required, second.Reference, second.Replaces));
    }

    // Each of these is a declaration that must not load (specs/catalogos).

    [Document("With states", Catalog = true, NameMaxLength = 20)]
    [FactoryValue("one", "One", Default = true)]
    [State("open", "Open", Initial = true)]
    private sealed class WithStates;

    [Document("With comments", Catalog = true, NameMaxLength = 20, Comments = true)]
    [FactoryValue("one", "One", Default = true)]
    private sealed class WithComments;

    [Document("With attachments", Catalog = true, NameMaxLength = 20, Attachments = true)]
    [FactoryValue("one", "One", Default = true)]
    private sealed class WithAttachments;

    [Document("No default", Catalog = true, NameMaxLength = 20)]
    [FactoryValue("one", "One")]
    private sealed class NoDefault;

    [Document("No values", Catalog = true, NameMaxLength = 20)]
    private sealed class NoValues;

    [Document("Two defaults", Catalog = true, NameMaxLength = 20)]
    [FactoryValue("one", "One", Default = true)]
    [FactoryValue("two", "Two", Default = true)]
    private sealed class TwoDefaults;

    [Document("Twin keys", Catalog = true, NameMaxLength = 20)]
    [FactoryValue("one", "One", Default = true)]
    [FactoryValue("one", "Other")]
    private sealed class TwinKeys;

    [Document("Twin names", Catalog = true, NameMaxLength = 20)]
    [FactoryValue("one", "Very  big", Default = true)]
    [FactoryValue("two", " very BIG ")]
    private sealed class TwinNames;

    [Document("Long name", Catalog = true, NameMaxLength = 5)]
    [FactoryValue("one", "Longer", Default = true)]
    private sealed class LongName;

    [Document("No maximum", Catalog = true)]
    [FactoryValue("one", "One", Default = true)]
    private sealed class NoMaximum;

    [Document("Tone nowhere", Catalog = true, NameMaxLength = 20, Tone = "tone")]
    [FactoryValue("one", "One", Default = true)]
    private sealed class ToneNowhere;

    [Document("Tone that is not one", Catalog = true, NameMaxLength = 20, Tone = "tone")]
    [FactoryValue("one", "One", Default = true)]
    private sealed class ToneThatIsNotOne
    {
        [Field("Tone", Options = ["red", "green"])]
        public string? Tone { get; set; }
    }

    [Document("Unknown field", Catalog = true, NameMaxLength = 20)]
    [FactoryValue("one", "One", Default = true, Set = ["colour=red"])]
    private sealed class UnknownField;

    [Document("Bad option", Catalog = true, NameMaxLength = 20)]
    [FactoryValue("one", "One", Default = true, Set = ["tone=red"])]
    private sealed class BadOption
    {
        [Field("Tone", Options = ["info", "danger"])]
        public string? Tone { get; set; }
    }

    [Document("Missing required", Catalog = true, NameMaxLength = 20)]
    [FactoryValue("one", "One", Default = true)]
    private sealed class MissingRequired
    {
        [Field("Code", Required = true)]
        public string Code { get; set; } = "";
    }

    [Document("Own name", Catalog = true, NameMaxLength = 20)]
    [FactoryValue("one", "One", Default = true)]
    private sealed class OwnName
    {
        [Field("Name")]
        public string? Name { get; set; }
    }

    [Document("Own position", Catalog = true, NameMaxLength = 20)]
    [FactoryValue("one", "One", Default = true)]
    private sealed class OwnPosition
    {
        [Field("Position")]
        public string? Position { get; set; }
    }

    [Document("Values without catalog")]
    [FactoryValue("one", "One", Default = true)]
    private sealed class ValuesWithoutCatalog;

    [Document("Tone without catalog", Tone = "tone")]
    private sealed class ToneWithoutCatalog
    {
        [Field("Tone", Options = ["info"])]
        public string? Tone { get; set; }
    }

    [Document("Bad key", Catalog = true, NameMaxLength = 20)]
    [FactoryValue("Bad-Key", "One", Default = true)]
    private sealed class BadKey;

    [Document("Bad reference")]
    private sealed class BadReference
    {
        [Field("Kind", Reference = "Not A Name")]
        public string? KindId { get; set; }
    }

    [Document("Bad replaced")]
    private sealed class BadReplaced
    {
        [Field("Kind", Reference = "kind", Replaces = "Not A Name")]
        public string? KindId { get; set; }
    }

    [Document("Lone half", Catalog = true, NameMaxLength = 20)]
    [FactoryValue("one", "One\uD83D", Default = true)]
    private sealed class LoneHalf;

    [Document("No character", Catalog = true, NameMaxLength = 20)]
    [FactoryValue("one", "One\uFFFE", Default = true)]
    private sealed class NoCharacter;

    // Forty-nine letters: the name of the index of its default would not fit in the sixty-three of the database.
    [Document("Long", Catalog = true, NameMaxLength = 20)]
    [FactoryValue("one", "One", Default = true)]
    private sealed class Abcdefghijklmnopqrstuvwxyzabcdefghijklmnopqrstuvw;

    // Twenty-nine letters and a field of thirty-one: the name of its foreign key would not fit either.
    [Document("Long pointer")]
    private sealed class Abcdefghijklmnopqrstuvwxyzabc
    {
        [Field("Kind", Reference = "kind")]
        public string? AbcdefghijklmnopqrstuvwxyzabId { get; set; }
    }

    // Forty-nine letters and no catalog nor reference: the key to its company would not fit.
    [Document("Long plain")]
    private sealed class Zbcdefghijklmnopqrstuvwxyzabcdefghijklmnopqrstuvw
    {
        [Field("Title")]
        public string? Title { get; set; }
    }

    [Fact]
    public void A_plain_document_whose_keys_would_not_fit_in_the_database_stops_the_start_like_any_bad_declaration()
    {
        var refused = Assert.Throws<ArgumentException>(() =>
            DocumentModelBuilder.FromType("sample", typeof(Zbcdefghijklmnopqrstuvwxyzabcdefghijklmnopqrstuvw)));

        Assert.Contains("63", refused.Message);
    }

    [Theory]
    [InlineData(typeof(Abcdefghijklmnopqrstuvwxyzabc))]
    [InlineData(typeof(NoCharacter))]
    [InlineData(typeof(Abcdefghijklmnopqrstuvwxyzabcdefghijklmnopqrstuvw))]
    [InlineData(typeof(BadKey))]
    [InlineData(typeof(BadReference))]
    [InlineData(typeof(BadReplaced))]
    [InlineData(typeof(LoneHalf))]
    public void A_bad_name_in_a_catalog_or_in_a_reference_leaves_the_package_out_and_does_not_stop_the_start(Type type) =>
        Assert.Throws<DocumentModelBuilder.CatalogDeclarationException>(() => DocumentModelBuilder.FromType("sample", type));

    [Document("Reference without id")]
    private sealed class ReferenceWithoutId
    {
        [Field("Kind", Reference = "kind")]
        public string? Kind { get; set; }
    }

    [Document("Reference with options")]
    private sealed class ReferenceWithOptions
    {
        [Field("Kind", Reference = "kind", Options = ["a"])]
        public string? KindId { get; set; }
    }

    [Document("Reference to another package")]
    private sealed class ReferenceToAnotherPackage
    {
        [Field("Kind", Reference = "other.kind")]
        public string? KindId { get; set; }
    }

    [Document("Replaces a column of the engine")]
    private sealed class ReplacesEngineColumn
    {
        [Field("Kind", Reference = "kind", Replaces = "version")]
        public string? KindId { get; set; }
    }

    [Document("Replaces the state")]
    private sealed class ReplacesState
    {
        [Field("Kind", Reference = "kind", Replaces = "status")]
        public string? KindId { get; set; }
    }

    [Document("Replaces without reference")]
    private sealed class ReplacesWithoutReference
    {
        [Field("Kind", Replaces = "kind")]
        public string? Kind { get; set; }
    }

    [Theory]
    [InlineData(typeof(WithStates), "states")]
    [InlineData(typeof(WithComments), "comments")]
    [InlineData(typeof(WithAttachments), "attachments")]
    [InlineData(typeof(NoDefault), "default")]
    [InlineData(typeof(NoValues), "default")]
    [InlineData(typeof(TwoDefaults), "default")]
    [InlineData(typeof(TwinKeys), "'one'")]
    [InlineData(typeof(TwinNames), "very BIG")]
    [InlineData(typeof(LongName), "Longer")]
    [InlineData(typeof(NoMaximum), "maximum")]
    [InlineData(typeof(ToneNowhere), "'tone'")]
    [InlineData(typeof(ToneThatIsNotOne), "'tone'")]
    [InlineData(typeof(UnknownField), "'colour'")]
    [InlineData(typeof(BadOption), "'tone'")]
    [InlineData(typeof(MissingRequired), "'code'")]
    [InlineData(typeof(OwnName), "'name'")]
    [InlineData(typeof(OwnPosition), "'position'")]
    [InlineData(typeof(ValuesWithoutCatalog), "catalog")]
    [InlineData(typeof(ToneWithoutCatalog), "catalog")]
    [InlineData(typeof(ReferenceWithoutId), "_id")]
    [InlineData(typeof(ReferenceWithOptions), "reference")]
    [InlineData(typeof(ReferenceToAnotherPackage), "other.kind")]
    [InlineData(typeof(ReplacesWithoutReference), "reference")]
    [InlineData(typeof(ReplacesEngineColumn), "version")]
    [InlineData(typeof(ReplacesState), "status")]
    public void A_badly_declared_catalog_or_reference_is_refused_saying_why(Type type, string detail)
    {
        var refused = Assert.ThrowsAny<ArgumentException>(() => DocumentModelBuilder.FromType("sample", type));

        Assert.Contains(type.Name, refused.Message);
        Assert.Contains(detail, refused.Message);
    }

    [Fact]
    public void A_reference_must_point_at_a_catalog_of_its_own_package()
    {
        var kind = DocumentModelBuilder.FromType("sample", typeof(Kind));
        var item = DocumentModelBuilder.FromType("sample", typeof(Item));
        var foreign = DocumentModelBuilder.FromType("other", typeof(Kind));

        Assert.Null(DocumentModelBuilder.ReferenceProblem([kind, item]));
        // Nobody declares it, or another package does: the same to this one.
        Assert.Contains("'sample.kind'", DocumentModelBuilder.ReferenceProblem([item]));
        Assert.Contains("'sample.kind'", DocumentModelBuilder.ReferenceProblem([item, foreign]));
        // It exists and is not a catalog.
        var plain = kind with { Catalog = null };
        Assert.Contains("not a catalog", DocumentModelBuilder.ReferenceProblem([plain, item]));
    }

    [Fact]
    public void A_reference_cannot_replace_a_field_the_document_still_declares()
    {
        var kind = DocumentModelBuilder.FromType("sample", typeof(Kind));
        var item = DocumentModelBuilder.FromType("sample", typeof(Item));
        var still = item with { Fields = [.. item.Fields, new FieldDescription("kind", "Kind", FieldType.Text)] };

        Assert.Contains("'kind'", DocumentModelBuilder.ReferenceProblem([kind, still]));
    }

    [Fact]
    public void The_shelf_package_loads_with_its_catalog_and_its_references()
    {
        var logger = new CapturingLogger();

        var loaded = PackageLoader.Load(Repo.ShelfPackages, logger);

        var shelf = Assert.Single(loaded, p => p.Manifest.Name == "shelf");
        Assert.Equal(["grade", "item", "kind"], shelf.Documents.Select(d => d.Name).Order());
        Assert.True(shelf.Documents.Single(d => d.Name == "kind").IsCatalog);
        Assert.DoesNotContain(logger.Entries, e => e.Level >= LogLevel.Warning);
    }

    [Fact]
    public void A_package_with_a_badly_declared_reference_does_not_load_and_the_log_says_why()
    {
        var logger = new CapturingLogger();

        var loaded = PackageLoader.Load(Repo.BadCatalogPackages, logger);

        Assert.Equal("core", Assert.Single(loaded).Manifest.Name);
        Assert.Contains(logger.Entries, e =>
            e.Level == LogLevel.Warning && e.Message.Contains("bad_shelf") && e.Message.Contains("parcel")
            && e.Message.Contains("crate_id") && e.Message.Contains("not a catalog"));
    }

    [Fact]
    public async Task The_api_says_which_document_is_a_catalog_and_what_each_reference_points_at()
    {
        await using var database = await TestDatabase.CreateAsync();
        await using var app = new OsmeApp(database.ConnectionString, Repo.ShelfPackages);
        var administrator = await app.AdministratorAsync();

        var listed = (await ApiTests.Send(administrator, HttpMethod.Get, "/api/meta")).Body.GetProperty("data")
            .EnumerateArray().ToDictionary(d => d.GetProperty("key").GetString()!, d => d.GetProperty("isCatalog").GetBoolean());
        Assert.Equal(new Dictionary<string, bool> { ["shelf.grade"] = true, ["shelf.item"] = false, ["shelf.kind"] = true }, listed);

        var (status, kind) = await ApiTests.Send(administrator, HttpMethod.Get, "/api/meta/shelf.kind");
        Assert.Equal(HttpStatusCode.OK, status);
        var catalog = kind.GetProperty("data").GetProperty("catalog");
        Assert.Equal((20, "tone"), (catalog.GetProperty("nameMaxLength").GetInt32(), catalog.GetProperty("toneField").GetString()));
        // The factory values are what the package brought, not something to show: the list of the catalog is.
        Assert.False(catalog.TryGetProperty("factoryValues", out _));

        var item = (await ApiTests.Send(administrator, HttpMethod.Get, "/api/meta/shelf.item")).Body.GetProperty("data");
        Assert.Equal(System.Text.Json.JsonValueKind.Null, item.GetProperty("catalog").ValueKind);
        var field = item.GetProperty("fields").EnumerateArray().Single(f => f.GetProperty("name").GetString() == "kind_id");
        Assert.Equal(("reference", "shelf.kind"), (field.GetProperty("type").GetString(), field.GetProperty("reference").GetString()));
    }

    // ---- What a role can grant on a catalog (specs/permisos-por-modulo)

    [Fact]
    public void A_catalog_offers_its_four_permissions_and_reading_it_takes_no_scope_of_own()
    {
        var catalog = new Osme.Core.Access.PermissionCatalog(PackageLoader.Load(Repo.ShelfPackages, new CapturingLogger()));

        var documents = catalog.Packages.Single(p => p.Name == "shelf").Documents.ToDictionary(d => d.Key);
        var kind = documents["shelf.kind"];
        Assert.Equal(
            ("shelf.kind.read", "shelf.kind.create", "shelf.kind.update", "shelf.kind.history", (string?)null),
            (kind.Read, kind.Create, kind.Update, kind.History, kind.Comment));
        Assert.All(new[] { kind.Read, kind.Create, kind.Update, kind.History }, key => Assert.True(catalog.Contains(key)));
        Assert.Equal((false, true), (kind.ReadOwn, documents["shelf.item"].ReadOwn));
        Assert.Equal((false, true), (catalog.IsRead(kind.Read), catalog.IsRead("shelf.item.read")));
        // Nothing that runs every catalog of a module at once.
        Assert.DoesNotContain(catalog.All, g => g.Key.StartsWith("shelf.", StringComparison.Ordinal) && g.Key.Split('.').Length != 3);
    }

    [Fact]
    public void A_factory_role_that_reads_only_its_own_values_of_a_catalog_keeps_its_package_from_loading()
    {
        var logger = new CapturingLogger();

        var loaded = PackageLoader.Load(Repo.BadCatalogPackages, logger);

        Assert.DoesNotContain(loaded, p => p.Manifest.Name == "own_shelf");
        Assert.Contains(logger.Entries, e =>
            e.Level == LogLevel.Warning && e.Message.Contains("own_shelf") && e.Message.Contains("owner") && e.Message.Contains("shade"));
    }

    // ---- What the traceability and the reviews of the change asked for (design.md, decision 21)

    [Theory]
    [InlineData("staged_shelf", "Stage", "declares no states")]
    [InlineData("plain_shelf", "Sort", "exactly one default")]
    public void A_package_with_a_badly_declared_catalog_does_not_load_and_the_log_names_it_its_catalog_and_why(
        string package, string catalog, string reason)
    {
        var logger = new CapturingLogger();

        var loaded = PackageLoader.Load(Repo.BadCatalogPackages, logger);

        Assert.DoesNotContain(loaded, p => p.Manifest.Name == package);
        Assert.Contains(logger.Entries, e =>
            e.Level == LogLevel.Warning && e.Message.Contains(package) && e.Message.Contains(catalog) && e.Message.Contains(reason));
    }

    [Fact]
    public void A_badly_declared_document_that_is_no_catalog_stops_the_load_as_it_always_did()
    {
        var failure = Assert.Throws<ArgumentException>(() => PackageLoader.Load(Repo.BadDocumentPackages, new CapturingLogger()));

        Assert.Contains("Chest", failure.Message);
    }
}
