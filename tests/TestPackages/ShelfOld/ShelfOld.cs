// SPDX-License-Identifier: LGPL-3.0-or-later
using Osme.Core.Contracts;

// The shelf package as it was before its kind became a catalog: what an installation already has.
[assembly: Package("shelf", "1.0.0", Label = "Shelf module")]

[assembly: FactoryRole("clerk", "Clerk", ReadAll = ["item"], Create = ["item"], Update = ["item"])]

namespace Osme.TestPackages.ShelfOld;

/// <summary>The kind is a fixed list. No later factory value answers to "odd".</summary>
[Document("Item")]
public sealed class Item
{
    [Field("Title", Required = true)]
    public string Title { get; set; } = "";

    [Field("Kind", Required = true, Options = ["small", "normal", "big", "odd"], Default = "normal")]
    public string Kind { get; set; } = "normal";
}
