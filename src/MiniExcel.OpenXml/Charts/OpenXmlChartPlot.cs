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

/// <summary>
/// A group of series drawn the same way on the same axes. A chart with several plots combines them, for example columns
/// on the secondary axes behind a line on the primary axes.
/// </summary>
public class OpenXmlChartPlot(OpenXmlChartType type)
{
    public OpenXmlChartType Type { get; } = type;

    /// <summary>
    /// Whether the plot uses the secondary axes of the chart instead of the primary ones.
    /// </summary>
    public bool UseSecondaryAxes { get; set; }

    /// <summary>
    /// The gap between column or bar clusters as a percentage of the bar width, from 0 to 500. Ignored by other plots.
    /// </summary>
    public int GapWidth { get; set; } = 150;

    public List<OpenXmlChartSeries> Series { get; } = [];

    internal bool IsScatter => Type is OpenXmlChartType.Scatter or OpenXmlChartType.ScatterLines;

    internal bool IsBar => Type is OpenXmlChartType.Column or OpenXmlChartType.StackedColumn or OpenXmlChartType.Bar or OpenXmlChartType.StackedBar;
}
