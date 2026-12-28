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
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using Apache.Luovell.Core.Exceptions;
using Apache.Luovell.Core.Reflection;

namespace Apache.Luovell.OpenXml.Tests.Reflection;

public class MemberAccessorCacheTests
{
    private readonly OpenXmlExporter _exporter = MiniExcelV2.Exporters.GetOpenXmlExporter();
    private readonly OpenXmlImporter _importer = MiniExcelV2.Importers.GetOpenXmlImporter();

    public class Person
    {
        public string Name { get; set; } = "Jack";
        public int Age { get; set; } = 30;
        public string City { get; set; } = "Rome";
    }

    // Some members have an explicit index, the others get theirs from SortMappings, which writes it onto the mapping.
    public class PartlyIndexed
    {
        [MiniExcelColumnIndex(3)] public string D { get; set; } = "d";
        public string A { get; set; } = "a";
        [MiniExcelColumnIndex(0)] public string Z { get; set; } = "z";
        public string B { get; set; } = "b";
    }

    public class WithIndexer
    {
        public string Name { get; set; } = "n";
        public string this[int i] => "x";
    }

    public class WithIgnoredIndexer
    {
        public string Name { get; set; } = "n";
        [MiniExcelIgnore] public string this[int i] => "x";
    }

    public class Base { public string A { get; set; } = "a"; }
    public class Derived : Base { public string B { get; set; } = "b"; }

    public class PublicFieldBase { public string Name = "n"; }

    // Declared only for the concurrency test, so no other test has warmed anything for it.
    public class NeverSeenBefore
    {
        public string P1 { get; set; } = "1";
        public int P2 { get; set; } = 2;
        public double P3 { get; set; } = 3.5;
        public bool P4 { get; set; } = true;
    }

    // Each of these is used by exactly one garbage-collection test, so nothing else in the process ever asks reflection for their members or builds an expression tree over them. After a collection only the cache under test can still hold on to their MemberInfo.
    public class OnlyForThePropertyGcTest { public string Name { get; set; } = "n"; }
    public class OnlyForTheChurnGcTest { public string Name { get; set; } = "n"; }
    public class OnlyForTheFieldGcTest { [MiniExcelColumnIndex(0)] public string Field = "f"; }
    public class OnlyForTheMappingsGcTest { [MiniExcelColumnIndex(0)] public string Field = "f"; }

    public class PersonForRead
    {
        public string? Name { get; set; }
        public int Age { get; set; }
        public string? City { get; set; }
    }

    private List<IDictionary<string, object?>> ExportAndRead(object rows, OpenXmlConfiguration? configuration = null)
    {
        using var stream = new MemoryStream();
        _exporter.Export(stream, rows, configuration: configuration);
        stream.Position = 0;
        return _importer.Query(stream, true).Cast<IDictionary<string, object?>>().ToList();
    }

    private string[] Headers(object rows, OpenXmlConfiguration? configuration = null) =>
        ExportAndRead(rows, configuration)[0].Keys.ToArray();

    [Fact]
    public void EachExportUsesOnlyItsOwnDynamicColumns()
    {
        var rows = new[] { new Person() };

        var renamed = new OpenXmlConfiguration
        {
            DynamicColumns =
            [
                new DynamicExcelColumn("Name") { Name = "Full name" },
                new DynamicExcelColumn("City") { Ignore = true }
            ]
        };
        var renamedAgain = new OpenXmlConfiguration
        {
            DynamicColumns = [new DynamicExcelColumn("Age") { Name = "Years" }]
        };

        Assert.Equal(["Full name", "Age"], Headers(rows, renamed));
        Assert.Equal(["Name", "Age", "City"], Headers(rows));
        Assert.Equal(["Name", "Years", "City"], Headers(rows, renamedAgain));
        Assert.Equal(["Full name", "Age"], Headers(rows, renamed));
    }

    [Fact]
    public void ExportingTheSameTypeTwiceKeepsTheColumnOrder()
    {
        var rows = new[] { new PartlyIndexed() };

        var first = Headers(rows);
        var second = Headers(rows);
        var third = Headers(rows);

        Assert.Equal(first, second);
        Assert.Equal(first, third);
        Assert.Equal(4, first.Length);
    }

    [Fact]
    public void AnIndexAssignedForOneExportDoesNotLeakIntoTheNext()
    {
        var rows = new[] { new Person() };
        var cityFirst = new OpenXmlConfiguration
        {
            DynamicColumns = [new DynamicExcelColumn("City") { Index = 0 }]
        };

        // SortMappings writes Name = 1 and Age = 2 onto the mappings of the first call
        Assert.Equal(["City", "Name", "Age"], Headers(rows, cityFirst));
        Assert.Equal(["Name", "Age", "City"], Headers(rows));
        Assert.Equal(["City", "Name", "Age"], Headers(rows, cityFirst));
    }

    [Fact]
    public void ATypeThatCannotBeMappedFailsOnEveryExport()
    {
        var rows = new[] { new WithIndexer() };

        Assert.Throws<MemberNotSerializableException>(() => ExportAndRead(rows));
        Assert.Throws<MemberNotSerializableException>(() => ExportAndRead(rows));
    }

    [Fact]
    public void AnIgnoredIndexerNeverGetsInTheWay()
    {
        var rows = new[] { new WithIgnoredIndexer() };

        Assert.Equal(["Name"], Headers(rows));
        Assert.Equal(["Name"], Headers(rows));
    }

    [Fact]
    public void BaseAndDerivedExportCorrectlyInEitherOrder()
    {
        var derivedFirst = ExportAndRead(new[] { new Derived() })[0];
        var baseRow = ExportAndRead(new[] { new Base() })[0];
        var derivedAgain = ExportAndRead(new[] { new Derived() })[0];

        Assert.Equal("a", baseRow["A"]);
        Assert.Single(baseRow);
        Assert.Equal("a", derivedFirst["A"]);
        Assert.Equal("b", derivedFirst["B"]);
        Assert.Equal(derivedFirst.Keys, derivedAgain.Keys);
    }

    [Fact]
    public void FirstExportsOfAnUnseenTypeFromManyThreadsAgree()
    {
        var results = Enumerable.Range(0, 32)
            .AsParallel().WithDegreeOfParallelism(8)
            .Select(_ => string.Join(",", Headers(new[] { new NeverSeenBefore() })))
            .Distinct()
            .ToArray();

        Assert.Equal(["P1,P2,P3,P4"], results);
    }

    [Fact]
    public void EachQueryUsesOnlyItsOwnDynamicColumns()
    {
        using var file = new MemoryStream();
        _exporter.Export(file, new[] { new Person() });
        var bytes = file.ToArray();

        var townInsteadOfCity = new OpenXmlConfiguration
        {
            DynamicColumns = [new DynamicExcelColumn("City") { Name = "Town" }]
        };

        var withoutCity = _importer.Query<PersonForRead>(new MemoryStream(bytes), configuration: townInsteadOfCity).Single();
        var plain = _importer.Query<PersonForRead>(new MemoryStream(bytes)).Single();
        var withoutCityAgain = _importer.Query<PersonForRead>(new MemoryStream(bytes), configuration: townInsteadOfCity).Single();

        Assert.Null(withoutCity.City);
        Assert.Equal("Rome", plain.City);
        Assert.Null(withoutCityAgain.City);
        Assert.Equal("Jack", withoutCity.Name);
    }

    [Fact]
    public void TheSameMemberGivesTheSameAccessor()
    {
        var member = typeof(Person).GetProperty(nameof(Person.Name))!;

        Assert.Same(MiniExcelMemberAccessor.GetOrCreate(member), MiniExcelMemberAccessor.GetOrCreate(member));
    }

    // Reflection holds the MemberInfo objects of a type only weakly: once nothing else refers to them, a collection drops them and
    // the next GetProperty or GetField returns new ones. A cache keyed by MemberInfo then loses its entries and every export after
    // that compiles all its accessors again. Only a WeakReference leaves the helpers below, so between two calls nothing but the cache refers to an accessor.
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static WeakReference CacheAnAccessorAndForgetIt(Type type, string member) =>
        new(MiniExcelMemberAccessor.GetOrCreate(type.GetMember(member).Single()));

    private static MemberInfo GetMemberAgain(Type type, string member) => type.GetMember(member).Single();

    private static void CollectGarbage()
    {
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
    }

    // Expression.Property remembers the getter of every property in a small process-wide cache in which a new entry displaces an old one,
    // and that is what happens to keep a PropertyInfo alive after its accessor has been built. Expression.Field has no such cache.
    // So the cache of accessors must not rely on it: any other user of expression trees in the process pushes the entry out.
    // The cache has 128 slots and an entry survives a new one only if it hashes elsewhere, so after n other getters it is still there with
    // probability (127/128)^n, about 1.5e-7 for the 2000 required here.
    private static void PushOutWhatExpressionTreesRemember()
    {
        Assembly[] assemblies = [typeof(object).Assembly, typeof(Enumerable).Assembly, typeof(Expression).Assembly, typeof(System.Xml.XmlReader).Assembly, typeof(Uri).Assembly];

        var properties = 0;
        foreach (var type in assemblies.SelectMany(a => a.GetExportedTypes()).Where(t => !t.ContainsGenericParameters))
        {
            foreach (var property in type.GetProperties(BindingFlags.Public | BindingFlags.Instance))
            {
                try
                {
                    _ = Expression.Property(Expression.Parameter(type), property);
                    properties++;
                }
                catch (ArgumentException) { } // by-ref-like types, indexers, write-only properties
            }
        }

        Assert.True(properties >= 2000, $"only {properties} properties went through Expression.Property");
    }

    [Fact]
    public void TheAccessorOfAPropertyOutlivesAGarbageCollection()
    {
        var weak = CacheAnAccessorAndForgetIt(typeof(OnlyForThePropertyGcTest), nameof(OnlyForThePropertyGcTest.Name));

        CollectGarbage();

        Assert.True(weak.IsAlive);
        // a MemberInfo fetched again must still find the entry
        Assert.Same(weak.Target, MiniExcelMemberAccessor.GetOrCreate(GetMemberAgain(typeof(OnlyForThePropertyGcTest), nameof(OnlyForThePropertyGcTest.Name))));
    }

    [Fact]
    public void TheAccessorOfAPropertyOutlivesOtherExpressionTreesAndAGarbageCollection()
    {
        var weak = CacheAnAccessorAndForgetIt(typeof(OnlyForTheChurnGcTest), nameof(OnlyForTheChurnGcTest.Name));

        PushOutWhatExpressionTreesRemember();
        CollectGarbage();

        Assert.True(weak.IsAlive);
        Assert.Same(weak.Target, MiniExcelMemberAccessor.GetOrCreate(GetMemberAgain(typeof(OnlyForTheChurnGcTest), nameof(OnlyForTheChurnGcTest.Name))));
    }

    [Fact]
    public void TheAccessorOfAFieldOutlivesAGarbageCollection()
    {
        var weak = CacheAnAccessorAndForgetIt(typeof(OnlyForTheFieldGcTest), nameof(OnlyForTheFieldGcTest.Field));

        CollectGarbage();

        Assert.True(weak.IsAlive);
        Assert.Same(weak.Target, MiniExcelMemberAccessor.GetOrCreate(GetMemberAgain(typeof(OnlyForTheFieldGcTest), nameof(OnlyForTheFieldGcTest.Field))));
    }

    // The same through the code path of an export or a query, which asks reflection for the members of the type on every call.
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static WeakReference MapATypeAndForgetTheMappings()
    {
        Assert.True(ColumnMappingsProvider.TryGetColumnMappings(typeof(OnlyForTheMappingsGcTest), new OpenXmlConfiguration(), out var mappings));
        return new WeakReference(mappings[0]!.MemberAccessor);
    }

    [Fact]
    public void ASecondMappingCallAfterAGarbageCollectionGetsTheSameAccessor()
    {
        var weak = MapATypeAndForgetTheMappings();

        CollectGarbage();

        Assert.True(weak.IsAlive);
        Assert.True(ColumnMappingsProvider.TryGetColumnMappings(typeof(OnlyForTheMappingsGcTest), new OpenXmlConfiguration(), out var again));
        Assert.Same(weak.Target, again[0]!.MemberAccessor);
    }

    [Fact]
    public void AFailedConstructionIsNotCached()
    {
        var indexer = typeof(WithIndexer).GetProperty("Item")!;

        Assert.Throws<MemberNotSerializableException>(() => MiniExcelMemberAccessor.GetOrCreate(indexer));
        Assert.Throws<MemberNotSerializableException>(() => MiniExcelMemberAccessor.GetOrCreate(indexer));
    }

    [Fact]
    public void MappingsShareTheAccessorButNeverTheMapping()
    {
        var configuration = new OpenXmlConfiguration();
        Assert.True(ColumnMappingsProvider.TryGetColumnMappings(typeof(Person), configuration, out var first));
        Assert.True(ColumnMappingsProvider.TryGetColumnMappings(typeof(Person), configuration, out var second));

        Assert.NotSame(first[0], second[0]);
        Assert.Same(first[0]!.MemberAccessor, second[0]!.MemberAccessor);

        // SortMappings writes the index onto the mapping; one call must not see what another did
        first[0]!.ExcelColumnIndex = 99;
        first[0]!.ExcelColumnName = "changed";
        Assert.True(ColumnMappingsProvider.TryGetColumnMappings(typeof(Person), configuration, out var third));
        Assert.Equal(0, third[0]!.ExcelColumnIndex);
        Assert.Equal("Name", third[0]!.ExcelColumnName);
    }

    // Builds a row type in a collectible assembly, makes an accessor for its Name member through makeAccessor and uses it.
    // Without a base type the row declares the property Name itself. With one it inherits the field Name, so the FieldInfo is declared
    // by a type that stays loaded while the row type does not. (A field and not a property: on .NET 8 and 9 Expression.Property keeps the
    // getter of an inherited property in a process-wide cache and through it the row type, with or without the cache under test.)
    // Only a WeakReference to the type leaves this method, so nothing here keeps the type alive afterwards.
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static WeakReference UseARowTypeFromACollectibleAssembly(Func<MemberInfo, MiniExcelMemberAccessor> makeAccessor, Type? baseType = null)
    {
        var assembly = AssemblyBuilder.DefineDynamicAssembly(
            new AssemblyName("CollectibleRows_" + Guid.NewGuid().ToString("N")), AssemblyBuilderAccess.RunAndCollect);
        var row = assembly.DefineDynamicModule("Main").DefineType("Row", TypeAttributes.Public | TypeAttributes.Class, baseType);
        row.DefineDefaultConstructor(MethodAttributes.Public);

        if (baseType is null)
            DefineNameProperty(row);

        var type = row.CreateType();
        var accessor = makeAccessor(baseType is null ? type.GetProperty("Name")! : type.GetField("Name")!);
        var instance = Activator.CreateInstance(type)!;
        accessor.SetValue(instance, "x");
        Assert.Equal("x", accessor.GetValue(instance));

        return new WeakReference(type);
    }

    private static void DefineNameProperty(TypeBuilder row)
    {
        var field = row.DefineField("_name", typeof(string), FieldAttributes.Private);
        const MethodAttributes accessorAttributes = MethodAttributes.Public | MethodAttributes.SpecialName | MethodAttributes.HideBySig;

        var getter = row.DefineMethod("get_Name", accessorAttributes, typeof(string), Type.EmptyTypes);
        var il = getter.GetILGenerator();
        il.Emit(OpCodes.Ldarg_0);
        il.Emit(OpCodes.Ldfld, field);
        il.Emit(OpCodes.Ret);

        var setter = row.DefineMethod("set_Name", accessorAttributes, typeof(void), [typeof(string)]);
        il = setter.GetILGenerator();
        il.Emit(OpCodes.Ldarg_0);
        il.Emit(OpCodes.Ldarg_1);
        il.Emit(OpCodes.Stfld, field);
        il.Emit(OpCodes.Ret);

        var property = row.DefineProperty("Name", PropertyAttributes.None, typeof(string), null);
        property.SetGetMethod(getter);
        property.SetSetMethod(setter);
    }

    private static bool IsUnloaded(WeakReference reference)
    {
        for (var i = 0; i < 20 && reference.IsAlive; i++)
        {
            GC.Collect();
            GC.WaitForPendingFinalizers();
        }

        return !reference.IsAlive;
    }

    // Control: the compiled getter and setter alone do not keep a collectible type alive, so a failure of the next test is the cache's doing.
    [Fact]
    public void AnAccessorThatIsNotCachedDoesNotKeepACollectibleRowTypeAlive()
    {
        var type = UseARowTypeFromACollectibleAssembly(m => new MiniExcelMemberAccessor(m));

        Assert.True(IsUnloaded(type));
    }

    [Fact]
    public void AnAccessorThatIsNotCachedDoesNotKeepACollectibleRowTypeAliveThatInheritsItsMembers()
    {
        var type = UseARowTypeFromACollectibleAssembly(m => new MiniExcelMemberAccessor(m), typeof(PublicFieldBase));

        Assert.True(IsUnloaded(type));
    }

    [Fact]
    public void TheCacheDoesNotKeepACollectibleRowTypeAlive()
    {
        var type = UseARowTypeFromACollectibleAssembly(MiniExcelMemberAccessor.GetOrCreate);

        Assert.True(IsUnloaded(type));
    }

    // The inherited Name is declared by PublicFieldBase, which never unloads, but it is the FieldInfo of the row type (ReflectedType)
    // and holds on to it. A cache kept under the declaring type would pin the row type through it.
    [Fact]
    public void TheCacheDoesNotKeepACollectibleRowTypeAliveThatInheritsItsMembers()
    {
        var type = UseARowTypeFromACollectibleAssembly(MiniExcelMemberAccessor.GetOrCreate, typeof(PublicFieldBase));

        Assert.True(IsUnloaded(type));
    }
}
