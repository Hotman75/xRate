# xRate UI tests : geometrie et pixels (non-chevauchement de deux elements, luminance d'un point du fond).
# A charger apres Assert.ps1 et Window.ps1. Extension du moteur ajoutee pour 04-visibility (chevauchement) et
# 06-themes (luminance) : aucun verbe existant n'est modifie.
Add-Type -AssemblyName System.Drawing

function Get-UiRect {
  # Rectangle ecran d'une cible (table Id/Within/Raw) ; exception si absente ou sans rectangle.
  param([int]$ProcessId, [hashtable]$Target)
  $e = Find-UiTarget -ProcessId $ProcessId -Id $Target.Id -Within $Target.Within -Raw:([bool]$Target.Raw)
  if (-not $e) { throw "'$(Format-UiTarget $Target)' introuvable" }
  $b = $e.Current.BoundingRectangle
  if ($b.IsEmpty -or [double]::IsInfinity($b.Width) -or $b.Width -le 0 -or $b.Height -le 0) { throw "'$(Format-UiTarget $Target)' sans rectangle (hors ecran ou masque)" }
  $b
}

function Assert-UiDisjoint {
  # Les rectangles de -A et -B ne se chevauchent pas (ecart minimal -Gap pixels, tolerance de 1 px).
  param([int]$ProcessId, [hashtable]$A, [hashtable]$B, [double]$Gap = 0, [double]$TimeoutSeconds = $script:UiDefaultTimeout)
  $r = Wait-UiCondition -TimeoutSeconds $TimeoutSeconds -Probe {
    $ra = Get-UiRect -ProcessId $ProcessId -Target $A
    $rb = Get-UiRect -ProcessId $ProcessId -Target $B
    $g = $Gap - 1
    $apart = $ra.Right + $g -le $rb.Left -or $rb.Right + $g -le $ra.Left -or $ra.Bottom + $g -le $rb.Top -or $rb.Bottom + $g -le $ra.Top
    [pscustomobject]@{ Ok = $apart; Detail = ("{0} [{1:N0},{2:N0} - {3:N0},{4:N0}] chevauche {5} [{6:N0},{7:N0} - {8:N0},{9:N0}]" -f
      (Format-UiTarget $A), $ra.Left, $ra.Top, $ra.Right, $ra.Bottom, (Format-UiTarget $B), $rb.Left, $rb.Top, $rb.Right, $rb.Bottom) }
  }
  if (-not $r.Ok) { throw "assert-disjoint : $($r.Detail)." }
}

function Get-UiLuminance {
  # Luminance moyenne (0..1) d'un carre de 5x5 px au point (FracX, FracY) du cadre de la fenetre. La fenetre est mise
  # au premier plan (TOPMOST le temps de la lecture) : la lecture se fait sur l'ecran.
  param([int]$ProcessId, [double]$FracX, [double]$FracY)
  Set-UiForeground -ProcessId $ProcessId -Topmost -SettleMs 500
  try {
    $w = Get-UiWindowRect -ProcessId $ProcessId
    $x = [int]($w.Left + $w.Width * $FracX) - 2; $y = [int]($w.Top + $w.Height * $FracY) - 2
    $bmp = New-Object System.Drawing.Bitmap 5, 5
    try {
      $g = [System.Drawing.Graphics]::FromImage($bmp)
      try { $g.CopyFromScreen($x, $y, 0, 0, (New-Object System.Drawing.Size 5, 5)) } finally { $g.Dispose() }
      $sum = 0.0
      for ($i = 0; $i -lt 5; $i++) { for ($j = 0; $j -lt 5; $j++) { $c = $bmp.GetPixel($i, $j); $sum += (0.2126 * $c.R + 0.7152 * $c.G + 0.0722 * $c.B) / 255.0 } }
      $sum / 25.0
    } finally { $bmp.Dispose() }
  } finally { Clear-UiTopmost -ProcessId $ProcessId }
}

function Assert-UiLuminance {
  # Fond clair (luminance > 0,6) ou sombre (< 0,4) ; sonde jusqu'au delai (le theme s'applique avec un leger retard).
  param([int]$ProcessId, [ValidateSet('Light', 'Dark', 'System')][string]$Mode, [double]$FracX = 0.02, [double]$FracY = 0.5, [double]$TimeoutSeconds = $script:UiDefaultTimeout)
  if ($Mode -eq 'System') {
    # theme des applications de Windows (HKCU AppsUseLightTheme : 1 = clair, 0 = sombre)
    $apps = (Get-ItemProperty 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize' -ErrorAction SilentlyContinue).AppsUseLightTheme
    $Mode = if ($apps -eq 0) { 'Dark' } else { 'Light' }
  }
  $r = Wait-UiCondition -TimeoutSeconds $TimeoutSeconds -IntervalMs 400 -Probe {
    $l = Get-UiLuminance -ProcessId $ProcessId -FracX $FracX -FracY $FracY
    $ok = if ($Mode -eq 'Light') { $l -gt 0.6 } else { $l -lt 0.4 }
    [pscustomobject]@{ Ok = $ok; Detail = ('luminance {0:N2} (attendu {1})' -f $l, $(if ($Mode -eq 'Light') { '> 0,60' } else { '< 0,40' })) }
  }
  if (-not $r.Ok) { throw "assert-luminance $Mode : $($r.Detail)." }
  $r.Detail
}
