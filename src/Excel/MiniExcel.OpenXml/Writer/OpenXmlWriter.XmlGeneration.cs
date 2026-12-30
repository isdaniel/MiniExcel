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

using Apache.Luovell.Core.Exceptions;
using Apache.Luovell.OpenXml.Charts;
using static Apache.Luovell.Core.Helpers.ImageHelper;

namespace Apache.Luovell.OpenXml.Writer;

internal partial class OpenXmlWriter
{
    private const string DefaultCellStyleIndex = "0";
    private const string HeaderCellStyleIndex = "1";
    private const string RegularCellStyleIndex = "2";
    private const string DateCellStyleIndex = "3";
    private const string FillCellStyleIndex = "4";
    private const string TimeCellStyleIndex = "5";

    // The length Excel documents as the limit of an inline list (a literal list in a data validation). Excel does not always enforce it when it opens a file, but a longer list is not guaranteed to be accepted.
    private const int MaxInlineListLength = 255;

    private readonly Dictionary<string, string> _zipContentsMap = [];
    private readonly Dictionary<string, int> _sharedStrings = [];
    private readonly Dictionary<int, OpenXmlChart> _charts = [];

    /// <summary>
    /// The text a cell holds for an enum member, which is also what the drop-down offers and what the reader maps back to the member.
    /// </summary>
    private static string GetEnumMemberText(FieldInfo member) => member.GetCustomAttribute<DescriptionAttribute>()?.Description ?? member.Name;

    /// <summary>
    /// The drop-down lists to write for the enum and bool columns that opted in, or null when there is none.
    /// It is resolved as soon as the columns are known, so an invalid list fails the export before any row is written.
    /// What the export has already created at that point (the file, the first entries of the archive) is not rolled back, as for any other mapping error.
    /// </summary>
    private static List<(int ColumnIndex, string Formula, bool AllowBlank)>? GetDropDownValidations(List<MiniExcelColumnMapping?> mappings)
    {
        List<(int, string, bool)>? validations = null;

        for (var i = 0; i < mappings.Count; i++)
        {
            if (mappings[i] is not { ExcelDropDown: true } map || GetDropDownFormula(map) is not { } formula)
                continue;

            validations ??= [];
            validations.Add((i + 1, formula, map.Nullable));
        }

        return validations;
    }

    /// <returns>The list as the formula Excel expects, or null when the column is neither an enum nor a bool</returns>
    /// <exception cref="InvalidMappingException">The column is an enum or a bool, but cannot be offered as a list</exception>
    private static string? GetDropDownFormula(MiniExcelColumnMapping map)
    {
        var member = map.MemberAccessor.MemberInfo;
        var type = map.ExcludeNullableType;
        var items = new List<string>();

        if (type == typeof(bool))
        {
            items.Add("TRUE");
            items.Add("FALSE");
        }
        else if (type.IsEnum)
        {
            var itemOwners = new Dictionary<string, FieldInfo>();

            foreach (var field in type.GetFields(BindingFlags.Public | BindingFlags.Static))
            {
                var text = GetEnumMemberText(field);

                // Excel marks the cell of such a member as invalid against its own list, and the reader cannot map an empty cell back to it
                if (string.IsNullOrWhiteSpace(text))
                    throw new InvalidMappingException($"DropDown on {member.Name} is not supported: the member {type.Name}.{field.Name} has an empty text (its Description is empty or blank), which cannot be offered as an item of the list.", member.DeclaringType, member);

                // Excel does not match the cell of a member whose text ends with whitespace against the list (the cell is flagged invalid). It keeps a leading one, but a picked item may come back without it.
                if (char.IsWhiteSpace(text[0]) || char.IsWhiteSpace(text[text.Length - 1]))
                    throw new InvalidMappingException($"DropDown on {member.Name} is not supported: the text \"{text}\" of the member {type.Name}.{field.Name} starts or ends with whitespace, which Excel does not keep reliably in an item of the list, so the cell holding it would not match the list.", member.DeclaringType, member);

                if (itemOwners.TryGetValue(text, out var owner))
                {
                    // The reader maps a text back to the first member that has it, so the other one could never be picked. Members that share a value (aliases) are the same choice.
                    if (!Equals(owner.GetRawConstantValue(), field.GetRawConstantValue()))
                        throw new InvalidMappingException($"DropDown on {member.Name} is not supported: the members {type.Name}.{owner.Name} and {type.Name}.{field.Name} have different values but the same text \"{text}\", so a picked item could not be read back as the member it was meant for.", member.DeclaringType, member);

                    continue;
                }

                itemOwners.Add(text, field);
                items.Add(text);
            }
        }
        else
        {
            return null;
        }

        // The cells of a [Flags] enum can hold a combination of members, which is not an item of the list
        if (type.IsEnum && type.IsDefined(typeof(FlagsAttribute), false))
            throw new InvalidMappingException($"DropDown on {member.Name} is not supported: {type.Name} is a [Flags] enum, and a combination of its members cannot be chosen from a single-choice list.", member.DeclaringType, member);

        // The formatter turns the value of every cell into something else, but the list is made of the unformatted values
        if (map.CustomFormatter is not null)
            throw new InvalidMappingException($"DropDown on {member.Name} is not supported together with a CustomFormatter: the cells hold the formatted values, which the list does not offer.", member.DeclaringType, member);

        foreach (var item in items)
        {
            if (item.IndexOf(',') >= 0)
                throw new InvalidMappingException($"DropDown on {member.Name} is not supported: the item \"{item}\" contains a comma, which separates the items of an Excel inline list.", member.DeclaringType, member);
        }

        // A quote inside the quoted list is doubled
        var list = string.Join(",", items).Replace("\"", "\"\"");
        if (list.Length > MaxInlineListLength)
            throw new InvalidMappingException($"DropDown on {member.Name} is not supported: its list is {list.Length} characters long, more than the {MaxInlineListLength} characters Excel documents for an inline list. Shorten the Description texts or remove DropDown.", member.DeclaringType, member);

        return $"\"{list}\"";
    }

    private static string GetDataValidations(List<(int ColumnIndex, string Formula, bool AllowBlank)> validations, int firstRowIndex, int lastRowIndex)
    {
        var sb = new StringBuilder();
        sb.Append(WorksheetXml.StartDataValidations(validations.Count));

        foreach (var (columnIndex, formula, allowBlank) in validations)
        {
            var sqref = $"{CellReferenceConverter.GetCellFromCoordinates(columnIndex, firstRowIndex)}:{CellReferenceConverter.GetCellFromCoordinates(columnIndex, lastRowIndex)}";
            sb.Append(WorksheetXml.ListValidation(sqref, formula, allowBlank));
        }

        sb.Append(WorksheetXml.EndDataValidations);
        return sb.ToString();
    }
    
    private IEnumerable<(SheetDto Sheet, object? Data)> GetSheets()
    {
        var sheetId = 0;
        if (_value is IDictionary<string, object?> dictionary)
        {
            foreach (var sheet in dictionary)
            {
                ThrowHelper.ThrowIfInvalidSheetName(sheet.Key);
                
                sheetId++;
                var sheetInfos = GetSheetInfos(sheet.Key);
                yield return (sheetInfos.ToDto(sheetId), sheet.Value);
            }

            yield break;
        }

        if (_value is DataSet dataSet)
        {
            foreach (DataTable dt in dataSet.Tables)
            {
                sheetId++;
                var sheetInfos = GetSheetInfos(dt.TableName);
                yield return (sheetInfos.ToDto(sheetId), dt);
            }

            yield break;
        }

        sheetId++;
        var sheetInfo = GetSheetInfos(_sheetName);
        yield return (sheetInfo.ToDto(sheetId), _value);
    }

    private ExcelSheetInfo GetSheetInfos(string sheetName)
    {
        var info = new ExcelSheetInfo
        {
            ExcelSheetName = sheetName,
            Key = sheetName,
            ExcelSheetState = SheetState.Visible
        };

        if (_configuration.DynamicSheets is null or [])
            return info;

        var dynamicSheet = _configuration.DynamicSheets.SingleOrDefault(s => s.Key == sheetName);
        if (dynamicSheet is null)
            return info;

        info.ExcelSheetState = dynamicSheet.State;
        if (dynamicSheet.Name is not null) 
            info.ExcelSheetName = dynamicSheet.Name;

        return info;
    }

    private string GetSheetViews()
    {
        // exit early if no style to write
        if (_configuration is { FreezeRowCount: <= 0, FreezeColumnCount: <= 0, RightToLeft: false })
            return string.Empty;

        var sb = new StringBuilder();

        // start sheetViews
        sb.Append(WorksheetXml.StartSheetViews);
        sb.Append(WorksheetXml.StartSheetView(rightToLeft: _configuration.RightToLeft));

        // Write panes
        sb.Append(GetPanes());

        // end sheetViews
        sb.Append(WorksheetXml.EndSheetView);
        sb.Append(WorksheetXml.EndSheetViews);

        return sb.ToString();
    }

    private string GetPanes()
    {
        var sb = new StringBuilder();

        var activePane = (_configuration.FreezeColumnCount > 0) switch
        {
            true when _configuration.FreezeRowCount > 0 => "bottomRight",
            true => "topRight",
            _ => "bottomLeft"
        };

        var startPane =  WorksheetXml.StartPane(
            xSplit: _configuration.FreezeColumnCount > 0 ? _configuration.FreezeColumnCount : null,
            ySplit: _configuration.FreezeRowCount > 0 ? _configuration.FreezeRowCount : null,
            topLeftCell: CellReferenceConverter.GetCellFromCoordinates(
                _configuration.FreezeColumnCount + 1,
                _configuration.FreezeRowCount + 1
            ),
            activePane: activePane,
            state: "frozen"
        );
        sb.Append(startPane);

        // write pane selections
        if (_configuration is { FreezeColumnCount: > 0, FreezeRowCount: > 0 })
        {
            // freeze row and column
            /*
             <selection pane="topRight" activeCell="B1" sqref="B1"/>
             <selection pane="bottomLeft" activeCell="A3" sqref="A3"/>
             <selection pane="bottomRight" activeCell="B3" sqref="B3"/>
             */
            var cellTr = CellReferenceConverter.GetCellFromCoordinates(_configuration.FreezeColumnCount + 1, 1);
            sb.Append(WorksheetXml.PaneSelection("topRight", cellTr, cellTr));

            var cellBl = CellReferenceConverter.GetCellFromCoordinates(1, _configuration.FreezeRowCount + 1);
            sb.Append(WorksheetXml.PaneSelection("bottomLeft", cellBl, cellBl));

            var cellBr = CellReferenceConverter.GetCellFromCoordinates(_configuration.FreezeColumnCount + 1, _configuration.FreezeRowCount + 1);
            sb.Append(WorksheetXml.PaneSelection("bottomRight", cellBr, cellBr));
        }
        else if (_configuration.FreezeColumnCount > 0)
        {
            // freeze column
            /*
               <selection pane="topRight" activeCell="A1" sqref="A1"/>
            */
            var cellTr = CellReferenceConverter.GetCellFromCoordinates(_configuration.FreezeColumnCount, 1);
            sb.Append(WorksheetXml.PaneSelection("topRight", cellTr, cellTr));
        }
        else
        {
            // freeze row
            /*
                <selection pane="bottomLeft"/>
            */
            sb.Append(WorksheetXml.PaneSelection("bottomLeft", null, null));
        }

        return sb.ToString();
    }

    private (string StyleIndex, string DataType, string? CellValue) GetCellValue(int rowIndex, int cellIndex, object value, MiniExcelColumnMapping? columnMapping, bool valueIsNull, bool useRuntimeType = false)
    {
        if (valueIsNull)
            return (RegularCellStyleIndex, GetStringType(), string.Empty);

        if (value is string str)
        {
            var styleIndex = columnMapping?.ExcelFormatId is { } fmt and not -1 ? fmt.ToString() : RegularCellStyleIndex;
            return (styleIndex, GetStringType(), str);
        }

        var type = useRuntimeType ? Nullable.GetUnderlyingType(value.GetType()) ?? value.GetType() : GetValueType(value, columnMapping);

        if (columnMapping is { ExcelFormat: not null, ExcelFormatId: -1 } && value is IFormattable formattableValue)
        {
            var formattedStr = formattableValue.ToString(columnMapping.ExcelFormat, _configuration.Culture);
            return (RegularCellStyleIndex, GetStringType(), formattedStr);
        }

        if (type == typeof(DateTime))
            return GetDateTimeValue((DateTime)value, columnMapping);

        if (type == typeof(DateTimeOffset))
            return GetDateTimeValue(((DateTimeOffset)value).DateTime, columnMapping);

        if (type == typeof(TimeSpan))
            return GetTimeSpanValue((TimeSpan)value, columnMapping);

#if NET
        if (type == typeof(DateOnly))
            return GetDateTimeValue(((DateOnly)value).ToDateTime(default), columnMapping);

        if (type == typeof(TimeOnly))
            return GetTimeSpanValue(((TimeOnly)value).ToTimeSpan(), columnMapping);
#endif

        if (type.IsEnum)
        {
            string? description = null;
            var name = Enum.GetName(type, value);

            if (!string.IsNullOrEmpty(name))
                description = type.GetField(name) is { } field ? GetEnumMemberText(field) : name;

            description ??= value.ToString();
            return (RegularCellStyleIndex, GetStringType(), description);
        }

        if (TypeHelper.IsNumericType(type))
        {
            var cellValue = GetNumericValue(value, type);
            if (columnMapping?.ExcelFormat is null)
            {
                var dataType = ReferenceEquals(_configuration.Culture, CultureInfo.InvariantCulture) ? ExcelDataTypes.Numeric : GetStringType();
                return (RegularCellStyleIndex, dataType, cellValue);
            }

            return (columnMapping.ExcelFormatId.ToString(), ExcelDataTypes.Numeric, cellValue);
        }

        if (type == typeof(bool))
            return (RegularCellStyleIndex, ExcelDataTypes.Boolean, (bool)value ? "1" : "0");

        if (type == typeof(byte[]) && _configuration.EnableConvertByteArray)
        {
            if (!_configuration.EnableWriteFilePath)
                return (FillCellStyleIndex, ExcelDataTypes.CalculatedString, "");
            
            var base64 = GetFileValue(rowIndex, cellIndex, value);
            return (FillCellStyleIndex, ExcelDataTypes.InlineString, base64);  
        }

        return (RegularCellStyleIndex, GetStringType(), value.ToString());
        
        string GetStringType()
        {
            if (columnMapping?.ExcelColumnType == ColumnType.Formula)
                return ExcelDataTypes.CalculatedString;
            
            return _configuration.StringStorageMode == StringStorageMode.Shared 
                ? ExcelDataTypes.SharedString 
                : ExcelDataTypes.InlineString;
        }
    }

    private static Type GetValueType(object value, MiniExcelColumnMapping? columnInfo)
    {
        if (columnInfo is { Key: null })
            return columnInfo.ExcludeNullableType; //sometime it doesn't need to re-get type like prop

        // TODO: need to optimize
        // Dictionary need to check type every time, so it's slow..
        var type = value.GetType();
        return Nullable.GetUnderlyingType(type) ?? type;
    }

    private string GetNumericValue(object value, Type type)
    {
        if (type.IsAssignableFrom(typeof(decimal)))
            return ((decimal)value).ToString(_configuration.Culture);

        if (type.IsAssignableFrom(typeof(int)))
            return ((int)value).ToString(_configuration.Culture);

        if (type.IsAssignableFrom(typeof(double)))
            return ((double)value).ToString(_configuration.Culture);

        if (type.IsAssignableFrom(typeof(long)))
            return ((long)value).ToString(_configuration.Culture);

        if (type.IsAssignableFrom(typeof(uint)))
            return ((uint)value).ToString(_configuration.Culture);

        if (type.IsAssignableFrom(typeof(ushort)))
            return ((ushort)value).ToString(_configuration.Culture);

        if (type.IsAssignableFrom(typeof(ulong)))
            return ((ulong)value).ToString(_configuration.Culture);

        if (type.IsAssignableFrom(typeof(short)))
            return ((short)value).ToString(_configuration.Culture);

        if (type.IsAssignableFrom(typeof(float)))
            return ((float)value).ToString(_configuration.Culture);

        return decimal.Parse(value.ToString()).ToString(_configuration.Culture);
    }

    private string GetFileValue(int rowIndex, int cellIndex, object value)
    {
        var bytes = (byte[])value;

        // TODO: Setting configuration because it might have high cost?
        var format = GetImageFormat(bytes);
        //it can't insert to zip first to avoid cache image to memory
        //because sheet xml is opening.. https://github.com/mini-software/MiniExcel/issues/304#issuecomment-1017031691
        //int rowIndex, int cellIndex
        var file = new FileDto
        {
            Contents = bytes,
            RowIndex = rowIndex,
            CellIndex = cellIndex,
            SheetIndex = _currentSheetIndex
        };

        if (format != ImageFormat.Unknown)
        {
            file.Extension = format.ToString();
            file.IsImage = true;
        }
        else
        {
            file.Extension = "bin";
        }

        _files.Add(file);

        //TODO:Convert to base64
        var base64 = $"@@@fileid@@@,{file.Path}";
        return base64;
    }

    //todo:reconsider cultureinfo
    private (string, string, string) GetDateTimeValue(DateTime value, MiniExcelColumnMapping? columnMapping)
    {
        string? cellValue;
        if (string.IsNullOrEmpty(columnMapping?.ExcelFormat) && !ReferenceEquals(_configuration.Culture, CultureInfo.InvariantCulture))
        {
            cellValue = value.ToString(_configuration.Culture);
            return (RegularCellStyleIndex, ExcelDataTypes.CalculatedString, cellValue);
        }

        var oaDate = CorrectDateTimeValue(value);
        cellValue = oaDate.ToString(CultureInfo.InvariantCulture);
        var format = columnMapping?.ExcelFormatId is { } fmt and not -1 ? fmt.ToString() : DateCellStyleIndex;

        return (format, ExcelDataTypes.Numeric, cellValue);
    }

    private static double CorrectDateTimeValue(DateTime value)
    {
        // Excel says 1900 was a leap year  :( Replicate an incorrect behavior thanks
        // to Lotus 1-2-3 decision from 1983...
        // https://github.com/ClosedXML/ClosedXML/blob/develop/ClosedXML/Extensions/DateTimeExtensions.cs#L45
        const double serialDate01March1900 = 61d;

        var oaDate = value.ToOADate();
        if (oaDate < serialDate01March1900)
        {
            oaDate--;
        }

        return oaDate;
    }

    private (string, string, string) GetTimeSpanValue(TimeSpan value, MiniExcelColumnMapping? columnMapping)
    {
        var cellValue = value.TotalDays.ToString(CultureInfo.InvariantCulture);
        var format = columnMapping?.ExcelFormatId is { } fmt and not -1 ? fmt.ToString() : TimeCellStyleIndex;

        return (format, ExcelDataTypes.Numeric, cellValue);
    }

    private static string GetDimensionRef(int maxRowIndex, int maxColumnIndex)
    {
        return (maxRowIndex, maxColumnIndex) switch
        {
            (<= 1, 0) => "A1",
            (_, <= 1) => $"A1:A{maxRowIndex}",
            (0, _) => $"A1:{CellReferenceConverter.GetAlphabeticalIndex(maxColumnIndex - 1)}1",
            _ => $"A1:{CellReferenceConverter.GetAlphabeticalIndex(maxColumnIndex - 1)}{maxRowIndex}"
        };
    }

    private string GetDrawingRelationshipXml(int sheetIndex)
    {
        var drawing = new StringBuilder();
        foreach (var image in _files.Where(w => w.IsImage && w.SheetIndex == sheetIndex))
        {
            drawing.AppendLine(ExcelXml.ImageRelationship(image));
        }

        if (_charts.ContainsKey(sheetIndex))
        {
            drawing.AppendLine(ChartXml.ChartRelationship(sheetIndex));
        }

        return drawing.ToString();
    }

    private string GetDrawingXml(int sheetIndex)
    {
        var drawing = new StringBuilder();

        for (int fileIndex = 0; fileIndex < _files.Count; fileIndex++)
        {
            var file = _files[fileIndex];
            if (file.IsImage && file.SheetIndex == sheetIndex)
            {
                drawing.Append(ExcelXml.DrawingXml(file, fileIndex));
            }
        }

        if (_charts.ContainsKey(sheetIndex))
        {
            drawing.Append(ChartXml.ChartSheetAnchor(sheetIndex));
        }

        return drawing.ToString();
    }

    private static readonly Regex TableNameRegex = new(@"^[A-Za-z_\\][A-Za-z0-9_.]{0,254}\z");

    // Names that Excel reads as R1C1 references, such as R, C, RC, R5 and R1C1
    private static readonly Regex R1C1ReferenceRegex = new(@"^(R\d*C?\d*|C\d*)$", RegexOptions.IgnoreCase);

    private static bool IsValidTableName(string name)
        => TableNameRegex.IsMatch(name)
           && !R1C1ReferenceRegex.IsMatch(name)
           && !CellReferenceConverter.TryParseCellReference(name, out _, out _);

    private string? GetTableXml(OpenXmlTableOptions options, List<MiniExcelColumnMapping?> mappings, int maxRowIndex, int maxColumnIndex)
    {
        // Null mappings are gaps between columns placed by index, which would leave a table column without a header
        if (mappings.Any(m => m is null))
            throw new NotSupportedException("A table needs adjacent columns, so it can't be used with column indexes that leave gaps");

        if (maxColumnIndex == 0 || (!_printHeader && maxRowIndex == 0))
            return null;

        List<string> columnNames = _printHeader
            ? [.. mappings.Where(m => !m!.ExcelIgnoreColumn).Select(m => m!.ExcelColumnName ?? "")]
            : [.. Enumerable.Range(1, maxColumnIndex).Select(i => $"Column{i}")];

        if (columnNames.Any(string.IsNullOrEmpty))
            throw new InvalidOperationException("Table column names can't be empty");
        if (columnNames.Distinct(StringComparer.OrdinalIgnoreCase).Count() != columnNames.Count)
            throw new InvalidOperationException("Table column names must be unique");

        var name = options.Name is null ? $"Table{_currentSheetIndex}"
            : _currentSheetIndex == 1 ? options.Name
            : $"{options.Name}{_currentSheetIndex}";
        if (!IsValidTableName(name))
            throw new ArgumentException($"'{name}' is not a valid table name");

        // A table needs at least one data row, so a header without data takes in the empty row below it
        var lastRow = _printHeader ? Math.Max(maxRowIndex, 2) : maxRowIndex;
        var reference = $"A1:{CellReferenceConverter.GetCellFromCoordinates(maxColumnIndex, lastRow)}";

        return ExcelXml.Table(_currentSheetIndex, name, reference, _printHeader, columnNames, options);
    }

    private (string WorkbookContents, string WorkbookRelsContents, Dictionary<string, string> SheetRelsContents) GenerateWorkbookItems()
    {
        var workbookContents = new StringBuilder();
        var workbookRelsContents = new StringBuilder();
        var sheetsRelsDict = new Dictionary<string, string>();

        var sheetId = 0;
        foreach (var sheetDto in _sheets)
        {
            sheetId++;

            workbookContents.AppendLine(ExcelXml.Sheet(sheetDto, sheetId));
            workbookRelsContents.AppendLine(ExcelXml.WorksheetRelationship(sheetDto));
            
            //TODO: support multiple drawing
            var sheetRels = ExcelXml.DrawingRelationship(sheetId);
            if (_tables.ContainsKey(sheetDto.SheetIdx))
                sheetRels += ExcelXml.TableRelationship(sheetDto.SheetIdx);
            sheetsRelsDict.Add(sheetDto.RelsPath, sheetRels);
        }

        return (workbookContents.ToString(), workbookRelsContents.ToString(), sheetsRelsDict);
    }
}
