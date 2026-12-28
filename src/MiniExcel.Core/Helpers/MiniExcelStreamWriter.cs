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

namespace Apache.Luovell.Core.Helpers;

public sealed partial class MiniExcelStreamWriter(Stream stream, Encoding encoding, int bufferSize) : IDisposable, IAsyncDisposable
{
    // if leaveOpen is set to false, the StreamWriter closes the underlying stream synchronously in a finally block.
    // Since we want to avoid all synchronous operations when dealing with streams we leave it open here, as it will disposed from the caller anyways 
    private readonly StreamWriter _streamWriter = new(stream, encoding, bufferSize, true);
    private bool _disposed;

    [CreateSyncVersion]
    public async Task WriteAsync(string content, CancellationToken cancellationToken = default)
    {
        if (!string.IsNullOrEmpty(content))
        {
#if NET
            await _streamWriter.WriteAsync(content.AsMemory(), cancellationToken).ConfigureAwait(false);
#else
            cancellationToken.ThrowIfCancellationRequested();
            await _streamWriter.WriteAsync(content).ConfigureAwait(false);
#endif
        }
    }

    [CreateSyncVersion]
    public async Task<long> WriteAndFlushAsync(string content, CancellationToken cancellationToken = default)
    {
        await WriteAsync(content, cancellationToken).ConfigureAwait(false);
        return await FlushAndGetPositionAsync(cancellationToken).ConfigureAwait(false);
    }

    [CreateSyncVersion]
    public async Task<long> FlushAndGetPositionAsync(CancellationToken cancellationToken = default)
    {
        await _streamWriter.FlushAsync(
#if NET
            cancellationToken
#endif
        ).ConfigureAwait(false);
        return _streamWriter.BaseStream.Position;
    }

    public void SetPosition(long position)
    {
        _streamWriter.BaseStream.Position = position;
    }

    public void Dispose()
    {
        if (!_disposed)
        {
            _streamWriter.Dispose();
            _disposed = true;
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (!_disposed)
        {
            await CastAndDispose(_streamWriter).ConfigureAwait(false);
            _disposed = true;
        }
        
        static async ValueTask CastAndDispose(IDisposable? resource)
        {
            if (resource is IAsyncDisposable asyncDisposable)
                await asyncDisposable.DisposeAsync().ConfigureAwait(false);
            else
                resource?.Dispose();
        }
    }
}
