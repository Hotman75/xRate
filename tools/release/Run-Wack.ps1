<#
.SYNOPSIS
  Lance le Windows App Certification Kit (appcert.exe) sur un MSIX. À exécuter dans un terminal ADMINISTRATEUR.
.DESCRIPTION
  Importe artifacts/wack/xRate-test.cer dans LocalMachine\TrustedPeople si absent, puis
  appcert.exe reset, appcert.exe test -appxpackagepath <msix> -reportoutputpath artifacts/wack/<nom>.xml.
  Rapport : pwsh tools/release/Read-WackReport.ps1 -Path artifacts/wack/<nom>.xml
  Ne pas toucher au PC pendant le test. Remise en état : docs/v2/qualite/WACK.md.
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$Package,
    [string]$Cer
)
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'lib\Dotnet.ps1')
$root = Get-RepoRoot

$principal = [Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()
if (-not $principal.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) {
    Write-Host 'Run-Wack.ps1 doit être lancé dans un terminal administrateur (clic droit > Exécuter en tant qu''administrateur).' -ForegroundColor Red
    Write-Host 'Rien n''a été modifié.'
    exit 2
}

if (-not (Test-Path -LiteralPath $Package)) { throw "Paquet introuvable : $Package" }
$pkg = (Resolve-Path -LiteralPath $Package).Path
if (-not $Cer) { $Cer = Join-Path $root 'artifacts\wack\xRate-test.cer' }
if (-not (Test-Path -LiteralPath $Cer)) { throw "Certificat introuvable : $Cer (lancer Build-Msix.ps1 d'abord)" }

$cerObj = [Security.Cryptography.X509Certificates.X509Certificate2]::new((Resolve-Path -LiteralPath $Cer).Path)
if (-not (Get-ChildItem Cert:\LocalMachine\TrustedPeople | Where-Object Thumbprint -eq $cerObj.Thumbprint)) {
    Write-Host "Import du certificat $($cerObj.Thumbprint) dans LocalMachine\TrustedPeople"
    Import-Certificate -FilePath $Cer -CertStoreLocation Cert:\LocalMachine\TrustedPeople | Out-Null
}

$appcert = Join-Path ${env:ProgramFiles(x86)} 'Windows Kits\10\App Certification Kit\appcert.exe'
if (-not (Test-Path -LiteralPath $appcert)) { throw "appcert.exe introuvable : $appcert (Windows SDK / App Certification Kit)" }

$wackDir = Join-Path $root 'artifacts\wack'
New-Item -ItemType Directory -Force -Path $wackDir | Out-Null
$report = Join-Path $wackDir ([IO.Path]::GetFileNameWithoutExtension($pkg) + '.xml')

& $appcert reset
if ($LASTEXITCODE -ne 0) { throw "appcert reset KO (code $LASTEXITCODE)" }
& $appcert test -appxpackagepath $pkg -reportoutputpath $report
$code = $LASTEXITCODE
Write-Host "appcert terminé (code $code). Rapport : $report"
if (Test-Path -LiteralPath $report) { & (Join-Path $PSScriptRoot 'Read-WackReport.ps1') -Path $report }
exit $code
