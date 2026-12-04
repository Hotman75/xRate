# 01-input : montant, expression, erreur, proportionnalite, inversion, toast de copie et presse-papiers.
# Langue forcee en-US (seul usage : le nom des boutons n'est pas lu, mais le format regional est fige pour la lisibilite
# des rapports) ; toutes les valeurs numeriques sont comparees par rapports (assert-ratio), jamais en chaine.
@{
  Id       = '01-input'
  Title    = 'Saisie : montant, expression, erreur, inversion, copie'
  Args     = @('--lang=en-US', '--theme=light', '--amount=1250', '--favorites=USD,GBP,JPY', '--selected=USD')
  Requires = @('Interactive', 'Clipboard')
  Steps    = @(
    @{ Do = 'assert-exists'; Id = 'FromAmountTextBox'; Timeout = 10 }
    @{ Do = 'assert-text'; Id = 'FromAmountTextBox'; Prop = 'Value'; Equals = '1250' }
    @{ Do = 'assert-absent'; Id = 'ErrorTextBlock'; Timeout = 1; Note = 'aucune erreur au depart' }
    @{ Do = 'assert-absent'; Id = 'CopiedToast'; Timeout = 1; Note = 'pas de toast au depart' }
    @{ Do = 'assert-text'; Within = 'FavoriteRow_USD'; Id = 'AmountText'; Regex = '\d'; Save = 'usd1250' }
    @{ Do = 'assert-text'; Within = 'FavoriteRow_GBP'; Id = 'AmountText'; Regex = '\d'; Save = 'gbp1250' }
    @{ Do = 'assert-text'; Within = 'FavoriteRow_JPY'; Id = 'AmountText'; Regex = '\d'; Save = 'jpy1250' }

    # montant simple : tout est proportionnel a la saisie (1250 -> 100 = x 0,08)
    @{ Do = 'value'; Id = 'FromAmountTextBox'; Value = '100' }
    @{ Do = 'assert-ratio'; Num = @{ Within = 'FavoriteRow_USD'; Id = 'AmountText' }; Den = '{usd1250}'; Expected = 0.08; Tolerance = 0.002 }
    @{ Do = 'assert-ratio'; Num = @{ Within = 'FavoriteRow_GBP'; Id = 'AmountText' }; Den = '{gbp1250}'; Expected = 0.08; Tolerance = 0.002 }
    @{ Do = 'assert-ratio'; Num = @{ Within = 'FavoriteRow_JPY'; Id = 'AmountText' }; Den = '{jpy1250}'; Expected = 0.08; Tolerance = 0.002 }
    @{ Do = 'assert-text'; Within = 'FavoriteRow_USD'; Id = 'AmountText'; Regex = '\d'; Save = 'usd100' }

    # expressions : meme resultat que le montant equivalent
    @{ Do = 'value'; Id = 'FromAmountTextBox'; Value = '50*2' }
    @{ Do = 'assert-ratio'; Num = @{ Within = 'FavoriteRow_USD'; Id = 'AmountText' }; Den = '{usd100}'; Expected = 1; Tolerance = 0.0005; Note = '50*2 = 100' }
    @{ Do = 'assert-absent'; Id = 'ErrorTextBlock'; Timeout = 1 }
    @{ Do = 'value'; Id = 'FromAmountTextBox'; Value = '(20+30)*2' }
    @{ Do = 'assert-ratio'; Num = @{ Within = 'FavoriteRow_USD'; Id = 'AmountText' }; Den = '{usd100}'; Expected = 1; Tolerance = 0.0005; Note = '(20+30)*2 = 100' }
    @{ Do = 'value'; Id = 'FromAmountTextBox'; Value = '1000/8-25' }
    @{ Do = 'assert-ratio'; Num = @{ Within = 'FavoriteRow_USD'; Id = 'AmountText' }; Den = '{usd100}'; Expected = 1; Tolerance = 0.0005; Note = '1000/8-25 = 100' }

    # erreur : division par zero, signalee, puis retour a un etat valide
    @{ Do = 'value'; Id = 'FromAmountTextBox'; Value = '10/0' }
    @{ Do = 'assert-exists'; Id = 'ErrorTextBlock'; Note = '10/0 signale' }
    @{ Do = 'assert-text'; Id = 'FromAmountTextBox'; Prop = 'HelpText'; Regex = '\S'; Note = 'le champ porte le texte de l''erreur' }
    @{ Do = 'shot'; Name = 'erreur-division' }
    @{ Do = 'value'; Id = 'FromAmountTextBox'; Value = '100' }
    @{ Do = 'assert-absent'; Id = 'ErrorTextBlock'; Note = 'erreur effacee' }
    @{ Do = 'assert-ratio'; Num = @{ Within = 'FavoriteRow_USD'; Id = 'AmountText' }; Den = '{usd100}'; Expected = 1; Tolerance = 0.0005 }

    # proportionnalite : le rapport entre deux devises ne depend pas du montant
    @{ Do = 'value'; Id = 'FromAmountTextBox'; Value = '5000' }
    @{ Do = 'assert-ratio'; Num = @{ Within = 'FavoriteRow_USD'; Id = 'AmountText' }; Den = '{usd1250}'; Expected = 4; Tolerance = 0.002 }
    @{ Do = 'assert-ratio'; Num = @{ Within = 'FavoriteRow_USD'; Id = 'AmountText' }; Den = @{ Within = 'FavoriteRow_GBP'; Id = 'AmountText' }
       Expected = @('{usd1250}', '{gbp1250}'); Tolerance = 0.002 }
    @{ Do = 'value'; Id = 'FromAmountTextBox'; Value = '1250' }
    @{ Do = 'assert-ratio'; Num = @{ Within = 'FavoriteRow_JPY'; Id = 'AmountText' }; Den = '{jpy1250}'; Expected = 1; Tolerance = 0.0005 }

    # inversion : la devise source devient USD, puis EUR de nouveau
    @{ Do = 'assert-text'; Id = 'SourceCurrencyButton'; Contains = 'EUR'; Note = 'source EUR' }
    @{ Do = 'invoke'; Id = 'SwapButton' }
    @{ Do = 'assert-text'; Id = 'SourceCurrencyButton'; Contains = 'USD'; Note = 'apres inversion : source USD' }
    @{ Do = 'shot'; Name = 'inverse' }
    @{ Do = 'invoke'; Id = 'SwapButton' }
    @{ Do = 'assert-text'; Id = 'SourceCurrencyButton'; Contains = 'EUR'; Note = 'seconde inversion : source EUR' }

    # copie : toast visible puis disparu, presse-papiers = montant de la ligne (le moteur le restaure ensuite)
    @{ Do = 'invoke'; Id = 'RowCopyButton_USD' }
    @{ Do = 'assert-exists'; Id = 'CopiedToast'; Timeout = 3 }
    @{ Do = 'assert-ratio'; Num = @{ Clipboard = $true }; Den = @{ Within = 'FavoriteRow_USD'; Id = 'AmountText' }; Expected = 1; Tolerance = 0.0005; Note = 'presse-papiers = montant USD' }
    @{ Do = 'shot'; Name = 'toast' }
    @{ Do = 'assert-absent'; Id = 'CopiedToast'; Timeout = 8; Note = 'le toast disparait' }

    # curseur : un clic dans le champ non focalise place le curseur en fin de texte (retours 2.0, D1)
    @{ Do = 'value'; Id = 'FromAmountTextBox'; Value = '1250' }
    @{ Do = 'select'; Id = 'FavoriteRow_USD'; Note = 'le champ perd le focus' }
    @{ Do = 'click'; Id = 'FromAmountTextBox'; X = 0.2; Note = 'clic au milieu du texte, champ non focalise' }
    @{ Do = 'keys'; Keys = '5'; Ms = 600 }
    @{ Do = 'assert-text'; Id = 'FromAmountTextBox'; Prop = 'Value'; Regex = '5$'; Note = 'le 5 est ajoute a la fin' }
    @{ Do = 'assert-text'; Id = 'FromAmountTextBox'; Prop = 'Value'; Regex = '^12505$'; Note = 'texte d''origine intact devant le 5' }
  )
}
