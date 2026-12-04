# xRate UI tests : execution d'une etape de scenario et preconditions. Verbes herites (invoke, select, toggle, value,
# range, scroll, scrollto, pick, focus, wait) delegues a Invoke-SceneStep de tools/store ; nouveaux verbes ici.
# A charger en dernier (depend de toutes les autres bibliotheques).

$script:UiInheritedVerbs = @('invoke', 'select', 'toggle', 'value', 'range', 'scroll', 'scrollto', 'pick', 'focus', 'wait')

function New-UiContext {
  # Etat partage par les etapes d'un scenario : jetons ({amount}, valeurs sauvees par Save), arguments, culture, captures.
  param([string]$ScenarioId, [string[]]$Arguments, [string]$ShotDir, [hashtable]$Tokens = @{})
  $culture = $null
  foreach ($a in $Arguments) { if ($a -match '^--?lang=(.+)$') { $culture = $Matches[1].Trim() } }
  if (-not $culture) { $culture = [Globalization.CultureInfo]::CurrentUICulture.Name }
  @{ ScenarioId = $ScenarioId; Arguments = $Arguments; Culture = $culture; ShotDir = $ShotDir; Tokens = $Tokens; ShotCount = 0 }
}

function Test-UiRequirement {
  # Renvoie $null si la precondition est remplie, sinon le motif (IGNORE). Precondition inconnue : exception (KO).
  param($Requirement)
  if ($Requirement -is [hashtable]) {
    if ($Requirement.ContainsKey('Blocked')) { return "bloque : $($Requirement.Blocked)" }   # bug connu : scenario IGNORE avec motif, a retirer une fois corrige
    if ($Requirement.ContainsKey('MinScreen')) {
      $wa = [System.Windows.Forms.Screen]::PrimaryScreen.WorkingArea
      $want = [string]$Requirement.MinScreen -split 'x'
      if ($wa.Width -lt [int]$want[0] -or $wa.Height -lt [int]$want[1]) { return "zone de travail $($wa.Width)x$($wa.Height) px < $($Requirement.MinScreen)" }
      return $null
    }
    throw "Precondition inconnue : $(($Requirement.Keys) -join ', ') (MinScreen, Blocked)."
  }
  switch ([string]$Requirement) {
    'Interactive' {
      if ([XrUiWin]::GetForegroundWindow() -eq [IntPtr]::Zero) { return 'pas de bureau interactif (session verrouillee ?)' }
      return $null
    }
    'Clipboard' {
      try { [void][System.Windows.Forms.Clipboard]::GetDataObject(); return $null } catch { return "presse-papiers inaccessible : $($_.Exception.Message)" }
    }
    'NotDemo' { return 'exige une instance hors demo (le moteur ne lance que la demo)' }
    default { throw "Precondition inconnue : '$Requirement' (Interactive, Clipboard, NotDemo, @{ MinScreen = 'LxH' })." }
  }
}

function Get-UiPreconditionFailure {
  param([object[]]$Requirements)
  foreach ($r in @($Requirements)) { if ($null -eq $r) { continue }; $why = Test-UiRequirement $r; if ($why) { return $why } }
  $null
}

function Save-UiShot {
  # Capture de la fenetre (flyouts compris si -Popups) dans le dossier du scenario ; renvoie le chemin relatif au rapport.
  param([int]$ProcessId, [hashtable]$Context, [string]$Name, [switch]$Popups)
  $Context.ShotCount++
  $file = '{0}-{1:D2}-{2}.png' -f $Context.ScenarioId, $Context.ShotCount, ($Name -replace '[^\w.-]', '_')
  $out = Join-Path $Context.ShotDir $file
  [void](Save-WindowShot -ProcessId $ProcessId -Out $out -IncludePopups:$Popups)
  "shots/$file"
}

function Invoke-UiTestStep {
  # Joue une etape. Renvoie @{ Status; Detail; Shot } ; une exception = KO (capture faite par l'appelant).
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
      $res.Detail = "lu '$v'"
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
    'assert-luminance' {
      $fx = if ($Step.ContainsKey('X')) { [double]$Step.X } else { 0.02 }
      $fy = if ($Step.ContainsKey('Y')) { [double]$Step.Y } else { 0.5 }
      $res.Detail = Assert-UiLuminance -ProcessId $ProcessId -Mode ([string]$Step.Mode) -FracX $fx -FracY $fy -TimeoutSeconds $timeout
    }
    'hover' {
      $fx = if ($Step.ContainsKey('X')) { [double]$Step.X } else { 0.5 }
      $fy = if ($Step.ContainsKey('Y')) { [double]$Step.Y } else { 0.5 }
      $pt = Invoke-UiHover -ProcessId $ProcessId -Id $Step.Id -Within $Step.Within -Raw:([bool]$Step.Raw) -FracX $fx -FracY $fy
      $res.Detail = "curseur en $($pt.X),$($pt.Y)"
    }
    'drag' {
      $a = @{ FromX = 0.5; FromY = 0.5; ToX = 0.5; ToY = 0.5 }
      foreach ($k in @($a.Keys)) { if ($Step.ContainsKey($k)) { $a[$k] = [double]$Step[$k] } }
      $pt = Invoke-UiDrag -ProcessId $ProcessId -Id $Step.Id -Within $Step.Within -Raw:([bool]$Step.Raw) @a
      $res.Detail = "glisse de $($pt.FromX),$($pt.FromY) a $($pt.ToX),$($pt.ToY)"
    }
    'wheel' {
      if (-not $Step.ContainsKey('Clicks')) { throw "wheel : 'Clicks' manquant." }
      $mod = if ($Step.ContainsKey('Modifier')) { [string]$Step.Modifier } else { '' }
      if ($mod -and $mod -ne 'ctrl') { throw "wheel : modificateur inconnu '$mod' (ctrl)." }
      $fx = if ($Step.ContainsKey('X')) { [double]$Step.X } else { 0.5 }
      $fy = if ($Step.ContainsKey('Y')) { [double]$Step.Y } else { 0.5 }
      $pt = Invoke-UiWheel -ProcessId $ProcessId -Id $Step.Id -Within $Step.Within -Raw:([bool]$Step.Raw) `
        -FracX $fx -FracY $fy -Clicks ([int]$Step.Clicks) -Ctrl:($mod -eq 'ctrl')
      $res.Detail = "$($Step.Clicks) cran(s)$(if ($mod) { " + $mod" }) en $($pt.X),$($pt.Y)"
    }
    'click' {
      $fx = if ($Step.ContainsKey('X')) { [double]$Step.X } else { 0.5 }
      $fy = if ($Step.ContainsKey('Y')) { [double]$Step.Y } else { 0.5 }
      $pt = Invoke-UiClick -ProcessId $ProcessId -Id $Step.Id -Within $Step.Within -Raw:([bool]$Step.Raw) -FracX $fx -FracY $fy
      $res.Detail = "clic en $($pt.X),$($pt.Y)"
    }
    'doubleclick' {
      $fx = if ($Step.ContainsKey('X')) { [double]$Step.X } else { 0.5 }
      $fy = if ($Step.ContainsKey('Y')) { [double]$Step.Y } else { 0.5 }
      $pt = Invoke-UiDoubleClick -ProcessId $ProcessId -Id $Step.Id -Within $Step.Within -Raw:([bool]$Step.Raw) -FracX $fx -FracY $fy
      $res.Detail = "double-clic en $($pt.X),$($pt.Y)"
    }
    'resize' {
      $size = Set-UiWindowSize -ProcessId $ProcessId -Width ([double]$Step.Width) -Height ([double]$Step.Height)
      $tok['width'] = $size.Width; $tok['height'] = $size.Height
      $res.Detail = "taille obtenue $($size.Width)x$($size.Height) DIP"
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
    default { throw "Etape inconnue : '$verb'." }
  }
  $res
}
