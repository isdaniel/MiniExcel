using System.Xml.Linq;
using ClosedXML.Excel;
using MiniExcelLib.OpenXml.Tests.Utils;

namespace MiniExcelLib.OpenXml.Tests.Templates;

// https://github.com/apache/luovell/issues/1124
public class TemplateBlankCellTests
{
    private static readonly XNamespace Main = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
    private readonly OpenXmlTemplater _templater = MiniExcelV2.Templaters.GetOpenXmlTemplater();

    [Fact]
    public void NullScalarsLeaveStyledCellsBlank()
    {
        using var template = CreateTemplate("{{value}}", "{{other}}", "Name: {{value}}", "{{zero}}", "{{flag}}");
        using var filled = new MemoryStream();
        _templater.FillTemplate(filled, template, new { value = (string?)null, other = DBNull.Value, zero = 0, flag = false });

        using var workbook = new XLWorkbook(filled);
        AssertStyledBlanks(filled, workbook, "E1", "E2");
        var sheet = workbook.Worksheet(1);
        Assert.Equal("Name: ", sheet.Cell("E3").GetText());
        Assert.Equal(0, sheet.Cell("E4").GetDouble());
        Assert.False(sheet.Cell("E5").GetBoolean());
    }

    [Fact]
    public async Task CountIfSkipsDatabaseNullsInRepeatedRows()
    {
        using var table = new DataTable();
        table.Columns.Add("Name", typeof(string));
        table.Rows.Add(DBNull.Value);
        table.Rows.Add("Ada");
        table.Rows.Add(DBNull.Value);
        using var template = CreateTemplate("{{items.Name}}");
        using var filled = new MemoryStream();
        await _templater.FillTemplateAsync(filled, template, new { items = table });

        using var workbook = new XLWorkbook(filled);
        var sheet = workbook.Worksheet(1);
        Assert.Equal(1, sheet.Cell("A1").GetDouble());
        Assert.Equal("Ada", sheet.Cell("E2").GetText());
        AssertStyledBlanks(filled, workbook, "E1", "E3");
    }

    [Fact]
    public void NullItemsAndPropertiesLeaveOtherStringsIntact()
    {
        var items = new List<Dictionary<string, object?>?>
        {
            null,
            new() { ["Name"] = null },
            new() { ["Name"] = " " },
            new() { ["Name"] = "Grace" },
            new() { ["Name"] = "" }
        };
        using var template = CreateTemplate("{{items.Name}}");
        using var filled = new MemoryStream();
        _templater.FillTemplate(filled, template, new { items });

        using var workbook = new XLWorkbook(filled);
        AssertStyledBlanks(filled, workbook, "E1", "E2");
        var sheet = workbook.Worksheet(1);
        Assert.Equal(" ", sheet.Cell("E3").GetText());
        Assert.Equal("Grace", sheet.Cell("E4").GetText());
        Assert.Equal(XLDataType.Text, sheet.Cell("E5").DataType);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void CountIfSkipsNullParentOrPropertyInRepeatedRows(bool nullParent)
    {
        using var template = CreateTemplate("{{items.Person.Name}}");
        var items = new[] { new { Person = nullParent ? null : new { Name = (string?)null } } };
        using var filled = new MemoryStream();
        _templater.FillTemplate(filled, template, new { items });

        using var workbook = new XLWorkbook(filled);
        Assert.Equal(0, workbook.Worksheet(1).Cell("A1").GetDouble());
        AssertStyledBlanks(filled, workbook, "E1");
    }

    [Fact]
    public void NestedScalarsDistinguishNullsFromMissingMembers()
    {
        using var template = CreateTemplate("{{person.Name}}", "{{other.Name}}", "{{other.Missing}}", "Name: {{person.Name}}");
        using var filled = new MemoryStream();
        _templater.FillTemplate(filled, template, new { person = (object?)null, other = new { Name = (string?)null } });

        using var workbook = new XLWorkbook(filled);
        AssertStyledBlanks(filled, workbook, "E1", "E2");
        var sheet = workbook.Worksheet(1);
        Assert.Equal("{{other.Missing}}", sheet.Cell("E3").GetText());
        Assert.Equal("Name: {{person.Name}}", sheet.Cell("E4").GetText());
    }

    [Fact]
    public void ConditionalBranchCanSelectAWholeCellNull()
    {
        using var template = CreateTemplate("@if(score == 1)\n{{items.Name}}\n@else\nName: {{items.Name}}\n@endif");
        var items = new[] { new { score = 1, Name = (string?)null }, new { score = 2, Name = (string?)null } };
        using var filled = new MemoryStream();
        _templater.FillTemplate(filled, template, new { items });

        using var workbook = new XLWorkbook(filled);
        AssertStyledBlanks(filled, workbook, "E1");
        Assert.Equal("Name: ", workbook.Worksheet(1).Cell("E2").GetText());
    }

    [Fact]
    public void MissingMembersAndExplicitDottedKeysKeepTheirText()
    {
        using var template = CreateTemplate("{{items.Person.Name}}");
        var items = new Dictionary<string, object?>[]
        {
            new() { ["Person"] = new { Other = (string?)null } },
            new() { ["Per"] = null },
            new() { ["Person"] = null, ["Person.Name"] = "IT" },
            new() { ["Person"] = null, ["Person.Name"] = "" }
        };
        using var filled = new MemoryStream();
        _templater.FillTemplate(filled, template, new { items });

        using var workbook = new XLWorkbook(filled);
        var sheet = workbook.Worksheet(1);
        Assert.Equal("", sheet.Cell("E1").GetText());
        Assert.Equal("", sheet.Cell("E2").GetText());
        Assert.Equal("IT", sheet.Cell("E3").GetText());
        Assert.Equal("", sheet.Cell("E4").GetText());
    }

    private static MemoryStream CreateTemplate(params string[] values)
    {
        var template = new MemoryStream();
        using var workbook = new XLWorkbook();
        var sheet = workbook.AddWorksheet("Sheet1");
        sheet.Cell("A1").FormulaA1 = "COUNTIF(E:E,\"<>\")";
        for (var i = 0; i < values.Length; i++)
        {
            var cell = sheet.Cell(i + 1, 5);
            cell.Value = values[i];
            cell.Style.Font.Bold = true;
        }
        workbook.SaveAs(template);
        return template;
    }

    private static void AssertStyledBlanks(Stream filled, XLWorkbook workbook, params string[] references)
    {
        var cells = XDocument.Parse(SheetMarkupAssert.ReadSheetXml(filled)).Descendants(Main + "c")
            .ToDictionary(cell => (string)cell.Attribute("r")!);
        foreach (var reference in references)
        {
            var cell = cells[reference];
            Assert.True(workbook.Worksheet(1).Cell(reference).Style.Font.Bold);
            Assert.Null(cell.Attribute("t"));
            Assert.Null(cell.Element(Main + "is"));
            Assert.Null(cell.Element(Main + "v"));
        }
    }
}
