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

using System.Drawing;
using System.Xml.Linq;
using ClosedXML.Excel;
using Apache.Luovell.OpenXml.Models;

namespace Apache.Luovell.OpenXml.Tests.CellValues;

public class OpenXmlCellValueTests
{
    private readonly OpenXmlExporter _exporter = MiniExcelV2.Exporters.GetOpenXmlExporter();

    [Fact]
    public void CellNumberFormatWritesAnInvariantNumericValue()
    {
        var rows = new[] { new { Amount = new OpenXmlCellValue(0.25) { NumberFormat = "0.0%" } } };
        var configuration = new OpenXmlConfiguration { Culture = CultureInfo.GetCultureInfo("de-DE") };
        using var stream = new MemoryStream();
        _exporter.Export(stream, rows, configuration: configuration);

        using var archive = new ZipArchive(stream, ZipArchiveMode.Read);
        using var worksheet = archive.GetEntry("xl/worksheets/sheet1.xml")!.Open();
        var sheet = XElement.Load(worksheet);
        var ns = sheet.Name.Namespace;
        var cell = Assert.Single(sheet.Descendants(ns + "c"), c => (string?)c.Attribute("r") == "A2");

        Assert.Equal("n", (string?)cell.Attribute("t"));
        Assert.Equal("0.25", cell.Element(ns + "v")?.Value);
    }

    [Fact]
    public void FormulaFontColorAndNumberFormatAreWritten()
    {
        Dictionary<string, object?>[] rows =
        [
            new() { ["A"] = 3, ["B"] = new OpenXmlCellValue(0.6) { Formula = "A2/5", NumberFormat = "0.0%", Style = { FontColor = Color.Gray } } }
        ];

        var stream = new MemoryStream();
        _exporter.Export(stream, rows);
        stream.Position = 0;

        using var workbook = new XLWorkbook(stream);
        var cell = workbook.Worksheet(1).Cell("B2");

        Assert.Equal("A2/5", cell.FormulaA1);
        Assert.Equal(0.6, cell.CachedValue.GetNumber());
        Assert.Equal("0.0%", cell.Style.NumberFormat.Format);
        Assert.Equal(Color.Gray.ToArgb(), cell.Style.Font.FontColor.Color.ToArgb());
    }
}
