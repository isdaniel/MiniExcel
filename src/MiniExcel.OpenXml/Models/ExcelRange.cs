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

public class ExcelRangeElement
{
    internal ExcelRangeElement(int startIndex, int endIndex)
    {
        if (startIndex > endIndex)
            throw new ArgumentException("StartIndex value cannot be greater than EndIndex value.");

        StartIndex = startIndex; 
        EndIndex = endIndex;
    }

    public int StartIndex { get; }
    public int EndIndex { get; }

    public int Count => EndIndex - StartIndex + 1;
}

public class ExcelRange(int maxRow, int maxColumn)
{
    public string? StartCell { get; internal set; }
    public string? EndCell { get; internal set; }

    public ExcelRangeElement Rows { get; } = new(1, maxRow);
    public ExcelRangeElement Columns { get; } = new(1, maxColumn);
}