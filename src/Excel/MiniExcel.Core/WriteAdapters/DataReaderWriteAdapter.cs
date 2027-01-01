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

namespace Apache.Luovell.Core.WriteAdapters;

internal class DataReaderWriteAdapter(IDataReader reader, MiniExcelBaseConfiguration configuration) : IMiniExcelWriteAdapter
{
    private readonly IDataReader _reader = reader;
    private readonly MiniExcelBaseConfiguration _configuration = configuration;

    public bool TryGetKnownCount(out int count)
    {
        count = 0;
        return false;
    }

    public List<MiniExcelColumnMapping> GetColumns()
    {
        var mappings = new List<MiniExcelColumnMapping>();
        for (var i = 0; i < _reader.FieldCount; i++)
        {
            var columnName = _reader.GetName(i);
            if (!_configuration.UseOnlyDynamicColumns ||
                _configuration.DynamicColumns?.Any(d => string.Equals(d.Key, columnName, StringComparison.OrdinalIgnoreCase)) is true)
            {
                var map = ColumnMappingsProvider.GetColumnMappingFromDynamicConfiguration(columnName, _configuration);
                mappings.Add(map);
            }
        }
        return mappings;
    }

    public IEnumerable<CellWriteInfo[]> GetRows(List<MiniExcelColumnMapping> mappings, CancellationToken cancellationToken = default)
    {
        while (_reader.Read())
        {
            cancellationToken.ThrowIfCancellationRequested();
            yield return GetRowValues(mappings);
        }
    }

    private CellWriteInfo[] GetRowValues(List<MiniExcelColumnMapping> mappings)
    {
        var column = 1;
        var result = new List<CellWriteInfo>(mappings.Count);
    
        for (int i = 0; i < mappings.Count; i++)
        {
            var map = mappings[i];
            if (map is not { ExcelIgnoreColumn: true })
            {
                var columnIndex = _configuration.UseOnlyDynamicColumns
                    ? _reader.GetOrdinal(map.Key.ToString())
                    : i;

                result.Add(new CellWriteInfo(_reader.GetValue(columnIndex), column, map));
                column++;
            }
        }

        return result.ToArray();
    }
}
