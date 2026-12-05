# Third-party notices

xRate includes third-party material listed below, distributed under their own licenses.

## flag-icons

- Project: https://github.com/lipis/flag-icons (npm package `flag-icons`, version 7.6.0)
- Files: `src/xRate.App/Assets/Flags/svg/*.svg` (1x1 flags, subset matching the currency flag table, unmodified)
- Derived files: `src/xRateExt/Assets/Round/*.png` (the same 1x1 flags rasterized at 128 px, clipped to a disc with a thin
  ring, by `tools/assets/Render-ExtIcons.ps1`)
- License: MIT

```
The MIT License (MIT)

Copyright (c) 2013 Panayiotis Lipiridis

Permission is hereby granted, free of charge, to any person obtaining a copy of
this software and associated documentation files (the "Software"), to deal in
the Software without restriction, including without limitation the rights to
use, copy, modify, merge, publish, distribute, sublicense, and/or sell copies
of the Software, and to permit persons to whom the Software is furnished to do
so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all
copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
SOFTWARE.
```

## Country flag PNG images

- Files: `src/xRate.App/Assets/Flags/*.png` (used by the Command Palette extension, carried over from xRate v1).
- Origin and license: not yet documented. To be identified and credited here before the next release.

## Ubuntu font

- Files: `src/xRate.App/Assets/Fonts/Ubuntu-Regular.ttf`, `Ubuntu-Medium.ttf`.
- Project: https://design.ubuntu.com/font (Canonical Ltd and Dalton Maag).
- License: Ubuntu Font Licence 1.0 (to be confirmed against the font files; the licence text is not yet bundled in this repository).

## NuGet packages

Referenced by the shipped projects (versions pinned in `src/Directory.Packages.props`):

| Package | Version | Used by | License |
|---|---|---|---|
| Microsoft.WindowsAppSDK | 2.0.1 | app, extension | Microsoft Software License Terms (see the package) |
| Microsoft.Windows.SDK.BuildTools | 10.0.28000.1839 | app, extension (build) | Microsoft Software License Terms (see the package) |
| Microsoft.Windows.CsWinRT | 2.2.0 | extension | MIT |
| Microsoft.CommandPalette.Extensions | 0.9.260303001 | extension | MIT |
| Shmuelie.WinRTServer | 2.2.1 | app, extension | MIT |
| CommunityToolkit.Mvvm | 8.4.2 | `xRate.Presentation` | MIT |

Test-only (not distributed): xunit.v3 4.0.3 (Apache-2.0).

Each package is distributed under the license shipped in its NuGet package; refer to it for the full text.

## Exchange-rate data sources

xRate downloads data at run time; no data is bundled.

- [Frankfurter](https://frankfurter.dev/) (`api.frankfurter.dev`): main source, daily rates and history (European Central Bank and other central banks).
- [fawazahmed0/exchange-api](https://github.com/fawazahmed0/exchange-api) (via jsDelivr and currency-api.pages.dev): fallback source, used only when Frankfurter is unavailable.
