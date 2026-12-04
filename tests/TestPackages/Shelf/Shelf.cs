// SPDX-License-Identifier: LGPL-3.0-or-later
using Osme.Core.Contracts;

[assembly: Package("shelf", "2.0.0", Label = "Shelf module")]

// Keeper runs the catalog and the items; Clerk works with items without any permission on the catalog.
[assembly: FactoryRole("keeper", "Keeper",
    ReadAll = ["kind", "item"], Create = ["kind", "item"], Update = ["kind", "item"], History = ["kind", "item"])]
[assembly: FactoryRole("clerk", "Clerk", ReadAll = ["item"], Create = ["item"], Update = ["item"])]
// Sees the items and neither creates nor changes any.
[assembly: FactoryRole("visitor", "Visitor", ReadAll = ["item"])]
// Sees the catalog and changes nothing in it.
[assembly: FactoryRole("lister", "Lister", ReadAll = ["kind"])]
// Adds values to the catalog without changing any.
[assembly: FactoryRole("adder", "Adder", ReadAll = ["kind"], Create = ["kind"])]

namespace Osme.TestPackages.Shelf;

/// <summary>A catalog with a tone and a field of its own, and three factory values that replace the options of before.</summary>
[Document("Kind", PluralLabel = "Kinds", Catalog = true, NameMaxLength = 20, Tone = "tone")]
[FactoryValue("small", "Small", Set = ["tone=info"], Replaces = "small")]
[FactoryValue("regular", "Regular", Default = true, Replaces = "normal")]
[FactoryValue("big", "Big", Set = ["tone=danger", "note=Heavy"], Replaces = "big")]
public sealed class Kind
{
    [Field("Tone", Required = true, Options = ["neutral", "info", "success", "warning", "danger"], Default = "neutral")]
    public string Tone { get; set; } = "neutral";

    [Field("Note")]
    public string? Note { get; set; }
}

/// <summary>A second catalog, bare: what is granted on one catalog is not granted on another.</summary>
[Document("Grade", PluralLabel = "Grades", Catalog = true, NameMaxLength = 20)]
[FactoryValue("plain", "Plain", Default = true)]
public sealed class Grade;

/// <summary>A document that points at the catalog: once where it must, once where it may.</summary>
[Document("Item")]
public sealed class Item
{
    [Field("Title", Required = true)]
    public string Title { get; set; } = "";

    [Field("Kind", Required = true, Reference = "kind", Replaces = "kind")]
    public string KindId { get; set; } = "";

    [Field("Second kind", Reference = "kind")]
    public string? SecondKindId { get; set; }
}
