<#
.SYNOPSIS
  Builds the Release MSIX packages (App, Ext) signed with a test certificate, for WACK. No elevation needed.
.DESCRIPTION
  1. Self-signed certificate (created if missing) in Cert:\CurrentUser\My, subject = Publisher of the manifests;
     .cer exported to artifacts/wack/xRate-test.cer.
  2. dotnet build -c Release with GenerateAppxPackageOnBuild, MSBuild signing disabled (the csproj files are not modified).
  3. signtool sign /fd SHA256 on each .msix ; checked with Get-AuthenticodeSignature.
  Output: artifacts/msix/<Project>-<Platform>/*.msix. Since the certificate is not trusted, the signature
  will show "UnknownError" (NotTrusted) until it is in TrustedPeople (done by Run-Wack.ps1).
  Uses the Release configuration only.
#>
[CmdletBinding()]
param(
    [ValidateSet('App', 'Ext', 'All')][string]$Project = 'All',
    [ValidateSet('x64', 'ARM64')][string]$Platform = 'x64'
)
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'lib\Dotnet.ps1')
. (Join-Path $PSScriptRoot 'lib\TestCertificate.ps1')

$dotnet = Get-DotnetPath
$root = Get-RepoRoot
$wackDir = Join-Path $root 'artifacts\wack'
$cerPath = Join-Path $wackDir 'xRate-test.cer'

$publishers = @(@('src\xRate.App', 'src\xRateExt') | ForEach-Object { Get-ManifestPublisher (Join-Path $root "$_\Package.appxmanifest") } | Select-Object -Unique)
if ($publishers.Count -ne 1) { throw "Publisher differs between manifests: $($publishers -join ' | ')" }
$cert = Get-OrNewTestCertificate -Subject $publishers[0] -CerPath $cerPath
Write-Host "Certificate: $($cert.Thumbprint) ($($cert.Subject)) -> $cerPath"
$signtool = Get-SignToolPath

$projects = if ($Project -eq 'All') { 'App', 'Ext' } else { , $Project }
$failed = $false
foreach ($pr in $projects) {
    $t = Get-PublishTarget -Project $pr -Platform $Platform
    $out = Join-Path $root "artifacts\msix\$($t.Name)"
    if (Test-Path -LiteralPath $out) { Remove-Item -LiteralPath $out -Recurse -Force }
    New-Item -ItemType Directory -Force -Path $out | Out-Null
    $log = Join-Path $out 'build.log'
    Write-Host "=== $($t.Name): build + package"
    # MSBuild output folder: the trailing backslash is required.
    $pkgDir = ($out.TrimEnd('\') + '\')
    $props = @('-c', 'Release', "-p:Platform=$Platform", "-p:RuntimeIdentifier=$($t.Rid)",
        '-p:GenerateAppxPackageOnBuild=true', '-p:AppxPackageSigningEnabled=false', '-p:AppxBundle=Never',
        "-p:AppxPackageDir=$pkgDir", '-p:UapAppxPackageBuildMode=SideloadOnly', '-p:PublishProfile=')
    if ($pr -eq 'App') { $props += '-p:SelfContained=true' }  # PublishTrimmed (Release) requires a self-contained deployment
    & $dotnet build $t.Csproj @props -nologo -v:m 2>&1 | Tee-Object -FilePath $log | Select-Object -Last 15
    if ($LASTEXITCODE -ne 0) { Write-Error "Build failed: $($t.Name) (log: $log)"; $failed = $true; continue }

    $msix = Get-ChildItem -LiteralPath $out -Recurse -Include *.msix, *.msixbundle | Select-Object -First 1
    if (-not $msix) { Write-Error "No .msix produced for $($t.Name) (log: $log)"; $failed = $true; continue }

    & $signtool sign /fd SHA256 /sha1 $cert.Thumbprint /s My $msix.FullName
    if ($LASTEXITCODE -ne 0) { Write-Error "signtool sign failed: $($msix.FullName)"; $failed = $true; continue }

    $sig = Get-AuthenticodeSignature -LiteralPath $msix.FullName
    Write-Host ("MSIX: {0}`n  signer: {1}`n  status: {2} (expected untrusted: UnknownError/NotTrusted until the .cer is in TrustedPeople)" -f
        $msix.FullName, $sig.SignerCertificate.Subject, $sig.Status)
    if ($sig.SignerCertificate.Thumbprint -ne $cert.Thumbprint) { Write-Error "Unexpected signature on $($msix.Name)"; $failed = $true }
}
if ($failed) { exit 1 }
