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

public class CsvDataReaderTests
{
    private readonly CsvImporter _csvImporter = MiniExcelV2.Importers.GetCsvImporter();

    [Fact]
    public void GetReader_WithCustomSeparatorFromPath_AppliesConfiguration()
    {
        var path = PathHelper.GetFile("csv/TestDataReaderCustomSeparator.csv");
        var configuration = new MiniExcelLibs.Csv.CsvConfiguration { Seperator = ';' };
        using var reader = MiniExcelLibs.MiniExcel.GetReader(path, useHeaderRow: true, configuration: configuration);

        Assert.Equal(2, reader.FieldCount);
        Assert.Equal("Name", reader.GetName(0));
        Assert.Equal("Age", reader.GetName(1));
        Assert.True(reader.Read());
        Assert.Equal("John", reader.GetString(0));
        Assert.Equal(30, reader.GetInt32(1));
    }

    [Fact]
    public void GetReader_WithCustomSeparatorFromStream_AppliesConfiguration()
    {
        var path = PathHelper.GetFile("csv/TestDataReaderCustomSeparator.csv");
        using var stream = File.OpenRead(path);
        var configuration = new MiniExcelLibs.Csv.CsvConfiguration { Seperator = ';' };
        using (var reader = MiniExcelLibs.MiniExcel.GetReader(
            stream, useHeaderRow: true, excelType: Apache.Luovell.ExcelType.CSV, configuration: configuration))
        {
            Assert.Equal(2, reader.FieldCount);
            Assert.Equal("Name", reader.GetName(0));
            Assert.Equal("Age", reader.GetName(1));
            Assert.True(reader.Read());
            Assert.Equal("John", reader.GetString(0));
            Assert.Equal(30, reader.GetInt32(1));
        }

        Assert.True(stream.CanRead);
    }

    [Fact]
    public void GetDataReader_WithSimpleData_ReturnsValidDataReader()
    {
        var path = PathHelper.GetFile("csv/TestDataReaderHeader.csv");
        using var stream = File.OpenRead(path);
        using var reader = _csvImporter.GetDataReader(stream, hasHeaderRow: true);
        
        Assert.Equal("Name", reader.GetName(0));
        Assert.Equal("Age", reader.GetName(1));
        Assert.True(reader.Read());
        Assert.Equal("John", reader.GetString(0));
        Assert.Equal(30, reader.GetInt32(1));
        Assert.True(reader.Read());
        Assert.Equal("Jane", reader.GetString(0));
        Assert.Equal(25, reader.GetInt32(1));
        Assert.False(reader.Read());
    }

    [Fact]
    public void GetDataReader_WithOnlyHeaderRow_ReturnsSchemaWithoutRows()
    {
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes("Id,Name\r\n"));
        using var reader = _csvImporter.GetDataReader(stream, hasHeaderRow: true);

        Assert.Equal(2, reader.FieldCount);
        Assert.Equal("Id", reader.GetName(0));
        Assert.Equal("Name", reader.GetName(1));
        Assert.Equal(1, reader.GetOrdinal("Name"));
        using var schema = reader.GetSchemaTable();
        Assert.Equal(2, schema.Rows.Count);
        Assert.Equal("Id", schema.Rows[0]["ColumnName"]);
        Assert.Equal("Name", schema.Rows[1]["ColumnName"]);
        Assert.False(reader.Read());
    }

    [Fact]
    public void GetDataReader_WithEmptyStream_ReturnsNoColumnsOrRows()
    {
        using var stream = new MemoryStream();
        using var reader = _csvImporter.GetDataReader(stream, hasHeaderRow: true);

        Assert.Equal(0, reader.FieldCount);
        using var schema = reader.GetSchemaTable();
        Assert.Empty(schema.Rows);
        Assert.False(reader.Read());
    }

    [Fact]
    public void GetDataReader_WithoutHeaderRow_ReturnsDataWithoutHeaders()
    {
        var path = PathHelper.GetFile("csv/TestDataReaderNoHeader.csv");
        using var stream = File.OpenRead(path);
        using var reader = _csvImporter.GetDataReader(stream, hasHeaderRow: false);

        Assert.Equal("A", reader.GetName(0));
        Assert.Equal("B", reader.GetName(1));
        Assert.True(reader.Read());
        Assert.Equal("Value1", reader.GetValue(0));
        Assert.Equal("Value2", reader.GetValue(1));
        Assert.True(reader.Read());
        Assert.Equal("Value3", reader.GetValue(0));
        Assert.Equal("Value4", reader.GetValue(1));
        Assert.False(reader.Read());
    }

    [Fact]
    public void GetDataReader_WithCustomSeparator_AppliesConfiguration()
    {
        var path = PathHelper.GetFile("csv/TestDataReaderCustomSeparator.csv");
        using var stream = File.OpenRead(path);

        var importConfig = new CsvConfiguration { Seperator = ';' };
        using var reader = _csvImporter.GetDataReader(stream, hasHeaderRow: true, configuration: importConfig);
        
        Assert.Equal("Name", reader.GetName(0));
        Assert.Equal("Age", reader.GetName(1));
        Assert.True(reader.Read());
        Assert.Equal("John", reader.GetValue(0));
        Assert.Equal("30", reader.GetValue(1));
        Assert.True(reader.Read());
        Assert.Equal("Jane", reader.GetValue(0));
        Assert.Equal("25", reader.GetValue(1));
        Assert.False(reader.Read());
    }

    [Fact]
    public void GetDataReader_WithLeaveOpenFalse_DisposesStream()
    {
        var path = PathHelper.GetFile("csv/TestDataReaderHeader.csv");
        var stream = File.OpenRead(path);
        using (var reader = _csvImporter.GetDataReader(stream, hasHeaderRow: false, leaveOpen: false))
        {
            reader.Read();
        }

        Assert.False(stream.CanRead);
        Assert.Throws<ObjectDisposedException>(() => stream.Seek(0, SeekOrigin.Begin));
    }

    [Fact]
    public void GetDataReader_WithLeaveOpenTrue_DoesNotDisposeStream()
    {
        var path = PathHelper.GetFile("csv/TestDataReaderHeader.csv");
        using var stream = File.OpenRead(path);
        using (var reader = _csvImporter.GetDataReader(stream, hasHeaderRow: false, leaveOpen: true))
        {
            reader.Read();
        }

        Assert.True(stream.CanRead);
    }

    [Fact]
    public void GetDataReader_GetSchemaTable_ReturnsColumnInfo()
    {
        var path = PathHelper.GetFile("csv/TestDataReaderHeader.csv");
        using var stream = File.OpenRead(path);

        using var reader = _csvImporter.GetDataReader(stream, hasHeaderRow: true);
        using var schemaTable = reader.GetSchemaTable();
        
        Assert.NotNull(schemaTable);
        Assert.Equal(2, schemaTable.Rows.Count);
    }

    [Fact]
    public void GetDataReader_GetOrdinal_ReturnsColumnIndex()
    {
        var path = PathHelper.GetFile("csv/TestDataReaderHeader.csv");
        using var stream = File.OpenRead(path);
        using var reader = _csvImporter.GetDataReader(stream, hasHeaderRow: true);

        Assert.Equal(0, reader.GetOrdinal("Name"));
        Assert.Equal(1, reader.GetOrdinal("Age"));
    }

    [Fact]
    public void GetDataReader_GetCharsWithNullBuffer_ReturnsFieldLength()
    {
        var path = PathHelper.GetFile("csv/TestDataReaderHeader.csv");
        using var stream = File.OpenRead(path);
        using var reader = _csvImporter.GetDataReader(stream, hasHeaderRow: true);

        Assert.True(reader.Read());
        var length = reader.GetChars(0, 0, null, 0, 0);
        Assert.Equal(4, length);

        var buffer = new char[length];
        Assert.Equal(4, reader.GetChars(0, 0, buffer, 0, buffer.Length));
        Assert.Equal("John", new string(buffer));
    }

    [Fact]
    public void GetDataReader_NextResult_ThrowsNotSupportedException()
    {
        var path = PathHelper.GetFile("csv/TestDataReaderHeader.csv");
        using var reader = _csvImporter.GetDataReader(path, hasHeaderRow: true);
        
        Assert.Throws<NotSupportedException>(() => reader.NextResult());
    }
}
