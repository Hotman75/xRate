# MSIX bundle (x64 + ARM64) of one product. Dot-sourced by Build-StorePackage.ps1 and Build-GitHubRelease.ps1.
# Requires lib\Dotnet.ps1 (Get-PublishTarget) and lib\TestCertificate.ps1 (Get-SignToolPath) to be dot-sourced first.
# Failures are reported with Write-Error -ErrorAction Continue (callers run with $ErrorActionPreference = 'Stop'), so
# that the functions can go on (other platform) and return $null instead of throwing.

function Get-MakeAppxPath {
    $makeappx = Join-Path (Split-Path -Parent (Get-SignToolPath)) 'makeappx.exe'
    if (-not (Test-Path -LiteralPath $makeappx)) { throw "makeappx.exe not found next to signtool.exe ($makeappx)." }
    return $makeappx
}

<#
  Builds the x64 and ARM64 .msix packages of a product, then bundles them (Build-ProductPackages + New-PackageBundle)
  into <OutDir>\<IdentityName>_<Version>_x64_arm64.msixbundle. OutDir is wiped first.
  -OnPackage: optional script block called with the path of each .msix copied into the bundle content folder, before
  bundling (e.g. to sign it); it must return $true on success.
  Returns the bundle path, or $null when a step failed (the error has been reported).
#>
function New-ProductBundle {
    param(
        [Parameter(Mandatory)][ValidateSet('App', 'Ext')][string]$Project,
        [Parameter(Mandatory)][string]$OutDir,
        [Parameter(Mandatory)][ValidateSet('StoreUpload', 'SideloadOnly')][string]$BuildMode,
        [Parameter(Mandatory)][string]$Dotnet,
        [Parameter(Mandatory)][string]$MakeAppx,
        [string]$Label = 'Store build',
        [scriptblock]$OnPackage
    )
    $contentDir = Build-ProductPackages -Project $Project -OutDir $OutDir -BuildMode $BuildMode -Dotnet $Dotnet -Label $Label -OnPackage $OnPackage
    if (-not $contentDir) { return $null }
    return New-PackageBundle -ContentDir $contentDir -OutDir $OutDir -MakeAppx $MakeAppx
}

<#
  Builds the x64 and ARM64 .msix packages of a product (dotnet build -c Release with GenerateAppxPackageOnBuild, unsigned,
  same properties as Build-Msix.ps1: trimmed self-contained app) and copies them into <OutDir>\bundle-content.
  OutDir is wiped first. -OnPackage: same as New-ProductBundle.
  Returns the bundle content folder, or $null when a step failed (the error has been reported).
#>
function Build-ProductPackages {
    param(
        [Parameter(Mandatory)][ValidateSet('App', 'Ext')][string]$Project,
        [Parameter(Mandatory)][string]$OutDir,
        [Parameter(Mandatory)][ValidateSet('StoreUpload', 'SideloadOnly')][string]$BuildMode,
        [Parameter(Mandatory)][string]$Dotnet,
        [string]$Label = 'Store build',
        [scriptblock]$OnPackage
    )
    if (Test-Path -LiteralPath $OutDir) { Remove-Item -LiteralPath $OutDir -Recurse -Force }
    $contentDir = Join-Path $OutDir 'bundle-content'
    New-Item -ItemType Directory -Force -Path $contentDir | Out-Null

    $failed = $false
    $count = 0
    foreach ($platform in 'x64', 'ARM64') {
        $t = Get-PublishTarget -Project $Project -Platform $platform
        $out = Join-Path $OutDir $platform
        New-Item -ItemType Directory -Force -Path $out | Out-Null
        $log = Join-Path $out 'build.log'
        Write-Host "=== $($t.Name): $Label"
        $pkgDir = ($out.TrimEnd('\') + '\')   # MSBuild output folder: the trailing backslash is required.
        $props = @('-c', 'Release', "-p:Platform=$platform", "-p:RuntimeIdentifier=$($t.Rid)",
            '-p:GenerateAppxPackageOnBuild=true', '-p:AppxPackageSigningEnabled=false', '-p:AppxBundle=Never',
            "-p:AppxPackageDir=$pkgDir", "-p:UapAppxPackageBuildMode=$BuildMode", '-p:PublishProfile=')
        if ($Project -eq 'App') { $props += '-p:SelfContained=true' }  # PublishTrimmed (Release) requires a self-contained deployment
        & $Dotnet build $t.Csproj @props -nologo -v:m 2>&1 | Tee-Object -FilePath $log | Select-Object -Last 10 | Out-Host
        if ($LASTEXITCODE -ne 0) { Write-Error "Build failed: $($t.Name) (log: $log)" -ErrorAction Continue; $failed = $true; continue }

        $msix = Get-ChildItem -LiteralPath $out -Recurse -Filter *.msix | Select-Object -First 1
        if (-not $msix) { Write-Error "No .msix produced for $($t.Name) (log: $log)" -ErrorAction Continue; $failed = $true; continue }
        Copy-Item -LiteralPath $msix.FullName -Destination $contentDir
        if ($OnPackage -and -not (& $OnPackage (Join-Path $contentDir $msix.Name))) {
            Write-Error "Package step failed: $($msix.Name)" -ErrorAction Continue; $failed = $true; continue
        }
        $count++
    }
    if ($failed -or $count -ne 2) { return $null }
    return $contentDir
}

<#
  Bundles the two .msix packages (x64 + ARM64) of ContentDir with makeappx into
  <OutDir>\<IdentityName>_<Version>_x64_arm64.msixbundle (name taken from the packages).
  Returns the bundle path, or $null when a step failed (the error has been reported).
#>
function New-PackageBundle {
    param(
        [Parameter(Mandatory)][string]$ContentDir,
        [Parameter(Mandatory)][string]$OutDir,
        [Parameter(Mandatory)][string]$MakeAppx
    )
    $packages = @(Get-ChildItem -LiteralPath $ContentDir -Filter *.msix -File | Sort-Object Name)
    if ($packages.Count -ne 2) {
        Write-Error "Expected 2 .msix packages (x64 + ARM64) in $ContentDir, found $($packages.Count)." -ErrorAction Continue
        return $null
    }
    # Bundle name from the first package: <IdentityName>_<Version>_<arch>.msix -> <IdentityName>_<Version>_x64_arm64.msixbundle
    $parts = $packages[0].BaseName -split '_'
    New-Item -ItemType Directory -Force -Path $OutDir | Out-Null
    $bundle = Join-Path $OutDir ("{0}_{1}_x64_arm64.msixbundle" -f $parts[0], $parts[1])
    # Bundle version = package version (makeappx defaults to a date-based version, higher than any future release).
    & $MakeAppx bundle /o /bv $parts[1] /d $ContentDir /p $bundle | Select-Object -Last 3 | Out-Host
    if ($LASTEXITCODE -ne 0) { Write-Error "makeappx bundle failed: $bundle" -ErrorAction Continue; return $null }
    return $bundle
}
