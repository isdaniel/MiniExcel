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

using System.ComponentModel;
using System.Xml.Linq;
using ClosedXML.Excel;
using Apache.Luovell.Core.Exceptions;
using Apache.Luovell.Tests.Common.Utils;

namespace Apache.Luovell.OpenXml.Tests.DropDown;

/// <summary>
/// https://github.com/apache/luovell/issues/1349 : enum and bool columns can be exported as an Excel drop-down list (a list data validation).
/// </summary>
public class ColumnDropDownTests
{
    private static readonly XNamespace Ns = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";

    private readonly OpenXmlExporter _exporter = MiniExcelV2.Exporters.GetOpenXmlExporter();

    #region models

    // The enum of the issue: member names are the text shown in the drop-down
    public enum Status { 
        Unsatisfactory, 
        Satisfactory, 
        Good, 
        Excellent 
    }

    public enum Grade
    {
        [Description("Not passed")] Fail,
        [Description("Passed")] Pass,
        Excellent
    }

    // Declaration order differs from the order of the values
    public enum Priority { Low = 3, Medium = 1, High = 2 }

    public enum SpecialCharacters
    {
        [Description("A&B")] Ampersand,
        [Description("C<D")] LessThan,
        [Description("E\"F")] Quote,
    }

    public enum WithComma
    {
        [Description("one, two")] Combined,
        Other
    }

    private const string Chars10 = "0123456789";
    private const string Chars50 = Chars10 + Chars10 + Chars10 + Chars10 + Chars10;
    private const string Chars250 = Chars50 + Chars50 + Chars50 + Chars50 + Chars50;

    // "250 characters" + "," + "1234" = 255 characters, the limit of an inline list in Excel
    public enum AtTheLimit
    {
        [Description(Chars250)] First,
        [Description("1234")] Second
    }

    public enum OverTheLimit
    {
        [Description(Chars250)] First,
        [Description("12345")] Second
    }

    // A member with an empty text would be an empty item of the list, and Excel rejects the empty cell of that member against its own list
    public enum WithEmptyText
    {
        Active,
        [Description("")] Blank,
        Other
    }

    public enum WithBlankText
    {
        Active,
        [Description("   ")] Blank
    }

    // Excel does not match the exported cell of such a member (the cell holds "trail ") against its own list
    public enum WithTrailingSpace
    {
        Active,
        [Description("trail ")] Padded
    }

    // Excel keeps a leading space, but a picked item may come back without it, so it is rejected as well
    public enum WithLeadingSpace
    {
        Active,
        [Description(" lead")] Padded
    }

    // The reader maps the text "Done" back to the first member that has it, which is Pending
    public enum WithTextOfAnotherMember
    {
        [Description("Done")] Pending,
        Done
    }

    public enum WithSameDescription
    {
        [Description("Other")] First,
        [Description("Other")] Second
    }

    // Members that share a value are one choice, whatever their names or texts
    public enum WithAliases
    {
        First = 1,
        Alias = 1,
        Second = 2
    }

    public enum WithAliasesOfTheSameText
    {
        [Description("Same")] First = 1,
        [Description("Same")] Alias = 1,
        Second = 2
    }

    public class DropDownRow<T>
    {
        [MiniExcelColumn(DropDown = true)]
        public T? Value { get; set; }
    }

    public class NoDropDownRow<T>
    {
        public T? Value { get; set; }
    }

    public class ReviewRow
    {
        public string Name { get; set; } = "";

        [MiniExcelColumn(DropDown = true)]
        public Status Result { get; set; }
    }

    public class GradeRow
    {
        public string Name { get; set; } = "";

        [MiniExcelColumn(DropDown = true)]
        public Grade Result { get; set; }
    }

    public class PriorityRow
    {
        [MiniExcelColumn(DropDown = true)]
        public Priority Priority { get; set; }
    }

    public class NullableRow
    {
        [MiniExcelColumn(DropDown = true)]
        public Status? Optional { get; set; }

        [MiniExcelColumn(DropDown = true)]
        public Status Required { get; set; }
    }

    public class BoolRow
    {
        [MiniExcelColumn(DropDown = true)]
        public bool Active { get; set; }

        [MiniExcelColumn(DropDown = true)]
        public bool? Verified { get; set; }
    }

    public class GapRow
    {
        [MiniExcelColumn(Index = 0)]
        public string Name { get; set; } = "";

        [MiniExcelColumn(Index = 2, DropDown = true)]
        public Status Result { get; set; }

        [MiniExcelColumn(Index = 4, DropDown = true)]
        public bool Active { get; set; }
    }

    public class PlainRow
    {
        public string Name { get; set; } = "";
        public Status Result { get; set; }
        public bool Active { get; set; }
    }

    public class SpecialCharactersRow
    {
        [MiniExcelColumn(DropDown = true)]
        public SpecialCharacters Value { get; set; }
    }

    public class WithCommaRow
    {
        [MiniExcelColumn(DropDown = true)]
        public WithComma Value { get; set; }
    }

    public class AtTheLimitRow
    {
        [MiniExcelColumn(DropDown = true)]
        public AtTheLimit Value { get; set; }
    }

    public class OverTheLimitRow
    {
        [MiniExcelColumn(DropDown = true)]
        public OverTheLimit Value { get; set; }
    }

    public class NotAnEnumRow
    {
        [MiniExcelColumn(DropDown = true)]
        public string Text { get; set; } = "";
    }

    // A cell can hold a combination of the members, which a single-choice list cannot offer
    [Flags]
    public enum Permissions
    {
        None = 0,
        Read = 1,
        Write = 2,
        Execute = 4
    }

    public class PermissionsRow
    {
        [MiniExcelColumn(DropDown = true)]
        public Permissions Access { get; set; }
    }

    private static List<ReviewRow> Rows(int count) =>
    [
        .. Enumerable
            .Range(0, count)
            .Select(i => new ReviewRow { Name = $"name{i}", Result = (Status)(i % 4) })
    ];

    private static IEnumerable<ReviewRow> StreamedRows(int count)
    {
        // Not an ICollection, so the writer cannot know the number of rows in advance
        for (var i = 0; i < count; i++)
            yield return new ReviewRow { Name = $"name{i}", Result = (Status)(i % 4) };
    }

    #endregion

    #region helpers

    private static XElement ReadSheet(string path)
    {
        using var archive = ZipFile.OpenRead(path);
        using var stream = archive.GetEntry("xl/worksheets/sheet1.xml")!.Open();
        return XDocument.Load(stream).Root!;
    }

    private static List<XElement> Validations(string path) => ReadSheet(path)
        .Element(Ns + "dataValidations")?
        .Elements(Ns + "dataValidation")
        .ToList() ?? [];

    private static string Formula(XElement validation) => validation.Element(Ns + "formula1")!.Value;

    private static string Attr(XElement element, string name) => element.Attribute(name)!.Value;

    #endregion

    [Fact]
    public void EnumColumn_IsExportedWithAListValidationOverTheDataRows()
    {
        using var file = AutoDeletingPath.Create();

        _exporter.Export(file.FilePath, Rows(3));

        var validation = Assert.Single(Validations(file.FilePath));
        Assert.Equal("list", Attr(validation, "type"));
        Assert.Equal("B2:B4", Attr(validation, "sqref"));
        Assert.Equal("1", Attr(validation, "showErrorMessage"));
        Assert.Equal("\"Unsatisfactory,Satisfactory,Good,Excellent\"", Formula(validation));

        // An independent reader sees the same list
        using var workbook = new XLWorkbook(file.FilePath);
        var read = Assert.Single(workbook.Worksheet(1).DataValidations);
        Assert.Equal(XLAllowedValues.List, read.AllowedValues);
        Assert.Equal("B2:B4", Assert.Single(read.Ranges).RangeAddress.ToStringRelative());
        Assert.Equal("\"Unsatisfactory,Satisfactory,Good,Excellent\"", read.MinValue);
    }

    [Fact]
    public async Task EnumColumn_IsExportedWithAListValidationOverTheDataRows_Async()
    {
        using var file = AutoDeletingPath.Create();

        await _exporter.ExportAsync(file.FilePath, Rows(3));

        var validation = Assert.Single(Validations(file.FilePath));
        Assert.Equal("B2:B4", Attr(validation, "sqref"));
        Assert.Equal("\"Unsatisfactory,Satisfactory,Good,Excellent\"", Formula(validation));
    }

    [Fact]
    public void EnumColumn_ListUsesTheDescriptionLikeTheCellsDo()
    {
        using var file = AutoDeletingPath.Create();
        var rows = new List<GradeRow>
        {
            new() { Name = "a", Result = Grade.Fail },
            new() { Name = "b", Result = Grade.Pass },
            new() { Name = "c", Result = Grade.Excellent },
        };

        _exporter.Export(file.FilePath, rows);

        var items = Formula(Assert.Single(Validations(file.FilePath))).Trim('"').Split(',');
        Assert.Equal(["Not passed", "Passed", "Excellent"], items);

        using var workbook = new XLWorkbook(file.FilePath);
        var sheet = workbook.Worksheet(1);
        string[] addresses = ["B2", "B3", "B4"];
        Assert.All(addresses, address => Assert.Contains(sheet.Cell(address).GetString(), items));
    }

    [Fact]
    public void EnumColumn_ListFollowsTheDeclarationOrderNotTheValueOrder()
    {
        using var file = AutoDeletingPath.Create();

        _exporter.Export(file.FilePath, new[] { new PriorityRow { Priority = Priority.Low } });

        Assert.Equal("\"Low,Medium,High\"", Formula(Assert.Single(Validations(file.FilePath))));
    }

    [Fact]
    public void NullableAndRequiredColumns_DifferInAllowBlank()
    {
        using var file = AutoDeletingPath.Create();

        _exporter.Export(file.FilePath, new[] { new NullableRow { Optional = Status.Good, Required = Status.Excellent } });

        var validations = Validations(file.FilePath);
        Assert.Equal(2, validations.Count);
        Assert.Equal("1", Attr(validations.Single(v => Attr(v, "sqref") == "A2:A2"), "allowBlank"));
        Assert.Equal("0", Attr(validations.Single(v => Attr(v, "sqref") == "B2:B2"), "allowBlank"));
    }

    [Fact]
    public void BoolColumn_IsExportedWithATrueFalseList()
    {
        using var file = AutoDeletingPath.Create();

        _exporter.Export(file.FilePath, new[]
        {
            new BoolRow { Active = true, Verified = null },
            new BoolRow { Active = false, Verified = true },
        });

        var validations = Validations(file.FilePath);
        Assert.Equal(2, validations.Count);

        var active = validations.Single(v => Attr(v, "sqref") == "A2:A3");
        Assert.Equal("list", Attr(active, "type"));
        Assert.Equal("\"TRUE,FALSE\"", Formula(active));
        Assert.Equal("0", Attr(active, "allowBlank"));

        var verified = validations.Single(v => Attr(v, "sqref") == "B2:B3");
        Assert.Equal("\"TRUE,FALSE\"", Formula(verified));
        Assert.Equal("1", Attr(verified, "allowBlank"));
    }

    [Theory]
    [InlineData(true, new[] { "sheetData", "autoFilter", "dataValidations", "drawing" })]
    [InlineData(false, new[] { "sheetData", "dataValidations", "drawing" })]
    public void Validations_AreWrittenAtTheirPlaceInTheWorksheet(bool autoFilter, string[] expectedOrder)
    {
        using var file = AutoDeletingPath.Create();

        _exporter.Export(file.FilePath, Rows(2), configuration: new OpenXmlConfiguration { AutoFilter = autoFilter });

        var order = ReadSheet(file.FilePath).Elements().Select(e => e.Name.LocalName).Where(expectedOrder.Contains);
        Assert.Equal(expectedOrder, order);
    }

    [Fact]
    public void Validations_StartAtTheFirstRowWhenTheHeaderIsNotPrinted()
    {
        using var file = AutoDeletingPath.Create();

        _exporter.Export(file.FilePath, Rows(3), printHeader: false);

        Assert.Equal("B1:B3", Attr(Assert.Single(Validations(file.FilePath)), "sqref"));
    }

    [Fact]
    public void Validations_FollowTheColumnsOfTheCellsWhenIndexesLeaveGaps()
    {
        using var file = AutoDeletingPath.Create();
        var rows = new List<GapRow>
        {
            new() { Name = "a", Result = Status.Satisfactory, Active = true },
            new() { Name = "b", Result = Status.Good, Active = false },
        };

        _exporter.Export(file.FilePath, rows);

        var validations = Validations(file.FilePath);
        Assert.Equal(["C2:C3", "E2:E3"], validations.Select(v => Attr(v, "sqref")).Order());

        using var workbook = new XLWorkbook(file.FilePath);
        var sheet = workbook.Worksheet(1);
        Assert.Equal("Satisfactory", sheet.Cell("C2").GetString());
        Assert.Equal("Good", sheet.Cell("C3").GetString());
        Assert.True(sheet.Cell("E2").GetBoolean());
    }

    [Fact]
    public void Validations_CoverAllRowsOfAnEnumerableWithoutAKnownCount()
    {
        using var file = AutoDeletingPath.Create();

        _exporter.Export(file.FilePath, StreamedRows(5));

        Assert.Equal("B2:B6", Attr(Assert.Single(Validations(file.FilePath)), "sqref"));
    }

    [Fact]
    public void NoValidation_IsWrittenWithoutDataRows()
    {
        using var file = AutoDeletingPath.Create();

        _exporter.Export(file.FilePath, new List<ReviewRow>());

        Assert.Null(ReadSheet(file.FilePath).Element(Ns + "dataValidations"));
    }

    [Fact]
    public void NoValidation_IsWrittenUnlessTheColumnOptsIn()
    {
        using var file = AutoDeletingPath.Create();

        _exporter.Export(file.FilePath, new[] { new PlainRow { Name = "a", Result = Status.Satisfactory, Active = true } });

        Assert.Null(ReadSheet(file.FilePath).Element(Ns + "dataValidations"));
    }

    [Fact]
    public void ItemsWithSpecialCharacters_AreEscaped()
    {
        using var file = AutoDeletingPath.Create();

        _exporter.Export(file.FilePath, new[] { new SpecialCharactersRow { Value = SpecialCharacters.Quote } });

        // A quote inside an inline list is doubled, the XML escaping is undone by the parser
        Assert.Equal("\"A&B,C<D,E\"\"F\"", Formula(Assert.Single(Validations(file.FilePath))));

        using var workbook = new XLWorkbook(file.FilePath);
        Assert.Equal(XLAllowedValues.List, Assert.Single(workbook.Worksheet(1).DataValidations).AllowedValues);
    }

    [Fact]
    public void DynamicExcelColumn_CanEnableTheDropDown()
    {
        using var file = AutoDeletingPath.Create();
        var configuration = new OpenXmlConfiguration
        {
            DynamicColumns = [new DynamicExcelColumn(nameof(PlainRow.Result)) { DropDown = true }]
        };

        _exporter.Export(file.FilePath, new[] { new PlainRow { Name = "a", Result = Status.Satisfactory, Active = true } }, configuration: configuration);

        var validation = Assert.Single(Validations(file.FilePath));
        Assert.Equal("B2:B2", Attr(validation, "sqref"));
        Assert.Equal("\"Unsatisfactory,Satisfactory,Good,Excellent\"", Formula(validation));
    }

    [Fact]
    public void ListAtTheInlineLimit_IsAccepted()
    {
        using var file = AutoDeletingPath.Create();

        _exporter.Export(file.FilePath, new[] { new AtTheLimitRow { Value = AtTheLimit.First } });

        Assert.Equal(255, Formula(Assert.Single(Validations(file.FilePath))).Trim('"').Length);
    }

    [Fact]
    public void ListOverTheInlineLimit_IsRejected()
    {
        using var file = AutoDeletingPath.Create();

        var ex = Assert.Throws<InvalidMappingException>(() => _exporter.Export(file.FilePath, new[] { new OverTheLimitRow { Value = OverTheLimit.First } }));

        Assert.Equal(nameof(OverTheLimitRow.Value), ex.InvalidProperty?.Name);
    }

    [Fact]
    public void ItemWithAComma_IsRejected()
    {
        using var file = AutoDeletingPath.Create();

        var ex = Assert.Throws<InvalidMappingException>(() => _exporter.Export(file.FilePath, new[] { new WithCommaRow { Value = WithComma.Other } }));

        Assert.Equal(nameof(WithCommaRow.Value), ex.InvalidProperty?.Name);
    }

    [Fact]
    public void MemberWithAnEmptyDescription_IsRejectedEvenWhenNoRowUsesIt()
    {
        using var file = AutoDeletingPath.Create();
        var rows = new[] { new DropDownRow<WithEmptyText> { Value = WithEmptyText.Active } };

        var ex = Assert.Throws<InvalidMappingException>(() => _exporter.Export(file.FilePath, rows));

        Assert.Equal(nameof(DropDownRow<WithEmptyText>.Value), ex.InvalidProperty?.Name);
        Assert.Contains(nameof(WithEmptyText.Blank), ex.Message);
    }

    [Fact]
    public void MemberWithABlankDescription_IsRejected()
    {
        using var file = AutoDeletingPath.Create();
        var rows = new[] { new DropDownRow<WithBlankText> { Value = WithBlankText.Active } };

        var ex = Assert.Throws<InvalidMappingException>(() => _exporter.Export(file.FilePath, rows));

        Assert.Contains(nameof(WithBlankText.Blank), ex.Message);
    }

    [Fact]
    public void MemberWithATrailingSpaceInItsDescription_IsRejected()
    {
        using var file = AutoDeletingPath.Create();
        var rows = new[] { new DropDownRow<WithTrailingSpace> { Value = WithTrailingSpace.Active } };

        var ex = Assert.Throws<InvalidMappingException>(() => _exporter.Export(file.FilePath, rows));

        Assert.Equal(nameof(DropDownRow<WithTrailingSpace>.Value), ex.InvalidProperty?.Name);
        Assert.Contains(nameof(WithTrailingSpace.Padded), ex.Message);
    }

    [Fact]
    public void MemberWithALeadingSpaceInItsDescription_IsRejected()
    {
        using var file = AutoDeletingPath.Create();
        var rows = new[] { new DropDownRow<WithLeadingSpace> { Value = WithLeadingSpace.Active } };

        var ex = Assert.Throws<InvalidMappingException>(() => _exporter.Export(file.FilePath, rows));

        Assert.Contains(nameof(WithLeadingSpace.Padded), ex.Message);
    }

    [Fact]
    public void MemberWithTheTextOfAnotherMember_IsRejectedBecauseThePickedItemWouldReadBackAsTheFirst()
    {
        using var file = AutoDeletingPath.Create();
        var rows = new[] { new DropDownRow<WithTextOfAnotherMember> { Value = WithTextOfAnotherMember.Done } };

        var ex = Assert.Throws<InvalidMappingException>(() => _exporter.Export(file.FilePath, rows));

        Assert.Equal(nameof(DropDownRow<WithTextOfAnotherMember>.Value), ex.InvalidProperty?.Name);
        Assert.Contains(nameof(WithTextOfAnotherMember.Pending), ex.Message);
        Assert.Contains(nameof(WithTextOfAnotherMember.Done), ex.Message);
    }

    [Fact]
    public void MembersWithTheSameDescriptionAndDifferentValues_AreRejected()
    {
        using var file = AutoDeletingPath.Create();
        var rows = new[] { new DropDownRow<WithSameDescription> { Value = WithSameDescription.First } };

        var ex = Assert.Throws<InvalidMappingException>(() => _exporter.Export(file.FilePath, rows));

        Assert.Contains("\"Other\"", ex.Message);
    }

    [Fact]
    public void MembersThatShareAValue_AreOneChoiceAndStayOnTheList()
    {
        using var file = AutoDeletingPath.Create();

        _exporter.Export(file.FilePath, new[] { new DropDownRow<WithAliases> { Value = WithAliases.Second } });

        // Picking an alias reads back as the same value, so every name stays available
        Assert.Equal("\"First,Alias,Second\"", Formula(Assert.Single(Validations(file.FilePath))));
    }

    [Fact]
    public void MembersThatShareAValueAndATextAreOfferedOnce()
    {
        using var file = AutoDeletingPath.Create();

        _exporter.Export(file.FilePath, new[] { new DropDownRow<WithAliasesOfTheSameText> { Value = WithAliasesOfTheSameText.Second } });

        Assert.Equal("\"Same,Second\"", Formula(Assert.Single(Validations(file.FilePath))));
    }

    [Fact]
    public void EnumsThatWouldBeRejected_AreExportedAsBeforeWhenTheColumnDoesNotOptIn()
    {
        using var file = AutoDeletingPath.Create();
        var path = file.FilePath;

        _exporter.Export(path, new[] { new NoDropDownRow<WithEmptyText> { Value = WithEmptyText.Active } });
        Assert.Empty(Validations(path));

        _exporter.Export(path, new[] { new NoDropDownRow<WithTextOfAnotherMember> { Value = WithTextOfAnotherMember.Done } }, overwriteFile: true);
        Assert.Empty(Validations(path));
    }

    [Fact]
    public void FlagsEnum_IsRejectedBecauseACombinationCannotBeChosenFromTheList()
    {
        using var file = AutoDeletingPath.Create();
        var rows = new[] { new PermissionsRow { Access = Permissions.Read | Permissions.Write } };

        var ex = Assert.Throws<InvalidMappingException>(() => _exporter.Export(file.FilePath, rows));

        Assert.Equal(nameof(PermissionsRow.Access), ex.InvalidProperty?.Name);
    }

    [Fact]
    public void ColumnWithACustomFormatter_IsRejectedBecauseTheCellsWouldNotMatchTheList()
    {
        using var file = AutoDeletingPath.Create();
        var configuration = new OpenXmlConfiguration
        {
            DynamicColumns =
            [
                new DynamicExcelColumn(nameof(PlainRow.Active))
                {
                    DropDown = true,
                    CustomFormatter = value => value is true ? "Yes" : "No"
                }
            ]
        };

        var ex = Assert.Throws<InvalidMappingException>(() => _exporter.Export(file.FilePath, new[] { new PlainRow { Active = true } }, configuration: configuration));

        Assert.Equal(nameof(PlainRow.Active), ex.InvalidProperty?.Name);
        Assert.Contains("CustomFormatter", ex.Message);
    }

    [Fact]
    public void ColumnWithACustomFormatter_IsExportedAsBeforeWhenItDoesNotOptIn()
    {
        using var file = AutoDeletingPath.Create();
        var configuration = new OpenXmlConfiguration
        {
            DynamicColumns = [new DynamicExcelColumn(nameof(PlainRow.Active)) { CustomFormatter = value => value is true ? "Yes" : "No" }]
        };

        _exporter.Export(file.FilePath, new[] { new PlainRow { Name = "a", Active = true } }, configuration: configuration);

        Assert.Null(ReadSheet(file.FilePath).Element(Ns + "dataValidations"));
        using var workbook = new XLWorkbook(file.FilePath);
        Assert.Equal("Yes", workbook.Worksheet(1).Cell("C2").GetString());
    }

    [Fact]
    public void ColumnThatIsNeitherEnumNorBool_IsIgnoredEvenWithACustomFormatter()
    {
        using var file = AutoDeletingPath.Create();
        var configuration = new OpenXmlConfiguration
        {
            DynamicColumns = [new DynamicExcelColumn(nameof(PlainRow.Name)) { DropDown = true, CustomFormatter = value => $"{value}!" }]
        };

        _exporter.Export(file.FilePath, new[] { new PlainRow { Name = "a" } }, configuration: configuration);

        Assert.Null(ReadSheet(file.FilePath).Element(Ns + "dataValidations"));
    }

    [Fact]
    public void DynamicExcelColumn_ReplacesTheAttributeOfTheSameProperty()
    {
        using var file = AutoDeletingPath.Create();
        var configuration = new OpenXmlConfiguration
        {
            // DropDown is set by the attribute of ReviewRow.Result, but this column replaces the attribute as a whole
            DynamicColumns = [new DynamicExcelColumn(nameof(ReviewRow.Result)) { Width = 30 }]
        };

        _exporter.Export(file.FilePath, Rows(2), configuration: configuration);

        Assert.Null(ReadSheet(file.FilePath).Element(Ns + "dataValidations"));
    }

    [Fact]
    public void ColumnThatIsNeitherEnumNorBool_IsIgnored()
    {
        using var file = AutoDeletingPath.Create();

        _exporter.Export(file.FilePath, new[] { new NotAnEnumRow { Text = "a" } });

        Assert.Null(ReadSheet(file.FilePath).Element(Ns + "dataValidations"));
    }

    [Fact]
    public void DictionaryColumn_IsIgnoredBecauseItsTypeIsNotKnown()
    {
        using var file = AutoDeletingPath.Create();
        var configuration = new OpenXmlConfiguration
        {
            DynamicColumns = [new DynamicExcelColumn("Result") { DropDown = true }]
        };
        var rows = new[] { new Dictionary<string, object?> { ["Result"] = Status.Satisfactory } };

        _exporter.Export(file.FilePath, rows, configuration: configuration);

        Assert.Null(ReadSheet(file.FilePath).Element(Ns + "dataValidations"));
    }

    [Fact]
    public void DataTableColumn_IsIgnoredBecauseItsTypeIsNotKnown()
    {
        using var file = AutoDeletingPath.Create();
        var configuration = new OpenXmlConfiguration
        {
            DynamicColumns = [new DynamicExcelColumn("Result") { DropDown = true }]
        };
        using var table = new DataTable();
        table.Columns.Add("Result", typeof(Status));
        table.Rows.Add(Status.Satisfactory);

        _exporter.Export(file.FilePath, table, configuration: configuration);

        Assert.Null(ReadSheet(file.FilePath).Element(Ns + "dataValidations"));
    }

    [Fact]
    public void DataReaderColumn_IsIgnoredBecauseItsTypeIsNotKnown()
    {
        using var file = AutoDeletingPath.Create();
        var configuration = new OpenXmlConfiguration
        {
            DynamicColumns = [new DynamicExcelColumn("Result") { DropDown = true }]
        };
        using var table = new DataTable();
        table.Columns.Add("Result", typeof(Status));
        table.Rows.Add(Status.Satisfactory);
        using var reader = table.CreateDataReader();

        _exporter.Export(file.FilePath, reader, configuration: configuration);

        Assert.Null(ReadSheet(file.FilePath).Element(Ns + "dataValidations"));
    }
}
