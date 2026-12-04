// SPDX-License-Identifier: LGPL-3.0-or-later
using Osme.Core.Documents;
using Osme.Core.Packages;

namespace Osme.Core.Access;

/// <summary>A permission with its scope: <c>all</c>, or <c>own</c> for reading only one's own records.</summary>
public sealed record Grant(string Key, string Scope)
{
    public const string All = "all";
    public const string Own = "own";
}

/// <summary>A role a package brings: it becomes a row of core.role the first time the package loads.</summary>
public sealed record FactoryRole(string Package, string Name, string Label, IReadOnlyList<Grant> Grants)
{
    /// <summary>How the role is remembered once created, whatever the customer renames it to.</summary>
    public string Origin => $"{Package}.{Name}";
}

/// <param name="Comment">Null for a document that takes neither comments nor attachments: there is nothing to grant.</param>
/// <param name="ReadOwn">Whether reading it takes the scope <c>own</c>. Not a catalog: its values are of nobody (change 0-3-2, decision 16.21).</param>
public sealed record CatalogDocument(
    string Key, string Label, string Read, string Create, string Update, string History, string? Comment = null, bool ReadOwn = true);

/// <summary>
/// A permission another one cannot be saved without, the code a role is refused with when it
/// is missing, and what the refusal names.
/// </summary>
public sealed record Requirement(string Permission, string Code, string Names);

public sealed record CatalogPackage(string Name, string Label, IReadOnlyList<CatalogDocument> Documents);

/// <summary>
/// Everything a role can grant: the views of the core, the permission to export the change log
/// and, for each document of the loaded packages, one permission per action of the document
/// API. No package writes these.
/// </summary>
public sealed class PermissionCatalog
{
    public const string Users = "core.users";
    public const string Roles = "core.roles";
    public const string AccessSettings = "core.access_settings";

    public const string ChangeLog = "core.change_log";
    public const string ChangeLogExport = "core.change_log_export";

    /// <summary>What the core grants, each with a single checkbox. Exporting is not a view: it needs the change log one.</summary>
    public static readonly IReadOnlyList<string> CoreViews = [Users, Roles, AccessSettings, ChangeLog, ChangeLogExport];

    private const string ReadAction = "read";
    private const string CreateAction = "create";
    private const string UpdateAction = "update";
    private const string HistoryAction = "history";
    private const string CommentAction = "comment";

    private readonly HashSet<string> _keys = [.. CoreViews];
    private readonly HashSet<string> _reads = [];
    private readonly Dictionary<string, Requirement> _requirements = new()
    {
        [ChangeLogExport] = new Requirement(ChangeLog, "export_without_view", ChangeLogExport),
    };

    public PermissionCatalog(IEnumerable<LoadedPackage> packages)
    {
        Packages = [.. packages
            .Where(p => p.Documents.Count > 0)
            .OrderBy(p => p.Manifest.Name, StringComparer.Ordinal)
            .Select(p => new CatalogPackage(p.Manifest.Name, p.Manifest.Label,
                [.. p.Documents.OrderBy(d => d.Key, StringComparer.Ordinal)
                    .Select(d => new CatalogDocument(
                        d.Key, d.Label, ReadOf(d.Key), CreateOf(d.Key), UpdateOf(d.Key), HistoryOf(d.Key),
                        d.TakesConversation ? CommentOf(d.Key) : null, ReadOwn: !d.IsCatalog))]))];

        foreach (var document in Packages.SelectMany(p => p.Documents))
        {
            _keys.Add(document.Read);
            if (document.ReadOwn) _reads.Add(document.Read);
            // Whatever is done to a document requires seeing it, at least one's own.
            foreach (var (action, key) in new[]
                { (CreateAction, document.Create), (UpdateAction, document.Update), (HistoryAction, document.History), (CommentAction, document.Comment) })
            {
                if (key is null) continue;
                _keys.Add(key);
                _requirements[key] = new Requirement(document.Read, $"{action}_without_read", document.Key);
            }
        }
        All = [.. _keys.Select(key => new Grant(key, Grant.All))];
    }

    /// <summary>Packages with at least one document, by name.</summary>
    public IReadOnlyList<CatalogPackage> Packages { get; }

    /// <summary>The whole catalog with the widest scope: what the administrator has.</summary>
    public IReadOnlyList<Grant> All { get; }

    public static string ReadOf(string documentKey) => $"{documentKey}.{ReadAction}";
    public static string CreateOf(string documentKey) => $"{documentKey}.{CreateAction}";

    public static string UpdateOf(string documentKey) => $"{documentKey}.{UpdateAction}";
    public static string HistoryOf(string documentKey) => $"{documentKey}.{HistoryAction}";

    /// <summary>Publishing comments, attaching files and removing one's own (change 0-3-3, decision 6).</summary>
    public static string CommentOf(string documentKey) => $"{documentKey}.{CommentAction}";

    public static string ReadOf(DocumentDescription document) => ReadOf(document.Key);
    public static string CreateOf(DocumentDescription document) => CreateOf(document.Key);
    public static string UpdateOf(DocumentDescription document) => UpdateOf(document.Key);
    public static string HistoryOf(DocumentDescription document) => HistoryOf(document.Key);
    public static string CommentOf(DocumentDescription document) => CommentOf(document.Key);

    public bool Contains(string key) => _keys.Contains(key);

    /// <summary>Whether the permission is one of reading a document that is no catalog, the only kind that takes the scope <c>own</c>.</summary>
    public bool IsRead(string key) => _reads.Contains(key);

    /// <summary>What a permission cannot be saved without, or null when it stands alone.</summary>
    public Requirement? RequirementOf(string key) => _requirements.GetValueOrDefault(key);
}
