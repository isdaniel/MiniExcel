using System.Reflection;

namespace Apache.Luovell.Csv.Tests.Compatibility;

public class NamespaceCompatibilityTests
{
    [Fact]
    public void StaticEntryPointsExposeTheNewAndLegacyNamespaces()
    {
        AssertStaticSurfacesMatch(typeof(Apache.Luovell.MiniExcel), typeof(MiniExcelLib.MiniExcel));
        AssertStaticSurfacesMatch(typeof(Apache.Luovell.MiniExcel), typeof(MiniExcelLibs.MiniExcel));
        AssertStaticSurfacesMatch(typeof(Apache.Luovell.MiniExcelConverter), typeof(MiniExcelLib.MiniExcelConverter));

        const BindingFlags flags = BindingFlags.Public | BindingFlags.Static | BindingFlags.DeclaredOnly;
        Assert.Equal(
            typeof(Apache.Luovell.MiniExcelV2).GetFields(flags).Select(field => field.Name).Order(),
            typeof(MiniExcelLib.MiniExcelV2).GetFields(flags).Select(field => field.Name).Order());
    }

    private static void AssertStaticSurfacesMatch(Type implementation, Type compatibility)
    {
        const BindingFlags flags = BindingFlags.Public | BindingFlags.Static | BindingFlags.DeclaredOnly;

        var implementationMethods = implementation.GetMethods(flags)
            .Select(GetSignature)
            .Order();
        var compatibilityMethods = compatibility.GetMethods(flags)
            .Select(GetSignature)
            .Order();

        Assert.Equal(implementationMethods, compatibilityMethods);
    }

    private static string GetSignature(MethodInfo method)
    {
        var parameters = string.Join(",", method.GetParameters().Select(parameter => parameter.ParameterType.FullName));
        return $"{method.Name}:{method.GetGenericArguments().Length}:{method.ReturnType.FullName}({parameters})";
    }
}
