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

$binaryExtensions = @(
    ".bmp", ".doc", ".docm", ".docx", ".eot", ".gif", ".ico", ".jpeg", ".jpg",
    ".otf", ".pdf", ".png", ".ppt", ".pptx", ".ttf", ".webp", ".woff", ".woff2",
    ".xls", ".xlsm", ".xlsx"
)
$officeExtensions = @(
    ".doc", ".docm", ".docx", ".pdf", ".ppt", ".pptx", ".xls", ".xlsm", ".xlsx"
)
$manifestPath = Join-Path $repositoryRoot "docs/legal/test-fixture-provenance.json"
$requiredFiles = @(
    "src/icon.png",
    "src/logo_asf.png",
    "src/Word/MiniWord/icon.png"
)

Push-Location $repositoryRoot
try {
    $isShallow = git rev-parse --is-shallow-repository
    if ($LASTEXITCODE -ne 0) {
        throw "Failed to determine whether the repository history is shallow"
    }
    if ($isShallow -eq "true") {
        throw "The repository history is shallow. Check out the full Git history before verifying provenance."
    }

    $missingRequiredFiles = @()
    foreach ($requiredFile in $requiredFiles) {
        if (-not (Test-Path -LiteralPath $requiredFile -PathType Leaf)) {
            $missingRequiredFiles += $requiredFile
            continue
        }

        git ls-files --error-unmatch -- $requiredFile *> $null
        if ($LASTEXITCODE -ne 0) {
            $missingRequiredFiles += $requiredFile
        }
    }
    if ($missingRequiredFiles.Count -gt 0) {
        Write-Host "Required tracked files missing from the provenance inventory:"
        foreach ($requiredFile in $missingRequiredFiles | Sort-Object -Unique) {
            Write-Host "  $requiredFile"
        }
        throw "$($missingRequiredFiles.Count) required tracked file(s) are missing"
    }

    $files = @(git ls-files --cached --others --exclude-standard |
        Where-Object {
            $binaryExtensions -ccontains [System.IO.Path]::GetExtension($_).ToLowerInvariant()
        } |
        Where-Object { Test-Path -LiteralPath $_ -PathType Leaf } |
        Sort-Object -Unique)
    if ($LASTEXITCODE -ne 0) {
        throw "Failed to list files covered by the provenance inventory"
    }

    if ($files.Count -eq 0) {
        throw "No files were found for the provenance inventory"
    }

    $missingFromScan = @($requiredFiles | Where-Object { $_ -notin $files })
    if ($missingFromScan.Count -gt 0) {
        throw "Required provenance path was not scanned: $($missingFromScan -join ', ')"
    }

    $failures = @()
    foreach ($file in $files) {
        $origin = git log --follow --diff-filter=A --format="%H" -- $file |
            Select-Object -Last 1

        if ($LASTEXITCODE -ne 0) {
            $failures += $file
            continue
        }

        if ([string]::IsNullOrWhiteSpace($origin) -and
            $file -notlike "tests/data/images/test-image-*.png") {
            $failures += $file
        }
    }

    if ($failures.Count -gt 0) {
        Write-Host "Files without a traceable introduction commit:"
        foreach ($failure in $failures) {
            Write-Host "  $failure"
        }

        throw "$($failures.Count) file(s) have no traceable provenance"
    }

    if (-not (Test-Path $manifestPath)) {
        throw "The test fixture provenance manifest is missing"
    }

    $manifest = Get-Content $manifestPath -Raw | ConvertFrom-Json
    $manifestByPath = @{}
    foreach ($entry in $manifest) {
        if ($manifestByPath.ContainsKey($entry.path)) {
            throw "Duplicate manifest entry for $($entry.path)"
        }
        $manifestByPath[$entry.path] = $entry
    }

    $fixtureFiles = @(git ls-files --cached --others --exclude-standard -- "tests/data" "tests/MiniWord.Tests/TestData" |
        Where-Object { Test-Path -LiteralPath $_ -PathType Leaf } |
        Sort-Object -Unique)
    $manifestPaths = @($manifestByPath.Keys | Sort-Object -Unique)
    $missingFromManifest = @(Compare-Object $fixtureFiles $manifestPaths | Where-Object SideIndicator -eq "<=")
    $unknownInManifest = @(Compare-Object $fixtureFiles $manifestPaths | Where-Object SideIndicator -eq "=>")

    if ($missingFromManifest.Count -gt 0 -or $unknownInManifest.Count -gt 0) {
        if ($missingFromManifest.Count -gt 0) {
            Write-Host "Tracked fixtures missing from the manifest:"
            $missingFromManifest.InputObject | ForEach-Object { Write-Host "  $_" }
        }
        if ($unknownInManifest.Count -gt 0) {
            Write-Host "Manifest entries without a tracked fixture:"
            $unknownInManifest.InputObject | ForEach-Object { Write-Host "  $_" }
        }
        throw "The fixture provenance manifest is not synchronized with Git"
    }

    $officeFiles = @($files | Where-Object {
        $officeExtensions -ccontains [System.IO.Path]::GetExtension($_).ToLowerInvariant()
    })
    $officeWithoutManifest = @($officeFiles | Where-Object { -not $manifestByPath.ContainsKey($_) })
    if ($officeWithoutManifest.Count -gt 0) {
        Write-Host "Tracked Office files missing from the provenance manifest:"
        $officeWithoutManifest | ForEach-Object { Write-Host "  $_" }
        throw "$($officeWithoutManifest.Count) tracked Office file(s) are missing from the provenance manifest"
    }

    foreach ($file in $fixtureFiles) {
        $entry = $manifestByPath[$file]
        $bytes = [System.IO.File]::ReadAllBytes((Join-Path $repositoryRoot $file))
        $sha256 = [Convert]::ToHexString(
            [System.Security.Cryptography.SHA256]::HashData($bytes)
        ).ToLowerInvariant()
        $origin = git log --follow --diff-filter=A --format="%H" -- $file |
            Select-Object -Last 1

        if ($entry.sha256 -ne $sha256) {
            throw "Manifest SHA-256 mismatch for $file"
        }
        if ($entry.rightsStatus -notin @("project-generated", "resaved-existing-fixture")) {
            throw "Invalid rights status for $file"
        }
        if ($entry.rightsStatus -eq "resaved-existing-fixture" -and
            ($entry.originCommit -ne $origin -or [string]::IsNullOrWhiteSpace($entry.originCommit))) {
            throw "Manifest origin commit mismatch for $file"
        }
        if ($entry.rightsStatus -eq "project-generated" -and
            $entry.originCommit -ne $null -and
            $entry.originCommit -ne $origin) {
            throw "Generated fixture cannot have a fabricated origin commit for $file"
        }
    }
}
finally {
    Pop-Location
}

Write-Host "Verified introduction commits for $($files.Count) binary, fixture, and sample asset files"
Write-Host "Verified SHA-256 and provenance status for $($fixtureFiles.Count) fixtures"
