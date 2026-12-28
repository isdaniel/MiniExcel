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
using DocumentFormat.OpenXml.Spreadsheet;
using Apache.Luovell.OpenXml.FluentMapping;
using Apache.Luovell.Tests.Common.Utils;
using SpreadsheetCellValues = DocumentFormat.OpenXml.Spreadsheet.CellValues;

namespace Apache.Luovell.OpenXml.Tests.Issues;

public class Issue1116Tests
{
    private readonly OpenXmlImporter _excelImporter = MiniExcelV2.Importers.GetOpenXmlImporter();
    private readonly OpenXmlExporter _excelExporter = MiniExcelV2.Exporters.GetOpenXmlExporter();

    private class City
    {
        public string? Name { get; set; }
        public string? Country { get; set; }
        public string? River { get; set; }
    }

    [Fact]
    public void Query_ReadsEveryCellOfRowAppendedWithOpenXmlSdk()
    {
        using var file = AutoDeletingPath.Create();
        CreateFileWithAppendedRow(file.ToString());

        var rows = _excelImporter.Query(file.ToString()).ToList();

        Assert.Equal(4, rows.Count);
        AssertCells((object)rows[2], ("A", "Vienna"), ("B", "Austria"), ("C", "Danube"));
        AssertCells((object)rows[3], ("A", "Rome"), ("B", "Italy"), ("C", "Tiber"));
    }

    [Fact]
    public async Task QueryAsync_ReadsEveryCellOfRowAppendedWithOpenXmlSdk()
    {
        using var file = AutoDeletingPath.Create();
        CreateFileWithAppendedRow(file.ToString());

        var rows = await _excelImporter.QueryAsync(file.ToString()).ToListAsync();

        Assert.Equal(4, rows.Count);
        AssertCells((object)rows[2], ("A", "Vienna"), ("B", "Austria"), ("C", "Danube"));
        AssertCells((object)rows[3], ("A", "Rome"), ("B", "Italy"), ("C", "Tiber"));
    }

    [Fact]
    public async Task Query_KeepsAppendedRowWhenItsLastCellIsEmpty()
    {
        using var file = AutoDeletingPath.Create();
        CreateFile(file.ToString());
        AppendRow(file.ToString(), CreateCell("Rome"), CreateCell("Italy"), CreateCell(""));

        var rows = _excelImporter.Query(file.ToString()).ToList();
        var asyncRows = await _excelImporter.QueryAsync(file.ToString()).ToListAsync();

        AssertCells((object)rows[^1], ("A", "Rome"), ("B", "Italy"), ("C", null));
        AssertCells((object)asyncRows[^1], ("A", "Rome"), ("B", "Italy"), ("C", null));
    }

    [Fact]
    public void TypedQuery_MapsRowAppendedWithOpenXmlSdk()
    {
        using var file = AutoDeletingPath.Create();
        CreateFileWithAppendedRow(file.ToString());

        var rows = _excelImporter.Query<City>(file.ToString()).ToList();

        Assert.Equal(3, rows.Count);
        AssertCity(rows[1], "Vienna", "Austria", "Danube");
        AssertCity(rows[2], "Rome", "Italy", "Tiber");
    }

    [Fact]
    public async Task TypedQueryAsync_MapsRowAppendedWithOpenXmlSdk()
    {
        using var file = AutoDeletingPath.Create();
        CreateFileWithAppendedRow(file.ToString());

        var rows = await _excelImporter.QueryAsync<City>(file.ToString()).ToListAsync();

        Assert.Equal(3, rows.Count);
        AssertCity(rows[1], "Vienna", "Austria", "Danube");
        AssertCity(rows[2], "Rome", "Italy", "Tiber");
    }

    [Fact]
    public void QueryRange_KeepsOnlyRequestedColumnsOfAppendedRow()
    {
        using var file = AutoDeletingPath.Create();
        CreateFileWithAppendedRow(file.ToString());

        var rows = _excelImporter.QueryRange(file.ToString(), startCell: "B3", endCell: "B4").ToList();

        Assert.Equal(2, rows.Count);
        AssertCells((object)rows[0], ("B", "Austria"));
        AssertCells((object)rows[1], ("B", "Italy"));
    }

    [Fact]
    public async Task QueryRangeAsync_KeepsOnlyRequestedColumnsOfAppendedRow()
    {
        using var file = AutoDeletingPath.Create();
        CreateFileWithAppendedRow(file.ToString());

        var rows = await _excelImporter.QueryRangeAsync(file.ToString(), startCell: "B3", endCell: "B4").ToListAsync();

        Assert.Equal(2, rows.Count);
        AssertCells((object)rows[0], ("B", "Austria"));
        AssertCells((object)rows[1], ("B", "Italy"));
    }

    [Fact]
    public void FluentMapping_MapsRowAppendedWithOpenXmlSdk()
    {
        using var file = AutoDeletingPath.Create();
        CreateFileWithAppendedRow(file.ToString());

        var importer = MiniExcelV2.Importers.GetMappingImporter(CreateMappingRegistry());
        var rows = importer.Query<City>(file.ToString()).ToList();

        // the header row is read as an item too
        Assert.Equal(4, rows.Count);
        AssertCity(rows[2], "Vienna", "Austria", "Danube");
        AssertCity(rows[3], "Rome", "Italy", "Tiber");
    }

    [Fact]
    public async Task FluentMappingAsync_MapsRowAppendedWithOpenXmlSdk()
    {
        using var file = AutoDeletingPath.Create();
        CreateFileWithAppendedRow(file.ToString());

        var importer = MiniExcelV2.Importers.GetMappingImporter(CreateMappingRegistry());
        var rows = await importer.QueryAsync<City>(file.ToString()).ToListAsync();

        Assert.Equal(4, rows.Count);
        AssertCity(rows[2], "Vienna", "Austria", "Danube");
        AssertCity(rows[3], "Rome", "Italy", "Tiber");
    }

    [Fact]
    public void FillMergedCellsSkipsLookupForCellsWithoutReferences()
    {
        using var file = AutoDeletingPath.Create();
        CreateFileWithMixedRow(file.ToString());
        var config = new OpenXmlConfiguration { FillMergedCells = true };

        var row = _excelImporter.Query(file.ToString(), configuration: config).Last();

        AssertCells((object)row, ("A", "first"), ("B", null), ("C", "third"), ("D", "fourth"));
    }

    [Fact]
    public async Task MappingReaderSkipsMergeLookupForCellsWithoutReferences()
    {
        using var file = AutoDeletingPath.Create();
        CreateFileWithMixedRow(file.ToString());
        var config = new OpenXmlConfiguration { FillMergedCells = true };
        await using var stream = File.OpenRead(file.ToString());
        await using var reader = await OpenXmlMappingReader.CreateAsync(stream, config);

        var rows = await reader.QueryMappedAsync(null).ToListAsync();

        Assert.Equal("first", rows[^1].GetCell(0));
        Assert.Equal("third", rows[^1].GetCell(2));
        Assert.Equal("fourth", rows[^1].GetCell(3));
    }

    [Fact]
    public void Query_CellWithoutReferenceFollowsPreviousCell()
    {
        using var file = AutoDeletingPath.Create();
        CreateFileWithMixedRow(file.ToString());

        var row = _excelImporter.Query(file.ToString()).Last();

        AssertCells((object)row, ("A", "first"), ("B", null), ("C", "third"), ("D", "fourth"));
    }

    [Fact]
    public async Task QueryAsync_CellWithoutReferenceFollowsPreviousCell()
    {
        using var file = AutoDeletingPath.Create();
        CreateFileWithMixedRow(file.ToString());

        var rows = await _excelImporter.QueryAsync(file.ToString()).ToListAsync();

        AssertCells((object)rows[^1], ("A", "first"), ("B", null), ("C", "third"), ("D", "fourth"));
    }

    [Fact]
    public void FluentMapping_CellWithoutReferenceFollowsPreviousCell()
    {
        using var file = AutoDeletingPath.Create();
        CreateFileWithMixedRow(file.ToString());

        var registry = new MappingRegistry();
        registry.Configure<City>(cfg =>
        {
            cfg.Property(p => p.Name).ToCell("A1");
            cfg.Property(p => p.Country).ToCell("C1");
            cfg.Property(p => p.River).ToCell("D1");
        });

        var row = MiniExcelV2.Importers.GetMappingImporter(registry).Query<City>(file.ToString()).Last();

        AssertCity(row, "first", "third", "fourth");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Query_ReadsSheetWhereNoCellHasReference(bool keepDimension)
    {
        using var file = AutoDeletingPath.Create();
        CreateFile(file.ToString());
        EditSheet(file.ToString(), worksheet =>
        {
            foreach (var cell in worksheet.Descendants<Cell>())
                cell.CellReference = null;

            if (!keepDimension)
                worksheet.SheetDimension!.Remove();
        });

        var rows = _excelImporter.Query(file.ToString(), hasHeaderRow: true).ToList();

        Assert.Equal(2, rows.Count);
        AssertCells((object)rows[0], ("Name", "London"), ("Country", "England"), ("River", "Thames"));
        AssertCells((object)rows[1], ("Name", "Vienna"), ("Country", "Austria"), ("River", "Danube"));
    }

    private void CreateFile(string path)
    {
        City[] cities =
        [
            new() { Name = "London", Country = "England", River = "Thames" },
            new() { Name = "Vienna", Country = "Austria", River = "Danube" }
        ];
        _excelExporter.Export(path, cities);
    }

    private void CreateFileWithAppendedRow(string path)
    {
        CreateFile(path);
        AppendRow(path, CreateCell("Rome"), CreateCell("Italy"), CreateCell("Tiber"));
    }

    private void CreateFileWithMixedRow(string path)
    {
        CreateFile(path);
        AppendRow(path, CreateCell("first"), CreateCell("third", "C4"), CreateCell("fourth"));
    }

    private static void AppendRow(string path, params Cell[] cells) => EditSheet(path, worksheet =>
    {
        // these tests are about sheets with a dimension, without one the columns are always counted
        Assert.NotNull(worksheet.SheetDimension);
        Assert.Contains(cells, cell => cell.CellReference is null);

        Row row = new();
        foreach (var cell in cells)
        {
            row.Append(cell);
        }
        worksheet.GetFirstChild<SheetData>()!.Append(row);
    });

    private static void EditSheet(string path, Action<Worksheet> edit)
    {
        using var document = SpreadsheetDocument.Open(path, true);
        var worksheet = document.WorkbookPart!.WorksheetParts.Single().Worksheet!;
        edit(worksheet);
        worksheet.Save();
    }

    private static Cell CreateCell(string value, string? reference = null)
    {
        Cell cell = new()
        {
            CellValue = new CellValue(value),
            DataType = new EnumValue<SpreadsheetCellValues>(SpreadsheetCellValues.String)
        };

        // assigning a null string would write r="" instead of leaving the attribute out
        if (reference is not null)
            cell.CellReference = reference;

        return cell;
    }

    private static MappingRegistry CreateMappingRegistry()
    {
        var registry = new MappingRegistry();
        registry.Configure<City>(cfg =>
        {
            cfg.Property(p => p.Name).ToCell("A1");
            cfg.Property(p => p.Country).ToCell("B1");
            cfg.Property(p => p.River).ToCell("C1");
        });
        return registry;
    }

    private static void AssertCells(object row, params (string Column, object? Value)[] expected)
    {
        var actual = (IDictionary<string, object?>)row;
        Assert.Equal(expected, actual.Select(cell => (cell.Key, cell.Value)));
    }

    private static void AssertCity(City city, string name, string country, string river)
    {
        Assert.Equal((name, country, river), (city.Name, city.Country, city.River));
    }
}
