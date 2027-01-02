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

using Apache.Luovell.Tests.Common.Utils;

namespace Apache.Luovell.OpenXml.Tests.Helpers;

/// <summary>The four ways the exporter writes a zip archive.</summary>
public enum CompressionScenario
{
    /// <summary>A new file (zip archive in create mode).</summary>
    Export,
    /// <summary>A new file in fast mode (zip archive in update mode).</summary>
    ExportFastMode,
    /// <summary>A second sheet added to an existing file (zip archive in update mode).</summary>
    InsertSheet,
    /// <summary>A copy of an existing file with a second sheet added (two archives, copying entries).</summary>
    CopyAndAddSheet
}

internal static class CompressionScenarios
{
    private static readonly OpenXmlExporter Exporter = MiniExcelV2.Exporters.GetOpenXmlExporter();

    public static IEnumerable<CompressionScenario> All => Enum.GetValues<CompressionScenario>();

    /// <summary>
    /// Runs <paramref name="scenario"/> and returns the zip file it wrote.
    /// The data has a picture and the shared strings are on, so that the writer creates every kind of part:
    /// worksheet, styles, shared strings, drawing, relationships, media, workbook and content types.
    /// </summary>
    /// <param name="rows">How many rows each sheet has. Only the first 20 have a picture, so that a big sheet does not need a lot of drawings.</param>
    /// <param name="configureOperation">Applied after <paramref name="configure"/> to the configuration of the operation under test only, not to the file it starts from:
    /// it is how InsertSheet and CopyAndAddSheet get another level than the file they work on.</param>
    /// <param name="whileWritingTheSheet">Called with the configuration of the operation under test when the writer reads the second row of the data,
    /// which is while it writes the worksheet: the parts that come after the worksheet are written after the call.</param>
    public static async Task<byte[]> RunAsync(CompressionScenario scenario, bool useAsync, Action<OpenXmlConfiguration>? configure = null,
        int rows = 20, Action<OpenXmlConfiguration>? whileWritingTheSheet = null, Action<OpenXmlConfiguration>? configureOperation = null)
    {
        OpenXmlConfiguration CreateConfiguration(bool fastMode)
        {
            var configuration = new OpenXmlConfiguration { FastMode = fastMode, StringStorageMode = StringStorageMode.Shared };
            configure?.Invoke(configuration);
            return configuration;
        }

        OpenXmlConfiguration CreateOperationConfiguration(bool fastMode)
        {
            var configuration = CreateConfiguration(fastMode);
            configureOperation?.Invoke(configuration);
            return configuration;
        }

        // The data of the operation under test, which can change the configuration of that operation while it is written.
        IEnumerable<CompressionRow> RowsOf(OpenXmlConfiguration configuration)
            => Rows(rows, whileWritingTheSheet is null ? null : () => whileWritingTheSheet(configuration));

        // CopyAndAddSheet starts from a file written with the defaults, because it recompresses every part it copies,
        // so a part that is not at the level under test is easy to tell from one that is.
        // InsertSheet starts from a file at the level under test, because it keeps the parts it does not rewrite as they are.
        async Task<MemoryStream> CreateBaseFileAsync(bool fastMode, bool atTheLevelUnderTest)
        {
            var stream = new MemoryStream();
            var configuration = atTheLevelUnderTest
                ? CreateConfiguration(fastMode)
                : new OpenXmlConfiguration { FastMode = fastMode, StringStorageMode = StringStorageMode.Shared };
            await ExportAsync(stream, "First", configuration, Rows(rows)).ConfigureAwait(false);
            return stream;
        }

        async Task ExportAsync(Stream stream, string sheetName, OpenXmlConfiguration configuration, IEnumerable<CompressionRow> data)
        {
            if (useAsync)
                await Exporter.ExportAsync(stream, data, sheetName: sheetName, configuration: configuration).ConfigureAwait(false);
            else
                Exporter.Export(stream, data, sheetName: sheetName, configuration: configuration);
        }

        switch (scenario)
        {
            case CompressionScenario.Export:
            {
                using var stream = new MemoryStream();
                var configuration = CreateOperationConfiguration(fastMode: false);
                await ExportAsync(stream, "Sheet1", configuration, RowsOf(configuration)).ConfigureAwait(false);
                return stream.ToArray();
            }
            case CompressionScenario.ExportFastMode:
            {
                using var stream = new MemoryStream();
                var configuration = CreateOperationConfiguration(fastMode: true);
                await ExportAsync(stream, "Sheet1", configuration, RowsOf(configuration)).ConfigureAwait(false);
                return stream.ToArray();
            }
            case CompressionScenario.InsertSheet:
            {
                using var stream = await CreateBaseFileAsync(fastMode: true, atTheLevelUnderTest: true).ConfigureAwait(false);
                var configuration = CreateOperationConfiguration(fastMode: true);
                if (useAsync)
                    await Exporter.InsertSheetAsync(stream, RowsOf(configuration), "Second", configuration: configuration).ConfigureAwait(false);
                else
                    Exporter.InsertSheet(stream, RowsOf(configuration), "Second", configuration: configuration);
                return stream.ToArray();
            }
            case CompressionScenario.CopyAndAddSheet:
            {
                using var input = await CreateBaseFileAsync(fastMode: false, atTheLevelUnderTest: false).ConfigureAwait(false);
                input.Position = 0;
                using var output = new MemoryStream();
                var configuration = CreateOperationConfiguration(fastMode: false);
                if (useAsync)
                    await Exporter.CopyAndAddSheetAsync(input, output, RowsOf(configuration), "Second", configuration: configuration).ConfigureAwait(false);
                else
                    Exporter.CopyAndAddSheet(input, output, RowsOf(configuration), "Second", configuration: configuration);
                return output.ToArray();
            }
            default:
                throw new ArgumentOutOfRangeException(nameof(scenario), scenario, null);
        }
    }

    private static IEnumerable<CompressionRow> Rows(int count, Action? onSecondRow = null)
    {
        var picture = File.ReadAllBytes(PathHelper.GetFile("images/test-image-red.png"));
        for (var i = 1; i <= count; i++)
        {
            if (i == 2)
                onSecondRow?.Invoke();

            yield return new CompressionRow { Id = i, Name = $"Name {i}", Picture = i <= 20 ? picture : null };
        }
    }

    public class CompressionRow
    {
        public int Id { get; set; }
        public string Name { get; set; } = "";
        public byte[]? Picture { get; set; }
    }
}
