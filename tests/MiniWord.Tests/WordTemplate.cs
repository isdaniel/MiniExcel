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

using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;

namespace Apache.Luovell.Tests.Word;

internal static class WordTemplate
{
    public static byte[] Create(params OpenXmlElement[] content)
    {
        using var stream = new MemoryStream();
        using (var document = WordprocessingDocument.Create(stream, WordprocessingDocumentType.Document))
        {
            var main = document.AddMainDocumentPart();
            main.Document = new Document(new Body(content));
        }
        return stream.ToArray();
    }

    public static Paragraph Paragraph(string text) => new(new Run(new Text(text)
    {
        Space = SpaceProcessingModeValues.Preserve
    }));

    public static async Task<byte[]> Render(byte[] template, object values, bool useAsync)
    {
        using var output = new MemoryStream();
        if (useAsync)
            await Apache.Luovell.MiniWord.SaveAsByTemplateAsync(output, template, values);
        else
            Apache.Luovell.MiniWord.SaveAsByTemplate(output, template, values);
        return output.ToArray();
    }
}
