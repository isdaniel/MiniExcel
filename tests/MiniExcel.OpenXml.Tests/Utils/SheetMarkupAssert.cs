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

using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace Apache.Luovell.OpenXml.Tests.Utils;

/// <summary>
/// Checks that a worksheet part is written without indentation in its rows or repeated namespace declarations
/// (https://github.com/mini-software/MiniExcel/issues/1088). A declaration only repeats an inherited binding
/// when both the prefix and the namespace are the same.
/// </summary>
internal static class SheetMarkupAssert
{
    private static readonly XNamespace Main = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";

    private static readonly Regex OpaqueMarkup = new(@"<!--[\s\S]*?-->|<!\[CDATA\[[\s\S]*?\]\]>|<\?[\s\S]*?\?>");

    private static readonly Regex SheetData = new(
        @"<(?:[A-Za-z_][\w.-]*:)?sheetData[\s>].*?</(?:[A-Za-z_][\w.-]*:)?sheetData>", RegexOptions.Singleline);

    private static readonly Regex LineBreakBetweenTags = new(@">[ \t]*[\r\n]+[ \t]*<");

    public static string ReadSheetXml(string xlsxPath, string entryName = "xl/worksheets/sheet1.xml")
    {
        using var stream = File.OpenRead(xlsxPath);
        return ReadSheetXml(stream, entryName);
    }

    public static string ReadSheetXml(Stream xlsx, string entryName = "xl/worksheets/sheet1.xml")
    {
        xlsx.Seek(0, SeekOrigin.Begin);
        using var zip = new ZipArchive(xlsx, ZipArchiveMode.Read, leaveOpen: true);
        var entry = zip.GetEntry(entryName);
        Assert.NotNull(entry);

        // the raw text on purpose: loading the part into an XDocument and saving it again would change its markup
        using var reader = new StreamReader(entry.Open());
        return reader.ReadToEnd();
    }

    /// <summary>
    /// No element repeats a namespace binding already in scope. The rows are not indented and the cells still belong to the
    /// SpreadsheetML namespace.
    /// </summary>
    public static void AssertCompact(string sheetXml, int minimumCells)
    {
        var root = XDocument.Parse(sheetXml).Root;
        Assert.NotNull(root);
        Assert.Equal(Main + "worksheet", root.Name);

        // Literal text in opaque XML nodes can contain characters that look like tag delimiters.
        var markup = OpaqueMarkup.Replace(sheetXml, string.Empty);
        var blank = markup.IndexOf(" >", StringComparison.Ordinal);
        if (blank >= 0)
            Assert.Fail($"A tag ends with a blank where a declaration was removed: ...{Excerpt(markup, blank)}...");

        var sheetDataMarkup = SheetData.Match(markup);
        Assert.True(sheetDataMarkup.Success, "The part has no <sheetData>");
        var lineBreak = LineBreakBetweenTags.Match(sheetDataMarkup.Value);
        if (lineBreak.Success)
            Assert.Fail($"The rows are indented, there is a line break between two tags: ...{Excerpt(sheetDataMarkup.Value, lineBreak.Index)}...");

        AssertNoRepeatedDeclarations(root, new Dictionary<string, string>());

        var sheetData = root.Element(Main + "sheetData");
        Assert.NotNull(sheetData);
        var rows = sheetData.Elements().Where(e => e.Name.LocalName == "row").ToList();
        Assert.All(rows, row => Assert.Equal(Main + "row", row.Name));
        var cells = rows.SelectMany(row => row.Elements().Where(e => e.Name.LocalName == "c")).ToList();
        Assert.All(cells, cell => Assert.Equal(Main + "c", cell.Name));
        Assert.True(cells.Count >= minimumCells, $"Expected at least {minimumCells} cells in the SpreadsheetML namespace, found {cells.Count}");
    }

    // a declaration repeats the one that is in scope when it binds the same prefix ("" is the default namespace) to the same namespace
    private static void AssertNoRepeatedDeclarations(XElement element, Dictionary<string, string> inherited)
    {
        var scope = inherited;
        foreach (var attribute in element.Attributes().Where(a => a.IsNamespaceDeclaration))
        {
            var prefix = attribute.Name.Namespace == XNamespace.Xmlns ? attribute.Name.LocalName : string.Empty;
            if (inherited.TryGetValue(prefix, out var uri) && uri == attribute.Value)
                Assert.Fail($"A declaration of {attribute.Value} for the prefix '{prefix}' on <{element.Name.LocalName} r=\"{element.Attribute("r")?.Value}\"> repeats the one that is in scope");

            if (ReferenceEquals(scope, inherited))
                scope = new Dictionary<string, string>(inherited);

            scope[prefix] = attribute.Value;
        }

        foreach (var child in element.Elements())
            AssertNoRepeatedDeclarations(child, scope);
    }

    private static string Excerpt(string text, int index)
    {
        var start = Math.Max(0, index - 60);
        return text.Substring(start, Math.Min(text.Length - start, 140));
    }
}
