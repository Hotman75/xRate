# Résolution de dotnet.exe et des projets publiables. Dot-sourcé par Publish-Trimmed.ps1.

function Get-DotnetPath {
    $candidate = Join-Path $env:ProgramFiles 'dotnet\dotnet.exe'
    if (Test-Path -LiteralPath $candidate) { return $candidate }
    $cmd = Get-Command dotnet -ErrorAction SilentlyContinue
    if ($cmd) { return $cmd.Source }
    throw 'dotnet.exe introuvable (ni dans Program Files, ni dans le PATH).'
}

function Get-RepoRoot {
    # tools/release/lib -> racine du dépôt
    return (Resolve-Path (Join-Path $PSScriptRoot '..\..\..')).Path
}

# Table des cibles : projet, csproj, RID.
function Get-PublishTarget {
    param(
        [Parameter(Mandatory)][ValidateSet('App', 'Ext')][string]$Project,
        [Parameter(Mandatory)][ValidateSet('x64', 'ARM64')][string]$Platform
    )
    $root = Get-RepoRoot
    $csproj = switch ($Project) {
        'App' { Join-Path $root 'src\xRate.App\xRate.App.csproj' }
        'Ext' { Join-Path $root 'src\xRateExt\xRateExt.csproj' }
    }
    $rid = if ($Platform -eq 'x64') { 'win-x64' } else { 'win-arm64' }
    [pscustomobject]@{ Project = $Project; Platform = $Platform; Csproj = $csproj; Rid = $rid; Name = "$Project-$Platform" }
}
