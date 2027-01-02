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

# Contributing to Apache Luovell

Apache Luovell is an Apache Incubator project. Contributions are welcome under
the terms of the Apache License 2.0 and are governed by the
[ASF contributor agreements](https://www.apache.org/legal/contributor-agreements.html).

## Report issues and propose changes

Use the [issue tracker](https://github.com/apache/luovell/issues) to report bugs
and request enhancements. Search existing issues before opening a new one.

When reporting a bug, include:

- The affected Luovell version
- The target framework and operating system
- Expected and actual behavior
- A minimal reproduction
- Relevant logs or stack traces
- Whether any attached file was created by you or obtained from another source
- The license or permission that allows the project to retain and redistribute
  the attachment
- Whether the attachment contains confidential information, third-party images,
  fonts, logos, or embedded media

An issue attachment is not automatically accepted into the source tree. Minimize
or redact it, and prefer a programmatically generated reproduction. Files with
unclear ownership remain outside the source release and test fixture manifest
until the PMC records the required rights evidence.

Create or reference an issue before opening a pull request unless the change is
purely editorial.

## Set up the project

Clone the repository and use a .NET SDK that supports the target frameworks in
the solution. Restore dependencies and run the relevant tests:

```sh
dotnet restore Luovell.slnx
dotnet test Luovell.slnx --no-restore
```

## Submit a pull request

- Create a focused branch with a descriptive name
- Keep commits logically grouped and avoid unrelated changes
- Add or update tests for behavior changes
- Update documentation for public API or workflow changes
- Run the relevant build and tests before submitting
- New source and documentation files carry the ASF license header (checked by CI)
- Reference the related issue in the pull request description
- Complete the licensing and provenance checklist for every new binary,
  image, font, or Office fixture

PRs targeting `master` have no fixed minimum approval count. Maintainers can
request reviewers directly on GitHub and should seek review for high-impact
changes, including public API changes, architecture changes, and breaking
changes. Existing branch protections still apply.

## License headers

Every source file and documentation file carries the Apache License 2.0 header.
The `License header` workflow checks every pull request and every push to
`master` with [Apache SkyWalking Eyes](https://github.com/apache/skywalking-eyes),
so a new file without the header fails the check.

Files that are exempt, such as test fixtures, binary files, JSON files,
generated `*.Designer.cs` files, third-party code, and project, solution and
resource files, are listed in `.licenserc.yaml` together with the reason.

To add the header to a new file:

- Copy it from an existing file of the same type. The comment style depends on
  the type: `//` in `.cs`, `#` in `.yml`, `.ps1` and `.editorconfig`, an HTML
  comment in `.md` and `.props`, and `@* ... *@` in `.razor`.
- Place it after anything that has to stay first in the file: a UTF-8 byte
  order mark, a `#!` line or an XML declaration.
- Keep the line endings of the file. Most `.cs` files use CRLF.

To run the same check locally, install the tool with Go and run it from the
repository root. The result of the CI check is what counts.

```sh
go install github.com/apache/skywalking-eyes/cmd/license-eye@v0.9.0
license-eye -c .licenserc.yaml header check
```

Do not run `license-eye header fix` on this repository. It writes LF line
endings into CRLF files, puts the header above a `#!` line (which breaks
`samples/MiniExcel.Samples.FileBasedApp/export.cs` with error CS9378), and has
no comment style for `.razor`, `.ps1` and `.runsettings` files.

## Test dependencies

The default solution and regular tests do not reference EPPlus or NPOI.
OpenXML regression tests use ClosedXML 0.105.0 under the MIT license and
Microsoft.Data.Sqlite 10.0.16 under the MIT license. The SQLite transitive
dependencies include SQLitePCLRaw 2.1.14 under the Apache 2.0 license and a
public-domain SQLite engine.

These declarations describe pinned test dependencies rather than a blanket
compliance assessment of every transitive dependency or test fixture.

## AI-assisted contributions

AI assistance is permitted. Contributors remain responsible for reviewing,
testing, and understanding every submitted change, including its security,
licensing, and compatibility implications.

## Communication

Use GitHub issues for tracked work and
[GitHub Discussions](https://github.com/apache/luovell/discussions) for broader
questions. Project mailing-list details are available through the
[Apache Luovell website](https://luovell.apache.org/).
