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

using ClosedXML.Excel;
using System.IO.Compression;

namespace Apache.Luovell.Tests.Common.Utils;

public static class TableFixture
{
    public static string Create()
    {
        var path = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.xlsx");
        using var workbook = new XLWorkbook();

        var sheet = workbook.AddWorksheet("Sheet1");
        var customSheet = workbook.AddWorksheet("CustomSheet");
        customSheet.Cell("B3").Value = "T1";
        customSheet.Cell("C3").Value = "T2";
        customSheet.Cell("B4").Value = "test";
        customSheet.Cell("C4").Value = 1;
        customSheet.Range("B3:C4").CreateTable("CustomTable");

        sheet.Cell("D6").Value = "Col1";
        sheet.Cell("E6").Value = "Col2";
        sheet.Cell("F6").Value = "Col3";
        sheet.Cell("D7").Value = "aaa";
        sheet.Cell("E7").Value = 123;
        sheet.Cell("F7").Value = new DateTime(2026, 5, 17);
        sheet.Cell("D8").Value = "bbb";
        sheet.Cell("E8").Value = 456;
        sheet.Cell("F8").Value = new DateTime(2026, 5, 18);
        sheet.Cell("D9").Value = "ccc";
        sheet.Cell("E9").Value = 789;
        sheet.Cell("F9").Value = new DateTime(2026, 5, 19);
        sheet.Range("D6:F9").CreateTable("Table1");

        sheet.Cell("I10").Value = "Prop1";
        sheet.Cell("J10").Value = "Prop2";
        sheet.Cell("K10").Value = "Prop3";
        sheet.Cell("L10").Value = "Prop4";
        sheet.Cell("I11").Value = "test";
        sheet.Cell("J11").Value = 11;
        sheet.Cell("K11").Value = "aaa";
        sheet.Cell("L11").Value = 0.4375;
        sheet.Cell("L11").Style.NumberFormat.Format = "h:mm";
        sheet.Cell("I12").Value = "tt";
        sheet.Cell("J12").Value = 42;
        sheet.Cell("K12").Value = "bbbbb";
        sheet.Cell("L12").Value = 0.614583333333333;
        sheet.Cell("L12").Style.NumberFormat.Format = "h:mm";
        sheet.Range("I10:L12").CreateTable("Table2");

        workbook.SaveAs(path);
        using (var archive = ZipFile.Open(path, ZipArchiveMode.Update))
        {
            foreach (var entry in archive.Entries
                .Where(entry => entry.FullName.StartsWith("xl/tables/", StringComparison.Ordinal))
                .ToArray())
            {
                using var reader = new StreamReader(entry.Open());
                var xml = reader.ReadToEnd();
                reader.Dispose();
                entry.Delete();

                var normalized = archive.CreateEntry(entry.FullName);
                using var writer = new StreamWriter(normalized.Open());
                writer.Write(xml
                    .Replace("x:table", "table")
                    .Replace("x:autoFilter", "autoFilter")
                    .Replace("x:tableColumns", "tableColumns")
                    .Replace("x:tableColumn", "tableColumn")
                    .Replace("x:tableStyleInfo", "tableStyleInfo")
                    .Replace("xmlns:x=", "xmlns="));
            }
        }
        return path;
    }
}

public sealed class FilePathCleanup(string path) : IDisposable
{
    public void Dispose()
    {
        if (File.Exists(path))
            File.Delete(path);
    }
}
