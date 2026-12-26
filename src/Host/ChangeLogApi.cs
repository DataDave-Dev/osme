// SPDX-License-Identifier: LGPL-3.0-or-later
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Osme.Core.Access;
using Osme.Core.Documents;

namespace Osme.Host;

/// <summary>
/// The change log of the installation, for whoever has its view: the changes of every document,
/// whether the account can read it or not, and their export for whoever also has that permission
/// (change 0-3-1, decisions 7, 8, 15.9 and 15.10). Nothing here changes the log.
/// </summary>
public sealed partial class ChangeLogApi(
    ChangeLog log, IReadOnlyDictionary<string, DocumentDescription> documents, Accounts accounts, DocumentStore store, TimeProvider clock,
    Translations? translations = null)
{
    /// <summary>
    /// What an identifier in the log is shown as: the name of an account, or of a value of a
    /// catalog. Never the identifier itself where a name is known.
    /// </summary>
    public async Task<LogNames> NamesAsync(CancellationToken cancel, string lang = Osme.Core.Packages.PackageTranslations.Spanish)
    {
        var names = new Dictionary<Guid, string>(await accounts.NamesAsync(cancel));
        var untouched = new HashSet<Guid>();
        foreach (var (id, value) in await store.ValueNamesAsync(documents.Values.Where(d => d.IsCatalog), cancel, lang))
        {
            names[id] = value.Name;
            if (value.IsUntouched) untouched.Add(id);
        }
        return new LogNames(names, untouched);
    }

    /// <summary>How many changes the screen shows; to see more one filters or exports.</summary>
    public const int ViewLimit = 100;

    private string CoreText(string lang, string key, string fallback) =>
        translations?.Core.Get(lang, key, fallback) ?? fallback;

    // The names of the IANA list, one way each: the platform keeps in memory every spelling it finds.
    // Next to them it has other files of its own that are not of the list: posix, right and, in some systems, localtime.
    [GeneratedRegex(@"\A(?!posix|right/|localtime\z)[A-Za-z0-9_+-]{1,32}(/[A-Za-z0-9_+-]{1,32}){0,2}\z")]
    private static partial Regex TimeZoneName();

    private static TimeZoneInfo ResolveTimeZone(HttpRequest request, out string tzLabel)
    {
        var raw = request.Query["tz"].ToString();
        if (TimeZoneName().IsMatch(raw) && TimeZoneInfo.TryFindSystemTimeZoneById(raw, out var found) && found.HasIanaId)
        {
            tzLabel = found.Id;
            return found;
        }
        var local = TimeZoneInfo.Local;
        // By its name, which holds all year; its difference today is not the one of half the rows where the clocks change.
        if (local.HasIanaId) tzLabel = local.Id;
        else if (TimeZoneInfo.TryConvertWindowsIdToIanaId(local.Id, out var iana)) tzLabel = iana;
        else
        {
            var offset = local.GetUtcOffset(DateTimeOffset.UtcNow);
            tzLabel = $"UTC{(offset >= TimeSpan.Zero ? "+" : "-")}{offset:hh\\:mm}";
        }
        return local;
    }

    /// <summary>The headings of both exports; the one of the date says the time zone it is in.</summary>
    private string[] TranslatedColumns(string lang, string tzLabel) =>
    [
        CoreText(lang, "changelog.col.date_tz", "Fecha ({tz})").Replace("{tz}", tzLabel),
        CoreText(lang, "changelog.col.account", "Cuenta"),
        CoreText(lang, "changelog.col.document", "Documento"),
        CoreText(lang, "changelog.col.record", "Registro"),
        CoreText(lang, "changelog.col.action", "Acción"),
        CoreText(lang, "changelog.col.field", "Campo"),
        CoreText(lang, "changelog.col.before", "Antes"),
        CoreText(lang, "changelog.col.after", "Después"),
    ];

    private string ActionText(string action, string lang) => action switch
    {
        ChangeLog.Create => CoreText(lang, "changelog.action.create", "Alta"),
        ChangeLog.Update => CoreText(lang, "changelog.action.update", "Edición"),
        ChangeLog.Comment => CoreText(lang, "changelog.action.comment", "Comentario"),
        ChangeLog.Attach => CoreText(lang, "changelog.action.attach", "Adjunto"),
        ChangeLog.Detach => CoreText(lang, "changelog.action.detach", "Adjunto quitado"),
        _ => action,
    };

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

            var lang = RequestLanguage.Resolve(context.Request);
            var entries = await log.ListAsync(filter, ViewLimit, cancel);
            var names = await NamesAsync(cancel, lang);
            return Api.Ok(new
            {
                Entries = entries.Select(entry => new
                {
                    entry.Id, entry.OccurredAt, entry.Action, By = entry.AccountName ?? entry.Username,
                    Document = new { Key = entry.DocumentKey, Label = LabelOf(entry.DocumentKey, lang) },
                    entry.RecordId, Changes = Shown(entry, names, lang),
                }),
                // What the filter offers: every document of the loaded packages.
                Documents = documents.Values.OrderBy(d => d.Key, StringComparer.Ordinal).Select(d => new { d.Key, Label = LabelOf(d.Key, lang) }),
            });
        });

        app.MapGet("/api/change-log/export", (HttpContext context) =>
        {
            if (AccessApi.RefuseWithout(context, PermissionCatalog.ChangeLog) is { } withoutView) return withoutView;
            if (AccessApi.RefuseWithout(context, PermissionCatalog.ChangeLogExport) is { } withoutExport) return withoutExport;
            if (!TryFilter(context.Request, out var filter, out var errors)) return Api.Invalid(errors);

            var lang = RequestLanguage.Resolve(context.Request);
            var tz = ResolveTimeZone(context.Request, out var tzLabel);
            var now = TimeZoneInfo.ConvertTime(clock.GetUtcNow(), tz);
            var fileName = CoreText(lang, "changelog.export.filename", "bitacora");
            var name = $"{fileName}-{now:yyyy-MM-dd}.csv";
            return Results.Stream(output => WriteCsvAsync(output, filter, lang, tz, tzLabel, context.RequestAborted), "text/csv; charset=utf-8", name);
        });

        // The same rows as the CSV, as a formatted workbook for whoever reads them (decision 17).
        app.MapGet("/api/change-log/export.xlsx", (HttpContext context) =>
        {
            if (AccessApi.RefuseWithout(context, PermissionCatalog.ChangeLog) is { } withoutView) return withoutView;
            if (AccessApi.RefuseWithout(context, PermissionCatalog.ChangeLogExport) is { } withoutExport) return withoutExport;
            if (!TryFilter(context.Request, out var filter, out var errors)) return Api.Invalid(errors);

            var lang = RequestLanguage.Resolve(context.Request);
            var tz = ResolveTimeZone(context.Request, out var tzLabel);
            var now = TimeZoneInfo.ConvertTime(clock.GetUtcNow(), tz);
            var fileName = CoreText(lang, "changelog.export.filename", "bitacora");
            var sheetName = CoreText(lang, "changelog.export.sheet_name", "Bitácora");
            var sheetTitle = CoreText(lang, "changelog.export.sheet_title", "Bitácora de cambios");
            var generated = CoreText(lang, "changelog.export.generated", "Generado: {date} ({tz})")
                .Replace("{date}", now.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture))
                .Replace("{tz}", tzLabel);
            var heading = new XlsxHeading(sheetName, sheetTitle, [Filtered(filter, lang, tz), generated], Logo);
            XlsxColumn[] columns = [.. TranslatedColumns(lang, tzLabel).Select((header, i) => new XlsxColumn(header, Widths[i], IsDate: i == 0))];
            return Results.Stream(
                output => Xlsx.WriteAsync(output, heading, columns, RowsAsync(filter, lang, tz, context.RequestAborted), context.RequestAborted),
                Xlsx.ContentType, $"{fileName}-{now:yyyy-MM-dd}.xlsx");
        });
    }

    /// <summary>
    /// The changes of an entry as a person reads them: the label of each field and the text of
    /// each option, not their internal values. What no loaded document explains goes as it was stored.
    /// </summary>
    public IEnumerable<ShownChange> Shown(
        ChangeLogEntry entry, LogNames names, string lang = Osme.Core.Packages.PackageTranslations.Spanish)
    {
        // What the core itself writes about a conversation is no field of the document (change 0-3-3, decision 22).
        if (entry.Action == ChangeLog.Comment)
            return entry.Changes.Select(change => new ShownChange(
                change.Field, CoreText(lang, "changelog.comment.label", "Comentario"), null,
                change.New == ChangeLog.InternalNote ? CoreText(lang, "changelog.comment.internal", "Nota interna") : CoreText(lang, "changelog.comment.public", "Público")));
        if (entry.Action is ChangeLog.Attach or ChangeLog.Detach)
            return entry.Changes.Select(change => new ShownChange(
                change.Field, CoreText(lang, "changelog.attachment.label", "Adjunto"), FileText(change.Old, change.Size, lang), FileText(change.New, change.Size, lang)));

        var rawDocument = documents.GetValueOrDefault(entry.DocumentKey);
        var document = rawDocument is not null && translations is not null ? translations.TranslateDocument(rawDocument, lang) : rawDocument;
        var fields = document?.Fields.ToDictionary(f => f.Name);
        return entry.Changes.Select(change =>
        {
            // What the engine keeps of a value of a catalog is no field of its document (change 0-3-2, decision 18).
            if (document?.IsCatalog == true && CatalogLabelKey(change.Field) is { } key)
                return new ShownChange(change.Field, CoreText(lang, key, change.Field), YesOrNo(change.Old, lang), YesOrNo(change.New, lang));
            var field = fields?.GetValueOrDefault(change.Field);
            // A factory value nobody renamed only ever had one name: it is told as it is shown everywhere else.
            if (document?.IsCatalog == true && change.Field == DocumentModelBuilder.Name && names.Untouched.Contains(entry.RecordId))
                return new ShownChange(change.Field, field?.Label ?? change.Field, change.Old, names.All[entry.RecordId]);
            // A field a reference took the place of reads as that reference does now (change 0-3-2, decision 21).
            if (field is null && document?.Fields.FirstOrDefault(f => f.Replaces == change.Field) is { } now)
                return new ShownChange(change.Field, now.Label, Before(now, change.Old, lang), Before(now, change.New, lang));
            return new ShownChange(
                change.Field, field?.Label ?? change.Field, Text(field, change.Old, names.All), Text(field, change.New, names.All));
        });
    }

    private static string? CatalogLabelKey(string field) => field switch
    {
        DocumentModelBuilder.IsActive => "catalog.is_active",
        DocumentModelBuilder.IsDefault => "catalog.is_default",
        DocumentModelBuilder.Position => "catalog.position",
        _ => null,
    };

    /// <summary>
    /// An option of a field that is gone, by the name the factory value that stands for it was
    /// born with; what no factory value stands for, as it was stored.
    /// </summary>
    private string? Before(FieldDescription reference, string? option, string lang)
    {
        if (option is null) return null;
        var catalog = documents.GetValueOrDefault(reference.Reference!);
        var fv = catalog?.Catalog?.FactoryValues.FirstOrDefault(v => v.Replaces == option);
        if (fv is null || catalog is null) return option;
        return translations?.For(catalog.Package).Get(lang, $"docs.{catalog.Name}.values.{fv.Key}", fv.Name) ?? fv.Name;
    }

    /// <summary>A yes or a no as a person reads it; a place in the order stays the number it is.</summary>
    private string? YesOrNo(string? value, string lang) => value switch
    {
        "true" => CoreText(lang, "boolean.yes", "Sí"),
        "false" => CoreText(lang, "boolean.no", "No"),
        _ => value,
    };

    private static string? Text(FieldDescription? field, string? value, IReadOnlyDictionary<Guid, string> names) =>
        value is null ? null
        : field?.Type is FieldType.Account or FieldType.Reference ? Guid.TryParse(value, out var id) && names.TryGetValue(id, out var name) ? name : value
        : field?.Options?.FirstOrDefault(o => o.Value == value)?.Label ?? value;

    /// <summary>The name of a file with its size as a person reads it: "captura.png (47 KB)".</summary>
    private static string? FileText(string? name, long? bytes, string lang) => (name, bytes) switch
    {
        (null, _) => null,
        (_, null) => name,
        (_, < 1024) => $"{name} ({bytes} B)",
        (_, < 1024 * 1024) => string.Create(CultureInfo.GetCultureInfo(lang), $"{name} ({bytes / 1024.0:#,0.#} KB)"),
        _ => string.Create(CultureInfo.GetCultureInfo(lang), $"{name} ({bytes / (1024.0 * 1024):#,0.#} MB)"),
    };

    private string LabelOf(string documentKey, string lang) =>
        documents.GetValueOrDefault(documentKey) is { } d
            ? translations?.DocumentLabel(d, lang) ?? d.Label
            : documentKey;

    private async Task WriteCsvAsync(Stream output, ChangeLogFilter filter, string lang, TimeZoneInfo tz, string tzLabel, CancellationToken cancel)
    {
        // With the byte order mark: without it a spreadsheet reads the accents wrong.
        await using var writer = new StreamWriter(output, new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
        await writer.WriteAsync(Row(TranslatedColumns(lang, tzLabel)));
        // The names are asked for once, before the log starts to be read: nothing else takes a
        // connection while the file travels.
        var names = await NamesAsync(cancel, lang);
        await foreach (var entry in log.StreamAsync(filter, null, cancel))
        {
            var localTime = TimeZoneInfo.ConvertTime(entry.OccurredAt, tz);
            string[] start =
            [
                localTime.ToString("yyyy-MM-dd'T'HH:mm:sszzz", CultureInfo.InvariantCulture),
                entry.AccountName ?? entry.Username ?? "", LabelOf(entry.DocumentKey, lang), entry.RecordId.ToString(),
                ActionText(entry.Action, lang),
            ];
            var changes = Shown(entry, names, lang).ToList();
            // A movement that changed no field still happened: it gets its row.
            if (changes.Count == 0) await writer.WriteAsync(Row([.. start, "", "", ""]));
            foreach (var change in changes)
                await writer.WriteAsync(Row([.. start, change.Label, change.Old ?? "", change.New ?? ""]));
        }
    }

    /// <summary>What the filters left in, in words, for whoever opens the file later.</summary>
    private string Filtered(ChangeLogFilter filter, string lang, TimeZoneInfo tz)
    {
        var parts = new List<string>
        {
            filter.DocumentKey is { } key
                ? CoreText(lang, "changelog.export.one_document", "Documento: {doc}").Replace("{doc}", LabelOf(key, lang))
                : CoreText(lang, "changelog.export.all_documents", "Todos los documentos"),
        };
        if (filter.From is { } from)
            parts.Add(CoreText(lang, "changelog.export.since", "desde {date}")
                .Replace("{date}", TimeZoneInfo.ConvertTime(from, tz).ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture)));
        if (filter.To is { } to)
            parts.Add(CoreText(lang, "changelog.export.until", "hasta {date}")
                .Replace("{date}", TimeZoneInfo.ConvertTime(to, tz).ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture)));
        return string.Join(", ", parts);
    }

    /// <summary>One row per changed field, newest first, in the order of <see cref="TranslatedColumns"/>; the instant as an instant.</summary>
    private async IAsyncEnumerable<IReadOnlyList<object?>> RowsAsync(
        ChangeLogFilter filter, string lang, TimeZoneInfo tz, [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancel)
    {
        var names = await NamesAsync(cancel, lang);
        await foreach (var entry in log.StreamAsync(filter, null, cancel))
        {
            object?[] start =
            [
                TimeZoneInfo.ConvertTime(entry.OccurredAt, tz), entry.AccountName ?? entry.Username, LabelOf(entry.DocumentKey, lang), entry.RecordId.ToString(),
                ActionText(entry.Action, lang),
            ];
            var changes = Shown(entry, names, lang).ToList();
            if (changes.Count == 0) yield return [.. start, null, null, null];
            foreach (var change in changes) yield return [.. start, change.Label, change.Old, change.New];
        }
    }

    private static string Row(IEnumerable<string> cells) => string.Join(',', cells.Select(Cell)) + "\r\n";

    // Spaces and quotes before the sign do not count: there are sheets that skip them.
    [GeneratedRegex("((?:\\A|[;\t\r\n])[\\s\"-[\t\r\n]]*)(?=[=+@-])")]
    private static partial Regex FormulaStart();

    /// <summary>
    /// Every cell quoted. What a spreadsheet would run as a formula gets an apostrophe in front:
    /// these values were typed by any account and are opened by whoever audits. So does what would
    /// start a cell if the sheet splits by semicolons or tabs: the quotes stop holding it together.
    /// </summary>
    public static string Cell(string value)
    {
        value = FormulaStart().Replace(value, "$1'");
        if (value.Length > 0 && value[0] is '\t' or '\r') value = "'" + value;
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

/// <summary>
/// What the identifiers in the log are shown as, and which of them are factory values nobody has
/// renamed: those are named in the language of whoever reads.
/// </summary>
public sealed record LogNames(IReadOnlyDictionary<Guid, string> All, IReadOnlySet<Guid> Untouched);

/// <summary>A changed field as it is shown: its label and the texts before and after.</summary>
public sealed record ShownChange(string Field, string Label, string? Old, string? New);
