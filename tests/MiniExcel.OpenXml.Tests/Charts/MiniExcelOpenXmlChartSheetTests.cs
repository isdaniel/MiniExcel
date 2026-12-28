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

using Apache.Luovell.OpenXml.Charts;
using static Apache.Luovell.OpenXml.Tests.Charts.ChartPackage;

namespace Apache.Luovell.OpenXml.Tests.Charts;

public class MiniExcelOpenXmlChartSheetTests
{
    private readonly OpenXmlExporter _exporter = MiniExcelV2.Exporters.GetOpenXmlExporter();
    private readonly OpenXmlImporter _importer = MiniExcelV2.Importers.GetOpenXmlImporter();

    [Fact]
    public void ColumnChartSheetIsWritten()
    {
        var chart = new OpenXmlChart { Title = "Sales" };
        chart.Plots.Add(new OpenXmlChartPlot(OpenXmlChartType.Column)
        {
            Series = { new OpenXmlChartSeries(OpenXmlChartData.FromRange("Data", "B2:B3"), OpenXmlChartData.FromRange("Data", "A2:A3")) { Name = "Sales" } }
        });

        var sheets = new Dictionary<string, object>
        {
            ["Chart"] = new OpenXmlChartSheet(chart),
            ["Data"] = new[] { new { Month = "Jan", Sales = 10 }, new { Month = "Feb", Sales = 12 } }
        };

        using var stream = new MemoryStream();
        _exporter.Export(stream, sheets);
        stream.Position = 0;

        using (var package = new ChartPackage(stream))
        {
            Assert.Equal("chartsheet", package.SheetType("Chart"));
            var barChart = package.ChartOf("Chart").Element(Chart + "plotArea")!.Elements().Single(e => e.Name.LocalName.EndsWith("Chart"));
            Assert.Equal(Chart + "barChart", barChart.Name);
            Assert.Equal("col", barChart.Element(Chart + "barDir")!.Attribute("val")!.Value);
            Assert.Equal("clustered", barChart.Element(Chart + "grouping")!.Attribute("val")!.Value);
            Assert.Equal("'Data'!$A$2:$A$3", barChart.Element(Chart + "ser")!.Element(Chart + "cat")!.Descendants(Chart + "f").Single().Value);
        }

        stream.Position = 0;
        var data = _importer.Query(stream, hasHeaderRow: true, sheetName: "Data").ToList();
        Assert.Equal("Jan", (string)data[0].Month);
    }
}
