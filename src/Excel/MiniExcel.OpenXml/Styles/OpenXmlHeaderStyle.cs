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

using System.Drawing;

namespace Apache.Luovell.OpenXml.Styles;

public class OpenXmlHeaderStyle
{
    /// <summary>
    /// Whether to wrap the content of the header
    /// </summary>
    public bool WrapText { get; set; }

    /// <summary>
    /// The RGB background color in the filtered state
    /// </summary>
    public Color BackgroundColor { get; set; } = Color.FromArgb(0x284472C4);

    /// <summary>
    /// Horizontal alignment
    /// </summary>
    public HorizontalCellAlignment HorizontalAlignment { get; set; } = HorizontalCellAlignment.Left;

    /// <summary>
    /// Vertical alignment
    /// </summary>
    public VerticalCellAlignment VerticalAlignment { get; set; } = VerticalCellAlignment.Bottom;

    /// <summary>
    /// The height of the header row in points, or null for the default height
    /// </summary>
    public double? RowHeight { get; set; }
}