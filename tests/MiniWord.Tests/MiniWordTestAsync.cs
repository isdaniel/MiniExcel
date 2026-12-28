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

using System;
using System.Collections.Generic;
using System.Threading.Tasks;

using Apache.Luovell;
using MiniWordEngine = Apache.Luovell.MiniWord;
using Xunit;

namespace MiniWordTests
{
    public class MiniWordTestAsync
    {
        [Fact]
        public async Task TestForeachLoopInTablesAsync()
        {
            var path = PathHelper.GetTempFilePath();
            var templatePath = PathHelper.GetFile("TestForeachInTablesDemo.docx");
            var value = new Dictionary<string, object>()
            {
                ["TripHs"] = new List<Dictionary<string, object>>
                {
                    new Dictionary<string, object>
                    {
                        { "sDate", DateTime.Parse("2022-09-08 08:30:00") },
                        { "eDate", DateTime.Parse("2022-09-08 15:00:00") },
                        { "How", "Discussion requirement part1" },
                        {
                            "Details", new List<MiniWordForeach>()
                            {
                                new MiniWordForeach()
                                {
                                    Value = new Dictionary<string, object>()
                                    {
                                        {"Text", "Air"},
                                        {"Value", "Airplane"}
                                    },
                                    Separator = " | "
                                },
                                new MiniWordForeach()
                                {
                                    Value = new Dictionary<string, object>()
                                    {
                                        {"Text", "Parking"},
                                        {"Value", "Car"}
                                    },
                                    Separator = " / "
                                },
                                new MiniWordForeach()
                                {
                                    Value = new Dictionary<string, object>()
                                    {
                                        {"Text", "Hotel"},
                                        {"Value", "Room"}
                                    },
                                    Separator = ", "
                                },
                                new MiniWordForeach()
                                {
                                    Value = new Dictionary<string, object>()
                                    {
                                        {"Text", "Food"},
                                        {"Value", "Plate"}
                                    },
                                    Separator = ""
                                }
                            }
                        }
                    },
                    new Dictionary<string, object>
                    {
                        { "sDate", DateTime.Parse("2022-09-09 08:30:00") },
                        { "eDate", DateTime.Parse("2022-09-09 17:00:00") },
                        { "How", "Discussion requirement part2 and development" },
                        {
                            "Details", new List<MiniWordForeach>()
                            {
                                new MiniWordForeach()
                                {
                                    Value = new Dictionary<string, object>()
                                    {
                                        {"Text", "Air"},
                                        {"Value", "Airplane"}
                                    },
                                    Separator = " | "
                                },
                                new MiniWordForeach()
                                {
                                    Value = new Dictionary<string, object>()
                                    {
                                        {"Text", "Parking"},
                                        {"Value", "Car"}
                                    },
                                    Separator = " / "
                                },
                                new MiniWordForeach()
                                {
                                    Value = new Dictionary<string, object>()
                                    {
                                        {"Text", "Hotel"},
                                        {"Value", "Room"}
                                    },
                                    Separator = ", "
                                },
                                new MiniWordForeach()
                                {
                                    Value = new Dictionary<string, object>()
                                    {
                                        {"Text", "Food"},
                                        {"Value", "Plate"}
                                    },
                                    Separator = ""
                                }
                            }
                        }
                    }
                }
            };
            await MiniWordEngine.SaveAsByTemplateAsync(path, templatePath, value);
            //System.Diagnostics.Process.Start("explorer.exe", path);
            var xml = Helpers.GetZipFileContent(path, "word/document.xml");
            Assert.Contains(@"Discussion requirement part2 and development", xml);
            Assert.Contains(@"Discussion requirement part1", xml);
            Assert.Contains(
                "Air way to the Airplane | Parking way to the Car / Hotel way to the Room, Food way to the Plate", xml);
        }

        [Fact]
        public async Task MiniWordIfStatement_FirstIfAsync()
        {
            var path = PathHelper.GetTempFilePath();
            var templatePath = PathHelper.GetFile("TestIfStatement.docx");
            var value = new Dictionary<string, object>()
            {
                ["Name"] = new List<MiniWordHyperLink>(){
                    new MiniWordHyperLink(){
                        Url = "https://google.com",
                        Text = "測試連結22!!"
                    },
                    new MiniWordHyperLink(){
                        Url = "https://google1.com",
                        Text = "測試連結11!!"
                    }
                },
                ["Company_Name"] = "MiniSofteware",
                ["CreateDate"] = new DateTime(2021, 01, 01),
                ["VIP"] = true,
                ["Points"] = 123,
                ["APP"] = "Demo APP",
            };
            await MiniWordEngine.SaveAsByTemplateAsync(path, templatePath, value);
            //Console.WriteLine(path);
            var docXml = Helpers.GetZipFileContent(path, "word/document.xml");
            Assert.Contains("First if chosen: MiniSofteware", docXml);
            Assert.DoesNotContain("Second if chosen: MaxiSoftware", docXml);
            Assert.Contains("Points are greater than 100", docXml);
            Assert.Contains("CreateDate is not less than 2021", docXml);
            Assert.DoesNotContain("CreateDate is not greater than 2021", docXml);
        }

        [Fact]
        public async Task TestForeachLoopInTablesWithIfStatementAsync()
        {
            var path = PathHelper.GetTempFilePath();
            var templatePath = PathHelper.GetFile("TestForeachInTablesWithIfStatementDemo.docx");
            var value = new Dictionary<string, object>()
            {
                ["TripHs"] = new List<Dictionary<string, object>>
                {
                    new Dictionary<string, object>
                    {
                        { "sDate", DateTime.Parse("2022-09-08 08:30:00") },
                        { "eDate", DateTime.Parse("2022-09-08 15:00:00") },
                        { "How", "Discussion requirement part1" },
                        {
                            "Details", new List<MiniWordForeach>()
                            {
                                new MiniWordForeach()
                                {
                                    Value = new Dictionary<string, object>()
                                    {
                                        {"Text", "Air"},
                                        {"Value", "Airplane"}
                                    },
                                    Separator = " | "
                                },
                                new MiniWordForeach()
                                {
                                    Value = new Dictionary<string, object>()
                                    {
                                        {"Text", "Parking"},
                                        {"Value", "Car"}
                                    },
                                    Separator = " / "
                                },
                                new MiniWordForeach()
                                {
                                    Value = new Dictionary<string, object>()
                                    {
                                        {"Text", "Hotel"},
                                        {"Value", "Room"}
                                    },
                                    Separator = ", "
                                },
                                new MiniWordForeach()
                                {
                                    Value = new Dictionary<string, object>()
                                    {
                                        {"Text", "Food"},
                                        {"Value", "Plate"}
                                    },
                                    Separator = ""
                                }
                            }
                        }
                    },
                    new Dictionary<string, object>
                    {
                        { "sDate", DateTime.Parse("2022-09-09 08:30:00") },
                        { "eDate", DateTime.Parse("2022-09-09 17:00:00") },
                        { "How", "Discussion requirement part2 and development" },
                        {
                            "Details", new List<MiniWordForeach>()
                            {
                                new MiniWordForeach()
                                {
                                    Value = new Dictionary<string, object>()
                                    {
                                        {"Text", "Air"},
                                        {"Value", "Airplane"}
                                    },
                                    Separator = " | "
                                },
                                new MiniWordForeach()
                                {
                                    Value = new Dictionary<string, object>()
                                    {
                                        {"Text", "Parking"},
                                        {"Value", "Car"}
                                    },
                                    Separator = " / "
                                },
                                new MiniWordForeach()
                                {
                                    Value = new Dictionary<string, object>()
                                    {
                                        {"Text", "Hotel"},
                                        {"Value", "Room"}
                                    },
                                    Separator = ", "
                                },
                                new MiniWordForeach()
                                {
                                    Value = new Dictionary<string, object>()
                                    {
                                        {"Text", "Food"},
                                        {"Value", "Plate"}
                                    },
                                    Separator = ""
                                }
                            }
                        }
                    }
                }
            };
            await MiniWordEngine.SaveAsByTemplateAsync(path, templatePath, value);
            //System.Diagnostics.Process.Start("explorer.exe", path);
            var xml = Helpers.GetZipFileContent(path, "word/document.xml");
            Assert.Contains(@"Discussion requirement part2 and development", xml);
            Assert.Contains(@"Discussion requirement part1", xml);
            Assert.Contains("Air way to the Airplane | Hotel way to the Room", xml);
        }
    }
}
