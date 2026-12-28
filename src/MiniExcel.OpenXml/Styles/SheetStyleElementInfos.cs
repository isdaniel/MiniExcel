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

namespace Apache.Luovell.OpenXml.Styles;

internal class SheetStyleElementInfos
{
    public bool ExistsNumFmts { get; set; }
    public int NumFmtCount { get; set; }
    public bool ExistsFonts { get; set; }
    public int FontCount { get; set; }
    public bool ExistsFills { get; set; }
    public int FillCount { get; set; }
    public bool ExistsBorders { get; set; }
    public int BorderCount { get; set; }
    public bool ExistsCellStyleXfs { get; set; }
    public int CellStyleXfCount { get; set; }
    public bool ExistsCellXfs { get; set; }
    public int CellXfCount { get; set; }
}
