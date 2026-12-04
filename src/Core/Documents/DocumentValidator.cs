// SPDX-License-Identifier: LGPL-3.0-or-later
using System.Text.Json;

namespace Osme.Core.Documents;

/// <summary>Why a field was rejected. Codes, not sentences: the interface words them.</summary>
/// <param name="Values">What the rejection is about when a field alone does not say it: the permissions or documents refused.</param>
public sealed record FieldError(
    string Field, string Code, int? MaxLength = null, IReadOnlyList<string>? Options = null, IReadOnlyList<string>? Values = null);

public sealed record ValidationResult(IReadOnlyDictionary<string, string?> Values, IReadOnlyList<FieldError> Errors)
{
    public bool IsValid => Errors.Count == 0;
}

/// <summary>What a change would leave different in a record, or why it is refused.</summary>
/// <param name="IsFinal">The record is in a final state: it takes no change at all.</param>
public sealed record PatchResult(IReadOnlyDictionary<string, string?> Changes, IReadOnlyList<FieldError> Errors, bool IsFinal = false);

public static class DocumentValidator
{
    public const string Required = "required";
    public const string TooLong = "too_long";
    public const string InvalidOption = "invalid_option";
    public const string UnknownField = "unknown_field";
    public const string InvalidType = "invalid_type";
    public const string InvalidFormat = "invalid_format";
    public const string InvalidTransition = "invalid_transition";
    public const string InvalidAccount = "invalid_account";

    /// <summary>Another value of the catalog already has that name, active or not.</summary>
    public const string NameTaken = "name_taken";

    /// <summary>What a reference points at is no value of its catalog.</summary>
    public const string NotFoundReference = "not_found_reference";

    /// <summary>The value is turned off: nothing new points at it, and it cannot be the default.</summary>
    public const string Inactive = "inactive";

    /// <summary>The value is the default of its catalog: it cannot be turned off.</summary>
    public const string IsDefault = "is_default";

    public const string Version = "version";

    // The identifier, and who creates the record and for which company, which come from the session.
    private static readonly HashSet<string> ServerAssigned = [DocumentModelBuilder.Id, "company_id", "created_by", "updated_by"];

    /// <summary>Checks a JSON object against the description and returns the values to store.</summary>
    public static ValidationResult Validate(DocumentDescription document, JsonElement body)
    {
        if (body.ValueKind != JsonValueKind.Object)
            throw new ArgumentException("The body must be a JSON object.", nameof(body));

        // What a record is not born with is ignored like what the server assigns.
        var writable = document.Fields.Where(f => !f.ReadOnly && f.InCreate).ToDictionary(f => f.Name);
        var values = new Dictionary<string, string?>();
        var errors = new List<FieldError>();

        foreach (var property in body.EnumerateObject())
        {
            // The server assigns these; whatever the caller sends for them is ignored.
            if (ServerAssigned.Contains(property.Name) || document.Fields.Any(f => (f.ReadOnly || !f.InCreate) && f.Name == property.Name))
                continue;

            if (!writable.ContainsKey(property.Name))
                errors.Add(new FieldError(property.Name, UnknownField));
            else if (property.Value.ValueKind == JsonValueKind.String)
                values[property.Name] = property.Value.GetString();
            else if (property.Value.ValueKind != JsonValueKind.Null)
                errors.Add(new FieldError(property.Name, InvalidType));
        }

        foreach (var field in writable.Values)
        {
            if (errors.Any(e => e.Field == field.Name)) continue;

            values[field.Name] = Check(document, field, values.GetValueOrDefault(field.Name), errors);
        }

        // A record is born in the initial state, whatever the caller sends.
        if (document.States?.Single(s => s.IsInitial) is { } initial)
        {
            values[DocumentModelBuilder.Status] = initial.Value;
            RequireFor(document, initial.Value, name => values.GetValueOrDefault(name), errors);
        }

        return new ValidationResult(values, errors);
    }

    /// <summary>The value as it would be stored, adding to <paramref name="errors"/> what it breaks of the declaration of its field.</summary>
    private static string? Check(DocumentDescription document, FieldDescription field, string? sent, List<FieldError> errors)
    {
        var value = sent?.Trim();
        // The name of a value of a catalog, as it is compared and stored: single spaces inside.
        if (value is not null && document.IsCatalog && field.Name == DocumentModelBuilder.Name)
        {
            value = DocumentModelBuilder.CleanName(value);
            if (DocumentModelBuilder.HasUnseen(value))
            {
                errors.Add(new FieldError(field.Name, InvalidFormat));
                return value;
            }
        }
        if (string.IsNullOrEmpty(value)) value = field.Default;

        if (field.Type == FieldType.Reference)
        {
            // Whether it is a value of the catalog, and the default when it comes empty, is of whoever stores the record.
            return Guid.TryParse(value, out var pointed) ? pointed.ToString() : value;
        }
        if (value is null)
        {
            if (field.Required) errors.Add(new FieldError(field.Name, Required));
        }
        else if (field.Type == FieldType.Account)
        {
            // Whether that account may be pointed at is asked of the core by whoever stores the record.
            if (Guid.TryParse(value, out var account)) value = account.ToString();
            else errors.Add(new FieldError(field.Name, InvalidAccount));
        }
        else if (field.MaxLength is { } max && value.Length > max)
            errors.Add(new FieldError(field.Name, TooLong, MaxLength: max));
        else if (field.Options is { } options && options.All(o => o.Value != value))
            errors.Add(new FieldError(field.Name, InvalidOption, Options: [.. options.Select(o => o.Value)]));
        return value;
    }

    /// <summary>A record cannot be in a state with a field that state requires empty.</summary>
    private static void RequireFor(DocumentDescription document, string state, Func<string, string?> valueOf, List<FieldError> errors)
    {
        foreach (var field in document.Fields.Where(f => f.RequiredIn?.Contains(state) == true))
            if (valueOf(field.Name) is null && errors.All(e => e.Field != field.Name))
                errors.Add(new FieldError(field.Name, Required));
    }

    /// <summary>
    /// Checks the fields a change sends against the description and against the record as it is,
    /// and returns only what would end up different. A field that is not sent stays as it was.
    /// </summary>
    public static PatchResult ValidatePatch(
        DocumentDescription document, IReadOnlyDictionary<string, string?> current, JsonElement body)
    {
        if (body.ValueKind != JsonValueKind.Object)
            throw new ArgumentException("The body must be a JSON object.", nameof(body));

        var writable = document.Fields.Where(f => !f.ReadOnly).ToDictionary(f => f.Name);
        var changes = new Dictionary<string, string?>();
        var errors = new List<FieldError>();

        var status = document.States is null ? null : current.GetValueOrDefault(DocumentModelBuilder.Status);
        if (document.States?.FirstOrDefault(s => s.Value == status)?.IsFinal == true)
            return new PatchResult(changes, errors, IsFinal: true);

        foreach (var property in body.EnumerateObject())
        {
            if (document.States is not null && property.Name == DocumentModelBuilder.Status)
            {
                if (Transition(document, status, property.Value, errors) is { } target && target != status)
                    changes[DocumentModelBuilder.Status] = target;
                continue;
            }

            // The version says what was read, not what to store; the rest the server assigns.
            if (property.Name == Version || ServerAssigned.Contains(property.Name)
                || document.Fields.Any(f => f.ReadOnly && f.Name == property.Name))
                continue;

            if (!writable.TryGetValue(property.Name, out var field))
            {
                errors.Add(new FieldError(property.Name, UnknownField));
                continue;
            }
            if (property.Value.ValueKind is not (JsonValueKind.String or JsonValueKind.Null))
            {
                errors.Add(new FieldError(field.Name, InvalidType));
                continue;
            }

            var value = Check(document, field, property.Value.GetString(), errors);
            if (value != current.GetValueOrDefault(field.Name)) changes[field.Name] = value;
        }

        // Held for the state the record ends in: entering it, and while it stays there.
        if ((changes.GetValueOrDefault(DocumentModelBuilder.Status) ?? status) is { } ends)
            RequireFor(document, ends, name => changes.TryGetValue(name, out var changed) ? changed : current.GetValueOrDefault(name), errors);

        return new PatchResult(changes, errors);
    }

    /// <summary>The state a change asks for, or null with its error when the document does not allow it from the current one.</summary>
    private static string? Transition(DocumentDescription document, string? from, JsonElement sent, List<FieldError> errors)
    {
        if (sent.ValueKind is not (JsonValueKind.String or JsonValueKind.Null))
        {
            errors.Add(new FieldError(DocumentModelBuilder.Status, InvalidType));
            return null;
        }

        var to = sent.GetString()?.Trim();
        if (document.States!.All(s => s.Value != to))
        {
            errors.Add(new FieldError(DocumentModelBuilder.Status, InvalidOption, Options: [.. document.States!.Select(s => s.Value)]));
            return null;
        }
        if (to == from) return to;

        var allowed = document.Transitions!.Where(t => t.From == from).Select(t => t.To).ToList();
        if (allowed.Contains(to!)) return to;
        errors.Add(new FieldError(DocumentModelBuilder.Status, InvalidTransition, Options: allowed));
        return null;
    }
}
