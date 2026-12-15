# 01-input: amount, expression, error, proportionality, swap, copy toast and clipboard.
# Language forced to en-US (button names are not read, but the regional format is fixed for readability
# of the reports); all numeric values are compared by ratios (assert-ratio), never as strings.
@{
  Id       = '01-input'
  Title    = 'Input: amount, expression, error, swap, copy'
  Args     = @('--lang=en-US', '--theme=light', '--amount=1250', '--favorites=USD,GBP,JPY', '--selected=USD')
  Requires = @('Interactive', 'Clipboard')
  Steps    = @(
    @{ Do = 'assert-exists'; Id = 'FromAmountTextBox'; Timeout = 10 }
    @{ Do = 'assert-text'; Id = 'FromAmountTextBox'; Prop = 'Value'; Equals = '1250' }
    @{ Do = 'assert-absent'; Id = 'ErrorTextBlock'; Timeout = 1; Note = 'no error at start' }
    @{ Do = 'assert-absent'; Id = 'CopiedToast'; Timeout = 1; Note = 'no toast at start' }
    @{ Do = 'assert-text'; Within = 'FavoriteRow_USD'; Id = 'AmountText'; Regex = '\d'; Save = 'usd1250' }
    @{ Do = 'assert-text'; Within = 'FavoriteRow_GBP'; Id = 'AmountText'; Regex = '\d'; Save = 'gbp1250' }
    @{ Do = 'assert-text'; Within = 'FavoriteRow_JPY'; Id = 'AmountText'; Regex = '\d'; Save = 'jpy1250' }

    # simple amount: everything is proportional to the input (1250 -> 100 = x 0.08)
    @{ Do = 'value'; Id = 'FromAmountTextBox'; Value = '100' }
    @{ Do = 'assert-ratio'; Num = @{ Within = 'FavoriteRow_USD'; Id = 'AmountText' }; Den = '{usd1250}'; Expected = 0.08; Tolerance = 0.002 }
    @{ Do = 'assert-ratio'; Num = @{ Within = 'FavoriteRow_GBP'; Id = 'AmountText' }; Den = '{gbp1250}'; Expected = 0.08; Tolerance = 0.002 }
    @{ Do = 'assert-ratio'; Num = @{ Within = 'FavoriteRow_JPY'; Id = 'AmountText' }; Den = '{jpy1250}'; Expected = 0.08; Tolerance = 0.002 }
    @{ Do = 'assert-text'; Within = 'FavoriteRow_USD'; Id = 'AmountText'; Regex = '\d'; Save = 'usd100' }

    # expressions: same result as the equivalent amount
    @{ Do = 'value'; Id = 'FromAmountTextBox'; Value = '50*2' }
    @{ Do = 'assert-ratio'; Num = @{ Within = 'FavoriteRow_USD'; Id = 'AmountText' }; Den = '{usd100}'; Expected = 1; Tolerance = 0.0005; Note = '50*2 = 100' }
    @{ Do = 'assert-absent'; Id = 'ErrorTextBlock'; Timeout = 1 }
    @{ Do = 'value'; Id = 'FromAmountTextBox'; Value = '(20+30)*2' }
    @{ Do = 'assert-ratio'; Num = @{ Within = 'FavoriteRow_USD'; Id = 'AmountText' }; Den = '{usd100}'; Expected = 1; Tolerance = 0.0005; Note = '(20+30)*2 = 100' }
    @{ Do = 'value'; Id = 'FromAmountTextBox'; Value = '1000/8-25' }
    @{ Do = 'assert-ratio'; Num = @{ Within = 'FavoriteRow_USD'; Id = 'AmountText' }; Den = '{usd100}'; Expected = 1; Tolerance = 0.0005; Note = '1000/8-25 = 100' }

    # result of a calculation, next to the input; nothing for a plain number
    @{ Do = 'assert-text'; Id = 'ComputedAmountText'; Prop = 'Name'; Equals = 'Result: 100.00 EUR'; Note = 'result shown for 1000/8-25' }
    @{ Do = 'value'; Id = 'FromAmountTextBox'; Value = '120+35*2' }
    @{ Do = 'assert-text'; Id = 'ComputedAmountText'; Prop = 'Name'; Equals = 'Result: 190.00 EUR' }
    @{ Do = 'assert-disjoint'; A = @{ Id = 'FromAmountTextBox' }; B = @{ Id = 'ComputedAmountText' }; Note = 'input / result disjoint' }
    @{ Do = 'assert-disjoint'; A = @{ Id = 'ComputedAmountText' }; B = @{ Id = 'ClearAmountButton' }; Note = 'result / cross disjoint' }
    @{ Do = 'shot'; Name = 'computed' }
    @{ Do = 'value'; Id = 'FromAmountTextBox'; Value = '120+35*' }
    @{ Do = 'assert-text'; Id = 'ComputedAmountText'; Prop = 'Name'; Equals = 'Result: 120.00 EUR'; Note = 'unfinished: amount really converted' }
    @{ Do = 'value'; Id = 'FromAmountTextBox'; Value = '2k' }
    @{ Do = 'assert-text'; Id = 'ComputedAmountText'; Prop = 'Name'; Equals = 'Result: 2,000.00 EUR' }
    @{ Do = 'value'; Id = 'FromAmountTextBox'; Value = '120+35*2+18' }
    @{ Do = 'wait'; Ms = 400 }
    @{ Do = 'shot'; Name = 'computed-small' }
    @{ Do = 'value'; Id = 'FromAmountTextBox'; Value = '120+35*2+18+1250' }
    @{ Do = 'wait'; Ms = 400 }
    @{ Do = 'shot'; Name = 'computed-hidden' }
    @{ Do = 'value'; Id = 'FromAmountTextBox'; Value = '1250' }
    @{ Do = 'assert-absent'; Id = 'ComputedAmountText'; Note = 'plain number: no result' }

    # error: division by zero, reported, then back to a valid state
    @{ Do = 'value'; Id = 'FromAmountTextBox'; Value = '10/0' }
    @{ Do = 'assert-exists'; Id = 'ErrorTextBlock'; Note = '10/0 reported' }
    @{ Do = 'assert-absent'; Id = 'ComputedAmountText'; Note = 'error: no result' }
    @{ Do = 'assert-text'; Id = 'FromAmountTextBox'; Prop = 'HelpText'; Regex = '\S'; Note = 'the field carries the error text' }
    @{ Do = 'shot'; Name = 'division-error' }
    @{ Do = 'value'; Id = 'FromAmountTextBox'; Value = '100' }
    @{ Do = 'assert-absent'; Id = 'ErrorTextBlock'; Note = 'error cleared' }
    @{ Do = 'assert-ratio'; Num = @{ Within = 'FavoriteRow_USD'; Id = 'AmountText' }; Den = '{usd100}'; Expected = 1; Tolerance = 0.0005 }

    # proportionality: the ratio between two currencies does not depend on the amount
    @{ Do = 'value'; Id = 'FromAmountTextBox'; Value = '5000' }
    @{ Do = 'assert-ratio'; Num = @{ Within = 'FavoriteRow_USD'; Id = 'AmountText' }; Den = '{usd1250}'; Expected = 4; Tolerance = 0.002 }
    @{ Do = 'assert-ratio'; Num = @{ Within = 'FavoriteRow_USD'; Id = 'AmountText' }; Den = @{ Within = 'FavoriteRow_GBP'; Id = 'AmountText' }
       Expected = @('{usd1250}', '{gbp1250}'); Tolerance = 0.002 }
    @{ Do = 'value'; Id = 'FromAmountTextBox'; Value = '1250' }
    @{ Do = 'assert-ratio'; Num = @{ Within = 'FavoriteRow_JPY'; Id = 'AmountText' }; Den = '{jpy1250}'; Expected = 1; Tolerance = 0.0005 }

    # swap: the source currency becomes USD, then EUR again
    @{ Do = 'assert-text'; Id = 'SourceCurrencyButton'; Contains = 'EUR'; Note = 'source EUR' }
    @{ Do = 'invoke'; Id = 'SwapButton' }
    @{ Do = 'assert-text'; Id = 'SourceCurrencyButton'; Contains = 'USD'; Note = 'after swap: source USD' }
    @{ Do = 'shot'; Name = 'swapped' }
    @{ Do = 'invoke'; Id = 'SwapButton' }
    @{ Do = 'assert-text'; Id = 'SourceCurrencyButton'; Contains = 'EUR'; Note = 'second swap: source EUR' }

    # copy: toast visible then gone, clipboard = amount of the row (the engine restores it afterwards)
    @{ Do = 'invoke'; Id = 'RowCopyButton_USD' }
    @{ Do = 'assert-exists'; Id = 'CopiedToast'; Timeout = 3 }
    @{ Do = 'assert-ratio'; Num = @{ Clipboard = $true }; Den = @{ Within = 'FavoriteRow_USD'; Id = 'AmountText' }; Expected = 1; Tolerance = 0.0005; Note = 'clipboard = USD amount' }
    @{ Do = 'shot'; Name = 'toast' }
    @{ Do = 'assert-absent'; Id = 'CopiedToast'; Timeout = 8; Note = 'the toast disappears' }

    # clear: the cross and Escape empty the field, the caret stays in it, the source currency does not change
    @{ Do = 'value'; Id = 'FromAmountTextBox'; Value = '100 usd + 50 gbp' }
    @{ Do = 'assert-exists'; Id = 'ClearAmountButton'; Note = 'cross shown with text' }
    @{ Do = 'assert-disjoint'; A = @{ Id = 'FromAmountTextBox' }; B = @{ Id = 'ClearAmountButton' }; Note = 'long input: field / cross disjoint' }
    @{ Do = 'shot'; Name = 'clear-long' }
    @{ Do = 'select'; Id = 'FavoriteRow_USD'; Note = 'the field loses focus' }
    @{ Do = 'click'; Id = 'ClearAmountButton' }
    @{ Do = 'assert-text'; Id = 'FromAmountTextBox'; Prop = 'Value'; Regex = '^$'; Note = 'cross: field empty' }
    @{ Do = 'assert-absent'; Id = 'ClearAmountButton'; Note = 'nothing left to clear: no cross' }
    @{ Do = 'assert-absent'; Id = 'ErrorTextBlock'; Timeout = 1; Note = 'empty is not an error' }
    @{ Do = 'assert-text'; Id = 'SourceCurrencyButton'; Contains = 'EUR'; Note = 'source unchanged' }
    @{ Do = 'shot'; Name = 'cleared' }
    @{ Do = 'keys'; Keys = '1250'; Ms = 600 }
    @{ Do = 'assert-text'; Id = 'FromAmountTextBox'; Prop = 'Value'; Equals = '1250'; Note = 'focus in the field after the cross' }
    @{ Do = 'assert-ratio'; Num = @{ Within = 'FavoriteRow_USD'; Id = 'AmountText' }; Den = '{usd1250}'; Expected = 1; Tolerance = 0.0005 }
    @{ Do = 'hover'; Id = 'ClearAmountButton' }
    @{ Do = 'wait'; Ms = 1200 }
    @{ Do = 'shot'; Name = 'clear-hover'; Popups = $true }
    @{ Do = 'keys'; Keys = '{ESC}'; Ms = 600 }
    @{ Do = 'assert-text'; Id = 'FromAmountTextBox'; Prop = 'Value'; Regex = '^$'; Note = 'Escape: field empty' }
    @{ Do = 'keys'; Keys = '7'; Ms = 600 }
    @{ Do = 'assert-text'; Id = 'FromAmountTextBox'; Prop = 'Value'; Equals = '7'; Note = 'focus kept after Escape' }

    # clear while a row is edited (its field emptied): the previous amount must not come back
    @{ Do = 'value'; Id = 'FromAmountTextBox'; Value = '1250' }
    @{ Do = 'select'; Id = 'FavoriteRow_USD' }
    @{ Do = 'focus'; Id = 'FavoriteRow_USD' }
    @{ Do = 'keys'; Keys = '50'; Ms = 600 }
    @{ Do = 'assert-text'; Id = 'FromAmountTextBox'; Prop = 'Value'; Regex = '^(?!1250$).+'; Note = 'the edited row drives the amount' }
    @{ Do = 'keys'; Keys = '{BACKSPACE}{BACKSPACE}'; Ms = 600 }
    @{ Do = 'click'; Id = 'ClearAmountButton' }
    @{ Do = 'wait'; Ms = 600 }
    @{ Do = 'assert-text'; Id = 'FromAmountTextBox'; Prop = 'Value'; Regex = '^$'; Note = 'cross during a row edit: field still empty' }
    @{ Do = 'keys'; Keys = '8'; Ms = 600 }
    @{ Do = 'assert-text'; Id = 'FromAmountTextBox'; Prop = 'Value'; Equals = '8'; Note = 'focus in the amount, not in the row' }

    # caret: a click in the unfocused field puts the caret at the end of the text
    @{ Do = 'value'; Id = 'FromAmountTextBox'; Value = '1250' }
    @{ Do = 'select'; Id = 'FavoriteRow_USD'; Note = 'the field loses focus' }
    @{ Do = 'click'; Id = 'FromAmountTextBox'; X = 0.2; Note = 'click in the middle of the text, unfocused field' }
    @{ Do = 'keys'; Keys = '5'; Ms = 600 }
    @{ Do = 'assert-text'; Id = 'FromAmountTextBox'; Prop = 'Value'; Regex = '5$'; Note = 'the 5 is appended at the end' }
    @{ Do = 'assert-text'; Id = 'FromAmountTextBox'; Prop = 'Value'; Regex = '^12505$'; Note = 'original text intact before the 5' }
  )
}
