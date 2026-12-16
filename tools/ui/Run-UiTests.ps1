# xRate UI test campaign: for each scenario of tools/ui/scenarios,
# launches the app IN DEMO MODE, plays the UI Automation steps (actions and assertions), captures the window on each failure,
# stops the app by PID, then writes report.md and report.json.
#
# Usage: pwsh tools/ui/Run-UiTests.ps1                                  (all scenarios, Debug x64 exe)
#         pwsh tools/ui/Run-UiTests.ps1 -Scenarios 00-smoke -Repeat 3
#         pwsh tools/ui/Run-UiTests.ps1 -ExePath <trimmed publish>\xRate.App.exe -OutDir artifacts/ui/trim
# Output: artifacts/ui/<timestamp>/report.md, report.json, shots/*.png. Exit code 1 as soon as one step fails.
#
# WARNING: the app is launched and stopped BY PID only; a real xRate instance is never touched
# (the demo is a separate instance, preferences in memory). Do not use the PC during the campaign (mouse,
# keyboard, foreground window). The campaign ends with Reset-DemoLanguage (relaunch without --lang).
param(
  [string[]]$Scenarios,
  [string]$ExePath,
  [string]$OutDir,
  [ValidateRange(1, 100)][int]$Repeat = 1,
  [switch]$SkipBuild      # do not run the Debug x64 build if the exe is missing (fail instead)
)
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
$engine = Join-Path $PSScriptRoot 'lib'
. (Join-Path $engine 'DemoApp.ps1')
. (Join-Path $engine 'Uia.ps1')
. (Join-Path $engine 'WindowShot.ps1')
. (Join-Path $engine 'Steps.ps1')
foreach ($lib in 'Read', 'Window', 'Mouse', 'Hotkey', 'Assert', 'Layout', 'Caption', 'Report', 'TestSteps') { . (Join-Path $PSScriptRoot "lib\$lib.ps1") }

# "-Scenarios a,b" via pwsh -File arrives as a single string: we split it ourselves.
function Split-List([string[]]$Values) { @($Values | ForEach-Object { $_ -split '[,;]' } | ForEach-Object { $_.Trim() } | Where-Object { $_ }) }

function Import-UiScenario([string]$Path) {
  $s = Import-PowerShellDataFile -LiteralPath $Path
  foreach ($k in 'Id', 'Steps') { if (-not $s.ContainsKey($k)) { throw "Scenario ${Path}: field '$k' missing." } }
  if (-not $s.Title) { $s.Title = $s.Id }
  $a = @($s.Args | Where-Object { $_ })
  if (-not @($a | Where-Object { $_ -match '^--?demo$' }).Count) { $a = @('--demo') + $a }   # never outside demo
  $s.Args = $a
  $s.Requires = @($s.Requires | Where-Object { $null -ne $_ })
  $s.Path = $Path
  $s
}

# ---------- scenarios ----------
$scenarioDir = Join-Path $PSScriptRoot 'scenarios'
$all = @(Get-ChildItem -LiteralPath $scenarioDir -Filter '*.psd1' -ErrorAction SilentlyContinue | Sort-Object Name)
$wanted = Split-List $Scenarios
$files = if (-not $wanted.Count) { $all } else {
  @($wanted | ForEach-Object {
      $w = $_
      if (Test-Path -LiteralPath $w -PathType Leaf) { Get-Item -LiteralPath $w }
      else {
        $f = @($all | Where-Object { $_.BaseName -eq $w -or $_.BaseName -like "$w-*" })
        if (-not $f.Count) { throw "Unknown scenario: $w (see $scenarioDir)." }
        $f
      }
    })
}
if (-not $files.Count) { throw "No scenario in $scenarioDir." }
$plan = @($files | ForEach-Object { Import-UiScenario $_.FullName })

# ---------- exe (Debug x64 build if missing) ----------
if (-not $ExePath) {
  try { $ExePath = Get-DemoAppExe }
  catch {
    if ($SkipBuild) { throw }
    Write-Host 'Debug x64 build missing: building...'
    $dotnet = Join-Path $env:ProgramFiles 'dotnet\dotnet.exe'
    if (-not (Test-Path -LiteralPath $dotnet)) { $dotnet = 'dotnet' }
    Push-Location $root
    try { & $dotnet build xRate.slnx -p:Platform=x64 -p:AppxPackageSigningEnabled=false | Out-Host }
    finally { Pop-Location }
    if ($LASTEXITCODE -ne 0) { throw 'Build failed.' }
    $ExePath = Get-DemoAppExe
  }
}
$ExePath = (Resolve-Path -LiteralPath $ExePath).Path

# ---------- output ----------
if (-not $OutDir) { $OutDir = Join-Path $root ("artifacts\ui\" + (Get-Date -Format 'yyyyMMdd-HHmmss')) }
$OutDir = [IO.Path]::GetFullPath($OutDir)
$shotDir = Join-Path $OutDir 'shots'
New-Item -ItemType Directory -Force -Path $shotDir | Out-Null

Write-Warning 'UI tests: do not touch the PC during the campaign (mouse, keyboard, foreground).'
$real = @(Get-Process -ErrorAction SilentlyContinue | Where-Object { $_.ProcessName -like 'xRate*' })
if ($real) { Write-Warning ("Running xRate instance(s), left untouched: PID " + (($real | ForEach-Object { $_.Id }) -join ', ')) }
Write-Host "Exe : $ExePath"
Write-Host "Output: $OutDir"

$results = New-Object System.Collections.Generic.List[object]
$launched = $false
$cursor0 = Get-UiCursor
$started = Get-Date
try {
  for ($pass = 1; $pass -le $Repeat; $pass++) {
    foreach ($sc in $plan) {
      $sw = [Diagnostics.Stopwatch]::StartNew()
      $r = [pscustomobject][ordered]@{ Pass = $pass; Id = $sc.Id; Title = $sc.Title; Status = $null; Precondition = $null
        Error = $null; Seconds = 0; Args = ($sc.Args -join ' '); ClipboardRestored = $false; Steps = @() }
      Write-Host "[pass $pass] $($sc.Id): $($sc.Title)"
      $steps = New-Object System.Collections.Generic.List[object]
      $pidApp = 0; $clip = $null
      try {
        $r.Precondition = Get-UiPreconditionFailure -Requirements $sc.Requires
        if ($r.Precondition) { Write-Host "    $script:UiSkip : $($r.Precondition)"; continue }
        $clip = Save-UiClipboard
        $ctx = New-UiContext -ScenarioId ("p{0}-{1}" -f $pass, $sc.Id) -Arguments $sc.Args -ShotDir $shotDir
        $launched = $true
        $pidApp = Start-DemoApp -Arguments $sc.Args -ExePath $ExePath
        Write-Host "    PID $pidApp ($($sc.Args -join ' '))"
        $i = 0
        foreach ($step in @($sc.Steps)) {
          $i++
          $t = [Diagnostics.Stopwatch]::StartNew()
          try {
            $o = Invoke-UiTestStep -ProcessId $pidApp -Step $step -Context $ctx
            $sr = New-UiStepResult -Index $i -Step $step -Status $o.Status -Detail $o.Detail -Seconds $t.Elapsed.TotalSeconds -Shot $o.Shot
          } catch {
            $shot = $null
            try { $shot = Save-UiShot -ProcessId $pidApp -Context $ctx -Name "FAIL-step$i" -Popups } catch { Write-Warning "Cannot capture the failure: $($_.Exception.Message)" }
            $sr = New-UiStepResult -Index $i -Step $step -Status $script:UiFail -Detail $_.Exception.Message -Seconds $t.Elapsed.TotalSeconds -Shot $shot
          }
          $steps.Add($sr)
          Write-Host ("    {0,2}. {1,-7} {2}{3}" -f $i, $sr.Status, $sr.Label, $(if ($sr.Detail) { " : $($sr.Detail)" } else { '' }))
          if ($sr.Status -eq $script:UiFail) {
            $left = @($sc.Steps).Count - $i
            if ($left -gt 0) { Write-Host "        ($left following step(s) not played)" }
            break
          }
        }
      } catch {
        $r.Error = $_.Exception.Message
        Write-Warning "$($sc.Id) : $($r.Error)"
      } finally {
        if ($pidApp) { try { Clear-UiTopmost -ProcessId $pidApp } catch { }; Stop-DemoApp -ProcessId $pidApp }
        if ($clip) { $r.ClipboardRestored = Restore-UiClipboard -Snapshot $clip }
        $r.Steps = $steps.ToArray()
        $r.Status = if ($r.Error) { $script:UiFail } else { Get-UiScenarioStatus -Precondition $r.Precondition -Steps $r.Steps }
        $r.Seconds = [math]::Round($sw.Elapsed.TotalSeconds, 1)
        $results.Add($r)
        Write-Host "    => $($r.Status) ($($r.Seconds) s)"
      }
    }
  }
} finally {
  if ($launched) {
    try { Write-Host 'Final relaunch without --lang (Reset-DemoLanguage)...'; Reset-DemoLanguage -ExePath $ExePath }
    catch { Write-Warning "Reset-DemoLanguage failed: $($_.Exception.Message) (relaunch xRate.App.exe --demo)." }
  }
  try { [void][XrUiMouse]::SetCursorPos($cursor0.X, $cursor0.Y) } catch { }
}

$meta = [ordered]@{
  Date = $started.ToString('yyyy-MM-dd HH:mm:ss'); Exe = $ExePath; Passes = $Repeat
  Scenarios = (($plan | ForEach-Object { $_.Id }) -join ', '); Machine = $env:COMPUTERNAME
  Culture = [Globalization.CultureInfo]::CurrentCulture.Name; Duration = ('{0:N0} s' -f ((Get-Date) - $started).TotalSeconds)
}
$count = Write-UiReport -OutDir $OutDir -Results $results.ToArray() -Meta $meta
Write-Host ''
$results | ForEach-Object { 'pass {0}  {1,-24} {2}' -f $_.Pass, $_.Id, $_.Status } | Out-Host
Write-Host "Done: $($count.OK) OK, $($count.FAIL) FAIL, $($count.SKIP) $script:UiSkip. Report: $(Join-Path $OutDir 'report.md')"
if ($count.FAIL) { exit 1 }
exit 0
