// SPDX-License-Identifier: LGPL-3.0-or-later
namespace Osme.Core.Contracts;

/// <summary>Declares a document. Table, validation, API and screens come from this declaration.</summary>
[AttributeUsage(AttributeTargets.Class)]
public sealed class DocumentAttribute(string label) : Attribute
{
    public string Label { get; } = label;

    /// <summary>Document and table name in snake_case. Defaults to the class name.</summary>
    public string? Name { get; set; }

    /// <summary>What a person reads where the document is many: its list and the navigation. Defaults to the label.</summary>
    public string? PluralLabel { get; set; }

    /// <summary>One line that says what the document is for, under the title of its screens.</summary>
    public string? Description { get; set; }

    /// <summary>Name of the icon of the document, in lowercase kebab-case, from the icon set of the interface.</summary>
    public string? Icon { get; set; }

    /// <summary>
    /// The records take comments and internal notes: the core keeps them and decides who reads
    /// them; the package writes nothing (change 0-3-3, decision 5).
    /// </summary>
    public bool Comments { get; set; }

    /// <summary>The records take attached files. A comment carries them only when the document takes both.</summary>
    public bool Attachments { get; set; }
}

/// <summary>
/// Declares a state of a document. A document with states gets the <c>status</c> column and the
/// core enforces its transitions: the package writes no state code (change 0-3-1, decision 15.4).
/// </summary>
[AttributeUsage(AttributeTargets.Class, AllowMultiple = true)]
public sealed class StateAttribute(string value, string label) : Attribute
{
    /// <summary>The stored value, in lowercase snake_case.</summary>
    public string Value { get; } = value;

    public string Label { get; } = label;

    /// <summary>What the state means at a glance: <c>neutral</c>, <c>info</c>, <c>success</c>, <c>warning</c> or <c>danger</c>.</summary>
    public string Tone { get; set; } = "neutral";

    /// <summary>The state every record is born in. Exactly one.</summary>
    public bool Initial { get; set; }

    /// <summary>A record in this state takes no change at all. No transition may leave it.</summary>
    public bool Final { get; set; }
}

/// <summary>Declares that a record may go from one state to another, and how that action is called.</summary>
[AttributeUsage(AttributeTargets.Class, AllowMultiple = true)]
public sealed class TransitionAttribute(string from, string to, string label) : Attribute
{
    public string From { get; } = from;
    public string To { get; } = to;

    /// <summary>What a person reads on the action that makes the transition.</summary>
    public string Label { get; } = label;
}

/// <summary>Declares a field of a document on a string property.</summary>
[AttributeUsage(AttributeTargets.Property)]
public sealed class FieldAttribute(string label) : Attribute
{
    public string Label { get; } = label;
    public bool Required { get; set; }

    /// <summary>Maximum length in characters; 0 means no limit.</summary>
    public int MaxLength { get; set; }

    public bool LongText { get; set; }

    /// <summary>Allowed values, in lowercase snake_case. Makes the field an option field.</summary>
    public string[]? Options { get; set; }

    /// <summary>What the user reads for each option, in the same order. Defaults to the values.</summary>
    public string[]? OptionLabels { get; set; }

    /// <summary>
    /// What each option means at a glance, in the same order: <c>neutral</c>, <c>info</c>,
    /// <c>success</c>, <c>warning</c> or <c>danger</c>. Defaults to neutral.
    /// </summary>
    public string[]? OptionTones { get; set; }

    /// <summary>Value used when the caller sends none.</summary>
    public string? Default { get; set; }

    /// <summary>States of the document a record cannot be in with this field empty.</summary>
    public string[]? RequiredIn { get; set; }

    /// <summary>
    /// Makes the field point at an account of the installation that can change this document.
    /// Its name must end in <c>_id</c>.
    /// </summary>
    public bool Account { get; set; }
}
