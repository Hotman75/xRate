# 02b-favorites-cap: cap of 12 favorites. It starts with 5 favorites (the 6th, which makes the list scrollable, is the
# case of the old AG_E_LAYOUT_CYCLE crash); the next 7 are added with the picker star
# (CurrencyPickerStar_{CODE}: a click on the row only shows a temporary currency). At 12, "Add currency" stays enabled (a
# temporary one is still possible); a keyboard deletion goes back to 11. Language forced to en-US; counter read as a number.
@{
  Id       = '02b-favorites-cap'
  Title    = 'Favorites: cap of 12'
  Args     = @('--lang=en-US', '--theme=light', '--amount=100', '--selected=USD', '--favorites=USD,GBP,JPY,CHF,CAD')
  Requires = @('Interactive')
  Steps    = @(
    @{ Do = 'assert-exists'; Id = 'FavoritesCount'; Timeout = 15 }
    @{ Do = 'assert-ratio'; Num = @{ Id = 'FavoritesCount' }; Den = '1'; Expected = 5; Tolerance = 0; Note = 'counter = 5' }
    @{ Do = 'assert-text'; Id = 'AddCurrencyButton'; Prop = 'Enabled'; Equals = 'True'; Note = 'adding is possible (5 < 12)' }
    @{ Do = 'invoke'; Id = 'AddCurrencyButton' }
    @{ Do = 'assert-exists'; Id = 'CurrencyPickerSearchBox'; Timeout = 5 }
    @{ Do = 'value'; Id = 'CurrencyPickerSearchBox'; Value = 'AUD' }
    @{ Do = 'invoke'; Id = 'CurrencyPickerStar_AUD'; Note = 'star: add to favorites' }
    @{ Do = 'assert-absent'; Id = 'CurrencyPickerSearchBox'; Timeout = 5; Note = 'picker closed' }
    @{ Do = 'assert-ratio'; Num = @{ Id = 'FavoritesCount' }; Den = '1'; Expected = 6; Tolerance = 0; Timeout = 8; Note = 'counter = 6' }
    @{ Do = 'assert-text'; Id = 'AddCurrencyButton'; Prop = 'Enabled'; Equals = 'True'; Note = 'adding is possible (6 < 12)' }
    @{ Do = 'invoke'; Id = 'AddCurrencyButton' }
    @{ Do = 'assert-exists'; Id = 'CurrencyPickerSearchBox'; Timeout = 5 }
    @{ Do = 'value'; Id = 'CurrencyPickerSearchBox'; Value = 'CNY' }
    @{ Do = 'invoke'; Id = 'CurrencyPickerStar_CNY'; Note = 'star: add to favorites' }
    @{ Do = 'assert-absent'; Id = 'CurrencyPickerSearchBox'; Timeout = 5; Note = 'picker closed' }
    @{ Do = 'assert-ratio'; Num = @{ Id = 'FavoritesCount' }; Den = '1'; Expected = 7; Tolerance = 0; Timeout = 8; Note = 'counter = 7' }
    @{ Do = 'assert-text'; Id = 'AddCurrencyButton'; Prop = 'Enabled'; Equals = 'True'; Note = 'adding is possible (7 < 12)' }
    @{ Do = 'invoke'; Id = 'AddCurrencyButton' }
    @{ Do = 'assert-exists'; Id = 'CurrencyPickerSearchBox'; Timeout = 5 }
    @{ Do = 'value'; Id = 'CurrencyPickerSearchBox'; Value = 'SEK' }
    @{ Do = 'invoke'; Id = 'CurrencyPickerStar_SEK'; Note = 'star: add to favorites' }
    @{ Do = 'assert-absent'; Id = 'CurrencyPickerSearchBox'; Timeout = 5; Note = 'picker closed' }
    @{ Do = 'assert-ratio'; Num = @{ Id = 'FavoritesCount' }; Den = '1'; Expected = 8; Tolerance = 0; Timeout = 8; Note = 'counter = 8' }
    @{ Do = 'assert-text'; Id = 'AddCurrencyButton'; Prop = 'Enabled'; Equals = 'True'; Note = 'adding is possible (8 < 12)' }
    @{ Do = 'invoke'; Id = 'AddCurrencyButton' }
    @{ Do = 'assert-exists'; Id = 'CurrencyPickerSearchBox'; Timeout = 5 }
    @{ Do = 'value'; Id = 'CurrencyPickerSearchBox'; Value = 'NOK' }
    @{ Do = 'invoke'; Id = 'CurrencyPickerStar_NOK'; Note = 'star: add to favorites' }
    @{ Do = 'assert-absent'; Id = 'CurrencyPickerSearchBox'; Timeout = 5; Note = 'picker closed' }
    @{ Do = 'assert-ratio'; Num = @{ Id = 'FavoritesCount' }; Den = '1'; Expected = 9; Tolerance = 0; Timeout = 8; Note = 'counter = 9' }
    @{ Do = 'assert-text'; Id = 'AddCurrencyButton'; Prop = 'Enabled'; Equals = 'True'; Note = 'adding is possible (9 < 12)' }
    @{ Do = 'invoke'; Id = 'AddCurrencyButton' }
    @{ Do = 'assert-exists'; Id = 'CurrencyPickerSearchBox'; Timeout = 5 }
    @{ Do = 'value'; Id = 'CurrencyPickerSearchBox'; Value = 'DKK' }
    @{ Do = 'invoke'; Id = 'CurrencyPickerStar_DKK'; Note = 'star: add to favorites' }
    @{ Do = 'assert-absent'; Id = 'CurrencyPickerSearchBox'; Timeout = 5; Note = 'picker closed' }
    @{ Do = 'assert-ratio'; Num = @{ Id = 'FavoritesCount' }; Den = '1'; Expected = 10; Tolerance = 0; Timeout = 8; Note = 'counter = 10' }
    @{ Do = 'assert-text'; Id = 'AddCurrencyButton'; Prop = 'Enabled'; Equals = 'True'; Note = 'adding is possible (10 < 12)' }
    @{ Do = 'invoke'; Id = 'AddCurrencyButton' }
    @{ Do = 'assert-exists'; Id = 'CurrencyPickerSearchBox'; Timeout = 5 }
    @{ Do = 'value'; Id = 'CurrencyPickerSearchBox'; Value = 'PLN' }
    @{ Do = 'invoke'; Id = 'CurrencyPickerStar_PLN'; Note = 'star: add to favorites' }
    @{ Do = 'assert-absent'; Id = 'CurrencyPickerSearchBox'; Timeout = 5; Note = 'picker closed' }
    @{ Do = 'assert-ratio'; Num = @{ Id = 'FavoritesCount' }; Den = '1'; Expected = 11; Tolerance = 0; Timeout = 8; Note = 'counter = 11' }
    @{ Do = 'assert-text'; Id = 'AddCurrencyButton'; Prop = 'Enabled'; Equals = 'True'; Note = 'adding is possible (11 < 12)' }
    @{ Do = 'invoke'; Id = 'AddCurrencyButton' }
    @{ Do = 'assert-exists'; Id = 'CurrencyPickerSearchBox'; Timeout = 5 }
    @{ Do = 'value'; Id = 'CurrencyPickerSearchBox'; Value = 'NZD' }
    @{ Do = 'invoke'; Id = 'CurrencyPickerStar_NZD'; Note = 'star: add to favorites' }
    @{ Do = 'assert-absent'; Id = 'CurrencyPickerSearchBox'; Timeout = 5; Note = 'picker closed' }
    @{ Do = 'assert-ratio'; Num = @{ Id = 'FavoritesCount' }; Den = '1'; Expected = 12; Tolerance = 0; Timeout = 8; Note = 'counter = 12' }
    @{ Do = 'assert-text'; Id = 'AddCurrencyButton'; Prop = 'Enabled'; Equals = 'True'; Note = 'favorites cap reached: adding stays possible (a temporary one still is)' }
    @{ Do = 'shot'; Name = 'cap' }

    # at 12 favorites, choosing a currency in the picker still shows it as temporary (the counter counts the displayed rows)
    @{ Do = 'invoke'; Id = 'AddCurrencyButton' }
    @{ Do = 'assert-exists'; Id = 'CurrencyPickerSearchBox'; Timeout = 5 }
    @{ Do = 'value'; Id = 'CurrencyPickerSearchBox'; Value = 'ZAR' }
    @{ Do = 'pick'; Within = 'CurrencyPickerResults'; Name = 'ZAR, South African Rand' }
    @{ Do = 'assert-exists'; Id = 'FavoriteRow_ZAR'; Timeout = 5; Note = 'ZAR shown as temporary' }
    @{ Do = 'assert-exists'; Id = 'RowFavoriteButton_ZAR'; Note = 'star of the temporary row' }
    @{ Do = 'assert-ratio'; Num = @{ Id = 'FavoritesCount' }; Den = '1'; Expected = 13; Tolerance = 0; Note = 'counter = 13 (12 favorites + 1 temporary: it counts the rows)' }
    @{ Do = 'invoke'; Id = 'RowCloseButton_ZAR' }
    @{ Do = 'assert-absent'; Id = 'FavoriteRow_ZAR'; Timeout = 5; Note = 'temporary closed' }

    # Delete on the selection (USD, selected at start): the cap is lifted
    @{ Do = 'select'; Id = 'FavoriteRow_USD' }
    @{ Do = 'keys'; Id = 'FavoriteRow_USD'; Keys = '{DELETE}'; Ms = 600 }
    @{ Do = 'assert-absent'; Id = 'FavoriteRow_USD'; Timeout = 5; Note = 'USD deleted' }
    @{ Do = 'assert-ratio'; Num = @{ Id = 'FavoritesCount' }; Den = '1'; Expected = 11; Tolerance = 0; Note = 'counter = 11' }
    @{ Do = 'assert-text'; Id = 'AddCurrencyButton'; Prop = 'Enabled'; Equals = 'True'; Note = 'adding is possible again' }
  )
}
