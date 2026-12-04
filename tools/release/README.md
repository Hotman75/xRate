# tools/release - publish, test MSIX, WACK

PowerShell 7 scripts (`pwsh`), run from the repository root. Release configuration only.

| Script | Purpose |
|---|---|
| `Publish-Trimmed.ps1 [-Project App\|Ext\|All] [-Platform x64\|ARM64\|All] [-OutDir <folder>] [-SkipOutputCheck]` | **Cold** trimmed publish (`dotnet clean` then `publish`: ILLink is incremental and no longer prints its warnings on the second pass), comparison of the `IL####` warnings with `il-baseline.txt`, then `Test-PublishOutput.ps1`. Default output: `artifacts/publish/<Project>-<Platform>`. Exit code 0 = OK. |
| `Test-PublishOutput.ps1 -Path <folder> -Project App\|Ext -Platform x64\|ARM64` | Checks a published folder: PE architecture, required files, `.winmd`, 7 languages in `resources.pri`, no `.pdb` or stray Debug binary. |
| `Build-Msix.ps1 [-Project App\|Ext\|All] [-Platform x64\|ARM64]` | Release MSIX packages signed with a self-signed test certificate (subject = Publisher of the manifests, friendly name `xRate test (WACK)`), without elevation. Output: `artifacts/msix/<Project>-<Platform>/`, certificate `artifacts/wack/xRate-test.cer`. |
| `Run-Wack.ps1 -Package <msix> [-Cer <cer>]` | Windows App Certification Kit. **Administrator terminal** required. Imports the test certificate into `LocalMachine\TrustedPeople`, then runs `appcert.exe test`. Report in `artifacts/wack/`. |
| `Read-WackReport.ps1 -Path <report.xml>` | Summary of an `appcert` report (overall result, FAILED/WARNING tests). Exit code 0 if PASS. |
| `Optimize-PackageImages.ps1 [-Path <folder>] [-FixBaseSizes] [-WhatIf]` | Shrinks package images that WACK rejects (over 200 KB) by palette quantization, keeping the exact pixel size. With `-FixBaseSizes`, also replaces unscaled base files (`SmallTile.png`, `Square150x150Logo.png`, `WideTile.png`, `LargeTile.png`, `SplashScreen.png`) that do not have the manifest-declared size, using the `scale-100` variant or a resize of the largest variant. See the script header. |

## IL guard

`il-baseline.txt` lists the expected warnings. Current baseline: 2 `IL2104` for the app
(`Microsoft.Windows.SDK.NET`, `WinRT.Runtime`), 0 for the extension. Any new warning fails the publish:
fix the cause rather than extending the baseline.

## Before a Store submission

1. `pwsh tools/release/Publish-Trimmed.ps1`
2. UI campaign on the trimmed exe: `pwsh tools/ui/Run-UiTests.ps1 -ExePath artifacts/publish/App-x64/xRate.App.exe -Repeat 3`
3. `pwsh tools/release/Build-Msix.ps1`, then `Run-Wack.ps1` as administrator and `Read-WackReport.ps1`.

Cleanup after WACK: remove the test certificate from `LocalMachine\TrustedPeople` and run `appcert.exe reset`.
Internal libraries: `lib/` (dotnet, IL warnings, test certificate).
