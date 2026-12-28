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

using System.Text.Json;
using Apache.Luovell.OpenXml;

namespace Apache.Luovell.Samples.MinimalApis;

internal static class Endpoints
{
    private static readonly OpenXmlImporter Importer = MiniExcelV2.Importers.GetOpenXmlImporter();
    private static readonly OpenXmlExporter Exporter = MiniExcelV2.Exporters.GetOpenXmlExporter();
    private static readonly OpenXmlTemplater Templater = MiniExcelV2.Templaters.GetOpenXmlTemplater();

    internal static RouteGroupBuilder MapExcelApi(this IEndpointRouteBuilder builder)
    {
        var group = builder.MapGroup("api");

        group.MapImportExcel();
        group.MapExportExcel();
        group.MapFillExcelTemplate();

        return group.DisableAntiforgery();
    }

    private static RouteHandlerBuilder MapExportExcel(this IEndpointRouteBuilder builder)
    {
        return builder.MapGet("export", async () =>
        {
            object[] values = 
            [
                new { Column1 = "MiniExcel", Column2 = 1 },
                new { Column1 = "Github", Column2 = 2}
            ];
            
            var memoryStream = new MemoryStream();
            await Exporter.ExportAsync(memoryStream, values);
            memoryStream.Seek(0, SeekOrigin.Begin);
            
            return Results.Stream(memoryStream, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", "export_demo.xlsx");
        });
    }

    private static RouteHandlerBuilder MapFillExcelTemplate(this IEndpointRouteBuilder builder)
    {
        return builder.MapGet("template", async () =>
        {
            var value = new Dictionary<string, object>
            {
                ["title"] = "FooCompany",
                
                ["managers"] = new[] 
                {
                    new { name = "Jack", department = "HR" },
                    new { name = "Loan", department = "IT" }
                },
                
                ["employees"] = new[] 
                {
                    new { name = "Wade", department = "HR" },
                    new { name = "Felix", department = "HR" },
                    new { name = "Eric", department = "IT" },
                    new { name = "Keaton", department = "IT" }
                }
            };

            var memoryStream = new MemoryStream();
            await Templater.FillTemplateAsync(memoryStream, "TestTemplateComplex.xlsx", value);
            memoryStream.Seek(0, SeekOrigin.Begin);
            
            return Results.Stream(memoryStream, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", "template_demo.xlsx");
        });
    }

    private static RouteHandlerBuilder MapImportExcel(this IEndpointRouteBuilder builder)
    {
        return builder.MapPost("import", async (IFormFile file) =>
        {
            var stream = new MemoryStream();
            await file.CopyToAsync(stream);

            var result = new List<dynamic>();
            await foreach (var item in Importer.QueryAsync(stream, hasHeaderRow: true))
            {
                // your logic here
                result.Add(item);
            }

            var limit = Math.Min(10, result.Count);
            return Results.Ok("File uploaded successfully\ndata: "+ JsonSerializer.Serialize(result.Take(limit)));
        });
    }
}