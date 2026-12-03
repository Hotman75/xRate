<#
.SYNOPSIS
  Restaure le dossier de données xRate depuis une sauvegarde de Backup-XRateData.ps1.
.DESCRIPTION
  Refuse si xRate tourne (Get-Process en lecture seule ; n'arrête rien : fermez xRate vous-même).
  Avant d'écraser, copie l'état courant dans <BackupRoot>\pre-restore-<horodatage>. Puis le dossier cible devient
  identique à la sauvegarde : fichiers copiés, fichiers absents de la sauvegarde supprimés (ex. preferences.json
  créé par la v2 quand on rejoue un état v1), sauf avec -NoDelete. Vérifie les SHA256 après restauration.
  Supporte -WhatIf.
#>
[CmdletBinding(SupportsShouldProcess)]
param(
    [Parameter(Mandatory)][string]$BackupDir,
    [string]$DataDir,
    [string]$BackupRoot = (Join-Path $env:USERPROFILE 'xRate-backups'),
    [switch]$NoDelete,
    [string[]]$ProcessName   # réservé aux essais : noms de processus à surveiller (défaut xRate.App, xRateExt)
)
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'lib\DataDir.ps1')

$backup = (Resolve-Path -LiteralPath $BackupDir).Path.TrimEnd('\')
$manifestPath = Join-Path $backup 'backup-manifest.json'
if (-not (Test-Path -LiteralPath $manifestPath)) { throw "Pas de backup-manifest.json dans $backup : ce n'est pas une sauvegarde de Backup-XRateData.ps1." }
$manifest = Get-Content -LiteralPath $manifestPath -Raw | ConvertFrom-Json
# Entrées du manifeste, chemins normalisés au format Windows (ConvertTo-ManifestPath) ; tableau vide si Files l'est.
$entries = @(@($manifest.Files) | Where-Object { $null -ne $_ } |
    ForEach-Object { [pscustomobject]@{ Path = (ConvertTo-ManifestPath $_.Path); Sha256 = $_.Sha256 } })

$running = if ($ProcessName) { Get-XRateRunningProcess -Name $ProcessName } else { Get-XRateRunningProcess }
if ($running.Count -gt 0) {
    throw "xRate tourne ($(($running | ForEach-Object { "$($_.ProcessName) PID $($_.Id)" }) -join ', ')). Fermez-le puis relancez ; ce script n'arrête aucun processus."
}

# La sauvegarde elle-même doit être intacte.
$bad = @()
foreach ($f in $entries) {
    $p = Join-Path $backup $f.Path
    if (-not (Test-Path -LiteralPath $p)) { $bad += "manquant : $($f.Path)"; continue }
    $h = (Get-FileHash -LiteralPath $p -Algorithm SHA256).Hash
    if ($h -ne $f.Sha256) { $bad += "altéré : $($f.Path)" }
}
if ($bad.Count -gt 0) { throw "Sauvegarde corrompue :`n  $($bad -join "`n  ")" }

$dest = Resolve-XRateDataDir -DataDir $DataDir
$destFull = [IO.Path]::GetFullPath($dest).TrimEnd('\')

# Chaque Path du manifeste, une fois résolu, doit rester sous le dossier cible et sous la sauvegarde (pas de '..\', pas de chemin absolu).
foreach ($f in $entries) {
    foreach ($base in $destFull, $backup) {
        $full = [IO.Path]::GetFullPath((Join-Path $base $f.Path))
        if (-not $full.StartsWith($base + '\', [StringComparison]::OrdinalIgnoreCase)) {
            throw "Manifeste refusé : le chemin '$($f.Path)' sort de $base."
        }
    }
}
if (-not $PSCmdlet.ShouldProcess($destFull, "Restaurer depuis $backup")) { return }

# Filet de sécurité : état courant copié avant écrasement.
if (Test-Path -LiteralPath $destFull) {
    $safety = Join-Path $BackupRoot ("pre-restore-" + (Get-Date -Format 'yyyyMMdd-HHmmss'))
    New-Item -ItemType Directory -Path $safety | Out-Null
    Copy-Item -Path (Join-Path $destFull '*') -Destination $safety -Recurse -Force -ErrorAction Stop
    # La copie doit correspondre à la source AVANT tout écrasement ou suppression.
    # Compare-ManifestLines : un dossier courant vide (donc une copie vide) ne fait pas échouer Compare-Object.
    $srcM = ConvertTo-ManifestLines (Get-DirectoryManifest -Dir $destFull)
    $cpyM = ConvertTo-ManifestLines (Get-DirectoryManifest -Dir $safety)
    if (@(Compare-ManifestLines $srcM $cpyM).Count -gt 0 -or @($srcM | Where-Object { $_ -like '*|ILLISIBLE' }).Count -gt 0) {
        throw "Copie de sécurité non conforme à la source (ou fichier illisible) : $safety. Rien n'a été modifié."
    }
    Write-Host "État courant conservé : $safety"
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
            Write-Host "Supprimé (absent de la sauvegarde) : $rel"
        }
    }
}

# Vérification SHA256.
$ko = @()
foreach ($f in $entries) {
    $h = (Get-FileHash -LiteralPath (Join-Path $destFull $f.Path) -Algorithm SHA256).Hash
    if ($h -ne $f.Sha256) { $ko += $f.Path }
}
if ($ko.Count -gt 0) { throw "Restauration non conforme : $($ko -join ', ')" }
Write-Host "Restauration OK : $destFull ($($entries.Count) fichier(s) vérifié(s))"
