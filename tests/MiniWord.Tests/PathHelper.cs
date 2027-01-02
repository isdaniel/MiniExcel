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

namespace MiniWordTests
{
    internal static class PathHelper
    {
        public static string GetFile(string fileName, string folderName = "docx")
        {
            if (WordFixture.FileNames.Contains(fileName, StringComparer.Ordinal))
                return WordFixture.Create(fileName);

            return Path.Combine(
                AppContext.BaseDirectory,
                "TestData",
                folderName,
                fileName);
        }

        public static string GetTempPath(string extension = "docx")
        {
            var method = new System.Diagnostics.StackTrace().GetFrame(1)?.GetMethod();

            var path = Path.Combine(
                Path.GetTempPath(),
                $"{method?.DeclaringType?.Name}_{method?.Name}.{extension}")
                .Replace("<", string.Empty)
                .Replace(">", string.Empty);
            if (File.Exists(path))
                File.Delete(path);
            return path;
        }

        public static string GetTempFilePath(string extension = "docx")
        {
            return Path.Combine(
                Path.GetTempPath(),
                Guid.NewGuid().ToString("N") + "." + extension);
        }
    }
}
