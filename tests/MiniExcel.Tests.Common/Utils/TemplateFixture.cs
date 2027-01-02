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
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace Apache.Luovell.Tests.Common.Utils;

public static class TemplateFixture
{
    public static string Get(string name)
    {
        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(name))).ToLowerInvariant();
        var fileName = $"luovell-{hash}-{Guid.NewGuid():N}.xlsx";
        var path = Path.Combine(Path.GetTempPath(), fileName);
        using var workbook = new XLWorkbook();
        var sheet = workbook.AddWorksheet("Sheet1");

        if (name.EndsWith("TestIssue1077.xlsx", StringComparison.Ordinal))
            FillSchemaOrderTemplate(sheet);
        else if (name.EndsWith("TestTemplateBasicIEnumerableFillWithFormulas.xlsx", StringComparison.Ordinal))
            FillFormulaTemplate(sheet);
        else if (name.EndsWith("TestTemplateBasicIEmumerableFill.xlsx", StringComparison.Ordinal))
            FillBasicTemplate(sheet);
        else if (name.EndsWith("TestIssue207_Template_Merge_row_list_rendering_without_merge/template.xlsx", StringComparison.Ordinal))
            FillMergedListTemplate(sheet);
        else
            throw new ArgumentOutOfRangeException(nameof(name));

        workbook.SaveAs(path);
        AddX14AcAttributes(path, name);
        return path;
    }

    private static void FillSchemaOrderTemplate(IXLWorksheet sheet)
    {
        sheet.Cell("A1").Value = "{{name}}";
        sheet.Cell("B1").Value = "merged";
        sheet.Range("B1:C1").Merge();
        sheet.Cell("D1").Value = 2;
        sheet.Cell("F4").Value = "test1";
        sheet.Cell("G4").Value = "test2";
        sheet.Cell("H4").Value = "test3";
        sheet.Cell("F5").Value = "c";
        sheet.Cell("G5").Value = "b";
        sheet.Cell("H5").Value = "a";
        sheet.Cell("F6").Value = "a";
        sheet.Cell("G6").Value = "b";
        sheet.Cell("H6").Value = "c";
        sheet.Range("F4:H4").SetAutoFilter();
        sheet.Protect();
    }

    private static void FillBasicTemplate(IXLWorksheet sheet)
    {
        sheet.Cell("A1").Value = "Name";
        sheet.Cell("B1").Value = "Department";
        sheet.Cell("A2").Value = "{{employees.name}}";
        sheet.Cell("B2").Value = "{{employees.department}}";
    }

    private static void FillFormulaTemplate(IXLWorksheet sheet)
    {
        sheet.Cell("A1").Value = "Employees";
        sheet.Range("A1:C1").Merge();
        sheet.Cell("A2").Value = "name";
        sheet.Cell("B2").Value = "department";
        sheet.Cell("C2").Value = "salary";
        sheet.Cell("A3").Value = "{{employees.name}}";
        sheet.Cell("B3").Value = "{{employees.department}}";
        sheet.Cell("C3").Value = "{{employees.salary}}";
        sheet.Cell("A4").Value = " ";
        sheet.Cell("A5").Value = "Total";
        sheet.Cell("C5").Value = "$=SUM(C3:C8)";
        sheet.Cell("A6").Value = "Average";
        sheet.Cell("C6").Value = "$=AVERAGE(C3:C8)";
        sheet.Cell("A7").Value = "Ratio";
        sheet.Cell("C7").Value = "$=SUM(C3:C8) / COUNT(C3:C8)";
        sheet.Cell("A8").Value = "Range";
        sheet.Cell("C8").Value = "$=MAX(C3:C8) - MIN(C3:C8)";
    }

    private static void FillMergedListTemplate(IXLWorksheet sheet)
    {
        sheet.Cell("A1").Value = "{{project.name}}";
        sheet.Range("A1:B3").Merge();
        sheet.Cell("C1").Value = "{{project.content}}";
        sheet.Range("C1:E3").Merge();
        sheet.Cell("A6").Value = "Foo Project";
        sheet.Range("A6:E6").Merge();
    }

    private static void AddX14AcAttributes(string path, string name)
    {
        const string X14Ac =
            "http://schemas.microsoft.com/office/spreadsheetml/2009/9/ac";
        using var archive = ZipFile.Open(path, ZipArchiveMode.Update);
        var entry = archive.GetEntry("xl/worksheets/sheet1.xml")!;
        using var reader = new StreamReader(entry.Open());
        var xml = reader.ReadToEnd();
        reader.Dispose();
        entry.Delete();

        xml = xml
            .Replace("xmlns:x=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\"", "xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\"")
            .Replace("<x:", "<")
            .Replace("</x:", "</");
        if (!xml.Contains("xmlns:x14ac=", StringComparison.Ordinal))
            xml = xml.Replace("<worksheet ", $"<worksheet xmlns:x14ac=\"{X14Ac}\" ");
        xml = Regex.Replace(
            xml,
            "<row (?![^>]*x14ac:dyDescent=)",
            "<row x14ac:dyDescent=\"0.25\" ");
        xml = Regex.Replace(
            xml,
            "<sheetFormatPr(?![^>]*x14ac:dyDescent=)",
            "<sheetFormatPr x14ac:dyDescent=\"0.25\"");
        if (name.EndsWith("TestIssue1077.xlsx", StringComparison.Ordinal))
        {
            XNamespace main = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
            XNamespace revision = "http://schemas.microsoft.com/office/spreadsheetml/2014/revision";
            var document = XDocument.Parse(xml);
            var root = document.Root!;
            root.SetAttributeValue(XNamespace.Xmlns + "xr", revision);

            var dimension = root.Element(main + "dimension")!;
            var sheetViews = root.Element(main + "sheetViews")!;
            var sheetFormat = root.Element(main + "sheetFormatPr")!;
            var sheetData = root.Element(main + "sheetData")!;
            var pageMargins = root.Element(main + "pageMargins")!;
            var mergeCells = root.Element(main + "mergeCells")!;
            root.RemoveNodes();

            var columns = new XElement(main + "cols",
                new XElement(main + "col", new XAttribute("min", 1), new XAttribute("max", 8), new XAttribute("width", 10)));
            var autoFilter = root.Element(main + "autoFilter") ?? new XElement(main + "autoFilter", new XAttribute("ref", "F4:H4"));
            autoFilter.SetAttributeValue(revision + "uid", "{00000000-0000-0000-0000-000000000001}");
            root.Add(
                dimension,
                sheetViews,
                sheetFormat,
                columns,
                sheetData,
                new XElement(main + "sheetCalcPr", new XAttribute("calcId", 0)),
                new XElement(main + "sheetProtection"),
                new XElement(main + "protectedRanges"),
                new XElement(main + "scenarios"),
                autoFilter,
                new XElement(main + "sortState", new XAttribute("ref", "F4:H6")),
                new XElement(main + "dataConsolidate"),
                new XElement(main + "customSheetViews"),
                mergeCells,
                new XElement(main + "phoneticPr", new XAttribute("fontId", 0)),
                pageMargins);
            xml = document.ToString(System.Xml.Linq.SaveOptions.DisableFormatting);
        }
        else if (name.EndsWith("TestIssue207_Template_Merge_row_list_rendering_without_merge/template.xlsx", StringComparison.Ordinal))
        {
            XNamespace main = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
            var document = XDocument.Parse(xml);
            document.Root!.Element(main + "dimension")!.SetAttributeValue("ref", "A1:E6");
            var sheetData = document.Root!.Element(main + "sheetData")!;
            foreach (var rowNumber in new[] { 1, 2, 3, 6 })
            {
                var row = sheetData.Elements(main + "row")
                    .SingleOrDefault(row => (int?)row.Attribute("r") == rowNumber);
                if (row is null)
                {
                    row = new XElement(
                        main + "row",
                        new XAttribute("r", rowNumber),
                        new XAttribute(XNamespace.Get(X14Ac) + "dyDescent", "0.25"));
                    sheetData.Add(row);
                }
                var cells = row.Elements(main + "c")
                    .ToDictionary(cell => (string)cell.Attribute("r")!);
                row.ReplaceNodes(
                    "ABCDE".Select(column =>
                        cells.TryGetValue($"{column}{rowNumber}", out var cell)
                            ? cell
                            : new XElement(main + "c", new XAttribute("r", $"{column}{rowNumber}"))));
            }
            sheetData.ReplaceNodes(
                sheetData.Elements(main + "row")
                    .OrderBy(row => (int)row.Attribute("r")!));
            xml = document.ToString(System.Xml.Linq.SaveOptions.DisableFormatting);
        }
        using var writer = new StreamWriter(archive.CreateEntry(entry.FullName).Open());
        writer.Write(xml);
    }
}
