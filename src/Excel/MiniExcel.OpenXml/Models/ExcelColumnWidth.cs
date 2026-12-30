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

namespace Apache.Luovell.OpenXml.Models;

public sealed class ExcelColumnWidth(int index, double width, bool hidden = false)
{
    // Aptos is the default font for Office 2023 and onwards, over which the width of cells are calculated at the size of 11pt.
    // Priorly it was Calibri, which had very similar parameters, so no visual differences should be noticed.
    // todo: consider making other fonts available
    private const double DefaultCellPadding = 5;
    private const double Aptos11MaxDigitWidth = 7;
    public const double Aptos11Padding = DefaultCellPadding /  Aptos11MaxDigitWidth;

    public int Index { get; } = index;
    public double Width { get; set; } = width;
    public bool Hidden { get; set; } = hidden;

    public static double GetWidthFromTextLength(double characters)
        => Math.Round(characters + Aptos11Padding, 8);
}


public sealed class ExcelColumnWidthCollection : IReadOnlyCollection<ExcelColumnWidth>
{
    private readonly Dictionary<int, ExcelColumnWidth> _columnWidths;
    private readonly double _maxWidth;

    public IReadOnlyCollection<ExcelColumnWidth> Columns => _columnWidths.Values;

    private ExcelColumnWidthCollection(ICollection<ExcelColumnWidth> columnWidths, double maxWidth)
    {
        _maxWidth = ExcelColumnWidth.GetWidthFromTextLength(maxWidth);
        _columnWidths = columnWidths.ToDictionary(x => x.Index);
    }

    internal static ExcelColumnWidthCollection GetFromMappings(ICollection<MiniExcelColumnMapping?> mappings, double? minWidth = null, double maxWidth = 200)
    {
        var i = 1;
        List<ExcelColumnWidth> columnWidths = [];

        foreach (var map in mappings)
        {
            if (map is { ExcelHiddenColumn: true } or { ExcelColumnWidth: not null } || minWidth is not null)
            {
                var colIndex = map?.ExcelColumnIndex + 1 ?? i;
                var hidden = map?.ExcelHiddenColumn ?? false;
                var width = map?.ExcelColumnWidth ?? minWidth ?? OpenXmlConfiguration.Default.MinWidth;

                columnWidths.Add(new ExcelColumnWidth(colIndex, width + ExcelColumnWidth.Aptos11Padding, hidden));
            }

            i++;
        }

        return new ExcelColumnWidthCollection(columnWidths, maxWidth);
    }

    internal void AdjustWidth(int columnIndex, string? columnValue)
    {
        if (!string.IsNullOrEmpty(columnValue) && _columnWidths.TryGetValue(columnIndex, out var currentWidth))
        {
            var desiredWidth = ExcelColumnWidth.GetWidthFromTextLength(columnValue.Length);
            var adjustedWidth = Math.Max(currentWidth.Width, desiredWidth);
            currentWidth.Width = Math.Min(_maxWidth, adjustedWidth);
        }
    }

    public IEnumerator<ExcelColumnWidth> GetEnumerator() => _columnWidths.Values.GetEnumerator();
    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    public int Count =>  _columnWidths.Count;
}
