# Iteration 00 - Groupe 1 (taches 1 a 7) - Revue 2

**Base** : `7751928` (diff relu : arbre de travail non commité, `git diff 7751928` + fichiers non suivis `Healthy.Shared/tests/Healthy.Shared.Testing/Eventually.cs` et `Healthy.Shared/tests/Healthy.Shared.Testing/Messaging/IntegrationEventPayload.cs`) · **Relecteur** : sous-agent relecteur · **Verdict** : Corrections requises

> Contre-revue de la revue 1 (`docs/realisation/revues/iteration-00-g1-revue-1.md`, REV-00-001 à REV-00-009). Revue réalisée le 19/11/2026. Seuls les points restants ou nouveaux sont détaillés ; les nouveaux constats sont numérotés à partir de REV-00-010.

## Synthese

Les corrections de la revue 1 sont, pour l'essentiel, réelles et vérifiables dans le code et les documents, pas seulement dans la note :

- le format JSON réel (1.8) et l'exchange figé côté producteurs (1.9) sont exacts au catalogue, au plan de travail et au README ;
- les nouveaux helpers de test sont propres ;
- le test au format producteur est bien rouge quand on retire `Skip` (vérifié par le relecteur) ;
- les statuts sont alignés ;
- les fins de ligne et l'encodage sont préservés.

L'itération n'est **pas encore clôturable**. Deux points majeurs subsistent, tous deux peu coûteux à corriger :

1. **REV-00-010** : la correction de REV-00-006 n'attend pas l'acquittement. Avec l'idempotence persistée, la ligne `ProcessedIntegrationMessages` est écrite par `TryClaim`, **avant** l'appel du gestionnaire. `Eventually.AssertAsync` est donc satisfait dès la première évaluation, et l'hôte est arrêté avant l'ack. Le test est moins robuste qu'avec l'ancien `Task.Delay(500)`. Le relecteur l'a démontré : avec une latence de 300 ms entre le signal du gestionnaire et l'ack, deux tests échouent (file non vide). L'erreur d'ordre venait de la revue 1 elle-même, qui décrivait « écrit la ligne puis acquitte ».
2. **REV-00-011** : le plan de l'itération 01 (Step 4b) place `IntegrationEventJson.Options` dans `Healthy.Shared.Infrastructure`. Or les 16 gestionnaires producteurs vivent dans les projets `*.Application`, qui ne référencent pas `Healthy.Shared.Infrastructure`. Suivre le plan imposerait une dépendance Application → Infrastructure, contraire à la règle 5.A.2 de l'itération 04.

**Conditions de clôture** :

- corriger REV-00-010 et REV-00-011 ;
- relancer la suite d'intégration sous WSL ;
- obtenir la validation du catalogue par l'utilisateur (déjà prévue par la décision de sortie).

Les points mineurs (REV-00-012 à REV-00-017) peuvent être traités dans le même lot ou consignés comme écartés.

Validations exécutées par le relecteur (19/11/2026) :

| Commande | Résultat |
| --- | --- |
| `dotnet build Healthy.Shared/Healthy.Shared.slnx` (Windows) | OK : 0 erreur, 5 avertissements (4 `NU1903` `Microsoft.OpenApi` 2.4.1 préexistants, 1 `MSB3101` transitoire de verrou de fichier `obj`) |
| `dotnet test Healthy.Shared/Healthy.Shared.slnx --filter "Category!=Integration"` (Windows) | OK (code de sortie 0) : 129 réussis (Domain 50, Application 16, Infrastructure 52, Web 11), 0 échec |
| Copie WSL `~/hs-it-rev2` (rsync sans `bin`/`obj`/`.git`), `dotnet test tests/Healthy.Shared.Infrastructure.IntegrationTests --filter "Category=Integration"` (Docker 28.5.2) | OK : 5 tests, 4 réussis, 1 ignoré (`Given_ProducerFormatPayload_…`), 0 échec |
| Même copie WSL, `Skip` retiré (copie hors dépôt) | `Given_ProducerFormatPayload_…` échoue sur `received.PatientId` (valeur `Guid.Empty`) : défaut 1.8 confirmé, test rouge pour la bonne raison |
| Même copie WSL, `RecordingHandler` modifié pour renvoyer `Task.Delay(300)` après `TrySetResult` (latence avant l'ack) | **2 échecs** : `Given_ConsumerHost_…` et `Given_SameContainers_…`, sur `GetQueueDepthAsync(names.Queue)` (message remis en file). Voir REV-00-010 |
| Tests unitaires des 7 services et de la Gateway | **Non relancés par le relecteur** : aucun fichier de service n'est modifié (`git diff --stat 7751928` ne touche que `Healthy.Shared/tests/`, `docs/`, `planning/` et `README.md`). La note déclare 683 + 129 = 812 au vert |

## Suivi des constats de la revue 1

| Constat | Statut | Preuve |
| --- | --- | --- |
| REV-00-001 (format camelCase / désérialisation par défaut) | **Levé** (documenté, correctif reporté à 01) | Le constat est documenté à quatre endroits : catalogue (`docs/events/catalogue-evenements.md:28-33` et `:213`), plan de travail (`docs/PLAN_DE_TRAVAIL.md:116` et `:126`, journal `:409`), plan 01 (`planning/iteration-01-messagerie-fiable.md:22`, `:34`, `:126`, `:146`, critère `:241`) et note (`iteration-00.md:116`). Le contenu est conforme au code : 16 gestionnaires avec `JsonNamingPolicy.CamelCase` (`git grep`) et `JsonSerializer.Deserialize(body, sub.EventType)` sans options (`RabbitMQIntegrationEventConsumerHost.cs:201`). Le report à 01 avec test rouge d'abord est pertinent (D5 : pas de correctif applicatif en 00). Réserve : l'emplacement prévu pour les options partagées est erroné (REV-00-011). |
| REV-00-002 (tests hors format et hors chemin de production) | **Levé** | `IntegrationEventPayload.Serialize` est identique aux producteurs (`new() { PropertyNamingPolicy = CamelCase }`). La publication passe par `PublishJsonAsync` (`SmokeTests.cs:103`). Le commentaire XML de `SmokeTests.cs:54-58` renvoie au défaut. Le test au format producteur est marqué `Skip` (`SmokeTests.cs:84`) et il est réellement rouge sans `Skip` (vérifié). Marquer `Skip` plutôt que d'asserter le comportement erroné est la bonne décision : la suite reste verte, et le test rouge de 01 est prêt à l'emploi. Effet de bord accepté : `PublishAsync<T>` n'est plus couvert en intégration (la revue 1 autorisait le remplacement). |
| REV-00-003 (exchange « surchargeable ») | **Levé** (documenté, correctif reporté à 03) | Le constat est documenté au catalogue (`:20`, `:214`, `:220`), dans `MessagingTestNames.cs:31-38`, au plan de travail (`:117`, `:127`), au plan 03 (`:25`, `:110`) et dans la note. **La justification du report à 03 tient** : les 6 tests de l'itération 01 (`iteration-01-messagerie-fiable.md:111-126`) vivent tous dans `Healthy.Shared.Infrastructure.IntegrationTests`. Ils pilotent `OutboxProcessorHostedService` et le consumer host sur `TestMessagingDbContext`, avec des lignes d'outbox écrites par le test, et aucun ne traverse un gestionnaire producteur de service. Réserves : traçabilité incomplète dans le plan 03 (REV-00-012). Par ailleurs, le Step 4b de 01 modifie déjà les 16 gestionnaires producteurs ; traiter 1.9 au même moment éviterait de reprendre ces fichiers en 03. Cette option est à arbitrer, mais ce n'est pas un défaut. |
| REV-00-004 (README contredit le catalogue) | **Levé** | `README.md:342-357` (8 événements « Consumed », Notification citée), `:359` (« Eight events… The other eight »), `:368` (ligne Notification), `:370` (renvoi au catalogue). Le compte est vérifié contre les 11 abonnements. Détail rédactionnel restant : REV-00-017. |
| REV-00-005 (inexactitudes du catalogue) | **Levé** | `:3` (règle 2, conforme à `planning/README.md:38`), `:58` (huit consommés, dont trois par plusieurs services), `:100` (`OccurredOn` : les 16 gestionnaires posent `OccurredOn = domainEvent.OccurredOn`), `:106` (`empty-<file>-<deliveryTag>`, conforme à `RabbitMQIntegrationEventConsumerHost.cs:251-252`), `:92` (renvoi 1.7), `:211-212` (1.6, 1.7). |
| REV-00-006 (attente fixe, double arrêt) | **Partiellement levé** | Le double arrêt est corrigé (`StopOnceAsync`, un seul `host.StopAsync`, `SmokeTests.cs:153-159`), et `Task.Delay(500)` est retiré. En revanche, l'attente active ne porte pas sur le bon événement : la condition est vraie avant l'ack, ce qui rend le test plus fragile qu'avant. Voir **REV-00-010**. |
| REV-00-007 (nettoyage) | **Levé** | `RabbitMqTestClient.cs:82` et `:85` ajoutent les helpers de suppression. Ils sont appelés dans les `finally` (`SmokeTests.cs:114-118` et `:182-188`), DLQ comprise, via `MessagingTestNames.cs:15`. La politique PostgreSQL est documentée (`PostgreSqlFixture.cs:34-37`). Laisser le nettoyage PostgreSQL à la durée de vie du conteneur est acceptable : les conteneurs sont éphémères (Ryuk), une base par scénario, et la reprise est conditionnée à l'activation de la réutilisation. Réserve mineure : REV-00-016. |
| REV-00-008 (statuts et trace) | **Levé** (réserve REV-00-013) | Les statuts sont identiques dans `planning/README.md:52` et `docs/realisation/README.md:46`, et cohérents avec la note (`:108`). La décision de sortie cite `7751928` et l'accord de l'utilisateur. Les cases sont cochées, sauf Task 3 step 2 (`/agents`) et le critère « relus », ce qui est justifié. La vérification des commandes est tracée (`iteration-00.md:36-45`). Une case est cependant cochée à tort (REV-00-013). |
| REV-00-009 (exécutions répétées) | **Levé** | `Given_SameContainers_When_ScenariosAreRunTwice_Then_BothRunsPassIndependently` (`SmokeTests.cs:69-76`) rejoue la publication et la consommation deux fois sur les mêmes conteneurs. Il est vert sous WSL (exécution du relecteur). Ce test hérite toutefois de la fragilité REV-00-010. |

## Points

### REV-00-010 — L'attente active ne garantit pas l'acquittement avant l'arrêt de l'hôte (test de consommation instable)

**Gravite** : Majeur
**Emplacement** : `Healthy.Shared/tests/Healthy.Shared.Infrastructure.IntegrationTests/SmokeTests.cs:173` (jusqu'à `:180`)
**Reference** : REV-00-006 (correction attendue 1) ; Task 6, step 3b et step 5 (« y compris en exécutions répétées ») ; harnais réutilisé par les itérations 01-02
**Constat** :

- **Ce que dit le commentaire** (l. 173-174) : le test attend que le consommateur ait « enregistré le message comme traité (il acquitte juste après) ». C'est inexact.
- **Écriture de la ligne** : l'idempotence est active par défaut (`IntegrationEventConsumerBuilder.cs:14`, `_useIdempotency = true`). `TryClaim` insère la ligne `ProcessedIntegrationMessages` **avant** l'appel du gestionnaire (`RabbitMQIntegrationEventConsumerHost.cs:168`, `ProcessedMessageStoreEfCore.cs:48-54`).
- **Après le gestionnaire** : viennent ensuite `MarkProcessed`, un nouvel aller-retour SQL qui finit en exception de clé dupliquée avalée (`RabbitMQIntegrationEventConsumerHost.cs:221`, `ProcessedMessageStoreEfCore.cs:91-104`), puis `BasicAckAsync` (`:223`).
- **Conséquence** : quand `probe.Received` est signalé, la condition de `Eventually.AssertAsync` (l. 176-177) est déjà vraie. `StopOnceAsync` (l. 178) ferme alors le canal pendant que l'ack est encore en route. Le message non acquitté retourne dans la file, et `GetQueueDepthAsync` (l. 180) renvoie 1.
- **Preuve** : sur une copie WSL, le relecteur a fait renvoyer `Task.Delay(300)` par `RecordingHandler` après `TrySetResult`. Avec cette latence de 300 ms avant l'ack, `Given_ConsumerHost_…` et `Given_SameContainers_…` échouent sur `GetQueueDepthAsync(names.Queue)`. L'ancien `Task.Delay(500)` aurait tenu dans ce cas.
- **Bilan** : la correction a dégradé la robustesse au lieu de l'améliorer. Le test passe aujourd'hui uniquement parce que l'ack suit de quelques millisecondes la réponse du gestionnaire. Il est fragile sur une CI chargée et le sera davantage en itération 01 (retry, DLQ).

**Correction attendue** :

1. Attendre un signal qui suit **l'acquittement**, et non l'écriture de la ligne. Solution recommandée : exposer le port de management dans `RabbitMqFixture` (`rabbitmq:3-management-alpine`, port 15672). Ajouter ensuite à `RabbitMqTestClient` (ou à un helper dédié) `GetQueueMessageCountsAsync(queue)`, qui lit `messages_ready` et `messages_unacknowledged` via `GET /api/queues/%2F/<file>`. Enfin, appeler `Eventually.AssertAsync(() => … messages_ready == 0 && messages_unacknowledged == 0, Timeout)` **avant** `StopOnceAsync`.
2. Une alternative moins coûteuse est acceptable, à condition de prouver qu'elle attend l'ack. Elle doit être documentée en XML français.
3. Corriger le commentaire des l. 173-174 : la ligne existe dès le claim, avant le gestionnaire.
4. Conserver la vérification de la ligne `ProcessedIntegrationMessages`, qui reste un critère du plan (Task 6, step 3b).
5. Consigner dans la note (REV-00-006 / REV-00-010) que l'ordre décrit par la revue 1 était erroné.

**Verification** :

- Sous WSL, la suite d'intégration est verte : 4 réussis, 1 ignoré.
- Sur une copie hors dépôt où `RecordingHandler` renvoie `Task.Delay(300)` (ou `Task.Delay(1000)`) après `TrySetResult`, `Given_ConsumerHost_…` et `Given_SameContainers_…` restent verts.
- `grep -n "il acquitte juste après" Healthy.Shared/tests/Healthy.Shared.Infrastructure.IntegrationTests/SmokeTests.cs` ne renvoie rien.

**Decision** : A corriger

### REV-00-011 — Plan 01, Step 4b : options JSON partagées placées dans `Healthy.Shared.Infrastructure`, inaccessible aux gestionnaires producteurs

**Gravite** : Majeur
**Emplacement** : `planning/iteration-01-messagerie-fiable.md:146` (aussi `:134-140` et `:148-153`)
**Reference** : REV-00-001 (correction attendue 4) ; `CLAUDE.md` « Structure d'un service » ; `planning/iteration-04-tests-architecture.md:54` (5.A.2 : Application ne dépend pas de `*.Infrastructure`) ; `docs/PLAN_DE_TRAVAIL.md:116`
**Constat** :

- **Emplacement prévu** : le Step 4b introduit `IntegrationEventJson.Options` « dans `Healthy.Shared.Infrastructure` » et l'utilise « dans les 16 gestionnaires producteurs ».
- **Dépendances réelles** : ces gestionnaires vivent dans les projets `Healthy.<S>.Application`. Ceux-ci ne référencent que `Healthy.Shared.Application`, `Healthy.Shared.Domain` et `Healthy.Shared.IntegrationEvents` (par exemple `Healthy.Appointment/src/Healthy.Appointment.Application/Healthy.Appointment.Application.csproj:4-7` ; même schéma dans les 6 services producteurs).
- **Conséquence** : suivre le plan impose soit d'ajouter une référence Application → Infrastructure, qui violerait la règle 5.A.2 vérifiée en itération 04, soit de dévier du plan en cours d'itération.
- **Task 5 incomplète** : son titre (l. 134, « 1.1, 1.2, 1.7 ») et sa liste **Files** (l. 136-140) n'incluent ni 1.8, ni le consumer host, ni les 16 gestionnaires.
- **Validation insuffisante** : le Step 5 (l. 148-153) ne relance que `Healthy.Shared.slnx`, alors que le Step 4b modifie 6 services.

**Correction attendue** :

1. Placer les options partagées dans `Healthy.Shared.IntegrationEvents`, référencé à la fois par les `*.Application` des services et (transitivement) par `Healthy.Shared.Infrastructure`. Par exemple `Healthy.Shared.IntegrationEvents/IntegrationEventJson.cs`.
2. Envisager `PropertyNameCaseInsensitive = true` côté lecture pour la période de transition, et consigner ce choix au plan.
3. Ajouter 1.8 au titre de la Task 5, et ajouter aux **Files** `RabbitMQIntegrationEventConsumerHost.cs` et `Healthy.*/src/*.Application/DomainEvents/Handlers/*.cs`.
4. Compléter le Step 5 avec `dotnet test Healthy.<S>/Healthy.<S>.slnx --filter "Category!=Integration"` pour les 6 services producteurs.

**Verification** :

- `grep -n "IntegrationEventJson" planning/iteration-01-messagerie-fiable.md` ne mentionne plus `Healthy.Shared.Infrastructure` comme emplacement.
- `grep -n "Task 5:" planning/iteration-01-messagerie-fiable.md` contient « 1.8 ».
- Le Step 5 cite les solutions des services.

**Decision** : A corriger

### REV-00-012 — Défaut 1.9 absent des critères d'acceptation de l'itération 03 et du tableau des itérations

**Gravite** : Mineur
**Emplacement** : `planning/iteration-03-autorisation-et-tests-api.md:138` (aussi `planning/README.md:55`)
**Reference** : REV-00-003 (correction attendue 4) ; `planning/README.md` règle 4 (critères testables) ; `docs/PLAN_DE_TRAVAIL.md:127`
**Constat** :

- **Où figure le défaut** : 1.9 figure au périmètre (l. 25) et au Step 1b (l. 110) du plan 03.
- **Où il manque** : il n'apparaît ni dans les critères d'acceptation (l. 138-143), ni dans l'objectif (l. 12-14), ni dans la colonne « Chantiers couverts » de `planning/README.md:55`, qui indique « 3, 5.B.2, 5.B.3 ».
- **Asymétrie** : le plan de travail porte un critère « défaut 1.9, itération 03 », mais l'itération 03 n'a aucune case à cocher pour ce défaut.
- **Comparaison** : le défaut 1.8 est, lui, tracé partout (objectif, critère, tableau des itérations « 1.1 à 1.8 »).

**Correction attendue** :

1. Ajouter aux critères de l'itération 03 : « Un gestionnaire producteur réel écrit dans l'outbox l'exchange configuré (défaut 1.9) ; les tests de services n'utilisent pas `healthy.exchange` ».
2. Mentionner 1.9 dans l'objectif.
3. Ajouter « 1.9 » à la colonne « Chantiers couverts » de `planning/README.md:55`.

**Verification** : `grep -n "1.9" planning/iteration-03-autorisation-et-tests-api.md planning/README.md` renvoie une ligne dans « Critères d'acceptation » et la ligne 03 du tableau.
**Decision** : A corriger

### REV-00-013 — Case Task 2, step 2 cochée alors que deux commandes de `CLAUDE.md` n'ont pas été exécutées

**Gravite** : Mineur
**Emplacement** : `planning/iteration-00-socle-pilotage-et-tests.md:105`
**Reference** : REV-00-008 (correction attendue 3) ; Task 2, step 2 (« chaque commande citée s'exécute ») ; `planning/README.md` règle 6
**Constat** : la case est cochée (`- [x]`), mais la note (`docs/realisation/implementation-notes/iteration-00.md:43-44`) indique que `docker compose up -d` n'a pas été démarré (seulement `docker compose config -q`) et que `dotnet ef database update` n'a pas été appliqué. Les écarts sont donc documentés dans la note, mais la case laisse croire à une vérification complète.
**Correction attendue** : choisir l'une des deux options.

- Exécuter les deux commandes (sous WSL pour `docker compose`) et consigner le résultat.
- Laisser la case cochée, mais ajouter sous l'étape une ligne « Écart : `docker compose up -d` et `dotnet ef database update` non exécutés, voir note Task 2 ».

**Verification** : `sed -n 105,107p planning/iteration-00-socle-pilotage-et-tests.md` montre l'écart. À défaut, la note contient le résultat d'exécution des deux commandes.
**Decision** : A corriger

### REV-00-014 — Plan 01, décision D3 : « 13 événements n'ont pas de consommateur » contredit le catalogue corrigé

**Gravite** : Mineur
**Emplacement** : `planning/iteration-01-messagerie-fiable.md:50`
**Reference** : REV-00-004 et REV-00-005 (propagation du décompte corrigé) ; CLAUDE.md « Fait foi »
**Constat** : la justification de D3 (`mandatory: false`) s'appuie sur « 13 événements » sans consommateur, qui serait le chiffre du README avant correction. Le catalogue (`docs/events/catalogue-evenements.md:58`) et le README (`README.md:359`) indiquent désormais **huit**. Le raisonnement reste valable, mais le chiffre est faux dans un plan qui sera exécuté tel quel.
**Correction attendue** : remplacer « 13 événements » par « 8 événements (catalogue §2.1) ».
**Verification** : `grep -n "13 événements" planning/` ne renvoie rien.
**Decision** : A corriger

### REV-00-015 — Raison du `Skip` rédigée en français

**Gravite** : Mineur
**Emplacement** : `Healthy.Shared/tests/Healthy.Shared.Infrastructure.IntegrationTests/SmokeTests.cs:84`
**Reference** : CLAUDE.md « Langue » (noms de code, messages de log et d'exception en anglais)
**Constat** : la chaîne `Skip` est un message d'exécution affiché par le runner (sortie `[SKIP]` observée sous WSL), au même titre qu'un message de log. Elle est en français, alors que le reste des messages d'exécution du harnais est en anglais (par exemple `Eventually.cs:24`). L'explication en français a déjà sa place dans le `<summary>` (l. 78-83).
**Correction attendue** : traduire la raison en anglais, par exemple `"Defect 1.8 (REV-00-001): consumer host cannot read producers' camelCase JSON. Enable at the start of iteration 01 (red test), then fix."`. Une autre option est de consigner dans la note la décision de traiter `Skip` comme de la documentation.
**Verification** : `grep -n "Skip = \"Défaut" …/SmokeTests.cs` ne renvoie rien, ou la note contient la décision.
**Decision** : A corriger

### REV-00-016 — Le nettoyage en `finally` peut masquer l'échec d'origine

**Gravite** : Mineur
**Emplacement** : `Healthy.Shared/tests/Healthy.Shared.Infrastructure.IntegrationTests/SmokeTests.cs:182` (aussi `:114`)
**Reference** : REV-00-007 ; robustesse du harnais (diagnostic des tests rouges de l'itération 01)
**Constat** :

- **Canal unique** : `RabbitMqTestClient` n'utilise qu'un canal (`RabbitMqTestClient.cs:13`). Une erreur AMQP de niveau canal ferme ce canal, par exemple un `QueueDeclarePassiveAsync` sur une file absente (code 404).
- **Effet sur le `finally`** : les appels `DeleteQueueAsync` / `DeleteExchangeAsync` lèvent alors `AlreadyClosedException`, qui remplace l'assertion ou l'exception d'origine dans le rapport de test.
- **Pourquoi c'est gênant** : l'itération 01 va justement écrire des tests rouges (par exemple 1.2, exchange inexistant) dont il faudra lire le motif d'échec (Step 6 : « rouges pour la bonne raison »).

**Correction attendue** : rendre le nettoyage non masquant, selon l'une des approches suivantes.

- Ajouter à `RabbitMqTestClient` une méthode `CleanupAsync(params string[] queues)` qui ouvre un canal dédié et avale (en le journalisant) toute erreur de suppression.
- Envelopper chaque suppression dans un `try/catch` documenté.

**Verification** : sur une copie hors dépôt, forcer un `GetQueueDepthAsync("absente")` dans le scénario. Le rapport de test doit montrer l'erreur 404 d'origine, et non une `AlreadyClosedException` du `finally`.
**Decision** : A corriger

### REV-00-017 — README : renvoi au catalogue imprécis et titre collé au paragraphe

**Gravite** : Mineur
**Emplacement** : `README.md:370`
**Reference** : REV-00-004 ; lisibilité du contrat qui fait foi
**Constat** :

- **Renvoi imprécis** : la phrase renvoie « routing keys, queues, subscriptions and known delivery limits » à la « section 5 » du catalogue. Or les clés de routage, les files et les abonnements sont en §2 ; seule la §5 traite des garanties et limites.
- **Mise en page** : la ligne 371 (`### Eventual consistency…`) suit immédiatement le paragraphe, sans ligne vide, contrairement au reste du fichier. Le rendu est correct en CommonMark, mais c'est incohérent.

**Correction attendue** : écrire « …is the event catalogue (routing and subscriptions: section 2; delivery guarantees and known limits: section 5) », puis insérer une ligne vide avant la ligne 371.
**Verification** : `sed -n 370,372p README.md` montre les deux sections et une ligne vide.
**Decision** : A corriger

## Points verifies sans remarque

- **Exactitude des nouveaux textes** :
  - **Catalogue §1** : l'exchange figé est conforme aux 16 littéraux `"healthy.exchange"` des gestionnaires (18 occurrences dans `src`, dont les 2 valeurs par défaut de `RabbitMQMessagePublisher.cs:40` et `RabbitMQIntegrationEventConsumerHost.cs:52`).
  - **Catalogue §1, format JSON** : la description est conforme au code (camelCase côté producteurs, options par défaut côté consumer host).
  - **Catalogue §5 (1.6 à 1.9)** : les lignes sont fidèles au plan de travail.
  - **README** : les 8 événements consommés et les 8 non consommés correspondent aux 11 abonnements.
  - **`PLAN_DE_TRAVAIL.md`** : les défauts 1.8 et 1.9, les deux critères et l'entrée de journal sont présents et exacts.
- **Plan 01** :
  - Le Step 5b (lever `Skip`, constater l'échec sur `Guid.Empty`) est exact : le relecteur l'a reproduit.
  - Le compte « 6 nouveaux tests » du Step 6 est cohérent : 5 nouveaux et 1 test réactivé.
  - Le critère d'acceptation 1.8 est présent (l. 241).
- **Plan 03, Step 1b** : il est cohérent avec le rôle de `ApiFactoryBase` (injection de l'exchange de `MessagingTestNames`). Le report de 1.9 à 03 est justifié (voir le suivi REV-00-003).
- **`IntegrationEventPayload`** :
  - options identiques à celles des producteurs ;
  - XML en français, nom de code en anglais ;
  - l'appel par groupe de méthodes `RunConsumptionScenarioAsync(IntegrationEventPayload.Serialize)` infère bien `T = PatientCreatedIntegrationEvent`.
- **`Eventually.AssertAsync`** :
  - attente bornée correcte : évaluation, puis échéance, puis pause ;
  - message d'exception en anglais, XML en français.
  - Le défaut relevé (REV-00-010) tient à la condition choisie par le test, pas au helper.
- **Suppression des ressources RabbitMQ** :
  - `DeleteQueueAsync` et `DeleteExchangeAsync` utilisent `ifUnused: false` et `ifEmpty: false`, et sont idempotentes sur RabbitMQ 3.x.
  - `MessagingTestNames.DeadLetterQueue` est cohérent avec le suffixe par défaut `.dlq`.
- **Conventions** :
  - les 5 tests sont nommés `Given_When_Then` ;
  - `[Trait("Category", "Integration")]` et `[Collection(IntegrationCollection.Name)]` sont posés au niveau de la classe ;
  - les noms sont uniques via `MessagingTestNames.Create()` à chaque scénario, y compris à chaque passage du test répété ;
  - aucun usage de `healthy.exchange` dans les tests (seule mention : le `<remarks>` documentaire de `MessagingTestNames.cs:35`) ;
  - XML et commentaires en français.
- **Non-régression** :
  - Aucun test n'est supprimé.
  - Les trois tests initiaux sont conservés : corps factorisés, publication via `PublishJsonAsync`, assertion relue en camelCase.
  - Le passage à 5 tests est consigné comme écart dans la note (`iteration-00.md:136`).
  - Aucun fichier `src/` ni aucun fichier de service n'est modifié.
- **Statuts** :
  - `planning/README.md:52`, `docs/realisation/README.md:46` et la décision de sortie de la note (`:108`) sont alignés.
  - Les critères cochés du plan 00 sont justifiés par les exécutions : la suite d'intégration est verte (avec le nombre de tests consigné comme écart), et les 129 tests Shared ont été vérifiés par le relecteur.
  - Les cases non cochées (`/agents`, « relus ») sont justifiées.
- **Fins de ligne et encodage** (comparaison octet par octet avec le blob `HEAD`) :
  - Les fichiers créés en `7751928` (tests, `planning/*.md`, `docs/*.md`) étaient en LF dans l'arbre de travail et le restent.
  - `README.md` était en CRLF (extraction `core.autocrlf=true`) et le reste (508 CR / 508 LF).
  - Aucun BOM n'est ajouté ni retiré.
  - Les deux nouveaux `.cs` sont en LF sans BOM, comme les autres fichiers du projet `Healthy.Shared.Testing`.
  - Les avertissements « LF will be replaced by CRLF » de `git diff` sont attendus avec `autocrlf=true` et préexistants.
