<#
.SYNOPSIS
  Makes the MSIX package images pass the WACK "App resources" checks: size under 200 KB and base files with the declared dimensions.
.DESCRIPTION
  1. Oversized images: every PNG matching -Include whose size exceeds -MaxBytes is re-encoded as a palette PNG
     (median-cut quantization, alpha kept through tRNS) with the exact same pixel size.
     The settings get harsher (light blur of the texture noise, then fewer colors) until the file is small enough. Files already under the
     limit are never touched, so the script can be run again at any time.
  2. -FixBaseSizes: the unscaled base files (SmallTile.png, Square150x150Logo.png, WideTile.png, LargeTile.png,
     SplashScreen.png, ...) must have the size declared by the manifest. A base file with another size is replaced by
     its "scale-100" variant when that one has the expected size, otherwise resized from the largest scaled variant.
  Default folders: src/xRate.App/Assets and src/xRateExt/Assets. Supports -WhatIf. Windows only (System.Drawing).
.PARAMETER Path
  Asset folders to process. Default: the App and Ext Assets folders of the repository.
.PARAMETER MaxBytes
  Size limit. Default 200000 (WACK rejects images of 204800 bytes and more).
.PARAMETER Include
  File name patterns checked for the size limit. Default: logos and tiles (the splash screens are not checked by WACK).
.EXAMPLE
  pwsh tools/release/Optimize-PackageImages.ps1 -FixBaseSizes
#>
#Requires -Version 7
[CmdletBinding(SupportsShouldProcess)]
param(
    [string[]]$Path,
    [int]$MaxBytes = 200000,
    [string[]]$Include = @('Square150x150Logo*.png', 'Wide310x150Logo*.png', 'WideTile*.png', 'LargeTile*.png', 'SmallTile*.png', 'StoreLogo*.png'),
    [switch]$FixBaseSizes
)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
$root = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
if (-not $Path) { $Path = @((Join-Path $root 'src\xRate.App\Assets'), (Join-Path $root 'src\xRateExt\Assets')) }
if (-not ('XrPngQuantizer' -as [type])) {
    # System.Drawing.Common forwards to the private GDI+ assemblies shipped next to it: reference them by path.
    $gdiDir = Split-Path ([System.Drawing.Bitmap].Assembly.Location)
    $refs = @('System.Drawing.Primitives', 'System.Collections', 'System.Linq', 'System.IO.Compression', 'System.Memory', 'System.Runtime.InteropServices') +
        @('System.Drawing.Common.dll', 'System.Private.Windows.Core.dll', 'System.Private.Windows.GdiPlus.dll' | ForEach-Object { Join-Path $gdiDir $_ } | Where-Object { Test-Path -LiteralPath $_ })
    Add-Type -TypeDefinition (Get-Content -LiteralPath (Join-Path $PSScriptRoot 'lib\PngQuantizer.cs') -Raw) -ReferencedAssemblies $refs
}

# Sizes declared by the manifests for the unscaled base files (width, height).
$baseSizes = @{
    'SmallTile.png'          = @(71, 71)
    'Square150x150Logo.png'  = @(150, 150)
    'Wide310x150Logo.png'    = @(310, 150)
    'WideTile.png'           = @(310, 150)
    'LargeTile.png'          = @(310, 310)
    'SplashScreen.png'       = @(620, 300)
}

function Get-ImageSize([string]$File) {
    $img = [System.Drawing.Image]::FromFile($File)
    try { [pscustomobject]@{ Width = $img.Width; Height = $img.Height } } finally { $img.Dispose() }
}

function Save-Resized([string]$Source, [string]$Target, [int]$Width, [int]$Height) {
    $src = [System.Drawing.Image]::FromFile($Source)
    try {
        $bmp = New-Object System.Drawing.Bitmap $Width, $Height, ([System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
        try {
            $g = [System.Drawing.Graphics]::FromImage($bmp)
            try {
                $g.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
                $g.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality
                $g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::HighQuality
                $g.Clear([System.Drawing.Color]::Transparent)
                $g.DrawImage($src, 0, 0, $Width, $Height)
            } finally { $g.Dispose() }
            $tmp = "$Target.tmp"
            $bmp.Save($tmp, [System.Drawing.Imaging.ImageFormat]::Png)
        } finally { $bmp.Dispose() }
    } finally { $src.Dispose() }
    Move-Item -LiteralPath $tmp -Destination $Target -Force
}

$report = New-Object System.Collections.Generic.List[object]

foreach ($dir in $Path) {
    if (-not (Test-Path -LiteralPath $dir)) { throw "Folder not found: $dir" }
    $dir = (Resolve-Path -LiteralPath $dir).Path

    if ($FixBaseSizes) {
        foreach ($name in $baseSizes.Keys) {
            $base = Join-Path $dir $name
            if (-not (Test-Path -LiteralPath $base)) { continue }
            $want = $baseSizes[$name]
            $have = Get-ImageSize $base
            if ($have.Width -eq $want[0] -and $have.Height -eq $want[1]) { continue }
            $stem = [IO.Path]::GetFileNameWithoutExtension($name)
            $scale100 = Join-Path $dir "$stem.scale-100.png"
            $action = "$name $($have.Width)x$($have.Height) -> $($want[0])x$($want[1])"
            if (-not $PSCmdlet.ShouldProcess($base, "Fix base size ($action)")) { continue }
            $s100 = if (Test-Path -LiteralPath $scale100) { Get-ImageSize $scale100 } else { $null }
            if ($s100 -and $s100.Width -eq $want[0] -and $s100.Height -eq $want[1]) {
                Copy-Item -LiteralPath $scale100 -Destination $base -Force
            } else {
                $largest = Get-ChildItem -LiteralPath $dir -Filter "$stem.scale-*.png" | Sort-Object Length -Descending | Select-Object -First 1
                if (-not $largest) { throw "No scaled variant to resize $name from." }
                Save-Resized -Source $largest.FullName -Target $base -Width $want[0] -Height $want[1]
            }
            Write-Host "Base size fixed: $action"
            $report.Add([pscustomobject]@{ File = $name; Folder = Split-Path $dir -Parent | Split-Path -Leaf; Action = 'resized'; Before = "$($have.Width)x$($have.Height)"; After = "$($want[0])x$($want[1])" })
        }
    }

    $files = @($Include | ForEach-Object { Get-ChildItem -LiteralPath $dir -Filter $_ -File } | Sort-Object FullName -Unique | Where-Object { $_.Length -ge $MaxBytes })
    foreach ($f in $files) {
        if (-not $PSCmdlet.ShouldProcess($f.FullName, "Re-encode as palette PNG under $MaxBytes bytes")) { continue }
        $before = $f.Length
        $size = Get-ImageSize $f.FullName
        $bytes = $null; $used = ''
        # Gentlest settings first: no smoothing, then a growing blur of the texture noise, then fewer colors.
        # No dithering: error diffusion adds noise that makes palette PNGs several times larger.
        foreach ($try in @(0, 256), @(0.8, 256), @(1.2, 256), @(1.6, 256), @(2.0, 256), @(2.5, 256), @(3.0, 256), @(3.0, 192), @(3.5, 128)) {
            $bytes = [XrPngQuantizer]::Encode($f.FullName, [int]$try[1], [single]0, [single]$try[0])
            $used = "$($try[1]) colors, smoothing $($try[0])"
            if ($bytes.Length -lt $MaxBytes) { break }
        }
        if ($bytes.Length -ge $MaxBytes) { Write-Warning "$($f.Name): still $($bytes.Length) bytes ($used), left unchanged."; continue }
        $tmpFile = "$($f.FullName).tmp"
        [IO.File]::WriteAllBytes($tmpFile, $bytes)
        $after = Get-ImageSize $tmpFile
        if ((Get-Item -LiteralPath $tmpFile).Length -ge $MaxBytes) { Remove-Item -LiteralPath $tmpFile; throw "$($f.Name): written file still too large." }
        if ($after.Width -ne $size.Width -or $after.Height -ne $size.Height) { Remove-Item -LiteralPath $tmpFile; throw "$($f.Name): pixel size changed." }
        Move-Item -LiteralPath $tmpFile -Destination $f.FullName -Force
        Write-Host ("{0}: {1} -> {2} bytes ({3}, {4}x{5})" -f $f.Name, $before, $bytes.Length, $used, $size.Width, $size.Height)
        $report.Add([pscustomobject]@{ File = $f.Name; Folder = Split-Path $dir -Parent | Split-Path -Leaf; Action = $used; Before = "$before B"; After = "$($bytes.Length) B" })
    }
}

if ($report.Count -eq 0) { Write-Host 'Nothing to do.' } else { $report | Format-Table -AutoSize | Out-String | Write-Host }
