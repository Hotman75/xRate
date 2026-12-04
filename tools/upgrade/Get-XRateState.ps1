<#
.SYNOPSIS
  État d'xRate sur le poste, en lecture seule et sans élévation.
.DESCRIPTION
  Affiche : paquets xRate installés (Get-AppxPackage, utilisateur courant) avec versions ; processus xRate en cours ;
  fichiers du dossier de données (taille, SHA256, date) ; déclarations de tâche de fond et de dossier partagé du
  manifeste installé. L'enregistrement réel de la tâche de fond (BackgroundTaskRegistration) n'est visible que
  depuis le paquet lui-même : le script ne peut que confirmer la déclaration dans le manifeste.
  -Json émet l'état en JSON (comparaisons avant/après mise à niveau).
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

Write-Host '== Paquets xRate installés'
if ($packages.Count -eq 0) { Write-Host '  aucun' } else {
    $packages | Format-Table Name, Version, Architecture, PublisherId, SignatureKind, BackgroundTaskDeclared -AutoSize | Out-String | Write-Host
}
Write-Host '== Processus xRate'
if ($processes.Count -eq 0) { Write-Host '  aucun' } else { $processes | Format-Table -AutoSize | Out-String | Write-Host }
Write-Host "== Dossier de données : $resolvedDir $(if (-not $state.DataDirExists) { '(absent)' })"
if ($dataError) { Write-Host "  $dataError" -ForegroundColor Yellow }
if ($files.Count -gt 0) { $files | Format-Table Path, Size, LastWriteTime, Sha256 -AutoSize | Out-String -Width 250 | Write-Host }
Write-Host '== Tâche de fond : déclarée dans le manifeste (voir BackgroundTaskDeclared) ; enregistrement réel non observable ici.'
