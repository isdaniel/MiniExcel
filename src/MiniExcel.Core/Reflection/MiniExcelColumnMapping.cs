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

using System.ComponentModel;
using Apache.Luovell.Core.Attributes;

namespace Apache.Luovell.Core.Reflection;

public class MiniExcelColumnMapping
{
    public object Key { get; set; }
    public MiniExcelMemberAccessor MemberAccessor { get; set; }
    public Type ExcludeNullableType { get; set; }
    public bool Nullable { get; internal set; }
    public int? ExcelColumnIndex { get; set; }
    public string? ExcelColumnName { get; set; }
    public string[]? ExcelColumnAliases { get; set; } = [];
    public string? ExcelFormat { get; internal set; }
    public double? ExcelColumnWidth { get; internal set; }
    public string? ExcelIndexName { get; internal set; }
    public bool ExcelHiddenColumn { get; internal set; }
    public bool ExcelIgnoreColumn { get; internal set; }
    public bool ExcelDropDown { get; internal set; }
    public int ExcelFormatId { get; internal set; } = -1;
    public ColumnType ExcelColumnType { get; internal set; }
    public Func<object?, object?>? CustomFormatter { get; set; }
    
    [EditorBrowsable(EditorBrowsableState.Never)]
    public void SetFormatId(int fmtId) => ExcelFormatId = fmtId;
}