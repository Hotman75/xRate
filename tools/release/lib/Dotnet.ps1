# Resolution of dotnet.exe and of the publishable projects. Dot-sourced by Publish-Trimmed.ps1.

function Get-DotnetPath {
    $candidate = Join-Path $env:ProgramFiles 'dotnet\dotnet.exe'
    if (Test-Path -LiteralPath $candidate) { return $candidate }
    $cmd = Get-Command dotnet -ErrorAction SilentlyContinue
    if ($cmd) { return $cmd.Source }
    throw 'dotnet.exe not found (neither in Program Files nor in PATH).'
}

function Get-RepoRoot {
    # tools/release/lib -> repository root
    return (Resolve-Path (Join-Path $PSScriptRoot '..\..\..')).Path
}

# Target table: project, csproj, RID.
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
