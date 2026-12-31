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

namespace Apache.Luovell.Core.Helpers;

public static class ImageHelper
{
    private static readonly byte[] Bmp = [(byte)'B', (byte)'M'];
    private static readonly byte[] Gif = [(byte)'G', (byte)'I', (byte)'F'];
    private static readonly byte[] Png = [137, 80, 78, 71];
    private static readonly byte[] Tiff = [73, 73, 42];
    private static readonly byte[] Tiff2 = [77, 77, 42];
    private static readonly byte[] Jpeg = [255, 216, 255, 224];
    private static readonly byte[] Jpeg2 = [255, 216, 255, 225];
    
    public enum ImageFormat
    {
        Bmp,
        Jpg,
        Gif,
        Tiff,
        Png,
        Unknown
    }

    public static ImageFormat GetImageFormat(ReadOnlySpan<byte> bytes)
    {
        if (bytes.StartsWith(Bmp))
            return ImageFormat.Bmp;
        
        if (bytes.StartsWith(Gif))
            return ImageFormat.Gif;

        if (bytes.StartsWith(Png))
            return ImageFormat.Png;

        if (bytes.StartsWith(Tiff) || bytes.StartsWith(Tiff2))
            return ImageFormat.Tiff;

        if (bytes.StartsWith(Jpeg) || bytes.StartsWith(Jpeg2))
            return ImageFormat.Jpg;

        return ImageFormat.Unknown;
    }

    /// <summary>
    /// Reads the pixel dimensions of an image from its header. Returns <c>null</c> when the format is
    /// not recognised or the header is truncated.
    /// </summary>
    public static (int Width, int Height)? GetImageSize(byte[]? bytes)
    {
        var size = bytes is null ? null : ImageSize.Read(bytes);
        return size.HasValue ? (size.Value.Width, size.Value.Height) : null;
    }
}
