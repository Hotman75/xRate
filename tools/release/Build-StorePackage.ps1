<#
.SYNOPSIS
  Builds the Microsoft Store packages: one unsigned .msixbundle (x64 + ARM64) per product, ready to upload to Partner Center.
.DESCRIPTION
  For each project and platform: dotnet build -c Release with GenerateAppxPackageOnBuild in StoreUpload mode, unsigned
  (the Store signs the package itself), same properties as Build-Msix.ps1 (trimmed self-contained app). The two .msix
  files are then bundled with makeappx into artifacts/store/<Project>/<IdentityName>_<Version>_x64_arm64.msixbundle.
  Never upload the test-signed packages of Build-Msix.ps1.
#>
[CmdletBinding()]
param(
    [ValidateSet('App', 'Ext', 'All')][string]$Project = 'All'
)
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'lib\Dotnet.ps1')
. (Join-Path $PSScriptRoot 'lib\TestCertificate.ps1')

$dotnet = Get-DotnetPath
$root = Get-RepoRoot
$makeappx = Join-Path (Split-Path -Parent (Get-SignToolPath)) 'makeappx.exe'
if (-not (Test-Path -LiteralPath $makeappx)) { throw "makeappx.exe not found next to signtool.exe ($makeappx)." }

$projects = if ($Project -eq 'All') { 'App', 'Ext' } else { , $Project }
$failed = $false
foreach ($pr in $projects) {
    $storeDir = Join-Path $root "artifacts\store\$pr"
    if (Test-Path -LiteralPath $storeDir) { Remove-Item -LiteralPath $storeDir -Recurse -Force }
    $contentDir = Join-Path $storeDir 'bundle-content'
    New-Item -ItemType Directory -Force -Path $contentDir | Out-Null

    $packages = @()
    foreach ($platform in 'x64', 'ARM64') {
        $t = Get-PublishTarget -Project $pr -Platform $platform
        $out = Join-Path $storeDir $platform
        New-Item -ItemType Directory -Force -Path $out | Out-Null
        $log = Join-Path $out 'build.log'
        Write-Host "=== $($t.Name): Store build"
        $pkgDir = ($out.TrimEnd('\') + '\')   # MSBuild output folder: the trailing backslash is required.
        $props = @('-c', 'Release', "-p:Platform=$platform", "-p:RuntimeIdentifier=$($t.Rid)",
            '-p:GenerateAppxPackageOnBuild=true', '-p:AppxPackageSigningEnabled=false', '-p:AppxBundle=Never',
            "-p:AppxPackageDir=$pkgDir", '-p:UapAppxPackageBuildMode=StoreUpload', '-p:PublishProfile=')
        if ($pr -eq 'App') { $props += '-p:SelfContained=true' }  # PublishTrimmed (Release) requires a self-contained deployment
        & $dotnet build $t.Csproj @props -nologo -v:m 2>&1 | Tee-Object -FilePath $log | Select-Object -Last 10
        if ($LASTEXITCODE -ne 0) { Write-Error "Build failed: $($t.Name) (log: $log)"; $failed = $true; continue }

        $msix = Get-ChildItem -LiteralPath $out -Recurse -Filter *.msix | Select-Object -First 1
        if (-not $msix) { Write-Error "No .msix produced for $($t.Name) (log: $log)"; $failed = $true; continue }
        Copy-Item -LiteralPath $msix.FullName -Destination $contentDir
        $packages += $msix
    }
    if ($packages.Count -ne 2) { $failed = $true; continue }

    # Bundle name from the first package: <IdentityName>_<Version>_<arch>.msix -> <IdentityName>_<Version>_x64_arm64.msixbundle
    $parts = $packages[0].BaseName -split '_'
    $bundle = Join-Path $storeDir ("{0}_{1}_x64_arm64.msixbundle" -f $parts[0], $parts[1])
    # Bundle version = package version (makeappx defaults to a date-based version, higher than any future release).
    & $makeappx bundle /o /bv $parts[1] /d $contentDir /p $bundle | Select-Object -Last 3
    if ($LASTEXITCODE -ne 0) { Write-Error "makeappx bundle failed: $bundle"; $failed = $true; continue }
    $size = [math]::Round((Get-Item -LiteralPath $bundle).Length / 1MB, 1)
    Write-Host "Store bundle: $bundle ($size MB, unsigned)"
}
if ($failed) { exit 1 }
