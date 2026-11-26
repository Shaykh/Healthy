# Iteration 07 - Migration Angular 19 → 22

**Goal:** Porter le Dashboard d'Angular 19.2 à Angular 22, remplacer les dépendances dépréciées (`@ngneat/transloco`, Karma) et adopter les outils actuels (`@angular/build`, Vitest), sans régression fonctionnelle.
**Architecture:** Aucun changement fonctionnel. Un filet de tests et une recette de référence sont posés d'abord ; ensuite, une version majeure à la fois via `ng update`, avec PrimeNG qui suit Angular à chaque étape.
**Tech Stack:** Angular 19.2 → 22.3.x, PrimeNG 19 → 22.x, `@primeuix/themes` 2 → 3.1.x, `@ngneat/transloco` 6 → `@jsverse/transloco` 8.x, Karma/Jasmine → Vitest, `@angular-devkit/build-angular` → `@angular/build`, `keycloak-js` 26.2.x, Node.js 24.
**Reference executable:** `Healthy.Dashboard/` ; contrats : `docs/FRONTEND_ARCHITECTURE.md`, `Healthy.Dashboard/README.md`, `docs/SECURITE.md` (gardes RBAC, policy `RequireStaffMember`).

## Analyse de l'itération précédente

Itération **indépendante du backend**, parallélisable avec les itérations 00 à 06. Si l'itération 03 est passée, intégrer la policy `RequireStaffMember` dans `policies.ts`.

État de départ :

- Angular 19.2, PrimeNG 19.1, `@ngneat/transloco` 6 (déprécié), Karma ;
- un seul fichier de test (`app.component.spec.ts`) ;
- fonctionnalités Patients et Staff, garde d'authentification et garde de policy, intercepteurs (correlation ID, erreurs).

## Objectif

Réaliser 9.1 à 9.9 et 5.C.3.

## Périmètre

**Inclus :**

- tests unitaires ciblés ;
- recette de référence ;
- montées 19 → 20 → 21 → 22 ;
- Transloco `@jsverse` ;
- `@angular/build` ;
- Vitest ;
- `npm audit` ;
- modernisation 9.8 **si validée**.

**Exclus :** nouvelles fonctionnalités (écrans Billing, Appointments… dans le Dashboard).

### Choix de cadrage

| ID | Décision | Alternatives | Justification |
| --- | --- | --- | --- |
| D1 | Une version majeure à la fois, chaque étape compilée, testée et recettée, avec un commit par étape | Saut direct en 22 | `ng update` ne gère qu'un saut de version majeure ; retour arrière simple |
| D2 | Tests du filet écrits avec Jasmine en se limitant à `TestBed` / `HttpTestingController` | Écrire directement en Vitest | Ils doivent tourner sur Angular 19 avant la migration, puis être portés sous Vitest |
| D3 | Recette de référence avec captures d'écran **avant** la première montée | – | Comparaison visuelle (thème PrimeNG) |
| D4 | Vitest via le builder officiel `@angular/build:unit-test` et le schematic de migration | Garder Karma ; Jest | Karma est déprécié ; Vitest est l'outil par défaut des nouveaux projets Angular |
| D5 | `@jsverse/transloco` 8.x (même API, imports renommés) | `@angular/localize` | Langue modifiable à l'exécution conservée |
| D6 | Modernisation 9.8 (zoneless, signaux, control flow) **optionnelle**, décidée au point d'arrêt 4 | Systématique | Bénéfice réel, mais risque de régression |
| D7 | `keycloak-js` utilisé directement (pas de `keycloak-angular`) | `keycloak-angular` | Aucune dépendance nouvelle sans besoin |

## Livrables

| Livrable | Chemin cible | Résultat attendu |
| --- | --- | --- |
| Tests unitaires | `Healthy.Dashboard/src/app/**/*.spec.ts` | Guards, intercepteurs, services API |
| Recette | `docs/realisation/recette/iteration-07.md` + `docs/realisation/recette/captures/iteration-07/` | Référence puis campagne finale |
| Angular 22 | `package.json`, `package-lock.json`, `angular.json`, `tsconfig*.json`, `src/**` | Build et tests verts |
| Transloco | `src/app/core/i18n/*.ts` et composants | Imports `@jsverse/transloco` |
| Vitest | `angular.json` (cible `test`), `package.json`, `*.spec.ts` | Karma et Jasmine retirés |

## Tâches principales

### Task 1: Initialiser la trace et le cahier de recette de référence (9.1)

**Files:** Create `docs/realisation/implementation-notes/iteration-07.md`, `docs/realisation/recette/iteration-07.md` ; Modify `docs/realisation/README.md`

- [ ] **Step 1:** Note (base, D1-D7) et section dans le README de réalisation.
- [ ] **Step 2:** Cas de test manuels, chacun joué et **capturé sur Angular 19** :

  | CT | Cas |
  | --- | --- |
  | CT-07-001 | Connexion Keycloak (PKCE), puis déconnexion |
  | CT-07-002 | Utilisateur sans le rôle requis → page « accès refusé » |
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

- [ ] **Step 1:** Guards : autorisé, non authentifié (redirection), rôle manquant (accès refusé), un cas par policy de `policies.ts`.
- [ ] **Step 2:** Intercepteurs : en-tête `X-Correlation-ID` ; jeton Bearer si connecté ; erreur `problem+json` transformée.
- [ ] **Step 3:** Services API : URL construite depuis `gatewayUrl`, pagination, mapping.
- [ ] **Step 4: Vérifier**
  Run:

  ```powershell
  cd Healthy.Dashboard; npm ci; npm run build; npx ng test --watch=false --browsers=ChromeHeadless
  ```

  Expected: build OK, tous les tests verts. Consigner le nombre de tests (référence pour la Task 8).

### Task 3: Angular 20 (9.2)

- [ ] **Step 1:** `npx ng update @angular/core@20 @angular/cli@20`, puis relire et consigner les migrations appliquées.
- [ ] **Step 2:** `npm install primeng@20` ; guide de migration PrimeNG 20 ; `@angular-devkit/build-angular` à la même version majeure.
- [ ] **Step 3: Vérifier** : build, tests, CT-07-001 à 008 comparés aux captures. Commit proposé.

### Task 4: Angular 21 (9.3)

- [ ] **Step 1:** `npx ng update @angular/core@21 @angular/cli@21`, puis `npm install primeng@21`. Si `ng update` propose Vitest ou le mode zoneless : **refuser** à ce stade (Tasks 8 et 9) et le consigner.
- [ ] **Step 2: Vérifier** : comme à la Task 3. Commit proposé.

### Task 5: Transloco (9.5)

**Files:** Modify `package.json`, `src/app/core/i18n/*.ts`, fichiers important `@ngneat/transloco`

- [ ] **Step 1:**

  ```powershell
  npm uninstall @ngneat/transloco
  npm install @jsverse/transloco@8
  ```

  Remplacer les imports (`git grep -l "@ngneat/transloco" -- Healthy.Dashboard/src`). Si `@ngneat/transloco` bloque déjà une montée précédente, avancer cette tâche et le consigner.
- [ ] **Step 2: Vérifier** : build, tests, CT-07-005.

### Task 6: Angular 22 et PrimeNG 22 (9.4)

- [ ] **Step 1:**

  ```powershell
  npx ng update @angular/core@22 @angular/cli@22
  npm install primeng@22 @primeuix/themes@3
  ```

- [ ] **Step 2:** Guide PrimeNG 22 et migration du preset Aura vers `@primeuix/themes` 3 ; consigner chaque changement.
- [ ] **Step 3: Vérifier** : build de production, tests, CT-07-001 à 008. Commit proposé.

### Task 7: Builder `@angular/build` (9.6)

**Files:** Modify `angular.json`, `package.json`

- [ ] **Step 1:** Remplacer `@angular-devkit/build-angular:{application,dev-server,extract-i18n}` par `@angular/build:*` ; désinstaller `@angular-devkit/build-angular` s'il n'est plus requis.
- [ ] **Step 2: Vérifier** : `npm start`, `npm run build`.

### Task 8: Vitest (9.7)

**Files:** Modify `angular.json` (cible `test`), `package.json`, `tsconfig.spec.json`, `*.spec.ts`

- [ ] **Step 1:** Schematic de migration de Karma vers Vitest (sinon : `@angular/build:unit-test` avec `runner: vitest`).
- [ ] **Step 2:** Spies Jasmine → `vi.fn()` ; supprimer `karma*`, `jasmine*` et `@types/jasmine`.
- [ ] **Step 3: Vérifier** : `npx ng test --watch=false`, avec au moins autant de tests verts qu'en Task 2.

### Task 9: Modernisation optionnelle (9.8, décision D6)

- [ ] **Step 1:** État des lieux (standalone, `*ngIf` / `*ngFor`, `@Input` / `@Output`, dépendance à zone.js) présenté au point d'arrêt.
- [ ] **Step 2:** Si validé, appliquer les schematics :
  - `@angular/core:control-flow` ;
  - `@angular/core:signal-input-migration` ;
  - `@angular/core:output-migration` ;
  - passage en zoneless (`provideZonelessChangeDetection()`, retrait de `zone.js`).
- [ ] **Step 3: Vérifier** : tests et recette complète.

### Task 10: Sécurité des dépendances, campagne et clôture (9.9)

- [ ] **Step 1:** `npm audit --audit-level=high` sans vulnérabilité haute ou critique ; sinon, mettre à jour ou consigner une réserve motivée.
- [ ] **Step 2:** Mettre à jour le job `frontend` de la CI (Vitest) si l'itération 06 est passée.
- [ ] **Step 3:** Campagne finale CT-07-001 à 008, note (état constaté, limites, décision), statuts 9.1 à 9.9 et 5.C.3.

## Dépendances

- Node.js `^22.22.3 || ^24.15.0` (poste : 24.22.1, OK).
- Keycloak, Gateway, API Patient et Staff lancés pour la recette.

## Critères d'acceptation

- [ ] Au moins un test par guard, intercepteur et service API.
- [ ] `@angular/core` et `primeng` en 22.x ; build de production sans avertissement de dépréciation.
- [ ] Plus aucune dépendance `@ngneat/transloco`, `karma*` ou `jasmine*`.
- [ ] Tests verts sous Vitest, en nombre au moins égal à celui de la Task 2.
- [ ] CT-07-001 à 008 OK sur Angular 22.
- [ ] `npm audit` sans vulnérabilité haute ou critique.

## Tests et validations

```powershell
cd Healthy.Dashboard
npm ci
npm run build -- --configuration production
npx ng test --watch=false
npm audit --audit-level=high
```

## Risques

| Risque | Impact | Mitigation |
| --- | --- | --- |
| Changements cassants de PrimeNG (composants, thèmes) à chaque version majeure | Écrans dégradés | Guides de migration ; comparaison aux captures (D3) |
| `@ngneat/transloco` 6 incompatible avec une version intermédiaire | Build cassé | Avancer la Task 5 |
| `keycloak-js` et cycle d'initialisation | Connexion cassée | CT-07-001 joué à chaque étape |
| Spies Jasmine non portables | Réécriture de tests | D2 |
| Zoneless | Écrans figés | Optionnel (D6), recette complète |
| Configuration `angular-eslint` (introduite par l'itération 06, `ng lint` bloquant dans le job `quality`) à migrer à chaque montée de version majeure d'Angular | Job `quality` rouge, ou règles de lint silencieusement perdues | Migrer `angular-eslint` et sa configuration avec chaque saut d'Angular (`ng update`) ; `ng lint` vert avant de passer au saut suivant ; ne jamais désactiver une règle pour faire passer le job sans le consigner |

## Décision de sortie

Clôture quand Angular 22 est recetté sans dépendance dépréciée. `FRONTEND_ARCHITECTURE.md` est mis à jour à l'itération 08.

## Exécution proposée

- **Point d'arrêt 1 : tâches 1 et 2** (recette de référence, filet de tests).
- **Point d'arrêt 2 : tâches 3 et 4** (Angular 20 puis 21).
- **Point d'arrêt 3 : tâches 5 et 6** (Transloco, Angular 22).
- **Point d'arrêt 4 : tâches 7 et 8**, plus la décision D6.
- **Point d'arrêt 5 : tâches 9 et 10.**
