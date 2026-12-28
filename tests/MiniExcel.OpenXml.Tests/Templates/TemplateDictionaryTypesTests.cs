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

using System.Xml.Linq;
using ClosedXML.Excel;

namespace Apache.Luovell.OpenXml.Tests.Templates;

// https://github.com/apache/luovell/issues/1125
public class TemplateDictionaryTypesTests
{
    private const string Text = "inlineStr";
    private const string Boolean = "b";
    private const string? Number = null;

    private static readonly DateTime Date = new(2026, 12, 23, 8, 30, 0);
    private static readonly XNamespace Ns = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";

    private readonly OpenXmlTemplater _excelTemplater = MiniExcelV2.Templaters.GetOpenXmlTemplater();

    public enum Level { Low, High }
    public enum Color { Red, Green }

    public class Animal { public int Age { get; set; } }
    public class Dog : Animal;
    public class Cat : Animal;
    public class Plant { public string? Length { get; set; } }

    // The values of the column, the expected type of its cells, and the expected content of each cell
    private static readonly Dictionary<string, (object?[] Values, string? CellType, string[] Expected)> Cases = new()
    {
        ["number then text"] = ([18, "unknown"], Text, ["18", "unknown"]),
        ["text then number"] = (["unknown", 18], Text, ["unknown", "18"]),
        ["null then number"] = ([null, 18], Number, ["", "18"]),
        ["DBNull then number"] = ([DBNull.Value, 18], Number, ["", "18"]),
        ["null then text then number"] = ([null, "unknown", 18], Text, ["", "unknown", "18"]),
        ["number then null"] = ([18, null, 20], Number, ["18", "", "20"]),
        ["only nulls"] = ([null, null], null, ["", ""]),
        ["boolean then text"] = ([true, "unknown", false], Text, ["True", "unknown", "False"]),
        ["text then boolean"] = (["unknown", true], Text, ["unknown", "True"]),
        ["booleans"] = ([null, true, false], Boolean, ["", "1", "0"]),
        ["boolean then number"] = ([true, 18], Text, ["True", "18"]),
        ["number then date"] = ([18, Date], Text, ["18", "2026-12-23 08:30:00"]),
        ["date then number"] = ([Date, 18], Text, ["2026-12-23 08:30:00", "18"]),
        ["int then double"] = ([18, 1.5], Number, ["18", "1.5"]),
        ["double then int then decimal"] = ([1.5, 18, 2.25m], Number, ["1.5", "18", "2.25"]),
        ["byte then int"] = ([(byte)5, 18], Number, ["5", "18"]),
        ["number then double then text"] = ([18, 1.5, "unknown"], Text, ["18", "1.5", "unknown"]),
        ["number then text then number"] = ([18, "unknown", 20], Text, ["18", "unknown", "20"]),
        ["enum then text"] = ([Level.High, "unknown"], Text, ["High", "unknown"]),
        ["different enums"] = ([Level.High, Color.Green], Text, ["High", "Green"]),
        ["enum then number"] = ([Level.High, 18], Text, ["High", "18"])
    };

    public static TheoryData<string, bool> CaseNames()
    {
        var data = new TheoryData<string, bool>();
        foreach (var name in Cases.Keys)
        {
            data.Add(name, false);
            data.Add(name, true);
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(CaseNames))]
    public void ColumnTypeFitsAllValues(string caseName, bool firstDictionaryHasKey)
    {
        using var template = CreateTemplate("{{items.Value}}");
        using var filled = new MemoryStream();
        _excelTemplater.FillTemplate(filled, template, CreateInput(caseName, firstDictionaryHasKey));

        AssertColumn(filled, caseName, firstDictionaryHasKey);
    }

    [Theory]
    [MemberData(nameof(CaseNames))]
    public async Task ColumnTypeFitsAllValuesAsync(string caseName, bool firstDictionaryHasKey)
    {
        using var template = CreateTemplate("{{items.Value}}");
        using var filled = new MemoryStream();
        await _excelTemplater.FillTemplateAsync(filled, template, CreateInput(caseName, firstDictionaryHasKey));

        AssertColumn(filled, caseName, firstDictionaryHasKey);
    }

    [Fact]
    public void NestedMemberOfDifferentClasses()
    {
        // `Age` belongs to the common base class, so the column stays numeric.
        AssertNested("{{items.Value.Age}}", [new Dog { Age = 3 }, new Cat { Age = 5 }], Number, ["3", "5"]);

        // The classes have nothing in common, so the type of `Length` is not known.
        AssertNested("{{items.Value.Length}}", [new Dog { Age = 3 }, new Plant { Length = "10 cm" }], Text, ["", "10 cm"]);
        AssertNested("{{items.Value.Length}}", ["abc", new Plant { Length = "10 cm" }], Text, ["", "10 cm"]);
    }

    [Fact]
    public void HeaderWithMixedValues()
    {
        var items = new object[] { 18, Date, "unknown", true }.Select(value => new Dictionary<string, object?> { ["Value"] = value });
        using var template = CreateTemplate("Value: {{items.Value}}");
        using var filled = new MemoryStream();
        _excelTemplater.FillTemplate(filled, template, new Dictionary<string, object?> { ["items"] = items.ToList() });

        Assert.Equal(
            ["Value: 18", "Value: 2026-12-23 08:30:00", "Value: unknown", "Value: True"],
            ReadCells(filled).Select(cell => cell.Content));
    }

    private void AssertNested(string placeholder, object[] values, string? cellType, string[] expected)
    {
        var items = values.Select(value => new Dictionary<string, object?> { ["Value"] = value }).ToList();
        using var template = CreateTemplate(placeholder);
        using var filled = new MemoryStream();
        _excelTemplater.FillTemplate(filled, template, new Dictionary<string, object?> { ["items"] = items });

        var cells = ReadCells(filled);
        Assert.Equal(expected, cells.Select(cell => cell.Content));
        Assert.All(cells.Where(cell => cell.Content != ""), cell => Assert.Equal(cellType, cell.Type));
    }

    private static MemoryStream CreateTemplate(string placeholder)
    {
        var template = new MemoryStream();
        using var workbook = new XLWorkbook();
        workbook.AddWorksheet("Sheet1").Cell("A1").Value = placeholder;
        workbook.SaveAs(template);
        return template;
    }

    private static Dictionary<string, object?> CreateInput(string caseName, bool firstDictionaryHasKey)
    {
        var items = Cases[caseName].Values.Select(value => new Dictionary<string, object?> { ["Value"] = value }).ToList();
        if (!firstDictionaryHasKey)
            items.Insert(0, new Dictionary<string, object?> { ["Other"] = "x" });

        return new Dictionary<string, object?> { ["items"] = items };
    }

    private static void AssertColumn(MemoryStream filled, string caseName, bool firstDictionaryHasKey)
    {
        var (_, cellType, expected) = Cases[caseName];
        if (!firstDictionaryHasKey)
            expected = ["", .. expected];

        var cells = ReadCells(filled);
        Assert.Equal(expected, cells.Select(cell => cell.Content));
        Assert.All(cells.Where(cell => cell.Content != ""), cell => Assert.Equal(cellType, cell.Type));

        using var workbook = new XLWorkbook(filled);
        for (var i = 0; i < expected.Length; i++)
        {
            var value = workbook.Worksheet(1).Cell(i + 1, 1).Value;
            if (expected[i] == "")
                Assert.Equal("", value.ToString(CultureInfo.InvariantCulture));
            else if (cellType == Text)
                Assert.Equal(expected[i], value.GetText());
            else if (cellType == Boolean)
                Assert.Equal(expected[i] == "1", value.GetBoolean());
            else
                Assert.Equal(double.Parse(expected[i], CultureInfo.InvariantCulture), value.GetNumber());
        }
    }

    private static List<(string? Type, string Content)> ReadCells(MemoryStream filled)
    {
        filled.Position = 0;
        using var zip = new ZipArchive(filled, ZipArchiveMode.Read, leaveOpen: true);
        using var sheet = zip.GetEntry("xl/worksheets/sheet1.xml")!.Open();
        return XDocument.Load(sheet)
            .Descendants(Ns + "c")
            .Select(cell => ((string?)cell.Attribute("t"), cell.Value))
            .ToList();
    }
}
