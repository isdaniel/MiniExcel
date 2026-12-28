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

using System.Collections;
using System.Collections.Immutable;
using System.Collections.ObjectModel;

namespace Apache.Luovell.Csv.Tests.Main;

/// <summary>
/// Pins how the exporter derives the columns from the element type of a sequence: the element type
/// is the type argument of the <see cref="IEnumerable{T}"/> the sequence implements, so an empty
/// sequence still gets its header and a sequence of a base type is exported with the columns of that base type.
/// </summary>
public class CsvExportElementTypeTests
{
    private readonly CsvExporter _csvExporter = MiniExcelV2.Exporters.GetCsvExporter();

    public static IEnumerable<object[]> EmptySequences() => Shapes().Select(s => new object[] { s.Name, s.Values });

    public static IEnumerable<object[]> SequencesOfOneItem() =>
        Shapes(new ExportDto { Id = "1", Name = "a" }).Select(s => new object[] { s.Name, s.Values });

    public static IEnumerable<object[]> SequencesOfValueTypes() =>
    [
        ["System.Int32", new List<int>()],
        ["System.Int32", new[] { 1, 2 }],
        ["System.Guid", new List<Guid>()],
        ["System.String", new List<string>()],
        ["System.Collections.Generic.KeyValuePair", new Dictionary<string, int>()]
    ];

    [Theory]
    [MemberData(nameof(EmptySequences))]
    public void AnEmptySequenceWritesTheHeaderOfItsElementType(string shape, object values)
    {
        Assert.True(values is IEnumerable<ExportDto>, shape);

        Assert.Equal("Id,Name\r\n", Export(values));
    }

    [Theory]
    [MemberData(nameof(SequencesOfOneItem))]
    public void ASequenceWritesItsHeaderAndItsItems(string shape, object values)
    {
        Assert.True(values is IEnumerable<ExportDto>, shape);

        Assert.Equal("Id,Name\r\n1,a\r\n", Export(values));
    }

    [Fact]
    public void TheElementTypeDecidesTheColumnsNotTheTypeOfTheFirstItem()
    {
        IEnumerable<BaseDto> values = new List<BaseDto> { new DerivedDto { Id = "1", Extra = "x" } };

        Assert.Equal("Id\r\n1\r\n", Export(values));
    }

    [Fact]
    public void ASequenceOfObjectsUsesTheTypeOfTheFirstItem()
    {
        var values = new List<object> { new ExportDto { Id = "1", Name = "a" } };

        Assert.Equal("Id,Name\r\n1,a\r\n", Export(values));
    }

    [Fact]
    public void ANonGenericSequenceUsesTheTypeOfTheFirstItem()
    {
        var values = new ArrayList { new ExportDto { Id = "1", Name = "a" } };

        Assert.Equal("Id,Name\r\n1,a\r\n", Export(values));
    }

    [Fact]
    public void AnEmptySequenceWithoutAKnownElementTypeWritesOnlyALineBreak()
    {
        Assert.Equal("\r\n", Export(new List<object>()));
        Assert.Equal("\r\n", Export(new ArrayList()));
        Assert.Equal("\r\n", Export(new List<Dictionary<string, object>>()));
    }

    [Theory]
    [MemberData(nameof(SequencesOfValueTypes))]
    public void ASequenceOfAValueTypeIsRejectedByTheNameOfThatType(string expectedTypeName, object values)
    {
        var exception = Assert.Throws<NotSupportedException>(() => Export(values));

        Assert.Contains(expectedTypeName, exception.Message);
    }

    private string Export(object values)
    {
        using var stream = new MemoryStream();
        _csvExporter.Export(stream, values);

        return Encoding.UTF8.GetString(stream.ToArray()).TrimStart((char)0xFEFF);
    }

    private static IEnumerable<(string Name, object Values)> Shapes(params ExportDto[] items) =>
    [
        ("List<T>", new List<ExportDto>(items)),
        ("T[]", items.ToArray()),
        ("iterator method", Iterate(items)),
        ("Select over a range", Enumerable.Range(0, items.Length).Select(i => items[i])),
        ("Collection<T>", new Collection<ExportDto>(items)),
        ("HashSet<T>", new HashSet<ExportDto>(items)),
        ("Queue<T>", new Queue<ExportDto>(items)),
        ("LinkedList<T>", new LinkedList<ExportDto>(items)),
        ("ImmutableList<T>", ImmutableList.CreateRange(items)),
        ("ImmutableArray<T> (a struct)", ImmutableArray.Create(items)),
        ("class derived from List<T>", new DerivedList(items)),
        ("class implementing IEnumerable<T>", new CustomSequence(items)),
        ("IEnumerable<T> typed variable", (IEnumerable<ExportDto>)new List<ExportDto>(items)),
        ("ICollection<T> typed variable", (ICollection<ExportDto>)new List<ExportDto>(items))
    ];

    private static IEnumerable<ExportDto> Iterate(ExportDto[] items)
    {
        foreach (var item in items)
            yield return item;
    }

    public class ExportDto
    {
        public string? Id { get; set; }
        public string? Name { get; set; }
    }

    public class BaseDto
    {
        public string? Id { get; set; }
    }

    public class DerivedDto : BaseDto
    {
        public string? Extra { get; set; }
    }

    private sealed class DerivedList(IEnumerable<ExportDto> items) : List<ExportDto>(items);

    private sealed class CustomSequence(ExportDto[] items) : IEnumerable<ExportDto>
    {
        public IEnumerator<ExportDto> GetEnumerator() => ((IEnumerable<ExportDto>)items).GetEnumerator();

        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
    }
}
