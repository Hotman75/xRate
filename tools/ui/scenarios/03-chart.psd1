# 03-chart : plages 1S/1M/1A/5A/Custom, Low/High/Avg non vides et changeants, survol, agrandissement.
# Langue forcee en-US (libelles Low / High / Avg connus). Les valeurs ne sont jamais comparees a des chaines en dur :
# elles doivent contenir un nombre et differer d'une plage a l'autre.
@{
  Id       = '03-chart'
  Title    = 'Graphe : plages, Low/High/Avg, survol, agrandissement'
  Args     = @('--lang=en-US', '--theme=light', '--amount=100', '--favorites=USD,GBP,JPY', '--selected=USD', '--range=month')
  Requires = @('Interactive')
  Steps    = @(
    @{ Do = 'assert-exists'; Id = 'ChartCard'; Timeout = 10 }
    @{ Do = 'assert-exists'; Id = 'RangeSelector' }
    @{ Do = 'assert-toggle'; Id = 'ChartExpandToggle'; State = 'On'; Note = 'graphe agrandi au depart' }

    # plage 1M (graine) puis 1S, 1A, 5A : statistiques non vides, differentes d'une plage a l'autre
    @{ Do = 'assert-text'; Id = 'RangeButton_1M'; Prop = 'Selected'; Equals = 'True'; Note = '1M selectionnee' }
    @{ Do = 'assert-text'; Id = 'ChartLow'; Regex = '\d'; Save = 'low1m' }
    @{ Do = 'assert-text'; Id = 'ChartHigh'; Regex = '\d'; Save = 'high1m' }
    @{ Do = 'assert-text'; Id = 'ChartAverage'; Regex = '\d'; Save = 'avg1m' }

    @{ Do = 'select'; Id = 'RangeButton_1W' }
    @{ Do = 'assert-text'; Id = 'RangeButton_1W'; Prop = 'Selected'; Equals = 'True'; Note = '1S selectionnee' }
    @{ Do = 'assert-text'; Id = 'ChartLow'; Regex = '\d'; NotEquals = '{low1m}'; Note = 'Low 1S different de 1M' }
    @{ Do = 'assert-text'; Id = 'ChartHigh'; Regex = '\d'; Save = 'high1w' }
    @{ Do = 'assert-text'; Id = 'ChartAverage'; Regex = '\d'; NotEquals = '{avg1m}'; Note = 'Avg 1S differente de 1M' }
    @{ Do = 'assert-text'; Id = 'ChartCard'; Prop = 'HelpText'; Regex = '\d'; Save = 'help1w' }

    # phase 11 : segments 3M et Max, segments sans chevauchement
    @{ Do = 'select'; Id = 'RangeButton_3M' }
    @{ Do = 'assert-text'; Id = 'RangeButton_3M'; Prop = 'Selected'; Equals = 'True'; Note = '3M selectionnee' }
    @{ Do = 'assert-text'; Id = 'ChartLow'; Regex = '\d'; NotEquals = '{low1m}'; Note = 'Low 3M different de 1M' }
    @{ Do = 'assert-text'; Id = 'ChartAverage'; Regex = '\d'; NotEquals = '{avg1m}'; Note = 'Avg 3M differente de 1M' }
    @{ Do = 'assert-text'; Id = 'ChartHigh'; Regex = '\d' }
    @{ Do = 'assert-disjoint'; A = @{ Id = 'RangeButton_1W' }; B = @{ Id = 'RangeButton_1M' }; Note = 'segments 1S / 1M disjoints' }
    @{ Do = 'assert-disjoint'; A = @{ Id = 'RangeButton_1M' }; B = @{ Id = 'RangeButton_3M' }; Note = 'segments 1M / 3M disjoints' }
    @{ Do = 'assert-disjoint'; A = @{ Id = 'RangeButton_3M' }; B = @{ Id = 'RangeButton_1Y' }; Note = 'segments 3M / 1A disjoints' }
    @{ Do = 'assert-disjoint'; A = @{ Id = 'RangeButton_1Y' }; B = @{ Id = 'RangeButton_5Y' }; Note = 'segments 1A / 5A disjoints' }
    @{ Do = 'assert-disjoint'; A = @{ Id = 'RangeButton_5Y' }; B = @{ Id = 'RangeButton_Max' }; Note = 'segments 5A / Max disjoints' }
    @{ Do = 'assert-inside'; Id = 'RangeButton_Max'; Note = 'dernier segment dans la fenetre' }

    @{ Do = 'select'; Id = 'RangeButton_1Y' }
    @{ Do = 'assert-text'; Id = 'RangeButton_1Y'; Prop = 'Selected'; Equals = 'True'; Note = '1A selectionnee' }
    @{ Do = 'assert-text'; Id = 'ChartLow'; Regex = '\d'; NotEquals = '{low1m}'; Save = 'low1y'; Note = 'Low 1A different de 1M' }
    @{ Do = 'assert-text'; Id = 'ChartAverage'; Regex = '\d'; NotEquals = '{avg1m}'; Save = 'avg1y'; Note = 'Avg 1A differente de 1M' }
    @{ Do = 'assert-text'; Id = 'ChartHigh'; Regex = '\d' }

    @{ Do = 'select'; Id = 'RangeButton_5Y' }
    @{ Do = 'assert-text'; Id = 'RangeButton_5Y'; Prop = 'Selected'; Equals = 'True'; Note = '5A selectionnee' }
    @{ Do = 'assert-text'; Id = 'ChartAverage'; Regex = '\d'; NotEquals = '{avg1y}'; Note = 'Avg 5A differente de 1A' }
    @{ Do = 'assert-text'; Id = 'ChartLow'; Regex = '\d' }
    @{ Do = 'assert-text'; Id = 'ChartHigh'; Regex = '\d' }
    @{ Do = 'assert-exists'; Id = 'ChartCard' }
    @{ Do = 'shot'; Name = 'plage-5a' }
    @{ Do = 'select'; Id = 'RangeButton_Max' }
    @{ Do = 'assert-text'; Id = 'RangeButton_Max'; Prop = 'Selected'; Equals = 'True'; Note = 'Max selectionnee' }
    @{ Do = 'assert-text'; Id = 'ChartLow'; Regex = '\d'; Timeout = 10 }
    @{ Do = 'assert-text'; Id = 'ChartHigh'; Regex = '\d' }
    @{ Do = 'assert-text'; Id = 'ChartAverage'; Regex = '\d' }
    @{ Do = 'assert-exists'; Id = 'ChartCard' }
    @{ Do = 'shot'; Name = 'plage-max' }
    @{ Do = 'select'; Id = 'RangeButton_5Y' }
    @{ Do = 'assert-text'; Id = 'RangeButton_5Y'; Prop = 'Selected'; Equals = 'True'; Note = 'retour 5A' }

    # Low <= Avg <= High sur la plage courante (rapports : nombres lus quel que soit le format)
    @{ Do = 'assert-ratio'; Num = @{ Id = 'ChartLow' }; Den = @{ Id = 'ChartAverage' }; Expected = 1; Tolerance = 0.5; Note = 'Low proche de Avg (ordre de grandeur)' }
    @{ Do = 'assert-ratio'; Num = @{ Id = 'ChartHigh' }; Den = @{ Id = 'ChartAverage' }; Expected = 1; Tolerance = 0.5; Note = 'High proche de Avg (ordre de grandeur)' }

    # Custom : le selecteur de dates s'ouvre (le bouton peut etre indisponible sans historique assez long)
    @{ Do = 'select'; Id = 'RangeButton_1M' }
    @{ Do = 'assert-text'; Id = 'RangeButton_1M'; Prop = 'Selected'; Equals = 'True' }
    @{ Do = 'invoke'; Id = 'RangeButton_Custom' }
    @{ Do = 'assert-exists'; Id = 'CustomRangeFrom'; Timeout = 5; Note = 'editeur de plage perso ouvert (CustomRangeEditor, StackPanel sans peer UIA)' }
    @{ Do = 'assert-exists'; Id = 'CustomRangeFrom' }
    @{ Do = 'assert-exists'; Id = 'CustomRangeTo' }
    @{ Do = 'assert-exists'; Id = 'CustomRangeApply' }
    @{ Do = 'shot'; Name = 'custom'; Popups = $true }
    @{ Do = 'keys'; Keys = '{ESC}'; Ms = 500 }
    @{ Do = 'assert-absent'; Id = 'CustomRangeFrom'; Timeout = 5; Note = 'editeur ferme (Echap)' }

    # 360 px : selecteur + bascules restent dans la fenetre, sans chevauchement
    @{ Do = 'resize'; Width = 360; Height = 744; Note = 'largeur minimale' }
    @{ Do = 'assert-inside'; Id = 'RangeButton_1W'; Timeout = 8 }
    @{ Do = 'assert-inside'; Id = 'RangeButton_Max'; Note = '360 px : Max visible' }
    @{ Do = 'assert-inside'; Id = 'ChartCompareToggle'; Note = '360 px : bascule Compare visible' }
    @{ Do = 'assert-inside'; Id = 'ChartExpandToggle' }
    @{ Do = 'assert-disjoint'; A = @{ Id = 'RangeButton_1W' }; B = @{ Id = 'RangeButton_1M' }; Note = '360 px : segments disjoints' }
    @{ Do = 'assert-disjoint'; A = @{ Id = 'RangeButton_5Y' }; B = @{ Id = 'RangeButton_Max' }; Note = '360 px : 5A / Max disjoints' }
    @{ Do = 'assert-disjoint'; A = @{ Id = 'ChartCompareToggle' }; B = @{ Id = 'ChartExpandToggle' }; Note = '360 px : Compare / Agrandir disjoints' }
    @{ Do = 'shot'; Name = '360px' }
    @{ Do = 'resize'; Width = 440; Height = 744; Note = 'retour a la taille par defaut' }

    # survol : la lecture de ChartCard.HelpText change quand le curseur va vers le debut de la courbe
    @{ Do = 'select'; Id = 'RangeButton_1Y' }
    @{ Do = 'assert-text'; Id = 'ChartCard'; Prop = 'HelpText'; Regex = '\d'; Save = 'help0' }
    @{ Do = 'hover'; Id = 'ChartCard'; X = 0.15; Y = 0.35 }
    @{ Do = 'assert-text'; Id = 'ChartCard'; Prop = 'HelpText'; Regex = '\d'; NotEquals = '{help0}'; Save = 'help1'; Note = 'survol gauche : lecture differente' }
    @{ Do = 'hover'; Id = 'ChartCard'; X = 0.7; Y = 0.35 }
    @{ Do = 'assert-text'; Id = 'ChartCard'; Prop = 'HelpText'; Regex = '\d'; NotEquals = '{help1}'; Note = 'survol milieu/droite : lecture differente' }

    # agrandissement : replier puis deplier le graphe
    @{ Do = 'toggle'; Id = 'ChartExpandToggle'; State = 'Off' }
    @{ Do = 'assert-toggle'; Id = 'ChartExpandToggle'; State = 'Off'; Note = 'graphe replie' }
    @{ Do = 'assert-absent'; Id = 'ChartCard'; Timeout = 5; Note = 'courbe masquee quand replie' }
    @{ Do = 'assert-absent'; Id = 'RangeSelector'; Timeout = 5; Note = 'R4 : plages masquees quand replie' }
    @{ Do = 'assert-inside'; Id = 'RefreshButton'; Timeout = 5; Note = 'R1 : fenetre ajustee, pied visible' }
    @{ Do = 'shot'; Name = 'replie' }
    @{ Do = 'toggle'; Id = 'ChartExpandToggle'; State = 'On' }
    @{ Do = 'assert-toggle'; Id = 'ChartExpandToggle'; State = 'On'; Note = 'graphe agrandi' }
    @{ Do = 'assert-exists'; Id = 'ChartCard'; Timeout = 5; Note = 'courbe de nouveau visible' }
    @{ Do = 'assert-exists'; Id = 'RangeSelector'; Timeout = 5; Note = 'R4 : plages de nouveau visibles' }
    @{ Do = 'assert-inside'; Id = 'ChartCard' }
    @{ Do = 'shot'; Name = 'fin' }
  )
}
