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

using DocumentFormat.OpenXml.Packaging;
using Xunit;

// Not Apache.Luovell.Word.Tests: Apache.Luovell.Word is the name of the unified entry class (#1624), and a namespace
// cannot share its name. Apache.Luovell.Tests.Common is the namespace of the shared test helpers.
namespace Apache.Luovell.Tests.Word;

/// <summary>
/// A starting point for tests of the Word templates. Build a template with <see cref="WordTemplate"/>, render it
/// with the sync or the async entry point, then open the result with the Open XML SDK and assert on the document.
/// </summary>
public class TemplateSmokeTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task PlaceholdersAreReplacedWithTheValues(bool useAsync)
    {
        var template = WordTemplate.Create(WordTemplate.Paragraph("Hello {{Name}}"));

        var bytes = await WordTemplate.Render(template, new { Name = "Luovell" }, useAsync);

        using var stream = new MemoryStream(bytes);
        using var document = WordprocessingDocument.Open(stream, false);
        Assert.Equal("Hello Luovell", document.MainDocumentPart!.Document.InnerText);
    }
}
