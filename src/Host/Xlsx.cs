// SPDX-License-Identifier: LGPL-3.0-or-later
using System.Globalization;
using System.IO.Compression;
using System.Security;
using System.Text;

namespace Osme.Host;

/// <summary>A column of a sheet: its header, its width in characters and how its cells are shown.</summary>
public sealed record XlsxColumn(string Header, double Width, bool IsDate = false);

/// <summary>
/// What a sheet says above its table: the brand of where it was exported from, a title and a
/// few lines under it.
/// </summary>
/// <param name="Logo">A PNG for a dark background, with its size in pixels; none shows no image.</param>
public sealed record XlsxHeading(string SheetName, string Title, IReadOnlyList<string> Lines, XlsxImage? Logo);

public sealed record XlsxImage(byte[] Png, int Width, int Height);

/// <summary>
/// Writes a workbook of one formatted sheet with what .NET brings: an .xlsx is a zip of XML
/// (change 0-3-1, decision 17). The rows are written as they are read, so a table of any size
/// never sits whole in memory. Every text is an inline string: nothing a person typed can become
/// a formula. Colours are the ones of the brand (documents/arquitectura/interfaz.md, section 2).
/// </summary>
public static class Xlsx
{
    public const string ContentType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";

    private const string Main = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
    private const string Relationships = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
    private const string PackageRelationships = "http://schemas.openxmlformats.org/package/2006/relationships";

    // Brand and neutrals, as ARGB.
    private const string PetrolDeep = "FF04323F";
    private const string Petrol = "FF074D63";
    private const string OnPetrolSoft = "FFD3E6EB";
    private const string Ink = "FF10262E";
    private const string RowLine = "FFE6ECEE";
    private const string Page = "FFF3F6F7";

    // Indexes into cellXfs of the styles below.
    private const int Band = 1, Title = 2, Line = 3, Header = 4, Text = 5, Date = 6, TextZebra = 7, DateZebra = 8;

    private const int BandRows = 3;
    private const int HeaderRow = BandRows + 2;
    private const double BandRowHeight = 24;
    private const int LogoHeight = 48;
    private const int EmuPerPixel = 9525;

    // The first day a spreadsheet counts from.
    private static readonly DateTime Epoch = new(1899, 12, 30, 0, 0, 0, DateTimeKind.Utc);

    /// <summary>A cell of a row: a text, an instant (shown as a date in UTC) or nothing.</summary>
    public static async Task WriteAsync(
        Stream output, XlsxHeading heading, IReadOnlyList<XlsxColumn> columns, IAsyncEnumerable<IReadOnlyList<object?>> rows,
        CancellationToken cancel)
    {
        // The zip writes some of its pieces without waiting, which the server does not allow on a
        // response: they are gathered here and sent on, waiting, every few rows.
        await using var gathered = new Gathered(output);
        await using (var zip = await ZipArchive.CreateAsync(gathered, ZipArchiveMode.Create, leaveOpen: true, entryNameEncoding: null, cancel))
            await PartsAsync(zip, gathered, heading, columns, rows, cancel);
        await gathered.SendAsync(cancel);
    }

    private static async Task PartsAsync(
        ZipArchive zip, Gathered gathered, XlsxHeading heading, IReadOnlyList<XlsxColumn> columns,
        IAsyncEnumerable<IReadOnlyList<object?>> rows, CancellationToken cancel)
    {
        var hasLogo = heading.Logo is not null;

        await PartAsync(zip, "[Content_Types].xml", $"""
            <?xml version="1.0" encoding="UTF-8" standalone="yes"?>
            <Types xmlns="http://schemas.openxmlformats.org/package/2006/content-types">
            <Default Extension="rels" ContentType="application/vnd.openxmlformats-package.relationships+xml"/>
            <Default Extension="xml" ContentType="application/xml"/>
            <Default Extension="png" ContentType="image/png"/>
            <Override PartName="/xl/workbook.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml"/>
            <Override PartName="/xl/worksheets/sheet1.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml"/>
            <Override PartName="/xl/styles.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.styles+xml"/>
            <Override PartName="/xl/drawings/drawing1.xml" ContentType="application/vnd.openxmlformats-officedocument.drawing+xml"/>
            </Types>
            """, cancel);
        await PartAsync(zip, "_rels/.rels", $"""
            <?xml version="1.0" encoding="UTF-8" standalone="yes"?>
            <Relationships xmlns="{PackageRelationships}">
            <Relationship Id="rId1" Type="{Relationships}/officeDocument" Target="xl/workbook.xml"/>
            </Relationships>
            """, cancel);
        await PartAsync(zip, "xl/workbook.xml", $"""
            <?xml version="1.0" encoding="UTF-8" standalone="yes"?>
            <workbook xmlns="{Main}" xmlns:r="{Relationships}">
            <sheets><sheet name="{Escape(SheetName(heading.SheetName))}" sheetId="1" r:id="rId1"/></sheets>
            </workbook>
            """, cancel);
        await PartAsync(zip, "xl/_rels/workbook.xml.rels", $"""
            <?xml version="1.0" encoding="UTF-8" standalone="yes"?>
            <Relationships xmlns="{PackageRelationships}">
            <Relationship Id="rId1" Type="{Relationships}/worksheet" Target="worksheets/sheet1.xml"/>
            <Relationship Id="rId2" Type="{Relationships}/styles" Target="styles.xml"/>
            </Relationships>
            """, cancel);
        await PartAsync(zip, "xl/styles.xml", Styles, cancel);
        await PartAsync(zip, "xl/worksheets/_rels/sheet1.xml.rels", $"""
            <?xml version="1.0" encoding="UTF-8" standalone="yes"?>
            <Relationships xmlns="{PackageRelationships}">
            <Relationship Id="rId1" Type="{Relationships}/drawing" Target="../drawings/drawing1.xml"/>
            </Relationships>
            """, cancel);
        await PartAsync(zip, "xl/drawings/_rels/drawing1.xml.rels", $"""
            <?xml version="1.0" encoding="UTF-8" standalone="yes"?>
            <Relationships xmlns="{PackageRelationships}">
            {(hasLogo ? $"""<Relationship Id="rId1" Type="{Relationships}/image" Target="../media/logo.png"/>""" : "")}
            </Relationships>
            """, cancel);
        await PartAsync(zip, "xl/drawings/drawing1.xml", Drawing(heading.Logo), cancel);
        if (heading.Logo is { } logo)
        {
            await using var image = await zip.CreateEntry("xl/media/logo.png", CompressionLevel.NoCompression).OpenAsync(cancel);
            await image.WriteAsync(logo.Png, cancel);
        }

        await using var sheet = await zip.CreateEntry("xl/worksheets/sheet1.xml", CompressionLevel.Fastest).OpenAsync(cancel);
        await using var writer = new StreamWriter(sheet, new UTF8Encoding(false));
        await SheetAsync(writer, gathered, heading, columns, rows, cancel);
    }

    private static async Task SheetAsync(
        StreamWriter writer, Gathered gathered, XlsxHeading heading, IReadOnlyList<XlsxColumn> columns,
        IAsyncEnumerable<IReadOnlyList<object?>> rows, CancellationToken cancel)
    {
        var last = Letter(columns.Count - 1);
        var text = new StringBuilder();
        text.Append($"""<?xml version="1.0" encoding="UTF-8" standalone="yes"?><worksheet xmlns="{Main}" xmlns:r="{Relationships}">""");
        // The headers of the table stay in sight while the rows scroll.
        text.Append($"""<sheetViews><sheetView workbookViewId="0" showGridLines="0"><pane ySplit="{HeaderRow}" topLeftCell="A{HeaderRow + 1}" activePane="bottomLeft" state="frozen"/></sheetView></sheetViews>""");
        text.Append("<cols>");
        for (var i = 0; i < columns.Count; i++)
            text.Append(Invariant($"""<col min="{i + 1}" max="{i + 1}" width="{columns[i].Width}" customWidth="1"/>"""));
        text.Append("</cols><sheetData>");

        // The band of the brand: the logo over the first column, the title and its lines from the second on.
        string[] said = [heading.Title, .. heading.Lines.Take(BandRows - 1)];
        for (var row = 1; row <= BandRows; row++)
        {
            text.Append(Invariant($"""<row r="{row}" ht="{BandRowHeight}" customHeight="1">"""));
            for (var column = 0; column < columns.Count; column++)
            {
                var value = column == 1 && row <= said.Length ? said[row - 1] : null;
                text.Append(Cell(column, row, value, column == 1 ? (row == 1 ? Title : Line) : Band));
            }
            text.Append("</row>");
        }

        text.Append($"""<row r="{HeaderRow}" ht="22" customHeight="1">""");
        for (var column = 0; column < columns.Count; column++) text.Append(Cell(column, HeaderRow, columns[column].Header, Header));
        text.Append("</row>");
        await writer.WriteAsync(text, cancel);

        var number = HeaderRow;
        await foreach (var row in rows.WithCancellation(cancel))
        {
            number++;
            var isZebra = number % 2 == 0;
            text.Clear().Append($"""<row r="{number}">""");
            for (var column = 0; column < columns.Count; column++)
            {
                var value = column < row.Count ? row[column] : null;
                text.Append(value is DateTimeOffset instant
                    ? Invariant($"""<c r="{Letter(column)}{number}" s="{(isZebra ? DateZebra : Date)}"><v>{(instant.DateTime - Epoch).TotalDays:R}</v></c>""")
                    : Cell(column, number, value?.ToString(), isZebra ? TextZebra : Text));
            }
            text.Append("</row>");
            await writer.WriteAsync(text, cancel);
            // What is ready travels: the file never sits whole in memory.
            if (gathered.Pending >= Gathered.SendFrom) await gathered.SendAsync(cancel);
        }

        text.Clear().Append("</sheetData>");
        text.Append($"""<autoFilter ref="A{HeaderRow}:{last}{number}"/>""");
        text.Append($"""<mergeCells count="{BandRows}">""");
        for (var row = 1; row <= BandRows; row++) text.Append($"""<mergeCell ref="B{row}:{last}{row}"/>""");
        text.Append("</mergeCells>");
        text.Append("""<pageMargins left="0.5" right="0.5" top="0.6" bottom="0.6" header="0.3" footer="0.3"/><pageSetup orientation="landscape" fitToHeight="0"/>""");
        text.Append("""<drawing r:id="rId1"/></worksheet>""");
        await writer.WriteAsync(text, cancel);
    }

    /// <summary>A text cell as an inline string, so a table is written in one pass; an empty one keeps only its style.</summary>
    private static string Cell(int column, int row, string? value, int style) => string.IsNullOrEmpty(value)
        ? $"""<c r="{Letter(column)}{row}" s="{style}"/>"""
        : $"""<c r="{Letter(column)}{row}" s="{style}" t="inlineStr"><is><t xml:space="preserve">{Escape(value)}</t></is></c>""";

    private static string Drawing(XlsxImage? logo)
    {
        const string spreadsheetDrawing = "http://schemas.openxmlformats.org/drawingml/2006/spreadsheetDrawing";
        const string drawingMain = "http://schemas.openxmlformats.org/drawingml/2006/main";
        var start = $"""<?xml version="1.0" encoding="UTF-8" standalone="yes"?><xdr:wsDr xmlns:xdr="{spreadsheetDrawing}" xmlns:a="{drawingMain}" xmlns:r="{Relationships}">""";
        if (logo is null) return start + "</xdr:wsDr>";

        // Never deformed: the width follows the height it is shown with.
        var width = (long)Math.Round((double)logo.Width / logo.Height * LogoHeight);
        var margin = 12 * EmuPerPixel;
        return start + Invariant($"""
            <xdr:oneCellAnchor><xdr:from><xdr:col>0</xdr:col><xdr:colOff>{margin}</xdr:colOff><xdr:row>0</xdr:row><xdr:rowOff>{margin}</xdr:rowOff></xdr:from>
            <xdr:ext cx="{width * EmuPerPixel}" cy="{LogoHeight * EmuPerPixel}"/>
            <xdr:pic><xdr:nvPicPr><xdr:cNvPr id="2" name="Logo" descr="OSME"/><xdr:cNvPicPr><a:picLocks noChangeAspect="1"/></xdr:cNvPicPr></xdr:nvPicPr>
            <xdr:blipFill><a:blip r:embed="rId1"/><a:stretch><a:fillRect/></a:stretch></xdr:blipFill>
            <xdr:spPr><a:xfrm><a:off x="0" y="0"/><a:ext cx="{width * EmuPerPixel}" cy="{LogoHeight * EmuPerPixel}"/></a:xfrm><a:prstGeom prst="rect"><a:avLst/></a:prstGeom></xdr:spPr>
            </xdr:pic><xdr:clientData/></xdr:oneCellAnchor></xdr:wsDr>
            """);
    }

    private static readonly string Styles = $"""
        <?xml version="1.0" encoding="UTF-8" standalone="yes"?>
        <styleSheet xmlns="{Main}">
        <numFmts count="1"><numFmt numFmtId="164" formatCode="yyyy-mm-dd hh:mm:ss"/></numFmts>
        <fonts count="4">
        <font><sz val="10"/><color rgb="{Ink}"/><name val="Calibri"/></font>
        <font><b/><sz val="16"/><color rgb="FFFFFFFF"/><name val="Calibri"/></font>
        <font><sz val="10"/><color rgb="{OnPetrolSoft}"/><name val="Calibri"/></font>
        <font><b/><sz val="10"/><color rgb="FFFFFFFF"/><name val="Calibri"/></font>
        </fonts>
        <fills count="5">
        <fill><patternFill patternType="none"/></fill>
        <fill><patternFill patternType="gray125"/></fill>
        <fill><patternFill patternType="solid"><fgColor rgb="{PetrolDeep}"/></patternFill></fill>
        <fill><patternFill patternType="solid"><fgColor rgb="{Petrol}"/></patternFill></fill>
        <fill><patternFill patternType="solid"><fgColor rgb="{Page}"/></patternFill></fill>
        </fills>
        <borders count="2">
        <border><left/><right/><top/><bottom/><diagonal/></border>
        <border><left/><right/><top/><bottom style="thin"><color rgb="{RowLine}"/></bottom><diagonal/></border>
        </borders>
        <cellStyleXfs count="1"><xf numFmtId="0" fontId="0" fillId="0" borderId="0"/></cellStyleXfs>
        <cellXfs count="9">
        <xf numFmtId="0" fontId="0" fillId="0" borderId="0" xfId="0"/>
        <xf numFmtId="0" fontId="2" fillId="2" borderId="0" xfId="0" applyFill="1"/>
        <xf numFmtId="0" fontId="1" fillId="2" borderId="0" xfId="0" applyFont="1" applyFill="1" applyAlignment="1"><alignment vertical="center" indent="1"/></xf>
        <xf numFmtId="0" fontId="2" fillId="2" borderId="0" xfId="0" applyFont="1" applyFill="1" applyAlignment="1"><alignment vertical="center" indent="1"/></xf>
        <xf numFmtId="0" fontId="3" fillId="3" borderId="0" xfId="0" applyFont="1" applyFill="1" applyAlignment="1"><alignment vertical="center"/></xf>
        <xf numFmtId="0" fontId="0" fillId="0" borderId="1" xfId="0" applyBorder="1" applyAlignment="1"><alignment vertical="top" wrapText="1"/></xf>
        <xf numFmtId="164" fontId="0" fillId="0" borderId="1" xfId="0" applyNumberFormat="1" applyBorder="1" applyAlignment="1"><alignment vertical="top" horizontal="left"/></xf>
        <xf numFmtId="0" fontId="0" fillId="4" borderId="1" xfId="0" applyFill="1" applyBorder="1" applyAlignment="1"><alignment vertical="top" wrapText="1"/></xf>
        <xf numFmtId="164" fontId="0" fillId="4" borderId="1" xfId="0" applyNumberFormat="1" applyFill="1" applyBorder="1" applyAlignment="1"><alignment vertical="top" horizontal="left"/></xf>
        </cellXfs>
        <cellStyles count="1"><cellStyle name="Normal" xfId="0" builtinId="0"/></cellStyles>
        </styleSheet>
        """;

    private static async Task PartAsync(ZipArchive zip, string name, string content, CancellationToken cancel)
    {
        await using var part = await zip.CreateEntry(name, CompressionLevel.Fastest).OpenAsync(cancel);
        await part.WriteAsync(new UTF8Encoding(false).GetBytes(content.TrimStart()), cancel);
    }

    /// <summary>A, B, … Z, AA, …: the name of a column by its position.</summary>
    private static string Letter(int column)
    {
        var name = "";
        for (var n = column + 1; n > 0; n = (n - 1) / 26) name = (char)('A' + (n - 1) % 26) + name;
        return name;
    }

    /// <summary>A sheet name takes at most 31 characters and none of a few it reserves.</summary>
    private static string SheetName(string name)
    {
        var clean = new string([.. name.Where(c => !@"[]:*?/\".Contains(c))]);
        return clean.Length > 31 ? clean[..31] : clean.Length == 0 ? "Sheet1" : clean;
    }

    /// <summary>Text for XML: escaped, and without the control characters XML 1.0 does not take.</summary>
    private static string Escape(string value) =>
        SecurityElement.Escape(new string([.. value.Where(c => c is '\t' or '\n' or '\r' || (c >= ' ' && c is not ('￾' or '￿')))]))!;

    private static string Invariant(FormattableString text) => text.ToString(CultureInfo.InvariantCulture);

    /// <summary>
    /// What is written to it is kept until <see cref="SendAsync"/> hands it to the real stream,
    /// waiting. It only writes forward, which is all a zip being created asks of a stream.
    /// </summary>
    private sealed class Gathered(Stream output) : Stream
    {
        /// <summary>From how many bytes gathered it is worth sending them on.</summary>
        public const int SendFrom = 64 * 1024;

        private readonly MemoryStream _pending = new();
        private long _sent;

        public long Pending => _pending.Length;

        public async Task SendAsync(CancellationToken cancel)
        {
            if (_pending.Length == 0) return;
            _pending.Position = 0;
            await _pending.CopyToAsync(output, cancel);
            _sent += _pending.Length;
            _pending.SetLength(0);
        }

        public override bool CanRead => false;
        public override bool CanSeek => false;
        public override bool CanWrite => true;
        public override long Length => _sent + _pending.Length;
        public override long Position { get => Length; set => throw new NotSupportedException(); }

        public override void Write(byte[] buffer, int offset, int count) => _pending.Write(buffer, offset, count);
        public override void Write(ReadOnlySpan<byte> buffer) => _pending.Write(buffer);
        public override ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default)
        {
            _pending.Write(buffer.Span);
            return ValueTask.CompletedTask;
        }
        public override Task WriteAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
        {
            _pending.Write(buffer, offset, count);
            return Task.CompletedTask;
        }

        // Nothing leaves here but through SendAsync.
        public override void Flush() { }
        public override Task FlushAsync(CancellationToken cancellationToken) => Task.CompletedTask;

        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
    }
}
