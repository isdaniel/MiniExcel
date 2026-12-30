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

namespace Apache.Luovell.OpenXml.Charts;

public enum OpenXmlChartType
{
    /// <summary>Points at X and Y values, drawn as markers.</summary>
    Scatter,
    /// <summary>Points at X and Y values, joined by straight lines without markers.</summary>
    ScatterLines,
    /// <summary>Values at evenly spaced categories, joined by straight lines without markers.</summary>
    Line,
    /// <summary>Vertical bars side by side.</summary>
    Column,
    /// <summary>Vertical bars stacked on top of each other.</summary>
    StackedColumn,
    /// <summary>Horizontal bars side by side.</summary>
    Bar,
    /// <summary>Horizontal bars stacked end to end.</summary>
    StackedBar
}

public enum OpenXmlChartLegendPosition
{
    Right,
    Left,
    Top,
    Bottom,
    TopRight
}

public enum OpenXmlChartTickMark
{
    None,
    Inside,
    Outside,
    Cross
}
