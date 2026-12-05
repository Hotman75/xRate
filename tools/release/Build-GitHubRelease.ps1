<#
.SYNOPSIS
  Builds the signed GitHub release assets of one product: .msixbundle (x64 + ARM64, sideload), .cer, Install-xRate.ps1
  and SHA256SUMS.
.DESCRIPTION
  1. Checks that the manifest and csproj versions match (X.Y.Z.0) and that the certificate subject is the manifest
     Publisher (same publisher as the Store, hence the same PackageFamilyName: the GitHub package replaces the Store one).
  2. Builds both platforms in SideloadOnly mode (lib\Bundle.ps1), signs each .msix, bundles them, signs the bundle.
     Every signature is SHA256 with an RFC 3161 timestamp, so it stays valid after the certificate expires.
  3. Writes artifacts/github/<Product>/release/:
       <AssetName>_<X.Y.Z>_x64_arm64.msixbundle, xRate-signing.cer, Install-xRate.ps1, SHA256SUMS.
  Certificate: either -CertificateThumbprint (certificate with its private key in Cert:\CurrentUser\My) or -PfxPath and
  -PfxPassword; the PFX is imported into Cert:\CurrentUser\My for the duration of the build (the password never appears
  on a command line), then removed with its key.
.EXAMPLE
  $pw = Read-Host -AsSecureString 'PFX password'
  pwsh tools/release/Build-GitHubRelease.ps1 -Product Ext -PfxPath D:\keys\xRate-signing.pfx -PfxPassword $pw
#>
[CmdletBinding(DefaultParameterSetName = 'Thumbprint')]
param(
    [Parameter(Mandatory)][ValidateSet('App', 'Ext')][string]$Product,
    [Parameter(Mandatory, ParameterSetName = 'Thumbprint')][string]$CertificateThumbprint,
    [Parameter(Mandatory, ParameterSetName = 'Pfx')][string]$PfxPath,
    [Parameter(Mandatory, ParameterSetName = 'Pfx')][securestring]$PfxPassword,
    [string]$TimestampUrl = 'http://timestamp.digicert.com',
    # Local tests only (offline): no timestamp. Never for a published release.
    [switch]$NoTimestamp
)
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'lib\Dotnet.ps1')
. (Join-Path $PSScriptRoot 'lib\TestCertificate.ps1')
. (Join-Path $PSScriptRoot 'lib\Bundle.ps1')
. (Join-Path $PSScriptRoot 'lib\ProductInfo.ps1')
. (Join-Path $PSScriptRoot 'lib\Signing.ps1')

$info = Get-ProductInfo -Project $Product
$version = Get-ProductReleaseVersion -Info $info
$tsUrl = if ($NoTimestamp) { $null } else { $TimestampUrl }
if ($NoTimestamp) { Write-Warning 'No timestamp: test build only, do not publish these files.' }

$dotnet = Get-DotnetPath
$makeappx = Get-MakeAppxPath
$productDir = Join-Path $info.RepoRoot "artifacts\github\$Product"
$buildDir = Join-Path $productDir 'build'
$releaseDir = Join-Path $productDir 'release'

$imported = $null
try {
    if ($PSCmdlet.ParameterSetName -eq 'Pfx') {
        $imported = Import-SigningPfx -PfxPath $PfxPath -Password $PfxPassword
        $cert = $imported
    } else {
        $cert = Get-Item -LiteralPath "Cert:\CurrentUser\My\$CertificateThumbprint" -ErrorAction SilentlyContinue
        if (-not $cert) { throw "Certificate $CertificateThumbprint not found in Cert:\CurrentUser\My." }
    }
    Assert-SigningCertificate -Certificate $cert -Publisher $info.Publisher
    $thumbprint = $cert.Thumbprint
    Write-Host "$($info.Title) $version, signed by $($cert.Subject) ($thumbprint, valid until $($cert.NotAfter.ToString('yyyy-MM-dd')))"

    # Called by New-ProductBundle on each .msix before bundling ($thumbprint and $tsUrl resolve from this script scope).
    $signPackage = { param($path) Invoke-CodeSign -Path $path -Thumbprint $thumbprint -TimestampUrl $tsUrl }
    $built = New-ProductBundle -Project $Product -OutDir $buildDir -BuildMode SideloadOnly -Dotnet $dotnet -MakeAppx $makeappx `
        -Label 'sideload build (GitHub release)' -OnPackage $signPackage
    if (-not $built) { exit 1 }

    if (Test-Path -LiteralPath $releaseDir) { Remove-Item -LiteralPath $releaseDir -Recurse -Force }
    New-Item -ItemType Directory -Force -Path $releaseDir | Out-Null
    $bundle = Join-Path $releaseDir ("{0}_{1}_x64_arm64.msixbundle" -f $info.AssetName, $version)
    Copy-Item -LiteralPath $built -Destination $bundle
    if (-not (Invoke-CodeSign -Path $bundle -Thumbprint $thumbprint -TimestampUrl $tsUrl)) { exit 1 }

    Write-Host 'Signatures:'
    $ok = $true
    foreach ($file in @(Get-ChildItem -LiteralPath (Join-Path $buildDir 'bundle-content') -Filter *.msix) + (Get-Item -LiteralPath $bundle)) {
        if (-not (Test-PackageSignature -Path $file.FullName -Thumbprint $thumbprint -RequireTimestamp:(-not $NoTimestamp))) { $ok = $false }
    }
    if (-not $ok) { exit 1 }

    # Public certificate only (DER): what Install-xRate.ps1 imports into LocalMachine\TrustedPeople.
    $cer = Join-Path $releaseDir 'xRate-signing.cer'
    [System.IO.File]::WriteAllBytes($cer, $cert.Export([System.Security.Cryptography.X509Certificates.X509ContentType]::Cert))
    Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'Install-xRate.ps1') -Destination $releaseDir

    # SHA256SUMS in the sha256sum format (lowercase hash, two spaces, file name; LF line endings).
    $sums = Get-ChildItem -LiteralPath $releaseDir -File | Sort-Object Name | ForEach-Object {
        '{0}  {1}' -f (Get-FileHash -LiteralPath $_.FullName -Algorithm SHA256).Hash.ToLowerInvariant(), $_.Name
    }
    [System.IO.File]::WriteAllText((Join-Path $releaseDir 'SHA256SUMS'), (($sums -join "`n") + "`n"), [System.Text.UTF8Encoding]::new($false))

    $size = [math]::Round((Get-Item -LiteralPath $bundle).Length / 1MB, 1)
    Write-Host "GitHub release assets ($size MB bundle): $releaseDir"
    Get-ChildItem -LiteralPath $releaseDir -File | ForEach-Object { Write-Host "  $($_.Name)" }
} finally {
    if ($imported) {
        Remove-ImportedSigningCertificate -Thumbprint $imported.Thumbprint
        $imported.Dispose()
    }
}
