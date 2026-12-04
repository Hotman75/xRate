# 02-favorites: selection, adding from the picker, keyboard deletion (Delete), counter, empty state.
# (The cap of 12 is in 02b-favorites-cap.)
# Language forced to en-US: the picker names ("CHF, Swiss Franc") are then known; the counter
# ("4 favorites") is read as a number (assert-ratio), not as a string.
# FavoritesEmptyState (StackPanel without a UIA peer) is not exposed: the empty state is checked by the absence of
# FavoritesList (hidden), counter at 0 and a screenshot.
@{
  Id       = '02-favorites'
  Title    = 'Favorites: selection, add, delete, counter, empty state'
  Args     = @('--lang=en-US', '--theme=light', '--amount=100', '--favorites=USD,GBP,JPY', '--selected=USD')
  Requires = @('Interactive')
  Steps    = @(
    @{ Do = 'assert-exists'; Id = 'FavoriteRow_USD'; Timeout = 10 }
    @{ Do = 'assert-ratio'; Num = @{ Id = 'FavoritesCount' }; Den = '1'; Expected = 3; Tolerance = 0; Note = 'counter = 3' }
    @{ Do = 'assert-exists'; Id = 'FavoriteRow_GBP' }
    @{ Do = 'assert-exists'; Id = 'FavoriteRow_JPY' }

    # selection: the chart follows the chosen favorite
    @{ Do = 'assert-text'; Id = 'PairTextBlock'; Contains = 'USD'; Note = 'initial pair to USD' }
    @{ Do = 'select'; Id = 'FavoriteRow_GBP' }
    @{ Do = 'assert-text'; Id = 'PairTextBlock'; Contains = 'GBP'; Note = 'GBP selected: pair to GBP' }
    @{ Do = 'select'; Id = 'FavoriteRow_JPY' }
    @{ Do = 'assert-text'; Id = 'PairTextBlock'; Contains = 'JPY'; Note = 'JPY selected: pair to JPY' }

    # adding from the currency picker
    @{ Do = 'invoke'; Id = 'AddCurrencyButton' }
    @{ Do = 'assert-exists'; Id = 'CurrencyPickerSearchBox'; Timeout = 5 }
    @{ Do = 'value'; Id = 'CurrencyPickerSearchBox'; Value = 'CHF' }
    @{ Do = 'assert-exists'; Id = 'CurrencyPickerResults' }
    @{ Do = 'invoke'; Id = 'CurrencyPickerStar_CHF'; Note = 'star: add to favorites' }
    @{ Do = 'assert-exists'; Id = 'FavoriteRow_CHF'; Timeout = 5; Note = 'CHF added' }
    @{ Do = 'assert-absent'; Id = 'CurrencyPickerSearchBox'; Timeout = 5; Note = 'picker closed' }
    @{ Do = 'assert-ratio'; Num = @{ Id = 'FavoritesCount' }; Den = '1'; Expected = 4; Tolerance = 0; Note = 'counter = 4' }
    @{ Do = 'assert-text'; Within = 'FavoriteRow_CHF'; Id = 'AmountText'; Regex = '\d'; Note = 'CHF shown with an amount' }
    @{ Do = 'shot'; Name = 'after-add' }

    # keyboard deletion: Delete on the selected row
    @{ Do = 'select'; Id = 'FavoriteRow_CHF' }
    @{ Do = 'keys'; Id = 'FavoriteRow_CHF'; Keys = '{DELETE}'; Ms = 600 }
    @{ Do = 'assert-absent'; Id = 'FavoriteRow_CHF'; Timeout = 5; Note = 'CHF deleted' }
    @{ Do = 'assert-ratio'; Num = @{ Id = 'FavoritesCount' }; Den = '1'; Expected = 3; Tolerance = 0; Note = 'counter back to 3' }
    @{ Do = 'assert-exists'; Id = 'FavoriteRow_USD'; Note = 'the other rows remain' }
    @{ Do = 'assert-exists'; Id = 'FavoriteRow_GBP' }
    @{ Do = 'assert-exists'; Id = 'FavoriteRow_JPY' }

    # empty state: all favorites deleted one by one
    @{ Do = 'select'; Id = 'FavoriteRow_USD' }
    @{ Do = 'keys'; Id = 'FavoriteRow_USD'; Keys = '{DELETE}'; Ms = 600 }
    @{ Do = 'assert-absent'; Id = 'FavoriteRow_USD'; Timeout = 5 }
    @{ Do = 'select'; Id = 'FavoriteRow_GBP' }
    @{ Do = 'keys'; Id = 'FavoriteRow_GBP'; Keys = '{DELETE}'; Ms = 600 }
    @{ Do = 'assert-absent'; Id = 'FavoriteRow_GBP'; Timeout = 5 }
    @{ Do = 'select'; Id = 'FavoriteRow_JPY' }
    @{ Do = 'keys'; Id = 'FavoriteRow_JPY'; Keys = '{DELETE}'; Ms = 600 }
    @{ Do = 'assert-ratio'; Num = @{ Id = 'FavoritesCount' }; Den = '1'; Expected = 0; Tolerance = 0; Timeout = 8; Note = 'counter = 0' }
    @{ Do = 'assert-absent'; Id = 'FavoritesList'; Timeout = 3; Note = 'list hidden (empty state)' }
    @{ Do = 'assert-text'; Id = 'AddCurrencyButton'; Prop = 'Enabled'; Equals = 'True'; Note = 'adding is possible' }
    @{ Do = 'shot'; Name = 'empty-state' }
  )
}
