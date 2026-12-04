# 06-themes: light / dark / system theme (background luminance read on screen) and brand / Windows accent.
# The starting theme is set by --theme (demo), then changed with the buttons of the Settings panel (live).
# Luminance: background point on the left (X = 0.02) outside the cards; System mode = Windows app theme
# (HKCU AppsUseLightTheme). The Windows accent depends on the machine: only the state (Selected) is checked here, the
# rendering is verified by hand.
@{
  Id       = '06-themes'
  Title    = 'Themes: light / dark / system, accent'
  Args     = @('--lang=en-US', '--theme=dark', '--amount=100', '--favorites=USD,GBP,JPY', '--selected=USD')
  Requires = @('Interactive')
  Steps    = @(
    @{ Do = 'assert-exists'; Id = 'FavoriteRow_USD'; Timeout = 10 }
    @{ Do = 'assert-luminance'; Mode = 'Dark'; Timeout = 8; Note = 'start --theme=dark: dark background' }
    @{ Do = 'shot'; Name = 'dark' }

    @{ Do = 'invoke'; Id = 'SettingsButton' }
    @{ Do = 'assert-exists'; Id = 'ThemeLightButton'; Timeout = 5 }
    @{ Do = 'assert-text'; Id = 'ThemeDarkButton'; Prop = 'Selected'; Equals = 'True'; Note = 'Dark button checked' }

    @{ Do = 'select'; Id = 'ThemeLightButton' }
    @{ Do = 'assert-text'; Id = 'ThemeLightButton'; Prop = 'Selected'; Equals = 'True' }
    @{ Do = 'assert-luminance'; Mode = 'Light'; Timeout = 8; Note = 'light theme: light background' }
    @{ Do = 'shot'; Name = 'light'; Popups = $true }

    @{ Do = 'select'; Id = 'ThemeDarkButton' }
    @{ Do = 'assert-text'; Id = 'ThemeDarkButton'; Prop = 'Selected'; Equals = 'True' }
    @{ Do = 'assert-luminance'; Mode = 'Dark'; Timeout = 8; Note = 'dark theme: dark background' }

    @{ Do = 'select'; Id = 'ThemeSystemButton' }
    @{ Do = 'assert-text'; Id = 'ThemeSystemButton'; Prop = 'Selected'; Equals = 'True' }
    @{ Do = 'assert-luminance'; Mode = 'System'; Timeout = 8; Note = 'system theme: background matches the Windows theme' }
    @{ Do = 'shot'; Name = 'system'; Popups = $true }

    # accent: brand (blue) then Windows; the theme stays consistent (no return to an unexpected background)
    @{ Do = 'select'; Id = 'ThemeLightButton' }
    @{ Do = 'assert-luminance'; Mode = 'Light'; Timeout = 8 }
    @{ Do = 'assert-text'; Id = 'AccentBrandButton'; Prop = 'Selected'; Equals = 'True'; Note = 'brand accent by default' }
    @{ Do = 'select'; Id = 'AccentWindowsButton' }
    @{ Do = 'assert-text'; Id = 'AccentWindowsButton'; Prop = 'Selected'; Equals = 'True'; Note = 'Windows accent checked' }
    @{ Do = 'assert-text'; Id = 'AccentBrandButton'; Prop = 'Selected'; Equals = 'False' }
    @{ Do = 'assert-luminance'; Mode = 'Light'; Timeout = 5; Note = 'background unchanged after the accent change' }
    @{ Do = 'shot'; Name = 'accent-windows'; Popups = $true }
    @{ Do = 'select'; Id = 'AccentBrandButton' }
    @{ Do = 'assert-text'; Id = 'AccentBrandButton'; Prop = 'Selected'; Equals = 'True'; Note = 'back to the brand accent' }
    @{ Do = 'shot'; Name = 'accent-brand'; Popups = $true }
  )
}
