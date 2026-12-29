# Chaîne CI/CD de Healthy

Description de la chaîne d'intégration et de livraison continues (itération 06). La livraison **s'arrête au registre d'images** : aucun déploiement vers un environnement n'est défini (décision du 19/11/2026). Les décisions citées (D1 à D37) sont celles de [la note de réalisation](realisation/implementation-notes/iteration-06.md) et du [plan de l'itération 06](../planning/iteration-06-industrialisation.md).

Contexte du dépôt : GitHub, dépôt **privé sans GitHub Advanced Security** (D10) : CodeQL, secret scanning, code scanning (SARIF) et attestations d'artefacts GitHub ne sont pas disponibles. Les équivalents retenus sont indiqués ci-dessous.

## Schéma de la chaîne

```mermaid
flowchart LR
  subgraph PR["Pull request vers develop ou main"]
    ci["ci.yml : backend (x11), integration, web, design-system, mobile, quality, audit, e2e"]
    cs["code-security.yml : semgrep, gitleaks"]
    imgpr["images.yml : scan (x11), sans publication"]
  end
  subgraph DEV["Push sur develop"]
    cid["ci.yml"]
    imgdev["images.yml : scan puis publish (x11)"]
  end
  subgraph REL["Tag vX.Y.Z sur un commit de main"]
    ver["release.yml : verify"]
    imgrel["images.yml (workflow_call) : scan puis publish (x11)"]
    gh["release.yml : GitHub Release"]
  end
  PR --> DEV
  DEV -->|"PR develop vers main (CHANGELOG.md venu de release/vX.Y.Z)"| REL
  ver --> imgrel --> gh
  imgdev --> ghcr[("GHCR : ghcr.io/shaykh/healthy-*")]
  imgrel --> ghcr
  sched["Chaque lundi 05:00 UTC"] --> cs
```

## Déclencheurs

| Workflow | Déclencheurs | Rôle |
| --- | --- | --- |
| `ci.yml` | PR vers `develop` et `main` ; `push` sur `develop` ; `workflow_dispatch` | Build, tests, qualité, audit, E2E |
| `mobile-ios.yml` | `workflow_dispatch` ; chaque lundi 05:00 UTC (`schedule`) ; **jamais sur les PR** | Compilation iOS non signée des deux applications MAUI (D12) |
| `code-security.yml` | PR vers `develop` et `main` ; chaque lundi 05:00 UTC ; `workflow_dispatch` | Analyse statique (Semgrep CE) et recherche de secrets (gitleaks) |
| `images.yml` | PR vers `develop` et `main` touchant le code ou les Dockerfiles ; `push` sur `develop` ; `workflow_call` | Construction, scan Trivy, publication des 9 images |
| `release.yml` | `push` d'un tag `v*.*.*` | Vérifications, images versionnées, GitHub Release |
| Dependabot (`.github/dependabot.yml`) | Hebdomadaire | **Mises à jour de version suspendues depuis le 08/12/2026** (`open-pull-requests-limit: 0` sur chaque entrée) : seules les PR de sécurité sont ouvertes. Entrées conservées : PR de mises à jour (NuGet, npm dont `Healthy.DesignSystem`, pip pour le script de police, GitHub Actions, Docker, docker-compose) ; `Microsoft.Maui.Controls` est ignoré (monté à la main avec l'ensemble de charges de travail et Xcode : [README de Healthy.Mobile](../Healthy.Mobile/README.md)) |

Tous les workflows ont `permissions: contents: read` au niveau racine et déclarent leurs permissions **par job** (D14) ; aucun n'utilise `pull_request_target` ni n'expose de secret aux PR. Toutes les actions sont épinglées par **SHA de commit complet** (version en commentaire) et suivies par Dependabot (mises à jour de version suspendues : voir [Pull requests Dependabot](#pull-requests-dependabot)).

## Jobs et checks

| Check | Workflow | Contrôle | Bloquant |
| --- | --- | --- | --- |
| `changes` | `ci.yml` | Détection des jobs concernés par les fichiers modifiés de la PR (`.github/scripts/detect-changes.sh`, précédé de son test `test-detect-changes.sh`) ; tous les jobs sur `push` et `workflow_dispatch` | Oui |
| `backend (<solution>)` x11 | `ci.yml` | `dotnet test` hors intégration, couverture de lignes, seuil par solution | Oui |
| `integration` | `ci.yml` | Synthèse des groupes `integration (<groupe>)` joués en parallèle (job `integration-tests`, 11 solutions, Testcontainers) : `platform` (Shared, Compliance), `accounts` (Patient, Staff), `booking` (Appointment, Payment), `services` (Directory, Notification, Billing, Inventory, MedicalRecords). Groupes définis par `INTEGRATION_GROUPS` dans `detect-changes.sh` ; un projet `*.IntegrationTests` sans groupe fait échouer `changes`. Seul `integration` est à déclarer obligatoire : les noms des groupes varient selon les fichiers modifiés | Oui (tests) ; couverture publiée par groupe, non bloquante |
| `web` (ex-`frontend`, itération 10) | `ci.yml` | Workspace `Healthy.Web` : contrôle du client Angular généré, `ng build` et `ng test` des quatre projets (`shared`, `backoffice`, `patient-web`, `pro-portal`) avec seuils de couverture, `ng lint`, script des couleurs en dur | Oui |
| `design-system` (itération 10) | `ci.yml` | `npm ci`, `npm run check` (58 paires de contraste) puis `git diff --exit-code -- dist` dans `Healthy.DesignSystem` : `dist/` à jour | Oui |
| `keycloak` (itération 11, D15) | `ci.yml` (Ubuntu) | Authenticator « OTP SMS » de `Healthy.Keycloak/healthy-keycloak-sms-otp` : JDK 21, cache `~/.m2`, `./mvnw -B verify` (tests JUnit et test d'intégration Testcontainers avec l'image Keycloak épinglée et le fournisseur chargé : inscription par OTP, essais, limite d'envois, absence de code dans les journaux, claims et audience, TOTP) ; rapports en artefact. Entrée Dependabot `maven` (les artefacts `org.keycloak:*` sont ignorés : leur version suit celle de l'image) | Oui (à déclarer par le propriétaire après la fusion de l'itération 11) |
| `mobile` (itération 10) | `ci.yml` (Ubuntu) | Charge de travail `maui-android` (ensemble 10.0.404), dépendances Android, **audit NuGet de la solution**, script des couleurs en dur sur `Healthy.Mobile/src`, contrôle du client .NET généré (Kiota : régénération puis `git diff --exit-code` et `git status --porcelain`), tests de `Healthy.Mobile.Core` avec seuil de couverture (`Mobile.Core`), tests d'architecture, `dotnet format --verify-no-changes`, construction Release des deux APK, **contrôle du trafic en clair (itération 11, D14 : aucun APK Release ne contient `network_security_config` ni ne référence `networkSecurityConfig` ou `usesCleartextTraffic`, lus par `aapt2`)** ; **taille des APK dans le résumé du job, avertissement au-delà de 40 Mo (non bloquant jusqu'à l'itération 19)** ; APK en artefacts (7 jours) | Oui |
| `mobile-ios` (itération 10, D12) | `mobile-ios.yml` (macOS) | Construction **non signée** des deux applications pour le simulateur iOS (`maui-ios` ensemble **10.0.401** = .NET for iOS 26.5.10318, Xcode **26.6** sélectionné sur l'image nommée `macos-26` ; l'ensemble Android reste 10.0.404, dont le .NET for iOS exige Xcode 27.2, absent des images ; versions de Xcode et des charges de travail affichées ; premier déclenchement à constater) ; déclenchement manuel (`workflow_dispatch`) et hebdomadaire (`schedule`, lundi 05:00 UTC) ; fichier séparé de `ci.yml` car ses déclencheurs s'appliquent à tout le fichier | **Non** (minutes macOS facturées dix fois sur un dépôt privé ; signature à décider avant l'itération 20) |
| `quality` | `ci.yml` | `dotnet format --verify-no-changes` (solutions concernées, parmi 10) et `ng lint` (si `Healthy.Web` est concerné) | Oui |
| `audit` | `ci.yml` | Vulnérabilités NuGet et npm de niveau High ou Critical, hors exceptions datées. Les dépendances de `Healthy.Mobile` (Kiota, CommunityToolkit.Mvvm, MAUI) sont auditées **dans le job `mobile`** (rapport `nuget-Mobile.json`, même script `check-audit.sh`), car leur restauration exige la charge de travail MAUI | Oui |
| `e2e` | `ci.yml` | Pile complète (`docker compose` « full », mode Keycloak, D32 ; image Keycloak construite avec le fournisseur, **deux realms** `patients` et `professionals` importés) puis `Healthy.E2E` ; l'étape de démarrage pose `HEALTHY_PAYMENT_HOLD_MINUTES=2` et `HEALTHY_SIMULATOR_LATE_SUCCESS_SECONDS=210` (défauts de la pile : 15 et 960) pour le paiement tardif, comme `ci-local-wsl.sh` | Oui |
| `semgrep` | `code-security.yml` | Image `semgrep/semgrep` épinglée par digest, règles `p/default`, échec sur `ERROR` ; SARIF en artefact | Oui |
| `gitleaks` | `code-security.yml` | Binaire à version fixe et somme SHA-256 vérifiée, historique complet, `.gitleaks.toml` | Oui |
| `scan (<composant>)` x11 | `images.yml` | Construction locale puis Trivy (`CRITICAL`, `HIGH`, `--ignore-unfixed`) ; SARIF en artefact | Oui : signale l'image vulnérable (chaque `publish` refait son propre scan bloquant) |
| `publish (<composant>)` x11 | `images.yml` | Publication GHCR avec provenance et SBOM, vérifiées par le job | Oui |

**Checks à rendre obligatoires** sur `develop` et `main` (si le plan GitHub le permet) : `changes` (à déclarer par le propriétaire du dépôt : sans lui, un échec de la détection laisserait passer la PR, les jobs sautés comptant comme réussis), `backend`, `integration`, `web`, `design-system`, `mobile`, `keycloak`, `quality`, `audit`, `e2e`, `semgrep`, `gitleaks` (les checks `web`, `design-system` et `mobile` ont été à déclarer après l'itération 10 ; le nouveau check **`keycloak`** est à déclarer par le propriétaire du dépôt après la fusion de l'itération 11). Le workflow `images` n'est pas dans la liste (jobs conditionnels par chemins et coûteux en minutes) mais ses échecs doivent être traités avant la fusion.

### Déclenchement selon les fichiers modifiés

Sur une pull request, le job `changes` compare le commit de fusion à son premier parent (`git diff --name-only HEAD^1 HEAD`), puis `detect-changes.sh` décide quels jobs lancer. Sur `push` (develop) et `workflow_dispatch`, tous les jobs sont lancés. Il n'y a pas d'action tierce de filtrage par chemins : seules les actions `actions/*` et `docker/*` sont admises.

| Fichiers modifiés | Jobs lancés |
| --- | --- |
| `Healthy.<Service>/**`, `Healthy.Gateway/**` | `backend (<solution>)`, étape d'intégration de la solution, `dotnet format` de la solution, `e2e` |
| `Healthy.Shared/**` | les 11 `backend`, `integration` complet, `e2e` (toutes les solutions référencent Shared) |
| `Directory.Build.props`, `Directory.Packages.props`, `global.json`, `.config/dotnet-tools.json`, `.editorconfig` | tout le .NET (`backend`, `integration`, `quality`, `mobile`, `e2e`) ; `audit` pour les versions et le SDK |
| `docs/api-reference/openapi.yaml` | les 11 `backend` (`ContractCoverageTests`), `web` et `mobile` (clients générés) |
| `docs/events/catalogue-evenements.md` | les 11 `backend` (tests des gestionnaires d'événements) |
| `Healthy.Web/**` | `web`, `ng lint` de `quality`, `e2e` (image du back-office) ; `audit` si `package.json` ou `package-lock.json` |
| `Healthy.DesignSystem/**` | `design-system`, `web`, `mobile`, `e2e` |
| `Healthy.Mobile/**` | `mobile` |
| `Healthy.Keycloak/**`, `docker/keycloak/**` | `keycloak`, `e2e` |
| `Healthy.E2E/**`, `docker/**`, `docker-compose*.yml`, `.dockerignore`, `.env.example` | `e2e` (et `dotnet format` de `Healthy.E2E`) |
| `*.csproj`, `.github/audit-exceptions.md`, `check-audit.sh` | `audit` (et `mobile`, qui audite Healthy.Mobile) |
| `.github/coverage-thresholds.json`, `check-coverage.sh`, scripts et liste des couleurs en dur, `check-web-favicon.sh` | les jobs qui les utilisent |
| `docs/**`, `planning/**`, `*.md`, autres workflows, `dependabot.yml`, `Healthy.Tools/**` | aucun (seul `changes` tourne) |
| `ci.yml`, `detect-changes.sh`, `test-detect-changes.sh`, **tout fichier sans règle** | tous les jobs (règle de prudence) |

- **Checks obligatoires** : un job sauté par sa condition rend le statut « réussi » au check obligatoire. Exception : un job en **matrice** sauté en entier publierait un check au nom non développé (`backend (${{ matrix.solution }})`) et les checks `backend (<solution>)` resteraient en attente. La matrice `backend` tourne donc toujours, et les étapes d'une solution non concernée sont sautées, avec une notice « No change affects… ».
- **Audit** : une PR qui ne touche pas aux dépendances ne relance pas `audit`. Une vulnérabilité publiée entre-temps sur une dépendance inchangée est détectée au `push` suivant sur `develop`, où tout tourne.
- **Ajouter une dépendance entre dossiers** (un test qui lit un fichier d'un autre dossier, un nouveau projet référencé) : ajouter la règle dans `detect-changes.sh` et le cas dans `test-detect-changes.sh`, dans le même lot.
- Les workflows `code-security.yml` (Semgrep, gitleaks) et `mobile-ios.yml` ne sont pas concernés ; `images.yml` garde son filtre `paths`.

Durée cible : PR complète hors `images` en moins de 20 minutes (D15) ; caches NuGet (clé sur `Directory.Packages.props` et les `.csproj` ; clé propre `nuget-mobile-…` pour le job `mobile`, dont les paquets MAUI et Android sont volumineux), npm et couches Docker (`type=gha`, une portée par composant).

**Cache des images dans `e2e`** (itération 17) : les images de la pile sont construites par `docker/bake-action` à partir des deux fichiers compose et d'une surcharge produite par `.github/scripts/e2e-bake-override.sh` (nom d'image attendu par compose, portée de cache du composant, `APK_REFRESH`), puis la pile démarre avec `--no-build`.

- **Lecture seule** : seul `images.yml` écrit le cache. Un service du compose et son composant dans `images.yml` portent le **même nom** ; un écart de nom ou un cache absent ne fait pas échouer le job, l'image est construite sans cache.
- `images.yml` et `ci.yml` démarrent ensemble : `e2e` profite surtout du cache du push précédent de la PR, ou de `develop`. Seules les couches dont les fichiers ont changé sont reconstruites ; une modification de `Healthy.Shared` reconstruit tous les services .NET.
- Référence avant le cache : 16 min 30, dont 10 min 10 de construction et de démarrage (28/12/2026, avant les tests de paiement).

## CI en local avant la PR

`scripts/ci-local/` rejoue sur le poste **tous** les checks de `ci.yml` et `code-security.yml`, avant la création d'une PR, pour éviter les allers-retours de CI (itération 12).

```bash
bash scripts/ci-local/ci-local.sh               # tout ; --no-wsl (sans Docker), --no-mobile (sans builds Android)
```

| Fichier | Rôle |
| --- | --- |
| `ci-local.sh` (Git Bash, Windows) | `changes` (test du script de détection), `backend` (11 solutions, couverture et seuils), `quality`, `web` (client généré, builds de production et `development`, tests avec couverture, lint, couleurs, favicon), `mobile` (client Kiota, tests et couverture, architecture, format, APK Release, trafic en clair), `audit` ; lance la passe WSL en parallèle |
| `ci-local-wsl.sh` (WSL, Docker) | `integration` (10 projets), `keycloak` (`./mvnw -B verify`), `e2e` (pile complète, projet compose `hy-ci` sans noms de conteneurs fixes, Redis sur 6390 si 6379 est pris), `gitleaks` (binaire à somme vérifiée) et `semgrep` (image épinglée) |
| `ci-local-checks.py` | Seuils de couverture et analyse d'audit **sans jq** (absent du poste), mêmes règles que `check-coverage.sh` et `check-audit.sh` |

- **Parallélisme** : audit, gitleaks, Semgrep et la passe WSL dès le départ ; tests unitaires .NET 3 solutions à la fois pendant les builds web ; intégration en deux couloirs (projets lourds ou sensibles au temps, projets légers) ; tests web seuls, jamais en même temps que les tests .NET (délai Vitest de 5 s dépassé sous charge, constaté à l'itération 12).
- **Sortie** : journaux et `summary.txt` dans `%TEMP%\ci-local-<horodatage>` (option `--out`), puis `RESULT: OK` ou `RESULT: KO`. Le script teste l'arbre de travail : le lancer sur l'état à pousser.
- **Alignement** : une évolution de `ci.yml` ou `code-security.yml` (job, step, version épinglée, seuil) se reporte dans `scripts/ci-local/` dans la même PR ; les règles de `ci-local-checks.py` suivent celles de `check-coverage.sh` et `check-audit.sh`.

## Seuils de couverture et règle du cliquet

- Seuils dans `.github/coverage-thresholds.json` : un entier par solution, égal à la valeur mesurée arrondie à l'entier inférieur (D7, D31). Le seuil porte sur la couverture de lignes **des tests unitaires** dans le job `backend`.
- **Cliquet** : un seuil ne baisse jamais. Une itération qui améliore la couverture relève le seuil de la solution concernée dans la même PR. Une baisse demande une justification écrite dans la note de l'itération.
- **Web (itération 07, D14 ; étendu à l'itération 10)** : seuils de couverture (lignes et branches) dans `Healthy.Web/angular.json` (cible `test`, `coverageThresholds` de chaque projet), égaux à la couverture mesurée sous Vitest (v8) arrondie à l'entier inférieur : `backoffice` 87 / 75, `shared` 93 / 90, `patient-web` 91 / 100, `pro-portal` 91 / 100 (hors `testing/**`, `environments/**` et `*.spec.ts`) ; le job `web` exécute `npx ng test <projet> --watch=false --coverage` pour les quatre projets, qui échoue sous le seuil. Même règle du cliquet ; ces seuils ne sont pas dans `coverage-thresholds.json` (lu uniquement par `check-coverage.sh`, propre au backend).
- **Mobile (itération 10, D14)** : `Healthy.Mobile.Core` est dans `coverage-thresholds.json` sous la clé `Mobile.Core` (le préfixe d'assemblies `Healthy.Mobile.Core` se déduit du nom) ; le client Kiota (`Api/Generated`) est exclu de la mesure par la variable `COVERAGE_FILE_FILTERS` de `check-coverage.sh`, fixée dans le seul job `mobile` (par défaut, le script n'exclut que les migrations : les solutions back-end gardent tous leurs fichiers). Seuil initial : 96 %, mesuré à 96,7 % (187 lignes mesurables).
- Le script `.github/scripts/check-coverage.sh` publie le résumé dans le résumé du job. La couverture du job `integration` est publiée mais non bloquante.
- Point de vigilance : Shared est à son seuil exact (60 %).

## Exceptions d'audit

Le job `audit` échoue sur toute vulnérabilité `High` ou `Critical` (NuGet : `dotnet list package --vulnerable --include-transitive` ; npm : `npm audit`), sauf avis listé dans `.github/audit-exceptions.md` (D9, D34).

1. Chercher d'abord la correction (montée de version). Une exception est le dernier recours.
2. Ajouter une ligne au tableau : identifiant d'avis (GHSA ou CVE), package, **justification** (exploitabilité, absence de correctif, mesure compensatoire), **date de réexamen** (`AAAA-MM-JJ`).
3. La relecture de la PR valide la justification. Passée la date de réexamen, l'exception **ne s'applique plus** : le job échoue de nouveau tant que l'avis n'est pas corrigé ou l'exception renouvelée.

Aucune exception npm n'est active au 27/11/2026 : les 81 exceptions de l'itération 06 (Angular 19.2 et outillage) ont été retirées par la migration d'Angular, le retrait de Karma et une mise à jour du `package-lock.json` (itération 07) ; `npm audit` ne signale aucune vulnérabilité.

## Pull requests Dependabot

- **Suspension (08/12/2026)** : chaque entrée de `.github/dependabot.yml` porte `open-pull-requests-limit: 0`. Dependabot n'ouvre plus de PR de **version** ; les PR de **sécurité** (si les *Dependabot security updates* sont activées dans *Settings → Code security*) ne sont pas concernées par cette limite. Tant que la suspension dure, actions épinglées par SHA, digests d'images et dépendances se mettent à jour à la main. **Reprise** : retirer la ligne de chaque entrée.
- Mises à jour hebdomadaires, groupées par écosystème (`minor-and-patch`), préfixe de commit `chore(deps)` (regroupées dans une section « Dépendances » du changelog).
- Une PR Dependabot passe par les mêmes checks que les autres. **Fusion** : checks verts, lecture du résumé des changements, puis fusion. Les mises à jour **majeures** sont traitées une par une, avec leur propre PR ou leur propre itération (Angular : itération 07).
- Le groupe npm peut être volumineux tant qu'Angular n'est pas migré : ne pas fusionner s'il contient une montée majeure d'un framework.
- Dependabot ne suit **pas** les valeurs écrites dans les workflows : le digest de l'image Semgrep et celui de Trivy, ainsi que les versions de gitleaks et de git-cliff (avec leurs sommes SHA-256), se mettent à jour à la main (commentaires dans `code-security.yml`, `images.yml`, `release.yml`).
- Les images de base des Dockerfiles et les images d'infrastructure des compose sont épinglées par digest ; Dependabot (`docker`, `docker-compose`) propose les nouveaux digests.

## Images

Seize composants publiés (onze, plus `patient-web` et `pro-portal` à l'itération 13, plus `migrations`, `keycloak` et `minio`, que le cluster de recette tire) : `appointment-api`, `backoffice` (ex-`dashboard`, itération 10), `billing-api`, `compliance-api`, `directory-api` (itération 12), `gateway`, `inventory-api`, `medicalrecords-api`, `notification-api`, `patient-api`, `staff-api`, sous `ghcr.io/shaykh/healthy-<composant>` (minuscules imposées par GHCR). L'image `migrations` sert aussi au compose « full » ; depuis l'itération 13 elle est publiée, comme `keycloak` et `minio`, car le cluster de recette la tire. Les paquets sont **privés** (défaut) ; leur visibilité est une décision de l'utilisateur.

| Contexte | Tags |
| --- | --- |
| `push` sur `develop` | `sha-<court>`, `develop` |
| Tag `vX.Y.Z` | `X.Y.Z` et `X.Y` |
| Tag de pré-version `vX.Y.Z-rc.N` | `X.Y.Z-rc.N` (pas de `X.Y`) |

Chaîne de confiance (D35, D37) :

1. Job `scan` : image construite localement (`load`), puis **Trivy** (image `aquasec/trivy` épinglée par digest) : échec sur `CRITICAL` ou `HIGH` ayant un correctif. Une image vulnérable n'est **jamais poussée** : `publish` attend la fin de tous les `scan`, puis chaque image ne dépend que de **son propre** scan (depuis le 16/12/2026 : un composant vulnérable ne bloque plus la publication des autres, il échoue au second scan de son job `publish`).
2. Job `publish` (seul à avoir `packages: write`, sans `id-token` ni `attestations`) : sur le **même** builder Buildx, construction locale (`load`), second scan **Trivy** bloquant de cette image, puis publication depuis le cache de couches local du builder, avec **provenance SLSA** (`provenance: mode=max`) et **SBOM SPDX** (`sbom: true`) attachées par Buildx ; le job vérifie leur présence.
3. Les étiquettes OCI (`org.opencontainers.image.version`, `.revision`, `.source`) viennent des arguments `VERSION` et `REVISION` des Dockerfiles et de `docker/metadata-action`.

Garantie : l'image poussée est celle que le job `publish` vient de scanner (même builder, le second build réutilise le cache local), que le cache GHA ait été trouvé ou non. Le job `scan` reste une première barrière (échec rapide, SARIF conservé) ; il peut différer de `publish` pour les paquets tirés à la date de construction (`apt-get`, `apk upgrade`), c'est pourquoi `publish` scanne à nouveau avant de pousser. Le manifeste (date de création, provenance, SBOM) est propre à la construction finale.

Limite connue : l'image du back-office exécute `apk upgrade` à la construction (la base `nginx-unprivileged` épinglée est en retard sur les correctifs Alpine), donc son contenu dépend de la date de construction.

Les attestations d'artefacts GitHub (`actions/attest-build-provenance`, `gh attestation verify`) et la signature Sigstore publique ne sont **pas** utilisées : indisponibles sur un dépôt privé hors GitHub Enterprise Cloud, et la signature publique exposerait le nom du dépôt dans un journal de transparence public (D35).

### Vérifier une image publiée

```powershell
docker login ghcr.io -u <utilisateur>        # jeton personnel avec read:packages (paquets privés)
docker pull ghcr.io/shaykh/healthy-billing-api:develop
docker buildx imagetools inspect ghcr.io/shaykh/healthy-billing-api:develop --format "{{ json .Provenance }}"
docker buildx imagetools inspect ghcr.io/shaykh/healthy-billing-api:develop --format "{{ json .SBOM }}"
```

Attendu : image téléchargeable ; provenance SLSA non vide (dépôt, commit, workflow, arguments de build) ; SBOM SPDX non vide. L'étiquette `org.opencontainers.image.revision` doit valoir le SHA du commit de `develop` publié (`docker inspect`).

## Version et release

### Règle de version (SemVer, une version pour tout le dépôt)

Les Conventional Commits déterminent le prochain numéro :

| Contenu depuis la dernière version | Incrément |
| --- | --- |
| Un commit `!` (par exemple `feat(api)!:`) ou un pied `BREAKING CHANGE:` | Majeure |
| Au moins un `feat` | Mineure |
| Seulement `fix`, `perf`, `refactor`, `docs`, `chore`… | Corrective |

Tant que la version majeure est 0, un changement incompatible peut n'incrémenter que la mineure ; le préciser dans la PR `develop` vers `main`. Une version candidate se nomme `vX.Y.Z-rc.N` ; elle est publiée comme **pré-release**.

### Procédure (D36)

`CHANGELOG.md` est généré **avant** le tag, par la branche `release/vX.Y.Z` (PR vers `develop`), puis la PR `develop` vers `main` ; `release.yml` ne modifie jamais le dépôt.

1. Fusionner dans `develop` les changements à livrer ; CI verte.
2. Sur une branche `release/vX.Y.Z` issue de `develop`, générer le journal avec git-cliff (version fixée : 2.14.2, binaire de release, somme SHA-256 `24f397c733add5390fdceee3a2088588ab0d5f944ce00d34cb7029b888cf2db4` pour `git-cliff-2.14.2-x86_64-unknown-linux-gnu.tar.gz`, vérifiée avant usage ; autres plateformes : récupérer la somme dans la release officielle) :

   ```bash
   git-cliff --tag vX.Y.Z --output CHANGELOG.md
   ```

   Relire le fichier : la section `## [X.Y.Z] - <date>` doit exister ; ajuster à la main seulement en cas d'erreur de classement (corriger plutôt le message de commit futur). Commiter le fichier sur `release/vX.Y.Z`, puis ouvrir une PR `release/vX.Y.Z` vers `develop` et la fusionner (le commit du changelog entre ainsi dans `develop`).
3. Ouvrir ensuite une PR `develop` vers `main` (elle contient le `CHANGELOG.md` à jour) ; checks verts ; fusionner **sans** squash qui masquerait les Conventional Commits (fusion classique, le commit du changelog reste un ancêtre du commit de fusion).
4. Poser le tag **sur le commit de fusion de `main`** puis le pousser :

   ```bash
   git switch main && git pull
   git tag -a vX.Y.Z -m "vX.Y.Z"
   git push origin vX.Y.Z
   ```

5. `release.yml` s'exécute : le job `verify` refuse un tag qui n'est pas SemVer, un commit qui n'est pas un ancêtre de `origin/main`, ou un `CHANGELOG.md` sans section `## [X.Y.Z]` ; le job `images` appelle `images.yml` (scan puis publication `X.Y.Z` et `X.Y`) ; le job `release` crée la GitHub Release avec les notes git-cliff de **cette version seule** (pré-release si le tag contient un `-`).
6. Vérifier une image (section précédente) et la Release.

La branche `main` doit exister sur le dépôt distant avant la première release. Si le workflow échoue après la création du tag, corriger la cause puis relancer le workflow depuis GitHub (ou supprimer le tag et le reposer, si le commit change).

## Itération 12 : Directory, Compliance, MinIO et PostGIS

- **Matrice `backend`** : onze solutions (`Directory` et `Compliance` ajoutées) ; seuils de couverture initiaux `Compliance` 88 et `Directory` 77 dans `.github/coverage-thresholds.json` (cliquet).
- **Job `integration`** : les projets d'intégration de Directory et de Compliance s'ajoutent à ceux des autres services (règle de `CLAUDE.md`) ; ils utilisent l'image **PostGIS 19** (fixture `PostGisFixture`) et **MinIO** (fixture `MinioFixture`, image construite depuis `docker/minio/Dockerfile`, d'où un temps de construction à froid au premier passage). Les tests Keycloak (Maven, job `keycloak`) démarrent aussi Mailpit.
- **`detect-changes.sh`** : les dossiers `Healthy.Directory/**`, `Healthy.Compliance/**` et `docker/minio/*` déclenchent leurs solutions (et `integration`, `e2e` pour MinIO) ; `test-detect-changes.sh` couvre ces règles.
- **Images** : `directory-api` et `compliance-api` sont scannées (Trivy) puis publiées comme les autres composants ; MinIO, Mailpit et PostGIS ne sont **pas** publiées (images de développement, épinglées par digest ou construites depuis les sources).
- **`e2e`** : la pile complète compte 17 conteneurs (Directory, Compliance, MinIO, Mailpit en plus) ; le parcours 3.2 (`PlatformJourneyE2ETests`) y est joué.
- **`web`** : seuils Vitest de `pro-portal` (lignes 98, branches 100), de `shared` (branches 94) et de `backoffice` (lignes 89, branches 75) relevés dans `Healthy.Web/angular.json`.

## Itération 13 : recette k3s et déploiement continu

- **Images** : `patient-web` et `pro-portal` (nginx non root, configuration d'exécution injectée au démarrage) rejoignent `backoffice` ; `migrations` (`docker/migrations/Dockerfile`), `keycloak` (`docker/keycloak/Dockerfile`) et `minio` (contexte `docker/minio`) sont désormais publiées, car le cluster de recette les tire. `images.yml` compte 16 composants, tous scannés par Trivy avant publication.
- **Job `k8s`** (`ci.yml`, déclenché par `deploy/**`, `docker/keycloak/*` et `docker/postgres/*` via `detect-changes.sh`) : `deploy/scripts/install-tools.sh kustomize kubeconform` (binaires à somme vérifiée, sans action tierce), puis `deploy/scripts/validate-k8s.sh` : fichiers dérivés à jour (realms de recette, scripts SQL), `kustomize build` de l'overlay `recette`, `kubeconform -strict -summary`, validation des manifestes Flux, garde-fous (aucune image sans digest, aucun reste de développement, `ASPNETCORE_ENVIRONMENT` jamais `Production`).
- **Déploiement continu (D14)** : Flux CD, dans le cluster, tire le dépôt (branche `deploy/recette`) et les images GHCR ; à chaque publication sur `develop`, son automatisation d'images met à jour les digests de l'overlay de recette **sur `deploy/recette`**, jamais sur `develop`, puis applique. Aucun accès entrant au cluster depuis GitHub. Procédure d'amorçage (action de l'utilisateur) : [RUNBOOKS](RUNBOOKS.md). Les manifestes ne sont lus que sur `deploy/recette` : une évolution de `deploy/` sur `develop` n'arrive en recette qu'après fusion de `develop` dans cette branche.
- **Smoke test** : `deploy/scripts/smoke-recette.sh` (santé de la Gateway et des services, découverte OIDC des deux realms, pages des trois applications web).
- **CI en local** : le job `k8s` est rejoué dans la passe WSL de `ci-local` (sauté avec `--no-wsl`).

## Itération 17 : Payment

- **Matrices** : `Payment` ajouté au job `backend` (12 solutions), au job `integration`, à l'audit NuGet et à `detect-changes.sh` ; `images.yml` publie **17 composants** (`payment-api`).
- **Couverture** : seuil `Payment` 57, 47 à la création (couverture unitaire mesurée ; l'essentiel est couvert par les tests d'intégration), à relever par le cliquet.
- **Smoke test** : base `HealthyPayment`, rôle `healthy_payment_system` et ses droits sur les vues de supervision.
- **CI en local** : `Healthy.Shared` est compilé seul avant les passes parallèles (Windows et WSL) ; les fichiers Kiota sont reconvertis en LF avant le contrôle.
