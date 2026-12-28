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

public class CsvConfiguration : MiniExcelBaseConfiguration
{
    private static readonly Encoding DefaultEncoding = new UTF8Encoding(true);

    internal static CsvConfiguration Default => new();

    public char Seperator { get; set; } = ',';
    public string NewLine { get; set; } = "\r\n";
    public bool ReadLineBreaksWithinQuotes { get; set; } = true;

    /// <summary>
    /// Empty fields will be converted to null when queried as strings, or to the default value of the corresponding mapped type. 
    /// </summary>
    public bool ReadEmptyFieldsAsDefault { get; set; } = false;

    /// <summary>
    /// When set to true, rows with fewer columns than the header are padded with default values
    /// instead of throwing ColumnNotFoundException. Default is false.
    /// </summary>
    public bool FillMissingColumns { get; set; } = false;
    public bool AlwaysQuote { get; set; } = false;
    public bool QuoteWhitespaces { get; set; } = true;
    public Func<string, string[]>? SplitFn { get; set; }

    // we leave the stream open by default and close it in the CsvReader unless the consumer decides to keep it open.
    public Func<Stream, StreamReader> StreamReaderFunc
    {
        get => field ??= stream => new StreamReader(stream, DefaultEncoding, true, BufferSize, leaveOpen: true);
        set;
    }

    public Func<Stream, StreamWriter> StreamWriterFunc
    {
        get => field ??= stream => new StreamWriter(stream, DefaultEncoding, BufferSize);
        set;
    }
}
