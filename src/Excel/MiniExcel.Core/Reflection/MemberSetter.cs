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

using System.Linq.Expressions;

namespace Apache.Luovell.Core.Reflection;

public class MemberSetter
{
    private readonly Action<object, object?> _setFunc;

    public MemberSetter(MemberInfo property)
    {
        if (property is null)
            throw new ArgumentNullException(nameof(property));
        
        _setFunc = CreateSetterDelegate(property);
    }

    public void Invoke(object instance, object? value)
    {
        _setFunc.Invoke(instance, value);
    }

    private static Action<object, object?> CreateSetterDelegate(MemberInfo member)
    {
        var paramInstance = Expression.Parameter(typeof(object));
        var paramValue = Expression.Parameter(typeof(object));

        var bodyInstance = Expression.Convert(paramInstance, member.DeclaringType!);
        
        var memberAccess = Expression.MakeMemberAccess(bodyInstance, member);
        var bodyValue = Expression.Convert(paramValue, memberAccess.Type);
        var assignExp = Expression.Assign(memberAccess, bodyValue);

        return Expression.Lambda<Action<object, object?>>(assignExp, paramInstance, paramValue).Compile();
    }
}
