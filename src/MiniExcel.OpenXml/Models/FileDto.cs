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

namespace Apache.Luovell.OpenXml.Models;

internal class FileDto
{
    internal int SheetIndex { get; set; }
    internal int RowIndex { get; set; }
    internal int CellIndex { get; set; }

    /// <summary>
    /// Disambiguates the generated media and relationship ids when multiple image values share the same
    /// anchor cell. Left unset by the regular <c>SaveAs</c> pipeline, which never places two images on
    /// one cell.
    /// </summary>
    internal string? IdSuffix { get; set; }

    internal string Id => string.IsNullOrEmpty(IdSuffix)
        ? $"rFileId_{SheetIndex}_{RowIndex + 1}_{CellIndex + 1}"
        : $"rFileId_{SheetIndex}_{RowIndex + 1}_{CellIndex + 1}_{IdSuffix}";
    internal string Path => $"xl/media/{Id}.{Extension}";
    internal bool IsImage { get; set; }
    internal string Extension { get; set; }
    internal byte[] Contents { get; set; }

    /// <summary>
    /// Anchor size in EMUs. When unset, the drawing falls back to the default image size.
    /// </summary>
    internal long? ImageWidthEmu { get; set; }
    internal long? ImageHeightEmu { get; set; }
}