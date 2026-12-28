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

using Apache.Luovell.OpenXml.Tests.Helpers;
using Apache.Luovell.Tests.Common.Utils;

namespace Apache.Luovell.OpenXml.Tests.Configuration;

/// <summary>
/// <c>OpenXmlConfiguration.CompressionLevel</c> (#1087): the level every part written by the exporter is compressed with.
/// </summary>
public class OpenXmlCompressionLevelTests
{
    private static readonly CompressionLevel[] Levels =
        [CompressionLevel.NoCompression, CompressionLevel.Fastest, CompressionLevel.Optimal, CompressionLevel.SmallestSize];

    public static TheoryData<CompressionScenario, CompressionLevel, bool> ScenariosLevelsSyncAndAsync()
    {
        var data = new TheoryData<CompressionScenario, CompressionLevel, bool>();
        foreach (var scenario in CompressionScenarios.All)
        foreach (var level in Levels)
        {
            data.Add(scenario, level, false);
            data.Add(scenario, level, true);
        }
        return data;
    }

    public static TheoryData<CompressionLevel> AllLevels()
    {
        var data = new TheoryData<CompressionLevel>();
        foreach (var level in Levels)
            data.Add(level);
        return data;
    }

    [Fact]
    public void CompressionLevel_IsFastest_ByDefault()
    {
        Assert.Equal(CompressionLevel.Fastest, new OpenXmlConfiguration().CompressionLevel);
    }

    [Theory]
    [MemberData(nameof(AllLevels))]
    public void CompressionLevel_AcceptsEveryLevelOfTheRuntime(CompressionLevel level)
    {
        var configuration = new OpenXmlConfiguration { CompressionLevel = level };

        Assert.Equal(level, configuration.CompressionLevel);
    }

    [Fact]
    public void CompressionLevel_RejectsAValueThatIsNotALevel()
    {
        var exception = Assert.Throws<ArgumentOutOfRangeException>(() => new OpenXmlConfiguration { CompressionLevel = (CompressionLevel)42 });

        Assert.Equal("value", exception.ParamName);
    }

    [Fact]
    public void CompressionLevel_KeepsItsPreviousValue_WhenAnInvalidOneIsRejected()
    {
        var configuration = new OpenXmlConfiguration { CompressionLevel = CompressionLevel.Optimal };

        Assert.Throws<ArgumentOutOfRangeException>(() => configuration.CompressionLevel = (CompressionLevel)42);

        Assert.Equal(CompressionLevel.Optimal, configuration.CompressionLevel);
    }

    /// <remarks>
    /// Every part must be at the configured level, so that a call site of the writer that still hardcodes a level is caught.
    /// NoCompression is told apart by the compression method on every runtime; the other levels are told apart by the
    /// level bits, which System.IO.Compression only records from .NET 9 on.
    /// </remarks>
    [Theory]
    [MemberData(nameof(ScenariosLevelsSyncAndAsync))]
    public async Task Exporter_WritesEveryPartWithTheConfiguredLevel(CompressionScenario scenario, CompressionLevel level, bool useAsync)
    {
        var zip = await CompressionScenarios.RunAsync(scenario, useAsync, configuration => configuration.CompressionLevel = level);

        ZipEntryCompression.AssertAllCompressedAs(zip, level);
    }

    [Fact]
    public async Task NoCompression_StoresTheEntriesAsTheyAre()
    {
        var zip = await CompressionScenarios.RunAsync(CompressionScenario.Export, useAsync: false,
            configuration => configuration.CompressionLevel = CompressionLevel.NoCompression);

        using var archive = new ZipArchive(new MemoryStream(zip), ZipArchiveMode.Read);
        Assert.All(archive.Entries, entry => Assert.Equal(entry.Length, entry.CompressedLength));
    }

    /// <summary>
    /// Every assertion on the level of an entry goes through <see cref="ZipEntryCompression"/>, so it must not pass on a file that has no entries to check.
    /// </summary>
    [Fact]
    public void ZipEntryCompression_DoesNotAcceptAFileWithoutEntries()
    {
        using var stream = new MemoryStream();
        new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true).Dispose();
        var empty = stream.ToArray();

        Assert.ThrowsAny<Xunit.Sdk.XunitException>(() => ZipEntryCompression.AssertAllCompressedAs(empty, CompressionLevel.Optimal));
    }

    // The parts of the first sheet that the second InsertSheet leaves as they are: they keep the level the file was written with.
    private static readonly HashSet<string> PartsInsertSheetLeavesAlone =
    [
        "_rels/.rels",
        "xl/worksheets/sheet1.xml",
        "xl/drawings/drawing1.xml",
        "xl/drawings/_rels/drawing1.xml.rels"
    ];

    /// <summary>
    /// The levels the file is written with, then given a second sheet with (null: the configuration of the second call does not set a level, so it has the default).
    /// The pairs differ by compression method (stored or deflated) on every runtime, and by level bits from .NET 9 on, so a part that keeps its old level is caught in both directions.
    /// </summary>
    public static TheoryData<CompressionLevel, CompressionLevel?, bool> InsertSheetLevels()
    {
        (CompressionLevel FileLevel, CompressionLevel? InsertLevel)[] pairs =
        [
            (CompressionLevel.NoCompression, CompressionLevel.Optimal),
            (CompressionLevel.Optimal, CompressionLevel.NoCompression),
            (CompressionLevel.Fastest, CompressionLevel.Optimal),
            (CompressionLevel.Optimal, CompressionLevel.Fastest),
            (CompressionLevel.Optimal, null),
        ];

        var data = new TheoryData<CompressionLevel, CompressionLevel?, bool>();
        foreach (var (fileLevel, insertLevel) in pairs)
        {
            data.Add(fileLevel, insertLevel, false);
            data.Add(fileLevel, insertLevel, true);
        }
        return data;
    }

    /// <summary>
    /// InsertSheet writes into the existing file: every part it creates, replaces or rewrites (the second sheet, the styles, the shared strings,
    /// the workbook, the content types and so on) gets the configured level, the ones it does not touch (the first sheet here) are not recompressed.
    /// With the default level that is Fastest, also for the content types of a file written with another level (by Excel, say): they are the one part
    /// InsertSheet used to leave at its old level that it now rewrites.
    /// </summary>
    [Theory]
    [MemberData(nameof(InsertSheetLevels))]
    public async Task InsertSheet_CompressesTheParts_ItWrites_AndKeepsTheOthers(CompressionLevel fileLevel, CompressionLevel? insertLevel, bool useAsync)
    {
        var exporter = MiniExcelV2.Exporters.GetOpenXmlExporter();
        var sheet = SampleRows(500).ToList();
        using var stream = new MemoryStream();

        var first = new OpenXmlConfiguration { FastMode = true, CompressionLevel = fileLevel };
        var second = new OpenXmlConfiguration { FastMode = true };
        if (insertLevel is { } level)
            second.CompressionLevel = level;
        var expectedInsertLevel = insertLevel ?? CompressionLevel.Fastest;

        if (useAsync)
        {
            await exporter.ExportAsync(stream, sheet, configuration: first);
            await exporter.InsertSheetAsync(stream, sheet, "Second", configuration: second);
        }
        else
        {
            exporter.Export(stream, sheet, configuration: first);
            exporter.InsertSheet(stream, sheet, "Second", configuration: second);
        }

        var zip = stream.ToArray();
        var entries = ZipEntryCompression.Read(zip);
        Assert.All(PartsInsertSheetLeavesAlone, part => Assert.Contains(part, entries.Keys));
        Assert.Contains("[Content_Types].xml", entries.Keys);

        ZipEntryCompression.AssertCompressedAs(zip, name => PartsInsertSheetLeavesAlone.Contains(name) ? fileLevel : expectedInsertLevel);

        // The replaced content types must still be the whole document: they list the sheet that was inserted.
        using var archive = new ZipArchive(new MemoryStream(zip), ZipArchiveMode.Read);
        using var contentTypes = new StreamReader(archive.GetEntry("[Content_Types].xml")!.Open());
        Assert.Contains("/xl/worksheets/sheet2.xml", contentTypes.ReadToEnd());
    }

    /// <summary>
    /// The same as above, with a picture on each sheet: the media of the first sheet are the biggest parts that InsertSheet must not recompress,
    /// and the media of the new sheet get the level of the call that writes them.
    /// </summary>
    [Theory]
    [MemberData(nameof(InsertSheetLevels))]
    public async Task InsertSheet_KeepsTheExistingMedia_AndCompressesTheNewMedia_WithTheInsertLevel(CompressionLevel fileLevel, CompressionLevel? insertLevel, bool useAsync)
    {
        var zip = await CompressionScenarios.RunAsync(CompressionScenario.InsertSheet, useAsync,
            configure: configuration => configuration.CompressionLevel = fileLevel,
            configureOperation: configuration => configuration.CompressionLevel = insertLevel ?? CompressionLevel.Fastest);
        var expectedInsertLevel = insertLevel ?? CompressionLevel.Fastest;

        // The pictures of a sheet are named after its index; the check is not worth anything if there are none of one of the sheets.
        var names = ZipEntryCompression.Read(zip).Keys;
        Assert.Contains(names, name => name.StartsWith("xl/media/rFileId_1_", StringComparison.Ordinal));
        Assert.Contains(names, name => name.StartsWith("xl/media/rFileId_2_", StringComparison.Ordinal));

        bool IsLeftAlone(string name) => PartsInsertSheetLeavesAlone.Contains(name)
            || name.StartsWith("xl/media/rFileId_1_", StringComparison.Ordinal);

        ZipEntryCompression.AssertCompressedAs(zip, name => IsLeftAlone(name) ? fileLevel : expectedInsertLevel);
    }

    /// <summary>
    /// InsertSheet replaces the content types to give them the configured level, but they keep the metadata they had, as when they were saved over in place:
    /// the timestamp, the attributes and the comment (the only metadata of a zip entry that can be written). A file written by Excel has 1980-01-01 on every entry,
    /// and rewriting them with the time of the insert would change metadata that has nothing to do with the level.
    /// </summary>
    /// <remarks>
    /// The file is written by the exporter and given other values than the ones it would get: inserting into a file written by Excel would also do, but it leaves a state
    /// behind in the process that makes the exports of the tests that run after it write an incomplete styles part.
    /// </remarks>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task InsertSheet_KeepsTheMetadata_OfTheContentTypes(bool useAsync)
    {
        var timestamp = new DateTime(2001, 2, 3, 4, 5, 6);
        var attributes = unchecked((int)0x81A40000); // -rw-r--r--, as a file zipped on Linux has
        const string comment = "comment of the content types";

        var exporter = MiniExcelV2.Exporters.GetOpenXmlExporter();
        var configuration = new OpenXmlConfiguration { FastMode = true };

        using var stream = new MemoryStream();
        exporter.Export(stream, SampleRows(5).ToList(), configuration: configuration);
        using (var archive = new ZipArchive(stream, ZipArchiveMode.Update, leaveOpen: true))
        {
            var entry = archive.GetEntry("[Content_Types].xml")!;
            entry.LastWriteTime = timestamp;
            entry.ExternalAttributes = attributes;
            entry.Comment = comment;
        }

        AssertContentTypesMetadata(stream.ToArray(), "before the insert");

        if (useAsync)
            await exporter.InsertSheetAsync(stream, SampleRows(5).ToList(), "Added", configuration: configuration);
        else
            exporter.InsertSheet(stream, SampleRows(5).ToList(), "Added", configuration: configuration);

        AssertContentTypesMetadata(stream.ToArray(), "after the insert");

        void AssertContentTypesMetadata(byte[] zip, string when)
        {
            using var result = new ZipArchive(new MemoryStream(zip), ZipArchiveMode.Read);
            var entry = result.GetEntry("[Content_Types].xml")!;
            Assert.True(timestamp == entry.LastWriteTime.DateTime, $"timestamp {when}: {entry.LastWriteTime.DateTime:s}, expected {timestamp:s}");
            Assert.True(attributes == entry.ExternalAttributes, $"attributes {when}: 0x{entry.ExternalAttributes:X8}, expected 0x{attributes:X8}");
            Assert.True(comment == entry.Comment, $"comment {when}: '{entry.Comment}', expected '{comment}'");
        }
    }

    /// <summary>
    /// The size of a worksheet at each level is what System.IO.Compression itself makes of it at that level on the runtime running the tests, so the test does not
    /// depend on how well the runtime compresses. It tells Fastest, Optimal and SmallestSize apart on .NET 8 as well, where the level bits of the zip entry are always the same.
    /// The sheets have 3000 rows so that the levels differ in size.
    /// </summary>
    [Theory]
    [MemberData(nameof(ScenariosLevelsSyncAndAsync))]
    public async Task Exporter_CompressesTheWorksheetsLikeTheRuntimeDoesAtThatLevel(CompressionScenario scenario, CompressionLevel level, bool useAsync)
    {
        var zip = await CompressionScenarios.RunAsync(scenario, useAsync, configuration => configuration.CompressionLevel = level, rows: 3000);

        AssertSheetsCompressedLikeTheRuntime(zip, level);
    }

    /// <summary>
    /// A worksheet counts as compressed at <paramref name="expected"/> if its size is nearer to what the runtime makes of the same bytes at that level
    /// than at any other level. It is not compared for equality, because the output of a compressor depends a little on how the writer chunks its input
    /// and the exporter ends with a flush. The sizes of the levels are never compared with each other, so if two levels give the same size, either one is accepted for the other.
    /// </summary>
    private static void AssertSheetsCompressedLikeTheRuntime(byte[] zip, CompressionLevel expected)
    {
        using var archive = new ZipArchive(new MemoryStream(zip), ZipArchiveMode.Read);
        var sheets = archive.Entries
            .Where(entry => entry.FullName.StartsWith("xl/worksheets/sheet", StringComparison.Ordinal) && entry.FullName.EndsWith(".xml", StringComparison.Ordinal))
            .ToList();
        Assert.NotEmpty(sheets);

        var mismatches = new List<string>();
        foreach (var sheet in sheets)
        {
            byte[] content;
            using (var entryStream = sheet.Open())
            using (var buffer = new MemoryStream())
            {
                entryStream.CopyTo(buffer);
                content = buffer.ToArray();
            }

            var distances = Levels.ToDictionary(level => level, level => Math.Abs(sheet.CompressedLength - CompressedSizeAt(content, level)));
            if (distances[expected] > distances.Values.Min())
            {
                var nearest = distances.MinBy(pair => pair.Value).Key;
                mismatches.Add($"{sheet.FullName}: {sheet.CompressedLength} bytes, nearest to {nearest} ({distances[nearest]} off), expected {expected} ({distances[expected]} off)");
            }
        }

        Assert.True(mismatches.Count == 0,
            $"Some worksheets were not compressed like the runtime does at the expected level:{Environment.NewLine}{string.Join(Environment.NewLine, mismatches)}");
    }

    /// <summary>How many bytes System.IO.Compression compresses <paramref name="content"/> to at <paramref name="level"/>, on the runtime running the tests.</summary>
    private static long CompressedSizeAt(byte[] content, CompressionLevel level)
    {
        using var stream = new MemoryStream();
        using (var archive = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true))
        {
            using var entryStream = archive.CreateEntry("reference", level).Open();
            entryStream.Write(content, 0, content.Length);
        }

        using var written = new ZipArchive(new MemoryStream(stream.ToArray()), ZipArchiveMode.Read);
        return written.Entries.Single().CompressedLength;
    }

    /// <summary>
    /// The configuration can be changed by the caller, here by the data, which the writer reads while it writes the worksheet.
    /// The level is read once when the export starts, so that the parts written after the change (the styles, the shared strings, the drawings,
    /// the workbook, the content types) are not compressed differently from the worksheet.
    /// </summary>
    [Theory]
    [MemberData(nameof(OpenXmlDefaultCompressionTests.ScenariosSyncAndAsync), MemberType = typeof(OpenXmlDefaultCompressionTests))]
    public async Task Exporter_UsesOneLevelForTheWholeFile_EvenIfTheSettingChangesDuringTheExport(CompressionScenario scenario, bool useAsync)
    {
        var zip = await CompressionScenarios.RunAsync(scenario, useAsync,
            configuration => configuration.CompressionLevel = CompressionLevel.Optimal,
            whileWritingTheSheet: configuration => configuration.CompressionLevel = CompressionLevel.NoCompression);

        ZipEntryCompression.AssertAllCompressedAs(zip, CompressionLevel.Optimal);
    }

    [Theory]
    [MemberData(nameof(AllLevels))]
    public void Exporter_WritesTheSameData_AtEveryLevel(CompressionLevel level)
    {
        var expected = SampleRows(1_000).ToList();
        using var stream = new MemoryStream();

        MiniExcelV2.Exporters.GetOpenXmlExporter().Export(stream, expected, configuration: new OpenXmlConfiguration { CompressionLevel = level });

        stream.Position = 0;
        var actual = MiniExcelV2.Importers.GetOpenXmlImporter().Query<SampleRow>(stream).ToList();
        Assert.Equal(expected.Select(r => (r.Id, r.Name, r.Amount, r.Created)), actual.Select(r => (r.Id, r.Name, r.Amount, r.Created)));
    }

    /// <summary>
    /// The setting is for the exporter. The templater keeps writing with Optimal, which is what it did before the setting existed.
    /// </summary>
    [Fact]
    public void Templater_IgnoresTheSetting()
    {
        var templatePath = PathHelper.GetFile("xlsx/TestTemplateBasicIEmumerableFill.xlsx");
        var value = new { employees = new[] { new { name = "Jack", department = "HR" }, new { name = "Mike", department = "IT" } } };

        using var stream = new MemoryStream();
        MiniExcelV2.Templaters.GetOpenXmlTemplater().FillTemplate(stream, templatePath, value,
            new OpenXmlConfiguration { CompressionLevel = CompressionLevel.NoCompression });

        ZipEntryCompression.AssertAllCompressedAs(stream.ToArray(), CompressionLevel.Optimal);
    }

    // Seeded, so every run and every runtime writes the same sheet.
    private static IEnumerable<SampleRow> SampleRows(int count)
    {
        string[] words = ["alpha", "bravo", "charlie", "delta", "echo", "foxtrot", "golf", "hotel", "india", "juliet"];
        var random = new Random(1087);
        for (var i = 1; i <= count; i++)
        {
            yield return new SampleRow
            {
                Id = i,
                Name = $"{words[random.Next(words.Length)]} {words[random.Next(words.Length)]}",
                Amount = Math.Round((decimal)random.NextDouble() * 10_000m, 2),
                Created = new DateTime(2020, 1, 1).AddMinutes(random.Next(0, 3_000_000)),
            };
        }
    }

    public class SampleRow
    {
        public int Id { get; set; }
        public string Name { get; set; } = "";
        public decimal Amount { get; set; }
        public DateTime Created { get; set; }
    }
}
