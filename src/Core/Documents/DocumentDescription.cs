// SPDX-License-Identifier: LGPL-3.0-or-later
namespace Osme.Core.Documents;

public enum FieldType { Text, LongText, Option, Datetime, State, Account }

/// <summary>
/// Internal description of a document. Tables, validation, API and screens read this model,
/// never the declaring class, so fields that do not come from a class can join it later.
/// </summary>
public sealed record DocumentDescription(
    string Package,
    string Name,
    string Label,
    IReadOnlyList<FieldDescription> Fields,
    string? PluralLabel = null,
    string? Description = null,
    string? Icon = null,
    IReadOnlyList<StateDescription>? States = null,
    IReadOnlyList<TransitionDescription>? Transitions = null,
    bool Comments = false,
    bool Attachments = false)
{
    public string Key => $"{Package}.{Name}";

    /// <summary>Whether there is anything to comment: only then does the document get the permission to do it.</summary>
    public bool TakesConversation => Comments || Attachments;
}

/// <summary>A state of a document. A record in a final one takes no change at all.</summary>
public sealed record StateDescription(
    string Value, string Label, string Tone = FieldOption.Neutral, bool IsInitial = false, bool IsFinal = false);

/// <summary>A change of state the document allows, and what the action that makes it is called.</summary>
public sealed record TransitionDescription(string From, string To, string Label);

/// <summary>An option and what it means at a glance: one of <see cref="Tones"/>.</summary>
public sealed record FieldOption(string Value, string Label, string Tone = FieldOption.Neutral)
{
    public const string Neutral = "neutral";

    /// <summary>The meanings the interface knows how to show (decision 0032).</summary>
    public static readonly IReadOnlySet<string> Tones = new HashSet<string> { Neutral, "info", "success", "warning", "danger" };
}

/// <param name="InCreate">
/// False for what a record is never born with: the account a field points at, and a field only a
/// later state requires. Whoever creates does not set them (change 0-3-1, decision 16.1).
/// </param>
public sealed record FieldDescription(
    string Name,
    string Label,
    FieldType Type,
    bool Required = false,
    bool ReadOnly = false,
    int? MaxLength = null,
    IReadOnlyList<FieldOption>? Options = null,
    string? Default = null,
    bool InList = true,
    IReadOnlyList<string>? RequiredIn = null,
    bool InCreate = true);
