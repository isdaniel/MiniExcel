// Licensed to the Apache Software Foundation (ASF) under one
// or more contributor license agreements.  See the NOTICE file
// distributed with this work for additional information
// regarding copyright ownership.  The ASF licenses this file
// to you under the Apache License, Version 2.0 (the
// "License"); you may not use this file except in compliance
// with the License.  You may obtain a copy of the License at
//
//   http://www.apache.org/licenses/LICENSE-2.0
//
// Unless required by applicable law or agreed to in writing,
// software distributed under the License is distributed on an
// "AS IS" BASIS, WITHOUT WARRANTIES OR CONDITIONS OF ANY
// KIND, either express or implied.  See the License for the
// specific language governing permissions and limitations
// under the License.

using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Validation;
using DocumentFormat.OpenXml.Wordprocessing;
using Apache.Luovell;
using Apache.Luovell.Common.Enums;
using Xunit;
using WordUnderline = DocumentFormat.OpenXml.Wordprocessing.UnderlineValues;

namespace Apache.Luovell.Tests.Word;

public class ColorTextTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task EachColorSegmentHasItsOwnRunAndKeepsTemplateFormatting(bool useAsync)
    {
        var template = WordTemplate.Create(new Paragraph(new Run(
            new RunProperties(new Bold(), new Color { Val = "123456" },
                new FontSize { Val = "28" }, new Underline { Val = WordUnderline.Single }),
            new Text("before:"), new Text("{{Value}}"), new Text(":after"))));
        var values = new[]
        {
            new MiniWordColorText { Text = " Ja ", FontColor = "#ff0000", HighlightColor = "#ffff00" },
            new MiniWordColorText { Text = "ck", FontColor = "#0000ff", HighlightColor = "#00ffff" }
        };
        var bytes = await WordTemplate.Render(template, new { Value = values }, useAsync);
        using var stream = new MemoryStream(bytes);
        using var document = WordprocessingDocument.Open(stream, false);
        var paragraph = document.MainDocumentPart!.Document.Body!.Elements<Paragraph>().Single();
        Assert.Equal("before: Ja ck:after", paragraph.InnerText);
        var runs = paragraph.Elements<Run>().ToArray();
        Assert.Equal(new[] { "before:", " Ja ", "ck", ":after" }, runs.Select(r => r.InnerText));
        for (var i = 0; i < values.Length; i++)
        {
            var run = runs[i + 1];
            Assert.Equal(values[i].FontColor.TrimStart('#'), run.RunProperties!.Color!.Val!.Value);
            Assert.Equal(values[i].HighlightColor.TrimStart('#'), run.RunProperties.Shading!.Fill!.Value);
            Assert.Equal(SpaceProcessingModeValues.Preserve, run.GetFirstChild<Text>()!.Space!.Value);
        }
        Assert.All(runs, run =>
        {
            Assert.Single(run.Elements<RunProperties>());
            Assert.NotNull(run.RunProperties!.Bold);
            Assert.Equal("28", run.RunProperties.FontSize!.Val!.Value);
            Assert.Equal(WordUnderline.Single, run.RunProperties.Underline!.Val!.Value);
        });
        Assert.Empty(new OpenXmlValidator().Validate(document));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task OnlyExplicitHighlightColorOverridesTemplateHighlighting(bool useAsync)
    {
        var template = WordTemplate.Create(new Paragraph(new Run(
            new RunProperties(new Highlight { Val = HighlightColorValues.Yellow },
                new Shading { Val = ShadingPatternValues.Clear, Fill = "abcdef" }),
            new Text("{{Value}}"))));
        var values = new[]
        {
            new MiniWordColorText { Text = "explicit", HighlightColor = "#00ffff" },
            new MiniWordColorText { Text = "inherited" },
            new MiniWordColorText { Text = "empty", HighlightColor = string.Empty }
        };
        var bytes = await WordTemplate.Render(template, new { Value = values }, useAsync);
        using var stream = new MemoryStream(bytes);
        using var document = WordprocessingDocument.Open(stream, false);
        var runs = document.MainDocumentPart!.Document.Body!.Descendants<Run>()
            .Where(r => r.InnerText.Length > 0).ToArray();
        Assert.Equal(values.Select(v => v.Text), runs.Select(r => r.InnerText));
        Assert.Equal("00ffff", runs[0].RunProperties!.Shading!.Fill!.Value);
        Assert.Null(runs[0].RunProperties!.Highlight);
        Assert.All(runs.Skip(1), run =>
        {
            Assert.Equal(HighlightColorValues.Yellow, run.RunProperties!.Highlight!.Val!.Value);
            Assert.Equal("abcdef", run.RunProperties.Shading!.Fill!.Value);
        });
        Assert.Empty(new OpenXmlValidator().Validate(document));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task UnspecifiedColorsKeepExistingStylesAndDoNotWriteInvalidAttributes(bool useAsync)
    {
        var template = WordTemplate.Create(new Paragraph(new Run(
            new RunProperties(new Color { Val = "123456" },
                new Shading { Val = ShadingPatternValues.Clear, Fill = "abcdef" }),
            new Text("{{Value}}"))));
        var bytes = await WordTemplate.Render(template,
            new { Value = new MiniWordColorText { Text = "plain" } }, useAsync);
        using var stream = new MemoryStream(bytes);
        using var document = WordprocessingDocument.Open(stream, false);
        var run = document.MainDocumentPart!.Document.Descendants<Run>().Single(r => r.InnerText == "plain");
        Assert.Equal("123456", run.RunProperties!.Color!.Val!.Value);
        Assert.Equal("abcdef", run.RunProperties.Shading!.Fill!.Value);
        Assert.Empty(new OpenXmlValidator().Validate(document));
    }

    [Fact]
    public async Task NewColorsRespectExistingRunPropertyOrder()
    {
        var template = WordTemplate.Create(new Paragraph(new Run(
            new RunProperties(new Bold(), new FontSize { Val = "24" }, new Languages { Val = "en-US" }),
            new Text("{{Value}}"))));
        var bytes = await WordTemplate.Render(template, new
        {
            Value = new MiniWordColorText { Text = "red", FontColor = "#ff0000", HighlightColor = "#ffff00" }
        }, false);
        using var stream = new MemoryStream(bytes);
        using var document = WordprocessingDocument.Open(stream, false);
        var run = Assert.Single(document.MainDocumentPart!.Document.Descendants<Run>(), r => r.InnerText == "red");
        Assert.Equal(new[] { "b", "color", "sz", "shd", "lang" },
            run.RunProperties!.ChildElements.Select(element => element.LocalName));
        Assert.Empty(new OpenXmlValidator().Validate(document));
    }

    [Fact]
    public async Task MissingTemplatePropertiesAndNullTextProduceValidXml()
    {
        var template = WordTemplate.Create(WordTemplate.Paragraph("{{Value}}"));
        var bytes = await WordTemplate.Render(template, new { Value = new[]
        {
            new MiniWordColorText { Text = null, FontColor = "#ff0000" },
            new MiniWordColorText { Text = "visible", HighlightColor = "#ffff00" }
        } }, false);
        using var stream = new MemoryStream(bytes);
        using var document = WordprocessingDocument.Open(stream, false);
        Assert.Equal("visible", document.MainDocumentPart!.Document.InnerText);
        Assert.Empty(new OpenXmlValidator().Validate(document));
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(true, true)]
    [InlineData(false, false)]
    [InlineData(false, true)]
    public async Task MultilineTextKeepsItsPositionRelativeToColoredText(bool messageFirst, bool useAsync)
    {
        var message = new Text("{{Message}}");
        var color = new Text("{{Color}}");
        var template = WordTemplate.Create(new Paragraph(
            messageFirst ? new Run(message, color) : new Run(color, message)));
        var bytes = await WordTemplate.Render(template, new
        {
            Message = "first\nsecond",
            Color = new MiniWordColorText { Text = "red", FontColor = "#ff0000" }
        }, useAsync);
        using var stream = new MemoryStream(bytes);
        using var document = WordprocessingDocument.Open(stream, false);
        var body = document.MainDocumentPart!.Document.Body!;
        var elements = body.Descendants().Where(e => e is Text or Break)
            .Select(e => e is Break ? "\n" : e.InnerText);
        Assert.Equal(messageFirst ? "first\nsecondred" : "redfirst\nsecond", string.Concat(elements));
        Assert.Single(body.Descendants<Break>());
        var red = Assert.Single(body.Descendants<Run>(), run => run.InnerText == "red");
        Assert.Equal("ff0000", red.RunProperties!.Color!.Val!.Value);
        Assert.Empty(new OpenXmlValidator().Validate(document));
    }

    [Theory]
    [InlineData(false, false, false)]
    [InlineData(false, true, false)]
    [InlineData(true, false, false)]
    [InlineData(true, true, false)]
    [InlineData(false, false, true)]
    [InlineData(false, true, true)]
    [InlineData(true, false, true)]
    [InlineData(true, true, true)]
    public async Task CollectionsKeepTheirPositionRelativeToColoredText(
        bool wordsFirst, bool useAsync, bool multipleWords)
    {
        var words = new Text("{{Words}}");
        var color = new Text("{{Color}}");
        var template = WordTemplate.Create(new Paragraph(
            wordsFirst ? new Run(words, color) : new Run(color, words)));
        var bytes = await WordTemplate.Render(template, new
        {
            Color = new MiniWordColorText { Text = "red", FontColor = "#ff0000" },
            Words = multipleWords ? new[] { "word", "next" } : new[] { "word" }
        }, useAsync);
        using var stream = new MemoryStream(bytes);
        using var document = WordprocessingDocument.Open(stream, false);
        var elements = document.MainDocumentPart!.Document.Descendants()
            .Where(e => e is Text or Break)
            .Select(e => e is Break ? "\n" : e.InnerText);
        var expectedWords = multipleWords ? "word\nnext" : "word";
        Assert.Equal(wordsFirst ? expectedWords + "red" : "red" + expectedWords, string.Concat(elements));
        Assert.Empty(new OpenXmlValidator().Validate(document));
    }

    public static IEnumerable<object[]> PictureCases()
    {
        foreach (var pictureFirst in new[] { false, true })
        foreach (var collection in new[] { false, true })
        foreach (var anchor in new[] { false, true })
        foreach (var useAsync in new[] { false, true })
            yield return new object[] { pictureFirst, collection, anchor, useAsync };
    }

    [Theory]
    [MemberData(nameof(PictureCases))]
    public async Task PicturesAndColoredTextKeepTheirOrder(
        bool pictureFirst, bool collection, bool anchor, bool useAsync)
    {
        var picture = new Text("{{Pic}}");
        var color = new Text("{{Color}}");
        var run = pictureFirst ? new Run(picture, color) : new Run(color, picture);
        var png = Convert.FromBase64String(
            "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAwMCAO+ip1sAAAAASUVORK5CYII=");
        MiniWordPicture Picture() => new(png, Extension.Png)
        {
            WrappingType = anchor ? MiniWordPictureWrappingType.Anchor : MiniWordPictureWrappingType.Inline
        };
        object images = collection ? new[] { Picture(), Picture() } : Picture();
        var data = new Dictionary<string, object>
        {
            ["Pic"] = images,
            ["Color"] = new MiniWordColorText { Text = "red", FontColor = "#ff0000" }
        };
        var bytes = await WordTemplate.Render(WordTemplate.Create(new Paragraph(run)), data, useAsync);
        using var stream = new MemoryStream(bytes);
        using var document = WordprocessingDocument.Open(stream, false);
        var body = document.MainDocumentPart!.Document.Body!;
        var parts = body.Descendants().Where(e => e is Text or Drawing)
            .Select(e => e is Drawing ? "[picture]" : e.InnerText);
        var expected = collection ? "[picture] [picture] " : "[picture]";
        Assert.Equal(pictureFirst ? expected + "red" : "red" + expected, string.Concat(parts));
        var red = Assert.Single(body.Descendants<Run>(), r => r.InnerText == "red");
        Assert.Equal("ff0000", red.RunProperties!.Color!.Val!.Value);
        Assert.Empty(red.Descendants<Drawing>());
    }
}
