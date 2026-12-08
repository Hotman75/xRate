# Pinned release certificates: tools/release/release-cert-thumbprints.txt, checked before signing and copied into the
# Install-xRate.ps1 attached to a release. Dot-sourced by Build-GitHubRelease.ps1.

# Line of Install-xRate.ps1 replaced by the pinned thumbprints (inside the $TrustedThumbprints array).
$script:ReleaseThumbprintsMarker = '    # <release-cert-thumbprints>'

function Get-ReleaseThumbprintListPath {
    return (Join-Path (Split-Path -Parent $PSScriptRoot) 'release-cert-thumbprints.txt')
}

# Returns the pinned thumbprints (uppercase). Throws on a malformed line.
function Get-ReleaseCertificateThumbprints {
    param([string]$Path = (Get-ReleaseThumbprintListPath))
    if (-not (Test-Path -LiteralPath $Path)) { throw "Pinned certificate list not found: $Path" }
    $thumbprints = @()
    foreach ($line in Get-Content -LiteralPath $Path) {
        $value = $line.Trim()
        if (-not $value -or $value.StartsWith('#')) { continue }
        if ($value -notmatch '^[0-9A-Fa-f]{40}$') { throw "${Path}: '$value' is not a certificate thumbprint (40 hexadecimal characters)." }
        $thumbprints += $value.ToUpperInvariant()
    }
    return , @($thumbprints | Select-Object -Unique)
}

# Throws unless the thumbprint is in the pinned list.
function Assert-ListedReleaseCertificate {
    param(
        [Parameter(Mandatory)][string]$Thumbprint,
        [Parameter(Mandatory)][AllowEmptyCollection()][string[]]$Pinned
    )
    if ($Pinned -notcontains $Thumbprint.ToUpperInvariant()) {
        throw "Certificate $Thumbprint is not listed in $(Get-ReleaseThumbprintListPath): add it (see New-ReleaseCertificate.ps1) in a reviewed commit before signing a release with it."
    }
}

# Writes a copy of Install-xRate.ps1 with the pinned thumbprints in place of the marker line.
function Write-PinnedInstaller {
    param(
        [Parameter(Mandatory)][string]$Source,
        [Parameter(Mandatory)][string]$Destination,
        [Parameter(Mandatory)][string[]]$Thumbprints
    )
    $text = [System.IO.File]::ReadAllText($Source)
    $newline = if ($text.Contains("`r`n")) { "`r`n" } else { "`n" }
    $lines = $text -split '\r?\n'
    $hits = @($lines | Where-Object { $_ -ceq $script:ReleaseThumbprintsMarker }).Count
    if ($hits -ne 1) { throw "${Source}: expected the marker line '$($script:ReleaseThumbprintsMarker.Trim())' exactly once, found $hits." }
    $pinned = $Thumbprints | ForEach-Object { "    '$_'" }
    $out = foreach ($line in $lines) { if ($line -ceq $script:ReleaseThumbprintsMarker) { $pinned } else { $line } }
    # UTF-8 with BOM: Windows PowerShell 5.1 reads BOM-less scripts in the ANSI code page.
    [System.IO.File]::WriteAllText($Destination, ($out -join $newline), [System.Text.UTF8Encoding]::new($true))
}
