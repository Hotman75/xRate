# 05-resize : tailles minimale, par defaut (440x744) et grande ; elements essentiels dans la fenetre, defilement
# jusqu'a la derniere favorite a la taille minimale (la liste defile en elle-meme). Une demande de 200x200 DIP doit donner une fenetre au moins egale au
# minimum impose par l'app (360x450 depuis RETOURS-TESTS 7 R1) : lu avec les jetons {width} / {height} (taille obtenue).
# 5 favorites (et non 3) pour que la liste depasse a la taille minimale.
@{
  Id       = '05-resize'
  Title    = 'Redimensionnement : min / defaut / grand, defilement'
  Args     = @('--lang=en-US', '--theme=light', '--amount=100', '--favorites=USD,GBP,JPY,CHF,CAD', '--selected=USD')
  Requires = @()
  Steps    = @(
    # taille par defaut
    @{ Do = 'assert-exists'; Id = 'FavoriteRow_USD'; Timeout = 10 }
    @{ Do = 'resize'; Width = 440; Height = 744; Note = 'taille par defaut' }
    @{ Do = 'assert-inside'; Id = 'SourceCurrencyButton' }
    @{ Do = 'assert-inside'; Id = 'SwapButton' }
    @{ Do = 'assert-inside'; Id = 'FromAmountTextBox' }
    @{ Do = 'assert-inside'; Id = 'FavoritesList' }
    @{ Do = 'assert-inside'; Id = 'SettingsButton' }
    @{ Do = 'assert-inside'; Id = 'RefreshButton' }
    @{ Do = 'shot'; Name = 'defaut' }

    # taille minimale (200x200 demandes : l'app impose son minimum)
    @{ Do = 'resize'; Width = 200; Height = 200; Note = 'demande sous le minimum' }
    @{ Do = 'assert-ratio'; Num = '{width}'; Den = '1'; Expected = 360; Tolerance = 0.08; Note = 'largeur plancher ~ 360 DIP (cadre visible, ombre exclue, +/- 8 %)' }
    @{ Do = 'assert-ratio'; Num = '{height}'; Den = '1'; Expected = 450; Tolerance = 0.08; Note = 'hauteur plancher ~ 450 DIP (cadre visible, +/- 8 %)' }
    @{ Do = 'assert-inside'; Id = 'SourceCurrencyButton'; Timeout = 8 }
    @{ Do = 'assert-inside'; Id = 'SwapButton' }
    @{ Do = 'assert-inside'; Id = 'FromAmountTextBox' }
    @{ Do = 'assert-inside'; Id = 'SettingsButton'; Note = 'barre du bas visible au minimum' }
    @{ Do = 'assert-inside'; Id = 'RefreshButton' }
    @{ Do = 'shot'; Name = 'minimum' }

    # defilement : la liste de favorites (5 lignes) defile a l'interieur de la fenetre
    @{ Do = 'scroll'; Id = 'FavoritesList'; Percent = 100 }
    @{ Do = 'assert-inside'; Id = 'FavoriteRow_CAD'; Timeout = 8; Note = 'derniere favorite visible apres defilement de la liste' }
    @{ Do = 'shot'; Name = 'minimum-defile' }
    @{ Do = 'scroll'; Id = 'FavoritesList'; Percent = 0 }
    @{ Do = 'assert-inside'; Id = 'FavoriteRow_USD'; Timeout = 8; Note = 'retour en haut de la liste' }

    # grande taille
    @{ Do = 'resize'; Width = 640; Height = 900; Requires = @(@{ MinScreen = '700x960' }); Note = 'grande taille' }
    @{ Do = 'assert-inside'; Id = 'FavoriteRow_CAD'; Timeout = 8; Requires = @(@{ MinScreen = '700x960' }); Note = 'grande : toutes les favorites visibles' }
    @{ Do = 'assert-inside'; Id = 'ChartCard'; Requires = @(@{ MinScreen = '700x960' }) }
    @{ Do = 'assert-inside'; Id = 'ChartAverage'; Requires = @(@{ MinScreen = '700x960' }) }
    @{ Do = 'assert-inside'; Id = 'RefreshButton'; Requires = @(@{ MinScreen = '700x960' }) }
    @{ Do = 'shot'; Name = 'grande'; Requires = @(@{ MinScreen = '700x960' }) }

    # retour a la taille par defaut
    @{ Do = 'resize'; Width = 440; Height = 744 }
    @{ Do = 'assert-inside'; Id = 'FavoritesList'; Timeout = 8 }
    @{ Do = 'assert-inside'; Id = 'RefreshButton' }
  )
}
