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

internal sealed class SheetRecord(string name, string? state, uint id, string? rid, bool active)
{
    public string Name { get; } = name;
    public string? State { get; set; } = state;
    public uint Id { get; } = id;
    public string? Rid { get; set; } = rid;
    public string? Path { get; set; }
    public bool Active { get; } = active;

    /// <summary>A chart sheet holds only a chart, so it has no cells to read.</summary>
    public bool IsChartSheet => Path?.Contains("chartsheets/") is true;

    public SheetInfo ToSheetInfo(uint index)
    {
        if (string.IsNullOrEmpty(State))
            return new SheetInfo(Id, index, Name, SheetState.Visible, Active);
        
        if (Enum.TryParse(State, true, out SheetState stateEnum))
            return new SheetInfo(Id, index, Name, stateEnum, Active);
        
        throw new ArgumentException($"Unable to parse sheet state. Sheet name: {Name}");
    }
}
