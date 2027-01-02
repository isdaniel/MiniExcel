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

# Releasing Apache Luovell

Repository checks do not by themselves approve or publish an Apache release.
The release manager must also complete the external Incubator release process.

## Before creating a release candidate

1. Update the release version consistently across the source and convenience
   packages. Every distributed artifact name must contain `incubating`.
2. Review `LICENSE`, `NOTICE`, and `DISCLAIMER-WIP` against the exact content of
   the source archive and every convenience binary.
3. Review `docs/legal/binary-provenance.md`. Keep the official source release
   self-contained; this project does not rely on an external test-data repository.
4. Confirm that every new fixture is project-generated. Git origin alone is not
   rights evidence, and an issue attachment must not be assumed to be Apache-licensed.
5. Run:

   ```powershell
   go run github.com/apache/skywalking-eyes/cmd/license-eye@v0.9.0 -c .licenserc.yaml header check
   pwsh -File eng/verify-binary-provenance.ps1
   pwsh -File eng/verify-dependency-licenses.ps1
   pwsh -File eng/verify-packages.ps1
   dotnet test Luovell.slnx
   ```

## Apache release and publication steps

1. Create the source archive from the voted Git revision and verify that it is
   independently buildable and testable.
2. Generate cryptographic detached signatures and checksums for every artifact.
3. Stage the source and convenience artifacts through the approved Apache
   Incubator release infrastructure.
4. Obtain the required PPMC and Incubator PMC votes. Record the vote messages and
   approved Git revision in the release record.
5. Publish the approved artifacts through the canonical Apache distribution
   channel and only then update convenience-package channels such as NuGet.

Signatures, checksums, vote messages, and the staging publication are external
release evidence. Their successful creation cannot be inferred from a local Git
checkout.
