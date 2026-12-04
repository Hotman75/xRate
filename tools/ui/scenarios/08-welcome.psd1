# 08-welcome : accueil complet (--screen=welcome) : titre, devise source par le selecteur, retrait puis ajout d'une
# favorite, case « notification area », « Get started », puis verification de la vue principale (source et favorites
# choisies). Langue forcee en-US (noms du selecteur connus). Les lignes de l'accueil n'ont pas d'AutomationId : le
# retrait vise le premier WelcomeRemoveFavoriteButton (ligne USD) ; le resultat est verifie dans la vue principale.
@{
  Id       = '08-welcome'
  Title    = 'Accueil : source, favorites, demarrage jusqu a la vue principale'
  Args     = @('--lang=en-US', '--theme=light', '--screen=welcome')
  Requires = @('Interactive')
  Steps    = @(
    @{ Do = 'assert-exists'; Id = 'WelcomeDialog'; Timeout = 15 }
    @{ Do = 'assert-exists'; Id = 'WelcomeTitle' }
    @{ Do = 'assert-exists'; Id = 'WelcomeMessage' }
    @{ Do = 'assert-exists'; Id = 'WelcomeSourceButton' }
    @{ Do = 'assert-exists'; Id = 'WelcomeFavoritesList' }
    @{ Do = 'assert-exists'; Id = 'WelcomeGetStartedButton' }
    @{ Do = 'assert-exists'; Id = 'WelcomeSkipButton' }
    @{ Do = 'assert-inside'; Id = 'WelcomeGetStartedButton'; Note = 'bouton de validation dans la fenetre' }
    @{ Do = 'shot'; Name = 'accueil' }

    # devise source : selecteur, choix de GBP
    @{ Do = 'invoke'; Id = 'WelcomeSourceButton' }
    @{ Do = 'assert-exists'; Id = 'CurrencyPickerSearchBox'; Timeout = 5; Note = 'selecteur de la source ouvert' }
    @{ Do = 'value'; Id = 'CurrencyPickerSearchBox'; Value = 'GBP' }
    @{ Do = 'pick'; Within = 'CurrencyPickerResults'; Name = 'GBP, British Pound' }
    @{ Do = 'assert-absent'; Id = 'CurrencyPickerSearchBox'; Timeout = 5; Note = 'selecteur ferme' }
    @{ Do = 'assert-exists'; Id = 'WelcomeGetStartedButton'; Timeout = 5; Note = 'retour a l accueil' }

    # favorites : retrait de la premiere ligne, ajout de NZD par le selecteur
    @{ Do = 'invoke'; Id = 'WelcomeRemoveFavoriteButton' }
    @{ Do = 'invoke'; Id = 'WelcomeAddFavoriteButton' }
    @{ Do = 'assert-exists'; Id = 'CurrencyPickerSearchBox'; Timeout = 5; Note = 'selecteur des favorites ouvert' }
    @{ Do = 'value'; Id = 'CurrencyPickerSearchBox'; Value = 'NZD' }
    @{ Do = 'pick'; Within = 'CurrencyPickerResults'; Name = 'NZD, New Zealand Dollar' }
    @{ Do = 'assert-absent'; Id = 'CurrencyPickerSearchBox'; Timeout = 5 }
    @{ Do = 'assert-exists'; Id = 'WelcomeGetStartedButton'; Timeout = 5 }
    @{ Do = 'shot'; Name = 'choix' }

    # case « notification area » : basculable
    @{ Do = 'assert-toggle'; Id = 'WelcomeStayInTrayCheckBox'; State = 'Off'; Note = 'case decochee par defaut' }
    @{ Do = 'toggle'; Id = 'WelcomeStayInTrayCheckBox'; State = 'On' }
    @{ Do = 'assert-toggle'; Id = 'WelcomeStayInTrayCheckBox'; State = 'On' }

    # Get started : la vue principale reflete les choix
    @{ Do = 'invoke'; Id = 'WelcomeGetStartedButton' }
    @{ Do = 'assert-absent'; Id = 'WelcomeDialog'; Timeout = 8; Note = 'accueil ferme' }
    @{ Do = 'assert-exists'; Id = 'FavoritesList'; Timeout = 8; Note = 'vue principale affichee' }
    @{ Do = 'assert-text'; Id = 'SourceCurrencyButton'; Contains = 'GBP'; Note = 'source = GBP' }
    @{ Do = 'assert-exists'; Id = 'FavoriteRow_NZD'; Timeout = 5; Note = 'favorite NZD ajoutee' }
    @{ Do = 'assert-absent'; Id = 'FavoriteRow_USD'; Note = 'favorite USD retiree' }
    @{ Do = 'assert-exists'; Id = 'FavoriteRow_JPY' }
    @{ Do = 'assert-ratio'; Num = @{ Id = 'FavoritesCount' }; Den = '1'; Expected = 5; Tolerance = 0; Note = 'compteur = 5 (5 - 1 + 1)' }
    @{ Do = 'shot'; Name = 'vue-principale' }
  )
}
