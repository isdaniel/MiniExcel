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

// ReSharper disable once CheckNamespace
namespace Apache.Luovell.OpenXml.FluentMapping;

public sealed partial class MappingExporter
{
    private readonly MappingRegistry _registry;

    public MappingExporter()
    {
        _registry = new MappingRegistry();
    }
    
    public MappingExporter(MappingRegistry registry)
    {
        _registry = registry ?? throw new ArgumentNullException(nameof(registry));
    }

    [CreateSyncVersion]
    public async Task ExportAsync<T>(string path, IEnumerable<T>? values, bool overwriteFile = false, CancellationToken cancellationToken = default) where T : class
    {
        var filePath = path.EndsWith(".xlsx",  StringComparison.InvariantCultureIgnoreCase) ? path : $"{path}.xlsx" ;

        var stream = overwriteFile ? File.Create(filePath) : new FileStream(filePath, FileMode.CreateNew);
        await using var disposableStream = stream.ConfigureAwait(false);

        await ExportAsync(stream, values, cancellationToken).ConfigureAwait(false);
    }
    
    [CreateSyncVersion]
    public async Task ExportAsync<T>(Stream? stream, IEnumerable<T>? values, CancellationToken cancellationToken = default) where T : class
    {
        if (stream is null)
            throw new ArgumentNullException(nameof(stream));
        if (values is null)
            throw new ArgumentNullException(nameof(values));

        if (!_registry.HasMapping<T>())
            throw new InvalidOperationException($"No mapping configured for type {typeof(T).Name}. Call Configure<{typeof(T).Name}>() first.");

        var mapping = _registry.GetMapping<T>();
        
        await MappingWriter<T>.SaveAsAsync(stream, values, mapping, cancellationToken).ConfigureAwait(false);
    }
}
