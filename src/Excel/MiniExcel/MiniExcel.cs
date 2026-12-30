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

using System.Data;
using Apache.Luovell;
using Apache.Luovell.Csv;
using Apache.Luovell.OpenXml;
using Apache.Luovell.OpenXml.Editor;
using Apache.Luovell.OpenXml.Models;
using Apache.Luovell.OpenXml.Picture;
using Zomp.SyncMethodGenerator;

using NewOpenXmlConfiguration = Apache.Luovell.OpenXml.OpenXmlConfiguration;
using NewCsvConfiguration = Apache.Luovell.Csv.CsvConfiguration;
using MiniExcelDataReader = Apache.Luovell.Core.MiniExcelDataReaderBase;

// ReSharper disable once CheckNamespace
namespace Apache.Luovell;

/// <summary>
/// Provides the static API for existing MiniExcel consumers.
/// New code should use the instance-based <see cref="Luovell"/> entry point.
/// </summary>
public static partial class MiniExcel
{
    private static readonly OpenXmlExporter ExcelExporter = MiniExcelV2.Exporters.GetOpenXmlExporter();
    private static readonly OpenXmlImporter ExcelImporter = MiniExcelV2.Importers.GetOpenXmlImporter();
    private static readonly OpenXmlTemplater ExcelTemplater = MiniExcelV2.Templaters.GetOpenXmlTemplater();
    private static readonly OpenXmlEditor ExcelEditor = MiniExcelV2.Editors.GetOpenXmlEditor();
    
    private static readonly CsvExporter CsvExporter = MiniExcelV2.Exporters.GetCsvExporter();
    private static readonly CsvImporter CsvImporter = MiniExcelV2.Importers.GetCsvImporter();

    
    [CreateSyncVersion]
    public static async Task AddPictureAsync(string path, CancellationToken cancellationToken = default, params MiniExcelPicture[] images) 
        => await ExcelTemplater.AddPictureAsync(path, cancellationToken, images).ConfigureAwait(false);
    
    [CreateSyncVersion]
    public static async Task AddPictureAsync(Stream excelStream, CancellationToken cancellationToken = default, params MiniExcelPicture[] images) 
        => await ExcelTemplater.AddPictureAsync(excelStream, cancellationToken, images).ConfigureAwait(false);
    
    public static MiniExcelDataReader GetReader(string path, bool useHeaderRow = false, string? sheetName = null, ExcelType excelType = ExcelType.UNKNOWN, string startCell = "A1", IConfiguration? configuration = null)
    {
        var type = path.GetExcelType(excelType);
        return type switch
        {
            ExcelType.XLSX => ExcelImporter.GetDataReader(path, useHeaderRow, sheetName, startCell, configuration as NewOpenXmlConfiguration),
            ExcelType.CSV => CsvImporter.GetDataReader(path, useHeaderRow, configuration as NewCsvConfiguration),
            _ => throw new NotSupportedException($"Type {type} is not a valid Excel type")
        };
    }
    
    public static MiniExcelDataReader GetReader(this Stream stream, bool useHeaderRow = false, string? sheetName = null, ExcelType excelType = ExcelType.UNKNOWN, string startCell = "A1", IConfiguration? configuration = null)
    {
        var type = stream.GetExcelType(excelType);
        return type switch
        {
            ExcelType.XLSX => ExcelImporter.GetDataReader(stream, useHeaderRow, sheetName, startCell, configuration as NewOpenXmlConfiguration, leaveOpen: true),
            ExcelType.CSV => CsvImporter.GetDataReader(stream, useHeaderRow, configuration as NewCsvConfiguration, leaveOpen: true),
            _ => throw new NotSupportedException($"Type {type} is not a valid Excel type")
        };
    }

    public static async Task<MiniExcelDataReader> GetReaderAsync(
        string path,
        bool useHeaderRow = false,
        string? sheetName = null,
        ExcelType excelType = ExcelType.UNKNOWN,
        string startCell = "A1",
        IConfiguration? configuration = null,
        CancellationToken cancellationToken = default)
    {
        var type = path.GetExcelType(excelType);
        return type switch
        {
            ExcelType.XLSX => await ExcelImporter.GetAsyncDataReader(
                path,
                useHeaderRow,
                sheetName,
                startCell,
                configuration as NewOpenXmlConfiguration,
                cancellationToken).ConfigureAwait(false),
            ExcelType.CSV => await CsvImporter.GetAsyncDataReader(
                path,
                useHeaderRow,
                configuration as NewCsvConfiguration,
                cancellationToken).ConfigureAwait(false),
            _ => throw new NotSupportedException($"Type {type} is not a valid Excel type")
        };
    }

    public static async Task<MiniExcelDataReader> GetReaderAsync(
        Stream stream,
        bool useHeaderRow = false,
        string? sheetName = null,
        ExcelType excelType = ExcelType.UNKNOWN,
        string startCell = "A1",
        IConfiguration? configuration = null,
        bool leaveOpen = true,
        CancellationToken cancellationToken = default)
    {
        var type = stream.GetExcelType(excelType);
        return type switch
        {
            ExcelType.XLSX => await ExcelImporter.GetAsyncDataReader(
                stream,
                useHeaderRow,
                sheetName,
                startCell,
                configuration as NewOpenXmlConfiguration,
                leaveOpen,
                cancellationToken).ConfigureAwait(false),
            ExcelType.CSV => await CsvImporter.GetAsyncDataReader(
                stream,
                useHeaderRow,
                configuration as NewCsvConfiguration,
                leaveOpen,
                cancellationToken).ConfigureAwait(false),
            _ => throw new NotSupportedException($"Type {type} is not a valid Excel type")
        };
    }

    [CreateSyncVersion]
    public static async Task<int> InsertAsync(string path, object value, string sheetName = "Sheet1", ExcelType excelType = ExcelType.UNKNOWN,
        IConfiguration? configuration = null, bool printHeader = true, bool overwriteSheet = false,
        IProgress<int>? progress = null, CancellationToken cancellationToken = default)
    {
        var type = path.GetExcelType(excelType);
        return type switch
        {
            ExcelType.XLSX => await ExcelExporter.InsertSheetAsync(path, value, sheetName, printHeader, overwriteSheet, configuration as NewOpenXmlConfiguration, progress, cancellationToken).ConfigureAwait(false),
            ExcelType.CSV => await CsvExporter.AppendAsync(path, value, printHeader, configuration as NewCsvConfiguration, progress, cancellationToken).ConfigureAwait(false),
            _ => throw new InvalidDataException($"Type {type} is not a valid Excel type")
        };
    }

    [CreateSyncVersion]
    public static async Task<int> InsertAsync(this Stream stream, object value, string sheetName = "Sheet1", ExcelType excelType = ExcelType.XLSX,
        IConfiguration? configuration = null, bool printHeader = true, bool overwriteSheet = false,
        IProgress<int>? progress = null, CancellationToken cancellationToken = default)
    {
        var type = stream.GetExcelType(excelType);
        return type switch
        {
            ExcelType.XLSX => await ExcelExporter.InsertSheetAsync(stream, value, sheetName, printHeader, overwriteSheet, configuration as NewOpenXmlConfiguration, progress, cancellationToken).ConfigureAwait(false),
            ExcelType.CSV => await CsvExporter.AppendAsync(stream, value, configuration as NewCsvConfiguration, progress, cancellationToken).ConfigureAwait(false),
            _ => throw new InvalidDataException($"Type {type} is not a valid Excel type")
        };
    }

    [CreateSyncVersion]
    public static async Task<int[]> SaveAsAsync(string path, object value, bool printHeader = true,
        string sheetName = "Sheet1", ExcelType excelType = ExcelType.UNKNOWN, IConfiguration? configuration = null,
        bool overwriteFile = false, IProgress<int>? progress = null, CancellationToken cancellationToken = default)
    {
        var type = path.GetExcelType(excelType);
        return type switch
        {
            ExcelType.XLSX => await ExcelExporter.ExportAsync(path, value, printHeader, sheetName, overwriteFile, configuration as NewOpenXmlConfiguration, progress, cancellationToken).ConfigureAwait(false),
            ExcelType.CSV => [await CsvExporter.ExportAsync(path, value, printHeader, overwriteFile, configuration as NewCsvConfiguration, progress, cancellationToken).ConfigureAwait(false)],
            _ => throw new InvalidDataException($"Type {type} is not a valid Excel type")
        };
    }

    [CreateSyncVersion]
    public static async Task<int[]> SaveAsAsync(this Stream stream, object value, bool printHeader = true,
        string sheetName = "Sheet1", ExcelType excelType = ExcelType.XLSX, IConfiguration? configuration = null,
        IProgress<int>? progress = null, CancellationToken cancellationToken = default)
    {
        var type = stream.GetExcelType(excelType);
        return type switch
        {
            ExcelType.XLSX => await ExcelExporter.ExportAsync(stream, value, printHeader, sheetName, configuration as NewOpenXmlConfiguration, progress, cancellationToken).ConfigureAwait(false),
            ExcelType.CSV => [await CsvExporter.ExportAsync(stream, value, printHeader, configuration as NewCsvConfiguration, progress, cancellationToken).ConfigureAwait(false)],
            _ => throw new InvalidDataException($"Type {type} is not a valid Excel type")
        };
    }

    [CreateSyncVersion]
    public static async Task<int> CopyAndAddSheetAsync(
        string inputFile,
        string outputFile,
        object value,
        string sheetName = "Sheet1",
        bool printHeader = true,
        bool overwriteFile = false,
        bool overwriteSheet = false,
        NewOpenXmlConfiguration? configuration = null,
        IProgress<int>? progress = null,
        CancellationToken cancellationToken = default)
    {
        return await ExcelExporter.CopyAndAddSheetAsync(
            inputFile,
            outputFile,
            value,
            sheetName,
            printHeader,
            overwriteFile,
            overwriteSheet,
            configuration,
            progress,
            cancellationToken).ConfigureAwait(false);
    }

    [CreateSyncVersion]
    public static async Task<int> CopyAndAddSheetAsync(
        Stream inputStream,
        Stream outputStream,
        object value,
        string sheetName = "Sheet1",
        bool printHeader = true,
        bool overwriteSheet = false,
        NewOpenXmlConfiguration? configuration = null,
        IProgress<int>? progress = null,
        CancellationToken cancellationToken = default)
    {
        return await ExcelExporter.CopyAndAddSheetAsync(
            inputStream,
            outputStream,
            value,
            sheetName,
            printHeader,
            overwriteSheet,
            configuration,
            progress,
            cancellationToken).ConfigureAwait(false);
    }

    [CreateSyncVersion]
    public static IAsyncEnumerable<T> QueryAsync<T>(string path, string? sheetName = null, ExcelType excelType = ExcelType.UNKNOWN, string startCell = "A1", IConfiguration? configuration = null, bool hasHeader = true, CancellationToken cancellationToken = default) where T : class, new()
    {
        var type = path.GetExcelType(excelType);

        // the hasHeader parameter is inverted before being forwarded to the importers' methods
        // as the treatHeaderAsData parameter because they have opposite semantics and defaults
        return type switch
        {
            ExcelType.XLSX => ExcelImporter.QueryAsync<T>(path, sheetName, startCell, !hasHeader, configuration as NewOpenXmlConfiguration, cancellationToken),
            ExcelType.CSV => CsvImporter.QueryAsync<T>(path, !hasHeader, configuration as NewCsvConfiguration, cancellationToken),
            _ => throw new InvalidDataException($"Type {type} is not a valid Excel type")
        };
    }

    [CreateSyncVersion]
    public static IAsyncEnumerable<T> QueryAsync<T>(this Stream stream, string? sheetName = null, ExcelType excelType = ExcelType.UNKNOWN, string startCell = "A1", IConfiguration? configuration = null, bool hasHeader = true, CancellationToken cancellationToken = default) where T : class, new()
    {
        var type = stream.GetExcelType(excelType);

        // the hasHeader parameter is inverted before being forwarded to the importers' methods
        // as the treatHeaderAsData parameter because they have opposite semantics and defaults
        return type switch
        {
            ExcelType.XLSX => ExcelImporter.QueryAsync<T>(stream, sheetName, startCell, !hasHeader, configuration as NewOpenXmlConfiguration, leaveOpen: true, cancellationToken),
            ExcelType.CSV => CsvImporter.QueryAsync<T>(stream, !hasHeader, configuration as NewCsvConfiguration, leaveOpen: true, cancellationToken),
            _ => throw new InvalidDataException($"Type {type} is not a valid Excel type")
        };
    }
   
    [CreateSyncVersion]
    public static IAsyncEnumerable<dynamic> QueryAsync(string path, bool useHeaderRow = false, string? sheetName = null, ExcelType excelType = ExcelType.UNKNOWN, string startCell = "A1", IConfiguration? configuration = null, CancellationToken cancellationToken = default)
    {
        var type = path.GetExcelType(excelType);
        return type switch
        {
            ExcelType.XLSX => ExcelImporter.QueryAsync(path, useHeaderRow, sheetName, startCell, configuration as NewOpenXmlConfiguration, cancellationToken),
            ExcelType.CSV => CsvImporter.QueryAsync(path, useHeaderRow, configuration as NewCsvConfiguration, cancellationToken),
            _ => throw new InvalidDataException($"Type {type} is not a valid Excel type")
        };
    }
    
    [CreateSyncVersion]
    public static IAsyncEnumerable<dynamic> QueryAsync(this Stream stream, bool useHeaderRow = false, string? sheetName = null, ExcelType excelType = ExcelType.UNKNOWN, string startCell = "A1", IConfiguration? configuration = null, CancellationToken cancellationToken = default)
    {
        var type = stream.GetExcelType(excelType);
        return type switch
        {
            ExcelType.XLSX => ExcelImporter.QueryAsync(stream, useHeaderRow, sheetName, startCell, configuration as NewOpenXmlConfiguration, leaveOpen: true, cancellationToken),
            ExcelType.CSV => CsvImporter.QueryAsync(stream, useHeaderRow, configuration as NewCsvConfiguration,leaveOpen: true, cancellationToken),
            _ => throw new InvalidDataException($"Type {type} is not a valid Excel type")
        };
    }

    [CreateSyncVersion]
    public static Task<CommentResultSet> RetrieveCommentsAsync(
        string path,
        string? sheetName = null,
        CancellationToken cancellationToken = default)
    {
        return ExcelImporter.RetrieveCommentsAsync(path, sheetName, cancellationToken);
    }

    [CreateSyncVersion]
    public static Task<CommentResultSet> RetrieveCommentsAsync(
        Stream stream,
        string? sheetName = null,
        bool leaveOpen = false,
        CancellationToken cancellationToken = default)
    {
        return ExcelImporter.RetrieveCommentsAsync(stream, sheetName, leaveOpen, cancellationToken);
    }

    [CreateSyncVersion]
    public static IAsyncEnumerable<ExcelCell> QueryCellsWithMetadataAsync(
        string path,
        string? sheetName = null,
        CancellationToken cancellationToken = default)
    {
        return ExcelImporter.QueryCellsWithMetadataAsync(path, sheetName, cancellationToken);
    }

    [CreateSyncVersion]
    public static IAsyncEnumerable<ExcelCell> QueryCellsWithMetadataAsync(
        Stream stream,
        string? sheetName = null,
        bool leaveOpen = false,
        CancellationToken cancellationToken = default)
    {
        return ExcelImporter.QueryCellsWithMetadataAsync(stream, sheetName, leaveOpen, cancellationToken);
    }

    [CreateSyncVersion]
    public static IAsyncEnumerable<dynamic> QueryTableAsync(
        string path,
        string? sheetName = null,
        string tableName = "Table1",
        CancellationToken cancellationToken = default)
    {
        return ExcelImporter.QueryTableAsync(path, sheetName, tableName, cancellationToken);
    }

    [CreateSyncVersion]
    public static IAsyncEnumerable<dynamic> QueryTableAsync(
        Stream stream,
        string? sheetName = null,
        string tableName = "Table1",
        bool leaveOpen = false,
        CancellationToken cancellationToken = default)
    {
        return ExcelImporter.QueryTableAsync(stream, sheetName, tableName, leaveOpen, cancellationToken);
    }

    [CreateSyncVersion]
    public static IAsyncEnumerable<T> QueryTableAsync<T>(
        string path,
        string? sheetName = null,
        string tableName = "Table1",
        CancellationToken cancellationToken = default) where T : class, new()
    {
        return ExcelImporter.QueryTableAsync<T>(path, sheetName, tableName, cancellationToken);
    }

    [CreateSyncVersion]
    public static IAsyncEnumerable<T> QueryTableAsync<T>(
        Stream stream,
        string? sheetName = null,
        string tableName = "Table1",
        bool leaveOpen = false,
        CancellationToken cancellationToken = default) where T : class, new()
    {
        return ExcelImporter.QueryTableAsync<T>(stream, sheetName, tableName, leaveOpen, cancellationToken);
    }

    #region QueryRange

    /// <summary>
    /// Extract the given range。 Only uppercase letters are effective。
    /// e.g.
    ///     MiniExcel.QueryRange(path, startCell: "A2", endCell: "C3")
    ///     A2 represents the second row of column A, C3 represents the third row of column C
    ///     If you don't want to restrict rows, just don't include numbers
    /// </summary>
    [CreateSyncVersion]
    public static IAsyncEnumerable<dynamic> QueryRangeAsync(string path, bool useHeaderRow = false, string? sheetName = null, ExcelType excelType = ExcelType.UNKNOWN, string startCell = "A1", string endCell = "", IConfiguration? configuration = null, CancellationToken cancellationToken = default)
    {
        var type = path.GetExcelType(excelType);
        return type switch
        {
            ExcelType.XLSX => ExcelImporter.QueryRangeAsync(path, useHeaderRow, sheetName, startCell, endCell, configuration as NewOpenXmlConfiguration, cancellationToken),
            ExcelType.CSV => throw new NotSupportedException("QueryRange is not supported for csv"),
            _ => throw new InvalidDataException($"Type {type} is not a valid Excel type")
        };
    }

    [CreateSyncVersion]
    public static IAsyncEnumerable<dynamic> QueryRangeAsync(this Stream stream, bool useHeaderRow = false, string? sheetName = null, ExcelType excelType = ExcelType.UNKNOWN, string startCell = "A1", string endCell = "", IConfiguration? configuration = null, CancellationToken cancellationToken = default)
    {
        var type = stream.GetExcelType(excelType);
        return type switch
        {
            ExcelType.XLSX => ExcelImporter.QueryRangeAsync(stream, useHeaderRow, sheetName, startCell, endCell, configuration as NewOpenXmlConfiguration, leaveOpen: true, cancellationToken),
            ExcelType.CSV => CsvImporter.QueryAsync(stream, useHeaderRow, configuration as NewCsvConfiguration, leaveOpen: true, cancellationToken),
            _ => throw new InvalidDataException($"Type {type} is not a valid Excel type")
        };
    }

    [CreateSyncVersion]
    public static IAsyncEnumerable<dynamic> QueryRangeAsync(string path, bool useHeaderRow = false, string? sheetName = null, ExcelType excelType = ExcelType.UNKNOWN, int startRowIndex = 1, int startColumnIndex = 1, int? endRowIndex = null, int? endColumnIndex = null, IConfiguration? configuration = null, CancellationToken cancellationToken = default)
    {
        var type = path.GetExcelType(excelType);
        return type switch
        {
            ExcelType.XLSX => ExcelImporter.QueryRangeAsync(path, useHeaderRow, sheetName, startRowIndex, startColumnIndex, endRowIndex, endColumnIndex, configuration as NewOpenXmlConfiguration, cancellationToken),
            ExcelType.CSV => throw new NotSupportedException("QueryRange is not supported for csv"),
            _ => throw new InvalidDataException($"Type {type} is not a valid Excel type")
        };
    }
    
    [CreateSyncVersion]
    public static IAsyncEnumerable<dynamic> QueryRangeAsync(this Stream stream, bool useHeaderRow = false, string? sheetName = null, ExcelType excelType = ExcelType.UNKNOWN, int startRowIndex = 1, int startColumnIndex = 1, int? endRowIndex = null, int? endColumnIndex = null, IConfiguration? configuration = null, CancellationToken cancellationToken = default)
    {
        var type = stream.GetExcelType(excelType);
        return type switch
        {
            ExcelType.XLSX => ExcelImporter.QueryRangeAsync(stream, useHeaderRow, sheetName, startRowIndex, startColumnIndex, endRowIndex, endColumnIndex, configuration as NewOpenXmlConfiguration, leaveOpen: true, cancellationToken),
            ExcelType.CSV => throw new NotSupportedException("QueryRange is not supported for csv"),
            _ => throw new InvalidDataException($"Type {type} is not a valid Excel type")
        };
    }

    #endregion QueryRange

    [CreateSyncVersion]
    public static async Task SaveAsByTemplateAsync(string path, string templatePath, object value, IConfiguration? configuration = null, CancellationToken cancellationToken = default) 
        => await ExcelTemplater.FillTemplateAsync(path, templatePath, value, true, configuration as NewOpenXmlConfiguration, cancellationToken).ConfigureAwait(false);

    [CreateSyncVersion]
    public static async Task SaveAsByTemplateAsync(string path, byte[] templateBytes, object value, IConfiguration? configuration = null)
        => await ExcelTemplater.FillTemplateAsync(path, templateBytes, value, true, configuration as NewOpenXmlConfiguration).ConfigureAwait(false);
    
    [CreateSyncVersion]
    public static async Task SaveAsByTemplateAsync(this Stream stream, string templatePath, object value, IConfiguration? configuration = null)
        => await ExcelTemplater.FillTemplateAsync(stream, templatePath, value, configuration as NewOpenXmlConfiguration).ConfigureAwait(false);

    [CreateSyncVersion]
    public static async Task SaveAsByTemplateAsync(this Stream stream, byte[] templateBytes, object value, IConfiguration? configuration = null)
        => await ExcelTemplater.FillTemplateAsync(stream, templateBytes, value, configuration as NewOpenXmlConfiguration).ConfigureAwait(false);
    
    [CreateSyncVersion]
    public static async Task SaveAsByTemplateAsync(string path, Stream templateStream, object value, IConfiguration? configuration = null)
        => await ExcelTemplater.FillTemplateAsync(path, templateStream, value, true, configuration as NewOpenXmlConfiguration).ConfigureAwait(false);

    [CreateSyncVersion]
    public static async Task SaveAsByTemplateAsync(this Stream stream, Stream templateStream, object value, IConfiguration? configuration = null)
        => await ExcelTemplater.FillTemplateAsync(stream, templateStream, value, configuration as NewOpenXmlConfiguration).ConfigureAwait(false);

    public static OpenXmlEditingPipeline StartEditingPipeline(string path)
    {
        return ExcelEditor.StartEditingPipeline(path);
    }

    public static OpenXmlEditingPipeline StartEditingPipeline(Stream stream, bool leaveOpen = false)
    {
        return ExcelEditor.StartEditingPipeline(stream, leaveOpen);
    }

    [CreateSyncVersion]
    public static async Task AlterSheetInfoAsync(
        string path,
        string sheetName,
        string? newSheetName = null,
        int? newSheetIndex = null,
        SheetState? newSheetState = null,
        CancellationToken cancellationToken = default)
    {
        await ExcelEditor.AlterSheetInfoAsync(
            path,
            sheetName,
            newSheetName,
            newSheetIndex,
            newSheetState,
            cancellationToken).ConfigureAwait(false);
    }

    [CreateSyncVersion]
    public static async Task AlterSheetInfoAsync(
        Stream stream,
        string sheetName,
        string? newSheetName = null,
        int? newSheetIndex = null,
        SheetState? newSheetState = null,
        CancellationToken cancellationToken = default)
    {
        await ExcelEditor.AlterSheetInfoAsync(
            stream,
            sheetName,
            newSheetName,
            newSheetIndex,
            newSheetState,
            cancellationToken).ConfigureAwait(false);
    }

    #region MergeCells

    [CreateSyncVersion]
    public static async Task MergeSameCellsAsync(string mergedFilePath, string path, ExcelType excelType = ExcelType.XLSX, IConfiguration? configuration = null, CancellationToken cancellationToken = default)
    {
        if (excelType != ExcelType.XLSX) 
            throw new NotSupportedException("MergeSameCells is only supported for Xlsx files");

        await ExcelTemplater.MergeSameCellsAsync(mergedFilePath, path, configuration as NewOpenXmlConfiguration, cancellationToken).ConfigureAwait(false);
    }

    [CreateSyncVersion]
    public static async Task MergeSameCellsAsync(this Stream stream, string path, ExcelType excelType = ExcelType.XLSX, IConfiguration? configuration = null, CancellationToken cancellationToken = default)
    {
        if (excelType != ExcelType.XLSX) 
            throw new NotSupportedException("MergeSameCells is only supported for Xlsx files");

        await ExcelTemplater.MergeSameCellsAsync(stream, path, configuration as NewOpenXmlConfiguration, cancellationToken).ConfigureAwait(false);
    }

    [CreateSyncVersion]
    public static async Task MergeSameCellsAsync(this Stream stream, byte[] filePath, ExcelType excelType = ExcelType.XLSX, IConfiguration? configuration = null, CancellationToken cancellationToken = default)
    {
        if (excelType != ExcelType.XLSX) 
            throw new NotSupportedException("MergeSameCells is only supported for Xlsx files");

        await ExcelTemplater.MergeSameCellsAsync(stream, filePath, configuration as NewOpenXmlConfiguration, cancellationToken).ConfigureAwait(false);
    }

    #endregion

    [CreateSyncVersion]
    [Obsolete("The use of QueryAsDataTable is not recommended, because it'll load all data into memory.")]
    public static async Task<DataTable> QueryAsDataTableAsync(string path, bool useHeaderRow = true, string? sheetName = null, ExcelType excelType = ExcelType.UNKNOWN, string startCell = "A1", IConfiguration? configuration = null, CancellationToken cancellationToken = default)
    {
        var type = path.GetExcelType(excelType);
        return type switch
        {
            ExcelType.XLSX => await ExcelImporter.QueryAsDataTableAsync(path, useHeaderRow, sheetName, startCell, configuration as NewOpenXmlConfiguration, cancellationToken).ConfigureAwait(false),
            ExcelType.CSV => await CsvImporter.QueryAsDataTableAsync(path, useHeaderRow, configuration as NewCsvConfiguration, cancellationToken).ConfigureAwait(false),
            _ => throw new InvalidDataException($"Type {type} is not a valid Excel type")
        };
    }

    [CreateSyncVersion]
    [Obsolete("The use of QueryAsDataTable is not recommended, because it'll load all data into memory.")]
    public static async Task<DataTable> QueryAsDataTableAsync(this Stream stream, bool useHeaderRow = true, string? sheetName = null, ExcelType excelType = ExcelType.UNKNOWN, string startCell = "A1", IConfiguration? configuration = null, CancellationToken cancellationToken = default)
    {
        var type = stream.GetExcelType(excelType);
        return type switch
        {
            ExcelType.XLSX => await ExcelImporter.QueryAsDataTableAsync(stream, useHeaderRow, sheetName, startCell, configuration as NewOpenXmlConfiguration, leaveOpen: true, cancellationToken).ConfigureAwait(false),
            ExcelType.CSV => await CsvImporter.QueryAsDataTableAsync(stream, useHeaderRow, configuration as NewCsvConfiguration, leaveOpen: true, cancellationToken).ConfigureAwait(false),
            _ => throw new InvalidDataException($"Excel type {type} is not a valid Excel type")
        };
    }

    [CreateSyncVersion]
    public static async Task<List<string>> GetSheetNamesAsync(string path, NewOpenXmlConfiguration? config = null, CancellationToken cancellationToken = default)
        => await ExcelImporter.GetSheetNamesAsync(path, cancellationToken).ConfigureAwait(false);
    
    [CreateSyncVersion]
    public static async Task<List<string>> GetSheetNamesAsync(this Stream stream, NewOpenXmlConfiguration? config = null, CancellationToken cancellationToken = default)
        => await ExcelImporter.GetSheetNamesAsync(stream, true, cancellationToken).ConfigureAwait(false);

    [CreateSyncVersion]
    public static async Task<List<SheetInfo>> GetSheetInformationsAsync(string path, NewOpenXmlConfiguration? config = null, CancellationToken cancellationToken = default)
        => await ExcelImporter.GetSheetInformationsAsync(path, cancellationToken).ConfigureAwait(false);
    
    [CreateSyncVersion]
    public static async Task<List<SheetInfo>> GetSheetInformationsAsync(this Stream stream, NewOpenXmlConfiguration? config = null, CancellationToken cancellationToken = default)
        => await ExcelImporter.GetSheetInformationsAsync(stream, true, cancellationToken).ConfigureAwait(false);

    [CreateSyncVersion]
    public static async Task<ICollection<string>> GetColumnsAsync(string path, bool useHeaderRow = false, string? sheetName = null, ExcelType excelType = ExcelType.UNKNOWN, string startCell = "A1", IConfiguration? configuration = null, CancellationToken cancellationToken = default)
    {
        var type = path.GetExcelType(excelType);
        return type switch
        {
            ExcelType.XLSX => await ExcelImporter.GetColumnNamesAsync(path, useHeaderRow, sheetName, startCell, cancellationToken).ConfigureAwait(false),
            ExcelType.CSV => await CsvImporter.GetColumnNamesAsync(path, useHeaderRow, configuration as NewCsvConfiguration, cancellationToken).ConfigureAwait(false),
            _ => throw new InvalidDataException($"Excel type {type} is not a valid Excel type")
        };
    }

    [CreateSyncVersion]
    public static async Task<ICollection<string>> GetColumnsAsync(this Stream stream, bool useHeaderRow = false, string? sheetName = null, ExcelType excelType = ExcelType.UNKNOWN, string startCell = "A1", IConfiguration? configuration = null, CancellationToken cancellationToken = default)
    {
        var type = stream.GetExcelType(excelType);
        return type switch
        {
            ExcelType.XLSX => await ExcelImporter.GetColumnNamesAsync(stream, useHeaderRow, sheetName, startCell, leaveOpen: true, cancellationToken).ConfigureAwait(false),
            ExcelType.CSV => await CsvImporter.GetColumnNamesAsync(stream, useHeaderRow, configuration as NewCsvConfiguration, leaveOpen: true, cancellationToken).ConfigureAwait(false),
            _ => throw new InvalidDataException($"Excel type {type} is not a valid Excel type")
        };
    }

    [CreateSyncVersion]
    public static async Task<IList<ExcelRange>> GetSheetDimensionsAsync(string path, CancellationToken cancellationToken = default) 
        => await ExcelImporter.GetSheetDimensionsAsync(path, cancellationToken).ConfigureAwait(false);
    
    [CreateSyncVersion]
    public static async Task<IList<ExcelRange>> GetSheetDimensionsAsync(this Stream stream, CancellationToken cancellationToken = default) 
        => await ExcelImporter.GetSheetDimensionsAsync(stream, true, cancellationToken).ConfigureAwait(false);

    [CreateSyncVersion]
    public static async Task ConvertCsvToXlsxAsync(string csv, string xlsx, CancellationToken cancellationToken = default)
        => await MiniExcelConverter.ConvertCsvToXlsxAsync(csv, xlsx, cancellationToken: cancellationToken).ConfigureAwait(false);
    
    [CreateSyncVersion]
    public static async Task ConvertCsvToXlsxAsync(Stream csv, Stream xlsx, CancellationToken cancellationToken = default)
        => await MiniExcelConverter.ConvertCsvToXlsxAsync(csv, xlsx, cancellationToken: cancellationToken).ConfigureAwait(false);

    [CreateSyncVersion]
    public static async Task ConvertXlsxToCsvAsync(string xlsx, string csv, CancellationToken cancellationToken = default)
        => await MiniExcelConverter.ConvertXlsxToCsvAsync(xlsx, csv, cancellationToken: cancellationToken).ConfigureAwait(false);
    
    [CreateSyncVersion]
    public static async Task ConvertXlsxToCsvAsync(Stream xlsx, Stream csv, CancellationToken cancellationToken = default)
        => await MiniExcelConverter.ConvertXlsxToCsvAsync(xlsx, csv, cancellationToken: cancellationToken).ConfigureAwait(false);
}
