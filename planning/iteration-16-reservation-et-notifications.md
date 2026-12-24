# Iteration 16 - Réservation et notifications

**Goal:** Une patiente réserve un créneau pour elle ou pour un proche (paiement sur place), le retrouve dans « Mes rendez-vous », l'annule ou le déplace, s'inscrit sur une liste d'attente, reçoit la confirmation, les rappels et les offres par SMS et dans l'application, et choisit ses rappels ; le praticien et le secrétariat voient enfin les rendez-vous dans l'agenda et peuvent en annuler ; un professionnel se connecte sur téléphone sans saisir de code TOTP (clé d'accès) et s'enrôle au TOTP sans scanner son propre écran.
**Architecture:** **Appointment** remplace l'ancien agrégat par le rendez-vous de la plateforme (table `appointments`, cycle de vie § 3 des spécifications), posé sur les **périodes occupées** de l'itération 15 : une réservation insère une période `booked` sous la contrainte d'exclusion `slots_no_overlap` (RG-032, RG-033), dans la même transaction que le rendez-vous ; double portée RLS (établissement pour les professionnels, **patient et personnes à charge** pour la patiente) ; projections nouvelles (responsables, fiches publiées) ; événements `appointment.*` de la plateforme par l'outbox. **Notification** planifie confirmations, rappels et offres (SMS par `ISmsSender`, simulateur vers Mailpit), tient les notifications de l'application et les préférences. **Keycloak** : thème de connexion du realm `professionals` et clés d'accès WebAuthn.
**Tech Stack:** .NET 10, ASP.NET Core, EF Core + Npgsql, PostgreSQL 19 (`btree_gist`, contraintes d'exclusion partielles), RabbitMQ (outbox), xUnit, Shouldly, Moq, Testcontainers ; Angular 22.3, Angular Material, Vitest ; .NET MAUI 10 ; Keycloak 26.8.4 (thème FreeMarker, WebAuthn ; montée de correctif D21), Java 21 ; GitHub Actions ; k3s de recette.
**Reference executable:** `Healthy.Appointment/`, `Healthy.Notification/`, `Healthy.Billing/` (retrait des consommateurs de l'ancien modèle), `Healthy.Shared/`, `Healthy.Gateway/`, `Healthy.Web/projects/{shared,patient-web,pro-portal}/`, `Healthy.Mobile/src/Healthy.Mobile.{Core,UI,Patient,Pro}/`, `Healthy.Keycloak/` et `docker/keycloak/` (realm `professionals`), `deploy/`, `Healthy.E2E/` ; contrats : [`openapi.yaml`](../docs/api-reference/openapi.yaml) (tags Rendez-vous, Notifications) ; [catalogue](../docs/events/catalogue-evenements.md) § 4 et § 6.2 ; [spécifications « Rendez-vous »](../docs/cadrage/HEALTHY-Specifications-Fonctionnelles-RendezVous.md) (US-031 à US-038, US-045, US-046 ; RG-032 à RG-041, RG-043, RG-045, RG-048, RG-049 ; § 3 cycle de vie ; § 5 écrans) ; [spécifications « Comptes »](../docs/cadrage/HEALTHY-Specifications-Fonctionnelles-Comptes.md) (RG-004) ; [sécurité](../docs/cadrage/HEALTHY-Securite.md) § 2.2, 2.4, 3 (`self-or-guardian`) et 4 (POL-102, POL-120, POL-150 à POL-153) ; [DAT](../docs/cadrage/HEALTHY-Architecture-Technique.md) § 7 et 9 ; [guide de conception](../docs/cadrage/HEALTHY-Guide-Conception-Technique.md) A.1 à A.12, B.2, C ; charte (composants AppointmentCard, SmsMessage, SlotPicker, [Healthy.DesignSystem](../Healthy.DesignSystem/README.md)).

## Analyse de l'itération 15 et de l'existant

- **Itération 15 fusionnée** (PR #76, `c3a3d7e`), recette prononcée sans réserve le 23/12/2026 (15 anomalies, 14 corrigées). **Reportées ici** : ANO-15-014 (enrôlement et saisie TOTP sur téléphone ; décision de l'utilisateur : thème de connexion avec lien `otpauth://`, parcours d'enrôlement par le portail pro décrit dans l'e-mail d'invitation, **clés d'accès WebAuthn** pour le realm `professionals`) ; limite 13 (REV-15-005 : `listAvailableSlots` ne vérifie pas la publication de la fiche, critère reporté à la réservation) ; limite 6 (rendez-vous vides dans l'agenda, US-039 c2 volet secrétariat). CT-15-020 (clôture des itérations 13 et 14) non joué par décision de l'utilisateur : reste à constater, hors de cette itération.
- **Appointment** : agenda de la plateforme (plages, périodes occupées `held`, `booked`, `blocked` sous `slots_no_overlap`, créneaux calculés à identifiant UUID v5 déterministe, projections `Acts`, `EstablishmentPractitioners`, `BookingSettings`, `Sites`, `ProfessionalStates`, `NextAvailabilities`, deux contextes EF, vues système, rôle `healthy_appointment_system`). **Ancien agrégat** `Appointment` (`PatientId`, `StaffId`, `AppointmentTime`) toujours là, sans établissement : routes `/api/appointments/...` (six lignes de `legacy-endpoints.txt`), six événements `Appointment*IntegrationEvent` consommés par Notification (six gestionnaires) et Billing (`Cancelled`, `Completed`). Le portail pro, le back-office et les clients n'appellent plus `/api/appointments` (vérifié : aucune occurrence hors code généré).
- **Contrat** : `bookAppointment`, `listMyAppointments`, `getAppointment`, `cancelAppointment`, `rescheduleAppointment`, `joinWaitlist`, `listMyNotifications`, `markNotificationRead`, `updateMyNotificationPreferences` existent. **Écarts relevés à la préparation** (corrigés en Task 3 avant tout code) : `BookingInput` ne porte que `slotId`, que le serveur **ne peut pas décoder** (UUID v5, à sens unique) : il faut `professionalId`, `siteId` et `start`, l'identifiant servant de contrôle ; `RescheduleInput`, même écart ; `Appointment` sans `bookedByPatientId`, `cancelledBy`, nom du praticien, du site et libellé de l'acte (écrans « Mes rendez-vous », AppointmentCard) ; `listMyAppointments` sans filtre (à venir, passés, personne) ; aucun code d'erreur `appointment.*` de la réservation (`slot_unavailable` avec créneaux suivants, `too_many_upcoming`, `patient_overlap`, `invalid_transition`, `not_bookable`, `payment_mode_unavailable`) ; aucune lecture des **conditions** avant réservation (tarif, acompte, délai d'annulation gratuite, RG-036) ; liste d'attente sans lecture ni retrait, sans offre ; aucune lecture des préférences (`updateMyNotificationPreferences` seul) ; `Notification` sans `kind` ni lien vers le rendez-vous.
- **Catalogue** : `appointment.booked`, `appointment.slot-released`, `appointment.cancelled` (enrichi), `notification.delivery-failed` « spécifiés » ; `appointment.rescheduled` cité par les spécifications et § 6.3 mais **sans ligne** en § 6.2 ; consommateurs Appointment de `staff.professional-suspended` (blocage des réservations) et `directory.establishment-suspended` annoncés pour cette itération ; le payload ancien de `AppointmentCancelled` porte `Reason` (texte libre, classe S), interdit par § 6.3.
- **Notification** : SMS par `ISmsSender` (simulateur vers Mailpit, `<numéro>@sms.seneya.local`), projection `patient_contacts` (téléphone seul, aucun e-mail patient), entité `Notification` de l'ancien modèle et route figée `GET /api/notifications/{}` ; aucune planification, aucune préférence, aucun projet d'intégration pour les rappels.
- **Directory** : paramètres versionnés `freeCancellationHours`, `onSitePaymentAllowed`, `depositPercent`, `reminders` (défaut `D-1@18:00`, `PT2H`) publiés par `directory.establishment-settings-changed` ; `directory.listing-changed` publié (consommé par Patient).
- **Keycloak** : realm `professionals` avec flux `pro-browser` (OTP obligatoire ou facultatif selon `mfa_required`), **sans thème** de connexion (le thème `seneya` du fournisseur ne sert que le realm `patients`) ; aucune politique WebAuthn ; e-mail d'invitation (Notification) muet sur l'enrôlement TOTP.
- **Clients** : fiches praticien (web patient, application Patient) avec choix de l'acte et des créneaux, message « Réservation disponible prochainement » ; aucun écran de réservation, « Mes rendez-vous », notifications ni préférences ; agenda du portail pro et de Seneya Pro prêts à afficher des rendez-vous (statut en couleur, icône et mot, posés par les tests).
- **Hors de cette itération selon le découpage** : paiement en ligne (17) ; réservation par le secrétariat, patients d'établissement, accueil, file d'attente, consultation, absence (18, US-042 à US-044).

## Objectif

Livrer US-031 à US-038, US-045 et US-046 (paiement sur place), les rendez-vous dans l'agenda avec l'annulation par l'établissement, le retrait de l'ancien modèle de rendez-vous, et lever ANO-15-014 (enrôlement TOTP sur téléphone, clés d'accès WebAuthn).

## Périmètre

**Inclus :** US-031 (sauf le volet paiement en ligne, D5), US-032, US-033, US-034, US-035 (sauf remboursement, D5), US-036, US-037, US-038, US-045, US-046 ; RG-045 de bout en bout (blocage refusé sur de vrais rendez-vous) ; US-041 c2 avec de vrais rendez-vous ; publication de la fiche vérifiée par les créneaux et la réservation (REV-15-005) ; suspension d'un praticien ou d'un établissement (blocage des réservations, annulation des rendez-vous à venir si demandée) ; retrait de l'ancien agrégat (D1) ; ANO-15-014 (D15, D16).

**Exclus :** paiement en ligne, rétention de 15 minutes, expiration, acompte et remboursements (itération 17, D5) ; réservation, déplacement et création de patient par le secrétariat, patients d'établissement, US-039 c2 volet secrétariat (itération 18, D9) ; arrivée, file d'attente, consultation, absence (itération 18) ; e-mails aux patients (aucun e-mail dans `patient_contacts`, D11) ; notifications push (phase 2) ; confirmation manuelle `pending` (non utilisée au MVP) ; questionnaire de `BookingInput` (RDV-008, phase 2).

### Choix de cadrage

| N° | Décision | Justification |
| --- | --- | --- |
| D1 | **Ancien modèle retiré** (point ouvert 1) : l'agrégat `Appointment` historique, ses routes (`legacy-endpoints.txt` réduite de six lignes), ses six événements `Appointment*IntegrationEvent` (`Healthy.Shared.IntegrationEvents/Appointment`) et leurs consommateurs (Notification : six ; Billing : `Cancelled`, `Completed`) sont supprimés ; la table historique est supprimée par la migration `AddBooking` (aucune donnée de production : le pilote n'est pas ouvert ; données de développement perdues, consigné dans le runbook). Billing consommera les événements de la plateforme à l'itération 18 (factures sur place). | Deux modèles de rendez-vous dans le même service doubleraient les règles et les écrans ; aucun client n'appelle plus l'ancien. |
| D2 | **Contrat d'abord (Task 3)** : `BookingInput` = `professionalId`, `siteId`, `actId`, `start`, `slotId` (contrôle : le serveur recalcule l'UUID v5 et refuse un écart, `400` `appointment.invalid_slot`), `patientId` (absent : soi), `paymentMode`, `type`, `waitlistOfferId` (facultatif) ; `RescheduleInput` de même (`newSlot`) ; **`getBookingConditions`** (`GET /api/v1/booking-conditions?professionalId&siteId&actId`, POL-100, anonyme : tarif, acompte, modes de paiement acceptés, délai d'annulation gratuite) ; `Appointment` : `bookedByPatientId`, `professionalDisplayName`, `siteName`, `actLabel`, `cancelledBy`, `cancellableFreeUntil` ; `listMyAppointments` : `scope` (`upcoming`, `past`), `patientId` ; **`listMyWaitlistEntries`** et **`leaveWaitlist`** (POL-120 et POL-150) ; **`getWaitlistOffer`** (`GET /api/v1/waitlist/offers/{offerId}`, POL-150) ; **`getMyNotificationPreferences`** (POL-120) ; `NotificationPreferences` : `reminders`, `email` (les SMS obligatoires ne sont pas des préférences, RG-049) ; `Notification` : `kind`, `appointmentId` ; codes `appointment.slot_unavailable` (`409`, extension `alternatives` : trois créneaux suivants du même acte), `appointment.too_many_upcoming`, `appointment.patient_overlap`, `appointment.not_bookable` (fiche non publiée, plage non réservable en ligne, praticien ou établissement suspendu, délai ou horizon dépassé), `appointment.payment_mode_unavailable`, `appointment.invalid_transition`, `appointment.offer_expired`, `appointment.offer_taken`. Catalogue : fiches § 4 de `appointment.booked`, `appointment.cancelled` et `appointment.rescheduled` (version 2, routing keys suffixées `.v2` : retrait de `Reason`, règle § 6.1), `appointment.slot-released`, `notification.delivery-failed` ; consommateurs nouveaux. Clients régénérés. | Règle « contrat d'abord » ; chaque ajout répond à un critère ou un écran (§ 5 « Choix du créneau », « Mes rendez-vous », « Préférences »). |
| D3 | **Rendez-vous et créneau en une transaction** : réserver insère le rendez-vous et une période `booked` (`slots`) liée, sous `slots_no_overlap` ; une violation (`23P01`) donne `409` `appointment.slot_unavailable` avec les trois créneaux suivants (RG-032) ; le créneau est revalidé au serveur (plage réservable en ligne, durée de l'acte, délai minimal et horizon, fiche publiée, praticien et établissement non suspendus) ; `Idempotency-Key` obligatoire (`[Idempotent]`) : une même clé rend le même rendez-vous (US-031 c4). Annuler supprime la période ; déplacer insère la nouvelle période puis supprime l'ancienne **dans la même transaction** (RG-037 ; échec : rendez-vous initial intact, US-036 c1). | La contrainte d'exclusion de l'itération 15 est la garantie ; aucune réservation confirmée sans le serveur (`CLAUDE.md`). |
| D4 | **Limites du patient (RG-035)** : au plus 3 rendez-vous futurs actifs avec un même praticien (`409` `appointment.too_many_upcoming`) et jamais deux qui se chevauchent, **tous établissements confondus** : contrainte d'exclusion partielle `appointments_patient_no_overlap` (`"PatientId"`, période) `WHERE` statut actif ; le compte des rendez-vous futurs passe par le chemin patient (D6) sous verrou consultatif par patient. | La RLS par établissement masquerait les rendez-vous pris ailleurs. |
| D5 | **Paiement sur place seul** (point ouvert 2) : `paymentMode = online` est refusé (`409` `appointment.payment_mode_unavailable`) tant que Payment n'existe pas ; un établissement sans `onSitePaymentAllowed` n'est pas réservable en ligne à cette itération (`appointment.not_bookable`, message « Réservation en ligne bientôt disponible pour cet établissement ») ; la rétention de 15 minutes (`pending_payment`, `expired`, `appointment.expired`), l'acompte et les remboursements arrivent avec Payment à l'itération 17. Les conditions d'annulation (délai gratuit, RG-036) sont affichées avant la réservation ; sans paiement en ligne, aucune annulation n'entraîne de frais. | Livrer la rétention sans le paiement produirait un état que rien ne fait sortir, sauf l'expiration ; l'itération 17 porte le paiement de bout en bout. |
| D6 | **Double portée RLS de `appointments`** : politique `establishment_isolation` (professionnels, `app.establishment_id`) **ou** politique `patient_isolation` (`"PatientId" = ANY(app.patient_ids)`, le patient connecté et les personnes à charge dont il est responsable) ; la portée patient est ouverte par une portée nommée, comme `app.patient_system` dans Patient, figée par un test d'architecture ; test croisé entre deux établissements **et** entre deux patients. `slots` reste sous la seule portée établissement ; la réservation par un patient y écrit au nom de l'établissement du créneau (contexte posé par le handler, jamais par l'en-tête). | `listMyAppointments` traverse les établissements ; l'agenda ne doit voir que le sien. |
| D7 | **Responsables (RG-043, RG-004, US-032)** : projection `guardianships` dans Appointment (`patient.dependent-added`, `patient.dependent-guardian-added`, `patient.dependent-updated`, `patient.dependent-removed`, comme Compliance) ; réserver, lire, annuler ou déplacer pour un patient dont on n'est pas responsable : `404` (sans révéler son existence, US-032 c2) ; le rendez-vous est au nom de la personne à charge, `bookedByPatientId` garde le responsable. | `self-or-guardian` (sécurité § 3) ; aucune lecture de la base de Patient. |
| D8 | **Publication de la fiche (REV-15-005)** : projection `listings` dans Appointment (`directory.listing-changed` : praticien, établissement, `Published`) ; `listAvailableSlots` et `bookAppointment` ne servent rien pour une fiche non publiée (`200` vide et `appointment.not_bookable`) ; rattrapage par `republish-directory` (runbook). | Limite 13 de l'itération 15, critère reporté ici. |
| D9 | **Agenda et établissement** (point ouvert 3) : `getAgenda` rend les rendez-vous de la période (statut, acte, code, heure) ; **sans nom de patient** jusqu'à l'itération 18 (patients d'établissement : aucun événement ne porte de nom, catalogue § 6.3) : la carte affiche « Patient » et le code ; le portail pro (praticien, secrétariat) **annule** un rendez-vous depuis l'agenda (POL-152 `active-establishment`, `cancelledBy = establishment`, SMS RG-038), ce qui rend RG-045 jouable de bout en bout ; déplacement et réservation par le secrétariat à l'itération 18 avec US-042. Seneya Pro affiche les rendez-vous en lecture. | Le nom relève des patients d'établissement (RG-008, US-042) ; l'annulation est nécessaire pour traiter un blocage refusé. |
| D10 | **Suspensions** : `staff.professional-suspended` et `directory.establishment-suspended` rendent le praticien ou l'établissement non réservable (`appointment.not_bookable`) ; avec `CancelUpcomingAppointments`, chaque rendez-vous à venir est annulé par l'établissement (SMS RG-038, `appointment.cancelled.v2` `cancelledBy = establishment`) ; consommateurs idempotents et rejouables. | Catalogue § 6.2 (consommateurs annoncés pour cette itération). |
| D11 | **Notifications (US-033, US-045, US-046, RG-039, RG-049)** : Notification consomme `appointment.booked`, `appointment.cancelled.v2`, `appointment.rescheduled.v2`, `appointment.slot-released` ; destinataire : le patient, ou `bookedByPatientId` pour une personne à charge (RG-039) ; SMS rédigés par gabarits (sans accents, 160 caractères au plus, **sans motif ni spécialité** : code, praticien, site, date et heure d'Abidjan), tests sur chaque gabarit ; **rappels planifiés** à la réception de `appointment.booked` selon les `reminders` de l'établissement **en vigueur à la réservation** (projection de `directory.establishment-settings-changed`, RG-083), table `scheduled_notifications`, tâche périodique `FOR UPDATE SKIP LOCKED`, annulés à l'annulation ou au déplacement (replanifiés), **préférence `reminders` lue à l'envoi** ; projections du nom affiché du praticien (`staff.professional-profile-changed`) et du site (`directory.site-changed`) ; échec d'envoi : trois essais espacés, puis `notification.delivery-failed` et métrique (supervision) ; chaque SMS envoyé crée une **notification de l'application** de même contenu (US-046) ; préférence `email` enregistrée sans effet (aucun e-mail patient au MVP, limite consignée). Le simulateur SMS reçoit un mode d'échec configurable pour la recette. | Catalogue § 6.3 (rappels planifiés par Notification) ; spécifications US-033, US-045, US-046. |
| D12 | **Liste d'attente (US-037, RG-040)** (point ouvert 4) : inscription par praticien (et facultativement fenêtre souhaitée), expirant à `wantedTo` ; quand une période `booked` est libérée (annulation, déplacement) dans la fenêtre d'un inscrit, Appointment publie `appointment.slot-released` (`SlotId`, `ProfessionalId`, `SiteId`, `ActId`, `Start`, `OfferId`, `WaitlistPatientId`) **pour le premier inscrit** ; sans réservation dans les 30 minutes, l'offre passe au suivant (tâche périodique) ; **offre non exclusive** : le créneau reste réservable par tous, le premier qui réserve l'obtient ; l'offre ouverte après la réservation d'un autre : `appointment.offer_taken` (US-037 c2). SMS avec un lien vers le web patient (`/rendez-vous/offre/{offerId}`), qui ouvre le récapitulatif. | Spécifications RG-040 et US-037 c2 (« offre déjà utilisée par un autre patient ») ; un lien web fonctionne sur tout téléphone sans liens d'application vérifiés. |
| D13 | **Clients patients** : web patient et application Patient : récapitulatif (patient soi ou proche, praticien, lieu, heure, tarif, « paiement sur place », conditions d'annulation) puis confirmation ; « Ce créneau vient d'être pris » avec les créneaux suivants ; **Mes rendez-vous** (à venir puis passés, par personne, AppointmentCard), détail, annulation (avertissement du délai), déplacement (SlotPicker), inscription à la liste d'attente quand aucun créneau, offre ; notifications et préférences (SMS obligatoires signalés comme tels) ; application : prochains rendez-vous en cache daté « Données du <date> » (US-034 c2), annulation et déplacement hors connexion refusés (« Connexion nécessaire pour annuler », US-035 c3) ; règles des recettes 12 à 15 appliquées d'emblée (messages visibles, `fr` et `en`, rôles de la charte, `SelectionButton`, boutons sans troncature, styles de `Button` seulement). | Spécifications § 5 ; leçons des recettes 14 et 15. |
| D14 | **Ajouter au calendrier et partager (US-038)** : fichier iCalendar généré côté client **sans motif ni acte** (titre « Rendez-vous Seneya », praticien, lieu, heure) ; application : ouverture par `Launcher` ou partage par `Share` (aucune dépendance nouvelle) ; web : téléchargement `.ics` ; partage du lien de la fiche du praticien (pas du rendez-vous). | Contrat « aucun » (fonctions du téléphone) ; une bibliothèque d'agenda natif n'apporte rien au MVP. |
| D15 | **Enrôlement TOTP sur téléphone (ANO-15-014)** : thème de connexion `seneya-pro` du realm `professionals` (dans `Healthy.Keycloak`, à côté du thème `seneya`, charte uniquement) ; la page de configuration TOTP (`login-config-totp.ftl`) ajoute, sur un écran étroit, un bouton « Ajouter à mon application d'authentification » qui ouvre le lien `otpauth://totp/...` (secret, émetteur `Seneya Pro`, algorithme et période du realm), la clé à saisir restant affichée en secours ; l'**e-mail d'invitation** décrit le parcours nominal (première connexion sur ordinateur au portail pro, QR code scanné par le téléphone) ; tests du fournisseur (rendu du gabarit) et du gabarit d'e-mail. | Décision de l'utilisateur du 23/12/2026. |
| D16 | **Clés d'accès WebAuthn (ANO-15-014)** (point ouvert 5) : realm `professionals` : politique WebAuthn sans mot de passe (`webAuthnPolicyPasswordless` : vérification de l'utilisateur requise, clé résidente, identifiant de partie de confiance = hôte de Keycloak par environnement, posé par la configuration et `build-recette-realms.py`) ; la connexion par **clé d'accès** (empreinte ou visage) remplace mot de passe **et** TOTP et satisfait `mfa_required` (facteur fort qui vérifie l'utilisateur) ; mot de passe et TOTP restent le parcours de secours ; enrôlement proposé après une connexion par mot de passe et TOTP (action requise facultative, page du thème D15) ; portail pro et Seneya Pro (onglet personnalisé, `healthy-pro-mobile` inchangé) ; `HEALTHY-Securite.md` (§ 2.4, § 7 audit, § 9 cycle de vie : retrait d'une clé perdue par le support) mis à jour **avant** le realm ; session de 12 heures inchangée. | Décision de l'utilisateur du 23/12/2026 ; WebAuthn exige un contexte sécurisé : `localhost` (téléphone par `adb reverse`) et l'hôte de recette en TLS reconnu par le téléphone ; l'émulateur par `10.0.2.2` n'est pas un contexte sécurisé (cas manuel sur téléphone seulement). |
| D17 | **Gateway** : routes `appointments-v1`, `booking-conditions-v1` (anonyme, limitée en débit), `waitlist-v1`, `notifications-v1`, `notification-preferences-v1` ; tests de routage et de politique. | Contrat. |
| D18 | **Jeu de recette étendu** : volet réservation du jeu `Seed` (un patient avec une personne à charge, trois rendez-vous futurs avec un praticien, un rendez-vous passé, une inscription en liste d'attente, un établissement sans paiement sur place, une fiche non publiée), par l'API et idempotent ; parcours E2E `BookingJourneyE2ETests`. | Recette manuelle et E2E de bout en bout. |
| D19 | **Pile, CI et documentation** : projet d'intégration de Notification au job `integration` s'il n'y est pas (vérifier) ; seuils de couverture relevés (cliquet) ; `CLAUDE.md` (réservation, double portée RLS, rappels, liste d'attente, thème et WebAuthn), `README.md`, `docs/RUNBOOKS.md` (perte des données de l'ancien modèle, rattrapage des projections nouvelles, rappels en échec, simulateur SMS en mode échec, retrait d'une clé d'accès), README d'Appointment et de Notification, `Healthy.Keycloak/README.md`, DAT § 7 (tables `appointments`, `guardianships`, `listings`, `waitlist_entries`, `waitlist_offers` ; Notification : `scheduled_notifications`, `notification_preferences`). | Règles de `CLAUDE.md`. |
| D20 | **Traçabilité** : matrice complétée (US-031 à US-038, US-045, US-046 ; US-031 c2 et US-035 c1 et c2 renvoyés à l'itération 17 ; US-039 c2 volet secrétariat et US-042 à l'itération 18 ; US-040 c1 et US-041 c2 passés à « bout en bout »). | Adaptation P3. |
| D21 | **Keycloak 26.8.4, correctif de sécurité de l'image de base** (décision de l'utilisateur du 24/12/2026 ; analyse `analyse-keycloak-26.8.4.md` du même jour) : le scan Trivy bloquant de l'image `keycloak` (`images.yml`, `--severity CRITICAL,HIGH --ignore-unfixed --exit-code 1`) signale 11 vulnérabilités HIGH corrigées dans les paquets système Red Hat 9.9 de `quay.io/keycloak/keycloak:26.8.3` (glibc, nss et nspr, sqlite-libs), toutes les jar à 0 ; le tag 26.8.3 n'est pas reconstruit (digest `d4b6ba7b…` inchangé) et la base minimale n'a pas de gestionnaire de paquets. Montée **en une fois** vers 26.8.4 épinglée par digest (`sha256:d6fa62cd…`, relevé le 24/12/2026) : image de base, `keycloak.version`, `keycloak.image` et valeurs par défaut des tests d'intégration du fournisseur ; `Healthy.Keycloak/README.md`, `docs/RUNBOOKS.md` (titre et image 26.8.x, procédure inchangée) et `CLAUDE.md` alignés ; documents historiques (plans, notes et revues des itérations 14 et 15, DAT § « réalisé à l'itération 14 ») inchangés ; aucune migration de données (realms réimportés, `docker-compose.yml` et manifestes k8s sans référence de version) ; commit séparé. **Avant la Task 9**, pour ne valider le thème et les flux qu'une fois. Repli, non retenu a priori : garder 26.8.3 et mettre à jour les paquets système par une étape `ubi9` (`dnf --installroot`) ; une exception d'audit est exclue (correctif disponible, glibc et sqlite). | Publication de l'image Keycloak et PR de l'itération bloquées par `scan (keycloak)` tant que la base n'est pas corrigée ; une version de correctif ne change pas l'API des SPI, mais le fournisseur se recompile contre la version exacte (`Healthy.Keycloak/README.md`). |

## Livrables

| Livrable | Chemin cible | Résultat attendu |
| --- | --- | --- |
| Note, recette, matrice | `docs/realisation/implementation-notes/iteration-16.md`, `docs/realisation/recette/iteration-16.md`, `docs/realisation/recette/matrice-tracabilite.md` | Trace, CT-16-001 à 030, D20 |
| Contrat | `docs/api-reference/openapi.yaml`, `docs/events/catalogue-evenements.md`, `docs/cadrage/HEALTHY-Securite.md` (§ 2.4, 4, 7, 9 : nouvelles routes, WebAuthn), `docs/cadrage/HEALTHY-Architecture-Technique.md` § 7, clients générés (Angular, Kiota) | D2, D16 |
| Appointment | `Healthy.Appointment/src/…` (rendez-vous, réservation, annulation, déplacement, liste d'attente et offres, projections `guardianships` et `listings`, suspensions, agenda), migration `AddBooking`, ancien modèle retiré, tests | D1, D3 à D10, D12 |
| Notification | `Healthy.Notification/src/…` (consommateurs, gabarits SMS, planification, préférences, notifications de l'application, `notification.delivery-failed`), migration, ancien modèle retiré | D11 |
| Billing, Shared | consommateurs et événements de l'ancien modèle retirés | D1 |
| Gateway | routes nouvelles, tests | D17 |
| Web | `patient-web` (réservation, Mes rendez-vous, liste d'attente, offre, notifications, préférences, `.ics`), `pro-portal` (rendez-vous de l'agenda, annulation), `shared` (AppointmentCard) | D9, D13, D14 |
| Mobile | `Healthy.Mobile.{Core,UI,Patient}` (mêmes écrans, cache daté, calendrier) ; `Healthy.Mobile.Pro` (rendez-vous de l'agenda) | D9, D13, D14 |
| Keycloak 26.8.4 | `docker/keycloak/Dockerfile`, `Healthy.Keycloak/healthy-keycloak-sms-otp/pom.xml`, tests d'intégration du fournisseur (`KeycloakFixture`, `SendCeilingsIT`, `SimulatorDisabledIT`), `Healthy.Keycloak/README.md`, `docs/RUNBOOKS.md`, `CLAUDE.md` | D21 |
| Keycloak | `Healthy.Keycloak/` (thème `seneya-pro`, page TOTP), `docker/keycloak/realm-professionals.json` (thème, WebAuthn, flux), `deploy/scripts/build-recette-realms.py` ; gabarit de l'e-mail d'invitation (Notification) | D15, D16 |
| E2E et données | `Healthy.E2E/` (`Seed` étendu, `BookingJourneyE2ETests`) | D18 |
| Documentation | `CLAUDE.md`, `README.md`, `docs/RUNBOOKS.md`, README des services et de Keycloak, DAT | D19 |

## Tâches principales

### Task 1: Initialiser la trace de réalisation de l'itération 16

**Files:**
- Create: `docs/realisation/implementation-notes/iteration-16.md`
- Modify: `docs/realisation/README.md` (section « Iteration 16 - Réservation et notifications » : contrats ci-dessus ; statut), `docs/realisation/recette/matrice-tracabilite.md`

- [x] **Step 1:** créer la branche `iteration/16_reservation` depuis `develop` à jour ; consigner la référence de base (`git rev-parse HEAD`).
- [x] **Step 2:** créer la note (décisions D1 à D20, réponses aux points ouverts, validations attendues, prérequis : Docker sous WSL, cluster k3s de recette, téléphone en USB avec capteur biométrique et clé d'accès Google, TLS de l'hôte Keycloak de recette reconnu par le téléphone).
- [x] **Step 3:** compléter la matrice (D20).

### Task 2: Rédiger le cahier de recette

**Files:** Create: `docs/realisation/recette/iteration-16.md`

- [x] **Step 1:** cas de test dérivés des critères d'acceptation, prérequis (jeu D18, comptes patient avec personne à charge, praticien, secrétaire, administrateur d'établissement), pas-à-pas des cas manuels (web patient et portail pro sur le cluster k3s ; application Patient et Seneya Pro sur téléphone en USB, section « Campagne mobile » ; SMS lus dans Mailpit) :

| CT | Objet | Couvre | Type |
| --- | --- | --- | --- |
| CT-16-001 | Deux réservations simultanées du même créneau : une réussit, l'autre reçoit « Ce créneau vient d'être pris » et les créneaux suivants | US-031 c1, RG-032, D3 | Auto (intégration, concurrence) + Manuel |
| CT-16-002 | Réservation sur place : rendez-vous confirmé, SMS de confirmation dans Mailpit, notification dans l'application, rendez-vous dans l'agenda du praticien | US-031 c3, US-033, US-046, D3, D9 | Auto (intégration, E2E) + Manuel |
| CT-16-003 | Même demande renvoyée avec la même `Idempotency-Key` : un seul rendez-vous | US-031 c4 | Auto (API, intégration) |
| CT-16-004 | Quatrième rendez-vous futur avec le même praticien : refusé avec un message ; deux rendez-vous qui se chevauchent dans deux établissements : refusé | US-031 c5, RG-035, D4 | Auto (intégration croisée) + Manuel |
| CT-16-005 | Paiement en ligne refusé ; établissement sans paiement sur place : réservation indisponible avec le message prévu | D5 | Auto (API) + Manuel |
| CT-16-006 | Créneau devenu invalide entre l'affichage et la réservation (bloqué, délai minimal passé, plage non réservable en ligne, fiche dépubliée, praticien suspendu, identifiant falsifié) : refusé | D3, D8, D10, REV-15-005 | Auto (intégration) |
| CT-16-007 | Réservation pour ma fille : rendez-vous à son nom, SMS à moi ; pour un patient dont je ne suis pas responsable : `404` | US-032, RG-043, RG-004, D7 | Auto (API, intégration) + Manuel |
| CT-16-008 | Conditions affichées avant la réservation (tarif, paiement sur place, délai d'annulation gratuite) | RG-036, D2, D13 | Auto (Vitest, Core) + Manuel |
| CT-16-009 | Rappels : rendez-vous jeudi 9 h 30, SMS mercredi 18 h puis 2 h avant, sans motif ni spécialité ; rendez-vous annulé : aucun rappel ; déplacé : rappels replanifiés | US-033 c1, c2, RG-039, D11 | Auto (intégration, horloge simulée) + Manuel (rappel « 2 h » sur un rendez-vous proche) |
| CT-16-010 | Échec d'envoi : trois essais puis `notification.delivery-failed` et métrique | US-033 c3, D11 | Auto (intégration) + Manuel (simulateur en mode échec) |
| CT-16-011 | Gabarits SMS : sans accents, 160 caractères au plus, sans motif ni spécialité, heure d'Abidjan | RG-039, RG-048 | Auto (Domain) |
| CT-16-012 | Mes rendez-vous : les miens et ceux de mes enfants, à venir puis passés (web, application) | US-034 c1 | Auto (API, Vitest, Core) + Manuel |
| CT-16-013 | Application hors connexion : prochains rendez-vous en cache « Données du <date> » ; annulation refusée « Connexion nécessaire pour annuler » | US-034 c2, US-035 c3 | Auto (Core) + Manuel |
| CT-16-014 | Annulation par la patiente : avant et après le délai gratuit (avertissement affiché, aucuns frais sans paiement en ligne) ; SMS ; période libérée, créneau de nouveau public | US-035, RG-036, D5 | Auto (intégration) + Manuel |
| CT-16-015 | Annulation par l'établissement depuis l'agenda : SMS au patient ; transition interdite (annuler un rendez-vous annulé) : `appointment.invalid_transition` | RG-038, RG-041, D9 | Auto (API) + Manuel |
| CT-16-016 | Déplacement : nouveau créneau pris entre-temps, échec et rendez-vous initial conservé ; déplacement réussi : ancien créneau libéré, SMS | US-036, RG-037, D3 | Auto (intégration) + Manuel |
| CT-16-017 | Liste d'attente : deux inscrits, créneau libéré, offre au premier ; sans réservation en 30 minutes, offre au second ; offre ouverte après réservation d'un autre : « créneau pris » ; inscription expirée ; retrait | US-037, RG-040, D12 | Auto (intégration, horloge simulée) + Manuel |
| CT-16-018 | Ajouter au calendrier : événement sans motif ni acte (application), fichier `.ics` (web) | US-038, D14 | Auto (Core, Vitest) + Manuel |
| CT-16-019 | Préférences : rappels désactivés, aucun rappel, confirmation et annulation toujours envoyées ; SMS obligatoires signalés comme non désactivables | US-045, RG-049 | Auto (intégration) + Manuel |
| CT-16-020 | Notifications de l'application : même information que le SMS ; marquer comme lue | US-046 | Auto (API) + Manuel |
| CT-16-021 | Agenda (portail pro, Seneya Pro) : rendez-vous avec statut en couleur, icône et mot, « Patient » et code ; blocage d'une plage avec deux rendez-vous refusé avec leur liste, puis accepté après leur annulation | US-041 c2, US-040, RG-045, D9 | Auto (intégration, Vitest) + Manuel |
| CT-16-022 | Suspension d'un praticien ou d'un établissement avec annulation demandée : rendez-vous à venir annulés, SMS ; sans annulation : plus de réservation, rendez-vous conservés | D10 | Auto (intégration) |
| CT-16-023 | Isolation : rendez-vous d'un établissement invisibles depuis un autre ; d'un patient invisibles d'un autre patient ; portée patient figée | D6 | Auto (intégration croisée, architecture) |
| CT-16-024 | Matrice des politiques des routes nouvelles (anonyme, patient, responsable, autre patient, praticien, secrétaire, accueil, autre établissement) ; égalité `x-policy` ; `Idempotency-Key` ; routes de la Gateway | POL-100, POL-102, POL-120, POL-150 à POL-152 | Auto (API, `ContractCoverageTests`, Gateway) |
| CT-16-025 | Contrats d'événements : `appointment.booked`, `appointment.cancelled.v2`, `appointment.rescheduled.v2`, `appointment.slot-released`, `notification.delivery-failed` conformes à leur fiche (aucun téléphone, motif ni texte libre) | Catalogue § 6 | Auto (tests de contrat) |
| CT-16-026 | Ancien modèle retiré : routes `/api/appointments/...` absentes, `legacy-endpoints.txt` réduite, aucun événement `Appointment*IntegrationEvent` | D1 | Auto (`ContractCoverageTests`, architecture) |
| CT-16-027 | Parcours de bout en bout : recherche, fiche, réservation, confirmation, Mes rendez-vous, déplacement, annulation, offre à l'inscrit | US-031 à US-037 | Auto (E2E) |
| CT-16-028 | Écrans (réservation, Mes rendez-vous, liste d'attente, notifications, préférences, agenda) lisibles, états vides et erreurs traduits, `fr` et `en`, web et téléphone | Spécifications § 5, D13 | Manuel |
| CT-16-029 | Enrôlement TOTP sur téléphone : bouton « Ajouter à mon application d'authentification » ouvre l'application avec le compte ; clé en secours ; e-mail d'invitation décrivant le parcours par ordinateur | ANO-15-014, D15 | Auto (rendu du gabarit) + Manuel (téléphone en USB) |
| CT-16-030 | Clé d'accès : enrôlement après une connexion par mot de passe et TOTP ; connexion suivante au portail pro et à Seneya Pro par l'empreinte, sans TOTP, claim `mfa_required` satisfait ; secours par mot de passe et TOTP ; clé retirée par le support | ANO-15-014, D16 | Auto (export du realm, fournisseur) + Manuel (téléphone en USB, ordinateur) |

### Task 3: Mettre le contrat à jour (D2, D16)

**Files:**
- Modify: `docs/api-reference/openapi.yaml`, `docs/events/catalogue-evenements.md` (§ 4 fiches, § 6.2), `docs/cadrage/HEALTHY-Securite.md` (§ 2.4, 4, 7, 9), `docs/cadrage/HEALTHY-Architecture-Technique.md` (§ 7)
- Regenerate: `Healthy.Web/projects/shared/api/src/generated/`, `Healthy.Mobile/src/Healthy.Mobile.Core/Api/Generated/`

- [x] **Step 1:** appliquer D2 à `openapi.yaml` (schémas, routes nouvelles avec `operationId`, `x-policy`, `x-abac`, `x-service`, codes d'erreur et extension `alternatives`).
- [x] **Step 2:** catalogue : fiches des cinq événements (D2, D11, D12), statuts « Spécifié (itération 16) », consommateurs nouveaux (Appointment : `patient.dependent-*`, `directory.listing-changed`, suspensions ; Notification : `appointment.*`, `directory.establishment-settings-changed`, `directory.site-changed`, `staff.professional-profile-changed`) ; retrait des fiches de l'ancien modèle (D1) ; ligne `appointment.rescheduled` ajoutée à § 6.2.
- [x] **Step 3:** sécurité (routes nouvelles dans POL-100, 102, 120, 150 ; WebAuthn, D16) et DAT.
- [x] **Step 4:** régénérer les deux clients ; `git status --porcelain` ne montre que les fichiers générés attendus.
- [x] **Step 5:** **point d'arrêt 1** : validation du contrat par l'utilisateur avant tout code de service.

### Task 4: Appointment, rendez-vous et réservation (D1, D3 à D8)

**Files:** `Healthy.Appointment/src/{Domain,Application,Infrastructure,Api}/…` (agrégat `Appointment` de la plateforme et cycle de vie, projections `guardianships` et `listings`, portée patient, commandes `Book`, `Cancel`, `Reschedule`, requêtes `ListMine`, `Get`, `GetBookingConditions`) ; migration `AddBooking` (table `appointments`, contrainte `appointments_patient_no_overlap`, RLS double, suppression de l'ancienne table) ; `Healthy.Shared` et `Healthy.Billing` (ancien modèle retiré) ; `CqrsConventions`, `FromServicesResolutionTests`, `ContractCoverageTests`, `legacy-endpoints.txt`.

- [x] **Step 1:** tests rouges : cycle de vie (transitions permises et refusées, RG-041) ; CT-16-001, 003, 004, 006, 007, 023 ; consommateurs idempotents et rejouables ; portée patient figée.
- [x] **Step 2:** retirer l'ancien modèle (D1) ; tests de Billing et Notification ajustés, suppression justifiée dans la note.
- [x] **Step 3:** migration, projections, réservation (verrou consultatif par patient, contrainte d'exclusion, `alternatives`), conditions, lecture.
- [x] **Step 4:** annulation (patient, établissement) et déplacement en une transaction ; événements `appointment.booked`, `appointment.cancelled.v2`, `appointment.rescheduled.v2` par l'outbox, tests de contrat.

### Task 5: Appointment, liste d'attente, suspensions et agenda (D9, D10, D12, D17)

**Files:** `Healthy.Appointment/src/…` (`waitlist_entries`, `waitlist_offers`, tâche périodique des offres, consommateurs de suspension, rendez-vous dans `getAgenda`, RG-045 sur de vrais rendez-vous) ; `Healthy.Gateway/…` et tests.

- [x] **Step 1:** tests rouges : CT-16-017 (horloge simulée), 021 (volet service), 022, 024 (volet Appointment).
- [x] **Step 2:** liste d'attente (inscription, lecture, retrait, offres séquentielles, `appointment.slot-released`, `getWaitlistOffer`, réservation avec `waitlistOfferId`).
- [x] **Step 3:** suspensions ; agenda avec rendez-vous ; refus de blocage avec la liste réelle.
- [x] **Step 4:** routes de la Gateway (D17).
- [x] **Step 5:** **point d'arrêt 2** (tâches 4 et 5).

### Task 6: Notification (D11)

**Files:** `Healthy.Notification/src/…` (consommateurs, projections des réglages de rappel, du nom du praticien et du site, gabarits SMS, `scheduled_notifications` et tâche périodique, préférences, notifications de l'application, essais et `notification.delivery-failed`, mode échec du simulateur) ; migration ; tests Domain, intégration, contrat, `ContractCoverageTests` (route figée `GET /api/notifications/{}` retirée si l'ancien modèle de notification n'a plus d'usage, sinon conservée et justifiée).

- [x] **Step 1:** tests rouges : CT-16-009, 010, 011, 019, 020 ; destinataire d'une personne à charge.
- [x] **Step 2:** consommateurs et gabarits ; planification et annulation des rappels ; préférences lues à l'envoi.
- [x] **Step 3:** notifications de l'application et préférences (routes) ; essais, `notification.delivery-failed`, métrique.
- [ ] **Step 4:** **point d'arrêt 3** (tâche 6), passe d'intégration et pile complète sous WSL.

### Task 7: Web patient et portail pro (D9, D13, D14)

**Files:** `Healthy.Web/projects/patient-web/` (récapitulatif et confirmation depuis la fiche, Mes rendez-vous, détail, annulation, déplacement, liste d'attente, offre `/rendez-vous/offre/:offerId`, notifications, préférences, `.ics`), `pro-portal/` (rendez-vous de l'agenda, annulation), `shared/` (AppointmentCard) ; tests Vitest.

- [ ] **Step 1:** réservation (retrait de « Réservation disponible prochainement »), créneau pris avec alternatives, Mes rendez-vous et actions.
- [ ] **Step 2:** liste d'attente, offre, notifications, préférences, calendrier.
- [ ] **Step 3:** portail pro : rendez-vous dans l'agenda (statut en couleur, icône et mot), annulation par l'établissement, refus de blocage avec la liste.

### Task 8: Applications mobiles (D9, D13, D14)

**Files:** `Healthy.Mobile/src/Healthy.Mobile.Core/` (services, cache daté des rendez-vous, refus hors connexion, fichier iCalendar), `Healthy.Mobile.UI/` (AppointmentCard MAUI), `Healthy.Mobile.Patient/` (mêmes écrans que le web), `Healthy.Mobile.Pro/` (rendez-vous de l'agenda en lecture) ; tests Core et architecture.

- [ ] **Step 1:** tests rouges Core : cache daté, refus hors connexion, contenu iCalendar sans motif, choix du patient (soi ou proche).
- [ ] **Step 2:** écrans de l'application Patient ; Seneya Pro.
- [ ] **Step 3:** APK Release sans trafic en clair (job `mobile`).

### Task 9: Keycloak, enrôlement TOTP et clés d'accès (D15, D16)

**Files:** `Healthy.Keycloak/healthy-keycloak-sms-otp/src/main/resources/theme/seneya-pro/` (thème, `login-config-totp.ftl`, enregistrement de clé d'accès, messages `fr` et `en`), `META-INF/keycloak-themes.json` ; `docker/keycloak/realm-professionals.json` (thème, politique WebAuthn sans mot de passe, flux `pro-browser` avec la branche clé d'accès, action requise facultative), `deploy/scripts/build-recette-realms.py` (identifiant de partie de confiance) ; gabarit de l'e-mail d'invitation (`Healthy.Notification`) ; `Healthy.Keycloak/README.md`.

- [ ] **Step 1:** tests rouges : rendu du gabarit TOTP (lien `otpauth://` avec le secret et l'émetteur), test d'intégration du realm (flux avec branche WebAuthn, `mfa_required` satisfait par une clé d'accès : vérification de la configuration exportée et des conditions du flux), gabarit de l'e-mail d'invitation.
- [ ] **Step 2:** thème et page TOTP ; realm et flux ; e-mail d'invitation.
- [ ] **Step 3:** vérification manuelle préalable sur téléphone (clé d'accès par `adb reverse` sur `localhost`) ; repli consigné si la connexion par clé d'accès ne tient pas dans l'onglet personnalisé de Seneya Pro (clé d'accès au portail pro seulement, risque ci-dessous).

### Task 10: Jeu de recette et E2E (D18)

**Files:** `Healthy.E2E/tests/…` (catégorie `Seed`, `BookingJourneyE2ETests`), `docs/RUNBOOKS.md`.

- [ ] **Step 1:** jeu D18 par l'API, idempotent.
- [ ] **Step 2:** parcours E2E CT-16-027.
- [ ] **Step 3:** **point d'arrêt 4** (tâches 7 à 10), recette manuelle possible.

### Task 11: Documentation et campagne (D19, D20)

**Files:** documentation de D19 ; note, cahier et matrice ; `planning/README.md`.

- [ ] **Step 1:** documentation alignée ; `ci-local.sh` complet.
- [ ] **Step 2:** campagne de recette sur le cluster k3s (web patient, portail pro) et sur téléphone en USB (application Patient, Seneya Pro, clé d'accès).
- [ ] **Step 3:** **point d'arrêt 5** (tâche 11), revue de fin d'itération, PR.

### Task 12: Keycloak 26.8.4, correctif de l'image (D21)

Exécutée au **point d'arrêt 2**, après les tâches 4 et 5 (passes WSL l'une après l'autre : la machine virtuelle WSL du poste a 7 Go), et **avant la Task 9**. Numérotée 12 pour ne pas renuméroter les tâches existantes.

**Files:**
- Modify: `docker/keycloak/Dockerfile` (ligne `FROM`), `Healthy.Keycloak/healthy-keycloak-sms-otp/pom.xml` (`keycloak.version`, `keycloak.image`), `Healthy.Keycloak/healthy-keycloak-sms-otp/src/test/java/ci/healthy/keycloak/it/{KeycloakFixture,SendCeilingsIT,SimulatorDisabledIT}.java` (image par défaut), `Healthy.Keycloak/README.md` (version, digest abrégé, tableau des dépendances `org.keycloak:*`), `docs/RUNBOOKS.md` (titre et image 26.8.x), `CLAUDE.md` (« Keycloak 26.8.4 »), note de l'itération
- Check (sans modification attendue): `docker-compose.yml`, `deploy/k8s/overlays/recette/kustomization.yaml`, `docker/keycloak/realm-*.json`, `.github/dependabot.yml`

- [x] **Step 1: Constat rouge**
Relever de nouveau le digest (`docker buildx imagetools inspect quay.io/keycloak/keycloak:26.8.4`) ; s'il diffère de `sha256:d6fa62cdbf02f731d58ecc23d26dc90d3696a7bd839d6452189ad19b454bb165`, prendre le nouveau et le consigner. Scanner l'image finale **actuelle** (26.8.3) avec la commande de `images.yml` (ci-dessous) : `exit 1`, 11 HIGH, consigné dans la note. Lire les notes de version 26.8.4 (release GitHub `keycloak/keycloak`) : SPI, authenticators, thèmes FreeMarker, WebAuthn, import des realms ; résultat consigné.

- [x] **Step 2: Montée en une fois**
Remplacer toutes les références de version et de digest (`git grep -n "26\.8\.3"` et `git grep -n d4b6ba7b` hors documents historiques : vides ensuite) ; fins de ligne préservées.

- [x] **Step 3: Vérifier**
Run (sous WSL, copie sans `target/`, `bin/`, `obj/`) :
```
cd Healthy.Keycloak/healthy-keycloak-sms-otp && ./mvnw -B clean verify
docker build -f docker/keycloak/Dockerfile -t healthy/keycloak:dev .
docker run --rm -v /var/run/docker.sock:/var/run/docker.sock aquasec/trivy@sha256:<digest de images.yml> image --scanners vuln --severity CRITICAL,HIGH --ignore-unfixed --exit-code 1 healthy/keycloak:dev
dotnet test Healthy.Staff/Healthy.Staff.slnx --filter "Category=Integration"
dotnet test Healthy.Patient/Healthy.Patient.slnx --filter "Category=Integration"
docker compose -f docker-compose.yml -f docker-compose.full.yml up -d --build && dotnet test Healthy.E2E/Healthy.E2E.slnx   # E2E__AuthMode=Keycloak
```
Expected: tous les tests JUnit et d'intégration du fournisseur verts ; scan `exit 0` ; intégrations Staff et Patient (claims, `healthy-staff-admin`, `healthy-patient-admin`) et E2E verts. Un échec de compilation ou de test du fournisseur : arrêt, écart consigné, retour à l'utilisateur (repli de D21).

- [x] **Step 4:** commit séparé proposé à l'utilisateur (`fix(keycloak): upgrade to Keycloak 26.8.4 to clear base image CVEs`, corps `Iteration 16 (task 12)`) ; après la fusion dans `develop`, run `images` vert pour les 16 composants (Keycloak compris) puis nouveau digest de `healthy-keycloak` déployé par Flux sur la recette (constat à la Task 11).

## Dépendances

- **Itération 15** : périodes occupées, contrainte d'exclusion, créneaux calculés à identifiant déterministe, agenda ; **itération 14** : fiches publiques, `directory.listing-changed` ; **itération 13** : personnes à charge et leurs événements, `patient_contacts`, simulateur SMS ; **itération 12** : paramètres d'établissement (délai d'annulation, paiement sur place, rappels), e-mail d'invitation ; **itération 11** : realm `professionals`, POL-1xx, `IAccessGuard`.
- **Itération 17** (paiement) : paiement en ligne, rétention, expiration, acompte et remboursements sur ce modèle de rendez-vous ; **itération 18** : réservation par le secrétariat, patients d'établissement (nom du patient dans l'agenda), Billing sur les événements de la plateforme.
- **Utilisateur** : validation du contrat au point d'arrêt 1 ; téléphone de recette avec biométrie et gestionnaire de clés d'accès ; certificat de l'hôte Keycloak de recette reconnu par le téléphone (D16) ; recette.
- **Externe** : aucune (SMS simulés).

## Critères d'acceptation

1. Une patiente réserve un créneau pour elle ou pour un proche dont elle est responsable, au paiement sur place ; deux réservations simultanées donnent une seule réussite ; une demande renvoyée ne crée qu'un rendez-vous ; la limite de 3 rendez-vous futurs et l'absence de chevauchement sont tenues tous établissements confondus (US-031, US-032, RG-032, RG-035, RG-043).
2. Un créneau qui n'est plus réservable (fiche non publiée, plage hors ligne, délai, suspension) est refusé par le serveur (D3, D8, D10).
3. La patiente retrouve ses rendez-vous et ceux de ses proches, y compris hors connexion dans l'application ; elle annule et déplace, le déplacement étant atomique (US-034 à US-036, RG-037).
4. Confirmation, annulation, déplacement et rappels partent par SMS sans motif ni spécialité, au bon destinataire, et figurent dans les notifications de l'application ; les rappels respectent la préférence ; un échec d'envoi est retenté puis visible en supervision (US-033, US-045, US-046, RG-039, RG-049).
5. La liste d'attente offre un créneau libéré aux inscrits dans l'ordre, 30 minutes chacun (US-037, RG-040) ; un rendez-vous s'ajoute au calendrier sans motif (US-038).
6. L'agenda montre les rendez-vous avec leur statut ; l'établissement annule un rendez-vous ; un blocage sur des rendez-vous est refusé avec leur liste (US-040, US-041, RG-038, RG-045).
7. Un professionnel s'enrôle au TOTP depuis son téléphone sans scanner son propre écran et se connecte au portail pro et à Seneya Pro par une clé d'accès sans saisir de code (ANO-15-014).
8. L'ancien modèle de rendez-vous a disparu (routes, événements, consommateurs) ; chaque table nouvelle est isolée (test croisé établissement et patient) ; chaque route respecte son `x-policy` ; chaque événement publié est conforme à sa fiche.
9. Aucun test existant supprimé ou affaibli sans justification écrite ; couverture au-dessus du cliquet ; CI verte, y compris le run `images` des 16 composants (scan Trivy de l'image Keycloak à 0, D21).

## Tests et validations

```
dotnet build healthy.slnx
dotnet test Healthy.<Service>/Healthy.<Service>.slnx --filter "Category!=Integration"   # Shared, Appointment, Notification, Billing, Gateway
dotnet test Healthy.<Service>/Healthy.<Service>.slnx --filter "Category=Integration"    # sous WSL : Appointment, Notification, Billing
dotnet format Healthy.<Service>/Healthy.<Service>.slnx --verify-no-changes               # chaque solution touchée
cd Healthy.Web && npm ci && npm run generate:api && npx ng lint && npx ng test <projet> --watch=false --coverage && npx ng build <projet>   # shared, patient-web, pro-portal
pwsh Healthy.Mobile/scripts/generate-api.ps1 && dotnet test Healthy.Mobile/tests/Healthy.Mobile.Core.Tests && dotnet test Healthy.Mobile/tests/Healthy.Mobile.ArchitectureTests
dotnet build Healthy.Mobile/src/Healthy.Mobile.Patient -f net10.0-android -c Release
dotnet build Healthy.Mobile/src/Healthy.Mobile.Pro -f net10.0-android -c Release
dotnet format Healthy.Mobile/Healthy.Mobile.slnx --verify-no-changes
cd Healthy.Keycloak/healthy-keycloak-sms-otp; ./mvnw -B verify   # sous WSL (Docker)
docker compose -f docker-compose.yml -f docker-compose.full.yml up -d --build && dotnet test Healthy.E2E/Healthy.E2E.slnx   # sous WSL
kustomize build deploy/k8s/overlays/recette | kubeconform -strict -summary
bash deploy/scripts/smoke-recette.sh https://<hôte de recette>
git status --porcelain   # vide après régénération des clients
docker run --rm -v /var/run/docker.sock:/var/run/docker.sock aquasec/trivy@sha256:<digest de images.yml> image --scanners vuln --severity CRITICAL,HIGH --ignore-unfixed --exit-code 1 healthy/keycloak:dev   # sous WSL, D21
bash scripts/ci-local/ci-local.sh   # avant la PR
```

Validation documentaire : `CLAUDE.md`, `README.md`, `RUNBOOKS.md`, README d'Appointment, de Notification et de Keycloak, catalogue (fiches et statuts), sécurité (WebAuthn), DAT ; note, cahier et matrice complets.

## Risques

| Risque | Impact | Mitigation |
| --- | --- | --- |
| Charge très supérieure au découpage (8 j/h) : réservation, liste d'attente, notifications planifiées, écrans web et mobiles, retrait de l'ancien modèle, Keycloak | Élevé | Réestimée à **≈ 17,5 j/h** (dont ≈ 0,5 pour Keycloak 26.8.4, D21) (≈ 5 Appointment, ≈ 2,5 Notification, ≈ 3 web, ≈ 3 mobile, ≈ 2 Keycloak, ≈ 1,5 recette et documentation) ; paiement en ligne laissé à l'itération 17 (D5) ; points ouverts 4 et 5 pour réduire ; un lot non terminé est reporté et consigné plutôt que livré incomplet |
| Double portée RLS de `appointments` mal posée (fuite entre patients ou établissements) | Élevé | Portée patient nommée et figée, tests croisés établissement et patient, contexte d'établissement posé par le handler depuis le créneau |
| Concurrence (réservations, déplacement, limite de 3) | Élevé | Contraintes d'exclusion, verrou consultatif par patient, tests de concurrence |
| Rappels manqués ou en double (redémarrage, rejeu) | Moyen | Table planifiée, `SKIP LOCKED`, clé unique par rendez-vous et échéance, rejeu idempotent, horloge simulée dans les tests |
| Clés d'accès dans l'onglet personnalisé de Seneya Pro (prise en charge du navigateur, identifiant de partie de confiance, TLS de recette) | Moyen | Vérification manuelle en tête de la Task 9 ; TOTP conservé en secours ; repli consigné (clé d'accès au portail pro seulement) si l'onglet ne la prend pas en charge |
| Perte des données de développement de l'ancien modèle | Faible | Aucune donnée de production ; consigné dans le runbook ; le jeu `Seed` recrée les rendez-vous |
| Image Keycloak bloquée par le scan Trivy (CVE du système de base, tag 26.8.3 non reconstruit) | Élevé (publication de l'image et recette bloquées, PR rouge) | Montée vers 26.8.4 au point d'arrêt 2 (D21, Task 12), avant la Task 9 ; repli par mise à jour des paquets (`ubi9`) si le fournisseur ne passe pas |
| Récidive : nouvelle CVE du système de base de l'image Keycloak (pas de `apk upgrade`, Dependabot ne suit pas `org.keycloak:*`) | Moyen | Hors périmètre ; veille à décider avec l'utilisateur (scan planifié de `images.yml` ou suivi de l'image de base) |
| Agenda sans nom de patient jusqu'à l'itération 18 | Faible | Code et statut affichés, décision consignée (D9, point ouvert 3) |

## Décision de sortie

L'itération est close quand les critères 1 à 9 sont remplis, la recette jouée (cluster k3s et téléphone en USB) et la PR fusionnée avec la CI verte. L'itération 17 (paiement en ligne) part du rendez-vous de la plateforme et y ajoute la rétention, l'expiration, l'acompte et les remboursements ; l'itération 18 y ajoute la réservation par le secrétariat et les patients d'établissement.

## Exécution proposée

| Point d'arrêt | Tâches | Contenu |
| --- | --- | --- |
| 1 | 1 à 3 | Trace, recette, **contrat** (OpenAPI, catalogue, sécurité, DAT, clients régénérés) : validation de l'utilisateur avant tout code de service |
| 2 | 4, 5 et 12 | Rendez-vous, réservation, annulation, déplacement, liste d'attente, suspensions, agenda, Gateway ; ancien modèle retiré ; **Keycloak 26.8.4** (correctif de l'image, D21, commit séparé) |
| 3 | 6 | Notification : SMS, rappels, préférences, notifications de l'application |
| 4 | 7 à 10 | Web patient, portail pro, applications mobiles, Keycloak (TOTP, clés d'accès), jeu de recette et E2E |
| 5 | 11 | Documentation, campagne, revue de fin, PR |

Chaque point d'arrêt : implémenteur neuf (Sonnet), avec un point d'avancement par `SendMessage` environ toutes les 5 minutes, délégation parallèle permise (au point d'arrêt 4 : web, mobile et Keycloak sont indépendants) ; validations unitaires des solutions touchées, intégration et pile complète sous WSL en une passe ; relecteur en contexte vierge (Opus) **une seule fois en fin d'itération** ; message de commit proposé à chaque point d'arrêt (Conventional Commits en anglais, corps `Iteration 16 (tasks x to y)`) avec la commande `git add` exacte, commit par l'utilisateur après relecture.

## Points ouverts (tranchés par l'utilisateur le 24/12/2026)

| N° | Question | Recommandation | Alternative | Décision |
| --- | --- | --- | --- | --- |
| 1 | Ancien agrégat `Appointment` (D1) | Retiré à cette itération (routes, événements, consommateurs, table ; aucune donnée de production) | Conservé à côté jusqu'à l'itération 18 (deux modèles, liste figée inchangée) | Recommandation retenue |
| 2 | Paiement en ligne (D5) | Paiement sur place seul ; rétention de 15 minutes, expiration, acompte et remboursements à l'itération 17 avec Payment | Rétention et expiration livrées ici (état `pending_payment` sans moyen de payer avant l'itération 17) | Recommandation retenue |
| 3 | Nom du patient dans l'agenda (D9) | « Patient » et code jusqu'à l'itération 18 (patients d'établissement) ; annulation par l'établissement incluse ici | Lecture du nom auprès de Patient à l'affichage de l'agenda (appel synchrone entre services, nouvelle route interne) | Recommandation retenue |
| 4 | Offre de la liste d'attente (D12) | Non exclusive : le créneau reste public, le premier qui réserve l'obtient (US-037 c2) | Créneau retenu 30 minutes pour l'inscrit (période `held`, libérée à l'échéance) | Recommandation retenue (non posée : lecture littérale de US-037 c2, à confirmer à la relecture du plan) |
| 5 | Portée des clés d'accès (D16) | Connexion sans mot de passe ni TOTP (la clé d'accès satisfait `mfa_required`), mot de passe et TOTP en secours, portail pro et Seneya Pro | Clé d'accès en second facteur seulement (mot de passe puis empreinte, à la place du TOTP) | Recommandation retenue |

## Historique du plan

| Date | Modification |
| --- | --- |
| 24/12/2026 | Plan rédigé (D1 à D20, ≈ 17 j/h) ; points ouverts 1 à 5 soumis à l'utilisateur |
| 24/12/2026 | Points ouverts tranchés par l'utilisateur : (1) ancien agrégat retiré (D1) ; (2) paiement sur place seul (D5) ; (3) « Patient » et code dans l'agenda jusqu'à l'itération 18 (D9) ; (5) clés d'accès sans mot de passe ni TOTP (D16) ; (4) offre non exclusive retenue par défaut (D12) |
| 24/12/2026 | Ajout de D21 et de la Task 12 (Keycloak 26.8.4) : scan Trivy de l'image Keycloak en échec (11 HIGH du système de base Red Hat 9.9), décision de l'utilisateur ; exécution au point d'arrêt 2, avant la Task 9 ; charge ≈ 17,5 j/h |
