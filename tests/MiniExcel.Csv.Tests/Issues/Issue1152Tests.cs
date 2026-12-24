namespace MiniExcelLib.Csv.Tests.Issues;

// https://github.com/apache/luovell/issues/1152
public class Issue1152Tests
{
    private readonly CsvExporter _csvExporter = MiniExcelV2.Exporters.GetCsvExporter();
    private readonly CsvImporter _csvImporter = MiniExcelV2.Importers.GetCsvImporter();

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task RenamedColumnFromQueryAsDataTable_IsExportedWithNewName(bool useAsync)
        => AssertExportedHeaderAsync(useAsync, caption: null, expectedHeader: "new");

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task ExplicitCaptionSetAfterQueryAsDataTable_StillWinsOverColumnName(bool useAsync)
        => AssertExportedHeaderAsync(useAsync, caption: "Shown", expectedHeader: "Shown");

    private async Task AssertExportedHeaderAsync(bool useAsync, string? caption, string expectedHeader)
    {
        using var source = AutoDeletingPath.Create(ExcelType.Csv);
        using var target = AutoDeletingPath.Create(ExcelType.Csv);
        var data = new[] { new { old = "a", other = "b" } };
        if (useAsync)
            await _csvExporter.ExportAsync(source.ToString(), data);
        else
            _csvExporter.Export(source.ToString(), data);

        using var table = useAsync
            ? await _csvImporter.QueryAsDataTableAsync(source.ToString())
            : _csvImporter.QueryAsDataTable(source.ToString());
        var column = table.Columns["old"]!;
        column.ColumnName = "new";
        if (caption is not null)
            column.Caption = caption;

        if (useAsync)
            await _csvExporter.ExportAsync(target.ToString(), table);
        else
            _csvExporter.Export(target.ToString(), table);

        var rows = _csvImporter.Query(target.ToString()).ToList();
        Assert.Equal(expectedHeader, rows[0].A);
        Assert.Equal("other", rows[0].B);
        Assert.Equal("a", rows[1].A);
        Assert.Equal("b", rows[1].B);
    }
}
