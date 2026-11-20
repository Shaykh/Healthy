# Iteration 01 - Messagerie fiable (taches 1 a 11) - Revue 2

**Base** : `3d89823` (diff relu : arbre de travail non commité, `git diff HEAD` + fichiers non suivis `Healthy.Shared/tests/Healthy.Shared.Infrastructure.IntegrationTests/Outbox/OutboxStoreLeaseOwnershipTests.cs`, `Healthy.Shared/tests/Healthy.Shared.Infrastructure.Tests/Messaging/IntegrationEventJsonTests.cs`, `Healthy.Shared/tests/Healthy.Shared.Infrastructure.Tests/Messaging/RabbitMQIntegrationEventConsumerHostTests.cs`) · **Relecteur** : sous-agent relecteur · **Verdict** : Corrections requises

> Contre-revue de la revue 1 (`docs/realisation/revues/iteration-01-revue-1.md`, REV-01-001 à REV-01-014). Revue réalisée le 19/11/2026. Le document de revue 1, non suivi, n'est pas compté comme une correction. Seuls les points restants ou nouveaux sont détaillés ; les nouveaux constats sont numérotés à partir de REV-01-015. L'arbre de travail Windows n'a pas été modifié : `git status --porcelain` et l'empreinte de `git diff HEAD` sont identiques avant et après la revue. Toutes les manipulations (mutations, tests ajoutés) ont été faites dans une copie WSL jetable, `~/hs-it-rev02`, restaurée puis comparée au dépôt (`diff -r` sans écart).

## Synthese

Les corrections de la revue 1 sont réelles. Le relecteur les a vérifiées dans le code, les tests et les documents, pas seulement dans la note. Chaque correctif de code est discriminant : le retirer dans la copie WSL fait échouer le test associé (tableau « Règle 5 » ci-dessous). Deux points méritent d'être relevés :

- **REV-01-011** a mis au jour un vrai défaut : sans listener, le `trace-id` de la ligne d'outbox était perdu. Il est corrigé et prouvé.
- **REV-01-001** est traité sur ses deux volets : la publication est bornée par un jeton, et les écritures de fin de traitement sont conditionnées à `LockedBy`.

Suites : 829 tests unitaires et 23 tests d'intégration, tous verts.

L'itération n'est **pas encore clôturable**. Deux points **majeurs** restent ouverts :

1. **REV-01-015 (nouveau, introduit par la correction de REV-01-002)** : si la file de retry ou la DLQ cible n'existe pas, la copie `mandatory: true` est bien renvoyée par le courtier et le message n'est plus perdu. Mais l'original est remis en file **immédiatement**, sans changement de `x-retry-count`, et le claim a été libéré. Le gestionnaire est donc rappelé **en boucle serrée, sans limite**. Le relecteur a mesuré **310 appels en 3 s** (file de retry absente) et **170 appels en 4 s** (DLQ absente), contre 4 au plus selon D10 et le catalogue §5. Le test `Given_MissingRetryQueue_…` fige ce comportement (`>= 2` appels).
2. **REV-01-005 (partiellement levé)** : le SDK 10.0.403 est installé sous WSL, et le plan et la recette décrivent le prérequis. Mais la commande de `CLAUDE.md:40`, copiée telle quelle, échoue toujours : `dotnet` résout le SDK 10.0.115 de `/usr/bin`, faute d'`export` ou de `~/.profile`. Le relecteur l'a reproduit. Le critère de vérification de la revue 1 n'est donc pas rempli. La modification de `CLAUDE.md` attend l'accord de l'utilisateur, ce qui est correctement consigné.

Points mineurs : REV-01-016 (borne de publication non stricte, le jeton ne descend pas jusqu'à la connexion), REV-01-017 (un `///` resté en anglais, reliquat de REV-01-003) et REV-01-018 (statuts périmés dans `PLAN_DE_TRAVAIL.md`, reliquat de REV-01-007).

**Conditions de clôture** :

- corriger REV-01-015 ;
- solder REV-01-005 : `~/.profile` sous WSL, ou modification de `CLAUDE.md` sur accord de l'utilisateur ;
- traiter ou écarter par écrit REV-01-016 à REV-01-018 ;
- relancer la suite d'intégration ;
- conditions inchangées de la revue 1 :
  - exécuter la CI (Task 1b, Steps 4 et 5, puis PR de clôture) ;
  - faire accepter explicitement les réserves de recette (CT-01-006 maillon HTTP, CT-01-003 manuel partiel, CT-01-009 par SQL) ;
  - faire arbitrer par l'utilisateur la langue du paragraphe README (écart consigné dans la note).

### Validations exécutées par le relecteur (19/11/2026)

| Commande | Résultat |
| --- | --- |
| `git status --porcelain` et `git diff HEAD \| md5sum` (début et fin de revue) | Identiques : arbre de travail inchangé par la revue |
| `dotnet --version` (Windows) | `10.0.403` |
| `dotnet build Healthy.Shared/Healthy.Shared.slnx` | OK : 0 erreur, 4 avertissements `NU1903` (`Microsoft.OpenApi` 2.4.1, préexistants) |
| `dotnet test <slnx> --filter "Category!=Integration"` pour les 9 solutions (hors `healthy.slnx` et E2E) | **829 réussis, 0 échec, 0 ignoré** : Shared 144 (50/16/67/11), Appointment 208, Billing 83, Inventory 87, MedicalRecords 68, Notification 23, Patient 114, Staff 91, Gateway 11. Conforme à la note (+13 dans Shared : 9 + 1 + 2 + 1) |
| `git grep -n "IMessageRetryStore\|MessageRetryStoreInMemory" -- ':!docs' ':!planning'` | Vide |
| `git grep -n '"healthy.exchange"' -- "Healthy.*/src/*Application/*"` | Vide |
| `git grep -n "JsonNamingPolicy" -- "Healthy.*/src/*"` | 2 lignes : `IntegrationEventJson.cs:18` et `GlobalExceptionMiddleware.cs:33` (hors messagerie) |
| Vérifications de la revue 1 : `grep "nack'd with requeue\|max delivery attempts" README.md` ; `grep '"LockedBy" = ' docs/RUNBOOKS.md` ; `grep "retry.<délai>s" docs/realisation/README.md` ; `grep -E "public void (Build_When\|WithRetryDelays_When)"` sur le builder | Vide ; ligne `:108` ; vide ; seuls les 6 tests préexistants (autorisés) |
| WSL : copie `~/hs-it-rev02` (rsync sans `bin`, `obj`, `.git`, `node_modules`), puis la commande de `CLAUDE.md:40` **telle quelle** (`dotnet --version` dans la copie) | **Échec** : « A compatible .NET SDK was not found. Requested SDK version: 10.0.403 … Installed SDKs: » (SDK 10.0.115 de `/usr/bin/dotnet`). Le SDK 10.0.403 est bien présent dans `~/.dotnet`, mais ni `~/.profile` ni `~/.bashrc` ne l'exportent (REV-01-005) |
| Même copie, `export DOTNET_ROOT=$HOME/.dotnet PATH=$HOME/.dotnet:$PATH`, `global.json` **conservé**, `dotnet test tests/Healthy.Shared.Infrastructure.IntegrationTests --filter "Category=Integration"` (Docker 28.5.2) | **23 réussis, 0 échec, 0 ignoré** (12 initiaux + 11 nouveaux) |
| Mutations dans la copie WSL (tableau « Règle 5 ») | Chaque correctif retiré fait échouer son test ; copie restaurée, `diff -r` avec le dépôt sans écart |
| Deux tests temporaires de mesure (copie WSL uniquement, supprimés ensuite) : file de retry supprimée puis DLQ supprimée, gestionnaire en échec permanent, retry à 100 ms | **310 appels du gestionnaire en 3 s** (retry absente) ; **170 appels en 4 s** (DLQ absente). Voir REV-01-015 |
| `git ls-files --eol` et comptage CR/LF sur les fichiers modifiés et nouveaux | Voir « Fins de ligne » ci-dessous : aucun fichier mixte, fins de ligne d'origine préservées |
| CI GitHub Actions | **Non exécutée** (jamais poussée) : hors du pouvoir du relecteur |

### Règle 5 : chaque correction est-elle prouvée par un test qui échoue sans elle ?

La note affirme des tests « rouges puis verts ». Le relecteur ne peut pas rejouer l'historique, mais il a vérifié que chaque test **discrimine** son correctif : il a retiré le correctif dans la copie WSL, relancé le test, puis restauré la copie.

| Mutation (copie WSL) | Test(s) | Résultat |
| --- | --- | --- |
| M1 : `publishTimeout.Token` remplacé par `stoppingToken` (`OutboxProcessorHostedService.cs:114`) | `Given_PublicationOutlastingHalfLease_…` | **Échec** (les 4 autres tests de la classe restent verts) |
| M5 : filtre `LockedBy == instanceId && ProcessedAtUtc == null` retiré de `MarkFailedAsync` (`EfCoreOutboxStore.cs`) | `OutboxStoreLeaseOwnershipTests` | **2 échecs** : `…FormerOwnerMarksFailed_Then_RowIsUnchanged`, `Given_ProcessedRow_When_MarkingFailed_…` |
| M5b : `MarkProcessedAsync` libère le bail sans condition | `OutboxStoreLeaseOwnershipTests` | **1 échec** : `…FormerOwnerMarksProcessed_Then_RowIsProcessedAndOtherLeaseKept` |
| M2 : `mandatory: true` remplacé par `false` (`RabbitMQIntegrationEventConsumerHost.cs:358`) | `Given_MissingRetryQueue_…` | **Échec** (32 s : le message est perdu, le gestionnaire n'est appelé qu'une fois) |
| M3 : `MarkProcessed` et l'ack remis dans le `try` d'échec (code d'avant) | `Given_HandlerSucceededButMarkProcessedFails_…` | **Échec** |
| M4 : repli `StartPublishActivity` neutralisé (`OutboxProcessorHostedService.cs:65`) | `Given_OutboxRowWithTraceParent_…` | **Échec** |
| M6 : `Math.Max(0, count)` retiré (`:391`) | `Given_NegativeRetryCountHeader_…` (2 cas), `Given_NegativeTextualRetryCountHeader_…` | **3 échecs** |
| M6b : `ValidateOptions` retiré (`:52`) | `Given_EmptyRetryDelays_…`, `Given_NonPositiveRetryDelay_…` | **2 échecs** |
| M7 : `MakeReadOnly` retiré (`IntegrationEventJson.cs`) | `Given_SharedJsonOptions_When_Read_Then_AreReadOnly` | **Échec** |
| M8 : copie des délais retirée de `WithRetryDelays` | `Given_CallerArray_When_MutatedAfterConfiguring_…` | **Échec** |

La note reconnaît que les 5 tests `OutboxStoreLeaseOwnershipTests` n'ont pas été observés rouges : la signature a changé avec le correctif. M5 et M5b montrent qu'ils discriminent bien la condition de propriété ; l'écart est donc sans conséquence. Les tests de REV-01-010 sont des tests de caractérisation, verts dès l'écriture. C'est conforme, puisque le constat portait sur un trou de couverture et non sur un défaut du code. **Aucun test existant n'est supprimé ni affaibli** :

- les mocks de `OutboxProcessorLeaseGuardTests` ne font qu'ajouter `It.IsAny<string>()` pour le nouveau paramètre ;
- trois tests du builder sont renommés, sans changement de corps ;
- `ConsumerScenario.StartAsync` garde sa surcharge historique.

### Fins de ligne et encodage

- **Fichiers signalés par `git diff`** :
  - `RabbitMQIntegrationEventConsumerHost.cs` : 430 lignes, 0 CR ; à `HEAD`, 388 lignes, 0 CR.
  - `planning/iteration-01-messagerie-fiable.md` : 429 lignes, 0 CR ; à `HEAD`, 427 lignes, 0 CR.
  - Les deux sont en `i/lf w/lf`, **entièrement LF, non mixtes**. C'était déjà leur état dans l'arbre avant les corrections : la revue 1 relevait 4 fichiers en LF dans l'arbre de travail, dont le consumer host.
  - L'avertissement « LF will be replaced by CRLF » vient seulement de `core.autocrlf=true` : il annonce la conversion au prochain checkout. L'index restera en LF. Rien à corriger.
- **Autres fichiers modifiés** : `i/lf w/crlf`, inchangés par rapport à la revue 1. Aucun BOM ajouté ni retiré.
- **Nouveaux fichiers** :
  - `OutboxStoreLeaseOwnershipTests.cs` et `IntegrationEventJsonTests.cs` sont en CRLF ;
  - `RabbitMQIntegrationEventConsumerHostTests.cs` est en LF ;
  - aucun n'est mixte, aucun n'a de BOM. L'index sera en LF dans tous les cas : sans conséquence.

## Suivi des constats de la revue 1

| Constat | Statut | Preuve |
| --- | --- | --- |
| REV-01-001 (borne de publication, `MarkFailedAsync` hors propriété) | **Levé**, réserve REV-01-016 | **Garde par publication** : jeton lié annulé à `lease/2 - écoulé` (`OutboxProcessorHostedService.cs:106-108`, passé à `PublishJsonAsync` `:114`) ; filtre `catch … when (publishTimeout.IsCancellationRequested && !stoppingToken.IsCancellationRequested)` sans `MarkFailedAsync` (`:119-126`). **Propriété du bail** : `MarkFailedAsync` filtré `LockedBy == instanceId && ProcessedAtUtc == null` ; `MarkProcessedAsync` inconditionnel, mais ne libère le bail que si `LockedBy` correspond (`EfCoreOutboxStore.cs`, `ExecuteUpdateAsync`). **Tests** : `Given_PublicationOutlastingHalfLease_…` (unitaire) et 5 tests `OutboxStoreLeaseOwnershipTests` (intégration), discriminants (M1, M5, M5b). **Documentation** : D5 (note `:17`), catalogue `:26` et runbook `:95-113` à jour. Réserve : le jeton n'atteint pas la création de connexion ni de canal du publisher (REV-01-016) |
| REV-01-002 (copie `mandatory: false`) | **Levé** pour la perte ; **nouveau défaut REV-01-015** | **Code** : `mandatory: true` (`RabbitMQIntegrationEventConsumerHost.cs:358`) sur un canal à suivi des confirmations (`:110`) ; le `PublishReturnException` est attrapé (`:363-367`) et suivi d'un `nack(requeue: true)`. **Test** `Given_MissingRetryQueue_…` : vert, et rouge sous M2. **Documentation** : runbook `:75`, D11 (note `:23`), catalogue `:210`. Mais la remise en file immédiate crée une boucle sans limite (REV-01-015) |
| REV-01-003 (langue des `///`) | **Partiellement levé** | Tous les emplacements listés sont traduits : résumés du consumer host, du store, de `IOutboxStore` (entièrement), du processeur, de `IMessagePublisher` et de `IOutboxWriter`. La coquille « dés » est corrigée. **Reste** le résumé de `RetryQueueName` (`RabbitMQIntegrationEventConsumerHost.cs:370`), pourtant listé par la revue 1 (`:332` dans l'ancienne numérotation) : REV-01-017 |
| REV-01-004 (README) | **Levé** | `README.md:408` : bail, `LeaseSeconds`, multi-instance, annulation à mi-bail. `README.md:409` : paliers, `x-retry-count`, `MaxRetryCount` = retries après la première tentative, DLQ par copie confirmée, message illisible, `WithRetryDelays`, renvoi au catalogue §5 et au runbook. Les `grep` de vérification sont conformes. Le paragraphe est resté en anglais, comme tout le README : écart consigné dans la note (`:268`), soumis à l'arbitrage de l'utilisateur. Recevable |
| REV-01-005 (procédure WSL, `global.json`) | **Partiellement levé** (reste ouvert, Majeur) | **Fait** : SDK 10.0.403 présent dans `~/.dotnet` sous WSL (vérifié) ; prérequis ajouté au plan (`planning/iteration-01-messagerie-fiable.md:45`) et à la recette (`docs/realisation/recette/iteration-01.md:9`) ; `global.json` conservé. **Pas fait** : `CLAUDE.md:40` n'est pas modifié, ce qui est légitime (accord requis, texte proposé dans la note `:269`). Mais aucun `~/.profile` n'exporte le SDK (note `:270`), si bien que **les commandes du plan (`:42`), de la recette (`:16`) et de `CLAUDE.md:40` échouent toujours telles qu'écrites** (reproduit). Critère de la revue 1 non rempli. Voir le détail ci-dessous |
| REV-01-006 (contrat « cible », `x-last-error`) | **Levé** | « cible » retiré (`grep` : seules subsistent deux occurrences de « file cible », `:97` et `:210`) ; statuts 1.1 à 1.9 précis (`:218-226`), 1.7 avec sa réserve ; `x-last-error` posé sur chaque copie, routing key = file cible (`:97`) |
| REV-01-007 (statuts périmés, commande `git grep`) | **Partiellement levé** | Fait : note, `docs/realisation/README.md:46` et `:57`, `planning/README.md:53` et `:110`, Step 4 de la Task 3 et commande `git grep` (note `:31`, plan `:382`). **Reste** `docs/PLAN_DE_TRAVAIL.md` : `:110-115`, `:117` et `:118` sont toujours « en attente de revue, de commit et de CI », et `:423` dit à la fois « commitées dans `3d89823` » et « ni PR ni commit » (REV-01-018) |
| REV-01-008 (`x-retry-count` négatif, options vides) | **Levé** | `Math.Max(0, count)` (`:391`) ; `ReadRetryCount` est `internal`, avec `InternalsVisibleTo` (`Healthy.Shared.Infrastructure.csproj`) ; `ValidateOptions` (`:71-76`) ; 9 cas dans `RabbitMQIntegrationEventConsumerHostTests`, discriminants (M6, M6b) |
| REV-01-009 (échec de `MarkProcessed` ou de l'ack après succès) | **Levé** | `CompleteAfterSuccessAsync` (`:296-315`) : `MarkProcessed` et ack isolés, sans `RemoveClaim` ni retry. Test `Given_HandlerSucceededButMarkProcessedFails_…`, discriminant (M3). Le cas « ack en échec » n'a pas de test, mais il découle du même code : acceptable |
| REV-01-010 (D10, D11, anciennes files sans test) | **Levé** | Les 3 tests demandés sont présents et verts : D10 (4 appels, `x-retry-count` = 3) ; D11 (aucun appel, file de retry vide, `x-retry-count` = 0, `x-last-error`) ; files historiques, sans `PRECONDITION_FAILED`. Le chemin `UseDeadLetterQueue = false` n'est pas testé ; c'est consigné dans la note (`:273`) et ce test ne figurait pas dans la correction attendue. Recevable |
| REV-01-011 (1.7 sans preuve automatisée) | **Levé** | `Given_OutboxRowWithTraceParent_…` est vert, et rouge sous M4. Le test a révélé un défaut réel : sans listener, `StartActivity` renvoie `null`. Il est corrigé par `StartPublishActivity` (`OutboxProcessorHostedService.cs:59-73`) et consigné dans la note. Matrice (1.7 « Auto (partiel) + Manuel »), catalogue (`:224`) et plan de travail alignés |
| REV-01-012 (requête de déblocage) | **Levé** | `docs/RUNBOOKS.md` : relevé `SELECT DISTINCT "LockedBy"`, `UPDATE` filtré par `"LockedBy" = '<…>'` (`:108`), avertissement « Ne jamais exécuter cette requête sans le filtre » |
| REV-01-013 (nommage) | **Levé** | Les 3 tests sont renommés avec un corps inchangé ; les 2 nouveaux tests du builder suivent la convention Given_When_Then |
| REV-01-014 (état partagé mutable, XML périmé) | **Levé** | `DefaultRetryDelays` exposé en `IReadOnlyList<TimeSpan>` via `Array.AsReadOnly` ; copie dans `WithRetryDelays` ; `MakeReadOnly(populateMissingResolver: true)` ; XML de `UseDeadLetterQueue` en français et exact. Tests discriminants (M7, M8) |

### Détail du reliquat de REV-01-005

**Emplacement** : `CLAUDE.md:40` ; `planning/iteration-01-messagerie-fiable.md:42` et `:45` ; `docs/realisation/recette/iteration-01.md:9` et `:16` ; note `docs/realisation/implementation-notes/iteration-01.md:269-270`

**Constat** :

- Les trois documents donnent une commande `wsl bash -lc '… dotnet test …'` qui, exécutée telle quelle, résout `/usr/bin/dotnet` (SDK 10.0.115) et échoue sur `global.json`. Le relecteur l'a reproduit dans `~/hs-it-rev02`.
- Le plan et la recette disent d'exporter `DOTNET_ROOT` et `PATH` « avant `dotnet` (ou dans `~/.profile`) », mais leur propre commande ne le fait pas.
- La note précise qu'aucun fichier de profil n'a été modifié.

**Correction attendue** (au choix) :

1. Sans toucher au dépôt, ajouter `export DOTNET_ROOT=$HOME/.dotnet` et `export PATH=$HOME/.dotnet:$PATH` à `~/.profile` sous WSL. `bash -lc` lit ce fichier, à condition qu'aucun `~/.bash_profile` ou `~/.bash_login` n'existe. Les commandes deviennent alors exactes telles qu'écrites. Le consigner dans la note et dans le prérequis de la recette.
2. Ou bien, sur accord de l'utilisateur, intégrer l'`export` dans les commandes de `CLAUDE.md:40`, du plan `:42` et de la recette `:16`.

**Vérification** : `wsl bash -lc 'cd ~/hs-it/Healthy.Shared && dotnet --version'` affiche `10.0.403`. La commande de `CLAUDE.md:40`, copiée telle quelle, exécute la suite d'intégration (23 réussis).

**Decision** : A corriger

## Points

### REV-01-015 — Copie renvoyée (file de retry ou DLQ absente) : remise en file immédiate, gestionnaire rappelé en boucle sans limite

**Gravite** : Majeur
**Emplacement** :

- `Healthy.Shared/src/Healthy.Shared.Infrastructure/Messaging/RabbitMQIntegrationEventConsumerHost.cs:363-367` (`catch` de `ForwardAsync` : `BasicNackAsync(…, requeue: true)`), `:272-273` (`RemoveClaim` avant la copie), `:208` (compteur relu dans l'en-tête, inchangé) ;
- test `Healthy.Shared/tests/Healthy.Shared.Infrastructure.IntegrationTests/Messaging/ConsumerRetryAndDlqTests.cs:218` ;
- `docs/RUNBOOKS.md:75` ; `docs/events/catalogue-evenements.md:209-210` ; note `iteration-01.md:272`.

**Reference** : D10 (« le gestionnaire est appelé au plus 4 fois », catalogue §5 `:209`) ; D11 ; correction de REV-01-002 ; règle 5 de CLAUDE.md (aucun test qui fige un défaut)
**Constat** :

- **Enchaînement** :
  1. Quand la copie est renvoyée (`basic.return`), `ForwardAsync` attrape le `PublishReturnException` et fait `nack(requeue: true)` **immédiatement**.
  2. L'original revient en tête de la file principale avec le **même** `x-retry-count`, puisque l'en-tête n'est posé que sur la copie.
  3. Le claim a déjà été supprimé (`:272-273`). Le message est donc redélivré dans la milliseconde, le gestionnaire est rappelé, échoue, et la copie est de nouveau renvoyée.
  4. Rien ne borne la boucle : ni compteur, ni délai, ni repli. Elle dure jusqu'à l'intervention d'un opérateur.
- **Mesure du relecteur** (copie WSL, deux tests temporaires, gestionnaire en échec permanent, palier de 100 ms) :
  - file `.retry.100ms` supprimée : **310 appels du gestionnaire en 3 s** ;
  - DLQ supprimée : **170 appels en 4 s**. Les 4 appels légitimes sont faits, puis la boucle commence à la copie vers la DLQ.
- **Effets** :
  - violation de D10 (au plus `MaxRetryCount + 1` appels) ;
  - effets de bord partiels du gestionnaire répétés une centaine de fois par seconde ;
  - deux journaux `Error` par tour (« Error processing integration event », « Could not publish the copy ») ;
  - avec `ProcessedMessageStoreEfCore`, un `INSERT` et un `DELETE` de claim par tour ;
  - les autres messages de la file passent derrière, la boucle occupant le consommateur (prefetch).
- **Scénario du runbook** : le cas visé est celui de REV-01-002, un redémarrage progressif après un changement de `RetryDelays`, avec l'ancienne file supprimée trop tôt. Il provoque désormais cette boucle sur l'instance encore à l'ancienne configuration, au lieu d'une perte. Le runbook (`:75`) l'admet (« redélivré en boucle »), et la note la juge « sans conséquence » (`:272`).
- **Test qui fige le défaut** : `Given_MissingRetryQueue_…` affirme `probe.AttemptTimes.Count >= 2` (`:218`), c'est-à-dire qu'il **exige** la boucle.
- **Catalogue** : le §5 (`:210`) annonce « l'original est remis en file, jamais acquitté à tort » sans mentionner la boucle, alors que `:209` promet « au plus 4 fois ».

**Correction attendue** :

1. **Rendre une file absente autoréparable.** Extraire la déclaration des files de retry et de la DLQ de `StartAsync` (`:121-138`, `:157-171`) dans une méthode réutilisable, avec les mêmes arguments. Dans `ForwardAsync`, sur `PublishReturnException`, redéclarer la file cible (`QueueDeclareAsync` est idempotent), puis republier la copie **une fois**. Ensuite, acquitter l'original si la copie est confirmée, ou faire `nack(requeue: true)` sinon.
2. **Borner le cas résiduel.** Si la redéclaration échoue elle aussi (par exemple `PRECONDITION_FAILED`, ou canal fermé), ne pas remettre en file sans délai. Par exemple, attendre un délai borné (1 s) avant le `nack(requeue: true)` et journaliser en `Critical`. Ou bien consigner explicitement la limite dans le catalogue et le runbook.
3. **Tests** : remplacer l'assertion `>= 2` de `Given_MissingRetryQueue_…` par une assertion bornée, par exemple « gestionnaire appelé exactement `MaxRetryCount + 1` fois, message en DLQ, file `.retry.100ms` recréée ». Ajouter `Given_MissingDeadLetterQueue_When_RetriesExhausted_Then_DlqIsRecreatedAndHandlerCalledMaxRetryPlusOneTimes`. Les deux tests doivent être rouges avant le correctif : en l'état, la boucle donne des centaines d'appels.
4. **Documentation** : mettre à jour le catalogue `:210` (redéclaration de la file cible), le runbook `:75` (supprimer « redélivré en boucle » ; une ancienne file supprimée trop tôt est recréée par l'instance encore à l'ancienne configuration, à supprimer de nouveau une fois toutes les instances redémarrées), D11 et la note `:272`.

**Verification** :

- Les deux tests ci-dessus passent sous WSL, et la suite d'intégration reste verte (24 tests au moins).
- `grep -n "AttemptTimes.Count >= 2" Healthy.Shared/tests/Healthy.Shared.Infrastructure.IntegrationTests/Messaging/ConsumerRetryAndDlqTests.cs` ne renvoie rien.
- `grep -n "en boucle" docs/RUNBOOKS.md docs/events/catalogue-evenements.md` ne renvoie plus de boucle présentée comme comportement normal.

**Decision** : A corriger

### REV-01-016 — Borne de publication non stricte : le jeton n'atteint ni la connexion, ni le canal, ni les sémaphores du publisher

**Gravite** : Mineur
**Emplacement** : `Healthy.Shared/src/Healthy.Shared.Infrastructure/Messaging/RabbitMQMessagePublisher.cs:210-212` (rappel Polly `async _ =>`, jeton ignoré ; `GetChannelAsync()` sans jeton), `:78` et `:90` (`_connectionSemaphore.WaitAsync()` et `_factory.CreateConnectionAsync()` sans jeton), `:146` et `:156` (`_channelSemaphore.WaitAsync()` et `CreateChannelAsync(…)` sans jeton) ; `Healthy.Shared/src/Healthy.Shared.Infrastructure/Outbox/OutboxProcessorHostedService.cs:106-108`
**Reference** : REV-01-001, correction attendue 1 (« borner la publication au temps restant avant la mi-bail ») ; D5 (note `:17`, « jeton annulé à la mi-bail ») ; catalogue `:26`
**Constat** :

- **Ce qui est borné** : le jeton `publishTimeout` atteint `BasicPublishAsync`, donc l'attente de la confirmation, ainsi que les délais entre retries Polly.
- **Ce qui ne l'est pas** :
  - la reconnexion (`CreateConnectionAsync()`, `:90`) et la création du canal (`:156`) ne reçoivent aucun jeton ;
  - les attentes de sémaphore (`:78`, `:146`) non plus ;
  - le rappel Polly ignore son propre jeton (`async _ =>`, `:210`).
- **Scénario** : courtier injoignable sans refus de connexion (partition réseau, paquets jetés). `CreateConnectionAsync` attend alors le délai de connexion du client (`RequestedConnectionTimeout`, 30 s par défaut dans RabbitMQ.Client 7), quel que soit le jeton. Une publication démarrée à t = 29 s (bail de 60 s) peut ainsi durer jusqu'à t ≈ 59 s, plus la poignée de main. Le bail expire pendant ce temps, B réserve la ligne, et l'on retombe dans le doublon de REV-01-001. La fenêtre est étroite, et le doublon garde le même `MessageId`, d'où la gravité Mineur.
- **Couverture** : le test unitaire `Given_PublicationOutlastingHalfLease_…` utilise un publisher simulé qui respecte le jeton. Il ne prouve rien sur le publisher réel. La note et le catalogue présentent pourtant la borne comme stricte (« la publication en cours est annulée (jeton) à la mi-bail »).

**Correction attendue** :

1. Propager le jeton :
   - `GetChannelAsync(ct)` vers `EnsureConnectionAsync(ct)` et `EnsureChannelAsync(ct)` ;
   - `_connectionSemaphore.WaitAsync(ct)` et `_channelSemaphore.WaitAsync(ct)` ;
   - `_factory.CreateConnectionAsync(ct)` et `CreateChannelAsync(options, ct)` ;
   - dans `PublishCoreAsync`, utiliser le jeton du rappel Polly (`async ct => …`).
2. À défaut, préciser dans la note (D5), le catalogue `:26` et le runbook que la borne ne couvre pas l'établissement d'une connexion, avec la durée maximale résiduelle (`RequestedConnectionTimeout`).

**Verification** :

- `grep -nE "WaitAsync\(\)|CreateConnectionAsync\(\)|async _ =>" Healthy.Shared/src/Healthy.Shared.Infrastructure/Messaging/RabbitMQMessagePublisher.cs` ne renvoie plus de ligne sur le chemin de publication.
- Les tests unitaires et la suite d'intégration restent verts.

**Decision** : A corriger

### REV-01-017 — Reliquat de REV-01-003 : résumé `///` de `RetryQueueName` resté en anglais

**Gravite** : Mineur
**Emplacement** : `Healthy.Shared/src/Healthy.Shared.Infrastructure/Messaging/RabbitMQIntegrationEventConsumerHost.cs:370`
**Reference** : `CLAUDE.md`, Conventions, « Langue » ; REV-01-003 (emplacement `:332` de l'ancienne numérotation)
**Constat** :

- La ligne `/// <summary>Name of the retry queue of a delay step: <c>&lt;queue&gt;.retry.&lt;delay in ms&gt;ms</c>.</summary>` a été ajoutée par l'itération (`git diff d68b040`), et elle est en anglais.
- C'est le seul `///` anglais restant dans le code nouveau ou modifié de `Healthy.Shared/src`.

**Correction attendue** : `/// <summary>Nom de la file de retry d'un palier de délai : <c>&lt;file&gt;.retry.&lt;délai en ms&gt;ms</c>.</summary>`.

**Verification** : `git diff d68b040 -- 'Healthy.Shared/src/*.cs' | grep -E '^\+\s*///' | grep -iE "\b(the|of|is|when|and|to|with)\b"` ne renvoie rien.

**Decision** : A corriger

### REV-01-018 — Reliquat de REV-01-007 : statuts périmés et contradictoires dans `PLAN_DE_TRAVAIL.md`

**Gravite** : Mineur
**Emplacement** : `docs/PLAN_DE_TRAVAIL.md:110-115`, `:117`, `:118` (colonne Statut des défauts 1.1 à 1.6, 1.8 et 1.9) ; `:423` (journal)
**Reference** : REV-01-007 (« mettre à jour les statuts : commité (`3d89823`), revue 1 en cours ») ; règle 4 de « Façon de travailler »
**Constat** :

- **Défauts 1.1 à 1.6, 1.8 et 1.9** : ils sont toujours « en attente de revue, de commit et de CI (jamais exécutée) », alors que le code est commité (`3d89823`) et que la revue 1 est rendue.
- **Journal (`:423`)** : la ligne dit, dans la même cellule, « commitées dans `3d89823` » puis « ni PR ni commit ».
- **Comparaison** : la ligne 1.7 (`:116`) a été correctement mise à jour.

**Correction attendue** :

- remplacer, aux lignes citées, « en attente de revue, de commit et de CI » par « commité (`3d89823`), revue 1 traitée ; en attente de CI » ;
- à la ligne `:423`, remplacer « ni PR ni commit » par « pas de PR ».

**Verification** : `grep -n "en attente de revue, de commit\|ni PR ni commit" docs/PLAN_DE_TRAVAIL.md` ne renvoie rien.

**Decision** : A corriger

## Points verifies sans remarque

- **Concurrence et ordre ack/copie** : l'ordre « copie confirmée, puis ack » est inchangé (`:355-361`), de même que l'échec de copie suivi d'un `nack(requeue: true)` (`:363-367`).
  - `mandatory: true` sur un canal à suivi des confirmations (`:110`) : RabbitMQ.Client 7.2.1 associe le `basic.return` à la publication grâce à l'en-tête `x-dotnet-pub-seq-no`, réécrit à chaque publication. Le test M2 prouve que l'exception est bien levée.
  - `CompleteAfterSuccessAsync` ne peut ni acquitter deux fois, ni acquitter puis remettre en file : un échec de l'ack est journalisé, sans `nack`.
  - Aucune perte ni aucun doublon nouveau, hors REV-01-015, qui ne perd rien mais boucle.
- **Annulation à mi-bail** : si la confirmation arrive après l'annulation, le message peut avoir été reçu par le courtier sans que la ligne soit marquée traitée. Elle est alors republiée à l'expiration du bail avec le **même** `MessageId`. C'est conforme à la garantie at-least-once (catalogue §5) et à la déduplication par `MessageId`. Le chemin `stoppingToken` est inchangé : l'exception d'annulation remonte, et `ExecuteAsync` sort de la boucle.
- **`ExecuteUpdateAsync`** : aucun test des services n'utilise `EfCoreOutboxStore` sur le fournisseur InMemory, qui ne supporte pas `ExecuteUpdate`. Les 6 services producteurs l'enregistrent sur PostgreSQL (`DependencyInjection.cs`). Le test 1.1 (`MarkProcessedAsync` qui échoue une fois via `InterceptingProxy`) reste vert : la ligne, toujours détenue, passe par `MarkFailedAsync`, puis elle est republiée.
- **Repli d'activité (1.7)** : la `new Activity("outbox.publish")` n'est créée que s'il existe un contexte parent et qu'aucun listener n'échantillonne la source. Elle est libérée par le `using` (`:112`). Aucun effet quand un listener est présent.
- **Documents alignés** : code, catalogue (`:26`, `:97`, `:209-210`, `:218-226`), README (`:408-409`), runbook (`:75`, `:95-113`), note (D5, D11, section « Revue 1 »), matrice (1.6, 1.7, 5.B.6), recette (prérequis), `docs/realisation/README.md` et `planning/README.md`. Exceptions : REV-01-015 (catalogue et runbook décrivent la boucle comme acceptable) et REV-01-018. Les décisions D5 et D11 sont amendées dans la note et non dans le tableau du plan (`planning/iteration-01-messagerie-fiable.md:88`, `:94`). C'est conforme à la règle 4 (écarts consignés dans la note).
- **Conventions des nouveaux tests** :
  - Trait et Collection `Integration` sur `OutboxStoreLeaseOwnershipTests` ;
  - `MessagingTestNames` partout, jamais `healthy.exchange` ;
  - nettoyage dans `finally` ;
  - nommage Given_When_Then ;
  - commentaires XML en français.
- **CI** : aucun nouveau projet de tests d'intégration, donc `ci.yml` n'avait pas à changer (consigné).
- **Totaux** : 829 tests unitaires et 23 tests d'intégration, exactement ceux de la note (`:261-263`).
