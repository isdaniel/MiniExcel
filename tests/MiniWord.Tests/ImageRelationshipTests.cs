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

using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;
using Apache.Luovell;
using Apache.Luovell.Common.Enums;
using Xunit;
using A = DocumentFormat.OpenXml.Drawing;

namespace Apache.Luovell.Tests.Word;

public class ImageRelationshipTests
{
    private static readonly byte[] Png = Convert.FromBase64String(
        "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAwMCAO+ip1sAAAAASUVORK5CYII=");

    public static IEnumerable<object[]> ImageCases()
    {
        foreach (var location in new[] { "body", "header", "footer" })
        foreach (var collection in new[] { false, true })
        foreach (var table in new[] { false, true })
        foreach (var anchor in new[] { false, true })
        foreach (var useAsync in new[] { false, true })
            yield return new object[] { location, collection, table, anchor, useAsync };
    }

    [Theory]
    [MemberData(nameof(ImageCases))]
    public async Task ImagesBelongToThePartThatReferencesThem(
        string location, bool collection, bool table, bool anchor, bool useAsync)
    {
        MiniWordPicture Picture() => new(Png, Extension.Png)
        {
            WrappingType = anchor ? MiniWordPictureWrappingType.Anchor : MiniWordPictureWrappingType.Inline
        };
        object value = collection ? new[] { Picture(), Picture() } : Picture();
        var template = CreateTemplate(location, table ? "{{Items.Picture}}" : "{{Picture}}", table);
        object data = table
            ? new { Items = new[] { new { Picture = value }, new { Picture = value } } }
            : new Dictionary<string, object> { ["Picture"] = value };
        var bytes = await WordTemplate.Render(template, data, useAsync);
        using var stream = new MemoryStream(bytes);
        using var document = WordprocessingDocument.Open(stream, false);
        var main = document.MainDocumentPart!;
        OpenXmlPart owner = location switch
        {
            "header" => main.HeaderParts.Single(),
            "footer" => main.FooterParts.Single(),
            _ => main
        };
        OpenXmlElement root = owner switch
        {
            HeaderPart header => header.Header,
            FooterPart footer => footer.Footer,
            _ => main.Document
        };
        var expected = (collection ? 2 : 1) * (table ? 2 : 1);
        var images = root.Descendants<A.Blip>().ToArray();
        Assert.Equal(expected, images.Length);
        Assert.Equal(expected, owner.Parts.Count(p => p.OpenXmlPart is ImagePart));
        foreach (var blip in images)
        {
            var image = Assert.IsType<ImagePart>(owner.GetPartById(blip.Embed!.Value!));
            using var imageStream = image.GetStream();
            using var copy = new MemoryStream();
            imageStream.CopyTo(copy);
            Assert.Equal(Png, copy.ToArray());
        }
        if (location != "body")
            Assert.Empty(main.ImageParts);
    }

    [Theory]
    [InlineData("body", false)]
    [InlineData("body", true)]
    [InlineData("header", false)]
    [InlineData("header", true)]
    [InlineData("footer", false)]
    [InlineData("footer", true)]
    public async Task ForeachImagesKeepTheirOwningPart(string location, bool useAsync)
    {
        using var templateStream = new MemoryStream();
        var original = CreateTemplate(location, "{{Picture}}", false);
        templateStream.Write(original);
        templateStream.Position = 0;
        using (var template = WordprocessingDocument.Open(templateStream, true))
        {
            OpenXmlElement root = location switch
            {
                "header" => template.MainDocumentPart!.HeaderParts.Single().Header,
                "footer" => template.MainDocumentPart!.FooterParts.Single().Footer,
                _ => template.MainDocumentPart!.Document.Body!
            };
            var paragraph = root.Elements<Paragraph>().Single(p => p.InnerText == "{{Picture}}");
            paragraph.InsertBeforeSelf(WordTemplate.Paragraph("@foreach {{Items}}"));
            paragraph.InsertAfterSelf(WordTemplate.Paragraph("@endforeach"));
        }
        var data = new Dictionary<string, object>
        {
            ["Items"] = new[]
            {
                new Dictionary<string, object> { ["Picture"] = new MiniWordPicture(Png, Extension.Png) },
                new Dictionary<string, object> { ["Picture"] = new MiniWordPicture(Png, Extension.Png) }
            }
        };
        var bytes = await WordTemplate.Render(templateStream.ToArray(), data, useAsync);
        using var output = new MemoryStream(bytes);
        using var document = WordprocessingDocument.Open(output, false);
        OpenXmlPart owner = location switch
        {
            "header" => document.MainDocumentPart!.HeaderParts.Single(),
            "footer" => document.MainDocumentPart!.FooterParts.Single(),
            _ => document.MainDocumentPart!
        };
        OpenXmlElement renderedRoot = owner switch
        {
            HeaderPart header => header.Header,
            FooterPart footer => footer.Footer,
            _ => document.MainDocumentPart!.Document
        };
        var images = renderedRoot.Descendants<A.Blip>().ToArray();
        Assert.Equal(2, images.Length);
        Assert.All(images, image => Assert.IsType<ImagePart>(owner.GetPartById(image.Embed!.Value!)));
    }

    private static byte[] CreateTemplate(string location, string tag, bool table)
    {
        using var stream = new MemoryStream();
        using (var document = WordprocessingDocument.Create(stream, WordprocessingDocumentType.Document))
        {
            var main = document.AddMainDocumentPart();
            main.Document = new Document(new Body());
            OpenXmlElement content = table
                ? new Table(new TableRow(new TableCell(WordTemplate.Paragraph(tag))))
                : WordTemplate.Paragraph(tag);
            if (location == "header")
            {
                var header = main.AddNewPart<HeaderPart>();
                header.Header = new Header(content);
                main.Document.Body!.Append(WordTemplate.Paragraph("body"), new SectionProperties(
                    new HeaderReference { Type = HeaderFooterValues.Default, Id = main.GetIdOfPart(header) }));
            }
            else if (location == "footer")
            {
                var footer = main.AddNewPart<FooterPart>();
                footer.Footer = new Footer(content);
                main.Document.Body!.Append(WordTemplate.Paragraph("body"), new SectionProperties(
                    new FooterReference { Type = HeaderFooterValues.Default, Id = main.GetIdOfPart(footer) }));
            }
            else
                main.Document.Body!.Append(content);
        }
        return stream.ToArray();
    }
}
