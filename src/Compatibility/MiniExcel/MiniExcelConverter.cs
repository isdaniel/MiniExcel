using Zomp.SyncMethodGenerator;

namespace MiniExcelLib;

[Obsolete("This compatibility API will be removed in a future release. Use Apache.Luovell.MiniExcelConverter instead.")]
public static partial class MiniExcelConverter
{
    [CreateSyncVersion]
    public static async Task ConvertCsvToXlsxAsync(string csvPath, string xlsxPath, bool csvHasHeader = false, CancellationToken cancellationToken = default)
    {
        await Apache.Luovell.MiniExcelConverter.ConvertCsvToXlsxAsync(csvPath, xlsxPath, csvHasHeader, cancellationToken).ConfigureAwait(false);
    }

    [CreateSyncVersion]
    public static async Task ConvertCsvToXlsxAsync(Stream csvStream, Stream xlsxStream, bool csvHasHeader = false, CancellationToken cancellationToken = default)
    {
        await Apache.Luovell.MiniExcelConverter.ConvertCsvToXlsxAsync(csvStream, xlsxStream, csvHasHeader, cancellationToken).ConfigureAwait(false);
    }

    [CreateSyncVersion]
    public static async Task ConvertXlsxToCsvAsync(string xlsxPath, string csvPath, bool xlsxHasHeader = true, CancellationToken cancellationToken = default)
    {
        await Apache.Luovell.MiniExcelConverter.ConvertXlsxToCsvAsync(xlsxPath, csvPath, xlsxHasHeader, cancellationToken).ConfigureAwait(false);
    }

    [CreateSyncVersion]
    public static async Task ConvertXlsxToCsvAsync(Stream xlsxStream, Stream csvStream, bool xlsxHasHeader = true, CancellationToken cancellationToken = default)
    {
        await Apache.Luovell.MiniExcelConverter.ConvertXlsxToCsvAsync(xlsxStream, csvStream, xlsxHasHeader, cancellationToken).ConfigureAwait(false);
    }
}
