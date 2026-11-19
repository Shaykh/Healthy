# Iteration 00 - Notes de realisation

Mise en place des règles de travail, du catalogue d'événements et d'un harnais de tests d'intégration (PostgreSQL + RabbitMQ en conteneurs), sans modifier le comportement applicatif.

## Decisions initiales

**Référence de base** : `21f70dbd4fa9b41ded2f235cb77d39b5cc20bd65` (branche `chore/mise_a_niveau`). Elle délimite le diff à relire.

| ID | Décision | Justification |
| --- | --- | --- |
| D1 | Testcontainers plutôt qu'un `docker compose` partagé | Isolation par exécution, aucun état résiduel, utilisable en CI sans orchestration externe |
| D2 | Une fixture par collection xUnit (`ICollectionFixture`) | Un conteneur par test coûte de 3 à 10 s |
| D3 | `[Trait("Category", "Integration")]` sur les tests d'intégration | Boucle rapide sans Docker : `--filter "Category!=Integration"` |
| D4 | Images identiques au `docker-compose.yml` (`postgres:16-alpine`, `rabbitmq:3-management-alpine`) | Parité dev / test |
| D5 | Le catalogue décrit l'existant ; les évolutions y sont ajoutées par l'itération qui les réalise | Le contrat reflète la réalité à chaque instant |
| D6 | `PostgreSqlFixture.MigrateAsync<TContext>()` livré mais non appelé ; schéma des tests Shared par `EnsureCreatedAsync()` | API stable avant l'itération 03 ; 5.B.1 reste « partiel » |
| D7 | Isolation RabbitMQ par test : exchange, file et clé de routage uniques | Le broker est partagé par la collection |

## Validations attendues

```powershell
dotnet build Healthy.Shared/Healthy.Shared.slnx
dotnet test Healthy.Shared/Healthy.Shared.slnx --filter "Category!=Integration"
dotnet test Healthy.Shared/Healthy.Shared.slnx --filter "Category=Integration"   # Docker requis
git grep -n "AddSubscription<" -- "*/src/*.cs"
```

## Avancement Task 1

Livré : `docs/realisation/README.md` (structure, références, règles 1 à 8 adaptées, statut) et cette note.

## Avancement Task 2

Livré : `CLAUDE.md` à la racine.

Vérification des commandes citées (Task 2, step 2, ajoutée par la revue 1, REV-00-008) :

| Commande de `CLAUDE.md` | Vérification |
| --- | --- |
| `dotnet build Healthy.Shared/Healthy.Shared.slnx` | Exécutée : 0 erreur |
| `dotnet test Healthy.<Service>/... --filter "Category!=Integration"` | Exécutée sur Shared, puis sur les services (voir « Revue 1 », non-régression) |
| `dotnet test ... --filter "Category=Integration"` | Exécutée sous WSL (Docker absent côté Windows) |
| `docker compose up -d` | Fichier validé par `docker compose config -q` sous WSL ; démarrage non exécuté (revue 2, REV-00-013) : l'hôte Docker WSL est partagé avec d'autres projets (conteneurs existants, ports fixes 5432, 5672, 6379, 8080 du `docker-compose.yml`, image Keycloak à télécharger), ce qui n'est pas non destructif. À jouer sur un poste dédié ; Testcontainers n'en dépend pas |
| `dotnet ef database update ...` | Outil présent (`dotnet ef` 10.0.12) ; migration non appliquée (aucune base locale démarrée, dépend de la ligne précédente) ; la case Task 2 step 2 du plan 00 est donc **décochée** avec un écart écrit (REV-00-013) |
| Liens (`docs/RUNBOOKS.md`, `planning/README.md`, etc.) | Fichiers présents |

## Avancement Task 3

Livré : `.claude/agents/implementeur.md` et `.claude/agents/relecteur.md`.

## Avancement Task 4

Livré : `docs/events/catalogue-evenements.md`. Les 16 événements et les 11 abonnements (Notification 8, Billing 2, MedicalRecords 1) correspondent à `git grep -n "AddSubscription<" -- "*/src/*.cs"`.

Corrections après la revue 1 : voir la section « Revue 1 (REV-00-001 à REV-00-009) ». Le README (qui fait foi) déclarait « Unconsumed » cinq événements consommés par Notification et ne citait pas Notification : table « Consumed vs unconsumed events » et « Event consumers » corrigées (REV-00-004).

Constats consignés au catalogue, non prévus au plan : Notification (8 abonnements) et MedicalRecords (1) utilisent le magasin d'idempotence **en mémoire** ; seul Billing utilise `ProcessedMessageStoreEfCore`. Cela alimente l'itération 02.

## Avancement Task 5

Livré : `Healthy.Shared/tests/Healthy.Shared.Testing/` (net10.0, `IsTestProject=false`) : `PostgreSqlFixture` (`CreateDatabaseAsync`, `MigrateAsync<TContext>` statique et non appelé, D6), `RabbitMqFixture`, `RabbitMqTestClient`, `MessagingTestNames` (D7). Ajouté à `Healthy.Shared.slnx`. Build : 0 erreur.

Écarts mineurs au plan :

- `MigrateAsync<TContext>` est **statique** (il n'utilise pas l'état de la fixture) ; l'appel reste `PostgreSqlFixture.MigrateAsync<TContext>(cs, factory)`.
- `Microsoft.EntityFrameworkCore` 10.0.6 et `Microsoft.Extensions.Configuration` 10.0.6 ajoutés au projet (nécessaires à `MigrateAsync` et à `ToConfiguration`).
- `CreateDatabaseAsync` tronque le préfixe à 30 caractères pour respecter la limite PostgreSQL de 63.

## Avancement Task 6

Livré : `Healthy.Shared/tests/Healthy.Shared.Infrastructure.IntegrationTests/` : `IntegrationCollection`, `TestMessagingDbContext`, `SmokeTests` (3 tests, `Category=Integration`, collection `Integration`). Ajouté à `Healthy.Shared.slnx`.

Dans le test de consommation, l'hôte n'est arrêté qu'après un signal d'acquittement côté courtier (API de management, voir REV-00-010) ; la file vide et la ligne `ProcessedIntegrationMessages` sont vérifiées **après** `StopAsync` : un message non acquitté retournerait dans la file à la fermeture du canal, ce qui rend l'assertion « file vide » probante.

## Validations exécutées (19/11/2026)

| Commande | Résultat |
| --- | --- |
| `dotnet build Healthy.Shared/Healthy.Shared.slnx` | OK, 0 erreur (4 avertissements `NU1903` préexistants : `Microsoft.OpenApi` 2.4.1) |
| `dotnet test Healthy.Shared/Healthy.Shared.slnx --filter "Category!=Integration"` | OK : 129 tests (Domain 50, Application 16, Infrastructure 52, Web 11) |
| `dotnet test Healthy.Shared/Healthy.Shared.slnx --filter "Category=Integration"` (Windows) | Non exécutable : Docker absent côté Windows (`Failed to connect to Docker endpoint at 'npipe://./pipe/docker_engine'`) |
| Même test exécuté sous **WSL** (Ubuntu, Docker 28.5.2, .NET SDK 10.0.115), sur une copie de `Healthy.Shared` dans `~/hs-it` | **OK : 3 tests sur 3**, puis 2 exécutions répétées également vertes (2 s chacune) ; conteneurs nettoyés par Ryuk |
| `git grep -n "AddSubscription<" -- "*/src/*.cs"` | 11 abonnements (hors définition du builder), tous présents au catalogue |

Les 812 tests unitaires de l'ensemble des services n'ont pas été relancés : aucun fichier de service n'a été modifié.

## Etat constate

- Documents de pilotage livrés : `CLAUDE.md` (46 lignes), sous-agents `implementeur` et `relecteur`, `docs/realisation/`, catalogue de 16 événements et 11 abonnements.
- Harnais livré et compilé : fixtures, client de test, noms uniques, 3 tests de fumée.
- Comportement applicatif inchangé ; aucun test existant modifié.
- Les 3 tests d'intégration passent sous WSL contre de vrais conteneurs PostgreSQL et RabbitMQ, y compris en exécutions répétées. Le consumer host est donc bien piloté par le harnais, avec idempotence persistée.

## Limites restantes

- Les tests d'intégration ne s'exécutent pas depuis Windows (Docker absent) : ils tournent sous WSL, sur une copie du dépôt (`rsync` hors `bin`/`obj`) pour ne pas mélanger les sorties de build Linux et Windows. À reprendre en CI (itération 06).
- « Exécutions répétées » : voir REV-00-009 (test rejouant les scénarios deux fois sur les mêmes conteneurs, dans la même collection).
- Vérification que les deux agents apparaissent dans la liste de Claude Code (Task 3, step 2) non effectuée : à faire en session interactive (`/agents`).
- `MigrateAsync<TContext>()` jamais exercé (premier appel à l'itération 03) ; 5.B.1 reste « partiel » (D6).
- DLX `healthy.dlx` partagé (constante du consumer host).
- **Défaut 1.8 (REV-00-001)** : format JSON incompatible entre producteurs (camelCase) et consumer host (options par défaut) ; événements consommés vides. Non corrigé en itération 00 (aucun correctif applicatif, D5). Documenté au catalogue (§1, §5), au plan de travail (1.8) et rattaché à l'itération 01, qui commence par un test rouge. Les tests actifs de consommation publient volontairement en PascalCase ; le test au format producteur est ignoré (`Skip`).
- **Défaut 1.9 (REV-00-003)** : exchange `healthy.exchange` codé en dur dans les 16 gestionnaires producteurs ; `RabbitMQ:ExchangeName` n'agit que sur la déclaration et la liaison. L'isolation D7 ne couvre donc pas les flux qui traversent un vrai gestionnaire producteur (bout en bout outbox, tests de services). Documenté au catalogue, à `MessagingTestNames` et au plan de travail (1.9) ; correction rattachée à l'itération 01 (décision utilisateur après la revue 2, voir « Revue 2 »).
- Les bases PostgreSQL créées par `CreateDatabaseAsync` ne sont pas supprimées (nettoyage par la durée de vie du conteneur, documenté dans la fixture).
- Catalogue d'événements **validé par l'utilisateur le 19/11/2026** (condition de la décision de sortie), dans sa version issue des revues 1 et 2.

## Decision de sortie

**Itération 00 close le 19/11/2026.** Critères d'acceptation remplis et catalogue d'événements validé par l'utilisateur (condition de sortie du plan). Commits : `7751928` (tâches 1 à 7, créé avant la revue à la demande de l'utilisateur, ce qui déroge à l'ordre « revue puis commit » prévu initialement) et `a30780f` (corrections des revues 1 et 2, REV-00-001 à REV-00-017, relues par l'utilisateur). Tests d'intégration verts sous WSL (4 réussis, 1 ignoré au titre du défaut 1.8).

Écarts acceptés à la clôture, non bloquants :

- Task 3 step 2 (`/agents`) non vérifiée : nécessite une session interactive ;
- Task 2 step 2 : `docker compose up -d` et `dotnet ef database update` non exécutés (hôte Docker WSL partagé, ports fixes) ;
- défauts 1.8 et 1.9 documentés et reportés à l'itération 01.

L'itération 01 peut démarrer : elle dispose du harnais pour écrire ses tests rouges.

## Revue 1 (REV-00-001 à REV-00-009)

Document : `docs/realisation/revues/iteration-00-g1-revue-1.md` (verdict initial « Corrections requises »). Périmètre : documentation, plan et harnais de tests ; **aucun correctif applicatif** (ni `RabbitMQIntegrationEventConsumerHost`, ni gestionnaires producteurs).

| Point | Traitement |
| --- | --- |
| REV-00-001 | **Documenté, correctif reporté à l'itération 01.** Catalogue §1 (format réel : producteurs camelCase, consommateur options par défaut) et §5 (défaut 1.8) ; `docs/PLAN_DE_TRAVAIL.md` chantier 1 (nouveau défaut 1.8, option `IntegrationEventJson.Options`, journal des décisions) ; `README.md` (renvoi au catalogue §5) ; `planning/iteration-01-messagerie-fiable.md` (périmètre, Step 4b, Step 5b « test rouge d'abord », critère d'acceptation). Justification : un correctif applicatif est hors périmètre de l'itération 00 (D5, « le catalogue décrit l'existant »). Défaut reproduit en conditions réelles (voir REV-00-002). |
| REV-00-002 | **Corrigé.** `Healthy.Shared.Testing/Messaging/IntegrationEventPayload.Serialize<T>` (format producteur, camelCase). Le test de publication passe par `PublishJsonAsync` (chemin de l'outbox) avec ce payload et relit `patientId` en camelCase. Les scénarios sont factorisés en méthodes privées. Un nouveau test `Given_ProducerFormatPayload_When_ConsumerHostReceivesIt_Then_HandlerGetsPopulatedEvent` publie au format producteur ; **décision : `[Fact(Skip = ...)]`** avec renvoi au défaut 1.8 et à l'itération 01, plutôt que de laisser la suite d'intégration rouge ou d'asserter le comportement erroné. Le test de consommation actif conserve le PascalCase, avec un commentaire XML en français expliquant que c'est volontaire. Le test ignoré a été exécuté une fois sans `Skip` (copie WSL) : il échoue bien avec `received.PatientId` = `00000000-0000-0000-0000-000000000000`, ce qui confirme le défaut ; il sera le premier test rouge de l'itération 01. |
| REV-00-003 | **Documenté, correctif reporté d'abord à l'itération 03, puis ramené à l'itération 01 (voir « Revue 2 », décision 1.9).** Catalogue §1 (exchange figé côté producteurs, rôle réel de `RabbitMQ:ExchangeName`) et §5 (défaut 1.9) ; `<remarks>` de `MessagingTestNames.ToConfiguration` complété ; plan de travail (1.9) ; `planning/iteration-03-autorisation-et-tests-api.md` Task 5, Step 1b (test rouge puis lecture du nom configuré par les producteurs) ; « Limites restantes » ci-dessus. Justification : la revue demande l'itération 01 ou 03 ; 03 est retenue car ce sont les tests de services qui traversent les gestionnaires producteurs. Les tests de l'itération 01 écrivent eux-mêmes leurs lignes d'outbox avec l'exchange unique et ne sont pas bloqués. |
| REV-00-004 | **Corrigé.** `README.md` : table « Consumed vs unconsumed events » (huit événements consommés, Notification citée), résumé (« Eight events are consumed… »), table « Event consumers » (ligne Notification), renvoi au catalogue. |
| REV-00-005 | **Corrigé.** Catalogue : règle 2 (ligne 3) ; « huit consommés, dont trois par plusieurs services » ; `OccurredOn` remplacé par la date de l'événement de domaine ; cas du corps vide (`empty-<file>-<deliveryTag>`, non stable) ; défauts 1.6 et 1.7 ajoutés au §5 et renvoi vers 1.7 dans l'enveloppe (`traceparent`). |
| REV-00-006 | **Corrigé en revue 1, puis repris par REV-00-010 (revue 2).** Erreur de la revue 1 : elle décrivait l'attente comme « écrit la ligne puis acquitte » ; en réalité `TryClaim` écrit la ligne AVANT le gestionnaire et l'ack vient après, donc l'attente sur la ligne ne garantissait pas l'acquittement (voir REV-00-010). Résumé initial : Attente active bornée : nouveau helper `Healthy.Shared.Testing/Eventually.AssertAsync(Func<Task<bool>>, TimeSpan)`, utilisé pour attendre la ligne `ProcessedIntegrationMessages` ; plus de `Task.Delay(500)`. Arrêt unique de l'hôte (`StopOnceAsync`, un seul appel à `StopAsync`). |
| REV-00-007 | **Corrigé côté courtier.** `RabbitMqTestClient.DeleteQueueAsync` et `DeleteExchangeAsync` ; appelés en fin de scénario, y compris pour la DLQ (`MessagingTestNames.DeadLetterQueue`). Côté PostgreSQL : nettoyage non implémenté, décision documentée dans le XML de `PostgreSqlFixture.CreateDatabaseAsync` (repose sur la durée de vie du conteneur ; à reprendre si la réutilisation des conteneurs est activée). |
| REV-00-008 | **Corrigé (statuts alignés sur la réalité, revue non déclarée close).** `planning/README.md` et `docs/realisation/README.md` : « implémentée ; revue 1 faite, corrections appliquées ; tests d'intégration verts sous WSL ; en attente de relecture, validation du catalogue et commit ». Décision de sortie mise à jour (commit `7751928` antérieur à la revue). Cases du plan `planning/iteration-00-socle-pilotage-et-tests.md` cochées ; restent non cochés Task 3 step 2 (`/agents`, session interactive) et le critère « documents relus » (relecture utilisateur) ; le critère « 812 tests au vert » est coché après exécution (voir validations). Vérification des commandes de `CLAUDE.md` tracée à la Task 2. |
| REV-00-009 | **Corrigé (première option).** Test `Given_SameContainers_When_ScenariosAreRunTwice_Then_BothRunsPassIndependently` : rejoue deux fois les scénarios de publication et de consommation, dans la même collection, sur les mêmes conteneurs (sans redémarrage), avec noms uniques et nettoyage. Résultat : voir les validations ci-dessous. |

### Validations après corrections

| Commande | Résultat |
| --- | --- |
| `dotnet build Healthy.Shared/Healthy.Shared.slnx` | OK : 0 erreur (4 avertissements `NU1903` préexistants) |
| `dotnet test Healthy.Shared/Healthy.Shared.slnx --filter "Category!=Integration"` | OK : 129 tests (Domain 50, Application 16, Infrastructure 52, Web 11) |
| `dotnet test Healthy.<Service>/... --filter "Category!=Integration"` sur les 7 services et la Gateway | OK : 683 tests, 0 échec ; avec les 129 de Shared, **812 tests unitaires au vert** |
| Tests d'intégration sous WSL (copie `~/hs-it`, `dotnet test tests/Healthy.Shared.Infrastructure.IntegrationTests --filter "Category=Integration"`) | **OK : 4 réussis, 1 ignoré (le test au format producteur, défaut 1.8), 0 échec.** Le test des deux passages sur les mêmes conteneurs passe (REV-00-009). Non exécutables depuis Windows (Docker absent) |
| Test ignoré exécuté sans `Skip` (copie WSL, hors dépôt) | Échec attendu : `received.PatientId` vaut `00000000-0000-0000-0000-000000000000` |

Écarts au plan : la suite d'intégration compte désormais 5 tests (3 initiaux, un test de double exécution, un test ignoré) au lieu de 3. Aucun test existant n'est supprimé ni affaibli ; les trois tests initiaux sont conservés (leurs corps ont été factorisés en méthodes privées et complétés : `PublishJsonAsync`, attente active, nettoyage).

## Revue 2 (REV-00-010 à REV-00-017)

Document : `docs/realisation/revues/iteration-00-g1-revue-2.md` (verdict initial « Corrections requises »). Statut : **revue 2 faite, corrections appliquées, en attente de relecture** ; l'itération n'est pas déclarée close. Aucun correctif applicatif : seuls le harnais de tests, les plans et les documents sont modifiés.

### Décision de l'utilisateur : défaut 1.9 traité en itération 01

Le défaut 1.9 (exchange `healthy.exchange` codé en dur dans les 16 gestionnaires producteurs) est rattaché à l'**itération 01** et non plus à la 03, car l'itération 01 modifie déjà les 16 gestionnaires pour le défaut 1.8 (REV-00-001) : les reprendre en 03 serait un second passage sur les mêmes fichiers. Mis à jour : `planning/iteration-01-messagerie-fiable.md` (objectif « 1.1 à 1.9 », périmètre, Task 3 step 3b, Task 4 step 5c « test rouge d'abord », Task 5 step 4c, fichiers, relance des tests des 6 services producteurs, Task 8, critère d'acceptation) ; `planning/iteration-03-autorisation-et-tests-api.md` (Step 1b et puce du périmètre retirés, remplacés par un renvoi et une dépendance non bloquante) ; `planning/README.md` (« 1.1 à 1.9 » et objectif de l'itération 01) ; `docs/events/catalogue-evenements.md` (§5, ligne 1.9 rattachée à 01 ; limite complémentaire) ; `docs/PLAN_DE_TRAVAIL.md` (ligne 1.9, critère, entrée distincte au journal des décisions) ; `MessagingTestNames.cs` (`<remarks>`) ; section « Limites restantes » ci-dessus.

| Point | Traitement |
| --- | --- |
| REV-00-010 | **Corrigé.** L'hôte n'est plus arrêté sur la foi du signal du gestionnaire ni de la ligne `ProcessedIntegrationMessages` (écrite par `TryClaim` avant le gestionnaire ; l'ack vient après). Le test attend désormais un signal du courtier : `RabbitMqManagementClient.WaitForAcknowledgementAsync` lit `GET /api/queues/%2F/<file>` et exige `message_stats.ack >= 1`, `messages_ready == 0` et `messages_unacknowledged == 0`. L'image `rabbitmq:3-management-alpine` (D4) embarque le plugin de management ; `RabbitMqFixture` publie le port 15672 (`ManagementUri`). **Choix de conception** : `messages_ready == 0 && messages_unacknowledged == 0` seul est insuffisant, car les statistiques de management sont échantillonnées (5 s par défaut) et un échantillon périmé d'avant la publication affiche déjà 0 / 0 ; le compteur cumulé `ack >= 1` ne peut pas être périmé en « vrai ». L'intervalle d'échantillonnage est ramené à 100 ms (`collect_statistics_interval`) pour ne pas ralentir les tests. La vérification de la ligne `ProcessedIntegrationMessages` est conservée (Task 6, step 3b). Commentaire inexact corrigé (« il acquitte juste après » supprimé) ; la correction vaut aussi pour le test de double exécution (même méthode). **Erreur de la revue 1 consignée** (voir REV-00-006). Expérience de robustesse : sur une copie WSL hors dépôt, `RecordingHandler` renvoie `Task.Delay(300)` après `TrySetResult` : 4 réussis, 1 ignoré, 0 échec (la revue 2 avait obtenu 2 échecs avec l'ancienne attente). Copie supprimée, rien dans le code. |
| REV-00-011 | **Corrigé (plan 01).** `IntegrationEventJson.Options` est placé dans `Healthy.Shared.IntegrationEvents` (référencé par les `*.Application` et, transitivement, par `Healthy.Shared.Infrastructure`) : pas de dépendance Application → Infrastructure (règle 5.A.2). Titre de la Task 5 complété (1.8, 1.9), liste des fichiers complétée (`IntegrationEventJson.cs`, consumer host, 16 gestionnaires, tests des services), `PropertyNameCaseInsensitive` consigné comme option à arbitrer, step de vérification complété par `dotnet test Healthy.<Service>/... --filter "Category!=Integration"` pour les 6 services producteurs. |
| REV-00-012 | **Sans objet pour le plan 03, traité dans le sens de la décision.** 1.9 figure désormais dans l'objectif (« 1.1 à 1.9 »), le périmètre, un step dédié (Task 4 step 5c, Task 5 step 4c) et un critère d'acceptation du plan 01 ; la colonne « Chantiers couverts » de `planning/README.md` indique « 1 (1.1 à 1.9) ». Le plan 03 ne porte plus de critère 1.9, seulement un renvoi. |
| REV-00-013 | **Case décochée avec écart écrit.** `docker compose up -d` et `dotnet ef database update` n'ont pas été exécutés : l'hôte Docker WSL est partagé avec d'autres projets (conteneurs existants, ports fixes du `docker-compose.yml`, image Keycloak à télécharger), ce qui n'est pas non destructif. La case Task 2 step 2 du plan 00 est donc `[ ]`, avec une ligne « Écart » ; le tableau de vérification de la Task 2 est mis à jour. |
| REV-00-014 | **Corrigé.** Plan 01, D3 : « 8 événements n'ont pas de consommateur (catalogue §2.1) » ; `grep "13 événements" planning/` est vide. |
| REV-00-015 | **Corrigé.** Raison du `Skip` en anglais : `Defect 1.8 (REV-00-001): consumer host cannot read producers' camelCase JSON. Enable at the start of iteration 01 (red test), then fix.` |
| REV-00-016 | **Corrigé.** `RabbitMqTestClient.CleanupAsync(exchange, params queues)` ouvre un canal dédié et avale (en la journalisant sur stderr) toute erreur de suppression ; utilisé dans les deux `finally`. Vérifié sur une copie WSL hors dépôt avec un `GetQueueDepthAsync("absente")` forcé : le rapport montre l'erreur 404 d'origine (`NOT_FOUND - no queue 'absente'`) et non une `AlreadyClosedException`. |
| REV-00-017 | **Corrigé.** `README.md` : renvoi « routing and subscriptions: section 2; delivery guarantees and known limits: section 5 » et ligne vide avant `### Eventual consistency`. Fins de ligne CRLF conservées. |

### Validations après la revue 2 (19/11/2026)

| Commande | Résultat |
| --- | --- |
| `dotnet build Healthy.Shared/Healthy.Shared.slnx` | OK : 0 erreur (4 avertissements `NU1903` préexistants) |
| `dotnet test Healthy.Shared/Healthy.Shared.slnx --filter "Category!=Integration"` | OK : 129 tests (Domain 50, Application 16, Infrastructure 52, Web 11) |
| Tests d'intégration sous WSL (copie rsync fraîche `~/hs-it`, sans `bin`/`obj`/`.git`) | OK : 4 réussis, 1 ignoré (défaut 1.8), 0 échec |
| Expérience `Task.Delay(300)` dans le gestionnaire (copie WSL hors dépôt) | OK : 4 réussis, 1 ignoré, 0 échec |
| Expérience `GetQueueDepthAsync("absente")` (copie WSL hors dépôt) | Échec attendu, avec l'erreur 404 d'origine |

Les copies `~/hs-it-rev2` (laissée par la revue 2) et `~/hs-it-exp` (expériences) sont supprimées. Les tests unitaires des services n'ont pas été relancés : aucun fichier de service n'est modifié.

Écart au plan : `RabbitMqManagementClient` (nouveau) et `RabbitMqFixture.ManagementUri` s'ajoutent au harnais ; ils ne figuraient pas dans la Task 5 d'origine.
