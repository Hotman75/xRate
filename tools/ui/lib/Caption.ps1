# xRate UI tests: title bar input regions. To be loaded after Assert.ps1 and Window.ps1.
# WinUI covers the title bar with an "InputNonClientPointerSource" child window; a Passthrough region is a hole in its
# window region. The hole must be on our title bar button, never on a system caption button (which then ignores the mouse).
if (-not ('XrUiCaption' -as [type])) {
  Add-Type -TypeDefinition @'
using System; using System.Runtime.InteropServices;
public static class XrUiCaption {
 [StructLayout(LayoutKind.Sequential)] struct RECT { public int L, T, R, B; }
 [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindowExW(IntPtr parent, IntPtr after, string cls, string title);
 [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out RECT r);
 [DllImport("user32.dll")] static extern int GetWindowRgn(IntPtr h, IntPtr rgn);
 [DllImport("gdi32.dll")] static extern IntPtr CreateRectRgn(int l, int t, int r, int b);
 [DllImport("gdi32.dll")] static extern bool PtInRegion(IntPtr rgn, int x, int y);
 [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr o);
 // True if the screen point falls in a hole of the title bar input window.
 public static bool IsHole(IntPtr main, int x, int y) {
  IntPtr h = FindWindowExW(main, IntPtr.Zero, "InputNonClientPointerSource", null);
  if (h == IntPtr.Zero) throw new InvalidOperationException("InputNonClientPointerSource window not found");
  RECT r; GetWindowRect(h, out r);
  IntPtr rgn = CreateRectRgn(0, 0, 0, 0);
  try { return GetWindowRgn(h, rgn) != 0 && !PtInRegion(rgn, x - r.L, y - r.T); }
  finally { DeleteObject(rgn); }
 }
}
'@
}

function Assert-UiCaptionHole {
  # The center of -Target is a hole of the title bar input window; the centers of the system caption buttons are not.
  param([int]$ProcessId, [hashtable]$Target, [double]$TimeoutSeconds = $script:UiDefaultTimeout)
  $r = Wait-UiCondition -TimeoutSeconds $TimeoutSeconds -Probe {
    $h = Get-UiWindow -ProcessId $ProcessId
    $wrong = @(foreach ($t in @($Target, @{ Id = 'Minimize' }, @{ Id = 'Close' })) {
      $b = Get-UiRect -ProcessId $ProcessId -Target $t
      $hole = [XrUiCaption]::IsHole($h, [int]($b.Left + $b.Width / 2), [int]($b.Top + $b.Height / 2))
      if ($hole -ne ($t.Id -eq $Target.Id)) { "$($t.Id) $(if ($hole) { 'is covered by the passthrough region' } else { 'is not in the passthrough region' })" }
    })
    [pscustomobject]@{ Ok = $wrong.Count -eq 0; Detail = $wrong -join ', ' }
  }
  if (-not $r.Ok) { throw "assert-caption-hole : $($r.Detail)." }
}
