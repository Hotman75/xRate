# MSIX bundle (x64 + ARM64) of one product. Dot-sourced by Build-StorePackage.ps1 and Build-GitHubRelease.ps1.
# Requires lib\Dotnet.ps1 (Get-PublishTarget) and lib\TestCertificate.ps1 (Get-SignToolPath) to be dot-sourced first.

function Get-MakeAppxPath {
    $makeappx = Join-Path (Split-Path -Parent (Get-SignToolPath)) 'makeappx.exe'
    if (-not (Test-Path -LiteralPath $makeappx)) { throw "makeappx.exe not found next to signtool.exe ($makeappx)." }
    return $makeappx
}

<#
  Builds the x64 and ARM64 .msix packages of a product (dotnet build -c Release with GenerateAppxPackageOnBuild, unsigned,
  same properties as Build-Msix.ps1: trimmed self-contained app), then bundles them with makeappx into
  <OutDir>\<IdentityName>_<Version>_x64_arm64.msixbundle. OutDir is wiped first.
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
    if (Test-Path -LiteralPath $OutDir) { Remove-Item -LiteralPath $OutDir -Recurse -Force }
    $contentDir = Join-Path $OutDir 'bundle-content'
    New-Item -ItemType Directory -Force -Path $contentDir | Out-Null

    $failed = $false
    $packages = @()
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
        if ($LASTEXITCODE -ne 0) { Write-Error "Build failed: $($t.Name) (log: $log)"; $failed = $true; continue }

        $msix = Get-ChildItem -LiteralPath $out -Recurse -Filter *.msix | Select-Object -First 1
        if (-not $msix) { Write-Error "No .msix produced for $($t.Name) (log: $log)"; $failed = $true; continue }
        Copy-Item -LiteralPath $msix.FullName -Destination $contentDir
        if ($OnPackage -and -not (& $OnPackage (Join-Path $contentDir $msix.Name))) {
            Write-Error "Package step failed: $($msix.Name)"; $failed = $true; continue
        }
        $packages += $msix
    }
    if ($failed -or $packages.Count -ne 2) { return $null }

    # Bundle name from the first package: <IdentityName>_<Version>_<arch>.msix -> <IdentityName>_<Version>_x64_arm64.msixbundle
    $parts = $packages[0].BaseName -split '_'
    $bundle = Join-Path $OutDir ("{0}_{1}_x64_arm64.msixbundle" -f $parts[0], $parts[1])
    # Bundle version = package version (makeappx defaults to a date-based version, higher than any future release).
    & $MakeAppx bundle /o /bv $parts[1] /d $contentDir /p $bundle | Select-Object -Last 3 | Out-Host
    if ($LASTEXITCODE -ne 0) { Write-Error "makeappx bundle failed: $bundle"; return $null }
    return $bundle
}
