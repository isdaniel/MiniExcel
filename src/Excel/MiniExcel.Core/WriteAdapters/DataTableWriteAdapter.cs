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

internal class DataTableWriteAdapter(DataTable dataTable, MiniExcelBaseConfiguration configuration) : IMiniExcelWriteAdapter
{
    private readonly DataTable _dataTable = dataTable;
    private readonly MiniExcelBaseConfiguration _configuration = configuration;

    // Ordinal in the DataTable of each mapping returned by GetColumns, ignored columns are left out of both.
    // Filled by GetColumns, so that has to be called before GetRows.
    private readonly List<int> _columnOrdinals = [];

    public bool TryGetKnownCount(out int count)
    {
        count = _dataTable.Rows.Count;
        return true;
    }

    public List<MiniExcelColumnMapping> GetColumns()
    {
        _columnOrdinals.Clear();
        var mappings = new List<MiniExcelColumnMapping>();
        for (var i = 0; i < _dataTable.Columns.Count; i++)
        {
            var columnName = _dataTable.Columns[i].Caption;
            var map = ColumnMappingsProvider.GetColumnMappingFromDynamicConfiguration(columnName, _configuration);
            if (map.ExcelIgnoreColumn)
                continue;

            mappings.Add(map);
            _columnOrdinals.Add(i);
        }
        return mappings;
    }

    public IEnumerable<CellWriteInfo[]> GetRows(List<MiniExcelColumnMapping> mappings, CancellationToken cancellationToken = default)
    {
        for (int row = 0; row < _dataTable.Rows.Count; row++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            yield return GetRowValues(row, mappings);
        }
    }

    private CellWriteInfo[] GetRowValues(int row, List<MiniExcelColumnMapping> mappings)
    {
        var result = new List<CellWriteInfo>(mappings.Count);
        for (int i = 0, column = 1; i < mappings.Count; i++, column++)
        {
            result.Add(new CellWriteInfo(_dataTable.Rows[row][_columnOrdinals[i]], column, mappings[i]));
        }
        return result.ToArray();
    }
}
