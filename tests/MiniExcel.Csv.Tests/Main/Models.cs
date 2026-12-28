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

namespace Apache.Luovell.Csv.Tests.Main;

internal class TestDto
{
    public string? C1 { get; set; }
    public string? C2 { get; set; }
}

internal class CsvFieldMappingTest
{
    [MiniExcelColumnName("Column1")]
    public string? Test1;

    [MiniExcelColumnName("Column2")]
    public int Test2;

    [MiniExcelColumnIndex(0)]
    public decimal Test;
}

internal class MixedFieldPropertyTest
{
    [MiniExcelColumnName("F1")]
    public string? Field1;

    [MiniExcelColumnName("P1")]
    public string? Prop1 { get; set; }
}

internal class CsvFieldsWithoutAttributeDemo
{
    public string? NotMappedField;

    [MiniExcelColumnName("Mapped")]
    public string? MappedField;
}

internal class TestWithAlias
{
    [MiniExcelColumnName(columnName: "c1", aliases: ["column1", "col1"])]
    public string? C1 { get; set; }

    [MiniExcelColumnName(columnName: "c2", aliases: ["column2", "col2"])]
    public string? C2 { get; set; }
}