<#
.SYNOPSIS
  Publication trimée (Release) de xRate : propriétés explicites, publication à froid, garde-fou IL.
.DESCRIPTION
  Pour chaque cible (App/Ext x x64/ARM64) : dotnet clean (mêmes -c/Platform/RID ; ILLink est incrémental et
  n'affiche plus ses avertissements au second passage), dotnet publish, comparaison des IL#### à il-baseline.txt,
  puis Test-PublishOutput.ps1. Code de sortie : 0 OK, 1 écart IL ou contrôle de sortie KO (ou build KO).
.PARAMETER OutDir
  Dossier de sortie. Défaut : artifacts/publish/<Projet>-<Plateforme>. Avec plusieurs cibles, sert de parent
  (sous-dossiers <Projet>-<Plateforme>).
#>
[CmdletBinding()]
param(
    [ValidateSet('App', 'Ext', 'All')][string]$Project = 'All',
    [ValidateSet('x64', 'ARM64', 'All')][string]$Platform = 'All',
    [string]$OutDir,
    [switch]$SkipOutputCheck
)
$ErrorActionPreference = 'Stop'
$env:DOTNET_CLI_UI_LANGUAGE = 'en'   # sorties dotnet en anglais (analyse des IL####), pour la durée du script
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

    # Propriétés identiques pour clean et publish (sinon le clean ne vise pas les bons dossiers).
    $props = @('-c', 'Release', "-p:Platform=$($t.Platform)", "-p:RuntimeIdentifier=$($t.Rid)",
        '-p:PublishProfile=', '-p:AppxPackageSigningEnabled=false')

    Write-Host "=== $($t.Name) ($($t.Rid)) -> $out"
    $sw = [Diagnostics.Stopwatch]::StartNew()

    # On ne vide la sortie que sous artifacts/ ; ailleurs on exige un dossier vide ou absent.
    if (Test-Path -LiteralPath $out) {
        $artifacts = [IO.Path]::GetFullPath((Join-Path $root 'artifacts')) + '\'
        if ($out.StartsWith($artifacts, [StringComparison]::OrdinalIgnoreCase)) {
            Get-ChildItem -LiteralPath $out -Force | Remove-Item -Recurse -Force
        } elseif (Get-ChildItem -LiteralPath $out -Force | Select-Object -First 1) {
            throw "Dossier de sortie non vide hors artifacts/ : $out"
        }
    }

    $cleanOutput = @(& $dotnet clean $t.Csproj @props -nologo -v:q 2>&1 | ForEach-Object { "$_" })
    $cleanCode = $LASTEXITCODE
    $cleanOutput | Set-Content -LiteralPath $log -Encoding utf8
    if ($cleanCode -ne 0) {
        Write-Host "dotnet clean KO ($($t.Name)), journal : $log" -ForegroundColor Red
        $cleanOutput | Select-Object -Last 25 | ForEach-Object { Write-Host $_ }
        $failed = $true
        $summary += [pscustomobject]@{ Cible = $t.Name; Secondes = [int]$sw.Elapsed.TotalSeconds; IL = 'clean KO'; Sortie = '-' }
        continue
    }

    $output = @(& $dotnet publish $t.Csproj @props -o $out -nologo 2>&1 | ForEach-Object { "$_" })
    $code = $LASTEXITCODE
    (@('--- dotnet clean ---') + $cleanOutput + @('--- dotnet publish ---') + $output) | Set-Content -LiteralPath $log -Encoding utf8
    $sw.Stop()
    if ($code -ne 0) {
        Write-Host "dotnet publish KO ($($t.Name)), journal : $log" -ForegroundColor Red
        $output | Select-Object -Last 25 | ForEach-Object { Write-Host $_ }
        $failed = $true
        $summary += [pscustomobject]@{ Cible = $t.Name; Secondes = [int]$sw.Elapsed.TotalSeconds; IL = 'build KO'; Sortie = '-' }
        continue
    }

    $actual = Get-IlWarnings -Project $t.Project -Lines $output
    $base = Read-IlBaseline -Path $baselinePath -Project $t.Project
    $cmp = Compare-IlWarnings -Actual $actual -Baseline $base
    $ilText = "$(@($actual).Count) IL (baseline $(@($base).Count))"
    if (-not $cmp.Ok) {
        $failed = $true
        $ilText = 'ECART'
        foreach ($u in $cmp.Unexpected) { Write-Host "IL inattendu : $u" -ForegroundColor Red }
        foreach ($m in $cmp.Missing) { Write-Host "IL attendu absent (baseline périmée ?) : $m" -ForegroundColor Red }
    }

    $outText = 'ignoré'
    if (-not $SkipOutputCheck) {
        & (Join-Path $PSScriptRoot 'Test-PublishOutput.ps1') -Path $out -Project $t.Project -Platform $t.Platform
        if ($LASTEXITCODE -ne 0) { $failed = $true; $outText = 'KO' } else { $outText = 'OK' }
    }
    $summary += [pscustomobject]@{ Cible = $t.Name; Secondes = [int]$sw.Elapsed.TotalSeconds; IL = $ilText; Sortie = $outText }
}

$summary | Format-Table -AutoSize | Out-String | Write-Host
if ($failed) { exit 1 }
exit 0
