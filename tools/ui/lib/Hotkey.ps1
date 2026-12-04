# xRate UI tests : raccourci global (ex. Ctrl+Alt+X). A charger par dot-sourcing.
# En demo, l'app n'enregistre jamais son raccourci global (WindowCoordinator.Start, bloc if (!_isDemo)) : l'etape
# hotkey est alors IGNOREE avec motif, ce qui evite aussi de declencher l'instance reelle qui le detient.
if (-not ('XrUiKeys' -as [type])) {
  Add-Type -TypeDefinition @'
using System; using System.Runtime.InteropServices;
public static class XrUiKeys { [DllImport("user32.dll")] public static extern void keybd_event(byte vk, byte scan, uint flags, UIntPtr extra); }
'@
}

function Get-UiHotkeySkipReason {
  # Motif d'IGNORE pour une etape hotkey selon les arguments de lancement ($null si jouable).
  param([string[]]$Arguments)
  if (@($Arguments | Where-Object { $_ -match '^[-/]{1,2}demo$' }).Count) {
    return 'raccourci global jamais enregistre en mode demo (WindowCoordinator.Start)'
  }
  $null
}

function ConvertTo-UiVirtualKeys {
  # « Ctrl+Alt+X » -> codes de touches virtuelles (modificateurs d'abord).
  param([Parameter(Mandatory)][string]$Combo)
  $map = @{ ctrl = 0x11; control = 0x11; alt = 0x12; shift = 0x10; win = 0x5B }
  foreach ($part in $Combo -split '\+') {
    $k = $part.Trim().ToLowerInvariant()
    if ($map.ContainsKey($k)) { [byte]$map[$k] }
    elseif ($k.Length -eq 1 -and $k -match '[a-z0-9]') { [byte][char]$k.ToUpperInvariant() }
    elseif ($k -match '^f([1-9]|1[0-2])$') { [byte](0x6F + [int]$Matches[1]) }
    else { throw "Touche inconnue dans le raccourci '$Combo' : '$part'." }
  }
}

function Send-UiHotkey {
  # Appuie puis relache la combinaison (relachement en ordre inverse).
  param([Parameter(Mandatory)][string]$Combo, [int]$SettleMs = 800)
  $vks = @(ConvertTo-UiVirtualKeys -Combo $Combo)
  foreach ($vk in $vks) { [XrUiKeys]::keybd_event($vk, 0, 0, [UIntPtr]::Zero) }
  for ($i = $vks.Count - 1; $i -ge 0; $i--) { [XrUiKeys]::keybd_event($vks[$i], 0, 2, [UIntPtr]::Zero) }
  Start-Sleep -Milliseconds $SettleMs
}
