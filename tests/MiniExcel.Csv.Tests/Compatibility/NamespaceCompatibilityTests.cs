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
