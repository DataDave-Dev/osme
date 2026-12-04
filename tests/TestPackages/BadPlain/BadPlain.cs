// SPDX-License-Identifier: LGPL-3.0-or-later
using Osme.Core.Contracts;

[assembly: Package("bad_plain", "1.0.0")]

namespace Osme.TestPackages.BadPlain;

/// <summary>Neither a catalog nor a reference, and badly declared: a field takes a name of the engine. The server must not start.</summary>
[Document("Chest")]
public sealed class Chest
{
    [Field("Status")]
    public string? Status { get; set; }
}
