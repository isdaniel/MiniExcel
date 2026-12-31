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

namespace Apache.Luovell.OpenXml.Templates;

internal partial class OpenXmlTemplate
{
    private static readonly XNamespace SpreadsheetNs = Schemas.SpreadsheetmlXmlMain;

    private static readonly XmlWriterSettings DocXmlWriterSettings = new()
    {
#if !SYNC_ONLY
        Async = true
#endif
    };

    // Extracts the expression inside {{...}} from a cell value.
    private const string ExpressionPattern = "(?<={{).*?(?=}})";

    // Captures the column letters and row number separately.
    private const string CellPattern = "([A-Z]+)([0-9]+)";

    // Stops unfinished placeholders at markup or a newline; a single '}' is part of the expression.
    private const string TemplatePattern = @"\{\{([^<>\n}]*(?:\}(?!\})[^<>\n}]*)*)\}\}";

    // Allows angle brackets in placeholders inside comments, processing instructions, and CDATA.
    private const string LiteralTemplatePattern = @"\{\{([^\n}]*(?:\}(?!\})[^\n}]*)*)\}\}";

    // Matches opaque XML tokens separately from ordinary placeholders.
    private const string TemplateWithXmlTokensPattern = @"<!--[\s\S]*?-->|(?<instruction><\?[\s\S]*?\?>)|<!\[CDATA\[(?<cdata>[\s\S]*?)\]\]>|" + TemplatePattern;

    // Detects placeholders in cell values that should be kept on repeated rows.
    private const string NonTemplatePattern = @".*?\{\{.*?\}\}.*?";

    // Matches blank values with only namespace declarations, leaving metadata attributes alone.
    private const string EmptyCellValuePattern = """<(?:[^<>:/ \t\r\n]+:)?v(?: xmlns(?::[^<>=:"/ \t\r\n]+)?="[^"<>]*")*>\s*</(?:[^<>:/ \t\r\n]+:)?v>""";

#if NET
    [GeneratedRegex(ExpressionPattern)] private static partial Regex ExpressionRegex();
    private static readonly Regex IsExpressionRegex = ExpressionRegex();
    [GeneratedRegex(CellPattern)] private static partial Regex CellRegexImpl();
    private static readonly Regex CellRegex = CellRegexImpl();
    [GeneratedRegex(TemplatePattern)] private static partial Regex TemplateRegexImpl();
    private static readonly Regex TemplateRegex = TemplateRegexImpl();
    [GeneratedRegex(LiteralTemplatePattern)] private static partial Regex LiteralTemplateRegexImpl();
    private static readonly Regex LiteralTemplateRegex = LiteralTemplateRegexImpl();
    [GeneratedRegex(TemplateWithXmlTokensPattern)] private static partial Regex TemplateWithXmlTokensRegexImpl();
    private static readonly Regex TemplateWithXmlTokensRegex = TemplateWithXmlTokensRegexImpl();
    [GeneratedRegex(NonTemplatePattern)] private static partial Regex NonTemplateRegexImpl();
    private static readonly Regex NonTemplateRegex = NonTemplateRegexImpl();
    [GeneratedRegex(EmptyCellValuePattern)] private static partial Regex EmptyCellValueRegexImpl();
    private static readonly Regex EmptyCellValueRegex = EmptyCellValueRegexImpl();
#else
    private static readonly Regex IsExpressionRegex = new(ExpressionPattern, RegexOptions.Compiled);
    private static readonly Regex CellRegex = new(CellPattern, RegexOptions.Compiled);
    private static readonly Regex TemplateRegex = new(TemplatePattern, RegexOptions.Compiled);
    private static readonly Regex LiteralTemplateRegex = new(LiteralTemplatePattern, RegexOptions.Compiled);
    private static readonly Regex TemplateWithXmlTokensRegex = new(TemplateWithXmlTokensPattern, RegexOptions.Compiled);
    private static readonly Regex NonTemplateRegex = new(NonTemplatePattern, RegexOptions.Compiled);
    private static readonly Regex EmptyCellValueRegex = new(EmptyCellValuePattern, RegexOptions.Compiled);
#endif

    private readonly List<XRowInfo> _xRowInfos = [];
    private readonly Dictionary<string, XMergeCell> _xMergeCellInfos = [];
    private readonly List<XMergeCell> _newXMergeCellInfos = [];
    private readonly List<string> _calcChainCellRefs = [];


    [CreateSyncVersion]
    private async Task GenerateSheetByUpdateModeAsync(ZipArchiveEntry sheetZipEntry, Stream stream, Stream sheetStream, IDictionary<string, object> inputMaps, IDictionary<int, string> sharedStrings, bool mergeCells = false, CancellationToken cancellationToken = default)
    {
        var doc = await XDocument.LoadAsync(sheetStream, LoadOptions.None, cancellationToken).ConfigureAwait(false);
        await sheetStream.DisposeAsync().ConfigureAwait(false);

        // we can't update ZipArchiveEntry directly, so we delete the original entry and recreate it
        sheetZipEntry.Delete();

        var worksheet = doc.Element(SpreadsheetNs + "worksheet");
        var sheetData = worksheet?.Element(SpreadsheetNs + "sheetData");
        var newSheetData = new XElement(sheetData);
        var rows = newSheetData.Elements(SpreadsheetNs + "row");
        FillMissingReferences(rows);

        InjectSharedStrings(sharedStrings, rows);
        GetMergeCells(worksheet);
        AddMissingMergeAnchorCells(newSheetData);
        UpdateDimensionAndGetRowsInfo(inputMaps, worksheet, rows, !mergeCells);
        PreserveInlineStringSpaces(rows);

#if NET
        var writer = XmlWriter.Create(stream, DocXmlWriterSettings);
        await using var disposableWriter = writer.ConfigureAwait(false);
#else
        using var writer = XmlWriter.Create(stream, DocXmlWriterSettings);
#endif

        await WriteSheetXmlAsync(writer, worksheet, sheetData, mergeCells, cancellationToken).ConfigureAwait(false);
        ReleaseSheetImageState();
    }

    [CreateSyncVersion]
    private async Task GenerateSheetByCreateModeAsync(ZipArchiveEntry templateSheetZipEntry, Stream outputZipSheetEntryStream, IDictionary<string, object?> inputMaps, IDictionary<int, string> sharedStrings, bool mergeCells = false, CancellationToken cancellationToken = default)
    {
        var newTemplateStream = await templateSheetZipEntry.OpenAsync(cancellationToken).ConfigureAwait(false);
        await using var disposableNewTemplateStream = newTemplateStream.ConfigureAwait(false);
        var doc = await XDocument.LoadAsync(newTemplateStream, LoadOptions.None, cancellationToken).ConfigureAwait(false);

        var worksheet = doc.Element(SpreadsheetNs + "worksheet");
        var prefix = worksheet?.GetPrefixOfNamespace(SpreadsheetNs);
        if (!string.IsNullOrEmpty(prefix))
        {
            // we remove the main namespace's prefix declaration so that we don't have to worry about inconstencies when we serialize single elements
            worksheet?.Attribute(XNamespace.Xmlns + prefix)?.Remove();
        }

        var sheetData = worksheet?.Element(SpreadsheetNs + "sheetData");
        var newSheetData = new XElement(sheetData);
    
        var rows = newSheetData.Elements(SpreadsheetNs + "row");
        FillMissingReferences(rows);

        InjectSharedStrings(sharedStrings, rows);
        GetMergeCells(worksheet);
        AddMissingMergeAnchorCells(newSheetData);
        UpdateDimensionAndGetRowsInfo(inputMaps, worksheet, rows, !mergeCells);
        PreserveInlineStringSpaces(rows);

#if NET
        var writer = XmlWriter.Create(outputZipSheetEntryStream, DocXmlWriterSettings);
        await using var disposableWriter = writer.ConfigureAwait(false);
#else
        using var writer = XmlWriter.Create(outputZipSheetEntryStream, DocXmlWriterSettings);
#endif
        await WriteSheetXmlAsync(writer, worksheet, sheetData, mergeCells, cancellationToken).ConfigureAwait(false);
        ReleaseSheetImageState();
    }

    // "r" is optional on rows and cells (ECMA-376 18.3.1.73, 18.3.1.4); without it they follow the previous one,
    // which is also how OpenXmlReader reads them. The rest of the template code keys on "r", so fill it in first.
    private static void FillMissingReferences(IEnumerable<XElement> rows)
    {
        var rowIndex = 0;
        foreach (var row in rows)
        {
            if (row.Attribute("r") is not { } rowReference)
            {
                rowIndex++;
                row.SetAttributeValue("r", rowIndex.ToString());
            }
            else if (int.TryParse(rowReference.Value, out var explicitRowIndex))
            {
                rowIndex = explicitRowIndex;
            }

            var columnIndex = 0;
            foreach (var cell in row.Elements(SpreadsheetNs + "c"))
            {
                if (cell.Attribute("r") is not { } cellReference)
                {
                    columnIndex++;
                    cell.SetAttributeValue("r", CellReferenceConverter.GetCellFromCoordinates(columnIndex, rowIndex));
                }
                else if (CellReferenceConverter.TryParseCellReference(cellReference.Value, out var explicitColumnIndex, out _))
                {
                    columnIndex = explicitColumnIndex;
                }
            }
        }
    }

    private void GetMergeCells(XElement worksheet)
    {
        if (worksheet.Element(SpreadsheetNs + "mergeCells") is not { } mergeCells)
            return;

        var newMergeCells = new XElement(mergeCells);
        mergeCells.Remove();

        foreach (var cell in newMergeCells.Elements())
        {
            var mergeCell = new XMergeCell(cell);
            _xMergeCellInfos[mergeCell.XY1] = mergeCell;
        }
    }

    // A merge is carried through the fill by the <c> of its top-left cell, but a blank cell with the default
    // style may be left out of sheetData, and so may a row with no cells. Add an empty <c> (and <row>) for
    // such a merge, otherwise it is not written back.
    private void AddMissingMergeAnchorCells(XElement sheetData)
    {
        if (_xMergeCellInfos.Count == 0)
            return;

        var rowsByIndex = new Dictionary<int, XElement>();
        var groups = new List<(int Start, int End)>();
        var groupStart = 0;
        foreach (var row in sheetData.Elements(SpreadsheetNs + "row"))
        {
            if (!int.TryParse(row.Attribute("r")?.Value, out var rowIndex))
                continue;

            rowsByIndex[rowIndex] = row;
            var values = row.Elements(SpreadsheetNs + "c").Select(c => c.Value).ToList();
            if (values.Contains("@group"))
                groupStart = rowIndex;
            else if (values.Contains("@endgroup") && groupStart > 0)
            {
                groups.Add((groupStart, rowIndex));
                groupStart = 0;
            }
        }

        foreach (var mergeCell in _xMergeCellInfos.Values)
        {
            if (!rowsByIndex.TryGetValue(mergeCell.Y1, out var row))
            {
                // A group repeats its body by the number of rows it has, so a row added inside it
                // would change where each pass is written. Leave such merges as they are.
                if (groups.Any(g => mergeCell.Y1 > g.Start && mergeCell.Y1 < g.End))
                    continue;

                row = new XElement(SpreadsheetNs + "row", new XAttribute("r", mergeCell.Y1));
                var nextRow = sheetData.Elements(SpreadsheetNs + "row")
                    .FirstOrDefault(r => int.TryParse(r.Attribute("r")?.Value, out var index) && index > mergeCell.Y1);

                if (nextRow is null)
                    sheetData.Add(row);
                else
                    nextRow.AddBeforeSelf(row);

                rowsByIndex[mergeCell.Y1] = row;
            }

            var cells = row.Elements(SpreadsheetNs + "c").ToList();
            if (cells.Any(c => c.Attribute("r")?.Value == mergeCell.XY1))
                continue;

            var anchor = new XElement(SpreadsheetNs + "c", new XAttribute("r", mergeCell.XY1));
            var nextCell = cells.FirstOrDefault(c =>
                c.Attribute("r")?.Value is { } r &&
                CellReferenceConverter.GetNumericalIndex(StringHelper.GetLetters(r)) > mergeCell.X1);

            if (nextCell is null)
                row.Add(anchor);
            else
                nextCell.AddBeforeSelf(anchor);
        }
    }

    private static IEnumerable<ConditionalFormatRange> ParseConditionalFormatRanges(XElement worksheet)
    {
        // sqref is on each <conditionalFormatting>, the <cfRule> elements inside it only hold the rules
        foreach (var format in worksheet.Elements(SpreadsheetNs + "conditionalFormatting"))
        {
            var ranges = format.Attribute("sqref")?.Value.Split(' ');
            if (ranges is null)
                continue;

            List<Range> rangeList = [];
            foreach (var range in ranges)
            {
                var rangeValue = range.Split(':');
                if (rangeValue.Length == 0)
                    continue;

                if (rangeValue.Length == 1)
                {
                    if (CellRegex.Match(rangeValue[0]) is not { Success: true } match)
                        continue;

                    var row = int.Parse(match.Groups[2].Value);
                    var column = CellReferenceConverter.GetNumericalIndex(match.Groups[1].Value);

                    rangeList.Add(new Range
                    {
                        StartColumn = column,
                        StartRow = row,
                        EndColumn = column,
                        EndRow = row
                    });
                }
                else if (CellRegex.Match(rangeValue[0]) is { Success: true } match1 &&
                         CellRegex.Match(rangeValue[1]) is { Success: true } match2)
                {
                    rangeList.Add(new Range
                    {
                        StartColumn = CellReferenceConverter.GetNumericalIndex(match1.Groups[1].Value),
                        StartRow = int.Parse(match1.Groups[2].Value),
                        EndColumn = CellReferenceConverter.GetNumericalIndex(match2.Groups[1].Value),
                        EndRow = int.Parse(match2.Groups[2].Value)
                    });
                }
            }

            yield return new ConditionalFormatRange
            {
                Node = format,
                Ranges = rangeList
            };
        }
    }

    [CreateSyncVersion]
    private async Task WriteSheetXmlAsync(XmlWriter writer, XElement worksheet, XElement sheetData, bool mergeCells = false, CancellationToken cancellationToken = default)
    {
        // TODO: Can we make this less complex?

        using var serializer = new ScopedXmlSerializer();
        var worksheetScope = CreateWorksheetScope(worksheet);
        SetRowScope(worksheetScope, sheetData, serializer);

        var conditionalFormatRanges = ParseConditionalFormatRanges(worksheet).ToList();
        var conditionalFormatReplacements = new Dictionary<(int FormatIndex, int RangeIndex), List<Range>>();

        sheetData.RemoveAll();
        worksheet.Elements(SpreadsheetNs + "conditionalFormatting").Remove();
        
        var prefix = worksheet.GetPrefixOfNamespace(SpreadsheetNs);
        var fullPrefix = !string.IsNullOrEmpty(prefix) ? $"{prefix}:" : "";

        // Detached elements are serialized in the worksheet scope, so a local declaration can shadow an inherited prefix.
        var phoneticPr = worksheet.Element(SpreadsheetNs + "phoneticPr");
        phoneticPr?.Remove();

        // Extract autoFilter - must be written before mergeCells and phoneticPr per ECMA-376
        var autoFilter = worksheet.Element(SpreadsheetNs + "autoFilter");
        autoFilter?.Remove();

        var beforeSheetData = worksheet.Element(SpreadsheetNs + "sheetData")?.ElementsBeforeSelf() ?? [];
        var afterSheetData = (worksheet.Element(SpreadsheetNs + "sheetData")?.ElementsAfterSelf() ?? []).ToList();

        // Extract all elements that come after sheetData but before autoFilter to insert them back after the data has been handled
        var betweenSheetDataAndAutoFilter = afterSheetData.FindAll(e =>
            e.Name.LocalName is "sheetCalcPr" or "sheetProtection" or "protectedRanges" or "scenarios");
        afterSheetData.RemoveAll(e =>
            e.Name.LocalName is "sheetCalcPr" or "sheetProtection" or "protectedRanges" or "scenarios");
        
        // Extract all elements that come after autoFilter but before mergeCells to add them back at the correct place after autoFilter has been handled
        var betweenAutoFilterAndMergeCells = afterSheetData.FindAll(e =>
            e.Name.LocalName is "sortState" or "dataConsolidate" or "customSheetViews");
        afterSheetData.RemoveAll(e =>
            e.Name.LocalName is "sortState" or "dataConsolidate" or "customSheetViews");

        // Shadowing the remaining elements in afterSheetData to mark that they are to be inserted after mergeCells has been handled
        var afterMergeCells = afterSheetData;

        await writer.WriteStartElementAsync(null, "worksheet", Schemas.SpreadsheetmlXmlMain).ConfigureAwait(false);

        // The declarations come first: an attribute whose prefix is declared further on (mc:Ignorable of a worksheet written by ClosedXML) would get a prefix of its own from the writer (p3), next to the declared one.
        foreach (var attr in worksheet.Attributes().OrderBy(a => !a.IsNamespaceDeclaration))
        {
            var (nsPrefix, ns) = attr is { IsNamespaceDeclaration: true, Name.LocalName: not "xmlns" } 
                ? ("xmlns", null as string) 
                : (null, attr.Name.NamespaceName);

            await writer.WriteAttributeStringAsync(nsPrefix, attr.Name.LocalName, ns, attr.Value).ConfigureAwait(false);
        }

        foreach (var beforeElement in beforeSheetData)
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

        if (mergeCells)
        {
            MergeCells(_xRowInfos);
        }

        #region Generate rows and cells

        int rowIndexDiff = 0;

        // for formula cells
        int enumrowstart = -1;
        int enumrowend = -1;

        // for grouped cells
        bool groupingStarted = false;
        int groupStartCount = 0; // the @group rows left out so far
        int groupStartRowIndex = 0;
        IList<object>? cellIEnumerableValues = null;
        bool isCellIEnumerableValuesSet = false;
        int cellIEnumerableValuesIndex = 0;
        int groupRowCount = 0;
        int headerDiff = 0;
        bool isFirstRound = true;
        string prevHeader = "";
        int mergeRowCount = 0;

        for (int rowNo = 0; rowNo < _xRowInfos.Count; rowNo++)
        {
            var isHeaderRow = false;
            var currentHeader = "";

            var rowInfo = _xRowInfos[rowNo];
            var row = rowInfo.Row;

            SpecialCellType specialCellType = default;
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
            
            if (specialCellType == SpecialCellType.Group)
            {
                groupingStarted = true;
                groupStartCount++;
                groupStartRowIndex = rowNo;
                isFirstRound = true;
                prevHeader = "";
                continue;
            }
            else if (specialCellType == SpecialCellType.Endgroup)
            {
                // Without an open group there is nothing to repeat or to close: the marker row is only left out
                if (!groupingStarted)
                    continue;

                // The rows are only repeated while the group has an item left. A group without rows has no items at all.
                if (cellIEnumerableValues is null || cellIEnumerableValuesIndex >= cellIEnumerableValues.Count - 1)
                {
                    groupingStarted = false;
                    groupStartRowIndex = 0;
                    cellIEnumerableValues = null;
                    isCellIEnumerableValuesSet = false;
                    headerDiff++;
                    continue;
                }

                rowNo = groupStartRowIndex;
                cellIEnumerableValuesIndex++;
                isFirstRound = false;
                continue;
            }
            else if (specialCellType == SpecialCellType.Header)
            {
                isHeaderRow = true;
            }
            else if (mergeCells && specialCellType == SpecialCellType.Merge)
            {
                mergeRowCount++;
                continue;
            }

            if (groupingStarted && !isCellIEnumerableValuesSet)
            {
                cellIEnumerableValues = rowInfo.CellIlListValues ?? rowInfo.CellIEnumerableValues?.Cast<object>().ToList() ?? [];
                isCellIEnumerableValuesSet = true;
            }

            // headerDiff counts the @endgroup rows and the headers left out, so the @group rows are subtracted on their own
            var groupingRowDiff = groupStartCount > 0
                ? cellIEnumerableValuesIndex * groupRowCount - headerDiff - groupStartCount : 0;

            if (groupingStarted)
            {
                if (isFirstRound)
                {
                    groupRowCount++;
                }

                if (cellIEnumerableValues is not null)
                {
                    rowInfo.CellIEnumerableValuesCount = 1;

                    var listValue = new List<object> { cellIEnumerableValues[cellIEnumerableValuesIndex] };
                    rowInfo.CellIEnumerableValues = listValue;
                    rowInfo.CellIlListValues = listValue;
                }
            }

            if (row.Attribute("r")?.Value is not { } rVal || !int.TryParse(rVal, out var originRowIndex))
                throw new NotSupportedException("The format of the chosen template is not currently supported.");

            var newRowIndex = originRowIndex + rowIndexDiff + groupingRowDiff - mergeRowCount;
            var (rowStartTag, rowEndTag, addedRowPrefix) = SerializeRowTags(row, serializer);
            var innerXml = SerializeRowContent(row, addedRowPrefix, serializer);

            var rowXml = new StringBuilder(rowStartTag);
            if (rowInfo.CellIEnumerableValues is not null)
            {
                enumrowstart = newRowIndex;
                var generateCellValuesContext = new GenerateCellValuesContext
                {
                    CurrentHeader = currentHeader,
                    HeaderDiff = headerDiff,
                    EnumerableIndex = 0,
                    IsFirst = true,
                    NewRowIndex = newRowIndex,
                    PrevHeader = prevHeader,
                    RowIndexDiff = rowIndexDiff,
                };

                generateCellValuesContext = await GenerateCellValuesAsync(generateCellValuesContext, rowEndTag, addedRowPrefix, writer, serializer, rowXml, mergeRowCount, isHeaderRow, rowInfo, row, groupingRowDiff, innerXml, rowStartTag, row, cancellationToken).ConfigureAwait(false);

                rowIndexDiff = generateCellValuesContext.RowIndexDiff;
                // Only active groups need skipped-item counts. Outside a group,
                // RowIndexDiff already accounts for emitted rows; a fully skipped header removes one template row.
                if (!groupingStarted)
                {
                    if (generateCellValuesContext.IsFirst && generateCellValuesContext.HeaderDiff > headerDiff)
                        rowIndexDiff--;
                }
                else
                    headerDiff = generateCellValuesContext.HeaderDiff;

                prevHeader = generateCellValuesContext.PrevHeader;
                newRowIndex = generateCellValuesContext.NewRowIndex;

                enumrowend = newRowIndex - 1;

                for (var formatIndex = 0; formatIndex < conditionalFormatRanges.Count; formatIndex++)
                {
                    var ranges = conditionalFormatRanges[formatIndex].Ranges;
                    for (var rangeIndex = 0; rangeIndex < ranges.Count; rangeIndex++)
                    {
                        var range = ranges[rangeIndex];
                        if (!range.ContainsRow(originRowIndex))
                            continue;

                        var key = (formatIndex, rangeIndex);
                        if (!conditionalFormatReplacements.TryGetValue(key, out var replacements))
                            conditionalFormatReplacements[key] = replacements = [];

                        // A fully skipped header emits no rows, so its range must be removed rather than
                        // rewritten to an invalid range such as A1:A0. Ranges that it does not cover remain.
                        if (enumrowend >= enumrowstart)
                            replacements.Add(range with { StartRow = enumrowstart, EndRow = enumrowend });
                    }
                }
            }
            else
            {
                rowXml.Append($@" r=""{newRowIndex}"">")
                    .Append(innerXml)
                    .Replace("{{$rowindex}}", newRowIndex.ToString())
                    .Replace("{{$enumrowstart}}", enumrowstart.ToString())
                    .Replace("{{$enumrowend}}", enumrowend.ToString())
                    .Append(rowEndTag);

                ProcessFormulas(rowXml, newRowIndex, serializer);
                var capturedRowXml = CaptureAndClearImageMarkers(rowXml.ToString(), _currentSheetIndex, serializer);
                await writer.WriteRawAsync(capturedRowXml).ConfigureAwait(false);

                //mergecells
                if (rowInfo.RowMercells is null)
                    continue;

                foreach (var mergeCell in rowInfo.RowMercells)
                {
                    var newMergeCell = new XMergeCell(mergeCell);
                    newMergeCell.Y1 = newMergeCell.Y1 + rowIndexDiff + groupingRowDiff - mergeRowCount;
                    newMergeCell.Y2 = newMergeCell.Y2 + rowIndexDiff + groupingRowDiff - mergeRowCount;
                    _newXMergeCellInfos.Add(newMergeCell);
                }
            }
            // get the row's all mergecells then update the rowindex
        }

        #endregion

        var newConditionalFormatRanges = new List<ConditionalFormatRange>();
        for (var formatIndex = 0; formatIndex < conditionalFormatRanges.Count; formatIndex++)
        {
            var conditionalFormat = conditionalFormatRanges[formatIndex];
            var ranges = new List<Range>();
            var wasUpdated = false;
            for (var rangeIndex = 0; rangeIndex < conditionalFormat.Ranges.Count; rangeIndex++)
            {
                if (conditionalFormatReplacements.TryGetValue((formatIndex, rangeIndex), out var replacements))
                {
                    wasUpdated = true;
                    ranges.AddRange(replacements);
                }
                else
                {
                    ranges.Add(conditionalFormat.Ranges[rangeIndex]);
                }
            }

            if (!wasUpdated)
            {
                newConditionalFormatRanges.Add(conditionalFormat);
                continue;
            }

            if (ranges.Count == 0 || conditionalFormat.Node is null)
                continue;

            var newConditionalFormat = new XElement(conditionalFormat.Node);
            newConditionalFormat.SetAttributeValue("sqref",
                string.Join(" ", ranges.Select(r => $"{CellReferenceConverter.GetAlphabeticalIndex(r.StartColumn)}{r.StartRow}:{CellReferenceConverter.GetAlphabeticalIndex(r.EndColumn)}{r.EndRow}")));
            newConditionalFormatRanges.Add(new ConditionalFormatRange
            {
                Node = newConditionalFormat,
                Ranges = ranges
            });
        }

        await writer.WriteEndElementAsync().ConfigureAwait(false);

        // ECMA-376 element order: sheetData → sheetCalcPr → sheetProtection → protectedRanges → scenarios →
        // autoFilter → sortState → dataConsolidate → customSheetViews → mergeCells → phoneticPr → conditionalFormatting
        // 0. elements of the original sheet that must come before autoFilter and mergeCells (#1077)
        foreach (var element in betweenSheetDataAndAutoFilter)
        {
            await element.WriteToAsync(writer, cancellationToken).ConfigureAwait(false);
        }

        // 1. autoFilter (must come before mergeCells)
        if (autoFilter is not null)
        {
            await WriteElementInScopeAsync(writer, worksheetScope, autoFilter, serializer, cancellationToken).ConfigureAwait(false);
        }

        // 1b. elements of the original sheet that sit between autoFilter and mergeCells
        foreach (var element in betweenAutoFilterAndMergeCells)
        {
            await element.WriteToAsync(writer, cancellationToken).ConfigureAwait(false);
        }

        // 2. mergeCells
        if (_newXMergeCellInfos.Count != 0)
        {
            await writer.WriteRawAsync($"<{fullPrefix}mergeCells count=\"{_newXMergeCellInfos.Count}\">").ConfigureAwait(false);
            foreach (var cell in _newXMergeCellInfos)
            {
                await writer.WriteRawAsync(cell.ToXmlString(prefix)).ConfigureAwait(false);
            }
            await writer.WriteRawAsync($"</{fullPrefix}mergeCells>\r\n").ConfigureAwait(false);
        }

        // 3. phoneticPr
        if (phoneticPr is not null)
        {
            await WriteElementInScopeAsync(writer, worksheetScope, phoneticPr, serializer, cancellationToken).ConfigureAwait(false);
        }

        // 4. conditionalFormatting
        foreach (var conditionalFormat in newConditionalFormatRanges)
        {
            if (conditionalFormat.Node is not { } conditionalFormatNode)
                continue;

            await WriteElementInScopeAsync(writer, worksheetScope, conditionalFormatNode, serializer, cancellationToken).ConfigureAwait(false);
        }

        var hasImagesForSheet = _files.Exists(file => file.SheetIndex == _currentSheetIndex && file.IsImage);
        var shouldWriteDrawing = hasImagesForSheet && !worksheet.Elements(SpreadsheetNs + "drawing").Any();
        var drawingWritten = false;

        foreach (var afterElement in afterMergeCells)
        {
            if (shouldWriteDrawing && !drawingWritten)
            {
                var isDrawingPrecedingElement = afterElement.Name.LocalName is "legacyDrawing" or "legacyDrawingHF"
                    or "drawingHF" or "picture" or "oleObjects" or "controls" or "webPublishItems" or "tableParts" or "extLst";

                if (isDrawingPrecedingElement)
                {
                    await WriteDrawingReferenceAsync(writer, prefix, _currentSheetIndex).ConfigureAwait(false);
                    drawingWritten = true;
                }
            }

            await afterElement.WriteToAsync(writer, cancellationToken).ConfigureAwait(false);
        }

        if (shouldWriteDrawing && !drawingWritten)
        {
            await WriteDrawingReferenceAsync(writer, prefix, _currentSheetIndex).ConfigureAwait(false);
        }

        await writer.WriteEndElementAsync().ConfigureAwait(false);
    }

    //todo: refactor in a way that needs less parameters
    [CreateSyncVersion]
    private async Task<GenerateCellValuesContext> GenerateCellValuesAsync(
        GenerateCellValuesContext generateCellValuesContext, 
        string rowEndTag,
        string? addedRowPrefix,
        XmlWriter writer,
        ScopedXmlSerializer serializer,
        StringBuilder rowXml, 
        int mergeRowCount, 
        bool isHeaderRow, 
        XRowInfo rowInfo, 
        XElement row, 
        int groupingRowDiff,
        string innerXml,
        string rowStartTag,
        XElement rowElement, 
        CancellationToken cancellationToken = default)
    {
        var rowIndexDiff = generateCellValuesContext.RowIndexDiff;
        var headerDiff = generateCellValuesContext.HeaderDiff;
        var prevHeader = generateCellValuesContext.PrevHeader;
        var newRowIndex = generateCellValuesContext.NewRowIndex;
        var isFirst = generateCellValuesContext.IsFirst;
        var iEnumerableIndex = generateCellValuesContext.EnumerableIndex;
        var currentHeader = generateCellValuesContext.CurrentHeader;
        var canRemoveEmptyValuesDirectly = CanRemoveEmptyCellValuesDirectly(rowElement);
        var headerPlaceholders = isHeaderRow
            ? row.Elements(SpreadsheetNs + "c")
                .SelectMany(cell => LiteralTemplateRegex.Matches(cell.Value).Cast<Match>())
                .Select(match => match.Groups[1].Value)
                .ToArray()
            : [];

        // https://github.com/mini-software/MiniExcel/issues/771 Saving by template introduces unintended value replication in each row #771
        var notFirstRowElement = new XElement(rowElement);
        var wholeCellKeys = new HashSet<string>();
        foreach (var cell in notFirstRowElement.Elements(SpreadsheetNs + "c"))
        {
            var value = cell.Element(SpreadsheetNs + "v") ?? cell.Element(SpreadsheetNs + "is")?.Element(SpreadsheetNs + "t");
            if (value is null)
                continue;

            var text = value.Value;
            if (!NonTemplateRegex.IsMatch(text))
                value.Value = string.Empty;
            else if (GetWholeCellKey(text) is { } key)
                wholeCellKeys.Add(key);
        }

        var replacements = new Dictionary<string, string>();
        var nullKeys = new HashSet<string>();
        MatchEvaluator replace = match => replacements.GetValueOrDefault(match.Groups[1].Value, string.Empty);
        Func<string, bool> isNullKey = key =>
        {
            if (nullKeys.Contains(key))
                return true;

            // A dictionary can supply an explicit dotted key even when its parent is null.
            if (replacements.ContainsKey(key))
                return false;

            foreach (var parent in nullKeys)
            {
                if (key.Length > parent.Length && key[parent.Length] == '.' && key.StartsWith(parent, StringComparison.Ordinal))
                    return true;
            }

            return false;
        };

        foreach (var item in rowInfo.CellIEnumerableValues)
        {
            replacements.Clear();
            nullKeys.Clear();
            iEnumerableIndex++;

            rowXml.Clear()
                .Append(rowStartTag)
                .Append($@" r=""{newRowIndex}"">")
                .Append(innerXml)
                .Replace("{{$rowindex}}", newRowIndex.ToString())
                .Append(rowEndTag);

            var rowXmlString = rowXml.ToString();
            var extract = "";
            string? newCellValue = null;

            var ifIndex = rowXmlString.IndexOf("@if", StringComparison.Ordinal);
            var endifIndex = rowXmlString.IndexOf("@endif", StringComparison.Ordinal);

            if (ifIndex != -1 && endifIndex != -1)
            {
                extract = rowXmlString.Substring(ifIndex, endifIndex - ifIndex + 6);
            }
            var lines = SplitIfBlock(extract);

            var isDictOrTable = rowInfo.IsDictionary || rowInfo.IsDataTable;
            var dict = item as IDictionary<string, object?>;
            var dataRow = item as DataRow;

            for (var i = 0; i < lines.Length; i++)
            {
                if (lines[i].Contains("@if") || lines[i].Contains("@elseif"))
                {
                    // The line comes from the cell XML, where ">" and "<" are stored as "&gt;" and "&lt;"
                    var newLines = System.Net.WebUtility.HtmlDecode(lines[i])
                        .Replace("@elseif(", "")
                        .Replace("@if(", "")
                        .Replace(")", "")
                        .Split(' ');

                    object? value;
                    if (rowInfo.IsDictionary)
                    {
                        value = dict![newLines[0]];
                    }
                    else if (rowInfo.IsDataTable)
                    {
                        value = dataRow![newLines[0]];
                    }
                    else
                    {
                        var prop = rowInfo.PropsMap[newLines[0]];
                        value = prop.PropertyInfoOrFieldInfo switch
                        {
                            PropertyInfoOrFieldInfo.PropertyInfo => prop.PropertyInfo.GetValue(item),
                            PropertyInfoOrFieldInfo.FieldInfo => prop.FieldInfo.GetValue(item),
                            _ => string.Empty
                        };
                    }

                    if (EvaluateStatement(value, newLines[1], newLines[2]))
                    {
                        newCellValue = lines[i + 1];
                        break;
                    }
                }
                else if (lines[i].Contains("@else"))
                {
                    newCellValue = lines[i + 1];
                    break;
                }
            }

            if (newCellValue is not null)
            {
                rowXml.Replace(extract, newCellValue);
            }

            string substXmlRow;
            if (item is null)
            {
                substXmlRow = rowXml.ToString();
                if (wholeCellKeys.Count > 0 || newCellValue is not null)
                    substXmlRow = ClearNullCells(substXmlRow, static _ => true, serializer);

                substXmlRow = ReplaceCollectionPlaceholders(substXmlRow, static _ => string.Empty);
            }
            else
            {
                foreach (var prop in rowInfo.PropsMap)
                {
                    var propInfo = prop.Value.PropertyInfo;
                    var name = isDictOrTable ? prop.Key : propInfo.Name;
                    var key = $"{rowInfo.IEnumerablePropName}.{name}";

                    object? cellValue;
                    if (rowInfo.IsDictionary)
                    {
                        if (!dict!.TryGetValue(prop.Key, out cellValue))
                            continue;
                    }
                    else if (rowInfo.IsDataTable)
                    {
                        cellValue = dataRow![prop.Key];
                    }
                    else
                    {
                        cellValue = propInfo.GetValue(item);
                    }

                    if (cellValue is null)
                    {
                        // A skipped null entry must not hide a value already flattened under the same key.
                        if (!replacements.ContainsKey(key))
                            nullKeys.Add(key);
                        continue;
                    }

                    var type = isDictOrTable
                        ? prop.Value.UnderlyingMemberType
                        : Nullable.GetUnderlyingType(propInfo.PropertyType) ?? propInfo.PropertyType;

                    // The values of a dictionary key can have different types, so each value is formatted by its own type. Only a boolean
                    // depends on the type of the key: it is "1" or "0" in a boolean cell, but "True" or "False" in a text cell.
                    var isDictionaryBoolean = rowInfo.IsDictionary && cellValue is bool;
                    if (rowInfo.IsDictionary && !isDictionaryBoolean)
                        type = cellValue.GetType();

                    var replacementValue = GetFormattedValueWithImages(propInfo, cellValue, type);
                    
                    nullKeys.Remove(key);
                    replacements[key] = replacementValue;
                    if (cellValue is not byte[] && !isDictionaryBoolean)
                        FlattenAndFormatValues(replacements, nullKeys, key, cellValue, _configuration.RecursivePropertiesMaxDepth, propInfo);

                    rowXml.Replace($"@header{{{{{key}}}}}", replacementValue);

                    // A resolved nested placeholder still contributes through its owning member.
                    if (isHeaderRow && headerPlaceholders.Any(placeholder =>
                        string.Equals(placeholder, key, StringComparison.Ordinal) ||
                        (placeholder.StartsWith(key + ".", StringComparison.Ordinal) && replacements.ContainsKey(placeholder))))
                    {
                        currentHeader += replacementValue;
                    }
                }

                // A header that repeats the previous one is skipped before its placeholders are replaced: the row is not written, so a value that cannot be written as markup (in a comment, for instance) must not stop the fill for it.
                if (isHeaderRow && currentHeader == prevHeader)
                {
                    headerDiff++;
                    continue;
                }

                substXmlRow = rowXml.ToString();
                // A conditional or header replacement can expose a whole-cell placeholder at render time.
                if (nullKeys.Count > 0 && (newCellValue is not null || isHeaderRow || wholeCellKeys.Any(isNullKey)))
                    substXmlRow = ClearNullCells(substXmlRow, isNullKey, serializer);

                substXmlRow = ReplaceCollectionPlaceholders(substXmlRow, replace);
                var conditionalTouchesMarkup = !string.IsNullOrEmpty(newCellValue) && extract.AsSpan().IndexOfAny('<', '>') >= 0;
                substXmlRow = RemoveEmptyCellValues(substXmlRow, canRemoveEmptyValuesDirectly && !conditionalTouchesMarkup);
            }

            rowXml.Clear();
            rowXml.Append(substXmlRow);

            if (isHeaderRow)
            {
                if (currentHeader == prevHeader)
                {
                    headerDiff++;
                    continue;
                }
                else
                {
                    prevHeader = currentHeader;
                }
            }

            // note: only first time need add diff https://user-images.githubusercontent.com/12729184/114494728-6bceda80-9c4f-11eb-9685-8b5ed054eabe.png
            if (!isFirst)
            {
                rowIndexDiff += rowInfo.IEnumerableMercell?.Height ?? 1; //TODO:base on the merge size
            }
            else
            {
                innerXml = SerializeRowContent(notFirstRowElement, addedRowPrefix, serializer);
                isFirst = false;
            }

            var mergeBaseRowIndex = newRowIndex;
            newRowIndex += rowInfo.IEnumerableMercell?.Height ?? 1;

            // Replace {{$rowindex}} in the already-built substXmlRow
            rowXml.Replace("{{$rowindex}}", mergeBaseRowIndex.ToString());

            // replace formulas
            ProcessFormulas(rowXml, newRowIndex, serializer);
            var finalXml = CaptureAndClearImageMarkers(rowXml.ToString(), _currentSheetIndex, serializer);
            await writer.WriteRawAsync(finalXml).ConfigureAwait(false);

            //mergecells
            if (rowInfo.RowMercells is null)
                continue;

            foreach (var mergeCell in rowInfo.RowMercells)
            {
                var newMergeCell = new XMergeCell(mergeCell);
                newMergeCell.Y1 = newMergeCell.Y1 + rowIndexDiff + groupingRowDiff - mergeRowCount;
                newMergeCell.Y2 = newMergeCell.Y2 + rowIndexDiff + groupingRowDiff - mergeRowCount;
                _newXMergeCellInfos.Add(newMergeCell);
            }

            // Last merge one don't add new row, or it'll get duplicate result like : https://github.com/mini-software/MiniExcel/issues/207#issuecomment-824550950
            if (iEnumerableIndex == rowInfo.CellIEnumerableValuesCount)
                continue;

            // https://github.com/mini-software/MiniExcel/assets/12729184/1a699497-57e8-4602-b01e-9ffcfef1478d
            if (rowInfo.IEnumerableMercell?.Height is not { } height)
                continue;

            // https://github.com/mini-software/MiniExcel/issues/207#issuecomment-824518897
            for (int i = 1; i < height; i++)
            {
                mergeBaseRowIndex++;

                var newRow = new XElement(row);
                newRow.SetAttributeValue("r", mergeBaseRowIndex.ToString());

                var oldCells = row.Elements(SpreadsheetNs + "c");
                var newCells = newRow.Elements(SpreadsheetNs + "c");

                // all v replace by empty
                // TODO: remove c/v
                foreach (var (newCell, oldCell) in newCells.Zip(oldCells, (x1, x2) => (x1, x2)))
                {
                    newCell.Attribute("t")?.Remove();
                    newCell.RemoveNodes();
                    newCell.Value = oldCell.Value.Replace("{{$rowindex}}", mergeBaseRowIndex.ToString());
                }

                // the row has the tags of the row it is written for, and the content of its own cells
                await writer.WriteRawAsync($"{rowStartTag} r=\"{mergeBaseRowIndex}\">{SerializeRowContent(newRow, addedRowPrefix, serializer)}{rowEndTag}").ConfigureAwait(false);
            }
        }

        return new GenerateCellValuesContext
        {
            CurrentHeader = currentHeader,
            HeaderDiff = headerDiff,
            EnumerableIndex = iEnumerableIndex,
            IsFirst = isFirst,
            NewRowIndex = newRowIndex,
            PrevHeader = prevHeader,
            RowIndexDiff = rowIndexDiff,
        };
    }

    /// <summary>
    /// Formats the given cell value into a string representation suitable for OpenXml injection.
    /// Handles specific types like booleans, dates, enums, and numeric values.
    /// </summary>
    private static string GetFormattedValue(PropertyInfo? propInfo, object? cellValue, Type? type, CultureInfo culture)
    {
        string? cellValueStr;
        if (cellValue is null or DBNull)
        {
            cellValueStr = "";
        }
        else if (type == typeof(bool))
        {
            cellValueStr = cellValue is true ? "1" : "0";
        }
        else if (type == typeof(DateTime))
        {
            var date = ConvertToDateTimeString(propInfo, cellValue, culture);
            cellValueStr = XmlHelper.EncodeXml(date);
        }
        else if (type?.IsEnum is true)
        {
            // Use the DescriptionAttribute value if it exists, otherwise fallback to the enum string name.
            var stringValue = Enum.GetName(type, cellValue!) ?? "";
            var attr = type.GetField(stringValue)?.GetCustomAttribute<DescriptionAttribute>();
            var description = attr?.Description ?? stringValue;
            
            // Encode the final string to ensure it is safe for XML.
            cellValueStr = XmlHelper.EncodeXml(description);
        }
        else
        {
            cellValueStr = XmlHelper.EncodeXml(cellValue?.ToString());
            if (TypeHelper.IsNumericType(type) && decimal.TryParse(cellValueStr, out var decimalValue))
            {
                cellValueStr = decimalValue.ToString(CultureInfo.InvariantCulture);
            }
        }

        // escaping formulas
        var tempReplacement = cellValueStr ?? "";
        return tempReplacement.StartsWith("$=") || tempReplacement.StartsWith("=")
            ? $"&apos;{tempReplacement}"
            : tempReplacement;
    }

    private static void MergeCells(List<XRowInfo> xRowInfos)
    {
        var mergeTaggedColumns = new Dictionary<XChildNode, XChildNode>();
        var columns = xRowInfos
            .SelectMany(s => s.Row.Elements(SpreadsheetNs + "c"))
            .Where(s => !string.IsNullOrEmpty(s.Value))
            .Select(s =>
            {
                var att = s.Attribute("r");
                return new XChildNode
                {
                    InnerText = s.Value,
                    ColIndex = StringHelper.GetLetters(att.Value),
                    RowIndex = StringHelper.GetNumber(att.Value)
                };
            })
            .OrderBy(x => x.RowIndex)
            .ToList();

        var mergeColumns = columns.Where(s => s.InnerText?.Contains("@merge") is true).ToList();
        var endMergeColumns = columns.Where(s => s.InnerText?.Contains("@endmerge") is true).ToList();
        var mergeLimitColumn = mergeColumns.FirstOrDefault(x => x.InnerText?.Contains("@mergelimit") is true);

        foreach (var mergeColumn in mergeColumns)
        {
            var endMergeColumn = endMergeColumns.FirstOrDefault(s =>
                s.ColIndex == mergeColumn.ColIndex && s.RowIndex > mergeColumn.RowIndex);

            if (endMergeColumn is not null)
            {
                mergeTaggedColumns[mergeColumn] = endMergeColumn;
            }
        }

        if (mergeTaggedColumns.Count <= 0)
            return;

        var calculatedColumns = new List<XChildNode>();
        foreach (var taggedColumn in mergeTaggedColumns)
        {
            calculatedColumns.AddRange(columns.Where(x =>
                x.ColIndex == taggedColumn.Key.ColIndex && 
                x.RowIndex > taggedColumn.Key.RowIndex &&
                x.RowIndex < taggedColumn.Value.RowIndex));
        }

        var lastMergeCellIndexes = new Dictionary<int, MergeCellIndex>();
        foreach (var rowInfo in xRowInfos)
        {
            var row = rowInfo.Row;
            var childNodes = row.Elements();

            foreach (var node in childNodes)
            {
                var att = node.Attribute("r");
                var nodeLetter = StringHelper.GetLetters(att.Value);
                var nodeNumber = StringHelper.GetNumber(att.Value);

                if (!string.IsNullOrEmpty(node.Value))
                {
                    var xmlNodes = calculatedColumns
                        .Where(j =>
                            j.InnerText == node.Value &&
                            j.ColIndex == nodeLetter)
                        .OrderBy(s => s.RowIndex)
                        .ToList();

                    if (xmlNodes.Count > 1)
                    {
                        if (mergeLimitColumn is not null)
                        {
                            var limitedNode = calculatedColumns.First(j =>
                                j.ColIndex == mergeLimitColumn.ColIndex && j.RowIndex == nodeNumber);

                            var limitedMaxNode = calculatedColumns.Last(j =>
                                j.ColIndex == mergeLimitColumn.ColIndex && j.InnerText == limitedNode.InnerText);

                            xmlNodes = xmlNodes
                                .Where(j =>
                                    j.RowIndex >= limitedNode.RowIndex &&
                                    j.RowIndex <= limitedMaxNode.RowIndex)
                                .ToList();
                        }

                        var firstRow = xmlNodes.FirstOrDefault();
                        var lastRow = xmlNodes.LastOrDefault(s =>
                            s.RowIndex <= firstRow?.RowIndex + xmlNodes.Count &&
                            s.RowIndex != firstRow?.RowIndex);

                        if (firstRow is not null && lastRow is not null)
                        {
                            var mergeCell = new XMergeCell(firstRow.ColIndex, firstRow.RowIndex, lastRow.ColIndex, lastRow.RowIndex);
                            var mergeIndexResult = lastMergeCellIndexes.TryGetValue(mergeCell.X1, out var mergeIndex);

                            if (!mergeIndexResult ||
                                mergeCell.Y1 < mergeIndex?.RowStart ||
                                mergeCell.Y2 > mergeIndex?.RowEnd)
                            {
                                lastMergeCellIndexes[mergeCell.X1] = new MergeCellIndex(mergeCell.Y1, mergeCell.Y2);

                                rowInfo.RowMercells ??= [];
                                rowInfo.RowMercells.Add(mergeCell);
                            }
                        }
                    }
                }

                node.SetAttributeValue("r", $"{nodeLetter}{{{{$rowindex}}}}");
            }
        }
    }

    private void ProcessFormulas(StringBuilder rowXml, int rowIndex, ScopedXmlSerializer serializer)
    {
        // exit if no formula is found
        if (!rowXml.ToString().Contains("$="))
            return;

        // the row is parsed in the namespaces of the worksheet: the text that is rendered does not declare them
        var rows = ParseRows(rowXml.ToString());

        var index = 1;
        foreach (var cell in rows.Descendants(SpreadsheetNs + "c"))
        {
            // convert cells starting with '$=' into formulas
            /* Target:
                 <c r="C8" s="3">
                    <f>SUM(C2:C7)</f>
                </c>
            */
            foreach (var str in cell.Elements(SpreadsheetNs + "is"))
            {
                if (str.Value.StartsWith("$="))
                {
                    var fNode = new XElement(SpreadsheetNs + "f");
                    fNode.SetValue(str.Value[2..]);
                    str.AddBeforeSelf(fNode);
                    str.Remove();

                    // the cell no longer holds an inline string; keeping t="inlineStr" without the <is> tag is invalid
                    cell.Attribute("t")?.Remove();

                    // take the column from the cell's own reference — the running index is wrong for
                    // sparse rows (cells without content are not emitted, so position != column)
                    var rAttr = cell.Attribute("r")?.Value;
                    var celRef = string.IsNullOrEmpty(rAttr)
                        ? CellReferenceConverter.GetCellFromCoordinates(index, rowIndex)
                        : rAttr;

                    _calcChainCellRefs.Add(celRef);
                }
            }

            index++;
        }

        rowXml.Clear();
        rowXml.Append(serializer.SerializeContent(rows));
    }

    private static string? ConvertToDateTimeString(PropertyInfo? propInfo, object? cellValue, CultureInfo culture)
    {
        //TODO:c.SetAttribute("t", "d"); and custom format
        var format = propInfo?.GetAttributeValue((MiniExcelFormatAttribute x) => x.Format)
                     ?? propInfo?.GetAttributeValue((MiniExcelColumnAttribute x) => x.Format)
                     ?? "yyyy-MM-dd HH:mm:ss";

        return (cellValue as DateTime?)?.ToString(format, culture);
    }

    private static void InjectSharedStrings(IDictionary<int, string> sharedStrings, IEnumerable<XElement> rows)
    {
        foreach (var row in rows)
        {
            var cells = row.Elements(SpreadsheetNs + "c");
            foreach (var cell in cells)
            {
                var t = cell.Attribute("t");
                var v = cell.Element(SpreadsheetNs + "v");
                
                if (v?.Value is null || t?.Value != ExcelDataTypes.SharedString)
                    continue;

                //needs to check if sharedstring exists or not
                if (sharedStrings is null || !sharedStrings.TryGetValue(int.Parse(v.Value), out var shared))
                    continue;

                // change type = inlineStr and replace its value
                v.Remove();

                var tNode = new XElement(SpreadsheetNs + "t", shared);
                var isNode = new XElement(SpreadsheetNs + "is", tNode);
                cell.Add(isNode);
                cell.SetAttributeValue("t", ExcelDataTypes.InlineString);
            }
        }
    }

    // Excel drops leading and trailing blanks from a <t> without xml:space="preserve" (https://github.com/mini-software/MiniExcel/issues/295).
    // Runs after the single values are filled in; a <t> still holding a placeholder gets its value later, so it is kept as well.
    private static void PreserveInlineStringSpaces(IEnumerable<XElement> rows)
    {
        foreach (var row in rows)
        {
            foreach (var cell in row.Elements(SpreadsheetNs + "c"))
            {
                if (cell.Element(SpreadsheetNs + "is")?.Element(SpreadsheetNs + "t") is not { Value: { Length: > 0 } text } t)
                    continue;

                if (char.IsWhiteSpace(text[0]) || char.IsWhiteSpace(text[text.Length - 1]) || text.Contains("{{"))
                    t.SetAttributeValue(XNamespace.Xml + "space", "preserve");
            }
        }
    }

    private static void CollectDictionaryKeys(IDictionary<string, MemberInfo> propsMap, IDictionary<string, object?> dictionary)
    {
        foreach (var kv in dictionary)
        {
            if (!propsMap.TryGetValue(kv.Key, out var member))
            {
                member = new MemberInfo();
                propsMap.Add(kv.Key, member);
            }

            // Text fits every value, so the other values of the key do not have to be checked.
            if (member.UnderlyingMemberType == typeof(object))
                continue;

            // Empty values do not tell the type of the key: it stays null until the first value that is not empty.
            if (kv.Value is not (null or DBNull))
                member.UnderlyingMemberType = GetCommonType(member.UnderlyingMemberType, kv.Value.GetType());
        }
    }

    /// <summary>
    /// Returns a type that fits the values of both types: a numeric type if both are numeric, otherwise the closest common
    /// base class, which is neither numeric nor boolean if the types differ, so that the cells are written as text.
    /// Strings return <see cref="object"/>, because no other type can change the result.
    /// </summary>
    private static Type GetCommonType(Type? current, Type next)
    {
        if (next == typeof(string))
            return typeof(object);

        if (current is null || current == next)
            return next;

        if (IsNumber(current) && IsNumber(next))
            return TypeHelper.IsNumericType(current) ? current : next; // `byte` and `sbyte` are not written as numbers

        while (!current.IsAssignableFrom(next))
            current = current.BaseType!;

        return current;

        static bool IsNumber(Type type) => !type.IsEnum && Type.GetTypeCode(type) is >= TypeCode.SByte and <= TypeCode.Decimal;
    }

    // Excel counts an empty inline string as a value. Keep the cell and its style, but omit the value and type.
    private static bool TryClearCellValue(XElement cell, XElement value)
    {
        if (cell.Element(SpreadsheetNs + "f") is not null)
            return false;

        if (value.Name == SpreadsheetNs + "v" && value.Attributes().Any(a => !a.IsNamespaceDeclaration))
            return false;

        var content = value.Name == SpreadsheetNs + "t" ? value.Parent! : value;
        if (content.Value != value.Value)
            return false;

        cell.Attribute("t")?.Remove();
        content.Remove();
        return true;
    }

    private static string? GetWholeCellKey(string text)
    {
        // XElement has already decoded the text, so angle brackets are literal, just as in CDATA.
        var match = LiteralTemplateRegex.Match(text);
        return match.Success && match.Length == text.Length ? match.Groups[1].Value : null;
    }

    private string ClearNullCells(string rowXml, Func<string, bool> isNullKey, ScopedXmlSerializer serializer)
    {
        // Check the original placeholders before substitution so literal text and explicit empty strings survive.
        var rows = ParseRows(rowXml);
        var changed = false;
        foreach (var cell in rows.Elements(SpreadsheetNs + "row").Elements(SpreadsheetNs + "c"))
        {
            var value = cell.Element(SpreadsheetNs + "v") ?? cell.Element(SpreadsheetNs + "is")?.Element(SpreadsheetNs + "t");
            if (value is not null && GetWholeCellKey(value.Value) is { } key && isNullKey(key))
                changed |= TryClearCellValue(cell, value);
        }

        return changed ? serializer.SerializeContent(rows) : rowXml;
    }

    private static void SetCellType(XElement cell, string type)
    {
        // Force inlineStr for strings
        if (type == ExcelDataTypes.CalculatedString) 
            type = ExcelDataTypes.InlineString;

        if (type == ExcelDataTypes.InlineString)
        {
            // Ensure <is><t>...</t></is>
            cell.SetAttributeValue("t", ExcelDataTypes.InlineString);

            if (cell.Element(SpreadsheetNs + "v") is { } v)
            {
                var text = v.Value;
                v.Remove();

                var tNode = new XElement(SpreadsheetNs + "t", text);
                var isNode = new XElement(SpreadsheetNs + "is", tNode);

                cell.Add(isNode);
                cell.SetAttributeValue("t", ExcelDataTypes.InlineString);
            }
            else if (cell.Element(SpreadsheetNs + "is") is null)
            {
                // Create empty <is><t></t></is> if neither <v> nor <is> exists
                var tNode = new XElement(SpreadsheetNs + "t");
                var isNode = new XElement(SpreadsheetNs + "is", tNode);

                cell.Add(isNode);
            }
        }
        else
        {
            // Ensure <v>...</v>
            // For numbers/booleans, we remove 't' attribute to let it be default (number) 
            // or we could set it to 'n' explicitly, but removing is safer for general number types
            if (type == ExcelDataTypes.Boolean)
                cell.SetAttributeValue("t", ExcelDataTypes.Boolean);
            else
                cell.Attribute("t")?.Remove();

            if (cell.Element(SpreadsheetNs + "is") is { } isNode)
            {
                var tNode = isNode.Element(SpreadsheetNs + "t");
                var text = tNode?.Value ?? string.Empty;
                isNode.Remove();

                cell.Add(new XElement(SpreadsheetNs + "v", text));
            }
        }
    }

    private void UpdateDimensionAndGetRowsInfo(IDictionary<string, object?> inputMaps, XElement worksheet, IEnumerable<XElement> rows, bool changeRowIndex = true)
    {
        string[] refs;
        if (worksheet.Element(SpreadsheetNs + "dimension") is { } dimension && 
            dimension.Attribute("ref") is { Value: var @ref })
        {
            refs = @ref.Split(':');
        }
        else
        {
            // ==== add dimension element if not found ====

            var firstCell = rows.FirstOrDefault()?.Elements(SpreadsheetNs + "c").FirstOrDefault();
            var lastCell = rows.LastOrDefault()?.Elements(SpreadsheetNs + "c").LastOrDefault();

            var dimStart = firstCell?.Attribute("r")?.Value ?? "";
            var dimEnd = lastCell?.Attribute("r")?.Value ?? "";

            refs = [dimStart, dimEnd];

            dimension = new XElement(SpreadsheetNs + "dimension");
            worksheet.AddFirst(dimension);
        }

        var maxRowIndexDiff = 0;
        foreach (var row in rows)
        {
            // ==== get ienumerable infomation & maxrowindexdiff ====

            var xRowInfo = new XRowInfo { Row = row };
            _xRowInfos.Add(xRowInfo);

            foreach (var cell in row.Elements(SpreadsheetNs + "c"))
            {
                var r = cell.Attribute("r")?.Value;

                // ==== mergecells ====
                if (_xMergeCellInfos.TryGetValue(r, out var merCell))
                {
                    xRowInfo.RowMercells ??= [];
                    xRowInfo.RowMercells.Add(merCell);
                }

                if (changeRowIndex)
                {
                    cell.SetAttributeValue("r", $"{StringHelper.GetLetters(r)}{{{{$rowindex}}}}");
                }

                var v = cell.Element(SpreadsheetNs + "v") ?? cell.Element(SpreadsheetNs + "is")?.Element(SpreadsheetNs + "t");
                if (v?.Value is null)
                    continue;

                var matches = IsExpressionRegex.Matches(v.Value)
                    .Cast<Match>()
                    .Select(x => x.Value)
                    .Distinct()
                    .ToArray();

                var matchCount = matches.Length;
                var isMultiMatch = matchCount > 1 || (matchCount == 1 && v.Value != $"{{{{{matches[0]}}}}}");

                foreach (var formatText in matches)
                {
                    xRowInfo.FormatText = formatText;
                    var propNames = formatText.Split('.');
                    if (propNames[0].StartsWith("$")) //e.g:"$rowindex" it doesn't need to check cell value type
                        continue;

                    // TODO: default if not contain property key, clean the template string
                    if (!inputMaps.TryGetValue(propNames[0], out var cellValue))
                    {
                        if (!_configuration.IgnoreTemplateParameterMissing)
                            throw new KeyNotFoundException($"The parameter '{propNames[0]}' was not found.");

                        v?.Value = v.Value.Replace($"{{{{{propNames[0]}}}}}", "");
                        break;
                    }

                    //cellValue = inputMaps[propNames[0]] - 1. From left to right, only the first set is used as the basis for the list
                    if (cellValue is IEnumerable value and not (string or byte[]))
                    {
                        if (xRowInfo.IEnumerableMercell is null && _xMergeCellInfos.TryGetValue(r, out var info))
                        {
                            xRowInfo.IEnumerableMercell = info;
                        }

                        xRowInfo.CellIEnumerableValues = value;

                        // get ienumerable runtime type
                        if (xRowInfo.IEnumerableGenericType is null) //avoid duplicate to add rowindexdiff (https://user-images.githubusercontent.com/12729184/114851348-522ac000-9e14-11eb-8244-4730754d6885.png)
                        {
                            //TODO: optimize performance?              

                            var first = true;
                            foreach (var element in xRowInfo.CellIEnumerableValues)
                            {
                                xRowInfo.CellIEnumerableValuesCount++;
                                if (xRowInfo.IEnumerableGenericType is null && element is not null)
                                {
                                    xRowInfo.IEnumerablePropName = propNames[0];
                                    xRowInfo.IEnumerableGenericType = element.GetType();

                                    if (element is IDictionary<string, object?> dic)
                                    {
                                        xRowInfo.IsDictionary = true;
                                        xRowInfo.PropsMap = new Dictionary<string, MemberInfo>();
                                        CollectDictionaryKeys(xRowInfo.PropsMap, dic);
                                    }
                                    else
                                    {
                                        var props = xRowInfo.IEnumerableGenericType.GetProperties();
                                        var values = props.ToDictionary(
                                            p => p.Name,
                                            p => new MemberInfo
                                            {
                                                PropertyInfo = p,
                                                PropertyInfoOrFieldInfo = PropertyInfoOrFieldInfo.PropertyInfo,
                                                UnderlyingMemberType = Nullable.GetUnderlyingType(p.PropertyType) ?? p.PropertyType
                                            });

                                        var fields = xRowInfo.IEnumerableGenericType.GetFields();
                                        foreach (var f in fields)
                                        {
                                            if (!values.ContainsKey(f.Name))
                                            {
                                                var propInfo = new MemberInfo
                                                {
                                                    FieldInfo = f,
                                                    PropertyInfoOrFieldInfo = PropertyInfoOrFieldInfo.FieldInfo,
                                                    UnderlyingMemberType = Nullable.GetUnderlyingType(f.FieldType) ?? f.FieldType
                                                };
                                                values.Add(f.Name, propInfo);
                                            }
                                        }

                                        xRowInfo.PropsMap = values;
                                    }
                                }
                                else if (xRowInfo.IsDictionary && element is IDictionary<string, object?> otherDic)
                                {
                                    // Dictionaries of the same collection can have different keys and types of values, so the first one does not describe them all.
                                    // TODO: Collecting the members from the placeholders of the template would be a better solution, because members
                                    // that the template does not use would not be read. It has to cover classes and DataTable as well as dictionaries.
                                    CollectDictionaryKeys(xRowInfo.PropsMap, otherDic);
                                }

                                // ==== get dimension max rowindex ====
                                if (!first) //avoid duplicate add first one, this row not add status  (https://user-images.githubusercontent.com/12729184/114851829-d2512580-9e14-11eb-8e7d-520c89a7ebee.png)
                                    maxRowIndexDiff += xRowInfo.IEnumerableMercell?.Height ?? 1;
                                first = false;
                            }
                        }

                        //TODO: check if not contain 1 index
                        //only check first one match IEnumerable, so only render one collection at same row

                        // Empty collection parameter will get exception  https://gitee.com/dotnetchina/MiniExcel/issues/I4WM67
                        if (xRowInfo.PropsMap is null)
                        {
                            v.Value = v.Value.Replace($"{{{{{propNames[0]}}}}}", propNames[1]);
                            break;
                        }
                        if (!xRowInfo.PropsMap.TryGetValue(propNames[1], out var prop))
                        {
                            // Keep the placeholder so repeated rows retain the surrounding literal text.
                            continue;
                        }

                        // auto check type https://github.com/mini-software/MiniExcel/issues/177
                        var currentType = prop.UnderlyingMemberType;

                        // If the template expression exceeds two levels down the property chain to retrieve the deepest actual type.
                        for (int i = 2; i < propNames.Length; i++)
                        {
                            if (currentType == null) 
                                break;

                            var searchType = Nullable.GetUnderlyingType(currentType) ?? currentType;

                            // Try to find a property first
                            var deepProp = searchType.GetProperty(propNames[i]);
                            if (deepProp != null)
                            {
                                currentType = Nullable.GetUnderlyingType(deepProp.PropertyType) ?? deepProp.PropertyType;
                                continue;
                            }

                            // Fallback to finding a field (for records or public fields)
                            if (searchType.GetField(propNames[i]) is { } deepField)
                            {
                                currentType = Nullable.GetUnderlyingType(deepField.FieldType) ?? deepField.FieldType;
                                continue;
                            }

                            // Break if neither property nor field is found
                            currentType = null; 
                        }

                        var type = currentType;

                        if (isMultiMatch)
                        {
                            SetCellType(cell, ExcelDataTypes.InlineString);
                        }
                        else if (TypeHelper.IsNumericType(type) && !type!.IsEnum)
                        {
                            SetCellType(cell, ExcelDataTypes.Numeric);
                        }
                        else if (Type.GetTypeCode(type) == TypeCode.Boolean)
                        {
                            SetCellType(cell, ExcelDataTypes.Boolean);
                        }
                        else if (Type.GetTypeCode(type) == TypeCode.DateTime)
                        {
                            SetCellType(cell, ExcelDataTypes.InlineString);
                        }

                        break;
                    }
                    else if (cellValue is DataTable dt)
                    {
                        if (xRowInfo.CellIEnumerableValues is null)
                        {
                            xRowInfo.IEnumerablePropName = propNames[0];
                            xRowInfo.IEnumerableGenericType = typeof(DataRow);
                            xRowInfo.IsDataTable = true;

                            var listValues = dt.Rows.Cast<object>().ToList();
                            xRowInfo.CellIEnumerableValues = listValues;
                            xRowInfo.CellIlListValues = listValues;

                            var first = true;
                            foreach (var element in xRowInfo.CellIEnumerableValues)
                            {
                                // ==== get demension max rowindex ====
                                if (!first) //avoid duplicate add first one, this row not add status (https://user-images.githubusercontent.com/12729184/114851829-d2512580-9e14-11eb-8e7d-520c89a7ebee.png)
                                    maxRowIndexDiff++;
                                first = false;
                            }
                            //TODO:need to optimize
                            //maxRowIndexDiff = dt.Rows.Count <= 1 ? 0 : dt.Rows.Count-1;
                            xRowInfo.PropsMap = dt.Columns.Cast<DataColumn>().ToDictionary(col =>
                                col.ColumnName,
                                col => new MemberInfo { UnderlyingMemberType = Nullable.GetUnderlyingType(col.DataType) ?? col.DataType }
                            );
                        }

                        var column = dt.Columns[propNames[1]];
                        if (column is null)
                            continue; // not a column of the table, the placeholder is left empty when the rows are written

                        var type = Nullable.GetUnderlyingType(column.DataType) ?? column.DataType; //avoid nullable
                        if (!xRowInfo.PropsMap.ContainsKey(propNames[1]))
                            throw new InvalidDataException($"{propNames[0]} doesn't have {propNames[1]} property");

                        if (isMultiMatch)
                        {
                            SetCellType(cell, ExcelDataTypes.InlineString);
                        }
                        else if (TypeHelper.IsNumericType(type) && !type.IsEnum)
                        {
                            SetCellType(cell, ExcelDataTypes.Numeric);
                        }
                        else if (Type.GetTypeCode(type) == TypeCode.Boolean)
                        {
                            SetCellType(cell, ExcelDataTypes.Boolean);
                        }
                        else if (Type.GetTypeCode(type) == TypeCode.DateTime)
                        {
                            SetCellType(cell, ExcelDataTypes.InlineString);
                        }
                    }
                    else
                    {
                        // Resolve the full property path so that nested scalars such as {{Company.Logo}} work.
                        var resolvedValue = cellValue;
                        if (propNames.Length > 1 && !TryResolvePropertyPath(cellValue, propNames, resolveNullParent: !isMultiMatch, out resolvedValue))
                            continue;

                        if (GetImageMarker(resolvedValue) is { } imageMarker)
                        {
                            SetCellType(cell, ExcelDataTypes.InlineString);
                            v = cell.Element(SpreadsheetNs + "v") ?? cell.Element(SpreadsheetNs + "is")?.Element(SpreadsheetNs + "t");
                            v?.SetValue(v.Value.Replace($"{{{{{formatText}}}}}", imageMarker));
                            continue;
                        }

                        if (!isMultiMatch && resolvedValue is (null or DBNull) && v is not null && TryClearCellValue(cell, v))
                            continue;

                        // Convert to string using invariant culture: if the current culture were to be set to de-DE or tr-TR
                        // a value such as the date "01.01.2021" would read as the number 1012021 once converted back to decimal,
                        // for "." is utilized as the group separator.
                        var cellValueStr = resolvedValue switch
                        {
                            // Dates are formatted here rather than in a DateTime branch below so that a date inside other
                            // text (e.g.: "Created: {{CreateDate}}") also uses the configured culture.
                            DateTime dateValue => dateValue.ToString("yyyy-MM-dd HH:mm:ss", _configuration.Culture),
                            IFormattable formattable when TypeHelper.IsNumericType(resolvedValue.GetType()) =>
                                formattable.ToString(null, CultureInfo.InvariantCulture),
                            _ => resolvedValue?.ToString()
                        };

                        // No exponent: "1E-30" would underflow decimal to 0, so such values keep their text as before.
                        const NumberStyles allowedNumberStyles =
                            NumberStyles.AllowLeadingWhite | NumberStyles.AllowTrailingWhite | NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint;

                        if (isMultiMatch || resolvedValue is string) // if matchs count over 1 need to set type=str (https://user-images.githubusercontent.com/12729184/114530109-39d46d00-9c7d-11eb-8f6b-52ad8600aca3.png)
                        {
                            SetCellType(cell, ExcelDataTypes.InlineString);
                        }
                        else if (decimal.TryParse(cellValueStr, allowedNumberStyles, CultureInfo.InvariantCulture, out var outV))
                        {
                            SetCellType(cell, ExcelDataTypes.Numeric);
                            cellValueStr = outV.ToString(CultureInfo.InvariantCulture);
                        }
                        else if (resolvedValue is bool b)
                        {
                            SetCellType(cell, ExcelDataTypes.Boolean);
                            cellValueStr = b ? "1" : "0";
                        }

                        if (string.IsNullOrEmpty(cellValueStr) && string.IsNullOrEmpty(cell.Attribute("t")?.Value))
                        {
                            SetCellType(cell, ExcelDataTypes.InlineString);
                        }

                        // Re-acquire v after SetCellType may have changed DOM structure
                        v = cell.Element(SpreadsheetNs + "v") ?? cell.Element(SpreadsheetNs + "is")?.Element(SpreadsheetNs + "t");
                        v?.SetValue(v.Value.Replace($"{{{{{formatText}}}}}", cellValueStr)); //TODO: auto check type and set value
                    }
                }
                //if (xRowInfo.CellIEnumerableValues is not null) //2. From left to right, only the first set is used as the basis for the list
                //    break;
            }
        }

        // e.g <dimension ref=\"A1:B6\" /> we only need to update B6 to BMaxRowIndex
        if (refs.Length == 2)
        {
            var letter = StringHelper.GetLetters(refs[1]);
            var digit = StringHelper.GetNumber(refs[1]);
            dimension.SetAttributeValue("ref", $"{refs[0]}:{letter}{digit + maxRowIndexDiff}");
        }
        else
        {
            var letter = StringHelper.GetLetters(refs[0]);
            var digit = StringHelper.GetNumber(refs[0]);
            dimension.SetAttributeValue("ref", $"A1:{letter}{digit + maxRowIndexDiff}");
        }
    }

    /// <summary>
    /// Splits an @if ... @endif block taken from the cell XML into its lines.
    /// The XML writer writes the line breaks of the cell text as Environment.NewLine ("\r\n" on Windows), and a template
    /// can contain "\r\n" as well, so splitting at '\n' alone would leave a '\r' at the end of every line, and with it at the
    /// end of the last operand of a condition ("Jack\r" is not "Jack") and of the text that is written to the cell.
    /// </summary>
    internal static string[] SplitIfBlock(string block) => block.Replace("\r\n", "\n").Split('\n');

    private static bool EvaluateStatement(object? tagValue, string comparisonOperator, string value)
    {
        return tagValue switch
        {
            // Numbers in the template are read with the invariant culture: with the current culture "3.5" is 35 where "." is the group separator
            double dtg when double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var doubleNumber) => comparisonOperator switch
            {
                "==" => dtg.Equals(doubleNumber),
                "!=" => !dtg.Equals(doubleNumber),
                ">" => dtg > doubleNumber,
                "<" => dtg < doubleNumber,
                ">=" => dtg >= doubleNumber,
                "<=" => dtg <= doubleNumber,
                _ => throw new InvalidDataException($"Invalid comparison oeprator: {comparisonOperator}")
            },
            
            int itg when int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var intNumber) => comparisonOperator switch
            {
                "==" => itg.Equals(intNumber),
                "!=" => !itg.Equals(intNumber),
                ">" => itg > intNumber,
                "<" => itg < intNumber,
                ">=" => itg >= intNumber,
                "<=" => itg <= intNumber,
                _ => throw new InvalidDataException($"Invalid comparison oeprator: {comparisonOperator}")
            },
            
            DateTime dttg when DateTime.TryParse(value, out var date) => comparisonOperator switch
            {
                "==" => dttg.Equals(date),
                "!=" => !dttg.Equals(date),
                ">" => dttg > date,
                "<" => dttg < date,
                ">=" => dttg >= date,
                "<=" => dttg <= date,
                _ => throw new InvalidDataException($"Invalid comparison oeprator: {comparisonOperator}")
            },
            
            string stg => comparisonOperator switch
            {
                "==" => stg == value,
                "!=" => stg != value,
                _ => throw new InvalidDataException($"Invalid comparison oeprator: {comparisonOperator}")
            },
            
            _ => false
        };
    }
}
