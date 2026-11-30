# Iteration 07 - Fin d'itération (taches 1 a 12) - Revue 1

**Base** : `8c8b586` (fusion de l'itération 06 dans `develop`) ; périmètre : `git diff 8c8b586..d3dcd05`, soit 26 commits, de `341cdad` (plan amendé) à `d3dcd05` (correctif AN-07-05 et D24). Arbre de travail propre · **Relecteur** : sous-agent relecteur · **Verdict** : Corrections requises

> Revue réalisée le 30/11/2026 sur la branche `iteration/07_migration_angular`. C'est la revue unique de fin d'itération.
>
> - **Références** : plan `planning/iteration-07-migration-angular.md` (D1 à D23, Tasks 1 à 12, critères d'acceptation, décision de sortie) ; note `docs/realisation/implementation-notes/iteration-07.md` (D1 à D24, qui font foi ; AN-07-01 à 05) ; ADR `docs/adr/0002-bibliotheque-composants-dashboard.md` ; cahier `docs/realisation/recette/iteration-07.md` ; `docs/PLAN_DE_TRAVAIL.md` (chantier 9, 5.C.3) ; `docs/SECURITE.md` ; `docs/CHAINE_CI_CD.md` ; `.github/` ; `Healthy.Dashboard/Dockerfile` ; `docker/keycloak/realm-healthy.json` ; `CLAUDE.md`.
> - **Décisions validées** (D6, D14 à D24) : elles ne sont pas remises en cause ; seule la conformité de l'implémentation à ces décisions est contrôlée.
> - **Numérotation** : points `REV-07-001` et suivants. Gravités : Bloquant, Majeur, Mineur, et **Remarque** (sans correction exigée), comme demandé pour cette revue.
> - **Préexistant** : un point est dit préexistant quand le défaut est déjà présent sur `8c8b586`.

## Synthese

**Conformité au plan.** Les douze tâches sont réalisées, chacune dans des commits séparés (D1). Les critères d'acceptation cochés dans le plan sont vérifiés sur le code :

- tests : au moins un test par garde, par intercepteur et par service API, plus `httpErrorDetail` ; un cas autorisé et un cas refusé pour chacune des 6 policies ;
- dépendances : `@angular/core`, `@angular/material`, `@angular/cdk` et `angular-eslint` en 22.x ; plus aucun `primeng`, `@primeuix/themes`, `primeicons`, `@ngneat/transloco`, `karma*`, `jasmine*`, `@angular-devkit/build-angular` ni `zone.js` dans `package.json` ;
- composants communs : tous testés ;
- `ng lint` : vert, et `eslint.config.js` ne désactive aucune règle (la règle OnPush est réactivée, D23) ;
- audit : `npm audit` sans vulnérabilité, tableau d'exceptions vide ;
- Node 24 en CI et dans l'image ;
- Dependabot : plus aucun bloc `ignore`.

Les deux critères restants, la recette CT-07-001 à 008 et les checks de la PR, sont correctement présentés comme « à faire par l'utilisateur ». Les écarts sont consignés dans la note :

- police `@material-symbols/font-400` au lieu de `material-symbols` ;
- retrait de `@angular/animations` ;
- `p-toast` maintenu jusqu'au C4 ;
- seuil de couverture dans `angular.json` plutôt que dans `coverage-thresholds.json` ;
- `@angular-devkit/build-angular` retiré dès la Task 7 ;
- ESLint 10 (D24) ;
- `.vscode/launch.json`.

**Fidélité fonctionnelle (PrimeNG → Material).**

- **Listes** : `mat-table` + `mat-paginator` en pagination serveur. Options 10 / 20 / 50, `length` égal au total serveur, première page demandée dans le constructeur, retour à la page 1 à la recherche, rechargement de la page courante après création.
- **Dialogues** : `MatDialog` aux largeurs prévues.
- **Suppression** : confirmée par `ConfirmService`, en rôle `alertdialog`, focus initial sur « Non », Échap pour refuser.
- **Notifications** : file `MatSnackBar` conforme à D21 (`politeness` assertive pour les erreurs, 8 s pour les erreurs, 3 s par défaut).
- **Fil d'Ariane** : maison (`nav`, `ol`, `aria-current`), correctif AN-07-04 en place.
- **Tableau de bord** : correctif AN-07-05 (`catchError` dans le `switchMap`) en place.
- **i18n** : les clés FR et EN sont identiques (comparaison des 2 fichiers : aucune clé orpheline, aucune clé utilisée absente). Libellés du paginateur dans les deux langues.

Deux défauts **préexistants**, non consignés, touchent cependant la recette à venir :

- les listes Patients et Staff meurent après une première erreur de chargement, même famille qu'AN-07-05 (REV-07-001) ;
- les fichiers de traduction sont demandés à la Gateway dès que `gatewayUrl` est renseigné, ce qui est le cas de l'environnement de recette documenté (REV-07-002).

**Zoneless / OnPush.**

- L'état des composants est en signaux.
- Les flux sont fermés par `takeUntilDestroyed` ou `toSignal`. `afterDismissed` et `afterClosed` se terminent d'eux-mêmes.
- `MatPaginatorIntl.changes` est émis après chaque chargement de langue ; un test d'intégration sans faux objet le vérifie.

Deux réserves :

- l'abonnement de `TranslocoPaginatorIntl`, fourni au niveau du composant, n'est jamais libéré (REV-07-003) ;
- un échec de `transloco.load` fait lever une erreur au fil d'Ariane (REV-07-004).

**Sécurité.**

- Gardes, policies, intercepteurs et routes ne sont pas modifiés : le diff de `core/auth/*.ts`, `core/http/*.ts` et `app.routes.ts` hors specs se limite à l'import Transloco et à `access-denied`.
- Aucune ressource externe : le build ne contient aucune occurrence de `googleapis`, `gstatic` ni d'un CDN, et la police est servie depuis `media/`.
- Le realm de développement est cohérent avec `SECURITE.md:22` (`recette-user`, rôle `user` seul, réserve « jamais importé hors développement »).
- Licences des 25 dépendances directes dans `package-lock.json` : MIT, Apache-2.0 ou 0BSD. Aucune dépendance transitive n'a de licence absente ou non libre ; seul cas composite, `@bufbuild/protobuf` (Apache-2.0 AND BSD-3-Clause).

**Tests.** 205 tests verts dans 27 fichiers, contre 97 en Task 2.

- Aucun fichier de test supprimé (`--diff-filter=D` vide). Seul `app.component.spec.ts` est modifié, pour l'import.
- Style D2 respecté : aucun `vi.fn`, `spyOn`, `createSpyObj`, `vi.mock`, `.skip` ni `.only`.
- Noms `Given_When_Then`, sauf le test préexistant `should create the app`.
- Les tests vérifient le DOM réel : vrais composants Material, `whenStable`, sans `detectChanges()` manuel dans les nouveaux tests zoneless. Aucun test creux relevé.
- Seuils 81 / 57 respectés (81,96 % / 57,91 %). Exclusions justifiées : `testing`, `environments` et les specs.

**CI.**

- Job `frontend` : Node 24, `npx ng build`, puis `npx ng test --watch=false --coverage`, bloquant.
- Jobs `quality` et `audit` en Node 24.
- Actions toujours épinglées par SHA (`git grep` vide).
- `audit-exceptions.md` : tableau vide, compatible avec `check-audit.sh` (seules les lignes `|` à date ISO sont lues ; un fichier d'exceptions actives vide conduit à `BLOCKING` sur tout avis High ou Critical, comportement attendu).
- Dockerfile : `node:24-alpine` épinglé par digest.

**Langue et commits.**

- Commentaires nouveaux en français ; noms et messages en anglais.
- 25 commits sur 26 portent le corps `Iteration 07 (...)` ; `76cdd02` ne l'a pas (REV-07-008).

**Documentation.** Les statuts sont « réalisé, recette à faire » partout. Plusieurs décomptes et seuils sont périmés depuis le 30/11 (REV-07-006, REV-07-007). Le report de `Healthy.Dashboard/README.md`, de `README.md` et de `FRONTEND_ARCHITECTURE.md` à l'itération 08 (8.3.8) est consigné.

**Validations rejouées par le relecteur** (poste Windows, Node 24.22.1, npm 11.19.1, `Healthy.Dashboard/`, arbre `d3dcd05`) :

| Commande | Résultat |
| --- | --- |
| `npm ci` | OK, 454 paquets, 0 vulnérabilité. Avertissement npm `install-scripts` sur 4 paquets (REV-07-013) |
| `npx ng lint` | « All files pass linting. » |
| `npx ng test --watch=false --coverage` | **27 fichiers, 205 tests verts**. Lignes 81,96 % (550/671), branches 57,91 % (150/259), fonctions 80,82 %, instructions 82,55 %. Code 0 (seuils 81 / 57) |
| `npm run build -- --configuration production` | OK. Initial **567,76 ko** (136,59 ko transférés). Ni avertissement de budget ni de dépréciation |
| `npm audit --audit-level=high` | « found 0 vulnerabilities », code 0 |
| Comparaison des clés `public/i18n/en.json` / `fr.json` et des clés littérales du code | Aucune différence, aucune clé manquante |
| Champs `license` du lock (dépendances directes et transitives) | Voir « Sécurité » ci-dessus |
| `git grep -nE "uses: [^@]+@(v[0-9]\|main\|master)" -- .github/workflows` | Vide |
| `grep -rlE "googleapis\|gstatic\|cdn\." dist/healthy-dashboard/browser` | Vide ; police unique `media/material-symbols-outlined-*.woff2` |

Non rejoués : `docker build` (WSL), E2E et checks de la PR. Aucun point de cette revue n'en dépend.

**Bilan** : 0 point bloquant, 2 majeurs (REV-07-001, REV-07-002, tous deux préexistants), 8 mineurs (REV-07-003 à REV-07-010), 5 remarques (REV-07-011 à REV-07-015).

## Points

### REV-07-001 — Listes Patients et Staff : une erreur de chargement termine le flux, plus aucune recherche ni pagination ne recharge la liste (même famille qu'AN-07-05)

**Gravite** : Majeur (préexistant, non consigné)
**Emplacement** :

- `Healthy.Dashboard/src/app/features/patients/patient-list/patient-list.component.ts:84-117` (gestionnaire `error` à la ligne 104) ;
- `Healthy.Dashboard/src/app/features/staff/staff-list/staff-list.component.ts:89-124` (ligne 111) ;
- tests `patient-list.component.spec.ts:213` et `staff-list.component.spec.ts:255`.

**Reference** :

- plan, Task 12 Step 5 : « Comportements inchangés : rechargement à la recherche, retour à la première page, messages d'erreur » ;
- CT-07-006, qui arrête puis redémarre l'API Patient ;
- note, correctif AN-07-05 (même cause) ;
- CLAUDE.md, « Façon de travailler » 4 (anomalie consignée) et 5 (test rouge d'abord).

**Constat** : `loadRequest$` est un `Subject` piloté par `switchMap(() => api.list(...))`. L'erreur HTTP traverse le `switchMap`, atteint le gestionnaire `error` de `subscribe` et **termine la souscription**. Ensuite, `onSearchSubmit()`, `onPage()` et `refreshTable()` (après une création) appellent `loadRequest$.next(...)` sans aucun effet, et la liste reste vide jusqu'à ce qu'on quitte l'écran.

C'est exactement la cause d'AN-07-05, corrigée le 30/11 pour le tableau de bord seulement. Le défaut existe déjà sur `8c8b586` (même code avec `onLazyLoad`).

Ni la note ni le cahier ne le mentionnent. Les tests `Given_ListError_…` ne vérifient que la notification et les lignes vides, pas qu'un chargement suivant reste possible.

En recette, CT-07-006 (« pas de blocage ») passera, mais une recherche ou un changement de page après le redémarrage de l'API ne fera rien.

**Correction attendue** :

1. Ajouter un test rouge dans chaque spec, par exemple `Given_ListError_When_SearchSubmittedAfterRecovery_Then_ListReloads`. Premier appel en erreur, puis `api.listResult = of(page)`, puis `onSearchSubmit()`. Attendu : `api.listCalls` vaut 2 et les lignes sont affichées. Constater l'échec avant correctif et consigner la sortie.
2. Corriger comme pour AN-07-05 : `catchError` **dans** le `switchMap`, sur l'observable de `api.list(...)`. Il remet `rows` et `totalCount` à vide, publie la notification existante (même `summary`, même `detail`, `life: 8000`) et renvoie `EMPTY`. Retirer le gestionnaire `error` de `subscribe`, devenu inatteignable.
3. Consigner l'anomalie (AN-07-06, préexistante, corrigée) dans la note.
4. Compléter CT-07-006 du cahier : après le redémarrage de l'API, « Search » recharge la liste.

**Verification** :

- les deux nouveaux tests sont rouges avant correctif et verts après ;
- `npx ng test --watch=false --coverage` vert, seuils 81 / 57 inchangés ou relevés ;
- `grep -n "error: (err: unknown)" Healthy.Dashboard/src/app/features/*/*-list/*-list.component.ts` ne renvoie plus que les gestionnaires de création (lignes ~168 et ~185).

**Decision** : A corriger — **Corrigé le 30/11/2026** : listes Patients et Staff : `catchError` dans le `switchMap`, 6 tests rouges puis verts (AN-07-06) (voir la note d'itération, « Traitement de la revue 1 »)

### REV-07-002 — Fichiers de traduction demandés à la Gateway dès que `gatewayUrl` est renseigné (recette `npm start` et pile Docker complète)

**Gravite** : Majeur (préexistant, non consigné ; touche directement la recette à jouer)
**Emplacement** :

- `Healthy.Dashboard/src/app/core/i18n/transloco-http.loader.ts:11` (`this.http.get(\`/i18n/${lang}.json\`)`) ;
- `Healthy.Dashboard/src/app/core/http/http-interceptors.ts:8-15` (`gatewayBaseUrlInterceptor` préfixe toute URL qui ne commence pas par `http`) ;
- `Healthy.Dashboard/src/app/app.config.ts:39-46` (intercepteurs appliqués au `HttpClient` racine, celui du loader) ;
- `Healthy.Dashboard/src/environments/environment.development.ts:6` (`gatewayUrl: 'http://localhost:5160'`) ;
- `docker-compose.full.yml:163` (`DASHBOARD_GATEWAY_URL: http://localhost:5160`) ;
- `Healthy.Gateway/src/Healthy.Gateway/appsettings.json:36-88` (routes `/api/...` seulement) ;
- cahier `docs/realisation/recette/iteration-07.md:36` (« `npm start` … configuration `development` »).

**Reference** :

- cahier de recette : tous les CT, en particulier CT-07-005 (langue) et CT-07-008 (fil d'Ariane traduit) ;
- décision de sortie du plan (« Angular 22 recetté ») ;
- CLAUDE.md, « Façon de travailler » 4 et 5.

**Constat** : le loader Transloco utilise le `HttpClient` racine, qui porte les trois intercepteurs.

- `/i18n/en.json` est une URL relative, donc `gatewayBaseUrlInterceptor` la réécrit en `http://localhost:5160/i18n/en.json`. Le test existant `Given_RelativeUrlWithLeadingSlash_When_Request_Then_PrefixedByGatewayUrl` (`http-interceptors.spec.ts:51`) fige justement ce préfixage.
- La Gateway n'expose aucune route `/i18n/**` (YARP `/api/...`, santé, Swagger) : la requête aboutit en 404.
- Après `failedRetries`, Transloco tente la langue de repli (`en`), elle aussi servie par la Gateway, puis lève `TranslationLoadError` : les textes restent des clés brutes.

Cela concerne la configuration `development` (`npm start`, celle du cahier) et la pile `docker-compose.full.yml`. La configuration `production` servie par `ng serve`, sans `env.js`, garde `gatewayUrl` vide : c'est celle de tous les constats de rendu de l'implémenteur (note, lignes 369, 433, 507 et 601), d'où l'absence de symptôme.

Accessoirement, le jeton Bearer et l'en-tête `X-Correlation-ID` sont joints à ces requêtes de fichiers statiques.

Constat par lecture du code (les quatre maillons ci-dessus sont dans le dépôt) ; non rejoué en navigateur par le relecteur.

**Correction attendue** :

1. Confirmer d'abord le défaut : `npm start`, onglet Réseau, requête `http://localhost:5160/i18n/en.json` en 404, ou constat équivalent. Le consigner dans la note (AN-07-07, préexistante).
2. Test rouge : dans `transloco-http.loader.spec.ts`, configurer `provideHttpClient(withInterceptors([gatewayBaseUrlInterceptor]))` avec `overrideEnvironment({ gatewayUrl: 'http://gw' })`. Attendu : `controller.expectOne('/i18n/fr.json')`. Il échoue aujourd'hui (URL `http://gw/i18n/fr.json`).
3. Corriger en sortant les ressources de l'application du préfixage, au choix (le choix est consigné) :
   - (a) le loader contourne les intercepteurs avec `new HttpClient(inject(HttpBackend))` ;
   - (b) `gatewayBaseUrlInterceptor` ne préfixe que les chemins d'API (`/api/`, `/health`).

   (a) évite aussi d'envoyer le jeton Bearer.
4. Mettre à jour le cahier si une précaution de recette change.

**Verification** :

- le nouveau test est rouge puis vert, et la suite complète reste verte ;
- `npm start` : onglet Réseau, `GET http://localhost:4200/i18n/en.json` en 200, sans en-tête `Authorization` (si (a)) ;
- l'interface est traduite au premier affichage, et le passage FR/EN fonctionne (CT-07-005).

**Decision** : A corriger — **Corrigé le 30/11/2026** : chargeur Transloco construit sur `HttpBackend` (hors intercepteurs), test rouge puis vert, vérifié en navigateur (AN-07-07) (voir la note d'itération, « Traitement de la revue 1 »)

### REV-07-003 — `TranslocoPaginatorIntl` : abonnement à `langChanges$` jamais libéré, une fuite à chaque ouverture d'une liste

**Gravite** : Mineur
**Emplacement** : `Healthy.Dashboard/src/app/shared/ui/transloco-paginator-intl.ts:14-22` ; fourni par composant (`PAGINATOR_INTL_PROVIDER`, lignes 46-49), dans `patient-list.component.ts:41` et `staff-list.component.ts:40`
**Reference** : priorité 3 de la revue (fuites de souscription, `takeUntilDestroyed` / `DestroyRef`) ; convention du code de l'itération (chaque `subscribe` de composant est borné par `takeUntilDestroyed`)

**Constat** : le constructeur s'abonne à `this.transloco.langChanges$`, flux du `TranslocoService` racine qui ne se termine jamais, sans `takeUntilDestroyed`. Le fournisseur étant déclaré dans `providers` des listes, une nouvelle instance est créée à chaque ouverture de Patients ou de Staff. Chaque instance reste ensuite référencée par l'abonnement, et retraduit ses libellés et relance un `load` à chaque changement de langue. La fuite croît avec la navigation dans une session longue. Aucun test ne détruit le composant hôte.

**Correction attendue** :

- `private readonly destroyRef = inject(DestroyRef);`, puis `.pipe(switchMap(...), takeUntilDestroyed(this.destroyRef))`. Le `DestroyRef` d'un fournisseur de composant est celui de l'injecteur de nœud, détruit avec le composant.
- Test : créer `PaginatorHostComponent` (déjà présent dans `zoneless-integration.spec.ts`), récupérer l'instance d'intl par `fixture.debugElement.injector.get(MatPaginatorIntl)`, appeler `fixture.destroy()`, puis `setActiveLang('fr')`. Attendu : `intl.itemsPerPageLabel` reste en anglais et `changes` n'émet plus.

**Verification** : le test ajouté est rouge avant correctif et vert après ; `grep -n "takeUntilDestroyed" Healthy.Dashboard/src/app/shared/ui/transloco-paginator-intl.ts` renvoie une ligne.
**Decision** : A corriger — **Corrigé le 30/11/2026** : `takeUntilDestroyed` dans `TranslocoPaginatorIntl`, test rouge puis vert (voir la note d'itération, « Traitement de la revue 1 »)

### REV-07-004 — Échec de chargement d'une langue : le fil d'Ariane lève une erreur à chaque rendu et le paginateur cesse de suivre la langue

**Gravite** : Mineur
**Emplacement** : `Healthy.Dashboard/src/app/core/navigation/app-breadcrumb.component.ts:76-81` (`toSignal(langChanges$.pipe(switchMap(lang => transloco.load(lang)…)))`, lu dans `items`, ligne 96) ; `Healthy.Dashboard/src/app/shared/ui/transloco-paginator-intl.ts:16-21` (`subscribe` sans gestionnaire d'erreur)
**Reference** : correctif AN-07-04 (Task 12) ; priorité 3 de la revue (flux RxJS) ; aggravé par REV-07-002

**Constat** : quand la langue demandée et la langue de repli échouent, `transloco.load` lève `TranslationLoadError` (`@jsverse/transloco`, `handleFailure`). C'est le cas aujourd'hui en configuration `development` (REV-07-002) et en cas de panne réseau.

- `toSignal` mémorise l'erreur : chaque lecture de `langTick()` la relance, donc le `computed` `items` lève une exception à chaque détection de changements du shell. Avant le correctif AN-07-04, le fil d'Ariane affichait simplement des clés brutes.
- Dans `TranslocoPaginatorIntl`, l'erreur termine l'abonnement (erreur non gérée remontée à la console) : les libellés ne suivent plus aucun changement de langue ultérieur.

**Correction attendue** :

- Dans les deux flux, intercepter l'erreur **dans** le `switchMap` : `this.transloco.load(lang).pipe(map(() => lang), catchError(() => of(lang)))`. On retombe alors sur le comportement d'avant, des clés ou libellés par défaut sans exception, et le flux reste vivant.
- Tests : loader de test qui renvoie `throwError` pour `fr`. Attendu : `setActiveLang('fr')` ne lève pas d'exception au rendu, et le fil d'Ariane comme le paginateur se mettent à jour au retour à `en`.

**Verification** : les deux tests ajoutés sont rouges avant correctif et verts après ; la suite complète reste verte.
**Decision** : A corriger — **Corrigé le 30/11/2026** : `catchError` dans le `switchMap` du fil d'Ariane (`of(lang)`) et du paginateur (`EMPTY`), 2 tests rouges puis verts (voir la note d'itération, « Traitement de la revue 1 »)

### REV-07-005 — `@angular/platform-browser-dynamic` conservé alors qu'il n'est plus importé et que toute son API est dépréciée

**Gravite** : Mineur
**Emplacement** : `Healthy.Dashboard/package.json:21` ; `Healthy.Dashboard/src/main.ts:1` (`bootstrapApplication` depuis `@angular/platform-browser`) ; `node_modules/@angular/platform-browser-dynamic/types/platform-browser-dynamic.d.ts:23,32` (`@deprecated Use the platformBrowser function instead from @angular/platform-browser`)
**Reference** : plan, but (« remplacer les dépendances dépréciées ») et décision de sortie (« sans dépendance dépréciée ») ; `PLAN_DE_TRAVAIL.md` § 9, critère « Plus aucune dépendance dépréciée »

**Constat** : `git grep platform-browser-dynamic -- Healthy.Dashboard/src Healthy.Dashboard/angular.json` est vide : le paquet n'est importé nulle part. Il a pourtant été monté de 19 à 22 à chaque étape. Ses API sont toutes marquées `@deprecated` en 22.3 ; le paquet npm lui-même ne porte pas de champ `deprecated`, d'où son absence des avertissements de `npm ci`. Ce cas n'est pas consigné dans la note.

**Correction attendue** :

- `npm uninstall @angular/platform-browser-dynamic`, en rétablissant les CRLF de `package.json` et du lock ;
- puis build, lint et tests ;
- consigner le retrait dans la note, section Task 10.

**Verification** : `git grep -n "platform-browser-dynamic" -- Healthy.Dashboard ':!Healthy.Dashboard/package-lock.json'` est vide ; `npm ci`, `npm run build -- --configuration production`, `npx ng lint` et `npx ng test --watch=false --coverage` sont verts.
**Decision** : A corriger — **Corrigé le 30/11/2026** : `@angular/platform-browser-dynamic` retiré (`npm uninstall`), build, tests, audit et `docker build` verts (voir la note d'itération, « Traitement de la revue 1 »)

### REV-07-006 — Note de réalisation : avancement, checks attendus et « reste à faire » périmés

**Gravite** : Mineur
**Emplacement** :

- `docs/realisation/implementation-notes/iteration-07.md:51-55` : Tasks 6, 11, 12, 7/8, 9/10 « non commité(e)s » ;
- même fichier, `:57` : « Point d'arrêt 1 … Rien n'est commité » ;
- `:623` et `:659` : « 203 tests verts + 1 échec attendu » ;
- `:632` : check `frontend` attendu « 203 verts, seuils 75 / 52 » ;
- `:679-684` : section « Reste a faire par l'utilisateur (point d'arrêt 1) », qui demande encore la recette sur Angular 19 et la fermeture d'une PR Dependabot ;
- cahier `docs/realisation/recette/iteration-07.md:5` (« recette de référence sur Angular 19 : à jouer ») et `:213` (« 97 tests Karma / Jasmine … rendu PrimeNG »).

**Reference** : `docs/realisation/README.md` (note tenue à jour dans la même tâche) ; CLAUDE.md, « Façon de travailler » 4 ; Task 10 Step 3 (le tableau « Checks attendus » sert à constater la PR)

**Constat** : tout est commité jusqu'à `d3dcd05`, l'état réel est de 205 tests verts sans échec attendu, et les seuils sont à 81 / 57 (`angular.json`). Le tableau des checks attendus annonce pourtant « 203 verts, seuils 75 / 52 » : comparer la PR à ce tableau induirait en erreur.

La recette de référence sur Angular 19 est abandonnée de fait : la référence devient `f8ec977`, avec des captures `-ng21mat`. Le cahier le dit plus bas, mais son en-tête et sa section « Automatisation » décrivent toujours l'état du 27/11 matin.

**Correction attendue** :

- **Note.** Remplacer « non commité(e) » par les commits correspondants dans le tableau d'avancement :

  | Tâche | Commits |
  | --- | --- |
  | Task 11 | `40220bd`, `8ac9bf2` |
  | Task 12 | `8159d17` à `0bef6a8`, `f8ec977` |
  | Task 6 | `81da42d`, `23a9b48` |
  | Tasks 7-8 | `961e23d`, `e0b2c88` |
  | Tasks 9-10 | `75527d8`, `76cdd02`, `f5b81e2`, `62e5465`, `335dd07`, `d3dcd05` |

- Retirer ou dater la phrase de la ligne 57.
- Lignes 623, 632 et 659 : « 205 tests verts, seuils 81 / 57 ».
- Remplacer la section finale par un « Reste à faire par l'utilisateur (clôture) » : captures sur `f8ec977`, campagne finale CT-07-001 à 008, checks de la PR, suppression de `wip/07-angular-22-primeng-22`.
- **Cahier.** Mettre à jour la ligne 5 (référence `f8ec977`, campagne finale à jouer) et la ligne 213 (205 tests Vitest, rendu Material).

**Verification** :

- `grep -n "non commit" docs/realisation/implementation-notes/iteration-07.md` ne renvoie que des passages explicitement historiques ;
- `grep -n "203 verts\|75 / 52" docs/realisation/implementation-notes/iteration-07.md` ne renvoie que la décision D14 d'origine ;
- `grep -n "Karma" docs/realisation/recette/iteration-07.md` ne renvoie plus la section « Automatisation ».

**Decision** : A corriger — **Corrigé le 30/11/2026** : note, cahier de recette : commits, 205 puis 236 tests, seuils 81 / 57, reste à faire de clôture (voir la note d'itération, « Traitement de la revue 1 »)

### REV-07-007 — Plan, `PLAN_DE_TRAVAIL.md` et README de réalisation : décomptes, seuils et contrats périmés ; D24 absente du plan

**Gravite** : Mineur
**Emplacement** :

- `docs/PLAN_DE_TRAVAIL.md:270` (5.C.3 : « 204 tests Vitest (203 verts + 1 anomalie documentée) ») ;
- `docs/PLAN_DE_TRAVAIL.md:437` (historique : « seuils lignes 75 % et branches 52 % ») ;
- `docs/realisation/README.md:104` (contrats : « Dependabot (`ignore` temporaire des majeures, D10), exceptions d'audit npm (échéance du 31/12/2026) ») ;
- `docs/realisation/README.md:107` (« Aucun comportement fonctionnel n'est modifié ») ;
- `docs/realisation/README.md:124` (« 204 tests (203 verts + 1 anomalie documentée) ») ;
- `planning/iteration-07-migration-angular.md:68` (D14 : seuil 75 / 52) ;
- plan, « Choix de cadrage » sans D24 ; « Historique du plan » sans entrée au 30/11/2026.

**Reference** : CLAUDE.md, « Organisation » (pilotage et trace) et « Façon de travailler » 4 ; note D14 et D24 (30/11/2026)

**Constat** : le relèvement du cliquet à 81 / 57, le correctif AN-07-05 et la décision D24 (ESLint 10), tous du 30/11, sont consignés dans la note mais pas reportés dans les documents de pilotage.

`docs/realisation/README.md:104` décrit comme contrat en vigueur un bloc `ignore` et une échéance d'audit qui n'existent plus.

La phrase de la ligne 107 contredit D21 (notifications en file d'attente), D22 (aspect) et les correctifs AN-07-04 et AN-07-05.

**Correction attendue** :

- `PLAN_DE_TRAVAIL.md:270` : « 205 tests Vitest verts, couverture 81,96 % / 57,91 % ».
- `PLAN_DE_TRAVAIL.md` : ajouter une ligne d'historique au 30/11/2026 (cliquet 81 / 57, AN-07-05, D24), ou corriger la ligne 437.
- `docs/realisation/README.md:104` : « Dependabot sans bloc `ignore` (retiré en Task 10) ; aucune exception d'audit npm ».
- `docs/realisation/README.md:107` : « Aucune fonctionnalité nouvelle ; changements de comportement décidés : D21, D22 ; anomalies AN-07-04 et AN-07-05 corrigées ».
- `docs/realisation/README.md:124` : 205 tests verts.
- Plan : compléter D14 (« cliquet relevé à 81 / 57 le 30/11/2026 »), ajouter D24 au tableau, et ajouter une entrée d'historique au 30/11/2026.

**Verification** : `grep -rn "204 tests\|203 verts" docs/PLAN_DE_TRAVAIL.md docs/realisation/README.md` est vide ; `grep -n "D24" planning/iteration-07-migration-angular.md` renvoie une ligne ; `grep -n "31/12/2026" docs/realisation/README.md` ne renvoie plus la ligne 104.
**Decision** : A corriger — **Corrigé le 30/11/2026** : `PLAN_DE_TRAVAIL.md`, `docs/realisation/README.md`, plan (D14, D24, historique du 30/11/2026) (voir la note d'itération, « Traitement de la revue 1 »)

### REV-07-008 — Commit `76cdd02` sans corps `Iteration 07 (task 10)`

**Gravite** : Mineur
**Emplacement** : commit `76cdd02` (`chore(deps): drop the npm audit exceptions and the temporary Dependabot ignore block`), dont le corps répète le sujet
**Reference** : CLAUDE.md, « Façon de travailler » 2 (« corps `Iteration NN (tasks x to y)` »)
**Constat** : `git show -s --format=%B 76cdd02` affiche le sujet deux fois, sans ligne `Iteration 07 (...)`. Les 25 autres commits du périmètre sont conformes. git-cliff s'appuie sur le sujet, donc l'impact sur le CHANGELOG est nul ; seule la traçabilité est touchée.
**Correction attendue** : réécrire l'historique d'une branche partagée n'en vaut pas la peine. Il suffit de consigner l'écart dans la note (section « Ecarts au plan » : « `76cdd02` sans corps `Iteration 07 (task 10)` »). Si la branche n'est pas encore poussée, l'utilisateur peut aussi reformuler le message avant la PR (il commite lui-même).
**Verification** : `grep -n "76cdd02" docs/realisation/implementation-notes/iteration-07.md` renvoie la mention, ou `git show -s --format=%B <sha réécrit>` contient `Iteration 07 (task 10)`.
**Decision** : A corriger (consignation) — **Corrigé le 30/11/2026** : écart consigné dans la note (« Ecarts au plan »), historique non réécrit (voir la note d'itération, « Traitement de la revue 1 »)

### REV-07-009 — Dialogue de confirmation `alertdialog` sans description accessible (`aria-describedby`)

**Gravite** : Mineur
**Emplacement** : `Healthy.Dashboard/src/app/shared/ui/confirm.service.ts:31-38` (options de `dialog.open`, sans `ariaDescribedBy`) ; `Healthy.Dashboard/src/app/shared/ui/confirm-dialog.component.ts` (gabarit : `<mat-dialog-content class="hd-confirm__message">` sans `id`)
**Reference** : plan, Task 12 Step 2 (« focus et fermeture au clavier », accessibilité) ; WAI-ARIA APG, motif *Alert and Message Dialogs* (un `alertdialog` référence son message par `aria-describedby`)
**Constat** : `MatDialog` relie automatiquement le titre (`aria-labelledby` vers `mat-dialog-title`) mais pas le message. À l'ouverture, un lecteur d'écran annonce « Confirm delete », puis le bouton « No » qui a le focus, sans lire « Are you sure…? ». L'ancien `p-confirm-dialog` avait le même rôle ; le nouveau composant, qui revendique le rôle `alertdialog`, doit en remplir le contrat.
**Correction attendue** :

- Donner un identifiant stable au message (`id="hd-confirm-message"` sur `mat-dialog-content`) et passer `ariaDescribedBy: 'hd-confirm-message'` dans les options de `open`.
- Compléter `zoneless-integration.spec.ts` : `document.querySelector('[role="alertdialog"]')?.getAttribute('aria-describedby')` désigne un élément dont le texte vaut le message.

**Verification** : le test ajouté est vert, et il échoue si l'option est retirée.
**Decision** : A corriger — **Corrigé le 30/11/2026** : `ariaDescribedBy` et `id` du message, test rouge puis vert (voir la note d'itération, « Traitement de la revue 1 »)

### REV-07-010 — Formulaires Patient et Staff : validations et état du bouton non couverts par un test après le changement de gabarit

**Gravite** : Mineur
**Emplacement** :

- `Healthy.Dashboard/src/app/features/patients/patient-form/patient-form.component.html` ;
- `Healthy.Dashboard/src/app/features/staff/staff-form/staff-form.component.html` (bannière `role="alert"` ligne 2, `mat-error`, créneaux de planning) ;
- aucun `patient-form.component.spec.ts` ni `staff-form.component.spec.ts`.

**Reference** : plan, Task 12 Step 5 (« Comportements inchangés … messages d'erreur ») ; priorité 2 de la revue (formulaires et validations) ; note, ligne 538 (formulaires les moins couverts, branches 12,5 % et 18,8 %)

**Constat** : la migration a profondément réécrit les gabarits :

- `mat-form-field`, `mat-error` affiché aussi après soumission ;
- bannière « département requis » devenue `role="alert"` ;
- pastille de chargement à la place de `[loading]` ;
- sélecteurs natifs `matNativeControl`.

Aucun test ne vérifie que « Required » ou « Invalid email » apparaissent à la perte de focus en OnPush, que la bannière apparaît pour un personnel médical sans département, que le bouton d'envoi est désactivé tant que le formulaire est invalide, ni l'ajout et le retrait d'un créneau. Ces comportements ne sont couverts que par le constat automatisé hors dépôt et par la recette.

**Correction attendue** : ajouter un spec par formulaire, en faux objets simples (D2), sur le vrai rendu Material et sans `detectChanges()` manuel :

- champ requis vide puis `blur` : `mat-error` traduit ;
- e-mail invalide : message ;
- bouton d'envoi `disabled` tant que le formulaire est invalide, puis émission de `save` avec le corps attendu ;
- Staff : bannière `role="alert"` pour Medical sans département, ajout et retrait d'un créneau.

Relever ensuite le cliquet si la mesure le permet (règle du cliquet, `CHAINE_CI_CD.md`).

**Verification** : `npx ng test --watch=false --coverage` vert, avec `patient-form.component.ts` et `staff-form.component.ts` couverts au-delà des 50 à 65 % de lignes actuels ; nouveaux seuils consignés dans la note si relevés.
**Decision** : A corriger — **Corrigé le 30/11/2026** : `patient-form.component.spec.ts` et `staff-form.component.spec.ts` (20 tests), couverture des formulaires 92 % et 89 % (voir la note d'itération, « Traitement de la revue 1 »)

### REV-07-011 — CLAUDE.md : la ligne des seuils de couverture ignore le seuil du Dashboard dans `angular.json`

**Gravite** : Remarque
**Emplacement** : `CLAUDE.md:50` (« Seuils : couverture dans `.github/coverage-thresholds.json` (cliquet : jamais à la baisse) ») ; `Healthy.Dashboard/angular.json` (`coverageThresholds` `lines: 81`, `branches: 57`) ; `docs/CHAINE_CI_CD.md:68`
**Reference** : note, D14 (seuil du Dashboard dans `angular.json`, consigné) ; CLAUDE.md, « Organisation »
**Constat** : la décision est consignée et `CHAINE_CI_CD.md` la décrit. Mais CLAUDE.md, lu par tout agent, ne cite que `coverage-thresholds.json` : un implémenteur de l'itération 08 pourrait chercher le seuil du Dashboard au mauvais endroit. Le relecteur ne modifie pas CLAUDE.md.
**Correction attendue** : facultative. L'utilisateur peut compléter la ligne : « (Dashboard : `coverageThresholds` de `Healthy.Dashboard/angular.json`, D14 de l'itération 07) ».
**Verification** : `grep -n "angular.json" CLAUDE.md` renvoie la mention.
**Decision** : Ecarté (décision de l'utilisateur ; aucun impact sur le code) — consigné le 30/11/2026 : écartée, facultative

### REV-07-012 — Virgule finale perdue dans les imports de `@angular/core` des deux formulaires

**Gravite** : Remarque
**Emplacement** : `Healthy.Dashboard/src/app/features/patients/patient-form/patient-form.component.ts:6` et `Healthy.Dashboard/src/app/features/staff/staff-form/staff-form.component.ts:7` (`output` sans virgule finale)
**Reference** : lisibilité ; style des autres fichiers (virgules finales en import multiligne)
**Constat** : c'est un reliquat du retrait de `ChangeDetectionStrategy` (C9). C'est cosmétique, et aucune règle de lint ne le signale.
**Correction attendue** : rétablir `output,` à l'occasion d'une correction voisine (REV-07-010).
**Verification** : `grep -n "  output$" Healthy.Dashboard/src/app/features/*/*-form/*.ts` est vide.
**Decision** : Ecarté (cosmétique, à traiter avec REV-07-010) — consigné le 30/11/2026 : écartée, facultative

### REV-07-013 — `npm ci` (npm 11.19) avertit que 4 paquets ont des scripts d'installation non couverts par `allowScripts`

**Gravite** : Remarque
**Emplacement** : sortie de `npm ci` dans `Healthy.Dashboard/` : `@parcel/watcher`, `esbuild` (`postinstall`), `lmdb`, `msgpackr-extract` ; note, ligne 620 (« Aucun avertissement de dépréciation »)
**Reference** : D13 (avertissements consignés) ; job `frontend` et image Docker (`npm ci`)
**Constat** : ce n'est pas une dépréciation, et la note n'est donc pas inexacte. L'avertissement annonce cependant un changement de comportement de npm : si une version future bloque ces scripts par défaut, le `postinstall` d'`esbuild`, qui vérifie le binaire de la plateforme, ne s'exécutera plus en CI ni dans l'image.
**Correction attendue** : facultative. Consigner l'avertissement dans la note (section Task 10). À terme, déclarer explicitement les scripts autorisés (`npm install-scripts approve esbuild …`, versionné), lors d'une montée de npm ou de Node.
**Verification** : `npm ci` sans avertissement `install-scripts`, ou mention dans la note.
**Decision** : Ecarté (pas d'effet actuel ; suivi recommandé) — consigné le 30/11/2026 : écartée, facultative

### REV-07-014 — Libellé de plage du paginateur sans garde si la page courante dépasse le total

**Gravite** : Remarque
**Emplacement** : `Healthy.Dashboard/src/app/shared/ui/transloco-paginator-intl.ts:31-38`
**Reference** : fidélité du libellé de plage (Task 12 Step 2) ; implémentation par défaut de `MatPaginatorIntl.getRangeLabel` (borne `endIndex` quand `startIndex >= length`)
**Constat** : si le total serveur diminue pendant que l'utilisateur est sur la dernière page (suppression par un tiers, puis `refreshTable()` après une création), on obtient `start > length`, par exemple « Showing 41 to 30 of 30 ». Le cas est rare : la suppression depuis le détail recrée la liste en page 1, et la recherche revient à la page 1. Le libellé par défaut de Material traite ce cas.
**Correction attendue** : facultative. Reprendre la garde de Material (`const end = start - 1 < length ? Math.min(start - 1 + pageSize, length) : start - 1 + pageSize;`), avec un test `Given_PageBeyondLength_When_RangeLabel_Then_…`.
**Verification** : test ajouté vert.
**Decision** : Ecarté (cas marginal, comportement identique à l'ancien `pageReport` de PrimeNG) — consigné le 30/11/2026 : écartée, facultative

### REV-07-015 — Étape 8.3.8 et plan de l'itération 08 : PrimeNG cité, Angular Material absent

**Gravite** : Remarque
**Emplacement** : `docs/PLAN_DE_TRAVAIL.md:367` (8.3.8 : « versions Angular / PrimeNG / Transloco et outil de test ») ; `planning/iteration-08-documentation-et-commentaires-fr.md:96` (« `FRONTEND_ARCHITECTURE.md` (Angular 22, Transloco, Vitest) »)
**Reference** : décision de sortie du plan 07 (report à 8.3.8) ; note, ligne 658 (liste des documents reportés)
**Constat** : le report est bien consigné dans la note et le plan. En revanche, l'étape 8.3.8 et le plan de l'itération 08 ne mentionnent ni Angular Material, ni Material Symbols, ni l'ADR 0002, ni le retrait de PrimeNG, que les trois documents décrivent encore (`README.md:35,178,185`, `Healthy.Dashboard/README.md:20-21,54-58,102`, `FRONTEND_ARCHITECTURE.md:32`).
**Correction attendue** : facultative. Compléter 8.3.8 et la Task concernée du plan 08 : « Angular Material + CDK et Material Symbols (ADR 0002), retrait de PrimeNG, commandes de test Vitest ».
**Verification** : `grep -n "Material" planning/iteration-08-documentation-et-commentaires-fr.md` renvoie la mention.
**Decision** : Ecarté (relève du cadrage de l'itération 08 ; à reprendre lors de sa relecture de plan) — consigné le 30/11/2026 : écartée, facultative

## Points verifies sans remarque

**Plan et note.**

- D1 : un commit par étape (Tasks 3, 4, 5, 6, 7-8, 9-10 et 12 en C1 à C5, plus le correctif F) ; corps `Iteration 07 (...)` partout sauf REV-07-008. Mélange Task 9 / Task 10 dans `75527d8` justifié dans son corps.
- D9 : `recette-user` dans `docker/keycloak/realm-healthy.json` (rôle `user` seul, e-mail vérifié, mot de passe non temporaire) ; `SECURITE.md:22` mis à jour (deux utilisateurs, réserve « jamais importé hors développement »).
- D10 : bloc `ignore` posé en `9c26547`, retiré en `76cdd02` ; `dependabot.yml` identique à la base, sans clé `ignore`.
- D12 et D19 : retrait progressif des exceptions consigné à chaque étape (81 → 23 → 21 → 20 → 13 → 0). Le tableau final est vide, avec une phrase hors tableau, ignorée par `check-audit.sh` (lignes `|` seulement, date ISO exigée).
- D13 : bundle mesuré à chaque étape (1,17 Mo → 1,41 Mo → 567,76 ko), seuil jamais relevé ; avertissement de budget disparu.
- D14 : 81 / 57 dans `angular.json`, mesure 81,96 / 57,91, exclusions `src/app/testing/**`, `src/environments/**` et `*.spec.ts` justifiées. Échec provoqué consigné (code 1 à 99 / 99).
- D16 à D18 : ADR 0002 « accepté » le 27/11/2026, grille et sources en annexe, lot `wip` réutilisé sans PrimeNG 22.
- D20 : `@material-symbols/font-400` (Apache-2.0) déclaré dans `angular.json`, `MAT_ICON_DEFAULT_OPTIONS` en `material-symbols-outlined`, aucune URL externe dans `styles.scss` ni dans `dist/`.
- D21 : `NotificationService` (file, `showing`, `afterDismissed`), même forme que l'ancien `MessageService.add`, `politeness` selon la gravité ; vérifié par `notification.service.spec.ts` et `zoneless-integration.spec.ts`.
- D22 : variables `--hd-*` dans `styles.scss`, plus aucun `var(--p-…)` ni `::ng-deep` sur `.p-*`.
- D23 : aucun `ChangeDetectionStrategy` dans `src/`, règle OnPush active, aucune désactivation dans `eslint.config.js`.
- D24 : `eslint ~10.15.0` et `@eslint/js ~10.0.1` déclarés.
- Écarts consignés :
  - police différente du plan ;
  - `@angular/animations` retiré ;
  - `p-toast` maintenu jusqu'au C4 ;
  - `@angular-devkit/build-angular` retiré dès la Task 7 ;
  - `.vscode/launch.json` ;
  - `environment-override.ts` ;
  - fournisseurs Material au niveau des composants (bundle initial) ;
  - `--allow-dirty` et `--force`.

**Code.**

- Gardes, policies (6), intercepteurs et `httpErrorDetail` inchangés hors import Transloco.
- `provideZonelessChangeDetection()` en place, `zone.js` absent de `package.json`, d'`angular.json` et de `src/`.
- `withXhr()` conservé (migration `ng update`, consignée).
- Abonnements de composants bornés par `takeUntilDestroyed` (listes, détails, fil d'Ariane, tableau de bord) ou par `toSignal` (shell, fil d'Ariane), sauf REV-07-003.
- `ConfirmService` et `NotificationService` : `afterClosed` et `afterDismissed` se terminent d'eux-mêmes.
- Tableau de bord : correctif AN-07-05 conforme à la note (`catchError` interne, `EMPTY`, gestionnaire `error` retiré), avec un test rouge puis vert et un test d'erreurs répétées.
- Fil d'Ariane : correctif AN-07-04 (recalcul après `load`) et 6 tests à loader lent.
- Accessibilité :
  - liens du shell en `<a mat-button>` avec `ariaCurrentWhenActive="page"` ;
  - icônes `aria-hidden` ;
  - boutons-icônes à `aria-label` traduit ;
  - `aria-busy` sur les tables ;
  - `scope="col"` ;
  - focus initial et restitution du focus (`restoreFocus`) pour les dialogues ;
  - règles `templateAccessibility` d'angular-eslint actives.
- i18n : clés FR et EN identiques ; `ui.paginator.*`, `ui.confirm.*`, `ui.notifications.close` et `breadcrumb.home` présentes dans les deux langues ; clés `pageReport` retirées des deux fichiers.

**Tests.**

- 205 verts (97 en Task 2), aucun test supprimé.
- Seule modification d'un test existant : l'import de `app.component.spec.ts`. Les ajouts `withXhr()` dans 4 specs sont des migrations `ng update`, consignées.
- D2 respecté : aucun `vi.fn`, `spyOn`, `createSpyObj` ni `vi.mock`.
- Aucun `it.fails`, `.skip` ni `.only` restant.
- Tests zoneless sur vrais composants Material, sans détection manuelle.

**CI et chaîne.**

- `ci.yml` : `node-version: 24` dans les jobs `frontend`, `quality` et `audit` ; `npx ng test --watch=false --coverage` dans `frontend`, dans le même commit que Vitest (D11) ; aucun SHA d'action modifié ; commentaire YAML en anglais, comme le reste du fichier.
- `docs/CHAINE_CI_CD.md` : seuil du Dashboard et absence d'exception npm décrits.
- Dockerfile : `node:24-alpine@sha256:116b800c…` (digest d'index consigné), nginx inchangé, utilisateur non root.

**Langue.**

- Commentaires `/** */` et commentaires de code nouveaux en français (`shared/ui/*`, `app.config.ts`, `styles.scss`, specs) ; noms, messages de test et messages d'exception en anglais.
- Les commentaires anglais restants (`patient-list.component.ts:57`, `patient-detail.component.ts:89`) sont préexistants.

**Statuts.** « 🟡 réalisé, recette à faire » cohérent dans `planning/README.md:59`, `docs/realisation/README.md:124` et `PLAN_DE_TRAVAIL.md` (chantier 9, 9.1 à 9.10, 5.C.3). Aucun document ne déclare l'itération close.

**Décision de clôture.** La clôture n'est pas possible en l'état, pour deux raisons :

- les conditions propres au plan restent ouvertes (recette CT-07-001 à 008, checks `frontend`, `quality`, `audit` et `e2e` de la PR) ;
- REV-07-001 et REV-07-002 sont à traiter avant la campagne finale, car REV-07-002 fausserait la recette en configuration `development`.

L'échéance du 31/01/2027 n'est plus contraignante : il ne reste aucune exception d'audit.
