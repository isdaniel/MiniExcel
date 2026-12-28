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

using System.Xml.Linq;
using ClosedXML.Excel;
using Apache.Luovell.OpenXml.Tests.Utils;
using Apache.Luovell.Tests.Common.Utils;

namespace Apache.Luovell.OpenXml.Tests.Issues;

/// <summary>
/// Issue #1620: on a sheet whose elements use a namespace prefix (the exporter writes x:, ClosedXML does too)
/// MergeSameCells wrote the merged ranges as &lt;xmergeCell&gt; instead of &lt;x:mergeCell&gt;, so the file had no merged
/// cells for anything that reads it.
/// </summary>
public class Issue1620Tests
{
    private static readonly XNamespace Main = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";

    private readonly OpenXmlImporter _importer = MiniExcelV2.Importers.GetOpenXmlImporter();
    private readonly OpenXmlExporter _exporter = MiniExcelV2.Exporters.GetOpenXmlExporter();
    private readonly OpenXmlTemplater _templater = MiniExcelV2.Templaters.GetOpenXmlTemplater();

    // The exporter writes the sheet with the x: prefix. Row 1 is the header, the two tag rows are removed by the merge,
    // which leaves Fruit in A2:A3 and Vegetable in A4:A6.
    private AutoDeletingPath ExportSheetWithMergeTags()
    {
        var path = AutoDeletingPath.Create();
        _exporter.Export(path.FilePath, new[]
        {
            new { Group = "@merge", Item = "" },
            new { Group = "Fruit", Item = "Apple" },
            new { Group = "Fruit", Item = "Pear" },
            new { Group = "Vegetable", Item = "Leek" },
            new { Group = "Vegetable", Item = "Kale" },
            new { Group = "Vegetable", Item = "Bean" },
            new { Group = "@endmerge", Item = "" }
        });

        Assert.Contains("<x:worksheet ", SheetMarkupAssert.ReadSheetXml(path.FilePath));
        return path;
    }

    // the ranges as they are in the sheet xml, where every child of mergeCells has to be a mergeCell of the
    // spreadsheet namespace, and as ClosedXML reads them
    private static void AssertMergedRanges(string path, params string[] expected)
    {
        var worksheet = XDocument.Parse(SheetMarkupAssert.ReadSheetXml(path)).Root!;
        var mergeCells = Assert.Single(worksheet.Elements(Main + "mergeCells"));
        var children = mergeCells.Elements().ToList();

        Assert.All(children, child => Assert.Equal(Main + "mergeCell", child.Name));
        Assert.Equal(expected, children.Select(child => (string?)child.Attribute("ref")));
        Assert.Equal(expected.Length, (int?)mergeCells.Attribute("count"));

        using var workbook = new XLWorkbook(path);
        var ranges = workbook.Worksheet(1).MergedRanges.Select(range => range.RangeAddress.ToString());
        Assert.Equal(expected.OrderBy(r => r, StringComparer.Ordinal), ranges.OrderBy(r => r, StringComparer.Ordinal));
    }

    private void AssertFruitAndVegetableRows(string path)
    {
        var rows = _importer.Query(path, hasHeaderRow: true).ToList();
        Assert.Equal(["Fruit", "Fruit", "Vegetable", "Vegetable", "Vegetable"], rows.Select(row => (string)row.Group));
        Assert.Equal(["Apple", "Pear", "Leek", "Kale", "Bean"], rows.Select(row => (string)row.Item));
    }

    [Fact]
    public void MergeSameCells_OnExportedSheet_WritesMergeCellElements()
    {
        using var exported = ExportSheetWithMergeTags();
        using var merged = AutoDeletingPath.Create();

        _templater.MergeSameCells(merged.FilePath, exported.FilePath);

        AssertMergedRanges(merged.FilePath, "A2:A3", "A4:A6");
        AssertFruitAndVegetableRows(merged.FilePath);
    }

    [Fact]
    public async Task MergeSameCells_OnExportedSheet_WritesMergeCellElements_Async()
    {
        using var exported = ExportSheetWithMergeTags();
        using var merged = AutoDeletingPath.Create();

        await _templater.MergeSameCellsAsync(merged.FilePath, exported.FilePath);

        AssertMergedRanges(merged.FilePath, "A2:A3", "A4:A6");
        AssertFruitAndVegetableRows(merged.FilePath);
    }

    [Fact]
    public void MergeSameCells_FromBytesToStream_WritesMergeCellElements()
    {
        using var exported = ExportSheetWithMergeTags();
        using var merged = AutoDeletingPath.Create();

        using (var stream = File.Create(merged.FilePath))
        {
            _templater.MergeSameCells(stream, File.ReadAllBytes(exported.FilePath));
        }

        AssertMergedRanges(merged.FilePath, "A2:A3", "A4:A6");
        AssertFruitAndVegetableRows(merged.FilePath);
    }

    [Fact]
    public async Task MergeSameCells_FromBytesToStream_WritesMergeCellElements_Async()
    {
        using var exported = ExportSheetWithMergeTags();
        using var merged = AutoDeletingPath.Create();

        await using (var stream = File.Create(merged.FilePath))
        {
            await _templater.MergeSameCellsAsync(stream, await File.ReadAllBytesAsync(exported.FilePath));
        }

        AssertMergedRanges(merged.FilePath, "A2:A3", "A4:A6");
        AssertFruitAndVegetableRows(merged.FilePath);
    }

    [Fact]
    public void MergeSameCells_OnSheetWrittenByClosedXml_WritesMergeCellElements()
    {
        // ClosedXML writes its sheets with the x: prefix as well
        using var source = AutoDeletingPath.Create();
        using (var workbook = new XLWorkbook())
        {
            var sheet = workbook.AddWorksheet("Sheet1");
            string[] values = ["@merge", "North", "North", "South", "South", "@endmerge"];
            for (var i = 0; i < values.Length; i++)
                sheet.Cell(i + 1, 1).Value = values[i];
            workbook.SaveAs(source.FilePath);
        }

        Assert.Contains("<x:worksheet ", SheetMarkupAssert.ReadSheetXml(source.FilePath));

        using var merged = AutoDeletingPath.Create();
        _templater.MergeSameCells(merged.FilePath, source.FilePath);

        AssertMergedRanges(merged.FilePath, "A1:A2", "A3:A4");
        var rows = _importer.Query(merged.FilePath).ToList();
        Assert.Equal(["North", "North", "South", "South"], rows.Select(row => (string)row.A));
    }

    // guards: they pass without the fix as well

    [Fact]
    public void MergeSameCells_OnSheetWithDefaultNamespace_StillWritesMergeCellElements()
    {
        // the sheet of this file has no prefix, so there is none to put in front of mergeCell
        using var merged = AutoDeletingPath.Create();

        _templater.MergeSameCells(merged.FilePath, PathHelper.GetFile("xlsx/TestMergeWithTag.xlsx"));

        AssertMergedRanges(merged.FilePath, "A2:A4", "C3:C4", "A7:A8");
    }

    [Fact]
    public void FillTemplate_OnTemplateWithPrefixAndMergedRange_KeepsTheRange()
    {
        // filling a template takes the prefix off the worksheet before it gets to the merged ranges
        using var template = AutoDeletingPath.Create();
        using (var workbook = new XLWorkbook())
        {
            var sheet = workbook.AddWorksheet("Sheet1");
            sheet.Cell("A1").Value = "Title";
            sheet.Range("A1:B1").Merge();
            sheet.Cell("A2").Value = "{{name}}";
            workbook.SaveAs(template.FilePath);
        }

        using var filled = AutoDeletingPath.Create();
        _templater.FillTemplate(filled.FilePath, template.FilePath, new { name = "Jack" });

        AssertMergedRanges(filled.FilePath, "A1:B1");
        var rows = _importer.Query(filled.FilePath).ToList();
        Assert.Equal("Title", rows[0].A);
        Assert.Equal("Jack", rows[1].A);
    }
}
