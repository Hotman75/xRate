# xRate UI tests: assertions with active waiting (polling until success or the maximum delay). Each function throws an
# exception with an explicit message on failure (FAIL status). To be loaded after Read.ps1 and Window.ps1.

$script:UiDefaultTimeout = 5.0

function Wait-UiCondition {
  # Replays -Probe (returns an @{ Ok; Detail } object) until Ok or timeout; returns the last result.
  # An exception from the probe counts as a provisional failure (element not there yet, reason updated).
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
  # Target table of a step: Id, Within, Raw, Prop, Clipboard.
  $t = @{}
  foreach ($k in 'Id', 'Within', 'Raw', 'Prop', 'Clipboard') { if ($Step.ContainsKey($k)) { $t[$k] = $Step[$k] } }
  $t
}

function Format-UiTarget([hashtable]$Target) {
  if ($Target.Clipboard) { return 'clipboard' }
  $s = [string]$Target.Id
  if ($Target.Within) { $s = "$($Target.Within)/$s" }
  if ($Target.Prop -and $Target.Prop -ne 'Name') { $s += ".$($Target.Prop)" }
  $s
}

function Test-UiText {
  # Compares a text to Equals / NotEquals / Contains / Regex (at least one). Returns $null if it matches, otherwise the reason.
  param([AllowEmptyString()][string]$Actual, [hashtable]$Expect)
  $checks = 0
  if ($Expect.ContainsKey('Equals')) { $checks++; if ($Actual -cne [string]$Expect.Equals) { return "expected '$($Expect.Equals)'" } }
  if ($Expect.ContainsKey('NotEquals')) { $checks++; if ($Actual -ceq [string]$Expect.NotEquals) { return "expected different from '$($Expect.NotEquals)'" } }
  if ($Expect.ContainsKey('Contains')) { $checks++; if (-not $Actual.Contains([string]$Expect.Contains)) { return "expected containing '$($Expect.Contains)'" } }
  if ($Expect.ContainsKey('Regex')) { $checks++; if ($Actual -notmatch [string]$Expect.Regex) { return "expected to match /$($Expect.Regex)/" } }
  if ($checks -eq 0) { return 'no criterion (Equals, NotEquals, Contains or Regex)' }
  $null
}

function Assert-UiText {
  # Reads the target and compares it (active waiting). Returns the value read.
  param([int]$ProcessId, [hashtable]$Target, [hashtable]$Expect, [double]$TimeoutSeconds = $script:UiDefaultTimeout)
  $r = Wait-UiCondition -TimeoutSeconds $TimeoutSeconds -Probe {
    $v = Read-UiTarget -ProcessId $ProcessId -Target $Target -TimeoutSeconds 0
    $why = Test-UiText -Actual $v -Expect $Expect
    [pscustomobject]@{ Ok = (-not $why); Value = $v; Detail = if ($why) { "$why, read '$v'" } else { "'$v'" } }
  }
  if (-not $r.Ok) { throw "assert-text $(Format-UiTarget $Target) : $($r.Detail)" }
  $r.Value
}

function Assert-UiExists {
  param([int]$ProcessId, [hashtable]$Target, [double]$TimeoutSeconds = $script:UiDefaultTimeout)
  try { [void](Wait-UiTarget -ProcessId $ProcessId -Id $Target.Id -Within $Target.Within -Raw:([bool]$Target.Raw) -TimeoutSeconds $TimeoutSeconds) }
  catch { throw "assert-exists $(Format-UiTarget $Target) : absent after $TimeoutSeconds s." }
}

function Assert-UiAbsent {
  param([int]$ProcessId, [hashtable]$Target, [double]$TimeoutSeconds = $script:UiDefaultTimeout)
  $r = Wait-UiCondition -TimeoutSeconds $TimeoutSeconds -Probe {
    $e = Find-UiTarget -ProcessId $ProcessId -Id $Target.Id -Within $Target.Within -Raw:([bool]$Target.Raw)
    [pscustomobject]@{ Ok = (-not $e); Detail = 'still present' }
  }
  if (-not $r.Ok) { throw "assert-absent $(Format-UiTarget $Target) : $($r.Detail) after $TimeoutSeconds s." }
}

function Assert-UiToggle {
  param([int]$ProcessId, [hashtable]$Target, [ValidateSet('On', 'Off', 'Indeterminate')][string]$State, [double]$TimeoutSeconds = $script:UiDefaultTimeout)
  $t = $Target.Clone(); $t.Prop = 'Toggle'
  [void](Assert-UiText -ProcessId $ProcessId -Target $t -Expect @{ Equals = $State } -TimeoutSeconds $TimeoutSeconds)
}

function Assert-UiInside {
  # The element rectangle fits within the visible frame of the window (margin -Margin in DIP, 1 px tolerance).
  param([int]$ProcessId, [hashtable]$Target, [double]$Margin = 0, [double]$TimeoutSeconds = $script:UiDefaultTimeout)
  $r = Wait-UiCondition -TimeoutSeconds $TimeoutSeconds -Probe {
    $e = Find-UiTarget -ProcessId $ProcessId -Id $Target.Id -Within $Target.Within -Raw:([bool]$Target.Raw)
    if (-not $e) { return [pscustomobject]@{ Ok = $false; Detail = 'not found' } }
    $b = $e.Current.BoundingRectangle
    if ($b.IsEmpty -or [double]::IsInfinity($b.Width) -or $b.Width -le 0 -or $b.Height -le 0) {
      return [pscustomobject]@{ Ok = $false; Detail = 'has no rectangle (off-screen or hidden)' }
    }
    $w = Get-UiWindowRect -ProcessId $ProcessId
    $m = $Margin * (Get-UiWindowScale -ProcessId $ProcessId) - 1
    $ok = $b.Left -ge $w.Left + $m -and $b.Top -ge $w.Top + $m -and $b.Right -le $w.Right - $m -and $b.Bottom -le $w.Bottom - $m
    [pscustomobject]@{ Ok = $ok; Detail = ("element [{0:N0},{1:N0} - {2:N0},{3:N0}] outside the window [{4},{5} - {6},{7}]" -f $b.Left, $b.Top, $b.Right, $b.Bottom, $w.Left, $w.Top, $w.Right, $w.Bottom) }
  }
  if (-not $r.Ok) { throw "assert-inside $(Format-UiTarget $Target) : $($r.Detail)." }
}

function Resolve-UiNumber {
  # Operand of assert-ratio: target table (read on screen) or text ({var} tokens already replaced), converted to a number.
  param([int]$ProcessId, $Operand, [hashtable]$Tokens, [string]$Culture)
  $text = if ($Operand -is [hashtable]) { Read-UiTarget -ProcessId $ProcessId -Target $Operand -TimeoutSeconds 0 }
          else { Expand-StepTokens -Text ([string]$Operand) -Tokens $Tokens }
  [pscustomobject]@{ Text = $text; Number = (ConvertFrom-UiNumber -Text $text -Culture $Culture) }
}

function Assert-UiRatio {
  # Num / Den = Expected within the relative tolerance (default 0.5 %), regardless of regional format. Returns the ratio.
  param([int]$ProcessId, $Num, $Den, [double]$Expected, [double]$Tolerance = 0.005, [hashtable]$Tokens, [string]$Culture,
        [double]$TimeoutSeconds = $script:UiDefaultTimeout)
  $r = Wait-UiCondition -TimeoutSeconds $TimeoutSeconds -Probe {
    $n = Resolve-UiNumber -ProcessId $ProcessId -Operand $Num -Tokens $Tokens -Culture $Culture
    $d = Resolve-UiNumber -ProcessId $ProcessId -Operand $Den -Tokens $Tokens -Culture $Culture
    if ($d.Number -eq 0) { return [pscustomobject]@{ Ok = $false; Detail = "zero denominator ('$($d.Text)')" } }
    $ratio = $n.Number / $d.Number
    $err = if ($Expected -eq 0) { [math]::Abs($ratio) } else { [math]::Abs($ratio / $Expected - 1) }
    [pscustomobject]@{ Ok = ($err -le $Tolerance); Ratio = $ratio
      Detail = ("'{0}' / '{1}' = {2:G6}, expected {3:G6} +/- {4:P2}" -f $n.Text, $d.Text, $ratio, $Expected, $Tolerance) }
  }
  if (-not $r.Ok) { throw "assert-ratio : $($r.Detail)." }
  $r.Detail
}

function Resolve-UiExpectedRatio {
  # Expected of assert-ratio: a number, or a @(num, den) pair of operands (token text or target) whose ratio is taken.
  param([int]$ProcessId, $Expected, [hashtable]$Tokens, [string]$Culture)
  if ($Expected -is [array]) {
    if ($Expected.Count -ne 2) { throw 'assert-ratio: Expected as an array must have 2 operands (num, den).' }
    $n = Resolve-UiNumber -ProcessId $ProcessId -Operand $Expected[0] -Tokens $Tokens -Culture $Culture
    $d = Resolve-UiNumber -ProcessId $ProcessId -Operand $Expected[1] -Tokens $Tokens -Culture $Culture
    if ($d.Number -eq 0) { throw "assert-ratio: expected denominator is zero ('$($d.Text)')." }
    return $n.Number / $d.Number
  }
  [double]$Expected
}
