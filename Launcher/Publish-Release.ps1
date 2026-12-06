<#
.SYNOPSIS
    Optionally builds Unity Windows player, auto-bumps version, generates Launcher/manifest.json, and uploads assets to GitHub Releases.
#>
param(
    [string]$Version = "",
    [switch]$AutoBump,
    [switch]$BuildUnity,
    [string]$UnityExePath = "C:\Program Files\Unity\Hub\Editor\6000.6.12f1\Editor\Unity.exe",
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

$manifestPath = Join-Path $PSScriptRoot "manifest.json"
if ([string]::IsNullOrWhiteSpace($Version)) {
    if ($AutoBump -and (Test-Path $manifestPath)) {
        $currentManifest = Get-Content -Path $manifestPath -Raw | ConvertFrom-Json
        $parts = $currentManifest.version.Split('.')
        if ($parts.Length -eq 3 -and [int]::TryParse($parts[2], [ref]$null)) {
            $Version = "$($parts[0]).$($parts[1]).$([int]$parts[2] + 1)"
        } else {
            throw "Cannot auto-bump version '$($currentManifest.version)'. Specify -Version explicitly."
        }
    } else {
        $Version = "0.1.0"
    }
}

if ($BuildUnity) {
    if (Get-Process -Name "Unity" -ErrorAction SilentlyContinue) {
        throw "Unity Editor is currently open. Close Unity Editor first, or use the Unity menu 'ShroudedRuins -> Build & Publish Release (AutoBump)'."
    }
    if (-not (Test-Path $UnityExePath)) {
        throw "Unity executable not found at '$UnityExePath'."
    }
    $unityProjectPath = (Resolve-Path (Join-Path $PSScriptRoot "..\Chronicles of the Shrouded Ruins")).Path
    Write-Host "[0/4] Building Unity Windows64 player via batchmode..."
    & $UnityExePath -batchmode -quit -projectPath $unityProjectPath -executeMethod ShroudedRuins.Engine.Editor.BuildAndPublishTool.BuildWindowsCli
    if ($LASTEXITCODE -ne 0) {
        throw "Unity batchmode build failed with exit code $LASTEXITCODE."
    }
}

$tag = if ($Version.StartsWith("v")) { $Version } else { "v$Version" }
$plainVersion = $Version.TrimStart('v')
if ([string]::IsNullOrWhiteSpace($ReleaseNotes)) {
    $ReleaseNotes = "Automated release $tag"
}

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
    $batchSize = 15
    for ($i = 0; $i -lt $stagedPaths.Count; $i += $batchSize) {
        $end = [math]::Min($i + $batchSize - 1, $stagedPaths.Count - 1)
        $batch = $stagedPaths[$i..$end]
        Write-Host "  Uploading batch $([math]::Floor($i / $batchSize) + 1) ($($i + 1)-$($end + 1) / $($stagedPaths.Count))..."

        $uploaded = $false
        for ($attempt = 1; $attempt -le 4; $attempt++) {
            & gh release upload $tag @batch --clobber
            if ($LASTEXITCODE -eq 0) {
                $uploaded = $true
                break
            }
            Write-Warning "Batch starting at index $i failed (attempt $attempt/4). Retrying in $($attempt * 2)s..."
            Start-Sleep -Seconds ($attempt * 2)
        }

        if (-not $uploaded) {
            Write-Warning "Batch starting at index $i failed after 4 attempts; falling back to per-file upload..."
            foreach ($singleFile in $batch) {
                $singleOk = $false
                for ($fileAttempt = 1; $fileAttempt -le 3; $fileAttempt++) {
                    & gh release upload $tag $singleFile --clobber
                    if ($LASTEXITCODE -eq 0) {
                        $singleOk = $true
                        break
                    }
                    Start-Sleep -Seconds ($fileAttempt * 2)
                }
                if (-not $singleOk) {
                    throw "Failed to upload asset '$singleFile' (batch starting at index $i)."
                }
            }
        }

        Start-Sleep -Milliseconds 350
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
