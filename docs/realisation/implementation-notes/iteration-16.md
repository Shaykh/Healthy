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
| Task 4 : Appointment, réservation | Steps 1 à 4 faits |
| Task 5 : liste d'attente, suspensions, agenda | Steps 1 à 4 faits ; **Step 5 (point d'arrêt 2) : validation de l'utilisateur en attente** |
| Task 6 : Notification | Steps 1 à 3 faits ; **Step 4 (point d'arrêt 3) : validation de l'utilisateur en attente** |
| Tasks 7 à 11 | À faire |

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

## Avancement Task 4 : Appointment, rendez-vous et réservation

### Livré

- **Shared** : quatre événements (`AppointmentBookedIntegrationEvent`, `AppointmentCancelledV2IntegrationEvent`, `AppointmentRescheduledV2IntegrationEvent`, `SlotReleasedIntegrationEvent`, V10 : `BookedByPatientId` dans les trois premiers) ; les six anciens `Appointment*IntegrationEvent` sont retirés (`git rm`) ; `PlatformEventContractTests`, `EventClassificationRulesTests`, `IntegrationEventConsumerBuilderTests` ajustés.
- **Retrait de l'ancien modèle (D1)** : agrégat, routes `/api/appointments` historiques, commandes, requêtes, DTO, événements de domaine et tests de l'ancien modèle (Appointment) ; six consommateurs de Notification et deux de Billing avec leurs tests, enregistrements DI et files ; fiches « Appointment » retirées du catalogue (§ 2.1, 2.2, 2.3, § 4) et du `README.md`. `legacy-endpoints.txt` ne garde que les trois lignes `/health` (plafond 9 vers 3), `legacy-policies.txt` ne garde que ses commentaires (plafond 5 vers 0).
- **Domaine** : `Appointment` (`Book`, `Cancel`, `Reschedule`, statuts et transitions RG-041), `AppointmentCode`, `BookingErrors` (codes `appointment.*` du contrat), `ListingEntry`, `WaitlistEntry`, `WaitlistOffer`, ports (`IAppointmentRepository`, `IListingRepository`, `IWaitlistRepository`, `IWaitlistOfferGate`, `IGuardianshipDirectory`, `IPatientLock`).
- **Application** : `BookingPlanner` (contrôle du créneau par trois passes de `SlotCalculator`, `alternatives` au plus trois), commandes `BookAppointment`, `CancelAppointment`, `RescheduleAppointment`, requêtes `ListMyAppointments`, `GetAppointment`, `GetBookingConditions`, gestionnaires d'événements de domaine vers l'outbox (`appointment.booked`, `appointment.cancelled.v2`, `appointment.rescheduled.v2`), consommation de `directory.listing-changed` ; `ListAvailableSlots` exige des fiches publiées et des paramètres non suspendus.
- **Infrastructure** : migration `20261224113158_AddBooking` (table `Appointments` refondue sous **deux politiques RLS** : établissement et patient avec responsables, tables `Listings`, `guardianships`, `WaitlistEntries`, `WaitlistOffers`, contrainte d'exclusion `appointments_patient_no_overlap` partielle sur les statuts actifs, colonnes `FreeCancellationHours` et `OnSitePaymentAllowed`) ; verrous consultatifs `PatientLock` et `ProfessionalLock` ; traduction SQLSTATE 23P01 par nom de contrainte (`AppointmentUnitOfWork.Translate`) ; réutilisation de `AddGuardianshipProjection` et `EnablePatientRls(includeGuardians)` de Shared.
- **Api** : `POST /appointments` (`[Idempotent]`, POL-150, 201), `GET /appointments/mine` (POL-120), `GET /appointments/{id}` (POL-151), `POST /appointments/{id}/cancel` et `/reschedule` (POL-152, `[Idempotent]` pour le report), `GET /booking-conditions` (anonyme, POL-100).
- **V3** : un report garde le même praticien, le même acte et un site du même établissement, sinon `400 appointment.invalid_slot`. **V11** : `CancellationInput.reason` est un texte libre de 500 caractères au plus, conservé avec le rendez-vous, jamais dans un événement, un journal ni un SMS (preuves ci-dessous).

### Preuves de tests rouges (commandes et échecs observés)

| Périmètre | Commande | Échec observé avant l'implémentation |
| --- | --- | --- |
| Infrastructure et architecture (modèle, migration, RLS) | `dotnet test Healthy.Appointment/tests/Healthy.Appointment.Infrastructure.Tests` et `...ArchitectureTests` | Compilation impossible : 28 lignes d'erreur par projet (types absents) |
| Api (couverture du contrat) | `dotnet test Healthy.Appointment/tests/Healthy.Appointment.Api.Tests` | `ContractCoverageTests` : 8 lignes périmées dans `legacy-*.txt` |
| Gateway | `dotnet test Healthy.Gateway/Healthy.Gateway.slnx --filter "Category!=Integration"` | 3 échecs sur 90, puis 90 verts |

### Écart de méthode (à lire)

- **La couche Application (et les événements de Shared) ont été écrits avant leurs tests**, contrairement à la consigne « test rouge d'abord ». Pour compenser, chaque règle a été cassée temporairement, l'échec constaté, puis la règle rétablie (`dotnet test tests/Healthy.Appointment.Application.Tests` depuis `Healthy.Appointment/`) :

| Règle cassée | Échecs observés |
| --- | --- |
| Plafond de trois rendez-vous à venir porté à quatre | 1 |
| Contrôle `CanTransition` retiré de l'annulation (`invalid_transition`) | 1 |
| Contrôle `self-or-guardian` retiré de la réservation | 1 |
| Motif d'annulation écrit dans un journal (V11) | 1 |
| V3 : contrôle de l'acte retiré | non détecté d'abord ; tests renforcés (règle offrant les deux actes à 13:00-15:00) puis 1 échec |
| V3 : contrôle du site (même établissement) retiré | non détecté d'abord ; pré-contrôle ajouté dans le gestionnaire (`agenda.GetSiteAsync` sous le contexte de l'établissement du rendez-vous) puis 1 échec |
| V3 : contrôle du praticien retiré | 1 |

Base de référence rétablie : 204 réussis.

### Tests supprimés ou modifiés (justification)

- Supprimés : tous les tests de l'ancien modèle Appointment (agrégat, valeurs, commandes, requêtes, gestionnaires, anciens événements, 120 tests de domaine et 239 d'application avant, voir validations) : ils ne testaient que le modèle retiré (D1). Notification : tests des six consommateurs retirés et `AppointmentCompletedIdempotencyTests` ; Billing : tests des deux consommateurs retirés.
- Modifiés sans affaiblissement : `NotificationSourceEventIdTests`, `NotificationIdempotencyTests` (autres événements sources), `AgendaModelAndMigrationTests` (les tables de la réservation sont exclues de la liste des tables d'agenda), `DependencyInjectionTests`, `GetAgendaQueryHandlerTests`, `ListAvailableSlotsQueryHandlerTests`, `ProjectionConsumersTests`, `RecalculationTriggersTests` (nouveaux paramètres de constructeur), `ProducerExchangeConfigurationTests` (clé `appointment.cancelled.v2`), `ArchitectureTests` (liste blanche `IgnoreQueryFilters`, voir écarts), tests d'intégration existants (jeu `SeedEstablishmentAsync` pose désormais des fiches publiées ; l'authentification de test lit `X-Test-Patient`).

## Avancement Task 5 : Appointment, liste d'attente, suspensions et agenda

### Livré

- **Liste d'attente (D12)** : `POST /waitlist`, `GET /waitlist/mine`, `DELETE /waitlist/{entryId}`, `GET /waitlist/offers/{offerId}` (`getWaitlistOffer`) ; unicité d'une inscription active par patient et praticien ; offres séquentielles de 30 minutes (ordre d'inscription), non exclusives (le créneau reste réservable par un autre jusqu'à la réservation) ; `appointment.slot-released` écrit par l'outbox à la libération ; réservation avec `waitlistOfferId` (`appointment.offer_expired`, `appointment.offer_taken`) ; tâche périodique (`WaitlistOfferHostedService`, `Agenda:WaitlistOffers:Enabled`, `FOR UPDATE SKIP LOCKED`) qui fait échoir les offres et passe au candidat suivant.
- **Suspensions (D10)** : `staff.professional-suspended` et `directory.establishment-suspended` (avec `CancelUpcomingAppointments`) annulent les rendez-vous à venir (`UpcomingAppointmentsCanceller`), le premier par établissement ; la prochaine disponibilité devient vide quand les paramètres sont suspendus.
- **Agenda** : `getAgenda` renvoie les rendez-vous réels ; le refus de blocage (RG-045) liste les identifiants réels.
- **Gateway (D17)** : routes `booking-conditions-v1` (anonyme) et `waitlist-v1` (`appointments-v1` existait) ; entrée `GET /api/v1/booking-conditions` retirée de `NotYetRouted` ; tests ajoutés dans `AnonymousRoutesContractTests`, `AnonymousRateLimitingTests`, `PlatformRoutingTests`. Les routes `notifications-v1` et `notification-preferences-v1` relèvent de la Task 6 et ne sont pas ajoutées.
- **Portée système nommée `app.appointment_system`** (comme `app.patient_system` de Patient) : `IAppointmentSystemAccess.Begin(AppointmentSystemReason)` avec deux motifs fermés (`WaitlistSlotRelease`, `WaitlistOfferTask`), politique `appointment_system_access` sur `WaitlistEntries` et `WaitlistOffers` ; utilisateurs et motifs figés par `BookingArchitectureTests`.

### Tests

- Application : `BookAppointmentCommandHandlerTests`, `CancelAndRescheduleTests` (dont la preuve V11 : une chaîne secrète n'apparaît ni dans les événements, ni dans les journaux, ni dans la réponse), `WaitlistAndSuspensionTests`.
- Infrastructure : `BookingModelAndMigrationTests` (RLS, exceptions figées `Listings` et `guardianships`, migration), `AppointmentSystemAccessTests`.
- Intégration (WSL) : `BookingRlsAndConstraintTests` (test croisé entre **deux établissements et deux patients**, personnes à charge, portée système, contrainte d'exclusion entre établissements et statut annulé) et `BookingApiTests` (CT-16-001 concurrence sur un créneau, 004 cinq réservations concurrentes d'un patient donnent exactement trois créations, 003 chevauchement entre établissements, portée des lectures et `404` hors portée, annulation et motif absent de l'outbox, report, fiche non publiée, offre de liste d'attente jusqu'à l'expiration et au candidat suivant, conditions anonymes).

### Validations des Tasks 4 et 5

| Commande | Résultat |
| --- | --- |
| `dotnet test` (`Category!=Integration`) Appointment | 88, 204, 38, 22, 46 réussis |
| idem Notification | 18, 79, 38, 11, 5 réussis |
| idem Billing | 19, 76, 20, 11, 20 réussis |
| idem Shared | 61, 61, 156, 121, 500 réussis |
| idem Gateway | 90 réussis |
| `dotnet format <slnx> --verify-no-changes` (Appointment, Notification, Billing, Shared, Gateway) | Sans écart (après `dotnet format` sur les nouveaux fichiers d'Appointment) |
| `dotnet build healthy.slnx` | 0 erreur |
| Intégration sous WSL (une passe, `Category=Integration`) | Appointment 51 réussis (3 échecs de la première passe, tous dans mes nouveaux tests : doublon de paramètres au jeu de données, nom de colonne de l'outbox, absence de plage ; corrigés puis 16 tests `Booking` verts) ; Notification 43 ; Billing 45 ; Shared 83 |
| `npm run generate:api` et `generate-api.ps1` | Aucun écart de contenu (seules les fins de ligne de Kiota/Windows diffèrent ; fichiers restaurés en LF) |
| Couverture Appointment (hors migrations) | **90,6 % pour un seuil de 93** (voir blocage) |

### Ecarts et décisions à valider au point d'arrêt 2

1. **V13 : `guardianships` sans RLS** dans Appointment (comme Compliance), pour que les politiques patient des rendez-vous et de la liste d'attente puissent lire les liens de responsabilité sans contexte ; exception figée par `BookingModelAndMigrationTests`. `Listings` hors RLS (projection publique), exception figée de la même façon.
2. **Report par `UPDATE` de la même ligne** `Slots` (`OccupiedSlot.MoveTo`) plutôt qu'insertion puis suppression : l'identifiant du rendez-vous est celui de sa ligne `Slots` (état `booked`) et reste stable après un report.
3. **Liste blanche `IgnoreQueryFilters`** (`AppointmentRepository`, `WaitlistRepository`) dans `ArchitectureTests` : le filtre global (établissement ou patient) ne sait pas exprimer les responsables ; les lectures patient passent par des identifiants explicites, bornées par la RLS.
4. `WaitlistOffer.EstablishmentId` renommé `SlotEstablishmentId` (règle 9.E.1 : une propriété `EstablishmentId` impose `IEstablishmentScoped`) ; les offres n'ont donc pas de RLS d'établissement.
5. Après une course perdue sur un créneau, `slot_unavailable` rend `alternatives` vide (le calcul se fait avant la tentative d'écriture).
6. Une fiche absente vaut « non publiée » (strict) : sans ligne `Listings`, ni créneaux ni réservation.
7. Suspension d'un praticien : les établissements concernés sont trouvés par la vue des plages (au moins une plage de disponibilité) ; un praticien sans plage dans un établissement n'y a de toute façon pas de rendez-vous réservable en ligne, mais un rendez-vous pris par l'établissement sans plage ne serait pas annulé.
8. Le questionnaire de réservation n'est pas traité (hors périmètre de l'itération 16).
9. Sémantique des verrous : `PatientLock` (clé salée) sérialise les réservations d'un patient (RG-035) ; `ProfessionalLock` celles d'un praticien (RG-032) ; la contrainte d'exclusion reste le filet.
10. À vérifier en recette : droits DML de `healthy_app` sur les nouvelles tables (passe WSL verte, donc accordés par les privilèges par défaut du rôle migrateur).

### Blocage et question

- **Couverture d'Appointment : 90,6 % contre un seuil bloquant de 93** (`.github/coverage-thresholds.json`, cliquet à la hausse seulement). Le retrait de l'ancien modèle, très testé, réduit le dénominateur ; le code restant à faible couverture unitaire est l'infrastructure PostgreSQL (`AppointmentRepository`, verrous, portes, tâche horaire, `NextAvailabilityGate`, `WaitlistRepository`), couverte par les tests d'intégration que la mesure du job `backend` ne compte pas (Infrastructure 69 %, Application 96,4 %, Domaine 97,8 %, Api 91,1 %). Le seuil n'a **pas** été modifié. Choix à faire par l'utilisateur : abaisser le seuil à 90 avec une justification datée, ou ajouter des tests unitaires de l'infrastructure avec une base simulée (faible valeur).

## Décisions de l'utilisateur au point d'arrêt 2 (24/12/2026)

Les points 1 à 4, 6 et 8 à 10 des écarts ci-dessus sont acceptés. Les points 5 et 7 sont corrigés, et la couverture est remontée sans toucher à `.github/coverage-thresholds.json` ni exclure de code.

### Point 5 corrigé : `alternatives` après une course perdue (US-031 c1)

- `IBookingPlanner.ListAlternativesAsync` calcule les trois créneaux libres suivants du même acte et du même site, à neuf : règles relues, périodes occupées relues par la vue système (nouvelle connexion, donc après l'échec d'écriture et la validation de la transaction gagnante). `PlanAsync` l'utilise aussi pour le cas « occupé au contrôle ». `BookAppointment` et `RescheduleAppointment` l'appellent dans leur `catch (OccupiedPeriodConflictException)` ; le report exclut sa propre période.
- Preuve rouge : `Given_RaceLostAtSave_When_Booking_Then_SlotUnavailable` renforcé (3 alternatives, croissantes, après le créneau demandé) : `dotnet test tests/Healthy.Appointment.Application.Tests --filter "FullyQualifiedName~RaceLostAtSave"` échoue (« should be 3, but was 0 ») avant la correction ; vert après (205 tests, dont `Given_RaceLostAtSave_When_Rescheduling_...` ajouté). Intégration : le perdant de `Given_OneSlotAndTwoPatients_When_BookingConcurrently_...` doit recevoir exactement 3 alternatives ; vert sous WSL.
- Limite : les règles sont relues par le contexte de la requête (lecture seule après l'échec de l'écriture) ; seules les périodes occupées, seule donnée modifiée par le gagnant, passent par une nouvelle connexion.

### Point 7 corrigé : suspension d'un praticien par les rendez-vous eux-mêmes (D10)

- `IAppointmentRepository.ListEstablishmentsWithUpcomingActiveAsync` retrouve les établissements des rendez-vous actifs à venir du praticien, sous la portée système (motif fermé existant `WaitlistSlotRelease`, aucun motif ajouté ; `BookingArchitectureTests` inchangé et vert). `ProfessionalSuspendedIntegrationEventHandler` n'utilise plus la vue des plages (dépendance `IProfessionalWindowsReader` retirée) ; l'annulation se fait ensuite sous chaque établissement.
- Migration `AddBooking` (non commitée, modifiée sur place) : politique `appointment_system_read ON "Appointments" FOR SELECT USING (current_setting('app.appointment_system', true) = 'on')`. Elle n'autorise que `SELECT` ; elle ne s'ouvre que si l'intercepteur pose `on`, ce qu'il ne fait que sous `IAppointmentSystemAccess.Begin(motif)` (enum fermé et utilisateurs figés par `BookingArchitectureTests`) ; sans portée, le réglage vaut la chaîne vide, y compris pour `healthy_app`.
- Preuves rouges : `Given_Migration_When_ReadingAppointmentsPolicies_Then_TheSystemScopeOnlyReadsThem` échoue (politique absente) avant la migration ; le test unitaire `Given_ProfessionalWithoutAnyAvailabilityRuleLeft_When_Suspended_Then_TheirAppointmentsAreStillCancelled` : la double `FakeAppointmentRepository.ListEstablishmentsWithUpcomingActiveAsync` rendue vide (équivalent du comportement qui ignorait le rendez-vous) fait échouer 2 tests, puis rétablie (206 réussis). Limite de la preuve : le test a été écrit après le correctif de code (compilation sans retour intermédiaire), la preuve rouge est donc obtenue par mutation et non par l'état antérieur.
- Intégration (WSL) : `BookingRlsAndConstraintTests.Given_TheNamedSystemScope_...` prouve que sans la portée ni établissement ni patient aucune ligne n'est lisible, qu'une valeur autre que `on` n'ouvre rien, qu'avec la portée la lecture rend toutes les lignes mais `UPDATE`, `DELETE` et `INSERT` sont refusés ; `BookingApiTests.Given_ABookedAppointmentWhoseRuleWasDeleted_...` : un rendez-vous dont la plage a été supprimée est bien annulé (« establishment ») à la suspension.

### Couverture (filtres de la CI, hors migrations, `check-coverage.sh`)

| Mesure | Lignes couvertes / couvrables | Taux |
| --- | --- | --- |
| Avant (début du point d'arrêt 2) | 2594 / 2863 | 90,6 % |
| Après | 2708 / 2881 | **93,9 %** (seuil 93) |

Tests ajoutés : `BookingRepositoriesTests` (InMemory : dépôts de rendez-vous, liste d'attente, fiches, porte), `AppointmentSystemAccessTests` (portée et intercepteur), `WaitlistOfferHostedServiceTests` (passe, reprise après erreur, arrêt), cas d'échec des contrôleurs (`BookingControllersTests`). `InternalsVisibleTo Healthy.Appointment.Infrastructure.Tests` ajouté au `.csproj` d'Infrastructure pour atteindre `WaitlistOfferGate`. Restent non couverts en unitaire (intégration seulement) : verrous consultatifs (`PatientLock`, `ProfessionalLock`), `NextAvailabilityGate`, `ProfessionalWindowsReader` (vues sans clé, non initialisables en InMemory), traduction d'`AppointmentUnitOfWork`.

### Validations

`dotnet test` Appointment (`Category!=Integration`) vert ; `dotnet format --verify-no-changes` sans écart ; `dotnet build healthy.slnx` 0 erreur ; intégration WSL Appointment : 52 réussis en une passe, puis les 18 tests `Booking` (dont le nouveau test de suspension) après l'ajout de celui-ci ; copie `~/hs-it` supprimée.

## Avancement Task 12 : Keycloak 26.8.4

Montée de correctif de l'image Keycloak (D21), en une fois, commit séparé.

### Constat rouge (Step 1)

- Scan Trivy de l'image **26.8.3** (`quay.io/keycloak/keycloak:26.8.3@sha256:d4b6ba7b…`) avec la commande de `images.yml` (`--scanners vuln --severity CRITICAL,HIGH --ignore-unfixed --exit-code 1`, image Trivy `aquasec/trivy@sha256:8f6bb947…`) : **exit 1, 11 HIGH** (glibc, nss, nspr, nss-softokn, nss-util, nss-sysinit, sqlite-libs : paquets Red Hat 9.9 de la base).
- Digest de 26.8.4 relevé de nouveau (`docker buildx imagetools inspect`) : **`sha256:d6fa62cdbf02f731d58ecc23d26dc90d3696a7bd839d6452189ad19b454bb165`**, identique à celui de D21.
- Notes de version 26.8.4 (release GitHub `keycloak/keycloak`, lues par extraction de page, à recouper avec le guide de migration officiel) : 18 correctifs de sécurité (redirections OIDC, PKCE de `login-actions`, actions requises contournées, jetons après désactivation d'un utilisateur, ACR/LoA, UMA, attributs lus par un mapper de scope, undertow). **SPI, authenticators, API des SPI : aucune mention** ; **WebAuthn : aucune mention** ; **thèmes FreeMarker** : QR code OTP plus grand, retour à la ligne des noms d'IdP, styles de boutons `keycloak.v2`, format de date des codes de récupération ; **import de realm** : correctif d'un échec lorsque des permissions FGAP référencent une organisation, export partiel concurrent corrigé ; aucune section de changements incompatibles ; à surveiller : le correctif du flux OTP accepté en SSO sur mot de passe seul et celui des actions requises (le flux « OTP SMS » est couvert par `SmsOtpFlowIT`).

### Montée (Step 2)

Fichiers : `docker/keycloak/Dockerfile`, `pom.xml` (`keycloak.version`, `keycloak.image`), `KeycloakFixture`, `SendCeilingsIT`, `SimulatorDisabledIT`, `Healthy.Keycloak/README.md` (version, digest abrégé `d6fa62cd…`, tableau des dépendances), `docs/RUNBOOKS.md` (titre, image, ligne 739), `CLAUDE.md` (ligne 32). `git grep` de `26.8.3` et `d4b6ba7b` : ne reste que l'historique (plans, notes, revues et recette des itérations 14 et 16, DAT § « réalisé à l'itération 14 », `planning/README.md`, matrice de traçabilité), non modifié. Fins de ligne CRLF préservées (`perl -pi`, pas de `sed -i`). Vérifiés sans modification : `docker-compose.yml`, manifestes k8s, realms, Dependabot.

### Vérification (Step 3, WSL, copie `~/hs-kc` sans `bin`/`obj`/`target`)

- `./mvnw -B clean verify` : **BUILD SUCCESS**, 45 tests JUnit et 32 tests d'intégration (`SmsOtpFlowIT`, `RealmClaimsIT`, `StaffAdminClientIT`, `PatientAdminClientIT`, `SendCeilingsIT`, `SimulatorDisabledIT`, `TotpLoginPageIT`, `ProfessionalRegistrationIT`), 0 échec.
- `docker build` de `healthy/keycloak:dev` puis scan Trivy (commande de `images.yml`) : **exit 0**.
- `Healthy.Staff` `Category=Integration` : 45 réussis ; `Healthy.Patient` : 92 réussis.
- Écart d'environnement : le JDK 21 du poste WSL n'a que le JRE (pas de `javac`) ; `mvnw` a été lancé avec `JAVA_HOME` du JDK 25 (`--release 21` conservé dans le POM). La CI utilise le JDK 21.
- Pile complète (`up -d --build`, projet compose isolé `hy-kc`, `COMPOSE_PARALLEL_LIMIT=2`) et `E2E__AuthMode=Keycloak` : Keycloak 26.8.4 démarre sans erreur et les parcours d'authentification passent (51 réussis, 4 ignorés) ; **4 échecs, tous étrangers à Keycloak**, causés par les tâches 4 et 5 non commitées : (1) `Gateway_ProxiesToApi_WhenAuthenticated_Returns200Json` sur `/api/appointments/patient/{id}`, (2) `Publish_AppointmentCompleted_InvoiceVisibleViaGateway` et (3) `CrossService_CreatePatient_ThenCreateAppointment_ThenGetAppointmentsByPatient` : ces tests `GatewayE2ETests` appellent les routes `/api/appointments*` retirées à la Task 4 (404) ; (4) `AgendaJourneyE2ETests` (créneaux publics attendus : 8, reçus : 0, reproduit seul) : depuis la Task 4, `ListAvailableSlotsQueryHandler` renvoie une liste vide tant que la fiche du praticien n'est pas publiée dans la projection `listings` (D8) et ne l'attend pas dans le test. À corriger dans les tests E2E (Task 10 ou avant le commit des tâches 4 et 5) ; aucun test n'a été modifié ici.
- Nettoyage WSL : voir le compte rendu (refusé par le mode automatique, à exécuter par l'utilisateur).

## Corrections E2E avant le point d'arrêt 2

### Constat

La passe E2E de la Task 12 (pile complète, `E2E__AuthMode=Keycloak`) donnait 51 réussis, 4 ignorés et 4 échecs, tous causés par les tâches 4 et 5 : trois tests appelaient les routes `/api/appointments*` ou l'événement `appointment.completed` retirés par D1, et `AgendaJourneyE2ETests` attendait 8 créneaux alors que D8 n'en sert aucun tant que la fiche n'est pas publiée dans la projection `listings` (`directory.listing-changed`). Revue de la Task 5 : les motifs de la portée système `app.appointment_system` étaient réutilisés (`WaitlistSlotRelease` pour la suspension d'un praticien).

### Correctifs

- **Helper `ProfessionalPublisher`** (`Healthy.E2E/tests/Healthy.E2E.Tests/ProfessionalPublisher.cs`, nouveau) : la publication d'un praticien par l'API (compte, profil, justificatifs, établissement, site, acte), la création d'une plage, les créneaux publics, l'inscription d'un patient (code SMS, claim `patient_id`) et les attentes bornées (`SeedWait`) sont extraits d'`AgendaJourneyE2ETests` pour être partagés. `SlotsAsync(..., untilNotEmpty: true)` attend, par sondage borné de 90 s, la publication de la fiche (D8) : l'exigence de D8 n'est pas retirée.
- **`AgendaJourneyE2ETests`** : délègue au helper ; la première lecture des 8 créneaux est attendue (`untilNotEmpty: true`) ; la lecture « sans plage » reste immédiate et vide.
- **`GatewayE2ETests`** :
  - `Gateway_ProxiesToApi_WhenAuthenticated_Returns200Json` : la ligne `/api/appointments/patient/{id}` est retirée ; l'équivalent est le nouveau `Gateway_ListMyAppointments_WithAPatientToken_Returns200Json` (`GET /api/v1/appointments/mine`, jeton du realm `patients`, JSON `items` vide pour un patient neuf).
  - `CrossService_CreatePatient_ThenCreateAppointment_ThenGetAppointmentsByPatient` est remplacé par `CrossService_PublishPractitioner_ThenPatientBooksASlot_ThenGetsItInMyAppointments` : praticien publié, plage, attente de la publication de la fiche, patient inscrit, `POST /api/v1/appointments` (`Idempotency-Key`, `paymentMode: on_site`, `slotId` de contrôle lu sur le créneau), puis `GET /api/v1/appointments/mine` contient le rendez-vous. Même intention qu'avant (parcours entre services jusqu'à un rendez-vous lu par le patient), sur le contrat de la plateforme.
  - Helpers `CreateAppointmentAsync` (ancien modèle) supprimé.
- **Test supprimé : `Publish_AppointmentCompleted_InvoiceVisibleViaGateway`.** Il vérifiait que Billing crée une facture brouillon à partir de l'ancien `AppointmentCompletedIntegrationEvent`, supprimé par D1 avec l'ancien agrégat. Le flux n'existe plus et Billing consommera les événements de la plateforme à l'itération 18 : le test de reprise y sera écrit. Aucun équivalent possible aujourd'hui sans code des tâches 6 à 10.
- **Jeu `Seed`** (`AgendaSeedTests`) : les lectures de créneaux dont le résultat doit être non vide attendent la publication de la fiche (`untilNotEmpty`), y compris celle du praticien 7 avant la lecture des prochaines disponibilités. Les tests `Seed` ne lisent aucun rendez-vous. L'assertion « disponible avant » porte maintenant un message qui détaille les lectures en cas d'échec (aucun affaiblissement).
- **Motif système dédié** : `AppointmentSystemReason.ProfessionalSuspension` ajouté (liste figée de `BookingArchitectureTests` : `WaitlistSlotRelease`, `WaitlistOfferTask`, `ProfessionalSuspension`). `ProfessionalSuspendedIntegrationEventHandler` ouvre ce motif pour `ListEstablishmentsWithUpcomingActiveAsync` (documenté dans `IAppointmentRepository`), puis `WaitlistSlotRelease` pour les annulations, qui libèrent des créneaux et créent des offres de liste d'attente.
- `Healthy.E2E/README.md` : liste des tests alignée.

### Tests et preuves des rouges

- Rouge du motif : `BookingArchitectureTests.Given_TheReasonsOfTheSystemScope_When_Listing_Then_TheClosedListIsTheDocumentedOne` (liste attendue avec `ProfessionalSuspension`) échoue (`dotnet test tests/Healthy.Appointment.ArchitectureTests` : 1 échec, 21 réussis) ; les assertions de `WaitlistAndSuspensionTests` (`Opened` contient `ProfessionalSuspension`, deux tests de suspension) ne compilaient pas avant l'ajout du motif ; verts après.
- Les rouges E2E sont ceux de la passe de la Task 12 (4 échecs listés plus haut) ; verts après correction (résultats ci-dessous).

### Résultats

- `dotnet test Healthy.Appointment/Healthy.Appointment.slnx --filter "Category!=Integration"` : 88 + 206 + 47 + 48 + 22 réussis. `dotnet format` sans écart (Appointment, E2E) ; `dotnet build healthy.slnx` : 0 erreur.
- Couverture d'Appointment (WSL, `check-coverage.sh`) : **94 %** pour un seuil de 93 %.
- Intégration d'Appointment (WSL, `Category=Integration`) : 53 réussis.
- Pile complète (projet compose `hs-e2e`, `COMPOSE_PARALLEL_LIMIT=2`, `COMPOSE_BAKE=false`), `E2E__AuthMode=Keycloak` : **54 réussis, 0 échec, 4 ignorés** (les tests `Seed`, désactivés par défaut).
- Catégorie `Seed` (`E2E__SeedEnabled=true`) : première passe 3 réussis, 1 échec (`AgendaSeedTests`, assertion `availableBefore` : un praticien du jeu apparaissait avec une disponibilité antérieure à la plus petite lue, lecture transitoire du recalcul de `next_available_at` après la publication de la fiche, D8) ; seconde passe sur une pile neuve : 2 réussis (`AgendaSeedTests`). Cause non reproduite : intermittence de cohérence à terme, durcie par l'attente de la publication de la fiche du praticien 7 ; résultat de la passe de validation du durcissement ci-dessous.
- Validation du durcissement (même pile, jeu déjà créé donc idempotent) : `Category=Seed` 4 réussis ; `AgendaJourneyE2ETests` et `GatewayE2ETests` : 32 réussis. Pile arrêtée par `down -v` ; aucun conteneur `healthy-*` restant.

### Écarts et points à connaître

- L'échec `Seed` intermittent n'est pas expliqué avec certitude (une seule occurrence, pas de reproduction) : le durcissement est une hypothèse, à surveiller à la recette.
- La route héritée `appointments` (`/api/appointments/{**catch-all}`) de la Gateway (`appsettings`) subsiste ; elle n'est plus servie par Appointment (404) et n'est plus appelée par les tests. Son retrait relève de la Gateway, non traité ici.
- Le patient de l'E2E est inscrit à chaque test par le simulateur de SMS (comme `PatientAccountE2ETests`) ; le test `Gateway_ListMyAppointments_…` et le parcours de réservation créent chacun un patient.

### Route héritée de la Gateway retirée (orchestrateur, 24/12/2026)

La route `appointments` (`/api/appointments/{**catch-all}`) restait dans `Healthy.Gateway/src/Healthy.Gateway/appsettings.json` alors qu'Appointment ne la sert plus (D1). Retirée ; aucune autre référence hors documents ; tests unitaires de la Gateway : 90 réussis.

## Avancement Task 6 : Notification

### Preuves de tests rouges (consignées avant le code)

Méthode : signatures posées avec des corps `NotImplementedException` (aucune logique), tests écrits, puis exécutés.

| Périmètre | Commande | Échecs observés avant le code |
| --- | --- | --- |
| Domaine (échéances, essais, cycle de vie) | `dotnet test Healthy.Notification/tests/Healthy.Notification.Domain.Tests` | 21 sur 39 |
| Application (gabarits, consommateurs, essais, métrique, routes) | `dotnet test Healthy.Notification/tests/Healthy.Notification.Application.Tests` | 55 sur 134 |

Couches suivantes, tests écrits et exécutés avant leur code (preuves par échec de compilation, les types et actions visés n'existant pas) :

| Projet | Commande | Résultat rouge |
|---|---|---|
| Infrastructure | `dotnet test Healthy.Notification/tests/Healthy.Notification.Infrastructure.Tests` | ne compile pas : espace de noms `Healthy.Notification.Infrastructure.Delivery` absent (CS0234) |
| Api | `dotnet test Healthy.Notification/tests/Healthy.Notification.Api.Tests` | ne compile pas : actions `List` et `MarkRead` et `NotificationPreferencesController` absents (6 erreurs) |
| Gateway | `dotnet test Healthy.Gateway/tests/Healthy.Gateway.Tests` | 1 échec sur 91 (route `notification-preferences-v1` absente) |
| Intégration | `dotnet build Healthy.Notification/tests/Healthy.Notification.IntegrationTests` | ne compile pas : `DbSet` des nouvelles tables et `ScheduledNotificationRepository` absents |

### Livré (Steps 1 à 3)

- **Consommateurs idempotents** de `appointment.booked`, `appointment.cancelled.v2`, `appointment.rescheduled.v2`, `appointment.slot-released`, et projections de `directory.establishment-settings-changed` (rappels), `directory.site-changed` (nom du site), `staff.professional-profile-changed` (nom affiché seul).
- **Destinataire** : `BookedByPatientId` (RG-039), `RecipientPatientId` pour une offre ; téléphone lu dans `patient_contacts`.
- **SMS** : cinq gabarits (version 2), ASCII, 160 caractères au plus, sans motif, spécialité ni acte ; les noms sont raccourcis (le site d'abord, jusqu'à six caractères).
- **Envois planifiés** (`ScheduledNotifications`) : rappels selon les `reminders` en vigueur à la réservation, envoi immédiat des autres SMS, tâche périodique (15 s, `FOR UPDATE SKIP LOCKED`, `Notification:Delivery:Enabled`), préférence `reminders` lue à l'envoi, horloge injectée (`TimeProvider`).
- **Échec** : trois essais (attentes 1 min puis 5 min, `Notification:Delivery:RetryDelays`), puis `notification.delivery-failed` par l'outbox (code fermé, sans téléphone) et compteur `notification.delivery.failed` (instrument `Healthy.Notification`). Simulateur en échec : `Sms:FailureMode` (`none`, `provider_error`, `timeout`, `invalid_recipient`), variable de pile `HEALTHY_SMS_FAILURE_MODE`, refusé en Production.
- **Routes** `listMyNotifications`, `markNotificationRead`, `getMyNotificationPreferences`, `updateMyNotificationPreferences` ; route Gateway `notification-preferences-v1`.
- **Migration** `AddAppointmentNotifications` : RLS patient sur `AppNotifications` et `NotificationPreferences`, RLS établissement sur `ReminderSettings`, table `OutboxMessages`.
- **Configuration** : `Notification:PatientWebBaseUrl` (compose : `HEALTHY_PATIENT_WEB_BASE_URL`, défaut `http://localhost:4201` ; k3s de recette : `https://patient.recette.seneya.local`).
- **E2E** : la réservation de bout en bout vérifie le SMS dans Mailpit et la notification de l'application.

### Retraits et tests modifiés

| Élément | Justification |
|---|---|
| Routes `GET /api/notifications`, `GET /api/notifications/{id}`, `PATCH /api/notifications/{id}/read`, route Gateway historique `notifications`, requêtes, commande, DTO et mapping associés | Remplacées par les routes du contrat (POL-102) ; listes figées réduites (routes : 4 à 3, politiques : 2 à 0) |
| `GetNotificationsQueryHandlerTests`, `NotificationsAuthorizationTests`, anciens scénarios de `NotificationsApiTests` et `NotificationsControllerTests` | Testaient les routes retirées ; remplacés par les tests des nouvelles routes (droits, portée, pagination) |
| `NotificationApiHost` (intégration) | Plus utilisé ; remplacé par `NotificationPatientApiHost` |
| `INotificationRepository` réduit à `AddAsync` ; `NotificationRepositoryTests` relit par le `DbContext` | Plus aucun lecteur |
| `DependencyInjectionTests` | Nouveaux types et dépendances |
| `PlatformEventContractTests` (41 à 42 fiches), `EventClassificationRulesTests` (51 à 52 événements) | Ajout de `notification.delivery-failed` (extension) |
| `GatewayE2ETests` (`/api/notifications?targetId=...` devient `/api/v1/notifications`) | Route retirée |

### Points à valider au point d'arrêt 3

1. **Ancien agrégat `Notification` conservé** avec les consommateurs `patient.created` et `billing.invoice.created` (le catalogue désigne Notification comme consommateur) : ces lignes sont écrites mais ne sont plus lisibles par l'API.
2. Compte sans claim `patient_id` : liste vide, `404` au marquage, `403` aux préférences.
3. Tous les SMS de rendez-vous passent par `ScheduledNotifications` (statuts `scheduled`, `sent`, `cancelled`, `failed`) ; colonnes ajoutées au DAT § 7 (code, praticien, site, début, échéance d'offre, prochain essai) ; table sans RLS (tâche système).
4. Tables hors DAT : `AppointmentSchedules` (ordre des événements, rappels de la réservation), `ReminderSettings`, `DisplayNames`.
5. Réservation reçue après l'annulation : rien n'est envoyé ; déplacement plus ancien que l'état connu : ignoré ; un déplacement annule les envois en attente, confirmation comprise.
6. Contact absent : essai en échec (`invalid_recipient`) ; compte purgé : envoi annulé ; aucun message dans l'application si le SMS n'est pas parti.
7. Seuls les SMS de rendez-vous et d'offre créent une notification dans l'application (le contrat énumère cinq natures) ; titres en français posés par le service.
8. **Confidentialité** : `AppNotifications` et préférences **ne sont pas supprimées** à `patient.account-deleted` (non spécifié) ; à trancher.
9. Le nom public d'un site peut à lui seul évoquer une spécialité ; le lien d'offre n'est jamais coupé (l'URL de base doit rester courte), et le SMS d'offre porte la date sans l'année.
10. La préférence `email` est enregistrée sans effet (D11) ; le paramètre `fields` de `listMyNotifications` n'a pas d'effet.
11. Rappel déjà passé à la planification : non créé ; rendez-vous commencé : non envoyé.
12. Documentation d'exploitation (`RUNBOOKS`, « Simulateur SMS en mode échec ») : à écrire à la Task 11.

### Validations (Task 6, 24/12/2026)

| Validation | Résultat |
|---|---|
| Tests unitaires Notification | Domain 39, Application 130, Infrastructure 57, Api 11, Architecture 11 : 0 échec |
| Tests unitaires Gateway et Shared (`Category!=Integration`) | Gateway 91, Shared 902 : 0 échec |
| `dotnet format --verify-no-changes` (Notification, Gateway, Shared, E2E), `dotnet build healthy.slnx` | sans écart, 0 erreur |
| Couverture de lignes de Notification | 91,6 % (seuil 83) |
| Clients Angular et Kiota régénérés | aucun changement de contenu |
| Intégration sous WSL (`Category=Integration`) | Notification 33, Appointment 53 : 0 échec |
| Pile complète (projet `hs-it16`), `E2E__AuthMode=Keycloak` | 54 réussis, 0 échec, 4 ignorés (`Seed`) ; puis `Seed` (`E2E__SeedEnabled=true`) : 4 réussis ; `down -v` |

Première passe d'intégration : quatre échecs, tous dans les nouveaux tests (migration exécutée sous `healthy_app`, rôle `patient` absent du jeton de test, rejeu simulé par un second événement et non par le même) ; tests corrigés, aucun code de production modifié pour cette raison.

## Décisions de l'utilisateur au point d'arrêt 3 (24/12/2026)

| Point | Décision |
|---|---|
| 1 | Accepté. **Dette** : l'ancien agrégat `Notification` et ses consommateurs `patient.created` et `billing.invoice.created` écrivent des lignes illisibles ; à solder avec la reprise de Billing à l'itération 18. |
| 2 | **Purge à la suppression du compte** (correctif ci-dessous). |
| 3, 4, 6, 7 | Acceptés. |
| 5 | Accepté. **Limite** : le nom public du site reste dans le SMS et peut évoquer une spécialité ; c'est une information publique de l'établissement, et le SMS est adressé au patient ou à son responsable. |

**Purge** : à la réception de `patient.account-deleted`, `PatientAccountDeletedIntegrationEventHandler` supprime, sous la portée RLS du patient, ses notifications de l'application, ses préférences et les envois `scheduled` de `ScheduledNotifications` qui lui sont adressés (comme responsable d'une personne à charge aussi), dans la même écriture que la purge du contact. Le SMS de confirmation de suppression reste envoyé. Au rejeu, le reliquat éventuel est supprimé. Aucun contrat ni migration modifié.

Limites : les lignes d'envois déjà traités (`sent`, `cancelled`, `failed`), qui ne portent que des identifiants et un code de rendez-vous, sont conservées ; un envoi en cours de traitement au moment exact de la suppression peut encore créer une notification ; sans contact projeté et sans SMS envoyé, le message est repris puis placé en file morte sans purge (comportement existant).

Tests rouges constatés avant le correctif : `AccountDeletionPurgeTests` (1 échec sur 131) et `AppointmentConsumersTests.Given_Account_When_Deleted_...` sous WSL (1 échec sur 34). Les tests existants du consommateur reçoivent les nouvelles dépendances simulées, sans changement d'assertion.

Validations après correctif : unitaires Notification 249 (39, 131, 57, 11, 11), 0 échec ; `dotnet format --verify-no-changes` sans écart ; intégration Notification seule sous WSL : 34 réussis, 0 échec (dont le nouveau test de purge, deux livraisons de l'événement). Pile complète non rejouée (décision).

