# Iteration 01 - Messagerie fiable (taches 1 a 10, Task 11 partielle) - Revue 1

**Base** : `d68b040` (diff `git diff d68b040...HEAD`, commits `cc4e7b6`, `90809f7`, `3d89823`) · **Relecteur** : sous-agent relecteur · **Verdict** : Corrections requises

> Revue réalisée le 19/11/2026 sur la branche `iteration/01-messagerie-fiable` (HEAD `3d89823`). L'arbre de travail est propre (`git status --short` vide, avant et après les validations). Les constats sont numérotés à partir de REV-01-001.

## Synthese

Les défauts 1.1 à 1.6, 1.8 et 1.9 sont réellement corrigés dans le code, et chacun est prouvé par un test qui passe. Le relecteur a rejoué la suite d'intégration : 12 réussis sur 12. Points confirmés dans le code :

- **Publication** : `MessageId` égal à l'Id de la ligne d'outbox ; publisher confirms ; un nack n'est pas retenté par Polly.
- **Consommateur, retry** : files de retry par palier ; compteur `x-retry-count` porté par le message ; claim libéré avant le retry et avant la DLQ ; copie confirmée **avant** l'ack.
- **Outbox** : bail `FOR UPDATE SKIP LOCKED`, noms de table et de colonnes lus dans le modèle EF.
- **Format et exchange** : options JSON communes dans `Healthy.Shared.IntegrationEvents` ; exchange lu par `EfCoreOutboxWriter`.
- **Producteurs** : les 16 gestionnaires producteurs ne connaissent plus l'exchange.
- **Migrations** : 6 migrations `AddOutboxLease` homogènes.
- **CI** : SHA des actions vérifiés.

Les deux constats de l'itération 00 qui restaient ouverts sont soldés : REV-00-010 et REV-00-011 (voir « Points vérifiés sans remarque »).

L'itération n'est pas clôturable en l'état. Cinq points **majeurs** restent ouverts :

1. **REV-01-001** : la garde de bail ne borne pas la durée d'**une** publication. De plus, `MarkFailedAsync` efface le bail d'une autre instance. La recette a pourtant mesuré environ 1 min de publication bloquée (CT-01-009). Le scénario de doublon visé par D5 reste donc possible.
2. **REV-01-002** : la copie vers la file de retry ou la DLQ est publiée avec `mandatory: false` par l'exchange par défaut. Si la file cible n'existe pas, le courtier confirme quand même et l'original est acquitté : le message est perdu sans trace, contrairement à la garantie de D11.
3. **REV-01-003** : les commentaires XML `///` du code nouveau ou modifié sont en anglais (consumer host, store et processeur d'outbox), contrairement à la règle de langue de CLAUDE.md.
4. **REV-01-004** : le README, qui fait foi, décrit encore l'ancien mécanisme de retry : nack avec requeue, 3 « delivery attempts », DLX.
5. **REV-01-005** : la procédure WSL de CLAUDE.md et du plan échoue avec le `global.json` livré, faute du SDK 10.0.403 sous WSL. Le contournement n'est consigné que dans la note.

Neuf points mineurs (REV-01-006 à REV-01-014) complètent la revue : contrat encore marqué « cible », note et statuts périmés depuis le commit, robustesse du consommateur, tests manquants, runbook, nommage.

**Task 1b, Steps 4 et 5 non cochés** : c'est justifié. Ces steps exigent un push, une exécution du workflow sur GitHub et un réglage de protection de branche, soumis à l'accord explicite de l'utilisateur. La note le consigne (`iteration-01.md:95`, `:226`). Le critère d'acceptation CI reste ouvert. Ce n'est pas un défaut de réalisation, mais une condition de clôture.

**Task 11, Step 1 partiel** : c'est justifié et tracé. CT-01-006 n'a pas été exécuté (`recette/iteration-01.md`, synthèse ; `iteration-01.md:217`). Le corps du commit `3d89823` annonce pourtant « tasks 5 to 11 » ; ce n'est pas un constat, l'historique ne se réécrit pas.

**Conditions de clôture** :

- corriger REV-01-001 à REV-01-005 ;
- traiter ou écarter, avec justification écrite, REV-01-006 à REV-01-014 ;
- relancer la suite d'intégration ;
- exécuter la CI (Task 1b, Step 4, puis PR de clôture) ;
- obtenir l'acceptation explicite des réserves de recette : CT-01-006, CT-01-003 manuel partiel, CT-01-009 par ligne SQL.

### Validations exécutées par le relecteur (19/11/2026)

| Commande | Résultat |
| --- | --- |
| `git status --short` (début et fin de revue) | Vide : arbre propre |
| `dotnet --version` (Windows) | `10.0.403` (conforme à `global.json`) |
| `dotnet build Healthy.Shared/Healthy.Shared.slnx` | OK : 0 erreur, 4 avertissements `NU1903` (`Microsoft.OpenApi` 2.4.1, préexistants) |
| `dotnet test <slnx> --filter "Category!=Integration"` pour les 9 solutions (hors `healthy.slnx` et E2E) | **816 réussis, 0 échec, 0 ignoré** : Shared 131 (50/16/54/11), Appointment 208, Billing 83, Inventory 87, MedicalRecords 68, Notification 23, Patient 114, Staff 91, Gateway 11. Conforme à la note (`iteration-01.md:186-201`) |
| `git grep -n '"healthy.exchange"' -- "Healthy.*/src/*Application/*"` | Vide |
| `git grep -n "IMessageRetryStore\|MessageRetryStoreInMemory"` | **Non vide** : 9 lignes, toutes dans `docs/` et `planning/` (traces historiques). Aucune dans le code. La commande « attendu : vide » de la note et du plan est inexacte (REV-01-007) |
| `git grep -n "JsonNamingPolicy" -- "Healthy.*/src/*"` | 2 lignes : `IntegrationEventJson.cs` et `GlobalExceptionMiddleware.cs` (hors messagerie). Plus aucune option locale dans les gestionnaires |
| `git ls-remote https://github.com/actions/<action> refs/tags/<version>` pour les 5 actions de `ci.yml` | Les 5 SHA correspondent exactement aux versions en commentaire |
| `git ls-files --eol` sur les 82 fichiers modifiés | Index en LF partout (78 en CRLF dans l'arbre de travail, 4 en LF, dont `RabbitMQIntegrationEventConsumerHost.cs` en LF d'origine) ; aucun fichier mixte ; aucun fichier réécrit en entier hors fichiers générés |
| WSL : copie `~/hs-it-rev01` (rsync sans `bin`, `obj`, `.git`, `node_modules`), Docker 28.5.2, `dotnet --version` **avec** `global.json` | **Échec** : SDK WSL 10.0.115 seul installé, `global.json` exige 10.0.403 (REV-01-005) |
| Même copie, `global.json` supprimé dans la copie uniquement, `dotnet test tests/Healthy.Shared.Infrastructure.IntegrationTests --filter "Category=Integration"` | **12 réussis, 0 échec, 0 ignoré** (2,4 min) : 1.1, 1.2, garde de harnais, 1.3, 1.4/1.5, 5.B.4, 1.6, 4 tests de fumée et 1.8 |
| CI GitHub Actions | **Non exécutée** (jamais poussée) : hors du pouvoir du relecteur |

## Points

### REV-01-001 — Garde de bail : durée d'une publication non bornée, et `MarkFailedAsync` qui efface le bail d'une autre instance

**Gravite** : Majeur
**Emplacement** : `Healthy.Shared/src/Healthy.Shared.Infrastructure/Outbox/OutboxProcessorHostedService.cs:75` (garde), `:90` (publication), `:98` (`MarkFailedAsync`) ; `Healthy.Shared/src/Healthy.Shared.Infrastructure/Outbox/EfCoreOutboxStore.cs:58-80`
**Reference** : D5 (« la garde évite les doublons quand un lot dépasse le bail ») ; défaut 1.6 ; plan, risque « Bail expiré pendant un lot » (`planning/iteration-01-messagerie-fiable.md:393`) ; recette CT-01-009 (observation « jusqu'à environ 1 min de nouvelles tentatives du publisher »)
**Constat** :

- **Une seule vérification** : la garde (`:75`) n'est évaluée qu'**avant** chaque publication. Rien ne borne la durée d'un appel à `PublishJsonAsync` (`:90`) : pipeline Polly avec 3 retries, reconnexion `CreateConnectionAsync`, attente de la confirmation. La recette l'a mesuré : environ 1 min de tentatives internes pour une seule ligne, courtier arrêté. C'est le bail entier par défaut (`LeaseSeconds = 60`).
- **Scénario de doublon** : deux instances A et B. A réserve la ligne L à t0 et commence à la publier. Le courtier est dégradé, la publication dure plus de 60 s. À t0 + 60 s, le bail de L expire et B réserve L (`ClaimPendingAsync`, `LockedUntilUtc < now()`). Le courtier revient : A **et** B publient L. On obtient deux messages de même `MessageId`, alors que les consommateurs Notification et MedicalRecords n'ont qu'un magasin d'idempotence en mémoire, propre à chaque instance (catalogue §5).
- **Bail d'une autre instance effacé** : si la publication de A échoue finalement, `MarkFailedAsync` (`EfCoreOutboxStore.cs:70-80`) charge la ligne **sans condition sur `LockedBy`**. Il remet `LockedUntilUtc` à null, ce qui efface le bail que **B** détient, et une troisième réservation devient possible. Il incrémente aussi `AttemptCount` et écrit `Error`, même si B a entre-temps publié et marqué la ligne traitée (ligne traitée portant une erreur, ce qui trompe l'exploitation).
- **Couverture** : aucun test ne couvre un bail qui expire **pendant** une publication. `OutboxProcessorLeaseGuardTests` ne teste que l'interruption entre deux lignes.

**Correction attendue** :

1. **Borner la publication** au temps restant avant la mi-bail : `using var cts = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken); cts.CancelAfter(lease / 2 - leaseClock.Elapsed);`, puis passer `cts.Token` à `PublishJsonAsync`. À l'annulation, journaliser et arrêter le lot sans `MarkFailedAsync`, car la ligne sera reprise à l'expiration du bail.
2. **Conditionner `MarkFailedAsync`** à la propriété du bail, par exemple `ExecuteUpdateAsync(... WHERE "Id" = @id AND "LockedBy" = @instanceId AND "ProcessedAtUtc" IS NULL)`. Cela impose d'ajouter `instanceId` à la signature de `IOutboxStore.MarkFailedAsync`. `MarkProcessedAsync` peut rester inconditionnel (la publication a eu lieu), mais ne doit remettre `LockedUntilUtc` à null que si `LockedBy` correspond.
3. **Tests unitaires** (`OutboxProcessorLeaseGuardTests`) :
   - `Given_PublicationOutlastingHalfLease_When_ProcessingBatch_Then_PublicationIsCancelledAndRowNotMarkedFailed` (publisher simulé qui attend le jeton) ;
   - un test du store qui vérifie qu'un `MarkFailedAsync` d'une instance qui n'est pas propriétaire ne modifie pas la ligne. C'est un test d'intégration PostgreSQL, ou un test unitaire si le store est découplé.
4. Mettre à jour D5 dans la note, le catalogue (§1, « Outbox multi-instance ») et le runbook (section bail).

**Verification** :

- Les nouveaux tests passent.
- `dotnet test Healthy.Shared/Healthy.Shared.slnx --filter "Category!=Integration"` passe.
- La suite d'intégration passe sous WSL, dont `Given_TwoProcessors_…`.
- `grep -n "LockedBy" Healthy.Shared/src/Healthy.Shared.Infrastructure/Outbox/EfCoreOutboxStore.cs` montre la condition de propriété dans `MarkFailedAsync`.

**Decision** : A corriger

### REV-01-002 — Copie vers la file de retry ou la DLQ avec `mandatory: false` : perte silencieuse si la file cible n'existe pas

**Gravite** : Majeur
**Emplacement** : `Healthy.Shared/src/Healthy.Shared.Infrastructure/Messaging/RabbitMQIntegrationEventConsumerHost.cs:317-323` ; procédure `docs/RUNBOOKS.md:67-75` (« Changer `RetryDelays` »)
**Reference** : D11 (« la copie confirmée avant l'ack garantit qu'aucun message n'est perdu entre les deux ») ; catalogue §5, puce DLQ ; défauts 1.3 et 1.4
**Constat** :

- **Ce que fait le code** : `ForwardAsync` publie la copie sur l'exchange par défaut (`""`), avec pour routing key le nom de la file cible et `mandatory: false` (`:317-322`), puis acquitte l'original (`:323`).
- **Comportement du courtier** : sur un canal à confirms, un message **non routable** et non `mandatory` est **confirmé** (basic.ack) puis jeté. `BasicPublishAsync` réussit, l'original est acquitté, et le message disparaît sans journal d'erreur.
- **Scénario concret, selon le runbook** : on change `RetryDelays` de `[5 s, 30 s, 2 min]` à `[10 s, …]`, puis on applique la procédure des lignes 67-75 (redémarrer, vérifier que la file `.retry.5000ms` est vide, la supprimer). Pendant un redémarrage progressif, une instance encore sur l'ancienne configuration reçoit un échec et publie sa copie vers `<file>.retry.5000ms`, déjà supprimée. Le message est perdu.
- **Autres cas** : la DLQ ou une file de retry supprimée à la main pendant que le service tourne ; un suffixe DLQ ou un nom de file mal configuré.
- **Gravité** : la perte suppose une file absente, alors que la topologie nominale est déclarée au démarrage. C'est pourquoi le point est classé Majeur et non Bloquant. La garantie écrite de D11 n'en est pas moins fausse dans ce cas.

**Correction attendue** :

1. Publier la copie avec `mandatory: true`. Avec `publisherConfirmationTrackingEnabled: true`, RabbitMQ.Client 7.x lève alors une exception (`PublishReturnException`) quand le courtier renvoie le message (basic.return). Le `catch` existant (`:325-329`) rejette l'original avec `requeue: true` : aucun message n'est perdu, et l'erreur est journalisée.
2. Ajouter au runbook (section « Changer `RetryDelays` ») : ne supprimer une ancienne file qu'une fois **toutes** les instances redémarrées.
3. Test d'intégration `Given_MissingRetryQueue_When_HandlerFails_Then_OriginalIsRequeuedAndNotLost` dans `ConsumerRetryAndDlqTests` : démarrer l'hôte, supprimer la file `.retry.<ms>ms` avec `RabbitMqTestClient.DeleteQueueAsync`, publier un message qui échoue, puis vérifier que le message n'est pas perdu (redélivré, ou toujours présent dans la file principale). Ensuite, recréer la file ou arrêter l'hôte.
4. Consigner le choix dans la note (écart à D3, qui ne concernait que le publisher).

**Verification** :

- Le nouveau test passe et les 12 tests existants passent.
- `grep -n "mandatory: true" Healthy.Shared/src/Healthy.Shared.Infrastructure/Messaging/RabbitMQIntegrationEventConsumerHost.cs` renvoie la ligne de `ForwardAsync`.

**Decision** : A corriger

### REV-01-003 — Commentaires XML `///` en anglais dans le code nouveau ou modifié

**Gravite** : Majeur
**Emplacement** :

- `Healthy.Shared/src/Healthy.Shared.Infrastructure/Messaging/RabbitMQIntegrationEventConsumerHost.cs` : `:18-22` (résumé modifié), `:280-283`, `:299-303`, `:332`, `:336` (nouvelles méthodes) ;
- `Healthy.Shared/src/Healthy.Shared.Infrastructure/Outbox/EfCoreOutboxStore.cs:6-10` ;
- `Healthy.Shared/src/Healthy.Shared.Infrastructure/Outbox/IOutboxStore.cs:9-17` (`ClaimPendingAsync`) ;
- `Healthy.Shared/src/Healthy.Shared.Infrastructure/Outbox/OutboxProcessorHostedService.cs:14` ;
- mélange anglais et français, avec une coquille (« stable dés republications »), dans `Healthy.Shared/src/Healthy.Shared.Application/Common/IMessagePublisher.cs:14-15` et `IOutboxWriter.cs:10-13`.

**Reference** : `CLAUDE.md`, Conventions, « Langue » (commentaires XML en français pour tout code nouveau ou modifié)
**Constat** :

- **Commentaires écrits par l'itération** : les résumés ajoutés ou réécrits par l'itération (`git diff d68b040...HEAD -- '*.cs' | grep '^+\s*///'`) sont en anglais, par exemple « Sends the message to the dead-letter queue… », « Atomically reserves (lease) up to… », « Rows are reserved with a lease… ».
- **Commentaires conformes** : les autres commentaires de l'itération sont bien en français (`OutboxMessage.cs:25-31`, `OutboxProcessorOptions.cs`, `IntegrationEventConsumerOptions.cs:14-27`, `IntegrationEventJson.cs`, tests).
- **Résumés mixtes** : dans `IMessagePublisher.cs` et `IOutboxWriter.cs`, une phrase française est ajoutée à un résumé anglais. Le mélange gêne la lecture.

**Correction attendue** :

1. Traduire en français les `///` listés : seulement les résumés ajoutés ou modifiés.
2. Pour `IMessagePublisher.PublishJsonAsync` et `IOutboxWriter.EnqueueAsync`, réécrire le résumé entier en français, puisqu'il est modifié.
3. Corriger « dés » en « d'une republication à l'autre ».
4. Laisser en anglais les noms de code, les messages de log et les messages d'exception.

**Verification** :

- `git diff d68b040...HEAD -- 'Healthy.Shared/src/*.cs' | grep -E '^\+\s*///' | grep -viE "[éèàùçêô]| le | la | les | des | du | une? | est | et |<summary>|</summary>|inheritdoc"` ne renvoie plus de phrase anglaise.
- `dotnet build Healthy.Shared/Healthy.Shared.slnx` : 0 erreur.

**Decision** : A corriger

### REV-01-004 — README (fait foi) non aligné sur le nouveau retry, la DLQ et le bail

**Gravite** : Majeur
**Emplacement** : `README.md:409` ; `README.md:408` ; `README.md:311`
**Reference** : `CLAUDE.md`, Organisation (« Fait foi : README.md… Si le code diverge, corriger d'abord le contrat ») ; D4, D10, D11, D5
**Constat** :

- **`README.md:409`, retry** : le README affirme encore « Failed messages are nack'd with requeue. Retry count is tracked per message… after **max delivery attempts** (default 3) the message is nack'd **without** requeue and is routed to a dead-letter queue ».
- **Ce que fait le code** : retry différé par files `<file>.retry.<ms>ms` (D4) ; `MaxRetryCount` = nombre de retries **après** la première tentative, soit 4 appels au plus (D10) ; copie confirmée vers la DLQ et non nack (D11) ; message illisible envoyé directement en DLQ ; `WithRetryDelays` absent de la liste des options du builder.
- **`README.md:408`, outbox** : la politique d'outbox ignore `OutboxProcessor:LeaseSeconds` et le bail multi-instance.
- **`README.md:311`** : « after a configured number of delivery attempts » reste vague, mais n'est pas faux.
- **Ce qui est déjà à jour** : le catalogue et le runbook.

**Correction attendue** :

1. Réécrire `README.md:409` : retry différé par palier (5 s, 30 s, 2 min, `WithRetryDelays`), `MaxRetryCount` = 3 retries après la première tentative, copie confirmée en DLQ avec `x-retry-count` et `x-last-error`, message illisible directement en DLQ, rejeu selon le runbook. Renvoyer au catalogue §5.
2. Compléter `README.md:408` avec `LeaseSeconds` (défaut 60) et la phrase « plusieurs instances peuvent tourner côte à côte (bail `FOR UPDATE SKIP LOCKED`) ».
3. Consigner l'alignement dans la note.

**Verification** :

- `grep -n "nack'd with requeue\|max delivery attempts" README.md` ne renvoie rien.
- `grep -n "LeaseSeconds\|WithRetryDelays" README.md` renvoie au moins une ligne chacun.

**Decision** : A corriger

### REV-01-005 — Procédure d'intégration sous WSL (CLAUDE.md, plan) cassée par `global.json` ; contournement non reporté

**Gravite** : Majeur
**Emplacement** : `global.json:3` (SDK `10.0.403`, `rollForward: latestFeature`) ; `CLAUDE.md:40` (procédure WSL) ; `planning/iteration-01-messagerie-fiable.md:42` ; `docs/realisation/recette/iteration-01.md` (prérequis 2 et 3) ; note `docs/realisation/implementation-notes/iteration-01.md:148`, `:176`, `:225`
**Reference** : `CLAUDE.md`, Particularités (procédure WSL) ; D14 (même SDK en local et en CI) ; règle 4 de « Façon de travailler » (écart consigné **dans la même tâche**)
**Constat** :

- **Reproduction** : le relecteur a appliqué la procédure telle qu'écrite (rsync, puis `dotnet` dans la copie).
  - Avec `global.json`, `dotnet --version` échoue : « The command could not be loaded… ». Seul le SDK 10.0.115 est installé sous WSL. `latestFeature` ne descend pas de la bande 4xx à la bande 1xx.
  - Les tests ne passent qu'après `rm ~/hs-it-rev01/global.json` dans la copie.
- **Où le contournement est tracé** : il n'apparaît que dans la note (`:148`, `:176`, `:224`). La note indique à la ligne 225 : « la procédure WSL sans `global.json` reste à y reporter par l'utilisateur ».
- **Conséquence** : la commande de CLAUDE.md, celle du plan (« Exécution des tests d'intégration ») et le prérequis 3 du cahier de recette ne fonctionnent pas telles qu'écrites. Supprimer `global.json` dans la copie fait en outre tourner les tests locaux sur un autre SDK que la CI (10.0.115 au lieu de 10.0.403), contrairement à l'intention de D14.

**Correction attendue** :

- **Option recommandée** : installer le SDK 10.0.4xx sous WSL (par exemple `dotnet-install.sh --version 10.0.403`) et mentionner ce prérequis dans `CLAUDE.md:40` et dans la section « Exécution des tests d'intégration » du plan.
- **À défaut** : ajouter explicitement `rm ~/hs-it/global.json` après le `rsync` dans `CLAUDE.md:40`, dans le plan (`:42`) et dans le prérequis du cahier de recette, et consigner l'écart à D14 (SDK différent en local WSL).
- La modification de `CLAUDE.md` demande l'accord de l'utilisateur. La consigner dans la note.

**Verification** : la commande WSL documentée dans `CLAUDE.md`, copiée telle quelle, exécute la suite d'intégration de Healthy.Shared sans autre manipulation (12 réussis).
**Decision** : A corriger

### REV-01-006 — Contrat encore rédigé en « état cible » alors que le code est livré ; `x-last-error` décrit partiellement

**Gravite** : Mineur
**Emplacement** : `docs/events/catalogue-evenements.md:3`, `:24`, `:25`, `:26`, `:30`, `:86`, `:206`, `:218-228` ; `:97` (`x-last-error`)
**Reference** : `CLAUDE.md`, Organisation (le catalogue fait foi) ; plan, Task 3 Step 3b (les défauts passent à « corrigé ») ; décision de sortie (« le catalogue est à jour »)
**Constat** :

- **Mention « cible » périmée** : le catalogue dit encore « tant que les tâches 5 à 8 du plan ne sont pas livrées, les comportements marqués "cible" ne sont pas encore ceux du code » (`:3`). Les défauts 1.1 à 1.9 restent « Corrigé (cible, Task n) » (`:218-226`). Or les tâches 5 à 8 sont livrées et commitées (`3d89823`).
- **Statut de 1.7** : le défaut est déclaré « Corrigé » (`:224`) alors qu'aucun test ne le prouve et que CT-01-006 n'a pas été exécuté.
- **`x-last-error`** : le catalogue dit qu'il est « posé lors d'une republication en DLQ » (`:97`). Le code le pose aussi sur chaque copie de retry (`RabbitMQIntegrationEventConsumerHost.cs:313-314`).

**Correction attendue** :

1. Retirer la mention « cible » (`:3`, `:24-26`, `:30`, `:86`, `:206`, `:228`).
2. Passer 1.1 à 1.6, 1.8 et 1.9 à « Corrigé (itération 01, test …) », et 1.7 à « Code livré, CT-01-006 non exécuté (réserve) ».
3. Corriger `:97` : posé sur chaque copie (retry et DLQ). Ajouter que la routing key de la copie est le nom de la file cible (limite consignée dans la note, `:243`).

**Verification** :

- `grep -n "cible" docs/events/catalogue-evenements.md` ne renvoie plus que des occurrences historiques justifiées, ou rien.
- `grep -n "x-last-error" docs/events/catalogue-evenements.md` mentionne les copies de retry.

**Decision** : A corriger

### REV-01-007 — Note de réalisation et statuts périmés depuis le commit ; commande de validation inexacte

**Gravite** : Mineur
**Emplacement** :

- note : `docs/realisation/implementation-notes/iteration-01.md:49`, `:128`, `:153`, `:182`, `:228`, `:236`, et `:31` (commande) ;
- `docs/realisation/README.md:46`, `:57` ;
- `planning/README.md:53`, `:110` ;
- `docs/PLAN_DE_TRAVAIL.md:423` ;
- plan : `planning/iteration-01-messagerie-fiable.md:380`.

**Reference** : règle 4 de « Façon de travailler » (note tenue à jour) ; `docs/realisation/README.md` (règles de réalisation)
**Constat** :

- **Step 4 de la Task 3** : la note dit « Step 4 non cochée » (`:49`), alors que le plan la coche (`planning/iteration-01-messagerie-fiable.md:190`) et que la note elle-même mentionne la validation de D4 à D11 (`:86`).
- **« Non commité »** : « rien n'est commité » et « non commité » (`:128`, `:153`, `:182`, `:228`, `:236`, `docs/realisation/README.md:57`, `planning/README.md:53`, `:110`, `PLAN_DE_TRAVAIL.md:423`) sont faux depuis `90809f7` et `3d89823`.
- **Revue indépendante** : « aucune revue indépendante » (`:236`) devient faux avec la présente revue.
- **Nommage des files de retry** : `docs/realisation/README.md:46` donne `<file>.retry.<délai>s`, ancien nommage en secondes, contraire à D4 (`<délai en ms>ms`).
- **Commande de validation** : `git grep -n "IMessageRetryStore\|MessageRetryStoreInMemory"` est annoncée « attendu : vide » (`:31`, plan `:380`). Elle renvoie 9 lignes dans `docs/` et `planning/` ; la note le reconnaît à demi-mot (« hors `docs/` et `planning/` »).

**Correction attendue** :

1. Mettre à jour les statuts : « commité (`3d89823`), revue 1 en cours ».
2. Corriger `:49`.
3. Remplacer `<file>.retry.<délai>s` par `<file>.retry.<délai en ms>ms`.
4. Corriger la commande : `git grep -n "IMessageRetryStore\|MessageRetryStoreInMemory" -- ':!docs' ':!planning'`.
5. Ajouter à la note une section « Revue 1 » listant les constats et leur traitement.

**Verification** :

- `grep -rn "non commité\|Rien n'est commité" docs planning` ne renvoie plus que des lignes d'historique datées.
- La commande corrigée renvoie vide.
- `grep -n "retry.<délai>s" docs/realisation/README.md` ne renvoie rien.

**Decision** : A corriger

### REV-01-008 — Consommateur : `x-retry-count` négatif ou `RetryDelays` vide provoquent une exception dans le `catch`, et le message reste non acquitté

**Gravite** : Mineur
**Emplacement** : `Healthy.Shared/src/Healthy.Shared.Infrastructure/Messaging/RabbitMQIntegrationEventConsumerHost.cs:264-266`, `:337-349` ; `Healthy.Shared/src/Healthy.Shared.Infrastructure/Messaging/IntegrationEventConsumerOptions.cs:24`
**Reference** : D10, D11 ; Task 8 Step 2 (lecture robuste de `x-retry-count`)
**Constat** :

- **En-tête négatif** : `ReadRetryCount` accepte une valeur négative (`int i => i`, ou `byte[]` « -1 », `:343` et `:347`). Si un opérateur rejoue un message avec `x-retry-count = -1`, ou si un producteur tiers pose cet en-tête, `RetryDelays[Math.Min(-1, last)]` (`:266`) lève `ArgumentOutOfRangeException` **dans le `catch`**. Le message n'est alors ni acquitté, ni rejeté, ni copié : il reste `unacked` jusqu'à la fermeture du canal, puis il est redélivré et l'échec se répète.
- **Liste vide** : même effet avec `RetryDelays = []`. Le builder refuse une liste vide (`IntegrationEventConsumerBuilder.cs:100`), mais les options sont des `init` publiques sans validation (`IntegrationEventConsumerOptions.cs:24`).

**Correction attendue** :

1. Dans `ReadRetryCount`, ramener toute valeur négative à 0 (`Math.Max(0, …)`).
2. Valider les options dans le constructeur du consumer host (`RetryDelays` non vide si `MaxRetryCount > 0`, délais strictement positifs) et lever `InvalidOperationException` au démarrage.
3. Tests unitaires : `ReadRetryCount` est privé. Le rendre `internal`, avec `InternalsVisibleTo`, ou le tester par son comportement (intégration).

**Verification** :

- Un test unitaire `Given_NegativeRetryCountHeader_When_Reading_Then_ReturnsZero` passe.
- Un test unitaire `Given_EmptyRetryDelays_When_CreatingConsumerHost_Then_Throws` passe.
- La suite d'intégration reste verte.

**Decision** : A corriger

### REV-01-009 — Échec de `MarkProcessed` ou de l'ack après un gestionnaire réussi : traité comme un échec du gestionnaire (claim supprimé, retry)

**Gravite** : Mineur
**Emplacement** : `Healthy.Shared/src/Healthy.Shared.Infrastructure/Messaging/RabbitMQIntegrationEventConsumerHost.cs:246-249` et `:256-270` ; `Healthy.Shared/src/Healthy.Shared.Infrastructure/Messaging/ProcessedMessageStoreEfCore.cs:64-77`
**Reference** : défaut 1.3 (claim libéré **à l'échec du gestionnaire**) ; README « sans doublon d'effet » ; idempotence (itération 02)
**Constat** :

- **Un seul `try`** : `InvokeAsync`, `MarkProcessed` et `BasicAckAsync` sont dans le même bloc. Si `MarkProcessed` échoue (base indisponible juste après le gestionnaire) ou si l'ack échoue, le `catch` (`:256`) applique la logique d'échec du gestionnaire.
- **Enchaînement** : `RemoveClaim` supprime la ligne du magasin, qu'elle soit « réclamée » ou « traitée » (`ProcessedMessageStoreEfCore.cs:71-75`). Une copie part ensuite en file de retry. Le gestionnaire, qui **a réussi**, est donc rappelé : doublon d'effet métier.
- **Ampleur** : le schéma (`RemoveClaim` dans le `catch` global) préexistait. L'itération 01 en aggrave l'effet : la copie est réinjectée et rejouée jusqu'à 3 fois.

**Correction attendue** :

1. Isoler l'appel du gestionnaire dans son propre `try`. Après son succès :
   - un échec de `MarkProcessed` est journalisé, sans `RemoveClaim` ni retry, puis l'ack est tenté ;
   - un échec de l'ack est journalisé, sans `RemoveClaim` ; la redélivraison sera dédupliquée par le claim encore présent.
2. Si le correctif est jugé du ressort de l'itération 02 (idempotence), consigner le report dans la note et dans le plan 02, au lieu de corriger ici.

**Verification** :

- Test d'intégration `Given_HandlerSucceededButMarkProcessedFails_When_Consuming_Then_HandlerIsNotInvokedAgain` : magasin décoré par `InterceptingProxy`, `MarkProcessed` qui lève une exception une fois, un seul appel du gestionnaire constaté.
- À défaut, la ligne du report est présente dans `planning/iteration-02-*.md`.

**Decision** : A corriger

### REV-01-010 — D10, D11 et le risque « anciennes files » sans test automatisé

**Gravite** : Mineur
**Emplacement** : `Healthy.Shared/tests/Healthy.Shared.Infrastructure.IntegrationTests/Messaging/ConsumerRetryAndDlqTests.cs` (2 tests seulement) ; plan, Risques, `planning/iteration-01-messagerie-fiable.md:391`
**Reference** : D10 (au plus `MaxRetryCount + 1` appels), D11 (message illisible directement en DLQ, sans retry ; `UseDeadLetterQueue = false` : journalisé puis acquitté) ; mitigation du risque « Files existantes avec des arguments différents » (« test de démarrage sur un broker contenant les anciennes files »)
**Constat** :

- **Test 1.3** : `Given_MessageInDlq_…` vérifie l'arrivée en DLQ, mais pas le **nombre** d'appels (4 attendus avec D10). Un retry de trop ou de moins passerait inaperçu.
- **Message illisible** : aucun test ne vérifie qu'il part en DLQ **sans** appel du gestionnaire ni passage par une file de retry. Le CT-01-003 manuel l'a constaté une fois, à la main.
- **DLQ désactivée** : le chemin `UseDeadLetterQueue = false` (`RabbitMQIntegrationEventConsumerHost.cs:289-294`) n'est pas testé.
- **Anciennes files** : le test de démarrage sur un courtier qui contient déjà les files principales et les DLQ créées par l'ancien code, annoncé comme mitigation au plan, n'existe pas. Son absence n'est pas consignée comme écart.

**Correction attendue** : ajouter à `ConsumerRetryAndDlqTests` (nommage Given_When_Then, `MessagingTestNames`, nettoyage dans `finally`) :

1. `Given_PermanentHandlerFailure_When_RetriesExhausted_Then_HandlerCalledMaxRetryPlusOneTimesAndMessageInDlq`, qui vérifie `probe.AttemptTimes.Count == 4` et `x-retry-count == 3` sur la copie en DLQ ;
2. `Given_UnreadableBody_When_Consumed_Then_MessageGoesToDlqWithoutRetry`, qui vérifie : gestionnaire jamais appelé, files de retry vides, `x-retry-count == 0`, `x-last-error` renseigné ;
3. `Given_ExistingQueuesFromPreviousVersion_When_ConsumerStarts_Then_NoPreconditionFailed` : déclarer d'abord `<file>` avec les arguments DLX historiques et `<file>.dlq`, puis démarrer l'hôte.
4. Ou bien consigner dans la note pourquoi un de ces tests est écarté.

**Verification** : la suite d'intégration sous WSL compte 15 tests, tous verts. La note liste ces tests dans la matrice de traçabilité (5.B.6).
**Decision** : A corriger

### REV-01-011 — Défaut 1.7 sans aucune preuve automatisée alors que CT-01-006 n'est pas exécuté

**Gravite** : Mineur
**Emplacement** : `Healthy.Shared/src/Healthy.Shared.Infrastructure/Messaging/RabbitMQMessagePublisher.cs:231-249` ; `docs/realisation/recette/matrice-tracabilite.md` (ligne 1.7)
**Reference** : Task 5 Step 4 (1.7) ; CT-01-006 ; décision de sortie (« tous les CT sont OK ou leurs réserves acceptées »)
**Constat** :

- **Preuve disponible** : la correction 1.7 (span englobant l'envoi, injection de `traceparent` sans listener) ne repose que sur une observation manuelle « non probante » (synthèse de recette, CT-01-006).
- **Moitié testable sans authentification** : le chemin outbox → message, qui est celui du code modifié, se teste sans jeton. Il suffit de prendre une ligne d'outbox portant un `TraceParent` connu et de vérifier que le message publié porte un en-tête `traceparent` du même `trace-id`, sans `ActivityListener` (le cas « sans listener » du défaut).

**Correction attendue** :

1. Ajouter `Given_OutboxRowWithTraceParent_When_Published_Then_MessageCarriesSameTraceId` à `PublisherReliabilityTests`. `OutboxTestData.SeedAsync` doit alors pouvoir poser `TraceParent`.
2. Dans la matrice, faire passer 1.7 de « Manuel » à « Auto (partiel) + Manuel ».
3. La réserve CT-01-006 ne porte alors plus que sur le maillon HTTP.

**Verification** : le nouveau test passe sous WSL ; `matrice-tracabilite.md` cite ce test sur la ligne 1.7.
**Decision** : A corriger

### REV-01-012 — Runbook : la requête de déblocage de l'outbox libère aussi les baux d'instances vivantes

**Gravite** : Mineur
**Emplacement** : `docs/RUNBOOKS.md:96-99`
**Reference** : D5 ; Task 10 Step 2 (« débloquer une ligne en remettant `LockedUntilUtc` à null »)
**Constat** :

- **Portée de la requête** : la requête fournie (`UPDATE "OutboxMessages" SET "LockedUntilUtc" = NULL, "LockedBy" = NULL WHERE "ProcessedAtUtc" IS NULL AND "LockedUntilUtc" IS NOT NULL`) débloque **toutes** les lignes réservées, y compris celles qu'une instance vivante est en train de publier.
- **Conséquence** : une autre instance peut les réserver et les publier une seconde fois, ce qui produit le doublon que le bail devait empêcher.
- **Ce que dit le texte** : il présente cette requête comme la réponse au cas « instance tuée en plein lot », sans restreindre à l'instance morte.

**Correction attendue** :

1. Restreindre la requête à l'instance morte : `… AND "LockedBy" = '<MachineName>:<guid> de l'instance arrêtée'`.
2. Ajouter l'avertissement « ne jamais exécuter sans filtre `LockedBy` quand d'autres instances tournent ».
3. Expliquer comment relever l'identifiant (`SELECT DISTINCT "LockedBy" … WHERE "LockedUntilUtc" > now()`).

**Verification** : `grep -n '"LockedBy" = ' docs/RUNBOOKS.md` renvoie la requête filtrée.
**Decision** : A corriger

### REV-01-013 — Nouveaux tests du builder hors convention Given_When_Then

**Gravite** : Mineur
**Emplacement** : `Healthy.Shared/tests/Healthy.Shared.Infrastructure.Tests/Messaging/IntegrationEventConsumerBuilderTests.cs:82`, `:93`, `:103`
**Reference** : `CLAUDE.md`, Conventions (« nommage `Given_When_Then` »)
**Constat** :

- **Tests concernés** : les 3 tests ajoutés (`Build_WhenWithRetryDelays_ReturnsConfiguredDelays`, `WithRetryDelays_WhenNoDelay_Throws`, `WithRetryDelays_WhenNonPositiveDelay_Throws`) suivent le style historique du fichier, et non la convention.
- **Tests conformes** : tous les autres tests de l'itération la respectent, notamment `OutboxProcessorLeaseGuardTests` et les tests d'intégration.

**Correction attendue** : renommer les 3 tests, par exemple `Given_RetryDelays_When_Building_Then_OptionsCarryConfiguredDelays`, `Given_NoDelay_When_ConfiguringRetryDelays_Then_Throws`, `Given_NonPositiveDelay_When_ConfiguringRetryDelays_Then_Throws`. Les tests préexistants du fichier peuvent rester en l'état.
**Verification** : `grep -nE "public void (Build_When|WithRetryDelays_When)" Healthy.Shared/tests/Healthy.Shared.Infrastructure.Tests/Messaging/IntegrationEventConsumerBuilderTests.cs` ne renvoie plus les 3 tests ; Shared reste à 131 tests verts.
**Decision** : A corriger

### REV-01-014 — État partagé mutable et documentation XML périmée dans les options de messagerie

**Gravite** : Mineur
**Emplacement** : `Healthy.Shared/src/Healthy.Shared.Infrastructure/Messaging/IntegrationEventConsumerOptions.cs:27` et `:29-31` ; `IntegrationEventConsumerBuilder.cs:66` ; `Healthy.Shared/src/Healthy.Shared.IntegrationEvents/IntegrationEventJson.cs:12-16`
**Reference** : D9, D4 ; lisibilité
**Constat** :

- **Tableau statique partagé** : `DefaultRetryDelays` est un `TimeSpan[]` public statique. Il est partagé **par référence** avec le builder et avec chaque instance d'options. `IntegrationEventConsumerOptions.DefaultRetryDelays[0] = TimeSpan.Zero` modifie donc les délais de tous les consommateurs du processus et contourne la validation du builder.
- **Options JSON modifiables** : `IntegrationEventJson.Options` reste modifiable jusqu'à son premier usage. Le commentaire XML se contente de dire « à ne pas modifier ».
- **XML périmé** : le XML de `UseDeadLetterQueue` (`:29-31`) dit encore que les messages vont en DLQ via `x-dead-letter-exchange`. Depuis D11, la DLQ est alimentée par une copie explicite ; l'argument DLX n'est conservé que pour la compatibilité des files.

**Correction attendue** :

1. Exposer `DefaultRetryDelays` en `IReadOnlyList<TimeSpan>` (par exemple `Array.AsReadOnly(...)`), et copier les délais reçus dans `WithRetryDelays` (`delays.ToArray()`).
2. Appeler `MakeReadOnly()` sur `IntegrationEventJson.Options` (initialiseur statique).
3. Réécrire en français le XML de `UseDeadLetterQueue` : copie confirmée vers `<file>.dlq`, argument DLX conservé pour compatibilité.

**Verification** :

- `dotnet build Healthy.Shared/Healthy.Shared.slnx` réussit avec 0 erreur.
- Un test unitaire `Given_DefaultOptions_When_MutatingDefaultRetryDelays_Then_NotPossible` passe (ou vérification à la compilation : l'affectation d'un élément ne compile plus).
- `IntegrationEventJson.Options.IsReadOnly` vaut `true` (test unitaire).

**Decision** : A corriger

## Points verifies sans remarque

- **Arbre de travail** : propre avant et après la revue. Le diff `d68b040...HEAD` couvre 85 fichiers (3 commits).
- **REV-00-010 (soldé)** :
  - `SmokeTests.cs:185` attend l'ack constaté côté courtier (`RabbitMqManagementClient.WaitForAcknowledgementAsync`) avant d'arrêter l'hôte ;
  - le commentaire erroné « il acquitte juste après » a disparu ;
  - les 4 tests de fumée et le test 1.8 sont verts (WSL).
- **REV-00-011 (soldé)** :
  - `IntegrationEventJson` est dans `Healthy.Shared.IntegrationEvents` (`IntegrationEventJson.cs`), comme le prescrit le plan (`planning/iteration-01-messagerie-fiable.md:272`) ;
  - aucun projet `*.Application` ne référence un projet `*.Infrastructure` (`grep ProjectReference` dans les 6 csproj) ;
  - la Task 6 couvre 1.8 et ses Files citent le consumer host et les 16 gestionnaires ;
  - son Step 3 teste les 6 services.
- **1.1** : `OutboxProcessorHostedService.cs:90` passe `message.Id.ToString()` ; `PublishJsonAsync(…, string? messageId = null, …)` (`IMessagePublisher.cs:17`) ; test `Given_OutboxMessage_When_PublishedTwice_…` vert.
- **1.2** :
  - canal du publisher créé avec confirms et suivi (`RabbitMQMessagePublisher.cs:156-157`) ;
  - Polly exclut `PublishException` et l'annulation (`:60`) ; c'est une liste d'exclusion plutôt qu'une liste blanche, écart consigné (`iteration-01.md:145`) ;
  - `mandatory: false` est conservé conformément à D3 ;
  - le nack réel (`x-max-length = 0`, `reject-publish`) est prouvé par la garde de harnais ; test 1.2 vert.
- **1.3, 1.4, 1.5** :
  - `RemoveClaim` est appelé dans le `catch` et avant la DLQ (`RabbitMQIntegrationEventConsumerHost.cs:261-262`, `:286-287`) ;
  - le `nack(requeue: true)` immédiat est supprimé ;
  - une file par palier distinct, avec `x-message-ttl`, DLX `""` et routing key `<file>` (`:146-160`) ; arguments des files principales inchangés ;
  - compteur `x-retry-count` lu aux types `int`, `long`, `short`, `byte`, `byte[]` ;
  - les `BasicProperties` d'origine sont copiées (`MessageId`, `traceparent`) ;
  - ordre copie confirmée puis ack, ou `nack(requeue: true)` si la copie échoue (`:304-329`), conforme à D11 (sous réserve de REV-01-002) ;
  - `IMessageRetryStore` et `MessageRetryStoreInMemory` sont supprimés avec leurs 6 tests. La suppression est justifiée par D6 et consignée (`iteration-01.md:159`).
- **1.6** :
  - `UPDATE … WHERE "Id" IN (SELECT … FOR UPDATE SKIP LOCKED LIMIT n) RETURNING *` ;
  - noms issus du modèle EF ; identifiants protégés par `Quote` ; valeurs passées en paramètres (`EfCoreOutboxStore.cs:13-56`) ;
  - `AsNoTracking` puis matérialisation avant projection ;
  - `LeaseSeconds` validé au constructeur ;
  - test 200 lignes, 2 instances, 200 `MessageId` distincts : vert.
- **1.8** : options communes utilisées par le consumer host (`:217`), `PublishAsync<T>` (`RabbitMQMessagePublisher.cs:196`) et les 16 gestionnaires ; le test PascalCase reste vert (aucun test affaibli).
- **1.9** :
  - `IOutboxWriter.EnqueueAsync(routingKey, eventTypeName, payloadJson, ct)` ;
  - `EfCoreOutboxWriter` lit `RabbitMQ:ExchangeName` ;
  - 16 gestionnaires sans littéral ; `git grep` vide ;
  - tests `ProducerExchangeConfigurationTests` (Patient, Appointment) verts, résolus par `ServiceCollection` conformément au Step 5c ;
  - outbox obligatoire respectée : aucun gestionnaire de domaine n'injecte `IMessagePublisher`.
- **5.B.4** : `OutboxTransactionTests` vert, avec un témoin de transaction validée (le test n'est pas trivialement vert).
- **Migrations** :
  - 6 migrations `AddOutboxLease` identiques : 2 colonnes nullables (`text`, `timestamptz`) et l'index `(ProcessedAtUtc, LockedUntilUtc, CreatedAtUtc)`, avec un `Down` symétrique ;
  - instantanés et `DbContext` cohérents (6 occurrences de chaque ajout) ;
  - changement de `ProductVersion` vers 10.0.6 consigné ;
  - `docs/RUNBOOKS.md:106-118` couvre la commande `database update` pour chaque service.
- **Tests** :
  - Trait et Collection `Integration` sur les 4 nouvelles classes d'intégration ;
  - noms RabbitMQ uniques (`MessagingTestNames`), jamais `healthy.exchange` ;
  - nettoyage dans `finally` ;
  - nommage Given_When_Then (hors REV-01-013) ;
  - aucun test supprimé hors D6, aucun test affaibli : `SmokeTests` gagne même une assertion `row.Exchange`.
- **CI** :
  - `ci.yml` conforme à D12 et D13 : déclencheurs, `permissions: contents: read`, `concurrency`, `timeout-minutes`, cache NuGet et npm, `.trx` en artefacts, matrice des 9 solutions ;
  - le seul projet d'intégration existant est bien dans le job `integration` ;
  - 5 actions épinglées par SHA de commit, vérifiés par `git ls-remote` ;
  - `global.json` lu par `setup-dotnet` ;
  - consigne ajoutée à `CLAUDE.md:33`.
- **Recette et matrice** :
  - 10 CT ; résultats et écarts de mode opératoire (CT-01-003, CT-01-009) honnêtement qualifiés ;
  - CT-01-006 « non exécuté » avec sa cause (authentification, chantier 3) ;
  - matrice alignée sur les tests réels ;
  - total de 816 tests et écart de +4 avec l'itération 00 vérifiés et exacts.
- **Fins de ligne et encodage** : préservés (BOM conservé sur les migrations générées, LF conservé pour le consumer host).
