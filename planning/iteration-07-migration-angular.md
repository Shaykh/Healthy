# Iteration 07 - Migration Angular 19 → 22 et remplacement de PrimeNG par Angular Material

**Goal:** Porter le Dashboard d'Angular 19.2 à Angular 22, remplacer les dépendances dépréciées (`@ngneat/transloco`, Karma) et adopter les outils actuels (`@angular/build`, Vitest), **remplacer PrimeNG (licence commerciale à partir de la version 22, D16) par Angular Material + CDK (D17)**, sans régression fonctionnelle (comportement ; l'aspect évolue, D22).
**Architecture:** Aucun changement fonctionnel. Un filet de tests est posé d'abord ; Angular monte une version majeure à la fois via `ng update` (19 → 20 → 21), avec PrimeNG 19 à 21 (MIT) et `angular-eslint` qui suivent ; **PrimeNG est ensuite remplacé par Angular Material sur Angular 21** (ADR 0002, scénario a), puis Angular passe en 22 (Material 22), et la CI reste verte à chaque lot.
**Tech Stack:** Angular 19.2 → 22.3.x, PrimeNG 19 → 21 puis **Angular Material + CDK 21 → 22.x** (PrimeNG, `@primeuix/themes` et `primeicons` retirés ; icônes Material Symbols auto-hébergées), `@ngneat/transloco` 6 → `@jsverse/transloco` 8.x, Karma/Jasmine → Vitest, `@angular-devkit/build-angular` → `@angular/build`, `angular-eslint` 19 → 22, `keycloak-js` 26.2.x, Node.js 24 (poste, CI et image Docker, D8).
**Reference executable:** `Healthy.Dashboard/` ; contrats : `docs/FRONTEND_ARCHITECTURE.md`, `Healthy.Dashboard/README.md`, `docs/SECURITE.md` (gardes RBAC, policies `POL-001` à `POL-006`), `docs/adr/0002-bibliotheque-composants-dashboard.md` (bibliothèque de composants) ; CI : `.github/workflows/ci.yml` (jobs `frontend`, `quality`, `audit`), `.github/audit-exceptions.md`, `.github/dependabot.yml`, `Healthy.Dashboard/Dockerfile`.

## Analyse de l'itération précédente

Itération **indépendante du backend**. Les itérations 00 à 06 sont closes ; la 06 est fusionnée dans `develop` (PR #9). Branche à créer depuis `develop`.

État de départ (constaté le 27/11/2026) :

- Angular 19.2, PrimeNG 19.1, `@primeuix/themes` 2.0, `@ngneat/transloco` 6 (déprécié, importé par 14 fichiers de `src/`), Karma/Jasmine, `angular-eslint` 19.8.1, TypeScript 5.7 ;
- un seul fichier de test (`app.component.spec.ts`, 2 tests) ;
- fonctionnalités Patients et Staff, garde d'authentification et garde de policy, trois intercepteurs (`gatewayBaseUrlInterceptor`, `authBearerInterceptor`, `correlationIdInterceptor`), utilitaire d'erreur `httpErrorDetail` (`http-error.util.ts`, pas d'intercepteur d'erreur) ;
- `RequireStaffMember` déjà présente dans `policies.ts` (itération 03, D6) : 6 policies à couvrir ;
- code déjà en partie moderne : composants standalone (aucun `NgModule`), control flow `@if` / `@for` (31 blocs, aucun `*ngIf` / `*ngFor`), `input()` (aucun `@Input` / `@Output`) ; seule la dépendance à `zone.js` reste (`provideZoneChangeDetection` dans `app.config.ts`, polyfills de `angular.json`) ;
- build de production : avertissement de budget déjà présent (bundle initial 1,17 Mo pour un seuil d'avertissement de 1,10 Mo) ;
- héritage de l'itération 06 :
  - job `frontend` : `npx ng test --watch=false --browsers=ChromeHeadless`, Node 22 ;
  - job `quality` : `ng lint` bloquant (`angular-eslint`, configuration recommandée, aucune règle désactivée) ;
  - job `audit` : `npm audit` bloquant sur High/Critical, **81 avis** d'Angular 19 et de son outillage acceptés temporairement dans `.github/audit-exceptions.md` (15 en dépendance d'exécution à réexaminer le **31/12/2026**, 66 en outillage de build à réexaminer le 31/01/2027) ;
  - image du Dashboard construite par `images.yml` depuis `Healthy.Dashboard/Dockerfile` (`node:22-alpine` épinglé par digest) ;
  - Dependabot : écosystème `npm` sur `/Healthy.Dashboard`, hebdomadaire ;
  - realm Keycloak : un seul utilisateur (`e2e-admin`, rôle `admin`) ; port hôte 8080 occupé sur le poste par un processus étranger au dépôt (constat de l'itération 06).

**Échéance :** à l'origine, passé le 31/12/2026, les 15 exceptions d'exécution ne s'appliquaient plus et le job `audit` échouait sur `develop`. Constat du 27/11/2026 : les 5 exceptions `brace-expansion` restantes concernaient en réalité l'outillage (chaîne `eslint` → `minimatch` 3 → `brace-expansion` 1.1.12, `devDependencies`, absente de l'image nginx) ; leur justification est corrigée et leur réexamen reporté au **31/01/2027** (D19), comme toutes les autres exceptions (21 sur 21 au 31/01/2027) : **l'itération doit être fusionnée avant le 31/01/2027** (et non plus le 31/12/2026).

## Objectif

Réaliser 9.1 à 9.9 et 5.C.3.

## Périmètre

**Inclus :**

- tests unitaires ciblés ;
- recette de référence (avec un utilisateur de recette sans rôle métier dans le realm) ;
- montées 19 → 20 → 21 (Angular, PrimeNG, `angular-eslint`), puis 22 (Angular, Material, `angular-eslint`) ;
- **remplacement de PrimeNG par Angular Material + CDK (D17), sur Angular 21** : composants, thème Material 3, icônes Material Symbols, composants communs (fil d'Ariane, confirmation, notifications), tests des composants écrits, nouvelles captures de référence ;
- Transloco `@jsverse` ;
- `@angular/build` ;
- Vitest ;
- `npm audit` et retrait des exceptions d'audit devenues inutiles ;
- alignement de la CI (jobs `frontend`, `quality`, `audit`), de l'image Docker et de Dependabot ;
- modernisation 9.8 (zoneless) **si validée**.

**Exclus :** nouvelles fonctionnalités (écrans Billing, Appointments… dans le Dashboard) ; refonte visuelle au-delà d'un thème Material 3 proche de la palette actuelle (D22) ; PrimeNG 22 et `@primeuix/themes` 3 (licence commerciale, D16) ; mise à jour de `FRONTEND_ARCHITECTURE.md` et `Healthy.Dashboard/README.md` (itération 08, 8.3.8).

### Choix de cadrage

| ID | Décision | Alternatives | Justification |
| --- | --- | --- | --- |
| D1 | Une version majeure à la fois, chaque étape compilée, testée, lintée et recettée, avec un commit par étape | Saut direct en 22 | `ng update` ne gère qu'un saut de version majeure ; retour arrière simple |
| D2 | Tests du filet écrits avec Jasmine en se limitant à `TestBed` / `HttpTestingController` ; doublures écrites en **faux objets simples** (classes ou littéraux), sans `jasmine.createSpyObj` ni `spyOn` sauf nécessité consignée | Écrire directement en Vitest | Ils doivent tourner sur Angular 19 avant la migration, puis être portés sous Vitest avec un minimum de réécriture |
| D3 | Recette de référence avec captures d'écran **avant** la première montée | – | Comparaison visuelle (thème PrimeNG) |
| D4 | Vitest via le builder officiel `@angular/build:unit-test` et le schematic de migration | Garder Karma ; Jest | Karma est déprécié ; Vitest est l'outil par défaut des nouveaux projets Angular |
| D5 | `@jsverse/transloco` 8.x (même API, imports renommés) | `@angular/localize` | Langue modifiable à l'exécution conservée |
| D6 | Modernisation 9.8 **optionnelle**, décidée au point d'arrêt 7. Le code étant déjà standalone, en control flow et en `input()`, elle se réduit au passage **zoneless** | Systématique | Bénéfice réel, mais risque de régression ; **Tranchée par l'utilisateur le 27/11/2026 (point d'arrêt 7) : oui au passage en zoneless ; Task 9 Step 2 réalisée au point d'arrêt 8.** |
| D7 | `keycloak-js` utilisé directement (pas de `keycloak-angular`) | `keycloak-angular` | Aucune dépendance nouvelle sans besoin |
| D8 | **Node.js 24** partout : jobs `frontend`, `quality`, `audit` de `ci.yml` (`node-version: 24`) et `Healthy.Dashboard/Dockerfile` (`node:24-alpine`, épinglé par digest), dès la montée en Angular 20 (Task 3) | Rester en Node 22 (≥ 22.22.3) | Aligné sur le poste (24.22.1) ; Node 22 sort du support actif. Validé par l'utilisateur le 27/11/2026 |
| D9 | Utilisateur de recette **ajouté au realm versionné** `docker/keycloak/realm-healthy.json` : `recette-user`, rôle realm `user` seul, mot de passe de développement `recette-dev-password`, e-mail vérifié et noms renseignés | Création manuelle dans la console | Recette rejouable à l'identique ; E2E à garder verts. Validé par l'utilisateur le 27/11/2026 |
| D10 | Dependabot : `ignore` des montées **majeures** (`version-update:semver-major`) de `@angular/*`, `@angular-devkit/*`, `@schematics/angular`, `primeng`, `@primeuix/themes`, `angular-eslint`, `typescript`, `zone.js` sur l'écosystème `npm` du Dashboard, posé en Task 1 et **retiré à la clôture** (Task 10) | Fermer les PR à la main ; suspendre l'écosystème npm | Évite les PR concurrentes de la migration sans couper les correctifs mineurs. Validé par l'utilisateur le 27/11/2026 |
| D11 | La CI est mise à jour **dans le lot qui la casse** (lint à chaque montée, job `frontend` avec Vitest à la Task 8, Node à la Task 3), jamais reportée à la clôture | Tout aligner en Task 10 | Chaque commit proposé garde les checks `frontend`, `quality` et `audit` verts |
| D12 | Les exceptions d'audit npm (`.github/audit-exceptions.md`) sont retirées dès que l'avis n'apparaît plus ; à la clôture, plus aucune exception npm ne subsiste sans justification nouvelle et datée | Laisser expirer | Une exception inutile masque un futur avis ; échéance du 31/12/2026 |
| D13 | Le critère « build sans avertissement » vise les **dépréciations** ; l'avertissement de budget existant est consigné à chaque étape (taille mesurée) et ne peut être levé en relevant le seuil qu'avec une décision consignée | Relever le seuil sans trace | Le budget dérive avec PrimeNG ; écart visible plutôt que masqué |
| D14 | Seuil de couverture du Dashboard (cliquet de `.github/coverage-thresholds.json`) : **décidé au point d'arrêt 7**, sur la couverture mesurée sous Vitest | Aucun seuil ; seuil imposé d'emblée | Le filet de tests n'existe pas encore ; la mesure précède le seuil ; **Tranchée par l'utilisateur le 27/11/2026 (point d'arrêt 7) : option 1, figer l'existant** (mesure hors `src/app/testing/**`, `src/environments/**` et `*.spec.ts` ; seuil lignes 75 %, plancher branches 52 % = mesures Vitest arrondies à l'entier inférieur ; cliquet ; appliqué dans `angular.json`, bloquant par `ng test --coverage` en CI). **Cliquet relevé à lignes 81, branches 57, puis à lignes 86, branches 73 le 30/11/2026** (validé par l'utilisateur). |
| D16 | PrimeNG 22 passe sous licence commerciale (PrimeUI License, clé obligatoire) : **Task 6 suspendue** ; nouvelle **Task 11** d'étude d'une bibliothèque de composants libre et open source pour remplacer PrimeNG, conclue par un ADR et une décision de l'utilisateur | Licence Community ; licence commerciale ; rester durablement sur PrimeNG 21 | Pas de dépendance commerciale ni de clé dans le Dashboard. Décision de l'utilisateur du 27/11/2026 (D15 est consignée dans la note) |
| D17 | Bibliothèque de composants : **Angular Material + CDK** (MIT, pairs `@angular/core` `^21 \|\| ^22` pour la 21.2.14), conformément à l'ADR 0002 | NG-ZORRO ; Taiga UI ; Spartan UI ; ng-bootstrap ; Clarity ; rester sur PrimeNG 21 | Licence libre sans clé, migration possible sur Angular 21 puis passage en 22 sans changer de bibliothèque, bundle du prototype 667 ko contre 1,14 Mo pour PrimeNG. Décision de l'utilisateur du 27/11/2026 |
| D18 | Scénario **(a)** de l'ADR : remplacement **dans l'itération 07, sur Angular 21**, puis reprise de la Task 6 réduite à la montée Angular 22 (migrations `ng update` du lot suspendu réutilisées, sans PrimeNG 22 ni `@primeuix/themes` 3), puis Tasks 7 à 10 | Itération dédiée (scénario b, Angular 21 + PrimeNG 21 conservés) | Une seule itération ; l'échéance d'audit n'est plus contraignante (D19). Décision de l'utilisateur du 27/11/2026 |
| D19 | Exceptions d'audit `brace-expansion` (5) : justification corrigée (outillage de build, chaîne `eslint` → `minimatch` 3 → `brace-expansion` 1.1.12 constatée par `npm ls`, absent de l'image nginx) et réexamen reporté au **31/01/2027**, comme les autres exceptions d'outillage | Laisser au 31/12/2026 avec une justification inexacte | Les 21 exceptions sont alors toutes au 31/01/2027 ; correctif à examiner en Task 10 (`brace-expansion` ≥ 1.1.21). Décision de l'utilisateur du 27/11/2026 |
| D20 | Icônes : **`mat-icon` avec Material Symbols**, police **auto-hébergée via npm** (`material-symbols`, Apache-2.0 ; aucun CDN externe) ; `primeicons` retiré | `primeicons` 7.0.0 épinglé | Plus aucune dépendance PrimeTek ; `primeicons` 8.x de licence non vérifiée. Décision de l'utilisateur du 27/11/2026 |
| D21 | Notifications : **`MatSnackBar` accepté** (un seul message à la fois, file d'attente) derrière un service d'enveloppe ; changement de comportement par rapport à `p-toast` (messages empilés) consigné et recetté (CT-07-003, 004, 006) | Composant d'empilement maison | Effort réduit ; les erreurs durent 8 s (`life`), la file d'attente allonge l'affichage de plusieurs messages. Décision de l'utilisateur du 27/11/2026 |
| D22 | Aspect : **thème Material 3 proche de la palette actuelle** (thème clair) ; la recette compare le **comportement** (CT-07-001 à 008) ; de **nouvelles captures** prises après la migration de bibliothèque deviennent la référence visuelle pour Angular 22 | Reproduire Aura à l'identique | Material remplace Aura : une comparaison au pixel n'a plus de sens. Décision de l'utilisateur du 27/11/2026 |
| D23 | **Passage en OnPush** : retrait des `ChangeDetectionStrategy.Eager` posés par `ng update` (OnPush par défaut en Angular 22) et réactivation de la règle de lint `prefer-on-push-component-change-detection` | Garder `Eager` et la règle désactivée | Cohérence avec le zoneless (D6) ; 182 tests et lint verts en OnPush (constat du point d'arrêt 6). Décision de l'utilisateur du 27/11/2026 |
| D24 | **ESLint 10 conservé** : `eslint` `~10.15` avec `@eslint/js` `~10.0.1` (choix de l'implémenteur au point d'arrêt 8 ; pas de retour à ESLint 9) | Revenir à ESLint 9 | `angular-eslint` 22.8 et `typescript-eslint` 8.74 acceptent ESLint 10 ; `ng lint` vert. Décision de l'utilisateur du 30/11/2026 |

## Livrables

| Livrable | Chemin cible | Résultat attendu |
| --- | --- | --- |
| Tests unitaires | `Healthy.Dashboard/src/app/**/*.spec.ts` | Guards, intercepteurs, `httpErrorDetail`, services API |
| Recette | `docs/realisation/recette/iteration-07.md` + `docs/realisation/recette/captures/iteration-07/` | Référence puis campagne finale |
| Utilisateur de recette | `docker/keycloak/realm-healthy.json` | `recette-user` (rôle `user`), E2E verts |
| Angular Material | `package.json`, `package-lock.json`, `angular.json`, `src/styles.scss`, `src/app/**` (gabarits, composants, feuilles de style), `src/app/shared/ui/**` | Dashboard sur Material 21 puis 22 ; PrimeNG, `@primeuix/themes` et `primeicons` absents ; composants communs testés ; nouvelles captures de référence |
| Angular 22 | `package.json`, `package-lock.json`, `angular.json`, `tsconfig*.json`, `eslint.config.js`, `src/**` | Build, lint et tests verts |
| ADR | `docs/adr/0002-bibliotheque-composants-dashboard.md` | Décision acceptée le 27/11/2026 |
| Transloco | `src/app/core/i18n/*.ts` et composants | Imports `@jsverse/transloco` |
| Vitest | `angular.json` (cible `test`), `package.json`, `*.spec.ts` | Karma et Jasmine retirés |
| CI et image | `.github/workflows/ci.yml`, `Healthy.Dashboard/Dockerfile`, `.github/dependabot.yml`, `.github/audit-exceptions.md` | Node 24, Vitest en CI, exceptions npm retirées, `ignore` Dependabot posé puis retiré |

## Tâches principales

### Task 1: Initialiser la trace, l'environnement et le cahier de recette de référence (9.1)

**Files:** Create `docs/realisation/implementation-notes/iteration-07.md`, `docs/realisation/recette/iteration-07.md` ; Modify `docs/realisation/README.md`, `docker/keycloak/realm-healthy.json`, `.github/dependabot.yml`

- [x] **Step 1:** Note (base, D1-D14) et section dans le README de réalisation.
- [ ] **Step 2: Environnement de recette.**
  - Libérer le port hôte 8080 (processus étranger au dépôt, constat de l'itération 06) ou consigner le blocage : sans Keycloak, aucun CT ne peut être joué et la recette de référence bloque l'itération.
  - Ajouter `recette-user` au realm (D9). Vérifier que l'E2E reste vert (`Healthy.E2E`, mode Keycloak, sous WSL) ou, à défaut, le constater sur le job `e2e` de la PR.
  - Consigner les versions effectives (Node, npm, Angular CLI).
- [x] **Step 3: Dependabot (D10).** Ajouter le bloc `ignore` sur l'écosystème `npm` de `/Healthy.Dashboard` ; commentaire en tête : « temporaire, itération 07, à retirer à la clôture ».
- [x] **Step 4: Transloco.** Relever les `peerDependencies` de `@jsverse/transloco@8` (`npm view @jsverse/transloco@8 peerDependencies`) et consigner le résultat. S'ils acceptent Angular 19, **la Task 5 est jouée juste après la Task 2** (avant la Task 3) pour séparer le changement de bibliothèque des montées Angular ; sinon, elle reste à sa place.
- [ ] **Step 5:** Cas de test manuels, chacun joué et **capturé sur Angular 19**. Les captures et le jeu des CT sont faits par l'utilisateur (navigateur, connexion Keycloak) ; l'implémenteur prépare le cahier (données, étapes, résultats attendus) et consigne les constats :

  | CT | Cas |
  | --- | --- |
  | CT-07-001 | Connexion Keycloak (PKCE, `e2e-admin`), puis déconnexion |
  | CT-07-002 | Utilisateur sans le rôle requis (`recette-user`, rôle `user`) → page « accès refusé » |
  | CT-07-003 | Patients : liste (pagination, recherche), détail, création, modification, suppression |
  | CT-07-004 | Staff : mêmes actions |
  | CT-07-005 | Changement de langue FR/EN, persistance après rechargement |
  | CT-07-006 | Erreur API (backend arrêté) → message lisible, correlation ID transmis |
  | CT-07-007 | Tableau de bord admin : état de santé de la Gateway |
  | CT-07-008 | Fil d'Ariane et navigation |

### Task 2: Filet de tests unitaires (9.1, 5.C.3)

**Files:** Create les `*.spec.ts` pour :

- `core/auth/{auth.guard,policy.guard,auth.service}.ts` ;
- `core/http/{http-interceptors,correlation-id.service,http-error.util}.ts` ;
- `features/patients/patient-api.service.ts`, `features/staff/staff-api.service.ts` ;
- `core/platform/gateway-health.service.ts`, `core/navigation/breadcrumb.service.ts`.

- [x] **Step 1:** Guards : autorisé, non authentifié (redirection), rôle manquant (accès refusé), un cas par policy de `policies.ts` (6 policies, `RequireStaffMember` comprise). `keycloak-js` remplacé par un faux objet (D2).
- [x] **Step 2:** Intercepteurs (les trois) : `gatewayBaseUrlInterceptor` (URL relative préfixée par `gatewayUrl`, URL absolue inchangée) ; `authBearerInterceptor` (jeton Bearer si connecté, aucun en-tête sinon) ; `correlationIdInterceptor` (en-tête `X-Correlation-ID`). `httpErrorDetail` : réponse `problem+json` (`detail`, `title`, erreurs de validation) transformée en message lisible ; erreur réseau ; erreur sans corps.
- [x] **Step 3:** Services API : URL construite depuis `gatewayUrl`, pagination, mapping.
- [x] **Step 4: Vérifier**
  Run:

  ```powershell
  cd Healthy.Dashboard; npm ci; npm run build; npx ng lint; npx ng test --watch=false --browsers=ChromeHeadless
  ```

  Expected: build OK (avertissement de budget consigné, D13), lint vert, tous les tests verts. Consigner le nombre de tests (référence pour la Task 8).

### Task 3: Angular 20 et Node 24 (9.2)

**Files:** Modify `package.json`, `package-lock.json`, `angular.json`, `eslint.config.js`, `src/**`, `.github/workflows/ci.yml`, `Healthy.Dashboard/Dockerfile`

- [x] **Step 1:** `npx ng update @angular/core@20 @angular/cli@20 angular-eslint@20`, puis relire et consigner les migrations appliquées. Si `ng update` propose la bascule vers `@angular/build`, Vitest ou le mode zoneless : **refuser** à ce stade (Tasks 7, 8 et 9) et le consigner.
- [x] **Step 2:** `npm install primeng@20` ; guide de migration PrimeNG 20 ; `@angular-devkit/build-angular` à la même version majeure.
- [x] **Step 3: Node 24 (D8, D11).** `node-version: 24` dans les jobs `frontend`, `quality` et `audit` de `ci.yml` ; `Healthy.Dashboard/Dockerfile` en `node:24-alpine` épinglé par le digest courant (relevé et consigné).
- [ ] **Step 4: Vérifier** : build, `ng lint`, tests, `docker build -f Healthy.Dashboard/Dockerfile .` (sous WSL), CT-07-001 à 008 comparés aux captures. Retirer de `.github/audit-exceptions.md` les avis npm qui ont disparu (D12). Commit proposé.

### Task 4: Angular 21 (9.3)

- [x] **Step 1:** `npx ng update @angular/core@21 @angular/cli@21 angular-eslint@21`, puis `npm install primeng@21`. Si `ng update` propose `@angular/build`, Vitest ou le mode zoneless : **refuser** à ce stade (Tasks 7 à 9) et le consigner.
- [ ] **Step 2: Vérifier** : comme à la Task 3, Step 4. Commit proposé.

### Task 5: Transloco (9.5)

**Files:** Modify `package.json`, `src/app/core/i18n/*.ts`, fichiers important `@ngneat/transloco` (14 au départ, `app.component.spec.ts` compris)

- [x] **Step 1:**

  ```powershell
  npm uninstall @ngneat/transloco
  npm install @jsverse/transloco@8
  ```

  Remplacer les imports (`git grep -l "@ngneat/transloco" -- Healthy.Dashboard/src`). Ordre : selon le constat de la Task 1, Step 4 ; si `@ngneat/transloco` bloque une montée, avancer cette tâche et le consigner.
- [x] **Step 2: Vérifier** : build, `ng lint`, tests, CT-07-005 ; `git grep "@ngneat/transloco" -- Healthy.Dashboard` vide (hors `package-lock.json` éventuel, à justifier).

### Task 6: Angular 22 (9.4), reprise réduite après la Task 12 (D16, D18)

**Prérequis :** Task 12 terminée et commitée (Dashboard sur Angular Material 21, sans PrimeNG). **Sans PrimeNG 22 ni `@primeuix/themes` 3** (licence commerciale, D16).

**Files:** Modify `package.json`, `package-lock.json`, `angular.json`, `tsconfig.app.json`, `tsconfig.spec.json`, `eslint.config.js`, `src/**` (migrations), `.github/audit-exceptions.md`

- [x] **Step 1: `ng update` Angular 22 et Material 22.** `npx ng update @angular/core@22 @angular/cli@22 angular-eslint@22` (sans `--force` : Material 21 accepte Angular 22), puis `npm install @angular/material@22 @angular/cdk@22`. Refuser `@angular/build`, Vitest et zoneless s'ils sont proposés (Tasks 7 à 9) et le consigner.
- [x] **Step 2: Réutiliser le lot suspendu** (branche locale `wip/07-angular-22-primeng-22`, commit `6006df2`, non poussée) : comparer le résultat de `ng update` à `git diff wip/07-angular-22-primeng-22 -- Healthy.Dashboard/<fichier>` pour les fichiers sans lien avec PrimeNG et reprendre à l'identique : `ChangeDetectionStrategy.Eager` sur les composants (comportement actuel conservé, Angular 22 passe en OnPush par défaut), `withXhr()` dans `provideHttpClient` (app et 4 specs), diagnostics étendus des `tsconfig.app.json` et `tsconfig.spec.json`, `istanbul-lib-instrument`, TypeScript `~6.0.3`, `angular-eslint` `~22.8`, règle `@angular-eslint/prefer-on-push-component-change-detection` désactivée avec son commentaire (écart consigné, à reprendre en Task 9). Rien de PrimeNG (`app.config.ts` avec `providePrimeNG`, gabarits `pTemplate` / `styleClass`, thème `aura-compat`) ne revient. Consigner chaque migration appliquée, proposée ou refusée.
- [ ] **Step 3: Vérifier** (fait : build, lint, tests, `docker build`, audit, rendu ; **reste : CT-07-001 à 008 par l'utilisateur**, après la prise des captures de référence sur `f8ec977`, la recette de la Task 12 n'ayant pas été jouée) : build de production (aucun avertissement de dépréciation ; budget consigné, D13), `ng lint`, tests, `docker build` du Dashboard (WSL), exceptions d'audit npm devenues inutiles retirées (D12), CT-07-001 à 008 par l'utilisateur. Commit proposé.

**Reprise (D16, D18).** Constat du 27/11/2026 : PrimeNG 22.x et `@primeuix/themes` 3.x ne sont plus sous MIT (« PrimeUI License » commerciale, licence Community sous conditions, **clé obligatoire**, bandeau « Invalid PrimeUI License » injecté sans clé). Le lot Angular 22 + PrimeNG 22 réalisé et vérifié est conservé sur la branche locale `wip/07-angular-22-primeng-22` ; la Task 6 est **reprise après la Task 12**, réduite à la montée Angular 22 avec Angular Material 22 (les migrations propres à PrimeNG 22 : sélecteurs en kebab-case, `pTemplate`, `styleClass`, thème `aura-compat`, retrait de `provideAnimationsAsync`, deviennent sans objet).

### Task 11: Étude d'une bibliothèque de composants libre pour remplacer PrimeNG (D16)

**Files:** Create `docs/adr/0002-bibliotheque-composants-dashboard.md` ; Modify `docs/realisation/implementation-notes/iteration-07.md`

- [x] **Step 1: Besoin.** Inventaire des usages de PrimeNG dans `Healthy.Dashboard/src` (constat du 27/11/2026) : `p-button` (28), `p-card` (17), `pInputText` (13), `p-table` (4 : pagination, tri, taille réduite, gabarits de colonnes), `p-toolbar` (2), `p-tag` (2), `p-dialog` (2), `p-confirm-dialog` (2, `ConfirmationService`), `p-toast` (1, `MessageService`), `p-progress-spinner` (1), `p-breadcrumb` (1, `MenuItem`), `providePrimeNG` et thème Aura. Compléter par les comportements attendus (accessibilité, i18n via Transloco, thème clair).
- [x] **Step 2: Candidats.** Au minimum : Angular Material + CDK (MIT), Spartan UI (MIT, sur CDK), NG-ZORRO (MIT), Taiga UI (Apache-2.0), ng-bootstrap (MIT) ; tout autre candidat pertinent trouvé est ajouté. Écarter d'emblée toute bibliothèque sous licence non libre, à double licence avec clé, ou dont la licence a changé récemment sans garantie.
- [x] **Step 3: Critères et grille.** Pour chaque candidat, sources citées (dépôt, `package.json`, `LICENSE`, notes de version) :
  - licence (OSI, sans clé ni télémétrie) et gouvernance (mainteneur, financement, risque de changement de licence) ;
  - compatibilité **Angular 22** constatée (pairs déclarés de la dernière version) et rythme de suivi des versions majeures d'Angular ;
  - couverture des composants du Step 1, en particulier un tableau de données (pagination, tri) et un dialogue de confirmation ;
  - thème et personnalisation, accessibilité (WAI-ARIA, clavier), compatibilité standalone, signaux et zoneless (Task 9) ;
  - taille ajoutée au bundle (budget, D13 : marge actuelle faible) ;
  - maintenance (dernière publication, fréquence, tickets ouverts, téléchargements npm) ;
  - effort de migration estimé (fichiers et gabarits touchés, tests, recette).
- [x] **Step 4: Preuve de faisabilité (facultative).** Si deux candidats restent proches, prototype jetable hors dépôt (ou sur une branche non poussée) d'un écran représentatif (liste Patients : tableau paginé, barre d'outils, dialogue) ; mesure de la taille du bundle. Aucun changement du Dashboard commité dans cette tâche.
- [x] **Step 5: ADR.** Rédiger l'ADR (statut « proposé ») : contexte (changement de licence de PrimeNG 22), options, grille, recommandation, conséquences, et **plan de migration** chiffré : soit dans cette itération (nouvelle tâche à insérer avant la reprise de la Task 6), soit dans une itération dédiée (Angular 21 + PrimeNG 21 MIT conservés d'ici là ; Angular 21 en support LTS jusqu'à mi-2027 environ).
- [x] **Step 6: Point d'arrêt.** Décision de l'utilisateur sur l'ADR (27/11/2026) : Angular Material + CDK, scénario (a), exceptions `brace-expansion` corrigées, `mat-icon` + Material Symbols, `MatSnackBar`, thème Material 3 ; consignée dans la note (D17 à D22) ; lot de la Task 6 conservé sur `wip/07-angular-22-primeng-22` et repris sans PrimeNG 22 ; but, périmètre, critères d'acceptation et exécution de ce plan mis à jour ; ADR 0002 « accepté ».

### Task 12: Remplacement de PrimeNG par Angular Material, sur Angular 21 (D17 à D22)

**Files:** Modify `Healthy.Dashboard/package.json`, `package-lock.json`, `angular.json`, `src/styles.scss`, `src/index.html` (si nécessaire), `src/app/app.config.ts`, les 10 gabarits `.html`, les 11 fichiers `.ts` et les 7 feuilles `.scss` qui touchent PrimeNG (voir l'ADR), `.github/dependabot.yml` ; Create `Healthy.Dashboard/src/app/shared/ui/` (service de notification, service et composant de confirmation, fil d'Ariane, libellés du paginateur) avec leurs `*.spec.ts` ; Modify `docs/realisation/implementation-notes/iteration-07.md`, `docs/realisation/recette/iteration-07.md`

Découpage en commits **verts** (PrimeNG et Material coexistent jusqu'au dernier commit, chaque écran étant migré en entier) :

| Commit | Steps | Contenu |
| --- | --- | --- |
| F | – | Correctif AN-07-04 (fil d'Ariane : clé brute au chargement direct), test rouge puis vert (ajouté au point d'arrêt 5 à la demande de l'utilisateur) |
| C1 | 1 et 2 | Material installé, thème, icônes, composants communs et leurs tests |
| C2 | 3 et 4 | Shell, accès refusé, fil d'Ariane, tableau de bord |
| C3 | 5 | Patients |
| C4 | 6 | Staff |
| C5 | 7 à 9 | Nettoyage, retrait de PrimeNG, tests et vérifications |

- [x] **Step 1: Installation et thème Material 3 (D17, D22).** `npm install @angular/material@21 @angular/cdk@21` (pairs `^21 || ^22`) ; thème clair Material 3 (Sass `mat.theme`) dont la palette primaire reste proche de la palette actuelle (Aura, couleur primaire par défaut) ; variables de thème du Dashboard `--hd-text`, `--hd-text-muted`, `--hd-border`, `--hd-radius`, `--hd-surface`, `--hd-danger`, etc., définies dans `styles.scss` à partir du thème (elles remplaceront les 42 `var(--p-…)`). Vérifier : build, lint, tests verts, aucune régression visuelle bloquante (PrimeNG toujours en place).
- [x] **Step 2: Icônes et composants communs (D20, D21).**
  - Icônes : `npm install @material-symbols/font-400` (Apache-2.0, police **auto-hébergée** de 494 ko à la place des 4 Mo de `material-symbols`, intégrée par `angular.json`, aucun CDN) ; `mat-icon` avec l'ensemble de police ; correspondance des 27 usages `pi pi-*` (liste établie en Step 1 de l'ADR : accueil, actualiser, retour, suppression, édition, recherche, ajout, œil, validation, flèche, utilisateurs, carte d'identité, tableau de bord, connexion, déconnexion, avertissement).
  - `NotificationService` (`src/app/shared/ui`) : enveloppe de `MatSnackBar` avec la forme de `MessageService.add` utilisée aujourd'hui (`severity` `success` / `error`, `summary`, `detail`, `life`), **file d'attente** (un message à la fois, D21), classes de sévérité, `role="status"` / `alert` selon la sévérité.
  - `ConfirmService` + `ConfirmDialogComponent` (`MatDialog`) : mêmes champs que `ConfirmationService.confirm` utilisés aujourd'hui (`message`, `header`, `icon`, bouton d'acceptation dangereux, `accept`), libellés par Transloco, focus et fermeture au clavier.
  - Fil d'Ariane maison (`nav` + `ol`, `aria-label`, `aria-current="page"`, icône d'accueil, `MenuItem` remplacé par un type local).
  - `MatPaginatorIntl` branchée sur Transloco (libellés FR/EN, libellé de plage) et mise à jour au changement de langue.
  - Tests unitaires (D2 : faux objets simples) : file d'attente et durées du `NotificationService`, `ConfirmService` (acceptation, refus), fil d'Ariane (éléments, `aria-current`), libellés du paginateur (FR/EN).
- [x] **Step 3: Shell, accès refusé, fil d'Ariane.** `admin-shell` (boutons de navigation et d'authentification en `mat-button`, `mat-icon`), `access-denied`, `app-breadcrumb`. **`p-toast` reste dans le shell jusqu'à la migration des écrans Patients et Staff** (ils notifient encore par `MessageService`) : son retrait et le branchement du `NotificationService` se font au Step 6. Vérifier : build, lint, tests.
- [x] **Step 4: Tableau de bord.** Cartes (`mat-card`, gabarits d'en-tête), tag d'état de santé (puce ou pastille avec sévérité), spinner (`mat-progress-spinner`), tableau des sondes (`mat-table`, taille compacte), bouton d'actualisation.
- [x] **Step 5: Patients.** Liste : `mat-toolbar` (titre, recherche, bouton), **`mat-table` + `mat-paginator` en pagination serveur** (`length`, `pageSize`, `pageIndex`, options **10 / 20 / 50**, libellé de plage Transloco, indicateur de chargement, état vide), actions par ligne, dialogue de création (`MatDialog`, largeur `min(32rem, 95vw)`) contenant le formulaire (`mat-form-field` + `matInput`) ; détail (cartes, modification, **suppression avec `ConfirmService`**, notifications) ; formulaire. Comportements inchangés : rechargement à la recherche, retour à la première page, messages d'erreur (`httpErrorDetail`), correlation ID.
- [x] **Step 6: Staff.** Même démarche : liste (filtres type et rôle, table serveur paginée 10 / 20 / 50, dialogue de création `min(40rem, 95vw)`), formulaire (spécialités, planning), détail (tableau du planning compact, suppression confirmée). **Retirer `p-toast` du shell** et brancher le `NotificationService` (dernier écran à notifier par `MessageService`).
- [x] **Step 7: Nettoyage des feuilles de style et des sélecteurs.** Remplacer les 42 `var(--p-…)` par les variables `--hd-*` ; supprimer ou remplacer les 4 `::ng-deep` ciblant des classes `.p-*` (bouton de navigation du shell, fil d'Ariane, corps de carte) ; la classe `justify-start`, sans définition dans le dépôt, est supprimée ou définie explicitement (décision consignée) ; `w-full` conservé ou remplacé par du CSS de composant.
- [x] **Step 8: Retrait de PrimeNG.** Désinstaller `primeng`, `@primeuix/themes`, `primeicons` ; retirer `providePrimeNG`, `MessageService` et `ConfirmationService` de `app.config.ts`, la feuille `primeicons.css` d'`angular.json` (cibles `build` et `test`) ; dans `.github/dependabot.yml`, retirer `primeng` et `@primeuix/themes` du bloc `ignore` temporaire (D10) (`@angular/*` couvre déjà `@angular/material` et `@angular/cdk` : pas d'ajout) ; désinstaller aussi `@angular/animations` et retirer `provideAnimationsAsync()` (Angular Material 21 anime par CSS ; écart consigné dans la note). Contrôle : `git grep -inE "primeng|primeicons|@primeuix|p-button|p-table|pTemplate" -- Healthy.Dashboard ':!Healthy.Dashboard/package-lock.json' ':!Healthy.Dashboard/README.md'` vide.
- [x] **Step 9: Vérifier.** `npm ci` ; `npm run build -- --configuration production` (aucun avertissement de dépréciation ; **budget mesuré et consigné (D13)**, attendu autour de 0,8 Mo ; seuil non relevé sans décision consignée) ; `npx ng lint` ; `npx ng test --watch=false --browsers=ChromeHeadless` (au moins 97 tests plus ceux des composants communs) ; `npm audit` (exceptions disparues retirées, D12) ; `docker build -f Healthy.Dashboard/Dockerfile .` (WSL) ; démarrage local constaté (`ng serve` sans erreur console, Keycloak désactivé), sans le présenter comme une recette.
- [ ] **Step 10: Recette (utilisateur).** Prendre les **nouvelles captures de référence** (D22) dans `docs/realisation/recette/captures/iteration-07/` après la migration de bibliothèque ; jouer CT-07-001 à 008 en comparant le **comportement** ; points d'attention : tables serveur (CT-07-003 et 004 : pagination, tailles 10 / 20 / 50, recherche), dialogues de création et de confirmation, **notifications en file d'attente** (D21 ; CT-07-003, 004, 006), langue FR/EN du paginateur (CT-07-005), fil d'Ariane (CT-07-008), accessibilité au clavier.

### Task 7: Builder `@angular/build` (9.6)

**Files:** Modify `angular.json`, `package.json`

- [x] **Step 1:** Remplacer `@angular-devkit/build-angular:{application,dev-server,extract-i18n}` par `@angular/build:*` ; désinstaller `@angular-devkit/build-angular` s'il n'est plus requis (la cible `test` Karma en dépend encore jusqu'à la Task 8 : le constater et le consigner).
- [x] **Step 2: Vérifier** : `npm start`, `npm run build`, `ng lint`, tests.

### Task 8: Vitest (9.7)

**Files:** Modify `angular.json` (cible `test`), `package.json`, `tsconfig.spec.json`, `*.spec.ts`, `.github/workflows/ci.yml` (job `frontend`)

- [x] **Step 1:** Schematic de migration de Karma vers Vitest (sinon : `@angular/build:unit-test` avec `runner: vitest`).
- [x] **Step 2:** Doublures Jasmine restantes → `vi.fn()` ; supprimer `karma*`, `jasmine*` et `@types/jasmine` ; `tsconfig.spec.json` sans le type `jasmine` ; désinstaller `@angular-devkit/build-angular` s'il n'est plus requis.
- [x] **Step 3: CI (D11).** Job `frontend` : remplacer `npx ng test --watch=false --browsers=ChromeHeadless` par `npx ng test --watch=false --coverage` (seuil bloquant, D14), dans le même commit.
- [x] **Step 4: Couverture (D14).** Mesurer la couverture sous Vitest (`npx ng test --watch=false --coverage`) et la consigner ; proposer un seuil au point d'arrêt 7.
- [x] **Step 5: Vérifier** : `npx ng test --watch=false`, avec au moins autant de tests verts qu'en Task 2 ; `ng lint`.

### Task 9: Modernisation optionnelle (9.8, décision D6)

- [x] **Step 1:** État des lieux présenté au point d'arrêt 7 (fait, voir la note : « État des lieux zoneless ») : standalone, control flow et `input()` déjà en place (à reconfirmer après les montées) ; dépendances à `zone.js` (`provideZoneChangeDetection`, polyfills de `build` et `test`, usages de `NgZone` éventuels, composants Angular Material : compatibilité zoneless **non vérifiée**, à contrôler ici) ; composants marqués `ChangeDetectionStrategy.Eager` et règle de lint `prefer-on-push-component-change-detection` désactivée en Task 6 (à reprendre : OnPush ou zoneless).
- [x] **Step 2:** **Validé (D6, 27/11/2026) : à réaliser au point d'arrêt 8.** Passage en zoneless (`provideZonelessChangeDetection()`, retrait de `zone.js` des polyfills et de `package.json`). Les schematics `@angular/core:control-flow`, `signal-input-migration` et `output-migration` ne sont lancés que si l'état des lieux révèle du code à migrer.
- [x] **Step 3: Vérifier** : build, `ng lint`, tests (fait) ; **recette complète à jouer par l'utilisateur** (CT-07-001 à 008, cahier de recette).

### Task 10: Sécurité des dépendances, campagne et clôture (9.9)

**Files:** Modify `.github/audit-exceptions.md`, `.github/dependabot.yml`, `docs/PLAN_DE_TRAVAIL.md`, `planning/README.md`

- [x] **Step 1:** `npm audit --audit-level=high` sans vulnérabilité haute ou critique ; sinon, mettre à jour ou consigner une réserve motivée. Retirer de `.github/audit-exceptions.md` toutes les exceptions npm restantes (D12) ; toute exception maintenue reçoit une justification nouvelle et une date de réexamen.
- [x] **Step 2:** Retirer le bloc `ignore` temporaire de `.github/dependabot.yml` (D10).
- [x] **Step 3:** (checks constatés verts sur la PR par l'utilisateur le 30/11/2026) Contrôler la CI de bout en bout sur la PR : `frontend`, `quality`, `audit`, `e2e` et la construction de l'image Dashboard (`images.yml`) verts.
- [x] **Step 4:** Campagne finale CT-07-001 à 008 (recette prononcée OK par l'utilisateur le 30/11/2026 ; anomalies AN-07-08 à 10 corrigées pendant la campagne), note (état constaté, limites, décision : faits), statuts 9.1 à 9.10 et 5.C.3 (« réalisé, recette à faire » : faits).

## Dépendances

- Node.js `^22.22.3 || ^24.15.0` (poste : 24.22.1, OK) ; Node 24 en CI et dans l'image (D8).
- Keycloak, Gateway, API Patient et Staff lancés pour la recette ; port hôte 8080 libre (Task 1, Step 2).
- Fusion dans `develop` avant le **31/01/2027** (réexamen de toutes les exceptions d'audit npm, D19 ; constaté le 27/11/2026 : 21 exceptions sur 21 au 31/01/2027, aucune au 31/12/2026).
- Angular 21 (support LTS jusqu'en 06/2027, `angular.dev`) : base du remplacement de la bibliothèque (Task 12).
- Branche locale `wip/07-angular-22-primeng-22` (non poussée) : source des migrations réutilisées par la Task 6.

## Critères d'acceptation

- [x] Au moins un test par guard, par intercepteur (3), par service API, et pour `httpErrorDetail` ; un cas par policy (6).
- [x] `@angular/core`, `@angular/material`, `@angular/cdk` et `angular-eslint` en 22.x ; **plus aucune dépendance `primeng`, `@primeuix/themes` ni `primeicons`** ; build de production sans avertissement de dépréciation (budget consigné, D13).
- [x] Composants communs du Dashboard (confirmation, notifications, fil d'Ariane, libellés du paginateur) couverts par des tests unitaires ; polices d'icônes auto-hébergées (aucun CDN externe).
- [x] Plus aucune dépendance `@ngneat/transloco`, `karma*`, `jasmine*` ni `@angular-devkit/build-angular` (sauf nécessité consignée).
- [x] Tests verts sous Vitest, en nombre au moins égal à celui de la Task 2.
- [x] `ng lint` vert, sans règle désactivée ni abaissée non consignée.
- [ ] *(à recetter par l'utilisateur)* CT-07-001 à 008 OK sur Angular 22 + Material (comportement ; nouvelles captures de référence prises après la migration de bibliothèque, D22 ; changement de notifications consigné, D21).
- [x] `npm audit` sans vulnérabilité haute ou critique ; plus aucune exception npm sans justification nouvelle dans `.github/audit-exceptions.md`.
- [x] Node 24 en CI et dans l'image du Dashboard ; `ignore` Dependabot temporaire retiré ; exceptions `brace-expansion` corrigées (D19).
- [ ] *(à constater sur la PR)* Checks `frontend`, `quality`, `audit` et `e2e` verts sur la PR de l'itération.

## Tests et validations

```powershell
cd Healthy.Dashboard
npm ci
npm run build -- --configuration production
npx ng lint
npx ng test --watch=false
npm audit --audit-level=high
```

Sous WSL : `docker build -f Healthy.Dashboard/Dockerfile .` depuis la racine du dépôt (Tasks 3, 4, 6, 12 et 10).

## Risques

| Risque | Impact | Mitigation |
| --- | --- | --- |
| Changements cassants de PrimeNG (composants, thèmes) à chaque version majeure | Écrans dégradés | Guides de migration ; comparaison aux captures (D3) |
| `@ngneat/transloco` 6 incompatible avec une version intermédiaire | Build cassé | Constat des `peerDependencies` en Task 1 ; Task 5 avancée si possible |
| `keycloak-js` et cycle d'initialisation | Connexion cassée | CT-07-001 joué à chaque étape |
| Spies Jasmine non portables | Réécriture de tests | D2 (faux objets simples) |
| Zoneless | Écrans figés | Optionnel (D6), recette complète |
| Configuration `angular-eslint` (job `quality` bloquant) non migrée à une montée | Job `quality` rouge, ou règles silencieusement perdues | `angular-eslint` dans chaque `ng update` (Tasks 3, 4, 6) ; `ng lint` vert avant le saut suivant ; aucune règle désactivée sans la consigner |
| Job `frontend` incompatible avec Vitest (`--browsers=ChromeHeadless`) | CI rouge après la Task 8 | Job modifié dans le même commit (D11) |
| Exceptions d'audit expirées avant la fusion (échéance effective : 31/01/2027 pour les 21 exceptions, D19 ; 31/12/2026 à l'origine) | Job `audit` rouge sur `develop` | Échéance suivie à chaque point d'arrêt ; retrait des exceptions au fil des montées (D12) |
| Port 8080 occupé sur le poste | Recette impossible, itération bloquée dès la Task 1 | Libération en Task 1, Step 2 ; blocage consigné et remonté sinon |
| Ajout d'un utilisateur au realm | Régression des E2E | E2E rejoués (WSL ou job `e2e` de la PR) |
| PR Dependabot concurrentes | Conflits sur `package.json` / `package-lock.json` | `ignore` temporaire des majeures (D10) |
| Taille du bundle (budget, D13) | Avertissement puis erreur de budget (1,5 Mo) | Mesure consignée à chaque étape ; baisse attendue avec Material (prototype : 667 ko contre 1,14 Mo) |
| Licence commerciale de PrimeNG 22 (constatée le 27/11/2026) | Angular 22 inatteignable sans clé ni licence | Décision D16 : bibliothèque libre (Angular Material, ADR 0002) ; lot Angular 22 + PrimeNG 22 conservé sur `wip/07-angular-22-primeng-22` |
| Effort du remplacement de PrimeNG (environ 12 jours-personne, hypothèse de l'ADR) | Itération 07 allongée | Task 12 découpée en 5 commits verts et 2 points d'arrêt ; effort suivi ; échéance d'audit repoussée au 31/01/2027 (D19) |
| Marge calendaire : charge restante estimée à 18 à 19 jours-personne (Task 12 : 12 ; Task 6 réduite : 1 ; Tasks 7 à 10 : 5 à 6, hypothèses) pour environ 23 jours ouvrés jusqu'au 31/12/2026 et environ 43 jusqu'au 31/01/2027 | Fusion tardive, recette manuelle de l'utilisateur sur le chemin critique | Échéance effective : 31/01/2027 ; marge suivie à chaque point d'arrêt ; recette prévue par commit d'écran |
| Notifications en file d'attente (`MatSnackBar`, un message à la fois, D21) | Messages d'erreur masqués ou retardés par un message précédent | Service d'enveloppe testé (file, durées) ; recette CT-03/04/06 ; ajustement des durées si nécessaire |
| Changement d'aspect (Material 3 à la place d'Aura, D22) | Écarts visuels perçus comme des régressions | Thème proche de la palette ; recette sur le comportement ; nouvelles captures de référence |
| Tables serveur Material (pagination, libellés) | Régression de pagination ou du libellé de plage | Tests de `MatPaginatorIntl` ; CT-07-003 et 004 ; comportement de rechargement conservé |
| Zoneless et Angular Material : compatibilité **non vérifiée** | Écrans figés à la Task 9 | Contrôle en Task 9, Step 1 ; Task 9 optionnelle (D6) |
| Règle de lint `prefer-on-push-component-change-detection` désactivée et `Eager` posé par `ng update` en Angular 22 (Task 6) | Dette de détection de changements | Écart consigné ; reprise en Task 9 |
| Exceptions d'audit `brace-expansion` : correctif non évalué | Exceptions maintenues jusqu'au 31/01/2027 | Correctif examiné en Task 10 (`brace-expansion` ≥ 1.1.21 : `npm audit fix` ou `overrides`) |

## Décision de sortie

Clôture quand Angular 22 est recetté avec Angular Material (sans PrimeNG, `@primeuix/themes` ni `primeicons`) et sans dépendance dépréciée, avec la CI verte (`frontend`, `quality`, `audit`, `e2e`) et les exceptions d'audit npm retirées (ou maintenues avec une justification nouvelle et datée), le tout fusionné avant le 31/01/2027. `FRONTEND_ARCHITECTURE.md` et `Healthy.Dashboard/README.md` sont mis à jour à l'itération 08 (8.3.8) ; d'ici là, l'écart des commandes de test du README est consigné dans la note.

## Exécution proposée

- **Point d'arrêt 1 : tâches 1 et 2** (environnement, realm, Dependabot, recette de référence, filet de tests ; et Task 5 si le constat de la Task 1, Step 4 le permet). *Fait.*
- **Point d'arrêt 2 : tâches 3 et 4** (Node 24, Angular 20 puis 21). *Fait.*
- **Point d'arrêt 3 : tâches 5 et 11** (Transloco `@jsverse` avancée ; étude, ADR 0002 et décision D17 à D22 : PrimeNG remplacé par Angular Material, scénario a). *Fait.*
- **Point d'arrêt 4 : Task 12, Steps 1 à 4** (Material installé, thème, icônes, composants communs et leurs tests, shell, accès refusé, tableau de bord ; commits C1 et C2).
- **Point d'arrêt 5 : Task 12, Steps 5 à 10** (Patients, Staff, nettoyage, retrait de PrimeNG, vérifications, nouvelles captures de référence et recette ; commits C3 à C5).
- **Point d'arrêt 6 : Task 6 réduite** (Angular 22 et Material 22, réutilisation du lot `wip/07-angular-22-primeng-22`).
- **Point d'arrêt 7 : tâches 7 et 8**, plus les décisions D6 (oui au zoneless) et D14 (figer l'existant). *Fait.*
- **Point d'arrêt 8 : tâches 9 et 10.** *Fait* (recette et CI de la PR à faire par l'utilisateur).

**Charge restante estimée (hypothèses) :** Task 12 environ 12 jours-personne ; Task 6 réduite 1 jour ; Tasks 7 à 10 environ 5 à 6 jours ; soit 18 à 19 jours-personne. Jours ouvrés restants au 27/11/2026 : environ 23 jusqu'au 31/12/2026 (marge d'environ 4 jours) et environ 43 jusqu'au 31/01/2027 (marge d'environ 24 jours) ; échéance effective : 31/01/2027 (D19).

## Historique du plan

| Date | Modification | Origine |
| --- | --- | --- |
| 27/11/2026 | Relecture avant réalisation, confrontée au dépôt après les itérations 03 et 06 : état de départ mis à jour (`RequireStaffMember` présente, code déjà standalone, en control flow et en `input()`, budget déjà dépassé, héritage CI de l'itération 06) ; échéance du 31/12/2026 (exceptions d'audit) ; décisions D8 à D14 ; Task 1 complétée (port 8080, utilisateur de recette, Dependabot, constat Transloco) ; Task 2 complétée (`gatewayBaseUrlInterceptor`, `httpErrorDetail`, 6 policies, D2 précisé) ; `angular-eslint`, Node 24, `docker build` et retrait des exceptions d'audit intégrés aux Tasks 3, 4 et 6 ; job `frontend` modifié en Task 8 ; Task 9 réduite au zoneless ; Task 10 (Dependabot, CI de bout en bout) ; critères d'acceptation et risques complétés | Analyse du plan demandée par l'utilisateur ; D8, D9 et D10 validées par l'utilisateur le 27/11/2026 |
| 27/11/2026 | Point d'arrêt 3 : licence commerciale de PrimeNG 22 constatée (PrimeUI License, clé obligatoire) ; Task 6 suspendue, lot non commité ; décision D16 ; nouvelle Task 11 (étude d'une bibliothèque de composants libre, ADR `0002`) ; risques et exécution complétés | Constat de l'implémenteur, vérifié par l'orchestrateur ; décision de l'utilisateur |
| 27/11/2026 | Décision de l'utilisateur sur l'ADR 0002 : Angular Material + CDK (D17), scénario (a) dans l'itération 07 sur Angular 21 (D18), exceptions `brace-expansion` corrigées et réexamen au 31/01/2027 (D19), icônes Material Symbols auto-hébergées (D20), `MatSnackBar` (D21), thème Material 3 et nouvelles captures de référence (D22) ; Task 11 terminée ; nouvelle Task 12 (remplacement de PrimeNG) ; Task 6 reformulée (Angular 22 sans PrimeNG 22, réutilisation du lot `wip`) ; but, architecture, périmètre, livrables, critères, risques, dépendances et points d'arrêt renumérotés (4 à 8) ; échéance d'audit reportée au 31/01/2027 | Décisions de l'utilisateur du 27/11/2026 |
| 27/11/2026 | Point d'arrêt 8 : Task 9 (zoneless D6, OnPush D23) et Task 10 (audit à 0 vulnérabilité sans exception, bloc `ignore` Dependabot retiré, ESLint 10) réalisées ; critères d'acceptation mis à jour (restent : CT-07-001 à 008 à recetter, checks de la PR à constater) ; anomalie AN-07-05 consignée | Décisions de l'utilisateur du 27/11/2026 ; constats de l'implémenteur |
| 30/11/2026 | Fin d'itération : D24 (ESLint 10 conservé) ajoutée ; D14 complétée (cliquet relevé à 81 / 57, puis à 86 / 73 après la revue 1) ; revue 1 traitée (REV-07-001 à 010 corrigés, 011 à 015 écartées) | `docs/realisation/revues/iteration-07-fin-revue-1.md` |
| 30/11/2026 | **Clôture** : recette prononcée OK par l'utilisateur le 30/11/2026 ; AN-07-08 à 10 corrigées pendant la campagne (voir la note) ; captures de référence non prises ; statuts passés à ✅ |
