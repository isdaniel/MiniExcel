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

namespace Apache.Luovell.OpenXml.Constants;

internal static class ExcelFileNames
{
    internal const string Rels = "_rels/.rels";
    internal const string SharedStrings = "xl/sharedStrings.xml";

    internal const string ContentTypes = "[Content_Types].xml";
    internal const string Person = "xl/persons/person.xml";
    internal const string Styles = "xl/styles.xml";
    internal const string CalcChain = "xl/calcChain.xml";

    internal const string Workbook = "xl/workbook.xml";
    internal const string WorkbookRels = "xl/_rels/workbook.xml.rels";
    internal const string WorksheetBase = "xl/worksheets/sheet";

    internal static string Worksheet(int sheetId) => $"xl/worksheets/sheet{sheetId}.xml";
    internal static string SheetRels(int sheetId) => $"xl/worksheets/_rels/sheet{sheetId}.xml.rels";
    internal static string ChartSheet(int sheetId) => $"xl/chartsheets/sheet{sheetId}.xml";
    internal static string ChartSheetRels(int sheetId) => $"xl/chartsheets/_rels/sheet{sheetId}.xml.rels";
    internal static string Chart(int chartIndex) => $"xl/charts/chart{chartIndex}.xml";
    internal static string Drawing(int sheetIndex) => $"xl/drawings/drawing{sheetIndex}.xml";
    internal static string DrawingRels(int sheetIndex) => $"xl/drawings/_rels/drawing{sheetIndex}.xml.rels";
    internal static string DrawingRels(string drawingFileName) => $"xl/drawings/_rels/{drawingFileName}.rels";
    internal static string Table(int tableIndex) => $"xl/tables/table{tableIndex}.xml";
}
