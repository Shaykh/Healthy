# Catalogue des événements d'intégration

Contrat asynchrone de référence de la solution Seneya (nom de code `Healthy`). Il a décrit l'**existant** à l'itération 00 (base `21f70db`) ; l'itération 01 (base `d68b040`) y a consigné la messagerie fiable (défauts 1.1 à 1.9) **avant** le code, désormais livré (statut réel de chaque défaut : note `docs/realisation/implementation-notes/iteration-01.md`) ; l'itération 02 (base `3847e10`) y consigne l'idempotence des consommateurs (défauts 2.1 à 2.5, 7.2 à 7.4) **avant** le code : les mentions « cible, itération 02 » décrivent l'état visé, tenu à jour par `docs/realisation/implementation-notes/iteration-02.md`. Toute évolution d'un événement, d'une file ou d'une garantie de livraison est d'abord consignée ici, puis implémentée (règle 2 de [planning/README.md](../../planning/README.md)).

## Sommaire

1. [Portée et topologie](#1-portée-et-topologie)
2. [Table de routage](#2-table-de-routage)
3. [Enveloppe](#3-enveloppe)
4. [Fiches des événements](#4-fiches-des-événements)
5. [Garanties de livraison](#5-garanties-de-livraison)
6. [Événements cibles de la plateforme (MVP)](#6-événements-cibles-de-la-plateforme-mvp)

---

## 1. Portée et topologie

| Élément | Valeur |
| --- | --- |
| Courtier | RabbitMQ (`rabbitmq:3-management-alpine`) |
| Exchange principal | `healthy.exchange` par défaut : type `topic`, durable, sans suppression automatique. Le nom est lu dans `RabbitMQ:ExchangeName` (défaut `healthy.exchange`) par **tous** les acteurs : publisher, consommateur et, côté producteurs, `EfCoreOutboxWriter`, qui l'écrit dans la ligne d'outbox (défaut 1.9 corrigé, décision D8 : les gestionnaires d'événement de domaine ne connaissent plus l'exchange et `IOutboxWriter.EnqueueAsync` n'a plus de paramètre `exchange`). Surcharger la clé déplace donc de façon cohérente producteurs et consommateurs. |
| Exchange de rebut (DLX) | `healthy.dlx` : type `direct`, durable. Nom **constant** dans `RabbitMQIntegrationEventConsumerHost`. |
| Files | Une file durable par abonnement, liée à `healthy.exchange` par la clé de routage de l'abonnement. |
| Files de rebut (DLQ) | `<file>.dlq` (suffixe `.dlq` configurable), liée à `healthy.dlx` avec pour clé son propre nom. La file principale porte `x-dead-letter-exchange=healthy.dlx` et `x-dead-letter-routing-key=<file>.dlq` (arguments **inchangés** par l'itération 01, pour ne pas provoquer de `PRECONDITION_FAILED` sur les files existantes). |
| Files de retry (D4) | Une file durable **par palier** de délai : `<file>.retry.<délai en ms>ms` (le nom est dérivé du délai en **millisecondes**, ce qui évite les collisions de noms pour des délais inférieurs à 1 s : `<file>.retry.5000ms`, `<file>.retry.30000ms`, `<file>.retry.120000ms`), avec `x-message-ttl` = délai en millisecondes, `x-dead-letter-exchange` = exchange par défaut (chaîne vide) et `x-dead-letter-routing-key` = `<file>`. À l'expiration du TTL, le message revient donc dans la file d'origine. Les délais sont ceux de `RetryDelays` (défaut 5 s, 30 s, 2 min) ; changer les délais crée de nouvelles files, les anciennes sont supprimées à la main (voir [RUNBOOKS](../RUNBOOKS.md)). |
| Publication | Uniquement par **outbox transactionnelle** : un gestionnaire d'événement de domaine écrit dans `OutboxMessages` (même transaction que les données), puis `OutboxProcessorHostedService` publie. Aucun gestionnaire de domaine n'utilise `IMessagePublisher`. La publication se fait sur un canal à **publisher confirms** (D2) ; `mandatory: false` est conservé (D3 : huit événements n'ont pas de consommateur, par conception). |
| Outbox multi-instance (D5) | Chaque ligne porte un **bail** (`LockedUntilUtc`, `LockedBy`) posé par une réservation atomique (`FOR UPDATE SKIP LOCKED`). La garde de bail borne le lot **et** chaque publication : une instance ne démarre une publication que s'il reste plus de la moitié du bail, et la publication en cours est annulée (jeton, propagé jusqu'aux attentes de sémaphore, à la connexion et au canal du publisher ; seule la fermeture d'une ancienne connexion rompue n'est pas bornée, REV-01-016) à la mi-bail ; une publication annulée n'est pas comptée en échec, la ligne est reprise à l'expiration du bail. Les écritures de fin de traitement (`MarkFailedAsync` : `AttemptCount`, `Error`, libération du bail) ne s'appliquent que si la ligne est encore détenue par l'instance (`LockedBy`) et non traitée ; `MarkProcessedAsync` marque toujours la ligne traitée mais ne libère que son propre bail. Deux instances d'un même service ne publient plus les mêmes lignes. |
| Producteurs | Appointment, Billing, Inventory, MedicalRecords, Patient, Staff (6 services). |
| Consommateurs | Billing, MedicalRecords, Notification. |

Les événements sont définis dans `Healthy.Shared/src/Healthy.Shared.IntegrationEvents/` et sérialisés en JSON (`System.Text.Json`) avec des **options communes** `IntegrationEventJson.Options` (défaut 1.8 corrigé, décision D9), définies dans `Healthy.Shared.IntegrationEvents` :

- **écriture** (gestionnaires producteurs, `PublishAsync<T>`) : corps JSON en **camelCase** (`JsonNamingPolicy.CamelCase`), écrit dans l'outbox puis republié tel quel par l'outbox ;
- **lecture** (consommateur) : mêmes options, avec `PropertyNameCaseInsensitive = true` : un message camelCase (format producteur) ou PascalCase est lu avec tous ses champs.

Avant l'itération 01, le consommateur lisait avec les options par défaut (sensibles à la casse) et les champs propres aux événements consommés arrivaient à leur valeur par défaut (`Guid.Empty`, chaînes vides) : voir le défaut 1.8, §5.

## 2. Table de routage

### 2.1 Publications (10 événements)

> **Retiré à l'itération 16 (Task 4, D1)** : les six événements `appointment.*` de l'ancien agrégat (`appointment.created`, `appointment.confirmed`, `appointment.rescheduled`, `appointment.cancelled`, `appointment.completed`, `appointment.noshow`) et leurs consommateurs (Notification : six gestionnaires ; Billing : deux) sont supprimés avec l'ancien modèle. Les événements de remplacement sont ceux de « Plateforme (itération 16) » (§ 4) et du § 6.2 (`appointment.booked`, `appointment.cancelled.v2`, `appointment.rescheduled.v2` ; `appointment.completed` et `appointment.noshow` reviennent à l'itération 18 sous leur forme de plateforme).

| Clé de routage | Événement | Producteur | Gestionnaire producteur (écrit dans l'outbox) | Consommé |
| --- | --- | --- | --- | --- |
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

> **Retrait annoncé (itération 18, Task 6, D1)** : `billing.invoice.created` et `billing.invoice.updated` disparaissent avec l'ancien modèle de Billing, avec l'abonnement `notification.billing.invoice.created` et sa DLQ. **Le code les publie encore** : ils restent décrits ici jusqu'à la Task 6. Aucun ne les remplace à l'identique ; `billing.invoice.settled` (§ 6.2) est un autre événement.

Deux événements sont consommés par au moins un service (`patient.created`, par deux services, et `billing.invoice.created`) ; huit ne sont consommés par personne (publiés pour usage futur).

### 2.2 Abonnements (3)

> **Retiré à l'itération 16 (Task 4, D1)** : les abonnements Billing et Notification aux six événements `appointment.*` de l'ancien modèle sont supprimés, avec leurs files et leurs DLQ ; restent les abonnements `patient.created` (MedicalRecords et Notification) et `billing.invoice.created` (Notification). Les abonnements de la plateforme (itération 16) sont décrits au § 6.2.

Source : `git grep -n "AddSubscription<" -- "*/src/*.cs"`.

| # | Service | File | Clé de routage | Événement | Gestionnaire (Application) | Magasin d'idempotence (état avant l'itération 02) |
| --- | --- | --- | --- | --- | --- | --- |
| 1 | MedicalRecords | `medicalrecords.patient.created` | `patient.created` | `PatientCreatedIntegrationEvent` | `PatientCreatedIntegrationEventHandler` : crée le dossier initial « Registration » | **Mémoire** |
| 2 | Notification | `notification.patient.created` | `patient.created` | `PatientCreatedIntegrationEvent` | `PatientCreatedIntegrationEventHandler` | **Mémoire** |
| 3 | Notification | `notification.billing.invoice.created` | `billing.invoice.created` | `InvoiceCreatedIntegrationEvent` | `InvoiceCreatedIntegrationEventHandler` | **Mémoire** |

Chaque abonnement a sa DLQ : `<file>.dlq` (3 DLQ).

### 2.3 Idempotence et classement des échecs par abonnement (cible, itération 02)

Pour les **3 abonnements**, le store d'idempotence cible est **durable** (EF Core, table `ProcessedIntegrationMessages` de la base du service) : Billing l'utilise déjà ; MedicalRecords et Notification l'adoptent à l'itération 02 (défaut 2.2). Le store en mémoire n'est plus utilisé que sur demande explicite, dans les tests.

| # | Abonnement | Clé d'idempotence métier (D1) | Store cible | Échec définitif (DLQ directe) | Échec transitoire (retry puis DLQ) |
| --- | --- | --- | --- | --- | --- |
| 1 | MedicalRecords `patient.created` | `PatientId` + type `Registration` : un dossier « Registration » au plus par patient, index unique filtré `IX_MedicalRecords_PatientId_Registration_Unique` | Durable (`MedicalRecordDbContext`) | `Result` en échec de code `Validation` (par exemple `PatientId` vide) | tout autre échec |
| 2 et 3 | Notification (2 abonnements) | `EventId` de l'événement, stocké dans `SourceEventId` de la notification : index unique filtré `IX_Notifications_SourceEventId_TargetId_Type_Unique` sur `(SourceEventId, TargetId, Type)` | Durable (`NotificationDbContext`) | aucun cas de validation (la création d'une notification ne valide rien) | tout échec d'écriture |

Règles communes aux gestionnaires d'intégration (décisions D1, D5, D9 de l'itération 02), classées sur `Error.Code` (il n'existe pas d'énumération de type d'erreur) :

- **`Duplicate`** (nouveau code d'erreur, `Error.Duplicate(message)`, HTTP 409 côté API) : réservé à l'effet d'idempotence **déjà présent**, à savoir un pré-contrôle par clé métier positif ou une violation d'unicité (`SqlState 23505`) sur **l'index d'idempotence** du tableau ci-dessus. C'est le **seul** code traité comme un **succès** : le gestionnaire journalise en `Information` et le message est acquitté.
- **`Validation`** : échec **définitif** (le message ne guérit pas). Le gestionnaire lève `PermanentIntegrationEventException` ; le consommateur libère le claim, copie le message directement dans `<file>.dlq` avec `x-last-error` (sans passer par une file de retry, `x-retry-count` à 0) puis l'acquitte.
- **`NotFound`** : échec **transitoire**, donc exception ordinaire (retry différé, puis DLQ à l'épuisement des retries). Il peut guérir : l'ordre des événements entre files n'est pas garanti (par exemple une facture ou un patient pas encore répliqué). Conséquence acceptée : un `NotFound` réellement définitif consomme les retries avant la DLQ (délai borné par `MaxRetryCount` et `RetryDelays`).
- **`Conflict`** (par exemple une collision de numéro de facture) et tout autre code (`Internal`, …) : échec **transitoire**, exception ordinaire. Un `Conflict` n'est pas toujours un doublon : le traiter comme un succès ferait perdre une facture.
- Une violation d'unicité (`23505`) n'est **jamais** propagée au gestionnaire d'intégration sous forme de `DbUpdateException` : elle est convertie dans le service (D8) en `Error.Duplicate` si elle porte sur l'index d'idempotence, en `Error.Conflict` pour une autre contrainte. Les autres `DbUpdateException` ne sont pas converties en `Conflict` (elles remontent ou deviennent une erreur `Internal`, donc réessayée).

**Contrainte métier (D6)** : l'index `IX_Invoices_AppointmentId_Unique` impose **une seule facture par rendez-vous**, tous statuts confondus, y compris pour une facture créée par l'API (`POST` Billing : `409` si une facture existe déjà pour l'`AppointmentId`). Un avoir ou une refacturation pour un même rendez-vous n'est donc plus possible ; décision validée, à rouvrir si le besoin métier apparaît. L'index remplace `IX_Invoices_AppointmentId_Draft_Unique` (qui ne couvrait que les brouillons).

**Contrainte métier (MedicalRecords, REV-02-005)** : l'index `IX_MedicalRecords_PatientId_Registration_Unique` impose **un seul dossier de type `Registration` par patient**, y compris pour un dossier créé par l'API (`POST /api/v1/medicalrecords` avec `RecordType` = `Registration` : `409` `Duplicate` si le patient en a déjà un, par exemple celui créé par `patient.created`). Les autres types de dossier ne sont pas contraints. L'index comparant exactement `'Registration'`, le gestionnaire de commande **normalise** ce type (insensible à la casse, espaces retirés : `registration` devient `Registration`) avant l'insertion ; les lignes déjà saisies avec une autre casse avant l'itération 02 ne sont pas converties (limite connue).

**Choix commun aux deux services (suppression logique, REV-02-004)** : les deux index d'unicité portent sur **toutes les lignes, y compris supprimées logiquement** (`DeletedAt` non nul). Les pré-contrôles par clé métier (`GetByAppointmentIdAsync` pour Billing, `ExistsRegistrationForPatientAsync` pour MedicalRecords) utilisent donc `IgnoreQueryFilters()` : une facture ou un dossier `Registration` supprimé logiquement bloque toujours une nouvelle création, avec un `Duplicate` détecté sans aller-retour en base, et la même réponse `409` partout.

## 3. Enveloppe

Il n'existe pas d'enveloppe applicative séparée : le corps AMQP est directement le JSON de l'événement. Depuis l'itération 09 (D7), la classe de base `IntegrationEvent` porte l'**enveloppe v2** (§ 3.2) ; les messages publiés avant cette itération n'ont pas ces champs et restent lisibles (valeurs par défaut).

### 3.1 Propriétés AMQP posées à la publication

| Propriété | Valeur actuelle |
| --- | --- |
| `MessageId` | **`Id` de la ligne d'outbox** (stable : une republication du même événement par l'outbox porte le même `MessageId`, D1). Avant l'itération 01 : `Guid.NewGuid()` à chaque publication (défaut 1.1). Pour une publication directe par `PublishAsync<T>` / `PublishJsonAsync` sans identifiant fourni, un GUID est généré. |
| `Timestamp` | Heure UTC de publication (secondes Unix) |
| `ContentType` | `application/json` |
| `DeliveryMode` | Persistant |
| En-tête `traceparent` | Contexte W3C capturé à l'écriture dans l'outbox, restauré à la publication ; à défaut d'activité propre, repli sur `Activity.Current`. La span `rabbitmq.publish` englobe l'envoi effectif (défaut 1.7 corrigé). |
| En-tête `tracestate` | Idem, optionnel |
| En-tête `x-retry-count` | Posé **par le consommateur** à chaque republication dans une file de retry ou dans la DLQ : nombre de retries déjà effectués (absent ou 0 à la première livraison). Lu au type numérique AMQP `int`, `long`, `short`, `byte` ou `byte[]` ; toute valeur négative est ramenée à 0. Il remplace le compteur en mémoire (défaut 1.5, D6). Absent d'un message publié par l'outbox ou rejoué à la main (D7). |
| En-tête `x-last-error` | Posé par le consommateur sur **chaque copie** (file de retry comme DLQ) : message de la dernière erreur, tronqué à 1 000 caractères. La copie est publiée par l'exchange par défaut : sa routing key est le **nom de la file cible** (limite connue, voir la note d'itération). |

### 3.2 Champs de la classe de base `IntegrationEvent`

| Champ | Type | Description |
| --- | --- | --- |
| `EventId` | `Guid` | Identifiant de l'événement, généré à la construction (`Guid.NewGuid()`). Il est sérialisé dans le corps de l'événement, donc **stable** d'une republication à l'autre par l'outbox. Il n'est **pas** utilisé par le claim par `MessageId` ; il sert de **clé d'idempotence métier** (D1, itération 02) quand l'événement n'a pas de clé naturelle (Notification : `SourceEventId`). |
| `OccurredOn` | `DateTime` | Date UTC de l'événement. Les gestionnaires producteurs remplacent la valeur posée à la construction par la date de l'événement de domaine d'origine. |
| `EventVersion` | `int` | Version du schéma de l'événement ; défaut `1`. Une rupture de schéma crée une nouvelle routing key suffixée `.v2` (§ 6.1). |
| `Producer` | `string` | Nom du service producteur (`Patient`, `Appointment`…). Complété à l'écriture dans l'outbox : configuration `Messaging:Producer`, à défaut le nom de l'assembly d'entrée sans le préfixe `Healthy.` ni le suffixe `.Api`. Chaîne vide dans un message antérieur à l'itération 09. |
| `CorrelationId` | `string?` | `X-Correlation-ID` de la requête d'origine (`ICorrelationIdAccessor`) ; pour un événement produit par un gestionnaire d'événement consommé, la corrélation de l'événement reçu (`CorrelationIdContext`, posée par le consommateur) ; absent pour un traitement sans requête ni événement corrélé (tâche planifiée, événement reçu sans identifiant). |
| `EstablishmentId` | `Guid?` | Établissement concerné : repris de `IEstablishmentContext` à l'écriture s'il n'est pas déjà renseigné par le producteur ; `null` si aucun établissement n'est actif (les 16 événements existants, publiés sans contexte d'établissement). Le consommateur positionne ce contexte avant d'écrire. |
| `DataClassification` | `string` | `public`, `internal`, `personal` ou `health`, déduit de l'attribut `[EventClassification(DataClassification.X)]` du type de l'événement (obligatoire : une règle d'architecture échoue sans l'attribut) et posé par l'outbox ; `internal` dans un message antérieur à l'itération 09. Un événement `health` ne contient que des identifiants. |

**Écriture (D7)** : `IOutboxWriter.EnqueueAsync<TEvent>(routingKey, integrationEvent, cancellationToken)` est la **seule** méthode de l'interface ; `EfCoreOutboxWriter` complète `Producer`, `CorrelationId`, `EstablishmentId` et `DataClassification`, puis sérialise avec `IntegrationEventJson.Options` (l'énumération est écrite en minuscules). Les gestionnaires producteurs ne sérialisent plus eux-mêmes.

**Compatibilité** : l'évolution ajoute des champs seulement. Un consommateur lit un ancien message (sans les champs v2) avec les valeurs par défaut ci-dessus, et un message v2 sans changement de code (lecture insensible à la casse, champs inconnus ignorés par `System.Text.Json`).

### 3.3 Identifiant de déduplication côté consommateur

Le consommateur utilise `MessageId` AMQP (nettoyé) ; à défaut, un hachage SHA-256 du corps préfixé par `body-<file>-`. Pour un corps vide, l'identifiant vaut `empty-<file>-<deliveryTag>`, qui **n'est pas stable** entre deux livraisons. Les doublons sont détectés par `TryClaimAsync(messageId)` avant traitement (résultat à trois états, voir ci-dessous). Le claim est **libéré** (`RemoveClaimAsync`) à chaque échec du gestionnaire, avant la republication en file de retry ou en DLQ (défaut 1.3 corrigé) : la copie, qui garde le même `MessageId`, et un message rejoué depuis la DLQ sont retraités et non acquittés sans traitement.

**Cible (itération 02, D2 et D4)** : l'interface du store devient **asynchrone** (`TryClaimAsync`, `MarkProcessedAsync`, `RemoveClaimAsync`) et le store est **durable** dans les trois services. `TryClaimAsync` fait un `INSERT … ON CONFLICT ("MessageId") DO UPDATE … WHERE "ExpiresAtUtc" < now()` : un claim expiré redevient réclamable ; un doublon réel est détecté par `PostgresException { SqlState: "23505" }` et non par recherche de texte. **Deux durées** : claim « en cours » de **5 min** (`ProcessedMessages:ClaimTtlMinutes`) et message « traité » de **7 jours** (`ProcessedMessages:ProcessedTtlDays`) ; `MarkProcessedAsync` prolonge l'expiration à la durée « traité ». Une purge horaire (`ProcessedMessages:PurgeIntervalMinutes`, `ProcessedMessagePurgeHostedService`) supprime les lignes expirées. Le TTL unique de 24 h disparaît. Au-delà de 7 jours, ou si le claim est perdu, **la clé métier (D1) reste le dernier rempart** (§2.3). Le store durable est enregistré **par défaut** par `AddIntegrationEventConsumer` dès que `IProcessedMessageStoreDbContext` est enregistré dans le conteneur ; sinon le démarrage échoue (`InvalidOperationException`) : le store en mémoire n'est utilisé que sur demande explicite (tests).

**Trois états du claim (itération 02, REV-02-001)** : `TryClaimAsync` renvoie `Claimed`, `InProgress` ou `AlreadyProcessed`. La colonne `ProcessedAtUtc` de `ProcessedIntegrationMessages` est **nulle tant que le message est « en cours »** et n'est renseignée que par `MarkProcessedAsync` ; elle distingue les deux états quand le claim est refusé (un enregistrement non expiré existe). Le consommateur réagit ainsi :

| Résultat | Signification | Réaction du consommateur |
| --- | --- | --- |
| `Claimed` | insertion, ou reprise d'un enregistrement expiré | traiter le message |
| `AlreadyProcessed` | message traité avec succès, non expiré (7 jours) | **acquitter** sans traitement |
| `InProgress` | claim non expiré, message non traité : une autre instance travaille, ou une instance a été tuée avant la fin (crash) | **ne pas acquitter** : copie dans la file de retry du **premier palier** (`<file>.retry.<délai>ms`), **sans incrémenter** `x-retry-count` (le budget de tentatives n'est pas consommé, pas de boucle chaude) ; le message revient après le délai et est traité si le claim a expiré (5 min) ; sans palier configuré, rejet avec requeue après 1 s |

Sans cette distinction, la redélivrance d'un message dont l'instance a été tuée, reçue avant l'expiration du claim, aurait été acquittée sans traitement (effet métier perdu). **Indisponibilité du store** : si `TryClaimAsync` lève, le message n'est ni acquitté ni traité (rejet avec requeue après 1 s, sans exception propagée) ; si `RemoveClaimAsync` lève après un échec du gestionnaire, l'erreur est journalisée et le retry ou la DLQ a lieu quand même (le claim expire seul). Dans les deux cas, aucun message n'est perdu. **Limite** : si `MarkProcessedAsync` échoue après un gestionnaire réussi, le claim reste « en cours » ; une redélivrance éventuelle est retentée jusqu'à l'expiration (5 min) puis retraitée, la clé métier (D1) empêchant le double effet. **Durée de traitement** : un traitement plus long que `ClaimTtlMinutes` laisse un second consommateur reprendre le claim ; la clé métier reste le rempart.

## 4. Fiches des événements

Classification des données :

- **S** : donnée de santé ou identifiant indirect de santé (`PatientId` relie une personne à des soins, un rendez-vous ou une facture) ;
- **P** : donnée personnelle directement identifiante (nom, date de naissance, e-mail, téléphone) ;
- **PRO** : donnée sur un professionnel de santé (identité, planning) ;
- **F** : donnée financière ;
- **T** : donnée technique ou métier sans caractère personnel.

Tous les événements héritent de `EventId` (`Guid`, T) et `OccurredOn` (`DateTime`, T), puis des champs de l'enveloppe v2 (§ 3.2).

**Classification de l'événement (`DataClassification`, D6)** : distincte des classes **par champ** ci-dessus, elle porte sur l'événement entier et se déclare par l'attribut `[EventClassification(DataClassification.X)]` ; elle prend la valeur la plus sensible de l'événement. Les 10 événements existants : `Billing` et `Patient` → `personal` ; `MedicalRecords` → `health` ; `Staff` et `Inventory` → `internal`. Le contenu des événements existants n'est pas révisé par l'itération 09 (revue de leurs payloads : itération qui migre chaque événement).

### Billing

**Classification de l'événement** (`DataClassification`) : `personal`.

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

**Classification de l'événement** (`DataClassification`) : `internal`.

`ItemCreatedIntegrationEvent` et `ItemUpdatedIntegrationEvent` ont la même structure : `ItemId` (`Guid`), `ItemCode`, `Name`, `Category`, `Unit` (`string`), `Quantity` (`decimal`). Classe : T.

### MedicalRecords

**Classification de l'événement** (`DataClassification`) : `health`.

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

**Classification de l'événement** (`DataClassification`) : `personal`.

`PatientCreatedIntegrationEvent` et `PatientUpdatedIntegrationEvent` ont la même structure :

| Champ | Type | Classe |
| --- | --- | --- |
| `PatientId` | `Guid` | S (identifiant indirect) |
| `FirstName`, `LastName` | `string` | P |
| `DateOfBirth` | `DateOnly` | P |
| `Email` | `string?` | P |
| `PhoneNumber` | `string?` | P |

### Staff

**Classification de l'événement** (`DataClassification`) : `internal`.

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

### Plateforme (itération 12)

Événements publiés par Staff, Directory et Compliance à l'itération 12 (contrat posé à la Task 3, avant le code ; statut « Réalisé (itération 12) » posé à la Task 13). Tous ont le préfixe de leur producteur ; la classification de l'événement (`DataClassification`) est portée par l'attribut `[EventClassification]`. Classes par champ : voir ci-dessus. **Aucun justificatif, téléphone ni donnée de santé** ; les identifiants désignent les ressources, les noms et motifs textuels ne sont que ceux de la table.

#### Staff

| Événement (routing key) | Classification | Champ | Type | Classe |
| --- | --- | --- | --- | --- |
| `ProfessionalRegisteredIntegrationEvent` (`staff.professional-registered`) | `personal` | `ProfessionalId` | `Guid` | PRO |
| | | `Email` | `string` | P |
| | | `FirstName`, `LastName` | `string` | P |
| `ProfessionalSubmittedIntegrationEvent` (`staff.professional-submitted`) | `internal` | `ProfessionalId` | `Guid` | PRO |
| | | `SubmittedAt` | `DateTime` | T |
| `ProfessionalVerifiedIntegrationEvent` (`staff.professional-verified`) | `internal` | `ProfessionalId` | `Guid` | PRO |
| | | `Profession` | `string` (code du référentiel) | T |
| | | `SpecialtyCodes` | `IReadOnlyList<string>` | T |
| | | `VerifiedAt` | `DateTime` | T |
| | | `VerifiedBy` | `string` (identifiant Keycloak de la vérificatrice) | T |
| `ProfessionalRejectedIntegrationEvent` (`staff.professional-rejected`) | `internal` | `ProfessionalId` | `Guid` | PRO |
| | | `Reason` | `string` (motif de refus, RG-014) | T |
| | | `RejectedAt` | `DateTime` | T |
| `ProfessionalSuspendedIntegrationEvent` (`staff.professional-suspended`) | `internal` | `ProfessionalId` | `Guid` | PRO |
| | | `Reason` | `string` | T |
| | | `Until` | `DateTime?` | T |
| | | `CancelUpcomingAppointments` | `bool` | T |
| `ProfessionalVerificationWithdrawnIntegrationEvent` (`staff.professional-verification-withdrawn`) | `internal` | `ProfessionalId` | `Guid` | PRO |
| `MembershipChangedIntegrationEvent` (`staff.membership-changed`) | `internal` | `MembershipId` | `Guid` | T |
| | | `ProfessionalId` | `Guid?` (absent avant l'acceptation) | PRO |
| | | `EstablishmentId` | `Guid` | T |
| | | `Roles` | `IReadOnlyList<string>` | T |
| | | `Status` | `string` (`invited`, `active`, `revoked`, `expired`) | T |
| `MemberInvitedIntegrationEvent` (`staff.member-invited`) | `personal` | `MembershipId` | `Guid` | T |
| | | `EstablishmentId` | `Guid` | T |
| | | `Email` | `string` | P |
| | | `Roles` | `IReadOnlyList<string>` | T |
| | | `ExpiresAt` | `DateTime` | T |
| | | `InvitationLink` | `string` (lien à usage unique portant le jeton ; le jeton n'est conservé qu'en empreinte SHA-256 dans Staff ; consommé par Notification seule, jamais journalisé, décision du 08/12/2026) | T (secret : ne jamais journaliser) |
| `ActChangedIntegrationEvent` (`staff.act-changed`) | `internal` | `ActId`, `ProfessionalId`, `EstablishmentId` | `Guid` | T, PRO, T |
| | | `Label` | `string` | T |
| | | `DurationMinutes` | `int` | T |
| | | `FeeXof`, `DepositXof` | `int` | F |
| | | `CmuCovered`, `OnlineBooking`, `Deleted` | `bool` | T |
| `StaffAdminActionRecordedIntegrationEvent` (`staff.admin-action-recorded`) | `internal` | voir « Journal d'audit » ci-dessous | | |

#### Directory

| Événement (routing key) | Classification | Champ | Type | Classe |
| --- | --- | --- | --- | --- |
| `EstablishmentCreatedIntegrationEvent` (`directory.establishment-created`) | `internal` | `EstablishmentId` | `Guid` | T |
| | | `Kind` | `string` | T |
| | | `CreatedByKeycloakUserId` | `string` | PRO |
| `EstablishmentSubmittedIntegrationEvent` (`directory.establishment-submitted`) | `internal` | `EstablishmentId` | `Guid` | T |
| | | `SubmittedAt` | `DateTime` | T |
| `EstablishmentVerifiedIntegrationEvent` (`directory.establishment-verified`) | `internal` | `EstablishmentId` | `Guid` | T |
| | | `Name` | `string` (nom public de l'établissement) | T (public) |
| | | `VerifiedAt` | `DateTime` | T |
| `EstablishmentRejectedIntegrationEvent` (`directory.establishment-rejected`) | `internal` | `EstablishmentId` | `Guid` | T |
| | | `Name` | `string` (nom public) | T (public) |
| | | `Reason` | `string` | T |
| | | `RejectedAt` | `DateTime` | T |
| `EstablishmentSuspendedIntegrationEvent` (`directory.establishment-suspended`) | `internal` | `EstablishmentId` | `Guid` | T |
| | | `Name` | `string` (nom public) | T (public) |
| | | `Reason` | `string` | T |
| | | `Until` | `DateTime?` | T |
| | | `CancelUpcomingAppointments` | `bool` | T |
| `EstablishmentSettingsChangedIntegrationEvent` (`directory.establishment-settings-changed`) | `internal` | `EstablishmentId` | `Guid` | T |
| | | `Settings` | objet : `BookingHorizonDays`, `MinimumNoticeHours`, `FreeCancellationHours` (`int`), `OnSitePaymentAllowed` (`bool`), `DepositPercent` (`int`), `Reminders` (liste : `PT<n>H` ou `PT<n>M` avant le rendez-vous, ou `D-1@HH:MM` la veille à l'heure locale de l'établissement, fuseau `Africa/Abidjan` ; défaut `["D-1@18:00","PT2H"]`) : valeurs **effectives** | T |
| | | `Version` | `int` | T |
| | | `EffectiveFrom` | `DateTime` | T |
| `ReferentialChangedIntegrationEvent` (`directory.referential-changed`) | `public` | `Kind` | `string` (`specialties`, `professions`, `communes`, `neighbourhoods`) | T |
| | | `Code`, `Label` | `string` | T |
| | | `ParentCode` | `string?` | T |
| | | `Active` | `bool` | T |
| | | `RequiresOrderRegistration` | `bool?` (professions seulement) | T |
| `DirectoryAdminActionRecordedIntegrationEvent` (`directory.admin-action-recorded`) | `internal` | voir « Journal d'audit » ci-dessous | | |

#### Compliance

| Événement (routing key) | Classification | Champ | Type | Classe |
| --- | --- | --- | --- | --- |
| `VerificationDocumentAddedIntegrationEvent` (`compliance.verification-document-added`) | `internal` | `DocumentId` | `Guid` | T |
| | | `SubjectKind` | `string` (`professional`, `establishment`) | T |
| | | `SubjectId` | `Guid` | T |
| | | `Kind` | `string` (`diploma`, `order_registration`, `practice_authorisation`, `establishment_authorisation`, `identity`) | T |

Le nom, le type MIME et l'emplacement du fichier ne figurent pas dans l'événement : Staff et Directory ne tiennent que la présence d'un justificatif d'un type donné (RG-010, RG-012).

#### Journal d'audit des actions administratives (D14)

`staff.admin-action-recorded`, `directory.admin-action-recorded`, `patient.admin-action-recorded` (itération 13), `payment.admin-action-recorded` et `appointment.admin-action-recorded` (itération 17) ont la même structure ; ils sont écrits par l'outbox dans la même transaction que l'action et consommés par Compliance (table `admin_audit_log`, ajout seul).

| Champ | Type | Classe |
| --- | --- | --- |
| `ActorId` | `string` (identifiant Keycloak) | PRO |
| `ActorRoles` | `IReadOnlyList<string>` (rôles de plateforme) | PRO |
| `Action` | `string` : `verify`, `reject`, `suspend`, `lift-suspension`, `upsert-referential`, `support-view` (consultation d'un compte par le support, RG-019), `support-change-phone` (changement de numéro d'un patient par le support, RG-080 ; `Reason` : texte `identityCheck`), `view-payment` (détail d'un paiement lu en supervision, itération 17), `support-view-appointments` (rendez-vous d'un patient lus par le support, itération 17), `view-establishment-patient` (fiche d'un patient consultée par l'établissement, itération 18, D4 ; publiée par Patient, `SubjectKind` `patient`), `book-for-patient` (réservation par le secrétariat : l'agent atteste avoir informé le patient, itération 18, D3 ; publiée par Appointment, `SubjectKind` `patient`, `SubjectId` = patient), `cancel-arrival`, `cancel-no-show` (annulation d'une saisie, itération 18, P16 ; Appointment, `SubjectKind` `appointment`), `add-establishment-guardian` (responsable ajouté par le secrétariat, P17), `merge-patient-records` (fusion acceptée par le responsable, P19 ; l'acteur est le patient) (Patient, `SubjectKind` `patient`, `SubjectId` = enfant, dossier conservé pour la fusion) | T |
| `SubjectKind` | `string` : `professional`, `establishment`, `referential`, `patient` (itération 13), `payment` (itération 17), `appointment` (itération 18) | T |
| `SubjectId` | `string` (identifiant de la ressource, ou `<kind>/<code>` pour un référentiel) | T |
| `Reason` | `string?` (motif saisi ; jamais d'information de santé) | T |
| `OccurredAt` | `DateTime` | T |

Les lectures de justificatifs par un rôle de plateforme sont écrites **directement** dans `admin_audit_log` par Compliance (sans événement, D4), dans la même transaction que la lecture ; deux actions s'ajoutent à la liste ci-dessus :

| Action | Écrite par | `SubjectKind` | `SubjectId` |
| --- | --- | --- | --- |
| `read-document` | `getVerificationDocument` (émission d'un lien signé de 5 minutes) | `document` | identifiant du justificatif |
| `read-documents` | `listVerificationDocuments` (liste des justificatifs d'un sujet) | `professional` ou `establishment` (`unknown` si le sujet n'a aucun justificatif) | identifiant du professionnel ou de l'établissement |
| `import-coverage-catalog` (itération 14) | `adminImportCoverageCatalog` (écrite directement par Compliance, dans la transaction de l'import) | `coverage-catalog` | identifiant de la version importée |

### Plateforme (itération 13)

Événements publiés par Patient et Compliance à l'itération 13 (contrat posé à la Task 3, avant le code ; statut « Réalisé (itération 13) » posé à la Task 14). Mêmes conventions que la section de l'itération 12 : routing key préfixée par le producteur, classification portée par `[EventClassification]`, classes de champs ci-dessus. **Aucune donnée de santé, aucune adresse, aucune couverture, aucune valeur de champ de profil** ; le téléphone ne figure que dans `patient.registered` et `patient.phone-changed` (règle 6.3, consommateur : Notification seule, et Patient pour la synchronisation Keycloak). Un patient est désigné par `PatientId`.

#### Patient

| Événement (routing key) | Classification | Champ | Type | Classe |
| --- | --- | --- | --- | --- |
| `PatientRegisteredIntegrationEvent` (`patient.registered`) | `personal` | `PatientId` | `Guid` | S |
| | | `KeycloakUserId` | `string` | S |
| | | `RegisteredAt` | `DateTime` | T |
| | | `Channel` | `string` (`app`, `web`, `secretariat`) | T |
| | | `Phone` | `string` (E.164, repris du compte ; jamais journalisé) | P |
| | | `MissingFields` | `IReadOnlyList<string>?` : **noms** des champs de profil manquants pour réserver (RG-005 : `firstName`, `lastName`, `dateOfBirth`, `gender`), jamais de valeur ; liste vide = profil complet ; champ additif, itération 16 : **absent = inconnu** (ne modifie pas la projection) | T |
| `PatientProfileUpdatedIntegrationEvent` (`patient.profile-updated`) | `personal` | `PatientId` | `Guid` | S |
| | | `ChangedFields` | `IReadOnlyList<string>` (noms de champs, jamais les valeurs) | T |
| | | `UpdatedAt` | `DateTime` | T |
| | | `MissingFields` | `IReadOnlyList<string>?` : **noms** des champs de profil manquants pour réserver (RG-005 : `firstName`, `lastName`, `dateOfBirth`, `gender`), jamais de valeur ; liste vide = profil complet ; champ additif, itération 16 : **absent = inconnu** (ne modifie pas la projection) | T |
| `DependentAddedIntegrationEvent` (`patient.dependent-added`) | `personal` | `GuardianPatientId`, `DependentPatientId` | `Guid` | S |
| | | `Relationship` | `string` | T |
| | | `LegalRepresentative` | `bool` | T |
| | | `GuardianKind` | `string` (`legal_representative`, `caregiver` ; équivaut à `LegalRepresentative`) | T |
| | | `MissingFields` | de la **personne à charge** ; mêmes valeurs et même règle que sur `patient.registered` | T |
| `DependentGuardianAddedIntegrationEvent` (`patient.dependent-guardian-added`) | `personal` | `DependentPatientId`, `GuardianPatientId`, `AddedByPatientId` | `Guid` | S |
| | | `GuardianKind` | `string` | T |
| `DependentUpdatedIntegrationEvent` (`patient.dependent-updated`) | `personal` | `DependentPatientId`, `GuardianPatientId` (responsable à l'origine de la modification) | `Guid` | S |
| | | `Relationship` | `string` | T |
| | | `GuardianKind` | `string` | T |
| | | `ChangedFields` | `IReadOnlyList<string>` (noms de champs) | T |
| | | `MissingFields` | de la **personne à charge** ; mêmes valeurs et même règle que sur `patient.registered` | T |
| `DependentRemovedIntegrationEvent` (`patient.dependent-removed`) | `personal` | `DependentPatientId`, `GuardianPatientId` | `Guid` | S |
| | | `RemovedAt` | `DateTime` | T |
| `PatientPhoneChangedIntegrationEvent` (`patient.phone-changed`) | `personal` | `PatientId` | `Guid` | S |
| | | `OldPhone`, `NewPhone` | `string` (E.164 ; jamais journalisés) | P |
| | | `ChangedAt` | `DateTime` | T |
| `PatientDeletionRequestedIntegrationEvent` (`patient.deletion-requested`) | `personal` | `PatientId` | `Guid` | S |
| | | `RequestedAt`, `EffectiveAt` | `DateTime` (effet à +30 jours, RG-007) | T |
| `PatientDeletionCancelledIntegrationEvent` (`patient.deletion-cancelled`) | `personal` | `PatientId` | `Guid` | S |
| | | `CancelledAt` | `DateTime` | T |
| `PatientAccountDeletedIntegrationEvent` (`patient.account-deleted`) | `personal` | `PatientId` | `Guid` (identifiant seul) | S |
| | | `AnonymisedDependentIds` | `Guid[]` : proches anonymisés par la même suppression, faute d'autre responsable (identifiants seuls ; champ additif, itération 16 : **absent = liste vide**) | S |
| `PatientAdminActionRecordedIntegrationEvent` (`patient.admin-action-recorded`) | `internal` | voir « Journal d'audit » ci-dessus (actions `support-view`, `support-change-phone` ; `SubjectKind` `patient`) | | |

#### Compliance

| Événement (routing key) | Classification | Champ | Type | Classe |
| --- | --- | --- | --- | --- |
| `ConsentGrantedIntegrationEvent` (`compliance.consent-granted`) | `personal` | `ConsentId` | `Guid` | T |
| | | `PatientId` | `Guid` | S |
| | | `Kind` | `string` (`terms_of_use`, `data_processing`, puis les valeurs de la version 2) | T |
| | | `Version` | `string` (version du texte, ex. `2026-12`) | T |
| | | `GrantedByPatientId` | `Guid` (le représentant légal pour une personne à charge, RG-004) | S |
| `ConsentRevokedIntegrationEvent` (`compliance.consent-revoked`) | `personal` | mêmes champs que `compliance.consent-granted` ; `GrantedByPatientId` reste le patient qui avait accordé le consentement | | |

**Consommateurs et idempotence** : la projection `guardianships` (Compliance, puis Appointment et Payment, D5) consomme `patient.dependent-added`, `patient.dependent-guardian-added`, `patient.dependent-updated` et `patient.dependent-removed` de façon idempotente et insensible à l'ordre ; Notification tient `patient_contacts` à partir de `patient.registered` et `patient.phone-changed` et le purge à `patient.account-deleted` (numéro effacé, ligne conservée comme pierre tombale : un `patient.registered` ou `patient.phone-changed` tardif est ignoré) ; la synchronisation Keycloak de Patient consomme ses propres `patient.registered`, `patient.phone-changed`, `patient.deletion-requested` et `patient.account-deleted` (rejouable depuis la file d'échec).

**Contrôles à la réservation (itération 16)** : Appointment projette deux informations, sans appel à un autre service ni valeur de champ. (1) *Consentement au traitement des données* : `compliance.consent-granted` et `-revoked` de nature `data_processing` seulement (les autres natures sont ignorées), une ligne par `ConsentId` ; le retrait est définitif, ce qui rend la projection insensible à l'ordre et au rejeu sans comparer de dates ; **aucune ligne = pas de consentement** (refus). (2) *Champs manquants du profil* : `MissingFields` de `patient.registered`, `patient.profile-updated`, `patient.dependent-added` et `patient.dependent-updated`, un événement plus ancien que l'état étant ignoré ; **profil inconnu = incomplet** (refus, `missingFields` vide). `patient.account-deleted` efface les deux (compte et `AnonymisedDependentIds`) et garde une pierre tombale qui fait ignorer tout message ultérieur. **Rattrapages** (voir `docs/RUNBOOKS.md`) : `republish-consents` (Compliance) rejoue `compliance.consent-granted` des consentements `data_processing` en vigueur ; `republish-profiles` (Patient) rejoue `patient.profile-updated` (`ChangedFields` vide) pour les comptes et `patient.dependent-added` pour chaque lien de responsabilité. Aucun de ces deux événements n'est consommé par Notification ni par la synchronisation Keycloak : aucun SMS.

### Plateforme (itération 14)

Événements de l'annuaire (contrat posé à la Task 3, avant le code ; statut « Spécifié (itération 14) », « Réalisé (itération 14) » posé à la clôture). Mêmes conventions que les sections précédentes. **Tous sont classés `public`** : nom affiché et attributs publics des fiches, aucun téléphone, aucune adresse, aucune donnée de santé, jamais d'e-mail.

#### Staff

| Événement (routing key) | Classification | Champ | Type | Classe |
| --- | --- | --- | --- | --- |
| `ProfessionalProfileChangedIntegrationEvent` (`staff.professional-profile-changed`) | `public` | `ProfessionalId` | `Guid` | PRO |
| | | `DisplayName` | `string` (nom affiché : prénom et nom, tel que publié sur la fiche) | T (public) |
| | | `Gender` | `string?` (`female`, `male` ; absent si non renseigné) | T (public) |
| | | `Profession` | `string?` (code du référentiel) | T |
| | | `SpecialtyCodes` | `IReadOnlyList<string>` | T |
| | | `Bio` | `string?` (texte public de la fiche) | T (public) |

Publié **à l'inscription** du professionnel **comme à chaque modification** de son profil (nom, genre, profession, spécialités, bio) ; il porte dans les deux cas l'état public complet des attributs, pas un delta (rejeu et désordre sans effet de bord). Il remplace pour Directory la lecture de `staff.professional-registered` (classé `personal`, voir § 6.3).

#### Directory

| Événement (routing key) | Classification | Champ | Type | Classe |
| --- | --- | --- | --- | --- |
| `DirectoryListingChangedIntegrationEvent` (`directory.listing-changed`) | `public` | `Kind` | `string` (`professional`, `establishment`) | T |
| | | `TargetId` | `Guid` (identifiant du professionnel ou de l'établissement) | T |
| | | `DisplayName` | `string` (nom affiché de la fiche) | T (public) |
| | | `Published` | `bool` (la fiche est-elle visible dans l'annuaire, RG-020) | T |

Publié par l'outbox de Directory à chaque recalcul de la projection `search_entries` qui change le nom affiché ou la publication d'une cible ; consommé par Patient (projection `directory_listings`, favoris, RG-028).

#### Compliance

| Événement (routing key) | Classification | Champ | Type | Classe |
| --- | --- | --- | --- | --- |
| `CoverageCatalogImportedIntegrationEvent` (`compliance.coverage-catalog-imported`) | `public` | `VersionId` | `Guid` | T |
| | | `ReferenceDate` | `DateOnly` (date de référence du catalogue) | T |
| | | `ImportedAt` | `DateTime` | T |
| | | `ConventionedEstablishmentIds` | `IReadOnlyList<Guid>` (établissements conventionnés de la version importée) | T |

Publié dans la transaction de l'import (outbox) ; consommé par Directory (colonne `accepts_cmu` de `search_entries`, recalcul des établissements concernés, D9).

#### Appointment (consommé par Directory dès l'itération 14, publié depuis l'itération 15)

| Événement (routing key) | Classification | Champ | Type | Classe |
| --- | --- | --- | --- | --- |
| `SlotsChangedIntegrationEvent` (`appointment.slots-changed`) | `public` | `ProfessionalId` | `Guid` | PRO |
| | | `SiteId` | `Guid` | T |
| | | `NextAvailableAt` | `DateTime?` (nul quand plus aucune disponibilité n'est ouverte) | T |

Le consommateur de Directory (colonne `next_available_at`) est livré et testé à l'itération 14 (événement publié par le test, D1) ; le **producteur est Appointment depuis l'itération 15, réalisé** (D8). `NextAvailableAt` est la première disponibilité **réservable en ligne** du praticien **sur le site** (plages `onlineBooking`, durée de l'acte, horizon et délai minimal de l'établissement, moins les périodes occupées), en UTC ; nul quand aucune n'est ouverte. Règle de publication : à chaque création, modification ou suppression de plage, blocage ou levée de blocage, et à chaque changement d'acte, d'appartenance, de suspension ou de paramètre consommé, Appointment recalcule la valeur du praticien **par site** et publie par l'outbox **seulement si la valeur change** par rapport à la dernière publiée (table `next_availabilities`) ; une tâche horaire recalcule les valeurs devenues passées ou entrées dans le délai minimal. Aucune donnée personnelle (identifiants et date seulement).

### Plateforme (itération 15)

#### Directory

| Événement (routing key) | Classification | Champ | Type | Classe |
| --- | --- | --- | --- | --- |
| `SiteChangedIntegrationEvent` (`directory.site-changed`) | `internal` | `EstablishmentId` | `Guid` | T |
| | | `SiteId` | `Guid` | T |
| | | `Name` | `string` (nom du site) | T |
| | | `Active` | `bool` (`false` après désactivation) | T |

Publié par Directory dans la transaction de chaque création de site (outbox ; Directory n'offre ni modification ni désactivation de site à l'itération 15, `Active` vaut donc toujours vrai), et une fois par site existant par la commande de rattrapage `publish-sites` (idempotente : le consommateur recalcule par clé). Consommé par Appointment (projection `sites`, validation du site d'une plage, D4). Aucune position, adresse ni horaire dans le payload (l'annuaire public les porte).

### Plateforme (itération 16)

Événements du rendez-vous de la plateforme et des notifications (contrat posé à la Task 3, avant le code ; statut « Réalisé (itération 16) »). Mêmes conventions que les sections précédentes. **Aucun événement ne porte de téléphone, de motif, de spécialité, de nom de patient ni de texte libre** : le destinataire d'un SMS est résolu par Notification dans sa projection `patient_contacts`. Le contexte d'établissement (RLS) est celui de l'enveloppe (`EstablishmentId`). Les rendez-vous sont créés avec l'enveloppe v2 ; les trois événements de rendez-vous remplacent ceux de l'ancien modèle (retirés, D1) : `appointment.cancelled.v2` et `appointment.rescheduled.v2` portent le suffixe `.v2` (rupture avec les anciennes clés, règle § 6.1) et **ne portent plus `Reason`** (texte libre, classe S).

#### Appointment

| Événement (routing key) | Classification | Champ | Type | Classe |
| --- | --- | --- | --- | --- |
| `AppointmentBookedIntegrationEvent` (`appointment.booked`) | `personal` | `AppointmentId` | `Guid` | T |
| | | `Code` | `string` (code court du rendez-vous, affiché au patient et à l'agenda) | T |
| | | `PatientId` | `Guid` (le patient concerné : la personne à charge pour un proche) | S |
| | | `BookedByPatientId` | `Guid` (le patient qui a réservé : destinataire des SMS, RG-039 ; égal à `PatientId` pour soi) | S |
| | | `ProfessionalId` | `Guid` | PRO |
| | | `SiteId` | `Guid` | T |
| | | `ActId` | `Guid` | T |
| | | `Start` | `DateTime` (UTC) | S (créneau de soin) |
| | | `PaymentMode` | `string` (`on_site` ; `online` à partir de l'itération 17) | F |
| | | `AmountXof` | `int` (tarif de l'acte, XOF) | F |
| `AppointmentCancelledV2IntegrationEvent` (`appointment.cancelled.v2`) | `personal` | `AppointmentId` | `Guid` | T |
| | | `Code` | `string` | T |
| | | `PatientId` | `Guid` | S |
| | | `BookedByPatientId` | `Guid` | S |
| | | `ProfessionalId` | `Guid` | PRO |
| | | `SiteId` | `Guid` | T |
| | | `Start` | `DateTime` (UTC, début du rendez-vous annulé) | S |
| | | `CancelledBy` | `string` (`patient`, `establishment`) | T |
| `AppointmentRescheduledV2IntegrationEvent` (`appointment.rescheduled.v2`) | `personal` | `AppointmentId` | `Guid` | T |
| | | `Code` | `string` | T |
| | | `PatientId` | `Guid` | S |
| | | `BookedByPatientId` | `Guid` | S |
| | | `ProfessionalId` | `Guid` (du **nouveau** créneau) | PRO |
| | | `SiteId` | `Guid` (du **nouveau** créneau) | T |
| | | `OldStart` | `DateTime` (UTC) | S |
| | | `NewStart` | `DateTime` (UTC) | S |
| `SlotReleasedIntegrationEvent` (`appointment.slot-released`) | `personal` | `SlotId` | `Guid` (UUID v5 déterministe du créneau libéré) | T |
| | | `ProfessionalId` | `Guid` | PRO |
| | | `SiteId` | `Guid` | T |
| | | `ActId` | `Guid` | T |
| | | `Start` | `DateTime` (UTC) | T |
| | | `OfferId` | `Guid` (offre de la liste d'attente : lien `/rendez-vous/offre/{offerId}`) | T |
| | | `WaitlistPatientId` | `Guid` (l'inscrit auquel le créneau est offert) | S |
| | | `RecipientPatientId` | `Guid` (le patient qui reçoit le SMS : celui qui a inscrit, le responsable pour une personne à charge, RG-039 ; égal à `WaitlistPatientId` pour soi) | S |
| | | `ExpiresAt` | `DateTime` (UTC, échéance de l'offre : 30 minutes, RG-040) | T |

Publiés par l'outbox d'Appointment **dans la transaction** de la réservation, de l'annulation (patient, établissement, suspension) et du déplacement ; `appointment.slot-released` est publié **pour le premier inscrit** quand une période `booked` est libérée (annulation ou déplacement) dans la fenêtre d'une inscription active, puis pour le suivant à l'échéance de l'offre sans réservation (tâche périodique, D12). Rejeu sans effet de bord : le consommateur déduplique par `EventId`. Un événement d'annulation ou de déplacement est publié une fois par transition (clé `AppointmentId` et état). **Pas de motif ni de spécialité** : `ActId` désigne un acte, jamais son libellé.

#### Notification

| Événement (routing key) | Classification | Champ | Type | Classe |
| --- | --- | --- | --- | --- |
| `NotificationDeliveryFailedIntegrationEvent` (`notification.delivery-failed`) | `internal` | `NotificationId` | `Guid` | T |
| | | `Channel` | `string` (`sms`) | T |
| | | `ReasonCode` | `string` (code fermé : `provider_error`, `invalid_recipient`, `timeout`, `unknown`) | T |

Publié après le **troisième essai** infructueux d'envoi (essais espacés, D11), pour la supervision (métrique) ; **aucun consommateur** au MVP. **Aucun numéro de téléphone, aucun motif libre, aucun texte de SMS** : le code est fermé et ne reprend pas le message du fournisseur.

### Plateforme (itération 17)

Événements du paiement en ligne (contrat posé à la Task 3, avant le code ; publiés depuis les Tasks 4 à 6, `appointment.admin-action-recorded` depuis la Task 7 : statut par événement au § 6.2). Mêmes conventions que les sections précédentes. **Aucun événement ne porte de numéro payeur, de donnée de carte, de motif saisi, de spécialité, de nom de patient ni de texte libre** (D13). Appointment et Payment ne communiquent que par ces événements (D3). Le contexte d'établissement (RLS) est celui de l'enveloppe (`EstablishmentId`). Publication par l'outbox, consommation idempotente par l'inbox, insensible au rejeu et à l'ordre d'arrivée.

#### Appointment

| Événement (routing key) | Classification | Champ | Type | Classe |
| --- | --- | --- | --- | --- |
| `AppointmentPaymentRequestedIntegrationEvent` (`appointment.payment-requested`) | `personal` | `AppointmentId` | `Guid` | T |
| | | `Code` | `string` (code court du rendez-vous) | T |
| | | `PatientId` | `Guid` (le patient concerné) | S |
| | | `BookedByPatientId` | `Guid` (le patient qui a réservé) | S |
| | | `AmountXof` | `int` (montant à payer en ligne, figé, D5 ; pas le tarif) | F |
| | | `ExpiresAt` | `DateTime` (UTC, échéance de la retenue, D4) | T |
| `AppointmentPaymentUnappliedIntegrationEvent` (`appointment.payment-unapplied`) | `internal` | `AppointmentId` | `Guid` | T |
| | | `PaymentId` | `Guid` | T |
| | | `ReasonCode` | `string`, code fermé : `slot_unavailable` (créneau pris ou plus réservable), `appointment_cancelled`, `appointment_past` | T |
| `AppointmentExpiredIntegrationEvent` (`appointment.expired`) | `personal` | `AppointmentId` | `Guid` | T |
| | | `Code` | `string` | T |
| | | `PatientId` | `Guid` | S |
| | | `BookedByPatientId` | `Guid` (destinataire de la notification, RG-039) | S |
| `AppointmentAdminActionRecordedIntegrationEvent` (`appointment.admin-action-recorded`) | `internal` | voir « Journal d'audit » ci-dessus (action `support-view-appointments`, `SubjectKind` `patient`) | | |

**Champs additifs** de `appointment.cancelled.v2` (fiche de l'itération 16 inchangée par ailleurs) :

| Événement (routing key) | Classification | Champ | Type | Classe |
| --- | --- | --- | --- | --- |
| `AppointmentCancelledV2IntegrationEvent` (`appointment.cancelled.v2`) | `personal` | `RefundEligible` | `bool` : faux **seulement** si le patient annule hors délai un rendez-vous payé par acompte (D10) ; vrai dans tous les autres cas. **Absent = vrai** (aucun paiement en ligne n'existe avant l'itération 17). Sans effet si aucun paiement n'a réussi | F |
| | | `WasConfirmed` | `bool` : faux si le rendez-vous était `pending_payment` au moment de l'annulation ; **absent = vrai** | T |

Un rendez-vous `pending_payment` annulé publie aussi `appointment.cancelled.v2`. **Règle Notification** : si `WasConfirmed` est faux **et** `CancelledBy = patient`, notification de l'application seule, **sans SMS** ; dans tous les autres cas (annulation par l'établissement d'un rendez-vous en attente comprise), SMS et application.

**`appointment.booked`** garde son format ; seule la date de publication change en paiement en ligne : à la **confirmation** (paiement vérifié), et non à la réservation. `PaymentMode` vaut alors `online` et `AmountXof` reste le tarif de l'acte.

#### Payment

| Événement (routing key) | Classification | Champ | Type | Classe |
| --- | --- | --- | --- | --- |
| `PaymentSucceededIntegrationEvent` (`payment.succeeded`) | `personal` | `PaymentId` | `Guid` | T |
| | | `AppointmentId` | `Guid` | T |
| | | `PatientId` | `Guid` | S |
| | | `BookedByPatientId` | `Guid` | S |
| | | `AmountXof` | `int` (montant encaissé) | F |
| | | `Channel` | `string` (`orange`, `mtn`, `moov`, `wave`, `card`) | F |
| | | `ProviderReference` | `string` (référence de l'agrégateur, jamais journalisée) | F |
| | | `SucceededAt` | `DateTime` (UTC) | T |
| `PaymentFailedIntegrationEvent` (`payment.failed`) | `personal` | `PaymentId` | `Guid` | T |
| | | `AppointmentId` | `Guid` | T |
| | | `Code` | `string` | T |
| | | `PatientId` | `Guid` | S |
| | | `BookedByPatientId` | `Guid` | S |
| | | `ReasonCode` | `string`, code fermé : `declined`, `insufficient_funds`, `cancelled_by_payer`, `timeout`, `provider_error` | T |
| `PaymentRefundedIntegrationEvent` (`payment.refunded`) | `personal` | `PaymentId` | `Guid` | T |
| | | `RefundId` | `Guid` | T |
| | | `AppointmentId` | `Guid` | T |
| | | `Code` | `string` | T |
| | | `PatientId` | `Guid` | S |
| | | `BookedByPatientId` | `Guid` | S |
| | | `AmountXof` | `int` (montant de **ce** remboursement) | F |
| | | `Cause` | `string`, code fermé : `cancellation`, `unapplied_payment`, `manual` | T |
| `PaymentAdminActionRecordedIntegrationEvent` (`payment.admin-action-recorded`) | `internal` | voir « Journal d'audit » ci-dessus (action `view-payment`, `SubjectKind` `payment`) | | |

`payment.refunded` est publié à l'**aboutissement** d'un remboursement, jamais à sa demande ; `Cause` distingue le remboursement abouti du paiement tardif remboursé (D12). Le **motif saisi** d'un remboursement manuel n'y figure jamais (D11). Un succès reçu pour une transaction déjà `failed` ne publie pas `payment.succeeded` : il est journalisé et remboursé (`Cause = unapplied_payment`, D8).

### Plateforme (itération 18)

Événements de l'accueil et de la facturation sur place (contrat posé à la Task 3, **avant** le code ; statut « Spécifié (itération 18) » : rien n'est encore publié ni consommé). Mêmes conventions que les sections précédentes. **Aucun événement ne porte d'acte, de motif, de spécialité ni de texte libre** ; le nom d'un patient ne figure que dans les champs `DisplayName` des événements `patient.*` ci-dessous (D5, validé par le DPO, CR du 18/12/2026) et son téléphone, pour un patient non réclamé, dans `patient.registered-by-establishment`. Le motif d'une écriture inverse ne quitte pas Billing (D10). Le contexte d'établissement est celui de l'enveloppe (`EstablishmentId`). Publication par l'outbox, consommation idempotente par l'inbox, insensible au rejeu et à l'ordre d'arrivée.

#### Patient

| Événement (routing key) | Classification | Champ | Type | Classe |
| --- | --- | --- | --- | --- |
| `PatientRegisteredByEstablishmentIntegrationEvent` (`patient.registered-by-establishment`) | `personal` | `PatientId` | `Guid` | S |
| | | `DisplayName` | `string?` (prénom et nom ; jamais journalisé) ; absent quand un dossier existant est lié | P |
| | | `Phone` | `string?` (E.164 ; jamais journalisé) ; absent quand un dossier existant est lié, et pour une personne à charge | P |
| | | `RegisteredAt` | `DateTime` (UTC) | T |

**Champ additif `DisplayName`** (`string?`, prénom et nom, classe P ; absent = inconnu, la projection n'est pas modifiée) de `patient.registered`, `patient.profile-updated`, `patient.dependent-added` (nom de la **personne à charge**) et `patient.dependent-updated` (nom de la personne à charge). Projeté dans Appointment et Billing, effacé à `patient.account-deleted` (compte et `AnonymisedDependentIds`), pierre tombale comme pour les autres projections. Rattrapage : `republish-profiles` (aucun SMS).

**Dossier déjà connu (P7)** : quand le secrétariat lie un dossier existant (téléphone, nom et date de naissance identiques), `patient.registered-by-establishment` est publié avec `PatientId` et `RegisteredAt` **sans** `DisplayName` ni `Phone` : le dossier n'est ni modifié ni recopié, les projections qui le connaissent restent en l'état (champ absent = inchangé) et le contexte d'établissement de l'enveloppe suffit à établir le lien. La réponse de l'API ne dit pas lequel des deux cas s'est produit.

**Mineur et responsable (P8)** : l'enfant et son responsable donnent chacun un `patient.registered-by-establishment` (le `Phone` n'est porté que par le responsable, seulement pour un dossier nouveau). Le rattachement nouveau publie `patient.dependent-added` (`GuardianPatientId`, `DependentPatientId`, `Relationship`, `LegalRepresentative`, `GuardianKind`, `MissingFields` de l'enfant, `DisplayName` de l'enfant ; responsable créé par le secrétariat : représentant légal, P14) ; il est consommé comme ceux du parcours patient (projections `guardianships`). Notification tient le contact SMS d'un responsable **sans compte** par `patient.registered-by-establishment` (`patient_contacts`).

#### Appointment

| Événement (routing key) | Classification | Champ | Type | Classe |
| --- | --- | --- | --- | --- |
| `AppointmentPatientArrivedIntegrationEvent` (`appointment.patient-arrived`) | `personal` | `AppointmentId` | `Guid` | T |
| | | `PatientId` | `Guid` | S |
| | | `ArrivedAt` | `DateTime` (UTC) | S |
| `AppointmentCompletedIntegrationEvent` (`appointment.completed`) | `personal` | `AppointmentId` | `Guid` | T |
| | | `PatientId` | `Guid` | S |
| | | `CompletedAt` | `DateTime` (UTC) | S |
| `AppointmentNoShowIntegrationEvent` (`appointment.noshow`) | `personal` | `AppointmentId` | `Guid` | T |
| | | `PatientId` | `Guid` | S |
| | | `DeclaredAt` | `DateTime` (UTC) | S |
| `AppointmentSnapshotIntegrationEvent` (`appointment.snapshot`) | `personal` | `AppointmentId` | `Guid` | T |
| | | `Code` | `string` | T |
| | | `PatientId` | `Guid` | S |
| | | `BookedByPatientId` | `Guid?` (absent pour une réservation du secrétariat) | S |
| | | `ProfessionalId` | `Guid` | PRO |
| | | `SiteId` | `Guid` | T |
| | | `Start` | `DateTime` (UTC) | S |
| | | `Status` | `string` (statut courant du rendez-vous) | T |
| | | `PaymentMode` | `string` (`on_site`, `online`) | F |
| | | `AmountXof` | `int` (tarif, XOF) | F |

`appointment.snapshot` est publié **par la seule commande** `republish-appointments` (D13) : il alimente Billing (factures des rendez-vous existants) et Patient (liens `establishment_patients`), jamais Notification. Rejeu sans effet. `appointment.completed` n'a pas de consommateur au MVP.

**`BookedByPatientId` devient facultatif** (P2) dans `appointment.booked`, `appointment.cancelled.v2` et `appointment.rescheduled.v2` : absent pour une réservation du secrétariat. Les consommateurs sont adaptés **avant** que le producteur n'omette le champ.

**Destinataires des SMS (P9)** : avec `BookedByPatientId`, lui seul (inchangé). Sans ce champ, le patient, ou, s'il est à charge, **chaque** responsable actif (Notification consomme pour cela `patient.dependent-*`). Le dédoublonnage tient compte du destinataire : un envoi par rendez-vous, nature, échéance **et destinataire**, confirmations, rappels, annulations et déplacements compris.

#### Annulation d'une saisie, demandes de responsable et fusion (P14, P16 à P19)

| Événement (routing key) | Classification | Champ | Type | Classe |
| --- | --- | --- | --- | --- |
| `AppointmentArrivalCancelledIntegrationEvent` (`appointment.arrival-cancelled`) | `personal` | `AppointmentId` | `Guid` | T |
| | | `PatientId` | `Guid` | S |
| | | `CancelledAt` | `DateTime` (UTC) | S |
| `AppointmentNoShowCancelledIntegrationEvent` (`appointment.noshow-cancelled`) | `personal` | `AppointmentId` | `Guid` | T |
| | | `PatientId` | `Guid` | S |
| | | `CancelledAt` | `DateTime` (UTC) | S |
| `GuardianRequestedIntegrationEvent` (`patient.guardian-requested`) | `personal` | `RequestId` | `Guid` | T |
| | | `GuardianPatientId` (responsable **sollicité**) | `Guid` | S |
| | | `ChildPatientId` (son enfant) | `Guid` | S |
| | | `RequestedAt`, `ExpiresAt` | `DateTime` (UTC) | T |
| `PatientMergedIntegrationEvent` (`patient.merged`) | `personal` | `SourcePatientId` (alias) | `Guid` | S |
| | | `TargetPatientId` (dossier conservé) | `Guid` | S |
| | | `MergedAt` | `DateTime` (UTC) | T |

**Annulation d'une saisie (P16)** : Billing annule la facture sur place sans somme reçue, la garde sinon, la rouvre à une nouvelle arrivée (même numéro) et rétablit le tarif après une absence annulée ; aucun encaissement n'est effacé. **Ordre d'arrivée** : le consommateur garde, par rendez-vous, la date de la dernière transition appliquée (`ArrivedAt`, `DeclaredAt`, `CancelledAt`) ; un événement plus ancien est ignoré, y compris une arrivée reçue après son annulation. Aucun SMS.

**Demande de responsable (P18)** : `patient.guardian-requested` ne porte **ni** le demandeur, **ni** nom, **ni** établissement, et son **enveloppe n'a pas d'`EstablishmentId`**, bien qu'il naisse d'une saisie d'établissement. Seul Notification le consomme : notification de l'application du sollicité, aucun SMS. Le détail se lit par `listMyGuardianRequests`. Refus, silence et échéance ne publient rien. Aucun événement n'informe le demandeur ni l'établissement de l'existence de la demande.

**Fusion (P19)** : publié par Patient à l'accord, après `patient.dependent-guardian-added` (`DependentPatientId` = dossier conservé, `GuardianPatientId` = demandeur, `AddedByPatientId` = responsable qui accepte). Enveloppe sans `EstablishmentId`. Chaque consommateur enregistre d'abord l'**alias** (`SourcePatientId` vers `TargetPatientId`), puis rattache ses données sous la portée système `PatientMerge`. **Rejeu** : sans effet (alias déjà connu, plus rien à rattacher). **Ordre** : tout événement tardif qui porte `SourcePatientId` est résolu vers `TargetPatientId` avant d'être appliqué, sans recréer de ligne sous l'alias ; un `patient.merged` reçu avant les données du dossier source suffit à les rattacher à leur arrivée. Le nom projeté sous l'alias est effacé. `patient.account-deleted` porte aussi les alias dans `AnonymisedDependentIds`. Preuves de consentement et journaux ne sont pas réécrits : ils se lisent par l'alias.

| Consommateur de `patient.merged` | Ce qui est rattaché |
| --- | --- |
| Appointment | Rendez-vous (chevauchements **conservés**, marqués hors de `appointments_patient_no_overlap`), liste d'attente (une seule inscription active par praticien : la plus ancienne), nom projeté, `guardianships` |
| Billing | Factures et rendez-vous facturables, `guardianships`, nom |
| Payment | Paiements et rendez-vous à payer, `guardianships` (le journal des transitions n'est pas réécrit) |
| Notification | Envois planifiés, notifications de l'application, `guardianships` |
| Compliance | `guardianships`, résolution de l'alias à la lecture des consentements et du journal d'accès |

**Information des responsables (P14, P17)**, par les événements existants, complétés : `patient.dependent-added` reçoit `AddedByEstablishment` (`bool?`, additif ; vrai pour un enfant créé par le secrétariat) : Notification prévient alors le responsable (`dependent_added`). `patient.dependent-guardian-added` voit `AddedByPatientId` devenir **facultatif** (absent : ajouté par un établissement, `addEstablishmentPatientGuardian`) : Notification prévient alors le responsable ajouté et l'autre responsable (`guardian_added`). Notification de l'application seulement, aucun SMS ; pour un dossier sans compte elle n'est lue qu'après le rattachement. Les consommateurs sont adaptés **avant** que le producteur n'omette le champ.

#### Payment

| Événement (routing key) | Classification | Champ | Type | Classe |
| --- | --- | --- | --- | --- |
| `PaymentSnapshotIntegrationEvent` (`payment.snapshot`) | `personal` | `PaymentId` | `Guid` | T |
| | | `AppointmentId` | `Guid` | T |
| | | `PatientId` | `Guid` | S |
| | | `BookedByPatientId` | `Guid` | S |
| | | `AmountXof` | `int` (montant encaissé) | F |
| | | `SucceededAt` | `DateTime` (UTC) | T |
| | | `Refunds` | liste des remboursements **aboutis** : `RefundId` (`Guid`), `AmountXof` (`int`), `RefundedAt` (`DateTime`) ; vide si aucun | F |

`payment.snapshot` est publié **par la seule commande** `republish-payments` (D13), pour les paiements réussis, remboursés en totalité compris ; lu par Billing seul. Billing déduplique par `PaymentId` et `RefundId` : un `payment.refunded` déjà porté par un instantané, ou l'inverse, ne produit qu'une écriture inverse. `appointment.booked` et `payment.succeeded` ne sont **jamais** republiés.

#### Noms des établissements et des sites (P12)

Billing consomme deux événements **inchangés** de Directory pour nommer l'établissement et le site (reçu, clôture) : `directory.listing-changed` (`Kind` = `establishment` seulement, `DisplayName`, que la fiche soit publiée ou non) et `directory.site-changed` (`Name`). Rattrapage par les commandes existantes : `rebuild-search --republish` et `publish-sites`.

#### Billing

| Événement (routing key) | Classification | Champ | Type | Classe |
| --- | --- | --- | --- | --- |
| `InvoiceSettledIntegrationEvent` (`billing.invoice.settled`) | `personal` | `InvoiceId` | `Guid` | T |
| | | `PatientId` | `Guid` | S |
| | | `AmountXof` | `int` (montant de la facture soldée) | F |
| | | `Means` | `IReadOnlyList<string>` (moyens distincts : `cash`, `mobile_money`, `card`, `online`) | F |

Publié à chaque passage d'une facture à `paid` ; **non publié** pour une facture créée par une reprise (instantanés). Notification : notification de l'application seulement, **aucun SMS** (P6).

#### Files d'attente (itération 18)

| Service | Files ajoutées (`<file>` = service, puis routing key), chacune avec sa DLQ et ses files de retry |
| --- | --- |
| Billing | `billing.appointment.booked`, `billing.appointment.patient-arrived`, `billing.appointment.rescheduled.v2`, `billing.appointment.cancelled.v2`, `billing.appointment.noshow`, `billing.appointment.snapshot`, `billing.payment.succeeded`, `billing.payment.refunded`, `billing.payment.snapshot`, `billing.patient.registered`, `billing.patient.registered-by-establishment`, `billing.patient.profile-updated`, `billing.patient.dependent-added`, `billing.patient.dependent-guardian-added`, `billing.patient.dependent-updated`, `billing.patient.dependent-removed`, `billing.patient.account-deleted`, `billing.directory.listing-changed`, `billing.directory.site-changed`, `billing.appointment.arrival-cancelled`, `billing.appointment.noshow-cancelled`, `billing.patient.merged` |
| Patient | `patient.appointment.booked`, `patient.appointment.snapshot` |
| Appointment | `appointment.patient.registered-by-establishment`, `appointment.patient.merged` |
| Payment | `payment.patient.merged` |
| Compliance | `compliance.patient.merged` |
| Notification | `notification.patient.registered-by-establishment`, `notification.patient.dependent-added`, `notification.patient.dependent-guardian-added`, `notification.patient.dependent-updated`, `notification.patient.dependent-removed`, `notification.billing.invoice.settled`, `notification.patient.guardian-requested`, `notification.patient.merged` |

## 5. Garanties de livraison

Le README annonce « au moins une fois, sans doublon d'effet ». À partir de l'itération 01 :

- **At-least-once à la publication** : l'outbox ne marque une ligne « traitée » qu'après la **confirmation du courtier** (publisher confirms, D2). Un nack ou une erreur laisse la ligne en attente, `AttemptCount` est incrémenté, et la publication est retentée ; `MessageId` est stable (D1). Les instances multiples ne publient pas les mêmes lignes (bail, D5).
- **Retry à la consommation** : une **première tentative puis 3 retries** (D10), à 5 s, 30 s puis 2 min (`RetryDelays`, files `<file>.retry.<délai en ms>ms`, D4). Le gestionnaire est appelé **au plus 4 fois** (`MaxRetryCount` = 3 = nombre de retries après la première tentative). Le compteur voyage dans l'en-tête `x-retry-count`.
- **DLQ** : au-delà de `MaxRetryCount`, le message est copié dans `<file>.dlq` avec `x-last-error`, puis acquitté. Un message **non désérialisable** (`JsonException` ou résultat null) part **directement** en DLQ, sans retry (D11). Si `UseDeadLetterQueue = false`, un message qui épuise ses retries est journalisé en `Error` puis acquitté (perdu). La copie vers une file de retry ou la DLQ est publiée sur un canal à confirms **avant** l'ack de l'original ; si cette publication échoue, l'original est rejeté avec `requeue: true` (D11). La copie est publiée avec `mandatory: true` : si la file cible n'existe pas (supprimée à la main, ancien palier), le courtier renvoie le message et la publication lève une exception ; l'hôte **redéclare alors la file cible** (idempotent, mêmes arguments) et retente la copie **une seule fois**. Si la copie reste non confirmée (redéclaration impossible, nack), l'original n'est jamais acquitté : l'erreur est journalisée en `Critical`, puis, après une attente de 1 s, il est remis en file, ce qui limite la redélivrance à environ une par seconde pour la file sur l'instance (le dispatcher d'un canal est séquentiel) au lieu de boucler. **Cas du canal fermé** : si la redéclaration échoue au niveau du canal (par exemple `PRECONDITION_FAILED`), le courtier ferme le canal et le `nack` échoue à son tour ; l'hôte journalise l'échec en `Critical` sans le propager, le courtier remet l'original en file à la fermeture du canal (aucune perte), et **l'hôte recrée le canal et le consommateur de cette file dans le processus** (itération 06, 7.7, D18 : topologie redéclarée de façon idempotente, nouvelle tentative à attente croissante bornée de 1 s à 30 s, sans arrêt de l'application, acquittement manuel conservé ; les messages non acquittés du canal fermé sont remis en file par le courtier et l'idempotence par `MessageId` absorbe les redélivrances). Une coupure de connexion reste prise en charge par la récupération automatique du client (REV-01-002, REV-01-015, REV-01-019).
- **Rejeu DLQ** : republier le corps, la routing key et le `MessageId` **sans** `x-retry-count` (D7, procédure du [runbook](../RUNBOOKS.md)) ; le claim ayant été libéré, le message est retraité.
- **Échec définitif (cible, itération 02, D5)** : un gestionnaire qui lève `PermanentIntegrationEventException` (uniquement pour un `Result` en échec de code `Validation`) envoie le message **directement** en `<file>.dlq`, sans retry ; le claim est libéré, `x-last-error` est posé, le message est acquitté. Tout autre échec (`NotFound`, `Conflict`, `Internal`, exception) suit le retry différé puis la DLQ. Avant l'itération 02, un `Result` en échec était seulement journalisé et le message acquitté (défaut 2.4).
- **Effet métier (cible, itération 02)** : « sans doublon d'effet » repose sur l'**idempotence métier** de chaque gestionnaire (clés du §2.3, D1) en plus du claim par `MessageId` : deux livraisons du même événement, même avec deux `MessageId` différents ou après purge du claim, ne produisent qu'un effet. Seul `Duplicate` (D9) vaut succès.
- **Claim « en cours » (itération 02, REV-02-001)** : un message dont le claim est actif mais non traité (crash d'une instance, autre instance au travail) **n'est jamais acquitté sans traitement** : il repasse par la file de retry du premier palier sans consommer le budget de tentatives, puis est traité une fois le claim expiré (§3.3). Une indisponibilité du store (claim ou libération) ne fait perdre aucun message.
- **Démarrage sans courtier (itération 06, 7.1, D23)** : si RabbitMQ est injoignable au démarrage, l'hôte consommateur ne fait pas échouer l'application. Après une première tentative bornée à 5 s, la connexion puis les abonnements sont établis en arrière-plan avec la même attente croissante bornée que la reprise du canal (1 s, 2 s, ... 30 s), jusqu'au succès ou à l'arrêt de l'hôte ; journaux `Warning` par tentative échouée et `Information` à la connexion. Billing, MedicalRecords et Notification démarrent donc sans RabbitMQ ; aucun message n'est consommé tant que le courtier est absent, ceux publiés entre-temps restent dans les files et sont consommés ensuite.

Défauts du chantier 1 (état de l'existant avant l'itération 01 et traitement) :

| ID | Limite constatée à l'itération 00 | Traitement par l'itération 01 | Statut |
| --- | --- | --- | --- |
| 1.1 | `MessageId` régénéré à chaque publication : une republication par l'outbox contourne la déduplication du consommateur | `MessageId` = `Id` de la ligne d'outbox (D1) | Corrigé (itération 01, test `Given_OutboxMessage_When_PublishedTwice_Then_MessageIdIsIdentical`) |
| 1.2 | Pas de *publisher confirms* : l'outbox peut marquer « traité » un message que le courtier n'a pas reçu (perte silencieuse) | Confirms activés, un nack lève une exception (D2, D3) | Corrigé (itération 01, test `Given_BrokerNack_When_Publishing_Then_OutboxRowStaysPending`) |
| 1.3 | Le claim n'est pas libéré avant l'envoi en DLQ : un message rejoué est acquitté et ignoré pendant 24 h | `RemoveClaim` à chaque échec et avant la DLQ | Corrigé (itération 01, test `Given_MessageInDlq_When_Replayed_Then_HandlerIsInvoked`) |
| 1.4 | Retry immédiat (`requeue: true`, sans délai) : trois tentatives en quelques millisecondes | Files de retry par palier (D4), D10 | Corrigé (itération 01, tests `Given_TransientHandlerFailure_…` et `Given_PermanentHandlerFailure_…`) |
| 1.5 | Compteur de tentatives en mémoire, par instance | En-tête `x-retry-count` (D4), `IMessageRetryStore` supprimé (D6) | Corrigé (itération 01, mêmes tests : compteur porté par l'en-tête) |
| 1.6 | Outbox non sûre en multi-instance : doublons de publication | Bail et `FOR UPDATE SKIP LOCKED`, garde de bail (D5) | Corrigé (itération 01, tests `Given_TwoProcessors_…`, `OutboxProcessorLeaseGuardTests`, `OutboxStoreLeaseOwnershipTests`) |
| 1.7 | `traceparent` absent sans listener ; span `rabbitmq.publish` close avant l'envoi effectif | Span englobant l'envoi, repli sur `Activity.Current` ; l'activité `outbox.publish` est créée localement quand aucun listener n'écoute | Code livré. Maillon outbox vers message prouvé par `Given_OutboxRowWithTraceParent_When_Published_Then_MessageCarriesSameTraceId` ; maillon HTTP : CT-01-006 non exécuté (réserve) |
| 1.8 | **Format JSON incompatible** (REV-00-001) : producteurs en camelCase, consommateur sensible à la casse ; champs vides côté Billing, MedicalRecords et Notification (par exemple une facture brouillon liée à `AppointmentId = Guid.Empty`) | `IntegrationEventJson.Options` partagées : camelCase en écriture, lecture insensible à la casse (D9) | Corrigé (itération 01, test `Given_ProducerFormatPayload_…`) |
| 1.9 | **Exchange figé côté producteurs** (REV-00-003) : `"healthy.exchange"` écrit en dur dans les 16 gestionnaires ; `RabbitMQ:ExchangeName` ne change que la déclaration et la liaison | `EfCoreOutboxWriter` lit `RabbitMQ:ExchangeName` ; `IOutboxWriter.EnqueueAsync` perd son paramètre `exchange` (D8) | Corrigé (itération 01, tests `ProducerExchangeConfigurationTests` de Patient et Appointment) |

Défauts des chantiers 2 et 7 (idempotence des consommateurs, traités par l'itération 02) :

| ID | Limite constatée | Traitement visé par l'itération 02 | Statut |
| --- | --- | --- | --- |
| 2.1 | MedicalRecords crée un dossier « Registration » à chaque `patient.created` reçu | Pré-contrôle par patient et index unique filtré `IX_MedicalRecords_PatientId_Registration_Unique` (D1) | Cible (itération 02) |
| 2.2 | MedicalRecords et Notification utilisent le store d'idempotence en mémoire | Store durable par défaut (D7), table `ProcessedIntegrationMessages` | Cible (itération 02) |
| 2.3 | Billing ne cherche qu'une facture en brouillon : une facture émise puis un événement rejoué donnent un second brouillon | Recherche par `AppointmentId` quel que soit le statut, index unique `IX_Invoices_AppointmentId_Unique` (D6) | Cible (itération 02) |
| 2.4 | Un `Result` en échec est seulement journalisé : le message est acquitté, l'effet est perdu | `PermanentIntegrationEventException` pour `Validation`, exception ordinaire pour les autres échecs, `Duplicate` seul succès (D5, D9) | Cible (itération 02) |
| 2.5 | Idempotence des 8 gestionnaires de Notification non garantie | `SourceEventId` et index unique `IX_Notifications_SourceEventId_TargetId_Type_Unique` (D1) | Cible (itération 02) |
| 7.2 | Appels BDD synchrones du store EF dans un consommateur asynchrone | Interface asynchrone (D2) | Cible (itération 02) |
| 7.3 | Doublon détecté par recherche de texte | `SqlState == "23505"` (D3) | Cible (itération 02) |
| 7.4 | Lignes expirées jamais purgées ; claim expiré non réclamable | `INSERT … ON CONFLICT`, deux durées, purge horaire (D4) | Cible (itération 02) |

Le statut réel de chaque défaut est tenu par la note d'itération et par `docs/PLAN_DE_TRAVAIL.md`.

Limites complémentaires constatées pour le catalogue (hors défauts 1.x) :

- Notification et MedicalRecords utilisent le magasin d'idempotence **en mémoire** : après redémarrage, un doublon est retraité (traité par l'itération 02 : store durable partout, voir §3.3).
- Le DLX `healthy.dlx` est partagé par tous les services ; seules les DLQ sont isolées par le nom de file.
- L'ordre des messages n'est **pas garanti** : ni par agrégat, ni entre instances d'un producteur, ni après un passage par une file de retry (limite documentée, hors périmètre).
- `RabbitMQMessagePublisher` (singleton) ne se connecte plus dans son constructeur (itération 06, 7.1) : la connexion, le canal et la déclaration de l'exchange (une fois par canal) sont réalisés de façon paresseuse à la première publication ; un courtier arrêté n'empêche donc pas le démarrage et la publication échoue (puis l'outbox appelle `MarkFailedAsync`, la ligne n'est pas perdue et la publication reprend au retour du courtier). Le health check RabbitMQ ouvre sa propre connexion, de façon asynchrone et avec un délai de 5 s.
- Les tests d'intégration de bout en bout qui traversent un gestionnaire producteur réel peuvent isoler l'exchange par la configuration `RabbitMQ:ExchangeName` une fois le défaut 1.9 corrigé (D8).
- Les événements ne portent ni version, ni producteur, ni identifiant de corrélation applicatif.
- Plusieurs événements contiennent des données personnelles ou de santé en clair, sans marquage de classification dans l'enveloppe.

Les évolutions ultérieures sont ajoutées à ce document par l'itération qui les réalise (décision D5 de l'itération 00) ; l'itération 01 y a consigné la messagerie fiable.

---

## 6. Événements cibles de la plateforme (MVP)

> **Statut de § 6.1 : réalisé à l'itération 09 (Task 9)**, voir § 3.2. Section ajoutée au cadrage de la plateforme (02/12/2026, phase 2). Elle fait foi pour les itérations à partir de 09 : les événements `staff.*`, `directory.*` et `compliance.verification-document-added` sont publiés depuis l'itération 12 (statut « Réalisé (itération 12) ») ; les événements `patient.*` de la plateforme et `compliance.consent-*` sont spécifiés à l'itération 13 (Task 3, statut « Réalisé (itération 13) », « Réalisé (itération 13) » posé à la Task 14) ; les autres ne le sont pas encore. Statuts mis à jour après les spécifications fonctionnelles (phase 3) ; les payloads sont figés par l'itération qui publie chaque événement. Références : [DAT § 9](../cadrage/HEALTHY-Architecture-Technique.md#9-messagerie-et-outbox), [sécurité](../cadrage/HEALTHY-Securite.md).

### 6.1 Enveloppe cible (évolution compatible) : réalisée (itération 09)

L'enveloppe ci-dessous est implémentée telle quelle (voir § 3.2 pour le détail de l'écriture et de la compatibilité). Les champs existants (`EventId`, `OccurredOn`) sont conservés ; la classe de base `IntegrationEvent` reçoit :

| Champ | Type | Règle |
| --- | --- | --- |
| `EventVersion` | `int` | Version du schéma de l'événement (défaut 1) ; une rupture crée une nouvelle routing key suffixée `.v2` |
| `Producer` | `string` | Nom du service producteur (`Appointment`, `Payment`…) |
| `CorrelationId` | `string?` | `X-Correlation-ID` de la requête d'origine |
| `EstablishmentId` | `Guid?` | Établissement concerné ; absent pour un événement transverse au patient. Le consommateur positionne ce contexte (RLS) avant d'écrire |
| `DataClassification` | `string` | `public`, `internal`, `personal` ou `health` (attribut `[EventClassification]` obligatoire sur chaque type d'événement). Un événement `health` ne contient que des identifiants |

Les événements existants (§ 2 à 4) reçoivent ces champs sans changer de routing key ; leurs payloads qui portent des données personnelles en clair (`patient.created`…) sont revus dans l'itération qui les migre.

### 6.2 Table de routage cible

| Routing key | Producteur | Consommateurs | Classification | Payload (champs principaux) | Statut |
| --- | --- | --- | --- | --- | --- |
| `patient.registered` | Patient | Patient (synchronisation Keycloak : claim `patient_id`, file `patient.identity-sync.registered`, D6), Notification (projection `patient_contacts`, D8 ; aucun SMS de bienvenue). Compliance ne le consomme plus (D4 : un consentement est un acte du patient, `grantConsent`) ; Appointment (champs manquants du profil, file `appointment.patient.registered`, itération 16), Billing (nom affiché, itération 18, file `billing.patient.registered`) ; Appointment projette aussi le nom (itération 18) | personal | `PatientId`, `KeycloakUserId`, `RegisteredAt`, `Channel` (app, web, secrétariat), `Phone` (E.164), `MissingFields` (noms, itération 16) ; `DisplayName` (champ additif, itération 18, D5) | Réalisé (itération 13) ; `DisplayName` : spécifié (itération 18) |
| `patient.registered-by-establishment` | Patient | Notification (projection `patient_contacts`, seul consommateur du téléphone ; aucun SMS de bienvenue), Appointment (nom affiché et lien avec l'établissement de l'enveloppe), Billing (nom affiché) | personal | `PatientId`, `DisplayName?`, `Phone?`, `RegisteredAt` (P7, P8) | Spécifié (itération 18) |
| `patient.guardian-requested` | Patient | Notification (notification de l'application du responsable sollicité, aucun SMS) ; enveloppe sans `EstablishmentId` | personal | `RequestId`, `GuardianPatientId`, `ChildPatientId`, `RequestedAt`, `ExpiresAt` | Spécifié (itération 18) |
| `patient.merged` | Patient | Appointment, Billing, Payment, Notification, Compliance (files `<service>.patient.merged`) | personal | `SourcePatientId`, `TargetPatientId`, `MergedAt` | Spécifié (itération 18) |
| `patient.profile-updated` | Patient | Appointment (champs manquants du profil, file `appointment.patient.profile-updated`, itération 16), Billing (nom affiché, itération 18) ; Appointment projette aussi le nom (itération 18) | personal | `PatientId`, `ChangedFields` (noms de champs, sans valeur), `UpdatedAt`, `MissingFields` (noms, itération 16) ; `DisplayName` (champ additif, itération 18, D5) | Réalisé (itération 13) ; `DisplayName` : spécifié (itération 18) |
| `patient.dependent-added` | Patient | Compliance (projection `guardianships`, D5), Appointment (projection `guardianships` : responsables d'une personne à charge, portée patient de `appointments`, itération 16, D7), Payment (projection `guardianships`, itération 17, D1), Billing (projection `guardianships` et nom affiché, itération 18, D1), Notification (responsable destinataire, itération 18, P2) | personal | `GuardianPatientId`, `DependentPatientId`, `Relationship`, `LegalRepresentative`, `GuardianKind`, `MissingFields` (itération 16) ; `DisplayName` (champ additif, itération 18, D5) ; `AddedByEstablishment` (additif, itération 18, P14) | Réalisé (itération 13) ; `DisplayName` : spécifié (itération 18) |
| `patient.dependent-guardian-added` | Patient | Compliance (projection `guardianships`, D5), Appointment (projection `guardianships`, itération 16, D7), Payment (projection `guardianships`, itération 17, D1), Billing (projection `guardianships`, itération 18), Notification (itération 18, P2) | personal | `DependentPatientId`, `GuardianPatientId`, `GuardianKind`, `AddedByPatientId` ; `AddedByPatientId` facultatif (itération 18, P17) | Réalisé (itération 13) ; consommateurs Billing et Notification : spécifiés (itération 18) |
| `patient.dependent-updated` | Patient | Compliance (projection `guardianships`, D5), Appointment (projection `guardianships`, itération 16, D7), Payment (projection `guardianships`, itération 17, D1), Billing (`guardianships` et nom affiché, itération 18), Notification (itération 18, P2) | personal | `DependentPatientId`, `GuardianPatientId`, `Relationship`, `GuardianKind`, `ChangedFields`, `MissingFields` (itération 16) ; `DisplayName` (champ additif, itération 18, D5) | Réalisé (itération 13) ; `DisplayName` : spécifié (itération 18) |
| `patient.dependent-removed` | Patient | Compliance (projection `guardianships`, D5), Appointment (projection `guardianships`, itération 16, D7), Payment (projection `guardianships`, itération 17, D1), Billing (itération 18), Notification (itération 18, P2) | personal | `DependentPatientId`, `GuardianPatientId`, `RemovedAt` | Réalisé (itération 13) ; consommateurs Billing et Notification : spécifiés (itération 18) |
| `patient.phone-changed` | Patient | Patient (synchronisation Keycloak : nom d'utilisateur et téléphone, révocation des sessions, file `patient.identity-sync.phone-changed`, D9), Notification seule (SMS à l'ancien et au nouveau numéro, projection `patient_contacts`, D8) | personal | `PatientId`, `OldPhone`, `NewPhone`, `ChangedAt` | Réalisé (itération 13) |
| `patient.deletion-requested` | Patient | Patient (révocation des sessions, file `patient.identity-sync.deletion-requested`, D10), Notification (SMS : date d'effet et moyen d'annuler) | personal | `PatientId`, `RequestedAt`, `EffectiveAt` | Réalisé (itération 13) |
| `patient.deletion-cancelled` | Patient | aucun au MVP | personal | `PatientId`, `CancelledAt` | Réalisé (itération 13) |
| `patient.account-deleted` | Patient | Patient (suppression du compte Keycloak, file `patient.identity-sync.account-deleted`), Notification (SMS de confirmation puis purge du contact), Compliance (aucune action : les consentements sont conservés comme preuve), Appointment (file `appointment.patient.account-deleted`, itération 16 : annulation des rendez-vous à venir du compte avec `CancelledBy = patient`, créneaux libérés et offerts à la liste d'attente, inscriptions et offres du compte closes, motifs d'annulation effacés sur tous ses rendez-vous ; même traitement pour chaque proche de `AnonymisedDependentIds`, un proche qui garde un autre responsable n'étant pas touché ; rejeu sans effet. Payment (itération 17 : numéro payeur masqué et projections effacés, transactions conservées sans donnée directe, D13). Les autres consommateurs ignorent ce champ). **Itération 18** : Appointment et Billing effacent le nom affiché (compte et `AnonymisedDependentIds`, D5) ; les factures sont conservées (file `billing.patient.account-deleted`) | personal | `PatientId`, `AnonymisedDependentIds` (identifiants ; absent = vide ; OccurredOn de l'enveloppe) | Réalisé (itération 13) ; consommateurs Appointment (itération 16) et Payment (itération 17) réalisés ; purge des noms : spécifiée (itération 18) |
| `patient.admin-action-recorded` | Patient | Compliance (`admin_audit_log`) | internal | `ActorId`, `ActorRoles`, `Action`, `SubjectKind`, `SubjectId`, `Reason`, `OccurredAt` | Réalisé (itération 13) |
| `staff.professional-submitted` | Staff | Notification (alerte à l'équipe de vérification, `Notification:VerificationTeamEmail`) | internal | `ProfessionalId`, `SubmittedAt` | Réalisé (itération 12) |
| `staff.professional-verified` | Staff | Directory (projection `establishment_practitioners`, publication ; recalcul de `search_entries`, itération 14), Staff (octroi du rôle `practitioner` au créateur non vérifié d'un cabinet, RG-016 et RG-011, file `staff.practitioner-grant`), Notification | internal | `ProfessionalId`, `Profession`, `SpecialtyCodes`, `VerifiedAt`, `VerifiedBy` ; republié à la levée d'une suspension (`suspended` vers `verified`, D10) | Réalisé (itération 12) |
| `staff.professional-suspended` | Staff | Directory (retrait ; recalcul de `search_entries`, itération 14), Appointment (projection transverse `professional_states` : plus de créneau publié ni de nouvelle plage, itération 15, D4 ; blocage des nouvelles réservations, itération 16), Notification | internal | `ProfessionalId`, `Reason`, `Until`, `CancelUpcomingAppointments` | Réalisé (itération 12) ; consommateur Appointment réalisé (itération 15) ; blocage des réservations et annulation des rendez-vous à venir si `CancelUpcomingAppointments` (`CancelledBy = establishment`, SMS RG-038) : réalisé (itération 16, D10) |
| `staff.professional-verification-withdrawn` | Staff | Directory (le professionnel n'est plus vérifié : projection `ProfessionalStates`, recalcul de la publication, RG-013) | internal | `ProfessionalId` (et `OccurredOn` de l'enveloppe) ; publié quand un profil `verified` ou `pending` repasse à `draft` parce que la profession ou le numéro d'Ordre change (D6) | Réalisé (itération 12) |
| `staff.membership-changed` | Staff | Directory (projection `establishment_practitioners` ; recalcul de `search_entries`, itération 14), Appointment (projection `establishment_practitioners` : rôles actifs d'un praticien dans l'établissement, itération 15, D4 ; quand le praticien n'a plus d'appartenance active de praticien dans l'établissement — statut `revoked` ou `expired`, ou rôle `practitioner` retiré — ses plages et ses blocages de cet établissement sont **supprimés** puis la prochaine disponibilité est recalculée, REV-15-001 ; une suspension, événement `staff.professional-suspended`, ne supprime rien ; rejeu sans effet), Staff (synchronisation Keycloak du claim `establishments`, file `staff.identity-sync.membership-changed`, D7), Notification (projection `establishment_admins`) | internal | `MembershipId`, `ProfessionalId` (absent tant que l'invitation n'est pas acceptée), `EstablishmentId`, `Roles`, `Status` (`invited`, `active`, `revoked`, `expired` ; `revoked` aussi par `revokeMembership`) | Réalisé (itération 12) ; consommateur Appointment réalisé (itération 15) |
| `staff.act-changed` | Staff | Directory (tarifs, CMU : table `public_acts` et `fee_min_xof`, itération 14), Appointment (projection `acts` : durées, réservable en ligne, suppression, itération 15, D4) | internal | `ActId`, `ProfessionalId`, `EstablishmentId`, `Label`, `DurationMinutes`, `FeeXof`, `DepositXof`, `CmuCovered`, `OnlineBooking`, `Deleted` | Réalisé (itération 12), champs `Label`, `DepositXof`, `OnlineBooking` ajoutés (itération 12) ; consommateur Appointment réalisé (itération 15) |
| `directory.establishment-verified` | Directory | Notification (administrateurs de l'établissement) | internal | `EstablishmentId`, `Name`, `VerifiedAt` ; republié à la levée d'une suspension (D10) | Réalisé (itération 12), consommateur Staff retiré (itération 12, D9 : une appartenance est active dès l'acceptation, RG-017) |
| `directory.establishment-settings-changed` | Directory | Appointment (projection `booking_settings` : horizon et délai minimal, itération 15, D4 ; délai d'annulation gratuite et paiement sur place, itération 16 ; `DepositPercent`, itération 17, D5 ; rattrapage : `dotnet Healthy.Directory.Api.dll publish-settings`, qui republie la version courante sous le même numéro), Notification (projection des `reminders` de l'établissement, en vigueur à la réservation, RG-083, itération 16, D11) | internal | `EstablishmentId`, `Settings` (valeurs effectives), `EffectiveFrom` | Réalisé (itération 12) ; consommateurs Appointment (itération 15, `DepositPercent` itération 17) et Notification (itération 16) réalisés |
| `directory.establishment-suspended` | Directory | Appointment (établissement non réservable et, si `CancelUpcomingAppointments`, annulation des rendez-vous à venir par l'établissement, SMS RG-038, itération 16, D10), Notification | internal | `EstablishmentId`, `Name`, `Reason`, `Until`, `CancelUpcomingAppointments` | Réalisé (itération 12) ; consommateur Appointment réalisé (itération 16) |
| `appointment.slots-changed` | Appointment | Directory (`next_available_at`, consommateur livré à l'itération 14, D1) | public | `ProfessionalId`, `SiteId`, `NextAvailableAt` (`DateTime?`, nul sans disponibilité) ; publié seulement si la valeur change, recalcul horaire (D8) | **Réalisé** : consommateur (itération 14) et producteur (itération 15, D8 : recalcul par site, outbox, tâche horaire `Agenda:NextAvailability:Enabled`) |
| `directory.site-changed` | Directory | Appointment (projection `sites` : validation du site d'une plage, itération 15, D4), Notification (nom du site des SMS, itération 16, D11), Billing (nom du site, itération 18, P12, file `billing.directory.site-changed`) | internal | `EstablishmentId`, `SiteId`, `Name`, `Active` ; publié à la **création** d'un site et par `publish-sites` (Directory n'a ni modification ni désactivation de site : `Active` vaut toujours `true`, publication prévue avec ces opérations) | **Réalisé (itération 15)** : producteur (ajout d'un site, `publish-sites`) et consommateur Appointment ; consommateur Notification (itération 16) ; la modification et la désactivation d'un site n'existent pas encore dans Directory (aucune commande), donc `Active` vaut toujours `true` ; publication à brancher avec ces opérations ; consommateur Billing : spécifié (itération 18) |
| `appointment.booked` | Appointment | Notification (SMS de confirmation, rappels planifiés à la réception selon les `reminders` de l'établissement en vigueur à la réservation, notification de l'application ; file `notification.appointment.booked`), Billing (itération 18), Payment (date d'application du paiement, réservations `online` seulement, file `payment.appointment.booked`, itération 17) ; publié à la réservation sur place et, en paiement en ligne, à la **confirmation** (itération 17, D3 ; format inchangé) ; Patient (lien `establishment_patients`, itération 18, D4, file `patient.appointment.booked`) ; Billing : file `billing.appointment.booked` | personal | `AppointmentId`, `Code`, `PatientId`, `BookedByPatientId`, `ProfessionalId`, `SiteId`, `ActId`, `Start`, `PaymentMode`, `AmountXof` ; `BookedByPatientId` facultatif (itération 18, P2) | Réalisé (itération 16) ; publication à la confirmation d'un paiement en ligne réalisée (itération 17) ; consommateurs Patient et Billing et champ facultatif : spécifiés (itération 18) |
| `appointment.payment-requested` | Appointment | Payment (projection `PayableAppointments`, D3) | personal | `AppointmentId`, `Code`, `PatientId`, `BookedByPatientId`, `AmountXof`, `ExpiresAt` | Réalisé (itération 17) |
| `appointment.payment-unapplied` | Appointment | Payment (remboursement intégral, D9) | internal | `AppointmentId`, `PaymentId`, `ReasonCode` (`slot_unavailable`, `appointment_cancelled`, `appointment_past`) | Réalisé (itération 17) |
| `appointment.expired` | Appointment | Notification (notification de l'application, sans SMS, D12) | personal | `AppointmentId`, `Code`, `PatientId`, `BookedByPatientId` | Réalisé (itération 17) |
| `appointment.admin-action-recorded` | Appointment | Compliance (`admin_audit_log`) | internal | `ActorId`, `ActorRoles`, `Action`, `SubjectKind`, `SubjectId`, `Reason`, `OccurredAt` | Réalisé (itération 17) |
| `appointment.slot-released` | Appointment | Notification (SMS d'offre au premier inscrit, puis au suivant à l'échéance de 30 minutes, notification de l'application ; file `notification.appointment.slot-released` ; aussi à l'expiration d'une retenue de paiement, itération 17) | personal | `SlotId`, `ProfessionalId`, `SiteId`, `ActId`, `Start`, `OfferId`, `WaitlistPatientId`, `RecipientPatientId`, `ExpiresAt` (un événement par offre, non plus une liste d'inscrits : l'offre est séquentielle, D12 ; **chaque libération** du créneau redonne droit à une offre, y compris au même inscrit, et remplace l'offre restée ouverte sur ce créneau : jamais deux offres ouvertes pour un créneau ; aucune offre pour un créneau qui n'est plus réservable) | Réalisé (itération 16) |
| `appointment.patient-arrived` | Appointment | Billing (facture sur place, D8, file `billing.appointment.patient-arrived`) | personal | `AppointmentId`, `PatientId`, `ArrivedAt` | Spécifié (itération 18) |
| `appointment.completed` (nouvelle forme ; celle de l'ancien modèle est retirée) | Appointment | aucun au MVP | personal | `AppointmentId`, `PatientId`, `CompletedAt` | Spécifié (itération 18) |
| `appointment.noshow` (nouvelle forme) | Appointment | Billing (facture ramenée aux sommes reçues, D9, file `billing.appointment.noshow`) | personal | `AppointmentId`, `PatientId`, `DeclaredAt` | Spécifié (itération 18) |
| `appointment.arrival-cancelled` | Appointment | Billing (facture sur place sans somme reçue annulée, file `billing.appointment.arrival-cancelled`) | personal | `AppointmentId`, `PatientId`, `CancelledAt` | Spécifié (itération 18) |
| `appointment.noshow-cancelled` | Appointment | Billing (tarif rétabli, file `billing.appointment.noshow-cancelled`) | personal | `AppointmentId`, `PatientId`, `CancelledAt` | Spécifié (itération 18) |
| `appointment.snapshot` | Appointment (`republish-appointments`) | Billing, Patient (files `billing.appointment.snapshot`, `patient.appointment.snapshot`) | personal | `AppointmentId`, `Code`, `PatientId`, `BookedByPatientId`, `ProfessionalId`, `SiteId`, `Start`, `Status`, `PaymentMode`, `AmountXof` | Spécifié (itération 18) |
| `appointment.cancelled.v2` (remplace `appointment.cancelled` de l'ancien modèle, retiré, D1) | Appointment | Notification (SMS d'annulation, sauf annulation par le patient d'un rendez-vous jamais confirmé : application seule, itération 17 ; rappels annulés, notification de l'application ; file `notification.appointment.cancelled.v2`), Billing (itération 18), Payment (remboursement selon `RefundEligible`, itération 17, D10) ; Billing : état de la facture (D9, file `billing.appointment.cancelled.v2`) | personal | `AppointmentId`, `Code`, `PatientId`, `BookedByPatientId`, `ProfessionalId`, `SiteId`, `Start`, `CancelledBy` (`patient`, `establishment`) ; **sans `Reason`** (texte libre, classe S, interdit par § 6.3) ; `RefundEligible` (champ additif, spécifié à l'itération 17 ; absent = vrai) ; `WasConfirmed` (champ additif, itération 17 ; absent = vrai) ; `BookedByPatientId` facultatif (itération 18, P2) | Réalisé (itération 16) ; `RefundEligible`, `WasConfirmed` et consommateur Payment réalisés (itération 17) ; consommateur Billing et champ facultatif : spécifiés (itération 18) |
| `appointment.rescheduled.v2` (remplace `appointment.rescheduled` de l'ancien modèle, retiré, D1) | Appointment | Notification (SMS de déplacement, rappels replanifiés, notification de l'application ; file `notification.appointment.rescheduled.v2`) ; Billing (site et heure du rendez-vous facturable, itération 18, file `billing.appointment.rescheduled.v2`) | personal | `AppointmentId`, `Code`, `PatientId`, `BookedByPatientId`, `ProfessionalId`, `SiteId` (du nouveau créneau), `OldStart`, `NewStart` ; `BookedByPatientId` facultatif (itération 18, P2) | Réalisé (itération 16) ; consommateur Billing et champ facultatif : spécifiés (itération 18) |
| `payment.succeeded` | Payment | Appointment (confirmation, ou reprise du créneau après expiration, D9), Billing (règlement et facture, itération 18) (files `billing.payment.succeeded`) | personal | `PaymentId`, `AppointmentId`, `PatientId`, `BookedByPatientId`, `AmountXof`, `Channel`, `ProviderReference`, `SucceededAt` | Réalisé (itération 17) pour Appointment ; Billing à l'itération 18 ; consommateur Billing : spécifié (itération 18) |
| `payment.failed` | Payment | Appointment, Notification (application seulement, D12) | personal | `PaymentId`, `AppointmentId`, `Code`, `PatientId`, `BookedByPatientId`, `ReasonCode` | Réalisé (itération 17) pour Appointment et Notification |
| `payment.refunded` | Payment | Notification (SMS et application, non désactivable, D12), Billing (itération 18) (écriture inverse, D9, file `billing.payment.refunded`) | personal | `PaymentId`, `RefundId`, `AppointmentId`, `Code`, `PatientId`, `BookedByPatientId`, `AmountXof`, `Cause` (`cancellation`, `unapplied_payment`, `manual`) | Publication et consommateur Notification réalisés (itération 17) ; Billing à l'itération 18 ; consommateur Billing : spécifié (itération 18) |
| `payment.snapshot` | Payment (`republish-payments`) | Billing (file `billing.payment.snapshot`) | personal | `PaymentId`, `AppointmentId`, `PatientId`, `BookedByPatientId`, `AmountXof`, `SucceededAt`, `Refunds` | Spécifié (itération 18) |
| `payment.admin-action-recorded` | Payment | Compliance (`admin_audit_log`) | internal | `ActorId`, `ActorRoles`, `Action`, `SubjectKind`, `SubjectId`, `Reason`, `OccurredAt` | Réalisé (itération 17) |
| `billing.invoice.settled` | Billing | Notification (notification de l'application seulement, aucun SMS, P6, file `notification.billing.invoice.settled`) | personal | `InvoiceId`, `PatientId`, `AmountXof`, `Means` (liste) | Spécifié (itération 18) |
| `compliance.consent-granted`, `compliance.consent-revoked` | Compliance | Appointment (consentement `data_processing`, files `appointment.compliance.consent-granted` et `-revoked`, itération 16) ; MedicalRecords et Telehealth en phase 2 | personal | `ConsentId`, `PatientId`, `Kind`, `Version`, `GrantedByPatientId` | Réalisé (itération 13) |
| `compliance.health-data-accessed` | MedicalRecords, Telehealth (phase 2) | Compliance (journal d'accès) | health | `PatientId`, `ActorId`, `EstablishmentId`, `Resource`, `Action`, `Reason` | Phase 2 |
| `notification.delivery-failed` | Notification | aucun (supervision : métrique) | internal | `NotificationId`, `Channel` (`sms`), `ReasonCode` (code fermé : `provider_error`, `invalid_recipient`, `timeout`, `unknown`) ; **aucun téléphone, motif ni texte libre** | Réalisé (itération 16) |
| `staff.professional-registered` | Staff | Staff (synchronisation Keycloak : `professional_id`, file `staff.identity-sync.professional-registered`), Notification (projection `professional_contacts`) | personal | `ProfessionalId`, `Email`, `FirstName`, `LastName` | Réalisé (itération 12) |
| `staff.professional-rejected` | Staff | Notification (e-mail avec le motif) | internal | `ProfessionalId`, `Reason`, `RejectedAt` | Réalisé (itération 12) |
| `staff.member-invited` | Staff | Notification seule (e-mail d'invitation) | personal | `MembershipId`, `EstablishmentId`, `Email`, `Roles`, `ExpiresAt`, `InvitationLink` | Réalisé (itération 12) |
| `staff.admin-action-recorded` | Staff | Compliance (`admin_audit_log`) | internal | `ActorId`, `ActorRoles`, `Action`, `SubjectKind`, `SubjectId`, `Reason`, `OccurredAt` | Réalisé (itération 12) |
| `directory.establishment-created` | Directory | Staff (appartenance du créateur, RG-016) | internal | `EstablishmentId`, `Kind`, `CreatedByKeycloakUserId` | Réalisé (itération 12) |
| `directory.establishment-rejected` | Directory | Notification (administrateurs de l'établissement) | internal | `EstablishmentId`, `Name`, `Reason`, `RejectedAt` | Réalisé (itération 12) |
| `directory.establishment-submitted` | Directory | Notification (alerte à l'équipe de vérification, `Notification:VerificationTeamEmail`, D8) | internal | `EstablishmentId`, `SubmittedAt` | Réalisé (itération 12)
| `directory.referential-changed` | Directory | Staff (projection locale des spécialités et professions, D15) | public | `Kind`, `Code`, `Active`, `Label`, `ParentCode`, `RequiresOrderRegistration` | Réalisé (itération 12) |
| `directory.admin-action-recorded` | Directory | Compliance (`admin_audit_log`) | internal | `ActorId`, `ActorRoles`, `Action`, `SubjectKind`, `SubjectId`, `Reason`, `OccurredAt` | Réalisé (itération 12) |
| `compliance.verification-document-added` | Compliance | Staff (RG-010), Directory (RG-012) | internal | `DocumentId`, `SubjectKind`, `SubjectId`, `Kind` | Réalisé (itération 12) |
| `staff.professional-profile-changed` | Staff | Directory (projection `search_entries`, nom affiché, genre, profession, spécialités, bio ; D4), Appointment (nom affiché de la projection transverse `professional_states`, itération 15, D4), Notification (nom du praticien des SMS, itération 16, D11) | public | `ProfessionalId`, `DisplayName`, `Gender`, `Profession`, `SpecialtyCodes`, `Bio` ; publié à l'inscription et à chaque modification du profil | Réalisé (itération 14) ; consommateurs Appointment (itération 15) et Notification (itération 16) réalisés |
| `directory.listing-changed` | Directory | Patient (projection `directory_listings`, favoris, D8), Appointment (projection `listings` : fiche publiée du praticien et de l'établissement, condition de `listAvailableSlots` et de la réservation, itération 16, D8), Billing (nom de l'établissement, itération 18, P12, file `billing.directory.listing-changed`) | public | `Kind`, `TargetId`, `DisplayName`, `Published` | Spécifié (itération 14) ; consommateur Appointment réalisé (itération 16) ; consommateur Billing : spécifié (itération 18) |
| `compliance.coverage-catalog-imported` | Compliance | Directory (`accepts_cmu` des établissements conventionnés, D9) | public | `VersionId`, `ReferenceDate`, `ImportedAt`, `ConventionedEstablishmentIds` | Spécifié (itération 14) |

### 6.3 Règles

- Aucun numéro de téléphone, adresse ni contenu médical dans un payload : le consommateur qui en a besoin (Notification) les obtient par sa propre projection ou par un appel de lecture. **Exception précisée à l'itération 12 (D8)** : l'**e-mail d'un professionnel** figure dans deux événements seulement, `staff.professional-registered` et `staff.member-invited` (classés `personal`), consommés par Notification seule, seul émetteur d'e-mails ; tout autre événement le désigne par `ProfessionalId`. Aucun téléphone, aucune donnée de santé, aucun justificatif (contenu ou nom de fichier) dans ces événements. **Exception précisée à l'itération 13 (D8)** : le **téléphone d'un patient** figure dans deux événements seulement, `patient.registered` (`Phone`) et `patient.phone-changed` (`OldPhone`, `NewPhone`), classés `personal`, **consommés par Notification seule** (projection `patient_contacts`, seul émetteur de SMS) et par Patient pour la synchronisation Keycloak de son propre compte ; tout autre événement désigne le patient par `PatientId`. Aucune adresse, aucune couverture ni donnée de santé dans ces événements ; `patient.account-deleted` ne porte que des identifiants (le compte et les proches anonymisés avec lui). **Exceptions précisées à l'itération 18 (D5, P5)** : le téléphone figure aussi dans `patient.registered-by-establishment` (Notification seule) ; le **nom affiché** d'un patient (`DisplayName`) figure dans `patient.registered`, `patient.profile-updated`, `patient.dependent-added`, `patient.dependent-updated` et `patient.registered-by-establishment`, et dans aucun autre événement. Aucun nom n'est journalisé.
- Les rappels de rendez-vous sont planifiés par Notification à la réception de `appointment.booked`, annulés à la réception de `appointment.cancelled.v2` et replanifiés à la réception de `appointment.rescheduled.v2` (itération 16, D11). Les événements de rendez-vous ne portent ni motif, ni spécialité, ni nom de patient, ni téléphone ; le destinataire d'un SMS est `BookedByPatientId` (RG-039), résolu dans `patient_contacts`.
- Paiement en ligne (itération 17) : la confirmation suit `appointment.booked` (publié à la confirmation) ; l'échec, l'expiration et l'annulation par le patient d'un rendez-vous jamais confirmé (`WasConfirmed` faux et `CancelledBy = patient`) sont notifiés dans l'application seulement (toute autre annulation : SMS et application) ; le remboursement abouti, ou le paiement tardif remboursé, par SMS et dans l'application, non désactivable, sans acte ni motif (D12). Aucun événement de paiement ne porte de numéro payeur, de donnée de carte ni de motif saisi (D11, D13).
- Chaque événement de cette table obtient une fiche (§ 4) et un test de contrat dans l'itération qui le publie.
