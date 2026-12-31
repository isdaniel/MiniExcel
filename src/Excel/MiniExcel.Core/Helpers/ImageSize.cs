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

using System;

namespace Apache.Luovell.Core.Helpers;

// Shared with MiniWord, including its .NET Framework 4.5 target.
internal readonly struct ImageSize
{
    private ImageSize(int width, int height)
    {
        Width = width;
        Height = height;
    }

    public int Width { get; }
    public int Height { get; }

    public static ImageSize? Read(byte[] bytes)
    {
        if (bytes.Length < 8)
            return null;

        if (bytes[0] == 137 && bytes[1] == 'P' && bytes[2] == 'N' && bytes[3] == 'G')
            return GetPngSize(bytes);

        if (bytes[0] == 'G' && bytes[1] == 'I' && bytes[2] == 'F')
            return GetGifSize(bytes);

        if (bytes[0] == 'B' && bytes[1] == 'M')
            return GetBmpSize(bytes);

        if (bytes[0] == 0xFF && bytes[1] == 0xD8 && bytes[2] == 0xFF)
            return GetJpegSize(bytes);

        if ((bytes[0] == 'I' && bytes[1] == 'I' && bytes[2] == 42 && bytes[3] == 0) ||
            (bytes[0] == 'M' && bytes[1] == 'M' && bytes[2] == 0 && bytes[3] == 42))
            return GetTiffSize(bytes);

        return null;
    }

    private static ImageSize? GetPngSize(byte[] bytes)
    {
        // 8-byte signature, 4-byte chunk length, then the "IHDR" chunk carrying width and height as
        // big-endian 32-bit integers.
        if (bytes.Length < 24 || bytes[12] != 'I' || bytes[13] != 'H' || bytes[14] != 'D' || bytes[15] != 'R')
            return null;

        var width = ReadInt32(bytes, 16, littleEndian: false);
        var height = ReadInt32(bytes, 20, littleEndian: false);
        return width > 0 && height > 0 ? new ImageSize(width, height) : null;
    }

    private static ImageSize? GetGifSize(byte[] bytes)
    {
        // Logical screen descriptor: width and height as little-endian 16-bit integers.
        if (bytes.Length < 10)
            return null;

        var width = ReadUInt16(bytes, 6, littleEndian: true);
        var height = ReadUInt16(bytes, 8, littleEndian: true);
        return width > 0 && height > 0 ? new ImageSize(width, height) : null;
    }

    private static ImageSize? GetBmpSize(byte[] bytes)
    {
        if (bytes.Length < 26)
            return null;

        // A BITMAPCOREHEADER stores 16-bit dimensions; the more common BITMAPINFOHEADER family uses
        // 32-bit ones, with a negative height meaning a top-down bitmap.
        if (ReadInt32(bytes, 14, littleEndian: true) == 12)
        {
            var coreWidth = ReadUInt16(bytes, 18, littleEndian: true);
            var coreHeight = ReadUInt16(bytes, 20, littleEndian: true);
            return coreWidth > 0 && coreHeight > 0 ? new ImageSize(coreWidth, coreHeight) : null;
        }

        var width = ReadInt32(bytes, 18, littleEndian: true);
        var height = Math.Abs((long)ReadInt32(bytes, 22, littleEndian: true));
        return width > 0 && height is > 0 and <= int.MaxValue ? new ImageSize(width, (int)height) : null;
    }

    private static ImageSize? GetJpegSize(byte[] bytes)
    {
        var index = 2;
        while (index <= bytes.Length - 9)
        {
            if (bytes[index] != 0xFF)
            {
                index++;
                continue;
            }

            var marker = bytes[index + 1];
            if (marker == 0xFF)
            {
                index++;
                continue;
            }

            // Standalone markers (RSTn, SOI, EOI, TEM) have no payload.
            if (marker == 0x01 || marker is >= 0xD0 and <= 0xD9)
            {
                index += 2;
                continue;
            }

            // Start of scan: any frame header would have been found before this point.
            if (marker == 0xDA)
                break;

            var segmentLength = ReadUInt16(bytes, index + 2, littleEndian: false);
            if (segmentLength < 2)
                break;

            // SOF0..SOF15, excluding DHT (C4), JPG (C8) and DAC (CC).
            var isFrameHeader = marker is >= 0xC0 and <= 0xCF and not (0xC4 or 0xC8 or 0xCC);
            if (isFrameHeader)
            {
                if (segmentLength < 7)
                    return null;

                var height = ReadUInt16(bytes, index + 5, littleEndian: false);
                var width = ReadUInt16(bytes, index + 7, littleEndian: false);
                return width > 0 && height > 0 ? new ImageSize(width, height) : null;
            }

            if (segmentLength > bytes.Length - index - 2)
                return null;

            index += 2 + segmentLength;
        }

        return null;
    }

    private static ImageSize? GetTiffSize(byte[] bytes)
    {
        var littleEndian = bytes[0] == 'I';
        var ifdOffset = ReadInt32(bytes, 4, littleEndian);

        // IFD offsets come straight from the file. Compare against bytes.Length - required rather than
        // computing offset + required, so a crafted offset near int.MaxValue cannot overflow the check.
        if (ifdOffset < 8 || ifdOffset > bytes.Length - 2)
            return null;

        var entryCount = ReadUInt16(bytes, ifdOffset, littleEndian);
        int? width = null;
        int? height = null;

        for (var i = 0; i < entryCount; i++)
        {
            // Each IFD entry takes 12 bytes. Compute the offset in 64-bit space so the bound check
            // cannot overflow for a crafted IFD offset or entry count.
            var entryOffset = (long)ifdOffset + 2 + ((long)i * 12);
            if (entryOffset > bytes.Length - 12)
                break;

            var entry = (int)entryOffset;
            var tag = ReadUInt16(bytes, entry, littleEndian);
            if (tag != 256 && tag != 257)
                continue;

            var fieldType = ReadUInt16(bytes, entry + 2, littleEndian);
            int value;
            if (fieldType == 3) // SHORT
                value = ReadUInt16(bytes, entry + 8, littleEndian);
            else if (fieldType == 4) // LONG
                value = ReadInt32(bytes, entry + 8, littleEndian);
            else
                continue;

            if (tag == 256)
                width = value;
            else
                height = value;
        }

        return width is > 0 && height is > 0 ? new ImageSize(width.Value, height.Value) : null;
    }

    private static int ReadInt32(byte[] bytes, int offset, bool littleEndian)
    {
        var first = ReadUInt16(bytes, offset, littleEndian);
        var second = ReadUInt16(bytes, offset + 2, littleEndian);
        return littleEndian ? first | (second << 16) : (first << 16) | second;
    }

    private static int ReadUInt16(byte[] bytes, int offset, bool littleEndian)
        => littleEndian
            ? bytes[offset] | (bytes[offset + 1] << 8)
            : (bytes[offset] << 8) | bytes[offset + 1];
}
