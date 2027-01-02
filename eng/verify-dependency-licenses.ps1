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

$ErrorActionPreference = "Stop"
$repositoryRoot = (Resolve-Path (Join-Path $PSScriptRoot "..")).Path
$approvedLicenses = @(
    "Apache-2.0",
    "BSD-2-Clause",
    "BSD-3-Clause",
    "MIT"
)

function Get-PackageLicense {
    param([xml]$Nuspec)

    $metadata = $Nuspec.package.metadata
    $expression = [string]$metadata.license.InnerText
    if (-not [string]::IsNullOrWhiteSpace($expression)) {
        return $expression
    }

    $licenseUrl = [string]$metadata.licenseUrl
    if ($licenseUrl -match "github\.com/dotnet/(corefx|standard)/.*/LICENSE") {
        return "MIT"
    }

    if ($licenseUrl -eq "http://go.microsoft.com/fwlink/?LinkId=329770" -or
        $licenseUrl -match "^https://github\.com/Microsoft/dotnet/blob/.*/LICENSE$") {
        return "MIT"
    }

    return ""
}

Push-Location $repositoryRoot
try {
    foreach ($project in Get-ChildItem (Join-Path $repositoryRoot "src") `
        -Recurse -Filter "*.csproj") {
        & dotnet restore $project.FullName --nologo --verbosity minimal
        if ($LASTEXITCODE -ne 0) {
            throw "Failed to restore $($project.FullName)"
        }
    }

    $packages = @{}
    foreach ($assetsFile in Get-ChildItem (Join-Path $repositoryRoot "src") `
        -Recurse -Filter project.assets.json) {
        $assets = Get-Content $assetsFile.FullName -Raw | ConvertFrom-Json
        $packageFolder = $assets.packageFolders.PSObject.Properties.Name |
            Select-Object -First 1
        $packageFolder = (Resolve-Path $packageFolder).Path

        foreach ($library in $assets.libraries.PSObject.Properties) {
            if ($library.Value.type -ne "package") {
                continue
            }

            $parts = $library.Name -split "/", 2
            $id = $parts[0]
            $version = $parts[1]
            $key = "$id/$version"
            if ($packages.ContainsKey($key)) {
                continue
            }

            $packageIdFolder = Join-Path $packageFolder $id.ToLowerInvariant()
            $versionFolder = Join-Path $packageIdFolder $version.ToLowerInvariant()
            $nuspecFiles = @(Get-ChildItem $versionFolder `
                -Filter "*.nuspec" -ErrorAction SilentlyContinue)
            $nuspec = $nuspecFiles | Select-Object -First 1
            if ($null -eq $nuspec) {
                throw "Cannot locate nuspec for $key"
            }

            [xml]$nuspecXml = Get-Content $nuspec.FullName
            $license = Get-PackageLicense $nuspecXml
            $packages[$key] = $license
        }
    }

    $failures = @()
    foreach ($key in $packages.Keys | Sort-Object) {
        $license = $packages[$key]
        if ($approvedLicenses -notcontains $license) {
            $failures += "$key : $license"
        }
    }

    if ($failures.Count -gt 0) {
        Write-Host "Production dependencies with an unapproved or unknown license:"
        foreach ($failure in $failures) {
            Write-Host "  $failure"
        }
        throw "$($failures.Count) production dependency license(s) require review"
    }
}
finally {
    Pop-Location
}

Write-Host "Verified $($packages.Count) production dependency licenses"
