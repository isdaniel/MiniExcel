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

namespace Apache.Luovell.OpenXml.Tests.Issues;

/// <summary>
/// Issue #1311: filling a template from a DataTable threw a NullReferenceException when the template had a placeholder
/// for a column that the table does not have. Such a placeholder is now left empty and the other columns are filled.
/// </summary>
public class Issue1311Tests
{
    private readonly OpenXmlImporter _importer = MiniExcelV2.Importers.GetOpenXmlImporter();
    private readonly OpenXmlExporter _exporter = MiniExcelV2.Exporters.GetOpenXmlExporter();
    private readonly OpenXmlTemplater _templater = MiniExcelV2.Templaters.GetOpenXmlTemplater();

    // Name and Age are the only columns, so {{people.Nickname}} and {{people.Email}} have nothing to read
    private static DataTable PeopleTable()
    {
        var table = new DataTable();
        table.Columns.Add("Name", typeof(string));
        table.Columns.Add("Age", typeof(int));
        table.Rows.Add("Jack", 25);
        table.Rows.Add("Mike", 30);
        table.Rows.Add("Lisa", 41);
        return table;
    }

    // a sheet with the header row H1, H2, ... and below it one row with the given cells
    private AutoDeletingPath CreateTemplate(params string[] cells)
    {
        var row = new Dictionary<string, object>();
        for (var i = 0; i < cells.Length; i++)
            row[$"H{i + 1}"] = cells[i];

        var template = AutoDeletingPath.Create();
        _exporter.Export(template.FilePath, new[] { row });
        return template;
    }

    private static Dictionary<string, object> Value(object people) => new() { ["people"] = people };

    private List<object?[]> Fill(string templatePath, object people, OpenXmlConfiguration? configuration = null)
    {
        using var path = AutoDeletingPath.Create();
        _templater.FillTemplate(path.FilePath, templatePath, Value(people), configuration: configuration);
        return ReadRows(path.FilePath);
    }

    // the cells of every row from column A on, an empty cell is null and a number is a double
    private List<object?[]> ReadRows(string path) => _importer.Query(path)
        .Cast<IDictionary<string, object?>>()
        .Select(row => row.Values.ToArray())
        .ToList();

    [Fact]
    public void MissingColumn_IsLeftEmptyAndTheOtherColumnsAreFilled()
    {
        using var template = CreateTemplate("{{people.Name}}", "{{people.Nickname}}", "{{people.Age}}");

        var rows = Fill(template.FilePath, PeopleTable());

        Assert.Equal(4, rows.Count);
        Assert.Equal(["H1", "H2", "H3"], rows[0]);
        Assert.Equal(["Jack", null, 25d], rows[1]);
        Assert.Equal(["Mike", null, 30d], rows[2]);
        Assert.Equal(["Lisa", null, 41d], rows[3]);
    }

    [Fact]
    public async Task MissingColumn_IsLeftEmptyAndTheOtherColumnsAreFilled_Async()
    {
        using var template = CreateTemplate("{{people.Name}}", "{{people.Nickname}}", "{{people.Age}}");
        using var path = AutoDeletingPath.Create();

        await _templater.FillTemplateAsync(path.FilePath, template.FilePath, Value(PeopleTable()));

        var rows = ReadRows(path.FilePath);
        Assert.Equal(4, rows.Count);
        Assert.Equal(["H1", "H2", "H3"], rows[0]);
        Assert.Equal(["Jack", null, 25d], rows[1]);
        Assert.Equal(["Mike", null, 30d], rows[2]);
        Assert.Equal(["Lisa", null, 41d], rows[3]);
    }

    [Fact]
    public void MissingColumn_InTheFirstCellOfTheRow_TheRowIsStillRepeatedForTheTable()
    {
        // the first placeholder of a row is where the table is picked up as the source of its rows
        using var template = CreateTemplate("{{people.Nickname}}", "{{people.Name}}", "{{people.Age}}");

        var rows = Fill(template.FilePath, PeopleTable());

        Assert.Equal(4, rows.Count);
        Assert.Equal([null, "Jack", 25d], rows[1]);
        Assert.Equal([null, "Mike", 30d], rows[2]);
        Assert.Equal([null, "Lisa", 41d], rows[3]);
    }

    [Fact]
    public void MissingColumn_NextToOtherPlaceholders_OnlyItsOwnPlaceholderIsEmptied()
    {
        using var template = CreateTemplate("{{people.Name}} ({{people.Nickname}})", "{{people.Nickname}}-{{people.Age}}", "{{people.Nickname}}{{people.Email}}", "{{people.Age}}");

        var rows = Fill(template.FilePath, PeopleTable());

        Assert.Equal(4, rows.Count);
        Assert.Equal(["Jack ()", "-25", null, 25d], rows[1]);
        Assert.Equal(["Mike ()", "-30", null, 30d], rows[2]);
        Assert.Equal(["Lisa ()", "-41", null, 41d], rows[3]);
    }

    [Fact]
    public void MissingColumn_BeforeAnotherValueInTheSameCell_TheOtherValueIsStillFilled()
    {
        // {{title}} comes after the missing column in its cell, so the placeholders after a missing one have to be looked at too
        using var template = CreateTemplate("{{people.Name}}", "{{people.Nickname}} {{title}}", "{{people.Nickname}}{{count}}");
        using var path = AutoDeletingPath.Create();
        var value = new Dictionary<string, object> { ["people"] = PeopleTable(), ["title"] = "T", ["count"] = 7 };

        _templater.FillTemplate(path.FilePath, template.FilePath, value);

        var rows = ReadRows(path.FilePath);
        Assert.Equal(4, rows.Count);
        Assert.Equal(["Jack", " T", "7"], rows[1]);
        Assert.Equal(["Mike", " T", "7"], rows[2]);
        Assert.Equal(["Lisa", " T", "7"], rows[3]);
    }

    [Fact]
    public void MissingColumn_InACellWithOtherText_TheTextIsKeptOnEveryRow()
    {
        using var template = CreateTemplate("{{people.Name}}", "nickname: {{people.Nickname}}", "{{people.Age}} ({{people.Nickname}})");

        var rows = Fill(template.FilePath, PeopleTable());

        Assert.Equal(4, rows.Count);
        Assert.Equal(["Jack", "nickname: ", "25 ()"], rows[1]);
        Assert.Equal(["Mike", "nickname: ", "30 ()"], rows[2]);
        Assert.Equal(["Lisa", "nickname: ", "41 ()"], rows[3]);
    }

    [Fact]
    public void MissingColumn_AsTheOnlyPlaceholderOfTheRow_GivesOneEmptyRowForEachTableRow()
    {
        using var template = CreateTemplate("{{people.Nickname}}");

        var rows = Fill(template.FilePath, PeopleTable());

        Assert.Equal(4, rows.Count);
        Assert.Equal(["H1"], rows[0]);
        Assert.Equal([null], rows[1]);
        Assert.Equal([null], rows[2]);
        Assert.Equal([null], rows[3]);
    }

    [Fact]
    public void MissingColumn_OfATableWithoutRows_LeavesOnlyTheHeaderRow()
    {
        using var template = CreateTemplate("{{people.Name}}", "{{people.Nickname}}", "{{people.Age}}");
        var table = PeopleTable();
        table.Rows.Clear();

        var rows = Fill(template.FilePath, table);

        Assert.Equal(["H1", "H2", "H3"], Assert.Single(rows));
    }

    [Fact]
    public void MissingColumn_IsLeftEmpty_AlsoWithoutIgnoreTemplateParameterMissing()
    {
        // IgnoreTemplateParameterMissing is about the keys of the value ("people"), a missing key throws when it is off.
        // A column that the table does not have is left empty with either setting, like a member that list items do not have.
        var configuration = new OpenXmlConfiguration { IgnoreTemplateParameterMissing = false };
        using var template = CreateTemplate("{{people.Name}}", "{{people.Nickname}}", "{{people.Age}}");

        var rows = Fill(template.FilePath, PeopleTable(), configuration);

        Assert.Equal(4, rows.Count);
        Assert.Equal(["Jack", null, 25d], rows[1]);
        Assert.Equal(["Mike", null, 30d], rows[2]);
        Assert.Equal(["Lisa", null, 41d], rows[3]);
    }

    [Fact]
    public void TableWithAllColumns_IsFilledAsBefore()
    {
        using var template = CreateTemplate("{{people.Name}}", "{{people.Age}}", "{{people.Name}} is {{people.Age}}");

        var rows = Fill(template.FilePath, PeopleTable());

        Assert.Equal(4, rows.Count);
        Assert.Equal(["H1", "H2", "H3"], rows[0]);
        Assert.Equal(["Jack", 25d, "Jack is 25"], rows[1]);
        Assert.Equal(["Mike", 30d, "Mike is 30"], rows[2]);
        Assert.Equal(["Lisa", 41d, "Lisa is 41"], rows[3]);
    }
}
