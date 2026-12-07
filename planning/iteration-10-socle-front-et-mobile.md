# Iteration 10 - Socle front et mobile

**Goal:** Les interfaces de la plateforme disposent de leur socle : un workspace Angular `Healthy.Web` à trois applications (back-office repris du Dashboard, web patient et portail pro en squelettes) et une solution `Healthy.Mobile` à deux applications MAUI (Patient, Pro), toutes à la charte Vitalité, avec des clients d'API générés depuis `openapi.yaml` et une CI qui construit, teste et contrôle chacune d'elles.
**Architecture:** Couche « applications clientes » de l'[architecture](../docs/cadrage/HEALTHY-Architecture.md) § 3 (décision C6) et décision C12 (le Dashboard devient `projects/backoffice`). Aucune route, aucun événement, aucun service back-end n'est ajouté : les squelettes n'appellent encore aucune opération du contrat (premières routes à l'itération 11) ; l'authentification des nouvelles applications arrive avec les realms de l'itération 11.
**Tech Stack:** Angular 22.3, Angular Material 22.3, CDK, Transloco, Vitest (jsdom), angular-eslint ; Healthy.DesignSystem (Style Dictionary, sorties SCSS et XAML) ; générateur de client Angular (D5) ; .NET 10, .NET MAUI (Android, iOS), CommunityToolkit.Mvvm, Kiota (D6), xUnit, Shouldly, Moq, NetArchTest ; GitHub Actions (runners Ubuntu, macOS selon H8).
**Reference executable:** `Healthy.Dashboard/` (devient `Healthy.Web/projects/backoffice/`), `Healthy.DesignSystem/`, `.github/workflows/`, `docker-compose.full.yml` ; contrats : [architecture](../docs/cadrage/HEALTHY-Architecture.md) § 3 et 9 ; [DAT](../docs/cadrage/HEALTHY-Architecture-Technique.md) § 13 et 15 ; [guide de conception](../docs/cadrage/HEALTHY-Guide-Conception-Technique.md) parties B, C et D.2 ; [`openapi.yaml`](../docs/api-reference/openapi.yaml) ; [charte Vitalité](../Healthy.DesignSystem/README.md) et [ADR 0003](../docs/adr/0003-charte-graphique-et-jetons-de-design.md) ; [FRONTEND_ARCHITECTURE.md](../docs/FRONTEND_ARCHITECTURE.md).

## Analyse de l'itération 09 et de l'existant

- **Itération 09 close le 04/12/2026** et fusionnée dans `develop` (PR #52, `bf3785b`) : erreurs C11 (`code` stable et `category`), contexte d'établissement (`X-Establishment-Id`, claim `establishments`), idempotence (`Idempotency-Key`), couverture du contrat. Le Dashboard traduit déjà `errors.<code>` (`httpErrorDetail`, Task 8 et REV-09-001).
- **Limite 6 de l'itération 09** : les codes `gateway.*` (502, 504) n'ont pas de clé de traduction dans le Dashboard ; reprise ici (D9). Les limites 5 et 13 (415, 429, 503 sans corps) sont back-end : hors périmètre.
- **Décision C12 non appliquée** : le cadrage prévoyait le passage du Dashboard dans le workspace « dès l'itération 09 » ; le découpage validé l'a placé ici. `Healthy.Dashboard/` est un projet Angular unique (`healthy-dashboard`, Angular 22.3, Material 22.3, Transloco, Vitest, zoneless, OnPush), 280 tests, couverture 86 % des lignes et 73 % des branches (seuils bloquants d'`angular.json`).
- **Charte Vitalité non intégrée** : `styles.scss` utilise encore `mat.theme` (palette verte de Material, police système) et 8 variables `--hd-*` ; 61 couleurs hexadécimales en dur dans les `.scss` ; icônes `material-symbols-outlined`. L'ADR 0003 (« Suite », points 2 à 4) prévoit le contrôle CI de `dist/`, la migration du Dashboard et la création des projets MAUI.
- **Références au chemin `Healthy.Dashboard`** : `ci.yml` (jobs `frontend`, `quality`, `audit`), `images.yml` (composant `dashboard`), `dependabot.yml`, `docker-compose.full.yml` (service `dashboard`), `Healthy.Dashboard/Dockerfile`, `.editorconfig`, `.claude/agents/implementeur.md`, `README.md`, `docs/CHAINE_CI_CD.md`, `docs/FRONTEND_ARCHITECTURE.md`, `docs/SECURITE.md`, `Healthy.DesignSystem/README.md`.
- **Contrat REST** : `openapi.yaml` est en **OpenAPI 3.1** (79 opérations, `x-service` sur 8 services dont 3 à créer) ; aucun client n'en est généré. Deux schémas de sécurité OAuth2 (`patients`, `professionals`) ; clients Keycloak cibles `healthy-patient-web`, `healthy-pro-web`, `healthy-backoffice`, `healthy-patient-mobile`, `healthy-pro-mobile` (DAT § 4), créés à l'itération 11.
- **Mobile** : aucun projet MAUI dans le dépôt ; les XAML de `Healthy.DesignSystem/dist/maui/` n'ont jamais été compilés ; la police d'icônes MAUI n'est pas choisie (README de la charte, point 4). Sur le poste de développement, **aucune charge de travail .NET n'est installée** (`dotnet workload list` vide, SDK 10.0.403).
- **Budget mobile** (guide C.2, DAT § 15) : démarrage à froid < 4 s, APK < 40 Mo, mémoire < 200 Mo, « à mesurer dès la première itération mobile » sur un Android d'entrée de gamme réel.

## Objectif

Livrer le socle des cinq applications clientes, sans fonctionnalité métier nouvelle : le back-office fonctionne comme avant dans le workspace et à la charte Vitalité ; les quatre nouvelles applications démarrent, portent la charte et la marque Seneya, et compilent avec les clients d'API générés ; la CI garantit que charte, contrat et clients restent synchronisés.

## Périmètre

**Inclus :** contrôle CI de `Healthy.DesignSystem/dist` ; workspace `Healthy.Web` (déplacement du Dashboard avec son historique, bibliothèques partagées `shared`, applications `patient-web` et `pro-portal` en squelettes) ; thème Vitalité, icônes arrondies et mode sombre du back-office ; client Angular généré ; solution `Healthy.Mobile` (Core, UI, Patient, Pro, tests) ; client .NET généré ; jobs CI Angular et MAUI ; mesure de référence du budget Android ; documentation.

**Exclus :** authentification des applications nouvelles (realms, clients Keycloak, `WebAuthenticator`, PKCE mobile : itération 11) ; sélecteur d'établissement dans la coque du portail pro (alimenté par le claim `establishments` : itération 11, seul le service et l'intercepteur sont livrés ici) ; tout écran métier (itérations 12 et suivantes) ; stockage local SQLite/SQLCipher et file de synchronisation (première itération qui en a besoin : 13 pour les proches et le profil, 16 pour la lecture hors connexion) ; images Docker et déploiement de `patient-web` et `pro-portal` (itération 13, environnement de recette) ; signature des applications et publication sur les stores (itération 20) ; statuts 415, 429 et 503 sans corps (limite de l'itération 09, back-end).

### Choix de cadrage

| N° | Décision | Justification |
| --- | --- | --- |
| D1 | Le Dashboard est **déplacé** par `git mv Healthy.Dashboard Healthy.Web/projects/backoffice` (historique conservé), puis le workspace est construit autour : un seul `package.json` et un seul `package-lock.json` à la racine de `Healthy.Web`, un `angular.json` à plusieurs projets, une configuration ESLint commune. Le nom de projet devient `backoffice` (sortie `dist/backoffice`). Lot de déplacement **sans aucun changement de comportement ni d'apparence** (point d'arrêt 1), avant le thème. | Séparer le déplacement (mécanique, vérifié par les 280 tests existants) du changement visuel rend chaque lot relisible. Alternative écartée : workspace créé à côté et fusion ultérieure (C12, double maintenance). |
| D2 | Bibliothèques partagées dans `projects/shared`, **consommées depuis les sources** par des alias TypeScript (`@healthy/shared/http`, `/i18n`, `/auth`, `/ui`, `/establishment`, `/api`), sans construction `ng-packagr` ni publication npm. Y migrent depuis le back-office : intercepteurs HTTP, `httpErrorDetail`, identifiant de corrélation, configuration Transloco, service d'authentification (paramétré par application : URL, realm, client), composants d'interface génériques (`confirm-dialog`, `notification-snack`, `breadcrumb`, paginateur traduit). Les politiques et rôles du back-office restent dans `backoffice`. Une règle ESLint (`no-restricted-imports`) interdit à une application d'importer une autre application, et à `shared` d'importer une application. | Le constructeur d'applications d'Angular compile les sources partagées sans étape intermédiaire ; pas de version à gérer entre bibliothèques d'un même dépôt. Une bibliothèque construite ne se justifie que si elle est publiée. |
| D3 | Thème : `hy.theme($density)` de Healthy.DesignSystem dans les trois applications : `-1` et `data-density="compact"` pour `backoffice` et `pro-portal`, `0` pour `patient-web` (cibles de 48 px, guide B.2). Les variables `--hd-*` du back-office sont remplacées par les rôles `--hy-*` (sans étape d'alias) ; les icônes passent à `material-symbols-rounded` ; le **mode sombre suit la préférence du système** (`prefers-color-scheme`, rôles sombres des jetons), sans bascule manuelle au MVP. | Charte appliquée en une fois au back-office (ADR 0003, « Conséquences ») ; une bascule manuelle ajouterait un état persistant sans besoin exprimé. |
| D4 | Aucune couleur en dur dans les feuilles de style de `Healthy.Web/projects` : vérifiée en CI par un script (`.github/scripts/check-hardcoded-colors.sh` : hexadécimal, `rgb(`, `hsl(` dans les `.scss` et `.css`, hors `Healthy.DesignSystem`), avec une liste d'exceptions motivées vide au départ. | Règle de `CLAUDE.md` (« jamais une couleur en dur ») rendue exécutable ; un `stylelint` complet est disproportionné pour une seule règle. |
| D5 | Client Angular : **`ng-openapi-gen`** (MIT, sans JVM, fonctions et modèles typés pour `HttpClient`), généré dans `projects/shared/api/src/generated/` par `npm run generate:api`, **code généré versionné** et vérifié en CI (`git diff --exit-code` après régénération). Le Step 1 de la Task 7 vérifie qu'il traite l'OpenAPI 3.1 du contrat (79 opérations, types `null` en union) ; sinon repli sur **`@hey-api/openapi-ts`** (MIT), consigné dans la note. | Guide B.2 (« `ng-openapi-gen` ou équivalent sous licence libre », aucun type d'API écrit à la main). Versionner le code généré rend chaque changement de contrat visible en revue et évite le générateur dans l'image Docker, comme `Healthy.DesignSystem/dist`. `openapi-generator` est écarté (JVM). |
| D6 | Client .NET : **Kiota** (MIT, outil local `Microsoft.OpenApi.Kiota` ajouté à `.config/dotnet-tools.json`, bibliothèques `Microsoft.Kiota.*` au CPM), généré dans `Healthy.Mobile.Core/Api/Generated/`, versionné et vérifié en CI comme D5. Repli sur **NSwag** (MIT) si Kiota ne traite pas le contrat, consigné dans la note. Les erreurs problem+json sont désérialisées en un type `ApiProblem` (`Code`, `Category`, `Detail`, `CorrelationId`, `Errors`) pour décider sur le `code` stable (guide C.2). | Kiota s'appuie sur OpenAPI.NET, qui lit la version 3.1 ; même règle de versionnement que D5. |
| D7 | Solution `Healthy.Mobile/Healthy.Mobile.slnx` **hors de `healthy.slnx`** : `Healthy.Mobile.Core` (`net10.0`, sans dépendance MAUI), `Healthy.Mobile.UI` (bibliothèque MAUI : dictionnaires de la charte, polices, contrôles communs), `Healthy.Mobile.Patient` et `Healthy.Mobile.Pro` (cibles `net10.0-android` et `net10.0-ios`), `tests/Healthy.Mobile.Core.Tests` et `tests/Healthy.Mobile.ArchitectureTests`. Cibles Android minimales : API 26 (Android 8.0). | `dotnet build healthy.slnx` ne doit pas exiger la charge de travail MAUI sur les postes et runners back-end. Android 8 couvre le parc d'entrée de gamme visé (GEO-007) sans compatibilité ancienne coûteuse. |
| D8 | Ressources de la charte dans `Healthy.Mobile.UI` : `dist/maui/*.xaml` et `fonts/maui/*.ttf` **liés par une cible MSBuild** depuis `Healthy.DesignSystem` (éléments `MauiXaml` et `MauiFont` avec `Link`), jamais copiés à la main ; icônes par la police **Material Symbols Rounded** en TTF (instance statique (FILL 0, wght 400, GRAD 0, opsz 24) de la police variable du dépôt `google/material-design-icons`, Apache-2.0, produite par `Healthy.DesignSystem/scripts/material-symbols-instance.py`), ajoutée à `Healthy.DesignSystem/fonts/maui/` avec sa licence ; icône d'application et écran de démarrage depuis `assets/logos/seneya-icone-app-*.svg`. | Guide C.2 et README de la charte (points 1 à 4) ; une seule source de la charte pour le web et le mobile. |
| D9 | Traductions : les clés `errors.gateway.upstream_unavailable` et `errors.gateway.upstream_timeout` sont ajoutées (`fr`, `en`) dans `shared/i18n` (limite 6 de l'itération 09). Le mobile utilise des fichiers `.resx` (`fr` par défaut, `en`), y compris les messages `errors.<code>` de base (`common.*`, `auth.*`, `gateway.*`). | Même catalogue de codes sur toutes les surfaces. |
| D10 | Établissement actif côté web : `ActiveEstablishmentService` (signal, persistance en `sessionStorage`) et `establishmentInterceptor` dans `shared/establishment`, qui ajoute `X-Establishment-Id` aux requêtes vers la Gateway quand un établissement est actif. Branché dans `pro-portal` seulement ; le sélecteur arrive à l'itération 11. | Guide B.2 ; le mécanisme est testable sans le claim. |
| D11 | CI : le job `frontend` devient `web` (répertoire `Healthy.Web`, construction des trois applications, tests et couverture par projet, contrôle du client généré, contrôle des couleurs) ; `quality` et `audit` pointent sur `Healthy.Web` ; nouveau job `design-system` (`npm ci && npm run check`, puis `git diff --exit-code Healthy.DesignSystem/dist`) ; nouveau job `mobile` sur Ubuntu (charge de travail `maui-android`, tests de Core et d'architecture, contrôle du client généré, `dotnet format`, construction Release des deux APK, **taille de l'APK publiée dans le résumé du job et comparée au budget de 40 Mo** : avertissement au-delà, non bloquant à cette itération) ; job `mobile-ios` selon D12. Les nouveaux checks obligatoires de `develop` sont à déclarer par l'utilisateur. | DAT § 13 (jobs Angular workspace, MAUI Android, MAUI iOS). Le budget devient bloquant quand une mesure réelle l'a validé (itération 19, durcissement). |
| D12 | **H8, compilation iOS** (validé par l'utilisateur le 04/12/2026) : job `mobile-ios` sur `macos-latest`, construction **non signée** (`-p:EnableCodeSigning=false`) des deux applications, déclenché par `workflow_dispatch` et une fois par semaine (`schedule`), **non obligatoire** sur les PR (minutes macOS facturées dix fois sur un dépôt privé). La signature et le compte Apple Developer restent à décider avant l'itération 20. | iOS est MUST (H8) : il faut prouver tôt que le code compile pour iOS, sans payer un runner macOS à chaque PR. |
| D13 | Image Docker : seul le back-office a une image (`Healthy.Web/projects/backoffice/Dockerfile`, contexte racine, copie de `Healthy.DesignSystem/` avant `ng build`) ; composant `images.yml`, service compose et image renommés `backoffice` (`healthy-backoffice`). Ports de développement : `backoffice` 4200, `patient-web` 4201, `pro-portal` 4202. | Aucune image n'est encore déployée (environnement de recette à l'itération 13) : le renommage est sans coût maintenant. |
| D14 | Couverture : `backoffice` garde ses seuils (86 % lignes, 73 % branches) ; `shared`, `patient-web` et `pro-portal` reçoivent un seuil égal à la valeur mesurée à leur création, arrondie à l'entier inférieur (cliquet, jamais à la baisse) ; `Healthy.Mobile.Core` entre dans `.github/coverage-thresholds.json` selon la même règle. | Règle du cliquet de `CLAUDE.md`. Les tests déplacés vers `shared` ne doivent pas faire baisser `backoffice` sous son seuil sans justification écrite. |

## Livrables

| Livrable | Chemin cible | Résultat attendu |
| --- | --- | --- |
| Note et cahier de recette | `docs/realisation/implementation-notes/iteration-10.md`, `docs/realisation/recette/iteration-10.md` | Trace et CT-10-001 à 012 |
| Contrôle de la charte | `.github/workflows/ci.yml` (job `design-system`), `Healthy.DesignSystem/fonts/maui/` (Material Symbols Rounded) | `dist/` toujours à jour (D8, D11) |
| Workspace web | `Healthy.Web/` (`angular.json`, `package.json`, `eslint.config.js`, `tsconfig*.json`, `README.md`), `projects/backoffice/`, `projects/shared/`, `projects/patient-web/`, `projects/pro-portal/` | D1 à D5, D9, D10, D13, D14 |
| Client Angular généré | `Healthy.Web/projects/shared/api/` | D5 |
| Solution mobile | `Healthy.Mobile/` (Core, UI, Patient, Pro, tests, `README.md`) | D6 à D9 |
| CI | `.github/workflows/ci.yml`, `images.yml`, `dependabot.yml`, `.github/scripts/check-hardcoded-colors.sh`, `.github/coverage-thresholds.json` | D11, D12 |
| Documentation | `README.md`, `CLAUDE.md`, `docs/FRONTEND_ARCHITECTURE.md`, `docs/CHAINE_CI_CD.md`, `Healthy.DesignSystem/README.md`, ADR 0003 (suite), guide de conception (écarts) | Alignée sur le réalisé |

## Tâches principales

### Task 1: Initialiser la trace de réalisation de l'itération 10

**Files:**
- Create: `docs/realisation/implementation-notes/iteration-10.md`
- Modify: `docs/realisation/README.md` (section « Iteration 10 - Socle front et mobile » : contrats ci-dessus ; ligne de l'itération 09 du tableau de statut mise à jour : close le 04/12/2026)

- [x] **Step 1:** créer la branche `iteration/10_socle_front_mobile` depuis `develop` à jour (`bf3785b` ou suivant) ; consigner la référence de base (`git rev-parse HEAD`).
- [x] **Step 2:** créer la note (canevas du skill : décisions D1 à D14, validations attendues, prérequis du poste : charge de travail MAUI, SDK Android, JDK, émulateur ou appareil).

### Task 2: Rédiger le cahier de recette

**Files:** Create: `docs/realisation/recette/iteration-10.md`

- [x] **Step 1:** cas de test dérivés des critères d'acceptation :

| CT | Objet | Type |
| --- | --- | --- |
| CT-10-001 | Le back-office, déplacé dans le workspace, se construit, passe ses tests et son lint, et fonctionne comme avant (parcours patients, personnel, administration ; connexion Keycloak) | Auto (CI `web`) + Manuel (pile complète) |
| CT-10-002 | Le back-office porte la charte Vitalité : couleurs, polices Lexend et Atkinson, densité compacte, icônes arrondies, mode sombre selon le système ; nouvelles captures de référence | Manuel |
| CT-10-003 | Une couleur en dur ajoutée dans une feuille de style de `Healthy.Web/projects` fait échouer la CI | Auto (script, essai par mutation consigné) |
| CT-10-004 | Un jeton modifié dans `Healthy.DesignSystem/tokens` sans régénération de `dist/` fait échouer la CI | Auto (job `design-system`, essai par mutation consigné) |
| CT-10-005 | `patient-web` et `pro-portal` démarrent, affichent la coque Seneya (logo, densité propre à chacun), changent de langue (fr, en), affichent une page 404 traduite | Auto (Vitest) + Manuel (navigateur) |
| CT-10-006 | Erreurs : un problem+json `gateway.upstream_unavailable` affiche le message traduit ; un code inconnu retombe sur le message par statut | Auto (Vitest) + Manuel (back-office, Gateway sans service amont) |
| CT-10-007 | `pro-portal` ajoute `X-Establishment-Id` quand un établissement est actif, et seulement vers la Gateway | Auto (Vitest) |
| CT-10-008 | Une opération modifiée dans `openapi.yaml` sans régénération des clients fait échouer la CI (web et mobile) | Auto (CI, essai par mutation consigné) |
| CT-10-009 | Client .NET : une réponse problem+json est lue en `ApiProblem` avec son `code` ; les règles d'architecture du mobile sont actives | Auto (`Healthy.Mobile.Core.Tests`, `Healthy.Mobile.ArchitectureTests`) |
| CT-10-010 | Les applications Patient et Pro s'installent sur Android (émulateur puis appareil), affichent la coque Shell à la charte (polices, couleurs, icônes, icône d'application et écran de démarrage Seneya), en clair et en sombre | Manuel |
| CT-10-011 | Mesure de référence sur un Android d'entrée de gamme réel : taille de l'APK, démarrage à froid, mémoire, pour les deux applications | Manuel (valeurs consignées, non bloquant) |
| CT-10-012 | Les deux applications compilent pour iOS (selon D12) | Auto (job `mobile-ios`) |

### Task 3: Contrôler la charte en CI et compléter les polices MAUI (D8, D11)

**Files:**
- Modify: `.github/workflows/ci.yml` (job `design-system`)
- Create: `Healthy.DesignSystem/fonts/maui/MaterialSymbolsRounded.ttf` et sa licence (`fonts/maui/LICENSE-MaterialSymbols.txt`)
- Modify: `Healthy.DesignSystem/README.md` (point 4 de l'intégration MAUI tranché), ADR 0003 (« Suite », point 2 fait)

- [x] **Step 1:** job `design-system` : `actions/setup-node` (Node 24, cache sur `Healthy.DesignSystem/package-lock.json`), `npm ci`, `npm run check`, `git diff --exit-code -- Healthy.DesignSystem/dist`.
- [x] **Step 2:** ajouter la police Material Symbols Rounded (instance statique de la police variable, TTF, Apache-2.0, version et somme SHA-256 consignées dans la note) ; vérifier que `.gitleaks.toml` et `semgrep` ne la signalent pas.
- [x] **Step 3: Vérifier**
```
cd Healthy.DesignSystem && npm ci && npm run check && git diff --exit-code -- dist
```
Expected: vert ; essai par mutation (CT-10-004) : modifier une valeur de `tokens/` sans `npm run build` → `npm run check` ou `git diff` en échec ; mutation retirée et consignée.

### Task 4: Créer le workspace `Healthy.Web` et y déplacer le Dashboard (D1, D13)

**Files:**
- Move: `Healthy.Dashboard/` → `Healthy.Web/projects/backoffice/` (`git mv`, sans `node_modules`, `dist`, `coverage`)
- Create: `Healthy.Web/angular.json`, `package.json`, `package-lock.json`, `tsconfig.json`, `eslint.config.js`, `.gitignore`, `README.md` (déplacés depuis le Dashboard et adaptés)
- Modify: `Healthy.Web/projects/backoffice/Dockerfile` (chemins, sortie `dist/backoffice`), `docker-compose.full.yml` (service `backoffice`), `.github/workflows/ci.yml` (`frontend` → `web`, `quality`, `audit`), `images.yml` (composant `backoffice`), `.github/dependabot.yml`, `.editorconfig`, `.claude/agents/implementeur.md`

- [x] **Step 1:** déplacer par `git mv` ; remonter `package.json`, `package-lock.json`, `angular.json`, `eslint.config.js` et les `tsconfig` à la racine du workspace ; `angular.json` : projet `backoffice` (`root: projects/backoffice`, `sourceRoot: projects/backoffice/src`, sortie `dist/backoffice`, seuils de couverture inchangés), `newProjectRoot: projects`.
- [x] **Step 2:** adapter le `Dockerfile` (contexte : racine du dépôt), le compose, les workflows, Dependabot et les autres références ; `git grep -n "Healthy.Dashboard"` ne renvoie plus que l'historique (`CHANGELOG.md`, `docs/realisation/`, `planning/`, `docs/PLAN_DE_TRAVAIL.md`).
- [x] **Step 3:** aucun changement de comportement ni d'apparence : aucune ligne de `src/` modifiée hors chemins d'import cassés par le déplacement.
- [x] **Step 4: Vérifier**
```
cd Healthy.Web && npm ci && npx ng build backoffice && npx ng test backoffice --watch=false --coverage && npx ng lint backoffice
docker compose -f docker-compose.yml -f docker-compose.full.yml up -d --build   # sous WSL ; back-office sur http://localhost:4200
```
Expected: 280 tests verts, couverture au-dessus des seuils, lint propre, image construite, back-office fonctionnel (CT-10-001, volet automatique).

> **Point d'arrêt 1** (tâches 1 à 4) : trace, recette, contrôle de la charte, workspace et déplacement du Dashboard sans changement visible.

### Task 5: Extraire les bibliothèques partagées (D2, D9, D10)

**Files:**
- Create: `Healthy.Web/projects/shared/{http,i18n,auth,ui,establishment}/` (fichiers `index.ts` publics), alias `@healthy/shared/*` dans `tsconfig.json`, projet `shared` dans `angular.json` (tests et lint)
- Move: depuis `projects/backoffice/src/app/core/http/`, `core/i18n/`, `core/auth/auth.service.ts`, `shared/ui/` (avec leurs tests)
- Modify: `eslint.config.js` (`no-restricted-imports` selon D2), `public/i18n/{fr,en}.json` (clés `errors.gateway.*`, partagées entre applications)
- Test: tests déplacés ; nouveaux tests de `ActiveEstablishmentService`, `establishmentInterceptor` et de la règle d'import (fichier de test qui importe une application depuis `shared` : lint rouge)

- [x] **Step 1:** tests rouges : `errors.gateway.upstream_unavailable` traduit (CT-10-006) ; intercepteur d'établissement : en-tête ajouté si actif et URL de la Gateway, absent sinon, absent vers une autre origine (CT-10-007).
- [x] **Step 2:** déplacer les sources et leurs tests (`git mv`), paramétrer l'authentification par un jeton d'injection (`AUTH_CONFIG` : URL Keycloak, realm, client) fourni par chaque application ; implémenter D10.
- [x] **Step 3: Vérifier**
```
cd Healthy.Web && npx ng test shared --watch=false --coverage && npx ng test backoffice --watch=false --coverage && npx ng lint
```
Expected: verts ; nombre total de tests ≥ 280 + nouveaux ; seuils de `backoffice` tenus (sinon justification écrite dans la note) ; seuil de `shared` fixé selon D14.

### Task 6: Appliquer la charte Vitalité au back-office (D3, D4)

**Files:**
- Modify: `Healthy.Web/angular.json` (styles `../Healthy.DesignSystem/dist/css/healthy-tokens.css`, assets `../Healthy.DesignSystem/fonts/web` → `fonts/`, cibles `build` et `test`), `projects/backoffice/src/styles.scss` (`hy.theme($density: -1)`), `index.html` (`data-density="compact"`), toutes les feuilles de style du back-office (`--hd-*` → `--hy-*`, couleurs en dur → rôles), `MAT_ICON_DEFAULT_OPTIONS` (`material-symbols-rounded`), logo Seneya dans la coque (`assets/logos/seneya-logo.svg`, `seneya-logo-inverse.svg` en sombre)
- Create: `.github/scripts/check-hardcoded-colors.sh` (D4), appelé par le job `web`

- [x] **Step 1:** intégrer le thème selon le README de la charte (« Intégration dans Angular », points 1 à 4) ; si la CLI refuse une entrée hors du workspace, copier par un script `prebuild` (consigné dans la note).
- [x] **Step 2:** remplacer les 8 variables `--hd-*` et les 61 couleurs en dur ; mode sombre par `prefers-color-scheme`.
- [x] **Step 3:** script D4 et essai par mutation (CT-10-003) consigné.
- [x] **Step 4: Vérifier**
```
cd Healthy.Web && npx ng build backoffice && npx ng test backoffice --watch=false --coverage && npx ng lint
bash .github/scripts/check-hardcoded-colors.sh Healthy.Web/projects
```
Expected: verts ; aucune couleur en dur ; captures avant et après jointes à la note (clair et sombre) pour CT-10-002.

> **Point d'arrêt 2** (tâches 5 et 6) : bibliothèques partagées, traductions et charte du back-office ; revue visuelle par l'utilisateur.

### Task 7: Générer le client Angular depuis le contrat (D5)

**Files:**
- Create: `Healthy.Web/projects/shared/api/` (`ng-openapi-gen.json`, `src/generated/`, `index.ts`, `api-configuration.provider.ts` : URL de la Gateway depuis `env.js`)
- Modify: `Healthy.Web/package.json` (dépendance de développement, script `generate:api`), `ci.yml` (job `web` : `npm run generate:api && git diff --exit-code -- projects/shared/api/src/generated`)
- Test: `projects/shared/api/src/api.spec.ts` (une opération générée, par exemple `searchDirectory`, appelée avec `HttpTestingController` : méthode, URL, paramètres)

- [x] **Step 1:** essai de génération sur `docs/api-reference/openapi.yaml` : les 79 opérations sont générées et le code compile en mode strict ; sinon appliquer le repli de D5 et le consigner.
- [x] **Step 2:** générer, versionner, brancher la configuration ; les fichiers générés sont exclus du lint et de la couverture.
- [x] **Step 3:** essai par mutation (CT-10-008, volet web) : modifier un paramètre d'une opération dans `openapi.yaml` sans régénérer → contrôle rouge ; mutation retirée et consignée.
- [x] **Step 4: Vérifier**
```
cd Healthy.Web && npm run generate:api && git diff --exit-code -- projects/shared/api/src/generated && npx ng test shared --watch=false
```
Expected: verts, aucun écart.

### Task 8: Créer les squelettes `patient-web` et `pro-portal` (D2, D3, D10, D13, D14)

**Files:**
- Create: `Healthy.Web/projects/patient-web/`, `Healthy.Web/projects/pro-portal/` (par `ng generate application`, puis alignés sur les conventions du back-office : standalone, zoneless, OnPush, Transloco, Vitest) ; pour chacune : coque (en-tête au logo Seneya, pied de page, sélecteur de langue), page d'accueil statique, page 404, `env.js` (URL de la Gateway), traductions `fr` et `en`
- Modify: `angular.json` (ports 4201 et 4202, seuils de couverture), `ci.yml` (job `web` : construction, tests, lint des trois applications)

- [x] **Step 1:** tests rouges : la coque s'affiche, la langue change, la route inconnue mène à la page 404, `pro-portal` enregistre l'intercepteur d'établissement et `patient-web` ne l'enregistre pas.
- [x] **Step 2:** implémenter ; densité `0` pour `patient-web` (cibles de 48 px), `-1` et `compact` pour `pro-portal` ; aucune authentification (itération 11).
- [x] **Step 3: Vérifier**
```
cd Healthy.Web && npx ng build patient-web && npx ng build pro-portal && npx ng test patient-web --watch=false --coverage && npx ng test pro-portal --watch=false --coverage && npx ng lint
```
Expected: verts ; seuils fixés selon D14 et consignés.

> **Point d'arrêt 3** (tâches 7 et 8) : client généré et squelettes web.

### Task 9: Créer la solution `Healthy.Mobile` (D6 à D9)

**Files:**
- Create: `Healthy.Mobile/Healthy.Mobile.slnx`, `src/Healthy.Mobile.Core/` (client Kiota dans `Api/Generated/`, `ApiProblem`, gestionnaire HTTP qui ajoute `X-Correlation-Id`, configuration de l'URL de la Gateway), `src/Healthy.Mobile.UI/` (cible MSBuild de liaison des ressources de la charte, `HealthyResources.xaml` qui fusionne les trois dictionnaires dans l'ordre, enregistrement des polices dans une extension `UseHealthyDesignSystem()`), `src/Healthy.Mobile.Patient/` et `src/Healthy.Mobile.Pro/` (`MauiProgram`, `AppShell` avec accueil et paramètres, `MauiIcon` et `MauiSplashScreen` Seneya, `.resx` `fr` et `en`), `tests/Healthy.Mobile.Core.Tests/`, `tests/Healthy.Mobile.ArchitectureTests/`, `README.md`
- Modify: `Directory.Packages.props` (CommunityToolkit.Mvvm, `Microsoft.Kiota.*`, versions MAUI), `.config/dotnet-tools.json` (Kiota)

- [x] **Step 1:** constater les prérequis du poste, **installés par l'utilisateur** avant la tâche (procédure consignée dans la note et le README) : `dotnet workload install maui-android` (et `maui` complet sur macOS) ; SDK Android et JDK selon la documentation MAUI de .NET 10. L'implémenteur ne modifie pas l'environnement global du poste : s'ils manquent, il s'arrête et le signale.
- [x] **Step 2:** essai de génération Kiota sur le contrat ; sinon repli de D6, consigné.
- [x] **Step 3:** tests rouges de Core : `ApiProblem` lu depuis un problem+json (code, catégorie, erreurs de validation, `correlationId`) ; réponse non problem+json → `ApiProblem` générique par statut ; en-tête de corrélation ajouté. Règles d'architecture : Core ne dépend ni de `Microsoft.Maui` ni d'un projet d'application ; Patient et Pro ne se référencent pas ; les ViewModels héritent d'`ObservableObject`.
- [x] **Step 4:** implémenter ; aucune donnée personnelle ni jeton stocké (pas d'authentification à cette itération).
- [x] **Step 5: Vérifier**
```
dotnet test Healthy.Mobile/tests/Healthy.Mobile.Core.Tests
dotnet test Healthy.Mobile/tests/Healthy.Mobile.ArchitectureTests
dotnet build Healthy.Mobile/src/Healthy.Mobile.Patient -f net10.0-android -c Release
dotnet build Healthy.Mobile/src/Healthy.Mobile.Pro -f net10.0-android -c Release
dotnet format Healthy.Mobile/Healthy.Mobile.slnx --verify-no-changes
```
Expected: verts ; deux APK produits ; applications installées sur un émulateur (CT-10-010, premier volet).

### Task 10: Brancher la CI mobile (D11, D12, D14)

**Files:**
- Modify: `.github/workflows/ci.yml` (jobs `mobile` et `mobile-ios`), `.github/coverage-thresholds.json` (`Mobile.Core`), `.github/dependabot.yml` (NuGet de `Healthy.Mobile`), `.github/workflows/code-security.yml` si un chemin y est listé

- [x] **Step 1:** job `mobile` (Ubuntu) : `setup-dotnet` par `global.json`, `setup-java` (version requise par MAUI Android), `dotnet workload install maui-android`, tests de Core et d'architecture avec couverture, contrôle du client généré (`dotnet kiota generate` puis `git diff --exit-code`), `dotnet format --verify-no-changes`, construction Release des deux APK, tailles écrites dans `$GITHUB_STEP_SUMMARY` avec un avertissement au-delà de 40 Mo, APK publiés en artefacts (rétention 7 jours). Actions épinglées par SHA de commit complet.
- [x] **Step 2:** job `mobile-ios` selon D12 (`macos-latest`, build non signé, `workflow_dispatch` et `schedule` hebdomadaire, hors checks obligatoires).
- [x] **Step 3:** essai par mutation CT-10-008, volet mobile, consigné.
- [x] **Step 4: Vérifier**
```
git grep -nE "uses: [^@]+@(v[0-9]|main|master)" -- .github/workflows
```
Expected: vide ; jobs `web`, `design-system` et `mobile` verts sur la PR (constat de l'utilisateur), `mobile-ios` vert au premier déclenchement manuel.

> **Point d'arrêt 4** (tâches 9 et 10) : solution mobile et CI mobile.

### Task 11: Documentation, campagne de recette et clôture

**Files:** Modify: `README.md` (structure du dépôt, démarrage du web et du mobile), `CLAUDE.md` (commandes `Healthy.Web` et `Healthy.Mobile`, prérequis MAUI, conventions des clients générés), `docs/FRONTEND_ARCHITECTURE.md` (workspace, bibliothèques partagées, thème), `docs/CHAINE_CI_CD.md` (jobs `web`, `design-system`, `mobile`, `mobile-ios`), `docs/SECURITE.md` (chemins), `Healthy.DesignSystem/README.md` (« intégration réelle faite »), ADR 0003 (« Suite » : points 2 à 4 faits), `docs/cadrage/HEALTHY-Guide-Conception-Technique.md` B.1 et C (écarts éventuels), `docs/realisation/recette/iteration-10.md`, note de réalisation, `planning/README.md` et `docs/realisation/README.md` (statut)

- [x] **Step 1:** documentation alignée sur le réalisé.
- [x] **Step 2:** campagne : cas manuels CT-10-001, 002, 005, 006, 010 et 011 joués par l'utilisateur (appareil Android d'entrée de gamme pour CT-10-011, modèle et version d'Android consignés) ; cas automatisés constatés en CI.
- [x] **Step 3:** compléter « État constaté », « Limites restantes », « Décision de sortie » de la note.
- [x] **Step 4: Vérifier** : CI de la PR verte (`backend`, `integration`, `web`, `design-system`, `mobile`, `quality`, `audit`, `e2e`, `semgrep`, `gitleaks`).

## Dépendances

- Itération 09 close et fusionnée dans `develop` : **faite** (PR #52).
- **Poste de développement** : charge de travail `maui-android`, SDK Android et JDK **installés par l'utilisateur** avant la Task 9 (absents le 04/12/2026) ; émulateur Android ou appareil branché ; Docker sous WSL pour CT-10-001.
- **Appareil Android d'entrée de gamme réel** pour CT-10-010 et CT-10-011, **fourni par l'utilisateur**, qui joue ces cas (modèle et version d'Android consignés).
- **H8** : décision sur le job iOS prise (D12, 04/12/2026) ; signature et compte Apple Developer avant l'itération 20.
- Checks obligatoires de `develop` (nouveaux jobs) : à déclarer par l'utilisateur après la fusion.

## Critères d'acceptation

1. Le back-office vit dans `Healthy.Web/projects/backoffice`, avec son historique git ; ses tests, son lint et son image passent ; il fonctionne comme avant sur la pile complète.
2. Le back-office applique la charte Vitalité (thème, polices, densité compacte, icônes arrondies, mode sombre) ; aucune couleur en dur dans `Healthy.Web/projects`, vérifié en CI.
3. `patient-web` et `pro-portal` démarrent, portent la charte et la marque Seneya, sont traduits (fr, en) et testés ; `pro-portal` transmet l'établissement actif.
4. Les clients Angular et .NET sont générés depuis `openapi.yaml`, versionnés, et la CI échoue s'ils ne correspondent plus au contrat.
5. Les applications MAUI Patient et Pro compilent pour Android (CI) et iOS (selon D12), s'installent sur Android et affichent la charte ; Core lit les erreurs par leur `code` stable.
6. La CI échoue si `Healthy.DesignSystem/dist` n'est pas à jour.
7. La mesure de référence du budget Android est consignée pour les deux applications.
8. Aucun test existant supprimé ou affaibli ; couverture au-dessus du cliquet ; CI verte.

## Tests et validations

```
cd Healthy.DesignSystem && npm ci && npm run check && git diff --exit-code -- dist
cd Healthy.Web && npm ci && npm run generate:api && git diff --exit-code -- projects/shared/api/src/generated
cd Healthy.Web && npx ng build backoffice && npx ng build patient-web && npx ng build pro-portal
cd Healthy.Web && npx ng test <projet> --watch=false --coverage   # shared, backoffice, patient-web, pro-portal
cd Healthy.Web && npx ng lint
bash .github/scripts/check-hardcoded-colors.sh Healthy.Web/projects
dotnet test Healthy.Mobile/tests/Healthy.Mobile.Core.Tests
dotnet test Healthy.Mobile/tests/Healthy.Mobile.ArchitectureTests
dotnet build Healthy.Mobile/src/Healthy.Mobile.Patient -f net10.0-android -c Release
dotnet build Healthy.Mobile/src/Healthy.Mobile.Pro -f net10.0-android -c Release
dotnet format Healthy.Mobile/Healthy.Mobile.slnx --verify-no-changes
docker compose -f docker-compose.yml -f docker-compose.full.yml up -d --build && dotnet test Healthy.E2E/Healthy.E2E.slnx   # sous WSL : non-régression
```

Validation documentaire : `CLAUDE.md`, `README.md`, `FRONTEND_ARCHITECTURE.md`, `CHAINE_CI_CD.md`, README de la charte et ADR 0003 à jour ; note de réalisation complète.

## Risques

| Risque | Impact | Mitigation |
| --- | --- | --- |
| Régression du back-office lors du déplacement ou de l'extraction de `shared` | Élevé | Déplacement sans changement de code (point d'arrêt 1), puis extraction séparée ; 280 tests comme filet ; seuils de couverture inchangés ; CT-10-001 sur la pile complète |
| Générateur incapable de traiter l'OpenAPI 3.1 du contrat | Moyen | Essai en premier step (Tasks 7 et 9), repli désigné (D5, D6) |
| Charge de travail MAUI ou SDK Android instables sous .NET 10 (poste, runner Ubuntu) | Moyen | Versions de la charge de travail consignées ; installation scriptée dans la CI ; documentation de la mise en place du poste |
| Coût ou indisponibilité du runner macOS (dépôt privé) | Moyen | D12 : job iOS hors PR, déclenchement manuel et hebdomadaire |
| Budget Android dépassé dès le squelette (MAUI pèse lourd) | Moyen | Mesure de référence (CT-10-011), taille suivie à chaque PR ; leviers à l'itération 19 : AOT partiel, trimming, suppression des ressources inutiles |
| Police d'icônes (instance statique de Material Symbols Rounded, 1,8 Mo) mal rendue ou trop lourde sur Android ancien | Faible | Vérification sur l'appareil d'entrée de gamme (CT-10-010, 011) ; repli sur des icônes SVG |
| Aspect du back-office changé sans référence de recette | Faible | Captures avant et après jointes (CT-10-002) |
| Code généré volumineux qui alourdit les revues | Faible | Exclusion du lint et de la couverture ; revue limitée au diff de `openapi.yaml` et à la configuration du générateur |

## Décision de sortie

L'itération est close quand les critères 1 à 8 sont remplis, la recette jouée (CT-10-011 consigné même si le budget est dépassé : le dépassement devient une limite restante) et la PR fusionnée avec la CI verte. L'itération 11 (identité) peut alors démarrer : elle s'appuiera sur `shared/auth` (configuration par application), `shared/establishment` (sélecteur à ajouter), les squelettes `patient-web`, `pro-portal` et mobiles (connexion), et les clients générés.

## Exécution proposée

| Point d'arrêt | Tâches | Contenu |
| --- | --- | --- |
| 1 | 1 à 4 | Trace, recette, contrôle de la charte, workspace et déplacement du Dashboard |
| 2 | 5 et 6 | Bibliothèques partagées, charte Vitalité du back-office |
| 3 | 7 et 8 | Client Angular généré, squelettes `patient-web` et `pro-portal` |
| 4 | 9 à 11 | Solution mobile, CI mobile, documentation et recette |

Chaque point d'arrêt : implémenteur neuf (Sonnet), validations unitaires des solutions touchées, intégration et pile complète sous WSL en une passe ; relecteur en contexte vierge (Opus) **une seule fois en fin d'itération** ; message de commit proposé à chaque point d'arrêt (Conventional Commits en anglais, corps `Iteration 10 (tasks x to y)`), commit par l'utilisateur après relecture.

## Historique du plan

| Date | Modification |
| --- | --- |
| 04/12/2026 | Plan rédigé (D1 à D14) |
| 04/12/2026 | Points ouverts tranchés par l'utilisateur : D12 (job iOS sur macOS, manuel et hebdomadaire, non obligatoire), D5 et D6 (code généré versionné et contrôlé en CI), D11 (taille de l'APK en avertissement, bloquante à l'itération 19), prérequis MAUI installés et appareil Android d'entrée de gamme fourni par l'utilisateur |
| 04/12/2026 | D8 : police Material Symbols Rounded livrée en instance statique (FILL 0, wght 400, GRAD 0, opsz 24), produite par un script reproductible, au lieu de la police variable de 15,2 Mo (décision de l'utilisateur) |
| 07/12/2026 | Recette prononcée OK par l'utilisateur. Anomalie ANO-10-001 (icône d'onglet) corrigée. CT-10-012 (premier déclenchement de `mobile-ios.yml`) reporté par l'utilisateur et repris au plan de l'itération 11. Step 4 de la Task 11 (CI de la PR verte) en attente |
| 07/12/2026 | CI de la PR verte, constatée par l'utilisateur : Step 4 de la Task 11 coché. **Itération close** |
