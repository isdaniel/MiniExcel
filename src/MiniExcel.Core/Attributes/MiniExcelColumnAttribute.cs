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

using System.Resources;

namespace Apache.Luovell.Core.Attributes;

public class MiniExcelColumnAttribute : MiniExcelAttributeBase
{
    private ResourceManager? _resourceManager;

    public string? Name { get; set; }
    public string[]? Aliases { get; set; } = [];
    public string? Format { get; set; }
    public bool Hidden { get; set; }
    public bool Ignore { get; set; }

    /// <summary>
    /// Writes the allowed values of an enum or bool column as an Excel drop-down list (a list data validation) over the exported data rows of the column. It is off by default.
    /// </summary>
    /// <remarks>
    /// The setting is ignored, without an error, on a column of any other type and on the columns of dictionary, DataTable and DataReader sources, whose type is not known.
    /// The export throws an <see cref="Exceptions.InvalidMappingException"/> when the column cannot be offered as a single-choice list:
    /// for a [Flags] enum, a <see cref="DynamicExcelColumn.CustomFormatter"/> on the column, an enum member with an empty, blank, or whitespace-padded Description, two enum members with different values and the same text,
    /// an item that contains a comma, or a list longer than the 255 characters Excel documents for it.
    /// A <see cref="DynamicExcelColumn"/> replaces the attribute of its property as a whole, so it has to set this property again to keep the drop-down.
    /// </remarks>
    public bool DropDown { get; set; }

    internal int FormatId { get; private set; } = -1;
    public double Width { get; set; } = 8.42857143;
    public ColumnType Type { get; set; } = ColumnType.Value;

    private int _index = -1;
    public int Index
    {
        get => _index;
        set => Init(value);
    }

    private string? _indexName;
    public string? IndexName
    {
        get => _indexName;
        set => Init(CellReferenceConverter.GetNumericalIndex(value), value);
    }

    private Type? _resourceType;
    public Type? ResourceType
    {
        get => _resourceType;
        set
        {
            if (_resourceType == value)
                return;

            _resourceType = value;
            if (value is null)
                return;

            const BindingFlags bindingFlags = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
            if (value.GetProperty(nameof(ResourceManager), bindingFlags) is { } property && 
                property.GetValue(null) is ResourceManager resourceManager)
            {
                _resourceManager = resourceManager;
            }
            else
            {
                _resourceManager = new ResourceManager(value);
            }
        }
    }

    internal string? GetColumnName(string? resourceKey = null)
    {
        if (Name is not null)
            return _resourceManager?.GetString(Name) ?? Name;

        if (resourceKey is not null)
            return _resourceManager?.GetString(resourceKey) ?? resourceKey;

        return null;
    }

    private void Init(int index, string? columnName = null)
    {
        if (index < 0)
            throw new ArgumentOutOfRangeException(nameof(index), index, $"Column index {index} must be greater or equal to zero.");

        _index = index;
        _indexName ??= columnName ?? CellReferenceConverter.GetAlphabeticalIndex(index);
    }

    public void SetFormatId(int formatId) => FormatId = formatId;
}

public class DynamicExcelColumn(string key) : MiniExcelColumnAttribute
{
    public string Key { get; set; } = key;
    public Func<object?, object?>? CustomFormatter { get; set; }
}

public enum ColumnType { Value, Formula }
