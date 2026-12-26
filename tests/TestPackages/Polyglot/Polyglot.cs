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

/// <summary>Everything it declares is in both languages.</summary>
[Document("Aviso", PluralLabel = "Avisos", Description = "Lo que se avisa.")]
[State("written", "Escrito", Initial = true)]
[State("sent", "Enviado", Final = true)]
[Transition("written", "sent", "Enviar")]
public sealed class Notice
{
    [Field("Asunto", Required = true)]
    public string Subject { get; set; } = "";

    [Field("Urgencia", Options = ["calm", "rush"], OptionLabels = ["Tranquilo", "Corre prisa"])]
    public string? Rush { get; set; }
}
