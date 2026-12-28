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

using Apache.Luovell.Core.Attributes;
using Apache.Luovell.OpenXml;

// ReSharper disable CheckNamespace
namespace MiniExcelLibs.Attributes;


[Obsolete("This compatibility attribute will be removed in a future release. Use Apache.Luovell.Core.Attributes.MiniExcelColumnAttribute instead.")]
public sealed class ExcelColumnAttribute : MiniExcelColumnAttribute;

[Obsolete("This compatibility attribute will be removed in a future release. Use Apache.Luovell.Core.Attributes.MiniExcelColumnIndexAttribute instead.")]
public sealed class ExcelColumnIndexAttribute : MiniExcelColumnIndexAttribute
{
    public ExcelColumnIndexAttribute(int excelColumnIndex) : base(excelColumnIndex) { }
    public ExcelColumnIndexAttribute(string excelColumnName) : base(excelColumnName) { }
}

[Obsolete("This compatibility attribute will be removed in a future release. Use Apache.Luovell.Core.Attributes.MiniExcelColumnNameAttribute instead.")]
public sealed class ExcelColumnNameAttribute(string excelColumnName)
    : MiniExcelColumnNameAttribute(columnName: excelColumnName)
{
    public string ExcelColumnName 
    {
        get => Name;
        set => Name = value;
    }
}

[Obsolete("This compatibility attribute will be removed in a future release. Use Apache.Luovell.Core.Attributes.MiniExcelColumnWidthAttribute instead.")]
public sealed class ExcelColumnWidthAttribute(double width) : MiniExcelColumnWidthAttribute(width);

[Obsolete("This compatibility attribute will be removed in a future release. Use Apache.Luovell.Core.Attributes.MiniExcelFormatAttribute instead.")]
public sealed class ExcelFormatAttribute(string format) : MiniExcelFormatAttribute(format);

[Obsolete("This compatibility attribute will be removed in a future release. Use Apache.Luovell.Core.Attributes.MiniExcelIgnoreAttribute instead.")]
public sealed class ExcelIgnoreAttribute(bool excelIgnore = true) : MiniExcelIgnoreAttribute(excelIgnore);

[Obsolete("This compatibility attribute will be removed in a future release. Use Apache.Luovell.OpenXml.MiniExcelSheetAttribute instead.")]
public sealed class ExcelSheetAttribute : MiniExcelSheetAttribute;

[Obsolete("This compatibility attribute will be removed in a future release. Use Apache.Luovell.OpenXml.DynamicExcelSheetAttribute instead.")]
public sealed class DynamicExcelSheetAttribute(string key) : Apache.Luovell.OpenXml.DynamicExcelSheetAttribute(key);
