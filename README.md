# xRate

Currency converter for Windows. Free, no ads, open source (MIT). Available as a standalone desktop app and as an extension for the PowerToys Command Palette.

<img width="404" height="531" alt="desktop" src="https://github.com/user-attachments/assets/b28db84d-52e6-40cf-b088-329704e412b1" />
<br><br>
<img width="784" height="473" alt="cmdpal" src="https://github.com/user-attachments/assets/af713db9-0417-4c00-8dd6-3bd441f5a339" />

## 🖥 Desktop Application

* **Instant conversion**: type an amount, see it converted. Type in any row to convert the other way. Over 150 currencies, plus precious metals and cryptocurrencies.
* **Math support**: arithmetic (+, -, *, /) directly in the amount field.
* **Favorites**: up to 12 currencies converted at once, with a 7-day sparkline and daily variation for each.
* **History chart**: 1 week, 1 month, 3 months, 1 year, 5 years, Max (all available history) or a custom range, with Low / High / Average, values on hover and CSV export. Zoom by dragging across the chart (double-click or Reset to go back), or step through the ranges with Ctrl+mouse wheel.
* **Compare mode**: plot up to 4 currencies on one chart as a percentage change, picked with the dots on your favorites.
* **Compact mode**: a small always-on-top window, opened with the global shortcut Ctrl+Alt+X (configurable).
* **Start with Windows**: optional, off by default; starts quietly in the notification area when "Keep in tray" is on.
* **Quick convert**: from the notification area icon. Optional Ctrl+Alt+C converts the clipboard or the selected text (off by default).
* **Fees and custom rates**: add a bank or card fee (Visa, Mastercard, Bank presets or custom %) and set your own rate for a pair.
* **Past dates**: convert at the rate of a given day, with no fallback to today's rate.
* **Conversion history**: your last 200 conversions.
* **Rate alerts**: notified when a pair crosses a threshold, checked every hour in the background.
* **Windows 11 widget**: small, medium and large.
* **Backup**: export and import your settings to a file.
* **Offline**: the last downloaded rates stay available without a connection.
* **7 languages**: English, French, German, Spanish, Portuguese (Brazil), Japanese, Simplified Chinese. Numbers follow the language format.
* **Themes**: light, dark or system, with an optional Windows accent color.

<img width="404" height="531" alt="desktop2" src="https://github.com/user-attachments/assets/5d87caf3-45d2-43fa-8883-3a7951a4d7c6" />


## ⚡ Command Palette

xRate integrates into the PowerToys Command Palette for near-instant access.

* **Flexible syntax & math**: queries like (100+20)*1.1 USD to EUR, 100$, 100 EUR GBP, or just 100 to use your default currencies. Natural language is complete in English and French; other languages support connectors, codes and symbols.
* **Smart recognition**: currency symbols ($, €, £, ¥, ...), ISO codes, mixed currencies, cryptocurrencies.
* **Past dates and fees** in the query.
* **xRate favorites** page shared with the app.
* **Supported currencies**: browse the full catalog.
* **Direct result** without opening a page.
<img width="784" height="473" alt="cmdpal2" src="https://github.com/user-attachments/assets/28f156c2-92d9-4189-9769-0273f07cec5f" />


## 🔄 Shared Settings

The app and the extension share the same configuration (favorites, default pair).
* A change made in the desktop app is applied to the Command Palette.
* Conversely, updating your favorites or defaults in the Command Palette updates the app.

<img width="784" height="473" alt="cmdpal_settings" src="https://github.com/user-attachments/assets/4b3aa56a-9666-4622-a255-24e80c565d28" />


## 📊 Data Source

Daily exchange rates come from the [Frankfurter API](https://frankfurter.dev/) (European Central Bank and other central banks). If it is unavailable, xRate falls back to [fawazahmed0/exchange-api](https://github.com/fawazahmed0/exchange-api). Rates are daily, not real-time. See `THIRD-PARTY-NOTICES.md` and `PRIVACY.md`.

## 📥 Installation

1. **Download xRate Desktop App**: available on the Microsoft Store for automatic updates.  
   [**xRate - Quic Currency Converter**](https://apps.microsoft.com/detail/9nm38wvxbcrq)
2. **PowerToys**: to use the Command Palette extension, Microsoft PowerToys must be installed on your system.  
   [Download PowerToys here](https://learn.microsoft.com/windows/powertoys/install)

Requires Windows 10 (version 2004) or Windows 11, x64 or ARM64. The widget requires Windows 11.

## 🛠 Build from source

Requirements: .NET 10 SDK and the Windows 11 SDK (10.0.26100). Stack: WinUI 3 / Windows App SDK 2.0.1.

```powershell
# Build
dotnet build xRate.slnx -p:Platform=x64 -p:AppxPackageSigningEnabled=false

# Tests (xunit.v3)
dotnet test --project src/xRate.Core.Tests/xRate.Core.Tests.csproj -p:Platform=x64
dotnet test --project src/xRate.Presentation.Tests/xRate.Presentation.Tests.csproj -p:Platform=x64
```

Release tooling:

```powershell
pwsh tools/release/Publish-Trimmed.ps1   # trimmed publication (app + extension, x64 + ARM64) with the IL warning check
pwsh tools/release/Build-Msix.ps1        # test-signed MSIX packages (for WACK)
pwsh tools/ui/Run-UiTests.ps1            # UI test campaign (demo mode, do not use the PC meanwhile)
```

Layout: `src/xRate.Core` (logic), `src/xRate.Presentation` (view models), `src/xRate.App` (WinUI 3 app), `src/xRateExt` (Command Palette extension), `tools/` (release, UI tests, upgrade kit), `docs/` (plans, Store material).

---

**Author**: Othman AMOR  
**License**: MIT
