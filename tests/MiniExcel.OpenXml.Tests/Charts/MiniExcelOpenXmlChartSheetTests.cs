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
