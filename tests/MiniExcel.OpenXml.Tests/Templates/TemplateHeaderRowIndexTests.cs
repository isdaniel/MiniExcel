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

using ClosedXML.Excel;
using System.Xml.Linq;

namespace MiniExcelLib.OpenXml.Tests.Templates;

public class TemplateHeaderRowIndexTests
{
    private readonly OpenXmlTemplater _templater = MiniExcelV2.Templaters.GetOpenXmlTemplater();

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task EmptyPrefixMatchingHeaderAfterGroupPreservesAdjacentRows(bool useAsync)
    {
        var people = new[]
        {
            new { Name = "Jack", NameSuffix = "" },
            new { Name = "Mike", NameSuffix = "" }
        }.ToList();

        await AssertRows(people, useAsync,
            ["@group", "{{people.Name}}", "@endgroup", "Start", "@header{{people.NameSuffix}}", "End"],
            ["Jack", "Mike", "Start", "End"]);
    }

    [Theory]
    [InlineData("", false)]
    [InlineData("", true)]
    [InlineData(null, false)]
    [InlineData(null, true)]
    public async Task EntirelySkippedHeaderAfterGroupRemovesOnlyOneTemplateRow(string? department, bool useAsync)
    {
        var people = new[]
        {
            new { Name = "Jack", Department = department },
            new { Name = "Mike", Department = department },
            new { Name = "Alice", Department = department }
        }.ToList();

        await AssertRows(people, useAsync,
            ["@group", "{{people.Name}}", "@endgroup", "Start", "@header{{people.Department}}", "End"],
            ["Jack", "Mike", "Alice", "Start", "End"]);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task PartiallySkippedUngroupedHeaderPreservesRows(bool beforeGroup, bool useAsync)
    {
        var people = new List<Dictionary<string, object?>>
        {
            new() { ["Name"] = "Jack", ["Department"] = "" },
            new() { ["Name"] = "Mike", ["Department"] = "HR" }
        };

        string[] template = beforeGroup
            ? ["Start", "@header{{people.Department}}", "@group", "{{people.Name}}", "@endgroup", "End"]
            : ["@group", "{{people.Name}}", "@endgroup", "Start", "@header{{people.Department}}", "End"];
        string[] expected = beforeGroup
            ? ["Start", "HR", "Jack", "Mike", "End"]
            : ["Jack", "Mike", "Start", "HR", "End"];

        await AssertRows(people, useAsync, template, expected);
    }

    [Fact]
    public async Task MissingHeaderMemberAfterGroupPreservesAdjacentRows()
    {
        var people = new[] { new { Name = "Jack" }, new { Name = "Mike" } }.ToList();

        await AssertRows(people, true,
            ["@group", "{{people.Name}}", "@endgroup", "Start", "@header{{people.Department}}", "End"],
            ["Jack", "Mike", "Start", "End"]);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task FullySkippedHeaderOmitsItsConditionalFormatting(bool useAsync)
    {
        var people = new[]
        {
            new { Name = "Jack", NameSuffix = "" },
            new { Name = "Mike", NameSuffix = "" }
        }.ToList();
        using var template = CreateTemplate(
            ["@header{{people.NameSuffix}}", "End"],
            worksheet => worksheet.Cell("A1").AddConditionalFormat().WhenEquals("\"x\"").Fill.SetBackgroundColor(XLColor.Red));

        using var filled = await FillTemplate(template, new { people }, useAsync);

        Assert.Equal(["End"], ReadFirstColumn(filled));
        Assert.Empty(ReadConditionalFormatSqrefs(filled));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SkippedHeaderConditionalFormattingPreservesOtherRanges(bool useAsync)
    {
        var people = new[]
        {
            new { Name = "Jack", NameSuffix = "" },
            new { Name = "Mike", NameSuffix = "" }
        }.ToList();
        using var template = CreateTemplate(
            ["Start", "@header{{people.NameSuffix}}", "End"],
            worksheet => worksheet.Cell("A2").AddConditionalFormat().WhenEquals("\"x\"").Fill.SetBackgroundColor(XLColor.Red));
        SetConditionalFormatSqref(template, "A1 A2");

        using var filled = await FillTemplate(template, new { people }, useAsync);

        Assert.Equal(["Start", "End"], ReadFirstColumn(filled));
        Assert.Equal(["A1:A1"], ReadConditionalFormatSqrefs(filled));
    }

    private static MemoryStream CreateTemplate(string[] templateRows, Action<IXLWorksheet> configure)
    {
        using var workbook = new XLWorkbook();
        var sheet = workbook.AddWorksheet("Sheet1");
        for (var index = 0; index < templateRows.Length; index++)
            sheet.Cell(index + 1, 1).Value = templateRows[index];
        configure(sheet);

        var template = new MemoryStream();
        workbook.SaveAs(template);
        template.Position = 0;
        return template;
    }

    private async Task<MemoryStream> FillTemplate(MemoryStream template, object data, bool useAsync)
    {
        template.Position = 0;
        var filled = new MemoryStream();
        if (useAsync)
            await _templater.FillTemplateAsync(filled, template, data);
        else
            _templater.FillTemplate(filled, template, data);
        filled.Position = 0;
        return filled;
    }

    private static void SetConditionalFormatSqref(MemoryStream template, string sqref)
    {
        using (var archive = new ZipArchive(template, ZipArchiveMode.Update, leaveOpen: true))
        {
            var entry = archive.GetEntry("xl/worksheets/sheet1.xml")!;
            XDocument document;
            using (var stream = entry.Open())
                document = XDocument.Load(stream);
            document.Descendants().Single(element => element.Name.LocalName == "conditionalFormatting")
                .SetAttributeValue("sqref", sqref);
            entry.Delete();
            var updatedEntry = archive.CreateEntry("xl/worksheets/sheet1.xml");
            using (var stream = updatedEntry.Open())
                document.Save(stream);
        }
        template.Position = 0;
    }

    private static string[] ReadConditionalFormatSqrefs(Stream filled)
    {
        filled.Position = 0;
        using var archive = new ZipArchive(filled, ZipArchiveMode.Read, leaveOpen: true);
        using var worksheet = archive.GetEntry("xl/worksheets/sheet1.xml")!.Open();
        var document = XDocument.Load(worksheet);
        var ns = document.Root!.Name.Namespace;
        return document.Descendants(ns + "conditionalFormatting")
            .Select(element => element.Attribute("sqref")!.Value)
            .ToArray();
    }

    private static string[] ReadFirstColumn(Stream filled)
    {
        using var result = new XLWorkbook(filled);
        var sheet = result.Worksheet(1);
        return Enumerable.Range(1, sheet.LastRowUsed()!.RowNumber())
            .Select(row => sheet.Cell(row, 1).GetString())
            .ToArray();
    }

    private async Task AssertRows(object people, bool useAsync, string[] templateRows, string[] expected)
    {
        using var template = new MemoryStream();
        using (var workbook = new XLWorkbook())
        {
            var sheet = workbook.AddWorksheet("Sheet1");
            for (var index = 0; index < templateRows.Length; index++)
                sheet.Cell(index + 1, 1).Value = templateRows[index];
            workbook.SaveAs(template);
        }

        using var filled = new MemoryStream();
        if (useAsync)
            await _templater.FillTemplateAsync(filled, template, new { people });
        else
            _templater.FillTemplate(filled, template, new { people });

        // Validate the XML itself because spreadsheet readers may hide duplicate coordinates.
        filled.Position = 0;
        using (var archive = new ZipArchive(filled, ZipArchiveMode.Read, leaveOpen: true))
        {
            using var worksheet = archive.GetEntry("xl/worksheets/sheet1.xml")!.Open();
            var document = XDocument.Load(worksheet);
            var ns = document.Root!.Name.Namespace;
            var rows = document.Descendants(ns + "row").ToArray();
            Assert.Equal(Enumerable.Range(1, expected.Length).Select(i => i.ToString()),
                rows.Select(row => row.Attribute("r")!.Value));
            Assert.Equal(Enumerable.Range(1, expected.Length).Select(i => $"A{i}"),
                rows.SelectMany(row => row.Elements(ns + "c")).Select(cell => cell.Attribute("r")!.Value));
        }

        filled.Position = 0;
        using var result = new XLWorkbook(filled);
        var sheetResult = result.Worksheet(1);
        var actual = Enumerable.Range(1, sheetResult.LastRowUsed()!.RowNumber())
            .Select(row => sheetResult.Cell(row, 1).GetString()).ToArray();
        Assert.Equal(expected, actual);
    }
}
