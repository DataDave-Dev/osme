// SPDX-License-Identifier: LGPL-3.0-or-later
using Osme.Core.Packages;

namespace Osme.Host;

/// <summary>Resolves the language of an HTTP request from <c>?lang=</c> or <c>Accept-Language</c>, defaulting to Spanish.</summary>
public static class RequestLanguage
{
    public static string Resolve(HttpRequest request) =>
        Resolve(request.Query["lang"].FirstOrDefault(), request.Headers.AcceptLanguage.ToString());

    public static string Resolve(string? queryLang, string? acceptLanguage)
    {
        if (Normalize(queryLang) is { } explicitLang) return explicitLang;

        if (!string.IsNullOrWhiteSpace(acceptLanguage))
        {
            var candidates = new List<(string Lang, double Weight, int Index)>();
            var parts = acceptLanguage.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            for (var i = 0; i < parts.Length; i++)
            {
                var segments = parts[i].Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
                if (segments.Length == 0) continue;
                var lang = Normalize(segments[0]);
                if (lang is null) continue;
                var weight = 1.0;
                for (var j = 1; j < segments.Length; j++)
                {
                    if (segments[j].StartsWith("q=", StringComparison.OrdinalIgnoreCase)
                        && double.TryParse(segments[j][2..], System.Globalization.CultureInfo.InvariantCulture, out var q)
                        && double.IsFinite(q) && q is >= 0 and <= 1)
                    {
                        weight = q;
                    }
                }
                if (weight > 0) candidates.Add((lang, weight, i));
            }
            if (candidates.Count > 0)
                return candidates.OrderByDescending(c => c.Weight).ThenBy(c => c.Index).First().Lang;
        }

        return PackageTranslations.Spanish;
    }

    private static string? Normalize(string? tag)
    {
        if (string.IsNullOrWhiteSpace(tag)) return null;
        var primary = tag.Trim().Split('-', '_')[0].ToLowerInvariant();
        return primary is PackageTranslations.Spanish or PackageTranslations.English ? primary : null;
    }
}
