<#
.SYNOPSIS
  Renders the round currency icons of the Command Palette extension (src/xRateExt/Assets/Round and Assets/Tokens).
.DESCRIPTION
  The list comes from the xRate.Core tables (tools/assets/IconCatalog.cs, run as a .NET file-based app):
  - Round/<flag>.png: one per distinct flag of the currency flag table, drawn from the app's flag-icons 1x1 SVG
    (src/xRate.App/Assets/Flags/svg, MIT, see THIRD-PARTY-NOTICES.md) clipped to a disc;
  - Tokens/<code>.png: one per catalog code without a flag (metals, cryptos...), same look as the app's tokens
    (FlagTokenTable: metal gradients, BTC/ETH colors, 3-letter label on slate blue for the other cryptos).
  Every icon is a <Size> px disc with a thin, semi-transparent neutral ring inset in its edge, readable on light and
  dark themes (white flags such as JPY on a light background). Rendering: one Edge headless screenshot of all the
  icons (transparent background), then cropped with System.Drawing. Both folders are emptied first, so codes removed
  from the tables disappear. Windows only.
.PARAMETER Size
  Icon size in pixels. Default 128.
.PARAMETER RingWidth
  Ring width in pixels at <Size>. Default 4 (1 px at 32 px, like the app's FlagRingBrush).
.PARAMETER RingColor
  CSS color of the ring. Default rgba(128,128,128,0.45): visible on white flags and on dark backgrounds.
.PARAMETER Preview
  Optional PNG path: also writes a preview board (a selection of icons on a light and a dark panel).
.PARAMETER PreviewCodes
  Currency codes shown on the preview board.
.PARAMETER NoRender
  Only writes the preview board from the icons already rendered.
.EXAMPLE
  pwsh tools/assets/Render-ExtIcons.ps1
.EXAMPLE
  pwsh tools/assets/Render-ExtIcons.ps1 -Preview artifacts/icons-preview.png
#>
#Requires -Version 7
[CmdletBinding()]
param(
    [int]$Size = 128,
    [double]$RingWidth = 4,
    [string]$RingColor = 'rgba(128,128,128,0.45)',
    [string]$Preview,
    [string[]]$PreviewCodes = @('USD', 'EUR', 'JPY', 'GBP', 'CHF', 'CAD', 'AUD', 'CNY', 'INR', 'BRL', 'KRW', 'MXN',
        'SEK', 'TRY', 'ZAR', 'SAR', 'ILS', 'PLN', 'UAH', 'XOF', 'IDR', 'SGD', 'NPR', 'BHD',
        'XAU', 'XAG', 'XPT', 'XPD', 'BTC', 'ETH', 'USDT', 'SOL'),
    [switch]$NoRender
)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
. (Join-Path $PSScriptRoot '..\release\lib\Dotnet.ps1')
. (Join-Path $PSScriptRoot 'lib\Edge.ps1')
. (Join-Path $PSScriptRoot 'lib\IconSheet.ps1')

$root = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
$flagsDir = Join-Path $root 'src\xRate.App\Assets\Flags\svg'
$assetsDir = Join-Path $root 'src\xRateExt\Assets'
$roundDir = Join-Path $assetsDir 'Round'
$tokensDir = Join-Path $assetsDir 'Tokens'

function Get-IconCatalog {
    $dotnet = Get-DotnetPath
    # The tool writes UTF-8 (labels such as "₿", "Ξ"): decode its output as such.
    $previousEncoding = [Console]::OutputEncoding
    [Console]::OutputEncoding = [System.Text.UTF8Encoding]::new($false)
    try { $lines = & $dotnet run --file (Join-Path $PSScriptRoot 'IconCatalog.cs') 2>&1 }
    finally { [Console]::OutputEncoding = $previousEncoding }
    if ($LASTEXITCODE -ne 0) { $lines | Write-Host; throw 'IconCatalog.cs failed.' }
    $inv = [Globalization.CultureInfo]::InvariantCulture
    $gradient = $null
    $items = [System.Collections.Generic.List[object]]::new()
    foreach ($line in $lines) {
        $f = "$line" -split "`t"
        switch ($f[0]) {
            'gradient' {
                $gradient = [pscustomobject]@{ CenterX = [double]::Parse($f[1], $inv); CenterY = [double]::Parse($f[2], $inv)
                    Radius = [double]::Parse($f[3], $inv); MidOffset = [double]::Parse($f[4], $inv) }
            }
            'round' { $items.Add([pscustomobject]@{ Kind = 'round'; Name = $f[1]; Flag = $f[1]; Codes = @($f[2] -split ',') }) }
            'token' {
                $items.Add([pscustomobject]@{ Kind = 'token'; Name = $f[1].ToLowerInvariant(); Code = $f[1]; Label = $f[3]
                    Fill = $f[4]; Highlight = $f[5]; Shade = $f[6]; LabelColor = $f[7]; Gradient = ($f[8] -eq '1')
                    LabelScale = [double]::Parse($f[9], $inv) })
            }
        }
    }
    if (-not $gradient -or $items.Count -eq 0) { throw 'IconCatalog.cs returned no icon.' }
    [pscustomobject]@{ Gradient = $gradient; Items = $items.ToArray() }
}

function Save-Crop([System.Drawing.Bitmap]$Sheet, [int]$X, [int]$Y, [string]$Target) {
    $rect = [System.Drawing.Rectangle]::new($X, $Y, $Size, $Size)
    $crop = $Sheet.Clone($rect, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    try {
        # Transparent corner and opaque center: the page background was not painted and the icon is there. The center
        # is sampled on a small area: a flag seam (diagonal of "pg") is anti-aliased against transparency.
        $corner = $crop.GetPixel(0, 0)
        $c = [int]($Size / 2); $opaque = 0
        foreach ($dx in -4, 0, 4) { foreach ($dy in -4, 0, 4) { if ($crop.GetPixel($c + $dx, $c + $dy).A -eq 255) { $opaque++ } } }
        if ($corner.A -ne 0 -or $opaque -lt 5) { throw "Unexpected pixels in $Target (corner alpha $($corner.A), $opaque/9 opaque center samples)." }
        $crop.Save($Target, [System.Drawing.Imaging.ImageFormat]::Png)
    }
    finally { $crop.Dispose() }
}

function Invoke-Render {
    $catalog = Get-IconCatalog
    $items = $catalog.Items
    $missing = $items | Where-Object { $_.Kind -eq 'round' -and -not (Test-Path -LiteralPath (Join-Path $flagsDir ($_.Flag + '.svg'))) }
    if ($missing) { throw "Missing flag SVG: $(($missing | ForEach-Object Flag) -join ', ')." }

    $work = Join-Path ([IO.Path]::GetTempPath()) ('xrate-ext-icons-' + [guid]::NewGuid().ToString('N'))
    New-Item -ItemType Directory -Force -Path $work | Out-Null
    try {
        $columns = 12
        $html = Join-Path $work 'sheet.html'
        $png = Join-Path $work 'sheet.png'
        $height = Write-IconSheetHtml -Items $items -FlagsDir $flagsDir -Out $html -Gradient $catalog.Gradient `
            -Columns $columns -Size $Size -RingWidth $RingWidth -RingColor $RingColor
        $width = $columns * $Size
        # Margin below the content: Edge headless may render a window shorter than requested.
        Invoke-EdgeScreenshot -Html $html -Out $png -Width $width -Height ($height + 200) -Transparent

        foreach ($dir in $roundDir, $tokensDir) {
            New-Item -ItemType Directory -Force -Path $dir | Out-Null
            Get-ChildItem -LiteralPath $dir -Filter '*.png' | Remove-Item
        }
        $sheet = [System.Drawing.Bitmap]::FromFile($png)
        try {
            if ($sheet.Width -lt $width -or $sheet.Height -lt $height) { throw "Sheet $($sheet.Width)x$($sheet.Height), expected at least ${width}x$height." }
            for ($n = 0; $n -lt $items.Count; $n++) {
                $item = $items[$n]
                $dir = if ($item.Kind -eq 'round') { $roundDir } else { $tokensDir }
                Save-Crop $sheet (($n % $columns) * $Size) ([math]::Floor($n / $columns) * $Size) (Join-Path $dir ($item.Name + '.png'))
            }
        }
        finally { $sheet.Dispose() }
    }
    finally { Remove-Item -LiteralPath $work -Recurse -Force -ErrorAction SilentlyContinue }

    foreach ($dir in $roundDir, $tokensDir) {
        $files = Get-ChildItem -LiteralPath $dir -Filter '*.png'
        '{0}: {1} files, {2:N0} bytes' -f $dir, $files.Count, ($files | Measure-Object Length -Sum).Sum
    }
}

function Invoke-Preview {
    $catalog = Get-IconCatalog
    $byCode = @{}
    foreach ($item in $catalog.Items) {
        if ($item.Kind -eq 'token') { $byCode[$item.Code] = Join-Path $tokensDir ($item.Name + '.png') }
        else { foreach ($c in $item.Codes) { $byCode[$c] = Join-Path $roundDir ($item.Name + '.png') } }
    }
    $entries = foreach ($code in $PreviewCodes) {
        $c = $code.ToUpperInvariant()
        $file = $byCode[$c]
        if (-not $file -or -not (Test-Path -LiteralPath $file)) { Write-Warning "No icon for $c."; continue }
        [pscustomobject]@{ Code = $c; File = $file }
    }
    $out = [IO.Path]::GetFullPath($Preview)
    New-Item -ItemType Directory -Force -Path (Split-Path -Parent $out) | Out-Null
    $work = Join-Path ([IO.Path]::GetTempPath()) ('xrate-ext-preview-' + [guid]::NewGuid().ToString('N'))
    New-Item -ItemType Directory -Force -Path $work | Out-Null
    try {
        $html = Join-Path $work 'preview.html'
        $size = Write-PreviewHtml -Entries $entries -Out $html
        $raw = Join-Path $work 'preview.png'
        Invoke-EdgeScreenshot -Html $html -Out $raw -Width $size.Width -Height ($size.Height + 200)
        $img = [System.Drawing.Bitmap]::FromFile($raw)
        try {
            $board = $img.Clone([System.Drawing.Rectangle]::new(0, 0, $size.Width, [math]::Min($size.Height, $img.Height)), $img.PixelFormat)
            try { $board.Save($out, [System.Drawing.Imaging.ImageFormat]::Png) } finally { $board.Dispose() }
        }
        finally { $img.Dispose() }
    }
    finally { Remove-Item -LiteralPath $work -Recurse -Force -ErrorAction SilentlyContinue }
    "Preview: $out"
}

if (-not $NoRender) { Invoke-Render }
if ($Preview) { Invoke-Preview }
