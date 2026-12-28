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

using System.Buffers.Binary;

namespace Apache.Luovell.OpenXml.Tests.Helpers;

/// <summary>
/// Reads how every entry of a zip file was compressed, straight from the central directory,
/// because <see cref="ZipArchiveEntry"/> does not expose the compression method or level.
/// </summary>
internal static class ZipEntryCompression
{
    private const uint EndOfCentralDirectorySignature = 0x06054b50;
    private const uint CentralDirectoryHeaderSignature = 0x02014b50;

    // Bits 1 and 2 of the general purpose flag carry the deflate level (normal, maximum, fast, super fast).
    private const ushort DeflateLevelBits = 0x0006;

    /// <param name="Method">The compression method: 0 is stored, 8 is deflate.</param>
    /// <param name="LevelBits">The deflate level bits of the general purpose flag.</param>
    internal readonly record struct Info(ushort Method, ushort LevelBits);

    // The fields of a zip file are little-endian whatever the byte order of the machine reading it is.
    private static ushort UInt16At(byte[] zip, int offset) => BinaryPrimitives.ReadUInt16LittleEndian(zip.AsSpan(offset));
    private static uint UInt32At(byte[] zip, int offset) => BinaryPrimitives.ReadUInt32LittleEndian(zip.AsSpan(offset));

    public static Dictionary<string, Info> Read(byte[] zip)
    {
        var eocd = -1;
        for (var i = zip.Length - 22; i >= 0; i--)
        {
            if (UInt32At(zip, i) == EndOfCentralDirectorySignature)
            {
                eocd = i;
                break;
            }
        }
        Assert.True(eocd >= 0, "The end of central directory record was not found");

        var entryCount = UInt16At(zip, eocd + 10);
        var offset = (int)UInt32At(zip, eocd + 16);

        var entries = new Dictionary<string, Info>();
        for (var n = 0; n < entryCount; n++)
        {
            Assert.Equal(CentralDirectoryHeaderSignature, UInt32At(zip, offset));

            var flags = UInt16At(zip, offset + 8);
            var method = UInt16At(zip, offset + 10);
            var nameLength = UInt16At(zip, offset + 28);
            var extraLength = UInt16At(zip, offset + 30);
            var commentLength = UInt16At(zip, offset + 32);
            var name = Encoding.UTF8.GetString(zip, offset + 46, nameLength);

            entries.Add(name, new Info(method, (ushort)(flags & DeflateLevelBits)));
            offset += 46 + nameLength + extraLength + commentLength;
        }

        return entries;
    }

    /// <summary>
    /// What System.IO.Compression itself writes for <paramref name="level"/> on the runtime running the tests.
    /// The level is only recorded from .NET 9 on, so on .NET 8 Fastest and Optimal look the same here.
    /// </summary>
    private static Info Probe(CompressionLevel level)
    {
        using var stream = new MemoryStream();
        using (var archive = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true))
        {
            using var entryStream = archive.CreateEntry("probe.txt", level).Open();
            var content = Encoding.UTF8.GetBytes(string.Concat(Enumerable.Repeat("<c r=\"A1\"><v>Hello World</v></c>", 4096)));
            entryStream.Write(content, 0, content.Length);
        }

        return Read(stream.ToArray()).Values.Single();
    }

    /// <summary>
    /// Fails, listing the entries, if any entry of <paramref name="zip"/> was not compressed the way <paramref name="expected"/> is.
    /// </summary>
    public static void AssertAllCompressedAs(byte[] zip, CompressionLevel expected)
        => AssertCompressedAs(zip, _ => expected);

    /// <summary>
    /// Fails, listing the entries, if any entry of <paramref name="zip"/> was not compressed the way
    /// <paramref name="expectedLevelOf"/> says for its name, or if <paramref name="zip"/> has no entries at all.
    /// </summary>
    public static void AssertCompressedAs(byte[] zip, Func<string, CompressionLevel> expectedLevelOf)
    {
        var entries = Read(zip);
        Assert.NotEmpty(entries);

        var probes = new Dictionary<CompressionLevel, Info>();
        var mismatches = new List<string>();
        foreach (var (name, actual) in entries)
        {
            var level = expectedLevelOf(name);
            if (!probes.TryGetValue(level, out var expected))
                probes[level] = expected = Probe(level);

            if (actual != expected)
                mismatches.Add($"{name}: method {actual.Method}, level bits {actual.LevelBits}, expected {level} (method {expected.Method}, level bits {expected.LevelBits})");
        }

        Assert.True(mismatches.Count == 0,
            $"Some entries were not compressed at the expected level:{Environment.NewLine}{string.Join(Environment.NewLine, mismatches)}");
    }
}
