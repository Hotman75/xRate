# xRate UI tests: mouse (hovering an element). To be dot-sourced, after Window.ps1 and Read.ps1.
# WinUI hover is only taken into account if the window is active and the cursor really moves:
# TOPMOST window + SetForegroundWindow, then a two-step approach with mouse_event.
if (-not ('XrUiMouse' -as [type])) {
  Add-Type -TypeDefinition @'
using System; using System.Runtime.InteropServices;
public static class XrUiMouse {
 [DllImport("user32.dll")] public static extern bool SetCursorPos(int x, int y);
 [DllImport("user32.dll")] public static extern void mouse_event(uint flags, int dx, int dy, uint data, UIntPtr extra);
 [StructLayout(LayoutKind.Sequential)] public struct POINT { public int X, Y; }
 [DllImport("user32.dll")] public static extern bool GetCursorPos(out POINT p);
}
'@
}

function Get-UiCursor {
  $p = New-Object XrUiMouse+POINT; [void][XrUiMouse]::GetCursorPos([ref]$p); $p
}

function Move-UiMouse {
  # Moves the cursor to (X, Y) screen pixels with a real relative movement (MOUSEEVENTF_MOVE) before and after.
  param([Parameter(Mandatory)][int]$X, [Parameter(Mandatory)][int]$Y)
  [void][XrUiMouse]::SetCursorPos($X - 4, $Y); Start-Sleep -Milliseconds 120
  [XrUiMouse]::mouse_event(1, 2, 0, 0, [UIntPtr]::Zero)
  [void][XrUiMouse]::SetCursorPos($X, $Y)
  [XrUiMouse]::mouse_event(1, 1, 0, 0, [UIntPtr]::Zero)
  [XrUiMouse]::mouse_event(1, -1, 0, 0, [UIntPtr]::Zero)
}

function Invoke-UiHover {
  # Hovers the element (Id, Within, Raw) at the relative point (FracX, FracY) of its rectangle. Returns the screen point.
  param([Parameter(Mandatory)][int]$ProcessId, [Parameter(Mandatory)][string]$Id, [string]$Within, [switch]$Raw,
        [double]$FracX = 0.5, [double]$FracY = 0.5, [int]$SettleMs = 300)
  Set-UiForeground -ProcessId $ProcessId -Topmost
  $e = Wait-UiTarget -ProcessId $ProcessId -Id $Id -Within $Within -Raw:$Raw
  $b = $e.Current.BoundingRectangle
  if ($b.IsEmpty -or [double]::IsInfinity($b.Width)) { throw "Element '$Id' has no rectangle (off-screen): cannot hover." }
  $x = [int]($b.X + $b.Width * $FracX); $y = [int]($b.Y + $b.Height * $FracY)
  Move-UiMouse -X $x -Y $y
  Start-Sleep -Milliseconds $SettleMs
  [pscustomobject]@{ X = $x; Y = $y }
}

# --- Synthetic input (SendInput): press/release, wheel, Ctrl key. Verbs drag, wheel, doubleclick. ---
if (-not ('XrUiInput' -as [type])) {
  Add-Type -TypeDefinition @'
using System; using System.Runtime.InteropServices;
public static class XrUiInput {
 [StructLayout(LayoutKind.Sequential)] public struct MOUSEINPUT { public int dx, dy; public uint mouseData, dwFlags, time; public UIntPtr dwExtraInfo; }
 [StructLayout(LayoutKind.Sequential)] public struct KEYBDINPUT { public ushort wVk, wScan; public uint dwFlags, time; public UIntPtr dwExtraInfo; }
 [StructLayout(LayoutKind.Explicit)] public struct INPUTUNION { [FieldOffset(0)] public MOUSEINPUT mi; [FieldOffset(0)] public KEYBDINPUT ki; }
 [StructLayout(LayoutKind.Sequential)] public struct INPUT { public uint type; public INPUTUNION u; }
 [DllImport("user32.dll", SetLastError = true)] static extern uint SendInput(uint n, INPUT[] inputs, int size);
 static void Send(INPUT i) {
  if (SendInput(1, new INPUT[] { i }, Marshal.SizeOf(typeof(INPUT))) != 1) throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
 }
 public static void Mouse(uint flags, int data) {
  INPUT i = new INPUT(); i.type = 0; i.u.mi.dwFlags = flags; i.u.mi.mouseData = unchecked((uint)data); Send(i);
 }
 public static void Key(ushort vk, bool up) {
  INPUT i = new INPUT(); i.type = 1; i.u.ki.wVk = vk; i.u.ki.dwFlags = up ? 2u : 0u; Send(i);
 }
}
'@
}

$script:XrLeftDown = 0x0002; $script:XrLeftUp = 0x0004; $script:XrWheel = 0x0800; $script:XrVkControl = 0x11

function Get-UiElementPoint {
  # Screen point (fractions FracX, FracY of the rectangle) of the element (Id, Within, Raw), window in the foreground.
  param([Parameter(Mandatory)][int]$ProcessId, [Parameter(Mandatory)][string]$Id, [string]$Within, [switch]$Raw,
        [double]$FracX = 0.5, [double]$FracY = 0.5)
  Set-UiForeground -ProcessId $ProcessId -Topmost
  $e = Wait-UiTarget -ProcessId $ProcessId -Id $Id -Within $Within -Raw:$Raw
  $b = $e.Current.BoundingRectangle
  if ($b.IsEmpty -or [double]::IsInfinity($b.Width)) { throw "Element '$Id' has no rectangle (off-screen): cannot perform the mouse action." }
  [pscustomobject]@{ X = [int]($b.X + $b.Width * $FracX); Y = [int]($b.Y + $b.Height * $FracY) }
}

function Invoke-UiDrag {
  # Left press at (FromX, FromY), progressive move (Steps steps, StepMs pause) to (ToX, ToY), release.
  # Fractions of the element rectangle. The button is always released, even on error.
  param([Parameter(Mandatory)][int]$ProcessId, [Parameter(Mandatory)][string]$Id, [string]$Within, [switch]$Raw,
        [double]$FromX = 0.5, [double]$FromY = 0.5, [double]$ToX = 0.5, [double]$ToY = 0.5,
        [ValidateRange(1, 200)][int]$Steps = 12, [int]$StepMs = 15, [int]$SettleMs = 300)
  $a = Get-UiElementPoint -ProcessId $ProcessId -Id $Id -Within $Within -Raw:$Raw -FracX $FromX -FracY $FromY
  $b = Get-UiElementPoint -ProcessId $ProcessId -Id $Id -Within $Within -Raw:$Raw -FracX $ToX -FracY $ToY
  Move-UiMouse -X $a.X -Y $a.Y
  Start-Sleep -Milliseconds 100
  $down = $false
  try {
    [XrUiInput]::Mouse($script:XrLeftDown, 0); $down = $true
    Start-Sleep -Milliseconds 80
    for ($i = 1; $i -le $Steps; $i++) {
      $x = [int][math]::Round($a.X + ($b.X - $a.X) * $i / $Steps); $y = [int][math]::Round($a.Y + ($b.Y - $a.Y) * $i / $Steps)
      # Real relative MOVE: SetCursorPos + MOVE without delta does not produce a PointerMoved with the button down (XAML).
      # Delta recomputed from the current position at each step: pointer acceleration does not cause drift.
      $cur = Get-UiCursor
      [XrUiMouse]::mouse_event(1, $x - $cur.X, $y - $cur.Y, 0, [UIntPtr]::Zero)
      Start-Sleep -Milliseconds $StepMs
    }
    Start-Sleep -Milliseconds 80
  }
  finally { if ($down) { [XrUiInput]::Mouse($script:XrLeftUp, 0) } }
  Start-Sleep -Milliseconds $SettleMs
  [pscustomobject]@{ FromX = $a.X; FromY = $a.Y; ToX = $b.X; ToY = $b.Y }
}

function Invoke-UiWheel {
  # Wheel clicks (positive = forward) over the element; -Ctrl holds VK_CONTROL (released even on error).
  param([Parameter(Mandatory)][int]$ProcessId, [Parameter(Mandatory)][string]$Id, [string]$Within, [switch]$Raw,
        [double]$FracX = 0.5, [double]$FracY = 0.5, [Parameter(Mandatory)][int]$Clicks, [switch]$Ctrl,
        [int]$StepMs = 60, [int]$SettleMs = 300)
  $p = Get-UiElementPoint -ProcessId $ProcessId -Id $Id -Within $Within -Raw:$Raw -FracX $FracX -FracY $FracY
  Move-UiMouse -X $p.X -Y $p.Y
  Start-Sleep -Milliseconds 150
  $ctrlDown = $false
  try {
    if ($Ctrl) { [XrUiInput]::Key($script:XrVkControl, $false); $ctrlDown = $true; Start-Sleep -Milliseconds 50 }
    $dir = if ($Clicks -ge 0) { 120 } else { -120 }
    for ($i = 0; $i -lt [math]::Abs($Clicks); $i++) { [XrUiInput]::Mouse($script:XrWheel, $dir); Start-Sleep -Milliseconds $StepMs }
  }
  finally { if ($ctrlDown) { [XrUiInput]::Key($script:XrVkControl, $true) } }
  Start-Sleep -Milliseconds $SettleMs
  [pscustomobject]@{ X = $p.X; Y = $p.Y }
}

function Invoke-UiDoubleClick {
  # Left double-click at the (FracX, FracY) point of the element; the interval stays below the system double-click time.
  param([Parameter(Mandatory)][int]$ProcessId, [Parameter(Mandatory)][string]$Id, [string]$Within, [switch]$Raw,
        [double]$FracX = 0.5, [double]$FracY = 0.5, [int]$SettleMs = 400)
  $p = Get-UiElementPoint -ProcessId $ProcessId -Id $Id -Within $Within -Raw:$Raw -FracX $FracX -FracY $FracY
  Move-UiMouse -X $p.X -Y $p.Y
  Start-Sleep -Milliseconds 150
  for ($i = 0; $i -lt 2; $i++) {
    [XrUiInput]::Mouse($script:XrLeftDown, 0); Start-Sleep -Milliseconds 40
    [XrUiInput]::Mouse($script:XrLeftUp, 0); Start-Sleep -Milliseconds 60
  }
  Start-Sleep -Milliseconds $SettleMs
  [pscustomobject]@{ X = $p.X; Y = $p.Y }
}

function Invoke-UiClick {
  # Single left click at the (FracX, FracY) point of the element; the field takes focus by pointer (FocusState.Pointer).
  param([Parameter(Mandatory)][int]$ProcessId, [Parameter(Mandatory)][string]$Id, [string]$Within, [switch]$Raw,
        [double]$FracX = 0.5, [double]$FracY = 0.5, [int]$SettleMs = 400)
  $p = Get-UiElementPoint -ProcessId $ProcessId -Id $Id -Within $Within -Raw:$Raw -FracX $FracX -FracY $FracY
  Move-UiMouse -X $p.X -Y $p.Y
  Start-Sleep -Milliseconds 150
  [XrUiInput]::Mouse($script:XrLeftDown, 0); Start-Sleep -Milliseconds 40
  [XrUiInput]::Mouse($script:XrLeftUp, 0)
  Start-Sleep -Milliseconds $SettleMs
  [pscustomobject]@{ X = $p.X; Y = $p.Y }
}
