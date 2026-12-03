# 06-themes : theme clair / sombre / systeme (luminance du fond lue a l'ecran) et accent marque / Windows.
# Le theme de depart est impose par --theme (demo), puis change par les boutons du panneau Reglages (en direct).
# Luminance : point du fond a gauche (X = 0,02) hors des cartes ; Mode System = theme des applications de Windows
# (HKCU AppsUseLightTheme). L'accent Windows depend de la machine : seul l'etat (Selected) est verifie ici, le rendu
# est dans docs/v2/qualite/MANUEL.md.
@{
  Id       = '06-themes'
  Title    = 'Themes : clair / sombre / systeme, accent'
  Args     = @('--lang=en-US', '--theme=dark', '--amount=100', '--favorites=USD,GBP,JPY', '--selected=USD')
  Requires = @('Interactive')
  Steps    = @(
    @{ Do = 'assert-exists'; Id = 'FavoriteRow_USD'; Timeout = 10 }
    @{ Do = 'assert-luminance'; Mode = 'Dark'; Timeout = 8; Note = 'depart --theme=dark : fond sombre' }
    @{ Do = 'shot'; Name = 'sombre' }

    @{ Do = 'invoke'; Id = 'SettingsButton' }
    @{ Do = 'assert-exists'; Id = 'ThemeLightButton'; Timeout = 5 }
    @{ Do = 'assert-text'; Id = 'ThemeDarkButton'; Prop = 'Selected'; Equals = 'True'; Note = 'bouton Dark coche' }

    @{ Do = 'select'; Id = 'ThemeLightButton' }
    @{ Do = 'assert-text'; Id = 'ThemeLightButton'; Prop = 'Selected'; Equals = 'True' }
    @{ Do = 'assert-luminance'; Mode = 'Light'; Timeout = 8; Note = 'theme clair : fond clair' }
    @{ Do = 'shot'; Name = 'clair'; Popups = $true }

    @{ Do = 'select'; Id = 'ThemeDarkButton' }
    @{ Do = 'assert-text'; Id = 'ThemeDarkButton'; Prop = 'Selected'; Equals = 'True' }
    @{ Do = 'assert-luminance'; Mode = 'Dark'; Timeout = 8; Note = 'theme sombre : fond sombre' }

    @{ Do = 'select'; Id = 'ThemeSystemButton' }
    @{ Do = 'assert-text'; Id = 'ThemeSystemButton'; Prop = 'Selected'; Equals = 'True' }
    @{ Do = 'assert-luminance'; Mode = 'System'; Timeout = 8; Note = 'theme systeme : fond conforme au theme de Windows' }
    @{ Do = 'shot'; Name = 'systeme'; Popups = $true }

    # accent : marque (bleu) puis Windows ; le theme reste coherent (pas de retour a un fond inattendu)
    @{ Do = 'select'; Id = 'ThemeLightButton' }
    @{ Do = 'assert-luminance'; Mode = 'Light'; Timeout = 8 }
    @{ Do = 'assert-text'; Id = 'AccentBrandButton'; Prop = 'Selected'; Equals = 'True'; Note = 'accent marque par defaut' }
    @{ Do = 'select'; Id = 'AccentWindowsButton' }
    @{ Do = 'assert-text'; Id = 'AccentWindowsButton'; Prop = 'Selected'; Equals = 'True'; Note = 'accent Windows coche' }
    @{ Do = 'assert-text'; Id = 'AccentBrandButton'; Prop = 'Selected'; Equals = 'False' }
    @{ Do = 'assert-luminance'; Mode = 'Light'; Timeout = 5; Note = 'fond inchange apres changement d accent' }
    @{ Do = 'shot'; Name = 'accent-windows'; Popups = $true }
    @{ Do = 'select'; Id = 'AccentBrandButton' }
    @{ Do = 'assert-text'; Id = 'AccentBrandButton'; Prop = 'Selected'; Equals = 'True'; Note = 'retour a l accent marque' }
    @{ Do = 'shot'; Name = 'accent-marque'; Popups = $true }
  )
}
