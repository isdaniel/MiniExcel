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

using System.Text;
using Xunit;

// Not Apache.Luovell.Pdf.Tests: Apache.Luovell.Pdf is the name of the unified entry class (#1624), and a namespace
// cannot share its name. Apache.Luovell.Tests.Common is the namespace of the shared test helpers.
namespace Apache.Luovell.Tests.Pdf;

/// <summary>
/// A starting point for tests of MiniPdf. The assembly lets this project see its internal types
/// (<c>InternalsVisibleTo MiniPdf.Tests</c> in MiniPdf.csproj), so a test can build a document directly and does not
/// need an Office file. Tests that convert xlsx or docx files can use the files in tests/data.
/// </summary>
public class PdfDocumentSmokeTests
{
    [Fact]
    public void ADocumentWithTextIsWrittenAsAPdfFile()
    {
        using var document = new PdfDocument();
        document.AddPage().AddText("Hello Luovell", 72, 720);

        var bytes = document.ToArray();

        var text = Encoding.ASCII.GetString(bytes);
        Assert.StartsWith("%PDF-", text);
        Assert.Contains("%%EOF", text);
        Assert.Single(document.Pages);
    }
}
