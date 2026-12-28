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

namespace Apache.Luovell.OpenXml.Helpers;

internal static class ThrowHelper
{
    private static readonly byte[] ZipArchiveHeader = [0x50, 0x4B];
    private static readonly char[] InvalidSheetNameCharacters = ['\\', '/', '?', '*', '[', ']'];
    private const int ExcelMaxSheetNameLength = 31;
    
    internal static void ThrowIfInvalidOpenXml(Stream stream)
    {
        var probe = new byte[8];
        stream.Seek(0, SeekOrigin.Begin);
        var read = stream.Read(probe, 0, probe.Length);
        if (read != probe.Length)
            throw new InvalidDataException("The file/stream does not contain enough data to be processed.");
            
        stream.Seek(0, SeekOrigin.Begin);

        // OpenXml format can be any ZIP archive
        if (!probe.StartsWith(ZipArchiveHeader))
            throw new InvalidDataException("The file is not a valid OpenXml document.");
    }

    internal static void ThrowIfInvalidSheetName(string? sheetName)
    {
        if (string.IsNullOrEmpty(sheetName))
            throw new ArgumentException("Sheet names cannot be empty");

        if (sheetName.Length > ExcelMaxSheetNameLength)
            throw new ArgumentException("Sheet names must be less than 31 characters");

        if (sheetName.Intersect(InvalidSheetNameCharacters).Any())
            throw new ArgumentException($"Sheet names cannot contain any of the following characters: {string.Join(", ", InvalidSheetNameCharacters)}");
    }
}
