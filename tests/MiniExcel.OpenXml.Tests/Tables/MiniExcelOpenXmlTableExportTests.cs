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

using ClosedXML.Excel;

namespace Apache.Luovell.OpenXml.Tests.Tables;

public class MiniExcelOpenXmlTableExportTests
{
    private readonly OpenXmlExporter _exporter = MiniExcelV2.Exporters.GetOpenXmlExporter();

    [Fact]
    public void DataIsWrittenAsATable()
    {
        var rows = new[] { new { Id = 1, Name = "first" }, new { Id = 2, Name = "second" } };
        var configuration = new OpenXmlConfiguration { Table = new OpenXmlTableOptions { Style = "TableStyleLight9" } };

        var stream = new MemoryStream();
        _exporter.Export(stream, rows, configuration: configuration);
        stream.Position = 0;

        using var workbook = new XLWorkbook(stream);
        var table = workbook.Worksheet(1).Tables.Single();
        Assert.Equal("Table1", table.Name);
        Assert.Equal("A1:B3", table.RangeAddress.ToString());
        Assert.Equal(XLTableTheme.TableStyleLight9, table.Theme);
    }
}
