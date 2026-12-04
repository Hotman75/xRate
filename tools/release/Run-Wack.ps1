<#
.SYNOPSIS
  Runs the Windows App Certification Kit (appcert.exe) on an MSIX. Run it in an ADMINISTRATOR terminal.
.DESCRIPTION
  Imports artifacts/wack/xRate-test.cer into LocalMachine\TrustedPeople if missing, then runs
  appcert.exe reset, appcert.exe test -appxpackagepath <msix> -reportoutputpath artifacts/wack/<name>.xml.
  Report: pwsh tools/release/Read-WackReport.ps1 -Path artifacts/wack/<name>.xml
  Do not use the PC while the test runs. Afterwards, the test certificate can be removed from
  LocalMachine\TrustedPeople and appcert reset can be run again.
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
    Write-Host 'Run-Wack.ps1 must be run in an administrator terminal (right-click > Run as administrator).' -ForegroundColor Red
    Write-Host 'Nothing was changed.'
    exit 2
}

if (-not (Test-Path -LiteralPath $Package)) { throw "Package not found: $Package" }
$pkg = (Resolve-Path -LiteralPath $Package).Path
if (-not $Cer) { $Cer = Join-Path $root 'artifacts\wack\xRate-test.cer' }
if (-not (Test-Path -LiteralPath $Cer)) { throw "Certificate not found: $Cer (run Build-Msix.ps1 first)" }

$cerObj = [Security.Cryptography.X509Certificates.X509Certificate2]::new((Resolve-Path -LiteralPath $Cer).Path)
if (-not (Get-ChildItem Cert:\LocalMachine\TrustedPeople | Where-Object Thumbprint -eq $cerObj.Thumbprint)) {
    Write-Host "Importing certificate $($cerObj.Thumbprint) into LocalMachine\TrustedPeople"
    Import-Certificate -FilePath $Cer -CertStoreLocation Cert:\LocalMachine\TrustedPeople | Out-Null
}

$appcert = Join-Path ${env:ProgramFiles(x86)} 'Windows Kits\10\App Certification Kit\appcert.exe'
if (-not (Test-Path -LiteralPath $appcert)) { throw "appcert.exe not found: $appcert (Windows SDK / App Certification Kit)" }

$wackDir = Join-Path $root 'artifacts\wack'
New-Item -ItemType Directory -Force -Path $wackDir | Out-Null
$report = Join-Path $wackDir ([IO.Path]::GetFileNameWithoutExtension($pkg) + '.xml')

# appcert refuses to overwrite an existing report: archive the previous one with its timestamp.
if (Test-Path -LiteralPath $report) {
    $stamp = (Get-Item -LiteralPath $report).LastWriteTime.ToString('yyyyMMdd-HHmmss')
    $archived = [IO.Path]::ChangeExtension($report, ".$stamp.xml")
    Move-Item -LiteralPath $report -Destination $archived -Force
    Write-Host "Previous report archived: $archived"
}

& $appcert reset
if ($LASTEXITCODE -ne 0) { throw "appcert reset failed (code $LASTEXITCODE)" }
& $appcert test -appxpackagepath $pkg -reportoutputpath $report
$code = $LASTEXITCODE
Write-Host "appcert finished (code $code). Report: $report"
if ($code -ne 0) { Write-Warning "appcert did not complete: the report below may be missing or incomplete." }
if (Test-Path -LiteralPath $report) { & (Join-Path $PSScriptRoot 'Read-WackReport.ps1') -Path $report }
exit $code
