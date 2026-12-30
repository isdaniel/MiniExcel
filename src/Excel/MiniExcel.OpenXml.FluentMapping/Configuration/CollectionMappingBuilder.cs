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

internal partial class CollectionMappingBuilder<T, TCollection> : ICollectionMappingBuilder<T, TCollection> where TCollection : IEnumerable
{
#if NET
    [GeneratedRegex("^[A-Z]+[0-9]+$")] private static partial Regex CellAddressRegexImpl();
    private static readonly Regex CellAddressRegex = CellAddressRegexImpl();
#else
    private static readonly Regex CellAddressRegex = new("^[A-Z]+[0-9]+$",  RegexOptions.Compiled);
#endif

    private readonly CollectionMapping _mapping;
    
    internal CollectionMappingBuilder(CollectionMapping mapping)
    {
        _mapping = mapping;
        // Collections are always vertical (rows) by default
        _mapping.Layout = CollectionLayout.Vertical;
    }
    
    public ICollectionMappingBuilder<T, TCollection> StartAt(string cellAddress)
    {
        if (string.IsNullOrEmpty(cellAddress))
            throw new ArgumentException("Cell address cannot be null or empty", nameof(cellAddress));
        
        // Basic validation for cell address format
        if (!CellAddressRegex.IsMatch(cellAddress))
            throw new ArgumentException($"Invalid cell address format: {cellAddress}. Expected format like A1, B2, AA10, etc.", nameof(cellAddress));
            
        _mapping.StartCell = cellAddress;
        return this;
    }
    
    public ICollectionMappingBuilder<T, TCollection> WithSpacing(int spacing)
    {
        if (spacing < 0)
            throw new ArgumentException("Spacing cannot be negative", nameof(spacing));
            
        _mapping.RowSpacing = spacing;
        return this;
    }
    
    public ICollectionMappingBuilder<T, TCollection> WithItemMapping<TItem>(Action<IMappingConfiguration<TItem>> configure)
    {
        if (configure is null)
            throw new ArgumentNullException(nameof(configure));
            
        var itemConfig = new MappingConfiguration<TItem>();
        configure(itemConfig);
        
        _mapping.ItemConfiguration = itemConfig;
        _mapping.ItemType = typeof(TItem);
 
        return this;
    }
}
