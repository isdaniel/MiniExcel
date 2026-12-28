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

internal class EnumerableWriteAdapter(IEnumerable values, MiniExcelBaseConfiguration configuration) : IMiniExcelWriteAdapter, IDisposable
{
    private readonly IEnumerable _values = values;
    private readonly MiniExcelBaseConfiguration _configuration = configuration;
    private readonly Type? _genericType = TypeHelper.GetGenericIEnumerables(values).FirstOrDefault();

    private IEnumerator? _enumerator;
    private bool _empty;

    public bool TryGetKnownCount(out int count)
    {
        count = 0;
        if (_values is ICollection collection)
        {
            count = collection.Count;
            return true;
        }

        return false;
    }

    public List<MiniExcelColumnMapping>? GetColumns()
    {
        if (ColumnMappingsProvider.TryGetColumnMappings(_genericType, _configuration, out var mappings))
            return mappings;

        _enumerator = _values.GetEnumerator();
        if (_enumerator.MoveNext())
            return ColumnMappingsProvider.GetColumnMappingFromValue(_enumerator.Current, _configuration);
            
        try
        {
            _empty = true;
            return null;
        }
        finally
        {
            Dispose();
        }
    }

    public IEnumerable<CellWriteInfo[]> GetRows(List<MiniExcelColumnMapping> mappings, CancellationToken cancellationToken = default)
    {
        if (_empty)
            yield break;

        try
        {
            if (_enumerator is null)
            {
                _enumerator = _values.GetEnumerator();
                if (!_enumerator.MoveNext())
                    yield break;
            }

            do
            {
                cancellationToken.ThrowIfCancellationRequested();
                yield return GetRowValues(_enumerator.Current, mappings);
            } 
            while (_enumerator.MoveNext());
        }
        finally
        {
            Dispose();
        }
    }

    public void Dispose()
    {
        var enumerator = _enumerator;
        _enumerator = null;
        (enumerator as IDisposable)?.Dispose();
    }

    private static CellWriteInfo[] GetRowValues(object currentValue, List<MiniExcelColumnMapping?> mappings)
    {
        var column = 0;
        var result = new List<CellWriteInfo>(mappings.Count);

        foreach (var map in mappings)
        {
            column++;
            var cellValue = currentValue switch
            {
                _ when map is null => null,
                IDictionary<string, object> genericDictionary => genericDictionary.TryGetValue(map.Key.ToString(), out var value) ? value : null,
                IDictionary dictionary => dictionary[map.Key],
                _ => map.MemberAccessor.GetValue(currentValue)
            };
            result.Add(new CellWriteInfo(cellValue, column, map));
        }

        return result.ToArray();
    }
}
