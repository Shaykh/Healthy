# Iteration 10 - Fin d'itération (taches 1 a 11) - Revue 1

**Base** : `f228580` (commit du plan, exclu) ; périmètre : `git diff f228580..9abb0cb`, soit les 4 commits `79ea163` (Tasks 1 à 4), `3832280` (Tasks 5 et 6), `ecf128b` (Tasks 7 et 8), `9abb0cb` (Tasks 9 à 11) ; arbre de travail propre, aucun fichier non suivi · **Relecteur** : sous-agent relecteur · **Verdict** : Corrections requises (1 Majeur, aucun Bloquant)

> Revue réalisée le 04/12/2026 sur la branche `iteration/10_socle_front_mobile`. C'est la revue unique de fin d'itération.
>
> - **Références** : plan `planning/iteration-10-socle-front-et-mobile.md` (D1 à D14, Tasks 1 à 11, critères d'acceptation 1 à 8) ; note `docs/realisation/implementation-notes/iteration-10.md` ; cahier `docs/realisation/recette/iteration-10.md` ; `CLAUDE.md` ; guide de conception (parties B, C et D.2) ; DAT § 13 et 15 ; `docs/api-reference/openapi.yaml` ; `Healthy.DesignSystem/README.md` ; ADR 0003 ; `docs/FRONTEND_ARCHITECTURE.md` ; `docs/CHAINE_CI_CD.md`.
> - **Décisions de l'utilisateur, non remises en cause** : D5 et D6 (code généré versionné), D11 (taille d'APK en avertissement), D12 (job iOS manuel et hebdomadaire), police Material Symbols Rounded en instance statique, langue par défaut française des applications web, barre latérale claire du back-office en mode sombre (acceptée provisoirement). Leur application est vérifiée (voir « Points vérifiés sans remarque »).
> - **Hors défaut** : les cas manuels de la campagne (CT-10-001 volet pile, 002, 005 volet navigateur, 006 volet back-office, 010 sur appareil, 011, 012) et le constat de la CI de la PR (Task 11, Step 4) relèvent de l'utilisateur ; ils ne sont pas comptés comme des défauts.
> - **Numérotation** : `REV-10-001` et suivants. Gravités : Bloquant, Majeur, Mineur, Remarque (sans correction de code exigée).

## Synthese

**Socle livré et conforme dans l'ensemble.** Les onze tâches sont réalisées. La note consigne les écarts : `tsconfig` par application, copie de la charte par `postinstall`, jetons `AUTH_POLICY_ROLES` et `GATEWAY_CONFIG`, `shared` testé avec la cible de construction du back-office, fusion des dictionnaires MAUI au niveau de l'application au lieu d'un `HealthyResources.xaml`, JDK 21 de l'image au lieu de `setup-java`, workflow `mobile-ios.yml` séparé.

Points sensibles contrôlés dans le code et rejoués :

- **Déplacement** : les fichiers de `src/` du Dashboard sont des renommages à 100 % dans `79ea163`. `git grep "Healthy.Dashboard"` ne renvoie plus que l'historique et un commentaire de `ci.yml`.
- **Aucun test supprimé** : les 233 libellés `it(...)` de `Healthy.Dashboard` sur `f228580` sont tous présents dans `Healthy.Web/projects`, à deux exceptions près, toutes deux justifiées dans la note (Task 5, écart 7 ; « Correction : langue par défaut française ») :
  - `Given_Language_When_GetTranslation_Then_GetsJsonFileOfThatLanguage` devient `…GetsAppFileAndSharedFileOfThatLanguage` (le chargeur lit deux fichiers) ;
  - `Given_OnlyFrenchFailsToLoad_…EnglishFallbackLabelShown` devient `Given_OnlyEnglishFailsToLoad_…FrenchFallbackLabelShown` (langue de repli inversée).
- **Clients générés** : `npm run generate:api` et `generate-api.sh` (Kiota) rejoués sur le poste : `git diff --exit-code` vaut 0 sur les deux dossiers, aucun fichier non suivi. La régénération est déterministe, fins de ligne comprises (`.gitattributes` `eol=lf` sur les deux dossiers et sur `openapi.yaml`).
- **Frontières** : la règle `no-restricted-imports` couvre `shared` et les trois applications (`eslint.config.js:25-31`). Core ne dépend ni de MAUI, ni d'une application, ni de `Healthy.Shared` (NetArchTest). Patient et Pro ne référencent que Core et UI (lecture des `.csproj`).
- **Chaîne d'erreurs mobile** : `ApiProblem`, `ApiProblemReader` et `CorrelationIdHandler` (`X-Correlation-ID`) sont alignés sur le web (`shared/http`) et sur le back-end (`CorrelationIdConstants.HeaderName`, schéma `Problem` du contrat). Ils sont testés : problem+json complet, sans `errors`, sans `status`, malformé, non JSON.

**Constats.**

- Un écart majeur : le job `audit` ne couvre pas les dépendances de `Healthy.Mobile` (Kiota, CommunityToolkit.Mvvm, MAUI), embarquées dans l'application installée chez le patient (REV-10-001).
- Des réserves mineures :
  - CI et outillage :
    - le cliquet de couverture n'est pas relevé alors que la couverture a progressé (REV-10-002) ;
    - le contrôle des couleurs en dur ne voit ni les styles des composants, ni les couleurs nommées ou fonctionnelles, ni le mobile (REV-10-003) ;
    - la couleur de l'icône et de l'écran de démarrage est dupliquée en dur dans 4 éléments des `.csproj` (REV-10-004) ;
    - le catalogue des messages d'erreur du mobile n'est pas tenu synchronisé avec celui du web (REV-10-005) ;
    - `mobile-ios` ne fixe ni l'image macOS ni Xcode (REV-10-006) ;
    - le job `mobile` formate avant d'installer les dépendances Android et ne profite pas du cache NuGet (REV-10-007) ;
    - le filtre de couverture du client Kiota s'applique à toutes les solutions back-end (REV-10-008) ;
    - Dependabot peut monter `Microsoft.Maui.Controls` sans la charge de travail épinglée (REV-10-009).
  - Documentation et trace :
    - documentation incomplètement alignée (REV-10-010) ;
    - note et cahier de recette pas à jour sur les décomptes (REV-10-011) ;
    - identifiant de session du poste dans la note versionnée (REV-10-012).
- Deux remarques pour l'itération 11 : URL HTTP en clair et `HttpClient` par appel côté mobile (REV-10-013) ; règle d'import ESLint prouvée par mutation seulement, nommage de `api.spec.ts` (REV-10-014).

**Validations rejouées par le relecteur** (Windows, sans Docker) :

| Commande | Résultat |
| --- | --- |
| `cd Healthy.Web && npm ci && npx ng build backoffice && npx ng build patient-web && npx ng build pro-portal` | 3 builds de production verts (initial 879,29 ko, 318,38 ko, 321,12 ko), aucun avertissement de budget |
| `npx ng test shared\|backoffice\|patient-web\|pro-portal --watch=false --coverage` | **135, 176, 10 et 11 tests verts** (332 au total) ; lignes et branches : 93,1/90 ; 87,7/75,36 ; 91,3/100 ; 91,3/100 ; seuils tenus |
| `npx ng lint` | `All files pass linting` (4 projets) |
| `npm run generate:api && git diff --exit-code -- projects/shared/api/src/generated` | Code 0, aucun fichier non suivi |
| `bash .github/scripts/check-hardcoded-colors.sh Healthy.Web/projects` | Code 0 |
| `cd Healthy.DesignSystem && npm ci && npm run check && git diff --exit-code -- dist` | `58/58 conformes`, code 0 (fins de ligne de `dist/` restaurées par `git checkout`) |
| `dotnet test Healthy.Mobile/tests/Healthy.Mobile.Core.Tests` ; `…ArchitectureTests` | 39 et 11 tests verts |
| `dotnet build Healthy.Mobile/src/Healthy.Mobile.Patient -f net10.0-android -c Release` | 0 avertissement, 0 erreur ; `ci.healthy.seneya.patient-Signed.apk` = **31 011 485 octets** (identique à la note) ; `.aab` produit aussi |
| `dotnet format Healthy.Mobile/Healthy.Mobile.slnx --verify-no-changes` | Code 0 |
| `bash Healthy.Mobile/scripts/generate-api.sh && git diff --exit-code -- …/Api/Generated` | Code 0, aucun fichier non suivi |
| `dotnet build healthy.slnx` | 0 avertissement, 0 erreur, sans charge de travail MAUI |
| `git grep -nE "uses: [^@]+@(v[0-9]\|main\|master)" -- .github/workflows` | Vide ; seules des actions `actions/*` et `docker/*` (et le workflow local `images.yml`) |

Non rejoués : la pile complète et `Healthy.E2E` sous WSL (rien du back-end ni du compose n'a changé depuis le constat de la note ; le `Dockerfile` du back-office a été relu), la construction de `Healthy.Mobile.Pro` (même `build/Maui.props`, même structure que Patient). Les jobs `mobile` et `mobile-ios` n'ont jamais tourné : ils ont été relus pas à pas (REV-10-006, REV-10-007).

**Critères d'acceptation.**

| Critère | État |
| --- | --- |
| 1. Back-office dans `Healthy.Web/projects/backoffice`, historique, tests, lint, image | Rempli (renommages à 100 %, 176 tests du back-office et 135 de `shared`, image construite sous WSL selon la note) ; volet manuel de CT-10-001 à l'utilisateur |
| 2. Charte Vitalité du back-office ; aucune couleur en dur vérifiée en CI | Rempli pour les feuilles `.scss` et `.css` ; contrôle partiel (REV-10-003) ; CT-10-002 à l'utilisateur |
| 3. `patient-web` et `pro-portal` : charte, marque, traductions, tests ; établissement actif | Rempli (`app.config.spec.ts` des deux projets, `establishment.interceptor.spec.ts`) |
| 4. Clients générés, versionnés, CI rouge en cas d'écart | Rempli (contrôle rejoué, mutations consignées) ; CI à constater |
| 5. MAUI Android (CI) et iOS, installation, charte, erreurs par `code` | Rempli en local pour Android ; iOS jamais exécuté (REV-10-006) ; catalogue d'erreurs à synchroniser (REV-10-005) |
| 6. CI rouge si `dist/` n'est pas à jour | Rempli (job `design-system`, mutation consignée) |
| 7. Mesure de référence du budget Android | Partiel : taille consignée (31,0 Mo), démarrage et mémoire sur appareil réel à l'utilisateur (CT-10-011) |
| 8. Aucun test supprimé ou affaibli, cliquet, CI verte | Tests : rempli (deux adaptations justifiées) ; cliquet non relevé (REV-10-002) ; CI à constater |

**Décompte** : 0 Bloquant, 1 Majeur, 11 Mineur, 2 Remarque.

## Points

### REV-10-001 — Le job `audit` ne couvre pas les dépendances NuGet de `Healthy.Mobile`

**Gravite** : Majeur
**Emplacement** :

- `.github/workflows/ci.yml:363-376` : boucle `for solution in Shared Gateway … E2E`, sans `Healthy.Mobile` ; `npm audit` limité à `Healthy.Web` ;
- `Directory.Packages.props:16, 35-37` : `CommunityToolkit.Mvvm` 8.4.2, `Microsoft.Kiota.Bundle` 2.2.0, `Microsoft.Maui.Controls` 10.0.110 ;
- note, « Limites restantes », point 8 ; Task 10, « Précisions des décisions », dernier tiret.

**Reference** : `CLAUDE.md` (« exceptions d'audit datées dans `.github/audit-exceptions.md` ») ; `docs/CHAINE_CI_CD.md:57, 79` (audit NuGet et npm bloquant sur High et Critical, D9 et D34) ; consigne de revue (« aucun job ou outil n'est oublié par l'ajout de `Healthy.Mobile` (audit …) »).
**Constat** :

- Kiota (cinq paquets du bundle), CommunityToolkit.Mvvm, MAUI et leurs dépendances transitives sont embarqués dans les APK installés chez les patients et les professionnels. Aucun contrôle de vulnérabilité ne les voit.
- La note justifie l'absence par l'impossibilité de restaurer les projets MAUI sans la charge de travail. Or le job `mobile` installe justement cette charge de travail (`ci.yml:240-241`). Et `Healthy.Mobile.Core`, qui porte Kiota et CommunityToolkit, se restaure sans elle (`net10.0`).
- La limite est laissée « à traiter ou accepter », sans décision ni exception datée. La règle D34 exige l'une ou l'autre.

**Correction attendue** :

1. Dans le job `mobile`, après l'installation de la charge de travail :
   - `dotnet restore Healthy.Mobile/Healthy.Mobile.slnx` ;
   - puis `dotnet list Healthy.Mobile/Healthy.Mobile.slnx package --vulnerable --include-transitive --no-restore --format json > "${{ runner.temp }}/audit/nuget-Mobile.json"` ;
   - puis `bash .github/scripts/check-audit.sh .github/audit-exceptions.md "${{ runner.temp }}"/audit/nuget-Mobile.json`.
2. À défaut, ajouter `Healthy.Mobile/src/Healthy.Mobile.Core/Healthy.Mobile.Core.csproj` à la boucle du job `audit`, qui n'exige pas MAUI, et consigner que les paquets MAUI restent hors audit, avec une exception datée.
3. Mettre à jour `docs/CHAINE_CI_CD.md` (lignes `audit` ou `mobile`) et la limite 8 de la note.

**Verification** :

- Le job `mobile` (ou `audit`) publie le rapport `nuget-Mobile` et reste vert.
- Essai par mutation consigné dans la note : avec `AUDIT_TODAY` et une version vulnérable connue d'un paquet transitif, épinglée temporairement, `check-audit.sh` échoue ; mutation retirée.

**Decision** : A corriger

### REV-10-002 — Le cliquet de couverture n'est pas relevé alors que la couverture a progressé dans la même PR

**Gravite** : Mineur
**Emplacement** :

- `Healthy.Web/angular.json:126-129` (`backoffice` 86/73) ;
- `angular.json:167-170` (`shared` 92/90) ;
- `angular.json:298-301` (`patient-web` 86/87) ;
- `angular.json:429-432` (`pro-portal` 86/87) ;
- note, Task 8, « Couverture (D14) » (tableau mesuré à 86,95/87,5) puis « Correction : langue par défaut française », « Décompte » (91,3/100).

**Reference** : `docs/CHAINE_CI_CD.md:71` (« Une itération qui améliore la couverture relève le seuil de la solution concernée dans la même PR ») ; D14 ; critère d'acceptation 8.
**Constat** :

| Projet | Mesure rejouée (lignes / branches) | Seuil |
| --- | --- | --- |
| `backoffice` | 87,7 / 75,36 | 86 / 73 |
| `shared` | 93,1 / 90 | 92 / 90 |
| `patient-web` | 91,3 / 100 | 86 / 87 |
| `pro-portal` | 91,3 / 100 | 86 / 87 |

- Les seuils de `patient-web` et `pro-portal` ont été fixés avant les tests `app-language.spec.ts`, ajoutés ensuite dans le même commit `ecf128b`. Ceux de `backoffice` et de `shared` n'ont pas suivi les tests ajoutés aux Tasks 6 et 8.
- D14 (« `backoffice` garde ses seuils ») interdit de les baisser. Rien n'y empêche de les relever.
- En l'état, 5 points de lignes de `patient-web` et `pro-portal` peuvent se perdre sans que la CI réagisse.

**Correction attendue** : porter les seuils à la valeur mesurée arrondie à l'entier inférieur :

- `backoffice` 87/75 ;
- `shared` 93/90 ;
- `patient-web` et `pro-portal` 91/100.

Pour 100 % de branches sur 8 branches, si l'on juge le seuil trop volatil, garder 87 et justifier l'exception par écrit dans la note. Consigner les nouvelles valeurs dans la note (D14) et dans `docs/CHAINE_CI_CD.md`, qui ne cite que les seuils du back-office.
**Verification** : `npx ng test <projet> --watch=false --coverage` vert pour les quatre projets avec les nouveaux seuils ; les valeurs d'`angular.json` sont égales au plancher des mesures.
**Decision** : A corriger (arbitrage de l'utilisateur du 04/12/2026 : seuils au plancher des mesures, **100 % de branches** pour `patient-web` et `pro-portal`, sans exception)

### REV-10-003 — Le contrôle D4 ne voit ni les styles des composants, ni les couleurs nommées ou fonctionnelles modernes, ni le code mobile

**Gravite** : Mineur
**Emplacement** :

- `.github/scripts/check-hardcoded-colors.sh:23` (motif `#…|rgba?\(|hsla?\(`) et `:61` (`--include='*.scss' --include='*.css'`) ;
- styles intégrés `styles: \`…\`` dans `Healthy.Web/projects/shared/ui/breadcrumb.component.ts:43`, `confirm-dialog.component.ts:42`, `notification-snack.component.ts:37` ;
- note, Task 6, « Écarts et limites », point 2.

**Reference** : `CLAUDE.md`, « Charte graphique » (« jamais une couleur en dur ») ; D4 ; critère d'acceptation 2.
**Constat** : le script n'échoue pas dans plusieurs cas qu'il prétend couvrir, selon son en-tête (« les interfaces n'utilisent que les rôles ») :

1. `color: #ff0000` dans le `styles` d'un composant `.ts` (trois composants partagés en ont) ou dans un attribut `style="…"` d'un `.html` ;
2. une couleur nommée (`color: white`, `background: black`) ;
3. `oklch(`, `lab(`, `lch(`, `hwb(`, `color(`.

L'état livré est propre : `grep` du relecteur sur `.ts` et `.html` hors client généré, aucune occurrence. Mais la non-régression n'est pas assurée. Le code mobile (XAML, `.csproj`) n'est contrôlé par rien (voir REV-10-004).
**Correction attendue** :

- Étendre le script :
  - `--include='*.ts' --include='*.html'`, en excluant `projects/shared/api/src/generated` ;
  - ajouter au motif `(ok)?l(ab|ch)\(|hwb\(|color\(` ;
  - ajouter une liste fermée de couleurs nommées CSS en valeur de propriété (`:\s*(white|black|red|…)\b`, sans toucher `transparent`, `currentColor`, `inherit`).
- Accepter un second répertoire, `Healthy.Mobile/src` (`*.xaml`, `*.csproj`), avec la liste d'exceptions pour le cas de REV-10-004 s'il est conservé.
- Appeler le script dans le job `mobile`. Mettre à jour l'en-tête du script et la limite de la note.

**Verification** : trois mutations consignées, chacune refusée (code 1) puis retirée (code 0) :

- `color: #123456` dans `styles` de `breadcrumb.component.ts` ;
- `color: white` dans un `.scss` ;
- `TextColor="#FF0000"` dans `HomePage.xaml`.

Le script reste à 0 sur l'état livré.
**Decision** : A corriger

### REV-10-004 — La couleur de l'icône et de l'écran de démarrage est recopiée en dur dans 4 éléments des `.csproj`, sans lien avec le jeton

**Gravite** : Mineur
**Emplacement** :

- `Healthy.Mobile/src/Healthy.Mobile.Patient/Healthy.Mobile.Patient.csproj:17-18` ;
- `Healthy.Mobile/src/Healthy.Mobile.Pro/Healthy.Mobile.Pro.csproj:17-18` (`Color="#1E5C3A"` sur `MauiIcon` et `MauiSplashScreen`) ;
- note, Task 9, « Précisions et écarts », point 6 (dernière phrase).

**Reference** : `CLAUDE.md` (« jamais une couleur en dur … `Hy…` en XAML ») ; D8 (« une seule source de la charte pour le web et le mobile ») ; ADR 0003.
**Constat** :

- La valeur est celle de `palette.forest.700` / `color.primary.default` : `Healthy.DesignSystem/tokens/primitives/color.json:42`, `dist/json/tokens.light.json:11, 367`.
- La note explique pourquoi un élément MSBuild ne peut pas lire une ressource XAML. Mais si le jeton change, l'icône et l'écran de démarrage gardent l'ancienne couleur, sans qu'aucun contrôle ne le signale.
- C'est la seule couleur du code mobile qui échappe à la source unique.

**Correction attendue** :

- Option A : faire produire par `Healthy.DesignSystem/build.mjs` un `dist/maui/HealthyBrand.props` (propriété `HyBrandPrimary` = valeur de `color.primary.default`), l'importer dans `Healthy.Mobile/build/Maui.props` et écrire `Color="$(HyBrandPrimary)"`. Le contrôle `design-system` couvre alors la synchronisation.
- Option B : ajouter à `Healthy.Mobile.ArchitectureTests` le test `Given_ApplicationProjects_When_ReadingIconColors_Then_TheyEqualThePrimaryToken`. Il lit `dist/json/tokens.light.json` et les attributs `Color` des `MauiIcon` et `MauiSplashScreen`.
- Dans les deux cas, ajouter l'exception justifiée à `.github/hardcoded-colors-allowlist.txt` si REV-10-003 étend le contrôle aux `.csproj` (option B).

**Verification** :

- Option A : `git grep -n "#1E5C3A" -- Healthy.Mobile` est vide ; build Release vert.
- Option B : le test est vert, et rouge avec `Color="#1E5C3B"` (mutation consignée puis retirée).

**Decision** : A corriger, **option A** (arbitrage de l'utilisateur du 04/12/2026 : `dist/maui/HealthyBrand.props` généré par la charte)

### REV-10-005 — Le catalogue des messages d'erreur du mobile n'est pas tenu synchronisé avec celui du web

**Gravite** : Mineur
**Emplacement** :

- `Healthy.Mobile/src/Healthy.Mobile.Core/Localization/ErrorMessages.resx` et `ErrorMessages.en.resx` (15 clés) ;
- `Healthy.Web/projects/shared/i18n/assets/fr.json:2-24` et `en.json` (sous-arbre `errors`) ;
- `Healthy.Mobile/tests/Healthy.Mobile.Core.Tests/LocalizerTests.cs:13-24` (5 cas codés en dur) ;
- `Healthy.Shared/src/Healthy.Shared.Domain/Common/Error.cs:72-74` (code `common.unauthenticated`).

**Reference** : D9 (« Même catalogue de codes sur toutes les surfaces ») ; guide C.2 (décision sur le `code` stable) ; note, Task 9, point 4.
**Constat** :

- Les textes `.resx` sont une recopie manuelle des JSON du web. Le test n'en compare que 5 sur 28 (14 clés × 2 langues). Une clé ajoutée au web, à l'itération 11 par exemple (`auth.*` des nouveaux realms), ou un texte corrigé d'un seul côté, passe inaperçu.
- Le back-end émet en outre `common.unauthenticated` (`Error.Unauthenticated`), absent des deux catalogues. Le repli par statut (401, `auth.unauthenticated`) masque ce manque, préexistant côté web.

**Correction attendue** :

- Ajouter à `Healthy.Mobile.Core.Tests` un test `Given_WebErrorCatalog_When_ComparedToResx_Then_SameKeysAndTexts`. Il lit `Healthy.Web/projects/shared/i18n/assets/{fr,en}.json` (sous-arbre `errors`, clés aplaties `errors.<domaine>.<raison>`) depuis la racine du dépôt (même recherche ascendante que `MobileRoot()`). Il vérifie que chaque clé existe dans la ressource de même culture avec un texte identique, et que les `.resx` n'ont pas d'autre clé que `errors.common.unknown`, documentée comme propre au mobile.
- Ajouter `errors.common.unauthenticated` (fr, en) dans `shared/i18n/assets` et dans les `.resx`.

**Verification** : le test est vert ; il échoue si l'on modifie un mot d'une valeur de `en.json` (mutation consignée puis retirée).
**Decision** : A corriger

### REV-10-006 — `mobile-ios` ne fixe ni l'image macOS ni Xcode : le premier déclenchement dépend de l'image `macos-latest` du jour

**Gravite** : Mineur
**Emplacement** :

- `.github/workflows/mobile-ios.yml:22` (`runs-on: macos-latest`) et `:33-35` (`dotnet workload install maui-ios --version 10.0.404`, sans sélection de Xcode) ;
- note, « Limites restantes », point 2.

**Reference** : D12 ; plan, Task 10, Step 4 (« `mobile-ios` vert au premier déclenchement manuel ») ; DAT § 13 ; `CLAUDE.md` (outils et versions épinglés).
**Constat** :

- La charge de travail iOS d'un ensemble donné (10.0.404, `Microsoft.Maui.Controls` 10.0.110) exige une version précise de Xcode. Le job prend le Xcode par défaut de l'image `macos-latest`, qui change sans préavis.
- Le job n'a jamais tourné. Un échec « This version of .NET for iOS requires Xcode X » est probable, et il apparaîtrait sans modification du dépôt, au premier déclenchement hebdomadaire après un changement d'image.
- La note identifie le risque mais n'applique aucune mesure. Le job n'affiche pas non plus les versions effectives, ce qui ralentira le diagnostic.

**Correction attendue** :

- Remplacer `macos-latest` par une image nommée (par exemple `macos-15` ou `macos-26`, celle qui porte le Xcode exigé par le SDK iOS de l'ensemble 10.0.404).
- Ajouter une étape `sudo xcode-select -s /Applications/Xcode_<version>.app`, suivie de `xcodebuild -version` et de `dotnet workload list`.
- Consigner dans la note et dans `Healthy.Mobile/README.md` le couple (ensemble de charges de travail, Xcode) et la règle « relever les trois ensemble » (voir REV-10-009).

**Verification** : premier `workflow_dispatch` de `mobile-ios.yml` vert ; le journal affiche la version de Xcode attendue (CT-10-012).
**Decision** : A corriger

### REV-10-007 — Job `mobile` : `dotnet format` charge les projets Android avant l'installation de leurs dépendances, et le cache NuGet ne retient jamais les paquets MAUI

**Gravite** : Mineur
**Emplacement** :

- `.github/workflows/ci.yml:259-265` (`dotnet format` à la ligne 260, `InstallAndroidDependencies` aux lignes 262-265) ;
- `ci.yml:230-235`, même clé `nuget-${{ runner.os }}-${{ hashFiles('Directory.Packages.props', '**/*.csproj') }}` que les jobs `backend` (ligne 38), `integration` (75), `quality` (315), `audit` (355) et `e2e` (395).

**Reference** : D11 ; DAT § 13 ; `docs/CHAINE_CI_CD.md` (durée cible de la PR, caches NuGet).
**Constat** :

1. `dotnet format Healthy.Mobile.slnx` fait une construction de conception des projets `net10.0-android` (UI, Patient, Pro). Elle a besoin de la plateforme Android et des build-tools exigés par MAUI, que l'étape suivante installe.
   - Si l'image Ubuntu ne les porte pas, le chargement des projets échoue. `dotnet format` peut alors échouer, ou ignorer les trois projets MAUI : le contrôle de format ne vérifierait que Core et les tests, sans le dire.
   - Sur le poste, les plateformes sont présentes : le cas n'a pas pu se produire.
2. Une entrée `actions/cache` ne s'écrit qu'une fois par clé. Les jobs `backend`, plus courts, enregistrent la clé partagée avant le job `mobile`, qui tourne 45 minutes au plus. Les paquets MAUI et Android, plusieurs centaines de Mo, sont donc retéléchargés à chaque exécution.

**Correction attendue** :

- Déplacer l'étape « Install Android SDK dependencies » juste après l'installation de la charge de travail, avant « Check generated API client ».
- Donner au job `mobile` une clé propre, `nuget-mobile-${{ runner.os }}-${{ hashFiles('Directory.Packages.props', 'Healthy.Mobile/**/*.csproj', 'Healthy.Mobile/build/*.props') }}`, avec la `restore-keys` `nuget-mobile-${{ runner.os }}-`.

**Verification** : sur la PR, le journal de `dotnet format` ne contient aucun avertissement de chargement de projet (`Could not load project` / `XA5207`) ; à la seconde exécution, l'étape de cache indique un `Cache restored` sur la clé `nuget-mobile-…`.
**Decision** : A corriger

### REV-10-008 — Le filtre de couverture du client Kiota s'applique à toutes les solutions back-end

**Gravite** : Mineur
**Emplacement** : `.github/scripts/check-coverage.sh:31` (`"-filefilters:-*Migrations*;-*Api*Generated*"`) ; appel par les 9 jobs `backend` (`ci.yml:45-46`) et par `integration`.
**Reference** : `CLAUDE.md` et `docs/CHAINE_CI_CD.md:71` (cliquet) ; D14.
**Constat** :

- Le motif vise `Healthy.Mobile.Core/Api/Generated`, mais il est appliqué aux neuf solutions back-end, dont les chemins contiennent tous `.Api`. Tout fichier back-end dont le chemin contient `Generated` après `Api` sort silencieusement de la mesure : dossier `Generated`, sortie de générateur de sources émise sur disque…
- Aucun cas n'existe aujourd'hui, à la lecture du dépôt. Mais une mesure de cliquet change sans que le seuil le dise, et la note n'a pas vérifié que les couvertures back-end étaient inchangées.

**Correction attendue** :

- Restreindre le filtre au mobile : variable `COVERAGE_FILE_FILTERS` (par défaut `-*Migrations*`), fixée à `-*Migrations*;-*Healthy.Mobile.Core*Api*Generated*` dans l'étape « Coverage threshold » du job `mobile`.
- Ou bien un motif ancré `-*Healthy.Mobile.Core*Generated*`.
- Mettre à jour le commentaire du script.

**Verification** : `check-coverage.sh "Mobile.Core"` rend toujours 96,x % ; un fichier factice `Healthy.Patient/src/Healthy.Patient.Api/Generated/X.cs` (mutation locale, non commitée) reste compté dans la mesure de `Patient`.
**Decision** : A corriger

### REV-10-009 — Dependabot peut monter `Microsoft.Maui.Controls` sans la charge de travail épinglée dans les workflows

**Gravite** : Mineur
**Emplacement** :

- `Directory.Packages.props:36-37` (« Alignée sur la charge de travail maui-android installée (10.0.110) ; à relever avec elle ») ;
- `.github/dependabot.yml:4-25` (entrées NuGet `/` et `/Healthy.Mobile`) ;
- `.github/workflows/ci.yml:241` et `mobile-ios.yml:35` (`--version 10.0.404`).

**Reference** : D6 et D11 ; `docs/CHAINE_CI_CD.md` (Dependabot) ; risque du plan « Charge de travail MAUI … instables ».
**Constat** :

- Le paquet, l'ensemble de charges de travail et (pour iOS) Xcode forment un triplet.
- Dependabot ouvrira une PR qui relève `Microsoft.Maui.Controls` seul : 10.0.1xx suivant, groupé en `minor-and-patch`. Elle laissera les deux `--version 10.0.404` inchangés. Selon l'écart, la PR casse le job `mobile` ou produit une application qui mélange les versions.
- La règle « à relever avec elle » n'est écrite que dans un commentaire, sans mécanisme.
- Accessoirement, `Healthy.DesignSystem/package.json` (Style Dictionary, exécuté par le nouveau job `design-system`) et `Healthy.DesignSystem/scripts/requirements.txt` (fonttools) ne sont suivis par aucune entrée.

**Correction attendue** :

- Dans les deux entrées NuGet, ajouter `ignore: [{ dependency-name: "Microsoft.Maui.Controls" }]`, avec un commentaire qui renvoie à la procédure.
- Décrire la procédure de montée conjointe (paquet, `--version` des deux workflows, Xcode de `mobile-ios.yml`, prérequis du `README`) dans `Healthy.Mobile/README.md`.
- Ajouter les entrées `npm` `/Healthy.DesignSystem` et `pip` `/Healthy.DesignSystem/scripts`, ou consigner leur exclusion.

**Verification** : `dependabot.yml` validé par le schéma (onglet « Dependency graph » sans erreur) ; la procédure figure dans le README ; aucune PR Dependabot isolée sur `Microsoft.Maui.Controls` au cycle suivant.
**Decision** : A corriger

### REV-10-010 — Documentation incomplètement alignée sur le réalisé

**Gravite** : Mineur
**Emplacement** :

- `CLAUDE.md:3` : « Gateway YARP, Dashboard Angular » ;
- `docs/FRONTEND_ARCHITECTURE.md:127` : « Le job `frontend` exécute `npm ci`, `npx ng build` et `npx ng test …` » ;
- `Healthy.DesignSystem/README.md` :
  - `:82` (« script `prebuild` », « espace de travail du Dashboard ») ;
  - `:86-87` (chemins `../../Healthy.DesignSystem/…`, alors que les trois `styles.scss` utilisent `../../../../Healthy.DesignSystem/…`) ;
  - `:91` (« Les variables `--hd-*` … deviennent des alias des `--hy-*` ») ;
  - `:115` (alias `"MaterialSymbols"`, alors que `HealthyDesignSystemExtensions.cs` et les `AppShell.xaml` utilisent `MaterialSymbolsRounded`) ;
- `README.md:297` et `:303` : table « Tests » et seuils qui ne citent que le back-office (ni `shared`, `patient-web`, `pro-portal`, ni `Healthy.Mobile.*`) ;
- `docs/CHAINE_CI_CD.md:72` : seuils web du seul back-office.

**Reference** : plan, Task 11, Step 1 et « Validation documentaire » ; `CLAUDE.md`, « Organisation » (README fait foi).
**Constat** :

- `README.md` et le README de la charte font foi. Or ils décrivent encore un procédé abandonné : `prebuild` au lieu de `postinstall`, alias `--hd-*` alors que D3 les supprime sans étape d'alias.
- Ils donnent des chemins et un alias de police qui ne fonctionnent pas tels quels : un développeur qui recopie `fonts.AddFont(…, "MaterialSymbols")` n'aura aucune icône avec les `FontFamily="MaterialSymbolsRounded"` du dépôt.
- `CLAUDE.md`, chargé à chaque session, présente encore un « Dashboard Angular ».

**Correction attendue** :

- `CLAUDE.md:3` : « workspace Angular `Healthy.Web` (back-office, web patient, portail pro), applications MAUI `Healthy.Mobile` ».
- `FRONTEND_ARCHITECTURE.md:127` : job `web` (quatre projets, client généré, couleurs).
- Points 1 à 4 de « Intégration dans Angular » du README de la charte : `postinstall`, chemins réels, suppression sans alias.
- Alias `MaterialSymbolsRounded` au point 4 MAUI.
- `README.md` : lignes de la table « Tests » pour `shared`, `patient-web`, `pro-portal` et `Healthy.Mobile` (Core, architecture).
- `CHAINE_CI_CD.md` : seuils des quatre projets web (voir REV-10-002).

**Verification** :

- `git grep -n "Dashboard Angular\|job \`frontend\`\|prebuild\|\"MaterialSymbols\")" -- CLAUDE.md docs Healthy.DesignSystem/README.md` est vide.
- La table « Tests » du README cite les quatre projets web et les deux projets de tests mobiles.

**Decision** : A corriger

### REV-10-011 — Note et cahier de recette non mis à jour après la correction de la langue par défaut

**Gravite** : Mineur
**Emplacement** :

- Note :
  - `:544` (« `backoffice` 174, `patient-web` 8, `pro-portal` 9 tests verts (326 au total) ») ;
  - `:543` (« 174 tests ») ;
  - `:405` (Task 8, écart 2 : « `defaultLang: 'en'` … démarrent donc en anglais »), contredit par la correction des lignes 311-317 ;
  - `:397-398` (seuils « valeur mesurée » à 86,95/87,5) ;
  - `:19-30` (D3, D4, D7, D9, D10, D12 et D14 restés au statut « Plan », D5 et D6 sans mention de livraison, D11 limité à `web` et `design-system`, alors que tous sont livrés) ;
- Cahier : `docs/realisation/recette/iteration-10.md:35` et `:52` (CT-10-001 : « Attendu : 280 tests verts » pour `ng test backoffice`).

**Reference** : `CLAUDE.md`, « Façon de travailler », point 4 ; plan, Task 11, Step 3 ; consigne de revue (cahier cohérent avec les tests réellement présents).
**Constat** :

- La correction de la langue par défaut (commit `ecf128b`) a ajouté 6 tests et porté la couverture de `patient-web` et `pro-portal` à 91,3/100. La note la décrit dans sa propre section, mais « État constaté » reprend les chiffres d'avant. Le relecteur mesure 135/176/10/11, soit **332** tests.
- L'écart 2 de la Task 8 décrit encore un comportement supprimé.
- CT-10-001 attend 280 tests du back-office, alors que 135 tests ont migré vers `shared` à la Task 5. Le cas, tel qu'écrit, est en échec (176).

**Correction attendue** :

- Mettre « État constaté » et l'écart 2 de la Task 8 à jour : marquer l'écart « remplacé par la décision du 04/12/2026 ».
- Mettre à jour le tableau des décisions (statut « livré (Task n) »).
- Réécrire l'attendu de CT-10-001 : « `backoffice` 176 et `shared` 135 tests verts, soit les 280 d'avant le déplacement plus les nouveaux ; aucun test supprimé », avec les seuils de REV-10-002.

**Verification** : les décomptes de la note et du cahier égalent ceux de `npx ng test <projet> --watch=false` ; plus aucune mention « 326 » ni « 280 tests verts » comme attendu de `ng test backoffice`.
**Decision** : A corriger

### REV-10-012 — La note versionnée contient l'identifiant de session du poste de développement

**Gravite** : Mineur
**Emplacement** : `docs/realisation/implementation-notes/iteration-10.md:106` (chemin du dossier de travail temporaire sous `C:\Users\<identifiant>\AppData\Local\Temp\…`) et `:444` (`ANDROID_HOME` = `C:\Users\<identifiant>\AppData\Local\Android\Sdk`).
**Reference** : consigne de revue, point 5 (« aucune donnée personnelle ni secret ») ; aucune note antérieure ne contient cet identifiant (`git grep` sur `f228580` : vide).
**Constat** :

- Deux chemins absolus du poste, qui portent l'identifiant Windows de l'utilisateur, entrent dans l'historique du dépôt avec ce commit.
- Le chemin du dossier temporaire n'a aucune valeur de trace. La valeur d'`ANDROID_HOME` s'exprime sans identifiant.

**Correction attendue** :

- Ligne 106 : « dans un dossier de travail temporaire neuf, hors du dépôt ».
- Ligne 444 : `%LOCALAPPDATA%\Android\Sdk`.
- Faire le même contrôle sur les autres fichiers de l'itération.

**Verification** : `git grep -n "C:\\\\Users\\\\" -- docs Healthy.Mobile` ne renvoie rien de l'itération 10.
**Decision** : A corriger

### REV-10-013 — Mobile : URL de développement en HTTP clair et `HttpClient` créé à chaque appel de la fabrique

**Gravite** : Remarque
**Emplacement** :

- `Healthy.Mobile/src/Healthy.Mobile.Core/Api/HealthyApiOptions.cs:9-11` (`http://10.0.2.2:5160` en Debug) ;
- `Healthy.Mobile/src/Healthy.Mobile.Patient/Platforms/Android/AndroidManifest.xml:3` (aucune configuration de sécurité réseau) ;
- `Healthy.Mobile/src/Healthy.Mobile.Core/Api/HealthyApiClientFactory.cs:21-22` (`new HttpClientHandler()` et `new HttpClient(handler)` à chaque `Create`).

**Reference** : plan, « Exclus » (premiers appels d'API à l'itération 11) ; `docs/cadrage/HEALTHY-Securite.md` (transport chiffré).
**Constat** :

- Android 9 et plus refuse le trafic en clair par défaut. Le premier appel depuis l'émulateur vers la valeur documentée par le README échouera, sauf configuration de sécurité réseau limitée à `10.0.2.2` en Debug.
- La fabrique crée un `HttpClient` et un `HttpClientHandler` par appel. Si elle est appelée par écran, les connexions et les sockets s'épuisent.
- Ni l'un ni l'autre n'a d'effet aujourd'hui : aucun appel d'API.

**Correction attendue** (itération 11) :

- Un `network_security_config.xml` de Debug autorisant seulement `10.0.2.2` en clair, jamais en Release.
- Une instance unique du client, enregistrée en singleton ou bâtie sur `IHttpClientFactory`.

**Verification** : à l'itération 11, un appel à la Gateway de développement depuis l'émulateur réussit en Debug ; l'APK Release ne contient pas `cleartextTrafficPermitted="true"`.
**Decision** : Ecarte (hors périmètre de l'itération 10) ; **reporté au plan de l'itération 11** (premiers appels d'API), consigné dans les limites restantes de la note

### REV-10-014 — La règle d'import D2 n'est prouvée que par une mutation ponctuelle ; nommage de `api.spec.ts`

**Gravite** : Remarque
**Emplacement** :

- `Healthy.Web/eslint.config.js:12-31` ;
- note, Task 5, « Mutation de la règle ESLint (D2) », et Task 8 (mutation `patient-web` vers `pro-portal`) ;
- `Healthy.Web/projects/shared/api/src/api.spec.ts:29, 33, 49` (libellés en phrases « Given …, When …, Then … »).

**Reference** : plan, Task 5, « Test : … de la règle d'import (fichier de test qui importe une application depuis `shared` : lint rouge) » ; `CLAUDE.md` (« nommage `Given_When_Then` »).
**Constat** :

- La règle a été prouvée efficace par deux mutations consignées puis retirées : c'est une lecture admissible du plan, puisqu'un fichier rouge commité casserait la CI. Mais aucun test permanent ne garde la règle : une modification d'`eslint.config.js` qui la neutralise (motif `group` mal écrit, bloc `files` déplacé) passerait sans échec.
- Les trois tests de `api.spec.ts` sont les seuls tests ajoutés par l’itération qui sont nommés en phrases ; les autres suivent `Given_X_When_Y_Then_Z`.

**Correction attendue** :

- Facultatif : ajouter un test Node qui appelle l'API `ESLint` (`lintText(…, { filePath: 'projects/shared/http/x.ts' })` avec un import de `../../backoffice/…`) et attend l'erreur `no-restricted-imports` ; même chose pour une application vers une autre.
- Renommer les trois tests de `api.spec.ts` au format `Given_…_When_…_Then_…`.

**Verification** : le test ESLint est vert, et rouge si l'on retire le bloc `boundaries` ; `npx ng test shared` reste à 135 tests.
**Decision** : Partiellement retenu (arbitrage de l'utilisateur du 04/12/2026) : **renommer** les trois tests de `api.spec.ts` au format `Given_…_When_…_Then_…` ; pas de test ESLint permanent (règle prouvée par les mutations consignées)

## Points verifies sans remarque

**Trace, recette, charte en CI (Tasks 1 à 3).**

- Note créée avec D1 à D14, prérequis du poste, base `f228580`. `docs/realisation/README.md` met à jour la ligne de l'itération 09.
- Cahier CT-10-001 à 012 avec matrice des critères. Les noms de tests cités existent dans le dépôt :
  - `Given_GatewayUpstreamUnavailableProblem_…`, `…TimeoutProblem_…` et `Given_UnknownCode_…` dans `shared/i18n/shared-translations.spec.ts` ;
  - `Given_AnActiveEstablishment_…AddsTheHeader` et `Given_NoActiveEstablishment_…` dans `pro-portal/src/app/app.config.spec.ts` ;
  - `…TheEstablishmentInterceptorIsNotRegistered` dans `patient-web/src/app/app.config.spec.ts` ;
  - le test `searchDirectory` dans `shared/api/src/api.spec.ts`.
- Job `design-system` : Node 24, cache sur le bon `package-lock.json`, `git diff --exit-code -- dist` relatif au `working-directory`. Mutation CT-10-004 consignée.
- Police Material Symbols Rounded :
  - instance statique, SHA-256 rejoué `b470a4f9…6c0a`, conforme à la note ;
  - script `material-symbols-instance.py` qui vérifie la somme de la source, avec docstring en français et messages en anglais ;
  - `fonttools` épinglé ; licence Apache-2.0 jointe.

**Workspace et back-office (Tasks 4 à 6).**

- `angular.json` :
  - `backoffice` sort dans `dist/backoffice`, avec les seuils 86/73 inchangés ;
  - `shared` est en `library` sans `build` (D2), avec le client généré exclu de la couverture ;
  - ports 4201 et 4202 pour les deux nouvelles applications, 4200 par défaut pour le back-office (D13).
- Alias `@healthy/shared/{http,i18n,auth,ui,establishment,api}`. Client généré ignoré par ESLint.
- `Dockerfile` du back-office :
  - contexte racine ; copie de `dist/`, `fonts/web` et `assets/logos` de la charte avant `npm ci` (le `postinstall` en a besoin) ;
  - images de base épinglées par digest, utilisateur non root ;
  - `.dockerignore` réinclut `Healthy.DesignSystem/dist`.
- `images.yml`, compose et Dependabot Docker sont renommés `backoffice`. `docker-compose.full.yml` garde le port 4300 (écart 3 de la Task 4).
- Charte :
  - aucune variable `--hd-*`, aucune trace de `material-symbols-outlined` ;
  - `hy.theme(-1)` et `data-density="compact"` pour `backoffice` et `pro-portal`, `hy.theme(0)` sans densité compacte pour `patient-web` (D3) ;
  - `MAT_ICON_DEFAULT_OPTIONS` en `material-symbols-rounded` ;
  - mode sombre par `prefers-color-scheme` via `healthy-tokens.css`.
- `establishmentInterceptor` :
  - en-tête ajouté seulement si un établissement est actif et si l'URL commence par `<gateway>/` (pas un simple préfixe : cas de l'hôte trompeur testé) ;
  - persistance en `sessionStorage` protégée contre un stockage indisponible ;
  - branché dans `pro-portal` seulement (D10).
- Traductions `errors.gateway.upstream_unavailable` et `upstream_timeout` en `fr` et `en` dans `shared/i18n/assets` (D9). Contrôle « aucune clé perdue » consigné.
- Langue par défaut française :
  - `defaultLang` et `fallbackLang` à `fr`, `lang="fr"` dans les trois `index.html` ;
  - correction précédée de tests rouges consignés (`app-language.spec.ts` dans les trois projets).

**Client Angular et squelettes (Tasks 7 et 8).**

- `ng-openapi-gen` 1.1.0 en version exacte, `endOfLineStyle: "lf"`, 79 opérations générées.
- Le contrôle CI détecte à la fois un fichier modifié (`git diff`) et un fichier nouveau (`git status --porcelain`).
- `provideHealthyApi()` lit `GATEWAY_CONFIG` sans barre finale.
- Coques, pages 404 traduites, sélecteur de langue. Aucune authentification, aucun `Dockerfile` pour les nouvelles applications (D13).

**Mobile (Tasks 9 et 10).**

- Solution hors de `healthy.slnx` : `dotnet build healthy.slnx` reste vert sans MAUI (D7).
- `build/Maui.props` :
  - Android API 26 ; iOS seulement sur macOS ou par `HealthyMobileIos` ;
  - `TargetFramework` du dépôt vidé, sans affaiblir les règles d'analyse ;
  - référence explicite à `Microsoft.Maui.Controls` au CPM.
- Charte liée et non copiée : `MauiXaml` et `MauiFont` avec `Link` dans UI ; `MauiIcon`, `MauiSplashScreen` et `MauiImage` depuis `assets/logos`. Les écrans n'utilisent que des ressources `Hy…` avec `AppThemeBinding` (hors REV-10-004).
- `ApplicationId` `ci.healthy.seneya.patient` et `.pro`.
- `android:allowBackup="false"`. Aucun jeton ni donnée personnelle stockés : seule préférence, la langue.
- Kiota :
  - outil local à version exacte (`rollForward: false`) ;
  - `kiota-lock.json` déterministe ;
  - générateur exclu de l'analyse (`Healthy.Mobile/.editorconfig`, `generated_code = true`) et de la couverture ;
  - mutations CT-10-008 web et mobile consignées.
- Règles d'architecture : non vides, mutation consignée.
- `Mobile.Core` à 96 dans `coverage-thresholds.json`.
- APK :
  - nom `*-Signed.apk` confirmé par la construction Release rejouée ;
  - glob et `if-no-files-found: error` cohérents ;
  - avertissement à 40 000 000 octets non bloquant (D11) ;
  - rétention 7 jours.
- `JAVA_HOME_21_X64` est une variable de l'image Ubuntu.
- `mobile-ios.yml` :
  - `workflow_dispatch` et `schedule` ;
  - permissions `contents: read`, `persist-credentials: false` ;
  - `HealthyMobileAndroid=false` évite la charge de travail Android ;
  - simulateur `iossimulator-arm64` cohérent avec les runners macOS ARM ;
  - non obligatoire (D12).

**Conventions.**

- Langue :
  - commentaires et `///` en français : C#, TypeScript, scripts, `build/Maui.props` ;
  - messages d'exception, de log et d'erreur CI en anglais ;
  - commentaires des workflows en anglais, comme l'existant.
- Toutes les actions sont épinglées par SHA complet, aux mêmes SHA que les jobs existants ; aucune nouvelle action ni action tierce.
- Tests `Given_When_Then` en xUnit et Shouldly pour le mobile, en Vitest pour le web (hors REV-10-014).
- Aucun test existant supprimé ni affaibli (voir la synthèse).

## Suivi des corrections

Corrections faites le 04/12/2026, détaillées dans la note `docs/realisation/implementation-notes/iteration-10.md`, section « Corrections de la revue de fin d'itération ».

| Point | Statut | Ce qui a été fait | Preuve |
| --- | --- | --- | --- |
| REV-10-001 | Fait | Audit NuGet de `Healthy.Mobile` dans le job `mobile` (`nuget-Mobile.json`, `check-audit.sh`) | `dotnet list … --vulnerable` local : aucune vulnérabilité ; mutation `Newtonsoft.Json` 9.0.1 : `check-audit.sh` code 1, retirée |
| REV-10-002 | Fait | Seuils `backoffice` 87/75, `shared` 93/90, `patient-web` et `pro-portal` 91/100 | Quatre `ng test --coverage` verts ; mutation (lignes 92) : échec |
| REV-10-003 | Fait | Script étendu (`.ts`, `.html`, `.xaml`, `.csproj`, couleurs nommées et fonctionnelles), appelé pour `Healthy.Mobile/src` dans le job `mobile` | Trois mutations de la revue (et `oklch`) en code 1 puis retirées ; code 0 sur l'état livré |
| REV-10-004 | Fait (option A) | `dist/maui/HealthyBrand.props` (`HyBrandPrimary`), importé par `build/Maui.props`, `Color="$(HyBrandPrimary)"` | `git grep "#1E5C3A" -- Healthy.Mobile` vide ; builds Release Patient et Pro verts ; `npm run check` 58/58 |
| REV-10-005 | Fait | `ErrorCatalogSyncTests` ; `errors.common.unauthenticated` ajouté (web et `.resx`) | Rouge (2 échecs) puis vert (41 tests) ; mutation d'un mot de `en.json` : échec |
| REV-10-006 | Fait (ensemble iOS abaissé, décision de l'utilisateur du 04/12/2026) | Image `macos-26`, ensemble iOS **10.0.401** (.NET for iOS 26.5.10318), `xcode-select` sur Xcode 26.6, affichage des versions ; Android inchangé (10.0.404) ; sources consignées | Ensemble 10.0.404 exigeait Xcode 27.2, absent des images ; manifeste MAUI 10.0.20 compatible avec `Microsoft.Maui.Controls` 10.0.110 (minimum 10.0.0) ; premier déclenchement à constater |
| REV-10-007 | Fait | « Install Android SDK dependencies » avant `dotnet format` ; clé de cache `nuget-mobile-…` | Non vérifiable localement : à constater sur la PR |
| REV-10-008 | Fait | `COVERAGE_FILE_FILTERS` (défaut `-*Migrations*`), fixée au client Kiota dans le job `mobile` | `reportgenerator` aux mêmes arguments : `Mobile.Core` 96,7 % ; fichier factice back-end compté (50 % sur 2 lignes, contre 100 % sur 1 ligne avec l'ancien filtre) |
| REV-10-009 | Fait | `ignore` de `Microsoft.Maui.Controls` (2 entrées), entrées `npm` et `pip` de la charte, procédure dans le README mobile | YAML relu (PyYAML) ; « Dependency graph » à constater sur la PR |
| REV-10-010 | Fait | `CLAUDE.md`, `FRONTEND_ARCHITECTURE.md`, README de la charte, `README.md`, `CHAINE_CI_CD.md` | `git grep` de la revue : seules des mentions historiques subsistent |
| REV-10-011 | Fait | Note (état constaté, écart 2 de la Task 8, décisions, décomptes) et CT-10-001 du cahier | Décomptes 135 / 176 / 10 / 11 (332) égaux aux `ng test` |
| REV-10-012 | Fait | Deux chemins retirés de la note | `git grep -F` du chemin de profil utilisateur : vide |
| REV-10-013 | Reporté | Écarté ; reporté au plan de l'itération 11 | Limite 12 de la note |
| REV-10-014 | Fait (partie retenue) | Trois tests de `api.spec.ts` renommés `Given_…_When_…_Then_…` | `ng test shared` : 135 tests |
