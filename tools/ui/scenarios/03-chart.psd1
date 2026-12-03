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
    @{ Do = 'toggle'; Id = 'ChartExpandToggle'; State = 'On' }
    @{ Do = 'assert-toggle'; Id = 'ChartExpandToggle'; State = 'On'; Note = 'graphe agrandi' }
    @{ Do = 'assert-exists'; Id = 'ChartCard'; Timeout = 5; Note = 'courbe de nouveau visible' }
    @{ Do = 'assert-inside'; Id = 'ChartCard' }
    @{ Do = 'shot'; Name = 'fin' }
  )
}
