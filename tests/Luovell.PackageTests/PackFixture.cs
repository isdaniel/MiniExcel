using System.Diagnostics;
using System.Reflection;

namespace Apache.Luovell.PackageTests;

/// <summary>
/// Packs every project under src/ once and exposes every nupkg it produced. What the repository ships is what
/// is under src/, so a new packable project there shows up here without anybody listing it;
/// PackageInventoryTests then fails until the expectation table knows it. Projects that are not packable
/// produce nothing, and test helpers outside src/ are not packed at all.
/// </summary>
public sealed class PackFixture : IDisposable
{
    public PackFixture()
    {
        RepoRoot = Metadata("RepoRoot");
        var configuration = Metadata("Configuration");

        OutputDirectory = Path.Combine(Path.GetTempPath(), "luovell-package-tests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(OutputDirectory);

        var separator = Path.DirectorySeparatorChar;
        var projects = Directory.EnumerateFiles(Path.Combine(RepoRoot, "src"), "*.csproj", SearchOption.AllDirectories)
            .Where(path => !path.Contains($"{separator}obj{separator}") && !path.Contains($"{separator}bin{separator}"))
            .Order(StringComparer.Ordinal);

        // One at a time: the projects share their referenced projects, and parallel builds of those would collide.
        foreach (var project in projects)
        {
            RunDotnet(RepoRoot, $"pack \"{project}\" -c {configuration} -o \"{OutputDirectory}\" -nologo -v:minimal");
        }

        Packages = Directory.GetFiles(OutputDirectory, "*.nupkg")
            .Select(path => new NupkgPackage(path))
            .ToDictionary(package => package.Id, StringComparer.OrdinalIgnoreCase);
    }

    private string RepoRoot { get; }

    private string OutputDirectory { get; }

    internal IReadOnlyDictionary<string, NupkgPackage> Packages { get; }

    public void Dispose()
    {
        try
        {
            Directory.Delete(OutputDirectory, recursive: true);
        }
        catch (IOException)
        {
            // A leftover temp folder must not fail the run.
        }
    }

    private static string Metadata(string key) => typeof(PackFixture).Assembly
        .GetCustomAttributes<AssemblyMetadataAttribute>()
        .Single(attribute => attribute.Key == key).Value!;

    private static string FindDotnet()
    {
        var host = Environment.GetEnvironmentVariable("DOTNET_HOST_PATH");
        if (!string.IsNullOrEmpty(host) && File.Exists(host))
        {
            return host;
        }

        var root = Environment.GetEnvironmentVariable("DOTNET_ROOT");
        if (!string.IsNullOrEmpty(root))
        {
            var candidate = Path.Combine(root, OperatingSystem.IsWindows() ? "dotnet.exe" : "dotnet");
            if (File.Exists(candidate))
            {
                return candidate;
            }
        }

        return "dotnet";
    }

    private static void RunDotnet(string workingDirectory, string arguments)
    {
        // --disable-build-servers: MSBuild worker nodes and the compiler server would otherwise outlive the
        // command and keep the redirected output pipes open, so reading the output could wait for ever.
        var startInfo = new ProcessStartInfo(FindDotnet(), arguments + " --disable-build-servers")
        {
            WorkingDirectory = workingDirectory,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        startInfo.Environment["MSBUILDDISABLENODEREUSE"] = "1";

        using var process = Process.Start(startInfo)!;
        var output = new System.Text.StringBuilder();
        process.OutputDataReceived += (_, e) => { if (e.Data is not null) { lock (output) { output.AppendLine(e.Data); } } };
        process.ErrorDataReceived += (_, e) => { if (e.Data is not null) { lock (output) { output.AppendLine(e.Data); } } };
        process.BeginOutputReadLine();
        process.BeginErrorReadLine();

        if (!process.WaitForExit(TimeSpan.FromMinutes(20)))
        {
            process.Kill(entireProcessTree: true);
            throw new TimeoutException($"dotnet {arguments} did not finish in 20 minutes.");
        }

        // Let the output readers drain, but not for ever: a child that inherited the pipes can keep them open.
        Task.Run(() => process.WaitForExit()).Wait(TimeSpan.FromSeconds(10));

        if (process.ExitCode != 0)
        {
            string text;
            lock (output)
            {
                text = output.ToString();
            }

            // The errors first: a failed build prints far more warnings than errors, so the tail alone is all warnings.
            var errors = string.Join(
                Environment.NewLine,
                text.Split('\n').Where(line => line.Contains(" error ", StringComparison.Ordinal)).Select(line => line.Trim()).Distinct().Take(20));

            throw new InvalidOperationException(
                $"dotnet {arguments} failed with exit code {process.ExitCode}.{Environment.NewLine}Errors:{Environment.NewLine}{errors}{Environment.NewLine}Output tail:{Environment.NewLine}{text[^Math.Min(text.Length, 2000)..]}");
        }
    }
}

[CollectionDefinition(Name)]
public sealed class PackCollection : ICollectionFixture<PackFixture>
{
    public const string Name = "Packed solution";
}
