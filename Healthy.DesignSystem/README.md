# Healthy.DesignSystem – charte graphique « Vitalité »

Source unique de la charte graphique de toutes les applications Healthy : backoffice web (`Healthy.Dashboard`), web grand public, applications mobiles .NET MAUI professionnelles et grand public. La vitrine navigable (principes, couleurs, typographie, composants avec aperçus, règles par plateforme) est le Design System « Healthy · Charte Vitalité » ; **en cas d'écart, ce dossier fait foi**. Décision et alternatives : [ADR 0003](../docs/adr/0003-charte-graphique-et-jetons-de-design.md).

## Contenu

| Dossier | Rôle |
| --- | --- |
| `tokens/primitives/` | Palette (8 rampes de 50 à 950), typographie, espacements, rayons, élévations, mouvement, palette de graphiques |
| `tokens/semantic/` | Rôles de couleur (`color.primary.default`, `color.text.primary`…) en thème clair (`light.json`) et sombre (`dark.json`) : mêmes clés, références différentes |
| `tokens/density/` | Densité `comfortable` (grand public, par défaut) et `compact` (backoffice, apps pro) |
| `build.mjs` | Génération des sorties avec Style Dictionary 5 et vérification des contrastes WCAG |
| `dist/` | Sorties générées et versionnées : **ne pas modifier à la main** |
| `fonts/` | Lexend et Atkinson Hyperlegible Next (SIL OFL 1.1) : `web/` en woff2 (sous-ensembles latin et latin-ext), `maui/` en TTF statiques |
| `assets/logos/` | Logotype provisoire « healthy. » (SVG vectorisé), version inversée, icône d'application |

Les jetons suivent le format **DTCG** (W3C Design Tokens Community Group : `$value`, `$type`, références `{palette.forest.700}`). Les applications n'emploient que les **rôles** (`color.*`), jamais la palette directement : un changement de thème ou de nuance se fait en un seul endroit.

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
| `dist/maui/HealthyTokens.xaml` | .NET MAUI | Espacements, rayons, tailles de police, densités, alias de polices |
| `dist/maui/HealthyStyles.xaml` | .NET MAUI | Styles implicites (page, `Label`, `Button`, `Entry`) et nommés (`HyH1`…`HyCaption`, `HySecondaryButton`, `HyDangerButton`, `HyCard`), avec `AppThemeBinding` |
| `dist/json/` | Outils | Jetons résolus à plat |

## Intégration dans Angular

1. `angular.json` : ajouter `../Healthy.DesignSystem/dist/css/healthy-tokens.css` aux `styles`, et copier `../Healthy.DesignSystem/fonts/web` vers `fonts/` dans les `assets` (cibles `build` et `test`). Si la CLI refuse une entrée hors de l'espace de travail du Dashboard, copier les polices par un script `prebuild` ; l'image Docker du Dashboard (contexte : racine du dépôt) doit aussi copier `Healthy.DesignSystem/` avant `ng build`.
2. `styles.scss` : remplacer le bloc `mat.theme(...)` par

   ```scss
   @use '../../Healthy.DesignSystem/dist/scss/fonts' with ($font-path: '/fonts');
   @use '../../Healthy.DesignSystem/dist/scss/material' as hy;
   @include hy.theme($density: -1); // backoffice ; 0 pour le grand public
   ```

3. Backoffice : `<html data-density="compact">`. Les variables `--hd-*` du Dashboard deviennent des alias des `--hy-*`, puis disparaissent.
4. Icônes : passer de `@material-symbols/font-400/outlined.css` à `rounded.css` (même paquet) et de `material-symbols-outlined` à `material-symbols-rounded` dans `MAT_ICON_DEFAULT_OPTIONS`.

La compilation du thème a été vérifiée avec `sass` et `@angular/material` 22.3 (hors dépôt) ; l'intégration réelle dans le Dashboard reste à faire (voir l'ADR, « Suite »).

## Intégration dans .NET MAUI

1. Copier `fonts/maui/*.ttf` dans `Resources/Fonts/` et `dist/maui/*.xaml` dans `Resources/Styles/`.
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

3. `App.xaml` : fusionner `HealthyColors.xaml`, `HealthyTokens.xaml`, puis `HealthyStyles.xaml`, dans cet ordre (les styles référencent les deux premiers).
4. Icônes : ajouter la police Material Symbols Rounded en TTF (le paquet npm ne fournit que du woff2) ; à décider à la création du premier projet MAUI.

Les XAML générés sont validés comme XML ; ils n'ont pas encore été compilés dans un projet MAUI (aucun n'existe dans le dépôt).

## Limites connues

- Les TTF MAUI ne contiennent que le sous-ensemble latin (français, anglais, €) ; ni Lexend ni Atkinson ne couvrent ɛ et ɔ (langues ivoiriennes) : le système bascule alors sur la police de l'appareil.
- Le logotype est une proposition construite avec la typographie de la charte, à faire valider avant toute communication externe.
- `dist/` est versionné pour que les équipes MAUI n'aient pas besoin de Node ; toute modification de `tokens/` doit être suivie de `npm run check` et du commit de `dist/` (contrôle CI à ajouter, voir l'ADR).
