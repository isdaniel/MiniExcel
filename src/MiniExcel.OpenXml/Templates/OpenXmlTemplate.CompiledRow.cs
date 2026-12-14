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
        ImageStart,     // at the start of the text of a cell that can hold an image
        ImageEnd,       // the images that the text holds are anchored at the cell: Slot is the index of its column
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

    // A cell that holds a formula ("$=...") in the template: what the calculation chain needs to know of it.
    private readonly struct FormulaCell(string? reference, int index)
    {
        // the reference as the template has it, with the placeholder of the row index
        internal string? Reference { get; } = reference;
        // the position among the cells of the row, for a cell that has no reference
        internal int Index { get; } = index;
    }

    // The element of a cell that holds its text, which is where an image marker is looked for: Depth is the depth of its start
    // tag in the row (2 for a child of the cell, 3 for the child of that), 0 when the cell has none.
    private readonly struct CellText(int depth, int column)
    {
        internal int Depth { get; } = depth;
        internal int Column { get; } = column;
    }

    private sealed class CompiledRow(Segment[] segments, ConditionalBlock[] conditionals, FormulaCell[] formulas, int[] imageColumns, double rowHeight)
    {
        internal Segment[] Segments { get; } = segments;
        internal ConditionalBlock[] Conditionals { get; } = conditionals;
        internal FormulaCell[] Formulas { get; } = formulas;
        internal int[] ImageColumns { get; } = imageColumns;
        internal double RowHeight { get; } = rowHeight;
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

    // What a row of a collection is made of, for all the times that it is rendered (a group renders its rows once for each item).
    private sealed class CollectionRowPlan(bool canRemoveEmptyValuesDirectly, XElement notFirstRow, CollectionBinding binding, CompiledRows? rows, int[] headerSlots)
    {
        internal bool CanRemoveEmptyValuesDirectly { get; } = canRemoveEmptyValuesDirectly;
        internal XElement NotFirstRow { get; } = notFirstRow;
        internal CollectionBinding Binding { get; } = binding;
        // null when the text of the row cannot be followed: it is searched for the placeholders of each item then
        internal CompiledRows? Rows { get; } = rows;
        internal int[] HeaderSlots { get; } = headerSlots;
    }

    private readonly Dictionary<XRowInfo, CollectionRowPlan> _collectionRowPlans = [];

    private CollectionRowPlan GetCollectionRowPlan(XRowInfo rowInfo, XElement rowElement, bool isHeaderRow, string rowStartTag, string rowEndTag, string innerXml, string? addedRowPrefix, ScopedXmlSerializer serializer)
    {
        if (_collectionRowPlans.TryGetValue(rowInfo, out var plan))
            return plan;

        var canRemoveEmptyValuesDirectly = CanRemoveEmptyCellValuesDirectly(rowElement);

        // https://github.com/mini-software/MiniExcel/issues/771 Saving by template introduces unintended value replication in each row #771
        var notFirstRowElement = new XElement(rowElement);
        foreach (var cell in notFirstRowElement.Elements(SpreadsheetNs + "c"))
        {
            // Try <v> first (for t="n"/t="b" cells), then <is><t> (for t="inlineStr" cells)
            if (cell.Element(SpreadsheetNs + "v") is { } vTag)
            {
                if (!NonTemplateRegex.IsMatch(vTag.Value))
                    vTag.Value = string.Empty;
            }
            else
            {
                // Handle inline string cells
                var t = cell.Element(SpreadsheetNs + "is")?.Element(SpreadsheetNs + "t");
                if (t is not null && !NonTemplateRegex.IsMatch(t.Value))
                    t.Value = string.Empty;
            }
        }

        // A row that can be compiled is rendered from its segments, the text of any other is searched for each item.
        var binding = new CollectionBinding(this, rowInfo);
        var rows = canRemoveEmptyValuesDirectly && CanCompileRow(rowElement)
            ? CompileCollectionRows(binding, rowStartTag, rowEndTag, rowElement, notFirstRowElement, innerXml, addedRowPrefix, serializer)
            : null;
        var headerSlots = rows is not null && isHeaderRow ? binding.GetHeaderSlots(rowElement.Value) : [];

        return _collectionRowPlans[rowInfo] = new CollectionRowPlan(canRemoveEmptyValuesDirectly, notFirstRowElement, binding, rows, headerSlots);
    }

    // Null when the text of the row has something that the segments cannot follow, then the text is searched for each item.
    private CompiledRows? CompileCollectionRows(CollectionBinding binding, string rowStartTag, string rowEndTag, XElement rowElement, XElement restRowElement, string firstContent, string? addedRowPrefix, ScopedXmlSerializer serializer)
    {
        var first = CompileCollectionRow(binding, rowStartTag, rowEndTag, rowElement, firstContent, addedRowPrefix, serializer);
        var rest = first is null ? null : CompileCollectionRow(binding, rowStartTag, rowEndTag, restRowElement, SerializeRowContent(restRowElement, addedRowPrefix, serializer), addedRowPrefix, serializer);
        return first is null || rest is null ? null : new CompiledRows(first, rest);
    }

    private CompiledRow? CompileCollectionRow(CollectionBinding binding, string rowStartTag, string rowEndTag, XElement rowElement, string content, string? addedRowPrefix, ScopedXmlSerializer serializer)
    {
        // the formulas are cells of the template, not of the text that is rendered: they are converted here, once
        var formulas = ConvertFormulaCells(content, ref rowElement);
        if (formulas.Length != 0)
            content = SerializeRowContent(rowElement, addedRowPrefix, serializer);

        var texts = GetCellTexts(rowElement);
        if (texts is null)
            return null;

        return RowCompiler.Compile(rowStartTag + " r=\"{{$rowindex}}\">" + content + rowEndTag, binding, formulas, texts, GetRowHeight(rowElement));
    }

    // The cells that the compiler follows are those of the namespace of the worksheet, as the reader of the empty values requires.
    private static bool CanCompileRow(XElement row) =>
        row.Elements().All(e => e.Name.LocalName != "c" || e.Name == SpreadsheetNs + "c");

    // The text of each cell of the row, in the order of the cells. Null when a cell has a text that cannot be followed: the first
    // element that the cell has holds more elements, and so does the first of those, where a marker or a placeholder may be.
    private static CellText[]? GetCellTexts(XElement row)
    {
        var texts = new List<CellText>();
        foreach (var cell in row.Elements(SpreadsheetNs + "c"))
        {
            var depth = 0;
            if (cell.Elements().FirstOrDefault() is { } first)
            {
                depth = !first.HasElements ? 2 : first.Elements().First().HasElements ? -1 : 3;
                var cellRef = cell.Attribute("r")?.Value.Replace("{{$rowindex}}", "1");
                if (depth < 0 && (cell.Value.Contains("{{") || cell.Value.Contains(ImageMarkerPrefix)))
                    return null;

                if (!CellReferenceConverter.TryParseCellReference(cellRef, out var column, out _))
                    depth = 0;

                texts.Add(new CellText(depth, depth > 0 ? column : 0));
                continue;
            }

            texts.Add(new CellText(0, 0));
        }

        return [.. texts];
    }

    // Turns the cells that hold "$=..." into cells that hold a formula, in a copy of the row when there are any (the text is
    // rendered once for each item, a formula would have to be found again in it). The row becomes the copy, and the cells that
    // were converted are returned.
    private static FormulaCell[] ConvertFormulaCells(string content, ref XElement row)
    {
        if (!content.Contains("$="))
            return [];

        var copy = new XElement(row);
        var formulas = new List<FormulaCell>();
        var index = 1;
        foreach (var cell in copy.Descendants(SpreadsheetNs + "c"))
        {
            foreach (var str in cell.Elements(SpreadsheetNs + "is"))
            {
                if (str.Value.StartsWith("$="))
                {
                    // target: <c r="C8" s="3"><f>SUM(C2:C7)</f></c>
                    var fNode = new XElement(SpreadsheetNs + "f");
                    fNode.SetValue(str.Value[2..]);
                    str.AddBeforeSelf(fNode);
                    str.Remove();

                    // the cell no longer holds an inline string; keeping t="inlineStr" without the <is> tag is invalid
                    cell.Attribute("t")?.Remove();
                    formulas.Add(new FormulaCell(cell.Attribute("r")?.Value, index));
                }
            }

            index++;
        }

        if (formulas.Count != 0)
            row = copy;

        return [.. formulas];
    }

    // A row without a collection is written once, so what its cells hold is done on the template before it is serialized.
    private FormulaCell[] PrepareStaticRow(XElement row, int rowIndex, string? addedRowPrefix, ScopedXmlSerializer serializer, ref string content)
    {
        var prepared = row;
        var formulas = ConvertFormulaCells(content, ref prepared);

        if ((_pendingImages.Count != 0 || _capturedImages.Count != 0) && content.Contains(ImageMarkerPrefix))
        {
            if (ReferenceEquals(prepared, row))
                prepared = new XElement(row);

            CaptureImageMarkers(prepared, rowIndex.ToString());
        }

        if (!ReferenceEquals(prepared, row))
            content = SerializeRowContent(prepared, addedRowPrefix, serializer);

        return formulas;
    }

    private void RegisterFormulaCells(FormulaCell[] formulas, int rowIndex)
    {
        foreach (var formula in formulas)
        {
            // take the column from the cell's own reference — the running index is wrong for
            // sparse rows (cells without content are not emitted, so position != column)
            _calcChainCellRefs.Add(string.IsNullOrEmpty(formula.Reference)
                ? CellReferenceConverter.GetCellFromCoordinates(formula.Index, rowIndex)
                : formula.Reference!.Replace("{{$rowindex}}", rowIndex.ToString()));
        }
    }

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

        // The element of the current cell that holds its text, which is where an image can be found, and whether it is open.
        private readonly FormulaCell[] _formulas = [];
        private readonly CellText[] _texts = [];
        private readonly double _rowHeight;
        private readonly List<int> _imageColumns = [];
        private int _cellOrdinal;
        private CellText _cellText;
        private bool _textSeen;
        private bool _textOpen;
        private bool _textHasHole;
        private int _textSegment;
        private int _textDepth;

        internal RowCompiler(string text, CollectionBinding binding, bool isFragment)
        {
            _text = text;
            _binding = binding;
            _isFragment = isFragment;
        }

        private RowCompiler(string text, CollectionBinding binding, FormulaCell[] formulas, CellText[] texts, double rowHeight)
            : this(text, binding, isFragment: false)
        {
            _formulas = formulas;
            _texts = texts;
            _rowHeight = rowHeight;
        }

        internal static CompiledRow? Compile(string text, CollectionBinding binding, FormulaCell[] formulas, CellText[] texts, double rowHeight)
        {
            var compiler = new RowCompiler(text, binding, formulas, texts, rowHeight);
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
            row = new CompiledRow([.. _segments], [.. _conditionals], _formulas, [.. _imageColumns], _rowHeight);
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
                if (_textOpen && _depth == _textDepth + 1)
                {
                    Flush(i);
                    CloseText();
                }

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
                _cellText = _cellOrdinal < _texts.Length ? _texts[_cellOrdinal] : default;
                _cellOrdinal++;
                _textSeen = false;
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

            if (!selfClosing && !_textSeen && _cellText.Depth > 0 && _cellText.Depth == _depth)
                OpenText(tagEnd);

            if (!selfClosing)
                _depth++;

            i = tagEnd + 1;
            return true;
        }

        // The content of the element that holds the text of the cell is where an image is found, when it has a placeholder or a marker.
        private void OpenText(int tagEnd)
        {
            _textSeen = true;
            Flush(tagEnd + 1);
            _textSegment = _segments.Count;
            _segments.Add(new Segment(SegmentKind.ImageStart));
            _textOpen = true;
            _textHasHole = false;
            _textDepth = _depth;
        }

        private void CloseText()
        {
            _textOpen = false;
            if (_textHasHole)
            {
                _imageColumns.Add(_cellText.Column);
                _segments.Add(new Segment(SegmentKind.ImageEnd, null, _imageColumns.Count - 1));
            }
            else
            {
                // the text is as the template has it: no image can come of it
                _segments.RemoveAt(_textSegment);
            }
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
                _textHasHole |= _textOpen && literal.Contains(ImageMarkerPrefix);
                _segments.Add(new Segment(SegmentKind.Literal, _escapeLiterals ? System.Security.SecurityElement.Escape(literal) : literal));
            }

            _literalStart = Math.Max(_literalStart, end);
        }

        // start is the index of "{{" and end the index after "}}"
        private void AddHole(int start, int end)
        {
            _textHasHole |= _textOpen;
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
            _textHasHole |= _textOpen;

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
        internal int ValueStart, ContentStart, CommentStart, CdataStart, ImageStart;
        internal bool ValueIsString;
    }

    private void RenderRow(CompiledRow row, CollectionBinding binding, StringBuilder output, int rowIndex, bool isNullItem)
    {
        var state = new RenderState();
        RenderSegments(row, row.Segments, binding, output, rowIndex, isNullItem, ref state);
    }

    private void RenderSegments(CompiledRow row, Segment[] segments, CollectionBinding binding, StringBuilder output, int rowIndex, bool isNullItem, ref RenderState state)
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
                case SegmentKind.ImageStart:
                    state.ImageStart = output.Length;
                    break;
                case SegmentKind.ImageEnd:
                    if (_pendingImages.Count != 0 || _capturedImages.Count != 0)
                        CaptureImagesOfText(output, state.ImageStart, row.ImageColumns[segment.Slot], rowIndex, row.RowHeight);
                    break;
                case SegmentKind.Conditional:
                    RenderConditional(row, row.Conditionals[segment.Slot], binding, output, rowIndex, isNullItem, ref state);
                    break;
            }
        }
    }

    // The first branch whose condition holds replaces the block; when none does, or the line is empty, the block stays as it is.
    private void RenderConditional(CompiledRow row, ConditionalBlock block, CollectionBinding binding, StringBuilder output, int rowIndex, bool isNullItem, ref RenderState state)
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

    // The images that the text of a cell holds, which is what was rendered since the start of it, are anchored at the cell.
    private void CaptureImagesOfText(StringBuilder output, int start, int column, int rowIndex, double rowHeightPoints)
    {
        var text = output.ToString(start, output.Length - start);
        if (!text.Contains(ImageMarkerPrefix))
            return;

        output.Length = start;
        output.Append(CaptureImages(text, column, rowIndex, rowHeightPoints));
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
