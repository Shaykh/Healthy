# Healthy.Appointment

Microservice de planification des rendez-vous du système de gestion hospitalière Seneya (nom de code `Healthy`). Il gère le cycle de vie d'un rendez-vous (création, confirmation, report, annulation, réalisation, absence du patient), refuse (409) le chevauchement de deux rendez-vous d'un même membre du personnel et publie un événement d'intégration à chaque changement d'état. Il n'appelle aucun autre service : `PatientId` et `StaffId` sont des identifiants que l'appelant fournit et que le service ne valide pas auprès de Patient ou de Staff.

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
- `Authentication:Realms:Patients:Authority` et `Authentication:Realms:Professionals:Authority` (vides par défaut) et `Authentication:Audience` (`healthy-api`) : voir [docs/SECURITE.md](../docs/SECURITE.md), § 5.

Les autres sections (CORS, limitation de débit, OpenTelemetry, nouvelles tentatives applicatives, outbox) sont communes à toutes les API et décrites dans le [README racine](../README.md#configuration).

## Base de données et migrations

PostgreSQL, base `HealthyAppointment`. Appliquer les migrations depuis `Healthy.Appointment/src/Healthy.Appointment.Api` :

```bash
dotnet ef database update --project ../Healthy.Appointment.Infrastructure/Healthy.Appointment.Infrastructure.csproj
```

La procédure pour tous les services (et le service `migrations` de la pile complète) est dans [docs/RUNBOOKS.md](../docs/RUNBOOKS.md#migrations-de-bases-de-données).

## API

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

Le service publie six événements, écrits dans l'outbox par les handlers d'événements de domaine (`IOutboxWriter`) ; il n'en consomme aucun. Le contrat (enveloppe, fiche de chaque événement, garanties) est le [catalogue des événements](../docs/events/catalogue-evenements.md), § 2.1 et § 4.

| Routing key | Déclencheur | Consommateurs |
| --- | --- | --- |
| `appointment.created` | Création | Notification |
| `appointment.confirmed` | Confirmation | Notification |
| `appointment.rescheduled` | Report | Notification |
| `appointment.cancelled` | Annulation | Notification, Billing |
| `appointment.completed` | Rendez-vous terminé | Notification, Billing |
| `appointment.noshow` | Absence du patient | Notification |

## Tests

```bash
dotnet test Healthy.Appointment/Healthy.Appointment.slnx --filter "Category!=Integration"            # unitaires et architecture, sans Docker
dotnet test Healthy.Appointment/Healthy.Appointment.slnx --filter "FullyQualifiedName~ArchitectureTests"   # architecture seule
dotnet test Healthy.Appointment/Healthy.Appointment.slnx --filter "Category=Integration"             # Docker requis
```

Sur un poste Windows où Docker n'est disponible que sous WSL, voir la section « Tests » du [README racine](../README.md#tests).
