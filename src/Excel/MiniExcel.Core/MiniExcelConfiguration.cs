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
using Apache.Luovell.Core.Enums;

namespace Apache.Luovell.Core;

public interface IMiniExcelConfiguration;

public abstract class MiniExcelBaseConfiguration : IConfiguration
{
    public CultureInfo Culture { get; set; } = CultureInfo.InvariantCulture;
    public DynamicExcelColumn[]? DynamicColumns { get; set; } = [];
    public int BufferSize { get; set; } = 1024 * 512;
    public bool FastMode { get; set; }
        
    /// <summary>
    /// When true, exports only <see cref="IDataReader"/> columns whose names match keys in
    /// <see cref="DynamicColumns"/>. Defaults to false.
    /// </summary>
    public bool UseOnlyDynamicColumns { get; set; } = false;

    [Obsolete("Replaced by UseOnlyDynamicColumns.")]
    public bool DynamicColumnFirst
    {
        get => UseOnlyDynamicColumns;
        set => UseOnlyDynamicColumns = value;
    }

    /// <summary>
    /// Specifies when and how DateTime values are converted to DateOnly values.
    /// </summary>
    public DateOnlyConversionMode DateOnlyConversionMode { get; set; }
}