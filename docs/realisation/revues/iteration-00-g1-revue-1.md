# Iteration 00 - Groupe 1 (taches 1 a 7) - Revue 1

**Base** : `21f70db` (diff relu : commit `7751928`) · **Relecteur** : sous-agent relecteur · **Verdict** : Corrections requises

> Groupe unique : le commit `7751928` couvre les deux points d'arrêt du plan (tâches 1 à 4 et 5 à 7). Revue réalisée le 19/11/2026.

## Synthese

Les sept tâches du plan sont réalisées. Les livrables sont présents et compilent. Les écarts annoncés (méthode `MigrateAsync` statique, paquets ajoutés, troncature du nom de base) sont consignés dans la note. Le harnais est propre : collection xUnit unique, noms RabbitMQ uniques, base neuve par test, XML en français. Les 16 événements, les 11 abonnements, les champs et les clés de routage du catalogue correspondent au code.

L'itération ne peut **pas être close** en l'état, pour deux raisons :

- **Format JSON** : le catalogue indique un format qui ne correspond pas à la réalité. Les producteurs sérialisent en **camelCase**, alors que le consumer host désérialise avec les options par défaut, sensibles à la casse. Les événements consommés arrivent donc vides (`Guid.Empty`, chaînes vides). Ce défaut n'apparaît ni au catalogue, ni au plan de travail. Le test de fumée du consommateur le masque, car il publie en PascalCase.
- **Contrats divergents** : deux documents qui font foi se contredisent sur les consommateurs (README et catalogue). Le nom d'exchange est présenté comme « surchargeable », alors que les producteurs le codent en dur dans l'outbox.

Les corrections attendues portent sur la **documentation, le plan et les tests**. Aucun correctif applicatif n'est attendu en itération 00, conformément au périmètre et à D5.

Validations exécutées par le relecteur (Windows, 19/11/2026) :

| Commande | Résultat |
| --- | --- |
| `dotnet build Healthy.Shared/Healthy.Shared.slnx` | OK : 0 erreur, 4 avertissements `NU1903` (`Microsoft.OpenApi` 2.4.1, préexistants) |
| `dotnet test Healthy.Shared/Healthy.Shared.slnx --filter "Category!=Integration"` | OK (code de sortie 0) : 129 tests réussis (Domain 50, Application 16, Infrastructure 52, Web 11). Le projet IntegrationTests n'exécute aucun test, comme attendu. |
| `dotnet test ... --filter "Category=Integration"` | **Non vérifié par le relecteur** : Docker n'est pas disponible côté Windows. La note déclare 3/3 au vert sous WSL. |
| `git grep -n "AddSubscription<" -- "*/src/*.cs"` | 11 abonnements, tous présents au catalogue §2.2 |
| Contrôle de désérialisation (script `dotnet run`, hors dépôt) | `{"patientId":"…"}` désérialisé par `JsonSerializer.Deserialize(json, type)` donne `PatientId = 00000000-0000-0000-0000-000000000000` |

## Points

### REV-00-001 — Format réel des messages (camelCase) absent du catalogue ; défaut de désérialisation non répertorié

**Gravite** : Bloquant
**Emplacement** : `docs/events/catalogue-evenements.md:28`
**Reference** : Task 4 (steps 3 et 5) ; D5 (« le catalogue décrit l'existant ») ; CLAUDE.md « Fait foi » ; décision de sortie du plan (catalogue validé par l'utilisateur)
**Constat** :

- Le catalogue indique que les événements sont « sérialisés en JSON (`System.Text.Json`, options par défaut) ». C'est faux. Les 16 gestionnaires producteurs sérialisent avec `PropertyNamingPolicy = JsonNamingPolicy.CamelCase`. Exemples : `Healthy.Appointment/src/Healthy.Appointment.Application/DomainEvents/Handlers/AppointmentCancelledEventHandler.cs:15` et `:32`, puis le même schéma dans les 15 autres gestionnaires (`git grep -n "JsonNamingPolicy.CamelCase" -- "Healthy.*/src/*Application/DomainEvents/*.cs"`).
- L'outbox republie ce JSON tel quel (`Healthy.Shared/src/Healthy.Shared.Infrastructure/Outbox/OutboxProcessorHostedService.cs:68` vers `PublishJsonAsync`).
- Le consommateur désérialise sans options (`Healthy.Shared/src/Healthy.Shared.Infrastructure/Messaging/RabbitMQIntegrationEventConsumerHost.cs:201`), donc en tenant compte de la casse.

Résultat vérifié : tous les champs propres aux événements consommés (`PatientId`, `AppointmentId`, etc.) valent leur valeur par défaut chez Billing, MedicalRecords et Notification. Billing crée par exemple une facture brouillon liée à `AppointmentId = Guid.Empty`. Il y a altération silencieuse des données inter-services. Le défaut n'apparaît ni dans la §5 du catalogue, ni parmi les défauts 1.x de `docs/PLAN_DE_TRAVAIL.md`.

**Correction attendue** (documentation et plan, sans correctif applicatif en itération 00) :

1. **Catalogue §1, ligne 28** : remplacer la mention par le format réel.
   - Côté producteurs : corps JSON en camelCase (`JsonNamingPolicy.CamelCase`), écrit dans l'outbox par le gestionnaire de domaine.
   - Côté consommateur : désérialisation avec les options par défaut, sensibles à la casse.
2. **Catalogue §5** : ajouter une ligne pour cette limite. Indiquer l'identifiant, la conséquence (champs vides côté consommateur, effets métier erronés) et l'itération cible.
3. **`docs/PLAN_DE_TRAVAIL.md`, chantier 1** : ajouter le défaut, par exemple 1.8, avec son fichier et une correction proposée. Par exemple : options partagées `IntegrationEventJson.Options`, utilisées par les producteurs et par le consumer host.
4. **Plan de l'itération 01** : rattacher ce défaut au plan amendé, avec un test rouge de consommation d'un payload camelCase.
5. **Note de l'itération 00** : consigner le constat dans `docs/realisation/implementation-notes/iteration-00.md` (section Task 4 et « Limites restantes »).

**Verification** :

- `grep -n "camelCase\|CamelCase" docs/events/catalogue-evenements.md` renvoie au moins la §1 et la §5.
- `grep -n "1.8\|camelCase" docs/PLAN_DE_TRAVAIL.md` renvoie la nouvelle ligne.
- Le plan `planning/iteration-01-*.md` cite le défaut.
- La note de l'itération 00 mentionne le constat.

**Decision** : A corriger

### REV-00-002 — Les tests de fumée n'utilisent pas le format ni le chemin de publication de production

**Gravite** : Majeur
**Emplacement** : `Healthy.Shared/tests/Healthy.Shared.Infrastructure.IntegrationTests/SmokeTests.cs:103` (aussi `:40` et `:48`)
**Reference** : Task 6, step 3b (« prouve que le harnais pilote le consommateur, cible des défauts 1.3 à 1.5 ») ; objectif de l'itération (reproduire les défauts de messagerie des itérations 01-02)
**Constat** :

- Le test de consommation publie `JsonSerializer.Serialize(new PatientCreatedIntegrationEvent { … })` avec les options par défaut, donc en PascalCase (l. 103). Ce n'est pas ce que produisent les services (REV-00-001). Le test passe uniquement parce qu'il contourne le format réel. Il masque le défaut au lieu de le révéler.
- Le test de publication passe par `PublishAsync<T>` (l. 40), qui n'est pas utilisé en production. L'outbox utilise `PublishJsonAsync` (`OutboxProcessorHostedService.cs:68`).
- Les itérations 01-02 reprendront ce modèle tel quel.

**Correction attendue** :

1. Ajouter à `Healthy.Shared.Testing` un helper de sérialisation documenté comme « format producteur ». Par exemple `Messaging/IntegrationEventPayload.Serialize<T>(T evt)`, avec `JsonNamingPolicy.CamelCase`, identique aux gestionnaires producteurs.
2. Dans `SmokeTests.cs:103`, ajouter un commentaire XML ou inline en français. Il doit expliquer que le payload PascalCase est volontaire tant que REV-00-001 / 1.8 n'est pas corrigé, avec un renvoi au défaut.
3. Le premier test rouge de l'itération 01 utilisera le helper.
4. Publier via `PublishJsonAsync` dans le test de publication, ou ajouter cet appel au test, pour couvrir le chemin réel de l'outbox.

**Verification** :

- `grep -rn "CamelCase" Healthy.Shared/tests/Healthy.Shared.Testing` renvoie le helper.
- `grep -n "PublishJsonAsync" Healthy.Shared/tests/Healthy.Shared.Infrastructure.IntegrationTests/SmokeTests.cs` renvoie au moins une ligne.
- Le commentaire de la l. 103 cite le défaut.
- Sous WSL, `dotnet test … --filter "Category=Integration"` reste à 3/3.

**Decision** : A corriger

### REV-00-003 — Exchange présenté comme « surchargeable » alors que les producteurs codent `healthy.exchange` en dur ; limite d'isolation D7 non documentée

**Gravite** : Majeur
**Emplacement** : `docs/events/catalogue-evenements.md:20`
**Reference** : Task 4, step 1 ; D7 ; critère d'acceptation « Aucun test d'intégration n'utilise `healthy.exchange` »
**Constat** :

- **Catalogue** : il indique « Nom surchargeable par `RabbitMQ:ExchangeName` ».
- **Producteurs** : les 16 gestionnaires écrivent la valeur littérale `"healthy.exchange"` dans la ligne d'outbox (par exemple `Healthy.Appointment/src/Healthy.Appointment.Application/DomainEvents/Handlers/AppointmentCancelledEventHandler.cs:34`).
- **Processeur d'outbox** : il publie vers `message.Exchange` (`OutboxProcessorHostedService.cs:68`, puis `RabbitMQMessagePublisher.cs:277`).
- **Effet de `RabbitMQ:ExchangeName`** : la clé ne change que l'exchange déclaré par le publisher (`RabbitMQMessagePublisher.cs:40`, `:52`) et l'exchange auquel le consommateur lie ses files (`RabbitMQIntegrationEventConsumerHost.cs:52`, `:139`). Surcharger la clé casse donc le routage entre producteurs et consommateurs.

Pour le harnais, l'isolation D7 par `RabbitMQ:ExchangeName` (`Healthy.Shared/tests/Healthy.Shared.Testing/Messaging/MessagingTestNames.cs:36`) ne s'applique pas aux flux qui traversent un vrai gestionnaire de domaine. C'est le cas des tests de bout en bout outbox → consommateur (itération 01) et des tests de services (itération 03) : ils publieront sur `healthy.exchange`. Ni le remark de `MessagingTestNames` (l. 27-30) ni la note ne le signalent.

**Correction attendue** :

1. **Catalogue §1, ligne 20** : indiquer que l'exchange est figé à `healthy.exchange` côté producteurs (valeur écrite dans l'outbox) et que `RabbitMQ:ExchangeName` n'agit que sur la déclaration et la liaison.
2. **Catalogue §5** : ajouter cette limite.
3. **Harnais** : compléter le `<remarks>` de `MessagingTestNames.ToConfiguration` et les « Limites restantes » de la note. Les flux passant par un gestionnaire producteur réel ne sont pas isolés.
4. **Plan** : inscrire la correction dans l'itération 01 ou 03. Les producteurs doivent lire le nom configuré, faute de quoi le critère D7 n'est pas tenable.

**Verification** :

- `grep -n "ExchangeName" docs/events/catalogue-evenements.md` montre la formulation corrigée.
- `grep -n "healthy.exchange" Healthy.Shared/tests/Healthy.Shared.Testing/Messaging/MessagingTestNames.cs` renvoie le remark complété.
- La note et le plan de l'itération cible citent la limite.

**Decision** : A corriger

### REV-00-004 — README (qui fait foi) contredit le catalogue et le code sur les consommateurs

**Gravite** : Majeur
**Emplacement** : `README.md:346` (aussi `:347`, `:348`, `:352`, `:356`, `:359`)
**Reference** : CLAUDE.md « Fait foi : README.md et catalogue… Si le code diverge, corriger d'abord le contrat » ; Task 4
**Constat** :

- **README** : il déclare « Unconsumed » `appointment.created`, `appointment.confirmed`, `appointment.rescheduled`, `appointment.noshow` et `billing.invoice.created`. Il résume « Three events are consumed today » (l. 359) et ne mentionne jamais Notification comme consommateur.
- **Code et catalogue** : Notification consomme 8 routing keys (`Healthy.Notification/src/Healthy.Notification.Infrastructure/DependencyInjection.cs:44-51`), et le catalogue est juste sur ce point (§2.1, §2.2).

Les deux références qui font foi se contredisent, et la note de réalisation ne consigne pas la divergence.

**Correction attendue** :

1. Mettre à jour la table « Consumed vs unconsumed events » et le résumé du README (l. 338-359) avec Notification et les 8 événements consommés. Une autre option est de remplacer la table par un renvoi au catalogue.
2. Consigner la correction dans la note de l'itération 00 (Task 4).

**Verification** :

- `grep -n "Notification" README.md` renvoie des lignes dans la section « Consumed vs unconsumed events ».
- `grep -n "Three events are consumed" README.md` ne renvoie rien.
- La note mentionne la correction.

**Decision** : A corriger

### REV-00-005 — Inexactitudes factuelles et omissions dans le catalogue

**Gravite** : Mineur
**Emplacement** : `docs/events/catalogue-evenements.md:53`
**Reference** : Task 4 (steps 2, 3, 5) ; D5
**Constat** :

- **l. 53** : « Six événements sont consommés par plusieurs services » est faux. Trois le sont (`appointment.cancelled`, `appointment.completed`, `patient.created`). Huit événements sont consommés au total.
- **l. 3** : le texte cite la « règle 3 de planning/README.md », mais la règle visée est la règle 2 (`planning/README.md:38`).
- **l. 95** : `OccurredOn` est présenté comme la « date de construction de l'événement ». Les producteurs le remplacent par la date de l'événement de domaine (par exemple `AppointmentCancelledEventHandler.cs:29`).
- **l. 101** : le cas d'un corps vide est omis. L'identifiant vaut alors `empty-<file>-<deliveryTag>`, qui n'est pas stable (`RabbitMQIntegrationEventConsumerHost.cs:251-252`).
- **§5** : les défauts 1.6 (outbox non sûre en multi-instance : doublons de publication) et 1.7 (en-tête `traceparent` absent sans listener, ce qui touche directement la ligne 87 de l'enveloppe) ne sont pas cités. Ils concernent pourtant les garanties et l'enveloppe décrites.

**Correction attendue** :

1. Corriger les lignes 3, 53, 95 et 101.
2. Ajouter 1.6 et 1.7 à la §5, ou les mentionner sous « Limites complémentaires ».
3. Renvoyer vers 1.7 à la ligne 87.

**Verification** : relecture des lignes citées. `grep -n "1.6\|1.7" docs/events/catalogue-evenements.md` renvoie au moins deux lignes.
**Decision** : A corriger

### REV-00-006 — Test de consommation : attente fixe de 500 ms et double arrêt de l'hôte

**Gravite** : Mineur
**Emplacement** : `Healthy.Shared/tests/Healthy.Shared.Infrastructure.IntegrationTests/SmokeTests.cs:109`
**Reference** : Task 6, step 3b ; robustesse du harnais réutilisé par les itérations 01-02
**Constat** :

- **Attente fixe** : le test arrête l'hôte après un `Task.Delay(500)`. Or le consumer host écrit la ligne `ProcessedIntegrationMessages` puis acquitte (`RabbitMQIntegrationEventConsumerHost.cs:221-223`). Si l'écriture PostgreSQL dépasse 500 ms (CI chargée), le test échoue sans défaut réel.
- **Double arrêt** : `StopAsync` est appelé deux fois (l. 110 et l. 118). Ce n'est pas nuisible aujourd'hui (exceptions avalées), mais le code est trompeur.

**Correction attendue** :

1. Remplacer le délai fixe par une attente active bornée par `Timeout` : interroger `ProcessedIntegrationMessages` jusqu'à trouver la ligne.
2. Arrêter l'hôte une seule fois, par exemple avec un drapeau `stopped` ou en ne gardant que le `finally`.
3. Idéalement, factoriser l'attente active dans `Healthy.Shared.Testing`, par exemple `Eventually.AssertAsync(Func<Task<bool>>, TimeSpan)`, pour les itérations 01-02.

**Verification** :

- `grep -n "Task.Delay(500)" …/SmokeTests.cs` ne renvoie rien.
- `grep -c "StopAsync" …/SmokeTests.cs` renvoie 1.
- Les 3 tests passent sous WSL.

**Decision** : A corriger

### REV-00-007 — Aucun nettoyage des ressources créées sur le courtier et dans PostgreSQL

**Gravite** : Mineur
**Emplacement** : `Healthy.Shared/tests/Healthy.Shared.Testing/Messaging/RabbitMqTestClient.cs:36`
**Reference** : Task 5, step 4 ; D2 (conteneurs partagés par la collection)
**Constat** :

- **Côté courtier** : `DeclareBoundQueueAsync` déclare un exchange et une file durables, sans suppression automatique (l. 36-37). Le consumer host déclare aussi file, DLQ et liaisons durables. Aucun helper de suppression n'existe et aucun test ne nettoie.
- **Côté PostgreSQL** : les bases créées par `PostgreSqlFixture.CreateDatabaseAsync` (`PostgreSqlFixture.cs:45`) ne sont jamais supprimées.

L'isolation reste correcte grâce aux noms uniques et aux conteneurs éphémères. En revanche, les ressources s'accumuleront dans la collection à mesure que les itérations 01-02 ajouteront des tests, et elles survivraient si la réutilisation de conteneurs Testcontainers était activée.

**Correction attendue** :

1. Ajouter `DeleteQueueAsync(queue)` et `DeleteExchangeAsync(exchange)` à `RabbitMqTestClient`.
2. Les appeler dans les tests, y compris pour la DLQ `<file>.dlq`.
3. À défaut, documenter dans le XML de la fixture que le nettoyage repose sur la durée de vie du conteneur.

**Verification** : `grep -n "DeleteQueueAsync\|DeleteExchangeAsync" Healthy.Shared/tests/Healthy.Shared.Testing/Messaging/RabbitMqTestClient.cs` renvoie les helpers. À défaut, le XML de `RabbitMqFixture` mentionne la politique de nettoyage.
**Decision** : A corriger

### REV-00-008 — Statuts et trace incohérents

**Gravite** : Mineur
**Emplacement** : `planning/README.md:52`
**Reference** : Task 7 ; CLAUDE.md « Façon de travailler » (règles 1 et 4) ; `.claude/agents/implementeur.md:10`
**Constat** :

- **Statuts contradictoires** : `planning/README.md:52` indique « validation Docker et relecture en attente », et `docs/realisation/README.md:46` « tests d'intégration à exécuter avec Docker ». Or la note (`docs/realisation/implementation-notes/iteration-00.md:116`, `:126`) déclare les 3 tests au vert sous WSL.
- **Commit** : la décision de sortie de la note (l. 139) prévoit « revue du code (relecteur), puis commit », mais le commit `7751928` existe déjà, avant cette revue.
- **Cases du plan** : les 32 cases `- [ ]` du plan ne sont pas cochées, contrairement à la règle de l'agent implémenteur.
- **Task 2, step 2** : la vérification de chaque commande de `CLAUDE.md` n'est pas tracée.

**Correction attendue** :

1. Aligner les deux statuts sur l'état réel (« tests d'intégration verts sous WSL ; revue en cours »).
2. Mettre à jour la décision de sortie de la note en mentionnant le commit `7751928` et l'accord de l'utilisateur qui l'a autorisé.
3. Cocher les étapes réalisées dans le plan.
4. Ajouter à la note le résultat de la vérification des commandes de `CLAUDE.md`.

**Verification** :

- `grep -n "en attente" planning/README.md docs/realisation/README.md` ne renvoie plus de statut contradictoire pour 00.
- `grep -c "^- \[x\]" planning/iteration-00-socle-pilotage-et-tests.md` renvoie un nombre supérieur à 0.
- La note cite `7751928`.

**Decision** : A corriger

### REV-00-009 — Critère « exécutions répétées sans redémarrer les conteneurs » non vérifié tel que formulé

**Gravite** : Mineur
**Emplacement** : `docs/realisation/implementation-notes/iteration-00.md:131`
**Reference** : Task 6, step 5 (« y compris en exécutions répétées sans redémarrer les conteneurs ») ; `planning/README.md` règle 6
**Constat** : la note reconnaît honnêtement que la répétition a été vérifiée avec des conteneurs neufs à chaque lancement. Ce n'est pas le cas visé par le plan : réexécuter un scénario sur un courtier et une base déjà utilisés, pour prouver l'isolation D7. L'écart est documenté, mais il n'a fait l'objet d'aucune décision.
**Correction attendue** : choisir l'une des deux options.

- Prouver l'isolation sur les mêmes conteneurs, par exemple avec une seconde classe de test de la collection qui rejoue les scénarios publication et consommation, ou en exécutant chaque scénario deux fois dans le même test.
- Consigner dans la note une décision explicite qui reformule le critère, acceptée par l'utilisateur.

**Verification** : la note contient soit le résultat d'une exécution montrant deux passages des scénarios dans une même collection, soit une ligne « Décision » datée qui reformule le critère.
**Decision** : A corriger

## Points verifies sans remarque

- **Task 1** :
  - `docs/realisation/README.md` contient l'objectif, la structure, les références, les règles 1 à 8 (règle 1 adaptée au Swagger et aux tests d'API), la section « Iteration 00 » et le statut.
  - La note donne la base `21f70db` et les décisions D1-D7.
- **Task 2** :
  - `CLAUDE.md` fait 46 lignes (moins de 80) et contient toutes les sections demandées.
  - Il couvre la langue, le format de commit en anglais (Conventional Commits), l'intégration (`Trait`, `Collection`, `MessagingTestNames`, jamais `healthy.exchange`) et la procédure WSL.
  - Le commit `7751928` respecte le format (corps « Iteration 00 (tasks 1 to 7) »).
- **Task 3** :
  - `.claude/agents/implementeur.md` et `.claude/agents/relecteur.md` sont présents, avec les chemins `docs/realisation/` et les commandes .NET et npm.
  - La vérification `/agents` n'est pas faite, mais elle est consignée comme limite.
- **Task 4, contenu du catalogue** :
  - Les 16 événements, leurs champs et leurs types correspondent un à un aux classes de `Healthy.Shared/src/Healthy.Shared.IntegrationEvents/`.
  - Les 16 clés de routage et gestionnaires producteurs correspondent aux appels `EnqueueAsync` des services.
  - Les 11 abonnements (files, clés, gestionnaires) correspondent ; le magasin EF Core n'est utilisé que par Billing (`Healthy.Billing/src/Healthy.Billing.Infrastructure/DependencyInjection.cs:58`).
  - La topologie `healthy.dlx` / `<file>.dlq` / `x-dead-letter-*` est conforme à `RabbitMQIntegrationEventConsumerHost.cs:106-139`.
  - Les propriétés AMQP sont conformes à `RabbitMQMessagePublisher.cs:257-263`.
  - La TTL de 24 h est conforme à `ProcessedMessageStoreEfCore.cs:13`.
  - Les défauts 1.1 à 1.5 sont cités et fidèles au plan de travail.
- **Outbox** : aucun gestionnaire de domaine n'injecte `IMessagePublisher`. Seules les inscriptions DI y font référence, et tous les producteurs passent par `IOutboxWriter`.
- **Task 5** :
  - Le projet `Healthy.Shared.Testing` est en net10.0, avec `IsPackable=false` et `IsTestProject=false`, et les versions demandées (Testcontainers 4.17.0, RabbitMQ.Client 7.2.1, Npgsql EF 10.0.1). Les versions d'EF Core sont alignées sur `Healthy.Shared.Infrastructure` (10.0.6).
  - Les images sont identiques à `docker-compose.yml`.
  - `CreateDatabaseAsync` respecte la limite de 63 caractères.
  - `MigrateAsync<TContext>` compile, est documenté et est compatible avec les DbContext des services (constructeur `DbContextOptions<T>` seul, migrations dans l'assembly du contexte). Son passage en méthode statique est consigné.
  - `MessagingTestNames` produit des noms uniques ; `ConnectionStrings:DefaultConnection` est cohérent avec les services.
- **Task 6** :
  - Les 3 tests sont présents, nommés `Given_When_Then`, avec xUnit et Shouldly.
  - `[Trait("Category", "Integration")]` et `[Collection("Integration")]` sont posés au niveau de la classe.
  - `IntegrationCollection` partage les deux fixtures (D2).
  - `TestMessagingDbContext` implémente `IHasOutbox` et `IProcessedMessageStoreDbContext`.
  - Aucun test n'utilise `healthy.exchange` ni un nom de file fixe ; le DLX partagé est documenté.
  - L'assertion « file vide » après `StopAsync` est probante.
- **Task 7** : la ligne 5.B.1 est marquée « 🟡 partiel » (D6), et les « Limites restantes » sont renseignées.
- **Non-régression** : aucun test existant n'est modifié ni supprimé (le diff ne touche que de nouveaux fichiers sous `Healthy.Shared/tests/`, de la documentation et `Healthy.Shared.slnx`). Aucun fichier de service n'est modifié, ce qui justifie de ne pas relancer les 812 tests unitaires.
- **Langue** : le XML, les commentaires et la documentation sont en français ; les noms de code sont en anglais.
- **Réutilisabilité** : les fixtures et le client vivent dans une bibliothèque distincte, utilisable par les services en itération 03. Chaque assembly de test devra redéfinir sa `CollectionDefinition`, ce qu'impose xUnit.
