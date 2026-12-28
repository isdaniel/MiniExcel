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
using DocumentFormat.OpenXml.Validation;
using Apache.Luovell;
using MiniWordEngine = Apache.Luovell.MiniWord;
using Apache.Luovell.Common.Enums;
using System.IO.Compression;
using System.Xml.Linq;
using Xunit;
using W = DocumentFormat.OpenXml.Wordprocessing;

namespace MiniWord.Tests;

public sealed class MiniWordTemplateTests
{
    [Theory]
    [InlineData(99_999, false)]
    [InlineData(100_000, false)]
    [InlineData(100_001, true)]
    public void TemplateRejectsEntriesAboveTheUncompressedLimit(int size, bool exceedsLimit)
    {
        var template = CreateZipTemplate(size);

        if (exceedsLimit)
        {
            var error = Assert.Throws<InvalidDataException>(() =>
                MiniWordPackage.Open(template, maxEntryBytes: 100_000, maxTotalBytes: 200_000));
            Assert.Contains("part0.xml", error.Message);
            Assert.Contains("uncompressed entry limit of 100000 bytes", error.Message);
        }
        else
        {
            MiniWordPackage.Open(template, maxEntryBytes: 100_000, maxTotalBytes: 200_000);
        }
    }

    [Theory]
    [InlineData(39_999, false)]
    [InlineData(40_000, false)]
    [InlineData(40_001, true)]
    public void TemplateRejectsCombinedEntriesAboveTheUncompressedLimit(int secondSize, bool exceedsLimit)
    {
        var template = CreateZipTemplate(60_000, secondSize);

        if (exceedsLimit)
        {
            var error = Assert.Throws<InvalidDataException>(() =>
                MiniWordPackage.Open(template, maxEntryBytes: 70_000, maxTotalBytes: 100_000));
            Assert.Contains("part1.xml", error.Message);
            Assert.Contains("total uncompressed limit of 100000 bytes", error.Message);
        }
        else
        {
            MiniWordPackage.Open(template, maxEntryBytes: 70_000, maxTotalBytes: 100_000);
        }
    }

    private static byte[] CreateZipTemplate(params int[] sizes)
    {
        using var buffer = new MemoryStream();
        using (var archive = new ZipArchive(buffer, ZipArchiveMode.Create, leaveOpen: true))
        {
            for (var index = 0; index < sizes.Length; index++)
            {
                using var stream = archive.CreateEntry($"part{index}.xml").Open();
                stream.Write(new byte[sizes[index]]);
            }
        }

        return buffer.ToArray();
    }

    [Fact]
    public void AssemblyDoesNotReferenceOpenXmlSdk()
    {
        var references = typeof(MiniWordPicture).Assembly.GetReferencedAssemblies();

        Assert.DoesNotContain(
            references,
            reference => reference.Name?.StartsWith(
                "DocumentFormat.OpenXml",
                StringComparison.Ordinal) == true);
    }
    [Fact]
    public void SaveAsByTemplateCreatesValidDocument()
    {
        using var directory = TemporaryDirectory.Create();
        var templatePath = directory.GetPath("template.docx");
        var outputPath = directory.GetPath("output.docx");

        CreateTemplate(templatePath);
        MiniWordEngine.SaveAsByTemplate(
            outputPath,
            templatePath,
            CreateValues());

        AssertGeneratedDocument(outputPath);
    }

    [Fact]
    public async Task SaveAsByTemplateAsyncCreatesValidDocument()
    {
        using var directory = TemporaryDirectory.Create();
        var templatePath = directory.GetPath("template.docx");
        var outputPath = directory.GetPath("output.docx");

        CreateTemplate(templatePath);
        await using (var stream = File.Create(outputPath))
        {
            await stream.SaveAsByTemplateAsync(
                await File.ReadAllBytesAsync(templatePath),
                CreateValues());
        }

        AssertGeneratedDocument(outputPath);
    }

    [Fact]
    public void DocumentLevelForeachExpandsAllItems()
    {
        using var directory = TemporaryDirectory.Create();
        var templatePath = directory.GetPath("template.docx");
        var outputPath = directory.GetPath("output.docx");

        CreateTemplate(
            templatePath,
            MarkerParagraph("@foreach {{Items}}"),
            PlaceholderParagraph("Value"),
            MarkerParagraph("@endforeach"));

        MiniWordEngine.SaveAsByTemplate(
            outputPath,
            templatePath,
            new
            {
                Items = new[]
                {
                    new { Value = "one" },
                    new { Value = "two" }
                }
            });

        using var document = WordprocessingDocument.Open(outputPath, false);
        var text = document.MainDocumentPart!.Document.Body!.InnerText;
        Assert.Contains("onetwo", text);
        Assert.DoesNotContain("@foreach", text);
        Assert.DoesNotContain("@endforeach", text);
    }

    [Fact]
    public void SplitPlaceholderPreservesSurroundingRunFormatting()
    {
        using var directory = TemporaryDirectory.Create();
        var templatePath = directory.GetPath("template.docx");
        var outputPath = directory.GetPath("output.docx");
        var paragraph = new W.Paragraph(
            new W.Run(
                new W.RunProperties(new W.Bold()),
                new W.Text("Prefix {")),
            new W.Run(
                new W.RunProperties(new W.Italic()),
                new W.Text("{Na")),
            new W.Run(
                new W.RunProperties(new W.Underline()),
                new W.Text("me}} suffix")));

        CreateTemplate(templatePath, paragraph);
        MiniWordEngine.SaveAsByTemplate(
            outputPath,
            templatePath,
            new { Name = "Ada" });

        using var document = WordprocessingDocument.Open(outputPath, false);
        var boldRun = document.MainDocumentPart!.Document
            .Descendants<W.Run>()
            .Single(run => run.RunProperties?.Bold != null);
        var underlinedRun = document.MainDocumentPart.Document
            .Descendants<W.Run>()
            .Single(run => run.RunProperties?.Underline != null);

        Assert.Equal("Prefix Ada", boldRun.InnerText);
        Assert.Equal(" suffix", underlinedRun.InnerText);
    }

    [Fact]
    public void StrictDocumentTemplateCanBeProcessed()
    {
        using var directory = TemporaryDirectory.Create();
        var templatePath = directory.GetPath("strict-template.docx");
        var outputPath = directory.GetPath("strict-output.docx");

        CreateStrictTemplate(templatePath);
        MiniWordEngine.SaveAsByTemplate(
            outputPath,
            templatePath,
            new
            {
                Name = "Ada",
                Link = new MiniWordHyperLink
                {
                    Url = "https://example.com",
                    Text = "Open XML"
                }
            });

        using var archive = ZipFile.OpenRead(outputPath);
        using var stream = archive.GetEntry("word/document.xml")!.Open();
        var document = XDocument.Load(stream);
        var strictNamespace =
            "http://purl.oclc.org/ooxml/wordprocessingml/main";
        var strictOfficeRelationshipsNamespace =
            "http://purl.oclc.org/ooxml/officeDocument/relationships";
        var text = string.Concat(
            document.Descendants(XName.Get("t", strictNamespace))
                .Select(element => element.Value));
        using var relationshipsStream =
            archive.GetEntry("word/_rels/document.xml.rels")!.Open();
        var relationships = XDocument.Load(relationshipsStream);

        Assert.Contains("Hello Ada", text);
        Assert.Contains("Open XML", text);
        Assert.Contains(
            relationships.Descendants().Where(element =>
                element.Attribute("Type")?.Value ==
                strictOfficeRelationshipsNamespace + "/hyperlink"),
            element =>
                element.Attribute("Target")?.Value == "https://example.com");
        Assert.NotNull(
            document.Descendants(XName.Get("hyperlink", strictNamespace))
                .Single()
                .Attribute(XName.Get(
                    "id",
                    strictOfficeRelationshipsNamespace)));
    }

    private static object CreateValues()
    {
        return new
        {
            Name = "Ada",
            Link = new MiniWordHyperLink
            {
                Url = "https://example.com/target",
                Text = "Open XML SDK",
                UnderLineValue = UnderlineValues.Double
            },
            InlinePicture = new MiniWordPicture(
                PngBytes(),
                Extension.Png,
                96,
                48),
            AnchorPicture = new MiniWordPicture(
                PngBytes(),
                Extension.Png,
                64,
                32)
            {
                WrappingType = MiniWordPictureWrappingType.Anchor,
                HorizontalPositionOffset = 12,
                VerticalPositionOffset = 8,
                BehindDoc = true,
                AllowOverlap = true
            },
            Colored = new[]
            {
                new MiniWordColorText
                {
                    Text = "red",
                    FontColor = "#ff0000",
                    HighlightColor = "#ffff00"
                },
                new MiniWordColorText
                {
                    Text = " blue",
                    FontColor = "#0000ff"
                }
            },
            Lines = new[] { "first", "second" },
            Items = new[]
            {
                new { Value = "one" },
                new { Value = "two" }
            },
            IsVisible = true
        };
    }

    private static void CreateTemplate(string path)
    {
        CreateTemplate(
            path,
            SplitTagParagraph("Hello ", "Name"),
            PlaceholderParagraph("Link"),
            PlaceholderParagraph("InlinePicture"),
            PlaceholderParagraph("AnchorPicture"),
            PlaceholderParagraph("Colored"),
            PlaceholderParagraph("Lines"),
            RepeatingTable(),
            MarkerParagraph("@foreach {{Items}}"),
            PlaceholderParagraph("Items.Value"),
            MarkerParagraph("@endforeach"),
            MarkerParagraph("@if IsVisible == true"),
            MarkerParagraph("condition visible"),
            MarkerParagraph("@endif"),
            MarkerParagraph("@if IsVisible == false"),
            MarkerParagraph("condition hidden"),
            MarkerParagraph("@endif"));
    }

    private static void CreateTemplate(
        string path,
        params OpenXmlCompositeElement[] content)
    {
        using var stream = File.Create(path);
        using var document = WordprocessingDocument.Create(
            stream,
            WordprocessingDocumentType.Document,
            true);
        var mainPart = document.AddMainDocumentPart();
        var headerPart = mainPart.AddNewPart<HeaderPart>();
        headerPart.Header = new W.Header(
            new W.Paragraph(
                new W.Run(
                    new W.Text("Header "),
                    new W.Text("{{Name}}"))));

        var footerPart = mainPart.AddNewPart<FooterPart>();
        footerPart.Footer = new W.Footer(
            new W.Paragraph(
                new W.Run(
                    new W.Text("Footer "),
                    new W.Text("{{Name}}"))));

        var bodyContent = content.Cast<OpenXmlElement>().Concat(
            new[]
            {
                new W.SectionProperties(
                    new W.HeaderReference
                    {
                        Id = mainPart.GetIdOfPart(headerPart),
                        Type = W.HeaderFooterValues.Default
                    },
                    new W.FooterReference
                    {
                        Id = mainPart.GetIdOfPart(footerPart),
                        Type = W.HeaderFooterValues.Default
                    },
                    new W.PageSize
                    {
                        Width = 11906,
                        Height = 16838
                    },
                    new W.PageMargin
                    {
                        Top = 1440,
                        Right = 1440,
                        Bottom = 1440,
                        Left = 1440,
                        Header = 720,
                        Footer = 720,
                        Gutter = 0
                    })
            });
        mainPart.Document = new W.Document(new W.Body(bodyContent.ToArray()));
    }

    private static void CreateStrictTemplate(string path)
    {
        const string packageRelationshipsNamespace =
            "http://schemas.openxmlformats.org/package/2006/relationships";
        const string strictOfficeRelationshipsNamespace =
            "http://purl.oclc.org/ooxml/officeDocument/relationships";
        const string strictWordNamespace =
            "http://purl.oclc.org/ooxml/wordprocessingml/main";

        using var archive = ZipFile.Open(path, ZipArchiveMode.Create);
        WriteZipEntry(
            archive,
            "[Content_Types].xml",
            """
            <?xml version="1.0" encoding="UTF-8"?>
            <Types xmlns="http://schemas.openxmlformats.org/package/2006/content-types">
              <Default Extension="rels" ContentType="application/vnd.openxmlformats-package.relationships+xml"/>
              <Default Extension="xml" ContentType="application/xml"/>
              <Override PartName="/word/document.xml" ContentType="application/vnd.openxmlformats-officedocument.wordprocessingml.document.main+xml"/>
            </Types>
            """);
        WriteZipEntry(
            archive,
            "_rels/.rels",
            $"""
            <?xml version="1.0" encoding="UTF-8"?>
            <Relationships xmlns="{packageRelationshipsNamespace}">
              <Relationship Id="rId1" Type="{strictOfficeRelationshipsNamespace}/officeDocument" Target="word/document.xml"/>
            </Relationships>
            """);
        WriteZipEntry(
            archive,
            "word/document.xml",
            $$"""
            <?xml version="1.0" encoding="UTF-8"?>
            <w:document xmlns:w="{{strictWordNamespace}}">
              <w:body>
                <w:p><w:r><w:t>Hello &#123;&#123;Name&#125;&#125;</w:t></w:r></w:p>
                <w:p><w:r><w:t>&#123;&#123;Link&#125;&#125;</w:t></w:r></w:p>
              </w:body>
            </w:document>
            """);
    }

    private static void WriteZipEntry(
        ZipArchive archive,
        string path,
        string content)
    {
        var entry = archive.CreateEntry(path);
        using var writer = new StreamWriter(entry.Open());
        writer.Write(content);
    }

    private static W.Paragraph SplitTagParagraph(string prefix, string key)
    {
        return new W.Paragraph(
            new W.Run(new W.Text(prefix + "{{")),
            new W.Run(new W.Text(key + "}}")));
    }

    private static W.Paragraph PlaceholderParagraph(string key)
    {
        return new W.Paragraph(
            new W.Run(new W.Text("{{" + key + "}}")));
    }

    private static W.Paragraph MarkerParagraph(string text)
    {
        return new W.Paragraph(new W.Run(new W.Text(text)));
    }

    private static W.Table RepeatingTable()
    {
        return new W.Table(
            new W.TableProperties(),
            new W.TableGrid(new W.GridColumn { Width = "4000" }),
            new W.TableRow(
                new W.TableCell(
                    new W.Paragraph(
                        new W.Run(new W.Text("{{Items.Value}}"))))));
    }

    private static byte[] PngBytes()
    {
        return Convert.FromBase64String(
            "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mNk+A8AAQUBAScY42YAAAAASUVORK5CYII=");
    }

    private static void AssertGeneratedDocument(string path)
    {
        using var document = WordprocessingDocument.Open(path, false);
        AssertSchemaValid(document);

        var bodyText = document.MainDocumentPart?.Document.Body?.InnerText ?? string.Empty;
        var headerText = string.Concat(
            document.MainDocumentPart?.HeaderParts.Select(
                part => part.Header.InnerText) ??
            Enumerable.Empty<string>());
        var footerText = string.Concat(
            document.MainDocumentPart?.FooterParts.Select(
                part => part.Footer.InnerText) ??
            Enumerable.Empty<string>());

        Assert.Contains("Hello Ada", bodyText);
        Assert.Contains("one", bodyText);
        Assert.Contains("two", bodyText);
        Assert.Contains("condition visible", bodyText);
        Assert.DoesNotContain("condition hidden", bodyText);
        Assert.DoesNotContain("{{", bodyText);
        Assert.Contains("Ada", headerText);
        Assert.Contains("Ada", footerText);

        Assert.Single(document.MainDocumentPart!.HyperlinkRelationships);
        Assert.Equal(2, document.MainDocumentPart.ImageParts.Count());
        Assert.Single(
            document.MainDocumentPart.Document.Descendants<
                DocumentFormat.OpenXml.Drawing.Wordprocessing.Inline>());
        Assert.Single(
            document.MainDocumentPart.Document.Descendants<
                DocumentFormat.OpenXml.Drawing.Wordprocessing.Anchor>());
    }

    private static void AssertSchemaValid(WordprocessingDocument document)
    {
        foreach (var version in new[]
                 {
                     FileFormatVersions.Office2007,
                     FileFormatVersions.Office2010,
                     FileFormatVersions.Office2013
                 })
        {
            var validator = new OpenXmlValidator(version);
            var errors = validator.Validate(document).ToArray();

            Assert.True(
                errors.Length == 0,
                $"{version} validation failed:{Environment.NewLine}{FormatErrors(errors)}");
        }
    }
    private static string FormatErrors(IEnumerable<ValidationErrorInfo> errors)
    {
        return string.Join(
            Environment.NewLine,
            errors.Select(error =>
                $"{error.ErrorType}: {error.Description} " +
                $"[{error.Part?.Uri} / {error.Path?.XPath}]"));
    }
}

internal sealed class TemporaryDirectory : IDisposable
{
    private TemporaryDirectory(string path)
    {
        Path = path;
    }

    internal static TemporaryDirectory Create()
    {
        var path = System.IO.Path.Combine(
            System.IO.Path.GetTempPath(),
            "miniword-tests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(path);
        return new TemporaryDirectory(path);
    }

    internal string Path { get; }

    internal string GetPath(string fileName)
    {
        return System.IO.Path.Combine(Path, fileName);
    }

    public void Dispose()
    {
        if (Directory.Exists(Path))
        {
            Directory.Delete(Path, true);
        }
    }
}
