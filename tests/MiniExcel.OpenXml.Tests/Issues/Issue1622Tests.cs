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
using Apache.Luovell.OpenXml.Models;
using Apache.Luovell.OpenXml.Tests.Utils;
using Apache.Luovell.Tests.Common.Utils;

namespace Apache.Luovell.OpenXml.Tests.Issues;

// #1622: GetSheetDimensions threw IndexOutOfRangeException on <dimension ref="A1"/>
public class Issue1622Tests
{
    private readonly OpenXmlImporter _excelImporter = MiniExcelV2.Importers.GetOpenXmlImporter();
    private readonly OpenXmlExporter _excelExporter = MiniExcelV2.Exporters.GetOpenXmlExporter();

    [Fact]
    public void GetSheetDimensions_ReadsEmptySheetWrittenByExporter()
    {
        using var file = AutoDeletingPath.Create();
        CreateEmptyFile(file.ToString());

        var dimensions = _excelImporter.GetSheetDimensions(file.ToString());

        var range = Assert.Single(dimensions);
        AssertRange(range, "A1", "A1", rows: 1, columns: 1);
    }

    [Fact]
    public async Task GetSheetDimensionsAsync_ReadsEmptySheetWrittenByExporter()
    {
        using var file = AutoDeletingPath.Create();
        CreateEmptyFile(file.ToString());

        var dimensions = await _excelImporter.GetSheetDimensionsAsync(file.ToString());

        var range = Assert.Single(dimensions);
        AssertRange(range, "A1", "A1", rows: 1, columns: 1);
    }

    [Fact]
    public void GetSheetDimensions_ReadsEmptySheetFromStream()
    {
        using var file = AutoDeletingPath.Create();
        CreateEmptyFile(file.ToString());

        using var stream = File.OpenRead(file.ToString());
        var dimensions = _excelImporter.GetSheetDimensions(stream, leaveOpen: true);

        var range = Assert.Single(dimensions);
        AssertRange(range, "A1", "A1", rows: 1, columns: 1);
        Assert.True(stream.CanRead);
    }

    [Fact]
    public async Task GetSheetDimensionsAsync_ReadsEmptySheetFromStream()
    {
        using var file = AutoDeletingPath.Create();
        CreateEmptyFile(file.ToString());

        await using var stream = File.OpenRead(file.ToString());
        var dimensions = await _excelImporter.GetSheetDimensionsAsync(stream, leaveOpen: true);

        var range = Assert.Single(dimensions);
        AssertRange(range, "A1", "A1", rows: 1, columns: 1);
        Assert.True(stream.CanRead);
    }

    [Fact]
    public void GetSheetDimensions_ReadsWorkbookWithAnEmptySheet()
    {
        using var file = AutoDeletingPath.Create();
        CreateFileWithFilledAndEmptySheet(file.ToString());

        var dimensions = _excelImporter.GetSheetDimensions(file.ToString());

        Assert.Equal(2, dimensions.Count);
        AssertRange(dimensions[0], "A1", "B3", rows: 3, columns: 2);
        AssertRange(dimensions[1], "A1", "A1", rows: 1, columns: 1);
    }

    [Fact]
    public async Task GetSheetDimensionsAsync_ReadsWorkbookWithAnEmptySheet()
    {
        using var file = AutoDeletingPath.Create();
        CreateFileWithFilledAndEmptySheet(file.ToString());

        var dimensions = await _excelImporter.GetSheetDimensionsAsync(file.ToString());

        Assert.Equal(2, dimensions.Count);
        AssertRange(dimensions[0], "A1", "B3", rows: 3, columns: 2);
        AssertRange(dimensions[1], "A1", "A1", rows: 1, columns: 1);
    }

    [Fact]
    public void GetSheetDimensions_ReadsEmptySheetWrittenByClosedXml()
    {
        using var file = AutoDeletingPath.Create();
        CreateEmptyFileWithClosedXml(file.ToString());

        var dimensions = _excelImporter.GetSheetDimensions(file.ToString());

        var range = Assert.Single(dimensions);
        AssertRange(range, "A1", "A1", rows: 1, columns: 1);
    }

    [Fact]
    public async Task GetSheetDimensionsAsync_ReadsEmptySheetWrittenByClosedXml()
    {
        using var file = AutoDeletingPath.Create();
        CreateEmptyFileWithClosedXml(file.ToString());

        var dimensions = await _excelImporter.GetSheetDimensionsAsync(file.ToString());

        var range = Assert.Single(dimensions);
        AssertRange(range, "A1", "A1", rows: 1, columns: 1);
    }

    [Fact]
    public void GetSheetDimensions_ReadsSingleCellReferenceOtherThanA1()
    {
        using var file = AutoDeletingPath.Create();
        WorkbookFixture.CreateSingleCellDimension(file.ToString());
        var path = file.ToString();
        Assert.Equal("C2", SheetHelper.GetFirstSheetDimensionRefValue(path));

        var dimensions = _excelImporter.GetSheetDimensions(path);

        // rows and columns are counted from A1, the same as for C2:C2 and as Query does for this file
        var range = Assert.Single(dimensions);
        AssertRange(range, "C2", "C2", rows: 2, columns: 3);
    }

    [Fact]
    public async Task GetSheetDimensionsAsync_ReadsSingleCellReferenceOtherThanA1()
    {
        using var file = AutoDeletingPath.Create();
        WorkbookFixture.CreateSingleCellDimension(file.ToString());
        var path = file.ToString();
        Assert.Equal("C2", SheetHelper.GetFirstSheetDimensionRefValue(path));

        var dimensions = await _excelImporter.GetSheetDimensionsAsync(path);

        var range = Assert.Single(dimensions);
        AssertRange(range, "C2", "C2", rows: 2, columns: 3);
    }

    [Fact]
    public async Task GetSheetDimensions_StillReadsRangeReference()
    {
        using var file = AutoDeletingPath.Create();
        _excelExporter.Export(file.ToString(), CreateRows());
        Assert.Equal("A1:B3", SheetHelper.GetFirstSheetDimensionRefValue(file.ToString()));

        var dimensions = _excelImporter.GetSheetDimensions(file.ToString());
        var asyncDimensions = await _excelImporter.GetSheetDimensionsAsync(file.ToString());

        AssertRange(Assert.Single(dimensions), "A1", "B3", rows: 3, columns: 2);
        AssertRange(Assert.Single(asyncDimensions), "A1", "B3", rows: 3, columns: 2);
    }

    private static object[] CreateRows() =>
    [
        new { Name = "Jack", Age = 25 },
        new { Name = "Mike", Age = 44 }
    ];

    private void CreateEmptyFile(string path)
    {
        // nothing to write, so the sheet only gets <dimension ref="A1"/> and an empty sheetData
        _excelExporter.Export(path, new List<Dictionary<string, object>>());
        Assert.Equal("A1", SheetHelper.GetFirstSheetDimensionRefValue(path));
    }

    private void CreateFileWithFilledAndEmptySheet(string path)
    {
        var sheets = new Dictionary<string, object>
        {
            ["Filled"] = CreateRows(),
            ["Empty"] = new List<Dictionary<string, object>>()
        };
        _excelExporter.Export(path, sheets);
    }

    private static void CreateEmptyFileWithClosedXml(string path)
    {
        using (var workbook = new XLWorkbook())
        {
            workbook.AddWorksheet("Sheet1");
            workbook.SaveAs(path);
        }

        // ClosedXML gives an empty sheet the same single cell dimension as Excel does
        Assert.Equal("A1", SheetHelper.GetFirstSheetDimensionRefValue(path));
    }

    private static void AssertRange(ExcelRange range, string startCell, string endCell, int rows, int columns)
    {
        Assert.Equal((startCell, endCell), (range.StartCell, range.EndCell));
        Assert.Equal((1, rows, rows), (range.Rows.StartIndex, range.Rows.EndIndex, range.Rows.Count));
        Assert.Equal((1, columns, columns), (range.Columns.StartIndex, range.Columns.EndIndex, range.Columns.Count));
    }
}
