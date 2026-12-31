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
using Apache.Luovell.Common.Enums;
using Apache.Luovell.Core.Helpers;
using Apache.Luovell.Extensions;

namespace Apache.Luovell
{
    public enum MiniWordPictureWrappingType
    {
        Inline,
        Anchor
    }

    public class MiniWordPicture
    {
        public MiniWordPicture(string path, long width = 0, long height = 0)
        {
            Path = path;
            Width = width;
            Height = height;
        }

        public MiniWordPicture(byte[] bytes, Extension extension, long width = 0, long height = 0)
        {
            Bytes = bytes;
            Extension = extension.ToString().FirstCharacterToLower();

            Width = width;
            Height = height;
        }

        private string _extension;

        public MiniWordPictureWrappingType WrappingType { get; set; } = MiniWordPictureWrappingType.Inline;

        public bool BehindDoc { get; set; } = false;
        public bool AllowOverlap { get; set; } = false;
        public long HorizontalPositionOffset { get; set; } = 0;
        public long VerticalPositionOffset { get; set; } = 0;

        public string Path { get; set; }

        public string Extension
        {
            get
            {
                if (!string.IsNullOrWhiteSpace(_extension))
                    return _extension;

                if (Path != null)
                    return System.IO.Path.GetExtension(Path).ToUpperInvariant().Replace(".", "");

                return string.Empty;
            }
            set => _extension = value;
        }

        public byte[] Bytes { get; set; }

        /// <summary>Requested width in pixels. Zero selects automatic sizing when the picture is inserted.</summary>
        public long Width { get; set; }

        /// <summary>Requested height in pixels. Zero selects automatic sizing when the picture is inserted.</summary>
        public long Height { get; set; }

        internal void GetExtent(byte[] bytes, out long cx, out long cy)
        {
            const long emusPerPixel = 9525;
            const long defaultExtent = 400 * emusPerPixel;
            cx = checked(Width * emusPerPixel);
            cy = checked(Height * emusPerPixel);
            if (cx > 0 && cy > 0)
                return;

            var size = ImageSize.Read(bytes);
            if (!size.HasValue)
            {
                if (cx <= 0) cx = defaultExtent;
                if (cy <= 0) cy = defaultExtent;
                return;
            }

            // Scale in drawing units so a fractional pixel is rounded only once.
            var image = size.Value;
            if (cx <= 0 && cy <= 0)
                cx = Math.Min(image.Width * emusPerPixel, defaultExtent);

            if (cx > 0)
                cy = Scale(cx, image.Height, image.Width);
            else
                cx = Scale(cy, image.Width, image.Height);
        }

        private static long Scale(long extent, int numerator, int denominator)
            => Math.Max(1L, (long)Math.Round((decimal)extent * numerator / denominator));
    }
}