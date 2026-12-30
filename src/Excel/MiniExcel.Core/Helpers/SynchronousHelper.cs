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

using System.IO.Compression;

namespace Apache.Luovell.Core.Helpers;

/// <summary>
/// Supplements base classes with synchronous method counterparts, ensuring compatibility with the SyncMethodGenerator
/// by providing missing entry points without requiring manual preprocessor directives (#if SYNC_ONLY)
/// </summary>
public static class SynchronousHelper
{
    extension(ZipArchive)
    {
        public static ZipArchive Create(Stream stream, ZipArchiveMode mode, bool leaveOpen, Encoding? entryNameEncoding = null) 
            => new(stream, mode, leaveOpen, entryNameEncoding);
    }
}
