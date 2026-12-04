// SPDX-License-Identifier: LGPL-3.0-or-later
using Osme.Core.Contracts;

[assembly: Package("bad_shelf", "1.0.0")]

namespace Osme.TestPackages.BadShelf;

/// <summary>Not a catalog.</summary>
[Document("Crate")]
public sealed class Crate
{
    [Field("Title")]
    public string? Title { get; set; }
}

/// <summary>Points at a document that is not a catalog: the package must not load.</summary>
[Document("Parcel")]
public sealed class Parcel
{
    [Field("Crate", Reference = "crate")]
    public string? CrateId { get; set; }
}
