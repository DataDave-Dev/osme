// SPDX-License-Identifier: LGPL-3.0-or-later
using Osme.Core.Contracts;

// A package of a third party that only brings its texts in English: what it declares here is never seen.
[assembly: Package("anglo", "0.1.0", Label = "declared package")]

namespace Osme.TestPackages.Anglo;

[Document("declared document", PluralLabel = "declared documents", Description = "declared description")]
[State("fresh", "declared fresh", Initial = true)]
[State("gone", "declared gone", Final = true)]
[Transition("fresh", "gone", "declared throw")]
public sealed class Fruit
{
    [Field("declared kind", Required = true, Options = ["apple", "pear"], OptionLabels = ["declared apple", "declared pear"])]
    public string Kind { get; set; } = "";
}
