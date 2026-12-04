# 02c-temporary (retours 2.0, §1.3) : devises temporaires. Une cible tapee dans le champ montant (« 150 eur usd ») affiche USD en
# temporaire ; un clic sur une devise du selecteur aussi. La ligne temporaire porte une etoile (RowFavoriteButton_{CODE}) et
# une croix (RowCloseButton_{CODE}) a cote du code (la mini-courbe reste affichee) ; l'etoile en fait une favorite (les boutons disparaissent),
# la croix la retire. FavoritesCount compte les lignes affichees (favorites + temporaires), le titre est Currencies. Langue forcee en-US ; compteur lu comme un nombre.
@{
  Id       = '02c-temporary'
  Title    = 'Temporaires : cible tapee, selecteur, etoile, croix'
  Args     = @('--lang=en-US', '--theme=light', '--amount=100', '--favorites=GBP,JPY', '--selected=GBP')
  Requires = @('Interactive')
  Steps    = @(
    @{ Do = 'assert-exists'; Id = 'FavoriteRow_GBP'; Timeout = 10 }
    @{ Do = 'assert-ratio'; Num = @{ Id = 'FavoritesCount' }; Den = '1'; Expected = 2; Tolerance = 0; Note = 'compteur = 2' }
    @{ Do = 'assert-absent'; Id = 'FavoriteRow_USD'; Note = 'USD n est pas affichee au depart' }
    @{ Do = 'assert-absent'; Id = 'RowFavoriteButton_GBP'; Note = 'une favorite n a ni etoile ni croix' }
    @{ Do = 'assert-absent'; Id = 'RowCloseButton_GBP' }

    # cible tapee : « 150 eur usd » affiche USD en temporaire
    @{ Do = 'value'; Id = 'FromAmountTextBox'; Value = '150 eur usd' }
    @{ Do = 'assert-exists'; Id = 'FavoriteRow_USD'; Timeout = 8; Note = 'USD affichee en temporaire' }
    @{ Do = 'assert-exists'; Id = 'RowFavoriteButton_USD'; Note = 'etoile de la ligne temporaire' }
    @{ Do = 'assert-exists'; Id = 'RowCloseButton_USD'; Note = 'croix de la ligne temporaire' }
    @{ Do = 'assert-text'; Within = 'FavoriteRow_USD'; Id = 'AmountText'; Regex = '\d'; Note = 'USD affichee avec un montant' }
    @{ Do = 'assert-ratio'; Num = @{ Id = 'FavoritesCount' }; Den = '1'; Expected = 3; Tolerance = 0; Note = 'compteur = 3 (la temporaire compte comme ligne)' }
    @{ Do = 'shot'; Name = 'temporaire-tapee' }

    # croix : la temporaire disparait
    @{ Do = 'invoke'; Id = 'RowCloseButton_USD' }
    @{ Do = 'assert-absent'; Id = 'FavoriteRow_USD'; Timeout = 5; Note = 'USD fermee' }
    @{ Do = 'assert-ratio'; Num = @{ Id = 'FavoritesCount' }; Den = '1'; Expected = 2; Tolerance = 0; Note = 'compteur toujours 2' }

    # selecteur : un clic sur une devise l'affiche en temporaire
    @{ Do = 'value'; Id = 'FromAmountTextBox'; Value = '100' }
    @{ Do = 'invoke'; Id = 'AddCurrencyButton' }
    @{ Do = 'assert-exists'; Id = 'CurrencyPickerSearchBox'; Timeout = 5 }
    @{ Do = 'value'; Id = 'CurrencyPickerSearchBox'; Value = 'CHF' }
    @{ Do = 'pick'; Within = 'CurrencyPickerResults'; Name = 'CHF, Swiss Franc' }
    @{ Do = 'assert-absent'; Id = 'CurrencyPickerSearchBox'; Timeout = 5; Note = 'selecteur ferme' }
    @{ Do = 'assert-exists'; Id = 'FavoriteRow_CHF'; Timeout = 5; Note = 'CHF affichee en temporaire' }
    @{ Do = 'assert-exists'; Id = 'RowFavoriteButton_CHF'; Note = 'etoile presente' }
    @{ Do = 'assert-exists'; Id = 'RowCloseButton_CHF'; Note = 'croix presente' }
    @{ Do = 'assert-ratio'; Num = @{ Id = 'FavoritesCount' }; Den = '1'; Expected = 3; Tolerance = 0; Timeout = 5; Note = 'compteur = 3 (temporaire CHF comptee)' }

    # etoile : la temporaire devient favorite
    @{ Do = 'invoke'; Id = 'RowFavoriteButton_CHF' }
    @{ Do = 'assert-absent'; Id = 'RowFavoriteButton_CHF'; Timeout = 5; Note = 'bouton etoile disparu' }
    @{ Do = 'assert-absent'; Id = 'RowCloseButton_CHF'; Note = 'croix disparue' }
    @{ Do = 'assert-exists'; Id = 'FavoriteRow_CHF'; Note = 'CHF reste affichee' }
    @{ Do = 'assert-ratio'; Num = @{ Id = 'FavoritesCount' }; Den = '1'; Expected = 3; Tolerance = 0; Timeout = 5; Note = 'compteur toujours 3 (promotion : le nombre de lignes ne change pas)' }
    @{ Do = 'shot'; Name = 'devenue-favorite' }
  )
}
