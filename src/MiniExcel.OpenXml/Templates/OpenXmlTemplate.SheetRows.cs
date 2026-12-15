namespace MiniExcelLib.OpenXml.Templates;

// Writing the sheet of a template: the part before the rows, the rows (collections, groups, headers, merges) and the part after them.
internal partial class OpenXmlTemplate
{
    // The elements of the worksheet that are not rows. They are taken out of it, and written around the rows in the order of ECMA-376.
    private sealed class WorksheetParts
    {
        // the worksheet with its declarations: the elements that are written on their own are serialized in it
        internal XElement Scope { get; set; } = null!;
        internal string? Prefix { get; set; }
        internal string FullPrefix { get; set; } = "";
        internal List<XElement> BeforeSheetData { get; set; } = [];
        internal List<XElement> BetweenSheetDataAndAutoFilter { get; set; } = [];
        internal XElement? AutoFilter { get; set; }
        internal List<XElement> BetweenAutoFilterAndMergeCells { get; set; } = [];
        internal XElement? PhoneticPr { get; set; }
        internal List<XElement> AfterMergeCells { get; set; } = [];
    }

    // The conditional formatting of the template follows the rows of a collection that it covers: what is written is the original
    // formatting, and each covered collection row replaces its formatting by one that covers the rows of the collection.
    private sealed class ConditionalFormatTracker
    {
        private readonly List<ConditionalFormatRange> _original;

        internal ConditionalFormatTracker(List<ConditionalFormatRange> original)
        {
            _original = original;
            Written = [.. original];
        }

        internal List<ConditionalFormatRange> Written { get; }

        internal void FollowCollectionRow(int originRowIndex, int firstRow, int lastRow)
        {
            var covering = _original.Where(cfr => cfr.Ranges.Any(r => r.ContainsRow(originRowIndex)));
            foreach (var conditionalFormat in covering)
            {
                var newConditionalFormat = new XElement(conditionalFormat.Node!);
                var sqref = newConditionalFormat.Attribute("sqref");
                var ranges = conditionalFormat.Ranges
                    .Where(r => r.ContainsRow(originRowIndex))
                    .Select(r => r with { StartRow = firstRow, EndRow = lastRow })
                    .ToList();

                sqref?.Value = string.Join(" ", ranges.Select(r => $"{CellReferenceConverter.GetAlphabeticalIndex(r.StartColumn)}{r.StartRow}:{CellReferenceConverter.GetAlphabeticalIndex(r.EndColumn)}{r.EndRow}"));
                Written.Remove(conditionalFormat);
                Written.Add(new ConditionalFormatRange
                {
                    Node = newConditionalFormat,
                    Ranges = ranges
                });
            }
        }
    }

    // What the loop over the rows of the template carries from one row to the next.
    private sealed class SheetRowState
    {
        // how far the rows have moved from their place in the template
        internal int RowIndexDiff { get; set; }       // collection rows that grew
        internal int MergeRowCount { get; set; }      // rows that only mark a merge and are not written
        internal int HeaderDiff { get; set; }         // repeated headers that were left out, and one for each group that has ended

        // the header of the last row that was written, to leave out a repeated one
        internal string PrevHeader { get; set; } = "";

        // the first and last row of the last collection, for the formulas and the conditional formatting that follow it
        internal int EnumRowStart { get; set; } = -1;
        internal int EnumRowEnd { get; set; } = -1;

        // A group renders the rows between @group and @endgroup once for each item of its collection. Nothing here is reset when a group
        // ends or another one starts, but the items: the index and the count of rows go on, and the rows after the group are moved by them.
        private bool _inGroup;
        private bool _hasEverStartedAGroup;
        private int _groupStartRow;
        private IList<object>? _items;
        private bool _itemsAreSet;
        private int _itemIndex;
        private int _groupRowCount;
        private bool _isFirstRound = true;

        internal void BeginGroup(int rowNo)
        {
            _inGroup = true;
            _hasEverStartedAGroup = true;
            _groupStartRow = rowNo;
            _isFirstRound = true;
            PrevHeader = "";
        }

        // Returns the row that the loop goes on after: the one of @endgroup when the group is done, the one of @group when it has items left.
        internal int EndGroup(int rowNo)
        {
            if (_itemIndex >= _items?.Count - 1)
            {
                _inGroup = false;
                _groupStartRow = 0;
                _items = null;
                _itemsAreSet = false;
                HeaderDiff++;
                return rowNo;
            }

            _itemIndex++;
            _isFirstRound = false;
            return _groupStartRow;
        }

        // A row that is written: inside a group it renders the item of the round, and it is moved by the rounds before it.
        internal int EnterRow(XRowInfo rowInfo)
        {
            if (_inGroup && !_itemsAreSet)
            {
                _items = rowInfo.CellIlListValues ?? rowInfo.CellIEnumerableValues?.Cast<object>().ToList() ?? [];
                _itemsAreSet = true;
            }

            var groupingRowDiff = _hasEverStartedAGroup
                ? _itemIndex * _groupRowCount - HeaderDiff - 1 : 0;

            if (_inGroup)
            {
                if (_isFirstRound)
                {
                    _groupRowCount++;
                }

                if (_items is not null)
                {
                    rowInfo.CellIEnumerableValuesCount = 1;

                    var listValue = new List<object> { _items[_itemIndex] };
                    rowInfo.CellIEnumerableValues = listValue;
                    rowInfo.CellIlListValues = listValue;
                }
            }

            return groupingRowDiff;
        }

        // the rows between the one of the template and the one that is written
        internal int Shift(int groupingRowDiff) => RowIndexDiff + groupingRowDiff - MergeRowCount;
    }

    // A row of the template that is written: where it is, and the text of its tags and cells.
    private readonly struct SheetRow(XRowInfo info, int originIndex, int newIndex, int groupingRowDiff, bool isHeader, string startTag, string endTag, string? addedPrefix, string content)
    {
        internal XRowInfo Info { get; } = info;
        internal XElement Element => Info.Row;
        internal int OriginIndex { get; } = originIndex;
        internal int NewIndex { get; } = newIndex;
        internal int GroupingRowDiff { get; } = groupingRowDiff;
        internal bool IsHeader { get; } = isHeader;
        internal string StartTag { get; } = startTag;
        internal string EndTag { get; } = endTag;
        internal string? AddedPrefix { get; } = addedPrefix;
        internal string Content { get; } = content;
    }

    [CreateSyncVersion]
    private async Task WriteSheetXmlAsync(XmlWriter writer, XElement worksheet, XElement sheetData, bool mergeCells = false, CancellationToken cancellationToken = default)
    {
        using var serializer = new ScopedXmlSerializer();
        var worksheetScope = CreateWorksheetScope(worksheet);
        SetRowScope(worksheetScope, sheetData, serializer);
        _collectionRowPlans.Clear();

        var conditionalFormats = new ConditionalFormatTracker(ParseConditionalFormatRanges(worksheet).ToList());

        sheetData.RemoveAll();
        worksheet.Elements(SpreadsheetNs + "conditionalFormatting").Remove();
        var parts = DetachWorksheetParts(worksheet, worksheetScope);

        await WriteWorksheetStartAsync(writer, worksheet, parts, cancellationToken).ConfigureAwait(false);

        if (mergeCells)
        {
            MergeCells(_xRowInfos);
        }

        await WriteRowsAsync(writer, serializer, mergeCells, conditionalFormats, cancellationToken).ConfigureAwait(false);
        await WriteWorksheetEndAsync(writer, serializer, worksheet, parts, conditionalFormats, cancellationToken).ConfigureAwait(false);
    }

    private static WorksheetParts DetachWorksheetParts(XElement worksheet, XElement scope)
    {
        var prefix = worksheet.GetPrefixOfNamespace(SpreadsheetNs);

        // Detached elements are serialized in the worksheet scope, so a local declaration can shadow an inherited prefix.
        var phoneticPr = worksheet.Element(SpreadsheetNs + "phoneticPr");
        phoneticPr?.Remove();

        // Extract autoFilter - must be written before mergeCells and phoneticPr per ECMA-376
        var autoFilter = worksheet.Element(SpreadsheetNs + "autoFilter");
        autoFilter?.Remove();

        var sheetData = worksheet.Element(SpreadsheetNs + "sheetData");
        var afterSheetData = (sheetData?.ElementsAfterSelf() ?? []).ToList();

        return new WorksheetParts
        {
            Scope = scope,
            Prefix = prefix,
            FullPrefix = !string.IsNullOrEmpty(prefix) ? $"{prefix}:" : "",
            BeforeSheetData = (sheetData?.ElementsBeforeSelf() ?? []).ToList(),
            PhoneticPr = phoneticPr,
            AutoFilter = autoFilter,

            // the elements that come after sheetData but before autoFilter are written back after the data has been handled
            BetweenSheetDataAndAutoFilter = TakeElements(afterSheetData, "sheetCalcPr", "sheetProtection", "protectedRanges", "scenarios"),

            // the ones that come after autoFilter but before mergeCells are written back after autoFilter
            BetweenAutoFilterAndMergeCells = TakeElements(afterSheetData, "sortState", "dataConsolidate", "customSheetViews"),

            // what is left is written after mergeCells
            AfterMergeCells = afterSheetData
        };
    }

    private static List<XElement> TakeElements(List<XElement> elements, params string[] localNames)
    {
        var taken = elements.FindAll(e => Array.IndexOf(localNames, e.Name.LocalName) >= 0);
        elements.RemoveAll(e => Array.IndexOf(localNames, e.Name.LocalName) >= 0);
        return taken;
    }

    [CreateSyncVersion]
    private async Task WriteWorksheetStartAsync(XmlWriter writer, XElement worksheet, WorksheetParts parts, CancellationToken cancellationToken)
    {
        await writer.WriteStartElementAsync(null, "worksheet", Schemas.SpreadsheetmlXmlMain).ConfigureAwait(false);

        // The declarations come first: an attribute whose prefix is declared further on (mc:Ignorable of a worksheet written by ClosedXML) would get a prefix of its own from the writer (p3), next to the declared one.
        foreach (var attr in worksheet.Attributes().OrderBy(a => !a.IsNamespaceDeclaration))
        {
            var (nsPrefix, ns) = attr is { IsNamespaceDeclaration: true, Name.LocalName: not "xmlns" }
                ? ("xmlns", null as string)
                : (null, attr.Name.NamespaceName);

            await writer.WriteAttributeStringAsync(nsPrefix, attr.Name.LocalName, ns, attr.Value).ConfigureAwait(false);
        }

        foreach (var beforeElement in parts.BeforeSheetData)
        {
            await beforeElement.WriteToAsync(writer, cancellationToken).ConfigureAwait(false);
        }

        // A prefix selected from the worksheet could be rebound by a declaration on sheetData.
        await writer.WriteStartElementAsync(string.Empty, "sheetData", Schemas.SpreadsheetmlXmlMain).ConfigureAwait(false);

        // the rows are written in the scope of the declarations of the sheetData that the worksheet does not make already
        foreach (var declaration in _sheetDataDeclarations)
        {
            await writer.WriteAttributeStringAsync("xmlns", declaration.Name.LocalName, null, declaration.Value).ConfigureAwait(false);
        }
    }

    [CreateSyncVersion]
    private async Task WriteRowsAsync(XmlWriter writer, ScopedXmlSerializer serializer, bool mergeCells, ConditionalFormatTracker conditionalFormats, CancellationToken cancellationToken)
    {
        var state = new SheetRowState();

        for (var rowNo = 0; rowNo < _xRowInfos.Count; rowNo++)
        {
            var rowInfo = _xRowInfos[rowNo];
            var specialCellType = GetSpecialCellType(rowInfo.Row);

            if (specialCellType == SpecialCellType.Group)
            {
                state.BeginGroup(rowNo);
                continue;
            }

            if (specialCellType == SpecialCellType.Endgroup)
            {
                rowNo = state.EndGroup(rowNo);
                continue;
            }

            if (mergeCells && specialCellType == SpecialCellType.Merge)
            {
                state.MergeRowCount++;
                continue;
            }

            var groupingRowDiff = state.EnterRow(rowInfo);
            var row = PrepareRow(rowInfo, groupingRowDiff, specialCellType == SpecialCellType.Header, state, serializer);

            if (rowInfo.CellIEnumerableValues is not null)
            {
                await WriteCollectionRowAsync(writer, serializer, state, row, conditionalFormats, cancellationToken).ConfigureAwait(false);
            }
            else
            {
                await WriteStaticRowAsync(writer, serializer, state, row).ConfigureAwait(false);
            }
        }
    }

    // the first cell of the row that marks it as a special one
    private static SpecialCellType GetSpecialCellType(XElement row)
    {
        var specialCellType = SpecialCellType.None;
        foreach (var cell in row.Elements(SpreadsheetNs + "c"))
        {
            specialCellType = cell.Value switch
            {
                "@group" => SpecialCellType.Group,
                "@endgroup" => SpecialCellType.Endgroup,
                "@merge" or "@endmerge" => SpecialCellType.Merge,
                var s when s.StartsWith("@header") => SpecialCellType.Header,
                _ => SpecialCellType.None
            };

            if (specialCellType != SpecialCellType.None)
                break;
        }

        return specialCellType;
    }

    private SheetRow PrepareRow(XRowInfo rowInfo, int groupingRowDiff, bool isHeader, SheetRowState state, ScopedXmlSerializer serializer)
    {
        var row = rowInfo.Row;
        if (row.Attribute("r")?.Value is not { } rVal || !int.TryParse(rVal, out var originRowIndex))
            throw new NotSupportedException("The format of the chosen template is not currently supported.");

        var newRowIndex = originRowIndex + state.Shift(groupingRowDiff);
        var (rowStartTag, rowEndTag, addedRowPrefix) = SerializeRowTags(row, serializer);
        var innerXml = SerializeRowContent(row, addedRowPrefix, serializer);

        return new SheetRow(rowInfo, originRowIndex, newRowIndex, groupingRowDiff, isHeader, rowStartTag, rowEndTag, addedRowPrefix, innerXml);
    }

    // a row with a collection is written once for each item of it
    [CreateSyncVersion]
    private async Task WriteCollectionRowAsync(XmlWriter writer, ScopedXmlSerializer serializer, SheetRowState state, SheetRow row, ConditionalFormatTracker conditionalFormats, CancellationToken cancellationToken)
    {
        state.EnumRowStart = row.NewIndex;
        var generateCellValuesContext = new GenerateCellValuesContext
        {
            CurrentHeader = "",
            HeaderDiff = state.HeaderDiff,
            EnumerableIndex = 0,
            IsFirst = true,
            NewRowIndex = row.NewIndex,
            PrevHeader = state.PrevHeader,
            RowIndexDiff = state.RowIndexDiff,
        };

        var rowXml = new StringBuilder(row.StartTag);
        generateCellValuesContext = await GenerateCellValuesAsync(generateCellValuesContext, row.EndTag, row.AddedPrefix, writer, serializer, rowXml, state.MergeRowCount, row.IsHeader, row.Info, row.Element, row.GroupingRowDiff, row.Content, row.StartTag, row.Element, cancellationToken).ConfigureAwait(false);

        state.RowIndexDiff = generateCellValuesContext.RowIndexDiff;
        state.HeaderDiff = generateCellValuesContext.HeaderDiff;
        state.PrevHeader = generateCellValuesContext.PrevHeader;
        state.EnumRowEnd = generateCellValuesContext.NewRowIndex - 1;

        conditionalFormats.FollowCollectionRow(row.OriginIndex, state.EnumRowStart, state.EnumRowEnd);
    }

    // a row without a collection is written once
    [CreateSyncVersion]
    private async Task WriteStaticRowAsync(XmlWriter writer, ScopedXmlSerializer serializer, SheetRowState state, SheetRow row)
    {
        // a row that holds formulas or images is converted first: it is the template, not the text, that knows them
        var content = row.Content;
        var formulas = PrepareStaticRow(row.Element, row.NewIndex, row.AddedPrefix, serializer, ref content);

        var rowXml = new StringBuilder(row.StartTag);
        rowXml.Append($@" r=""{row.NewIndex}"">")
            .Append(content)
            .Replace("{{$rowindex}}", row.NewIndex.ToString())
            .Replace("{{$enumrowstart}}", state.EnumRowStart.ToString())
            .Replace("{{$enumrowend}}", state.EnumRowEnd.ToString())
            .Append(row.EndTag);

        RegisterFormulaCells(formulas, row.NewIndex);
        await writer.WriteRawAsync(rowXml.ToString()).ConfigureAwait(false);

        // the merges of the row move with it
        if (row.Info.RowMercells is null)
            return;

        var shift = state.Shift(row.GroupingRowDiff);
        foreach (var mergeCell in row.Info.RowMercells)
        {
            var newMergeCell = new XMergeCell(mergeCell);
            newMergeCell.Y1 += shift;
            newMergeCell.Y2 += shift;
            _newXMergeCellInfos.Add(newMergeCell);
        }
    }

    [CreateSyncVersion]
    private async Task WriteWorksheetEndAsync(XmlWriter writer, ScopedXmlSerializer serializer, XElement worksheet, WorksheetParts parts, ConditionalFormatTracker conditionalFormats, CancellationToken cancellationToken)
    {
        await writer.WriteEndElementAsync().ConfigureAwait(false);

        // ECMA-376 element order: sheetData → sheetCalcPr → sheetProtection → protectedRanges → scenarios →
        // autoFilter → sortState → dataConsolidate → customSheetViews → mergeCells → phoneticPr → conditionalFormatting
        // 0. elements of the original sheet that must come before autoFilter and mergeCells (#1077)
        foreach (var element in parts.BetweenSheetDataAndAutoFilter)
        {
            await element.WriteToAsync(writer, cancellationToken).ConfigureAwait(false);
        }

        // 1. autoFilter (must come before mergeCells)
        if (parts.AutoFilter is not null)
        {
            await WriteElementInScopeAsync(writer, parts.Scope, parts.AutoFilter, serializer, cancellationToken).ConfigureAwait(false);
        }

        // 1b. elements of the original sheet that sit between autoFilter and mergeCells
        foreach (var element in parts.BetweenAutoFilterAndMergeCells)
        {
            await element.WriteToAsync(writer, cancellationToken).ConfigureAwait(false);
        }

        // 2. mergeCells
        await WriteMergeCellsAsync(writer, parts).ConfigureAwait(false);

        // 3. phoneticPr
        if (parts.PhoneticPr is not null)
        {
            await WriteElementInScopeAsync(writer, parts.Scope, parts.PhoneticPr, serializer, cancellationToken).ConfigureAwait(false);
        }

        // 4. conditionalFormatting
        foreach (var conditionalFormat in conditionalFormats.Written)
        {
            if (conditionalFormat.Node is not { } conditionalFormatNode)
                continue;

            await WriteElementInScopeAsync(writer, parts.Scope, conditionalFormatNode, serializer, cancellationToken).ConfigureAwait(false);
        }

        await WriteElementsAfterMergeCellsAsync(writer, worksheet, parts, cancellationToken).ConfigureAwait(false);
        await writer.WriteEndElementAsync().ConfigureAwait(false);
    }

    [CreateSyncVersion]
    private async Task WriteMergeCellsAsync(XmlWriter writer, WorksheetParts parts)
    {
        if (_newXMergeCellInfos.Count == 0)
            return;

        await writer.WriteRawAsync($"<{parts.FullPrefix}mergeCells count=\"{_newXMergeCellInfos.Count}\">").ConfigureAwait(false);
        foreach (var cell in _newXMergeCellInfos)
        {
            await writer.WriteRawAsync(cell.ToXmlString(parts.Prefix)).ConfigureAwait(false);
        }

        await writer.WriteRawAsync($"</{parts.FullPrefix}mergeCells>\r\n").ConfigureAwait(false);
    }

    // The rest of the worksheet, with the reference to the drawing of the images before the first element that has to follow it.
    [CreateSyncVersion]
    private async Task WriteElementsAfterMergeCellsAsync(XmlWriter writer, XElement worksheet, WorksheetParts parts, CancellationToken cancellationToken)
    {
        var hasImagesForSheet = _files.Exists(file => file.SheetIndex == _currentSheetIndex && file.IsImage);
        var shouldWriteDrawing = hasImagesForSheet && !worksheet.Elements(SpreadsheetNs + "drawing").Any();
        var drawingWritten = false;

        foreach (var afterElement in parts.AfterMergeCells)
        {
            if (shouldWriteDrawing && !drawingWritten && IsElementThatFollowsTheDrawing(afterElement))
            {
                await WriteDrawingReferenceAsync(writer, parts.Prefix, _currentSheetIndex).ConfigureAwait(false);
                drawingWritten = true;
            }

            await afterElement.WriteToAsync(writer, cancellationToken).ConfigureAwait(false);
        }

        if (shouldWriteDrawing && !drawingWritten)
        {
            await WriteDrawingReferenceAsync(writer, parts.Prefix, _currentSheetIndex).ConfigureAwait(false);
        }
    }

    private static bool IsElementThatFollowsTheDrawing(XElement element) =>
        element.Name.LocalName is "legacyDrawing" or "legacyDrawingHF" or "drawingHF" or "picture" or "oleObjects"
            or "controls" or "webPublishItems" or "tableParts" or "extLst";
}
