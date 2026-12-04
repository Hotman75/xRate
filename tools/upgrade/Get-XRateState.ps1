<#
.SYNOPSIS
  State of xRate on this machine, read-only and without elevation.
.DESCRIPTION
  Shows: installed xRate packages (Get-AppxPackage, current user) with versions; running xRate processes;
  files of the data folder (size, SHA256, date); background task and shared folder declarations of the
  installed manifest. The actual registration of the background task (BackgroundTaskRegistration) is only visible
  from the package itself: the script can only confirm the declaration in the manifest.
  -Json emits the state as JSON (before/after upgrade comparisons).
#>
[CmdletBinding()]
param(
    [string]$DataDir,
    [switch]$Json
)
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'lib\DataDir.ps1')

$packages = @()
foreach ($name in $script:XRatePackageNames) {
    foreach ($p in @(Get-AppxPackage -Name $name -ErrorAction SilentlyContinue)) {
        $manifestPath = Join-Path $p.InstallLocation 'AppxManifest.xml'
        $bgDeclared = $false
        $cacheFolder = $false
        if (Test-Path -LiteralPath $manifestPath) {
            $text = Get-Content -LiteralPath $manifestPath -Raw
            $bgDeclared = $text -match 'windows\.backgroundTasks'
            $cacheFolder = $text -match 'windows\.publisherCacheFolders'
        }
        $packages += [pscustomobject]@{
            Name = $p.Name; Version = "$($p.Version)"; Architecture = "$($p.Architecture)"; PublisherId = $p.PublisherId
            SignatureKind = "$($p.SignatureKind)"; IsDevelopmentMode = $p.IsDevelopmentMode; Status = "$($p.Status)"
            PackageFullName = $p.PackageFullName; InstallLocation = $p.InstallLocation
            BackgroundTaskDeclared = $bgDeclared; PublisherCacheFolderDeclared = $cacheFolder
        }
    }
}

$processes = @(Get-XRateRunningProcess | ForEach-Object { [pscustomobject]@{ Name = $_.ProcessName; Id = $_.Id } })

$resolvedDir = $null; $dataError = $null
try { $resolvedDir = Resolve-XRateDataDir -DataDir $DataDir } catch { $dataError = $_.Exception.Message }
$files = @()
if ($resolvedDir -and (Test-Path -LiteralPath $resolvedDir)) {
    $files = @(Get-DirectoryManifest -Dir $resolvedDir | ForEach-Object {
        $item = Get-Item -LiteralPath (Join-Path $resolvedDir $_.Path)
        [pscustomobject]@{ Path = $_.Path; Size = $_.Size; Sha256 = $_.Sha256; LastWriteTime = $item.LastWriteTime.ToString('s') }
    })
}

$state = [pscustomobject]@{
    Packages  = $packages
    Processes = $processes
    DataDir   = $resolvedDir
    DataDirExists = [bool]($resolvedDir -and (Test-Path -LiteralPath $resolvedDir))
    DataDirError = $dataError
    Files     = $files
}
if ($Json) { $state | ConvertTo-Json -Depth 5; return }

Write-Host '== Installed xRate packages'
if ($packages.Count -eq 0) { Write-Host '  none' } else {
    $packages | Format-Table Name, Version, Architecture, PublisherId, SignatureKind, BackgroundTaskDeclared -AutoSize | Out-String | Write-Host
}
Write-Host '== xRate processes'
if ($processes.Count -eq 0) { Write-Host '  none' } else { $processes | Format-Table -AutoSize | Out-String | Write-Host }
Write-Host "== Data folder: $resolvedDir $(if (-not $state.DataDirExists) { '(missing)' })"
if ($dataError) { Write-Host "  $dataError" -ForegroundColor Yellow }
if ($files.Count -gt 0) { $files | Format-Table Path, Size, LastWriteTime, Sha256 -AutoSize | Out-String -Width 250 | Write-Host }
Write-Host '== Background task: declared in the manifest (see BackgroundTaskDeclared); actual registration is not observable here.'
