// SPDX-License-Identifier: LGPL-3.0-or-later
using Osme.Core.Contracts;
using Osme.Core.Documents;

namespace Osme.Tests;

public class DocumentModelBuilderTests
{
    [Document("Sample request")]
    private sealed class SampleRequest
    {
        [Field("Subject", Required = true, MaxLength = 50)]
        public string Subject { get; set; } = "";

        [Field("Long notes", LongText = true)]
        public string? LongNotes { get; set; }

        [Field("Kind", Options = ["first_kind", "second_kind"], OptionLabels = ["First", "Second"], Default = "first_kind")]
        public string? Kind { get; set; }

        public string NotAField { get; set; } = "";
    }

    [Document("Bad")]
    private sealed class DeclaresAFixedColumn
    {
        [Field("Version")]
        public string? Version { get; set; }
    }

    [Document("Bad")]
    private sealed class DeclaresANumber
    {
        [Field("Count")]
        public int Count { get; set; }
    }

    [Document("Sample order", PluralLabel = "Sample orders", Description = "What was ordered.", Icon = "shopping-cart")]
    private sealed class SampleOrder
    {
        [Field("State", Options = ["open", "late"], OptionLabels = ["Open", "Late"], OptionTones = ["info", "danger"])]
        public string? State { get; set; }

        [Field("Kind", Options = ["plain"])]
        public string? Kind { get; set; }
    }

    [Document("Bad", Icon = "Shopping Cart")]
    private sealed class DeclaresABadIcon
    {
        [Field("Subject")]
        public string? Subject { get; set; }
    }

    [Document("Bad")]
    private sealed class DeclaresAnUnknownTone
    {
        [Field("State", Options = ["open"], OptionTones = ["purple"])]
        public string? State { get; set; }
    }

    [Document("Bad")]
    private sealed class DeclaresTooFewTones
    {
        [Field("State", Options = ["open", "late"], OptionTones = ["info"])]
        public string? State { get; set; }
    }

    [Document("Bad")]
    private sealed class DeclaresTonesWithoutOptions
    {
        [Field("State", OptionTones = ["info"])]
        public string? State { get; set; }
    }

    [Document("Bad")]
    private sealed class DeclaresTooManyTones
    {
        [Field("State", Options = ["open"], OptionTones = ["info", "danger"])]
        public string? State { get; set; }
    }

    [Document("Bad")]
    private sealed class DeclaresANullTone
    {
        [Field("State", Options = ["open", "late"], OptionTones = ["info", null!])]
        public string? State { get; set; }
    }

    [Document("Bad", Icon = "ticket\n")]
    private sealed class DeclaresAnIconThatEndsInANewLine
    {
        [Field("Subject")]
        public string? Subject { get; set; }
    }

    [Document("Bad", PluralLabel = " ")]
    private sealed class DeclaresABlankPlural
    {
        [Field("Subject")]
        public string? Subject { get; set; }
    }

    [Document("Bad", Description = "")]
    private sealed class DeclaresAnEmptyDescription
    {
        [Field("Subject")]
        public string? Subject { get; set; }
    }

    [Fact]
    public void Carries_what_a_document_declares_to_be_recognised_at_a_glance()
    {
        var document = DocumentModelBuilder.FromType("sample", typeof(SampleOrder));

        Assert.Equal(("Sample orders", "What was ordered.", "shopping-cart"), (document.PluralLabel, document.Description, document.Icon));
        Assert.Equal([new("open", "Open", "info"), new("late", "Late", "danger")], document.Fields[0].Options);
        // An option that declares no tone is neutral.
        Assert.Equal([new("plain", "plain", "neutral")], document.Fields[1].Options);
    }

    [Fact]
    public void Without_those_declarations_a_document_has_no_plural_no_description_and_no_icon()
    {
        var document = DocumentModelBuilder.FromType("sample", typeof(SampleRequest));

        Assert.Equal((null, null, null), (document.PluralLabel, document.Description, document.Icon));
        Assert.All(document.Fields[2].Options!, option => Assert.Equal("neutral", option.Tone));
    }

    [Theory]
    [InlineData(typeof(DeclaresABadIcon), "icon")]
    [InlineData(typeof(DeclaresAnUnknownTone), "tone")]
    [InlineData(typeof(DeclaresTooFewTones), "tone")]
    [InlineData(typeof(DeclaresTonesWithoutOptions), "tone")]
    [InlineData(typeof(DeclaresTooManyTones), "tone")]
    [InlineData(typeof(DeclaresANullTone), "tone")]
    [InlineData(typeof(DeclaresAnIconThatEndsInANewLine), "icon")]
    [InlineData(typeof(DeclaresABlankPlural), "plural label")]
    [InlineData(typeof(DeclaresAnEmptyDescription), "description")]
    public void Rejects_an_icon_a_tone_or_a_text_that_is_not_one(Type type, string about)
    {
        var error = Assert.Throws<ArgumentException>(() => DocumentModelBuilder.FromType("sample", type));

        Assert.Contains(about, error.Message);
    }

    [Fact]
    public void Translates_a_declared_class_into_the_description()
    {
        var document = DocumentModelBuilder.FromType("sample", typeof(SampleRequest));

        Assert.Equal("sample.sample_request", document.Key);
        Assert.Equal("Sample request", document.Label);
        Assert.Equal(["subject", "long_notes", "kind", "created_at"], document.Fields.Select(f => f.Name));

        var subject = document.Fields[0];
        Assert.Equal((FieldType.Text, "Subject", true, 50, true), (subject.Type, subject.Label, subject.Required, subject.MaxLength, subject.InList));

        var notes = document.Fields[1];
        Assert.Equal((FieldType.LongText, false, false), (notes.Type, notes.Required, notes.InList));

        var kind = document.Fields[2];
        Assert.Equal(FieldType.Option, kind.Type);
        Assert.Equal([new("first_kind", "First"), new("second_kind", "Second")], kind.Options);
        Assert.Equal("first_kind", kind.Default);

        var createdAt = document.Fields[3];
        Assert.Equal((FieldType.Datetime, true), (createdAt.Type, createdAt.ReadOnly));
    }

    [Theory]
    [InlineData(typeof(DeclaresAFixedColumn))]
    [InlineData(typeof(DeclaresANumber))]
    [InlineData(typeof(string))]
    public void Rejects_a_declaration_it_cannot_honour(Type type) =>
        Assert.Throws<ArgumentException>(() => DocumentModelBuilder.FromType("sample", type));

    [Fact]
    public void Rejects_a_package_name_that_is_not_a_schema_name() =>
        Assert.Throws<ArgumentException>(() => DocumentModelBuilder.FromType("bad\"; drop", typeof(SampleRequest)));

    [Fact]
    public void Rejects_an_identifier_that_ends_in_a_new_line() =>
        Assert.False(DocumentModelBuilder.IsIdentifier("ticket\n"));
}
