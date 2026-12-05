<#
.SYNOPSIS
  Installs an xRate package downloaded from GitHub Releases (xRate app or xRate: Currency Converter for Command Palette).
.DESCRIPTION
  Put this script, the .msixbundle and xRate-signing.cer in the same folder, then run:
      powershell -ExecutionPolicy Bypass -File .\Install-xRate.ps1
  1. Checks that xRate-signing.cer is one of the xRate release certificates pinned in this script (thumbprints copied
     from tools/release/release-cert-thumbprints.txt when the release is built), that it carries the xRate publisher,
     and that the bundle is signed by it.
  2. Imports the certificate into LocalMachine\TrustedPeople if it is not there yet (one administrator prompt; only
     this step runs elevated). The certificate is self-signed: Windows refuses the package (error 0x800B0109) until it
     is trusted.
  3. Installs the bundle for the current user with Add-AppxPackage.
  The GitHub package has the same identity as the Microsoft Store one: it replaces the Store version (same data and
  settings), and the Store takes over again with its next higher version.
.PARAMETER Bundle
  Path of the .msixbundle. Default: the only xRate*.msixbundle next to this script.
.PARAMETER Cer
  Path of the certificate. Default: xRate-signing.cer next to this script.
.NOTES
  Check the downloaded files first: SHA256SUMS of the release, or gh attestation verify <file> --repo Hotman75/xRate.
  The copy of this script in the repository pins no certificate and refuses to run: use the one attached to a release.
#>
[CmdletBinding()]
param(
    [string]$Bundle,
    [string]$Cer,
    # Internal: elevated pass that only imports the certificate whose thumbprint is -Thumbprint.
    [switch]$ImportCertificateOnly,
    [string]$Thumbprint
)
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version 2

if ($PSVersionTable.PSEdition -ne 'Core') {
    # Started from a PowerShell 7 terminal, Windows PowerShell inherits the PowerShell 7 module folders first and loads
    # incompatible copies of the built-in modules (Get-AuthenticodeSignature, Appx fail): keep the Windows PowerShell ones.
    $env:PSModulePath = (($env:PSModulePath -split ';') | Where-Object { $_ -and $_ -notmatch '\\PowerShell\\|\\microsoft\.powershell_' }) -join ';'
}

# Publisher of the xRate packages (Identity Publisher of the manifests, same as the Microsoft Store).
$ExpectedPublisher = 'CN=CA938298-1CC2-4C29-B546-D8367F20D6A1'
# Trust anchor: thumbprints of the xRate release certificates. Filled by Build-GitHubRelease.ps1 from
# tools/release/release-cert-thumbprints.txt (the marker line below is replaced); empty in the repository copy.
$TrustedThumbprints = @(
    # <release-cert-thumbprints>
)
$here = if ($PSScriptRoot) { $PSScriptRoot } else { (Get-Location).Path }

function Write-Step([string]$Text) { Write-Host "==> $Text" -ForegroundColor Cyan }
function Stop-WithError([string]$Text) {
    Write-Host "ERROR: $Text" -ForegroundColor Red
    exit 1
}
function Test-Elevated {
    $principal = New-Object Security.Principal.WindowsPrincipal([Security.Principal.WindowsIdentity]::GetCurrent())
    return $principal.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)
}
function Test-TrustedPeople([string]$Thumbprint) {
    $store = New-Object System.Security.Cryptography.X509Certificates.X509Store('TrustedPeople', 'LocalMachine')
    $store.Open('ReadOnly')
    try { return [bool]($store.Certificates | Where-Object { $_.Thumbprint -eq $Thumbprint }) } finally { $store.Close() }
}

if (-not $Cer) { $Cer = Join-Path $here 'xRate-signing.cer' }
if (-not (Test-Path -LiteralPath $Cer)) { Stop-WithError "Certificate not found: $Cer (download xRate-signing.cer from the same release)." }
$Cer = (Resolve-Path -LiteralPath $Cer).Path
$certificate = New-Object System.Security.Cryptography.X509Certificates.X509Certificate2(, [System.IO.File]::ReadAllBytes($Cer))
if ($certificate.HasPrivateKey) { Stop-WithError "$Cer contains a private key: this is not the published certificate." }
if ($certificate.Subject -cne $ExpectedPublisher) {
    Stop-WithError "Unexpected certificate subject '$($certificate.Subject)' (expected $ExpectedPublisher). Download the files again from the xRate releases page."
}
if (@($TrustedThumbprints).Count -eq 0) {
    Stop-WithError 'This copy of Install-xRate.ps1 pins no xRate certificate: download the Install-xRate.ps1 attached to an xRate release.'
}
if (@($TrustedThumbprints) -notcontains $certificate.Thumbprint) {
    Stop-WithError "$Cer is not an xRate release certificate (thumbprint $($certificate.Thumbprint)). Download the files again from the xRate releases page."
}

# Elevated pass: import the certificate, nothing else; refused if the file changed since the first pass.
if ($ImportCertificateOnly) {
    if (-not $Thumbprint -or $certificate.Thumbprint -ne $Thumbprint.ToUpperInvariant()) {
        Write-Host "ERROR: $Cer changed since the signature check (thumbprint $($certificate.Thumbprint), expected $Thumbprint): nothing imported." -ForegroundColor Red
        Start-Sleep -Seconds 5
        exit 1
    }
    try {
        $store = New-Object System.Security.Cryptography.X509Certificates.X509Store('TrustedPeople', 'LocalMachine')
        $store.Open('ReadWrite')
        try { $store.Add($certificate) } finally { $store.Close() }
        exit 0
    } catch {
        Write-Host "ERROR: certificate import failed: $($_.Exception.Message)" -ForegroundColor Red
        Start-Sleep -Seconds 5
        exit 1
    }
}

# 1. Bundle and signature.
if (-not $Bundle) {
    $found = @(Get-ChildItem -LiteralPath $here -Filter 'xRate*.msixbundle' -File)
    if ($found.Count -eq 0) { Stop-WithError "No xRate*.msixbundle next to this script ($here). Download the .msixbundle of the release, or pass -Bundle <path>." }
    if ($found.Count -gt 1) { Stop-WithError "Several bundles found in $here ($($found.Name -join ', ')). Choose one: -Bundle <path>." }
    $Bundle = $found[0].FullName
}
if (-not (Test-Path -LiteralPath $Bundle)) { Stop-WithError "Bundle not found: $Bundle" }
$Bundle = (Resolve-Path -LiteralPath $Bundle).Path

Write-Step "Checking the signature of $(Split-Path -Leaf $Bundle)"
$signature = Get-AuthenticodeSignature -LiteralPath $Bundle
if (-not $signature.SignerCertificate) { Stop-WithError "The bundle is not signed ($($signature.Status)). Do not install it." }
if ($signature.SignerCertificate.Thumbprint -ne $certificate.Thumbprint) {
    Stop-WithError "The bundle is signed by another certificate ($($signature.SignerCertificate.Subject), $($signature.SignerCertificate.Thumbprint)) than $Cer. Download both files from the same release."
}
# Before the import, a self-signed signature is reported as UnknownError/NotTrusted; HashMismatch means a damaged file.
if ($signature.Status -notin 'Valid', 'UnknownError', 'NotTrusted') {
    Stop-WithError "Invalid signature: $($signature.Status). $($signature.StatusMessage) Download the bundle again."
}
Write-Host "    Signed by $($certificate.Subject), thumbprint $($certificate.Thumbprint)."

# 2. Certificate in LocalMachine\TrustedPeople.
if (Test-TrustedPeople $certificate.Thumbprint) {
    Write-Step 'The xRate certificate is already trusted on this PC.'
} else {
    Write-Step 'Trusting the xRate certificate (LocalMachine\TrustedPeople): Windows will ask for administrator rights.'
    if (Test-Elevated) {
        $store = New-Object System.Security.Cryptography.X509Certificates.X509Store('TrustedPeople', 'LocalMachine')
        $store.Open('ReadWrite')
        try { $store.Add($certificate) } finally { $store.Close() }
    } else {
        $hostExe = (Get-Process -Id $PID).Path
        $argList = @('-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', "`"$PSCommandPath`"", '-ImportCertificateOnly', '-Cer', "`"$Cer`"", '-Thumbprint', $certificate.Thumbprint)
        try {
            $proc = Start-Process -FilePath $hostExe -ArgumentList $argList -Verb RunAs -Wait -PassThru
        } catch {
            Stop-WithError 'Administrator rights were refused: the certificate was not imported, and Windows will not install the package without it.'
        }
        if ($proc.ExitCode -ne 0) { Stop-WithError "The certificate import failed (exit code $($proc.ExitCode))." }
    }
    if (-not (Test-TrustedPeople $certificate.Thumbprint)) { Stop-WithError 'The certificate is still not in LocalMachine\TrustedPeople.' }
    Write-Host '    Certificate imported.'
}

# 3. Installation for the current user.
Write-Step "Installing $(Split-Path -Leaf $Bundle)"
if ($PSVersionTable.PSEdition -eq 'Core') {
    # PowerShell 7: the Appx module only loads through Windows PowerShell compatibility.
    Import-Module Appx -UseWindowsPowerShell -WarningAction SilentlyContinue
}
try {
    Add-AppxPackage -Path $Bundle -ForceApplicationShutdown
} catch {
    $message = $_.Exception.Message
    $hint = switch -Regex ($message) {
        '0x800B0109' { 'The certificate is not trusted (0x800B0109): it must be in LocalMachine\TrustedPeople. Run this script again and accept the administrator prompt.' }
        '0x80073D06' { 'A higher version of this xRate package is already installed (0x80073D06), for instance from the Microsoft Store. Keep it, or uninstall it first.' }
        '0x80073CFB' { 'This exact version is already installed with different contents (0x80073CFB). Uninstall it first (Settings > Apps), then run this script again.' }
        '0x80073CF3' { 'Windows rejected the update (0x80073CF3): see the details above, or run Get-AppPackageLog -ActivityID <id> from the message.' }
        '0x80073D02' { 'The app is running (0x80073D02): close xRate (and PowerToys for the Command Palette extension), then run this script again.' }
        default { 'See the message above; Get-AppPackageLog -ActivityID <id> gives the details.' }
    }
    Write-Host $message -ForegroundColor DarkYellow
    Stop-WithError $hint
}
Write-Host ''
Write-Host 'xRate is installed. It replaces any Microsoft Store copy of the same product; the Store takes over again with its next higher version.' -ForegroundColor Green
