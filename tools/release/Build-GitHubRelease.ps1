<#
.SYNOPSIS
  Builds the signed GitHub release assets of one product: .msixbundle (x64 + ARM64, sideload), .cer, Install-xRate.ps1
  and SHA256SUMS.
.DESCRIPTION
  1. Checks that the manifest and csproj versions match (X.Y.Z.0).
  2. Build stage: builds both platforms in SideloadOnly mode (lib\Bundle.ps1), unsigned, into
     artifacts/github/<Product>/build/bundle-content/. No certificate is loaded during the build.
  3. Sign stage: loads the certificate, checks that its subject is the manifest Publisher (same publisher as the Store,
     hence the same PackageFamilyName: the GitHub package replaces the Store one) and that its thumbprint is pinned in
     release-cert-thumbprints.txt, signs each .msix, bundles them, signs the bundle.
     Every signature is SHA256 with an RFC 3161 timestamp, so it stays valid after the certificate expires.
  4. Writes artifacts/github/<Product>/release/:
       <AssetName>_<X.Y.Z>_x64_arm64.msixbundle, xRate-signing.cer, Install-xRate.ps1 (with the pinned thumbprints),
       SHA256SUMS.
  By default both stages run. -BuildOnly runs the build stage only (no certificate needed); -SignOnly runs the sign
  stage only, on the packages already in bundle-content (the release workflow runs them in two separate jobs, so the
  signing secrets are never present while the build runs third-party code).
  Certificate: either -CertificateThumbprint (certificate with its private key in Cert:\CurrentUser\My) or -PfxPath and
  -PfxPassword; the PFX is imported into Cert:\CurrentUser\My after the build, for the signing only (the password never
  appears on a command line), then removed with its key.
.EXAMPLE
  $pw = Read-Host -AsSecureString 'PFX password'
  pwsh tools/release/Build-GitHubRelease.ps1 -Product Ext -PfxPath D:\keys\xRate-signing.pfx -PfxPassword $pw
.EXAMPLE
  pwsh tools/release/Build-GitHubRelease.ps1 -Product App -BuildOnly
  pwsh tools/release/Build-GitHubRelease.ps1 -Product App -SignOnly -CertificateThumbprint <thumbprint>
#>
[CmdletBinding(DefaultParameterSetName = 'Thumbprint')]
param(
    [Parameter(Mandatory)][ValidateSet('App', 'Ext')][string]$Product,
    [Parameter(Mandatory, ParameterSetName = 'Thumbprint')][string]$CertificateThumbprint,
    [Parameter(Mandatory, ParameterSetName = 'Pfx')][string]$PfxPath,
    [Parameter(Mandatory, ParameterSetName = 'Pfx')][securestring]$PfxPassword,
    # Build stage only: unsigned packages in artifacts/github/<Product>/build/bundle-content.
    [Parameter(Mandatory, ParameterSetName = 'BuildOnly')][switch]$BuildOnly,
    # Sign stage only: signs and bundles the packages already in artifacts/github/<Product>/build/bundle-content.
    [Parameter(ParameterSetName = 'Thumbprint')][Parameter(ParameterSetName = 'Pfx')][switch]$SignOnly,
    [string]$TimestampUrl = 'http://timestamp.digicert.com',
    # Local tests only (offline): no timestamp, and a certificate missing from release-cert-thumbprints.txt is accepted
    # (with a warning). Never for a published release.
    [switch]$NoTimestamp
)
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'lib\Dotnet.ps1')
. (Join-Path $PSScriptRoot 'lib\TestCertificate.ps1')
. (Join-Path $PSScriptRoot 'lib\Bundle.ps1')
. (Join-Path $PSScriptRoot 'lib\ProductInfo.ps1')
. (Join-Path $PSScriptRoot 'lib\Signing.ps1')
. (Join-Path $PSScriptRoot 'lib\ReleaseCertificates.ps1')

$info = Get-ProductInfo -Project $Product
$version = Get-ProductReleaseVersion -Info $info
$tsUrl = if ($NoTimestamp) { $null } else { $TimestampUrl }
if ($NoTimestamp -and -not $BuildOnly) { Write-Warning 'No timestamp: test build only, do not publish these files.' }

$productDir = Join-Path $info.RepoRoot "artifacts\github\$Product"
$buildDir = Join-Path $productDir 'build'
$contentDir = Join-Path $buildDir 'bundle-content'
$releaseDir = Join-Path $productDir 'release'

# Build stage: no certificate, no secret.
if (-not $SignOnly) {
    $built = Build-ProductPackages -Project $Product -OutDir $buildDir -BuildMode SideloadOnly -Dotnet (Get-DotnetPath) `
        -Label 'sideload build (GitHub release)'
    if (-not $built) { exit 1 }
    if ($BuildOnly) {
        Write-Host "$($info.Title) $version, unsigned packages: $contentDir"
        Get-ChildItem -LiteralPath $contentDir -Filter *.msix -File | ForEach-Object { Write-Host "  $($_.Name)" }
        exit 0
    }
}

# Sign stage.
$packages = @(Get-ChildItem -LiteralPath $contentDir -Filter *.msix -File -ErrorAction SilentlyContinue)
if ($packages.Count -ne 2) { throw "Expected 2 unsigned .msix packages (x64 + ARM64) in $contentDir, found $($packages.Count): run the build stage first." }
$pinned = Get-ReleaseCertificateThumbprints
$makeappx = Get-MakeAppxPath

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
    $installerThumbprints = $pinned
    if ($NoTimestamp -and $pinned -notcontains $thumbprint) {
        Write-Warning "Certificate $thumbprint is not pinned in release-cert-thumbprints.txt: accepted for this test build only."
        $installerThumbprints = @($pinned) + $thumbprint
    } else {
        Assert-ListedReleaseCertificate -Thumbprint $thumbprint -Pinned $pinned
    }
    Write-Host "$($info.Title) $version, signed by $($cert.Subject) ($thumbprint, valid until $($cert.NotAfter.ToString('yyyy-MM-dd')))"

    # Each .msix is signed before it goes into the bundle, then the bundle itself is signed.
    foreach ($package in $packages) {
        if (-not (Invoke-CodeSign -Path $package.FullName -Thumbprint $thumbprint -TimestampUrl $tsUrl)) { exit 1 }
    }
    $built = New-PackageBundle -ContentDir $contentDir -OutDir $buildDir -MakeAppx $makeappx
    if (-not $built) { exit 1 }

    if (Test-Path -LiteralPath $releaseDir) { Remove-Item -LiteralPath $releaseDir -Recurse -Force }
    New-Item -ItemType Directory -Force -Path $releaseDir | Out-Null
    $bundle = Join-Path $releaseDir ("{0}_{1}_x64_arm64.msixbundle" -f $info.AssetName, $version)
    Copy-Item -LiteralPath $built -Destination $bundle
    if (-not (Invoke-CodeSign -Path $bundle -Thumbprint $thumbprint -TimestampUrl $tsUrl)) { exit 1 }

    Write-Host 'Signatures:'
    $ok = $true
    foreach ($file in @(Get-ChildItem -LiteralPath $contentDir -Filter *.msix) + (Get-Item -LiteralPath $bundle)) {
        if (-not (Test-PackageSignature -Path $file.FullName -Thumbprint $thumbprint -RequireTimestamp:(-not $NoTimestamp))) { $ok = $false }
    }
    if (-not $ok) { exit 1 }

    # Public certificate only (DER): what Install-xRate.ps1 imports into LocalMachine\TrustedPeople.
    $cer = Join-Path $releaseDir 'xRate-signing.cer'
    [System.IO.File]::WriteAllBytes($cer, $cert.Export([System.Security.Cryptography.X509Certificates.X509ContentType]::Cert))
    # Installer with the pinned thumbprints (from the repository list, not from the certificate used here).
    Write-PinnedInstaller -Source (Join-Path $PSScriptRoot 'Install-xRate.ps1') -Destination (Join-Path $releaseDir 'Install-xRate.ps1') `
        -Thumbprints $installerThumbprints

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
