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

namespace Apache.Luovell.Core.WriteAdapters;

public static class MiniExcelWriteAdapterFactory
{
    public static bool TryGetAsyncWriteAdapter(object values, MiniExcelBaseConfiguration configuration, out IMiniExcelWriteAdapterAsync? writeAdapter)
    {
        writeAdapter = null;
        if (values.GetType().IsAsyncEnumerable(out var genericArgument))
        {
            var writeAdapterType = typeof(AsyncEnumerableWriteAdapter<>).MakeGenericType(genericArgument!);
            writeAdapter = Activator.CreateInstance(writeAdapterType, values, configuration) as IMiniExcelWriteAdapterAsync;
            return true;
        }
        return false;
    }

    public static IMiniExcelWriteAdapter GetWriteAdapter(object values, MiniExcelBaseConfiguration configuration)
    {
        return values switch
        {
            IMappingCellStream mappingStream => mappingStream.CreateAdapter(),
            IDataReader dataReader => new DataReaderWriteAdapter(dataReader, configuration),
            IEnumerable enumerable => new EnumerableWriteAdapter(enumerable, configuration),
            DataTable dataTable => new DataTableWriteAdapter(dataTable, configuration),
            _ => throw new NotImplementedException()
        };
    }
}