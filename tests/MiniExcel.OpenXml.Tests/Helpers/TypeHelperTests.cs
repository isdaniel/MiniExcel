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

using System.Collections.Immutable;
using System.Collections.ObjectModel;
using Apache.Luovell.Core.Helpers;

namespace Apache.Luovell.OpenXml.Tests.Helpers;

public class TypeHelperTests
{
    public static IEnumerable<object?[]> SequencesWithAnElementType() =>
    [
        [new List<int>(), typeof(int)],
        [new[] { "a" }, typeof(string)],
        [new Collection<Guid>(), typeof(Guid)],
        [new HashSet<Version>(), typeof(Version)],
        [new Queue<decimal>(), typeof(decimal)],
        [new Dictionary<string, int>(), typeof(KeyValuePair<string, int>)],
        [new List<List<int>>(), typeof(List<int>)],
        [new List<int?>(), typeof(int?)],
        [new List<object>(), typeof(object)],
        [ImmutableArray.Create(1, 2), typeof(int)],
        [Enumerable.Range(0, 3).Select(i => i.ToString()), typeof(string)],
        [Numbers(), typeof(long)],
        [(IEnumerable<Version>)new List<Version>(), typeof(Version)],
        [(IReadOnlyList<Version>)new List<Version>(), typeof(Version)],
        ["text", typeof(char)],
        [new SequenceOfUris(), typeof(Uri)],
        [new ListOfDecimals(), typeof(decimal)],
        [new SequenceOfUrisThroughAnotherInterface(), typeof(Uri)]
    ];

    public static IEnumerable<object?[]> SequencesWithoutAnElementType() =>
    [
        [new System.Collections.ArrayList(), null],
        [new object(), null],
        [new SequenceWithoutElementType(), null],
        [AsyncNumbers(), null],
        [new int[0, 0], null]
    ];

    [Theory]
    [MemberData(nameof(SequencesWithAnElementType))]
    public void TheElementTypeIsTheTypeArgumentOfTheImplementedGenericEnumerable(object value, Type expected)
    {
        Assert.Equal(expected, TypeHelper.GetEnumerableElementType(value));
    }

    [Theory]
    [MemberData(nameof(SequencesWithoutAnElementType))]
    public void ThereIsNoElementTypeWithoutAGenericEnumerable(object value, Type? expected)
    {
        Assert.Equal(expected, TypeHelper.GetEnumerableElementType(value));
    }

    [Fact]
    public void ASequenceOfSeveralElementTypesYieldsOneOfThem()
    {
        var elementType = TypeHelper.GetEnumerableElementType(new SequenceOfTwoKinds());

        Assert.Contains(elementType, new[] { typeof(Uri), typeof(Version) });
    }

    [Fact]
    public void TheRuntimeTypeIsUsedNotTheTypeOfTheVariable()
    {
        IEnumerable<object> values = new List<string>();

        Assert.Equal(typeof(string), TypeHelper.GetEnumerableElementType(values));
    }

    private static IEnumerable<long> Numbers()
    {
        yield return 1L;
    }

    private static async IAsyncEnumerable<int> AsyncNumbers()
    {
        await Task.Yield();
        yield return 1;
    }

    private sealed class SequenceOfUris : IEnumerable<Uri>
    {
        public IEnumerator<Uri> GetEnumerator() => Enumerable.Empty<Uri>().GetEnumerator();

        System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();
    }

    private sealed class ListOfDecimals : List<decimal>;

    private interface IUriSource : IEnumerable<Uri>;

    private sealed class SequenceOfUrisThroughAnotherInterface : IUriSource
    {
        public IEnumerator<Uri> GetEnumerator() => Enumerable.Empty<Uri>().GetEnumerator();

        System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();
    }

    private sealed class SequenceOfTwoKinds : IEnumerable<Uri>, IEnumerable<Version>
    {
        IEnumerator<Uri> IEnumerable<Uri>.GetEnumerator() => Enumerable.Empty<Uri>().GetEnumerator();

        IEnumerator<Version> IEnumerable<Version>.GetEnumerator() => Enumerable.Empty<Version>().GetEnumerator();

        System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => Enumerable.Empty<Uri>().GetEnumerator();
    }

    private sealed class SequenceWithoutElementType : System.Collections.IEnumerable
    {
        public System.Collections.IEnumerator GetEnumerator() => Array.Empty<object>().GetEnumerator();
    }
}
