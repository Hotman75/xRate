# 03c-chart-compare (retours 2.0, §1.2) : mode Compare (--compare=GBP,JPY, selection USD : trois courbes actives). Les puces
# CompareChip_{CODE} (une par devise affichee hors source, ToggleButton) sont le seul moyen d'activer ou desactiver une
# courbe. 5 favorites : au-dela de 4 courbes actives, les puces restantes sont desactivees et ChartCompareLimitText
# s'affiche. Plus de pastille cliquable, de puce « + » ni de bouton de retrait. ChartLow n'existe pas en Compare.
@{
  Id       = '03c-chart-compare'
  Title    = 'Graphe : comparaison (puces, plafond de 4 courbes, sortie)'
  Args     = @('--lang=en-US', '--theme=light', '--amount=100', '--favorites=USD,GBP,JPY,CHF,CAD', '--selected=USD', '--range=3m', '--compare=GBP,JPY')
  Requires = @('Interactive')
  Steps    = @(
    @{ Do = 'assert-exists'; Id = 'ComparisonChart'; Timeout = 10; Note = 'graphe de comparaison present' }
    @{ Do = 'assert-absent'; Id = 'ChartCard'; Note = 'trace simple masque en Compare' }
    @{ Do = 'assert-absent'; Id = 'ChartLow'; Note = 'ChartLow absent en Compare' }
    @{ Do = 'assert-toggle'; Id = 'ChartCompareToggle'; State = 'On' }

    # une puce par devise affichee, etat = courbe active
    @{ Do = 'assert-exists'; Id = 'CompareChip_USD'; Timeout = 5 }
    @{ Do = 'assert-exists'; Id = 'CompareChip_GBP' }
    @{ Do = 'assert-exists'; Id = 'CompareChip_JPY' }
    @{ Do = 'assert-exists'; Id = 'CompareChip_CHF' }
    @{ Do = 'assert-exists'; Id = 'CompareChip_CAD' }
    @{ Do = 'assert-toggle'; Id = 'CompareChip_USD'; State = 'On'; Note = 'USD active (selection)' }
    @{ Do = 'assert-toggle'; Id = 'CompareChip_GBP'; State = 'On'; Note = 'GBP active' }
    @{ Do = 'assert-toggle'; Id = 'CompareChip_JPY'; State = 'On'; Note = 'JPY active' }
    @{ Do = 'assert-toggle'; Id = 'CompareChip_CHF'; State = 'Off'; Note = 'CHF inactive' }
    @{ Do = 'assert-toggle'; Id = 'CompareChip_CAD'; State = 'Off'; Note = 'CAD inactive' }
    @{ Do = 'assert-text'; Id = 'CompareChip_CAD'; Prop = 'Enabled'; Equals = 'True'; Note = '3 courbes : CAD activable' }
    @{ Do = 'assert-exists'; Id = 'ChartCompareLimitText'; Note = 'message de limite (5 devises, 4 courbes au plus)' }
    @{ Do = 'assert-disjoint'; A = @{ Id = 'CompareChip_USD' }; B = @{ Id = 'CompareChip_GBP' }; Note = 'puces USD / GBP disjointes' }
    @{ Do = 'assert-disjoint'; A = @{ Id = 'ComparisonChart' }; B = @{ Id = 'CompareChip_USD' }; Note = 'graphe / puces disjoints' }
    @{ Do = 'shot'; Name = 'compare' }

    # bascule : retrait puis remise d'une courbe
    @{ Do = 'toggle'; Id = 'CompareChip_JPY'; State = 'Off' }
    @{ Do = 'assert-toggle'; Id = 'CompareChip_JPY'; State = 'Off'; Timeout = 5; Note = 'JPY desactivee' }
    @{ Do = 'assert-exists'; Id = 'ComparisonChart' }
    @{ Do = 'toggle'; Id = 'CompareChip_JPY'; State = 'On' }
    @{ Do = 'assert-toggle'; Id = 'CompareChip_JPY'; State = 'On'; Timeout = 5; Note = 'JPY reactivee' }

    # 4 courbes actives : les autres puces sont desactivees
    @{ Do = 'toggle'; Id = 'CompareChip_CHF'; State = 'On' }
    @{ Do = 'assert-toggle'; Id = 'CompareChip_CHF'; State = 'On'; Timeout = 5; Note = 'CHF activee (4 courbes)' }
    @{ Do = 'assert-text'; Id = 'CompareChip_CAD'; Prop = 'Enabled'; Equals = 'False'; Timeout = 5; Note = '4 courbes : CAD desactivee' }
    @{ Do = 'assert-toggle'; Id = 'CompareChip_CAD'; State = 'Off'; Note = 'CAD reste inactive' }
    @{ Do = 'assert-text'; Id = 'CompareChip_GBP'; Prop = 'Enabled'; Equals = 'True'; Note = 'une puce active reste desactivable' }
    @{ Do = 'assert-exists'; Id = 'ChartCompareLimitText' }
    @{ Do = 'shot'; Name = 'compare-4-courbes' }

    # on en desactive une : la 5e devise redevient activable
    @{ Do = 'toggle'; Id = 'CompareChip_GBP'; State = 'Off' }
    @{ Do = 'assert-toggle'; Id = 'CompareChip_GBP'; State = 'Off'; Timeout = 5; Note = 'GBP desactivee' }
    @{ Do = 'assert-text'; Id = 'CompareChip_CAD'; Prop = 'Enabled'; Equals = 'True'; Timeout = 5; Note = 'CAD de nouveau activable' }
    @{ Do = 'toggle'; Id = 'CompareChip_CAD'; State = 'On' }
    @{ Do = 'assert-toggle'; Id = 'CompareChip_CAD'; State = 'On'; Timeout = 5; Note = 'CAD activee' }
    @{ Do = 'shot'; Name = 'compare-modifie' }

    # les anciennes commandes n'existent plus
    @{ Do = 'assert-absent'; Id = 'FavoriteCompareToggle_GBP'; Note = 'plus de pastille cliquable' }
    @{ Do = 'assert-absent'; Id = 'ChartCompareAddButton'; Note = 'plus de puce +' }
    @{ Do = 'assert-absent'; Id = 'ComparisonChipRemove_2'; Note = 'plus de bouton de retrait' }

    # sortie du mode
    @{ Do = 'toggle'; Id = 'ChartCompareToggle'; State = 'Off' }
    @{ Do = 'assert-toggle'; Id = 'ChartCompareToggle'; State = 'Off' }
    @{ Do = 'assert-exists'; Id = 'ChartCard'; Timeout = 8; Note = 'trace simple de retour' }
    @{ Do = 'assert-absent'; Id = 'ComparisonChart'; Timeout = 5 }
    @{ Do = 'assert-absent'; Id = 'CompareChip_USD'; Note = 'puces masquees hors Compare' }
    @{ Do = 'assert-text'; Id = 'ChartLow'; Regex = '\d'; Timeout = 8; Note = 'statistiques de retour' }
    @{ Do = 'shot'; Name = 'fin' }
  )
}
