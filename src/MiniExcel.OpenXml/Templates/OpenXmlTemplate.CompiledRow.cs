namespace MiniExcelLib.OpenXml.Templates;

// A row of a collection is compiled once into a tree of literal text and holes, and each item is rendered by walking it.
// This replaces what used to run on the text of every item: the regex that replaces the placeholders, the regex that removes the
// empty values, and a dictionary with the value of every property of the item (https://github.com/mini-software/MiniExcel/issues/1088).
internal partial class OpenXmlTemplate
{
    private const string HeaderMarker = "@header";

    // A cell that holds a formula ("$=...") in the template: what the calculation chain needs to know of it.
    private readonly struct FormulaCell(string? reference, int index)
    {
        // the reference as the template has it, with the placeholder of the row index
        internal string? Reference { get; } = reference;
        // the position among the cells of the row, for a cell that has no reference
        internal int Index { get; } = index;
    }

    // What the compiler takes from the DOM of a child of the row, because the text does not tell it: whether the child is a cell (of the
    // namespace of the worksheet), which children of the cell are its value (a <v> of that namespace that has no elements: the one that is
    // left out when it is blank), and the element of the cell that holds its text, where an image is looked for: TextDepth is the depth
    // of its start tag in the row (2 for a child of the cell, 3 for the child of that), 0 when there is none.
    private readonly struct ChildShape(bool isCell, bool[] isValue, int textDepth, int column)
    {
        internal bool IsCell { get; } = isCell;
        internal bool[] IsValue { get; } = isValue;
        internal int TextDepth { get; } = textDepth;
        internal int Column { get; } = column;
    }

    // The text of a row as a tree of nodes (OpenXmlTemplate.RowNodes.cs), and the formulas that its cells hold
    private sealed class CompiledRow(RowNode[] nodes, FormulaCell[] formulas)
    {
        internal RowNode[] Nodes { get; } = nodes;
        internal FormulaCell[] Formulas { get; } = formulas;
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
    private sealed class CollectionRowPlan(XElement notFirstRow, CollectionBinding binding, CompiledRows rows, int[] headerSlots)
    {
        internal XElement NotFirstRow { get; } = notFirstRow;
        internal CollectionBinding Binding { get; } = binding;
        internal CompiledRows Rows { get; } = rows;
        internal int[] HeaderSlots { get; } = headerSlots;
    }

    private readonly Dictionary<XRowInfo, CollectionRowPlan> _collectionRowPlans = [];

    private CollectionRowPlan GetCollectionRowPlan(XRowInfo rowInfo, XElement rowElement, bool isHeaderRow, string rowStartTag, string rowEndTag, string innerXml, string? addedRowPrefix, ScopedXmlSerializer serializer)
    {
        if (_collectionRowPlans.TryGetValue(rowInfo, out var plan))
            return plan;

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

        var binding = new CollectionBinding(this, rowInfo);
        var rows = new CompiledRows(
            CompileCollectionRow(binding, rowStartTag, rowEndTag, rowElement, innerXml, addedRowPrefix, serializer),
            CompileCollectionRow(binding, rowStartTag, rowEndTag, notFirstRowElement, SerializeRowContent(notFirstRowElement, addedRowPrefix, serializer), addedRowPrefix, serializer));
        var headerSlots = isHeaderRow ? binding.GetHeaderSlots(rowElement.Value) : [];

        return _collectionRowPlans[rowInfo] = new CollectionRowPlan(notFirstRowElement, binding, rows, headerSlots);
    }

    private CompiledRow CompileCollectionRow(CollectionBinding binding, string rowStartTag, string rowEndTag, XElement rowElement, string content, string? addedRowPrefix, ScopedXmlSerializer serializer)
    {
        // the formulas are cells of the template, not of the text that is rendered: they are converted here, once
        var formulas = ConvertFormulaCells(content, ref rowElement);
        if (formulas.Length != 0)
            content = SerializeRowContent(rowElement, addedRowPrefix, serializer);

        return RowCompiler.Compile(rowStartTag + " r=\"{{$rowindex}}\">" + content + rowEndTag, binding, formulas, GetRowShape(rowElement), GetRowHeight(rowElement));
    }

    // The shape of each child of the row, in the order of the children. The text of a cell can be followed when the element that holds
    // it has no elements of its own (<v>, <f>) or is the first child of the first child (<is><t>); in a rich text (<is><r><t>) it is not
    // looked at for images, the placeholders are replaced there as everywhere.
    private static ChildShape[] GetRowShape(XElement row)
    {
        var shapes = new List<ChildShape>();
        foreach (var child in row.Elements())
        {
            if (child.Name != SpreadsheetNs + "c")
            {
                shapes.Add(default);
                continue;
            }

            var children = child.Elements().ToList();
            var isValue = children.Select(e => e.Name == SpreadsheetNs + "v" && !e.HasElements).ToArray();

            var textDepth = 0;
            if (children.Count != 0)
                textDepth = !children[0].HasElements ? 2 : !children[0].Elements().First().HasElements ? 3 : 0;

            var cellRef = child.Attribute("r")?.Value.Replace("{{$rowindex}}", "1");
            var hasColumn = CellReferenceConverter.TryParseCellReference(cellRef, out var column, out _);
            shapes.Add(new ChildShape(true, isValue, hasColumn ? textDepth : 0, hasColumn ? column : 0));
        }

        return [.. shapes];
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

    // Splits the text of a row into nodes. The placeholders are found as a regex for "{{" ... "}}" with no markup in it would find them, and the
    // structure of the row is followed so that what has to be decided from the output of a cell is decided here, once.
    // The nodes are added to the list of the part that is open: a part that has nodes of its own (a value, a comment...) takes the list when it
    // opens, and hands it to its node when it closes.
    private sealed class RowCompiler
    {
        private readonly string _text;
        private readonly CollectionBinding _binding;
        private List<RowNode> _nodes = [];
        private int _literalStart;
        private bool _escapeLiterals;

        // 1 inside the row, 2 inside a cell, 3 inside a child of a cell
        private int _depth;

        // the <v> that is open: the list that its node goes to, its start tag and when it is left out
        private List<RowNode>? _valueParent;
        private string _valueStartTag = "";
        private ValueMode _valueMode;

        // the child of the row that the text is in: the shape that the DOM gives it, and where the type of the cell comes from
        private readonly ChildShape[] _shapes = [];
        private int _childOrdinal;
        private int _cellChildOrdinal;
        private ChildShape _cell;
        private bool _cellIsString;
        private bool _cellTypeIsRendered;

        private int _conditionalStart = -1;
        private int _conditionalEnd;

        // The element of the current cell that holds its text, which is where an image can be found, and whether it is open: the list that its
        // node goes to is kept while it is.
        private readonly FormulaCell[] _formulas = [];
        private readonly double _rowHeight;
        private List<RowNode>? _textParent;
        private bool _textSeen;
        private bool _textOpen;
        private bool _textHasHole;
        private int _textDepth;

        private RowCompiler(string text, CollectionBinding binding)
        {
            _text = text;
            _binding = binding;
        }

        private RowCompiler(string text, CollectionBinding binding, FormulaCell[] formulas, ChildShape[] shapes, double rowHeight)
            : this(text, binding)
        {
            _formulas = formulas;
            _shapes = shapes;
            _rowHeight = rowHeight;
        }

        internal static CompiledRow Compile(string text, CollectionBinding binding, FormulaCell[] formulas, ChildShape[] shapes, double rowHeight)
        {
            var compiler = new RowCompiler(text, binding, formulas, shapes, rowHeight);
            compiler.FindConditional();
            compiler.Scan();
            if (compiler._depth != 0)
                throw NotWellFormed();

            compiler.Flush(text.Length);
            return new CompiledRow([.. compiler._nodes], formulas);
        }

        // the text of a line of a block: placeholders only
        private static RowNode[] CompileFragment(string text, CollectionBinding binding)
        {
            var compiler = new RowCompiler(text, binding);
            compiler.Scan();
            compiler.Flush(text.Length);
            return [.. compiler._nodes];
        }

        // The nodes that are added until EndChildren are the children of the node of a part: it gets them, and the list that was open goes on.
        private List<RowNode> BeginChildren()
        {
            var parent = _nodes;
            _nodes = [];
            return parent;
        }

        private RowNode[] EndChildren(List<RowNode> parent)
        {
            var children = _nodes.ToArray();
            _nodes = parent;
            return children;
        }

        private static InvalidOperationException NotWellFormed() => new("The text of the row of the template is not well formed.");

        // The block is found in the whole text, as it was when its text was edited: from the first @if to the first @endif.
        private void FindConditional()
        {
            var ifIndex = _text.IndexOf("@if", StringComparison.Ordinal);
            var endIfIndex = _text.IndexOf("@endif", StringComparison.Ordinal);
            if (ifIndex < 0 || endIfIndex < 0)
                return;

            if (endIfIndex < ifIndex)
                throw new InvalidDataException("The row of the template has an @endif before its @if.");

            _conditionalStart = ifIndex;
            _conditionalEnd = endIfIndex + "@endif".Length;

            // the lines of a block replace it: with markup in them they would change the cells that follow
            if (_text.IndexOfAny(['<', '>'], ifIndex, _conditionalEnd - ifIndex) >= 0)
                throw new NotSupportedException("An @if block that has markup in it is not supported. The block goes from the first @if to the first @endif of the row: it goes from a cell to another when a cell has an @if without its @endif.");
        }

        private void Scan()
        {
            var i = 0;
            while (i < _text.Length)
            {
                if (_conditionalStart >= 0 && i >= _conditionalStart)
                {
                    if (i != _conditionalStart)
                        throw new NotSupportedException("An @if block that starts inside markup, such as a tag or a comment, is not supported.");

                    AddConditional();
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

                ScanMarkup(ref i);
            }
        }

        private void ScanMarkup(ref int i)
        {
            if (At(i, "<!--"))
            {
                var close = _text.IndexOf("-->", i + 4, StringComparison.Ordinal);
                if (close < 0)
                    throw NotWellFormed();

                ScanComment(i, close);
                i = close + 3;
            }
            else if (At(i, "<![CDATA["))
            {
                var close = _text.IndexOf("]]>", i + 9, StringComparison.Ordinal);
                if (close < 0)
                    throw NotWellFormed();

                ScanCdata(i, close);
                i = close + 3;
            }
            else if (At(i, "<?"))
            {
                var close = _text.IndexOf("?>", i + 2, StringComparison.Ordinal);
                if (close < 0)
                    throw NotWellFormed();

                ScanHoles(i + 2, close, allowMarkup: true);
                i = close + 2;
            }
            else
            {
                ScanTag(ref i);
            }
        }

        private bool At(int index, string token) => string.CompareOrdinal(_text, index, token, 0, token.Length) == 0;

        // the text of a comment is checked again when it has holes: its value must not end the comment
        private void ScanComment(int start, int close)
        {
            var contentStart = start + 4;
            if (_text.IndexOf("{{", contentStart, close - contentStart, StringComparison.Ordinal) < 0)
                return;

            Flush(contentStart);
            var parent = BeginChildren();
            ScanHoles(contentStart, close, allowMarkup: true);
            Flush(close);
            var text = EndChildren(parent);
            _nodes.Add(new CommentNode(text));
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

            // the node has the text only: the section is put back around it when the text is white space
            Flush(start);
            _literalStart = contentStart;
            _escapeLiterals = true;
            var parent = BeginChildren();
            ScanHoles(contentStart, close, allowMarkup: true);
            Flush(close);
            var text = EndChildren(parent);
            _escapeLiterals = false;
            _nodes.Add(new CdataNode(text));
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

        private void ScanTag(ref int i)
        {
            var tagEnd = FindTagEnd(i);
            if (tagEnd < 0)
                throw NotWellFormed();

            var isEndTag = _text[i + 1] == '/';
            var selfClosing = !isEndTag && _text[tagEnd - 1] == '/';

            if (isEndTag)
            {
                ScanEndTag(i, tagEnd);
                i = tagEnd + 1;
                return;
            }

            if (_depth == 1)
                EnterChildOfRow(i, tagEnd);

            // the position of the element among the children of a cell tells whether it is the value of the cell
            var valueIndex = _depth == 2 && _cell.IsCell ? _cellChildOrdinal++ : -1;
            if (valueIndex >= 0 && valueIndex < _cell.IsValue.Length && _cell.IsValue[valueIndex] && !selfClosing && IsPlainValueTag(i, tagEnd) && !HasHole(i, tagEnd))
            {
                Flush(i);
                OpenValue(i, tagEnd);
            }
            else if (_depth == 1 && _cell.IsCell && HasHoleOtherThanRowIndex(i, tagEnd))
            {
                // the type of the cell can come of a placeholder, so it is read from the tag as it is rendered
                Flush(i);
                var parent = BeginChildren();
                ScanHoles(i, tagEnd + 1, allowMarkup: false);
                Flush(tagEnd + 1);
                var tag = EndChildren(parent);
                _nodes.Add(new CellTagNode(tag));
                _cellTypeIsRendered = true;
            }
            else
            {
                ScanHoles(i, tagEnd + 1, allowMarkup: false);
            }

            if (!selfClosing && !_textSeen && _cell.TextDepth > 0 && _cell.TextDepth == _depth)
                OpenText(tagEnd);

            if (!selfClosing)
                _depth++;

            i = tagEnd + 1;
        }

        private void ScanEndTag(int start, int tagEnd)
        {
            if (_textOpen && _depth == _textDepth + 1)
            {
                Flush(start);
                CloseText();
            }

            if (_valueParent is not null && _depth == 3)
                CloseValue(start, tagEnd);

            _depth--;
        }

        // a child of the row starts: a cell when the DOM says so, and then its type is known if the tag does not have a placeholder for it
        private void EnterChildOfRow(int start, int tagEnd)
        {
            _cell = _childOrdinal < _shapes.Length ? _shapes[_childOrdinal] : default;
            _childOrdinal++;
            _cellChildOrdinal = 0;
            _textSeen = false;
            _cellTypeIsRendered = false;
            _cellIsString = _cell.IsCell && _text.IndexOf(" t=\"" + ExcelDataTypes.CalculatedString + "\"", start, tagEnd - start, StringComparison.Ordinal) >= 0;
        }

        private bool HasHole(int start, int tagEnd) =>
            _text.IndexOf("{{", start, tagEnd - start, StringComparison.Ordinal) >= 0;

        // the references of the cells have the placeholder of the row index, the other holes of the tag of a cell are rare
        private bool HasHoleOtherThanRowIndex(int start, int tagEnd) =>
            _text.Substring(start, tagEnd + 1 - start).Replace("{{$rowindex}}", string.Empty).Contains("{{");

        // The start tag of a <v> that holds nothing but its value: the node has the tag, what the value holds is its children, and the end tag.
        private void OpenValue(int start, int tagEnd)
        {
            _valueStartTag = _text.Substring(start, tagEnd + 1 - start);
            _valueMode = _cellTypeIsRendered ? ValueMode.ByRenderedCellTag : _cellIsString ? ValueMode.OnlyEmptyIsNothing : ValueMode.WhiteSpaceIsNothing;
            _valueParent = BeginChildren();
            _literalStart = tagEnd + 1;
        }

        private void CloseValue(int start, int tagEnd)
        {
            Flush(start);
            var content = EndChildren(_valueParent!);
            _nodes.Add(new ValueNode(_valueStartTag, content, _text.Substring(start, tagEnd + 1 - start), _valueMode));
            _valueParent = null;
            _literalStart = tagEnd + 1;
        }

        // The content of the element that holds the text of the cell is where an image is found, when it has a placeholder or a marker.
        private void OpenText(int tagEnd)
        {
            _textSeen = true;
            Flush(tagEnd + 1);
            _textParent = BeginChildren();
            _textOpen = true;
            _textHasHole = false;
            _textDepth = _depth;
        }

        private void CloseText()
        {
            _textOpen = false;
            var text = EndChildren(_textParent!);
            _textParent = null;

            if (_textHasHole)
                _nodes.Add(new ImageNode(text, _cell.Column, _rowHeight));
            else
                // the text is as the template has it: no image can come of it
                _nodes.AddRange(text);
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
                _nodes.Add(new LiteralNode(_escapeLiterals ? System.Security.SecurityElement.Escape(literal) : literal));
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
                _nodes.Add(new RowIndexNode());
            }
            else if (_binding.TryGetSlot(key, out var member))
            {
                var header = start - _literalStart >= HeaderMarker.Length && string.CompareOrdinal(_text, start - HeaderMarker.Length, HeaderMarker, 0, HeaderMarker.Length) == 0;
                Flush(header ? start - HeaderMarker.Length : start);
                _nodes.Add(header ? new HeaderMemberNode(member) : new MemberNode(member));
            }
            else
            {
                Flush(start);
                // a placeholder that nothing in the item answers to is left out
                if (_binding.TryGetNestedSlot(key, out member))
                    _nodes.Add(new NestedNode(member, key));
            }

            _literalStart = end;
        }

        private void AddConditional()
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
                    // The line comes from the cell XML, where ">" and "<" are stored as "&gt;" and "&lt;"
                    var condition = System.Net.WebUtility.HtmlDecode(lines[i])
                        .Replace("@elseif(", "")
                        .Replace("@if(", "")
                        .Replace(")", "")
                        .Split(' ');

                    branches.Add(CreateBranch(condition, lines, i + 1));
                }
                else if (lines[i].Contains("@else"))
                {
                    branches.Add(CreateBranch(null, lines, i + 1));
                    break;
                }
            }

            _nodes.Add(new ConditionalNode([.. branches], CompileFragment(extract, _binding)));
        }

        // the line that follows the condition is what replaces the block; the last line of a block has none, which fails when its branch holds
        private ConditionalBranch CreateBranch(string[]? condition, string[] lines, int lineIndex) =>
            lineIndex < lines.Length
                ? new ConditionalBranch(condition, CompileFragment(lines[lineIndex], _binding), lines[lineIndex].Length == 0, hasLine: true)
                : new ConditionalBranch(condition, [], isEmpty: false, hasLine: false);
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
}
