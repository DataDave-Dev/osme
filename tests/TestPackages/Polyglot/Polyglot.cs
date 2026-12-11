// SPDX-License-Identifier: LGPL-3.0-or-later
using Osme.Core.Contracts;

[assembly: Package("polyglot", "0.1.0", Label = "Políglota")]

namespace Osme.TestPackages.Polyglot;

[Document("Nota", PluralLabel = "Notas", Description = "Texto declarado")]
[State("draft", "Borrador", Initial = true)]
[State("done", "Hecho", Final = true)]
[Transition("draft", "done", "Terminar")]
public sealed class Note
{
    [Field("Título", Required = true)]
    public string Title { get; set; } = "";

    [Field("Tipo", Options = ["a", "b"], OptionLabels = ["Opción A", "Opción B"])]
    public string? Kind { get; set; }
}
