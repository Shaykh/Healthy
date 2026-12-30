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
| `healthy-pro-mobile` | `professionals` | Public, code d'autorisation avec PKCE (S256), aucun secret, flux par mot de passe désactivé | Application **Seneya Pro** (connexion à partir de l'itération 15, D12) ; redirection par schéma d'application `ci.healthy.seneya.pro://callback` (aussi URI de déconnexion) ; audience `healthy-api` ; claims `establishments`, `professional_id`, `platform_roles` ; le TOTP (`mfa_required`) est saisi et enrôlé par la page Keycloak, jamais par l'application ; **à partir de l'itération 16 (D16)** la connexion peut se faire par une **clé d'accès WebAuthn** (voir ci-dessous) |

Le client `healthy-pro-mobile` **existe depuis l'itération 11** dans les exports du realm `professionals` (`docker/keycloak/`, `deploy/k8s/base/keycloak/`) ; l'itération 15 n'en change pas la définition de base. Durées : jeton d'accès de 5 minutes, session de 12 heures, **sans jeton hors ligne** (`offline_access` retiré du realm `professionals`, REV-11-004) : le jeton de rafraîchissement, conservé en `SecureStorage` et protégé par le déverrouillage biométrique (même `SessionPolicy` que l'application Patient), ne dépasse donc pas la session de 12 heures. L'établissement actif est choisi dans le claim `establishments` et transmis par l'en-tête `X-Establishment-Id`. Un compte du realm `patients` ne peut pas se connecter à ce client (autre realm).

**Clés d'accès WebAuthn du realm `professionals` (itération 16, D16)** :

- **Politique** : politique WebAuthn **sans mot de passe** (`webAuthnPolicyPasswordless`) : vérification de l'utilisateur **requise** (empreinte, visage ou code de l'appareil), clé **résidente** (identifiant découvrable, aucun identifiant à saisir), attachement non imposé (appareil ou gestionnaire de clés d'accès), identifiant de partie de confiance = **nom d'hôte de Keycloak** de l'environnement (posé par la configuration du realm et par `deploy/scripts/build-recette-realms.py`, jamais en dur dans le code des clients). WebAuthn exige un **contexte sécurisé** : `localhost` (téléphone en USB par `adb reverse`) ou un hôte en TLS reconnu par l'appareil ; l'émulateur par `10.0.2.2` n'en est pas un.
- **Facteur fort** : la connexion par clé d'accès **remplace mot de passe et TOTP** et **satisfait `mfa_required`** : la clé détenue par l'appareil et la vérification de l'utilisateur forment deux facteurs. La condition du flux `pro-browser` qui impose l'OTP ne s'applique pas à une connexion par clé d'accès ; le **mot de passe suivi du TOTP reste le parcours de secours** (perte de l'appareil, clé retirée), obligatoire comme avant pour `establishment_admin`, `platform_admin` et `verifier`.
- **Enrôlement** : proposé après une connexion par mot de passe et TOTP, **une fois par navigateur** et annulable (l'authentificateur `healthy-propose-passkey` demande l'action `webauthn-register-passwordless` comme le ferait une application : une action requise posée sur le compte ne serait pas facultative) ; page du thème de connexion `seneya-pro`, qui propose aussi, sur écran étroit, l'ouverture du lien `otpauth://` pour l'enrôlement TOTP (D15) ; un compte peut avoir plusieurs clés (téléphone, ordinateur).
- **Mot de passe oublié** (flux `pro-reset-credentials`, 24/12/2026) : la maîtrise de la messagerie ne suffit ni à ouvrir une session ni à remplacer le second facteur. Le TOTP existant est exigé avant le nouveau mot de passe ; un compte `mfa_required` sans TOTP l'enrôle avant d'entrer ; un compte sans TOTP et non `mfa_required` réinitialise son mot de passe comme avant. Aucun code de récupération.
- **Limite acceptée** : un compte qui n'a jamais enrôlé de TOTP l'enregistre avec son mot de passe seul (ou après réinitialisation par la messagerie), comme à la première connexion.
- **Second facteur imposé en cours de session** (24/12/2026) : quand un compte devient `mfa_required` (invitation d'administrateur acceptée, établissement créé), Staff attribue le rôle **puis ferme toutes les sessions du compte** (`POST users/{id}/logout`, client `healthy-staff-admin`, sans droit nouveau) ; la reconnexion exige le second facteur et les jetons de rafraîchissement sont refusés. L'attribut `mfa_logout_pending` (déclaré, lisible et modifiable par l'administration seulement, absent des jetons) fait reprendre la fermeture au rejeu si elle a échoué. **Limite** : un jeton d'accès déjà émis reste valable au plus 5 minutes. Aucun jeton hors ligne n'existe sur ce realm.
- **Clients** : portail pro (`healthy-pro-web`) et Seneya Pro (`healthy-pro-mobile`, inchangé : l'onglet personnalisé du navigateur porte la connexion) ; session de 12 heures et jeton d'accès de 5 minutes inchangés.
- **Claims** : inchangés (`establishments`, `professional_id`, `platform_roles`, `mfa_required`) ; aucune donnée biométrique ne quitte l'appareil.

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
| POL-100 | `Public` | Anonyme autorisé | `none` | `searchDirectory`, `getProfessionalPublicProfile`, `getEstablishmentPublicProfile`, `listReferentials`, `listAvailableSlots`, `getBookingConditions` (itération 16), `getCoverageCatalog`, `getConsentRequirements` (itération 13) |
| POL-101 | `ProviderWebhook` | Anonyme, signature obligatoire | `verified-signature` | `receivePaymentWebhook` |
| POL-102 | `AuthenticatedSelf` | Tout utilisateur authentifié | `self` | `listMyNotifications`, `markNotificationRead` |
| POL-110 | `CreateEstablishment` | `professional` | – | `createEstablishment`, `getMyEstablishments` |
| POL-111 | `ManageEstablishment` | Établissement : `establishment_admin` | `active-establishment` | `getEstablishment`, `updateEstablishment`, `submitEstablishmentForVerification`, `listSites`, `addSite`, `listMembers`, `inviteMember`, `updateMemberRoles`, `revokeMembership`, `getEstablishmentSettings`, `updateEstablishmentSettings` |
| POL-120 | `PatientSelf` | `patient` | `self-or-guardian` | `getMyPatientProfile`, `updateMyPatientProfile`, `listMyDependents`, `addDependent`, `updateDependent`, `removeDependent`, `addDependentGuardian` (itération 13 : représentant légal pour la modification et le second responsable), `listMyAppointments`, `listMyWaitlistEntries` (itération 16), `listMyInvoices`, `getInvoiceReceipt`, `listMyFavorites`, `addFavorite`, `removeFavorite` (itération 14 : ABAC `self` pour les favoris, un favori est propre au compte et n'est jamais géré par un responsable pour un proche ; `addFavorite` porte `Idempotency-Key`), `requestAccountDeletion`, `listMyGuardianRequests`, `acceptGuardianRequest`, `declineGuardianRequest` (itération 18, `self` : représentant légal sollicité), `listMyConsents`, `grantConsent`, `revokeConsent`, `getMyAccessLog`, `getMyNotificationPreferences` (itération 16), `updateMyNotificationPreferences`, `listMyPayments` (itération 17) |
| POL-130 | `ReadEstablishmentPatients` | Établissement : `practitioner`, `replacement`, `secretary`, `reception` | `active-establishment` ; patient lié à l'établissement par sa création ou un rendez-vous (itération 18, D4) | `searchEstablishmentPatients`, `getEstablishmentPatient` |
| POL-131 | `RegisterEstablishmentPatient` | Établissement : `secretary`, `reception` | `active-establishment` | `registerPatientForEstablishment` (RDV-022), `addEstablishmentPatientGuardian` (itération 18) |
| POL-140 | `ProfessionalSelf` | `professional` | `self` | `getMyProfessionalProfile`, `updateMyProfessionalProfile`, `submitProfessionalForVerification`, `uploadVerificationDocument`, `getInvitation`, `acceptInvitation` (`self` : l'e-mail du compte est celui de l'invitation) |
| POL-141 | `ManageActs` | Établissement : `practitioner` (ses actes), `establishment_admin` | `active-establishment`, `own-agenda` pour le praticien | `listActs`, `createAct`, `updateAct` |
| POL-150 | `BookAppointment` | `patient` ; établissement : `secretary`, `reception` | `self-or-guardian` (patient) ; `active-establishment` (secrétariat) | `bookAppointment`, `joinWaitlist`, `leaveWaitlist`, `getWaitlistOffer` (itération 16) |
| POL-151 | `ReadAppointment` | `patient` ; établissement : `practitioner`, `replacement`, `secretary`, `reception`, `establishment_admin` | `self-or-guardian` ou `active-establishment` | `getAppointment` |
| POL-152 | `ChangeAppointment` | `patient` ; établissement : `practitioner`, `replacement`, `secretary`, `reception` | `self-or-guardian` (dans les délais de l'établissement) ou `active-establishment` | `cancelAppointment`, `rescheduleAppointment` |
| POL-153 | `ReadAgenda` | Établissement : `practitioner`, `replacement`, `secretary`, `reception`, `establishment_admin` | `active-establishment` ; `own-agenda` pour `practitioner` et `replacement` | `getAgenda`, `getAgendaResources`, `listEstablishmentSlots` (itération 18) |
| POL-154 | `ManageAvailability` | Établissement : `practitioner`, `secretary`, `establishment_admin` | `active-establishment` ; `own-agenda` pour `practitioner` | `listAvailabilityRules`, `createAvailabilityRule`, `updateAvailabilityRule`, `deleteAvailabilityRule` (itération 15), `blockSlots`, `unblockSlots` (itération 15) |
| POL-155 | `ManageReception` | Établissement : `reception`, `secretary` | `active-establishment` | `markPatientArrived`, `cancelArrival` (itération 18), `getQueue` |
| POL-156 | `ConductAppointment` | Établissement : `practitioner`, `replacement` | `active-establishment`, `own-agenda` | `startConsultation`, `completeAppointment` |
| POL-157 | `DeclareNoShow` | Établissement : `practitioner`, `replacement`, `reception`, `secretary` | `active-establishment` ; `own-agenda` pour `practitioner` et `replacement` | `markNoShow`, `cancelNoShow` (itération 18, P3, P16) |
| POL-160 | `PayAppointment` | `patient` | `self-or-guardian` | `initiatePayment` |
| POL-161 | `ReadPayment` | `patient` ; établissement : `establishment_billing`, `establishment_admin` | `self-or-guardian` ou `active-establishment` | `getPayment` |
| POL-162 | `ManagePayments` | Établissement : `establishment_billing`, `establishment_admin` | `active-establishment` | `listEstablishmentPayments`, `refundPayment` |
| POL-170 | `ManageBilling` | Établissement : `establishment_billing`, `reception`, `establishment_admin` | `active-establishment` | `listInvoices`, `getInvoice`, `recordOnSiteSettlement`, `reverseSettlement` (itération 18), `getDailyClosing` |
| POL-190 | `VerifyAccounts` | `verifier`, `platform_admin` | – | `listPendingProfessionalVerifications`, `listPendingEstablishmentVerifications`, `getProfessionalForVerification`, `getEstablishmentForVerification`, `verifyProfessional`, `rejectProfessional`, `verifyEstablishment`, `rejectEstablishment` |
| POL-191 | `ReadVerificationDocument` | `verifier`, `platform_admin` ; `professional` | `self` pour le professionnel (ou l'administrateur de l'établissement propriétaire) | `getVerificationDocument`, `listVerificationDocuments` |
| POL-192 | `AdministerPlatform` | `platform_admin` | – | `suspendProfessional`, `suspendEstablishment`, `upsertReferential`, `adminImportCoverageCatalog` (itération 14 : import du catalogue CMU, action `import-coverage-catalog` au journal d'audit), `listCoverageCatalogVersions` (itération 14 : historique des versions), `listPlatformPayments`, `getPlatformPayment` (itération 17), `getPlatformSettings`, `updatePlatformSettings` |
| POL-193 | `SupportAccounts` | `support`, `platform_admin` | Données administratives seulement | `supportSearchAccounts`, `supportGetAccount` (itération 13), `supportSearchProfessionals`, `supportChangePatientPhone`, `supportListPatientAppointments` (itération 17) |

**Précisions de l'itération 15 (agenda et disponibilités, D7)** :

- **POL-153** (`getAgenda`, `getAgendaResources` : sites, praticiens et actes de l'établissement actif, même portée, ajouté au point d'arrêt 4 de l'itération 15 car `listSites`, `listMembers` et `listActs` ne sont pas lisibles par ces rôles) : `practitioner` et `replacement` ne lisent que leur propre agenda (un confrère de l'établissement : `403` `appointment.agenda_not_allowed`) ; `secretary`, `reception` et `establishment_admin` lisent l'agenda de tous les praticiens de l'établissement actif ; un praticien étranger à l'établissement actif : `404` `appointment.professional_not_found`. **Écart à `own-agenda`** (« ou un praticien qu'il remplace sur la période ») : les périodes de remplacement n'existent pas au MVP (phase 2), donc `replacement` est limité à son propre agenda.
- **POL-154** (plages et blocages) : le praticien gère ses plages et blocages ; `secretary` et `establishment_admin` ceux de tout praticien de l'établissement actif ; `reception` lit l'agenda (POL-153) sans gérer les plages ni les blocages.
- `listAvailableSlots` est publique (POL-100) : seuls des créneaux libres, sans identité ni motif de blocage, sont servis, avec la limitation de débit des routes publiques.

**Précisions de l'itération 16 (réservation et notifications)** :

- **POL-100** : `getBookingConditions` (tarif, acompte, modes de paiement et délai d'annulation gratuite d'un acte, RG-036) est publique comme `listAvailableSlots` (aucune donnée personnelle, limitation de débit des routes publiques) ; `listAvailableSlots` ne sert rien pour une fiche non publiée (D8).
- **POL-102** : `listMyNotifications` et `markNotificationRead` (`self`) ; une notification destinée au responsable d'une personne à charge est la sienne (RG-039).
- **POL-120** (`self-or-guardian`) : `listMyAppointments` (portée patient : le patient connecté et les personnes à sa charge dont il est responsable, tous établissements confondus ; `patientId` hors de cette portée : `404` `appointment.patient_not_found`, existence non révélée), `listMyWaitlistEntries` (même portée) et `getMyNotificationPreferences` / `updateMyNotificationPreferences` (ABAC `self` : les préférences sont celles du compte, jamais gérées par un responsable pour un proche).
- **POL-150** (`self-or-guardian` côté patient) : `bookAppointment` (`Idempotency-Key` obligatoire ; `patientId` d'un proche dont on n'est pas responsable : `404`, US-032 c2), `joinWaitlist` (`Idempotency-Key`), `leaveWaitlist` et `getWaitlistOffer` (offre destinée à un autre patient : `404` `appointment.offer_not_found`). La réservation par le secrétariat (`active-establishment`) est livrée à l'itération 18 (US-042).
- **POL-151** : `getAppointment` pour le patient (ou son responsable) et pour les professionnels de l'établissement actif ; un rendez-vous hors portée : `404` `appointment.not_found`.
- **POL-152** : `cancelAppointment` pour le patient (ou son responsable) et pour `practitioner`, `replacement`, `secretary` et `reception` de l'établissement actif (`cancelledBy = establishment`, D9) ; `rescheduleAppointment` pour le patient seulement à l'itération 16 (déplacement par le secrétariat : itération 18).
- **Isolation (D6)** : `appointments` est sous double politique RLS (`establishment_isolation` pour les professionnels, `patient_isolation` pour le patient et ses personnes à charge : `app.patient_id` et projection `guardianships`) ; le contexte patient est posé par le handler. les types qui posent un contexte patient sont figés par `PatientContextArchitectureTests`, et les motifs de la portée système `app.appointment_system` par `BookingArchitectureTests` ; `slots` reste sous la seule portée établissement.

**Précisions de l'itération 17 (paiement en ligne)** :

- **POL-101** (`receivePaymentWebhook`) : anonyme, la signature seule autorise (`X-Payment-Signature` : HMAC-SHA256 de `<horodatage>.<corps brut>`, `X-Payment-Timestamp` dans une fenêtre de 5 minutes, comparaison à temps constant, secret `HEALTHY_PAYMENT_WEBHOOK_SECRET`) ; signature invalide : `401` `payment.invalid_signature`, aucune transition ; taille et débit limités ; une notification seule ne confirme jamais (vérification serveur, RG-061). `Payment:Provider=Simulator` est refusé en Production, comme un secret par défaut.
- **POL-120** (`self-or-guardian`) : `listMyPayments` (`patientId` hors portée : `404` `payment.patient_not_found`).
- **POL-160** (`self-or-guardian`) : `initiatePayment` (`Idempotency-Key` ; montant pris par le serveur ; rendez-vous d'un autre patient : `404` `payment.appointment_not_found`).
- **POL-161** (`self-or-guardian` ou `active-establishment`) : `getPayment` (`404` `payment.not_found` hors portée). **POL-162** (`active-establishment`) : `listEstablishmentPayments`, `refundPayment` (motif obligatoire, `Idempotency-Key`, plafond sous verrou).
- **Champs selon l'appelant** : le motif d'un remboursement manuel (`Refund.reason`) n'est rendu qu'aux rôles de l'établissement actif (`getPayment` côté établissement, `listEstablishmentPayments`, `refundPayment`), jamais au patient ni à la supervision ; `redirectUrl` n'est rendue qu'au patient, tant que la transaction est ouverte (`initiated` ou `pending`), jamais à l'établissement ni à la supervision.
- **POL-192** : `listPlatformPayments`, `getPlatformPayment` : lecture par des **vues en lecture seule** du rôle `healthy_payment_system`, sans nom de patient (D15) ; la consultation d'un détail est journalisée (`payment.admin-action-recorded`).
- **POL-193** : `supportListPatientAppointments` (dans Appointment) : vue `support_patient_appointments` (date, praticien, lieu, statut, code ; ni acte, ni type, ni motif, ni montant), `404` sans distinguer compte inconnu et absence de rendez-vous ; consultation journalisée (`appointment.admin-action-recorded`). Le nom du praticien peut révéler une spécialité : **avis du DPO avant toute donnée réelle** (D16).
- **Isolation** : les tables de Payment sont sous **double politique RLS** (établissement, ou patient et personnes à charge) ; `payment_events` est en ajout seul (ni `UPDATE` ni `DELETE` pour `healthy_app`, refus vérifié par test).
- **Données minimales (D13)** : numéro payeur transmis à l'agrégateur puis conservé **masqué seulement** ; corps des notifications réduit à une empreinte et aux champs utiles ; carte saisie uniquement sur la page de l'agrégateur ; ni numéro, ni référence, ni nom dans les journaux. Conservation comptable de 10 ans à confirmer par le DPO ; à la suppression du compte, les transactions sont gardées sans donnée directe.

**Précisions de l'itération 18 (accueil et facturation sur place)** :

- **POL-130** : un patient est lié à l'établissement s'il y a été créé ou s'il y a eu un rendez-vous (`establishment_patients`, D4). Hors lien : `404` `patient.not_found`. La consultation d'une fiche est journalisée (`view-establishment-patient`).
- **POL-131** : `registerPatientForEstablishment` ne révèle jamais qu'un dossier existe (D2, P7) : un dossier au téléphone, nom et date de naissance identiques est lié sans être modifié, la réponse ne contient que les champs saisis et l'identifiant. Un mineur est créé avec son responsable (P8). La fiche lue par l'établissement est réduite : ni couverture, ni adresse, ni existence d'un compte.
- **POL-153** : `listEstablishmentSlots` (P10) ; `practitioner` et `replacement` sur leur agenda seulement.
- **Auteur d'un encaissement** (P11) : `recordedBy` n'est rendu que par `getInvoice`, aux rôles de facturation de l'établissement.
- **POL-150** (secrétariat, D3) : `patientId` et `patientInformed` obligatoires, paiement sur place seulement ; la réservation n'exige ni consentement enregistré ni profil complet, l'attestation de l'agent est journalisée (`book-for-patient`).
- **POL-152** : `rescheduleAppointment` est ouvert à l'établissement actif (mêmes rôles que l'annulation).
- **POL-157** (P1) : absence déclarée par l'accueil ou par le praticien sur son propre agenda ; refusée avant 15 minutes après l'heure prévue.
- **POL-170** : le motif d'une écriture inverse n'est rendu que par `getInvoice`, aux rôles de facturation de l'établissement, jamais au patient. `patientDisplayName` (factures, agenda, file d'attente) n'est rendu qu'aux rôles de l'établissement (D5) et n'est jamais journalisé.
- **POL-155, POL-157** : `cancelArrival`, `cancelNoShow` le jour du rendez-vous seulement, journalisées.
- **Demande de responsable (P18)** : aucune réponse à l'établissement ni au demandeur ne révèle un dossier d'ailleurs ni l'existence d'une demande ; le sollicité ne voit que son enfant, le prénom et l'initiale du demandeur, jamais l'établissement. Accord explicite, informé et définitif. **Fusion (P19)** : irréversible, journalisée ; après elle, le demandeur, représentant légal, accède aux rendez-vous, paiements, factures et consentements de l'enfant. La demande (P18) et la fusion (P19) sont couvertes par le CR du DPO du 18/12/2026 (confirmation de l'utilisateur ; CR non versé au dépôt).
- **Portée système `PatientMerge`** : motif fermé ajouté à chaque service qui rattache des données, figé par un test d'architecture ; lecture transverse, écritures dans le contexte d'établissement ou de patient de chaque ligne.
- **Isolation** (à vérifier par un test croisé par table) : tables de Billing sous double politique RLS, `establishment_patients` sous RLS par établissement.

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
| Début et fin de consultation | – | ✓ (son agenda) | – | – | – | – | – | – | – | – |
| Déclarer une absence | – | ✓ (son agenda) | ✓ | ✓ | – | – | – | – | – | – |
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
| Clés d'accès WebAuthn (enrôlement, connexion par clé d'accès, échec de vérification, retrait ; itération 16, D16) | Événements Keycloak exportés vers la supervision (types `UPDATE_CREDENTIAL`, `REMOVE_CREDENTIAL`, `LOGIN`, `LOGIN_ERROR` avec le type d'authentification) ; le retrait par le support est une action administrative sensible, à journaliser dans `admin_audit_log` (action `remove-passkey`). **Réalisé à l'itération 16** (complément du 24/12/2026) : seuls les **événements d'administration** du realm `professionals` sont persistés par Keycloak (auteur, compte, date, adresse IP, sans contenu), expiration réglée à 5 ans (choix de l'utilisateur, à confirmer par le DPO). **Non réalisé** : événements de connexion, export vers la supervision, écriture dans `admin_audit_log`, trace du retrait par la personne elle-même ; la base Keycloak des piles locales et de recette n'est pas persistante | 1 an (supervision), 5 ans (journal d'audit) : cibles |
| Transitions de paiement | Payment `payment_events` (ajout seul, source de chaque transition, RG-069) | 10 ans (obligations comptables, à confirmer) |
| Consultation d'un paiement en supervision, des rendez-vous d'un patient par le support (itération 17) | Compliance `admin_audit_log` (`view-payment`, `support-view-appointments`) | 5 ans (hypothèse, à confirmer) |
| Fiche d'un patient consultée par l'établissement, réservation par le secrétariat (itération 18, D3, D4) | Compliance `admin_audit_log` (`view-establishment-patient`, `book-for-patient`), sans nom | 5 ans (hypothèse, à confirmer) |
| Annulation d'une arrivée ou d'une absence, responsable ajouté, fusion de dossiers (itération 18, P16 à P19) | Compliance `admin_audit_log` (`cancel-arrival`, `cancel-no-show`, `add-establishment-guardian`, `merge-patient-records`), sans nom | 5 ans (hypothèse, à confirmer) |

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
| Attribution d'un rôle qui exige le second facteur | Staff pose `mfa_required` puis ferme les sessions du compte ; jetons d'accès déjà émis : 5 minutes au plus |
| Perte d'appareil | Le patient révoque l'appareil depuis le web ; le jeton de rafraîchissement est invalidé |
| Clé d'accès perdue ou appareil changé (professionnel, itération 16) | Le professionnel se connecte par mot de passe et TOTP (parcours de secours) et enrôle une nouvelle clé ; si le secours est impossible, le **support** retire la clé d'accès du compte après vérification d'identité (ligne suivante ; sessions Keycloak révoquées, événement d'administration et registre manuel, § 7) ; un départ ou une suspension révoque les sessions comme pour tout accès |
| Téléphone du TOTP perdu (professionnel, itération 16) | « Mot de passe oublié » ne réinitialise pas le second facteur : connexion par une clé d'accès d'un autre appareil, sinon le **support** retire le TOTP (et la clé perdue) après **rappel du numéro de l'établissement enregistré avant la demande** (jamais un numéro donné par le demandeur) et **confirmation par un autre `establishment_admin` actif** joint par ce rappel ; sans numéro, sans second administrateur ou avec un numéro modifié récemment, aucun retrait : remontée au responsable et au DPO (règle à valider par le DPO avant toute donnée réelle) ; sessions révoquées, motif, numéro et confirmant consignés à la main dans un registre non versionné (durée à fixer) ; procédure : [RUNBOOKS](../RUNBOOKS.md) |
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
