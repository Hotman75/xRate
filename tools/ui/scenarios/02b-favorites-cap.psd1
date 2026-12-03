# 02b-favorites-cap : plafond de 12 favorites. Le depart a 5 favorites (le 6e, qui rend la liste defilante, est le
# cas de l ancien plantage AG_E_LAYOUT_CYCLE) ; les 7 suivantes sont ajoutees par le selecteur, la 12e desactive « Add currency »
# et une suppression au clavier le reactive. Langue forcee en-US (noms du selecteur connus) ; compteur lu comme un nombre.
@{
  Id       = '02b-favorites-cap'
  Title    = 'Favoris : plafond de 12'
  Args     = @('--lang=en-US', '--theme=light', '--amount=100', '--selected=USD', '--favorites=USD,GBP,JPY,CHF,CAD')
  Requires = @('Interactive')
  Steps    = @(
    @{ Do = 'assert-exists'; Id = 'FavoritesCount'; Timeout = 15 }
    @{ Do = 'assert-ratio'; Num = @{ Id = 'FavoritesCount' }; Den = '1'; Expected = 5; Tolerance = 0; Note = 'compteur = 5' }
    @{ Do = 'assert-text'; Id = 'AddCurrencyButton'; Prop = 'Enabled'; Equals = 'True'; Note = 'ajout possible (5 < 12)' }
    @{ Do = 'invoke'; Id = 'AddCurrencyButton' }
    @{ Do = 'assert-exists'; Id = 'CurrencyPickerSearchBox'; Timeout = 5 }
    @{ Do = 'value'; Id = 'CurrencyPickerSearchBox'; Value = 'AUD' }
    @{ Do = 'pick'; Within = 'CurrencyPickerResults'; Name = 'AUD, Australian Dollar' }
    @{ Do = 'assert-absent'; Id = 'CurrencyPickerSearchBox'; Timeout = 5; Note = 'selecteur ferme' }
    @{ Do = 'assert-ratio'; Num = @{ Id = 'FavoritesCount' }; Den = '1'; Expected = 6; Tolerance = 0; Timeout = 8; Note = 'compteur = 6' }
    @{ Do = 'assert-text'; Id = 'AddCurrencyButton'; Prop = 'Enabled'; Equals = 'True'; Note = 'ajout possible (6 < 12)' }
    @{ Do = 'invoke'; Id = 'AddCurrencyButton' }
    @{ Do = 'assert-exists'; Id = 'CurrencyPickerSearchBox'; Timeout = 5 }
    @{ Do = 'value'; Id = 'CurrencyPickerSearchBox'; Value = 'CNY' }
    @{ Do = 'pick'; Within = 'CurrencyPickerResults'; Name = 'CNY, Chinese Yuan' }
    @{ Do = 'assert-absent'; Id = 'CurrencyPickerSearchBox'; Timeout = 5; Note = 'selecteur ferme' }
    @{ Do = 'assert-ratio'; Num = @{ Id = 'FavoritesCount' }; Den = '1'; Expected = 7; Tolerance = 0; Timeout = 8; Note = 'compteur = 7' }
    @{ Do = 'assert-text'; Id = 'AddCurrencyButton'; Prop = 'Enabled'; Equals = 'True'; Note = 'ajout possible (7 < 12)' }
    @{ Do = 'invoke'; Id = 'AddCurrencyButton' }
    @{ Do = 'assert-exists'; Id = 'CurrencyPickerSearchBox'; Timeout = 5 }
    @{ Do = 'value'; Id = 'CurrencyPickerSearchBox'; Value = 'SEK' }
    @{ Do = 'pick'; Within = 'CurrencyPickerResults'; Name = 'SEK, Swedish Krona' }
    @{ Do = 'assert-absent'; Id = 'CurrencyPickerSearchBox'; Timeout = 5; Note = 'selecteur ferme' }
    @{ Do = 'assert-ratio'; Num = @{ Id = 'FavoritesCount' }; Den = '1'; Expected = 8; Tolerance = 0; Timeout = 8; Note = 'compteur = 8' }
    @{ Do = 'assert-text'; Id = 'AddCurrencyButton'; Prop = 'Enabled'; Equals = 'True'; Note = 'ajout possible (8 < 12)' }
    @{ Do = 'invoke'; Id = 'AddCurrencyButton' }
    @{ Do = 'assert-exists'; Id = 'CurrencyPickerSearchBox'; Timeout = 5 }
    @{ Do = 'value'; Id = 'CurrencyPickerSearchBox'; Value = 'NOK' }
    @{ Do = 'pick'; Within = 'CurrencyPickerResults'; Name = 'NOK, Norwegian Krone' }
    @{ Do = 'assert-absent'; Id = 'CurrencyPickerSearchBox'; Timeout = 5; Note = 'selecteur ferme' }
    @{ Do = 'assert-ratio'; Num = @{ Id = 'FavoritesCount' }; Den = '1'; Expected = 9; Tolerance = 0; Timeout = 8; Note = 'compteur = 9' }
    @{ Do = 'assert-text'; Id = 'AddCurrencyButton'; Prop = 'Enabled'; Equals = 'True'; Note = 'ajout possible (9 < 12)' }
    @{ Do = 'invoke'; Id = 'AddCurrencyButton' }
    @{ Do = 'assert-exists'; Id = 'CurrencyPickerSearchBox'; Timeout = 5 }
    @{ Do = 'value'; Id = 'CurrencyPickerSearchBox'; Value = 'DKK' }
    @{ Do = 'pick'; Within = 'CurrencyPickerResults'; Name = 'DKK, Danish Krone' }
    @{ Do = 'assert-absent'; Id = 'CurrencyPickerSearchBox'; Timeout = 5; Note = 'selecteur ferme' }
    @{ Do = 'assert-ratio'; Num = @{ Id = 'FavoritesCount' }; Den = '1'; Expected = 10; Tolerance = 0; Timeout = 8; Note = 'compteur = 10' }
    @{ Do = 'assert-text'; Id = 'AddCurrencyButton'; Prop = 'Enabled'; Equals = 'True'; Note = 'ajout possible (10 < 12)' }
    @{ Do = 'invoke'; Id = 'AddCurrencyButton' }
    @{ Do = 'assert-exists'; Id = 'CurrencyPickerSearchBox'; Timeout = 5 }
    @{ Do = 'value'; Id = 'CurrencyPickerSearchBox'; Value = 'PLN' }
    @{ Do = 'pick'; Within = 'CurrencyPickerResults'; Name = 'PLN, Polish Zloty' }
    @{ Do = 'assert-absent'; Id = 'CurrencyPickerSearchBox'; Timeout = 5; Note = 'selecteur ferme' }
    @{ Do = 'assert-ratio'; Num = @{ Id = 'FavoritesCount' }; Den = '1'; Expected = 11; Tolerance = 0; Timeout = 8; Note = 'compteur = 11' }
    @{ Do = 'assert-text'; Id = 'AddCurrencyButton'; Prop = 'Enabled'; Equals = 'True'; Note = 'ajout possible (11 < 12)' }
    @{ Do = 'invoke'; Id = 'AddCurrencyButton' }
    @{ Do = 'assert-exists'; Id = 'CurrencyPickerSearchBox'; Timeout = 5 }
    @{ Do = 'value'; Id = 'CurrencyPickerSearchBox'; Value = 'NZD' }
    @{ Do = 'pick'; Within = 'CurrencyPickerResults'; Name = 'NZD, New Zealand Dollar' }
    @{ Do = 'assert-absent'; Id = 'CurrencyPickerSearchBox'; Timeout = 5; Note = 'selecteur ferme' }
    @{ Do = 'assert-ratio'; Num = @{ Id = 'FavoritesCount' }; Den = '1'; Expected = 12; Tolerance = 0; Timeout = 8; Note = 'compteur = 12' }
    @{ Do = 'assert-text'; Id = 'AddCurrencyButton'; Prop = 'Enabled'; Equals = 'False'; Note = 'plafond : ajout desactive' }
    @{ Do = 'assert-text'; Id = 'AddCurrencyButton'; Prop = 'HelpText'; Regex = '12'; Note = 'plafond : message mentionnant 12' }
    @{ Do = 'shot'; Name = 'plafond' }

    # Suppr sur la selection (USD, selectionnee au depart) : le plafond se leve
    @{ Do = 'select'; Id = 'FavoriteRow_USD' }
    @{ Do = 'keys'; Id = 'FavoriteRow_USD'; Keys = '{DELETE}'; Ms = 600 }
    @{ Do = 'assert-absent'; Id = 'FavoriteRow_USD'; Timeout = 5; Note = 'USD supprimee' }
    @{ Do = 'assert-ratio'; Num = @{ Id = 'FavoritesCount' }; Den = '1'; Expected = 11; Tolerance = 0; Note = 'compteur = 11' }
    @{ Do = 'assert-text'; Id = 'AddCurrencyButton'; Prop = 'Enabled'; Equals = 'True'; Note = 'ajout de nouveau possible' }
  )
}
