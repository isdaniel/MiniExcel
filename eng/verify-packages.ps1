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

function Invoke-Pack {
    param(
        [string]$ProjectPath,
        [string]$PackageId
    )

    & dotnet pack $ProjectPath `
        --configuration $Configuration `
        --output $output `
        --nologo `
        --verbosity minimal |
        Write-Host

    if ($LASTEXITCODE -ne 0) {
        throw "Failed to pack $ProjectPath"
    }

    $package = Get-ChildItem $output -Filter "$PackageId.*.nupkg" |
        Where-Object { $_.Name -notlike "*.symbols.nupkg" } |
        Sort-Object LastWriteTime -Descending |
        Select-Object -First 1

    if ($null -eq $package) {
        throw "Package $PackageId was not created"
    }

    return $package.FullName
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

Push-Location $repositoryRoot
try {
    $excelPackage = Invoke-Pack `
        "src\Excel\Apache.Luovell.Excel\Apache.Luovell.Excel.csproj" `
        "Apache.Luovell.Excel"
    Assert-PackageAssemblies `
        $excelPackage `
        @(
            "MiniExcel",
            "MiniExcel.Core",
            "MiniExcel.Csv",
            "MiniExcel.OpenXml"
        )

    $aggregatePackage = Invoke-Pack `
        "src\Luovell\Luovell.csproj" `
        "Apache.Luovell"
    Assert-PackageAssemblies `
        $aggregatePackage `
        @(
            "Luovell",
            "MiniExcel",
            "MiniExcel.Core",
            "MiniExcel.Csv",
            "MiniExcel.OpenXml",
            "MiniExcel.OpenXml.FluentMapping",
            "MiniPdf",
            "MiniWord"
        )
}
finally {
    Pop-Location
}

Write-Host "Verified package assembly payloads"
