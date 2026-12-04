# Reference scenario of the engine: demo launch, key ids, amount entry, proportionality and ratio between
# two favorites (French regional format: "1 371,12"), chart hover read from ChartCard.HelpText.
@{
  Id       = '00-smoke'
  Title    = 'Reference: ids, input, ratios, chart hover'
  Args     = @('--lang=fr-FR', '--theme=light', '--amount=1250', '--favorites=USD,GBP,JPY', '--selected=USD')
  Requires = @('Interactive')
  Steps    = @(
    # key ids (the sparkline is in the Raw view: invisible to Narrator)
    @{ Do = 'assert-exists'; Id = 'FromAmountTextBox'; Timeout = 10 }
    @{ Do = 'assert-exists'; Id = 'FavoriteRow_USD' }
    @{ Do = 'assert-exists'; Id = 'FavoriteRow_GBP' }
    @{ Do = 'assert-exists'; Id = 'ChartCard' }
    @{ Do = 'assert-exists'; Id = 'AddCurrencyButton' }
    @{ Do = 'assert-exists'; Id = 'SettingsButton' }
    @{ Do = 'assert-exists'; Within = 'FavoriteRow_USD'; Id = 'Sparkline'; Raw = $true }
    @{ Do = 'assert-absent'; Id = 'CopiedToast'; Timeout = 1 }
    @{ Do = 'assert-inside'; Id = 'FromAmountTextBox' }

    # initial amounts (1250 EUR)
    @{ Do = 'assert-text'; Id = 'FromAmountTextBox'; Prop = 'Value'; Equals = '1250' }
    @{ Do = 'assert-text'; Within = 'FavoriteRow_USD'; Id = 'AmountText'; Regex = '\d'; Save = 'usd1250' }
    @{ Do = 'assert-text'; Within = 'FavoriteRow_GBP'; Id = 'AmountText'; Regex = '\d'; Save = 'gbp1250' }

    # entering 100: each favorite is divided by 12.5; the USD/GBP ratio does not change
    @{ Do = 'value'; Id = 'FromAmountTextBox'; Value = '100' }
    @{ Do = 'assert-text'; Id = 'FromAmountTextBox'; Prop = 'Value'; Equals = '100' }
    @{ Do = 'assert-ratio'; Num = @{ Within = 'FavoriteRow_USD'; Id = 'AmountText' }; Den = '{usd1250}'; Expected = 0.08; Tolerance = 0.001 }
    @{ Do = 'assert-ratio'; Num = @{ Within = 'FavoriteRow_GBP'; Id = 'AmountText' }; Den = '{gbp1250}'; Expected = 0.08; Tolerance = 0.001 }
    @{ Do = 'assert-ratio'; Num = @{ Within = 'FavoriteRow_USD'; Id = 'AmountText' }; Den = @{ Within = 'FavoriteRow_GBP'; Id = 'AmountText' }
       Expected = @('{usd1250}', '{gbp1250}'); Tolerance = 0.001 }

    # chart hover: the reading ("29 nov. · 1,0969") changes when the cursor moves toward the start of the curve
    @{ Do = 'assert-toggle'; Id = 'ChartExpandToggle'; State = 'On' }
    @{ Do = 'assert-text'; Id = 'ChartCard'; Prop = 'HelpText'; Regex = '\d'; Save = 'help0' }
    @{ Do = 'hover'; Id = 'ChartCard'; X = 0.15; Y = 0.35 }
    @{ Do = 'assert-text'; Id = 'ChartCard'; Prop = 'HelpText'; Regex = '\d'; NotEquals = '{help0}' }
    @{ Do = 'hotkey'; Combo = 'Ctrl+Alt+X' }
    @{ Do = 'shot'; Name = 'end' }
  )
}
