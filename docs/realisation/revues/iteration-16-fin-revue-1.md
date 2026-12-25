# Iteration 16 - Fin d'itération (taches 1 a 12) - Revue 1

**Base** : `d5ef9b51` ; périmètre : `git diff d5ef9b51` (commits jusqu'à `f0ed6346` et modifications non commitées) et fichiers non suivis · **Relecteur** : sous-agent relecteur · **Verdict** : Corrections requises (2 Bloquants, 10 Majeurs, 8 Mineurs)

> Revue réalisée le 24/12/2026 sur la branche `iteration/16_reservation`, avec l'assistance d'une IA : à relire avant décision.
>
> - **Revue par lecture seule.** Aucun build, test, WSL, Docker ni npm n'a été lancé (CI locale en cours sur le même dossier). Les défauts décrits sont déduits du code et **n'ont pas été reproduits**. Toutes les commandes des champs « Vérification » sont **non exécutées**.
> - **Références** : `planning/iteration-16-reservation-et-notifications.md` (D1 à D21), `docs/api-reference/openapi.yaml`, `docs/events/catalogue-evenements.md`, `docs/cadrage/HEALTHY-Securite.md`, spécifications Comptes et Rendez-vous, note et cahier de l'itération 16, `CLAUDE.md`.
> - **Exclus** : code généré (web, mobile), fichiers `.Designer.cs` et `*ModelSnapshot.cs`.
> - **Abréviations** : `HA` = `Healthy.Appointment/src/Healthy.Appointment`, `HN` = `Healthy.Notification/src/Healthy.Notification`, `HAT` = `Healthy.Appointment/tests/Healthy.Appointment`.

## Synthese

Le socle de la réservation est solide : rendez-vous et période occupée écrits ensemble, contraintes d'exclusion traduites, plafond de trois rendez-vous sous verrou, double RLS, `404` hors portée, événements, journaux et SMS sans donnée de santé, copie mobile chiffrée et sans acte.

Deux écarts bloquent la sortie :

- la suspension d'un praticien annule **toujours** ses rendez-vous à venir, même quand l'administrateur ne l'a pas demandé (REV-16-001). L'effet est irréversible : rendez-vous annulés et SMS partis ;
- le déplacement est ouvert aux professionnels, alors que le contrat et le document de sécurité le réservent au patient (REV-16-002).

Les Majeurs se concentrent sur la liste d'attente (003 à 006), les cas de concurrence et de reprise (007, 008) et des écarts au contrat ou au plan (009 à 012).

## Points

### REV-16-001 — Suspension d'un praticien : les rendez-vous sont annulés même sans demande d'annulation

**Gravite** : Bloquant
**Emplacement** : `HA.Application/IntegrationEvents/ProfessionalSuspendedIntegrationEventHandler.cs:45-63`
**Reference** : RG-015 (« les rendez-vous déjà pris sont maintenus […], sauf décision contraire »), US-014 c2, D10, catalogue `docs/events/catalogue-evenements.md:599`, CT-16-022
**Constat** : le gestionnaire appelle `canceller.CancelAsync` dès que le praticien est suspendu, sans lire `CancelUpcomingAppointments`. L'événement porte pourtant ce drapeau (`Healthy.Shared/src/Healthy.Shared.IntegrationEvents/Staff/ProfessionalSuspendedIntegrationEvent.cs:17`), Staff le transmet (`SuspendProfessionalCommandHandler.cs:40`) et sa valeur par défaut est `false`. Le gestionnaire voisin le respecte (`EstablishmentSuspendedIntegrationEventHandler.cs:50`). Les tests entérinent le défaut : `HAT.Application.Tests/Booking/WaitlistAndSuspensionTests.cs:162` et `:176`, ainsi que `HAT.IntegrationTests/Booking/BookingApiTests.cs:293`, publient l'événement sans drapeau et attendent `cancelled`. CT-16-022 est « OK (local) » alors que son volet « sans annulation » n'est testé que pour un établissement.
**Correction attendue** : n'annuler que si `integrationEvent.CancelUpcomingAppointments` est vrai ; garder le blocage des réservations dans les deux cas. Poser le drapeau à `true` dans les trois tests cités. Ajouter d'abord un test rouge : suspension avec `false`, rendez-vous conservé, aucun `appointment.cancelled.v2`, réservation refusée. Aligner la note (ligne 221) et le statut de CT-16-022.
**Verification** : `dotnet test Healthy.Appointment/Healthy.Appointment.slnx --filter "FullyQualifiedName~WaitlistAndSuspensionTests"`, puis sous WSL `--filter "FullyQualifiedName~BookingApiTests"` (non exécutées).
**Decision** : A corriger

### REV-16-002 — Déplacement d'un rendez-vous ouvert aux professionnels

**Gravite** : Bloquant
**Emplacement** : `HA.Application/Commands/RescheduleAppointment/RescheduleAppointmentCommandHandler.cs:44-48`
**Reference** : `openapi.yaml` `rescheduleAppointment` (« à cette itération, seul le patient (ou son responsable) déplace »), `docs/cadrage/HEALTHY-Securite.md:144`, D9, V12 de la note
**Constat** : sans `patient_id`, le gestionnaire accepte tout appelant dont l'établissement est actif (`guard.IsActiveEstablishment`). POL-152 admet `practitioner`, `replacement`, `secretary` et `reception` : ces rôles peuvent donc déplacer un rendez-vous par l'API, et le patient reçoit un SMS. La portée reste celle de leur établissement. Aucun test ne vérifie le refus.
**Correction attendue** : refuser l'appelant sans `patient_id` avec le code prévu au contrat pour une ressource hors portée (`404` `appointment.not_found`). Ajouter un test par rôle professionnel. Si l'ouverture est voulue, corriger d'abord le contrat et le document de sécurité.
**Verification** : `dotnet test Healthy.Appointment/Healthy.Appointment.slnx --filter "FullyQualifiedName~CancelAndRescheduleTests"` (non exécutée).
**Decision** : A corriger

### REV-16-003 — Liste d'attente : réinscription après échéance ou inscriptions concurrentes en erreur 500

**Gravite** : Majeur
**Emplacement** : `HA.Application/Commands/JoinWaitlist/JoinWaitlistCommandHandler.cs:40-50` ; `HA.Infrastructure/Persistence/Repositories/BookingProjectionRepositories.cs:35-43` ; `HA.Infrastructure/Migrations/20261224113158_AddBooking.cs:223-228` ; `HA.Infrastructure/Persistence/AppointmentUnitOfWork.cs:33-38`
**Reference** : RG-040, US-037, D12, `409` `appointment.already_on_waitlist` du contrat
**Constat** : une inscription dont `WantedTo` est passé garde le statut `active`. Le contrôle préalable l'ignore, mais l'index unique partiel (filtre `"Status" = 'active'`) la compte : la nouvelle inscription viole l'index. `Translate` ne connaît que `23P01`, donc `23505` remonte en `500`. L'ancienne inscription n'est plus listée : le patient ne peut pas la retirer et reste bloqué pour ce praticien. Deux inscriptions simultanées donnent le même `500` au lieu du `409`.
**Correction attendue** : clore l'inscription échue à la réinscription (ou par la tâche périodique) et traduire la violation de `IX_WaitlistEntries_PatientId_ProfessionalId` en `appointment.already_on_waitlist`. Tests d'intégration : réinscription après échéance (`201`), deux inscriptions concurrentes (un `201`, un `409`).
**Verification** : sous WSL, `dotnet test Healthy.Appointment/tests/Healthy.Appointment.IntegrationTests --filter "FullyQualifiedName~BookingApiTests"` (non exécutée).
**Decision** : A corriger

### REV-16-004 — Offres : deux offres ouvertes pour un même créneau, et passe de la tâche pouvant échouer en boucle

**Gravite** : Majeur
**Emplacement** : `HA.Application/Booking/WaitlistOfferService.cs:31-41` ; `HA.Application/Booking/WaitlistOfferExpiryService.cs:32-44`
**Reference** : RG-040, D12 (une offre à la fois, dans l'ordre d'inscription)
**Constat** : la documentation promet « jamais deux offres ouvertes pour un même créneau » (ligne 18), mais aucun contrôle ne le garantit. `WaitlistAndSuspensionTests.cs:80-81` obtient d'ailleurs deux offres de suite sur le même créneau.
- Cas réel : créneau offert à A, réservé sans offre par B, puis annulé par B dans les 30 minutes ; C reçoit une offre alors que celle de A est encore ouverte.
- Si ces deux offres sont traitées dans la même passe (échéances à moins d'une minute, ou reprise après un arrêt du service), la seconde recherche de candidat interroge la base, où l'offre ajoutée n'est pas encore enregistrée. Le même candidat est retenu deux fois, `IX_WaitlistOffers_EntryId_SlotId` est violé et toute la passe est annulée. Elle échoue de la même façon chaque minute, avec les autres offres du lot, tant que le créneau reste libre et à venir.
**Correction attendue** : ne pas créer d'offre si une offre ouverte non échue existe pour ce créneau, y compris parmi les entités suivies, et ne traiter chaque créneau qu'une fois par passe. Isoler l'échec d'une offre du reste du lot. Tests : B réserve puis annule, une seule offre ouverte ; deux offres échues du même créneau dans une passe.
**Verification** : `dotnet test Healthy.Appointment/Healthy.Appointment.slnx --filter "FullyQualifiedName~WaitlistAndSuspensionTests"` ; le second cas exige aussi un test d'intégration, le dépôt factice ne portant pas l'index unique (non exécutées).
**Decision** : A corriger

### REV-16-005 — Un inscrit n'est jamais prévenu une seconde fois pour le même créneau

**Gravite** : Majeur
**Emplacement** : `HA.Infrastructure/Persistence/Repositories/BookingProjectionRepositories.cs:55` ; `docs/realisation/recette/iteration-16.md`, pas-à-pas « Liste d'attente », étape 5
**Reference** : RG-040, US-037, CT-16-017
**Constat** : `ListCandidatesAsync` écarte tout inscrit ayant déjà reçu une offre pour ce `SlotId`, quel qu'en soit le statut. Or `SlotId` est déterministe (praticien, site, acte, début) : si le créneau est repris par un autre patient puis libéré de nouveau, l'inscrit n'est plus prévenu. L'étape 5 du cahier attend l'inverse (« Libérer de nouveau le créneau ; P2 ouvre la nouvelle offre ») et ne peut pas réussir après les étapes 3 et 4. Ni la note ni le plan ne mentionnent cette limite.
**Correction attendue** : limiter l'exclusion à la libération en cours (par exemple un identifiant de libération, l'index unique portant sur ce couple), ou faire accepter la limite par l'utilisateur, l'écrire dans la note et corriger le cahier. Test : offre, réservation par un tiers, annulation, nouvelle offre au premier inscrit.
**Verification** : `dotnet test Healthy.Appointment/Healthy.Appointment.slnx --filter "FullyQualifiedName~WaitlistAndSuspensionTests"` (non exécutée), puis étapes 3 à 5 du pas-à-pas.
**Decision** : A corriger

### REV-16-006 — Offres envoyées pour un créneau qui n'est plus réservable

**Gravite** : Majeur
**Emplacement** : `HA.Application/Commands/CancelAppointment/CancelAppointmentCommandHandler.cs:67-69` ; `HA.Application/Commands/RescheduleAppointment/RescheduleAppointmentCommandHandler.cs:88` ; `HA.Application/Booking/WaitlistOfferExpiryService.cs:36-41`
**Reference** : D3, D10, D12, US-037
**Constat** : avant d'offrir un créneau, le code vérifie au plus qu'il est libre et à venir. Il ne contrôle ni le délai minimal, ni la suspension, ni la publication, ni l'existence d'une plage réservable en ligne. Exemples : annulation une heure avant le rendez-vous avec un délai minimal de deux heures ; offre échue d'un praticien suspendu entre-temps. L'inscrit reçoit un SMS puis un refus.
**Correction attendue** : passer par la même validation que la réservation (`BookingPlanner`) avant de créer l'offre. Tests : délai minimal dépassé, praticien suspendu, plage supprimée ; aucune offre, aucun `appointment.slot-released`.
**Verification** : `dotnet test Healthy.Appointment/Healthy.Appointment.slnx --filter "FullyQualifiedName~WaitlistAndSuspensionTests"` (non exécutée).
**Decision** : A corriger

### REV-16-007 — Annulations et déplacements concurrents non sérialisés

**Gravite** : Majeur
**Emplacement** : `HA.Application/Commands/CancelAppointment/CancelAppointmentCommandHandler.cs:38-70` ; `HA.Application/Commands/RescheduleAppointment/RescheduleAppointmentCommandHandler.cs:40-91` ; `HA.Infrastructure/Persistence/Configurations/AppointmentConfiguration.cs:11-36`
**Reference** : RG-041, D3, `409` `appointment.invalid_transition` du contrat
**Constat** : `Appointment` n'a pas de jeton de concurrence, l'annulation ne prend pas le verrou du patient et le déplacement lit le rendez-vous avant de le prendre.
- Deux annulations simultanées (patient et secrétariat), ou une annulation suivie d'un déplacement parti avant : la période `Slots` a déjà disparu, EF lève `DbUpdateConcurrencyException`, non traduite par `AppointmentUnitOfWork`, d'où un `500`.
- Déplacement validé pendant une annulation : l'annulation réussit avec l'ancienne heure dans l'événement, le SMS et l'offre ; le nouveau créneau, réellement libéré, n'est pas proposé.
Aucun test de concurrence ne couvre ces cas.
**Correction attendue** : verrouiller puis relire le rendez-vous dans les deux commandes, ou ajouter un jeton (`xmin`) et traduire le conflit en `appointment.invalid_transition`. Tests d'intégration concurrents : annulation et annulation, annulation et déplacement.
**Verification** : sous WSL, `dotnet test Healthy.Appointment/tests/Healthy.Appointment.IntegrationTests --filter "FullyQualifiedName~BookingApiTests"` (non exécutée).
**Decision** : A corriger

### REV-16-008 — Envois planifiés : un échec d'enregistrement contamine le lot et provoque des SMS en double

**Gravite** : Majeur
**Emplacement** : `HN.Application/Appointments/NotificationDeliveryService.cs:43-55` ; `HN.Application/Sms/SmsDispatcher.cs:28-39` ; `HN.Application/Appointments/AppointmentNotificationOptions.cs:16-19`
**Reference** : D11, RG-039, US-033 c2, idempotence des envois
**Constat** :
- Les 50 envois d'une passe partagent un seul `DbContext`, et l'exception d'un envoi est avalée sans vider le suivi EF. Si la purge d'un compte supprime une ligne pendant le bail, `SaveChanges` échoue pour elle puis pour tous les envois suivants du lot.
- Le SMS part **avant** l'écriture de `sms_log`. Ces envois suivants partent donc sans trace, puis repartent après le bail, sans qu'un essai soit compté.
- Le bail de deux minutes couvre tout le lot, traité en séquence : un fournisseur lent peut le laisser expirer, et une autre instance reprend les mêmes envois.
- Le statut n'est pas relu entre la prise du lot et l'envoi : le rappel d'un rendez-vous annulé dans l'intervalle peut partir.
**Correction attendue** : une portée (donc un `DbContext`) par envoi, ou `ChangeTracker.Clear()` puis relecture après chaque échec ; relire statut et bail juste avant l'envoi ; prolonger le bail ou réduire le lot. Tests : ligne supprimée pendant le lot, les suivants partent une seule fois ; annulation entre la prise et l'envoi, aucun rappel.
**Verification** : `dotnet test Healthy.Notification/Healthy.Notification.slnx --filter "Category!=Integration"`, puis sous WSL `--filter "Category=Integration"` (non exécutées).
**Decision** : A corriger

### REV-16-009 — La suppression d'un compte patient n'a aucun effet dans Appointment

**Gravite** : Majeur
**Emplacement** : `HA.Infrastructure/DependencyInjection.cs:86-95` ; `docs/events/catalogue-evenements.md:595`
**Reference** : RG-007 (données administratives anonymisées), US-006, minimisation (`docs/cadrage/HEALTHY-Securite.md`)
**Constat** : Appointment ne consomme pas `patient.account-deleted`, et la note ne traite que Notification. Restent en base : les rendez-vous à venir, qui occupent l'agenda ; les inscriptions actives, qui retiennent des offres de 30 minutes pour un compte purgé ; le motif d'annulation en texte libre, sans échéance.
**Correction attendue** : faire arbitrer le sort des rendez-vous à venir par l'utilisateur ; consommer l'événement pour clore les inscriptions et effacer `CancellationReason` ; mettre le catalogue à jour d'abord. À défaut, consigner l'écart dans la note et dans les conditions avant mise en production (avis du DPO).
**Verification** : test d'intégration du consommateur, rejoué deux fois ; `git grep -n "PatientAccountDeleted" -- Healthy.Appointment` non vide.
**Decision** : A corriger

### REV-16-010 — Lectures et retrait de la liste d'attente non conformes au contrat

**Gravite** : Majeur
**Emplacement** : `HA.Api/Controllers/WaitlistController.cs:46-52` ; `HA.Application/Commands/LeaveWaitlist/LeaveWaitlistCommandHandler.cs:16-22` ; `HA.Application/Queries/ListMyAppointments/ListMyAppointmentsQueryValidator.cs:12` ; `HA.Domain/Booking/BookingErrors.cs:13-19`
**Reference** : `openapi.yaml` (`listMyWaitlistEntries`, `leaveWaitlist`, `listMyAppointments`, `cancelAppointment`) ; « contrat d'abord »
**Constat** :
- `listMyWaitlistEntries` ignore `patientId` : ni filtre, ni `404` hors portée ;
- `leaveWaitlist` rend `204` pour une inscription déjà retirée, au lieu de `404`, et transforme une inscription honorée en inscription retirée ;
- un `scope` inconnu est refusé par le validateur générique, pas par `appointment.invalid_query` : `BookingErrors.InvalidQuery` n'est appelé nulle part ;
- `appointment.invalid_cancellation` est absent d'`openapi.yaml` et des messages web et mobiles.
`ContractCoverageTests` ne compare que les routes et les politiques : il ne voit pas ces écarts.
**Correction attendue** : aligner le code, ou corriger d'abord le contrat puis régénérer les deux clients. Documenter et traduire `appointment.invalid_cancellation`. Un test d'API par cas.
**Verification** : `dotnet test Healthy.Appointment/tests/Healthy.Appointment.Api.Tests` (non exécutée) ; `git grep -n "invalid_cancellation" -- docs Healthy.Web Healthy.Mobile` non vide.
**Decision** : A corriger

### REV-16-011 — Motif d'annulation conservé mais lisible par personne

**Gravite** : Majeur
**Emplacement** : `HA.Domain/Aggregates/Appointment.cs:148` ; `HA.Application/Mappings/AppointmentMappingExtensions.cs:10`
**Reference** : V11 de la note (« lisible par le patient et l'établissement seulement ») ; minimisation des données
**Constat** : le texte libre, qui peut contenir une donnée de santé (écart assumé en V11), est enregistré en clair mais n'est rendu par aucune route. L'écart avait été accepté pour un usage qui n'existe pas : seul le risque reste.
**Correction attendue** : décision de l'utilisateur. Soit exposer le motif au patient et à l'établissement (contrat, réponse, tests d'accès), soit cesser de le demander et de l'enregistrer. Corriger V11 dans les deux cas.
**Verification** : test d'API du choix retenu ; relecture de V11.
**Decision** : A corriger

### REV-16-012 — D6 : portée patient ni nommée ni figée par un test

**Gravite** : Majeur
**Emplacement** : `planning/iteration-16-reservation-et-notifications.md` (D6, Task 4) ; `HAT.ArchitectureTests/BookingArchitectureTests.cs` ; note, lignes 823 et 881
**Reference** : D6, critère d'isolation, CT-16-023
**Constat** : le plan demande une portée patient « nommée et figée », la tâche est cochée, et la mesure atténue un risque classé Élevé. La note, le cahier et la matrice reconnaissent honnêtement qu'elle n'existe pas, mais sans correction, décision ni échéance : le traitement est insuffisant. La RLS par patient et les tests croisés existent ; la liste blanche `IgnoreQueryFilters` couvre une partie du besoin.
**Correction attendue** : ajouter un test d'architecture qui fige les types posant un contexte patient (`IEstablishmentContextAccessor.Use` avec un patient), ou faire accepter l'écart par l'utilisateur et décocher la tâche.
**Verification** : `dotnet test Healthy.Appointment/Healthy.Appointment.slnx --filter "FullyQualifiedName~ArchitectureTests"` (non exécutée) ; un usage ajouté hors liste fait échouer le test.
**Decision** : A corriger

### REV-16-013 — Proches déjà déclarés : limite absente des conditions de mise en production

**Gravite** : Mineur
**Emplacement** : `docs/realisation/implementation-notes/iteration-16.md:887-901` ; `docs/RUNBOOKS.md:631`
**Reference** : D7, D19
**Constat** : sans rattrapage de `guardianships`, un responsable ne peut pas réserver pour un proche déclaré avant le déploiement (`404`). Le runbook donne un contournement manuel, à faire par chaque responsable, mais la liste « unique » des conditions n'en parle pas.
**Correction attendue** : ajouter la condition, ou fournir une commande de republication dans Patient.
**Verification** : relecture de la liste.
**Decision** : A corriger

### REV-16-014 — Déplacement : période exclue inexacte et déplacement sur place accepté

**Gravite** : Mineur
**Emplacement** : `HA.Application/Commands/RescheduleAppointment/RescheduleAppointmentCommandHandler.cs:95` ; `HA.Domain/Aggregates/Appointment.cs:158-178`
**Reference** : D3, US-036
**Constat** : après une course perdue, `ListAlternativesAsync` reçoit `appointment.Start` et `appointment.End` déjà modifiés (ligne 78). La période exclue est donc la nouvelle, pas l'ancienne : les alternatives peuvent omettre des créneaux libres. Par ailleurs, déplacer vers le même créneau est accepté : événement, SMS et offre d'un créneau toujours occupé.
**Correction attendue** : passer `released.Start` et `released.End` ; refuser un déplacement sans changement. Un test pour chaque cas.
**Verification** : `dotnet test Healthy.Appointment/Healthy.Appointment.slnx --filter "FullyQualifiedName~CancelAndRescheduleTests"` (non exécutée).
**Decision** : A corriger

### REV-16-015 — Portée système ouverte plus largement que nécessaire

**Gravite** : Mineur
**Emplacement** : `CancelAppointmentCommandHandler.cs:37` ; `RescheduleAppointmentCommandHandler.cs:39` ; `ProfessionalSuspendedIntegrationEventHandler.cs:58` ; `EstablishmentSuspendedIntegrationEventHandler.cs:33`
**Reference** : D6, moindre privilège
**Constat** : l'annulation et le déplacement ouvrent la portée système avant de lire le rendez-vous et de contrôler les droits : la RLS ne double plus le garde applicatif à ce moment. Le garde reste correct, aucune fuite n'a été trouvée. Les deux gestionnaires de suspension ouvrent `WaitlistSlotRelease` alors que `UpcomingAppointmentsCanceller` ne crée aucune offre ; ses commentaires (ligne 8) et ceux du gestionnaire (ligne 57) disent le contraire.
**Correction attendue** : n'ouvrir la portée qu'autour de `OfferAsync` ; la retirer des suspensions et corriger les commentaires.
**Verification** : tests d'architecture et `BookingRlsAndConstraintTests` (non exécutés).
**Decision** : A corriger

### REV-16-016 — Offre dont le créneau est déjà pris : code de refus différent du contrat

**Gravite** : Mineur
**Emplacement** : `HA.Application/Commands/BookAppointment/BookAppointmentCommandHandler.cs:72-74`, à comparer à `:126`
**Reference** : US-037 c2, `appointment.offer_taken`
**Constat** : avec `waitlistOfferId`, un créneau déjà occupé donne `appointment.slot_unavailable` au contrôle préalable et `appointment.offer_taken` seulement en cas de course.
**Correction attendue** : rendre `offer_taken` dans les deux cas quand une offre est fournie ; ajouter un test.
**Verification** : `dotnet test Healthy.Appointment/Healthy.Appointment.slnx --filter "FullyQualifiedName~BookAppointmentCommandHandlerTests"` (non exécutée).
**Decision** : A corriger

### REV-16-017 — Prochaine disponibilité annoncée pour un établissement non réservable en ligne

**Gravite** : Mineur
**Emplacement** : `HA.Application/Agenda/NextAvailabilityRecalculator.cs:121-123`, à comparer à `HA.Application/Queries/ListAvailableSlots/ListAvailableSlotsQueryHandler.cs:88`
**Reference** : D5
**Constat** : le recalcul ne tient compte que de la suspension. Un établissement sans paiement sur place garde donc une prochaine disponibilité dans l'annuaire, alors que la liste des créneaux est vide.
**Correction attendue** : traiter `OnSitePaymentAllowed = false` comme une absence de disponibilité ; ajouter un test.
**Verification** : `dotnet test Healthy.Appointment/Healthy.Appointment.slnx --filter "Category!=Integration"` (non exécutée).
**Decision** : A corriger

### REV-16-018 — Web patient : une réponse 401 ou 429 fait oublier la clé d'idempotence

**Gravite** : Mineur
**Emplacement** : `Healthy.Web/projects/patient-web/src/app/core/intent-keys.ts:45-47`
**Reference** : US-031 c4 ; comportement mobile, `Healthy.Mobile/src/Healthy.Mobile.Core/Appointments/IdempotencyKeys.cs:22`
**Constat** : tout `4xx` est jugé définitif. Après une coupure réseau dont l'issue est inconnue, un `401` ou un `429` à la nouvelle tentative ne dit rien de la première demande, mais efface la clé. L'essai suivant reçoit un refus (« créneau pris ») pour un rendez-vous que le patient a peut-être déjà. Les contraintes de base empêchent le doublon. Le mobile exclut le `401`, pas le `429`.
**Correction attendue** : garder la clé pour `401` et `429`, sur le web et sur mobile ; ajouter les tests.
**Verification** : `cd Healthy.Web; npx ng test patient-web --watch=false` et `dotnet test Healthy.Mobile/tests/Healthy.Mobile.Core.Tests` (non exécutées).
**Decision** : A corriger

### REV-16-019 — Commentaires inexacts et collision du code de rendez-vous

**Gravite** : Mineur
**Emplacement** : `CancelAppointmentCommandValidator.cs:5` ; `CancelAppointmentCommandHandler.cs:17` ; `HA.Infrastructure/Persistence/AppointmentDbContext.cs:21` ; `BookAppointmentCommandHandler.cs:103`
**Reference** : conventions de documentation de `CLAUDE.md`
**Constat** : le validateur annonce un plafond de 500 caractères qu'il ne contrôle pas (le domaine le fait) ; l'annulation cite RG-042, qui concerne l'absence ; le contexte EF décrit encore l'ancien agrégat. Une collision du code aléatoire sur l'index unique donnerait un `500` (très rare).
**Correction attendue** : corriger les trois commentaires ; retirer un nouveau code en cas de collision, ou consigner le risque.
**Verification** : relecture.
**Decision** : A corriger

### REV-16-020 — Note, cahier et matrice désynchronisés

**Gravite** : Mineur
**Emplacement** : `docs/realisation/implementation-notes/iteration-16.md:80` et `:871` ; `docs/realisation/recette/matrice-tracabilite.md`, section « Iteration 16 »
**Reference** : règles de réalisation (note à jour), D20
**Constat** :
- la note indique « Step 3 de la Task 9, sur téléphone, à faire », alors que la campagne est consignée et la case du plan cochée ;
- l'état constaté cite 59 parcours E2E, la dernière pile en donne 64 (ligne 863) ;
- la matrice laisse « manuel à jouer » pour CT-16-013, 031 et 034, « OK » dans le cahier, et ne reflète pas les résultats sur téléphone de CT-16-018, 029 et 030.
**Correction attendue** : aligner les trois documents, y compris CT-16-022 après REV-16-001.
**Verification** : comparaison des statuts, cas par cas.
**Decision** : A corriger

## Arbitrage (24/12/2026)

Les 20 points sont retenus. REV-16-001 et 002 ont été confirmés dans le code par l'orchestrateur. Décisions de l'utilisateur :

| Point | Décision |
| --- | --- |
| REV-16-005 | Chaque libération du créneau donne droit à une nouvelle offre au même inscrit |
| REV-16-009 | À la suppression définitive du compte : rendez-vous à venir annulés, créneaux libérés, inscriptions closes, motifs d'annulation effacés ; même règle pour un proche anonymisé faute d'autre responsable |
| REV-16-011 | Le motif d'annulation est affiché dans le détail du rendez-vous, au patient (ou responsable) et à l'établissement seulement ; texte libre conservé (V11) |

Décision de l'orchestrateur : REV-16-012, ajouter le test d'architecture demandé par le plan.

## Points verifies sans remarque

- **Réservation** : rendez-vous et période `booked` dans un même enregistrement ; `23P01` traduit selon la contrainte ; plafond de trois rendez-vous et chevauchement contrôlés sous verrou par patient ; tests de concurrence présents (`BookingApiTests.cs:85` et `:122`).
- **Isolation** : double politique RLS, `WITH CHECK`, portée système en lecture seule sur `Appointments`, motifs figés, tests croisés entre établissements et patients ; `404` hors portée à la lecture et à l'annulation.
- **Données de santé** : événements sans motif ni libellé ; journaux par identifiants, numéro masqué ; SMS en ASCII, 160 caractères au plus, sans acte ni motif ; fichier de calendrier sans acte.
- **Notification** : clés uniques contre le rejeu, rappels annulés et replanifiés, trois essais, événement et métrique d'échec ; purge du contact après le SMS de confirmation.
- **Mobile** : copie des rendez-vous chiffrée, liée au compte et effacée avec la session ; écriture tardive neutralisée ; agenda de Seneya Pro et annuaire effacés à la déconnexion et à la nouvelle connexion, avec tests (fichiers non suivis à ajouter au commit).
- **Web** : la condition 9 de la note (`sessionStorage`) est décrite exactement ; son report avant la mise en production est jugé suffisant. Bandeau de session perdue présent sur le portail pro.
- **Keycloak** : TOTP exigé à la réinitialisation du mot de passe, clé d'accès conditionnée au facteur réellement utilisé, sessions fermées par Staff, image épinglée par digest.
- **Passerelle et CI** : routes conformes à D17 ; projets d'intégration touchés présents dans le job `integration`.
- **Tests retirés** : ils portaient sur l'ancien modèle ; la justification est écrite dans la note (D1).

## Limites de la revue

- Rien n'a été exécuté : le relecteur ne confirme aucun résultat de test consigné dans la note.
- Lecture partielle : styles et traductions web, pages XAML, scénarios `Seed` et E2E, corps des tests Notification et Keycloak (noms et cas couverts surtout), DAT, `Healthy.Billing`.
- Non contrôlé : exactitude des clients générés, rendu des écrans, manifestes `deploy/k8s` sur un cluster.
