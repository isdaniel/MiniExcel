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
using W = DocumentFormat.OpenXml.Wordprocessing;

namespace MiniWordTests;

internal static class WordFixture
{
    public static readonly string[] FileNames =
    [
        "TestBasicFill.docx",
        "TestBasicImage.docx",
        "TestDemo02.docx",
        "TestDemo04.docx",
        "TestExpenseDemo.docx",
        "TestForeachInTablesDemo.docx",
        "TestForeachInTablesWithIfStatementDemo.docx",
        "TestIfStatement.docx",
        "TestIssue11.docx",
        "TestIssue17.docx",
        "TestIssue18.docx",
        "TestIssue37.docx",
        "TestIssue47.docx"
    ];

    public static string Create(string fileName)
    {
        var path = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.docx");
        using var stream = File.Create(path);
        using var document = WordprocessingDocument.Create(
            stream,
            WordprocessingDocumentType.Document,
            true);
        var main = document.AddMainDocumentPart();
        main.Document = new Document(new Body(GetContent(fileName)));
        return path;
    }

    private static OpenXmlElement[] GetContent(string fileName) => fileName switch
    {
        "TestBasicFill.docx" =>
        [
            SplitParagraph("{{Company_Name}}", " ", "{{APP}}", " Account Data"),
            Paragraph("Name {{Name}}"),
            Paragraph("CreateDate {{CreateDate}}"),
            Paragraph("VIP {{VIP}}"),
            Paragraph("Points {{Points}}"),
            Paragraph("{{Name}} has {{Points}} points")
        ],
        "TestBasicImage.docx" => [Paragraph("{{Logo}}")],
        "TestDemo02.docx" =>
        [
            Paragraph("{{Image}}"),
            Paragraph("{{FullName}}"),
            Paragraph("{{Title}}"),
            Paragraph("Phone: {{Phone}}"),
            Paragraph("Birthday: {{Birthday}}"),
            Paragraph("Mail: {{Mail}}"),
            Paragraph("Address: {{Address}}"),
            Paragraph("Education {{Education}} {{Major}}"),
            Paragraph("Skills {{Skills}}"),
            Paragraph("Favorites {{Favorites}}"),
            Paragraph("Experiences {{Experiences}}")
        ],
        "TestDemo04.docx" =>
        [
            Paragraph("Replace test documents."),
            Paragraph("{{title}}"),
            Paragraph("AA{{title}}"),
            Paragraph("{{title}}AA"),
            SplitParagraph("{", "{ti", "tle}}"),
            Paragraph("The following cannot be replaced successfully: {{title}}")
        ],
        "TestExpenseDemo.docx" =>
        [
            Paragraph("TRAVEL EXPENSES"),
            Table(
                ["Name", "{{Name}}"],
                ["Department", "{{Department}}"],
                ["Total Amount", "{{Total_Amount}}"],
                ["Date", "{{StartDate}} – {{EndDate}}"],
                ["Approved", "{{Approved}}"],
                ["Purpose", "{{Purpose}}"]),
            Table(
                ["Trip Hours", "Start Date", "End Date", "How spent", "Photos"],
                ["{{TripHs.sDate}}", "{{TripHs.eDate}}", "{{TripHs.How}}", "{{TripHs.How}}", "{{TripHs.Photo}}"])
        ],
        "TestForeachInTablesDemo.docx" =>
        [
            Paragraph("TRAVEL EXPENSES"),
            Table(
                ["Trip Hours", "Start Date", "End Date", "How spent", "Photos"],
                ["{{TripHs.sDate}}", "{{TripHs.eDate}}", "{{TripHs.How}}", "{{TripHs.How}}",
                    "{{foreach{{TripHs.Details.Text}} way to the {{TripHs.Details.Value}}endforeach}}"])
        ],
        "TestForeachInTablesWithIfStatementDemo.docx" =>
        [
            Paragraph("TRAVEL EXPENSES"),
            Table(
                ["Trip Hours", "Start Date", "End Date", "How spent", "Photos"],
                ["{{TripHs.sDate}}", "{{TripHs.eDate}}", "{{TripHs.How}}", "{{TripHs.How}}",
                    "{{foreach{{if({{TripHs.Details.Text}},==,Air)if{{TripHs.Details.Text}} way to the {{TripHs.Details.Value}}endif}}{{if({{TripHs.Details.Text}},==,Hotel)if{{TripHs.Details.Text}} way to the {{TripHs.Details.Value}}endif}}endforeach}}"])
        ],
        "TestIfStatement.docx" =>
        [
            Paragraph("{{if({{Company_Name}},==,MiniSofteware)ifFirst if chosen: {{Company_Name}} endif}}"),
            Paragraph("{{if({{Company_Name}},==,MaxiSoftware)ifSecond if chosen: {{Company_Name}} endif}}"),
            Paragraph("{{if({{Points}},>=,100)ifPoints are greater than 100 endif}}"),
            Paragraph("{{if({{CreateDate}},>,2020-12-31)ifCreateDate is not less than 2021 endif}}"),
            Paragraph("{{if({{CreateDate}},<=,2020-12-31)ifCreateDate is not greater than 2021 endif}}")
        ],
        "TestIssue11.docx" => [Table(["Managers", "{{managers}}"], ["Employees", "{{employees}}"])],
        "TestIssue17.docx" =>
        [
            Paragraph("{{Content}}"),
            Paragraph("{{Content2}}")
        ],
        "TestIssue18.docx" =>
        [
            Paragraph("{{title}}"),
            Table(["managers", "name", "department"], ["", "{{managers.name}}", "{{managers.department}}"]),
            Table(["employees", "name", "department"], ["", "{{employees.name}}", "{{employees.department}}"])
        ],
        "TestIssue37.docx" =>
        [
            new Paragraph(
                Run("{{Co"),
                Run("ntent}} "),
                Run("is "),
                StyledRun("red", "FF0000"),
                StyledRun(" ", "FF0000"),
                StyledRun("{{Co", "FF0000", HighlightColorValues.Yellow),
                StyledRun("ntent", "00B050", HighlightColorValues.Yellow),
                StyledRun("}}", "FF0000", HighlightColorValues.Yellow)),
            new Paragraph(),
            new Paragraph(
                Run("{{Content2}"),
                Run("}"))
        ],
        "TestIssue47.docx" =>
        [
            Table(
                ["项目", "描述", "数量", "单价", "折扣", "税率", "税额"],
                ["{{line.spc}}", "{{line.desc}}", "{{line.qty}}", "{{line.up}}", "1", "{{line.tax_rate}}", "{{line.tax_amount}}"])
        ],
        _ => throw new ArgumentOutOfRangeException(nameof(fileName))
    };

    private static Paragraph Paragraph(string text) =>
        new(        new Run(new Text(text)));

    private static Paragraph SplitParagraph(params string[] parts) =>
        new(parts.Select(part =>
            (OpenXmlElement)new Run(new Text(part)
            {
                Space = part != part.Trim() ? SpaceProcessingModeValues.Preserve : null
            })).ToArray());

    private static Run Run(string text) =>
        new(new Text(text) { Space = SpaceProcessingModeValues.Preserve });

    private static Run StyledRun(
        string text,
        string color,
        HighlightColorValues? highlight = null)
    {
        var properties = new RunProperties(new Color { Val = color });
        if (highlight is not null)
            properties.Append(new Highlight { Val = highlight });

        return new Run(
            properties,
            new Text(text) { Space = SpaceProcessingModeValues.Preserve });
    }

    private static Table Table(params string[][] rows) =>
        new(rows.Select(values =>
            (OpenXmlElement)new TableRow(values.Select(value =>
                (OpenXmlElement)new TableCell(Paragraph(value))).ToArray())).ToArray());
}
