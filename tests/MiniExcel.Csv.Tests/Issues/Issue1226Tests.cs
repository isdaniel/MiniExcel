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

/// <summary>
/// https://github.com/apache/luovell/issues/1226
/// Appending a DataTable to a CSV must write its rows, not the properties of the DataTable object.
/// </summary>
public class Issue1226Tests
{
    private const string Exported = "Id,Name\r\n1,Jack\r\n2,Henry\r\n";

    private readonly CsvExporter _csvExporter = MiniExcelV2.Exporters.GetCsvExporter();

    // The default writer closes the stream, so it could not be appended to after the export
    private static readonly CsvConfiguration LeaveOpenConfig = new()
    {
        StreamWriterFunc = stream => new StreamWriter(stream, new UTF8Encoding(false), 1024, leaveOpen: true)
    };

    [Fact]
    public void AppendDataTableToPathWritesItsRows()
    {
        using var file = AutoDeletingPath.Create(FileType.Csv);
        var path = file.ToString();

        _csvExporter.Export(path, CreateTable((1, "Jack"), (2, "Henry")));
        var rowsWritten = _csvExporter.Append(path, CreateTable((3, "Mike"), (4, "Gloria")));

        Assert.Equal(Exported + "3,Mike\r\n4,Gloria\r\n", File.ReadAllText(path));
        Assert.Equal(2, rowsWritten);
    }

    [Fact]
    public async Task AppendDataTableToPathWritesItsRowsAsync()
    {
        using var file = AutoDeletingPath.Create(FileType.Csv);
        var path = file.ToString();

        await _csvExporter.ExportAsync(path, CreateTable((1, "Jack"), (2, "Henry")));
        var rowsWritten = await _csvExporter.AppendAsync(path, CreateTable((3, "Mike"), (4, "Gloria")));

        Assert.Equal(Exported + "3,Mike\r\n4,Gloria\r\n", await File.ReadAllTextAsync(path));
        Assert.Equal(2, rowsWritten);
    }

    [Fact]
    public void AppendDataTableToStreamWritesItsRows()
    {
        using var stream = new MemoryStream();

        _csvExporter.Export(stream, CreateTable((1, "Jack"), (2, "Henry")), configuration: LeaveOpenConfig);
        var rowsWritten = _csvExporter.Append(stream, CreateTable((3, "Mike"), (4, "Gloria")), LeaveOpenConfig);

        Assert.Equal(Exported + "3,Mike\r\n4,Gloria\r\n", Encoding.UTF8.GetString(stream.ToArray()));
        Assert.Equal(2, rowsWritten);
    }

    [Fact]
    public async Task AppendDataTableToStreamWritesItsRowsAsync()
    {
        using var stream = new MemoryStream();

        await _csvExporter.ExportAsync(stream, CreateTable((1, "Jack"), (2, "Henry")), configuration: LeaveOpenConfig);
        var rowsWritten = await _csvExporter.AppendAsync(stream, CreateTable((3, "Mike"), (4, "Gloria")), LeaveOpenConfig);

        Assert.Equal(Exported + "3,Mike\r\n4,Gloria\r\n", Encoding.UTF8.GetString(stream.ToArray()));
        Assert.Equal(2, rowsWritten);
    }

    [Fact]
    public void AppendSingleObjectStillWritesOneRow()
    {
        using var file = AutoDeletingPath.Create(FileType.Csv);
        var path = file.ToString();

        _csvExporter.Export(path, CreateTable((1, "Jack"), (2, "Henry")));
        var rowsWritten = _csvExporter.Append(path, new { Id = 3, Name = "Mike" });

        Assert.Equal(Exported + "3,Mike\r\n", File.ReadAllText(path));
        Assert.Equal(1, rowsWritten);
    }

    [Fact]
    public async Task AppendSingleObjectStillWritesOneRowAsync()
    {
        using var file = AutoDeletingPath.Create(FileType.Csv);
        var path = file.ToString();

        await _csvExporter.ExportAsync(path, CreateTable((1, "Jack"), (2, "Henry")));
        var rowsWritten = await _csvExporter.AppendAsync(path, new { Id = 3, Name = "Mike" });

        Assert.Equal(Exported + "3,Mike\r\n", await File.ReadAllTextAsync(path));
        Assert.Equal(1, rowsWritten);
    }

    private static DataTable CreateTable(params (int Id, string Name)[] rows)
    {
        var table = new DataTable();
        table.Columns.Add("Id", typeof(int));
        table.Columns.Add("Name", typeof(string));

        foreach (var (id, name) in rows)
            table.Rows.Add(id, name);

        return table;
    }
}
