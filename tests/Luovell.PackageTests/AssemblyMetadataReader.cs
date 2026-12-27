using System.Collections.Immutable;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;

namespace Apache.Luovell.PackageTests;

internal sealed record AssemblyIdentityInfo(string Name, string? PublicKeyToken);

/// <summary>
/// Reads the identity of an assembly from its metadata only. Nothing is loaded, so an assembly of any target
/// framework can be inspected and it can never clash with the assemblies the test host uses.
/// </summary>
internal static class AssemblyMetadataReader
{
    public static AssemblyIdentityInfo ReadIdentity(ImmutableArray<byte> assembly)
    {
        using var pe = new PEReader(assembly);
        var reader = pe.GetMetadataReader();
        var definition = reader.GetAssemblyDefinition();
        var token = definition.GetAssemblyName().GetPublicKeyToken();
        return new AssemblyIdentityInfo(
            reader.GetString(definition.Name),
            token is { Length: > 0 } ? Convert.ToHexString(token).ToLowerInvariant() : null);
    }
}
