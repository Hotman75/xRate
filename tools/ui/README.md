# Tests d'interface (tools/ui)

Campagne PowerShell UI Automation de l'app xRate, rejouable, **toujours en mode démo** (instance distincte, préférences en mémoire, taux figés). Plan : `docs/v2/PHASE10.md` §2 10.1 et §12.

Le moteur charge `tools/store/lib` (lancement démo, UIA, captures, verbes hérités) **sans le modifier**.

## Lancer

```powershell
pwsh tools/ui/Run-UiTests.ps1                                   # tous les scénarios, exe Debug x64
pwsh tools/ui/Run-UiTests.ps1 -Scenarios 00-smoke -Repeat 3     # un scénario, 3 passes
pwsh tools/ui/Run-UiTests.ps1 -ExePath <dossier publié>\xRate.App.exe -OutDir artifacts/ui/trim
```

| Paramètre | Rôle |
|---|---|
| `-Scenarios` | ids, préfixes (`01` → `01-input`) ou chemins de `.psd1`, séparés par des virgules ; absent = tous |
| `-ExePath` | exe à tester ; défaut : dernier `xRate.App.exe` sous `src/xRate.App/bin/x64/Debug` (build lancé s'il manque) |
| `-SkipBuild` | échoue au lieu de lancer le build si l'exe Debug manque |
| `-OutDir` | défaut `artifacts/ui/<aaaaMMjj-HHmmss>/` (ignoré par git) |
| `-Repeat` | nombre de passes complètes (stabilité : 3) |

Sorties : `report.md`, `report.json`, `shots/*.png` (une capture à chaque KO, plus les étapes `shot`). Code de sortie **1 dès un KO**.

Règles de sûreté : l'app est arrêtée **par PID** uniquement, une instance réelle n'est jamais touchée ; `--demo` est ajouté d'office s'il manque ; la campagne finit par `Reset-DemoLanguage` ; le presse-papiers est sauvegardé avant chaque scénario et restauré s'il a changé ; le curseur est remis à sa place. Ne pas utiliser le PC pendant la campagne (souris, clavier, premier plan).

## Statuts

- **OK** : toutes les étapes jouées (les étapes IGNORÉES n'empêchent pas OK).
- **KO** : une étape échoue (ou le lancement) ; le scénario s'arrête à cette étape, capture `shots/pN-<id>-NN-KO-etapeK.png`.
- **IGNORÉ** : précondition non remplie (scénario ou étape), avec motif. Ex. `hotkey` en démo.

## Format d'un scénario

Un fichier `scenarios/NN-nom.psd1` par scénario :

```powershell
@{
  Id       = '01-input'
  Title    = 'Saisie'
  Args     = @('--lang=en-US', '--theme=light')      # options de démo (docs/v2/PHASE9.md §12.1), --demo implicite
  Requires = @('Interactive')                         # Interactive, Clipboard, NotDemo, @{ MinScreen = '1920x1080' }, @{ Blocked = 'motif' } (bug connu : IGNORÉ)
  Steps    = @( @{ Do = '...'; ... } )
}
```

### Cible d'une étape

`Id` (AutomationId), `Within` (AutomationId d'un ancêtre, pour les ids répétés comme `AmountText` dans `FavoriteRow_USD`), `Raw = $true` (vue Raw : éléments `AccessibilityView="Raw"`, ex. `Sparkline`), `Prop` (propriété lue : `Name` par défaut, `HelpText`, `Value`, `Toggle`, `Selected`, `Enabled`, `Offscreen`, `ItemStatus`), ou `Clipboard = $true` (texte du presse-papiers). `Timeout` (s, défaut 5) : les assertions sondent jusqu'au succès ou au délai.

### Verbes hérités (tools/store, `Invoke-SceneStep`)

`invoke`, `select`, `toggle` (`State`), `value` (`Value`, jetons `{nom}`), `range`, `scroll` (`Percent`), `scrollto` (`Target`), `pick` (`Within`, `Name`), `focus`, `wait` (`Ms`). Ils ne prennent ni `Within` ni `Raw`.

### Nouveaux verbes

| Verbe | Paramètres | Vérifie / fait |
|---|---|---|
| `assert-text` | cible + `Equals` / `NotEquals` / `Contains` / `Regex` (au moins un), `Save` | texte lu conforme ; `Save = 'x'` mémorise la valeur pour `{x}` |
| `assert-exists` | cible | élément présent |
| `assert-absent` | cible | élément absent (attend qu'il disparaisse) |
| `assert-toggle` | cible + `State` (`On`, `Off`) | état du TogglePattern |
| `assert-inside` | cible + `Margin` (DIP) | rectangle entièrement dans le cadre visible de la fenêtre |
| `assert-ratio` | `Num`, `Den`, `Expected`, `Tolerance` (relative, défaut 0,005) | `Num / Den ≈ Expected`. `Num`/`Den` : cible (table) ou texte à jetons (`'{usd1250}'`) ; `Expected` : nombre ou paire `@('{a}', '{b}')`. Nombres lus quel que soit le format régional (`1 371,12`, `1,371.12`, `¥205,312`) |
| `assert-disjoint` | `A`, `B` (cibles : table `@{ Id; Within; Raw }`), `Gap` (px, défaut 0) | les deux rectangles ne se chevauchent pas |
| `assert-luminance` | `Mode` (`Light` > 0,6, `Dark` < 0,4, `System` = thème des applications Windows), `X`, `Y` (fractions du cadre de la fenêtre, défaut 0,02 / 0,5 = marge gauche) | luminance du fond lue à l'écran (fenêtre au premier plan) |
| `hover` | cible + `X`, `Y` (fractions du rectangle, défaut 0,5) | fenêtre TOPMOST au premier plan, curseur posé avec un vrai mouvement |
| `drag` | cible + `FromX`, `FromY`, `ToX`, `ToY` (fractions du rectangle, défaut 0,5) | appui gauche en From, déplacement progressif (12 étapes de 15 ms) jusqu'à To, relâchement (toujours relâché, même en erreur) |
| `wheel` | cible + `Clicks` (entier, positif = vers l'avant, 1 cran = 120), `Modifier` (`'ctrl'`, facultatif), `X`, `Y` (fractions, défaut 0,5) | molette au-dessus de l'élément ; avec `ctrl`, VK_CONTROL enfoncé pendant la molette puis relâché (même en erreur) |
| `click` | cible + `X`, `Y` (fractions, défaut 0,5 = centre) | clic gauche simple (appui 40 ms) ; sert à tester le focus au pointeur (curseur en fin de texte) |
| `doubleclick` | cible + `X`, `Y` (fractions, défaut 0,5 = centre) | double-clic gauche (intervalle 100 ms, sous le délai système) |
| `resize` | `Width`, `Height` (DIP) | redimensionne, attend la stabilité ; jetons `{width}` `{height}` = taille obtenue |
| `hotkey` | `Combo` (`Ctrl+Alt+X`) | **IGNORÉ en démo** (raccourci jamais enregistré) |
| `keys` | `Keys` (syntaxe SendKeys), cible facultative (focus), `Ms` | frappe clavier, fenêtre au premier plan |
| `shot` | `Name`, `Popups` | capture dans `shots/` |

Toute étape accepte `Requires` (précondition propre, sinon IGNORÉ) et `Note` (libellé du rapport).

## Fichiers

- `Run-UiTests.ps1` : sélection, exe, boucle passes × scénarios, presse-papiers, rapport, code de sortie.
- `lib/Read.ps1` : recherche (`Within`, vue Raw), propriétés, nombres localisés, presse-papiers.
- `lib/Assert.ps1` : assertions à attente active.
- `lib/Window.ps1` : premier plan, TOPMOST, taille en DIP, cadre visible.
- `lib/Mouse.ps1` : survol, glisser (`drag`), molette (`wheel`), double-clic (`doubleclick`) via SendInput ; clic simple (`click`).
- `lib/Hotkey.ps1` : raccourci global (et motif d'IGNORÉ en démo).
- `lib/Layout.ps1` : chevauchement de deux éléments, luminance d'un point du fond.
- `lib/TestSteps.ps1` : répartition des verbes, préconditions, captures.
- `lib/Report.ps1` : statuts, `report.md`, `report.json`.
- `scenarios/00-smoke.psd1` : témoin du moteur.
- `scenarios/03-chart.psd1` (plages dont 3M et Max, 360 px), `03b-chart-zoom.psd1` (glisser, double-clic, Ctrl+molette, 0, Échap), `03c-chart-compare.psd1` (`--compare`, puces `CompareChip_{CODE}`, plafond de 4 courbes), `02c-temporary.psd1` (devises temporaires : cible tapee, sélecteur, étoile, croix). `04-visibility.psd1` vérifie aussi `StartWithWindowsToggle` absent en démo.

## Pièges connus

- `drag`, `wheel`, `click`, `doubleclick` utilisent la souris réelle (SendInput) : fenêtre au premier plan, PC inutilisable pendant l'étape. Exemples : `@{ Do = 'drag'; Id = 'ChartCard'; Raw = $true; FromX = 0.3; FromY = 0.5; ToX = 0.7; ToY = 0.5 }`, `@{ Do = 'wheel'; Id = 'ChartCard'; Clicks = 3; Modifier = 'ctrl' }`.
- Survol et clavier exigent la fenêtre active : `hover` et `keys` la mettent au premier plan (TOPMOST pour `hover`).
- `ChartCard.HelpText` porte une valeur avant tout survol (dernier point) : vérifier qu'elle **change** (`NotEquals = '{avant}'`).
- Les ids des lignes de favorites sont répétés (`AmountText`) : toujours préciser `Within`.
- Une fenêtre trop petite laisse des éléments hors écran (sans rectangle) : `scrollto` avant `assert-inside` ou `hover`.
- Un élément `Visibility="Collapsed"` n'existe pas pour UIA (`assert-absent` réussit).
- `FavoritesEmptyState`, `CustomRangeEditor` (StackPanel sans peer UIA) ne sont pas exposés : tester l'absence de la liste, ou `CustomRangeFrom/To/Apply`.
- `-Scenarios 02` ne retient que `02-favorites` ; `02b-favorites-cap` se désigne en entier.
- Premier lancement d'un exe fraichement publie (`artifacts/publish/App-x64`) : la fenetre peut ne pas apparaitre en 40 s (2 KO « Fenetre principale non apparue » sur 00-smoke et 01-input, aucun plantage dans l'observateur d'evenements, passe suivante verte). Relancer la campagne avant de conclure a un plantage ; un vrai plantage trime se reproduit a chaque lancement.
- `--compare` : trois series (USD selectionnee + GBP, JPY) ; ChartLow, ChartCard et les statistiques n existent pas tant que `ComparisonChart` est affiche.
