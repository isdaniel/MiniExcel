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
    public void AProperty_IsFilledInEachPlaceholderThatNamesIt()
    {
        // Breaks if: only the first placeholder that names a property is filled, or the cells that name it again are left empty.
        using var template = NewTemplate(ws =>
        {
            ws.Cell("A1").Value = "{{items.Quantity}}";
            ws.Cell("B1").Value = "{{items.Quantity}}";
            ws.Cell("C1").Value = "{{items.Quantity}} and {{items.Quantity}}";
        });

        var items = Enumerable.Range(0, 5).Select(i => new { Quantity = i + 1 }).ToList();
        using var filled = new MemoryStream();
        _templater.FillTemplate(filled, template, new { items });

        filled.Seek(0, SeekOrigin.Begin);
        using var output = new XLWorkbook(filled);
        var sheet = output.Worksheet(1);
        Assert.Equal(1, sheet.Cell("A1").GetDouble());
        Assert.Equal(1, sheet.Cell("B1").GetDouble());
        Assert.Equal("1 and 1", sheet.Cell("C1").GetString());
        Assert.Equal(5, sheet.Cell("A5").GetDouble());
        Assert.Equal(5, sheet.Cell("B5").GetDouble());
        Assert.Equal("5 and 5", sheet.Cell("C5").GetString());
    }

    public class AddressOfAnItem
    {
        public string City { get; set; } = "";
        public string Zip { get; set; } = "";
    }

    public class ItemWithAnAddress
    {
        public string Name { get; set; } = "";
        public AddressOfAnItem Address { get; } = new();
    }

    // one object that is given for each item, with other values each time (as a reader that reuses its row does)
    private static IEnumerable<ItemWithAnAddress> ItemsThatAreOneObject(int count)
    {
        var item = new ItemWithAnAddress();
        for (var i = 1; i <= count; i++)
        {
            item.Name = "name" + i;
            item.Address.City = "city" + i;
            item.Address.Zip = "zip" + i;
            yield return item;
        }
    }

    [Fact]
    public void ValuesBelowAMember_AreReadAgainForEachItem_WhenTheItemsAreOneObject()
    {
        // Breaks if: the members of a value that are taken for the keys below a member (items.Address.City, items.Address.Zip) are kept from an
        // item for the next one: the object is the same and its members are not the same, so the next item gets the cells of the one before.
        using var template = NewTemplate(ws =>
        {
            ws.Cell("A1").Value = "{{items.Name}}";
            ws.Cell("B1").Value = "{{items.Address.City}}";
            ws.Cell("C1").Value = "{{items.Address.Zip}}";
        });

        using var filled = new MemoryStream();
        _templater.FillTemplate(filled, template, new { items = ItemsThatAreOneObject(4) });

        filled.Seek(0, SeekOrigin.Begin);
        using var output = new XLWorkbook(filled);
        var sheet = output.Worksheet(1);
        for (var i = 1; i <= 4; i++)
        {
            Assert.Equal("name" + i, sheet.Cell(i, 1).GetString());
            Assert.Equal("city" + i, sheet.Cell(i, 2).GetString());
            Assert.Equal("zip" + i, sheet.Cell(i, 3).GetString());
        }
    }
}
