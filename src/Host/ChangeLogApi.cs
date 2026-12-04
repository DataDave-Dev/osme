// SPDX-License-Identifier: LGPL-3.0-or-later
using System.Globalization;
using System.Text;
using Osme.Core.Access;
using Osme.Core.Documents;

namespace Osme.Host;

/// <summary>
/// The change log of the installation, for whoever has its view: the changes of every document,
/// whether the account can read it or not, and their export for whoever also has that permission
/// (change 0-3-1, decisions 7, 8, 15.9 and 15.10). Nothing here changes the log.
/// </summary>
public sealed class ChangeLogApi(
    ChangeLog log, IReadOnlyDictionary<string, DocumentDescription> documents, Accounts accounts, DocumentStore store, TimeProvider clock)
{
    /// <summary>
    /// What an identifier in the log is shown as: the name of an account, or of a value of a
    /// catalog. Never the identifier itself where a name is known.
    /// </summary>
    public async Task<IReadOnlyDictionary<Guid, string>> NamesAsync(CancellationToken cancel)
    {
        var names = new Dictionary<Guid, string>(await accounts.NamesAsync(cancel));
        foreach (var (id, name) in await store.ValueNamesAsync(documents.Values.Where(d => d.IsCatalog), cancel)) names[id] = name;
        return names;
    }

    /// <summary>How many changes the screen shows; to see more one filters or exports.</summary>
    public const int ViewLimit = 100;

    // ponytail: the texts of the file live here until translation exists (change c0-4-1), like the
    // labels of the documents.
    private static readonly string[] Columns = ["Fecha", "Cuenta", "Documento", "Registro", "Acción", "Campo", "Antes", "Después"];
    private static readonly Dictionary<string, string> Actions = new()
    {
        [ChangeLog.Create] = "Alta", [ChangeLog.Update] = "Edición",
        [ChangeLog.Comment] = "Comentario", [ChangeLog.Attach] = "Adjunto", [ChangeLog.Detach] = "Adjunto quitado",
    };
    private const string CommentLabel = "Comentario";
    private const string AttachmentLabel = "Adjunto";
    private const string InternalNote = "Nota interna";
    private const string PublicComment = "Público";
    private const string FileName = "bitacora";
    private const string SheetTitle = "Bitácora de cambios";
    private const string SheetName = "Bitácora";
    private const string Generated = "Generado: {0:yyyy-MM-dd HH:mm} UTC";
    private const string AllDocuments = "Todos los documentos";
    private const string OneDocument = "Documento: {0}";
    private const string Since = "desde {0:yyyy-MM-dd HH:mm} UTC";
    private const string Until = "hasta {0:yyyy-MM-dd HH:mm} UTC";
    private const string DateColumn = "Fecha (UTC)";

    // Widths in characters, in the order of Columns: the two values that changed take what is left.
    private static readonly double[] Widths = [28, 24, 18, 38, 12, 20, 44, 44];

    /// <summary>
    /// What the core exports is headed by the logo of OSME; what a module exports, by its own
    /// (David De Leon, 2026-12-01). The change log belongs to the core.
    /// </summary>
    private static readonly XlsxImage Logo = ReadLogo();

    private static XlsxImage ReadLogo()
    {
        using var stream = typeof(ChangeLogApi).Assembly.GetManifestResourceStream("osme-logo-dark.png")
            ?? throw new InvalidOperationException("The logo of OSME is missing from the server.");
        using var bytes = new MemoryStream();
        stream.CopyTo(bytes);
        var png = bytes.ToArray();
        // A PNG says its size right after its signature: width and height, four bytes each, big endian.
        int At(int offset) => System.Buffers.Binary.BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(offset, 4));
        return new XlsxImage(png, At(16), At(20));
    }

    public void MapRoutes(WebApplication app)
    {
        app.MapGet("/api/change-log", async (HttpContext context, CancellationToken cancel) =>
        {
            if (AccessApi.RefuseWithout(context, PermissionCatalog.ChangeLog) is { } refusal) return refusal;
            if (!TryFilter(context.Request, out var filter, out var errors)) return Api.Invalid(errors);

            var entries = await log.ListAsync(filter, ViewLimit, cancel);
            var names = await NamesAsync(cancel);
            return Api.Ok(new
            {
                Entries = entries.Select(entry => new
                {
                    entry.Id, entry.OccurredAt, entry.Action, By = entry.AccountName ?? entry.Username,
                    Document = new { Key = entry.DocumentKey, Label = LabelOf(entry.DocumentKey) },
                    entry.RecordId, Changes = Shown(entry, names),
                }),
                // What the filter offers: every document of the loaded packages.
                Documents = documents.Values.OrderBy(d => d.Key, StringComparer.Ordinal).Select(d => new { d.Key, d.Label }),
            });
        });

        app.MapGet("/api/change-log/export", (HttpContext context) =>
        {
            if (AccessApi.RefuseWithout(context, PermissionCatalog.ChangeLog) is { } withoutView) return withoutView;
            if (AccessApi.RefuseWithout(context, PermissionCatalog.ChangeLogExport) is { } withoutExport) return withoutExport;
            if (!TryFilter(context.Request, out var filter, out var errors)) return Api.Invalid(errors);

            // Written as it is read: everything that matches the filters, with no cap (decision 15.9).
            var name = $"{FileName}-{clock.GetUtcNow():yyyy-MM-dd}.csv";
            return Results.Stream(output => WriteCsvAsync(output, filter, context.RequestAborted), "text/csv; charset=utf-8", name);
        });

        // The same rows as the CSV, as a formatted workbook for whoever reads them (decision 17).
        app.MapGet("/api/change-log/export.xlsx", (HttpContext context) =>
        {
            if (AccessApi.RefuseWithout(context, PermissionCatalog.ChangeLog) is { } withoutView) return withoutView;
            if (AccessApi.RefuseWithout(context, PermissionCatalog.ChangeLogExport) is { } withoutExport) return withoutExport;
            if (!TryFilter(context.Request, out var filter, out var errors)) return Api.Invalid(errors);

            var now = clock.GetUtcNow();
            var heading = new XlsxHeading(SheetName, SheetTitle, [Filtered(filter), string.Format(CultureInfo.InvariantCulture, Generated, now)], Logo);
            XlsxColumn[] columns = [.. Columns.Select((header, i) => new XlsxColumn(i == 0 ? DateColumn : header, Widths[i], IsDate: i == 0))];
            return Results.Stream(
                output => Xlsx.WriteAsync(output, heading, columns, RowsAsync(filter, context.RequestAborted), context.RequestAborted),
                Xlsx.ContentType, $"{FileName}-{now:yyyy-MM-dd}.xlsx");
        });
    }

    /// <summary>
    /// The changes of an entry as a person reads them: the label of each field and the text of
    /// each option, not their internal values. What no loaded document explains goes as it was stored.
    /// </summary>
    public IEnumerable<ShownChange> Shown(ChangeLogEntry entry, IReadOnlyDictionary<Guid, string> names)
    {
        // What the core itself writes about a conversation is no field of the document (change 0-3-3, decision 22).
        if (entry.Action == ChangeLog.Comment)
            return entry.Changes.Select(change => new ShownChange(
                change.Field, CommentLabel, null, change.New == ChangeLog.InternalNote ? InternalNote : PublicComment));
        if (entry.Action is ChangeLog.Attach or ChangeLog.Detach)
            return entry.Changes.Select(change => new ShownChange(
                change.Field, AttachmentLabel, FileText(change.Old, change.Size), FileText(change.New, change.Size)));

        var document = documents.GetValueOrDefault(entry.DocumentKey);
        var fields = document?.Fields.ToDictionary(f => f.Name);
        return entry.Changes.Select(change =>
        {
            // What the engine keeps of a value of a catalog is no field of its document (change 0-3-2, decision 18).
            if (document?.IsCatalog == true && CatalogLabels.TryGetValue(change.Field, out var label))
                return new ShownChange(change.Field, label, YesOrNo(change.Old), YesOrNo(change.New));
            var field = fields?.GetValueOrDefault(change.Field);
            // A field a reference took the place of reads as that reference does now (change 0-3-2, decision 21).
            if (field is null && document?.Fields.FirstOrDefault(f => f.Replaces == change.Field) is { } now)
                return new ShownChange(change.Field, now.Label, Before(now, change.Old), Before(now, change.New));
            return new ShownChange(
                change.Field, field?.Label ?? change.Field, Text(field, change.Old, names), Text(field, change.New, names));
        });
    }

    // ponytail: fixed here like every other text of the server, until the texts move out of the code (change 0-4-1).
    private static readonly Dictionary<string, string> CatalogLabels = new()
    {
        [DocumentModelBuilder.IsActive] = "Activo",
        [DocumentModelBuilder.IsDefault] = "Predeterminado",
        [DocumentModelBuilder.Position] = "Lugar",
    };

    /// <summary>
    /// An option of a field that is gone, by the name the factory value that stands for it was
    /// born with; what no factory value stands for, as it was stored.
    /// </summary>
    private string? Before(FieldDescription reference, string? option) =>
        option is null ? null
        : documents.GetValueOrDefault(reference.Reference!)?.Catalog?.FactoryValues.FirstOrDefault(v => v.Replaces == option)?.Name ?? option;

    /// <summary>A yes or a no as a person reads it; a place in the order stays the number it is.</summary>
    private static string? YesOrNo(string? value) => value switch { "true" => "Sí", "false" => "No", _ => value };

    private static string? Text(FieldDescription? field, string? value, IReadOnlyDictionary<Guid, string> names) =>
        value is null ? null
        : field?.Type is FieldType.Account or FieldType.Reference ? Guid.TryParse(value, out var id) && names.TryGetValue(id, out var name) ? name : value
        : field?.Options?.FirstOrDefault(o => o.Value == value)?.Label ?? value;

    /// <summary>The name of a file with its size as a person reads it: "captura.png (47 KB)".</summary>
    private static string? FileText(string? name, long? bytes) => (name, bytes) switch
    {
        (null, _) => null,
        (_, null) => name,
        (_, < 1024) => $"{name} ({bytes} B)",
        (_, < 1024 * 1024) => string.Create(CultureInfo.InvariantCulture, $"{name} ({bytes / 1024.0:0.#} KB)"),
        _ => string.Create(CultureInfo.InvariantCulture, $"{name} ({bytes / (1024.0 * 1024):0.#} MB)"),
    };

    private string LabelOf(string documentKey) => documents.GetValueOrDefault(documentKey)?.Label ?? documentKey;

    private async Task WriteCsvAsync(Stream output, ChangeLogFilter filter, CancellationToken cancel)
    {
        // With the byte order mark: without it a spreadsheet reads the accents wrong.
        await using var writer = new StreamWriter(output, new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
        await writer.WriteAsync(Row(Columns));
        // The names are asked for once, before the log starts to be read: nothing else takes a
        // connection while the file travels.
        var names = await NamesAsync(cancel);
        await foreach (var entry in log.StreamAsync(filter, null, cancel))
        {
            string[] start =
            [
                entry.OccurredAt.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture),
                entry.AccountName ?? entry.Username ?? "", LabelOf(entry.DocumentKey), entry.RecordId.ToString(),
                Actions.GetValueOrDefault(entry.Action, entry.Action),
            ];
            var changes = Shown(entry, names).ToList();
            // A movement that changed no field still happened: it gets its row.
            if (changes.Count == 0) await writer.WriteAsync(Row([.. start, "", "", ""]));
            foreach (var change in changes)
                await writer.WriteAsync(Row([.. start, change.Label, change.Old ?? "", change.New ?? ""]));
        }
    }

    /// <summary>What the filters left in, in words, for whoever opens the file later.</summary>
    private string Filtered(ChangeLogFilter filter)
    {
        var parts = new List<string> { filter.DocumentKey is { } key ? string.Format(OneDocument, LabelOf(key)) : AllDocuments };
        if (filter.From is { } from) parts.Add(string.Format(CultureInfo.InvariantCulture, Since, from.UtcDateTime));
        if (filter.To is { } to) parts.Add(string.Format(CultureInfo.InvariantCulture, Until, to.UtcDateTime));
        return string.Join(", ", parts);
    }

    /// <summary>One row per changed field, newest first, in the order of <see cref="Columns"/>; the instant as an instant.</summary>
    private async IAsyncEnumerable<IReadOnlyList<object?>> RowsAsync(
        ChangeLogFilter filter, [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancel)
    {
        var names = await NamesAsync(cancel);
        await foreach (var entry in log.StreamAsync(filter, null, cancel))
        {
            object?[] start =
            [
                entry.OccurredAt, entry.AccountName ?? entry.Username, LabelOf(entry.DocumentKey), entry.RecordId.ToString(),
                Actions.GetValueOrDefault(entry.Action, entry.Action),
            ];
            var changes = Shown(entry, names).ToList();
            if (changes.Count == 0) yield return [.. start, null, null, null];
            foreach (var change in changes) yield return [.. start, change.Label, change.Old, change.New];
        }
    }

    private static string Row(IEnumerable<string> cells) => string.Join(',', cells.Select(Cell)) + "\r\n";

    /// <summary>
    /// Every cell quoted. What a spreadsheet would run as a formula gets an apostrophe in front:
    /// these values were typed by any account and are opened by whoever audits.
    /// </summary>
    internal static string Cell(string value)
    {
        if (value.Length > 0 && value[0] is '=' or '+' or '-' or '@' or '\t' or '\r') value = "'" + value;
        return "\"" + value.Replace("\"", "\"\"") + "\"";
    }

    /// <summary>The filters of the screen: a document and two instants, each one optional.</summary>
    private static bool TryFilter(HttpRequest request, out ChangeLogFilter filter, out List<FieldError> errors)
    {
        errors = [];
        var document = request.Query["document"].ToString();
        var from = Instant(request, "from", errors);
        var to = Instant(request, "to", errors);
        filter = new ChangeLogFilter(document.Length == 0 ? null : document, null, from, to);
        return errors.Count == 0;
    }

    private static DateTimeOffset? Instant(HttpRequest request, string name, List<FieldError> errors)
    {
        var text = request.Query[name].ToString();
        if (text.Length == 0) return null;
        if (DateTimeOffset.TryParseExact(text, "O", CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var instant)
            || DateTimeOffset.TryParseExact(text, "yyyy-MM-dd'T'HH:mm:ss.FFFFFFFK", CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out instant))
            return instant;
        errors.Add(new FieldError(name, DocumentValidator.InvalidFormat));
        return null;
    }
}

/// <summary>A changed field as it is shown: its label and the texts before and after.</summary>
public sealed record ShownChange(string Field, string Label, string? Old, string? New);
