# Iteration 06 - Notes de realisation

Industrialisation : build commun (CPM, `Directory.Build.props`), CI complète avec seuils de qualité, sécurité du code et des images, images publiées sur GHCR, release par tag, E2E déterministes, dette 7.1, 7.5, 7.6, 7.7 et anomalies reportées de l'itération 05. Plan : [planning/iteration-06-industrialisation.md](../../../planning/iteration-06-industrialisation.md).

## Portée

Réaliser 6.1 (complément), 6.2 à 6.11, 7.1, 7.5, 7.6, 7.7, 5.C.1 et 5.C.2 de `docs/PLAN_DE_TRAVAIL.md`, et corriger AN-02, AN-03, AN-05 à AN-08 ainsi que la concurrence sur la numérotation annuelle (limite de l'itération 05). Exclu : déploiement vers un environnement, publication de packages NuGet, réglage de la protection des branches (recommandation seulement).

## Decisions initiales

**Référence de base** : `d987cd0` (branche `iteration/06_industrialisation`, issue de `develop` après la fusion de la PR #8, `c662ec9`). Elle délimite le diff à relire.

Décisions du plan (voir « Choix de cadrage » du plan), reprises telles quelles sauf mention :

| ID | Décision | Statut |
| --- | --- | --- |
| D1 | GitHub Actions | Plan |
| D2 | `ci.yml` étendu : jobs `quality`, `audit`, `e2e` ; permissions minimales par job | Plan |
| D3 | `WarningsAsErrors` limité à la nullabilité ; avertissements CS86xx mesurés par solution avant activation | Plan |
| D4 | `GenerateDocumentationFile=true`, `NoWarn` CS1591 ; autres avertissements de documentation mesurés puis corrigés ou justifiés | Plan |
| D5 | Shared reste en `ProjectReference` ; ADR courte | Plan |
| D6 | Images `aspnet:10.0` / `sdk:10.0` épinglées par digest, utilisateur non root | Plan |
| D7 | Couverture coverlet + ReportGenerator, seuil par solution = valeur mesurée arrondie à l'entier inférieur, règle du cliquet | Plan |
| D8 | `dotnet format --verify-no-changes` et `ng lint` bloquants, commit de formatage initial isolé | Plan |
| D9 | Audit NuGet et npm bloquant au niveau élevé ou critique, exceptions datées dans `.github/audit-exceptions.md` | Plan |
| D10 | Sécurité du code : **dépôt privé sans GitHub Advanced Security** (réponse de l'utilisateur, 25/11/2026) : CodeQL et secret scanning indisponibles ; alternative prévue par le plan retenue : **Semgrep CE** (analyse statique, C# et TypeScript) et **gitleaks** (secrets), mêmes déclencheurs (PR vers `develop` et `main`, hebdomadaire). Dependabot (alertes et mises à jour de version) reste disponible sur un dépôt privé | Plan, variante consignée (Task 1) |
| D11 | Images publiées sur GHCR sur `push` vers `develop` et sur tag ; sur PR, build et scan sans publication | Plan |
| D12 | Trivy bloquant (`CRITICAL`, `HIGH`, `ignore-unfixed`), SBOM SPDX, attestation de provenance | Plan, à adapter (voir « Conséquences du dépôt privé ») |
| D13 | Release par tag `vX.Y.Z` sur `main`, git-cliff, version unique | Plan |
| D14 | Durcissement des workflows (permissions minimales, actions épinglées par SHA, pas de `pull_request_target`) | Plan |
| D15 | PR complète (hors `images`) en moins de 20 min ; caches NuGet, npm, Docker | Plan |
| D16 | Validations de publication (GHCR, attestation, SBOM, pré-release) après fusion dans `develop` | Plan |
| D17 | `.editorconfig` racine créé avant le commit de formatage initial | Plan |
| D18 | 7.7 : à la fermeture du canal d'un consommateur, **recréation du canal et du consommateur** dans le processus (nouvelle tentative avec attente croissante bornée), sans arrêt de l'application ; acquittement manuel conservé, aucun message perdu | Utilisateur (Task 1, Step 2, 25/11/2026) |
| D19 | Devise de Billing : **`"USD"` remplacé par `"XOF"` codé en dur** dans `Invoice`, `CreateInvoiceCommand`, `UpdateInvoiceCommand`, `CreateInvoiceRequest` et `UpdateInvoiceRequest` (pas d'option de devise globale) ; le brouillon automatique garde l'option typée `Billing:DraftInvoice:{Currency, DefaultAmount}` validée au démarrage (`ValidateOnStart`), devise par défaut XOF (Task 4, Step 1) | Utilisateur (Task 1, Step 2, 25/11/2026) |
| D20 | Montants XOF (0 décimale, ISO 4217) : **rejet** par validation (400) d'un montant ayant plus de décimales que la devise n'en autorise ; aucun arrondi silencieux | Utilisateur (Task 1, Step 2, 25/11/2026) |
| D21 | Numérotation annuelle concurrente (Patient, Staff, Billing) : **compteur PostgreSQL par année**, incrémenté atomiquement (`INSERT … ON CONFLICT DO UPDATE … RETURNING`), migration EF par service ; des trous de numérotation restent possibles si la transaction de création échoue après l'incrément | Utilisateur (Task 1, Step 2, 25/11/2026) |
| D22 | Validations allégées par tâche : à partir de la Task 13, Step 4, l'implémenteur ne lance que les tests unitaires des solutions qu'il touche ; les tests d'intégration (WSL, Testcontainers) sont lancés en **une seule passe à chaque point d'arrêt**, sur toutes les solutions touchées depuis le point d'arrêt précédent, avant le compte rendu à l'utilisateur | Utilisateur (25/11/2026, durée des lots) |
| D23 | Démarrage de l'hôte consommateur sans courtier : la reprise de D18 est étendue au démarrage. Si RabbitMQ est injoignable, `StartAsync` ne fait plus échouer l'application : la connexion et les abonnements sont établis en arrière-plan avec la même attente croissante bornée (1 s à 30 s), jusqu'au succès ou à l'arrêt de l'hôte. Billing, MedicalRecords et Notification démarrent donc sans RabbitMQ (critère 7.1) | Utilisateur (point d'arrêt 1, 25/11/2026) |
| D24 | Émetteur Keycloak unique vu de l'hôte et des conteneurs : `docker-compose.yml` fixe `KC_HOSTNAME=http://localhost:8080` et `KC_HOSTNAME_BACKCHANNEL_DYNAMIC=true` ; dans le compose « full », API et Gateway ont `Authentication__Authority=http://keycloak:8080/realms/healthy` et `Authentication__RequireHttpsMetadata=false`. Un jeton obtenu depuis l'hôte (`iss` = `http://localhost:8080/realms/healthy`) est ainsi accepté par les conteneurs, qui lisent les métadonnées et les clés par le réseau interne | Orchestrateur (préparation du point d'arrêt 2), validé par l'utilisateur le 25/11/2026 |
| D25 | Deux modes d'authentification sur le compose « full » : conteneurs en `ASPNETCORE_ENVIRONMENT=Development` (pile locale) ; mode **Keycloak** par défaut (`Authentication__Authority: ${HEALTHY_AUTH_AUTHORITY-http://keycloak:8080/realms/healthy}`) ; mode **Development** en lançant avec `HEALTHY_AUTH_AUTHORITY=` (vide : schéma de développement existant, rôle `Admin` via la clé de configuration existante de `DevelopmentAuthenticationHandler`). Côté E2E, `E2E:AuthMode` (`Development` \| `Keycloak`) ; en mode Keycloak la fixture obtient le jeton par *password grant* | Orchestrateur, validé par l'utilisateur le 25/11/2026 |
| D26 | `HEALTHCHECK` des images .NET : l'image `aspnet:10.0` ne contient ni `curl` ni `wget` ; `curl` est installé dans l'étape finale (`apt-get install --no-install-recommends`, listes apt supprimées). Dashboard : `wget` de l'image Alpine | Orchestrateur, validé par l'utilisateur le 25/11/2026 |
| D27 | Migrations : un service `migrations` construit par `docker/migrations/Dockerfile` (10ᵉ Dockerfile, écart au « 9 Dockerfiles » du plan) : 7 *bundles* `dotnet ef migrations bundle` (outil `dotnet-ef` 10.0.6, aligné sur EF Core) exécutés en séquence ; les API en dépendent par `service_completed_successfully` | Orchestrateur, validé par l'utilisateur le 25/11/2026 |
| D28 | Réseau du compose « full » : conteneurs en HTTP sur le port 8080 (défaut .NET 10), sans HTTPS ; ports hôte = ports HTTP de `launchSettings.json` (Gateway 5160, Appointment 5164, Patient 5165, Inventory 5166, MedicalRecords 5167, Staff 5168, Billing 5170, Notification 5171) ; Dashboard sur 4300 (4200 reste à `ng serve`) servi par `nginxinc/nginx-unprivileged:alpine` (non root par construction, variante de `nginx:alpine` du plan) ; destinations YARP surchargées par variables d'environnement vers `http://<service>:8080` | Orchestrateur, validé par l'utilisateur le 25/11/2026 |
| D29 | Backend lent (3ᵉ `Skip`) : simulé par `docker compose pause billing-api` (le noyau accepte la connexion, la requête n'obtient pas de réponse), sans code de test dans les API ; la Gateway répond 504 à l'expiration de l'`ActivityTimeout` existant (30 s) ; état restauré (`unpause`) dans un `finally`. Les tests qui pilotent Docker (arrêt, pause) sont regroupés dans une collection xUnit non parallèle | Orchestrateur, validé par l'utilisateur le 25/11/2026 |
| D30 | Images d'infrastructure du compose (`postgres:16-alpine`, `rabbitmq:3-management-alpine`, `redis:7-alpine`, `quay.io/keycloak/keycloak:25.0`) **épinglées par digest** (`image: <nom>:<tag>@sha256:…`, tag conservé pour la lisibilité) ; Dependabot les suit par l'écosystème `docker-compose`. Les images démarrées par Testcontainers dans les tests restent hors champ | Utilisateur (26/11/2026, ouverture du point d'arrêt 3) |
| D31 | Couverture (D7) : seuil bloquant appliqué à la couverture **de lignes des tests unitaires** par solution, dans le job `backend` (collecteur `XPlat Code Coverage`, ReportGenerator en outil local épinglé dans `.config/dotnet-tools.json`) ; seuils dans `.github/coverage-thresholds.json` (`{ "<Solution>": <entier> }`), valeur mesurée arrondie à l'entier inférieur ; couverture du job `integration` collectée et publiée dans le résumé, **non bloquante** | Orchestrateur (préparation du point d'arrêt 3), validé par l'utilisateur le 26/11/2026 |
| D32 | Job `e2e` de la CI en mode **Keycloak** seulement (mode par défaut du compose « full ») ; le mode Development reste une vérification locale (D15 : un seul `up` par exécution) | Orchestrateur, validé par l'utilisateur le 26/11/2026 |
| D33 | Task 9 selon D10 : workflow `.github/workflows/code-security.yml` (au lieu de `codeql.yml`), déclencheurs PR vers `develop` et `main`, hebdomadaire et `workflow_dispatch`, `permissions: contents: read`. Job `semgrep` : image `semgrep/semgrep` épinglée par digest, `semgrep scan --config p/default --error --severity ERROR` (bloquant sur `ERROR`), SARIF en artefact et synthèse dans le résumé (pas d'envoi en code scanning sans GHAS). Job `gitleaks` : binaire de release à version fixe, **somme SHA-256 vérifiée** (pas de `gitleaks-action`, qui exige une licence pour les comptes d'organisation), historique complet (`fetch-depth: 0`), `.gitleaks.toml` étendant la configuration par défaut avec une liste d'autorisation limitée aux identifiants de développement documentés (realm, compose). Constats triés : corrigés, ou ignorés avec justification (`nosemgrep`, allowlist) consignée dans la note | Orchestrateur, validé par l'utilisateur le 26/11/2026 |
| D34 | Audit (D9) : `dotnet list <solution> package --vulnerable --include-transitive --format json` par solution et `npm audit --json` (Dashboard), analysés par un script (`bash` + `jq`) ; échec sur `High` ou `Critical` sauf avis listé dans le tableau de `.github/audit-exceptions.md` (colonnes : identifiant d'avis GHSA ou CVE, package, justification, date de réexamen) ; une exception dont la date de réexamen est dépassée ne s'applique plus | Orchestrateur, validé par l'utilisateur le 26/11/2026 |
| D35 | Provenance des images (point ouvert de D12) : **provenance SLSA (`provenance: mode=max`) et SBOM SPDX (`sbom: true`) attachées par Buildx**, vérifiées par `docker buildx imagetools inspect` ; ni `actions/attest-build-provenance` (indisponible sur un dépôt privé hors GitHub Enterprise Cloud), ni signature Sigstore publique, ni cosign à clé. Task 10, Step 4 et la vérification du Step 5 sont adaptés en conséquence ; le job de publication n'a ni `id-token: write` ni `attestations: write` | Utilisateur (26/11/2026, ouverture du point d'arrêt 4) |
| D36 | `CHANGELOG.md` généré par git-cliff **avant le tag**, sur une branche `release/vX.Y.Z` fusionnée dans `develop` par PR, puis PR `develop` → `main` qui prépare la version (procédure dans `docs/CHAINE_CI_CD.md`) ; `release.yml` ne modifie pas le dépôt (`contents: write` limité à la création de la GitHub Release, aucune PR ouverte par le workflow) et vérifie que la section de la version existe dans `CHANGELOG.md` du commit tagué | Utilisateur (26/11/2026, ouverture du point d'arrêt 4) |
| D37 | Outils tiers sans action tierce, comme D33 : Trivy lancé par son image `aquasec/trivy` épinglée par digest, git-cliff par son binaire de release à version fixe avec somme SHA-256 vérifiée. Seules les actions officielles `docker/*` (`setup-buildx`, `login`, `metadata`, `build-push`) sont ajoutées, épinglées par SHA. Images nommées `ghcr.io/shaykh/healthy-<composant>` (minuscules imposées par GHCR), paquets privés (défaut) ; **scan avant publication** : une image avec une vulnérabilité `CRITICAL` ou `HIGH` corrigeable n'est jamais poussée | Orchestrateur (préparation du point d'arrêt 4), validé par l'utilisateur le 26/11/2026 |

## Etat GitHub au demarrage (Task 1, Step 1)

| Élément | Constat |
| --- | --- |
| Visibilité du dépôt | Privé, sans GitHub Advanced Security (utilisateur, 25/11/2026) |
| Protection de `develop` | Aucune règle (utilisateur, 25/11/2026) |
| CLI `gh` | Installée le 25/11/2026 (`winget install GitHub.cli`), non authentifiée : facultative ; les informations GitHub (durées, résultats de PR) sont fournies par l'utilisateur et les actions GitHub faites par lui |
| Durée actuelle de la CI (référence D15) | **≈ 12 min** (dernier run vert, PR #8 ; relevé par l'utilisateur le 25/11/2026), jobs `backend`, `integration`, `frontend`. Marge vers la cible de 20 min : ≈ 8 min pour `quality`, `audit` et `e2e` (jobs parallèles) |

### Conséquences du dépôt privé

- **D10** : CodeQL, secret scanning et push protection indisponibles → Semgrep CE et gitleaks (Task 9). Task 9, Step 4 se limite aux alertes Dependabot.
- **D12 / Task 10, Step 3** : l'envoi des résultats SARIF de Trivy à l'onglet Sécurité (code scanning) est indisponible → résultats publiés en artefact et dans le résumé du job.
- **D12 / Task 10, Step 4 (point ouvert)** : les attestations d'artefacts GitHub (`actions/attest-build-provenance`, `gh attestation verify`) ne sont disponibles sur un dépôt privé qu'avec GitHub Enterprise Cloud. À trancher avant le point d'arrêt 4 ; alternative envisagée : provenance SLSA et SBOM attachées à l'image par Buildx (`provenance: mode=max`, `sbom: true`), vérifiées par `docker buildx imagetools inspect` (pas de signature Sigstore publique, qui exposerait le nom du dépôt privé dans le journal de transparence public).
- **Protection des branches** (Task 12, Step 4) : sur un dépôt privé, les règles de protection exigent un plan GitHub Pro, Team ou Enterprise ; à vérifier au moment de la recommandation.
- **Minutes GitHub Actions** : un dépôt privé consomme le quota de minutes du compte (2 000 min/mois en offre gratuite) ; le job `e2e` et la matrice `images` pèsent lourd. Risque ajouté, mesuré à la Task 8 (D15).

## Validations attendues

| Quand | Commande |
| --- | --- |
| Chaque tâche backend | `dotnet test Healthy.<S>/Healthy.<S>.slnx --filter "Category!=Integration"` sur les solutions touchées |
| Task 2 | toutes les solutions vertes ; `git grep -n 'Version="' -- "*.csproj"` et `git grep -n '<TargetFramework>' -- "*.csproj"` vides hors exceptions motivées |
| Tasks 3, 4, 13 | tests d'intégration sous WSL (`--filter "Category=Integration"`) des solutions touchées |
| Tasks 6, 7 | `docker compose -f docker-compose.yml -f docker-compose.full.yml up -d --build` (sous WSL) ; `Healthy.E2E` vert dans les deux modes |
| Tasks 8 à 11 | PR de test sur GitHub ; validations de publication après fusion (D16) |
| Fin d'itération | `git grep -nE "uses: [^@]+@(v[0-9]|main|master)" -- .github/workflows` vide ; revue unique en contexte vierge (règle de l'itération 05, D16 de sa note) |

## Avancement des taches

| Tâche | Statut |
| --- | --- |
| Task 1 : trace et choix ouverts | Fait (25/11/2026) |
| Task 2 : CPM et propriétés communes | Fait, validé au point d'arrêt 1 (commit `e1341e5`) |
| Task 3 : dette du publisher (7.1, 7.7) | Fait, validé au point d'arrêt 1 (commits `e1341e5` et `4365624` pour D23) |
| Task 4 : devise et montant du brouillon (7.5) | Fait, validé au point d'arrêt 1 (commit `e1341e5`) |
| Task 5 : liveness (7.6) | Fait, validé au point d'arrêt 1 (commit `e1341e5`) |
| Task 13 : anomalies reportées | Fait, validé au point d'arrêt 1 (commit `e1341e5`) ; rouge du Step 4 et intégration constatés à la passe groupée |
| Task 6 : Dockerfiles et compose « full » | Fait, validé au point d'arrêt 2 (commit `45a641d`) |
| Task 7 : E2E déterministes | Fait, validé au point d'arrêt 2 (commit `45a641d`) |
| Task 8 : CI complète | Fait, Steps 1 à 4, validé au point d'arrêt 3 (commits `b612727` formatage seul, puis `1108b02`) ; Step 5 (PR de test et PR fautive) à faire par l'utilisateur sur GitHub |
| Task 9 : sécurité du code | Fait, Steps 1 à 3, validé au point d'arrêt 3 (commit `1108b02`) ; Steps 4 et 5 à faire par l'utilisateur sur GitHub |
| Task 10 : images | Fait, Steps 1 à 4 (à valider au point d'arrêt 4) ; Step 5 (publication et vérification) à faire par l'utilisateur après la fusion (D16) |
| Task 11 : release | Fait, Steps 1 à 3 (à valider au point d'arrêt 4) ; Step 4 (pré-version `v0.1.0-rc.1`) à faire par l'utilisateur après les fusions (D16) |
| Task 12 : documentation et clôture | Fait, Steps 1 à 3, 5 et 6 ; Step 4 : recommandation rédigée, décision de l'utilisateur à consigner. **Itération non close** (voir « Décision de sortie ») |

## Avancement Task 2 : Central Package Management et propriétés communes (6.2, 6.3)

### Livré

- `Directory.Packages.props` : `ManagePackageVersionsCentrally=true`, 44 `PackageVersion` (le commentaire GHSA-v5pm-xwqc-g5wc sur `Microsoft.OpenApi` 2.7.5 y a été déplacé). Les 86 `.csproj` n'ont plus d'attribut `Version` (les `PrivateAssets` / `IncludeAssets` restent dans les `.csproj`).
- `Directory.Build.props` : `TargetFramework=net10.0`, `LangVersion=latest`, `Nullable`, `ImplicitUsings`, `IsPackable=false`, `WarningsAsErrors=nullable` (D3), `EnableNETAnalyzers=true` (niveau par défaut, sans `AnalysisMode`), `GenerateDocumentationFile=true` avec `NoWarn=CS1591;CS1573` (D4), `ContinuousIntegrationBuild=true` quand `GITHUB_ACTIONS=true`.
- 86 `.csproj` modifiés par script (Perl en mode octets : fins de ligne CRLF de la copie de travail et BOM de `Healthy.Shared.IntegrationEvents.csproj` préservés ; `git diff --stat` ne montre que les lignes visées). Retirés : `TargetFramework`, `Nullable`, `ImplicitUsings` (86 chacun), `IsPackable=false` (52, identique à la valeur commune), blocs `PropertyGroup` devenus vides.
- `.editorconfig` racine (D17) : `end_of_line` **non fixé** (correction de l’orchestrateur : avec `lf`, `dotnet format --verify-no-changes` échouerait sur les copies de travail Windows en CRLF dues à `core.autocrlf` ; git normalise en LF au stockage), `charset = utf-8` (le commit de formatage de la Task 8 retirera le BOM des 73 fichiers `.cs` qui en ont un sur 752), indentation 4 espaces (2 pour json/yaml/csproj/props/slnx/xml), règles C# au plus `suggestion` (espaces de noms à portée de fichier, `using` hors de l'espace de noms avec `System` en premier, Allman, `var`, pas de `this.`, champs privés `_camelCase`, interfaces `I`). Style constaté : 660 espaces de noms à portée de fichier, Allman, 4 036 `var`, 308 champs privés `_x` contre 43 sans préfixe. `dotnet format` **non lancé** (commit de formatage séparé, Task 8). Le `.editorconfig` du Dashboard est conservé (`root = true`).
- `ci.yml` : clé de cache NuGet `hashFiles('Directory.Packages.props', '**/*.csproj')` dans les jobs `backend` et `integration` (rien d'autre modifié).

### Step 1 : inventaire

44 packages distincts, **aucune version divergente** (aucun choix de « version la plus haute » à consigner). Aucun `PackageReference` sans version avant la modification.

### Step 2 : avertissements mesurés avant activation

Mesure sur `develop` + état de départ (`dotnet build <solution> --no-incremental`, nullabilité déjà activée dans tous les projets). Colonne « Avec doc XML » : même build avec `-p:GenerateDocumentationFile=true` (comptage par emplacement distinct ; les avertissements de Shared se retrouvent dans chaque solution de service qui le référence).

| Solution | Avertissements avant | dont CS86xx | Avec doc XML : CS1591 | CS1573 | CS1572 | CS1574 | Après (état final) |
| --- | --- | --- | --- | --- | --- | --- | --- |
| Shared | 0 | 0 | 573 | 5 (projet de tests) | 0 | 1 | 0 |
| Patient | 0 | 0 | 407 | 0 | 0 | 1 (Shared) | 0 |
| Staff | 0 | 0 | 396 | 0 | 0 | 1 (Shared) | 0 |
| Appointment | 1 | 1 (CS8604) | 587 | 17 | 2 | 1 (Shared) | 0 |
| Billing | 0 | 0 | 417 | 8 | 0 | 1 (Shared) | 0 |
| Inventory | 0 | 0 | 454 | 0 | 0 | 1 (Shared) | 0 |
| MedicalRecords | 0 | 0 | 438 | 0 | 0 | 1 (Shared) | 0 |
| Notification | 0 | 0 | 307 | 0 | 0 | 1 (Shared) | 0 |
| Gateway | 0 | 0 | 196 | 0 | 0 | 1 (Shared) | 0 |
| E2E | 0 | 0 | 19 | 0 | 0 | 0 | 0 |

Aucune autre erreur CS86xx : le seuil d'arrêt (> 30 par solution) n'est pas approché, pas de `NoWarn` sur la nullabilité.

### Corrections et `NoWarn` (D3, D4)

- **CS8604 (1)** : `AppointmentsApiTests.cs`, `GetString()!` avant `ShouldContain` (test d'intégration Appointment, nullabilité mécanique).
- **CS1574 (1)** : `OutboxProcessorServiceCollectionExtensions.cs`, `cref` non résolu vers `IMessagePublisher` remplacé par `<c>IMessagePublisher</c>`.
- **CS1572 (2)** : `AppointmentsController.cs`, balises `param` pour `staffCode` et `reason`, paramètres inexistants, supprimées.
- **CS1573 : `NoWarn`** (25 occurrences dans le code de production : contrôleur Appointment 12 sur les `handler`/`request`, `Appointment.CreateAsync` 5, `Invoice.Create` 8). Justification : commentaires volontairement partiels (paramètres injectés ou évidents non documentés) ; la documentation XML sera reprise à l'itération 08, et `Invoice.Create` est modifiée à la Task 4 (éviter les conflits). Les 5 occurrences des tests de Shared disparaissent avec le choix ci-dessous.
- **CS1591 : `NoWarn`** (plan D4, itération 08).

### Exceptions conservées dans les `.csproj` (motivées)

| Projet | Propriété conservée | Motif |
| --- | --- | --- |
| `Healthy.Gateway.csproj` | `RootNamespace`, `AssemblyName` | Spécifiques au projet |
| `Healthy.Shared.Web.csproj` | `OutputType=Library` | Spécifique (SDK Web utilisé comme bibliothèque) |
| `Healthy.Shared.Testing.csproj` | `IsTestProject=false` | Bibliothèque de tests sans tests |

`git grep -n 'Version="' -- "*.csproj"` et `git grep -n '<TargetFramework>' -- "*.csproj"` : vides.

### Choix

- **Projets de tests** : pas de documentation XML (`GenerateDocumentationFile=false` pour les projets dont le nom finit par `Tests` ou `.Testing`, condition sur `MSBuildProjectName` car `IsTestProject` n'est pas encore défini à l'import de `Directory.Build.props`). Elle n'est pas publiée et ajoutait du bruit (5 CS1573 dans Shared).
- **`IsPackable=false` global** : aucun package NuGet n'est publié (hors périmètre de l'itération) ; identique à la valeur des 52 projets qui le déclaraient. Les projets `src` non marqués (jusque-là implicitement packables) ne le sont plus, sans effet sur le build.
- **`LangVersion=latest`** : équivalent à la valeur par défaut de net10.0 avec le SDK épinglé par `global.json`.
- **Avertissements nouveaux** : aucun nouvel avertissement n'est devenu erreur hors nullabilité.

### Vérifications

| Commande | Résultat |
| --- | --- |
| `dotnet build Healthy.<S>/Healthy.<S>.slnx --no-incremental` (10 solutions, E2E comprise) | 0 avertissement, 0 erreur partout |
| `dotnet test Healthy.<S>/Healthy.<S>.slnx --filter "Category!=Integration"` | Shared 305, Patient 141, Staff 116, Appointment 247, Billing 128, Inventory 107, MedicalRecords 107, Notification 65, Gateway 14 : 0 échec. E2E : build seulement |
| Fichier XML de documentation généré (ex. `Healthy.Shared.Domain.xml`) | Présent |

Non vérifié ici : la CI sur GitHub (clé de cache) ; à constater à la première exécution. Les tests d'intégration (Docker) n'ont pas été relancés ; leur compilation est couverte par le build.

## Avancement Task 3 : dette du publisher (7.1) et reprise du consommateur (7.7)

### Livré

- **Publisher (Step 1)** : `RabbitMQMessagePublisher` ne se connecte plus dans son constructeur (suppression des trois `GetAwaiter().GetResult()`). Connexion, canal et déclaration de l'exchange sont paresseux, à la première publication (`GetChannelAsync` puis `EnsureChannelAsync`) ; l'exchange est déclaré **une fois par canal**, à sa création, dans `EnsureChannelAsync` (le bloc de recréation redondant de `PublishCoreAsync` est supprimé). Un canal dont la création ou la déclaration échoue est libéré. `IDisposable` est remplacé par `IAsyncDisposable` (`DisposeAsync` idempotent, sous le sémaphore de connexion) ; les usages des tests d'intégration de Shared (`SmokeTests`, `OutboxProcessorInstance`) passent en `await using` / `DisposeAsync`. Les services enregistrent le publisher en singleton : le conteneur de services appelle `DisposeAsync`.
- **Health check (Step 2)** : plus de singleton `IConnection` créé de façon synchrone. Nouvelle classe interne `RabbitMqHealthConnectionProvider` (Shared.HealthChecks) : connexion partagée, ouverte paresseusement par la sonde elle-même (`CreateConnectionAsync` avec jeton borné à 5 s), rouverte si elle est fermée, libérée par le conteneur. `AddRabbitMQ` utilise la surcharge à fabrique asynchrone, `failureStatus: Degraded`, tag `rabbitmq` et `timeout: 5 s` (jusqu'ici aucun délai n'était posé sur l'enregistrement de la sonde).
- **Reprise du consommateur (Step 4, D18)** : `RabbitMQIntegrationEventConsumerHost`. La création du canal, la déclaration de la topologie et `BasicConsume` (acquittement manuel conservé) sont extraites dans `StartSubscriptionAsync`, appelée au démarrage et par la reprise. `_channels` devient un `ConcurrentDictionary<file, canal>` (canal courant par abonnement). À la fermeture d'un canal (`ChannelShutdownAsync`, quel que soit l'initiateur) alors que l'hôte ne s'arrête pas et que la connexion est ouverte, `RecoverSubscriptionAsync` (une seule par file, hors du thread de l'événement) libère l'ancien canal puis recrée canal et consommateur, avec une attente croissante bornée : 1 s, 2 s, 4 s, 8 s, 16 s, puis 30 s (`NextRecoveryDelay`), jusqu'au succès ou à l'arrêt de l'hôte (`StopAsync` annule l'attente et attend les reprises). Journaux : `Warning` à la fermeture, `Warning` par tentative échouée, `Information` à la reprise. Le message `Critical` et la doc XML de `ForwardAsync` (« consommateur arrêté jusqu'au redémarrage », REV-01-019) sont mis à jour.
- Accès de test : `InternalsVisibleTo Healthy.Shared.Infrastructure.IntegrationTests` (csproj Infrastructure) et `internal IReadOnlyCollection<IChannel> ConsumerChannels` sur l'hôte.
- Documentation mise à jour : `docs/events/catalogue-evenements.md` (cas du canal fermé ; limite « publisher qui se connecte dans son constructeur » levée), `docs/RUNBOOKS.md` (procédure de la file en conflit : plus de redémarrage d'instance nécessaire), `README.md`.

### Tests ajoutés

| Test | Fichier | Rôle |
| --- | --- | --- |
| `Given_BrokerUnreachable_When_CreatingPublisher_Then_DoesNotThrowAndDoesNotBlock`, `Given_PublisherNeverConnected_When_DisposedAsynchronously_Then_Completes`, `Given_BrokerUnreachable_When_Publishing_Then_FailsAtPublicationNotAtCreation` | `Healthy.Shared.Infrastructure.Tests/Messaging/RabbitMQMessagePublisherLazyInitializationTests.cs` | Step 1 |
| `Given_RabbitMqConfigured_When_AddingHealthChecks_Then_NoSynchronousConnectionSingletonAndProbeHasFiveSecondTimeout`, `Given_BrokerStopped_When_ApplicationStartsAndHealthIsRequested_Then_RespondsDegradedWithinProbeTimeout` | `Healthy.Shared.Web.Tests/HealthChecks/RabbitMqHealthCheckTests.cs` | Steps 2 et 3 |
| `Given_InitialDelay_When_ComputingNext_Then_Doubles`, `Given_DelayNearCeiling_When_ComputingNext_Then_CappedAtThirtySeconds` | `Healthy.Shared.Infrastructure.Tests/Messaging/ConsumerRecoveryDelayTests.cs` | Attente croissante bornée |
| `Given_ConsumerChannelForciblyClosed_When_MessagePublishedAfterwards_Then_ItIsConsumed` | `Healthy.Shared.Infrastructure.IntegrationTests/Messaging/ConsumerChannelRecoveryTests.cs` (`Category=Integration`, collection `Integration`, `MessagingTestNames`, aucun `healthy.exchange`) | Step 4 |

`Healthy.Shared.Web.Tests` référence désormais `Healthy.Shared.HealthChecks`.

### Preuve du rouge

- Publisher : `Given_BrokerUnreachable_When_CreatingPublisher_…` échouait avant le correctif (`BrokerUnreachableException` levée par le constructeur ; 1 échec sur 1) ; vert après.
- Health check : `…NoSynchronousConnectionSingletonAndProbeHasFiveSecondTimeout` échouait avant (un singleton `IConnection` était enregistré) ; vert après. Le second test (`…RespondsDegradedWithinProbeTimeout`) était **déjà vert** avant le correctif : l'exception de la création synchrone était rattrapée par le service de health check et rendue en `Degraded` (port fermé, refus immédiat). Il verrouille le comportement attendu (démarrage et réponse `Degraded` en moins de 5 s) ; la preuve du rouge de ce step repose donc sur la structure (pas de connexion synchrone, délai de 5 s posé).
- Reprise du consommateur : test d'intégration rouge sous WSL avant le correctif (`TimeoutException : Condition not satisfied within 00:00:30`, le second message n'est jamais consommé) ; vert après (1 s).

### Choix (Step 3 : niveau du test)

Hôte Kestrel réel sur `127.0.0.1:0` dans `Healthy.Shared.Web.Tests`, sans package supplémentaire : `AddApiHealthChecks` avec PostgreSQL et RabbitMQ sur des ports fermés, point d'accès de test limité à la sonde `rabbitmq` (sinon PostgreSQL absent rend le rapport global `Unhealthy`). C'est le plus simple qui exerce le vrai pipeline de health checks sans Docker. Le démarrage de l'API sans courtier est couvert, côté publisher, par le test de construction.

### Écarts et points à valider

- **Démarrage de l'hôte consommateur sans courtier** (levé par le Step 5, D23, voir ci-dessous) : `StartAsync` restait en échec rapide si le courtier est injoignable au démarrage (comportement inchangé, hors texte de la Task 3) ; D18 ne vise que la fermeture du canal. Les services consommateurs (Billing, MedicalRecords, Notification) ne démarrent donc pas sans RabbitMQ ; le critère « une API démarre sans RabbitMQ » est tenu pour le publisher et le health check (7.1), pas pour ces trois consommateurs. À arbitrer au point d'arrêt 1 (reprise du démarrage par la même boucle de nouvelle tentative : changement mineur).
- **Coupure de connexion** : la reprise ne se déclenche pas quand la connexion est fermée (la récupération automatique du client recrée alors canaux et consommateurs) ; non couverte par un test d'intégration dédié (le test force la fermeture du seul canal).
- Les tests d'intégration des services (Patient, Billing...) n'ont pas été relancés : leur code n'est pas modifié (le publisher y est utilisé via l'outbox).

### Step 5 (D23) : démarrage sans courtier

**Livré** (`RabbitMQIntegrationEventConsumerHost`) :
- `StartAsync` ne lève plus si RabbitMQ est injoignable. Il fait une première tentative de connexion et d'abonnement bornée à 5 s (`StartupAttemptTimeout`) ; en cas d'échec (hors annulation du jeton d'arrêt), il journalise un `Warning` et lance `ConnectInBackgroundAsync` (tâche `_startup`), qui boucle avec l'attente croissante de D18 (`RecoveryInitialDelay` puis `NextRecoveryDelay` : 1 s, 2 s, ... 30 s ; pas de seconde politique), `Warning` par tentative échouée, `Information` à la connexion (`EnsureConnectionAsync`) puis à la fin du démarrage en arrière-plan, jusqu'au succès ou à l'arrêt.
- `ConnectAndSubscribeAsync` (commun au premier essai et à la tâche de fond) ne démarre que les abonnements sans canal : un échec partiel est repris sans dupliquer les consommateurs.
- `StopAsync` annule `_stopping` (interrompt l'attente) et attend `_startup` avec les reprises de canal. Connecté, le comportement est inchangé (reprise par canal D18, récupération automatique du client).
- Doc : XML de `StartAsync` ; `docs/events/catalogue-evenements.md` section 5 (puce « Démarrage sans courtier »). `README.md` et `docs/RUNBOOKS.md` ne décrivent pas l'échec au démarrage : inchangés.

**Tests** :
- Unitaire : `Given_BrokerUnreachable_When_Starting_Then_StartCompletesWithoutExceptionAndStopCompletes` (`Healthy.Shared.Infrastructure.Tests/Messaging/RabbitMQIntegrationEventConsumerHostTests.cs` ; port local fermé, `StartAsync` sans exception en moins de 10 s, `Warning` journalisé, `StopAsync` termine, aucun canal).
- Intégration (**à lancer par l'orchestrateur, D22**) : `Given_BrokerUnavailableAtStartup_When_BrokerStartsLaterAndMessagePublished_Then_HostConnectsAndConsumesIt` (`Healthy.Shared.Infrastructure.IntegrationTests/Messaging/ConsumerStartupWithoutBrokerTests.cs`, `Category=Integration`, collection `Integration`, `MessagingTestNames`). Méthode : port local libre réservé puis libéré ; l'hôte démarre contre ce port fermé ; un conteneur RabbitMQ **dédié** (`RabbitMqBuilder`, `WithPortBinding(port, 5672)`) est ensuite démarré sur ce port (le conteneur partagé de la collection n'est pas arrêté) ; le test attend la création du canal puis un message publié est consommé (délai 120 s). Fragilité résiduelle : un autre processus peut prendre le port entre sa libération et le démarrage du conteneur (peu probable).

**Preuve du rouge** : le test unitaire échouait avec le comportement d'avant (en rétablissant temporairement le `throw` dans le `catch` de `StartAsync`, équivalent à l'ancien échec rapide) : `StartAsync` levait `BrokerUnreachableException` (`Shouldly.ShouldAssertException : host.StartAsync(...)`). Vert avec le correctif (1 test, 2 s). Le test d'intégration n'a pas été exécuté.

**Écart / choix** : la première tentative est faite dans `StartAsync` (bornée à 5 s) plutôt que tout en arrière-plan, pour conserver le comportement actuel quand le courtier est disponible (canaux et consommateurs prêts au retour de `StartAsync`, sur lequel s'appuient les tests existants) ; la borne de 5 s (même valeur que la sonde de santé) est la seule valeur ajoutée.

## Avancement Task 5 : liveness (7.6)

### Livré

- **Gateway** : `HealthCheckExtensions.MapGatewayHealthEndpoints` (remplace le bloc de `Program.cs`) : `/health/live` (`Predicate = _ => false`, aucune sonde, 200, corps `Healthy`), `/health` (agrégé, 200 si tout est sain sinon 503, JSON inchangé) et `/health/ready` (mêmes options, alias), tous anonymes. Aucun conflit avec les routes YARP (toutes sous `/api/...`).
- **API** : `ApiDefaultsExtensions.UseSharedApiDefaults` mappe `/health/live` (aucune sonde), `/health/ready` (alias de `/health`) et `/health`, anonymes. Les 7 API en bénéficient sans modification.
- Les sondes de la Gateway vers les backends continuent d'appeler `/health` des backends (inchangé ; `/health/ready` y est un alias).
- Docs : `README.md`, `Healthy.Gateway/README.md`, `docs/RUNBOOKS.md` (section Gateway). La Task 6 (`HEALTHCHECK` Docker sur `/health/live`) peut s'appuyer dessus.

### Tests ajoutés et preuve du rouge

- `Healthy.Gateway.Tests/Health/GatewayHealthEndpointsTests.cs` (3 tests : live 200 sans backend ; ready identique à `/health` (503, mêmes entrées) ; live et ready anonymes avec `Authority` renseignée) : 3 échecs avant, 3 verts après.
- `Healthy.Shared.Web.Tests/ApiDefaults/ApiHealthEndpointsTests.cs` (3 tests sur hôte Kestrel : sonde en échec, live 200, `/health` et `/health/ready` 503 ; sonde saine, 200) : 3 échecs avant, 3 verts après.

### Écarts

Aucun.

### Vérifications (Tasks 3 et 5)

| Commande | Résultat |
| --- | --- |
| `dotnet test <solution> --filter "Category!=Integration"` | Shared 315 (305 + 10), Gateway 17 (14 + 3), Patient 141, Staff 116, Appointment 247, Billing 128, Inventory 107, MedicalRecords 107, Notification 65 : 0 échec |
| `dotnet test Healthy.Shared/Healthy.Shared.slnx --filter "Category=Integration"` (WSL) | 39 réussis (dont `ConsumerChannelRecoveryTests`), 0 échec |

## Avancement Task 4 : devise et montant du brouillon de facture (7.5, AN-03)

### Livré

- **Devise XOF par défaut (D19)** : `"USD"` remplacé par `"XOF"` dans `Invoice` (propriété et paramètre de `Create`), `CreateInvoiceCommand`, `UpdateInvoiceCommand`, `CreateInvoiceRequest` et `UpdateInvoiceRequest`.
- **Option typée du brouillon** : `DraftInvoiceOptions` (`Billing:DraftInvoice:{Currency, DefaultAmount}`, défauts `XOF` et `0`) et `DraftInvoiceOptionsValidator` (`IValidateOptions`) dans `Healthy.Billing.Application/IntegrationEvents/DraftInvoiceOptions.cs`. Enregistrement dans `AddApplicationServices` : `AddOptions<DraftInvoiceOptions>().BindConfiguration(...).ValidateOnStart()`. Le démarrage échoue (`OptionsValidationException`) si la devise est vide ou dépasse 10 caractères, si le montant est négatif ou si un montant XOF a des décimales : le brouillon automatique ne peut donc pas échouer silencieusement. `AppointmentCompletedIntegrationEventHandler` lit l'option (`IOptions<DraftInvoiceOptions>`, nouveau paramètre avant le logger). Section ajoutée à `appsettings.json` de l'API Billing.
- **Règle de précision (D20)** : `MonetaryRules` (Domain) : `HasValidPrecision(amount, currency)` ; XOF (insensible à la casse, espaces ignorés) n'accepte que des montants entiers ; les autres devises sont inchangées. Appliquée par les validateurs FluentValidation de création et de modification (400, propriété `Amount`), par `Invoice.Create` et `Invoice.Update` (défense en profondeur, `Error.Validation`) et par la validation de l'option. **Aucun arrondi.**
- **Packages** : `Microsoft.Extensions.Options` et `Microsoft.Extensions.Options.ConfigurationExtensions` (10.0.6) ajoutés à `Directory.Packages.props` et référencés par `Healthy.Billing.Application` (liaison de configuration et `ValidateOnStart`).

### Constats

- **Configuration EF** : `InvoiceConfiguration` ne fixe aucune valeur par défaut de colonne (`Currency` : `HasMaxLength(10)`, requise) ; **aucune migration nécessaire**. Les factures existantes en USD restent en USD (aucune reprise de données demandée). Précision de colonne `Amount` : `(18, 2)`, inchangée.
- **Dashboard** : aucun écran de facturation ni pipe de devise ; seul un compteur de factures figure sur le tableau de bord d'administration (`admin-dashboard.component.html`, pas de montant). Rien à afficher ni à corriger.
- **Catalogue d'événements** : `Currency` y est un `string` sans valeur par défaut ni exemple USD ; aucune mise à jour nécessaire.
- Ancienne valeur codée `Amount: 0` du brouillon remplacée par `DefaultAmount` (0 par défaut) : comportement inchangé en configuration par défaut.

### Tests ajoutés et preuve du rouge

Les tests ont été écrits avant le code ; première exécution : échec de compilation (`MonetaryRules`, `DraftInvoiceOptionsValidator` absents), l'option et la règle n'existant pas encore. Après correctif, tous verts. (Le rouge est ici un échec de compilation, pas d'assertion.)

- `Domain.Tests/MonetaryRulesTests.cs` (devise par défaut XOF, précision XOF/USD/EUR, création et modification refusées, USD à décimales accepté).
- `Application.Tests/Validators/XofAmountValidationTests.cs` (défauts XOF des commandes et DTO, rejet XOF à décimales en création et en modification, entier XOF et USD à décimales acceptés).
- `Application.Tests/IntegrationEvents/DraftInvoiceOptionsTests.cs` (défauts, validations) et `Application.Tests/DraftInvoiceOptionsRegistrationTests.cs` (liaison, défauts sans section, échec de la validation de démarrage via `IStartupValidator`).
- `AppointmentCompletedIntegrationEventHandlerTests` : nouveau test avec options personnalisées ; le test existant attend désormais `"XOF"` (au lieu de `"USD"`, valeur codée en dur supprimée) : changement d'attendu justifié par la décision D19, pas un affaiblissement.
- Intégration (`Billing.IntegrationTests`) : `InvoicesApiTests` (3 tests : XOF à décimales refusé en 400 ; création sans devise en XOF ; modification XOF à décimales refusée et USD à décimales accepté) et `AppointmentCompletedIdempotencyTests` (brouillon automatique en XOF, montant 0).

### Écarts

Aucun écart au plan. Ajout non explicitement listé : contrôle de précision dans l'agrégat (défense en profondeur).

## Avancement Task 13 (Steps 1 à 3) : AN-05, AN-06, AN-07

### AN-05 : `X-Correlation-ID` dupliqué (Gateway)

- **Cause** : YARP copie l'en-tête entrant vers la requête proxifiée, puis `CorrelationIdProxyTransform` en ajoutait un second (`TryAddWithoutValidation`) : le backend recevait `abc, abc`.
- **Correctif** : retrait de l'en-tête copié puis ajout de la valeur de `HttpContext.Items` (remplacement).
- **Test** : `Healthy.Gateway.Tests/Middleware/CorrelationIdForwardingTests.cs` (vrai backend Kestrel sur port libre qui renvoie les valeurs reçues) : avec `X-Correlation-ID: abc`, une seule valeur `abc` ; sans en-tête entrant, une seule valeur générée, identique à celle de la réponse. **Rouge avant correctif** : `["abc"]` attendu, reçu `["abc, abc"]` ; vert après (Gateway : 19 tests, dont 2 nouveaux).

### AN-06 : `source` « MedicalRecords » sur la notification `PatientCreated`

- **Origine** : ce n'est pas un champ de l'enveloppe émise par Patient (l'événement n'en porte aucun) : c'est la valeur **codée en dur par le consommateur de Notification** (`PatientCreatedIntegrationEventHandler`, argument `source` de `Notification.Create`). Les autres gestionnaires utilisent le service émetteur (« Appointment », « Billing »).
- **Contrat** (`docs/events/catalogue-evenements.md`) : `patient.created` a pour producteur Patient ; le contrat n'est donc pas en cause, aucune modification.
- **Correctif** : `"Patient"`. **Test** : l'assertion existante `captured.Source.ShouldBe("MedicalRecords")` (qui figeait l'anomalie) devient `"Patient"` dans `PatientCreatedIntegrationEventHandlerTests` ; rouge (`"Patient"` attendu, `"MedicalRecords"` reçu) puis vert. Changement d'attendu justifié par l'anomalie, pas un affaiblissement. Les notifications déjà créées gardent l'ancienne valeur (aucune reprise de données).

### AN-07 : `staffType` refusé en chaîne (API Staff)

- **Cause** : aucune option JSON n'est configurée sur les API : les énumérations sont lues et **écrites en entier** partout (constat : seul `AddControllers()` par défaut dans `AddSharedApiDefaults`). Le Dashboard consomme l'entier (`enum StaffType` numérique).
- **Choix** : `JsonStringEnumConverter` aurait fait passer la **sortie** en chaîne et cassé les clients. Un convertisseur dédié est donc ajouté dans l'API Staff : `NumberOrStringEnumConverter<TEnum>` (`Healthy.Staff.Api/Json`) accepte l'entier **et** le nom (casse libre) en entrée, **écrit toujours l'entier**. Une chaîne inconnue (ou numérique entre guillemets) lève `JsonException` (400) ; un entier hors plage est laissé au validateur (`IsInEnum`). Enregistré pour `StaffType` par `AddStaffJsonOptions()` (appelé dans `Program.cs` et dans `FromServicesResolutionTests`, qui doit rester aligné sur `Program`).
- **Cohérence** : les autres API (Patient, Appointment, Billing, Inventory, MedicalRecords, Notification) restent entier-seulement en entrée et en sortie ; seul Staff accepte la chaîne en entrée, comme le demande le plan. Si cette tolérance doit devenir générale, le convertisseur pourra être déplacé dans Shared (non fait : hors périmètre). OpenAPI généré : le schéma de `StaffType` reste un entier ; la chaîne est acceptée sans être documentée (limite consignée).
- **Tests** : `Healthy.Staff.Api.Tests/Json/StaffJsonOptionsTests.cs` (12 cas : entier, nom, casse, valeurs invalides, hors plage, sortie en entier). **Rouge** : enregistrement du convertisseur neutralisé dans le test, 3 échecs (les 3 cas en chaîne) ; vert avec l'enregistrement. Intégration : `StaffApiTests` (5 cas `Theory` chaîne/entier avec sortie vérifiée en entier, et chaîne inconnue en 400). La preuve rouge au niveau HTTP n'a pas été obtenue sous WSL (copie de travail incomplète) : elle repose sur le test unitaire ci-dessus.

### Vérifications

| Commande | Résultat |
| --- | --- |
| `dotnet test <solution> --filter "Category!=Integration"` | Billing 158 (Domain 19, Application 94, Infrastructure 20, Architecture 7, Api 18), Staff 128 (17, 47, 27, 7, 30), Gateway 19, Notification 65, Patient 141 : 0 échec |
| Intégration sous WSL (Billing, Staff, Notification) | Billing 49 réussis, Staff 29, Notification 33 (`--filter "Category=Integration"`, WSL) : 0 échec |

Solutions dont du code couvert par l'intégration a changé : **Billing** (devise, validation, option, brouillon), **Staff** (convertisseur JSON), **Notification** (source de la notification `PatientCreated`). Gateway n'a pas de test d'intégration Docker.

## Avancement Task 13 (Step 4) : numérotation annuelle concurrente (D21)

### Conception

- **Compteur** : table `AnnualNumberCounters` par service (Patient, Staff, Billing) : `Year` (entier, clé primaire, sans génération) et `LastValue` (entier, dernier numéro attribué). Une seule numérotation par service, donc pas de colonne de préfixe. Entité `AnnualNumberCounter` (interne à `Healthy.<S>.Infrastructure/Persistence`) et `AnnualNumberCounterConfiguration`.
- **Structure conservée** : le contrat `GetNext<Patient|Employee|Invoice>NumberInYearAsync` du dépôt (Domain) et les gestionnaires de commandes (Application) ne changent pas ; seule l'implémentation du dépôt (Infrastructure) est modifiée. Les tests unitaires des gestionnaires et les tests AN-01 du dépôt sont inchangés.
- **SQL retenu** (une seule instruction, initialisation comprise ; exemple Patient) :

```sql
INSERT INTO "AnnualNumberCounters" ("Year", "LastValue")
VALUES (
    CAST(@year AS integer),
    COALESCE((SELECT MAX(CAST(substring("PatientNumber" FROM CAST(@suffixStart AS integer)) AS integer))
              FROM "Patients"
              WHERE "PatientNumber" LIKE @pattern), 0) + 1)
ON CONFLICT ("Year") DO UPDATE SET "LastValue" = "AnnualNumberCounters"."LastValue" + 1
RETURNING "LastValue"
```

  `@pattern` = `PAT-2026-%` (`EMP-` pour Staff sur `Staff."EmployeeNumber"`, `INV-` pour Billing sur `Invoices."InvoiceNumber"`), `@suffixStart` = longueur du préfixe + 1. **Initialisation** : choisie dans la même instruction (sous-requête dans la valeur d'`INSERT`), pas dans la migration : au premier incrément d'une année, le compteur part du plus grand suffixe existant de l'année, lignes supprimées logiquement comprises (SQL brut, donc sans filtre de requête, AN-01), + 1 ; une base existante continue donc sans collision et sans étape de données dans la migration. Les incréments suivants (`ON CONFLICT`) ne relisent pas la table pour le calcul : le verrou de ligne pris par `DO UPDATE` sérialise les créations simultanées. Les suffixes à 6 chiffres (au-delà de 99 999) sont couverts par le `MAX` numérique.
- **Exécution** : commande ADO.NET sur la connexion du `DbContext` (`OpenConnectionAsync` / `CloseConnectionAsync`, transaction EF courante si elle existe) plutôt que `Database.SqlQuery<int>` : EF Core encapsule le SQL brut dans une sous-requête `SELECT ... FROM (...)`, ce qu'un `INSERT ... RETURNING` n'admet pas. Aucune transaction explicite n'englobe la création (un seul `SaveChanges` implicite) : l'incrément est donc validé immédiatement (autocommit) ; si la création échoue ensuite, le numéro est perdu (**trou accepté par D21**).
- **Fournisseur non relationnel** : les tests unitaires du dépôt utilisent la base InMemory, qui n'exécute pas de SQL brut. Le dépôt garde donc, pour `Database.IsRelational() == false` uniquement, la requête AN-01 (plus grand numéro existant + 1). Les tests AN-01 du dépôt couvrent ce repli ; la logique SQL est couverte par les tests d'intégration (dont les 3 tests AN-01 d'API, inchangés, qui passent par le compteur).
- **Coût** : la sous-requête d'initialisation est évaluée à chaque appel (le `VALUES` de l'`INSERT` est calculé avant la résolution du conflit) ; elle lit les numéros de l'année par `LIKE 'PAT-2026-%'`. Acceptable au volume actuel ; à remplacer par une initialisation unique dans la migration si le volume l'exige.

### Migrations

`20261125140913_AddAnnualNumberCounter` (Patient), `20261125140932_AddAnnualNumberCounter` (Staff), `20261125140956_AddAnnualNumberCounter` (Billing), générées par `dotnet ef migrations add AddAnnualNumberCounter` ; chacune crée la seule table `AnnualNumberCounters` (clé `PK_AnnualNumberCounters`), `Down` la supprime. Aucune donnée n'est insérée : voir l'initialisation ci-dessus. Procédure consignée dans `docs/RUNBOOKS.md` (« Itération 06 : compteur annuel de numérotation »).

### Tests ajoutés

- Intégration (`[Trait("Category","Integration")]`, `[Collection("Integration")]`), un par service : `Given_ConcurrentCreations_When_CreatingInSameYear_Then_AllSucceedWithDistinctNumbers` dans `PatientsApiTests`, `StaffApiTests` et `InvoicesApiTests` : 10 créations simultanées (`Task.WhenAll` sur le même client), 10 réponses 201 et 10 numéros distincts.
- Unitaires : aucun nouveau (le SQL n'est pas exécutable sans PostgreSQL) ; les tests AN-01 existants restent verts (repli InMemory).
- **Rouge** : conformément à D22, il n'a pas été constaté ici. À constater lors de la passe groupée d'intégration du point d'arrêt 1 : sur le code d'avant le Step 4, ces 3 tests doivent échouer (500 pour Patient et Staff, échec de création pour Billing) ; sur le code actuel, ils doivent passer.

### Points à vérifier en intégration (passe groupée)

- Les 3 nouveaux tests ci-dessus, puis les 3 tests AN-01 `Given_Deleted<Patient|Staff|Invoice>_When_CreatingAnotherInSameYear_Then_CreationSucceedsWithDistinctNumber` (le SQL brut est exécuté pour la première fois par Npgsql : typage des paramètres, `substring ... FROM`, `RETURNING` via `ExecuteScalarAsync`).
- Application des migrations sur une base neuve (le fixture d'API migre la base) : table `AnnualNumberCounters` créée.
- Non couvert par un test automatisé : l'initialisation d'un compteur sur une base existante (lignes de l'année déjà présentes avant la première création après migration) ; la requête est celle de l'AN-01 en SQL, à valider manuellement si besoin.

### Vérifications (Step 4)

| Commande | Résultat |
| --- | --- |
| `dotnet build Healthy.<S>/Healthy.<S>.slnx` (Patient, Staff, Billing) | 0 avertissement, 0 erreur |
| `dotnet test Healthy.<S>/Healthy.<S>.slnx --filter "Category!=Integration"` | Patient 141 (Domain 8, Application 64, Architecture 7, Infrastructure 39, Api 23), Staff 128 (17, 47, 7, 27, 30), Billing 158 (19, 94, 7, 20, 18) : 0 échec |
| Intégration | Non lancée (D22) : passe groupée au point d'arrêt 1 |
## Point d'arret 1 : passe d'integration groupee (D22)

Exécutée par l'orchestrateur le 25/11/2026 sous WSL (copie `~/hs-it` du dépôt, état de fin des Tasks 1 à 5 et 13), `dotnet test Healthy.<S>/Healthy.<S>.slnx --filter "Category=Integration"` :

| Solution | Tests d'intégration |
| --- | --- |
| Shared | 39 réussis |
| Patient | 26 réussis |
| Staff | 30 réussis |
| Appointment | 34 réussis |
| Billing | 50 réussis |
| Inventory | 24 réussis |
| MedicalRecords | 27 réussis |
| Notification | 33 réussis |

Total : 263 réussis, 0 échec (246 à la clôture de l'itération 05). Le SQL du compteur annuel (Task 13, Step 4) s'exécute correctement sur PostgreSQL, et les tests AN-01 restent verts.

**Preuve du rouge de la Task 13, Step 4** : sur la même copie, les dépôts `PatientRepository`, `StaffRepository` et `InvoiceRepository` remis à leur version de `HEAD` (avant le compteur), les tests `Given_ConcurrentCreations_When_CreatingInSameYear_Then_AllSucceedWithDistinctNumbers` **échouent** dans les trois services (Patient, Staff, Billing) ; ils passent avec le correctif.

**Task 13, Step 5** : solutions concernées vertes (unitaires et intégration) ; recette des 4 cas : AN-05 (test Gateway), AN-06 (test Notification), AN-07 (tests Staff unitaires et d'API), numérotation concurrente (3 tests d'intégration, rouge constaté puis vert).

**Task 3, Step 5 (D23), passe d'intégration complémentaire** (orchestrateur, 25/11/2026, WSL) : Billing 50, MedicalRecords 27, Notification 33 réussis ; Shared 39 réussis et 1 échec, le nouveau test `Given_BrokerUnavailableAtStartup_When_BrokerStartsLaterAndMessagePublished_Then_HostConnectsAndConsumesIt` (délai de 120 s dépassé). Cause : la chaîne de connexion du test utilisait `guest:guest` alors que le conteneur dédié a les identifiants par défaut de Testcontainers (et `guest` est refusé hors loopback). Correction de l'orchestrateur : identifiants explicites (`WithUsername` / `WithPassword`) identiques dans le conteneur et la chaîne de connexion ; test vert (15 s). Shared : 40 tests d'intégration verts. Mise en forme corrigée dans `RabbitMQIntegrationEventConsumerHost.StartAsync` (accolade sur la même ligne que `Task.Run`). Choix de l'implémenteur retenu : première tentative de connexion pendant `StartAsync`, bornée à 5 s, puis arrière-plan ; quand le courtier est disponible, les consommateurs sont prêts au retour de `StartAsync`, comme avant.

## Avancement Task 6 : Dockerfiles et compose « full » (6.4)

Réalisé par l'implémenteur (25/11/2026), décisions D24 à D29 appliquées telles quelles ; aucun code d'API ni de Shared modifié (aucun test unitaire de solution relancé, rien à revalider côté backend).

**Livré**

- 7 Dockerfiles d'API (`Healthy.<S>/src/Healthy.<S>.Api/Dockerfile`), Gateway (`Healthy.Gateway/src/Healthy.Gateway/Dockerfile`), Dashboard (`Healthy.Dashboard/Dockerfile`) et, selon D27, `docker/migrations/Dockerfile` (10ᵉ) avec `docker/migrations/run-migrations.sh`. Contexte de build : racine du dépôt ; `.dockerignore` racine (`bin`, `obj`, `node_modules`, `tests`, `.git`, `docs`, `planning`, `Healthy.E2E`, `Healthy.Tools`).
- Images .NET : multi-étapes `sdk:10.0` puis `aspnet:10.0`, restauration puis `dotnet publish -c Release`, `curl` installé dans l'étape finale (D26), `ASPNETCORE_HTTP_PORTS=8080`, `USER $APP_UID` (utilisateur `app`, uid 1654, vérifié par `docker exec id`), `HEALTHCHECK` `curl --fail http://localhost:8080/health/live`, étiquettes OCI `title`, `source` (https://github.com/Shaykh/Healthy), `revision` et `version` (arguments de build `REVISION` et `VERSION`, valeurs par défaut `unknown` et `dev` ; la Task 10 les alimentera).
- Dashboard : `node:22-alpine` (`npm ci`, `npm run build`) puis `nginxinc/nginx-unprivileged:alpine` (D28, uid 101, vérifié), port 8080, `HEALTHCHECK` `wget` sur `/health/live` (servi par nginx), configuration d'exécution `env.js` générée au démarrage par `Healthy.Dashboard/docker/40-env.sh` (variables `DASHBOARD_GATEWAY_URL`, `DASHBOARD_KEYCLOAK_ENABLED`, `_URL`, `_REALM`, `_CLIENT_ID`) vers `/tmp/env.js` (nginx : `location = /env.js`). Côté Angular : `public/env.js` (vide, pour `ng serve`), `<script src="env.js">` dans `index.html`, `environment.ts` (production) lit `window.__env` avec les anciennes valeurs par défaut (`RuntimeEnvironment` dans `environment.model.ts`) ; `environment.development.ts` inchangé. `npm test` (2 tests) vert, `npm run build` vert (exécuté dans l'image).
- `docker-compose.full.yml` : `migrations`, 7 API, `gateway`, `dashboard` ; `depends_on` en `service_healthy` (infra, API) et `service_completed_successfully` (migrations) ; ports hôte de D28 ; variables d'authentification partagées par ancres YAML (D24, D25).
- `docker-compose.yml` (infra) : `KC_HOSTNAME=http://localhost:8080` et `KC_HOSTNAME_BACKCHANNEL_DYNAMIC=true` (D24) ; `healthcheck` de Keycloak (requête HTTP brute par `/dev/tcp` de bash sur `/realms/healthy`, l'image n'ayant ni `curl` ni `wget`), nécessaire aux `service_healthy` ; port PostgreSQL paramétrable `${POSTGRES_PORT:-5432}` (comme `REDIS_PORT`, sans changement par défaut).
- `docs/RUNBOOKS.md` : sections « Pile complète en conteneurs » (service `migrations`, ports, deux modes, émetteur unique, Dashboard).

**Digests des images de base** (index multi-architecture, `docker pull` sous WSL le 25/11/2026) :

| Image | Digest |
| --- | --- |
| `mcr.microsoft.com/dotnet/aspnet:10.0` | `sha256:aac50ceef10391e78a899e3d2ccd00bbafa2dcb56ccf4586cbccf00edb84fc21` |
| `mcr.microsoft.com/dotnet/sdk:10.0` (SDK 10.0.404 ; `global.json` exige 10.0.403 avec `latestFeature`) | `sha256:8c6edfb26c85153f236d26efebd9ad349aec403583f343f201ee67838b23658d` |
| `node:22-alpine` | `sha256:1314fb30ec37592d5845e5a160d522c0e680972aa534549940b8d73bde88481a` |
| `nginxinc/nginx-unprivileged:alpine` | `sha256:b5047b9b76845eac124358373c6852377c52e4b05834a47647e955dd91cb8f1e` |

Les images d'infrastructure du compose (`postgres:16-alpine`, `rabbitmq:3-management-alpine`, `redis:7-alpine`, `keycloak:25.0`) ne sont pas épinglées par digest : D6 vise les images applicatives ; à traiter à la Task 9 ou 12 si on veut les épingler aussi.

**Choix et constats**

- D24 vérifié : Keycloak 25 accepte `KC_HOSTNAME` en URL complète avec `KC_HOSTNAME_BACKCHANNEL_DYNAMIC` ; les métadonnées lues par la Gateway sur `http://keycloak:8080` donnent `issuer` = `http://localhost:8080/realms/healthy` (les points d'accès de back-channel, dont le token endpoint, restent sur `keycloak:8080`) et un jeton obtenu sur `localhost:8080` est accepté par la Gateway et les API.
- **Écart de configuration à D24** : `Authentication__Audience: healthy-api` ajouté aux API (ancre `auth-environment`). Sans audience configurée, les API valident l'audience avec `ValidAudience` nul (comportement par défaut de `TokenValidationParameters`) et rejettent tout jeton (`The audience 'healthy-api' is invalid`) ; la Gateway l'a dans son `appsettings.json`. Aucun code modifié ; particularité à garder en tête (hors périmètre).
- Migrations (D27) : `dotnet ef migrations bundle` sans `--self-contained` (bundles dépendants du runtime, image finale `aspnet:10.0`, 506 Mo avec les 7 bundles) ; l'étape de build exécute `dotnet restore` du projet de démarrage avant chaque bundle (`ef` ne restaure pas) ; à l'exécution le bundle construit l'hôte du projet de démarrage pour créer le `DbContext` : le script exporte `ConnectionStrings__DefaultConnection` (identique à `--connection`) et `ConnectionStrings__RabbitMQ`, et l'image fixe `ASPNETCORE_ENVIRONMENT=Development` (sans `Authority` hors Development le démarrage échoue) et `DOTNET_BUNDLE_EXTRACT_BASE_DIR=/tmp/bundle-extract` (utilisateur non root). Les journaux montrent `Cannot load library libgssapi_krb5.so.2` (Npgsql, sans effet) et un « Failed executing DbCommand » sur `__EFMigrationsHistory` à la première exécution (table absente, attendu).
- Les conteneurs tournent en `ASPNETCORE_ENVIRONMENT=Development` (D25) : Swagger activé, pile locale uniquement.
- Gateway : `Redis__ConnectionString=redis:6379` ajouté (le `/health` agrégé contient la sonde `redis`).
- Poste : les ports 5432 (autre base) et 6379 (autre Redis) étaient occupés sur WSL ; vérification avec `POSTGRES_PORT=5433 REDIS_PORT=6380`. Les quatre conteneurs arrêtés `healthy-*` d'une ancienne pile du même dépôt ont été supprimés (`container_name` fixe en conflit avec le projet `hs-it`).
- Le SDK de WSL est 10.0.115 (inférieur à `global.json`, 10.0.403) : la copie `~/hs-it` est jetable, `global.json` y est retiré **après** la construction des images, avant `dotnet test` des E2E seulement. Les images se construisent avec le SDK 10.0.404 de l'image.

**Vérification (Step 4)** — pile démarrée sous WSL (`docker compose -f docker-compose.yml -f docker-compose.full.yml up -d --build`, copie hors de `/mnt/c`) :

```text
$ curl http://localhost:5160/health
{"status":"Healthy","totalDuration":12.0235,"entries":{"redis":{"status":"Healthy",...},"appointment-api":{"status":"Healthy",...},"billing-api":{"status":"Healthy",...},"inventory-api":{"status":"Healthy",...},"medicalrecords-api":{"status":"Healthy",...},"notification-api":{"status":"Healthy",...},"patient-api":{"status":"Healthy",...},"staff-api":{"status":"Healthy",...}}}
HTTP 200
```

Les conteneurs applicatifs sont `healthy` (`docker compose ps`), `migrations` sorti avec le code 0. Pile arrêtée à la fin (`docker compose ... down -v` sur le projet `hs-it`, volume `hs-it_healthy_postgres_data` seulement).

## Avancement Task 7 : E2E déterministes (5.C.1, 5.C.2, AN-02, AN-08)

**Livré** (`Healthy.E2E/tests/Healthy.E2E.Tests/`)

- **Step 1** : `E2E:AuthMode` (`Development` | `Keycloak`, défaut `Keycloak`, surcharge `E2E__AuthMode`) ; `GatewayE2EFixture` (collection unique `E2ECollection`, `DisableTestParallelization`) expose le mode, `SendAsync` / `GetAsync` (jeton Bearer en mode Keycloak, `bearerToken` imposable) et `UnauthenticatedStatus` (401 en Keycloak, 200 en Development). Tous les `ShouldBeOneOf`, retours anticipés et `Skip` ont disparu : un statut attendu par scénario.
- **Step 2** : les 3 `Skip` sont activés, aucun conservé. `GatewayResilienceE2ETests` : `Health_WhenBackendDown_Returns503_Then200` (`docker compose stop billing-api`, `/health` 503, `start`, attente du retour à 200 ; le `finally` redémarre le service) ; `Gateway_Timeout_WhenBackendSlow_Returns504` (D29 : `pause billing-api`, 504 après l'`ActivityTimeout` de 30 s, `unpause` dans un `finally`, attente du retour à 200 ; aucun code de test dans les API). `ComposeRunner` pilote `docker compose` depuis la racine du dépôt (fichiers `docker-compose.yml` et `docker-compose.full.yml`, `E2E__ComposeProject` optionnel). `Publish_AppointmentCompleted_InvoiceVisibleViaGateway` : patient, membre du personnel, rendez-vous, `confirm`, `complete`, puis interrogation de `GET /api/invoices?patientId=` pendant 15 s jusqu'à la facture du rendez-vous.
- **Step 3 (AN-08)** : realm `docker/keycloak/realm-healthy.json` : utilisateur `e2e-admin` (mot de passe de développement `e2e-dev-password`, `emailVerified`, e-mail et noms renseignés pour éviter « Account is not fully set up », rôle realm `admin`) ; mapper `oidc-audience-mapper` `healthy-api` sur le client `healthy-api` (public, `directAccessGrantsEnabled`). Jeton par *password grant* (`E2E:KeycloakTokenUrl`, `KeycloakClientId`, `KeycloakUsername`, `KeycloakPassword`, `BearerToken` imposable). Constaté : jeton (`iss` `http://localhost:8080/realms/healthy`, `aud` `healthy-api`, `realm_access.roles` `admin`) accepté par la Gateway et par une API sans configuration manuelle (avec `Authentication__Audience` du compose, voir Task 6).
- **Step 4 (AN-02)** : jeton envoyé par tous les tests qui en ont besoin ; routes de la Gateway alignées sur celles réellement exposées (`/api/appointments/patient/{id}`, `/api/medicalrecords/patient/{id}`, `/api/notifications?targetId=` au lieu de listes à la racine) ; plus de faux vert : le parcours inter-services et le CRUD Patient échouent à la première étape inattendue (201 exigé à chaque création).
- Vrais défauts de test révélés par la suppression des retours anticipés : le test lisait `staffCode` dans la réponse Staff (propriété inexistante, l'API expose `employeeNumber`, plus long que les 10 caractères admis par le `StaffCode` du rendez-vous) ; la reprise avec une valeur fixe violait l'index unique `IX_Appointments_Code` dès la deuxième création (le code du rendez-vous est dérivé du code du personnel). Le test fournit désormais un code de personnel unique par parcours (`E` + 8 caractères).
- Test `ProblemDetails` : le 401 de la Gateway (JwtBearer) n'a **pas** de corps `application/problem+json` (corps vide, `WWW-Authenticate: Bearer`) ; l'ancien test prévoyait ce format pour le 401 sans jamais l'exercer. Le test de ProblemDetails porte donc sur le 404 d'un patient inconnu (API) et le test sans jeton vérifie 401 et `WWW-Authenticate: Bearer`. Constat à reporter (non corrigé, hors périmètre) : si un format ProblemDetails est exigé pour les 401 de la Gateway, c'est une évolution de la Gateway.
- `Healthy.E2E/README.md` et `appsettings.E2E.json` mis à jour (modes, jeton, scénarios Docker).

**Vérification (Step 5)** — compose « full » sous WSL, `dotnet test Healthy.E2E/Healthy.E2E.slnx` :

| Mode | Lancement de la pile | Total | Réussis | Ignorés | Échecs | Durée |
| --- | --- | --- | --- | --- | --- | --- |
| Keycloak (défaut) | `up -d --build` | 23 | 23 | 0 | 0 | 46,6 s (rejoué : 51,4 s, 23 réussis) |
| Development | `HEALTHY_AUTH_AUTHORITY= up -d --build`, `E2E__AuthMode=Development` | 23 | 23 | 0 | 0 | 50,1 s |

Les premières exécutions ont montré les défauts de test corrigés ci-dessus (21 puis 22 réussis sur 23 avant correction). Les scénarios Docker réussissent dans les deux modes : `/health` en 503 avec `billing-api` arrêté (test de 15 s), 504 observé après la pause (test de 31 s).

**Écarts au plan et aux décisions**

- D24 : ajout de `Authentication__Audience: healthy-api` aux API (voir Task 6).
- Healthcheck Keycloak et `POSTGRES_PORT` ajoutés à `docker-compose.yml` (nécessaires à la vérification ; sans effet sur le comportement par défaut).
- Dashboard : seul `environment.ts` (production) lit `env.js` ; `environment.development.ts` (`ng serve`) garde ses valeurs.
- Le plan parle de 9 Dockerfiles : 10 existent (D27, service `migrations`).

## Point d'arret 2 : controle de l'orchestrateur (D22)

- Aucune solution de service ni Shared n'a été modifiée par les Tasks 6 et 7 (seuls `Healthy.E2E`, le Dashboard, les fichiers Docker, le realm et la documentation) : pas de passe d'intégration Testcontainers à ce point d'arrêt.
- `dotnet build Healthy.E2E/Healthy.E2E.slnx` (SDK de `global.json`, Windows) : 0 avertissement, 0 erreur ; `dotnet format --verify-no-changes` sans écart.
- Vérifications de l'implémenteur sous WSL retenues : Gateway `/health` à 200 (tous les backends sains), E2E 23/23 en mode Keycloak (joué deux fois) et en mode Development, aucun test ignoré.
- Ajout à D24 retenu : `Authentication__Audience: healthy-api` dans le compose « full » (sans cette valeur, les API refusaient l'audience du jeton).
- Point ouvert : épinglage par digest des images d'infrastructure du compose (postgres, rabbitmq, redis, keycloak), hors du champ de D6 (images applicatives) ; à trancher par l'utilisateur.

## Avancement Task 8 : compléter la CI (6.1, 6.6, 6.7)

Réalisé par l'implémenteur (26/11/2026), décisions D30 à D34 appliquées telles quelles ; Step 5 (PR de test et PR fautive sur GitHub) à faire par l'utilisateur.

### Formatage initial (Step 2, 1er point) : commité à part (`b612727`)

`dotnet format <solution>` exécuté sur les 10 solutions (hors `healthy.slnx`) **avant** toute autre modification du lot ; `.editorconfig` de la Task 2 inchangé. Résultat : **202 fichiers `.cs` modifiés**, aucun autre type de fichier (366 insertions, 340 suppressions ; 323 / 297 en ignorant les espaces). 36 de ces fichiers avaient un BOM (retiré par `charset = utf-8`).

| Solution | Fichiers modifiés |
| --- | --- |
| Shared | 7 |
| Gateway | 1 |
| Appointment | 40 |
| Billing | 26 |
| Inventory | 25 |
| MedicalRecords | 27 |
| Notification | 19 |
| Patient | 26 |
| Staff | 31 |
| E2E | 0 |
| **Total** | **202** |

Reproduction (depuis la base de ce lot, avant le commit de formatage) : `dotnet format Healthy.<S>/Healthy.<S>.slnx` pour chacune des 10 solutions, puis `git diff --name-only -- '*.cs'` donne la liste. Commit `b612727` (`style: apply dotnet format`), exécuté **avant** le reste du lot (`1108b02`) (les `.csproj`, `ci.yml`, etc. de ce lot ne sont pas concernés : `git add -- '*.cs'` suffit à l'isoler).

Aucun de ces 202 fichiers n'a été modifié ensuite. Les fichiers `.csproj` de tests ont été modifiés (ajout de `coverlet.collector`, voir Step 1) mais ils ne font pas partie du formatage.

Vérifications après formatage : `dotnet build` des 10 solutions et tests unitaires (`--filter "Category!=Integration"`) des 9 solutions de code, verts (Shared 316, Gateway 19, Appointment 247, Billing 158, Inventory 107, MedicalRecords 107, Notification 65, Patient 141, Staff 128 ; E2E : build seulement, 0 avertissement, 0 erreur). Ces tests ont été exécutés avec la collecte de couverture (même exécution que la mesure du Step 1). `dotnet format <solution> --verify-no-changes` : vert sur les 10 solutions, sous Windows et sous Linux (WSL, fichiers en CRLF puis, pour Gateway et Staff, convertis en LF comme sur le runner).

### Step 1 : couverture (D7, D31)

- `.config/dotnet-tools.json` : ReportGenerator 5.6.1 en outil local épinglé (`dotnet tool restore`).
- `coverlet.collector` ajouté (`PackageReference`, mêmes `IncludeAssets` / `PrivateAssets` que les projets existants) aux **13** projets de tests unitaires qui ne l'avaient pas (Billing 4, Gateway 1, Inventory.Domain, MedicalRecords.Domain, Notification 4, Patient.Domain, Staff.Domain) : sans cela, ces assemblies n'étaient pas mesurés.
- `.github/scripts/check-coverage.sh <solution> <résultats> <sortie>` : ReportGenerator fusionne les rapports Cobertura (JsonSummary et MarkdownSummaryGithub), résumé dans `$GITHUB_STEP_SUMMARY`, comparaison au seuil de `.github/coverage-thresholds.json` (valeur arrondie à l'entier inférieur ; `::notice::` invitant à relever le seuil si la mesure le dépasse, règle du cliquet). `COVERAGE_ENFORCE=false` publie sans seuil (job `integration`, non bloquant, `continue-on-error`).
- Périmètre mesuré : assemblies `Healthy.<Solution>*` ; exclus : projets de tests (`*Tests*`, `*.Testing`) et fichiers `*Migrations*`. Les assemblies de Shared ne comptent donc pas dans les solutions de service.
- `ci.yml` : job `backend` : `--collect:"XPlat Code Coverage"` et répertoire de résultats commun (`trx` et couverture), étape « Coverage threshold » ; job `integration` : même collecte sur les 8 projets, étape de synthèse non bloquante.
- `.gitignore` : `coverage*.json` ignorait le fichier de seuils ; exception `!.github/coverage-thresholds.json` ajoutée.

Seuils mesurés (couverture de lignes des tests unitaires, mesure sous WSL sur les résultats de la passe de tests ci-dessus) :

| Solution | Mesure | Lignes couvertes / couvrables | Branches | Seuil fixé |
| --- | --- | --- | --- | --- |
| Shared | 60,0 % | 1371 / 2285 | 50,4 % | 60 |
| Gateway | 88,7 % | 236 / 266 | 78,9 % | 88 |
| Appointment | 93,2 % | 1035 / 1110 | 80,1 % | 93 |
| Billing | 89,2 % | 771 / 864 | 84,6 % | 89 |
| Inventory | 88,4 % | 606 / 685 | 69,5 % | 88 |
| MedicalRecords | 90,8 % | 487 / 536 | 75,0 % | 90 |
| Notification | 83,6 % | 482 / 576 | 63,2 % | 83 |
| Patient | 88,8 % | 636 / 716 | 92,1 % | 88 |
| Staff | 88,2 % | 815 / 924 | 78,5 % | 88 |

Point d'attention : ReportGenerator publie la couverture arrondie à une décimale, le script prend la partie entière de cette valeur arrondie (écart possible d'un point seulement si la vraie valeur est de la forme x,95 à x,99, sans conséquence sur ces neuf mesures). Shared est exactement à son seuil (60,0 %) : toute suppression de test peut le faire échouer, c'est voulu (cliquet), mais à garder en tête pour la PR fautive.

Échec provoqué : seuil Staff relevé à 89 (mesure 88,2 %) : `::error::Line coverage of Staff is 88.2% (floor 88%), below the threshold of 89%`, code 1. Solution absente du fichier de seuils ou sans données : erreur explicite, code 1. Seuil abaissé à 80 : succès avec le `::notice::` du cliquet.

### Step 2 : job `quality` (D8)

- `dotnet format … --verify-no-changes` sur les 10 solutions dans une boucle qui n'arrête pas au premier échec (une annotation `::error::` par solution non formatée).
- `ng lint` : `angular-eslint` **19.8.1** (dernière 19.x, compatible Angular 19.2), `eslint` ^9.28, `typescript-eslint` 8.33.1, ajoutés par `ng add angular-eslint@19` (`eslint.config.js` généré, cible `lint` dans `angular.json`, script `npm run lint`). Versions resserrées en `~19.8.1` / `~8.33.1` dans `package.json` ; `package-lock.json` mis à jour. Les règles sont celles de la configuration recommandée générée (`recommended`, `stylistic`, `tsRecommended`, `templateRecommended`, `templateAccessibility`) : **aucune règle désactivée ni abaissée**, **aucune erreur de lint** sur `src/**/*.ts` et `src/**/*.html` (le Dashboard était déjà conforme), aucun correctif de code nécessaire.
- Échecs provoqués : fichier `ZzBadFormat.cs` mal formaté dans la Gateway : `dotnet format --verify-no-changes` en échec (`error WHITESPACE …`, code 2), puis succès après suppression du fichier ; fichier TypeScript `var unused: any` : `ng lint` en échec (`no-var`, `@typescript-eslint/no-explicit-any`, 2 erreurs), vert après suppression.

### Step 3 : job `audit` (D9, D34)

- `.github/scripts/check-audit.sh <exceptions> <rapport.json>...` (bash + `jq`) : lit les sorties de `dotnet list <solution> package --vulnerable --include-transitive --format json` et de `npm audit --json`, extrait (identifiant d'avis, package, gravité), échoue sur `High` / `Critical` sauf exception **active** (même avis et même package, date de réexamen non dépassée) du tableau de `.github/audit-exceptions.md` ; exception expirée : `::warning::` et elle ne s'applique plus ; erreur de `dotnet list` ou rapport illisible : échec ; résumé dans `$GITHUB_STEP_SUMMARY`. `AUDIT_TODAY` permet de simuler la date.
- `ci.yml` : job `audit` : `dotnet restore` puis `dotnet list … --no-restore` pour les 10 solutions, `npm ci` et `npm audit --json || true` (le code de retour de `npm audit` n'est pas le critère), puis le script.
- **Constat NuGet** : aucune vulnérabilité (10 solutions, dépendances transitives comprises).
- **Constat npm (Dashboard)** : `npm audit` rapporte 83 vulnérabilités (1 faible, 43 modérées, 34 élevées, 5 critiques), soit **81 couples (avis, package) de niveau High ou Critical**. Ils proviennent d'Angular 19.2 lui-même (10 avis sur `@angular/common`, `compiler`, `core`, `router`, dépendances d'exécution) et de l'outillage de build et de test (`@angular-devkit/*`, `@angular/cli` via `pacote` et `tar`, `vite`, `webpack-dev-middleware`, `karma` via `socket.io`, etc.). Sans exception, le job `audit` échouerait dès sa première exécution. Le correctif est la montée Angular 19 vers 22 (itération 07), hors périmètre de cette tâche.
  - Les 81 couples sont donc listés dans `.github/audit-exceptions.md`, avec justification par catégorie : 15 en **dépendance d'exécution** (10 `@angular/*` et 5 `brace-expansion`, ceux de `npm audit --omit=dev`) à réexaminer le **31/12/2026**, 66 en **outillage de build** (absent de l'image du Dashboard, qui sert des fichiers statiques par nginx) à réexaminer le **31/01/2027**. Pour les avis `@angular/*`, la justification s'appuie sur ce qui a été vérifié dans `Healthy.Dashboard/src` : ni rendu serveur, ni hydratation, ni `HttpTransferCache`, ni i18n d'Angular (traduction à l'exécution par Transloco) ; les pipes `number` et `date` sont utilisés avec des formats constants.
  - Réserve à valider par l'utilisateur : ces exceptions rendent le job vert tout en laissant des avis réels ; elles sont temporaires par construction (date de réexamen) et la montée Angular les lèvera. Alternative non retenue car hors D34 : limiter l'audit npm aux dépendances d'exécution (`--omit=dev`).
- Échecs provoqués (scripts rejoués sous WSL avec les rapports réels, sans ajouter aucun package au dépôt) : exceptions vides sur le rapport npm : échec (162 lignes d'erreur et de blocage) ; date simulée au 01/02/2027 (toutes expirées) : échec ; date au 15/01/2027 (seules les exceptions d'exécution expirées) : échec ; rapport `dotnet list` fictif avec un avis `High` sur un package inexistant : échec (`BLOCKING`), puis succès avec une exception datée dans le futur, succès aussi si la gravité est `Moderate` ; `problems` de niveau erreur dans le rapport `dotnet list` : échec.

### Step 4 : job `e2e` (D32)

- Compose « full » construit sur le runner (`up -d --build`), attente de `http://localhost:5160/health` (90 tentatives de 5 s, échec avec annotation sinon), `dotnet test Healthy.E2E/Healthy.E2E.slnx` en `E2E__AuthMode=Keycloak` (D32), journaux des conteneurs (`docker compose logs`) publiés en artefact `e2e-compose-logs` en cas d'échec, résultats `trx`. Aucun `needs` : le job est indépendant de la matrice `backend`.
- Pas de cache de couches Docker (`type=gha`) : le compose construit avec le builder par défaut ; à mesurer en D15 si le job dépasse sa marge.
- Rejeu local : partiel, voir « Vérifications » ci-dessous (port 8080 occupé sur le poste).

### Permissions, caches, épinglage (D14, D15)

- `permissions: contents: read` posé au niveau du workflow **et** explicitement dans chaque job. Aucun `pull_request_target`. Aucune nouvelle action tierce : `ci.yml` n'utilise que `actions/checkout`, `setup-dotnet`, `cache`, `setup-node` et `upload-artifact`, déjà épinglées par SHA de commit complet (aucun SHA nouveau à résoudre) ; Semgrep, gitleaks et ReportGenerator passent par image, binaire vérifié ou outil local.
- Caches : NuGet (clé `Directory.Packages.props` + `**/*.csproj`) dans `backend`, `integration`, `quality`, `audit`, `e2e` ; npm (`setup-node`, `package-lock.json`) dans `frontend`, `quality`, `audit`.
- Durée : non mesurable ici (CI GitHub), à relever à la PR de test (D15). Jobs ajoutés en parallèle de l'existant.

### D30 : images d'infrastructure épinglées par digest

Digests d'index multi-architecture, relevés par `docker pull` sous WSL le 26/11/2026, posés dans `docker-compose.yml` (`image: <nom>:<tag>@sha256:…`, tag conservé) :

| Image | Digest |
| --- | --- |
| `postgres:16-alpine` | `sha256:1d5b02d3a9941fbd52437db4107f8c52d6297dac553ca1e5c299ebb3756b4857` |
| `rabbitmq:3-management-alpine` | `sha256:606d8c0d6b3c18d1da9afc53bc7cdb2a8d5486df91b5a9830e9e07626c9ae281` |
| `redis:7-alpine` | `sha256:7f7d30b7fdd09467bac58198a1f166dd69789d348d4fe859cccb20e0cf287fbe` |
| `quay.io/keycloak/keycloak:25.0` | `sha256:82c5b7a110456dbd42b86ea572e728878549954cc8bd03cd65410d75328095d2` |

Dependabot les suit par l'écosystème `docker-compose` (Task 9). Les images de Testcontainers restent hors champ.

### Vérifications (Tasks 8 et 9, poste de l'implémenteur)

| Contrôle | Résultat |
| --- | --- |
| `dotnet build` et tests unitaires, 9 solutions + build E2E, après formatage | verts (voir plus haut) |
| `dotnet format --verify-no-changes`, 10 solutions (Windows, puis WSL) | verts |
| `npx ng lint` | « All files pass linting » |
| `npm test` (Karma, ChromeHeadless) et `ng build` du Dashboard | `npm test` : 2 spécifications réussies (ChromeHeadless) ; `ng build` réussi (avertissement de budget de bundle, 1,17 Mo pour 1,10 Mo, sans lien avec ce lot : aucun code applicatif modifié) |
| `actionlint` (image `rhysd/actionlint`, sous WSL) sur `.github/workflows` | aucune erreur |
| `docker compose -f docker-compose.yml -f docker-compose.full.yml config` avec les digests | valide, les 4 digests présents |
| `git grep -nE "uses: [^@]+@(v[0-9]\|main\|master)" -- .github/workflows` | vide |
| Rejeu du job `e2e` (compose « full » construit, attente de `/health`, E2E Keycloak) sous WSL | **Partiel** : construction des 10 images avec le compose épinglé par digest réussie ; postgres, rabbitmq, redis (digests) sains, service `migrations` exécuté. Keycloak n'a pas pu démarrer : le port hôte 8080 est occupé par un processus Java étranger au dépôt (hors Docker, non arrêté), et D24 impose `localhost:8080` ; le test E2E et l'attente de `/health` n'ont donc pas été rejoués sur ce poste (pile arrêtée, `down -v`). Le dernier E2E complet reste celui du point d'arrêt 2 (23 sur 23, Keycloak) ; à constater au premier run du job `e2e` |
| Tests d'intégration Testcontainers | non lancés (D22 : passe de l'orchestrateur) |

Environnement : le SDK de WSL est plus ancien que `global.json` ; `global.json` a été retiré de la copie jetable `~/hs-it` seulement (après la construction des images, qui le copient). `jq` n'étant pas installé sur le poste, les scripts ont été rejoués sous WSL avec l'image `ghcr.io/jqlang/jq:1.7.1` derrière un script `jq` ; `jq` est préinstallé sur `ubuntu-latest`.

## Avancement Task 9 : sécurité du code (6.8)

Step 1 : voir « Etat GitHub au demarrage » et « Conséquences du dépôt privé » (D10) : CodeQL et secret scanning indisponibles, variante Semgrep CE et gitleaks retenue (D33).

### Livré

- `.github/workflows/code-security.yml` (D33) : déclencheurs PR vers `develop` et `main`, `schedule` hebdomadaire (lundi 05:00 UTC) et `workflow_dispatch` ; `permissions: contents: read` au niveau du workflow et de chaque job.
  - Job `semgrep` : image `semgrep/semgrep@sha256:6e1b04340e60e910fbb4ddbf3c857ab0918f064417ad5ac530014ccb3cf8c8f1` (relevée le 26/11/2026, épinglée par digest) lancée par `docker run`, **pas** en `container:` du job (l'image n'est pas garantie compatible avec le Node des actions JavaScript) ; `semgrep scan --config p/default --error --severity ERROR --metrics=off --sarif-output=…` ; SARIF en artefact, nombre de constats dans le résumé. Bloquant sur `ERROR`.
  - Job `gitleaks` : binaire v8.30.1 téléchargé depuis la release officielle, **somme SHA-256 vérifiée** (`551f6fc83ea457d62a0d98237cbad105af8d557003051f41f3e7ca7b3f2470eb`, fichier `gitleaks_8.30.1_checksums.txt` de la release, archive `linux_x64`), historique complet (`fetch-depth: 0`), `gitleaks git --config .gitleaks.toml --redact --exit-code 1` ; SARIF en artefact, nombre de fuites dans le résumé.
  - Pas de `gitleaks-action` (licence exigée pour les comptes d'organisation).
- `.gitleaks.toml` : `useDefault = true` et une seule autorisation, restreinte à un fichier **et** à un texte (voir constats).
- `.github/dependabot.yml` : écosystèmes `nuget` (racine, CPM), `npm` (`/Healthy.Dashboard`), `github-actions` (`/`), `docker` (`directories` : les 10 dossiers des Dockerfiles : 7 API, Gateway, Dashboard, `docker/migrations`), `docker-compose` (`/`, D30) ; fréquence hebdomadaire ; groupe `minor-and-patch` (types `minor` et `patch`) par écosystème ; préfixe de commit `chore(deps)`.
- Le digest de l'image Semgrep et la version de gitleaks sont des valeurs de workflow : Dependabot ne les suit pas, à mettre à jour à la main (commentaire dans le workflow).

### Constats triés (D33)

| Outil | Constat | Décision |
| --- | --- | --- |
| Semgrep CE (`p/default`, 184 règles, 734 fichiers suivis, `--severity ERROR`) | **0 constat** | Rien à corriger. Semgrep ignore par défaut (`.semgrepignore`) 370 fichiers (dont `tests/`, `docs/`) : c'est le comportement de la CI, non modifié |
| gitleaks 8.30.1 (139 commits, ~5,6 Mo) | **1 constat** : règle `generic-api-key`, `docs/realisation/revues/iteration-02-revue-1.md` ligne 128, commit `9617d20`. Le texte est le nom de clé de configuration `Authentication:Disabled=true` cité dans la revue de l'itération 02 ; ce n'est pas un secret | **Faux positif, ignoré** : autorisation de `.gitleaks.toml` restreinte à ce fichier ET à ce texte (`condition = "AND"`, `regexTarget = "match"`). Après autorisation : « no leaks found » |
| gitleaks : identifiants de développement (realm Keycloak, compose : `e2e-dev-password`, `postgres`, `guest`, `admin`) | non signalés par les règles par défaut | Aucune autorisation ajoutée pour eux |

Échecs provoqués (dépôt Git jetable sous WSL, rien ajouté au dépôt) : un jeton factice de forme `ghp_…` committé fait échouer gitleaks (« leaks found: 1 », code 1) ; un fichier C# avec requête SQL concaténée et un fichier TypeScript avec `child_process.exec` concaténé font échouer Semgrep (« Findings: 2 (2 blocking) », code 1).

### À faire par l'utilisateur (Steps 4 et 5)

- **Task 8, Step 5** : le formatage seul (`style: apply dotnet format`, les 202 `.cs`) a été commité d'abord (`b612727`), puis le reste du lot (`1108b02`) ; ouvrir une PR de test vers `develop` : `backend` (9), `integration`, `frontend`, `quality`, `audit`, `e2e`, `semgrep`, `gitleaks` verts ; relever la durée totale (D15, cible 20 min) et la consommation de minutes. PR volontairement fautive : fichier mal formaté (→ `quality`), test supprimé faisant passer Shared sous 60 % (→ `backend (Shared)`), exception d'audit retirée ou avis High ajouté (→ `audit`).
- **Task 9, Step 4** : dans les réglages du dépôt, activer les alertes Dependabot et les mises à jour de sécurité Dependabot (réglage GitHub). Les mises à jour de version viennent de `dependabot.yml`. Secret scanning et push protection restent indisponibles (D10).
- **Task 9, Step 5** : première exécution de `code-security` (semgrep, gitleaks) sur la PR de test ; au moins une PR Dependabot ouverte et verte (les premières arriveront au premier lundi après la fusion ; les groupes `minor-and-patch` peuvent produire de grosses PR, notamment pour npm, qui sera aussi concerné par la montée Angular de l'itération 07).

### Écarts à D30 à D34 et au plan

- **Aucun écart à D30** (4 digests, tags conservés, suivi `docker-compose`).
- **D31** : un seuil par solution comme demandé ; ajout de `coverlet.collector` à 13 projets de tests (nécessaire à la mesure) ; filtre de mesure (assemblies `Healthy.<Solution>*`, hors tests et migrations) précisé par l'implémenteur, le plan ne le fixant pas.
- **D32, D33** : appliqués ; D33 : Semgrep lancé par `docker run` plutôt qu'en `container:` (raison ci-dessus), c'est une modalité d'exécution de la même image épinglée.
- **D34** : appliqué ; 81 exceptions npm datées créées (voir Step 3), à valider.
- Plan, Task 8 Step 2 : le « commit de formatage » a été exécuté à part (`b612727`) après accord de l'utilisateur (règle du dépôt). Task 9 Step 2 : `code-security.yml` remplace `codeql.yml` (D10, D33).
- `.gitignore` : exception pour `.github/coverage-thresholds.json` (le motif `coverage*.json` l'ignorait).

## Point d'arret 3 : passe d'integration groupee (D22)

Exécutée par l'orchestrateur le 26/11/2026 sous WSL (copie `~/hs-it`, état de fin des Tasks 8 et 9, formatage compris), `dotnet test Healthy.<S>/Healthy.<S>.slnx --filter "Category=Integration"` : Shared 40, Patient 26, Staff 30, Appointment 34, Billing 50, Inventory 24, MedicalRecords 27, Notification 33 réussis ; total 264, 0 échec. Le formatage et l'ajout de `coverlet.collector` n'ont rien cassé.

- E2E non rejoués à ce point d'arrêt : le port 8080 de WSL était occupé par une application étrangère au dépôt ; le premier run du job `e2e` sur la PR en tiendra lieu.
- Point d'attention : la couverture de Shared vaut exactement son seuil (1371 / 2285 = 60,0 %) ; une différence de mesure sur le runner Linux ferait échouer `backend (Shared)` dès la PR de test.
- Les 81 exceptions d'audit npm (Angular 19.2 et outillage, réexamen le 31/12/2026 et le 31/01/2027) sont **validées par l'utilisateur** le 26/11/2026 ; correction attendue avec la montée d'Angular (itération 07).

## Avancement Task 10 : images, scan et traçabilité (6.9)

### Livré

- `.github/workflows/images.yml` (D11, D12, D35, D37). Déclencheurs : `pull_request` vers `develop` et `main` (filtre de chemins : code, Dockerfiles, `docker/`, `Directory.*`, `global.json`, le workflow lui-même), `push` sur `develop`, `workflow_call`. Matrice des **9 composants publiés** (`appointment-api`, `billing-api`, `dashboard`, `gateway`, `inventory-api`, `medicalrecords-api`, `notification-api`, `patient-api`, `staff-api`) ; l'image `migrations` n'est pas publiée (utile au seul compose « full », aucune raison de la publier).
- Deux jobs en matrice :
  - `scan` (`permissions: contents: read`) : construction locale (`load: true`, cache `type=gha` par composant, `VERSION` et `REVISION` passés en `build-args`), puis **Trivy** par `docker run` de l'image `aquasec/trivy@sha256:8f6bb947dbc528902e11f2f5be52f7b519f6a39d5d148f41166f2040499768fb` (Trivy 0.76.2, relevée le 26/11/2026) : `--scanners vuln --severity CRITICAL,HIGH --ignore-unfixed --exit-code 1`, SARIF en **artefact** (`trivy-sarif-<composant>`, pas de code scanning, D10), tableau dans le journal, synthèse dans le résumé du job ;
  - `publish` (`needs: scan`, `if: github.event_name != 'pull_request'`, `permissions: contents: read, packages: write`, **sans** `id-token` ni `attestations`) : `docker/login-action` (`GITHUB_TOKEN`), `docker/metadata-action` (tags `sha-<court>`, `develop`, `X.Y.Z`, `X.Y` ; `X.Y` seulement hors pré-version), construction locale (`load: true`) sur le builder du job, Trivy bloquant (mêmes options que `scan`), puis `docker/build-push-action` avec `sbom: true` et `provenance: mode=max`, puis étape de **vérification automatique** (`docker buildx imagetools inspect ... --format '{{ json .Provenance }}'` et `'{{ json .SBOM }}'` non vides). Une image avec une vulnérabilité `CRITICAL` ou `HIGH` corrigeable n'est donc jamais poussée (D37).
- Nom d'image : `ghcr.io/<propriétaire en minuscules>/healthy-<composant>` (calculé par `${GITHUB_REPOSITORY_OWNER,,}` : `ghcr.io/shaykh/healthy-*`).
- `concurrency` : annulation seulement pour les PR (jamais d'une publication en cours).
- Actions `docker/*` épinglées par SHA de commit complet (tags non annotés, SHA relevés par `git ls-remote` le 26/11/2026) :

  | Action | Version | SHA |
  | --- | --- | --- |
  | `docker/setup-buildx-action` | v4.4.1 | `f87e5991a6d7451dcb8d9637bfbc97413f497069` |
  | `docker/login-action` | v4.8.0 | `8aa5831fb8d48d8f76594c7ddde61ae58019f550` |
  | `docker/metadata-action` | v6.2.0 | `dc802804100637a589fabce1cb79ff13a1411302` |
  | `docker/build-push-action` | v7.4.0 | `c3c9e263c25d99ce0380d002d59b67737d91b0dc` |

- Dependabot : l'écosystème `github-actions` (répertoire `/`) couvre déjà les nouvelles actions `docker/*` (il lit tous les workflows) : **`dependabot.yml` inchangé**. Il ne suit pas le digest de Trivy (valeur d'`env`), à monter à la main (commentaire dans le workflow).
- Correction d'un constat Trivy (voir ci-dessous) : `Healthy.Dashboard/Dockerfile`.

### Vérifications locales (WSL, Docker 28.5.2, buildx 0.29.1)

- `actionlint` 1.7.12 (image `rhysd/actionlint@sha256:b1934ee5f1c509618f2508e6eb47ee0d3520686341fec936f3b79331f9315667`, avec shellcheck) sur `.github/workflows` : **aucune erreur** (exit 0) sur `ci.yml`, `code-security.yml`, `images.yml`, `release.yml`.
- `git grep -nE "uses: [^@]+@(v[0-9]|main|master)" -- .github/workflows` : **vide** ; seule `uses` sans SHA : l'appel local `./.github/workflows/images.yml` de `release.yml` (workflow réutilisable du dépôt).
- Construction des **9 images** avec les Dockerfiles (`docker buildx build --load`, mêmes arguments `VERSION` et `REVISION`) : 9 réussies. Construction de `billing-api` et `dashboard` avec les options du workflow de publication (`--sbom=true --provenance=mode=max --push`) vers un registre local `registry:2` : `docker buildx imagetools inspect` montre un index OCI avec un manifeste `linux/amd64` et un manifeste d'attestation ; `--format "{{ json .Provenance }}"` renvoie une provenance SLSA v1 (`buildType` BuildKit) ; `--format "{{ json .SBOM }}"` renvoie un SBOM **SPDX-2.3** (158 paquets pour `billing-api`, 72 pour `dashboard`). Les étiquettes OCI `revision` et `version` valent les arguments passés.
- Non vérifiable localement : le cache `type=gha`, `docker/login-action` vers GHCR, `metadata-action` (tags), le comportement de `workflow_call` : à constater à la première exécution sur GitHub.

### Résultats Trivy (image épinglée ci-dessus, base de vulnérabilités du 26/11/2026, mêmes options que le workflow)

| Image | CRITICAL/HIGH corrigeables (bloquant) | Autres (tous sans correctif) |
| --- | --- | --- |
| `appointment-api`, `billing-api`, `gateway`, `inventory-api`, `medicalrecords-api`, `notification-api`, `patient-api`, `staff-api` | **0** | 22 MEDIUM, 6 LOW (identiques sur les 8 images .NET : système de base) |
| `dashboard` (première passe, avant correction) | **15 résultats** (1 CRITICAL `brotli-libs`, 14 HIGH : `curl`/`libcurl`, `libexpat` x4, `libxml2`, `libxslt` x3, `musl`/`musl-utils`, `zlib`), tous avec version corrigée | – |
| `dashboard` (après correction) | **0** | aucune vulnérabilité |

Correction : le digest `nginxinc/nginx-unprivileged:alpine@sha256:b5047b9b…` du Dashboard est **le plus récent** (la balise `alpine` n'a pas bougé depuis le 19/10/2026) mais embarque des paquets Alpine en retard sur leurs correctifs. Une montée de digest n'aurait rien changé ; `Healthy.Dashboard/Dockerfile` exécute donc `apk upgrade --no-cache` en `USER root` dans l'étape finale puis revient à `USER 101` (vérifié : `id` = `uid=101(nginx)`, `/health/live` répond `ok`, la page d'accueil est servie). Conséquence : le contenu de l'image dépend de la date de construction (compromis assumé : la sécurité prime sur la reproductibilité parfaite de D6, le digest de base restant épinglé). Le scan de la CI continue de bloquer si un nouveau correctif apparaît entre-temps.

### À faire par l'utilisateur (Step 5, après la fusion dans `develop`, D16)

Voir `docs/CHAINE_CI_CD.md`, « Vérifier une image publiée » : `docker pull ghcr.io/shaykh/healthy-billing-api:develop` (après `docker login ghcr.io`, paquets privés), puis `docker buildx imagetools inspect ... --format "{{ json .Provenance }}"` et `"{{ json .SBOM }}"` (et non `gh attestation verify`, D35). Vérifier aussi les 9 paquets sur GHCR et décider de leur visibilité.

## Avancement Task 11 : release par tag (6.10)

### Livré

- `cliff.toml` : Conventional Commits, `filter_unconventional = false` (les commits antérieurs non conventionnels tombent dans « Autres changements », les `Merge pull request` sont ignorés), sections en français (Nouveautés, Corrections, Performances, Refactorisations, Documentation, Tests, Build et CI, Style, **Dépendances** pour les `chore(deps)`, Maintenance, Autres changements) ordonnées par un préfixe commentaire, changements incompatibles signalés, en-tête de version `## [X.Y.Z] - AAAA-MM-JJ` (celui que `release.yml` contrôle).
- `CHANGELOG.md` : généré par git-cliff sur l'historique existant, section **« Non publié »** (aucun tag n'existe). Il ne contient pas les commits de l'itération 06 (non commités à ce stade) : il sera **régénéré** sur `release/vX.Y.Z` avant la PR `develop` vers `main` (`git-cliff --tag vX.Y.Z --output CHANGELOG.md`, D36).
- `.github/workflows/release.yml` (D13, D36, D37), déclencheur `push` d'un tag `v*.*.*`, `permissions: contents: read` au niveau racine :
  - `verify` : tag SemVer (`vX.Y.Z` ou `vX.Y.Z-pré-version`, sinon échec) ; commit tagué **ancêtre de `origin/main`** (`git merge-base --is-ancestor`, après `git fetch origin main`) ; section `## [X.Y.Z]` présente dans `CHANGELOG.md` du commit tagué ; sorties `version` et `prerelease` (vrai si la version contient un `-`) ;
  - `images` : `uses: ./.github/workflows/images.yml` (`packages: write`) : scan puis publication des tags `X.Y.Z` et `X.Y` (pas de `X.Y` pour une pré-version) ;
  - `release` (`contents: write`, seul job qui écrit dans le dépôt) : git-cliff **2.14.2** par son binaire de release `git-cliff-2.14.2-x86_64-unknown-linux-gnu.tar.gz`, somme **SHA-256 `24f397c733add5390fdceee3a2088588ab0d5f944ce00d34cb7029b888cf2db4`** vérifiée avant extraction (somme calculée sur l'archive téléchargée et recoupée avec le fichier `.sha512` publié par la release : OK) ; notes de la version seule ; `gh release create --verify-tag --notes-file ... [--prerelease]` (CLI `gh` préinstallée sur le runner, jeton `github.token`). Aucune PR ouverte, aucun push : le workflow ne modifie pas le dépôt.
- Règle de version et procédure : `docs/CHAINE_CI_CD.md`.

### Vérifications locales

- git-cliff 2.14.2 (binaire vérifié, sous WSL) : `git-cliff -o CHANGELOG.md` sur l'historique (section « Non publié », 175 lignes) ; `git-cliff --tag v0.1.0-rc.1 --unreleased --strip header` (version fictive, sans tag posé) produit la section `## [0.1.0-rc.1] - 2026-11-26` avec les mêmes sections.
- Dépôt jetable sous WSL (aucun tag dans le dépôt réel) pour la logique de `release.yml` : les `chore(deps)` sont regroupés sous « Dépendances », un commit `fix(billing)!:` est signalé « changement majeur », `--tag v0.2.0 --unreleased` donne la section de la version à venir ; l'expression de contrôle SemVer accepte `v0.1.0-rc.1` et `v1.2.3` et refuse `v1.2`, `v01.2.3`, `v1.2.3-rc.1+x` ; le contrôle de section de `CHANGELOG.md` (points échappés) trouve `0.1.0-rc.1` et refuse une version absente.
- Constat git-cliff 2.14.2 : `--current` et `--latest` ne donnent pas la bonne section lorsque plusieurs tags existent (« No suitable tags found » ou autre version). `release.yml` utilise donc la **plage `<tag précédent>..<tag>`** (tag précédent = `git describe --tags --abbrev=0 --match 'v*' <tag>^`) et, pour la toute première release (aucun tag précédent), `--current`, qui fonctionne lorsque le tag est le seul. Vérifié sur le dépôt jetable (plage `v0.1.0-rc.1..v0.1.0` : section de la seule version ; tag unique : `--current` donne la section).
- `release.yml` : validé par `actionlint` ; **non exécutable localement** (événement `push` de tag, `gh release create`, GHCR) : il le sera lors de la pré-version (Step 4).

### À faire par l'utilisateur (Step 4, après les fusions, D16)

1. Fusionner la PR de l'itération dans `develop`, vérifier `images` (Task 10, Step 5).
2. Créer la branche `main` si elle n'existe pas encore sur `origin` (le dépôt distant n'a pas de `main` à ce jour : `release.yml` la requiert).
3. Suivre la procédure de version de `docs/CHAINE_CI_CD.md` pour `0.1.0-rc.1` : `git-cliff --tag v0.1.0-rc.1 --output CHANGELOG.md` sur `release/v0.1.0-rc.1`, PR vers `develop`, puis PR `develop` vers `main`, tag `v0.1.0-rc.1` posé sur le commit de fusion (accord explicite de l'utilisateur : action visible sur GitHub), puis vérifier la GitHub Release **pré-version** et les 9 images `0.1.0-rc.1` (provenance et SBOM).

## Avancement Task 12 : documentation, ADR et clôture

### Livré

- `docs/adr/0001-shared-en-project-reference.md` (Step 1, D5) : contexte, trois options (ProjectReference, NuGet interne, sous-module), décision, conséquences, conditions de révision.
- `docs/CHAINE_CI_CD.md` (Step 2) : schéma Mermaid, déclencheurs, jobs et checks (et lesquels rendre obligatoires), seuils et règle du cliquet, exceptions d'audit, traitement des PR Dependabot, images (tags, chaîne de confiance, garantie : `publish` scanne l'image qu'il pousse, REV-06-002), vérification d'une image (D35), règle de version SemVer et procédure de release (D36).
- `README.md` (Step 3) : badges `ci`, `code-security`, `images`, `release` (visibles seulement pour les comptes ayant accès au dépôt privé) et section « Démarrage rapide avec la pile complète » (rédigées en français ; le reste du README sera traduit à l'itération 08) ; `CLAUDE.md` : commandes Docker, formatage, contrôle d'épinglage et git-cliff, liste des workflows et seuils (reste court).
- Step 6 : `planning/iteration-07-migration-angular.md`, ligne ajoutée au tableau des risques (migration de la configuration `angular-eslint` à chaque montée majeure d'Angular).
- Statuts (Step 5) : `docs/PLAN_DE_TRAVAIL.md` (5.C.1, 5.C.2, 6.1 à 6.11, 7.1, 7.5, 7.6, 7.7 : « 🟡 réalisé », « ✅ évalué » pour 6.5 seulement ; ligne d'historique), `planning/README.md` et `docs/realisation/README.md` (itération 06 : 🟡 non close). Les statuts AN-02, AN-03, AN-05 à AN-08 sont ceux des sections de cette note (Tasks 4, 7 et 13).

### Step 4 : recommandation de protection des branches (décision de l'utilisateur à consigner)

Recommandation : sur `develop` et `main`, exiger une PR et rendre **obligatoires** les checks `backend` (les neuf), `integration`, `frontend`, `quality`, `audit`, `e2e`, `semgrep`, `gitleaks` (CodeQL remplacé par Semgrep CE et gitleaks, D10, D33). `images` reste hors de la liste (jobs conditionnels par chemins, coûteux en minutes) ; ses échecs sont traités avant la fusion. Interdire le push direct sur `main` (la PR de version y est la seule voie, D36). Réserve : sur un dépôt privé, les règles de protection exigent un plan GitHub Pro, Team ou Enterprise ; si le plan du compte ne les offre pas, les checks restent des garde-fous de revue, non techniques. **Décision de l'utilisateur : à consigner ici par l'orchestrateur.**

## Etat constaté (fin du point d'arrêt 4, avant fusion)

| Élément | État |
| --- | --- |
| Code .NET | Inchangé par le lot (Tasks 10 à 12) : aucun test .NET relancé ; passes d'intégration des points d'arrêt 1 à 3 inchangées |
| Workflows | `ci.yml`, `code-security.yml`, `images.yml`, `release.yml` : `actionlint` sans erreur, aucune action sans SHA ; non exécutés sur GitHub |
| Images | 9 images construites, 0 vulnérabilité `CRITICAL`/`HIGH` corrigeable (Dashboard corrigé par `apk upgrade`), provenance SLSA et SBOM SPDX attachés sur deux images de contrôle |
| Changelog | Section « Non publié » générée ; à régénérer à la version |
| Documentation | ADR 0001, `CHAINE_CI_CD.md`, README, CLAUDE.md, statuts : livrés |

## Limites restantes

- **Rien de ce qui touche GitHub n'a été exécuté** : première exécution de `images.yml` (cache `type=gha`, GHCR, métadonnées, `workflow_call`), de `release.yml` et des jobs `semgrep`, `gitleaks`, `e2e` à constater sur la PR et après fusion.
- `publish` construit l'image sur son propre builder, la scanne (Trivy bloquant) puis la pousse depuis le cache local du builder : l'image poussée est celle qui vient d'être scannée, que le cache GHA soit trouvé ou non (REV-06-002). Alternative non retenue : transférer l'image en artefact (volumineux, perd les attestations Buildx).
- `apk upgrade` dans l'image Dashboard : contenu dépendant de la date de construction.
- Digest de Trivy et de Semgrep, versions de gitleaks et de git-cliff (avec sommes) : mises à jour manuelles (Dependabot ne les voit pas).
- `release.yml` suppose que `main` existe et que le tag est posé sur un commit de `main` portant un `CHANGELOG.md` à jour.
- Provenance non signée (D35) : elle décrit la construction mais n'est pas vérifiable cryptographiquement par un tiers ; limite acceptée pour un dépôt privé.
- Durée de la CI (D15) et consommation de minutes (jobs `e2e`, 18 jobs d'images) : à mesurer sur la première PR.

## Décision de sortie (proposition, itération NON close)

Critères du plan : CI verte et bloquante, images de `develop` publiées, scannées et traçables (provenance, SBOM), pré-release produite, chaîne documentée. Réalisé et vérifiable avant fusion : chaîne documentée, workflows écrits et linterés, images construites et scannées localement. **Conditions de clôture restantes (D16)**, toutes à faire sur GitHub après la fusion dans `develop` :

1. Task 8, Step 5 : PR de test (et PR fautive), durée et minutes relevées.
2. Task 9, Steps 4 et 5 : alertes Dependabot activées, première exécution de `code-security`, au moins une PR Dependabot verte.
3. Task 10, Step 5 : images `develop` téléchargeables, provenance et SBOM visibles, visibilité des paquets décidée.
4. Task 11, Step 4 : pré-version `v0.1.0-rc.1` de bout en bout (Release pré-version, 9 images `0.1.0-rc.1`).
5. Task 12, Step 4 : décision de l'utilisateur sur la protection des branches consignée.
6. Revue unique en contexte vierge de fin d'itération (règle de l'itération 05).

## Corrections d'alignement post-revue

Revue unique de fin d'itération : `docs/realisation/revues/iteration-06-fin-revue-1.md` (REV-06-001 à REV-06-008, tous retenus ; REV-06-002 : option a, arbitrage de l'orchestrateur du 26/11/2026). Aucune décision D1 à D37 remise en cause.

| Point | Correction |
| --- | --- |
| REV-06-001 | `docs/SECURITE.md` (§ des rôles) : le realm de développement définit l'utilisateur `e2e-admin` (mot de passe de développement `e2e-dev-password`, rôle `admin`, AN-08), le client `healthy-api` autorise le *password grant* et porte le mapper d'audience `healthy-api` ; interdiction explicite d'importer ce realm hors développement ; aucun rôle composite. Vérifié : plus aucun `"users": []`, mention `e2e-admin` et phrase « jamais être importé » présentes |
| REV-06-002 | `images.yml`, job `publish` : construction locale (`load`) sur le même builder, puis Trivy bloquant, puis `Build and push` (l'étape Trivy précède le push) ; le job `scan` reste une première barrière. Commentaires de `images.yml` et `docs/CHAINE_CI_CD.md` reformulés (garantie réelle). Vérifié : `actionlint` sans erreur ; le journal du premier run sur `develop` (D16) devra montrer le tableau Trivy puis les étapes `CACHED` de `Build and push` |
| REV-06-003 | `ARG VERSION`, `ARG REVISION` et `LABEL` déplacés en fin d'étape finale (avant `ENTRYPOINT`, ou `HEALTHCHECK` pour le Dashboard) dans les 9 Dockerfiles publiés et dans `docker/migrations/Dockerfile`. Vérifié sous WSL : `billing-api` et `dashboard` construits avec `REVISION=a` puis `b` ; la seconde construction affiche `CACHED` pour `RUN apt-get …` / `RUN apk upgrade` et `COPY --from=build` ; `docker inspect` renvoie `revision` = `b` |
| REV-06-004 | Un seul chemin de release : le journal est généré et commité sur `release/vX.Y.Z`, fusionné dans `develop` par PR, puis PR `develop` vers `main` ; le commit du changelog est ainsi un ancêtre du commit tagué. `docs/CHAINE_CI_CD.md` (étapes 2 et 3), `CLAUDE.md`, D36 et la procédure de la Task 11 alignés |
| REV-06-005 | `.github/scripts/check-coverage.sh` : contrôle préalable de la présence d'un `coverage.cobertura.xml` (annotation `::error::No coverlet report…`, code 1), sortie de ReportGenerator écrite dans `<sortie>/reportgenerator.log` et affichée en cas d'échec. Vérifié sous WSL : dossier vide, annotation et code 1 ; résultats réels de Staff, comportement inchangé (88,2 % >= 88 %) |
| REV-06-006 | `persist-credentials: false` ajouté aux checkouts listés (ci 6, code-security 2, images 2, release 1) ; `release.yml`, job `verify` : conservé, commentaire expliquant que `git fetch origin main` en dépend. Vérifié : `grep -c` conforme, `actionlint` sans erreur |
| REV-06-007 | 6 commentaires traduits en français (3 `AnnualNumberCounterConfiguration`, `CorrelationIdProxyTransform`, `AppointmentCompletedIntegrationEventHandler`, `RabbitMQIntegrationEventConsumerHost`), plus un autre commentaire `//` anglais de l'itération dans ce même hôte (files de retry) ; aucun changement de code. Vérifié : les `git grep` de la revue sont vides, tests unitaires et `dotnet format --verify-no-changes` verts pour Shared, Patient, Staff, Billing et Gateway |
| REV-06-008 | Cette note : statuts des Tasks 2 à 9 mis à jour avec les commits `e1341e5`, `4365624`, `45a641d`, `b612727`, `1108b02` ; consignes de commit du formatage marquées exécutées ; présente section |

Contre-revue : `docs/realisation/revues/iteration-06-fin-revue-2.md` (REV-06-009 à REV-06-011, Mineurs, tous retenus). Aucune décision D1 à D37 remise en cause.

| Point | Correction |
| --- | --- |
| REV-06-009 | Chemin de release (`release/vX.Y.Z`, PR vers `develop`, puis PR `develop` vers `main`) repris dans le commentaire d'en-tête de `release.yml`, dans `docs/CHAINE_CI_CD.md` (libellé du schéma Mermaid et paragraphe de la règle de version) et dans la Task 11 de cette note. Vérifié : le `grep` de la revue est vide |
| REV-06-010 | Task 10 : description de `publish` complétée (construction locale `load: true`, Trivy bloquant, puis `build-push-action`) ; Task 12 : la limite obsolète (reconstruction depuis le cache du job `scan`) remplacée par « garantie : `publish` scanne l'image qu'il pousse, REV-06-002 ». Vérifié : les `grep` de la revue donnent le résultat attendu (le premier est vide, « Trivy bloquant » présent en Task 10) |
| REV-06-011 | `images.yml`, job `publish`, étape Trivy : continuations de ligne rétablies, une option par ligne, sur le modèle du job `scan` ; LF conservés. Vérifié : le `grep` d'espaces multiples est vide, `actionlint` sans erreur, aucun CRLF |

## Rejeu final de la pile complete et des E2E (orchestrateur, 26/11/2026)

Après les corrections des deux tours de revue, sous WSL (copie `~/hs-it`, images reconstruites depuis l'état courant : digests d'infrastructure D30, `apk upgrade` du Dashboard, `ARG`/`LABEL` en fin d'étape) : `docker compose -f docker-compose.yml -f docker-compose.full.yml up -d --build`, les 13 conteneurs sains, Gateway `/health` à 200 (`Healthy`, tous les backends sains) ; `Healthy.E2E` : **23 réussis sur 23, 0 ignoré** en mode Keycloak et en mode Development (`HEALTHY_AUTH_AUTHORITY=`). Ports hôte PostgreSQL et Redis déplacés (5433, 6380) sur ce poste, déjà occupés par d'autres projets.

## Validations sur GitHub (D16)

| Date | Vérification | Résultat |
| --- | --- | --- |
| 26/11/2026 | PR de l'itération vers `develop` (Task 8, Step 5, première partie) : premier passage de la CI complète | **Verte** (constat de l'utilisateur) ; durée totale à relever |
