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
using System.IO.Compression;
using Apache.Luovell.OpenXml;
using Apache.Luovell.OpenXml.Editor;
using Apache.Luovell.OpenXml.FluentMapping;
using Apache.Luovell.OpenXml.Models;
using Apache.Luovell.OpenXml.Picture;
using MiniExcelDataReader = Apache.Luovell.Core.MiniExcelDataReaderBase;

namespace Apache.Luovell;

/// <summary>
/// Provides an instance-based entry point for Luovell spreadsheet operations.
/// </summary>
public sealed class Luovell
{
    private static readonly string[] WordMainContentTypes =
    [
        "application/vnd.openxmlformats-officedocument.wordprocessingml.document.main+xml",
        "application/vnd.openxmlformats-officedocument.wordprocessingml.template.main+xml",
        "application/vnd.ms-word.document.macroEnabled.main+xml",
        "application/vnd.ms-word.template.macroEnabledTemplate.main+xml"
    ];

    public IEnumerable<T> Query<T>(
        string path,
        string? sheetName = null,
        ExcelType excelType = ExcelType.UNKNOWN,
        string startCell = "A1",
        IConfiguration? configuration = null,
        bool hasHeader = true) where T : class, new()
    {
        return MiniExcel.Query<T>(path, sheetName, excelType, startCell, configuration, hasHeader);
    }

    public IEnumerable<T> Query<T>(
        Stream stream,
        string? sheetName = null,
        ExcelType excelType = ExcelType.UNKNOWN,
        string startCell = "A1",
        IConfiguration? configuration = null,
        bool hasHeader = true) where T : class, new()
    {
        return MiniExcel.Query<T>(stream, sheetName, excelType, startCell, configuration, hasHeader);
    }

    public IEnumerable<T> Query<T>(string path, MappingRegistry registry) where T : class, new()
    {
        return new MappingImporter(registry).Query<T>(path);
    }

    public IEnumerable<T> Query<T>(
        Stream stream,
        MappingRegistry registry,
        bool leaveOpen = false) where T : class, new()
    {
        return new MappingImporter(registry).Query<T>(stream, leaveOpen);
    }

    public IEnumerable<dynamic> Query(
        string path,
        bool hasHeaderRow = false,
        string? sheetName = null,
        ExcelType excelType = ExcelType.UNKNOWN,
        string startCell = "A1",
        IConfiguration? configuration = null)
    {
        return MiniExcel.Query(path, hasHeaderRow, sheetName, excelType, startCell, configuration);
    }

    public IEnumerable<dynamic> Query(
        Stream stream,
        bool hasHeaderRow = false,
        string? sheetName = null,
        ExcelType excelType = ExcelType.UNKNOWN,
        string startCell = "A1",
        IConfiguration? configuration = null)
    {
        return MiniExcel.Query(stream, hasHeaderRow, sheetName, excelType, startCell, configuration);
    }

    public IAsyncEnumerable<T> QueryAsync<T>(
        string path,
        string? sheetName = null,
        ExcelType excelType = ExcelType.UNKNOWN,
        string startCell = "A1",
        IConfiguration? configuration = null,
        bool hasHeader = true,
        CancellationToken cancellationToken = default) where T : class, new()
    {
        return MiniExcel.QueryAsync<T>(
            path,
            sheetName,
            excelType,
            startCell,
            configuration,
            hasHeader,
            cancellationToken);
    }

    public IAsyncEnumerable<T> QueryAsync<T>(
        Stream stream,
        string? sheetName = null,
        ExcelType excelType = ExcelType.UNKNOWN,
        string startCell = "A1",
        IConfiguration? configuration = null,
        bool hasHeader = true,
        CancellationToken cancellationToken = default) where T : class, new()
    {
        return MiniExcel.QueryAsync<T>(
            stream,
            sheetName,
            excelType,
            startCell,
            configuration,
            hasHeader,
            cancellationToken);
    }

    public IAsyncEnumerable<T> QueryAsync<T>(
        string path,
        MappingRegistry registry,
        CancellationToken cancellationToken = default) where T : class, new()
    {
        return new MappingImporter(registry).QueryAsync<T>(path, cancellationToken);
    }

    public IAsyncEnumerable<T> QueryAsync<T>(
        Stream stream,
        MappingRegistry registry,
        bool leaveOpen = false,
        CancellationToken cancellationToken = default) where T : class, new()
    {
        return new MappingImporter(registry).QueryAsync<T>(stream, leaveOpen, cancellationToken);
    }

    public IAsyncEnumerable<dynamic> QueryAsync(
        string path,
        bool hasHeaderRow = false,
        string? sheetName = null,
        ExcelType excelType = ExcelType.UNKNOWN,
        string startCell = "A1",
        IConfiguration? configuration = null,
        CancellationToken cancellationToken = default)
    {
        return MiniExcel.QueryAsync(
            path,
            hasHeaderRow,
            sheetName,
            excelType,
            startCell,
            configuration,
            cancellationToken);
    }

    public IAsyncEnumerable<dynamic> QueryAsync(
        Stream stream,
        bool hasHeaderRow = false,
        string? sheetName = null,
        ExcelType excelType = ExcelType.UNKNOWN,
        string startCell = "A1",
        IConfiguration? configuration = null,
        CancellationToken cancellationToken = default)
    {
        return MiniExcel.QueryAsync(
            stream,
            hasHeaderRow,
            sheetName,
            excelType,
            startCell,
            configuration,
            cancellationToken);
    }

    public IEnumerable<dynamic> QueryRange(
        string path,
        bool useHeaderRow = false,
        string? sheetName = null,
        ExcelType excelType = ExcelType.UNKNOWN,
        string startCell = "A1",
        string endCell = "",
        IConfiguration? configuration = null)
    {
        return MiniExcel.QueryRange(path, useHeaderRow, sheetName, excelType, startCell, endCell, configuration);
    }

    public IEnumerable<dynamic> QueryRange(
        Stream stream,
        bool useHeaderRow = false,
        string? sheetName = null,
        ExcelType excelType = ExcelType.UNKNOWN,
        string startCell = "A1",
        string endCell = "",
        IConfiguration? configuration = null)
    {
        return MiniExcel.QueryRange(stream, useHeaderRow, sheetName, excelType, startCell, endCell, configuration);
    }

    public IEnumerable<dynamic> QueryRange(
        string path,
        bool useHeaderRow = false,
        string? sheetName = null,
        ExcelType excelType = ExcelType.UNKNOWN,
        int startRowIndex = 1,
        int startColumnIndex = 1,
        int? endRowIndex = null,
        int? endColumnIndex = null,
        IConfiguration? configuration = null)
    {
        return MiniExcel.QueryRange(
            path,
            useHeaderRow,
            sheetName,
            excelType,
            startRowIndex,
            startColumnIndex,
            endRowIndex,
            endColumnIndex,
            configuration);
    }

    public IAsyncEnumerable<dynamic> QueryRangeAsync(
        string path,
        bool useHeaderRow = false,
        string? sheetName = null,
        ExcelType excelType = ExcelType.UNKNOWN,
        string startCell = "A1",
        string endCell = "",
        IConfiguration? configuration = null,
        CancellationToken cancellationToken = default)
    {
        return MiniExcel.QueryRangeAsync(
            path,
            useHeaderRow,
            sheetName,
            excelType,
            startCell,
            endCell,
            configuration,
            cancellationToken);
    }

    public IAsyncEnumerable<dynamic> QueryRangeAsync(
        Stream stream,
        bool useHeaderRow = false,
        string? sheetName = null,
        ExcelType excelType = ExcelType.UNKNOWN,
        string startCell = "A1",
        string endCell = "",
        IConfiguration? configuration = null,
        CancellationToken cancellationToken = default)
    {
        return MiniExcel.QueryRangeAsync(
            stream,
            useHeaderRow,
            sheetName,
            excelType,
            startCell,
            endCell,
            configuration,
            cancellationToken);
    }

    public IAsyncEnumerable<dynamic> QueryRangeAsync(
        string path,
        bool useHeaderRow = false,
        string? sheetName = null,
        ExcelType excelType = ExcelType.UNKNOWN,
        int startRowIndex = 1,
        int startColumnIndex = 1,
        int? endRowIndex = null,
        int? endColumnIndex = null,
        IConfiguration? configuration = null,
        CancellationToken cancellationToken = default)
    {
        return MiniExcel.QueryRangeAsync(
            path,
            useHeaderRow,
            sheetName,
            excelType,
            startRowIndex,
            startColumnIndex,
            endRowIndex,
            endColumnIndex,
            configuration,
            cancellationToken);
    }

    public IAsyncEnumerable<dynamic> QueryRangeAsync(
        Stream stream,
        bool useHeaderRow = false,
        string? sheetName = null,
        ExcelType excelType = ExcelType.UNKNOWN,
        int startRowIndex = 1,
        int startColumnIndex = 1,
        int? endRowIndex = null,
        int? endColumnIndex = null,
        IConfiguration? configuration = null,
        CancellationToken cancellationToken = default)
    {
        return MiniExcel.QueryRangeAsync(
            stream,
            useHeaderRow,
            sheetName,
            excelType,
            startRowIndex,
            startColumnIndex,
            endRowIndex,
            endColumnIndex,
            configuration,
            cancellationToken);
    }

    public IEnumerable<dynamic> QueryRange(
        Stream stream,
        bool useHeaderRow = false,
        string? sheetName = null,
        ExcelType excelType = ExcelType.UNKNOWN,
        int startRowIndex = 1,
        int startColumnIndex = 1,
        int? endRowIndex = null,
        int? endColumnIndex = null,
        IConfiguration? configuration = null)
    {
        return MiniExcel.QueryRange(
            stream,
            useHeaderRow,
            sheetName,
            excelType,
            startRowIndex,
            startColumnIndex,
            endRowIndex,
            endColumnIndex,
            configuration);
    }

    public IEnumerable<dynamic> QueryTable(
        string path,
        string? sheetName = null,
        string tableName = "Table1")
    {
        return MiniExcel.QueryTable(path, sheetName, tableName);
    }

    public IEnumerable<dynamic> QueryTable(
        Stream stream,
        string? sheetName = null,
        string tableName = "Table1",
        bool leaveOpen = false)
    {
        return MiniExcel.QueryTable(stream, sheetName, tableName, leaveOpen);
    }

    public IEnumerable<T> QueryTable<T>(
        string path,
        string? sheetName = null,
        string tableName = "Table1") where T : class, new()
    {
        return MiniExcel.QueryTable<T>(path, sheetName, tableName);
    }

    public IEnumerable<T> QueryTable<T>(
        Stream stream,
        string? sheetName = null,
        string tableName = "Table1",
        bool leaveOpen = false) where T : class, new()
    {
        return MiniExcel.QueryTable<T>(stream, sheetName, tableName, leaveOpen);
    }

    public IAsyncEnumerable<dynamic> QueryTableAsync(
        string path,
        string? sheetName = null,
        string tableName = "Table1",
        CancellationToken cancellationToken = default)
    {
        return MiniExcel.QueryTableAsync(path, sheetName, tableName, cancellationToken);
    }

    public IAsyncEnumerable<dynamic> QueryTableAsync(
        Stream stream,
        string? sheetName = null,
        string tableName = "Table1",
        bool leaveOpen = false,
        CancellationToken cancellationToken = default)
    {
        return MiniExcel.QueryTableAsync(stream, sheetName, tableName, leaveOpen, cancellationToken);
    }

    public IAsyncEnumerable<T> QueryTableAsync<T>(
        string path,
        string? sheetName = null,
        string tableName = "Table1",
        CancellationToken cancellationToken = default) where T : class, new()
    {
        return MiniExcel.QueryTableAsync<T>(path, sheetName, tableName, cancellationToken);
    }

    public IAsyncEnumerable<T> QueryTableAsync<T>(
        Stream stream,
        string? sheetName = null,
        string tableName = "Table1",
        bool leaveOpen = false,
        CancellationToken cancellationToken = default) where T : class, new()
    {
        return MiniExcel.QueryTableAsync<T>(
            stream,
            sheetName,
            tableName,
            leaveOpen,
            cancellationToken);
    }

    [Obsolete("The use of QueryAsDataTable is not recommended, because it'll load all data into memory.")]
    public DataTable QueryAsDataTable(
        string path,
        bool useHeaderRow = true,
        string? sheetName = null,
        ExcelType excelType = ExcelType.UNKNOWN,
        string startCell = "A1",
        IConfiguration? configuration = null)
    {
        return MiniExcel.QueryAsDataTable(path, useHeaderRow, sheetName, excelType, startCell, configuration);
    }

    [Obsolete("The use of QueryAsDataTable is not recommended, because it'll load all data into memory.")]
    public DataTable QueryAsDataTable(
        Stream stream,
        bool useHeaderRow = true,
        string? sheetName = null,
        ExcelType excelType = ExcelType.UNKNOWN,
        string startCell = "A1",
        IConfiguration? configuration = null)
    {
        return MiniExcel.QueryAsDataTable(
            stream,
            useHeaderRow,
            sheetName,
            excelType,
            startCell,
            configuration);
    }

    [Obsolete("The use of QueryAsDataTable is not recommended, because it'll load all data into memory.")]
    public Task<DataTable> QueryAsDataTableAsync(
        string path,
        bool useHeaderRow = true,
        string? sheetName = null,
        ExcelType excelType = ExcelType.UNKNOWN,
        string startCell = "A1",
        IConfiguration? configuration = null,
        CancellationToken cancellationToken = default)
    {
        return MiniExcel.QueryAsDataTableAsync(
            path,
            useHeaderRow,
            sheetName,
            excelType,
            startCell,
            configuration,
            cancellationToken);
    }

    [Obsolete("The use of QueryAsDataTable is not recommended, because it'll load all data into memory.")]
    public Task<DataTable> QueryAsDataTableAsync(
        Stream stream,
        bool useHeaderRow = true,
        string? sheetName = null,
        ExcelType excelType = ExcelType.UNKNOWN,
        string startCell = "A1",
        IConfiguration? configuration = null,
        CancellationToken cancellationToken = default)
    {
        return MiniExcel.QueryAsDataTableAsync(
            stream,
            useHeaderRow,
            sheetName,
            excelType,
            startCell,
            configuration,
            cancellationToken);
    }

    public MiniExcelDataReader GetReader(
        string path,
        bool hasHeaderRow = false,
        string? sheetName = null,
        ExcelType excelType = ExcelType.UNKNOWN,
        string startCell = "A1",
        IConfiguration? configuration = null)
    {
        return MiniExcel.GetReader(path, hasHeaderRow, sheetName, excelType, startCell, configuration);
    }

    public MiniExcelDataReader GetReader(
        Stream stream,
        bool hasHeaderRow = false,
        string? sheetName = null,
        ExcelType excelType = ExcelType.UNKNOWN,
        string startCell = "A1",
        IConfiguration? configuration = null)
    {
        return MiniExcel.GetReader(stream, hasHeaderRow, sheetName, excelType, startCell, configuration);
    }

    public Task<MiniExcelDataReader> GetReaderAsync(
        string path,
        bool hasHeaderRow = false,
        string? sheetName = null,
        ExcelType excelType = ExcelType.UNKNOWN,
        string startCell = "A1",
        IConfiguration? configuration = null,
        CancellationToken cancellationToken = default)
    {
        return MiniExcel.GetReaderAsync(
            path,
            hasHeaderRow,
            sheetName,
            excelType,
            startCell,
            configuration,
            cancellationToken);
    }

    public Task<MiniExcelDataReader> GetReaderAsync(
        Stream stream,
        bool hasHeaderRow = false,
        string? sheetName = null,
        ExcelType excelType = ExcelType.UNKNOWN,
        string startCell = "A1",
        IConfiguration? configuration = null,
        bool leaveOpen = true,
        CancellationToken cancellationToken = default)
    {
        return MiniExcel.GetReaderAsync(
            stream,
            hasHeaderRow,
            sheetName,
            excelType,
            startCell,
            configuration,
            leaveOpen,
            cancellationToken);
    }

    public int[] SaveAs(
        string path,
        object value,
        bool printHeader = true,
        string sheetName = "Sheet1",
        ExcelType excelType = ExcelType.UNKNOWN,
        IConfiguration? configuration = null,
        bool overwriteFile = false,
        IProgress<int>? progress = null)
    {
        return MiniExcel.SaveAsAsync(
            path,
            value,
            printHeader,
            sheetName,
            excelType,
            configuration,
            overwriteFile,
            progress).GetAwaiter().GetResult();
    }

    public int[] SaveAs(
        Stream stream,
        object value,
        bool printHeader = true,
        string sheetName = "Sheet1",
        ExcelType excelType = ExcelType.XLSX,
        IConfiguration? configuration = null,
        IProgress<int>? progress = null)
    {
        return MiniExcel.SaveAsAsync(
            stream,
            value,
            printHeader,
            sheetName,
            excelType,
            configuration,
            progress).GetAwaiter().GetResult();
    }

    public Task<int[]> SaveAsAsync(
        string path,
        object value,
        bool printHeader = true,
        string sheetName = "Sheet1",
        ExcelType excelType = ExcelType.UNKNOWN,
        IConfiguration? configuration = null,
        bool overwriteFile = false,
        IProgress<int>? progress = null,
        CancellationToken cancellationToken = default)
    {
        return MiniExcel.SaveAsAsync(
            path,
            value,
            printHeader,
            sheetName,
            excelType,
            configuration,
            overwriteFile,
            progress,
            cancellationToken);
    }

    public Task<int[]> SaveAsAsync(
        Stream stream,
        object value,
        bool printHeader = true,
        string sheetName = "Sheet1",
        ExcelType excelType = ExcelType.XLSX,
        IConfiguration? configuration = null,
        IProgress<int>? progress = null,
        CancellationToken cancellationToken = default)
    {
        return MiniExcel.SaveAsAsync(
            stream,
            value,
            printHeader,
            sheetName,
            excelType,
            configuration,
            progress,
            cancellationToken);
    }

    public Task SaveAsAsync<T>(
        string path,
        IEnumerable<T> values,
        MappingRegistry registry,
        bool overwriteFile = false,
        CancellationToken cancellationToken = default) where T : class
    {
        return new MappingExporter(registry).ExportAsync(path, values, overwriteFile, cancellationToken);
    }

    public Task SaveAsAsync<T>(
        Stream stream,
        IEnumerable<T> values,
        MappingRegistry registry,
        CancellationToken cancellationToken = default) where T : class
    {
        return new MappingExporter(registry).ExportAsync(stream, values, cancellationToken);
    }

    public int Insert(
        string path,
        object value,
        string sheetName = "Sheet1",
        ExcelType excelType = ExcelType.UNKNOWN,
        IConfiguration? configuration = null,
        bool printHeader = true,
        bool overwriteSheet = false,
        IProgress<int>? progress = null)
    {
        return MiniExcel.InsertAsync(
            path,
            value,
            sheetName,
            excelType,
            configuration,
            printHeader,
            overwriteSheet,
            progress).GetAwaiter().GetResult();
    }

    public int Insert(
        Stream stream,
        object value,
        string sheetName = "Sheet1",
        ExcelType excelType = ExcelType.XLSX,
        IConfiguration? configuration = null,
        bool printHeader = true,
        bool overwriteSheet = false,
        IProgress<int>? progress = null)
    {
        return MiniExcel.InsertAsync(
            stream,
            value,
            sheetName,
            excelType,
            configuration,
            printHeader,
            overwriteSheet,
            progress).GetAwaiter().GetResult();
    }

    public Task<int> InsertAsync(
        string path,
        object value,
        string sheetName = "Sheet1",
        ExcelType excelType = ExcelType.UNKNOWN,
        IConfiguration? configuration = null,
        bool printHeader = true,
        bool overwriteSheet = false,
        IProgress<int>? progress = null,
        CancellationToken cancellationToken = default)
    {
        return MiniExcel.InsertAsync(
            path,
            value,
            sheetName,
            excelType,
            configuration,
            printHeader,
            overwriteSheet,
            progress,
            cancellationToken);
    }

    public Task<int> InsertAsync(
        Stream stream,
        object value,
        string sheetName = "Sheet1",
        ExcelType excelType = ExcelType.XLSX,
        IConfiguration? configuration = null,
        bool printHeader = true,
        bool overwriteSheet = false,
        IProgress<int>? progress = null,
        CancellationToken cancellationToken = default)
    {
        return MiniExcel.InsertAsync(
            stream,
            value,
            sheetName,
            excelType,
            configuration,
            printHeader,
            overwriteSheet,
            progress,
            cancellationToken);
    }

    public void SaveAsByTemplate(
        string path,
        string templatePath,
        object value,
        IConfiguration? configuration = null)
    {
        if (IsWordDocument(path) || IsWordDocument(templatePath))
        {
            if (configuration is not null)
                throw new ArgumentException("Word templates do not support Excel configuration.", nameof(configuration));

            MiniWord.SaveAsByTemplate(path, templatePath, value);
            return;
        }

        MiniExcel.SaveAsByTemplate(path, templatePath, value, configuration);
    }

    public void SaveAsByTemplate(
        string path,
        byte[] templateBytes,
        object value,
        IConfiguration? configuration = null)
    {
        if (IsWordDocument(path))
        {
            if (configuration is not null)
                throw new ArgumentException("Word templates do not support Excel configuration.", nameof(configuration));

            MiniWord.SaveAsByTemplate(path, templateBytes, value);
            return;
        }

        MiniExcel.SaveAsByTemplate(path, templateBytes, value, configuration);
    }

    public void SaveAsByTemplate(
        Stream stream,
        string templatePath,
        object value,
        IConfiguration? configuration = null)
    {
        if (IsWordDocument(templatePath))
        {
            if (configuration is not null)
                throw new ArgumentException("Word templates do not support Excel configuration.", nameof(configuration));

            MiniWord.SaveAsByTemplate(stream, templatePath, value);
            return;
        }

        MiniExcel.SaveAsByTemplate(stream, templatePath, value, configuration);
    }

    public void SaveAsByTemplate(
        Stream stream,
        byte[] templateBytes,
        object value,
        IConfiguration? configuration = null)
    {
        if (IsWordDocument(templateBytes))
        {
            if (configuration is not null)
                throw new ArgumentException("Word templates do not support Excel configuration.", nameof(configuration));

            MiniWord.SaveAsByTemplate(stream, templateBytes, value);
            return;
        }

        MiniExcel.SaveAsByTemplate(stream, templateBytes, value, configuration);
    }

    public void SaveAsByTemplate(
        string path,
        Stream templateStream,
        object value,
        IConfiguration? configuration = null)
    {
        if (IsWordDocument(path))
        {
            if (configuration is not null)
                throw new ArgumentException("Word templates do not support Excel configuration.", nameof(configuration));

            using var output = File.Create(path);
            MiniWord.SaveAsByTemplate(output, ReadAllBytes(templateStream), value);
            return;
        }

        MiniExcel.SaveAsByTemplate(path, templateStream, value, configuration);
    }

    public void SaveAsByTemplate(
        Stream stream,
        Stream templateStream,
        object value,
        IConfiguration? configuration = null)
    {
        var templateBytes = ReadAllBytes(templateStream);
        SaveAsByTemplate(stream, templateBytes, value, configuration);
    }

    public Task SaveAsByTemplateAsync(
        string path,
        string templatePath,
        object value,
        IConfiguration? configuration = null,
        CancellationToken cancellationToken = default)
    {
        if (IsWordDocument(path) || IsWordDocument(templatePath))
        {
            if (configuration is not null)
                throw new ArgumentException("Word templates do not support Excel configuration.", nameof(configuration));

            return MiniWord.SaveAsByTemplateAsync(path, templatePath, value, cancellationToken);
        }

        return MiniExcel.SaveAsByTemplateAsync(path, templatePath, value, configuration, cancellationToken);
    }

    public Task SaveAsByTemplateAsync(
        string path,
        byte[] templateBytes,
        object value,
        IConfiguration? configuration = null,
        CancellationToken cancellationToken = default)
    {
        if (IsWordDocument(path))
        {
            if (configuration is not null)
                throw new ArgumentException("Word templates do not support Excel configuration.", nameof(configuration));

            return MiniWord.SaveAsByTemplateAsync(path, templateBytes, value, cancellationToken);
        }

        return MiniExcelV2.Templaters.GetOpenXmlTemplater().FillTemplateAsync(
            path,
            templateBytes,
            value,
            true,
            configuration as OpenXmlConfiguration,
            cancellationToken);
    }

    public Task SaveAsByTemplateAsync(
        Stream stream,
        string templatePath,
        object value,
        IConfiguration? configuration = null,
        CancellationToken cancellationToken = default)
    {
        if (IsWordDocument(templatePath))
        {
            if (configuration is not null)
                throw new ArgumentException("Word templates do not support Excel configuration.", nameof(configuration));

            return MiniWord.SaveAsByTemplateAsync(stream, templatePath, value, cancellationToken);
        }

        return MiniExcelV2.Templaters.GetOpenXmlTemplater().FillTemplateAsync(
            stream,
            templatePath,
            value,
            configuration as OpenXmlConfiguration,
            cancellationToken);
    }

    public Task SaveAsByTemplateAsync(
        Stream stream,
        byte[] templateBytes,
        object value,
        IConfiguration? configuration = null,
        CancellationToken cancellationToken = default)
    {
        if (IsWordDocument(templateBytes))
        {
            if (configuration is not null)
                throw new ArgumentException("Word templates do not support Excel configuration.", nameof(configuration));

            return MiniWord.SaveAsByTemplateAsync(stream, templateBytes, value, cancellationToken);
        }

        return MiniExcelV2.Templaters.GetOpenXmlTemplater().FillTemplateAsync(
            stream,
            templateBytes,
            value,
            configuration as OpenXmlConfiguration,
            cancellationToken);
    }

    public async Task SaveAsByTemplateAsync(
        string path,
        Stream templateStream,
        object value,
        IConfiguration? configuration = null,
        CancellationToken cancellationToken = default)
    {
        if (IsWordDocument(path))
        {
            if (configuration is not null)
                throw new ArgumentException("Word templates do not support Excel configuration.", nameof(configuration));

            var templateBytes = await ReadAllBytesAsync(templateStream, cancellationToken).ConfigureAwait(false);
            await MiniWord.SaveAsByTemplateAsync(
                path,
                templateBytes,
                value,
                cancellationToken).ConfigureAwait(false);
            return;
        }

        await MiniExcelV2.Templaters.GetOpenXmlTemplater().FillTemplateAsync(
            path,
            templateStream,
            value,
            true,
            configuration as OpenXmlConfiguration,
            cancellationToken).ConfigureAwait(false);
    }

    public async Task SaveAsByTemplateAsync(
        Stream stream,
        Stream templateStream,
        object value,
        IConfiguration? configuration = null,
        CancellationToken cancellationToken = default)
    {
        var templateBytes = await ReadAllBytesAsync(templateStream, cancellationToken).ConfigureAwait(false);
        await SaveAsByTemplateAsync(
            stream,
            templateBytes,
            value,
            configuration,
            cancellationToken).ConfigureAwait(false);
    }

    public Task SaveAsByTemplateAsync<T>(
        string outputPath,
        string templatePath,
        IEnumerable<T> values,
        MappingRegistry registry,
        CancellationToken cancellationToken = default) where T : class
    {
        return new MappingTemplater(registry).FillTemplateAsync(
            outputPath,
            templatePath,
            values,
            cancellationToken);
    }

    public Task SaveAsByTemplateAsync<T>(
        Stream outputStream,
        Stream templateStream,
        IEnumerable<T> values,
        MappingRegistry registry,
        CancellationToken cancellationToken = default) where T : class
    {
        return new MappingTemplater(registry).FillTemplateAsync(
            outputStream,
            templateStream,
            values,
            cancellationToken);
    }

    public void MergeSameCells(
        string mergedFilePath,
        string path,
        ExcelType excelType = ExcelType.XLSX,
        IConfiguration? configuration = null)
    {
        MiniExcel.MergeSameCells(mergedFilePath, path, excelType, configuration);
    }

    public void MergeSameCells(
        Stream stream,
        string path,
        ExcelType excelType = ExcelType.XLSX,
        IConfiguration? configuration = null)
    {
        MiniExcel.MergeSameCells(stream, path, excelType, configuration);
    }

    public void MergeSameCells(
        Stream stream,
        byte[] fileBytes,
        ExcelType excelType = ExcelType.XLSX,
        IConfiguration? configuration = null)
    {
        MiniExcel.MergeSameCells(stream, fileBytes, excelType, configuration);
    }

    public Task MergeSameCellsAsync(
        string mergedFilePath,
        string path,
        ExcelType excelType = ExcelType.XLSX,
        IConfiguration? configuration = null,
        CancellationToken cancellationToken = default)
    {
        return MiniExcel.MergeSameCellsAsync(
            mergedFilePath,
            path,
            excelType,
            configuration,
            cancellationToken);
    }

    public Task MergeSameCellsAsync(
        Stream stream,
        string path,
        ExcelType excelType = ExcelType.XLSX,
        IConfiguration? configuration = null,
        CancellationToken cancellationToken = default)
    {
        return MiniExcel.MergeSameCellsAsync(
            stream,
            path,
            excelType,
            configuration,
            cancellationToken);
    }

    public Task MergeSameCellsAsync(
        Stream stream,
        byte[] fileBytes,
        ExcelType excelType = ExcelType.XLSX,
        IConfiguration? configuration = null,
        CancellationToken cancellationToken = default)
    {
        return MiniExcel.MergeSameCellsAsync(
            stream,
            fileBytes,
            excelType,
            configuration,
            cancellationToken);
    }

    public void AlterSheetInfo(
        string path,
        string sheetName,
        string? newSheetName = null,
        int? newSheetIndex = null,
        SheetState? newSheetState = null)
    {
        MiniExcel.AlterSheetInfo(path, sheetName, newSheetName, newSheetIndex, newSheetState);
    }

    public void AlterSheetInfo(
        Stream stream,
        string sheetName,
        string? newSheetName = null,
        int? newSheetIndex = null,
        SheetState? newSheetState = null)
    {
        MiniExcel.AlterSheetInfo(stream, sheetName, newSheetName, newSheetIndex, newSheetState);
    }

    public Task AlterSheetInfoAsync(
        string path,
        string sheetName,
        string? newSheetName = null,
        int? newSheetIndex = null,
        SheetState? newSheetState = null,
        CancellationToken cancellationToken = default)
    {
        return MiniExcel.AlterSheetInfoAsync(
            path,
            sheetName,
            newSheetName,
            newSheetIndex,
            newSheetState,
            cancellationToken);
    }

    public Task AlterSheetInfoAsync(
        Stream stream,
        string sheetName,
        string? newSheetName = null,
        int? newSheetIndex = null,
        SheetState? newSheetState = null,
        CancellationToken cancellationToken = default)
    {
        return MiniExcel.AlterSheetInfoAsync(
            stream,
            sheetName,
            newSheetName,
            newSheetIndex,
            newSheetState,
            cancellationToken);
    }

    public List<string> GetSheetNames(string path, OpenXmlConfiguration? configuration = null)
    {
        return MiniExcel.GetSheetNames(path, configuration);
    }

    public List<string> GetSheetNames(Stream stream, OpenXmlConfiguration? configuration = null)
    {
        return MiniExcel.GetSheetNames(stream, configuration);
    }

    public Task<List<string>> GetSheetNamesAsync(
        string path,
        OpenXmlConfiguration? configuration = null,
        CancellationToken cancellationToken = default)
    {
        return MiniExcel.GetSheetNamesAsync(path, configuration, cancellationToken);
    }

    public Task<List<string>> GetSheetNamesAsync(
        Stream stream,
        OpenXmlConfiguration? configuration = null,
        CancellationToken cancellationToken = default)
    {
        return MiniExcel.GetSheetNamesAsync(stream, configuration, cancellationToken);
    }

    public List<SheetInfo> GetSheetInformations(string path, OpenXmlConfiguration? configuration = null)
    {
        return MiniExcel.GetSheetInformations(path, configuration);
    }

    public List<SheetInfo> GetSheetInformations(
        Stream stream,
        OpenXmlConfiguration? configuration = null)
    {
        return MiniExcel.GetSheetInformations(stream, configuration);
    }

    public Task<List<SheetInfo>> GetSheetInformationsAsync(
        string path,
        OpenXmlConfiguration? configuration = null,
        CancellationToken cancellationToken = default)
    {
        return MiniExcel.GetSheetInformationsAsync(path, configuration, cancellationToken);
    }

    public Task<List<SheetInfo>> GetSheetInformationsAsync(
        Stream stream,
        OpenXmlConfiguration? configuration = null,
        CancellationToken cancellationToken = default)
    {
        return MiniExcel.GetSheetInformationsAsync(stream, configuration, cancellationToken);
    }

    public IList<ExcelRange> GetSheetDimensions(string path)
    {
        return MiniExcel.GetSheetDimensions(path);
    }

    public IList<ExcelRange> GetSheetDimensions(Stream stream)
    {
        return MiniExcel.GetSheetDimensions(stream);
    }

    public Task<IList<ExcelRange>> GetSheetDimensionsAsync(
        string path,
        CancellationToken cancellationToken = default)
    {
        return MiniExcel.GetSheetDimensionsAsync(path, cancellationToken);
    }

    public Task<IList<ExcelRange>> GetSheetDimensionsAsync(
        Stream stream,
        CancellationToken cancellationToken = default)
    {
        return MiniExcel.GetSheetDimensionsAsync(stream, cancellationToken);
    }

    public ICollection<string> GetColumns(
        string path,
        bool hasHeaderRow = false,
        string? sheetName = null,
        ExcelType excelType = ExcelType.UNKNOWN,
        string startCell = "A1",
        IConfiguration? configuration = null)
    {
        return MiniExcel.GetColumns(path, hasHeaderRow, sheetName, excelType, startCell, configuration);
    }

    public ICollection<string> GetColumns(
        Stream stream,
        bool hasHeaderRow = false,
        string? sheetName = null,
        ExcelType excelType = ExcelType.UNKNOWN,
        string startCell = "A1",
        IConfiguration? configuration = null)
    {
        return MiniExcel.GetColumns(
            stream,
            hasHeaderRow,
            sheetName,
            excelType,
            startCell,
            configuration);
    }

    public Task<ICollection<string>> GetColumnsAsync(
        string path,
        bool hasHeaderRow = false,
        string? sheetName = null,
        ExcelType excelType = ExcelType.UNKNOWN,
        string startCell = "A1",
        IConfiguration? configuration = null,
        CancellationToken cancellationToken = default)
    {
        return MiniExcel.GetColumnsAsync(
            path,
            hasHeaderRow,
            sheetName,
            excelType,
            startCell,
            configuration,
            cancellationToken);
    }

    public Task<ICollection<string>> GetColumnsAsync(
        Stream stream,
        bool hasHeaderRow = false,
        string? sheetName = null,
        ExcelType excelType = ExcelType.UNKNOWN,
        string startCell = "A1",
        IConfiguration? configuration = null,
        CancellationToken cancellationToken = default)
    {
        return MiniExcel.GetColumnsAsync(
            stream,
            hasHeaderRow,
            sheetName,
            excelType,
            startCell,
            configuration,
            cancellationToken);
    }

    public CommentResultSet RetrieveComments(string path, string? sheetName = null)
    {
        return MiniExcel.RetrieveComments(path, sheetName);
    }

    public CommentResultSet RetrieveComments(
        Stream stream,
        string? sheetName = null,
        bool leaveOpen = false)
    {
        return MiniExcel.RetrieveComments(stream, sheetName, leaveOpen);
    }

    public Task<CommentResultSet> RetrieveCommentsAsync(
        string path,
        string? sheetName = null,
        CancellationToken cancellationToken = default)
    {
        return MiniExcel.RetrieveCommentsAsync(path, sheetName, cancellationToken);
    }

    public Task<CommentResultSet> RetrieveCommentsAsync(
        Stream stream,
        string? sheetName = null,
        bool leaveOpen = false,
        CancellationToken cancellationToken = default)
    {
        return MiniExcel.RetrieveCommentsAsync(
            stream,
            sheetName,
            leaveOpen,
            cancellationToken);
    }

    public IEnumerable<ExcelCell> QueryCellsWithMetadata(string path, string? sheetName = null)
    {
        return MiniExcel.QueryCellsWithMetadata(path, sheetName);
    }

    public IEnumerable<ExcelCell> QueryCellsWithMetadata(
        Stream stream,
        string? sheetName = null,
        bool leaveOpen = false)
    {
        return MiniExcel.QueryCellsWithMetadata(stream, sheetName, leaveOpen);
    }

    public IAsyncEnumerable<ExcelCell> QueryCellsWithMetadataAsync(
        string path,
        string? sheetName = null,
        CancellationToken cancellationToken = default)
    {
        return MiniExcel.QueryCellsWithMetadataAsync(path, sheetName, cancellationToken);
    }

    public IAsyncEnumerable<ExcelCell> QueryCellsWithMetadataAsync(
        Stream stream,
        string? sheetName = null,
        bool leaveOpen = false,
        CancellationToken cancellationToken = default)
    {
        return MiniExcel.QueryCellsWithMetadataAsync(
            stream,
            sheetName,
            leaveOpen,
            cancellationToken);
    }

    public OpenXmlEditingPipeline StartEditingPipeline(string path)
    {
        return MiniExcel.StartEditingPipeline(path);
    }

    public OpenXmlEditingPipeline StartEditingPipeline(Stream stream, bool leaveOpen = false)
    {
        return MiniExcel.StartEditingPipeline(stream, leaveOpen);
    }

    public void AddPicture(string path, params MiniExcelPicture[] images)
    {
        MiniExcel.AddPicture(path, images);
    }

    public void AddPicture(Stream stream, params MiniExcelPicture[] images)
    {
        MiniExcel.AddPicture(stream, images);
    }

    public Task AddPictureAsync(
        string path,
        CancellationToken cancellationToken = default,
        params MiniExcelPicture[] images)
    {
        return MiniExcel.AddPictureAsync(path, cancellationToken, images);
    }

    public Task AddPictureAsync(
        Stream stream,
        CancellationToken cancellationToken = default,
        params MiniExcelPicture[] images)
    {
        return MiniExcel.AddPictureAsync(stream, cancellationToken, images);
    }

    public int CopyAndAddSheet(
        string inputFile,
        string outputFile,
        object value,
        string sheetName = "Sheet1",
        bool printHeader = true,
        bool overwriteFile = false,
        bool overwriteSheet = false,
        OpenXmlConfiguration? configuration = null,
        IProgress<int>? progress = null)
    {
        return MiniExcel.CopyAndAddSheetAsync(
            inputFile,
            outputFile,
            value,
            sheetName,
            printHeader,
            overwriteFile,
            overwriteSheet,
            configuration,
            progress).GetAwaiter().GetResult();
    }

    public int CopyAndAddSheet(
        Stream inputStream,
        Stream outputStream,
        object value,
        string sheetName = "Sheet1",
        bool printHeader = true,
        bool overwriteSheet = false,
        OpenXmlConfiguration? configuration = null,
        IProgress<int>? progress = null)
    {
        return MiniExcel.CopyAndAddSheetAsync(
            inputStream,
            outputStream,
            value,
            sheetName,
            printHeader,
            overwriteSheet,
            configuration,
            progress).GetAwaiter().GetResult();
    }

    public Task<int> CopyAndAddSheetAsync(
        string inputFile,
        string outputFile,
        object value,
        string sheetName = "Sheet1",
        bool printHeader = true,
        bool overwriteFile = false,
        bool overwriteSheet = false,
        OpenXmlConfiguration? configuration = null,
        IProgress<int>? progress = null,
        CancellationToken cancellationToken = default)
    {
        return MiniExcel.CopyAndAddSheetAsync(
            inputFile,
            outputFile,
            value,
            sheetName,
            printHeader,
            overwriteFile,
            overwriteSheet,
            configuration,
            progress,
            cancellationToken);
    }

    public Task<int> CopyAndAddSheetAsync(
        Stream inputStream,
        Stream outputStream,
        object value,
        string sheetName = "Sheet1",
        bool printHeader = true,
        bool overwriteSheet = false,
        OpenXmlConfiguration? configuration = null,
        IProgress<int>? progress = null,
        CancellationToken cancellationToken = default)
    {
        return MiniExcel.CopyAndAddSheetAsync(
            inputStream,
            outputStream,
            value,
            sheetName,
            printHeader,
            overwriteSheet,
            configuration,
            progress,
            cancellationToken);
    }

    public void ConvertCsvToXlsx(string csv, string xlsx)
    {
        MiniExcel.ConvertCsvToXlsx(csv, xlsx);
    }

    public void ConvertCsvToXlsx(Stream csv, Stream xlsx)
    {
        MiniExcel.ConvertCsvToXlsx(csv, xlsx);
    }

    public Task ConvertCsvToXlsxAsync(
        string csv,
        string xlsx,
        CancellationToken cancellationToken = default)
    {
        return MiniExcel.ConvertCsvToXlsxAsync(csv, xlsx, cancellationToken);
    }

    public Task ConvertCsvToXlsxAsync(
        Stream csv,
        Stream xlsx,
        CancellationToken cancellationToken = default)
    {
        return MiniExcel.ConvertCsvToXlsxAsync(csv, xlsx, cancellationToken);
    }

    public void ConvertXlsxToCsv(string xlsx, string csv)
    {
        MiniExcel.ConvertXlsxToCsv(xlsx, csv);
    }

    public void ConvertXlsxToCsv(Stream xlsx, Stream csv)
    {
        MiniExcel.ConvertXlsxToCsv(xlsx, csv);
    }

    public Task ConvertXlsxToCsvAsync(
        string xlsx,
        string csv,
        CancellationToken cancellationToken = default)
    {
        return MiniExcel.ConvertXlsxToCsvAsync(xlsx, csv, cancellationToken);
    }

    public Task ConvertXlsxToCsvAsync(
        Stream xlsx,
        Stream csv,
        CancellationToken cancellationToken = default)
    {
        return MiniExcel.ConvertXlsxToCsvAsync(xlsx, csv, cancellationToken);
    }

    public void ConvertToPdf(
        string inputPath,
        string outputPath,
        MiniPdfConversionOptions? options = null)
    {
        MiniPdf.ConvertToPdf(inputPath, outputPath, options);
    }

    public byte[] ConvertToPdf(
        string inputPath,
        MiniPdfConversionOptions? options = null)
    {
        return MiniPdf.ConvertToPdf(inputPath, options);
    }

    public byte[] ConvertToPdf(
        Stream inputStream,
        MiniPdfConversionOptions? options = null)
    {
        return MiniPdf.ConvertToPdf(inputStream, options);
    }

    public void ConvertToPdf(
        Stream inputStream,
        Stream outputStream,
        MiniPdfConversionOptions? options = null)
    {
        MiniPdf.ConvertToPdf(inputStream, outputStream, options);
    }

    public void RegisterFont(string name, byte[] fontData)
    {
        MiniPdf.RegisterFont(name, fontData);
    }

    public void ClearRegisteredFonts()
    {
        MiniPdf.ClearRegisteredFonts();
    }

    private static bool IsWordDocument(string? path)
    {
        var extension = Path.GetExtension(path);
        return string.Equals(extension, ".docx", StringComparison.OrdinalIgnoreCase)
            || string.Equals(extension, ".dotx", StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsWordDocument(byte[] templateBytes)
    {
        using var stream = new MemoryStream(templateBytes);
        return IsWordDocument(stream);
    }

    private static bool IsWordDocument(Stream stream)
    {
        if (!stream.CanSeek)
            throw new ArgumentException("The template stream must support seeking.", nameof(stream));

        var originalPosition = stream.Position;
        try
        {
            stream.Position = 0;
            using var archive = new ZipArchive(stream, ZipArchiveMode.Read, true);
            var contentTypes = archive.GetEntry("[Content_Types].xml")
                ?? throw new InvalidDataException("The template is missing [Content_Types].xml.");
            using var reader = new StreamReader(contentTypes.Open());
            var contentTypeXml = reader.ReadToEnd();
            return WordMainContentTypes.Any(
                contentType => contentTypeXml.Contains(
                    contentType,
                    StringComparison.OrdinalIgnoreCase));
        }
        finally
        {
            stream.Position = originalPosition;
        }
    }

    private static byte[] ReadAllBytes(Stream stream)
    {
        if (stream.CanSeek)
        {
            var originalPosition = stream.Position;
            try
            {
                stream.Position = 0;
                using var copy = new MemoryStream();
                stream.CopyTo(copy);
                return copy.ToArray();
            }
            finally
            {
                stream.Position = originalPosition;
            }
        }

        using var buffer = new MemoryStream();
        stream.CopyTo(buffer);
        return buffer.ToArray();
    }

    private static async Task<byte[]> ReadAllBytesAsync(
        Stream stream,
        CancellationToken cancellationToken)
    {
        if (stream.CanSeek)
        {
            var originalPosition = stream.Position;
            try
            {
                stream.Position = 0;
                using var copy = new MemoryStream();
                await stream.CopyToAsync(copy, 81920, cancellationToken).ConfigureAwait(false);
                return copy.ToArray();
            }
            finally
            {
                stream.Position = originalPosition;
            }
        }

        using var buffer = new MemoryStream();
        await stream.CopyToAsync(buffer, 81920, cancellationToken).ConfigureAwait(false);
        return buffer.ToArray();
    }
}
