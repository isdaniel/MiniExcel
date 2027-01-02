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

using System.IO.MemoryMappedFiles;
using System.Security;
using Apache.Luovell.OpenXml.Reader;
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
        Assert.Equal(0, cache.OpenMappingHandles); // nothing is mapped while the values are written

        Assert.Equal("value", cache[0]);
        // three files, each with a mapping and a view of it
        Assert.Equal(useMemoryMapping ? 6 : 0, cache.OpenMappingHandles);
    }

    [Fact]
    public void MapsTheFilesByDefaultWhereTheTemporaryDirectoryAllowsIt()
    {
        var allowed = TemporaryDirectoryAllowsMapping();
        // A CI runner has a local temporary directory, so there this also shows that its drive is detected as such
        if (Environment.GetEnvironmentVariable("CI") == "true")
            Assert.Equal(Environment.Is64BitProcess, allowed);

        using var cache = new SharedStringsDiskCache(Path.GetTempPath());
        cache[0] = "value";

        Assert.Equal("value", cache[0]);
        Assert.Equal(allowed ? 6 : 0, cache.OpenMappingHandles);
    }

    // null leaves the setting at its default, which is on
    [Theory]
    [InlineData(null)]
    [InlineData(false)]
    public async Task QueryMapsTheCacheFilesUnlessTurnedOff(bool? setting)
    {
        var config = new OpenXmlConfiguration { SharedStringCacheSize = 1 };
        if (setting is { } enabled)
            config.EnableSharedStringCacheMemoryMapping = enabled;

        var handles = await OpenMappingHandlesAfterQueryAsync(config);

        Assert.Equal(setting != false && TemporaryDirectoryAllowsMapping() ? 6 : 0, handles);
    }

    // Windows only: the drive query there looks at the drive letter and cannot see where a link leads.
    // A junction needs no special rights, unlike a symbolic link.
    [Fact]
    public async Task DoesNotMapFilesBehindALinkOnWindows()
    {
        if (Path.DirectorySeparatorChar != '\\')
            return;

        // where not even the target of the junction would be mapped, there is nothing to tell apart
        if (!TemporaryDirectoryAllowsMapping())
            return;

        var root = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), Path.GetRandomFileName()));
        var target = root.CreateSubdirectory("target");
        var link = Path.Combine(root.FullName, "link");
        try
        {
            target.CreateSubdirectory("below");
            CreateJunction(link, target.FullName);

            Assert.Equal(6, OpenMappingHandlesFor(target.FullName));
            Assert.Equal(0, OpenMappingHandlesFor(link));
            Assert.Equal(0, OpenMappingHandlesFor(link + Path.DirectorySeparatorChar)); // as Path.GetTempPath() ends
            Assert.Equal(0, OpenMappingHandlesFor(Path.Combine(link, "below")));

            // the setting allows mapping but does not force it
            var config = new OpenXmlConfiguration { SharedStringCacheSize = 1, SharedStringCachePath = link };
            Assert.Equal(0, await OpenMappingHandlesAfterQueryAsync(config));
        }
        finally
        {
            // the junction first, so that deleting the rest cannot reach through it
            if (Directory.Exists(link))
                Directory.Delete(link);
            root.Delete(recursive: true);
        }

        static int OpenMappingHandlesFor(string directory)
        {
            using var cache = new SharedStringsDiskCache(directory);
            cache[0] = "value";
            Assert.Equal("value", cache[0]);
            return cache.OpenMappingHandles;
        }
    }

    // Reads a workbook through the disk cache and looks at the cache while the reader still holds it
    private static async Task<int> OpenMappingHandlesAfterQueryAsync(OpenXmlConfiguration config)
    {
        using var stream = CreateWorkbookWithSharedStrings();
        await using var reader = await OpenXmlReader.CreateAsync(stream, config);

        var read = await reader.QueryAsync(false, null, "A1")
            .Select(row => (string?)row["A"])
            .ToArrayAsync();

        Assert.Equal(Texts, read);
        return Assert.IsType<SharedStringsDiskCache>(reader.SharedStrings).OpenMappingHandles;
    }

    // Whether files in the temporary directory of this machine are to be mapped: not on a network drive, say,
    // or behind a junction. Worked out here, not asked of the cache, so that a wrong check there fails the tests.
    private static bool TemporaryDirectoryAllowsMapping()
    {
        if (!Environment.Is64BitProcess)
            return false;

        try
        {
            var path = Path.GetFullPath(Path.GetTempPath());
            if (new DriveInfo(path).DriveType is not (DriveType.Fixed or DriveType.Ram))
                return false;

            if (Path.DirectorySeparatorChar != '\\')
                return true;

            for (var folder = path; folder is not null; folder = Path.GetDirectoryName(folder))
            {
                if ((File.GetAttributes(folder) & FileAttributes.ReparsePoint) != 0)
                    return false;
            }

            return true;
        }
        catch (Exception e) when (e is ArgumentException or IOException or UnauthorizedAccessException or SecurityException)
        {
            return false;
        }
    }

    private static void CreateJunction(string link, string target)
    {
        using var process = Process.Start(new ProcessStartInfo("cmd.exe", $"/c mklink /J \"{link}\" \"{target}\"")
        {
            UseShellExecute = false,
            CreateNoWindow = true
        })!;
        process.WaitForExit();

        Assert.Equal(0, process.ExitCode);
    }

    [Theory]
    [InlineData(DriveType.Fixed, true)]
    [InlineData(DriveType.Ram, true)]
    [InlineData(DriveType.Network, false)]
    [InlineData(DriveType.Removable, false)]
    [InlineData(DriveType.CDRom, false)]
    [InlineData(DriveType.NoRootDirectory, false)]
    [InlineData(DriveType.Unknown, false)]
    public void ShouldMapFilesOnLocalDrivesOnly(DriveType driveType, bool expected)
    {
        Assert.Equal(expected, SharedStringsDiskCache.ShouldMap(Path.GetTempPath(), true, _ => driveType, _ => false));
    }

    [Fact]
    public void ShouldNotMapInA32BitProcess()
    {
        Assert.False(SharedStringsDiskCache.ShouldMap(Path.GetTempPath(), false, _ => DriveType.Fixed, _ => false));
    }

    // Any folder on the way to the directory may lead elsewhere, not only the directory itself
    [Fact]
    public void ShouldNotMapBehindALinkAnywhereOnThePath()
    {
        var directory = Path.Combine(Path.GetTempPath(), "one", "two");

        for (var linked = Path.GetFullPath(directory); linked is not null; linked = Path.GetDirectoryName(linked))
            Assert.False(SharedStringsDiskCache.ShouldMap(directory, true, _ => DriveType.Fixed, path => path == linked), linked);
    }

    [Theory]
    [InlineData(typeof(ArgumentException))] // what DriveInfo throws for a UNC path
    [InlineData(typeof(IOException))]
    [InlineData(typeof(UnauthorizedAccessException))]
    [InlineData(typeof(SecurityException))]
    public void ShouldNotMapWhenTheDriveOrAFolderCannotBeTold(Type exceptionType)
    {
        var exception = (Exception)Activator.CreateInstance(exceptionType)!;

        Assert.False(SharedStringsDiskCache.ShouldMap(Path.GetTempPath(), true, _ => throw exception, _ => false));
        Assert.False(SharedStringsDiskCache.ShouldMap(Path.GetTempPath(), true, _ => DriveType.Fixed, _ => throw exception));
    }

    // On Unix the root of every path is "/", whose file system may not be the one of the directory
    [Fact]
    public void ShouldAskForTheDriveOfTheDirectoryItself()
    {
        var asked = "";
        SharedStringsDiskCache.ShouldMap(".", true, path =>
        {
            asked = path;
            return DriveType.Fixed;
        }, _ => false);

        Assert.Equal(Path.GetFullPath("."), asked);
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

            Assert.Equal(0, cache.OpenMappingHandles); // nothing is left to the finalizer
            Assert.Throws<ObjectDisposedException>(() => cache[0]);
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

    public static TheoryData<int, Type> FailingFileAndException()
    {
        var data = new TheoryData<int, Type>();
        foreach (var failingFile in new[] { 1, 2, 3 })
        {
            data.Add(failingFile, typeof(IOException));
            data.Add(failingFile, typeof(UnauthorizedAccessException));
            data.Add(failingFile, typeof(NotSupportedException));
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(FailingFileAndException))]
    public void ReadsThroughTheFilesWhenOneCannotBeMapped(int failingFile, Type exceptionType)
    {
        var exception = (Exception)Activator.CreateInstance(exceptionType)!;
        var files = 0;

        AssertReadThroughTheFiles(file => ++files == failingFile ? throw exception : Map(file));
    }

    // A mapping that is too small for the file fails when the view of it is created. The two index files fit in
    // 4096 bytes, so the failure comes after they have been mapped.
    [Fact]
    public void ReadsThroughTheFilesWhenAViewCannotBeCreated()
    {
        AssertReadThroughTheFiles(_ => MemoryMappedFile.CreateNew(null, 4096));
    }

    [Fact]
    public void DoesNotHideOtherExceptionsFromMapping()
    {
        using var cache = new SharedStringsDiskCache(Path.GetTempPath(), true, _ => throw new InvalidOperationException("not a mapping failure"));
        cache[0] = "value";

        Assert.Throws<InvalidOperationException>(() => cache[0]);
    }

    private static void AssertReadThroughTheFiles(Func<FileStream, MemoryMappedFile> createMapping)
    {
        var values = Enumerable.Range(0, 10).Select(i => new string((char)('a' + i), 30_000)).ToArray();
        var directory = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), Path.GetRandomFileName()));
        try
        {
            using (var cache = new SharedStringsDiskCache(directory.FullName, true, createMapping))
            {
                for (var i = 0; i < values.Length; i++)
                    cache[i] = values[i];

                for (var i = values.Length - 1; i >= 0; i--)
                    Assert.Equal(values[i], cache[i]);

                Assert.Equal(0, cache.OpenMappingHandles); // what had been mapped before the failure is closed
            }

            Assert.Empty(directory.GetFiles());
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    private static MemoryMappedFile Map(FileStream file) =>
        MemoryMappedFile.CreateFromFile(file, null, 0, MemoryMappedFileAccess.Read, HandleInheritability.None, leaveOpen: true);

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
