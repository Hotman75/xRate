# xRate UI tests: statuses and reports (report.md, report.json). To be dot-sourced.

$script:UiOk = 'OK'
$script:UiFail = 'FAIL'
$script:UiSkip = 'SKIP'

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
  # FAIL if a step fails; SKIP if the whole scenario is skipped; OK otherwise (SKIPPED steps included).
  param([string]$Precondition, [object[]]$Steps)
  if ($Precondition) { return $script:UiSkip }
  if (@($Steps | Where-Object { $_.Status -eq $script:UiFail }).Count) { return $script:UiFail }
  $script:UiOk
}

function Write-UiReport {
  # Writes report.json and report.md in -OutDir; returns the counters.
  param([Parameter(Mandatory)][string]$OutDir, [Parameter(Mandatory)][object[]]$Results, [System.Collections.IDictionary]$Meta)
  $count = @{ OK = 0; FAIL = 0; SKIP = 0 }
  foreach ($r in $Results) {
    if ($r.Status -eq $script:UiOk) { $count.OK++ } elseif ($r.Status -eq $script:UiFail) { $count.FAIL++ } else { $count.SKIP++ }
  }
  $json = [ordered]@{ meta = $Meta; summary = [ordered]@{ ok = $count.OK; failed = $count.FAIL; skipped = $count.SKIP }; results = $Results }
  $json | ConvertTo-Json -Depth 8 | Set-Content -LiteralPath (Join-Path $OutDir 'report.json') -Encoding utf8

  $md = New-Object System.Collections.Generic.List[string]
  $md.Add('# xRate UI tests'); $md.Add('')
  foreach ($k in $Meta.Keys) { $md.Add("- ${k}: $($Meta[$k])") }
  $md.Add("- Summary: $($count.OK) OK, $($count.FAIL) FAIL, $($count.SKIP) $script:UiSkip"); $md.Add('')
  $md.Add('| Pass | Scenario | Status | Duration (s) | Detail |'); $md.Add('|---|---|---|---|---|')
  foreach ($r in $Results) {
    $detail = if ($r.Precondition) { $r.Precondition } elseif ($r.Status -eq $script:UiFail) {
      $f = @($r.Steps | Where-Object { $_.Status -eq $script:UiFail })[0]; if ($f) { "step $($f.Index) ($($f.Label)): $($f.Detail)" } else { $r.Error }
    } else { '' }
    $md.Add("| $($r.Pass) | $($r.Id) | $($r.Status) | $($r.Seconds) | $(ConvertTo-UiMdCell $detail) |")
  }
  foreach ($r in $Results) {
    $md.Add(''); $md.Add("## Pass $($r.Pass) - $($r.Id): $($r.Title) ($($r.Status))"); $md.Add('')
    if ($r.Precondition) { $md.Add("Precondition not met: $($r.Precondition)"); continue }
    if ($r.Error) { $md.Add("Error: $(ConvertTo-UiMdCell $r.Error)"); $md.Add('') }
    $md.Add('| # | Step | Status | s | Detail |'); $md.Add('|---|---|---|---|---|')
    foreach ($s in $r.Steps) {
      $d = $s.Detail; if ($s.Shot) { $d = "$d ![screenshot]($($s.Shot))" }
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
