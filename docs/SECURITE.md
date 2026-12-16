# Sécurité : rôles, matrice des droits et politiques d'autorisation

Contrat de sécurité de la plateforme Seneya (nom de code `Healthy`). Il décrit les politiques du code, dont `RequireStaffMember` (`POL-006`), **introduite par l'itération 03** (décision D6, validée le 19/11/2026) pour `NotificationsController`. Plan : [planning/iteration-03-autorisation-et-tests-api.md](../planning/iteration-03-autorisation-et-tests-api.md).

> **Plateforme multi-établissements** : les rôles, politiques (POL-100 et suivantes) et règles ABAC cibles sont dans [`docs/cadrage/HEALTHY-Securite.md`](cadrage/HEALTHY-Securite.md). Ce document reste valable pour les endpoints actuels (POL-001 à POL-006) jusqu'à leur migration. **Itération 11** : les politiques POL-100 à POL-193 sont réalisées (§ 2), avec `IAccessGuard` et `ICurrentUser` ; les deux realms remplacent le realm unique `healthy` (§ 1 et § 5).

Sources de vérité : [README.md](../README.md) (§ Authorization), realms Keycloak [`patients`](../docker/keycloak/realm-patients.json) et [`professionals`](../docker/keycloak/realm-professionals.json), `Healthy.Shared.Infrastructure.Authorization` (`Roles`, `Policies`) et `Healthy.Shared.Infrastructure.Authentication.AuthenticationServiceExtensions`. Si le code diverge de ce document, corriger d'abord le contrat.

> **Statut : matrice validée le 20/11/2026** par l'utilisateur, telle quelle (point d'arrêt 1 de l'itération 03).

## 1. Rôles

Les cinq rôles hérités sont des **rôles de realm** Keycloak ; depuis l'itération 11 (D1) ils appartiennent **temporairement au realm `professionals`** (`docker/keycloak/realm-professionals.json`), à côté des rôles cibles (`professional`, `platform_admin`, `verifier`, `support`, `moderator`, rôle technique `mfa_required`), jusqu'à la migration des routes héritées vers les politiques POL-1xx. Le realm `patients` ne porte que le rôle `patient`. Le realm unique `healthy` et son rôle `user` sont **supprimés** : un compte sans rôle métier est un compte sans droit (403 partout), ce que `recette-user` (aucun rôle métier) illustre. Les rôles hérités figurent à l'identique dans `realm-professionals.json` et dans `Roles.cs`.

| Rôle (valeur du jeton) | Constante `Roles` | Description du realm | Usage |
| --- | --- | --- | --- |
| `admin` | `Roles.Admin` | Administrator | Accès à toutes les ressources |
| `doctor` | `Roles.Doctor` | Doctor | Personnel soignant |
| `nurse` | `Roles.Nurse` | Nurse | Personnel soignant |
| `receptionist` | `Roles.Receptionist` | Receptionist | Accueil : patients, personnel, rendez-vous, stock |
| `billing_staff` | `Roles.BillingStaff` | Billing staff | Facturation |
| `user` | `Roles.User` | _(supprimé du realm, itération 11)_ | Constante conservée dans `Roles.cs` ; plus attribuée : un utilisateur sans rôle métier **n'ouvre aucune ressource** (403 partout) |

Les realms **de développement** (`docker/keycloak/realm-professionals.json` et `realm-patients.json`) définissent des utilisateurs aux mots de passe de développement documentés comme tels : dans `professionals`, `e2e-admin` (`e2e-dev-password`, rôle `admin`, développement local et E2E), `recette-user` (`recette-dev-password`, aucun rôle métier, cas « accès refusé »), `pro-multi` (`pro-dev-password`, rôle `doctor`, membre de deux établissements), `pro-estab-admin` (un établissement, rôle `mfa_required`, TOTP exigé), `platform-admin`, `platform-verifier` et `platform-support` ; dans `patients`, le patient de démonstration `+2250700000000`. Tous les clients sont **publics avec PKCE (S256)** en code d'autorisation seulement (`healthy-patient-web`, `healthy-patient-mobile`, `healthy-pro-web`, `healthy-pro-mobile`, `healthy-backoffice`) ; seul `healthy-e2e` (realm `professionals`, présent uniquement dans le realm de développement) autorise le *password grant*. Chaque client porte un mapper d'audience `healthy-api` (`oidc-audience-mapper`, claim `aud` du jeton d'accès). Les claims propres aux realms sont `patient_id` (realm `patients`) et `establishments`, `professional_id`, `platform_roles` (realm `professionals`) ; les attributs qui les portent sont **en lecture seule pour l'utilisateur** (profil utilisateur déclaratif, prouvé par `RealmClaimsIT`). Ces realms ne doivent **jamais être importés** dans un environnement autre que le développement : un environnement réel crée ses utilisateurs sans mot de passe connu et désactive le *password grant*. **`healthy-e2e` contourne le TOTP obligatoire** : le flux « direct grant » par défaut ne demande un OTP qu'à un utilisateur qui en a déjà configuré un, donc `platform-admin` et `platform-verifier` obtiennent un jeton avec leur seul mot de passe ; ce client ne doit exister dans aucun realm hors développement (REV-11-009). Le realm `professionals` active la protection contre la force brute (verrouillage temporaire après 5 échecs, sans verrouillage définitif) et ne délivre **aucun jeton hors ligne** : `offline_access` est retiré de ses rôles par défaut et de ses clients (session de 12 h, REV-11-004), contrairement à `patients` (90 jours glissants voulus, NFR-014) ; `healthy-pro-mobile` en décidera explicitement à l'itération 15. Les seuls rôles composites sont `platform_admin` et `verifier`, qui incluent `mfa_required` (D6) : les autres rôles non portés par un utilisateur de développement sont attribués à la main (Keycloak, Realm, Users, Role mapping). Les rôles sont lus dans `realm_access.roles` ou `resource_access.<audience>.roles` et convertis en claims `Role` par `KeycloakRoleClaimsTransformation`. La comparaison d'un rôle par `RequireRole` est sensible à la casse : les valeurs ci-dessus sont en minuscules.

## 2. Catalogue des politiques

> **POL-100 à POL-193 réalisées à l'itération 11** : une constante par politique du catalogue cible dans `Policies` (valeur = identifiant, par exemple `Policies.PatientSelf = "POL-120"`), évaluée par `EstablishmentRoleRequirement` (rôle détenu **dans l'établissement actif**, lu dans le claim `establishments`) et `AnyOfRequirement` (POL-150, 151, 152, 161) ; POL-100 accepte l'anonyme, POL-101 est déclarée (signature des webhooks : itération 17). `IAccessGuard` (`IsSelf`, `IsSelfProfessional`, `IsSelfOrGuardian`, `IsActiveEstablishment`) porte l'ABAC dans les handlers (échec = `404`) ; les délégations viennent du port `IGuardianshipReader`, sans délégation connue jusqu'à l'itération 13. La couverture du contrat vérifie qu'une route exposée porte la politique de son `x-policy` ; les routes héritées présentes au contrat sont listées dans `Contract/legacy-policies.txt` (liste figée décroissante). Le tableau ci-dessous reste celui des politiques **héritées**, inchangées.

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

`AddKeycloakJwtAuthentication` (appelé par les 9 API et la Gateway) choisit le mode d'après les émetteurs `Authentication:Realms:*:Authority` et l'environnement :

| Mode | Condition | Comportement |
| --- | --- | --- |
| Keycloak (JWT Bearer, deux émetteurs) | `Authentication:Realms:Patients:Authority` et/ou `Authentication:Realms:Professionals:Authority` renseignées (tout environnement) | Un schéma JWT par émetteur, choisi d'après le chemin `/realms/<nom>` du claim `iss` (l'hôte et le port ne sont pas comparés : en pile Docker, l'`Authority` est l'URL interne alors que les jetons portent l'émetteur public) ; la validation reste stricte dans le schéma choisi. Jeton validé (émetteur, durée, audience) ; `Authentication:Audience` est **obligatoire** dès qu'un émetteur est renseigné, sinon le démarrage échoue (`InvalidOperationException`, AN-07-09) ; chaque `appsettings.json` d'API et de la Gateway déclare `healthy-api` ; rôles tirés du jeton (`patient_id`, `professional_id` et `platform_roles` en plus, **seuls `platform_admin`, `verifier`, `support`, `moderator` étant retenus** de `platform_roles`) ; politiques `POL-001` à `POL-006`, `POL-100` à `POL-193` et politique de repli actives. `Authentication:RequireHttpsMetadata=false` pour un Keycloak local en HTTP |
| Development, identité configurable | aucun émetteur **et** environnement `Development` | Livré (D2, itération 03, Task 4) : schéma `Development` qui authentifie chaque requête avec les rôles de `Authentication:Development:Roles` (défaut : `admin`) ; format de la clé : chaîne de rôles **séparés par des virgules**, espaces ignorés (`doctor, nurse`), `admin` si la clé est absente ou vide ; variable d'environnement équivalente `Authentication__Development__Roles` ; **mêmes politiques réelles que Keycloak** (D1), donc les règles RBAC restent exerçables localement en changeant les rôles. S'applique aussi à la Gateway. A remplacé (Task 4) les politiques permissives (`RequireAssertion(_ => true)`) héritées de REV-02-003. Toute requête y est authentifiée : la colonne « Anonyme » de la matrice ne s'applique pas |
| Interdit hors Development | aucun émetteur **et** environnement différent de `Development` | Le démarrage échoue (`InvalidOperationException`, D3, livré par REV-02-003) : impossible de déployer une API ouverte par erreur |

**Établissement actif et identité de développement (itération 09).** Le claim `establishments` (JSON `[{"id":"<uuid>","roles":[…]}]`, émis par Keycloak à l'itération 11) liste les établissements du compte ; l'en-tête `X-Establishment-Id` doit en désigner un. La Gateway (`EstablishmentHeaderMiddleware`) applique : en-tête absent → transmis tel quel ; requête anonyme → en-tête supprimé ; valeur non UUID → `400 establishment.invalid_id` ; établissement absent du claim → `403 establishment.not_member`. Les services revérifient (`EstablishmentContextMiddleware`, défense en profondeur). En mode Development, `Authentication:Development:Establishments` ajoute ce claim à l'identité de développement : au format JSON du claim (`[{"id":"<uuid>","roles":["secretary"]}]`) ou à l'ancien format (UUID séparés par des virgules, rôles d'établissement vides), variable `Authentication__Development__Establishments` ; `Authentication:Development:PatientId` et `ProfessionalId` posent `patient_id` et `professional_id` (itération 11, D16) ; une valeur invalide fait échouer le démarrage. Les erreurs de ces contrôles, comme les 401 et 403 d'authentification et d'autorisation, sont des `application/problem+json` à code stable (`auth.unauthenticated`, `auth.forbidden`, `establishment.*`).

Dans les tests d'API, un schéma de test (`TestAuthenticationHandler`, rôles dans l'en-tête `X-Test-Roles`, absence d'en-tête = 401) remplace le schéma par défaut (D4, itération 03, Task 5).

## 6. Vérification des professionnels, justificatifs et audit (itération 12)

- **Politiques** : POL-110 et POL-111 (établissement actif), POL-140 et POL-141 (`self` et `own-agenda`), POL-190 (`verifier`, `platform_admin`), POL-191 (lecture des justificatifs par le propriétaire, `verifier` ou `platform_admin`), POL-192 (`platform_admin`), POL-193 (`support`, `platform_admin`) ; chaque route porte la politique de son `x-policy`. Une ressource hors portée répond `404`.
- **Justificatifs** : PDF, JPEG ou PNG de 10 Mo au plus, type vérifié par la **signature** du contenu ; clé d'objet aléatoire ; seau privé chiffré côté serveur ; lecture **uniquement** par lien signé de 5 minutes vers le stockage (jamais servi par l'application). Analyse antivirus : non faite (décision à l'itération 19).
- **Journal d'audit** (D14, ADM-020) : `admin_audit_log` (Compliance), ajout seul (le rôle applicatif n'a pas `UPDATE`, `DELETE`, `TRUNCATE`) ; y figurent vérifications, refus, suspensions, levées, modifications de référentiels, consultations par le support et lectures de justificatifs par un rôle de plateforme. Consultation : requête SQL de [RUNBOOKS](RUNBOOKS.md).
- **Isolation** : RLS forcée sur les tables d'établissement de Directory et de Staff ; rôle système de Directory limité à deux vues en lecture seule, identifiants seulement ; `MembershipLinks` (Staff) lue hors RLS par trois lecteurs déclarés (test d'architecture).
- **Données personnelles** : l'e-mail d'un professionnel n'apparaît que dans `staff.professional-registered` et `staff.member-invited` (classés `personal`, consommés par Notification seule, règle 6.3) ; jamais dans un journal (adresse masquée), jamais le lien d'invitation dans un journal.
- **Synchronisation d'identité** : client confidentiel `healthy-staff-admin` (secret hors dépôt hors développement) ; son rôle `manage-users` est large (permissions fines à l'itération 19). Le `Simulator` du stockage et de l'administration Keycloak est refusé en `Production`.
- **MFA** : l'attribut `mfa_required` suit la présence d'un rôle `establishment_admin` actif.

## 7. Comptes patients, consentements, SMS et recette (itération 13)

- **Politiques** : POL-120 (routes `self` du patient, `patientId` du jeton), POL-193 (support : `support` ou `platform_admin`), POL-100 (textes de consentement, anonyme) ; l'ABAC est dans les handlers (`IAccessGuard`), `404` pour une ressource hors portée (un proche dont on n'est pas responsable, un numéro inconnu : réponse identique).
- **Isolation** : tables transverses au patient sous RLS par `app.patient_id` (`Coverages`, `Dependencies`, `DeletionRequests`, `consents`, et `Patients`, RLS forcée) ; tests croisés entre deux patients. L'accès système aux lignes de `Patients` (routes héritées du personnel, synchronisation, tâche de suppression) passe par le paramètre de session `app.patient_system`, posé seulement dans un bloc nommé `IPatientSystemAccess.Begin(<motif>)` (liste fermée, tests d'architecture), jamais actif par défaut ; le support lit la vue `support_patient_accounts` (téléphone masqué sauf les deux derniers chiffres).
- **Consentements** (Compliance) : un consentement est accordé pour une version précise ; pour un proche, seul un représentant légal accorde ou retire (`compliance.consent_requires_legal_representative`) ; projection `guardianships` alimentée par les événements `patient.dependent-*`.
- **Synchronisation d'identité** : client confidentiel `healthy-patient-admin` du realm `patients` (`HEALTHY_KC_PATIENT_ADMIN_SECRET`, jamais journalisé), rôle d'administration large (permissions fines à l'itération 19) ; le simulateur d'administration est refusé en Production.
- **Données personnelles** : le téléphone ne figure que dans `patient.registered` et `patient.phone-changed` (classés `personal`, consommés par Notification seule et par Patient pour la synchronisation, règle 6.3) ; `patient.deletion-*` et `patient.account-deleted` ne portent que des identifiants. `sms_log` ne conserve ni le texte ni le numéro en clair (numéro masqué) ; aucun texte de SMS dans un journal.
- **Suppression** : +30 jours, sessions révoquées, annulation par reconnexion, anonymisation puis suppression du compte Keycloak ; consentements, factures et paiements conservés (RG-007).
- **Plafonds d'OTP** (REV-11-011) : limite d'envois par adresse IP (`X-Forwarded-For` lu seulement si le pair est un proxy de confiance, `trusted-proxies`) et plafond global horaire, avec le message de RG-002 ; obligatoires avant tout adaptateur SMS réel.
- **Recette k3s** : environnement ASP.NET `Staging`, jamais `Production` (Mailpit, simulateurs de stockage et d'administration y seraient refusés) ; realms de recette sans utilisateurs de développement ni client `healthy-e2e` ; secrets Kubernetes créés par script depuis un fichier local non versionné ; images par digest ; pods non root (`seccompProfile: RuntimeDefault`, capacités retirées) et NetworkPolicies de refus par défaut ; TLS par une autorité de recette auto-signée ; aucun SMS réel.
