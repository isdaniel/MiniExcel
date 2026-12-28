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

namespace Apache.Luovell.OpenXml.FluentMapping;

public struct MappedRow(int rowIndex)
{
    private const int MaxColumns = 100;
    private object?[]? _cells = null;
    
    public int RowIndex { get; } = rowIndex;

    public void SetCell(int columnIndex, object? value)
    {
        if (value is null)
            return;
            
        // Lazy initialize cells array
        _cells ??= new object?[MaxColumns];
        
        if (columnIndex is >= 0 and < MaxColumns)
        {
            _cells[columnIndex] = value;
        }
    }
    
    public object? GetCell(int columnIndex)
    {
        if (_cells is null || (columnIndex is < 0 or >= MaxColumns))
            return null;
            
        return _cells[columnIndex];
    }
    
    public bool HasData => _cells is not null;
}