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

namespace Apache.Luovell.Extensions
{
    using System;
    using System.Collections;
    using System.Collections.Generic;
    using System.ComponentModel;
    using System.Dynamic;

	internal static class ObjectExtension
	{
		internal static Dictionary<string, object> ToDictionary(this object value)
		{
			if (value == null)
				return new Dictionary<string, object>();
			else if (value is Dictionary<string, object> dicStr)
				return dicStr;
			else if (value is ExpandoObject)
				return new Dictionary<string, object>(value as ExpandoObject);

			if (IsStrongTypeEnumerable(value))
				throw new Exception("The parameter cannot be a collection type");
			else
			{
				Dictionary<string, object> reuslt = new Dictionary<string, object>();
				PropertyDescriptorCollection props = TypeDescriptor.GetProperties(value);
				foreach (PropertyDescriptor prop in props)
				{
					object val1 = prop.GetValue(value);

					if (IsStrongTypeEnumerable(val1))
					{
						var isValueOrStringType = false;
						List<Dictionary<string, object>> sx = new List<Dictionary<string, object>>();
						foreach (object val1item in (IEnumerable)val1)
						{
							if (val1item == null)
							{
								sx.Add(new Dictionary<string, object>());
								continue;
							}
							// not custom type
							if (val1item is string || val1item is DateTime || value.GetType().IsValueType)
							{
								isValueOrStringType = true;
								reuslt.Add(prop.Name, val1);
								break;
							}
							if (val1item is Dictionary<string, object> dicStr)
							{
								sx.Add(dicStr);
								continue;
							}
							else if (val1item is ExpandoObject)
							{
								sx.Add(new Dictionary<string, object>(value as ExpandoObject));
								continue;
							}

							PropertyDescriptorCollection props2 = TypeDescriptor.GetProperties(val1item);
							Dictionary<string, object> reuslt2 = new Dictionary<string, object>();
							foreach (PropertyDescriptor prop2 in props2)
							{
								object val2 = prop2.GetValue(val1item);
								reuslt2.Add(prop2.Name, val2);
							}
							sx.Add(reuslt2);
						}
						if (!isValueOrStringType)
							reuslt.Add(prop.Name, sx);
					}
					else
					{
						reuslt.Add(prop.Name, val1);
					}
				}
				return reuslt;
			}
		}
		internal static bool IsStrongTypeEnumerable(this object obj)
		{
            return obj is IEnumerable && !(obj is string) && !(obj is char[]) && !(obj is string[]) && !(obj is MiniWordColorText[]);
        }
	}
}