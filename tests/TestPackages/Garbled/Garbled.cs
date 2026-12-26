// SPDX-License-Identifier: LGPL-3.0-or-later
using Osme.Core.Contracts;

// Its locales/en.json is not JSON: the package must not load, and the rest of the server must.
[assembly: Package("garbled", "0.1.0")]

namespace Osme.TestPackages.Garbled;

[Document("Thing")]
public sealed class Thing
{
    [Field("Title")]
    public string? Title { get; set; }
}
