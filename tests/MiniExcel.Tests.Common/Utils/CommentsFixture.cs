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

using ClosedXML.Excel;
using System.IO.Compression;

namespace Apache.Luovell.Tests.Common.Utils;

public static class CommentsFixture
{
    private const string RelationshipsNamespace =
        "http://schemas.openxmlformats.org/package/2006/relationships";
    private const string ThreadedRelationship =
        "http://schemas.microsoft.com/office/2017/10/relationships/threadedComment";

    public static string Create()
    {
        var path = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.xlsx");
        using (var workbook = new XLWorkbook())
        {
            for (var index = 1; index <= 4; index++)
                workbook.AddWorksheet($"sheet{index}");
            workbook.SaveAs(path);
        }

        using var archive = ZipFile.Open(path, ZipArchiveMode.Update);
        WriteEntry(archive, "xl/persons/person.xml",
            """
            <x18tc:personList xmlns:x18tc="http://schemas.microsoft.com/office/spreadsheetml/2018/threadedcomments">
              <x18tc:person displayName="John Doe" id="{cb8b42e9-e059-4d6b-b054-b1437d6cf7cd}" providerId="google-sheets"/>
              <x18tc:person displayName="Mary Sue" id="{eaf7fda0-61e5-4210-9faa-da7028ea718a}" providerId="AD"/>
            </x18tc:personList>
            """);

        AddThreadedComments(
            archive,
            1,
            """
            <x18tc:threadedComment ref="B3" dT="2026-03-21T12:07:24" personId="{cb8b42e9-e059-4d6b-b054-b1437d6cf7cd}" id="{8d44beaf-9259-4d6a-8559-58427a76727b}"><x18tc:text>this is a comment</x18tc:text></x18tc:threadedComment>
            <x18tc:threadedComment ref="B3" dT="2026-03-21T21:17:45" personId="{eaf7fda0-61e5-4210-9faa-da7028ea718a}" id="{dfb1d4cd-7f1f-42ae-9f61-330f03f0b9ad}" parentId="{8d44beaf-9259-4d6a-8559-58427a76727b}"><x18tc:text>this is a reply</x18tc:text></x18tc:threadedComment>
            <x18tc:threadedComment ref="B3" dT="2026-03-21T21:20:03" personId="{cb8b42e9-e059-4d6b-b054-b1437d6cf7cd}" id="{d99bde2c-3df5-4300-a12e-2cc3b831c5dd}" parentId="{8d44beaf-9259-4d6a-8559-58427a76727b}"><x18tc:text>this is another reply</x18tc:text></x18tc:threadedComment>
            <x18tc:threadedComment ref="E2" dT="2026-03-21T21:35:17" personId="{eaf7fda0-61e5-4210-9faa-da7028ea718a}" id="{0fdf4b1e-0d47-4717-9dd5-c9fc731b0ad6}"><x18tc:text>this is a separate comment</x18tc:text></x18tc:threadedComment>
            """,
            Notes1);
        AddThreadedComments(
            archive,
            2,
            """
            <x18tc:threadedComment ref="A3" dT="2026-03-21T12:08:22" personId="{cb8b42e9-e059-4d6b-b054-b1437d6cf7cd}" id="{597d85de-079d-4129-8ebb-e6a9666c1c31}"><x18tc:text>this is a comment on another sheet</x18tc:text></x18tc:threadedComment>
            """,
            Notes2);
        EnsureEmptyRelationships(archive, 3);
        AddThreadedComments(
            archive,
            4,
            """
            <x18tc:threadedComment ref="D2" dT="2026-03-21T12:34:24" personId="{cb8b42e9-e059-4d6b-b054-b1437d6cf7cd}" id="{cc210736-0fae-4525-aa57-df776a5548fa}" done="1"><x18tc:text>this thread will be resolved</x18tc:text></x18tc:threadedComment>
            <x18tc:threadedComment ref="D2" dT="2026-03-21T21:20:55" personId="{eaf7fda0-61e5-4210-9faa-da7028ea718a}" id="{f4863ec3-3a84-453a-88a7-ed634a96dd18}" parentId="{cc210736-0fae-4525-aa57-df776a5548fa}"><x18tc:text>ok</x18tc:text></x18tc:threadedComment>
            """,
            null);
        return path;
    }

    private static void AddThreadedComments(
        ZipArchive archive,
        int sheet,
        string comments,
        string? notes)
    {
        WriteEntry(
            archive,
            $"xl/threadedComments/threadedComment{sheet}.xml",
            $"""
            <x18tc:ThreadedComments xmlns:x18tc="http://schemas.microsoft.com/office/spreadsheetml/2018/threadedcomments">
            {comments}
            </x18tc:ThreadedComments>
            """);

        var relationships = $"""
            <Relationships xmlns="{RelationshipsNamespace}">
              <Relationship Id="thread" Type="{ThreadedRelationship}" Target="../threadedComments/threadedComment{sheet}.xml"/>
            """;
        if (notes is not null)
        {
            relationships += $"""
                  <Relationship Id="notes" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/comments" Target="../comments{sheet}.xml"/>
                """;
            WriteEntry(archive, $"xl/comments{sheet}.xml", notes);
        }
        relationships += "</Relationships>";
        WriteEntry(archive, $"xl/worksheets/_rels/sheet{sheet}.xml.rels", relationships);
    }

    private static void EnsureEmptyRelationships(ZipArchive archive, int sheet) =>
        WriteEntry(
            archive,
            $"xl/worksheets/_rels/sheet{sheet}.xml.rels",
            $"<Relationships xmlns=\"{RelationshipsNamespace}\"/>");

    private static void WriteEntry(ZipArchive archive, string path, string content)
    {
        archive.GetEntry(path)?.Delete();
        using var writer = new StreamWriter(archive.CreateEntry(path).Open());
        writer.Write(content);
    }

    private const string Notes1 =
        """
        <comments xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main" xmlns:xr="http://schemas.microsoft.com/office/spreadsheetml/2014/revision">
          <authors><author/><author>local user</author></authors>
          <commentList>
            <comment ref="D6" authorId="0" xr:uid="{00000000-0006-0000-0000-000001000000}"><text><t>this is a simple note</t></text></comment>
            <comment ref="G10" authorId="1" xr:uid="{4e01653b-66e0-48be-9390-2bddb28a7255}"><text><t>local user:</t><t>
        this is a note from someone else</t></text></comment>
          </commentList>
        </comments>
        """;

    private const string Notes2 =
        """
        <comments xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main" xmlns:xr="http://schemas.microsoft.com/office/spreadsheetml/2014/revision">
          <authors><author/></authors>
          <commentList>
            <comment ref="B11" authorId="0" xr:uid="{00000000-0006-0000-0100-000001000000}"><text><t>this is a note on another sheet</t></text></comment>
          </commentList>
        </comments>
        """;
}
