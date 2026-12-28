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

namespace Apache.Luovell.Csv.Tests.Issues;

// https://github.com/apache/luovell/issues/1225
public class Issue1225Tests
{
    private readonly CsvExporter _csvExporter = MiniExcelV2.Exporters.GetCsvExporter();

    [Theory]
    [InlineData("Column1", false, "Column2,Column3\r\nB01,C02\r\nB02,C03\r\n")]
    [InlineData("Column1", true, "Column2,Column3\r\nB01,C02\r\nB02,C03\r\n")]
    [InlineData("Column2", false, "Column1,Column3\r\nA00,C02\r\nA01,C03\r\n")]
    [InlineData("Column2", true, "Column1,Column3\r\nA00,C02\r\nA01,C03\r\n")]
    public async Task IgnoredDataTableColumnIsLeftOut(string ignoredColumn, bool useAsync, string expected)
    {
        var configuration = new CsvConfiguration
        {
            DynamicColumns = [new DynamicExcelColumn(ignoredColumn) { Ignore = true }]
        };

        Assert.Equal(expected, await ExportAsync(configuration, useAsync));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task DataTableWithoutIgnoredColumnsWritesEveryColumn(bool useAsync)
    {
        var configuration = new CsvConfiguration
        {
            DynamicColumns = [new DynamicExcelColumn("Column3") { Name = "Renamed" }]
        };

        Assert.Equal(
            "Column1,Column2,Renamed\r\nA00,B01,C02\r\nA01,B02,C03\r\n",
            await ExportAsync(configuration, useAsync));
    }

    private async Task<string> ExportAsync(CsvConfiguration configuration, bool useAsync)
    {
        using var path = AutoDeletingPath.Create(FileType.Csv);
        using var table = new DataTable();
        table.Columns.Add("Column1", typeof(string));
        table.Columns.Add("Column2", typeof(string));
        table.Columns.Add("Column3", typeof(string));
        table.Rows.Add("A00", "B01", "C02");
        table.Rows.Add("A01", "B02", "C03");

        var rowsWritten = useAsync
            ? await _csvExporter.ExportAsync(path.FilePath, table, configuration: configuration)
            : _csvExporter.Export(path.FilePath, table, configuration: configuration);

        Assert.Equal(2, rowsWritten);
        return await File.ReadAllTextAsync(path.FilePath);
    }
}
