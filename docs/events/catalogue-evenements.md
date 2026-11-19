# Catalogue des événements d'intégration

Contrat asynchrone de référence de la solution Healthy. Il décrit l'**existant** (itération 00, base `21f70db`). Toute évolution d'un événement, d'une file ou d'une garantie de livraison est d'abord consignée ici, puis implémentée (règle 3 de [planning/README.md](../../planning/README.md)).

## Sommaire

1. [Portée et topologie](#1-portée-et-topologie)
2. [Table de routage](#2-table-de-routage)
3. [Enveloppe actuelle](#3-enveloppe-actuelle)
4. [Fiches des événements](#4-fiches-des-événements)
5. [Garanties de livraison (état actuel)](#5-garanties-de-livraison-état-actuel)

---

## 1. Portée et topologie

| Élément | Valeur |
| --- | --- |
| Courtier | RabbitMQ (`rabbitmq:3-management-alpine`) |
| Exchange principal | `healthy.exchange` : type `topic`, durable, sans suppression automatique. Nom surchargeable par `RabbitMQ:ExchangeName`. |
| Exchange de rebut (DLX) | `healthy.dlx` : type `direct`, durable. Nom **constant** dans `RabbitMQIntegrationEventConsumerHost`. |
| Files | Une file durable par abonnement, liée à `healthy.exchange` par la clé de routage de l'abonnement. |
| Files de rebut (DLQ) | `<file>.dlq` (suffixe `.dlq` configurable), liée à `healthy.dlx` avec pour clé son propre nom. La file principale porte `x-dead-letter-exchange=healthy.dlx` et `x-dead-letter-routing-key=<file>.dlq`. |
| Publication | Uniquement par **outbox transactionnelle** : un gestionnaire d'événement de domaine écrit dans `OutboxMessages` (même transaction que les données), puis `OutboxProcessorHostedService` publie. Aucun gestionnaire de domaine n'utilise `IMessagePublisher`. |
| Producteurs | Appointment, Billing, Inventory, MedicalRecords, Patient, Staff (6 services). |
| Consommateurs | Billing, MedicalRecords, Notification. |

Les événements sont définis dans `Healthy.Shared/src/Healthy.Shared.IntegrationEvents/` et sérialisés en JSON (`System.Text.Json`, options par défaut).

## 2. Table de routage

### 2.1 Publications (16 événements)

| Clé de routage | Événement | Producteur | Gestionnaire producteur (écrit dans l'outbox) | Consommé |
| --- | --- | --- | --- | --- |
| `appointment.created` | `AppointmentCreatedIntegrationEvent` | Appointment | `AppointmentCreatedEventHandler` | Notification |
| `appointment.confirmed` | `AppointmentConfirmedIntegrationEvent` | Appointment | `AppointmentConfirmedEventHandler` | Notification |
| `appointment.rescheduled` | `AppointmentRescheduledIntegrationEvent` | Appointment | `AppointmentRescheduledEventHandler` | Notification |
| `appointment.cancelled` | `AppointmentCancelledIntegrationEvent` | Appointment | `AppointmentCancelledEventHandler` | Notification, Billing |
| `appointment.completed` | `AppointmentCompletedIntegrationEvent` | Appointment | `AppointmentCompletedEventHandler` | Notification, Billing |
| `appointment.noshow` | `AppointmentNoShowIntegrationEvent` | Appointment | `AppointmentNoShowEventHandler` | Notification |
| `billing.invoice.created` | `InvoiceCreatedIntegrationEvent` | Billing | `InvoiceCreatedEventHandler` | Notification |
| `billing.invoice.updated` | `InvoiceUpdatedIntegrationEvent` | Billing | `InvoiceUpdatedEventHandler` | aucun |
| `inventory.item.created` | `ItemCreatedIntegrationEvent` | Inventory | `InventoryItemCreatedEventHandler` | aucun |
| `inventory.item.updated` | `ItemUpdatedIntegrationEvent` | Inventory | `InventoryItemUpdatedEventHandler` | aucun |
| `medicalrecords.record.created` | `MedicalRecordCreatedIntegrationEvent` | MedicalRecords | `MedicalRecordCreatedEventHandler` | aucun |
| `medicalrecords.record.updated` | `MedicalRecordUpdatedIntegrationEvent` | MedicalRecords | `MedicalRecordUpdatedEventHandler` | aucun |
| `patient.created` | `PatientCreatedIntegrationEvent` | Patient | `PatientCreatedEventHandler` | Notification, MedicalRecords |
| `patient.updated` | `PatientUpdatedIntegrationEvent` | Patient | `PatientUpdatedEventHandler` | aucun |
| `staff.staff.created` | `StaffCreatedIntegrationEvent` | Staff | `StaffCreatedEventHandler` | aucun |
| `staff.staff.updated` | `StaffUpdatedIntegrationEvent` | Staff | `StaffUpdatedEventHandler` | aucun |

Six événements sont consommés par plusieurs services ; huit ne sont consommés par personne (publiés pour usage futur).

### 2.2 Abonnements (11)

Source : `git grep -n "AddSubscription<" -- "*/src/*.cs"`.

| # | Service | File | Clé de routage | Événement | Gestionnaire (Application) | Magasin d'idempotence |
| --- | --- | --- | --- | --- | --- | --- |
| 1 | Billing | `billing.appointment.completed` | `appointment.completed` | `AppointmentCompletedIntegrationEvent` | `AppointmentCompletedIntegrationEventHandler` : crée une facture brouillon si absente | EF Core (`BillingDbContext`) |
| 2 | Billing | `billing.appointment.cancelled` | `appointment.cancelled` | `AppointmentCancelledIntegrationEvent` | `AppointmentCancelledIntegrationEventHandler` : annule la facture brouillon | EF Core (`BillingDbContext`) |
| 3 | MedicalRecords | `medicalrecords.patient.created` | `patient.created` | `PatientCreatedIntegrationEvent` | `PatientCreatedIntegrationEventHandler` : crée le dossier initial « Registration » | **Mémoire** |
| 4 | Notification | `notification.patient.created` | `patient.created` | `PatientCreatedIntegrationEvent` | `PatientCreatedIntegrationEventHandler` | **Mémoire** |
| 5 | Notification | `notification.billing.invoice.created` | `billing.invoice.created` | `InvoiceCreatedIntegrationEvent` | `InvoiceCreatedIntegrationEventHandler` | **Mémoire** |
| 6 | Notification | `notification.appointment.cancelled` | `appointment.cancelled` | `AppointmentCancelledIntegrationEvent` | `AppointmentCancelledIntegrationEventHandler` | **Mémoire** |
| 7 | Notification | `notification.appointment.completed` | `appointment.completed` | `AppointmentCompletedIntegrationEvent` | `AppointmentCompletedIntegrationEventHandler` | **Mémoire** |
| 8 | Notification | `notification.appointment.created` | `appointment.created` | `AppointmentCreatedIntegrationEvent` | `AppointmentCreatedIntegrationEventHandler` | **Mémoire** |
| 9 | Notification | `notification.appointment.confirmed` | `appointment.confirmed` | `AppointmentConfirmedIntegrationEvent` | `AppointmentConfirmedIntegrationEventHandler` | **Mémoire** |
| 10 | Notification | `notification.appointment.rescheduled` | `appointment.rescheduled` | `AppointmentRescheduledIntegrationEvent` | `AppointmentRescheduledIntegrationEventHandler` | **Mémoire** |
| 11 | Notification | `notification.appointment.noshow` | `appointment.noshow` | `AppointmentNoShowIntegrationEvent` | `AppointmentNoShowIntegrationEventHandler` | **Mémoire** |

Chaque abonnement a sa DLQ : `<file>.dlq` (11 DLQ).

## 3. Enveloppe actuelle

Il n'existe pas d'enveloppe applicative : le corps AMQP est directement le JSON de l'événement.

### 3.1 Propriétés AMQP posées à la publication

| Propriété | Valeur actuelle |
| --- | --- |
| `MessageId` | `Guid.NewGuid()` **à chaque publication** (voir défaut 1.1) |
| `Timestamp` | Heure UTC de publication (secondes Unix) |
| `ContentType` | `application/json` |
| `DeliveryMode` | Persistant |
| En-tête `traceparent` | Contexte W3C capturé à l'écriture dans l'outbox, restauré à la publication (si une activité est active) |
| En-tête `tracestate` | Idem, optionnel |

### 3.2 Champs de la classe de base `IntegrationEvent`

| Champ | Type | Description |
| --- | --- | --- |
| `EventId` | `Guid` | Identifiant de l'événement, généré à la construction (`Guid.NewGuid()`). N'est **pas** utilisé pour la déduplication. |
| `OccurredOn` | `DateTime` | Date UTC de construction de l'événement. |

Aucun champ de version, de producteur, de corrélation ni de classification n'existe dans l'enveloppe actuelle.

### 3.3 Identifiant de déduplication côté consommateur

Le consommateur utilise `MessageId` AMQP (nettoyé) ; à défaut, un hachage SHA-256 du corps préfixé par `body-<file>-`. Les doublons sont détectés par `TryClaim(messageId)` avant traitement.

## 4. Fiches des événements

Classification des données :

- **S** : donnée de santé ou identifiant indirect de santé (`PatientId` relie une personne à des soins, un rendez-vous ou une facture) ;
- **P** : donnée personnelle directement identifiante (nom, date de naissance, e-mail, téléphone) ;
- **PRO** : donnée sur un professionnel de santé (identité, planning) ;
- **F** : donnée financière ;
- **T** : donnée technique ou métier sans caractère personnel.

Tous les événements héritent de `EventId` (`Guid`, T) et `OccurredOn` (`DateTime`, T).

### Appointment

| Événement | Champ | Type | Classe |
| --- | --- | --- | --- |
| `AppointmentCreatedIntegrationEvent` | `AppointmentId` | `Guid` | T |
| | `PatientId` | `Guid` | S |
| | `StaffId` | `Guid` | PRO |
| | `StartTime`, `EndTime` | `DateTime` | S (créneau de soin) |
| `AppointmentConfirmedIntegrationEvent` | `AppointmentId` | `Guid` | T |
| | `PatientId` | `Guid` | S |
| `AppointmentRescheduledIntegrationEvent` | `AppointmentId` | `Guid` | T |
| | `PatientId` | `Guid` | S |
| | `OldStartTime`, `OldEndTime`, `NewStartTime`, `NewEndTime` | `DateTime` | S |
| `AppointmentCancelledIntegrationEvent` | `AppointmentId` | `Guid` | T |
| | `PatientId` | `Guid` | S |
| | `Reason` | `string` | S (texte libre, peut contenir une information de santé) |
| `AppointmentCompletedIntegrationEvent` | `AppointmentId`, `PatientId` | `Guid` | T, S |
| `AppointmentNoShowIntegrationEvent` | `AppointmentId`, `PatientId` | `Guid` | T, S |

### Billing

`InvoiceCreatedIntegrationEvent` et `InvoiceUpdatedIntegrationEvent` ont la même structure :

| Champ | Type | Classe |
| --- | --- | --- |
| `InvoiceId` | `Guid` | T |
| `PatientId` | `Guid` | S |
| `InvoiceNumber` | `string` | F |
| `Status` | `string` (`Draft`, `Issued`, `Paid`, `Cancelled`) | F |
| `Amount` | `decimal` | F |
| `Currency` | `string` | F |
| `IssueDate` | `DateOnly` | F |
| `DueDate` | `DateOnly?` | F |
| `Description` | `string?` | F (peut révéler un acte de soin : traiter comme S) |

### Inventory

`ItemCreatedIntegrationEvent` et `ItemUpdatedIntegrationEvent` ont la même structure : `ItemId` (`Guid`), `ItemCode`, `Name`, `Category`, `Unit` (`string`), `Quantity` (`decimal`). Classe : T.

### MedicalRecords

`MedicalRecordCreatedIntegrationEvent` et `MedicalRecordUpdatedIntegrationEvent` ont la même structure :

| Champ | Type | Classe |
| --- | --- | --- |
| `RecordId` | `Guid` | T |
| `PatientId` | `Guid` | S |
| `RecordType` | `string` | S |
| `Title` | `string` | S (le titre peut contenir une information de santé) |
| `RecordDate` | `DateTime` | S |

Le contenu du dossier (`Content`) **ne figure pas** dans l'événement.

### Patient

`PatientCreatedIntegrationEvent` et `PatientUpdatedIntegrationEvent` ont la même structure :

| Champ | Type | Classe |
| --- | --- | --- |
| `PatientId` | `Guid` | S (identifiant indirect) |
| `FirstName`, `LastName` | `string` | P |
| `DateOfBirth` | `DateOnly` | P |
| `Email` | `string?` | P |
| `PhoneNumber` | `string?` | P |

### Staff

`StaffCreatedIntegrationEvent` et `StaffUpdatedIntegrationEvent` ont la même structure :

| Champ | Type | Classe |
| --- | --- | --- |
| `StaffId` | `Guid` | PRO |
| `FirstName`, `LastName` | `string` | PRO |
| `EmployeeNumber` | `string` | PRO |
| `StaffType`, `Role` | `string` | PRO |
| `Department` | `string?` | PRO |
| `Specialties` | `IReadOnlyList<string>` | PRO |
| `Schedule` | `IReadOnlyList<StaffScheduleEntryDto>` (`DayOfWeek` : `int` ; `StartTime`, `EndTime` : `string` au format `HH:mm`) | PRO |
| `Email`, `PhoneNumber` | `string?` | PRO |

## 5. Garanties de livraison (état actuel)

Le README annonce « au moins une fois, sans doublon d'effet ». L'état actuel **ne tient pas cette promesse** dans les cas suivants (chantier 1 de [docs/PLAN_DE_TRAVAIL.md](../PLAN_DE_TRAVAIL.md)) :

| ID | Limite connue | Conséquence | Itération |
| --- | --- | --- | --- |
| 1.1 | `MessageId` régénéré à chaque publication | Une republication par l'outbox contourne la déduplication du consommateur : effet métier en double possible | 01 |
| 1.2 | Pas de *publisher confirms* | L'outbox peut marquer « traité » un message que le courtier n'a pas reçu : perte silencieuse | 01 |
| 1.3 | Le claim n'est pas libéré avant l'envoi en DLQ | Un message rejoué depuis la DLQ est acquitté et ignoré pendant 24 h (TTL du magasin) | 01 |
| 1.4 | Retry immédiat (`requeue: true`, sans délai) | Trois tentatives en quelques millisecondes : une panne de base de 2 s envoie en DLQ | 01 |
| 1.5 | Compteur de tentatives en mémoire, par instance | Perdu au redémarrage ; non partagé entre instances | 01 |

Limites complémentaires constatées pour le catalogue (hors défauts 1.x) :

- Notification et MedicalRecords utilisent le magasin d'idempotence **en mémoire** : après redémarrage, un doublon est retraité (traité par l'itération 02).
- Le DLX `healthy.dlx` est partagé par tous les services ; seules les DLQ sont isolées par le nom de file.
- Les événements ne portent ni version, ni producteur, ni identifiant de corrélation applicatif.
- Plusieurs événements contiennent des données personnelles ou de santé en clair, sans marquage de classification dans l'enveloppe.

Les évolutions (`MessageId` stable, retry différé, etc.) seront ajoutées à ce document par l'itération qui les réalise (décision D5 de l'itération 00).
