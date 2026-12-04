// SPDX-License-Identifier: LGPL-3.0-or-later
using Osme.Core.Contracts;

[assembly: Package("own_shelf", "1.0.0")]
// A catalog has no records of one's own to read: the package must not load.
[assembly: FactoryRole("owner", "Owner", ReadOwn = ["shade"])]

namespace Osme.TestPackages.OwnShelf;

[Document("Shade", Catalog = true, NameMaxLength = 20)]
[FactoryValue("dark", "Dark", Default = true)]
public sealed class Shade;
