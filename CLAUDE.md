# CLAUDE.md – Seneya

Seneya (nom de code technique `Healthy`) : plateforme de santé en microservices .NET 10 (Patient, Staff, Appointment, Billing, Inventory, MedicalRecords, Notification, Directory, Compliance), Gateway YARP, workspace Angular `Healthy.Web` (back-office, web patient, portail pro), applications MAUI `Healthy.Mobile`, messagerie RabbitMQ, PostgreSQL.

## Organisation

- **Fait foi** : [README.md](README.md) et [docs/events/catalogue-evenements.md](docs/events/catalogue-evenements.md) (contrat des événements). Si le code diverge, corriger d'abord le contrat.
- **Pilotage** : [docs/PLAN_DE_TRAVAIL.md](docs/PLAN_DE_TRAVAIL.md) (9 chantiers) et [planning/](planning/README.md) (itérations 00 à 08).
- **Trace** : [docs/realisation/](docs/realisation/README.md) (notes, revues, recette).
- **Plateforme (cadrage)** : [docs/cadrage/](docs/cadrage/README.md) fait foi pour l'évolution multi-établissements (architecture, [DAT](docs/cadrage/HEALTHY-Architecture-Technique.md), [guide de conception](docs/cadrage/HEALTHY-Guide-Conception-Technique.md), [sécurité](docs/cadrage/HEALTHY-Securite.md)) ; contrat REST : [docs/api-reference/openapi.yaml](docs/api-reference/openapi.yaml) ; événements cibles : § 6 du [catalogue](docs/events/catalogue-evenements.md).
- **Cible produit** : [docs/besoins/](docs/besoins/analyse-ecarts-et-hypotheses.md) (cahier des besoins v1.1, analyse d'écarts, hypothèses de cadrage H1 à H8). `Healthy.Inventory` est **gelé** (H3) : aucune évolution fonctionnelle.
- **Charte graphique** : [Healthy.DesignSystem/](Healthy.DesignSystem/README.md) ([ADR 0003](docs/adr/0003-charte-graphique-et-jetons-de-design.md)). Les interfaces n'utilisent que les rôles (`--hy-color-*`, `Hy…` en XAML), jamais une couleur en dur ; toute modification de `tokens/` est suivie de `npm run check` et du commit de `dist/`.

## Conventions de la plateforme (itérations 09 et suivantes)

- **Contrat d'abord** : route dans `openapi.yaml` (`operationId`, `x-policy` POL-1xx, `x-abac`) et événement au catalogue **avant** le code ; un test vérifie la couverture.
- **Établissement actif** : en-tête `X-Establishment-Id` validé par la Gateway ; entités `IEstablishmentScoped` ; politique RLS créée dans la migration ; **test croisé entre deux établissements** pour chaque table multi-établissements.
- **Données de santé** : uniquement dans MedicalRecords et Telehealth, chiffrées ; tout accès journalisé vers Compliance ; jamais dans un événement (identifiants seulement), un journal ou un SMS.
- **Erreurs** : problem+json avec un code stable `<domaine>.<raison>` ; ABAC dans le handler (`IAccessGuard`), `404` pour une ressource hors portée.
- **Intégrations externes** (agrégateurs de paiement et SMS, stockage objet) : derrière un port, avec un simulateur activable par configuration.
- **Écritures** : `Idempotency-Key` sur les créations et paiements, par l'attribut `[Idempotent]` (`Healthy.Shared.Web.Idempotency`, UUID obligatoire, `Redis:ConnectionString` pour une réservation partagée entre instances) ; réservation et paiement jamais confirmés sans le serveur.
- **Couverture du contrat** : chaque projet `*.Api.Tests` porte un `ContractCoverageTests` : une route exposée absente de `openapi.yaml` (`x-service`) et de `Contract/legacy-endpoints.txt` fait échouer le test ; la liste figée ne fait que décroître (la Gateway : `Healthy.Gateway.Tests`).

- **Clients d'API générés** (itération 10) : le client Angular (`ng-openapi-gen`, `Healthy.Web/projects/shared/api/src/generated/`) et le client .NET (Kiota, `Healthy.Mobile/src/Healthy.Mobile.Core/Api/Generated/`) sont **générés depuis `openapi.yaml`, versionnés, jamais modifiés à la main** ; la CI régénère puis échoue sur le moindre écart (`git diff --exit-code` et `git status --porcelain`). Tout changement de contrat s'accompagne de la régénération des deux clients. Le code généré est exclu du lint, de `dotnet format` et de la couverture ; les fichiers sont forcés en LF (`.gitattributes`).

- **Identité** (itération 11) : deux realms Keycloak, `patients` (connexion par numéro de téléphone et code SMS) et `professionals`, exportés dans `docker/keycloak/` ; fournisseur « OTP SMS » en Java dans `Healthy.Keycloak/` (Maven Wrapper, JDK 21, aucune installation de Maven). Services et Gateway : un schéma JWT par émetteur (`Authentication:Realms:Patients|Professionals:Authority`, audience `healthy-api`) ; politiques POL-100 à POL-193 (`Policies`), `IAccessGuard`, `ICurrentUser` ; une route exposée porte la politique de son `x-policy` (liste figée `Contract/legacy-policies.txt`, décroissante). Variables de la pile : `HEALTHY_AUTH_AUTHORITY` (professionals) et `HEALTHY_AUTH_AUTHORITY_PATIENTS` (patients), **les deux vides** = mode Development. Le code SMS d'un patient se lit par le simulateur (`GET /realms/patients/sms-simulator/messages?phone=…`, développement seulement) ; détail dans [docs/RUNBOOKS.md](docs/RUNBOOKS.md).

- **Professionnels et établissements** (itération 12) : services **Directory** (établissements, sites PostGIS, paramètres versionnés, référentiels ; rôle système limité à trois vues en lecture seule : `pending_establishment_verifications`, `practitioner_establishments` et `admin_establishment_search`, ajoutée par RCT-12-20) et **Compliance** (justificatifs de vérification, journal d'audit `admin_audit_log` en ajout seul) ; Staff porte `Professional`, `Membership`, `Act` et **synchronise les claims Keycloak** (`professional_id`, `establishments`, `mfa_required`) par le client `healthy-staff-admin` (`HEALTHY_KC_STAFF_ADMIN_SECRET`). Les e-mails sont envoyés par **Notification seule** (`IEmailSender`, **Mailpit** en développement, `http://localhost:8025`). Justificatifs dans **MinIO** (image construite depuis `docker/minio/Dockerfile`, console `http://localhost:9001`, variables `MINIO_ROOT_USER`, `MINIO_ROOT_PASSWORD`, `MINIO_KMS_SECRET_KEY`, liens signés de 5 minutes, `DocumentStore:PublicEndpoint`) ; le simulateur de stockage et d'administration Keycloak est refusé en Production. Lien d'invitation : `HEALTHY_INVITATIONS_BASE_URL` (défaut `http://localhost:4202/invitation`, port du portail pro). **Les conteneurs de `docker-compose.yml` ont un nom fixe** (`healthy-*`) : un seul projet compose par poste (recette sous WSL : fichier d'override local, voir [docs/RUNBOOKS.md](docs/RUNBOOKS.md)). Exploitation : MinIO, Mailpit, rejeu de la synchronisation Keycloak et requête du journal d'audit dans les runbooks.

- **Comptes patients et recette** (itération 13) : **Patient étendu** (profil, couvertures, proches avec deux responsables au plus, demande de suppression à +30 jours annulée par la reconnexion, anonymisation par une tâche horaire `FOR UPDATE SKIP LOCKED`) ; la table `Patients` est sous RLS par `app.patient_id`, et le rôle de support lit la vue en lecture seule `support_patient_accounts` (le changement de numéro passe par la portée `SupportPhoneChange`) ; le chemin système passe par la portée nommée `app.patient_system`, ouverte pour quatre motifs fermés seulement (`LegacyStaffRoutes`, `IdentitySynchronisation`, `SupportPhoneChange`, `AccountDeletionTask`, figés par `PatientSystemAccessArchitectureTests`). Le client confidentiel **`healthy-patient-admin`** (`HEALTHY_KC_PATIENT_ADMIN_SECRET`) pose le claim `patient_id`, change le téléphone, ferme les sessions et supprime le compte (files `patient.identity-sync.*`, rejouables). Les consentements et la projection `guardianships` sont dans Compliance. **Les SMS** sont envoyés par **Notification seule** (`ISmsSender`) : simulateur qui dépose chaque SMS dans **Mailpit** (`<numéro>@sms.seneya.local`), pas d'adaptateur HTTP ; l'OTP de connexion se lit par le simulateur de Keycloak. Plafonds d'OTP par adresse IP et global (REV-11-011). **Recette** : cluster **k3s** local à un nœud (`deploy/k8s/`, Kustomize, images par digest, `ASPNETCORE_ENVIRONMENT=Staging` et jamais `Production`), hôtes `*.recette.seneya.local`, secrets par `deploy/scripts/create-secrets-recette.sh` (fichier `deploy/secrets.recette.env` non versionné), smoke test `deploy/scripts/smoke-recette.sh`, déploiement continu par **Flux** qui met à jour les digests sur la branche **`deploy/recette`** (jamais `develop`) ; job CI `k8s` (`kustomize build` + `kubeconform -strict`) ; procédure : [docs/RUNBOOKS.md](docs/RUNBOOKS.md).

- **Annuaire et Keycloak 26** (itération 14) : **Directory** tient la projection de recherche, table `SearchEntries` (`search_entries` du DAT ; une ligne par praticien et site, une par établissement et site ; PostGIS, `unaccent`, `pg_trgm`) et table `PublicActs` (`public_acts` du DAT), **tables publiques hors RLS** (exception figée par `PublicTablesArchitectureTests`), recalculées par clé à chaque événement (`staff.professional-profile-changed`, `staff.act-changed`, `appointment.slots-changed`, `compliance.coverage-catalog-imported`, appartenances et vérifications) ; routes **anonymes** `/api/v1/directory/search`, `/professionals/{id}` et `/establishments/{id}` (POL-100, paramètre `fields` pour le mode « données réduites », `directory.not_found` pour une fiche non publiée) ; reconstruction complète : `dotnet Healthy.Directory.Api.dll rebuild-search` ; `Directory:Search:SimilarityThreshold` règle la tolérance aux fautes. **Patient** tient les favoris (`/api/v1/patients/me/favorites`, 50 au plus, **RLS par `app.patient_id`**) et la projection `directory_listings` alimentée par `directory.listing-changed`. **Compliance** tient le catalogue CMU versionné (import `PUT /api/v1/admin/coverage/catalog`, POL-192, lecture publique `GET /api/v1/coverage/catalog`, historique `GET /api/v1/admin/coverage/catalog/versions`) ; information déclarative, jeu de recette fictif. `next_available_at` n'a pas de producteur avant l'itération 15 : le tri retombe sur la distance puis le nom. Cartes : Leaflet (web, composant partagé `app-ui-map`) et Mapsui (mobile), URL des tuiles en configuration, aucune tuile en mode « données réduites ». Jeu de données de recette : tests `Seed` de `Healthy.E2E` (ignorés par défaut, par l'API de la Gateway, idempotents). **Keycloak 26.8.3** : le compte d'amorçage est posé par `KC_BOOTSTRAP_ADMIN_USERNAME` et `KC_BOOTSTRAP_ADMIN_PASSWORD` (compose, k8s, fixtures) (noms identiques dans `.env`, `deploy/secrets.recette.env` et le Secret `healthy-secrets`, sans conversion) ; options du fournisseur OTP SMS et montée de version : [Healthy.Keycloak/README.md](Healthy.Keycloak/README.md) et [docs/RUNBOOKS.md](docs/RUNBOOKS.md).

## Structure d'un service

`Healthy.<Service>/src/` : `Domain`, `Application`, `Infrastructure`, `Api` ; tests dans `tests/`. Les services référencent `Healthy.Shared` par `ProjectReference`. Solution par service : `Healthy.<Service>/Healthy.<Service>.slnx`.

## Conventions

- `Result` / `Error` plutôt que des exceptions métier ; validation par FluentValidation.
- **Outbox obligatoire** : un gestionnaire d'événement de domaine écrit via `IOutboxWriter`, jamais via `IMessagePublisher`.
- **CQRS à décorateurs** (aucune bibliothèque de médiation, règle 5.A.7) : abstractions dans `Healthy.Shared.Application.Cqrs` (`ICommand`, `ICommand<TResult>`, `IQuery<TResult>`, `ICommandHandler<>`, `ICommandHandler<,>`, `IQueryHandler<,>`, `IDomainEventHandler<>`), méthode `HandleAsync`. Pipeline Logging → Validation → Retry (retry sur les commandes seulement), enregistré par `services.AddCqrsHandlers(Assembly)` (un seul appel par collection). Les handlers sont injectés **sous la forme à arité 2** (`ICommandHandler<X, Result>`, même pour une commande sans résultat) et en `[FromServices]` dans les actions des contrôleurs ; chaque API a un test `FromServicesResolutionTests` qui vérifie leur résolution.
- Tests : xUnit + Shouldly + Moq, nommage `Given_When_Then`.
- Tests d'architecture : un projet `Healthy.<Service>.ArchitectureTests` par service (et pour Shared), règles partagées dans `Healthy.Shared/tests/Healthy.Shared.Testing/Architecture/` (NetArchTest.Rules). **Toute nouvelle interface CQRS (commande, requête, gestionnaire) est ajoutée à `CqrsConventions`**, sinon les règles 5.A.5 et 5.A.6 ne la voient pas.
- Tests d'intégration : `[Trait("Category", "Integration")]`, `[Collection("Integration")]`, noms d'exchange et de file uniques (`MessagingTestNames`), jamais `healthy.exchange`.
- **Langue** : documentation, commentaires XML (`///`) et notes en **français** pour tout code nouveau ou modifié ; noms de code, messages de log et d'exception en **anglais**.

## Commandes

```powershell
dotnet build Healthy.Shared/Healthy.Shared.slnx
dotnet test Healthy.<Service>/Healthy.<Service>.slnx --filter "Category!=Integration"   # sans Docker
dotnet test Healthy.<Service>/Healthy.<Service>.slnx --filter "FullyQualifiedName~ArchitectureTests"   # tests d'architecture seuls (sans Docker)
dotnet test Healthy.Shared/Healthy.Shared.slnx --filter "Category=Integration"          # Docker requis
docker compose up -d                                                                     # PostgreSQL, RabbitMQ, Redis, Keycloak (image construite avec le fournisseur OTP SMS)
cd Healthy.Keycloak/healthy-keycloak-sms-otp; ./mvnw -B verify                           # authenticator : tests JUnit et intégration (Docker, donc WSL) ; ./mvnw -B test sans Docker
dotnet ef database update --project ../Healthy.<Service>.Infrastructure/Healthy.<Service>.Infrastructure.csproj --connection "Host=localhost;Port=5432;Database=Healthy<Service>;Username=healthy_migrator;Password=$HEALTHY_DB_MIGRATOR_PASSWORD"   # depuis Healthy.<Service>/src/Healthy.<Service>.Api ; les services tournent sous healthy_app (D2, it. 09)
```

**CI** : `.github/workflows/ci.yml` (jobs `backend` en matrice par solution, `integration` avec Docker, `web`, `design-system`, `mobile`, `keycloak`) ; le SDK est fixé par `global.json` et lu par la CI. Les actions sont épinglées par SHA de commit complet (version en commentaire). **Les projets de tests d'intégration créés par une itération s'ajoutent au job `integration` de `ci.yml`, dans cette même itération.**

**Web et mobile (itération 10)** :

```powershell
cd Healthy.Web; npm ci; npx ng test <projet> --watch=false --coverage; npx ng build <projet>; npx ng lint   # projets : shared, backoffice, patient-web, pro-portal
cd Healthy.Web; npm run generate:api                                                                        # client Angular généré depuis openapi.yaml (ng-openapi-gen)
cd Healthy.DesignSystem; npm ci; npm run check                                                              # puis git diff --exit-code -- dist
dotnet test Healthy.Mobile/tests/Healthy.Mobile.Core.Tests                                                  # et Healthy.Mobile.ArchitectureTests
dotnet build Healthy.Mobile/src/Healthy.Mobile.Patient -f net10.0-android -c Release                        # idem Healthy.Mobile.Pro ; APK dans bin/Release/net10.0-android/
dotnet format Healthy.Mobile/Healthy.Mobile.slnx --verify-no-changes
pwsh Healthy.Mobile/scripts/generate-api.ps1                                                                 # client .NET généré (Kiota) ; équivalent bash : generate-api.sh
```

**Prérequis MAUI** (installés par le développeur, jamais par un script du dépôt) : charge de travail `dotnet workload install maui-android` (10.0.110, ensemble 10.0.404), SDK Android (`ANDROID_HOME`, plateformes 34 à 37, build-tools 36.0.0) et JDK 21 (`JAVA_HOME`). Pas de charge de travail iOS hors macOS : la cible `net10.0-ios` n'est construite que par `.github/workflows/mobile-ios.yml` (manuel et hebdomadaire). `Healthy.Mobile` est **hors de `healthy.slnx`** ; détail : [Healthy.Mobile/README.md](Healthy.Mobile/README.md). L'application Patient se connecte (OIDC, biométrie) ; trafic en clair vers `10.0.2.2` (émulateur) et `localhost` (téléphone USB par `adb reverse`, `-p:HealthyDevHost=localhost`) en **Debug seulement**, vérifié sur l'APK Release par le job `mobile` ; émulateur : pile démarrée avec `HEALTHY_KC_HOSTNAME=http://10.0.2.2:8080`.

Migrations de tous les services : voir [docs/RUNBOOKS.md](docs/RUNBOOKS.md).

**Docker, qualité et release** (détail : [docs/CHAINE_CI_CD.md](docs/CHAINE_CI_CD.md)) :

```powershell
docker compose -f docker-compose.yml -f docker-compose.full.yml up -d --build   # pile complète ; Gateway http://localhost:5160/health
dotnet format Healthy.<Service>/Healthy.<Service>.slnx --verify-no-changes       # job quality (bloquant)
git grep -nE "uses: [^@]+@(v[0-9]|main|master)" -- .github/workflows              # attendu : vide (actions épinglées par SHA)
git-cliff --tag vX.Y.Z --output CHANGELOG.md                                      # avant le tag, sur release/vX.Y.Z puis PR vers develop, puis PR develop vers main
bash scripts/ci-local/ci-local.sh                                                 # tous les checks de la CI en local, avant toute PR (Git Bash + WSL ; --no-wsl, --no-mobile)
```

- Workflows : `ci.yml` (checks `backend`, `integration`, `web`, `design-system`, `mobile`, `keycloak`, `quality`, `audit`, `e2e`), `code-security.yml` (`semgrep`, `gitleaks`), `images.yml` (scan Trivy puis publication GHCR), `mobile-ios.yml` (compilation iOS non signée, manuel et hebdomadaire, non obligatoire), `release.yml` (tag `vX.Y.Z` posé sur `main`). Outils tiers (Trivy, Semgrep, gitleaks, git-cliff) : image épinglée par digest ou binaire à somme vérifiée, sans action tierce ; seules les actions `actions/*` et `docker/*` sont utilisées, épinglées par SHA.
- Seuils : couverture dans `.github/coverage-thresholds.json` (cliquet : jamais à la baisse) ; exceptions d'audit datées dans `.github/audit-exceptions.md`.

## Particularités

- Poste Windows, shell PowerShell (Bash disponible). Préserver les **fins de ligne** et l'encodage des fichiers modifiés par script.
- Docker est requis pour les tests d'intégration (Testcontainers). Sur ce poste il n'est disponible que sous **WSL** : copier le dépôt hors de `/mnt/c` sans `bin`/`obj` (`rsync -a --exclude bin --exclude obj`), puis `wsl bash -lc 'cd ~/hs-it/Healthy.Shared && dotnet test tests/Healthy.Shared.Infrastructure.IntegrationTests --filter "Category=Integration"'`.

## Façon de travailler

1. **Aucun commit sans relecture explicite** ; l'accord pour un lot ne vaut pas pour le suivant.
2. **Messages de commit en anglais**, Conventional Commits (`feat(messaging): …`), corps `Iteration NN (tasks x to y)`.
3. S'arrêter aux **points d'arrêt** du plan d'itération.
4. Toute décision ou écart au plan est consigné dans la note `docs/realisation/implementation-notes/iteration-NN.md`, dans la même tâche.
5. Un correctif commence par un test rouge ; aucun test existant n'est supprimé ni affaibli sans justification écrite.
