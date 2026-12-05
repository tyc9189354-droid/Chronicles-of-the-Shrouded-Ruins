<#
.SYNOPSIS
    Generates Launcher/manifest.json from Build/ and uploads all release assets to GitHub Releases via GitHub CLI (gh).
#>
param(
    [string]$Version = "0.1.0",
    [string]$BuildDir = (Join-Path $PSScriptRoot "..\Build"),
    [string]$ReleaseNotes = "",
    [switch]$PushManifest
)

$ErrorActionPreference = "Stop"

if (-not (Get-Command "gh" -ErrorAction SilentlyContinue)) {
    throw "GitHub CLI ('gh') is not installed or not in PATH. Install from https://cli.github.com/ and run 'gh auth login'."
}

$prevEap = $ErrorActionPreference
$ErrorActionPreference = "Continue"
gh auth status *> $null
$authOk = ($LASTEXITCODE -eq 0)
$ErrorActionPreference = $prevEap
if (-not $authOk) {
    throw "GitHub CLI is not authenticated. Please run 'gh auth login' first."
}

$tag = if ($Version.StartsWith("v")) { $Version } else { "v$Version" }
$plainVersion = $Version.TrimStart('v')
if ([string]::IsNullOrWhiteSpace($ReleaseNotes)) {
    $ReleaseNotes = "Automated release $tag"
}

$manifestPath = Join-Path $PSScriptRoot "manifest.json"
$generateScript = Join-Path $PSScriptRoot "Generate-Manifest.ps1"

Write-Host "[1/4] Generating manifest.json for version $plainVersion..."
& $generateScript -BuildDir $BuildDir -OutputManifest $manifestPath -Version $plainVersion

$resolvedBuildDir = (Resolve-Path $BuildDir).Path
$files = Get-ChildItem -Path $resolvedBuildDir -Recurse -File | Where-Object {
    $_.FullName -notmatch "BackUpThisFolder_ButDontShipItWithYourGame" -and
    $_.FullName -notmatch "BurstDebugInformation_DoNotShip" -and
    $_.Extension -ne ".pdb" -and
    $_.Name -ne "manifest.json"
} | Sort-Object FullName

$stagingDir = Join-Path ([System.IO.Path]::GetTempPath()) ("SR_ReleaseStaging_" + [Guid]::NewGuid().ToString("N"))
New-Item -ItemType Directory -Path $stagingDir | Out-Null

try {
    Write-Host "[2/4] Staging $($files.Count) release assets..."
    $stagedPaths = New-Object System.Collections.Generic.List[string]
    foreach ($file in $files) {
        $relativePath = $file.FullName.Substring($resolvedBuildDir.Length).TrimStart('\', '/').Replace('\', '/')
        $assetName = $relativePath.Replace('/', '__').Replace(' ', '.')
        $destPath = Join-Path $stagingDir $assetName
        Copy-Item -Path $file.FullName -Destination $destPath -Force
        $stagedPaths.Add($destPath)
    }

    Write-Host "[3/4] Ensuring GitHub Release '$tag' exists..."
    $prevEap = $ErrorActionPreference
    $ErrorActionPreference = "Continue"
    gh release view $tag *> $null
    $releaseExists = ($LASTEXITCODE -eq 0)
    $ErrorActionPreference = $prevEap

    if (-not $releaseExists) {
        gh release create $tag --title $tag --notes $ReleaseNotes
        if ($LASTEXITCODE -ne 0) { throw "Failed to create GitHub Release '$tag'." }
    }

    Write-Host "[4/4] Uploading $($stagedPaths.Count) assets in batches..."
    $batchSize = 25
    for ($i = 0; $i -lt $stagedPaths.Count; $i += $batchSize) {
        $end = [math]::Min($i + $batchSize - 1, $stagedPaths.Count - 1)
        $batch = $stagedPaths[$i..$end]
        Write-Host "  Uploading batch $([math]::Floor($i / $batchSize) + 1) ($($i + 1)-$($end + 1) / $($stagedPaths.Count))..."
        & gh release upload $tag @batch --clobber
        if ($LASTEXITCODE -ne 0) { throw "Failed to upload batch starting at index $i." }
    }

    Write-Host "Release '$tag' upload completed."

    if ($PushManifest) {
        Write-Host "Committing and pushing Launcher/manifest.json..."
        git add $manifestPath
        git commit -m "chore(launcher): update manifest for $tag"
        git push
    } else {
        Write-Host "Next step: commit and push Launcher/manifest.json to 'main' (or re-run with -PushManifest)."
    }
}
finally {
    if (Test-Path $stagingDir) {
        Remove-Item -Path $stagingDir -Recurse -Force
    }
}
