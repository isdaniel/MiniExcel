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

namespace Apache.Luovell.Csv.Tests.Issues;

// https://github.com/apache/luovell/issues/1626
public class Issue1626Tests
{
    private const string Expected = "Id,Name,Age\r\n1,Jack,30\r\n2,,40\r\n,Lisa,\r\n";

    private readonly CsvExporter _csvExporter = MiniExcelV2.Exporters.GetCsvExporter();

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task DictionaryRowWithoutAKeyOfTheFirstRowGetsAnEmptyField(bool useAsync)
    {
        List<Dictionary<string, object>> values =
        [
            new() { ["Id"] = 1, ["Name"] = "Jack", ["Age"] = 30 },
            new() { ["Id"] = 2, ["Age"] = 40 },
            new() { ["Name"] = "Lisa" }
        ];

        Assert.Equal(Expected, await ExportAsync(values, useAsync));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task InterfaceTypedDictionaryRowWithoutAKeyGetsAnEmptyField(bool useAsync)
    {
        List<IDictionary<string, object>> values =
        [
            new Dictionary<string, object> { ["Id"] = 1, ["Name"] = "Jack", ["Age"] = 30 },
            new SortedDictionary<string, object> { ["Id"] = 2, ["Age"] = 40 },
            new Dictionary<string, object> { ["Name"] = "Lisa" }
        ];

        Assert.Equal(Expected, await ExportAsync(values, useAsync));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ExpandoObjectRowWithoutAMemberOfTheFirstRowGetsAnEmptyField(bool useAsync)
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

        List<ExpandoObject> values = [first, second, third];

        Assert.Equal(Expected, await ExportAsync(values, useAsync));
    }

    [Fact]
    public async Task AsyncEnumerableDictionaryRowWithoutAKeyGetsAnEmptyField()
    {
        using var path = AutoDeletingPath.Create(FileType.Csv);
        var rowsWritten = await _csvExporter.ExportAsync(path.FilePath, GetValues());

        Assert.Equal(3, rowsWritten);
        Assert.Equal(Expected, await File.ReadAllTextAsync(path.FilePath));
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

        Assert.Equal("Id,Name\r\n1,Jack\r\n2,\r\n3,Lisa\r\n", await ExportAsync(values, useAsync));
    }

    private async Task<string> ExportAsync(object values, bool useAsync)
    {
        using var path = AutoDeletingPath.Create(FileType.Csv);

        var rowsWritten = useAsync
            ? await _csvExporter.ExportAsync(path.FilePath, values)
            : _csvExporter.Export(path.FilePath, values);

        Assert.Equal(3, rowsWritten);
        return await File.ReadAllTextAsync(path.FilePath);
    }
}
