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

using System.Drawing;

namespace Apache.Luovell.OpenXml.Picture;

public class MiniExcelPicture
{
    public byte[] ImageBytes { get; set; } = [];
    public string? SheetName { get; set; }
    public string? PictureType { get; set; }
    public string? CellAddress { get; set; }
    
    /// <summary>
    /// Only takes effect when the image is in AbsoluteAnchor floating mode
    /// </summary>
	public Point Location { get; set; }
	public XlsxImgType ImgType { get; set; }
    
    internal int ColumnNumber => CellReferenceConverter.TryParseCellReference(CellAddress, out var column, out _) 
	    ? column - 1 
	    : throw new InvalidDataException($"Value {CellAddress} is not a valid cell reference.");

    internal int RowNumber => CellReferenceConverter.TryParseCellReference(CellAddress, out var _, out var row) 
	    ? row - 1
	    : throw new InvalidDataException($"Value {CellAddress} is not a valid cell reference.");

    
    public int WidthPx { get; set; } = 80;
    public int HeightPx { get; set; } = 24;
}