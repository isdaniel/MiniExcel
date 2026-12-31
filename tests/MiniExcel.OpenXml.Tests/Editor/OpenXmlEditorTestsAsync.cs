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
using ClosedXML.Excel;
using Apache.Luovell.Tests.Common.Utils;

namespace Apache.Luovell.OpenXml.Tests.Editor;

public class OpenXmlEditorTestsAsync
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SaveWithoutEditsCopiesWorkbookToOutputPath(bool overwriteLargerFile)
    {
        using var source = AutoDeletingPath.Create();
        using var output = AutoDeletingPath.Create();
        CreateWorkbook(source.FilePath);
        var original = File.ReadAllBytes(source.FilePath);
        if (overwriteLargerFile)
            File.WriteAllBytes(output.FilePath, new byte[original.Length + 1]);

        await MiniExcelV2.Editors.GetOpenXmlEditor()
            .StartEditingPipeline(source.FilePath)
            .SaveChangesAsync(output.FilePath);

        Assert.Equal(original, File.ReadAllBytes(output.FilePath));
        Assert.Equal(original, File.ReadAllBytes(source.FilePath));
    }

    [Fact]
    public async Task SaveWithoutEditsToSamePathLeavesWorkbookIntact()
    {
        using var path = AutoDeletingPath.Create();
        CreateWorkbook(path.FilePath);
        var original = File.ReadAllBytes(path.FilePath);

        await MiniExcelV2.Editors.GetOpenXmlEditor()
            .StartEditingPipeline(path.FilePath)
            .SaveChangesAsync(path.FilePath);

        Assert.Equal(original, File.ReadAllBytes(path.FilePath));
    }

    [Fact]
    public async Task SaveWithoutEditsToAnotherStreamOnTheSameFileSkipsCopy()
    {
        using var path = AutoDeletingPath.Create();
        CreateWorkbook(path.FilePath);
        using var source = File.Open(path.FilePath, FileMode.Open, FileAccess.ReadWrite, FileShare.ReadWrite);
        using var output = File.Open(path.FilePath, FileMode.Open, FileAccess.Write, FileShare.ReadWrite);

        await MiniExcelV2.Editors.GetOpenXmlEditor()
            .StartEditingPipeline(source, leaveOpen: true)
            .SaveChangesAsync(output);

        Assert.Equal(0, source.Position);
        Assert.Equal(0, output.Position);
    }

    [Fact]
    public async Task SaveAppliesUpdatesInCellOrderAndPreservesExistingStyle()
    {
        using var path = AutoDeletingPath.Create();
        using (var workbook = new XLWorkbook())
        {
            var worksheet = workbook.AddWorksheet("Data");
            var firstCell = worksheet.Cell("A1");
            firstCell.Value = 12.34;
            firstCell.Style.NumberFormat.Format = "0.00";
            firstCell.Style.Fill.BackgroundColor = XLColor.Yellow;
            firstCell.Style.Border.LeftBorder = XLBorderStyleValues.Thin;
            firstCell.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
            worksheet.Cell("X100").Value = "last";
            workbook.SaveAs(path.ToString());
        }

        await MiniExcelV2.Editors.GetOpenXmlEditor()
            .StartEditingPipeline(path.ToString())
            .UpdateCellStyle("X100", style => style.FontColor = Color.Blue, "Data")
            .UpdateCellStyle("A1", style => style.FontColor = Color.Red, "Data")
            .SaveChangesAsync();

        using var updatedWorkbook = new XLWorkbook(path.ToString());
        var updatedWorksheet = updatedWorkbook.Worksheet("Data");
        var firstCellStyle = updatedWorksheet.Cell("A1").Style;

        Assert.Equal(Color.Red.ToArgb(), firstCellStyle.Font.FontColor.Color.ToArgb());
        Assert.Equal(Color.Blue.ToArgb(), updatedWorksheet.Cell("X100").Style.Font.FontColor.Color.ToArgb());
        Assert.Equal("0.00", firstCellStyle.NumberFormat.Format);
        Assert.Equal(XLColor.Yellow, firstCellStyle.Fill.BackgroundColor);
        Assert.Equal(XLBorderStyleValues.Thin, firstCellStyle.Border.LeftBorder);
        Assert.Equal(XLAlignmentHorizontalValues.Center, firstCellStyle.Alignment.Horizontal);
    }

    [Fact]
    public async Task LastUpdateWinsForTheSameCell()
    {
        using var path = AutoDeletingPath.Create();
        CreateWorkbook(path.ToString());

        await MiniExcelV2.Editors.GetOpenXmlEditor()
            .StartEditingPipeline(path.ToString())
            .UpdateCellStyle("A1", style => style.FontColor = Color.Red)
            .UpdateCellStyle("A1", style => style.FontColor = Color.Blue)
            .SaveChangesAsync();

        using var workbook = new XLWorkbook(path.ToString());
        Assert.Equal(Color.Blue.ToArgb(), workbook.Worksheet(1).Cell("A1").Style.Font.FontColor.Color.ToArgb());
    }

    [Fact]
    public async Task SaveAsyncUpdatesASelectedWorksheetInAStream()
    {
        using var stream = new MemoryStream();
        using (var workbook = new XLWorkbook())
        {
            workbook.AddWorksheet("First").Cell("A1").Value = "first";
            workbook.AddWorksheet("Second").Cell("A1").Value = "second";
            workbook.SaveAs(stream);
        }

        await MiniExcelV2.Editors.GetOpenXmlEditor()
            .StartEditingPipeline(stream, leaveOpen: true)
            .UpdateCellStyle("A1", style => style.FontColor = Color.Blue, "Second")
            .SaveChangesAsync();

        stream.Position = 0;
        using var updatedWorkbook = new XLWorkbook(stream);
        Assert.NotEqual(Color.Blue.ToArgb(), updatedWorkbook.Worksheet("First").Cell("A1").Style.Font.FontColor.Color.ToArgb());
        Assert.Equal(Color.Blue.ToArgb(), updatedWorkbook.Worksheet("Second").Cell("A1").Style.Font.FontColor.Color.ToArgb());
    }

    [Fact]
    public async Task FailedSaveLeavesTheOriginalWorkbookUnchanged()
    {
        using var path = AutoDeletingPath.Create();
        CreateWorkbook(path.ToString());

        var editor = MiniExcelV2.Editors.GetOpenXmlEditor()
            .StartEditingPipeline(path.ToString())
            .UpdateCellStyle("A1", style => style.FontColor = Color.Red)
            .UpdateCellStyle("A2", style => style.FontColor = Color.Blue);

        await Assert.ThrowsAsync<InvalidDataException>(() => editor.SaveChangesAsync());

        using var workbook = new XLWorkbook(path.ToString());
        Assert.NotEqual(Color.Red.ToArgb(), workbook.Worksheet(1).Cell("A1").Style.Font.FontColor.Color.ToArgb());
    }

    private static void CreateWorkbook(string path)
    {
        using var workbook = new XLWorkbook();
        workbook.AddWorksheet("Data").Cell("A1").Value = "value";
        workbook.SaveAs(path);
    }
}
