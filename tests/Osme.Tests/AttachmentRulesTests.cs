// SPDX-License-Identifier: LGPL-3.0-or-later
using System.Buffers.Binary;
using System.IO.Compression;
using Osme.Core.Documents;

namespace Osme.Tests;

/// <summary>What is asked of the content of an office document, on archives made by hand (change 0-3-3, decisions 27 and 28).</summary>
public class AttachmentRulesTests
{
    private static byte[] Docx(string? comment = null, params string[] more)
    {
        using var stream = new MemoryStream();
        using (var archive = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true))
        {
            foreach (var entry in (string[])["[Content_Types].xml", .. more, "word/document.xml"])
            {
                using var writer = new StreamWriter(archive.CreateEntry(entry).Open());
                writer.Write("content of " + entry);
            }
            if (comment is not null) archive.Comment = comment;
        }
        return stream.ToArray();
    }

    private static bool IsDocx(byte[] content)
    {
        var path = Path.GetTempFileName();
        try
        {
            File.WriteAllBytes(path, content);
            return AttachmentRules.HasContentOf("documento.docx", path);
        }
        finally
        {
            File.Delete(path);
        }
    }

    /// <summary>Where the end of the index starts, in an archive with no comment.</summary>
    private static int EndOf(byte[] archive) => archive.Length - 22;

    [Fact]
    public void An_office_document_is_one_whose_index_brings_its_main_part()
    {
        Assert.True(IsDocx(Docx()));
        Assert.True(IsDocx(Docx(comment: "hecho a mano")));
    }

    [Fact]
    public void A_comment_that_carries_the_mark_of_the_end_of_the_index_does_not_hide_the_real_one()
    {
        // The mark and eighteen bytes more, inside the comment: read as the end, it would point nowhere.
        var content = Docx(comment: "PK\u0005\u0006" + new string('\u00FF', 40));

        Assert.True(IsDocx(content));
    }

    [Fact]
    public void An_office_document_with_something_added_after_it_is_still_one()
    {
        // A signature or padding a tool left at the end: no mark reaches the last byte, so the last one counts.
        Assert.True(IsDocx([.. Docx(), .. new byte[300]]));
        Assert.True(IsDocx([.. Docx(comment: "con comentario"), 1, 2, 3]));
    }

    [Fact]
    public void An_archive_too_short_or_with_no_end_is_not_one()
    {
        Assert.False(IsDocx([0x50, 0x4B, 0x03, 0x04]));
        Assert.False(IsDocx([0x50, 0x4B, 0x03, 0x04, .. new byte[40]]));
        Assert.False(IsDocx(Docx()[..^1]));
    }

    [Fact]
    public void An_index_in_the_extended_form_or_out_of_the_file_is_not_taken()
    {
        var manyEntries = Docx();
        BinaryPrimitives.WriteUInt16LittleEndian(manyEntries.AsSpan(EndOf(manyEntries) + 10), 0xFFFF);
        var farIndex = Docx();
        BinaryPrimitives.WriteUInt32LittleEndian(farIndex.AsSpan(EndOf(farIndex) + 16), 0xFFFFFFFF);
        var pastTheEnd = Docx();
        BinaryPrimitives.WriteUInt32LittleEndian(pastTheEnd.AsSpan(EndOf(pastTheEnd) + 16), (uint)pastTheEnd.Length + 10);
        var elsewhere = Docx();
        BinaryPrimitives.WriteUInt32LittleEndian(elsewhere.AsSpan(EndOf(elsewhere) + 16), 4);

        Assert.False(IsDocx(manyEntries));
        Assert.False(IsDocx(farIndex));
        Assert.False(IsDocx(pastTheEnd));
        Assert.False(IsDocx(elsewhere));
    }

    [Fact]
    public void An_index_that_says_fewer_or_more_entries_than_it_has_finds_nothing_beyond_them()
    {
        // The main part is the third entry: an index that owns up to two never gets to it.
        var fewer = Docx(more: "word/styles.xml");
        BinaryPrimitives.WriteUInt16LittleEndian(fewer.AsSpan(EndOf(fewer) + 10), 2);
        // One that claims more than it has runs into what is not an entry, and stops.
        var more = Docx(more: "word/styles.xml");
        var withoutMain = more.AsSpan().IndexOf("word/document.xml"u8);
        "word/documentx.ml"u8.CopyTo(more.AsSpan(more.AsSpan().LastIndexOf("word/document.xml"u8)));
        BinaryPrimitives.WriteUInt16LittleEndian(more.AsSpan(EndOf(more) + 10), 50);

        Assert.False(IsDocx(fewer));
        Assert.True(withoutMain > 0);
        Assert.False(IsDocx(more));
    }

    [Fact]
    public void Half_a_pair_in_a_name_is_no_name()
    {
        // Built here: an attribute cannot carry half a pair.
        const char high = (char)0xD83D, low = (char)0xDC00;
        foreach (var name in new[] { $"suelto{high}.png", $"{low}suelto.png", $"sin su mitad{high}{high}{low}.png", $"al revés{low}{high}.png" })
            Assert.Equal(AttachmentRules.NameInvalid, AttachmentRules.RefusalOfName(name));
        Assert.Null(AttachmentRules.RefusalOfName($"entero{high}{low}.png"));
    }
}
