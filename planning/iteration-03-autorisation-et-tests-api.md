# Iteration 03 - Autorisation et tests d'API

**Goal:** Les policies d'autorisation fonctionnent dans tous les modes (auth Keycloak active ou mode développement), le démarrage sans IdP est interdit hors Development, et chaque API est couverte par des tests qui démarrent réellement l'application sur PostgreSQL.
**Architecture:** `AddKeycloakJwtAuthentication` enregistre toujours les policies ; en Development sans `Authority`, un schéma d'authentification de développement fournit une identité configurable. Tests via `WebApplicationFactory` avec un schéma de test piloté par en-tête.
**Tech Stack:** ASP.NET Core 10, JWT Bearer, `Microsoft.AspNetCore.Mvc.Testing`, Testcontainers.
**Reference executable:** `Healthy.Shared/src/Healthy.Shared.Infrastructure/Authentication/`, `Authorization/`, contrôleurs des 7 API ; contrats : `README.md` § Authorization (RBAC), `docker/keycloak/realm-healthy.json`, `docs/SECURITE.md` (créé ici).

## Analyse de l'itération précédente

> **Révision du 20/11/2026** (relecture avant réalisation, après la clôture de l'itération 02). Le plan initial supposait une dépendance à la seule itération 00. L'itération 02 a, hors périmètre, livré une partie du chantier 3 (correctif REV-02-003, commit `9617d20`) ; le plan est ajusté en conséquence.

**État du code au démarrage** (`AuthenticationServiceExtensions.cs`) :

| Point | État | Effet sur ce plan |
| --- | --- | --- |
| 3.1 (policies introuvables → 500) | **Corrigé de façon permissive** : en Development sans `Authority`, les 5 policies sont enregistrées en `RequireAssertion(_ => true)` | Le test rouge initial (GET `/api/invoices` → 500) serait vert d'emblée. Le défaut restant est que **les règles RBAC ne sont pas exerçables** sans Keycloak : nouveau test rouge CT-03-007 (Task 3) |
| 3.3 (garde hors Development) | **Fait** : `InvalidOperationException` au démarrage ; `IHostEnvironment` déjà passé par `AddSharedApiDefaults` et le Gateway | D3 conservée avec l'exception existante ; plus de `AuthenticationOptionsValidator` |
| 3.2 (`[Authorize]` nu sur `NotificationsController`) | Non traité | D6 inchangée |

**Restent à livrer :** D1 (une seule définition des policies, réelle dans tous les modes), D2 (schéma `Development` à rôles configurables à la place des policies permissives), D6 (`RequireStaffMember`).

**Autres constats :**

- Les projets `IntegrationTests` de Billing, MedicalRecords et Notification existent (itération 02), chacun avec sa fabrique (`BillingApiFactory`, `MedicalRecordsApiFactory`, `NotificationApiFactory`), en environnement `Development` sans `Authority`, consommateur RabbitMQ démarré, base migrée **avant** le démarrage de l'hôte. Ils sont déjà dans le job `integration` de `ci.yml`.
- Seuls ces 3 services exposent `public partial class Program` ; Patient, Staff, Inventory et Appointment doivent l'ajouter.
- Les endpoints réels ne suivent pas tous le modèle CRUD (voir Task 6) : Notifications (GET `{id}`, GET liste, PATCH `{id}/read`), Appointments (pas de liste ni de suppression ; transitions d'état), MedicalRecords (pas de liste ; lecture par `patient/{patientId}`).
- Le Gateway appelle aussi `AddKeycloakJwtAuthentication` : il hérite de D1/D2.
- Le Dashboard reflète les policies dans `Healthy.Dashboard/src/app/core/auth/policies.ts`.
- `Microsoft.AspNetCore.Mvc.Testing` est une référence morte dans 4 projets `*.Api.Tests` (Appointment, Inventory, MedicalRecords, Patient).
- Réserves de l'itération 02 reprises ici : démarrage en `Production` sans `Authority` et garde d'authentification vérifiés seulement par des tests unitaires (couverts par CT-03-005).

## Objectif

Corriger 3.1 à 3.3, poser la matrice des droits comme contrat, et livrer 5.B.2 (tests d'API sur vraie base) et 5.B.3 (tests 200 / 401 / 403).

## Périmètre

**Inclus :**

- module d'authentification partagé ;
- les 7 API ;
- document de sécurité (matrice, politiques `POL-xxx`) ;
- projets `IntegrationTests` des 4 services restants ;
- tests d'API CRUD et de droits.

**Exclus :**

- autorisation à la Gateway (elle relaie le jeton ; vérification au niveau des API) ;
- ABAC (portée par patient) ;
- remplacement des tests repository EF InMemory (limite documentée, voir D5).

### Choix de cadrage

| ID | Décision | Alternatives | Justification |
| --- | --- | --- | --- |
| D1 | Les policies (et la fallback policy `RequireAuthenticatedUser`) ont **une seule définition**, réelle, enregistrée dans tous les modes ; les policies permissives `RequireAssertion(_ => true)` de REV-02-003 sont supprimées | Garder les policies permissives en Development | Un seul chemin de code ; les règles RBAC sont les mêmes partout |
| D2 | En `Development` sans `Authority` : schéma `DevelopmentAuthenticationHandler` qui authentifie chaque requête avec les rôles de `Authentication:Development:Roles` (défaut : `admin`). S'applique aussi au Gateway | `AllowAnonymous` global | Les règles RBAC restent exerçables localement (il suffit de changer les rôles) |
| D3 | Hors `Development`, une `Authority` vide fait **échouer le démarrage** (`InvalidOperationException`, **déjà livré** par REV-02-003 et conservé) | `OptionsValidationException` (plan initial) ; simple avertissement | 3.3 : impossible de déployer une API ouverte par erreur ; pas de réécriture d'un comportement testé |
| D4 | Tests : `TestAuthenticationHandler`, rôles passés dans l'en-tête `X-Test-Roles` ; absence d'en-tête = non authentifié (401) | Vrais jetons Keycloak (Testcontainers Keycloak) | Rapide et déterministe ; un test E2E avec Keycloak réel reste à l'itération 06 |
| D5 | Les tests repository sur EF InMemory sont conservés ; les comportements dépendant du SGBD (recherche, pagination, unicité) sont couverts par les tests d'API sur PostgreSQL | Tout migrer | Coût élevé, bénéfice marginal une fois les API testées |
| D6 | Policy de `NotificationsController` : nouvelle `POL` **`RequireStaffMember`** = admin, doctor, nurse, receptionist, billing_staff (**validé le 19/11/2026**) | `[Authorize]` simple (tout utilisateur authentifié) ; `RequireReceptionistOrAbove` | Les notifications concernent des patients : accès réservé au personnel |
| D7 | `ApiFactoryBase<TProgram, TDbContext>` **remplace** les 3 fabriques de l'itération 02, qui en deviennent des dérivées (consommateur RabbitMQ conservé quand `ConnectionStrings:RabbitMQ` est fourni) (**validé le 20/11/2026**) | Faire coexister les deux familles de fabriques | Un seul chemin de démarrage de l'API en test ; un seul endroit pour l'authentification de test |
| D8 | Tests d'API : « cycle de vie complet des endpoints exposés » plutôt que CRUD uniforme ; les données sans endpoint de création (Notifications) sont insérées par le `DbContext` | Ajouter des endpoints pour les tests | Ne pas modifier le contrat REST pour les besoins des tests |
| D9 | Les défauts de production révélés par les tests d'API (Task 6, partie A) sont **corrigés dans cette itération**, par un correctif minimal : `IUnitOfWork.SaveChangesAsync` dans `DeleteInvoiceCommandHandler`, `UpdateLastActivityDateCommandHandler`, `AdjustItemQuantityCommandHandler` ; attributs `[DbContext]` / `[Migration]` sur les 3 migrations Staff sans `.Designer.cs`. Les autres gestionnaires présentant le même défaut sont **recensés** et soumis à l'utilisateur avant correction (**validé le 20/11/2026**). **Étendue après la partie B (validé le 20/11/2026)** : `UpdateAppointmentNotesCommandHandler` et `DeleteMedicalRecordCommandHandler` (même correctif) ; `AppointmentRepository.HasOverlappingAppointmentAsync` (filtre sur `Status.Value` non traduisible par EF Core : création et report en 500) | Réserve avec tests rouges en CI | Écart au périmètre assumé : des API qui répondent succès sans enregistrer, et un service Staff inutilisable sur base neuve |

## Livrables

| Livrable | Chemin cible | Résultat attendu |
| --- | --- | --- |
| Contrat sécurité | `docs/SECURITE.md` | Rôles, matrice ressource × rôle, `POL-001`… reliées aux noms de policy du code |
| Authentification partagée | `Authentication/AuthenticationServiceExtensions.cs`, `Authentication/DevelopmentAuthenticationHandler.cs`, `Authorization/Policies.cs` | D1, D2, D6 (D3 déjà en place) |
| Kit de test | `Healthy.Shared/tests/Healthy.Shared.Testing/Web/TestAuthenticationHandler.cs`, `ApiFactoryBase<TProgram, TDbContext>` | Factory générique réutilisée par les 7 services (D7) |
| Tests d'API | `Healthy.<S>/tests/Healthy.<S>.IntegrationTests/Api/` (×7) | Cycle de vie des endpoints sur PostgreSQL (D8) + matrice de droits |
| CI | `.github/workflows/ci.yml` | Job `integration` étendu aux 4 nouveaux projets |

## Tâches principales

### Task 1: Initialiser la trace de réalisation de l'itération 03

- [x] **Step 1:** Note `iteration-03.md` (base, D1-D8, révision du 20/11/2026 et état hérité de REV-02-003) et section dans `docs/realisation/README.md`.

### Task 2: Rédiger le contrat de sécurité et le cahier de recette

**Files:** Create `docs/SECURITE.md`, `docs/realisation/recette/iteration-03.md`

- [x] **Step 1:** `docs/SECURITE.md`, avec :
  - les rôles du realm ;
  - la matrice (Patients, Staff, Appointments, Items, MedicalRecords, Invoices, Notifications × 6 rôles + anonyme) ; le rôle `user` n'ouvre aucune ressource (403 partout), à écrire explicitement ;
  - le catalogue `POL-001 RequireAdmin`… `POL-006 RequireStaffMember` ;
  - les endpoints anonymes (`/health`) ;
  - les modes d'authentification (Keycloak ; Development avec identité configurable, D2, Gateway compris ; interdit hors Development, D3).
- [x] **Step 2:** Faire valider la matrice par l'utilisateur (**point d'arrêt**). D6 (`RequireStaffMember`) et D7 (fabrique unique) sont déjà arbitrés. **Matrice validée telle quelle le 20/11/2026.**
- [x] **Step 3:** Cas de test :

  | CT | Cas | Type |
  | --- | --- | --- |
  | CT-03-001 | Development sans Authority : GET `/api/invoices` → 200 | Auto |
  | CT-03-002 | Sans identité → 401 sur chaque API | Auto |
  | CT-03-003 | Rôle non autorisé → 403 (une ligne par cellule « non » de la matrice) | Auto |
  | CT-03-004 | Rôle autorisé → 200 | Auto |
  | CT-03-005 | Production sans Authority → échec du démarrage (`InvalidOperationException`), via la fabrique d'API (lève la réserve de l'itération 02) | Auto |
  | CT-03-006 | Keycloak réel : utilisateur `receptionist` via Dashboard → Patients OK, MedicalRecords refusé | Manuel |
  | CT-03-007 | Development sans Authority, `Authentication:Development:Roles=receptionist` : GET `/api/invoices` → 403 | Auto |

### Task 3: Tests du mode Development (rouge pour D2)

**Files:** Create `Healthy.Billing/tests/Healthy.Billing.IntegrationTests/Api/AuthorizationModeTests.cs`

- [x] **Step 1:** `Given_DevelopmentWithoutAuthority_When_GetInvoices_Then_200` (CT-03-001) avec la configuration par défaut (pas de `TestAuthenticationHandler`). **Attendu vert dès maintenant** (3.1 corrigé par REV-02-003) : test de non-régression, à consigner comme tel.
- [x] **Step 2:** `Given_DevelopmentWithReceptionistRole_When_GetInvoices_Then_403` (CT-03-007) avec `Authentication:Development:Roles=receptionist`.
- [x] **Step 3: Vérifier** que le test du Step 2 **échoue** (200 : les policies permissives acceptent tout). C'est le rouge qui justifie D1/D2. S'il passe, le consigner et réduire la Task 4 à D6.

### Task 4: Corriger l'authentification partagée (D1, D2, D6)

**Files:** Modify `AuthenticationServiceExtensions.cs`, `Authorization/Policies.cs` ; Create `DevelopmentAuthenticationHandler.cs` ; Modify `NotificationsController.cs`, `Healthy.Dashboard/src/app/core/auth/policies.ts` (et `roles.ts` si besoin) ; Modify `Healthy.Gateway/src/Healthy.Gateway/Program.cs` (`/health` anonyme et `public partial class Program`) et `Healthy.Gateway/tests/Healthy.Gateway.Tests/Healthy.Gateway.Tests.csproj` (`Microsoft.AspNetCore.Mvc.Testing`, même version que les autres projets) pour le test du Step 5

- [x] **Step 1:** Extraire l'enregistrement des policies **réelles** et de la fallback policy dans une méthode commune `AddHealthyAuthorizationPolicies()`, appelée dans les deux branches ; supprimer les policies permissives `RequireAssertion(_ => true)` (D1).
- [x] **Step 2:** Branche sans `Authority` en `Development` : schéma par défaut `Development` (D2), rôles lus dans `Authentication:Development:Roles`, **chaîne séparée par des virgules** (ex. `doctor,nurse`, espaces ignorés ; compatible variable d'environnement `Authentication__Development__Roles`), défaut `admin` si absente ou vide (REV-03-002). La garde hors Development (D3) est conservée telle quelle.
- [x] **Step 3:** Policy `RequireStaffMember` (D6) appliquée à `NotificationsController` ; policy miroir ajoutée dans `policies.ts` (Dashboard) et utilisée par la route des notifications si elle est gardée.
- [x] **Step 4:** Tests unitaires dans `Healthy.Shared.Infrastructure.Tests/Authentication/` : adapter `Given_NoAuthorityInDevelopment_When_EvaluatingPolicies_Then_AnonymousUserIsAllowed` (devient : identité de développement avec rôles configurés ; justification écrite dans la note, règle 5) ; ajouter un test par rôle configuré (autorisé / refusé), un test `RequireStaffMember`, et les tests du format de `Authentication:Development:Roles` : un rôle, plusieurs rôles séparés par des virgules avec espaces, clé absente et clé vide → `admin` (REV-03-009). Les tests existants de la garde (D3) restent inchangés.
- [x] **Step 5:** Vérifier que le Gateway démarre en Development sans `Authority` (schéma `Development`). **Corriger** le `/health` du Gateway (`Healthy.Gateway/src/Healthy.Gateway/Program.cs`) : `.AllowAnonymous()` (ou `AllowAnonymousAttribute`) comme les 7 API, avec un test dans `Healthy.Gateway.Tests` prouvant qu'avec une `Authority` renseignée `/health` ne renvoie pas 401 (écart au périmètre décidé par l'utilisateur le 20/11/2026, à consigner dans la note).
- [x] **Step 6: Vérifier** : `dotnet test Healthy.Shared/Healthy.Shared.slnx`, `dotnet test Healthy.Gateway/Healthy.Gateway.slnx`, tests du Dashboard, puis les tests de la Task 3 → verts.

### Task 5: Kit de test d'API partagé

**Files:** Create `Healthy.Shared/tests/Healthy.Shared.Testing/Web/TestAuthenticationHandler.cs`, `Web/ApiFactoryBase.cs`, `Web/HttpClientExtensions.cs` (`WithRoles(params string[])`)

- [x] **Step 1:** `ApiFactoryBase<TProgram, TDbContext>`, qui :
  - injecte les chaînes de connexion des fixtures ;
  - applique `Database.MigrateAsync()` **avant** le démarrage des hosted services (outbox, consommateur), comme le font les scénarios de l'itération 02 ;
  - impose `TestAuthenticationHandler` comme schéma par défaut (authentification et challenge), quelle que soit la branche suivie par `AddKeycloakJwtAuthentication` ; environnement `Development` par défaut, surchargeable (CT-03-005) ;
  - expose une propriété `protected virtual bool UseTestAuthentication => true` : à `false`, le schéma n'est pas remplacé et l'API garde sa configuration réelle (REV-03-001). `AuthorizationModeTests` (CT-03-001, CT-03-007) utilise une fabrique Billing qui la met à `false`, pour continuer d'exercer le vrai mode Development ;
  - désactive le rate limiting (`RateLimiting:Disabled = true`) ;
  - désactive les hosted services de messagerie si `ConnectionStrings:RabbitMQ` est absent.
- [x] **Step 2:** Faire dériver `BillingApiFactory`, `MedicalRecordsApiFactory` et `NotificationApiFactory` de `ApiFactoryBase` (D7) ; les tests de consommateurs de l'itération 02 restent inchangés et verts (sous WSL).
- [x] **Step 3:** Basculer `AuthorizationModeTests` sur une fabrique Billing à `UseTestAuthentication => false` (REV-03-001) et y ajouter CT-03-005 : `Given_ProductionWithoutAuthority_When_Starting_Then_Throws` (environnement `Production`, pas d'`Authority` : le démarrage lève `InvalidOperationException` dont le message cite `Authentication:Authority`). Vérifier CT-03-001, CT-03-005, CT-03-007 verts sous WSL. *(Complément de l'orchestrateur du 20/11/2026 : CT-03-005 n'était rattaché à aucune étape.)*

> **Renvoi (défaut 1.9, décision utilisateur du 19/11/2026)** : le défaut 1.9 (exchange `healthy.exchange` codé en dur dans les gestionnaires producteurs) est corrigé en **itération 01** (Task 6, Step 2, décision D8), qui modifie déjà ces gestionnaires pour le défaut 1.8. Cette itération n'a rien à corriger : si l'itération 01 est passée, `ApiFactoryBase` injecte l'exchange unique de `MessagingTestNames` (`RabbitMQ:ExchangeName`) et les tests de services qui traversent un gestionnaire producteur sont isolés. Sinon (03 jouée en parallèle avant 01), ces tests publient sur `healthy.exchange` et ne sont pas isolés ; le consigner dans la note.

### Task 6: Tests d'API des 7 services

**Files:** Create `Healthy.<S>/tests/Healthy.<S>.IntegrationTests/` pour Patient, Staff, Inventory, Appointment ; Create `Api/<Ressource>ApiTests.cs` et `Api/<Ressource>AuthorizationTests.cs` dans les 7 ; Modify les `.slnx` ; Modify `Healthy.{Patient,Staff,Inventory,Appointment}/src/*.Api/Program.cs` (`public partial class Program`) ; Modify `.github/workflows/ci.yml` (job `integration`)

- [x] **Step 1:** Cycle de vie bout en bout des endpoints exposés (D8) :

  | Ressource | Scénario |
  | --- | --- |
  | Invoices, Patients, Staff, Items | création → 201 + `Location` ; lecture → 200 ; liste paginée (`page`, `pageSize` 1-100, recherche) ; mise à jour → 200/204 (Items : aussi PATCH `quantity`, Patients : PATCH `last-activity`) ; suppression → 204 ; lecture → 404 en `application/problem+json` |
  | MedicalRecords | création → 201 ; lecture par `id` et par `patient/{patientId}` ; mise à jour ; suppression → 204 ; lecture → 404 |
  | Appointments | création → 201 ; lecture par `id`, `patient/{id}`, `staff/{id}`, `date-range` ; `reschedule`, `notes` ; transitions `confirm` → `complete`, `cancel`, `no-show` (transition invalide → 4xx en `problem+json`) |
  | Notifications | données insérées par le `DbContext` ; lecture par `id` ; liste paginée ; PATCH `{id}/read` ; `id` inconnu → 404 |

- [x] **Step 2:** Droits : `[Theory]` alimentée par la matrice de `docs/SECURITE.md` (rôle → statut attendu, anonyme → 401) pour une lecture et une écriture par ressource (GET liste ou GET `{id}` à défaut de liste ; POST, ou PATCH `{id}/read` pour Notifications).
- [x] **Step 3:** Un service par sous-étape, dans l'ordre Billing, Patient, Staff, Inventory, MedicalRecords, Appointment, Notification. Exécuter les tests du service à chaque fois.
- [x] **Step 4:** Ajouter les 4 nouveaux projets au job `integration` de `ci.yml` (même modèle que Billing), dans cette itération ; mettre à jour le commentaire « Future integration projects ».
- [x] **Step 5:** Retirer `Microsoft.AspNetCore.Mvc.Testing` des projets `*.Api.Tests` où il n'est pas utilisé (Appointment, Inventory, MedicalRecords, Patient : référence morte relevée à l'analyse).
- [x] **Step 6 (D9):** Corriger les défauts révélés par la partie A, chacun depuis son test rouge :
  - les 3 gestionnaires : injecter `IUnitOfWork` et appeler `SaveChangesAsync` après l'appel au repository, comme les gestionnaires voisins du même service ; test unitaire dans `*.Application.Tests` (rouge puis vert) en plus du test d'API rouge existant ; le cycle de vie Billing reprend la vérification du 404 après suppression ;
  - les 3 migrations Staff (`20260217170000_AddServiceAndSpecialties`, `20260217180000_AddSchedule`, `20260217190000_DepartmentRepresentsService`) : ajouter `[DbContext(typeof(StaffDbContext))]` et `[Migration("<id>")]` ; vérifier sur base neuve que `Migrate()` les applique et que `StaffDbContextModelSnapshot` ne génère aucune migration en attente (`dotnet ef migrations has-pending-model-changes` si disponible) ; consigner l'effet sur une base existante dans `docs/RUNBOOKS.md` ;
  - recenser, dans les 7 services, les gestionnaires de commande qui modifient l'état sans `SaveChangesAsync` ; les lister dans la note, sans les corriger (décision de l'utilisateur).
- [x] **Step 7 (D9 étendue):** Corriger les défauts révélés par la partie B, chacun depuis son test rouge :
  - `UpdateAppointmentNotesCommandHandler` (Appointment) et `DeleteMedicalRecordCommandHandler` (MedicalRecords) : même correctif que le Step 6 (`IUnitOfWork.SaveChangesAsync`), test unitaire rouge puis vert ;
  - `AppointmentRepository.HasOverlappingAppointmentAsync` : comparer la propriété convertie elle-même (`a.Status != AppointmentStatus.Cancelled && a.Status != AppointmentStatus.NoShow`, ou équivalent traduisible) au lieu de `a.Status.Value` ; vérifier par un test d'intégration PostgreSQL du repository (rouge puis vert) que des rendez-vous `Cancelled`/`NoShow` sont bien exclus du chevauchement ; les tests d'API rouges (création 201, chevauchement 409, report 200) deviennent verts ; les scénarios d'API qui contournaient la création par `SeedAppointmentAsync` repassent par `POST` quand c'est le sens du test ;
  - la matrice des droits d'Appointments assertera de nouveau 201 pour les rôles autorisés en écriture.

### Task 7: Jouer la recette et clôturer

- [x] **Step 1:** Toutes les solutions au vert (unitaires et intégration).
- [x] **Step 2:** CT-03-006 avec Keycloak (`docker compose up -d`, `Authentication:Authority=http://localhost:8080/realms/healthy`, `RequireHttpsMetadata=false`). Joué OK le 01/12/2026, pendant la recette de l'itération 08.
- [x] **Step 3:** Mettre à jour le README : section RBAC (ligne Notifications / `RequireStaffMember`, renvoi vers `docs/SECURITE.md`) et description du mode Development, qui n'est plus « auth off » mais une identité configurable (D2) ; § « Enable auth in production » à relire. La traduction complète vient à l'itération 08.
- [x] **Step 4:** Note, matrice de traçabilité, statuts (3.x, 5.B.2, 5.B.3).

## Dépendances

- Itération 00 close.
- Itérations 01 et 02 closes (20/11/2026) : isolation par exchange unique (défaut 1.9) disponible ; état d'authentification hérité de REV-02-003 (voir l'analyse).

## Critères d'acceptation

- [x] CT-03-001 à CT-03-005 et CT-03-007 automatisés et verts.
- [x] Chaque cellule de la matrice de `docs/SECURITE.md` est couverte par au moins un test.
- [x] Chaque API a au moins un test de cycle de vie complet de ses endpoints sur PostgreSQL (D8).
- [x] Les 7 projets `IntegrationTests` sont exécutés par le job `integration` de la CI.
- [x] CT-03-006 joué (OK, 01/12/2026).

## Tests et validations

```powershell
foreach ($s in git ls-files '*.slnx' | ? { $_ -notin 'healthy.slnx','Healthy.E2E/Healthy.E2E.slnx' }) { dotnet test $s }
```

## Risques

| Risque | Impact | Mitigation |
| --- | --- | --- |
| Hypothèse 3.1 infirmée (comportement d'ASP.NET différent) | Correctif inutile | **Réalisé** : 3.1 déjà corrigé (REV-02-003) ; le rouge porte désormais sur D2 (CT-03-007) |
| D2 change le comportement local (identité `admin` au lieu d'aucune identité) et celui du Gateway | Surprise au démarrage local, Dashboard | Documenté dans `SECURITE.md` et le README ; vérification du Gateway (Task 4, Step 5) |
| Bascule des 3 fabriques de l'itération 02 sur `ApiFactoryBase` (D7) | Régression des tests de consommateurs | Exécution des tests de l'itération 02 sous WSL après la Task 5 |
| Hosted services (outbox, consommateur) démarrés dans les tests d'API | Tests lents ou instables | `ApiFactoryBase` fournit RabbitMQ ou retire ces services explicitement |
| Matrice des droits contestée par le métier | Retouches | Validation de `docs/SECURITE.md` au point d'arrêt 1 |

## Décision de sortie

Clôture quand :

- la matrice est validée ;
- les tests de droits sont verts ;
- la recette Keycloak est jouée.

L'itération 05 dispose alors de tests d'API qui sécurisent le changement d'injection dans les contrôleurs.

## Exécution proposée

- **Point d'arrêt 1 : tâches 1 à 3** (contrat sécurité, validation de la matrice, test rouge CT-03-007).
- **Point d'arrêt 2 : tâches 4 et 5** (correctif et kit de test).
- **Point d'arrêt 3 : tâches 6 et 7** (tests des 7 API, recette).
