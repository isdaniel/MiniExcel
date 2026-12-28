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

using Apache.Luovell;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Validation;
using DocumentFormat.OpenXml.Wordprocessing;
using Xunit;

namespace Apache.Luovell.Tests.Word;

public class LiteralTextTests
{
    public static IEnumerable<object[]> TextCases()
    {
        foreach (var useAsync in new[] { false, true })
        foreach (var inTable in new[] { false, true })
        foreach (var value in new[] { "<NA>", "before<NA>after", "<b>plain</b>", "<>&", "a\nb", "a\r\nb", "\na\n", "a\n\nb", "a\r\n\r\nb" })
            yield return new object[] { value, inTable, useAsync };
    }

    [Theory]
    [MemberData(nameof(TextCases))]
    public async Task LiteralMarkupStaysTextAndOnlyNewlinesBecomeBreaks(string value, bool inTable, bool useAsync)
    {
        var paragraph = new Paragraph(new Run(
            new Text("before:"), new Text("{{Value}}"), new Text(":after")));
        OpenXmlElement content = inTable ? new Table(new TableProperties(), new TableGrid(new GridColumn()), new TableRow(new TableCell(paragraph))) : paragraph;
        var bytes = await WordTemplate.Render(WordTemplate.Create(content), new { Value = value }, useAsync);
        using var stream = new MemoryStream(bytes);
        using var document = WordprocessingDocument.Open(stream, false);
        var actual = document.MainDocumentPart!.Document.Descendants<Paragraph>().Single();
        var text = string.Concat(actual.Descendants().Select(element => element switch
        {
            Text t => t.Text,
            Break => "\n",
            _ => ""
        }));
        Assert.Equal("before:" + value.Replace("\r\n", "\n") + ":after", text);
        Assert.Equal(value.Count(c => c == '\n'), actual.Descendants<Break>().Count());
        Assert.Empty(new OpenXmlValidator().Validate(document));
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(true, true)]
    [InlineData(false, false)]
    [InlineData(false, true)]
    public async Task CollectionAndMultilineTextKeepTheirOrder(bool itemsFirst, bool useAsync)
    {
        var items = new Text("{{Items}}");
        var value = new Text("{{Value}}");
        var template = WordTemplate.Create(new Paragraph(
            itemsFirst ? new Run(items, value) : new Run(value, items)));
        var bytes = await WordTemplate.Render(template,
            new { Items = new[] { "one", "two" }, Value = "a\nb" }, useAsync);
        using var stream = new MemoryStream(bytes);
        using var document = WordprocessingDocument.Open(stream, false);
        var elements = document.MainDocumentPart!.Document.Descendants()
            .Where(e => e is Text or Break)
            .Select(e => e is Break ? "\n" : e.InnerText);
        Assert.Equal(itemsFirst ? "one\ntwoa\nb" : "a\nbone\ntwo", string.Concat(elements));
        Assert.Equal(2, document.MainDocumentPart.Document.Descendants<Break>().Count());
        Assert.Empty(new OpenXmlValidator().Validate(document));
    }

    [Fact]
    public async Task RemovedCollectionPlaceholderIsNotSplitAgain()
    {
        var template = WordTemplate.Create(WordTemplate.Paragraph("{{Value}}\n"));
        var bytes = await WordTemplate.Render(template, new { Value = new[] { "one", "two" } }, false);
        using var stream = new MemoryStream(bytes);
        using var document = WordprocessingDocument.Open(stream, false);
        Assert.Equal("one\ntwo\n", document.MainDocumentPart!.Document.InnerText);
        Assert.DoesNotContain("{{Value}}", document.MainDocumentPart.Document.InnerText);
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(true, true)]
    [InlineData(false, false)]
    [InlineData(false, true)]
    public async Task ColoredLabelAndMultilineValueKeepTheirOrder(bool labelFirst, bool useAsync)
    {
        var label = new Text("{{Label}}");
        var value = new Text("{{Value}}");
        var template = WordTemplate.Create(new Paragraph(
            labelFirst ? new Run(label, value) : new Run(value, label)));
        var bytes = await WordTemplate.Render(template, new
        {
            Label = new MiniWordColorText { Text = "Label", FontColor = "#ff0000" },
            Value = "a\nb"
        }, useAsync);
        using var stream = new MemoryStream(bytes);
        using var document = WordprocessingDocument.Open(stream, false);
        var body = document.MainDocumentPart!.Document.Body!;
        var parts = body.Descendants().Where(e => e is Text or Break)
            .Select(e => e is Break ? "\n" : e.InnerText);
        Assert.Equal(labelFirst ? "Labela\nb" : "a\nbLabel", string.Concat(parts));
        Assert.Single(body.Descendants<Break>());
        var colored = Assert.Single(body.Descendants<Run>(), r => r.InnerText == "Label");
        Assert.Equal("ff0000", colored.RunProperties!.Color!.Val!.Value);
        Assert.Empty(new OpenXmlValidator().Validate(document));
    }
}
