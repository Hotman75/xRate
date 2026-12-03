# xRate UI tests : lecture (recherche d'elements, proprietes UIA, nombres localises, presse-papiers).
# A charger par dot-sourcing, apres tools/store/lib/Uia.ps1 ($script:AE, Find-UiaElement).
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
  # Premier element d'AutomationId -Id, dans toutes les fenetres du PID ou sous l'element -Within (AutomationId).
  # -Raw : cherche en vue Raw (elements AccessibilityView="Raw", ex. Sparkline) au lieu de la vue Control.
  # Renvoie $null si absent.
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
  # Tous les elements d'AutomationId -Id (memes regles que Find-UiTarget). Renvoie un tableau (eventuellement vide).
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
  $where = if ($Within) { " dans '$Within'" } else { '' }
  throw "Element UIA '$Id'$where introuvable (PID $ProcessId, ${TimeoutSeconds} s)."
}

function Get-UiProperty {
  # Lit une propriete d'un element : Name (defaut), HelpText, Value, Toggle, Selected, Enabled, Offscreen, ItemStatus.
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
    default     { throw "Propriete inconnue : '$Prop' (Name, HelpText, Value, Toggle, Selected, Enabled, Offscreen, ItemStatus)." }
  }
}

function Read-UiTarget {
  # Lit la valeur designee par une table de cible : @{ Id; Within; Raw; Prop } ou @{ Clipboard = $true }.
  param([Parameter(Mandatory)][int]$ProcessId, [Parameter(Mandatory)][hashtable]$Target, [double]$TimeoutSeconds = 10)
  if ($Target.Clipboard) { return Get-UiClipboardText }
  if (-not $Target.Id) { throw "Cible sans Id (ni Clipboard)." }
  $e = Wait-UiTarget -ProcessId $ProcessId -Id $Target.Id -Within $Target.Within -Raw:([bool]$Target.Raw) -TimeoutSeconds $TimeoutSeconds
  $p = if ($Target.Prop) { [string]$Target.Prop } else { 'Name' }
  [string](Get-UiProperty -Element $e -Prop $p)
}

function ConvertFrom-UiNumber {
  # Nombre lu a l'ecran, quel que soit le format regional : « 1 371,12 », « 1,371.12 », « ¥205,312 », « 1'371.12 », « -3,5 % ».
  # Regles : premier groupe numerique du texte ; si « . » et « , » coexistent, le dernier est decimal ; un seul type
  # repete = separateur de milliers ; un seul separateur : decimal sauf s'il est suivi d'exactement 3 chiffres et que
  # la culture (-Culture, ex. 'fr-FR') l'utilise comme separateur de milliers.
  param([Parameter(Mandatory)][AllowEmptyString()][string]$Text, [string]$Culture)
  $m = [regex]::Match($Text, "[-−]?\d(?:[\d\s  .,'’]*\d)?")
  if (-not $m.Success) { throw "Aucun nombre dans '$Text'." }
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

# ---------- Presse-papiers (STA requis : pwsh 7 l'est par defaut) ----------

function Get-UiClipboardText {
  try { [System.Windows.Forms.Clipboard]::GetText() } catch { '' }
}

function Get-UiClipboardSequence { [XrUiClip]::GetClipboardSequenceNumber() }

function Save-UiClipboard {
  # Instantane de tous les formats lisibles du presse-papiers (copie profonde), avec son numero de sequence.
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
  # Remet l'instantane si le presse-papiers a change depuis Save-UiClipboard. Renvoie $true si restaure.
  param([Parameter(Mandatory)]$Snapshot)
  if ((Get-UiClipboardSequence) -eq $Snapshot.Sequence) { return $false }
  for ($i = 0; $i -lt 5; $i++) {
    try {
      if ($Snapshot.Formats -gt 0) { [System.Windows.Forms.Clipboard]::SetDataObject($Snapshot.Data, $true) }
      else { [System.Windows.Forms.Clipboard]::Clear() }
      return $true
    } catch { Start-Sleep -Milliseconds 200 }
  }
  Write-Warning 'Presse-papiers : restauration impossible (tenu par un autre programme).'
  $false
}
