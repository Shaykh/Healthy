# SENEYA – Sécurité : rôles, matrice des droits et politiques

- **Statut** : phase 2 du cadrage, validé le 02/12/2026.
- **Portée** : la plateforme multi-établissements. Il **étend** [`docs/SECURITE.md`](../SECURITE.md), qui reste valable pour les endpoints actuels (POL-001 à POL-006) jusqu'à leur migration ; les nouvelles politiques sont numérotées à partir de **POL-100**.
- **Références** : [DAT](HEALTHY-Architecture-Technique.md) § 3, 4 et 12, [guide de conception](HEALTHY-Guide-Conception-Technique.md) § A.4 et A.7, [`openapi.yaml`](../api-reference/openapi.yaml) (extensions `x-policy`, `x-abac`).

> ⚠️ Les politiques des domaines de phase 2 (dossier médical, téléconsultation, ordonnances, accès d'urgence) sont esquissées et seront détaillées avec leurs spécifications.

## 1. Principes

1. **Moindre privilège** : un rôle n'ouvre que ce dont la fonction a besoin ; l'exploitant n'accède jamais aux données de santé.
2. **Deux niveaux de contrôle** : la **politique d'endpoint** vérifie les rôles (RBAC) ; le **handler** vérifie la portée sur la ressource chargée (ABAC : propriétaire, délégation, établissement, relation de soin).
3. **Rôles par établissement** : les droits d'un professionnel dépendent de l'établissement actif, jamais de l'union de ses établissements.
4. **Ne pas révéler l'existence** : une ressource hors portée renvoie `404`, sauf quand l'utilisateur sait légitimement qu'elle existe (ses propres ressources : `403`).
5. **Tout accès aux données de santé est journalisé** et consultable par le patient.

## 2. Rôles

### 2.1 Realm « patients »

| Rôle | Attribution | Description |
| --- | --- | --- |
| `patient` | À l'inscription (téléphone vérifié par OTP) | Accède à ses données et à celles des personnes dont il est responsable |

La **délégation** (parent, représentant légal, aidant ; PAT-008, PAT-009, SPA-013) n'est pas un rôle : c'est une relation `dependencies` du service Patient, vérifiée par ABAC.

### 2.2 Realm « professionnels »

| Rôle | Niveau | Description |
| --- | --- | --- |
| `professional` | Realm | Tout compte professionnel ; permet de compléter son profil et de créer un établissement |
| `practitioner` | Établissement | Professionnel de santé vérifié exerçant dans l'établissement (médecin, infirmier, sage-femme… : la profession vient de la vérification, pas du rôle) |
| `replacement` | Établissement | Remplaçant autorisé sur l'agenda d'un praticien, pour une période (PRO-010) |
| `secretary` | Établissement | Secrétariat : agenda, prise de rendez-vous, création de patients |
| `reception` | Établissement | Accueil : arrivées, file d'attente, encaissement sur place |
| `establishment_billing` | Établissement | Facturation, encaissements, remboursements, clôture |
| `establishment_admin` | Établissement | Administration de l'établissement : sites, services, membres, tarifs, publication |
| `platform_admin` | Realm (exploitant) | Administration de la plateforme, référentiels, suspension |
| `verifier` | Realm (exploitant) | Vérification des professionnels et des établissements |
| `support` | Realm (exploitant) | Assistance aux comptes, sans donnée de santé |
| `moderator` | Realm (exploitant) | Modération des avis (H4, après le MVP) |

Les rôles d'établissement sont portés par le claim `establishments` (`[{ "id": "<uuid>", "roles": ["practitioner", "secretary"] }]`), alimenté depuis les appartenances du service Staff. Un même compte peut cumuler des rôles dans plusieurs établissements.

### 2.3 Correspondance avec les rôles actuels

| Rôle actuel (`docs/SECURITE.md`) | Rôle cible | Remarque |
| --- | --- | --- |
| `admin` | `platform_admin` | Ne donne plus accès aux données de santé |
| `doctor`, `nurse` | `practitioner` | La profession devient un attribut vérifié |
| `receptionist` | `reception` ou `secretary` | Selon la fonction |
| `billing_staff` | `establishment_billing` | – |
| `user` | – | Supprimé : tout compte a un rôle utile |

### 2.4 Clients OIDC des applications mobiles

| Client | Realm | Type | Usage |
| --- | --- | --- | --- |
| `healthy-patient-mobile` | `patients` | Public, code d'autorisation avec PKCE (S256) | Application Patient ; redirection `ci.healthy.seneya.patient://callback` |
| `healthy-pro-mobile` | `professionals` | Public, code d'autorisation avec PKCE (S256), aucun secret, flux par mot de passe désactivé | Application **Seneya Pro** (connexion à partir de l'itération 15, D12) ; redirection par schéma d'application `ci.healthy.seneya.pro://callback` (aussi URI de déconnexion) ; audience `healthy-api` ; claims `establishments`, `professional_id`, `platform_roles` ; le TOTP (`mfa_required`) est saisi et enrôlé par la page Keycloak, jamais par l'application |

Le client `healthy-pro-mobile` **existe depuis l'itération 11** dans les exports du realm `professionals` (`docker/keycloak/`, `deploy/k8s/base/keycloak/`) ; l'itération 15 n'en change pas la définition de base. Durées : jeton d'accès de 5 minutes, session de 12 heures, **sans jeton hors ligne** (`offline_access` retiré du realm `professionals`, REV-11-004) : le jeton de rafraîchissement, conservé en `SecureStorage` et protégé par le déverrouillage biométrique (même `SessionPolicy` que l'application Patient), ne dépasse donc pas la session de 12 heures. L'établissement actif est choisi dans le claim `establishments` et transmis par l'en-tête `X-Establishment-Id`. Un compte du realm `patients` ne peut pas se connecter à ce client (autre realm).

## 3. Attributs contextuels (ABAC)

| Catégorie | Attribut | Source |
| --- | --- | --- |
| Sujet | `sub`, `patient_id`, `professional_id`, rôles du realm, claim `establishments` | Jeton |
| Sujet | Établissement actif | En-tête `X-Establishment-Id` validé par la Gateway et le service |
| Sujet | Délégations du patient (`guardianOf`) | Service Patient (cache court) |
| Ressource | `patientId`, `establishmentId`, `professionalId`, statut | Ressource chargée |
| Ressource | Classification (`public`, `internal`, `personal`, `health`) | Type de ressource |
| Relation | **Relation de soin** : le praticien a un rendez-vous (passé ou à venir) avec le patient dans l'établissement actif | Service Appointment (projection locale par événements) |
| Environnement | Heure, appareil de confiance, adresse IP | Requête, Keycloak |

Conditions réutilisables (valeurs de l'extension `x-abac` dans `openapi.yaml`) :

| Code | Condition |
| --- | --- |
| `self` | La ressource appartient à l'utilisateur (`patientId = patient_id` ou `professionalId = professional_id`) |
| `self-or-guardian` | `self`, ou l'utilisateur est responsable du patient concerné |
| `active-establishment` | `ressource.establishmentId` = établissement actif |
| `own-agenda` | La ressource concerne le praticien lui-même ou un praticien qu'il remplace sur la période |
| `care-relationship` | Relation de soin entre le praticien et le patient dans l'établissement actif |
| `verified-signature` | Signature du webhook vérifiée (aucun utilisateur) |
| `none` | Aucune condition de ressource (ressource publique) |

## 4. Catalogue des politiques (MVP)

Chaque politique est une constante de `Policies` (Shared) et un identifiant `POL-1xx` repris par `x-policy` dans `openapi.yaml`. « Établissement » signifie : rôle détenu **dans l'établissement actif**.

| ID | Politique | Rôles acceptés | ABAC | Utilisée par (exemples d'`operationId`) |
| --- | --- | --- | --- | --- |
| POL-100 | `Public` | Anonyme autorisé | `none` | `searchDirectory`, `getProfessionalPublicProfile`, `getEstablishmentPublicProfile`, `listReferentials`, `listAvailableSlots`, `getCoverageCatalog`, `getConsentRequirements` (itération 13) |
| POL-101 | `ProviderWebhook` | Anonyme, signature obligatoire | `verified-signature` | `receivePaymentWebhook` |
| POL-102 | `AuthenticatedSelf` | Tout utilisateur authentifié | `self` | `listMyNotifications`, `markNotificationRead` |
| POL-110 | `CreateEstablishment` | `professional` | – | `createEstablishment`, `getMyEstablishments` |
| POL-111 | `ManageEstablishment` | Établissement : `establishment_admin` | `active-establishment` | `getEstablishment`, `updateEstablishment`, `submitEstablishmentForVerification`, `listSites`, `addSite`, `listMembers`, `inviteMember`, `updateMemberRoles`, `revokeMembership`, `getEstablishmentSettings`, `updateEstablishmentSettings` |
| POL-120 | `PatientSelf` | `patient` | `self-or-guardian` | `getMyPatientProfile`, `updateMyPatientProfile`, `listMyDependents`, `addDependent`, `updateDependent`, `removeDependent`, `addDependentGuardian` (itération 13 : représentant légal pour la modification et le second responsable), `listMyAppointments`, `listMyInvoices`, `getInvoiceReceipt`, `listMyFavorites`, `addFavorite`, `removeFavorite` (itération 14 : ABAC `self` pour les favoris, un favori est propre au compte et n'est jamais géré par un responsable pour un proche ; `addFavorite` porte `Idempotency-Key`), `requestAccountDeletion`, `listMyConsents`, `grantConsent`, `revokeConsent`, `getMyAccessLog`, `updateMyNotificationPreferences` |
| POL-130 | `ReadEstablishmentPatients` | Établissement : `practitioner`, `replacement`, `secretary`, `reception` | `active-establishment` ; patient lié à l'établissement par un rendez-vous | `searchEstablishmentPatients`, `getEstablishmentPatient` |
| POL-131 | `RegisterEstablishmentPatient` | Établissement : `secretary`, `reception` | `active-establishment` | `registerPatientForEstablishment` (RDV-022) |
| POL-140 | `ProfessionalSelf` | `professional` | `self` | `getMyProfessionalProfile`, `updateMyProfessionalProfile`, `submitProfessionalForVerification`, `uploadVerificationDocument`, `getInvitation`, `acceptInvitation` (`self` : l'e-mail du compte est celui de l'invitation) |
| POL-141 | `ManageActs` | Établissement : `practitioner` (ses actes), `establishment_admin` | `active-establishment`, `own-agenda` pour le praticien | `listActs`, `createAct`, `updateAct` |
| POL-150 | `BookAppointment` | `patient` ; établissement : `secretary`, `reception` | `self-or-guardian` (patient) ; `active-establishment` (secrétariat) | `bookAppointment`, `joinWaitlist` |
| POL-151 | `ReadAppointment` | `patient` ; établissement : `practitioner`, `replacement`, `secretary`, `reception`, `establishment_admin` | `self-or-guardian` ou `active-establishment` | `getAppointment` |
| POL-152 | `ChangeAppointment` | `patient` ; établissement : `practitioner`, `replacement`, `secretary`, `reception` | `self-or-guardian` (dans les délais de l'établissement) ou `active-establishment` | `cancelAppointment`, `rescheduleAppointment` |
| POL-153 | `ReadAgenda` | Établissement : `practitioner`, `replacement`, `secretary`, `reception`, `establishment_admin` | `active-establishment` ; `own-agenda` pour `practitioner` et `replacement` | `getAgenda`, `getAgendaResources` |
| POL-154 | `ManageAvailability` | Établissement : `practitioner`, `secretary`, `establishment_admin` | `active-establishment` ; `own-agenda` pour `practitioner` | `listAvailabilityRules`, `createAvailabilityRule`, `updateAvailabilityRule`, `deleteAvailabilityRule` (itération 15), `blockSlots`, `unblockSlots` (itération 15) |
| POL-155 | `ManageReception` | Établissement : `reception`, `secretary` | `active-establishment` | `markPatientArrived`, `getQueue` |
| POL-156 | `ConductAppointment` | Établissement : `practitioner`, `replacement` | `active-establishment`, `own-agenda` | `startConsultation`, `completeAppointment`, `markNoShow` |
| POL-160 | `PayAppointment` | `patient` | `self-or-guardian` | `initiatePayment` |
| POL-161 | `ReadPayment` | `patient` ; établissement : `establishment_billing`, `establishment_admin` | `self-or-guardian` ou `active-establishment` | `getPayment` |
| POL-162 | `ManagePayments` | Établissement : `establishment_billing`, `establishment_admin` | `active-establishment` | `listEstablishmentPayments`, `refundPayment` |
| POL-170 | `ManageBilling` | Établissement : `establishment_billing`, `reception`, `establishment_admin` | `active-establishment` | `listInvoices`, `recordOnSiteSettlement`, `getDailyClosing` |
| POL-190 | `VerifyAccounts` | `verifier`, `platform_admin` | – | `listPendingProfessionalVerifications`, `listPendingEstablishmentVerifications`, `getProfessionalForVerification`, `getEstablishmentForVerification`, `verifyProfessional`, `rejectProfessional`, `verifyEstablishment`, `rejectEstablishment` |
| POL-191 | `ReadVerificationDocument` | `verifier`, `platform_admin` ; `professional` | `self` pour le professionnel (ou l'administrateur de l'établissement propriétaire) | `getVerificationDocument`, `listVerificationDocuments` |
| POL-192 | `AdministerPlatform` | `platform_admin` | – | `suspendProfessional`, `suspendEstablishment`, `upsertReferential`, `adminImportCoverageCatalog` (itération 14 : import du catalogue CMU, action `import-coverage-catalog` au journal d'audit), `listCoverageCatalogVersions` (itération 14 : historique des versions), `listPlatformPayments`, `getPlatformSettings`, `updatePlatformSettings` |
| POL-193 | `SupportAccounts` | `support`, `platform_admin` | Données administratives seulement | `supportSearchAccounts`, `supportGetAccount` (itération 13), `supportSearchProfessionals`, `supportChangePatientPhone` |

**Précisions de l'itération 15 (agenda et disponibilités, D7)** :

- **POL-153** (`getAgenda`, `getAgendaResources` : sites, praticiens et actes de l'établissement actif, même portée, ajouté au point d'arrêt 4 de l'itération 15 car `listSites`, `listMembers` et `listActs` ne sont pas lisibles par ces rôles) : `practitioner` et `replacement` ne lisent que leur propre agenda (un confrère de l'établissement : `403` `appointment.agenda_not_allowed`) ; `secretary`, `reception` et `establishment_admin` lisent l'agenda de tous les praticiens de l'établissement actif ; un praticien étranger à l'établissement actif : `404` `appointment.professional_not_found`. **Écart à `own-agenda`** (« ou un praticien qu'il remplace sur la période ») : les périodes de remplacement n'existent pas au MVP (phase 2), donc `replacement` est limité à son propre agenda.
- **POL-154** (plages et blocages) : le praticien gère ses plages et blocages ; `secretary` et `establishment_admin` ceux de tout praticien de l'établissement actif ; `reception` lit l'agenda (POL-153) sans gérer les plages ni les blocages.
- `listAvailableSlots` est publique (POL-100) : seuls des créneaux libres, sans identité ni motif de blocage, sont servis, avec la limitation de débit des routes publiques.

**Politique de repli** inchangée : tout endpoint sans politique exige un utilisateur authentifié ; un test vérifie qu'aucune route de `openapi.yaml` n'est dépourvue de `x-policy`.

## 5. Implémentation

| Élément | Réalisation |
| --- | --- |
| Rôles du realm | `RequireRole` (existant) |
| Rôles d'établissement | `EstablishmentRoleRequirement(params string[] roles)` + handler qui lit le claim `establishments` pour l'établissement actif |
| Politique mixte (patient ou établissement) | `AnyOfRequirement` composant les deux exigences (POL-150, 151, 152, 161) |
| ABAC | `IAccessGuard` (Application) avec une méthode par condition (`IsSelfOrGuardian`, `HasCareRelationship`…), appelée dans le handler après chargement |
| Gateway | Authentifie, valide l'établissement actif, n'applique pas le RBAC (existant : les API vérifient) |
| Webhooks | Route Gateway dédiée, `[AllowAnonymous]` + filtre de signature (`IPaymentProvider.VerifyWebhook`) |
| Mode Development | Identité de développement étendue : rôles, `establishments` et `patient_id` configurables |

## 6. Matrice synthétique (MVP)

« ✓ » : accordé sous la condition ABAC du § 4 ; « – » : refusé.

| Ressource | patient | practitioner | secretary | reception | est. billing | est. admin | verifier | support | platform admin | anonyme |
| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
| Annuaire public, créneaux libres | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ |
| Son profil patient, ses proches | ✓ | – | – | – | – | – | – | – | – | – |
| Patients de l'établissement | – | ✓ | ✓ | ✓ | – | – | – | – | – | – |
| Réserver un rendez-vous | ✓ | – | ✓ | ✓ | – | – | – | – | – | – |
| Agenda | – | ✓ (le sien) | ✓ | ✓ | – | ✓ | – | – | – | – |
| Règles de disponibilité | – | ✓ (les siennes) | ✓ | – | – | ✓ | – | – | – | – |
| Accueil, file d'attente | – | – | ✓ | ✓ | – | – | – | – | – | – |
| Payer en ligne | ✓ | – | – | – | – | – | – | – | – | – |
| Paiements, remboursements | – | – | – | – | ✓ | ✓ | – | – | – | – |
| Factures, encaissements | ✓ (les siennes) | – | – | ✓ | ✓ | ✓ | – | – | – | – |
| Paramétrage de l'établissement | – | – | – | – | – | ✓ | – | – | – | – |
| Vérification des comptes | – | – | – | – | – | – | ✓ | – | ✓ | – |
| Assistance aux comptes (sans santé) | – | – | – | – | – | – | – | ✓ | ✓ | – |
| Référentiels, suspension | – | – | – | – | – | – | – | – | ✓ | – |
| Consentements, journal d'accès | ✓ (les siens) | – | – | – | – | – | – | – | – | – |

## 7. Audit

| Événement | Où | Conservation |
| --- | --- | --- |
| Accès aux données de santé (lecture, écriture) | Compliance `health_data_access_log`, ajout seul | Durée de conservation du dossier (à fixer avec le juridique) |
| Actions administratives sensibles (vérification, suspension, référentiels, rôles ; ADM-020) | Journal d'audit de chaque service, publié vers Compliance (`staff.admin-action-recorded`, `directory.admin-action-recorded`, table `admin_audit_log` à ajout seul ; lectures de justificatifs et consultations du support comprises ; itération 12) | 5 ans (hypothèse, à confirmer) |
| Authentification (succès, échecs, OTP, MFA) | Événements Keycloak exportés vers la supervision | 1 an |
| Transitions de paiement | Payment `payment_events` | 10 ans (obligations comptables, à confirmer) |

## 8. Accès d'urgence (phase 2)

Pour le dossier médical : un praticien sans relation de soin peut, en urgence, ouvrir le dossier d'un patient en déclarant un motif ; l'accès est limité dans le temps, journalisé, notifié au patient et revu par l'établissement. À spécifier avec MedicalRecords.

## 9. Cycle de vie des accès

| Moment | Action |
| --- | --- |
| Inscription patient | Rôle `patient` après vérification du téléphone |
| Inscription professionnel | Rôle `professional` ; aucun accès aux patients avant vérification et appartenance à un établissement |
| Invitation dans un établissement | Par `establishment_admin` ; rôles d'établissement effectifs après acceptation |
| Départ d'un établissement | Retrait de l'appartenance ; jetons déjà émis expirent sous 5 minutes |
| Suspension | Par `platform_admin` : sessions Keycloak révoquées, profil retiré de l'annuaire |
| Perte d'appareil | Le patient révoque l'appareil depuis le web ; le jeton de rafraîchissement est invalidé |
| Revue périodique | Revue trimestrielle des rôles d'exploitant et des `establishment_admin` |

## 10. Tests de la couche d'autorisation

- Une classe `<Controller>AuthorizationTests` par contrôleur parcourt la matrice (rôles × établissement actif × condition ABAC) : accordé, `403`, `404` et `401`.
- Tests croisés d'établissement (DAT § 3) pour chaque table multi-établissements.
- Test de couverture : chaque route exposée a une politique égale à son `x-policy` dans `openapi.yaml`.
- Tests de l'authenticator OTP : expiration, nombre d'essais, limitation des envois.

## 11. Conformité

- Loi n° 2013-450 (données personnelles) : registre des traitements, déclarations ou autorisations auprès de l'ARTCI, information et droits des personnes (accès, rectification, suppression sous réserve des obligations de conservation).
- Hébergement en Côte d'Ivoire (H2) ; aucun transfert de données personnelles hors pays sans autorisation.
- Analyse d'impact (AIPD) à produire avant la mise en production pour chaque traitement de données de santé.
- Ces points sont des pistes, pas un avis juridique : ils sont à valider par un conseil local (cahier des besoins, § 10.1).
