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

#Requires -Modules @{ ModuleName = "Pester"; ModuleVersion = "5.0.0" }

BeforeAll {
    Add-Type -AssemblyName System.IO.Compression

    $script:ScriptPath = (Resolve-Path (Join-Path (Join-Path $PSScriptRoot "..") "verify-packages.ps1")).Path
    $script:DotSourceOutput = Join-Path $TestDrive "dot-source-output"

    # Loading the functions must not pack anything or create the output directory.
    . $script:ScriptPath -OutputPath $script:DotSourceOutput

    # Creates a small zip file that stands in for a package. A nuspec entry is added when an id is given.
    function New-TestPackage {
        param(
            [string]$Directory,
            [string]$FileName,
            [string[]]$Entries = @(),
            [string]$Id
        )

        $path = Join-Path $Directory $FileName
        $names = @($Entries)
        if ($Id) {
            $names += "$Id.nuspec"
        }

        $stream = [System.IO.File]::Create($path)
        try {
            $zip = [System.IO.Compression.ZipArchive]::new($stream, [System.IO.Compression.ZipArchiveMode]::Create)
            try {
                foreach ($name in $names) {
                    $entry = $zip.CreateEntry($name)
                    $writer = [System.IO.StreamWriter]::new($entry.Open())
                    try {
                        if ($name -like "*.nuspec") {
                            $writer.Write("<?xml version=`"1.0`" encoding=`"utf-8`"?><package xmlns=`"http://schemas.microsoft.com/packaging/2013/05/nuspec.xsd`"><metadata><id>$Id</id><version>1.0.0</version></metadata></package>")
                        }
                        else {
                            $writer.Write("content")
                        }
                    }
                    finally {
                        $writer.Dispose()
                    }
                }
            }
            finally {
                $zip.Dispose()
            }
        }
        finally {
            $stream.Dispose()
        }

        return $path
    }
}

Describe "Get-MissingLicenseFiles" {
    BeforeEach {
        $directory = Join-Path $TestDrive ([guid]::NewGuid().ToString("N"))
        New-Item -ItemType Directory -Path $directory | Out-Null
    }

    It "reports nothing when LICENSE and NOTICE are at the package root" {
        $package = New-TestPackage $directory "a.nupkg" @("LICENSE", "NOTICE", "lib/net8.0/a.dll")

        @(Get-MissingLicenseFiles $package).Count | Should -Be 0
    }

    It "reports LICENSE when it is missing" {
        $package = New-TestPackage $directory "a.nupkg" @("NOTICE", "lib/net8.0/a.dll")

        (@(Get-MissingLicenseFiles $package) -join ",") | Should -Be "LICENSE"
    }

    It "reports NOTICE when it is missing" {
        $package = New-TestPackage $directory "a.nupkg" @("LICENSE", "lib/net8.0/a.dll")

        (@(Get-MissingLicenseFiles $package) -join ",") | Should -Be "NOTICE"
    }

    It "reports both files when both are missing" {
        $package = New-TestPackage $directory "a.nupkg" @("lib/net8.0/a.dll")

        (@(Get-MissingLicenseFiles $package) -join ",") | Should -Be "LICENSE,NOTICE"
    }

    It "does not count files that are not at the package root" {
        $package = New-TestPackage $directory "a.nupkg" @("lib/net8.0/LICENSE", "docs/NOTICE")

        (@(Get-MissingLicenseFiles $package) -join ",") | Should -Be "LICENSE,NOTICE"
    }

    It "does not count a different case or a file extension" {
        $package = New-TestPackage $directory "a.nupkg" @("license", "Notice", "LICENSE.txt", "NOTICE.md")

        (@(Get-MissingLicenseFiles $package) -join ",") | Should -Be "LICENSE,NOTICE"
    }
}

Describe "Get-PackedPackages" {
    BeforeEach {
        $directory = Join-Path $TestDrive ([guid]::NewGuid().ToString("N"))
        New-Item -ItemType Directory -Path $directory | Out-Null
    }

    It "reads the id from the nuspec, even when ids are prefixes of each other or differ from the file name" {
        New-TestPackage $directory "Apache.Luovell.0.1.1-incubating.nupkg" -Id "Apache.Luovell" | Out-Null
        New-TestPackage $directory "Apache.Luovell.Excel.0.1.0-incubating.nupkg" -Id "Apache.Luovell.Excel" | Out-Null
        New-TestPackage $directory "renamed.nupkg" -Id "Real.Package" | Out-Null
        New-TestPackage $directory "Apache.Luovell.0.1.1-incubating.snupkg" -Id "Apache.Luovell" | Out-Null
        New-TestPackage $directory "Apache.Luovell.0.1.1-incubating.symbols.nupkg" -Id "Apache.Luovell" | Out-Null

        $packages = @(Get-PackedPackages $directory)
        $fileById = @{}
        foreach ($package in $packages) {
            $fileById[$package.Id] = Split-Path $package.Path -Leaf
        }

        $packages.Count | Should -Be 3
        $fileById["Apache.Luovell"] | Should -Be "Apache.Luovell.0.1.1-incubating.nupkg"
        $fileById["Apache.Luovell.Excel"] | Should -Be "Apache.Luovell.Excel.0.1.0-incubating.nupkg"
        $fileById["Real.Package"] | Should -Be "renamed.nupkg"
    }

    It "throws when the directory contains no package" {
        { Get-PackedPackages $directory } | Should -Throw "*No packages were found*"
    }

    It "throws when a package has no nuspec" {
        New-TestPackage $directory "broken.nupkg" @("lib/net8.0/a.dll") | Out-Null

        { Get-PackedPackages $directory } | Should -Throw "*does not contain a .nuspec file*"
    }
}

Describe "Remove-StalePackages" {
    BeforeEach {
        $directory = Join-Path $TestDrive ([guid]::NewGuid().ToString("N"))
        New-Item -ItemType Directory -Path $directory | Out-Null
    }

    It "removes package files and leaves every other file and subdirectory alone" {
        $subdirectory = Join-Path $directory "sub"
        New-Item -ItemType Directory -Path $subdirectory | Out-Null
        foreach ($path in @(
                (Join-Path $directory "a.1.0.0.nupkg"),
                (Join-Path $directory "a.1.0.0.snupkg"),
                (Join-Path $directory "notes.txt"),
                (Join-Path $directory "a.nupkg.bak"),
                (Join-Path $subdirectory "inner.nupkg"))) {
            New-Item -ItemType File -Path $path | Out-Null
        }

        Remove-StalePackages $directory

        $remaining = Get-ChildItem $directory -Recurse -File |
            ForEach-Object { $_.FullName.Substring($directory.Length + 1).Replace("\", "/") } |
            Sort-Object
        ($remaining -join ",") | Should -Be "a.nupkg.bak,notes.txt,sub/inner.nupkg"
    }
}

Describe "verify-packages.ps1 when it is dot-sourced" {
    It "does not pack anything or create the output directory" {
        Test-Path $script:DotSourceOutput | Should -BeFalse
    }
}
