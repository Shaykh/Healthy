# Iteration 06 - Industrialisation, chaîne CI/CD et dette technique

**Goal:** Une chaîne CI/CD complète jusqu'au registre d'images : builds reproductibles et versions centralisées, toutes les familles de tests exécutées, seuils de qualité bloquants, contrôles de sécurité du code et des images, images versionnées publiées sur GHCR et release par tag. Résorber la dette mineure restante.
**Architecture:** `Directory.Build.props` et `Directory.Packages.props` à la racine ; workflows GitHub Actions `ci.yml` (étendu), `codeql.yml`, `images.yml`, `release.yml` ; `.github/dependabot.yml` ; un Dockerfile multi-étapes par API, pour la Gateway et pour le Dashboard ; profil `docker compose` « full ».
**Tech Stack:** .NET 10 SDK, NuGet Central Package Management, GitHub Actions, GHCR, Docker Buildx, Testcontainers, coverlet et ReportGenerator, CodeQL, Dependabot, Trivy, SBOM SPDX, attestations de provenance GitHub, git-cliff.
**Reference executable:** racine du dépôt, `.github/`, `Healthy.*/src/*.Api/`, `Healthy.Gateway/`, `Healthy.Dashboard/`, `Healthy.E2E/` ; contrats : `docs/PLAN_DE_TRAVAIL.md` § chantiers 6 et 7, `README.md` § production.

## Analyse de l'itération 05

MediatR est retiré ; 4 familles de tests existent (unitaires, intégration, architecture, E2E). La CI minimale de l'itération 01 (`ci.yml` : jobs `backend`, `integration`, `frontend`) exécute les trois premières à chaque PR vers `develop`, mais :

- aucun seuil de qualité (couverture, formatage, lint, avertissements) ;
- aucun contrôle de sécurité (dépendances vulnérables, analyse statique, secrets, images) ;
- aucun artefact livrable : pas de Dockerfile, pas d'image, pas de version ni de release ;
- E2E non exécutés automatiquement.

État constaté le 25/11/2026 (relecture du plan avant réalisation) :

- **86 `.csproj`**, tous en `net10.0` et `Nullable=enable`, aucun `TreatWarningsAsErrors` ; 44 packages référencés, **aucune version divergente** ;
- job `integration` : les 8 projets d'intégration (Shared et les 7 services) y figurent déjà ;
- clé de cache NuGet de `ci.yml` calculée sur `**/*.csproj` seulement ;
- pas de `.editorconfig` à la racine (seul `Healthy.Dashboard/.editorconfig` existe) ;
- appels bloquants à RabbitMQ : constructeur de `RabbitMQMessagePublisher` **et** singleton `IConnection` de `Healthy.Shared.HealthChecks/HealthCheckExtensions.cs` ;
- devise `"USD"` par défaut dans `Invoice`, `CreateInvoiceCommand`, `UpdateInvoiceCommand`, `CreateInvoiceRequest`, `UpdateInvoiceRequest` et le gestionnaire du brouillon ;
- `Healthy.E2E` : 9 `ShouldBeOneOf`, 3 scénarios `Skip` ; realm Keycloak sans utilisateur ni mapper d'audience ;
- CLI `gh` absente du poste de développement.

Complété au démarrage (25/11/2026, note de réalisation, section « Etat GitHub au demarrage ») : dépôt **privé sans GitHub Advanced Security** (D10 : alternative Semgrep CE et gitleaks) ; `develop` sans règle de protection ; `gh` installé (facultatif) ; durée de la CI ≈ 12 min. Choix ouverts de la Task 1, Step 2 tranchés : D18 à D21 de la note.

## Objectif

Réaliser 6.1 (complément), 6.2 à 6.11, 7.1, 7.5, 7.6, 7.7, 5.C.1 et 5.C.2 ; corriger les anomalies AN-02, AN-03 et AN-05 à AN-08 reportées de l'itération 05.

## Reports de l'itération 05

Anomalies relevées par la recette de bout en bout de l'itération 05 (Task 14), toutes antérieures à elle et non corrigées ; détail et causes : note [iteration-05.md](../docs/realisation/implementation-notes/iteration-05.md), section « Task 14 », tableau « Anomalies relevées », et « Limites restantes ».

| ID | Sujet | Report |
| --- | --- | --- |
| AN-02 | `Healthy.E2E` non verts (15/22 avec jeton Keycloak, 16/22 en identité de développement) : jeton non envoyé par certains tests (401 au lieu de 4xx attendu), routes de liste inexistantes sur Appointment, MedicalRecords et Notification (405, 400), faux vert `CrossService_…` ; décision D18 de l'itération 05 | E2E déterministes (Task 7) |
| AN-03 | Brouillon de facture automatique créé en USD (valeur codée en dur) au lieu de XOF | Devise et montant du brouillon (Task 4) |
| AN-05 | `X-Correlation-ID` dupliqué par la Gateway (`valeur, valeur` dans les journaux des API) | Anomalies reportées (Task 13). Cause probable : `CorrelationIdProxyTransform` ajoute l'en-tête (`TryAddWithoutValidation`) alors que YARP a déjà copié l'en-tête entrant |
| AN-06 | Notification `PatientCreated` avec `source` « MedicalRecords » au lieu de Patient | Anomalies reportées (Task 13) |
| AN-07 | API Staff : `staffType` refusé en chaîne, seul l'entier est accepté | Anomalies reportées (Task 13) |
| AN-08 | Realm Keycloak de développement sans utilisateur ni mapper d'audience `healthy-api` : aucun jeton accepté sans configuration manuelle (utile aussi aux E2E) | E2E déterministes (Task 7, Step 3) |

Limite restante de l'itération 05, également reprise ici : **concurrence sur la numérotation annuelle** (deux créations simultanées lisent le même plus grand numéro ; l'index unique en rejette une : 500 pour Patient et Staff, 409 pour Billing). Traitée par la Task 13, Step 4.

## Périmètre

**Inclus :**

- CPM et `Directory.Build.props` ;
- CI complète : E2E, couverture avec seuil, formatage, lint, audit des vulnérabilités ;
- sécurité du code : CodeQL, Dependabot, secret scanning ;
- Dockerfiles, compose « full », images publiées sur GHCR, scan Trivy, SBOM, attestation de provenance ;
- release par tag SemVer avec changelog ;
- E2E déterministes ;
- dette 7.1, 7.5, 7.6 et 7.7 (reprise du consommateur après fermeture du canal) ;
- anomalies reportées de l'itération 05 (AN-05, AN-06, AN-07) et concurrence sur la numérotation annuelle ;
- évaluation documentée de 6.5 (NuGet pour Shared) ;
- documentation de la chaîne (`docs/CHAINE_CI_CD.md`).

**Exclus :**

- **déploiement** vers un environnement (aucune cible définie ; décision du 19/11/2026 : la CD s'arrête au registre) ;
- publication effective de packages NuGet (décision 6.5 seulement) ;
- protection des branches : réglage GitHub laissé à l'appréciation de l'utilisateur (recommandé, non exigé).

### Choix de cadrage

| ID | Décision | Alternatives | Justification |
| --- | --- | --- | --- |
| D1 | GitHub Actions (**confirmé le 19/11/2026**) | Azure DevOps, GitLab CI | Dépôt hébergé sur GitHub ; Docker sur les runners ; GHCR et attestations intégrés |
| D2 | `ci.yml` de l'itération 01 **étendu**, pas réécrit : ajout des jobs `quality`, `audit` et `e2e` ; chaque job a ses propres permissions minimales | Un workflow par famille de tests | Une seule liste de checks à rendre obligatoires ; historique conservé |
| D3 | `TreatWarningsAsErrors` activé progressivement : `WarningsAsErrors` limité aux avertissements de nullabilité au départ ; **nombre d'avertissements CS86xx mesuré par solution avant activation** et consigné | Tout en erreur d'emblée | Éviter une itération noyée dans les avertissements existants |
| D4 | `GenerateDocumentationFile=true` avec `NoWarn` sur CS1591 pour l'instant ; les autres avertissements de documentation XML (CS1573, CS1587…) sont mesurés à l'activation, puis corrigés ou ajoutés au `NoWarn` avec justification dans la note | CS1591 actif | La documentation XML est traitée à l'itération 08, qui retirera ce `NoWarn` pour Shared |
| D5 | Shared reste en `ProjectReference` ; la décision 6.5 est documentée sous forme d'ADR courte | Publier les packages maintenant | Coût (feed, versionnage) sans besoin immédiat de déploiement indépendant ; décision à revoir avant la mise en production |
| D6 | Images de base `mcr.microsoft.com/dotnet/aspnet:10.0` (exécution) et `sdk:10.0` (build), utilisateur non root ; images de base épinglées par digest, mises à jour par Dependabot | Images chiseled | Simplicité ; chiseled envisageable plus tard. Le digest rend le build reproductible |
| D7 | Couverture : coverlet (déjà référencé) + ReportGenerator ; **seuil bloquant par solution fixé à la valeur mesurée au démarrage, arrondie à l'entier inférieur**, et règle du cliquet : le seuil ne baisse jamais, il est relevé à chaque itération qui l'améliore ; rapport résumé publié dans le résumé du job | Seuil unique arbitraire (80 %) ; couverture non bloquante | Un seuil arbitraire bloque ou ne protège rien ; le cliquet empêche la régression sans réécrire des tests |
| D8 | Formatage et lint bloquants : `dotnet format --verify-no-changes` par solution (après un commit de formatage initial isolé) ; `ng lint` avec `angular-eslint` côté Dashboard | Avertissements seulement | Revue centrée sur le fond ; le commit de formatage initial est séparé pour ne pas polluer l'historique |
| D9 | Audit des vulnérabilités (6.6) **bloquant** au niveau élevé ou critique : `dotnet list package --vulnerable --include-transitive` (échec si `High` ou `Critical`), `npm audit --audit-level=high` ; exception possible seulement par un fichier d'exceptions daté et justifié (`.github/audit-exceptions.md`) | Audit informatif | Une vulnérabilité connue ne doit pas atteindre `develop` sans décision écrite |
| D10 | Sécurité du code : CodeQL (`csharp` en `build-mode: none`, `javascript-typescript`) sur chaque PR et chaque semaine ; Dependabot (`nuget`, `npm`, `github-actions`, `docker`) hebdomadaire, mises à jour mineures et correctives **groupées** par écosystème ; secret scanning et push protection activés dans les réglages du dépôt | SonarQube / SonarCloud ; Renovate | Natifs GitHub, sans service tiers ni secret à gérer. **À vérifier** : si le dépôt est privé, CodeQL et secret scanning exigent GitHub Advanced Security ; à défaut, consigner l'écart et retenir une alternative (Semgrep CE, gitleaks) |
| D11 | Images : `images.yml` construit les 9 images (7 API, Gateway, Dashboard) ; publication sur **GHCR** (`ghcr.io/<owner>/healthy-<composant>`) sur `push` vers `develop` (tag `sha-<court>` et `develop`) et sur tag de version (D12) ; sur PR, construction et scan **sans publication** | Docker Hub ; registre cloud | GHCR s'authentifie avec `GITHUB_TOKEN` : aucun secret longue durée |
| D12 | Scan **Trivy** de chaque image, bloquant sur `CRITICAL` et `HIGH` ayant un correctif (`ignore-unfixed`) ; **SBOM SPDX** générée par Buildx et jointe à l'image ; **attestation de provenance** (`actions/attest-build-provenance`) | Grype ; scan non bloquant | Une image publiée doit être traçable (SBOM, provenance) et exempte de vulnérabilité grave corrigeable |
| D13 | Release : tag `vX.Y.Z` posé sur `main` → `release.yml` : images taguées `X.Y.Z` et `X.Y`, GitHub Release avec changelog généré par **git-cliff** à partir des Conventional Commits (`cliff.toml`) ; **une version unique pour tout le dépôt** | Version par composant ; notes de version rédigées à la main | Shared en `ProjectReference` (D5) lie les composants : une version unique est cohérente. Les Conventional Commits (H4) rendent le changelog automatique |
| D14 | Durcissement des workflows : permissions minimales par job (`packages: write`, `id-token: write`, `attestations: write` uniquement dans les jobs qui publient) ; actions épinglées par SHA (D13 de l'itération 01) et tenues à jour par Dependabot ; jamais de `pull_request_target` ; aucun secret exposé aux PR venant de forks | – | Chaîne d'approvisionnement : la CI ne doit pas devenir le point d'entrée d'une attaque |
| D15 | Durée cible : PR complète (hors `images`) en moins de 20 min ; cache NuGet (clé calculée sur `Directory.Packages.props` et les `.csproj`), npm et couches Docker (`cache-from: type=gha`) | – | Un retour lent pousse à contourner la CI |
| D16 | Validations qui exigent une publication (image sur GHCR, attestation, SBOM : Task 10, Step 5 ; pré-release : Task 11, Step 4) faites **après la fusion de la PR de l'itération dans `develop`** ; l'itération n'est close qu'une fois ces validations faites ou leurs écarts consignés | Branche temporaire publiant sur GHCR | `images.yml` ne publie que sur `push` vers `develop` (D11) : une PR ne permet pas de vérifier une image publiée |
| D17 | `.editorconfig` racine (fins de ligne, indentation, règles C# de style) créé **avant** le commit de formatage initial | `dotnet format` avec les valeurs par défaut | Le formatage ne doit pas dépendre du poste ; les fins de ligne existantes sont préservées |

## Livrables

| Livrable | Chemin cible | Résultat attendu |
| --- | --- | --- |
| Build commun | `Directory.Build.props`, `Directory.Packages.props`, `.editorconfig` (`global.json` existe depuis l'itération 01) | Versions centralisées, `.csproj` sans `Version=` ni propriétés communes répétées |
| Anomalies reportées | Gateway (AN-05), Patient ou Notification (AN-06), Staff (AN-07), numérotation annuelle (Patient, Staff, Billing) | Voir la Task 13 |
| CI complète | `.github/workflows/ci.yml` | Jobs `backend`, `integration`, `frontend`, `quality`, `audit`, `e2e` sur chaque PR vers `develop` et `main` |
| Sécurité du code | `.github/workflows/codeql.yml`, `.github/dependabot.yml`, `.github/audit-exceptions.md` | Analyses vertes ; mises à jour proposées chaque semaine |
| Conteneurs | `Healthy.<S>/src/Healthy.<S>.Api/Dockerfile` (×7), `Healthy.Gateway/src/Healthy.Gateway/Dockerfile`, `Healthy.Dashboard/Dockerfile`, `.dockerignore`, `docker-compose.full.yml` | Stack complète démarrable par `docker compose -f docker-compose.yml -f docker-compose.full.yml up` |
| Images publiées | `.github/workflows/images.yml` | 9 images sur GHCR, scannées, avec SBOM et attestation |
| Release | `.github/workflows/release.yml`, `cliff.toml`, `CHANGELOG.md` | Un tag `vX.Y.Z` produit une GitHub Release et des images versionnées |
| E2E déterministes | `Healthy.E2E/tests/**` | Un statut attendu par scénario ; scénarios `Skip` activés |
| Dette | publisher (7.1), Billing (7.5), Gateway (7.6) | Voir les tâches |
| Documentation | `docs/CHAINE_CI_CD.md`, `docs/adr/0001-shared-en-project-reference.md` | Chaîne décrite (déclencheurs, jobs, seuils, exceptions, release) ; décision 6.5 |

## Tâches principales

### Task 1: Initialiser la trace de réalisation de l'itération 06

- [x] **Step 1:** Note `iteration-06.md` : décisions D1 à D17, durée actuelle de la CI (référence), état de la protection de `develop`, visibilité du dépôt (publique ou privée) et conséquence sur D10. La CLI `gh` est absente du poste : vérifier la visibilité sur GitHub ou installer `gh` (elle sert aussi aux Tasks 10 et 11).
- [x] **Step 2:** Faire trancher par l'utilisateur, **avant** le point d'arrêt 1, les choix ouverts de ce point d'arrêt et les consigner :
  - 7.7 : recréation du canal et du consommateur, ou `IHostApplicationLifetime.StopApplication` (Task 3, Step 3) ;
  - devise par défaut du domaine et des DTO de Billing (Task 4, Step 1) ;
  - règle d'arrondi XOF : arrondi ou rejet (Task 4, Step 2) ;
  - numérotation annuelle concurrente : séquence PostgreSQL ou nouvelle tentative (Task 13, Step 4).

### Task 2: Central Package Management et propriétés communes (6.2, 6.3)

**Files:** Create `Directory.Build.props`, `Directory.Packages.props`, `.editorconfig` ; Modify tous les `.csproj` (**86**), `.github/workflows/ci.yml` (clé de cache)

- [x] **Step 1:** Inventaire des versions :

  ```powershell
  git grep -h "PackageReference Include" -- "*.csproj" | Sort-Object -Unique
  ```

  Constat du 25/11/2026 : 44 packages, aucune version divergente. Si une divergence apparaît d'ici là, retenir la plus haute et consigner le choix.
- [x] **Step 2:** Mesurer, avant toute activation, les avertissements par solution (`dotnet build <solution> -warnaserror-` puis comptage des codes `CS86xx`, `CS1573`, `CS1587`…) ; consigner les chiffres (D3, D4).
- [x] **Step 3:** `Directory.Packages.props` (`ManagePackageVersionsCentrally=true`) ; retirer les attributs `Version` des `.csproj` par script, en préservant les fins de ligne (CRLF/LF d'origine).
- [x] **Step 4:** `Directory.Build.props` : `TargetFramework`, `Nullable`, `ImplicitUsings`, `LangVersion`, `GenerateDocumentationFile` (D4), `WarningsAsErrors=nullable` (D3), analyseurs .NET, `ContinuousIntegrationBuild=true` quand `GITHUB_ACTIONS` vaut `true` (builds déterministes). **Retirer des `.csproj` les propriétés désormais communes** (`TargetFramework`, `Nullable`, `ImplicitUsings`…), par le même script et en préservant les fins de ligne.
- [x] **Step 5:** `.editorconfig` racine (D17) : `end_of_line` conforme aux fichiers existants, indentation, règles de style C# reprenant le style dominant du code ; le `.editorconfig` du Dashboard reste en place.
- [x] **Step 6:** `ci.yml` : clé de cache NuGet calculée sur `Directory.Packages.props` et `**/*.csproj` (D15), dans les jobs `backend` et `integration`.
- [x] **Step 7: Vérifier** : toutes les solutions compilent et sont vertes ; `git grep -n 'Version="' -- "*.csproj"` et `git grep -n '<TargetFramework>' -- "*.csproj"` ne renvoient que des exceptions motivées ; la CI reste verte.

### Task 3: Dette du publisher (7.1)

**Files:** Modify `RabbitMQMessagePublisher.cs`, `Healthy.Shared/src/Healthy.Shared.HealthChecks/HealthCheckExtensions.cs`, `RabbitMQIntegrationEventConsumerHost.cs` ; tests associés

- [x] **Step 1:** Supprimer les `GetAwaiter().GetResult()` du constructeur (et celui de `Dispose`, en passant par `IAsyncDisposable`) : initialisation paresseuse et asynchrone à la première publication (la méthode `GetChannelAsync` existe déjà), déclaration de l'exchange une fois par canal.
- [x] **Step 2:** Health check RabbitMQ : supprimer la création **synchrone** du singleton `IConnection` (`CreateConnectionAsync().GetAwaiter().GetResult()`, `HealthCheckExtensions.cs`) ; la connexion est créée de façon asynchrone par la sonde elle-même (fabrique de connexion du package `AspNetCore.HealthChecks.RabbitMQ`, ou connexion paresseuse partagée), avec le délai de 5 s conservé.
- [x] **Step 3:** Test (rouge avant correctif) : l'API démarre et répond à `/health` (Degraded, sans dépasser le délai de la sonde) avec RabbitMQ arrêté.
- [x] **Step 4 (7.7, report de l'itération 01) :** reprise automatique du consommateur après fermeture de son canal (aujourd'hui : consommateur arrêté sur l'instance jusqu'au redémarrage, aucun message perdu ; limite acceptée par l'utilisateur le 19/11/2026). Choix tranché à la Task 1, Step 2 (D18 de la note) : **recréation du canal et du consommateur** dans le processus, avec nouvelle tentative à attente croissante bornée, sans arrêt de l'application. Test d'intégration avec fermeture forcée du canal : un message publié après la fermeture est consommé.
- [x] **Step 5 (D23, ajouté au point d'arrêt 1) :** démarrage de l'hôte consommateur sans courtier. `StartAsync` ne fait plus échouer l'application si RabbitMQ est injoignable : connexion et abonnements établis en arrière-plan avec la même attente croissante bornée que le Step 4, jusqu'au succès ou à l'arrêt de l'hôte. Tests : unitaire (le démarrage de l'hôte se termine sans exception, courtier injoignable) et intégration (courtier démarré après l'hôte, ou conteneur arrêté puis redémarré : un message publié ensuite est consommé).

### Task 4: Devise et montant du brouillon de facture (7.5)

**Files:** Modify `AppointmentCompletedIntegrationEventHandler.cs` (Billing), options `Billing:DraftInvoice:{Currency, DefaultAmount}` dans `appsettings.json` ; selon la décision du Step 1 : `Invoice.cs`, `CreateInvoiceCommand.cs`, `UpdateInvoiceCommand.cs`, `CreateInvoiceRequest.cs`, `UpdateInvoiceRequest.cs`

- [x] **Step 1:** Remplacer les valeurs codées en dur par une option typée validée au démarrage (`ValidateOnStart`). Devise par défaut : **XOF** (franc CFA BCEAO, validé le 19/11/2026). La valeur par défaut `"USD"` existe aussi dans l'agrégat `Invoice` et dans les commandes et DTO de création et de modification : une facture créée par l'API sans devise resterait en USD. Décision de la Task 1, Step 2 (D19 de la note) : **`"USD"` remplacé par `"XOF"` codé en dur** dans `Invoice`, `CreateInvoiceCommand`, `UpdateInvoiceCommand`, `CreateInvoiceRequest` et `UpdateInvoiceRequest` ; l'option typée `Billing:DraftInvoice:{Currency, DefaultAmount}` ne sert qu'au brouillon automatique.
- [x] **Step 2:** XOF n'a **pas de subdivision** (0 décimale, ISO 4217) :
  - vérifier comment `Invoice` et ses validateurs traitent les décimales ;
  - règle retenue (D20 de la note) : **rejet** (validation FluentValidation, 400) d'un montant XOF ayant des décimales ; aucun arrondi ; les autres devises gardent les règles actuelles ; le brouillon automatique vérifie aussi `DefaultAmount` au démarrage ;
  - vérifier l'affichage côté Dashboard ;
  - consigner la règle dans la note.
- [x] **Step 3:** Tests unitaires et d'intégration ajustés (dont un montant XOF avec décimales → arrondi ou rejet, selon la règle retenue).

### Task 5: Liveness de la Gateway (7.6)

**Files:** Modify `Healthy.Gateway/src/Healthy.Gateway/Extensions/HealthCheckExtensions.cs`, `Program.cs` ; tests Gateway

- [x] **Step 1:** `/health/live` (aucune dépendance, toujours 200 si le processus répond) ; `/health` reste agrégé, et `/health/ready` en devient l'alias.
- [x] **Step 2:** Même paire `/health/live` et `/health/ready` sur les API via `ApiDefaultsExtensions`.

### Task 6: Dockerfiles et compose « full » (6.4)

**Files:** Create les 9 Dockerfiles, `docker-compose.full.yml`, `.dockerignore`

- [x] **Step 1:** Dockerfile multi-étapes. Le contexte de build est la **racine du dépôt** (nécessaire à cause des `ProjectReference` vers Shared et des fichiers `Directory.*`). Utilisateur non root ; images de base épinglées par digest (D6) ; `HEALTHCHECK` sur `/health/live` ; étiquettes OCI (`org.opencontainers.image.source`, `revision`, `version`).
- [x] **Step 2:** Dashboard : build Angular puis `nginx:alpine` (non root) servant `dist/`, configuration d'environnement injectée au démarrage (`env.js`).
- [x] **Step 3:** `docker-compose.full.yml` : 7 API, Gateway et Dashboard ; dépendances `service_healthy` ; job de migration (`dotnet ef migrations bundle`) exécuté avant les API.
- [x] **Step 4: Vérifier**

  ```powershell
  docker compose -f docker-compose.yml -f docker-compose.full.yml up -d --build
  curl http://localhost:5160/health
  ```

  Expected: 200, tous les backends Healthy.

- **Précisions (préparation du point d'arrêt 2, D24 à D28 de la note) :** émetteur Keycloak unique (`KC_HOSTNAME`, `KC_HOSTNAME_BACKCHANNEL_DYNAMIC`, Authority interne) ; deux modes d'authentification par `HEALTHY_AUTH_AUTHORITY` ; `curl` installé pour le `HEALTHCHECK` des images .NET ; service `migrations` (10ᵉ Dockerfile) ; ports hôte et image `nginx-unprivileged`. Sur ce poste, la vérification se fait sous WSL (copie du dépôt hors de `/mnt/c`).

### Task 7: E2E déterministes (5.C.1, 5.C.2)

**Files:** Modify `Healthy.E2E/tests/Healthy.E2E.Tests/*.cs`, `appsettings.E2E.json`

- [x] **Step 1:** Configuration E2E explicite : `AuthMode` (`Development` | `Keycloak`). Chaque test attend **un** statut selon ce mode ; suppression des `ShouldBeOneOf` larges et des retours anticipés.
- [x] **Step 2:** Traiter les 3 scénarios `Skip` de `GatewayE2ETests.cs` :
  - backend arrêté → 503 (via `docker compose stop billing-api`, compose « full » de la Task 6) : activé ;
  - événement `appointment.completed` → facture visible via la Gateway (polling 15 s) : activé ;
  - backend lent → 504 ou 503 selon le délai configuré : activé si un délai de proxy est configurable sans code de test dans les API, sinon conservé en `Skip` avec justification dans la note (règle 5). Précision D29 : `docker compose pause billing-api`, 504 attendu après l'`ActivityTimeout` (30 s), `unpause` dans un `finally` ; tests pilotant Docker dans une collection non parallèle.
- [x] **Step 3 (AN-08):** realm de développement `docker/keycloak/realm-healthy.json` :
  - utilisateur de test (mot de passe de développement, sans secret réel) ;
  - mapper d'audience `healthy-api` sur le client utilisé par les E2E et le Dashboard ;
  - jeton E2E obtenu par *password grant* sur cet utilisateur ;
  - vérifier qu'un jeton ainsi obtenu est accepté par la Gateway et une API sans configuration manuelle.
- [x] **Step 4 (AN-02):** corriger les causes relevées par la recette de l'itération 05 : jeton envoyé par tous les tests qui en ont besoin ; tests de la Gateway alignés sur les routes réellement exposées (pas de liste à la racine pour Appointment, MedicalRecords, Notification) ; suppression du faux vert `CrossService_…` (échec si une étape intermédiaire échoue).
- [x] **Step 5: Vérifier** : `Healthy.E2E` vert dans les deux modes (`Development`, `Keycloak`) sur le compose « full » ; nombre de tests, réussis et ignorés consigné.

### Task 8: Compléter la CI (6.1, 6.6, 6.7)

**Files:** Modify `.github/workflows/ci.yml` ; Create `.github/audit-exceptions.md`, `coverage-thresholds.json` (ou propriété MSBuild par solution) ; Modify `Healthy.Dashboard/package.json`, `angular.json` (angular-eslint)

- [x] **Step 1:** Couverture (D7) : collecte coverlet dans `backend` et `integration`, fusion par ReportGenerator, résumé dans `$GITHUB_STEP_SUMMARY`. Mesurer, fixer les seuils par solution, consigner les valeurs dans la note. Échec du job sous le seuil.
- [x] **Step 2:** Job `quality` (D8) :
  - commit de formatage initial isolé (`style: apply dotnet format`), relu à part, avec le `.editorconfig` de la Task 2 (D17) ; à faire quand aucune autre branche n'est ouverte sur le code .NET (PR de l'itération 05 fusionnée) ;
  - `dotnet format <solution> --verify-no-changes` pour chaque solution ;
  - `ng lint` (ajout d'`angular-eslint` à la version compatible avec l'Angular en place ; si l'itération 07 est déjà close, reprendre sa configuration).
- [x] **Step 3:** Job `audit` (D9) : NuGet et npm, échec au niveau élevé ou critique, sauf exception listée dans `.github/audit-exceptions.md` (package, CVE, justification, date de réexamen).
- [x] **Step 4:** Job `e2e` : sans dépendance (le compose construit tout ; dépendre de la matrice `backend` ferait attendre la solution la plus lente) ; compose « full » construit sur le runner, attente du `/health` de la Gateway, `dotnet test Healthy.E2E/Healthy.E2E.slnx`, journaux des conteneurs publiés en artefact en cas d'échec.
- [ ] **Step 5: Vérifier** : PR de test ; tous les jobs verts ; une PR volontairement fautive (fichier mal formaté, package vulnérable connu, test supprimé faisant baisser la couverture) fait échouer respectivement `quality`, `audit` et `backend`. Durée totale consignée (D15).

- **Précisions (préparation du point d'arrêt 3, D30 à D34 de la note) :** seuil sur la couverture des tests unitaires, intégration non bloquante (D31) ; E2E de la CI en mode Keycloak (D32) ; audit scripté avec exceptions datées (D34) ; images d'infrastructure du compose épinglées par digest (D30). Le formatage initial est fait **en premier**, et la liste des fichiers qu'il modifie est consignée : l'utilisateur le committe à part (`style: apply dotnet format`) avant le reste du lot. Step 5 : PR de test et PR fautive faites par l'utilisateur sur GitHub ; localement, chaque contrôle est rejoué et son échec provoqué.

### Task 9: Sécurité du code (6.8)

**Files:** Create `.github/workflows/codeql.yml`, `.github/dependabot.yml`

- [x] **Step 1:** Vérifier la visibilité du dépôt et la disponibilité de CodeQL et du secret scanning (D10) ; consigner. Si indisponibles : Semgrep CE pour l'analyse statique, gitleaks pour les secrets, avec les mêmes déclencheurs.
- [x] **Step 2:** `codeql.yml` : langages `csharp` (`build-mode: none`) et `javascript-typescript` ; sur PR vers `develop` et `main`, et chaque semaine (`schedule`) ; permissions `security-events: write` sur ce seul job.
- [x] **Step 3:** `dependabot.yml` : écosystèmes `nuget` (racine, grâce à CPM), `npm` (`/Healthy.Dashboard`), `github-actions`, `docker` (dossiers des Dockerfiles) ; fréquence hebdomadaire ; groupes `minor-and-patch` par écosystème ; préfixe de commit `chore(deps)` (Conventional Commits, H4).
- [ ] **Step 4:** Demander à l'utilisateur d'activer dans les réglages du dépôt : alertes Dependabot, secret scanning et push protection (réglages GitHub, hors dépôt). Consigner l'état.
- [ ] **Step 5: Vérifier** : première analyse CodeQL terminée ; alertes triées (corrigées, ou rejetées avec justification dans la note) ; au moins une PR Dependabot ouverte et verte.

- **Précisions (D10, D33 de la note) :** dépôt privé sans GHAS (Step 1 consigné à la Task 1) : Steps 2 et 5 réalisés par `.github/workflows/code-security.yml` (Semgrep CE et gitleaks) au lieu de `codeql.yml` ; Dependabot ajoute l'écosystème `docker-compose` (D30) ; Step 4 limité aux alertes et mises à jour de sécurité Dependabot.

### Task 10: Images, scan et traçabilité (6.9)

**Files:** Create `.github/workflows/images.yml`

- [x] **Step 1:** Matrice des 9 composants ; `docker/setup-buildx-action`, `docker/metadata-action` (tags `sha-<court>`, `develop`, et `X.Y.Z`, `X.Y` sur tag), `docker/build-push-action` avec `sbom: true`, `provenance: mode=max`, cache `type=gha`.
- [x] **Step 2:** Déclencheurs (D11) : PR → build et scan sans `push` ; `push` sur `develop` → publication ; appel depuis `release.yml` (`workflow_call`) pour les tags.
- [x] **Step 3:** Trivy (D12) sur l'image construite, `severity: CRITICAL,HIGH`, `ignore-unfixed: true`, `exit-code: 1` ; résultats SARIF envoyés à l'onglet Sécurité si disponible (D10).
- [x] **Step 4:** `actions/attest-build-provenance` sur chaque image publiée ; permissions `packages: write`, `id-token: write`, `attestations: write` limitées à ce job (D14).
- [ ] **Step 5: Vérifier** (après la fusion dans `develop`, D16 ; `gh` requis)

  ```powershell
  docker pull ghcr.io/<owner>/healthy-billing-api:develop
  gh attestation verify oci://ghcr.io/<owner>/healthy-billing-api:develop --owner <owner>
  docker buildx imagetools inspect ghcr.io/<owner>/healthy-billing-api:develop --format "{{ json .SBOM }}"
  ```

  Expected : image téléchargeable, attestation valide, SBOM présente ; visibilité des paquets GHCR décidée par l'utilisateur (privée par défaut).

- **Précisions (D35, D37 de la note) :** provenance et SBOM par Buildx, sans `attest-build-provenance` (Step 4) ; vérification du Step 5 par `docker buildx imagetools inspect ... --format "{{ json .Provenance }}"` et `"{{ json .SBOM }}"` au lieu de `gh attestation verify` ; Trivy par image épinglée, scan avant publication ; SARIF en artefact (pas de code scanning, D10).

### Task 11: Release par tag (6.10)

**Files:** Create `.github/workflows/release.yml`, `cliff.toml`, `CHANGELOG.md`

- [x] **Step 1:** `cliff.toml` : groupes par type Conventional Commits (`feat`, `fix`, `perf`, `refactor`, `docs`, `chore`…), titres de section en français, commits `chore(deps)` regroupés.
- [x] **Step 2:** `release.yml` (D13) : déclenché par un tag `v*.*.*` ; vérifie que le commit tagué appartient à `main` ; appelle `images.yml` ; génère les notes avec git-cliff ; crée la GitHub Release ; met à jour `CHANGELOG.md` par une PR (jamais de push direct sur `main`).
- [x] **Step 3:** Documenter la règle de version (SemVer : `feat` → mineure, `fix` → corrective, `!` ou `BREAKING CHANGE` → majeure) et la procédure de release dans `docs/CHAINE_CI_CD.md`.
- [ ] **Step 4: Vérifier** (après la fusion dans `develop` puis dans `main`, D16) : tag de pré-version `v0.1.0-rc.1` (accord explicite de l'utilisateur : action visible sur GitHub) ; release créée en pré-version, images `0.1.0-rc.1` publiées et attestées.

- **Précisions (D36, D37 de la note) :** `CHANGELOG.md` généré avant le tag dans la PR de version ; `release.yml` crée seulement la GitHub Release (notes git-cliff de la version) après avoir vérifié l'appartenance du commit à `main` et la présence de la section dans `CHANGELOG.md` ; git-cliff par binaire vérifié. Step 4 : pré-version `v0.1.0-rc.1`, images `0.1.0-rc.1` publiées avec provenance et SBOM.

### Task 12: Documentation, ADR et clôture

- [x] **Step 1:** `docs/adr/0001-shared-en-project-reference.md` : contexte, options (ProjectReference, NuGet interne, sous-module), décision D5, conditions de révision.
- [x] **Step 2:** `docs/CHAINE_CI_CD.md` : schéma de la chaîne (Mermaid), déclencheurs, jobs et checks, seuils et règle du cliquet, gestion des exceptions d'audit, traitement des PR Dependabot, procédure de release, vérification d'une image (attestation, SBOM).
- [x] **Step 3:** `README.md` : section démarrage avec le compose « full » et badges de CI (la traduction vient à l'itération 08) ; `CLAUDE.md` : commandes CI, Docker et release.
- [ ] **Step 4:** Recommander à l'utilisateur de rendre obligatoires les checks `backend`, `integration`, `frontend`, `quality`, `audit`, `e2e` et CodeQL sur `develop` et `main` ; consigner sa décision.
- [x] **Step 5:** Note, statuts (6.1 à 6.11, 7.1, 7.5, 7.6, 7.7, 5.C.1, 5.C.2 ; AN-02, AN-03, AN-05 à AN-08 dans la note).
- [x] **Step 6:** Itération 07 : ajouter à ses risques la migration de la configuration `angular-eslint` introduite ici, à chaque montée de version majeure d'Angular.

- **Précisions :** Step 4 : checks recommandés `backend`, `integration`, `frontend`, `quality`, `audit`, `e2e`, `semgrep`, `gitleaks` (CodeQL remplacé, D10, D33) ; protection des branches soumise au plan GitHub du compte (dépôt privé). Step 5 : clôture de la note limitée à ce qui est vérifiable avant fusion ; les validations après fusion (D16 : Task 8 Step 5, Task 9 Steps 4-5, Task 10 Step 5, Task 11 Step 4) restent listées comme conditions de clôture.

### Task 13: Anomalies reportées de l'itération 05 (AN-05, AN-06, AN-07, numérotation concurrente)

Exécutée au **point d'arrêt 1**, après la Task 5. Chaque correctif commence par un test rouge (règle 4).

**Files:** Modify `Healthy.Gateway/src/Healthy.Gateway/Middleware/CorrelationIdProxyTransform.cs` ; selon le diagnostic, Patient ou Notification (AN-06), Staff (AN-07) ; services de numérotation de Patient, Staff et Billing ; tests associés

- [x] **Step 1 (AN-05):** test Gateway (rouge) : une requête portant `X-Correlation-ID: abc` arrive au backend avec **une seule** valeur `abc`. Correctif : remplacer l'en-tête copié par YARP au lieu d'en ajouter un second (retrait puis ajout, ou transformation `RequestHeader` en mode remplacement).
- [x] **Step 2 (AN-06):** diagnostiquer l'origine de `source` « MedicalRecords » sur la notification `PatientCreated` (champ de l'enveloppe à l'émission chez Patient, ou valeur affectée par le consommateur de Notification) ; vérifier le contrat dans `docs/events/catalogue-evenements.md` **avant** de corriger ; test rouge puis correctif.
- [x] **Step 3 (AN-07):** API Staff : accepter `staffType` en chaîne (`JsonStringEnumConverter`) en plus de l'entier, sans casser les clients existants ; vérifier la cohérence avec les autres énumérations exposées par les API et l'OpenAPI généré ; test d'API rouge puis correctif.
- [x] **Step 4 (limite de l'itération 05):** numérotation annuelle concurrente : test d'intégration (rouge) lançant deux créations simultanées dans la même année ; correctif décidé à la Task 1, Step 2 (D21 de la note) : **compteur PostgreSQL par année** (table de compteurs, `INSERT … ON CONFLICT DO UPDATE … RETURNING`, initialisé au plus grand numéro existant de l'année, lignes supprimées logiquement comprises, cf. AN-01 de l'itération 05), migration EF par service, appliqué à Patient, Staff et Billing.
- [x] **Step 5: Vérifier** : solutions concernées vertes (unitaires et intégration) ; recette des 4 cas consignée dans la note.

## Dépendances

- Itération 05 close.
- CI minimale de l'itération 01 en place.
- Visibilité du dépôt connue (conditionne D10).
- Devise : XOF (validée).

## Critères d'acceptation

- [ ] Aucune version de package en dehors de `Directory.Packages.props` (sauf exception motivée).
- [ ] CI verte sur une PR, tous les jobs en moins de 20 min (hors `images`).
- [ ] Une PR qui dégrade le formatage, introduit une vulnérabilité élevée ou fait baisser la couverture sous le seuil est bloquée.
- [ ] CodeQL (ou l'alternative consignée) exécuté sur chaque PR ; Dependabot actif sur les 4 écosystèmes.
- [ ] 9 images publiées sur GHCR depuis `develop`, sans vulnérabilité `CRITICAL` ou `HIGH` corrigeable, avec SBOM et attestation vérifiable.
- [ ] Un tag de version produit une GitHub Release avec changelog et des images versionnées.
- [ ] Stack complète démarrable en une commande, Gateway `/health` à 200.
- [ ] E2E sans assertion permissive, exécutés en CI.
- [ ] Une API démarre sans RabbitMQ et son `/health` répond Degraded (7.1, publisher et health check).
- [ ] Un brouillon de facture automatique et une facture créée sans devise sont en XOF (AN-03, 7.5).
- [ ] AN-05, AN-06 et AN-07 corrigées, chacune couverte par un test ; deux créations simultanées dans la même année obtiennent deux numéros distincts.
- [ ] Toutes les actions des workflows épinglées par SHA ; aucun job avec plus de permissions que nécessaire.

## Tests et validations

```powershell
foreach ($s in git ls-files '*.slnx' | ? { $_ -ne 'healthy.slnx' }) { dotnet test $s }
docker compose -f docker-compose.yml -f docker-compose.full.yml up -d --build
dotnet test Healthy.E2E/Healthy.E2E.slnx
git grep -nE "uses: [^@]+@(v[0-9]|main|master)" -- .github/workflows   # attendu : vide (actions épinglées par SHA)
```

Validation sur GitHub : PR de test (Task 8, Step 5), image vérifiée (Task 10, Step 5), pré-release (Task 11, Step 4).

## Risques

| Risque | Impact | Mitigation |
| --- | --- | --- |
| Conflits de versions lors de la centralisation | Build cassé | Faible : aucune version divergente constatée le 25/11/2026 ; inventaire repris au démarrage (Task 2, Step 1), passage service par service |
| Volume de l'itération (86 `.csproj`, 9 Dockerfiles, 4 workflows, dette, anomalies) | Itération longue, revues lourdes | Modifications de `.csproj` par script ; points d'arrêt stricts ; choix ouverts tranchés dès la Task 1 |
| Validations dépendantes de GitHub (GHCR, attestation, pré-release) | Clôture retardée | D16 : validations après fusion, écarts consignés ; `gh` installé au démarrage |
| Durée de la CI (Testcontainers, E2E, 9 images) | Retour lent | Caches NuGet, npm et Docker ; matrices parallèles ; `images` hors du chemin critique des PR |
| Avertissements de nullabilité devenus erreurs | Itération rallongée | D3 : périmètre réduit, liste consignée |
| Fonctions de sécurité GitHub payantes sur dépôt privé | CodeQL ou secret scanning indisponibles | D10 : alternative Semgrep CE et gitleaks, écart consigné |
| Vulnérabilités existantes révélées par l'audit ou Trivy | CI rouge dès l'activation | Triage initial dans la note ; corrections ou exceptions datées (D9) ; jamais de désactivation silencieuse |
| Flot de PR Dependabot | Charge de revue | Groupes hebdomadaires ; mises à jour majeures traitées une par une |
| Commit de formatage massif | Historique et fusions pénibles | Commit isolé, relu à part, quand peu de branches sont ouvertes |

## Décision de sortie

Clôture quand :

- la CI est verte et bloque les régressions de qualité et de sécurité ;
- les images de `develop` sont publiées, scannées et attestées ;
- une pré-release a été produite de bout en bout ;
- la chaîne est documentée.

Le déploiement vers un environnement fera l'objet d'une itération dédiée quand une cible sera définie : il consommera les images versionnées et attestées produites ici.

## Exécution proposée

- **Point d'arrêt 1 : tâches 1 à 5 et 13** (build commun, dette, anomalies reportées).
- **Point d'arrêt 2 : tâches 6 et 7** (conteneurs, E2E).
- **Point d'arrêt 3 : tâches 8 et 9** (CI complète, sécurité du code).
- **Point d'arrêt 4 : tâches 10 à 12** (images, release, documentation) ; vérifications de publication après fusion (D16).

## Historique du plan

| Date | Modification | Origine |
| --- | --- | --- |
| 19/11/2026 | Chaîne CI/CD renforcée : CI minimale avancée à l'itération 01 (`global.json` compris) ; ajout des seuils de qualité (6.7), de la sécurité du code (6.8), des images publiées, scannées et attestées (6.9), de la release par tag (6.10) et du durcissement des workflows (6.11) ; D1 confirmé ; décisions D7 à D15 ; tâches 8 à 12 ; quatre points d'arrêt | Constat de l'utilisateur : la chaîne CI/CD doit être sérieusement mise à niveau. Choix : CD jusqu'au registre, contrôles de sécurité du code, seuils de qualité et sécurité des images |
| 25/11/2026 | Relecture avant réalisation, confrontée au dépôt : état constaté (86 `.csproj`, aucune version divergente, `GetResult()` du health check RabbitMQ, défauts `"USD"` du domaine, 3 `Skip` E2E, `gh` absent) ; Task 1, Step 2 (choix ouverts tranchés au démarrage) ; Task 2 (mesure des avertissements, retrait des propriétés communes des `.csproj`, `.editorconfig`, clé de cache) ; Task 3 étendue au health check ; Task 4 étendue aux défauts du domaine et des DTO ; Task 7 complétée (AN-08, AN-02, 3ᵉ `Skip`) ; job `e2e` sans dépendance ; nouvelle Task 13 (AN-05, AN-06, AN-07, numérotation concurrente) au point d'arrêt 1 ; D16 (validations de publication après fusion) et D17 (`.editorconfig`) ; D3, D4 et D15 précisés ; critères d'acceptation et risques complétés | Analyse du plan demandée par l'utilisateur ; corrections validées par l'utilisateur |
| 25/11/2026 | Démarrage : état GitHub complété (dépôt privé sans GHAS, `develop` non protégée) ; choix ouverts tranchés et reportés dans les Tasks 3, 4 et 13 (D18 à D21 de la note) | Task 1 ; réponses de l'utilisateur |
| 25/11/2026 | Préparation du point d'arrêt 2 : précisions des Tasks 6 et 7 (D24 à D29 de la note : émetteur Keycloak, modes d'authentification, `HEALTHCHECK`, migrations, ports, backend lent) | Orchestrateur ; D24 à D29 validées par l'utilisateur le 25/11/2026 |
| 26/11/2026 | Préparation du point d'arrêt 3 : précisions des Tasks 8 et 9 (D30 à D34 de la note : images d'infrastructure épinglées, couverture, E2E en CI, Semgrep et gitleaks, audit) | Utilisateur (D30) ; orchestrateur, D31 à D34 validées par l'utilisateur le 26/11/2026 |
| 26/11/2026 | Préparation du point d'arrêt 4 : précisions des Tasks 10 à 12 (D35 à D37 de la note : provenance par Buildx, CHANGELOG avant le tag, outils tiers sans action tierce, scan avant publication) | Utilisateur (D35, D36) ; orchestrateur (D37, validée par l'utilisateur le 26/11/2026) |
