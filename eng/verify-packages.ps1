# Licensed to the Apache Software Foundation (ASF) under one
# or more contributor license agreements.  See the NOTICE file
# distributed with this work for additional information
# regarding copyright ownership.  The ASF licenses this file
# to you under the Apache License, Version 2.0 (the
# "License"); you may not use this file except in compliance
# with the License.  You may obtain a copy of the License at
#
#   http://www.apache.org/licenses/LICENSE-2.0
#
# Unless required by applicable law or agreed to in writing,
# software distributed under the License is distributed on an
# "AS IS" BASIS, WITHOUT WARRANTIES OR CONDITIONS OF ANY
# KIND, either express or implied.  See the License for the
# specific language governing permissions and limitations
# under the License.

param(
    [string]$Configuration = "Release",
    [string]$OutputPath = (Join-Path $PSScriptRoot "..\artifacts\packages"),
    # Runs the cases of Invoke-SelfTest on made-up packages and exits: nothing is packed.
    [switch]$SelfTest
)

$ErrorActionPreference = "Stop"
$repositoryRoot = (Resolve-Path (Join-Path $PSScriptRoot "..")).Path

function Remove-StalePackages {
    param([string]$Directory)

    # Only package files are removed: the directory may have been chosen by the caller, so each
    # removed file is reported.
    Get-ChildItem $Directory -File |
        Where-Object { $_.Extension -in ".nupkg", ".snupkg" } |
        ForEach-Object {
            Write-Host "Removing a package file left over from an earlier run: $($_.Name)"
            $_
        } |
        Remove-Item -Force
}

function Invoke-PackAll {
    param(
        [string]$SourceRoot,
        [string]$Configuration,
        [string]$Output
    )

    # Projects that are not packable produce no package, so every project can be packed.
    $projects = Get-ChildItem $SourceRoot -Recurse -Filter "*.csproj" |
        Sort-Object FullName

    foreach ($project in $projects) {
        & dotnet pack $project.FullName `
            --configuration $Configuration `
            --output $Output `
            --nologo `
            --verbosity minimal |
            Write-Host

        if ($LASTEXITCODE -ne 0) {
            throw "Failed to pack $($project.FullName)"
        }
    }
}

function Get-PackedPackages {
    param([string]$Directory)

    Add-Type -AssemblyName System.IO.Compression.FileSystem

    $files = Get-ChildItem $Directory -File -Filter "*.nupkg" |
        Where-Object { $_.Name -notlike "*.symbols.nupkg" }

    $packages = foreach ($file in $files) {
        $archive = [System.IO.Compression.ZipFile]::OpenRead($file.FullName)
        try {
            $nuspec = $archive.Entries |
                Where-Object { $_.FullName -notlike "*/*" -and $_.FullName -like "*.nuspec" } |
                Select-Object -First 1

            if ($null -eq $nuspec) {
                throw "Package $($file.FullName) does not contain a .nuspec file"
            }

            $reader = [System.IO.StreamReader]::new($nuspec.Open())
            try {
                [xml]$xml = $reader.ReadToEnd()
            }
            finally {
                $reader.Dispose()
            }
        }
        finally {
            $archive.Dispose()
        }

        $dependencyGroups = @($xml.package.metadata.dependencies.group | Where-Object { $null -ne $_ })
        $dependencies = foreach ($group in $dependencyGroups) {
            foreach ($dependency in @($group.dependency | Where-Object { $null -ne $_ })) {
                [pscustomobject]@{
                    Group = [string]$group.targetFramework
                    Id    = [string]$dependency.id
                    Range = [string]$dependency.version
                }
            }
        }

        [pscustomobject]@{
            Id            = $xml.package.metadata.id
            Version       = $xml.package.metadata.version
            Authors       = $xml.package.metadata.authors
            Copyright     = $xml.package.metadata.copyright
            ProjectUrl    = $xml.package.metadata.projectUrl
            RepositoryUrl = $xml.package.metadata.repository.url
            Path          = $file.FullName
            Groups        = @($dependencyGroups | ForEach-Object { [string]$_.targetFramework })
            Dependencies  = @($dependencies)
        }
    }

    if (@($packages).Count -eq 0) {
        throw "No packages were found in $Directory"
    }

    return @($packages)
}

function Get-MissingLegalFiles {
    param([string]$PackagePath)

    Add-Type -AssemblyName System.IO.Compression.FileSystem
    $archive = [System.IO.Compression.ZipFile]::OpenRead($PackagePath)
    try {
        $entries = @($archive.Entries | ForEach-Object { $_.FullName.Replace("\", "/") })
    }
    finally {
        $archive.Dispose()
    }

    # Only a file at the root of the package counts, and the name is matched exactly.
    # The result is empty when nothing is missing, so callers wrap the call in @().
    foreach ($name in "LICENSE", "NOTICE", "DISCLAIMER-WIP") {
        if ($entries -cnotcontains $name) {
            $name
        }
    }
}

function Assert-LegalFileContents {
    param(
        [string]$PackagePath,
        [string]$PackageId
    )

    Add-Type -AssemblyName System.IO.Compression.FileSystem
    $archive = [System.IO.Compression.ZipFile]::OpenRead($PackagePath)
    try {
        $expectedText = [ordered]@{
            "LICENSE" = "Apache License"
            "NOTICE" = "Apache Luovell"
            "DISCLAIMER-WIP" = "Apache Luovell is an effort undergoing incubation"
        }

        foreach ($name in $expectedText.Keys) {
            $entry = $archive.GetEntry($name)
            if ($null -eq $entry) {
                continue
            }

            $reader = [System.IO.StreamReader]::new($entry.Open())
            try {
                $content = $reader.ReadToEnd()
            }
            finally {
                $reader.Dispose()
            }

            if ($content -notlike "*$($expectedText[$name])*") {
                throw "Package $PackagePath has unexpected content in $name"
            }

            if ($name -eq "LICENSE") {
                $hasExcelNotices = $content.Contains(
                    "Copyright (c) 2014 ExcelDataReader"
                ) -or $content.Contains(
                    "Copyright (c) 2017 andersnm"
                )
                $requiresExcelNotices = $PackageId -eq "Apache.Luovell.Excel"

                if ($hasExcelNotices -ne $requiresExcelNotices) {
                    throw "Package $PackagePath does not have a LICENSE matching its bundled content"
                }
            }
        }
    }
    finally {
        $archive.Dispose()
    }
}

function Get-PackageEntries {
    param([string]$PackagePath)

    Add-Type -AssemblyName System.IO.Compression.FileSystem
    $archive = [System.IO.Compression.ZipFile]::OpenRead($PackagePath)
    try {
        return @($archive.Entries | ForEach-Object { $_.FullName.Replace("\", "/") })
    }
    finally {
        $archive.Dispose()
    }
}

function Get-PayloadProblems {
    param(
        [string[]]$Entries,
        [string[]]$AssemblyNames,
        [string[]]$Frameworks
    )

    # One string per problem. The result is empty when nothing is wrong, so callers wrap the call in @().
    # What a consumer gets from a package: the assemblies in lib/<tfm>, and anything in the folders that NuGet
    # turns into build logic, native files or analyzers. Only lib may carry assemblies, and only as <name>.dll.
    foreach ($entry in $Entries) {
        if ($entry -match "^(runtimes|analyzers|build|buildTransitive|contentFiles|content|tools|ref)/") {
            "unexpected payload $entry (the folder $($Matches[1])/ is not allowed in these packages)"
        }
    }

    $libraryEntries = @($Entries | Where-Object { $_ -like "lib/*" })
    foreach ($entry in $libraryEntries | Where-Object { $_ -notmatch "^lib/[^/]+/[^/]+\.dll$" }) {
        "unexpected file in lib: $entry"
    }

    $assemblies = @($libraryEntries | Where-Object { $_ -match "^lib/[^/]+/[^/]+\.dll$" })

    # A compatibility package carries no assembly of its own: its payload is the dependency on a module package.
    if (@($AssemblyNames).Count -eq 0) {
        if ($assemblies.Count -gt 0) {
            "must not contain library assemblies. Actual: $($assemblies -join ', ')"
        }

        return
    }

    $actualFrameworks = @($assemblies | ForEach-Object { ($_ -split "/")[1] } | Sort-Object -Unique)
    if ($actualFrameworks.Count -eq 0) {
        "does not contain any library assemblies"
        return
    }

    foreach ($framework in $Frameworks | Where-Object { $actualFrameworks -notcontains $_ }) {
        "missing framework $framework (lib/$framework has no assembly)"
    }

    foreach ($framework in $actualFrameworks | Where-Object { @($Frameworks) -notcontains $_ }) {
        "unexpected framework $framework"
    }

    foreach ($framework in $actualFrameworks) {
        $expected = @($AssemblyNames | ForEach-Object { "lib/$framework/$_.dll" } | Sort-Object)
        $actual = @($assemblies | Where-Object { $_ -like "lib/$framework/*" } | Sort-Object)

        if (Compare-Object $expected $actual) {
            "Unexpected assemblies for $framework. Expected: $($expected -join ', '). Actual: $($actual -join ', ')"
        }
    }
}

function Get-DependencyProblems {
    param(
        $Package,
        $ExpectedDependencies,
        [hashtable]$PackedVersions
    )

    # One string per problem. The result is empty when nothing is wrong, so callers wrap the call in @().
    $isStandardGroup = { param($group) $group -like ".NETStandard*" }

    foreach ($actual in $Package.Dependencies) {
        $rule = @($ExpectedDependencies | Where-Object { $_.Id -eq $actual.Id }) | Select-Object -First 1
        if ($null -eq $rule) {
            "unexpected dependency $($actual.Id) $($actual.Range) in group $($actual.Group)"
            continue
        }

        if ($rule.Only -eq "netstandard" -and -not (& $isStandardGroup $actual.Group)) {
            "dependency $($actual.Id) belongs to the .NETStandard group only, found in group $($actual.Group)"
        }

        if ($rule.Kind -ne "Outside") {
            $version = $PackedVersions[$rule.Id]
            if ($null -eq $version) {
                "dependency $($rule.Id) is not a package of this run"
                continue
            }

            $range = if ($rule.Kind -eq "Exact") { "[$version]" } else { "$version" }
            if ($actual.Range -ne $range) {
                "dependency $($actual.Id) in group $($actual.Group) has range '$($actual.Range)', expected '$range'"
            }
        }
    }

    foreach ($rule in $ExpectedDependencies) {
        $groups = @($Package.Groups | Where-Object { $rule.Only -ne "netstandard" -or (& $isStandardGroup $_) })
        if ($groups.Count -eq 0) {
            "no dependency group to hold $($rule.Id)"
            continue
        }

        foreach ($group in $groups) {
            $found = $Package.Dependencies | Where-Object { $_.Group -eq $group -and $_.Id -eq $rule.Id }
            if ($null -eq $found) {
                "missing dependency $($rule.Id) in group $group"
            }
        }
    }
}

function Invoke-SelfTest {
    # Cases for the two functions that judge a package, on made-up packages: nothing is packed. A case passes when the
    # problems are exactly the expected ones: every expected fragment is found in a different problem, and there is no other.
    # They are what stops a later edit of the rules or of the table from silently weakening this check.
    $failures = New-Object System.Collections.Generic.List[string]
    $cases = 0

    $check = {
        param([string]$Name, $Actual, [string[]]$Fragments)

        $problems = @($Actual)
        $remaining = New-Object System.Collections.Generic.List[string]
        $remaining.AddRange([string[]]$problems)
        $missing = @()
        foreach ($fragment in $Fragments) {
            $hit = $remaining | Where-Object { $_.Contains($fragment) } | Select-Object -First 1
            if ($null -eq $hit) {
                $missing += $fragment
            }
            else {
                [void]$remaining.Remove($hit)
            }
        }

        if ($missing.Count -gt 0 -or $remaining.Count -gt 0) {
            $failures.Add("${Name}: not found: [$($missing -join '; ')], not expected: [$($remaining -join '; ')]")
        }
    }

    # The checker itself must fail on a problem nobody expected and on an expected problem that did not happen.
    & $check "meta: an unexpected problem" @("something nobody expected") @()
    & $check "meta: a problem that did not happen" @() @("something that was expected")
    if ($failures.Count -ne 2) {
        throw "The self-test checker does not detect an unexpected or a missing problem"
    }

    $failures.Clear()

    $dep = { param($Group, $Id, $Range) [pscustomobject]@{ Group = $Group; Id = $Id; Range = $Range } }
    $pkg = { param($Groups, $Dependencies) [pscustomobject]@{ Groups = @($Groups); Dependencies = @($Dependencies) } }
    $versions = @{ "Apache.Luovell.Excel" = "1.0.0" }
    $exact = @(@{ Id = "Apache.Luovell.Excel"; Kind = "Exact" })
    $minimum = @(@{ Id = "Apache.Luovell.Excel"; Kind = "Minimum" })

    # --- dependencies
    $cases++; & $check "an exact dependency with the exact range passes" @(Get-DependencyProblems (& $pkg "net8.0" (& $dep "net8.0" "Apache.Luovell.Excel" "[1.0.0]")) $exact $versions) @()
    $cases++; & $check "an exact dependency with a minimum range is reported" @(Get-DependencyProblems (& $pkg "net8.0" (& $dep "net8.0" "Apache.Luovell.Excel" "1.0.0")) $exact $versions) @("expected '[1.0.0]'")
    $cases++; & $check "a minimum dependency on another version than the one of this run is reported" @(Get-DependencyProblems (& $pkg "net8.0" (& $dep "net8.0" "Apache.Luovell.Excel" "0.9.0")) $minimum $versions) @("expected '1.0.0'")
    $cases++; & $check "a dependency that is not listed is reported" @(Get-DependencyProblems (& $pkg "net8.0" @((& $dep "net8.0" "Apache.Luovell.Excel" "1.0.0"), (& $dep "net8.0" "System.Drawing.Common" "8.0.0"))) $minimum $versions) @("unexpected dependency System.Drawing.Common")
    $cases++; & $check "a dependency that is missing from one of two groups is reported once" @(Get-DependencyProblems (& $pkg @("net8.0", "net9.0") (& $dep "net8.0" "Apache.Luovell.Excel" "1.0.0")) $minimum $versions) @("missing dependency Apache.Luovell.Excel in group net9.0")
    $cases++; & $check "a .NETStandard-only dependency found in a net group is reported" @(Get-DependencyProblems (& $pkg @("net8.0", ".NETStandard2.0") @((& $dep "net8.0" "Microsoft.Bcl.Memory" "11.0.0"), (& $dep ".NETStandard2.0" "Microsoft.Bcl.Memory" "11.0.0"))) @(@{ Id = "Microsoft.Bcl.Memory"; Kind = "Outside"; Only = "netstandard" }) $versions) @("belongs to the .NETStandard group only")
    $cases++; & $check "a .NETStandard-only dependency that is only in the .NETStandard group passes" @(Get-DependencyProblems (& $pkg @("net8.0", ".NETStandard2.0") (& $dep ".NETStandard2.0" "Microsoft.Bcl.Memory" "11.0.0")) @(@{ Id = "Microsoft.Bcl.Memory"; Kind = "Outside"; Only = "netstandard" }) $versions) @()
    $cases++; & $check "a third-party dependency passes whatever its version" @(Get-DependencyProblems (& $pkg "net8.0" (& $dep "net8.0" "System.Drawing.Common" "99.0.0")) @(@{ Id = "System.Drawing.Common"; Kind = "Outside" }) $versions) @()
    $cases++; & $check "a package without any dependency group cannot hold an expected dependency" @(Get-DependencyProblems (& $pkg @() @()) $minimum $versions) @("no dependency group to hold Apache.Luovell.Excel")
    $cases++; & $check "a package without dependencies passes when none is expected" @(Get-DependencyProblems (& $pkg "net8.0" @()) @() $versions) @()
    $cases++; & $check "an extra net11.0 group passes when the dependency is in it" @(Get-DependencyProblems (& $pkg @("net8.0", "net11.0") @((& $dep "net8.0" "Apache.Luovell.Excel" "1.0.0"), (& $dep "net11.0" "Apache.Luovell.Excel" "1.0.0"))) $minimum $versions) @()

    # --- payload: the entries of a package, the assemblies and the target frameworks it must carry
    $base = @("LICENSE", "NOTICE", "README.nuget.md", "Foo.nuspec", "_rels/.rels", "[Content_Types].xml")
    $module = $base + @("lib/net8.0/Foo.dll", "lib/net9.0/Foo.dll")
    $cases++; & $check "a package with the expected assemblies in the expected frameworks passes" @(Get-PayloadProblems $module @("Foo") @("net8.0", "net9.0")) @()
    $cases++; & $check "a missing target framework is reported" @(Get-PayloadProblems ($base + @("lib/net8.0/Foo.dll")) @("Foo") @("net8.0", "net9.0")) @("missing framework net9.0")
    $cases++; & $check "an extra target framework is reported" @(Get-PayloadProblems ($module + @("lib/net10.0/Foo.dll")) @("Foo") @("net8.0", "net9.0")) @("unexpected framework net10.0")
    $cases++; & $check "a wrong assembly in one framework is reported" @(Get-PayloadProblems ($base + @("lib/net8.0/Foo.dll", "lib/net9.0/Bar.dll")) @("Foo") @("net8.0", "net9.0")) @("Unexpected assemblies for net9.0")
    $cases++; & $check "build, runtimes and analyzers files are reported" @(Get-PayloadProblems ($module + @("build/Foo.targets", "runtimes/win-x64/native/x.dll", "analyzers/dotnet/cs/G.dll")) @("Foo") @("net8.0", "net9.0")) @("build/Foo.targets", "runtimes/win-x64/native/x.dll", "analyzers/dotnet/cs/G.dll")
    $cases++; & $check "a symbol file in lib is reported" @(Get-PayloadProblems ($module + @("lib/net8.0/Foo.pdb")) @("Foo") @("net8.0", "net9.0")) @("unexpected file in lib: lib/net8.0/Foo.pdb")
    $cases++; & $check "a compatibility package without assemblies passes" @(Get-PayloadProblems $base @() @()) @()
    $cases++; & $check "a compatibility package that carries an assembly is reported" @(Get-PayloadProblems ($base + @("lib/net8.0/Foo.dll")) @() @()) @("must not contain library assemblies")
    $cases++; & $check "a package that should carry assemblies and has none is reported" @(Get-PayloadProblems $base @("Foo") @("net8.0")) @("does not contain any library assemblies")

    if ($failures.Count -gt 0) {
        foreach ($failure in $failures) {
            Write-Host "  FAILED: $failure"
        }

        throw "$($failures.Count) of $cases self-test case(s) failed"
    }

    Write-Host "Self-test passed ($cases cases)"
}

if ($SelfTest) {
    Invoke-SelfTest
    return
}

$output = (New-Item -ItemType Directory -Force -Path $OutputPath).FullName
Remove-StalePackages $output

Push-Location $repositoryRoot
try {
    Invoke-PackAll -SourceRoot "src" -Configuration $Configuration -Output $output
    $packages = Get-PackedPackages $output
    $releaseVersions = @(
        $packages |
            Where-Object { $_.Id -like "Apache.Luovell*" } |
            ForEach-Object Version |
            Sort-Object -Unique
    )
    if ($releaseVersions.Count -ne 1) {
        throw "All Apache.Luovell packages must use one release version. Found: $($releaseVersions -join ', ')"
    }

    $failures = @()
    foreach ($package in $packages) {
        $missing = @(Get-MissingLegalFiles $package.Path)
        if ($missing.Count -gt 0) {
            $failures += "$($package.Id): missing $($missing -join ', ')"
        }
        Assert-LegalFileContents $package.Path $package.Id

        if ($package.Version -notmatch 'incubating' -or (Split-Path $package.Path -Leaf) -notmatch 'incubating') {
            $failures += "$($package.Id): package version and file name must contain 'incubating'"
        }

        if ($package.Authors -ne "The Apache Software Foundation") {
            $failures += "$($package.Id): authors must be 'The Apache Software Foundation'"
        }

        if ($package.ProjectUrl -ne "https://github.com/apache/luovell") {
            $failures += "$($package.Id): project URL must point to apache/luovell"
        }

        if ($package.RepositoryUrl -ne "https://github.com/apache/luovell") {
            $failures += "$($package.Id): repository URL must point to apache/luovell"
        }

        if ($package.Copyright -ne "Copyright 2021-2026 The Apache Software Foundation") {
            $failures += "$($package.Id): copyright must identify The Apache Software Foundation"
        }
    }

    if ($failures.Count -gt 0) {
        # One line per package: PowerShell would fold a multi-line exception message into one paragraph.
        Write-Host "Package compliance failures:"
        foreach ($failure in $failures) {
            Write-Host "  $failure"
        }

        throw "$($failures.Count) package compliance failure(s) detected"
    }

    # What every package must be. One table, so an intended change to the package graph is one edit here.
    #   Assemblies   the dlls in lib/<tfm>; empty means the package carries none (a compatibility package).
    #   Frameworks   the target frameworks of lib: exactly these folders, no more and no fewer. A consumer on net8.0 who
    #                finds no lib/net8.0 silently gets the netstandard2.0 build and its polyfill dependencies.
    #                Nothing else may be in a package except the licensing and readme files: no build, runtimes or analyzers.
    #   Dependencies Kind "Minimum" is the range ">= version" that a project reference produces, "Exact" is "[version]"
    #                (the version is the one of that package in this run, so a release needs no edit here), "Outside" is a
    #                third-party package (only the id is checked, so a Dependabot bump needs no edit here). "Only" limits a
    #                dependency to the .NETStandard group. A dependency that is not listed is not allowed in any group.
    $moduleFrameworks = @("netstandard2.0", "net8.0", "net9.0", "net10.0")
    $expectedPackages = [ordered]@{
        "Apache.Luovell.Excel"               = @{
            Assemblies   = @("MiniExcel", "MiniExcel.Core", "MiniExcel.Csv", "MiniExcel.OpenXml")
            Frameworks   = $moduleFrameworks
            Dependencies = @(
                @{ Id = "Microsoft.Bcl.AsyncInterfaces"; Kind = "Outside"; Only = "netstandard" }
                @{ Id = "Microsoft.Bcl.Memory"; Kind = "Outside"; Only = "netstandard" }
            )
        }
        "Apache.Luovell.Excel.FluentMapping" = @{
            Assemblies   = @("MiniExcel.OpenXml.FluentMapping")
            Frameworks   = $moduleFrameworks
            # It uses internals of MiniExcel.OpenXml, so it must run against exactly the Excel module it was built with.
            Dependencies = @(
                @{ Id = "Apache.Luovell.Excel"; Kind = "Exact" }
            )
        }
        "Apache.Luovell.Word"                = @{
            Assemblies   = @("MiniWord")
            Frameworks   = $moduleFrameworks
            Dependencies = @()
        }
        "Apache.Luovell.Pdf"                 = @{
            Assemblies   = @("MiniPdf")
            Frameworks   = $moduleFrameworks
            Dependencies = @(
                @{ Id = "System.Drawing.Common"; Kind = "Outside" }
            )
        }
        # The umbrella carries only its own assembly. The module packages above carry the rest.
        "Apache.Luovell"                     = @{
            Assemblies   = @("Luovell")
            Frameworks   = $moduleFrameworks
            Dependencies = @(
                @{ Id = "Apache.Luovell.Excel"; Kind = "Minimum" }
                @{ Id = "Apache.Luovell.Excel.FluentMapping"; Kind = "Minimum" }
                @{ Id = "Apache.Luovell.Word"; Kind = "Minimum" }
                @{ Id = "Apache.Luovell.Pdf"; Kind = "Minimum" }
                @{ Id = "Microsoft.Bcl.AsyncInterfaces"; Kind = "Outside"; Only = "netstandard" }
                @{ Id = "Microsoft.Bcl.Memory"; Kind = "Outside"; Only = "netstandard" }
            )
        }
        # Compatibility packages: no assembly of their own, only the dependency on one module package.
        "MiniExcel"                          = @{
            Assemblies   = @()
            Frameworks   = @()
            Dependencies = @(
                @{ Id = "Apache.Luovell.Excel"; Kind = "Minimum" }
            )
        }
        "MiniWord"                           = @{
            Assemblies   = @()
            Frameworks   = @()
            Dependencies = @(
                @{ Id = "Apache.Luovell.Word"; Kind = "Minimum" }
            )
        }
        "MiniPdf"                            = @{
            Assemblies   = @()
            Frameworks   = @()
            Dependencies = @(
                @{ Id = "Apache.Luovell.Pdf"; Kind = "Minimum" }
            )
        }
    }

    $unexpected = @($packages | Where-Object { -not $expectedPackages.Contains($_.Id) })
    if ($unexpected.Count -gt 0) {
        Write-Host "Packages that are not in the expectation table of this script:"
        foreach ($package in $unexpected) {
            Write-Host "  $($package.Id)"
        }

        throw "$($unexpected.Count) unexpected package(s). If a new package is intended, add it to the table in eng/verify-packages.ps1."
    }

    $versions = @{}
    foreach ($package in $packages) {
        $versions[$package.Id] = $package.Version
    }

    $failures = @()
    foreach ($id in $expectedPackages.Keys) {
        $package = $packages | Where-Object { $_.Id -eq $id }
        if ($null -eq $package) {
            throw "Package $id was not created"
        }

        $expected = $expectedPackages[$id]
        $entries = Get-PackageEntries $package.Path
        foreach ($problem in @(Get-PayloadProblems $entries $expected.Assemblies $expected.Frameworks)) {
            $failures += "${id}: $problem"
        }

        foreach ($problem in @(Get-DependencyProblems $package $expected.Dependencies $versions)) {
            $failures += "${id}: $problem"
        }
    }

    foreach ($package in $packages) {
        $missing = @(Get-MissingLegalFiles $package.Path)
        if ($missing.Count -gt 0) {
            $failures += "$($package.Id): missing $($missing -join ', ')"
        }
        Assert-LegalFileContents $package.Path $package.Id

        if ($package.Version -notmatch "incubating" -or
            (Split-Path $package.Path -Leaf) -notmatch "incubating") {
            $failures += "$($package.Id): package version and file name must contain 'incubating'"
        }
        if ($package.Authors -ne "The Apache Software Foundation") {
            $failures += "$($package.Id): authors must be 'The Apache Software Foundation'"
        }
        if ($package.ProjectUrl -ne "https://github.com/apache/luovell") {
            $failures += "$($package.Id): project URL must point to apache/luovell"
        }
        if ($package.RepositoryUrl -ne "https://github.com/apache/luovell") {
            $failures += "$($package.Id): repository URL must point to apache/luovell"
        }
        if ($package.Copyright -ne "Copyright 2021-2026 The Apache Software Foundation") {
            $failures += "$($package.Id): copyright must identify The Apache Software Foundation"
        }
    }

    $releaseVersions = @(
        $packages |
            Where-Object { $_.Id -like "Apache.Luovell*" } |
            ForEach-Object Version |
            Sort-Object -Unique
    )
    if ($releaseVersions.Count -ne 1) {
        $failures += "all Apache.Luovell packages must use one release version. Found: $($releaseVersions -join ', ')"
    }

    if ($failures.Count -gt 0) {
        Write-Host "Package compliance failures:"
        foreach ($failure in $failures) {
            Write-Host "  $failure"
        }

        throw "$($failures.Count) package compliance failure(s) detected"
    }
}
finally {
    Pop-Location
}

Write-Host "Verified package assembly payloads and dependencies"
Write-Host "Verified LICENSE, NOTICE, and DISCLAIMER-WIP in $(@($packages).Count) packages"
Write-Host "Verified incubating versions and ASF package metadata in $(@($packages).Count) packages"
