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

namespace Apache.Luovell.OpenXml.Templates;

public class OpenXmlValueExtractor : IInputValueExtractor
{
    public IDictionary<string, object?> ToValueDictionary(object valueObject)
        => valueObject is Dictionary<string, object> valueDictionary
            ? GetValuesFromDictionary(valueDictionary)
            : GetValuesFromObject(valueObject);

    private static Dictionary<string, object?> GetValuesFromDictionary(Dictionary<string, object> valueDictionary)
    {
        return valueDictionary.ToDictionary(
            x => x.Key,
            x => x.Value is IDataReader dataReader
                ? dataReader.ToEnumerableDictionaries().ToList()
                : x.Value)!;
    }

    private static Dictionary<string, object?> GetValuesFromObject(object valueObject)
    {
        var type = valueObject.GetType();

        //todo: consider throwing an exception if a property has indexer instead of silently ignoring it
        var propertyValues = type
            .GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Where(property => property.CanRead && property.GetIndexParameters().Length == 0)
            .Select(property => new { property.Name, Value = property.GetValue(valueObject) });

        var fieldValues = type
            .GetFields(BindingFlags.Public | BindingFlags.Instance)
            .Select(field => new { field.Name, Value = field.GetValue(valueObject) });

        return propertyValues
            .Concat(fieldValues)
            .ToDictionary(x => x.Name, x => x.Value);
    }
}