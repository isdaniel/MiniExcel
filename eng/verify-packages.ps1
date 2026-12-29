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
    [string]$OutputPath = (Join-Path $PSScriptRoot "..\artifacts\packages")
)

$ErrorActionPreference = "Stop"
$repositoryRoot = (Resolve-Path (Join-Path $PSScriptRoot "..")).Path
$output = (New-Item -ItemType Directory -Force -Path $OutputPath).FullName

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

        [pscustomobject]@{
            Id   = $xml.package.metadata.id
            Path = $file.FullName
        }
    }

    if (@($packages).Count -eq 0) {
        throw "No packages were found in $Directory"
    }

    return @($packages)
}

function Get-MissingLicenseFiles {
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
    foreach ($name in "LICENSE", "NOTICE") {
        if ($entries -cnotcontains $name) {
            $name
        }
    }
}

function Assert-PackageAssemblies {
    param(
        [string]$PackagePath,
        [string[]]$AssemblyNames
    )

    Add-Type -AssemblyName System.IO.Compression.FileSystem
    $archive = [System.IO.Compression.ZipFile]::OpenRead($PackagePath)
    try {
        $libraryEntries = $archive.Entries |
            Where-Object { $_.FullName -like "lib/*.dll" } |
            ForEach-Object { $_.FullName.Replace("\", "/") }

        $frameworks = $libraryEntries |
            ForEach-Object { ($_ -split "/")[1] } |
            Sort-Object -Unique

        if ($frameworks.Count -eq 0) {
            throw "Package $PackagePath does not contain any library assemblies"
        }

        foreach ($framework in $frameworks) {
            $expected = $AssemblyNames |
                ForEach-Object { "lib/$framework/$_.dll" }
            $actual = $libraryEntries |
                Where-Object { $_ -like "lib/$framework/*.dll" } |
                Sort-Object
            $expected = $expected | Sort-Object

            if (Compare-Object $expected $actual) {
                throw "Unexpected assemblies in $PackagePath for $framework. Expected: $($expected -join ', '). Actual: $($actual -join ', ')."
            }
        }
    }
    finally {
        $archive.Dispose()
    }
}

Remove-StalePackages $output

Push-Location $repositoryRoot
try {
    Invoke-PackAll -SourceRoot "src" -Configuration $Configuration -Output $output
    $packages = Get-PackedPackages $output

    $failures = @()
    foreach ($package in $packages) {
        $missing = @(Get-MissingLicenseFiles $package.Path)
        if ($missing.Count -gt 0) {
            $failures += "$($package.Id): missing $($missing -join ', ')"
        }
    }

    if ($failures.Count -gt 0) {
        # One line per package: PowerShell would fold a multi-line exception message into one paragraph.
        Write-Host "Packages without the required licensing files:"
        foreach ($failure in $failures) {
            Write-Host "  $failure"
        }

        throw "$($failures.Count) package(s) are missing LICENSE or NOTICE"
    }

    $expectedAssemblies = [ordered]@{
        "Apache.Luovell.Excel"              = @(
            "MiniExcel",
            "MiniExcel.Core",
            "MiniExcel.Csv",
            "MiniExcel.OpenXml"
        )
        "Apache.Luovell.Excel.FluentMapping" = @(
            "MiniExcel.OpenXml.FluentMapping"
        )
        "Apache.Luovell.Word"               = @(
            "MiniWord"
        )
        "Apache.Luovell.Pdf"                = @(
            "MiniPdf"
        )
        # The umbrella carries only its own assembly. The module packages above carry the rest.
        "Apache.Luovell"                    = @(
            "Luovell"
        )
    }

    foreach ($id in $expectedAssemblies.Keys) {
        $package = $packages | Where-Object { $_.Id -eq $id }
        if ($null -eq $package) {
            throw "Package $id was not created"
        }

        Assert-PackageAssemblies $package.Path $expectedAssemblies[$id]
    }
}
finally {
    Pop-Location
}

Write-Host "Verified package assembly payloads"
Write-Host "Verified LICENSE and NOTICE in $(@($packages).Count) packages"
