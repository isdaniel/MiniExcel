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
using Apache.Luovell.Core.Exceptions;
using IMiniExcelReader = Apache.Luovell.Core.Abstractions.IMiniExcelReader;
using MiniExcelMapper = Apache.Luovell.Core.Reflection.MiniExcelMapper;

namespace Apache.Luovell.Csv;

internal sealed partial class CsvReader : IMiniExcelReader
{
    private readonly Stream _stream;
    private readonly bool _leaveOpen;
    private readonly CsvConfiguration _config;

    private bool _disposed;

    internal CsvReader(Stream stream, IMiniExcelConfiguration? configuration, bool leaveOpen = false)
    {
        _stream = stream;
        _leaveOpen = leaveOpen;
        _config = configuration as CsvConfiguration ?? CsvConfiguration.Default;
    }

    [CreateSyncVersion]
    public IAsyncEnumerable<IDictionary<string, object?>> QueryAsync(bool hasHeaderRow, string? sheetName, string startCell, CancellationToken cancellationToken = default)
        => QueryCoreAsync(hasHeaderRow, startCell, headerOnly: false, cancellationToken);

    [CreateSyncVersion]
    internal async IAsyncEnumerable<IDictionary<string, object?>> QueryCoreAsync(bool hasHeaderRow, string startCell, bool headerOnly,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (startCell != "A1")
            throw new NotImplementedException("CSV does not implement parameter startCell");

        if (_stream.CanSeek)
            _stream.Position = 0;

        using var reader = _config.StreamReaderFunc(_stream);
        var firstRow = true;
        var headRows = new Dictionary<int, string>();

        var rowIndex = 0;
        while (await reader.ReadLineAsync(
#if NET
            cancellationToken
#endif
            ).ConfigureAwait(false) is { } row)
        {
            rowIndex++;
            if (string.IsNullOrWhiteSpace(row))
                continue;
                    
            string finalRow = row;
            
            if (_config.ReadLineBreaksWithinQuotes)
            {
                while (finalRow.Count(c => c == '"') % 2 != 0)
                {
                    var nextPart = await reader.ReadLineAsync(
#if NET
                        cancellationToken
#endif
                    ).ConfigureAwait(false);
                    
                    if (nextPart is null)
                        break;
                    
                    finalRow = string.Concat(finalRow, _config.NewLine, nextPart);
                }
            }
            var read = Split(finalRow);

            // invalid row check
            if (read.Length < headRows.Count && !_config.FillMissingColumns)
            {
                var colIndex = read.Length;
                var headers = headRows.ToDictionary(x => x.Value, x => x.Key);
                var rowValues = read
                    .Select((x, i) => new KeyValuePair<string, object>(headRows[i], x))
                    .ToDictionary(x => x.Key, x => x.Value);

                throw new ColumnNotFoundException(columnIndex: null, headRows[colIndex], [], rowIndex, headers, rowValues, $"Csv read error: Column {colIndex} not found in Row {rowIndex}");
            }

            //header
            if (hasHeaderRow)
            {
                if (firstRow)
                {
                    if (headerOnly)
                    {
                        // CSV headers can exceed Excel's column limit. Use the fields directly as keys.
                        var headers = new Dictionary<string, object?>(read.Length);
                        foreach (var field in read)
                            headers[field ?? string.Empty] = null;
                        yield return headers;
                        yield break;
                    }

                    firstRow = false;
                    for (int i = 0; i <= read.Length - 1; i++)
                        headRows.Add(i, read[i]);
                    continue;
                }

                // fields past the last header have no column name, so they are left out
                var headCell = ExpandoHelper.CreateEmptyByHeaders(headRows);
                var fieldCount = Math.Min(read.Length, headRows.Count);
                if (_config.ReadEmptyFieldsAsDefault)
                {
                    for (int i = 0; i < fieldCount; i++)
                        headCell[headRows[i]] = read[i] is var value and not "" ? value : null;
                }
                else
                {
                    for (int i = 0; i < fieldCount; i++)
                        headCell[headRows[i]] = read[i];
                }

                yield return headCell;
                continue;
            }

            //body
            if (firstRow) // record first row as reference
            {
                firstRow = false;
                for (int i = 0; i <= read.Length - 1; i++)
                    headRows.Add(i, $"c{i + 1}");
            }

            // todo: can we find a way to remove the redundant cell conversions for CSV?
            var maxCol = (_config.FillMissingColumns ? headRows.Count : read.Length) - 1;
            var cell = ExpandoHelper.CreateEmptyByIndices(maxCol, 0);
            if (_config.ReadEmptyFieldsAsDefault)
            {
                for (int i = 0; i <= read.Length - 1; i++)
                    cell[CellReferenceConverter.GetAlphabeticalIndex(i)] = read[i] is var value and not "" ? value : null;
            }
            else
            {
                for (int i = 0; i <= read.Length - 1; i++)
                    cell[CellReferenceConverter.GetAlphabeticalIndex(i)] = read[i];
            }

            yield return cell;
        }
    }

    [CreateSyncVersion]
    public IAsyncEnumerable<T> QueryAsync<T>(string? sheetName, string startCell, bool mapHeaderAsData, CancellationToken cancellationToken = default) where T : class, new()
    {
        var records = QueryAsync(false, sheetName, startCell, cancellationToken);
        return MiniExcelMapper.MapQueryAsync<T>(records, 0, mapHeaderAsData, false, _config, null, cancellationToken);
    }

    [CreateSyncVersion]
    public IAsyncEnumerable<IDictionary<string, object?>> QueryRangeAsync(bool hasHeaderRow, string? sheetName, string startCell, string endCell, CancellationToken cancellationToken = default)
    {
        throw new NotSupportedException("Ranged queries are not supported for csv file");
    }

    [CreateSyncVersion]
    public IAsyncEnumerable<T> QueryRangeAsync<T>(string? sheetName, string startCell, string endCell, bool treatHeaderAsData, CancellationToken cancellationToken = default) where T : class, new()
    {
        var dynamicRecords = QueryRangeAsync(false, sheetName, startCell, endCell, cancellationToken);
        return MiniExcelMapper.MapQueryAsync<T>(dynamicRecords, 0, treatHeaderAsData, false, _config, null, cancellationToken);
    }

    [CreateSyncVersion]
    public IAsyncEnumerable<IDictionary<string, object?>> QueryRangeAsync(bool hasHeaderRow, string? sheetName, int startRowIndex, int startColumnIndex, int? endRowIndex, int? endColumnIndex, CancellationToken cancellationToken = default)
    {
        throw new NotSupportedException("Ranged queries are not supported for csv file");
    }

    [CreateSyncVersion]
    public IAsyncEnumerable<T> QueryRangeAsync<T>(string? sheetName, int startRowIndex, int startColumnIndex, int? endRowIndex, int? endColumnIndex, bool treatHeaderAsData, CancellationToken cancellationToken = default) where T : class, new()
    {
        var dynamicRecords = QueryRangeAsync(false, sheetName, startRowIndex, startColumnIndex, endRowIndex, endColumnIndex, cancellationToken);
        return MiniExcelMapper.MapQueryAsync<T>(dynamicRecords, 0, treatHeaderAsData, false, _config, null, cancellationToken);
    }

    private string[] Split(string row)
    {
        if (_config.SplitFn is not null)
            return _config.SplitFn(row);
        
        //this code from S.O : https://stackoverflow.com/a/11365961/9131476
        return Regex.Split(row, $"{Regex.Escape(_config.Seperator.ToString())}(?=(?:[^\"]|\"[^\"]*\")*$)")
            .Select(s => DoubleQuotesRegexImpl.Replace(s, "").Replace("\"\"", "\""))
            .ToArray();
    }

#if NET
    [GeneratedRegex("^\"|\"$")]
    private static partial Regex DoubleQuotesRegex();
    private static readonly Regex DoubleQuotesRegexImpl = DoubleQuotesRegex();
#else
    private static readonly Regex DoubleQuotesRegexImpl = new Regex("^\"|\"$",  RegexOptions.Compiled);
#endif

    public void Dispose()
    {
        if (!_leaveOpen && !_disposed)
        {
            _stream.Dispose();
            _disposed = true;
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (!_leaveOpen && !_disposed)
        {
            await _stream.DisposeAsync().ConfigureAwait(false);
            _disposed = true;
        }
    }
}
