<#
.SYNOPSIS
  Creates the self-signed code signing certificate of the GitHub releases (run once by the maintainer).
.DESCRIPTION
  Subject = Publisher of the manifests (same as the Microsoft Store), so the GitHub packages have the same
  PackageFamilyName as the Store ones. RSA 3072 / SHA256, code signing usage, exportable key.
  Writes, OUTSIDE the repository:
    <OutDir>\xRate-signing.pfx  (private key, protected by the password you type)
    <OutDir>\xRate-signing.cer  (public certificate, for reference; the release workflow exports its own copy)
  The certificate is then removed from Cert:\CurrentUser\My (unless -KeepInStore): the key only lives in the PFX.
  Finally prints how to pin the thumbprint in tools/release/release-cert-thumbprints.txt (trust anchor checked by
  Build-GitHubRelease.ps1 and copied into the released Install-xRate.ps1) and how to store the PFX (base64) and its
  password as secrets of the GitHub environment "release".
  Never commit the PFX; delete the local copy once it is stored in the secrets and in a password manager.
.EXAMPLE
  pwsh tools/release/New-ReleaseCertificate.ps1 -OutDir D:\keys\xRate
#>
[CmdletBinding()]
param(
    [string]$OutDir = (Join-Path $HOME 'xRate-release-signing'),
    [ValidateRange(1, 10)][int]$Years = 3,
    [switch]$KeepInStore
)
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'lib\Dotnet.ps1')
. (Join-Path $PSScriptRoot 'lib\ProductInfo.ps1')

$publisher = Get-SharedPublisher
$root = (Get-RepoRoot).TrimEnd('\') + '\'
$OutDir = [System.IO.Path]::GetFullPath($OutDir)
if (($OutDir.TrimEnd('\') + '\').StartsWith($root, [System.StringComparison]::OrdinalIgnoreCase)) {
    throw "OutDir must be outside the repository ($root): the private key must never be in the working tree."
}
$pfxPath = Join-Path $OutDir 'xRate-signing.pfx'
$cerPath = Join-Path $OutDir 'xRate-signing.cer'
if (Test-Path -LiteralPath $pfxPath) { throw "$pfxPath already exists: move it away first (it may be the current release key)." }

$password = Read-Host -AsSecureString 'PFX password (store it in a password manager)'
$confirm = Read-Host -AsSecureString 'Confirm the password'
if ((ConvertFrom-SecureString -SecureString $password -AsPlainText) -cne (ConvertFrom-SecureString -SecureString $confirm -AsPlainText)) {
    throw 'The passwords differ.'
}
if ((ConvertFrom-SecureString -SecureString $password -AsPlainText).Length -lt 16) { throw 'Use a password of at least 16 characters.' }

Write-Host "Creating the release signing certificate: $publisher ($Years years)"
$cert = New-SelfSignedCertificate -Type Custom -Subject $publisher -FriendlyName 'xRate release signing (GitHub)' `
    -KeyUsage DigitalSignature -KeyAlgorithm RSA -KeyLength 3072 -HashAlgorithm SHA256 `
    -KeyExportPolicy Exportable -CertStoreLocation 'Cert:\CurrentUser\My' -NotAfter (Get-Date).AddYears($Years) `
    -TextExtension @('2.5.29.37={text}1.3.6.1.5.5.7.3.3', '2.5.29.19={text}')
try {
    New-Item -ItemType Directory -Force -Path $OutDir | Out-Null
    Export-PfxCertificate -Cert $cert -FilePath $pfxPath -Password $password -CryptoAlgorithmOption AES256_SHA256 | Out-Null
    Export-Certificate -Cert $cert -FilePath $cerPath -Force | Out-Null
} finally {
    if (-not $KeepInStore) { Remove-Item -LiteralPath "Cert:\CurrentUser\My\$($cert.Thumbprint)" -DeleteKey -Force }
}

Write-Host ''
Write-Host "Certificate: $($cert.Subject), thumbprint $($cert.Thumbprint), valid until $($cert.NotAfter.ToString('yyyy-MM-dd'))"
Write-Host "  PFX (private key): $pfxPath"
Write-Host "  CER (public):      $cerPath"
Write-Host @"

Next steps (from the repository root, with the GitHub CLI logged in as the repository owner):

1. Create the protected environment "release" (Settings > Environments > New environment), with yourself as required
   reviewer and a deployment rule limited to the tags app-v* and ext-v*.

2. Store the PFX, base64-encoded, as the environment secret XRATE_SIGNING_PFX_BASE64:
     [Convert]::ToBase64String([IO.File]::ReadAllBytes('$pfxPath')) | gh secret set XRATE_SIGNING_PFX_BASE64 --env release

3. Store its password as the environment secret XRATE_SIGNING_PFX_PASSWORD (gh prompts for the value):
     gh secret set XRATE_SIGNING_PFX_PASSWORD --env release

4. Pin the certificate: add its thumbprint on its own line to tools/release/release-cert-thumbprints.txt and commit it
   (reviewed change). Build-GitHubRelease.ps1 refuses to sign with an unlisted certificate, and the Install-xRate.ps1
   of each release only trusts the listed thumbprints:
     $($cert.Thumbprint)

5. Keep the PFX and its password in a password manager, then delete $pfxPath from this disk.

The certificate expires on $($cert.NotAfter.ToString('yyyy-MM-dd')); signatures stay valid after that thanks to the
timestamp, but new releases need a new certificate (run this script again, replace both secrets and add the new
thumbprint to release-cert-thumbprints.txt, keeping the previous one while its releases are in use).
"@
