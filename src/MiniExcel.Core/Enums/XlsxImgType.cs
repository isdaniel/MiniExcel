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

namespace Apache.Luovell.Core.Enums;

/// <summary>
/// Excel image display mode (whether the image aligns/scales with cells).
/// </summary>
public enum XlsxImgType
{
    /// <summary>
    /// The image moves with the cell but does not scale (OneCellAnchor).
    /// Typically used when the image is bound to a single starting cell.
    /// </summary>
    OneCellAnchor,

    /// <summary>
    /// The image floats over the worksheet, maintaining a fixed position regardless of cell changes (AbsoluteAnchor).
    /// </summary>
    AbsoluteAnchor,

    /// <summary>
    /// The image is embedded in the cell and moves and scales with the cell (TwoCellAnchor).
    /// </summary>
    TwoCellAnchor
}