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

namespace Apache.Luovell.OpenXml.Tests.Cells;

public class QueryCellsWithMetadataTests
{
    private readonly OpenXmlImporter _excelImporter = MiniExcelV2.Importers.GetOpenXmlImporter();

    [Fact]
    public void QueryCellsWithMetadata_ReportsFormulasAndFontColors()
    {
        using var stream = QueryCellsWithMetadataAsyncTests.CreateWorkbook();
        var cells = _excelImporter.QueryCellsWithMetadata(stream).ToDictionary(c => c.Reference);

        Assert.False(cells["A1"].HasFormula);
        Assert.True(cells["B1"].HasFormula);
        Assert.Equal("A1*2", cells["B1"].Formula);
        Assert.Equal(2d, cells["B1"].Value);
        Assert.True(cells["B2"].HasFormula);
        Assert.Null(cells["B2"].Formula);

        Assert.Equal("FFFF0000", cells["A2"].FontColor?.Rgb);
        Assert.Equal(1, cells["A3"].FontColor?.Theme);
    }
}
