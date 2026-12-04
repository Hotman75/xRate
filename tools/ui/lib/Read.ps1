# xRate UI tests: reading (element lookup, UIA properties, localized numbers, clipboard).
# To be dot-sourced, after lib/Uia.ps1 ($script:AE, Find-UiaElement).
Add-Type -AssemblyName System.Windows.Forms
if (-not ('XrUiClip' -as [type])) {
  Add-Type -TypeDefinition @'
using System; using System.Runtime.InteropServices;
public static class XrUiClip { [DllImport("user32.dll")] public static extern uint GetClipboardSequenceNumber(); }
'@
}

function New-UiIdCondition([string]$Id) {
  New-Object System.Windows.Automation.PropertyCondition($script:AE::AutomationIdProperty, $Id)
}

function Find-UiTarget {
  # First element with AutomationId -Id, in all the windows of the PID or under the -Within element (AutomationId).
  # -Raw: searches the Raw view (elements with AccessibilityView="Raw", e.g. Sparkline) instead of the Control view.
  # Returns $null if absent.
  param([Parameter(Mandatory)][int]$ProcessId, [Parameter(Mandatory)][string]$Id, [string]$Within, [switch]$Raw)
  if (-not $Raw -and -not $Within) { return Find-UiaElement -ProcessId $ProcessId -Id $Id }
  $act = $null
  if ($Raw) {
    $cr = New-Object System.Windows.Automation.CacheRequest
    $cr.TreeFilter = [System.Windows.Automation.Automation]::RawViewCondition
    $cr.AutomationElementMode = [System.Windows.Automation.AutomationElementMode]::Full
    $act = $cr.Activate()
  }
  try {
    $roots = if ($Within) {
      $w = Find-UiaElement -ProcessId $ProcessId -Id $Within
      if (-not $w) { return $null }
      @($w)
    } else {
      $pc = New-Object System.Windows.Automation.PropertyCondition($script:AE::ProcessIdProperty, $ProcessId)
      @($script:AE::RootElement.FindAll('Children', $pc))
    }
    foreach ($r in $roots) {
      $e = $r.FindFirst('Descendants', (New-UiIdCondition $Id))
      if ($e) { return $e }
    }
    $null
  } finally { if ($act) { $act.Dispose() } }
}

function Find-UiTargetAll {
  # All elements with AutomationId -Id (same rules as Find-UiTarget). Returns an array (possibly empty).
  param([Parameter(Mandatory)][int]$ProcessId, [Parameter(Mandatory)][string]$Id, [string]$Within, [switch]$Raw)
  $act = $null
  if ($Raw) {
    $cr = New-Object System.Windows.Automation.CacheRequest
    $cr.TreeFilter = [System.Windows.Automation.Automation]::RawViewCondition
    $cr.AutomationElementMode = [System.Windows.Automation.AutomationElementMode]::Full
    $act = $cr.Activate()
  }
  try {
    $roots = if ($Within) {
      $w = Find-UiaElement -ProcessId $ProcessId -Id $Within
      if (-not $w) { return @() }
      @($w)
    } else {
      $pc = New-Object System.Windows.Automation.PropertyCondition($script:AE::ProcessIdProperty, $ProcessId)
      @($script:AE::RootElement.FindAll('Children', $pc))
    }
    $out = @()
    foreach ($r in $roots) { $out += @($r.FindAll('Descendants', (New-UiIdCondition $Id))) }
    , $out
  } finally { if ($act) { $act.Dispose() } }
}

function Wait-UiTarget {
  param([Parameter(Mandatory)][int]$ProcessId, [Parameter(Mandatory)][string]$Id, [string]$Within, [switch]$Raw, [double]$TimeoutSeconds = 10)
  $deadline = [DateTime]::UtcNow.AddSeconds($TimeoutSeconds)
  do {
    $e = Find-UiTarget -ProcessId $ProcessId -Id $Id -Within $Within -Raw:$Raw
    if ($e) { return $e }
    Start-Sleep -Milliseconds 200
  } while ([DateTime]::UtcNow -lt $deadline)
  $where = if ($Within) { " in '$Within'" } else { '' }
  throw "UIA element '$Id'$where not found (PID $ProcessId, ${TimeoutSeconds} s)."
}

function Get-UiProperty {
  # Reads a property of an element: Name (default), HelpText, Value, Toggle, Selected, Enabled, Offscreen, ItemStatus.
  param([Parameter(Mandatory)]$Element, [string]$Prop = 'Name')
  $c = $Element.Current
  switch ($Prop) {
    'Name'      { $c.Name }
    'HelpText'  { $c.HelpText }
    'ItemStatus' { $c.ItemStatus }
    'Value'     { $Element.GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern).Current.Value }
    'Toggle'    { $Element.GetCurrentPattern([System.Windows.Automation.TogglePattern]::Pattern).Current.ToggleState.ToString() }
    'Selected'  { [string]$Element.GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern).Current.IsSelected }
    'Enabled'   { [string]$c.IsEnabled }
    'Offscreen' { [string]$c.IsOffscreen }
    default     { throw "Unknown property: '$Prop' (Name, HelpText, Value, Toggle, Selected, Enabled, Offscreen, ItemStatus)." }
  }
}

function Read-UiTarget {
  # Reads the value designated by a target table: @{ Id; Within; Raw; Prop } or @{ Clipboard = $true }.
  param([Parameter(Mandatory)][int]$ProcessId, [Parameter(Mandatory)][hashtable]$Target, [double]$TimeoutSeconds = 10)
  if ($Target.Clipboard) { return Get-UiClipboardText }
  if (-not $Target.Id) { throw "Target without Id (nor Clipboard)." }
  $e = Wait-UiTarget -ProcessId $ProcessId -Id $Target.Id -Within $Target.Within -Raw:([bool]$Target.Raw) -TimeoutSeconds $TimeoutSeconds
  $p = if ($Target.Prop) { [string]$Target.Prop } else { 'Name' }
  [string](Get-UiProperty -Element $e -Prop $p)
}

function ConvertFrom-UiNumber {
  # Number read on screen, whatever the regional format: "1 371,12", "1,371.12", "¥205,312", "1'371.12", "-3,5 %".
  # Rules: first numeric group of the text; if "." and "," coexist, the last one is the decimal separator; a single repeated
  # type = thousands separator; a single separator: decimal unless it is followed by exactly 3 digits and
  # the culture (-Culture, e.g. 'fr-FR') uses it as thousands separator.
  param([Parameter(Mandatory)][AllowEmptyString()][string]$Text, [string]$Culture)
  $m = [regex]::Match($Text, "[-−]?\d(?:[\d\s  .,'’]*\d)?")
  if (-not $m.Success) { throw "No number in '$Text'." }
  $s = $m.Value -replace '−', '-'
  $s = $s -replace "[\s  '’]", ''
  $hasDot = $s.Contains('.'); $hasComma = $s.Contains(',')
  if ($hasDot -and $hasComma) {
    $dec = if ($s.LastIndexOf('.') -gt $s.LastIndexOf(',')) { '.' } else { ',' }
  } elseif ($hasDot -or $hasComma) {
    $sep = if ($hasDot) { '.' } else { ',' }
    $count = ($s.ToCharArray() | Where-Object { $_ -eq $sep }).Count
    if ($count -gt 1) { $dec = $null }
    else {
      $after = $s.Length - $s.IndexOf($sep) - 1
      $dec = $sep
      if ($after -eq 3 -and $Culture) {
        $nf = ([Globalization.CultureInfo]::GetCultureInfo($Culture)).NumberFormat
        if ($nf.NumberGroupSeparator -eq $sep -and $nf.NumberDecimalSeparator -ne $sep) { $dec = $null }
      }
    }
  } else { $dec = $null }
  $grp = if ($dec -eq '.') { ',' } elseif ($dec -eq ',') { '.' } else { $null }
  if ($dec) { $s = $s.Replace($grp, '').Replace($dec, '.') } else { $s = $s.Replace('.', '').Replace(',', '') }
  [double]::Parse($s, [Globalization.CultureInfo]::InvariantCulture)
}

# ---------- Clipboard (STA required: pwsh 7 is STA by default) ----------

function Get-UiClipboardText {
  try { [System.Windows.Forms.Clipboard]::GetText() } catch { '' }
}

function Get-UiClipboardSequence { [XrUiClip]::GetClipboardSequenceNumber() }

function Save-UiClipboard {
  # Snapshot of all readable clipboard formats (deep copy), with its sequence number.
  $seq = Get-UiClipboardSequence
  $copy = New-Object System.Windows.Forms.DataObject
  $count = 0
  try {
    $data = [System.Windows.Forms.Clipboard]::GetDataObject()
    if ($data) {
      foreach ($fmt in $data.GetFormats($false)) {
        try { $v = $data.GetData($fmt, $false); if ($null -ne $v) { $copy.SetData($fmt, $false, $v); $count++ } } catch { }
      }
    }
  } catch { }
  [pscustomobject]@{ Sequence = $seq; Data = $copy; Formats = $count }
}

function Restore-UiClipboard {
  # Puts the snapshot back if the clipboard changed since Save-UiClipboard. Returns $true if restored.
  param([Parameter(Mandatory)]$Snapshot)
  if ((Get-UiClipboardSequence) -eq $Snapshot.Sequence) { return $false }
  for ($i = 0; $i -lt 5; $i++) {
    try {
      if ($Snapshot.Formats -gt 0) { [System.Windows.Forms.Clipboard]::SetDataObject($Snapshot.Data, $true) }
      else { [System.Windows.Forms.Clipboard]::Clear() }
      return $true
    } catch { Start-Sleep -Milliseconds 200 }
  }
  Write-Warning 'Clipboard: cannot restore (held by another program).'
  $false
}
