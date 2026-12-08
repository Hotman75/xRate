<#
.SYNOPSIS
  Builds the Microsoft Store packages: one unsigned .msixbundle (x64 + ARM64) per product, ready to upload to Partner Center.
.DESCRIPTION
  For each project and platform: dotnet build -c Release with GenerateAppxPackageOnBuild in StoreUpload mode, unsigned
  (the Store signs the package itself), same properties as Build-Msix.ps1 (trimmed self-contained app). The two .msix
  files are then bundled with makeappx into artifacts/store/<Project>/<IdentityName>_<Version>_x64_arm64.msixbundle.
  Never upload the test-signed packages of Build-Msix.ps1. The build and bundle steps live in lib\Bundle.ps1.
#>
[CmdletBinding()]
param(
    [ValidateSet('App', 'Ext', 'All')][string]$Project = 'All'
)
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'lib\Dotnet.ps1')
. (Join-Path $PSScriptRoot 'lib\TestCertificate.ps1')
. (Join-Path $PSScriptRoot 'lib\Bundle.ps1')

$dotnet = Get-DotnetPath
$root = Get-RepoRoot
$makeappx = Get-MakeAppxPath

$projects = if ($Project -eq 'All') { 'App', 'Ext' } else { , $Project }
$failed = $false
foreach ($pr in $projects) {
    $storeDir = Join-Path $root "artifacts\store\$pr"
    $bundle = New-ProductBundle -Project $pr -OutDir $storeDir -BuildMode StoreUpload -Dotnet $dotnet -MakeAppx $makeappx -Label 'Store build'
    if (-not $bundle) { $failed = $true; continue }
    $size = [math]::Round((Get-Item -LiteralPath $bundle).Length / 1MB, 1)
    Write-Host "Store bundle: $bundle ($size MB, unsigned)"
}
if ($failed) { exit 1 }
