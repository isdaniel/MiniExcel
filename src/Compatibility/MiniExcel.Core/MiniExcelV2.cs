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

using Apache.Luovell.Core;

namespace MiniExcelLib;

[Obsolete("This compatibility API will be removed in a future release. Use Apache.Luovell.MiniExcelV2 instead.")]
public static class MiniExcelV2
{
    public static readonly MiniExcelExporterProvider Exporters = Apache.Luovell.MiniExcelV2.Exporters;
    public static readonly MiniExcelImporterProvider Importers = Apache.Luovell.MiniExcelV2.Importers;
    public static readonly MiniExcelTemplaterProvider Templaters = Apache.Luovell.MiniExcelV2.Templaters;
    public static readonly MiniExcelEditorProvider Editors = Apache.Luovell.MiniExcelV2.Editors;
}
