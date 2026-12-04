# 02c-temporary: temporary currencies. A target typed in the amount field ("150 eur usd") shows USD as a
# temporary row; so does a click on a currency of the picker. The temporary row carries a star (RowFavoriteButton_{CODE}) and
# a cross (RowCloseButton_{CODE}) next to the code (the sparkline stays visible); the star makes it a favorite (the buttons disappear),
# the cross removes it. FavoritesCount counts the displayed rows (favorites + temporary), the title is Currencies. Language forced to en-US; counter read as a number.
@{
  Id       = '02c-temporary'
  Title    = 'Temporary: typed target, picker, star, cross'
  Args     = @('--lang=en-US', '--theme=light', '--amount=100', '--favorites=GBP,JPY', '--selected=GBP')
  Requires = @('Interactive')
  Steps    = @(
    @{ Do = 'assert-exists'; Id = 'FavoriteRow_GBP'; Timeout = 10 }
    @{ Do = 'assert-ratio'; Num = @{ Id = 'FavoritesCount' }; Den = '1'; Expected = 2; Tolerance = 0; Note = 'counter = 2' }
    @{ Do = 'assert-absent'; Id = 'FavoriteRow_USD'; Note = 'USD is not shown at start' }
    @{ Do = 'assert-absent'; Id = 'RowFavoriteButton_GBP'; Note = 'a favorite has neither star nor cross' }
    @{ Do = 'assert-absent'; Id = 'RowCloseButton_GBP' }

    # typed target: "150 eur usd" shows USD as temporary
    @{ Do = 'value'; Id = 'FromAmountTextBox'; Value = '150 eur usd' }
    @{ Do = 'assert-exists'; Id = 'FavoriteRow_USD'; Timeout = 8; Note = 'USD shown as temporary' }
    @{ Do = 'assert-exists'; Id = 'RowFavoriteButton_USD'; Note = 'star of the temporary row' }
    @{ Do = 'assert-exists'; Id = 'RowCloseButton_USD'; Note = 'cross of the temporary row' }
    @{ Do = 'assert-text'; Within = 'FavoriteRow_USD'; Id = 'AmountText'; Regex = '\d'; Note = 'USD shown with an amount' }
    @{ Do = 'assert-ratio'; Num = @{ Id = 'FavoritesCount' }; Den = '1'; Expected = 3; Tolerance = 0; Note = 'counter = 3 (the temporary row counts as a row)' }
    @{ Do = 'shot'; Name = 'typed-temporary' }

    # cross: the temporary row disappears
    @{ Do = 'invoke'; Id = 'RowCloseButton_USD' }
    @{ Do = 'assert-absent'; Id = 'FavoriteRow_USD'; Timeout = 5; Note = 'USD closed' }
    @{ Do = 'assert-ratio'; Num = @{ Id = 'FavoritesCount' }; Den = '1'; Expected = 2; Tolerance = 0; Note = 'counter still 2' }

    # picker: a click on a currency shows it as temporary
    @{ Do = 'value'; Id = 'FromAmountTextBox'; Value = '100' }
    @{ Do = 'invoke'; Id = 'AddCurrencyButton' }
    @{ Do = 'assert-exists'; Id = 'CurrencyPickerSearchBox'; Timeout = 5 }
    @{ Do = 'value'; Id = 'CurrencyPickerSearchBox'; Value = 'CHF' }
    @{ Do = 'pick'; Within = 'CurrencyPickerResults'; Name = 'CHF, Swiss Franc' }
    @{ Do = 'assert-absent'; Id = 'CurrencyPickerSearchBox'; Timeout = 5; Note = 'picker closed' }
    @{ Do = 'assert-exists'; Id = 'FavoriteRow_CHF'; Timeout = 5; Note = 'CHF shown as temporary' }
    @{ Do = 'assert-exists'; Id = 'RowFavoriteButton_CHF'; Note = 'star present' }
    @{ Do = 'assert-exists'; Id = 'RowCloseButton_CHF'; Note = 'cross present' }
    @{ Do = 'assert-ratio'; Num = @{ Id = 'FavoritesCount' }; Den = '1'; Expected = 3; Tolerance = 0; Timeout = 5; Note = 'counter = 3 (temporary CHF counted)' }

    # star: the temporary row becomes a favorite
    @{ Do = 'invoke'; Id = 'RowFavoriteButton_CHF' }
    @{ Do = 'assert-absent'; Id = 'RowFavoriteButton_CHF'; Timeout = 5; Note = 'star button gone' }
    @{ Do = 'assert-absent'; Id = 'RowCloseButton_CHF'; Note = 'cross gone' }
    @{ Do = 'assert-exists'; Id = 'FavoriteRow_CHF'; Note = 'CHF stays shown' }
    @{ Do = 'assert-ratio'; Num = @{ Id = 'FavoritesCount' }; Den = '1'; Expected = 3; Tolerance = 0; Timeout = 5; Note = 'counter still 3 (promotion: the number of rows does not change)' }
    @{ Do = 'shot'; Name = 'became-favorite' }
  )
}
