using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;

namespace Apache.Luovell.Tests.Word;

internal static class WordTemplate
{
    public static byte[] Create(params OpenXmlElement[] content)
    {
        using var stream = new MemoryStream();
        using (var document = WordprocessingDocument.Create(stream, WordprocessingDocumentType.Document))
        {
            var main = document.AddMainDocumentPart();
            main.Document = new Document(new Body(content));
        }
        return stream.ToArray();
    }

    public static Paragraph Paragraph(string text) => new(new Run(new Text(text)
    {
        Space = SpaceProcessingModeValues.Preserve
    }));

    public static async Task<byte[]> Render(byte[] template, object values, bool useAsync)
    {
        using var output = new MemoryStream();
        if (useAsync)
            await Apache.Luovell.MiniWord.SaveAsByTemplateAsync(output, template, values);
        else
            Apache.Luovell.MiniWord.SaveAsByTemplate(output, template, values);
        return output.ToArray();
    }
}
