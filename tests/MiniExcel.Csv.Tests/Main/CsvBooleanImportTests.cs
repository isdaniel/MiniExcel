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

namespace Apache.Luovell.Csv.Tests.Main;

public class CsvBooleanImportTests
{
    private readonly CsvImporter _csvImporter = MiniExcelV2.Importers.GetCsvImporter();

    private sealed class BooleanRow
    {
        public bool Flag { get; set; }
        public bool? OptionalFlag { get; set; }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task InvalidBooleanReportsTheColumnAndDataRow(bool useAsync)
    {
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes("Flag\r\ntrue\r\nxyz\r\n"));

        var error = useAsync
            ? await Assert.ThrowsAsync<ValueNotAssignableException>(async () => await _csvImporter.QueryAsync<BooleanRow>(stream).ToListAsync())
            : Assert.Throws<ValueNotAssignableException>(() => _csvImporter.Query<BooleanRow>(stream).ToList());

        Assert.Equal("Flag", error.ColumnName);
        Assert.Equal(2, error.Row);
        Assert.Equal("xyz", error.Value);
        Assert.Equal(typeof(bool), error.ColumnType);
    }

    [Theory]
    [InlineData("0,1", false, true)]
    [InlineData("1,0", true, false)]
    [InlineData("True,xyz", true, null)]
    [InlineData("false,", false, null)]
    [InlineData("TRUE,   ", true, null)]
    public void ImportsBooleanAndNullableBooleanValues(string data, bool flag, bool? optionalFlag)
    {
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes($"Flag,OptionalFlag\r\n{data}\r\n"));

        var row = _csvImporter.Query<BooleanRow>(stream).Single();

        Assert.Equal(flag, row.Flag);
        Assert.Equal(optionalFlag, row.OptionalFlag);
    }

    [Fact]
    public async Task EmptyBooleanFieldsUseDefaultsWhenConfigured()
    {
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes("Flag,OptionalFlag\r\n,\r\n"));
        var config = new CsvConfiguration { ReadEmptyFieldsAsDefault = true };

        var row = await _csvImporter.QueryAsync<BooleanRow>(stream, configuration: config).SingleAsync();

        Assert.False(row.Flag);
        Assert.Null(row.OptionalFlag);
    }
}
