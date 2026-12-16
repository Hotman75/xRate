# xRate UI tests: execution of a scenario step and preconditions. Inherited verbs (invoke, select, toggle, value,
# range, scroll, scrollto, pick, focus, wait) delegated to Invoke-SceneStep (lib/Steps.ps1); newer verbs here.
# To be loaded last (depends on all the other libraries).

$script:UiInheritedVerbs = @('invoke', 'select', 'toggle', 'value', 'range', 'scroll', 'scrollto', 'pick', 'focus', 'wait')

function New-UiContext {
  # State shared by the steps of a scenario: tokens ({amount}, values saved by Save), arguments, culture, screenshots.
  param([string]$ScenarioId, [string[]]$Arguments, [string]$ShotDir, [hashtable]$Tokens = @{})
  $culture = $null
  foreach ($a in $Arguments) { if ($a -match '^--?lang=(.+)$') { $culture = $Matches[1].Trim() } }
  if (-not $culture) { $culture = [Globalization.CultureInfo]::CurrentUICulture.Name }
  @{ ScenarioId = $ScenarioId; Arguments = $Arguments; Culture = $culture; ShotDir = $ShotDir; Tokens = $Tokens; ShotCount = 0 }
}

function Test-UiRequirement {
  # Returns $null if the precondition is met, otherwise the reason (SKIP). Unknown precondition: exception (FAIL).
  param($Requirement)
  if ($Requirement -is [hashtable]) {
    if ($Requirement.ContainsKey('Blocked')) { return "blocked: $($Requirement.Blocked)" }   # known bug: scenario SKIPPED with a reason, to remove once fixed
    if ($Requirement.ContainsKey('MinScreen')) {
      $wa = [System.Windows.Forms.Screen]::PrimaryScreen.WorkingArea
      $want = [string]$Requirement.MinScreen -split 'x'
      if ($wa.Width -lt [int]$want[0] -or $wa.Height -lt [int]$want[1]) { return "work area $($wa.Width)x$($wa.Height) px < $($Requirement.MinScreen)" }
      return $null
    }
    throw "Unknown precondition: $(($Requirement.Keys) -join ', ') (MinScreen, Blocked)."
  }
  switch ([string]$Requirement) {
    'Interactive' {
      if ([XrUiWin]::GetForegroundWindow() -eq [IntPtr]::Zero) { return 'no interactive desktop (locked session?)' }
      return $null
    }
    'Clipboard' {
      try { [void][System.Windows.Forms.Clipboard]::GetDataObject(); return $null } catch { return "clipboard not accessible: $($_.Exception.Message)" }
    }
    'NotDemo' { return 'requires a non-demo instance (the engine only launches the demo)' }
    default { throw "Unknown precondition: '$Requirement' (Interactive, Clipboard, NotDemo, @{ MinScreen = 'WxH' })." }
  }
}

function Get-UiPreconditionFailure {
  param([object[]]$Requirements)
  foreach ($r in @($Requirements)) { if ($null -eq $r) { continue }; $why = Test-UiRequirement $r; if ($why) { return $why } }
  $null
}

function Save-UiShot {
  # Screenshot of the window (flyouts included with -Popups) in the scenario folder; returns the path relative to the report.
  param([int]$ProcessId, [hashtable]$Context, [string]$Name, [switch]$Popups)
  $Context.ShotCount++
  $file = '{0}-{1:D2}-{2}.png' -f $Context.ScenarioId, $Context.ShotCount, ($Name -replace '[^\w.-]', '_')
  $out = Join-Path $Context.ShotDir $file
  [void](Save-WindowShot -ProcessId $ProcessId -Out $out -IncludePopups:$Popups)
  "shots/$file"
}

function Invoke-UiTestStep {
  # Plays a step. Returns @{ Status; Detail; Shot }; an exception = FAIL (screenshot taken by the caller).
  param([Parameter(Mandatory)][int]$ProcessId, [Parameter(Mandatory)][hashtable]$Step, [Parameter(Mandatory)][hashtable]$Context)
  $verb = [string]$Step.Do
  $tok = $Context.Tokens
  $timeout = Get-UiStepTimeout $Step
  $target = Get-UiStepTarget $Step
  $res = @{ Status = $script:UiOk; Detail = ''; Shot = $null }

  if ($Step.Requires) {
    $why = Get-UiPreconditionFailure -Requirements $Step.Requires
    if ($why) { return @{ Status = $script:UiSkip; Detail = $why; Shot = $null } }
  }

  if ($script:UiInheritedVerbs -contains $verb) {
    Invoke-SceneStep -ProcessId $ProcessId -Step $Step -Tokens $tok
    return $res
  }

  switch ($verb) {
    'assert-text' {
      $expect = @{}
      foreach ($k in 'Equals', 'NotEquals', 'Contains', 'Regex') { if ($Step.ContainsKey($k)) { $expect[$k] = Expand-StepTokens -Text ([string]$Step[$k]) -Tokens $tok } }
      $v = Assert-UiText -ProcessId $ProcessId -Target $target -Expect $expect -TimeoutSeconds $timeout
      if ($Step.Save) { $tok[[string]$Step.Save] = $v }
      $res.Detail = "read '$v'"
    }
    'assert-exists' { Assert-UiExists -ProcessId $ProcessId -Target $target -TimeoutSeconds $timeout }
    'assert-absent' { Assert-UiAbsent -ProcessId $ProcessId -Target $target -TimeoutSeconds $timeout }
    'assert-toggle' { Assert-UiToggle -ProcessId $ProcessId -Target $target -State ([string]$Step.State) -TimeoutSeconds $timeout }
    'assert-inside' {
      $m = if ($Step.ContainsKey('Margin')) { [double]$Step.Margin } else { 0 }
      Assert-UiInside -ProcessId $ProcessId -Target $target -Margin $m -TimeoutSeconds $timeout
    }
    'assert-ratio' {
      $tol = if ($Step.ContainsKey('Tolerance')) { [double]$Step.Tolerance } else { 0.005 }
      $exp = Resolve-UiExpectedRatio -ProcessId $ProcessId -Expected $Step.Expected -Tokens $tok -Culture $Context.Culture
      $res.Detail = Assert-UiRatio -ProcessId $ProcessId -Num $Step.Num -Den $Step.Den -Expected $exp `
        -Tolerance $tol -Tokens $tok -Culture $Context.Culture -TimeoutSeconds $timeout
    }
    'assert-disjoint' {
      $gap = if ($Step.ContainsKey('Gap')) { [double]$Step.Gap } else { 0 }
      Assert-UiDisjoint -ProcessId $ProcessId -A $Step.A -B $Step.B -Gap $gap -TimeoutSeconds $timeout
    }
    'assert-caption-hole' { Assert-UiCaptionHole -ProcessId $ProcessId -Target $target -TimeoutSeconds $timeout }
    'minimize-restore' {
      $h = Get-UiWindow -ProcessId $ProcessId
      [void][XrUiWin]::ShowWindow($h, 6); Start-Sleep -Milliseconds 800   # SW_MINIMIZE
      [void][XrUiWin]::ShowWindow($h, 9); Start-Sleep -Milliseconds 800   # SW_RESTORE
    }
    'assert-luminance' {
      $fx = if ($Step.ContainsKey('X')) { [double]$Step.X } else { 0.02 }
      $fy = if ($Step.ContainsKey('Y')) { [double]$Step.Y } else { 0.5 }
      $res.Detail = Assert-UiLuminance -ProcessId $ProcessId -Mode ([string]$Step.Mode) -FracX $fx -FracY $fy -TimeoutSeconds $timeout
    }
    'hover' {
      $fx = if ($Step.ContainsKey('X')) { [double]$Step.X } else { 0.5 }
      $fy = if ($Step.ContainsKey('Y')) { [double]$Step.Y } else { 0.5 }
      $pt = Invoke-UiHover -ProcessId $ProcessId -Id $Step.Id -Within $Step.Within -Raw:([bool]$Step.Raw) -FracX $fx -FracY $fy
      $res.Detail = "cursor at $($pt.X),$($pt.Y)"
    }
    'drag' {
      $a = @{ FromX = 0.5; FromY = 0.5; ToX = 0.5; ToY = 0.5 }
      foreach ($k in @($a.Keys)) { if ($Step.ContainsKey($k)) { $a[$k] = [double]$Step[$k] } }
      $pt = Invoke-UiDrag -ProcessId $ProcessId -Id $Step.Id -Within $Step.Within -Raw:([bool]$Step.Raw) @a
      $res.Detail = "dragged from $($pt.FromX),$($pt.FromY) to $($pt.ToX),$($pt.ToY)"
    }
    'wheel' {
      if (-not $Step.ContainsKey('Clicks')) { throw "wheel: 'Clicks' missing." }
      $mod = if ($Step.ContainsKey('Modifier')) { [string]$Step.Modifier } else { '' }
      if ($mod -and $mod -ne 'ctrl') { throw "wheel: unknown modifier '$mod' (ctrl)." }
      $fx = if ($Step.ContainsKey('X')) { [double]$Step.X } else { 0.5 }
      $fy = if ($Step.ContainsKey('Y')) { [double]$Step.Y } else { 0.5 }
      $pt = Invoke-UiWheel -ProcessId $ProcessId -Id $Step.Id -Within $Step.Within -Raw:([bool]$Step.Raw) `
        -FracX $fx -FracY $fy -Clicks ([int]$Step.Clicks) -Ctrl:($mod -eq 'ctrl')
      $res.Detail = "$($Step.Clicks) click(s)$(if ($mod) { " + $mod" }) at $($pt.X),$($pt.Y)"
    }
    'click' {
      $fx = if ($Step.ContainsKey('X')) { [double]$Step.X } else { 0.5 }
      $fy = if ($Step.ContainsKey('Y')) { [double]$Step.Y } else { 0.5 }
      $pt = Invoke-UiClick -ProcessId $ProcessId -Id $Step.Id -Within $Step.Within -Raw:([bool]$Step.Raw) -FracX $fx -FracY $fy
      $res.Detail = "click at $($pt.X),$($pt.Y)"
    }
    'doubleclick' {
      $fx = if ($Step.ContainsKey('X')) { [double]$Step.X } else { 0.5 }
      $fy = if ($Step.ContainsKey('Y')) { [double]$Step.Y } else { 0.5 }
      $pt = Invoke-UiDoubleClick -ProcessId $ProcessId -Id $Step.Id -Within $Step.Within -Raw:([bool]$Step.Raw) -FracX $fx -FracY $fy
      $res.Detail = "double-click at $($pt.X),$($pt.Y)"
    }
    'resize' {
      $size = Set-UiWindowSize -ProcessId $ProcessId -Width ([double]$Step.Width) -Height ([double]$Step.Height)
      $tok['width'] = $size.Width; $tok['height'] = $size.Height
      $res.Detail = "size obtained $($size.Width)x$($size.Height) DIP"
    }
    'hotkey' {
      $why = Get-UiHotkeySkipReason -Arguments $Context.Arguments
      if ($why) { return @{ Status = $script:UiSkip; Detail = $why; Shot = $null } }
      Send-UiHotkey -Combo ([string]$Step.Combo)
    }
    'keys' {
      Set-UiForeground -ProcessId $ProcessId
      if ($Step.Id) { (Wait-UiTarget -ProcessId $ProcessId -Id $Step.Id -Within $Step.Within -Raw:([bool]$Step.Raw)).SetFocus(); Start-Sleep -Milliseconds 150 }
      [System.Windows.Forms.SendKeys]::SendWait([string]$Step.Keys)
      $settle = if ($Step.ContainsKey('Ms')) { [int]$Step.Ms } else { 400 }
      Start-Sleep -Milliseconds $settle
    }
    'shot' {
      $name = if ($Step.Name) { [string]$Step.Name } else { 'shot' }
      $res.Shot = Save-UiShot -ProcessId $ProcessId -Context $Context -Name $name -Popups:([bool]$Step.Popups)
      $res.Detail = $res.Shot
    }
    default { throw "Unknown step: '$verb'." }
  }
  $res
}
