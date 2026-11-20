# Iteration 03 - Autorisation et tests d'API

**Goal:** Les policies d'autorisation fonctionnent dans tous les modes (auth Keycloak active ou mode développement), le démarrage sans IdP est interdit hors Development, et chaque API est couverte par des tests qui démarrent réellement l'application sur PostgreSQL.
**Architecture:** `AddKeycloakJwtAuthentication` enregistre toujours les policies ; en Development sans `Authority`, un schéma d'authentification de développement fournit une identité configurable. Tests via `WebApplicationFactory` avec un schéma de test piloté par en-tête.
**Tech Stack:** ASP.NET Core 10, JWT Bearer, `Microsoft.AspNetCore.Mvc.Testing`, Testcontainers.
**Reference executable:** `Healthy.Shared/src/Healthy.Shared.Infrastructure/Authentication/`, `Authorization/`, contrôleurs des 7 API ; contrats : `README.md` § Authorization (RBAC), `docker/keycloak/realm-healthy.json`, `docs/SECURITE.md` (créé ici).

## Analyse de l'itération précédente

Cette itération ne dépend que de l'itération 00 (fixtures) et peut se dérouler en parallèle des itérations 01-02. Les projets `IntegrationTests` de Billing, MedicalRecords et Notification existent déjà si l'itération 02 est passée ; sinon, ils sont créés ici sur le même modèle.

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
| D1 | Les policies sont **toujours** enregistrées, que l'authentification soit active ou non | Désactiver `[Authorize]` en mode dev | Un seul chemin de code ; plus d'exception « policy not found » |
| D2 | En `Development` sans `Authority` : schéma `DevelopmentAuthenticationHandler` qui authentifie chaque requête avec les rôles de `Authentication:Development:Roles` (défaut : `admin`) | `AllowAnonymous` global | Les règles RBAC restent exerçables localement (il suffit de changer les rôles) |
| D3 | Hors `Development`, une `Authority` vide fait **échouer le démarrage** (`OptionsValidationException`) | Simple avertissement dans les logs | 3.3 : impossible de déployer une API ouverte par erreur |
| D4 | Tests : `TestAuthenticationHandler`, rôles passés dans l'en-tête `X-Test-Roles` ; absence d'en-tête = non authentifié (401) | Vrais jetons Keycloak (Testcontainers Keycloak) | Rapide et déterministe ; un test E2E avec Keycloak réel reste à l'itération 06 |
| D5 | Les tests repository sur EF InMemory sont conservés ; les comportements dépendant du SGBD (recherche, pagination, unicité) sont couverts par les tests d'API sur PostgreSQL | Tout migrer | Coût élevé, bénéfice marginal une fois les API testées |
| D6 | Policy de `NotificationsController` : nouvelle `POL` **`RequireStaffMember`** = admin, doctor, nurse, receptionist, billing_staff (**validé le 19/11/2026**) | `[Authorize]` simple (tout utilisateur authentifié) ; `RequireReceptionistOrAbove` | Les notifications concernent des patients : accès réservé au personnel |

## Livrables

| Livrable | Chemin cible | Résultat attendu |
| --- | --- | --- |
| Contrat sécurité | `docs/SECURITE.md` | Rôles, matrice ressource × rôle, `POL-001`… reliées aux noms de policy du code |
| Authentification partagée | `Authentication/AuthenticationServiceExtensions.cs`, `Authentication/DevelopmentAuthenticationHandler.cs`, `Authorization/Policies.cs` | D1 à D3, D6 |
| Kit de test | `Healthy.Shared/tests/Healthy.Shared.Testing/Web/TestAuthenticationHandler.cs`, `ApiFactoryBase<TProgram, TDbContext>` | Factory générique réutilisée par les 7 services |
| Tests d'API | `Healthy.<S>/tests/Healthy.<S>.IntegrationTests/Api/` (×7) | CRUD sur PostgreSQL + matrice de droits |

## Tâches principales

### Task 1: Initialiser la trace de réalisation de l'itération 03

- [ ] **Step 1:** Note `iteration-03.md` (base, D1-D6) et section dans `docs/realisation/README.md`.

### Task 2: Rédiger le contrat de sécurité et le cahier de recette

**Files:** Create `docs/SECURITE.md`, `docs/realisation/recette/iteration-03.md`

- [ ] **Step 1:** `docs/SECURITE.md`, avec :
  - les rôles du realm ;
  - la matrice (Patients, Staff, Appointments, Items, MedicalRecords, Invoices, Notifications × 6 rôles) ;
  - le catalogue `POL-001 RequireAdmin`… `POL-006 RequireStaffMember` ;
  - les endpoints anonymes (`/health`) ;
  - les modes d'authentification (Keycloak, Development, interdit hors Development).
- [ ] **Step 2:** Faire valider la matrice par l'utilisateur (**point d'arrêt**). D6 est déjà arbitré : `RequireStaffMember`.
- [ ] **Step 3:** Cas de test :

  | CT | Cas | Type |
  | --- | --- | --- |
  | CT-03-001 | Development sans Authority : GET `/api/invoices` → 200 | Auto |
  | CT-03-002 | Sans identité → 401 sur chaque API | Auto |
  | CT-03-003 | Rôle non autorisé → 403 (une ligne par cellule « non » de la matrice) | Auto |
  | CT-03-004 | Rôle autorisé → 200 | Auto |
  | CT-03-005 | Production sans Authority → échec du démarrage | Auto |
  | CT-03-006 | Keycloak réel : utilisateur `receptionist` via Dashboard → Patients OK, MedicalRecords refusé | Manuel |

### Task 3: Test rouge du défaut 3.1

**Files:** Create `Healthy.Billing/tests/Healthy.Billing.IntegrationTests/Api/AuthorizationModeTests.cs` (ou dans le projet existant)

- [ ] **Step 1:** `Given_DevelopmentWithoutAuthority_When_GetInvoices_Then_200` avec la configuration par défaut (pas de `TestAuthenticationHandler`).
- [ ] **Step 2: Vérifier** que le test échoue avec `InvalidOperationException: The AuthorizationPolicy named 'RequireBillingStaff' was not found` (ou un 500). **Si le test passe, l'hypothèse 3.1 est infirmée** : le consigner et réduire la Task 4 aux points 3.2 et 3.3.

### Task 4: Corriger l'authentification partagée (3.1 à 3.3)

**Files:** Modify `AuthenticationServiceExtensions.cs`, `Authorization/Policies.cs` ; Create `DevelopmentAuthenticationHandler.cs`, `AuthenticationOptionsValidator.cs` ; Modify `Healthy.Shared/src/Healthy.Shared.Web/ApiDefaults/ApiDefaultsExtensions.cs` (passe `IHostEnvironment`) ; Modify `NotificationsController.cs`

- [ ] **Step 1:** Extraire l'enregistrement des policies dans une méthode commune `AddHealthyAuthorizationPolicies()`, appelée dans les deux branches.
- [ ] **Step 2:** Branche sans `Authority` :
  - si `IsDevelopment()`, schéma par défaut `Development` (D2) ;
  - sinon, exception explicite au démarrage (D3).
- [ ] **Step 3:** Policy `RequireStaffMember` (D6) appliquée à `NotificationsController`. Mettre à jour la policy miroir côté Dashboard (`Healthy.Dashboard/src/app/core/auth/policies.ts`) si elle y est référencée.
- [ ] **Step 4:** Tests unitaires dans `Healthy.Shared.Infrastructure.Tests/Authentication/`, un par branche.
- [ ] **Step 5: Vérifier** : `dotnet test Healthy.Shared/Healthy.Shared.slnx` puis le test de la Task 3 → vert.

### Task 5: Kit de test d'API partagé

**Files:** Create `Healthy.Shared/tests/Healthy.Shared.Testing/Web/TestAuthenticationHandler.cs`, `Web/ApiFactoryBase.cs`, `Web/HttpClientExtensions.cs` (`WithRoles(params string[])`)

- [ ] **Step 1:** `ApiFactoryBase<TProgram, TDbContext>`, qui :
  - injecte les chaînes de connexion des fixtures ;
  - applique `Database.MigrateAsync()` ;
  - remplace le schéma par `TestAuthenticationHandler` ;
  - désactive le rate limiting (`RateLimiting:Disabled = true`) ;
  - désactive les hosted services de messagerie si `ConnectionStrings:RabbitMQ` est absent.

> **Renvoi (défaut 1.9, décision utilisateur du 19/11/2026)** : le défaut 1.9 (exchange `healthy.exchange` codé en dur dans les gestionnaires producteurs) est corrigé en **itération 01** (Task 6, Step 2, décision D8), qui modifie déjà ces gestionnaires pour le défaut 1.8. Cette itération n'a rien à corriger : si l'itération 01 est passée, `ApiFactoryBase` injecte l'exchange unique de `MessagingTestNames` (`RabbitMQ:ExchangeName`) et les tests de services qui traversent un gestionnaire producteur sont isolés. Sinon (03 jouée en parallèle avant 01), ces tests publient sur `healthy.exchange` et ne sont pas isolés ; le consigner dans la note.

### Task 6: Tests d'API des 7 services

**Files:** Create `Healthy.<S>/tests/Healthy.<S>.IntegrationTests/` pour Patient, Staff, Inventory, Appointment (s'ils n'existent pas) ; Create `Api/<Ressource>ApiTests.cs` et `Api/<Ressource>AuthorizationTests.cs` dans les 7 ; Modify les `.slnx`

- [ ] **Step 1:** CRUD bout en bout par ressource :
  - création → 201 + `Location` ;
  - lecture → 200 ;
  - liste paginée (`page`, `pageSize` 1-100, recherche) ;
  - mise à jour → 200/204 ;
  - suppression → 204 ;
  - lecture → 404 en `application/problem+json`.
- [ ] **Step 2:** Droits : `[Theory]` alimentée par la matrice de `docs/SECURITE.md` (rôle → statut attendu) pour GET liste et POST.
- [ ] **Step 3:** Un service par sous-étape, dans l'ordre Billing, Patient, Staff, Inventory, MedicalRecords, Appointment, Notification. Exécuter les tests du service à chaque fois.
- [ ] **Step 4:** Retirer `Microsoft.AspNetCore.Mvc.Testing` des projets `*.Api.Tests` où il n'est pas utilisé (référence morte relevée à l'analyse).

### Task 7: Jouer la recette et clôturer

- [ ] **Step 1:** Toutes les solutions au vert (unitaires et intégration).
- [ ] **Step 2:** CT-03-006 avec Keycloak (`docker compose up -d`, `Authentication:Authority=http://localhost:8080/realms/healthy`, `RequireHttpsMetadata=false`).
- [ ] **Step 3:** Mettre à jour la section RBAC du README : renvoi vers `docs/SECURITE.md` et description du mode Development. La traduction complète vient à l'itération 08.
- [ ] **Step 4:** Note, matrice de traçabilité, statuts (3.x, 5.B.2, 5.B.3).

## Dépendances

- Itération 00 close.
- Bénéficie de l'itération 01 pour l'isolation par exchange unique (défaut 1.9) ; non bloquant.

## Critères d'acceptation

- [ ] CT-03-001 à CT-03-005 automatisés et verts.
- [ ] Chaque cellule de la matrice de `docs/SECURITE.md` est couverte par au moins un test.
- [ ] Chaque API a au moins un test CRUD complet sur PostgreSQL.
- [ ] CT-03-006 joué.

## Tests et validations

```powershell
foreach ($s in git ls-files '*.slnx' | ? { $_ -notin 'healthy.slnx','Healthy.E2E/Healthy.E2E.slnx' }) { dotnet test $s }
```

## Risques

| Risque | Impact | Mitigation |
| --- | --- | --- |
| Hypothèse 3.1 infirmée (comportement d'ASP.NET différent) | Correctif inutile | Test rouge d'abord (Task 3) ; périmètre réduit si besoin |
| Hosted services (outbox, consommateur) démarrés dans les tests d'API | Tests lents ou instables | `ApiFactoryBase` fournit RabbitMQ ou retire ces services explicitement |
| Matrice des droits contestée par le métier | Retouches | Validation de `docs/SECURITE.md` au point d'arrêt 1 |

## Décision de sortie

Clôture quand :

- la matrice est validée ;
- les tests de droits sont verts ;
- la recette Keycloak est jouée.

L'itération 05 dispose alors de tests d'API qui sécurisent le changement d'injection dans les contrôleurs.

## Exécution proposée

- **Point d'arrêt 1 : tâches 1 à 3** (contrat sécurité et arbitrage D6, test rouge).
- **Point d'arrêt 2 : tâches 4 et 5** (correctif et kit de test).
- **Point d'arrêt 3 : tâches 6 et 7** (tests des 7 API, recette).
