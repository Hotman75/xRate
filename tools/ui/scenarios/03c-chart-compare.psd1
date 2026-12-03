# 03c-chart-compare (phase 11) : mode Compare (--compare=GBP,JPY, selection USD : trois series). ComparisonChart et puces,
# retrait d'une puce, ajout via « + » et candidat, pastilles des favorites (FavoriteCompareToggle_{code}), sortie du mode.
# 4 favorites : CHF reste candidat a l'ajout. Les statistiques (ChartLow) n'existent pas en Compare.
@{
  Id       = '03c-chart-compare'
  Title    = 'Graphe : comparaison (puces, ajout, retrait, sortie)'
  Args     = @('--lang=en-US', '--theme=light', '--amount=100', '--favorites=USD,GBP,JPY,CHF', '--selected=USD', '--range=3m', '--compare=GBP,JPY')
  Requires = @('Interactive')
  Steps    = @(
    @{ Do = 'assert-exists'; Id = 'ComparisonChart'; Timeout = 10; Note = 'graphe de comparaison present' }
    @{ Do = 'assert-absent'; Id = 'ChartCard'; Note = 'trace simple masque en Compare' }
    @{ Do = 'assert-absent'; Id = 'ChartLow'; Note = 'ChartLow absent en Compare' }
    @{ Do = 'assert-toggle'; Id = 'ChartCompareToggle'; State = 'On' }
    @{ Do = 'assert-exists'; Id = 'ComparisonChip_1' }
    @{ Do = 'assert-exists'; Id = 'ComparisonChip_2' }
    @{ Do = 'assert-exists'; Id = 'ComparisonChip_3' }
    @{ Do = 'assert-absent'; Id = 'ComparisonChip_4' }
    @{ Do = 'assert-absent'; Id = 'ComparisonChipRemove_1'; Note = 'la serie selectionnee ne se retire pas' }
    @{ Do = 'assert-exists'; Id = 'ComparisonChipRemove_2' }
    @{ Do = 'assert-exists'; Id = 'ComparisonChipRemove_3' }
    @{ Do = 'assert-disjoint'; A = @{ Id = 'ComparisonChip_1' }; B = @{ Id = 'ComparisonChip_2' }; Note = 'puces 1 / 2 disjointes' }
    @{ Do = 'assert-disjoint'; A = @{ Id = 'ComparisonChart' }; B = @{ Id = 'ComparisonChip_1' }; Note = 'graphe / puces disjoints' }
    @{ Do = 'assert-inside'; Id = 'ChartCompareAddButton' }

    # pastilles des favorites
    @{ Do = 'assert-exists'; Id = 'FavoriteCompareToggle_GBP'; Timeout = 5 }
    @{ Do = 'assert-toggle'; Id = 'FavoriteCompareToggle_GBP'; State = 'On'; Note = 'GBP compare' }
    @{ Do = 'assert-toggle'; Id = 'FavoriteCompareToggle_JPY'; State = 'On'; Note = 'JPY compare' }
    @{ Do = 'assert-toggle'; Id = 'FavoriteCompareToggle_CHF'; State = 'Off'; Note = 'CHF non compare' }
    @{ Do = 'shot'; Name = 'compare' }

    # retrait d'une puce (la 3e : JPY)
    @{ Do = 'invoke'; Id = 'ComparisonChipRemove_3' }
    @{ Do = 'assert-absent'; Id = 'ComparisonChip_3'; Timeout = 8; Note = 'puce retiree' }
    @{ Do = 'assert-exists'; Id = 'ComparisonChip_2' }
    @{ Do = 'assert-toggle'; Id = 'FavoriteCompareToggle_JPY'; State = 'Off'; Timeout = 5; Note = 'pastille JPY decochee' }
    @{ Do = 'assert-exists'; Id = 'ComparisonChart' }

    # ajout via « + » et candidat
    @{ Do = 'invoke'; Id = 'ChartCompareAddButton' }
    @{ Do = 'assert-exists'; Id = 'ChartCompareCandidate_CHF'; Timeout = 5; Note = 'CHF propose' }
    @{ Do = 'assert-exists'; Id = 'ChartCompareCandidate_JPY'; Note = 'JPY propose' }
    @{ Do = 'invoke'; Id = 'ChartCompareCandidate_CHF' }
    @{ Do = 'assert-exists'; Id = 'ComparisonChip_3'; Timeout = 8; Note = 'puce ajoutee' }
    @{ Do = 'assert-toggle'; Id = 'FavoriteCompareToggle_CHF'; State = 'On'; Timeout = 5; Note = 'pastille CHF cochee' }

    # pastille : retrait puis ajout depuis la liste
    @{ Do = 'toggle'; Id = 'FavoriteCompareToggle_GBP'; State = 'Off' }
    @{ Do = 'assert-toggle'; Id = 'FavoriteCompareToggle_GBP'; State = 'Off'; Timeout = 5; Note = 'GBP retire par la pastille' }
    @{ Do = 'assert-absent'; Id = 'ComparisonChip_3'; Timeout = 8; Note = 'deux series restantes (USD, CHF)' }
    @{ Do = 'toggle'; Id = 'FavoriteCompareToggle_GBP'; State = 'On' }
    @{ Do = 'assert-toggle'; Id = 'FavoriteCompareToggle_GBP'; State = 'On'; Timeout = 5; Note = 'GBP remis par la pastille' }
    @{ Do = 'assert-exists'; Id = 'ComparisonChip_3'; Timeout = 8 }
    @{ Do = 'shot'; Name = 'compare-modifie' }

    # sortie du mode
    @{ Do = 'toggle'; Id = 'ChartCompareToggle'; State = 'Off' }
    @{ Do = 'assert-toggle'; Id = 'ChartCompareToggle'; State = 'Off' }
    @{ Do = 'assert-exists'; Id = 'ChartCard'; Timeout = 8; Note = 'trace simple de retour' }
    @{ Do = 'assert-absent'; Id = 'ComparisonChart'; Timeout = 5 }
    @{ Do = 'assert-absent'; Id = 'ComparisonChip_1' }
    @{ Do = 'assert-absent'; Id = 'FavoriteCompareToggle_GBP'; Note = 'pastilles masquees hors Compare' }
    @{ Do = 'assert-text'; Id = 'ChartLow'; Regex = '\d'; Timeout = 8; Note = 'statistiques de retour' }
    @{ Do = 'shot'; Name = 'fin' }
  )
}
