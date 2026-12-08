<#
.SYNOPSIS
  Renders the 80x60 flag PNGs of the app (src/xRate.App/Assets/Flags/*.png) from the flag-icons 4x3 SVGs.
.DESCRIPTION
  One PNG per SVG, same name, so every file has a known origin and license (flag-icons, MIT, see
  THIRD-PARTY-NOTICES.md). Rendering: one Edge headless screenshot of all the flags (transparent background), then
  cropped with System.Drawing. Existing PNGs are overwritten, none is deleted; a PNG without a matching SVG is an
  error. Windows only.
.PARAMETER Source
  Folder of the flag-icons npm package (contains flags/4x3), version given in THIRD-PARTY-NOTICES.md.
.EXAMPLE
  npm pack flag-icons@7.6.0; tar xzf flag-icons-7.6.0.tgz; pwsh tools/assets/Render-AppFlags.ps1 -Source package
#>
#Requires -Version 7
[CmdletBinding()]
param([Parameter(Mandatory)][string]$Source)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
. (Join-Path $PSScriptRoot 'lib\Edge.ps1')

$width = 80; $height = 60; $columns = 16
$flagsDir = (Resolve-Path (Join-Path $PSScriptRoot '..\..\src\xRate.App\Assets\Flags')).Path
$svgs = @(Get-ChildItem -LiteralPath (Resolve-Path (Join-Path $Source 'flags\4x3')).Path -Filter '*.svg' | Sort-Object Name)
$unknown = @(Get-ChildItem -LiteralPath $flagsDir -Filter '*.png' | Where-Object BaseName -notin $svgs.BaseName)
if ($unknown) { throw "No flag-icons SVG for: $($unknown.Name -join ', ')" }

$work = Join-Path ([IO.Path]::GetTempPath()) ('xrate-flags-' + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $work | Out-Null
try {
    $images = for ($n = 0; $n -lt $svgs.Count; $n++) {
        $x = ($n % $columns) * $width; $y = [math]::Floor($n / $columns) * $height
        "<img src=""$(([Uri]$svgs[$n].FullName).AbsoluteUri)"" style=""left:${x}px;top:${y}px"">"
    }
    $html = Join-Path $work 'flags.html'
    "<!doctype html><style>body{margin:0}img{position:absolute;width:${width}px;height:${height}px}</style>$($images -join '')" |
        Set-Content -LiteralPath $html -Encoding utf8
    $png = Join-Path $work 'flags.png'
    $sheetHeight = [math]::Ceiling($svgs.Count / $columns) * $height
    Invoke-EdgeScreenshot -Html $html -Out $png -Width ($columns * $width) -Height ($sheetHeight + 200) -Transparent

    $sheet = [System.Drawing.Bitmap]::FromFile($png)
    try {
        if ($sheet.Width -lt $columns * $width -or $sheet.Height -lt $sheetHeight) { throw "Screenshot too small: $($sheet.Width)x$($sheet.Height)." }
        for ($n = 0; $n -lt $svgs.Count; $n++) {
            $rect = [System.Drawing.Rectangle]::new(($n % $columns) * $width, [math]::Floor($n / $columns) * $height, $width, $height)
            $crop = $sheet.Clone($rect, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
            try {
                # Left part sampled: "np" does not fill its box.
                if ($crop.GetPixel(12, 45).A -eq 0) { throw "Empty flag: $($svgs[$n].Name)" }
                $crop.Save((Join-Path $flagsDir ($svgs[$n].BaseName + '.png')), [System.Drawing.Imaging.ImageFormat]::Png)
            }
            finally { $crop.Dispose() }
        }
    }
    finally { $sheet.Dispose() }
}
finally { Remove-Item -LiteralPath $work -Recurse -Force -ErrorAction SilentlyContinue }
"$($svgs.Count) flags written to $flagsDir"
