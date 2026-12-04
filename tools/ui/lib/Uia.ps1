# xRate UI tools: UI Automation (.NET) by AutomationId. To be dot-sourced.
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes, System.Windows.Forms
$script:AE = [System.Windows.Automation.AutomationElement]

function Find-UiaElement {
  # Searches all the windows of the PID (flyouts and popups included).
  param([Parameter(Mandatory)][int]$ProcessId, [Parameter(Mandatory)][string]$Id)
  $cond = New-Object System.Windows.Automation.AndCondition(
    (New-Object System.Windows.Automation.PropertyCondition($script:AE::ProcessIdProperty, $ProcessId)),
    (New-Object System.Windows.Automation.PropertyCondition($script:AE::AutomationIdProperty, $Id)))
  $script:AE::RootElement.FindFirst('Descendants', $cond)
}

function Wait-UiaElement {
  param([int]$ProcessId, [string]$Id, [int]$TimeoutSeconds = 10)
  $deadline = [DateTime]::UtcNow.AddSeconds($TimeoutSeconds)
  do {
    $e = Find-UiaElement -ProcessId $ProcessId -Id $Id
    if ($e) { return $e }
    Start-Sleep -Milliseconds 200
  } while ([DateTime]::UtcNow -lt $deadline)
  throw "UIA element '$Id' not found (PID $ProcessId)."
}

function Invoke-Uia {
  param([int]$ProcessId, [string]$Id, [int]$SettleMs = 600)
  $e = Wait-UiaElement -ProcessId $ProcessId -Id $Id
  try { $e.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke() }
  catch { Select-Uia -ProcessId $ProcessId -Id $Id -SettleMs 0 }
  Start-Sleep -Milliseconds $SettleMs
}

function Select-Uia {
  param([int]$ProcessId, [string]$Id, [int]$SettleMs = 600)
  $e = Wait-UiaElement -ProcessId $ProcessId -Id $Id
  $e.GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern).Select()
  Start-Sleep -Milliseconds $SettleMs
}

function Switch-Uia {
  # Toggle; -State On|Off to target a state (otherwise toggles once).
  param([int]$ProcessId, [string]$Id, [ValidateSet('On', 'Off', 'Flip')][string]$State = 'Flip', [int]$SettleMs = 600)
  $e = Wait-UiaElement -ProcessId $ProcessId -Id $Id
  $tp = $e.GetCurrentPattern([System.Windows.Automation.TogglePattern]::Pattern)
  $cur = $tp.Current.ToggleState.ToString()
  if ($State -eq 'Flip' -or $cur -ne $State) { $tp.Toggle() }
  Start-Sleep -Milliseconds $SettleMs
}

function Set-UiaValue {
  param([int]$ProcessId, [string]$Id, [string]$Value, [int]$SettleMs = 600)
  $e = Wait-UiaElement -ProcessId $ProcessId -Id $Id
  $e.GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern).SetValue($Value)
  Start-Sleep -Milliseconds $SettleMs
}

function Set-UiaFocus {
  param([int]$ProcessId, [string]$Id)
  (Wait-UiaElement -ProcessId $ProcessId -Id $Id).SetFocus()
}

function Send-UiaKeys {
  # SendKeys keys ({ESC}, {ENTER}, ^a...); -Id first gives focus to an element.
  param([int]$ProcessId, [string]$Keys, [string]$Id, [int]$SettleMs = 500)
  if ($Id) { Set-UiaFocus -ProcessId $ProcessId -Id $Id; Start-Sleep -Milliseconds 150 }
  [System.Windows.Forms.SendKeys]::SendWait($Keys)
  Start-Sleep -Milliseconds $SettleMs
}

function Set-UiaRange {
  # RangeValuePattern (NumberBox, Slider): numeric value without going through the keyboard or the culture.
  param([int]$ProcessId, [string]$Id, [double]$Value, [int]$SettleMs = 600)
  $e = Wait-UiaElement -ProcessId $ProcessId -Id $Id
  $e.GetCurrentPattern([System.Windows.Automation.RangeValuePattern]::Pattern).SetValue($Value)
  Start-Sleep -Milliseconds $SettleMs
}

function Set-UiaScroll {
  # ScrollPattern: scrolls vertically to a percentage (0 to 100).
  param([int]$ProcessId, [string]$Id, [double]$Percent, [int]$SettleMs = 900)
  $e = Wait-UiaElement -ProcessId $ProcessId -Id $Id
  $e.GetCurrentPattern([System.Windows.Automation.ScrollPattern]::Pattern).SetScrollPercent(-1, $Percent)
  Start-Sleep -Milliseconds $SettleMs
}

function Set-UiaScrollTo {
  # Scrolls -Id (ScrollViewer) so that the -Target element starts at the top of the visible area (margin -MarginPx).
  # An off-screen element has no UIA rectangle: its position is measured at two percentages where it is visible
  # (starting from the bottom), the px/% slope is deduced, then the wanted percentage (clamped to 0-100).
  param([int]$ProcessId, [string]$Id, [string]$Target, [double]$MarginPx = 12, [int]$SettleMs = 900)
  $sc = Wait-UiaElement -ProcessId $ProcessId -Id $Id
  $sp = $sc.GetCurrentPattern([System.Windows.Automation.ScrollPattern]::Pattern)
  $t = Wait-UiaElement -ProcessId $ProcessId -Id $Target
  $wantTop = $sc.Current.BoundingRectangle.Top + $MarginPx
  $samples = @()
  foreach ($p in 100, 90, 80, 70, 60, 50, 40, 30, 20, 10, 0) {
    $sp.SetScrollPercent(-1, [double]$p); Start-Sleep -Milliseconds 900
    $r = $t.Current.BoundingRectangle
    if (-not $r.IsEmpty -and -not [double]::IsInfinity($r.Top)) { $samples += [pscustomobject]@{ P = [double]$p; Top = [double]$r.Top } }
    if ($samples.Count -ge 2) { break }
  }
  $pct = 100.0
  if ($samples.Count -ge 2) {
    $slope = ($samples[1].Top - $samples[0].Top) / ($samples[1].P - $samples[0].P)   # px per % (negative)
    if ($slope -ne 0) { $pct = $samples[0].P + ($wantTop - $samples[0].Top) / $slope }
    if ($pct -lt 0) { $pct = 0.0 } elseif ($pct -gt 100) { $pct = 100.0 }
  }
  # correction loop: reads the actual position after scrolling and adjusts the percentage
  $slopeEst = if ($samples.Count -ge 2 -and $samples[1].P -ne $samples[0].P) { ($samples[1].Top - $samples[0].Top) / ($samples[1].P - $samples[0].P) } else { -10.0 }
  if ($slopeEst -ge 0) { $slopeEst = -10.0 }
  for ($i = 0; $i -lt 4; $i++) {
    $sp.SetScrollPercent(-1, [double]$pct); Start-Sleep -Milliseconds 900
    $r = $t.Current.BoundingRectangle
    if ($r.IsEmpty -or [double]::IsInfinity($r.Top)) { break }
    $err = $r.Top - $wantTop
    Write-Host ("    scrollto {0}: {1:N1} %, offset {2:N0} px" -f $Target, $pct, $err)
    if ([math]::Abs($err) -lt 3) { break }
    $next = $pct - $err / $slopeEst
    if ($next -lt 0) { $next = 0.0 } elseif ($next -gt 100) { $next = 100.0 }
    if ([math]::Abs($next - $pct) -lt 0.01) { break }
    $pct = $next
  }
  Start-Sleep -Milliseconds $SettleMs
}

function Select-UiaByName {
  # Selects (or invokes) the first descendant of -Within whose Name is exactly -Name
  # (e.g. a calendar day: -Within CalendarView -Name 20).
  param([int]$ProcessId, [string]$Within, [string]$Name, [int]$SettleMs = 800)
  $root = Wait-UiaElement -ProcessId $ProcessId -Id $Within
  $e = $root.FindFirst('Descendants', (New-Object System.Windows.Automation.PropertyCondition($script:AE::NameProperty, $Name)))
  if (-not $e) { throw "UIA element named '$Name' not found in '$Within'." }
  try { $e.GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern).Select() }
  catch { $e.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke() }
  Start-Sleep -Milliseconds $SettleMs
}

function Test-UiaElement {
  param([int]$ProcessId, [string]$Id)
  [bool](Find-UiaElement -ProcessId $ProcessId -Id $Id)
}
