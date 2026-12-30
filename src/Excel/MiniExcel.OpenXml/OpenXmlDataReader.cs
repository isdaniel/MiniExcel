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

using Apache.Luovell.OpenXml.Reader;

namespace Apache.Luovell.OpenXml;

public sealed class OpenXmlDataReader : MiniExcelDataReaderBase
{
    private readonly bool _expectsSingleResult;

    private readonly string[] _sheetNames;
    private int _currentSheetIndex;
    private string _currentSheetName;
    
    private string _startCell;


    private OpenXmlDataReader(OpenXmlReader reader, string sheetName, bool hasHeaderRow, string startCell, bool isAsyncSource, bool expectsSingleResult, string[] sheetNames, OpenXmlConfiguration configuration)
        : base(reader, hasHeaderRow, isAsyncSource, configuration)
    {
        _startCell = startCell;
        _expectsSingleResult = expectsSingleResult;
        _sheetNames =  sheetNames;
        _currentSheetName = sheetName;
    }

    internal static OpenXmlDataReader Create(Stream stream, bool hasHeaderRow = false, string? sheetName = null, string startCell = "A1", OpenXmlConfiguration? configuration = null, bool leaveOpen = false)
    {
        OpenXmlReader? reader = null;
        OpenXmlDataReader? dataReader = null;
        configuration ??= OpenXmlConfiguration.Default;

        try
        {
            reader = OpenXmlReader.Create(stream, configuration, leaveOpen);

            bool isSingleResult = false;
            string[] sheetNames = [];
            if (string.IsNullOrEmpty(sheetName))
            {
                var sheets = OpenXmlReader.GetWorkbookRels(reader.Archive.EntryCollection);
                sheetNames = sheets?.Where(s => !s.IsChartSheet).Select(s => s.Name).ToArray() ?? [];
                if (sheetNames.Length == 0)
                    throw new InvalidOperationException("The workbook contains no worksheets to read.");
            }
            else
            {
                isSingleResult = true;
            }

            dataReader = new OpenXmlDataReader(reader, sheetName ?? sheetNames[0], hasHeaderRow, startCell, isAsyncSource: false, isSingleResult, sheetNames, configuration)
            {
                Source = reader.Query(hasHeaderRow, sheetName, startCell).GetEnumerator(),
            };

            dataReader.InitializeResult(dataReader.Source.MoveNext() ? dataReader.Source.Current : null);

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

    internal static async Task<OpenXmlDataReader> CreateAsync(Stream stream, bool hasHeaderRow = false, string? sheetName = null, string startCell = "A1", OpenXmlConfiguration? configuration = null, bool leaveOpen = false, CancellationToken cancellationToken = default)
    {
        OpenXmlReader? reader = null;
        OpenXmlDataReader? dataReader = null;
        configuration ??= OpenXmlConfiguration.Default;

        try
        {
            reader = await OpenXmlReader.CreateAsync(stream, configuration, leaveOpen, cancellationToken).ConfigureAwait(false);

            bool isSingleResult = false;
            string[] sheetNames = [];
            if (string.IsNullOrEmpty(sheetName))
            {
                var sheets = await OpenXmlReader.GetWorkbookRelsAsync(reader.Archive.EntryCollection, cancellationToken).ConfigureAwait(false);
                sheetNames = sheets?.Where(s => !s.IsChartSheet).Select(s => s.Name).ToArray() ?? [];
                if (sheetNames.Length == 0)
                    throw new InvalidOperationException("The workbook contains no worksheets to read.");
            }
            else
            {
                isSingleResult = true;
            }

            dataReader = new OpenXmlDataReader(reader, sheetName ?? sheetNames[0], hasHeaderRow, startCell, isAsyncSource: true, isSingleResult, sheetNames, configuration)
            {
                AsyncSource = reader.QueryAsync(hasHeaderRow, sheetName, startCell, cancellationToken).GetAsyncEnumerator(cancellationToken),
            };

            var hasRow = await dataReader.AsyncSource.MoveNextAsync().ConfigureAwait(false);
            dataReader.InitializeResult(hasRow ? dataReader.AsyncSource.Current : null);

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
    /// Returns the name of the worksheet currently being read. 
    /// </summary>
    public string GetWorksheetName() => _currentSheetName;
    
    private void InitializeResult(IDictionary<string, object?>? firstRow)
    {
        IsFirstRow = true;
        IsEmpty = firstRow is null;
        Columns = firstRow?.Keys.ToList() ?? [];
        FieldCount = Columns.Count;
        Schema = null;
        Ordinals.Clear();
    }

    private void NextResultCore()
    {
        Source!.Dispose();
        Source = MiniExcelReader.Query(HasHeaderRow, _sheetNames[_currentSheetIndex], _startCell).GetEnumerator();
 
        InitializeResult(Source.MoveNext() ? Source.Current : null);
    }

    public override bool NextResult()
    {
        if (IsClosed)
            throw new InvalidOperationException("The data reader has been closed");

        if (IsAsyncSource)
            throw new InvalidOperationException("The data reader was configured to execute asynchronously");

        if (_expectsSingleResult || _currentSheetIndex + 1 >= _sheetNames.Length)
            return false;

        _currentSheetIndex++;
        _currentSheetName = _sheetNames[_currentSheetIndex];
        
        NextResultCore();
        return true;
    }

    public override async Task<bool> NextResultAsync(CancellationToken cancellationToken = default)
    {
        if (IsClosed)
            throw new InvalidOperationException("The data reader has been closed");

        if (_expectsSingleResult || _currentSheetIndex + 1 >= _sheetNames.Length)
            return false;

        _currentSheetIndex++;
        _currentSheetName = _sheetNames[_currentSheetIndex];

        if (!IsAsyncSource)
        {
            await Task.Run(NextResultCore, cancellationToken).ConfigureAwait(false);
            return true;
        }

        await AsyncSource!.DisposeAsync().ConfigureAwait(false);
        AsyncSource = MiniExcelReader.QueryAsync(HasHeaderRow, _sheetNames[_currentSheetIndex], _startCell, cancellationToken).GetAsyncEnumerator(cancellationToken);

        var hasRow = await AsyncSource.MoveNextAsync().ConfigureAwait(false);
        InitializeResult(hasRow ? AsyncSource.Current : null);

        return true;
    }
}
