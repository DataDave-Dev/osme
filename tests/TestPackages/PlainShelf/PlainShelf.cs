// SPDX-License-Identifier: LGPL-3.0-or-later
using Osme.Core.Contracts;

[assembly: Package("plain_shelf", "1.0.0")]

namespace Osme.TestPackages.PlainShelf;

/// <summary>A catalog none of whose factory values is the default: the package must not load.</summary>
[Document("Sort", Catalog = true, NameMaxLength = 20)]
[FactoryValue("one", "One")]
[FactoryValue("two", "Two")]
public sealed class Sort;
