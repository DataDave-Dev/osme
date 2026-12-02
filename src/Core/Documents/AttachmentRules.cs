// SPDX-License-Identifier: LGPL-3.0-or-later
using System.Buffers.Binary;
using System.Text;

namespace Osme.Core.Documents;

/// <summary>
/// What is asked of a file before it is kept: a name that is only a name, a kind from a short
/// list, and a content that is of that kind (change 0-3-3, decisions 3, 17 and 21). Nothing here
/// opens, renders nor unpacks what was sent.
/// </summary>
public static class AttachmentRules
{
    public const int MaxFileBytes = 10 * 1024 * 1024;
    public const int MaxNameLength = 255;

    public const string NameInvalid = "file_name_invalid";
    public const string TypeNotAllowed = "file_type_not_allowed";
    public const string ContentMismatch = "file_content_mismatch";
    public const string Empty = "file_empty";
    public const string TooLarge = "file_too_large";

    private enum Kind { Jpeg, Png, Gif, Webp, Pdf, Zip, Docx, Xlsx, Text }

    /// <summary>The kind that is kept is the one of the extension, never the one the sender claims.</summary>
    private static readonly Dictionary<string, (Kind Kind, string ContentType)> Allowed = new(StringComparer.OrdinalIgnoreCase)
    {
        ["jpg"] = (Kind.Jpeg, "image/jpeg"),
        ["jpeg"] = (Kind.Jpeg, "image/jpeg"),
        ["png"] = (Kind.Png, "image/png"),
        ["gif"] = (Kind.Gif, "image/gif"),
        ["webp"] = (Kind.Webp, "image/webp"),
        ["pdf"] = (Kind.Pdf, "application/pdf"),
        ["txt"] = (Kind.Text, "text/plain"),
        ["log"] = (Kind.Text, "text/plain"),
        ["csv"] = (Kind.Text, "text/csv"),
        ["docx"] = (Kind.Docx, "application/vnd.openxmlformats-officedocument.wordprocessingml.document"),
        ["xlsx"] = (Kind.Xlsx, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet"),
        ["zip"] = (Kind.Zip, "application/zip"),
    };

    /// <summary>
    /// Null when the name is one a file may go by; otherwise what it is refused with. A name is
    /// refused, never repaired: no path, no control characters, something before the extension.
    /// </summary>
    public static string? RefusalOfName(string? name)
    {
        if (string.IsNullOrEmpty(name) || name.Length > MaxNameLength) return NameInvalid;
        if (name.Any(c => c is '/' or '\\' || char.IsControl(c)) || Deceives(name)) return NameInvalid;
        if (string.IsNullOrWhiteSpace(name) || name.LastIndexOf('.') == 0) return NameInvalid;
        return ExtensionOf(name) is { } extension && Allowed.ContainsKey(extension) ? null : TypeNotAllowed;
    }

    /// <summary>
    /// Whether the name carries what would show it as another one: half a pair, a character that
    /// turns the direction of the text around or isolates it, an invisible one no writing needs,
    /// one that breaks the line, or an invisible "tag". The joiners, the soft hyphen and the
    /// direction marks stay: Persian, compound emoji and names copied from elsewhere bring them
    /// (change 0-3-3, decisions 28 and 29).
    /// </summary>
    private static bool Deceives(string name)
    {
        for (var i = 0; i < name.Length; i++)
        {
            if (!Rune.TryGetRuneAt(name, i, out var rune)) return true;
            if (rune.Value is (>= 0x202A and <= 0x202E) or (>= 0x2066 and <= 0x2069) or 0x200B or 0x2060 or 0xFEFF
                or 0x2028 or 0x2029 or 0x061C or 0x180E or (>= 0x2061 and <= 0x2064) or (>= 0xFFF9 and <= 0xFFFB)
                or 0x115F or 0x1160 or 0x3164
                or (>= 0xE0001 and <= 0xE007F))
                return true;
            i += rune.Utf16SequenceLength - 1;
        }
        return false;
    }

    /// <summary>The content type kept for a name already accepted.</summary>
    public static string ContentTypeOf(string name) => Allowed[ExtensionOf(name)!].ContentType;

    /// <summary>Whether a file of that name must not carry a null byte anywhere: the kinds that are text.</summary>
    public static bool IsText(string name) => Allowed[ExtensionOf(name)!].Kind == Kind.Text;

    /// <summary>
    /// Whether the file at <paramref name="path"/> is of the kind its name says: the first bytes
    /// of its format, and for an office document a zip that brings its main part. A text file was
    /// already looked at while it arrived.
    /// </summary>
    public static bool HasContentOf(string name, string path)
    {
        var kind = Allowed[ExtensionOf(name)!].Kind;
        if (kind == Kind.Text) return true;

        Span<byte> start = stackalloc byte[12];
        int read;
        using (var file = File.OpenRead(path)) read = file.ReadAtLeast(start, start.Length, throwOnEndOfStream: false);
        start = start[..read];

        return kind switch
        {
            Kind.Jpeg => start.StartsWith<byte>([0xFF, 0xD8, 0xFF]),
            Kind.Png => start.StartsWith<byte>([0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]),
            Kind.Gif => start.StartsWith("GIF87a"u8) || start.StartsWith("GIF89a"u8),
            Kind.Webp => start.Length >= 12 && start.StartsWith("RIFF"u8) && start[8..12].SequenceEqual("WEBP"u8),
            Kind.Pdf => start.StartsWith("%PDF-"u8),
            Kind.Zip => IsZip(start),
            Kind.Docx => IsZip(start) && HasEntry(path, "word/document.xml"),
            Kind.Xlsx => IsZip(start) && HasEntry(path, "xl/workbook.xml"),
            _ => false,
        };
    }

    // An archive with entries, or an empty one.
    private static bool IsZip(ReadOnlySpan<byte> start) =>
        start.StartsWith<byte>([0x50, 0x4B, 0x03, 0x04]) || start.StartsWith<byte>([0x50, 0x4B, 0x05, 0x06]);

    /// <summary>How many entries of an office document are looked at for its main part (change 0-3-3, decision 27).</summary>
    public const int MaxEntries = 2000;

    /// <summary>
    /// Walks the index of the archive, entry by entry, looking for one name: nothing is unpacked
    /// and nothing is kept in memory per entry, so an archive made of hundreds of thousands of
    /// them costs nothing. One with more than <see cref="MaxEntries"/>, or whose index is not
    /// where it says, is not an office document.
    /// </summary>
    private static bool HasEntry(string path, string entry)
    {
        const int EndSize = 22, HeaderSize = 46, MaxComment = ushort.MaxValue;
        using var file = File.OpenRead(path);

        // The end of the archive says where its index starts; it is looked for from the end backwards.
        var tail = new byte[(int)Math.Min(file.Length, EndSize + MaxComment)];
        file.Seek(-tail.Length, SeekOrigin.End);
        file.ReadExactly(tail);
        // Its comment may carry the same mark: the real end is the one whose comment reaches the end
        // of the file. With none like that (something was added after the archive), the last mark.
        var (end, last) = (-1, -1);
        for (var at = tail.Length - EndSize; at >= 0 && end < 0; at--)
        {
            if (!tail.AsSpan(at).StartsWith<byte>([0x50, 0x4B, 0x05, 0x06])) continue;
            if (last < 0) last = at;
            if (at + EndSize + BinaryPrimitives.ReadUInt16LittleEndian(tail.AsSpan(at + 20)) == tail.Length) end = at;
        }
        if (end < 0) end = last;
        if (end < 0) return false;
        var count = BinaryPrimitives.ReadUInt16LittleEndian(tail.AsSpan(end + 10));
        var start = BinaryPrimitives.ReadUInt32LittleEndian(tail.AsSpan(end + 16));
        // 0xFFFF and 0xFFFFFFFF send to the extended form, which a file of this size never needs.
        if (count > MaxEntries || start >= file.Length) return false;

        var wanted = Encoding.UTF8.GetBytes(entry);
        Span<byte> header = stackalloc byte[HeaderSize];
        Span<byte> name = stackalloc byte[wanted.Length];
        file.Seek(start, SeekOrigin.Begin);
        for (var i = 0; i < count; i++)
        {
            if (file.ReadAtLeast(header, HeaderSize, throwOnEndOfStream: false) < HeaderSize
                || !header.StartsWith<byte>([0x50, 0x4B, 0x01, 0x02]))
                return false;
            int nameLength = BinaryPrimitives.ReadUInt16LittleEndian(header[28..]);
            var rest = BinaryPrimitives.ReadUInt16LittleEndian(header[30..]) + BinaryPrimitives.ReadUInt16LittleEndian(header[32..]);
            if (nameLength == wanted.Length)
            {
                if (file.ReadAtLeast(name, nameLength, throwOnEndOfStream: false) < nameLength) return false;
                if (name.SequenceEqual(wanted)) return true;
                nameLength = 0;
            }
            file.Seek(nameLength + rest, SeekOrigin.Current);
        }
        return false;
    }

    private static string? ExtensionOf(string name)
    {
        var dot = name.LastIndexOf('.');
        return dot < 0 || dot == name.Length - 1 ? null : name[(dot + 1)..];
    }
}
