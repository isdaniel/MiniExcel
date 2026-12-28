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

using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Threading;
using System.Xml.Linq;

namespace Apache.Luovell
{
    internal sealed class MiniWordPackage
    {
        private const long MaxTemplateEntryBytes = 64L * 1024 * 1024;
        private const long MaxTemplateTotalBytes = 256L * 1024 * 1024;

        private static readonly XNamespace RelationshipsNamespace =
            "http://schemas.openxmlformats.org/package/2006/relationships";

        private static readonly XNamespace ContentTypesNamespace =
            "http://schemas.openxmlformats.org/package/2006/content-types";

        private readonly Dictionary<string, byte[]> _parts;
        private int _nextImageNumber;

        private MiniWordPackage(Dictionary<string, byte[]> parts)
        {
            _parts = parts;
            _nextImageNumber = parts.Keys
                .Where(x => x.StartsWith("word/media/", StringComparison.OrdinalIgnoreCase))
                .Select(GetImageNumber)
                .DefaultIfEmpty()
                .Max() + 1;
        }

        internal static MiniWordPackage Open(
            byte[] template,
            CancellationToken cancellationToken = default(CancellationToken),
            long maxEntryBytes = MaxTemplateEntryBytes,
            long maxTotalBytes = MaxTemplateTotalBytes)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var parts = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);
            var copyBuffer = new byte[81920];
            long totalBytes = 0;

            using (var stream = new MemoryStream(template))
            using (var archive = new ZipArchive(stream, ZipArchiveMode.Read, true))
            {
                foreach (var entry in archive.Entries)
                {
                    using (var entryStream = entry.Open())
                    using (var buffer = new MemoryStream())
                    {
                        long entryBytes = 0;
                        while (true)
                        {
                            cancellationToken.ThrowIfCancellationRequested();
                            var bytesRead = entryStream.Read(copyBuffer, 0, copyBuffer.Length);
                            if (bytesRead == 0)
                            {
                                break;
                            }

                            if (bytesRead > maxEntryBytes - entryBytes)
                            {
                                throw new InvalidDataException(
                                    $"DOCX template entry '{entry.FullName}' exceeds the uncompressed entry limit of {maxEntryBytes} bytes.");
                            }

                            if (bytesRead > maxTotalBytes - totalBytes)
                            {
                                throw new InvalidDataException(
                                    $"DOCX template exceeds the total uncompressed limit of {maxTotalBytes} bytes while reading '{entry.FullName}'.");
                            }

                            buffer.Write(copyBuffer, 0, bytesRead);
                            entryBytes += bytesRead;
                            totalBytes += bytesRead;
                        }

                        parts[NormalizePath(entry.FullName)] = buffer.ToArray();
                    }
                }
            }

            return new MiniWordPackage(parts);
        }

        internal MiniWordPart GetMainDocumentPart()
        {
            var rootRelationships = GetRelationships("_rels/.rels");
            var relationship = rootRelationships.Root?
                .Elements(RelationshipsNamespace + "Relationship")
                .FirstOrDefault(x =>
                    ((string)x.Attribute("Type"))?
                    .EndsWith("/officeDocument", StringComparison.Ordinal) == true);

            if (relationship == null)
            {
                throw new InvalidDataException("The package does not contain a main document part");
            }

            return GetPart(ResolveTarget(string.Empty, (string)relationship.Attribute("Target")));
        }

        internal IEnumerable<MiniWordPart> GetHeaderAndFooterParts(MiniWordPart mainPart)
        {
            var documentRelationships = GetPartRelationships(mainPart);
            foreach (var relationship in documentRelationships.Root?
                         .Elements(RelationshipsNamespace + "Relationship") ??
                     Enumerable.Empty<XElement>())
            {
                var type = (string)relationship.Attribute("Type");
                if (type == null ||
                    (!type.EndsWith("/header", StringComparison.Ordinal) &&
                     !type.EndsWith("/footer", StringComparison.Ordinal)))
                {
                    continue;
                }

                var target = (string)relationship.Attribute("Target");
                if (target == null)
                {
                    continue;
                }

                yield return GetPart(ResolveTarget(GetDirectory(mainPart.Path), target));
            }
        }

        internal string AddImage(MiniWordPart part, MiniWordPicture picture, byte[] data)
        {
            var extension = GetImageExtension(picture.Extension);
            string path;

            do
            {
                path = "word/media/image" + _nextImageNumber++ + "." + extension;
            }
            while (_parts.ContainsKey(path));

            _parts[path] = data;
            AddContentType(extension, GetImageContentType(extension));
            return AddRelationship(
                part,
                part.OfficeRelationshipNamespace.ToString() + "/image",
                ResolveRelationshipTarget(GetDirectory(part.Path), path),
                false);
        }

        internal string AddHyperlink(MiniWordPart part, string url)
        {
            return AddRelationship(
                part,
                part.OfficeRelationshipNamespace.ToString() + "/hyperlink",
                url,
                true);
        }

        internal long GetNextDrawingId(MiniWordPart part)
        {
            return part.Document
                       .Descendants()
                       .Where(x => x.Name.LocalName == "docPr")
                       .Select(x => (long?)x.Attribute("id"))
                       .DefaultIfEmpty()
                       .Max() + 1 ??
                   1;
        }

        internal void Save(Stream output)
        {
            using (var archive = new ZipArchive(output, ZipArchiveMode.Create, true))
            {
                foreach (var part in _parts.OrderBy(x => x.Key, StringComparer.Ordinal))
                {
                    var entry = archive.CreateEntry(part.Key, CompressionLevel.Optimal);
                    using (var stream = entry.Open())
                    {
                        stream.Write(part.Value, 0, part.Value.Length);
                    }
                }
            }
        }

        internal void UpdatePart(MiniWordPart part)
        {
            using (var stream = new MemoryStream())
            {
                part.Document.Save(stream, SaveOptions.DisableFormatting);
                _parts[part.Path] = stream.ToArray();
            }
        }

        private MiniWordPart GetPart(string path)
        {
            byte[] data;
            if (!_parts.TryGetValue(path, out data))
            {
                throw new InvalidDataException("The package part '" + path + "' was not found");
            }

            using (var stream = new MemoryStream(data))
            {
                return new MiniWordPart(path, XDocument.Load(stream));
            }
        }

        private XDocument GetRelationships(string path)
        {
            byte[] data;
            if (!_parts.TryGetValue(path, out data))
            {
                return CreateRelationships(path);
            }

            using (var stream = new MemoryStream(data))
            {
                return XDocument.Load(stream);
            }
        }

        private XDocument GetPartRelationships(MiniWordPart part)
        {
            var path = GetRelationshipsPath(part.Path);
            var relationships = GetRelationships(path);
            part.RelationshipsPath = path;
            part.Relationships = relationships;
            return relationships;
        }

        private string AddRelationship(
            MiniWordPart part,
            string type,
            string target,
            bool external)
        {
            var relationships = GetPartRelationships(part);
            var ids = relationships.Root
                .Elements(RelationshipsNamespace + "Relationship")
                .Select(x => (string)x.Attribute("Id"))
                .Where(x => x != null)
                .Select(ParseRelationshipNumber)
                .ToList();

            var id = "rId" + (ids.DefaultIfEmpty(0).Max() + 1);
            var relationship = new XElement(
                RelationshipsNamespace + "Relationship",
                new XAttribute("Type", type),
                new XAttribute("Target", target),
                new XAttribute("Id", id));

            if (external)
            {
                relationship.Add(new XAttribute("TargetMode", "External"));
            }

            relationships.Root.Add(relationship);
            UpdateRelationships(part);
            return id;
        }

        private void UpdateRelationships(MiniWordPart part)
        {
            using (var stream = new MemoryStream())
            {
                part.Relationships.Save(stream, SaveOptions.DisableFormatting);
                _parts[part.RelationshipsPath] = stream.ToArray();
            }
        }

        private XDocument CreateRelationships(string path)
        {
            var document = new XDocument(
                new XElement(RelationshipsNamespace + "Relationships"));

            using (var stream = new MemoryStream())
            {
                document.Save(stream, SaveOptions.DisableFormatting);
                _parts[path] = stream.ToArray();
            }

            return document;
        }

        private void AddContentType(string extension, string contentType)
        {
            const string contentTypesPath = "[Content_Types].xml";
            byte[] data;
            if (!_parts.TryGetValue(contentTypesPath, out data))
            {
                throw new InvalidDataException("The package content types part is missing");
            }

            XDocument document;
            using (var stream = new MemoryStream(data))
            {
                document = XDocument.Load(stream);
            }

            var exists = document.Root?
                .Elements(ContentTypesNamespace + "Default")
                .Any(x => string.Equals(
                    (string)x.Attribute("Extension"),
                    extension,
                    StringComparison.OrdinalIgnoreCase)) == true;

            if (!exists)
            {
                document.Root.Add(new XElement(
                    ContentTypesNamespace + "Default",
                    new XAttribute("Extension", extension),
                    new XAttribute("ContentType", contentType)));
            }

            using (var output = new MemoryStream())
            {
                document.Save(output, SaveOptions.DisableFormatting);
                _parts[contentTypesPath] = output.ToArray();
            }
        }

        private static int GetImageNumber(string path)
        {
            var name = Path.GetFileNameWithoutExtension(path);
            return int.TryParse(
                name.StartsWith("image", StringComparison.OrdinalIgnoreCase)
                    ? name.Substring(5)
                    : string.Empty,
                out var value)
                ? value
                : 0;
        }

        private static int ParseRelationshipNumber(string id)
        {
            return int.TryParse(
                id.StartsWith("rId", StringComparison.OrdinalIgnoreCase)
                    ? id.Substring(3)
                    : string.Empty,
                out var value)
                ? value
                : 0;
        }

        private static string GetImageExtension(string extension)
        {
            var value = (extension ?? string.Empty).Trim().TrimStart('.').ToLowerInvariant();
            switch (value)
            {
                case "bmp":
                case "emf":
                case "gif":
                case "ico":
                case "icon":
                case "jpeg":
                case "jpg":
                case "pcx":
                case "png":
                case "svg":
                case "tiff":
                case "tif":
                case "wmf":
                    if (value == "jpeg")
                    {
                        return "jpg";
                    }

                    if (value == "tif")
                    {
                        return "tiff";
                    }

                    return value == "icon" ? "ico" : value;
                default:
                    throw new NotSupportedException(extension + " is not supported");
            }
        }

        private static string GetImageContentType(string extension)
        {
            switch (extension)
            {
                case "bmp": return "image/bmp";
                case "emf": return "image/x-emf";
                case "gif": return "image/gif";
                case "ico": return "image/x-icon";
                case "jpg": return "image/jpeg";
                case "pcx": return "image/x-pcx";
                case "png": return "image/png";
                case "svg": return "image/svg+xml";
                case "tiff": return "image/tiff";
                case "wmf": return "image/x-wmf";
                default: throw new NotSupportedException(extension + " is not supported");
            }
        }

        private static string GetRelationshipsPath(string partPath)
        {
            var directory = GetDirectory(partPath);
            var name = partPath.Substring(directory.Length);
            return directory + "_rels/" + name + ".rels";
        }

        private static string ResolveTarget(string baseDirectory, string target)
        {
            if (target == null)
            {
                throw new InvalidDataException("The package relationship target is missing");
            }

            var path = target.StartsWith("/", StringComparison.Ordinal)
                ? target
                : baseDirectory + target;
            var parts = path
                .TrimStart('/')
                .Replace('\\', '/')
                .Split(new[] { '/' }, StringSplitOptions.RemoveEmptyEntries)
                .ToList();

            for (var i = 0; i < parts.Count;)
            {
                if (parts[i] == ".")
                {
                    parts.RemoveAt(i);
                }
                else if (parts[i] == ".." && i > 0)
                {
                    parts.RemoveAt(i);
                    parts.RemoveAt(i - 1);
                    i--;
                }
                else
                {
                    i++;
                }
            }

            return string.Join("/", parts);
        }

        private static string ResolveRelationshipTarget(string sourceDirectory, string target)
        {
            var sourceParts = sourceDirectory
                .Split(new[] { '/' }, StringSplitOptions.RemoveEmptyEntries)
                .ToList();
            var targetParts = target
                .Split(new[] { '/' }, StringSplitOptions.RemoveEmptyEntries)
                .ToList();
            var common = 0;

            while (common < sourceParts.Count &&
                   common < targetParts.Count &&
                   sourceParts[common] == targetParts[common])
            {
                common++;
            }

            var segments = Enumerable.Repeat("..", sourceParts.Count - common)
                .Concat(targetParts.Skip(common));
            return string.Join("/", segments);
        }

        private static string GetDirectory(string path)
        {
            var index = path.LastIndexOf('/');
            return index < 0 ? string.Empty : path.Substring(0, index + 1);
        }

        private static string NormalizePath(string path)
        {
            return path.Replace('\\', '/').TrimStart('/');
        }
    }

    internal sealed class MiniWordPart
    {
        private static readonly XNamespace StrictWordNamespace =
            "http://purl.oclc.org/ooxml/wordprocessingml/main";

        internal MiniWordPart(string path, XDocument document)
        {
            Path = path;
            Document = document;
            WordNamespace = document.Root?.Name.Namespace ??
                            "http://schemas.openxmlformats.org/wordprocessingml/2006/main";
            IsStrict = WordNamespace == StrictWordNamespace;
        }

        internal string Path { get; }
        internal XDocument Document { get; }
        internal string RelationshipsPath { get; set; }
        internal XDocument Relationships { get; set; }
        internal XNamespace WordNamespace { get; }
        internal bool IsStrict { get; }
        internal XNamespace OfficeRelationshipNamespace =>
            IsStrict
                ? "http://purl.oclc.org/ooxml/officeDocument/relationships"
                : "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
        internal XNamespace DrawingNamespace =>
            IsStrict
                ? "http://purl.oclc.org/ooxml/drawingml/wordprocessingDrawing"
                : "http://schemas.openxmlformats.org/drawingml/2006/wordprocessingDrawing";
        internal XNamespace DrawingMainNamespace =>
            IsStrict
                ? "http://purl.oclc.org/ooxml/drawingml/main"
                : "http://schemas.openxmlformats.org/drawingml/2006/main";
        internal XNamespace PictureNamespace =>
            IsStrict
                ? "http://purl.oclc.org/ooxml/drawingml/picture"
                : "http://schemas.openxmlformats.org/drawingml/2006/picture";
    }
}
