using System;
using Apache.Luovell.Common.Enums;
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
        public MiniWordPicture(string path, long width = 400, long height = 400)
        {
            Path = path;
            Width = width;
            Height= height;
        }

        public MiniWordPicture(byte[] bytes, Extension extension, long width = 400, long height = 400)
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

        /// <summary>
        ///     Unit is Pixel
        /// </summary>
        public long Width { get; set; }
        
        internal long Cx => Width * 9525;

        /// <summary>
        ///     Unit is Pixel
        /// </summary>
        public long Height { get; set; }

        //format resource from http://openxmltrix.blogspot.com/2011/04/updating-images-in-image-placeholde-and.html
        internal long Cy => Height * 9525;
    }
}