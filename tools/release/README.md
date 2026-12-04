# tools/release — publication, MSIX de test, WACK

Scripts PowerShell 7 (`pwsh`), lancés depuis la racine du dépôt. Configuration Release uniquement.

| Script | Rôle |
|---|---|
| `Publish-Trimmed.ps1 [-Project App\|Ext\|All] [-Platform x64\|ARM64\|All] [-OutDir <dossier>] [-SkipOutputCheck]` | Publication trimée **à froid** (`dotnet clean` puis `publish` : ILLink est incrémental et n'affiche plus ses avertissements au second passage), comparaison des `IL####` à `il-baseline.txt`, puis `Test-PublishOutput.ps1`. Sortie par défaut : `artifacts/publish/<Projet>-<Plateforme>`. Code 0 = OK. |
| `Test-PublishOutput.ps1 -Path <dossier> -Project App\|Ext -Platform x64\|ARM64` | Contrôle d'un dossier publié : architecture PE, fichiers requis, `.winmd`, 7 langues dans `resources.pri`, pas de `.pdb` ni de binaire Debug parasite. |
| `Build-Msix.ps1 [-Project App\|Ext\|All] [-Platform x64\|ARM64]` | MSIX Release signés avec un certificat de test auto-signé (sujet = Publisher des manifestes, nom convivial `xRate test (WACK)`), sans élévation. Sorties : `artifacts/msix/<Projet>-<Plateforme>/`, certificat `artifacts/wack/xRate-test.cer`. |
| `Run-Wack.ps1 -Package <msix> [-Cer <cer>]` | Windows App Certification Kit. **Terminal administrateur** (à lancer par Othman). Importe le certificat de test dans `LocalMachine\TrustedPeople`, puis `appcert.exe test`. Rapport dans `artifacts/wack/`. |
| `Read-WackReport.ps1 -Path <rapport.xml>` | Résumé d'un rapport `appcert` (résultat global, tests FAILED/WARNING). Code 0 si PASS. |

## Garde-fou IL

`il-baseline.txt` liste les avertissements attendus. Référence actuelle : 2 `IL2104` pour l'app
(`Microsoft.Windows.SDK.NET`, `WinRT.Runtime`), 0 pour l'extension. Tout nouvel avertissement fait échouer
la publication : corriger la cause plutôt que d'étendre la référence.

## Avant une soumission Store

1. `pwsh tools/release/Publish-Trimmed.ps1`
2. Campagne UI sur l'exe trimé : `pwsh tools/ui/Run-UiTests.ps1 -ExePath artifacts/publish/App-x64/xRate.App.exe -Repeat 3`
3. `pwsh tools/release/Build-Msix.ps1`, puis `Run-Wack.ps1` en administrateur et `Read-WackReport.ps1`.

Remise en état après WACK : `docs/v2/qualite/WACK.md`. Bibliothèques internes : `lib/` (dotnet, avertissements IL, certificat de test).
