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

namespace Apache.Luovell.OpenXml.FluentMapping.Configuration;

internal partial class PropertyMappingBuilder<T, TProperty> : IPropertyMappingBuilder<T, TProperty>
{
#if NET
    [GeneratedRegex("^[A-Z]+[0-9]+$")] private static partial Regex CellAddressRegexImpl();
    private static readonly Regex CellAddressRegex = CellAddressRegexImpl();
#else
    private static readonly Regex CellAddressRegex = new("^[A-Z]+[0-9]+$", RegexOptions.Compiled);
#endif
    
    private readonly PropertyMapping _mapping;
    
    internal PropertyMappingBuilder(PropertyMapping mapping)
    {
        _mapping = mapping;
    }
    
    public IPropertyMappingBuilder<T, TProperty> ToCell(string cellAddress)
    {
        if (string.IsNullOrEmpty(cellAddress))
            throw new ArgumentException("Cell address cannot be null or empty", nameof(cellAddress));
        
        // Basic validation for cell address format (e.g., A1, AB123, etc.)
        if (!CellAddressRegex.IsMatch(cellAddress))
            throw new ArgumentException($"Invalid cell address format: {cellAddress}. Expected format like A1, B2, AA10, etc.", nameof(cellAddress));
            
        _mapping.CellAddress = cellAddress;
        return this;
    }
    
    public IPropertyMappingBuilder<T, TProperty> WithFormat(string format)
    {
        _mapping.Format = format;
        return this;
    }
    
    public IPropertyMappingBuilder<T, TProperty> WithFormula(string formula)
    {
        _mapping.Formula = formula;
        return this;
    }
}
