# Healthy.DesignSystem – charte graphique « Vitalité »

Source unique de la charte graphique de toutes les applications Healthy : backoffice web (`Healthy.Web/projects/backoffice`, ex-Dashboard), web grand public, applications mobiles .NET MAUI professionnelles et grand public. La vitrine navigable (principes, couleurs, typographie, composants avec aperçus, règles par plateforme) est le Design System « Healthy · Charte Vitalité » ; **en cas d'écart, ce dossier fait foi**. Décision et alternatives : [ADR 0003](../docs/adr/0003-charte-graphique-et-jetons-de-design.md).

## Contenu

| Dossier | Rôle |
| --- | --- |
| `tokens/primitives/` | Palette (8 rampes de 50 à 950), typographie, espacements, rayons, élévations, mouvement, palette de graphiques |
| `tokens/semantic/` | Rôles de couleur (`color.primary.default`, `color.text.primary`…) en thème clair (`light.json`) et sombre (`dark.json`) : mêmes clés, références différentes |
| `tokens/density/` | Densité `comfortable` (grand public, par défaut) et `compact` (backoffice, apps pro) |
| `build.mjs` | Génération des sorties avec Style Dictionary 5 et vérification des contrastes WCAG |
| `dist/` | Sorties générées et versionnées : **ne pas modifier à la main** |
| `fonts/` | Lexend et Atkinson Hyperlegible Next (SIL OFL 1.1) : `web/` en woff2 (sous-ensembles latin et latin-ext), `maui/` en TTF statiques |
| `assets/logos/` | Logo **Seneya**, piste « Rosée » : symbole, logo horizontal, logotype seul (couleur, inverse, monochrome) et icône d'application, dont les deux calques de l'icône MAUI (voir « Logo » ci-dessous) |

Les jetons suivent le format **DTCG** (W3C Design Tokens Community Group : `$value`, `$type`, références `{palette.forest.700}`). Les applications n'emploient que les **rôles** (`color.*`), jamais la palette directement : un changement de thème ou de nuance se fait en un seul endroit.

## Logo

La marque s'appelle **Seneya**, qui signifie « pureté ». Le symbole « Rosée » associe une feuille forêt, la vitalité de la charte, à une goutte de rosée terre cuite, la pureté. Le mot « seneya » est composé en Lexend SemiBold vectorisé : le logo n'a besoin d'aucune police.

| Fichier | Usage |
|---|---|
| `seneya-logo.svg` · `-inverse` · `-mono` | Logo horizontal (symbole + mot) : en-têtes web, écrans de connexion, documents |
| `seneya-symbole.svg` · `-inverse` · `-mono` | Symbole seul : avatar, filigrane, espaces carrés |
| `seneya-logotype.svg` · `-inverse` · `-mono` | Mot seul, quand le symbole est déjà présent à l'écran |
| `seneya-icone-app.svg` | Icône complète (fond arrondi) : favicon, PWA, stores |
| `seneya-icone-app-fond.svg` + `seneya-icone-app-premier-plan.svg` | Icône .NET MAUI : fond plein et premier plan dans la zone sûre des icônes adaptatives Android (66 %) |

Règles d'usage :

- **Versions** : couleur sur fond clair, `-inverse` sur fond forêt ou sombre, `-mono` pour l'impression une couleur, le tampon ou la gravure. En monochrome, la nervure de la feuille est évidée, pas peinte en blanc.
- **Zone de protection** : un espace libre au moins égal à la hauteur de la goutte autour du logo.
- **Tailles minimales** : 24 px de haut pour le logo horizontal, 16 px pour le symbole ou l'icône.
- **À ne pas faire** : changer les couleurs, séparer la goutte de la feuille, recomposer le mot dans une autre police, ajouter une ombre ou un contour.

Icône d'une application MAUI (fichiers renommés en minuscules sans tiret, comme MAUI l'exige) :

```xml
<MauiIcon Include="Resources\AppIcon\appicon.svg"
          ForegroundFile="Resources\AppIcon\appiconfg.svg"
          Color="#1E5C3A" />
```

avec `appicon.svg` = `seneya-icone-app-fond.svg` et `appiconfg.svg` = `seneya-icone-app-premier-plan.svg`.

## Composants de référence

La vitrine décrit 14 composants, chacun avec un aperçu, ses règles d'usage et son équivalent Angular Material ou .NET MAUI :
- **socle** : Button, TextField, StatusBadge, Alert, AppointmentCard, DataTable, BottomNav, Sidebar, KpiTile ;
- **parcours du [cahier des besoins](../docs/besoins/analyse-ecarts-et-hypotheses.md)** : SlotPicker (créneaux), AgendaDay (agenda du praticien, statuts AGE-014), PractitionerCard (annuaire : profil vérifié, CMU, avis encadrés et mention « Sponsorisé », hypothèse H4), TeleconsultationCall, SmsMessage.

Règle propre aux SMS : 160 caractères au plus, **sans accents** (alphabet GSM-7, sinon le message est découpé en 70 caractères), et jamais de donnée médicale.

## Commandes

```powershell
cd Healthy.DesignSystem
npm ci
npm run build   # régénère dist/
npm run check   # régénère dist/ et échoue si un contraste passe sous son seuil (58 paires, clair et sombre)
```

`dist/contrastes.md` liste chaque paire vérifiée et son ratio. Les seuils sont : 7:1 pour le texte courant (AAA, usage en extérieur), 4,5:1 pour le texte d'appui et de statut, 3:1 pour les contours de contrôles et le focus.

## Sorties

| Fichier | Pour | Contenu |
| --- | --- | --- |
| `dist/css/healthy-tokens.css` | Web | Variables `--hy-*` ; thème sombre par `data-theme="dark"` ou selon le système ; densité compacte par `data-density="compact"` ; mouvement coupé si `prefers-reduced-motion` |
| `dist/css/healthy-fonts.css`, `dist/scss/_fonts.scss` | Web | `@font-face` auto-hébergés (aucun CDN) |
| `dist/scss/_material.scss` | Angular Material 3 | Mixin `theme($density)` : `mat.theme` puis variables `--mat-sys-*` redirigées vers les rôles `--hy-color-*` |
| `dist/scss/_tokens.scss` | SCSS | Variables statiques `$hy-*` (thème clair) |
| `dist/maui/HealthyColors.xaml` | .NET MAUI | Palette (`HyForest700`) et rôles par thème (`HyPrimaryDefaultLight` / `…Dark`) |
| `dist/maui/HealthyBrand.props` | MSBuild (.NET MAUI) | Propriété `HyBrandPrimary` (valeur de `color.primary.default`, thème clair), importée par `Healthy.Mobile/build/Maui.props` : `Color="$(HyBrandPrimary)"` sur `MauiIcon` et `MauiSplashScreen` (un attribut de projet ne peut pas lire une ressource XAML) |
| `dist/maui/HealthyTokens.xaml` | .NET MAUI | Espacements, rayons, tailles de police, densités, alias de polices |
| `dist/maui/HealthyStyles.xaml` | .NET MAUI | Styles implicites (page, `Label`, `Button`, `Entry`) et nommés (`HyH1`…`HyCaption`, `HySecondaryButton`, `HyDangerButton`, `HyCard`), avec `AppThemeBinding` |
| `dist/json/` | Outils | Jetons résolus à plat |

## Intégration dans Angular

1. `angular.json` : ajouter `../Healthy.DesignSystem/dist/css/healthy-tokens.css` aux `styles`, et publier les polices et les logos en `assets`. La CLI refuse une entrée hors de l'espace de travail `Healthy.Web` : le script `Healthy.Web/scripts/copy-design-system.mjs`, lancé par `postinstall` (donc par `npm ci`) et avant `build`, `start` et `test`, copie `fonts/web` et `assets/logos` dans `Healthy.Web/.design-system/`, que les `assets` lisent. L'image Docker du back-office (contexte : racine du dépôt) copie `Healthy.DesignSystem/` avant `npm ci`.
2. `styles.scss` : remplacer le bloc `mat.theme(...)` par

   ```scss
   @use '../../../../Healthy.DesignSystem/dist/scss/fonts' with ($font-path: '/fonts');   // chemins relatifs à projects/<application>/src/
   @use '../../../../Healthy.DesignSystem/dist/scss/material' as hy;
   @include hy.theme($density: -1); // backoffice ; 0 pour le grand public
   ```

3. Backoffice et portail professionnel : `<html data-density="compact">`. Les anciennes variables `--hd-*` du Dashboard sont supprimées, sans étape d'alias : les feuilles de style utilisent directement les `--hy-*`.
4. Icônes : passer de `@material-symbols/font-400/outlined.css` à `rounded.css` (même paquet) et de `material-symbols-outlined` à `material-symbols-rounded` dans `MAT_ICON_DEFAULT_OPTIONS`.
5. Champs obligatoires : `hy.theme` colore en rouge de danger (`--hy-color-danger-text`) l'astérisque que Material ajoute à un champ portant `Validators.required` (ou `[required]` pour une obligation conditionnelle). Un contrôle hors Material (champ fichier, liste de pièces) porte `<span class="hy-required-marker" aria-hidden="true">*</span>` après son libellé, `aria-required="true"` et le suffixe traduit `ui.requiredSuffix` dans son `aria-label`.
6. Notifications : `hy.theme` porte aussi les couleurs des notifications flottantes de `NotificationService` (`Healthy.Web/projects/shared/ui`), par les classes de panneau `hd-snack--success`, `--info`, `--warn` et `--error` ; le back-office et le portail professionnel en héritent.

La compilation du thème a été vérifiée avec `sass` et `@angular/material` 22.3 (hors dépôt) ; l'intégration réelle est faite dans le back-office (`Healthy.Web`, itération 10) : la CLI refusant une entrée `assets` hors de l'espace de travail, `Healthy.Web/scripts/copy-design-system.mjs` copie `fonts/web` et `assets/logos` dans `Healthy.Web/.design-system/` (`postinstall`, `build`, `start`, `test`) ; les feuilles de style `dist/css` et `dist/scss` sont lues en place (`stylePreprocessorOptions.includePaths` : `node_modules`).

## Intégration dans .NET MAUI

1. Lier (ou copier, pour une application hors de ce dépôt) `fonts/maui/*.ttf` et `dist/maui/*.xaml`. Dans ce dépôt, `Healthy.Mobile/src/Healthy.Mobile.UI` les **lie** par des éléments `MauiFont` et `MauiXaml` avec `Link`, sans copie.
2. `MauiProgram.cs` :

   ```csharp
   builder.ConfigureFonts(fonts =>
   {
       fonts.AddFont("Lexend-Regular.ttf", "LexendRegular");
       fonts.AddFont("Lexend-Medium.ttf", "LexendMedium");
       fonts.AddFont("Lexend-SemiBold.ttf", "LexendSemiBold");
       fonts.AddFont("Lexend-Bold.ttf", "LexendBold");
       fonts.AddFont("AtkinsonHyperlegibleNext-Regular.ttf", "AtkinsonRegular");
       fonts.AddFont("AtkinsonHyperlegibleNext-Medium.ttf", "AtkinsonMedium");
       fonts.AddFont("AtkinsonHyperlegibleNext-Bold.ttf", "AtkinsonBold");
   });
   ```

3. `App.xaml` : fusionner `HealthyColors.xaml`, `HealthyTokens.xaml`, puis `HealthyStyles.xaml`, dans cet ordre (les styles référencent les deux premiers), **directement dans les ressources de l'application** : une fusion dans un dictionnaire intermédiaire n'est pas résolue par MAUI au lancement (`StaticResource not found`, constaté à l'itération 10 ; voir `HealthyApplication.xaml`).
4. Icônes : la police **Material Symbols Rounded** (TTF, licence Apache-2.0) est fournie dans `fonts/maui/MaterialSymbolsRounded.ttf` (le paquet npm ne fournit que du woff2), sous la forme d'une **instance statique** (environ 1,8 Mo) de la police variable officielle (15,2 Mo), aux réglages par défaut de la charte : `FILL` 0, `wght` 400, `GRAD` 0, `opsz` 24. Pour la régénérer : `python -m venv <dossier>`, `pip install -r scripts/requirements.txt` (fonttools épinglé), puis `python -I scripts/material-symbols-instance.py <police-variable-source.ttf> <sortie.ttf>` (le script vérifie la somme SHA-256 de la source). Elle est livrée avec sa licence `fonts/maui/LICENSE-MaterialSymbols.txt` ; la source, le commit et la somme SHA-256 sont consignés dans la note de réalisation de l'itération 10 (Task 3). Elle s'enregistre comme les autres, par exemple `fonts.AddFont("MaterialSymbolsRounded.ttf", "MaterialSymbolsRounded")` (c'est l'alias des `FontFamily` du dépôt) ; les projets MAUI la lient depuis ce dossier (D8 de l'itération 10).

Les XAML générés sont validés comme XML **et compilés** dans les applications MAUI du dépôt (`Healthy.Mobile`, itération 10, Android) sans modification ; les polices (dont `MaterialSymbolsRounded`) sont embarquées dans l'APK.

## Limites connues

- Les TTF MAUI ne contiennent que le sous-ensemble latin (français, anglais, €) ; ni Lexend ni Atkinson ne couvrent ɛ et ɔ (langues ivoiriennes) : le système bascule alors sur la police de l'appareil.
- Le logo Seneya (piste « Rosée », retenue le 02/12/2026) doit encore être affiné par un graphiste, et le nom comme le logo doivent être vérifiés auprès de l'OAPI avant toute communication externe.
- Le code, les fichiers générés (`HealthyColors.xaml`, préfixe `--hy-*`) et les projets gardent le nom de code `Healthy` : seule la marque visible des utilisateurs s'appelle Seneya.
- `dist/` est versionné pour que les équipes MAUI n'aient pas besoin de Node ; toute modification de `tokens/` doit être suivie de `npm run check` et du commit de `dist/` (contrôle CI : job `design-system` de `.github/workflows/ci.yml`, voir l'ADR).
