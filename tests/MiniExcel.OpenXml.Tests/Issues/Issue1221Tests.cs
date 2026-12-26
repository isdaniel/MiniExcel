using ClosedXML.Excel;
using Apache.Luovell.Tests.Common.Utils;

namespace Apache.Luovell.OpenXml.Tests.Issues;

public class Issue1221Tests
{
    private readonly OpenXmlImporter _excelImporter = MiniExcelV2.Importers.GetOpenXmlImporter();

    [Fact]
    public async Task GetColumnNamesReturnsHeadersWhenSheetHasOnlyHeaderRow()
    {
        using var stream = CreateWorkbook(sheet =>
        {
            sheet.Cell("A1").Value = "Id";
            sheet.Cell("B1").Value = "Name";
        });

        await AssertColumnNames(["Id", "Name"], stream, hasHeaderRow: true);
    }

    [Fact]
    public async Task GetColumnNamesFromPathReturnsHeadersWhenSheetHasOnlyHeaderRow()
    {
        using var path = AutoDeletingPath.Create();
        using (var workbook = new XLWorkbook())
        {
            var sheet = workbook.AddWorksheet("Sheet1");
            sheet.Cell("A1").Value = "Id";
            sheet.Cell("B1").Value = "Name";
            workbook.SaveAs(path.FilePath);
        }

        Assert.Equal(["Id", "Name"], _excelImporter.GetColumnNames(path.FilePath, hasHeaderRow: true));
        Assert.Equal(["Id", "Name"], await _excelImporter.GetColumnNamesAsync(path.FilePath, hasHeaderRow: true));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task GetColumnNamesReturnsHeadersFromStartCell(bool hasDataRow)
    {
        using var stream = CreateWorkbook(sheet =>
        {
            sheet.Cell("A1").Value = "Title";
            sheet.Cell("A3").Value = "Outside";
            sheet.Cell("B3").Value = "Id";
            sheet.Cell("C3").Value = "Name";

            if (hasDataRow)
                sheet.Cell("B4").Value = 1;
        });

        await AssertColumnNames(["Id", "Name"], stream, hasHeaderRow: true, startCell: "B3");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task GetColumnNamesAppliesSameNamingRulesWithAndWithoutData(bool hasDataRow)
    {
        using var stream = CreateWorkbook(sheet =>
        {
            sheet.Cell("A1").Value = " Id ";
            sheet.Cell("C1").Value = "Name";
            sheet.Cell("D1").Value = " ";
            sheet.Cell("E1").Value = "Name";
            sheet.Cell("F1").Value = "name";
            sheet.Cell("G1").Value = 1.5;
            sheet.Cell("H1").Value = true;

            if (hasDataRow)
                sheet.Cell("A2").Value = 1;
        });

        // A header cell is turned into a name with the current culture
        await AssertColumnNames([" Id ", "Name", "name", 1.5.ToString(), "True"], stream, hasHeaderRow: true);
    }

    [Fact]
    public async Task GetColumnNamesReturnsHeadersWhenDataFollows()
    {
        using var stream = CreateWorkbook(sheet =>
        {
            sheet.Cell("A1").Value = "Id";
            sheet.Cell("B1").Value = "Name";
            sheet.Cell("A2").Value = 1;
            sheet.Cell("B2").Value = "Jack";
            sheet.Cell("C2").Value = "no header";
        });

        await AssertColumnNames(["Id", "Name"], stream, hasHeaderRow: true);
        await AssertColumnNames(["A", "B", "C"], stream, hasHeaderRow: false);
    }

    [Fact]
    public async Task GetColumnNamesReturnsLettersForHeaderOnlySheetWithoutHeaderFlag()
    {
        using var stream = CreateWorkbook(sheet =>
        {
            sheet.Cell("A1").Value = "Id";
            sheet.Cell("B1").Value = "Name";
        });

        await AssertColumnNames(["A", "B"], stream, hasHeaderRow: false);
    }

    [Fact]
    public async Task GetColumnNamesIsEmptyWhenFirstRowIsBlank()
    {
        using var stream = CreateWorkbook(sheet =>
        {
            sheet.Cell("A2").Value = "Id";
            sheet.Cell("A3").Value = 1;
        });

        await AssertColumnNames([], stream, hasHeaderRow: true);
    }

    [Fact]
    public async Task GetColumnNamesDoesNotCountBlankRowsAgainstSynthesizedCellsLimit()
    {
        using var stream = CreateWorkbook(sheet =>
        {
            sheet.Cell("A40000").Value = "Id";
            sheet.Cell("C40000").Value = "Name";
        });

        await AssertColumnNames([], stream, hasHeaderRow: true);
        await AssertColumnNames(["A", "B", "C"], stream, hasHeaderRow: false);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task GetColumnNamesIsEmptyWhenSheetIsEmpty(bool hasHeaderRow)
    {
        using var stream = CreateWorkbook(_ => { });

        await AssertColumnNames([], stream, hasHeaderRow);
    }

    private async Task AssertColumnNames(string[] expected, MemoryStream stream, bool hasHeaderRow, string startCell = "A1")
    {
        stream.Position = 0;
        Assert.Equal(expected, _excelImporter.GetColumnNames(stream, hasHeaderRow, startCell: startCell, leaveOpen: true));

        stream.Position = 0;
        Assert.Equal(expected, await _excelImporter.GetColumnNamesAsync(stream, hasHeaderRow, startCell: startCell, leaveOpen: true));
    }

    private static MemoryStream CreateWorkbook(Action<IXLWorksheet> fill)
    {
        using var workbook = new XLWorkbook();
        fill(workbook.AddWorksheet("Sheet1"));

        var stream = new MemoryStream();
        workbook.SaveAs(stream);
        return stream;
    }
}
