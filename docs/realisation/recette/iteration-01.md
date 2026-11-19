# Cahier de recette - Iteration 01 : Messagerie fiable

Périmètre : défauts 1.1 à 1.9 du chantier 1 et caractérisation 5.B.4. Plan : [planning/iteration-01-messagerie-fiable.md](../../../planning/iteration-01-messagerie-fiable.md). Contrat : [catalogue des événements](../../events/catalogue-evenements.md).

Statut de la campagne : **à exécuter** (Task 11). Les colonnes « Résultat » sont renseignées à la clôture.

## Prérequis de l'environnement de recette

1. Poste Windows avec .NET SDK 10 ; Docker disponible **sous WSL uniquement** (Ubuntu).
2. Copie du dépôt sous WSL, hors `/mnt/c`, sans `bin` ni `obj` :
   ```
   wsl bash -lc 'rsync -a --delete --exclude bin --exclude obj /mnt/c/Cheick/healthy/ ~/hs-it/'
   ```
3. Tests automatisés d'intégration (Testcontainers, aucun état à préparer) :
   ```
   wsl bash -lc 'cd ~/hs-it/Healthy.Shared && dotnet test tests/Healthy.Shared.Infrastructure.IntegrationTests --filter "Category=Integration"'
   ```
4. Tests unitaires (Windows) :
   ```
   dotnet test Healthy.Shared/Healthy.Shared.slnx --filter "Category!=Integration"
   dotnet test Healthy.Patient/Healthy.Patient.slnx --filter "Category!=Integration"
   dotnet test Healthy.Appointment/Healthy.Appointment.slnx --filter "Category!=Integration"
   ```
5. Cas manuels (CT-01-003 partie manuelle, CT-01-006, CT-01-009) : environnement local complet sous WSL (`docker compose up -d` : PostgreSQL, RabbitMQ, Redis, Keycloak), migrations appliquées pour les six services producteurs (`dotnet ef database update`, voir [RUNBOOKS](../../RUNBOOKS.md)), services Patient et Notification démarrés, console RabbitMQ sur `http://localhost:15672` (`guest` / `guest`).

## Cas de test

| CT | Cas | Défaut | Type | Test automatisé |
| --- | --- | --- | --- | --- |
| CT-01-001 | `MessageId` stable lors d'une republication | 1.1 | Auto | `PublisherReliabilityTests.Given_OutboxMessage_When_PublishedTwice_Then_MessageIdIsIdentical` |
| CT-01-002 | Le courtier refuse la publication (nack) : ligne non marquée traitée, `AttemptCount` incrémenté | 1.2 | Auto | `PublisherReliabilityTests.Given_BrokerNack_When_Publishing_Then_OutboxRowStaysPending` |
| CT-01-003 | Message rejoué depuis la DLQ retraité | 1.3 | Auto + Manuel | `ConsumerRetryAndDlqTests.Given_MessageInDlq_When_Replayed_Then_HandlerIsInvoked` ; manuel : console RabbitMQ |
| CT-01-004 | Indisponibilité transitoire inférieure à 30 s : pas de DLQ | 1.4, 1.5 | Auto | `ConsumerRetryAndDlqTests.Given_TransientHandlerFailure_When_RecoveringWithinRetryBudget_Then_NoDlq` |
| CT-01-005 | Deux processeurs : une seule publication par ligne | 1.6 | Auto | `OutboxProcessorConcurrencyTests.Given_TwoProcessors_When_ProcessingSameOutbox_Then_EachMessagePublishedOnce` |
| CT-01-006 | Trace continue HTTP, outbox, consommateur | 1.7 | Manuel | exporteur console ou Jaeger |
| CT-01-007 | Événement au format producteur (camelCase) consommé avec tous ses champs | 1.8 | Auto | `SmokeTests.Given_ProducerFormatPayload_When_ConsumerHostReceivesIt_Then_HandlerGetsPopulatedEvent` |
| CT-01-008 | Exchange écrit dans l'outbox égal à l'exchange configuré | 1.9 | Auto (unitaire) | `ProducerExchangeConfigurationTests` (Patient, Appointment) |
| CT-01-009 | Courtier arrêté **après** le démarrage du service : ligne non traitée, `AttemptCount` incrémenté ; publication reprise au redémarrage du courtier | 1.2 | Manuel | `docker stop` sous WSL |
| CT-01-010 | Rollback de la transaction métier : aucune ligne d'outbox | 5.B.4 | Auto | `OutboxTransactionTests.Given_RolledBackTransaction_When_EnqueuingOutboxMessage_Then_NoOutboxRow` |

## Détail

### CT-01-001, 002, 004, 005, 007, 008, 010 (automatisés)

Exécuter les commandes des prérequis 3 et 4. Critère : le test nommé est vert. Avant correctif, chaque test des défauts 1.1, 1.2, 1.4, 1.6, 1.8 et 1.9 est rouge (sorties consignées dans la [note de l'itération](../implementation-notes/iteration-01.md)) ; CT-01-010 est vert dès l'écriture (garantie à protéger).

### CT-01-003 (automatisé + manuel)

Automatisé : voir le tableau. Manuel :

1. Provoquer l'échec d'un abonnement (par exemple arrêter PostgreSQL de Billing, puis publier `appointment.completed`) jusqu'à l'arrivée du message dans `<file>.dlq`.
2. Console RabbitMQ, file `<file>.dlq` : lire le message ; relever les en-têtes `x-retry-count` et `x-last-error`.
3. Rétablir la cause, puis republier le corps, la routing key et le `MessageId` **sans** `x-retry-count` (procédure du runbook, section DLQ).
4. Attendu : le gestionnaire traite le message (effet métier constaté), la DLQ est vide.

### CT-01-006 (manuel)

1. Démarrer Patient avec un exporteur de traces (console ou Jaeger) ; créer un patient par l'API.
2. Attendu : une seule trace contient la requête HTTP, `outbox.publish`, `rabbitmq.publish` (clôturée après l'envoi) puis `rabbitmq.consume` côté Notification.

### CT-01-009 (manuel)

1. Démarrer le courtier et le service producteur (Patient) ; vérifier qu'une publication réussit.
2. `docker stop <conteneur rabbitmq>` (sous WSL) ; créer un patient.
3. Attendu : la ligne d'outbox reste à `ProcessedAtUtc` nul, `AttemptCount` augmente, `Error` est renseigné.
4. `docker start <conteneur rabbitmq>`.
5. Attendu : la ligne est publiée puis marquée traitée ; le message est reçu avec un `MessageId` égal à l'`Id` de la ligne.

## Synthèse de campagne

| CT | Résultat | Date | Observations |
| --- | --- | --- | --- |
| CT-01-001 à CT-01-010 | À exécuter | | |
