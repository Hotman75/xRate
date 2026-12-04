# xRate data folder and file hashes. Dot-sourced by the tools/upgrade scripts (read-only here).

$script:XRatePackageNames = 'OthmanAMOR.55979B0A02F44', 'OthmanAMOR.xRate-CommandPaletteExtension'
$script:XRateProcessNames = 'xRate.App', 'xRateExt'

# Like PathHelper.Initialize: GetPublisherCacheFolder("xrate") = %LOCALAPPDATA%\Publishers\<publisherId>\xrate,
# fallback %LOCALAPPDATA%\xrate. The publisherId comes from the installed package (Get-AppxPackage), not from the manifest identity:
# the Store package and the test package do not share the same one. Several candidate folders = ambiguous: pass -DataDir.
function Resolve-XRateDataDir {
    param([string]$DataDir)
    if ($DataDir) { return [IO.Path]::GetFullPath($DataDir) }

    $publishers = Join-Path $env:LOCALAPPDATA 'Publishers'
    $candidates = New-Object System.Collections.Generic.List[string]
    try {
        foreach ($pkg in @(Get-AppxPackage -Name $script:XRatePackageNames[0] -ErrorAction Stop)) {
            $p = Join-Path (Join-Path $publishers $pkg.PublisherId) 'xrate'
            if ((Test-Path -LiteralPath $p) -and -not $candidates.Contains($p)) { $candidates.Add($p) }
        }
    } catch { }
    if ($candidates.Count -eq 0 -and (Test-Path -LiteralPath $publishers)) {
        # Package missing (uninstalled): existing xrate folders under Publishers.
        foreach ($d in Get-ChildItem -LiteralPath $publishers -Directory -ErrorAction SilentlyContinue) {
            $p = Join-Path $d.FullName 'xrate'
            if (Test-Path -LiteralPath $p) { $candidates.Add($p) }
        }
    }
    if ($candidates.Count -gt 1) {
        throw "Several possible xRate data folders:`n  $($candidates -join "`n  ")`nSpecify -DataDir."
    }
    if ($candidates.Count -eq 1) { return $candidates[0] }
    return (Join-Path $env:LOCALAPPDATA 'xrate')
}

function Get-XRateRunningProcess {
    param([string[]]$Name = $script:XRateProcessNames)
    return @(Get-Process -Name $Name -ErrorAction SilentlyContinue)
}

# Recursive list { Path (relative) ; Size ; Sha256 }; read-only, read/write sharing allowed.
function Get-DirectoryManifest {
    param([Parameter(Mandatory)][string]$Dir, [string[]]$ExcludeNames = @())
    $root = (Resolve-Path -LiteralPath $Dir).Path.TrimEnd('\')
    $items = foreach ($f in Get-ChildItem -LiteralPath $root -Recurse -File -Force) {
        if ($ExcludeNames -contains $f.Name -and $f.DirectoryName -eq $root) { continue }
        $hash = $null
        try {
            $fs = [IO.File]::Open($f.FullName, 'Open', 'Read', 'ReadWrite,Delete')
            try { $hash = [BitConverter]::ToString([Security.Cryptography.SHA256]::Create().ComputeHash($fs)).Replace('-', '') }
            finally { $fs.Dispose() }
        } catch { $hash = 'UNREADABLE' }
        [pscustomobject]@{ Path = $f.FullName.Substring($root.Length + 1); Size = $f.Length; Sha256 = $hash }
    }
    return @($items | Sort-Object Path)
}

# Relative path of a manifest in Windows format ('/' -> '\'): a manifest edited or produced elsewhere stays comparable
# to the paths of Get-DirectoryManifest (otherwise a restored file would be seen as "absent from the backup" and deleted).
function ConvertTo-ManifestPath {
    param([Parameter(Mandatory)][AllowEmptyString()][string]$Path)
    return ($Path -replace '/', '\')
}

# "Path|Sha256" lines of a manifest (normalized paths), always an array (possibly empty).
function ConvertTo-ManifestLines {
    param([AllowNull()][AllowEmptyCollection()][object[]]$Files)
    return @(@($Files) | Where-Object { $null -ne $_ } | ForEach-Object { "$(ConvertTo-ManifestPath $_.Path)|$($_.Sha256)" })
}

# Compare-Object robust to empty or null lists (Compare-Object rejects $null, and an empty array passed through the
# pipeline becomes $null). Returns the differences (InputObject, SideIndicator); none if both are empty.
function Compare-ManifestLines {
    param([AllowNull()][AllowEmptyCollection()][string[]]$Reference, [AllowNull()][AllowEmptyCollection()][string[]]$Difference)
    $ref = @(@($Reference) | Where-Object { $null -ne $_ })
    $dif = @(@($Difference) | Where-Object { $null -ne $_ })
    if ($ref.Count -eq 0 -and $dif.Count -eq 0) { return @() }
    if ($ref.Count -eq 0) { return @($dif | ForEach-Object { [pscustomobject]@{ InputObject = $_; SideIndicator = '=>' } }) }
    if ($dif.Count -eq 0) { return @($ref | ForEach-Object { [pscustomobject]@{ InputObject = $_; SideIndicator = '<=' } }) }
    return @(Compare-Object -ReferenceObject $ref -DifferenceObject $dif)
}
