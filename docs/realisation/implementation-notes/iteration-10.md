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
| Task 5 : bibliothèques partagées | Steps 1 à 3 faits (voir « Avancement Task 5 ») |
| Task 6 : charte Vitalité du back-office | Steps 1 à 4 faits (voir « Avancement Task 6 ») ; **point d'arrêt 2 soumis à l'utilisateur** (revue visuelle) |
| Task 7 : client Angular généré | Steps 1 à 4 faits (voir « Avancement Task 7 ») |
| Task 8 : squelettes `patient-web` et `pro-portal` | Steps 1 à 3 faits (voir « Avancement Task 8 ») ; **point d'arrêt 3 soumis à l'utilisateur** |
| Tasks 9 à 11 | À faire |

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
| `patient-web` | 86,95 % (20/23) | 87,5 % (7/8) | **86 / 87** (valeur mesurée arrondie à l'entier inférieur) |
| `pro-portal` | 86,95 % (20/23) | 87,5 % (7/8) | **86 / 87** |
| `backoffice` | 86,23 % | 73,42 % | 86 / 73 (inchangés) |
| `shared` | 93,1 % (216/232) | 90 % (126/140) | 92 / 90 (inchangés) |

### Écarts (Task 8)

1. **Tests écrits en même temps que le code** (le plan demande des tests rouges d'abord) : les squelettes sont mécaniques ; les tests ont été exécutés verts après coup, et la mutation de la règle d'import prouve qu'ils ne sont pas triviaux uniquement pour ESLint ; le test d'enregistrement d'intercepteur a été vérifié en lisant les deux variantes (présence ou absence de l'en-tête).
2. **Langue par défaut** : `provideAppTransloco()` a `defaultLang: 'en'` (partagé avec le back-office) ; les deux applications démarrent donc en anglais tant que l'utilisateur n'a pas choisi `fr` (choix mémorisé). Une détection de la langue du navigateur ou un défaut français relèverait d'une décision à prendre (non traité).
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

**Décompte des tests web** : avant le lot 306 (`shared` 132 et `backoffice` 174) ; après **326** (`shared` 135, `backoffice` 174, `patient-web` 8, `pro-portal` 9).

**Pile complète sous WSL** : **non nécessaire** : le `Dockerfile` du back-office, `docker-compose*.yml` et le code du back-office n'ont pas changé (seuls `angular.json` et `package.json` du workspace sont modifiés, par ajout de projets et d'une devDependency ; `npm ci` fonctionne sur le lockfile mis à jour). Aucun processus ni conteneur laissé en arrière-plan.
