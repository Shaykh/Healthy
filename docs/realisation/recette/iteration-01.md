# Cahier de recette - Iteration 01 : Messagerie fiable

Périmètre : défauts 1.1 à 1.9 du chantier 1 et caractérisation 5.B.4. Plan : [planning/iteration-01-messagerie-fiable.md](../../../planning/iteration-01-messagerie-fiable.md). Contrat : [catalogue des événements](../../events/catalogue-evenements.md).

Statut de la campagne : **close le 20/11/2026**. Jouée le 19/11/2026 par l'implémenteur sur le poste de développement (Windows, Docker sous WSL) ; les tests automatisés ont ensuite tourné en **CI sur la PR #3** (jobs `backend`, `integration` et `frontend` verts, fait communiqué par l'utilisateur le 20/11/2026), fusionnée dans `develop` (`61bac0d`). Neuf CT sur dix sont joués ; **CT-01-006 n'a pas été exécuté** et ne l'a pas été depuis. Le 19/11/2026, l'utilisateur a **accepté explicitement** les réserves de CT-01-003 (manuel partiel), CT-01-006 (non exécuté) et CT-01-009 (ligne d'outbox insérée en SQL) ; cette acceptation ne change pas leur résultat constaté. Le runbook et le catalogue ont été validés par l'utilisateur le 20/11/2026. Ce document reste un constat de réalisation complété de la CI, pas un procès-verbal de recette signé.

## Prérequis de l'environnement de recette

1. Poste Windows avec .NET SDK 10 ; Docker disponible **sous WSL uniquement** (Ubuntu). **Le SDK exigé par `global.json` (10.0.403) doit aussi être installé sous WSL** (le SDK 10.0.115 du paquet Ubuntu ne suffit pas : `rollForward: latestFeature` ne descend pas de la bande 4xx à la bande 1xx). Installation utilisateur, sans `sudo` : `wsl bash -lc 'curl -sSL https://dot.net/v1/dotnet-install.sh | bash -s -- --version 10.0.403 --install-dir ~/.dotnet'`, puis exporter `DOTNET_ROOT=$HOME/.dotnet` et `PATH=$HOME/.dotnet:$PATH` (fait dans `~/.profile` sur ce poste, ce qui rend les commandes `wsl bash -lc '… dotnet …'` exactes telles qu'écrites). Contrôle : `wsl bash -lc 'cd /mnt/c/Cheick/healthy && dotnet --version'` affiche `10.0.403`.
2. Copie du dépôt sous WSL, hors `/mnt/c`, sans `bin` ni `obj` :

   ```powershell
   wsl bash -lc 'rsync -a --delete --exclude bin --exclude obj /mnt/c/Cheick/healthy/ ~/hs-it/'
   ```

3. Tests automatisés d'intégration (Testcontainers, aucun état à préparer) :

   ```powershell
   wsl bash -lc 'cd ~/hs-it/Healthy.Shared && dotnet test tests/Healthy.Shared.Infrastructure.IntegrationTests --filter "Category=Integration"'
   ```

4. Tests unitaires (Windows) :

   ```powershell
   dotnet test Healthy.Shared/Healthy.Shared.slnx --filter "Category!=Integration"
   dotnet test Healthy.Patient/Healthy.Patient.slnx --filter "Category!=Integration"
   dotnet test Healthy.Appointment/Healthy.Appointment.slnx --filter "Category!=Integration"
   ```

5. Cas manuels (CT-01-003 partie manuelle, CT-01-006, CT-01-009) : préparer le poste selon [l'environnement de recette locale](environnement-recette-locale.md), étapes 1 à 4. Ces cas se jouent en **mode développement**, sans Keycloak. Depuis l'itération 03, ce mode applique les vraies politiques avec une identité `admin`, ce qui lève l'obstacle du jeton rencontré le 19/11/2026.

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

Automatisé : voir le tableau. Le passage par les files de retry (`.retry.<ms>ms`) avant la DLQ est prouvé par le test automatisé de 1.4. La partie manuelle vérifie la lecture d'une DLQ et le rejeu selon le runbook.

**Préparation** : [environnement de recette locale](environnement-recette-locale.md), étapes 1 à 4. Démarrer **Patient** et **Notification**.

1. Dans le Swagger de Patient (`https://localhost:7007/swagger`), `POST /api/patients` avec le corps :

   ```json
   { "firstName": "Alice", "lastName": "Recette", "dateOfBirth": "1990-05-12", "email": "alice.recette@example.com", "phoneNumber": "+33102030405" }
   ```

   Attendu : `201`. Ce patient fournit un événement `patient.created` réel, dont le corps servira au rejeu.
2. Récupérer ce corps (terminal WSL) et le copier :

   ```bash
   docker exec healthy-postgres psql -U postgres -d HealthyPatient -At -c 'SELECT "PayloadJson" FROM "OutboxMessages" WHERE "RoutingKey" = '"'"'patient.created'"'"' ORDER BY "CreatedAtUtc" DESC LIMIT 1;'
   ```

3. Provoquer un échec : console RabbitMQ, **Exchanges**, `healthy.exchange`, **Publish message**. Routing key `patient.created`, propriété `message_id` = `recette-ct-01-003`, propriété `content_type` = `application/json`, payload `{"illisible":` (JSON volontairement invalide), puis **Publish message**.
4. Attendu : onglet **Queues**, la file `notification.patient.created.dlq` contient 1 message. **Get messages** (mode `Nack message requeue true`) : `x-retry-count` vaut `0` et `x-last-error` est renseigné.
5. Rejouer selon le runbook ([RUNBOOKS.md](../../RUNBOOKS.md), « Re-publish a message from the DLQ ») : même routing key et même `message_id` (`recette-ct-01-003`), **sans** en-tête `x-retry-count`, avec le corps relevé à l'étape 2 comme payload corrigé.
6. Attendu : dans le Swagger de Notification (`https://localhost:7013/swagger`), `GET /api/notifications` avec `targetId` = l'identifiant du patient de l'étape 1 renvoie la notification de création du patient. La console de Notification affiche `Consumed PatientCreated`.
7. Vider la DLQ : **Get messages** en mode `Ack message requeue false`. Attendu : `notification.patient.created.dlq` est à 0.

### CT-01-006 (manuel)

**Préparation** : [environnement de recette locale](environnement-recette-locale.md), étapes 1 à 4. Démarrer **Patient** et **Notification** en redirigeant leur sortie dans un fichier (`*> patient.log` et `*> notification.log`, voir l'étape 4). Sans configuration OTLP, les traces sont écrites sur la console du service.

1. Dans le Swagger de Patient, `POST /api/patients` (même corps qu'au CT-01-003, avec une autre adresse e-mail). Attendu : `201`.
2. Attendre 10 secondes, puis chercher les activités dans les deux fichiers (PowerShell) :

   ```powershell
   Select-String -Path patient.log, notification.log -Pattern 'Activity.TraceId|Activity.DisplayName' | Select-Object -Last 40
   ```

3. Attendu : un même `Activity.TraceId` apparaît pour la requête HTTP `POST` (Patient), `outbox.publish` et `rabbitmq.publish` (Patient), puis `rabbitmq.consume` (Notification).

Le cas est réussi si les quatre activités portent le même `TraceId`.

### CT-01-009 (manuel)

**Préparation** : [environnement de recette locale](environnement-recette-locale.md), étapes 1 à 4. Démarrer **Patient**, et éventuellement Notification pour constater la consommation finale.

1. Dans le Swagger de Patient, créer un patient (`POST /api/patients`, corps du CT-01-003 avec une autre adresse e-mail). Attendu : `201`. Dans le terminal WSL, la requête « Lire une table » de l'environnement de recette montre la ligne `patient.created` avec `ProcessedAtUtc` renseigné : la publication fonctionne.
2. Arrêter le courtier (terminal WSL) : `docker stop healthy-rabbitmq`.
3. Créer un second patient (autre adresse e-mail). Attendu : `201`, car l'écriture dans l'outbox ne dépend pas du courtier.
4. Attendre 2 minutes, puis relancer la requête de lecture de l'outbox. Attendu : la nouvelle ligne a `ProcessedAtUtc` vide, `AttemptCount` ≥ 1 et `Error` renseigné (par exemple `None of the specified endpoints were reachable`).
5. Redémarrer le courtier : `docker start healthy-rabbitmq`, puis attendre 1 minute.
6. Attendu : la ligne a désormais `ProcessedAtUtc` renseigné et `Error` vide. Si Notification tourne, `GET /api/notifications` avec `targetId` = identifiant du second patient renvoie sa notification.

L'égalité du `MessageId` publié et de l'`Id` de la ligne d'outbox est prouvée par le test automatisé CT-01-001.

## Synthèse de campagne

| CT | Résultat | Date | Observations |
| --- | --- | --- | --- |
| CT-01-001 | OK | 19/11/2026 | Automatisé, suite d'intégration sous WSL : 12 réussis, 0 échec, 0 ignoré. Vérifié en plus à la main : `message_id` reçu = `Id` de la ligne d'outbox (voir CT-01-009) |
| CT-01-002 | OK | 19/11/2026 | Automatisé (même exécution) |
| CT-01-003 | OK (automatisé) ; manuel **partiel** | 19/11/2026 | Automatisé vert. Manuel : le message de départ a été rendu **illisible** (corps JSON invalide) au lieu de provoquer une panne de base, car aucun gestionnaire existant ne propage une panne de base (voir observations) ; il est parti directement en `notification.patient.created.dlq` avec `x-retry-count` = 0 et `x-last-error` renseigné ; rejeu selon le runbook (corps corrigé, même `MessageId`, sans `x-retry-count`) : message traité (`Consumed PatientCreated`, notification créée), DLQ vidée. **Non joué à la main** : un échec de gestionnaire avec passage par les files `.retry.<ms>ms` (couvert par le test automatisé 1.4). **Réserve acceptée explicitement par l'utilisateur le 19/11/2026.** |
| CT-01-004 | OK | 19/11/2026 | Automatisé (même exécution) |
| CT-01-005 | OK | 19/11/2026 | Automatisé, 200 messages, 200 `MessageId` distincts |
| CT-01-006 | **Non exécuté** | 19/11/2026 | La requête HTTP n'a pas pu être jouée : l'API Patient exige un jeton (sans `Authentication:Authority`, la politique `RequireReceptionistOrAbove` n'est pas enregistrée et `POST /api/patients` répond 500) ; la création d'un utilisateur Keycloak de test n'a pas été autorisée. Observation partielle, **non probante pour le CT** : sur une ligne d'outbox insérée en SQL, la console montre un même `TraceId` pour `outbox.publish` et `rabbitmq.publish` (Patient) puis `rabbitmq.consume` (Notification) ; le maillon HTTP n'est pas observé. **Réserve acceptée explicitement par l'utilisateur le 19/11/2026 (non exécuté).** |
| CT-01-007 | OK | 19/11/2026 | Automatisé (même exécution) |
| CT-01-008 | OK | 19/11/2026 | Automatisé : `ProducerExchangeConfigurationTests` verts dans Patient (34 tests du projet Infrastructure) et Appointment (33) ; `git grep -n '"healthy.exchange"' -- "Healthy.*/src/*Application/*"` vide |
| CT-01-009 | OK, **avec écart de mode opératoire** | 19/11/2026 | Patient et Notification démarrés, courtier arrêté (`docker stop`) après le démarrage. La ligne d'outbox a été **insérée en SQL** (même format que l'événement `patient.created`) au lieu d'un `POST /api/patients` (jeton indisponible). Constats : ligne à `ProcessedAtUtc` nul ; bail posé pendant la tentative (jusqu'à environ 1 min de nouvelles tentatives du publisher, `AttemptCount` encore 0 après 25 s) puis `AttemptCount` = 1, `Error` = `None of the specified endpoints were reachable`, bail libéré. Redémarrage du courtier : ligne publiée et marquée traitée (`AttemptCount` = 4 à la publication, `Error` vidée), événement consommé par Notification. `MessageId` vérifié sur une file d'écoute liée à `healthy.exchange` : `message_id` = `Id` de la ligne. **Réserve acceptée explicitement par l'utilisateur le 19/11/2026.** |
| CT-01-010 | OK | 19/11/2026 | Automatisé (même exécution) |

Observations de campagne :

- **Panne de base côté consommateur** : les gestionnaires d'intégration de Notification (constaté) et de MedicalRecords (code relu) attrapent l'échec d'écriture, le journalisent en avertissement (`Failed to create notification for patient …`) et laissent le message être acquitté : aucune panne de base ne produit donc de retry ni de DLQ. Constaté en arrêtant PostgreSQL pendant le traitement d'un `patient.created` : message acquitté, aucune file de retry ni DLQ utilisée. Hors périmètre de l'itération 01 (« échecs non silencieux » : itération 02) ; le chemin de retry est prouvé par les tests automatisés.
- **Routing key des copies en DLQ** : la copie est publiée via l'exchange par défaut ; sa routing key est celle de la DLQ. La routing key d'origine se lit sur la liaison de la file principale (runbook mis à jour).
- **Redis** : `docker compose up -d` sous WSL échoue pour `healthy-redis` (port 6379 déjà pris par un autre conteneur du poste, `redis-extranet`) ; PostgreSQL, RabbitMQ et Keycloak sont démarrés, ce qui suffit à la campagne.

## Statut final de la campagne (20/11/2026)

| Catégorie | CT | Statut final |
| --- | --- | --- |
| Automatisés | 001, 002, 004, 005, 007, 008, 010 | OK (exécution locale du 19/11/2026, puis CI verte sur la PR #3) |
| Automatisé + manuel | 003 | Automatisé OK ; manuel partiel, réserve acceptée le 19/11/2026 |
| Manuel | 006 | **Non exécuté**, réserve acceptée le 19/11/2026 ; à rejouer avec un jeton d'authentification (hors itération 01) |
| Manuel | 009 | OK avec écart de mode opératoire (ligne d'outbox insérée en SQL), réserve acceptée le 19/11/2026 |

Non vérifié ici : le détail des tests exécutés par la CI (nombres par job, durée).
