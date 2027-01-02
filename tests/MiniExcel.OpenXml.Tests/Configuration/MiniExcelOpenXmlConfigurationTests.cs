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

using Apache.Luovell.Tests.Common.Utils;

namespace Apache.Luovell.OpenXml.Tests.Configuration;

public class MiniExcelOpenXmlConfigurationTest
{
    private readonly OpenXmlImporter _excelImporter =  MiniExcelV2.Importers.GetOpenXmlImporter();
    private readonly OpenXmlExporter _excelExporter =  MiniExcelV2.Exporters.GetOpenXmlExporter();    
    
    [Fact]
    public async Task DisableWriteFilePathTest()
    {
        ImgExportTestDto[] value =
        [
            new() { Name = "github", Img = await File.ReadAllBytesAsync(PathHelper.GetFile("images/test-image-red.png")) },
            new() { Name = "google", Img = await File.ReadAllBytesAsync(PathHelper.GetFile("images/test-image-blue.png")) },
            new() { Name = "microsoft", Img = await File.ReadAllBytesAsync(PathHelper.GetFile("images/test-image-green.png")) },
            new() { Name = "reddit", Img = await File.ReadAllBytesAsync(PathHelper.GetFile("images/test-image-gold.png")) },
        ];

        using var path = AutoDeletingPath.Create();
        await _excelExporter.ExportAsync(path.ToString(), value, configuration: new OpenXmlConfiguration { EnableWriteFilePath = false }, overwriteFile: true);

        var rows = await _excelImporter.QueryAsync<ImgExportTestDto>(path.ToString()).ToListAsync();
        Assert.True(rows.All(x => x.Img is null or []));
    }
}
