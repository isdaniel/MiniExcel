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

using Apache.Luovell.Tests.Common.Utils;
using ClosedXML.Excel;

namespace Apache.Luovell.OpenXml.Tests.Templates;

/// <summary>Group markers that do not form a group around at least one row.</summary>
public class TemplateGroupMarkerTests
{
    private readonly OpenXmlTemplater _templater = MiniExcelV2.Templaters.GetOpenXmlTemplater();

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task UnmatchedGroupMarkersDoNotRepeatRows(bool useAsync)
    {
        // Saved by Excel, with one case on each sheet and one cell on each row of column A
        var templatePath = PathHelper.GetFile("xlsx/TestIssue1732.xlsx");
        var value = new
        {
            items = new[] { new { Name = "Jack" }, new { Name = "Mike" } },
            title = "@endgroup"
        };

        var sheets = await Fill(templatePath, value, useAsync);

        // The cases reported in https://github.com/apache/luovell/issues/1732
        Assert.Equal(["A1=Report"], sheets["EndGroupBelowOneRow"]);
        Assert.Equal(["A1=A", "A2=B"], sheets["EndGroupBelowTwoRows"]);
        Assert.Equal(["A1=End"], sheets["GroupWithoutRows"]);
        Assert.Equal(["A1=Jack", "A2=Mike"], sheets["SecondEndGroup"]);
        // It must not take an item away from a group that follows it
        Assert.Equal(["A2=Jack", "A3=Mike"], sheets["EndGroupBeforeGroup"]);

        // The markers of a group without rows leave no gap before or after the rows of another group
        Assert.Equal(["A1=Jack", "A2=Mike", "A3=End"], sheets["EmptyGroupBeforeGroup"]);
        Assert.Equal(["A1=Jack", "A2=Mike", "A3=End"], sheets["EmptyGroupAfterGroup"]);

        // An @endgroup without a @group is left out, and the rows after it stay where they are
        Assert.Equal(["A2=Start", "A3=End"], sheets["EndGroupOnFirstRow"]);
        Assert.Equal(["A1=Start", "A2=Middle", "A4=End"], sheets["RowAfterEndGroup"]);
        Assert.Equal(["A1=Jack", "A2=Mike", "A4=End"], sheets["RowAfterSecondEndGroup"]);
        Assert.Equal(["A1=Start", "A2=End"], sheets["GroupWithoutRowsBelow"]);

        // Only the rows around the value are checked: whether a value that reads as a marker is written is a separate matter
        Assert.Equal(["A1=Report"], sheets["ValueBelowOneRow"].Where(cell => !cell.StartsWith("A2=")));
        Assert.Equal(["A1=Start", "A2=Middle", "A4=End"], sheets["ValueBetweenRows"].Where(cell => !cell.StartsWith("A3=")));

        // Nested groups are not supported, so only the content is checked and not the row numbers
        Assert.Equal(["Jack", "Mike", "End"], sheets["NestedGroups"].Select(cell => cell.Split('=')[1]));
    }

    // Fills the template, and reads the cells of every sheet back as "address=value"
    private async Task<Dictionary<string, string[]>> Fill(string templatePath, object value, bool useAsync)
    {
        // Rows that are repeated without end must fail the test instead of filling the memory or hanging the run
        using var filled = new BoundedStream(1 << 16);
        await Task.Run(async () =>
            {
                if (useAsync)
                    await _templater.FillTemplateAsync(filled, templatePath, value);
                else
                    _templater.FillTemplate(filled, templatePath, value);
            })
            .WaitAsync(TimeSpan.FromSeconds(30));

        filled.Position = 0;
        using var result = new XLWorkbook(filled);
        return result.Worksheets.ToDictionary(
            sheet => sheet.Name,
            sheet => sheet.CellsUsed().Select(cell => $"{cell.Address}={cell.GetString()}").ToArray());
    }

    private sealed class BoundedStream(int limit) : MemoryStream
    {
        public override void Write(byte[] buffer, int offset, int count)
        {
            Check(count);
            base.Write(buffer, offset, count);
        }

        public override void Write(ReadOnlySpan<byte> buffer)
        {
            Check(buffer.Length);
            base.Write(buffer);
        }

        public override void WriteByte(byte value)
        {
            Check(1);
            base.WriteByte(value);
        }

        public override Task WriteAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
        {
            Check(count);
            return base.WriteAsync(buffer, offset, count, cancellationToken);
        }

        public override ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default)
        {
            Check(buffer.Length);
            return base.WriteAsync(buffer, cancellationToken);
        }

        private void Check(int count)
        {
            if (Position + count > limit)
                throw new IOException($"The filled template is larger than {limit} bytes.");
        }
    }
}
