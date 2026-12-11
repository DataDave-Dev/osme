// SPDX-License-Identifier: LGPL-3.0-or-later
using Microsoft.Extensions.Logging.Abstractions;
using Osme.Core.Packages;
using Osme.Host;

namespace Osme.Tests;

public sealed class TranslationResolverTests
{
    private static string PolyglotPath => Path.GetFullPath(
        Path.Combine(AppContext.BaseDirectory, "../../../../../artifacts/test-packages/polyglot"));

    [Fact]
    public void Reads_embedded_locales_and_applies_fallback_chain()
    {
        var loaded = PackageLoader.Load(PolyglotPath, NullLogger.Instance);
        var polyglot = loaded.Single(p => p.Manifest.Name == "polyglot");

        // Present in requested language
        Assert.Equal("Polyglot EN", polyglot.EffectiveTranslations.Get("en", "package.label", "Políglota"));
        Assert.Equal("Note EN", polyglot.EffectiveTranslations.Get("en", "docs.note.label", "Nota"));

        // Missing in en -> falls back to es
        Assert.Equal("Notas ES", polyglot.EffectiveTranslations.Get("en", "docs.note.plural", "Notas"));
        Assert.Equal("Borrador ES", polyglot.EffectiveTranslations.Get("en", "docs.note.states.draft", "Borrador"));

        // Missing in both en and es -> falls back to declared text
        Assert.Equal("Texto declarado", polyglot.EffectiveTranslations.Get("en", "docs.note.description", "Texto declarado"));
        Assert.Equal("Terminar", polyglot.EffectiveTranslations.Get("es", "docs.note.transitions.draft.done", "Terminar"));
    }

    [Fact]
    public void Package_without_locales_returns_declared_text()
    {
        var empty = PackageTranslations.Empty;
        Assert.Equal("Fallback", empty.Get("en", "package.label", "Fallback"));
        Assert.Equal("Fallback", empty.Get("es", "package.label", "Fallback"));
    }

    [Theory]
    [InlineData("en", "es", "en")]
    [InlineData("es", "en-US,en;q=0.9", "es")]
    [InlineData("fr", "en-US,en;q=0.9,es;q=0.8", "en")]
    [InlineData(null, "en-US,en;q=0.9,es;q=0.8", "en")]
    [InlineData(null, "fr-FR,fr;q=0.9,en-GB;q=0.8", "en")]
    [InlineData(null, "es-MX;q=0.9,en;q=0.7", "es")]
    [InlineData(null, "fr,de;q=0.8", "es")]
    [InlineData(null, null, "es")]
    [InlineData("", "   ", "es")]
    public void Negotiates_request_language_from_query_and_accept_language(string? queryLang, string? acceptLanguage, string expected)
    {
        Assert.Equal(expected, RequestLanguage.Resolve(queryLang, acceptLanguage));
    }
}
