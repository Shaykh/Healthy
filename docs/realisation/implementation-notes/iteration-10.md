# Iteration 10 - Notes de realisation

Socle front et mobile : workspace Angular `Healthy.Web` (back-office repris du Dashboard, web patient et portail pro en squelettes), solution MAUI `Healthy.Mobile` (Patient, Pro), charte Vitalité, clients d'API générés depuis `openapi.yaml`, CI qui construit, teste et contrôle chacune des applications. Plan : [planning/iteration-10-socle-front-et-mobile.md](../../../planning/iteration-10-socle-front-et-mobile.md) ; cahier de recette : [recette/iteration-10.md](../recette/iteration-10.md).

## Portée

Livrer le socle des cinq applications clientes, sans fonctionnalité métier nouvelle (voir « Périmètre » du plan). Exclus : authentification des applications nouvelles (itération 11), sélecteur d'établissement (itération 11), tout écran métier (itérations 12 et suivantes), stockage local et synchronisation, images Docker de `patient-web` et `pro-portal` (itération 13), signature et stores (itération 20), statuts 415, 429 et 503 sans corps (limite de l'itération 09, back-end).

## Decisions initiales

**Référence de base** : branche `iteration/10_socle_front_mobile`, **déjà créée** avant l'implémentation à partir de `develop` (`bf3785b`, fusion de la PR #52, itération 09 close) ; le plan de l'itération y est commité en `f228580` (`docs(planning): plan iteration 10 (web workspace and mobile foundation)`). **La référence de base du diff à relire est `f228580`** (`git diff f228580`). Arbre de travail propre au départ.

Décisions du plan (voir « Choix de cadrage » du plan, reprises telles quelles) :

| ID | Décision (résumé) | Statut |
| --- | --- | --- |
| D1 | Dashboard déplacé par `git mv` en `Healthy.Web/projects/backoffice`, un seul `package.json`, `angular.json` multi-projets, déplacement sans changement de comportement ni d'apparence | Plan ; **livré (Task 4)** |
| D2 | Bibliothèques `projects/shared` consommées depuis les sources par alias `@healthy/shared/*`, règle ESLint `no-restricted-imports` | Plan ; **livré (Task 5)** |
| D3 | `hy.theme($density)` : `-1` et `compact` pour `backoffice` et `pro-portal`, `0` pour `patient-web` ; `--hd-*` remplacées par `--hy-*` ; icônes `material-symbols-rounded` ; mode sombre selon `prefers-color-scheme` | Plan ; **livré (Task 6)** |
| D4 | Aucune couleur en dur dans `Healthy.Web/projects` (`.github/scripts/check-hardcoded-colors.sh`) | Plan ; **livré (Task 6)** ; contrôle étendu à `.ts`, `.html`, couleurs nommées et `Healthy.Mobile/src` (REV-10-003) |
| D5 | Client Angular `ng-openapi-gen`, code généré versionné et contrôlé en CI (repli `@hey-api/openapi-ts`) | Plan ; code généré versionné (décision de l'utilisateur du 04/12/2026) ; **livré (Task 7)** |
| D6 | Client .NET Kiota, code généré versionné et contrôlé en CI (repli NSwag), `ApiProblem` | Plan ; code généré versionné (décision de l'utilisateur du 04/12/2026) ; **livré (Task 9)** |
| D7 | `Healthy.Mobile/Healthy.Mobile.slnx` hors de `healthy.slnx` (Core, UI, Patient, Pro, tests), Android API 26 minimum | Plan ; **livré (Task 9)** |
| D8 | Ressources de la charte liées par une cible MSBuild depuis `Healthy.DesignSystem` ; police Material Symbols Rounded ajoutée à `fonts/maui/` | Plan ; **police livrée (Task 3)** |
| D9 | Clés `errors.gateway.upstream_unavailable` et `errors.gateway.upstream_timeout` (`fr`, `en`) ; `.resx` côté mobile | Plan ; **livré (Tasks 5 et 9)** ; catalogue mobile synchronisé par test (REV-10-005) |
| D10 | `ActiveEstablishmentService` et `establishmentInterceptor` dans `shared/establishment`, branchés dans `pro-portal` seulement | Plan ; **livré (Tasks 5 et 8)** |
| D11 | Jobs CI : `frontend` devient `web`, `quality` et `audit` sur `Healthy.Web`, nouveaux `design-system`, `mobile` ; taille de l'APK en avertissement (budget 40 Mo, bloquant à l'itération 19) | Plan ; avertissement non bloquant (décision de l'utilisateur du 04/12/2026) ; **`web` et `design-system` livrés (Tasks 3 et 4), `mobile` livré (Task 10)** |
| D12 | Job `mobile-ios` sur une image macOS nommée (`macos-26`, REV-10-006 ; `macos-latest` à l'origine), build non signé, `workflow_dispatch` et `schedule` hebdomadaire, non obligatoire sur les PR | Plan ; **livré (Task 10)** ; validé par l'utilisateur le 04/12/2026 |
| D13 | Seul le back-office a une image (`Healthy.Web/projects/backoffice/Dockerfile`, contexte racine) ; composant `images.yml`, service compose et image renommés `backoffice` ; ports de développement 4200, 4201, 4202 | Plan ; **livré (Task 4)** |
| D14 | Cliquet de couverture : `backoffice` garde 86 % et 73 % ; `shared`, `patient-web`, `pro-portal` et `Mobile.Core` reçoivent leur seuil à la création | Plan ; **livré (Tasks 8 et 10)** ; seuils relevés par la revue de fin d'itération (REV-10-002) |

**Décisions de l'utilisateur du 04/12/2026** (déjà dans le plan, reportées ici) : job iOS manuel et hebdomadaire (D12) ; code généré versionné (D5, D6) ; taille de l'APK en avertissement (D11) ; prérequis MAUI (charge de travail, SDK Android, JDK) installés par l'utilisateur, appareil Android d'entrée de gamme fourni par l'utilisateur.

## Prérequis du poste

| Prérequis | Pour | Constat au 04/12/2026 |
| --- | --- | --- |
| Node.js 24 et npm | Web, `Healthy.DesignSystem` | Présent |
| Docker sous WSL, copie `~/hs-it` du dépôt | Pile complète, `Healthy.E2E` | Présent (voir « Validations du point d'arrêt 1 ») |
| Charge de travail `maui-android` (`dotnet workload install maui-android`), SDK Android, JDK, émulateur ou appareil | Tâches 9 à 11 (mobile) | **Présents au point d'arrêt 4** : `maui-android` 10.0.110 (ensemble 10.0.404, SDK 10.0.400), `ANDROID_HOME`, JDK 21, AVD `Medium_Phone_API_37.0` ; procédure dans le `README` de `Healthy.Mobile` |
| Appareil Android d'entrée de gamme réel | CT-10-010 et CT-10-011 | Fourni par l'utilisateur |

## Validations attendues

| Quand | Validation |
| --- | --- |
| Task 1 | Note créée, section du `docs/realisation/README.md`, référence de base consignée |
| Task 2 | Cahier de recette CT-10-001 à 012 rédigé |
| Task 3 | `cd Healthy.DesignSystem && npm ci && npm run check && git diff --exit-code -- dist` ; essai par mutation CT-10-004 |
| Task 4 | `cd Healthy.Web && npm ci && npx ng build backoffice && npx ng test backoffice --watch=false --coverage && npx ng lint` (280 tests, avant et après identiques) ; pile complète sous WSL, image du back-office, `Healthy.E2E` |
| Tasks 5 et 6 | Tests et lint des projets, `check-hardcoded-colors.sh`, captures avant et après (CT-10-002) |
| Tasks 7 et 8 | `npm run generate:api` sans écart, tests, build et lint des trois applications |
| Tasks 9 et 10 | Tests de Core et d'architecture, build Release des deux APK, `dotnet format`, `git grep` des actions non épinglées |
| Task 11 | Campagne de recette, CI de la PR verte (`backend`, `integration`, `web`, `design-system`, `mobile`, `quality`, `audit`, `e2e`, `semgrep`, `gitleaks`) |

## Avancement des taches

| Tâche | Statut |
| --- | --- |
| Task 1 : trace de réalisation | Steps 1 et 2 faits (voir « Avancement Task 1 ») |
| Task 2 : cahier de recette | Step 1 fait : CT-10-001 à 012 rédigés dans [recette/iteration-10.md](../recette/iteration-10.md) |
| Task 3 : charte en CI et police MAUI | Steps 1 à 3 faits (voir « Avancement Task 3 ») |
| Task 4 : workspace `Healthy.Web` | Steps 1 à 4 faits (voir « Avancement Task 4 ») ; **point d'arrêt 1 soumis à l'utilisateur** |
| Task 5 : bibliothèques partagées | Steps 1 à 3 faits (voir « Avancement Task 5 ») |
| Task 6 : charte Vitalité du back-office | Steps 1 à 4 faits (voir « Avancement Task 6 ») ; **point d'arrêt 2 soumis à l'utilisateur** (revue visuelle) |
| Task 7 : client Angular généré | Steps 1 à 4 faits (voir « Avancement Task 7 ») |
| Task 8 : squelettes `patient-web` et `pro-portal` | Steps 1 à 3 faits (voir « Avancement Task 8 ») ; **point d'arrêt 3 soumis à l'utilisateur** |
| Task 9 : solution `Healthy.Mobile` | Steps 1 à 4 faits (voir « Avancement Task 9 ») |
| Task 10 : CI mobile | Steps 1 à 4 faits (voir « Avancement Task 10 ») |
| Task 11 : documentation et campagne | Steps 1 à 3 faits, **Step 4 (CI de la PR verte) non coché** ; **point d'arrêt 4 soumis à l'utilisateur** |

## Avancement Task 1 : trace de réalisation de l'itération 10

### Step 1 : branche

La branche `iteration/10_socle_front_mobile` existait déjà (créée par l'orchestrateur depuis `develop` à `bf3785b`, plan commité en `f228580`) : aucune branche créée par l'implémenteur (écart au libellé du Step 1, voulu). `git rev-parse HEAD` au départ : `f228580`, arbre propre ; c'est la **référence de base du diff**.

### Step 2 : note et README

Note créée (ce document : décisions D1 à D14, décisions de l'utilisateur, prérequis du poste dont la charge de travail MAUI, validations attendues). `docs/realisation/README.md` : section « Iteration 10 - Socle front et mobile » ajoutée (contrats, décisions, liens) ; ligne 09 du tableau de statut **corrigée** (close le 04/12/2026 : CI de la PR verte, recette acceptée, PR #52 fusionnée dans `develop`, `bf3785b`) ; ligne 10 ajoutée (en cours).

## Avancement Task 2 : cahier de recette

`docs/realisation/recette/iteration-10.md` : CT-10-001 à CT-10-012 (exigence, tâche qui livre le cas, type, test ou procédure, statut), prérequis de l'environnement de recette (web, pile sous WSL, mobile, navigateur), pas-à-pas des cas manuels (CT-10-001, 002, 005, 006, 010, 011) et des essais par mutation (CT-10-003, 004, 008), matrice des critères d'acceptation. Les statuts sont « À jouer » hormis ceux qui ont déjà un constat (CT-10-004, volet automatique de CT-10-001).

## Avancement Task 3 : charte en CI et polices MAUI

### Livré par fichier

| Fichier | Changement |
| --- | --- |
| `.github/workflows/ci.yml` | Nouveau job `design-system` (Ubuntu, `contents: read`, `persist-credentials: false`, Node 24, cache npm sur `Healthy.DesignSystem/package-lock.json`) : `npm ci`, `npm run check`, `git diff --exit-code -- dist` (depuis `Healthy.DesignSystem`). Actions `actions/checkout` et `actions/setup-node` épinglées aux **mêmes SHA** que les autres jobs |
| `Healthy.DesignSystem/fonts/maui/MaterialSymbolsRounded.ttf` | Instance statique de Material Symbols Rounded (TTF, `FILL` 0, `wght` 400, `GRAD` 0, `opsz` 24), tirée de la police variable officielle (voir « Correction : instance statique ») |
| `Healthy.DesignSystem/scripts/material-symbols-instance.py`, `scripts/requirements.txt` | Script reproductible de génération de l'instance (fonttools épinglé) |
| `Healthy.DesignSystem/fonts/maui/LICENSE-MaterialSymbols.txt` | Licence Apache-2.0 (copie du `LICENSE` du dépôt source au même commit) |
| `Healthy.DesignSystem/README.md` | Point 4 de l'intégration MAUI tranché (police fournie, enregistrement) ; contrôle CI nommé ; mention du back-office |
| `docs/adr/0003-charte-graphique-et-jetons-de-design.md` | « Suite » point 2 marqué fait ; mention du back-office |

### Source de la police

- **Dépôt** : `google/material-design-icons` (GitHub), licence **Apache-2.0**, dossier `variablefont/`.
- **Commit** : `10ecc14790612ca8fd164e3f4ffe9c16fc50d5b7` (tête de `master` au 04/12/2026, commit du 23/10/2026).
- **URL exacte** : `https://raw.githubusercontent.com/google/material-design-icons/10ecc14790612ca8fd164e3f4ffe9c16fc50d5b7/variablefont/MaterialSymbolsRounded[FILL,GRAD,opsz,wght].ttf` (les crochets sont encodés `%5B` et `%5D` dans la requête). Licence : `.../10ecc14790612ca8fd164e3f4ffe9c16fc50d5b7/LICENSE`.
- **Fichier versionné sous un nom sans crochets ni virgules** : `MaterialSymbolsRounded.ttf` (nom attendu par le plan et utilisable par MSBuild et l'enregistrement MAUI).
- **Taille** : 15 235 612 octets. **SHA-256** : `7e74e36533ccee12c2b81e75bfcf3ccf123d3bb7e7e46d65d94445f23db0c97c`. Le hachage Git du blob (`git hash-object`, `ff99804f914a1db645bcf066dafa9449d9196f8d`) est identique au `sha` renvoyé par l'API GitHub pour ce fichier : l'intégrité du téléchargement est donc confirmée.
- Téléchargement fait dans un dossier de travail temporaire neuf, hors du dépôt, puis copié.

### Écarts et points d'attention

1. **(Corrigé : voir « Correction : instance statique » ci-dessous ; la police versionnée pèse désormais 1,8 Mo.)** **Poids de la police (risque pour le budget de 40 Mo, CT-10-011)** : le TTF variable complet pèse 15,2 Mo (le fichier `woff2` du même dépôt pèse 5,4 Mo, mais MAUI attend du TTF ou OTF). Lié tel quel dans une application MAUI (Task 9), il alourdira l'APK de plusieurs Mo (compressé) et est un facteur à surveiller dans la mesure de référence ; leviers prévus au plan : sous-ensemble des glyphes utilisés (hors périmètre de cette tâche, décision d'architecture à prendre à la Task 9 ou à l'itération 19), repli sur des icônes SVG (risque « Polices variables » du plan). Il alourdit aussi le dépôt de 15 Mo (fichier binaire non compressible par delta).
2. **`.gitleaks.toml` et `semgrep`** (Step 2 : « vérifier qu'ils ne signalent pas la police ») : non exécutés localement (outils absents du poste, aucune installation globale autorisée) ; fichier binaire (TTF) : `gitleaks` ne scanne pas le contenu binaire, `semgrep` ne l'analyse pas (pas de langage). **À constater sur les jobs `gitleaks` et `semgrep` de la PR.**

### Step 3 : validations

`cd Healthy.DesignSystem && npm ci && npm run check && git diff --exit-code -- dist` : `dist/ généré ; contrastes : 58/58 conformes.`, `git diff --exit-code -- dist` code 0.

**Essai par mutation (CT-10-004).** Mutation : dans `tokens/primitives/color.json` ligne 14, `#F2F9F4` devient `#F2F9F5` (sans régénération manuelle de `dist/`).
- `npm run check` (régénère `dist/`, contrastes conformes) : code 0 ;
- `git diff --exit-code -- dist` : **code 1** (4 fichiers de `dist/` diffèrent : `css/healthy-tokens.css`, `json/tokens.light.json`, `maui/HealthyColors.xaml`, `scss/_tokens.scss`) : c'est ce qui fait échouer le job `design-system` ;
- mutation **retirée** (restauration de `color.json`), `npm run check` puis `git diff --exit-code -- tokens dist` : code 0. `dist/` restauré dans son état d'origine (`git checkout -- Healthy.DesignSystem/dist` : seules les fins de ligne différaient). `git status` ne montre plus de modification de `tokens/` ni de `dist/`.

## Avancement Task 4 : workspace `Healthy.Web` et déplacement du Dashboard

### Step 1 : déplacement

Déplacement par `git mv` **fichier par fichier des seuls fichiers suivis** (117 fichiers), pour ne déplacer ni `node_modules`, ni `dist`, ni `coverage`, ni `.angular`, ni `.vscode` local (résidus ignorés de l'ancien dossier supprimés avec lui, tous régénérables) :

| Source | Destination |
| --- | --- |
| `Healthy.Dashboard/{package.json, package-lock.json, angular.json, eslint.config.js, tsconfig.json, .gitignore, .editorconfig, README.md}` | `Healthy.Web/` |
| `Healthy.Dashboard/.vscode/{extensions,launch,tasks}.json` | `Healthy.Web/.vscode/` |
| `Healthy.Dashboard/{tsconfig.app.json, tsconfig.spec.json}` | `Healthy.Web/projects/backoffice/` |
| `Healthy.Dashboard/{Dockerfile, env.example, docker/, src/, public/}` | `Healthy.Web/projects/backoffice/` |

Contrôle : `git diff HEAD -M --summary` : tous les fichiers de `src/`, `public/i18n`, `docker/` en **renommage à 100 %** ; aucun fichier de `src/` modifié. Les fichiers modifiés par le déplacement : `angular.json` (76 %), `package.json` (82 %), `package-lock.json` (99 %), `README.md` (55 %), `Dockerfile` (65 %), `tsconfig.app.json` et `tsconfig.spec.json` (94 %), `public/env.js` (commentaire : chemin du script).

`angular.json` : projet `healthy-dashboard` renommé `backoffice` (`root: projects/backoffice`, `sourceRoot: projects/backoffice/src`, sortie `dist/backoffice`, tous les chemins préfixés ; `newProjectRoot: projects` déjà présent) ; **seuils de couverture inchangés** (86 % lignes, 73 % branches). `package.json` et `package-lock.json` : nom `healthy-dashboard` devenu `healthy-web`.

### Step 2 : références

Fichiers adaptés : `Healthy.Web/projects/backoffice/Dockerfile` (contexte : racine du dépôt ; `COPY Healthy.Web/package*.json`, `COPY Healthy.Web/`, `npx ng build backoffice`, sortie `dist/backoffice/browser`, titre d'image `healthy-backoffice`), `docker-compose.full.yml` (service `backoffice`, Dockerfile du nouveau chemin ; **port publié inchangé `4300:8080`**), `docker-compose.yml` (commentaire), `.github/workflows/ci.yml` (job `frontend` renommé `web` : `working-directory: Healthy.Web`, `ng build backoffice`, `ng test backoffice --watch=false --coverage` ; `quality` et `audit` : `Healthy.Web`, `cache-dependency-path: Healthy.Web/package-lock.json`), `.github/workflows/images.yml` (composant `backoffice`, deux occurrences de matrice), `.github/dependabot.yml` (npm : `/Healthy.Web` ; docker : `/Healthy.Web/projects/backoffice`), `.editorconfig`, `.dockerignore` (commentaire), `.claude/agents/implementeur.md` (commande frontend), `README.md`, `docs/CHAINE_CI_CD.md` (jobs `web` et `design-system`, composant `backoffice`, seuils), `docs/FRONTEND_ARCHITECTURE.md`, `docs/SECURITE.md`, `docs/cadrage/HEALTHY-Guide-Conception-Technique.md` (une phrase de l'arborescence), `Healthy.DesignSystem/README.md`, ADR 0003, `docs/realisation/recette/iteration-09-tests-automatises.sh` (le script rejoue un test du Dashboard : chemin et commande passés à `Healthy.Web` et `ng test backoffice --include projects/backoffice/src/...`, essayé : 25 tests verts).

**Contrôle `git grep -n "Healthy.Dashboard"`** : ne renvoie plus que l'historique : `CHANGELOG.md`, `docs/PLAN_DE_TRAVAIL.md`, `docs/realisation/**` (notes, revues, recettes des itérations 03 à 09, README de la réalisation), `planning/**` (itérations 01 à 10). **Aucune autre occurrence conservée.** Le mot « Dashboard » seul est conservé dans les textes qui désignent le composant de l'accueil (`AdminDashboardComponent`, clés `dashboard.*`), les variables d'environnement `DASHBOARD_*` (voir écarts) et l'historique.

### Écarts au plan (Task 4)

1. **`tsconfig.app.json` et `tsconfig.spec.json` restent dans `projects/backoffice/`** (étendant `../../tsconfig.json`) au lieu d'être « remontés » à la racine avec les autres `tsconfig` : seul `tsconfig.json` (options communes) est remonté. Un `tsconfig.app.json` unique à la racine ne pourrait pas servir trois applications (une par projet, comme le fait `ng generate application`).
2. **Scripts de `package.json`** : `start`, `build`, `watch` et `test` visent explicitement `backoffice` (`ng serve backoffice`, etc.) ; sans nom de projet, `ng` ne sait pas quel projet choisir dans un workspace multi-projets, et cela conserve le comportement des scripts d'avant. Les deux autres applications ajouteront leurs scripts à la Task 8.
3. **Port du back-office** : le plan cite `http://localhost:4300`/`4200` ; le compose « full » publie le back-office sur **4300** (inchangé, c'est l'état d'avant), le serveur de développement `ng serve` sur 4200. Les ports 4201 et 4202 (D13) arrivent avec les deux autres applications (Task 8).
4. **Variables d'environnement `DASHBOARD_*`** du conteneur (`DASHBOARD_GATEWAY_URL`, `DASHBOARD_KEYCLOAK_*`) et `docker/40-env.sh` **conservés tels quels** : D13 ne renomme que le composant, le service et l'image ; renommer les variables est un changement de configuration d'exécution hors lot (aucun changement de comportement). À décider avec le runbook (`docs/RUNBOOKS.md`, qui les cite).
5. **Étape `ng lint backoffice`** du plan : `npx ng lint` lancé sans nom de projet (un seul projet dans le workspace à ce stade), conformément à la commande de validation de la consigne.
6. **README du workspace** : le README du Dashboard devient le `README.md` de `Healthy.Web`, précédé d'une présentation du workspace et avec les chemins adaptés ; sa partie « Back-office » conserve le contenu d'origine. Le plan demande de le déplacer et de l'adapter, sans autre précision.
7. **Changement des checks obligatoires de `develop` (à faire par l'utilisateur)** : le job `frontend` est renommé **`web`**, et le job **`design-system`** est nouveau. Dans la protection de branche de `develop` (et `main`), remplacer le check `frontend` par `web` et ajouter `design-system`, sinon la fusion reste bloquée sur un check absent. `docs/CHAINE_CI_CD.md` est à jour.
8. **Image `dashboard` publiée sur GHCR** : le composant devient `backoffice` ; aucune image n'était déployée (plan, D13), l'ancien paquet `healthy-dashboard` éventuel reste à supprimer par l'utilisateur s'il existe.

### Step 3 : aucun changement de comportement ni d'apparence

Aucune ligne de `src/` modifiée (renommages à 100 %), `styles.scss` inchangé (le thème Vitalité est la Task 6). Preuve : mêmes 280 tests et même couverture avant et après (ci-dessous).

### Step 4 : validations

**Avant le déplacement** (`Healthy.Dashboard`, `npx ng test --watch=false --coverage`) : 30 fichiers, **280 tests verts** ; couverture : lignes 87,84 % (643/732), branches 79,62 % (254/319), instructions 88,15 %, fonctions 86,89 %.

**Après le déplacement** (`cd Healthy.Web && npm ci && npx ng build backoffice && npx ng test backoffice --watch=false --coverage && npx ng lint`) :

| Commande | Résultat |
| --- | --- |
| `npm ci` | Installation propre, `package-lock.json` inchangé |
| `npx ng build backoffice` | Build de production réussi, sortie `dist/backoffice`, aucun avertissement de budget |
| `npx ng test backoffice --watch=false --coverage` | 30 fichiers, **280 tests verts (identique)** ; lignes 87,84 %, branches 79,62 % (identique), seuils de 86 % et 73 % tenus |
| `npx ng lint` | `All files pass linting` |

**Pile complète sous WSL** (Docker n'existe que sous WSL ; conteneurs de l'utilisateur non touchés : `healthy-postgres`, `healthy-rabbitmq`, `healthy-keycloak` n'existaient pas au départ, `redis-extranet` et deux SQL Server sont restés `Up`) :

1. Copie : `rsync -a --delete --exclude bin --exclude obj --exclude node_modules --exclude dist --exclude coverage /mnt/c/Cheick/healthy/ ~/hs-it/` ; aucun script `.sh` en CRLF dans la copie.
2. `REDIS_PORT=6390 docker compose -f docker-compose.yml -f docker-compose.full.yml up -d --build` (port Redis déplacé : `6379` est pris par `redis-extranet`, conteneur de l'utilisateur) : **l'image `hs-it-backoffice` se construit** (75 Mo, `ng build backoffice` dans l'image), `migrations` terminé (code 0), les 7 API et la Gateway `healthy`.
3. `GET http://localhost:5160/health` : **200**. Back-office : `GET http://localhost:4300/` **200** (page `Seneya Admin`), `/health/live` **200**, `/env.js` **200** régénéré par `40-env.sh` (`gatewayUrl: http://localhost:5160`, Keycloak activé, realm `healthy`) ; conteneur `healthy` (HEALTHCHECK).
4. `dotnet test Healthy.E2E/Healthy.E2E.slnx` : **23 tests verts** (non-régression).
5. `docker compose ... down -v` **depuis `~/hs-it`** : conteneurs et volume `hs-it_healthy_postgres_data` supprimés ; les conteneurs en cours de l'utilisateur sont inchangés.

**Non joué par l'implémenteur** : parcours dans un navigateur et connexion Keycloak réelle (aucun navigateur disponible) : reste le volet manuel de **CT-10-001**, à jouer par l'utilisateur sur `http://localhost:4300` (pas-à-pas du cahier de recette).

Aucune solution .NET n'a été modifiée par ce lot : pas de `dotnet test` ni `dotnet format` des solutions back-end (la seule exécution .NET est `Healthy.E2E` ci-dessus, en non-régression).

### Correction : instance statique (décision de l'utilisateur du 04/12/2026)

La police variable complète (15 235 612 octets) alourdissait l'historique git et chaque APK ; elle est remplacée par une **instance statique** aux réglages par défaut de la charte (`FILL` 0, `wght` 400, `GRAD` 0, `opsz` 24). La police variable n'est plus dans le dépôt.

- **Source** : la police variable décrite ci-dessus (même commit, même URL), SHA-256 `7e74e365…c97c`, vérifié par le script avant toute production (échec si la somme diffère). Le fichier utilisé était la copie déjà téléchargée du dépôt de travail, dont la somme a été recalculée et copiée dans le dossier neuf `scratchpad\font-src\`.
- **Outil** : `Healthy.DesignSystem/scripts/material-symbols-instance.py` (`fontTools.varLib.instancer.instantiateVariableFont`, `updateFontNames=True`) ; **fonttools 4.69.1** (licence MIT, épinglé dans `scripts/requirements.txt`), installé dans un environnement virtuel du scratchpad (rien d'installé globalement).
- **Commande** : `python -I scripts/material-symbols-instance.py <source-variable.ttf> <sortie.ttf>`, puis copie vers `fonts/maui/MaterialSymbolsRounded.ttf` (même nom de fichier).
- **Taille** : 15 235 612 octets avant, **1 784 392 octets** après (1,8 Mo, environ 8,5 fois moins).
- **SHA-256 de l'instance** : `b470a4f959be37597adbb1eab204c28c75d25a3b0fd11f2643d76b8a21ee6c0a`.
- **Contrôles** : table `fvar` présente dans la source, **absente** de l'instance (police non variable) ; **6 653 glyphes** dans les deux fichiers ; **4 304 ligatures** `GSUB` dans les deux ; les 14 icônes utilisées par le back-office (`add`, `arrow_back`, `badge`, `check`, `dashboard`, `delete`, `edit`, `group`, `home`, `login`, `logout`, `refresh`, `search`, `visibility`) sont des ligatures présentes dans la source et dans l'instance ; nom de famille « Material Symbols Rounded » conservé.
- **Écart** : le rendu réel sur appareil reste à constater (CT-10-010, CT-10-011). `.gitleaks.toml` n'a pas besoin d'évolution pour le script `.py` (aucune règle d'exclusion de chemin ne le concerne ; il ne contient pas de secret).

### Points à confirmer au point d'arrêt 1

1. Changement des checks obligatoires de `develop` : `frontend` remplacé par `web`, ajout de `design-system` (écart 7).
2. Variables `DASHBOARD_*` conservées (écart 4) : à renommer ou non, avec le runbook, dans une itération ultérieure.
3. Poids de la police Material Symbols Rounded : traité par la décision de l'utilisateur du 04/12/2026 (instance statique de 1,8 Mo, voir « Correction : instance statique »).
4. Constat CI de `gitleaks` et `semgrep` sur la police (écart 2 de la Task 3), des jobs `web` et `design-system` sur la PR.
5. `planning/README.md` : statut de l'itération 10 non mis à jour par ce lot (prévu à la Task 11).

## Avancement Task 5 : bibliothèques partagées (D2, D9, D10)

**Référence de départ du lot** : HEAD `79ea163` (point d'arrêt 1 commité : workspace `Healthy.Web`, back-office dans `projects/backoffice`, 280 tests, couverture lignes 87,84 %, branches 79,62 %, seuils 86 et 73), arbre propre.

**Précisions de l'orchestrateur appliquées (précisions de D2 et D9)** :

1. *Traductions partagées (D9)* : les clés communes à toutes les applications sont **déplacées** des fichiers du back-office vers `Healthy.Web/projects/shared/i18n/assets/{fr,en}.json` : tout le sous-arbre `errors.*` (`common`, `auth`, `establishment`, et les nouvelles `errors.gateway.upstream_unavailable` et `errors.gateway.upstream_timeout` ; `errors.idempotency.*` n'existe pas), les libellés de `shared/ui` (`ui.*` : confirmation, notifications, paginateur) et le groupe `httpError.*` (messages par statut de `httpErrorDetail`, qui est dans `shared/http` ; ajout à la liste de l'orchestrateur, écart 1). Chaque application publie ces fichiers sous `i18n/shared/` par une entrée `assets` d'`angular.json` (`input: projects/shared/i18n/assets`, `output: i18n/shared`) ; la cible `test` hérite des `assets` de `build:testing`. Le chargeur Transloco de `shared/i18n` charge `i18n/shared/<lang>.json` puis `i18n/<lang>.json` et les **fusionne en profondeur, les clés de l'application l'emportant** (`mergeTranslations`) ; l'échec d'un des deux fichiers est absorbé (traductions vides) comme avant. Textes ajoutés : fr « Un service est momentanément indisponible. Réessayez dans quelques instants. » et « Le service a mis trop de temps à répondre. Réessayez plus tard. » ; en « A service is temporarily unavailable. Try again in a few moments. » et « The service took too long to respond. Try again later. ». Clé ajoutée au back-office : `shell.logoAlt` (Task 6).
   **Contrôle « aucune clé perdue »** (script jetable, clés feuilles en notation pointée, union du fichier du back-office et du fichier partagé après déplacement, comparée à l'ensemble d'avant) : fr 215 clés avant, 217 après (les 215 d'origine + les 2 `errors.gateway.*`), **0 clé perdue** ; en 215 avant, 217 après, **0 clé perdue**. L'aller-retour du formatage JSON (indentation, CRLF) a été vérifié identique avant d'écrire.
2. *Authentification paramétrée (D2)* : jeton `AUTH_CONFIG` (`enabled`, `url`, `realm`, `clientId`) dans `shared/auth` ; le back-office le fournit depuis `environment.keycloak` (alimenté par `env.js`) par `provideBackofficeAuth()` (`core/auth/auth-providers.ts`), sans changement de comportement (l'objet `environment` est fourni tel quel, relu à chaque appel). `authGuard` est dans `shared/auth` (aucun rôle du back-office). Politiques, rôles, `policyGuard` et `access-denied` restent dans `backoffice`. Pour que `AuthService` (partagé) garde `satisfiesPolicy(policy)` sans connaître les politiques, un second jeton **`AUTH_POLICY_ROLES`** (optionnel) porte l'association politique vers rôles, fourni par le back-office (`POLICY_REQUIRED_ROLES`) ; sans lui toute politique est refusée quand Keycloak est actif (écart 2). `gatewayBaseUrlInterceptor` lit de même un jeton **`GATEWAY_CONFIG`** (`gatewayUrl`), fourni par le back-office depuis `environment` (écart 3).
3. *Alias* : `@healthy/shared/http`, `/i18n`, `/auth`, `/ui`, `/establishment` dans `Healthy.Web/tsconfig.json` (`paths`, vers `projects/shared/<nom>/index.ts`) ; `/api` non créé (Task 7). Projet `shared` dans `angular.json` (type `library`, cibles `test` Vitest et `lint`, aucune cible `build` ni ng-packagr).
4. *Règle ESLint (D2)* : `no-restricted-imports` dans `eslint.config.js` (blocs `files` par projet : `projects/shared/**` ne peut importer `backoffice`, `patient-web`, `pro-portal` ; chaque application ne peut importer les deux autres). Voir la mutation ci-dessous.

### Livré par fichier

| Élément | Changement |
| --- | --- |
| `projects/shared/http/` | `correlation-id.service`, `http-error.util`, `http-interceptors` (déplacés par `git mv` avec leurs tests), nouveau `gateway-config.ts` (`GATEWAY_CONFIG`, `GatewayConfig`, `ABSOLUTE_HTTP_URL`), `index.ts` |
| `projects/shared/i18n/` | `transloco-app.config`, `transloco-http.loader` (fusion partagé et application), `transloco-testing` (déplacé depuis `backoffice/src/app/testing`), nouveaux `merge-translations.ts`, `assets/{fr,en}.json`, `index.ts` ; tests déplacés et adaptés |
| `projects/shared/auth/` | `auth.service`, `auth.guard` (avec leurs tests, déplacés), nouveau `auth.config.ts` (`AUTH_CONFIG`, `AuthConfig`, `AUTH_POLICY_ROLES`), `index.ts` |
| `projects/shared/ui/` | les 14 fichiers de `backoffice/src/app/shared/ui/` (déplacés), `index.ts` |
| `projects/shared/establishment/` | nouveaux `ActiveEstablishmentService` (signal, `sessionStorage`, clé `healthy.activeEstablishment`) et `establishmentInterceptor` (`X-Establishment-Id`), tests, `index.ts` (D10 ; branchement dans `pro-portal` à la Task 8) |
| `projects/shared/tsconfig.spec.json`, `angular.json`, `tsconfig.json`, `eslint.config.js` | projet `shared`, alias, règle d'import |
| `projects/backoffice/src/app/` | imports réécrits vers les alias (23 fichiers), `core/auth/auth-providers.ts` (nouveau), `app.config.ts` (fournit `GATEWAY_CONFIG` et l'authentification) ; `core/http`, `core/i18n`, `shared/ui` et `testing/transloco-testing.ts` vidés par déplacement |

### Écarts et choix (Task 5)

1. **`httpError.*` déplacé avec `errors.*`** (au-delà de la liste de l'orchestrateur) : `httpErrorDetail` est partagé et lit ces clés ; les laisser dans le back-office aurait cassé les messages par statut des autres applications.
2. **`AUTH_POLICY_ROLES`** (jeton optionnel) : nécessaire pour déplacer `AuthService` sans déplacer les politiques ; `satisfiesPolicy` prend un `string`. Le test de l'association réelle reste dans `policy.guard.spec.ts` (`POLICY_CASES`) ; `auth.service.spec.ts` utilise des politiques de test.
3. **`GATEWAY_CONFIG`** : jeton ajouté pour paramétrer `gatewayBaseUrlInterceptor` et `establishmentInterceptor` (la lecture directe de `environment` est impossible depuis `shared`).
4. **`buildTarget: backoffice:build:testing` pour `ng test shared`** : le constructeur de tests Angular exige une cible de construction ; `shared` n'en ayant pas, il réutilise celle du back-office (options communes : styles, assets) avec le `tsConfig` de `shared`.
5. **Aides de test** (`provideTestTransloco`, `HTTP_ERROR_EN`) exportées par `@healthy/shared/i18n` (le plan ne prévoit pas d'alias `testing`) ; `environment-override.ts` reste dans le back-office.
6. **Tests ajoutés** : `merge-translations.spec.ts` (5), chargeur (2 : fusion en profondeur, échec du seul fichier partagé), `shared-translations.spec.ts` (6 : mêmes clés fr et en, `errors.gateway.*` présentes, `httpErrorDetail` sur les vrais fichiers fr et en, retombée par statut pour un code inconnu : CT-10-006), `active-establishment.service.spec.ts` (6) et `establishment.interceptor.spec.ts` (6 : CT-10-007).
7. **Tests adaptés, jamais supprimés ni affaiblis** : le chargeur lit deux fichiers (`/i18n/shared/<lang>.json` et `/i18n/<lang>.json`) : trois tests existants attendent désormais les deux requêtes ; celui du repli compte deux requêtes françaises (une par fichier) au lieu d'une (toujours aucune nouvelle tentative).

### Mutation de la règle ESLint (D2)

Mutation : fichiers temporaires `projects/shared/http/mutation-tmp.ts` (`import { appConfig } from '../../backoffice/src/app/app.config'`) et `projects/backoffice/src/app/mutation-tmp.ts` (`import ... from '../../../../pro-portal/src/y'`). `npx ng lint` : **code 1**, une erreur `no-restricted-imports` par projet (`'../../backoffice/src/app/app.config' import is restricted from being used by a pattern. Forbidden import: ...`). Mutations **retirées** ; `ng lint` : `All files pass linting`, aucun fichier `mutation-tmp` restant.

### Validations (Task 5)

| Commande | Résultat |
| --- | --- |
| `npx ng test shared --watch=false --coverage` | 18 fichiers, **132 tests verts** ; lignes 92,98 % (212/228), branches 90,57 % (125/138) |
| `npx ng test backoffice --watch=false --coverage` | 16 fichiers, **174 tests verts** ; lignes **86,23 %** (470/545), branches **73,42 %** (152/207) : seuils de 86 % et 73 % **tenus sans les baisser** |
| `npx ng lint` | `All files pass linting` (`backoffice` et `shared`) |

**Décompte** : avant (point d'arrêt 1) `backoffice` 280 tests ; après `shared` 132 et `backoffice` 174, soit **306** (280 plus 26 nouveaux : 25 de la Task 5, 1 de la Task 6). **Seuil de `shared` (D14)** : valeur mesurée arrondie à l'entier inférieur : **lignes 92, branches 90** (`coverageThresholds` du projet `shared` dans `angular.json`). La couverture de `shared` exclut `**/index.ts` et les specs. Le cliquet de `backoffice` est serré (marge de 0,23 point de lignes et de 0,42 de branches) : toute nouvelle ligne du back-office doit être testée.

## Avancement Task 6 : charte Vitalité du back-office (D3, D4)

### Step 1 : intégration du thème

- `angular.json` (`backoffice`) : `styles` = `../Healthy.DesignSystem/dist/css/healthy-tokens.css`, `projects/backoffice/src/styles.scss`, `node_modules/@material-symbols/font-400/rounded.css` (icônes arrondies) ; `stylePreprocessorOptions.includePaths: ["node_modules"]` ; `assets` : `.design-system/fonts` vers `fonts/` et `.design-system/logos/*.svg` vers `assets/logos/` (cibles `build` et `test`, par héritage).
- **Repli prévu par le plan** : la CLI refuse une entrée `assets` hors de l'espace de travail (`The ../Healthy.DesignSystem/fonts/web asset path must be within the workspace root`) ; les polices et les logos sont donc copiés par `Healthy.Web/scripts/copy-design-system.mjs` dans `Healthy.Web/.design-system/` (ignoré par git), exécuté par **`postinstall`** (donc par `npm ci`, comme dans la CI et le Dockerfile) et avant `build`, `start`, `watch` et `test` (scripts npm). Les feuilles de style `dist/css` et `dist/scss` sont lues en place (la CLI les accepte) ; `_material.scss` faisant `@use '@angular/material'` depuis un dossier sans ce paquet, `includePaths: ["node_modules"]` est nécessaire.
- `styles.scss` : `@use '../../../../Healthy.DesignSystem/dist/scss/fonts' with ($font-path: '/fonts')`, `@use .../material as hy`, `@include hy.theme($density: -1)`. Les 8 variables `--hd-*` et le bloc `mat.theme` sont supprimés ; les surcharges `--mat-*` restantes (champs, pagination, cartes, notifications) pointent vers les rôles `--hy-*`. `index.html` : `<html data-density="compact">`. `MAT_ICON_DEFAULT_OPTIONS` : `material-symbols-rounded`.
- **Logo Seneya** dans l'en-tête de la coque : `<picture>` avec `seneya-logo.svg` et, sous `prefers-color-scheme: dark`, `seneya-logo-inverse.svg` (publiés par `assets` depuis `Healthy.DesignSystem/assets/logos`), `alt` traduit (`shell.logoAlt`). Test ajouté dans `admin-shell.component.spec.ts`.
- **Dockerfile du back-office** : `WORKDIR /repo/Healthy.Web`, copie de `Healthy.DesignSystem/dist`, `fonts/web` et `assets/logos` puis du `package*.json` et de `scripts/` **avant** `npm ci` (le `postinstall` en a besoin), puis du workspace ; sortie `dist/backoffice/browser` lue sous `/repo/Healthy.Web`. `.dockerignore` : `!Healthy.DesignSystem/dist` (sinon `**/dist` exclut la charte) et `**/.design-system`.

### Step 2 : variables et couleurs en dur

- 8 variables `--hd-*` remplacées dans les feuilles de style et dans les composants de `shared/ui` : `--hd-surface` vers `--hy-color-surface-canvas`, `--hd-content-bg` vers `surface-default`, `--hd-text` vers `text-primary`, `--hd-text-muted` vers `text-secondary` (contraste 7:1), `--hd-border` vers `border-default`, `--hd-radius` vers `--hy-radius-sm`, `--hd-danger` vers `danger-text` (texte et contours) ou `danger-solid` (fond du bouton plein de confirmation), `--hd-code-bg` vers `surface-sunken`. Aucune étape d'alias.
- Couleurs en dur (hexadécimal, `rgba()`) remplacées par les rôles : neutres vers `text-*`, `surface-*`, `border-*` ; pastilles et bandeaux vers `success|warning|danger-container` et `-text` (`warning-border` pour le bandeau d'authentification) ; barre latérale vers `surface-inverse` et `text-inverse` (lien actif : `primary-container` et `primary-on-container`) ; notifications vers `*-solid` avec `text-inverse` (`warning-on-solid` pour l'avertissement), conformes aux paires vérifiées de `dist/contrastes.md`.
- **Mode sombre** : la charte offre le mécanisme (`healthy-tokens.css` redéfinit les rôles sous `@media (prefers-color-scheme: dark)` sur `:root:not([data-theme='light'])`, `data-theme="dark"` pour le forcer) et `_material.scss` mappe les `--mat-sys-*` sur ces rôles : le mode sombre suit donc le système **sans code supplémentaire** et sans bascule manuelle (D3). Vérifié dans la feuille construite (`prefers-color-scheme:dark` présent) et par capture (ci-dessous).

### Step 3 : script D4 et mutation (CT-10-003)

`.github/scripts/check-hardcoded-colors.sh <répertoire>` (LF, exécutable) : cherche `#[0-9a-fA-F]{3,8}\b`, `rgb(`, `rgba(`, `hsl(`, `hsla(` dans les `.scss` et `.css`, ignore les lignes de commentaire `//`, lit `.github/hardcoded-colors-allowlist.txt` (vide au départ : lignes `chemin:motif`, justification en commentaire ; variable `HARDCODED_COLORS_ALLOWLIST` pour un autre fichier), code 1 et liste des occurrences sinon 0 ; `transparent`, `currentColor`, `inherit` et `var(--hy-…)` ne sont pas refusés. Appelé par le job `web` de `ci.yml` (étape « Check hardcoded colors », depuis la racine du dépôt) ; l'étape `ng test shared` y est ajoutée.

**Mutation (CT-10-003)** : fichier temporaire `Healthy.Web/projects/backoffice/src/app/mutation-tmp.scss` (`.mutation { color: #ff0000; background: rgba(0, 0, 0, 0.5); }` et un commentaire `// color: #00ff00`) : script **code 1**, une seule occurrence listée (le commentaire est ignoré) ; avec une liste d'exceptions de test contenant les deux motifs : code 0 ; mutation **retirée** : code 0 (`No hardcoded color in Healthy.Web/projects`).

### Step 4 : validations (Tasks 5 et 6)

| Commande | Résultat |
| --- | --- |
| `cd Healthy.Web && npm ci` | installation propre (`postinstall` : `Healthy.DesignSystem resources copied to .design-system/`), `package-lock.json` inchangé |
| `npx ng build backoffice` | build de production réussi, sans avertissement de budget (initial 878,83 ko) ; `dist/backoffice/browser` contient `fonts/`, `assets/logos/`, `i18n/shared/` |
| `npx ng test shared` et `npx ng test backoffice` (avec couverture) | voir Task 5 : 132 et 174 tests verts, seuils tenus |
| `npx ng lint` | `All files pass linting` |
| `bash .github/scripts/check-hardcoded-colors.sh Healthy.Web/projects` | code 0 |
| `cd Healthy.DesignSystem && npm run check && git diff --exit-code -- dist` | `dist/ généré ; contrastes : 58/58 conformes.`, code 0 (`dist/` n'apparaissait modifié que par les fins de ligne : restauré par `git checkout -- Healthy.DesignSystem/dist`) |

### Pile complète sous WSL

1. Copie : `rsync -a --delete --exclude bin --exclude obj --exclude node_modules --exclude coverage --exclude .angular --exclude /Healthy.Web/dist --exclude /Healthy.Web/.design-system /mnt/c/Cheick/healthy/ ~/hs-it/` (l'exclusion de `dist` limitée à `Healthy.Web` : `~/hs-it/Healthy.DesignSystem/dist` existe, vérifié) ; `~/hs-it/Healthy.Dashboard` (reste de la copie précédente) supprimé ; aucun script `.sh` en CRLF dans la copie.
2. `REDIS_PORT=6390 docker compose -f docker-compose.yml -f docker-compose.full.yml up -d --build` : **l'image `hs-it-backoffice` se construit avec la charte copiée** (`npm ci` puis `ng build backoffice` dans l'image, 75,5 Mo) ; `migrations` terminé (code 0), les 7 API et la Gateway `healthy`, `hs-it-backoffice-1` `healthy`.
3. `GET http://localhost:5160/health` : **200**. `GET http://localhost:4300/` : **200**. Servis par le conteneur : `fonts/lexend-latin-400.woff2` et `fonts/atkinson-hyperlegible-next-latin-400.woff2` (200, `font/woff2`), `assets/logos/seneya-logo.svg` et `seneya-logo-inverse.svg` (200, `image/svg+xml`), `i18n/shared/fr.json` et `en.json` (200, contiennent `errors.gateway.upstream_unavailable`), `i18n/fr.json` ; la feuille `styles-*.css` référence `url(/fonts/lexend-latin-400.woff2)` et contient `prefers-color-scheme:dark`.
4. `dotnet test Healthy.E2E/Healthy.E2E.slnx` : **23 tests verts** (non-régression, 1 min 6 s).
5. `docker compose ... down -v` depuis `~/hs-it` uniquement ; les conteneurs de l'utilisateur (`redis-extranet`, `oceean_db`, `OranoDb`, etc.) n'ont pas été touchés.

### Captures (CT-10-002)

Navigateur sans interface **déjà présent** : Microsoft Edge (`msedge --headless=new --screenshot`), rien installé. Le build de production est servi par un serveur statique jetable (Keycloak désactivé, sans Gateway : la carte « HTTP error 200 » est un artefact du serveur statique qui répond au `/health` par la page d'accueil, pas un défaut du back-office). Captures **après** jointes : [clair](iteration-10-captures/apres-clair.png) et [sombre](iteration-10-captures/apres-sombre.png) (sombre : `--force-dark-mode`). Les captures **avant** ne sont pas produites (il faudrait reconstruire l'ancienne version) : à faire par l'utilisateur pendant la recette (CT-10-002) avec la version du point d'arrêt 1 (`79ea163`). Constats visuels : polices Lexend (titres) et Atkinson (texte) rendues, logo Seneya vert en clair et inversé en sombre, densité compacte, icônes arrondies ; **en sombre la barre latérale devient claire** (`surface-inverse` est clair en thème sombre), à valider par l'utilisateur.

### Écarts et limites (Task 6)

1. Copie par script (voir Step 1) : repli prévu par le plan.
2. **Le contrôle D4 ne lit que `.scss` et `.css`** (périmètre du plan) : les styles intégrés aux composants TypeScript (`styles: [...]`) ne sont pas contrôlés ; ceux de `shared/ui` ont été nettoyés à la main (`--hd-*` et `#fff`).
3. Légende de la barre latérale (`shell__brand-sub`) : la teinte atténuée `#94a3b8` est rendue par `opacity: 0.8` sur `text-inverse` (la charte n'a pas de rôle « atténué sur fond inversé ») ; à confirmer visuellement.
4. `.dockerignore` et le `Dockerfile` modifient des fichiers hors de la liste du plan, nécessaires à la copie de la charte (D13).
5. Documentation mise à jour : `docs/FRONTEND_ARCHITECTURE.md` (bibliothèques partagées, thème), `Healthy.DesignSystem/README.md` (intégration faite), cahier de recette (CT-10-003, 006, 007).

## Décisions en cours d'itération

- 04/12/2026 : en mode sombre, la barre latérale du back-office devient claire (rôle `surface-inverse` de la charte) ; aspect accepté provisoirement par l'utilisateur, à réexaminer en recette (CT-10-002).
- 04/12/2026 : langue par défaut des applications web : français (`defaultLang` et `fallbackLang`), décision de l'utilisateur ; la langue mémorisée reste prioritaire.

- 04/12/2026 : **charge de travail iOS abaissée** (décision de l'utilisateur, REV-10-006) : `mobile-ios.yml` installe `maui-ios --version 10.0.401` (.NET for iOS 26.5.10318, Xcode 26.6 sélectionné par `xcode-select`) ; le job Android (`ci.yml`) reste en 10.0.404. Détail et sources : « Corrections de la revue de fin d'itération », REV-10-006.

### Correction : langue par défaut française (décision du 04/12/2026)

- **Tests rouges d'abord** : `app-language.spec.ts` ajouté dans `backoffice`, `patient-web` et `pro-portal` (démarrage sans langue mémorisée : `fr` attendu ; langue mémorisée `en` : respectée). Avant correction, dans les trois projets, le premier test était rouge (`expected 'en' to be 'fr'`), le second vert.
- **Correction** : `shared/i18n/transloco-app.config.ts` (`availableLangs: ['fr', 'en']`, `defaultLang` et `fallbackLang` à `'fr'`) ; `<html lang="fr">` dans les trois `index.html` (les applications n'ont aucune autre valeur de repli `'en'` : les `'en' || 'fr'` des `app.config.ts` et des coques valident la langue mémorisée ; la détection de la langue du navigateur n'est pas ajoutée).
- **Test adapté** : `transloco-app.config.spec.ts`, `Given_OnlyFrenchFailsToLoad_…_EnglishFallbackLabelShown` devient `Given_OnlyEnglishFailsToLoad_…_FrenchFallbackLabelShown` (il supposait « repli = anglais » ; le scénario est inversé : l'anglais échoue, le français est servi). Les tests qui fixent explicitement l'anglais par `provideTestTransloco` sont inchangés. Aucun test supprimé.
- **Décompte** : `shared` 135, `backoffice` 176 (+2), `patient-web` 10 (+2), `pro-portal` 11 (+2) ; couverture lignes/branches : 93,1 / 90 ; 87,7 / 75,36 ; 91,3 / 100 ; 91,3 / 100 (seuils tenus). Lint, trois builds et contrôle des couleurs verts.
- **Documentation** : `docs/FRONTEND_ARCHITECTURE.md` (langues, repli, `lang` du document) et CT-10-005 du cahier de recette (français attendu au premier démarrage).

## Avancement Task 7 : client Angular généré depuis le contrat (D5)

**Référence de départ du lot (point d'arrêt 3, tâches 7 et 8)** : HEAD `3832280` (`feat(web): extract shared libraries and apply the Vitalite theme to the backoffice`), arbre propre.

**Précisions de l'orchestrateur appliquées (précisions de D5)** : `ng-openapi-gen` en version exacte, configuration sous `projects/shared/api/`, alias `@healthy/shared/api`, `generated/` exclu du lint et de la couverture, fins de ligne stables, contrôle CI, test d'une opération, mutation.

### Step 1 : essai de génération

- **Générateur retenu : `ng-openapi-gen` 1.1.0** (devDependency, version **exacte** `1.1.0`, sans `^` ni `~`), licence **MIT** relevée dans `node_modules/ng-openapi-gen/package.json`. `npm audit` : 0 vulnérabilité après l'ajout. Le repli `@hey-api/openapi-ts` de D5 **n'a pas été nécessaire**.
- Entrée `../docs/api-reference/openapi.yaml` (relative au workspace `Healthy.Web`, vérifiée), sortie `projects/shared/api/src/generated`. Message du générateur : `finished with 77 models and 13 services`.
- **Décompte des opérations : 79 fonctions générées** (79 fichiers sous `generated/fn/<tag>/`, 79 `export function` ; 79 `operationId` dans le contrat), soit les 79 opérations attendues.
- **Compilation en mode strict** : `tsc --noEmit` avec `tsconfig.json` du workspace (`strict`, `noPropertyAccessFromIndexSignature`, `noImplicitReturns`, etc.) sur tous les fichiers de `projects/shared/api` : code de sortie 0 (tsconfig temporaire, supprimé). Les tests de `shared` compilent aussi le client en AOT désactivé.
- Types `null` en union : le contrat actuel **n'en contient aucun** (aucune occurrence de `null` dans `openapi.yaml`) ; le point est donc sans objet à ce jour et sera à revérifier quand un schéma en utilisera.

### Step 2 : génération, versionnement, branchement

| Élément | Changement |
| --- | --- |
| `Healthy.Web/package.json`, `package-lock.json` | `ng-openapi-gen` `1.1.0` ; script `"generate:api": "ng-openapi-gen -c projects/shared/api/ng-openapi-gen.json"` |
| `projects/shared/api/ng-openapi-gen.json` | `input`, `output`, `endOfLineStyle: "lf"` |
| `projects/shared/api/src/generated/` | code généré (162 fichiers), **versionné** |
| `projects/shared/api/index.ts` | réexporte `Api`, `ApiConfiguration`, les 79 fonctions, les modèles, `StrictHttpResponse` et `provideHealthyApi` ; aucun type d'API écrit à la main |
| `projects/shared/api/api-configuration.provider.ts` | `provideHealthyApi()` : fournit `ApiConfiguration` avec `rootUrl` = `GATEWAY_CONFIG.gatewayUrl` (sans barre finale ; vide : appels relatifs) |
| `Healthy.Web/tsconfig.json` | alias `@healthy/shared/api` |
| `Healthy.Web/eslint.config.js` | `ignores: ["projects/shared/api/src/generated/**"]` |
| `Healthy.Web/angular.json` | `coverageExclude` du projet `shared` : `projects/shared/api/src/generated/**` |
| `.gitattributes` | `Healthy.Web/projects/shared/api/src/generated/** text eol=lf` |
| `.github/workflows/ci.yml` | job `web`, étape « Check generated API client » : `npm run generate:api`, `git diff --exit-code -- projects/shared/api/src/generated`, puis `test -z "$(git status --porcelain -- projects/shared/api/src/generated)"` (fichier nouveau non versionné) |

**Fins de ligne** : par défaut le générateur écrit dans le style de fin de ligne du système (`endOfLineStyle: auto` : CRLF sous Windows, LF sous Linux), ce qui aurait fait diverger la CI. `endOfLineStyle: "lf"` force LF, et `.gitattributes` (`text eol=lf`) garde LF au checkout même avec `core.autocrlf=true`. Vérifié : après `git add` du dossier, deux régénérations successives sous Windows donnent `git diff --exit-code` = 0 et aucun fichier non suivi ni modifié (`git status --porcelain` ne montre que les entrées `A` indexées).

**Test** `projects/shared/api/src/api.spec.ts` (3 tests) : racine d'URL = Gateway sans barre finale ; `searchDirectory` appelée par `Api.invoke` avec `HttpTestingController` : méthode `GET`, URL `http://gateway.test/api/v1/directory/search`, paramètres de requête transmis (`q`, `specialty`, `page`, `pageSize`, `acceptsCmu`), paramètre absent non transmis ; sans filtre, aucun paramètre.

### Step 3 : mutation (CT-10-008, volet web)

Mutation : dans `docs/api-reference/openapi.yaml`, paramètre de requête `radiusKm` de `searchDirectory` renommé `radiusKilometers` (ligne 74), **sans** régénérer le client versionné. Contrôle de la CI rejoué (`npm run generate:api` puis `git diff --exit-code -- projects/shared/api/src/generated`) : **code 1**, diff dans `fn/annuaire/search-directory.ts` (`-  radiusKm?: number;` / `+  radiusKilometers?: number;` et `rb.query('radiusKm', ...)` remplacé de même) ; `git status --porcelain` signale le fichier modifié (`AM`). Mutation **retirée** (`git checkout -- docs/api-reference/openapi.yaml`), client régénéré : `git diff --exit-code` code 0, `git diff -- docs/api-reference/openapi.yaml` **vide**.

### Step 4 : validations

`npm run generate:api && git diff --exit-code -- projects/shared/api/src/generated` : code 0, rien de non versionné ; `npx ng test shared --watch=false --coverage` : voir « Validations du point d'arrêt 3 ».

### Écarts (Task 7)

1. `endOfLineStyle: "lf"` et la règle `.gitattributes` : nécessaires (fins de ligne stables), prévus par la précision de l'orchestrateur.
2. Le fichier `api-configuration.provider.ts` est à la racine de `projects/shared/api/` (le plan le liste dans `Files` sans chemin plus précis).
3. Le contrôle CI ajoute `test -z "$(git status --porcelain ...)"` au `git diff --exit-code` du plan, pour détecter un fichier généré nouveau non versionné.
4. Les fichiers générés sont indexés (`git add`) pour que la comparaison `git diff` soit significative ; aucun commit.

## Avancement Task 8 : squelettes `patient-web` et `pro-portal` (D2, D3, D10, D13, D14)

**Précisions de l'orchestrateur appliquées (précisions de D8 et des tâches)** : applications créées par `ng generate application <nom> --project-root=projects/<nom> --prefix=hy --routing --style=scss --ssr=false --standalone --zoneless --file-name-style-guide=2016`, puis alignées sur `backoffice`.

### Livré

| Élément | `patient-web` | `pro-portal` |
| --- | --- | --- |
| Port (`serve.options.port`) | 4201 | 4202 |
| Script npm | `start:patient-web` | `start:pro-portal` |
| Thème | `hy.theme($density: 0)`, pas de `data-density` | `hy.theme($density: -1)`, `<html data-density="compact">` |
| Intercepteurs | `gatewayBaseUrlInterceptor`, `correlationIdInterceptor` | idem + `establishmentInterceptor` (D10) |
| Authentification, appel d'API | aucun | aucun |

Commun aux deux (même organisation que `backoffice`) : zoneless (`provideZonelessChangeDetection`), composants `OnPush`, Transloco par `provideAppTransloco()` (chargeur fusionné de `@healthy/shared/i18n` : `i18n/shared/<langue>.json` puis `i18n/<langue>.json` propre à l'application, `public/i18n/{fr,en}.json`), `tsconfig.app.json` et `tsconfig.spec.json` copiés de `backoffice`, cible `test` Vitest (`buildTarget: :build:testing`, configuration `testing`), `environments/environment{,.development}.ts` et `public/env.js` (`window.__env = { gatewayUrl }`, même mécanisme que le back-office) alimentant `GATEWAY_CONFIG`, ressources de la charte publiées par les `assets` d'`angular.json` depuis `.design-system/` (rempli par `scripts/copy-design-system.mjs` : polices, logos), `styles` (`healthy-tokens.css`, `styles.scss`, `rounded.css`), budgets du back-office. **Pas de `Dockerfile`, pas de service compose** (D13).

Contenu : coque `layout/shell/` (en-tête : logo Seneya `seneya-logo.svg`, inverse sous `prefers-color-scheme: dark`, lien vers l'accueil ; sélecteur de langue fr/en qui mémorise le choix dans `localStorage` et met à jour `lang` ; pied de page `© <année> Seneya`), `features/home/` (page d'accueil statique traduite), `features/not-found/` (page 404 traduite, route `**` dans la coque, lien de retour). Mode sombre natif de la charte, sans bascule manuelle (D3). **Aucune couleur en dur** : uniquement `--hy-*` ; `check-hardcoded-colors.sh` : code 0.

**Cibles d'interaction (`patient-web`)** : le lien du logo, le sélecteur de langue et le lien de la page 404 ont `min-block-size: var(--hy-density-touch-target)` ; le jeton vaut **48 px** par défaut (`healthy-tokens.css`, `:root`) et 44 px sous `data-density="compact"` (`pro-portal`). Le lien du logo a aussi `min-inline-size` égal. jsdom ne calcule pas la mise en page : la valeur est vérifiée dans la feuille de la charte, pas par un test de taille mesurée.

ESLint : le préfixe de sélecteur `hy` est déclaré dans la configuration racine pour `projects/patient-web` et `projects/pro-portal` (les `eslint.config.js` par projet générés par le schéma sont supprimés : le back-office n'en a pas). La règle `no-restricted-imports` s'applique aux nouveaux projets : mutation (`patient-web` important `pro-portal`) : `ng lint` code 1 (`Forbidden import: ... an application must not import another application (D2)`), mutation retirée, lint vert.

### Tests (Step 1 : écrits avec l'implémentation, voir écarts)

Par application : `app.component.spec.ts` (1), `layout/shell/shell.component.spec.ts` (3 : coque affichée, langue fr changée et mémorisée, langue non prise en charge ignorée), `app.routes.spec.ts` (2 : accueil, route inconnue vers la 404 dans la coque), `app.config.spec.ts` (`patient-web` 2 : intercepteur d'établissement **non** enregistré, `X-Correlation-ID` présent ; `pro-portal` 3 : en-tête `X-Establishment-Id` ajouté si établissement actif, absent sinon, `X-Correlation-ID` présent). Total : `patient-web` 8, `pro-portal` 9.

### Couverture (D14)

| Projet | Lignes | Branches | Seuil lignes / branches |
| --- | --- | --- | --- |
| `patient-web` | 86,95 % (20/23) | 87,5 % (7/8) | **86 / 87** à la création, puis **91 / 100** après la correction de la langue (REV-10-002 ; mesure 91,3 % / 100 %) |
| `pro-portal` | 86,95 % (20/23) | 87,5 % (7/8) | **86 / 87** à la création, puis **91 / 100** (REV-10-002) |
| `backoffice` | 86,23 % | 73,42 % | 86 / 73 à la création du workspace, puis **87 / 75** (mesure 87,7 % / 75,36 %, REV-10-002) |
| `shared` | 93,1 % (216/232) | 90 % (126/140) | 92 / 90, puis **93 / 90** (REV-10-002) |

### Écarts (Task 8)

1. **Tests écrits en même temps que le code** (le plan demande des tests rouges d'abord) : les squelettes sont mécaniques ; les tests ont été exécutés verts après coup, et la mutation de la règle d'import prouve qu'ils ne sont pas triviaux uniquement pour ESLint ; le test d'enregistrement d'intercepteur a été vérifié en lisant les deux variantes (présence ou absence de l'en-tête).
2. **Langue par défaut** : *remplacé par la décision du 04/12/2026* (voir « Correction : langue par défaut française » : `defaultLang` et `fallbackLang` valent désormais `fr`, les applications démarrent en français). Texte d'origine : `provideAppTransloco()` avait `defaultLang: 'en'` (partagé avec le back-office), donc un démarrage en anglais.
3. Fichiers générés par `ng generate` supprimés ou remplacés pour s'aligner sur `backoffice` : `app.component.html` d'exemple, `eslint.config.js` de projet, bloc `schematics` de projet, `references` de `tsconfig.json`.
4. Les seuils de couverture sont mesurés sur peu de lignes (23) : un changement d'une ligne déplace le pourcentage ; le cliquet est à réajuster quand les squelettes grandiront (itération 11).
5. La langue du pied de page et de la coque dupliquée dans les deux applications (pas de composant partagé : hors périmètre de D2 pour cette itération).

### CI (job `web`)

Construction des trois applications (`ng build backoffice`, `patient-web`, `pro-portal`), tests avec couverture de `shared`, `backoffice`, `patient-web`, `pro-portal`, `ng lint` (les quatre projets ; le job `quality` le garde aussi), contrôle des couleurs, contrôle du client généré.

### Captures (CT-10-005)

Microsoft Edge sans interface (`msedge --headless=new --screenshot`, déjà présent, rien installé), build de production servi par un serveur statique jetable (arrêté). Fichiers dans [iteration-10-captures/](iteration-10-captures/) : `patient-web-clair.png`, `patient-web-sombre.png`, `pro-portal-clair.png`, `pro-portal-sombre.png` (sombre : `--force-dark-mode`). Constats : logo vert en clair, inversé en sombre, polices Lexend et Atkinson, densité plus serrée pour `pro-portal`, pied de page, encart d'information.

## Validations du point d'arrêt 3

| Commande | Résultat |
| --- | --- |
| `cd Healthy.Web && npm ci` puis `npm run generate:api && git diff --exit-code -- projects/shared/api/src/generated` | code 0, aucun fichier non versionné (fichiers indexés) |
| `npx ng build backoffice`, `patient-web`, `pro-portal` | trois builds de production réussis, aucun avertissement ; `patient-web` initial 318,38 ko, `pro-portal` 321,12 ko |
| `npx ng test shared --watch=false --coverage` | 19 fichiers, **135 tests verts** (132 avant, 3 de `api.spec.ts`) ; lignes 93,1 %, branches 90 % : seuils 92 / 90 tenus |
| `npx ng test backoffice --watch=false --coverage` | 16 fichiers, **174 tests verts** (inchangé) ; lignes 86,23 %, branches 73,42 % : seuils 86 / 73 tenus |
| `npx ng test patient-web` / `pro-portal` `--watch=false --coverage` | **8** et **9** tests verts ; 86,95 % et 87,5 % ; seuils 86 / 87 tenus |
| `npx ng lint` | `All files pass linting` pour `backoffice`, `shared`, `patient-web`, `pro-portal` |
| `bash .github/scripts/check-hardcoded-colors.sh Healthy.Web/projects` | code 0 |
| `npm audit` (`Healthy.Web`) | 0 vulnérabilité (aucune High ou Critical introduite par le générateur) |

**Décompte des tests web** : avant le lot 306 (`shared` 132 et `backoffice` 174) ; après **326** (`shared` 135, `backoffice` 174, `patient-web` 8, `pro-portal` 9), puis **332** après la correction de la langue (`backoffice` 176, `patient-web` 10, `pro-portal` 11).

**Pile complète sous WSL** : **non nécessaire** : le `Dockerfile` du back-office, `docker-compose*.yml` et le code du back-office n'ont pas changé (seuls `angular.json` et `package.json` du workspace sont modifiés, par ajout de projets et d'une devDependency ; `npm ci` fonctionne sur le lockfile mis à jour). Aucun processus ni conteneur laissé en arrière-plan.

## Avancement Task 9 : solution `Healthy.Mobile` (D6 à D9)

**Référence de départ du lot (point d'arrêt 4)** : branche `iteration/10_socle_front_mobile`, HEAD `ecf128b` (`feat(web): generate the Angular API client and add the patient-web and pro-portal skeletons`), arbre propre au départ. Les points d'arrêt 1 à 3 sont commités ; ce lot (tâches 9 à 11) est à indexer ensuite.

### Step 1 : prérequis du poste (constatés, installés par l'utilisateur)

| Prérequis | Constat au 04/12/2026 |
| --- | --- |
| Charge de travail | `maui-android` **10.0.110/10.0.100** (SDK 10.0.400, ensemble de charges de travail **10.0.404**, mode `workload-set`) ; SDK .NET 10.0.403 (`global.json`) |
| Android SDK | `ANDROID_HOME` = `%LOCALAPPDATA%\Android\Sdk` : plateformes android-34 à 37.0, build-tools 36.0.0, platform-tools, emulator, image système `android-37.0` (`google_apis_playstore`, x86_64) |
| JDK | `JAVA_HOME` = Microsoft OpenJDK 21.0.13 |
| iOS | **Aucune charge de travail iOS** (pas de Mac) : la cible `net10.0-ios` n'est construite qu'en CI (D12) |
| Émulateur | AVD existant `Medium_Phone_API_37.0` utilisé (aucun AVD créé) ; WHPX détecté |

Versions et procédure reportées dans `Healthy.Mobile/README.md`. Rien n'a été installé dans l'environnement global du poste (outil Kiota installé en **local** dans `.config/dotnet-tools.json`).

### Step 2 : essai de génération Kiota (D6)

- **Générateur retenu : Kiota 1.39.0** (outil local `microsoft.openapi.kiota`, MIT, version exacte `1.39.0` dans `.config/dotnet-tools.json`, `rollForward: false`). **Pas de repli NSwag.**
- Commande : `dotnet kiota generate --openapi docs/api-reference/openapi.yaml --language CSharp --class-name HealthyApiClient --namespace-name Healthy.Mobile.Core.Api.Generated --output Healthy.Mobile/src/Healthy.Mobile.Core/Api/Generated --exclude-backward-compatible --clean-output --log-level Warning` (scripts `Healthy.Mobile/scripts/generate-api.ps1` et `generate-api.sh`).
- **Opérations couvertes : 79 sur 79.** Décompte : 158 méthodes `To<Verbe>RequestInformation` dans le code généré (66 GET, 68 POST, 20 PUT, 2 PATCH, 2 DELETE), chacune présente en deux variantes (nullable et non nullable, sous `#if`), soit 158 / 2 = **79 opérations** ; 185 fichiers `.cs`, environ 1,3 Mo.
- **Avertissement unique** : `Multiple servers entries were found in the OpenAPI description. Only the first one will be used` (le contrat déclare plusieurs serveurs ; le premier, `https://api.healthy.ci`, devient la valeur par défaut de Release de `HealthyApiOptions` ; l'URL est de toute façon fixée par configuration à l'exécution). Consigné aussi dans `.kiota.log`, versionné avec le client (contenu déterministe).
- **`kiota-lock.json`** : `descriptionHash` `D397C92F…860BC` (SHA-512 de la description), `descriptionLocation` `../../../../../docs/api-reference/openapi.yaml`, `kiotaVersion` 1.39.0, `clientClassName` `HealthyApiClient`, `clientNamespaceName` `Healthy.Mobile.Core.Api.Generated`, `language` CSharp, `excludeBackwardCompatible` true, `usesBackingStore` false, `includeAdditionalData` true, sérialiseurs JSON, Text, Form, Multipart, désérialiseurs JSON, Text, Form.
- **Reproductibilité sous Windows : aucun diff, fins de ligne comprises.** Régénération deux fois de suite : `diff -r` identique. Le client est écrit en CRLF sous Windows par Kiota ; `.gitattributes` force **LF** pour `Healthy.Mobile/src/Healthy.Mobile.Core/Api/Generated/**` (comme pour le client Angular) et pour `docs/api-reference/openapi.yaml` (le fichier de travail Windows était en CRLF, hachage et sortie auraient pu différer entre le poste et la CI ; le fichier de travail a été reconstruit en LF par `git checkout`, contenu du dépôt inchangé).
- **Vérification Linux (équivalent de la CI)** : sous WSL (SDK 10.0.403), copie du contrat, de l'outil, du script et du client versionné en LF dans un dépôt jetable (supprimé ensuite), exécution de `generate-api.sh` puis `git diff` : **aucun écart de contenu** (seuls des changements de mode de fichier, artefact de la copie depuis `/mnt/c`).

### Step 3 : tests rouges d'abord

`Healthy.Mobile.Core.Tests` écrit avant le code de Core (hors client généré) : première exécution **en échec de compilation** (types absents : `Localization`, `ILanguagePreferenceStore`, `ViewModels`, puis `ApiProblemReader`, `CorrelationIdHandler`, `HealthyApiClientFactory`). Après implémentation : un test rouge restant (`Given_SeveralSources_...` : une source de ressources inexistante lève `MissingManifestResourceException`, test mal conçu), corrigé en testant avec deux sources réelles ; **39 tests verts**. `Healthy.Mobile.ArchitectureTests` (11 tests) écrit avec le code ; **non-vacuité et efficacité prouvées par mutation** : ajout temporaire de `Healthy.Mobile.Pro` aux références de `Healthy.Mobile.Patient` : 2 tests rouges (`...OnlyCoreAndUi` et `...DoesNotReferenceTheOtherApplication`) ; mutation **retirée**, 11 verts.

### Step 4 : livré

| Élément | Contenu |
| --- | --- |
| Solution | `Healthy.Mobile/Healthy.Mobile.slnx` (hors de `healthy.slnx`), `Directory.Build.props` (importe celui du dépôt), `build/Maui.props` (cibles et références MAUI communes), `.editorconfig` (client généré : `generated_code = true`, analyseurs désactivés ; placé à la racine de la solution car `--clean-output` vide `Api/Generated`) |
| `Healthy.Mobile.Core` (`net10.0`) | Client Kiota ; `ApiProblem` (`Status`, `Code`, `Category`, `Title`, `Detail`, `CorrelationId`, `Errors`), `ApiProblemReader` (problem+json, ou erreur générique par statut ; jamais d'exception de désérialisation), `ApiProblem.From(Problem)` ; `CorrelationIdHandler` (`DelegatingHandler`) ; `HealthyApiOptions` (section `HealthyApi`, `http://10.0.2.2:5160` par défaut en Debug) et `HealthyApiClientFactory` ; `Localizer`, `AppLanguage` (fr par défaut, en), `ILanguagePreferenceStore`, `SettingsViewModel` (`ObservableObject`) ; `.resx` `ErrorMessages` (messages `errors.<code>` repris de `Healthy.Web/projects/shared/i18n/assets/` : `common.*`, `auth.*`, `establishment.*`, `gateway.*`) et `CoreStrings` (onglets, paramètres), français neutre et anglais |
| `Healthy.Mobile.UI` | `MauiXaml` et `MauiFont` **liés** depuis `Healthy.DesignSystem` (3 XAML, 8 TTF dont `MaterialSymbolsRounded`), `UseHealthyDesignSystem()` (polices et alias du README de la charte + `MaterialSymbolsRounded`), `UseHealthyMobileUi()` (traducteur, langue mémorisée par `Preferences`, options, pages), `HealthyApplication.xaml` (fusion des 3 dictionnaires), `HomePage` (logo, texte), `SettingsPage` (version, langue), `TranslateExtension` |
| `Healthy.Mobile.Patient`, `.Pro` | `MauiProgram`, `App`, `AppShell` (onglets Accueil et Paramètres, icônes Material Symbols Rounded, couleurs par `AppThemeBinding`), `Platforms/Android` et `Platforms/iOS` (gabarit du SDK), `AppStrings.resx` et `.en.resx`, `MauiIcon` et `MauiSplashScreen` liés depuis `seneya-icone-app-fond.svg` et `seneya-icone-app-premier-plan.svg` (noms `appicon` et `splash` par `Link`), `MauiImage` du logo clair et inverse ; `ApplicationId` `ci.healthy.seneya.patient` et `ci.healthy.seneya.pro`, titres « Seneya » et « Seneya Pro », version affichée 0.1.0 ; **aucune authentification, aucun appel d'API, aucune donnée personnelle ni jeton stocké** (seule préférence : la langue) |
| Tests | `Healthy.Mobile.Core.Tests` (39), `Healthy.Mobile.ArchitectureTests` (11) |
| Documentation | `Healthy.Mobile/README.md` (structure, prérequis, commandes, client généré, charte, budget) |
| Packages (CPM) | `Directory.Packages.props` : `CommunityToolkit.Mvvm` 8.4.2, `Microsoft.Kiota.Bundle` 2.2.0 (version donnée par `kiota info -l CSharp` pour Kiota 1.39.0 ; regroupe abstractions, HTTP, JSON, texte, formulaire, multipart), `Microsoft.Maui.Controls` 10.0.110 (alignée sur la charge de travail). **Licences vérifiées dans les nuspec : MIT** pour `Microsoft.OpenApi.Kiota` 1.39.0, `Microsoft.Kiota.Bundle`, `CommunityToolkit.Mvvm` et `Microsoft.Maui.Controls` |

### Précisions et écarts (Task 9)

1. **Cibles** : `build/Maui.props` compose `TargetFrameworks` : `net10.0-android` toujours, `net10.0-ios` si le système est macOS **ou** `-p:HealthyMobileIos=true` ; `-p:HealthyMobileAndroid=false` retire Android (utile au job `mobile-ios` : la restauration d'une cible Android exigerait sa charge de travail). Le `Directory.Build.props` racine fixe `TargetFramework` : il est **vidé** dans `build/Maui.props` (sinon `TargetFrameworks` est ignoré) ; c'est le seul ajustement des propriétés communes, aucune règle (analyseurs, documentation XML, nullabilité en erreur) n'a été affaiblie : les trois projets MAUI et Core compilent **sans aucun avertissement**. `SupportedOSPlatformVersion` : Android **26**, iOS 15. Core et les tests ciblent `net10.0` seul.
2. **Références MAUI** : le SDK MAUI n'ajoute pas `Microsoft.Maui.Controls` (aucune référence implicite constatée : types introuvables) ; la référence est explicite dans `build/Maui.props`, version au CPM. `Microsoft.Extensions.Options.ConfigurationExtensions` (déjà au CPM, 10.0.6) est référencée pour lier `HealthyApiOptions` à la section de configuration.
3. **`X-Correlation-ID`** : le web envoie `X-Correlation-ID` (`Healthy.Web/projects/shared/http`) ; le nom exact y est repris (les en-têtes HTTP ne sont pas sensibles à la casse, `X-Correlation-Id` du brief est équivalent).
4. **Code générique `common.unknown`** : pour une réponse non problem+json de statut non couvert (par exemple 429), `ApiProblemReader` donne le code `common.unknown`, avec un message ajouté aux `.resx` (« Une erreur est survenue. Réessayez plus tard. ») ; les autres codes génériques (par statut : 400, 401, 403, 404, 405, 409, 502, 504, autres 5xx) réutilisent les codes et messages existants du catalogue. Seule addition au catalogue de messages.
5. **ViewModels et localisation dans Core** (et non dans les applications) : les projets MAUI (cible `net10.0-android`) ne sont pas chargeables par un projet de test `net10.0`. Les ViewModels (dérivés d'`ObservableObject`), le traducteur et la lecture des erreurs vivent donc dans Core (sans dépendance MAUI) et sont testés directement ; les applications ne portent que leurs textes propres (`AppStrings`). **Règles d'architecture** : NetArchTest sur Core (aucune dépendance à `Microsoft.Maui`, `Healthy.Mobile.UI/Patient/Pro` ni `Healthy.Shared` ; les `*ViewModel` héritent d'`ObservableObject`, non vide), et **lecture des `.csproj`** pour les projets MAUI (Core sans `ProjectReference` ; Patient et Pro ne se référencent pas et ne référencent que Core et UI ; UI ne référence que Core) plus un balayage des sources de UI, Patient et Pro (tout `*ViewModel` déclaré hérite d'`ObservableObject`).
6. **Charte (D8)** : le plan prévoyait `HealthyResources.xaml` (fusion des trois dictionnaires). **Écart constaté sur l'émulateur** : un `HealthyResources` imbriqué dans les ressources de l'application plante au lancement (`XamlParseException : StaticResource not found for key HyTextPrimaryLight`, `HealthyStyles.xaml` ne trouve pas les couleurs fusionnées dans un dictionnaire pas encore rattaché à l'application). Les trois dictionnaires sont donc fusionnés **directement au niveau de l'application**, dans l'ordre exigé, par `HealthyApplication.xaml` (classe de base des deux applications) ; `HealthyResources.xaml` supprimé. Les XAML générés de `dist/maui/` compilent **sans modification** (ni `dist/`, ni `tokens/`, ni `build.mjs` touchés). Les polices sont liées par `MauiFont` dans la **bibliothèque** `Healthy.Mobile.UI` et se retrouvent dans l'APK (`assets/*.ttf`, dont `MaterialSymbolsRounded.ttf` 1 784 392 octets) : la police d'icônes en instance statique s'affiche (aucun carré vide). Le README de la charte est corrigé en conséquence. Marges `Padding="24"` en valeur littérale (un jeton `double` ne se convertit pas en `Thickness`) ; espacements entre éléments par les jetons `HySpace*`. Les couleurs de l'icône et du fond de l'écran de démarrage (`#1E5C3A`, valeur du README de la charte, requise à la construction par MSBuild) sont la seule couleur littérale du code mobile.
7. **Titre de la barre de navigation** : `Shell.TitleColor` ajouté aux deux coques (texte clair sur fond clair constaté sur la première capture), puis reconstruction des deux APK.
8. **Émulateur (CT-10-010, premier volet)** : AVD existant `Medium_Phone_API_37.0` (aucun AVD créé), démarré sans fenêtre (`-no-window -no-audio -no-snapshot -gpu swiftshader_indirect`, WHPX). **Écart au brief** : ce sont les APK **Release** qui sont installés (`adb install -r`, ils embarquent les assemblies ; un APK Debug exige le déploiement rapide de `-t:Install`), et c'est le build mesuré pour le budget. Les deux applications se lancent ; captures dans [iteration-10-captures/](iteration-10-captures/) : `mobile-patient-clair.png`, `mobile-patient-sombre.png`, `mobile-pro-clair.png`, `mobile-pro-sombre.png` (thème sombre par `adb shell cmd uimode night yes`), `mobile-patient-parametres-clair.png`, `mobile-patient-anglais-clair.png` (langue changée à chaud : textes et onglets en anglais). Un message « Pixel Launcher n'a pas répondu » apparaît après le démarrage de l'émulateur (accélération graphique logicielle), sans lien avec les applications. Démarrage à froid d'une première installation sur l'émulateur : `am start -W` `TotalTime` **3 219 ms** (indicatif, non représentatif d'un appareil réel). Applications désinstallées de l'AVD, mode nuit remis en automatique, **émulateur arrêté** (`adb emu kill`), `adb kill-server`, aucun processus restant.
9. **Mesure de taille (budget 40 Mo)** : APK Release, fichiers `*-Signed.apk` (signés avec la clé de débogage du SDK, pas de signature de publication) : **Patient 31 011 485 octets (31,0 Mo)** ; **Pro 31 011 477 octets (31,0 Mo)**, soit 77 % du budget. Mesure sur appareil réel (démarrage, mémoire) : CT-10-011, à l'utilisateur.

### Validations (Task 9)

| Commande | Résultat |
| --- | --- |
| `dotnet test Healthy.Mobile/tests/Healthy.Mobile.Core.Tests` | **39 tests verts** |
| `dotnet test Healthy.Mobile/tests/Healthy.Mobile.ArchitectureTests` | **11 tests verts** (mutation Patient vers Pro : 2 rouges, retirée) |
| `dotnet build Healthy.Mobile/src/Healthy.Mobile.Patient -f net10.0-android -c Release` et `...Pro` | Réussis, 0 avertissement, environ 3 min chacun |
| `dotnet format Healthy.Mobile/Healthy.Mobile.slnx --verify-no-changes` | Code 0 (un classement d'`using` corrigé dans les deux `MauiProgram` au premier passage) |
| `pwsh Healthy.Mobile/scripts/generate-api.ps1` puis comparaison au dossier versionné | Aucun écart (le dossier n'est pas encore indexé : comparaison avec une copie de référence ; `git diff --exit-code` n'est exécuté que par la CI) |
| `dotnet build healthy.slnx` | Réussi, 0 avertissement, **n'exige pas MAUI** et n'inclut pas `Healthy.Mobile` |

## Avancement Task 10 : CI mobile (D11, D12, D14)

### Livré

| Fichier | Changement |
| --- | --- |
| `.github/workflows/ci.yml` | Job **`mobile`** (Ubuntu, `contents: read`, `persist-credentials: false`, 45 min) : `setup-dotnet` par `global.json`, cache NuGet, JDK 21 (préinstallé sur l'image : `JAVA_HOME` repris de `JAVA_HOME_21_X64`, **aucune action `setup-java` ajoutée**), `dotnet workload install maui-android --version 10.0.404` (ensemble de charges de travail du poste ; `Microsoft.NET.Workloads.10.0.400` 10.404.0 existe sur NuGet), contrôle du client généré (`generate-api.sh`, `git diff --exit-code` et `git status --porcelain` vide sur le dossier), tests de Core avec couverture, `check-coverage.sh "Mobile.Core"`, tests d'architecture, `dotnet format --verify-no-changes`, `-t:InstallAndroidDependencies -p:AndroidSdkDirectory=$ANDROID_HOME -p:AcceptAndroidSDKLicenses=True` (plateforme et build-tools requis par MAUI), construction Release des deux APK, **taille dans `$GITHUB_STEP_SUMMARY` avec `::warning::` au-delà de 40 Mo** (1 Mo = 1 000 000 octets), APK en artefact `apk-release` (rétention 7 jours). Actions : `checkout`, `setup-dotnet`, `cache` et `upload-artifact` **aux mêmes SHA** que les autres jobs, aucune nouvelle action |
| `.github/workflows/mobile-ios.yml` (nouveau) | Job **`mobile-ios`** (`macos-latest`, puis `macos-26` par REV-10-006 ; 60 min, `permissions: contents: read`, `persist-credentials: false`) : `workflow_dispatch` et `schedule` hebdomadaire (lundi 05:00 UTC), `dotnet workload install maui-ios --version 10.0.401` (abaissé par REV-10-006 : voir plus bas), sélection de Xcode 26.6, construction des deux applications `-f net10.0-ios -p:HealthyMobileAndroid=false -p:HealthyMobileIos=true -p:RuntimeIdentifier=iossimulator-arm64 -p:EnableCodeSigning=false` (sans signature) |
| `.github/coverage-thresholds.json` | Clé `Mobile.Core` : **96** |
| `.github/scripts/check-coverage.sh` | Le filtre de fichiers de ReportGenerator excluait `*Api*Generated*` (client Kiota) pour toutes les solutions ; **remplacé par la revue (REV-10-008)** : variable `COVERAGE_FILE_FILTERS` (défaut `-*Migrations*`), fixée au client Kiota dans le seul job `mobile` |
| `.github/dependabot.yml` | Entrée NuGet pour `/Healthy.Mobile` (même cadence hebdomadaire, même préfixe de commit, même groupe `minor-and-patch`) ; l'entrée NuGet racine couvre déjà `Directory.Packages.props` et `.config/dotnet-tools.json` (outil Kiota compris, format pris en charge par Dependabot) ; la revue (REV-10-009) y ajoute `ignore` de `Microsoft.Maui.Controls` (deux entrées NuGet), `npm` `/Healthy.DesignSystem` et `pip` `/Healthy.DesignSystem/scripts` |

### Précisions des décisions

- **D12 : fichier séparé.** Les déclencheurs de `ci.yml` s'appliquent à tout le fichier (PR, push) : un job `schedule` ou `workflow_dispatch` seul y serait impossible. `mobile-ios` est donc dans **`.github/workflows/mobile-ios.yml`**, hors des checks obligatoires.
- **D14 : seuil `Mobile.Core` = 96** : couverture de lignes mesurée **96,7 %** (181 lignes couvertes sur 187 mesurables, branches 80,8 %), client généré exclu, arrondie à l'entier inférieur. Le nom de clé `Mobile.Core` donne le préfixe d'assemblies `Healthy.Mobile.Core` par défaut du script (pas de variable d'environnement). Mesure faite avec `dotnet test --collect:"XPlat Code Coverage"` puis le même `reportgenerator` et les mêmes filtres que le script (`jq` n'existe pas sur le poste : le script complet n'a pas été exécuté localement, la CI l'exécutera).
- **`code-security.yml`** : aucun chemin à adapter (pas de liste de chemins).
- **Audit NuGet** : corrigé par la revue de fin d'itération (REV-10-001) : étape « NuGet audit (Healthy.Mobile) » du job `mobile`, après l'installation de la charge de travail ; voir « Corrections de la revue de fin d'itération ».

### Step 3 : mutation CT-10-008, volet mobile

Mutation : dans `docs/api-reference/openapi.yaml`, ligne 54, le paramètre de requête `specialty` renommé `specialtyX` (opération de recherche de l'annuaire). `pwsh Healthy.Mobile/scripts/generate-api.ps1` : **2 fichiers diffèrent** de la version de référence (`Api/V1/DirectoryNamespace/Search/SearchRequestBuilder.cs` et `kiota-lock.json`) : le contrôle `git diff --exit-code` de l'étape « Check generated API client » échouera donc (`diff -rq` code 1 ; une fois le client indexé, c'est `git diff` qui le constate). Mutation **retirée** (`git checkout` du contrat) : `git diff --exit-code -- docs/api-reference/openapi.yaml` code 0, régénération identique à la référence (code 0).

### Step 4 : vérification

`git grep -nE "uses: [^@]+@(v[0-9]|main|master)" -- .github/workflows` : **vide** (et `mobile-ios.yml`, non suivi par git, vérifié par `grep` : vide). Syntaxe YAML de `ci.yml`, `mobile-ios.yml` et `dependabot.yml` vérifiée par `js-yaml` (huit jobs dans `ci.yml`). **Non validables localement** : les jobs `mobile` (runner Ubuntu : installation de la charge de travail, des dépendances Android) et `mobile-ios` (macOS) ; ils sont à constater sur la PR ; le premier déclenchement manuel de `mobile-ios.yml` est à faire par l'utilisateur (CT-10-012).

## Avancement Task 11 : documentation, campagne et clôture

### Step 1 : documentation alignée

`CLAUDE.md` (commandes `Healthy.Web` et `Healthy.Mobile`, prérequis MAUI, convention « clients générés versionnés et contrôlés », noms de jobs et `mobile-ios.yml`), `README.md` (arborescence, prérequis, section `Healthy.Mobile`), `docs/CHAINE_CI_CD.md` (schéma, jobs `web`, `design-system`, `mobile`, `mobile-ios`, déclencheurs, seuil `Mobile.Core`, checks à déclarer), `docs/adr/0003-charte-graphique-et-jetons-de-design.md` (« Suite » : points 2 à 4 faits), `Healthy.DesignSystem/README.md` (intégration MAUI réelle, fusion au niveau de l'application, XAML compilés), `docs/cadrage/HEALTHY-Guide-Conception-Technique.md` (B.1, B.2, C.1 à C.3 : écarts réels seulement : migration à l'itération 10, alias `shared/*`, client versionné, structure `src/` et `tests/`, liaison et non copie, Kiota, ViewModels dans Core, règles d'architecture), `Healthy.Mobile/README.md`. `docs/FRONTEND_ARCHITECTURE.md` et `docs/SECURITE.md` : déjà alignés aux Tasks 4 à 8, aucune mention mobile à ajouter.

### Step 2 : campagne de recette

Cahier `docs/realisation/recette/iteration-10.md` mis à jour : statuts, pas-à-pas des cas manuels (CT-10-001, 002, 005, 006, 010, 011, 012) précisés pour l'utilisateur (commandes `adb`, activité de lancement, référence indicative sur l'émulateur), synthèse de campagne. **Aucun cas manuel n'est déclaré joué.** Cas automatisés constatés en **local** (« OK (local) ») : CT-10-003, 004, 007, 008 (web et mobile, mutations jouées), 009 ; la CI de la PR reste à constater.

### Step 3 : état constaté, limites, décision de sortie

## État constaté

| Élément | Constat au 04/12/2026 |
| --- | --- |
| Back-office | Dans `Healthy.Web/projects/backoffice` (historique conservé), charte Vitalité, 176 tests (au lieu de 174 : +2 de la correction de la langue ; 135 autres tests sont dans `shared`) |
| Web | `shared` 135, `backoffice` 176, `patient-web` 10, `pro-portal` 11 tests verts (**332** au total) ; couverture lignes / branches 93,1 / 90, 87,7 / 75,36, 91,3 / 100, 91,3 / 100, seuils relevés au plancher des mesures (93/90, 87/75, 91/100, 91/100) ; lint propre, builds de production, aucune couleur en dur |
| Clients générés | Angular (`ng-openapi-gen`, 79 opérations) et .NET (Kiota 1.39.0, 79 opérations), versionnés, régénération sans écart, mutations jouées et retirées |
| Mobile | `Healthy.Mobile.Core.Tests` 41 tests, `Healthy.Mobile.ArchitectureTests` 11 tests, couverture de Core 96,7 % (seuil 96), 0 avertissement de compilation, `dotnet format` propre ; APK Release Patient de **30 705 411** et Pro de **31 011 477** octets (soit 30,7 et 31,0 Mo) (budget 40 Mo) ; installés et lancés sur émulateur (clair, sombre, français, anglais) |
| Non-régression | `dotnet build healthy.slnx` réussi sans MAUI ; `Healthy.Shared` : tests hors intégration verts (513 tests), `dotnet format` propre ; aucune modification du back-end, du compose ni de `Healthy.Web` dans ce lot, donc pas de pile complète sous WSL ni de tests web relancés |
| CI | Jobs `web`, `design-system` (itération 10, Tasks 3 et 4), `mobile` et `mobile-ios` (Tasks 10) écrits ; **résultats de la PR à constater** |

## Limites restantes

1. **Mesure sur appareil réel** (CT-10-011) : faite le 07/12/2026 et budgets tenus (détail dans la section « Recette » en fin de note), mais sur un appareil de **milieu de gamme** (Xiaomi Poco X3 NFC, 2020, 5,5 Gio de mémoire vive), seul disponible. Les valeurs sont probablement optimistes par rapport à la cible d'entrée de gamme : la mesure est à refaire sur un appareil de 2 à 3 Go de mémoire vive avant l'itération 19, où le budget devient bloquant. Script : `Healthy.Mobile/scripts/measure-android.ps1`.
2. **Premier déclenchement du job iOS** (CT-10-012, **non joué : reporté par l'utilisateur le 07/12/2026**, repris au plan de l'itération 11) : `mobile-ios.yml` n'a jamais tourné (pas de Mac). Après la décision de l'utilisateur du 04/12/2026, l'ensemble iOS est **10.0.401** (.NET for iOS 26.5.10318, Xcode 26.6 présent sur `macos-26`) et non 10.0.404 (Xcode 27.2, absent des images) ; compatibilité avec `Microsoft.Maui.Controls` 10.0.110 établie par les paquets (minimum 10.0.0), **mais association jamais construite** : à constater au premier déclenchement. Les ensembles iOS et Android diffèrent jusqu'à ce qu'une image porte Xcode 27.2 (README de `Healthy.Mobile`). Les fichiers de `Platforms/iOS` (gabarit du SDK) et l'absence de signature restent à vérifier ; `maui-ios` pourrait exiger l'installation du manifeste Android pour la restauration si `HealthyMobileAndroid=false` ne suffit pas.
3. **Job `mobile` non vérifié sur Ubuntu** : installation de la charge de travail épinglée (`--version 10.0.404`), JDK 21 de l'image, cible `InstallAndroidDependencies` (plateforme 36 et build-tools) : à constater sur la PR ; une échéance de 45 minutes est prévue (construction de deux APK en environ 3 minutes chacune sur le poste).
4. **Captures « avant » du back-office** (CT-10-002) : les captures de référence « avant » le thème Vitalité n'ont pas été prises avant la migration (limite des points d'arrêt 1 et 2) ; la comparaison visuelle se fait sur les captures « après ».
5. **Barre latérale claire en mode sombre** du back-office : limite constatée à la Task 6, non traitée.
6. **Seuils sur peu de lignes** : `Mobile.Core` (187 lignes mesurables) et les seuils de `patient-web` et `pro-portal` (squelettes) reposent sur un petit nombre de lignes, donc volatils ; le cliquet est à relever au fil des itérations.
7. **Checks obligatoires de `develop`** à mettre à jour par l'utilisateur après la fusion : ajouter `web` (ex-`frontend`), `design-system` et `mobile` ; ne pas rendre `mobile-ios` obligatoire.
8. **Audit des dépendances** : traité (REV-10-001) : le job `mobile` audite la solution `Healthy.Mobile` après l'installation de la charge de travail (rapport `nuget-Mobile`, `check-audit.sh`) ; non constaté sur la CI avant la PR.
9. **Signature des APK** : les APK sont signés avec la clé de débogage ; ni signature de publication ni stores (itération 20).
10. **Application Pro sur tablette** (guide C.1) : non traité (mise en page téléphone uniquement).
11. **Authentification et appels d'API** : hors périmètre (itération 11) ; `HealthyApiOptions` et le client sont testés mais pas encore branchés à un écran ; la configuration d'exécution de l'URL de la Gateway (fichier de configuration embarqué) reste à fournir quand un écran appellera l'API.
12. **Mobile : réseau** (REV-10-013, écarté, reporté au plan de l'itération 11) : l'URL de développement `http://10.0.2.2:5160` est en clair (Android 9 et plus la refuse sans configuration de sécurité réseau limitée à `10.0.2.2` en Debug, jamais en Release) et `HealthyApiClientFactory` crée un `HttpClient` à chaque appel (une instance unique ou `IHttpClientFactory` est attendue). Sans effet tant qu'aucun écran n'appelle l'API.
13. **Couleur de l'icône et de l'écran de démarrage** : `HyBrandPrimary` est la valeur du thème clair (`color.primary.default`) ; un jeton de marque distinct serait à introduire si la marque cessait de suivre le primaire (modification de `tokens/`, hors de cette correction).

## Décision de sortie (proposée, à valider par l'utilisateur)

**Proposition** : l'itération 10 peut être close quand (1) l'utilisateur a joué les cas manuels de la campagne (CT-10-001, 002, 005, 006, 010, 011, 012), CT-10-011 étant consigné même si le budget est dépassé, (2) la CI de la PR est verte (`backend`, `integration`, `web`, `design-system`, `mobile`, `quality`, `audit`, `e2e`, `semgrep`, `gitleaks`), (3) le job `mobile-ios` a réussi à son premier déclenchement manuel, ou son échec est consigné comme limite avec une correction planifiée. Les critères d'acceptation 1 à 8 du plan sont remplis en local ; les critères 4 (CI), 5 (iOS) et 8 (CI verte) attendent ces constats. **Step 4 de la Task 11 (CI de la PR verte) : non coché**, il revient à l'utilisateur après la PR. L'itération 11 (identité) pourra alors démarrer : elle s'appuiera sur `shared/auth`, `shared/establishment`, les squelettes web et mobiles et les clients générés. Cette décision reste **à valider par l'utilisateur** ; aucune clôture n'est déclarée ici. **Après la revue de fin d'itération** : les points REV-10-001 à 012 et 014 sont corrigés (voir « Corrections de la revue de fin d'itération ») ; la condition (3) tient compte de la limite 2 (ensemble iOS abaissé à 10.0.401 : Xcode 27.2, exigé par 10.0.404, est absent des images `macos-26`), et le report de REV-10-013 à l'itération 11 est la limite 12.

**Recette du 07/12/2026** (ajout après la décision proposée ci-dessus) :
- l'utilisateur a joué les cas manuels et **prononcé la recette OK** : CT-10-001, 002, 005, 006, 010 et 011 sont OK ;
- l'anomalie ANO-10-001 (icône Seneya absente des onglets) a été corrigée puis vérifiée ;
- CT-10-011 a été mesuré sur un appareil de milieu de gamme (limite 1) ;
- CT-10-012 n'a **pas été joué** : le premier déclenchement de `mobile-ios.yml` est reporté par l'utilisateur et repris au plan de l'itération 11. Le job n'est pas obligatoire (D12) : la condition (3) est donc traitée comme une limite planifiée (limite 2).

Corrections apportées pendant la CI de la PR (voir les sections « Correction : … » plus bas) :
- tests d'architecture mobile sous Linux ;
- course au démarrage de PostgreSQL (`e2e`) ;
- configuration `development` des squelettes web ;
- test lié au temps de `Healthy.Shared`.

**Clôture (07/12/2026)** : la CI de la PR est verte, constatée par l'utilisateur (condition 2, Step 4 de la Task 11 coché). **L'itération 10 est close.** Reprises à l'itération 11 : REV-10-013 (HTTP en clair sur Android, limite 12) et le premier déclenchement de `mobile-ios.yml` (CT-10-012, limite 2). Avant l'itération 19 : mesure CT-10-011 à refaire sur un appareil d'entrée de gamme (limite 1).

## Validations du point d'arrêt 4

| Commande | Résultat |
| --- | --- |
| `dotnet test Healthy.Mobile/tests/Healthy.Mobile.Core.Tests` | 39 verts |
| `dotnet test Healthy.Mobile/tests/Healthy.Mobile.ArchitectureTests` | 11 verts |
| `dotnet build Healthy.Mobile/src/Healthy.Mobile.Patient -f net10.0-android -c Release` et `...Pro` | Réussis, 0 avertissement ; APK 31 011 485 et 31 011 477 octets |
| `dotnet format Healthy.Mobile/Healthy.Mobile.slnx --verify-no-changes` | Code 0 |
| `pwsh Healthy.Mobile/scripts/generate-api.ps1` puis comparaison | Aucun écart |
| `dotnet build healthy.slnx` | Réussi, 0 avertissement ni erreur, sans MAUI |
| `git grep -nE "uses: [^@]+@(v[0-9]\|main\|master)" -- .github/workflows` | Vide |
| `dotnet test Healthy.Shared/Healthy.Shared.slnx --filter "Category!=Integration"` | Verts (Domain 60, Application 61, Architecture 65, Web 95, Infrastructure 232) |
| `dotnet format Healthy.Shared/Healthy.Shared.slnx --verify-no-changes` | Code 0 |

**Pile complète sous WSL** : **non nécessaire** : rien du back-end, du compose ni de `Healthy.Web` n'a changé dans ce lot (le contrat `openapi.yaml` est inchangé, mutation retirée). **Tests web non relancés** (aucun fichier de `Healthy.Web` modifié).

## Corrections de la revue de fin d'itération

Revue : `docs/realisation/revues/iteration-10-fin-revue-1.md` (REV-10-001 à REV-10-014 : 1 Majeur, 11 Mineur, 2 Remarque). Traités : REV-10-001 à REV-10-012 et la partie retenue de REV-10-014 (renommage des trois tests de `api.spec.ts` ; pas de test ESLint permanent, arbitrage du 04/12/2026) ; REV-10-013 écarté et reporté au plan de l'itération 11 (limite 12). Chaque correctif de code a commencé par un test rouge ou une mutation constatés avant le correctif. Aucun test supprimé ni affaibli, aucun seuil baissé.

| Constat | Statut | Ce qui a été fait |
| --- | --- | --- |
| REV-10-001 | Fait (correction 1) | Job `mobile` : après l'installation de la charge de travail, étape « NuGet audit (Healthy.Mobile) » (`dotnet restore`, `dotnet list … package --vulnerable --include-transitive --no-restore --format json > …/nuget-Mobile.json`, `check-audit.sh`). `dotnet list` local : aucune vulnérabilité (code 0). **Mutation** : `Newtonsoft.Json` 9.0.1 (`VersionOverride`) ajouté temporairement à `Healthy.Mobile.Core.csproj` : le rapport signale `GHSA-5crp-9r3c-p9vr` (High) et `check-audit.sh` rend le code 1 (`BLOCKING`) ; mutation retirée, code 0. `jq` absent du poste : `jq` 1.7.1 téléchargé **dans le dossier de travail temporaire seulement**, avec un enrobage qui retire les retours chariot de sa sortie Windows (sans cela `check-audit.sh` ne reconnaît pas la gravité) ; aucun changement de l'environnement global. `docs/CHAINE_CI_CD.md` (ligne `audit`) et limite 8 mises à jour. |
| REV-10-002 | Fait | Seuils d'`angular.json` portés au plancher des mesures : `backoffice` 87 / 75 (mesure 87,7 / 75,36), `shared` 93 / 90 (93,1 / 90), `patient-web` et `pro-portal` 91 / 100 (91,3 / 100 ; **100 % de branches** sans exception, arbitrage de l'utilisateur). Quatre `ng test --coverage` verts. **Mutation** : seuil de lignes de `patient-web` à 92 : `ERROR: Coverage for lines (91.3%) does not meet global threshold (92%)` ; retirée. Consigné dans le tableau « Couverture (D14) » de la Task 8 et dans `docs/CHAINE_CI_CD.md`. |
| REV-10-003 | Fait | `check-hardcoded-colors.sh` lit aussi `.ts` (`styles` des composants), `.html`, `.xaml`, `.csproj`, `.props` (client généré, `node_modules`, `bin` et `obj` exclus), refuse `oklab(`, `oklch(`, `lab(`, `lch(`, `hwb(`, `color(` et une liste fermée de couleurs nommées en valeur de propriété ou en attribut XAML ; en-tête mis à jour. Appelé pour `Healthy.Mobile/src` dans le job `mobile` (aucune exception nécessaire après REV-10-004). **Mutations** (chacune code 1 avec l'occurrence, puis retirée, code 0) : `color: #123456` dans le `styles` de `breadcrumb.component.ts` ; `color: white` dans un `.scss` ; `TextColor="#FF0000"` dans `HomePage.xaml` ; en plus `oklch(0.5 0.1 100)` dans un `.scss`. Code 0 sur l'état livré (`Healthy.Web/projects` et `Healthy.Mobile/src`). |
| REV-10-004 | Fait, option A | `build.mjs` produit `dist/maui/HealthyBrand.props` (`HyBrandPrimary` = valeur de `color.primary.default` du thème clair, `#1E5C3A`) ; `Healthy.Mobile/build/Maui.props` l'importe ; les deux `.csproj` écrivent `Color="$(HyBrandPrimary)"`. **Défaut constaté avant** : `git grep -n "#1E5C3A" -- Healthy.Mobile` : 4 occurrences ; **après** : vide. `npm run build` puis `npm run check` (58/58) ; `dist/` régénéré : **seul `HealthyBrand.props` s'ajoute**, aucun autre fichier ne change hors fins de ligne (`git diff --ignore-space-at-eol --exit-code -- dist` : code 0 ; fins de ligne restaurées par `git checkout`). Builds Release Patient et Pro réussis, 0 avertissement ; la couleur résolue figure dans `mauisplash.inputs` (`Color=#1E5C3A`). README de la charte (sorties MAUI) et README mobile mis à jour. |
| REV-10-005 | Fait | `ErrorCatalogSyncTests` (`Healthy.Mobile.Core.Tests`, `Given_WebErrorCatalog_When_ComparedToResx_Then_SameKeysAndTexts`, fr et en) : compare le sous-arbre `errors` de `shared/i18n/assets/{fr,en}.json` (clés aplaties) aux `.resx` et refuse toute autre clé que `errors.common.unknown`. `errors.common.unauthenticated` ajouté (fr, en) au web et aux `.resx`. **Rouge** : ajouté d'abord au web : 2 échecs (fr, en) ; vert après les `.resx` (41 tests). **Mutation** : un mot de `en.json` modifié : échec nommant `errors.common.validation` ; retirée. |
| REV-10-006 | Fait (ensemble iOS abaissé) | `mobile-ios.yml` : image nommée `macos-26`, `dotnet workload install maui-ios --version 10.0.401`, étape `sudo xcode-select -s /Applications/Xcode_26.6.app`, affichage `xcodebuild -version`, `xcode-select -p`, `dotnet workload list`, commentaire (en anglais) expliquant la différence avec l'ensemble Android et la condition de réalignement. **Constat confirmé** : l'ensemble 10.0.404 exige bien Xcode 27.2 (.NET for iOS 27.2.10000, « Xcode 27.2 is required with this release », macOS 26.6 ou plus), absent de `macos-26` (Xcode 26.0.1 à 26.6, défaut 26.6) ; **décision de l'utilisateur du 04/12/2026 : abaisser la charge de travail iOS**. **Faits établis** (lecture directe des paquets) : ensembles `Microsoft.NET.Workloads.10.0.400` : 10.400.0 = iOS 26.5.10301, 10.400.1 = 26.5.10315, **10.401.0 = 26.5.10318**, 10.401.1 et 10.402.0 = 27.0.10722, 10.402.1 et 10.403.0 = 27.1.10018, 10.404.0 = 27.2.10000 ; manifeste MAUI 10.0.20 jusqu'à 10.401.0, 10.0.110 ensuite. Xcode exigé (notes de .NET for iOS) : 26.5.10318 = 26.6 (macOS 26.2 ou plus) ; 27.0.10722 = 27.0 ; 27.1.10018 = 27.1 ; 27.2.10000 = 27.2. Seuls 10.0.400.x et 10.0.401 portent un Xcode présent sur l'image ; 10.0.401 est le plus récent. **Compatibilité avec `Microsoft.Maui.Controls` 10.0.110** : le paquet cible `net10.0-ios26.0`, ne déclare aucune dépendance de charge de travail, et `Microsoft.Maui.Core.BundledVersions.targets` fixe `MauiMinimumSupportedWorkloadVersion` à 10.0.0 (contrôle MA003) : le manifeste MAUI 10.0.20 convient. **Risque résiduel** : l'association paquets 10.0.110 / pack de charge de travail 10.0.20 n'a pas été construite (pas de Mac), à constater au premier déclenchement (CT-10-012). **Dependabot** (REV-10-009) : inchangé, `Microsoft.Maui.Controls` reste ignoré ; la procédure du README mobile couvre désormais deux ensembles. Sources primaires (consultées le 04/12/2026) : notes de version de .NET for iOS (<https://github.com/dotnet/macios/releases>) ; README de l'image `macos-26` (<https://github.com/actions/runner-images/blob/main/images/macos/macos-26-arm64-Readme.md>) ; paquets NuGet `Microsoft.NET.Workloads.10.0.400` (<https://api.nuget.org/v3-flatcontainer/microsoft.net.workloads.10.0.400/index.json>, JSON de chaque ensemble) ; paquets `Microsoft.Maui.Controls` et `Microsoft.Maui.Core` 10.0.110 (<https://www.nuget.org/packages/Microsoft.Maui.Controls/10.0.110>, fichier `buildTransitive/Microsoft.Maui.Core.BundledVersions.targets`). |
| REV-10-007 | Fait | Job `mobile` : « Install Android SDK dependencies » déplacée juste après l'installation de la charge de travail (avant l'audit, le contrôle du client généré, `dotnet format` et les constructions) ; clé de cache propre `nuget-mobile-${{ runner.os }}-${{ hashFiles('Directory.Packages.props', 'Healthy.Mobile/**/*.csproj', 'Healthy.Mobile/build/*.props') }}` et `restore-keys` `nuget-mobile-${{ runner.os }}-`. Non vérifiable localement (aucune exécution du job) : à constater sur la PR (aucun `Could not load project` ni `XA5207` ; `Cache restored` à la seconde exécution). |
| REV-10-008 | Fait | `check-coverage.sh` : variable `COVERAGE_FILE_FILTERS` (défaut `-*Migrations*`), fixée à `-*Migrations*;-*Healthy.Mobile.Core*Api*Generated*` dans l'étape « Coverage threshold » du job `mobile` ; commentaire mis à jour. **Preuve** (`jq` absent, voir REV-10-001) : script lancé avec le `jq` du dossier temporaire : `Mobile.Core` **96,7 %** ≥ 96 avec le filtre du job (5,1 % sans lui, ce qui montre qu'il est nécessaire) ; fichier factice `Healthy.Patient/src/Healthy.Patient.Api/Generated/X.cs` dans un rapport Cobertura de test, `reportgenerator` aux mêmes arguments : ancien filtre `-*Migrations*;-*Api*Generated*` : 100 % sur 1 ligne (le fichier sort silencieusement de la mesure) ; filtre par défaut : **50 % sur 2 lignes** (compté). |
| REV-10-009 | Fait | `dependabot.yml` : `ignore` de `Microsoft.Maui.Controls` dans les deux entrées NuGet (commentaire renvoyant à la procédure), entrées `npm` `/Healthy.DesignSystem` et `pip` `/Healthy.DesignSystem/scripts`. YAML relu par PyYAML (8 entrées, `ignore` présents) ; l'onglet « Dependency graph » n'est pas consultable localement. Procédure de montée conjointe (paquet, `--version` des deux workflows, Xcode, prérequis) dans le README mobile. |
| REV-10-010 | Fait | `CLAUDE.md` (ligne 3), `docs/FRONTEND_ARCHITECTURE.md` (job `web`), README de la charte (points 1 à 3 de « Intégration dans Angular » : `postinstall`, chemins réels, suppression des `--hd-*` sans alias ; alias `MaterialSymbolsRounded`), `README.md` (lignes « Web » et « Mobile » de la table « Tests », seuils), `docs/CHAINE_CI_CD.md` (seuils des quatre projets web, `Mobile.Core`, audit, Dependabot, `mobile`, `mobile-ios`). Vérification : le `git grep` de la revue ne renvoie plus que des mentions historiques (ADR 0002, notes de l'itération 07 et de l'itération 10, `docs/cadrage/README.md` qui décrit l'état des itérations 00 à 08) ; aucune dans `CLAUDE.md`, `docs/*.md` courants ni le README de la charte. |
| REV-10-011 | Fait | « État constaté » (332 tests : 135 / 176 / 10 / 11 ; mobile 41 et 11 ; APK mesurés), écart 2 de la Task 8 marqué « remplacé par la décision du 04/12/2026 », tableau des décisions (statuts « livré (Task n) »), décompte du point d'arrêt 3, seuils de la Task 8 ; CT-10-001 du cahier réécrit (176 et 135 tests, aucun test supprimé, nouveaux seuils) ; CT-10-003, 009 et 012 complétés. |
| REV-10-012 | Fait | Les deux chemins retirés de la note (« dossier de travail temporaire neuf, hors du dépôt » ; `%LOCALAPPDATA%\Android\Sdk`). Le `git grep` des chemins absolus de profil utilisateur Windows sur `docs`, `Healthy.Mobile` et `Healthy.Web` est vide ; aucun identifiant d'utilisateur ni chemin de dossier temporaire dans les fichiers versionnés. |
| REV-10-013 | Reporté | Écarté par l'arbitrage de l'utilisateur ; reporté au plan de l'itération 11 (limite 12). |
| REV-10-014 | Fait (partie retenue) | Les trois tests de `api.spec.ts` renommés `Given_GatewayUrl_When_ConfigurationIsResolved_Then_RootUrlIsTheGatewayWithoutTrailingSlash`, `Given_SearchFilters_When_SearchDirectoryIsInvoked_Then_ItSendsAGetWithTheQueryParametersToTheGateway`, `Given_NoFilter_When_SearchDirectoryIsInvoked_Then_NoQueryParameterIsSent` ; `ng test shared` reste à 135. Pas de test ESLint permanent (règle prouvée par les mutations consignées aux Tasks 5 et 8). |

### Validations de la correction de la revue

| Commande | Résultat |
| --- | --- |
| `cd Healthy.DesignSystem && npm ci && npm run check` ; `git diff --ignore-space-at-eol --exit-code -- dist` | 58/58 conformes ; code 0 ; seul `dist/maui/HealthyBrand.props` s'ajoute (à indexer ; le contrôle strict `git diff --exit-code -- dist` s'exécute en CI après l'ajout du fichier) |
| `cd Healthy.Web && npm ci && npx ng build backoffice`, `patient-web`, `pro-portal` | 3 builds de production verts (initial 879,29 ko, 318,38 ko, 321,12 ko), aucun avertissement |
| `npx ng test shared`, `backoffice`, `patient-web`, `pro-portal` (`--watch=false --coverage`) | **135, 176, 10, 11 tests verts** (332) ; lignes / branches 93,1 / 90, 87,7 / 75,36, 91,3 / 100, 91,3 / 100 ; nouveaux seuils tenus |
| `npx ng lint` | Propre (4 projets) |
| `check-hardcoded-colors.sh Healthy.Web/projects` ; `… Healthy.Mobile/src` | Code 0 et 0 |
| `dotnet test` de `Healthy.Mobile.Core.Tests` ; de `Healthy.Mobile.ArchitectureTests` | **41** et **11** tests verts |
| `dotnet build` de `Healthy.Mobile.Patient` puis `Healthy.Mobile.Pro` (`-f net10.0-android -c Release`) | Réussis, 0 avertissement ; APK **30 705 411** (Patient) et **31 011 477** octets (Pro) |
| `dotnet format Healthy.Mobile/Healthy.Mobile.slnx --verify-no-changes` | Code 0 |
| `dotnet build healthy.slnx` | 0 avertissement, 0 erreur, sans charge de travail MAUI |
| `git grep` des actions non épinglées par SHA dans `.github/workflows` | Vide |

**Pile complète sous WSL** : non nécessaire : rien du back-end, du compose ni de `openapi.yaml` n'a changé. **Non vérifiables localement** : les jobs `mobile`, `mobile-ios` et le contrôle Dependabot (constat sur la PR). **Observation** : l'APK Patient mesure 30 705 411 octets (31 011 485 à la revue), soit 306 ko de moins, sans cause identifiée dans ce lot (la couleur de l'icône est inchangée) ; le budget de 40 Mo est tenu.

## Correction : tests d'architecture mobile sous Linux (CI de la PR, 07/12/2026)

**Constat** : au premier passage du job `mobile`, l'étape « Architecture tests » échoue sur 3 des 11 tests (`Given_UiProject_When_ReadingItsReferences_Then_OnlyCore` et les deux cas de `Given_ApplicationProject_When_ReadingItsReferences_Then_OnlyCoreAndUi`). Les noms lus valent `..\Healthy.Mobile.Core\Healthy.Mobile.Core` au lieu de `Healthy.Mobile.Core`. **Cause** : les `.csproj` écrivent les `ProjectReference` avec le séparateur Windows `\`, et sous Linux `Path.GetFileNameWithoutExtension` ne le reconnaît pas comme séparateur. Le défaut n'était pas visible sur le poste Windows. Effet de bord : sous Linux, `Given_ApplicationProject_When_ReadingItsReferences_Then_ItDoesNotReferenceTheOtherApplication` passait sans rien vérifier.

**Correctif** : nouvelle méthode `ProjectName`, qui normalise `\` en `/` avant d'extraire le nom. Nouveau test `Given_ProjectReferenceWithEitherSeparator_When_ExtractingTheName_Then_OnlyTheProjectName`, en deux cas : séparateur Windows et séparateur `/`.

**Preuves** :
- sous Linux (WSL, copie du dépôt), avec l'ancienne extraction : 4 échecs, les 3 de la CI et le nouveau test ;
- avec le correctif : 13 tests verts sous Linux et 13 sous Windows ;
- `dotnet format --verify-no-changes` : code 0.

Aucun test supprimé ni affaibli.

## Correction : course au démarrage de PostgreSQL (job `e2e` de la PR, 07/12/2026)

**Constat** : sur la PR, le job `e2e` échoue à l'étape `docker compose … up -d --build`, avec `service "migrations" didn't complete successfully: exit 1`. Les images se construisent, et PostgreSQL est déclaré `Healthy` dès son premier sondage.

**Cause** : le healthcheck `pg_isready -U postgres` interroge le socket Unix. Pendant `init.sh` (deux rôles, puis sept bases), l'image fait tourner un serveur temporaire qui n'écoute que sur ce socket. Le conteneur peut donc être déclaré sain avant que le vrai serveur accepte les connexions TCP. Compose lance alors `migrations`, qui se connecte à `postgres:5432` et échoue. La course existe depuis l'itération 09, quand `init.sh` s'est allongé ; aucun fichier de l'itération 10 ne touche `migrations` ni les scripts PostgreSQL.

**Preuve** : un conteneur jetable, `hs-pgrace-test`, a été lancé sous WSL avec la même image (même empreinte) et les mêmes scripts, sans port publié, sans volume nommé ni pile de l'utilisateur. Il a été sondé toutes les 0,2 s :
- d'abord `socket=up tcp=down` : c'est le serveur temporaire (`listening on Unix socket` seul) ;
- puis tout est indisponible pendant le redémarrage ;
- enfin `socket=up tcp=up`, environ 3 s plus tard, après `listening on IPv4 address "0.0.0.0"`.

**Correctif** (`docker-compose.yml`) :
- sondage TCP `pg_isready -h 127.0.0.1 -U …`, qui reste négatif pendant tout le serveur temporaire ;
- `start_period: 60s`, pour que les échecs pendant l'initialisation sur un runner lent ne rendent pas le conteneur `unhealthy`.

`docker compose -f docker-compose.yml -f docker-compose.full.yml config --quiet` : valide. La pile complète n'a pas été relancée localement, parce que les noms de conteneurs fixes (`healthy-postgres`…) entreraient en conflit avec la pile du poste. La preuve finale sera le job `e2e` de la PR.

## Correction : configuration `development` de `patient-web` et `pro-portal` (constat de l'utilisateur, 07/12/2026)

**Constat** : `ng serve patient-web` (et `pro-portal`) échoue avec `TS2724: '"./environment"' has no exported member named 'AppEnvironment'`. **Cause** : `environment.development.ts` importait ses types depuis `./environment`. Or la configuration `development` remplace `environment.ts` par `environment.development.ts` (`fileReplacements`) : le fichier s'importait donc lui-même. Le back-office évitait déjà ce piège grâce à un `environment.model.ts`. Le défaut était passé inaperçu parce que la CI ne construit que la configuration de production.

**Correctif** :
- dans les deux applications, les types (`AppEnvironment`, `RuntimeEnvironment`) passent dans `environment.model.ts`, comme pour le back-office ;
- `environment.ts` et `environment.development.ts` importent leurs types depuis ce fichier ;
- le job `web` construit aussi la configuration `development` des trois applications (étape « Development builds »), pour qu'un remplacement cassé échoue en CI.

Les autres erreurs signalées en même temps (`Cannot find module '@angular/core'`, `Cannot find name 'Set'`…) venaient d'un `node_modules` local incomplet, et non du code.

**Validations** (après `npm ci`) :
- `ng build --configuration development` : les trois applications passent.
- **Mutation** : l'ancien import a été rétabli dans `patient-web/…/environment.development.ts` ; `TS2724` réapparaît. L'import a ensuite été rétabli dans sa forme corrigée.
- Builds de production des trois applications : verts.
- `ng test patient-web` : 10 tests verts, avec couverture ; `ng test pro-portal` : 11 tests verts, avec couverture ; seuils tenus.
- `ng lint` : propre.
- `check-hardcoded-colors.sh projects` : code 0.

## Correction : icône Seneya des applications web (ANO-10-001, recette du 07/12/2026)

**Constat de recette** : le back-office, le portail pro et le portail patient n'affichent pas l'icône Seneya dans l'onglet du navigateur.

**Cause** : les trois `public/favicon.ico` sont l'icône Angular par défaut (empreinte SHA-256 identique `f9102be8…815f`, créée avec le Dashboard en mars 2026 puis copiée dans les deux squelettes). La charte prévoit pourtant `seneya-icone-app.svg` pour le favicon.

**Correctif** :
- chaque `index.html` déclare `seneya-icone-app.svg` (type `image/svg+xml`), publié en `assets/logos` par la copie `.design-system` existante ;
- les trois `favicon.ico` sont supprimés ;
- nouveau script `.github/scripts/check-web-favicon.sh` (étape « Check the Seneya favicon » du job `web`).

**Preuves** :
- **Rouge** : le script, lancé sur l'état d'avant, signale 6 erreurs (déclaration absente et `favicon.ico` présent, pour chaque application) et rend le code 1.
- **Vert** : code 0 après le correctif.
- Builds de production des trois applications : verts ; `dist/<app>/browser/assets/logos/seneya-icone-app.svg` est présent, `favicon.ico` absent.
- Aucune référence restante à `favicon` dans `Healthy.Web/projects`, l'E2E ni la configuration nginx.

## Correction : test lié au temps instable dans `Healthy.Shared` (job `backend` de la PR, 07/12/2026)

**Constat** : le job `backend` échoue sur `Given_HostStoppedDuringRequeueDelay_When_Forwarding_Then_DelayInterruptedAndNoStoppedConsumerCriticalLog` (`RabbitMQIntegrationEventConsumerHostTests`), avec `stopwatch.Elapsed should be less than 00:00:00.7 but was 00:00:00.768`. Aucun fichier de `Healthy.Shared` n'a changé dans l'itération 10 : il s'agit d'un test instable.

**Cause** : le test mesure la durée totale (pause de 100 ms, puis `StopAsync`, puis fin du transfert) et exige moins de 700 ms. Avec la collecte de couverture, le runner a pris 768 ms, alors que l'attente avait bien été interrompue.

**Correctif** : le seuil passe à 900 ms, avec un commentaire dans le test. **Justification de l'assouplissement** (règle 5 de `CLAUDE.md`) : sans interruption, l'attente seule dure `RequeueDelayOnCopyFailure` (1 s), donc le total dépasse 1000 ms ; le seuil de 900 ms détecte toujours une attente non interrompue. Rendre le test déterministe demanderait d'injecter un `TimeProvider` dans le code de production de `Healthy.Shared`, ce qui sort du périmètre de l'itération.

**Preuves** :
- **Mutation** : `Task.Delay(RequeueDelayOnCopyFailure)` sans le jeton d'arrêt fait échouer le test, à 1043 ms ; le code de production a ensuite été rétabli sans écart.
- La classe de tests passe 5 fois de suite (19 tests à chaque passage).
- `Healthy.Shared` hors intégration : 513 tests verts.
- `dotnet format --verify-no-changes` : code 0.

## Recette : CT-10-010 et CT-10-011 sur appareil réel (07/12/2026)

**Appareil** : Xiaomi M2007J20CG (`surya`, commercialisé sous le nom Poco X3 NFC, 2020), Android 12 (API 31), `MemTotal` de 5 765 072 ko, soit 5,5 Gio. C'est un appareil de **milieu de gamme**, pas d'entrée de gamme (voir la limite 1). Les applications ont été installées en Release et signées avec la clé de débogage.

**CT-10-010** : OK (joué par l'utilisateur). Les deux APK s'installent par `adb install -r` et affichent la charte. `adb` n'étant pas dans le PATH, le cahier indique désormais un alias de session (`Set-Alias adb "$env:ANDROID_HOME\platform-tools\adb.exe"`), sans rien modifier sur le poste.

**CT-10-011** : nouveau script `Healthy.Mobile/scripts/measure-android.ps1`, car les commandes manuelles du cahier étaient jugées confuses en recette. Il lit `adb` dans `ANDROID_HOME`, vérifie que l'écran est allumé et déverrouillé, puis pour chaque application :
- taille de l'APK ;
- 5 démarrages à froid (`am start -W -S`, `TotalTime`) ;
- `TOTAL PSS` de `dumpsys meminfo`.

Il ne fait jamais échouer un budget. Premier essai écran verrouillé : `LaunchState: UNKNOWN` sans `TotalTime`, d'où la vérification de l'écran ajoutée au script.

| Application | APK | Démarrage à froid, moyenne (min. à max.) | PSS | Budgets (40 Mo, 4 s, 200 Mo) |
| --- | --- | --- | --- | --- |
| Patient | 29,6 Mio | 1011 ms (983 à 1087) | 135,0 Mio | Tenus |
| Pro | 29,6 Mio | 1459 ms (994 à 3032) | 132,4 Mio | Tenus |

Les cinq mesures de Pro valent 1179, 1027, 994, 3032 et 1065 ms. La valeur de 3032 ms est isolée ; sans elle, la moyenne serait de 1066 ms. Les tailles en Mio correspondent aux 31,0 Mo (décimaux) constatés en local, environ 31 millions d'octets.
