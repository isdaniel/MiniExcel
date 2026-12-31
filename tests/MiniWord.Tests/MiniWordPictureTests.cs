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
using DocumentFormat.OpenXml.Wordprocessing;
using Apache.Luovell.Common.Enums;
using MiniWordTests;
using Xunit;
using A = DocumentFormat.OpenXml.Drawing;
using DW = DocumentFormat.OpenXml.Drawing.Wordprocessing;

namespace Apache.Luovell.Tests.Word;

public class MiniWordPictureTests
{
    private static readonly string PngPath = PathHelper.GetFile("demo01.png");

    [Fact]
    public void OmittedDimensionsKeepSmallPicturesAtOriginalSizeForPathsAndBytes()
    {
        AssertSize(Assert.Single(Render(new MiniWordPicture(PngPath))), 280, 186);
        var bytes = File.ReadAllBytes(PngPath);
        AssertSize(Assert.Single(Render(new MiniWordPicture(bytes, Extension.Png))), 280, 186);
    }

    [Fact]
    public void LargePicturesScaleToTheDefaultWidthOnlyWhenBothDimensionsAreAutomatic()
    {
        // JPEG frame header for a 4000 x 3000 photo.
        byte[] jpeg = [0xFF, 0xD8, 0xFF, 0xC0, 0, 11, 8, 0x0B, 0xB8, 0x0F, 0xA0, 1, 1, 0x11, 0];
        var pictures = new[]
        {
            new MiniWordPicture(jpeg, Extension.Jpeg),
            new MiniWordPicture(jpeg, Extension.Jpeg, width: 800),
            new MiniWordPicture(jpeg, Extension.Jpeg, height: 600)
        };

        Assert.Collection(Render(pictures),
            drawing => AssertSize(drawing, 400, 300),
            drawing => AssertSize(drawing, 800, 600),
            drawing => AssertSize(drawing, 800, 600));
    }

    [Fact]
    public void CollectionScalesEachPictureAndKeepsItsWrappingType()
    {
        var pictures = new[]
        {
            new MiniWordPicture(PngPath, width: 420),
            new MiniWordPicture(File.ReadAllBytes(PngPath), Extension.Png, height: 93)
            {
                WrappingType = MiniWordPictureWrappingType.Anchor
            }
        };

        var drawings = Render(pictures);

        Assert.Equal(2, drawings.Length);
        Assert.IsType<DW.Inline>(drawings[0].FirstChild);
        AssertSize(drawings[0], 420, 279);
        Assert.IsType<DW.Anchor>(drawings[1].FirstChild);
        AssertSize(drawings[1], 140, 93);
    }

    [Fact]
    public void ExplicitDimensionsOverrideTheAspectRatioIncludingTheOldDefaults()
    {
        AssertSize(Assert.Single(Render(new MiniWordPicture(PngPath, 400, 400))), 400, 400);
        var picture = new MiniWordPicture(File.ReadAllBytes(PngPath), Extension.Png, 123, 45);
        AssertSize(Assert.Single(Render(picture)), 123, 45);
    }

    [Fact]
    public void ScalingRoundsToDrawingUnitsInsteadOfWholePixels()
    {
        var drawing = Assert.Single(Render(new MiniWordPicture(PngPath, width: 1)));
        var frame = Assert.Single(drawing.Descendants<DW.Extent>());
        Assert.Equal(9525L, frame.Cx!.Value);
        Assert.Equal(6327L, frame.Cy!.Value); // 9525 * 186 / 280
    }

    [Fact]
    public void ReadsJpegWithoutAnAppMarker()
    {
        byte[] jpeg = [0xFF, 0xD8, 0xFF, 0xC0, 0, 11, 8, 0, 32, 0, 64, 1, 1, 0x11, 0];
        AssertSize(Assert.Single(Render(new MiniWordPicture(jpeg, Extension.Jpeg))), 64, 32);
    }

    [Fact]
    public void ReusingPictureHonorsNewDataAndPropertyValues()
    {
        var picture = new MiniWordPicture(File.ReadAllBytes(PngPath), Extension.Png) { Width = 140L };
        AssertSize(Assert.Single(Render(picture)), 140, 93);

        picture.Bytes = File.ReadAllBytes(PathHelper.GetFile("DemoLogo.png"));
        picture.Width = 50L;
        AssertSize(Assert.Single(Render(picture)), 50, 50);
    }

    [Fact]
    public void UnreadableDimensionsFallBackOnlyForMissingSides()
    {
        byte[] truncated = [137, 80, 78, 71, 13, 10, 26, 10];
        var pictures = new[]
        {
            new MiniWordPicture(truncated, Extension.Png),
            new MiniWordPicture(truncated, Extension.Png, width: 90),
            new MiniWordPicture(truncated, Extension.Png, height: 50),
            new MiniWordPicture(truncated, Extension.Png, 100, 60)
        };

        Assert.Collection(Render(pictures),
            drawing => AssertSize(drawing, 400, 400),
            drawing => AssertSize(drawing, 90, 400),
            drawing => AssertSize(drawing, 400, 50),
            drawing => AssertSize(drawing, 100, 60));
    }

    private static Drawing[] Render(object value)
    {
        var template = WordTemplate.Create(WordTemplate.Paragraph("{{photo}}"));
        using var output = new MemoryStream();
        MiniWord.SaveAsByTemplate(output, template, new Dictionary<string, object> { ["photo"] = value });
        output.Position = 0;
        using var result = WordprocessingDocument.Open(output, false);
        return result.MainDocumentPart!.Document.Descendants<Drawing>().ToArray();
    }

    private static void AssertSize(Drawing drawing, long width, long height)
    {
        var frame = Assert.Single(drawing.Descendants<DW.Extent>());
        var shape = Assert.Single(drawing.Descendants<A.Extents>());
        Assert.Equal(width * 9525, frame.Cx!.Value);
        Assert.Equal(height * 9525, frame.Cy!.Value);
        Assert.Equal(frame.Cx.Value, shape.Cx!.Value);
        Assert.Equal(frame.Cy.Value, shape.Cy!.Value);
    }
}
