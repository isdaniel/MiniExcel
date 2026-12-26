using System.ComponentModel;

namespace Apache.Luovell.OpenXml.Tests.CellValues;

public class EnumImportTests
{
    public enum Status { Ready = 1, READY = 2, Pending = 3 }

    public enum DescribedStatus
    {
        [Description("First")] Ready = 1,
        [Description("Second")] READY = 2
    }

    public class Row
    {
        public Status State { get; set; }
        public DescribedStatus Result { get; set; }
    }

    [Theory]
    [InlineData("READY", "Second", Status.READY, DescribedStatus.READY)]
    [InlineData("Ready", "First", Status.Ready, DescribedStatus.Ready)]
    [InlineData("pending", "2", Status.Pending, DescribedStatus.READY)]
    public void ImportPreservesExactNamesAndDescriptions(string state, string result, Status expectedState, DescribedStatus expectedResult)
    {
        using var stream = new MemoryStream();
        MiniExcelV2.Exporters.GetOpenXmlExporter().Export(stream, new[] { new { State = state, Result = result } });
        stream.Position = 0;

        var row = MiniExcelV2.Importers.GetOpenXmlImporter().Query<Row>(stream).Single();

        Assert.Equal(expectedState, row.State);
        Assert.Equal(expectedResult, row.Result);
    }
}
