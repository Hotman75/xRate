# xRate

**Type one amount, see it in all your currencies, and find out how much your bank really took.**

xRate is a currency converter for Windows 10 and 11. Free, no ads, no account, open source (MIT). Available as a standalone desktop app and as an extension for the PowerToys Command Palette.

**[Website](https://xrate.hotman.fr/)** · **[Get the app](https://apps.microsoft.com/detail/9nm38wvxbcrq)** · **[Get the Command Palette extension](https://apps.microsoft.com/detail/9pfkdjxlfwsh)** · [Other ways to install](#-installation)

No install needed to try it: convert an amount on the [website](https://xrate.hotman.fr/), or check your bank's markup with the [bank exchange fee calculator](https://xrate.hotman.fr/bank-exchange-fee-calculator/).

<p>
  <img width="320" alt="xRate desktop app" src="docs/images/app-main.png" />
  &nbsp;
  <img width="320" alt="xRate desktop app, dark theme with the history chart" src="docs/images/app-chart-dark.png" />
</p>
<img width="640" alt="xRate in the Command Palette" src="docs/images/cmdpal-convert.png" />

## 🖥 Desktop Application

### Convert

* **Instant conversion**: type an amount, see it converted. Type in any row to convert the other way. Over 150 currencies, plus precious metals and cryptocurrencies.
* **Math support**: arithmetic (+, -, *, /) directly in the amount field.
* **Favorites**: up to 12 currencies converted at once, each with a sparkline and its change over the trend period you choose (1 week, 1 month, 3 months or 1 year).
* **Quick convert**: from the notification area icon, or from any app with an optional shortcut (Ctrl+Alt+K, configurable, off by default). Optional Ctrl+Alt+C converts the clipboard or the selected text (off by default).
* **Past dates**: convert at the rate of a given day, with no fallback to today's rate.
* **Conversion history**: your last 200 conversions.
* **Copy format**: choose the decimal separator of copied values (automatic, point or comma), shared with the extension.

### Know the real cost

* **Check your bank's fee**: enter what your bank actually gave you to see its markup over the market rate, then reuse it as your fee.
* **Fees and custom rates**: add a bank or card fee (Visa, Mastercard, Bank presets or custom %) and set your own rate for a pair.

### Follow the rates

* **History chart**: 1 week, 1 month, 3 months, 1 year, 5 years, Max (all available history) or a custom range, with Low / High / Average, values on hover and CSV export. Zoom by dragging across the chart (double-click or Reset to go back), or step through the ranges with Ctrl+mouse wheel.
* **Compare mode**: plot up to 4 currencies on one chart as a percentage change, picked with the dots on your favorites.
* **At a glance**: 7-day and 30-day change chips on the history chart, and a quick conversion table (1, 10, 100, 1000) from a favorite's menu.
* **Rate alerts**: notified when a pair crosses a threshold, checked every hour in the background.

### Always at hand

* **Compact mode**: a small always-on-top window, opened with the global shortcut Ctrl+Alt+X (configurable).
* **Windows 11 widget**: small, medium and large; the small one can swap the pair or show the next favorite. [See the widget](https://xrate.hotman.fr/currency-widget-windows-11/).
* **Jump List**: right-click the taskbar icon to open the compact window, quick convert or convert the clipboard.
* **Start with Windows**: optional, off by default; starts quietly in the notification area when "Keep in tray" is on.
* **Offline**: the last downloaded rates stay available without a connection.

### Make it yours

* **7 languages**: English, French, German, Spanish, Portuguese (Brazil), Japanese, Simplified Chinese. Numbers follow the language format.
* **Themes**: light, dark or system, with an optional Windows accent color.
* **Backup**: export and import your settings to a file.

<p>
  <img width="320" alt="Compare mode: up to 4 currencies as a percentage change" src="docs/images/app-compare.png" />
  &nbsp;
  <img width="300" alt="Compact mode" src="docs/images/app-compact.png" />
  &nbsp;
  <img width="300" alt="Windows 11 widget" src="docs/images/widget.png" />
</p>


## ⚡ Command Palette

xRate integrates into the PowerToys Command Palette for near-instant access. [See what you can type](https://xrate.hotman.fr/powertoys-currency-converter/).

* **Flexible syntax & math**: queries like (100+20)*1.1 USD to EUR, 100$, 100 EUR GBP, or just 100 to use your default currencies. Natural language is complete in English and French; other languages support connectors, codes and symbols.
* **Several targets at once**: 100 usd to eur, gbp, jpy or simply 15€$¥£ (up to 5).
* **Shorthands**: 2k eur, 1.5m jpy, 15% of 200 eur.
* **Bank fee check**: 112€ = 120$ shows how far a bank or card rate is from the market rate.
* **Smart recognition**: currency symbols ($, €, £, ¥, ...), ISO codes, mixed currencies, cryptocurrencies.
* **Past dates and fees** in the query.
* **xRate favorites** page shared with the app, with the 7-day change of each currency; add, remove and reorder favorites from the palette.
* **Details pane**: rate chart, rate and inverse rate, 7-day and 30-day low / high / change, and a conversion table.
* **Actions** on every result: copy the result, the value with its code or the raw value, swap the pair, open it in the app. Keyboard shortcuts, Undo after removing a favorite, Tab completion of currency codes.
* **Dock**: a band with your first 5 favorites and their daily change, and pinned pairs (PowerToys Dock).
* **History**: rate history of a pair (copy as CSV), plus your recent conversions and rate alerts from the app (read-only).
* **Supported currencies**: browse the full catalog, filtered by fiat, crypto, metals or favorites.
* **Direct result** without opening a page: conversions also show up in the main palette results.
* **Settings** in the palette: default pair, fee, language.
* **Works on its own**, without the desktop app; cached rates show their age while they update.

<p>
  <img width="640" alt="xRate favorites in the Command Palette" src="docs/images/cmdpal-favorites.png" />
  <br>
  <img width="640" alt="Mixed-currency total" src="docs/images/cmdpal-mixed.png" />
</p>


## 🔄 Shared Settings

The app and the extension share the same configuration (favorites, default pair).
* A change made in the desktop app is applied to the Command Palette.
* Conversely, updating your favorites or defaults in the Command Palette updates the app.

<img width="640" alt="Actions on a favorite in the Command Palette" src="docs/images/cmdpal-actions.png" />


## 📊 Data Source

Daily exchange rates come from the [Frankfurter API](https://frankfurter.dev/) (European Central Bank and other central banks). If it is unavailable, xRate falls back to [fawazahmed0/exchange-api](https://github.com/fawazahmed0/exchange-api). Rates are daily, not real-time. See [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md) and [PRIVACY.md](PRIVACY.md).

## 📥 Installation

1. **Desktop app**: on the Microsoft Store, with automatic updates.  
   [**xRate: Currency Converter**](https://apps.microsoft.com/detail/9nm38wvxbcrq), or from a terminal:
   ```powershell
   winget install 9NM38WVXBCRQ -s msstore
   ```
2. **Command Palette extension**: requires [Microsoft PowerToys](https://learn.microsoft.com/windows/powertoys/install) 0.97 or later (Command Palette).  
   [**xRate: Currency Converter for Command Palette**](https://apps.microsoft.com/detail/9pfkdjxlfwsh), or:
   ```powershell
   winget install 9PFKDJXLFWSH -s msstore
   ```
   The extension works on its own; with the desktop app installed, both share their favorites and settings.

Requires Windows 10 (version 2004) or Windows 11, x64 or ARM64. The widget requires Windows 11.

### Install from GitHub Releases

For PCs without the Microsoft Store. Each product has its own releases: tags `app-vX.Y.Z` (desktop app) and `ext-vX.Y.Z` (Command Palette extension), on the [Releases page](https://github.com/Hotman75/xRate/releases).

1. From the release, download into the same folder: the `.msixbundle`, `xRate-signing.cer` and `Install-xRate.ps1`. Optionally, check them against `SHA256SUMS`, or check their provenance with `gh attestation verify <file> --repo Hotman75/xRate`.
2. In that folder, run:
   ```powershell
   powershell -ExecutionPolicy Bypass -File .\Install-xRate.ps1
   ```
   The script checks the signature, adds the xRate certificate to the trusted people of the PC (`LocalMachine\TrustedPeople`, one administrator prompt), then installs the package for your account.

The packages are signed with a self-signed certificate: without step 2, Windows refuses them (error `0x800B0109`). Both products are self-contained (no runtime to install); the extension requires PowerToys 0.97 or later.

**Update**: download the new release and run `Install-xRate.ps1` again (no administrator prompt once the certificate is trusted); your data is kept. There is no automatic update.  
**Uninstall**: Settings > Apps. Optionally, remove the xRate certificate from `LocalMachine\TrustedPeople` (`certlm.msc`, Trusted People).

> [!WARNING]
> The GitHub package has the same identity as the Microsoft Store version: it **replaces** the Store version (same data and settings) instead of installing next to it. It does not update itself; the Store takes over again as soon as it ships a higher version. If the same version is already installed from the Store, the script stops (`0x80073CFB`): keep the Store version, or export your settings (Settings > Backup) and uninstall it first.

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

Layout: `src/xRate.Core` (logic), `src/xRate.Presentation` (view models), `src/xRate.App` (WinUI 3 app), `src/xRateExt` (Command Palette extension), `tools/` (release, UI tests, upgrade kit).

---

**Website**: [xrate.hotman.fr](https://xrate.hotman.fr/)  
**Questions and bugs**: [open an issue](https://github.com/Hotman75/xRate/issues)  
**Author**: Othman AMOR  
**License**: the code is under the [MIT License](LICENSE). Third-party material is listed in [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).

The xRate name and logo are not covered by the MIT License. If you publish a modified version, please use your own name and icon.
