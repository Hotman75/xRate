# Privacy Policy

Applies to **xRate: Currency Converter** and **xRate: Currency Converter for Command Palette**, published on the Microsoft Store by Othman AMOR.

Last updated: December 2, 2026.

## Summary
xRate does not collect, sell or share any personal data. There is no account, no advertising, no analytics and no telemetry. Everything you set up in xRate stays on your PC.

## Network requests
xRate connects to the internet only to download currency data, over HTTPS:

| Service | Address | Used for |
|---|---|---|
| Frankfurter | `api.frankfurter.dev` | Daily exchange rates, rate history and the list of currencies (main source) |
| fawazahmed0 currency API | `cdn.jsdelivr.net` and `latest.currency-api.pages.dev` | Backup source of daily rates when the main source is unavailable |

These requests contain only what is needed to get the rates (currency codes and dates). They contain no personal information, no identifier of you or your device, and nothing you typed. Like any web request, they reveal your IP address to the service that answers them; xRate has no control over those services' own logs. See their respective websites for their policies.

xRate also opens Microsoft Store pages when you choose to rate the app or to install the desktop app from the extension. These are handled by the Microsoft Store and your browser, under Microsoft's privacy statement.

## Data stored on your PC
xRate stores the following in its local app data folder, shared by the app and the extension:

- your preferences (favorite currencies, theme, language, shortcuts, fees, custom rates and other settings);
- your rate alerts;
- your conversion history, if the option is turned on (it can be turned off and cleared in Settings);
- a cache of exchange rates, rate history and the currency list, so that the latest rates stay available offline.

This data never leaves your PC. It is removed when both xRate packages (app and extension) are uninstalled.

## Backup files
Settings can be exported to a backup file and imported again, only when you ask for it. You choose where the file is saved; xRate does not upload it anywhere.

## Notifications and background tasks
Rate alerts are checked in the background about once an hour by downloading rates as described above. Notifications are shown by Windows on your PC; no notification service of xRate's own is involved.

## Children
xRate is suitable for all ages and collects no data from anyone, including children.

## Changes
Any change to this policy will be published in this file, in the project's public repository.

## Contact
Questions or concerns: open an issue at https://github.com/Hotman75/xRate/issues.
