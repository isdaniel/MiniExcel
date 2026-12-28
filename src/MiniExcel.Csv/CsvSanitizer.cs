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

namespace Apache.Luovell.Csv;

public static class CsvSanitizer
{
    /// <summary>If content contains special characters then use "{value}" format</summary>
    public static string SanitizeCsvField(string? value, CsvConfiguration configuration)
    {
        if (value is null)
            return string.Empty;

        if (value.Contains('"'))
        {
            value = value.Replace("\"", "\"\"");
            return $"\"{value}\"";
        }
            
        var shouldQuote = configuration.AlwaysQuote ||
                          (configuration.QuoteWhitespaces && value.Contains(' ')) ||
                          value.Contains(configuration.Seperator.ToString()) ||
                          value.Contains('\r') ||
                          value.Contains('\n');
            
        return shouldQuote ? $"\"{value}\"" : value;
    }
}