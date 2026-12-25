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
| Task 3 : contrat | Steps 1 à 4 faits ; Step 5 : décisions au point d'arrêt 1 |
| Task 4 : Appointment, réservation | Steps 1 à 4 faits |
| Task 5 : liste d'attente, suspensions, agenda | Steps 1 à 4 faits ; Step 5 : décisions au point d'arrêt 2 |
| Task 6 : Notification | Steps 1 à 3 faits ; Step 4 : décisions au point d'arrêt 3 |
| Tasks 7 à 10 | Faites (Step 3 de la Task 9 joué sur téléphone le 24/12/2026) ; décisions au point d'arrêt 4 |
| Task 11 : documentation et clôture | Step 1 (documentation) fait ; campagne, CI, revue de fin et PR à faire |
| Task 12 : Keycloak 26.8.4 | Steps 1 à 3 faits |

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

## Avancement Task 7 : web patient et portail pro (D9, D13, D14)

Réalisée avec l'assistance d'une IA (Claude Code) ; à relire. Seul `Healthy.Web/` est modifié.

**Livré, web patient**

- Fiche praticien : conditions de réservation après le choix du créneau, lien vers le récapitulatif, invitation à se connecter, « Réservation en ligne bientôt disponible » si l'établissement n'est pas réservable, inscription en liste d'attente quand aucun créneau n'est libre.
- `/rendez-vous/reserver` et `/rendez-vous/offre/:offerId` : récapitulatif, confirmation, `Idempotency-Key` par intention, créneau pris avec alternatives, messages par code.
- `/rendez-vous` et `/rendez-vous/:id` : à venir puis passés par personne, filtre, pagination, annulation (avertissement du délai, motif de 500 caractères au plus sans information médicale), déplacement, `.ics`, partage du lien de la fiche, liste d'attente avec retrait.
- `/notifications` et `/preferences`.
- Retour au choix après la connexion et la fin d'inscription.

**Livré, portail pro**

- Agenda jour et semaine : bouton « Détail » sur chaque rendez-vous, panneau avec `AppointmentCard`, « Patient » et code, sans nom.
- Vue mois : décompte par statut (icône, nombre, mot, couleur), en plus du total existant.
- Annulation par l'établissement (rôles de POL-152, rendez-vous confirmé et à venir), avec confirmation.
- Refus d'un blocage : chaque rendez-vous listé mène à `/agenda?date=…&appointment=…`.

**Partagé** : `AppointmentCard`, présentation des statuts, `abidjanDateLong`, `problemExtension` et `problemCode`, messages `errors.appointment.*`, `errors.notification.*`, `errors.idempotency.in_progress`.

**Tests rouges avant le code** (`npx ng test <projet> --watch=false`)

| Projet | Rouge | Vert |
|---|---|---|
| shared (carte, agenda, date) | 8 échecs, 333 réussis | 341 |
| shared (`problem.util`) | 2 échecs, 345 réussis | 347 |
| patient-web (écrans) | 63 échecs sur 445, puis 80 sur 461 après les tests de fiche, menu, garde et routes | 475 |
| pro-portal | compilation en échec (`canCancel`, textes absents), puis 16 échecs, 406 réussis avec des bouchons | 425 |

Les tests ajoutés ensuite pour compléter la couverture ont été écrits après le code. L'un d'eux a révélé un défaut (échec de lecture des proches présenté comme une inscription incomplète sur la liste d'attente), corrigé.

**Tests existants modifiés** (aucun supprimé sans remplacement, aucun affaibli)

- Fiche praticien : le test « Réservation disponible prochainement » est remplacé par les tests des conditions, du lien, du visiteur, du non réservable, de l'échec et de la liste d'attente.
- Menu, fil d'Ariane et routes du web patient : trois liens et six libellés ajoutés (le nombre de liens attendu passe de 4 à 7 ; un test du menu est renommé).
- Agenda, blocages, portée de l'agenda, garde d'inscription, consentements, `agenda-day`, `abidjan-time` : ajouts, et fournisseurs de test complétés (`ActivatedRoute`, `ConfirmService`, routeur).

**Validations**

- `npx ng lint` : quatre projets sans erreur.
- Couverture (instructions / branches / fonctions / lignes) : shared 99,2 / 94,53 / 97,82 / 99,3 ; patient-web 99,73 / 100 / 99,21 / 99,71 ; pro-portal 99,66 / 100 / 99,04 / 99,62. Aucun seuil modifié, aucun code exclu.
- `npx ng build` patient-web, pro-portal, backoffice : réussis.
- `check-hardcoded-colors.sh` et `check-web-favicon.sh` : réussis.
- Non fait : essai dans un navigateur contre la pile réelle, contrôle manuel clavier, lecteur d'écran et largeurs téléphone et tablette (à porter au cahier de recette).

**Points à valider**

1. L'adresse de retour après l'inscription est gardée en `sessionStorage` (ajout non prévu au plan).
2. La clé d'idempotence est renouvelée après un refus 4xx définitif (le serveur rejoue la réponse) ; elle est gardée après une coupure, un 5xx ou `idempotency.in_progress`.
3. Le type de rendez-vous n'est pas demandé (valeur par défaut du serveur).
4. La liste d'attente est proposée quand la fenêtre affichée n'a aucun créneau, pas tout l'horizon.
5. Aucun lieu réservable : message « bientôt disponible », sans liste d'attente.
6. La fin de la fenêtre d'attente envoyée est le début du jour qui suit le dernier jour choisi.
7. `.ics` : titre traduit (« Seneya appointment » en anglais), description avec le praticien, lieu avec site et adresse.
8. La préférence email est affichée avec la mention qu'elle n'a pas encore d'effet.
9. Retrait d'un consentement : aucun blocage à la Task 7, ni à l'écran ni au serveur ; corrigé après la revue 2 (REV-16-021).
10. `errors.idempotency.in_progress` ajouté (code transverse, hors liste des codes du domaine).
11. Portail pro : l'annulation n'est pas proposée pour un rendez-vous passé ; l'administrateur ne l'a pas (POL-152).
12. Portail pro : la vue mois garde le total et ajoute le détail par statut.
13. Clé `directory.professional.bookingSoon` supprimée (plus utilisée).

**Contrôle de l'orchestrateur (24/12/2026)** : note, liste des fichiers, fins de ligne, lignes de tests retirées et stockage de session relus ; les suites, le lint et les builds n'ont pas été relancés. Limite : après une réservation interrompue, `sessionStorage` garde des identifiants (créneau, acte, patient) jusqu'à la fermeture de l'onglet, déconnexion comprise ; à examiner à la revue de fin d'itération.

## Avancement Task 8 : applications mobiles (D9, D13, D14)

### Livré

- **Patient** : récapitulatif et confirmation (patient ou proche, praticien, lieu, heure d'Abidjan, prix, paiement sur place, conditions d'annulation), « créneau pris » avec alternatives, connexion sans perdre le choix ; « Mes rendez-vous » (à venir, passés, par personne), détail, annulation en deux temps avec avertissement et motif facultatif (500 caractères, sans information médicale), déplacement (même praticien, même acte, même établissement), cache hors connexion daté, liste d'attente (inscription, liste, retrait, offre), notifications, préférences, fichier iCalendar, partage de la fiche praticien. La mention « Réservation disponible prochainement » est supprimée.
- **Seneya Pro** : rendez-vous dans l'agenda (statut par couleur, icône et mot ; « Patient » et code, acte ; jamais de nom), en lecture seule. Le cache daté ne garde ni l'acte ni le motif.
- **Partagé** : `AppointmentCardView` dans `Healthy.Mobile.UI`.

### Preuves

- ViewModels : tests écrits avant le code, rouges à la compilation (14 erreurs au premier passage : types absents), puis verts.
- Règles XAML : `dotnet test Healthy.Mobile/tests/Healthy.Mobile.ArchitectureTests` rouge avant les pages (22 échecs sur 65), puis vert.
- Agenda Pro : rouge avant le code (compilation côté Core, 1 échec sur 66 côté architecture).
- **Écart de méthode** : pour le premier lot (services Core : API, clés, cache, iCalendar, notifications), le code a précédé les tests. La preuve a été obtenue ensuite par mutation.

| Règle | Mutation | Échecs |
|---|---|---|
| Clé conservée après une coupure | nouvelle clé à chaque appel | 9 |
| Clé renouvelée quand le choix change | même clé pour toute intention | 2 |
| Cache sans acte ni motif | champs `ActLabel` et `Reason` ajoutés au cache | 1 |
| Cache propre au compte | contrôle du propriétaire retiré | 2 |
| Cache vidé avec la session | effacement retiré | 2 |
| Cache vidé à la déconnexion et à la suppression du compte | abonnement à `SessionCleared` retiré | 2 |
| iCalendar sans acte ni motif | acte ajouté au fichier | 1 |
| iCalendar échappé et replié | échappement et repliage retirés | 2 |
| Alternatives du créneau pris | alternatives ignorées | 1 |

### Tests existants modifiés

- `SlotPickerViewModelTests` : les assertions sur « Réservation disponible prochainement » sont retirées (US-031 : le choix d'un créneau ouvre désormais le récapitulatif) et deux tests renommés ; la clé `slots.booking_coming_soon` est supprimée de `CoreStrings`. Aucun test supprimé.

- **Test instable corrigé** : `Given_ACachedAppointment_When_Serialized_Then_NoActNoReasonNoAmount` cherchait « Fee » dans tout le JSON, or un identifiant aléatoire peut contenir `fee`. Reproduit avec un identifiant fixe ; il contrôle désormais les noms des champs et échoue toujours si l'acte est ajouté au cache (mutation).

### Points à valider

1. Le cache local garde le prénom de la personne et le code du rendez-vous (nécessaires pour « par personne » hors connexion).
2. L'inscription en liste d'attente ne propose qu'une date limite (pas de date de début).
3. Les listes sont lues sur une page (100 rendez-vous, 50 notifications), sans pagination à l'écran.
4. Titre du fichier de calendrier traduit (« Rendez-vous Seneya » / « Seneya appointment »).
5. Les titres et textes des notifications du serveur sont en français seulement.
6. La préférence `email`, sans effet à ce jour, n'est pas montrée dans l'application Patient (décision du 24/12/2026) ; la valeur lue du serveur est renvoyée telle quelle à l'enregistrement, vraie comme fausse. Rouge observé : 1 échec sur 68 (architecture) ; valeur forcée à `true` par mutation : 1 échec.
7. Appareil déverrouillé sans serveur : un bouton « Mes rendez-vous (hors connexion) » ouvre le cache.
8. Une nouvelle connexion vide aussi le cache (ce peut être un autre compte).
9. L'écran de compte ne redirige vers l'inscription que s'il est affiché (évite une double navigation depuis le récapitulatif).
10. **Copie hors connexion et changements faits dans l'application** (corrigé). Après un succès confirmé par le serveur (réservation, offre acceptée, déplacement, annulation), la copie est mise à jour avec sa réponse ; la date de la dernière lecture est conservée, car les autres entrées n'ont pas été relues. Un échec ou une issue inconnue (coupure, 5xx) la laisse inchangée ; rien n'est écrit si le compte a changé pendant la demande. Toujours ni acte ni motif. Rouge observé : 4 échecs sur 588 ; contrôle du compte retiré par mutation : 1 échec. Limites : un changement fait ailleurs (établissement, web) n'est visible qu'à la lecture suivante, d'où la date affichée ; une issue inconnue peut avoir été appliquée par le serveur sans que la copie le sache ; sans lecture préalable de « Mes rendez-vous », la copie ne contient que le rendez-vous modifié ; une lecture de la liste lancée avant une modification et terminée après elle pourrait réécrire l'ancien état (cas étroit, non testé).

### Chiffrement du cache des rendez-vous (décision de l'utilisateur, 24/12/2026)

Demande : chiffrer si le coût est faible, le stockage en clair étant sinon accepté. **Réalisé** : `SecureStorage` (Keystore Android, Keychain iOS) derrière `ISecureValueStore` dans Core, implémenté par `SecureStorageValueStore` dans `Healthy.Mobile.UI`. `IAppointmentCache` devient asynchrone ; aucune dépendance nouvelle, aucune cryptographie maison, pas de migration (cache jamais livré). Les écritures passent une à une et l'effacement (déconnexion, suppression du compte, nouvelle connexion) l'emporte sur toute écriture demandée avant lui. Une valeur illisible est effacée et traitée comme absente ; une écriture en échec efface aussi la copie, pour ne pas laisser un horaire périmé. Annuaire et agenda Pro inchangés. Rouge observé : 6 échecs sur 594 dans Core et 1 échec sur 67 en architecture. Limite : le comportement réel du Keystore (clé perdue, réinstallation, temps d'écriture) reste à vérifier sur téléphone.

### À vérifier sur téléphone seulement

Rendu et navigation des nouveaux écrans, connexion depuis le récapitulatif, lecture par TalkBack, ouverture du fichier `.ics` (application de calendrier, repli sur le partage), mode avion (cache, refus d'annuler), agenda Pro avec des rendez-vous.

### Validations

| Commande | Résultat |
|---|---|
| `dotnet test Healthy.Mobile/tests/Healthy.Mobile.Core.Tests` | 596 réussis (470 au départ) |
| `dotnet test Healthy.Mobile/tests/Healthy.Mobile.ArchitectureTests` | 68 réussis (43 au départ) |
| Couverture `Mobile.Core` | 98,3 % (seuil 98, inchangé ; lue dans `Summary.json`, `jq` absent du poste) |
| `dotnet build` Patient puis Pro, `-f net10.0-android -c Release -m:1 -nodeReuse:false` | 0 erreur ; avertissements NU1608 de versions de paquets |
| Contrôle de trafic en clair du job `mobile` (`aapt2`, `unzip -l`) | aucun `network_security_config` ni `usesCleartextTraffic` sur les deux APK |
| Taille des APK | Patient 49 341 803 octets (49,3 Mo, au-dessus du budget de 40 Mo, avertissement seulement ; 48,8 Mo à l'itération 15) ; Pro 33 546 315 octets (33,5 Mo, non reconstruit après le chiffrement du cache) |
| `dotnet format Healthy.Mobile/Healthy.Mobile.slnx --verify-no-changes` | code de sortie 0 |

Un premier essai de build sans `-m:1` avait été lancé avant la consigne de ressources ; il a été arrêté (tâche de fond propre à la Task 8).

**Contrôle de l'orchestrateur (24/12/2026)** : note, liste des fichiers, fins de ligne, tests modifiés et cache relus ; suites et builds non relancés.

## Avancement Task 9 : TOTP sur téléphone et clés d'accès (D15, D16)

### Faille existante : second facteur évité par la réinitialisation

- **Constat** (avant tout changement de realm) : au realm `professionals`, « mot de passe oublié » évitait le second facteur d'un compte `mfa_required`.
- **Preuve** : `ResetPasswordMfaIT` sur le code d'alors (`./mvnw verify -Dit.test=ResetPasswordMfaIT`, image 26.8.4, WSL) : 2 tests, 2 échecs. (1) Compte `mfa_required` sans TOTP : après le nouveau mot de passe, redirection directe vers l'application avec un code d'autorisation. (2) Compte `mfa_required` avec TOTP : la page proposait d'enrôler un **nouveau** TOTP (« Vous devez configurer l'authentification par mobile »), sans présenter l'ancien.
- **Cause** : le flux `reset credentials` par défaut de Keycloak ne passe pas par `pro-browser` ; son étape `reset-otp` remplace le TOTP.
- **Exposition** : piles locales et cluster de recette (données fictives). Il fallait l'accès à la messagerie du compte.
- **Correctif** (décision de l'utilisateur du 24/12/2026, « exiger le TOTP ») : flux `pro-reset-credentials` du seul realm `professionals`, sans `reset-otp` ; TOTP existant exigé avant le nouveau mot de passe ; compte `mfa_required` sans TOTP : enrôlement avant toute session ; compte facultatif avec TOTP : traité comme par `pro-browser`. Pas de codes de récupération.
- **Limite acceptée** : un compte jamais enrôlé enregistre son TOTP avec son mot de passe seul (ou après réinitialisation par la messagerie), comme à la première connexion.
- **Fichiers du correctif** (commit séparé possible, sauf le realm et le README, partagés avec D16) : `docker/keycloak/realm-professionals.json` (`resetCredentialsFlow`, flux `pro-reset-*`), son équivalent de recette, `ResetPasswordMfaIT`, `MfaTestSupport`, `ProRealmConfigurationIT` (une assertion), `docs/RUNBOOKS.md`, `docs/cadrage/HEALTHY-Securite.md` § 2.4 et § 9, `Healthy.Keycloak/README.md`.

### Seconde faille existante : session ouverte avant l'attribution de `mfa_required`

- **Constat** : un professionnel connecté par mot de passe seul qui devenait `establishment_admin` gardait sa session (jusqu'à 12 h) sans jamais présenter de second facteur ; Staff posait le rôle sans fermer les sessions.
- **Preuve initiale** (avant correctif) : `SecondFactorPathsIT`, session ouverte par mot de passe puis rôle `mfa_required` attribué : la demande d'autorisation suivante redirigeait avec un code, sans demande d'OTP (échec du test). Tests Staff écrits avant le code : 3 échecs, 20 réussites.
- **Cause** : le rôle n'est évalué qu'à l'authentification ; une session existante n'est pas réévaluée.
- **Exposition** : piles locales et recette, données fictives.
- **Correctif** (décision de l'utilisateur du 24/12/2026, « fermer les sessions ») : `KeycloakProfessionalIdentityAdmin.SetMfaRequiredAsync`, sur le seul passage non requis vers requis : marqueur `mfa_logout_pending`, attribution du rôle, `POST users/{id}/logout`, retrait du marqueur. Verrou par utilisateur. Une fermeture échouée laisse le marqueur et est reprise au rejeu, rôle déjà présent. Aucune migration, aucun droit nouveau pour `healthy-staff-admin`. Simulateur : compteur `SessionLogouts`.
- **Marqueur** : déclaré au profil utilisateur du realm, lecture et écriture réservées à l'administration (export de recette régénéré compris), absent des jetons ; `StaffLogoutMarkerIT` : l'Account API ne peut pas l'écrire, une réécriture par le titulaire conserve la valeur posée par l'administration.
- **Test modifié, justification** : le scénario de `SecondFactorPathsIT` devient « session par mot de passe, rôle attribué, sessions fermées avec le client `healthy-staff-admin` : la reconnexion exige le TOTP et le jeton de rafraîchissement est refusé ». Keycloak seul ne ferme pas les sessions : la garantie se lit avec les tests de Staff (`KeycloakProfessionalIdentityAdminTests`), qui prouvent que Staff le fait.
- **Jetons hors ligne** : le realm `professionals` n'en délivre pas (`offline_access` absent des clients, `RealmClaimsIT`) ; rien d'autre à fermer.
- **Limite** : un jeton d'accès déjà émis reste valable au plus 5 minutes.
- **Fichiers du correctif** : `IProfessionalIdentityAdmin.cs`, `KeycloakProfessionalIdentityAdmin.cs`, `SimulatorProfessionalIdentityAdmin.cs`, les deux fichiers de tests Staff, `StaffLogoutMarkerIT`, `SecondFactorPathsIT` ; partagés avec D16 : realm (attribut `mfa_logout_pending`) et son export de recette, `ProRealmConfigurationIT`, `Healthy.Keycloak/README.md`, `HEALTHY-Securite.md` (§ 2.4, § 9).

### Effet sur le portail pro (lecture du code seulement, `Healthy.Web/` non modifié)

Le correctif déconnecte la personne dans deux parcours : invitation acceptée avec le rôle `establishment_admin`, et **création d'un établissement** (le créateur devient administrateur). Les autres rôles ne sont pas concernés, ni une personne déjà `mfa_required`.

- Staff écrit le claim `establishments` avant de fermer les sessions. En pratique, le premier renouvellement du jeton précède la synchronisation et les suivants échouent : le portail attend 30 s puis affiche « … rechargez la page » (`invitation.component.ts`, `establishment.component.ts`). Si un renouvellement tombe entre les deux écritures, l'écran paraît réussir puis les appels échouent en 401 sous 5 minutes.
- Aucun écran ne signale la déconnexion (`AuthService` ne traite pas l'échec de renouvellement). Au rechargement : connexion, enrôlement TOTP, retour à la même adresse.
- Invitation : la page recharge une invitation déjà acceptée et affiche encore « Accepter » ; un clic donne l'erreur `staff.invitation_not_pending`. Pas de blocage (le menu reste utilisable), mais un écran en erreur.
- **À corriger côté web (hors de cette tâche)** : renvoyer à la connexion quand le renouvellement échoue ; traiter une invitation au statut `active`.

### Livré

- **Thème `seneya-pro`** (parent `keycloak.v2`, `fr` et `en`) : jetons et polices copiés de `Healthy.DesignSystem` à la construction (`pom.xml`, `Dockerfile`), surcharge CSS par rôles `--hy-color-*` seulement ; page TOTP : sur écran de moins de 768 px, bouton `otpauth://` (émetteur `Seneya Pro`, algorithme, chiffres et période du realm) et clé de secours ; QR code inchangé sur ordinateur.
- **E-mail d'invitation** : parcours nominal (portail pro sur ordinateur, QR code scanné par le téléphone) ; version des gabarits 1 vers 2.
- **Clés d'accès** : politique sans mot de passe (vérification de l'utilisateur requise, clé résidente, RP `localhost`, `auth.recette.seneya.local` en recette) ; `pro-browser` : TOTP exigé seulement si la connexion n'a **pas utilisé** de clé d'accès (`conditional-credential`, sur les identifiants de la connexion en cours, jamais sur ceux que le compte possède).
- **Proposition d'enrôlement** : authentificateur `healthy-propose-passkey`, dernière étape de `pro-browser`, après mot de passe et TOTP, annulable, une fois par navigateur.

### Preuves des tests rouges

- `./mvnw verify -Dit.test=ResetPasswordMfaIT,TotpEnrolmentPageIT,ProRealmConfigurationIT,ProPasskeyFlowIT` avant le code : 18 tests, 8 échecs et 4 erreurs.
- `EmailTemplatesTests` : 1 échec sur 6 avant le texte.

### Résultats

- `./mvnw -B clean verify` (WSL, JDK 25) : BUILD SUCCESS ; 45 tests unitaires, 59 tests d'intégration, 0 échec.
- Image Keycloak (WSL) : construction réussie ; Trivy (commande de `images.yml`) code 0 ; démarrage avec les realms de développement puis de recette : les deux répondent 200, aucune ligne `ERROR`. Avertissement : option WebAuthn `requireResidentKey` dépréciée (`residentKey` est aussi posée).
- Intégration Staff (WSL, Keycloak construit depuis `docker/keycloak/Dockerfile` par le test) : 45 réussis, 0 échec.
- Staff sous Windows : `dotnet format` sans écart ; Domain 94, Application 166, Infrastructure 71, Api 56, Architecture 15 réussis ; couverture de lignes 88,6 % (seuil 88).
- Notification : 39 + 132 + 57 + 11 + 11 réussis ; `dotnet format --verify-no-changes` sans écart.
- `build-recette-realms.py --check` : code 0.
- Non exécutés : pile complète, E2E, `scripts/ci-local/ci-local.sh`, Semgrep, gitleaks, job `k8s`, Step 3 sur téléphone.

### Points à valider

- **Portail pro après le correctif** : voir « Effet sur le portail pro » ci-dessus.
- **`healthy-e2e` (realm de développement seulement, absent de la recette)** : son flux par mot de passe délivre un jeton à un compte `mfa_required` sans TOTP. Comportement antérieur, non modifié.
- **`admin-cli`** (client public de Keycloak) : un compte `mfa_required` sans TOTP obtient un jeton sans audience `healthy-api` (inutilisable sur la plateforme) ; avec TOTP, refusé sans le code. Comportement antérieur, non modifié.
- **CI** : l'image Keycloak dépend désormais de `Healthy.DesignSystem`, mais `detect-changes.sh` ne déclenche pas le job `keycloak` sur ce dossier (`.github` hors périmètre).
- **Fichier de thème** `login-config-totp.ftl` : copie de 26.8.4, à réaligner à chaque montée de version.
- **Non prouvé automatiquement** : rendu visuel du thème, WebAuthn dans un vrai navigateur, onglet personnalisé de Seneya Pro, parcours complet Staff puis Keycloak sur la pile.
- **Authentificateur `healthy-propose-passkey`, non prévu par le plan** : l'action requise native n'est pas facultative (posée sur le compte, elle bloque la connexion jusqu'à l'enrôlement) ; seule une demande de type application (`kc_action`) a un bouton « Annuler », et elle vient sinon du portail (hors tâche, et absente de Seneya Pro). Il n'accorde rien, réussit toujours, se place après les facteurs.
- **« Une fois par navigateur »** (cookie) et non par compte : sinon un enrôlement proposé sur ordinateur n'aurait jamais été proposé sur le téléphone. Un refus n'est pas redemandé sur ce navigateur ; des cookies effacés le font reproposer.
- **Seuls les comptes avec TOTP** se voient proposer une clé : un professionnel non `mfa_required` sans TOTP peut en ajouter une par la console de compte seulement.
- **Vérification d'identité d'un professionnel** avant retrait d'un second facteur : aucun moyen prévu par les documents (RG-080 ne couvre que les patients).
- **Traces** : ni événements ni événements d'administration persistés, aucun export vers la supervision, rien n'écrit `remove-passkey` dans `admin_audit_log`, contrairement à ce qu'annonce `HEALTHY-Securite.md` § 7 (écart annoté). Choix soumis à l'utilisateur (données personnelles).
- **Émetteur** : le bouton `otpauth://` porte `Seneya Pro` (D15), le QR code de Keycloak porte le nom affiché du realm (`Seneya Professionnels`) : deux libellés selon le moyen d'enrôlement.

### Écarts

- `TotpLoginPageIT` : la connexion qui suit l'enrôlement passe désormais par la page de proposition ; le test la refuse puis vérifie la redirection (assertion de redirection conservée).

### Pas-à-pas sur téléphone (Step 3, à faire avec l'utilisateur)

Préalable : pile locale **recréée** pour Keycloak (`--import-realm` n'importe pas un realm existant : `docker compose up -d --build --force-recreate keycloak`, et recréer le volume ou supprimer le realm si la base de Keycloak le conserve) ; portail pro sur `http://localhost:4202` ; téléphone en USB, débogage activé, verrouillage par empreinte, Chrome à jour ; `HEALTHY_KC_HOSTNAME` par défaut (`http://localhost:8080`).

1. `adb reverse tcp:8080 tcp:8080`, `adb reverse tcp:4202 tcp:4202`, `adb reverse tcp:5160 tcp:5160`, `adb reverse tcp:8025 tcp:8025`. Attendu : `adb reverse --list` montre les quatre.
2. Chrome du téléphone : `http://localhost:4202`, se connecter avec `pro-estab-admin` / `pro-dev-password` (compte sans TOTP ; sinon le retirer en console). Attendu : page d'enrôlement aux couleurs Seneya, bouton « Ajouter à mon application d'authentification », clé en secours, QR code.
3. Toucher le bouton. Attendu : l'application d'authentification s'ouvre, propose le compte « Seneya Pro ». Revenir, saisir le code. Attendu : page « Ajouter une clé d'accès (facultatif) » avec « Annuler ».
4. « Enregistrer », empreinte, nommer la clé. Attendu : retour au portail, connecté.
5. Se déconnecter, revenir à la page de connexion, choisir la clé d'accès (bouton ou suggestion du champ identifiant), empreinte. Attendu : connecté sans mot de passe ni TOTP.
6. Seneya Pro (APK Debug construit avec `-p:HealthyDevHost=localhost`) : Connexion ; dans l'onglet personnalisé, clé d'accès puis empreinte. Attendu : retour dans l'application, agenda.
7. Secours : se déconnecter, identifiant et mot de passe. Attendu : le code TOTP est demandé, puis connecté, sans nouvelle proposition sur ce navigateur.
8. Mot de passe oublié (Mailpit `http://localhost:8025`). Attendu : le code TOTP est demandé avant le nouveau mot de passe.

**Critère du repli** : si à l'étape 6 l'onglet personnalisé ne propose pas la clé ou échoue alors que l'étape 5 réussit dans Chrome, consigner le repli (clé d'accès au portail pro seulement ; TOTP dans Seneya Pro). Aucun changement de configuration n'est requis pour ce repli.

**Recette** : WebAuthn exige un certificat reconnu par le téléphone (autorité de la recette installée) pour `auth.recette.seneya.local` ; le realm du cluster doit être réimporté (supprimer le realm `professionals` puis redémarrer Keycloak), sinon ni thème, ni flux, ni correctif ne s'appliquent.

**Contrôle de l'orchestrateur (24/12/2026)** : note, diff de Staff, runbook, document de sécurité, flux du realm et authentificateur relus ; suites non relancées. Suites données : l'effet sur le portail pro est corrigé côté web dans cette itération (conséquence directe du correctif de fermeture des sessions) ; `detect-changes.sh` est complété à la Task 10. Le Step 3 (téléphone) reste à faire avec l'utilisateur.

## Avancement Task 9, web : portail pro après la fermeture des sessions

### Livré

- `AuthService.sessionLost` (partagé), alimenté par `onAuthLogout` de keycloak-js : la bibliothèque ne vide les jetons que sur un refus du renouvellement (HTTP 400), jamais sur une coupure réseau ou une erreur 503. `authenticated` reste inchangé : aucune redirection automatique, donc pas de boucle.
- Coque du portail pro : bandeau fixe au défilement, message fr et en, bouton « Se reconnecter » qui ouvre la connexion et revient à la page en cours. La détection couvre aussi le renouvellement automatique à l'expiration du jeton.
- `TokenRefreshService.refreshUntil` n'attend plus 30 s quand la session est fermée ; les écrans Invitation et Établissement n'affichent plus « rechargez la page » dans ce cas, et Invitation retire le bouton « Accepter ».
- Invitation au statut `active` : « Invitation déjà acceptée. » et lien « Ouvrir mon établissement » (l'établissement devient actif s'il figure dans le jeton).
- Aucune clé sous `errors`, aucune traduction partagée modifiée.

### Preuves des tests rouges

Signal `sessionLost` ajouté seul, jamais alimenté, puis :
- shared : 2 échecs sur 351 (`expected false to be true` après un refus 400 ; `expected 92 to be 1` renouvellements).
- pro-portal : 5 échecs sur 431 (bandeau absent, message « rechargez » présent sur les deux écrans, « already accepted » absent, lien absent).
- Les cas coupure réseau et 503 passaient déjà : ils figent l'absence de déconnexion.

Les tests AuthService utilisent la vraie bibliothèque keycloak-js, réseau simulé. Les faux `AuthService` existants reçoivent le signal `sessionLost` ; aucune assertion retirée.

### Points à valider

- **Texte du bandeau rendu neutre (orchestrateur)** : le navigateur ne distingue pas une expiration ordinaire d'une fermeture par la plateforme ; le premier texte parlait alors à tort de double authentification. Texte retenu : « Votre session est terminée. Reconnectez-vous pour continuer : une double authentification peut vous être demandée. »
- Le jeton déjà émis reste valable jusqu'à son expiration : le bandeau apparaît au renouvellement suivant, pas à l'instant de la fermeture.
- Web patient et back-office : aucun affichage nouveau. Seul effet : à l'inscription patient, l'attente du claim s'arrête sans délai si la session est refusée.

### Non vérifié

Parcours réel sur la pile avec Keycloak, rendu visuel du bandeau.

## Web patient : préférence « e-mail » masquée (commit séparé)

Décision de l'utilisateur : la préférence, sans effet aujourd'hui (D11), n'est plus affichée sur `/preferences`.

- Case, mention et clés `preferences.email` et `preferences.emailHint` (fr, en) retirées ; la valeur `email` lue du serveur est renvoyée inchangée à l'enregistrement.
- Tests : les assertions sur la case cochée et sa mention deviennent des assertions d'absence ; le test d'enregistrement ne décoche plus la case et attend `email: true` (justifié par la décision). Ajout : valeur vraie puis fausse conservée.
- Rouge observé : `expected <input …> to be null` (1 échec sur 5). Les deux cas de conservation passaient avant le changement.

## Avancement Task 9, compléments du 24/12/2026

Décisions de l'utilisateur du 24/12/2026 : module `healthy-propose-passkey` gardé ; trace automatique maintenant, conservée 5 ans ; vérification d'identité par rappel et confirmation. Remplace les points à valider « authentificateur », « vérification d'identité » et « traces » ci-dessus.

### Trace des actions d'administration (realm `professionals`, développement et recette)

- `adminEventsEnabled: true`, `adminEventsDetailsEnabled: false`, `eventsEnabled: false`, attribut de realm `adminEventsExpiration: 157766400` (secondes, 1826 jours). Nom et unité vérifiés dans les classes de Keycloak 26.8.4 (`RealmAttributes`, `JpaEventStoreProvider.clearExpiredAdminEvents` : multiplication par 1000) ; l'import est vérifié par `ProRealmConfigurationIT`. La purge elle-même n'est pas testée.
- **Test rouge** (avant le realm) : `ProRealmConfigurationIT` et `SupportRemovalAuditIT` (sans activation temporaire) : 6 tests, 2 échecs.
- `SupportRemovalAuditIT` : retrait d'un TOTP, d'une clé d'accès et fermeture des sessions par un administrateur : un événement chacun avec auteur, compte, date, adresse IP, sans contenu. Traces `System.out` retirées.
- **Volume produit par `healthy-staff-admin`** (lecture du code de l'adaptateur, non mesuré) : une synchronisation sans changement ne produit rien ; un changement d'appartenance sans effet sur le second facteur : 1 ; passage à `mfa_required` : 4 (marqueur, rôle, fermeture, retrait du marqueur), plus 1 ou 2 pour `establishments` et `professional_id` ; sortie de `mfa_required` : 1, plus 1 pour `establishments`. Les inscriptions et invitations au volume réel restent à estimer.
- **Limites** : la base Keycloak des piles locales et de recette n'est pas persistante, les événements sont perdus à la recréation du conteneur : **les 5 ans ne sont tenus sur aucun environnement actuel** ; la trace ne dit pas le type d'identifiant retiré ; avec le compte partagé `admin`, elle ne désigne pas la personne ; adresse IP en recette non vérifiée (derrière Traefik, `KC_PROXY_HEADERS=xforwarded` : peut être une adresse interne au cluster) ; le retrait d'une clé par la personne elle-même n'est pas tracé ; rien n'est écrit dans `admin_audit_log`.
- Durée de 5 ans : choix de l'utilisateur, **à confirmer par le DPO** (la trace contient des identifiants de compte et des adresses IP).

### Vérification d'identité avant retrait d'un second facteur

- Rappel du numéro de l'établissement enregistré avant la demande (`Establishment.Phone`, facultatif) et confirmation par un autre `establishment_admin` actif ; sinon aucun retrait, remontée au responsable et au DPO. Écrit dans `RUNBOOKS` et `HEALTHY-Securite.md` § 9. **À faire valider par le DPO avant toute donnée réelle.**
- Restent à fixer : ce qu'est un numéro « modifié récemment » (et comment le support le constate) ; l'emplacement et la durée du registre manuel ; le cas d'un professionnel sans établissement ou seul administrateur (cabinet individuel) : aucun retrait possible selon la règle.

### Résultats

- Premier `./mvnw -B clean verify` après le changement de realm : 59 sur 60, 1 erreur `SendCeilingsIT` (`ContainerLaunchException`, le Keycloak propre à ce test n'a pas répondu sur `/health/started` à temps ; VM WSL chargée et sujette à des redémarrages). Aucun délai modifié.
- Second passage, inchangé : BUILD SUCCESS, 45 tests unitaires et 60 tests d'intégration, 0 échec.
- `build-recette-realms.py --check` : code 0.
- Non rejoués après ce complément : intégration Staff, image et Trivy (image inchangée), démarrage manuel du realm de recette.

## Avancement Task 10 : jeu de recette et parcours E2E (D18)

Réalisée avec l'assistance d'une IA (Claude Code) ; à relire.

### Livré
- Volet réservation du jeu `Seed` : `Seed/BookingDataSet.cs`, `Seed/RecetteSeeder.Booking.cs`, `Seed/BookingSeedTests.cs`, `Seed/BookingDataSetTests.cs`.
- `BookingJourneyE2ETests.cs` (CT-16-027 : recherche, fiche, conditions, réservation idempotente, SMS et notification, Mes rendez-vous, agenda, déplacement, annulation, offre à l'inscrit, réservation de l'offre), `MailpitSms.cs`.
- `SecondFactorSessionE2ETests.cs` (chaîne Staff puis Keycloak : jeton de rafraîchissement refusé après attribution du rôle administrateur).
- `ProfessionalPublisher.cs` : classe publique, compte et vérification extraits en méthodes réutilisables.
- `.github/scripts/detect-changes.sh` et `test-detect-changes.sh` : `keycloak` déclenché par les fichiers du design system copiés dans l'image.
- `docs/RUNBOOKS.md` : sous-section « Volet réservation du jeu de recette ».

### Preuves des tests rouges
- `test-detect-changes.sh` avant la règle : 4 assertions en échec ; après : « all cases pass ».
- `BookingDataSetTests` avant les données : échec de compilation (CS0103) ; après : vert.
- Les E2E et le `Seed` portent sur un comportement déjà livré : pas de rouge préalable sans modifier le serveur. L'E2E du second facteur vérifie d'abord que la session se renouvelle.

### Résultats
| Validation | Résultat |
|---|---|
| `dotnet build Healthy.E2E`, `dotnet format --verify-no-changes` | 0 erreur, sans écart |
| Tests sans pile (jeux de données, attente, résolveur) | 15 réussis |
| Pile complète (WSL, projet `hs-it16-t10`, k3s arrêté), `E2E__AuthMode=Keycloak` | 59 réussis, 0 échec, 5 ignorés (`Seed`) |
| `Seed`, passage 1 | 5 réussis (7 min 49) |
| `Seed`, passage 2 (idempotence) | 5 réussis (18 s) |

Aucun ajustement après la première passe, aucun défaut de service, aucun code de service touché. L'échec intermittent « disponible avant » n'est pas revenu (deux passages).

Durée de `Given_TheSeededDataset_When_Searching…` au premier passage (3 min 53) : ce test est le premier à exécuter `RunAsync` et porte donc la mise en place du jeu (4 s au second passage).

### Constats sur la pile
- Realm `professionals` importé : `adminEventsEnabled: true`, `adminEventsDetailsEnabled: false`, conservation 157 766 400 s (lu par `kcadm get events/config`). Le realm est **monté** dans le conteneur depuis `docker/keycloak/`, il n'est pas inclus dans l'image. `eventsEnabled: false` (événements de connexion non persistés).
- RabbitMQ : `healthy.exchange` lié à `notification.patient.account-deleted` par `patient.account-deleted`, 1 consommateur, DLQ vide.
- Journaux de Notification : 1 609 lignes `info`, 3 `warn` de démarrage (DataProtection, redirection HTTPS), 0 erreur, 0 exception ; aucune occurrence de libellé d'acte ou de spécialité recherché, de nom de patient du jeu ni de numéro `+225`.
- Mémoire de la VM (7 815 Mo) : 7 098 Mo disponibles avant démarrage, 4 821 Mo juste après, 4 150 à 4 314 Mo après les tests (images construites à part, `COMPOSE_PARALLEL_LIMIT=1`).

### Limites et écarts
- **Purge de Notification à la suppression du compte non traversée sur la pile** (effective à J+30) : prouvée par le test d'intégration de la Task 6 ; sur la pile, seule la liaison de la file est vérifiée.
- Rendez-vous passé : praticien 9 (établissement 5), non le praticien de référence comme l'écrit le cahier (Task 11). Obtenu par l'API : délai minimal nul, acte de 5 minutes et plage temporaires, puis attente.
- Fiche non publiée : praticien supplémentaire `seed.pro13` avec un établissement en brouillon.
- Patients du jeu : P1 `+2250700000001`, P2 `+2250700000002` (5 codes SMS par heure et par numéro).
- Aucun rendez-vous pour la personne à charge (P1 en a déjà trois, nécessaires à CT-16-004).
- Mot « medecine » et libellé « Consultation » : le parcours E2E vérifie leur absence des SMS, pas de toute spécialité possible.
- `Healthy.E2E/README.md` (liste des tests) non modifié (Task 11).

### À nettoyer (WSL, non supprimé)
- Volumes `hs-it16-t10_healthy_postgres_data` et `hs-it16-t10_healthy_minio_data`.
- Images `hs-it16-t10-*` (15), `healthy/keycloak:dev`, `healthy-minio:RELEASE.2025-10-15T17-29-55Z` (reconstruites) et deux images sans étiquette apparues depuis le relevé d'avant construction.
- `~/hs-it16-t10/` et `~/hs-it16-t10-*` (journaux, relevé d'images).
- Reliquats antérieurs à la Task 10 : `~/hs-e2e*`, `~/hs-it16*` (sans `-t10`), `~/hs-kc9*`.

**Contrôle de l'orchestrateur (24/12/2026)** : journal du premier `Seed` lu (5 sur 5) et journaux des services comptés sur la pile, avant la fin du second `Seed`.

### Constat hors périmètre : collisions dans la projection de recherche de Directory

- 12 lignes d'erreur dans `directory-api`, dont au moins 7 échecs de consommation au **premier essai** (`ActChanged`, `MembershipChanged`, `ProfessionalSuspended`) : `23505` sur `PK_SearchEntries` et `DbUpdateConcurrencyException`. Toutes les files RabbitMQ étaient vides ensuite : le rejeu a suffi.
- Cause supposée, non démontrée : recalcul simultané de la même clé par deux consommateurs. Doute ouvert : deux recalculs qui se croisent **sans** erreur pourraient laisser une fiche périmée (par exemple un praticien suspendu encore visible).
- Non corrigé ici ; session séparée proposée à l'utilisateur, à signaler à la revue de fin d'itération et à traiter avant toute mise en production.

## Décisions de l'utilisateur au point d'arrêt 4 (24/12/2026)

| Sujet | Décision |
| --- | --- |
| « Mot de passe oublié » qui évitait le second facteur | Exiger le TOTP |
| Session ouverte avant l'obligation du second facteur | Staff ferme les sessions |
| Vérification d'identité d'un professionnel | Rappel et confirmation par un autre administrateur (numéro de l'établissement, faute de numéro personnel enregistré) ; à valider par le DPO |
| Module `healthy-propose-passkey` | Gardé |
| Trace des retraits de second facteur | Automatique dès maintenant, 5 ans ; à confirmer par le DPO ; exige une base Keycloak persistante, condition de mise en production |
| Préférence e-mail | Masquée, web et mobile |
| Cache des rendez-vous sur le téléphone | Chiffré, le coût étant faible |

Retenus par défaut, annoncés à l'utilisateur sans objection reçue : liste d'attente proposée dès que la période affichée est vide ; pas d'annulation par l'administrateur d'établissement (POL-152) ; taille de l'APK Patient traitée à part.

## Avancement Task 11 : documentation

Rédigée avec l'assistance d'une IA (Claude Code) ; à relire. Aucun code, contrat, configuration ni test modifié. Aucun build ni test lancé (la CI locale tournait sur le dossier).

**Livré** : `CLAUDE.md` (paragraphe « Réservation et notifications »), README racine, Appointment, Notification, E2E, Web et mobile, `RUNBOOKS`, DAT § 7, sécurité, statuts du catalogue, cahier de recette aligné (CT-16-031 à 034 ajoutés) et matrice. Job `integration` de `ci.yml` relu : les projets d'intégration d'Appointment et de Notification y sont. Les seuils de couverture, `planning/README.md` et les cases du plan ne sont pas modifiés.

**Écarts entre les documents et le code** (signalés, non corrigés) :

| Écart | Constat dans le code |
| --- | --- |
| D6 : « portée patient nommée et figée » (corrigé depuis, REV-16-012) | Il n'y en avait pas, ni de test d'architecture. La RLS patient repose sur `app.patient_id` et `guardianships` (`PatientRlsMigrationExtensions`). Seule la portée système `app.appointment_system` est figée (`BookingArchitectureTests`). |
| D8 : rattrapage des fiches par `republish-directory` | La commande est `rebuild-search --republish` (`Healthy.Directory.Api/Program.cs`). |
| Projection `guardianships` d'Appointment (comblé depuis) | Aucune commande de rattrapage ; `republish-profiles` la fournit désormais. |
| Cahier : délai d'offre « abaissé par configuration » | Le délai de 30 minutes est une constante (`WaitlistOffer.cs`). |
| Envois en échec | Aucune commande de rejeu. |

## Avancement Task 11 : essai sur téléphone (24/12/2026)

Joué par l'utilisateur sur un téléphone réel en USB (Android 12, Chrome 159), pile locale et jeu de recette ; détail et réserves dans le [cahier](../recette/iteration-16.md#campagne).

- **Clé d'accès** : acceptée dans Chrome et dans l'onglet personnalisé de Seneya Pro. Le repli prévu à la Task 9 est inutile.
- **TOTP** : le bouton ouvre l'application d'authentification ; le code est demandé à la connexion par mot de passe et avant une réinitialisation.
- **Copie hors connexion** : à jour après un déplacement, relue après un redémarrage, absente du stockage après la déconnexion (vérifié sur le téléphone).
- **Anomalies** ANO-16-001 à 004, corrigées dans cette itération sur décision de l'utilisateur.
- **Demande notée pour une prochaine itération** : raccourci « Prochain rendez-vous » dans l'agenda de Seneya Pro (la semaine affichée peut être vide alors qu'un rendez-vous existe plus tard).
- **ANO-16-010, reportée à l'itération suivante** (décision de l'utilisateur, 25/12/2026) : en petite largeur, le menu du web patient s'affiche sur plusieurs lignes. Piste proposée : sous 40rem, un bouton « Menu » regroupant la navigation et les liens de « Mon compte » ; tablette et ordinateur inchangés.
- **CI locale après la recette** (25/12/2026, `531c6b91`) : une branche d'ANO-16-009 n'était pas testée (couverture de patient-web à 99,81 % pour 100 % exigés) ; test ajouté, 100 %. Trois échecs dus à la charge ou au parallélisme du script (Shared et intégration Patient : collision de compilation ; portail pro : deux dépassements de délai), verts rejoués seuls. `mobile-generated-client` échoue sous Windows sur les seules fins de ligne écrites par Kiota (contenu identique, fichiers restaurés).

### Correctifs mobiles après l'essai (ANO-16-001 et 002)

- **Copie de l'annuaire** : `directory.cache.search` et `directory.cache.favorites` restaient dans les préférences après la déconnexion ; la recherche peut révéler un besoin de santé. Les deux sont effacées à la déconnexion, à l'expiration, à la suppression du compte et à une nouvelle connexion (`DirectorySessionCleanup`). Un compteur d'effacements (`IDirectoryCache.Generation`) empêche une réponse tardive de recréer la copie. La langue et le mode « données réduites » sont conservés.
- **« Mes rendez-vous » hors connexion** : sans copie locale, un message propre (`IsOfflineWithoutCopy`) remplace « Aucun rendez-vous. ». Avec une copie sans rendez-vous à venir, le texte vide reste, accompagné de la date de la copie.
- **Tests** : rouges observés avant correction (6 sur 7, puis 2 sur 14) ; ensuite 606 tests Core et 68 d'architecture réussis, relancés par l'orchestrateur ; couverture de Mobile.Core 98,6 %. Un test existant affirmait le défaut (`IsEmpty` vrai sans copie) : il est renommé `Given_NoConnectionAndNoCache_When_Loading_Then_NothingIsAffirmedAboutTheAppointments` et corrigé.
- **Limites** : la recherche faite sans compte reste mémorisée en clair (voulu) ; une copie antérieure au correctif reste sur un appareil déjà déconnecté jusqu'à la prochaine connexion ou fin de session ; non vérifié sur téléphone.

**Constats voisins, non corrigés** (lecture du code, non reproduits) :

- Seneya Pro, agenda hors connexion **après un redémarrage** : la copie est conservée, mais l'écran semble rester masqué faute de jeton d'accès ; elle ne sert donc que si la coupure survient après la connexion. À vérifier sur téléphone.
- Seneya Pro, `pro.active_establishment` : effacé par la page Compte seulement, pas à l'expiration de la session.
- Application Patient, `deletion-cancelled-shown-at` : jamais effacé ; le bandeau « suppression annulée » pourrait être masqué pour un autre compte du même téléphone.

### Seneya Pro : copie locale de l'agenda

Correctif demandé par l'utilisateur le 24/12/2026. Une réponse arrivée après la déconnexion pouvait recréer la copie (horaires, statuts, codes de rendez-vous, en clair dans les préférences), et une nouvelle connexion ne l'effaçait pas. Même modèle que l'annuaire : compteur `Generation` relevé avant l'appel et vérifié à l'écriture, `AgendaSessionCleanup` branché sur la fin et le début de session. La restauration d'une session au lancement n'efface rien. Tests : 3 rouges sur 7 avant correction ; ensuite 613 tests Core et 69 d'architecture réussis, relancés par l'orchestrateur ; compilation Debug sans erreur. Non vérifié sur téléphone.

### Recherche de l'annuaire et jetons du jeu de recette (ANO-16-003 et 004)

- **Constat** : un praticien ou un établissement à deux sites était représenté par un site choisi sans tenir compte de la disponibilité (`DISTINCT ON` par distance, puis nom, dans `DirectorySearchReader`). Un praticien libre à 08:00 était affiché à 12:00.
- **Règle retenue** : tris `distance` et `fee` avec position, le site le plus proche (la disponibilité départage) ; sinon, le site dont la prochaine disponibilité est la plus proche, puis la distance. Nom et identifiant du site rendent le choix stable. Les filtres s'appliquent avant ce choix.
- **Contrat** : deux descriptions d'`openapi.yaml` corrigées (`searchDirectory`, `DirectoryEntry.siteId`), schéma inchangé ; les deux clients sont régénérés (textes seulement).
- **Jeu de recette** : le jeton d'administration, valable 5 minutes, n'était demandé qu'une fois. `SeedTokens` renouvelle les jetons professionnels et patients 60 secondes avant leur expiration ; leur durée est inchangée et un `401` n'est pas réessayé. L'échec « tooEarly » venait du choix du site ; l'assertion n'est pas modifiée.
- **Tests** : rouges observés (8 cas de `SearchDirectoryTests`, 2 de `SeedTokensTests`) ; ensuite intégration Directory 73 sur 73, couverture 77,3 % (seuil 77).
- **Pile neuve** (WSL, 24/12/2026) : premier chargement `Seed` 5 sur 5 en 11 minutes ; parcours E2E 64 réussis, 0 échec, 5 ignorés (`Seed`). Un second chargement enchaîné sans pause a échoué (2 sur 5) sur la limite de débit de la Gateway (`429`) ; rejoué quelques minutes plus tard, 5 sur 5 : attendre une minute entre deux chargements.
- **Limites** : avec `sort=fee`, le tarif est celui du site retenu, pas forcément le plus bas du praticien (déjà le cas) ; avec le tri par défaut et une position, le site affiché peut être plus loin qu'un autre site du même praticien, dans le rayon demandé.

### Corrections de la revue de fin d'itération

[Revue 1](../revues/iteration-16-fin-revue-1.md) : 20 points, tous retenus. Décisions de l'utilisateur (24/12/2026) : prévenir de nouveau un inscrit à chaque libération ; annuler les rendez-vous à venir d'un compte supprimé, et ceux d'un proche qui n'a pas d'autre responsable ; afficher le motif d'annulation dans le détail du rendez-vous.

- **Suspension et déplacement** (001, 002) : les rendez-vous ne sont annulés que si l'administrateur le demande ; seul le patient ou son responsable déplace. Trois tests entérinaient le premier défaut : ils posent désormais `CancelUpcomingAppointments = true`, et le cas contraire est ajouté. Autres tests existants modifiés, sans affaiblissement (revue 2) : `Given_TwoWaiting_…` (deux offres ouvertes refusées, 004), `…ReschedulingOntoOwnOverlappingPeriod…` (vrai recouvrement, 014), `AgendaBrokerRoundTripTests` (`OnSitePaymentAllowed`, 017), `WaitlistViewModelTests` (inscription introuvable retirée de l'écran, 010).
- **Liste d'attente** (003 à 006, 016) : chaque libération porte un identifiant, redonne droit à une offre et remplace l'offre restée ouverte ; aucune offre pour un créneau non réservable ; une transaction par offre dans la tâche ; une inscription échue ne bloque plus la suivante.
- **Concurrence** (007) : jeton `xmin` sur le rendez-vous, sans nouveau verrou ; la seconde de deux modifications simultanées reçoit `appointment.invalid_transition`.
- **Envois planifiés** (008) : une portée par envoi ; statut et bail relus et bail prolongé juste avant l'envoi ; appel au fournisseur borné à la moitié du bail.
- **Compte supprimé** (009) : Appointment consomme `patient.account-deleted` ; rendez-vous à venir annulés, périodes libérées et offertes, inscriptions et offres closes, motifs effacés. Même traitement pour les proches anonymisés faute d'autre responsable, listés par le champ additif `AnonymisedDependentIds` (absent = vide). Un proche qui garde un responsable n'est pas touché ; les inscriptions **et les rendez-vous** pris pour lui par le compte supprimé restent adressés à ce compte (limite, REV-16-022) : ni rappel, ni SMS d'annulation à l'autre responsable.
- **Contrat et écrans** (010, 011, 018) : `cancellationReason` rendu par `getAppointment` seulement, affiché dans le détail (web patient, application Patient, portail pro) ; l'aide de saisie dit qui lira le motif ; clé d'idempotence gardée après un `401` ou un `429`.
- **Autres** (012, 014, 015, 017, 019) : contexte patient figé par `PatientContextArchitectureTests` (D6) ; même créneau refusé au déplacement ; portée système ouverte après les contrôles de droits ; pas de prochaine disponibilité sans paiement sur place ; commentaires corrigés.
- **Migration** : `AddReviewFixes` (Appointment).

**Critères reportés par l'itération 13 et oubliés dans le plan** ([revue 2](../revues/iteration-16-fin-revue-2.md), REV-16-021), décisions de l'utilisateur (24/12/2026) :

- US-005 c1 (consentement), US-003 c1 (profil incomplet) et US-006 c2 (rendez-vous à venir avant la suppression du compte) : livrés dans cette itération (section suivante) ;
- US-016, rendez-vous d'un patient visibles par le support : **reporté à l'itération 17**, avec les remboursements et la supervision des paiements. Lecture limitée à la date, au praticien, au lieu et au statut, consultation tracée, avis du DPO (le praticien peut révéler une spécialité).

**Limites** : un SMS peut encore partir deux fois si la base ou le service s'arrête juste après l'envoi, ou si le fournisseur accepte puis signale une erreur ; à la suppression d'un compte, le SMS d'annulation part ou non selon l'ordre de traitement avec la purge du contact ; pas de nouvelle tentative en cas de collision du code de rendez-vous (risque très faible) ; l'unicité de l'offre ouverte par créneau est tenue par le code, pas par la base ; Seneya Pro n'affiche pas le motif d'annulation (aucun écran de détail).

### Consentement, profil et suppression du compte (REV-16-021)

**Contrat** : `409 appointment.consent_required` (appelant ; `bookAppointment`, `rescheduleAppointment`, `joinWaitlist`) et `409 appointment.profile_incomplete` avec `missingFields` (patient concerné ; `bookAppointment`, `joinWaitlist`). Le refus vient après le contrôle de portée et avant toute écriture. L'annulation reste toujours possible.

**Projections d'Appointment** : tables `BookingConsents` et `BookingProfiles` (migration `AddBookingEligibility`), identifiants et noms de champs seulement, **hors RLS** (les consommateurs n'ont pas de contexte patient ; exception figée par test ; aucune route ne les expose). Le retrait est définitif pour un consentement donné. **Fermé par défaut** : consentement ou profil inconnu, réservation refusée. À `patient.account-deleted`, l'état est effacé, proches anonymisés compris, et une marque ignore les messages tardifs. Patient ajoute le champ additif `MissingFields` à quatre événements.

**Rattrapages**, à jouer une fois au déploiement ([RUNBOOKS](../../RUNBOOKS.md)) : `republish-consents` (Compliance) et `republish-profiles` (Patient, qui comble aussi `guardianships`). Ni SMS ni synchronisation Keycloak. Deux accès élargis, à connaître :

- Patient : cinquième motif fermé de `app.patient_system`, `ProjectionRepublish`, pour lister les identifiants ; chaque fiche est ensuite lue sous le contexte de son patient ;
- Compliance : migration `AddConsentRepublication`, fonction `SECURITY DEFINER` qui ne rend que des identifiants de patients, et politique de lecture `consents_owner_read` réservée au rôle de migration.

**Écrans** (web patient et application Patient) : message, accès direct aux consentements, au profil ou à la fiche du proche ; le patient agit lui-même, puis réessaie avec une nouvelle clé d'idempotence. La suppression du compte annonce l'annulation des rendez-vous à venir à l'échéance et propose de les annuler d'abord, sans bloquer la demande.

**Mineurs de la revue 2** : commentaires (015) ; `Down` de `AddReviewFixes` garde l'offre la plus récente (023) ; retour chariot isolé (024) ; test de reprise après un échec partiel (025).

**Tests** : rouges observés pour les contrôles (8 sur 11), l'alimentation (3 sur 4) et les écrans (13 web, 17 Core, 7 d'architecture mobile). Consommateurs et commande de Compliance : rouges par compilation seulement ; tests d'intégration écrits après le code. Résultats rapportés par l'implémenteur : intégration WSL Appointment 63, Patient 93, Compliance 34 ; Mobile.Core 637. Relancés par l'orchestrateur : web patient 499, architecture mobile 77.

**Pile neuve** (WSL, 24/12/2026, tous les services reconstruits, volumes vides) : `Seed` 5 sur 5 deux fois, avec 70 secondes d'attente entre les deux ; parcours E2E 65 réussis, 0 échec, 5 ignorés (`Seed`), dont « consentement retiré puis rétabli ».

**Tests existants modifiés** : listes figées (tables hors RLS, motifs d'accès système, contrat des événements) étendues ; patient rendu éligible par défaut dans `BookingApiTests` ; `RegisterPatientAsync` accorde les consentements ; attente des projections dans les parcours E2E et `Seed` ; `AccountDeletionViewModel` reçoit `IAppointmentApi`. Aucune assertion affaiblie.

**Limites** : refus passager possible quelques secondes après une inscription ou un consentement ; un événement de profil perdu bloque jusqu'à `republish-profiles` ; `republish-consents` ne rejoue pas un retrait perdu (rejeu de la DLQ) ; web, le nouveau créneau d'un déplacement et le formulaire de liste d'attente sont à ressaisir après le détour ; un aidant ne peut pas compléter la fiche d'un proche ; le nombre de rendez-vous annoncé à la suppression inclut ceux de proches gardés par un autre responsable (le texte le précise) ; écrans mobiles non vus sur téléphone.

### CI locale complète (24/12/2026)

Jouée sur le dossier de travail, avant commit.

- **Windows** : 11 solutions vertes (tests, couverture, format), audit, web (compilation, tests, lint), mobile (tests, couverture, format, deux APK). Écart attendu : les deux contrôles des clients générés comparent au dernier commit et restent rouges jusqu'au commit.
- **WSL** : intégration des 9 services, Keycloak, manifestes k8s, Semgrep, pile complète et E2E (65 réussis, 5 ignorés).
- **Collisions de compilation** : Shared a échoué dans les deux passes (fichier de sortie ouvert par une autre compilation simultanée), sans test en échec ; rejoué seul : 928 tests unitaires et d'architecture, 83 d'intégration, tous verts. Défaut du parallélisme de `ci-local.sh`, non corrigé.
- **gitleaks** : un faux positif (motif d'annulation fictif de `CancelAndRescheduleTests`, commit 729843d) ; exception limitée au fichier et à la valeur dans `.gitleaks.toml`. Rejoué sur l'historique et sur les fichiers non commités : aucune fuite.
- **Seuils relevés** (cliquet) : Shared 72, Inventory 89, MedicalRecords 92, Notification 90. Patient est à 90,02 % pour un seuil de 90 : marge d'une ligne environ.

### En-tête du web patient (ANO-16-005, campagne web du 25/12/2026)

L'en-tête garde l'annuaire, les favoris, les rendez-vous et les notifications. Profil, proches, consentements, préférences, suppression du compte, numéro de connexion et déconnexion passent dans un menu « Mon compte » (`UserMenuComponent`, même motif que le portail pro). Tests rouges observés, puis 509 verts ; mise en page contrôlée par captures à 1500, 1050 et 390 pixels. Deux tests existants adaptés au nouvel emplacement des liens (`shell.component.spec.ts`, `app.routes.spec.ts`) : tous les liens restent vérifiés. Le composant du portail pro n'est pas mis en commun (duplication d'environ 40 lignes).

**Fiche du praticien (ANO-16-006)** : la liste des actes occupe toute la largeur, 36rem au plus ; les jours du sélecteur de créneaux (`SlotPicker`, partagé avec l'écran de déplacement) sont en colonnes égales. Styles seulement : pas de test automatisé, contrôle par captures à 1100 et 390 pixels.

**Déplacement refusé (ANO-16-009, 25/12/2026)** : le message « Ce créneau vient d'être pris » du détail d'un rendez-vous passe entre le sélecteur de créneaux et le bouton, en encadré d'avertissement, et reçoit le focus après la relecture des créneaux. Test : `appointment-detail.component.spec.ts`.

**Quota de codes par numéro réglable (ANO-16-008, 25/12/2026)** : l'option `max-sends-per-number` de l'authenticator garde 5 par défaut (RG-002) ; la pile Compose la porte à 50 (`HEALTHY_SMS_MAX_SENDS_PER_NUMBER`) pour les campagnes manuelles, à la demande de l'utilisateur. Le cluster k3s garde 5. Tests : `SmsOtpAuthenticatorFactoryTest`, `SendCeilingsIT`. La pile de la campagne en cours n'est pas recréée : elle garde 5.

**Cahier de recette repris (ANO-16-007, 25/12/2026)** : le cahier se joue par blocs sur la pile locale, avec les liens directs des fiches, des codes et des SMS, et trois commandes à copier (rappels planifiés, échec des SMS, rechargement du jeu). Un script d'aide a été écrit puis retiré, à la demande de l'utilisateur : les valeurs directes suffisent. Les refus sans écran (`payment_mode_unavailable`, `patient_not_found` pour l'enfant d'un autre, `invalid_transition`, créneaux d'une fiche non publiée) ont répondu comme prévu sur la pile, le premier et les deux suivants avec le compte P2 ; ils restent aux tests automatisés. L'échec d'envoi a été constaté (`failed` au troisième essai), puis l'envoi rétabli. Les parcours à l'écran restent à jouer. **Constat, sans correction** : un praticien publié sans aucune plage affiche « Réservation en ligne bientôt disponible pour cet établissement. » et ne propose pas la liste d'attente (`BookingPlanner` ne connaît que les établissements où il a une plage).

## Etat constate

État au 24/12/2026, d'après les preuves consignées plus haut. Elles n'ont pas été rejouées pour cette rédaction.

- Livré : réservation, annulation, déplacement, liste d'attente, suspensions, agenda avec rendez-vous, SMS, rappels, notifications, préférences, web, mobile, correctifs du second facteur, clés d'accès, Keycloak 26.8.4, jeu de recette.
- Tests : unitaires, intégration (WSL) et pile complète (59 réussis à la Task 10, 64 après l'essai sur téléphone, 65 après les corrections des deux revues ; `Seed` 5 sur 5 sur pile neuve).
- Campagne mobile jouée le 24/12/2026 ; **campagne web non jouée**. CI de la PR, images et digest Flux à constater.

## Limites restantes

- Motif d'annulation en texte libre : il peut contenir une donnée de santé (V11, écart assumé).
- Le nom public d'un site dans un SMS peut évoquer une spécialité.
- Après une fermeture de sessions, un jeton d'accès déjà émis reste valable 5 minutes au plus.
- Aucun adaptateur d'agrégateur SMS : aucun SMS réel ne part.
- Aucun rejeu des envois en échec.
- La préférence `email` est enregistrée sans effet (masquée).
- Adresse IP de la trace d'administration non vérifiée en recette.
- Retrait d'une clé d'accès par le support non joué.
- Jeu D18 : pas de fenêtres en ligne superposées ni de troisième patient ; certains cas demandent une préparation ou restent automatiques.

## Conditions avant mise en production

Liste unique. Aucune de ces conditions n'est remplie à ce jour.

| N° | Condition |
| --- | --- |
| 1 | Base Keycloak **persistante** : sans elle, les traces d'administration conservées 5 ans sont perdues à chaque recréation. |
| 2 | **Avis du DPO** : conservation de 5 ans, règle de rappel pour retirer un second facteur, durée de conservation des envois de Notification (les envois traités sont gardés sans limite). |
| 3 | Régler le cas d'un **cabinet à un seul administrateur** (retrait du second facteur impossible), et définir le numéro « modifié récemment ». |
| 4 | **Comptes d'administration nominatifs** : le compte partagé `admin` ne désigne pas la personne. |
| 5 | Tenir le **registre manuel** des retraits : emplacement, accès et durée à fixer. |
| 6 | Corriger les **collisions de la projection de recherche** de Directory (risque de fiche périmée). |
| 7 | Solder la **dette de l'ancien agrégat `Notification`** (itération 18). |
| 8 | Ramener l'**APK Patient** sous 40 Mo (49,3 Mo mesurés) ou réviser le budget. |
| 9 | Effacer les identifiants gardés dans `sessionStorage` après une réservation interrompue (créneau, acte, patient), y compris à la déconnexion, ou accepter le risque par écrit. |
| 10 | **Rattrapages au déploiement** : `republish-consents` puis `republish-profiles`, une fois, sur tout environnement qui contient déjà des patients ; sinon leurs réservations sont refusées ([RUNBOOKS](../../RUNBOOKS.md)). |
| 11 | **SMS d'un proche dont un des responsables a supprimé son compte** : adresser rappels et annulations au responsable restant (REV-16-022). |

## Decision de sortie

**Brouillon, à décider par l'utilisateur.** Proposition : sortie vers `develop` possible après CI verte, revue de fin d'itération et campagne jouée. **Pas de mise en production** tant que les conditions ci-dessus ne sont pas levées.
