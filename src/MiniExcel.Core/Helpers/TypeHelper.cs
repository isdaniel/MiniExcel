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

namespace Apache.Luovell.Core.Helpers;

public static class TypeHelper
{
    public static IEnumerable<IDictionary<string, object>> ToEnumerableDictionaries(this IDataReader reader)
    {
        while (reader.Read())
        {
            yield return Enumerable
                .Range(0, reader.FieldCount)
                .ToDictionary(reader.GetName, reader.GetValue);
        }
    }

    /// <summary>
    /// From : https://stackoverflow.com/questions/906499/getting-type-t-from-ienumerablet
    /// </summary>
    internal static IEnumerable<Type?> GetGenericIEnumerables(object o)
    {
        return o.GetType()
            .GetInterfaces()
            .Where(t => t.IsGenericType && t.GetGenericTypeDefinition() == typeof(IEnumerable<>))
            .Select(t => t.GetGenericArguments()[0]);
    }

    public static bool IsNumericType(Type? type, bool isNullableUnderlyingType = false)
    {
        if (type is null)
            return false;

        if (isNullableUnderlyingType)
            type = Nullable.GetUnderlyingType(type) ?? type;

        // True for all numeric types except bool, sbyte and byte
        return Type.GetTypeCode(type) is >= TypeCode.Int16 and <= TypeCode.Decimal;
    }

    internal static bool IsAsyncEnumerable(this Type type, out Type? genericArgument)
    {
        var asyncEnumrableInterfaceType = type
            .GetInterfaces()
            .FirstOrDefault(i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IAsyncEnumerable<>));
        
        genericArgument = asyncEnumrableInterfaceType?.GetGenericArguments().FirstOrDefault();
        return genericArgument is not null;
    }
}
