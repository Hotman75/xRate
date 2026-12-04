# 04-visibility: 4 combinations "sparklines x chart" (Show sparklines / Show history chart settings), and no
# overlap between list, sparklines, amounts, chart and range selector.
# Sparklines are only exposed in the Raw view (id Sparkline, Raw = $true). Settings apply live
# (the panel stays open during the toggles: the main window stays in the UIA tree).
# Language forced to en-US (settings labels known, but only ids and states are used).
@{
  Id       = '04-visibility'
  Title    = 'Visibility: sparklines x chart, without overlap'
  Args     = @('--lang=en-US', '--theme=light', '--amount=100', '--favorites=USD,GBP,JPY', '--selected=USD')
  Requires = @('Interactive')
  Steps    = @(
    # combination 1: sparklines + chart (default)
    @{ Do = 'assert-exists'; Id = 'FavoriteRow_USD'; Timeout = 10 }
    @{ Do = 'assert-exists'; Id = 'Sparkline'; Within = 'FavoriteRow_USD'; Raw = $true; Note = 'C1: USD sparkline present' }
    @{ Do = 'assert-exists'; Id = 'Sparkline'; Within = 'FavoriteRow_GBP'; Raw = $true; Note = 'C1: GBP sparkline present' }
    @{ Do = 'assert-exists'; Id = 'ChartCard'; Note = 'C1: chart present' }
    @{ Do = 'assert-disjoint'; A = @{ Id = 'Sparkline'; Within = 'FavoriteRow_USD'; Raw = $true }; B = @{ Id = 'AmountText'; Within = 'FavoriteRow_USD' }; Note = 'C1: sparkline / amount disjoint' }
    @{ Do = 'assert-disjoint'; A = @{ Id = 'Sparkline'; Within = 'FavoriteRow_GBP'; Raw = $true }; B = @{ Id = 'AmountText'; Within = 'FavoriteRow_GBP' }; Note = 'C1: sparkline / GBP amount disjoint' }
    @{ Do = 'assert-disjoint'; A = @{ Id = 'FavoritesList' }; B = @{ Id = 'ChartCard' }; Note = 'C1: list / chart disjoint' }
    @{ Do = 'assert-disjoint'; A = @{ Id = 'FavoritesList' }; B = @{ Id = 'RangeSelector' }; Note = 'C1: list / range selector disjoint' }
    @{ Do = 'assert-disjoint'; A = @{ Id = 'ChartCard' }; B = @{ Id = 'ChartLow' }; Note = 'C1: chart / statistics disjoint' }
    @{ Do = 'assert-inside'; Id = 'ChartCard' }
    @{ Do = 'shot'; Name = 'c1-sparklines-chart' }

    # combination 2: without sparklines, with chart
    @{ Do = 'invoke'; Id = 'SettingsButton' }
    @{ Do = 'assert-exists'; Id = 'ShowSparklinesToggle'; Timeout = 5 }
    @{ Do = 'assert-toggle'; Id = 'ShowSparklinesToggle'; State = 'On' }
    @{ Do = 'assert-toggle'; Id = 'ShowHistoryChartToggle'; State = 'On' }
    @{ Do = 'assert-absent'; Id = 'StartWithWindowsToggle'; Timeout = 3; Note = 'Start with Windows hidden in demo (no package identity)' }
    @{ Do = 'toggle'; Id = 'ShowSparklinesToggle'; State = 'Off' }
    @{ Do = 'assert-toggle'; Id = 'ShowSparklinesToggle'; State = 'Off' }
    @{ Do = 'assert-absent'; Id = 'Sparkline'; Within = 'FavoriteRow_USD'; Raw = $true; Timeout = 5; Note = 'C2: USD sparkline hidden' }
    @{ Do = 'assert-absent'; Id = 'Sparkline'; Within = 'FavoriteRow_GBP'; Raw = $true; Note = 'C2: GBP sparkline hidden' }
    @{ Do = 'assert-exists'; Id = 'ChartCard'; Note = 'C2: chart present' }
    @{ Do = 'assert-disjoint'; A = @{ Id = 'FavoritesList' }; B = @{ Id = 'ChartCard' }; Note = 'C2: list / chart disjoint' }
    @{ Do = 'assert-exists'; Id = 'AmountText'; Within = 'FavoriteRow_USD'; Note = 'C2: amounts still there' }
    @{ Do = 'shot'; Name = 'c2-no-sparklines'; Popups = $true }

    # combination 3: without sparklines, without chart
    @{ Do = 'toggle'; Id = 'ShowHistoryChartToggle'; State = 'Off' }
    @{ Do = 'assert-toggle'; Id = 'ShowHistoryChartToggle'; State = 'Off' }
    @{ Do = 'assert-absent'; Id = 'ChartCard'; Timeout = 5; Note = 'C3: chart hidden' }
    @{ Do = 'assert-absent'; Id = 'Sparkline'; Within = 'FavoriteRow_USD'; Raw = $true; Note = 'C3: sparkline hidden' }
    @{ Do = 'assert-exists'; Id = 'FavoriteRow_USD'; Note = 'C3: the rows remain' }
    @{ Do = 'assert-inside'; Id = 'FavoritesList'; Note = 'C3: list inside the window' }
    @{ Do = 'shot'; Name = 'c3-nothing'; Popups = $true }

    # combination 4: sparklines, without chart
    @{ Do = 'toggle'; Id = 'ShowSparklinesToggle'; State = 'On' }
    @{ Do = 'assert-toggle'; Id = 'ShowSparklinesToggle'; State = 'On' }
    @{ Do = 'assert-exists'; Id = 'Sparkline'; Within = 'FavoriteRow_USD'; Raw = $true; Timeout = 5; Note = 'C4: USD sparkline present' }
    @{ Do = 'assert-absent'; Id = 'ChartCard'; Note = 'C4: chart still hidden' }
    @{ Do = 'assert-disjoint'; A = @{ Id = 'Sparkline'; Within = 'FavoriteRow_USD'; Raw = $true }; B = @{ Id = 'AmountText'; Within = 'FavoriteRow_USD' }; Note = 'C4: sparkline / amount disjoint' }
    @{ Do = 'shot'; Name = 'c4-sparklines-no-chart'; Popups = $true }

    # back to combination 1: the chart returns
    @{ Do = 'toggle'; Id = 'ShowHistoryChartToggle'; State = 'On' }
    @{ Do = 'assert-exists'; Id = 'ChartCard'; Timeout = 5; Note = 'back to C1: chart returned' }
    @{ Do = 'assert-disjoint'; A = @{ Id = 'FavoritesList' }; B = @{ Id = 'ChartCard' }; Note = 'back to C1: list / chart disjoint' }
  )
}
