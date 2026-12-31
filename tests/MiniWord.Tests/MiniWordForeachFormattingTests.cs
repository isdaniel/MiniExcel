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
using DocumentFormat.OpenXml.Wordprocessing;
using Xunit;
using WordUnderline = DocumentFormat.OpenXml.Wordprocessing.UnderlineValues;

namespace Apache.Luovell.Tests.Word;

public class MiniWordForeachFormattingTests
{
    [Fact]
    public void ForeachInTablePreservesFormattingOfEachField()
    {
        var paragraph = new Paragraph(
            new Run(new Text("{{foreach{{Rows.Details.Index}}. ")),
            new Run(new RunProperties(new Underline { Val = WordUnderline.Single }), new Text("{{Rows.Details.Name}}")),
            new Run(new Text(" (")),
            new Run(new RunProperties(new Bold()), new Text("{{Rows.Details.City}}")),
            new Run(new Text(")endforeach}}")));
        var table = new Table(new TableRow(new TableCell(WordTemplate.Paragraph("{{Rows.Label}}")),
            new TableCell(paragraph)));
        var details = new List<MiniWordForeach>
        {
            new() { Value = new() { ["Index"] = 1, ["Name"] = "Ada", ["City"] = "London" }, Separator = ", " },
            new() { Value = new() { ["Index"] = 2, ["Name"] = "Lin", ["City"] = "Paris" } }
        };
        var data = new { Rows = new[] { new { Label = "Guests", Details = details } } };

        var result = Render(table, data);

        var cell = result.Descendants<TableCell>().Last();
        Assert.Equal("1. Ada (London), 2. Lin (Paris)", cell.InnerText);
        var runs = cell.Descendants<Run>().Where(r => r.InnerText.Length > 0).ToArray();
        var underlined = runs.Where(r => r.RunProperties?.Underline?.Val?.Value == WordUnderline.Single);
        var bold = runs.Where(r => r.RunProperties?.Bold != null);
        Assert.Equal(["Ada", "Lin"], underlined.Select(r => r.InnerText));
        Assert.Equal(["London", "Paris"], bold.Select(r => r.InnerText));
    }

    [Fact]
    public void ForeachWithSplitTagsUnderlinesOnlyTheValues()
    {
        var paragraph = new Paragraph(
            new Run(new Text("Names: {{fore")),
            new Run(new Text("ach{{")),
            new Run(new RunProperties(new Underline { Val = WordUnderline.Single }), new Text("Items.Na")),
            new Run(new Text("me}}endforeach}}.")));
        var data = new Dictionary<string, object>
        {
            ["Items"] = new List<MiniWordForeach>
            {
                new() { Value = new() { ["Name"] = "Ada" }, Separator = " / " },
                new() { Value = new() { ["Name"] = "Lin" } }
            }
        };

        var result = Render(paragraph, data);

        Assert.Equal("Names: Ada / Lin.", result.InnerText);
        var underlined = result.Descendants<Run>().Where(r => r.RunProperties?.Underline != null);
        Assert.Equal(["Ada", "Lin"], underlined.Select(r => r.InnerText));
    }

    [Fact]
    public void SplitForeachResolvesGlobalPlaceholdersForEachItem()
    {
        var paragraph = new Paragraph(
            new Run(new Text("{{foreach{{Prefix}} ")),
            new Run(new RunProperties(new Bold()), new Text("{{Items.Name}}")),
            new Run(new Text("endforeach}}")));
        var data = new Dictionary<string, object>
        {
            ["Prefix"] = "Dr.",
            ["Items"] = new List<MiniWordForeach>
            {
                new() { Value = new() { ["Name"] = "Ada" } },
                new() { Value = new() { ["Name"] = "Lin" } }
            }
        };

        var result = Render(paragraph, data);

        Assert.Equal("Dr. AdaDr. Lin", result.InnerText);
        var bold = result.Descendants<Run>().Where(r => r.RunProperties?.Bold != null);
        Assert.Equal(["Ada", "Lin"], bold.Select(r => r.InnerText));
    }

    [Fact]
    public void SplitForeachFormatsDatesLikeASingleRun()
    {
        var date = new DateTime(2025, 3, 14, 15, 9, 26);
        var data = new Dictionary<string, object>
        {
            ["Items"] = new List<MiniWordForeach>
            {
                new() { Value = new() { ["Date"] = date } }
            }
        };
        var single = WordTemplate.Paragraph("{{foreach{{Items.Date}}endforeach}}");
        var split = new Paragraph(
            new Run(new Text("{{foreach")),
            new Run(new RunProperties(new Italic()), new Text("{{Items.Date}}")),
            new Run(new Text("endforeach}}")));

        var expected = Render(single, data).InnerText;

        Assert.Equal(date.ToString(), expected);
        Assert.Equal(expected, Render(split, data).InnerText);
    }

    [Fact]
    public void ForeachKeepsTheSeparatorBetweenVisibleItemsPlain()
    {
        var paragraph = new Paragraph(
            new Run(new Text("{{foreach{{if({{Items.Show}},==,1)if")),
            new Run(new RunProperties(new Italic()), new Text("{{Items.Name}}")),
            new Run(new Text("endif}}endforeach}}")));
        var data = new Dictionary<string, object>
        {
            ["Items"] = new List<MiniWordForeach>
            {
                new() { Value = new() { ["Show"] = 1, ["Name"] = "Ada" }, Separator = " / " },
                new() { Value = new() { ["Show"] = 0, ["Name"] = "Sam" }, Separator = " | " },
                new() { Value = new() { ["Show"] = 1, ["Name"] = "Lin" } }
            }
        };

        var result = Render(paragraph, data);

        Assert.Equal("Ada / Lin", result.InnerText);
        var italic = result.Descendants<Run>().Where(r => r.RunProperties?.Italic != null);
        Assert.Equal(["Ada", "Lin"], italic.Select(r => r.InnerText));
    }

    private static Body Render(OpenXmlElement content, object data)
    {
        var template = WordTemplate.Create(content);
        using var output = new MemoryStream();
        MiniWord.SaveAsByTemplate(output, template, data);
        output.Position = 0;
        using var rendered = WordprocessingDocument.Open(output, false);
        return rendered.MainDocumentPart!.Document.Body!;
    }
}
