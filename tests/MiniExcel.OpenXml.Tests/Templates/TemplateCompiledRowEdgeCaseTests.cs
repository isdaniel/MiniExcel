using System.IO.Compression;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using ClosedXML.Excel;
using MiniExcelLib.OpenXml.Tests.Utils;
using MiniExcelLib.Tests.Common.Utils;

namespace MiniExcelLib.OpenXml.Tests.Templates;

/// <summary>
/// What the compiled rows of a collection do for the cases that the other tests do not reach: they are written as they were
/// written before the rows were compiled (the tests are green on the text templating they replace), so that a change of the
/// compiled form that moves one of them is seen.
/// </summary>
public class TemplateCompiledRowEdgeCaseTests
{
    private static readonly XNamespace Main = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
    private static readonly XNamespace Drawing = "http://schemas.openxmlformats.org/drawingml/2006/spreadsheetDrawing";

    private readonly OpenXmlTemplater _templater = MiniExcelV2.Templaters.GetOpenXmlTemplater();

    private static MemoryStream NewTemplate(Action<IXLWorksheet> build)
    {
        var template = new MemoryStream();
        using var wb = new XLWorkbook();
        build(wb.AddWorksheet("Sheet1"));
        wb.SaveAs(template);
        return template;
    }

    // a template written by ClosedXML (its worksheet uses the x: prefix) in which one cell is replaced by the given markup
    private static AutoDeletingPath NewTemplateWithCellMarkup(Action<IXLWorksheet> build, string cellReference, string cellMarkup)
    {
        using var xlsx = NewTemplate(build);
        var template = AutoDeletingPath.Create();
        File.WriteAllBytes(template.FilePath, xlsx.ToArray());

        var sheetXml = SheetMarkupAssert.ReadSheetXml(template.FilePath);
        var rewritten = Regex.Replace(sheetXml, $"<x:c r=\"{cellReference}\"[^>]*>.*?</x:c>", _ => cellMarkup);
        Assert.NotEqual(sheetXml, rewritten);
        SheetHelper.ReplaceFirstSheetXml(template.FilePath, rewritten);
        return template;
    }

    private MemoryStream Fill(Stream template, object value)
    {
        var filled = new MemoryStream();
        _templater.FillTemplate(filled, template, value);
        return filled;
    }

    private static Dictionary<string, string> ReadCellTexts(Stream xlsx)
    {
        var sheet = XDocument.Parse(SheetMarkupAssert.ReadSheetXml(xlsx));
        return sheet.Descendants(Main + "c").ToDictionary(
            c => c.Attribute("r")!.Value,
            c => string.Concat(c.Descendants().Where(e => e.Name == Main + "t" || e.Name == Main + "v").Select(e => e.Value)));
    }

    // the (column, row) of the cell that each picture is anchored at, 0-based
    private static List<(int Column, int Row)> ReadAnchors(Stream xlsx)
    {
        xlsx.Seek(0, SeekOrigin.Begin);
        using var zip = new ZipArchive(xlsx, ZipArchiveMode.Read, leaveOpen: true);
        using var drawing = zip.GetEntry("xl/drawings/drawing1.xml")!.Open();
        return XDocument.Load(drawing).Descendants(Drawing + "oneCellAnchor")
            .Select(a => (Column: (int)a.Element(Drawing + "from")!.Element(Drawing + "col")!, Row: (int)a.Element(Drawing + "from")!.Element(Drawing + "row")!))
            .OrderBy(a => a.Row)
            .ToList();
    }

    private static byte[] TestPng() => File.ReadAllBytes(PathHelper.GetFile("xlsx/Issue327/TestIssue327.png"));

    [Fact]
    public void CommentWhoseValueEndsWithADash_Throws()
    {
        // Breaks if: the text of a comment is only checked for "--": a value that ends with "-" makes "-->" of "--->", which is not
        // a comment that can be written. The comment of the other tests has a space before its end, so it does not see this.
        using var template = NewTemplateWithCellMarkup(ws => ws.Cell("A1").Value = "placeholder", "A1", """
            <x:c r="A1" t="inlineStr"><x:is><x:t>{{items.name}}</x:t></x:is></x:c><!--owner={{items.dept}}-->
            """);

        var items = new[] { new { name = "a", dept = "A-" } };
        using var source = File.OpenRead(template.FilePath);
        using var filled = new MemoryStream();
        Assert.Throws<System.Xml.XmlException>(() => _templater.FillTemplate(filled, source, new { items }));
    }

    [Fact]
    public void ObjectTypedProperty_IsFormattedForTheTypeOfItsValue()
    {
        // Breaks if: the value of a property that is declared as object is formatted as an object (its ToString, with the
        // culture of the thread) and not for the type that it has: a DateTime is written with the format of the engine.
        using var template = NewTemplate(ws =>
        {
            ws.Cell("A1").Value = "{{items.when}}";
            ws.Cell("B1").Value = "{{items.amount}}";
        });

        var items = new[] { new { when = (object)new DateTime(2024, 1, 2, 3, 4, 5), amount = (object)1234.5m } };
        using var filled = Fill(template, new { items });

        var cells = ReadCellTexts(filled);
        Assert.Equal("2024-01-02 03:04:05", cells["A1"]);
        Assert.Equal("1234.5", cells["B1"]);
    }

    [Fact]
    public void NullItem_KeepsTheEmptyValueOfANumericCell()
    {
        // Documents what is written for a null item: its placeholders are replaced by nothing and the empty values of its cells
        // are not removed (the value of an item that has no value for a placeholder is removed). Excel is not asked what it
        // makes of the empty <v> of a numeric cell; the compiled row does as the text templating did.
        using var template = NewTemplate(ws =>
        {
            ws.Cell("A1").Value = "{{items.n}}";
            ws.Cell("B1").Value = "{{items.name}}";
        });

        var items = new List<Dictionary<string, object?>?>
        {
            null,
            new() { ["n"] = 5, ["name"] = "a" },
            new() { ["n"] = null, ["name"] = "b" },
        };
        using var filled = Fill(template, new { items });

        var sheet = XDocument.Parse(SheetMarkupAssert.ReadSheetXml(filled));
        var values = sheet.Descendants(Main + "row")
            .ToDictionary(r => (string)r.Attribute("r")!, r => r.Elements(Main + "c").First().Elements(Main + "v").Select(v => v.Value).ToList());

        Assert.Equal([""], values["1"]);
        Assert.Equal(["5"], values["2"]);
        Assert.Empty(values["3"]);
    }

    [Fact]
    public void HeaderOfAnItemWithoutAValue_IsTheMarkerItself()
    {
        // Documents what is written for @header{{items.title}} when the item has no title: the marker stays, the placeholder is
        // replaced by nothing. The row is written because the other cell of it gives it a header of its own.
        using var template = NewTemplate(ws =>
        {
            ws.Cell("A1").Value = "@header{{items.title}}";
            ws.Cell("B1").Value = "{{items.code}}";
        });

        var items = new[]
        {
            new { title = (string?)null, code = "c1" },
            new { title = (string?)"t", code = "c2" },
        };
        using var filled = Fill(template, new { items });

        var cells = ReadCellTexts(filled);
        Assert.Equal("@header", cells["A1"]);
        Assert.Equal("c1", cells["B1"]);
        Assert.Equal("t", cells["A2"]);
        Assert.Equal("c2", cells["B2"]);
    }

    [Fact]
    public void ConditionalBlockWithoutAMatchingBranch_StaysAsItIs()
    {
        // Documents what is written when no branch of an @if holds: the text of the block stays in the cell, with its
        // placeholders replaced.
        using var template = NewTemplate(ws =>
        {
            ws.Cell("A1").Value = "@if(score >= 90)\nexcellent {{items.name}}\n@endif";
        });

        var items = new[] { new { name = "Jack", score = 10 } };
        using var filled = Fill(template, new { items });

        var text = ReadCellTexts(filled)["A1"];
        Assert.Contains("@if(score >= 90)", text);
        Assert.Contains("excellent Jack", text);
        Assert.Contains("@endif", text);
    }

    [Fact]
    public void CellTypeFromAPlaceholder_DecidesWhetherABlankValueIsKept()
    {
        // Breaks if: the type of a cell is read from the template and not from the tag that is rendered. The type here comes of a
        // placeholder, and a string keeps a value that is white space (it is only removed when it has nothing in it), another type does not.
        using var template = NewTemplateWithCellMarkup(ws => ws.Cell("A1").Value = "placeholder", "A1", """
            <x:c r="A1" t="{{items.kind}}"><x:v>{{items.text}}</x:v></x:c>
            """);

        var items = new[]
        {
            new { kind = "str", text = " " },
            new { kind = "n", text = " " },
            new { kind = "str", text = "" },
            new { kind = "n", text = "" },
            new { kind = "str", text = "x" },
        };
        using var source = File.OpenRead(template.FilePath);
        using var filled = Fill(source, new { items });

        var sheet = XDocument.Parse(SheetMarkupAssert.ReadSheetXml(filled), System.Xml.Linq.LoadOptions.PreserveWhitespace);
        var values = sheet.Descendants(Main + "row")
            .Select(r => r.Elements(Main + "c").First().Elements(Main + "v").Select(v => v.Value).ToList())
            .ToList();

        Assert.Equal(5, values.Count);
        Assert.Equal([" "], values[0]);
        Assert.Empty(values[1]);
        Assert.Empty(values[2]);
        Assert.Empty(values[3]);
        Assert.Equal(["x"], values[4]);
    }

    [Fact]
    public void HeaderOfAnObjectTypedProperty_IsFormattedAsItsDeclaredType()
    {
        // Breaks if: the value that a header is made of, and the one that @header puts in its cell, is formatted for the type of the
        // value like the other cells are: they are formatted for the type that the property is declared with (here an object, so
        // with the ToString of the value and the culture of the thread).
        using var template = NewTemplate(ws =>
        {
            ws.Cell("A1").Value = "@header{{items.when}}";
            ws.Cell("B1").Value = "{{items.when}}";
        });

        var when = new DateTime(2024, 1, 2, 3, 4, 5);
        var items = new[] { new { when = (object)when } };
        using var filled = Fill(template, new { items });

        var cells = ReadCellTexts(filled);
        Assert.Equal(when.ToString(), cells["A1"]);
        Assert.Equal("2024-01-02 03:04:05", cells["B1"]);
    }

    [Fact]
    public void ConditionalBlockThatSpansTwoCells_IsFilledAsBefore()
    {
        // Documents what is written when an @if starts in one cell and its @endif is in the next one: the lines of the block hold
        // markup, so it is not compiled and the text templating that it keeps is what fills it. The block stays as the author
        // typed it and the second item gets no row (as it did before the rows were compiled).
        using var template = NewTemplate(ws =>
        {
            ws.Cell("A1").Value = "@if(score >= 90)\nexcellent";
            ws.Cell("B1").Value = "fail\n@endif";
        });

        var items = new[] { new { name = "Jack", score = 95 }, new { name = "Neo", score = 10 } };
        using var filled = Fill(template, new { items });

        var cells = ReadCellTexts(filled);
        Assert.Equal("A1=@if(score >= 90)<LF>excellent|B1=fail<LF>@endif",
            string.Join("|", cells.OrderBy(c => c.Key, StringComparer.Ordinal).Select(c => c.Key + "=" + c.Value.Replace("\r", "<CR>").Replace("\n", "<LF>"))));
    }

    [Fact]
    public void CollectionImage_IsAnchoredAtTheColumnOfItsCell()
    {
        // Breaks if: the images of a collection are anchored at another column than the one of their cell (A, for instance).
        using var template = NewTemplate(ws =>
        {
            ws.Cell("A1").Value = "{{items.name}}";
            ws.Cell("C1").Value = "{{items.image}}";
        });

        var image = TestPng();
        var items = new[] { new { name = "a", image }, new { name = "b", image }, new { name = "c", image } };
        using var filled = Fill(template, new { items });

        Assert.Equal([(2, 0), (2, 1), (2, 2)], ReadAnchors(filled));
    }

    [Fact]
    public void ImageParameterInACollectionRow_IsAnchoredInTheFirstRow()
    {
        // Breaks if: the marker of an image that a parameter of the template puts in a row of a collection, which is text that
        // the template has, is not looked for in the cell: the image is lost. Only the first row has it: the cells of the other
        // rows are made without the values that are not placeholders (#771), as they were before the rows were compiled.
        using var template = NewTemplate(ws =>
        {
            ws.Cell("A1").Value = "{{items.name}}";
            ws.Cell("B1").Value = "{{logo}}";
        });

        var items = new[] { new { name = "a" }, new { name = "b" }, new { name = "c" } };
        using var filled = Fill(template, new Dictionary<string, object?> { ["items"] = items, ["logo"] = TestPng() });

        Assert.Equal([(1, 0)], ReadAnchors(filled));
    }
}
