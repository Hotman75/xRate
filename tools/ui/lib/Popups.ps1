# xRate UI tools: composition of the flyouts (separate windows) onto the capture of the main window.
# PrintWindow renders neither the transparency nor the shadow of a popup (black background around the card): the card is detected,
# then redrawn with rounded (anti-aliased) corners and a soft shadow. Loaded by WindowShot.ps1 (after XrWin).
Add-Type -AssemblyName System.Drawing

function New-RoundedPath {
  param([single]$X, [single]$Y, [single]$W, [single]$H, [single]$Radius)
  $p = New-Object System.Drawing.Drawing2D.GraphicsPath
  $d = [math]::Min($Radius * 2, [math]::Min($W, $H))
  $p.AddArc($X, $Y, $d, $d, 180, 90); $p.AddArc($X + $W - $d, $Y, $d, $d, 270, 90)
  $p.AddArc($X + $W - $d, $Y + $H - $d, $d, $d, 0, 90); $p.AddArc($X, $Y + $H - $d, $d, $d, 90, 90)
  $p.CloseFigure(); $p
}

function Find-PopupCard {
  # Card rectangle (non-black pixels) of a popup bitmap, by scanning from the edges along the median axes.
  param([System.Drawing.Bitmap]$Bitmap)
  $w = $Bitmap.Width; $h = $Bitmap.Height; $mx = [int]($w / 2); $my = [int]($h / 2)
  $lit = { param($x, $y) $c = $Bitmap.GetPixel($x, $y); ($c.R + $c.G + $c.B) -gt 0 }
  $l = 0; while ($l -lt $w -and -not (& $lit $l $my)) { $l++ }
  $r = $w - 1; while ($r -gt $l -and -not (& $lit $r $my)) { $r-- }
  $t = 0; while ($t -lt $h -and -not (& $lit $mx $t)) { $t++ }
  $b = $h - 1; while ($b -gt $t -and -not (& $lit $mx $b)) { $b-- }
  if ($r - $l -lt 20 -or $b - $t -lt 20) { return $null }
  [System.Drawing.Rectangle]::new($l, $t, $r - $l + 1, $b - $t + 1)
}

function Add-PopupsToBitmap {
  # Draws onto -Bitmap (frame of the main window, origin -FrameLeft/-FrameTop in screen coordinates) every
  # other visible window of the PID. Returns the number of composed popups.
  param([System.Drawing.Bitmap]$Bitmap, [int]$ProcessId, [IntPtr]$MainHandle, [int]$FrameLeft, [int]$FrameTop, [double]$Scale = 1.5)
  $count = 0
  $g = [System.Drawing.Graphics]::FromImage($Bitmap)
  $g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
  $radius = [single](8 * $Scale)   # OverlayCornerRadius Fluent : 8 DIP
  try {
    foreach ($h in [XrWin]::Of([uint32]$ProcessId)) {
      if ($h -eq $MainHandle) { continue }
      $r = New-Object XrWin+RECT; [void][XrWin]::GetWindowRect($h, [ref]$r)
      $w = $r.R - $r.L; $ht = $r.B - $r.T
      if ($w -lt 60 -or $ht -lt 60) { continue }
      $pb = New-Object System.Drawing.Bitmap $w, $ht, ([System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
      $pg = [System.Drawing.Graphics]::FromImage($pb); $dc = $pg.GetHdc()
      [void][XrWin]::PrintWindow($h, $dc, 2)
      $pg.ReleaseHdc($dc); $pg.Dispose()
      $card = Find-PopupCard -Bitmap $pb
      if (-not $card) { $pb.Dispose(); continue }
      $dx = $r.L + $card.X - $FrameLeft; $dy = $r.T + $card.Y - $FrameTop
      # shadow: very transparent concentric layers, shifted downwards
      for ($i = 14; $i -ge 1; $i--) {
        $grow = [single]($i * 1.6 * $Scale / 1.5)
        $path = New-RoundedPath -X ($dx - $grow) -Y ($dy - $grow + 7 * $Scale) -W ($card.Width + 2 * $grow) -H ($card.Height + 2 * $grow) -Radius ($radius + $grow)
        $brush = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(5, 0, 10, 40))
        $g.FillPath($brush, $path); $brush.Dispose(); $path.Dispose()
      }
      # card: texture brush (anti-aliased edges) placed at its position
      $tex = New-Object System.Drawing.TextureBrush $pb
      $tex.TranslateTransform([single]($dx - $card.X), [single]($dy - $card.Y))
      $path = New-RoundedPath -X $dx -Y $dy -W $card.Width -H $card.Height -Radius $radius
      $g.FillPath($tex, $path); $tex.Dispose(); $path.Dispose(); $pb.Dispose()
      $count++
    }
  } finally { $g.Dispose() }
  $count
}

function Set-BitmapCornersTransparent {
  # Makes the 4 corners (radius in pixels) of a window capture transparent: PrintWindow fills them with black.
  param([System.Drawing.Bitmap]$Bitmap, [int]$Radius)
  $w = $Bitmap.Width; $h = $Bitmap.Height
  for ($y = 0; $y -lt $Radius; $y++) {
    for ($x = 0; $x -lt $Radius; $x++) {
      $dx = $Radius - $x - 0.5; $dy = $Radius - $y - 0.5
      $dist = [math]::Sqrt($dx * $dx + $dy * $dy)
      if ($dist -le $Radius - 0.5) { continue }   # inside the rounded corner
      $a = if ($dist -ge $Radius + 0.5) { 0 } else { [int](255 * ($Radius + 0.5 - $dist)) }
      foreach ($pt in @(@($x, $y), @(($w - 1 - $x), $y), @($x, ($h - 1 - $y)), @(($w - 1 - $x), ($h - 1 - $y)))) {
        $c = $Bitmap.GetPixel($pt[0], $pt[1])
        $Bitmap.SetPixel($pt[0], $pt[1], [System.Drawing.Color]::FromArgb([math]::Min($c.A, $a), $c.R, $c.G, $c.B))
      }
    }
  }
}
