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

using Apache.Luovell.OpenXml.FluentMapping;
using System.Reflection;
using System.IO.Compression;
using Apache.Luovell.Tests.Common.Utils;

namespace Apache.Luovell.Csv.Tests.Main;

public class MiniExcelStaticApiTests
{
    [Fact]
    public void LuovellInstanceQueriesStronglyTypedRows()
    {
        var lv = new Luovell();
        var path = PathHelper.GetFile("xlsx/TestDynamicQueryBasic.xlsx");

        var row = lv.Query<TestRow>(path).First();

        Assert.Equal("MiniExcel", row.Column1);
        Assert.Equal(1, row.Column2);
    }

    [Fact]
    public void LuovellInstanceQueriesDynamicRowsWithHeaders()
    {
        var lv = new Luovell();
        var path = PathHelper.GetFile("xlsx/TestDynamicQueryBasic.xlsx");

        var row = lv.Query(path, hasHeaderRow: true).First();

        Assert.Equal("MiniExcel", row.Column1);
        Assert.Equal(1, row.Column2);
    }

    [Fact]
    public void StaticApiAcceptsFormatSpecificConfigurations()
    {
        IConfiguration openXmlConfiguration = new OpenXmlConfiguration();
        IConfiguration csvConfiguration = new CsvConfiguration();

        Assert.NotNull(openXmlConfiguration);
        Assert.NotNull(csvConfiguration);
    }

    [Fact]
    public void StaticApiQueriesOpenXmlWithConfiguration()
    {
        var path = PathHelper.GetFile("xlsx/TestDynamicQueryBasic.xlsx");
        var configuration = new OpenXmlConfiguration
        {
            IgnoreEmptyRows = true
        };

        var rows = MiniExcel.Query<TestRow>(
            path,
            configuration: configuration).ToList();

        Assert.Equal(2, rows.Count);
        Assert.Equal("MiniExcel", rows[0].Column1);
    }

    [Fact]
    public void StaticApiQueriesTables()
    {
        var path = TableFixture.Create();
        using var cleanup = new FilePathCleanup(path);
        var rows = MiniExcel.QueryTable(path).ToList();

        Assert.NotEmpty(rows);
    }

    [Fact]
    public async Task StaticApiSupportsAsyncCsvReader()
    {
        using var stream = new MemoryStream("Column1,Column2\nMiniExcel,1\n"u8.ToArray());

        using var reader = await MiniExcel.GetReaderAsync(
            stream,
            useHeaderRow: true,
            excelType: ExcelType.CSV);

        Assert.True(await reader.ReadAsync());
        Assert.Equal("MiniExcel", reader.GetValue(0));
    }

    [Fact]
    public async Task LuovellInstanceSupportsFluentMappings()
    {
        var registry = new MappingRegistry();
        registry.Configure<TestRow>(configuration =>
        {
            configuration.Property(row => row.Column1).ToCell("A1");
            configuration.Property(row => row.Column2).ToCell("B1");
        });

        var expected = new[]
        {
            new TestRow { Column1 = "MiniExcel", Column2 = 1 }
        };

        using var stream = new MemoryStream();
        var lv = new Luovell();
        await lv.SaveAsAsync(stream, expected, registry);

        stream.Position = 0;
        var actual = lv.Query<TestRow>(stream, registry).Single();

        Assert.Equal(expected[0].Column1, actual.Column1);
        Assert.Equal(expected[0].Column2, actual.Column2);
    }

    [Fact]
    public void LuovellInstanceConvertsXlsxToPdf()
    {
        var lv = new Luovell();
        var inputPath = PathHelper.GetFile("xlsx/TestDynamicQueryBasic.xlsx");
        var outputPath = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.pdf");

        try
        {
            lv.ConvertToPdf(inputPath, outputPath);

            Assert.True(File.Exists(outputPath));
            Assert.True(new FileInfo(outputPath).Length > 0);
        }
        finally
        {
            File.Delete(outputPath);
        }
    }

    [Fact]
    public void LuovellInstanceFillsWordTemplates()
    {
        var templatePath = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.docx");
        var outputPath = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.docx");

        try
        {
            using (var document = DocumentFormat.OpenXml.Packaging.WordprocessingDocument.Create(
                templatePath,
                DocumentFormat.OpenXml.WordprocessingDocumentType.Document))
            {
                var mainPart = document.AddMainDocumentPart();
                mainPart.Document = new DocumentFormat.OpenXml.Wordprocessing.Document(
                    new DocumentFormat.OpenXml.Wordprocessing.Body(
                        new DocumentFormat.OpenXml.Wordprocessing.Paragraph(
                            new DocumentFormat.OpenXml.Wordprocessing.Run(
                                new DocumentFormat.OpenXml.Wordprocessing.Text("{{title}}")))));
                mainPart.Document.Save();
            }

            var lv = new Luovell();
            lv.SaveAsByTemplate(
                outputPath,
                templatePath,
                new Dictionary<string, object> { ["title"] = "Monthly report" });

            Assert.True(File.Exists(outputPath));
            Assert.True(new FileInfo(outputPath).Length > 0);
        }
        finally
        {
            File.Delete(templatePath);
            File.Delete(outputPath);
        }
    }

    [Fact]
    public void StaticApiKeepsNullArgumentOverloadResolution()
    {
        _ = MiniExcel.QueryAsync<TestRow>("missing.xlsx", null);
        using var stream = new MemoryStream();

        var pathException = Record.Exception(
            () => MiniExcel.Query<TestRow>("missing.xlsx", null).ToList());
        var streamException = Record.Exception(
            () => MiniExcel.Query<TestRow>(stream, null, excelType: ExcelType.XLSX).ToList());

        Assert.NotNull(pathException);
        Assert.NotNull(streamException);
        Assert.IsNotType<ArgumentNullException>(pathException);
        Assert.IsNotType<ArgumentNullException>(streamException);
    }

    [Fact]
    public async Task StaticApiTemplateMethodsKeepNullConfigurationOverloadResolution()
    {
        var output = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.xlsx");
        var missingTemplate = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.xlsx");

        try
        {
            var syncException = Record.Exception(
                () => MiniExcel.SaveAsByTemplate(output, missingTemplate, Array.Empty<TestRow>(), null));
            var asyncException = await Record.ExceptionAsync(
                () => MiniExcel.SaveAsByTemplateAsync(
                    output,
                    missingTemplate,
                    Array.Empty<TestRow>(),
                    null));

            Assert.NotNull(syncException);
            Assert.NotNull(asyncException);
            Assert.IsNotType<ArgumentNullException>(syncException);
            Assert.IsNotType<ArgumentNullException>(asyncException);
        }
        finally
        {
            File.Delete(output);
        }
    }

    [Fact]
    public void MiniExcelAssemblyForwardsConfigurationType()
    {
        var forwardedTypes = typeof(MiniExcel).Assembly.GetForwardedTypes();

        Assert.Contains(typeof(IConfiguration), forwardedTypes);
    }

    [Fact]
    public void LuovellInstanceCoversStaticMethodNames()
    {
        const BindingFlags flags = BindingFlags.Public | BindingFlags.Static | BindingFlags.DeclaredOnly;
        var staticNames = typeof(MiniExcel).GetMethods(flags)
            .Select(method => method.Name)
            .ToHashSet();
        var instanceNames = typeof(Luovell).GetMethods(
                BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
            .Select(method => method.Name)
            .ToHashSet();

        Assert.Empty(staticNames.Except(instanceNames));
    }

    [Fact]
    public void LuovellInstanceProvidesStreamOverloadsForCoreOperations()
    {
        var requiredMethods = new[]
        {
            nameof(Luovell.Query),
            nameof(Luovell.QueryAsync),
            nameof(Luovell.QueryRange),
            nameof(Luovell.QueryRangeAsync),
            nameof(Luovell.QueryTable),
            nameof(Luovell.QueryTableAsync),
            nameof(Luovell.GetReader),
            nameof(Luovell.GetReaderAsync),
            nameof(Luovell.SaveAs),
            nameof(Luovell.SaveAsAsync),
            nameof(Luovell.Insert),
            nameof(Luovell.InsertAsync),
            nameof(Luovell.SaveAsByTemplate),
            nameof(Luovell.SaveAsByTemplateAsync),
            nameof(Luovell.AlterSheetInfo),
            nameof(Luovell.AlterSheetInfoAsync),
            nameof(Luovell.GetSheetNames),
            nameof(Luovell.GetSheetNamesAsync),
            nameof(Luovell.GetColumns),
            nameof(Luovell.GetColumnsAsync),
            nameof(Luovell.CopyAndAddSheet),
            nameof(Luovell.CopyAndAddSheetAsync)
        };

        var streamMethods = typeof(Luovell).GetMethods(
                BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
            .Where(method => method.GetParameters().Any(parameter => parameter.ParameterType == typeof(Stream)))
            .Select(method => method.Name)
            .ToHashSet();

        Assert.All(requiredMethods, method => Assert.Contains(method, streamMethods));
    }

    [Fact]
    public async Task LuovellInstanceForwardsByteTemplateCancellation()
    {
        var lv = new Luovell();
        var template = await File.ReadAllBytesAsync(PathHelper.GetFile("xlsx/TestBasicTemplate.xlsx"));
        var output = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.xlsx");
        using var source = new CancellationTokenSource();
        source.Cancel();

        try
        {
            var exception = await Record.ExceptionAsync(
                () => lv.SaveAsByTemplateAsync(
                    output,
                    template,
                    new { Name = "Luovell" },
                    cancellationToken: source.Token));

            Assert.IsAssignableFrom<OperationCanceledException>(exception);
        }
        finally
        {
            File.Delete(output);
        }
    }

    [Fact]
    public async Task LuovellInstanceHandlesPositionedTemplateStreams()
    {
        var lv = new Luovell();
        var template = await File.ReadAllBytesAsync(PathHelper.GetFile("xlsx/TestBasicTemplate.xlsx"));
        using var syncTemplate = new MemoryStream(template);
        syncTemplate.Position = 100;
        using var syncOutput = new MemoryStream();

        lv.SaveAsByTemplate(syncOutput, syncTemplate, new { Name = "Luovell" });

        Assert.True(syncOutput.Length > 0);
        Assert.Equal(100, syncTemplate.Position);

        using var asyncTemplate = new MemoryStream(template);
        asyncTemplate.Position = 100;
        using var asyncOutput = new MemoryStream();

        await lv.SaveAsByTemplateAsync(
            stream: asyncOutput,
            templateStream: asyncTemplate,
            value: new { Name = "Luovell" });

        Assert.True(asyncOutput.Length > 0);
        Assert.Equal(100, asyncTemplate.Position);
    }

    [Fact]
    public async Task LuovellInstanceDoesNotTreatEmbeddedWordContentAsWordTemplate()
    {
        var lv = new Luovell();
        var template = AddEmbeddedWordContentType(
            await File.ReadAllBytesAsync(PathHelper.GetFile("xlsx/TestBasicTemplate.xlsx")));
        var value = new { Name = "Luovell" };

        using var byteOutput = new MemoryStream();
        lv.SaveAsByTemplate(byteOutput, template, value);
        Assert.True(byteOutput.Length > 0);

        using var streamOutput = new MemoryStream();
        using var templateStream = new MemoryStream(template);
        lv.SaveAsByTemplate(streamOutput, templateStream, value);
        Assert.True(streamOutput.Length > 0);

        using var asyncByteOutput = new MemoryStream();
        await lv.SaveAsByTemplateAsync(asyncByteOutput, template, value);
        Assert.True(asyncByteOutput.Length > 0);

        using var asyncStreamOutput = new MemoryStream();
        using var asyncTemplateStream = new MemoryStream(template);
        await lv.SaveAsByTemplateAsync(asyncStreamOutput, asyncTemplateStream, value);
        Assert.True(asyncStreamOutput.Length > 0);
    }

    [Fact]
    public async Task LuovellInstanceRecognizesWordMainContentForStreamTemplates()
    {
        var templatePath = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.docx");

        try
        {
            using (var document = DocumentFormat.OpenXml.Packaging.WordprocessingDocument.Create(
                templatePath,
                DocumentFormat.OpenXml.WordprocessingDocumentType.Document))
            {
                var mainPart = document.AddMainDocumentPart();
                mainPart.Document = new DocumentFormat.OpenXml.Wordprocessing.Document(
                    new DocumentFormat.OpenXml.Wordprocessing.Body(
                        new DocumentFormat.OpenXml.Wordprocessing.Paragraph(
                            new DocumentFormat.OpenXml.Wordprocessing.Run(
                                new DocumentFormat.OpenXml.Wordprocessing.Text("{{title}}")))));
                mainPart.Document.Save();
            }

            var template = await File.ReadAllBytesAsync(templatePath);
            var lv = new Luovell();
            using var output = new MemoryStream();

            lv.SaveAsByTemplate(
                output,
                template,
                new Dictionary<string, object> { ["title"] = "Monthly report" });

            Assert.True(output.Length > 0);
            Assert.Throws<ArgumentException>(
                () => lv.SaveAsByTemplate(
                    new MemoryStream(),
                    template,
                    new object(),
                    new OpenXmlConfiguration()));
        }
        finally
        {
            File.Delete(templatePath);
        }
    }

    private static byte[] AddEmbeddedWordContentType(byte[] template)
    {
        using var source = new MemoryStream(template);
        using var sourceArchive = new ZipArchive(source, ZipArchiveMode.Read);
        using var result = new MemoryStream();

        using (var resultArchive = new ZipArchive(result, ZipArchiveMode.Create, true))
        {
            foreach (var entry in sourceArchive.Entries)
            {
                var target = resultArchive.CreateEntry(entry.FullName);
                if (entry.FullName == "[Content_Types].xml")
                {
                    using var reader = new StreamReader(entry.Open());
                    var content = reader.ReadToEnd();
                    content = content.Replace(
                        "</Types>",
                        """<Override PartName="/xl/embeddings/document.docx" ContentType="application/vnd.openxmlformats-officedocument.wordprocessingml.document"/></Types>""");
                    using var writer = new StreamWriter(target.Open());
                    writer.Write(content);
                    continue;
                }

                using var entryStream = entry.Open();
                using var targetStream = target.Open();
                entryStream.CopyTo(targetStream);
            }
        }

        return result.ToArray();
    }

    private sealed class TestRow
    {
        public string? Column1 { get; set; }
        public int Column2 { get; set; }
    }
}
