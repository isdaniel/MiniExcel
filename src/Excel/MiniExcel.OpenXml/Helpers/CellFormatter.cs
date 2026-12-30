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

namespace Apache.Luovell.OpenXml.Helpers;

/// <summary>
/// Utility class for formatting cell values consistently across the mapping system.
/// Centralizes Excel-specific formatting logic to reduce code duplication.
/// </summary>
internal static class CellFormatter
{
    /// <summary>
    /// Excel epoch date used for date/time calculations.
    /// Excel treats dates as days since this date.
    /// </summary>
    public static readonly DateTime ExcelEpoch = new(1899, 12, 30);

    /// <summary>
    /// Formats a value for Excel cell output, returning both the formatted string and cell type.
    /// </summary>
    /// <param name="value">The value to format</param>
    /// <returns>A tuple containing the formatted value and the Excel cell type</returns>
    public static (string? value, string? type) FormatCellValue(object? value)
    {
        if (value is null)
            return (null, null);
        
        switch (value)
        {
            case string s:
                // Use inline string to avoid shared string table
                return (s, "inlineStr");
                
            case DateTime dt:
                // Excel stores dates as numbers
                var excelDate = (dt - ExcelEpoch).TotalDays;
                return (excelDate.ToString(CultureInfo.InvariantCulture), null);
                
            case DateTimeOffset dto:
                var excelDateOffset = (dto.DateTime - ExcelEpoch).TotalDays;
                return (excelDateOffset.ToString(CultureInfo.InvariantCulture), null);
                
            case bool b:
                return (b ? "1" : "0", "b");
                
            case byte:
            case sbyte:
            case short:
            case ushort:
            case int:
            case uint:
            case long:
            case ulong:
            case float:
            case double:
            case decimal:
                return (Convert.ToString(value, CultureInfo.InvariantCulture), null);
                
            default:
                // Convert to string
                return (value.ToString(), "inlineStr");
        }
    }

}