# 07-compact: compact mode (width 300, one row per currency; the target row keeps CompactCopyButton and
# TargetAmountText), proportional input, copy + clipboard, pin, back to the main
# window (Expand), compact again then close. Ctrl+Alt+X: SKIPPED in demo (global hotkey never registered,
# reason given by the hotkey verb).
# Language en-US; no formatted label is compared as a hard-coded string: amounts read as numbers, name of the
# pin button compared before/after (it must change).
@{
  Id       = '07-compact'
  Title    = 'Compact: input, copy, pin, expand, close'
  Args     = @('--lang=en-US', '--theme=light', '--amount=100', '--favorites=USD,GBP,JPY', '--selected=USD')
  Requires = @('Interactive', 'Clipboard')
  Steps    = @(
    @{ Do = 'assert-exists'; Id = 'CompactModeButton'; Timeout = 10 }
    @{ Do = 'invoke'; Id = 'CompactModeButton' }
    @{ Do = 'assert-exists'; Id = 'CompactAmountBox'; Timeout = 8; Note = 'compact window shown' }
    @{ Do = 'assert-absent'; Id = 'FavoritesList'; Note = 'the main view is no longer shown' }
    @{ Do = 'assert-exists'; Id = 'CompactExpandButton' }
    @{ Do = 'assert-exists'; Id = 'CompactCloseButton' }
    @{ Do = 'assert-inside'; Id = 'CompactCopyButton'; Note = 'converted amount inside the compact window' }
    @{ Do = 'assert-text'; Id = 'CompactAmountBox'; Prop = 'Value'; Regex = '100'; Note = 'amount carried over from the main view' }
    @{ Do = 'shot'; Name = 'compact' }

    # input: proportional amounts
    @{ Do = 'assert-text'; Id = 'TargetAmountText'; Regex = '\d'; Save = 'target100' }
    @{ Do = 'value'; Id = 'CompactAmountBox'; Value = '200' }
    @{ Do = 'assert-ratio'; Num = @{ Id = 'TargetAmountText' }; Den = '{target100}'; Expected = 2; Tolerance = 0.002; Timeout = 8; Note = 'amount 200: converted = 2 x the one for 100' }
    @{ Do = 'value'; Id = 'CompactAmountBox'; Value = '50*2' }
    @{ Do = 'assert-ratio'; Num = @{ Id = 'TargetAmountText' }; Den = '{target100}'; Expected = 1; Tolerance = 0.002; Timeout = 8; Note = 'expression 50*2: converted = the one for 100' }

    # result of a calculation, in place of the shortcut reminder
    @{ Do = 'assert-text'; Id = 'CompactComputedAmountText'; Prop = 'Name'; Equals = 'Result: 100.00 EUR' }
    @{ Do = 'value'; Id = 'CompactAmountBox'; Value = '120+35*2' }
    @{ Do = 'assert-text'; Id = 'CompactComputedAmountText'; Prop = 'Name'; Equals = 'Result: 190.00 EUR' }
    @{ Do = 'assert-disjoint'; A = @{ Id = 'CompactComputedAmountText' }; B = @{ Id = 'CompactClearButton' }; Note = 'result / cross disjoint' }
    @{ Do = 'shot'; Name = 'compact-computed' }
    @{ Do = 'value'; Id = 'CompactAmountBox'; Value = '120+35*2+18' }
    @{ Do = 'wait'; Ms = 400 }
    @{ Do = 'shot'; Name = 'compact-computed-long' }
    @{ Do = 'value'; Id = 'CompactAmountBox'; Value = '1250' }
    @{ Do = 'assert-absent'; Id = 'CompactComputedAmountText'; Note = 'plain number: no result' }
    @{ Do = 'value'; Id = 'CompactAmountBox'; Value = '50*2' }

    # clear: the cross empties the field, which takes the focus
    @{ Do = 'assert-inside'; Id = 'CompactClearButton'; Note = 'cross inside the compact window' }
    @{ Do = 'click'; Id = 'CompactClearButton' }
    @{ Do = 'assert-text'; Id = 'CompactAmountBox'; Prop = 'Value'; Regex = '^$'; Note = 'cross: field empty' }
    @{ Do = 'assert-absent'; Id = 'CompactClearButton'; Note = 'nothing left to clear: no cross' }
    @{ Do = 'shot'; Name = 'compact-cleared' }
    @{ Do = 'keys'; Keys = '123456789012345'; Ms = 600 }
    @{ Do = 'assert-disjoint'; A = @{ Id = 'CompactAmountBox' }; B = @{ Id = 'CompactClearButton' }; Note = 'long input: field / cross disjoint' }
    @{ Do = 'assert-inside'; Id = 'CompactClearButton'; Note = 'long input: cross still inside' }
    @{ Do = 'shot'; Name = 'compact-long' }
    @{ Do = 'value'; Id = 'CompactAmountBox'; Value = '50*2' }
    @{ Do = 'assert-ratio'; Num = @{ Id = 'TargetAmountText' }; Den = '{target100}'; Expected = 1; Tolerance = 0.002; Timeout = 8; Note = 'input works after the cross' }

    # copy: the clipboard receives the displayed converted amount
    @{ Do = 'invoke'; Id = 'CompactCopyButton' }
    @{ Do = 'assert-ratio'; Num = @{ Clipboard = $true }; Den = @{ Id = 'TargetAmountText' }; Expected = 1; Tolerance = 0.002; Timeout = 5; Note = 'clipboard = converted amount' }

    # pin: the state toggles (the button name changes), then comes back
    @{ Do = 'assert-text'; Id = 'CompactPinButton'; Regex = '\w'; Save = 'pin0' }
    @{ Do = 'invoke'; Id = 'CompactPinButton' }
    @{ Do = 'assert-text'; Id = 'CompactPinButton'; NotEquals = '{pin0}'; Timeout = 5; Note = 'pin toggled: different label' }
    @{ Do = 'invoke'; Id = 'CompactPinButton' }
    @{ Do = 'assert-text'; Id = 'CompactPinButton'; Equals = '{pin0}'; Timeout = 5; Note = 'pin restored: initial label' }

    # global hotkey: never registered in demo
    @{ Do = 'hotkey'; Combo = 'Ctrl+Alt+X' }

    # expand: back to the main view, amount kept
    @{ Do = 'invoke'; Id = 'CompactExpandButton' }
    @{ Do = 'assert-exists'; Id = 'FavoritesList'; Timeout = 8; Note = 'main view back' }
    @{ Do = 'assert-absent'; Id = 'CompactAmountBox'; Timeout = 5; Note = 'compact window closed' }
    @{ Do = 'assert-text'; Id = 'FromAmountTextBox'; Prop = 'Value'; Equals = '50*2'; Note = 'input kept on expand (expression 50*2)' }
    @{ Do = 'shot'; Name = 'back-to-main' }

    # compact again then close
    @{ Do = 'invoke'; Id = 'CompactModeButton' }
    @{ Do = 'assert-exists'; Id = 'CompactCloseButton'; Timeout = 8 }
    @{ Do = 'invoke'; Id = 'CompactCloseButton' }
    @{ Do = 'assert-absent'; Id = 'CompactAmountBox'; Timeout = 8; Note = 'compact window closed' }
  )
}
