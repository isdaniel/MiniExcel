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

using Apache.Luovell.OpenXml.FluentMapping.Configuration;

namespace Apache.Luovell.OpenXml.FluentMapping;

public sealed class MappingRegistry
{
    private readonly Dictionary<Type, object> _compiledMappings = new();

#if NET9_0_OR_GREATER
    private readonly Lock _lock = new();
#else
    private readonly object _lock = new();
#endif

    public void Configure<T>(Action<IMappingConfiguration<T>>? configure)
    {
        if (configure is null)
            throw new ArgumentNullException(nameof(configure));
            
        lock (_lock)
        {
            var config = new MappingConfiguration<T>();
            configure(config);
            
            CompileNestedMappings(config);
            
            var compiledMapping = MappingCompiler.Compile(config, this);
            _compiledMappings[typeof(T)] = compiledMapping;
        }
    }
    
    internal CompiledMapping<T> GetMapping<T>()
    {
        lock (_lock)
        {
            return _compiledMappings.TryGetValue(typeof(T), out var mapping)
                ? (CompiledMapping<T>)mapping
                : throw new InvalidOperationException($"No mapping configured for type {typeof(T).Name}. Call Configure<{typeof(T).Name}>() first.");
        }
    }
    
    public bool HasMapping<T>()
    {
        lock (_lock)
        {
            return _compiledMappings.ContainsKey(typeof(T));
        }
    }
    
    internal CompiledMapping<T>? GetCompiledMapping<T>()
    {
        lock (_lock)
        {
            return _compiledMappings.TryGetValue(typeof(T), out var mapping) 
                ? (CompiledMapping<T>)mapping 
                : null;
        }
    }
    
    internal object? GetCompiledMapping(Type type)
    {
        lock (_lock)
        {
            return _compiledMappings.GetValueOrDefault(type);
        }
    }

    private void CompileNestedMappings<T>(MappingConfiguration<T> mappingConfiguration)
    {
        foreach (var collection in mappingConfiguration.CollectionMappings)
        {
            if (collection is { ItemConfiguration: { } configuration, ItemType: { } type })
            {
                CompileNestedMappingInternal(type, configuration);
            }
        }
    }

    private void CompileNestedMappingInternal(Type itemType, object itemConfiguration)
    {
        var method = typeof(MappingRegistry)
            .GetMethod(nameof(CompileNestedMapping), BindingFlags.Instance | BindingFlags.NonPublic)?
            .MakeGenericMethod(itemType);

        method?.Invoke(this, [itemConfiguration]);
    }

    private void CompileNestedMapping<TItem>(MappingConfiguration<TItem> configuration)
    {
        CompileNestedMappings(configuration);

        lock (_lock)
        {
            if (_compiledMappings.ContainsKey(typeof(TItem)))
                return;

            var compiled = MappingCompiler.Compile(configuration, this);
            _compiledMappings[typeof(TItem)] = compiled;
        }
    }
}