namespace MiniExcelLib.OpenXml.Templates;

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

    // Detects placeholders in cell values that should be kept on repeated rows.
    private const string NonTemplatePattern = @".*?\{\{.*?\}\}.*?";

#if NET
    [GeneratedRegex(ExpressionPattern)] private static partial Regex ExpressionRegex();
    private static readonly Regex IsExpressionRegex = ExpressionRegex();
    [GeneratedRegex(CellPattern)] private static partial Regex CellRegexImpl();
    private static readonly Regex CellRegex = CellRegexImpl();
    [GeneratedRegex(NonTemplatePattern)] private static partial Regex NonTemplateRegexImpl();
    private static readonly Regex NonTemplateRegex = NonTemplateRegexImpl();
#else
    private static readonly Regex IsExpressionRegex = new(ExpressionPattern, RegexOptions.Compiled);
    private static readonly Regex CellRegex = new(CellPattern, RegexOptions.Compiled);
    private static readonly Regex NonTemplateRegex = new(NonTemplatePattern, RegexOptions.Compiled);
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

    // The sheet of the template is written in three parts: what comes before the rows, the rows (WriteRowsAsync) and what comes after them.
    // The code of the parts is in OpenXmlTemplate.SheetRows.cs.

    //todo: refactor in a way that needs less parameters
    [CreateSyncVersion]
    private async Task<GenerateCellValuesContext> GenerateCellValuesAsync(
        GenerateCellValuesContext generateCellValuesContext, 
        string rowEndTag,
        string? addedRowPrefix,
        XmlWriter writer,
        ScopedXmlSerializer serializer,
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
        // What the row is made of does not change from one round of a group to the next, so it is made once for the row.
        var plan = GetCollectionRowPlan(rowInfo, rowElement, isHeaderRow, rowStartTag, rowEndTag, innerXml, addedRowPrefix, serializer);
        var binding = plan.Binding;
        var rowXml = _rowBuffer;

        foreach (var item in rowInfo.CellIEnumerableValues)
        {
            iEnumerableIndex++;

            var compiledRow = isFirst ? plan.Rows.First : plan.Rows.Rest;
            binding.Bind(item);
            foreach (var slot in plan.HeaderSlots)
            {
                currentHeader += binding.GetDeclared(slot);
            }

            // A header that repeats the previous one is skipped before it is rendered.
            if (isHeaderRow && item is not null && currentHeader == prevHeader)
            {
                headerDiff++;
                continue;
            }

            rowXml.Length = 0;
            RenderRow(compiledRow, binding, rowXml, newRowIndex, item is null);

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
                isFirst = false;
            }

            var mergeBaseRowIndex = newRowIndex;
            newRowIndex += rowInfo.IEnumerableMercell?.Height ?? 1;

            RegisterFormulaCells(compiledRow.Formulas, mergeBaseRowIndex);
            await writer.WriteRawAsync(rowXml.Chars, 0, rowXml.Length).ConfigureAwait(false);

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
        return StartsWithFormulaMarker(tempReplacement)
            ? $"&apos;{tempReplacement}"
            : tempReplacement;
    }

    // "$=" or "=" at the start, as the culture-sensitive StartsWith finds them. A text that starts with a printable ASCII character other than '$' and '='
    // cannot start with either, so the comparison, which is slow, is only made for the others.
    private static bool StartsWithFormulaMarker(string text) =>
        text.Length != 0 && text[0] is < ' ' or > '~' or '$' or '=' && (text.StartsWith("$=") || text.StartsWith("="));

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
                                        xRowInfo.PropsMap = dic.ToDictionary(
                                            kv => kv.Key,
                                            kv => kv.Value is not null
                                                ? new MemberInfo { UnderlyingMemberType = Nullable.GetUnderlyingType(kv.Value.GetType()) ?? kv.Value.GetType() }
                                                : new MemberInfo { UnderlyingMemberType = typeof(object) });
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
                            v?.Value = v.Value.Replace($"{{{{{propNames[0]}.{propNames[1]}}}}}", "");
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
                        if (propNames.Length > 1 && !TryResolvePropertyPath(cellValue, propNames, out resolvedValue))
                            continue;

                        if (GetImageMarker(resolvedValue) is { } imageMarker)
                        {
                            SetCellType(cell, ExcelDataTypes.InlineString);
                            v = cell.Element(SpreadsheetNs + "v") ?? cell.Element(SpreadsheetNs + "is")?.Element(SpreadsheetNs + "t");
                            v?.SetValue(v.Value.Replace($"{{{{{formatText}}}}}", imageMarker));
                            continue;
                        }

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
