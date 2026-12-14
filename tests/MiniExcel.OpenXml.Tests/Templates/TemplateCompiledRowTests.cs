using ClosedXML.Excel;

namespace MiniExcelLib.OpenXml.Tests.Templates;

/// <summary>
/// The row of a collection is compiled once, into the text that does not change and the placeholders that are replaced, and
/// each item is rendered from that. What a row of the template does not name is not asked of the item.
/// </summary>
public class TemplateCompiledRowTests
{
    private readonly OpenXmlTemplater _templater = MiniExcelV2.Templaters.GetOpenXmlTemplater();

    // a property that no placeholder names: it fails when it is asked for
    public class ItemWithAFailingProperty(string name)
    {
        public string Name { get; } = name;
        public string NotUsed => throw new InvalidOperationException("The template does not name this property.");
    }

    public class ItemThatCountsItsReads
    {
        private static int s_reads;

        public static int Reads => s_reads;

        public int Counted
        {
            get
            {
                Interlocked.Increment(ref s_reads);
                return 1;
            }
        }
    }

    public class ItemWithPublicFields(string name, int quantity)
    {
        public string Name = name;
        public int Quantity = quantity;
    }

    private static MemoryStream NewTemplate(Action<IXLWorksheet> build)
    {
        var template = new MemoryStream();
        using var wb = new XLWorkbook();
        build(wb.AddWorksheet("Sheet1"));
        wb.SaveAs(template);
        return template;
    }

    [Fact]
    public void PropertiesThatNoPlaceholderNames_AreNotRead()
    {
        // Breaks if: every property of an item is read for each item (as the text of a row used to be searched for the
        // placeholders of all of them), so that a property that is expensive or fails is read for a template that does not use it.
        using var template = NewTemplate(ws =>
        {
            ws.Cell("A1").Value = "Name";
            ws.Cell("A2").Value = "{{items.Name}}";
        });

        var items = new[] { new ItemWithAFailingProperty("one"), new ItemWithAFailingProperty("two"), new ItemWithAFailingProperty("three") };
        using var filled = new MemoryStream();
        _templater.FillTemplate(filled, template, new { items });

        filled.Seek(0, SeekOrigin.Begin);
        using var output = new XLWorkbook(filled);
        var sheet = output.Worksheet(1);
        Assert.Equal("one", sheet.Cell("A2").GetString());
        Assert.Equal("two", sheet.Cell("A3").GetString());
        Assert.Equal("three", sheet.Cell("A4").GetString());
    }

    [Fact]
    public void PublicFieldsOfTheItems_AreFilled()
    {
        // Breaks if: the members of an item are all read for each item as properties: a public field has no property, and
        // the type of the item fails to be filled (a NullReferenceException) even if the template names a property only.
        using var template = NewTemplate(ws =>
        {
            ws.Cell("A1").Value = "{{items.Name}}";
            ws.Cell("B1").Value = "{{items.Quantity}}";
        });

        var items = new[] { new ItemWithPublicFields("one", 1), new ItemWithPublicFields("two", 2) };
        using var filled = new MemoryStream();
        _templater.FillTemplate(filled, template, new { items });

        filled.Seek(0, SeekOrigin.Begin);
        using var output = new XLWorkbook(filled);
        var sheet = output.Worksheet(1);
        Assert.Equal("one", sheet.Cell("A1").GetString());
        Assert.Equal(1, sheet.Cell("B1").GetDouble());
        Assert.Equal("two", sheet.Cell("A2").GetString());
        Assert.Equal(2, sheet.Cell("B2").GetDouble());
    }

    [Fact]
    public void ConditionalBlockThatGoesFromOneCellToAnother_IsNotSupported()
    {
        // The lines of an @if block replace the block, so a block that has markup in it (it starts in a cell and ends in the next one)
        // would change the cells of the row. The text templating that this replaced filled it with whatever the lines held, and the
        // compiled rows say so instead.
        using var template = NewTemplate(ws =>
        {
            ws.Cell("A1").Value = "@if(score >= 90)\nexcellent";
            ws.Cell("B1").Value = "fail\n@endif";
            ws.Cell("C1").Value = "{{items.name}}";
        });

        var items = new[] { new { name = "Jack", score = 95 } };
        using var filled = new MemoryStream();
        Assert.Throws<NotSupportedException>(() => _templater.FillTemplate(filled, template, new { items }));
    }

    [Fact]
    public void AProperty_IsReadOncePerItem_WhenSeveralPlaceholdersNameIt()
    {
        // Breaks if: the value of a property is read again for each placeholder that names it (or for the header and the cell).
        using var template = NewTemplate(ws =>
        {
            ws.Cell("A1").Value = "{{items.Counted}}";
            ws.Cell("B1").Value = "{{items.Counted}}";
            ws.Cell("C1").Value = "{{items.Counted}} and {{items.Counted}}";
        });

        var items = Enumerable.Range(0, 5).Select(_ => new ItemThatCountsItsReads()).ToList();
        var before = ItemThatCountsItsReads.Reads;
        using var filled = new MemoryStream();
        _templater.FillTemplate(filled, template, new { items });

        Assert.Equal(5, ItemThatCountsItsReads.Reads - before);

        filled.Seek(0, SeekOrigin.Begin);
        using var output = new XLWorkbook(filled);
        var sheet = output.Worksheet(1);
        Assert.Equal(1, sheet.Cell("A5").GetDouble());
        Assert.Equal(1, sheet.Cell("B5").GetDouble());
        Assert.Equal("1 and 1", sheet.Cell("C5").GetString());
    }
}
