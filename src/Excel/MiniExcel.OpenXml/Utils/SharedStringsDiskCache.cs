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

using System.Buffers;
using System.IO.MemoryMappedFiles;

namespace Apache.Luovell.OpenXml.Utils;

internal sealed class SharedStringsDiskCache : IDictionary<int, string>, IDisposable
{
    private const int ExcelCellMaxLength = 32767;
    private static readonly Encoding Encoding = new UTF8Encoding(true);
        
    private readonly FileStream _positionFs;
    private readonly FileStream _lengthFs;
    private readonly FileStream _valueFs;
    private readonly byte[] _int32Buffer = new byte[sizeof(int)];
    private readonly bool _useMemoryMapping;
    private readonly List<MemoryMappedFile> _mappedFiles = new(3);

    // What the values are read from: a view of the mapped file, or the file itself
    private Stream? _positionReader;
    private Stream? _lengthReader;
    private Stream? _valueReader;

    private long _maxIndex = -1;
    private bool _disposedValue;
    
    public int Count => checked((int)(_maxIndex + 1));

    public string this[int key]
    {
        get => GetValue(key);
        set => Add(key, value);
    }
    
    public bool ContainsKey(int key) => key <= _maxIndex;

    // Whether a mapping or a view of one is open
    internal bool IsMemoryMapped =>
        _mappedFiles.Exists(map => !map.SafeMemoryMappedFileHandle.IsClosed) ||
        Array.Exists(new[] { _positionReader, _lengthReader, _valueReader }, reader => reader is MemoryMappedViewStream { CanRead: true });

    // Mapping needs address space for the whole file, which a 32-bit process may not have for a large one
    public SharedStringsDiskCache(string sharedStringsCacheDir, bool? useMemoryMapping = null)
    {
        if (string.IsNullOrWhiteSpace(sharedStringsCacheDir) || !Directory.Exists(sharedStringsCacheDir))
            throw new DirectoryNotFoundException($"\"{sharedStringsCacheDir}\" is not a valid directory for the shared strings cache.");

        _useMemoryMapping = useMemoryMapping ?? Environment.Is64BitProcess;

        var prefix = $"{Path.GetRandomFileName()}_miniexcel";
        _positionFs = new FileStream(Path.Combine(sharedStringsCacheDir, $"{prefix}_position"), FileMode.OpenOrCreate);
        _lengthFs = new FileStream(Path.Combine(sharedStringsCacheDir, $"{prefix}_length"), FileMode.OpenOrCreate);
        _valueFs = new FileStream(Path.Combine(sharedStringsCacheDir, $"{prefix}_data"), FileMode.OpenOrCreate);
    }

    // index must start with 0-N
    public void Add(int index, string value)
    {
        // neither a mapping nor the read position of a file would take the new value into account
        if (_valueReader is not null)
            throw new InvalidOperationException("Shared strings cannot be added once they are being read.");

        if (index > _maxIndex)
            _maxIndex = index;
            
        var valueBs = Encoding.GetBytes(value);
        if (value.Length > ExcelCellMaxLength) //check info length, becasue cell string max length is 47483647
            throw new ArgumentOutOfRangeException("", "Excel one cell max length is 32,767 characters");
            
        _positionFs.Write(BitConverter.GetBytes(_valueFs.Position), 0, 4);
        _lengthFs.Write(BitConverter.GetBytes(valueBs.Length), 0, 4);
        _valueFs.Write(valueBs, 0, valueBs.Length);
    }

    private string GetValue(int index)
    {
        if (index > _maxIndex)
            throw new KeyNotFoundException();

        if (_valueReader is null)
            OpenReaders();

        var position = ReadInt32At(_positionReader!, index);
        var length = ReadInt32At(_lengthReader!, index);

        // One code path for every target framework, so that the tests cover what netstandard2.0 runs
        var buffer = ArrayPool<byte>.Shared.Rent(length);
        try
        {
            _valueReader!.Position = position;
            ReadExactly(_valueReader, buffer, length);

            // The rented array is usually longer than the value, so decode the value only
            return Encoding.GetString(buffer, 0, length);
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(buffer);
        }
    }

    // All values have been written when the first one is read
    private void OpenReaders()
    {
        _positionReader = OpenReader(_positionFs);
        _lengthReader = OpenReader(_lengthFs);
        _valueReader = OpenReader(_valueFs);
    }

    // Values are read in the order the cells refer to them. A FileStream refills its buffer on every read
    // at a new position, so the file is mapped into memory instead, where a read is a copy.
    private Stream OpenReader(FileStream file)
    {
        file.Flush();

        // an empty file cannot be mapped
        if (!_useMemoryMapping || file.Length == 0)
            return file;

        var map = MemoryMappedFile.CreateFromFile(file, null, 0, MemoryMappedFileAccess.Read, HandleInheritability.None, leaveOpen: true);
        _mappedFiles.Add(map);
        return map.CreateViewStream(0, file.Length, MemoryMappedFileAccess.Read);
    }

    private int ReadInt32At(Stream stream, int index)
    {
        stream.Position = index * (long)sizeof(int);
        ReadExactly(stream, _int32Buffer, sizeof(int));
        return BitConverter.ToInt32(_int32Buffer, 0);
    }

    private static void ReadExactly(Stream stream, byte[] buffer, int count)
    {
        for (int done = 0, read; done < count; done += read)
        {
            if ((read = stream.Read(buffer, done, count - done)) == 0)
                throw new EndOfStreamException();
        }
    }

    public ICollection<int> Keys => throw new NotSupportedException();
    public ICollection<string> Values => throw new NotSupportedException();
    public bool IsReadOnly => throw new NotImplementedException();
    public bool Remove(int key)
    {
        throw new NotSupportedException();
    }

    public bool TryGetValue(int key, out string value)
    {
        throw new NotSupportedException();
    }

    public void Add(KeyValuePair<int, string> item) => Add(item.Key, item.Value);

    public void Clear()
    {
        throw new NotSupportedException();
    }

    public bool Contains(KeyValuePair<int, string> item)
    {
        throw new NotSupportedException();
    }

    public void CopyTo(KeyValuePair<int, string>[] array, int arrayIndex)
    {
        throw new NotSupportedException();
    }

    public bool Remove(KeyValuePair<int, string> item)
    {
        throw new NotSupportedException();
    }

    public IEnumerator<KeyValuePair<int, string>> GetEnumerator()
    {
        for (int i = 0; i <= _maxIndex; i++)
            yield return new KeyValuePair<int, string>(i, this[i]);
    }

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    public void Dispose()
    {
        if (_disposedValue)
            return;

        _positionReader?.Dispose();
        _lengthReader?.Dispose();
        _valueReader?.Dispose();

        // Views and mappings are closed here, so that nothing stays mapped until the finalizer runs
        foreach (var map in _mappedFiles)
            map.Dispose();

        _positionFs.Dispose();
        if (File.Exists(_positionFs.Name))
            File.Delete(_positionFs.Name);
                
        _lengthFs.Dispose();
        if (File.Exists(_lengthFs.Name))
            File.Delete(_lengthFs.Name);
                
        _valueFs.Dispose();
        if (File.Exists(_valueFs.Name))
            File.Delete(_valueFs.Name);
                
        _disposedValue = true;
    }
}
