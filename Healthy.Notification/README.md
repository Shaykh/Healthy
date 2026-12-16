# Healthy.Notification

Microservice de notifications du système de gestion hospitalière Seneya (nom de code `Healthy`). Il consomme huit événements d'intégration (patient créé, facture créée et six événements de rendez-vous), crée une notification par événement pour le patient concerné, puis stocke et sert ces notifications par API. Il ne publie aucun événement : il n'utilise pas l'outbox. Depuis l'itération 12 (D8), il est aussi **le seul émetteur d'e-mails** de la plateforme (voir « E-mails »).

Une notification porte : une cible (`TargetId`, `TargetType`, toujours `Patient` aujourd'hui), un titre, un corps, un type (`Type`, par exemple `PatientCreated`), une source (`Source` : `Patient`, `Appointment` ou `Billing`), l'identifiant de l'entité liée (`RelatedEntityId`), la date de l'événement (`OccurredAt`), la date de lecture (`ReadAt`) et l'identifiant de l'événement d'origine (`SourceEventId`). Les titres et les corps générés sont en anglais (le texte des notifications n'est pas traduit).

## Structure

```text
Healthy.Notification/
├── Healthy.Notification.slnx
├── src/
│   ├── Healthy.Notification.Api/             # Contrôleur, configuration, health checks
│   ├── Healthy.Notification.Application/     # CQRS à décorateurs : commande, requêtes, DTO, handlers d'événements d'intégration
│   ├── Healthy.Notification.Domain/          # Entité Notification, interface du repository
│   └── Healthy.Notification.Infrastructure/  # EF Core, PostgreSQL, repository, consommateur RabbitMQ
└── tests/
    ├── Healthy.Notification.Domain.Tests/
    ├── Healthy.Notification.Application.Tests/
    ├── Healthy.Notification.Infrastructure.Tests/
    ├── Healthy.Notification.Api.Tests/
    ├── Healthy.Notification.ArchitectureTests/
    └── Healthy.Notification.IntegrationTests/   # Docker requis (Testcontainers)
```

Les conventions communes (pipeline CQRS à décorateurs, `Result` / `Error`) sont décrites dans le [README racine](../README.md) et dans `CLAUDE.md`.

## Exécution

```bash
dotnet run --project Healthy.Notification/src/Healthy.Notification.Api/Healthy.Notification.Api.csproj
```

| Accès | Adresse |
| --- | --- |
| HTTP | <http://localhost:5171> |
| HTTPS | <https://localhost:7013> |
| Swagger (environnement `Development` uniquement) | <http://localhost:5171/swagger> |
| Pile complète en conteneurs (`docker-compose.full.yml`) | port hôte 5171 (le conteneur écoute sur 8080) |

L'infrastructure (PostgreSQL, RabbitMQ) doit tourner : `docker compose up -d` à la racine du dépôt.

## Configuration

Fichier `src/Healthy.Notification.Api/appsettings.json` :

- `ConnectionStrings:DefaultConnection` : base PostgreSQL `HealthyNotification` (`localhost:5432` par défaut) ;
- `ConnectionStrings:RabbitMQ` et `RabbitMQ:ExchangeName` (`healthy.exchange`) : consommation des événements ;
- `Authentication:Realms:Patients:Authority` et `Authentication:Realms:Professionals:Authority` (vides par défaut) et `Authentication:Audience` (`healthy-api`) : voir [docs/SECURITE.md](../docs/SECURITE.md), § 5.

Les autres sections (CORS, limitation de débit, OpenTelemetry, nouvelles tentatives applicatives, magasin des messages traités) sont communes à toutes les API et décrites dans le [README racine](../README.md#configuration).

## Base de données et migrations

PostgreSQL, base `HealthyNotification`. Appliquer les migrations depuis `Healthy.Notification/src/Healthy.Notification.Api` :

```bash
dotnet ef database update --project ../Healthy.Notification.Infrastructure/Healthy.Notification.Infrastructure.csproj
```

La procédure pour tous les services (et le service `migrations` de la pile complète) est dans [docs/RUNBOOKS.md](../docs/RUNBOOKS.md#migrations-de-bases-de-données).

## API

Routes de `NotificationsController`, disponibles sous `/api/notifications` et `/api/v1/notifications`. Toutes exigent la politique `RequireStaffMember` (rôles `admin`, `doctor`, `nurse`, `receptionist`, `billing_staff` ; le rôle `user` est refusé) ; le catalogue des politiques est dans [docs/SECURITE.md](../docs/SECURITE.md), § 2.

| Méthode | Route | Description |
| --- | --- | --- |
| GET | `/api/notifications/{id}` | Obtient une notification par identifiant |
| GET | `/api/notifications` | Liste paginée des notifications d'une cible (paramètre de requête obligatoire : `targetId` ; facultatifs : `targetType`, `type`, `unreadOnly`, `page` à 1 par défaut, `pageSize` à 20 par défaut) |
| PATCH | `/api/notifications/{id}/read` | Marque la notification comme lue (204) |

Un `targetId` absent ou vide est rejeté par la validation de la requête (`TargetId` ne peut pas être vide) : il n'existe pas de liste globale des notifications.

## E-mails (itération 12, D8)

Port `IEmailSender` (Application), adaptateur SMTP `SmtpEmailSender` (MailKit) et `SimulatorEmailSender` (mémoire) ; `Email:Provider` = `Smtp` (défaut, `localhost:1025`, Mailpit en développement) ou `Simulator` ; une valeur inconnue fait échouer le démarrage. Gabarits en français, texte brut, versionnés (`EmailTemplates`) : invitation, profil vérifié, profil refusé (motif), professionnel suspendu, établissement vérifié, refusé et suspendu (aux administrateurs actifs), alertes de soumission (à `Notification:VerificationTeamEmail`, ignorées si vide). Un envoi est dédupliqué par la table `EmailDeliveries` (`SourceEventId`, gabarit, destinataire opaque) ; les journaux ne contiennent ni adresse en clair (`k***@domaine`), ni objet, ni corps (donc jamais le lien d'invitation).

Les adresses arrivent par `staff.professional-registered` et `staff.member-invited` (classés `personal`), projetées dans `ProfessionalContacts` (transverse) et `EstablishmentAdmins` (RLS, alimentée par `staff.membership-changed`).

Onze files `notification.<routing key>` supplémentaires : `staff.professional-registered`, `staff.membership-changed`, `staff.member-invited`, `staff.professional-verified`, `staff.professional-rejected`, `staff.professional-suspended`, `staff.professional-submitted`, `directory.establishment-verified`, `-rejected`, `-suspended` et `-submitted`.

## Événements d'intégration

Le service ne publie rien. Il consomme **huit** événements, une file par routing key, tous traités par un handler d'intégration de la couche Application qui crée une notification (catalogue des événements, [§ 2.2](../docs/events/catalogue-evenements.md), lignes 4 à 11). Le contrat (enveloppe, fiche de chaque événement, garanties de livraison) est le [catalogue des événements](../docs/events/catalogue-evenements.md).

| File | Routing key | Type de notification (`Type`) |
| --- | --- | --- |
| `notification.patient.created` | `patient.created` | `PatientCreated` |
| `notification.billing.invoice.created` | `billing.invoice.created` | `InvoiceCreated` |
| `notification.appointment.created` | `appointment.created` | `AppointmentCreated` |
| `notification.appointment.confirmed` | `appointment.confirmed` | `AppointmentConfirmed` |
| `notification.appointment.rescheduled` | `appointment.rescheduled` | `AppointmentRescheduled` |
| `notification.appointment.cancelled` | `appointment.cancelled` | `AppointmentCancelled` |
| `notification.appointment.completed` | `appointment.completed` | `AppointmentCompleted` |
| `notification.appointment.noshow` | `appointment.noshow` | `AppointmentNoShow` |

**Idempotence** : le consommateur réserve chaque message avant traitement (magasin durable des messages traités, table `ProcessedIntegrationMessages`), et un index unique `IX_Notifications_SourceEventId_TargetId_Type_Unique` sur `(SourceEventId, TargetId, Type)` empêche de créer deux fois la notification d'un même événement : un doublon est traité comme un succès. Chaque file a une file de messages en échec (dead-letter queue, DLQ) `<file>.dlq` ; procédures d'exploitation (inspection et rejeu) : [docs/RUNBOOKS.md](../docs/RUNBOOKS.md).

## Tests

```bash
dotnet test Healthy.Notification/Healthy.Notification.slnx --filter "Category!=Integration"            # unitaires et architecture, sans Docker
dotnet test Healthy.Notification/Healthy.Notification.slnx --filter "FullyQualifiedName~ArchitectureTests"   # architecture seule
dotnet test Healthy.Notification/Healthy.Notification.slnx --filter "Category=Integration"             # Docker requis
```

Sur un poste Windows où Docker n'est disponible que sous WSL, voir la section « Tests » du [README racine](../README.md#tests).

## SMS (itération 13, D8)

Notification est le **seul émetteur de SMS** (port `ISmsSender`). `Sms:Provider` (`HEALTHY_SMS_PROVIDER`) vaut `Mailpit` par défaut : le **simulateur** dépose chaque SMS dans Mailpit (destinataire `<numéro sans +>@sms.seneya.local`, objet `SMS`, texte brut), lisible par l'API de Mailpit ; `Simulator` (mémoire) sert aux tests et est refusé en Production. **Aucun adaptateur HTTP d'agrégateur** à ce jour (contrat inconnu) : aucun SMS réel ne part.

- **Projection `patient_contacts`** (table `PatientContacts`) alimentée par `patient.registered` et `patient.phone-changed`, purgée à `patient.account-deleted` (numéro effacé, ligne conservée comme pierre tombale : un événement de contact tardif est ignoré, REV-13-003) ; événements `personal` consommés par Notification seule (règle 6.3).
- **SMS livrés** : changement de numéro (ancien et nouveau numéro), suppression demandée, suppression effective ; aucun SMS de bienvenue. Gabarits `fr` en ASCII de 160 caractères au plus.
- **Journal `sms_log`** (table `SmsLogs`) : numéro masqué, gabarit, statut `sent`, jamais le texte ; index unique d'idempotence.
- **Files** : `notification.patient.registered`, `.phone-changed`, `.deletion-requested`, `.account-deleted` (reprise à paliers puis `.dlq`).
