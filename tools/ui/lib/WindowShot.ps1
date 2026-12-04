# xRate UI tools: capture of the window of a PID (PrintWindow, CopyFromScreen fallback) + layout.json.
Add-Type -AssemblyName System.Drawing
if (-not ('XrWin' -as [type])) {
  Add-Type -TypeDefinition @'
using System; using System.Collections.Generic; using System.Runtime.InteropServices;
public static class XrWin {
 public delegate bool CB(IntPtr h, IntPtr l);
 public struct RECT { public int L, T, R, B; }
 [DllImport("user32.dll")] static extern bool EnumWindows(CB c, IntPtr l);
 [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint p);
 [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
 [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
 [DllImport("user32.dll")] public static extern bool PrintWindow(IntPtr h, IntPtr dc, uint f);
 [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
 [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
 [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
 [DllImport("user32.dll")] static extern void keybd_event(byte vk, byte scan, uint flags, UIntPtr extra);
 // Foreground despite the Windows lock (window launched from a non-active process): a simulated Alt press
 // unblocks SetForegroundWindow; otherwise the capture shows an inactive (greyed) title bar.
 public static bool Activate(IntPtr h) { if (SetForegroundWindow(h) && GetForegroundWindow() == h) return true; keybd_event(0x12, 0, 0, UIntPtr.Zero); keybd_event(0x12, 0, 2, UIntPtr.Zero); return SetForegroundWindow(h); }
 [DllImport("user32.dll")] public static extern uint GetDpiForWindow(IntPtr h);
 [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h, int attr, out RECT r, int size);
 // Visible frame (without the invisible 8 DIP resize borders); falls back to GetWindowRect.
 public static RECT FrameBounds(IntPtr h) { RECT r; if (DwmGetWindowAttribute(h, 9, out r, 16) != 0) GetWindowRect(h, out r); return r; }
 public static List<IntPtr> Of(uint pid) { var l = new List<IntPtr>(); EnumWindows((h, x) => { uint p; GetWindowThreadProcessId(h, out p); if (p == pid && IsWindowVisible(h)) l.Add(h); return true; }, IntPtr.Zero); return l; }
}
'@
}
[void][XrWin]::SetProcessDPIAware()
. (Join-Path $PSScriptRoot 'Popups.ps1')

function Get-AppWindowHandle {
  # Largest visible window of the PID (> 100 px on each side).
  param([int]$ProcessId)
  $best = [IntPtr]::Zero; $area = 0
  foreach ($h in [XrWin]::Of([uint32]$ProcessId)) {
    $r = New-Object XrWin+RECT; [void][XrWin]::GetWindowRect($h, [ref]$r)
    $w = $r.R - $r.L; $ht = $r.B - $r.T
    if ($w -gt 100 -and $ht -gt 100 -and ($w * $ht) -gt $area) { $best = $h; $area = $w * $ht }
  }
  $best
}

function Test-BitmapBlank {
  # True if the 64 samples are all transparent or all identical (PrintWindow failed).
  param([System.Drawing.Bitmap]$Bitmap)
  $seen = @{}
  for ($i = 1; $i -le 8; $i++) { for ($j = 1; $j -le 8; $j++) {
    $c = $Bitmap.GetPixel([int]($Bitmap.Width * $i / 9), [int]($Bitmap.Height * $j / 9))
    if ($c.A -gt 0) { $seen[$c.ToArgb()] = 1 }
  } }
  $seen.Count -le 1
}

function Save-WindowShot {
  # Captures the window of the PID to -Out (PNG), cropped to the visible frame (DWM), and updates layout.json
  # (one entry per capture, in the output folder). -IncludePopups adds the flyouts (separate windows,
  # captured with PrintWindow then composed with rounded corners and shadow: see Popups.ps1).
  param([Parameter(Mandatory)][int]$ProcessId, [Parameter(Mandatory)][string]$Out,
        [IntPtr]$Handle = [IntPtr]::Zero, [switch]$ForceScreen, [switch]$IncludePopups, [string]$LayoutPath)
  if ($Handle -eq [IntPtr]::Zero) { $Handle = Get-AppWindowHandle -ProcessId $ProcessId }
  if ($Handle -eq [IntPtr]::Zero) { throw "No visible window for PID $ProcessId." }
  $Out = [IO.Path]::GetFullPath($Out)
  $r = New-Object XrWin+RECT; [void][XrWin]::GetWindowRect($Handle, [ref]$r)
  $f = [XrWin]::FrameBounds($Handle)
  $fw = $f.R - $f.L; $fh = $f.B - $f.T
  New-Item -ItemType Directory -Force -Path (Split-Path -Parent $Out) | Out-Null
  $dpi = [XrWin]::GetDpiForWindow($Handle); if ($dpi -le 0) { $dpi = 96 }
  $scale = $dpi / 96.0
  $method = 'PrintWindow'
  $bmp = New-Object System.Drawing.Bitmap $fw, $fh, ([System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
  $ok = $false
  if (-not $ForceScreen) {
    $full = New-Object System.Drawing.Bitmap ($r.R - $r.L), ($r.B - $r.T), ([System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [System.Drawing.Graphics]::FromImage($full); $dc = $g.GetHdc()
    [void][XrWin]::PrintWindow($Handle, $dc, 2)   # PW_RENDERFULLCONTENT
    $g.ReleaseHdc($dc); $g.Dispose()
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.DrawImage($full, [System.Drawing.Rectangle]::new(0, 0, $fw, $fh), [System.Drawing.Rectangle]::new($f.L - $r.L, $f.T - $r.T, $fw, $fh), [System.Drawing.GraphicsUnit]::Pixel)
    $g.Dispose(); $full.Dispose()
    $ok = -not (Test-BitmapBlank $bmp)
  }
  if (-not $ok) {
    # fallback: screen copy (needs an interactive foreground desktop; popups are included automatically)
    $method = 'CopyFromScreen'
    [void][XrWin]::Activate($Handle); Start-Sleep -Milliseconds 400
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.Clear([System.Drawing.Color]::Transparent)
    $g.CopyFromScreen($f.L, $f.T, 0, 0, (New-Object System.Drawing.Size $fw, $fh)); $g.Dispose()
  }
  if ($IncludePopups -and $method -eq 'PrintWindow') {
    $popups = Add-PopupsToBitmap -Bitmap $bmp -ProcessId $ProcessId -MainHandle $Handle -FrameLeft $f.L -FrameTop $f.T -Scale $scale
    if ($popups) { $method = "PrintWindow+$popups popup(s)" }
  }
  if ($method -like 'PrintWindow*') { Set-BitmapCornersTransparent -Bitmap $bmp -Radius ([int][math]::Round(8 * $scale)) }
  $bmp.Save($Out, [System.Drawing.Imaging.ImageFormat]::Png); $bmp.Dispose()
  $name = Split-Path -Leaf $Out
  $layout = [ordered]@{ file = $name; widthPx = $fw; heightPx = $fh; dpi = [int]$dpi; scale = [math]::Round($scale, 4); method = $method }
  if (-not $LayoutPath) { $LayoutPath = Join-Path (Split-Path -Parent $Out) 'layout.json' }
  $all = [ordered]@{}
  if (Test-Path $LayoutPath) { (Get-Content $LayoutPath -Raw | ConvertFrom-Json).PSObject.Properties | ForEach-Object { $all[$_.Name] = $_.Value } }
  $all[$name] = $layout
  $all | ConvertTo-Json -Depth 4 | Set-Content -Path $LayoutPath -Encoding UTF8
  [pscustomobject]$layout
}
