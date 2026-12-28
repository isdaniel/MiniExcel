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

using System.Xml.Linq;

namespace Apache.Luovell.OpenXml.Tests.Charts;

/// <summary>
/// Reads the sheet and chart parts of a workbook straight from the package
/// </summary>
internal sealed class ChartPackage : IDisposable
{
    internal static readonly XNamespace Spreadsheet = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
    internal static readonly XNamespace Chart = "http://schemas.openxmlformats.org/drawingml/2006/chart";
    internal static readonly XNamespace Drawing = "http://schemas.openxmlformats.org/drawingml/2006/main";
    private static readonly XNamespace DocumentRelationships = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
    private static readonly XNamespace PackageRelationships = "http://schemas.openxmlformats.org/package/2006/relationships";

    private readonly ZipArchive _archive;

    public ChartPackage(Stream stream)
    {
        stream.Position = 0;
        _archive = new ZipArchive(stream, ZipArchiveMode.Read, leaveOpen: true);
    }

    /// <summary>
    /// The relationship type of a sheet: "chartsheet" or "worksheet"
    /// </summary>
    public string SheetType(string sheetName) => SheetRelationship(sheetName).Type.Split('/').Last();

    /// <summary>
    /// The chart shown on a chart sheet
    /// </summary>
    public XElement ChartOf(string sheetName)
    {
        var sheetPath = SheetRelationship(sheetName).Path;
        var drawingPath = RelatedPaths(sheetPath).Single();
        var chartPath = RelatedPaths(drawingPath).Single();
        return Load(chartPath).Root!.Element(Chart + "chart")!;
    }

    public void Dispose() => _archive.Dispose();

    private (string Type, string Path) SheetRelationship(string sheetName)
    {
        var id = Load("xl/workbook.xml").Descendants(Spreadsheet + "sheet")
            .Single(s => (string?)s.Attribute("name") == sheetName)
            .Attribute(DocumentRelationships + "id")!.Value;

        var relationship = Relationships("xl/workbook.xml").Single(r => (string?)r.Attribute("Id") == id);
        return (relationship.Attribute("Type")!.Value, Resolve("xl/workbook.xml", relationship.Attribute("Target")!.Value));
    }

    private IEnumerable<string> RelatedPaths(string partPath)
        => Relationships(partPath).Select(r => Resolve(partPath, r.Attribute("Target")!.Value));

    private IEnumerable<XElement> Relationships(string partPath)
    {
        var directory = Path.GetDirectoryName(partPath)!.Replace('\\', '/');
        return Load($"{directory}/_rels/{Path.GetFileName(partPath)}.rels").Root!.Elements(PackageRelationships + "Relationship");
    }

    private static string Resolve(string sourcePath, string target)
    {
        if (target.StartsWith("/"))
            return target.Substring(1);

        var segments = Path.GetDirectoryName(sourcePath)!.Replace('\\', '/').Split('/').ToList();
        foreach (var segment in target.Split('/'))
        {
            if (segment == "..")
                segments.RemoveAt(segments.Count - 1);
            else
                segments.Add(segment);
        }

        return string.Join("/", segments);
    }

    private XDocument Load(string path)
    {
        using var stream = _archive.GetEntry(path)!.Open();
        return XDocument.Load(stream);
    }
}
