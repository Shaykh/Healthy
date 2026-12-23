# Healthy.Appointment

Microservice de planification des rendez-vous du système de gestion hospitalière Seneya (nom de code `Healthy`). Il gère le cycle de vie d'un rendez-vous (création, confirmation, report, annulation, réalisation, absence du patient), refuse (409) le chevauchement de deux rendez-vous d'un même membre du personnel et publie un événement d'intégration à chaque changement d'état. Il n'appelle aucun autre service : `PatientId` et `StaffId` sont des identifiants que l'appelant fournit et que le service ne valide pas auprès de Patient ou de Staff.

**Agenda et disponibilités (itération 15)** : à côté de cet ancien agrégat (refonte à l'itération 16), le service tient l'agenda de la plateforme : plages récurrentes par jour, site et actes, blocages, créneaux libres **calculés à la demande** (jamais stockés), agenda du portail pro et de Seneya Pro, prochaine disponibilité publiée vers l'annuaire. Tables sous RLS par établissement ; périodes occupées sous la contrainte d'exclusion `slots_no_overlap` (tous établissements) ; projections alimentées par les événements de Staff et de Directory. Il n'y a **pas encore de rendez-vous** dans l'agenda (itération 16).

## Structure

```text
Healthy.Appointment/
├── Healthy.Appointment.slnx
├── src/
│   ├── Healthy.Appointment.Api/             # Contrôleur, configuration, health checks
│   ├── Healthy.Appointment.Application/     # CQRS à décorateurs : commandes, requêtes, DTO, validateurs, handlers d'événements de domaine
│   ├── Healthy.Appointment.Domain/          # Agrégat Appointment, objets-valeurs (AppointmentTime, AppointmentStatus…), événements de domaine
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
| GET | `/api/v1/slots` | POL-100 (**anonyme**, limitée en débit) | `listAvailableSlots` : créneaux libres d'un praticien pour un acte (`professionalId` et `actId` obligatoires, `siteId`, `from`, `to` ; 7 jours par défaut, 31 au plus) ; praticien ou acte inconnu, acte supprimé ou non réservable en ligne, praticien inactif ou suspendu : liste vide (aucun critère de publication de la fiche, limite 13 de la note) |
| GET | `/api/v1/availability-rules` | POL-154 | `listAvailabilityRules` (filtres `professionalId`, `siteId`) |
| POST | `/api/v1/availability-rules` | POL-154 | `createAvailabilityRule` (`Idempotency-Key`) ; `409` `appointment.availability_overlap` avec la liste `conflicts` |
| PUT, DELETE | `/api/v1/availability-rules/{ruleId}` | POL-154 | `updateAvailabilityRule`, `deleteAvailabilityRule` |
| POST | `/api/v1/slots/block` | POL-154 | `blockSlots` (`Idempotency-Key`) ; `409` `appointment.block_has_appointments` avec la liste des rendez-vous, `appointment.block_overlap` |
| DELETE | `/api/v1/slots/block/{blockId}` | POL-154 | `unblockSlots` |
| GET | `/api/v1/agenda` | POL-153 | `getAgenda` : plages déroulées, blocages, rendez-vous (vide avant l'itération 16) ; `from` et `to` obligatoires, 42 jours au plus |
| GET | `/api/v1/agenda/resources` | POL-153 | `getAgendaResources` : sites, praticiens (nom affiché) et actes de l'établissement actif, pour les écrans du portail pro et de Seneya Pro |

Droits (D7) : `practitioner` et `replacement` n'accèdent qu'à leur propre agenda ; `secretary`, `reception` (lecture seule) et `establishment_admin` à tout l'établissement actif ; un praticien hors établissement répond `404`, un confrère `403` `appointment.agenda_not_allowed`. Les routes de l'agenda exigent l'établissement actif (`X-Establishment-Id`, validé par la Gateway).

## API de l'ancien agrégat

Routes de `AppointmentsController`, disponibles sous `/api/appointments` et `/api/v1/appointments`. Toutes exigent la politique `RequireReceptionistOrAbove` (rôles `admin`, `doctor`, `nurse`, `receptionist`) ; le catalogue des politiques est dans [docs/SECURITE.md](../docs/SECURITE.md), § 2.

| Méthode | Route | Description |
| --- | --- | --- |
| GET | `/api/appointments/{id}` | Obtient un rendez-vous par identifiant |
| GET | `/api/appointments/patient/{patientId}` | Liste les rendez-vous d'un patient |
| GET | `/api/appointments/staff/{staffId}` | Liste les rendez-vous d'un membre du personnel |
| GET | `/api/appointments/date-range` | Liste les rendez-vous d'une période (paramètres de requête `startDate` et `endDate` obligatoires, `patientId` et `staffId` facultatifs) |
| POST | `/api/appointments` | Crée un rendez-vous (corps : `patientId`, `staffId`, `startTime`, `endTime`, `staffCode`, `notes` facultatif) ; 409 en cas de chevauchement |
| POST | `/api/appointments/{id}/confirm` | Confirme le rendez-vous |
| POST | `/api/appointments/{id}/cancel` | Annule le rendez-vous (corps : `reason`) |
| PUT | `/api/appointments/{id}/reschedule` | Reporte le rendez-vous (corps : `newStartTime`, `newEndTime`) ; 409 en cas de chevauchement |
| PUT | `/api/appointments/{id}/notes` | Met à jour les notes (corps : `notes`) |
| POST | `/api/appointments/{id}/complete` | Marque le rendez-vous comme terminé |
| POST | `/api/appointments/{id}/no-show` | Marque le patient comme absent |

Règles de domaine :

- statuts : `Scheduled`, `Confirmed`, `Completed`, `Cancelled`, `NoShow` ; transitions autorisées : `Scheduled` vers `Confirmed` ou `Cancelled`, `Confirmed` vers `Completed`, `Cancelled` ou `NoShow` ; les trois autres statuts sont terminaux ;
- un rendez-vous doit commencer avant sa fin et, à la création, ne pas être dans le passé ; un rendez-vous annulé ou terminé ne peut plus être reporté ;
- le code du rendez-vous est généré à l'enregistrement (année sur deux chiffres, `staffCode`, numéro d'ordre sur quatre chiffres) ;
- il n'existe pas de route de suppression : l'annulation passe par `cancel`.

## Événements d'intégration

Le service publie sept événements, écrits dans l'outbox (`IOutboxWriter`) ; il en consomme six depuis l'itération 15. Le contrat (enveloppe, fiche de chaque événement, garanties) est le [catalogue des événements](../docs/events/catalogue-evenements.md), § 2.1 et § 4.

| Routing key | Déclencheur | Consommateurs |
| --- | --- | --- |
| `appointment.created` | Création | Notification |
| `appointment.confirmed` | Confirmation | Notification |
| `appointment.rescheduled` | Report | Notification |
| `appointment.cancelled` | Annulation | Notification, Billing |
| `appointment.completed` | Rendez-vous terminé | Notification, Billing |
| `appointment.noshow` | Absence du patient | Notification |
| `appointment.slots-changed` | Changement de la prochaine disponibilité d'un praticien sur un site (plage, blocage, projection, tâche horaire) ; **publié seulement si la valeur change** | Directory (`next_available_at`) |

Consommés (projections de l'agenda, files `appointment.<routing key>`) : `staff.act-changed`, `staff.membership-changed`, `staff.professional-suspended`, `staff.professional-profile-changed`, `directory.establishment-settings-changed` et `directory.site-changed`. Les sites existants avant la mise en service du consommateur se rattrapent par `dotnet Healthy.Directory.Api.dll publish-sites`.
## Tests

```bash
dotnet test Healthy.Appointment/Healthy.Appointment.slnx --filter "Category!=Integration"            # unitaires et architecture, sans Docker
dotnet test Healthy.Appointment/Healthy.Appointment.slnx --filter "FullyQualifiedName~ArchitectureTests"   # architecture seule
dotnet test Healthy.Appointment/Healthy.Appointment.slnx --filter "Category=Integration"             # Docker requis
```

Sur un poste Windows où Docker n'est disponible que sous WSL, voir la section « Tests » du [README racine](../README.md#tests).
