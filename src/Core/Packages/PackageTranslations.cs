// SPDX-License-Identifier: LGPL-3.0-or-later
using System.Reflection;
using System.Text.Json;

namespace Osme.Core.Packages;

/// <summary>
/// Translations embedded in a package assembly (<c>locales/es.json</c> and <c>locales/en.json</c>).
/// Falls back along: requested language -> English -> Spanish -> declared text.
/// </summary>
public sealed class PackageTranslations
{
    public const string Spanish = "es";
    public const string English = "en";
    public static readonly IReadOnlyList<string> SupportedLanguages = [Spanish, English];

    public static readonly PackageTranslations Empty = new(new Dictionary<string, IReadOnlyDictionary<string, string>>());

    private readonly IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> _byLanguage;

    public PackageTranslations(IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> byLanguage)
    {
        _byLanguage = byLanguage;
    }

    public IReadOnlyDictionary<string, string>? ForLanguage(string language) =>
        _byLanguage.GetValueOrDefault(language);

    public string Get(string language, string key, string fallback)
    {
        if (TryGet(language, key, out var value)) return value;
        if (language != English && TryGet(English, key, out value)) return value;
        if (language != Spanish && TryGet(Spanish, key, out value)) return value;
        return fallback;
    }

    public string? GetOrNull(string language, string key)
    {
        if (TryGet(language, key, out var value)) return value;
        if (language != English && TryGet(English, key, out value)) return value;
        if (language != Spanish && TryGet(Spanish, key, out value)) return value;
        return null;
    }

    public IEnumerable<string> AllTranslationsOf(string key)
    {
        foreach (var lang in SupportedLanguages)
        {
            if (TryGet(lang, key, out var value)) yield return value;
        }
    }

    private bool TryGet(string language, string key, out string value)
    {
        if (_byLanguage.TryGetValue(language, out var dict)
            && dict.TryGetValue(key, out var found)
            && !string.IsNullOrWhiteSpace(found))
        {
            value = found;
            return true;
        }
        value = "";
        return false;
    }

    /// <exception cref="InvalidDataException">One of its files is not a JSON object of texts; it says which one and where.</exception>
    public static PackageTranslations Load(Assembly assembly)
    {
        var byLanguage = new Dictionary<string, IReadOnlyDictionary<string, string>>(StringComparer.Ordinal);
        foreach (var resourceName in assembly.GetManifestResourceNames())
        {
            string? lang = null;
            if (resourceName.EndsWith(".locales.es.json", StringComparison.OrdinalIgnoreCase)
                || resourceName.Equals("locales/es.json", StringComparison.OrdinalIgnoreCase))
                lang = Spanish;
            else if (resourceName.EndsWith(".locales.en.json", StringComparison.OrdinalIgnoreCase)
                || resourceName.Equals("locales/en.json", StringComparison.OrdinalIgnoreCase))
                lang = English;

            if (lang is null) continue;
            using var stream = assembly.GetManifestResourceStream(resourceName);
            if (stream is null) continue;
            try
            {
                byLanguage[lang] = JsonSerializer.Deserialize<Dictionary<string, string>>(stream) ?? throw new JsonException("It is null.");
            }
            catch (JsonException unreadable)
            {
                throw new InvalidDataException($"locales/{lang}.json cannot be read: {unreadable.Message}", unreadable);
            }
        }
        return byLanguage.Count == 0 ? Empty : new PackageTranslations(byLanguage);
    }
}
