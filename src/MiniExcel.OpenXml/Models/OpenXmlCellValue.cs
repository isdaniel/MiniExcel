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

using Apache.Luovell.OpenXml.Styles;

namespace Apache.Luovell.OpenXml.Models;

/// <summary>
/// A value to export together with a formula or style of its own, overriding the column's settings for that cell.
/// </summary>
/// <param name="value">The value written to the cell. When <see cref="Formula"/> is set, it is the cached result of the formula.</param>
public sealed class OpenXmlCellValue(object? value)
{
    /// <summary>
    /// The value written to the cell, or the cached result when <see cref="Formula"/> is set.
    /// </summary>
    public object? Value { get; } = value;

    /// <summary>
    /// A formula for the cell, without the leading equals sign.
    /// </summary>
    public string? Formula { get; set; }

    /// <summary>
    /// A number format for the cell, replacing the column's format.
    /// </summary>
    public string? NumberFormat { get; set; }

    /// <summary>
    /// The style of the cell, such as its font color.
    /// </summary>
    public OpenXmlCellStyle Style { get; } = new();
}
