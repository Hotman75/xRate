# Identity and version of a product (App, Ext), read from its Package.appxmanifest and csproj.
# Dot-sourced by Build-GitHubRelease.ps1, Test-ReleaseTag.ps1 and New-ReleaseCertificate.ps1. Requires lib\Dotnet.ps1.

# Friendly base names of the GitHub release assets (the identity names are opaque Store identifiers).
$script:XRateReleaseAssetNames = @{ App = 'xRate'; Ext = 'xRate-CommandPaletteExtension' }
$script:XRateReleaseTitles = @{ App = 'xRate'; Ext = 'xRate: Currency Converter for Command Palette' }

function Get-ProductInfo {
    param([Parameter(Mandatory)][ValidateSet('App', 'Ext')][string]$Project)
    $root = Get-RepoRoot
    $csproj = (Get-PublishTarget -Project $Project -Platform x64).Csproj
    $manifestPath = Join-Path (Split-Path -Parent $csproj) 'Package.appxmanifest'
    $manifest = [xml](Get-Content -LiteralPath $manifestPath -Raw)
    $identity = $manifest.Package.Identity

    # SDK-style csproj: no XML namespace. Every AppxPackageVersion element must carry the same value.
    $csprojXml = [xml](Get-Content -LiteralPath $csproj -Raw)
    $csprojVersions = @($csprojXml.SelectNodes('//AppxPackageVersion') | ForEach-Object { $_.InnerText.Trim() } | Select-Object -Unique)
    $csprojVersion = if ($csprojVersions.Count -eq 1) { $csprojVersions[0] } else { $null }

    [pscustomobject]@{
        Project         = $Project
        Csproj          = $csproj
        ManifestPath    = $manifestPath
        IdentityName    = $identity.Name
        Publisher       = $identity.Publisher
        ManifestVersion = $identity.Version
        CsprojVersion   = $csprojVersion
        CsprojVersions  = $csprojVersions
        AssetName       = $script:XRateReleaseAssetNames[$Project]
        Title           = $script:XRateReleaseTitles[$Project]
        RepoRoot        = $root
    }
}

# Release version X.Y.Z of a product: manifest version and csproj version must both be X.Y.Z.0 (the Store requires
# revision 0). Throws with an explicit message otherwise.
function Get-ProductReleaseVersion {
    param([Parameter(Mandatory)][pscustomobject]$Info)
    if ($Info.CsprojVersions.Count -ne 1) {
        throw "$($Info.Csproj): expected exactly one AppxPackageVersion value, found: $($Info.CsprojVersions -join ', ')"
    }
    if ($Info.ManifestVersion -ne $Info.CsprojVersion) {
        throw "$($Info.Project): manifest version $($Info.ManifestVersion) differs from csproj AppxPackageVersion $($Info.CsprojVersion)."
    }
    if ($Info.ManifestVersion -notmatch '^(\d+)\.(\d+)\.(\d+)\.0$') {
        throw "$($Info.Project): version $($Info.ManifestVersion) must have the form X.Y.Z.0."
    }
    return '{0}.{1}.{2}' -f $Matches[1], $Matches[2], $Matches[3]
}

# Single Publisher shared by both manifests (subject of the signing certificate).
function Get-SharedPublisher {
    $publishers = @('App', 'Ext' | ForEach-Object { (Get-ProductInfo -Project $_).Publisher } | Select-Object -Unique)
    if ($publishers.Count -ne 1) { throw "Publisher differs between manifests: $($publishers -join ' | ')" }
    return $publishers[0]
}
