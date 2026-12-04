// SPDX-License-Identifier: LGPL-3.0-or-later
using System.Reflection;
using System.Text.RegularExpressions;
using Osme.Core.Contracts;

namespace Osme.Core.Documents;

/// <summary>Translates a class declared with <see cref="DocumentAttribute"/> into a <see cref="DocumentDescription"/>.</summary>
public static partial class DocumentModelBuilder
{
    public const string Id = "id";
    public const string CreatedAt = "created_at";

    /// <summary>Columns every document table has (documents/arquitectura/base-de-datos.md, section 4).</summary>
    public static readonly IReadOnlySet<string> FixedColumns = new HashSet<string>
    {
        Id, "company_id", CreatedAt, "created_by", "updated_at", "updated_by", "version", "custom",
    };

    /// <summary>The column of a document with states (base-de-datos.md, section 4).</summary>
    public const string Status = "status";

    /// <summary>Columns the engine adds when the document declares what they are for: no field may take their names.</summary>
    private static readonly IReadOnlySet<string> ReservedColumns = new HashSet<string> { Status, "is_active", "doc_number" };

    // ponytail: system field labels live here until translation exists (change c0-4-1).
    private static readonly FieldDescription CreatedAtField =
        new(CreatedAt, "Fecha de alta", FieldType.Datetime, ReadOnly: true);
    private const string StatusLabel = "Estado";

    public static DocumentDescription FromType(string package, Type type)
    {
        var document = type.GetCustomAttribute<DocumentAttribute>()
            ?? throw new ArgumentException($"{type.FullName} is not declared with [Document].");

        var name = document.Name ?? ToSnakeCase(type.Name);
        RequireIdentifier(package, $"package of {type.FullName}");
        RequireIdentifier(name, $"document {type.FullName}");

        var fields = new List<FieldDescription>();
        foreach (var property in type.GetProperties(BindingFlags.Public | BindingFlags.Instance))
        {
            var field = property.GetCustomAttribute<FieldAttribute>();
            if (field is null) continue;
            fields.Add(ToField(package, type, property, field, document.Catalog));
        }

        // The name the engine gives each foreign key has to fit in what the database takes: a longer one is
        // kept cut, never found again, and the next start would stop. The longest fixed column is company_id.
        const int longestInDatabase = 63;
        string Key(string column) => $"fk_{name}__{column}";
        if (Key("company_id").Length > longestInDatabase)
        {
            var tooLong = $"{type.FullName}: '{name}' is too long a name: its keys would not fit in {longestInDatabase} characters.";
            throw document.Catalog ? new CatalogDeclarationException(tooLong) : new ArgumentException(tooLong);
        }
        foreach (var field in fields.Where(f => f.Type is FieldType.Account or FieldType.Reference && Key(f.Name).Length > longestInDatabase))
        {
            var problem = $"{type.FullName}: '{name}' and '{field.Name}' are too long together: the key would not fit in {longestInDatabase} characters.";
            throw field.Type == FieldType.Reference ? new CatalogDeclarationException(problem) : new ArgumentException(problem);
        }

        var states = StatesOf(type);
        var transitions = TransitionsOf(type, states);
        var catalog = CatalogOf(type, document, fields, states);
        foreach (var field in fields)
            if (field.RequiredIn?.FirstOrDefault(state => states?.Any(s => s.Value == state) != true) is { } missing)
                throw new ArgumentException(
                    $"{type.FullName}: field '{field.Name}' is required in state '{missing}', which the document does not declare.");

        // A record is born without what only a later state requires, and pointing at no account:
        // those are set by whoever attends it, not by whoever raises it.
        var initial = states?.Single(s => s.IsInitial).Value;
        for (var i = 0; i < fields.Count; i++)
            if (fields[i].Type == FieldType.Account || (fields[i].RequiredIn is { Count: > 0 } required && !required.Contains(initial!)))
                fields[i] = fields[i] with { InCreate = false };

        // Nobody captures the state: a record is born in the initial one and moves by transitions.
        if (states is not null)
            fields.Add(new FieldDescription(
                Status, StatusLabel, FieldType.State, Required: true, ReadOnly: true,
                Options: [.. states.Select(s => new FieldOption(s.Value, s.Label, s.Tone))],
                Default: states.Single(s => s.IsInitial).Value));
        fields.Add(CreatedAtField);

        if (document.PluralLabel is not null && string.IsNullOrWhiteSpace(document.PluralLabel))
            throw new ArgumentException($"{type.FullName}: the plural label is blank; leave it out to use the label.");
        if (document.Description is not null && string.IsNullOrWhiteSpace(document.Description))
            throw new ArgumentException($"{type.FullName}: the description is blank; leave it out to show none.");
        if (document.Icon is not null && !IconName().IsMatch(document.Icon))
            throw new ArgumentException($"{type.FullName}: icon '{document.Icon}' is not a lowercase kebab-case name (max 63 characters).");

        return new DocumentDescription(
            package, name, document.Label, fields, document.PluralLabel, document.Description, document.Icon, states, transitions,
            document.Comments, document.Attachments, catalog);
    }

    private static List<StateDescription>? StatesOf(Type type)
    {
        var declared = type.GetCustomAttributes<StateAttribute>().ToList();
        if (declared.Count == 0) return null;

        var states = new List<StateDescription>();
        foreach (var state in declared)
        {
            RequireIdentifier(state.Value, $"state of {type.FullName}");
            if (states.Any(s => s.Value == state.Value))
                throw new ArgumentException($"{type.FullName}: state '{state.Value}' is declared more than once.");
            if (string.IsNullOrWhiteSpace(state.Label))
                throw new ArgumentException($"{type.FullName}: the label of state '{state.Value}' is blank.");
            if (!FieldOption.Tones.Contains(state.Tone))
                throw new ArgumentException(
                    $"{type.FullName}: tone '{state.Tone}' of state '{state.Value}' is not one of {string.Join(", ", FieldOption.Tones)}.");
            states.Add(new StateDescription(state.Value, state.Label, state.Tone, state.Initial, state.Final));
        }
        if (states.Count(s => s.IsInitial) != 1)
            throw new ArgumentException($"{type.FullName}: a document with states declares exactly one initial state.");
        return states;
    }

    private static List<TransitionDescription>? TransitionsOf(Type type, List<StateDescription>? states)
    {
        var declared = type.GetCustomAttributes<TransitionAttribute>().ToList();
        if (states is null)
            return declared.Count == 0
                ? null
                : throw new ArgumentException($"{type.FullName}: it declares transitions but no states.");

        var transitions = new List<TransitionDescription>();
        foreach (var transition in declared)
        {
            foreach (var end in new[] { transition.From, transition.To })
                if (states.All(s => s.Value != end))
                    throw new ArgumentException($"{type.FullName}: a transition names '{end}', which is not one of its states.");
            if (transitions.Any(t => t.From == transition.From && t.To == transition.To))
                throw new ArgumentException(
                    $"{type.FullName}: the transition from '{transition.From}' to '{transition.To}' is declared more than once.");
            if (string.IsNullOrWhiteSpace(transition.Label))
                throw new ArgumentException(
                    $"{type.FullName}: the label of the transition from '{transition.From}' to '{transition.To}' is blank.");
            if (states.Single(s => s.Value == transition.From).IsFinal)
                throw new ArgumentException($"{type.FullName}: final state '{transition.From}' has a transition out of it.");
            transitions.Add(new TransitionDescription(transition.From, transition.To, transition.Label));
        }
        return transitions;
    }

    public static string ToSnakeCase(string pascalCase) =>
        WordStart().Replace(pascalCase, "_").ToLowerInvariant();

    public static bool IsIdentifier(string value) => Identifier().IsMatch(value);

    private static FieldDescription ToField(string package, Type type, PropertyInfo property, FieldAttribute field, bool inCatalog)
    {
        var where = $"{type.FullName}.{property.Name}";
        if (property.PropertyType != typeof(string))
            throw new ArgumentException($"{where}: only string fields are supported.");

        var name = ToSnakeCase(property.Name);
        RequireIdentifier(name, where);
        if (FixedColumns.Contains(name) || ReservedColumns.Contains(name))
            throw new ArgumentException($"{where}: '{name}' is a column the engine already provides.");
        if (inCatalog && CatalogColumns.Contains(name))
            throw new CatalogDeclarationException($"{where}: '{name}' is a column the engine already provides.");

        if (field.Reference is not null) return ToReference(package, where, name, field);
        if (field.Replaces is not null)
            throw new CatalogDeclarationException($"{where}: only a reference field replaces another one.");

        if (field.Account)
        {
            if (field.Options is not null || field.LongText || field.MaxLength > 0 || field.Default is not null)
                throw new ArgumentException($"{where}: an account field takes no options, length nor default.");
            if (!name.EndsWith("_id", StringComparison.Ordinal))
                throw new ArgumentException($"{where}: the name of an account field must end in _id (base-de-datos.md, section 5).");
            return new FieldDescription(name, field.Label, FieldType.Account, field.Required, RequiredIn: field.RequiredIn);
        }

        var options = field.Options;
        if (options is not null && (options.Length == 0 || !options.All(IsIdentifier)))
            throw new ArgumentException($"{where}: options must be lowercase snake_case values.");
        if (options is not null && field.OptionLabels is { } given && given.Length != options.Length)
            throw new ArgumentException($"{where}: there must be one option label per option.");
        if (field.OptionTones is { } tones && (options is null || tones.Length != options.Length || !tones.All(FieldOption.Tones.Contains)))
            throw new ArgumentException($"{where}: there must be one option tone per option, each one of {string.Join(", ", FieldOption.Tones)}.");
        if (field.Default is not null && options is not null && !options.Contains(field.Default))
            throw new ArgumentException($"{where}: default '{field.Default}' is not one of its options.");

        var fieldType = options is not null ? FieldType.Option
            : field.LongText ? FieldType.LongText
            : FieldType.Text;

        return new FieldDescription(
            name, field.Label, fieldType, field.Required,
            MaxLength: field.MaxLength > 0 ? field.MaxLength : null,
            Options: options?.Select((value, i) => new FieldOption(value, field.OptionLabels?[i] ?? value, field.OptionTones?[i] ?? FieldOption.Neutral)).ToList(),
            Default: field.Default,
            InList: fieldType != FieldType.LongText,
            RequiredIn: field.RequiredIn);
    }

    private static void RequireIdentifier(string value, string where)
    {
        if (!IsIdentifier(value))
            throw new ArgumentException($"{where}: '{value}' is not a valid lowercase snake_case name (max 63 characters).");
    }

    // \z and not $: $ also matches before a final line break.
    [GeneratedRegex(@"^[a-z][a-z0-9_]{0,62}\z")]
    private static partial Regex Identifier();

    // \z and not $: $ also matches before a final line break.
    [GeneratedRegex(@"^[a-z][a-z0-9-]{0,62}\z")]
    private static partial Regex IconName();

    [GeneratedRegex("(?<=[a-z0-9])(?=[A-Z])")]
    private static partial Regex WordStart();
}
