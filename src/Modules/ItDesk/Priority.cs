// SPDX-License-Identifier: LGPL-3.0-or-later
using Osme.Core.Contracts;

namespace Osme.Modules.ItDesk;

/// <summary>
/// How soon a ticket has to be attended: a catalog the company configures (decision 0022; change
/// 0-3-2). The four it arrives with stand for the fixed list of before, except the last one.
/// </summary>
[Document("Prioridad", PluralLabel = "Prioridades", Description = "Qué tan pronto hay que atender un ticket.", Icon = "flag",
    Catalog = true, NameMaxLength = NameMaxLength, Tone = "tone")]
[FactoryValue("low", "Baja", Set = ["tone=info"], Replaces = "low")]
[FactoryValue("medium", "Media", Default = true, Replaces = "normal")]
[FactoryValue("high", "Alta", Set = ["tone=warning"], Replaces = "high")]
[FactoryValue("critical", "Crítica", Set = ["tone=danger"])]
public sealed class Priority
{
    public const int NameMaxLength = 60;

    [Field("Tono", Required = true, Options = ["neutral", "info", "success", "warning", "danger"],
        OptionLabels = ["Neutro", "Información", "Bien", "Atención", "Urgente"], Default = "neutral")]
    public string Tone { get; set; } = "neutral";
}
