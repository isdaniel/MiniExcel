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

namespace Apache.Luovell.OpenXml.Utils;

internal static class MiniExcelPropertyHelper
{
    internal static ExcelSheetInfo GetExcelSheetInfo(Type type, MiniExcelBaseConfiguration configuration)
    {
        // default options
        var sheetInfo = new ExcelSheetInfo
        {
            Key = type.Name,
            ExcelSheetName = null, // will be generated automatically as Sheet<Index>
            ExcelSheetState = SheetState.Visible
        };

        // options from ExcelSheetAttribute
        if (type.GetCustomAttribute<MiniExcelSheetAttribute>() is { } excelSheetAttr)
        {
            sheetInfo.ExcelSheetName = excelSheetAttr.Name ?? type.Name;
            sheetInfo.ExcelSheetState = excelSheetAttr.State;
        }

        // options from DynamicSheets configuration
        var openXmlCOnfiguration = configuration as OpenXmlConfiguration;
        if (openXmlCOnfiguration?.DynamicSheets?.Length > 0)
        {
            var dynamicSheet = openXmlCOnfiguration.DynamicSheets.SingleOrDefault(x => x.Key == type.Name);
            if (dynamicSheet is not null)
            {
                sheetInfo.ExcelSheetName = dynamicSheet.Name;
                sheetInfo.ExcelSheetState = dynamicSheet.State;
            }
        }

        return sheetInfo;
    }
}
