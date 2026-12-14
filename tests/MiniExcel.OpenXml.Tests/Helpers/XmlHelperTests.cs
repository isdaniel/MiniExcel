using System.Text;
using System.Text.RegularExpressions;
using System.Xml;
using MiniExcelLib.OpenXml.Helpers;

namespace MiniExcelLib.OpenXml.Tests.Helpers;

public class XmlHelperTests
{
    // EncodeXml as it was written before a value that needs no encoding was returned as it is: the regex for "_xHHHH_", a builder that
    // encodes what XML does not allow, and the five escapes
    private static string ReferenceEncodeXml(string? value)
    {
        if (value is null)
            return "";

        var text = Regex.Replace(value, "_(x[\\dA-Fa-f]{4})_", "_x005F_$1_");
        var builder = new StringBuilder(text.Length);
        foreach (var ch in text)
        {
            if (XmlConvert.IsXmlChar(ch))
                builder.Append(ch);
            else
                builder.Append(XmlConvert.EncodeName(ch.ToString()));
        }

        return builder.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;").Replace("\"", "&quot;").Replace("'", "&apos;").ToString();
    }

    [Theory]
    [InlineData("")]
    [InlineData("Jack")]
    [InlineData("Hello World 123")]
    [InlineData("A & B")]
    [InlineData("<a href=\"x\">it's</a>")]
    [InlineData("say \"hi\"")]
    [InlineData("_")]
    [InlineData("_x")]
    [InlineData("x_")]
    [InlineData("a_b_c")]
    [InlineData("_x0041_")]
    [InlineData("_x005F_")]
    [InlineData("_X0041_")]
    [InlineData("a_xzz")]
    [InlineData("a_x00411_")]
    [InlineData("_x00_")]
    [InlineData("line one\r\nline two\tend")]
    [InlineData("\u0001")]
    [InlineData("a\u0008b")]
    [InlineData("\uFFFE")]
    [InlineData("\uFFFF")]
    [InlineData("café 中文")]
    [InlineData("\U0001F600")]
    [InlineData("\ud800")]
    [InlineData("\udc00 tail")]
    [InlineData("   ")]
    public void EncodeXml_MatchesTheEncodingItReplaces(string value)
    {
        Assert.Equal(ReferenceEncodeXml(value), XmlHelper.EncodeXml(value));
    }

    [Fact]
    public void EncodeXml_OfNull_IsEmpty()
    {
        Assert.Equal("", XmlHelper.EncodeXml(null));
    }

    [Fact]
    public void EncodeXml_MatchesTheEncodingItReplaces_ForRandomStrings()
    {
        // Breaks if: a value is returned as it is although it holds something that has to be encoded (an escaped character, a character
        // that XML does not allow, or the "_x" that starts "_xHHHH_"), or the other way round
        string[] pieces =
        [
            "a", "Z", "9", " ", "_", "x", "_x", "_x0041_", "_x005F_", "_X1234_", "&", "<", ">", "\"", "'", "\r", "\n", "\t",
            "\u0001", "\u0008", "\uFFFE", "\ud800", "\udc00", "\U0001F600", "é", "中"
        ];

        var random = new Random(20260214);
        for (var i = 0; i < 20_000; i++)
        {
            var builder = new StringBuilder();
            var count = random.Next(0, 9);
            for (var j = 0; j < count; j++)
                builder.Append(pieces[random.Next(pieces.Length)]);

            var value = builder.ToString();
            Assert.True(ReferenceEncodeXml(value) == XmlHelper.EncodeXml(value), $"value #{i}: {string.Join(" ", value.Select(c => ((int)c).ToString("X4")))}");
        }
    }

    [Theory]
    [InlineData("Jack")]
    [InlineData("Hello World 123")]
    [InlineData("a_b_c")]
    [InlineData("café 中文")]
    [InlineData("line one\r\nline two\tend")]
    public void EncodeXml_ReturnsTheValueItself_WhenNothingNeedsEncoding(string value)
    {
        // Breaks if: every value goes through the regex and a builder, which allocates a few hundred bytes for each value of a template
        Assert.Same(value, XmlHelper.EncodeXml(value));
    }
}
