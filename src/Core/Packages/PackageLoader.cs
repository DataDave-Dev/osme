// SPDX-License-Identifier: LGPL-3.0-or-later
using System.Reflection;
using System.Runtime.Loader;
using Microsoft.Extensions.Logging;
using Osme.Core.Access;
using Osme.Core.Contracts;
using Osme.Core.Documents;

namespace Osme.Core.Packages;

/// <param name="Label">What a person reads as the name of the package; its name when it declares none.</param>
public sealed record PackageManifest(string Name, string Version, IReadOnlyList<string> DependsOn, string Label)
{
    public static PackageManifest? Read(Assembly assembly) =>
        assembly.GetCustomAttribute<PackageAttribute>() is { } package
            ? new PackageManifest(package.Name, package.Version, package.DependsOn, package.Label ?? package.Name)
            : null;
}

/// <param name="Folder">Where the package lives on disk; null for the core, which is not a package folder.</param>
public sealed record LoadedPackage(
    PackageManifest Manifest, IReadOnlyList<DocumentDescription> Documents, IReadOnlyList<FactoryRole> FactoryRoles,
    string? Folder = null, PackageTranslations? Translations = null)
{
    public PackageTranslations EffectiveTranslations => Translations ?? PackageTranslations.Empty;
    /// <summary>The two logos a package may bring next to its assembly, for light and for dark backgrounds.</summary>
    public static readonly IReadOnlyDictionary<string, string> LogoFiles =
        new Dictionary<string, string> { ["logo"] = "logo.svg", ["logo-dark"] = "logo-dark.svg" };

    /// <summary>The path of one of its logos, or null when the package does not bring it.</summary>
    public string? LogoPath(string logo) =>
        Folder is not null && LogoFiles.TryGetValue(logo, out var file) && File.Exists(Path.Combine(Folder, file))
            ? Path.Combine(Folder, file)
            : null;

    public bool HasLogo => LogoPath("logo") is not null;
}

/// <summary>Each package gets its own context; anything the host already has is shared from the host.</summary>
public sealed class PackageLoadContext(string assemblyPath)
    : AssemblyLoadContext(Path.GetFileNameWithoutExtension(assemblyPath), isCollectible: true)
{
    private readonly AssemblyDependencyResolver _resolver = new(assemblyPath);

    public Assembly LoadPackage() => LoadFromAssemblyPath(assemblyPath);

    protected override Assembly? Load(AssemblyName name)
    {
        try
        {
            // Shared types (the core contracts above all) must be the host's own copy.
            Default.LoadFromAssemblyName(name);
            return null;
        }
        catch (FileNotFoundException)
        {
            return _resolver.ResolveAssemblyToPath(name) is { } path ? LoadFromAssemblyPath(path) : null;
        }
    }
}

public static class PackageLoader
{
    private const string CoreName = "core";

    /// <summary>
    /// Loads the core and every package found in <paramref name="packagesPath"/> (one folder per
    /// package, holding an assembly with the folder's name), in dependency order.
    /// A package whose dependencies are not all present, whose documents or factory roles are
    /// badly declared, or whose translations cannot be read, is skipped and logged.
    /// </summary>
    /// <param name="refusal">
    /// What the installation has against the documents of a package, or null. A package it refuses is
    /// skipped like a badly declared one, and so are the ones that depend on it.
    /// </param>
    public static IReadOnlyList<LoadedPackage> Load(
        string packagesPath, ILogger logger, Func<IReadOnlyList<DocumentDescription>, string?>? refusal = null)
    {
        var coreAssembly = typeof(PackageAttribute).Assembly;
        var core = PackageManifest.Read(coreAssembly)!;
        var loaded = new List<LoadedPackage> { new(core, [], [], Translations: PackageTranslations.Load(coreAssembly)) };
        var pending = Discover(packagesPath, logger);

        while (pending.Count > 0)
        {
            var ready = pending.FirstOrDefault(p => p.Manifest.DependsOn.All(d => loaded.Any(l => l.Manifest.Name == d)));
            if (ready is null) break;

            pending.Remove(ready);
            if (!TryReadDocuments(ready, out var documents, out var problem)
                || !TryReadFactoryRoles(ready, documents, out var factoryRoles, out problem)
                || !TryReadTranslations(ready, out var translations, out problem)
                || (problem = refusal?.Invoke(documents) ?? "").Length > 0)
            {
                logger.LogWarning("Skipped package {Package}: {Problem}", ready.Manifest.Name, problem);
                ready.Context.Unload();
                continue;
            }

            loaded.Add(new LoadedPackage(ready.Manifest, documents, factoryRoles, ready.Folder, translations));
            logger.LogInformation("Loaded package {Package} {Version}", ready.Manifest.Name, ready.Manifest.Version);
        }

        foreach (var skipped in pending)
        {
            var missing = skipped.Manifest.DependsOn.Where(d => loaded.All(l => l.Manifest.Name != d));
            logger.LogWarning("Skipped package {Package}: missing dependency {Missing}",
                skipped.Manifest.Name, string.Join(", ", missing));
            skipped.Context.Unload();
        }

        return loaded;
    }

    private sealed record Candidate(PackageManifest Manifest, Assembly Assembly, PackageLoadContext Context, string Folder);

    private static List<Candidate> Discover(string packagesPath, ILogger logger)
    {
        var candidates = new List<Candidate>();
        if (!Directory.Exists(packagesPath))
        {
            logger.LogWarning("Packages folder {Path} does not exist; starting with the core only", packagesPath);
            return candidates;
        }

        foreach (var folder in Directory.EnumerateDirectories(packagesPath).Order(StringComparer.Ordinal))
        {
            var assemblyPath = Path.Combine(folder, Path.GetFileName(folder) + ".dll");
            if (!File.Exists(assemblyPath)) continue;

            var context = new PackageLoadContext(Path.GetFullPath(assemblyPath));
            var assembly = context.LoadPackage();
            var manifest = PackageManifest.Read(assembly);
            var problem = manifest is null ? "it has no [assembly: Package] manifest"
                : !DocumentModelBuilder.IsIdentifier(manifest.Name) ? $"'{manifest.Name}' is not a valid package name"
                : manifest.Name == CoreName || candidates.Any(c => c.Manifest.Name == manifest.Name)
                    ? $"another package is already named '{manifest.Name}'"
                : null;

            if (problem is not null)
            {
                logger.LogWarning("Skipped {Assembly}: {Problem}", assemblyPath, problem);
                context.Unload();
                continue;
            }
            candidates.Add(new Candidate(manifest!, assembly, context, Path.GetFullPath(folder)));
        }
        return candidates;
    }

    private static bool TryReadTranslations(Candidate package, out PackageTranslations translations, out string problem)
    {
        translations = PackageTranslations.Empty;
        problem = "";
        try
        {
            translations = PackageTranslations.Load(package.Assembly);
            return true;
        }
        catch (InvalidDataException unreadable)
        {
            problem = unreadable.Message;
            return false;
        }
    }

    /// <summary>
    /// The factory roles a package declares. False, with the reason, when one of them is badly
    /// declared: a name that is not an identifier or is repeated, a document that is not the
    /// package's own, the same document read with two scopes, creating, changing, commenting or
    /// reading the history without reading, or commenting a document that takes neither comments
    /// nor attachments.
    /// </summary>
    private static bool TryReadFactoryRoles(
        Candidate package, List<DocumentDescription> documents, out List<FactoryRole> roles, out string problem)
    {
        roles = [];
        problem = "";
        var own = documents.ToDictionary(d => d.Name);
        var name = package.Manifest.Name;

        foreach (var declared in package.Assembly.GetCustomAttributes<FactoryRoleAttribute>())
        {
            if (!DocumentModelBuilder.IsIdentifier(declared.Name))
                problem = $"factory role '{declared.Name}' does not have a valid name";
            else if (roles.Any(r => r.Name == declared.Name))
                problem = $"factory role '{declared.Name}' is declared more than once";
            else if (declared.ReadAll.Concat(declared.ReadOwn).Concat(declared.Create).Concat(declared.Update).Concat(declared.History)
                .Concat(declared.Comment).FirstOrDefault(d => !own.ContainsKey(d)) is { } foreign)
                problem = $"factory role '{declared.Name}' grants document '{foreign}', which package '{name}' does not declare";
            else if (declared.ReadAll.Intersect(declared.ReadOwn).FirstOrDefault() is { } twice)
                problem = $"factory role '{declared.Name}' reads document '{twice}' with two scopes";
            else if (declared.ReadOwn.FirstOrDefault(d => own[d].IsCatalog) is { } shared)
                problem = $"factory role '{declared.Name}' reads only its own values of catalog '{shared}', and a catalog has none";
            else if (declared.Create.Except(declared.ReadAll).Except(declared.ReadOwn).FirstOrDefault() is { } blind)
                problem = $"factory role '{declared.Name}' creates document '{blind}' without reading it";
            else if (declared.Update.Concat(declared.History).Except(declared.ReadAll).Except(declared.ReadOwn).FirstOrDefault() is { } unseen)
                problem = $"factory role '{declared.Name}' changes document '{unseen}' or reads its history without reading it";
            else if (declared.Comment.Except(declared.ReadAll).Except(declared.ReadOwn).FirstOrDefault() is { } unread)
                problem = $"factory role '{declared.Name}' comments document '{unread}' without reading it";
            else if (declared.Comment.FirstOrDefault(d => !own[d].TakesConversation) is { } mute)
                problem = $"factory role '{declared.Name}' comments document '{mute}', which takes neither comments nor attachments";
            if (problem.Length > 0) return false;

            var grants = new List<Grant>();
            grants.AddRange(declared.ReadAll.Distinct().Select(d => new Grant(PermissionCatalog.ReadOf(own[d]), Grant.All)));
            grants.AddRange(declared.ReadOwn.Distinct().Select(d => new Grant(PermissionCatalog.ReadOf(own[d]), Grant.Own)));
            grants.AddRange(declared.Create.Distinct().Select(d => new Grant(PermissionCatalog.CreateOf(own[d]), Grant.All)));
            grants.AddRange(declared.Update.Distinct().Select(d => new Grant(PermissionCatalog.UpdateOf(own[d]), Grant.All)));
            grants.AddRange(declared.History.Distinct().Select(d => new Grant(PermissionCatalog.HistoryOf(own[d]), Grant.All)));
            grants.AddRange(declared.Comment.Distinct().Select(d => new Grant(PermissionCatalog.CommentOf(own[d]), Grant.All)));
            roles.Add(new FactoryRole(name, declared.Name, declared.Label, grants));
        }
        return true;
    }

    /// <summary>
    /// The documents a package declares. False, with the reason, when one of them is badly
    /// declared or a reference does not point at a catalog of the package.
    /// </summary>
    private static bool TryReadDocuments(Candidate package, out List<DocumentDescription> documents, out string problem)
    {
        documents = [];
        try
        {
            documents = [.. package.Assembly.GetExportedTypes()
                .Where(t => t.GetCustomAttribute<DocumentAttribute>() is not null)
                .Select(t => DocumentModelBuilder.FromType(package.Manifest.Name, t))];
        }
        // Only what is wrong with a catalog or a reference: any other bad declaration stops the start, as it always did.
        catch (DocumentModelBuilder.CatalogDeclarationException badly)
        {
            problem = badly.Message;
            return false;
        }
        problem = DocumentModelBuilder.ReferenceProblem(documents) ?? "";
        return problem.Length == 0;
    }
}
