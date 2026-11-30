# Iteration 07 - Fin d'itération (taches 1 a 12) - Revue 2 (contre-revue)

**Base** : `d3dcd05` (état relu par la revue 1) ; périmètre : `git diff d3dcd05..bee3c13`, soit 6 commits, de `5de41d0` à `bee3c13`. Arbre de travail propre · **Relecteur** : sous-agent relecteur · **Verdict** : Conforme (1 point mineur, 2 remarques, non bloquants)

> Contre-revue réalisée le 30/11/2026 sur la branche `iteration/07_migration_angular`. Elle vérifie le traitement des points REV-07-001 à REV-07-010 de [la revue 1](iteration-07-fin-revue-1.md) et cherche les régressions introduites par ces corrections. REV-07-011 à 015 sont écartées par décision de l'utilisateur et ne sont pas rouvertes. Les décisions D1 à D24 de la note font foi. Le relèvement du cliquet à 86 / 73 est une décision de l'utilisateur et n'est pas discuté. Seuls les points nouveaux sont détaillés, numérotés à la suite de la revue 1 (REV-07-016 et suivants) ; aucun point de la revue 1 ne reste ouvert.

## Synthese

Les dix corrections sont faites et vérifiées sur pièces. Chaque correctif traite la cause :

- `catchError` placé **dans** le `switchMap` (listes, fil d'Ariane, paginateur) ;
- abonnement borné par `DestroyRef` ;
- loader hors intercepteurs.

Aucun ne change le comportement au-delà du constat.

**Tests rouges sans correctif.** Le relecteur a appliqué le diff inverse des 6 fichiers source corrigés dans une copie hors dépôt (dossier temporaire, `node_modules` lié par jonction), puis lancé `npx ng test --watch=false`. Résultat : **11 tests rouges** sur 236, exactement les tests ajoutés pour REV-07-001 à 004 et 009. Les messages d'échec sont ceux consignés dans la note (`iteration-07.md:675-727`) :

- `expected 1 to be 2`, six fois (listes) ;
- `Expected one matching request … /i18n/fr.json` (loader) ;
- `expected [ …(1) ] to deeply equal []` (fil d'Ariane) ;
- `expected 0 to be greater than 0` (paginateur) ;
- `expected 'Lignes par page' to be 'Rows per page'` (fuite) ;
- `expected null to be truthy` (dialogue).

Avec le correctif, les 236 tests sont verts, sans erreur non gérée dans la sortie.

**Pas de régression.**

- **REV-07-002**, le loader construit sur `HttpBackend` (`transloco-http.loader.ts:15`) :
  - **Appels d'API.** Seul le loader construit un `HttpClient` propre. `patient-api.service.ts:10`, `staff-api.service.ts:10` et `gateway-health.service.ts:27` injectent toujours le `HttpClient` racine, qui porte les trois intercepteurs (`app.config.ts:39-46`, inchangé). Ils gardent donc l'URL de base de la Gateway, le jeton Bearer et l'identifiant de corrélation. `http-interceptors.ts` et son spec ne sont pas modifiés et restent verts.
  - **Fichiers de traduction.** Ils ne reçoivent plus ni `Authorization` ni `X-Correlation-ID`, ce que vérifie le test `transloco-http.loader.spec.ts:26-51` avec les trois intercepteurs actifs.
  - **`HttpBackend`.** Il reste celui de `withXhr()`. En test, `provideHttpClientTesting` le remplace, d'où l'interception par `HttpTestingController`.
  - **Effet de bord.** Aucun autre usage de `HttpClient` n'est touché.
- **REV-07-004** :
  - **Fil d'Ariane.** `catchError(() => of(lang))` est placé dans le `switchMap` (`app-breadcrumb.component.ts:78-85`). Le signal `langTick` ne mémorise plus d'erreur et le flux suit les changements de langue suivants.
  - **Paginateur.** `catchError(() => EMPTY)` est placé dans le `switchMap` (`transloco-paginator-intl.ts:22-25`). Les libellés restent dans la langue précédente, sans émission de `changes`, et le flux reste vivant. Le choix d'`EMPTY` plutôt qu'`of(lang)` évite des clés brutes ; il est justifié dans la note (`iteration-07.md:698-702`).
  - **`takeUntilDestroyed`** est placé après le `switchMap`, donc il ferme aussi un chargement en cours.
- **REV-07-001.** Le gestionnaire d'erreur garde le même `summary`, le même `detail` et `life: 8000`. `finalize` suit `catchError`, donc `loading` repasse à `false` aussi en cas d'erreur. Les gestionnaires `error` de création sont inchangés, et les tests d'erreur existants (`Given_ListError_…`) restent verts.

**Trace.**

- La note (« Traitement de la revue 1 »), le cahier (CT-07-006 étape 5, environnement étape 5, statut, « Automatisation »), le plan (D24, historique) et `docs/realisation/README.md` sont exacts.
- Les statuts de la revue 1 sont renseignés.
- Les chiffres de la note sont identiques à ceux mesurés :
  - 236 tests ;
  - 86,72 % / 73,74 % ;
  - formulaires 92,3 % / 81,25 % et 88,52 % / 67,85 % (instructions / branches) ;
  - 567,76 ko.
- Reste un défaut de cohérence : plusieurs passages citent encore le cliquet à 81 / 57 comme seuil en vigueur (REV-07-016).

**Commits.** Les 6 commits portent le corps `Iteration 07 (review 1)` et suivent Conventional Commits en anglais. Fins de ligne préservées : `git diff --stat` et `git diff --ignore-cr-at-eol --stat` sont identiques (24 fichiers, +1307 / −96).

### Suivi des points de la revue 1

| Point | Gravite | Etat | Preuve |
| --- | --- | --- | --- |
| REV-07-001 | Majeur | Corrigé | `patient-list.component.ts:95-111` et `staff-list.component.ts:102-118` : `catchError` dans le `switchMap`, `EMPTY`, gestionnaire `error` de `subscribe` retiré. 3 tests par liste (`patient-list.component.spec.ts:227-263`, `staff-list.component.spec.ts:268-304`) : recherche, page suivante, rechargement après création. Rouges sans correctif (`expected 1 to be 2`), verts avec. AN-07-06 consignée ; CT-07-006 complété (`recette/iteration-07.md:111`). |
| REV-07-002 | Majeur | Corrigé (option a) | `transloco-http.loader.ts:15` (`new HttpClient(inject(HttpBackend))`), commentaire en français. Test rouge sans correctif (URL `http://gw.test:5160/i18n/fr.json`), vert avec. Choix (a) argumenté et constat en navigateur avant et après consignés (AN-07-07, `iteration-07.md:683-690`). Le relecteur n'a pas rejoué le navigateur. |
| REV-07-003 | Mineur | Corrigé | `transloco-paginator-intl.ts:14,24` (`DestroyRef`, `takeUntilDestroyed`). Test `zoneless-integration.spec.ts:95-112`, rouge sans correctif, vert avec. |
| REV-07-004 | Mineur | Corrigé | Voir la synthèse. Tests `app-breadcrumb.component.spec.ts:165-190` et `transloco-paginator-intl.spec.ts:100-126`, rouges sans correctif, verts avec. Le test du fil d'Ariane neutralise `config.onUnhandledError` de RxJS (restauré en `finally`) à cause du pipe `transloco` de la bibliothèque : voir REV-07-018. |
| REV-07-005 | Mineur | Corrigé | `git grep platform-browser-dynamic -- Healthy.Dashboard` vide (lock compris). `npm ci`, build, lint, tests et audit verts. |
| REV-07-006 | Mineur | Corrigé ; reste un passage périmé, voir REV-07-016 | Tableau d'avancement avec commits (`iteration-07.md:51-55`), point d'arrêt 1 daté (`:57`), « Reste à faire par l'utilisateur (clôture) » (`:750-754`), cahier `:5` et `:214`. Le tableau « Checks attendus » (`:632`) cite encore 81 / 57. |
| REV-07-007 | Mineur | Corrigé ; reste une incohérence de seuil, voir REV-07-016 | `PLAN_DE_TRAVAIL.md:270` (236 tests, 86,72 / 73,74, seuils 86 / 73) ; `docs/realisation/README.md:104,107,124` ; plan : D24 (`:77`) et historique (`:347`). D14 du plan (`:68`) et l'historique de `PLAN_DE_TRAVAIL.md:438` s'arrêtent à 81 / 57. |
| REV-07-008 | Mineur | Corrigé (consignation) | `iteration-07.md:747` (« Ecarts au plan ») et `:714-716`. |
| REV-07-009 | Mineur | Corrigé | `confirm-dialog.component.ts:10,26,57` (`CONFIRM_MESSAGE_ID`, `[id]`) ; `confirm.service.ts:36` (`ariaDescribedBy`). Test `zoneless-integration.spec.ts:165-179`, rouge sans l'option (`expected null to be truthy`). |
| REV-07-010 | Mineur | Corrigé | `patient-form.component.spec.ts` (9 tests) et `staff-form.component.spec.ts` (11 tests). Noms `Given_When_Then` ; aucun `vi.fn`, `spyOn`, `detectChanges`, `.only` ni `.skip`. Couverture mesurée identique à la note (`iteration-07.md:727`). Pas de rouge préalable (comportements existants), contrôle par mutation consigné, ce qui est conforme à la règle 5 pour des tests qui ne sont pas des correctifs. |

### Validations rejouées par le relecteur

Poste Windows, Node 24.22.1, npm 11.19.1, `Healthy.Dashboard/`, arbre `bee3c13`.

| Commande | Résultat |
| --- | --- |
| `npm ci` | OK, 454 paquets audités, 0 vulnérabilité. Avertissement `install-scripts` sur 4 paquets (REV-07-013, écartée) |
| `npx ng lint` | « All files pass linting. » |
| `npx ng test --watch=false --coverage` | **29 fichiers, 236 tests verts**, code 0. Lignes 86,72 % (588/678), branches 73,74 % (191/259), fonctions 86,15 %, instructions 87,07 %. Seuils `angular.json` : 86 / 73 |
| `npm run build -- --configuration production` | OK. Initial **567,76 ko** (136,63 ko transférés), sans avertissement |
| `npm audit --audit-level=high` | « found 0 vulnerabilities », code 0 |
| Copie hors dépôt, diff inverse des 6 fichiers source, `npx ng test --watch=false` | 11 échecs, exactement les tests ajoutés pour REV-07-001 à 004 et 009 ; code 1 |
| `git status --short` après les commandes | Vide |

Non rejoués : vérification en navigateur de REV-07-002, `docker build` (WSL), E2E et checks de la PR. Aucun point de cette revue n'en dépend.

**Bilan** : 0 bloquant, 0 majeur, 1 mineur (REV-07-016), 2 remarques (REV-07-017, REV-07-018). La clôture reste possible sous réserve de la recette CT-07-001 à 008 et de la CI de la PR.

## Points

### REV-07-016 — Seuils de couverture : plusieurs documents citent encore 81 / 57 comme seuil en vigueur

**Gravite** : Mineur
**Emplacement** :

- `docs/realisation/implementation-notes/iteration-07.md:30` (D14 : « cliquet relevé à 81 / 57 le 30/11/2026 », sans 86 / 73) ;
- `docs/realisation/implementation-notes/iteration-07.md:632` (« Checks attendus », `frontend` : « 205 verts (236 après la revue 1), seuils 81 / 57 respectés ») ;
- `docs/realisation/implementation-notes/iteration-07.md:659` (« Réserves et limites à la clôture » : « relevé à lignes 81, branches 57 ») ;
- `planning/iteration-07-migration-angular.md:68` (D14 : « Cliquet relevé à lignes 81, branches 57 le 30/11/2026 ») ;
- `docs/PLAN_DE_TRAVAIL.md:438` (historique du 30/11/2026 : « cliquet … relevé à lignes 81 % et branches 57 % »).

**Reference** : REV-07-006 et REV-07-007 (décomptes et seuils à jour, tableau « Checks attendus » servant à constater la PR) ; CLAUDE.md, « Façon de travailler » 4 ; décision de l'utilisateur du 30/11/2026 (cliquet à 86 / 73, `Healthy.Dashboard/angular.json:106-107`)

**Constat** : le seuil effectif est 86 / 73. Il est correctement cité dans `PLAN_DE_TRAVAIL.md:270`, dans `iteration-07.md:739` et `:752` et dans l'historique du plan (`:347`). Mais :

- les deux D14 (note et plan) s'arrêtent au relèvement intermédiaire ;
- l'historique de `PLAN_DE_TRAVAIL.md` contredit sa propre ligne 5.C.3 ;
- le tableau « Checks attendus », celui que l'utilisateur comparera au check `frontend` de la PR, annonce « seuils 81 / 57 ».

Le code n'est pas en cause ; la trace se contredit d'un document à l'autre.

**Correction attendue** :

- `iteration-07.md:30` et `planning/iteration-07-migration-angular.md:68` : compléter par « puis à lignes 86, branches 73 le 30/11/2026, après les tests de la revue 1 (utilisateur) ».
- `iteration-07.md:632` : « 236 verts, seuils 86 / 73 respectés ».
- `iteration-07.md:659` : « relevé à lignes 81, branches 57, puis à 86 / 73 après la revue 1 (mesure 86,72 % / 73,74 %, 236 tests) ».
- `PLAN_DE_TRAVAIL.md:438` : « relevé à lignes 81 % et branches 57 %, puis 86 % et 73 % après la revue 1 ».

**Verification** :

- `grep -n "86" planning/iteration-07-migration-angular.md` renvoie la ligne de D14 ;
- `grep -n "seuils 81 / 57 respectés" docs/realisation/implementation-notes/iteration-07.md` ne renvoie plus `:632` (la ligne `:735`, mesure prise avant le relèvement, peut rester si elle est datée) ;
- `grep -n "86" docs/PLAN_DE_TRAVAIL.md` renvoie les lignes 270 et 438.

**Decision** : A corriger — **Corrigé le 30/11/2026** (note D14, « Checks attendus », « Réserves » ; plan D14 ; historique de `PLAN_DE_TRAVAIL.md` : tous à 86 / 73)

### REV-07-017 — Note : la liste « Anomalies préexistantes ouvertes » contient des anomalies corrigées

**Gravite** : Remarque
**Emplacement** : `docs/realisation/implementation-notes/iteration-07.md:657`
**Reference** : lisibilité de la trace (REV-07-006)
**Constat** : la phrase range AN-07-05 parmi les anomalies « ouvertes » (« AN-07-05 (corrigée le 30/11/2026) »), puis précise qu'AN-07-04 à 07 sont corrigées. Seules AN-07-01 à 03 sont réellement ouvertes. La formulation est antérieure à la revue mais a été étendue par `bee3c13`.
**Correction attendue** : facultative. Reformuler : « Anomalies préexistantes ouvertes : AN-07-01, AN-07-02, AN-07-03. Corrigées : AN-07-04, AN-07-05 (30/11/2026), AN-07-06 et AN-07-07 (revue 1) ».
**Verification** : la ligne ne cite plus AN-07-05 parmi les anomalies ouvertes.
**Decision** : Ecarté si l'utilisateur le juge inutile (sans effet sur le code) — **Corrigé le 30/11/2026** (seules AN-07-01 à 03 restent listées comme ouvertes)

### REV-07-018 — Échec total d'un chargement de langue : le pipe `transloco` de la bibliothèque laisse encore une erreur RxJS non gérée

**Gravite** : Remarque
**Emplacement** :

- `Healthy.Dashboard/src/app/core/navigation/app-breadcrumb.component.spec.ts:166-168` et `:187-189` (`config.onUnhandledError` neutralisé puis restauré) ;
- `docs/realisation/implementation-notes/iteration-07.md:697` (comportement consigné, hors périmètre).

**Reference** : REV-07-004 (flux RxJS robustes à un échec de chargement)
**Constat** : le fil d'Ariane et le paginateur ne lèvent plus d'erreur. Le pipe `transloco` des gabarits, lui, s'abonne au chargement sans gestionnaire d'erreur. Quand la langue et le repli `en` échouent tous deux (`transloco-app.config.ts:14`), une `TranslationLoadError` reste remontée en erreur non gérée, visible en console. Le test du fil d'Ariane l'intercepte volontairement pour ne porter que sur `langTick`. Le comportement est sans gravité (libellés de repli, application utilisable) et il est consigné. Mais aucun test ne fige le comportement de l'application entière dans ce cas, et la neutralisation globale de `config.onUnhandledError` dans un test pourrait masquer une future régression du même spec si elle était étendue.
**Correction attendue** : aucune dans cette itération. À l'itération 08, ou lors d'une montée de `@jsverse/transloco`, vérifier si la bibliothèque gère l'erreur dans son pipe ; sinon, envisager un `missingHandler` ou un `TranslocoFallbackStrategy`. Garder la neutralisation limitée au seul test concerné (c'est le cas aujourd'hui, avec `finally`).
**Verification** : sans objet.
**Decision** : Ecarté (bibliothèque tierce, comportement consigné ; suivi recommandé)

## Points verifies sans remarque

- **Portée des correctifs.**
  - Le diff du code de production ne touche que les 8 fichiers prévus par REV-07-001 à 005 et 009 : 2 listes, loader, fil d'Ariane, paginateur, dialogue et service de confirmation, plus `package.json` et le lock.
  - Aucune route, garde, policy ni intercepteur n'est modifié, et aucune clé i18n n'est ajoutée ni retirée.
  - Le commentaire en français du loader (`transloco-http.loader.ts:6-12`) explique le contournement des intercepteurs.
- **Identifiant du message (REV-07-009).** Il est constant (`hd-confirm-message`), et le commentaire en indique la limite : un seul dialogue de confirmation à la fois. `ConfirmService` n'ouvre qu'un dialogue par confirmation, et aucun écran n'en empile deux.
- **Tests existants.** Aucun test supprimé (`--diff-filter=D` vide sur les specs). Les specs existants ne reçoivent que des ajouts : nouveaux `it`, nouveaux imports, et `ErrorHandler` collecteur avec `rethrowApplicationErrors: false` dans le `setup` du fil d'Ariane. Ce `setup` n'affaiblit pas les 6 tests AN-07-04, qui restent verts et n'attendent aucune erreur.
- **Style des nouveaux tests (D2).** Noms `Given_When_Then`, faux objets simples, vrais composants Material. Seul le spec existant du fil d'Ariane conserve `fixture.detectChanges()`, comme ses tests antérieurs.
- **Cliquet.** `angular.json:106-107` vaut 86 / 73, soit les mesures arrondies à l'entier inférieur (86,72 / 73,74), conformément à D14 ; le cliquet ne baisse pas. `docs/CHAINE_CI_CD.md:68` décrit la règle sans chiffre, donc rien à mettre à jour.
- **Dépendances.** `platform-browser-dynamic` est retiré de `package.json` et du lock (19 lignes). `package.json`, le lock et `angular.json` restent en `w/crlf`, comme avant.
- **Statuts.** `PLAN_DE_TRAVAIL.md` (5.C.3), `docs/realisation/README.md:124` et la note indiquent « réalisé, recette à faire » ; aucun document ne déclare l'itération close. Les décisions de la revue 1 (REV-07-001 à 015) sont renseignées avec leur date.
- **Revue 1.** Le document est commité dans `bee3c13` sans modification du constat : seules les lignes « Decision » sont complétées.
