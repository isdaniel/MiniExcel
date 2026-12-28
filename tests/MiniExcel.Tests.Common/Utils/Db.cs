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

using Microsoft.Data.Sqlite;
using System.Text;

namespace Apache.Luovell.Tests.Common.Utils;

public static class Db
{
    public static SqliteConnection GetConnection(string connectionString = "Data Source=:memory:") => new(connectionString);

    public static string GenerateDummyQuery(List<Dictionary<string, object>> data)
    {
        if (data is null or [])
            throw new ArgumentException("The data list cannot be null or empty.");

        var queryBuilder = new StringBuilder();

        for (int i = 0; i < data.Count; i++)
        {
            var row = data[i];
            var selectStatement = new StringBuilder("SELECT ");

            foreach (var (columnName, value) in row)
            {
                // Format value based on its type
                var formattedValue = value switch
                {
                    string str => $"'{str.Replace("'", "''")}'", // Escape single quotes in strings
                    DateTime dt => $"'{dt:yyyy-MM-dd HH:mm:ss}'", // Format datetime as string
                    bool b => b ? "1" : "0", // Convert boolean to 1 or 0
                    _ => value.ToString() // Use value as-is for numbers and other types
                };

                selectStatement.Append($"{formattedValue} AS {columnName}, ");
            }

            // Remove the trailing comma and space
            selectStatement.Length -= 2;

            // Add UNION ALL between each row, except for the last one
            if (i < data.Count - 1)
                selectStatement.Append(" UNION ALL ");

            queryBuilder.AppendLine(selectStatement.ToString());
        }

        return queryBuilder.ToString();
    }
}