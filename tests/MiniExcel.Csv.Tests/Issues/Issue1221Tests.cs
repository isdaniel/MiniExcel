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

public class Issue1221Tests
{
    private readonly CsvImporter _csvImporter = MiniExcelV2.Importers.GetCsvImporter();

    [Theory]
    [InlineData("Id,Name")]
    [InlineData("Id,Name\r\n")]
    public async Task GetColumnNamesReturnsHeadersWhenFileHasOnlyHeaderRow(string csv)
    {
        await AssertColumnNames(["Id", "Name"], csv, hasHeaderRow: true);
    }

    [Theory]
    [InlineData(16384)]
    [InlineData(16385)]
    public async Task CsvHeadersAreNotLimitedToExcelColumnCount(int count)
    {
        var headers = Enumerable.Range(1, count).Select(i => $"Column{i}").ToArray();
        var config = new CsvConfiguration { SplitFn = row => row.Split(',') };

        await AssertColumnNames(headers, string.Join(",", headers), hasHeaderRow: true, config);
    }

    [Fact]
    public async Task GetColumnNamesFromPathReturnsHeadersWhenFileHasOnlyHeaderRow()
    {
        using var path = AutoDeletingPath.Create(FileType.Csv);
        await File.WriteAllTextAsync(path.FilePath, "Id,Name\r\n");

        Assert.Equal(["Id", "Name"], _csvImporter.GetColumnNames(path.FilePath, hasHeaderRow: true));
        Assert.Equal(["Id", "Name"], await _csvImporter.GetColumnNamesAsync(path.FilePath, hasHeaderRow: true));
    }

    [Fact]
    public async Task GetColumnNamesReturnsHeadersWhenSecondRowIsShorter()
    {
        await AssertColumnNames(["Id", "Name"], "Id,Name\r\n1\r\n", hasHeaderRow: true);
    }

    [Theory]
    [InlineData("", false)]
    [InlineData("", true)]
    [InlineData("1,2,3,4,5,6\r\n", false)]
    [InlineData("1,2,3,4,5,6\r\n", true)]
    public async Task GetColumnNamesAppliesSameNamingRulesWithAndWithoutData(string dataRow, bool readEmptyFieldsAsDefault)
    {
        var config = new CsvConfiguration { ReadEmptyFieldsAsDefault = readEmptyFieldsAsDefault };

        await AssertColumnNames([" Id ", "", "Name", "name"], $" Id ,,Name,,Name,name\r\n{dataRow}", hasHeaderRow: true, config);
    }

    [Fact]
    public async Task GetColumnNamesReturnsHeadersWhenDataFollows()
    {
        const string csv = "Id,Name\r\n1,Jack\r\n";

        await AssertColumnNames(["Id", "Name"], csv, hasHeaderRow: true);
        await AssertColumnNames(["A", "B"], csv, hasHeaderRow: false);
    }

    [Fact]
    public async Task GetColumnNamesReturnsLettersForHeaderOnlyFileWithoutHeaderFlag()
    {
        await AssertColumnNames(["A", "B"], "Id,Name\r\n", hasHeaderRow: false);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task GetColumnNamesIsEmptyWhenFileIsEmpty(bool hasHeaderRow)
    {
        await AssertColumnNames([], "", hasHeaderRow);
    }

    private async Task AssertColumnNames(string[] expected, string csv, bool hasHeaderRow, CsvConfiguration? configuration = null)
    {
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(csv));

        Assert.Equal(expected, _csvImporter.GetColumnNames(stream, hasHeaderRow, configuration, leaveOpen: true));
        Assert.Equal(expected, await _csvImporter.GetColumnNamesAsync(stream, hasHeaderRow, configuration, leaveOpen: true));
    }
}
