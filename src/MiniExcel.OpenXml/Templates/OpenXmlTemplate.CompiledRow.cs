namespace MiniExcelLib.OpenXml.Templates;

// A row of a collection is compiled once into literal text and holes, and each item is rendered by appending them.
// This replaces what used to run on the text of every item: the regex that replaces the placeholders, the regex that removes the
// empty values, and a dictionary with the value of every property of the item (https://github.com/mini-software/MiniExcel/issues/1088).
internal partial class OpenXmlTemplate
{
    private const string HeaderMarker = "@header";

    private enum SegmentKind : byte
    {
        Literal,
        RowIndex,       // {{$rowindex}}
        Member,         // {{items.Name}}: the member in Slot
        HeaderMember,   // @header{{items.Name}}: the member in Slot, or the marker itself when it has no value
        Nested,         // {{items.Address.City}}: Text is the key, Slot the member that it starts with
        ValueStart,     // before <v>: Slot is 1 in a cell with t="str"
        ValueContent,   // after the start tag of <v>
        ValueEnd,       // after </v>: Slot is the length of the end tag; the <v> is removed when it is blank
        CommentStart,   // after <!--
        CommentEnd,     // before -->: the comment must stay valid
        CdataStart,     // a CDATA section with placeholders is written as text, so only the position is kept
        CdataEnd,       // a text that is only white space needs the section to keep it
        Conditional     // @if ... @endif: Slot is the index of the block
    }

    private readonly struct Segment(SegmentKind kind, string? text = null, int slot = 0)
    {
        internal SegmentKind Kind { get; } = kind;
        internal string? Text { get; } = text;
        internal int Slot { get; } = slot;
    }

    // A line of "@if(Name > 3)", with the line that follows it; a null Condition is "@else".
    private sealed class ConditionalBranch(string[]? condition, Segment[] segments, bool isEmpty)
    {
        internal string[]? Condition { get; } = condition;
        internal Segment[] Segments { get; } = segments;
        // an empty line does not replace the block
        internal bool IsEmpty { get; } = isEmpty;
    }

    private sealed class ConditionalBlock(ConditionalBranch[] branches, Segment[] unmatched)
    {
        internal ConditionalBranch[] Branches { get; } = branches;
        internal Segment[] Unmatched { get; } = unmatched;
    }

    private sealed class CompiledRow(Segment[] segments, ConditionalBlock[] conditionals)
    {
        internal Segment[] Segments { get; } = segments;
        internal ConditionalBlock[] Conditionals { get; } = conditionals;
    }

    // What the placeholders of a row of a collection read: the members of the items, by the key that the placeholders use.
    private sealed class CollectionBinding
    {
        private struct SlotState
        {
            internal int RawStamp, DeclaredStamp, HoleStamp, NestedStamp;
            internal object? Raw;
            internal string? Declared, Hole;
            internal Dictionary<string, string>? Nested;
        }

        private readonly OpenXmlTemplate _template;
        private readonly XRowInfo _info;
        private readonly KeyValuePair<string, MemberInfo>[] _members;
        private readonly string[] _keys;
        private readonly Dictionary<string, int> _slotByKey = new(StringComparer.Ordinal);
        private readonly SlotState[] _slots;
        private int _stamp;
        private object? _item;
        private IDictionary<string, object?>? _dictionary;
        private DataRow? _dataRow;

        internal CollectionBinding(OpenXmlTemplate template, XRowInfo info)
        {
            _template = template;
            _info = info;
            _members = info.PropsMap is { } map ? [.. map] : [];
            _keys = new string[_members.Length];
            _slots = new SlotState[_members.Length];

            for (var i = 0; i < _members.Length; i++)
            {
                _keys[i] = string.Concat(info.IEnumerablePropName, ".", _members[i].Key);
                _slotByKey[_keys[i]] = i;
            }
        }

        internal int Count => _members.Length;
        internal string Key(int slot) => _keys[slot];

        // The members that a header is made of: those whose placeholders the text of the row has (as the keys appear in it).
        internal int[] GetHeaderSlots(string rowText)
        {
            var slots = new List<int>();
            for (var i = 0; i < _keys.Length; i++)
            {
                if (rowText.Contains(_keys[i]))
                    slots.Add(i);
            }

            return [.. slots];
        }
        internal bool TryGetSlot(string key, out int slot) => _slotByKey.TryGetValue(key, out slot);

        // a key below a member, such as items.Address.City
        internal bool TryGetNestedSlot(string key, out int slot)
        {
            slot = -1;
            for (var i = 0; i < _keys.Length; i++)
            {
                if (key.Length > _keys[i].Length && key[_keys[i].Length] == '.' &&
                    key.StartsWith(_keys[i], StringComparison.Ordinal) && (slot < 0 || _keys[i].Length > _keys[slot].Length))
                    slot = i;
            }

            return slot >= 0;
        }

        // the value of a member that the condition of an @if reads, by the name of the member
        internal object? GetConditionValue(string name)
        {
            if (_info.IsDictionary)
                return _dictionary![name];

            if (_info.IsDataTable)
                return _dataRow![name];

            var prop = _info.PropsMap[name];
            return prop.PropertyInfoOrFieldInfo switch
            {
                PropertyInfoOrFieldInfo.PropertyInfo => prop.PropertyInfo.GetValue(_item),
                PropertyInfoOrFieldInfo.FieldInfo => prop.FieldInfo.GetValue(_item),
                _ => string.Empty
            };
        }

        internal void Bind(object? item)
        {
            _stamp++;
            _item = item;
            _dictionary = item as IDictionary<string, object?>;
            _dataRow = item as DataRow;
        }

        // null where nothing is replaced: a null item, a missing key, a null value
        private object? GetRaw(int slot)
        {
            if (_item is null)
                return null;

            ref var state = ref _slots[slot];
            if (state.RawStamp == _stamp)
                return state.Raw;

            var member = _members[slot];
            object? raw;
            if (_info.IsDictionary)
                raw = _dictionary!.TryGetValue(member.Key, out var value) ? value : null;
            else if (_info.IsDataTable)
                raw = _dataRow![member.Key];
            else if (member.Value.PropertyInfoOrFieldInfo == PropertyInfoOrFieldInfo.FieldInfo)
                raw = member.Value.FieldInfo.GetValue(_item);
            else
                raw = member.Value.PropertyInfo.GetValue(_item);

            state.RawStamp = _stamp;
            state.Raw = raw;
            return raw;
        }

        // The value formatted as its member is declared: it is what @header and the header of a group use.
        internal string? GetDeclared(int slot)
        {
            if (GetRaw(slot) is not { } raw)
                return null;

            ref var state = ref _slots[slot];
            if (state.DeclaredStamp == _stamp)
                return state.Declared;

            var member = _members[slot].Value;
            state.DeclaredStamp = _stamp;
            return state.Declared = _template.GetFormattedValueWithImages(member.PropertyInfo, raw, member.UnderlyingMemberType);
        }

        // The value of {{items.Name}}: formatted for the type that the value has, which can differ from the declared one (object).
        internal string? GetHole(int slot)
        {
            if (GetRaw(slot) is not { } raw)
                return null;

            ref var state = ref _slots[slot];
            if (state.HoleStamp == _stamp)
                return state.Hole;

            var member = _members[slot].Value;
            var type = raw.GetType();
            state.HoleStamp = _stamp;
            return state.Hole = raw is byte[] || type == member.UnderlyingMemberType
                ? GetDeclared(slot)
                : _template.GetFormattedValueWithImages(member.PropertyInfo, raw, type);
        }

        // The value of {{items.Address.City}}: the members of the value are flattened the first time that one of them is read.
        internal string? GetNested(int slot, string key)
        {
            if (GetRaw(slot) is not { } raw || raw is byte[])
                return null;

            ref var state = ref _slots[slot];
            if (state.NestedStamp != _stamp)
            {
                state.Nested ??= [];
                state.Nested.Clear();
                state.NestedStamp = _stamp;
                _template.FlattenAndFormatValues(state.Nested, _keys[slot], raw, _template._configuration.RecursivePropertiesMaxDepth, _members[slot].Value.PropertyInfo);
            }

            return state.Nested!.TryGetValue(key, out var value) ? value : null;
        }
    }

    private sealed class CompiledRows(CompiledRow first, CompiledRow rest)
    {
        // the first item gets the row as the template has it, the others the row without the values that are not placeholders (#771)
        internal CompiledRow First { get; } = first;
        internal CompiledRow Rest { get; } = rest;
    }

    // Null when the text of the row has something that the segments cannot follow, then the text is searched for each item.
    private static CompiledRows? CompileCollectionRows(CollectionBinding binding, string rowStartTag, string rowEndTag, string firstContent, string restContent)
    {
        var first = RowCompiler.Compile(rowStartTag + " r=\"{{$rowindex}}\">" + firstContent + rowEndTag, binding);
        var rest = first is null ? null : RowCompiler.Compile(rowStartTag + " r=\"{{$rowindex}}\">" + restContent + rowEndTag, binding);
        return first is null || rest is null ? null : new CompiledRows(first, rest);
    }

    // The cells that the compiler follows are those of the namespace of the worksheet, as the reader of the empty values requires.
    private static bool CanCompileRow(XElement row) =>
        row.Elements().All(e => e.Name.LocalName != "c" || e.Name == SpreadsheetNs + "c");

    // Splits the text of a row into segments. The placeholders are found as the regex of TemplatePattern finds them, and the
    // structure of the row is followed so that what has to be decided from the output of a cell is decided here, once.
    private sealed class RowCompiler
    {
        private readonly string _text;
        private readonly CollectionBinding _binding;
        private readonly bool _isFragment;
        private readonly List<Segment> _segments = [];
        private readonly List<ConditionalBlock> _conditionals = [];
        private int _literalStart;
        private bool _escapeLiterals;

        // 1 inside the row, 2 inside a cell, 3 inside a child of a cell
        private int _depth;
        private bool _cellIsString;
        private bool _inValue;
        private bool _valueIsString;

        private int _conditionalStart = -1;
        private int _conditionalEnd;

        internal RowCompiler(string text, CollectionBinding binding, bool isFragment)
        {
            _text = text;
            _binding = binding;
            _isFragment = isFragment;
        }

        internal static CompiledRow? Compile(string text, CollectionBinding binding)
        {
            var compiler = new RowCompiler(text, binding, isFragment: false);
            return compiler.Compile(out var row) ? row : null;
        }

        internal bool Compile(out CompiledRow row)
        {
            row = null!;
            if (!_isFragment && !FindConditional())
                return false;

            if (!Scan() || _depth != 0 && !_isFragment)
                return false;

            Flush(_text.Length);
            row = new CompiledRow([.. _segments], [.. _conditionals]);
            return true;
        }

        internal Segment[] CompileFragment()
        {
            Scan();
            Flush(_text.Length);
            return [.. _segments];
        }

        // The block is found in the whole text, as it was when its text was edited: from the first @if to the first @endif.
        private bool FindConditional()
        {
            var ifIndex = _text.IndexOf("@if", StringComparison.Ordinal);
            var endIfIndex = _text.IndexOf("@endif", StringComparison.Ordinal);
            if (ifIndex < 0 || endIfIndex < 0)
                return true;

            if (endIfIndex < ifIndex)
                return false;

            _conditionalStart = ifIndex;
            _conditionalEnd = endIfIndex + "@endif".Length;
            // a block that holds markup would change the cells that follow it
            return _text.IndexOfAny(['<', '>'], ifIndex, _conditionalEnd - ifIndex) < 0;
        }

        private bool Scan()
        {
            var i = 0;
            while (i < _text.Length)
            {
                if (_conditionalStart >= 0 && i >= _conditionalStart)
                {
                    if (i != _conditionalStart)
                        return false;

                    if (!AddConditional())
                        return false;

                    i = _literalStart = _conditionalEnd;
                    _conditionalStart = -1;
                    continue;
                }

                var c = _text[i];
                if (c == '{')
                {
                    if (TryMatchPlaceholder(_text, i, _text.Length, allowMarkup: false, out var end))
                    {
                        AddHole(i, end);
                        i = end;
                    }
                    else
                    {
                        i++;
                    }

                    continue;
                }

                if (c != '<')
                {
                    i++;
                    continue;
                }

                if (!ScanMarkup(ref i))
                    return false;
            }

            return true;
        }

        private bool ScanMarkup(ref int i)
        {
            if (At(i, "<!--"))
            {
                var close = _text.IndexOf("-->", i + 4, StringComparison.Ordinal);
                if (close < 0)
                    return false;

                ScanComment(i, close);
                i = close + 3;
                return true;
            }

            if (At(i, "<![CDATA["))
            {
                var close = _text.IndexOf("]]>", i + 9, StringComparison.Ordinal);
                if (close < 0)
                    return false;

                ScanCdata(i, close);
                i = close + 3;
                return true;
            }

            if (At(i, "<?"))
            {
                var close = _text.IndexOf("?>", i + 2, StringComparison.Ordinal);
                if (close < 0)
                    return false;

                ScanHoles(i + 2, close, allowMarkup: true);
                i = close + 2;
                return true;
            }

            return ScanTag(ref i);
        }

        private bool At(int index, string token) => string.CompareOrdinal(_text, index, token, 0, token.Length) == 0;

        // the text of a comment is checked again when it has holes: its value must not end the comment
        private void ScanComment(int start, int close)
        {
            var contentStart = start + 4;
            if (_text.IndexOf("{{", contentStart, close - contentStart, StringComparison.Ordinal) < 0)
                return;

            Flush(contentStart);
            _segments.Add(new Segment(SegmentKind.CommentStart));
            ScanHoles(contentStart, close, allowMarkup: true);
            Flush(close);
            _segments.Add(new Segment(SegmentKind.CommentEnd));
        }

        // A section with placeholders other than the row index is written as text: its placeholders hold escaped values.
        private void ScanCdata(int start, int close)
        {
            var contentStart = start + 9;
            if (!HasPlaceholderOtherThanRowIndex(contentStart, close))
            {
                ScanHoles(contentStart, close, allowMarkup: true);
                return;
            }

            Flush(start);
            _segments.Add(new Segment(SegmentKind.CdataStart));
            _literalStart = contentStart;
            _escapeLiterals = true;
            ScanHoles(contentStart, close, allowMarkup: true);
            Flush(close);
            _escapeLiterals = false;
            _segments.Add(new Segment(SegmentKind.CdataEnd));
            _literalStart = close + 3;
        }

        private bool HasPlaceholderOtherThanRowIndex(int from, int to)
        {
            for (var i = from; i < to; i++)
            {
                if (_text[i] == '{' && TryMatchPlaceholder(_text, i, to, allowMarkup: true, out var end))
                {
                    if (!IsRowIndex(i, end))
                        return true;

                    i = end - 1;
                }
            }

            return false;
        }

        private bool IsRowIndex(int start, int end) =>
            end - start == "{{$rowindex}}".Length && At(start, "{{$rowindex}}");

        private void ScanHoles(int from, int to, bool allowMarkup)
        {
            for (var i = from; i < to; i++)
            {
                if (_text[i] == '{' && TryMatchPlaceholder(_text, i, to, allowMarkup, out var end))
                {
                    AddHole(i, end);
                    i = end - 1;
                }
            }
        }

        private bool ScanTag(ref int i)
        {
            var tagEnd = FindTagEnd(i);
            if (tagEnd < 0)
                return false;

            var isEndTag = _text[i + 1] == '/';
            var selfClosing = !isEndTag && _text[tagEnd - 1] == '/';
            var local = GetLocalName(i + (isEndTag ? 2 : 1));

            if (isEndTag)
            {
                if (_inValue && _depth == 3 && local == "v")
                {
                    Flush(i);
                    _segments.Add(new Segment(SegmentKind.Literal, _text.Substring(i, tagEnd + 1 - i)));
                    _segments.Add(new Segment(SegmentKind.ValueEnd, null, tagEnd + 1 - i));
                    _literalStart = tagEnd + 1;
                    _inValue = false;
                }

                _depth--;
                i = tagEnd + 1;
                return true;
            }

            if (_depth == 1 && local == "c")
            {
                // the references of the cells are the only holes that the start tag of a cell may have
                if (_text.Substring(i, tagEnd + 1 - i).Replace("{{$rowindex}}", string.Empty).Contains("{{"))
                    return false;

                _cellIsString = _text.IndexOf(" t=\"" + ExcelDataTypes.CalculatedString + "\"", i, tagEnd - i, StringComparison.Ordinal) >= 0;
            }

            if (_depth == 2 && local == "v" && !selfClosing && IsPlainValueTag(i, tagEnd))
            {
                if (_text.IndexOf("{{", i, tagEnd - i, StringComparison.Ordinal) >= 0)
                    return false;

                Flush(i);
                _segments.Add(new Segment(SegmentKind.ValueStart, null, _cellIsString ? 1 : 0));
                Flush(tagEnd + 1);
                _segments.Add(new Segment(SegmentKind.ValueContent));
                _inValue = true;
            }
            else
            {
                ScanHoles(i, tagEnd + 1, allowMarkup: false);
            }

            if (!selfClosing)
                _depth++;

            i = tagEnd + 1;
            return true;
        }

        // the '>' that ends the tag: the values of the attributes can hold one when they are not escaped
        private int FindTagEnd(int start)
        {
            var quote = '\0';
            for (var i = start + 1; i < _text.Length; i++)
            {
                var c = _text[i];
                if (quote != '\0')
                {
                    if (c == quote)
                        quote = '\0';
                }
                else if (c is '"' or '\'')
                {
                    quote = c;
                }
                else if (c == '>')
                {
                    return i;
                }
            }

            return -1;
        }

        private string GetLocalName(int nameStart)
        {
            var end = nameStart;
            while (end < _text.Length && _text[end] is not ('>' or '/' or ' ' or '\t' or '\r' or '\n'))
                end++;

            var colon = _text.LastIndexOf(':', end - 1, end - nameStart);
            return _text.Substring(colon >= nameStart ? colon + 1 : nameStart, end - (colon >= nameStart ? colon + 1 : nameStart));
        }

        // a <v> that holds nothing but its value: namespace declarations are the only attributes that it can have
        private bool IsPlainValueTag(int start, int end)
        {
            var i = start + 1;
            while (i < end && _text[i] is not (' ' or '\t' or '\r' or '\n'))
                i++;

            while (i < end)
            {
                while (i < end && _text[i] is ' ' or '\t' or '\r' or '\n')
                    i++;

                if (i >= end)
                    return true;

                if (!At(i, "xmlns"))
                    return false;

                var equals = _text.IndexOf('=', i, end - i);
                if (equals < 0 || equals + 1 >= end || _text[equals + 1] != '"')
                    return false;

                var closing = _text.IndexOf('"', equals + 2, end - equals - 2);
                if (closing < 0)
                    return false;

                i = closing + 1;
            }

            return true;
        }

        private void Flush(int end)
        {
            if (end > _literalStart)
            {
                var literal = _text.Substring(_literalStart, end - _literalStart);
                _segments.Add(new Segment(SegmentKind.Literal, _escapeLiterals ? System.Security.SecurityElement.Escape(literal) : literal));
            }

            _literalStart = Math.Max(_literalStart, end);
        }

        // start is the index of "{{" and end the index after "}}"
        private void AddHole(int start, int end)
        {
            var key = _text.Substring(start + 2, end - 2 - (start + 2));
            if (key == "$rowindex")
            {
                Flush(start);
                _segments.Add(new Segment(SegmentKind.RowIndex));
            }
            else if (_binding.TryGetSlot(key, out var slot))
            {
                var header = start - _literalStart >= HeaderMarker.Length && string.CompareOrdinal(_text, start - HeaderMarker.Length, HeaderMarker, 0, HeaderMarker.Length) == 0;
                Flush(header ? start - HeaderMarker.Length : start);
                _segments.Add(new Segment(header ? SegmentKind.HeaderMember : SegmentKind.Member, null, slot));
            }
            else
            {
                Flush(start);
                // a placeholder that nothing in the item answers to is left out
                if (_binding.TryGetNestedSlot(key, out slot))
                    _segments.Add(new Segment(SegmentKind.Nested, key, slot));
            }

            _literalStart = end;
        }

        private bool AddConditional()
        {
            Flush(_conditionalStart);

            var extract = _text.Substring(_conditionalStart, _conditionalEnd - _conditionalStart);
            var lines = extract.Split('\n');
            var branches = new List<ConditionalBranch>();

            for (var i = 0; i < lines.Length; i++)
            {
                if (lines[i].Contains("@if") || lines[i].Contains("@elseif"))
                {
                    if (i + 1 >= lines.Length)
                        return false;

                    // The line comes from the cell XML, where ">" and "<" are stored as "&gt;" and "&lt;"
                    var condition = System.Net.WebUtility.HtmlDecode(lines[i])
                        .Replace("@elseif(", "")
                        .Replace("@if(", "")
                        .Replace(")", "")
                        .Split(' ');

                    branches.Add(new ConditionalBranch(condition, new RowCompiler(lines[i + 1], _binding, isFragment: true).CompileFragment(), lines[i + 1].Length == 0));
                }
                else if (lines[i].Contains("@else"))
                {
                    if (i + 1 >= lines.Length)
                        return false;

                    branches.Add(new ConditionalBranch(null, new RowCompiler(lines[i + 1], _binding, isFragment: true).CompileFragment(), lines[i + 1].Length == 0));
                    break;
                }
            }

            _conditionals.Add(new ConditionalBlock([.. branches], new RowCompiler(extract, _binding, isFragment: true).CompileFragment()));
            _segments.Add(new Segment(SegmentKind.Conditional, null, _conditionals.Count - 1));
            return true;
        }
    }

    // The placeholder that TemplatePattern describes (allowMarkup: LiteralTemplatePattern): "{{" at start, then anything up to "}}"
    // that has no line break and no markup, where a single '}' belongs to the expression. Ends at the index after "}}".
    private static bool TryMatchPlaceholder(string text, int start, int limit, bool allowMarkup, out int end)
    {
        end = 0;
        if (start + 1 >= limit || text[start + 1] != '{')
            return false;

        for (var i = start + 2; i < limit; i++)
        {
            var c = text[i];
            if (c == '}')
            {
                if (i + 1 < limit && text[i + 1] == '}')
                {
                    end = i + 2;
                    return true;
                }
            }
            else if (c == '\n' || (!allowMarkup && c is '<' or '>'))
            {
                return false;
            }
        }

        return false;
    }


    // where the segments of a row that are still open began, in the output
    private struct RenderState
    {
        internal int ValueStart, ContentStart, CommentStart, CdataStart;
        internal bool ValueIsString;
    }

    private static void RenderRow(CompiledRow row, CollectionBinding binding, StringBuilder output, int rowIndex, bool isNullItem)
    {
        var state = new RenderState();
        RenderSegments(row, row.Segments, binding, output, rowIndex, isNullItem, ref state);
    }

    private static void RenderSegments(CompiledRow row, Segment[] segments, CollectionBinding binding, StringBuilder output, int rowIndex, bool isNullItem, ref RenderState state)
    {
        foreach (var segment in segments)
        {
            switch (segment.Kind)
            {
                case SegmentKind.Literal:
                    output.Append(segment.Text);
                    break;
                case SegmentKind.RowIndex:
                    output.Append(rowIndex);
                    break;
                case SegmentKind.Member:
                    output.Append(binding.GetHole(segment.Slot));
                    break;
                case SegmentKind.HeaderMember:
                    output.Append(binding.GetDeclared(segment.Slot) ?? HeaderMarker);
                    break;
                case SegmentKind.Nested:
                    output.Append(binding.GetNested(segment.Slot, segment.Text!));
                    break;
                case SegmentKind.ValueStart:
                    state.ValueStart = output.Length;
                    state.ValueIsString = segment.Slot == 1;
                    break;
                case SegmentKind.ValueContent:
                    state.ContentStart = output.Length;
                    break;
                case SegmentKind.ValueEnd:
                    // The value of a cell that holds nothing is left out; the value of a string keeps the white space that it has.
                    // A null item has nothing to leave out: its placeholders are replaced by empty text only.
                    if (!isNullItem)
                    {
                        var length = output.Length - segment.Slot - state.ContentStart;
                        if (state.ValueIsString ? length == 0 : IsBlank(output, state.ContentStart, length))
                            output.Length = state.ValueStart;
                    }
                    break;
                case SegmentKind.CommentStart:
                    state.CommentStart = output.Length;
                    break;
                case SegmentKind.CommentEnd:
                    if (HasInvalidCommentText(output, state.CommentStart))
                        throw new XmlException("A template replacement produced an invalid XML comment.");
                    break;
                case SegmentKind.CdataStart:
                    state.CdataStart = output.Length;
                    break;
                case SegmentKind.CdataEnd:
                    // Readers that skip whitespace would lose a whitespace-only value outside CDATA.
                    if (output.Length > state.CdataStart && IsBlank(output, state.CdataStart, output.Length - state.CdataStart))
                    {
                        output.Insert(state.CdataStart, "<![CDATA[");
                        output.Append("]]>");
                    }
                    break;
                case SegmentKind.Conditional:
                    RenderConditional(row, row.Conditionals[segment.Slot], binding, output, rowIndex, isNullItem, ref state);
                    break;
            }
        }
    }

    // The first branch whose condition holds replaces the block; when none does, or the line is empty, the block stays as it is.
    private static void RenderConditional(CompiledRow row, ConditionalBlock block, CollectionBinding binding, StringBuilder output, int rowIndex, bool isNullItem, ref RenderState state)
    {
        foreach (var branch in block.Branches)
        {
            if (branch.Condition is { } condition && !EvaluateStatement(binding.GetConditionValue(condition[0]), condition[1], condition[2]))
                continue;

            if (!branch.IsEmpty)
            {
                RenderSegments(row, branch.Segments, binding, output, rowIndex, isNullItem, ref state);
                return;
            }

            break;
        }

        RenderSegments(row, block.Unmatched, binding, output, rowIndex, isNullItem, ref state);
    }

    private static bool IsBlank(StringBuilder text, int start, int length)
    {
        for (var i = start; i < start + length; i++)
        {
            if (!char.IsWhiteSpace(text[i]))
                return false;
        }

        return true;
    }

    // a comment cannot hold "--" or end with "-"
    private static bool HasInvalidCommentText(StringBuilder text, int start)
    {
        for (var i = start; i < text.Length; i++)
        {
            if (text[i] == '-' && (i + 1 == text.Length || text[i + 1] == '-'))
                return true;
        }

        return false;
    }
}
