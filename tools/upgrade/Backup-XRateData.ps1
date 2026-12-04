<#
.SYNOPSIS
  Copie horodatée du dossier de données xRate (lecture seule côté source).
.DESCRIPTION
  Source : -DataDir, sinon le dossier résolu comme PathHelper (%LOCALAPPDATA%\Publishers\<publisherId>\xrate,
  repli %LOCALAPPDATA%\xrate). Destination : <BackupRoot>\<yyyyMMdd-HHmmss> (défaut %USERPROFILE%\xRate-backups,
  hors dépôt). Écrit backup-manifest.json (chemin d'origine, tailles, SHA256) puis vérifie la copie.
  Affiche le chemin de la sauvegarde ; n'arrête aucun processus (prévient si xRate tourne : copie possiblement
  incohérente, fermer xRate avant de sauvegarder).
#>
[CmdletBinding()]
param(
    [string]$DataDir,
    [string]$BackupRoot = (Join-Path $env:USERPROFILE 'xRate-backups')
)
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'lib\DataDir.ps1')

$src = Resolve-XRateDataDir -DataDir $DataDir
if (-not (Test-Path -LiteralPath $src)) { throw "Dossier de données introuvable : $src" }
$running = Get-XRateRunningProcess
if ($running.Count -gt 0) {
    Write-Warning "xRate tourne ($(($running | ForEach-Object { "$($_.ProcessName) PID $($_.Id)" }) -join ', ')) : la copie peut être prise en cours d'écriture."
}

$stamp = Get-Date -Format 'yyyyMMdd-HHmmss'
$dest = Join-Path $BackupRoot $stamp
if (Test-Path -LiteralPath $dest) { throw "La destination existe déjà : $dest" }
New-Item -ItemType Directory -Path $dest | Out-Null

# Copie fichier par fichier avec partage permissif (un lecteur xRate ne gêne pas, et inversement).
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

# Vérification : la copie doit être identique à la source (sauf écriture concurrente).
$srcFiles = Get-DirectoryManifest -Dir $srcRoot
# Compare-ManifestLines : dossier source vide (sauvegarde vide) sans échec de Compare-Object.
$diff = @(Compare-ManifestLines (ConvertTo-ManifestLines $srcFiles) (ConvertTo-ManifestLines $files))
if ($diff.Count -gt 0) { Write-Warning "Écart source/copie (écriture concurrente ?) : $(($diff | ForEach-Object { $_.InputObject }) -join '; ')" }

Write-Host "Sauvegarde : $dest ($(@($files).Count) fichier(s))"
$dest
