# xRate UI tests : souris (survol d'un element). A charger par dot-sourcing, apres Window.ps1 et Read.ps1.
# Le survol WinUI n'est pris en compte que si la fenetre est active et que le curseur bouge reellement :
# fenetre TOPMOST + SetForegroundWindow, puis approche en deux temps avec mouse_event (cf. _probe_p10/probe4.ps1).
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
  # Deplace le curseur en (X, Y) pixels ecran avec un vrai mouvement relatif (MOUSEEVENTF_MOVE) avant et apres.
  param([Parameter(Mandatory)][int]$X, [Parameter(Mandatory)][int]$Y)
  [void][XrUiMouse]::SetCursorPos($X - 4, $Y); Start-Sleep -Milliseconds 120
  [XrUiMouse]::mouse_event(1, 2, 0, 0, [UIntPtr]::Zero)
  [void][XrUiMouse]::SetCursorPos($X, $Y)
  [XrUiMouse]::mouse_event(1, 1, 0, 0, [UIntPtr]::Zero)
  [XrUiMouse]::mouse_event(1, -1, 0, 0, [UIntPtr]::Zero)
}

function Invoke-UiHover {
  # Survole l'element (Id, Within, Raw) au point relatif (FracX, FracY) de son rectangle. Renvoie le point ecran.
  param([Parameter(Mandatory)][int]$ProcessId, [Parameter(Mandatory)][string]$Id, [string]$Within, [switch]$Raw,
        [double]$FracX = 0.5, [double]$FracY = 0.5, [int]$SettleMs = 300)
  Set-UiForeground -ProcessId $ProcessId -Topmost
  $e = Wait-UiTarget -ProcessId $ProcessId -Id $Id -Within $Within -Raw:$Raw
  $b = $e.Current.BoundingRectangle
  if ($b.IsEmpty -or [double]::IsInfinity($b.Width)) { throw "Element '$Id' sans rectangle (hors ecran) : survol impossible." }
  $x = [int]($b.X + $b.Width * $FracX); $y = [int]($b.Y + $b.Height * $FracY)
  Move-UiMouse -X $x -Y $y
  Start-Sleep -Milliseconds $SettleMs
  [pscustomobject]@{ X = $x; Y = $y }
}
