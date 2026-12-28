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

// ReSharper disable CheckNamespace
namespace Apache.Luovell;

internal static class ExcelTypeHelper
{
    internal static ExcelType GetExcelType(this string filePath, ExcelType excelType)
    {
        if (excelType != ExcelType.UNKNOWN)
            return excelType;

        var extension = Path.GetExtension(filePath).ToLowerInvariant();
        return extension switch
        {
            ".csv" => ExcelType.CSV,
            ".xlsx" or ".xlsm" => ExcelType.XLSX,
            _ => throw new NotSupportedException($"Extension {extension} is not suppprted. Try specifying the ExcelType if you know what the underlying format is.")
        };
    }

    internal static ExcelType GetExcelType(this Stream stream, ExcelType excelType)
    {
        if (excelType != ExcelType.UNKNOWN)
            return excelType;

        var probe = new byte[8];
        stream.Seek(0, SeekOrigin.Begin);
        
        var read = stream.Read(probe, 0, probe.Length);
        if (read != probe.Length)
            throw new InvalidDataException("The file/stream does not contain enough data to process");

        stream.Seek(0, SeekOrigin.Begin);
        if (probe[0] == 0x50 && probe[1] == 0x4B)
            return ExcelType.XLSX;

        throw new InvalidDataException("The file type could not be inferred automatically, please specify ExcelType manually");
    }
}