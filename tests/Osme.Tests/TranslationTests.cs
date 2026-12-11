// SPDX-License-Identifier: LGPL-3.0-or-later
using System.Text.RegularExpressions;
using Microsoft.Extensions.Logging.Abstractions;
using Osme.Core.Packages;

namespace Osme.Tests;

public sealed partial class TranslationTests
{
    private static string PackagesPath => Path.GetFullPath(
        Path.Combine(AppContext.BaseDirectory, "../../../../../artifacts/packages"));

    [GeneratedRegex(@"\{[^{}]+\}")]
    private static partial Regex PlaceholderRegex();

    [Fact]
    public void Core_and_official_modules_have_complete_parity_and_declared_coverage_in_es_and_en()
    {
        var loaded = PackageLoader.Load(PackagesPath, NullLogger.Instance);
        var problems = new List<string>();

        foreach (var package in loaded)
        {
            var es = package.EffectiveTranslations.ForLanguage(PackageTranslations.Spanish);
            var en = package.EffectiveTranslations.ForLanguage(PackageTranslations.English);
            if (es is null || en is null)
            {
                problems.Add($"{package.Manifest.Name}: missing locales/es.json or locales/en.json");
                continue;
            }

            foreach (var key in es.Keys.Except(en.Keys))
                problems.Add($"{package.Manifest.Name}: key '{key}' is in es.json but missing in en.json");
            foreach (var key in en.Keys.Except(es.Keys))
                problems.Add($"{package.Manifest.Name}: key '{key}' is in en.json but missing in es.json");

            foreach (var key in es.Keys.Intersect(en.Keys))
            {
                if (string.IsNullOrWhiteSpace(es[key])) problems.Add($"{package.Manifest.Name}: es.json['{key}'] is blank");
                if (string.IsNullOrWhiteSpace(en[key])) problems.Add($"{package.Manifest.Name}: en.json['{key}'] is blank");
                var esPlaceholders = PlaceholderRegex().Matches(es[key]).Select(m => m.Value).OrderBy(v => v).ToArray();
                var enPlaceholders = PlaceholderRegex().Matches(en[key]).Select(m => m.Value).OrderBy(v => v).ToArray();
                if (!esPlaceholders.SequenceEqual(enPlaceholders))
                    problems.Add($"{package.Manifest.Name}: placeholder mismatch on '{key}'");
            }

            void Require(string key)
            {
                if (!es.ContainsKey(key)) problems.Add($"{package.Manifest.Name}: missing es.json['{key}']");
                if (!en.ContainsKey(key)) problems.Add($"{package.Manifest.Name}: missing en.json['{key}']");
            }

            Require("package.label");
            foreach (var role in package.FactoryRoles)
                Require($"roles.{role.Name}.label");

            foreach (var doc in package.Documents)
            {
                Require($"docs.{doc.Name}.label");
                if (doc.PluralLabel is not null) Require($"docs.{doc.Name}.plural");
                if (doc.Description is not null) Require($"docs.{doc.Name}.description");

                foreach (var field in doc.Fields)
                {
                    if (field.Name is "created_at" or "status" or "name") continue;
                    Require($"docs.{doc.Name}.fields.{field.Name}.label");
                    if (field.Options is not null)
                        foreach (var opt in field.Options)
                            Require($"docs.{doc.Name}.fields.{field.Name}.options.{opt.Value}");
                }

                if (doc.States is not null)
                    foreach (var state in doc.States)
                        Require($"docs.{doc.Name}.states.{state.Value}");

                if (doc.Transitions is not null)
                    foreach (var tr in doc.Transitions)
                        Require($"docs.{doc.Name}.transitions.{tr.From}.{tr.To}");

                if (doc.Catalog is not null)
                    foreach (var val in doc.Catalog.FactoryValues)
                        Require($"docs.{doc.Name}.values.{val.Key}");
            }
        }

        Assert.Empty(problems);
    }

    [Fact]
    public void Incomplete_translations_are_detected()
    {
        var incomplete = new PackageTranslations(new Dictionary<string, IReadOnlyDictionary<string, string>>
        {
            ["es"] = new Dictionary<string, string> { ["package.label"] = "Prueba", ["extra"] = "Solo ES" },
            ["en"] = new Dictionary<string, string> { ["package.label"] = "Test" },
        });
        var es = incomplete.ForLanguage("es")!;
        var en = incomplete.ForLanguage("en")!;
        Assert.Contains("extra", es.Keys.Except(en.Keys));
    }
}
