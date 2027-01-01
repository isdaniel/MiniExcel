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

using ClosedXML.Excel;

namespace Apache.Luovell.OpenXml.Tests.Utils;

public class SharedStringsDiskCacheTests
{
    // Different lengths, so that most values are shorter than the buffer they are read into
    private static readonly string[] Texts =
    [
        "Item 3",
        "North",
        "Note for row 3 with seed 21",
        "\u6F22\u5B57 \U0001F600",
        new string('a', 2000)
    ];

    private readonly OpenXmlImporter _excelImporter = MiniExcelV2.Importers.GetOpenXmlImporter();
    private readonly OpenXmlExporter _excelExporter = MiniExcelV2.Exporters.GetOpenXmlExporter();

    // Values are read through memory mapping, or from the file streams in a 32-bit process. Both are tested on any machine.
    public static TheoryData<int, bool> LengthsAndReadModes()
    {
        var data = new TheoryData<int, bool>();
        foreach (var length in new[] { 0, 1, 17, 1024, 1025, 32767 })
        {
            data.Add(length, true);
            data.Add(length, false);
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(LengthsAndReadModes))]
    public void ReturnsExactlyTheStoredText(int length, bool useMemoryMapping)
    {
        using var cache = new SharedStringsDiskCache(Path.GetTempPath(), useMemoryMapping);
        var longer = new string('y', Math.Min(length + 1, 32767));
        var text = new string('x', length);
        cache[0] = longer; // reading it first leaves other bytes behind in a pooled array
        cache[1] = text;

        Assert.Equal(longer, cache[0]);
        Assert.Equal(text, cache[1]);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ReturnsTheStoredTextsInAnyOrder(bool useMemoryMapping)
    {
        using var cache = new SharedStringsDiskCache(Path.GetTempPath(), useMemoryMapping);
        var random = new Random(1);
        var values = Enumerable.Range(0, 500)
            .Select(i => $"{i}:" + new string((char)('a' + i % 26), random.Next(0, 800)) + "\u6F22")
            .ToArray();

        for (var i = 0; i < values.Length; i++)
            cache[i] = values[i];

        foreach (var i in Enumerable.Range(0, values.Length).OrderBy(_ => random.Next()))
            Assert.Equal(values[i], cache[i]);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void MapsTheFilesOnlyWhenAskedTo(bool useMemoryMapping)
    {
        using var cache = new SharedStringsDiskCache(Path.GetTempPath(), useMemoryMapping);
        cache[0] = "value";
        Assert.False(cache.IsMemoryMapped); // nothing is mapped while the values are written

        Assert.Equal("value", cache[0]);
        Assert.Equal(useMemoryMapping, cache.IsMemoryMapped);
    }

    // The value file is empty then, and an empty file cannot be mapped
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ReturnsAnEmptyTextThatIsTheOnlyValue(bool useMemoryMapping)
    {
        using var cache = new SharedStringsDiskCache(Path.GetTempPath(), useMemoryMapping);
        cache[0] = "";

        Assert.Equal("", cache[0]);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void RejectsValuesAddedAfterTheFirstRead(bool useMemoryMapping)
    {
        using var cache = new SharedStringsDiskCache(Path.GetTempPath(), useMemoryMapping);
        cache[0] = "first";
        Assert.Equal("first", cache[0]);

        Assert.Throws<InvalidOperationException>(() => cache[1] = "second");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void DisposeDeletesTheTemporaryFiles(bool useMemoryMapping)
    {
        var directory = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), Path.GetRandomFileName()));
        try
        {
            var cache = new SharedStringsDiskCache(directory.FullName, useMemoryMapping);
            using (cache)
            {
                cache[0] = "value";
                Assert.Equal("value", cache[0]);
                Assert.NotEmpty(directory.GetFiles());
            }

            Assert.False(cache.IsMemoryMapped); // no mapping handle is left to the finalizer
            Assert.Empty(directory.GetFiles());
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    [Fact]
    public void QueryReturnsTheStoredTextWhenTheDiskCacheIsUsed()
    {
        using var stream = CreateWorkbookWithSharedStrings();
        // the cache is used from this size of the shared strings part on
        var config = new OpenXmlConfiguration { SharedStringCacheSize = 1 };

        var read = _excelImporter.Query(stream, configuration: config)
            .Cast<IDictionary<string, object?>>()
            .Select(row => (string?)row["A"])
            .ToArray();

        Assert.Equal(Texts, read);
    }

    [Fact]
    public void InsertSheetKeepsTheTextOfExistingSheetsWhenTheDiskCacheIsUsed()
    {
        using var stream = CreateWorkbookWithSharedStrings();
        var config = new OpenXmlConfiguration { FastMode = true, SharedStringCacheSize = 1 };

        _excelExporter.InsertSheet(stream, new[] { new { Id = 1 } }, sheetName: "Inserted", configuration: config);

        stream.Position = 0;
        // read without the cache, so that the assertion is about what was written to the file
        var saved = _excelImporter.Query(stream, sheetName: "Data", configuration: new OpenXmlConfiguration { EnableSharedStringCache = false })
            .Cast<IDictionary<string, object?>>()
            .Select(row => (string?)row["A"])
            .ToArray();

        Assert.Equal(Texts, saved);
    }

    // ClosedXML writes the texts to the shared strings part
    private static MemoryStream CreateWorkbookWithSharedStrings()
    {
        var stream = new MemoryStream();
        using (var workbook = new XLWorkbook())
        {
            var sheet = workbook.AddWorksheet("Data");
            for (var i = 0; i < Texts.Length; i++)
                sheet.Cell(i + 1, 1).Value = Texts[i];

            workbook.SaveAs(stream);
        }

        stream.Position = 0;
        return stream;
    }
}
