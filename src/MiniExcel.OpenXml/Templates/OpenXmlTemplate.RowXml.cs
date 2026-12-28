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

namespace Apache.Luovell.OpenXml.Templates;

internal partial class OpenXmlTemplate
{
    // The rows of a sheet are rendered as text that is written with WriteRaw into a worksheet whose root declares the namespaces.
    // XLinq declares the namespaces of a node that it serializes on its own, e.g. on each cell of a row, unless the writer it
    // uses has them in scope already (https://github.com/mini-software/MiniExcel/issues/1088). So the rows are serialized, and
    // parsed again where they are modified, inside an element that declares what the output declares where the rows are
    // written (the worksheet, then its sheetData): the text that is rendered from the cells does not declare them again and
    // does not have to be cleaned afterwards.
    private XElement? _rowScope;
    private string _rowScopeStartTag = string.Empty;
    private string _rowScopeEndTag = string.Empty;
    private XmlParserContext? _rowParserContext;

    // the declarations of the sheetData that the worksheet does not make already, they are written on <sheetData>
    private List<XAttribute> _sheetDataDeclarations = [];

    private XElement RowScope => _rowScope ?? throw new InvalidOperationException("The namespaces of the rows are set when a sheet is written.");

    private sealed class ScopedXmlSerializer : IDisposable
    {
        private readonly StringBuilder _buffer = new();
        private readonly XmlWriter _writer;

        internal ScopedXmlSerializer()
        {
            _writer = XmlWriter.Create(_buffer, new XmlWriterSettings
            {
                ConformanceLevel = ConformanceLevel.Fragment,
                OmitXmlDeclaration = true,
                NamespaceHandling = NamespaceHandling.OmitDuplicates
            });
        }

        internal string Serialize(XElement element)
        {
            // Each call flushes a complete fragment, so the next row can reuse the same buffers.
            _buffer.Clear();
            element.WriteTo(_writer);
            _writer.Flush();
            return _buffer.ToString();
        }

        internal string SerializeContent(XElement scope)
        {
            var xml = Serialize(scope);
            var start = GetContentStart(xml);
            var end = GetContentEnd(xml);
            return end <= start ? string.Empty : xml.Substring(start, end - start);
        }

        public void Dispose() => _writer.Dispose();
    }

    private static XElement CreateWorksheetScope(XElement worksheet) =>
        new(SpreadsheetNs + "scope", GetPrefixDeclarations(worksheet), new XAttribute("xmlns", Schemas.SpreadsheetmlXmlMain));

    private void SetRowScope(XElement worksheetScope, XElement sheetData, ScopedXmlSerializer serializer)
    {
        var scope = new XElement(worksheetScope);

        // a declaration that repeats a prefix and namespace of the worksheet is left out, the others are written on <sheetData>
        _sheetDataDeclarations = [];
        foreach (var declaration in GetPrefixDeclarations(sheetData))
        {
            if (scope.Attribute(declaration.Name)?.Value == declaration.Value)
                continue;

            scope.SetAttributeValue(declaration.Name, declaration.Value);
            _sheetDataDeclarations.Add(new XAttribute(declaration.Name, declaration.Value));
        }

        PreferDefaultNamespace(scope);
        _rowScope = scope;
        _rowParserContext = null;

        // what surrounds the rows when they are parsed: the scope with a child, split around it
        var probe = new XElement(scope);
        probe.Add(new XElement(SpreadsheetNs + "row"));

        var xml = serializer.Serialize(probe);
        _rowScopeStartTag = xml.Substring(0, GetContentStart(xml));
        _rowScopeEndTag = xml.Substring(GetContentEnd(xml));
    }

    private static IEnumerable<XAttribute> GetPrefixDeclarations(XElement element) =>
        element.Attributes().Where(a => a.IsNamespaceDeclaration && a.Name.Namespace == XNamespace.Xmlns);

    // XLinq prefers the last declaration for a namespace.
    private static void PreferDefaultNamespace(XElement scope)
    {
        if (scope.Attribute("xmlns") is { NextAttribute: not null } declaration)
        {
            declaration.Remove();
            scope.Add(declaration);
        }
    }

    [CreateSyncVersion]
    private static async Task WriteElementInScopeAsync(XmlWriter writer, XElement worksheetScope, XElement element, ScopedXmlSerializer serializer, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var scope = new XElement(worksheetScope);
        scope.Add(element);
        await writer.WriteRawAsync(serializer.SerializeContent(scope)).ConfigureAwait(false);
    }

    // The start tag (without its '>') and the end tag of a row, serialized in the scope so that the namespaces of the attributes
    // are kept and their values escaped. The attribute r without a namespace is the row index and is written on its own.
    private (string StartTag, string EndTag, string? AddedPrefix) SerializeRowTags(XElement row, ScopedXmlSerializer serializer)
    {
        // an empty string as the content: the element has an end tag of its own
        var tag = new XElement(row.Name, string.Empty);

        foreach (var attribute in row.Attributes())
        {
            if (attribute.Name == "r" || (attribute.IsNamespaceDeclaration && IsDeclaredByScope(attribute)))
                continue;

            tag.Add(attribute);
        }

        var scope = new XElement(RowScope);
        scope.Add(tag);

        string? addedPrefix = null;
        // a row with another default namespace needs a prefix for its own name, which XLinq does not make up for an element
        if (tag.Attribute("xmlns") is not null && tag.GetPrefixOfNamespace(SpreadsheetNs) is null)
        {
            addedPrefix = GetUnusedPrefix(tag);
            tag.Add(new XAttribute(XNamespace.Xmlns + addedPrefix, Schemas.SpreadsheetmlXmlMain));
        }

        var xml = serializer.SerializeContent(scope);

        // XLinq escapes the '<' of the values of the attributes
        var endTagStart = xml.LastIndexOf("</", StringComparison.Ordinal);
        return (xml.Substring(0, endTagStart - 1), xml.Substring(endTagStart), addedPrefix);
    }

    private static string GetUnusedPrefix(XElement element)
    {
        var prefix = "x";
        for (var i = 1; element.GetNamespaceOfPrefix(prefix) is not null; i++)
            prefix = "x" + i;

        return prefix;
    }

    // the children of a row as text. The children are serialized apart from their row, so the declarations that the row makes
    // itself (xmlns="" for instance) must be in the scope too: a child that declares the namespace of the worksheet again
    // would lose that declaration, as a repeat, and move out of the namespace of the worksheet.
    private string SerializeRowContent(XElement row, string? addedPrefix, ScopedXmlSerializer serializer)
    {
        if (row.FirstNode is null)
            return string.Empty;

        var scope = new XElement(RowScope);

        foreach (var declaration in row.Attributes())
        {
            if (!declaration.IsNamespaceDeclaration || IsDeclaredByScope(declaration))
                continue;

            scope.SetAttributeValue(declaration.Name, declaration.Value);

            // the scope is an element of its default namespace
            if (declaration.Name.Namespace != XNamespace.Xmlns)
                scope.Name = XNamespace.Get(declaration.Value) + scope.Name.LocalName;
        }

        // Cells must also inherit a prefix introduced by the rendered row tag, not just declarations in the template.
        if (addedPrefix is not null)
            scope.Add(new XAttribute(XNamespace.Xmlns + addedPrefix, Schemas.SpreadsheetmlXmlMain));

        PreferDefaultNamespace(scope);
        scope.Add(row.Nodes());
        return serializer.SerializeContent(scope);
    }

    // the scope is returned, with the nodes that were parsed as its content, so that they are in the namespaces of the worksheet
    private XElement ParseRows(string xml)
    {
        return XElement.Parse(_rowScopeStartTag + xml + _rowScopeEndTag, LoadOptions.PreserveWhitespace);
    }

    private static string ReplaceCollectionPlaceholders(string rowXml, MatchEvaluator replacement)
    {
        if (!NeedsTokenizedReplacement(rowXml))
            return TemplateRegex.Replace(rowXml, replacement);

        return TemplateWithXmlTokensRegex.Replace(rowXml, match =>
        {
            if (match.Groups[1].Success)
                return replacement(match);

            if (match.Groups["instruction"].Success)
                return LiteralTemplateRegex.Replace(match.Value, replacement);

            var cdata = match.Groups["cdata"];
            if (!cdata.Success)
            {
                var content = rowXml.Substring(match.Index + "<!--".Length, match.Length - "<!--".Length - "-->".Length);
                var filled = LiteralTemplateRegex.Replace(content, replacement);
                if (filled.IndexOf("--", StringComparison.Ordinal) >= 0 || filled.EndsWith("-", StringComparison.Ordinal))
                    throw new XmlException("A template replacement produced an invalid XML comment.");

                return ReferenceEquals(content, filled) ? match.Value : "<!--" + filled + "-->";
            }

            var text = cdata.Value;
            var placeholder = LiteralTemplateRegex.Match(text);
            if (!placeholder.Success)
                return match.Value;

            // Replacements are already XML-escaped, so emit the result as ordinary text and escape the literal fragments.
            var result = new StringBuilder(text.Length);
            var start = 0;
            for (; placeholder.Success; placeholder = placeholder.NextMatch())
            {
                result.Append(System.Security.SecurityElement.Escape(text.Substring(start, placeholder.Index - start)));
                result.Append(replacement(placeholder));
                start = placeholder.Index + placeholder.Length;
            }

            result.Append(System.Security.SecurityElement.Escape(text.Substring(start)));
            var filledText = result.ToString();
            // Readers that skip whitespace would lose a whitespace-only value outside CDATA.
            return filledText.Length != 0 && string.IsNullOrWhiteSpace(filledText)
                ? "<![CDATA[" + filledText + "]]>"
                : filledText;
        });
    }

    private static bool NeedsTokenizedReplacement(string rowXml)
    {
        if (rowXml.IndexOf("<?", StringComparison.Ordinal) >= 0)
            return true;

        var start = rowXml.IndexOf("<!", StringComparison.Ordinal);
        while (start >= 0)
        {
            if (!rowXml.AsSpan(start).StartsWith("<!--".AsSpan(), StringComparison.Ordinal))
                return true;

            var contentStart = start + "<!--".Length;
            var end = rowXml.IndexOf("--", contentStart, StringComparison.Ordinal);
            if (end < 0 || !rowXml.AsSpan(end).StartsWith("-->".AsSpan(), StringComparison.Ordinal) ||
                rowXml.IndexOf("{{", contentStart, end - contentStart, StringComparison.Ordinal) >= 0)
                return true;

            start = rowXml.IndexOf("<!", end + "-->".Length, StringComparison.Ordinal);
        }

        return false;
    }

    private static bool CanRemoveEmptyCellValuesDirectly(XElement row)
    {
        // Check namespaces and element positions once on the template, before values are written as escaped text.
        foreach (var element in row.Descendants())
        {
            if (element.Name.LocalName == "v" &&
                (element.Name != SpreadsheetNs + "v" || element.Parent?.Name != SpreadsheetNs + "c" ||
                 element.Parent?.Parent != row || element.HasElements))
                return false;
        }

        return true;
    }

    private string RemoveEmptyCellValues(string rowXml, bool canRemoveDirectly)
    {
        // The pattern alone decides a row whose values are all plain children of cells, if no comment or instruction can hold text
        // that looks like a value.
        var isPlain = canRemoveDirectly && !HasOpaqueMarkup(rowXml);

        if (isPlain && !HasStringCells(rowXml))
            return EmptyCellValueRegex.Replace(rowXml, string.Empty);

        var candidate = EmptyCellValueRegex.Match(rowXml);
        if (!candidate.Success)
            return rowXml;

        // A string keeps a value that is only white space, so that is the one case the pattern cannot decide.
        if (isPlain && AllWithoutContent(rowXml, candidate))
            return EmptyCellValueRegex.Replace(rowXml, string.Empty);

        return RemoveEmptyValuesOfCells(rowXml, candidate);
    }

    private static bool HasOpaqueMarkup(string rowXml) =>
        rowXml.IndexOf("<!", StringComparison.Ordinal) >= 0 || rowXml.IndexOf("<?", StringComparison.Ordinal) >= 0;

    // The serializer always double-quotes t; check the rendered type in case it came from a placeholder.
    private static bool HasStringCells(string rowXml) =>
        rowXml.IndexOf(" t=\"" + ExcelDataTypes.CalculatedString + "\"", StringComparison.Ordinal) >= 0;

    // Removes the matches that are the value of a cell, checking each against the elements that the XML reader finds. A match in a comment, or in an element that only looks like a value, stays, and so does a value of a string that is white space.
    private string RemoveEmptyValuesOfCells(string rowXml, Match candidate)
    {
        using var reader = new XmlTextReader(rowXml, XmlNodeType.Element, _rowParserContext ??= CreateRowParserContext())
        {
            DtdProcessing = DtdProcessing.Prohibit,
            XmlResolver = null
        };

        var inRow = false;
        var inCell = false;
        var inStringCell = false;
        var line = 1;
        var lineStart = 0;
        StringBuilder? result = null;
        var copiedUpTo = 0;

        // Consume the whole fragment so the namespace context is back in worksheet scope for the next row.
        while (reader.Read())
        {
            if (reader.NodeType != XmlNodeType.Element || !candidate.Success)
                continue;

            if (reader.Depth == 0)
            {
                inRow = IsSpreadsheetElement(reader, "row");
            }
            else if (reader.Depth == 1)
            {
                inCell = inRow && IsSpreadsheetElement(reader, "c");
                inStringCell = inCell && reader.GetAttribute("t") == ExcelDataTypes.CalculatedString;
            }
            else if (reader.Depth == 2 && inCell && IsSpreadsheetElement(reader, "v"))
            {
                var start = GetStartOffset(rowXml, reader, ref line, ref lineStart);
                if (!StartsAt(ref candidate, start) || (inStringCell && !HasNoContent(rowXml, candidate)))
                    continue;

                result ??= new StringBuilder(rowXml.Length);
                result.Append(rowXml, copiedUpTo, start - copiedUpTo);
                copiedUpTo = start + candidate.Length;
                candidate = candidate.NextMatch();
            }
        }

        return result?.Append(rowXml, copiedUpTo, rowXml.Length - copiedUpTo).ToString() ?? rowXml;
    }

    private static bool IsSpreadsheetElement(XmlReader reader, string localName) =>
        reader.LocalName == localName && reader.NamespaceURI == Schemas.SpreadsheetmlXmlMain;

    // The offset in the text of the '<' of the element that the reader is on. The reader counts lines, a line break being \r, \n or \r\n.
    private static int GetStartOffset(string text, IXmlLineInfo position, ref int line, ref int lineStart)
    {
        while (line < position.LineNumber)
        {
            var lineEnd = lineStart + text.AsSpan(lineStart).IndexOfAny('\r', '\n');
            lineStart = lineEnd + 1;
            if (text[lineEnd] == '\r' && lineStart < text.Length && text[lineStart] == '\n')
                lineStart++;
            line++;
        }

        // LinePosition points to the first character of the name, just after '<'.
        return lineStart + position.LinePosition - 2;
    }

    // Moves to the first match at or after the offset (the matches come in order) and tells whether it starts exactly there.
    private static bool StartsAt(ref Match candidate, int offset)
    {
        while (candidate.Success && candidate.Index < offset)
            candidate = candidate.NextMatch();

        return candidate.Success && candidate.Index == offset;
    }

    // nothing sits between the start tag and the end tag of the value that matched (the end tag is the last "</" in the match,
    // and the start tag cannot hold one: the pattern excludes '<' in its attributes)
    private static bool HasNoContent(string rowXml, Match value)
    {
        var endTag = rowXml.LastIndexOf("</", value.Index + value.Length - 1, value.Length, StringComparison.Ordinal);
        return rowXml[endTag - 1] == '>';
    }

    private static bool AllWithoutContent(string rowXml, Match first)
    {
        for (var value = first; value.Success; value = value.NextMatch())
        {
            if (!HasNoContent(rowXml, value))
                return false;
        }

        return true;
    }

    private XmlParserContext CreateRowParserContext()
    {
        var scope = RowScope;
        var names = new NameTable();
        var namespaces = new XmlNamespaceManager(names);
        namespaces.AddNamespace(string.Empty, scope.GetDefaultNamespace().NamespaceName);
        foreach (var declaration in GetPrefixDeclarations(scope))
            namespaces.AddNamespace(declaration.Name.LocalName, declaration.Value);

        return new XmlParserContext(names, namespaces, null, XmlSpace.None);
    }

    // a declaration of the template, e.g. on a row, that the output makes already: the same prefix bound to the same namespace
    private bool IsDeclaredByScope(XAttribute declaration)
    {
        var ns = declaration.Name.Namespace == XNamespace.Xmlns
            ? RowScope.GetNamespaceOfPrefix(declaration.Name.LocalName)
            : SpreadsheetNs;

        return ns?.NamespaceName == declaration.Value;
    }

    // the start tag of the scope has no '>' in it, XLinq escapes the ones of the values of the attributes
    private static int GetContentStart(string xml) => xml.IndexOf('>') + 1;

    private static int GetContentEnd(string xml) => xml.LastIndexOf("</", StringComparison.Ordinal);
}
