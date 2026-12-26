using Apache.Luovell.Tests.Common.Utils;

namespace Apache.Luovell.OpenXml.Tests.Issues;

// https://github.com/apache/luovell/issues/1152
public class Issue1152Tests
{
    private readonly OpenXmlExporter _excelExporter = MiniExcelV2.Exporters.GetOpenXmlExporter();
    private readonly OpenXmlImporter _excelImporter = MiniExcelV2.Importers.GetOpenXmlImporter();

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
        using var source = AutoDeletingPath.Create();
        using var target = AutoDeletingPath.Create();
        var data = new[] { new { old = "a", other = "b" } };
        if (useAsync)
            await _excelExporter.ExportAsync(source.ToString(), data);
        else
            _excelExporter.Export(source.ToString(), data);

        using var table = useAsync
            ? await _excelImporter.QueryAsDataTableAsync(source.ToString())
            : _excelImporter.QueryAsDataTable(source.ToString());
        var column = table.Columns["old"]!;
        column.ColumnName = "new";
        if (caption is not null)
            column.Caption = caption;

        if (useAsync)
            await _excelExporter.ExportAsync(target.ToString(), table);
        else
            _excelExporter.Export(target.ToString(), table);

        var rows = _excelImporter.Query(target.ToString()).ToList();
        Assert.Equal(expectedHeader, rows[0].A);
        Assert.Equal("other", rows[0].B);
        Assert.Equal("a", rows[1].A);
        Assert.Equal("b", rows[1].B);
    }
}
