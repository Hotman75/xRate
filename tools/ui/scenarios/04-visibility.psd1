# 04-visibility : 4 combinaisons « mini-courbes x graphe » (reglages Show sparklines / Show history chart), et absence
# de chevauchement entre liste, mini-courbes, montants, graphe et selecteur de plage.
# Les mini-courbes ne sont exposees qu'en vue Raw (id Sparkline, Raw = $true). Les reglages s'appliquent en direct
# (le panneau reste ouvert pendant les bascules : le tableau principal reste dans l'arbre UIA).
# Langue forcee en-US (libelles des reglages connus, mais seuls les ids et les etats sont utilises).
@{
  Id       = '04-visibility'
  Title    = 'Visibilite : mini-courbes x graphe, sans chevauchement'
  Args     = @('--lang=en-US', '--theme=light', '--amount=100', '--favorites=USD,GBP,JPY', '--selected=USD')
  Requires = @('Interactive')
  Steps    = @(
    # combinaison 1 : mini-courbes + graphe (defaut)
    @{ Do = 'assert-exists'; Id = 'FavoriteRow_USD'; Timeout = 10 }
    @{ Do = 'assert-exists'; Id = 'Sparkline'; Within = 'FavoriteRow_USD'; Raw = $true; Note = 'C1 : mini-courbe USD presente' }
    @{ Do = 'assert-exists'; Id = 'Sparkline'; Within = 'FavoriteRow_GBP'; Raw = $true; Note = 'C1 : mini-courbe GBP presente' }
    @{ Do = 'assert-exists'; Id = 'ChartCard'; Note = 'C1 : graphe present' }
    @{ Do = 'assert-disjoint'; A = @{ Id = 'Sparkline'; Within = 'FavoriteRow_USD'; Raw = $true }; B = @{ Id = 'AmountText'; Within = 'FavoriteRow_USD' }; Note = 'C1 : mini-courbe / montant disjoints' }
    @{ Do = 'assert-disjoint'; A = @{ Id = 'Sparkline'; Within = 'FavoriteRow_GBP'; Raw = $true }; B = @{ Id = 'AmountText'; Within = 'FavoriteRow_GBP' }; Note = 'C1 : mini-courbe / montant GBP disjoints' }
    @{ Do = 'assert-disjoint'; A = @{ Id = 'FavoritesList' }; B = @{ Id = 'ChartCard' }; Note = 'C1 : liste / graphe disjoints' }
    @{ Do = 'assert-disjoint'; A = @{ Id = 'FavoritesList' }; B = @{ Id = 'RangeSelector' }; Note = 'C1 : liste / selecteur de plage disjoints' }
    @{ Do = 'assert-disjoint'; A = @{ Id = 'ChartCard' }; B = @{ Id = 'ChartLow' }; Note = 'C1 : graphe / statistiques disjoints' }
    @{ Do = 'assert-inside'; Id = 'ChartCard' }
    @{ Do = 'shot'; Name = 'c1-courbes-graphe' }

    # combinaison 2 : sans mini-courbes, avec graphe
    @{ Do = 'invoke'; Id = 'SettingsButton' }
    @{ Do = 'assert-exists'; Id = 'ShowSparklinesToggle'; Timeout = 5 }
    @{ Do = 'assert-toggle'; Id = 'ShowSparklinesToggle'; State = 'On' }
    @{ Do = 'assert-toggle'; Id = 'ShowHistoryChartToggle'; State = 'On' }
    @{ Do = 'assert-absent'; Id = 'StartWithWindowsToggle'; Timeout = 3; Note = 'phase 11 : demarrage avec Windows masque en demo (sans identite de paquet)' }
    @{ Do = 'toggle'; Id = 'ShowSparklinesToggle'; State = 'Off' }
    @{ Do = 'assert-toggle'; Id = 'ShowSparklinesToggle'; State = 'Off' }
    @{ Do = 'assert-absent'; Id = 'Sparkline'; Within = 'FavoriteRow_USD'; Raw = $true; Timeout = 5; Note = 'C2 : mini-courbe USD masquee' }
    @{ Do = 'assert-absent'; Id = 'Sparkline'; Within = 'FavoriteRow_GBP'; Raw = $true; Note = 'C2 : mini-courbe GBP masquee' }
    @{ Do = 'assert-exists'; Id = 'ChartCard'; Note = 'C2 : graphe present' }
    @{ Do = 'assert-disjoint'; A = @{ Id = 'FavoritesList' }; B = @{ Id = 'ChartCard' }; Note = 'C2 : liste / graphe disjoints' }
    @{ Do = 'assert-exists'; Id = 'AmountText'; Within = 'FavoriteRow_USD'; Note = 'C2 : montants toujours la' }
    @{ Do = 'shot'; Name = 'c2-sans-courbes'; Popups = $true }

    # combinaison 3 : sans mini-courbes, sans graphe
    @{ Do = 'toggle'; Id = 'ShowHistoryChartToggle'; State = 'Off' }
    @{ Do = 'assert-toggle'; Id = 'ShowHistoryChartToggle'; State = 'Off' }
    @{ Do = 'assert-absent'; Id = 'ChartCard'; Timeout = 5; Note = 'C3 : graphe masque' }
    @{ Do = 'assert-absent'; Id = 'Sparkline'; Within = 'FavoriteRow_USD'; Raw = $true; Note = 'C3 : mini-courbe masquee' }
    @{ Do = 'assert-exists'; Id = 'FavoriteRow_USD'; Note = 'C3 : les lignes restent' }
    @{ Do = 'assert-inside'; Id = 'FavoritesList'; Note = 'C3 : liste dans la fenetre' }
    @{ Do = 'shot'; Name = 'c3-rien'; Popups = $true }

    # combinaison 4 : mini-courbes, sans graphe
    @{ Do = 'toggle'; Id = 'ShowSparklinesToggle'; State = 'On' }
    @{ Do = 'assert-toggle'; Id = 'ShowSparklinesToggle'; State = 'On' }
    @{ Do = 'assert-exists'; Id = 'Sparkline'; Within = 'FavoriteRow_USD'; Raw = $true; Timeout = 5; Note = 'C4 : mini-courbe USD presente' }
    @{ Do = 'assert-absent'; Id = 'ChartCard'; Note = 'C4 : graphe toujours masque' }
    @{ Do = 'assert-disjoint'; A = @{ Id = 'Sparkline'; Within = 'FavoriteRow_USD'; Raw = $true }; B = @{ Id = 'AmountText'; Within = 'FavoriteRow_USD' }; Note = 'C4 : mini-courbe / montant disjoints' }
    @{ Do = 'shot'; Name = 'c4-courbes-sans-graphe'; Popups = $true }

    # retour a la combinaison 1 : le graphe revient
    @{ Do = 'toggle'; Id = 'ShowHistoryChartToggle'; State = 'On' }
    @{ Do = 'assert-exists'; Id = 'ChartCard'; Timeout = 5; Note = 'retour C1 : graphe revenu' }
    @{ Do = 'assert-disjoint'; A = @{ Id = 'FavoritesList' }; B = @{ Id = 'ChartCard' }; Note = 'retour C1 : liste / graphe disjoints' }
  )
}
