# xRate UI tests : fenetre de l'app (premier plan, TOPMOST, taille en DIP, rectangle). A charger par dot-sourcing,
# apres tools/store/lib/WindowShot.ps1 (type XrWin, Get-AppWindowHandle, processus DPI-aware).
if (-not ('XrUiWin' -as [type])) {
  Add-Type -TypeDefinition @'
using System; using System.Runtime.InteropServices;
public static class XrUiWin {
 [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint flags);
 [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
 [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
 [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr h, int cmd);
 [DllImport("user32.dll")] public static extern bool IsIconic(IntPtr h);
}
'@
}

$script:HWND_TOPMOST = [IntPtr](-1)
$script:HWND_NOTOPMOST = [IntPtr](-2)
$script:SWP_NOSIZE = 0x0001; $script:SWP_NOMOVE = 0x0002; $script:SWP_NOZORDER = 0x0004; $script:SWP_NOACTIVATE = 0x0010

function Get-UiWindow {
  # Fenetre principale du PID (la plus grande visible) ; attend qu'elle existe.
  param([Parameter(Mandatory)][int]$ProcessId, [int]$TimeoutSeconds = 10)
  $deadline = [DateTime]::UtcNow.AddSeconds($TimeoutSeconds)
  do {
    $h = Get-AppWindowHandle -ProcessId $ProcessId
    if ($h -ne [IntPtr]::Zero) { return $h }
    Start-Sleep -Milliseconds 200
  } while ([DateTime]::UtcNow -lt $deadline)
  throw "Aucune fenetre visible pour le PID $ProcessId."
}

function Get-UiWindowRect {
  # Cadre visible (DWM) en pixels ecran : objet Left/Top/Right/Bottom/Width/Height.
  param([Parameter(Mandatory)][int]$ProcessId)
  $f = [XrWin]::FrameBounds((Get-UiWindow -ProcessId $ProcessId))
  [pscustomobject]@{ Left = $f.L; Top = $f.T; Right = $f.R; Bottom = $f.B; Width = $f.R - $f.L; Height = $f.B - $f.T }
}

function Get-UiWindowScale {
  param([Parameter(Mandatory)][int]$ProcessId)
  $dpi = [XrWin]::GetDpiForWindow((Get-UiWindow -ProcessId $ProcessId)); if ($dpi -le 0) { $dpi = 96 }
  $dpi / 96.0
}

function Set-UiForeground {
  # Premier plan, TOPMOST (le survol et le clavier exigent une fenetre active et non recouverte, cf. sonde T0.2).
  param([Parameter(Mandatory)][int]$ProcessId, [switch]$Topmost, [int]$SettleMs = 400)
  $h = Get-UiWindow -ProcessId $ProcessId
  if ([XrUiWin]::IsIconic($h)) { [void][XrUiWin]::ShowWindow($h, 9) }   # SW_RESTORE
  if ($Topmost) { [void][XrUiWin]::SetWindowPos($h, $script:HWND_TOPMOST, 0, 0, 0, 0, $script:SWP_NOMOVE -bor $script:SWP_NOSIZE) }
  [void][XrUiWin]::SetForegroundWindow($h)
  Start-Sleep -Milliseconds $SettleMs
}

function Clear-UiTopmost {
  param([Parameter(Mandatory)][int]$ProcessId)
  $h = Get-AppWindowHandle -ProcessId $ProcessId
  if ($h -ne [IntPtr]::Zero) { [void][XrUiWin]::SetWindowPos($h, $script:HWND_NOTOPMOST, 0, 0, 0, 0, $script:SWP_NOMOVE -bor $script:SWP_NOSIZE -bor $script:SWP_NOACTIVATE) }
}

function Set-UiWindowSize {
  # Taille en DIP (pixels logiques, convertis avec le DPI de la fenetre). L'app impose son minimum : on attend que la
  # taille se stabilise, puis on renvoie la taille obtenue (DIP arrondis).
  param([Parameter(Mandatory)][int]$ProcessId, [Parameter(Mandatory)][double]$Width, [Parameter(Mandatory)][double]$Height, [int]$TimeoutSeconds = 5)
  $h = Get-UiWindow -ProcessId $ProcessId
  $scale = Get-UiWindowScale -ProcessId $ProcessId
  [void][XrUiWin]::SetWindowPos($h, [IntPtr]::Zero, 0, 0, [int][math]::Round($Width * $scale), [int][math]::Round($Height * $scale),
    $script:SWP_NOMOVE -bor $script:SWP_NOZORDER -bor $script:SWP_NOACTIVATE)
  $last = $null; $stable = 0
  $deadline = [DateTime]::UtcNow.AddSeconds($TimeoutSeconds)
  while ([DateTime]::UtcNow -lt $deadline) {
    Start-Sleep -Milliseconds 200
    $r = Get-UiWindowRect -ProcessId $ProcessId
    $cur = "$($r.Width)x$($r.Height)"
    if ($cur -eq $last) { $stable++; if ($stable -ge 2) { break } } else { $stable = 0; $last = $cur }
  }
  $r = Get-UiWindowRect -ProcessId $ProcessId
  [pscustomobject]@{ Width = [int][math]::Round($r.Width / $scale); Height = [int][math]::Round($r.Height / $scale) }
}
