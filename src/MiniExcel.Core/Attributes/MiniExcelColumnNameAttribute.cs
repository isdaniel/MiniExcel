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

public class MiniExcelColumnNameAttribute(string columnName, string[]? aliases = null) : MiniExcelAttributeBase
{
    private ResourceManager? _resourceManager;

    public string Name { get; set; } = columnName;
    public string[] Aliases { get; set; } = aliases ?? [];
    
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

    internal string? GetColumnName() => !string.IsNullOrEmpty(Name) 
        ? _resourceManager?.GetString(Name) ?? Name 
        : null;
}
