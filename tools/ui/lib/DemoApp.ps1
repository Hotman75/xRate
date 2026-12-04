# xRate UI tools: starting and stopping the app in demo mode. To be dot-sourced.
# Rules: stop by PID only (never by name); final relaunch without --lang (see Reset-DemoLanguage).

function Get-DemoAppExe {
  # Debug x64 build exe (self-contained, WindowsAppSDKSelfContained); can be overridden with -ExePath.
  $root = Resolve-Path (Join-Path $PSScriptRoot '..\..\..')
  $dir = Join-Path $root 'src\xRate.App\bin\x64\Debug'
  $exe = Get-ChildItem $dir -Recurse -Filter 'xRate.App.exe' -ErrorAction SilentlyContinue |
    Sort-Object LastWriteTime -Descending | Select-Object -First 1
  if (-not $exe) { throw "xRate.App.exe not found under ${dir}: run the Debug x64 build." }
  $exe.FullName
}

function Start-DemoApp {
  # -Arguments: full array (e.g. '--demo','--lang=fr-FR','--theme=light'). Returns the PID.
  param([string[]]$Arguments = @('--demo'), [string]$ExePath, [int]$TimeoutSeconds = 40)
  if (-not $ExePath) { $ExePath = Get-DemoAppExe }
  $p = Start-Process -FilePath $ExePath -ArgumentList $Arguments -PassThru
  $deadline = [DateTime]::UtcNow.AddSeconds($TimeoutSeconds)
  while ([DateTime]::UtcNow -lt $deadline) {
    $p.Refresh()
    if ($p.HasExited) { throw "The app exited (code $($p.ExitCode)) before showing its window." }
    if ($p.MainWindowHandle -ne [IntPtr]::Zero) {
      Start-Sleep -Milliseconds 1500   # lets the first render finish (chart, flags)
      return $p.Id
    }
    Start-Sleep -Milliseconds 250
  }
  Stop-DemoApp -ProcessId $p.Id
  throw "Main window did not appear within $TimeoutSeconds s (PID $($p.Id))."
}

function Stop-DemoApp {
  # Stop by PID only.
  param([Parameter(Mandatory)][int]$ProcessId, [int]$TimeoutSeconds = 10)
  $p = Get-Process -Id $ProcessId -ErrorAction SilentlyContinue
  if (-not $p) { return }
  [void]$p.CloseMainWindow()
  if (-not $p.WaitForExit($TimeoutSeconds * 1000)) { Stop-Process -Id $ProcessId -Force -ErrorAction SilentlyContinue }
}

function Reset-DemoLanguage {
  # Final relaunch without --lang: the demo overwrites PrimaryLanguageOverride; a demo without --lang resets it to the default.
  param([string]$ExePath)
  $id = Start-DemoApp -Arguments @('--demo') -ExePath $ExePath
  Stop-DemoApp -ProcessId $id
}
