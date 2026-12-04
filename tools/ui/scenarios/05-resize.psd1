# 05-resize: minimum, default (440x744) and large sizes; essential elements inside the window, scrolling
# to the last favorite at the minimum size (the list scrolls by itself). A request of 200x200 DIP must give a window at least equal to the
# minimum enforced by the app (360x450): read with the {width} / {height} tokens (size obtained).
# 5 favorites (not 3) so that the list overflows at the minimum size.
@{
  Id       = '05-resize'
  Title    = 'Resize: min / default / large, scrolling'
  Args     = @('--lang=en-US', '--theme=light', '--amount=100', '--favorites=USD,GBP,JPY,CHF,CAD', '--selected=USD')
  Requires = @()
  Steps    = @(
    # default size
    @{ Do = 'assert-exists'; Id = 'FavoriteRow_USD'; Timeout = 10 }
    @{ Do = 'resize'; Width = 440; Height = 744; Note = 'default size' }
    @{ Do = 'assert-inside'; Id = 'SourceCurrencyButton' }
    @{ Do = 'assert-inside'; Id = 'SwapButton' }
    @{ Do = 'assert-inside'; Id = 'FromAmountTextBox' }
    @{ Do = 'assert-inside'; Id = 'FavoritesList' }
    @{ Do = 'assert-inside'; Id = 'SettingsButton' }
    @{ Do = 'assert-inside'; Id = 'RefreshButton' }
    @{ Do = 'shot'; Name = 'default' }

    # minimum size (200x200 requested: the app enforces its minimum)
    @{ Do = 'resize'; Width = 200; Height = 200; Note = 'request below the minimum' }
    @{ Do = 'assert-ratio'; Num = '{width}'; Den = '1'; Expected = 360; Tolerance = 0.08; Note = 'minimum width ~ 360 DIP (visible frame, shadow excluded, +/- 8 %)' }
    @{ Do = 'assert-ratio'; Num = '{height}'; Den = '1'; Expected = 450; Tolerance = 0.08; Note = 'minimum height ~ 450 DIP (visible frame, +/- 8 %)' }
    @{ Do = 'assert-inside'; Id = 'SourceCurrencyButton'; Timeout = 8 }
    @{ Do = 'assert-inside'; Id = 'SwapButton' }
    @{ Do = 'assert-inside'; Id = 'FromAmountTextBox' }
    @{ Do = 'assert-inside'; Id = 'SettingsButton'; Note = 'bottom bar visible at the minimum' }
    @{ Do = 'assert-inside'; Id = 'RefreshButton' }
    @{ Do = 'shot'; Name = 'minimum' }

    # scrolling: the favorites list (5 rows) scrolls inside the window
    @{ Do = 'scroll'; Id = 'FavoritesList'; Percent = 100 }
    @{ Do = 'assert-inside'; Id = 'FavoriteRow_CAD'; Timeout = 8; Note = 'last favorite visible after scrolling the list' }
    @{ Do = 'shot'; Name = 'minimum-scrolled' }
    @{ Do = 'scroll'; Id = 'FavoritesList'; Percent = 0 }
    @{ Do = 'assert-inside'; Id = 'FavoriteRow_USD'; Timeout = 8; Note = 'back at the top of the list' }

    # large size
    @{ Do = 'resize'; Width = 640; Height = 900; Requires = @(@{ MinScreen = '700x960' }); Note = 'large size' }
    @{ Do = 'assert-inside'; Id = 'FavoriteRow_CAD'; Timeout = 8; Requires = @(@{ MinScreen = '700x960' }); Note = 'large: all favorites visible' }
    @{ Do = 'assert-inside'; Id = 'ChartCard'; Requires = @(@{ MinScreen = '700x960' }) }
    @{ Do = 'assert-inside'; Id = 'ChartAverage'; Requires = @(@{ MinScreen = '700x960' }) }
    @{ Do = 'assert-inside'; Id = 'RefreshButton'; Requires = @(@{ MinScreen = '700x960' }) }
    @{ Do = 'shot'; Name = 'large'; Requires = @(@{ MinScreen = '700x960' }) }

    # back to the default size
    @{ Do = 'resize'; Width = 440; Height = 744 }
    @{ Do = 'assert-inside'; Id = 'FavoritesList'; Timeout = 8 }
    @{ Do = 'assert-inside'; Id = 'RefreshButton' }
  )
}
