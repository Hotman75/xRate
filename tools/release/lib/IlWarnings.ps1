# Trimmer (ILLink) warnings: extraction, normalization, comparison with il-baseline.txt.
# Dot-sourced by Publish-Trimmed.ps1; can be used alone (dot-source, then call the functions).

# Normalized form: "<Project>|IL2104: <message>" without path or suffix [..csproj].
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

# Log lines (console) or file (.binlog / text) -> normalized warnings, de-duplicated, sorted.
function Get-IlWarnings {
    param(
        [Parameter(Mandatory)][string]$Project,
        [string[]]$Lines,
        [string]$Path
    )
    if ($Path) {
        if ($Path -like '*.binlog') {
            # A .binlog is a gzip stream; its messages are UTF-8: they are found by pattern.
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

# Reads il-baseline.txt: one line per expected warning "<Project>|IL....: <message>", "#" = comment.
function Read-IlBaseline {
    param([Parameter(Mandatory)][string]$Path, [Parameter(Mandatory)][string]$Project)
    if (-not (Test-Path -LiteralPath $Path)) { throw "Baseline not found: $Path" }
    $items = Get-Content -LiteralPath $Path |
        Where-Object { $_.Trim() -and -not $_.TrimStart().StartsWith('#') } |
        ForEach-Object { $_.Trim() } |
        Where-Object { $_.StartsWith("$Project|") }
    return , @($items | Sort-Object -Unique -CaseSensitive)
}

# Compares: any difference (new warning OR expected one gone) = failure. Returns { Ok; Unexpected; Missing }.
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
