// SPDX-License-Identifier: LGPL-3.0-or-later
using Osme.Core.Contracts;

[assembly: Package("staged_shelf", "1.0.0")]

namespace Osme.TestPackages.StagedShelf;

/// <summary>A catalog that declares states: the package must not load.</summary>
[Document("Stage", Catalog = true, NameMaxLength = 20)]
[FactoryValue("first", "First", Default = true)]
[State("open", "Open", Initial = true)]
[State("shut", "Shut")]
public sealed class Stage;
