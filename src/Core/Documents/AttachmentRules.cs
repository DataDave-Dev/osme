// SPDX-License-Identifier: LGPL-3.0-or-later
using System.IO.Compression;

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
        if (name.Any(c => c is '/' or '\\' || char.IsControl(c))) return NameInvalid;
        if (string.IsNullOrWhiteSpace(name) || name.LastIndexOf('.') == 0) return NameInvalid;
        return ExtensionOf(name) is { } extension && Allowed.ContainsKey(extension) ? null : TypeNotAllowed;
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

    /// <summary>Reads the list of entries of the archive and nothing else: no entry is unpacked.</summary>
    private static bool HasEntry(string path, string entry)
    {
        try
        {
            using var archive = ZipFile.OpenRead(path);
            return archive.Entries.Any(e => e.FullName == entry);
        }
        catch (InvalidDataException)
        {
            return false;
        }
    }

    private static string? ExtensionOf(string name)
    {
        var dot = name.LastIndexOf('.');
        return dot < 0 || dot == name.Length - 1 ? null : name[(dot + 1)..];
    }
}
