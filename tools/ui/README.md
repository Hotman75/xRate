# UI tests (tools/ui)

Replayable PowerShell UI Automation campaign for the xRate app, **always in demo mode** (separate instance, preferences in memory, frozen rates).

The engine is self-contained: app launch and stop, UI Automation helpers, window capture and the inherited verbs live in `tools/ui/lib` (`DemoApp.ps1`, `Uia.ps1`, `WindowShot.ps1`, `Popups.ps1`, `Steps.ps1`).

## Run

```powershell
pwsh tools/ui/Run-UiTests.ps1                                   # all scenarios, Debug x64 exe
pwsh tools/ui/Run-UiTests.ps1 -Scenarios 00-smoke -Repeat 3     # one scenario, 3 passes
pwsh tools/ui/Run-UiTests.ps1 -ExePath <published folder>\xRate.App.exe -OutDir artifacts/ui/trim
```

| Parameter | Purpose |
|---|---|
| `-Scenarios` | ids, prefixes (`01` -> `01-input`) or `.psd1` paths, comma-separated; absent = all |
| `-ExePath` | exe to test; default: latest `xRate.App.exe` under `src/xRate.App/bin/x64/Debug` (the build is run if it is missing) |
| `-SkipBuild` | fails instead of running the build when the Debug exe is missing |
| `-OutDir` | default `artifacts/ui/<yyyyMMdd-HHmmss>/` (ignored by git) |
| `-Repeat` | number of complete passes (stability: 3) |

Output: `report.md`, `report.json`, `shots/*.png` (a screenshot on each failure, plus the `shot` steps). Exit code **1 as soon as one step fails**.

Safety rules: the app is stopped **by PID** only, a real instance is never touched; `--demo` is added automatically if missing; the campaign ends with `Reset-DemoLanguage`; the clipboard is saved before each scenario and restored if it changed; the cursor is put back. Do not use the PC during the campaign (mouse, keyboard, foreground window).

## Statuses

- **OK**: all steps played (SKIPPED steps do not prevent OK).
- **FAIL**: a step fails (or the launch); the scenario stops at that step, screenshot `shots/pN-<id>-NN-FAIL-stepK.png`.
- **SKIP**: precondition not met (scenario or step), with a reason. E.g. `hotkey` in demo mode.

## Scenario format

One file `scenarios/NN-name.psd1` per scenario:

```powershell
@{
  Id       = '01-input'
  Title    = 'Input'
  Args     = @('--lang=en-US', '--theme=light')      # demo options of the app, --demo implicit
  Requires = @('Interactive')                         # Interactive, Clipboard, NotDemo, @{ MinScreen = '1920x1080' }, @{ Blocked = 'reason' } (known bug: SKIP)
  Steps    = @( @{ Do = '...'; ... } )
}
```

### Step target

`Id` (AutomationId), `Within` (AutomationId of an ancestor, for repeated ids such as `AmountText` in `FavoriteRow_USD`), `Raw = $true` (Raw view: `AccessibilityView="Raw"` elements, e.g. `Sparkline`), `Prop` (property read: `Name` by default, `HelpText`, `Value`, `Toggle`, `Selected`, `Enabled`, `Offscreen`, `ItemStatus`), or `Clipboard = $true` (clipboard text). `Timeout` (s, default 5): assertions poll until success or timeout.

### Inherited verbs (`lib/Steps.ps1`, `Invoke-SceneStep`)

`invoke`, `select`, `toggle` (`State`), `value` (`Value`, `{name}` tokens), `range`, `scroll` (`Percent`), `scrollto` (`Target`), `pick` (`Within`, `Name`), `focus`, `wait` (`Ms`). They accept neither `Within` nor `Raw`.

### Newer verbs

| Verb | Parameters | Checks / does |
|---|---|---|
| `assert-text` | target + `Equals` / `NotEquals` / `Contains` / `Regex` (at least one), `Save` | text read matches; `Save = 'x'` remembers the value for `{x}` |
| `assert-exists` | target | element present |
| `assert-absent` | target | element absent (waits for it to disappear) |
| `assert-toggle` | target + `State` (`On`, `Off`) | TogglePattern state |
| `assert-inside` | target + `Margin` (DIP) | rectangle entirely inside the visible frame of the window |
| `assert-ratio` | `Num`, `Den`, `Expected`, `Tolerance` (relative, default 0.005) | `Num / Den ~ Expected`. `Num`/`Den`: target (table) or token text (`'{usd1250}'`); `Expected`: number or pair `@('{a}', '{b}')`. Numbers read whatever the regional format (`1 371,12`, `1,371.12`, `¥205,312`) |
| `assert-disjoint` | `A`, `B` (targets: table `@{ Id; Within; Raw }`), `Gap` (px, default 0) | the two rectangles do not overlap |
| `assert-caption-hole` | target | the title bar button receives the mouse (hole in the title bar input window) and minimize / close are not covered by that hole |
| `minimize-restore` | - | minimizes the window, then restores it |
| `assert-luminance` | `Mode` (`Light` > 0.6, `Dark` < 0.4, `System` = Windows app theme), `X`, `Y` (fractions of the window frame, default 0.02 / 0.5 = left margin) | background luminance read on screen (window in the foreground) |
| `hover` | target + `X`, `Y` (fractions of the rectangle, default 0.5) | TOPMOST window in the foreground, cursor placed with a real movement |
| `drag` | target + `FromX`, `FromY`, `ToX`, `ToY` (fractions of the rectangle, default 0.5) | left press at From, progressive move (12 steps of 15 ms) to To, release (always released, even on error) |
| `wheel` | target + `Clicks` (integer, positive = forward, 1 click = 120), `Modifier` (`'ctrl'`, optional), `X`, `Y` (fractions, default 0.5) | wheel over the element; with `ctrl`, VK_CONTROL held during the wheel then released (even on error) |
| `click` | target + `X`, `Y` (fractions, default 0.5 = center) | single left click (40 ms press); used to test pointer focus (caret at end of text) |
| `doubleclick` | target + `X`, `Y` (fractions, default 0.5 = center) | left double-click (100 ms interval, below the system delay) |
| `resize` | `Width`, `Height` (DIP) | resizes, waits for stability; tokens `{width}` `{height}` = size obtained |
| `hotkey` | `Combo` (`Ctrl+Alt+X`) | **SKIPPED in demo mode** (hotkey never registered) |
| `keys` | `Keys` (SendKeys syntax), optional target (focus), `Ms` | keyboard input, window in the foreground |
| `shot` | `Name`, `Popups` | screenshot in `shots/` |

Every step accepts `Requires` (its own precondition, otherwise SKIP) and `Note` (report label).

## Files

- `Run-UiTests.ps1`: selection, exe, passes x scenarios loop, clipboard, report, exit code.
- `lib/DemoApp.ps1`, `lib/Uia.ps1`, `lib/WindowShot.ps1`, `lib/Popups.ps1`, `lib/Steps.ps1`: demo launch, UI Automation by AutomationId, window capture, inherited verbs.
- `lib/Read.ps1`: lookup (`Within`, Raw view), properties, localized numbers, clipboard.
- `lib/Assert.ps1`: assertions with active waiting.
- `lib/Window.ps1`: foreground, TOPMOST, size in DIP, visible frame.
- `lib/Mouse.ps1`: hover, drag (`drag`), wheel (`wheel`), double-click (`doubleclick`) through SendInput; single click (`click`).
- `lib/Hotkey.ps1`: global hotkey (and skip reason in demo mode).
- `lib/Layout.ps1`: overlap of two elements, luminance of a background point.
- `lib/Caption.ps1`: title bar input regions (`assert-caption-hole`).
- `lib/TestSteps.ps1`: verb dispatch, preconditions, screenshots.
- `lib/Report.ps1`: statuses, `report.md`, `report.json`.
- `scenarios/00-smoke.psd1`: engine reference scenario.
- `scenarios/03-chart.psd1` (ranges including 3M and Max, 360 px), `03b-chart-zoom.psd1` (drag, double-click, Ctrl+wheel, 0, Escape), `03c-chart-compare.psd1` (`--compare`, `CompareChip_{CODE}` chips, cap of 4 curves), `02c-temporary.psd1` (temporary currencies: typed target, picker, star, cross). `04-visibility.psd1` also checks that `StartWithWindowsToggle` is absent in demo mode.

## Known pitfalls

- `drag`, `wheel`, `click`, `doubleclick` use the real mouse (SendInput): window in the foreground, PC unusable during the step. Examples: `@{ Do = 'drag'; Id = 'ChartCard'; Raw = $true; FromX = 0.3; FromY = 0.5; ToX = 0.7; ToY = 0.5 }`, `@{ Do = 'wheel'; Id = 'ChartCard'; Clicks = 3; Modifier = 'ctrl' }`.
- Hover and keyboard need the active window: `hover` and `keys` bring it to the foreground (TOPMOST for `hover`).
- `ChartCard.HelpText` carries a value before any hover (last point): check that it **changes** (`NotEquals = '{before}'`).
- Favorite row ids are repeated (`AmountText`): always specify `Within`.
- A window that is too small leaves elements off-screen (no rectangle): `scrollto` before `assert-inside` or `hover`.
- An element with `Visibility="Collapsed"` does not exist for UIA (`assert-absent` succeeds).
- `FavoritesEmptyState` and `CustomRangeEditor` (StackPanel without a UIA peer) are not exposed: test the absence of the list, or `CustomRangeFrom/To/Apply`.
- `-Scenarios 02` only selects `02-favorites`; `02b-favorites-cap` must be named in full.
- First launch of a freshly published exe (`artifacts/publish/App-x64`): the window may not appear within 40 s (2 failures "Main window did not appear" on 00-smoke and 01-input, no crash in the event viewer, next pass green). Rerun the campaign before concluding to a crash; a real trimmed crash reproduces on every launch.
- `--compare`: three series (USD selected + GBP, JPY); ChartLow, ChartCard and the statistics do not exist while `ComparisonChart` is shown.
