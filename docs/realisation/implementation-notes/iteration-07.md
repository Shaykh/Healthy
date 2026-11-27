# Iteration 07 - Notes de realisation

Migration du Dashboard d'Angular 19.2 vers Angular 22 : filet de tests, recette de référence, montées de version majeure une à une, Transloco `@jsverse`, `@angular/build`, Vitest, sécurité des dépendances. Plan : [planning/iteration-07-migration-angular.md](../../../planning/iteration-07-migration-angular.md).

## Portée

Réaliser 9.1 à 9.9 et 5.C.3 de `docs/PLAN_DE_TRAVAIL.md`. Exclu : nouvelles fonctionnalités du Dashboard ; mise à jour de `FRONTEND_ARCHITECTURE.md` et de `Healthy.Dashboard/README.md` (itération 08, 8.3.8).

## Decisions initiales

**Référence de base** : `341cdad` (branche `iteration/07_migration_angular`, issue de `develop` après la fusion de la PR #9 ; plan amendé). Elle délimite le diff à relire.

Décisions du plan (voir « Choix de cadrage » du plan), reprises telles quelles. **D1 à D14 ont toutes été validées par l'utilisateur le 27/11/2026** (D8, D9 et D10 par questions, D11 à D14 confirmées explicitement).

| ID | Décision | Statut |
| --- | --- | --- |
| D1 | Une version majeure à la fois, chaque étape compilée, testée, lintée et recettée, un commit par étape | Utilisateur, 27/11/2026 |
| D2 | Tests du filet en Jasmine (`TestBed` / `HttpTestingController`), doublures en faux objets simples, sans `jasmine.createSpyObj` ni `spyOn` sauf nécessité consignée | Utilisateur, 27/11/2026 |
| D3 | Recette de référence avec captures **avant** la première montée | Utilisateur, 27/11/2026 |
| D4 | Vitest via `@angular/build:unit-test` et le schematic de migration | Utilisateur, 27/11/2026 |
| D5 | `@jsverse/transloco` 8.x (même API, imports renommés) | Utilisateur, 27/11/2026 |
| D6 | Modernisation 9.8 optionnelle (réduite au zoneless), décidée au point d'arrêt 4 | Utilisateur, 27/11/2026 |
| D7 | `keycloak-js` utilisé directement (pas de `keycloak-angular`) | Utilisateur, 27/11/2026 |
| D8 | Node.js 24 partout (jobs `frontend`, `quality`, `audit` ; `Healthy.Dashboard/Dockerfile` en `node:24-alpine` épinglé par digest), dès la Task 3 | Utilisateur, 27/11/2026 (question) |
| D9 | Utilisateur de recette `recette-user` ajouté au realm versionné (rôle realm `user` seul, mot de passe de développement `recette-dev-password`, e-mail vérifié, noms renseignés) | Utilisateur, 27/11/2026 (question) |
| D10 | Dependabot : `ignore` des montées majeures de `@angular/*`, `@angular-devkit/*`, `@schematics/angular`, `primeng`, `@primeuix/themes`, `angular-eslint`, `typescript`, `zone.js` ; posé en Task 1, retiré en Task 10 | Utilisateur, 27/11/2026 (question) |
| D11 | La CI est mise à jour dans le lot qui la casse, jamais reportée à la clôture | Utilisateur, 27/11/2026 (confirmation explicite) |
| D12 | Exceptions d'audit npm retirées dès que l'avis disparaît ; plus aucune exception npm sans justification nouvelle et datée à la clôture | Utilisateur, 27/11/2026 (confirmation explicite) |
| D13 | « Build sans avertissement » vise les dépréciations ; l'avertissement de budget est consigné à chaque étape, seuil relevé seulement par décision consignée | Utilisateur, 27/11/2026 (confirmation explicite) |
| D14 | Seuil de couverture du Dashboard décidé au point d'arrêt 4, sur la couverture mesurée sous Vitest | Utilisateur, 27/11/2026 (confirmation explicite) |
| D15 | **Task 5 (Transloco) avancée avant la Task 3**, sur Angular 19 : les `peerDependencies` de `@jsverse/transloco@8` acceptent Angular `>=16` (Task 1, Step 4) ; sépare le changement de bibliothèque des montées Angular | Utilisateur, 27/11/2026 |

## Avancement des taches

| Tâche | Statut |
| --- | --- |
| Task 1 : trace, environnement, cahier de recette de référence | Fait sauf le jeu des CT et les captures (à faire par l'utilisateur, sur Angular 19, avant la Task 3) |
| Task 2 : filet de tests unitaires | Fait (97 tests verts sur Angular 19.2 / Karma) |
| Task 5 : Transloco `@jsverse` (avancée avant la Task 3, validée par l'utilisateur le 27/11/2026) | Fait sur Angular 19 (97 tests verts) ; CT-07-005 à jouer par l'utilisateur |
| Tasks 3, 4, 6 à 10 | À faire |

**Point d'arrêt 1 : tâches 1 et 2.** Rien n'est commité (l'utilisateur commite lui-même).

## Avancement Task 1 : trace, environnement et cahier de recette de référence

### Step 1 : note et README

Cette note, la section « Iteration 07 » de `docs/realisation/README.md` et le cahier [recette/iteration-07.md](../recette/iteration-07.md) sont créés. Le statut de la ligne « 07 à 08 » du tableau du README devient « 🟡 en cours » pour la 07 ; les statuts de `docs/PLAN_DE_TRAVAIL.md` (chantier 9, 9.1 à 9.9, 5.C.3) ne sont **pas** modifiés (itération non close).

### Step 2 : environnement de recette

- **Port 8080** (constat du 27/11/2026) : au moment de la vérification, le port n'est **plus occupé**, ni côté Windows (`netstat -ano`, `Get-NetTCPConnection -LocalPort 8080` : aucun écouteur) ni sous WSL (`ss -ltnp` : aucun écouteur sur 8080). Le processus Java relevé à l'itération 06 n'est pas en cours d'exécution actuellement. Aucun processus n'a été arrêté, la pile n'a pas été démarrée par l'implémenteur (le jeu des CT revient à l'utilisateur).
- **Autre constat sous WSL** : des conteneurs étrangers au dépôt occupent des ports que `docker compose up` de Healthy utilise aussi : `docker-my-rock-db-1` (`postgres:14`, port 5432) et `redis-extranet` (`redis:latest`, port 6379) ; `oceean_db` (1435) et `OranoDb` (1433) ne gênent pas. Avant la recette, arrêter le temps de la campagne les conteneurs 5432 et 6379 (ou suivre le remède « port is already allocated » de [environnement-recette-locale.md](../recette/environnement-recette-locale.md) ; Redis n'est pas nécessaire à la recette). Rien n'a été arrêté.
- **`recette-user` ajouté** à `docker/keycloak/realm-healthy.json`, sur le modèle de `e2e-admin` : `enabled`, `emailVerified`, `recette-user@healthy.local`, `Recette` / `User`, mot de passe `recette-dev-password` (non temporaire), `realmRoles: ["user"]` seul. Le fichier reste un JSON valide (chargé par `json.load` : deux utilisateurs, `e2e-admin` inchangé) ; fins de ligne CRLF préservées ; aucun autre changement.
- **Contrat** : `docs/SECURITE.md` (§ du realm de développement) affirmait « un seul utilisateur, `e2e-admin` » : phrase mise à jour (deux utilisateurs, `recette-user`), le contrat précédant le code (CLAUDE.md). `docs/RUNBOOKS.md` ne cite que `e2e-admin` comme utilisateur E2E : inchangé.
- **E2E** : la pile Docker n'a pas été démarrée par l'implémenteur ; la non-régression des E2E (`Healthy.E2E`, mode Keycloak) est **à constater sur le job `e2e` de la PR** (l'ajout d'un utilisateur au realm n'a pas d'effet sur le password grant de `e2e-admin`). À consigner à la PR.
- **Versions effectives** (poste, 27/11/2026) : Node 24.22.1 (l'Angular CLI 19.2.22 affiche « Unsupported » pour cette version de Node : avertissement attendu, pris en compte par D8 à partir d'Angular 20), npm 11.19.1, Angular CLI 19.2.22, Angular 19.2, Karma 6.4.4, Chrome Headless 158 (installé, détecté par Karma sans `CHROME_BIN`).

### Step 3 : Dependabot (D10)

`.github/dependabot.yml`, écosystème `npm` de `/Healthy.Dashboard` : bloc `ignore` (`update-types: ["version-update:semver-major"]`) pour `@angular/*`, `@angular-devkit/*`, `@schematics/angular`, `primeng`, `@primeuix/themes`, `angular-eslint`, `typescript`, `zone.js`, précédé du commentaire anglais « Temporary (iteration 07, remove at closure) ». YAML relu par un analyseur ; CRLF préservés. À retirer en Task 10, Step 2.

**Les `ignore` concernent-ils aussi les mises à jour de sécurité ?** Constat sur la documentation GitHub (*Dependabot options reference*, consultée le 27/11/2026) : l'option `ignore` y est marquée de l'icône « security updates », dont la page dit qu'elle signale les options qui changent aussi la façon dont Dependabot crée les PR de **mises à jour de sécurité** (sauf avec `target-branch`) ; la section `ignore` elle-même ne détaille toutefois pas le comportement. Conséquence prudente : une alerte de sécurité dont le correctif n'existe qu'en version **majeure** d'un paquet ignoré peut ne plus produire de PR de sécurité pendant la migration. La PR de sécurité existante (`build-angular-22.3.0`) sera fermée par l'utilisateur ; les avis correspondants restent suivis par le job `audit` et `.github/audit-exceptions.md`.

### Step 4 : Transloco

`npm view @jsverse/transloco@8 peerDependencies` : `@angular/core >=16.0.0`, `rxjs >=6.0.0` (identique pour toutes les 8.x publiées ; dernière version `8.4.0`, `next` = `9.0.0-alpha.4`). **Les `peerDependencies` acceptent Angular 19.** Conclusion : la Task 5 **peut être avancée** juste après la Task 2 (avant la Task 3), comme le prévoit le plan, pour séparer le changement de bibliothèque des montées Angular. **Elle n'est pas réalisée dans ce lot** ; proposée comme première étape après le point d'arrêt 1.

### Step 5 : cahier de recette de référence

[recette/iteration-07.md](../recette/iteration-07.md) : prérequis pas à pas, données, étapes et résultats attendus de CT-07-001 à CT-07-008, emplacement des captures (`docs/realisation/recette/captures/iteration-07/`), statut « à jouer » partout. Aucun résultat n'est inventé : le jeu des CT et les captures sont faits par l'utilisateur sur Angular 19.

## Avancement Task 2 : filet de tests unitaires

### Livré

11 fichiers créés sous `Healthy.Dashboard/src/app/`, aucun fichier applicatif modifié :

| Fichier | Tests |
| --- | --- |
| `core/auth/auth.guard.spec.ts` | 4 : Keycloak désactivé, erreur d'initialisation, connecté, anonyme (login + blocage) |
| `core/auth/policy.guard.spec.ts` | 38 : Keycloak désactivé, erreur d'initialisation (redirection `/`), anonyme, puis **un cas autorisé par rôle et un cas refusé par rôle pour chacune des 6 policies** (`RequireAdmin`, `RequireDoctorOrNurse`, `RequireBillingStaff`, `RequireReceptionistOrAbove`, `RequireMedicalRecords`, `RequireStaffMember`) avec l'URL `/access-denied?policy=<policy>`, et utilisateur sans rôle |
| `core/auth/auth.service.spec.ts` | 15 (voir limite ci-dessous) |
| `core/http/http-interceptors.spec.ts` | 8 : `gatewayBaseUrlInterceptor` (4 : `/chemin`, `chemin`, URL absolue, `gatewayUrl` vide), `authBearerInterceptor` (2), `correlationIdInterceptor` (2) |
| `core/http/correlation-id.service.spec.ts` | 3 |
| `core/http/http-error.util.spec.ts` | 8 |
| `core/platform/gateway-health.service.spec.ts` | 2 |
| `core/navigation/breadcrumb.service.spec.ts` | 4 |
| `features/patients/patient-api.service.spec.ts` | 6 |
| `features/staff/staff-api.service.spec.ts` | 7 |
| `testing/environment-override.ts` | utilitaire (non-test) : remplace puis restaure `environment` (objet mutable importé par le code) |

Total : **95 tests nouveaux + 2 existants (`app.component.spec.ts`) = 97**.

Conventions : noms `Given_When_Then` en anglais, commentaires en français, fins de ligne CRLF (comme les autres sources du Dashboard). Doublures en faux objets (`FakeAuthService`, `FakeKeycloak`) ; **aucun `jasmine.createSpyObj` ni `spyOn`** (D2). Assertions écrites avec `toBe(true)` / `toBe(false)` plutôt que `toBeTrue()` / `toBeFalse()` (spécifiques à Jasmine) pour limiter la réécriture à la Task 8.

### Limites et choix consignés

- **`keycloak-js` (D2)** : dans keycloak-js 26, `init`, `login`, `logout` et `updateToken` sont des **champs d'instance** (fonctions fléchées), pas des méthodes du prototype ; ils ne peuvent donc pas être remplacés avant l'instanciation faite par `AuthService.initKeycloak`, et le vrai `init` (`check-sso`) **redirige le navigateur** (un premier essai a provoqué « Some of your tests did a full page reload » ; la tentative a été abandonnée). Choix retenu, sans `spyOn` : injecter un faux objet dans le champ privé `keycloak` (via un cast) pour tester `login`, `logout`, `getAccessToken` et la lecture du jeton (`syncProfileFromToken` : fusion des rôles de realm et du client `healthy-api`, dédoublonnage, ignorance des autres clients). **Non couverts en test unitaire** : les chemins de `initKeycloak` Keycloak activé (succès, absence de session, échec avec `initError`, rafraîchissement par `onTokenExpired`). Ils relèvent de CT-07-001 (connexion) et d'un éventuel découpage de `AuthService` (hors périmètre : le code applicatif n'est pas modifié). Le chemin Keycloak désactivé de `initKeycloak` est testé.
- **`environment`** : le code importe directement `environment` ; les tests le modifient le temps d'un test et le restaurent (`overrideEnvironment`). Les tests lisent donc `environment.ts` (valeurs de production par défaut), pas `environment.development.ts` (le remplacement de fichier ne s'applique qu'à la configuration `development` du build).
- **`AuthService` réel dans `policy.guard.spec.ts`** : seule `login()` est remplacée par une fonction qui compte les appels (affectation, pas un spy), pour ne pas rediriger le navigateur ; le reste est le vrai service, ce qui fait vérifier `POLICY_REQUIRED_ROLES` de bout en bout.

### Anomalies constatées (code non modifié)

- **AN-07-01 (mineure)** : `httpErrorDetail` ne détaille pas les erreurs de validation. Le plan (Task 2, Step 2) attendait que la réponse `problem+json` avec `detail`, `title` **et erreurs de validation** soit « transformée en message lisible » ; le code ne lit que `detail` puis `title` : un ProblemDetails de validation ASP.NET (`title` générique « One or more validation errors occurred. », champ `errors`) donne uniquement le titre générique. Test écrit sur le comportement **actuel** (`Given_ProblemJsonWithValidationErrors_…_ReturnsTitleNotFieldMessages`) ; à décider (correction hors périmètre d'une itération sans changement fonctionnel).
- **AN-07-02 (mineure)** : `gatewayBaseUrlInterceptor` considère comme absolue toute URL commençant par `http` (`req.url.startsWith('http')`), y compris un chemin relatif tel que `httpfoo/bar`. Aucun appel actuel n'est concerné ; non couvert par un test (comportement non voulu à figer).
- **AN-07-03 (information)** : `http-error.util.ts` retourne des messages en anglais en dur, non traduits (Transloco n'est pas utilisé). Comportement actuel testé tel quel.

### Step 4 : vérification (Angular 19.2, Karma, 27/11/2026)

| Commande | Résultat |
| --- | --- |
| `npm ci` | OK (593 paquets installés ; aucun changement de `package.json` ni de `package-lock.json`) |
| `npm run build` (production) | OK. Bundle initial **1,17 Mo** brut (249,49 ko estimés transférés) ; avertissement de budget conservé (D13) : « bundle initial exceeded maximum budget. Budget 1.10 MB was not met by 74.81 kB » (seuil d'erreur 1,5 Mo non atteint). Aucun avertissement de dépréciation |
| `npx ng lint` | « All files pass linting. » (une erreur `no-this-alias` dans une première version d'un spec, corrigée dans le spec, aucune règle désactivée) |
| `npx ng test --watch=false --browsers=ChromeHeadless` | **97 tests, 97 SUCCESS** (Chrome Headless 158) ; aucun avertissement « no expectations » après correction |

**Référence pour la Task 8 : 97 tests** (95 + 2).

## Avancement Task 5 : Transloco `@jsverse` (9.5), avancée avant la Task 3

Décision D15 : Task 5 réalisée juste après le point d'arrêt 1 (Tasks 1 et 2), **sur Angular 19.2**, validée par l'utilisateur le 27/11/2026. Lot séparable des Tasks 1 et 2 (commit distinct).

### Livré

- `npm uninstall @ngneat/transloco` puis `npm install @jsverse/transloco@8` : `@jsverse/transloco` **8.4.0** (`^8.4.0` dans `package.json`). Le lock ne change que pour Transloco : disparition de `@ngneat/transloco`, `@ngneat/transloco-utils`, `replace-in-file`, `lodash.kebabcase` et de leurs dépendances imbriquées (`glob`, `minimatch`, `brace-expansion`, `fs-extra`, `flat`…) ; arrivée de `@jsverse/transloco`, `@jsverse/transloco-utils` et `@jsverse/utils`. Aucune autre dépendance n'a bougé.
- Imports `@ngneat/transloco` → `@jsverse/transloco` dans les **14 fichiers** de `src/` (liste : `app.component.spec.ts`, `app.config.ts`, `access-denied.component.ts`, `transloco-app.config.ts`, `transloco-http.loader.ts`, `app-breadcrumb.component.ts`, `admin-dashboard.component.ts`, `patient-detail`, `patient-form`, `patient-list`, `staff-detail`, `staff-form`, `staff-list` et `admin-shell.component.ts`). Une ligne modifiée par fichier ; CRLF préservés. Aucun des specs de la Task 2 n'importe Transloco : aucun fichier n'est touché par les deux lots, hormis la note, le plan et le README de réalisation.
- **Écarts d'API entre `@ngneat/transloco` 6 et `@jsverse/transloco` 8 : aucun** pour les symboles utilisés (`provideTransloco`, `TranslocoService`, `TranslocoPipe`, `TranslocoLoader`, `Translation`) : le code compile et se comporte à l'identique, sans autre modification que le nom du paquet. Aucun changement de configuration (`provideTransloco({ config, loader })`).
- Restent mentionnés `@ngneat/transloco` dans `Healthy.Dashboard/README.md` (lignes 20 et 58) et dans le `README.md` racine (ligne 185) : documentation, mise à jour à l'itération 08 (8.3.8, hors périmètre du plan). Le `package-lock.json` n'en contient plus.

### Vérification (Angular 19.2, Karma, 27/11/2026)

| Commande | Résultat |
| --- | --- |
| `npm ci` (après mise à jour du lock) | OK |
| `npm run build` | OK. Bundle initial **1,17 Mo** (248,96 ko transférés, contre 249,49 ko avant) ; avertissement de budget conservé (D13) : dépassement de **73,68 ko** (74,81 ko avant). Aucun avertissement de dépréciation |
| `npx ng lint` | « All files pass linting. » |
| `npx ng test --watch=false --browsers=ChromeHeadless` | **97 tests, 97 SUCCESS** (inchangé) |
| `git grep -n "@ngneat/transloco" -- Healthy.Dashboard` | Uniquement la documentation (`Healthy.Dashboard/README.md`, 2 lignes, voir ci-dessus) ; vide ailleurs, `package-lock.json` compris |
| `npm audit` | 82 avis au total (83 avant : un avis *moderate* en moins) ; **high + critical : 34 + 5, mêmes 81 couples avis/paquet qu'avant** (aucun disparu, aucun apparu). Aucune exception de `.github/audit-exceptions.md` à retirer (D12) |

### Recette et captures de référence

CT-07-005 (langue, persistance) **à jouer par l'utilisateur**. Pour que les captures de la recette de référence restent une vraie référence Angular 19 + `@ngneat/transloco`, elles doivent être prises **sur le commit d'avant la Task 5** (Tasks 1 et 2 commitées, Task 5 non appliquée). Alternative si les captures sont prises après le commit de la Task 5 : la référence devient « Angular 19 + `@jsverse/transloco` 8 », sans différence visuelle attendue (aucun changement de rendu ni de style) ; à consigner dans le cahier le jour de la prise.

## Ecarts au plan

- Task 1, Step 2 : le port 8080 n'est plus occupé (le plan prévoyait un blocage) ; la pile n'a cependant pas été démarrée par l'implémenteur et l'E2E n'a pas été rejoué en local (voir ci-dessus).
- Task 2, Step 2 : le cas « erreurs de validation » de `httpErrorDetail` n'est pas transformé par le code (AN-07-01).
- Task 2 : `initKeycloak` Keycloak activé non couvert en test unitaire (limite de keycloak-js, voir ci-dessus).
- `docs/SECURITE.md` modifié (une phrase) en conséquence de D9, non listé dans les fichiers de la Task 1.
- Ajout du fichier utilitaire `src/app/testing/environment-override.ts`, non listé au plan (aide commune aux specs, sans effet sur le build de l'application : `tsconfig.app.json` ne compile que `main.ts`).

## Reste a faire par l'utilisateur (point d'arrêt 1)

1. Démarrer la pile de recette et jouer **CT-07-001 à CT-07-008 sur Angular 19**, avec captures (cahier de recette).
2. Fermer la PR Dependabot `build-angular-22.3.0` (D10).
3. Relire et commiter les lots proposés dans le compte rendu.
4. Task 5 avancée (D15) : prendre les captures de référence sur le commit d'avant la Task 5, ou consigner l'alternative (voir « Avancement Task 5 »).
