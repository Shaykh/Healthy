# Sécurité : rôles, matrice des droits et politiques d'autorisation

Contrat de sécurité de la plateforme Seneya (nom de code `Healthy`). Il décrit les politiques du code, dont `RequireStaffMember` (`POL-006`), **introduite par l'itération 03** (décision D6, validée le 19/11/2026) pour `NotificationsController`. Plan : [planning/iteration-03-autorisation-et-tests-api.md](../planning/iteration-03-autorisation-et-tests-api.md).

> **Plateforme multi-établissements** : les rôles, politiques (POL-100 et suivantes) et règles ABAC cibles sont dans [`docs/cadrage/HEALTHY-Securite.md`](cadrage/HEALTHY-Securite.md). Ce document reste valable pour les endpoints actuels (POL-001 à POL-006) jusqu'à leur migration.

Sources de vérité : [README.md](../README.md) (§ Authorization), [realm Keycloak](../docker/keycloak/realm-healthy.json), `Healthy.Shared.Infrastructure.Authorization` (`Roles`, `Policies`) et `Healthy.Shared.Infrastructure.Authentication.AuthenticationServiceExtensions`. Si le code diverge de ce document, corriger d'abord le contrat.

> **Statut : matrice validée le 20/11/2026** par l'utilisateur, telle quelle (point d'arrêt 1 de l'itération 03).

## 1. Rôles

Les six rôles sont des **rôles de realm** Keycloak. Ils figurent à l'identique dans `docker/keycloak/realm-healthy.json` et dans `Roles.cs` (aucun écart constaté).

| Rôle (valeur du jeton) | Constante `Roles` | Description du realm | Usage |
| --- | --- | --- | --- |
| `admin` | `Roles.Admin` | Administrator | Accès à toutes les ressources |
| `doctor` | `Roles.Doctor` | Doctor | Personnel soignant |
| `nurse` | `Roles.Nurse` | Nurse | Personnel soignant |
| `receptionist` | `Roles.Receptionist` | Receptionist | Accueil : patients, personnel, rendez-vous, stock |
| `billing_staff` | `Roles.BillingStaff` | Billing staff | Facturation |
| `user` | `Roles.User` | Application user | Utilisateur authentifié **sans droit** : **n'ouvre aucune ressource** (403 partout) |

Le realm **de développement** (`docker/keycloak/realm-healthy.json`) définit deux utilisateurs : `e2e-admin` (mot de passe de développement `e2e-dev-password`, rôle `admin`), destiné au développement local et aux tests E2E (AN-08), et `recette-user` (mot de passe de développement `recette-dev-password`, rôle `user` seul, sans rôle métier), destiné à la recette du Dashboard (cas « accès refusé », itération 07). Le client public `healthy-api` autorise le *password grant* (`directAccessGrantsEnabled`) et porte un mapper d'audience `healthy-api` (`oidc-audience-mapper`, claim `aud` du jeton d'accès). Ce realm ne doit **jamais être importé** dans un environnement autre que le développement : un environnement réel crée ses utilisateurs sans mot de passe connu et désactive le *password grant*. Le realm ne définit aucun rôle composite : les autres rôles sont attribués à la main (Keycloak, Realm, Users, Role mapping). Les rôles sont lus dans `realm_access.roles` ou `resource_access.<audience>.roles` et convertis en claims `Role` par `KeycloakRoleClaimsTransformation`. La comparaison d'un rôle par `RequireRole` est sensible à la casse : les valeurs ci-dessus sont en minuscules.

## 2. Catalogue des politiques

Chaque politique est une constante de `Healthy.Shared.Infrastructure.Authorization.Policies` ; elle est satisfaite si l'utilisateur possède **au moins un** des rôles listés (sémantique de `RequireRole`).

| ID | Politique (constante `Policies`) | Rôles acceptés | Appliquée à | État |
| --- | --- | --- | --- | --- |
| POL-001 | `RequireAdmin` | `admin` | Aucun contrôleur (disponible) | Existante |
| POL-002 | `RequireDoctorOrNurse` | `doctor`, `nurse` | Aucun contrôleur (disponible) | Existante |
| POL-003 | `RequireBillingStaff` | `admin`, `billing_staff` | `InvoicesController` | Existante |
| POL-004 | `RequireReceptionistOrAbove` | `admin`, `doctor`, `nurse`, `receptionist` | `PatientsController`, `StaffController`, `AppointmentsController`, `ItemsController` | Existante |
| POL-005 | `RequireMedicalRecords` | `admin`, `doctor`, `nurse` | `MedicalRecordsController` | Existante |
| POL-006 | `RequireStaffMember` | `admin`, `doctor`, `nurse`, `receptionist`, `billing_staff` | `NotificationsController` | Introduite par l'itération 03 (D6), appliquée à `NotificationsController` (Task 4) ; auparavant `[Authorize]` nu (tout utilisateur authentifié, y compris `user`) |

Remarques :

- `POL-004` s'appelle « ReceptionistOrAbove » mais **exclut** `billing_staff`.
- `POL-001` et `POL-002` ne sont utilisées par aucun contrôleur ; elles sont conservées (miroir dans `Healthy.Web/projects/backoffice/src/app/core/auth/policies.ts`). `POL-002` n'inclut pas `admin`.
- **Politique de repli** (`FallbackPolicy` = `RequireAuthenticatedUser`) : tout endpoint sans metadata d'autorisation exige un utilisateur authentifié. Seuls `/health` des API (et celui de la Gateway, depuis la Task 4, Step 5) y échappent (§ 4) ; Swagger des API, servi par un middleware placé avant l'authentification, n'est pas concerné non plus (§ 4).
- Le Dashboard reflète ces politiques dans `policies.ts` ; `POL-006` y est reflétée depuis la Task 4 de l'itération 03.

## 3. Matrice ressource × rôle

Légende : **200** = accès accordé (code de succès de l'endpoint) ; **403** = authentifié mais rôle refusé ; **401** = non authentifié (anonyme). Tous les endpoints d'une ressource partagent la politique de leur contrôleur : la matrice vaut pour chacune des routes listées. Chaque route existe aussi sous `/api/v{version}/…` (par exemple `/api/v1/patients`).

| Ressource (route de base) | Politique | admin | doctor | nurse | receptionist | billing_staff | user | Anonyme |
| --- | --- | --- | --- | --- | --- | --- | --- | --- |
| Patients (`/api/patients`) | POL-004 | 200 | 200 | 200 | 200 | 403 | 403 | 401 |
| Staff (`/api/staff`) | POL-004 | 200 | 200 | 200 | 200 | 403 | 403 | 401 |
| Appointments (`/api/appointments`) | POL-004 | 200 | 200 | 200 | 200 | 403 | 403 | 401 |
| Items (`/api/items`) | POL-004 | 200 | 200 | 200 | 200 | 403 | 403 | 401 |
| MedicalRecords (`/api/medicalrecords`) | POL-005 | 200 | 200 | 200 | 403 | 403 | 403 | 401 |
| Invoices (`/api/invoices`) | POL-003 | 200 | 403 | 403 | 403 | 200 | 403 | 401 |
| Notifications (`/api/notifications`) | POL-006 (**introduite par l'itération 03**) | 200 | 200 | 200 | 200 | 200 | 403 | 401 |

Le rôle `user` **n'ouvre aucune ressource** : 403 sur les 7 ressources, y compris Notifications (qui devient refusée à `user` avec `POL-006`).

### Endpoints par ressource

| Ressource | Endpoints (verbe et route relative à la base) |
| --- | --- |
| Patients | `GET /{id}` ; `GET /` (liste paginée) ; `POST /` ; `PUT /{id}` ; `PATCH /{id}/last-activity` ; `DELETE /{id}` |
| Staff | `GET /{id}` ; `GET /` ; `POST /` ; `PUT /{id}` ; `DELETE /{id}` |
| Appointments | `GET /{id}` ; `GET /patient/{patientId}` ; `GET /staff/{staffId}` ; `GET /date-range` ; `POST /` ; `POST /{id}/confirm` ; `POST /{id}/cancel` ; `PUT /{id}/reschedule` ; `PUT /{id}/notes` ; `POST /{id}/complete` ; `POST /{id}/no-show` (pas de liste, pas de suppression) |
| Items | `GET /{id}` ; `GET /` ; `POST /` ; `PUT /{id}` ; `PATCH /{id}/quantity` ; `DELETE /{id}` |
| MedicalRecords | `GET /{id}` ; `GET /patient/{patientId}` ; `POST /` ; `PUT /{id}` ; `DELETE /{id}` (pas de liste) |
| Invoices | `GET /{id}` ; `GET /` ; `POST /` ; `PUT /{id}` ; `DELETE /{id}` |
| Notifications | `GET /{id}` ; `GET /` ; `PATCH /{id}/read` (pas de création ni de suppression par l'API) |

La colonne « Anonyme » (401) ne s'applique **pas** au mode Development (§ 5) : dans ce mode, toute requête est authentifiée avec les rôles de `Authentication:Development:Roles`. Elle vaut pour Keycloak et pour le schéma de test.

Hors périmètre de cette matrice : l'autorisation par rôle à la Gateway (elle authentifie par la politique de repli mais n'applique pas le RBAC, vérifié par les API) et l'ABAC (portée par patient).

## 4. Endpoints anonymes

| Endpoint | Service | Remarque |
| --- | --- | --- |
| `GET /health` | Les 7 API (`MapHealthChecks("/health")` avec `AllowAnonymousAttribute`, `ApiDefaultsExtensions`) | Sondes et agrégation de la Gateway |
| `GET /health` | Gateway | `MapHealthChecks` avec `AllowAnonymous` (Task 4, Step 5, 20/11/2026), vérifié par `GatewayAuthenticationTests` |
| Swagger UI et document OpenAPI | Les API (Development uniquement) | Anonymes : `UseSwagger` et `UseSwaggerUI` sont placés avant `UseAuthentication` et `UseAuthorization` |
| Swagger UI | Gateway (Development uniquement) | Soumis à la politique de repli, sans RBAC |
| `GET /swagger/docs/{clusterId}.json` | Gateway (tous environnements) | Soumis à la politique de repli : 401 si anonyme avec Keycloak, sans RBAC |

En mode Development sans `Authority` (§ 5), toute requête est authentifiée par le schéma `Development` : aucun de ces endpoints ne renvoie 401.

Tout autre endpoint exige un utilisateur authentifié (politique de repli), y compris les routes relayées par la Gateway (`MapReverseProxy()`) : la Gateway authentifie et refuse un anonyme (401) avant tout relais, sans évaluer le RBAC.

**Écart levé à la Task 4, Step 5 (décision de l'utilisateur du 20/11/2026)** : sur la Gateway, `MapHealthChecks("/health", …)` ne porte **pas** `AllowAnonymous`, contrairement aux API. Avec Keycloak activé, la politique de repli s'appliquait donc à `/health` de la Gateway, alors que le README annonce `/health` anonyme. Le `/health` de la Gateway a été **rendu anonyme à la Task 4, Step 5** (`AllowAnonymous`), avec un test (`GatewayAuthenticationTests`).

## 5. Modes d'authentification

`AddKeycloakJwtAuthentication` (appelé par les 7 API et la Gateway) choisit le mode d'après `Authentication:Authority` et l'environnement :

| Mode | Condition | Comportement |
| --- | --- | --- |
| Keycloak (JWT Bearer) | `Authentication:Authority` renseignée (tout environnement) | Jeton validé (émetteur, durée, audience) ; `Authentication:Audience` est **obligatoire** dès que l'`Authority` est renseignée, sinon le démarrage échoue (`InvalidOperationException`, AN-07-09) ; chaque `appsettings.json` d'API et de la Gateway déclare `healthy-api` ; rôles tirés du jeton ; politiques `POL-001` à `POL-006` et politique de repli actives. `Authentication:RequireHttpsMetadata=false` pour un Keycloak local en HTTP |
| Development, identité configurable | `Authority` vide **et** environnement `Development` | Livré (D2, itération 03, Task 4) : schéma `Development` qui authentifie chaque requête avec les rôles de `Authentication:Development:Roles` (défaut : `admin`) ; format de la clé : chaîne de rôles **séparés par des virgules**, espaces ignorés (`doctor, nurse`), `admin` si la clé est absente ou vide ; variable d'environnement équivalente `Authentication__Development__Roles` ; **mêmes politiques réelles que Keycloak** (D1), donc les règles RBAC restent exerçables localement en changeant les rôles. S'applique aussi à la Gateway. A remplacé (Task 4) les politiques permissives (`RequireAssertion(_ => true)`) héritées de REV-02-003. Toute requête y est authentifiée : la colonne « Anonyme » de la matrice ne s'applique pas |
| Interdit hors Development | `Authority` vide **et** environnement différent de `Development` | Le démarrage échoue (`InvalidOperationException`, D3, livré par REV-02-003) : impossible de déployer une API ouverte par erreur |

**Établissement actif et identité de développement (itération 09).** Le claim `establishments` (JSON `[{"id":"<uuid>","roles":[…]}]`, émis par Keycloak à l'itération 11) liste les établissements du compte ; l'en-tête `X-Establishment-Id` doit en désigner un. La Gateway (`EstablishmentHeaderMiddleware`) applique : en-tête absent → transmis tel quel ; requête anonyme → en-tête supprimé ; valeur non UUID → `400 establishment.invalid_id` ; établissement absent du claim → `403 establishment.not_member`. Les services revérifient (`EstablishmentContextMiddleware`, défense en profondeur). En mode Development, `Authentication:Development:Establishments` (UUID séparés par des virgules, variable `Authentication__Development__Establishments`) ajoute ce claim à l'identité de développement, rôles d'établissement vides (itération 11) ; un UUID invalide fait échouer le démarrage. Les erreurs de ces contrôles, comme les 401 et 403 d'authentification et d'autorisation, sont des `application/problem+json` à code stable (`auth.unauthenticated`, `auth.forbidden`, `establishment.*`).

Dans les tests d'API, un schéma de test (`TestAuthenticationHandler`, rôles dans l'en-tête `X-Test-Roles`, absence d'en-tête = 401) remplace le schéma par défaut (D4, itération 03, Task 5).
