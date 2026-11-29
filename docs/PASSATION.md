# Passation — xRate

_Mise à jour : 2026-11-29_

## Où on en est
Gros lot terminé, **non commité** (en attente de l'accord d'Othman) : sécurité, bugs, .NET 10, tests, CI, design Fluent et « dernière synchro ».
- Build `xRate.slnx` x64 : 0 erreur. Tests : 147/147 (`dotnet test --project src/xRate.Core.Tests/xRate.Core.Tests.csproj -p:Platform=x64`).
- App lancée et vérifiée en vrai (sombre + clair simulé). Extension Command Palette **non testée en vrai**.
- Deux revues `reviewer` passées, remarques corrigées. Gemini indisponible (quota épuisé jusqu'au ~03/12).

## Environnement (PC)
- SDK .NET 10.0.404 + SDK Windows 10.0.26100 (système). `csharp-ls` 0.28.0 (0.29 ne s'installe pas). WinApp CLI 0.8.
- Plugins projet : `winui`, `claude-security`, `csharp-lsp`.
- Build local sans signature : `-p:AppxPackageSigningEnabled=false` (certificat Store absent du PC).
- Les demandes UAC lancées par Claude ne s'affichent pas : toute installation admin doit être lancée par Othman.
- À supprimer à la main : `%LOCALAPPDATA%\Microsoft\dotnet` (SDK provisoire), « Installer SDK xRate.cmd » sur le Bureau, `%TEMP%\xrate_edit`, `%TEMP%\xrate_shots`.

## Décisions prises
- Interface en anglais (pas de traduction pour l'instant). Libellé « Rates from 27/11 » (pas « BCE » : source Frankfurter non confirmée).
- ComboBox de devises conservées (le passage à DropDownButton + recherche est une option future).
- Nombres toujours au format invariant (le format selon la culture exige d'abord un parseur culture-aware).
- Cache : UTC en mémoire, écrit en heure locale avec décalage (compat anciennes versions), `RatesDate` ajouté.
- Plugin design : `winui` de Microsoft.

## Prochaine étape
1. Othman : tester l'extension dans la Command Palette et l'app (1 IRR → EUR, `10/0`, ↻ / F5, thème clair Windows), puis valider le commit.
2. Vérifier une build **Release publiée** (trim) : « Set as default » doit enregistrer (bug préexistant corrigé via génération de source JSON).
3. Voir le premier passage de la CI GitHub après push.
4. Options : format des nombres selon la culture, DropDownButton avec recherche, historique 30 j, devises favorites, traduction FR.

## À relire en premier
- `docs/TASKS.md`
- `src/xRate.Core/Services/CurrencyService.cs` (cache, synchro, ForceRefreshAsync)
- `src/xRate.App/MainWindow.xaml(.cs)`, `src/xRate.App/Helpers/SyncStatusPresenter.cs`
- `src/xRateExt/Pages/xRateExtPage.cs`
