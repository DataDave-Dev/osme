// SPDX-License-Identifier: LGPL-3.0-or-later
using System.Reflection;
using System.Text.RegularExpressions;
using Osme.Core.Contracts;

namespace Osme.Core.Documents;

// What a catalog and a reference to one add to a declaration (decision 0022; change 0-3-2).
public static partial class DocumentModelBuilder
{
    /// <summary>The name of a value, which the engine gives to every catalog.</summary>
    public const string Name = "name";

    public const string IsActive = "is_active";
    public const string Position = "position";
    public const string IsDefault = "is_default";
    public const string Origin = "origin";
    public const string IsRenamed = "is_renamed";

    /// <summary>Columns the engine gives a catalog: none of its declared fields may take their names.</summary>
    private static readonly IReadOnlySet<string> CatalogColumns = new HashSet<string> { Name, Position, IsDefault, Origin, IsRenamed };

    // ponytail: system field labels live here until translation exists (change c0-4-1).
    private const string NameLabel = "Nombre";

    /// <summary>
    /// The name as it is stored: without spaces at the ends and with a single one between words.
    /// Two names are the same when they are equal after this, letter case aside.
    /// </summary>
    public static string CleanName(string name)
    {
        var clean = Spaces().Replace(name.Trim(), " ");
        // Half a pair cannot be normalized: it is left as it came, and HasUnseen refuses it.
        return HasUnseen(clean) ? clean : clean.Normalize(System.Text.NormalizationForm.FormC);
    }

    /// <summary>
    /// Whether a name has a character nobody sees: a control or a format one. Two names that look
    /// the same would not be the same, and a name goes to lists and to the log of the server.
    /// </summary>
    // By rune and not by char: what is outside the basic plane has a category too. Half a pair reads as U+FFFD.
    // The joiners some scripts and the compound emoji need are refused with the rest (change 0-3-2, R3): known limit.
    public static bool HasUnseen(string name) => name.EnumerateRunes().Any(r =>
        System.Text.Rune.GetUnicodeCategory(r) is System.Globalization.UnicodeCategory.Control or System.Globalization.UnicodeCategory.Format
            or System.Globalization.UnicodeCategory.LineSeparator or System.Globalization.UnicodeCategory.ParagraphSeparator
        // What Unicode calls ignorable and files as a mark, a letter or a symbol: fillers and variation selectors.
        // What is no character at all, in any plane.
        || (r.Value & 0xFFFE) == 0xFFFE || r.Value is >= 0xFDD0 and <= 0xFDEF
        || r.Value is 0xFFFD or 0x034F or 0x115F or 0x1160 or 0x17B4 or 0x17B5 or 0x3164 or 0xFFA0 or 0x2800
            or (>= 0x180B and <= 0x180F) or (>= 0xFE00 and <= 0xFE0F) or (>= 0xE0100 and <= 0xE01EF))
        || !CanBeNormalized(name);

    // Whatever else the platform refuses to normalize is refused as a name, and never an error of the server.
    private static bool CanBeNormalized(string name)
    {
        try
        {
            return name.IsNormalized(System.Text.NormalizationForm.FormC) || true;
        }
        catch (ArgumentException)
        {
            return false;
        }
    }

    private static void RequireCatalogIdentifier(string value, string where)
    {
        if (!IsIdentifier(value))
            throw new CatalogDeclarationException($"{where}: '{value}' is not a valid lowercase snake_case name (max 63 characters).");
    }

    /// <summary>
    /// What is wrong in how a catalog or a reference to one is declared. Its package is left out
    /// and the server starts; any other bad declaration stops the start (change 0-3-2, decision 21).
    /// </summary>
    public sealed class CatalogDeclarationException(string message) : ArgumentException(message);

    /// <summary>
    /// What makes the document a catalog, or null when it is not one. Adds the name before the
    /// fields the package declared.
    /// </summary>
    private static CatalogDescription? CatalogOf(
        Type type, DocumentAttribute document, List<FieldDescription> fields, List<StateDescription>? states)
    {
        var declared = type.GetCustomAttributes<FactoryValueAttribute>().ToList();
        if (!document.Catalog)
            return declared.Count > 0 || document.Tone is not null || document.NameMaxLength != 0
                ? throw new CatalogDeclarationException($"{type.FullName}: factory values, a tone and a maximum for the name are of a catalog.")
                : null;

        if (states is not null)
            throw new CatalogDeclarationException($"{type.FullName}: a catalog declares no states.");
        if (document.Comments)
            throw new CatalogDeclarationException($"{type.FullName}: a catalog takes no comments.");
        if (document.Attachments)
            throw new CatalogDeclarationException($"{type.FullName}: a catalog takes no attachments.");
        if (document.NameMaxLength <= 0)
            throw new CatalogDeclarationException($"{type.FullName}: a catalog says the maximum length of the name of its values.");
        var toneOptions = document.Tone is null ? null : fields.SingleOrDefault(f => f.Name == document.Tone && f.Type == FieldType.Option)?.Options;
        if (document.Tone is not null && (toneOptions is null || !toneOptions.All(o => FieldOption.Tones.Contains(o.Value))))
            throw new CatalogDeclarationException(
                $"{type.FullName}: its tone, '{document.Tone}', must be an option field whose options are among {string.Join(", ", FieldOption.Tones)}.");

        // The longest name the engine gives an index of a catalog has to fit in what the database takes.
        var longest = $"uq_{document.Name ?? ToSnakeCase(type.Name)}__{IsDefault}";
        if (longest.Length > 63)
            throw new CatalogDeclarationException($"{type.FullName}: the name of a catalog takes at most {63 - (longest.Length - (document.Name ?? ToSnakeCase(type.Name)).Length)} characters.");

        var values = new List<FactoryValue>();
        foreach (var value in declared)
        {
            RequireCatalogIdentifier(value.Key, $"factory value of {type.FullName}");
            if (values.Any(v => v.Key == value.Key))
                throw new CatalogDeclarationException($"{type.FullName}: factory value '{value.Key}' is declared more than once.");

            var name = CleanName(value.Name);
            if (name.Length == 0 || name.Length > document.NameMaxLength || HasUnseen(name))
                throw new CatalogDeclarationException(
                    $"{type.FullName}: the name of factory value '{value.Key}', '{value.Name}', is blank, longer than {document.NameMaxLength} or has characters nobody sees.");
            if (values.Any(v => string.Equals(v.Name, name, StringComparison.InvariantCultureIgnoreCase)))
                throw new CatalogDeclarationException($"{type.FullName}: the name '{value.Name}' is of more than one factory value.");
            if (value.Replaces is not null && values.Any(v => v.Replaces == value.Replaces))
                throw new CatalogDeclarationException($"{type.FullName}: more than one factory value replaces '{value.Replaces}'.");

            values.Add(new FactoryValue(value.Key, name, SetOf(type, value, fields), value.Default, value.Replaces));
        }
        if (values.Count(v => v.IsDefault) != 1)
            throw new CatalogDeclarationException($"{type.FullName}: a catalog declares exactly one default factory value.");

        fields.Insert(0, new FieldDescription(Name, NameLabel, FieldType.Text, Required: true, MaxLength: document.NameMaxLength));
        return new CatalogDescription(document.NameMaxLength, document.Tone, values);
    }

    /// <summary>What a factory value is created with: what it sets, and the default of what it does not.</summary>
    private static Dictionary<string, string> SetOf(Type type, FactoryValueAttribute value, List<FieldDescription> fields)
    {
        var set = new Dictionary<string, string>();
        foreach (var pair in value.Set)
        {
            var cut = pair.IndexOf('=');
            var name = cut < 0 ? pair : pair[..cut];
            var field = fields.SingleOrDefault(f => f.Name == name && f.Type is FieldType.Text or FieldType.LongText or FieldType.Option);
            if (cut < 0 || field is null || set.ContainsKey(name))
                throw new CatalogDeclarationException(
                    $"{type.FullName}: factory value '{value.Key}' sets '{name}', which is not a field of the catalog set once as field=value.");

            var given = pair[(cut + 1)..];
            if (given.Length == 0 || (field.MaxLength is { } max && given.Length > max) || field.Options?.All(o => o.Value != given) == true)
                throw new CatalogDeclarationException($"{type.FullName}: factory value '{value.Key}' sets '{name}' to something the field does not take.");
            set[name] = given;
        }

        foreach (var field in fields.Where(f => !set.ContainsKey(f.Name)))
            if (field.Default is not null) set[field.Name] = field.Default;
            else if (field.Required)
                throw new CatalogDeclarationException($"{type.FullName}: factory value '{value.Key}' leaves '{field.Name}' empty, which is required.");
        return set;
    }

    /// <summary>A field that points at a value of a catalog of the same package.</summary>
    private static FieldDescription ToReference(string package, string where, string name, FieldAttribute field)
    {
        if (field.Account || field.Options is not null || field.LongText || field.MaxLength > 0 || field.Default is not null
            || field.RequiredIn is not null)
            throw new CatalogDeclarationException($"{where}: a reference field is only that: no account, options, length, default nor states.");
        if (!name.EndsWith("_id", StringComparison.Ordinal))
            throw new CatalogDeclarationException($"{where}: the name of a reference field must end in _id (base-de-datos.md, section 5).");
        RequireCatalogIdentifier(field.Reference!, $"reference of {where}");
        if (field.Replaces is not null) RequireCatalogIdentifier(field.Replaces, $"field replaced by {where}");
        // What it replaces is dropped from the database: never a column the engine itself keeps.
        if (field.Replaces is { } replaced
            && (FixedColumns.Contains(replaced) || ReservedColumns.Contains(replaced) || CatalogColumns.Contains(replaced)))
            throw new CatalogDeclarationException($"{where}: '{replaced}' is a column of the engine and cannot be replaced.");

        return new FieldDescription(
            name, field.Label, FieldType.Reference, field.Required, Reference: $"{package}.{field.Reference}", Replaces: field.Replaces);
    }

    /// <summary>
    /// What is wrong with the references among the documents of one package, or null. A reference
    /// points at a catalog of its own package, and replaces only a field that is no longer declared.
    /// </summary>
    public static string? ReferenceProblem(IReadOnlyList<DocumentDescription> documents)
    {
        foreach (var document in documents)
            foreach (var field in document.Fields.Where(f => f.Type == FieldType.Reference))
            {
                var target = documents.FirstOrDefault(d => d.Key == field.Reference);
                if (target is null)
                    return $"field '{field.Name}' of document '{document.Name}' points at '{field.Reference}', which the package does not declare";
                if (!target.IsCatalog)
                    return $"field '{field.Name}' of document '{document.Name}' points at '{field.Reference}', which is not a catalog";
                if (field.Replaces is { } replaced && document.Fields.Any(f => f.Name == replaced))
                    return $"field '{field.Name}' of document '{document.Name}' replaces '{replaced}', which the document still declares";
                if (field.Replaces is not null && document.Fields.Count(f => f.Replaces == field.Replaces) > 1)
                    return $"more than one field of document '{document.Name}' replaces '{field.Replaces}'";
            }
        return null;
    }

    [GeneratedRegex(@"\s+")]
    private static partial Regex Spaces();
}
