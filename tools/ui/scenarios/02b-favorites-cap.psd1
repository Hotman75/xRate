# 02b-favorites-cap : plafond de 12 favorites. Le depart a 5 favorites (le 6e, qui rend la liste defilante, est le
# cas de l ancien plantage AG_E_LAYOUT_CYCLE) ; les 7 suivantes sont ajoutees par l etoile du selecteur
# (CurrencyPickerStar_{CODE} : un clic sur la ligne n affiche plus qu une temporaire). A 12, « Add currency » reste actif (une
# temporaire est encore possible) ; une suppression au clavier ramene a 11. Langue forcee en-US ; compteur lu comme un nombre.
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
    @{ Do = 'invoke'; Id = 'CurrencyPickerStar_AUD'; Note = 'etoile : ajout aux favorites' }
    @{ Do = 'assert-absent'; Id = 'CurrencyPickerSearchBox'; Timeout = 5; Note = 'selecteur ferme' }
    @{ Do = 'assert-ratio'; Num = @{ Id = 'FavoritesCount' }; Den = '1'; Expected = 6; Tolerance = 0; Timeout = 8; Note = 'compteur = 6' }
    @{ Do = 'assert-text'; Id = 'AddCurrencyButton'; Prop = 'Enabled'; Equals = 'True'; Note = 'ajout possible (6 < 12)' }
    @{ Do = 'invoke'; Id = 'AddCurrencyButton' }
    @{ Do = 'assert-exists'; Id = 'CurrencyPickerSearchBox'; Timeout = 5 }
    @{ Do = 'value'; Id = 'CurrencyPickerSearchBox'; Value = 'CNY' }
    @{ Do = 'invoke'; Id = 'CurrencyPickerStar_CNY'; Note = 'etoile : ajout aux favorites' }
    @{ Do = 'assert-absent'; Id = 'CurrencyPickerSearchBox'; Timeout = 5; Note = 'selecteur ferme' }
    @{ Do = 'assert-ratio'; Num = @{ Id = 'FavoritesCount' }; Den = '1'; Expected = 7; Tolerance = 0; Timeout = 8; Note = 'compteur = 7' }
    @{ Do = 'assert-text'; Id = 'AddCurrencyButton'; Prop = 'Enabled'; Equals = 'True'; Note = 'ajout possible (7 < 12)' }
    @{ Do = 'invoke'; Id = 'AddCurrencyButton' }
    @{ Do = 'assert-exists'; Id = 'CurrencyPickerSearchBox'; Timeout = 5 }
    @{ Do = 'value'; Id = 'CurrencyPickerSearchBox'; Value = 'SEK' }
    @{ Do = 'invoke'; Id = 'CurrencyPickerStar_SEK'; Note = 'etoile : ajout aux favorites' }
    @{ Do = 'assert-absent'; Id = 'CurrencyPickerSearchBox'; Timeout = 5; Note = 'selecteur ferme' }
    @{ Do = 'assert-ratio'; Num = @{ Id = 'FavoritesCount' }; Den = '1'; Expected = 8; Tolerance = 0; Timeout = 8; Note = 'compteur = 8' }
    @{ Do = 'assert-text'; Id = 'AddCurrencyButton'; Prop = 'Enabled'; Equals = 'True'; Note = 'ajout possible (8 < 12)' }
    @{ Do = 'invoke'; Id = 'AddCurrencyButton' }
    @{ Do = 'assert-exists'; Id = 'CurrencyPickerSearchBox'; Timeout = 5 }
    @{ Do = 'value'; Id = 'CurrencyPickerSearchBox'; Value = 'NOK' }
    @{ Do = 'invoke'; Id = 'CurrencyPickerStar_NOK'; Note = 'etoile : ajout aux favorites' }
    @{ Do = 'assert-absent'; Id = 'CurrencyPickerSearchBox'; Timeout = 5; Note = 'selecteur ferme' }
    @{ Do = 'assert-ratio'; Num = @{ Id = 'FavoritesCount' }; Den = '1'; Expected = 9; Tolerance = 0; Timeout = 8; Note = 'compteur = 9' }
    @{ Do = 'assert-text'; Id = 'AddCurrencyButton'; Prop = 'Enabled'; Equals = 'True'; Note = 'ajout possible (9 < 12)' }
    @{ Do = 'invoke'; Id = 'AddCurrencyButton' }
    @{ Do = 'assert-exists'; Id = 'CurrencyPickerSearchBox'; Timeout = 5 }
    @{ Do = 'value'; Id = 'CurrencyPickerSearchBox'; Value = 'DKK' }
    @{ Do = 'invoke'; Id = 'CurrencyPickerStar_DKK'; Note = 'etoile : ajout aux favorites' }
    @{ Do = 'assert-absent'; Id = 'CurrencyPickerSearchBox'; Timeout = 5; Note = 'selecteur ferme' }
    @{ Do = 'assert-ratio'; Num = @{ Id = 'FavoritesCount' }; Den = '1'; Expected = 10; Tolerance = 0; Timeout = 8; Note = 'compteur = 10' }
    @{ Do = 'assert-text'; Id = 'AddCurrencyButton'; Prop = 'Enabled'; Equals = 'True'; Note = 'ajout possible (10 < 12)' }
    @{ Do = 'invoke'; Id = 'AddCurrencyButton' }
    @{ Do = 'assert-exists'; Id = 'CurrencyPickerSearchBox'; Timeout = 5 }
    @{ Do = 'value'; Id = 'CurrencyPickerSearchBox'; Value = 'PLN' }
    @{ Do = 'invoke'; Id = 'CurrencyPickerStar_PLN'; Note = 'etoile : ajout aux favorites' }
    @{ Do = 'assert-absent'; Id = 'CurrencyPickerSearchBox'; Timeout = 5; Note = 'selecteur ferme' }
    @{ Do = 'assert-ratio'; Num = @{ Id = 'FavoritesCount' }; Den = '1'; Expected = 11; Tolerance = 0; Timeout = 8; Note = 'compteur = 11' }
    @{ Do = 'assert-text'; Id = 'AddCurrencyButton'; Prop = 'Enabled'; Equals = 'True'; Note = 'ajout possible (11 < 12)' }
    @{ Do = 'invoke'; Id = 'AddCurrencyButton' }
    @{ Do = 'assert-exists'; Id = 'CurrencyPickerSearchBox'; Timeout = 5 }
    @{ Do = 'value'; Id = 'CurrencyPickerSearchBox'; Value = 'NZD' }
    @{ Do = 'invoke'; Id = 'CurrencyPickerStar_NZD'; Note = 'etoile : ajout aux favorites' }
    @{ Do = 'assert-absent'; Id = 'CurrencyPickerSearchBox'; Timeout = 5; Note = 'selecteur ferme' }
    @{ Do = 'assert-ratio'; Num = @{ Id = 'FavoritesCount' }; Den = '1'; Expected = 12; Tolerance = 0; Timeout = 8; Note = 'compteur = 12' }
    @{ Do = 'assert-text'; Id = 'AddCurrencyButton'; Prop = 'Enabled'; Equals = 'True'; Note = 'plafond de favorites : ajout reste possible (une temporaire l est encore)' }
    @{ Do = 'shot'; Name = 'plafond' }

    # a 12 favorites, choisir une devise dans le selecteur l'affiche encore en temporaire (le compteur compte les lignes affichees)
    @{ Do = 'invoke'; Id = 'AddCurrencyButton' }
    @{ Do = 'assert-exists'; Id = 'CurrencyPickerSearchBox'; Timeout = 5 }
    @{ Do = 'value'; Id = 'CurrencyPickerSearchBox'; Value = 'ZAR' }
    @{ Do = 'pick'; Within = 'CurrencyPickerResults'; Name = 'ZAR, South African Rand' }
    @{ Do = 'assert-exists'; Id = 'FavoriteRow_ZAR'; Timeout = 5; Note = 'ZAR affichee en temporaire' }
    @{ Do = 'assert-exists'; Id = 'RowFavoriteButton_ZAR'; Note = 'etoile de la ligne temporaire' }
    @{ Do = 'assert-ratio'; Num = @{ Id = 'FavoritesCount' }; Den = '1'; Expected = 13; Tolerance = 0; Note = 'compteur = 13 (12 favorites + 1 temporaire : il compte les lignes)' }
    @{ Do = 'invoke'; Id = 'RowCloseButton_ZAR' }
    @{ Do = 'assert-absent'; Id = 'FavoriteRow_ZAR'; Timeout = 5; Note = 'temporaire fermee' }

    # Suppr sur la selection (USD, selectionnee au depart) : le plafond se leve
    @{ Do = 'select'; Id = 'FavoriteRow_USD' }
    @{ Do = 'keys'; Id = 'FavoriteRow_USD'; Keys = '{DELETE}'; Ms = 600 }
    @{ Do = 'assert-absent'; Id = 'FavoriteRow_USD'; Timeout = 5; Note = 'USD supprimee' }
    @{ Do = 'assert-ratio'; Num = @{ Id = 'FavoritesCount' }; Den = '1'; Expected = 11; Tolerance = 0; Note = 'compteur = 11' }
    @{ Do = 'assert-text'; Id = 'AddCurrencyButton'; Prop = 'Enabled'; Equals = 'True'; Note = 'ajout de nouveau possible' }
  )
}
