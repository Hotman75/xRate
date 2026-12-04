# xRate UI tests: global hotkey (e.g. Ctrl+Alt+X). To be dot-sourced.
# In demo mode, the app never registers its global hotkey (WindowCoordinator.Start, if (!_isDemo) block): the hotkey
# step is then SKIPPED with a reason, which also avoids triggering the real instance that owns it.
if (-not ('XrUiKeys' -as [type])) {
  Add-Type -TypeDefinition @'
using System; using System.Runtime.InteropServices;
public static class XrUiKeys { [DllImport("user32.dll")] public static extern void keybd_event(byte vk, byte scan, uint flags, UIntPtr extra); }
'@
}

function Get-UiHotkeySkipReason {
  # Skip reason for a hotkey step according to the launch arguments ($null if playable).
  param([string[]]$Arguments)
  if (@($Arguments | Where-Object { $_ -match '^[-/]{1,2}demo$' }).Count) {
    return 'global hotkey never registered in demo mode (WindowCoordinator.Start)'
  }
  $null
}

function ConvertTo-UiVirtualKeys {
  # "Ctrl+Alt+X" -> virtual key codes (modifiers first).
  param([Parameter(Mandatory)][string]$Combo)
  $map = @{ ctrl = 0x11; control = 0x11; alt = 0x12; shift = 0x10; win = 0x5B }
  foreach ($part in $Combo -split '\+') {
    $k = $part.Trim().ToLowerInvariant()
    if ($map.ContainsKey($k)) { [byte]$map[$k] }
    elseif ($k.Length -eq 1 -and $k -match '[a-z0-9]') { [byte][char]$k.ToUpperInvariant() }
    elseif ($k -match '^f([1-9]|1[0-2])$') { [byte](0x6F + [int]$Matches[1]) }
    else { throw "Unknown key in hotkey '$Combo': '$part'." }
  }
}

function Send-UiHotkey {
  # Presses then releases the combination (released in reverse order).
  param([Parameter(Mandatory)][string]$Combo, [int]$SettleMs = 800)
  $vks = @(ConvertTo-UiVirtualKeys -Combo $Combo)
  foreach ($vk in $vks) { [XrUiKeys]::keybd_event($vk, 0, 0, [UIntPtr]::Zero) }
  for ($i = $vks.Count - 1; $i -ge 0; $i--) { [XrUiKeys]::keybd_event($vks[$i], 0, 2, [UIntPtr]::Zero) }
  Start-Sleep -Milliseconds $SettleMs
}
