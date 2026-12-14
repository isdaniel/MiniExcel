namespace MiniExcelLib.OpenXml.Templates;

internal partial class OpenXmlTemplate
{
    // The text of a row while it is rendered. The buffer is reused for each row and written to the worksheet as it is, so no string is
    // made of the row. It has what the renderer asks of a StringBuilder: append, cut back, insert and read a character.
    private sealed class RowBuffer
    {
        private char[] _chars = new char[1024];

        internal char[] Chars => _chars;

        internal int Length { get; set; }

        internal char this[int index] => _chars[index];

        internal RowBuffer Append(string? text)
        {
            if (string.IsNullOrEmpty(text))
                return this;

            Reserve(text!.Length);
            text.CopyTo(0, _chars, Length, text.Length);
            Length += text.Length;
            return this;
        }

        internal RowBuffer Append(int value)
        {
#if NET
            Reserve(11);
            value.TryFormat(_chars.AsSpan(Length), out var written);
            Length += written;
            return this;
#else
            return Append(value.ToString());
#endif
        }

        internal void Insert(int index, string text)
        {
            Reserve(text.Length);
            Array.Copy(_chars, index, _chars, index + text.Length, Length - index);
            text.CopyTo(0, _chars, index, text.Length);
            Length += text.Length;
        }

        internal string ToString(int start, int length) => new(_chars, start, length);

        public override string ToString() => new(_chars, 0, Length);

        private void Reserve(int additional)
        {
            if (Length + additional > _chars.Length)
                Array.Resize(ref _chars, Math.Max(Length + additional, _chars.Length * 2));
        }
    }

    // reused for the rows of the collections of a worksheet
    private readonly RowBuffer _rowBuffer = new();
}
