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

using Apache.Luovell.OpenXml.Tests.Utils;
using Apache.Luovell.Tests.Common.Utils;

namespace Apache.Luovell.OpenXml.Tests.Issues;

public class Issue1618Tests
{
    // Excel writes a row without cells as a self-closing element, for example when only its height was changed
    private const string EmptyRow = """<row r="3" ht="30" customHeight="1"/>""";

    private readonly OpenXmlImporter _excelImporter = MiniExcelV2.Importers.GetOpenXmlImporter();
    private readonly OpenXmlExporter _excelExporter = MiniExcelV2.Exporters.GetOpenXmlExporter();
    private readonly OpenXmlConfiguration _ignoreEmptyRows = new() { IgnoreEmptyRows = true };

    private class City
    {
        public string? Name { get; set; }
    }

    [Fact]
    public void Query_IgnoreEmptyRows_ReturnsRowsAfterSelfClosingRow()
    {
        using var file = AutoDeletingPath.Create();
        CreateFile(file.ToString(), Row(1, "Name"), Row(2, "Vienna"), EmptyRow, Row(4, "Rome"), Row(5, "Paris"));

        var rows = _excelImporter.Query(file.ToString(), hasHeaderRow: true, configuration: _ignoreEmptyRows).ToList();

        Assert.Equal(new[] { "Vienna", "Rome", "Paris" }, Column(rows, "Name"));
    }

    [Fact]
    public async Task QueryAsync_IgnoreEmptyRows_ReturnsRowsAfterSelfClosingRow()
    {
        using var file = AutoDeletingPath.Create();
        CreateFile(file.ToString(), Row(1, "Name"), Row(2, "Vienna"), EmptyRow, Row(4, "Rome"), Row(5, "Paris"));

        var rows = await _excelImporter.QueryAsync(file.ToString(), hasHeaderRow: true, configuration: _ignoreEmptyRows).ToListAsync();

        Assert.Equal(new[] { "Vienna", "Rome", "Paris" }, Column(rows, "Name"));
    }

    [Fact]
    public void TypedQuery_IgnoreEmptyRows_ReturnsRowsAfterSelfClosingRow()
    {
        using var file = AutoDeletingPath.Create();
        CreateFile(file.ToString(), Row(1, "Name"), Row(2, "Vienna"), EmptyRow, Row(4, "Rome"), Row(5, "Paris"));

        var rows = _excelImporter.Query<City>(file.ToString(), configuration: _ignoreEmptyRows).ToList();

        Assert.Equal(new[] { "Vienna", "Rome", "Paris" }, rows.Select(city => city.Name));
    }

    [Fact]
    public async Task TypedQueryAsync_IgnoreEmptyRows_ReturnsRowsAfterSelfClosingRow()
    {
        using var file = AutoDeletingPath.Create();
        CreateFile(file.ToString(), Row(1, "Name"), Row(2, "Vienna"), EmptyRow, Row(4, "Rome"), Row(5, "Paris"));

        var rows = await _excelImporter.QueryAsync<City>(file.ToString(), configuration: _ignoreEmptyRows).ToListAsync();

        Assert.Equal(new[] { "Vienna", "Rome", "Paris" }, rows.Select(city => city.Name));
    }

    [Fact]
    public async Task QueryRange_IgnoreEmptyRows_ReturnsRowsAfterSelfClosingRow()
    {
        using var file = AutoDeletingPath.Create();
        CreateFile(file.ToString(), Row(1, "Name"), Row(2, "Vienna"), EmptyRow, Row(4, "Rome"), Row(5, "Paris"));

        var rows = _excelImporter.QueryRange(file.ToString(), startCell: "A2", endCell: "A5", configuration: _ignoreEmptyRows).ToList();
        var asyncRows = await _excelImporter.QueryRangeAsync(file.ToString(), startCell: "A2", endCell: "A5", configuration: _ignoreEmptyRows).ToListAsync();

        Assert.Equal(new[] { "Vienna", "Rome", "Paris" }, Column(rows, "A"));
        Assert.Equal(new[] { "Vienna", "Rome", "Paris" }, Column(asyncRows, "A"));
    }

    [Fact]
    public async Task Query_IgnoreEmptyRows_SkipsConsecutiveSelfClosingRows()
    {
        using var file = AutoDeletingPath.Create();
        CreateFile(file.ToString(), Row(1, "Name"), Row(2, "Vienna"), EmptyRow, """<row r="4"/>""", Row(5, "Rome"));

        var rows = _excelImporter.Query(file.ToString(), hasHeaderRow: true, configuration: _ignoreEmptyRows).ToList();
        var asyncRows = await _excelImporter.QueryAsync(file.ToString(), hasHeaderRow: true, configuration: _ignoreEmptyRows).ToListAsync();

        Assert.Equal(new[] { "Vienna", "Rome" }, Column(rows, "Name"));
        Assert.Equal(new[] { "Vienna", "Rome" }, Column(asyncRows, "Name"));
    }

    [Fact]
    public async Task Query_IgnoreEmptyRows_TakesHeaderFromRowAfterLeadingSelfClosingRow()
    {
        using var file = AutoDeletingPath.Create();
        CreateFile(file.ToString(), """<row r="1"/>""", Row(2, "Name"), Row(3, "Vienna"), Row(4, "Rome"));

        var rows = _excelImporter.Query(file.ToString(), hasHeaderRow: true, configuration: _ignoreEmptyRows).ToList();
        var asyncRows = await _excelImporter.QueryAsync(file.ToString(), hasHeaderRow: true, configuration: _ignoreEmptyRows).ToListAsync();

        Assert.Equal(new[] { "Vienna", "Rome" }, Column(rows, "Name"));
        Assert.Equal(new[] { "Vienna", "Rome" }, Column(asyncRows, "Name"));
    }

    [Fact]
    public async Task Query_IgnoreEmptyRows_SkipsTrailingSelfClosingRow()
    {
        using var file = AutoDeletingPath.Create();
        CreateFile(file.ToString(), Row(1, "Name"), Row(2, "Vienna"), EmptyRow);

        var rows = _excelImporter.Query(file.ToString(), hasHeaderRow: true, configuration: _ignoreEmptyRows).ToList();
        var asyncRows = await _excelImporter.QueryAsync(file.ToString(), hasHeaderRow: true, configuration: _ignoreEmptyRows).ToListAsync();

        Assert.Equal(new[] { "Vienna" }, Column(rows, "Name"));
        Assert.Equal(new[] { "Vienna" }, Column(asyncRows, "Name"));
    }

    [Fact]
    public void TypedQuery_IgnoreEmptyRows_ReadsSampleThatStartsWithSelfClosingRow()
    {
        // the first row of this file only has a border: <row r="1" spans="1:2" ht="17" thickBot="1"/>
        var path = PathHelper.GetFile("xlsx/Issue888_DataWithFrame.xlsx");

        var rows = _excelImporter.Query<Issue888Dto>(path, configuration: _ignoreEmptyRows).ToList();

        Assert.Equal(2, rows.Count);
        Assert.Equal("Key1", rows[0].Key);
        Assert.Equal("Value1", rows[0].Value);
        Assert.Equal("Key2", rows[1].Key);
        Assert.Equal("Value2", rows[1].Value);
    }

    [Fact]
    public async Task Query_WithoutIgnoreEmptyRows_StillReturnsSelfClosingRowAsEmptyRow()
    {
        using var file = AutoDeletingPath.Create();
        CreateFile(file.ToString(), Row(1, "Name"), Row(2, "Vienna"), EmptyRow, Row(4, "Rome"), Row(5, "Paris"));

        var rows = _excelImporter.Query(file.ToString(), hasHeaderRow: true).ToList();
        var asyncRows = await _excelImporter.QueryAsync(file.ToString(), hasHeaderRow: true).ToListAsync();

        Assert.Equal(new[] { "Vienna", null, "Rome", "Paris" }, Column(rows, "Name"));
        Assert.Equal(new[] { "Vienna", null, "Rome", "Paris" }, Column(asyncRows, "Name"));
    }

    private static string Row(int number, string value) =>
        $"""<row r="{number}"><c r="A{number}" t="str"><v>{value}</v></c></row>""";

    private void CreateFile(string path, params string[] rows)
    {
        _excelExporter.Export(path, new[] { new { Name = "placeholder" } });
        SheetHelper.ReplaceFirstSheetXml(path, $"""
            <?xml version="1.0" encoding="utf-8"?>
            <worksheet xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main">
                <dimension ref="A1:A5" />
                <sheetData>{string.Concat(rows)}</sheetData>
            </worksheet>
            """);
    }

    private static string?[] Column(IEnumerable<dynamic> rows, string name) =>
        rows.Cast<IDictionary<string, object?>>().Select(row => (string?)row[name]).ToArray();
}
