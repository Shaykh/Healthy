# Iteration 07 - Migration Angular 19 → 22

**Goal:** Porter le Dashboard d'Angular 19.2 à Angular 22, remplacer les dépendances dépréciées (`@ngneat/transloco`, Karma) et adopter les outils actuels (`@angular/build`, Vitest), sans régression fonctionnelle.
**Architecture:** Aucun changement fonctionnel. Un filet de tests et une recette de référence sont posés d'abord ; ensuite, une version majeure à la fois via `ng update`, avec PrimeNG et `angular-eslint` qui suivent Angular à chaque étape, et la CI tenue verte à chaque lot.
**Tech Stack:** Angular 19.2 → 22.3.x, PrimeNG 19 → 22.x, `@primeuix/themes` 2 → 3.1.x, `@ngneat/transloco` 6 → `@jsverse/transloco` 8.x, Karma/Jasmine → Vitest, `@angular-devkit/build-angular` → `@angular/build`, `angular-eslint` 19 → 22, `keycloak-js` 26.2.x, Node.js 24 (poste, CI et image Docker, D8).
**Reference executable:** `Healthy.Dashboard/` ; contrats : `docs/FRONTEND_ARCHITECTURE.md`, `Healthy.Dashboard/README.md`, `docs/SECURITE.md` (gardes RBAC, policies `POL-001` à `POL-006`) ; CI : `.github/workflows/ci.yml` (jobs `frontend`, `quality`, `audit`), `.github/audit-exceptions.md`, `.github/dependabot.yml`, `Healthy.Dashboard/Dockerfile`.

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

**Échéance :** passé le 31/12/2026, les 15 exceptions d'exécution ne s'appliquent plus et le job `audit` échoue sur `develop`. L'itération doit être fusionnée avant cette date.

## Objectif

Réaliser 9.1 à 9.9 et 5.C.3.

## Périmètre

**Inclus :**

- tests unitaires ciblés ;
- recette de référence (avec un utilisateur de recette sans rôle métier dans le realm) ;
- montées 19 → 20 → 21 → 22 (Angular, PrimeNG, `angular-eslint`) ;
- Transloco `@jsverse` ;
- `@angular/build` ;
- Vitest ;
- `npm audit` et retrait des exceptions d'audit devenues inutiles ;
- alignement de la CI (jobs `frontend`, `quality`, `audit`), de l'image Docker et de Dependabot ;
- modernisation 9.8 (zoneless) **si validée**.

**Exclus :** nouvelles fonctionnalités (écrans Billing, Appointments… dans le Dashboard) ; mise à jour de `FRONTEND_ARCHITECTURE.md` et `Healthy.Dashboard/README.md` (itération 08, 8.3.8).

### Choix de cadrage

| ID | Décision | Alternatives | Justification |
| --- | --- | --- | --- |
| D1 | Une version majeure à la fois, chaque étape compilée, testée, lintée et recettée, avec un commit par étape | Saut direct en 22 | `ng update` ne gère qu'un saut de version majeure ; retour arrière simple |
| D2 | Tests du filet écrits avec Jasmine en se limitant à `TestBed` / `HttpTestingController` ; doublures écrites en **faux objets simples** (classes ou littéraux), sans `jasmine.createSpyObj` ni `spyOn` sauf nécessité consignée | Écrire directement en Vitest | Ils doivent tourner sur Angular 19 avant la migration, puis être portés sous Vitest avec un minimum de réécriture |
| D3 | Recette de référence avec captures d'écran **avant** la première montée | – | Comparaison visuelle (thème PrimeNG) |
| D4 | Vitest via le builder officiel `@angular/build:unit-test` et le schematic de migration | Garder Karma ; Jest | Karma est déprécié ; Vitest est l'outil par défaut des nouveaux projets Angular |
| D5 | `@jsverse/transloco` 8.x (même API, imports renommés) | `@angular/localize` | Langue modifiable à l'exécution conservée |
| D6 | Modernisation 9.8 **optionnelle**, décidée au point d'arrêt 4. Le code étant déjà standalone, en control flow et en `input()`, elle se réduit au passage **zoneless** | Systématique | Bénéfice réel, mais risque de régression |
| D7 | `keycloak-js` utilisé directement (pas de `keycloak-angular`) | `keycloak-angular` | Aucune dépendance nouvelle sans besoin |
| D8 | **Node.js 24** partout : jobs `frontend`, `quality`, `audit` de `ci.yml` (`node-version: 24`) et `Healthy.Dashboard/Dockerfile` (`node:24-alpine`, épinglé par digest), dès la montée en Angular 20 (Task 3) | Rester en Node 22 (≥ 22.22.3) | Aligné sur le poste (24.22.1) ; Node 22 sort du support actif. Validé par l'utilisateur le 27/11/2026 |
| D9 | Utilisateur de recette **ajouté au realm versionné** `docker/keycloak/realm-healthy.json` : `recette-user`, rôle realm `user` seul, mot de passe de développement `recette-dev-password`, e-mail vérifié et noms renseignés | Création manuelle dans la console | Recette rejouable à l'identique ; E2E à garder verts. Validé par l'utilisateur le 27/11/2026 |
| D10 | Dependabot : `ignore` des montées **majeures** (`version-update:semver-major`) de `@angular/*`, `@angular-devkit/*`, `@schematics/angular`, `primeng`, `@primeuix/themes`, `angular-eslint`, `typescript`, `zone.js` sur l'écosystème `npm` du Dashboard, posé en Task 1 et **retiré à la clôture** (Task 10) | Fermer les PR à la main ; suspendre l'écosystème npm | Évite les PR concurrentes de la migration sans couper les correctifs mineurs. Validé par l'utilisateur le 27/11/2026 |
| D11 | La CI est mise à jour **dans le lot qui la casse** (lint à chaque montée, job `frontend` avec Vitest à la Task 8, Node à la Task 3), jamais reportée à la clôture | Tout aligner en Task 10 | Chaque commit proposé garde les checks `frontend`, `quality` et `audit` verts |
| D12 | Les exceptions d'audit npm (`.github/audit-exceptions.md`) sont retirées dès que l'avis n'apparaît plus ; à la clôture, plus aucune exception npm ne subsiste sans justification nouvelle et datée | Laisser expirer | Une exception inutile masque un futur avis ; échéance du 31/12/2026 |
| D13 | Le critère « build sans avertissement » vise les **dépréciations** ; l'avertissement de budget existant est consigné à chaque étape (taille mesurée) et ne peut être levé en relevant le seuil qu'avec une décision consignée | Relever le seuil sans trace | Le budget dérive avec PrimeNG ; écart visible plutôt que masqué |
| D14 | Seuil de couverture du Dashboard (cliquet de `.github/coverage-thresholds.json`) : **décidé au point d'arrêt 4**, sur la couverture mesurée sous Vitest | Aucun seuil ; seuil imposé d'emblée | Le filet de tests n'existe pas encore ; la mesure précède le seuil |
| D16 | PrimeNG 22 passe sous licence commerciale (PrimeUI License, clé obligatoire) : **Task 6 suspendue** ; nouvelle **Task 11** d'étude d'une bibliothèque de composants libre et open source pour remplacer PrimeNG, conclue par un ADR et une décision de l'utilisateur | Licence Community ; licence commerciale ; rester durablement sur PrimeNG 21 | Pas de dépendance commerciale ni de clé dans le Dashboard. Décision de l'utilisateur du 27/11/2026 (D15 est consignée dans la note) |

## Livrables

| Livrable | Chemin cible | Résultat attendu |
| --- | --- | --- |
| Tests unitaires | `Healthy.Dashboard/src/app/**/*.spec.ts` | Guards, intercepteurs, `httpErrorDetail`, services API |
| Recette | `docs/realisation/recette/iteration-07.md` + `docs/realisation/recette/captures/iteration-07/` | Référence puis campagne finale |
| Utilisateur de recette | `docker/keycloak/realm-healthy.json` | `recette-user` (rôle `user`), E2E verts |
| Angular 22 | `package.json`, `package-lock.json`, `angular.json`, `tsconfig*.json`, `eslint.config.js`, `src/**` | Build, lint et tests verts |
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

### Task 6: Angular 22 et PrimeNG 22 (9.4)

- [x] **Step 1:**

  ```powershell
  npx ng update @angular/core@22 @angular/cli@22 angular-eslint@22
  npm install primeng@22 @primeuix/themes@3
  ```

- [x] **Step 2:** Guide PrimeNG 22 et migration du preset Aura vers `@primeuix/themes` 3 ; consigner chaque changement.
- [ ] **Step 3: Vérifier** : build de production (aucun avertissement de dépréciation ; budget consigné, D13), `ng lint`, tests, `docker build` du Dashboard, CT-07-001 à 008, exceptions d'audit npm devenues inutiles retirées (D12). Commit proposé.

**Suspendue (D16).** Constat du 27/11/2026 : PrimeNG 22.x et `@primeuix/themes` 3.x ne sont plus sous MIT (« PrimeUI License » commerciale, licence Community sous conditions, **clé obligatoire**, bandeau « Invalid PrimeUI License » injecté sans clé). PrimeNG 19 à 21 sont MIT ; Angular 22 exige PrimeNG 22. Le lot réalisé et vérifié (Steps 1 et 2) n'est pas commité ; sa suite dépend de la conclusion de la Task 11.

### Task 11: Étude d'une bibliothèque de composants libre pour remplacer PrimeNG (D16)

**Files:** Create `docs/adr/0002-bibliotheque-composants-dashboard.md` ; Modify `docs/realisation/implementation-notes/iteration-07.md`

- [ ] **Step 1: Besoin.** Inventaire des usages de PrimeNG dans `Healthy.Dashboard/src` (constat du 27/11/2026) : `p-button` (28), `p-card` (17), `pInputText` (13), `p-table` (4 : pagination, tri, taille réduite, gabarits de colonnes), `p-toolbar` (2), `p-tag` (2), `p-dialog` (2), `p-confirm-dialog` (2, `ConfirmationService`), `p-toast` (1, `MessageService`), `p-progress-spinner` (1), `p-breadcrumb` (1, `MenuItem`), `providePrimeNG` et thème Aura. Compléter par les comportements attendus (accessibilité, i18n via Transloco, thème clair).
- [ ] **Step 2: Candidats.** Au minimum : Angular Material + CDK (MIT), Spartan UI (MIT, sur CDK), NG-ZORRO (MIT), Taiga UI (Apache-2.0), ng-bootstrap (MIT) ; tout autre candidat pertinent trouvé est ajouté. Écarter d'emblée toute bibliothèque sous licence non libre, à double licence avec clé, ou dont la licence a changé récemment sans garantie.
- [ ] **Step 3: Critères et grille.** Pour chaque candidat, sources citées (dépôt, `package.json`, `LICENSE`, notes de version) :
  - licence (OSI, sans clé ni télémétrie) et gouvernance (mainteneur, financement, risque de changement de licence) ;
  - compatibilité **Angular 22** constatée (pairs déclarés de la dernière version) et rythme de suivi des versions majeures d'Angular ;
  - couverture des composants du Step 1, en particulier un tableau de données (pagination, tri) et un dialogue de confirmation ;
  - thème et personnalisation, accessibilité (WAI-ARIA, clavier), compatibilité standalone, signaux et zoneless (Task 9) ;
  - taille ajoutée au bundle (budget, D13 : marge actuelle faible) ;
  - maintenance (dernière publication, fréquence, tickets ouverts, téléchargements npm) ;
  - effort de migration estimé (fichiers et gabarits touchés, tests, recette).
- [ ] **Step 4: Preuve de faisabilité (facultative).** Si deux candidats restent proches, prototype jetable hors dépôt (ou sur une branche non poussée) d'un écran représentatif (liste Patients : tableau paginé, barre d'outils, dialogue) ; mesure de la taille du bundle. Aucun changement du Dashboard commité dans cette tâche.
- [ ] **Step 5: ADR.** Rédiger l'ADR (statut « proposé ») : contexte (changement de licence de PrimeNG 22), options, grille, recommandation, conséquences, et **plan de migration** chiffré : soit dans cette itération (nouvelle tâche à insérer avant la reprise de la Task 6), soit dans une itération dédiée (Angular 21 + PrimeNG 21 MIT conservés d'ici là ; Angular 21 en support LTS jusqu'à mi-2027 environ).
- [ ] **Step 6: Point d'arrêt.** Décision de l'utilisateur sur l'ADR, consignée dans la note ; selon la décision : sort du lot de la Task 6 non commité (conservé, repris sans PrimeNG 22, ou abandonné), mise à jour du but, du périmètre, des critères d'acceptation et de l'exécution de ce plan.

### Task 7: Builder `@angular/build` (9.6)

**Files:** Modify `angular.json`, `package.json`

- [ ] **Step 1:** Remplacer `@angular-devkit/build-angular:{application,dev-server,extract-i18n}` par `@angular/build:*` ; désinstaller `@angular-devkit/build-angular` s'il n'est plus requis (la cible `test` Karma en dépend encore jusqu'à la Task 8 : le constater et le consigner).
- [ ] **Step 2: Vérifier** : `npm start`, `npm run build`, `ng lint`, tests.

### Task 8: Vitest (9.7)

**Files:** Modify `angular.json` (cible `test`), `package.json`, `tsconfig.spec.json`, `*.spec.ts`, `.github/workflows/ci.yml` (job `frontend`)

- [ ] **Step 1:** Schematic de migration de Karma vers Vitest (sinon : `@angular/build:unit-test` avec `runner: vitest`).
- [ ] **Step 2:** Doublures Jasmine restantes → `vi.fn()` ; supprimer `karma*`, `jasmine*` et `@types/jasmine` ; `tsconfig.spec.json` sans le type `jasmine` ; désinstaller `@angular-devkit/build-angular` s'il n'est plus requis.
- [ ] **Step 3: CI (D11).** Job `frontend` : remplacer `npx ng test --watch=false --browsers=ChromeHeadless` par `npx ng test --watch=false`, dans le même commit.
- [ ] **Step 4: Couverture (D14).** Mesurer la couverture sous Vitest (`npx ng test --watch=false --coverage`) et la consigner ; proposer un seuil au point d'arrêt 4.
- [ ] **Step 5: Vérifier** : `npx ng test --watch=false`, avec au moins autant de tests verts qu'en Task 2 ; `ng lint`.

### Task 9: Modernisation optionnelle (9.8, décision D6)

- [ ] **Step 1:** État des lieux présenté au point d'arrêt 4 : standalone, control flow et `input()` déjà en place (à reconfirmer après les montées) ; dépendances à `zone.js` (`provideZoneChangeDetection`, polyfills de `build` et `test`, usages de `NgZone` éventuels, composants PrimeNG sensibles à la détection de changements).
- [ ] **Step 2:** Si validé : passage en zoneless (`provideZonelessChangeDetection()`, retrait de `zone.js` des polyfills et de `package.json`). Les schematics `@angular/core:control-flow`, `signal-input-migration` et `output-migration` ne sont lancés que si l'état des lieux révèle du code à migrer.
- [ ] **Step 3: Vérifier** : build, `ng lint`, tests et recette complète.

### Task 10: Sécurité des dépendances, campagne et clôture (9.9)

**Files:** Modify `.github/audit-exceptions.md`, `.github/dependabot.yml`, `docs/PLAN_DE_TRAVAIL.md`, `planning/README.md`

- [ ] **Step 1:** `npm audit --audit-level=high` sans vulnérabilité haute ou critique ; sinon, mettre à jour ou consigner une réserve motivée. Retirer de `.github/audit-exceptions.md` toutes les exceptions npm restantes (D12) ; toute exception maintenue reçoit une justification nouvelle et une date de réexamen.
- [ ] **Step 2:** Retirer le bloc `ignore` temporaire de `.github/dependabot.yml` (D10).
- [ ] **Step 3:** Contrôler la CI de bout en bout sur la PR : `frontend`, `quality`, `audit`, `e2e` et la construction de l'image Dashboard (`images.yml`) verts.
- [ ] **Step 4:** Campagne finale CT-07-001 à 008, note (état constaté, limites, décision), statuts 9.1 à 9.9 et 5.C.3.

## Dépendances

- Node.js `^22.22.3 || ^24.15.0` (poste : 24.22.1, OK) ; Node 24 en CI et dans l'image (D8).
- Keycloak, Gateway, API Patient et Staff lancés pour la recette ; port hôte 8080 libre (Task 1, Step 2).
- Fusion dans `develop` avant le **31/12/2026** (réexamen des exceptions d'audit d'exécution).

## Critères d'acceptation

- [ ] Au moins un test par guard, par intercepteur (3), par service API, et pour `httpErrorDetail` ; un cas par policy (6).
- [ ] `@angular/core`, `primeng` et `angular-eslint` en 22.x ; build de production sans avertissement de dépréciation (budget consigné, D13).
- [ ] Plus aucune dépendance `@ngneat/transloco`, `karma*`, `jasmine*` ni `@angular-devkit/build-angular` (sauf nécessité consignée).
- [ ] Tests verts sous Vitest, en nombre au moins égal à celui de la Task 2.
- [ ] `ng lint` vert, sans règle désactivée ni abaissée non consignée.
- [ ] CT-07-001 à 008 OK sur Angular 22.
- [ ] `npm audit` sans vulnérabilité haute ou critique ; plus aucune exception npm sans justification nouvelle dans `.github/audit-exceptions.md`.
- [ ] Node 24 en CI et dans l'image du Dashboard ; `ignore` Dependabot temporaire retiré.
- [ ] Checks `frontend`, `quality`, `audit` et `e2e` verts sur la PR de l'itération.

## Tests et validations

```powershell
cd Healthy.Dashboard
npm ci
npm run build -- --configuration production
npx ng lint
npx ng test --watch=false
npm audit --audit-level=high
```

Sous WSL : `docker build -f Healthy.Dashboard/Dockerfile .` depuis la racine du dépôt (Tasks 3, 6 et 10).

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
| Exceptions d'audit d'exécution expirées le 31/12/2026 avant la fusion | Job `audit` rouge sur `develop` | Échéance suivie à chaque point d'arrêt ; retrait des exceptions au fil des montées (D12) |
| Port 8080 occupé sur le poste | Recette impossible, itération bloquée dès la Task 1 | Libération en Task 1, Step 2 ; blocage consigné et remonté sinon |
| Ajout d'un utilisateur au realm | Régression des E2E | E2E rejoués (WSL ou job `e2e` de la PR) |
| PR Dependabot concurrentes | Conflits sur `package.json` / `package-lock.json` | `ignore` temporaire des majeures (D10) |
| Hausse de la taille du bundle avec PrimeNG 22 | Avertissement puis erreur de budget (1,5 Mo) | Mesure consignée à chaque étape (D13) |
| Licence commerciale de PrimeNG 22 (constatée le 27/11/2026) | Angular 22 inatteignable sans clé ni licence ; remplacement de la bibliothèque de composants coûteux | Task 6 suspendue, étude et ADR (Task 11, D16) ; Angular 21 + PrimeNG 21 (MIT) conservés en attendant |
| Remplacement de PrimeNG plus lourd que prévu | Itération 07 allongée au-delà du 31/12/2026 (exceptions d'audit) | Effort chiffré dans l'ADR ; option d'une itération dédiée ; échéance d'audit suivie à chaque point d'arrêt |

## Décision de sortie

Clôture quand Angular 22 est recetté sans dépendance dépréciée, avec la CI verte (`frontend`, `quality`, `audit`, `e2e`) et les exceptions d'audit npm retirées. `FRONTEND_ARCHITECTURE.md` et `Healthy.Dashboard/README.md` sont mis à jour à l'itération 08 (8.3.8) ; d'ici là, l'écart des commandes de test du README est consigné dans la note.

## Exécution proposée

- **Point d'arrêt 1 : tâches 1 et 2** (environnement, realm, Dependabot, recette de référence, filet de tests ; et Task 5 si le constat de la Task 1, Step 4 le permet).
- **Point d'arrêt 2 : tâches 3 et 4** (Node 24, Angular 20 puis 21).
- **Point d'arrêt 3 : tâches 5 et 6** (Transloco si non avancée, Angular 22), **puis Task 11** (D16 : Task 6 suspendue, étude et ADR de remplacement de PrimeNG, décision de l'utilisateur sur la suite).
- **Point d'arrêt 4 : tâches 7 et 8**, plus les décisions D6 et D14.
- **Point d'arrêt 5 : tâches 9 et 10.**

## Historique du plan

| Date | Modification | Origine |
| --- | --- | --- |
| 27/11/2026 | Relecture avant réalisation, confrontée au dépôt après les itérations 03 et 06 : état de départ mis à jour (`RequireStaffMember` présente, code déjà standalone, en control flow et en `input()`, budget déjà dépassé, héritage CI de l'itération 06) ; échéance du 31/12/2026 (exceptions d'audit) ; décisions D8 à D14 ; Task 1 complétée (port 8080, utilisateur de recette, Dependabot, constat Transloco) ; Task 2 complétée (`gatewayBaseUrlInterceptor`, `httpErrorDetail`, 6 policies, D2 précisé) ; `angular-eslint`, Node 24, `docker build` et retrait des exceptions d'audit intégrés aux Tasks 3, 4 et 6 ; job `frontend` modifié en Task 8 ; Task 9 réduite au zoneless ; Task 10 (Dependabot, CI de bout en bout) ; critères d'acceptation et risques complétés | Analyse du plan demandée par l'utilisateur ; D8, D9 et D10 validées par l'utilisateur le 27/11/2026 |
| 27/11/2026 | Point d'arrêt 3 : licence commerciale de PrimeNG 22 constatée (PrimeUI License, clé obligatoire) ; Task 6 suspendue, lot non commité ; décision D16 ; nouvelle Task 11 (étude d'une bibliothèque de composants libre, ADR `0002`) ; risques et exécution complétés | Constat de l'implémenteur, vérifié par l'orchestrateur ; décision de l'utilisateur |
