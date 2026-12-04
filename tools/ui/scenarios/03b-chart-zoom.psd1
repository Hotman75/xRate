# 03b-chart-zoom: zoom of the simple chart. Drag to select a window (ChartResetZoomButton present,
# Custom segment checked), double-click, Ctrl+wheel (segment change), key 0 and Escape (back). Target: ChartCard.
# Starting range 3M: enough points for a selection band. Keys go through SendKeys (characters: the app
# reads CharacterReceived, hence independent of the AZERTY layout). Two presses of "-" after a central band
# leave the zoom (window doubled around the center, back to 3M as soon as it covers the original range).
@{
  Id       = '03b-chart-zoom'
  Title    = 'Chart: zoom (drag, double-click, Ctrl+wheel, 0, Escape)'
  Args     = @('--lang=en-US', '--theme=light', '--amount=100', '--favorites=USD,GBP,JPY', '--selected=USD', '--range=3m')
  Requires = @('Interactive')
  Steps    = @(
    @{ Do = 'assert-exists'; Id = 'ChartCard'; Timeout = 10 }
    @{ Do = 'assert-text'; Id = 'RangeButton_3M'; Prop = 'Selected'; Equals = 'True'; Note = '3M selected at start' }
    @{ Do = 'assert-absent'; Id = 'ChartResetZoomButton'; Note = 'no Reset without zoom' }

    # drag: zoom on the band
    @{ Do = 'assert-text'; Id = 'ChartLow'; Regex = '\d'; Save = 'low3m' }
    @{ Do = 'drag'; Id = 'ChartCard'; FromX = 0.3; FromY = 0.5; ToX = 0.7; ToY = 0.5 }
    @{ Do = 'assert-exists'; Id = 'ChartResetZoomButton'; Timeout = 8; Note = 'zoom: Reset button present' }
    @{ Do = 'assert-text'; Id = 'RangeButton_Custom'; Prop = 'Selected'; Equals = 'True'; Note = 'Custom segment checked after zoom' }
    @{ Do = 'assert-text'; Id = 'RangeButton_3M'; Prop = 'Selected'; Equals = 'False' }
    @{ Do = 'assert-inside'; Id = 'ChartResetZoomButton' }
    @{ Do = 'assert-disjoint'; A = @{ Id = 'RangeSelector' }; B = @{ Id = 'ChartResetZoomButton' }; Note = 'selector / Reset disjoint' }
    @{ Do = 'shot'; Name = 'zoom' }

    # double-click: back to the original range
    @{ Do = 'doubleclick'; Id = 'ChartCard' }
    @{ Do = 'assert-absent'; Id = 'ChartResetZoomButton'; Timeout = 8; Note = 'double-click: zoom cancelled' }
    @{ Do = 'assert-text'; Id = 'RangeButton_3M'; Prop = 'Selected'; Equals = 'True'; Note = 'back on 3M' }

    # Ctrl+wheel: neighboring segment
    @{ Do = 'wheel'; Id = 'ChartCard'; Clicks = 1; Modifier = 'ctrl' }
    @{ Do = 'assert-text'; Id = 'RangeButton_3M'; Prop = 'Selected'; Equals = 'False'; Timeout = 8; Note = 'Ctrl+wheel: the segment changes' }
    @{ Do = 'assert-absent'; Id = 'ChartResetZoomButton' }
    @{ Do = 'select'; Id = 'RangeButton_3M' }
    @{ Do = 'assert-text'; Id = 'RangeButton_3M'; Prop = 'Selected'; Equals = 'True'; Note = 'back on 3M' }

    # key 0
    @{ Do = 'drag'; Id = 'ChartCard'; FromX = 0.2; FromY = 0.5; ToX = 0.6; ToY = 0.5 }
    @{ Do = 'assert-exists'; Id = 'ChartResetZoomButton'; Timeout = 8; Note = 'second zoom' }
    @{ Do = 'keys'; Id = 'ChartCard'; Keys = '0' }
    @{ Do = 'assert-absent'; Id = 'ChartResetZoomButton'; Timeout = 8; Note = 'key 0: zoom cancelled' }
    @{ Do = 'assert-text'; Id = 'RangeButton_3M'; Prop = 'Selected'; Equals = 'True' }

    # repeated - key: widens then leaves the zoom (back to 3M)
    @{ Do = 'drag'; Id = 'ChartCard'; FromX = 0.3; FromY = 0.5; ToX = 0.7; ToY = 0.5 }
    @{ Do = 'assert-exists'; Id = 'ChartResetZoomButton'; Timeout = 8; Note = 'zoom before the - presses' }
    @{ Do = 'keys'; Id = 'ChartCard'; Keys = '-' }
    @{ Do = 'keys'; Id = 'ChartCard'; Keys = '-' }
    @{ Do = 'assert-absent'; Id = 'ChartResetZoomButton'; Timeout = 8; Note = 'two - presses: zoom left' }
    @{ Do = 'assert-text'; Id = 'RangeButton_3M'; Prop = 'Selected'; Equals = 'True' }

    # Escape (several levels: band, reading, zoom)
    @{ Do = 'drag'; Id = 'ChartCard'; FromX = 0.4; FromY = 0.5; ToX = 0.8; ToY = 0.5 }
    @{ Do = 'assert-exists'; Id = 'ChartResetZoomButton'; Timeout = 8; Note = 'third zoom' }
    @{ Do = 'keys'; Id = 'ChartCard'; Keys = '{ESC}' }
    @{ Do = 'keys'; Keys = '{ESC}' }
    @{ Do = 'assert-absent'; Id = 'ChartResetZoomButton'; Timeout = 8; Note = 'Escape: zoom cancelled' }
    @{ Do = 'assert-text'; Id = 'RangeButton_3M'; Prop = 'Selected'; Equals = 'True' }
    @{ Do = 'assert-exists'; Id = 'ChartCard' }
    @{ Do = 'shot'; Name = 'end' }
  )
}
