# Iteration 06 - Industrialisation et dette technique

**Goal:** Builds reproductibles et versions centralisées, une CI qui exécute toutes les familles de tests, des images Docker par composant et des E2E déterministes ; résorber la dette mineure restante.
**Architecture:** `Directory.Build.props` et `Directory.Packages.props` à la racine ; `global.json` ; workflows GitHub Actions ; un Dockerfile multi-étapes par API, pour la Gateway et pour le Dashboard ; profil `docker compose` « full ».
**Tech Stack:** .NET 10 SDK, NuGet Central Package Management, GitHub Actions (dépôt hébergé sur GitHub), Docker, Testcontainers.
**Reference executable:** racine du dépôt, `Healthy.*/src/*.Api/`, `Healthy.Gateway/`, `Healthy.Dashboard/`, `Healthy.E2E/` ; contrats : `docs/PLAN_DE_TRAVAIL.md` § chantiers 6 et 7, `README.md` § production.

## Analyse de l'itération 05

MediatR est retiré ; 4 familles de tests existent (unitaires, intégration, architecture, E2E), mais rien ne les exécute automatiquement.

*(À compléter.)*

## Objectif

Réaliser 6.1 à 6.6, 7.1, 7.5, 7.6, 5.C.1 et 5.C.2.

## Périmètre

**Inclus :**

- CPM ;
- `Directory.Build.props` ;
- `global.json` ;
- CI ;
- Dockerfiles ;
- compose « full » ;
- E2E en CI ;
- dette 7.1, 7.5, 7.6 ;
- évaluation documentée de 6.5 (NuGet pour Shared).

**Exclus :**

- déploiement vers un environnement cible (non défini) ;
- publication effective de packages NuGet (décision 6.5 seulement).

### Choix de cadrage

| ID | Décision | Alternatives | Justification |
| --- | --- | --- | --- |
| D1 | GitHub Actions | Azure DevOps, GitLab CI | Dépôt hébergé sur GitHub (`origin`). **À confirmer** si une autre plateforme est imposée par le client |
| D2 | Un workflow `ci.yml` avec une matrice par solution (9 entrées) : build, tests unitaires, architecture et intégration (Testcontainers sur `ubuntu-latest`, Docker disponible) ; un job front ; un job E2E sur la stack compose | Un job unique séquentiel | Parallélisme, diagnostic par service |
| D3 | `TreatWarningsAsErrors` activé progressivement : `WarningsAsErrors` limité aux avertissements de nullabilité au départ | Tout en erreur d'emblée | Éviter une itération noyée dans les avertissements existants |
| D4 | `GenerateDocumentationFile=true` avec `NoWarn` sur CS1591 pour l'instant | CS1591 actif | La documentation XML est traitée à l'itération 08, qui retirera ce `NoWarn` pour Shared |
| D5 | Shared reste en `ProjectReference` ; la décision 6.5 est documentée sous forme d'ADR courte | Publier les packages maintenant | Coût (feed, versionnage) sans besoin immédiat de déploiement indépendant ; décision à revoir avant la mise en production |
| D6 | Images de base `mcr.microsoft.com/dotnet/aspnet:10.0` (exécution) et `sdk:10.0` (build), utilisateur non root | Images chiseled | Simplicité ; chiseled envisageable plus tard |

## Livrables

| Livrable | Chemin cible | Résultat attendu |
| --- | --- | --- |
| Build commun | `global.json`, `Directory.Build.props`, `Directory.Packages.props` | Versions centralisées, `.csproj` sans `Version=` |
| CI | `.github/workflows/ci.yml` | Exécution sur chaque pull request vers `develop` |
| Conteneurs | `Healthy.<S>/src/Healthy.<S>.Api/Dockerfile` (×7), `Healthy.Gateway/src/Healthy.Gateway/Dockerfile`, `Healthy.Dashboard/Dockerfile`, `docker-compose.full.yml` | Stack complète démarrable par `docker compose -f docker-compose.yml -f docker-compose.full.yml up` |
| E2E déterministes | `Healthy.E2E/tests/**` | Un statut attendu par scénario ; scénarios `Skip` activés |
| Dette | publisher (7.1), Billing (7.5), Gateway (7.6) | Voir les tâches |
| ADR | `docs/adr/0001-shared-en-project-reference.md` | Décision 6.5 |

## Tâches principales

### Task 1: Initialiser la trace de réalisation de l'itération 06

- [ ] **Step 1:** Note `iteration-06.md`, avec confirmation de D1 par l'utilisateur.

### Task 2: Central Package Management et propriétés communes (6.2, 6.3)

**Files:** Create `global.json`, `Directory.Build.props`, `Directory.Packages.props` ; Modify tous les `.csproj` (≈ 45)

- [ ] **Step 1:** Inventaire des versions :
  ```
  git grep -h "PackageReference Include" -- "*.csproj" | Sort-Object -Unique
  ```
  En cas de versions divergentes pour un même package, retenir la plus haute et consigner le choix.
- [ ] **Step 2:** `Directory.Packages.props` (`ManagePackageVersionsCentrally=true`) ; retirer les attributs `Version` des `.csproj` par script, en préservant les fins de ligne (CRLF/LF d'origine).
- [ ] **Step 3:** `Directory.Build.props` : `TargetFramework`, `Nullable`, `ImplicitUsings`, `LangVersion`, `GenerateDocumentationFile` (D4), `WarningsAsErrors=nullable` (D3), analyseurs .NET.
- [ ] **Step 4:** `global.json` : version du SDK .NET 10 installée, `rollForward: latestFeature`.
- [ ] **Step 5: Vérifier** : toutes les solutions compilent et sont vertes ; `git grep -n 'Version="' -- "*.csproj"` ne renvoie que des exceptions motivées.

### Task 3: Dette du publisher (7.1)

**Files:** Modify `RabbitMQMessagePublisher.cs` ; tests associés

- [ ] **Step 1:** Supprimer les `GetAwaiter().GetResult()` du constructeur : initialisation paresseuse et asynchrone à la première publication (la méthode `GetChannelAsync` existe déjà), déclaration de l'exchange une fois par canal.
- [ ] **Step 2:** Test : l'API démarre et répond à `/health` (Degraded) avec RabbitMQ arrêté.

### Task 4: Devise et montant du brouillon de facture (7.5)

**Files:** Modify `AppointmentCompletedIntegrationEventHandler.cs` (Billing), options `Billing:DraftInvoice:{Currency, DefaultAmount}` dans `appsettings.json`

- [ ] **Step 1:** Remplacer les valeurs codées en dur par une option typée validée au démarrage (`ValidateOnStart`). Devise par défaut : **XOF** (franc CFA BCEAO, validé le 19/11/2026).
- [ ] **Step 2:** XOF n'a **pas de subdivision** (0 décimale, ISO 4217) :
  - vérifier comment `Invoice` et ses validateurs traitent les décimales ;
  - définir l'arrondi des montants (entier pour XOF) ;
  - vérifier l'affichage côté Dashboard ;
  - consigner la règle dans la note.
- [ ] **Step 3:** Tests unitaires et d'intégration ajustés (dont un montant XOF avec décimales → arrondi ou rejet, selon la règle retenue).

### Task 5: Liveness de la Gateway (7.6)

**Files:** Modify `Healthy.Gateway/src/Healthy.Gateway/Extensions/HealthCheckExtensions.cs`, `Program.cs` ; tests Gateway

- [ ] **Step 1:** `/health/live` (aucune dépendance, toujours 200 si le processus répond) ; `/health` reste agrégé, et `/health/ready` en devient l'alias.
- [ ] **Step 2:** Même paire `/health/live` et `/health/ready` sur les API via `ApiDefaultsExtensions`.

### Task 6: Dockerfiles et compose « full » (6.4)

**Files:** Create les 9 Dockerfiles, `docker-compose.full.yml`, `.dockerignore`

- [ ] **Step 1:** Dockerfile multi-étapes. Le contexte de build est la **racine du dépôt** (nécessaire à cause des `ProjectReference` vers Shared et des fichiers `Directory.*`). Utilisateur non root.
- [ ] **Step 2:** Dashboard : build Angular puis `nginx:alpine` servant `dist/`, configuration d'environnement injectée au démarrage (`env.js`).
- [ ] **Step 3:** `docker-compose.full.yml` : 7 API, Gateway et Dashboard ; dépendances `service_healthy` ; job de migration (`dotnet ef migrations bundle`) exécuté avant les API.
- [ ] **Step 4: Vérifier**
  ```
  docker compose -f docker-compose.yml -f docker-compose.full.yml up -d --build
  curl http://localhost:5160/health
  ```
  Expected: 200, tous les backends Healthy.

### Task 7: E2E déterministes (5.C.1, 5.C.2)

**Files:** Modify `Healthy.E2E/tests/Healthy.E2E.Tests/*.cs`, `appsettings.E2E.json`

- [ ] **Step 1:** Configuration E2E explicite : `AuthMode` (`Development` | `Keycloak`). Chaque test attend **un** statut selon ce mode ; suppression des `ShouldBeOneOf` larges et des retours anticipés.
- [ ] **Step 2:** Activer les scénarios `Skip` :
  - backend arrêté → 503 (via `docker compose stop billing-api`) ;
  - événement `appointment.completed` → facture visible via la Gateway (polling 15 s).
- [ ] **Step 3:** Jeton Keycloak obtenu par *password grant* sur un utilisateur de test du realm (à ajouter dans `docker/keycloak/realm-healthy.json`, sans secret réel).

### Task 8: CI (6.1, 6.6)

**Files:** Create `.github/workflows/ci.yml`

- [ ] **Step 1:** Jobs :
  - `backend` : matrice des 9 solutions ; `dotnet test` complet ; collecte de la couverture (coverlet, déjà référencé) ;
  - `frontend` : `npm ci`, `npm run build`, tests ;
  - `e2e` : compose « full », puis `dotnet test Healthy.E2E` ; dépend de `backend` ;
  - `audit` : `dotnet list package --vulnerable --include-transitive` et `npm audit --audit-level=high`, en échec si vulnérabilité haute ou critique.
- [ ] **Step 2:** Déclencheurs : `pull_request` vers `develop` et `main`, `push` sur `develop`.
- [ ] **Step 3:** Ouvrir une PR de test et vérifier que tous les jobs sont verts. Temps total cible : moins de 20 min.

### Task 9: ADR 6.5 et clôture

- [ ] **Step 1:** `docs/adr/0001-shared-en-project-reference.md` : contexte, options (ProjectReference, NuGet interne, sous-module), décision D5, conditions de révision.
- [ ] **Step 2:** `README.md` : section démarrage avec le compose « full » (la traduction vient à l'itération 08) ; `CLAUDE.md` (commandes CI et Docker).
- [ ] **Step 3:** Note, statuts (6.x, 7.1, 7.5, 7.6, 5.C.1, 5.C.2).

## Dépendances

- Itération 05 close.
- Confirmation de D1 (plateforme de CI). Devise : XOF (validée).

## Critères d'acceptation

- [ ] Aucune version de package en dehors de `Directory.Packages.props` (sauf exception motivée).
- [ ] CI verte sur une PR, tous les jobs en moins de 20 min.
- [ ] Stack complète démarrable en une commande, Gateway `/health` à 200.
- [ ] E2E sans assertion permissive, exécutés en CI.
- [ ] Une API démarre sans RabbitMQ (7.1).

## Tests et validations

```
foreach ($s in git ls-files '*.slnx' | ? { $_ -ne 'healthy.slnx' }) { dotnet test $s }
docker compose -f docker-compose.yml -f docker-compose.full.yml up -d --build
dotnet test Healthy.E2E/Healthy.E2E.slnx
```

## Risques

| Risque | Impact | Mitigation |
| --- | --- | --- |
| Conflits de versions lors de la centralisation | Build cassé | Inventaire préalable (Task 2, Step 1), passage service par service |
| Durée de la CI (Testcontainers ×9) | Retour lent | Cache NuGet, matrice parallèle, images préchargées |
| Avertissements de nullabilité devenus erreurs | Itération rallongée | D3 : périmètre réduit, liste consignée |

## Décision de sortie

Clôture quand la CI est verte et protège `develop` (règle de branche à activer par l'utilisateur sur GitHub).

## Exécution proposée

- **Point d'arrêt 1 : tâches 1 à 5** (build commun, dette).
- **Point d'arrêt 2 : tâches 6 et 7** (conteneurs, E2E).
- **Point d'arrêt 3 : tâches 8 et 9** (CI, ADR).
