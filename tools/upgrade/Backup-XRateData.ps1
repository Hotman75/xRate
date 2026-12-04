<#
.SYNOPSIS
  Timestamped copy of the xRate data folder (read-only on the source side).
.DESCRIPTION
  Source: -DataDir, otherwise the folder resolved like PathHelper (%LOCALAPPDATA%\Publishers\<publisherId>\xrate,
  fallback %LOCALAPPDATA%\xrate). Destination: <BackupRoot>\<yyyyMMdd-HHmmss> (default %USERPROFILE%\xRate-backups,
  outside the repository). Writes backup-manifest.json (original path, sizes, SHA256) then verifies the copy.
  Prints the backup path; stops no process (warns if xRate is running: the copy may be
  inconsistent, close xRate before backing up).
#>
[CmdletBinding()]
param(
    [string]$DataDir,
    [string]$BackupRoot = (Join-Path $env:USERPROFILE 'xRate-backups')
)
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'lib\DataDir.ps1')

$src = Resolve-XRateDataDir -DataDir $DataDir
if (-not (Test-Path -LiteralPath $src)) { throw "Data folder not found: $src" }
$running = Get-XRateRunningProcess
if ($running.Count -gt 0) {
    Write-Warning "xRate is running ($(($running | ForEach-Object { "$($_.ProcessName) PID $($_.Id)" }) -join ', ')): the copy may be taken while a file is being written."
}

$stamp = Get-Date -Format 'yyyyMMdd-HHmmss'
$dest = Join-Path $BackupRoot $stamp
if (Test-Path -LiteralPath $dest) { throw "The destination already exists: $dest" }
New-Item -ItemType Directory -Path $dest | Out-Null

# File-by-file copy with permissive sharing (an xRate reader does not interfere, and vice versa).
$srcRoot = (Resolve-Path -LiteralPath $src).Path.TrimEnd('\')
foreach ($d in Get-ChildItem -LiteralPath $srcRoot -Recurse -Directory -Force) {
    New-Item -ItemType Directory -Force -Path (Join-Path $dest $d.FullName.Substring($srcRoot.Length + 1)) | Out-Null
}
foreach ($f in Get-ChildItem -LiteralPath $srcRoot -Recurse -File -Force) {
    $target = Join-Path $dest $f.FullName.Substring($srcRoot.Length + 1)
    $in = [IO.File]::Open($f.FullName, 'Open', 'Read', 'ReadWrite,Delete')
    try {
        $out = [IO.File]::Create($target)
        try { $in.CopyTo($out) } finally { $out.Dispose() }
    } finally { $in.Dispose() }
    (Get-Item -LiteralPath $target).LastWriteTimeUtc = $f.LastWriteTimeUtc
}

$files = Get-DirectoryManifest -Dir $dest
$manifest = [ordered]@{
    CreatedAt = (Get-Date).ToString('o')
    SourceDir = $srcRoot
    Machine   = $env:COMPUTERNAME
    Files     = @($files)
}
$manifestPath = Join-Path $dest 'backup-manifest.json'
$manifest | ConvertTo-Json -Depth 5 | Set-Content -LiteralPath $manifestPath -Encoding utf8

# Verification: the copy must match the source (barring a concurrent write).
$srcFiles = Get-DirectoryManifest -Dir $srcRoot
# Compare-ManifestLines: empty source folder (empty backup) without a Compare-Object failure.
$diff = @(Compare-ManifestLines (ConvertTo-ManifestLines $srcFiles) (ConvertTo-ManifestLines $files))
if ($diff.Count -gt 0) { Write-Warning "Source/copy mismatch (concurrent write?): $(($diff | ForEach-Object { $_.InputObject }) -join '; ')" }

Write-Host "Backup: $dest ($(@($files).Count) file(s))"
$dest
