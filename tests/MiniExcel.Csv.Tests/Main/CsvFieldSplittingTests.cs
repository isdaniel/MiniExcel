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

namespace Apache.Luovell.Csv.Tests.Main;

/// <summary>
/// Pins how a single CSV row is cut into fields (separators, quotes, escaped quotes, empty fields).
/// The expectations describe the behavior of the reader, including its handling of malformed rows,
/// so that the field splitting can be reimplemented without changing what users get back.
/// Every case is read through the synchronous and the asynchronous API.
/// </summary>
public class CsvFieldSplittingTests
{
    private readonly CsvImporter _csvImporter = MiniExcelV2.Importers.GetCsvImporter();

    [Theory]
    [InlineData("a,b,c", new[] { "a", "b", "c" })]
    [InlineData("x", new[] { "x" })]
    [InlineData("a,,c", new[] { "a", "", "c" })]
    [InlineData(",,", new[] { "", "", "" })]
    [InlineData("a,", new[] { "a", "" })]
    [InlineData(",a", new[] { "", "a" })]
    [InlineData(",", new[] { "", "" })]
    [InlineData(" a , b ", new[] { " a ", " b " })]
    [InlineData("é,ü", new[] { "é", "ü" })]
    public async Task FieldsAreCutAtEverySeparator(string row, string[] expected)
    {
        await AssertFieldsAsync(row, expected);
    }

    [Theory]
    [InlineData("\"a,b\",c", new[] { "a,b", "c" })]
    [InlineData("c,\"a,b\"", new[] { "c", "a,b" })]
    [InlineData("\"a,b\",\"c,d\"", new[] { "a,b", "c,d" })]
    [InlineData("\"a,,b\",c", new[] { "a,,b", "c" })]
    [InlineData("\",\"", new[] { "," })]
    [InlineData("\",\",\",\"", new[] { ",", "," })]
    [InlineData("a,\"\",b", new[] { "a", "", "b" })]
    [InlineData("\"\",x", new[] { "", "x" })]
    [InlineData("x,\"\"", new[] { "x", "" })]
    [InlineData("\"a\",\"b\"", new[] { "a", "b" })]
    public async Task QuotedFieldsKeepTheirSeparators(string row, string[] expected)
    {
        await AssertFieldsAsync(row, expected);
    }

    [Theory]
    [InlineData("\"he said \"\"hi\"\"\",x", new[] { "he said \"hi\"", "x" })]
    [InlineData("\"\"\"\",x", new[] { "\"", "x" })]
    [InlineData("\"\"\"a\"\"\",x", new[] { "\"a\"", "x" })]
    [InlineData("\"a\"\"\",b", new[] { "a\"", "b" })]
    [InlineData("\"\"\"a\",b", new[] { "\"a", "b" })]
    [InlineData("\"a\"\"b,c\",d", new[] { "a\"b,c", "d" })]
    [InlineData("\"\"\"a,b\"\"\",c", new[] { "\"a,b\"", "c" })]
    public async Task DoubledQuotesAreUnescaped(string row, string[] expected)
    {
        await AssertFieldsAsync(row, expected);
    }

    [Theory]
    [InlineData("a\"b\"c,d", new[] { "a\"b\"c", "d" })]
    [InlineData("a,b\"c\"d,e", new[] { "a", "b\"c\"d", "e" })]
    [InlineData("a,b\"c,d\"e,f", new[] { "a", "b\"c,d\"e", "f" })]
    [InlineData("\"a\"b,c", new[] { "a\"b", "c" })]
    [InlineData("a\"\"b,c", new[] { "a\"b", "c" })]
    public async Task QuotesInTheMiddleOfAFieldAreKept(string row, string[] expected)
    {
        await AssertFieldsAsync(row, expected);
    }

    [Theory]
    // Only one quote at each end is removed, and only when it is the first or the last character of the field.
    [InlineData("a, \"b,c\"", new[] { "a", " \"b,c" })]
    [InlineData("\"b,c\" ,d", new[] { "b,c\" ", "d" })]
    [InlineData("\"a\" ,\"b\"", new[] { "a\" ", "b" })]
    public async Task OnlyAQuoteAtTheEdgeOfAFieldIsRemoved(string row, string[] expected)
    {
        await AssertFieldsAsync(row, expected);
    }

    [Theory]
    // Rows whose quotes do not pair up. This documents what the reader returns today; it is not a promise
    // that such rows are valid CSV. A separator is a field boundary when an even number of quotes follows it.
    [InlineData("5\" pipe,abc", new[] { "5\" pipe", "abc" })]
    [InlineData("a,\"b", new[] { "a,\"b" })]
    [InlineData("\"a,b", new[] { "a", "b" })]
    [InlineData("a,b\"", new[] { "a,b" })]
    [InlineData("\"a,b,c", new[] { "a", "b", "c" })]
    [InlineData("a,\"b,c", new[] { "a,\"b", "c" })]
    [InlineData("\"", new[] { "" })]
    [InlineData("a,\"", new[] { "a," })]
    public async Task RowsWithUnpairedQuotesKeepTheirCurrentSplit(string row, string[] expected)
    {
        await AssertFieldsAsync(row, expected, new CsvConfiguration { ReadLineBreaksWithinQuotes = false });
        await AssertFieldsAsync(row, expected, new CsvConfiguration { ReadLineBreaksWithinQuotes = true });
    }

    [Fact]
    public async Task AQuoteThatIsNeverClosedAbsorbsTheFollowingLines()
    {
        // The default configuration keeps reading lines while the number of quotes is odd.
        await AssertFieldsAsync("\"a,b\nc,d", ["a", "b\r\nc", "d"]);
        await AssertFieldsAsync("\"a,b\r\nc,d", ["a", "b\r\nc", "d"]);
    }

    [Theory]
    [InlineData("\"line1\r\nline2\",b", new[] { "line1\r\nline2", "b" })]
    [InlineData("\"line1\nline2\",b", new[] { "line1\r\nline2", "b" })]
    [InlineData("a,\"1,2\r\n3,4\"", new[] { "a", "1,2\r\n3,4" })]
    [InlineData("\"p\r\n\r\nq\",b", new[] { "p\r\n\r\nq", "b" })]
    [InlineData("\"p\"\"\r\nq\",b", new[] { "p\"\r\nq", "b" })]
    public async Task QuotedFieldsMayContainLineBreaks(string text, string[] expected)
    {
        await AssertFieldsAsync(text, expected);
    }

    [Fact]
    public async Task LineBreaksInsideQuotesAreJoinedWithTheConfiguredNewLine()
    {
        var config = new CsvConfiguration { NewLine = "\n" };
        await AssertFieldsAsync("\"line1\r\nline2\",b", ["line1\nline2", "b"], config);
    }

    [Theory]
    // An unterminated quote makes the reader append the following lines, and with "\n" as the configured new line a
    // field can end in a quote followed by a line feed. That quote is removed like a closing quote and the line feed
    // stays. This documents what the reader returns today for such malformed rows.
    [InlineData("line8\"\n\n", new[] { "line8\n" })]
    [InlineData("a,x\"\n\n", new[] { "a,x\n" })]
    [InlineData("a\"\n,b", new[] { "a\n", "b" })]
    [InlineData("\"\"\"\n\n", new[] { "\"\n" })]
    public async Task AQuoteBeforeAFinalLineFeedIsRemovedLikeAClosingQuote(string text, string[] expected)
    {
        await AssertFieldsAsync(text, expected, new CsvConfiguration { NewLine = "\n" });
    }

    [Theory]
    [InlineData(';')]
    [InlineData('\t')]
    [InlineData('|')]
    [InlineData('.')]
    [InlineData('$')]
    [InlineData('^')]
    [InlineData('*')]
    [InlineData('+')]
    [InlineData('?')]
    [InlineData('(')]
    [InlineData(')')]
    [InlineData('[')]
    [InlineData(']')]
    [InlineData('{')]
    [InlineData('}')]
    [InlineData('\\')]
    [InlineData('/')]
    [InlineData('#')]
    [InlineData('-')]
    [InlineData(' ')]
    [InlineData('a')]
    public async Task AnyCharacterCanBeTheSeparator(char separator)
    {
        var config = new CsvConfiguration { Seperator = separator };
        var s = separator.ToString();

        await AssertFieldsAsync($"x{s}y{s}z", ["x", "y", "z"], config);
        await AssertFieldsAsync($"\"x{s}y\"{s}z", [$"x{s}y", "z"], config);
        await AssertFieldsAsync($"{s}x{s}{s}", ["", "x", "", ""], config);
        await AssertFieldsAsync($"\"q\"\"{s}\"\"\"{s}z", [$"q\"{s}\"", "z"], config);
    }

    [Fact]
    public async Task CommaIsNotASeparatorWhenAnotherSeparatorIsConfigured()
    {
        var config = new CsvConfiguration { Seperator = ';' };
        await AssertFieldsAsync("a,b;c,d", ["a,b", "c,d"], config);
    }

    [Fact]
    public async Task ASplitFunctionReplacesTheDefaultSplitting()
    {
        // The default splitting would cut this row at the comma and keep "b|c" together.
        var config = new CsvConfiguration { SplitFn = row => row.Split('|') };

        await AssertFieldsAsync("a,b|c", ["a,b", "c"], config);
    }

    [Fact]
    public async Task AFieldListFromASplitFunctionIsUsedAsItIs()
    {
        // Neither the quotes around a field nor the doubled quotes inside it are touched.
        var config = new CsvConfiguration { SplitFn = row => [row] };

        await AssertFieldsAsync("\"a,b\",\"\"\"c\"\"\"", ["\"a,b\",\"\"\"c\"\"\""], config);
    }

    [Fact]
    public async Task ASplitFunctionIsCalledOncePerRowWithTheTextOfTheRow()
    {
        foreach (var useAsync in new[] { false, true })
        {
            var rowsSeen = new List<string>();
            var config = new CsvConfiguration
            {
                SplitFn = row =>
                {
                    rowsSeen.Add(row);
                    return row.Split('|');
                }
            };

            using var stream = new MemoryStream(Encoding.UTF8.GetBytes("a|b\r\n\"c|d\"\r\ne|f"));
            var rows = await ReadRowsAsync(stream, config, useAsync);

            Assert.Equal(new[] { "a|b", "\"c|d\"", "e|f" }, rowsSeen);
            Assert.Equal(
                new[]
                {
                    new[] { "a", "b" },
                    new[] { "\"c", "d\"" },
                    new[] { "e", "f" }
                },
                rows.ToArray());
        }
    }

    [Fact]
    public async Task WideRowsAreCutIntoAllTheirFields()
    {
        const int fieldCount = 3000;
        var expected = Enumerable.Range(0, fieldCount)
            .Select(i => i % 7 == 0 ? $"v{i},{i}" : i % 11 == 0 ? $"say \"{i}\"" : $"v{i}")
            .ToArray();
        var row = string.Join(",", expected.Select(Quote));

        await AssertFieldsAsync(row, expected);
    }

    [Fact]
    public async Task LongQuotedFieldsAreNotCut()
    {
        var text = string.Concat(Enumerable.Repeat("one,two \"\"three\"\", four; ", 1000));
        var expected = text.Replace("\"\"", "\"");

        await AssertFieldsAsync($"before,\"{text}\",after", ["before", expected, "after"]);
    }

    [Fact]
    public void QuotedHeaderNamesKeepTheirSeparators()
    {
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes("\"Full,Name\",\"Say \"\"hi\"\"\",Age\r\n\"Doe, Jane\",x,30\r\n"));

        var rows = _csvImporter.Query(stream, hasHeaderRow: true).Cast<IDictionary<string, object?>>().ToList();

        var row = Assert.Single(rows);
        Assert.Equal(new[] { "Full,Name", "Say \"hi\"", "Age" }, row.Keys);
        Assert.Equal("Doe, Jane", row["Full,Name"]);
        Assert.Equal("x", row["Say \"hi\""]);
        Assert.Equal("30", row["Age"]);
    }

    [Fact]
    public async Task EveryRowOfAFileIsCutIndependently()
    {
        var text = string.Join("\r\n", "a,b,c", "\"1,1\",2,3", "x,\"y\"\"z\",", ",,", "\"m\r\nn\",o,p");

        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(text));
        var rows = await ReadRowsAsync(stream, null, useAsync: false);

        Assert.Equal(
            new[]
            {
                new[] { "a", "b", "c" },
                new[] { "1,1", "2", "3" },
                new[] { "x", "y\"z", "" },
                new[] { "", "", "" },
                new[] { "m\r\nn", "o", "p" }
            },
            rows.ToArray());
    }

    private static string Quote(string value) => $"\"{value.Replace("\"", "\"\"")}\"";

    private async Task AssertFieldsAsync(string text, string[] expected, CsvConfiguration? configuration = null)
    {
        foreach (var useAsync in new[] { false, true })
        {
            using var stream = new MemoryStream(Encoding.UTF8.GetBytes(text));
            var rows = await ReadRowsAsync(stream, configuration, useAsync);

            var row = Assert.Single(rows);
            Assert.Equal(expected, row);
        }
    }

    private async Task<List<string?[]>> ReadRowsAsync(Stream stream, CsvConfiguration? configuration, bool useAsync)
    {
        var rows = new List<string?[]>();
        if (useAsync)
        {
            await foreach (IDictionary<string, object?> row in _csvImporter.QueryAsync(stream, hasHeaderRow: false, configuration: configuration))
                rows.Add(row.Values.Select(v => (string?)v).ToArray());
        }
        else
        {
            foreach (IDictionary<string, object?> row in _csvImporter.Query(stream, hasHeaderRow: false, configuration: configuration))
                rows.Add(row.Values.Select(v => (string?)v).ToArray());
        }

        return rows;
    }
}
