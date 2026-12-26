using Apache.Luovell.Core.Exceptions;

namespace Apache.Luovell.OpenXml.Tests.Main;

public class EnumeratorDisposalTests
{
    private class EmptyRow { }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task DisposesEnumeratorWhenColumnMappingFails(bool useAsync)
    {
        var disposed = false;
        IEnumerable<object> Rows()
        {
            try
            {
                yield return new EmptyRow();
            }
            finally
            {
                disposed = true;
            }
        }

        using var stream = new MemoryStream();
        var exporter = MiniExcelV2.Exporters.GetOpenXmlExporter();
        if (useAsync)
            await Assert.ThrowsAsync<InvalidMappingException>(() => exporter.ExportAsync(stream, Rows()));
        else
            Assert.Throws<InvalidMappingException>(() => exporter.Export(stream, Rows()));

        Assert.True(disposed);
    }
}
