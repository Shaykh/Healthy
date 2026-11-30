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
| D6 | Modernisation 9.8 optionnelle (réduite au zoneless), décidée au point d'arrêt 4 | Utilisateur, 27/11/2026 ; **tranchée le 27/11/2026 au point d'arrêt 7 : oui au passage en zoneless** (Task 9 Step 2 au point d'arrêt 8) |
| D7 | `keycloak-js` utilisé directement (pas de `keycloak-angular`) | Utilisateur, 27/11/2026 |
| D8 | Node.js 24 partout (jobs `frontend`, `quality`, `audit` ; `Healthy.Dashboard/Dockerfile` en `node:24-alpine` épinglé par digest), dès la Task 3 | Utilisateur, 27/11/2026 (question) |
| D9 | Utilisateur de recette `recette-user` ajouté au realm versionné (rôle realm `user` seul, mot de passe de développement `recette-dev-password`, e-mail vérifié, noms renseignés) | Utilisateur, 27/11/2026 (question) |
| D10 | Dependabot : `ignore` des montées majeures de `@angular/*`, `@angular-devkit/*`, `@schematics/angular`, `primeng`, `@primeuix/themes`, `angular-eslint`, `typescript`, `zone.js` ; posé en Task 1, retiré en Task 10 | Utilisateur, 27/11/2026 (question) |
| D11 | La CI est mise à jour dans le lot qui la casse, jamais reportée à la clôture | Utilisateur, 27/11/2026 (confirmation explicite) |
| D12 | Exceptions d'audit npm retirées dès que l'avis disparaît ; plus aucune exception npm sans justification nouvelle et datée à la clôture | Utilisateur, 27/11/2026 (confirmation explicite) |
| D13 | « Build sans avertissement » vise les dépréciations ; l'avertissement de budget est consigné à chaque étape, seuil relevé seulement par décision consignée | Utilisateur, 27/11/2026 (confirmation explicite) |
| D14 | Seuil de couverture du Dashboard décidé au point d'arrêt 4, sur la couverture mesurée sous Vitest | Utilisateur, 27/11/2026 (confirmation explicite) ; **tranchée le 27/11/2026 au point d'arrêt 7 : option 1, figer l'existant** (seuil lignes 75 %, plancher branches 52 %, `angular.json`) ; **cliquet relevé à 81 / 57 le 30/11/2026** (utilisateur), après les tests ajoutés au point d'arrêt 8, **puis à 86 / 73 le 30/11/2026** (utilisateur), après les tests ajoutés par le traitement de la revue 1 |
| D15 | **Task 5 (Transloco) avancée avant la Task 3**, sur Angular 19 : les `peerDependencies` de `@jsverse/transloco@8` acceptent Angular `>=16` (Task 1, Step 4) ; sépare le changement de bibliothèque des montées Angular | Utilisateur, 27/11/2026 |
| D16 | PrimeNG 22 passe sous licence commerciale (PrimeUI License, clé obligatoire) : **Task 6 suspendue** ; **Task 11** d'étude d'une bibliothèque de composants libre et open source pour remplacer PrimeNG, conclue par un ADR et une décision de l'utilisateur ; le lot de la Task 6 est conservé sur la branche locale `wip/07-angular-22-primeng-22` (commit `6006df2`) | Utilisateur, 27/11/2026 |
| D17 | Bibliothèque de composants : **Angular Material + CDK** (MIT ; `@angular/material@21.2.14` : pairs `^21 \|\| ^22`), conformément à l'ADR 0002 | Utilisateur, 27/11/2026 |
| D18 | Scénario **(a)** de l'ADR : remplacement **dans l'itération 07, sur Angular 21**, puis Task 6 réduite à la montée Angular 22 (lot suspendu réutilisé sans PrimeNG 22 ni `@primeuix/themes` 3), puis Tasks 7 à 10 ; nouvelle Task 12 ; points d'arrêt renumérotés (4 à 8) | Utilisateur, 27/11/2026 |
| D19 | Exceptions d'audit `brace-expansion` (5) : justification corrigée (outillage de build) et réexamen reporté au **31/01/2027** ; échéance effective de l'itération : 31/01/2027 | Utilisateur, 27/11/2026 |
| D20 | Icônes : `mat-icon` avec Material Symbols, police **auto-hébergée via npm** (aucun CDN externe) ; `primeicons` retiré | Utilisateur, 27/11/2026 |
| D21 | Notifications : **`MatSnackBar` accepté** (un message à la fois, file d'attente) ; changement de comportement consigné et recetté | Utilisateur, 27/11/2026 |
| D22 | Aspect : thème Material 3 proche de la palette actuelle ; recette sur le **comportement** (CT-07-001 à 008) ; **nouvelles captures** prises après la migration, nouvelle référence visuelle | Utilisateur, 27/11/2026 |
| D23 | **Passage en OnPush** : retrait des 15 `ChangeDetectionStrategy.Eager` (OnPush par défaut en Angular 22) et réactivation de la règle `@angular-eslint/prefer-on-push-component-change-detection` | Utilisateur, 27/11/2026 (point d'arrêt 8) |
| D24 | **ESLint 10 conservé** : `eslint` `~10.15` avec `@eslint/js` `~10.0.1` (choix de l'implémenteur au point d'arrêt 8 confirmé ; pas de retour à ESLint 9) | Utilisateur, 30/11/2026 |

## Avancement des taches

| Tâche | Statut |
| --- | --- |
| Task 1 : trace, environnement, cahier de recette de référence | Fait sauf le jeu des CT et les captures (à faire par l'utilisateur, sur Angular 19, avant la Task 3) |
| Task 2 : filet de tests unitaires | Fait (97 tests verts sur Angular 19.2 / Karma) |
| Task 5 : Transloco `@jsverse` (avancée avant la Task 3, validée par l'utilisateur le 27/11/2026) | Fait sur Angular 19 (97 tests verts) ; CT-07-005 à jouer par l'utilisateur |
| Task 3 : Angular 20 et Node 24 | Réalisée sauf la comparaison CT-07-001 à 008 aux captures (à jouer par l'utilisateur) ; commit `e567494` |
| Task 4 : Angular 21 | Réalisée sauf la comparaison CT-07-001 à 008 aux captures (à jouer par l'utilisateur) ; commit `275f457` |
| Task 6 : Angular 22 (sans PrimeNG 22) | **Reprise réduite faite** au point d'arrêt 6 : Angular 22.3 + Material 22.3, migrations de `ng update` comparées au lot suspendu (`wip/07-angular-22-primeng-22`, supprimable) ; vérifications faites sauf les CT-07-001 à 008 (recette de la Task 12 non jouée, captures de référence à prendre sur `f8ec977`) ; commits `81da42d` et `23a9b48` |
| Task 11 : étude d'une bibliothèque de composants libre (D16) | Faite : Steps 1 à 6 (ADR 0002 **accepté** le 27/11/2026, décisions D17 à D22) ; commits `40220bd` et `8ac9bf2` |
| Task 12 : remplacement de PrimeNG par Angular Material, sur Angular 21 (D17 à D22) | **En cours** : Steps 1 à 4 faits et commités (C1 `8159d17`, C2 `48f3394`) ; Steps 5 à 9 faits au point d'arrêt 5 (correctif AN-07-04, C3, C4, C5) ; commits `8159d17` à `0bef6a8` puis `f8ec977` ; Step 10 (recette, nouvelles captures) à faire par l'utilisateur |
| Task 7 : `@angular/build` ; Task 8 : Vitest | **Faites** au point d'arrêt 7 (un seul lot ; commits `961e23d` et `e0b2c88`) : 182 tests verts sous Vitest/jsdom, couverture mesurée (lignes 75,85 %, branches 52,12 %) et seuils D14 appliqués, CI `frontend` en `--coverage` ; D6 (zoneless) et D14 tranchées par l'utilisateur le 27/11/2026 |
| Tasks 9 et 10 | **Faites** au point d'arrêt 8 (lots C9 et C10 ; commits `75527d8`, `76cdd02`, `f5b81e2`, `62e5465`, `335dd07`, `d3dcd05`) : zoneless et OnPush (D6, D23), 203 tests verts + 1 échec attendu documenté (AN-07-05, corrigée ensuite : 205 verts), couverture 81,94 % / 57,91 %, audit à 0 vulnérabilité et 0 exception, bloc `ignore` Dependabot retiré, ESLint 10 ; **recette (étape 10 de la Task 12 et CT-07-001 à 008 sur l'état final) et CI de la PR à faire par l'utilisateur** |

**Point d'arrêt 1 : tâches 1 et 2.** (Historique : rien n'était commité à ce point d'arrêt ; depuis, tout est commité jusqu'à `d3dcd05`, voir le tableau ci-dessus.)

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

## Avancement Task 3 : Angular 20 et Node 24 (9.2)

### Étapes réalisées

- **Step 1 : `ng update`.** `npx ng update @angular/core@20 @angular/cli@20 angular-eslint@20` a d'abord échoué : `typescript-eslint` 8.33.1 exige `typescript <5.9` alors qu'Angular 20 installe TypeScript 5.9.3 (« Incompatible peer dependencies found »). Choix : monter `typescript-eslint` en 8.x courant (`npm install -D typescript-eslint@8` → 8.74.0, peer `typescript >=4.8.4 <6.1.0`), puis relancer avec **`--allow-dirty`** (l'arbre contenait cette modification de `package.json`, rien n'est commité). Versions obtenues : Angular 20.3.35, CLI 20.3.43, `angular-eslint` 20.7.0, TypeScript 5.9.3, `zone.js` 0.15.1.
  - Migrations **appliquées** : `@angular/cli` : « Update workspace generation defaults to maintain previous style guide behavior » (bloc `schematics` ajouté à `angular.json` : `type` des composants, directives et services, `typeSeparator` « . » des gardes, intercepteurs, modules, pipes et résolveurs : conserve le style de nommage existant, sans effet sur l'application) ; `angular-eslint` : « Updates @angular-eslint to v20 » (`package.json`). **Sans changement** : `provideServerRendering` vers `@angular/ssr` (2 migrations), `moduleResolution` `bundler`, suppression de la configuration Karma par défaut, `DOCUMENT` vers `@angular/core`, `InjectFlags`, `TestBed.get`, `BootstrapContext` (`main.server.ts`).
  - Migrations **optionnelles proposées et refusées** : nouveau système de build (`use-application-builder`, `@angular/build` : Task 7) ; conversion au control flow (`control-flow-migration` : déjà en `@if` / `@for`, sans objet) ; `router-current-navigation` (aucun usage de `Router.getCurrentNavigation`, non lancée). Aucune bascule vers Vitest ni vers le zoneless n'a été proposée.
  - `eslint.config.js` : inchangé, `ng lint` vert sans modification de règle.
- **Step 2 : PrimeNG.** `primeng@20.4.0` ; `@angular-devkit/build-angular` 20.3.43 (monté par `ng update`). `npm install primeng@20` seul échoue (ERESOLVE) : PrimeNG 20 exige `@angular/animations` et `@angular/cdk` en `^20`, jusque-là présents seulement comme pairs installés automatiquement en 19.x. Ils sont donc **déclarés explicitement** dans `package.json` (`@angular/animations` `^20.3.35`, `@angular/cdk` `^20.2.14`) : ce sont des dépendances que PrimeNG impose déjà, pas un nouveau choix de bibliothèque. `@primeuix/themes` reste en 2.0.3 (passage en 3.x : Task 6). Avertissement npm : `@angular/animations` est déprécié à partir de 20.2 (remplacé par `animate.enter` / `animate.leave`) ; l'application l'utilise via `provideAnimationsAsync()` et PrimeNG 20 en dépend en pair : **à traiter avec Angular 22 / PrimeNG 22** (aucun avertissement de compilation).
  - **Guide de migration PrimeNG 20** (`primeng.dev/migration/v20`) : « aucun changement cassant » ; suppressions de composants (Calendar, Dropdown, InputSwitch, OverlayPanel, Sidebar, Chips, TabView…, remplacés par DatePicker, Select, etc.) et de propriétés (`Table` : `responsive`, `autoLayout`, `scrollDirection`, `virtualRowHeight` ; `Dialog` : `positionLeft`, `responsive`, `breakpoint`…). Le Dashboard utilise uniquement `api`, `breadcrumb`, `button`, `card`, `config`, `confirmdialog`, `dialog`, `inputtext`, `progressspinner`, `table`, `tag`, `toast`, `toolbar` : **aucun usage** des éléments supprimés (recherche dans `src/`) ; aucun changement de code applicatif. **Dépréciations (retrait annoncé en v22) à traiter en Task 6** : `pTemplate` (21 occurrences, à remplacer par `ng-template`) et `styleClass` (21 occurrences, remplaçable par `class` sur les hôtes) ; `@primeng/themes` n'est pas utilisé (déjà `@primeuix/themes`).
- **Step 3 : Node 24 (D8, D11).** `node-version: 24` dans les jobs `frontend`, `quality` et `audit` de `ci.yml` (3 lignes). `Healthy.Dashboard/Dockerfile` : `node:24-alpine@sha256:116b800c3754b440ee0aa3ed2f20f5bf3d99a554bfd9adeea09ea8017f6e85f5` (digest de l'**index multi-architecture**, relevé le 27/11/2026 par `docker buildx imagetools inspect node:24-alpine` ; l'image contient **Node v24.22.3**, npm 11.19.1, Alpine 3.24 ; remplace `node:22-alpine@sha256:1314fb30…`). Plus aucune référence à Node 22 dans `.github/`, `docker-compose*` ni le Dockerfile (seuls `ci.yml` et le Dockerfile étaient concernés ; `images.yml` construit depuis le Dockerfile).

### Step 4 : vérification (Angular 20.3, Karma, Node 24.22.1)

| Commande | Résultat |
| --- | --- |
| `npm ci` | OK (lock cohérent) |
| `npm run build` | OK. Bundle initial **1,22 Mo** (255,90 ko transférés ; 1,17 Mo avant) ; avertissement de budget conservé (D13), dépassement de **116,49 ko** (73,68 ko avant : +42,8 ko, PrimeNG 20) ; seuil d'erreur (1,5 Mo) non atteint. Aucun avertissement de dépréciation à la compilation |
| `npx ng lint` | « All files pass linting. » |
| `npx ng test --watch=false --browsers=ChromeHeadless` | **97 / 97 SUCCESS** (aucun test modifié) |
| `docker build -f Healthy.Dashboard/Dockerfile .` (WSL, copie hors `/mnt/c` sans `node_modules`, `.angular`, `dist`) | OK (étape de build `node:24-alpine`, image nginx finale) ; image de test supprimée ensuite |
| `npm audit` | **82 → 33 avis** (24 moderate, 9 high, **0 critical** ; avant : 1 low, 43 moderate, 34 high, 5 critical). High / Critical : **81 → 23 couples** avis / paquet, tous couverts par une exception active |

**Audit (D12)** : 58 exceptions de `.github/audit-exceptions.md` retirées (les couples avis / paquet n'apparaissent plus) ; **23 restent** : `brace-expansion` (5, réexamen 31/12/2026) et 18 avis d'outillage de build (`engine.io`, `fast-uri`, `immutable`, `lodash`, `socket.io-parser`, `source-map-js`, `tmp`, `ws`), réexamen 31/01/2027. Format et colonnes inchangés. Contrôle fait par un script équivalent à `check-audit.sh` (absence de `jq` sur le poste) : 0 avis non couvert.

### Non fait : comparaison aux captures (CT-07-001 à 008)

Les captures de référence **n'existent pas encore** (`docs/realisation/recette/captures/iteration-07/` absent) : elles restent à prendre sur `f3589de` (Tasks 1-2, Transloco `@ngneat`) ou `a9f0e8c` (Task 5, Transloco `@jsverse`) par un **checkout séparé** (par exemple `git worktree add ../healthy-ref a9f0e8c`, avec son propre `npm ci`), avant de comparer. Les comparaisons de la Task 3 sont **« à jouer » par l'utilisateur** ; le Step 4 de la Task 3 du plan reste donc décoché (build, lint, tests, `docker build` et audit sont faits).

### Séparation avec la Task 4

Pas de commit intermédiaire possible côté implémenteur : `package.json`, `package-lock.json` et `angular.json` seraient mélangés entre les Tasks 3 et 4. **Arrêt après la Task 3 vérifiée** pour que l'utilisateur la commite ; la Task 4 reprend ensuite sur un arbre propre (sans `--allow-dirty` a priori).

### Anomalies et points d'attention

- `ng update` impose des pairs compatibles : `typescript-eslint` récent nécessaire pour TypeScript 5.9 (voir Step 1).
- `package.json` et `package-lock.json` : fins de ligne CRLF rétablies après `ng update` (qui les avait réécrits en LF).
- Le bundle initial gagne 43 ko avec PrimeNG 20 ; budget à suivre aux Tasks 4 et 6 (D13).

## Avancement Task 4 : Angular 21 (9.3)

Réalisée sur l'arbre propre après le commit de la Task 3 (`e567494`) : `ng update` sans `--allow-dirty`.

### Step 1 : `ng update` et PrimeNG 21

- `npx ng update @angular/core@21 @angular/cli@21 angular-eslint@21` : Angular 21.2.26, CLI 21.2.31, `@angular-devkit/build-angular` 21.2.31, `angular-eslint` 21.4.0 ; TypeScript reste en 5.9.3 (`~5.9.3`, accepté par Angular 21). Aucune erreur de pairs.
  - Migrations **appliquées** : aucune n'a modifié de fichier (« No changes made » pour toutes) : suppression de la configuration Karma par défaut, `moduleResolution` `bundler`, `lib` `es2022` des tsconfig, `BootstrapContext` (`main.server.ts`), `ApplicationConfig` déplacé vers `@angular/core`, options de bootstrap dépréciées vers des providers, conversion au control flow, `Router.lastSuccessfulNavigation` en signal. Aucune migration `angular-eslint` à exécuter ; `eslint.config.js` inchangé.
  - Migrations **optionnelles proposées et refusées** : `use-application-builder` (`@angular/build` : Task 7) ; `router-current-navigation` (aucun usage de `Router.getCurrentNavigation`). Aucune bascule vers Vitest ni vers le zoneless proposée.
- `npm install primeng@21 @angular/cdk@^21` : PrimeNG **21.1.10**, `@angular/cdk` 21.2.14. `@angular/animations` aligné en 21.2.26 par `ng update` : PrimeNG 21 ne le demande plus en pair, mais l'application l'utilise encore via `provideAnimationsAsync()` (`app.config.ts`) : conservé.
- **Guide de migration PrimeNG 21** (`primeng.dev/migration/v21`) : un seul changement cassant, `showTransitionOptions` et `hideTransitionOptions` ne fonctionnent plus (passage aux animations CSS natives ; propriétés encore acceptées, valeurs ignorées silencieusement) : **aucun usage dans `src/`** ; aucune suppression d'API. Dépréciations (retrait annoncé en v22) : les deux options ci-dessus, noms d'attributs des *pass-through* de directives (`ptInputText` → `pInputTextPT`), `contextMenuSelectionMode` (Tree, TreeTable, Table) : aucun usage. Notes : `provideAnimationsAsync` « peut être retiré » (côté PrimeNG) ; `@primeuix/themes` et `@primeuix/styles` doivent être en 2.0.2 ou plus : `@primeuix/themes` 2.0.3 convient (passage en 3.x : Task 6). **Aucun code applicatif modifié.** Restent à traiter en Task 6 : `pTemplate` (21 occurrences) et `styleClass` (21 occurrences) hérités de la v20, et l'éventuel retrait de `provideAnimationsAsync()` avec `@angular/animations` (à valider avec la recette, car il touche toutes les animations de PrimeNG).
- **Correction de la Task 3 : plage de `typescript-eslint`.** La Task 3 avait laissé `"^8.33.1"` dans `package.json` alors que 8.74.0 est installé et que l'itération 06 fige ces outils en `~`. Plage alignée en **`~8.74.0`** (version effectivement installée et requise par `angular-eslint` 21 / TypeScript 5.9) ; le lock est cohérent (`npm install -D typescript-eslint@~8.74.0` : « up to date »).

### Step 2 : vérification (Angular 21.2, Karma, Node 24.22.1)

| Commande | Résultat |
| --- | --- |
| `npm ci` | OK |
| `npm run build` | OK. Bundle initial **1,26 Mo** (263,84 ko transférés ; 1,22 Mo en Angular 20, 1,17 Mo en Angular 19) ; avertissement de budget conservé (D13), dépassement de **155,52 ko** (116,49 ko en Task 3, 73,68 ko en Angular 19) ; marge restante avant le seuil d'erreur de 1,5 Mo : environ 240 ko. Aucun avertissement de dépréciation à la compilation |
| `npx ng lint` | « All files pass linting. » |
| `npx ng test --watch=false --browsers=ChromeHeadless` | **97 / 97 SUCCESS** (aucun test modifié) |
| `docker build -f Healthy.Dashboard/Dockerfile .` (WSL, copie hors `/mnt/c`) | OK ; image de test supprimée ensuite |
| `npm audit` | 34 avis (26 moderate, 8 high, 0 critical) contre 33 en Task 3 ; High / Critical : **23 → 21 couples** avis / paquet, tous couverts |

**Audit (D12)** : 2 exceptions retirées (`GHSA-v56q-mh7h-f735` et `GHSA-xvcm-6775-5m9r`, paquet `immutable`) ; **21 restent** (`brace-expansion` 5, réexamen 31/12/2026 ; 16 avis d'outillage de build, réexamen 31/01/2027). Format et colonnes inchangés ; 0 avis non couvert (script équivalent à `check-audit.sh`, `jq` absent du poste).

**Non fait** : comparaison CT-07-001 à 008 aux captures de référence, toujours absentes (voir le cahier : checkout séparé de `a9f0e8c`) : **à jouer par l'utilisateur** ; le Step 2 de la Task 4 du plan reste donc décoché (build, lint, tests, `docker build` et audit sont faits).

### Points d'attention

- Le bundle initial grossit à chaque étape (+91 ko depuis Angular 19) : le budget d'avertissement reste dépassé (D13) ; à suivre en Task 6 (PrimeNG 22), seuil d'erreur à 1,5 Mo.
- `package.json` : fins de ligne CRLF rétablies après `ng update` (qui le réécrit en LF), `package-lock.json` idem.

## Avancement Task 6 : Angular 22, PrimeNG 22 et `@primeuix/themes` 3 (9.4)

> **POINT BLOQUANT À TRANCHER PAR L'UTILISATEUR AVANT TOUT COMMIT : licence de PrimeNG 22.** Voir « Constat de licence » ci-dessous. Le lot est réalisé et vérifié dans l'arbre de travail, mais il ne doit pas être commité tant que la décision n'est pas prise.

### Step 1 : `ng update` et PrimeNG

- `npx ng update @angular/core@22 @angular/cli@22 angular-eslint@22` refuse d'abord de s'exécuter : `primeng` 21 déclare des pairs `@angular/* ^21` incompatibles avec 22 (impasse circulaire avec `primeng@22`, qui exige Angular 22). Lancé avec **`--force`** (consigné), puis `npm install primeng@22 @primeuix/themes@3 @angular/cdk@^22`. Versions : Angular 22.3.0, CLI et `@angular-devkit/build-angular` 22.3.0, `angular-eslint` 22.8.0, TypeScript **6.0.3** (`~6.0.3`, posé par `ng update` ; `typescript-eslint` reste en `~8.74.0`, dont le pair TypeScript est `<6.1`), PrimeNG **22.1.5**, `@primeuix/themes` **3.1.1**, `@angular/cdk` 22.3.0.
- **Migrations appliquées par `ng update`** (la sortie du terminal n'a été conservée que pour ses 70 dernières lignes ; les migrations ayant modifié des fichiers sont toutes recensées par `git diff`) :
  - « Adds `ChangeDetectionStrategy.Eager` to all components » : 11 composants (`app.component.ts`, `access-denied`, `app-breadcrumb`, `admin-dashboard`, `admin-shell`, formulaires, listes et détails Patients et Staff) reçoivent `changeDetection: ChangeDetectionStrategy.Eager`. Raison : Angular 22 rend `OnPush` par défaut ; `Eager` conserve le comportement actuel (détection par Zone). **Conservé tel quel.**
  - « Adds `withXhr` to `provideHttpClient` » : `app.config.ts` et 4 specs (`http-interceptors`, `gateway-health.service`, `patient-api.service`, `staff-api.service`) : Angular 22 utilise `fetch` par défaut ; `withXhr()` conserve le backend XHR actuel. Le formatage a été remis en forme (un argument par ligne). **Conservé** (les specs de la Task 2 sont modifiés par cette migration : changement mécanique, aucun test supprimé ni affaibli).
  - « Disables the `nullishCoalescingNotNullable` and `optionalChainNotNullable` extended diagnostics » : `tsconfig.app.json` et `tsconfig.spec.json` (`extendedDiagnostics.checks`, `suppress`). Conserve le comportement actuel du compilateur.
  - « Add `istanbul-lib-instrument` to devDependencies if Karma is used » : `package.json` (`^6.0.3`).
  - Sans changement : `canMatch` (3ᵉ argument), hydratation (`withNoIncrementalHydration`), sorties dupliquées, chaînage optionnel (`$safeNavigationMigration`), `strictTemplates`, `trustProxyHeaders`, configuration du workspace.
  - Optionnelles **proposées et refusées** : `migrate-karma-to-vitest` (Task 8), `use-application-builder` (`@angular/build`, Task 7), `use-library-builder` (sans objet : aucune bibliothèque). Aucune bascule vers le zoneless proposée.
- **Règle `angular-eslint` 22 `prefer-on-push-component-change-detection`** : elle signale les 11 `Eager` posés par la migration (11 erreurs). Décision consignée : **règle désactivée** dans `eslint.config.js` (commentaire en français expliquant l'écart), jusqu'à la décision sur OnPush / zoneless (Task 9, point d'arrêt 5). Alternative écartée à ce stade : retirer `Eager` et passer en OnPush par défaut, ce qui changerait le comportement sans recette ni tests de composants. Seule règle modifiée de l'itération à ce stade.

### Step 2 : PrimeNG 22 et thème

**Guide PrimeNG 22** (`primeng.dev/migration/v22`) : retraits (dépréciés en v20 et v21) : `pTemplate`, `styleClass` des composants à hôte, `@primeng/themes`, `inputStyle`, **sélecteurs en camelCase**, `pButton` (`iconPos`, `loadingIcon`, `icon`, `label`, `buttonProps`), `badgeClass`, `Table` `responsiveLayout`, `showTransitionOptions` et `hideTransitionOptions`, noms d'attributs *pass-through* (`ptInputText`), etc. Nouveautés : **base de 16 px** (les `rem` supposent une racine à 16 px au lieu de 14 px ; chaque preset fournit une variante *compat* calibrée sur 14 px) ; animations d'entrée et sortie du Toast. Dépréciations (retrait en v24) : sans usage dans `src/`.

Changements de code applicatif, **un par un et justifiés** :

| Fichier(s) | Changement | Raison |
| --- | --- | --- |
| `admin-dashboard.component.html` | `<p-progressSpinner>` → `<p-progress-spinner>` | Sélecteur camelCase retiré en v22 (erreur NG8001 constatée) |
| `patient-detail.component.html`, `staff-detail.component.html` | `<p-confirmDialog />` → `<p-confirm-dialog />` | Idem |
| 4 gabarits (`admin-dashboard`, `patient-list`, `staff-list`, `staff-detail`) | 21 `<ng-template pTemplate="x">` → `<ng-template #x>` (`header`, `body`, `emptymessage`, `start`, `end`, avec `let-row` conservé) | `pTemplate` retiré : remplacement officiel par une variable de référence de gabarit |
| `admin-dashboard`, `patient-list`, `staff-list`, `staff-detail` (`.html`) | `styleClass` → `class` sur `p-card`, `p-toolbar`, `p-table` ; sur `p-table`, `styleClass="p-datatable-sm …"` → `size="small" class="…"` | `Card`, `Toolbar` et `Table` n'ont plus d'entrée `styleClass` (un attribut `styleClass` statique n'aurait plus aucun effet, sans erreur de compilation) ; la classe d'hôte de ces composants porte désormais directement le style (`p-datatable-sm` est produit par `size="small"`). Constaté en rendu : `class="patient-table p-component p-datatable p-datatable-sm"`, `class="patient-toolbar p-component p-toolbar"`, `class="hd-metric-card p-card p-component"` |
| `app.config.ts` | `Aura` → `AuraCompat` (`@primeuix/themes/aura-compat`) | **Rendu identique visé** : le dépôt ne fixe pas la taille de police racine (16 px par défaut du navigateur) ; les tokens du preset Aura 3 sont calibrés pour 16 px, ceux de l'ancien Aura pour 14 px. La variante *compat* reproduit l'ancien dimensionnement. Passer au preset standard `Aura` réduirait les composants (~12 %) : décision de design à prendre plus tard |
| `app.config.ts`, `package.json` | retrait de `provideAnimationsAsync()` et désinstallation de `@angular/animations` | PrimeNG 22 n'en dépend plus (animations CSS natives) ; l'application n'utilise aucune animation Angular (`trigger`, `[@…]`) ; `@angular/animations` est déprécié. Constaté : build sans erreur ; le build échouait en revanche (`Could not resolve "@angular/animations/browser"`) tant que le fournisseur restait sans le paquet |

**Conservés volontairement** : `styleClass` sur `p-button` (5, `shell__nav-btn`, `shell__auth-btn`) et `p-breadcrumb` (1, `app-breadcrumb__p`) : l'entrée `styleClass` existe toujours dans les types de PrimeNG 22.1.5 et la classe doit rester sur l'élément interne (`.shell__nav-btn.p-button`, `.app-breadcrumb__p.p-breadcrumb` dans les feuilles de style) ; aucun avertissement. Aucun test existant n'a été supprimé ni affaibli.

### Constat de licence (point bloquant)

- **PrimeNG 22.1.5 et `@primeuix/themes` 3.1.1 ne sont plus sous licence MIT** : `LICENSE.md` « PrimeUI License », bibliothèques commerciales de PrimeTek, deux licences : *Community* (gratuite si l'organisation a moins de 1 M USD de chiffre d'affaires annuel, moins de 5 développeurs, moins de 10 employés et moins de 3 M USD de financement ; renouvellement annuel par confirmation d'éligibilité ; particuliers, étudiants, organisations à but non lucratif et projets open source non commerciaux admis) ou *Commercial* (payante, par développeur). **Une clé de licence est exigée** (vérification hors ligne, sans télémétrie). Sans clé valide, `providePrimeNG` affiche `console.warn("[PrimeUI] PrimeUI license is not configured.")` et **un bandeau rouge « Invalid PrimeUI License » est injecté dans la page** (`#p-license-host`, constaté au rendu en mode production servi localement).
- PrimeNG 19, 20 et 21 (`19.1.4`, `20.4.0`, `21.1.10`, vérifiés par `npm pack`) restent sous **licence MIT** sans vérification de clé ; `@primeuix/themes` 2.0.3 est MIT.
- **Conflit avec les règles de l'itération** : règle 8 de `docs/realisation/README.md` (« dépendances externes sous licence libre (MIT, Apache 2.0, BSD), sauf décision consignée dans la note d'itération ») et critère d'acceptation du plan (« `primeng` en 22.x »). Aucune décision n'est consignée : **à trancher par l'utilisateur**.
- Options (à décider, rien n'est fait) :
  1. **Accepter la licence PrimeUI Community** (si l'organisation y est éligible) : consigner la décision (règle 8), obtenir la clé et la fournir à `providePrimeNG({ license })` sans la committer en clair (variable d'exécution `env.js` / secret de CI, à concevoir) ; le renouvellement annuel est une charge d'exploitation.
  2. **Licence commerciale** : idem avec achat.
  3. **Rester sur PrimeNG 21 (MIT)** : Angular 21 (maintenu) + PrimeNG 21 + `@primeuix/themes` 2 ; l'itération s'arrêterait à la Task 4 pour la montée Angular, avec un critère d'acceptation 22.x à réviser. (Angular 22 avec PrimeNG 21 déclare des pairs `^21` incompatibles : à écarter.)
  4. **Remplacer PrimeNG** par une bibliothèque libre : hors périmètre de cette itération.
- L'état de l'arbre de travail est le lot « Angular 22 + PrimeNG 22 » complet ; en cas d'option 3, il faudra le jeter (`git checkout`) ; en cas d'option 1 ou 2, il manquera la clé de licence et la décision consignée avant commit.

### Step 3 : vérification (Angular 22.3, Karma, Node 24.22.1)

| Commande | Résultat |
| --- | --- |
| `npm ci` | OK |
| `npm run build -- --configuration production` | OK. Bundle initial **1,41 Mo** (273,10 ko transférés ; 1,26 Mo en Angular 21) ; avertissement de budget conservé (D13) : dépassement de **308,01 ko** (155,52 ko en Task 4) ; **marge avant le seuil d'erreur de 1,5 Mo : environ 90 ko** ; seuil non relevé. **Aucun avertissement de dépréciation** |
| `npx ng lint` | « All files pass linting. » (avec la règle `prefer-on-push-component-change-detection` désactivée, voir Step 1) |
| `npx ng test --watch=false --browsers=ChromeHeadless` | **97 / 97 SUCCESS** |
| `docker build -f Healthy.Dashboard/Dockerfile .` (WSL, copie hors `/mnt/c`) | OK ; image de test supprimée |
| `npm audit` | **9 avis** (2 moderate, 7 high, 0 critical) contre 34 en Task 4 ; High / Critical : **21 → 20 couples**, tous couverts |
| Démarrage local (`ng serve --configuration production`, Keycloak désactivé par défaut de `environment.ts`, Chrome headless `--dump-dom`) | **Constat de démarrage, pas une recette.** `/`, `/patients` et `/access-denied?policy=RequireAdmin` se rendent sans erreur de compilation ni erreur console (seules lignes : « [vite] connected » et l'avertissement de licence PrimeUI) ; `p-toolbar`, `p-table` (`p-datatable-sm`), `p-card` et `p-dialog` présents ; le serveur de test a été arrêté ensuite |

**Audit (D12)** : 1 exception retirée (`GHSA-68fv-2mgg-jv7q`, `source-map-js`) ; **20 restent** : `brace-expansion` 5 (réexamen 31/12/2026), `engine.io` 3, `fast-uri` 8, `lodash` 1, `socket.io-parser` 1, `tmp` 1, `ws` 1 (réexamen 31/01/2027). Format et colonnes inchangés ; 0 avis non couvert (script équivalent à `check-audit.sh`).

**Non fait** : comparaison CT-07-001 à 008 aux captures (toujours absentes ; checkout séparé de `a9f0e8c`) : **à jouer par l'utilisateur** ; le Step 3 de la Task 6 reste décoché. Écrans les plus exposés pour la recette : tableau de bord (cartes `p-card`, tableau des sondes, spinner), listes Patients et Staff (barre d'outils, tableaux en `size="small"`, pagination, pop-up de création), détails Patients et Staff (cartes, tableau du planning, boîte de confirmation de suppression, toasts), shell (boutons de navigation, fil d'Ariane) ; **aspect général lié au thème** (`AuraCompat`, dimensions et couleurs) et **bandeau de licence**.

### Points d'attention

- `ng update` réécrit `package.json`, `package-lock.json` et les composants migrés en LF : CRLF rétablis sur tous les fichiers modifiés.
- Le bundle initial gagne 160 ko avec PrimeNG 22 et le thème 3 (preset `aura-compat` plus volumineux) ; il reste ~90 ko avant l'erreur de budget.
- TypeScript 6 avec `typescript-eslint` 8.74 : lint vert, aucun avertissement.

## Avancement Task 11 : étude d'une bibliothèque de composants libre (D16)

### Contexte et décision D16

Le 27/11/2026, l'utilisateur a décidé de ne pas dépendre d'une bibliothèque commerciale ni d'une clé (D16) : **Task 6 suspendue** (PrimeNG 22 et `@primeuix/themes` 3 sous « PrimeUI License », clé obligatoire, bandeau « Invalid PrimeUI License » ; voir « Avancement Task 6 »). Le lot réalisé de la Task 6 est conservé sur la branche locale **`wip/07-angular-22-primeng-22`** (commit `6006df2`, non poussée) ; `iteration/07_migration_angular` est revenue en Angular 21 + PrimeNG 21 (MIT). La Task 11 étudie le remplacement de PrimeNG et se conclut par l'ADR `docs/adr/0002-bibliotheque-composants-dashboard.md` (statut « Proposé ») et la décision de l'utilisateur (Step 6, point d'arrêt).

### Réalisé (Steps 1 à 5)

- **Step 1 : besoin.** Inventaire du plan vérifié sur le code (Angular 21) et complété : 73 éléments PrimeNG dans 10 gabarits ; **aucun tri** dans `p-table` (hypothèse du plan corrigée) mais **2 tables serveur** (Patients, Staff : `[lazy]`, paginateur, `rowsPerPageOptions` 10/20/50, libellé de page via Transloco, `TableLazyLoadEvent`) et 2 tables simples ; `ConfirmationService` (2 appels, `acceptButtonStyleClass`), `MessageService` (21 appels `add`, `life` 8000 ms sur erreur, empilement), `MenuItem` (fil d'Ariane) ; 27 icônes `primeicons` ; 42 `var(--p-…)` dans 7 feuilles de style et 4 sélecteurs `::ng-deep` sur des classes `.p-*` ; aucune classe PrimeFlex/Tailwind réelle (`w-full` défini à la main, `justify-start` sans effet) ; aucun spec n'importe PrimeNG.
- **Steps 2 et 3 : candidats et grille.** Angular Material + CDK, NG-ZORRO, Taiga UI, Spartan UI, ng-bootstrap, Clarity (ngx-bootstrap cité, non étudié en détail). Licences, pairs `@angular/core`, dates, étoiles, téléchargements : relevés au registre npm, aux `LICENSE` des dépôts et à l'API GitHub le 27/11/2026 ; recherche textuelle de mécanismes de clé ou de télémétrie dans les archives npm (aucun trouvé) ; installabilité avec `@angular/core` 21 et 22 par `npm install --dry-run` hors dépôt (Taiga UI sur Angular 21 exige de fixer `@angular/cdk@21`). Détail et sources : annexe de l'ADR. Constat accessoire : `primeicons` 8.x déclare « SEE LICENSE IN LICENSE.md » sans fichier de licence dans l'archive (non vérifié) ; 7.0.0 est MIT.
- **Step 4 : preuve de faisabilité (faite, jetable).** Quatre projets générés dans `%TEMP%` (aucun fichier ajouté au dépôt) : écran représentatif construit avec PrimeNG 21, Angular Material 21 et NG-ZORRO 21, build de production Angular 21 : bundle initial **91,97 ko** (application vide), **1,14 Mo** (PrimeNG), **667,28 ko** (Material), **1,44 Mo** (NG-ZORRO). Taiga UI et Spartan UI non mesurés (écartés pour d'autres raisons, voir l'ADR). Les prototypes ont été conservés hors dépôt et ne sont pas commités.
- **Step 5 : ADR.** `docs/adr/0002-bibliotheque-composants-dashboard.md` : contexte, besoin, options, grille, **recommandation Angular Material + CDK** (MIT, pairs `^21 || ^22` : migration possible sur Angular 21 puis passage à Angular 22 sans changer de bibliothèque ; prototype 667 ko contre 1,14 Mo pour PrimeNG), alternative NG-ZORRO, conséquences, plan de migration chiffré (environ 12 jours-personne, hypothèse), scénarios (a) dans l'itération 07 (tient avec une marge d'environ 3 jours ouvrés avant le 31/12/2026, très sensible aux aléas) et (b) itération dédiée (Angular 21 supporté en LTS jusqu'en 06/2027), faisabilité des Tasks 7 à 10 sur Angular 21 (builder `@angular/build`, Vitest par `@angular/build:unit-test`, zoneless : faisables ; zoneless avec Material non vérifié), questions pour la décision.

### Constat annexe : exceptions d'audit `brace-expansion`

Les 5 exceptions `brace-expansion` (réexamen **31/12/2026**) ne disparaissent pas avec Angular 22 (encore présentes dans le lot suspendu) et proviennent de l'outillage (`@angular/cli` → `pacote` → `glob` / `minimatch`, `eslint`, `typescript-eslint`), alors que leur justification les présente comme une dépendance d'exécution corrigée par la montée vers Angular 22 : **justification à corriger et date à réexaminer avant le 31/12/2026** quel que soit le scénario (D12). Traité au Step 6 (décision D19 ci-dessous) : justification corrigée et date de réexamen reportée au 31/01/2027.

### Step 6 : décision de l'utilisateur (27/11/2026)

L'ADR 0002 est **accepté** (statut, date et décideur mis à jour) avec les décisions D17 à D22 ci-dessus : Angular Material + CDK, scénario (a), exceptions `brace-expansion` corrigées, `mat-icon` avec Material Symbols auto-hébergées, `MatSnackBar`, thème Material 3 proche de la palette actuelle et nouvelles captures de référence après migration.

Conséquences appliquées au plan (`planning/iteration-07-migration-angular.md`) : but, architecture, pile technique, périmètre, choix de cadrage (D17 à D22), livrables, critères d'acceptation, risques, dépendances, décision de sortie et exécution mis à jour ; **Task 12** créée (remplacement de PrimeNG sur Angular 21, 5 commits verts C1 à C5) ; **Task 6** reformulée (Angular 22 et Material 22, réutilisation du lot `wip/07-angular-22-primeng-22`, sans PrimeNG 22 ni `@primeuix/themes`) ; points d'arrêt renumérotés : 4 (Task 12, Steps 1 à 4), 5 (Task 12, Steps 5 à 10), 6 (Task 6 réduite), 7 (Tasks 7 et 8, D6 et D14), 8 (Tasks 9 et 10).

**Exceptions d'audit `brace-expansion` (D19).** Chaîne vérifiée le 27/11/2026 sur l'arbre Angular 21 par `npm ls --package-lock-only --all brace-expansion` et `npm audit --json` : les cinq avis (`GHSA-3jxr-9vmj-r5cp`, `GHSA-6j4f-fj2g-mc7p`, `GHSA-mh99-v99m-4gvg`, `GHSA-qhr7-859c-m2p7`, `GHSA-rgw5-rvv9-x895`) visent `brace-expansion <=1.1.20` ; seule la copie hoistée `brace-expansion@1.1.12` est concernée, atteinte par `eslint@9.39.5` → `minimatch@3.1.5` ; les copies `5.1.0` (via `@angular/cli` → `pacote` → `glob` / `minimatch` / `ignore-walk` / `tuf-js`, et `typescript-eslint` → `@typescript-eslint/typescript-estree` → `minimatch@11`) ne sont pas dans la plage touchée. Les six copies sont marquées `dev` dans `package-lock.json` ; l'image nginx ne contient que `dist/healthy-dashboard/browser`. `.github/audit-exceptions.md` : justification des cinq lignes réécrite (outillage de build, chaîne ci-dessus, correctif à examiner en Task 10 : `brace-expansion` 1.1.21 ou plus, indiqué disponible par `npm audit`) et réexamen au **2027-01-31** ; format et colonnes conservés ; constat : 21 exceptions sur 21 au 31/01/2027, aucune au 31/12/2026.

**Calendrier et effort révisés** (hypothèses de l'ADR) : Task 12 environ 12 jours-personne, Task 6 réduite 1 jour, Tasks 7 à 10 environ 5 à 6 jours : 18 à 19 jours-personne. Jours ouvrés restants au 27/11/2026 : environ 23 jusqu'au 31/12/2026 (marge d'environ 4 jours) et environ 43 jusqu'au 31/01/2027 (marge d'environ 24 jours) ; échéance effective : 31/01/2027.

**Points restant à décider** (plus tard, non bloquants pour la Task 12) : sort de `justify-start` (supprimée ou définie, Task 12 Step 7) ; correctif de fond de `brace-expansion` (Task 10) ; OnPush ou zoneless et compatibilité de Material en zoneless (Task 9) ; seuil de couverture (D14).

Aucune modification du Dashboard n'a été faite pour la décision : le remplacement n'est pas commencé.

## Avancement Task 12 : remplacement de PrimeNG par Angular Material, Steps 1 à 4 (D17 à D22)

Réalisé sur Angular 21.2 (`iteration/07_migration_angular`, base `8ac9bf2`), PrimeNG 21 coexistant. **Deux lots séparables (C1, C2), non commités.**

### Lot C1 (Steps 1 et 2) : socle, icônes, composants communs

- **Installation** : `@angular/material` et `@angular/cdk` en `~21.2.14` (même mineure que le CDK déjà présent ; `@angular/material@21.2.14` exige `@angular/cdk` à l'identique en pair, d'où le `~` commun), `@material-symbols/font-400` `^0.49.0`.
- **Police d'icônes (écart au plan : paquet différent, même licence).** Le plan citait `material-symbols` (polices variables : `material-symbols-outlined.woff2` de **4,0 Mo**). Retenu : **`@material-symbols/font-400`** 0.49.0 (même dépôt `marella/material-symbols`, même éditeur), poids 400 fixe, `material-symbols-outlined.woff2` de **494 ko**. **Licence : Apache-2.0**, vérifiée par le champ `license` de `package.json` et par le texte intégral d'Apache License 2.0 présent dans `LICENSE` de l'archive npm ; paquet libre, sans clé ni télémétrie. **Auto-hébergement constaté dans le build** : `styles.css` référence `./media/material-symbols-outlined-<hash>.woff2` et le fichier se trouve dans `dist/healthy-dashboard/browser/media/` (et dans l'image Docker, `docker run … ls /usr/share/nginx/html/media`) ; recherche de `googleapis`, `gstatic` et de toute URL `http(s)` dans `dist/` : **aucune occurrence**, aucune requête vers Google Fonts. Feuille déclarée dans `angular.json` (cibles `build` et `test`) ; `MAT_ICON_DEFAULT_OPTIONS` fixe le jeu `material-symbols-outlined` par défaut (`app.config.ts`).
- **Thème Material 3** (`src/styles.scss`) : clair, `mat.$green-palette`, surcharge de `--mat-sys-primary` en `#047857` (émeraude foncée : proche de la couleur primaire d'Aura, avec un contraste suffisant pour le texte blanc des boutons), polices système inchangées. **Variables `--hd-*` documentées dans `styles.scss`** (remplacent les `--p-*` ; valeurs identiques à celles qu'Aura produisait) : `--hd-surface` `#f6f7f9`, `--hd-content-bg` `#ffffff`, `--hd-text` `#334155`, `--hd-text-muted` `#64748b`, `--hd-border` `#e2e8f0`, `--hd-radius` `6px`, `--hd-danger` `#ef4444`, `--hd-code-bg` `#f1f5f9`. Cartes : contour fin, fond blanc, rayon 12 px (jetons `--mat-card-outlined-*`). Couleurs des notifications par gravité (`.hd-snack--success|info|warn|error`, jetons `--mat-snack-bar-*`).
- **Composants communs** (`src/app/shared/ui/`, tous standalone, textes visibles par Transloco) :
  - `NotificationService` : enveloppe de `MatSnackBar`, forme de l'ancien `MessageService.add` (`severity`, `summary`, `detail`, `life`), **file d'attente** (un message à la fois, D21), durée par défaut 3000 ms, position haut à droite, `politeness` assertive pour les erreurs ; `NotificationSnackComponent` (résumé en gras, détail, bouton de fermeture à `aria-label` traduit).
  - `ConfirmService` + `ConfirmDialogComponent` : même contrat que `ConfirmationService.confirm` utilisé aujourd'hui (`message`, `header`, `icon`, `danger`, `accept`, `reject`, libellés optionnels), `MatDialog` en rôle `alertdialog`, `restoreFocus`, `autoFocus: first-tabbable` (premier bouton = « Non », choix sûr), Échap ou clic extérieur = refus, icône `aria-hidden`.
  - `BreadcrumbComponent` (`app-ui-breadcrumb`) : `nav` étiqueté, `ol`, lien d'accueil à icône avec `aria-label`, séparateurs `aria-hidden`, `aria-current="page"` sur le dernier élément sans lien ; type local `BreadcrumbItem` (remplace `MenuItem`).
  - `TranslocoPaginatorIntl` (`MatPaginatorIntl`) : libellés et libellé de plage (« Showing x to y of z » / « Affichage de x à y sur z », « No results » / « Aucun résultat ») traduits, recalculés au changement de langue (`changes`) ; fourni dans `app.config.ts`.
  - Clés i18n ajoutées en **FR et EN** (`public/i18n/*.json`) : `ui.confirm.accept|reject` (Oui/Non, Yes/No), `ui.notifications.close`, `ui.paginator.*` (7 clés), `breadcrumb.home`.
- **Tests (Jasmine/Karma, D2, noms en anglais)** : 37 tests nouveaux, **134 au total (97 + 37)** : `notification.service.spec` (7), `notification-snack.component.spec` (4), `confirm.service.spec` (5), `confirm-dialog.component.spec` (10), `breadcrumb.component.spec` (6), `transloco-paginator-intl.spec` (5) ; utilitaire `src/app/testing/transloco-testing.ts` (Transloco en mémoire). Aucun `spyOn` ni `createSpyObj` ; faux `MatSnackBar`, `MatDialog`, `MatDialogRef`, `MatSnackBarRef`.

### Lot C2 (Steps 3 et 4) : shell, accès refusé, fil d'Ariane, tableau de bord

- **Shell** (`admin-shell`) : boutons de navigation en `<a mat-button>` avec `routerLink`, `routerLinkActive` et `ariaCurrentWhenActive="page"` (liens plutôt que boutons : `aria-current` ajouté) ; connexion et déconnexion en `mat-flat-button` / `mat-button` avec `mat-icon` ; la classe `justify-start`, sans définition dans le dépôt, est **supprimée** (décision du Step 7 prise pour le shell : `justify-content: flex-start` écrit dans la feuille de style) ; `::ng-deep .shell__nav-btn.p-button` remplacé par des jetons `--mat-button-text-*` sur la classe du lien. Icônes : `dashboard`, `group`, `badge`, `logout`, `login`.
- **Écart au plan (Step 3)** : **`<p-toast>` reste dans le shell** jusqu'à la migration des écrans Patients et Staff (ils notifient encore par `MessageService`) ; sinon les commits C2 et C3 perdraient les notifications. Retrait prévu au Step 6 (Staff, dernier écran). Le plan est ajusté.
- **Accès refusé** : bouton de retour en `<a mat-flat-button routerLink="/">` avec icône `home`.
- **Fil d'Ariane** (`app-breadcrumb`) : `p-breadcrumb` remplacé par `app-ui-breadcrumb` ; `MenuItem` remplacé par `BreadcrumbItem` ; l'étiquette du lien d'accueil, auparavant « Home » en dur, est traduite (`breadcrumb.home`) ; règles `::ng-deep` supprimées.
- **Tableau de bord** : cartes `mat-card` (contour fin), gabarits d'en-tête remplacés par `mat-card-header`, tableau des sondes en `mat-table` (colonnes `cluster`, `status`, `probe`, ligne vide `matNoDataRow`, taille réduite 40 px, couleurs de bordure et de fond par jetons `--mat-table-*`), pastilles d'état (`.hd-tag` avec `data-severity`) à la place de `p-tag`, `mat-progress-spinner`, boutons `mat-stroked-button` (réessayer) et `mat-button` (actualiser) ; les 11 `var(--p-…)` de la feuille de style (plus `.p-card-body` en `::ng-deep`) sont remplacés par `--hd-*`.
- **Écarts d'aspect décidés ou induits (D22), à regarder** : primaire `#047857` à la place de l'émeraude d'Aura ; pastilles d'état à fond clair (success `#dcfce7` / `#166534`, warn `#ffedd5` / `#9a3412`, danger `#fee2e2` / `#991b1b`, autre `#e2e8f0` / `#334155`) au lieu des fonds pleins de `p-tag`, pour le contraste ; spinner de 48 px (Aura : 100 px par défaut) ; fond des extraits de code `#f1f5f9` (`--hd-code-bg`, l'intention de l'ancienne valeur de repli) alors que `--p-content-background` rendait en pratique du blanc ; cartes à contour fin au lieu d'une ombre.
- **Comportement inchangé** : routes, gardes, libellés, sélecteur de langue natif, bannière d'erreur d'authentification, `data-testid="user-display"`.

### Vérifications

| Commande | C1 (socle et composants, avant C2) | C2 (état final du Step 4) |
| --- | --- | --- |
| `npm ci` | OK | OK (1036 paquets) |
| `npm run build -- --configuration production` | OK ; initial **1,27 Mo** (265,69 ko transférés) ; avertissement de budget conservé (D13), dépassement de **167,29 ko** (1,26 Mo avant : +10 ko, PrimeNG et Material coexistent) | OK ; initial **844,97 ko** (196,80 ko transférés) ; **plus d'avertissement de budget** (seuil de 1,1 Mo respecté) ; aucune dépréciation ; seuil d'erreur de 1,5 Mo loin |
| `npx ng lint` | « All files pass linting. » | idem |
| `npx ng test --watch=false --browsers=ChromeHeadless` | **134 / 134** | **134 / 134** |
| `npm audit` | 34 avis ; 21 couples high / critical, 21 exceptions, 0 non couvert, 0 à retirer | idem |
| `docker build -f Healthy.Dashboard/Dockerfile .` (WSL) | OK ; police servie dans l'image | OK |

**Constat de rendu (pas une recette)** : `ng serve --configuration production` (Keycloak désactivé, `/health` simulé par un petit serveur local hors dépôt via `--proxy-config`) et captures par Chrome headless (hors dépôt) de `/`, `/patients` et `/access-denied?policy=RequireAdmin` : pages rendues, icônes Material Symbols affichées, aucune erreur console (seules lignes relevées : `[vite]`). L'écran Patients (PrimeNG, non migré) s'affiche correctement dans le nouveau shell.

### Anomalie préexistante (AN-07-04) : corrigée à la Task 12, voir « Correctif AN-07-04 » plus bas

Au chargement direct d'une page profonde (`/patients`, `/access-denied`), le fil d'Ariane affiche la clé brute (`breadcrumb.patients`, `breadcrumb.accessDenied`) : l'étiquette est calculée avant la fin du chargement des traductions et n'est pas recalculée. **Constaté à l'identique sur le commit `8ac9bf2` (avant Task 12, `p-breadcrumb`)** : l'anomalie ne vient pas du remplacement. Cause probable : `langChanges$` n'émet pas à la fin du chargement ; correctif possible (recalcul après `transloco.load(lang)`) hors périmètre, à décider. À éviter en recette : naviguer par les liens plutôt que recharger sur une page profonde (CT-07-008).

### Points d'attention

- `package.json` et `package-lock.json` : CRLF rétablis après les installations.
- Le bundle initial passe sous le seuil d'avertissement dès C2 (845 ko) ; il remontera si des écrans PrimeNG restent eagers ; mesure à refaire après C5.
- PrimeNG, `primeicons`, `providePrimeNG`, `MessageService` et `ConfirmationService` restent en place jusqu'à C5 (Steps 7 et 8).

## Avancement Task 12 : Steps 5 à 9 (commits C3 à C5) et correctif AN-07-04

Point d'arrêt 5, sur Angular 21 (`iteration/07_migration_angular`, base `48f3394`). **Quatre lots séparables, non commités** : correctif AN-07-04, puis C3 (Patients), C4 (Staff), C5 (nettoyage et retrait de PrimeNG).

### Correctif AN-07-04 (fil d'Ariane : clé brute au chargement direct d'une page profonde)

- **Test rouge d'abord** (règle 5 de CLAUDE.md) : `app-breadcrumb.component.spec.ts` (6 tests, loader Transloco « lent » piloté par le test, navigation avant l'arrivée des traductions). Résultat avant correctif : **4 échecs sur 6** (les 2 cas où les traductions sont déjà chargées passaient) :
  - `Expected 'breadcrumb.patients' to be 'Patients'.`
  - `Expected 'breadcrumb.accessDenied' to be 'Access denied'.`
  - `Expected 'breadcrumb.staffFallback' to be 'Staff 42'.` (deux tests : chargement différé et passage en français).
- **Cause constatée** (non supposée) par un test de diagnostic jetable : séquence observée `langChanges$:en` → `translate('a.b')` = `a.b` (clé brute) → `events$:translationLoadSuccess` → `load():done` → `translate` = valeur. `langChanges$` n'émet qu'**une fois, avant** l'arrivée du fichier de traduction ; le signal `langTick` du composant (alimenté par `langChanges$` + `startWith(langue active)`) ne changeait donc jamais à la fin du chargement, et `items` restait calculé avec des clés brutes. L'hypothèse de départ (`langChanges$` n'émet pas à la fin du chargement) est confirmée.
- **Correctif** (`app-breadcrumb.component.ts`) : `langTick` suit désormais `langChanges$.pipe(switchMap((lang) => transloco.load(lang).pipe(map(() => lang))))` : le signal change quand la langue active **a fini de se charger** (immédiat si déjà en cache), ce qui recalcule les libellés. Résultat : **6 / 6 verts**, suite complète 140 / 140 (134 + 6), lint vert, build 844,95 ko.
- **Constat en `ng serve`** (production, Keycloak désactivé, API simulée hors dépôt) : chargement direct de `/patients`, `/access-denied?policy=RequireAdmin` et `/staff/42` : fil d'Ariane « Patients », « Access denied », « Staff 42 », **aucune clé brute** (`breadcrumb.*` absent du DOM).
- Cahier de recette : CT-07-008 complété (rechargement d'une page profonde).

### C3 : Patients (Step 5)

- **Liste** : `mat-toolbar` (titre, champ de recherche, boutons), `mat-table` + `mat-paginator` en **pagination serveur** (`length` = total, `pageSize` 20 par défaut, options **10 / 20 / 50**, `showFirstLastButtons`, libellés par `TranslocoPaginatorIntl`), barre de progression indéterminée pendant le chargement, ligne « No patients found. » seulement hors chargement, actions par ligne en `mat-icon-button` à `aria-label`. `onLazyLoad(TableLazyLoadEvent)` est remplacé par `onPage(PageEvent)` (`pageIndex` + 1, `first = pageIndex × pageSize`) ; **la première page est demandée dans le constructeur** (le paginateur Material n'émet aucun événement à l'initialisation, contrairement à `p-table` en mode `lazy`).
- **Dialogue de création** : `MatDialog` ouvert sur un `ng-template` (le formulaire reste lié aux signaux du composant : `createSaving`, `onCreateSave`, `onCreateCancelled`), largeur `min(32rem, 95vw)`, fermeture à la réussite ou à l'annulation ; `createDialogVisible` disparaît.
- **Formulaire** : `mat-form-field` en contour avec `mat-label` flottant (libellés existants, « * » conservé) et `mat-error` (mêmes messages : « Required », « Invalid email »), champ date natif en `matInput` (`floatLabel="always"`), bouton d'envoi avec pastille de chargement à la place de `[loading]`.
- **Détail** : `mat-card` (contour fin), boutons Modifier et Supprimer (contour rouge), **suppression par `ConfirmService`** (`icon: 'warning'`, `danger: true`), notifications par `NotificationService` (même forme que l'ancien `MessageService.add`).
- **Fournisseurs au niveau des composants (constat de bundle)** : déclarer `MatPaginatorIntl` (ou `MAT_FORM_FIELD_DEFAULT_OPTIONS`) dans `app.config.ts` rattachait le paginateur, le champ de formulaire, le sélecteur et la superposition CDK au **bundle initial** (esbuild place dans un chunk partagé, chargé au démarrage, tout module utilisé à la fois par le démarrage et par un chunk paresseux : +225 ko mesurés, initial 1,07 Mo). Corrigé : `PAGINATOR_INTL_PROVIDER` (`shared/ui/transloco-paginator-intl.ts`) et `FORM_FIELD_DEFAULTS` (`shared/ui/form-field-defaults.ts`, contour et hauteur dynamique) sont déclarés dans les `providers` des composants paresseux ; initial revenu à 842,5 ko. Le provider du paginateur est retiré d'`app.config.ts` (posé en C1).
- **Tests ajoutés (21)** : `patient-list.component.spec.ts` (14 : première page de 20 au démarrage, configuration du paginateur 10 / 20 / 50 et total serveur, page suivante et décalage, changement de taille, recherche rognée et retour page 1, recherche vide, erreur de liste, ligne vide traduite, lignes et bouton « View patient », navigation vers le détail, création réussie avec rechargement de la page courante, création en erreur, ouverture du dialogue avec titre traduit et formulaire, fermeture sur annulation) et `patient-detail.component.spec.ts` (7 : chargement et libellé du fil d'Ariane, demande de confirmation traduite en danger, suppression non confirmée sans appel, suppression confirmée avec notification et retour à la liste, suppression en erreur, enregistrement réussi, enregistrement en erreur). Faux objets simples (D2).

### C4 : Staff (Step 6)

- Mêmes transformations pour la liste (filtres : recherche, type de personnel en `select` natif sous `mat-form-field` (`matNativeControl`), rôle ; 8 colonnes ; paginateur serveur 10 / 20 / 50 ; dialogue `min(40rem, 95vw)`), le formulaire (selects natifs, zone de texte, champs d'heure natifs, créneaux de planning, bouton de suppression d'un créneau à `aria-label`, message d'avertissement « département requis pour le personnel médical » en `role="alert"`), le détail (cartes, tableau du planning en `mat-table` compact, suppression confirmée).
- **`p-toast` retiré du shell** et `ToastModule` de ses imports : dernier écran migré, toutes les notifications passent par `NotificationService`.
- **Tests ajoutés (21)** : `staff-list.component.spec.ts` (14, dont filtres type `0` conservé, « Tous types » = pas de filtre, rôle rogné) et `staff-detail.component.spec.ts` (7, dont lignes du planning avec jour traduit).

### C5 : nettoyage et retrait de PrimeNG (Steps 7 à 9)

- **Feuilles de style** : plus aucun `var(--p-…)` (les 42 occurrences sont passées aux variables `--hd-*`), plus aucun `::ng-deep` ciblant des classes `.p-*`, `justify-start` supprimée (shell, C2) ; `w-full`, définie à la main, a disparu avec les formulaires.
- **Retrait** : `npm uninstall primeng @primeuix/themes primeicons @angular/animations` (9 paquets en moins) ; `app.config.ts` sans `providePrimeNG`, `MessageService`, `ConfirmationService` ni `provideAnimationsAsync()` ; `angular.json` sans `primeicons.css` (cibles `build` et `test`). **`@angular/animations` et `provideAnimationsAsync()` sont retirés** (écart au plan, qui n'en parlait pas) : Angular Material 21 anime par CSS et ne déclare pas `@angular/animations` en pair ; le code n'utilise aucune animation Angular ; à vérifier à la recette (ouverture et fermeture des dialogues, notifications).
- **Dependabot** : entrées `primeng` et `@primeuix/themes` du bloc `ignore` retirées ; **`@angular/*` couvre déjà `@angular/material` et `@angular/cdk`** (pas d'ajout nécessaire, contrairement au plan) ; le reste du bloc temporaire est conservé (D10).
- **i18n** : clés devenues inutiles `patients.table.pageReport` et `staff.table.pageReport` supprimées (FR et EN) ; le libellé de plage vient de `ui.paginator.range`.
- **Style** (`styles.scss`) : contour gris clair des champs de formulaire, coins de 6 px, fond blanc du paginateur (jetons `--mat-form-field-outlined-*` et `--mat-paginator-container-background-color`).
- **Contrôle** : `git grep -n "primeng\|primeicons\|@primeuix\|p-toast\|pTemplate\|--p-" -- Healthy.Dashboard/src Healthy.Dashboard/angular.json Healthy.Dashboard/package.json` : **vide** ; `package-lock.json` sans `primeng`, `primeicons` ni `@primeuix`. Le `README.md` du Dashboard cite encore PrimeNG (mise à jour à l'itération 08, 8.3.8).

### Vérifications

| Commande | Correctif AN-07-04 | C3 (Patients) | C4 (Staff) | C5 (final) |
| --- | --- | --- | --- | --- |
| `npm ci` | (inchangé) | (inchangé) | (inchangé) | OK (1027 paquets) |
| Build production, initial | 844,95 ko | 842,50 ko | 741,67 ko | **585,57 ko** (148,25 ko transférés) |
| Avertissement de budget / dépréciation | aucun / aucune | aucun / aucune | aucun / aucune | aucun / aucune |
| `ng lint` | vert | vert | vert | vert |
| Tests Karma | 140 / 140 | 161 / 161 | 182 / 182 | **182 / 182** |
| `docker build` (WSL) | (inchangé) | (inchangé) | OK | OK ; une seule police dans l'image : `media/material-symbols-outlined-<hash>.woff2` |

- **Bundle** : l'initial est passé de **1,26 Mo** (Angular 21 + PrimeNG 21, avant la Task 12) à **585,57 ko** (−54 %), nettement sous le seuil d'avertissement de 1,1 Mo (D13) : l'avertissement de budget présent depuis le départ a **disparu** sans toucher au seuil.
- **Audit (D12)** : 34 avis (26 moderate, 8 high, 0 critical), 21 couples high / critical, 21 exceptions toutes couvertes, **aucune à retirer** (aucun avis ne venait de PrimeNG).
- **Constat de rendu (pas une recette)** : `ng serve --configuration production` (Keycloak désactivé, API Patients, Staff et santé simulées hors dépôt par un petit serveur de test via `--proxy-config`, 45 enregistrements) et captures Chrome headless : liste et détail Patients, liste et détail Staff, chargements directs de pages profondes : rendus corrects, icônes affichées, aucune erreur console. **Non constaté** (interaction requise, laissé à la recette) : dialogues de création, boîte de confirmation, notifications, tri des pages, changement de langue.

### Écarts de comportement et d'aspect (D20, D21, D22 et autres)

- Notifications : `MatSnackBar` en file d'attente, un message à la fois (D21).
- Icônes : Material Symbols (D20), correspondance : accueil `home`, tableau de bord `dashboard`, patients `group`, personnel `badge`, actualiser `refresh`, retour `arrow_back`, recherche `search`, ajout `add`, œil `visibility`, modifier `edit`, supprimer `delete`, validation `check`, connexion `login`, déconnexion `logout`, avertissement `warning`.
- Libellés de champs flottants (Material) à la place de libellés placés au-dessus ; messages d'erreur affichés aussi après une soumission (`ErrorStateMatcher` par défaut), et non plus seulement après passage du champ en « touched ».
- Dialogues Material : pas de bouton de fermeture « × » ; fermeture par Annuler, Échap ou clic extérieur (le dialogue PrimeNG avait un bouton de fermeture).
- Pagination : libellé de plage « Showing x to y of z » / « Affichage de x à y sur z » inchangé dans l'esprit, « No results » / « Aucun résultat » quand la liste est vide (au lieu de « Showing 0 to 0 of 0 ») ; indicateur de chargement : barre de progression (au lieu d'un voile sur le tableau).
- Confirmation : boutons « Yes / No » (« Oui / Non ») traduits par Transloco (auparavant libellés par défaut de PrimeNG en anglais) ; l'icône d'avertissement est conservée.
- Aspect : thème Material 3 (primaire `#047857`), contour fin des cartes, pastilles d'état à fond clair, spinner de 48 px, coins des champs à 6 px.

### Points d'attention

- Les 3 anomalies préexistantes AN-07-01 (messages de validation), AN-07-02 (URL absolue `http…`) et AN-07-03 (messages en anglais) restent ouvertes, sans lien avec cette tâche.
- Tout import statique d'un module Material dans `app.config.ts` ou dans le shell grossit le bundle initial : déclarer les fournisseurs propres à un écran dans ses `providers`.
- `package.json` et `package-lock.json` : CRLF rétablis après les installations.

### Reste : Step 10 (recette par l'utilisateur)

Prendre les nouvelles captures de référence sur l'état final (C5) et jouer CT-07-001 à 008 : voir la section « Référence après la migration de bibliothèque » du [cahier de recette](../recette/iteration-07.md). Point d'arrêt 5.

## Avancement Task 6 réduite : Angular 22 et Angular Material 22 (9.4, point d'arrêt 6)

Réalisée sur `iteration/07_migration_angular` (base `f8ec977`), après la Task 12. **La recette de l'étape 10 de la Task 12 n'a pas été jouée** : l'utilisateur a lancé le point d'arrêt 6 sans l'attendre (27/11/2026). Conséquence : **les captures de référence restent à prendre sur `f8ec977`** (Angular 21 + Material 21, avant cette montée), par un checkout séparé (`git archive` de `Healthy.Dashboard` si la longueur des chemins bloque un `git worktree`, avec son propre `npm ci`) ; **CT-07-001 à 008 sont ensuite comparés sur Angular 22** (cahier de recette, section « Référence après la migration de bibliothèque »).

### Step 1 : `ng update`

- `npx ng update @angular/core@22 @angular/cli@22 @angular/material@22 angular-eslint@22` : **aucun `--force` nécessaire** (le conflit de pairs du lot suspendu venait de `primeng` 21, qui exigeait Angular `^21` ; sans PrimeNG, Material 21.2.14 accepte Angular `^21 || ^22`). Versions : Angular 22.3.0, CLI et `@angular-devkit/build-angular` 22.3.0, `@angular/material` et `@angular/cdk` `~22.3.0` (pin commun conservé : Material exige le CDK à l'identique en pair), `angular-eslint` `~22.8.0`, TypeScript `~6.0.3`, `typescript-eslint` `~8.74.0` (inchangé, pair TypeScript `<6.1`).
- **Migrations appliquées** (même ensemble que dans le lot suspendu, sur le code actuel) :
  - `ChangeDetectionStrategy.Eager` sur **15 fichiers** : les 11 composants du lot suspendu, plus `breadcrumb.component`, `confirm-dialog.component`, `notification-snack.component` (Task 12) et le composant de test `BlankPageComponent` de `app-breadcrumb.component.spec.ts` ; conserve la détection par Zone (Angular 22 passe en OnPush par défaut) ;
  - `withXhr()` dans `provideHttpClient` : `app.config.ts` et 4 specs (`http-interceptors`, `gateway-health.service`, `patient-api.service`, `staff-api.service`) ; conserve le backend XHR (Angular 22 : `fetch` par défaut) ;
  - `tsconfig.app.json` et `tsconfig.spec.json` : `angularCompilerOptions.extendedDiagnostics.checks` (`nullishCoalescingNotNullable`, `optionalChainNotNullable` en `suppress`) ;
  - `istanbul-lib-instrument` `^6.0.3` ajouté aux `devDependencies` (Karma).
  - Migrations sans changement : `canMatch`, hydratation, sorties dupliquées, chaînage optionnel, `strictTemplates`, `trustProxyHeaders`, configuration du workspace.
- **Migrations optionnelles proposées et refusées** : `migrate-karma-to-vitest` (Task 8), `use-application-builder` (`@angular/build`, Task 7), `use-library-builder` (sans objet). Aucune bascule vers le zoneless proposée.
- Mises en forme reprises à la main : `provideHttpClient(withXhr(), withInterceptors(…))` remis sur plusieurs lignes dans `app.config.ts` ; composant de test du spec du fil d'Ariane remis sur une ligne (`@Component({ template: '', changeDetection: ChangeDetectionStrategy.Eager })`). `package.json` et `package-lock.json` : CRLF rétablis.

### Step 2 : comparaison avec le lot suspendu (`wip/07-angular-22-primeng-22`, `6006df2`)

| Élément du lot suspendu | Repris ? | Constat |
| --- | --- | --- |
| `ChangeDetectionStrategy.Eager` | oui, par `ng update` | 15 fichiers au lieu de 11 (nouveaux composants de la Task 12) |
| `withXhr()` (app + 4 specs) | oui, par `ng update` | identique |
| `tsconfig` `extendedDiagnostics` | oui, par `ng update` | `tsconfig.app.json` et `tsconfig.spec.json` **identiques** à ceux du lot suspendu (`git diff` vide) |
| `istanbul-lib-instrument`, TypeScript 6.0.3, `angular-eslint` 22.8 | oui | `package.json` identique hors PrimeNG, Material, CDK et police d'icônes |
| Règle de lint `prefer-on-push-component-change-detection` | oui (désactivée) | voir ci-dessous ; seul changement : le commentaire renvoie au point d'arrêt 8 (Task 9) |
| `providePrimeNG`, `AuraCompat`, `@primeuix/themes` 3, `primeng` 22 | **non** | sans objet (licence, D16) |
| Sélecteurs en kebab-case, `pTemplate`, `styleClass` | **non** | sans objet : déjà remplacés par Angular Material (Task 12) |
| Retrait de `provideAnimationsAsync()` et `@angular/animations` | **non** | déjà fait en Task 12 (C5) |

La branche `wip/07-angular-22-primeng-22` n'apporte plus rien : tout ce qui restait pertinent est repris. **Elle peut être supprimée** après le commit (`git branch -D wip/07-angular-22-primeng-22` ; branche locale non poussée, le commit `6006df2` ne subsiste alors que dans le reflog).

### Règle `prefer-on-push-component-change-detection` : option présentée (non appliquée)

`ng lint` signale les 15 `Eager` posés par `ng update`. **Décision conservée** (comme dans le lot suspendu) : règle désactivée dans `eslint.config.js`, commentaire en français, écart consigné, décision reportée à la **Task 9** (OnPush / zoneless). **Option constatée** : en retirant tous les `Eager` (donc OnPush par défaut en Angular 22), la suite Karma passe à **182 / 182** et `ng lint` est vert **sans** désactiver la règle. Ce résultat est un constat de test, pas une garantie de comportement : les tests appellent `fixture.detectChanges()` et ne couvrent pas la détection de changements en navigateur ; l'option est donc **présentée, pas appliquée** ; à valider par la recette (écrans à mise à jour asynchrone : listes, détails, tableau de bord, notifications) si l'utilisateur choisit OnPush à la Task 9.

### Guide Material 22 / CDK 22

Notes de version 22.0.0 d'Angular Components (`CHANGELOG.md` du dépôt, version du 03/06/2026), changements cassants : combobox et autocomplete historiques supprimés (nouveau combobox autonome), constantes CDK `CDK_DESCRIBEDBY_HOST_ATTRIBUTE`, `CDK_DESCRIBEDBY_ID_PREFIX` et `MESSAGES_CONTAINER_ID` supprimées, `MatListOption.checkboxPosition` remplacé par `togglePosition`, `ArrowViewState` et `ArrowViewStateTransition` supprimés, constructeurs à arguments « rest » supprimés (impact sur les classes qui étendent des composants Material). Dépréciation : couche de carte thermique de Google Maps. **Aucun impact** : le Dashboard n'utilise que `button`, `card`, `dialog`, `form-field`, `icon`, `input`, `paginator`, `progress-bar`, `progress-spinner`, `snack-bar`, `table` et `toolbar` ; la seule classe étendue, `TranslocoPaginatorIntl extends MatPaginatorIntl`, compile sans modification (build vert). **Aucune modification de code applicatif hormis les migrations de `ng update`.**

### Step 3 : vérifications (Angular 22.3, Karma, Node 24.22.1)

| Commande | Résultat |
| --- | --- |
| `npm ci` | OK. Avertissements npm de dépréciation (`glob@7.2.3`, `inflight@1.0.6`, `rimraf@3.0.2`) : dépendances transitives de l'outillage Karma (`npm ls`), à l'installation seulement ; devraient disparaître avec Karma à la Task 8 (à constater) |
| `npm run build -- --configuration production` | OK. Bundle initial **606,35 ko** (148,50 ko transférés ; 585,57 ko en Angular 21 : +20,8 ko). **Aucun avertissement de dépréciation, aucun avertissement de budget** (seuil de 1,1 Mo : marge d'environ 490 ko) |
| `npx ng lint` | « All files pass linting. » (règle `prefer-on-push-…` désactivée, voir ci-dessus) |
| `npx ng test --watch=false --browsers=ChromeHeadless` | **182 / 182** |
| `docker build -f Healthy.Dashboard/Dockerfile .` (WSL, copie hors `/mnt/c`) | OK ; une seule police dans l'image : `media/material-symbols-outlined-<hash>.woff2` (même fichier qu'en Angular 21, auto-hébergée) ; aucune occurrence de `googleapis` ni `gstatic` dans `dist/` |
| `npm audit` | **9 avis** (2 moderate, 7 high, 0 critical) contre 34 en Angular 21 ; High / Critical : **20 couples** avis / paquet, tous couverts |

**Audit (D12)** : 1 exception retirée (`GHSA-68fv-2mgg-jv7q`, `source-map-js`) ; **20 restent**, toutes au 31/01/2027 : `brace-expansion` 5, `engine.io` 3, `fast-uri` 8, `lodash` 1, `socket.io-parser` 1, `tmp` 1, `ws` 1 (format et colonnes inchangés, 0 avis non couvert, script équivalent à `check-audit.sh`).

**Constat de rendu (pas une recette)** : `ng serve --configuration production` (Keycloak désactivé, API Patients, Staff et santé simulées hors dépôt, 45 enregistrements) et captures Chrome headless : tableau de bord, liste Patients, détail Staff et page d'accès refusé identiques au rendu d'Angular 21, icônes affichées, aucune erreur console ; chargements directs de `/patients`, `/staff/42` et `/access-denied` : fil d'Ariane traduit, aucune clé brute. Non constaté (interaction requise) : dialogues, confirmation, notifications, changement de langue.

**Reste à faire par l'utilisateur** : prendre les captures de référence sur `f8ec977`, puis jouer CT-07-001 à 008 sur cet état (Angular 22) ; le Step 3 de la Task 6 reste donc décoché pour ce qui concerne les CT.

## Avancement Tasks 7 et 8 : `@angular/build` et Vitest (9.6 et 9.7, point d'arrêt 7)

Réalisées sur `iteration/07_migration_angular` (base `23a9b48`, Angular 22.3). **Un seul lot** : les Tasks 7 et 8 modifient les mêmes fichiers (`angular.json`, `package.json`, `package-lock.json`), elles ne se séparent pas par chemins sans commit intermédiaire.

### Décisions de l'utilisateur au point d'arrêt 7 (27/11/2026)

- **D6 : oui au passage en zoneless** (origine : utilisateur, 27/11/2026). Non appliqué dans ce lot : la Task 9 Step 2 est réalisée au point d'arrêt 8.
- **D14 : option 1, figer l'existant** (origine : utilisateur, 27/11/2026) : mesure sous Vitest hors `src/app/testing/**`, `src/environments/**` et `*.spec.ts` ; seuil **lignes** = couverture de lignes mesurée arrondie à l'entier inférieur, plancher **branches** = couverture de branches mesurée arrondie à l'entier inférieur, cliquet (jamais à la baisse) ; blocage par `ng test --coverage` en CI. Appliqué ici (voir « Couverture »).

### Task 7 : `@angular/build`

- `npx ng update @angular/cli --name use-application-builder` : migration des builders `@angular-devkit/build-angular:{application, dev-server, extract-i18n}` vers `@angular/build:*` **et** de la cible `test` (`karma`) vers `@angular/build:karma` ; `@angular-devkit/build-angular` retiré de `package.json`, `@angular/build` `^22.3.0` ajouté. **Constat** : `@angular-devkit/build-angular` n'est plus requis, même par la cible Karma (le builder Karma existe dans `@angular/build` 22) : le plan prévoyait de le garder jusqu'à la Task 8 ; ce n'est pas nécessaire. Le schematic ne modifie que `angular.json`, `package.json` et le lock ; les `polyfills` (`zone.js`) et `budgets` sont inchangés.
- Vérifications (état Task 7 seul) : `npm start` démarre (`@angular/build:dev-server`, « Local: http://localhost:4213/ »), build production **606,35 ko** (identique), `ng lint` vert, tests Karma **182 / 182**.

### Task 8 : Vitest

- **Schematic** : `npx ng update @angular/cli --name migrate-karma-to-vitest --allow-dirty` (le schematic exige un arbre propre ; `--allow-dirty` car la Task 7 n'était pas commitée, consigné). Il remplace la cible `test` par `@angular/build:unit-test` (`runner: vitest`, `buildTarget: ":build:testing"`), crée la configuration de build **`testing`** (`aot: false`, `optimization: false`, `extractLicenses: false`, polyfills `zone.js` et `zone.js/testing` conservés jusqu'à la Task 9), met `tsconfig.spec.json` en `types: ["vitest/globals"]` (type `jasmine` retiré) et ajoute `vitest`. `styles` et `assets` ne sont plus dupliqués dans la cible `test` (repris de la cible `build`).
- **Environnement : jsdom, sans navigateur.** Le builder utilise `happy-dom` s'il est installé, sinon `jsdom` ; `jsdom` `~31.0.1` (MIT) est ajouté en `devDependencies`. Raison : les 182 tests passent tels quels sans navigateur (aucun Chrome à installer en CI, démarrage plus court) ; pas de test qui exige un vrai moteur de rendu.
- **Paquets retirés** : `karma`, `karma-chrome-launcher`, `karma-coverage`, `karma-jasmine`, `karma-jasmine-html-reporter`, `jasmine-core`, `@types/jasmine` et `istanbul-lib-instrument` (ajouté par `ng update` « si Karma est utilisé »). **Ajoutés** : `vitest` `~5.1.2`, `@vitest/coverage-v8` `~5.1.2`, `jsdom` `~31.0.1` (plages en `~` comme les autres outils). `.vscode/launch.json` : configuration « ng test » (Karma, page de débogage `localhost:9876`) retirée, devenue sans objet.
- **Résultat : 182 tests / 182 verts sous Vitest 5.1.2 (22 fichiers), aucune adaptation de test.** Aucun test supprimé ni affaibli ; aucune doublure Jasmine à convertir (D2 : faux objets simples, jamais `spyOn` ni `createSpyObj`) ; `ng g @schematics/angular:refactor-jasmine-vitest --dry-run` : « 22 file(s) skipped (no changes needed) » (aucun fichier créé). Référence Task 2 : 97 ; nombre actuel : 182.
- **CI (D11)**, job `frontend` de `.github/workflows/ci.yml` : `npx ng test --watch=false --browsers=ChromeHeadless` → `npx ng test --watch=false --coverage` (le seuil de couverture devient bloquant, D14). Aucune action modifiée (SHA inchangés). Les jobs `quality` (`ng lint`) et `audit` (`npm audit`) ne dépendent pas de Karma.

### Couverture (D14)

- **Outil** : fournisseur **v8** (`@vitest/coverage-v8`), rapporteurs `html` et `text-summary`, configurés dans `angular.json` (cible `test`) : `coverageInclude: ["src/**/*.ts"]`, `coverageExclude: ["src/app/testing/**", "src/environments/**", "**/*.spec.ts"]`. Sortie dans `coverage/` (ignoré par git).
- **Mesure globale (v8, 182 tests)** : lignes **75,85 %** (553 / 729), branches **52,12 %** (135 / 259), fonctions **72,53 %** (140 / 193), instructions **76,50 %** (583 / 762).
- **Par dossier** : `core` L 87,10 % (162/186), B 85,00 % (85/100), F 91,67 % ; `features` L 72,11 % (318/441), B 27,74 % (38/137), F 73,64 % ; `shared` L 100 % (60/60), B 100 % (12/12), F 100 % ; `layout` L 31,25 % (5/16), B 0 % ; racine de `app` (`app.config.ts`, `app.routes.ts`, `app.component.ts`) L 33,33 % (8/24), B 0 % (0/4) ; `main.ts` L 0 % (0/2).
- **Fichiers les moins couverts (lignes)** : `main.ts` 0 %, `app.config.ts` 0 %, `access-denied.component.ts` 0 %, `admin-dashboard.component.ts` 4,4 %, `admin-shell.component.ts` 31,3 %, `transloco-http.loader.ts` 33,3 %, `app.routes.ts` 42,9 %, `staff-form.component.ts` 50,0 % (branches 12,5 %), `patient-form.component.ts` 65,4 % (branches 18,8 %), `staff-detail.component.ts` 72,2 % (branches 31,3 %), `patient-detail.component.ts` 72,7 % (branches 30,0 %), `auth.service.ts` 74,1 %. Les 17 autres fichiers sont à 92,7 % ou plus (services, intercepteurs, gardes, composants partagés, listes à 100 %).
- **Écart avec la mesure Karma / istanbul** de `23a9b48` (lignes 75,70 %, branches 53,58 %, fonctions 73,84 %, instructions 76,04 %) : lignes **+0,15** point, branches **−1,46**, fonctions **−1,31**, instructions **+0,46**. Cause : fournisseurs différents (v8 contre instrumentation istanbul : unités de branche et de fonction comptées différemment) et périmètres différents (la mesure Karma incluait `src/app/testing/**` et `src/environments/**`, exclus ici : −15 branches de `transloco-testing.ts`, etc.). Les deux mesures racontent la même chose : les formulaires, le tableau de bord et le shell sont les moins testés ; les branches des écrans (27,7 % dans `features`) sont le point faible.
- **Seuils appliqués (décision D14, cliquet)** : `coverageThresholds: { lines: 75, branches: 52 }` dans `angular.json` (échec de `ng test --coverage` sous le seuil). **Échec provoqué** : avec `lines: 99, branches: 99`, la commande affiche `ERROR: Coverage for lines (75.85%) does not meet global threshold (99%)` et `ERROR: Coverage for branches (52.12%) does not meet global threshold (99%)` et sort en **code 1** ; avec `75 / 52`, code 0 ; valeur finale remise à `75 / 52`.
- **`.github/coverage-thresholds.json` : non modifié.** Le format (un entier par solution) permettrait une clé `Dashboard`, mais seul `.github/scripts/check-coverage.sh` le lit, et ce script est propre au backend (rapports Cobertura de coverlet, ReportGenerator) ; le job `frontend` s'appuie sur le seuil du builder. Une entrée dans le JSON serait une **seconde source de vérité sans lecteur**, avec risque de divergence. Le seuil du Dashboard vit donc dans `angular.json` ; la règle du cliquet est consignée dans `docs/CHAINE_CI_CD.md`.
- **Cliquet** : un seuil ne baisse jamais ; une itération qui améliore la couverture relève `lines` et `branches` d'`angular.json` à la valeur mesurée arrondie à l'entier inférieur. Une baisse demande une justification écrite dans la note de l'itération.

### Vérifications finales

| Commande | Résultat |
| --- | --- |
| `npm ci` | OK (463 paquets, contre 1027 avant : −564). Avertissements `glob@7.2.3`, `inflight@1.0.6` et `rimraf@3.0.2` **disparus** (venaient de Karma). Nouvel avertissement : `eslint@9.39.5` « no longer supported » (dist-tag `latest` : 10.15.0 ; `angular-eslint` 22.8 accepte `^8.57 \|\| ^9` : à traiter en Task 10) |
| `npm run build -- --configuration production` | OK ; initial **606,35 ko** (148,50 ko), aucune dépréciation, aucun avertissement de budget |
| `npx ng lint` | « All files pass linting. » |
| `npx ng test --watch=false --coverage` | **182 / 182**, 22 fichiers, durée 7 à 15 s ; seuils 75 / 52 respectés, code 0 |
| `npm audit` | **2 avis** (0 moderate, 2 high, 0 critical), contre 9 en Task 6 et 34 en Angular 21 ; High / Critical : **13 couples**, tous couverts |
| `docker build -f Healthy.Dashboard/Dockerfile .` (WSL, copie hors `/mnt/c`) | OK |

**Audit (D12)** : 7 exceptions retirées, disparues avec Karma : `GHSA-2gc4-cqfq-p2gv`, `GHSA-gr94-w7qr-f4j3`, `GHSA-r635-g3xr-vw7x` (`engine.io`), `GHSA-2m8v-j782-fhvr` (`socket.io-parser`), `GHSA-96hv-2xvq-fx4p` (`ws`), `GHSA-ph9p-34f9-6g65` (`tmp`), `GHSA-r5fr-rjxr-66jc` (`lodash`). **13 restent**, toutes au 31/01/2027 : `brace-expansion` ×5 (chaîne `eslint` → `minimatch` 3) et `fast-uri` ×8 ; 0 avis non couvert (script équivalent à `check-audit.sh`).

### État des lieux zoneless (Task 9 Step 1, préparé ; D6 = oui)

**Dépendances à `zone.js` constatées dans le dépôt** :
- `package.json` : `zone.js` `~0.15.0` (dépendance directe) ;
- `angular.json` : `polyfills: ["zone.js"]` de la cible `build` (ligne 24) et `polyfills: ["zone.js", "zone.js/testing"]` de la configuration `testing` (lignes 72-73, issue de la migration Vitest) ;
- `src/app/app.config.ts` : `provideZoneChangeDetection({ eventCoalescing: true })` ;
- aucun usage de `NgZone`, `ChangeDetectorRef`, `markForCheck`, `detectChanges` (hors tests), `setTimeout` ni `setInterval` dans le code applicatif ; aucun `ngModel` ni `async` pipe.

**Ce qu'il faudra changer (Task 9 Step 2, PA8)** : `provideZonelessChangeDetection()` à la place de `provideZoneChangeDetection(...)` (`provideZonelessChangeDetection` est stable depuis Angular 20.2) ; retirer `zone.js` des deux listes de polyfills d'`angular.json` (le `testing` n'a plus besoin de `zone.js/testing`) et de `package.json` ; relancer `npm ci`. Les `ChangeDetectionStrategy.Eager` (15 fichiers) n'ont plus de sens sans Zone : à retirer ou à remplacer par OnPush, avec la règle de lint `prefer-on-push-component-change-detection` (désactivée en Task 6) à réactiver (**constat déjà fait : OnPush sur tous les composants passe 182 / 182 tests et le lint sans désactiver la règle**, hors couverture de la détection en navigateur).

**Pourquoi le risque est limité** : l'état des composants est en signaux (`signal`, `computed`, `input`, `output`, `viewChild`) ou en observables convertis (`toSignal`) ; les seules propriétés non signal sont des constantes (`columns`, `pageSizeOptions`, `backendColumns`, `scheduleColumns`, `title`) ; les formulaires sont réactifs (mise à jour sur événement) ; `AuthService` publie son état par signaux (`keycloak-js` rappelle depuis des promesses : sans effet sur la détection puisqu'il écrit dans des signaux) ; `TranslocoPipe` appelle `markForCheck` lui-même (constaté dans `@jsverse/transloco` 8).

**Composants Angular Material 22 sensibles** : Angular Material est testé en zoneless par l'équipe Angular : le `CHANGELOG.md` d'Angular Components (consulté le 27/11/2026) contient des correctifs explicitement « zoneless » (virtual scroll, `listbox`, comportement du focus des dialogues et du focus trap « cohérent entre zone et zoneless », `bottom-sheet`). Composants utilisés ici : `button`, `card`, `dialog`, `form-field`, `icon`, `input`, `paginator`, `progress-bar`, `progress-spinner`, `snack-bar`, `table`, `toolbar`. Pas de garantie par le seul CHANGELOG pour ces usages précis : la recette le constate.

**Points de code à surveiller à la Task 9** (mise à jour par un chemin autre qu'un événement DOM ou un signal) : `MatPaginatorIntl.changes` (libellés du paginateur au changement de langue : `TranslocoPaginatorIntl`), `NotificationService` (file de `MatSnackBar`, `afterDismissed` pour enchaîner), `ConfirmService` (`afterClosed`), `AppBreadcrumbComponent` (signal alimenté par `transloco.load`, correctif AN-07-04), les listes (signaux alimentés par `switchMap` sur `HttpClient`), `AdminDashboardComponent` (`Subject` + `switchMap` + signaux), initialisation Keycloak (`provideAppInitializer`).

**Ce que la recette devra vérifier après la Task 9** (CT-07-001 à 008, chaque écran sans interaction supplémentaire après le chargement) : affichage des listes et du tableau de bord à l'arrivée de la réponse HTTP (sans clic) ; indicateur de chargement qui disparaît ; notifications qui s'affichent, s'enchaînent et se ferment seules (CT-07-003, 004, 006) ; ouverture et fermeture des dialogues de création et de confirmation, focus ; libellés du paginateur et du fil d'Ariane qui suivent le changement de langue (CT-07-005, 008) et un rechargement sur page profonde ; bannière d'erreur d'authentification ; erreur API (CT-07-006). Côté tests : retirer `zone.js/testing` et constater que les 182 tests passent en zoneless ; les tests qui s'appuyaient sur `fixture.detectChanges()` explicite restent valides.

### Points d'attention

- `package.json`, `package-lock.json` et `angular.json` : CRLF rétablis après `ng update` et `npm install` ; `ci.yml` reste en LF comme avant.
- La couverture des branches des écrans (`features` : 27,7 %) est le principal angle d'amélioration pour relever les seuils (formulaires, détails).

## Avancement Tasks 9 et 10 : zoneless, OnPush, sécurité des dépendances et clôture (9.8 et 9.9, point d'arrêt 8)

Réalisées sur `iteration/07_migration_angular` (base `e0b2c88`, Angular 22.3). Lots séparables : **C9** (Task 9), **C10** (Task 10, code), puis docs.

### Décisions de l'utilisateur au point d'arrêt 8 (27/11/2026)

- **D6 : zoneless** (déjà consignée) : appliquée en Task 9.
- **D23 : passage en OnPush** (origine : utilisateur, 27/11/2026) : retrait des 15 `ChangeDetectionStrategy.Eager` posés par `ng update` (OnPush par défaut en Angular 22) et **réactivation** de la règle `@angular-eslint/prefer-on-push-component-change-detection` (désactivation et commentaire de `eslint.config.js` retirés).

### Task 9 (C9) : zoneless et OnPush

- `app.config.ts` : `provideZonelessChangeDetection()` à la place de `provideZoneChangeDetection({ eventCoalescing: true })`.
- `angular.json` : `polyfills` retirés de la cible `build` (`["zone.js"]`) et de la configuration `testing` (`["zone.js", "zone.js/testing"]`). `package.json` : `npm uninstall zone.js` (le lock ne contient plus `zone.js` ; il subsiste seulement la déclaration de pair optionnel dans `@angular/core`).
- 15 `Eager` et leurs imports retirés (composants de l'application, trois composants de `shared/ui` et le composant de test du spec du fil d'Ariane).
- `git grep -i "zone.js\|NgZone\|ZoneChange"` dans `Healthy.Dashboard` (hors lock) : **aucune référence** ; aucun réglage zoneless spécifique n'a été nécessaire côté Vitest (le builder `unit-test` fonctionne sans `zone.js/testing`).
- **Résultat des tests en zoneless et OnPush : 182 / 182 des tests existants verts**, lint vert avec la règle réactivée, aucune règle désactivée dans la configuration.
- **Tests ajoutés (22, dont 1 documentant une anomalie)** pour détecter un écran qui ne se rafraîchit pas en zoneless (vrais composants Material, `await fixture.whenStable()` ou attente du DOM, **aucun `detectChanges()` manuel**) :
  - `admin-dashboard.component.spec.ts` (7) : la réponse HTTP différée remplit la vue sans détection manuelle, tri des sondes et pastilles, carte d'erreur, rafraîchissement, ligne vide, sévérités ; `admin-shell.component.spec.ts` (7) : liens selon la politique, connexion / déconnexion, nom d'utilisateur qui apparaît quand le signal change, bannière d'erreur d'authentification, changement de langue (persistance, `lang` du document, retraduction) ; `access-denied.component.spec.ts` (2) ; `transloco-http.loader.spec.ts` (1) ;
  - `shared/ui/zoneless-integration.spec.ts` (5, **sans aucun faux**) : libellés du paginateur qui passent en français quand la langue change (`MatPaginatorIntl.changes`), deux notifications dont la seconde n'apparaît qu'après l'expiration de la première (`afterDismissed`), fermeture par le bouton qui enchaîne la suivante, `ConfirmService` avec le vrai `MatDialog` (rôle `alertdialog`, « Oui » exécute `accept` et ferme, « Non » exécute `reject`).
- **Anomalie préexistante AN-07-05 (corrigée le 30/11/2026, voir « Correctif AN-07-05 »)** : après une erreur du service de santé, les boutons « Retry » et « Refresh health » du tableau de bord ne relancent plus aucune requête. Cause : l'erreur de l'observable interne traverse `switchMap` et termine la souscription principale (`refreshTrigger`), donc `refreshHealth()` n'a plus d'effet. Sans lien avec le zoneless (même comportement avec Zone). Le test `Given_Network_When_RequestFails_Then_RetryReloadsTheHealth` (ex-`it.fails`) est désormais vert.
- **Couverture** (v8) : lignes **81,94 %** (549 / 670), branches **57,91 %** (150 / 259), fonctions 80,82 %, instructions 82,52 % ; seuils appliqués 75 / 52 respectés. Note : le retrait des `Eager` a d'abord fait baisser les lignes à 73,77 % **sans qu'aucune ligne non couverte n'apparaisse** (176 lignes non couvertes avant et après : le dénominateur a perdu 58 lignes toujours exécutées) ; les tests ajoutés ont fait remonter la couverture. **Proposition de nouveau cliquet (non appliquée) : lignes 81, branches 57** (valeurs mesurées arrondies à l'entier inférieur) ; à appliquer par l'utilisateur dans `angular.json` (`coverageThresholds`).
- **Constat de rendu avec interactions automatisées (pas une recette)** : `ng serve --configuration production` (build zoneless et OnPush, Keycloak désactivé, API Patients, Staff et santé simulées hors dépôt par un petit serveur Node de 45 enregistrements, `--proxy-config`) piloté par un script jetable hors dépôt (Chrome headless via le protocole DevTools, sans dépendance, `Runtime.evaluate` et attentes du DOM). **16 vérifications, 16 OK, aucune erreur ni exception console** :
  - Patients : la liste se remplit sans clic (20 lignes), libellé « Showing 1 to 20 of 45 », page suivante (« 21 to 40 », lignes `P-2026-0021…`), taille de page 50 par le sélecteur, ouverture du dialogue de création puis fermeture par Annuler, messages « Required » à la perte de focus, création puis notification « Patient created » et fermeture du dialogue, notification qui se ferme seule après environ 3 s ;
  - détail Patient : fil d'Ariane « Home > Patients > Jane3 Doe » au chargement direct, suppression avec boîte de confirmation (focus initial sur « No », message traduit), « Yes » puis notification « Deleted » et retour sur `/patients` avec liste rechargée ;
  - langue : passage en français depuis le shell (titre « Administration système », `lang="fr"`, `localStorage` à `fr`), libellés du paginateur en français après rechargement (« Affichage de 1 à 20 sur 45 », « Lignes par page »), retour à l'anglais sans recharger (paginateur mis à jour) ;
  - Staff : liste remplie sans clic, détail avec tableau du planning et fil d'Ariane ; tableau de bord : santé affichée sans clic ; accès refusé : politique et fil d'Ariane traduits.
  Non couvert par ce constat : connexion Keycloak réelle, erreurs d'API réelles, comparaison visuelle (captures de référence à prendre par l'utilisateur).

### Task 10 (C10) : sécurité des dépendances

- **Audit** : les 13 exceptions restantes (`brace-expansion` ×5, `fast-uri` ×8) sont **corrigées**, sans `overrides` ni changement de `package.json` : `npm audit fix` (mise à jour du seul `package-lock.json`) passe `brace-expansion` de 1.1.12 à **1.1.22** (chaîne `eslint` → `minimatch` 3, plage de `minimatch` : `^1.1.7`) et `fast-uri` de 3.1.0 à **3.1.9** (chaîne `@angular/cli` → `@angular-devkit/core` → `ajv`, plage : `^3.0.1`). **`npm audit` : 0 vulnérabilité** (`npm audit --audit-level=high` : code 0). `.github/audit-exceptions.md` : tableau **vidé** (en-tête conservé, format et colonnes inchangés) avec une phrase « Aucune exception active au 27/11/2026 » (ligne ignorée par `check-audit.sh`, qui ne lit que les lignes commençant par `|`).
- **ESLint** : l'avertissement « eslint@9.39.5 no longer supported » a conduit à vérifier la compatibilité : **`angular-eslint` 22.8.0 accepte `eslint ^9.0.0 || ^10.0.0`** (correction de ma mention du PA7, qui citait une plage plus ancienne) et `typescript-eslint` 8.74.0 accepte `^10`. Décision prise : `eslint` passé de `^9.28.0` à `~10.15.0` (dernière version 10.15.0), **avec `@eslint/js` `~10.0.1` déclaré** (ESLint 10 ne l'apporte plus : `eslint.config.js` le requiert, il n'était jusque-là fourni que par transitivité). **Vérifié** : `ng lint` vert (aucune nouvelle règle en échec) et **contrôle négatif** (un fichier avec `var` fait échouer `no-var`, supprimé ensuite) ; build, tests et audit inchangés. Écart au plan (non demandé explicitement) : **confirmé par l'utilisateur le 30/11/2026 (D24)**.
- **Dependabot (D10)** : bloc `ignore` temporaire retiré de l'écosystème `npm` de `/Healthy.Dashboard` (YAML relu : plus aucune clé `ignore`).
- **CI de bout en bout (Step 3, à constater sur la PR par l'utilisateur)** : voir la liste des checks attendus ci-dessous.
- `docs/CHAINE_CI_CD.md` : phrase « Les 81 exceptions npm actuelles… » remplacée par le constat « aucune exception npm active ».

### Vérifications finales (état C10, Angular 22.3, zoneless, OnPush, Vitest, ESLint 10)

| Commande | Résultat |
| --- | --- |
| `npm ci` | OK (454 paquets ; 1027 au début de la Task 7). Aucun avertissement de dépréciation (`glob`, `inflight`, `rimraf` et `eslint` 9 ont disparu) |
| `npm run build -- --configuration production` | OK ; initial **567,78 ko** (136,55 ko transférés ; 606,35 ko avec `zone.js`), aucune dépréciation, aucun avertissement de budget (marge d'environ 530 ko sous 1,1 Mo) |
| `npx ng lint` | « All files pass linting. », règle OnPush active, aucune règle désactivée |
| `npx ng test --watch=false --coverage` | **205 tests verts** (203 verts + 1 échec attendu documenté avant le correctif AN-07-05, résorbé ensuite), 27 fichiers ; seuils 81 / 57 respectés (mesure 81,96 % / 57,91 %) ; code 0. Après la revue 1 : 236 tests, voir « Traitement de la revue 1 » |
| `npm audit` | **0 vulnérabilité** ; `npm audit --audit-level=high` : code 0 |
| `docker build -f Healthy.Dashboard/Dockerfile .` (WSL, copie hors `/mnt/c`) | OK |
| `git grep -i "primeng\|karma\|jasmine\|zone.js\|@ngneat\|build-angular\|primeicons\|primeuix"` (`Healthy.Dashboard`, `.github`) | Reliquats justifiés : deux commentaires de code en français citant PrimeNG comme historique (`styles.scss`, `notification.service.ts`), la phrase de `audit-exceptions.md` ; dans `package-lock.json`, uniquement des **déclarations de pairs optionnels non installés** (`karma` dans `@angular/build`, `zone.js` dans `@angular/build` et `@angular/core`) ; `Healthy.Dashboard/README.md` volontairement exclu (itération 08) |

### Checks attendus sur la PR vers `develop` (Step 3, à constater par l'utilisateur)

| Check | Ce qu'il doit montrer |
| --- | --- |
| `frontend` (`ci.yml`) | Node 24 ; `npm ci` ; `npx ng build` sans avertissement de budget ; `npx ng test --watch=false --coverage` : 236 verts, seuils 86 / 73 respectés (lignes 86,72 %, branches 73,74 %) |
| `quality` | `ng lint` vert (ESLint 10, règle OnPush active) et `dotnet format` des solutions (inchangé) |
| `audit` | `npm audit` : aucune vulnérabilité ; `check-audit.sh` : aucune exception active ; audit NuGet inchangé |
| `e2e` | Mode Keycloak vert avec `recette-user` ajouté au realm (D9) : non-régression de `e2e-admin` |
| `images.yml` | Construction (et scan Trivy) de l'image du Dashboard depuis `node:24-alpine` (digest épinglé) sans vulnérabilité `CRITICAL` ou `HIGH` corrigeable ; publication seulement sur `develop` et sur tag |
| `backend`, `integration`, `semgrep`, `gitleaks`, `code-security` | Inchangés par cette itération (aucun fichier backend modifié hors `docker/keycloak/realm-healthy.json`) |

### Clôture : critères d'acceptation du plan, un par un

| Critère | État |
| --- | --- |
| Au moins un test par garde, intercepteur (3), service API, `httpErrorDetail` ; un cas par policy (6) | **Fait** (Task 2, toujours verts) |
| `@angular/core`, `@angular/material`, `@angular/cdk`, `angular-eslint` en 22.x, plus de `primeng` / `@primeuix/themes` / `primeicons`, build sans dépréciation, budget consigné | **Fait** |
| Composants communs testés, polices d'icônes auto-hébergées | **Fait** |
| Plus de `@ngneat/transloco`, `karma*`, `jasmine*`, `@angular-devkit/build-angular` | **Fait** (`@angular-devkit/architect` et `core` restent comme dépendances transitives d'`@angular/cli`) |
| Tests verts sous Vitest, au moins autant qu'en Task 2 (97) | **Fait** : 205 verts (236 après la revue 1) ; l'échec attendu documenté de l'état C10 a été résorbé par le correctif AN-07-05 |
| `ng lint` vert sans règle désactivée ni abaissée non consignée | **Fait** (aucune règle désactivée) |
| CT-07-001 à 008 OK sur Angular 22 + Material | **À recetter par l'utilisateur** (captures de référence à prendre sur `f8ec977`, cahier de recette prêt) |
| `npm audit` sans vulnérabilité haute ou critique ; plus aucune exception npm sans justification | **Fait** : 0 vulnérabilité, 0 exception |
| Node 24 en CI et dans l'image ; `ignore` Dependabot retiré ; exceptions `brace-expansion` corrigées | **Fait** |
| Checks `frontend`, `quality`, `audit` et `e2e` verts sur la PR | **À constater sur la PR** |

### Réserves et limites à la clôture

- **La recette n'est pas jouée** : les captures de référence (Angular 21 + Material 21, `f8ec977`) et CT-07-001 à 008 sur l'état final (Angular 22, zoneless, OnPush) sont à faire par l'utilisateur ; le constat de rendu automatisé ci-dessus n'en tient pas lieu (pas de Keycloak réel, API simulée).
- Anomalies préexistantes ouvertes : AN-07-01 (`httpErrorDetail` n'affiche pas les erreurs de validation), AN-07-02 (URL relative commençant par `http`), AN-07-03 (messages d'erreur en anglais, non traduits). AN-07-04 et AN-07-05 sont corrigées ; AN-07-06 et AN-07-07 (revue 1) aussi, voir « Traitement de la revue 1 ».
- Hors périmètre (itération 08, 8.3.8, écart consigné) : `Healthy.Dashboard/README.md` (PrimeNG, `@primeuix/themes`, PrimeIcons, commande de test Karma), `README.md` racine (lignes décrivant « Angular 19 », « PrimeNG 19 », `@ngneat/transloco`) et `docs/FRONTEND_ARCHITECTURE.md` (mentionne encore PrimeNG parmi des exemples) restent à mettre à jour ; l'écart des commandes de test du README (`ng test` désormais sous Vitest, sans navigateur) est donc connu.
- Cliquet de couverture (D14) : **relevé à lignes 86, branches 73** dans `angular.json` (`coverageThresholds`), validé par l'utilisateur le 30/11/2026 (étape intermédiaire 81 / 57 après le correctif AN-07-05) ; `ng test --watch=false --coverage` : 236 tests verts, lignes 86,72 %, branches 73,74 %, code 0 (mesure après le traitement de la revue 1).
- Branche locale `wip/07-angular-22-primeng-22` : supprimable (tout ce qui restait pertinent est repris).
- Statuts des plans (`docs/PLAN_DE_TRAVAIL.md` 9.1 à 9.10 et 5.C.3, `planning/README.md`, `docs/realisation/README.md`) : « 🟡 réalisé, recette à faire », puis ✅ le 30/11/2026 à la clôture (voir « Recette et clôture »).

## Correctif AN-07-05 (30/11/2026)

- **Cause** : dans `AdminDashboardComponent`, l'erreur de `getHealth()` traversait `switchMap` et terminait la souscription principale sur `refreshTrigger` ; « Retry » et « Refresh health » (`refreshTrigger.next()`) n'avaient plus aucun effet.
- **Correctif** : `catchError` placé **dans** le `switchMap`, sur l'observable interne ; il positionne l'état d'erreur (mêmes effets qu'avant : `health` et `healthRoundTripMs` à `null`, message via `formatHealthError`) et renvoie `EMPTY`, donc le flux principal reste vivant. Le gestionnaire `error` de la souscription, devenu inatteignable, est retiré. Affichage et reste du comportement inchangés.
- **Test rouge puis vert** : `it.fails` retiré sur `Given_Network_When_RequestFails_Then_RetryReloadsTheHealth` ; échec constaté avant correctif (`AssertionError: expected 1 to be 2`, ligne `expect(health.calls).toBe(2)`), puis vert après. Ajout de `Given_RepeatedErrors_When_RefreshClicked_Then_ErrorStaysAndRetryRemainsPossible` (erreur répétée : l'erreur reste affichée, un nouvel essai reste possible, puis succès).
- **Vérifications** : `ng test --watch=false --coverage` : 205 tests verts, aucun échec attendu ; lignes 81,96 %, branches 57,91 % (seuils 81 / 57 inchangés) ; `ng lint` vert ; build de production OK, sans dépréciation ni avertissement de budget.
- **D24** : décision ESLint 10 consignée au tableau des décisions.

## Traitement de la revue 1 (30/11/2026)

Revue : `docs/realisation/revues/iteration-07-fin-revue-1.md` (REV-07-001 à REV-07-015). Décision de l'utilisateur du 30/11/2026 : **REV-07-001 à 010 corrigés** ; **REV-07-011 à 015 écartées (facultatives)**, sans modification (CLAUDE.md pour 011, virgules finales des imports des formulaires pour 012, avertissement `npm install-scripts` pour 013, garde du libellé de plage du paginateur pour 014, plan de l'itération 08 pour 015). Aucune décision D1 à D24 remise en cause ; aucun changement fonctionnel hors les correctifs ci-dessous. Chaque correctif commence par un test rouge, sauf REV-07-010 (tests de comportements existants, avec contrôle par mutation) et les points documentaires.

### REV-07-001 (majeur, AN-07-06) : listes Patients et Staff arrêtées après une première erreur

- **Cause** : dans `PatientListComponent` et `StaffListComponent`, l'erreur de `api.list()` traversait le `switchMap` et terminait la souscription principale sur `loadRequest$` (même mécanisme qu'AN-07-05) ; la recherche, le changement de page et le rechargement après création n'avaient plus aucun effet. Défaut préexistant (`onLazyLoad` sur `8c8b586`).
- **Correctif** : `catchError` placé **dans** le `switchMap`, sur l'observable interne (avec `finalize`) ; il remet `rows` et `totalCount` à vide, publie la même notification (même `summary`, même `detail`, `life: 8000`) et renvoie `EMPTY`. Le gestionnaire `error` de la souscription, devenu inatteignable, est retiré ; les seuls gestionnaires `error` restants dans les listes sont ceux de la création (`onCreateSave`).
- **Tests rouges puis verts** (3 par liste, 6 en tout) : `Given_ListError_When_SearchSubmittedAfterRecovery_Then_ListReloads`, `Given_ListError_When_NextPageAfterRecovery_Then_PageLoads`, `Given_ListError_When_CreateSucceedsAfterRecovery_Then_TableReloads`. Échec avant correctif : `AssertionError: expected 1 to be 2 // Object.is equality` (`api.listCalls.length`), 6 échecs sur 211 tests ; verts après.
- **Autres flux du même type, vérifiés** (`git grep` de `new Subject`, `switchMap` et `subscribe` hors specs) : tableau de bord (corrigé en AN-07-05) ; détails Patient et Staff (`catchError` déjà dans le `switchMap`, `EMPTY`) ; soumissions (création, modification, suppression) : observables à une émission, terminés par construction ; `gateway-health.service` : simple `http.get`, piloté par le tableau de bord ; fil d'Ariane et paginateur : REV-07-004. Aucun autre flux à corriger.
- **Cahier** : CT-07-006 complété (étape 5 : après le redémarrage de l'API, « Search » ou un changement de page recharge la liste).

### REV-07-002 (majeur, AN-07-07) : fichiers de traduction demandés à la Gateway

- **Constat avant correctif** : test unitaire rouge (ci-dessous), puis navigateur : `ng serve --configuration development` (port 4300, le 4200 étant occupé par un autre serveur local), Chrome headless piloté par CDP (domaine Network), Keycloak absent donc simulé par une redirection `login_required`, Gateway non démarrée sur le poste. Requêtes `i18n` observées : **`http://localhost:5160/i18n/en.json`** (en-tête `X-Correlation-ID` joint, plus une pré-requête CORS), plusieurs tentatives (réessais de Transloco), toutes en `net::ERR_CONNECTION_REFUSED` (404 avec une Gateway réelle) ; page rendue avec des **clés brutes** (`dashboard`, `login`, `home`, `dashboard.errors.network`). Cas conteneur : `Healthy.Dashboard/docker/40-env.sh` écrit `gatewayUrl` depuis `DASHBOARD_GATEWAY_URL`, que `docker-compose.full.yml` (ligne 163) fixe à `http://localhost:5160` : même défaut avec la pile Docker complète, alors que nginx sert bien `/i18n/*.json` sur son propre hôte.
- **Cause** : le loader utilisait le `HttpClient` racine, donc les trois intercepteurs ; `gatewayBaseUrlInterceptor` préfixe toute URL relative par `gatewayUrl`.
- **Choix argumenté** : option (a) de la revue, le loader bâtit son `HttpClient` sur `HttpBackend` (`new HttpClient(inject(HttpBackend))`) et contourne les intercepteurs. Les chemins réellement appelés sont `/api/v1/Patients`, `/api/v1/Staff` (services API), `/health` (`gateway-health.service`) et `/i18n/<langue>.json` (loader) : l'option (b) (ne préfixer que `/api/` et `/health`) obligerait à lister les chemins d'API dans l'intercepteur, changerait son contrat (AN-07-02 resterait inchangée) et continuerait d'envoyer le jeton Bearer et l'en-tête de corrélation à des fichiers statiques. Un `HttpContextToken` aurait donné le même résultat, au prix d'un jeton partagé entre deux fichiers. Aucun appel d'API n'est modifié.
- **Test rouge puis vert** : `Given_GatewayUrlAndInterceptors_When_GetTranslation_Then_FileRequestedOnAppOriginWithoutApiHeaders` (`transloco-http.loader.spec.ts` : les trois intercepteurs et un jeton Bearer actifs, `gatewayUrl` à `http://gw.test:5160`). Échec avant correctif : `Expected one matching request for criteria "Match URL: /i18n/fr.json", found none. Requests received are: GET http://gw.test:5160/i18n/fr.json.` ; vert après (`/i18n/fr.json`, sans `Authorization` ni `X-Correlation-ID`).
- **Vérification finale en navigateur** (configuration `development`, `gatewayUrl` renseigné, même protocole) : `GET http://127.0.0.1:4300/i18n/en.json` puis `fr.json` en **200**, sans en-tête `Authorization` ni `X-Correlation-ID` ; libellés traduits au premier affichage en **anglais** (« Dashboard », « Sign-in unavailable… ») et en **français** (« Tableau de bord », « Connexion », « Santé de la plateforme et performances ») selon `healthy.lang`. Le texte « [object Object] » du bandeau de connexion est un artefact de la redirection Keycloak simulée, pas du Dashboard.
- **Cahier** : l'étape 5 de l'environnement de recette précise que les fichiers de traduction viennent du Dashboard lui-même.

### REV-07-003 : fuite de `TranslocoPaginatorIntl`

- **Cause** : l'abonnement à `langChanges$` (flux racine qui ne se termine jamais) n'était pas borné ; le fournisseur étant par composant, une instance restait vivante à chaque ouverture d'une liste.
- **Correctif** : `inject(DestroyRef)` et `takeUntilDestroyed(this.destroyRef)` dans le `pipe`.
- **Test rouge puis vert** : `Given_DestroyedPaginatorHost_When_LanguageSwitches_Then_IntlNoLongerUpdatesNorEmits` (`zoneless-integration.spec.ts` : intl récupérée sur l'injecteur du composant hôte, `fixture.destroy()`, puis `setActiveLang('fr')`). Échec avant correctif : `expected 'Lignes par page' to be 'Rows per page'` ; vert après.

### REV-07-004 : échec de chargement d'une langue

- **Cause** : `transloco.load` lève `TranslationLoadError` quand la langue et le repli échouent ; le `toSignal` du fil d'Ariane mémorise l'erreur (relancée à chaque lecture du `computed`) et l'abonnement du paginateur se terminait.
- **Correctif** : fil d'Ariane, `catchError(() => of(lang))` dans le `switchMap` (retour aux libellés par défaut, flux vivant) ; paginateur, `catchError(() => EMPTY)` dans le `switchMap` (libellés conservés dans la langue précédente, flux vivant, pas de relance de `changes`). Alternative justifiée pour le paginateur : `EMPTY` plutôt que `of(...)`, car un rafraîchissement avec une langue non chargée remplacerait les libellés par des clés brutes.
- **Tests rouges puis verts** : `Given_FrenchLoadFails_When_LanguageSwitches_Then_RenderDoesNotThrowAndBreadcrumbSurvives` (loader dont le français échoue ; un `ErrorHandler` de test collecte les erreurs de rendu), échec avant correctif : `expected [ TranslationLoadError {…} ] to deeply equal []` ; `Given_FrenchLoadFails_When_LanguageSwitchesBackToEnglish_Then_IntlStillFollowsLanguage` (paginateur), échec avant correctif : `expected 0 to be greater than 0` (flux terminé) avec une `TranslationLoadError` non gérée. Remarque : le **pipe `transloco` de la bibliothèque**, utilisé dans le gabarit du fil d'Ariane, s'abonne lui-même à la langue sans gestionnaire d'erreur ; son erreur non gérée est interceptée dans le test du fil d'Ariane (`config.onUnhandledError` de `rxjs`, restauré en `finally`) pour que le test ne porte que sur le signal `langTick`. Ce comportement de la bibliothèque n'est pas corrigé ici (hors périmètre).

### REV-07-005 : `@angular/platform-browser-dynamic`

- `git grep` : seule occurrence hors lock, `package.json:21` ; aucun import dans `src/` ni dans `angular.json`. Retrait par `npm uninstall @angular/platform-browser-dynamic` (1 ligne en moins dans `package.json`, 19 dans `package-lock.json`, fins de ligne conservées). Vérifié : `git grep` vide (lock compris), `npm ci`, `npm audit` (**0 vulnérabilité**), `ng lint`, tests, build de production (initial 567,76 ko) et `docker build -f Healthy.Dashboard/Dockerfile .` sous WSL (copie hors `/mnt/c`) : OK.

### REV-07-006 et REV-07-007 : documents périmés

- **Note** : tableau d'avancement (commits au lieu de « non commité »), phrase du point d'arrêt 1 datée, checks attendus et clôture (205 verts, seuils 81 / 57), dernière section remplacée par « Reste à faire par l'utilisateur (clôture) ».
- **Cahier** `recette/iteration-07.md` : statut (référence `f8ec977`, campagne finale à jouer) et section « Automatisation » (tests Vitest, rendu Material) ; ajouts liés à REV-07-001 et 002 (CT-07-006, environnement).
- **`docs/PLAN_DE_TRAVAIL.md`** : 5.C.3 (236 tests Vitest verts, couverture 86,72 % / 73,74 %) et historique du 30/11/2026. **`docs/realisation/README.md`** : contrats (Dependabot sans bloc `ignore`, aucune exception d'audit npm), changements de comportement (D21, D22, AN-07-04 à 07 corrigées), ligne de l'itération 07 (236 tests verts). **Plan** `planning/iteration-07-migration-angular.md` : D14 (cliquet relevé à 81 / 57 le 30/11/2026), D24 ajoutée, entrée d'historique du 30/11/2026.

### REV-07-008 : commit `76cdd02` sans corps

Écart consigné : `76cdd02` (`chore(deps): drop the npm audit exceptions and the temporary Dependabot ignore block`) n'a pas de corps `Iteration 07 (task 10)` (son corps répète le sujet). Historique non réécrit ; impact nul sur git-cliff, qui lit le sujet. L'utilisateur peut reformuler le message avant la PR s'il le souhaite.

### REV-07-009 : `aria-describedby` du dialogue de confirmation

- **Correctif** : `CONFIRM_MESSAGE_ID = 'hd-confirm-message'` posé en `id` de `mat-dialog-content` (`confirm-dialog.component.ts`) et passé en `ariaDescribedBy` dans les options de `dialog.open` (`confirm.service.ts`).
- **Test rouge puis vert** : `Given_Confirmation_When_Opened_Then_AlertDialogIsDescribedByItsMessage` (`zoneless-integration.spec.ts` : `aria-describedby` du `[role="alertdialog"]` désigne un élément dont le texte est le message). Échec avant correctif : `expected null to be truthy` ; il échoue aussi si l'option est retirée.

### REV-07-010 : tests des formulaires Patient et Staff

- **Livré** : `patient-form.component.spec.ts` (9 tests) et `staff-form.component.spec.ts` (11 tests), style D2 (aucun `vi.fn` ni espion, vrais composants Material, aucune détection manuelle, `whenStable`), noms `Given_When_Then`. Patient : bouton d'envoi désactivé à vide, `mat-error` « Required » après `blur`, e-mail invalide, e-mail blanc accepté, émission de `save` avec le corps nettoyé (valeurs optionnelles à `null`), état « enregistrement » (bouton désactivé, pastille), pré-remplissage, annulation. Staff : mêmes contrôles, bannière `role="alert"` pour un personnel médical sans département (visible après interaction, disparaît à la saisie du département, absente pour un non médical), ajout et retrait de créneaux (valeurs par défaut 09:00 / 17:00), corps normalisé (`HH:mm:ss`, spécialités une par ligne), pré-remplissage des créneaux.
- **Pas de rouge préalable** : les tests décrivent des comportements existants et passent d'emblée. Contrôle par mutation : un bouton sans `[disabled]` et une bannière sans condition `touched` dans `staff-form.component.html` font échouer 3 tests (`Given_EmptyForm_…`, `Given_MedicalWithoutDepartment_…`, `Given_SavingInput_…`) ; gabarit restauré.
- **Couverture** : `patient-form.component.ts` 92,3 % (instructions) et 81,25 % (branches), `staff-form.component.ts` 88,52 % et 67,85 % (contre 50 à 65 % de lignes et 12,5 % / 18,8 % de branches avant).

### Vérifications (poste Windows, Node 24, `Healthy.Dashboard/`)

| Commande | Résultat |
| --- | --- |
| `npm ci` | OK ; `npm audit` : **0 vulnérabilité** |
| `npx ng lint` | « All files pass linting. » |
| `npx ng test --watch=false --coverage` | **236 tests verts, 29 fichiers** (205 avant la revue : +31) ; lignes **86,72 %** (588/678), branches **73,74 %** (191/259), fonctions 86,15 %, instructions 87,07 % ; seuils 81 / 57 respectés, code 0 |
| `npm run build -- --configuration production` | OK ; initial **567,76 ko** (136,63 ko transférés), aucun avertissement |
| `docker build -f Healthy.Dashboard/Dockerfile .` (WSL, copie hors `/mnt/c`) | OK |

**Cliquet de couverture (D14), relevé** : `coverageThresholds` de `angular.json` passe à **lignes 86, branches 73** (mesures arrondies à l'entier inférieur, comme en D14), validé par l'utilisateur le 30/11/2026.

## Anomalie AN-07-08 (recette, 30/11/2026) : connexion Keycloak impossible depuis le Dashboard

- **Symptôme** : au retour de la page de connexion Keycloak, le bandeau « Sign-in unavailable. Failed to fetch » s'affiche ; l'utilisateur reste non connecté.
- **Cause** : le client `healthy-api` de `docker/keycloak/realm-healthy.json` déclarait `"webOrigins": ["+"]` (origines déduites des URI de redirection). Les URI de redirection étant à port joker (`http://localhost:*`), Keycloak 25 n'en déduit aucune origine : la réponse du point de jeton (`POST /realms/healthy/protocol/openid-connect/token`, 200) ne porte pas `Access-Control-Allow-Origin` et le navigateur la bloque. La requête préalable `OPTIONS` et la découverte OIDC portent l'en-tête, ce qui masquait le défaut. Défaut **préexistant**, sans lien avec Angular 22 ; non détecté par la CI, car le job `e2e` (`Healthy.E2E`) obtient ses jetons côté serveur, sans navigateur ni CORS.
- **Preuve (rouge puis vert)** : `curl -X POST -H "Origin: http://localhost:4200" -d "grant_type=password&client_id=healthy-api&username=e2e-admin&password=e2e-dev-password" http://localhost:8080/realms/healthy/protocol/openid-connect/token -D -` : avant, 200 sans `Access-Control-Allow-Origin` ; après, `Access-Control-Allow-Origin: http://localhost:4200`.
- **Correctif** : `"webOrigins": ["+", "http://localhost:4200", "http://localhost:4300"]` (Dashboard `ng serve` et Dashboard de la pile Docker complète). Le realm n'étant importé qu'au premier démarrage, la même valeur a été appliquée au Keycloak local en cours par l'API d'administration (`PUT /admin/realms/healthy/clients/{id}`) ; sur un autre poste, recréer le volume (`docker compose down -v`) ou ajouter les origines dans la console d'administration (client `healthy-api`, « Web origins »).
- **Suivi** : un test de non-régression en navigateur (connexion PKCE de bout en bout) relève de l'itération 08.

## Anomalie AN-07-09 (recette, 30/11/2026) : API Patient et Staff en 401 avec un jeton valide

- **Symptôme** : connecté en `e2e-admin`, les pages Patients et Personnel affichent « Unauthorized — sign in or check your token ». Réponse de l'API : 401, `WWW-Authenticate: Bearer error="invalid_token", error_description="The audience 'healthy-api' is invalid"`, via la Gateway comme en appel direct à Patient (`https://localhost:7007`).
- **Cause** : le jeton porte `aud: healthy-api`, mais les `appsettings.json` de Patient et Staff ne déclarent pas `Authentication:Audience` (seule la Gateway le fait). `AddKeycloakJwtAuthentication` laisse alors la validation d'audience active sans audience attendue : tout jeton est rejeté. La pile Docker complète n'est pas touchée (`Authentication__Audience: healthy-api` dans `docker-compose.full.yml`), d'où des checks `e2e` verts. Les prérequis de recette (`environnement-recette-locale.md`, `recette/iteration-07.md`) ne définissaient que `Authority` et `RequireHttpsMetadata`. Défaut **préexistant**, sans lien avec Angular 22.
- **Correctif retenu pour la recette** (documentation seule, aucun code modifié) : ajout de `$env:Authentication__Audience = 'healthy-api'` aux prérequis des deux cahiers.
- **Suivi (itération 08)** : rendre le comportement sûr par défaut, par exemple déclarer `Authentication:Audience` dans l'`appsettings.json` de chaque API ou faire échouer le démarrage quand `Authority` est défini sans `Audience`, avec un test rouge au préalable.

## Anomalie AN-07-10 (recette, 30/11/2026) : vider la recherche ne ramène pas la liste d'origine

- **Constat (utilisateur)** : après une recherche, effacer le texte du champ (ou cliquer sur sa croix) laisse la liste filtrée ; il fallait encore valider (Entrée ou « Rechercher »). Comportement **identique sous Angular 19** (`a9f0e8c`, même `onSearchInput`), donc pas une régression de la migration ; traité dans l'itération 07 sur décision de l'utilisateur (écart au périmètre « comportement identique » de l'itération).
- **Correctif** : `onSearchInput` de `PatientListComponent` et `StaffListComponent` relance le chargement de la première page sans recherche quand le champ devient vide alors qu'une recherche est appliquée (aucun rechargement sinon). Côté Staff, seule la recherche est retirée : les filtres de type et de rôle déjà appliqués sont conservés, les saisies non validées ne sont pas appliquées. Étendu à la demande de l'utilisateur (« si ce comportement existait dans d'autres fonctionnalités ») au filtre texte « rôle » de Staff (`onRoleInput`), même règle : seul le filtre de rôle est retiré. Recensement des champs du Dashboard (`git grep` de `keydown.enter`, `type="search"`, `(input)=`, `(change)=`) : les seuls filtres texte sont la recherche Patients, la recherche Staff et le rôle Staff ; les autres champs sont des formulaires de saisie. Étendu ensuite (constat de l'utilisateur : « le filtre Médical/Non médical ne semble pas fonctionner ») à la liste déroulante « type » de Staff (`onStaffTypeFilterChange`) : l'API filtre correctement (`staffType=0` et `1` vérifiés par appel direct), mais la sélection n'était appliquée qu'à la validation, comme sous Angular 19 ; elle s'applique désormais dès le changement, y compris le retour à « tous les types », en conservant la recherche et le rôle déjà appliqués.
- **Tests (rouges puis verts)** : `Given_ActiveSearch_When_FieldCleared_Then_ReloadsFirstPageWithoutSearch`, `Given_NoActiveSearch_When_FieldCleared_Then_NoReload` (Patients) ; `Given_ActiveSearchAndFilters_When_SearchFieldCleared_Then_ReloadsFirstPageKeepingAppliedFilters`, `Given_NoActiveSearch_When_SearchFieldCleared_Then_NoReload`, `Given_ActiveRoleAndFilters_When_RoleFieldCleared_Then_ReloadsFirstPageKeepingAppliedFilters`, `Given_NoActiveRole_When_RoleFieldCleared_Then_NoReload`, `Given_AppliedFilters_When_StaffTypeSelected_Then_ReloadsFirstPageWithTypeKeepingAppliedFilters`, `Given_TypeFilterApplied_When_AllTypesSelected_Then_ReloadsWithoutTypeFilter` (Staff). `ng test --watch=false --coverage` : **244 tests verts**, 29 fichiers, seuils 86 / 73 respectés ; `ng lint` : aucun problème.

## Ecarts au plan

- Task 1, Step 2 : le port 8080 n'est plus occupé (le plan prévoyait un blocage) ; la pile n'a cependant pas été démarrée par l'implémenteur et l'E2E n'a pas été rejoué en local (voir ci-dessus).
- Task 2, Step 2 : le cas « erreurs de validation » de `httpErrorDetail` n'est pas transformé par le code (AN-07-01).
- Task 2 : `initKeycloak` Keycloak activé non couvert en test unitaire (limite de keycloak-js, voir ci-dessus).
- `docs/SECURITE.md` modifié (une phrase) en conséquence de D9, non listé dans les fichiers de la Task 1.
- Revue 1 : `76cdd02` sans corps `Iteration 07 (task 10)` (REV-07-008, historique non réécrit) ; retrait de `@angular/platform-browser-dynamic` (REV-07-005, non prévu au plan initial).
- Ajout du fichier utilitaire `src/app/testing/environment-override.ts`, non listé au plan (aide commune aux specs, sans effet sur le build de l'application : `tsconfig.app.json` ne compile que `main.ts`).

## Reste à faire par l'utilisateur (clôture)

1. ~~Relire et commiter les lots de correctifs de la revue 1~~ : fait (`5de41d0` à `bee3c13`, revue 2 `b82b834`) ; cliquet de couverture relevé à 86 / 73 (utilisateur, 30/11/2026).
2. ~~Prendre les captures de référence sur `f8ec977` (Angular 21 + Material 21, suffixe `-ng21mat`) et jouer la **campagne finale CT-07-001 à CT-07-008** sur l'état de clôture (Angular 22, zoneless, OnPush) avec les correctifs de la revue 1, en configuration `development` (CT-07-005 : libellés traduits, FR/EN ; CT-07-006 : rechargement de la liste après le redémarrage de l'API).~~ : campagne finale jouée, recette prononcée OK le 30/11/2026 ; captures non prises.
3. ~~Constater les checks de la PR vers `develop`~~ : fait, verts (voir « Validations sur GitHub »).
4. Supprimer la branche locale `wip/07-angular-22-primeng-22` (reste à faire) ; ~~passer les statuts à ✅~~ : fait le 30/11/2026.
5. Constater la CI verte sur le dernier commit de la PR (correctifs de recette AN-07-08 à 10 ajoutés après `b82b834`), puis fusionner la PR.

## Validations sur GitHub

| Date | Vérification | Résultat |
| --- | --- | --- |
| 30/11/2026 | PR de l'itération vers `develop` (HEAD `b82b834`) : checks `backend`, `integration`, `frontend` (Vitest, seuils de couverture 86 / 73), `quality` (`dotnet format`, `ng lint`), `audit` (0 vulnérabilité, aucune exception), `e2e` (mode Keycloak), `semgrep`, `gitleaks` | **Verts** (constat de l'utilisateur) |

## Recette et clôture (30/11/2026)

- **Campagne finale** CT-07-001 à 008 jouée par l'utilisateur sur l'état de clôture (Angular 22, zoneless, OnPush), configuration `development`, mode Keycloak : **recette prononcée OK par l'utilisateur**.
- **Captures de référence** (`-ng21mat` sur `f8ec977`) : non prises ; la campagne finale tient lieu de recette (écart au plan, accepté par l'utilisateur en prononçant la recette).
- **Anomalies relevées pendant la campagne** : AN-07-08 (origines web du client Keycloak), AN-07-09 (audience JWT absente des prérequis de recette), AN-07-10 (filtres des listes Patients et Staff appliqués à l'effacement et à la sélection) : corrigées. AN-07-03 constatée (message d'erreur de l'API en anglais quand un membre du personnel est introuvable) : reportée à l'itération 08 comme prévu.
- **Reporté à l'itération 08** : AN-07-01 à 03, REV-07-018, correctif de code d'AN-07-09 (audience déclarée par chaque API ou démarrage en échec), test de connexion PKCE en navigateur (AN-07-08), documentation 8.3.8 (`Healthy.Dashboard/README.md`, `README.md`, `docs/FRONTEND_ARCHITECTURE.md`).
- **Statuts** passés à ✅ : `docs/PLAN_DE_TRAVAIL.md` (chantier 9, 9.1 à 9.10, 5.C.3, historique), `planning/README.md`, `planning/iteration-07-migration-angular.md` (Task 10, Steps 3 et 4, historique), `docs/realisation/README.md`, `docs/realisation/recette/iteration-07.md` (synthèse de campagne).
