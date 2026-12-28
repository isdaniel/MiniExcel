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

using ClosedXML.Excel;

namespace MiniExcelLib.OpenXml.Tests.Templates;

public class TemplateHeaderPlaceholderTests
{
    private readonly OpenXmlTemplater _templater = MiniExcelV2.Templaters.GetOpenXmlTemplater();

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task MissingHeaderMemberDoesNotMatchShorterMemberName(bool useDictionaries, bool useAsync)
    {
        object people = useDictionaries
            ? new List<Dictionary<string, object?>> { new() { ["Name"] = "Jack" }, new() { ["Name"] = "Mike" } }
            : new[] { new { Name = "Jack" }, new { Name = "Mike" } }.ToList();

        var rows = await FillFirstColumn(people, useAsync, ["@header{{people.NameSuffix}}", "End"]);

        Assert.Equal(["End"], rows);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task ConstantHeaderIsWrittenOnceInAGroup(bool useDataTable, bool useAsync)
    {
        using var table = new DataTable();
        table.Columns.Add("Name", typeof(string));
        table.Columns.Add("NameSuffix", typeof(string));
        table.Rows.Add("Jack", "Jr");
        table.Rows.Add("Mike", "Jr");
        object people = useDataTable ? table : new[]
        {
            new { Name = "Jack", NameSuffix = "Jr" },
            new { Name = "Mike", NameSuffix = "Jr" }
        }.ToList();

        var rows = await FillFirstColumn(people, useAsync,
            ["@group", "@header{{people.NameSuffix}}", "{{people.Name}}", "@endgroup", "End"]);

        Assert.Equal(["Jr", "Jack", "Mike", "End"], rows);
    }

    [Fact]
    public async Task SkippedUngroupedHeaderDoesNotShiftTheFollowingGroupAgain()
    {
        var people = new[] { new { Name = "Jack", Team = "A" }, new { Name = "Mike", Team = "A" } }.ToList();

        var rows = await FillFirstColumn(people, false,
            ["@header{{people.NameSuffix}}", "Start", "@group", "@header{{people.Team}}", "{{people.Name}}", "@endgroup", "End"]);

        Assert.Equal(["Start", "A", "Jack", "Mike", "End"], rows);
    }

    [Theory]
    [InlineData("{{people.Name}}", true)]
    [InlineData("{{people.Details.Label}}", true)]
    [InlineData("{{people.Name }}", false)]
    public async Task OtherHeaderCellsContributeOnlyWhenTheirPlaceholdersResolve(string detail, bool headerRepeats)
    {
        var people = new[]
        {
            new { Name = "Jack", NameSuffix = "Jr", Details = new { Label = "First" } },
            new { Name = "Mike", NameSuffix = "Jr", Details = new { Label = "Second" } }
        }.ToList();

        var rows = await FillFirstColumn(people, false,
            ["@group", "@header{{people.NameSuffix}}", "{{people.Name}}", "@endgroup", "End"], detail);

        string[] expected = headerRepeats ? ["Jr", "Jack", "Jr", "Mike", "End"] : ["Jr", "Jack", "Mike", "End"];
        Assert.Equal(expected, rows);
    }

    private async Task<string[]> FillFirstColumn(object people, bool useAsync, string[] templateRows, string? headerDetail = null)
    {
        using var template = new MemoryStream();
        using (var workbook = new XLWorkbook())
        {
            var sheet = workbook.AddWorksheet("Sheet1");
            for (var index = 0; index < templateRows.Length; index++)
                sheet.Cell(index + 1, 1).Value = templateRows[index];
            if (headerDetail is not null)
                sheet.Cell("B2").Value = headerDetail;
            workbook.SaveAs(template);
        }

        using var filled = new MemoryStream();
        if (useAsync)
            await _templater.FillTemplateAsync(filled, template, new { people });
        else
            _templater.FillTemplate(filled, template, new { people });

        filled.Position = 0;
        using var result = new XLWorkbook(filled);
        var sheetResult = result.Worksheet(1);
        return Enumerable.Range(1, sheetResult.LastRowUsed()!.RowNumber())
            .Select(row => sheetResult.Cell(row, 1).GetString()).ToArray();
    }
}
