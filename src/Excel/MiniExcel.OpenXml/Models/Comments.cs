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

namespace Apache.Luovell.OpenXml.Models;

public class CommentResultSet
{
    internal CommentResultSet(string sheetName, List<ThreadedComment> comments, List<NoteComment> notes)
    {
        SheetName = sheetName;
        Comments = comments;
        Notes = notes;
    }

    public string SheetName { get; }
    public IReadOnlyList<ThreadedComment> Comments { get; }
    public IReadOnlyList<NoteComment> Notes { get; }
}

public class ThreadedComment
{
    public Guid Id { get; internal set; }
    public string ReferenceCell { get; internal set; } = null!;
    public Author? Author { get; internal set; }
    public bool Resolved { get; internal set; }
    public string? Text { get; internal set; }
    public DateTime CreatedAt { get; internal set; }

    internal List<ThreadedCommentReply> ThreadedComments = [];
    public IReadOnlyList<ThreadedCommentReply> Replies => ThreadedComments;
}

public class ThreadedCommentReply
{
    public Guid Id { get; internal set; }
    public Guid? ParentId { get; internal set; }
    public Author? Author { get; internal set; }
    public DateTime CreatedAt { get; internal set; }
    public string? Text { get; internal set; }
}

public class NoteComment
{
    public Guid Id { get; internal set; }
    public string? ReferenceCell { get; internal set; }
    public string? Author { get; internal set; }
    public string? Text { get; internal set; }
}

public class Author
{
    public Guid Id { get; internal set; }
    public string DisplayName { get; internal set; } = "";
    public string? ProviderId { get; internal set; }
}
