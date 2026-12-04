# 08-welcome: full welcome screen (--screen=welcome): title, source currency via the picker, removing then adding a
# favorite, "notification area" checkbox, "Get started", then check of the main view (chosen source and favorites).
# Language forced to en-US (picker names known). The welcome rows have no AutomationId: the
# removal targets the first WelcomeRemoveFavoriteButton (USD row); the result is checked in the main view.
@{
  Id       = '08-welcome'
  Title    = 'Welcome: source, favorites, start through to the main view'
  Args     = @('--lang=en-US', '--theme=light', '--screen=welcome')
  Requires = @('Interactive')
  Steps    = @(
    @{ Do = 'assert-exists'; Id = 'WelcomeDialog'; Timeout = 15 }
    @{ Do = 'assert-exists'; Id = 'WelcomeTitle' }
    @{ Do = 'assert-exists'; Id = 'WelcomeMessage' }
    @{ Do = 'assert-exists'; Id = 'WelcomeSourceButton' }
    @{ Do = 'assert-exists'; Id = 'WelcomeFavoritesList' }
    @{ Do = 'assert-exists'; Id = 'WelcomeGetStartedButton' }
    @{ Do = 'assert-exists'; Id = 'WelcomeSkipButton' }
    @{ Do = 'assert-inside'; Id = 'WelcomeGetStartedButton'; Note = 'confirm button inside the window' }
    @{ Do = 'shot'; Name = 'welcome' }

    # source currency: picker, choosing GBP
    @{ Do = 'invoke'; Id = 'WelcomeSourceButton' }
    @{ Do = 'assert-exists'; Id = 'CurrencyPickerSearchBox'; Timeout = 5; Note = 'source picker open' }
    @{ Do = 'value'; Id = 'CurrencyPickerSearchBox'; Value = 'GBP' }
    @{ Do = 'pick'; Within = 'CurrencyPickerResults'; Name = 'GBP, British Pound' }
    @{ Do = 'assert-absent'; Id = 'CurrencyPickerSearchBox'; Timeout = 5; Note = 'picker closed' }
    @{ Do = 'assert-exists'; Id = 'WelcomeGetStartedButton'; Timeout = 5; Note = 'back to the welcome screen' }

    # favorites: removing the first row, adding NZD from the picker
    @{ Do = 'invoke'; Id = 'WelcomeRemoveFavoriteButton' }
    @{ Do = 'invoke'; Id = 'WelcomeAddFavoriteButton' }
    @{ Do = 'assert-exists'; Id = 'CurrencyPickerSearchBox'; Timeout = 5; Note = 'favorites picker open' }
    @{ Do = 'value'; Id = 'CurrencyPickerSearchBox'; Value = 'NZD' }
    @{ Do = 'pick'; Within = 'CurrencyPickerResults'; Name = 'NZD, New Zealand Dollar' }
    @{ Do = 'assert-absent'; Id = 'CurrencyPickerSearchBox'; Timeout = 5 }
    @{ Do = 'assert-exists'; Id = 'WelcomeGetStartedButton'; Timeout = 5 }
    @{ Do = 'shot'; Name = 'choices' }

    # "notification area" checkbox: can be toggled
    @{ Do = 'assert-toggle'; Id = 'WelcomeStayInTrayCheckBox'; State = 'Off'; Note = 'checkbox unchecked by default' }
    @{ Do = 'toggle'; Id = 'WelcomeStayInTrayCheckBox'; State = 'On' }
    @{ Do = 'assert-toggle'; Id = 'WelcomeStayInTrayCheckBox'; State = 'On' }

    # Get started: the main view reflects the choices
    @{ Do = 'invoke'; Id = 'WelcomeGetStartedButton' }
    @{ Do = 'assert-absent'; Id = 'WelcomeDialog'; Timeout = 8; Note = 'welcome closed' }
    @{ Do = 'assert-exists'; Id = 'FavoritesList'; Timeout = 8; Note = 'main view shown' }
    @{ Do = 'assert-text'; Id = 'SourceCurrencyButton'; Contains = 'GBP'; Note = 'source = GBP' }
    @{ Do = 'assert-exists'; Id = 'FavoriteRow_NZD'; Timeout = 5; Note = 'NZD favorite added' }
    @{ Do = 'assert-absent'; Id = 'FavoriteRow_USD'; Note = 'USD favorite removed' }
    @{ Do = 'assert-exists'; Id = 'FavoriteRow_JPY' }
    @{ Do = 'assert-ratio'; Num = @{ Id = 'FavoritesCount' }; Den = '1'; Expected = 5; Tolerance = 0; Note = 'counter = 5 (5 - 1 + 1)' }
    @{ Do = 'shot'; Name = 'main-view' }
  )
}
