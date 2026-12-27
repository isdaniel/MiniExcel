using System.Collections.Immutable;
using System.IO.Compression;
using System.Xml.Linq;

namespace Apache.Luovell.PackageTests;

internal sealed record NuspecDependency(string Id, string VersionRange);

internal sealed record DependencyGroup(string TargetFramework, IReadOnlyList<NuspecDependency> Dependencies);

/// <summary>A nupkg read fully into memory: small enough, and it keeps every check free of file locks.</summary>
internal sealed class NupkgPackage
{
    private readonly Dictionary<string, byte[]> _entries = new(StringComparer.OrdinalIgnoreCase);

    public NupkgPackage(string path)
    {
        using var zip = ZipFile.OpenRead(path);
        foreach (var entry in zip.Entries)
        {
            using var stream = entry.Open();
            using var buffer = new MemoryStream();
            stream.CopyTo(buffer);
            _entries[entry.FullName] = buffer.ToArray();
        }

        var nuspecName = _entries.Keys.Single(name => name.EndsWith(".nuspec", StringComparison.OrdinalIgnoreCase) && !name.Contains('/'));
        // Load from a stream: the nuspec starts with a UTF-8 byte order mark that a decoded string would keep.
        using var nuspecStream = new MemoryStream(_entries[nuspecName]);
        var nuspec = XDocument.Load(nuspecStream);
        var metadata = nuspec.Root!.Elements().Single(e => e.Name.LocalName == "metadata");

        Id = metadata.Elements().Single(e => e.Name.LocalName == "id").Value;
        Version = metadata.Elements().Single(e => e.Name.LocalName == "version").Value;
        DependencyGroups = metadata.Elements().Where(e => e.Name.LocalName == "dependencies")
            .SelectMany(dependencies => dependencies.Elements().Where(g => g.Name.LocalName == "group"))
            .Select(group => new DependencyGroup(
                (string?)group.Attribute("targetFramework") ?? "",
                group.Elements().Where(d => d.Name.LocalName == "dependency")
                    .Select(d => new NuspecDependency((string)d.Attribute("id")!, (string?)d.Attribute("version") ?? ""))
                    .ToList()))
            .ToList();
    }

    public string Id { get; }

    public string Version { get; }

    public IReadOnlyList<DependencyGroup> DependencyGroups { get; }

    /// <summary>The folder names directly under lib/, for example net8.0.</summary>
    public IReadOnlySet<string> LibTargetFrameworks => _entries.Keys
        .Where(name => name.StartsWith("lib/", StringComparison.OrdinalIgnoreCase))
        .Select(name => name.Split('/')[1])
        .ToHashSet(StringComparer.OrdinalIgnoreCase);

    /// <summary>The assembly file names in lib/&lt;tfm&gt;/.</summary>
    public IReadOnlyList<string> AssembliesIn(string targetFramework) => _entries.Keys
        .Where(name => name.StartsWith($"lib/{targetFramework}/", StringComparison.OrdinalIgnoreCase)
                       && name.EndsWith(".dll", StringComparison.OrdinalIgnoreCase)
                       && name.Count(c => c == '/') == 2)
        .Select(name => name.Split('/')[2])
        .OrderBy(name => name, StringComparer.Ordinal)
        .ToList();

    public ImmutableArray<byte> ReadAssembly(string targetFramework, string fileName) =>
        _entries[$"lib/{targetFramework}/{fileName}"].ToImmutableArray();

    public bool ContainsAssembly(string targetFramework, string fileName) =>
        _entries.ContainsKey($"lib/{targetFramework}/{fileName}");
}
