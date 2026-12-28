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
using Zomp.SyncMethodGenerator;

using ExcelRange = Apache.Luovell.OpenXml.Models.ExcelRange;
using ExcelType = Apache.Luovell.ExcelType;
using IConfiguration = Apache.Luovell.IConfiguration;
using MiniExcelDataReader = Apache.Luovell.Core.MiniExcelDataReaderBase;
using MiniExcelPicture = Apache.Luovell.OpenXml.Picture.MiniExcelPicture;
using NewOpenXmlConfiguration = Apache.Luovell.OpenXml.OpenXmlConfiguration;
using SheetInfo = Apache.Luovell.OpenXml.Models.SheetInfo;

namespace MiniExcelLibs;

[Obsolete("This compatibility API will be removed in a future release. Use Apache.Luovell.MiniExcel instead.")]
public static partial class MiniExcel
{
    [CreateSyncVersion]
    public static async Task AddPictureAsync(string path, CancellationToken cancellationToken = default, params MiniExcelPicture[] images)
    {
        await Apache.Luovell.MiniExcel.AddPictureAsync(path, cancellationToken, images).ConfigureAwait(false);
    }

    [CreateSyncVersion]
    public static async Task AddPictureAsync(Stream excelStream, CancellationToken cancellationToken = default, params MiniExcelPicture[] images)
    {
        await Apache.Luovell.MiniExcel.AddPictureAsync(excelStream, cancellationToken, images).ConfigureAwait(false);
    }

    public static MiniExcelDataReader GetReader(string path, bool useHeaderRow = false, string? sheetName = null, ExcelType excelType = ExcelType.UNKNOWN, string startCell = "A1", IConfiguration? configuration = null)
    {
        return Apache.Luovell.MiniExcel.GetReader(path, useHeaderRow, sheetName, excelType, startCell, configuration);
    }

    public static MiniExcelDataReader GetReader(this Stream stream, bool useHeaderRow = false, string? sheetName = null, ExcelType excelType = ExcelType.UNKNOWN, string startCell = "A1", IConfiguration? configuration = null)
    {
        return Apache.Luovell.MiniExcel.GetReader(stream, useHeaderRow, sheetName, excelType, startCell, configuration);
    }

    [CreateSyncVersion]
    public static async Task<int> InsertAsync(string path, object value, string sheetName = "Sheet1", ExcelType excelType = ExcelType.UNKNOWN,
        IConfiguration? configuration = null, bool printHeader = true, bool overwriteSheet = false,
        IProgress<int>? progress = null, CancellationToken cancellationToken = default)
    {
        return await Apache.Luovell.MiniExcel.InsertAsync(path, value, sheetName, excelType, configuration, printHeader, overwriteSheet, progress, cancellationToken).ConfigureAwait(false);
    }

    [CreateSyncVersion]
    public static async Task<int> InsertAsync(this Stream stream, object value, string sheetName = "Sheet1", ExcelType excelType = ExcelType.XLSX,
        IConfiguration? configuration = null, bool printHeader = true, bool overwriteSheet = false,
        IProgress<int>? progress = null, CancellationToken cancellationToken = default)
    {
        return await Apache.Luovell.MiniExcel.InsertAsync(stream, value, sheetName, excelType, configuration, printHeader, overwriteSheet, progress, cancellationToken).ConfigureAwait(false);
    }

    [CreateSyncVersion]
    public static async Task<int[]> SaveAsAsync(string path, object value, bool printHeader = true,
        string sheetName = "Sheet1", ExcelType excelType = ExcelType.UNKNOWN, IConfiguration? configuration = null,
        bool overwriteFile = false, IProgress<int>? progress = null, CancellationToken cancellationToken = default)
    {
        return await Apache.Luovell.MiniExcel.SaveAsAsync(path, value, printHeader, sheetName, excelType, configuration, overwriteFile, progress, cancellationToken).ConfigureAwait(false);
    }

    [CreateSyncVersion]
    public static async Task<int[]> SaveAsAsync(this Stream stream, object value, bool printHeader = true,
        string sheetName = "Sheet1", ExcelType excelType = ExcelType.XLSX, IConfiguration? configuration = null,
        IProgress<int>? progress = null, CancellationToken cancellationToken = default)
    {
        return await Apache.Luovell.MiniExcel.SaveAsAsync(stream, value, printHeader, sheetName, excelType, configuration, progress, cancellationToken).ConfigureAwait(false);
    }

    [CreateSyncVersion]
    public static IAsyncEnumerable<T> QueryAsync<T>(string path, string? sheetName = null, ExcelType excelType = ExcelType.UNKNOWN, string startCell = "A1", IConfiguration? configuration = null, bool hasHeader = true, CancellationToken cancellationToken = default) where T : class, new()
    {
        return Apache.Luovell.MiniExcel.QueryAsync<T>(path, sheetName, excelType, startCell, configuration, hasHeader, cancellationToken);
    }

    [CreateSyncVersion]
    public static IAsyncEnumerable<T> QueryAsync<T>(this Stream stream, string? sheetName = null, ExcelType excelType = ExcelType.UNKNOWN, string startCell = "A1", IConfiguration? configuration = null, bool hasHeader = true, CancellationToken cancellationToken = default) where T : class, new()
    {
        return Apache.Luovell.MiniExcel.QueryAsync<T>(stream, sheetName, excelType, startCell, configuration, hasHeader, cancellationToken);
    }

    [CreateSyncVersion]
    public static IAsyncEnumerable<dynamic> QueryAsync(string path, bool useHeaderRow = false, string? sheetName = null, ExcelType excelType = ExcelType.UNKNOWN, string startCell = "A1", IConfiguration? configuration = null, CancellationToken cancellationToken = default)
    {
        return Apache.Luovell.MiniExcel.QueryAsync(path, useHeaderRow, sheetName, excelType, startCell, configuration, cancellationToken);
    }

    [CreateSyncVersion]
    public static IAsyncEnumerable<dynamic> QueryAsync(this Stream stream, bool useHeaderRow = false, string? sheetName = null, ExcelType excelType = ExcelType.UNKNOWN, string startCell = "A1", IConfiguration? configuration = null, CancellationToken cancellationToken = default)
    {
        return Apache.Luovell.MiniExcel.QueryAsync(stream, useHeaderRow, sheetName, excelType, startCell, configuration, cancellationToken);
    }

    [CreateSyncVersion]
    public static IAsyncEnumerable<dynamic> QueryRangeAsync(string path, bool useHeaderRow = false, string? sheetName = null, ExcelType excelType = ExcelType.UNKNOWN, string startCell = "A1", string endCell = "", IConfiguration? configuration = null, CancellationToken cancellationToken = default)
    {
        return Apache.Luovell.MiniExcel.QueryRangeAsync(path, useHeaderRow, sheetName, excelType, startCell, endCell, configuration, cancellationToken);
    }

    [CreateSyncVersion]
    public static IAsyncEnumerable<dynamic> QueryRangeAsync(this Stream stream, bool useHeaderRow = false, string? sheetName = null, ExcelType excelType = ExcelType.UNKNOWN, string startCell = "A1", string endCell = "", IConfiguration? configuration = null, CancellationToken cancellationToken = default)
    {
        return Apache.Luovell.MiniExcel.QueryRangeAsync(stream, useHeaderRow, sheetName, excelType, startCell, endCell, configuration, cancellationToken);
    }

    [CreateSyncVersion]
    public static IAsyncEnumerable<dynamic> QueryRangeAsync(string path, bool useHeaderRow = false, string? sheetName = null, ExcelType excelType = ExcelType.UNKNOWN, int startRowIndex = 1, int startColumnIndex = 1, int? endRowIndex = null, int? endColumnIndex = null, IConfiguration? configuration = null, CancellationToken cancellationToken = default)
    {
        return Apache.Luovell.MiniExcel.QueryRangeAsync(path, useHeaderRow, sheetName, excelType, startRowIndex, startColumnIndex, endRowIndex, endColumnIndex, configuration, cancellationToken);
    }

    [CreateSyncVersion]
    public static IAsyncEnumerable<dynamic> QueryRangeAsync(this Stream stream, bool useHeaderRow = false, string? sheetName = null, ExcelType excelType = ExcelType.UNKNOWN, int startRowIndex = 1, int startColumnIndex = 1, int? endRowIndex = null, int? endColumnIndex = null, IConfiguration? configuration = null, CancellationToken cancellationToken = default)
    {
        return Apache.Luovell.MiniExcel.QueryRangeAsync(stream, useHeaderRow, sheetName, excelType, startRowIndex, startColumnIndex, endRowIndex, endColumnIndex, configuration, cancellationToken);
    }

    [CreateSyncVersion]
    public static async Task SaveAsByTemplateAsync(string path, string templatePath, object value, IConfiguration? configuration = null, CancellationToken cancellationToken = default)
    {
        await Apache.Luovell.MiniExcel.SaveAsByTemplateAsync(path, templatePath, value, configuration, cancellationToken).ConfigureAwait(false);
    }

    [CreateSyncVersion]
    public static async Task SaveAsByTemplateAsync(string path, byte[] templateBytes, object value, IConfiguration? configuration = null)
    {
        await Apache.Luovell.MiniExcel.SaveAsByTemplateAsync(path, templateBytes, value, configuration).ConfigureAwait(false);
    }

    [CreateSyncVersion]
    public static async Task SaveAsByTemplateAsync(this Stream stream, string templatePath, object value, IConfiguration? configuration = null)
    {
        await Apache.Luovell.MiniExcel.SaveAsByTemplateAsync(stream, templatePath, value, configuration).ConfigureAwait(false);
    }

    [CreateSyncVersion]
    public static async Task SaveAsByTemplateAsync(this Stream stream, byte[] templateBytes, object value, IConfiguration? configuration = null)
    {
        await Apache.Luovell.MiniExcel.SaveAsByTemplateAsync(stream, templateBytes, value, configuration).ConfigureAwait(false);
    }

    [CreateSyncVersion]
    public static async Task SaveAsByTemplateAsync(string path, Stream templateStream, object value, IConfiguration? configuration = null)
    {
        await Apache.Luovell.MiniExcel.SaveAsByTemplateAsync(path, templateStream, value, configuration).ConfigureAwait(false);
    }

    [CreateSyncVersion]
    public static async Task SaveAsByTemplateAsync(this Stream stream, Stream templateStream, object value, IConfiguration? configuration = null)
    {
        await Apache.Luovell.MiniExcel.SaveAsByTemplateAsync(stream, templateStream, value, configuration).ConfigureAwait(false);
    }

    [CreateSyncVersion]
    public static async Task MergeSameCellsAsync(string mergedFilePath, string path, ExcelType excelType = ExcelType.XLSX, IConfiguration? configuration = null, CancellationToken cancellationToken = default)
    {
        await Apache.Luovell.MiniExcel.MergeSameCellsAsync(mergedFilePath, path, excelType, configuration, cancellationToken).ConfigureAwait(false);
    }

    [CreateSyncVersion]
    public static async Task MergeSameCellsAsync(this Stream stream, string path, ExcelType excelType = ExcelType.XLSX, IConfiguration? configuration = null, CancellationToken cancellationToken = default)
    {
        await Apache.Luovell.MiniExcel.MergeSameCellsAsync(stream, path, excelType, configuration, cancellationToken).ConfigureAwait(false);
    }

    [CreateSyncVersion]
    public static async Task MergeSameCellsAsync(this Stream stream, byte[] filePath, ExcelType excelType = ExcelType.XLSX, IConfiguration? configuration = null, CancellationToken cancellationToken = default)
    {
        await Apache.Luovell.MiniExcel.MergeSameCellsAsync(stream, filePath, excelType, configuration, cancellationToken).ConfigureAwait(false);
    }

    [CreateSyncVersion]
    [Obsolete("The use of QueryAsDataTable is not recommended, because it'll load all data into memory.")]
    public static async Task<DataTable> QueryAsDataTableAsync(string path, bool useHeaderRow = true, string? sheetName = null, ExcelType excelType = ExcelType.UNKNOWN, string startCell = "A1", IConfiguration? configuration = null, CancellationToken cancellationToken = default)
    {
        return await Apache.Luovell.MiniExcel.QueryAsDataTableAsync(path, useHeaderRow, sheetName, excelType, startCell, configuration, cancellationToken).ConfigureAwait(false);
    }

    [CreateSyncVersion]
    [Obsolete("The use of QueryAsDataTable is not recommended, because it'll load all data into memory.")]
    public static async Task<DataTable> QueryAsDataTableAsync(this Stream stream, bool useHeaderRow = true, string? sheetName = null, ExcelType excelType = ExcelType.UNKNOWN, string startCell = "A1", IConfiguration? configuration = null, CancellationToken cancellationToken = default)
    {
        return await Apache.Luovell.MiniExcel.QueryAsDataTableAsync(stream, useHeaderRow, sheetName, excelType, startCell, configuration, cancellationToken).ConfigureAwait(false);
    }

    [CreateSyncVersion]
    public static async Task<List<string>> GetSheetNamesAsync(string path, NewOpenXmlConfiguration? config = null, CancellationToken cancellationToken = default)
    {
        return await Apache.Luovell.MiniExcel.GetSheetNamesAsync(path, config, cancellationToken).ConfigureAwait(false);
    }

    [CreateSyncVersion]
    public static async Task<List<string>> GetSheetNamesAsync(this Stream stream, NewOpenXmlConfiguration? config = null, CancellationToken cancellationToken = default)
    {
        return await Apache.Luovell.MiniExcel.GetSheetNamesAsync(stream, config, cancellationToken).ConfigureAwait(false);
    }

    [CreateSyncVersion]
    public static async Task<List<SheetInfo>> GetSheetInformationsAsync(string path, NewOpenXmlConfiguration? config = null, CancellationToken cancellationToken = default)
    {
        return await Apache.Luovell.MiniExcel.GetSheetInformationsAsync(path, config, cancellationToken).ConfigureAwait(false);
    }

    [CreateSyncVersion]
    public static async Task<List<SheetInfo>> GetSheetInformationsAsync(this Stream stream, NewOpenXmlConfiguration? config = null, CancellationToken cancellationToken = default)
    {
        return await Apache.Luovell.MiniExcel.GetSheetInformationsAsync(stream, config, cancellationToken).ConfigureAwait(false);
    }

    [CreateSyncVersion]
    public static async Task<ICollection<string>> GetColumnsAsync(string path, bool useHeaderRow = false, string? sheetName = null, ExcelType excelType = ExcelType.UNKNOWN, string startCell = "A1", IConfiguration? configuration = null, CancellationToken cancellationToken = default)
    {
        return await Apache.Luovell.MiniExcel.GetColumnsAsync(path, useHeaderRow, sheetName, excelType, startCell, configuration, cancellationToken).ConfigureAwait(false);
    }

    [CreateSyncVersion]
    public static async Task<ICollection<string>> GetColumnsAsync(this Stream stream, bool useHeaderRow = false, string? sheetName = null, ExcelType excelType = ExcelType.UNKNOWN, string startCell = "A1", IConfiguration? configuration = null, CancellationToken cancellationToken = default)
    {
        return await Apache.Luovell.MiniExcel.GetColumnsAsync(stream, useHeaderRow, sheetName, excelType, startCell, configuration, cancellationToken).ConfigureAwait(false);
    }

    [CreateSyncVersion]
    public static async Task<IList<ExcelRange>> GetSheetDimensionsAsync(string path, CancellationToken cancellationToken = default)
    {
        return await Apache.Luovell.MiniExcel.GetSheetDimensionsAsync(path, cancellationToken).ConfigureAwait(false);
    }

    [CreateSyncVersion]
    public static async Task<IList<ExcelRange>> GetSheetDimensionsAsync(this Stream stream, CancellationToken cancellationToken = default)
    {
        return await Apache.Luovell.MiniExcel.GetSheetDimensionsAsync(stream, cancellationToken).ConfigureAwait(false);
    }

    [CreateSyncVersion]
    public static async Task ConvertCsvToXlsxAsync(string csv, string xlsx, CancellationToken cancellationToken = default)
    {
        await Apache.Luovell.MiniExcel.ConvertCsvToXlsxAsync(csv, xlsx, cancellationToken).ConfigureAwait(false);
    }

    [CreateSyncVersion]
    public static async Task ConvertCsvToXlsxAsync(Stream csv, Stream xlsx, CancellationToken cancellationToken = default)
    {
        await Apache.Luovell.MiniExcel.ConvertCsvToXlsxAsync(csv, xlsx, cancellationToken).ConfigureAwait(false);
    }

    [CreateSyncVersion]
    public static async Task ConvertXlsxToCsvAsync(string xlsx, string csv, CancellationToken cancellationToken = default)
    {
        await Apache.Luovell.MiniExcel.ConvertXlsxToCsvAsync(xlsx, csv, cancellationToken).ConfigureAwait(false);
    }

    [CreateSyncVersion]
    public static async Task ConvertXlsxToCsvAsync(Stream xlsx, Stream csv, CancellationToken cancellationToken = default)
    {
        await Apache.Luovell.MiniExcel.ConvertXlsxToCsvAsync(xlsx, csv, cancellationToken).ConfigureAwait(false);
    }
}
