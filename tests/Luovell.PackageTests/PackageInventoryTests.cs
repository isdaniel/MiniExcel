namespace Apache.Luovell.PackageTests;

/// <summary>
/// Package-level contract: which packages the projects under src/ produce, what is inside them and what they
/// depend on. These tests pack every project, so they are slow. Skip them while iterating with
/// <c>--filter "Category!=Package"</c>; CI runs them.
/// </summary>
[Collection(PackCollection.Name)]
[Trait("Category", "Package")]
public class PackageInventoryTests(PackFixture packs)
{
    public static IEnumerable<object[]> PackageIds() => ExpectedPackages.All.Select(p => new object[] { p.Id });

    // The compatibility packages carry no assembly, so there is no identity to check in them.
    public static IEnumerable<object[]> PackageIdsWithAssemblies() =>
        ExpectedPackages.All.Where(p => p.Assemblies.Length > 0).Select(p => new object[] { p.Id });

    private static ExpectedPackage Expected(string id) => ExpectedPackages.All.Single(p => p.Id == id);

    private NupkgPackage Package(string id)
    {
        Assert.True(packs.Packages.TryGetValue(id, out var package), $"No project under src/ produced the package {id}.");
        return package!;
    }

    [Fact]
    public void SrcProjectsProduceExactlyTheExpectedPackages()
    {
        var expected = ExpectedPackages.All.Select(p => p.Id).Order(StringComparer.OrdinalIgnoreCase);
        var actual = packs.Packages.Keys.Order(StringComparer.OrdinalIgnoreCase);

        Assert.Equal(expected, actual);
    }

    [Theory]
    [MemberData(nameof(PackageIds))]
    public void PackageKeepsEveryRequiredTargetFrameworkAndItsAssemblies(string id)
    {
        var expected = Expected(id);
        var package = Package(id);

        if (expected.Assemblies.Length == 0)
        {
            Assert.Empty(package.LibTargetFrameworks);
            return;
        }

        foreach (var tfm in ExpectedPackages.RequiredTargetFrameworks)
        {
            Assert.Contains(tfm, package.LibTargetFrameworks);
        }

        // Every lib folder, the optional net11.0 included, carries exactly the expected assemblies.
        foreach (var tfm in package.LibTargetFrameworks)
        {
            Assert.Equal(expected.Assemblies.Order(StringComparer.Ordinal), package.AssembliesIn(tfm));
        }
    }

    [Theory]
    [MemberData(nameof(PackageIdsWithAssemblies))]
    public void PackageAssembliesKeepTheirIdentity(string id)
    {
        var package = Package(id);

        foreach (var tfm in package.LibTargetFrameworks)
        {
            foreach (var file in package.AssembliesIn(tfm))
            {
                var identity = AssemblyMetadataReader.ReadIdentity(package.ReadAssembly(tfm, file));
                var name = Path.GetFileNameWithoutExtension(file);

                Assert.Equal(name, identity.Name);
                Assert.Equal(ExpectedPackages.AssemblyKeyTokens[name], identity.PublicKeyToken);
            }
        }
    }

    [Theory]
    [MemberData(nameof(PackageIds))]
    public void PackageDependsOnExactlyTheExpectedPackages(string id)
    {
        var expected = Expected(id);
        var package = Package(id);
        var groups = package.DependencyGroups.ToDictionary(g => g.TargetFramework);

        foreach (var tfm in ExpectedPackages.RequiredTargetFrameworks)
        {
            var groupName = ExpectedPackages.DependencyGroupName(tfm);
            Assert.True(groups.ContainsKey(groupName), $"{id} has no dependency group for {groupName}.");
        }

        foreach (var group in groups.Values)
        {
            var expectedIds = group.TargetFramework == ExpectedPackages.DependencyGroupName("netstandard2.0")
                ? expected.Dependencies.Concat(expected.NetStandard2Dependencies)
                : expected.Dependencies;

            Assert.Equal(
                expectedIds.Order(StringComparer.OrdinalIgnoreCase),
                group.Dependencies.Select(d => d.Id).Order(StringComparer.OrdinalIgnoreCase));
        }
    }

    [Theory]
    [InlineData("Apache.Luovell.Excel", "Apache.Luovell")]
    [InlineData("Apache.Luovell.Word", "Apache.Luovell")]
    [InlineData("Apache.Luovell.Pdf", "Apache.Luovell")]
    [InlineData("Apache.Luovell.Excel.FluentMapping", "MiniExcel.OpenXml.FluentMapping")]
    public void ModulePackageBundlesTheSameAssemblyBuildsAsThePackageItReplaces(string moduleId, string referenceId)
    {
        // File names alone cannot tell which build of an assembly a package carries: a module could bundle a
        // netstandard2.0 build under lib/net10.0, or the net8.0 build of MiniWord once it gets one while the umbrella
        // package still carries the netstandard2.0 build. Both packages take their assemblies from the same build
        // output, so wherever they offer the same file for the same target framework the bytes must be equal.
        var module = Package(moduleId);
        var reference = Package(referenceId);
        var compared = 0;

        foreach (var tfm in module.LibTargetFrameworks.Where(reference.LibTargetFrameworks.Contains))
        {
            foreach (var file in module.AssembliesIn(tfm).Where(file => reference.ContainsAssembly(tfm, file)))
            {
                Assert.True(
                    module.ReadAssembly(tfm, file).AsSpan().SequenceEqual(reference.ReadAssembly(tfm, file).AsSpan()),
                    $"{moduleId} bundles a different build of {file} for {tfm} than {referenceId} does.");
                compared++;
            }
        }

        Assert.True(compared > 0, $"{moduleId} and {referenceId} share no assembly, so nothing was compared.");
    }

    [Fact]
    public void FluentMappingModuleDependsOnExactlyTheExcelModuleItWasBuiltWith()
    {
        // The fluent mapping assembly uses internals of MiniExcel.OpenXml, so ">= version" is not enough.
        var excel = Package("Apache.Luovell.Excel");
        var fluentMapping = Package("Apache.Luovell.Excel.FluentMapping");

        foreach (var group in fluentMapping.DependencyGroups)
        {
            var dependency = Assert.Single(group.Dependencies, d => d.Id == "Apache.Luovell.Excel");
            Assert.Equal($"[{excel.Version}]", dependency.VersionRange);
        }
    }
}
