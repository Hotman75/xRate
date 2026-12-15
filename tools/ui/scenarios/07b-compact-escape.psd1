# Compact window: Escape closes it, even with text in the field (there, only the cross clears).
@{
  Id = '07b-compact-escape'
  Title = 'Compact window: Escape'
  Args = @('--lang=en-US', '--theme=light', '--amount=1250', '--favorites=USD,GBP,JPY', '--selected=USD')
  Requires = @('Interactive')
  Steps = @(
    @{ Do = 'invoke'; Id = 'CompactModeButton' }
    @{ Do = 'assert-exists'; Id = 'CompactClearButton'; Timeout = 8; Note = 'text in the field' }
    @{ Do = 'focus'; Id = 'CompactAmountBox' }
    @{ Do = 'keys'; Keys = '{ESC}'; Ms = 600 }
    @{ Do = 'assert-absent'; Id = 'CompactAmountBox'; Timeout = 8; Note = 'Escape: compact window closed' }
  )
}
