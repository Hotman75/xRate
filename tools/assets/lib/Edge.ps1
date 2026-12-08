# Microsoft Edge headless screenshots. Dot-sourced by Render-ExtIcons.ps1.

function Get-EdgePath {
    $edge = @("${env:ProgramFiles(x86)}\Microsoft\Edge\Application\msedge.exe", "$env:ProgramFiles\Microsoft\Edge\Application\msedge.exe") |
        Where-Object { Test-Path -LiteralPath $_ } | Select-Object -First 1
    if (-not $edge) { throw 'msedge.exe not found.' }
    return $edge
}

<#
  Renders the local HTML file $Html into the PNG $Out (device scale 1, window $Width x $Height CSS px).
  -Transparent: transparent page background (the page must not paint one either).
  Edge headless sometimes renders a window slightly shorter than requested: callers keep a margin below the content
  and check the output size. A fresh profile is used for each run.
#>
function Invoke-EdgeScreenshot {
    param(
        [Parameter(Mandatory)][string]$Html,
        [Parameter(Mandatory)][string]$Out,
        [Parameter(Mandatory)][int]$Width,
        [Parameter(Mandatory)][int]$Height,
        [switch]$Transparent
    )
    $edge = Get-EdgePath
    if (Test-Path -LiteralPath $Out) { Remove-Item -LiteralPath $Out }
    $profileDir = Join-Path ([IO.Path]::GetTempPath()) ('xrate-icons-' + [guid]::NewGuid().ToString('N'))
    $edgeArgs = @('--headless=new', '--disable-gpu', '--hide-scrollbars', "--user-data-dir=$profileDir",
        '--force-device-scale-factor=1', "--window-size=$Width,$Height", '--virtual-time-budget=5000',
        '--allow-file-access-from-files', '--disable-extensions', "--screenshot=$Out")
    if ($Transparent) { $edgeArgs += '--default-background-color=00000000' }
    $edgeArgs += ([Uri]$Html).AbsoluteUri
    $p = Start-Process $edge -ArgumentList $edgeArgs -PassThru -WindowStyle Hidden
    try {
        if (-not $p.WaitForExit(120000)) { Stop-Process -Id $p.Id -Force; throw 'Edge: timed out.' }
    }
    finally {
        Remove-Item -LiteralPath $profileDir -Recurse -Force -ErrorAction SilentlyContinue
    }
    if (-not (Test-Path -LiteralPath $Out)) { throw "Edge produced no PNG for $Html." }
}
