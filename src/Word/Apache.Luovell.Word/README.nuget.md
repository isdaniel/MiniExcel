<!--
  Licensed to the Apache Software Foundation (ASF) under one
  or more contributor license agreements.  See the NOTICE file
  distributed with this work for additional information
  regarding copyright ownership.  The ASF licenses this file
  to you under the Apache License, Version 2.0 (the
  "License"); you may not use this file except in compliance
  with the License.  You may obtain a copy of the License at

    http://www.apache.org/licenses/LICENSE-2.0

  Unless required by applicable law or agreed to in writing,
  software distributed under the License is distributed on an
  "AS IS" BASIS, WITHOUT WARRANTIES OR CONDITIONS OF ANY
  KIND, either express or implied.  See the License for the
  specific language governing permissions and limitations
  under the License.
-->

# Apache Luovell Word (incubating)

The Word module of Apache Luovell (incubating). It bundles the assembly `MiniWord` for filling docx templates without COM or interop.

This package has no entry API of its own yet. Use the existing `MiniWord` types.

When filling a DOCX template, MiniWord accepts up to 64 MiB uncompressed per ZIP entry and 256 MiB uncompressed across the input archive. If either limit is exceeded, MiniWord throws `InvalidDataException`.

## Incubation disclaimer

Apache Luovell is an effort undergoing incubation at The Apache Software Foundation (ASF), sponsored by the Apache Incubator. Incubation is required of all newly accepted projects until a further review indicates that the infrastructure, communications, and decision-making process have stabilized in a manner consistent with other successful ASF projects. While incubation status is not necessarily a reflection of the completeness or stability of the code, it does indicate that the project has yet to be fully endorsed by the ASF.

## Install

```console
dotnet add package Apache.Luovell.Word --version 0.1.3-incubating
```

For project information, visit [github.com/apache/luovell](https://github.com/apache/luovell).
