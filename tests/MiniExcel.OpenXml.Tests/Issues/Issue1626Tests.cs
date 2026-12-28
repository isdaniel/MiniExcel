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

using System.Dynamic;
using Apache.Luovell.OpenXml.Tests.Utils;
using Apache.Luovell.Tests.Common.Utils;

namespace Apache.Luovell.OpenXml.Tests.Issues;

// https://github.com/apache/luovell/issues/1626
public class Issue1626Tests
{
    private readonly OpenXmlImporter _excelImporter = MiniExcelV2.Importers.GetOpenXmlImporter();
    private readonly OpenXmlExporter _excelExporter = MiniExcelV2.Exporters.GetOpenXmlExporter();

    private static readonly object?[][] ExpectedRows =
    [
        ["Id", "Name", "Age"],
        [1d, "Jack", 30d],
        [2d, null, 40d],
        [null, "Lisa", null]
    ];

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task DictionaryRowWithoutAKeyOfTheFirstRowGetsAnEmptyCell(bool useAsync)
    {
        List<Dictionary<string, object>> values =
        [
            new() { ["Id"] = 1, ["Name"] = "Jack", ["Age"] = 30 },
            new() { ["Id"] = 2, ["Age"] = 40 },
            new() { ["Name"] = "Lisa" }
        ];

        using var path = AutoDeletingPath.Create();
        await ExportAsync(path.FilePath, values, useAsync);

        Assert.Equal(ExpectedRows, ReadRows(path.FilePath));
        Assert.Equal("A1:C4", SheetHelper.GetFirstSheetDimensionRefValue(path.FilePath));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task InterfaceTypedDictionaryRowWithoutAKeyGetsAnEmptyCell(bool useAsync)
    {
        List<IDictionary<string, object>> values =
        [
            new Dictionary<string, object> { ["Id"] = 1, ["Name"] = "Jack", ["Age"] = 30 },
            new SortedDictionary<string, object> { ["Id"] = 2, ["Age"] = 40 },
            new Dictionary<string, object> { ["Name"] = "Lisa" }
        ];

        using var path = AutoDeletingPath.Create();
        await ExportAsync(path.FilePath, values, useAsync);

        Assert.Equal(ExpectedRows, ReadRows(path.FilePath));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ExpandoObjectRowWithoutAMemberOfTheFirstRowGetsAnEmptyCell(bool useAsync)
    {
        using var path = AutoDeletingPath.Create();
        await ExportAsync(path.FilePath, GetExpandoObjects(), useAsync);

        Assert.Equal(ExpectedRows, ReadRows(path.FilePath));
    }

    [Fact]
    public async Task AsyncEnumerableDictionaryRowWithoutAKeyGetsAnEmptyCell()
    {
        using var path = AutoDeletingPath.Create();
        var rowsWritten = await _excelExporter.ExportAsync(path.FilePath, GetValues());

        Assert.Equal([3], rowsWritten);
        Assert.Equal(ExpectedRows, ReadRows(path.FilePath));
        return;

        static async IAsyncEnumerable<Dictionary<string, object>> GetValues()
        {
            await Task.CompletedTask;
            yield return new Dictionary<string, object> { ["Id"] = 1, ["Name"] = "Jack", ["Age"] = 30 };
            await Task.CompletedTask;
            yield return new Dictionary<string, object> { ["Id"] = 2, ["Age"] = 40 };
            await Task.CompletedTask;
            yield return new Dictionary<string, object> { ["Name"] = "Lisa" };
        }
    }

    [Fact]
    public async Task AsyncEnumerableExpandoObjectRowWithoutAMemberGetsAnEmptyCell()
    {
        using var path = AutoDeletingPath.Create();
        var rowsWritten = await _excelExporter.ExportAsync(path.FilePath, GetValues());

        Assert.Equal([3], rowsWritten);
        Assert.Equal(ExpectedRows, ReadRows(path.FilePath));
        return;

        static async IAsyncEnumerable<ExpandoObject> GetValues()
        {
            foreach (var value in GetExpandoObjects())
            {
                await Task.CompletedTask;
                yield return value;
            }
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task MissingKeyIsWrittenLikeANullValue(bool useAsync)
    {
        List<Dictionary<string, object?>> missing =
        [
            new() { ["Id"] = 1, ["Name"] = "Jack", ["Age"] = 30 },
            new() { ["Id"] = 2, ["Age"] = 40 }
        ];
        List<Dictionary<string, object?>> withNull =
        [
            new() { ["Id"] = 1, ["Name"] = "Jack", ["Age"] = 30 },
            new() { ["Id"] = 2, ["Name"] = null, ["Age"] = 40 }
        ];

        using var missingPath = AutoDeletingPath.Create();
        using var withNullPath = AutoDeletingPath.Create();
        await ExportAsync(missingPath.FilePath, missing, useAsync, expectedRows: 2);
        await ExportAsync(withNullPath.FilePath, withNull, useAsync, expectedRows: 2);

        Assert.Equal(
            SheetHelper.GetZipFileContent(withNullPath.FilePath, "xl/worksheets/sheet1.xml"),
            SheetHelper.GetZipFileContent(missingPath.FilePath, "xl/worksheets/sheet1.xml"));
    }

    // The columns are still the keys of the first row, a key that only shows up later is not written
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task KeyThatIsNotInTheFirstRowIsStillLeftOut(bool useAsync)
    {
        List<Dictionary<string, object?>> values =
        [
            new() { ["Id"] = 1, ["Name"] = "Jack" },
            new() { ["Id"] = 2, ["Name"] = null, ["Age"] = 40 },
            new() { ["Age"] = 50, ["Name"] = "Lisa", ["Id"] = 3 }
        ];

        using var path = AutoDeletingPath.Create();
        await ExportAsync(path.FilePath, values, useAsync);

        Assert.Equal(
            [
                ["Id", "Name"],
                [1d, "Jack"],
                [2d, null],
                [3d, "Lisa"]
            ],
            ReadRows(path.FilePath));
        Assert.Equal("A1:B4", SheetHelper.GetFirstSheetDimensionRefValue(path.FilePath));
    }

    private static List<ExpandoObject> GetExpandoObjects()
    {
        dynamic first = new ExpandoObject();
        first.Id = 1;
        first.Name = "Jack";
        first.Age = 30;

        dynamic second = new ExpandoObject();
        second.Id = 2;
        second.Age = 40;

        dynamic third = new ExpandoObject();
        third.Name = "Lisa";

        return [first, second, third];
    }

    private async Task ExportAsync(string path, object values, bool useAsync, int expectedRows = 3)
    {
        var rowsWritten = useAsync
            ? await _excelExporter.ExportAsync(path, values)
            : _excelExporter.Export(path, values);

        Assert.Equal([expectedRows], rowsWritten);
    }

    private object?[][] ReadRows(string path) => _excelImporter
        .Query(path)
        .Cast<IDictionary<string, object?>>()
        .Select(row => row.Values.ToArray())
        .ToArray();
}
