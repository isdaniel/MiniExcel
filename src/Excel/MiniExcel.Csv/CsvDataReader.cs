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

using Apache.Luovell.Core;

namespace Apache.Luovell.Csv;

public sealed class CsvDataReader : MiniExcelDataReaderBase
{
    private CsvDataReader(CsvReader reader, bool hasHeaderRow, bool isAsyncSource, CsvConfiguration configuration)
        : base(reader, hasHeaderRow, isAsyncSource, configuration)
    {
    }
    
    private void InitializeColumns(IDictionary<string, object?> row)
    {
        Columns = row.Keys.ToList();
        FieldCount = Columns.Count;
    }

    internal static CsvDataReader Create(Stream stream, bool hasHeaderRow = false, CsvConfiguration? configuration = null, bool leaveOpen = false)
    {
        CsvReader? reader = null;
        CsvDataReader? dataReader = null;
        configuration ??= CsvConfiguration.Default;

        try
        {
            reader = new CsvReader(stream, configuration, leaveOpen);
            dataReader = new CsvDataReader(reader, hasHeaderRow, isAsyncSource: false, configuration)
            {
                Source = reader.QueryCore(hasHeaderRow, "A1", includeHeaderRow: true).GetEnumerator()
            };

            if (dataReader.Source.MoveNext())
            {
                dataReader.InitializeColumns(dataReader.Source.Current);
                dataReader.IsEmpty = hasHeaderRow && !dataReader.Source.MoveNext();
            }
            else
            {
                dataReader.IsEmpty = true;
            }

            var result = dataReader;
            dataReader = null;
            reader = null;
            stream = null!;

            return result;
        }
        finally
        {
            dataReader?.Dispose();
            reader?.Dispose();

            if (!leaveOpen)
                ((Stream?)stream)?.Dispose();
        }
    }

    internal static async Task<CsvDataReader> CreateAsync(Stream stream, bool hasHeaderRow = false, CsvConfiguration? configuration = null, bool leaveOpen = false, CancellationToken cancellationToken = default)
    {
        CsvReader? reader = null;
        CsvDataReader? dataReader = null;
        configuration ??= CsvConfiguration.Default;

        try
        {
            reader = new CsvReader(stream, configuration, leaveOpen);
            dataReader = new CsvDataReader(reader, hasHeaderRow, isAsyncSource: true, configuration)
            {
                AsyncSource = reader.QueryCoreAsync(hasHeaderRow, "A1", includeHeaderRow: true, cancellationToken).GetAsyncEnumerator(cancellationToken)
            };

            if (await dataReader.AsyncSource.MoveNextAsync().ConfigureAwait(false))
            {
                dataReader.InitializeColumns(dataReader.AsyncSource.Current);
                dataReader.IsEmpty = hasHeaderRow && !await dataReader.AsyncSource.MoveNextAsync().ConfigureAwait(false);
            }
            else
            {
                dataReader.IsEmpty = true;
            }

            var result = dataReader;
            dataReader = null;
            reader = null;
            stream = null!;
            
            return result;
        }
        finally
        {
            if (dataReader is not null)
                await dataReader.DisposeAsync().ConfigureAwait(false);
            
            if (reader?.DisposeAsync() is { } disposeTask)
                await disposeTask.ConfigureAwait(false);
            
            if (!leaveOpen && (Stream?)stream is not null)
                await stream.DisposeAsync().ConfigureAwait(false);
        }
    }

    /// <summary>
    /// This method will throw <see cref="NotSupportedException" />
    /// </summary>
    public override bool NextResult() 
        => throw new NotSupportedException();

    /// <summary>
    /// This method will throw <see cref="NotSupportedException" />
    /// </summary>
    public override Task<bool> NextResultAsync(CancellationToken cancellationToken = default)
        => throw new NotSupportedException();
}
