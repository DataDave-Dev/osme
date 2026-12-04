// SPDX-License-Identifier: LGPL-3.0-or-later
using Osme.Core.Contracts;

[assembly: Package("itdesk", "0.1.0", Label = "TI interno")]

// Factory roles: created the first time the module loads, and from then on edited like any other.
[assembly: FactoryRole("technician", "Técnico de sistemas", ReadAll = ["ticket"], Create = ["ticket"], Update = ["ticket"], History = ["ticket"],
    Comment = ["ticket"])]
[assembly: FactoryRole("requester", "Solicitante", ReadOwn = ["ticket"], Create = ["ticket"], Comment = ["ticket"])]

namespace Osme.Modules.ItDesk;

// Fixed states until they become a catalog the customer edits (entrega 0.5). A closed ticket is
// a record: it takes no change, and a resolved one is the only one that goes back.
// It is talked over: comments, internal notes and files, kept by the core (change 0-3-3).
[Document("Ticket", PluralLabel = "Tickets", Description = "Lo que se le ha pedido a TI.", Icon = "ticket", Comments = true, Attachments = true)]
[State(Open, "Abierto", Tone = "info", Initial = true)]
[State(InProgress, "En proceso", Tone = "warning")]
[State(Resolved, "Resuelto", Tone = "success")]
[State(Closed, "Cerrado", Final = true)]
[Transition(Open, InProgress, "Iniciar")]
[Transition(InProgress, Resolved, "Resolver")]
[Transition(Resolved, Closed, "Cerrar")]
[Transition(Resolved, InProgress, "Reabrir")]
public sealed class Ticket
{
    public const int TitleMaxLength = 200;
    public const int DescriptionMaxLength = 10_000;
    public const int SolutionMaxLength = 10_000;

    private const string Open = "open";
    private const string InProgress = "in_progress";
    private const string Resolved = "resolved";
    private const string Closed = "closed";

    [Field("Título", Required = true, MaxLength = TitleMaxLength)]
    public string Title { get; set; } = "";

    [Field("Descripción", LongText = true, MaxLength = DescriptionMaxLength)]
    public string? Description { get; set; }

    /// <summary>A value of the catalog <see cref="Priority"/>; the default one when it is not said. It took the place of a fixed list.</summary>
    [Field("Prioridad", Required = true, Reference = "priority", Replaces = "priority")]
    public string PriorityId { get; set; } = "";

    [Field("Solución", LongText = true, MaxLength = SolutionMaxLength, RequiredIn = [Resolved])]
    public string? Solution { get; set; }

    /// <summary>Who attends the ticket: an account that can change tickets. Assigning does not move the state.</summary>
    [Field("Asignado a", Account = true)]
    public string? AssigneeId { get; set; }
}
