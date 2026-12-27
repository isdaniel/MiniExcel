namespace Apache.Luovell.PackageTests;

/// <param name="Id">The package id.</param>
/// <param name="Assemblies">The assembly file names that must be in every lib/&lt;tfm&gt; folder. Empty for compatibility packages, which only depend on another package.</param>
/// <param name="Dependencies">The package ids listed in every dependency group of the nuspec.</param>
/// <param name="NetStandard2Dependencies">The package ids listed additionally in the .NETStandard2.0 group.</param>
internal sealed record ExpectedPackage(string Id, string[] Assemblies, string[] Dependencies, string[] NetStandard2Dependencies);

/// <summary>
/// What every package of src/ must look like. Changing a row is a deliberate decision about a package
/// that users have installed or may install: say so in the pull request.
/// </summary>
internal static class ExpectedPackages
{
    /// <summary>
    /// Target frameworks every package must keep. net11.0 is listed by packages built with SDK 11 and is allowed,
    /// but not required, so the tests give the same answer with SDK 10.
    /// </summary>
    public static readonly string[] RequiredTargetFrameworks = ["netstandard2.0", "net8.0", "net9.0", "net10.0"];

    /// <summary>The public key token of the key the MiniExcel assemblies have always been signed with.</summary>
    public const string LegacyExcelKeyToken = "e7310002a53eac39";

    private static readonly string[] Polyfills = ["Microsoft.Bcl.AsyncInterfaces", "Microsoft.Bcl.Memory"];

    public static readonly ExpectedPackage[] All =
    [
        // Packages that carry one assembly each, published before the module packages existed.
        new("MiniExcel.Core", ["MiniExcel.Core.dll"], [], Polyfills),
        new("MiniExcel.Csv", ["MiniExcel.Csv.dll"], ["MiniExcel.Core"], Polyfills),
        new("MiniExcel.OpenXml", ["MiniExcel.OpenXml.dll"], ["MiniExcel.Core"], Polyfills),
        new("MiniExcel.OpenXml.FluentMapping", ["MiniExcel.OpenXml.FluentMapping.dll"], ["MiniExcel.Core", "MiniExcel.OpenXml"], Polyfills),

        // The umbrella package.
        new("Apache.Luovell",
            ["MiniExcel.Core.dll", "MiniExcel.Csv.dll", "MiniExcel.dll", "MiniExcel.OpenXml.dll", "MiniPdf.dll", "MiniWord.dll"],
            ["DocumentFormat.OpenXml", "System.Drawing.Common"],
            Polyfills),

        // Compatibility packages: no assemblies, they depend on the umbrella package.
        new("MiniExcel", [], ["Apache.Luovell"], []),
        new("MiniWord", [], ["Apache.Luovell"], []),
        new("MiniPdf", [], ["Apache.Luovell"], []),

        // Module packages: no code of their own, they bundle the assemblies of one product module.
        new("Apache.Luovell.Excel",
            ["MiniExcel.Core.dll", "MiniExcel.Csv.dll", "MiniExcel.dll", "MiniExcel.OpenXml.dll"],
            [],
            Polyfills),
        new("Apache.Luovell.Excel.FluentMapping", ["MiniExcel.OpenXml.FluentMapping.dll"], ["Apache.Luovell.Excel"], []),
        new("Apache.Luovell.Word", ["MiniWord.dll"], ["DocumentFormat.OpenXml"], []),
        new("Apache.Luovell.Pdf", ["MiniPdf.dll"], ["System.Drawing.Common"], []),
    ];

    /// <summary>
    /// The public key token each shipped assembly must have. The MiniExcel assemblies are signed; MiniWord and
    /// MiniPdf are not, and signing them would be a change for every consumer that references them.
    /// </summary>
    public static readonly IReadOnlyDictionary<string, string?> AssemblyKeyTokens = new Dictionary<string, string?>
    {
        ["MiniExcel"] = LegacyExcelKeyToken,
        ["MiniExcel.Core"] = LegacyExcelKeyToken,
        ["MiniExcel.Csv"] = LegacyExcelKeyToken,
        ["MiniExcel.OpenXml"] = LegacyExcelKeyToken,
        ["MiniExcel.OpenXml.FluentMapping"] = LegacyExcelKeyToken,
        ["MiniWord"] = null,
        ["MiniPdf"] = null,
    };

    /// <summary>The nuspec spells the netstandard2.0 group differently from the folder name.</summary>
    public static string DependencyGroupName(string targetFramework) =>
        targetFramework == "netstandard2.0" ? ".NETStandard2.0" : targetFramework;
}
