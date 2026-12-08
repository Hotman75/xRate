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
| `Build-StorePackage.ps1 [-Project App\|Ext\|All]` | Unsigned `.msixbundle` (x64 + ARM64) per product for Partner Center, `StoreUpload` mode. Output: `artifacts/store/<Project>/`. |
| `Build-GitHubRelease.ps1 -Product App\|Ext (-CertificateThumbprint <thumbprint> \| -PfxPath <pfx> -PfxPassword <securestring>) [-SignOnly]`, or `-Product App\|Ext -BuildOnly` | Signed GitHub release assets: `.msixbundle` (x64 + ARM64, `SideloadOnly`, each package and the bundle signed SHA256 with an RFC 3161 timestamp), `xRate-signing.cer`, `Install-xRate.ps1` (with the pinned thumbprints), `SHA256SUMS`. Output: `artifacts/github/<Product>/release/`. Builds first, unsigned, then loads the certificate: it must be pinned in `release-cert-thumbprints.txt`. A PFX is imported into `Cert:\CurrentUser\My` for the signing only, then removed with its key. `-BuildOnly` / `-SignOnly`: one stage only (the workflow runs them in separate jobs). `-NoTimestamp`: offline tests only (also accepts an unpinned certificate). |
| `Test-ReleaseTag.ps1 -Tag app-vX.Y.Z\|ext-vX.Y.Z` | Checks that the tag version equals the manifest Identity Version and the csproj `AppxPackageVersion` (`X.Y.Z.0`). Used by `.github/workflows/release.yml`. |
| `New-ReleaseCertificate.ps1 [-OutDir <folder outside the repo>] [-Years 3]` | Run **once** by the maintainer: self-signed code signing certificate with the manifest Publisher as subject (same publisher as the Store), exportable key. Writes `xRate-signing.pfx` (password prompted) and `.cer` outside the repository, removes the certificate from the user store, and prints its thumbprint (to add to `release-cert-thumbprints.txt`) and how to set the GitHub secrets. |
| `Install-xRate.ps1 [-Bundle <msixbundle>] [-Cer <cer>]` | Shipped as a release asset (Windows PowerShell 5.1 or 7). Only accepts a `.cer` whose thumbprint is pinned in the script (injected at build time from `release-cert-thumbprints.txt`; the repository copy refuses to run), checks the bundle signature against it, imports the certificate into `LocalMachine\TrustedPeople` (elevated step only), then `Add-AppxPackage` for the current user. |

## IL guard

`il-baseline.txt` lists the expected warnings. Current baseline: 2 `IL2104` for the app
(`Microsoft.Windows.SDK.NET`, `WinRT.Runtime`), 0 for the extension. Any new warning fails the publish:
fix the cause rather than extending the baseline.

## Before a Store submission

1. `pwsh tools/release/Publish-Trimmed.ps1`
2. UI campaign on the trimmed exe: `pwsh tools/ui/Run-UiTests.ps1 -ExePath artifacts/publish/App-x64/xRate.App.exe -Repeat 3`
3. `pwsh tools/release/Build-Msix.ps1`, then `Run-Wack.ps1` as administrator and `Read-WackReport.ps1`.

Cleanup after WACK: remove the test certificate from `LocalMachine\TrustedPeople` and run `appcert.exe reset`.
Internal libraries: `lib/` (dotnet, IL warnings, test certificate, bundle, product info, signing, pinned release certificates).

## GitHub release

Same publisher as the Store, hence the same PackageFamilyName: the GitHub package replaces the Store one (same data,
`xrate://` protocol and Command Palette provider), and the Store takes over again with its next higher version.
No `.appinstaller` (it would fight the Store updates).

1. One-time setup: `pwsh tools/release/New-ReleaseCertificate.ps1`, then follow its instructions (protected environment
   `release`, secrets `XRATE_SIGNING_PFX_BASE64` and `XRATE_SIGNING_PFX_PASSWORD`, thumbprint committed to
   `release-cert-thumbprints.txt`).
2. Bump the version in `Package.appxmanifest` and the csproj `AppxPackageVersion` (`X.Y.Z.0`), merge, then push a tag:
   `git tag app-vX.Y.Z` (app) or `git tag ext-vX.Y.Z` (extension), `git push origin <tag>`.
3. `.github/workflows/release.yml` checks the versions and builds the unsigned packages (job `build`, no secret), then
   signs and bundles them on a clean runner (job `sign`, environment `release`, no build), attests the provenance and
   creates a **draft** release. Review it, then publish it.
