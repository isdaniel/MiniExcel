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

using System.Collections.ObjectModel;

namespace Apache.Luovell.OpenXml.Utils;

internal sealed partial class OpenXmlZip : IDisposable, IAsyncDisposable
{
    private bool _disposed;

    internal ZipArchive ZipFile { get; }
    internal Dictionary<string, ZipArchiveEntry> Entries { get; }
    internal ReadOnlyCollection<ZipArchiveEntry> EntryCollection { get; set; } = new([]);
    

    private OpenXmlZip(ZipArchive zipArchive,  Dictionary<string, ZipArchiveEntry> entries)
    {
        ZipFile = zipArchive;
        Entries = entries;
    }

    // todo: convert to ValueTask and create auxiliary methods to avoid generation of async state machine for framework versions lower than .NET 10
    [CreateSyncVersion]
    internal static async Task<OpenXmlZip> CreateAsync(Stream fileStream, ZipArchiveMode mode = ZipArchiveMode.Read, bool leaveOpen = false, Encoding? entryNameEncoding = null, bool isUpdateMode = true, CancellationToken cancellationToken = default)
    {
        entryNameEncoding ??= Encoding.UTF8;
        var zipFile = await ZipArchive.CreateAsync(fileStream, mode, leaveOpen, entryNameEncoding, cancellationToken).ConfigureAwait(false);

        if (!isUpdateMode)
            return new OpenXmlZip(zipFile, []);

        try
        {
            var entries = zipFile.Entries.ToDictionary(entry => entry.FullName.Replace('\\', '/'), entry => entry, StringComparer.OrdinalIgnoreCase);
            return new OpenXmlZip(zipFile, entries)
            {
                EntryCollection = zipFile.Entries
            };
        }
        catch (InvalidDataException ex)
        {
            throw new InvalidDataException("The file doesn't contain valid OpenXml data.", ex);
        }
    }

    public ZipArchiveEntry? GetEntry(string path) => Entries.GetValueOrDefault(path);


    public void Dispose()
    {
        if (!_disposed)
        {
            ZipFile.Dispose();
            _disposed = true;
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (!_disposed)
        {
#if NET10_0_OR_GREATER
            await ZipFile.DisposeAsync().ConfigureAwait(false);
#else
            ZipFile.Dispose();
#endif
            _disposed = true;
        }
    }
}
