<#
.SYNOPSIS
    Scans a Unity Windows build directory and generates Launcher/manifest.json with real file sizes and SHA-256 hashes.
#>
param(
    [string]$BuildDir = (Join-Path $PSScriptRoot "..\Build"),
    [string]$OutputManifest = (Join-Path $PSScriptRoot "manifest.json"),
    [string]$Version = "0.1.0",
    [string]$ExecutablePath = "Chronicles of the Shrouded Ruins.exe",
    [long]$ConfirmationThresholdBytes = 10485760,
    [string]$ReleaseBaseUrl = "https://github.com/tyc9189354-droid/Chronicles-of-the-Shrouded-Ruins/releases/latest/download"
)

$ErrorActionPreference = "Stop"

$resolvedBuildDir = (Resolve-Path $BuildDir).Path
$exeFullPath = Join-Path $resolvedBuildDir $ExecutablePath
if (-not (Test-Path $exeFullPath)) {
    throw "Executable not found at '$exeFullPath'."
}

$files = Get-ChildItem -Path $resolvedBuildDir -Recurse -File | Where-Object {
    $_.FullName -notmatch "BackUpThisFolder_ButDontShipItWithYourGame" -and
    $_.FullName -notmatch "BurstDebugInformation_DoNotShip" -and
    $_.Extension -ne ".pdb" -and
    $_.Name -ne "manifest.json"
} | Sort-Object FullName

$entries = New-Object System.Collections.Generic.List[object]
$totalBytes = 0L

foreach ($file in $files) {
    $relativePath = $file.FullName.Substring($resolvedBuildDir.Length).TrimStart('\', '/').Replace('\', '/')
    $hash = (Get-FileHash -Path $file.FullName -Algorithm SHA256).Hash.ToLowerInvariant()
    # GitHub Releases normalizes spaces in asset filenames to '.'
    $assetName = $relativePath.Replace('/', '__').Replace(' ', '.')

    $entries.Add([ordered]@{
        path        = $relativePath
        sizeBytes   = [long]$file.Length
        sha256      = $hash
        downloadUrl = "$($ReleaseBaseUrl.TrimEnd('/'))/$assetName"
    })
    $totalBytes += $file.Length
}

$manifest = [ordered]@{
    version                    = $Version
    executablePath             = $ExecutablePath
    confirmationThresholdBytes = $ConfirmationThresholdBytes
    files                      = $entries
}

$json = $manifest | ConvertTo-Json -Depth 4
[System.IO.File]::WriteAllText($OutputManifest, $json, [System.Text.UTF8Encoding]::new($false))

Write-Host "Generated manifest: $OutputManifest"
Write-Host "Version: $Version | Files: $($entries.Count) | Total Size: $([math]::Round($totalBytes / 1MB, 2)) MB"
