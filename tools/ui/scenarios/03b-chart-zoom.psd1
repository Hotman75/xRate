# 03b-chart-zoom (phase 11) : zoom du graphe simple. Glisser pour selectionner une fenetre (ChartResetZoomButton present,
# segment Custom coche), double-clic, Ctrl+molette (changement de segment), touche 0 et Echap (retour). Cible : ChartCard.
# Plage de depart 3M : assez de points pour une bande de selection. Les touches passent par SendKeys (caracteres : l'app
# lit CharacterReceived, donc independant de la disposition AZERTY). Deux appuis sur « - » apres une bande centrale
# sortent du zoom (fenetre doublee autour du centre, retour a 3M des qu'elle couvre la plage d'origine).
@{
  Id       = '03b-chart-zoom'
  Title    = 'Graphe : zoom (glisser, double-clic, Ctrl+molette, 0, Echap)'
  Args     = @('--lang=en-US', '--theme=light', '--amount=100', '--favorites=USD,GBP,JPY', '--selected=USD', '--range=3m')
  Requires = @('Interactive')
  Steps    = @(
    @{ Do = 'assert-exists'; Id = 'ChartCard'; Timeout = 10 }
    @{ Do = 'assert-text'; Id = 'RangeButton_3M'; Prop = 'Selected'; Equals = 'True'; Note = '3M selectionnee au depart' }
    @{ Do = 'assert-absent'; Id = 'ChartResetZoomButton'; Note = 'pas de Reset sans zoom' }

    # glisser : zoom sur la bande
    @{ Do = 'assert-text'; Id = 'ChartLow'; Regex = '\d'; Save = 'low3m' }
    @{ Do = 'drag'; Id = 'ChartCard'; FromX = 0.3; FromY = 0.5; ToX = 0.7; ToY = 0.5 }
    @{ Do = 'assert-exists'; Id = 'ChartResetZoomButton'; Timeout = 8; Note = 'zoom : bouton Reset present' }
    @{ Do = 'assert-text'; Id = 'RangeButton_Custom'; Prop = 'Selected'; Equals = 'True'; Note = 'segment Custom coche apres zoom' }
    @{ Do = 'assert-text'; Id = 'RangeButton_3M'; Prop = 'Selected'; Equals = 'False' }
    @{ Do = 'assert-inside'; Id = 'ChartResetZoomButton' }
    @{ Do = 'assert-disjoint'; A = @{ Id = 'RangeSelector' }; B = @{ Id = 'ChartResetZoomButton' }; Note = 'selecteur / Reset disjoints' }
    @{ Do = 'shot'; Name = 'zoom' }

    # double-clic : retour a la plage d'origine
    @{ Do = 'doubleclick'; Id = 'ChartCard' }
    @{ Do = 'assert-absent'; Id = 'ChartResetZoomButton'; Timeout = 8; Note = 'double-clic : zoom annule' }
    @{ Do = 'assert-text'; Id = 'RangeButton_3M'; Prop = 'Selected'; Equals = 'True'; Note = 'retour sur 3M' }

    # Ctrl+molette : segment voisin
    @{ Do = 'wheel'; Id = 'ChartCard'; Clicks = 1; Modifier = 'ctrl' }
    @{ Do = 'assert-text'; Id = 'RangeButton_3M'; Prop = 'Selected'; Equals = 'False'; Timeout = 8; Note = 'Ctrl+molette : le segment change' }
    @{ Do = 'assert-absent'; Id = 'ChartResetZoomButton' }
    @{ Do = 'select'; Id = 'RangeButton_3M' }
    @{ Do = 'assert-text'; Id = 'RangeButton_3M'; Prop = 'Selected'; Equals = 'True'; Note = 'retour sur 3M' }

    # touche 0
    @{ Do = 'drag'; Id = 'ChartCard'; FromX = 0.2; FromY = 0.5; ToX = 0.6; ToY = 0.5 }
    @{ Do = 'assert-exists'; Id = 'ChartResetZoomButton'; Timeout = 8; Note = 'second zoom' }
    @{ Do = 'keys'; Id = 'ChartCard'; Keys = '0' }
    @{ Do = 'assert-absent'; Id = 'ChartResetZoomButton'; Timeout = 8; Note = 'touche 0 : zoom annule' }
    @{ Do = 'assert-text'; Id = 'RangeButton_3M'; Prop = 'Selected'; Equals = 'True' }

    # touche - repetee : elargit puis sort du zoom (retour a 3M)
    @{ Do = 'drag'; Id = 'ChartCard'; FromX = 0.3; FromY = 0.5; ToX = 0.7; ToY = 0.5 }
    @{ Do = 'assert-exists'; Id = 'ChartResetZoomButton'; Timeout = 8; Note = 'zoom avant les appuis sur -' }
    @{ Do = 'keys'; Id = 'ChartCard'; Keys = '-' }
    @{ Do = 'keys'; Id = 'ChartCard'; Keys = '-' }
    @{ Do = 'assert-absent'; Id = 'ChartResetZoomButton'; Timeout = 8; Note = 'deux appuis sur - : sortie du zoom' }
    @{ Do = 'assert-text'; Id = 'RangeButton_3M'; Prop = 'Selected'; Equals = 'True' }

    # Echap (plusieurs niveaux : bande, lecture, zoom)
    @{ Do = 'drag'; Id = 'ChartCard'; FromX = 0.4; FromY = 0.5; ToX = 0.8; ToY = 0.5 }
    @{ Do = 'assert-exists'; Id = 'ChartResetZoomButton'; Timeout = 8; Note = 'troisieme zoom' }
    @{ Do = 'keys'; Id = 'ChartCard'; Keys = '{ESC}' }
    @{ Do = 'keys'; Keys = '{ESC}' }
    @{ Do = 'assert-absent'; Id = 'ChartResetZoomButton'; Timeout = 8; Note = 'Echap : zoom annule' }
    @{ Do = 'assert-text'; Id = 'RangeButton_3M'; Prop = 'Selected'; Equals = 'True' }
    @{ Do = 'assert-exists'; Id = 'ChartCard' }
    @{ Do = 'shot'; Name = 'fin' }
  )
}
