using System.Reflection;

namespace Apache.Luovell.Csv.Tests.Compatibility;

public class NamespaceCompatibilityTests
{
    [Fact]
    public void CompatibilityEntryPointsRemainAvailableInThePrimaryNamespace()
    {
        AssertCompatibilitySurfaceIsAvailable(typeof(Apache.Luovell.MiniExcel), typeof(MiniExcelLib.MiniExcel));
        AssertCompatibilitySurfaceIsAvailable(typeof(Apache.Luovell.MiniExcel), typeof(MiniExcelLibs.MiniExcel));
        AssertCompatibilitySurfaceIsAvailable(typeof(Apache.Luovell.MiniExcelConverter), typeof(MiniExcelLib.MiniExcelConverter));

        const BindingFlags flags = BindingFlags.Public | BindingFlags.Static | BindingFlags.DeclaredOnly;
        Assert.Equal(
            typeof(Apache.Luovell.MiniExcelV2).GetFields(flags).Select(field => field.Name).Order(),
            typeof(MiniExcelLib.MiniExcelV2).GetFields(flags).Select(field => field.Name).Order());
    }

    private static void AssertCompatibilitySurfaceIsAvailable(Type implementation, Type compatibility)
    {
        const BindingFlags flags = BindingFlags.Public | BindingFlags.Static | BindingFlags.DeclaredOnly;

        var implementationMethods = implementation.GetMethods(flags)
            .Select(GetSignature)
            .ToHashSet();
        var compatibilityMethods = compatibility.GetMethods(flags)
            .Select(GetSignature)
            .ToHashSet();

        Assert.All(
            compatibilityMethods,
            signature => Assert.True(
                implementationMethods.Contains(signature),
                $"The compatibility method is missing from the primary API: {signature}"));
    }

    private static string GetSignature(MethodInfo method)
    {
        var parameters = string.Join(",", method.GetParameters().Select(parameter => parameter.ParameterType.FullName));
        return $"{method.Name}:{method.GetGenericArguments().Length}:{method.ReturnType.FullName}({parameters})";
    }
}
