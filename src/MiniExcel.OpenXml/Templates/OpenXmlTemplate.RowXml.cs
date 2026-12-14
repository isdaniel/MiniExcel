namespace MiniExcelLib.OpenXml.Templates;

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
