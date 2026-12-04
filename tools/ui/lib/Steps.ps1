# xRate UI tools: execution of the declarative steps of a scene by UI Automation.
# Depends on Uia.ps1 (load it first).

function Expand-StepTokens {
  # Replaces {amount} and {source} (and any other token of -Tokens) in a string.
  param([string]$Text, [hashtable]$Tokens)
  foreach ($k in $Tokens.Keys) { $Text = $Text.Replace("{$k}", [string]$Tokens[$k]) }
  $Text
}

function Invoke-SceneStep {
  param([Parameter(Mandatory)][int]$ProcessId, [Parameter(Mandatory)][hashtable]$Step, [hashtable]$Tokens = @{})
  switch ($Step.Do) {
    'invoke' { Invoke-Uia -ProcessId $ProcessId -Id $Step.Id -SettleMs 1000 }
    'select' { Select-Uia -ProcessId $ProcessId -Id $Step.Id }
    'toggle' { $s = if ($Step.State) { $Step.State } else { 'Flip' }; Switch-Uia -ProcessId $ProcessId -Id $Step.Id -State $s }
    'value'  { Set-UiaValue -ProcessId $ProcessId -Id $Step.Id -Value (Expand-StepTokens -Text ([string]$Step.Value) -Tokens $Tokens) }
    'range'  { Set-UiaRange -ProcessId $ProcessId -Id $Step.Id -Value ([double]$Step.Value) }
    'scroll' { Set-UiaScroll -ProcessId $ProcessId -Id $Step.Id -Percent ([double]$Step.Percent) }
    'scrollto' { Set-UiaScrollTo -ProcessId $ProcessId -Id $Step.Id -Target $Step.Target }
    'pick'   { Select-UiaByName -ProcessId $ProcessId -Within $Step.Within -Name $Step.Name }
    'focus'  { Set-UiaFocus -ProcessId $ProcessId -Id $Step.Id; Start-Sleep -Milliseconds 500 }
    'wait'   { Start-Sleep -Milliseconds ([int]$Step.Ms) }
    default  { throw "Unknown scene step: '$($Step.Do)'." }
  }
}
