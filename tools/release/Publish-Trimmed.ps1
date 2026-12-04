<#
.SYNOPSIS
  Trimmed (Release) publish of xRate: explicit properties, cold publish, IL guard.
.DESCRIPTION
  For each target (App/Ext x x64/ARM64): dotnet clean (same -c/Platform/RID; ILLink is incremental and
  no longer prints its warnings on the second pass), dotnet publish, comparison of the IL#### warnings with il-baseline.txt,
  then Test-PublishOutput.ps1. Exit code: 0 OK, 1 IL mismatch or output check failed (or build failed).
.PARAMETER OutDir
  Output folder. Default: artifacts/publish/<Project>-<Platform>. With several targets, used as the parent
  (subfolders <Project>-<Platform>).
#>
[CmdletBinding()]
param(
    [ValidateSet('App', 'Ext', 'All')][string]$Project = 'All',
    [ValidateSet('x64', 'ARM64', 'All')][string]$Platform = 'All',
    [string]$OutDir,
    [switch]$SkipOutputCheck
)
$ErrorActionPreference = 'Stop'
$env:DOTNET_CLI_UI_LANGUAGE = 'en'   # dotnet output in English (IL#### parsing), for the duration of the script
. (Join-Path $PSScriptRoot 'lib\Dotnet.ps1')
. (Join-Path $PSScriptRoot 'lib\IlWarnings.ps1')

$dotnet = Get-DotnetPath
$root = Get-RepoRoot
$baselinePath = Join-Path $PSScriptRoot 'il-baseline.txt'
$projects = if ($Project -eq 'All') { 'App', 'Ext' } else { , $Project }
$platforms = if ($Platform -eq 'All') { 'x64', 'ARM64' } else { , $Platform }
$targets = @(foreach ($pr in $projects) { foreach ($pl in $platforms) { Get-PublishTarget -Project $pr -Platform $pl } })
$multi = $targets.Count -gt 1

$summary = @()
$failed = $false
foreach ($t in $targets) {
    $out = if (-not $OutDir) { Join-Path $root "artifacts\publish\$($t.Name)" }
           elseif ($multi) { Join-Path $OutDir $t.Name }
           else { $OutDir }
    $out = [IO.Path]::GetFullPath($out)
    $logDir = Join-Path $root 'artifacts\publish\logs'
    New-Item -ItemType Directory -Force -Path $logDir | Out-Null
    $log = Join-Path $logDir "$($t.Name).log"

    # Same properties for clean and publish (otherwise clean targets the wrong folders).
    $props = @('-c', 'Release', "-p:Platform=$($t.Platform)", "-p:RuntimeIdentifier=$($t.Rid)",
        '-p:PublishProfile=', '-p:AppxPackageSigningEnabled=false')

    Write-Host "=== $($t.Name) ($($t.Rid)) -> $out"
    $sw = [Diagnostics.Stopwatch]::StartNew()

    # The output is emptied only under artifacts/; elsewhere the folder must be empty or missing.
    if (Test-Path -LiteralPath $out) {
        $artifacts = [IO.Path]::GetFullPath((Join-Path $root 'artifacts')) + '\'
        if ($out.StartsWith($artifacts, [StringComparison]::OrdinalIgnoreCase)) {
            Get-ChildItem -LiteralPath $out -Force | Remove-Item -Recurse -Force
        } elseif (Get-ChildItem -LiteralPath $out -Force | Select-Object -First 1) {
            throw "Output folder not empty outside artifacts/: $out"
        }
    }

    $cleanOutput = @(& $dotnet clean $t.Csproj @props -nologo -v:q 2>&1 | ForEach-Object { "$_" })
    $cleanCode = $LASTEXITCODE
    $cleanOutput | Set-Content -LiteralPath $log -Encoding utf8
    if ($cleanCode -ne 0) {
        Write-Host "dotnet clean failed ($($t.Name)), log: $log" -ForegroundColor Red
        $cleanOutput | Select-Object -Last 25 | ForEach-Object { Write-Host $_ }
        $failed = $true
        $summary += [pscustomobject]@{ Target = $t.Name; Seconds = [int]$sw.Elapsed.TotalSeconds; IL = 'clean failed'; Output = '-' }
        continue
    }

    $output = @(& $dotnet publish $t.Csproj @props -o $out -nologo 2>&1 | ForEach-Object { "$_" })
    $code = $LASTEXITCODE
    (@('--- dotnet clean ---') + $cleanOutput + @('--- dotnet publish ---') + $output) | Set-Content -LiteralPath $log -Encoding utf8
    $sw.Stop()
    if ($code -ne 0) {
        Write-Host "dotnet publish failed ($($t.Name)), log: $log" -ForegroundColor Red
        $output | Select-Object -Last 25 | ForEach-Object { Write-Host $_ }
        $failed = $true
        $summary += [pscustomobject]@{ Target = $t.Name; Seconds = [int]$sw.Elapsed.TotalSeconds; IL = 'build failed'; Output = '-' }
        continue
    }

    $actual = Get-IlWarnings -Project $t.Project -Lines $output
    $base = Read-IlBaseline -Path $baselinePath -Project $t.Project
    $cmp = Compare-IlWarnings -Actual $actual -Baseline $base
    $ilText = "$(@($actual).Count) IL (baseline $(@($base).Count))"
    if (-not $cmp.Ok) {
        $failed = $true
        $ilText = 'MISMATCH'
        foreach ($u in $cmp.Unexpected) { Write-Host "Unexpected IL: $u" -ForegroundColor Red }
        foreach ($m in $cmp.Missing) { Write-Host "Expected IL missing (stale baseline?): $m" -ForegroundColor Red }
    }

    $outText = 'skipped'
    if (-not $SkipOutputCheck) {
        & (Join-Path $PSScriptRoot 'Test-PublishOutput.ps1') -Path $out -Project $t.Project -Platform $t.Platform
        if ($LASTEXITCODE -ne 0) { $failed = $true; $outText = 'failed' } else { $outText = 'OK' }
    }
    $summary += [pscustomobject]@{ Target = $t.Name; Seconds = [int]$sw.Elapsed.TotalSeconds; IL = $ilText; Output = $outText }
}

$summary | Format-Table -AutoSize | Out-String | Write-Host
if ($failed) { exit 1 }
exit 0
