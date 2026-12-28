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

using System.Text;

namespace Apache.Luovell;

/// <summary>
/// Cross-platform compatibility helpers that work on both .NET Framework and .NET 6+.
/// </summary>
internal static class Compat
{
    // ── Math.Clamp (introduced in .NET Core 2.0) ──
    public static int Clamp(int value, int min, int max) => Math.Max(min, Math.Min(value, max));
    public static float Clamp(float value, float min, float max) => Math.Max(min, Math.Min(value, max));
    public static double Clamp(double value, double min, double max) => Math.Max(min, Math.Min(value, max));

    // ── MathF.Ceiling (introduced in .NET Core 2.0) ──
    public static float Ceiling(float value) => (float)Math.Ceiling(value);

    // ── Encoding.Latin1 (property introduced in .NET 5) ──
    public static readonly Encoding Latin1 = Encoding.GetEncoding(28591);

    // ── OperatingSystem.IsWindows / IsMacOS (introduced in .NET 5) ──
    public static bool IsWindows()
    {
#if NETFRAMEWORK
        return true; // .NET Framework only runs on Windows
#elif NETSTANDARD2_0
        return System.Runtime.InteropServices.RuntimeInformation.IsOSPlatform(
            System.Runtime.InteropServices.OSPlatform.Windows);
#else
        return OperatingSystem.IsWindows();
#endif
    }

    public static bool IsMacOS()
    {
#if NETFRAMEWORK
        return false;
#elif NETSTANDARD2_0
        return System.Runtime.InteropServices.RuntimeInformation.IsOSPlatform(
            System.Runtime.InteropServices.OSPlatform.OSX);
#else
        return OperatingSystem.IsMacOS();
#endif
    }

    public static bool IsLinux()
    {
#if NETFRAMEWORK
        return false;
#elif NETSTANDARD2_0
        return System.Runtime.InteropServices.RuntimeInformation.IsOSPlatform(
            System.Runtime.InteropServices.OSPlatform.Linux);
#else
        return OperatingSystem.IsLinux();
#endif
    }

    // ── Array.Fill (introduced in .NET Core 2.0) ──
    public static void ArrayFill<T>(T[] array, T value)
    {
        for (int i = 0; i < array.Length; i++) array[i] = value;
    }

    // ── HashCode.Combine (introduced in .NET Core 2.1) ──
    public static int HashCombine<T1, T2, T3>(T1 v1, T2 v2, T3 v3)
    {
        unchecked
        {
            int h = 17;
            h = h * 31 + (v1?.GetHashCode() ?? 0);
            h = h * 31 + (v2?.GetHashCode() ?? 0);
            h = h * 31 + (v3?.GetHashCode() ?? 0);
            return h;
        }
    }
}
