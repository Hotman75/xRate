# Dossier de données d'xRate et empreintes. Dot-sourcé par les scripts de tools/upgrade (lecture seule ici).

$script:XRatePackageNames = 'OthmanAMOR.55979B0A02F44', 'OthmanAMOR.xRate-CommandPaletteExtension'
$script:XRateProcessNames = 'xRate.App', 'xRateExt'

# Comme PathHelper.Initialize : GetPublisherCacheFolder("xrate") = %LOCALAPPDATA%\Publishers\<publisherId>\xrate,
# repli %LOCALAPPDATA%\xrate. Le publisherId vient du paquet installé (Get-AppxPackage), pas de l'identité du manifeste :
# paquet Store et paquet de test n'ont pas le même. Plusieurs dossiers candidats = ambigu : passer -DataDir.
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
        # Paquet absent (désinstallé) : dossiers xrate existants sous Publishers\.
        foreach ($d in Get-ChildItem -LiteralPath $publishers -Directory -ErrorAction SilentlyContinue) {
            $p = Join-Path $d.FullName 'xrate'
            if (Test-Path -LiteralPath $p) { $candidates.Add($p) }
        }
    }
    if ($candidates.Count -gt 1) {
        throw "Plusieurs dossiers de données xRate possibles :`n  $($candidates -join "`n  ")`nPrécisez -DataDir."
    }
    if ($candidates.Count -eq 1) { return $candidates[0] }
    return (Join-Path $env:LOCALAPPDATA 'xrate')
}

function Get-XRateRunningProcess {
    param([string[]]$Name = $script:XRateProcessNames)
    return @(Get-Process -Name $Name -ErrorAction SilentlyContinue)
}

# Liste récursive { Path (relatif) ; Size ; Sha256 } ; lecture seule, partage lecture/écriture autorisé.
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
        } catch { $hash = 'ILLISIBLE' }
        [pscustomobject]@{ Path = $f.FullName.Substring($root.Length + 1); Size = $f.Length; Sha256 = $hash }
    }
    return @($items | Sort-Object Path)
}

# Chemin relatif d'un manifeste au format Windows ('/' -> '\') : un manifeste édité ou produit ailleurs reste comparable
# aux chemins de Get-DirectoryManifest (sinon un fichier restauré serait vu comme « absent de la sauvegarde » et supprimé).
function ConvertTo-ManifestPath {
    param([Parameter(Mandatory)][AllowEmptyString()][string]$Path)
    return ($Path -replace '/', '\')
}

# Lignes « Path|Sha256 » d'un manifeste (chemins normalisés), toujours un tableau (vide compris).
function ConvertTo-ManifestLines {
    param([AllowNull()][AllowEmptyCollection()][object[]]$Files)
    return @(@($Files) | Where-Object { $null -ne $_ } | ForEach-Object { "$(ConvertTo-ManifestPath $_.Path)|$($_.Sha256)" })
}

# Compare-Object robuste aux listes vides ou nulles (Compare-Object refuse $null, et un tableau vide passé par le
# pipeline devient $null). Renvoie les écarts (InputObject, SideIndicator) ; aucun écart si les deux sont vides.
function Compare-ManifestLines {
    param([AllowNull()][AllowEmptyCollection()][string[]]$Reference, [AllowNull()][AllowEmptyCollection()][string[]]$Difference)
    $ref = @(@($Reference) | Where-Object { $null -ne $_ })
    $dif = @(@($Difference) | Where-Object { $null -ne $_ })
    if ($ref.Count -eq 0 -and $dif.Count -eq 0) { return @() }
    if ($ref.Count -eq 0) { return @($dif | ForEach-Object { [pscustomobject]@{ InputObject = $_; SideIndicator = '=>' } }) }
    if ($dif.Count -eq 0) { return @($ref | ForEach-Object { [pscustomobject]@{ InputObject = $_; SideIndicator = '<=' } }) }
    return @(Compare-Object -ReferenceObject $ref -DifferenceObject $dif)
}
