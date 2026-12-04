# xRate UI tests : assertions a attente active (sondage jusqu'au succes ou au delai max). Chaque fonction leve une
# exception au message explicite en cas d'echec (statut KO). A charger apres Read.ps1 et Window.ps1.

$script:UiDefaultTimeout = 5.0

function Wait-UiCondition {
  # Rejoue -Probe (renvoie un objet @{ Ok; Detail }) jusqu'a Ok ou expiration ; renvoie le dernier resultat.
  # Une exception de la sonde compte comme un echec provisoire (element pas encore la, motif mis a jour).
  param([Parameter(Mandatory)][scriptblock]$Probe, [double]$TimeoutSeconds = $script:UiDefaultTimeout, [int]$IntervalMs = 200)
  $deadline = [DateTime]::UtcNow.AddSeconds($TimeoutSeconds)
  $last = $null
  do {
    try { $last = & $Probe } catch { $last = [pscustomobject]@{ Ok = $false; Detail = $_.Exception.Message } }
    if ($last.Ok) { return $last }
    Start-Sleep -Milliseconds $IntervalMs
  } while ([DateTime]::UtcNow -lt $deadline)
  $last
}

function Get-UiStepTimeout([hashtable]$Step) {
  if ($Step.ContainsKey('Timeout')) { [double]$Step.Timeout } else { $script:UiDefaultTimeout }
}

function Get-UiStepTarget([hashtable]$Step) {
  # Table de cible d'une etape : Id, Within, Raw, Prop, Clipboard.
  $t = @{}
  foreach ($k in 'Id', 'Within', 'Raw', 'Prop', 'Clipboard') { if ($Step.ContainsKey($k)) { $t[$k] = $Step[$k] } }
  $t
}

function Format-UiTarget([hashtable]$Target) {
  if ($Target.Clipboard) { return 'presse-papiers' }
  $s = [string]$Target.Id
  if ($Target.Within) { $s = "$($Target.Within)/$s" }
  if ($Target.Prop -and $Target.Prop -ne 'Name') { $s += ".$($Target.Prop)" }
  $s
}

function Test-UiText {
  # Compare un texte a Equals / NotEquals / Contains / Regex (au moins un). Renvoie $null si conforme, sinon le motif.
  param([AllowEmptyString()][string]$Actual, [hashtable]$Expect)
  $checks = 0
  if ($Expect.ContainsKey('Equals')) { $checks++; if ($Actual -cne [string]$Expect.Equals) { return "attendu '$($Expect.Equals)'" } }
  if ($Expect.ContainsKey('NotEquals')) { $checks++; if ($Actual -ceq [string]$Expect.NotEquals) { return "attendu different de '$($Expect.NotEquals)'" } }
  if ($Expect.ContainsKey('Contains')) { $checks++; if (-not $Actual.Contains([string]$Expect.Contains)) { return "attendu contenant '$($Expect.Contains)'" } }
  if ($Expect.ContainsKey('Regex')) { $checks++; if ($Actual -notmatch [string]$Expect.Regex) { return "attendu conforme a /$($Expect.Regex)/" } }
  if ($checks -eq 0) { return 'aucun critere (Equals, NotEquals, Contains ou Regex)' }
  $null
}

function Assert-UiText {
  # Lit la cible et la compare (attente active). Renvoie la valeur lue.
  param([int]$ProcessId, [hashtable]$Target, [hashtable]$Expect, [double]$TimeoutSeconds = $script:UiDefaultTimeout)
  $r = Wait-UiCondition -TimeoutSeconds $TimeoutSeconds -Probe {
    $v = Read-UiTarget -ProcessId $ProcessId -Target $Target -TimeoutSeconds 0
    $why = Test-UiText -Actual $v -Expect $Expect
    [pscustomobject]@{ Ok = (-not $why); Value = $v; Detail = if ($why) { "$why, lu '$v'" } else { "'$v'" } }
  }
  if (-not $r.Ok) { throw "assert-text $(Format-UiTarget $Target) : $($r.Detail)" }
  $r.Value
}

function Assert-UiExists {
  param([int]$ProcessId, [hashtable]$Target, [double]$TimeoutSeconds = $script:UiDefaultTimeout)
  try { [void](Wait-UiTarget -ProcessId $ProcessId -Id $Target.Id -Within $Target.Within -Raw:([bool]$Target.Raw) -TimeoutSeconds $TimeoutSeconds) }
  catch { throw "assert-exists $(Format-UiTarget $Target) : absent apres $TimeoutSeconds s." }
}

function Assert-UiAbsent {
  param([int]$ProcessId, [hashtable]$Target, [double]$TimeoutSeconds = $script:UiDefaultTimeout)
  $r = Wait-UiCondition -TimeoutSeconds $TimeoutSeconds -Probe {
    $e = Find-UiTarget -ProcessId $ProcessId -Id $Target.Id -Within $Target.Within -Raw:([bool]$Target.Raw)
    [pscustomobject]@{ Ok = (-not $e); Detail = 'toujours present' }
  }
  if (-not $r.Ok) { throw "assert-absent $(Format-UiTarget $Target) : $($r.Detail) apres $TimeoutSeconds s." }
}

function Assert-UiToggle {
  param([int]$ProcessId, [hashtable]$Target, [ValidateSet('On', 'Off', 'Indeterminate')][string]$State, [double]$TimeoutSeconds = $script:UiDefaultTimeout)
  $t = $Target.Clone(); $t.Prop = 'Toggle'
  [void](Assert-UiText -ProcessId $ProcessId -Target $t -Expect @{ Equals = $State } -TimeoutSeconds $TimeoutSeconds)
}

function Assert-UiInside {
  # Le rectangle de l'element tient dans le cadre visible de la fenetre (marge -Margin en DIP, tolerance 1 px).
  param([int]$ProcessId, [hashtable]$Target, [double]$Margin = 0, [double]$TimeoutSeconds = $script:UiDefaultTimeout)
  $r = Wait-UiCondition -TimeoutSeconds $TimeoutSeconds -Probe {
    $e = Find-UiTarget -ProcessId $ProcessId -Id $Target.Id -Within $Target.Within -Raw:([bool]$Target.Raw)
    if (-not $e) { return [pscustomobject]@{ Ok = $false; Detail = 'introuvable' } }
    $b = $e.Current.BoundingRectangle
    if ($b.IsEmpty -or [double]::IsInfinity($b.Width) -or $b.Width -le 0 -or $b.Height -le 0) {
      return [pscustomobject]@{ Ok = $false; Detail = 'sans rectangle (hors ecran ou masque)' }
    }
    $w = Get-UiWindowRect -ProcessId $ProcessId
    $m = $Margin * (Get-UiWindowScale -ProcessId $ProcessId) - 1
    $ok = $b.Left -ge $w.Left + $m -and $b.Top -ge $w.Top + $m -and $b.Right -le $w.Right - $m -and $b.Bottom -le $w.Bottom - $m
    [pscustomobject]@{ Ok = $ok; Detail = ("element [{0:N0},{1:N0} - {2:N0},{3:N0}] hors de la fenetre [{4},{5} - {6},{7}]" -f $b.Left, $b.Top, $b.Right, $b.Bottom, $w.Left, $w.Top, $w.Right, $w.Bottom) }
  }
  if (-not $r.Ok) { throw "assert-inside $(Format-UiTarget $Target) : $($r.Detail)." }
}

function Resolve-UiNumber {
  # Operande d'assert-ratio : table de cible (lue a l'ecran) ou texte (jetons {var} deja remplaces), converti en nombre.
  param([int]$ProcessId, $Operand, [hashtable]$Tokens, [string]$Culture)
  $text = if ($Operand -is [hashtable]) { Read-UiTarget -ProcessId $ProcessId -Target $Operand -TimeoutSeconds 0 }
          else { Expand-StepTokens -Text ([string]$Operand) -Tokens $Tokens }
  [pscustomobject]@{ Text = $text; Number = (ConvertFrom-UiNumber -Text $text -Culture $Culture) }
}

function Assert-UiRatio {
  # Num / Den = Expected a la tolerance relative pres (defaut 0,5 %), format regional indifferent. Renvoie le rapport.
  param([int]$ProcessId, $Num, $Den, [double]$Expected, [double]$Tolerance = 0.005, [hashtable]$Tokens, [string]$Culture,
        [double]$TimeoutSeconds = $script:UiDefaultTimeout)
  $r = Wait-UiCondition -TimeoutSeconds $TimeoutSeconds -Probe {
    $n = Resolve-UiNumber -ProcessId $ProcessId -Operand $Num -Tokens $Tokens -Culture $Culture
    $d = Resolve-UiNumber -ProcessId $ProcessId -Operand $Den -Tokens $Tokens -Culture $Culture
    if ($d.Number -eq 0) { return [pscustomobject]@{ Ok = $false; Detail = "denominateur nul ('$($d.Text)')" } }
    $ratio = $n.Number / $d.Number
    $err = if ($Expected -eq 0) { [math]::Abs($ratio) } else { [math]::Abs($ratio / $Expected - 1) }
    [pscustomobject]@{ Ok = ($err -le $Tolerance); Ratio = $ratio
      Detail = ("'{0}' / '{1}' = {2:G6}, attendu {3:G6} +/- {4:P2}" -f $n.Text, $d.Text, $ratio, $Expected, $Tolerance) }
  }
  if (-not $r.Ok) { throw "assert-ratio : $($r.Detail)." }
  $r.Detail
}

function Resolve-UiExpectedRatio {
  # Expected d'assert-ratio : nombre, ou paire @(num, den) d'operandes (texte a jetons ou cible) dont on prend le rapport.
  param([int]$ProcessId, $Expected, [hashtable]$Tokens, [string]$Culture)
  if ($Expected -is [array]) {
    if ($Expected.Count -ne 2) { throw 'assert-ratio : Expected en tableau doit avoir 2 operandes (num, den).' }
    $n = Resolve-UiNumber -ProcessId $ProcessId -Operand $Expected[0] -Tokens $Tokens -Culture $Culture
    $d = Resolve-UiNumber -ProcessId $ProcessId -Operand $Expected[1] -Tokens $Tokens -Culture $Culture
    if ($d.Number -eq 0) { throw "assert-ratio : denominateur attendu nul ('$($d.Text)')." }
    return $n.Number / $d.Number
  }
  [double]$Expected
}
