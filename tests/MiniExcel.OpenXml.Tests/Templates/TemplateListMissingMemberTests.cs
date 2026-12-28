using ClosedXML.Excel;

namespace MiniExcelLib.OpenXml.Tests.Templates;

public class TemplateListMissingMemberTests
{
    private readonly OpenXmlTemplater _templater = MiniExcelV2.Templaters.GetOpenXmlTemplater();

    private sealed record Person(string Name, string? Alias);

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task MissingMembersPreserveLiteralTextOnEveryRow(bool useDictionaries, bool useAsync)
    {
        object people = useDictionaries
            ? new List<Dictionary<string, object?>>
            {
                new() { ["Name"] = "Jack" },
                new() { ["Name"] = "Mike", ["Alias"] = "M" },
                new() { ["Name"] = "Lisa", ["Alias"] = null }
            }
            : new List<Person> { new("Jack", null), new("Mike", "M"), new("Lisa", null) };

        using var template = new MemoryStream();
        using (var workbook = new XLWorkbook())
        {
            var sheet = workbook.AddWorksheet("Sheet1");
            sheet.Cell("A1").Value = "Nickname: {{people.Nickname}}.";
            sheet.Cell("B1").Value = "{{people.Nickname}}{{people.Name}} ({{people.Email}})";
            sheet.Cell("C1").Value = "{{people.Email}}";
            sheet.Cell("D1").Value = "Alias: [{{people.Alias}}]";
            sheet.Cell("E1").Value = "First row only";
            sheet.Cell("F1").Value = "{{people.Nickname}}{{title}}{{people.Email}}";
            workbook.SaveAs(template);
        }

        using var filled = new MemoryStream();
        var values = new { people, title = "People" };
        var configuration = new OpenXmlConfiguration { IgnoreTemplateParameterMissing = false };
        if (useAsync)
            await _templater.FillTemplateAsync(filled, template, values, configuration: configuration);
        else
            _templater.FillTemplate(filled, template, values, configuration: configuration);

        filled.Position = 0;
        using var result = new XLWorkbook(filled);
        var rows = result.Worksheet(1).RowsUsed().Select(row => Enumerable.Range(1, 6)
            .Select(column => row.Cell(column).GetString()).ToArray()).ToArray();

        Assert.Collection(rows,
            row => Assert.Equal(["Nickname: .", "Jack ()", "", "Alias: []", "First row only", "People"], row),
            row => Assert.Equal(["Nickname: .", "Mike ()", "", "Alias: [M]", "", "People"], row),
            row => Assert.Equal(["Nickname: .", "Lisa ()", "", "Alias: []", "", "People"], row));
    }
}
