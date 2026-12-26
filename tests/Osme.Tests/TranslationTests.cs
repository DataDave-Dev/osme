// SPDX-License-Identifier: LGPL-3.0-or-later
using System.Text.RegularExpressions;
using Microsoft.Extensions.Logging.Abstractions;
using Osme.Core.Packages;

namespace Osme.Tests;

public sealed partial class TranslationTests
{
    [GeneratedRegex(@"\{[^{}]+\}")]
    private static partial Regex PlaceholderRegex();

    [Fact]
    public void Core_and_official_modules_have_complete_parity_and_declared_coverage_in_es_and_en()
    {
        Assert.Empty(ProblemsOf(PackageLoader.Load(Repo.Packages, NullLogger.Instance)));
    }

    /// <summary>What is left untranslated in these packages, each with its key.</summary>
    private static List<string> ProblemsOf(IEnumerable<LoadedPackage> packages)
    {
        var problems = new List<string>();
        foreach (var package in packages)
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

        return problems;
    }

    [Fact]
    public void What_is_missing_in_a_language_is_named()
    {
        // Its notes have gaps on purpose; its notices are whole.
        var polyglot = PackageLoader.Load(Repo.PolyglotPackages, NullLogger.Instance).Single(p => p.Manifest.Name == "polyglot");

        var problems = ProblemsOf([polyglot]);

        Assert.Contains("polyglot: key 'docs.note.plural' is in es.json but missing in en.json", problems);
        Assert.Contains("polyglot: missing en.json['docs.note.states.draft']", problems);
        Assert.Contains("polyglot: missing es.json['docs.note.fields.kind.options.a']", problems);
        Assert.Contains("polyglot: missing es.json['docs.note.transitions.draft.done']", problems);
        Assert.DoesNotContain(problems, problem => problem.Contains("notice"));
    }

    [Fact]
    public void A_blank_text_and_a_lost_placeholder_are_named()
    {
        var polyglot = PackageLoader.Load(Repo.PolyglotPackages, NullLogger.Instance).Single(p => p.Manifest.Name == "polyglot");
        var altered = polyglot with
        {
            Translations = new PackageTranslations(new Dictionary<string, IReadOnlyDictionary<string, string>>
            {
                ["es"] = new Dictionary<string, string> { ["package.label"] = "Prueba", ["count"] = "Van {n}", ["extra"] = "Solo en español" },
                ["en"] = new Dictionary<string, string> { ["package.label"] = " ", ["count"] = "Several" },
            }),
        };

        var problems = ProblemsOf([altered]);

        Assert.Contains("polyglot: en.json['package.label'] is blank", problems);
        Assert.Contains("polyglot: placeholder mismatch on 'count'", problems);
        Assert.Contains("polyglot: key 'extra' is in es.json but missing in en.json", problems);
    }
}
