// SPDX-License-Identifier: LGPL-3.0-or-later
using Osme.Core.Access;
using Osme.Core.Documents;
using Osme.Core.Packages;

namespace Osme.Host;

/// <summary>Resolves visible labels of packages, documents, fields, options, states, transitions, roles and factory values.</summary>
public sealed class Translations(IEnumerable<LoadedPackage> packages)
{
    private readonly Dictionary<string, PackageTranslations> _byPackage = packages.ToDictionary(
        p => p.Manifest.Name, p => p.EffectiveTranslations, StringComparer.Ordinal);

    public PackageTranslations Core => For("core");

    public PackageTranslations For(string packageName) =>
        _byPackage.GetValueOrDefault(packageName) ?? PackageTranslations.Empty;

    public string PackageLabel(string packageName, string fallback, string lang) =>
        For(packageName).Get(lang, "package.label", fallback);

    public string DocumentLabel(DocumentDescription d, string lang) =>
        For(d.Package).Get(lang, $"docs.{d.Name}.label", d.Label);

    public string? DocumentPluralLabel(DocumentDescription d, string lang) =>
        d.PluralLabel is null ? null : For(d.Package).Get(lang, $"docs.{d.Name}.plural", d.PluralLabel);

    public string? DocumentDescriptionText(DocumentDescription d, string lang) =>
        d.Description is null ? null : For(d.Package).Get(lang, $"docs.{d.Name}.description", d.Description);

    public string FieldLabel(DocumentDescription d, FieldDescription f, string lang) => f.Name switch
    {
        "created_at" => Core.Get(lang, "fields.created_at", f.Label),
        "status" => Core.Get(lang, "fields.status", f.Label),
        "name" when d.IsCatalog => Core.Get(lang, "fields.name", f.Label),
        _ => For(d.Package).Get(lang, $"docs.{d.Name}.fields.{f.Name}.label", f.Label),
    };

    public string OptionLabel(DocumentDescription d, FieldDescription f, FieldOption o, string lang) =>
        f.Type == FieldType.State
            ? StateLabel(d, o.Value, o.Label, lang)
            : For(d.Package).Get(lang, $"docs.{d.Name}.fields.{f.Name}.options.{o.Value}", o.Label);

    public string StateLabel(DocumentDescription d, string stateValue, string fallback, string lang) =>
        For(d.Package).Get(lang, $"docs.{d.Name}.states.{stateValue}", fallback);

    public string TransitionLabel(DocumentDescription d, string from, string to, string fallback, string lang) =>
        For(d.Package).Get(lang, $"docs.{d.Name}.transitions.{from}.{to}", fallback);

    public DocumentDescription TranslateDocument(DocumentDescription d, string lang)
    {
        var fields = d.Fields.Select(f => f with
        {
            Label = FieldLabel(d, f, lang),
            Options = f.Options?.Select(o => o with { Label = OptionLabel(d, f, o, lang) }).ToList(),
        }).ToList();

        var states = d.States?.Select(s => s with { Label = StateLabel(d, s.Value, s.Label, lang) }).ToList();
        var transitions = d.Transitions?.Select(t => t with { Label = TransitionLabel(d, t.From, t.To, t.Label, lang) }).ToList();

        return d with
        {
            Label = DocumentLabel(d, lang),
            PluralLabel = DocumentPluralLabel(d, lang),
            Description = DocumentDescriptionText(d, lang),
            Fields = fields,
            States = states,
            Transitions = transitions,
        };
    }

    public IReadOnlyList<CatalogPackage> TranslatePermissionPackages(IReadOnlyList<CatalogPackage> catalogPackages, IReadOnlyDictionary<string, DocumentDescription> docsByKey, string lang) =>
        [.. catalogPackages.Select(pkg => pkg with
        {
            Label = PackageLabel(pkg.Name, pkg.Label, lang),
            Documents = [.. pkg.Documents.Select(doc =>
                docsByKey.TryGetValue(doc.Key, out var full)
                    ? doc with { Label = DocumentLabel(full, lang) }
                    : doc)],
        })];
}
