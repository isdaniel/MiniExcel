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
using Apache.Luovell.OpenXml.Charts;
using Apache.Luovell.OpenXml.Picture;
using Apache.Luovell.Tests.Common.Utils;
using static Apache.Luovell.OpenXml.Tests.Charts.ChartPackage;

namespace Apache.Luovell.OpenXml.Tests.Charts;

public class MiniExcelOpenXmlChartSheetAsyncTests
{
    private readonly OpenXmlExporter _exporter = MiniExcelV2.Exporters.GetOpenXmlExporter();
    private readonly OpenXmlImporter _importer = MiniExcelV2.Importers.GetOpenXmlImporter();

    private static readonly object[] Readings =
    [
        new { Odometer = 0.0, Speed = 1.5 },
        new { Odometer = 10.0, Speed = 4.5 },
        new { Odometer = 20.0, Speed = 6.5 }
    ];

    private static OpenXmlChart SpeedChart()
    {
        var chart = new OpenXmlChart
        {
            Title = "Speed",
            TitleFontSize = 18,
            TitleBold = true,
            LegendPosition = OpenXmlChartLegendPosition.Bottom,
            Border = new OpenXmlChartLine { Width = 0.75 }
        };
        chart.XAxis.Title = "Odometer (m)";
        chart.XAxis.Minimum = 0;
        chart.XAxis.Maximum = 20;
        chart.XAxis.NumberFormat = "#,##0";
        chart.XAxis.LabelRotation = -75;
        chart.YAxis.Title = "Speed (m/s)";
        chart.YAxis.Minimum = 0;
        chart.YAxis.Maximum = 8;
        chart.YAxis.MajorGridlines = new OpenXmlChartLine { Color = Color.Gray, Width = 0.75 };
        chart.SecondaryYAxis.Visible = false;
        chart.SecondaryYAxis.Minimum = 0;
        chart.SecondaryYAxis.Maximum = 8;

        chart.Plots.Add(new OpenXmlChartPlot(OpenXmlChartType.ScatterLines)
        {
            Series =
            {
                new OpenXmlChartSeries(OpenXmlChartData.FromRange("Raw", "B2:B4"), OpenXmlChartData.FromRange("Raw", "A2:A4"))
                {
                    Name = "Speed",
                    Color = Color.Black,
                    LineWidth = 2,
                    ShowInLegend = false
                }
            }
        });

        // Bands behind the line: two full-width columns stacked to the band limits
        var bands = new OpenXmlChartPlot(OpenXmlChartType.StackedColumn) { UseSecondaryAxes = true, GapWidth = 0 };
        var categories = OpenXmlChartData.FromValues(0, 20);
        bands.Series.Add(new OpenXmlChartSeries(OpenXmlChartData.FromValues(5, 5), categories) { Name = "Standard", Color = Color.FromArgb(64, Color.Green) });
        bands.Series.Add(new OpenXmlChartSeries(OpenXmlChartData.FromValues(1, 1), categories) { Name = "Modified", Color = Color.FromArgb(64, Color.Orange) });
        bands.Series.Add(new OpenXmlChartSeries(OpenXmlChartData.FromValues(2, 2), categories) { Name = "Best efforts", Color = Color.FromArgb(64, Color.Red) });
        chart.Plots.Add(bands);

        return chart;
    }

    private Task<MemoryStream> ExportAsync(OpenXmlChart chart) => ExportAsync(new Dictionary<string, object>
    {
        ["Raw"] = Readings,
        ["Speed Graph"] = new OpenXmlChartSheet(chart)
    });

    private async Task<MemoryStream> ExportAsync(Dictionary<string, object> sheets)
    {
        var stream = new MemoryStream();
        await _exporter.ExportAsync(stream, sheets);
        stream.Position = 0;
        return stream;
    }

    // A chart sheet first, then data sheets
    private Task<MemoryStream> ExportChartFirstAsync(params string[] dataSheets)
    {
        var sheets = new Dictionary<string, object> { ["Speed Graph"] = new OpenXmlChartSheet(SpeedChart()) };
        foreach (var name in dataSheets)
            sheets[name] = Readings;
        return ExportAsync(sheets);
    }

    [Fact]
    public async Task ChartSheetPlotsTheDataSheetAsync()
    {
        using var stream = await ExportAsync(SpeedChart());

        using var package = new ChartPackage(stream);
        Assert.Equal("chartsheet", package.SheetType("Speed Graph"));
        var chart = package.ChartOf("Speed Graph");
        var line = chart.Descendants(Chart + "scatterChart").Single();

        // The scatter plot's two value axes: the X axis at the bottom, the Y axis on the left
        var axisIds = line.Elements(Chart + "axId").Select(a => a.Attribute("val")!.Value).ToList();
        var axes = chart.Descendants(Chart + "valAx").Where(a => axisIds.Contains(a.Element(Chart + "axId")!.Attribute("val")!.Value)).ToList();
        var xAxis = axes.Single(a => a.Element(Chart + "axPos")!.Attribute("val")!.Value == "b");
        var yAxis = axes.Single(a => a.Element(Chart + "axPos")!.Attribute("val")!.Value == "l");

        Assert.Equal("Speed", TitleText(chart));
        Assert.Equal("Odometer (m)", TitleText(xAxis));
        Assert.Equal("Speed (m/s)", TitleText(yAxis));
        Assert.Equal("0", yAxis.Element(Chart + "scaling")!.Element(Chart + "min")!.Attribute("val")!.Value);
        Assert.Equal("8", yAxis.Element(Chart + "scaling")!.Element(Chart + "max")!.Attribute("val")!.Value);
        Assert.Equal("#,##0", xAxis.Element(Chart + "numFmt")!.Attribute("formatCode")!.Value);

        var series = line.Elements(Chart + "ser").Single();
        Assert.Equal("'Raw'!$B$2:$B$4", series.Element(Chart + "yVal")!.Descendants(Chart + "f").Single().Value);
        Assert.Equal("'Raw'!$A$2:$A$4", series.Element(Chart + "xVal")!.Descendants(Chart + "f").Single().Value);
    }

    [Fact]
    public async Task SecondaryPlotIsCombinedWithThePrimaryOneAsync()
    {
        using var stream = await ExportAsync(SpeedChart());

        using var package = new ChartPackage(stream);
        var plotArea = package.ChartOf("Speed Graph").Element(Chart + "plotArea")!;

        Assert.Equal(["scatterChart", "barChart"], plotArea.Elements().Select(e => e.Name.LocalName).Where(n => n.EndsWith("Chart")).OrderByDescending(n => n));
        var bands = plotArea.Element(Chart + "barChart")!;
        Assert.Equal(3, bands.Elements(Chart + "ser").Count());
        Assert.Equal("0", bands.Element(Chart + "gapWidth")!.Attribute("val")!.Value);
    }

    [Fact]
    public async Task ChartXmlKeepsStylesLegendAndLiteralsAsync()
    {
        using var stream = await ExportAsync(SpeedChart());
        using var archive = new ZipArchive(stream, ZipArchiveMode.Read);

        using var reader = new StreamReader(archive.GetEntry("xl/charts/chart2.xml")!.Open());
        var chartXml = await reader.ReadToEndAsync();

        // Excel lists columns before lines, so the line added first is series and legend entry 3
        Assert.Contains("""<c:scatterChart><c:scatterStyle val="lineMarker"/><c:varyColors val="0"/><c:ser><c:idx val="3"/>""", chartXml);
        Assert.Contains("""<c:legendEntry><c:idx val="3"/><c:delete val="1"/></c:legendEntry>""", chartXml);
        Assert.Contains("""<a:srgbClr val="008000"><a:alpha val="25098"/></a:srgbClr>""", chartXml);
        Assert.Contains("""<c:numLit><c:formatCode>General</c:formatCode><c:ptCount val="2"/><c:pt idx="0"><c:v>5</c:v></c:pt>""", chartXml);
        Assert.Contains("""<a:bodyPr rot="4500000" vert="horz"/>""", chartXml);
        Assert.Contains("""<c:barChart><c:barDir val="col"/><c:grouping val="stacked"/>""", chartXml);
        Assert.Contains("""<c:crosses val="max"/>""", chartXml);
    }

    [Theory]
    [InlineData(OpenXmlChartLegendPosition.Right, 2)]
    [InlineData(OpenXmlChartLegendPosition.Bottom, 0)]
    public async Task HiddenLegendEntryFollowsExcelsLegendOrderAsync(OpenXmlChartLegendPosition position, int expectedEntry)
    {
        // Beside a vertical legend Excel lists stacked columns top down, so the first series is the last entry
        var chart = new OpenXmlChart { LegendPosition = position };
        var plot = new OpenXmlChartPlot(OpenXmlChartType.StackedColumn);
        plot.Series.Add(new OpenXmlChartSeries(OpenXmlChartData.FromValues(1, 2)) { ShowInLegend = false });
        plot.Series.Add(new OpenXmlChartSeries(OpenXmlChartData.FromValues(3, 4)));
        plot.Series.Add(new OpenXmlChartSeries(OpenXmlChartData.FromValues(5, 6)));
        chart.Plots.Add(plot);

        using var stream = await ExportAsync(chart);
        using var archive = new ZipArchive(stream, ZipArchiveMode.Read);
        using var reader = new StreamReader(archive.GetEntry("xl/charts/chart2.xml")!.Open());
        var chartXml = await reader.ReadToEndAsync();

        Assert.Contains($"""<c:legendEntry><c:idx val="{expectedEntry}"/><c:delete val="1"/></c:legendEntry>""", chartXml);
    }

    [Fact]
    public async Task DataSheetIsStillReadableAsync()
    {
        using var stream = await ExportAsync(SpeedChart());

        var names = await _importer.GetSheetNamesAsync(stream, leaveOpen: true);
        Assert.Equal(["Raw", "Speed Graph"], names);

        stream.Position = 0;
        var rows = await _importer.QueryAsync(stream, hasHeaderRow: true, sheetName: "Raw").ToListAsync();
        Assert.Equal(3, rows.Count);
        Assert.Equal(6.5, (double)rows[2].Speed);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task EditingWorksheetsSkipsAndPreservesTheChartSheetAsync(bool useAsync)
    {
        using var stream = await ExportChartFirstAsync("First", "Raw");
        var editor = MiniExcelV2.Editors.GetOpenXmlEditor()
            .StartEditingPipeline(stream, leaveOpen: true)
            .UpdateCellStyle("A1", style => style.FontColor = Color.Blue)
            .UpdateCellStyle("A1", style => style.FontColor = Color.Red, "Raw");

        if (useAsync)
            await editor.SaveChangesAsync();
        else
            editor.SaveChanges();

        using (var package = new ChartPackage(stream))
        {
            Assert.Equal("chartsheet", package.SheetType("Speed Graph"));
            Assert.Equal("Speed", TitleText(package.ChartOf("Speed Graph")));
        }

        stream.Position = 0;
        using var workbook = new ClosedXML.Excel.XLWorkbook(stream);
        Assert.Equal(Color.Blue.ToArgb(), workbook.Worksheet("First").Cell("A1").Style.Font.FontColor.Color.ToArgb());
        Assert.Equal(Color.Red.ToArgb(), workbook.Worksheet("Raw").Cell("A1").Style.Font.FontColor.Color.ToArgb());
    }

    [Fact]
    public async Task EditingAChartSheetByNameIsRejectedAsync()
    {
        using var stream = await ExportAsync(SpeedChart());
        var editor = MiniExcelV2.Editors.GetOpenXmlEditor()
            .StartEditingPipeline(stream)
            .UpdateCellStyle("A1", style => style.FontColor = Color.Red, "Speed Graph");

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() => editor.SaveChangesAsync());
        Assert.Contains("chart sheet", exception.Message);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task EditingAWorksheetReportsBrokenChartSheetReferencesAsync(bool deleteTarget)
    {
        using var stream = await ExportAsync(SpeedChart());
        string missingReference;
        using (var package = Package.Open(stream, FileMode.Open, FileAccess.ReadWrite))
        {
            var workbook = package.GetPart(new Uri("/xl/workbook.xml", UriKind.Relative));
            var relationship = workbook.GetRelationships()
                .Single(r => r.RelationshipType.EndsWith("/chartsheet", StringComparison.Ordinal));
            if (deleteTarget)
            {
                var target = PackUriHelper.ResolvePartUri(workbook.Uri, relationship.TargetUri);
                package.DeletePart(target);
                missingReference = target.ToString().TrimStart('/');
            }
            else
            {
                workbook.DeleteRelationship(relationship.Id);
                missingReference = relationship.Id;
            }
        }

        var editor = MiniExcelV2.Editors.GetOpenXmlEditor()
            .StartEditingPipeline(stream)
            .UpdateCellStyle("A1", style => style.FontColor = Color.Red, "Raw");

        var exception = await Assert.ThrowsAsync<InvalidDataException>(() => editor.SaveChangesAsync());
        Assert.Contains(missingReference, exception.Message);
    }

    [Fact]
    public async Task InsertingASheetKeepsTheChartSheetAsync()
    {
        using var stream = await ExportAsync(SpeedChart());

        await _exporter.InsertSheetAsync(stream, new[] { new { Note = "added" } }, sheetName: "Notes");

        stream.Position = 0;
        await AssertChartSheetIsKeptBesideTheNotesAsync(stream);
    }

    [Fact]
    public async Task CopyingAndAddingASheetKeepsTheChartSheetAsync()
    {
        using var stream = await ExportAsync(SpeedChart());
        using var output = new MemoryStream();

        await _exporter.CopyAndAddSheetAsync(stream, output, new[] { new { Note = "added" } }, sheetName: "Notes");

        await AssertChartSheetIsKeptBesideTheNotesAsync(output);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SheetOperationsKeepTheOriginalChartRelationshipTargetAsync(bool copy)
    {
        using var stream = await ExportAsync(SpeedChart());
        await MoveChartSheetPartAsync(stream, "xl/chartsheets/sheet2.xml", "xl/chartsheets/sheet1.xml");

        using var output = new MemoryStream();
        Stream result;
        if (copy)
        {
            await _exporter.CopyAndAddSheetAsync(stream, output, new[] { new { Note = "added" } }, sheetName: "Notes");
            result = output;
        }
        else
        {
            await _exporter.InsertSheetAsync(stream, new[] { new { Note = "added" } }, sheetName: "Notes");
            result = stream;
        }

        using (var package = new ChartPackage(result))
        {
            Assert.Equal("chartsheet", package.SheetType("Speed Graph"));
            Assert.NotNull(package.ChartOf("Speed Graph"));
        }
    }

    private static async Task MoveChartSheetPartAsync(Stream stream, string oldPart, string newPart)
    {
        using var archive = new ZipArchive(stream, ZipArchiveMode.Update, leaveOpen: true);
        await MoveEntryAsync(archive, oldPart, newPart);
        await MoveEntryAsync(
            archive,
            $"xl/chartsheets/_rels/{Path.GetFileName(oldPart)}.rels",
            $"xl/chartsheets/_rels/{Path.GetFileName(newPart)}.rels");

        var workbookRelsEntry = archive.GetEntry("xl/_rels/workbook.xml.rels")!;
        var workbookRelsPath = workbookRelsEntry.FullName;
        XDocument workbookRels;
        await using (var workbookRelsStream = workbookRelsEntry.Open())
            workbookRels = await XDocument.LoadAsync(workbookRelsStream, LoadOptions.None, default);

        var chartRelationship = workbookRels.Root!.Elements()
            .Single(element => element.Attribute("Type")!.Value.EndsWith("/chartsheet", StringComparison.Ordinal));
        chartRelationship.SetAttributeValue("Target", $"/{newPart}");

        workbookRelsEntry.Delete();
        await using (var newWorkbookRelsStream = archive.CreateEntry(workbookRelsPath).Open())
            await workbookRels.SaveAsync(newWorkbookRelsStream, SaveOptions.DisableFormatting, default);
    }

    private static async Task MoveEntryAsync(ZipArchive archive, string oldPath, string newPath)
    {
        var oldEntry = archive.GetEntry(oldPath)!;
        using var contents = new MemoryStream();
        await using (var oldStream = oldEntry.Open())
            await oldStream.CopyToAsync(contents);
        oldEntry.Delete();

        contents.Position = 0;
        await using var newStream = archive.CreateEntry(newPath).Open();
        await contents.CopyToAsync(newStream);
    }

    private async Task AssertChartSheetIsKeptBesideTheNotesAsync(Stream stream)
    {
        using (var package = new ChartPackage(stream))
            Assert.Equal("chartsheet", package.SheetType("Speed Graph"));

        stream.Position = 0;
        var notes = await _importer.QueryAsync(stream, hasHeaderRow: true, sheetName: "Notes").ToListAsync();
        Assert.Equal("added", (string)notes.Single().Note);
    }

    [Fact]
    public async Task ChartSheetCanNotBeInsertedAsync()
    {
        using var stream = await ExportAsync(SpeedChart());

        await Assert.ThrowsAsync<NotSupportedException>(() => _exporter.InsertSheetAsync(stream, new OpenXmlChartSheet(SpeedChart()), sheetName: "Another"));
    }

    [Fact]
    public async Task ChartSheetCanNotBeAddedToACopyAsync()
    {
        using var stream = await ExportAsync(SpeedChart());
        using var output = new MemoryStream();

        await Assert.ThrowsAsync<NotSupportedException>(() => _exporter.CopyAndAddSheetAsync(stream, output, new OpenXmlChartSheet(SpeedChart()), sheetName: "Another"));
    }

    [Fact]
    public async Task OverwritingAChartSheetIsRejectedAsync()
    {
        using var stream = await ExportAsync(SpeedChart());

        await Assert.ThrowsAsync<NotSupportedException>(() => _exporter.InsertSheetAsync(stream, Readings, sheetName: "Speed Graph", overwriteSheet: true));
    }

    [Fact]
    public async Task OverwritingAChartSheetInACopyIsRejectedAsync()
    {
        using var stream = await ExportAsync(SpeedChart());
        using var output = new MemoryStream();

        await Assert.ThrowsAsync<NotSupportedException>(() => _exporter.CopyAndAddSheetAsync(stream, output, Readings, sheetName: "Speed Graph", overwriteSheet: true));
    }

    [Fact]
    public async Task QueryWithoutASheetNameSkipsTheChartSheetAsync()
    {
        using var stream = await ExportChartFirstAsync("A", "B");

        var rows = await _importer.QueryAsync(stream, hasHeaderRow: true).ToListAsync();

        Assert.Equal(6.5, (double)rows[2].Speed);
    }

    [Fact]
    public async Task QueryingAChartSheetByNameIsRejectedAsync()
    {
        using var stream = await ExportAsync(SpeedChart());

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() => _importer.QueryAsync(stream, sheetName: "Speed Graph").ToListAsync().AsTask());
        Assert.Contains("chart sheet", exception.Message);
    }

    [Fact]
    public async Task DataTableWithoutASheetNameSkipsTheChartSheetAsync()
    {
        using var stream = await ExportChartFirstAsync("Data");

        var table = await _importer.QueryAsDataTableAsync(stream);

        Assert.Equal("Data", table.TableName);
        Assert.Equal(3, table.Rows.Count);
    }

    [Fact]
    public async Task DataReaderSkipsTheChartSheetAsync()
    {
        using var stream = await ExportAsync(SpeedChart());
        await using var reader = await _importer.GetAsyncDataReader(stream, hasHeaderRow: true);

        var rows = 0;
        while (await reader.ReadAsync())
            rows++;

        Assert.Equal(3, rows);
        Assert.False(await reader.NextResultAsync());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task DataReaderRejectsAChartOnlyWorkbook(bool useAsync)
    {
        using var stream = await ExportChartFirstAsync();

        if (useAsync)
        {
            var exception = await Assert.ThrowsAsync<InvalidOperationException>(
                async () => await _importer.GetAsyncDataReader(stream));
            Assert.Contains("no worksheets to read", exception.Message);
        }
        else
        {
            var exception = Assert.Throws<InvalidOperationException>(
                () => _importer.GetDataReader(stream));
            Assert.Contains("no worksheets to read", exception.Message);
        }
    }

    [Fact]
    public async Task CommentsWithoutASheetNameSkipTheChartSheetAsync()
    {
        using var stream = await ExportChartFirstAsync("Data");

        var comments = await _importer.RetrieveCommentsAsync(stream);

        Assert.Equal("Data", comments.SheetName);
    }

    [Fact]
    public async Task PictureWithoutASheetNameGoesOnTheFirstDataSheetAsync()
    {
        using var stream = await ExportChartFirstAsync("Data");
        var picture = new MiniExcelPicture { ImageBytes = File.ReadAllBytes(PathHelper.GetFile("images/test-image-blue.png")), CellAddress = "C3" };

        await MiniExcelV2.Templaters.GetOpenXmlTemplater().AddPictureAsync(stream, images: picture);

        // AddPicture closes the stream, which still gives its bytes
        using var archive = new ZipArchive(new MemoryStream(stream.ToArray()), ZipArchiveMode.Read);
        using var reader = new StreamReader(archive.GetEntry("xl/worksheets/sheet2.xml")!.Open());
        Assert.Contains("drawing", await reader.ReadToEndAsync());
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public async Task MajorUnitMustBePositiveAsync(double majorUnit)
    {
        var chart = SpeedChart();
        chart.YAxis.MajorUnit = majorUnit;

        await Assert.ThrowsAsync<InvalidOperationException>(() => ExportAsync(chart));
    }

    [Theory]
    [InlineData(8)]
    [InlineData(10)]
    public async Task AxisMinimumMustBeBelowTheMaximumAsync(double minimum)
    {
        var chart = SpeedChart();
        chart.YAxis.Minimum = minimum;

        await Assert.ThrowsAsync<InvalidOperationException>(() => ExportAsync(chart));
    }

    [Theory]
    [InlineData(double.PositiveInfinity)]
    [InlineData(double.NaN)]
    public async Task NonFiniteAxisValueIsRejectedAsync(double value)
    {
        var chart = SpeedChart();
        chart.YAxis.Maximum = value;

        await Assert.ThrowsAsync<InvalidOperationException>(() => ExportAsync(chart));
    }

    [Fact]
    public async Task ScatterAndColumnPlotsCanNotShareAxesAsync()
    {
        var chart = SpeedChart();
        chart.Plots[1].UseSecondaryAxes = false;

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() => ExportAsync(chart));
        Assert.Contains("primary axes", exception.Message);
    }

    [Fact]
    public async Task ChartWithoutPlotsIsRejectedAsync()
    {
        await Assert.ThrowsAsync<InvalidOperationException>(() => ExportAsync(new OpenXmlChart()));
    }

    [Theory]
    [InlineData("Raw", "A2:A10", "'Raw'!$A$2:$A$10")]
    [InlineData("O'Brien", "c3", "'O''Brien'!$C$3")]
    public void RangeIsAbsoluteAndQuoted(string sheetName, string range, string expected)
    {
        var data = OpenXmlChartData.FromRange(sheetName, range);
        Assert.Equal(expected, data.Formula);
    }

    [Theory]
    [InlineData("A")]
    [InlineData("A1:B2:C3")]
    [InlineData("B5:A1")]
    public void InvalidRangeIsRejected(string range)
    {
        Assert.ThrowsAny<ArgumentException>(() => OpenXmlChartData.FromRange("Raw", range));
    }

    private static string TitleText(XElement element)
        => string.Concat(element.Element(Chart + "title")!.Descendants(Drawing + "t").Select(t => t.Value));
}
