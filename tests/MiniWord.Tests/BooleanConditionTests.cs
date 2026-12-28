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

namespace Apache.Luovell.Tests.Word;

public class BooleanConditionTests
{
    public static IEnumerable<object[]> BooleanCases()
    {
        foreach (var useAsync in new[] { false, true })
        foreach (var multiParagraph in new[] { false, true })
        foreach (var value in new[] { false, true })
        foreach (var literal in new[] { "true", "false", "True", "False" })
        foreach (var comparison in new[] { "==", "!=" })
            yield return new object[] { value, literal, comparison, multiParagraph, useAsync };
    }

    [Theory]
    [MemberData(nameof(BooleanCases))]
    public async Task BooleanComparisonsChooseTheMatchingContent(
        bool value, string literal, string comparison, bool multiParagraph, bool useAsync)
    {
        var template = multiParagraph
            ? WordTemplate.Create(WordTemplate.Paragraph($"@if Value {comparison} {literal}"),
                WordTemplate.Paragraph("matched"), WordTemplate.Paragraph("@endif"))
            : WordTemplate.Create(WordTemplate.Paragraph(
                "{{if({{Value}}," + comparison + "," + literal + ")ifmatchedendif}}"));
        var bytes = await WordTemplate.Render(template, new { Value = value }, useAsync);
        using var stream = new MemoryStream(bytes);
        using var document = WordprocessingDocument.Open(stream, false);
        var expected = comparison == "==" ? value == bool.Parse(literal) : value != bool.Parse(literal);
        Assert.Equal(expected ? "matched" : "", document.MainDocumentPart!.Document.InnerText);
    }

    [Fact]
    public async Task FalseComparedWithNullLiteralKeepsParagraph()
    {
        var template = WordTemplate.Create(WordTemplate.Paragraph("@if Disolved != NULL"),
            WordTemplate.Paragraph("matched"), WordTemplate.Paragraph("@endif"));
        var bytes = await WordTemplate.Render(template, new { Disolved = false }, true);
        using var stream = new MemoryStream(bytes);
        using var document = WordprocessingDocument.Open(stream, false);
        Assert.Equal("matched", document.MainDocumentPart!.Document.InnerText);
    }

    [Theory]
    [InlineData(false, "!=", "NULL", true)]
    [InlineData(false, "==", "NULL", false)]
    [InlineData(12, "==", "12", true)]
    [InlineData(12, ">", "10", true)]
    [InlineData(12, "<", "10", false)]
    [InlineData("Jack", "==", "Jack", true)]
    [InlineData("Jack", "==", "jack", false)]
    [InlineData("Jack", "!=", "jack", true)]
    [InlineData("2021-01-02", ">", "2021-01-01", true)]
    public async Task OtherConditionTypesKeepTheirComparisonRules(object value, string comparison, string literal, bool matches)
    {
        var template = WordTemplate.Create(WordTemplate.Paragraph(
            "{{if({{Value}}," + comparison + "," + literal + ")ifmatchedendif}}"));
        var bytes = await WordTemplate.Render(template, new { Value = value }, false);
        using var stream = new MemoryStream(bytes);
        using var document = WordprocessingDocument.Open(stream, false);
        Assert.Equal(matches ? "matched" : "", document.MainDocumentPart!.Document.InnerText);
    }
}
