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

public sealed partial class MappingTemplater()
{
    private readonly MappingRegistry _registry = new();

    public MappingTemplater(MappingRegistry registry) : this()
    {
        _registry = registry ?? throw new ArgumentNullException(nameof(registry));
    }
    
    [CreateSyncVersion]
    public async Task FillTemplateAsync<T>(
        string? outputPath,
        string? templatePath,
        IEnumerable<T>? values,
        CancellationToken cancellationToken = default) where T : class
    {
        if (string.IsNullOrEmpty(outputPath))
            throw new ArgumentException("Output path cannot be null or empty", nameof(outputPath));
        if (string.IsNullOrEmpty(templatePath))
            throw new ArgumentException("Template path cannot be null or empty", nameof(templatePath));
        if (values is null)
            throw new ArgumentNullException(nameof(values));

        var outputStream = File.Create(outputPath);
        await using var disposableOutputStream = outputStream.ConfigureAwait(false);
        
        var templateStream = File.OpenRead(templatePath);
        await using var disposableTemplateStream = templateStream.ConfigureAwait(false);

        await FillTemplateAsync(outputStream, templateStream, values, cancellationToken).ConfigureAwait(false);
    }

    [CreateSyncVersion]
    public async Task FillTemplateAsync<T>(
        Stream? outputStream,
        Stream? templateStream,
        IEnumerable<T>? values,
        CancellationToken cancellationToken = default) where T : class
    {
        if (outputStream is null)
            throw new ArgumentNullException(nameof(outputStream));
        if (templateStream is null)
            throw new ArgumentNullException(nameof(templateStream));
        if (values is null)
            throw new ArgumentNullException(nameof(values));

        if (!_registry.HasMapping<T>())
            throw new InvalidOperationException(
                $"No mapping configured for type {typeof(T).Name}. Call Configure<{typeof(T).Name}>() first.");

        var mapping = _registry.GetMapping<T>();
        await MappingTemplateApplicator<T>.ApplyTemplateAsync(
            outputStream, templateStream, values, mapping, cancellationToken).ConfigureAwait(false);
    }

    [CreateSyncVersion]
    public async Task FillTemplateAsync<T>(
        Stream? outputStream,
        byte[]? templateBytes,
        IEnumerable<T>? values,
        CancellationToken cancellationToken = default) where T : class
    {
        if (outputStream is null)
            throw new ArgumentNullException(nameof(outputStream));
        if (templateBytes is null)
            throw new ArgumentNullException(nameof(templateBytes));
        if (values is null)
            throw new ArgumentNullException(nameof(values));

        var templateStream = new MemoryStream(templateBytes);
        await using var disposableTemplateStream = templateStream.ConfigureAwait(false);

        await FillTemplateAsync(outputStream, templateStream, values, cancellationToken).ConfigureAwait(false);
    }
}
