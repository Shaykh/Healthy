# Healthy.Notification

Microservice de notifications de la plateforme Seneya (nom de code `Healthy`), **seul émetteur de SMS et d'e-mails**. Il consomme des événements d'intégration (comptes patients, professionnels, établissements, rendez-vous, facture), planifie les confirmations, rappels et offres, tient les notifications de l'application et les préférences des patients. Depuis l'itération 16, il publie un événement, `notification.delivery-failed`, par l'outbox.

L'ancienne entité `Notification` (cible, titre, corps, type) est encore écrite pour `patient.created` et `billing.invoice.created`, mais **plus aucune route ne la lit** (dette à solder à l'itération 18).

## Structure

```text
Healthy.Notification/
├── Healthy.Notification.slnx
├── src/
│   ├── Healthy.Notification.Api/             # Contrôleurs, configuration, health checks
│   ├── Healthy.Notification.Application/     # CQRS à décorateurs, gabarits, envois, handlers d'événements d'intégration
│   ├── Healthy.Notification.Domain/          # Envois planifiés, préférences, notifications de l'application
│   └── Healthy.Notification.Infrastructure/  # EF Core, PostgreSQL, tâche d'envoi, simulateur SMS, consommateur RabbitMQ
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
- `Authentication:Realms:Patients:Authority` et `Authentication:Realms:Professionals:Authority` (vides par défaut) et `Authentication:Audience` (`healthy-api`) : voir [docs/SECURITE.md](../docs/SECURITE.md), § 5 ;
- `Sms:Provider` et `Sms:FailureMode` (`none`, `provider_error`, `timeout`, `invalid_recipient` ; refusé en Production) ;
- `Notification:Delivery:Enabled` et `Notification:Delivery:RetryDelays` (tâche d'envoi toutes les 15 secondes, trois essais) ;
- `Notification:PatientWebBaseUrl` (lien de l'offre dans le SMS ; `HEALTHY_PATIENT_WEB_BASE_URL` en pile).

Les autres sections (CORS, limitation de débit, OpenTelemetry, nouvelles tentatives applicatives, magasin des messages traités) sont communes à toutes les API et décrites dans le [README racine](../README.md#configuration).

## Base de données et migrations

PostgreSQL, base `HealthyNotification`. Appliquer les migrations depuis `Healthy.Notification/src/Healthy.Notification.Api` :

```bash
dotnet ef database update --project ../Healthy.Notification.Infrastructure/Healthy.Notification.Infrastructure.csproj
```

La procédure pour tous les services (et le service `migrations` de la pile complète) est dans [docs/RUNBOOKS.md](../docs/RUNBOOKS.md#migrations-de-bases-de-données).

## API (itération 16)

Routes pour les patients. Contrat : [openapi.yaml](../docs/api-reference/openapi.yaml).

| Méthode | Route | Politique | Description |
| --- | --- | --- | --- |
| GET | `/api/v1/notifications` | POL-102 | `listMyNotifications` : mes notifications de l'application, paginées |
| PATCH | `/api/v1/notifications/{id}/read` | POL-102 | marquer comme lue |
| GET, PUT | `/api/v1/notification-preferences/me` | POL-120 | préférences `reminders` et `email` (`email` sans effet, masqué dans les clients) |

Un compte sans claim `patient_id` reçoit une liste vide, `404` au marquage et `403` aux préférences. Les tables `AppNotifications` et `NotificationPreferences` sont sous RLS par patient.

## Rendez-vous, rappels et offres (itération 16)

- **Consommés** : `appointment.booked`, `appointment.cancelled.v2`, `appointment.rescheduled.v2`, `appointment.slot-released`, et les projections `directory.establishment-settings-changed` (rappels), `directory.site-changed` et `staff.professional-profile-changed` (noms). Files `notification.<routing key>`.
- **Destinataire** : le responsable pour un proche (RG-039) ; téléphone lu dans `PatientContacts`.
- **SMS** : cinq gabarits de rendez-vous, ASCII, 160 caractères au plus, sans motif, spécialité ni acte. Chaque SMS envoyé crée une notification de l'application de même contenu.
- **Rappels** : `D-1@18:00` et `PT2H` par défaut, ceux de l'établissement en vigueur à la réservation ; préférence `reminders` lue à l'envoi.
- **Envois** : table `ScheduledNotifications` (`scheduled`, `sent`, `cancelled`, `failed`) ; trois essais puis `notification.delivery-failed` et la métrique `notification.delivery.failed`. Exploitation : [RUNBOOKS](../docs/RUNBOOKS.md#rappels-et-sms-en-échec).
- **Suppression de compte** (`patient.account-deleted`) : purge des notifications, des préférences et des envois en attente ; les envois déjà traités, sans texte ni téléphone, sont conservés.

## Paiement en ligne (itération 17)

- **Consommés** : `payment.failed`, `payment.refunded` et `appointment.expired` (files `notification.<routing key>`), destinataire `BookedByPatientId`.
- **Application seule** : échec, expiration, et annulation par le patient d'un rendez-vous jamais confirmé (`WasConfirmed` faux sur `appointment.cancelled.v2`).
- **SMS et application** : remboursement, non désactivable, texte selon la cause (`cancellation`, `unapplied_payment`, `manual`), sans acte, motif ni référence de paiement.
- **Envois** : mêmes `ScheduledNotifications` ; le montant (`AmountXof`) n'est gardé que jusqu'à la fin de l'envoi.

## E-mails (itération 12, D8)

Port `IEmailSender` (Application), adaptateur SMTP `SmtpEmailSender` (MailKit) et `SimulatorEmailSender` (mémoire) ; `Email:Provider` = `Smtp` (défaut, `localhost:1025`, Mailpit en développement) ou `Simulator` ; une valeur inconnue fait échouer le démarrage. Gabarits en français, texte brut, versionnés (`EmailTemplates`) : invitation, profil vérifié, profil refusé (motif), professionnel suspendu, établissement vérifié, refusé et suspendu (aux administrateurs actifs), alertes de soumission (à `Notification:VerificationTeamEmail`, ignorées si vide). Un envoi est dédupliqué par la table `EmailDeliveries` (`SourceEventId`, gabarit, destinataire opaque) ; les journaux ne contiennent ni adresse en clair (`k***@domaine`), ni objet, ni corps (donc jamais le lien d'invitation).

Les adresses arrivent par `staff.professional-registered` et `staff.member-invited` (classés `personal`), projetées dans `ProfessionalContacts` (transverse) et `EstablishmentAdmins` (RLS, alimentée par `staff.membership-changed`).

Onze files `notification.<routing key>` supplémentaires : `staff.professional-registered`, `staff.membership-changed`, `staff.member-invited`, `staff.professional-verified`, `staff.professional-rejected`, `staff.professional-suspended`, `staff.professional-submitted`, `directory.establishment-verified`, `-rejected`, `-suspended` et `-submitted`.

## Autres événements consommés

Comptes professionnels et établissements (e-mails, voir ci-dessus), comptes patients (SMS, voir ci-dessous), `patient.created` et `billing.invoice.created` (ancienne entité). Le contrat de chaque événement et les garanties de livraison sont le [catalogue des événements](../docs/events/catalogue-evenements.md). Chaque file a une file morte `<file>.dlq` ; rejeu : [docs/RUNBOOKS.md](../docs/RUNBOOKS.md). Le consommateur réserve chaque message (table `ProcessedIntegrationMessages`).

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
