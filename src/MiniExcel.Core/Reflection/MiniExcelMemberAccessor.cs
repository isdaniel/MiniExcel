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

using System.Collections.Concurrent;
using Apache.Luovell.Core.Exceptions;

namespace Apache.Luovell.Core.Reflection;

public class MiniExcelMemberAccessor
{
    // Building an accessor compiles two expression trees (getter and setter) and the result never changes, so one is shared per member. Only the accessor is cached. MiniExcelColumnMapping must not be: SortMappings assigns ExcelColumnIndex on it and the DynamicColumns of the configuration override what the attributes say.
    // The accessors are kept per type, not per MemberInfo. Reflection holds the MemberInfo objects of a type only weakly, so a table keyed by MemberInfo loses an entry at a collection as soon as nothing else refers to the member, and the next call compiles everything again. Expression.Property keeps its property alive only in a small shared cache that other expression trees push it out of, and Expression.Field not at all, so that cannot be relied on. The dictionary below holds the members strongly, which is also what makes reflection return the same MemberInfo objects for as long as the type is loaded.
    // The table holds the type weakly, so a row type from a collectible assembly can still be unloaded and takes its accessors with it. It must be the type the member was reflected from (ReflectedType), because that is the type the MemberInfo refers to: for an inherited member the declaring type may stay loaded and would pin a collectible derived type.
    private static readonly ConditionalWeakTable<Type, ConcurrentDictionary<MemberInfo, MiniExcelMemberAccessor>> Accessors = new();

    private readonly MemberGetter? _getter;
    private readonly MemberSetter? _setter;

    public MiniExcelMemberAccessor(MemberInfo member)
    {
        Name = member.Name;
        MemberInfo = member;
        
        var type = member switch
        {
            PropertyInfo p => p.PropertyType,
            FieldInfo f => f.FieldType,
            _ => throw new InvalidMappingException("Only properties and fields can be mapped", member.DeclaringType!, member) // unreachable exception
        };

        var nullableType = Nullable.GetUnderlyingType(type);
        IsNullable = nullableType is not null;
        Type = nullableType ?? type;

        if (member is PropertyInfo property && property.GetIndexParameters().Length != 0)
        {
            const string msg = "Types containing indexers cannot be serialized. Please remove them or decorate them with MiniExcelIgnoreAttribute.";
            throw new MemberNotSerializableException(msg, member);
        }

        if (member is FieldInfo or PropertyInfo { CanRead: true })
        {
            CanRead = true;
            _getter = new MemberGetter(member);
        }

        if (member is FieldInfo { IsInitOnly: false } || (member is PropertyInfo prop && prop.GetSetMethod() is not null))
        {
            CanWrite = true;
            _setter = new MemberSetter(member);
        }
    }

    // A constructor that throws adds nothing, so an unmappable member keeps failing on every call.
    internal static MiniExcelMemberAccessor GetOrCreate(MemberInfo member)
    {
        var accessorsOfType = Accessors.GetValue(member.ReflectedType ?? member.DeclaringType!, static _ => new());
        return accessorsOfType.GetOrAdd(member, static m => new MiniExcelMemberAccessor(m));
    }

    public string Name { get; private set; }
    public Type Type { get; private set; }
    public MemberInfo MemberInfo { get; private set; }
    public bool IsNullable { get; private set; }
    public bool CanRead { get; private set; }
    public bool CanWrite { get; private set; }

    public object? GetValue(object instance) => _getter is not null
        ? _getter.Invoke(instance)
        : throw new InvalidOperationException($"The value of member \"{Name}\" cannot be retrieved");

    public void SetValue(object instance, object? value)
    {
        if (_setter is null)
            throw new InvalidOperationException($"The value of member \"{Name}\" cannot be set");
            
        _setter.Invoke(instance, value);
    }
}
