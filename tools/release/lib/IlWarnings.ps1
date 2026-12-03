# Avertissements du trimmer (ILLink) : extraction, normalisation, comparaison à il-baseline.txt.
# Dot-sourcé par Publish-Trimmed.ps1 ; utilisable seul (dot-sourcer puis appeler les fonctions).

# Forme normalisée : "<Projet>|IL2104: <message>" sans chemin ni suffixe [..csproj].
function ConvertTo-NormalizedIlWarning {
    param(
        [Parameter(Mandatory)][string]$Project,
        [Parameter(Mandatory)][AllowEmptyString()][string]$Line
    )
    if ($Line -notmatch '(IL\d{4}):\s*(.*)$') { return $null }
    $code = $Matches[1]
    $msg = $Matches[2]
    $msg = $msg -replace '\s*\[[^\]]*\.(csproj|proj|vcxproj)\]\s*$', ''
    $msg = $msg -replace '[A-Za-z]:\\[^\s''"\]\)]*', '<path>'
    $msg = ($msg -replace '\s+', ' ').Trim()
    return "$Project|${code}: $msg"
}

# Lignes de journal (console) ou fichier (.binlog / texte) -> avertissements normalisés, dédoublonnés, triés.
function Get-IlWarnings {
    param(
        [Parameter(Mandatory)][string]$Project,
        [string[]]$Lines,
        [string]$Path
    )
    if ($Path) {
        if ($Path -like '*.binlog') {
            # Un .binlog est un flux gzip ; les messages y sont en UTF-8 : on les repère par motif.
            $fs = [IO.File]::OpenRead($Path)
            try {
                $gz = New-Object IO.Compression.GZipStream($fs, [IO.Compression.CompressionMode]::Decompress)
                $ms = New-Object IO.MemoryStream
                $gz.CopyTo($ms)
            } finally { $fs.Dispose() }
            $text = [Text.Encoding]::UTF8.GetString($ms.ToArray())
            $Lines = [regex]::Matches($text, 'IL\d{4}:[^\x00-\x1f]+') | ForEach-Object { $_.Value }
        } else {
            $Lines = Get-Content -LiteralPath $Path
        }
    }
    $set = New-Object 'System.Collections.Generic.SortedSet[string]' ([StringComparer]::Ordinal)
    foreach ($l in $Lines) {
        $n = ConvertTo-NormalizedIlWarning -Project $Project -Line $l
        if ($n) { [void]$set.Add($n) }
    }
    return , @($set)
}

# Lit il-baseline.txt : une ligne par avertissement attendu "<Projet>|IL....: <message>", '#' = commentaire.
function Read-IlBaseline {
    param([Parameter(Mandatory)][string]$Path, [Parameter(Mandatory)][string]$Project)
    if (-not (Test-Path -LiteralPath $Path)) { throw "Baseline introuvable : $Path" }
    $items = Get-Content -LiteralPath $Path |
        Where-Object { $_.Trim() -and -not $_.TrimStart().StartsWith('#') } |
        ForEach-Object { $_.Trim() } |
        Where-Object { $_.StartsWith("$Project|") }
    return , @($items | Sort-Object -Unique -CaseSensitive)
}

# Compare : tout écart (avertissement nouveau OU attendu disparu) = échec. Retourne { Ok; Unexpected; Missing }.
function Compare-IlWarnings {
    param(
        [Parameter(Mandatory)][AllowEmptyCollection()][string[]]$Actual,
        [Parameter(Mandatory)][AllowEmptyCollection()][string[]]$Baseline
    )
    $unexpected = @($Actual | Where-Object { $Baseline -cnotcontains $_ })
    $missing = @($Baseline | Where-Object { $Actual -cnotcontains $_ })
    [pscustomobject]@{
        Ok         = ($unexpected.Count -eq 0 -and $missing.Count -eq 0)
        Unexpected = $unexpected
        Missing    = $missing
    }
}
