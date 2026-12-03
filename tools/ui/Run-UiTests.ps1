# Campagne de tests d'interface xRate (docs/v2/PHASE10.md §2 10.1 et §12) : pour chaque scenario de tools/ui/scenarios,
# lance l'app EN MODE DEMO, joue les etapes UI Automation (actions et assertions), capture la fenetre a chaque KO,
# arrete l'app par PID, puis ecrit report.md et report.json.
#
# Usage : pwsh tools/ui/Run-UiTests.ps1                                  (tous les scenarios, exe Debug x64)
#         pwsh tools/ui/Run-UiTests.ps1 -Scenarios 00-smoke -Repeat 3
#         pwsh tools/ui/Run-UiTests.ps1 -ExePath <publication trimee>\xRate.App.exe -OutDir artifacts/ui/trim
# Sorties : artifacts/ui/<horodatage>/report.md, report.json, shots/*.png. Code de sortie 1 des qu'un KO.
#
# ATTENTION : l'app est lancee puis arretee PAR PID uniquement ; une instance reelle de xRate n'est jamais touchee
# (la demo est une instance distincte, preferences en memoire). Ne pas utiliser le PC pendant la campagne (souris,
# clavier, fenetre au premier plan). La campagne finit par Reset-DemoLanguage (relance sans --lang).
param(
  [string[]]$Scenarios,
  [string]$ExePath,
  [string]$OutDir,
  [ValidateRange(1, 100)][int]$Repeat = 1,
  [switch]$SkipBuild      # ne pas lancer le build Debug x64 si l'exe manque (echec a la place)
)
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
$store = Join-Path $root 'tools\store\lib'
. (Join-Path $store 'DemoApp.ps1')
. (Join-Path $store 'Uia.ps1')
. (Join-Path $store 'WindowShot.ps1')
. (Join-Path $store 'Steps.ps1')
foreach ($lib in 'Read', 'Window', 'Mouse', 'Hotkey', 'Assert', 'Layout', 'Report', 'TestSteps') { . (Join-Path $PSScriptRoot "lib\$lib.ps1") }

# "-Scenarios a,b" via pwsh -File arrive en une seule chaine : on decoupe soi-meme.
function Split-List([string[]]$Values) { @($Values | ForEach-Object { $_ -split '[,;]' } | ForEach-Object { $_.Trim() } | Where-Object { $_ }) }

function Import-UiScenario([string]$Path) {
  $s = Import-PowerShellDataFile -LiteralPath $Path
  foreach ($k in 'Id', 'Steps') { if (-not $s.ContainsKey($k)) { throw "Scenario $Path : champ '$k' manquant." } }
  if (-not $s.Title) { $s.Title = $s.Id }
  $a = @($s.Args | Where-Object { $_ })
  if (-not @($a | Where-Object { $_ -match '^--?demo$' }).Count) { $a = @('--demo') + $a }   # jamais hors demo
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
        if (-not $f.Count) { throw "Scenario inconnu : $w (voir $scenarioDir)." }
        $f
      }
    })
}
if (-not $files.Count) { throw "Aucun scenario dans $scenarioDir." }
$plan = @($files | ForEach-Object { Import-UiScenario $_.FullName })

# ---------- exe (build Debug x64 si absent) ----------
if (-not $ExePath) {
  try { $ExePath = Get-DemoAppExe }
  catch {
    if ($SkipBuild) { throw }
    Write-Host 'Build Debug x64 absent : build en cours...'
    $dotnet = Join-Path $env:ProgramFiles 'dotnet\dotnet.exe'
    if (-not (Test-Path -LiteralPath $dotnet)) { $dotnet = 'dotnet' }
    Push-Location $root
    try { & $dotnet build xRate.slnx -p:Platform=x64 -p:AppxPackageSigningEnabled=false | Out-Host }
    finally { Pop-Location }
    if ($LASTEXITCODE -ne 0) { throw 'Build en echec.' }
    $ExePath = Get-DemoAppExe
  }
}
$ExePath = (Resolve-Path -LiteralPath $ExePath).Path

# ---------- sorties ----------
if (-not $OutDir) { $OutDir = Join-Path $root ("artifacts\ui\" + (Get-Date -Format 'yyyyMMdd-HHmmss')) }
$OutDir = [IO.Path]::GetFullPath($OutDir)
$shotDir = Join-Path $OutDir 'shots'
New-Item -ItemType Directory -Force -Path $shotDir | Out-Null

Write-Warning 'Tests d''interface : ne touchez pas au PC pendant la campagne (souris, clavier, premier plan).'
$real = @(Get-Process -ErrorAction SilentlyContinue | Where-Object { $_.ProcessName -like 'xRate*' })
if ($real) { Write-Warning ("Instance(s) xRate en cours, laissee(s) intacte(s) : PID " + (($real | ForEach-Object { $_.Id }) -join ', ')) }
Write-Host "Exe : $ExePath"
Write-Host "Sorties : $OutDir"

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
      Write-Host "[passe $pass] $($sc.Id) : $($sc.Title)"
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
            try { $shot = Save-UiShot -ProcessId $pidApp -Context $ctx -Name "KO-etape$i" -Popups } catch { Write-Warning "Capture du KO impossible : $($_.Exception.Message)" }
            $sr = New-UiStepResult -Index $i -Step $step -Status $script:UiKo -Detail $_.Exception.Message -Seconds $t.Elapsed.TotalSeconds -Shot $shot
          }
          $steps.Add($sr)
          Write-Host ("    {0,2}. {1,-7} {2}{3}" -f $i, $sr.Status, $sr.Label, $(if ($sr.Detail) { " : $($sr.Detail)" } else { '' }))
          if ($sr.Status -eq $script:UiKo) {
            $left = @($sc.Steps).Count - $i
            if ($left -gt 0) { Write-Host "        ($left etape(s) suivante(s) non jouee(s))" }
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
        $r.Status = if ($r.Error) { $script:UiKo } else { Get-UiScenarioStatus -Precondition $r.Precondition -Steps $r.Steps }
        $r.Seconds = [math]::Round($sw.Elapsed.TotalSeconds, 1)
        $results.Add($r)
        Write-Host "    => $($r.Status) ($($r.Seconds) s)"
      }
    }
  }
} finally {
  if ($launched) {
    try { Write-Host 'Relance finale sans --lang (Reset-DemoLanguage)...'; Reset-DemoLanguage -ExePath $ExePath }
    catch { Write-Warning "Reset-DemoLanguage a echoue : $($_.Exception.Message) (relancer xRate.App.exe --demo)." }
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
$results | ForEach-Object { 'passe {0}  {1,-24} {2}' -f $_.Pass, $_.Id, $_.Status } | Out-Host
Write-Host "Termine : $($count.OK) OK, $($count.KO) KO, $($count.SKIP) $script:UiSkip. Rapport : $(Join-Path $OutDir 'report.md')"
if ($count.KO) { exit 1 }
exit 0
