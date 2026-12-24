# Iteration 16 - Notes de realisation

Réservation et notifications : la patiente réserve un créneau pour elle ou pour un proche (paiement sur place), le retrouve dans « Mes rendez-vous », l'annule ou le déplace, s'inscrit sur une liste d'attente, reçoit confirmation, rappels et offres par SMS et dans l'application, et choisit ses rappels ; l'agenda du portail pro et de Seneya Pro montre enfin les rendez-vous, et l'établissement peut en annuler. Retrait de l'ancien agrégat `Appointment`. Levée d'ANO-15-014 : enrôlement TOTP sur téléphone et clés d'accès WebAuthn pour le realm `professionals`.

## Portée

Livrer US-031 à US-038, US-045 et US-046 (paiement sur place seulement), les rendez-vous dans l'agenda avec l'annulation par l'établissement (RG-045 de bout en bout), la publication de la fiche vérifiée par les créneaux et la réservation (REV-15-005), la suspension d'un praticien ou d'un établissement, le retrait de l'ancien modèle de rendez-vous (D1) et ANO-15-014 (D15, D16). **Hors itération** : paiement en ligne, rétention, expiration, acompte et remboursements (itération 17) ; réservation par le secrétariat, patients d'établissement, accueil, file, consultation, absence (itération 18) ; e-mails aux patients ; notifications push ; questionnaire de réservation.

## Decisions initiales

**Référence de base** : branche `iteration/16_reservation`, créée depuis `develop` ; le plan y est commité en `d5ef9b51b9a87f6e2b1a15fb75aba98dde237028` (`docs(planning): write the iteration 16 plan`, `git rev-parse HEAD` au démarrage de la Task 1).

Décisions du plan (voir « Choix de cadrage » du plan, reprises telles quelles) :

| ID | Décision (résumé) | Statut |
| --- | --- | --- |
| D1 | Ancien agrégat `Appointment`, ses routes (six lignes de `legacy-endpoints.txt`), ses six événements et leurs consommateurs (Notification : six ; Billing : deux) retirés ; table historique supprimée par `AddBooking` | Contrat : fiches marquées « retiré » (Task 3) ; code Task 4 |
| D2 | Contrat d'abord : `BookingInput` et `RescheduleInput` complets, `getBookingConditions`, champs d'`Appointment`, `listMyAppointments` (`scope`, `patientId`), liste d'attente (`listMyWaitlistEntries`, `leaveWaitlist`, `getWaitlistOffer`), `getMyNotificationPreferences`, `NotificationPreferences`, `Notification`, codes d'erreur et extension `alternatives`, fiches d'événements | **Livré (Task 3)** |
| D3 | Rendez-vous et période `booked` en une transaction sous `slots_no_overlap` ; `409` `appointment.slot_unavailable` avec alternatives ; `Idempotency-Key` ; déplacement atomique | Contrat (Task 3) ; code Task 4 |
| D4 | Au plus 3 rendez-vous futurs actifs avec un même praticien, jamais deux qui se chevauchent (`appointments_patient_no_overlap`), tous établissements | DAT (Task 3) ; code Task 4 |
| D5 | Paiement sur place seul : `online` refusé `appointment.payment_mode_unavailable` ; établissement sans paiement sur place non réservable en ligne | Contrat (Task 3) ; code Task 4 |
| D6 | Double politique RLS de `appointments` (établissement ou patient et personnes à charge), portée patient nommée et figée | Sécurité et DAT (Task 3) ; code Task 4 |
| D7 | Projection `guardianships` dans Appointment ; `404` pour un patient dont on n'est pas responsable | Catalogue et DAT (Task 3) ; code Task 4 |
| D8 | Projection `listings` ; créneaux et réservation refusés pour une fiche non publiée | Catalogue et DAT (Task 3) ; code Task 4 |
| D9 | Agenda sans nom de patient jusqu'à l'itération 18 ; annulation par l'établissement depuis l'agenda (POL-152) | Contrat (Task 3) ; code Tasks 5, 7, 8 |
| D10 | Suspensions : praticien ou établissement non réservable, annulation des rendez-vous à venir si demandée | Catalogue (Task 3) ; code Task 5 |
| D11 | Notifications : consommateurs, gabarits SMS, rappels planifiés (`scheduled_notifications`), préférences lues à l'envoi, essais et `notification.delivery-failed`, notification de l'application | Catalogue et DAT (Task 3) ; code Task 6 |
| D12 | Liste d'attente : offre séquentielle de 30 minutes, **non exclusive** ; `appointment.slot-released` | Contrat (Task 3) ; code Task 5 |
| D13 | Clients patients : récapitulatif, « Mes rendez-vous », annulation, déplacement, liste d'attente, notifications, préférences, cache daté | Tasks 7 et 8 |
| D14 | Ajouter au calendrier (`.ics` sans motif ni acte) et partager | Tasks 7 et 8 |
| D15 | Thème de connexion `seneya-pro` : lien `otpauth://` sur écran étroit ; e-mail d'invitation | Sécurité (Task 3) ; code Task 9 |
| D16 | Clés d'accès WebAuthn sans mot de passe ni TOTP (satisfont `mfa_required`), secours mot de passe et TOTP | Sécurité § 2.4, 7, 9 et DAT § 4 (Task 3, **avant** le realm) ; code Task 9 |
| D17 | Gateway : routes `appointments-v1`, `booking-conditions-v1` (anonyme), `waitlist-v1`, `notifications-v1`, `notification-preferences-v1` | Task 5 |
| D18 | Jeu de recette étendu (volet réservation de `Seed`) et `BookingJourneyE2ETests` | Task 10 |
| D19 | Pile, CI et documentation (projet d'intégration de Notification au job `integration`, seuils, `CLAUDE.md`, runbooks, DAT) | DAT (Task 3) ; Task 11 |
| D20 | Matrice de traçabilité complétée | **Livré (Task 1)** |

### Réponses aux points ouverts (utilisateur, 24/12/2026)

| N° | Point | Décision |
| --- | --- | --- |
| 1 | Ancien agrégat `Appointment` (D1) | **Retiré** à cette itération (routes, événements, consommateurs, table) |
| 2 | Paiement en ligne (D5) | **Sur place seul** ; rétention, expiration, acompte et remboursements à l'itération 17 |
| 3 | Nom du patient dans l'agenda (D9) | **« Patient » et code** jusqu'à l'itération 18 ; annulation par l'établissement incluse |
| 4 | Offre de la liste d'attente (D12) | **Non exclusive** (lecture littérale de US-037 c2, **à confirmer à la relecture du plan**) |
| 5 | Clés d'accès (D16) | **Sans mot de passe ni TOTP** (satisfont `mfa_required`), secours mot de passe et TOTP |

## Prérequis du poste

| Prérequis | Pour | Constat au 24/12/2026 |
| --- | --- | --- |
| Docker sous WSL, copie du dépôt hors de `/mnt/c` (par exemple `~/hs-it16`), projet compose distinct | Tests d'intégration (Testcontainers, PostgreSQL 19), pile complète, `Healthy.E2E`, `./mvnw -B verify` (Keycloak) | Présent (constat des itérations précédentes) ; à utiliser à partir de la Task 4 |
| Cluster k3s de recette (un nœud) | Campagne web (web patient, portail pro) | Fourni par l'utilisateur ; reconstruit à la recette |
| **Téléphone Android réel en USB** avec capteur biométrique et **gestionnaire de clés d'accès** (compte Google), `adb`, JDK 21 et charge de travail MAUI | Campagne mobile, clé d'accès (CT-16-030) | À fournir (utilisateur) à la recette |
| **TLS de l'hôte Keycloak de recette reconnu par le téléphone** (autorité de recette installée sur l'appareil) | Clé d'accès sur l'hôte de recette (WebAuthn exige un contexte sécurisé) ; sinon `localhost` par `adb reverse` | À fournir (utilisateur) |
| Mailpit | Lecture des SMS simulés (`<numéro>@sms.seneya.local`) | Présent |

## Validations attendues

| Quand | Validation |
| --- | --- |
| Task 1 | Note, matrice et section du `docs/realisation/README.md` ; référence de base consignée |
| Task 2 | Cahier de recette CT-16-001 à 030 rédigé |
| Task 3 | Clients Angular et Kiota régénérés ; builds `patient-web` et `pro-portal`, `ng lint`, tests Core mobile ; tests unitaires de Gateway, Appointment, Notification et Shared verts (`ContractCoverageTests`, `AnonymousRoutesContractTests`) ; YAML valide ; **contrat validé par l'utilisateur** |
| Tasks 4 et 5 | Point d'arrêt 2 (rendez-vous, réservation, annulation, déplacement, liste d'attente, suspensions, agenda, Gateway ; intégration en une passe sous WSL) |
| Task 6 | Point d'arrêt 3 (Notification ; intégration et pile complète sous WSL) |
| Tasks 7 à 10 | Point d'arrêt 4 (web, mobile, Keycloak, jeu de recette, E2E) |
| Task 11 | Point d'arrêt 5 (documentation, `ci-local.sh`, campagne, revue de fin, PR) |

## Avancement des taches

| Tâche | Statut |
| --- | --- |
| Task 1 : trace de réalisation | Steps 1 à 3 faits |
| Task 2 : cahier de recette | Step 1 fait |
| Task 3 : contrat | Steps 1 à 4 faits ; **Step 5 (point d'arrêt 1) : validation de l'utilisateur en attente** |
| Tasks 4 à 11 | À faire |

## Avancement Task 1 : trace de réalisation de l'itération 16

- **Step 1 : branche.** `iteration/16_reservation` créée depuis `develop` à jour (`git fetch` sans nouveauté) ; référence de base `d5ef9b51b9a87f6e2b1a15fb75aba98dde237028`.
- **Step 2 : note.** Cette note ; section « Iteration 16 - Réservation et notifications » de [docs/realisation/README.md](../README.md) (contrats, décisions D1 à D20, ligne de statut « En cours »).
- **Step 3 : matrice.** Section « Iteration 16 » de [recette/matrice-tracabilite.md](../recette/matrice-tracabilite.md) (D20) : une ligne par critère d'US-031 à US-038, US-045 et US-046, US-040 c1 et US-041 c2 passés à « bout en bout », US-039 c2 (volet secrétariat) et US-042 renvoyés à l'itération 18, US-031 c2 et US-035 c1 et c2 renvoyés à l'itération 17, politiques, événements, isolation, ancien modèle, clés d'accès. Les statuts restent « À faire » ; ils sont renseignés au fil des tâches et à la clôture.

## Avancement Task 2 : cahier de recette

[recette/iteration-16.md](../recette/iteration-16.md) : CT-16-001 à CT-16-030, prérequis (jeu D18, comptes patiente avec personne à charge, praticien, secrétaire, administrateur d'établissement), pas-à-pas des cas manuels (web patient et portail pro sur le cluster k3s ; application Patient et Seneya Pro sur téléphone en USB, section « Campagne mobile » ; SMS lus dans Mailpit), statut « A jouer ». Les identifiants et libellés exacts du jeu D18 et des écrans seront figés avec le code (Tasks 7 à 10) : le cahier les désigne par leur rôle et signale les valeurs « à confirmer ».

## Avancement Task 3 : contrat

### Step 1 : `openapi.yaml`

- **Routes nouvelles (4)** : `getBookingConditions` (`GET /api/v1/booking-conditions`, POL-100, anonyme, `security: []`) ; `listMyWaitlistEntries` (`GET /api/v1/waitlist/mine`, POL-120) ; `leaveWaitlist` (`DELETE /api/v1/waitlist/{entryId}`, POL-150) ; `getWaitlistOffer` (`GET /api/v1/waitlist/offers/{offerId}`, POL-150) ; plus `getMyNotificationPreferences` (`GET /api/v1/notification-preferences/me`, POL-120, même chemin que `updateMyNotificationPreferences`). Toutes avec `operationId`, `x-service`, `x-policy`, `x-abac` ; `Idempotency-Key` sur `bookAppointment`, `rescheduleAppointment` et `joinWaitlist` (déjà posée).
- **Schémas** : `SlotSelection` (nouveau), `BookingInput` (`professionalId`, `siteId`, `actId`, `start`, `slotId` de contrôle, `patientId`, `type`, `paymentMode`, `waitlistOfferId`), `RescheduleInput` (`newSlot` de type `SlotSelection`), `BookingConditions` et `WaitlistOffer` (nouveaux), `Appointment` (+ `bookedByPatientId`, `actLabel`, `professionalDisplayName`, `siteName`, `cancelledBy`, `cancellableFreeUntil`), `WaitlistEntry` (+ `professionalDisplayName`), `NotificationPreferences` (`reminders`, `email` ; `sms` et `push` retirés), `Notification` (+ `kind`, `appointmentId`, `waitlistOfferId`), `Problem` (+ extension `alternatives`, trois créneaux au plus), `Agenda.appointments` (description : sans nom de patient, D9).
- **`listMyAppointments`** : paramètres `scope` (`upcoming` par défaut, `past`) et `patientId`.
- **Codes d'erreur** (documentés dans les descriptions d'opération) : `appointment.slot_unavailable` (409, `alternatives`), `appointment.too_many_upcoming`, `appointment.patient_overlap`, `appointment.not_bookable`, `appointment.payment_mode_unavailable`, `appointment.invalid_transition`, `appointment.offer_expired`, `appointment.offer_taken` (tous 409), `appointment.invalid_slot` (400), `appointment.patient_not_found`, `appointment.not_found`, `appointment.offer_not_found`, `appointment.waitlist_entry_not_found` (404) ; **ajoutés par la Task 3, non fixés par le plan** : `appointment.invalid_query` (400), `appointment.invalid_waitlist_window` (400), `appointment.already_on_waitlist` (409), `notification.not_found` (404), `notification.invalid_preferences` (400).
- `listAvailableSlots` : description mise à jour (fiche non publiée, établissement non réservable : liste vide, REV-15-005).
- Validité : YAML lu par `js-yaml` ; `ContractCoverageTests` d'Appointment, de Notification et de la Gateway verts.

### Step 2 : catalogue

- **§ 4 « Plateforme (itération 16) »** : fiches de `appointment.booked`, `appointment.cancelled.v2`, `appointment.rescheduled.v2` (sans `Reason`), `appointment.slot-released` et `notification.delivery-failed` (aucun téléphone, motif ni texte libre ; `ReasonCode` fermé).
- **§ 6.2** : lignes mises à jour (statut « Spécifié (itération 16) ») ; ligne `appointment.rescheduled.v2` ajoutée ; `appointment.cancelled` (ancien) remplacé par `appointment.cancelled.v2` ; consommateurs nouveaux : Appointment (`patient.dependent-*`, `directory.listing-changed`, suspensions), Notification (`appointment.*`, `directory.establishment-settings-changed`, `directory.site-changed`, `staff.professional-profile-changed`) ; § 6.3 (rappels) mis à jour.
- **Ancien modèle (D1)** : aucun test ne lit le catalogue comme fichier (`PlatformEventContractTests` ne lit que le code, le catalogue n'est cité qu'en commentaire). Les fiches et lignes de § 2.1, 2.2 et § 4 « Appointment » **restent** tant que le code existe et portent une note « Retiré à l'itération 16 (Task 4, D1) » ; la Task 4 les supprime avec le code.

### Step 3 : sécurité et DAT

- **Sécurité** : § 4 (tableau : `getBookingConditions` en POL-100, `listMyWaitlistEntries` et `getMyNotificationPreferences` en POL-120, `leaveWaitlist` et `getWaitlistOffer` en POL-150 ; paragraphe « Précisions de l'itération 16 » : POL-100, 102, 120, 150, 151, 152, isolation D6) ; § 2.4 (**WebAuthn sans mot de passe**, vérification de l'utilisateur requise, clé résidente, identifiant de partie de confiance = hôte de Keycloak, facteur fort qui satisfait `mfa_required`, secours, enrôlement, clients, contexte sécurisé) ; § 7 (audit des clés d'accès) ; § 9 (clé perdue : retrait par le support).
- **DAT** : § 4 (facteurs du realm professionnels, contrat de l'itération 16) ; § 7 (`appointments` complété, `guardianships`, `listings`, `waitlist_entries`, `waitlist_offers` pour Appointment ; `scheduled_notifications`, `notification_preferences`, `app_notifications` pour Notification).

### Step 4 : clients régénérés

- Angular : `npm ci` puis `npm run generate:api` (111 modèles, 13 services) ; fichiers ajoutés : `booking-conditions`, `slot-selection`, `waitlist-offer`, `get-booking-conditions`, `get-waitlist-offer`, `leave-waitlist`, `list-my-waitlist-entries`, `get-my-notification-preferences`.
- Kiota : `pwsh Healthy.Mobile/scripts/generate-api.ps1` ; **le client est sorti en CRLF sous Windows** (tous les fichiers) : **restauré en LF** (`.gitattributes`) par un script Node ; après conversion, 25 fichiers modifiés et les ajouts attendus (`BookingConditions`, `Waitlist/Item|Mine|Offers`, `SlotSelection`, `WaitlistOffer`, `Notification_kind`, `Appointment_cancelledBy`, `GetScopeQueryParameterType`).
- Compilation : `ng build patient-web` et `pro-portal` verts, `ng lint` vert, tests Core mobile verts (le client compile).

### Step 5 : point d'arrêt 1

**Non coché** : validation du contrat par l'utilisateur, avant tout code de service.

## Ecarts au plan et constats de la préparation

- **Test de la Gateway** (`AnonymousRoutesContractTests`) : la route anonyme `getBookingConditions` n'existe pas à la Gateway avant la Task 5 (D17) ; entrée `GET /api/v1/booking-conditions` ajoutée à `NotYetRouted`, avec un commentaire qui la fait retirer par la Task 5. Aucun test n'est affaibli autrement.
- **`npx ng build shared`** : « Project target does not exist » (le projet `shared` est une bibliothèque sans cible `build` dans `angular.json` ; ses tests et son lint tournent). Sa compilation est couverte par les builds de `patient-web` et `pro-portal`.
- **Plan** : le tableau « Points ouverts » avait la ligne 1 avec les colonnes « Alternative » et « Décision » inversées (corrigé par le coordinateur ; la décision reste « retiré »).
- **Task 1 Step 1** : la branche a été créée après la réception du plan commité (`d5ef9b5`) ; `git fetch` sans nouveauté.

## Points à valider au point d'arrêt 1

Choix **non fixés par le plan**, pris au plus près des routes existantes ; à confirmer ou corriger avant le code.

| N° | Point | Choix |
| --- | --- | --- |
| V1 | Chemins des routes nouvelles | `GET /api/v1/waitlist/mine` (à l'image de `appointments/mine`), `DELETE /api/v1/waitlist/{entryId}`, `GET /api/v1/waitlist/offers/{offerId}` (D2), `GET` sur le chemin existant `/api/v1/notification-preferences/me` |
| V2 | Politiques | `listMyWaitlistEntries` et `getMyNotificationPreferences` en POL-120 ; `leaveWaitlist` et `getWaitlistOffer` en POL-150 (D2) ; `getBookingConditions` en POL-100 ; `x-abac` : `self-or-guardian` (liste d'attente), `self` (préférences) ; l'annulation par l'établissement garde POL-152 (`self-or-guardian \| active-establishment`) sans paramètre `X-Establishment-Id` déclaré dans le contrat (il est requis pour un professionnel et décrit dans la description, comme pour `getAppointment`) |
| V3 | `RescheduleInput` | Objet `newSlot` de type `SlotSelection` (mêmes champs que `BookingInput`). **Décision de l'utilisateur (24/12/2026)** : le nouveau créneau est du même praticien, du même acte et d'un site du même établissement ; sinon `400` `appointment.invalid_slot` |
| V4 | Valeurs par défaut | `type` absent : `first` ; `scope` absent : `upcoming` ; `listMyWaitlistEntries` rend un **tableau** non paginé |
| V5 | `getBookingConditions` | `200` avec `professionalId`, `siteId`, `actId`, `actLabel`, `durationMinutes`, `feeXof`, `depositXof`, `paymentModes` (`on_site` seulement), `freeCancellationHours` ; `409` `appointment.not_bookable` quand l'acte n'est pas réservable (au lieu d'un indicateur) |
| V6 | Codes ajoutés | `appointment.invalid_slot`, `appointment.patient_not_found`, `appointment.not_found`, `appointment.offer_not_found`, `appointment.waitlist_entry_not_found`, `appointment.invalid_query`, `appointment.invalid_waitlist_window`, `appointment.already_on_waitlist`, `notification.not_found`, `notification.invalid_preferences` |
| V7 | `Notification` | `kind` : `appointment_confirmed`, `appointment_reminder`, `appointment_cancelled`, `appointment_rescheduled`, `waitlist_offer` ; **`waitlistOfferId` ajouté** (en plus de `appointmentId`, D2) pour ouvrir l'offre depuis l'application |
| V8 | `WaitlistOffer` | Schéma nouveau : `id`, `entryId`, `patientId`, `slot` (`SlotSelection`), `end`, libellés du praticien, du site et de l'acte, `expiresAt` ; `getWaitlistOffer` : `409` `appointment.offer_expired` ou `appointment.offer_taken` plutôt qu'un `200` avec un statut |
| V9 | Noms de classes d'événements | `AppointmentBookedIntegrationEvent`, `AppointmentCancelledV2IntegrationEvent`, `AppointmentRescheduledV2IntegrationEvent`, `SlotReleasedIntegrationEvent`, `NotificationDeliveryFailedIntegrationEvent` (la Task 4 supprime les anciens types de même nom de base) |
| V10 | Champs d'événements ajoutés au plan | `BookedByPatientId` (destinataire du SMS, RG-039, car Notification n'a pas de projection des responsables) dans les trois événements de rendez-vous ; pour `appointment.slot-released` : `RecipientPatientId` (responsable pour une personne à charge) et `ExpiresAt` (échéance de 30 minutes) en plus des champs de D12 ; **`RefundEligible` non ajouté** (aucun paiement avant l'itération 17 ; champ additif à ce moment) ; `appointment.rescheduled.v2` porte `ProfessionalId` et `SiteId` du **nouveau** créneau, `OldStart` et `NewStart` ; `appointment.cancelled.v2` porte `Start` et `CancelledBy` |
| V11 | `reason` d'annulation | **Décision de l'utilisateur (24/12/2026)** : texte libre facultatif (liste fermée recommandée, non retenue), 500 caractères au plus, conservé avec le rendez-vous, lisible par le patient et l'établissement seulement, jamais publié dans un événement, écrit dans un journal ni envoyé par SMS ; le client invite à n'y indiquer aucune information médicale. **Écart assumé** à la règle « données de santé uniquement dans MedicalRecords » (`CLAUDE.md`) : une saisie libre peut en contenir ; risque consigné aux limites restantes |
| V12 | Annulation hors délai gratuit | Toujours possible (RG-036) ; `cancellableFreeUntil` informe le client ; déplacement par le patient seul à cette itération |
| V13 | Tables | `waitlist_entries` et `waitlist_offers` sous RLS **par patient** (aucun `establishment_id` : inscription par praticien) ; `listings` hors RLS (données publiques, exception figée par test) ; `guardianships` sous RLS par patient comme dans Compliance |
| V14 | Politique des clés d'accès | Retrait par le support : action `remove-passkey` du journal d'audit ; événements Keycloak `UPDATE_CREDENTIAL` et `REMOVE_CREDENTIAL` exportés vers la supervision (à vérifier à la Task 9) |

### Décisions de l'utilisateur au point d'arrêt 1 (24/12/2026)

- Contrat validé ; offre de liste d'attente non exclusive confirmée (point ouvert 4).
- V3 : déplacement limité au même praticien, au même acte et à un site du même établissement (`openapi.yaml` : `RescheduleInput`, `rescheduleAppointment`).
- V11 : motif d'annulation en texte libre (`CancellationInput.reason`, `maxLength: 500`), avec les garde-fous ci-dessus ; tests attendus à la Task 4 : motif absent des événements (tests de contrat) et des journaux (`reason` jamais passé au logger).

## Validations de la Task 3

| Commande | Résultat |
| --- | --- |
| `cd Healthy.Web; npm ci; npm run generate:api` | OK (111 modèles) |
| `pwsh Healthy.Mobile/scripts/generate-api.ps1` | OK ; sortie en CRLF restaurée en LF |
| `npx ng build patient-web`, `npx ng build pro-portal`, `npx ng lint` | OK |
| `npx ng build shared` | Sans cible (voir écarts) |
| `dotnet test Healthy.Mobile/tests/Healthy.Mobile.Core.Tests` | 470 réussis |
| `dotnet test` (`Category!=Integration`) : Appointment | 120, 239, 51, 17, 54 réussis |
| idem Notification | 18, 104, 38, 11, 5 réussis |
| idem Shared | 61, 61, 144, 121, 502 réussis |
| idem Gateway | 88 réussis (après l'entrée `NotYetRouted`) ; 1 échec avant, voir écarts |
| `git status --porcelain` | Documents (`openapi.yaml`, catalogue, sécurité, DAT, plan, note, cahier, matrice, README), clients générés, un test de la Gateway |
