<#
.SYNOPSIS
  Restores the xRate data folder from a backup made by Backup-XRateData.ps1.
.DESCRIPTION
  Refuses to run while xRate is running (read-only Get-Process; stops nothing: close xRate yourself).
  Before overwriting, copies the current state to <BackupRoot>\pre-restore-<timestamp>. Then the target folder becomes
  identical to the backup: files copied, files absent from the backup deleted (e.g. preferences.json
  created by v2 when a v1 state is replayed), unless -NoDelete is given. Verifies the SHA256 hashes after restoring.
  Supports -WhatIf.
#>
[CmdletBinding(SupportsShouldProcess)]
param(
    [Parameter(Mandatory)][string]$BackupDir,
    [string]$DataDir,
    [string]$BackupRoot = (Join-Path $env:USERPROFILE 'xRate-backups'),
    [switch]$NoDelete,
    [string[]]$ProcessName   # reserved for tests: process names to watch (default xRate.App, xRateExt)
)
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'lib\DataDir.ps1')

$backup = (Resolve-Path -LiteralPath $BackupDir).Path.TrimEnd('\')
$manifestPath = Join-Path $backup 'backup-manifest.json'
if (-not (Test-Path -LiteralPath $manifestPath)) { throw "No backup-manifest.json in ${backup}: this is not a Backup-XRateData.ps1 backup." }
$manifest = Get-Content -LiteralPath $manifestPath -Raw | ConvertFrom-Json
# Manifest entries, paths normalized to the Windows format (ConvertTo-ManifestPath); empty array if Files is empty.
$entries = @(@($manifest.Files) | Where-Object { $null -ne $_ } |
    ForEach-Object { [pscustomobject]@{ Path = (ConvertTo-ManifestPath $_.Path); Sha256 = $_.Sha256 } })

$running = if ($ProcessName) { Get-XRateRunningProcess -Name $ProcessName } else { Get-XRateRunningProcess }
if ($running.Count -gt 0) {
    throw "xRate is running ($(($running | ForEach-Object { "$($_.ProcessName) PID $($_.Id)" }) -join ', ')). Close it and run again; this script stops no process."
}

# The backup itself must be intact.
$bad = @()
foreach ($f in $entries) {
    $p = Join-Path $backup $f.Path
    if (-not (Test-Path -LiteralPath $p)) { $bad += "missing: $($f.Path)"; continue }
    $h = (Get-FileHash -LiteralPath $p -Algorithm SHA256).Hash
    if ($h -ne $f.Sha256) { $bad += "altered: $($f.Path)" }
}
if ($bad.Count -gt 0) { throw "Corrupted backup:`n  $($bad -join "`n  ")" }

$dest = Resolve-XRateDataDir -DataDir $DataDir
$destFull = [IO.Path]::GetFullPath($dest).TrimEnd('\')

# Each manifest Path, once resolved, must stay under the target folder and under the backup (no '..\', no absolute path).
foreach ($f in $entries) {
    foreach ($base in $destFull, $backup) {
        $full = [IO.Path]::GetFullPath((Join-Path $base $f.Path))
        if (-not $full.StartsWith($base + '\', [StringComparison]::OrdinalIgnoreCase)) {
            throw "Manifest rejected: the path '$($f.Path)' escapes $base."
        }
    }
}
if (-not $PSCmdlet.ShouldProcess($destFull, "Restore from $backup")) { return }

# Safety net: current state copied before overwriting.
if (Test-Path -LiteralPath $destFull) {
    $safety = Join-Path $BackupRoot ("pre-restore-" + (Get-Date -Format 'yyyyMMdd-HHmmss'))
    New-Item -ItemType Directory -Path $safety | Out-Null
    Copy-Item -Path (Join-Path $destFull '*') -Destination $safety -Recurse -Force -ErrorAction Stop
    # The copy must match the source BEFORE any overwrite or deletion.
    # Compare-ManifestLines : an empty current folder (hence an empty copy) does not make Compare-Object fail.
    $srcM = ConvertTo-ManifestLines (Get-DirectoryManifest -Dir $destFull)
    $cpyM = ConvertTo-ManifestLines (Get-DirectoryManifest -Dir $safety)
    if (@(Compare-ManifestLines $srcM $cpyM).Count -gt 0 -or @($srcM | Where-Object { $_ -like '*|UNREADABLE' }).Count -gt 0) {
        throw "Safety copy does not match the source (or unreadable file): $safety. Nothing was modified."
    }
    Write-Host "Current state kept: $safety"
} else {
    New-Item -ItemType Directory -Path $destFull | Out-Null
}

$wanted = @{}
foreach ($f in $entries) {
    $wanted[$f.Path.ToLowerInvariant()] = $true
    $target = Join-Path $destFull $f.Path
    New-Item -ItemType Directory -Force -Path (Split-Path $target -Parent) | Out-Null
    Copy-Item -LiteralPath (Join-Path $backup $f.Path) -Destination $target -Force
}
if (-not $NoDelete) {
    foreach ($f in Get-ChildItem -LiteralPath $destFull -Recurse -File -Force) {
        $rel = ConvertTo-ManifestPath $f.FullName.Substring($destFull.Length + 1)
        if (-not $wanted.ContainsKey($rel.ToLowerInvariant())) {
            Remove-Item -LiteralPath $f.FullName -Force
            Write-Host "Deleted (absent from the backup): $rel"
        }
    }
}

# SHA256 verification.
$ko = @()
foreach ($f in $entries) {
    $h = (Get-FileHash -LiteralPath (Join-Path $destFull $f.Path) -Algorithm SHA256).Hash
    if ($h -ne $f.Sha256) { $ko += $f.Path }
}
if ($ko.Count -gt 0) { throw "Restore mismatch: $($ko -join ', ')" }
Write-Host "Restore OK: $destFull ($($entries.Count) file(s) verified)"
