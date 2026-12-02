# Plan de travail – Fiabilisation et évolution de la solution Healthy

> Document de suivi issu de l'analyse de la solution du 19/11/2026.
> Mettre à jour les cases à cocher et la colonne **Statut** au fil de l'avancement.
> **Planning détaillé par itérations** (tâches, fichiers, commandes, points d'arrêt) : [planning/README.md](../planning/README.md). Méthode : skill *projet-de-a-a-z*.
> **Suite des 9 chantiers** : évolution vers une plateforme de santé multi-établissements, décrite par le [cahier des besoins](besoins/cahier-besoins-plateforme-sante-ci.md) et l'[analyse d'écarts et hypothèses de cadrage](besoins/analyse-ecarts-et-hypotheses.md) ; le cadrage ouvrira de nouveaux chantiers et les itérations à partir de 09.

**Légende des statuts :** ⬜ À faire · 🟨 En cours · ✅ Terminé · ⛔ Bloqué

---

## Sommaire

1. [Contexte et état des lieux](#1-contexte-et-état-des-lieux)
2. [Tableau de bord](#2-tableau-de-bord)
3. [Chantier 1 – Fiabilisation de la messagerie](#chantier-1--fiabilisation-de-la-messagerie)
4. [Chantier 2 – Idempotence des handlers d'intégration](#chantier-2--idempotence-des-handlers-dintégration)
5. [Chantier 3 – Autorisation lorsque l'authentification est désactivée](#chantier-3--autorisation-lorsque-lauthentification-est-désactivée)
6. [Chantier 4 – Remplacement de MediatR par le pattern Decorator](#chantier-4--remplacement-de-mediatr-par-le-pattern-decorator)
7. [Chantier 5 – Tests d'intégration et d'architecture](#chantier-5--tests-dintégration-et-darchitecture)
8. [Chantier 6 – Industrialisation (chaîne CI/CD, packages, conteneurs)](#chantier-6--industrialisation-chaîne-cicd-packages-conteneurs)
9. [Chantier 7 – Dette technique mineure](#chantier-7--dette-technique-mineure)
10. [Chantier 8 – Documentation et commentaires XML en français](#chantier-8--documentation-et-commentaires-xml-en-français)
11. [Chantier 9 – Migration Angular 19 → 22](#chantier-9--migration-angular-19--22)
12. [Bilan final (01/12/2026)](#bilan-final-01122026)
13. [Journal des décisions](#journal-des-décisions)

---

## 1. Contexte et état des lieux

### Architecture

| Élément | Contenu |
| --- | --- |
| Backend | .NET 10, 7 microservices (Patient, Appointment, MedicalRecords, Billing, Staff, Inventory, Notification), chacun découpé en Domain / Application / Infrastructure / Api |
| Point d'entrée | Passerelle YARP : rate limiting, circuit breaker Polly par cluster, health check et Swagger agrégés |
| Code partagé | `Healthy.Shared` : Result/Error, MediatR (behaviors Logging / Validation / Retry), outbox, consommateur RabbitMQ (DLQ, idempotence), OpenTelemetry, correlation ID, Keycloak/RBAC |
| Données | Une base PostgreSQL par service (instance unique), RabbitMQ pour les événements d'intégration, Redis optionnel |
| Front | Angular 19 + PrimeNG + Keycloak + Transloco ; seules les fonctionnalités Patients et Staff sont implémentées |
| Outil | Anonymisation de dumps PostgreSQL en Python (`Healthy.Tools/Anomysation`) |

### Points forts

- Découpage DDD / Clean Architecture et CQRS appliqués de façon homogène.
- Outbox transactionnelle, DLQ et propagation du contexte de trace jusque dans l'outbox.
- Factorisation du code transverse (`ApiDefaultsExtensions`), `Program.cs` de 15 lignes.
- Documentation abondante (README, runbooks, risques, checklist de production).

### État des tests (au 19/11/2026)

**812 tests, tous au vert**, répartis ainsi :

| Solution | Domain | Application | Infrastructure | Api | Total |
| --- | ---: | ---: | ---: | ---: | ---: |
| Appointment | 68 | 83 | 32 | 24 | 207 |
| Shared | 50 | 16 | 52 | 11 (Web) | 129 |
| Patient | 8 | 50 | 33 | 22 | 113 |
| Staff | 17 | 35 | 22 | 17 | 91 |
| Inventory | 7 | 34 | 25 | 21 | 87 |
| Billing | 8 | 45 | 13 | 17 | 83 |
| MedicalRecords | 4 | 30 | 17 | 17 | 68 |
| Notification | 2 | 18 | 1 | 2 | 23 |
| Gateway | – | – | – | 11 | 11 |

**Nature des tests :**

- **Tests unitaires uniquement.** Les tests « Api » instancient les contrôleurs avec un `Mock<IMediator>` ; aucun test ne démarre réellement une API.
- **Pas de vrais tests d'intégration.**
  - `Microsoft.AspNetCore.Mvc.Testing` est référencé dans 4 projets (Appointment, Inventory, MedicalRecords, Patient), mais `WebApplicationFactory` n'est jamais utilisé.
  - Les tests Infrastructure utilisent `EF Core InMemory` (18 fichiers), qui ne reproduit ni les transactions, ni les contraintes d'unicité, ni le SQL PostgreSQL. Le comportement « clé dupliquée » de `ProcessedMessageStoreEfCore`, par exemple, n'est donc jamais réellement testé.
  - Aucun usage de Testcontainers (PostgreSQL / RabbitMQ).
- **Pas de tests d'architecture** (ni NetArchTest, ni ArchUnitNET).
- **E2E (`Healthy.E2E`)** : ils nécessitent la stack lancée manuellement. Leurs assertions sont très permissives (`OK` ou `401` ou `503` acceptés, retours anticipés), et les scénarios événementiels sont marqués `Skip`.
- **Front** : un seul fichier `.spec.ts` (composant racine).

---

## 2. Tableau de bord

| # | Chantier | Gravité | Dépend de | Itérations | Statut |
| --- | --- | --- | --- | --- | --- |
| 1 | Fiabilisation de la messagerie | 🔴 Critique | – | 01 | ✅ (itération 01 close) |
| 2 | Idempotence des handlers d'intégration | 🔴 Critique | 1 | 02 | ✅ (itération 02 close ; PR #5 fusionnée, tests exécutés en CI sur les PR suivantes) |
| 3 | Autorisation quand l'auth est désactivée | 🟠 Important | – | 03 | ✅ (itération 03 close le 01/12/2026 : CT-03-006 joué OK) |
| 4 | Remplacement de MediatR (Decorator) | 🟠 Important | 1, 2, 3 | 05 | ✅ (itération 05, close le 25/11/2026) |
| 5 | Tests d'intégration et d'architecture | 🟠 Important | (5.A avant 4 recommandé) | 00, 01, 02, 03, 04, 06, 07 | ✅ (5.A, 5.B, 5.C.1 à 5.C.3 exécutés en CI ; 5.C.4 au backlog) |
| 6 | Industrialisation (chaîne CI/CD, packages, conteneurs) | 🟠 Important | – | 01 (CI minimale), 06 | 🟡 réalisé (itération 06) ; **non clos** : validations de publication D16 (images GHCR, attestation, pré-version) à faire |
| 7 | Dette technique mineure | 🟢 Faible | – | 02, 06 | ✅ (7.1 à 7.7 corrigés, tests verts en CI) |
| 8 | Documentation et commentaires XML en français | 🟡 Moyen | 1 à 7, 9 | 08 | ✅ (itération 08, close le 01/12/2026) |
| 9 | Migration Angular 19 → 22 | 🟡 Moyen | – (indépendant du backend) | 07 | ✅ (itération 07, close le 30/11/2026, recette OK) |

**Bilan au 01/12/2026** : 8 chantiers sur 9 clos ; le chantier 6 attend les validations de publication sur GitHub (voir [Bilan final](#bilan-final-01122026)).

**Ordre recommandé :**

0. **CI minimale (6.1, socle)** en tête de l'itération 01 : aucune CI n'existe, et les corrections de fond doivent être protégées dès le départ.
1. **Chantiers 1 → 2 → 3** : corrections de fond.
2. **Chantier 5.A** : tests d'architecture, posés avant la migration pour la sécuriser.
3. **Chantier 4** : migration MediatR.
4. **Chantier 5.B** : tests d'intégration.
5. **Chantiers 6 et 7.**
6. **Chantier 9** (front) : peut être mené en parallèle des chantiers backend par une autre personne.
7. **Chantier 8** en dernier, pour que la documentation décrive l'état final et ne soit pas traduite deux fois.

---

## Chantier 1 – Fiabilisation de la messagerie

**Objectif :** garantir réellement « au moins une fois, sans doublon d'effet », comme l'annonce le README.

| ID | Problème | Fichier | Correctif | Statut |
| --- | --- | --- | --- | --- |
| 1.1 | `MessageId = Guid.NewGuid()` à chaque publication : une republication par l'outbox produit un nouvel identifiant et contourne la déduplication du consommateur | `Healthy.Shared/src/Healthy.Shared.Infrastructure/Messaging/RabbitMQMessagePublisher.cs` (`PublishJsonAsync`, `PublishAsync`) | Ajouter un paramètre `messageId` à `IMessagePublisher.PublishJsonAsync` ; l'`OutboxProcessorHostedService` passe l'`Id` de la ligne d'outbox | ✅ corrigé ; fusionné dans `develop` (`61bac0d`, PR #3), CI verte (20/11/2026) |
| 1.2 | Pas de *publisher confirms* : `BasicPublishAsync` rend la main sans accusé du broker, l'outbox marque « traité » un message éventuellement perdu | `RabbitMQMessagePublisher.cs` | Créer le canal avec `CreateChannelOptions(publisherConfirmationsEnabled: true, publisherConfirmationTrackingEnabled: true)` ; un nack fait échouer la publication. `mandatory: false` conservé : 8 événements n'ont pas de consommateur (itération 01, D3) | ✅ corrigé ; fusionné dans `develop` (`61bac0d`, PR #3), CI verte (20/11/2026) ; CT-01-009 joué avec ligne d'outbox insérée en SQL (réserve acceptée le 19/11/2026) |
| 1.3 | Un message dépassant `MaxRetryCount` part en DLQ sans libération du claim ; une republication depuis la DLQ (procédure du runbook) est acquittée et jetée silencieusement pendant 24 h | `Messaging/RabbitMQIntegrationEventConsumerHost.cs` (≈ l. 160-178) | Appeler `RemoveClaim(messageId)` avant le `BasicNackAsync(requeue: false)`, ou vérifier le compteur avant le `TryClaim` | ✅ corrigé ; fusionné dans `develop` (`61bac0d`, PR #3), CI verte (20/11/2026) ; CT manuel de rejeu partiel (réserve acceptée le 19/11/2026) |
| 1.4 | Retry consommateur sans délai (`requeue: true` immédiat) : 3 tentatives en quelques ms, une coupure BDD de 2 s envoie en DLQ | `RabbitMQIntegrationEventConsumerHost.cs` | Retry différé : une file d'attente par palier (5 s, 30 s, 2 min), TTL fixé sur la file + dead-letter vers la file d'origine (itération 01, D4 ; une file unique à TTL par message bloquerait les délais courts derrière les longs) | ✅ corrigé ; fusionné dans `develop` (`61bac0d`, PR #3), CI verte (20/11/2026) |
| 1.5 | Compteur de tentatives en mémoire, propre à chaque instance (perdu au redémarrage) | `Messaging/MessageRetryStoreInMemory.cs` | Compteur porté par le message : en-tête `x-retry-count` posé par le consommateur à chaque republication (itération 01, D4) ; `x-death` / `x-delivery-count` écartés (republication explicite, pas de passage aux quorum queues) | ✅ corrigé ; fusionné dans `develop` (`61bac0d`, PR #3), CI verte (20/11/2026) |
| 1.6 | Outbox non sûre en multi-instance : aucun verrouillage, deux instances publient les mêmes lignes | `Outbox/EfCoreOutboxStore.cs` | `SELECT … FOR UPDATE SKIP LOCKED` (SQL brut PostgreSQL) ou colonne de bail (`LockedUntilUtc`, `LockedBy`) | ✅ corrigé ; fusionné dans `develop` (`61bac0d`, PR #3), CI verte (20/11/2026) |
| 1.7 | Span `rabbitmq.publish` clôturée avant l'envoi effectif ; aucun en-tête de trace injecté si aucun listener n'écoute | `RabbitMQMessagePublisher.cs` | Englober `BasicPublishAsync` dans le `using` de l'activité ; injecter `Activity.Current` en repli | 🟡 livré ; fusionné dans `develop` (`61bac0d`, PR #3), CI verte (20/11/2026) ; maillon HTTP non observé : CT-01-006 non exécuté, réserve acceptée le 19/11/2026 |
| 1.8 | **Format JSON incompatible (camelCase / PascalCase)** : les 16 gestionnaires producteurs sérialisent avec `JsonNamingPolicy.CamelCase` ; le consumer host désérialise sans options (sensible à la casse). Les champs propres aux événements consommés arrivent vides (`Guid.Empty`, chaînes vides) chez Billing, MedicalRecords et Notification : par exemple une facture brouillon liée à `AppointmentId = Guid.Empty`. Altération silencieuse des données inter-services. Découvert par la revue 1 de l'itération 00 (REV-00-001) ; masqué par le test de fumée, qui publie en PascalCase | `Messaging/RabbitMQIntegrationEventConsumerHost.cs` (≈ l. 201, `JsonSerializer.Deserialize(body, sub.EventType)`) ; `Healthy.*/src/*Application/DomainEvents/Handlers/*.cs` (`JsonNamingPolicy.CamelCase`) | Options partagées `IntegrationEventJson.Options` (une seule politique de nommage), utilisées par les producteurs **et** par le consumer host. Commencer par un test rouge de consommation d'un payload au format producteur (`IntegrationEventPayload.Serialize`, test `Given_ProducerFormatPayload_…` ignoré en attendant) | ✅ corrigé ; fusionné dans `develop` (`61bac0d`, PR #3), CI verte (20/11/2026) |
| 1.9 | **Exchange codé en dur côté producteurs** : les 16 gestionnaires écrivent `"healthy.exchange"` dans la ligne d'outbox ; `RabbitMQ:ExchangeName` ne change que l'exchange déclaré par le publisher et celui auquel le consommateur lie ses files, donc le surcharger casse le routage. L'isolation D7 des tests ne couvre pas les flux traversant un vrai gestionnaire producteur. Découvert par la revue 1 de l'itération 00 (REV-00-003) | `Healthy.*/src/*Application/DomainEvents/Handlers/*.cs` ; `Outbox/OutboxProcessorHostedService.cs` | Les producteurs lisent le nom d'exchange configuré (`RabbitMQ:ExchangeName`, défaut `healthy.exchange`) au lieu du littéral : `IOutboxWriter.EnqueueAsync` perd son paramètre `exchange`, `EfCoreOutboxWriter` lit `RabbitMQ:ExchangeName` (défaut `healthy.exchange`) (itération 01, D8, Task 6) | ✅ corrigé ; fusionné dans `develop` (`61bac0d`, PR #3), CI verte (20/11/2026) |

**Critères d'acceptation :**

Critères vérifiés par les tests d'intégration Testcontainers de l'itération 01 (CI verte sur la PR #3) ; le rejeu DLQ a de nouveau été joué à partir du runbook traduit (itération 08, Task 4).

- [x] Un même événement republié par l'outbox porte le même `MessageId`.
- [x] Un broker arrêté pendant la publication laisse la ligne d'outbox non traitée.
- [x] Un message rejoué depuis la DLQ est bien retraité.
- [x] Une indisponibilité transitoire de la BDD du consommateur (< 30 s) n'envoie aucun message en DLQ.
- [x] Deux instances d'un même service ne publient pas deux fois une ligne d'outbox.
- [x] Un événement publié au format producteur (camelCase) est consommé avec tous ses champs renseignés (défaut 1.8).
- [x] Le nom d'exchange écrit par les producteurs est celui qui est configuré (défaut 1.9, itération 01).
- [x] Tests d'intégration Testcontainers couvrant chaque point (voir chantier 5.B).

---

## Chantier 2 – Idempotence des handlers d'intégration

| ID | Problème | Fichier | Correctif | Statut |
| --- | --- | --- | --- | --- |
| 2.1 | `PatientCreated` → MedicalRecords crée un dossier « Registration » à chaque réception, sans vérifier l'existant | `Healthy.MedicalRecords/src/Healthy.MedicalRecords.Application/IntegrationEvents/PatientCreatedIntegrationEventHandler.cs` | Vérifier l'existence d'un dossier « Registration » pour le patient ; index unique `(PatientId, RecordType)` filtré | ✅ corrigé (index unique + pré-contrôle) ; CT-02-003 vert en local (20/11/2026) ; itération 02 close, CI verte (PR #5 et suivantes) |
| 2.2 | MedicalRecords et Notification utilisent le store d'idempotence **en mémoire** | `DependencyInjection.cs` (Infrastructure) des deux services | Ajouter la table `ProcessedIntegrationMessages` + migration et `.WithProcessedMessageStore<ProcessedMessageStoreEfCore>()` | ✅ corrigé (store durable partout) ; CT-02-006 vert en local (20/11/2026) ; itération 02 close, CI verte (PR #5 et suivantes) |
| 2.3 | `AppointmentCompleted` → Billing ne cherche qu'une facture **en brouillon** : si elle a déjà été émise, un événement rejoué crée un second brouillon | `Healthy.Billing/src/Healthy.Billing.Application/IntegrationEvents/AppointmentCompletedIntegrationEventHandler.cs` | Rechercher toute facture liée à l'`AppointmentId`, quel que soit son statut ; index unique sur `AppointmentId` | ✅ corrigé (index tous statuts, D6) ; CT-02-001 et 002 verts en local (20/11/2026) ; itération 02 close, CI verte (PR #5 et suivantes) |
| 2.4 | En cas d'échec métier (`result.IsFailure`), le handler se contente de logguer : le message est acquitté, l'effet est perdu | Handlers Billing et MedicalRecords | Distinguer échec définitif (log + DLQ explicite) et échec transitoire (exception → retry) | ✅ corrigé (DLQ directe, D5) ; CT-02-005 vert en local (20/11/2026) ; itération 02 close, CI verte (PR #5 et suivantes) |
| 2.5 | Vérifier l'idempotence des 8 handlers de Notification | `Healthy.Notification/src/Healthy.Notification.Application/` | Clé d'unicité `(SourceEventId, TargetId, Type)` | ✅ corrigé (`SourceEventId` + index unique) ; CT-02-004 vert en local (20/11/2026) ; itération 02 close, CI verte (PR #5 et suivantes) |

**Critères d'acceptation :**

- [x] Livrer deux fois le même événement (même `MessageId` ou non) ne produit qu'un seul effet métier (CT-02-001 à 004).
- [x] Un échec métier n'est jamais acquitté silencieusement (CT-02-005).

---

## Chantier 3 – Autorisation lorsque l'authentification est désactivée

| ID | Problème | Fichier | Correctif | Statut |
| --- | --- | --- | --- | --- |
| 3.1 | Quand `Authentication:Authority` est vide (valeur par défaut), aucune policy n'est enregistrée alors que les contrôleurs portent `[Authorize(Policy = …)]`. ASP.NET Core lève `InvalidOperationException` (« policy not found ») → **500 probable sur tous les endpoints métier**. *À confirmer par un test.* | `Healthy.Shared/src/Healthy.Shared.Infrastructure/Authentication/AuthenticationServiceExtensions.cs` | Toujours enregistrer les policies ; en mode « auth désactivée », utiliser un schéma de développement qui authentifie avec tous les rôles, **uniquement si `IsDevelopment()`** | ✅ itération 03 (D1, D2 : policies réelles dans tous les modes, identité de développement à rôles configurables) ; CT-03-001 et CT-03-007 verts, recette CT-03-006 OK (01/12/2026) |
| 3.2 | `[Authorize]` sans schéma par défaut sur `NotificationsController` | `Healthy.Notification/src/Healthy.Notification.Api/Controllers/NotificationsController.cs` | Couvert par 3.1 ; ajouter une policy dédiée cohérente avec les autres services | ✅ itération 03 (D6 : `RequireStaffMember`, matrice couverte par `NotificationsAuthorizationTests`) |
| 3.3 | Garde-fou production | `AuthenticationServiceExtensions.cs` | Refuser le démarrage hors `Development` si `Authority` est vide | ✅ itération 03 (garde de REV-02-003 ; CT-03-005 vert via la fabrique d'API) |

**Critères d'acceptation :**

- [x] Test d'intégration (`WebApplicationFactory`) : GET `/api/invoices` sans auth en Development → 200 (CT-03-001, `AuthorizationModeTests`).
- [x] Test d'intégration avec auth : sans jeton → 401 ; jeton sans rôle adéquat → 403 (CT-03-002 à 004 et CT-03-007, `*AuthorizationTests` des 7 services). La validation d'un jeton Keycloak réel, que ces tests ne prouvent pas (ils injectent une identité de test), est prouvée par CT-03-006.
- [x] Démarrage en `Production` sans `Authority` → échec explicite (CT-03-005, `Given_ProductionWithoutAuthority_When_Starting_Then_Throws`).
- [x] Recette manuelle avec Keycloak réel (CT-03-006 : `receptionist` → Patients accepté, MedicalRecords refusé) : **OK le 01/12/2026**, joué pendant la recette de l'itération 08.

---

## Chantier 4 – Remplacement de MediatR par le pattern Decorator

**Motivations :**

- MediatR est sous licence commerciale depuis la v13, et la solution utilise la **14.1.0**.
- MediatR cache le lien entre un contrôleur et son handler ; avec des décorateurs, ce lien est direct, visible et vérifié à la compilation.
- Pipeline explicite et testable.

### Périmètre mesuré

| Élément | Volume |
| --- | ---: |
| Fichiers de handlers commande / requête | 43 |
| Handlers d'événements de domaine (`INotificationHandler`) | 16 |
| Fichiers utilisant `IMediator` / `ISender` (contrôleurs, handlers d'intégration) | 28 |
| Pipeline behaviors à convertir (Logging, Validation, ApplicationRetry) | 3 |
| `DependencyInjection.cs` Application à réécrire | 7 |
| Fichiers de tests dépendant de MediatR | 21 |

### Conception cible

1. **Abstractions sans MediatR** dans `Healthy.Shared.Application/Common` :
   - `ICommand<TResult>`, `ICommand` (renvoie `Result`), `IQuery<TResult>` : simples interfaces marqueurs ;
   - `ICommandHandler<TCommand, TResult>`, `IQueryHandler<TQuery, TResult>` : `Task<TResult> HandleAsync(TCommand command, CancellationToken ct)` ;
   - `IDomainEventHandler<TEvent> where TEvent : IDomainEvent`.
2. **Décorateurs** dans `Healthy.Shared.Application/Decorators`, chaque décorateur implémentant la même interface que le handler qu'il enveloppe :

   | Décorateur | Commandes | Requêtes | Remplace |
   | --- | :---: | :---: | --- |
   | `LoggingCommandHandlerDecorator` / `LoggingQueryHandlerDecorator` | ✅ | ✅ | `LoggingBehavior` |
   | `ValidationCommandHandlerDecorator` / `ValidationQueryHandlerDecorator` | ✅ | ✅ | `ValidationBehavior` |
   | `RetryCommandHandlerDecorator` | ✅ | ❌ | `ApplicationRetryBehavior` |

   Ordre d'exécution à conserver à l'identique de l'ordre actuel des behaviors (à relever dans les `DependencyInjection.cs` avant migration).
3. **Enregistrement** : Scrutor (licence MIT) `Scan(...).AddClasses(c => c.AssignableTo(typeof(ICommandHandler<,>)))` puis `Decorate(typeof(ICommandHandler<,>), typeof(...Decorator<,>))`. Une extension maison est possible si l'on veut éviter toute dépendance. Le dernier décorateur enregistré est le plus externe.
4. **Contrôleurs** : injection du handler dans l'action via `[FromServices] ICommandHandler<CreateInvoiceCommand, Result<InvoiceResponse>> handler`. Pas de médiateur central.
5. **Événements de domaine** : `DomainEventDispatcher` résout `IEnumerable<IDomainEventHandler<T>>` et les invoque ; suppression de `DomainEventNotification<T>`.
6. **Handlers d'intégration** (Billing, MedicalRecords) : injection directe du `ICommandHandler` au lieu de `IMediator`.
7. **Suppression** des références au package `MediatR` dans tous les `.csproj`.

### Étapes

| ID | Étape | Statut |
| --- | --- | --- |
| 4.1 | Relever l'ordre actuel des behaviors et figer le comportement par des tests de caractérisation (log, validation → `Error.Validation`, retry sur transitoire) | ✅ (itération 05) |
| 4.2 | `Healthy.Shared` : nouvelles abstractions, décorateurs, extensions d'enregistrement, dispatcher d'événements de domaine + tests | ✅ (itération 05) |
| 4.3 | Service pilote **Billing** (handlers, contrôleur, handlers d'intégration, DI, tests) | ✅ (itération 05) |
| 4.4 | Patient | ✅ (itération 05) |
| 4.5 | Staff | ✅ (itération 05) |
| 4.6 | Inventory | ✅ (itération 05) |
| 4.7 | MedicalRecords | ✅ (itération 05) |
| 4.8 | Appointment (le plus volumineux) | ✅ (itération 05) |
| 4.9 | Notification | ✅ (itération 05) |
| 4.10 | Suppression de MediatR de `Healthy.Shared` et de tous les `.csproj` ; règle d'architecture interdisant toute référence à `MediatR` (voir 5.A) | ✅ (itération 05) |

**Critères d'acceptation :**

- [x] Aucune référence à `MediatR` dans la solution (`git grep MediatR` vide hors historique) : code (`*.cs`, `*.csproj`) et `README.md`, à l'exception des règles d'architecture qui nomment `MediatR` comme espace de noms interdit et de leurs preuves ; les documents de pilotage et de trace (`docs/`, `planning/`) gardent l'historique (précision de l'itération 05).
- [x] Tous les tests existants au vert (812 au départ, adaptés) : 1230 tests unitaires et 249 d'intégration verts à la clôture de l'itération 05 ; `Healthy.E2E`, non vert pour des causes antérieures, reporté à l'itération 06.
- [x] Tests `DependencyInjectionTests` vérifiant l'ordre de décoration.
- [x] Comportements de log, validation et retry identiques (tests de caractérisation de 4.1).

---

## Chantier 5 – Tests d'intégration et d'architecture

### 5.A – Tests d'architecture (à poser avant le chantier 4)

**Outil proposé :** NetArchTest.Rules (MIT) ou ArchUnitNET (Apache 2.0). Un projet `Healthy.<Service>.ArchitectureTests` par service, ou un projet commun paramétré.

| ID | Règle | Statut |
| --- | --- | --- |
| 5.A.1 | `Domain` ne dépend ni d'`Application`, ni d'`Infrastructure`, ni d'`Api`, ni d'EF Core | ✅ tests verts (itération 04), CI verte sur la PR #7 |
| 5.A.2 | `Application` ne dépend ni d'`Infrastructure` ni d'`Api` | ✅ tests verts (itération 04), CI verte sur la PR #7 |
| 5.A.3 | Aucun service ne référence le code d'un autre service (seulement `Healthy.Shared.*`) | ✅ tests verts (itération 04), CI verte sur la PR #7 |
| 5.A.4 | Les handlers d'événements de domaine n'injectent pas `IMessagePublisher` (outbox obligatoire) | ✅ tests verts (itération 04), CI verte sur la PR #7 |
| 5.A.5 | Chaque commande / requête a un validateur | ✅ tests verts (itération 04), CI verte sur la PR #7 |
| 5.A.6 | Conventions de nommage (`*CommandHandler`, `*QueryHandler`, `*Validator`) ; handlers `sealed` | ✅ tests verts (itération 04), CI verte sur la PR #7 |
| 5.A.7 | Après le chantier 4 : aucune référence à `MediatR` | ✅ règle active dans Shared et les 7 services (itération 05) |

### 5.B – Tests d'intégration

**Outils :** `WebApplicationFactory` (déjà référencé via `Microsoft.AspNetCore.Mvc.Testing`), Testcontainers (`Testcontainers.PostgreSql`, `Testcontainers.RabbitMq`).

| ID | Test | Statut |
| --- | --- | --- |
| 5.B.1 | Fixture partagée : conteneurs PostgreSQL + RabbitMQ, application des migrations EF | ✅ tests verts en local (fixtures et helper `MigrateAsync<TContext>()` ; itération 03 : migrations EF des 7 services appliquées par `ApiFactoryBase`) ; CI verte (job `integration`, PR #6 et suivantes) |
| 5.B.2 | API par service : CRUD bout en bout via `WebApplicationFactory` sur vrai PostgreSQL (remplace l'usage d'EF InMemory pour les repositories) | ✅ tests verts (itération 03) ; CI verte (job `integration`, PR #6 et suivantes) |
| 5.B.3 | Autorisation : 200 / 401 / 403 selon configuration (chantier 3) | ✅ tests verts (itération 03) ; CI verte (job `integration`) ; jeton Keycloak réel validé par CT-03-006 (01/12/2026) |
| 5.B.4 | Outbox : écriture dans la même transaction que les données ; rollback → pas de ligne d'outbox | ✅ caractérisation verte ; CI verte sur la PR #3, fusionné (`61bac0d`) |
| 5.B.5 | Publication : `MessageId` stable, confirmation broker, verrouillage multi-instance (chantier 1) | ✅ tests verts ; CI verte sur la PR #3, fusionné (`61bac0d`) |
| 5.B.6 | Consommation : idempotence (double livraison), DLQ après N échecs, rejeu depuis DLQ (chantiers 1 et 2) | ✅ retry différé et DLQ rejouable (itération 01, CI verte, `61bac0d`) ; idempotence (itération 02, CT-02-001 à 006, CI verte) |
| 5.B.7 | `ProcessedMessageStoreEfCore` : détection réelle de la clé dupliquée PostgreSQL (23505) | ✅ tests verts en local (Shared, 20/11/2026) ; itération 02 close, CI verte (PR #5 et suivantes) |
| 5.B.8 | Flux inter-services : `appointment.completed` → facture brouillon Billing ; `patient.created` → dossier MedicalRecords | ✅ tests verts en local (CT-02-001 et 003, 20/11/2026) ; itération 02 close, CI verte (PR #5 et suivantes) |

**Défauts de production révélés et corrigés par les tests d'API de l'itération 03 (5.B.2, décisions D9 et D9 étendue ; détail dans la note de l'itération)** : `SaveChangesAsync` manquant dans 5 gestionnaires de commande (`DeleteInvoice`, `AdjustItemQuantity`, `UpdateLastActivityDate`, `UpdateAppointmentNotes`, `DeleteMedicalRecord`) ; 3 migrations Staff sans attributs `[DbContext]` et `[Migration]` (non découvertes par `Migrate()`) ; filtre `a.Status.Value` non traduisible dans `AppointmentRepository.HasOverlappingAppointmentAsync` (création et report de rendez-vous en erreur) ; bornes d'année du même dépôt en `DateTimeKind.Unspecified`, désormais en UTC (défaut hors liste, signalé comme écart). Ces corrections ne créent aucun nouveau chantier.

### 5.C – Renforcement des E2E et du front

| ID | Action | Statut |
| --- | --- | --- |
| 5.C.1 | Assertions E2E déterministes (un statut attendu par configuration, plus de `ShouldBeOneOf` large ni de retour anticipé) ; inclut les causes de l'anomalie AN-02 (jeton non envoyé, routes de liste inexistantes, faux vert `CrossService_…`) et le realm Keycloak de développement (AN-08 : utilisateur de test, mapper d'audience `healthy-api`) | ✅ réalisé (itération 06) : E2E à un statut attendu par scénario, deux modes d'authentification ; job `e2e` vert en CI (PR de l'itération 08, 01/12/2026, pile complète avec PostgreSQL 19) |
| 5.C.2 | Activer les scénarios `Skip` (événementiels, timeout) grâce aux fixtures 5.B | ✅ réalisé (itération 06) : scénarios `Skip` activés ; job `e2e` vert en CI (01/12/2026) |
| 5.C.3 | Tests unitaires Angular pour les services API, guards et intercepteurs | ✅ réalisé (itération 07) : 244 tests Vitest verts (236 à la revue 1, 244 après les correctifs de recette), seuils bloquants 86 / 73 ; recette prononcée OK par l'utilisateur le 30/11/2026 ; 271 tests à la clôture de l'itération 08 |
| 5.C.4 | Test de connexion PKCE en navigateur (AN-07-08 : origines web du client Keycloak `healthy-api`), par un outil de test navigateur du type Playwright, à introduire dans un chantier dédié | ⬜ backlog |

---

## Chantier 6 – Industrialisation (chaîne CI/CD, packages, conteneurs)

Constat du 19/11/2026 : **aucune CI** dans le dépôt (pas de `.github/`, de `global.json` ni de Dockerfile, sur aucune branche). La chaîne est posée en deux temps : un socle à l'itération 01, l'industrialisation complète jusqu'au registre d'images à l'itération 06. Le déploiement vers un environnement est hors périmètre tant qu'aucune cible n'est définie.

| ID | Action | Statut |
| --- | --- | --- |
| 6.1 | Pipeline CI GitHub Actions : **socle (itération 01)** = build et tests unitaires des 9 solutions, tests d'intégration Testcontainers, build et tests Angular, `global.json`, permissions minimales, actions épinglées par SHA ; **complément (itération 06)** = E2E, couverture | 🟡 socle livré et exécuté (`global.json`, `ci.yml` : `backend`, `integration`, `frontend` verts sur la PR #3, `61bac0d`) ; checks obligatoires sur `develop` à régler par l'utilisateur ; complément réalisé en itération 06 (jobs `quality`, `audit`, `e2e`, couverture par solution), tous exécutés et verts sur la PR de l'itération 08 (01/12/2026) ; checks obligatoires à rendre tels par l'utilisateur (voir [CHAINE_CI_CD.md](CHAINE_CI_CD.md)) |
| 6.2 | `Directory.Packages.props` (Central Package Management) : versions aujourd'hui répétées dans les `.csproj` (86 projets, 44 packages, aucune version divergente au 25/11/2026) | 🟡 réalisé (itération 06) : `Directory.Packages.props`, aucune version dans les `.csproj` hors exceptions motivées |
| 6.3 | `Directory.Build.props` : `Nullable`, `TreatWarningsAsErrors`, `GenerateDocumentationFile`, analyseurs | 🟡 réalisé (itération 06) : `Directory.Build.props`, `.editorconfig`, `WarningsAsErrors` limité à la nullabilité (D3, D4) |
| 6.4 | Dockerfile par API + Gateway + Dashboard ; profil `docker compose` « full stack » | 🟡 réalisé (itération 06) : 10 Dockerfiles (dont `docker/migrations`), `docker-compose.full.yml`, `.dockerignore` ; Gateway `/health` à 200 vérifié sous WSL |
| 6.5 | Évaluer la publication de `Healthy.Shared` en packages NuGet versionnés (aujourd'hui `ProjectReference` : une modification de Shared impacte les 7 services, ce qui contredit l'indépendance de déploiement annoncée) | ✅ évalué (itération 06) : décision conservée, Shared reste en `ProjectReference` ([ADR 0001](adr/0001-shared-en-project-reference.md)) |
| 6.6 | Audit de vulnérabilités des packages (`dotnet list package --vulnerable`, `npm audit`) dans la CI, **bloquant** au niveau élevé ou critique, exceptions datées et justifiées | 🟡 réalisé (itération 06) : job `audit`, exceptions datées ; caractère bloquant constaté le 01/12/2026 (avis critique GHSA-ghv9-86vm-4v8m sur `cross-spawn`, corrigé dans l'itération 08) ; PR de test formelle à faire par l'utilisateur (Task 8, Step 5) |
| 6.7 | Seuils de qualité bloquants : couverture par solution (valeur mesurée, règle du cliquet), `dotnet format --verify-no-changes`, `ng lint` | 🟡 réalisé (itération 06) : seuils de couverture par solution (cliquet), `dotnet format`, `ng lint` ; PR de test à faire par l'utilisateur (Task 8, Step 5) |
| 6.8 | Sécurité du code : CodeQL (C#, TypeScript), Dependabot (NuGet, npm, Actions, Docker), secret scanning et push protection | 🟡 réalisé avec variante (itération 06) : dépôt privé sans GitHub Advanced Security, CodeQL et secret scanning indisponibles, remplacés par Semgrep CE et gitleaks (D10, D33) ; Dependabot configuré (PR #47 fusionnée) ; `semgrep` et `gitleaks` exécutés, `gitleaks` bloquant constaté le 01/12/2026 (faux positifs traités par `.gitleaks.toml`) ; alertes Dependabot à activer par l'utilisateur (Task 9, Steps 4 et 5) |
| 6.9 | Images publiées sur GHCR depuis `develop`, scannées par Trivy (bloquant sur `CRITICAL` / `HIGH` corrigeables), avec SBOM et attestation de provenance | 🟡 workflow livré (itération 06) : `images.yml`, scan Trivy avant publication, provenance SLSA et SBOM par Buildx (D35, pas d'attestation GitHub sur dépôt privé) ; publication et vérification après fusion dans `develop` (D16) |
| 6.10 | Release par tag SemVer : GitHub Release, changelog généré (git-cliff, Conventional Commits), images versionnées | 🟡 workflow livré (itération 06) : `release.yml`, `cliff.toml`, `CHANGELOG.md` généré avant le tag (D36) ; pré-version `v0.1.0-rc.1` à produire après fusion (D16) |
| 6.11 | Durcissement des workflows : permissions minimales par job, actions épinglées par SHA, pas de `pull_request_target`, aucun secret longue durée | 🟡 réalisé (itération 06) : permissions minimales par job, actions épinglées par SHA, outils tiers sans action tierce (D33, D37) ; description dans [CHAINE_CI_CD.md](CHAINE_CI_CD.md) |

---

## Chantier 7 – Dette technique mineure

| ID | Problème | Fichier | Statut |
| --- | --- | --- | --- |
| 7.1 | Connexion RabbitMQ synchrone dans le constructeur du publisher (`GetAwaiter().GetResult()`) : démarrage bloquant / en échec si le broker est indisponible ; même défaut dans le singleton `IConnection` du health check RabbitMQ (constat du 25/11/2026) | `RabbitMQMessagePublisher.cs`, `Healthy.Shared.HealthChecks/HealthCheckExtensions.cs` | ✅ corrigé (itération 06) : démarrage sans courtier (D23), health check non bloquant ; tests unitaires et d'intégration verts, CI verte ; itération 06 non close pour ses seules validations de publication (chantier 6) |
| 7.2 | `ProcessedMessageStoreEfCore` : appels BDD synchrones dans un consommateur asynchrone | `ProcessedMessageStoreEfCore.cs` | ✅ corrigé (store asynchrone) ; tests verts en local (20/11/2026) ; itération 02 close, CI verte (PR #5 et suivantes) |
| 7.3 | Détection de clé dupliquée par recherche de texte (`"unique"`, `"Duplicate"`) au lieu de `PostgresException.SqlState == "23505"` | `ProcessedMessageStoreEfCore.cs` | ✅ corrigé (`SqlState` 23505) ; tests verts en local (20/11/2026) ; itération 02 close, CI verte (PR #5 et suivantes) |
| 7.4 | Lignes expirées de `ProcessedIntegrationMessages` jamais purgées ; un `TryClaim` sur une ligne expirée échoue quand même (clé primaire) | `ProcessedMessageStoreEfCore.cs` | ✅ corrigé (purge, deux durées) ; tests verts en local (20/11/2026) ; itération 02 close, CI verte (PR #5 et suivantes) |
| 7.5 | Devise `"USD"` et montant `0` codés en dur à la création du brouillon de facture (anomalie AN-03 de l'itération 05) ; `"USD"` est aussi la devise par défaut de l'agrégat `Invoice` et des commandes et DTO de création et de modification (constat du 25/11/2026) | `AppointmentCompletedIntegrationEventHandler.cs`, `Invoice.cs`, `CreateInvoiceCommand.cs`, `UpdateInvoiceCommand.cs`, `CreateInvoiceRequest.cs`, `UpdateInvoiceRequest.cs` (Billing) | ✅ corrigé (itération 06) : devise XOF (D19, D20), montants validés ; tests verts, CI verte ; itération 06 non close pour ses seules validations de publication (chantier 6) |
| 7.6 | Health check de la Gateway : ajouter une sonde de *liveness* sans appel aux backends | `Healthy.Gateway/src/Healthy.Gateway/Extensions/HealthCheckExtensions.cs` | ✅ corrigé (itération 06) : sonde de liveness de la Gateway ; tests verts, CI verte ; itération 06 non close pour ses seules validations de publication (chantier 6) |
| 7.7 | Le consommateur d'une file ne reprend pas seul après la fermeture de son canal (limite acceptée par l'utilisateur le 19/11/2026, itération 01, REV-01-019) : recréer le canal et le consommateur, ou arrêter l'application, au lieu d'exiger un redémarrage de l'instance | `RabbitMQIntegrationEventConsumerHost.cs` | ✅ corrigé (itération 06) : reprise du consommateur (D18, D23) ; tests verts, CI verte ; itération 06 non close pour ses seules validations de publication (chantier 6) |

**Anomalies de la recette de l'itération 05 rattachées à l'itération 06 (Task 13 ; détail dans la note de l'itération 05)** : AN-05, `X-Correlation-ID` dupliqué par la Gateway ; AN-06, notification `PatientCreated` avec `source` « MedicalRecords » ; AN-07, `staffType` refusé en chaîne par l'API Staff ; concurrence sur la numérotation annuelle (Patient, Staff, Billing : deux créations simultanées peuvent obtenir le même numéro, l'une est rejetée). AN-02 et AN-08 relèvent de 5.C.1, AN-03 de 7.5. Ces anomalies ne créent aucun nouveau chantier.

---

## Chantier 8 – Documentation et commentaires XML en français

**Règles de rédaction :**

- Les termes techniques d'usage restent en anglais : outbox, DLQ, circuit breaker, health check, rate limiting, claim, etc.
- Les noms de code, de clés de configuration, de routes et les commandes ne sont pas traduits.
- **Mettre à jour en traduisant**, ne pas se contenter de traduire : plusieurs contenus actuels sont faux (voir 8.3).

### 8.1 – Documentation Markdown (14 fichiers, ≈ 1 750 lignes)

| Fichier | Lignes | Statut |
| --- | ---: | --- |
| `README.md` | 506 | ✅ (itération 08) |
| `Healthy.Appointment/README.md` | 210 | ✅ (itération 08) |
| `docs/FRONTEND_ARCHITECTURE.md` | 201 | ✅ (itération 08) |
| `Healthy.Dashboard/README.md` | 102 | ✅ (itération 08) |
| `docs/RISKS_AND_IMPROVEMENTS.md` | 100 | ✅ (itération 08) |
| `Healthy.Tools/Anomysation/README.md` | 94 | ✅ (itération 08) |
| `docs/RUNBOOKS.md` | 89 | ✅ (itération 08) |
| `Healthy.E2E/README.md` | 84 | ✅ (itération 08) |
| `Healthy.Inventory/README.md` | 66 | ✅ (itération 08) |
| `Healthy.Billing/README.md` | 63 | ✅ (itération 08) |
| `Healthy.MedicalRecords/README.md` | 63 | ✅ (itération 08) |
| `Healthy.Staff/README.md` | 63 | ✅ (itération 08) |
| `Healthy.Patient/README.md` | 59 | ✅ (itération 08) |
| `Healthy.Gateway/README.md` | 48 | ✅ (itération 08) |
| `Healthy.Notification/README.md` | – (créé) | ✅ (itération 08, nouveau) |

### 8.2 – Commentaires XML (`///`)

Environ **1 930 lignes** réparties dans **361 fichiers `.cs`** (mesure du 30/11/2026 : 3 803 lignes dans 486 fichiers, dont 1 538 dans les tests). Traitement par solution, en même temps que la relecture du code :

| Solution | Statut |
| --- | --- |
| Healthy.Shared | ✅ (itération 08) |
| Healthy.Gateway | ✅ (itération 08) |
| Healthy.Patient | ✅ (itération 08) |
| Healthy.Staff | ✅ (itération 08) |
| Healthy.Billing | ✅ (itération 08) |
| Healthy.Inventory | ✅ (itération 08) |
| Healthy.MedicalRecords | ✅ (itération 08) |
| Healthy.Appointment | ✅ (itération 08) |
| Healthy.Notification | ✅ (itération 08) |
| Healthy.E2E | ✅ (itération 08) |

Activer `GenerateDocumentationFile` (6.3) pour que les commentaires apparaissent dans Swagger et que les commentaires manquants remontent en avertissement.

### 8.3 – Contenus à corriger pendant la traduction

| ID | Contenu erroné / obsolète | Statut |
| --- | --- | --- |
| 8.3.1 | README : « trois événements consommés ». Notification en consomme 8 (`patient.created`, `billing.invoice.created`, `appointment.*`) | ✅ (itération 08) |
| 8.3.2 | README : garanties d'idempotence et de non-perte, à réécrire selon l'état réel après les chantiers 1 et 2 | ✅ (itération 08) |
| 8.3.3 | README : pipeline MediatR, à remplacer par la description du pipeline à décorateurs (chantier 4) | ✅ (itération 08) |
| 8.3.4 | README : section Tests, à décrire (unitaires, architecture, intégration, E2E) et compléter avec les commandes | ✅ (itération 08) |
| 8.3.5 | `RISKS_AND_IMPROVEMENTS.md` : « aucun risque restant » est inexact ; renvoyer vers le présent plan | ✅ (itération 08) |
| 8.3.6 | `RUNBOOKS.md` : procédure de rejeu DLQ, à revalider après 1.3 | ✅ (itération 08) |
| 8.3.7 | README : mode « auth désactivée », à revalider après le chantier 3 | ✅ (itération 08) |
| 8.3.8 | README racine, `Healthy.Dashboard/README.md` et `FRONTEND_ARCHITECTURE.md` : versions Angular / PrimeNG / Transloco et outil de test après le chantier 9 | ✅ (itération 08) |

---

## Chantier 9 – Migration Angular 19 → 22

**Constat :** `Healthy.Dashboard` est en Angular **19.2**, dont le support a pris fin. La dernière version stable est **22.3.0** (vérifié sur npm le 19/11/2026).

### Versions cibles (npm, 19/11/2026)

| Package | Actuel | Cible | Remarque |
| --- | --- | --- | --- |
| `@angular/*`, `@angular/cli` | 19.2 | 22.3.x | Migration **une version majeure à la fois** : 19 → 20 → 21 → 22 |
| `@angular-devkit/build-angular` | 19.2 | `@angular/build` 22.x | Le builder `application` (esbuild) est déjà utilisé ; basculer vers le package `@angular/build` |
| `primeng` | 19.1 | 21.x (MIT) puis **retiré** | PrimeNG 22 est sous licence commerciale (clé obligatoire) : remplacé par Angular Material (ADR 0002, 9.10) |
| `@angular/material`, `@angular/cdk` | – | 21.x puis 22.x | Remplacent PrimeNG sur Angular 21 (MIT, pairs `^21 \|\| ^22`) ; icônes Material Symbols auto-hébergées |
| `@primeuix/themes` | 2.0 | **retiré** | Version 3.x sous licence commerciale ; thème Material 3 à la place d'Aura |
| `@ngneat/transloco` | 6.0 | `@jsverse/transloco` 8.x | **Package déprécié** : changement de scope (imports à renommer) |
| `keycloak-js` | 26.2 | 26.2.x (à jour) | Vérifier si `keycloak-angular` est souhaité |
| `typescript` | 5.7 | version exigée par Angular 22 | Imposée par `ng update` |
| Karma / Jasmine | 6.4 / 5.6 | Vitest | Karma est déprécié ; Vitest est l'outil par défaut des nouveaux projets Angular |
| Node.js | 24.22 (poste) | `^22.22.3 \|\| ^24.15.0 \|\| >=26` | Compatible ; aligner la CI |

### Étapes de la migration Angular

| ID | Étape | Statut |
| --- | --- | --- |
| 9.1 | Filet de sécurité : tests unitaires minimum des services API, guards (`auth.guard`, `policy.guard`) et intercepteurs (lié à 5.C.3) ; recette manuelle de référence (connexion Keycloak, listes / détails / formulaires Patients et Staff, changement de langue) | ✅ réalisé (itération 07), recette OK (30/11/2026) |
| 9.2 | `ng update @angular/core@20 @angular/cli@20` + migrations automatiques ; PrimeNG 20 ; build + tests + recette | ✅ réalisé (itération 07), recette OK (30/11/2026) |
| 9.3 | `ng update @angular/core@21 @angular/cli@21` ; PrimeNG 21 ; build + tests + recette | ✅ réalisé (itération 07), recette OK (30/11/2026) |
| 9.4 | `ng update @angular/core@22 @angular/cli@22` ; Angular Material 22 (PrimeNG 22 et `@primeuix/themes` 3 abandonnés : licence commerciale, D16) ; build + tests + recette | ✅ réalisé (itération 07), recette OK (30/11/2026) |
| 9.5 | Remplacer `@ngneat/transloco` par `@jsverse/transloco` (imports, `transloco-app.config.ts`, `transloco-http.loader.ts`) | ✅ réalisé (itération 07), recette OK (30/11/2026) |
| 9.6 | Passer de `@angular-devkit/build-angular` à `@angular/build` dans `angular.json` | ✅ réalisé (itération 07), recette OK (30/11/2026) |
| 9.7 | Remplacer Karma/Jasmine par Vitest (schematic de migration Angular, `angular.json`, `package.json`) | ✅ réalisé (itération 07), recette OK (30/11/2026) |
| 9.8 | Modernisation optionnelle : application *zoneless* (suppression de `zone.js`), signaux / `input()` / `output()`, nouveau control flow (`@if`, `@for`) si pas déjà en place, schematics de migration associés | ✅ réalisé (itération 07), recette OK (30/11/2026) |
| 9.9 | `npm audit` sans vulnérabilité haute ou critique ; mise à jour de `package-lock.json` | ✅ réalisé (itération 07), recette OK (30/11/2026) |
| 9.10 | Remplacer PrimeNG par Angular Material + CDK **sur Angular 21** (ADR 0002 : thème Material 3, icônes Material Symbols auto-hébergées, composants communs, notifications `MatSnackBar`) ; recette et nouvelles captures de référence | ✅ réalisé (itération 07), recette OK (30/11/2026) |

**Critères d'acceptation :**

Critères vérifiés à la clôture de l'itération 07 (recette OK du 30/11/2026, CI de la PR verte) et de nouveau à l'itération 08.

- [x] `npm run build` (production) sans erreur ni avertissement de dépréciation.
- [x] Tests front au vert sous Vitest.
- [x] Recette 9.1 rejouée à l'identique : connexion Keycloak (PKCE), garde RBAC, CRUD Patients et Staff, i18n FR/EN persistée, correlation ID transmis.
- [x] Plus aucune dépendance dépréciée (`@ngneat/transloco`, Karma) ni dépendance PrimeNG (`primeng`, `@primeuix/themes`, `primeicons`).

---

## Bilan final (01/12/2026)

Bilan établi à la clôture de l'itération 08, avec les constats fournis par l'utilisateur (décision D15 de l'itération 08). Détail dans la [note de l'itération 08](realisation/implementation-notes/iteration-08.md), section « Bilan final et clôture ».

| # | Chantier | Itérations | Résultat | Statut |
| --- | --- | --- | --- | --- |
| 1 | Fiabilisation de la messagerie | 01 | `MessageId` stable, publisher confirms, DLQ rejouable, retry différé par paliers, outbox sûre en multi-instance, format JSON commun, exchange configurable | ✅ |
| 2 | Idempotence des handlers d'intégration | 02 | Effet métier unique par événement (index uniques, store durable partout), échecs métier envoyés en DLQ | ✅ |
| 3 | Autorisation quand l'auth est désactivée | 03 | Policies dans tous les modes, identité de développement, garde-fou hors Development, matrice 200 / 401 / 403 testée ; jeton Keycloak réel validé (CT-03-006) | ✅ |
| 4 | Remplacement de MediatR | 05 | Pipeline CQRS à décorateurs, MediatR supprimé et interdit par une règle d'architecture | ✅ |
| 5 | Tests d'intégration et d'architecture | 00 à 07 | Testcontainers (PostgreSQL, RabbitMQ), tests d'API sur vraie base, règles d'architecture par service, E2E déterministes en CI, tests Vitest du Dashboard | ✅ (5.C.4 au backlog) |
| 6 | Industrialisation | 01, 06 | CI complète (backend, intégration, front, qualité, audit, E2E, sécurité du code), CPM, `Directory.Build.props`, Dockerfiles, workflows d'images et de release | 🟡 **non clos** |
| 7 | Dette technique mineure | 02, 06 | 7.1 à 7.7 corrigés | ✅ |
| 8 | Documentation et commentaires XML en français | 08 | Documentation et `///` en français, contenus erronés corrigés, Swagger documenté | ✅ |
| 9 | Migration Angular 19 → 22 | 07 | Angular 22.3, Angular Material (PrimeNG retiré), `@jsverse/transloco`, Vitest, zoneless | ✅ |

**État des tests à la clôture** : tests unitaires verts sur les 9 solutions .NET (dont Shared 321, Appointment 247, Billing 158, Patient 141, Staff 128, Inventory 107, MedicalRecords 107, Notification 65) ; tests d'intégration verts sous WSL (Shared.Infrastructure 40, Billing 50, Appointment 34, Notification 33, Staff 30, MedicalRecords 27, Patient 26, Inventory 24 ; Gateway 19) ; Dashboard 271 tests Vitest ; CI de la PR de l'itération 08 verte, job `e2e` compris. Au départ (19/11/2026) : 812 tests unitaires, aucun test d'intégration ni d'architecture.

**Reste à faire pour clore le chantier 6** (itération 06, D16 ; toutes les actions se font sur GitHub, par l'utilisateur) :

1. PR de test (et PR fautive) de la chaîne qualité ; durée et minutes de CI relevées.
2. Alertes Dependabot activées ; une PR Dependabot verte.
3. Images `develop` publiées sur GHCR, provenance et SBOM visibles, visibilité des paquets décidée.
4. Pré-version `v0.1.0-rc.1` de bout en bout (branche `main`, GitHub Release, images versionnées).
5. Protection des branches et checks obligatoires décidés.

**Backlog et points à surveiller** : 5.C.4 (test PKCE en navigateur) ; parité des images PostgreSQL entre le compose (19) et les tests d'intégration (16) (REV-08-009) ; échec isolé non reproduit de `Healthy.Shared.Infrastructure.Tests` (REV-08-010) ; messages de validation de l'API affichés en anglais dans le Dashboard (choix D8 de l'itération 08 ; leur traduction serait une évolution).

---

## Journal des décisions

| Date | Décision | Motif |
| --- | --- | --- |
| 19/11/2026 | Remplacer MediatR par le pattern Decorator | Licence commerciale MediatR ≥ v13 ; pipeline explicite |
| 19/11/2026 | Documentation **et** commentaires XML en français | Demande du projet |
| 19/11/2026 | Documentation traduite en dernier | Éviter une double traduction après les évolutions de code |
| 19/11/2026 | Migrer le Dashboard vers Angular 22, une version majeure à la fois | Angular 19 n'est plus supporté ; `ng update` ne gère qu'un saut de version majeure à la fois |
| 19/11/2026 | Hypothèses H1 à H7 du planning validées (code en place, trace dans `docs/realisation/`, Conventional Commits, une branche par itération) | Adaptation de la méthode à un projet existant |
| 19/11/2026 | API Notifications protégée par la nouvelle policy `RequireStaffMember` (admin, doctor, nurse, receptionist, billing_staff) | Données relatives aux patients |
| 19/11/2026 | Devise par défaut des brouillons de facture : **XOF**, configurable | Contexte du projet ; XOF n'a pas de décimales |
| 19/11/2026 | Défauts 1.8 (format JSON camelCase / PascalCase) et 1.9 (exchange codé en dur côté producteurs) ajoutés au chantier 1 après la revue 1 de l'itération 00 ; 1.8 rattaché à l'itération 01 (test rouge d'abord) ; 1.9 rattaché d'abord à l'itération 03, puis ramené à l'itération 01 par décision de l'utilisateur (les 16 gestionnaires y sont déjà modifiés pour 1.8). Aucun correctif applicatif en itération 00 (D5) | Revue 1 de l'itération 00 (REV-00-001, REV-00-003) |
| 19/11/2026 | Défaut 1.9 (exchange codé en dur) traité en **itération 01** et non plus en 03 : l'itération 01 modifie déjà les 16 gestionnaires producteurs pour le défaut 1.8, ce qui évite de les reprendre en 03 ; l'itération 03 en bénéficie (isolation par exchange unique des tests de services) | Décision de l'utilisateur, après la revue 2 de l'itération 00 (REV-00-012) |
| 19/11/2026 | Plan de l'itération 01 amendé avant démarrage : une file de retry par palier (D4), garde de bail de l'outbox (D5), exchange lu par `EfCoreOutboxWriter` et non plus par les gestionnaires (D8), options JSON camelCase avec lecture insensible à la casse (D9), `MaxRetryCount` = nombre de retries après la première tentative (D10), cas limites du consommateur (D11). Pistes des lignes 1.2, 1.4, 1.5 et 1.9 alignées en conséquence | Analyse du plan de l'itération 01, validée par l'utilisateur |
| 19/11/2026 | Messages de commit **en anglais** (Conventional Commits) ; documentation, commentaires XML et notes en français | Choix du projet |
| 19/11/2026 | Migration MediatR, migration Angular et documentation + commentaires XML réalisées chacune **en un seul bloc** (itérations 05, 07, 08) | Choix de pilotage du projet |
| 19/11/2026 | Chaîne CI/CD mise à niveau : **CI minimale intégrée à l'itération 01** (GitHub Actions confirmé, `global.json`) ; itération 06 étendue à la CD **jusqu'au registre** (GHCR, pas de déploiement), aux seuils de qualité, à la sécurité du code et à celle des images (6.7 à 6.11) ; chantier 6 relevé à « Important » | Constat de l'utilisateur : aucune CI dans le dépôt |
| 19/11/2026 | Itération 01, tâches 9 à 11 réalisées (commitées dans `3d89823` ; revues 1, 2 et 3 rendues, corrections appliquées ensuite dans l'arbre de travail) : 816 tests unitaires verts, 12 tests d'intégration verts (WSL), migrations appliquées en local, runbook mis à jour, recette jouée sauf CT-01-006. Statuts 1.1 à 1.9, 5.B.4 à 5.B.6 et 6.1 passés à « 🟡 corrigé localement » : la CI n'a jamais été exécutée et la validation par l'utilisateur est en attente ; pas de PR | Clôture technique de l'itération 01 (hors PR) |
| | | |
| 20/11/2026 | **Itération 01 close** : PR #3 fusionnée dans `develop` (commit de fusion `61bac0d`, contenu `e9df1fe`) ; CI verte sur la PR (jobs `backend`, `integration`, `frontend`, tests d'intégration exécutés) ; runbook et catalogue validés ; réserves CT-01-003, 006 et 009 acceptées (19/11/2026) ; statuts 1.1 à 1.9, 5.B.4 à 5.B.6 et 6.1 mis à jour ; checks obligatoires sur `develop` : réglage GitHub à faire par l'utilisateur | Fusion de la PR #3 et validations de l'utilisateur |
| 25/11/2026 | Plan de l'itération 06 ajusté avant démarrage : anomalies AN-05, AN-06, AN-07 et concurrence sur la numérotation annuelle rattachées (Task 13) ; 7.1 étendu au health check RabbitMQ, 7.5 aux devises par défaut du domaine et des DTO de Billing ; AN-02 et AN-08 rattachées à 5.C.1 ; validations de publication (GHCR, attestation, pré-release) après fusion dans `develop` (D16) ; `.editorconfig` racine avant le formatage (D17) | Analyse du plan de l'itération 06, validée par l'utilisateur |
| 26/11/2026 | Itération 06, tâches 2 à 13 réalisées (point d'arrêt 4 : images, release, documentation) ; statuts 5.C.1, 5.C.2, 6.1 à 6.11, 7.1, 7.5, 7.6, 7.7 mis à jour à « 🟡 réalisé » : l'itération n'est **pas close**, les validations après fusion (D16 : PR de test, images publiées, pré-version) restent à faire | Point d'arrêt 4 de l'itération 06 |
| 27/11/2026 | **Chantier 9 : PrimeNG remplacé par Angular Material + CDK** (ADR 0002 acceptée, décisions D16 à D22 de l'itération 07) : PrimeNG 22 et `@primeuix/themes` 3 passent sous licence commerciale (clé obligatoire, bandeau sans clé) ; remplacement sur Angular 21 dans l'itération 07 (nouvelle étape 9.10), puis Angular 22 avec Material 22 ; icônes Material Symbols auto-hébergées, notifications `MatSnackBar`, thème Material 3 ; échéance d'audit reportée au 31/01/2027 | Constat de licence du 27/11/2026 ; décisions de l'utilisateur ; règle 8 (dépendances libres) |
| 27/11/2026 | **Chantier 9 réalisé (itération 07)**, recette à jouer : Angular 22.3 + Angular Material 22.3 (PrimeNG remplacé, ADR 0002), `@jsverse/transloco` 8, `@angular/build`, Vitest 5 (jsdom, couverture v8, seuils lignes 75 % et branches 52 % bloquants en CI), zoneless et OnPush, Node 24 ; `npm audit` à 0 vulnérabilité, plus aucune exception d'audit npm ; statuts 9.1 à 9.10 et 5.C.3 « réalisé, recette à faire » (✅ après la recette et la CI de la PR) | Décisions D6 et D14 à D23 de l'itération 07 ; constats du point d'arrêt 8 |
| 30/11/2026 | Chantier 9, revue de fin d'itération 07 traitée : cliquet de couverture du Dashboard relevé à lignes 86 % et branches 73 % (75 / 52, puis 81 / 57 auparavant), ESLint 10 (D24), anomalies AN-07-05 (tableau de bord), AN-07-06 (listes Patients et Staff) et AN-07-07 (traductions demandées à la Gateway) corrigées, 236 tests Vitest verts ; l'itération n'est **pas close** (recette et checks de la PR à constater) | `docs/realisation/revues/iteration-07-fin-revue-1.md` ; décisions D14 et D24 de l'itération 07 |
| 30/11/2026 | **Chantier 9 clos (itération 07)** : recette prononcée OK par l'utilisateur le 30/11/2026 ; anomalies relevées pendant la recette AN-07-08 (origines web du client Keycloak `healthy-api`), AN-07-09 (audience JWT absente des prérequis de recette) et AN-07-10 (filtres des listes Patients et Staff appliqués à l'effacement et à la sélection) corrigées ; AN-07-01 à 03, REV-07-018 et le correctif de code d'AN-07-09 reportés à l'itération 08 ; statuts 9.1 à 9.10, 5.C.3 et chantier 9 passés à ✅ |
| 01/12/2026 | **Chantier 8 clos (itération 08)** et **bilan final des 9 chantiers** : recette de l'itération 08 jouée OK (CT-08-001 à 007 ; anomalies REV-08-011 et AN-08-01 corrigées pendant la séance) ; CT-03-006 joué OK, itération 03 et chantier 3 clos ; CI de la PR #7 verte, itération 04 close et 5.A.1 à 5.A.6 ✅ ; job `e2e` vert, 5.C.1 et 5.C.2 ✅ ; chantiers 1, 2, 5, 7 et 9 consolidés à ✅ ; chantier 6 et itération 06 **non clos** (validations de publication D16 à faire) | Constats de l'utilisateur (D15 de l'itération 08) ; clôture de l'itération 08 |
| 02/12/2026 | **Charte graphique « Vitalité »** commune à toutes les interfaces (backoffice, web grand public, mobiles .NET MAUI) : jetons DTCG générés par Style Dictionary, polices Lexend et Atkinson Hyperlegible Next auto-hébergées, contrastes vérifiés par `npm run check` (dossier `Healthy.DesignSystem/`, ADR 0003 proposée) | Demande de l'utilisateur ; choix de la direction « Vitalité » |
| 02/12/2026 | **Cahier des besoins** de la plateforme de santé versionné (v1.1 : COM-1xx renommés BIZ-0xx, avis patients et référencement payant encadrés) ; analyse d'écarts ; hypothèses de cadrage H1 à H8 : isolation par `EstablishmentId` et RLS, hébergement en Côte d'Ivoire, **`Healthy.Inventory` gelé**, MVP = phase 1 resserrée, vidéo LiveKit auto-hébergée, compilation iOS à instruire | Décisions de l'utilisateur du 02/12/2026 (`docs/besoins/analyse-ecarts-et-hypotheses.md`) |
