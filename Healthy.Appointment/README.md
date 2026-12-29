# Healthy.Appointment

Microservice des rendez-vous de la plateforme Seneya (nom de code `Healthy`) : agenda des disponibilités (itération 15), puis réservation, annulation, déplacement, liste d'attente et offres (itération 16), retenue pour le paiement en ligne (itération 17). Il n'appelle aucun autre service : il lit des **projections** alimentées par les événements de Staff, Directory et Patient.

**Agenda (itération 15)** : plages récurrentes par jour, site et actes, blocages, créneaux libres **calculés à la demande** (jamais stockés), agenda du portail pro et de Seneya Pro, prochaine disponibilité publiée vers l'annuaire. Périodes occupées sous la contrainte d'exclusion `slots_no_overlap` (tous établissements).

**Réservation (itération 16)** : le rendez-vous (table `Appointments`) et sa période `booked` sont écrits dans la même transaction. Paiement sur place (et en ligne depuis l'itération 17, voir ci-dessous). Au plus 3 rendez-vous à venir par praticien, aucun chevauchement pour un patient (`appointments_patient_no_overlap`). L'ancien agrégat `Appointment`, ses routes `/api/appointments` et ses événements sont retirés.

**Isolation** : `Appointments` est sous RLS par établissement **ou** par patient et personnes à charge (`app.patient_id`) ; `WaitlistEntries` et `WaitlistOffers` sont sous RLS par patient. `guardianships`, `Listings`, `BookingConsents`, `BookingProfiles` et `ProfessionalStates` sont hors RLS (exceptions figées par les tests de modèle). Une portée système nommée `app.appointment_system` ne s'ouvre que pour les motifs `WaitlistSlotRelease`, `WaitlistOfferTask`, `ProfessionalSuspension`, `AccountDeletion`, `PaymentHoldExpiry` et `PaymentResult` (`BookingArchitectureTests`).

**Paiement en ligne (itération 17)** : avec `online`, le rendez-vous naît `pending_payment` et sa période est retenue (`held`) 15 minutes ; `payment.succeeded` le confirme, sinon il devient `expired` (un succès tardif le confirme si le créneau est libre, sinon `appointment.payment-unapplied`). Montant : acompte de l'acte, sinon pourcentage de l'établissement, sinon tarif ; figé. Appointment ne parle à Payment que par événements.

## Structure

```text
Healthy.Appointment/
├── Healthy.Appointment.slnx
├── src/
│   ├── Healthy.Appointment.Api/             # Contrôleurs, configuration, health checks
│   ├── Healthy.Appointment.Application/     # CQRS à décorateurs : commandes, requêtes, DTO, validateurs, handlers d'événements de domaine
│   ├── Healthy.Appointment.Domain/          # Rendez-vous, liste d'attente, agenda, événements de domaine
│   └── Healthy.Appointment.Infrastructure/  # EF Core, PostgreSQL, repository, outbox
└── tests/
    ├── Healthy.Appointment.Domain.Tests/
    ├── Healthy.Appointment.Application.Tests/
    ├── Healthy.Appointment.Infrastructure.Tests/
    ├── Healthy.Appointment.Api.Tests/
    ├── Healthy.Appointment.ArchitectureTests/
    └── Healthy.Appointment.IntegrationTests/   # Docker requis (Testcontainers)
```

Les conventions communes (pipeline CQRS à décorateurs, outbox, `Result` / `Error`) sont décrites dans le [README racine](../README.md) et dans `CLAUDE.md`.

## Exécution

```bash
dotnet run --project Healthy.Appointment/src/Healthy.Appointment.Api/Healthy.Appointment.Api.csproj
```

| Accès | Adresse |
| --- | --- |
| HTTP | <http://localhost:5164> |
| HTTPS | <https://localhost:7006> |
| Swagger (environnement `Development` uniquement) | <http://localhost:5164/swagger> |
| Pile complète en conteneurs (`docker-compose.full.yml`) | port hôte 5164 (le conteneur écoute sur 8080) |

L'infrastructure (PostgreSQL, RabbitMQ) doit tourner : `docker compose up -d` à la racine du dépôt.

## Configuration

Fichier `src/Healthy.Appointment.Api/appsettings.json` :

- `ConnectionStrings:DefaultConnection` : base PostgreSQL `HealthyAppointment` (`localhost:5432` par défaut) ;
- `ConnectionStrings:RabbitMQ` et `RabbitMQ:ExchangeName` (`healthy.exchange`) : publication des événements ;
- `Authentication:Realms:Patients:Authority` et `Authentication:Realms:Professionals:Authority` (vides par défaut) et `Authentication:Audience` (`healthy-api`) : voir [docs/SECURITE.md](../docs/SECURITE.md), § 5 ;
- `ConnectionStrings:AppointmentSystem` : connexion du **rôle système** `healthy_appointment_system` (mot de passe `HEALTHY_DB_APPOINTMENT_SYSTEM_PASSWORD`, `healthy_appointment_system_dev` en développement), réservée à la lecture des deux vues `professional_availability_windows` et `professional_occupied_periods` (chevauchement entre établissements, RG-033) ; sur un volume ou un cluster PostgreSQL déjà initialisé, le rôle se crée à la main : [docs/RUNBOOKS.md](../docs/RUNBOOKS.md#agenda-et-disponibilités-itération-15) ;
- `Agenda:TimeZone` (défaut `Africa/Abidjan`, RG-048) : fuseau des plages et des créneaux ;
- `Agenda:WaitlistOffers:Enabled` (défaut `true`) : tâche à la minute qui fait échoir les offres de liste d'attente (30 minutes) et passe à l'inscrit suivant ;
- `Booking:OnlinePaymentEnabled` (défaut `false`) : propose le paiement en ligne ; `Booking:PaymentHoldMinutes` (15) ; `Booking:PaymentExpiry:Enabled` (`true`, tâche d'expiration des retenues) ;
- `Agenda:NextAvailability:Enabled` (défaut `true`) : tâche horaire qui recalcule la prochaine disponibilité de chaque praticien ayant des plages et ne publie `appointment.slots-changed` que si la valeur change ; `false` la désactive (instance de maintenance, tests).

Les autres sections (CORS, limitation de débit, OpenTelemetry, nouvelles tentatives applicatives, outbox) sont communes à toutes les API et décrites dans le [README racine](../README.md#configuration).

## Base de données et migrations

PostgreSQL, base `HealthyAppointment`. Appliquer les migrations depuis `Healthy.Appointment/src/Healthy.Appointment.Api` :

```bash
dotnet ef database update --project ../Healthy.Appointment.Infrastructure/Healthy.Appointment.Infrastructure.csproj --context AppointmentDbContext
```

Le service a **deux contextes** (`AppointmentDbContext` et `AppointmentSystemDbContext`, lecture seule) : toute commande `dotnet ef` porte `--context AppointmentDbContext`. La migration `AddAgenda` accorde ses droits au rôle système **seulement si ce rôle existe déjà** : le créer avant la migration.

La procédure pour tous les services (et le service `migrations` de la pile complète) est dans [docs/RUNBOOKS.md](../docs/RUNBOOKS.md#migrations-de-bases-de-données).

## API de l'agenda (itération 15)

Contrat : [docs/api-reference/openapi.yaml](../docs/api-reference/openapi.yaml) (`x-service: Appointment`). Heures `HH:mm` à l'heure d'Abidjan ; erreurs `problem+json` à code stable `appointment.*`.

| Méthode | Route | Politique | Description |
| --- | --- | --- | --- |
| GET | `/api/v1/slots` | POL-100 (**anonyme**, limitée en débit) | `listAvailableSlots` : créneaux libres d'un praticien pour un acte (`professionalId` et `actId` obligatoires, `siteId`, `from`, `to` ; 7 jours par défaut, 31 au plus) ; praticien ou acte inconnu, acte supprimé ou non réservable en ligne, praticien inactif ou suspendu, **fiche non publiée** (REV-15-005), établissement suspendu ou sans mode de paiement proposable : rien n'est proposé |
| GET | `/api/v1/availability-rules` | POL-154 | `listAvailabilityRules` (filtres `professionalId`, `siteId`) |
| POST | `/api/v1/availability-rules` | POL-154 | `createAvailabilityRule` (`Idempotency-Key`) ; `409` `appointment.availability_overlap` avec la liste `conflicts` |
| PUT, DELETE | `/api/v1/availability-rules/{ruleId}` | POL-154 | `updateAvailabilityRule`, `deleteAvailabilityRule` |
| POST | `/api/v1/slots/block` | POL-154 | `blockSlots` (`Idempotency-Key`) ; `409` `appointment.block_has_appointments` avec la liste des rendez-vous, `appointment.block_overlap` |
| DELETE | `/api/v1/slots/block/{blockId}` | POL-154 | `unblockSlots` |
| GET | `/api/v1/agenda` | POL-153 | `getAgenda` : plages déroulées, blocages, rendez-vous (« Patient » et code, sans nom, jusqu'à l'itération 18) ; `from` et `to` obligatoires, 42 jours au plus |
| GET | `/api/v1/agenda/resources` | POL-153 | `getAgendaResources` : sites, praticiens (nom affiché) et actes de l'établissement actif, pour les écrans du portail pro et de Seneya Pro |

Droits (D7) : `practitioner` et `replacement` n'accèdent qu'à leur propre agenda ; `secretary`, `reception` (lecture seule) et `establishment_admin` à tout l'établissement actif ; un praticien hors établissement répond `404`, un confrère `403` `appointment.agenda_not_allowed`. Les routes de l'agenda exigent l'établissement actif (`X-Establishment-Id`, validé par la Gateway).

## API de la réservation (itération 16)

Routes sous `/api/v1`. Les créations et le déplacement portent `Idempotency-Key`. Un appel hors portée répond `404`.

| Méthode | Route | Politique | Description |
| --- | --- | --- | --- |
| GET | `/api/v1/booking-conditions` | POL-100 (anonyme) | `getBookingConditions` : tarif, modes de paiement (`on_site`, `online`), montant en ligne, délai d'annulation gratuite |
| POST | `/api/v1/appointments` | POL-150 | `bookAppointment` ; `409` `appointment.slot_unavailable` avec trois créneaux suivants |
| GET | `/api/v1/appointments/mine` | POL-120 | `listMyAppointments` (`scope`, `patientId`) |
| GET | `/api/v1/appointments/{id}` | POL-151 | `getAppointment` |
| POST | `/api/v1/appointments/{id}/cancel` | POL-152 | patient, responsable, ou praticien, remplaçant, secrétariat et accueil de l'établissement |
| POST | `/api/v1/appointments/{id}/reschedule` | POL-152 | patient seulement : même praticien, même acte, même établissement |
| POST | `/api/v1/waitlist` | POL-150 | inscription par praticien |
| GET | `/api/v1/waitlist/mine` | POL-120 | mes inscriptions |
| DELETE | `/api/v1/waitlist/{entryId}` | POL-150 | retrait |
| GET | `/api/v1/waitlist/offers/{offerId}` | POL-150 | offre ouverte ; `409` `appointment.offer_expired` ou `offer_taken` |
| GET | `/api/v1/support/accounts/{patientId}/appointments` | POL-193 | `supportListPatientAppointments` (itération 17) : date, praticien, lieu, statut, code, sans acte ni motif ; lecture par la vue `support_patient_appointments`, consultation journalisée |

Annuler ou déplacer libère la période et propose le créneau au premier inscrit (offre **non exclusive**, 30 minutes). La suspension d'un praticien ou d'un établissement bloque la réservation et, si `CancelUpcomingAppointments`, annule les rendez-vous à venir. Le motif d'annulation (texte libre, 500 caractères) n'est jamais publié ni journalisé.

## Événements d'intégration

Le service publie `appointment.slots-changed` et, depuis l'itération 16, `appointment.booked`, `appointment.cancelled.v2`, `appointment.rescheduled.v2` et `appointment.slot-released` (ancien modèle et ses six événements retirés, D1), écrits dans l'outbox (`IOutboxWriter`) ; il consomme les événements listés plus bas. Le contrat (enveloppe, fiche de chaque événement, garanties) est le [catalogue des événements](../docs/events/catalogue-evenements.md), § 2.1 et § 4.

| Routing key | Déclencheur | Consommateurs |
| --- | --- | --- |
| `appointment.slots-changed` | Changement de la prochaine disponibilité d'un praticien sur un site (plage, blocage, projection, tâche horaire) ; **publié seulement si la valeur change** | Directory (`next_available_at`) |

Les événements `appointment.booked`, `appointment.cancelled.v2`, `appointment.rescheduled.v2` et `appointment.slot-released` sont consommés par Notification.

Depuis l'itération 17, le service publie aussi `appointment.payment-requested`, `appointment.payment-unapplied`, `appointment.expired` et `appointment.admin-action-recorded`, consomme `payment.succeeded` et `payment.failed`, et publie `appointment.booked` à la confirmation. Migrations `AddOnlinePayment` et `AddSupportAppointmentsView`.

Consommés (projections, files `appointment.<routing key>`) : `patient.dependent-*`, `patient.registered`, `patient.profile-updated`, `patient.account-deleted`, `compliance.consent-granted`, `compliance.consent-revoked`, `directory.listing-changed`, `directory.establishment-suspended`, `staff.act-changed`, `staff.membership-changed`, `staff.professional-suspended`, `staff.professional-profile-changed`, `directory.establishment-settings-changed` et `directory.site-changed`. Les rattrapages sont dans le [RUNBOOKS](../docs/RUNBOOKS.md#rattrapage-des-projections-nouvelles).

## Tests

```bash
dotnet test Healthy.Appointment/Healthy.Appointment.slnx --filter "Category!=Integration"            # unitaires et architecture, sans Docker
dotnet test Healthy.Appointment/Healthy.Appointment.slnx --filter "FullyQualifiedName~ArchitectureTests"   # architecture seule
dotnet test Healthy.Appointment/Healthy.Appointment.slnx --filter "Category=Integration"             # Docker requis
```

Sur un poste Windows où Docker n'est disponible que sous WSL, voir la section « Tests » du [README racine](../README.md#tests).
