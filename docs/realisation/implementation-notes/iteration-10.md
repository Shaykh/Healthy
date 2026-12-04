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
| D2 | Bibliothèques `projects/shared` consommées depuis les sources par alias `@healthy/shared/*`, règle ESLint `no-restricted-imports` | Plan |
| D3 | `hy.theme($density)` : `-1` et `compact` pour `backoffice` et `pro-portal`, `0` pour `patient-web` ; `--hd-*` remplacées par `--hy-*` ; icônes `material-symbols-rounded` ; mode sombre selon `prefers-color-scheme` | Plan |
| D4 | Aucune couleur en dur dans `Healthy.Web/projects` (`.github/scripts/check-hardcoded-colors.sh`) | Plan |
| D5 | Client Angular `ng-openapi-gen`, code généré versionné et contrôlé en CI (repli `@hey-api/openapi-ts`) | Plan ; code généré versionné (décision de l'utilisateur du 04/12/2026) |
| D6 | Client .NET Kiota, code généré versionné et contrôlé en CI (repli NSwag), `ApiProblem` | Plan ; code généré versionné (décision de l'utilisateur du 04/12/2026) |
| D7 | `Healthy.Mobile/Healthy.Mobile.slnx` hors de `healthy.slnx` (Core, UI, Patient, Pro, tests), Android API 26 minimum | Plan |
| D8 | Ressources de la charte liées par une cible MSBuild depuis `Healthy.DesignSystem` ; police Material Symbols Rounded ajoutée à `fonts/maui/` | Plan ; **police livrée (Task 3)** |
| D9 | Clés `errors.gateway.upstream_unavailable` et `errors.gateway.upstream_timeout` (`fr`, `en`) ; `.resx` côté mobile | Plan |
| D10 | `ActiveEstablishmentService` et `establishmentInterceptor` dans `shared/establishment`, branchés dans `pro-portal` seulement | Plan |
| D11 | Jobs CI : `frontend` devient `web`, `quality` et `audit` sur `Healthy.Web`, nouveaux `design-system`, `mobile` ; taille de l'APK en avertissement (budget 40 Mo, bloquant à l'itération 19) | Plan ; avertissement non bloquant (décision de l'utilisateur du 04/12/2026) ; **`web` et `design-system` livrés (Tasks 3 et 4)** |
| D12 | Job `mobile-ios` sur `macos-latest`, build non signé, `workflow_dispatch` et `schedule` hebdomadaire, non obligatoire sur les PR | Plan ; validé par l'utilisateur le 04/12/2026 |
| D13 | Seul le back-office a une image (`Healthy.Web/projects/backoffice/Dockerfile`, contexte racine) ; composant `images.yml`, service compose et image renommés `backoffice` ; ports de développement 4200, 4201, 4202 | Plan ; **livré (Task 4)** |
| D14 | Cliquet de couverture : `backoffice` garde 86 % et 73 % ; `shared`, `patient-web`, `pro-portal` et `Mobile.Core` reçoivent leur seuil à la création | Plan |

**Décisions de l'utilisateur du 04/12/2026** (déjà dans le plan, reportées ici) : job iOS manuel et hebdomadaire (D12) ; code généré versionné (D5, D6) ; taille de l'APK en avertissement (D11) ; prérequis MAUI (charge de travail, SDK Android, JDK) installés par l'utilisateur, appareil Android d'entrée de gamme fourni par l'utilisateur.

## Prérequis du poste

| Prérequis | Pour | Constat au 04/12/2026 |
| --- | --- | --- |
| Node.js 24 et npm | Web, `Healthy.DesignSystem` | Présent |
| Docker sous WSL, copie `~/hs-it` du dépôt | Pile complète, `Healthy.E2E` | Présent (voir « Validations du point d'arrêt 1 ») |
| Charge de travail `maui-android` (`dotnet workload install maui-android`), SDK Android, JDK, émulateur ou appareil | Tâches 9 à 11 (mobile) | **Absents** (`dotnet workload list` vide, SDK 10.0.403) ; à installer **par l'utilisateur** avant la Task 9 ; procédure à consigner dans le `README` de `Healthy.Mobile` |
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
| Tasks 5 à 11 | À faire |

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
- Téléchargement fait dans le dossier neuf `C:\Users\cdiaby\AppData\Local\Temp\claude\s\709699983677\scratchpad\font\`, puis copié.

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
