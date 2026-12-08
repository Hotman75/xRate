<#
.SYNOPSIS
  Checks that a release tag matches the product version: app-vX.Y.Z (xRate.App) or ext-vX.Y.Z (xRateExt).
.DESCRIPTION
  The tag version X.Y.Z must equal the Identity Version of the product manifest and its csproj AppxPackageVersion,
  both X.Y.Z.0. Exit code 0 when everything matches, 1 otherwise. When GITHUB_OUTPUT is set (GitHub Actions), writes
  product=App|Ext, version=X.Y.Z and title=<release title> to it.
.EXAMPLE
  pwsh tools/release/Test-ReleaseTag.ps1 -Tag app-v2.0.1
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$Tag
)
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'lib\Dotnet.ps1')
. (Join-Path $PSScriptRoot 'lib\ProductInfo.ps1')

if ($Tag -notmatch '^(app|ext)-v(\d+\.\d+\.\d+)$') {
    Write-Host "::error::Tag '$Tag' does not match app-vX.Y.Z or ext-vX.Y.Z."
    exit 1
}
$product = if ($Matches[1] -eq 'app') { 'App' } else { 'Ext' }
$tagVersion = $Matches[2]

$info = Get-ProductInfo -Project $product
try {
    $version = Get-ProductReleaseVersion -Info $info
} catch {
    Write-Host "::error::$($_.Exception.Message)"
    exit 1
}
if ($version -ne $tagVersion) {
    Write-Host "::error::Tag '$Tag' (version $tagVersion) does not match the $product version $version (manifest and csproj: $($info.ManifestVersion))."
    exit 1
}
Write-Host "Tag $Tag matches $product $version (manifest and csproj: $($info.ManifestVersion))."
if ($env:GITHUB_OUTPUT) {
    "product=$product", "version=$version", "title=$($info.Title) $version" | Out-File -FilePath $env:GITHUB_OUTPUT -Append -Encoding utf8
}
exit 0
