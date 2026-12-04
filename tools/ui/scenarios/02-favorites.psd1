# 02-favorites : selection, ajout par le selecteur, suppression au clavier (Suppr), compteur, etat vide.
# (Le plafond de 12 est dans 02b-favorites-cap.)
# Langue forcee en-US : les noms du selecteur (« CHF, Swiss Franc ») sont alors connus ; le compteur
# (« 4 favorites ») est lu comme un nombre (assert-ratio), pas comme une chaine.
# FavoritesEmptyState (StackPanel sans peer UIA) n'est pas exposee : l'etat vide est verifie par l'absence de
# FavoritesList (masquee), compteur a 0 et capture.
@{
  Id       = '02-favorites'
  Title    = 'Favoris : selection, ajout, suppression, compteur, etat vide'
  Args     = @('--lang=en-US', '--theme=light', '--amount=100', '--favorites=USD,GBP,JPY', '--selected=USD')
  Requires = @('Interactive')
  Steps    = @(
    @{ Do = 'assert-exists'; Id = 'FavoriteRow_USD'; Timeout = 10 }
    @{ Do = 'assert-ratio'; Num = @{ Id = 'FavoritesCount' }; Den = '1'; Expected = 3; Tolerance = 0; Note = 'compteur = 3' }
    @{ Do = 'assert-exists'; Id = 'FavoriteRow_GBP' }
    @{ Do = 'assert-exists'; Id = 'FavoriteRow_JPY' }

    # selection : le graphe suit la favorite choisie
    @{ Do = 'assert-text'; Id = 'PairTextBlock'; Contains = 'USD'; Note = 'paire initiale vers USD' }
    @{ Do = 'select'; Id = 'FavoriteRow_GBP' }
    @{ Do = 'assert-text'; Id = 'PairTextBlock'; Contains = 'GBP'; Note = 'selection GBP : paire vers GBP' }
    @{ Do = 'select'; Id = 'FavoriteRow_JPY' }
    @{ Do = 'assert-text'; Id = 'PairTextBlock'; Contains = 'JPY'; Note = 'selection JPY : paire vers JPY' }

    # ajout par le selecteur de devises
    @{ Do = 'invoke'; Id = 'AddCurrencyButton' }
    @{ Do = 'assert-exists'; Id = 'CurrencyPickerSearchBox'; Timeout = 5 }
    @{ Do = 'value'; Id = 'CurrencyPickerSearchBox'; Value = 'CHF' }
    @{ Do = 'assert-exists'; Id = 'CurrencyPickerResults' }
    @{ Do = 'invoke'; Id = 'CurrencyPickerStar_CHF'; Note = 'etoile : ajout aux favorites' }
    @{ Do = 'assert-exists'; Id = 'FavoriteRow_CHF'; Timeout = 5; Note = 'CHF ajoutee' }
    @{ Do = 'assert-absent'; Id = 'CurrencyPickerSearchBox'; Timeout = 5; Note = 'selecteur ferme' }
    @{ Do = 'assert-ratio'; Num = @{ Id = 'FavoritesCount' }; Den = '1'; Expected = 4; Tolerance = 0; Note = 'compteur = 4' }
    @{ Do = 'assert-text'; Within = 'FavoriteRow_CHF'; Id = 'AmountText'; Regex = '\d'; Note = 'CHF affichee avec un montant' }
    @{ Do = 'shot'; Name = 'apres-ajout' }

    # suppression au clavier : Suppr sur la ligne selectionnee
    @{ Do = 'select'; Id = 'FavoriteRow_CHF' }
    @{ Do = 'keys'; Id = 'FavoriteRow_CHF'; Keys = '{DELETE}'; Ms = 600 }
    @{ Do = 'assert-absent'; Id = 'FavoriteRow_CHF'; Timeout = 5; Note = 'CHF supprimee' }
    @{ Do = 'assert-ratio'; Num = @{ Id = 'FavoritesCount' }; Den = '1'; Expected = 3; Tolerance = 0; Note = 'compteur revenu a 3' }
    @{ Do = 'assert-exists'; Id = 'FavoriteRow_USD'; Note = 'les autres lignes restent' }
    @{ Do = 'assert-exists'; Id = 'FavoriteRow_GBP' }
    @{ Do = 'assert-exists'; Id = 'FavoriteRow_JPY' }

    # etat vide : toutes les favorites supprimees une a une
    @{ Do = 'select'; Id = 'FavoriteRow_USD' }
    @{ Do = 'keys'; Id = 'FavoriteRow_USD'; Keys = '{DELETE}'; Ms = 600 }
    @{ Do = 'assert-absent'; Id = 'FavoriteRow_USD'; Timeout = 5 }
    @{ Do = 'select'; Id = 'FavoriteRow_GBP' }
    @{ Do = 'keys'; Id = 'FavoriteRow_GBP'; Keys = '{DELETE}'; Ms = 600 }
    @{ Do = 'assert-absent'; Id = 'FavoriteRow_GBP'; Timeout = 5 }
    @{ Do = 'select'; Id = 'FavoriteRow_JPY' }
    @{ Do = 'keys'; Id = 'FavoriteRow_JPY'; Keys = '{DELETE}'; Ms = 600 }
    @{ Do = 'assert-ratio'; Num = @{ Id = 'FavoritesCount' }; Den = '1'; Expected = 0; Tolerance = 0; Timeout = 8; Note = 'compteur = 0' }
    @{ Do = 'assert-absent'; Id = 'FavoritesList'; Timeout = 3; Note = 'liste masquee (etat vide)' }
    @{ Do = 'assert-text'; Id = 'AddCurrencyButton'; Prop = 'Enabled'; Equals = 'True'; Note = 'ajout possible' }
    @{ Do = 'shot'; Name = 'etat-vide' }
  )
}
