# xRate UI tests : statuts et rapports (report.md, report.json). A charger par dot-sourcing.

$script:UiOk = 'OK'
$script:UiKo = 'KO'
$script:UiSkip = 'IGNOR' + [char]0x00C9   # IGNORE accentue, sans dependre de l'encodage du fichier

function New-UiStepResult {
  param([int]$Index, [hashtable]$Step, [string]$Status, [string]$Detail, [double]$Seconds, [string]$Shot)
  [pscustomobject][ordered]@{
    Index = $Index; Do = [string]$Step.Do; Label = (Format-UiStepLabel $Step); Status = $Status
    Detail = $Detail; Seconds = [math]::Round($Seconds, 2); Shot = $Shot
  }
}

function Format-UiStepLabel([hashtable]$Step) {
  if ($Step.Note) { return [string]$Step.Note }
  $parts = @([string]$Step.Do)
  foreach ($k in 'Within', 'Id', 'Prop', 'Value', 'Keys', 'Combo', 'State', 'Name', 'Width', 'Height', 'Equals', 'NotEquals', 'Contains', 'Regex', 'Expected') {
    if ($Step.ContainsKey($k)) { $parts += "$k=$($Step[$k])" }
  }
  $parts -join ' '
}

function Get-UiScenarioStatus {
  # KO si une etape est KO ; IGNORE si le scenario entier l'est ; OK sinon (etapes IGNOREES comprises).
  param([string]$Precondition, [object[]]$Steps)
  if ($Precondition) { return $script:UiSkip }
  if (@($Steps | Where-Object { $_.Status -eq $script:UiKo }).Count) { return $script:UiKo }
  $script:UiOk
}

function Write-UiReport {
  # Ecrit report.json et report.md dans -OutDir ; renvoie les compteurs.
  param([Parameter(Mandatory)][string]$OutDir, [Parameter(Mandatory)][object[]]$Results, [System.Collections.IDictionary]$Meta)
  $count = @{ OK = 0; KO = 0; SKIP = 0 }
  foreach ($r in $Results) {
    if ($r.Status -eq $script:UiOk) { $count.OK++ } elseif ($r.Status -eq $script:UiKo) { $count.KO++ } else { $count.SKIP++ }
  }
  $json = [ordered]@{ meta = $Meta; summary = [ordered]@{ ok = $count.OK; ko = $count.KO; skipped = $count.SKIP }; results = $Results }
  $json | ConvertTo-Json -Depth 8 | Set-Content -LiteralPath (Join-Path $OutDir 'report.json') -Encoding utf8

  $md = New-Object System.Collections.Generic.List[string]
  $md.Add('# Tests d''interface xRate'); $md.Add('')
  foreach ($k in $Meta.Keys) { $md.Add("- $k : $($Meta[$k])") }
  $md.Add("- Bilan : $($count.OK) OK, $($count.KO) KO, $($count.SKIP) $script:UiSkip"); $md.Add('')
  $md.Add('| Passe | Scenario | Statut | Duree (s) | Detail |'); $md.Add('|---|---|---|---|---|')
  foreach ($r in $Results) {
    $detail = if ($r.Precondition) { $r.Precondition } elseif ($r.Status -eq $script:UiKo) {
      $f = @($r.Steps | Where-Object { $_.Status -eq $script:UiKo })[0]; if ($f) { "etape $($f.Index) ($($f.Label)) : $($f.Detail)" } else { $r.Error }
    } else { '' }
    $md.Add("| $($r.Pass) | $($r.Id) | $($r.Status) | $($r.Seconds) | $(ConvertTo-UiMdCell $detail) |")
  }
  foreach ($r in $Results) {
    $md.Add(''); $md.Add("## Passe $($r.Pass) - $($r.Id) : $($r.Title) ($($r.Status))"); $md.Add('')
    if ($r.Precondition) { $md.Add("Precondition non remplie : $($r.Precondition)"); continue }
    if ($r.Error) { $md.Add("Erreur : $(ConvertTo-UiMdCell $r.Error)"); $md.Add('') }
    $md.Add('| # | Etape | Statut | s | Detail |'); $md.Add('|---|---|---|---|---|')
    foreach ($s in $r.Steps) {
      $d = $s.Detail; if ($s.Shot) { $d = "$d ![capture]($($s.Shot))" }
      $md.Add("| $($s.Index) | $(ConvertTo-UiMdCell $s.Label) | $($s.Status) | $($s.Seconds) | $(ConvertTo-UiMdCell $d) |")
    }
  }
  $md | Set-Content -LiteralPath (Join-Path $OutDir 'report.md') -Encoding utf8
  $count
}

function ConvertTo-UiMdCell([string]$Text) {
  if (-not $Text) { return '' }
  ($Text -replace '\r?\n', ' ') -replace '\|', '\|'
}
