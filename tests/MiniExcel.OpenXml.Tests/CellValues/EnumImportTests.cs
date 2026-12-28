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

namespace Apache.Luovell.OpenXml.Tests.CellValues;

public class EnumImportTests
{
    public enum Status { Ready = 1, READY = 2, Pending = 3 }

    public enum DescribedStatus
    {
        [Description("First")] Ready = 1,
        [Description("Second")] READY = 2
    }

    public class Row
    {
        public Status State { get; set; }
        public DescribedStatus Result { get; set; }
    }

    [Theory]
    [InlineData("READY", "Second", Status.READY, DescribedStatus.READY)]
    [InlineData("Ready", "First", Status.Ready, DescribedStatus.Ready)]
    [InlineData("pending", "2", Status.Pending, DescribedStatus.READY)]
    public void ImportPreservesExactNamesAndDescriptions(string state, string result, Status expectedState, DescribedStatus expectedResult)
    {
        using var stream = new MemoryStream();
        MiniExcelV2.Exporters.GetOpenXmlExporter().Export(stream, new[] { new { State = state, Result = result } });
        stream.Position = 0;

        var row = MiniExcelV2.Importers.GetOpenXmlImporter().Query<Row>(stream).Single();

        Assert.Equal(expectedState, row.State);
        Assert.Equal(expectedResult, row.Result);
    }
}
