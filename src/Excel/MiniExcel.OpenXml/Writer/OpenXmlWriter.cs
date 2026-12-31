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

using Apache.Luovell.Core.WriteAdapters;
using Apache.Luovell.OpenXml.Charts;
using Apache.Luovell.OpenXml.Reader;
using Apache.Luovell.OpenXml.Styles.Builder;

namespace Apache.Luovell.OpenXml.Writer;

internal sealed partial class OpenXmlWriter : IMiniExcelWriter
{
    private static readonly UTF8Encoding Utf8WithBom = new(true);

    private readonly Stream _stream;
    private readonly ZipArchive _archive;
    
    private readonly OpenXmlConfiguration _configuration;
    private readonly CompressionLevel _compressionLevel;
    private readonly List<SheetDto> _sheets = [];
    private readonly List<FileDto> _files = [];

    // Table parts by sheet index, written once all sheets are done
    private readonly Dictionary<int, string> _tables = [];
    
    private readonly string _sheetName;
    private readonly bool _printHeader;
    private readonly object? _value;

    // the index is 1-based to match how the rels work in OpenXml and to make it more intuitive to reason about them 
    private int _currentSheetIndex;
    private SheetStyleBuilderContext _sheetStyleBuilderContext;


    private OpenXmlWriter(Stream stream, ZipArchive archive, object? value, string sheetName, OpenXmlConfiguration configuration, bool printHeader)
    {
        _stream = stream;

        _configuration = configuration;
        _compressionLevel = configuration.CompressionLevel;
        _archive = archive;

        _value = value;
        _printHeader = printHeader;
        _sheetName = sheetName;

        _sheetStyleBuilderContext = new SheetStyleBuilderContext(_zipContentsMap, _archive, Utf8WithBom, _compressionLevel);
    }

    [CreateSyncVersion]
    internal static async ValueTask<OpenXmlWriter> CreateAsync(Stream stream, object? value, string sheetName, bool printHeader, IMiniExcelConfiguration? configuration, CancellationToken cancellationToken = default)
    {
        ThrowHelper.ThrowIfInvalidSheetName(sheetName);

        var conf = configuration as OpenXmlConfiguration ?? OpenXmlConfiguration.Default;
        if (conf is { EnableAutoWidth: true, FastMode: false })
            throw new InvalidOperationException("Auto width requires fast mode to be enabled");

        // A. Why ZipArchiveMode.Update and not ZipArchiveMode.Create?
        // R. ZipArchiveEntry does not support seeking when Mode is Create.
        var archiveMode = conf.FastMode ? ZipArchiveMode.Update : ZipArchiveMode.Create;
        var archive = await ZipArchive.CreateAsync(stream, archiveMode, true, Utf8WithBom, cancellationToken).ConfigureAwait(false);

        return new OpenXmlWriter(stream, archive, value, sheetName, conf, printHeader);
    }

    [CreateSyncVersion]
    public async Task<int[]> SaveAsAsync(IProgress<int>? progress = null, CancellationToken cancellationToken = default)
    {
#if NET10_0_OR_GREATER
        await using var disposableArchive = _archive.ConfigureAwait(false);
#else
        using var disposableArchive = _archive;
#endif
        foreach (var chartSheet in GetSheets().Select(s => s.Data).OfType<OpenXmlChartSheet>())
        {
            ChartXml.Validate(chartSheet.Chart);
        }

        await CreateZipEntryAsync(ExcelFileNames.Rels, ExcelContentTypes.Relationships, ExcelXml.DefaultRels, cancellationToken).ConfigureAwait(false);

        await using var sbc = _sheetStyleBuilderContext.ConfigureAwait(false);
        var styleBuilder = await GetSheetStyleBuilderAsync(cancellationToken).ConfigureAwait(false);

        var sheets = GetSheets();
        var rowsWritten = new List<int>();

        foreach (var sheet in sheets)
        {
            _sheets.Add(sheet.Sheet); //TODO:remove
            _currentSheetIndex = sheet.Sheet.SheetIdx;

            if (sheet.Data is OpenXmlChartSheet chartSheet)
            {
                await CreateChartSheetXmlAsync(sheet.Sheet, chartSheet.Chart, cancellationToken).ConfigureAwait(false);
                rowsWritten.Add(0);
                continue;
            }

            var rows = await CreateSheetXmlAsync(sheet.Data, sheet.Sheet.Path, progress, cancellationToken).ConfigureAwait(false);
            rowsWritten.Add(rows);
        }

        await styleBuilder.BuildAsync(cancellationToken).ConfigureAwait(false);

        await AddFilesToZipAsync(cancellationToken).ConfigureAwait(false);
        await GenerateSharedStringsAsync(cancellationToken).ConfigureAwait(false);
        await GenerateDrawingRelsAsync(cancellationToken).ConfigureAwait(false);
        await GenerateDrawingsAsync(cancellationToken).ConfigureAwait(false);
        await GenerateTablesAsync(cancellationToken).ConfigureAwait(false);
        await GenerateWorkbookAsync(false, cancellationToken).ConfigureAwait(false);
        await GenerateContentTypesAsync(cancellationToken).ConfigureAwait(false);

        return rowsWritten.ToArray();
    }

    // Table part names, ids and display names must be unique in the workbook, and the existing ones aren't read
    private static void ThrowIfTableInExistingWorkbook(OpenXmlConfiguration configuration)
    {
        if (configuration.Table is not null)
            throw new NotSupportedException("Tables can't be added when inserting a sheet into an existing workbook");
    }

    // The sheets of the workbook a sheet is inserted into, kept as they are
    private void AddExistingSheets(IEnumerable<SheetRecord> rels)
    {
        _sheets.AddRange(rels
            .OrderBy(sheet => sheet.Id)
            .Select(sheet => new SheetDto
            {
                Name = sheet.Name,
                SheetIdx = (int)sheet.Id,
                State = sheet.State,
                IsChartSheet = sheet.IsChartSheet,
                RelationshipTarget = sheet.Path
            })
        );
    }

    // The existing sheet with the name being inserted, which is overwritten, or null for a new sheet
    private SheetDto? GetSheetToOverwrite(bool overwriteSheet)
    {
        var existingSheetDto = _sheets.SingleOrDefault(s => s.Name == _sheetName);
        if (existingSheetDto is null)
            return null;

        if (!overwriteSheet)
            throw new InvalidOperationException($"Sheet \"{_sheetName}\" already exists");

        // A chart sheet's part, relationships and content type differ from a worksheet's
        if (existingSheetDto.IsChartSheet)
            throw new NotSupportedException($"Sheet \"{_sheetName}\" is a chart sheet, which can't be overwritten with data");

        return existingSheetDto;
    }

    [CreateSyncVersion]
    public async Task<int> InsertAsync(bool overwriteSheet = false, IProgress<int>? progress = null, CancellationToken cancellationToken = default)
    {
        if (!_configuration.FastMode)
            throw new InvalidOperationException("Insert requires fast mode to be enabled");
        ThrowIfTableInExistingWorkbook(_configuration);

#if NET10_0_OR_GREATER
        await using var disposableArchive = _archive.ConfigureAwait(false);
#else
        using var disposableArchive = _archive;
#endif
        await using var sbc = _sheetStyleBuilderContext.ConfigureAwait(false);

        var reader = await OpenXmlReader.CreateAsync(_stream, _configuration, leaveOpen: true, cancellationToken: cancellationToken).ConfigureAwait(false);
        await using var disposableReader = reader.ConfigureAwait(false);

        var rels = await OpenXmlReader.GetWorkbookRelsAsync(_archive.Entries, cancellationToken).ConfigureAwait(false) ?? [];

        AddExistingSheets(rels);

        var existingSheetDto = GetSheetToOverwrite(overwriteSheet);

        // GenerateStylesXml must be invoked after validating the overwritesheet parameter to avoid unnecessary style changes.
        var styleBuilder = await GetSheetStyleBuilderAsync(cancellationToken).ConfigureAwait(false);

         var sharedStringsEntry = _archive.GetEntry(ExcelFileNames.SharedStrings);
         if (sharedStringsEntry is not null)
         {
             foreach (var (key, value) in reader.SharedStrings)
             {
                 _sharedStrings[value] = key;
             }
         }

        int rowsWritten;
        if (existingSheetDto is null)
        {
            _currentSheetIndex = (int)rels.Max(m => m.Id) + 1;
            var insertSheetInfo = GetSheetInfos(_sheetName);
            var insertSheetDto = insertSheetInfo.ToDto(_currentSheetIndex);
            _sheets.Add(insertSheetDto);
            rowsWritten = await CreateSheetXmlAsync(_value, insertSheetDto.Path, progress, cancellationToken).ConfigureAwait(false);
        }
        else
        {
            _currentSheetIndex = existingSheetDto.SheetIdx;
            _archive.Entries.Single(s => s.FullName == existingSheetDto.Path).Delete();
            rowsWritten = await CreateSheetXmlAsync(_value, existingSheetDto.Path, progress, cancellationToken).ConfigureAwait(false);
        }

        await styleBuilder.BuildAsync(cancellationToken).ConfigureAwait(false);
        await AddFilesToZipAsync(cancellationToken).ConfigureAwait(false);

        sharedStringsEntry?.Delete();
        await GenerateSharedStringsAsync(cancellationToken).ConfigureAwait(false);

        _archive.Entries.SingleOrDefault(s => s.FullName == ExcelFileNames.DrawingRels(_currentSheetIndex))?.Delete();
        await GenerateDrawingRelAsync(_currentSheetIndex, cancellationToken).ConfigureAwait(false);

        _archive.Entries.SingleOrDefault(s => s.FullName == ExcelFileNames.Drawing(_currentSheetIndex))?.Delete();
        await GenerateDrawingXmlAsync(_currentSheetIndex, cancellationToken).ConfigureAwait(false);
        await GenerateWorkbookAsync(true, cancellationToken).ConfigureAwait(false);
        await InsertContentTypesXmlAsync(cancellationToken).ConfigureAwait(false);

        return rowsWritten;
    }

    [CreateSyncVersion]
    private async Task<int> CreateSheetXmlAsync(object? values, string sheetPath, IProgress<int>? progress, CancellationToken cancellationToken)
    {
        var entry = _archive.CreateEntry(sheetPath, _compressionLevel);
        var rowsWritten = 0;

        var zipStream = await entry.OpenAsync(cancellationToken).ConfigureAwait(false);
        await using var disposableZipStream = zipStream.ConfigureAwait(false);

        var writer = new MiniExcelStreamWriter(zipStream, Utf8WithBom, _configuration.BufferSize);
        await using var disposableWriter = writer.ConfigureAwait(false);

        if (values is null)
        {
            await WriteEmptySheetAsync(writer).ConfigureAwait(false);
        }
        else
        {
            rowsWritten = await WriteValuesAsync(writer, values, cancellationToken, progress).ConfigureAwait(false);
        }

        _zipContentsMap.Add(sheetPath, ExcelContentTypes.Worksheet);
        return rowsWritten;
    }

    [CreateSyncVersion]
    private async Task CreateChartSheetXmlAsync(SheetDto sheet, OpenXmlChart chart, CancellationToken cancellationToken)
    {
        sheet.IsChartSheet = true;
        _charts.Add(sheet.SheetIdx, chart);

        await CreateZipEntryAsync(sheet.Path, ExcelContentTypes.ChartSheet, ChartXml.ChartSheet(sheet.SheetIdx), cancellationToken).ConfigureAwait(false);
        await CreateZipEntryAsync(ExcelFileNames.Chart(sheet.SheetIdx), ExcelContentTypes.Chart, ChartXml.Chart(chart), cancellationToken).ConfigureAwait(false);
    }

    [CreateSyncVersion]
    private static async Task WriteEmptySheetAsync(MiniExcelStreamWriter writer)
    {
        await writer.WriteAsync(ExcelXml.EmptySheetXml).ConfigureAwait(false);
    }

    [CreateSyncVersion]
    private static async Task<long> WriteDimensionPlaceholderAsync(MiniExcelStreamWriter writer)
    {
        var dimensionPlaceholderPostition = await writer.WriteAndFlushAsync(WorksheetXml.StartDimension).ConfigureAwait(false);
        await writer.WriteAsync(WorksheetXml.DimensionPlaceholder).ConfigureAwait(false); // end of code will be replaced

        return dimensionPlaceholderPostition;
    }

    [CreateSyncVersion]
    private static async Task WriteDimensionAsync(MiniExcelStreamWriter writer, int maxRowIndex, int maxColumnIndex, long placeholderPosition)
    {
        // Flush and save position so that we can get back again.
        var position = await writer.FlushAndGetPositionAsync().ConfigureAwait(false);

        writer.SetPosition(placeholderPosition);
        await writer.WriteAndFlushAsync($@"{GetDimensionRef(maxRowIndex, maxColumnIndex)}""").ConfigureAwait(false);

        writer.SetPosition(position);
    }

    [CreateSyncVersion]
    private async Task<int> WriteValuesAsync(MiniExcelStreamWriter writer, object values, CancellationToken cancellationToken, IProgress<int>? progress = null)
    {
        IMiniExcelWriteAdapter? writeAdapter = null;
        if (!MiniExcelWriteAdapterFactory.TryGetAsyncWriteAdapter(values, _configuration, out var asyncWriteAdapter))
        {
            writeAdapter = MiniExcelWriteAdapterFactory.GetWriteAdapter(values, _configuration);
        }

        try
        {
            var count = 0;
            var isKnownCount = writeAdapter?.TryGetKnownCount(out count) is true;

#if SYNC_ONLY
            var mappings = writeAdapter?.GetColumns();
#else
            var mappings = asyncWriteAdapter is not null
                ? await asyncWriteAdapter.GetColumnsAsync().ConfigureAwait(false)
                : writeAdapter?.GetColumns() ?? [];
#endif

            if (mappings is null or [])
            {
                await WriteEmptySheetAsync(writer).ConfigureAwait(false);
                return 0;
            }

            _sheetStyleBuilderContext.UpdateFormatIds(mappings);

            var dropDowns = GetDropDownValidations(mappings!);

            int maxRowIndex;
            var maxColumnIndex = mappings.Count(x => x is not { ExcelIgnoreColumn: true });
            long dimensionPlaceholderPostition = 0;

            await writer.WriteAsync(WorksheetXml.StartWorksheetWithRelationship, cancellationToken).ConfigureAwait(false);

            // We can write the dimensions directly if the row count is known
            if (isKnownCount)
            {
                maxRowIndex = _printHeader ? count + 1 : count;
                await writer.WriteAsync(WorksheetXml.Dimension(GetDimensionRef(maxRowIndex, mappings.Count)), cancellationToken).ConfigureAwait(false);
            }
            else if (_archive.Mode == ZipArchiveMode.Update)
            {
                dimensionPlaceholderPostition = await WriteDimensionPlaceholderAsync(writer).ConfigureAwait(false);
            }

            //sheet view
            await writer.WriteAsync(GetSheetViews(), cancellationToken).ConfigureAwait(false);

            //cols:width
            ExcelColumnWidthCollection? widths = null;
            long columnWidthsPlaceholderPosition = 0;
            if (_configuration.EnableAutoWidth)
            {
                columnWidthsPlaceholderPosition = await WriteColumnWidthPlaceholdersAsync(writer, maxColumnIndex, cancellationToken).ConfigureAwait(false);
                widths = ExcelColumnWidthCollection.GetFromMappings(mappings!, _configuration.MinWidth, _configuration.MaxWidth);
            }
            else
            {
                var colWidths = ExcelColumnWidthCollection.GetFromMappings(mappings!);
                await WriteColumnsWidthsAsync(writer, colWidths.Columns, cancellationToken).ConfigureAwait(false);
            }

            //header
            await writer.WriteAsync(WorksheetXml.StartSheetData, cancellationToken).ConfigureAwait(false);
            var currentRowIndex = 0;
            if (_printHeader)
            {
                await PrintHeaderAsync(writer, mappings!, _configuration.StyleOptions.HeaderStyle?.RowHeight, cancellationToken).ConfigureAwait(false);
                currentRowIndex++;
            }

            if (writeAdapter is not null)
            {
                foreach (var row in writeAdapter.GetRows(mappings, cancellationToken))
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    await writer.WriteAsync(WorksheetXml.StartRow(++currentRowIndex), cancellationToken).ConfigureAwait(false);

                    foreach (var cell in row)
                    {
                        cancellationToken.ThrowIfCancellationRequested();
                        await WriteCellAsync(writer, currentRowIndex, cell.Index, cell.Value, cell.Mapping, widths, cancellationToken).ConfigureAwait(false);
                        progress?.Report(1);
                    }
                    await writer.WriteAsync(WorksheetXml.EndRow, cancellationToken).ConfigureAwait(false);
                }
            }
            else
            {
#if !SYNC_ONLY
                await foreach (var row in asyncWriteAdapter!.GetRowsAsync(mappings, cancellationToken).ConfigureAwait(false))
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    await writer.WriteAsync(WorksheetXml.StartRow(++currentRowIndex), cancellationToken).ConfigureAwait(false);

                    foreach (var cell in row)
                    {
                        await WriteCellAsync(writer, currentRowIndex, cell.Index, cell.Value, cell.Mapping, widths, cancellationToken).ConfigureAwait(false);
                        progress?.Report(1);
                    }
                    await writer.WriteAsync(WorksheetXml.EndRow, cancellationToken).ConfigureAwait(false);
                }
#endif
            }
            maxRowIndex = currentRowIndex;

            await writer.WriteAsync(WorksheetXml.EndSheetData, cancellationToken).ConfigureAwait(false);

            // A sheet can't have its own autofilter on top of a table's
            var table = _configuration.Table is { } tableOptions ? GetTableXml(tableOptions, mappings, maxRowIndex, maxColumnIndex) : null;
            if (_configuration.AutoFilter && _configuration.Table is null)
            {
                await writer.WriteAsync(WorksheetXml.Autofilter(GetDimensionRef(maxRowIndex, maxColumnIndex)), cancellationToken).ConfigureAwait(false);
            }

            // The rows are known only now, and the element has to follow autoFilter and precede drawing
            var firstDataRowIndex = _printHeader ? 2 : 1;
            if (dropDowns is not null && maxRowIndex >= firstDataRowIndex)
            {
                await writer.WriteAsync(GetDataValidations(dropDowns, firstDataRowIndex, maxRowIndex), cancellationToken).ConfigureAwait(false);
            }

            await writer.WriteAsync(WorksheetXml.Drawing(_currentSheetIndex), cancellationToken).ConfigureAwait(false);
            if (table is not null)
            {
                _tables[_currentSheetIndex] = table;
                await writer.WriteAsync(WorksheetXml.TableParts(_currentSheetIndex), cancellationToken).ConfigureAwait(false);
            }
            await writer.WriteAsync(WorksheetXml.EndWorksheet, cancellationToken).ConfigureAwait(false);

            if (_archive.Mode == ZipArchiveMode.Update && dimensionPlaceholderPostition != 0)
            {
                await WriteDimensionAsync(writer, maxRowIndex, maxColumnIndex, dimensionPlaceholderPostition).ConfigureAwait(false);
            }
            if (_configuration.EnableAutoWidth)
            {
                await OverwriteColumnWidthPlaceholdersAsync(writer, columnWidthsPlaceholderPosition, widths?.Columns, cancellationToken).ConfigureAwait(false);
            }

            if (_printHeader)
                maxRowIndex--;

            return maxRowIndex;
        }
        finally
        {
            (writeAdapter as IDisposable)?.Dispose();
#if !SYNC_ONLY
            if (asyncWriteAdapter is IAsyncDisposable asyncDisposable)
            {
                await asyncDisposable.DisposeAsync().ConfigureAwait(false);
            }
#endif
        }
    }

    [CreateSyncVersion]
    private static async Task<long> WriteColumnWidthPlaceholdersAsync(MiniExcelStreamWriter writer, int count, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var placeholderPosition = await writer.FlushAndGetPositionAsync(cancellationToken).ConfigureAwait(false);
        var placeholderLength = WorksheetXml.GetColumnPlaceholderLength(count);
        await writer.WriteAsync(new string(' ', placeholderLength), cancellationToken).ConfigureAwait(false);
        return placeholderPosition;
    }

    [CreateSyncVersion]
    private static async Task OverwriteColumnWidthPlaceholdersAsync(MiniExcelStreamWriter writer, long placeholderPosition, IEnumerable<ExcelColumnWidth>? columnWidths, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var position = await writer.FlushAndGetPositionAsync(cancellationToken).ConfigureAwait(false);

        writer.SetPosition(placeholderPosition);
        await WriteColumnsWidthsAsync(writer, columnWidths, cancellationToken).ConfigureAwait(false);

        await writer.FlushAndGetPositionAsync(cancellationToken).ConfigureAwait(false);
        writer.SetPosition(position);
    }

    [CreateSyncVersion]
    private static async Task WriteColumnsWidthsAsync(MiniExcelStreamWriter writer, IEnumerable<ExcelColumnWidth>? columnWidths, CancellationToken cancellationToken = default)
    {
        var hasWrittenStart = false;

        columnWidths ??= [];
        foreach (var column in columnWidths)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (!hasWrittenStart)
            {
                await writer.WriteAsync(WorksheetXml.StartCols, cancellationToken).ConfigureAwait(false);
                hasWrittenStart = true;
            }
            await writer.WriteAsync(WorksheetXml.Column(column.Index, column.Width, column.Hidden), cancellationToken).ConfigureAwait(false);
        }

        if (!hasWrittenStart)
            return;

        await writer.WriteAsync(WorksheetXml.EndCols, cancellationToken).ConfigureAwait(false);
    }

    [CreateSyncVersion]
    private static async Task PrintHeaderAsync(MiniExcelStreamWriter writer, List<MiniExcelColumnMapping?> mappings, double? rowHeight, CancellationToken cancellationToken = default)
    {
        const int yIndex = 1;
        await writer.WriteAsync(WorksheetXml.StartRow(yIndex, rowHeight), cancellationToken).ConfigureAwait(false);

        var xIndex = 1;
        foreach (var map in mappings)
        {
            //reason : https://github.com/mini-software/MiniExcel/issues/142
            if (map is not null)
            {
                if (map.ExcelIgnoreColumn)
                    continue;

                var r = CellReferenceConverter.GetCellFromCoordinates(xIndex, yIndex);
                await writer.WriteAsync(WorksheetXml.Cell(r, ExcelDataTypes.InlineString, HeaderCellStyleIndex, map.ExcelColumnName), cancellationToken).ConfigureAwait(false);
            }
            xIndex++;
        }

        await writer.WriteAsync(WorksheetXml.EndRow, cancellationToken).ConfigureAwait(false);
    }

    [CreateSyncVersion]
    private async Task WriteCellAsync(MiniExcelStreamWriter writer, int rowIndex, int cellIndex, object? value, MiniExcelColumnMapping? columnMapping, ExcelColumnWidthCollection? widthCollection, CancellationToken cancellationToken = default)
    {
        var cellValueOverride = value as OpenXmlCellValue;
        if (cellValueOverride is not null)
        {
            value = cellValueOverride.Value;
        }

        if (columnMapping?.CustomFormatter is { } formatter)
        {
            try
            {
                value = formatter.Invoke(value);
            }
            catch
            {
                //ignored
            }
        }

        var columnReference = CellReferenceConverter.GetCellFromCoordinates(cellIndex, rowIndex);
        var valueIsNull = value is null or DBNull || (_configuration.WriteEmptyStringAsNull && value is "");

        if (cellValueOverride is not null)
        {
            await WriteCellValueOverrideAsync(writer, columnReference, rowIndex, cellIndex, value, valueIsNull, cellValueOverride, columnMapping, widthCollection, cancellationToken).ConfigureAwait(false);
            return;
        }

        if (_configuration.EnableWriteNullValueCell && valueIsNull)
        {
            await writer.WriteAsync(WorksheetXml.EmptyCell(columnReference, RegularCellStyleIndex), cancellationToken).ConfigureAwait(false);
            return;
        }

        var columnType = columnMapping.ExcelColumnType;
        var (styleIndex, dataType, cellValue) = GetCellValue(rowIndex, cellIndex, value, columnMapping, valueIsNull);
        widthCollection?.AdjustWidth(cellIndex, cellValue);

        /*Prefix and suffix blank space will lost after SaveAs #294*/
        var preserveSpace = XmlHelper.HasLeadingOrTrailingWhiteSpace(cellValue);
        cellValue = GetSharedStringIndexIfNeeded(dataType, cellValue);
        await writer.WriteAsync(WorksheetXml.Cell(columnReference, dataType, styleIndex, cellValue, preserveSpace: preserveSpace, columnType: columnType), cancellationToken).ConfigureAwait(false);
    }

    [CreateSyncVersion]
    private async Task WriteCellValueOverrideAsync(MiniExcelStreamWriter writer, string columnReference, int rowIndex, int cellIndex, object? value, bool valueIsNull, OpenXmlCellValue cell, MiniExcelColumnMapping? columnMapping, ExcelColumnWidthCollection? widthCollection, CancellationToken cancellationToken)
    {
        var numberFormat = cell.NumberFormat;
        if (numberFormat is not null && !new OpenXmlNumberFormatHelper(numberFormat).IsValid)
            throw new InvalidOperationException($"The number format '{numberFormat}' of cell {columnReference} is not valid.");

        // The cell's number format replaces the column's, so the value is converted without the column mapping.
        // The declared type of the column says nothing about a wrapped value, so its runtime type is used.
        var (styleIndex, dataType, cellValue) = value switch
        {
            _ when valueIsNull => (DefaultCellStyleIndex, null, null),
            not null and not Enum when numberFormat is not null && TypeHelper.IsNumericType(value.GetType())
                => (DefaultCellStyleIndex, ExcelDataTypes.Numeric, Convert.ToString(value, CultureInfo.InvariantCulture)),
            _ => GetCellValue(rowIndex, cellIndex, value!, numberFormat is null ? columnMapping : null, false, useRuntimeType: true)
        };

        if (numberFormat is not null || cell.Style.FontColor is not null)
        {
            // Without a number format of its own, the cell keeps the one it would have had
            var builtInNumberFormatId = 0;
            if (numberFormat is null)
            {
                if (columnMapping?.ExcelFormat is not null && columnMapping.ExcelFormatId != -1 && styleIndex == columnMapping.ExcelFormatId.ToString())
                    numberFormat = columnMapping.ExcelFormat;
                else if (styleIndex == DateCellStyleIndex)
                    builtInNumberFormatId = 14;
                else if (styleIndex == TimeCellStyleIndex)
                    builtInNumberFormatId = 21;
            }

            styleIndex = _sheetStyleBuilderContext.GetCellFormatIndex(numberFormat, builtInNumberFormatId, cell.Style.FontColor).ToString();
        }

        if (cellValue is not null)
            widthCollection?.AdjustWidth(cellIndex, cellValue);

        if (cell.Formula is { } formula)
        {
            if (formula.StartsWith("="))
                formula = formula.Substring(1);

            var resultType = dataType is ExcelDataTypes.Numeric or ExcelDataTypes.Boolean ? dataType : ExcelDataTypes.CalculatedString;
            await writer.WriteAsync(WorksheetXml.FormulaCell(columnReference, resultType, styleIndex, formula, cellValue), cancellationToken).ConfigureAwait(false);
            return;
        }

        if (cellValue is null)
        {
            await writer.WriteAsync(WorksheetXml.EmptyCell(columnReference, styleIndex), cancellationToken).ConfigureAwait(false);
            return;
        }

        // A formula column writes the value as the cell's formula, so it is never a shared string
        var columnType = columnMapping?.ExcelColumnType ?? ColumnType.Value;
        var preserveSpace = XmlHelper.HasLeadingOrTrailingWhiteSpace(cellValue);
        if (columnType != ColumnType.Formula)
            cellValue = GetSharedStringIndexIfNeeded(dataType, cellValue);

        await writer.WriteAsync(WorksheetXml.Cell(columnReference, dataType, styleIndex, cellValue, preserveSpace, columnType), cancellationToken).ConfigureAwait(false);
    }

    private string GetSharedStringIndexIfNeeded(string? dataType, string cellValue)
    {
        if (_configuration.StringStorageMode != StringStorageMode.Shared || dataType != ExcelDataTypes.SharedString)
            return cellValue;

        if (!_sharedStrings.TryGetValue(cellValue, out var sharedStringIndex))
        {
            sharedStringIndex = _sharedStrings.Count;
            _sharedStrings[cellValue] = sharedStringIndex;
        }

        return sharedStringIndex.ToString();
    }

    [CreateSyncVersion]
    private async Task AddFilesToZipAsync(CancellationToken cancellationToken)
    {
        foreach (var item in _files)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var entry = _archive.CreateEntry(item.Path, _compressionLevel);

            var zipStream = await entry.OpenAsync(cancellationToken).ConfigureAwait(false);
            await using var disposableZipStream = zipStream.ConfigureAwait(false);

#if NET
            await zipStream.WriteAsync(item.Contents, cancellationToken).ConfigureAwait(false);
#else
            await zipStream.WriteAsync(item.Contents, 0, item.Contents.Length, cancellationToken).ConfigureAwait(false);
#endif
        }
    }

    [CreateSyncVersion]
    private async Task<ISheetStyleBuilder> GetSheetStyleBuilderAsync(CancellationToken cancellationToken = default)
    {
        SheetStyleBuilderBase builder = _configuration.TableStyles switch
        {
            TableStyles.None => new MinimalSheetStyleBuilder(_sheetStyleBuilderContext, _configuration.StyleOptions),
            TableStyles.Default => new DefaultSheetStyleBuilder(_sheetStyleBuilderContext, _configuration.StyleOptions),
            _ => throw new InvalidEnumArgumentException(nameof(_configuration.TableStyles), (int)_configuration.TableStyles, typeof(TableStyles))
        };

        var newInfos = builder.GetGeneratedElementInfos();
        await _sheetStyleBuilderContext.CreateAsync(newInfos, cancellationToken).ConfigureAwait(false);

        return builder;
    }

    [CreateSyncVersion]
    private async Task GenerateDrawingRelsAsync(CancellationToken cancellationToken)
    {
        for (int sheetIndex = 1; sheetIndex <= _sheets.Count; sheetIndex++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            await GenerateDrawingRelAsync(sheetIndex, cancellationToken).ConfigureAwait(false);
        }
    }

    [CreateSyncVersion]
    private async Task GenerateDrawingRelAsync(int sheetIndex, CancellationToken cancellationToken)
    {
        var drawing = GetDrawingRelationshipXml(sheetIndex);
        await CreateZipEntryAsync(
            ExcelFileNames.DrawingRels(sheetIndex),
            string.Empty,
            ExcelXml.DefaultDrawingXmlRels(drawing),
            cancellationToken).ConfigureAwait(false);
    }

    [CreateSyncVersion]
    private async Task GenerateDrawingsAsync(CancellationToken cancellationToken)
    {
        for (int sheetIndex = 1; sheetIndex <= _sheets.Count; sheetIndex++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            await GenerateDrawingXmlAsync(sheetIndex, cancellationToken).ConfigureAwait(false);
        }
    }

    [CreateSyncVersion]
    private async Task GenerateDrawingXmlAsync(int sheetIndex, CancellationToken cancellationToken)
    {
        var drawing = GetDrawingXml(sheetIndex);
        await CreateZipEntryAsync(
            ExcelFileNames.Drawing(sheetIndex),
            ExcelContentTypes.Drawing,
            ExcelXml.DefaultDrawing(drawing),
            cancellationToken).ConfigureAwait(false);
    }

    [CreateSyncVersion]
    private async Task GenerateTablesAsync(CancellationToken cancellationToken)
    {
        foreach (var (sheetIndex, table) in _tables)
        {
            cancellationToken.ThrowIfCancellationRequested();
            await CreateZipEntryAsync(ExcelFileNames.Table(sheetIndex), ExcelContentTypes.Table, table, cancellationToken).ConfigureAwait(false);
        }
    }

    [CreateSyncVersion]
    private async Task GenerateWorkbookAsync(bool removeOriginalEntry = false, CancellationToken cancellationToken = default)
    {
        var (workbookXml, workbookRelsXml, sheetsRelsXml) = GenerateWorkbookItems();
        foreach (var (sheetRelsXmlPath, contents) in sheetsRelsXml)
        {
            if (removeOriginalEntry)
                _archive.Entries.SingleOrDefault(s => s.FullName == sheetRelsXmlPath)?.Delete();

            await CreateZipEntryAsync(
                sheetRelsXmlPath,
                null,
                ExcelXml.DefaultSheetRelXml(contents),
                cancellationToken).ConfigureAwait(false);
        }

        if(removeOriginalEntry)
            _archive.Entries.SingleOrDefault(s => s.FullName == ExcelFileNames.Workbook)?.Delete();

        await CreateZipEntryAsync(
            ExcelFileNames.Workbook,
            ExcelContentTypes.Workbook,
            ExcelXml.DefaultWorkbookXml(workbookXml),
            cancellationToken).ConfigureAwait(false);

        if(removeOriginalEntry)
            _archive.Entries.SingleOrDefault(s => s.FullName == ExcelFileNames.WorkbookRels)?.Delete();

        await CreateZipEntryAsync(
            ExcelFileNames.WorkbookRels,
            null,
            ExcelXml.DefaultWorkbookXmlRels(workbookRelsXml),
            cancellationToken).ConfigureAwait(false);
    }

    [CreateSyncVersion]
    private async Task GenerateSharedStringsAsync(CancellationToken cancellationToken)
    {
        await CreateZipEntryAsync(
            ExcelFileNames.SharedStrings, 
            ExcelContentTypes.SharedStrings, 
            ExcelXml.SharedStrings(_sharedStrings), 
            cancellationToken).ConfigureAwait(false);
    }
    
    [CreateSyncVersion]
    private async Task GenerateContentTypesAsync(CancellationToken cancellationToken)
    {
        var contentTypes = ExcelXml.ContentTypes(_zipContentsMap);
        await CreateZipEntryAsync(ExcelFileNames.ContentTypes, null, contentTypes, cancellationToken).ConfigureAwait(false);
    }

    [CreateSyncVersion]
    private async Task InsertContentTypesXmlAsync(CancellationToken cancellationToken)
    {
        var contentTypesZipEntry = _archive.Entries.SingleOrDefault(s => s.FullName == ExcelFileNames.ContentTypes);
        if (contentTypesZipEntry is null)
        {
            await GenerateContentTypesAsync(cancellationToken).ConfigureAwait(false);
            return;
        }

        XDocument doc;
        var stream = await contentTypesZipEntry.OpenAsync(cancellationToken).ConfigureAwait(false);
        await using (var disposableStream = stream.ConfigureAwait(false))
        {
            doc = await XDocument.LoadAsync(stream, LoadOptions.None, cancellationToken).ConfigureAwait(false);
        }

        var ns = doc.Root!.GetDefaultNamespace();
        var typesElement = doc.Descendants(ns + "Types").Single();

        var partNames = new HashSet<string>(StringComparer.InvariantCultureIgnoreCase);
        var attrNames = typesElement.Elements(ns + "Override").Select(s => s.Attribute("PartName")?.Value);
        foreach (var partName in attrNames.OfType<string>())
        {
            partNames.Add(partName);
        }

        foreach (var (entry, contentType) in _zipContentsMap)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var entryPath = $"/{entry}";
            if (!partNames.Contains(entryPath))
            {
                var newElement = new XElement(ns + "Override", new XAttribute("ContentType", contentType), new XAttribute("PartName", entryPath));
                typesElement.Add(newElement);
            }
        }

        // Serialize first, with the caller's token: a cancellation then leaves the old content types as they are.
        using var newContentTypes = new MemoryStream();
        await doc.SaveAsync(newContentTypes, SaveOptions.None, cancellationToken).ConfigureAwait(false);
        newContentTypes.Position = 0;
        cancellationToken.ThrowIfCancellationRequested();

        // Replace the entry, as InsertSheet does with its other rewritten parts: an entry saved over in place keeps the compression it was first written with, so it would ignore the configured level.
        // The new entry keeps what saving over the old one did not change.
        var metadata = new ZipEntryMetadata(contentTypesZipEntry);

        // Past this point nothing may be cancelled: with the old content types deleted, a cancellation would leave the archive without a complete [Content_Types].xml, so the calls below take no token.
        contentTypesZipEntry.Delete();
        var newEntry = _archive.CreateEntry(ExcelFileNames.ContentTypes, _compressionLevel);
        metadata.ApplyTo(newEntry);

        var newStream = await newEntry.OpenAsync(CancellationToken.None).ConfigureAwait(false);
        await using var disposableNewStream = newStream.ConfigureAwait(false);
        // 81920 is the default buffer size of Stream.CopyTo. It is given only to pass a token: CA2016 asks for one, and netstandard2.0 has no CopyToAsync(Stream, CancellationToken).
        await newContentTypes.CopyToAsync(newStream, 81920, CancellationToken.None).ConfigureAwait(false);
    }

    /// <summary>
    /// The metadata of a zip entry that its public API lets us write: the timestamp and, where the runtime has them (not netstandard2.0), the attributes and the comment.
    /// A new entry has the time of its creation and neither attributes nor comment, so an entry that is replaced takes them from the one it replaces.
    /// The extra fields that some tools add to an entry cannot be reached, and are not kept; a comment that is not UTF-8 cannot be read back as it was, and comes out garbled.
    /// </summary>
    private readonly struct ZipEntryMetadata
    {
        private readonly DateTimeOffset _lastWriteTime;
#if NET
        private readonly int _externalAttributes;
        private readonly string _comment;
#endif

        public ZipEntryMetadata(ZipArchiveEntry entry)
        {
            _lastWriteTime = entry.LastWriteTime;
#if NET
            _externalAttributes = entry.ExternalAttributes;
            _comment = entry.Comment;
#endif
        }

        public void ApplyTo(ZipArchiveEntry entry)
        {
            entry.LastWriteTime = _lastWriteTime;
#if NET
            entry.ExternalAttributes = _externalAttributes;
            entry.Comment = _comment;
#endif
        }
    }

    [CreateSyncVersion]
    private async Task CreateZipEntryAsync(string path, string? contentType, string content, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var entry = _archive.CreateEntry(path, _compressionLevel);

        var zipStream = await entry.OpenAsync(cancellationToken).ConfigureAwait(false);
        await using var disposableZipStream = zipStream.ConfigureAwait(false);

        var writer = new MiniExcelStreamWriter(zipStream, Utf8WithBom, _configuration.BufferSize);
        await using var disposableWriter = writer.ConfigureAwait(false);
        await writer.WriteAsync(content, cancellationToken).ConfigureAwait(false);

        if (!string.IsNullOrEmpty(contentType))
            _zipContentsMap.Add(path, contentType);
    }
}
