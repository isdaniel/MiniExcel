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

namespace Apache.Luovell.Csv.Tests.DataReader;

public class CsvDataReaderAsyncTests
{
    private readonly CsvImporter _csvImporter = MiniExcelV2.Importers.GetCsvImporter();

    [Fact]
    public async Task GetDataReader_WithSimpleData_ReturnsValidDataReader()
    {
        var path = PathHelper.GetFile("csv/TestDataReaderHeader.csv");
        await using var stream = File.OpenRead(path);
        await using var reader = await _csvImporter.GetAsyncDataReader(stream, hasHeaderRow: true);
        
        Assert.Equal("Name", reader.GetName(0));
        Assert.Equal("Age", reader.GetName(1));
        Assert.True(await reader.ReadAsync());
        Assert.Equal("John", reader.GetString(0));
        Assert.Equal(30, reader.GetInt32(1));
        Assert.True(await reader.ReadAsync());
        Assert.Equal("Jane", reader.GetString(0));
        Assert.Equal(25, reader.GetInt32(1));
        Assert.False(await reader.ReadAsync());
    }

    [Fact]
    public async Task GetDataReader_WithOnlyHeaderRowOnNonSeekableStream_ReturnsSchemaWithoutRows()
    {
        await using var stream = new NonSeekableStream(Encoding.UTF8.GetBytes("Id,Name"));
        await using var reader = await _csvImporter.GetAsyncDataReader(stream, hasHeaderRow: true);

        Assert.Equal(2, reader.FieldCount);
        Assert.Equal("Id", reader.GetName(0));
        Assert.Equal("Name", reader.GetName(1));
        Assert.Equal(1, reader.GetOrdinal("Name"));
        using var schema = reader.GetSchemaTable();
        Assert.Equal(2, schema.Rows.Count);
        Assert.Equal("Id", schema.Rows[0]["ColumnName"]);
        Assert.Equal("Name", schema.Rows[1]["ColumnName"]);
        Assert.False(await reader.ReadAsync());
    }

    [Fact]
    public async Task GetDataReader_WithEmptyStream_ReturnsNoColumnsOrRows()
    {
        await using var stream = new MemoryStream();
        await using var reader = await _csvImporter.GetAsyncDataReader(stream, hasHeaderRow: true);

        Assert.Equal(0, reader.FieldCount);
        using var schema = reader.GetSchemaTable();
        Assert.Empty(schema.Rows);
        Assert.False(await reader.ReadAsync());
    }

    [Fact]
    public async Task GetDataReader_WithoutHeaderRow_ReturnsDataWithoutHeaders()
    {
        var path = PathHelper.GetFile("csv/TestDataReaderNoHeader.csv");
        await using var stream = File.OpenRead(path);
        await using var reader = await _csvImporter.GetAsyncDataReader(stream, hasHeaderRow: false);

        Assert.Equal("A", reader.GetName(0));
        Assert.Equal("B", reader.GetName(1));
        Assert.True(await reader.ReadAsync());
        Assert.Equal("Value1", reader.GetValue(0));
        Assert.Equal("Value2", reader.GetValue(1));
        Assert.True(await reader.ReadAsync());
        Assert.Equal("Value3", reader.GetValue(0));
        Assert.Equal("Value4", reader.GetValue(1));
        Assert.False(await reader.ReadAsync());
    }

    [Fact]
    public async Task GetDataReader_WithCustomSeparator_AppliesConfiguration()
    {
        var path = PathHelper.GetFile("csv/TestDataReaderCustomSeparator.csv");
        await using var stream = File.OpenRead(path);

        var importConfig = new CsvConfiguration { Seperator = ';' };
        await using var reader = await _csvImporter.GetAsyncDataReader(stream, hasHeaderRow: true, configuration: importConfig);
        
        Assert.Equal("Name", reader.GetName(0));
        Assert.Equal("Age", reader.GetName(1));
        Assert.True(await reader.ReadAsync());
        Assert.Equal("John", reader.GetValue(0));
        Assert.Equal("30", reader.GetValue(1));
        Assert.True(await reader.ReadAsync());
        Assert.Equal("Jane", reader.GetValue(0));
        Assert.Equal("25", reader.GetValue(1));
        Assert.False(await reader.ReadAsync());
    }

    [Fact]
    public async Task GetDataReader_WithLeaveOpenFalse_DisposesStream()
    {
        var path = PathHelper.GetFile("csv/TestDataReaderHeader.csv");
        var stream = File.OpenRead(path);
        await using (var reader = await _csvImporter.GetAsyncDataReader(stream, hasHeaderRow: false, leaveOpen: false))
        {
            await reader.ReadAsync();
        }

        Assert.False(stream.CanRead);
        await Assert.ThrowsAsync<ObjectDisposedException>(() => stream.ReadAsync([], 0, 0));
    }

    [Fact]
    public async Task GetDataReader_WithLeaveOpenTrue_DoesNotDisposeStream()
    {
        var path = PathHelper.GetFile("csv/TestDataReaderHeader.csv");
        await using var stream = File.OpenRead(path);
        await using (var reader = await _csvImporter.GetAsyncDataReader(stream, hasHeaderRow: false, leaveOpen: true))
        {
            await reader.ReadAsync();
        }

        Assert.True(stream.CanRead);
    }

    [Fact]
    public async Task GetDataReader_GetSchemaTable_ReturnsColumnInfo()
    {
        var path = PathHelper.GetFile("csv/TestDataReaderHeader.csv");
        await using var stream = File.OpenRead(path);

        await using var reader = await _csvImporter.GetAsyncDataReader(stream, hasHeaderRow: true);
        using var schemaTable = reader.GetSchemaTable();
        
        Assert.NotNull(schemaTable);
        Assert.Equal(2, schemaTable.Rows.Count);
    }

    [Fact]
    public async Task GetDataReader_GetOrdinal_ReturnsColumnIndex()
    {
        var path = PathHelper.GetFile("csv/TestDataReaderHeader.csv");
        await using var stream = File.OpenRead(path);
        await using var reader = await _csvImporter.GetAsyncDataReader(stream, hasHeaderRow: true);

        Assert.Equal(0, reader.GetOrdinal("Name"));
        Assert.Equal(1, reader.GetOrdinal("Age"));
    }

    [Fact]
    public async Task GetDataReader_NextResult_ThrowsNotSupportedException()
    {
        var path = PathHelper.GetFile("csv/TestDataReaderHeader.csv");
        await using var reader = await _csvImporter.GetAsyncDataReader(path, hasHeaderRow: true);
        
        await Assert.ThrowsAsync<NotSupportedException>(async () => await reader.NextResultAsync());
    }

    private sealed class NonSeekableStream(byte[] bytes) : MemoryStream(bytes)
    {
        public override bool CanSeek => false;
        public override long Position
        {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }

        public override long Seek(long offset, SeekOrigin loc) => throw new NotSupportedException();
    }
}
