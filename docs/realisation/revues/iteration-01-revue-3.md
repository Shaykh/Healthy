# Iteration 01 - Messagerie fiable (taches 1 a 11) - Revue 3

**Base** : `3d89823` (diff relu : arbre de travail non commité, `git diff HEAD` + fichiers non suivis `Healthy.Shared/tests/Healthy.Shared.Infrastructure.IntegrationTests/Outbox/OutboxStoreLeaseOwnershipTests.cs`, `Healthy.Shared/tests/Healthy.Shared.Infrastructure.Tests/Messaging/IntegrationEventJsonTests.cs`, `Healthy.Shared/tests/Healthy.Shared.Infrastructure.Tests/Messaging/RabbitMQIntegrationEventConsumerHostTests.cs` ; les documents de revue 1 et 2, non suivis, ne sont pas comptés comme des corrections) · **Relecteur** : sous-agent relecteur · **Verdict** : Conforme (trois points mineurs à traiter ou à écarter par écrit dans le lot de commit, sans nouvelle contre-revue)

> Contre-revue des revues 1 et 2 (`iteration-01-revue-1.md`, REV-01-001 à 014 ; `iteration-01-revue-2.md`, REV-01-015 à 018), réalisée le 19/11/2026. Les corrections ont été vérifiées dans le code, les tests et les documents, pas dans la note. Les nouveaux constats sont numérotés à partir de REV-01-019. L'arbre de travail Windows n'a pas été modifié, hormis l'ajout du présent document : `git status --porcelain` et l'empreinte SHA-256 de `git diff HEAD` (`568d4e38…ecfc9f`) sont identiques au début et à la fin de la revue. Les mutations ont été faites dans une copie WSL jetable, `~/hs-it-rev03`, avec suppression de tous les `bin`/`obj` de `Healthy.Shared` avant **chaque** exécution. La copie a ensuite été restaurée, et `diff -rq` avec le dépôt ne montre aucun écart.

## Synthese

Les quatre constats de la revue 2 sont levés.

- **REV-01-015** : une file de retry ou une DLQ absente est **recréée**, puis la copie est retentée une seule fois. Le gestionnaire est appelé exactement `MaxRetryCount + 1` fois, et aucun original n'est acquitté sans copie confirmée. Les deux tests demandés existent. Ils sont rouges sur le code de la revue 2 et sur une redéclaration neutralisée, verts sur le code livré.
- **REV-01-016** : le jeton est propagé jusqu'aux sémaphores, à la connexion, au canal et à la déclaration d'exchange. La limite résiduelle est consignée.
- **REV-01-017** : le dernier `///` anglais est traduit.
- **REV-01-018** : les statuts de `PLAN_DE_TRAVAIL.md` sont corrigés.
- **REV-01-005** est soldé hors dépôt, comme décidé. `wsl bash -lc 'cd /mnt/c/Cheick/healthy && dotnet --version'` renvoie `10.0.403`, et la commande de `CLAUDE.md:40`, copiée telle quelle, exécute la suite d'intégration : **24 réussis sur 24**.

Les décisions de l'utilisateur sont correctement reportées :

- README en français (`README.md:408-409`) ;
- réserves de recette CT-01-003, CT-01-006 et CT-01-009 acceptées le 19/11/2026 (recette `:5`, `:75`, `:78`, `:81` ; note `:294`, `:322-323`) ;
- `CLAUDE.md` non modifié.

Suites : build sans erreur, **829 tests unitaires** et **24 tests d'intégration**, tous verts.

Trois points **mineurs** sont nouveaux :

- **REV-01-019** : le cas résiduel « canal fermé » ne se comporte pas comme le décrivent le catalogue, le runbook et le XML. Si la redéclaration échoue au niveau du canal, le `nack` lève une exception et le consommateur de la file **s'arrête silencieusement** sur l'instance, sans perte de message. Le relecteur l'a mesuré par mutation. Le déclencheur est théorique : une file absente ne peut pas produire `PRECONDITION_FAILED`. De plus, l'attente de 1 s n'est couverte par aucun test.
- **REV-01-020** : les statuts d'index (`docs/realisation/README.md`, `planning/README.md`, journal de `PLAN_DE_TRAVAIL.md`) ignorent la revue 2 et l'acceptation des réserves. La matrice ne cite pas le nouveau test de DLQ absente.
- **REV-01-021** : des mentions ont été ajoutées sans ponctuation, collées à la phrase précédente (recette et note).

Aucun point bloquant ni majeur ne reste ouvert : le verdict est **Conforme**.

**Conditions de clôture** (rappel, hors du pouvoir du relecteur) :

1. traiter ou écarter par écrit REV-01-019 à REV-01-021 dans le lot de commit. Les vérifications par `grep` indiquées suffisent ; aucune contre-revue n'est nécessaire, sauf si le code de `ForwardAsync` change ;
2. relecture et accord explicite de l'utilisateur, puis commit (règle 1) ;
3. Task 1b, Steps 4 et 5 : pousser la branche, exécuter le workflow et faire décider de la protection de branche ;
4. Task 11 : PR de clôture vers `develop`, avec les jobs `backend`, `integration` et `frontend` verts (D12) ;
5. validation du runbook et du catalogue par l'utilisateur (note `:324`).

### Validations exécutées par le relecteur (19/11/2026)

| Commande | Résultat |
| --- | --- |
| `git status --porcelain` et `git diff HEAD \| sha256sum` (début et fin) | Identiques (`568d4e38d7f57cd6…ecfc9f`) ; seul ajout : le présent document |
| `dotnet --version` (Windows) | `10.0.403` |
| `dotnet build Healthy.Shared/Healthy.Shared.slnx` | OK : 0 erreur, 4 avertissements `NU1903` (`Microsoft.OpenApi` 2.4.1, préexistants) |
| `dotnet test <slnx> --filter "Category!=Integration"` sur les 9 solutions suivies (hors `healthy.slnx` et E2E) | **829 réussis, 0 échec, 0 ignoré** : Appointment 208, Billing 83, Gateway 11, Inventory 87, MedicalRecords 68, Notification 23, Patient 114, Shared 144 (50/16/11/67), Staff 91. Conforme à la note (`:300`) |
| `git grep -n "IMessageRetryStore\|MessageRetryStoreInMemory" -- ':!docs' ':!planning'` | Vide |
| `git grep -n '"healthy.exchange"' -- "Healthy.*/src/*Application/*"` | Vide |
| `git grep -n "JsonNamingPolicy" -- "Healthy.*/src/*"` | 2 lignes : `IntegrationEventJson.cs:18` et `GlobalExceptionMiddleware.cs:33` (hors messagerie) |
| Vérifications de la revue 2 : `grep -n "AttemptTimes.Count >= 2"` sur `ConsumerRetryAndDlqTests.cs` ; `grep -n "en boucle"` sur le runbook et le catalogue ; `grep -nE "WaitAsync\(\)\|CreateConnectionAsync\(\)\|async _ =>"` sur le publisher ; `git diff d68b040 -- 'Healthy.Shared/src/*.cs' \| grep -E '^\+\s*///' \| grep -iE "\b(the\|of\|is\|when\|and\|to\|with)\b"` ; `grep -n "en attente de revue, de commit\|ni PR ni commit" docs/PLAN_DE_TRAVAIL.md` | Vide ; vide ; une seule ligne, `:103` (`OnConnectionShutdownAsync`, hors chemin de publication) ; vide ; vide |
| WSL : `wsl bash -lc 'cd /mnt/c/Cheick/healthy && dotnet --version'` | **`10.0.403`** (`which dotnet` : `~/.dotnet/dotnet` ; export dans `~/.profile:29-31` ; ni `~/.bash_profile` ni `~/.bash_login`, donc `bash -l` lit bien `~/.profile`) |
| WSL : `rsync -a --delete --exclude bin --exclude obj` vers `~/hs-it`, suppression des `bin`/`obj` restants, puis la commande de `CLAUDE.md:40` **telle quelle**, sans `export` | **24 réussis, 0 échec, 0 ignoré** (1 min 3 s ; Docker 28.5.2). Conforme à la note (`:301`) |
| Mutations dans `~/hs-it-rev03` (tableau « Règle 5 ») | Voir ci-dessous ; copie restaurée, `diff -rq` sans écart |
| Fins de ligne et encodage | Voir ci-dessous : aucun fichier mixte, conventions inchangées, aucun BOM |
| CI GitHub Actions | **Non exécutée** (branche jamais poussée) : hors du pouvoir du relecteur |

### Règle 5 : chaque correctif est-il prouvé par un test qui échoue sans lui ?

Le relecteur a retiré chaque correctif de REV-01-015 dans la copie WSL, supprimé les `bin`/`obj`, puis relancé les deux tests concernés ainsi qu'un test temporaire de mesure (copie WSL uniquement, jamais dans le dépôt). Ce test supprime la file `.retry.100ms`, publie un message vers un gestionnaire en échec permanent, compte les appels pendant 6 s, publie un second message, compte de nouveau après 4 s, puis relève la profondeur de la file principale et la durée de `StopAsync`.

| Mutation (copie WSL) | `Given_MissingRetryQueue_…` | `Given_MissingDeadLetterQueue_…` | Mesure (test temporaire) |
| --- | --- | --- | --- |
| Aucune (code livré) | Vert | Vert | 4 appels en 6 s, 8 après le second message ; file principale vide ; `StopAsync` 19 ms |
| M1 : code de la revue 2 rétabli (ni redéclaration ni attente, `nack` immédiat) | **Rouge** (`TimeoutException` à 30 s : la DLQ n'atteint jamais 1 message) | **Rouge** (`404 NOT_FOUND` sur la DLQ : non recréée) | (non mesurée : boucle serrée déjà mesurée en revue 2) |
| M2 : appel `redeclareTarget()` supprimé, attente de 1 s conservée | **Rouge** (`TimeoutException`) | **Rouge** (`404`) | 5 appels en 6 s, puis 9 au total après le second message : environ **1 appel par seconde pour toute la file** ; `StopAsync` **1 130 ms** |
| M3 : redéclaration remplacée par une opération qui ferme le canal (`QueueDeclarePassiveAsync` sur la file absente, `404`), à l'image d'un `PRECONDITION_FAILED` | Rouge | Rouge | **1 appel**, puis plus rien : **2 messages prêts** dans la file principale après 10 s, aucun consommateur actif (REV-01-019) |
| M4 : `Task.Delay(RequeueDelayOnCopyFailure)` supprimé seul | **Vert** | **Vert** | Identique au code livré : l'attente n'est couverte par aucun test (REV-01-019 ; écart consigné, note `:290`) |

Conclusions :

- **REV-01-015** : les deux tests sont discriminants. La note affirme qu'ils étaient rouges avant le correctif : M1, qui rétablit exactement ce code, le confirme.
- **Renommage et changement d'assertion de `Given_MissingRetryQueue_…`** : ce test n'existe pas à `3d89823` ; il a été ajouté pendant la revue 1. La modification ne touche donc aucun test commité. Elle est justifiée par écrit (note `:288`). L'assertion `>= 2`, qui exigeait la boucle, devient « exactement 4 appels, 1 message en DLQ, file de retry recréée, file principale vide ». Elle est strictement plus forte : la garantie d'origine (aucune perte) est conservée. C'est **recevable**.
- **Aucun test commité n'est supprimé ni affaibli.** Le relecteur a comparé les méthodes publiques de test de chaque fichier modifié avec `HEAD`. Seuls manquent les trois tests du builder renommés pour REV-01-013, avec un corps inchangé. Aucune ligne `Should…` ou `Assert…` n'est retirée (`git diff HEAD -- 'Healthy.Shared/tests/*.cs' | grep -E "^-.*(Should|Assert)"` est vide).
- **REV-01-016** n'a pas de test dédié. La note (`:282`) le justifie : le publisher se connecte dans son constructeur, et le délai de connexion du client ne se simule pas sans courtier injoignable. C'est recevable pour un point mineur ; la correction est vérifiée par lecture et par `grep`.
- **REV-01-017** et **REV-01-018** portent sur la documentation : la règle 5 ne s'applique pas.

### Fins de ligne et encodage

Méthode : octets CR et LF comptés par `tr` dans l'arbre de travail, `git ls-files --eol`, 3 premiers octets comparés avec le blob de `3d89823` (`git show HEAD:<fichier>`). L'index est en LF pour tous les fichiers (`i/lf`). Avec `core.autocrlf=true`, un checkout produit du CRLF.

- **25 fichiers modifiés en CRLF** (`w/crlf`), dont `docs/PLAN_DE_TRAVAIL.md`, bien restauré (424 LF, 424 CR). Pour chacun, le nombre de CR est égal au nombre de LF : **aucun fichier mixte**.
- **2 fichiers modifiés en LF** (`w/lf`, 0 CR) :
  - `RabbitMQIntegrationEventConsumerHost.cs` (468 lignes) ;
  - `planning/iteration-01-messagerie-fiable.md` (429 lignes).

  C'est la même convention qu'avant les corrections : la revue 2 les relevait déjà entièrement en LF, et la revue 1 notait ce fichier source en LF dans l'arbre. L'avertissement « LF will be replaced by CRLF » ne fait qu'annoncer la conversion au prochain checkout ; l'index restera en LF. **Rien à corriger.**
- **Nouveaux fichiers de test** : `OutboxStoreLeaseOwnershipTests.cs` et `IntegrationEventJsonTests.cs` sont en CRLF, `RabbitMQIntegrationEventConsumerHostTests.cs` en LF. Aucun n'est mixte.
- **BOM** : aucun fichier modifié ou nouveau n'en a, et aucun n'en avait à `3d89823`. Les 3 premiers octets sont identiques entre l'arbre et le blob pour les 27 fichiers.
- `git diff HEAD --stat` ne montre aucune réécriture complète d'un fichier (par exemple : 4 lignes pour `planning/iteration-01-messagerie-fiable.md`, 20 pour `PLAN_DE_TRAVAIL.md`).

## Suivi des constats des revues 1 et 2

| Constat | Statut | Preuve |
| --- | --- | --- |
| REV-01-001 (borne de publication, `MarkFailedAsync` hors propriété) | **Levé** (réserve REV-01-016 levée) | **Garde de bail** : jeton lié annulé à la mi-bail (`OutboxProcessorHostedService.cs:107-108`), passé à `PublishJsonAsync` (`:114`) ; filtre `when (publishTimeout.IsCancellationRequested && !stoppingToken.IsCancellationRequested)` sans `MarkFailedAsync` (`:119-126`). **Propriété du bail** : `EfCoreOutboxStore.cs:70` (libération conditionnée à `LockedBy`) et `:81` (filtre `LockedBy == instanceId && ProcessedAtUtc == null`). Tests verts |
| REV-01-002 (copie `mandatory: false`) | **Levé** | `mandatory: true` (`RabbitMQIntegrationEventConsumerHost.cs:404`) ; complété par REV-01-015 |
| REV-01-003 (langue des `///`) | **Levé** | Reliquat REV-01-017 levé : le `grep` de vérification de la revue 2 est vide. Tous les `///` ajoutés depuis `HEAD` sont en français, y compris ceux de REV-01-015 (`:31`, `:170-173`, `:193-196`, `:355-363`) |
| REV-01-004 (README) | **Levé** | `README.md:408-409` : bail, `LeaseSeconds`, multi-instance, paliers, `x-retry-count`, `MaxRetryCount`, DLQ par copie confirmée, message illisible, redéclaration de la file cible. **En français**, conformément à la décision de l'utilisateur (note `:268`, `:293`) ; le reste du README est inchangé |
| REV-01-005 (procédure WSL, `global.json`) | **Levé** (hors dépôt, décision de l'utilisateur) | `wsl bash -lc 'cd /mnt/c/Cheick/healthy && dotnet --version'` renvoie `10.0.403` ; `~/.profile:29-31` exporte `DOTNET_ROOT` et le `PATH` ; la commande de `CLAUDE.md:40` passe telle quelle (24/24). `CLAUDE.md` n'est pas modifié (`git status`). Plan `:45` et recette `:9` à jour |
| REV-01-006 (contrat « cible », `x-last-error`) | **Levé** | Catalogue `:26`, `:96-97`, `:204-226` |
| REV-01-007 (statuts périmés, `git grep`) | **Levé** | Reliquat REV-01-018 levé. Statuts relatifs à la revue 2 : voir REV-01-020 (nouveau) |
| REV-01-008 (`x-retry-count` négatif, options vides) | **Levé** | `Math.Max(0, count)` (`:429`), `ValidateOptions` (`:76-81`), `InternalsVisibleTo` (`Healthy.Shared.Infrastructure.csproj:16`) ; tests unitaires verts |
| REV-01-009 (échec de `MarkProcessed` ou de l'ack après succès) | **Levé** | `CompleteAfterSuccessAsync` (`:314-333`) ; test d'intégration vert |
| REV-01-010 (D10, D11, anciennes files) | **Levé** | Trois tests présents et verts (`ConsumerRetryAndDlqTests.cs:102`, `:132`, `:162`) |
| REV-01-011 (1.7 sans preuve automatisée) | **Levé** | `StartPublishActivity` (`OutboxProcessorHostedService.cs:59`) ; test `Given_OutboxRowWithTraceParent_…` vert |
| REV-01-012 (requête de déblocage) | **Levé** | `docs/RUNBOOKS.md:98-114` (relevé de `LockedBy`, filtre `:108`, avertissement) |
| REV-01-013 (nommage) | **Levé** | Trois tests renommés, corps inchangé (`IntegrationEventConsumerBuilderTests.cs:82`, `:93`, `:103`) |
| REV-01-014 (état partagé mutable) | **Levé** | `IntegrationEventConsumerOptions.cs:28`, `IntegrationEventConsumerBuilder.cs:48`, `IntegrationEventJson.cs:21` |
| REV-01-015 (boucle de requeue sans limite) | **Levé** ; cas résiduel « canal fermé » : REV-01-019 (Mineur) | **Code** : `DeclareDeadLetterQueueAsync` (`:174-191`) et `DeclareRetryQueueAsync` (`:197-209`) sont extraits de `StartAsync` (`:127`, `:147`) avec les mêmes arguments. `ForwardAsync` (`:364-398`) attrape `PublishReturnException`, redéclare la file cible, puis retente la copie **une seule fois** (`:382-387`). L'ack (`:389`) n'est atteint que si l'une des deux copies a été confirmée. Sinon : `Critical`, attente de 1 s (`:395`), puis `nack(requeue: true)` (`:396`). **Points vérifiés** : (a) aucun original n'est acquitté sans copie confirmée ; (b) appels du gestionnaire bornés à `MaxRetryCount + 1` (4 mesurés, tests `:205` et `:237`) ; (c) boucle résiduelle avec canal ouvert bornée à environ 1 appel par seconde (M2) ; (d) l'attente ne bloque que la file concernée, puisque chaque abonnement a son canal et son consommateur (`:114-117`, `:149-150`) ; (e) elle retarde l'arrêt de l'hôte d'au plus environ 1 s (`StopAsync` 1 130 ms sous M2). **Documentation** : catalogue `:210`, runbook `:75`, D11 (note `:23`), XML (`:355-363`) |
| REV-01-016 (jeton non propagé dans le publisher) | **Levé** | `RabbitMQMessagePublisher.cs` : `WaitAsync(cancellationToken)` (`:78`, `:146`), `CreateConnectionAsync(cancellationToken)` (`:90`), `CreateChannelAsync(…, cancellationToken)` (`:156-158`), `ExchangeDeclareAsync(…, cancellationToken)` (`:185`), `GetChannelAsync(ct)` (`:188-193`), rappel Polly `async ct =>` (`:212`) avec `ct` jusqu'à `BasicPublishAsync` (`:251`). L'annulation d'un `WaitAsync` intervient avant le `try` : pas de `Release` sans acquisition. **Limite consignée** (note `:282`, catalogue `:26`) : `TryDisposeConnectionAsync` (`:129-142`) et `OnConnectionShutdownAsync` (`:103`). Remarque sans conséquence : sur le chemin de publication, `CloseAsync` (`:134`) n'est appelé que si la connexion est ouverte, alors que `EnsureConnectionAsync` retourne justement dans ce cas (`:84-85`). La limite consignée est donc prudente plutôt que réelle |
| REV-01-017 (`///` anglais de `RetryQueueName`) | **Levé** | `:408` en français ; `grep` de vérification vide |
| REV-01-018 (statuts de `PLAN_DE_TRAVAIL.md`) | **Levé** | `PLAN_DE_TRAVAIL.md:110-118` : « commité (`3d89823`), revue 1 traitée ; en attente de CI » ; `:423` : « pas de PR » ; `grep` de vérification vide |

## Points

### REV-01-019 — Cas résiduel « canal fermé » : le `nack` lève une exception et le consommateur de la file s'arrête silencieusement ; l'attente de 1 s n'est pas testée

**Gravite** : Mineur
**Emplacement** :

- code : `Healthy.Shared/src/Healthy.Shared.Infrastructure/Messaging/RabbitMQIntegrationEventConsumerHost.cs:391-397` (`BasicNackAsync` hors de tout `try`, dans le `catch`), `:150` (gestionnaire `ReceivedAsync`), `:360-362` (XML : « canal fermé … rejeté avec requeue ») ;
- documents : `docs/events/catalogue-evenements.md:210` (« redéclaration impossible, par exemple `PRECONDITION_FAILED`, ou canal fermé … il est remis en file … une par seconde ») ; `docs/RUNBOOKS.md:75` (« canal fermé … attend 1 s puis le remet en file (au plus une redélivrance par seconde et par message) ») ; note `docs/realisation/implementation-notes/iteration-01.md:23` (D11), `:281`, `:290-291`.

**Reference** : REV-01-015, correction attendue 2 (« borner le cas résiduel … ou consigner explicitement la limite ») ; D11 ; catalogue §5 (fait foi : `CLAUDE.md`, « Organisation ») ; règle 5 de `CLAUDE.md`

**Constat** :

- **Enchaînement** : si la redéclaration échoue au niveau du canal (`PRECONDITION_FAILED`, `ACCESS_REFUSED`, `RESOURCE_LOCKED`), le courtier ferme le canal.
  1. Le `catch` (`:391`) journalise en `Critical` « requeueing the original message after 1 s », puis attend 1 s.
  2. `BasicNackAsync` (`:396`) lève alors une exception, faute de canal ouvert. Elle sort de `ForwardAsync`, du `catch` de `OnMessageReceivedAsync` et du gestionnaire `ReceivedAsync`.
  3. RabbitMQ.Client la transmet à `CallbackExceptionAsync`, auquel l'hôte ne s'abonne pas.
  4. La récupération automatique ne rétablit les canaux qu'à la reconnexion : un canal fermé par une erreur de canal n'est pas rétabli. **Le consommateur de cette file s'arrête donc sur l'instance, sans autre journal**, jusqu'au redémarrage.
- **Ce qui reste vrai** : aucun message n'est perdu, et aucun original n'est acquitté. Le courtier remet en file les messages non acquittés à la fermeture du canal.
- **Mesure (mutation M3)** : 1 appel du gestionnaire, puis aucun ; le second message publié n'est jamais consommé. Après 10 s, la file principale contient **2 messages prêts**.
- **Écart documentaire** :
  - le catalogue, le runbook et le XML annoncent, pour le « canal fermé », une attente de 1 s suivie d'un requeue, à une redélivrance par seconde au plus ;
  - en réalité, le requeue vient de la fermeture du canal, et la file cesse d'être consommée sur l'instance ;
  - le journal `Critical` annonce un requeue que le code ne parvient pas à faire.
- **Débit dans le cas où le canal reste ouvert** (mutation M2) : la limite est d'environ 1 message par seconde **pour toute la file** sur l'instance, et non « par message ». Le dispatcher du canal est séquentiel : avec deux messages, on mesure 9 appels en 10 s. La note le dit (`:291`), mais le runbook `:75` écrit « par message ».
- **Déclencheur théorique, d'où la gravité Mineur** :
  - la copie n'est renvoyée que si la file **n'existe pas**, et la redéclaration d'une file inexistante ne peut pas produire `PRECONDITION_FAILED` ;
  - les arguments sont déterministes (nom dérivé du délai, TTL égal à ce délai ; DLQ sans argument) ;
  - les droits de configuration ont déjà servi au démarrage ;
  - restent une course (une file recréée entre-temps avec d'autres arguments) ou un retrait de droits à chaud.
- **Couverture** : sans `Task.Delay` (mutation M4), les deux tests restent verts. L'attente de 1 s, partie du correctif, n'est prouvée par aucun test. L'écart est consigné (note `:290`) et la revue 2 n'exigeait de test que pour le cas nominal.

**Correction attendue** (au choix) :

1. **Code** : protéger le `nack` de `:396` par un `try/catch`. En cas d'échec (canal fermé), journaliser en `Critical` que le consommateur de `<file>` est arrêté sur cette instance et que le courtier a remis le message en file. Au mieux, recréer le canal et le consommateur de l'abonnement, ou arrêter l'application (`IHostApplicationLifetime.StopApplication`) pour que l'orchestrateur la redémarre. Ajouter un test unitaire : `IChannel` simulé (Moq), `BasicPublishAsync` qui lève `PublishReturnException` deux fois, `BasicNackAsync` qui lève `AlreadyClosedException`. Vérifier l'absence d'exception propagée et le journal `Critical`.
2. **Ou documentation seule** : dans le catalogue `:210`, le runbook `:75`, le XML `:360-362` et D11 (note `:23`), remplacer « ou canal fermé … remis en file après 1 s » par la description exacte. Si la redéclaration ferme le canal, le message est remis en file par le courtier, mais **le consommateur de la file s'arrête sur l'instance jusqu'à son redémarrage**. Action du runbook : corriger la file, puis redémarrer l'instance. Remplacer aussi « par message » par « pour la file, sur l'instance » (`:75`), et ajouter la limite à « Limites restantes » de la note.

Dans les deux cas, consigner dans la note que l'attente de 1 s n'est pas couverte par un test (`:290` le dit déjà pour la redéclaration, pas pour l'attente).

**Verification** :

- Option 1 : le nouveau test unitaire est rouge sans le `try/catch` et vert avec ; la suite d'intégration reste à 24 tests verts au moins.
- Option 2 : `grep -n "canal fermé" docs/events/catalogue-evenements.md docs/RUNBOOKS.md Healthy.Shared/src/Healthy.Shared.Infrastructure/Messaging/RabbitMQIntegrationEventConsumerHost.cs` ne renvoie que des lignes qui mentionnent l'arrêt du consommateur. `grep -n "par seconde et par message" docs/RUNBOOKS.md` est vide.

**Decision** : A corriger

### REV-01-020 — Statuts d'index et matrice non mis à jour après la revue 2

**Gravite** : Mineur
**Emplacement** :

- `docs/realisation/README.md:57` ;
- `planning/README.md:53` et `:110` ;
- `docs/PLAN_DE_TRAVAIL.md:423` ;
- `docs/realisation/recette/matrice-tracabilite.md:20` (ligne 5.B.6).

**Reference** : règle 4 de `CLAUDE.md` (« Façon de travailler ») ; REV-01-007 et REV-01-018 (même nature) ; décisions de l'utilisateur du 19/11/2026 (réserves acceptées)
**Constat** :

- **Revue 2 absente des index** : les trois index ne mentionnent que « revue 1 rendue (REV-01-001 à 014), corrections appliquées ». Ni la revue 2 (REV-01-015 à 018) ni son traitement n'y figurent.
- **CT-01-006 toujours bloquant** : `docs/realisation/README.md:57` et `planning/README.md:53` le citent encore comme condition de clôture en attente (« CT-01-006 non exécuté »). Or sa réserve est acceptée (recette `:5`, `:78` ; note `:322`, « acceptée le 19/11/2026 »). Le fait reste exact, mais il n'est plus une condition de clôture.
- **Matrice incomplète** : la ligne 5.B.6 cite `Given_MissingRetryQueue_…` « (copie `mandatory`) », mais pas le nouveau test `Given_MissingDeadLetterQueue_When_RetriesExhausted_Then_DlqIsRecreatedAndHandlerCalledMaxRetryPlusOneTimes`. Elle ne mentionne pas non plus la redéclaration.

**Correction attendue** :

- **Index** (`docs/realisation/README.md:57`, `planning/README.md:53`) : écrire « revues 1 et 2 rendues (REV-01-001 à 018), corrections appliquées dans l'arbre de travail (non commitées) ; réserves CT-01-003, 006 et 009 acceptées le 19/11/2026 ; clôture en attente : relecture et commit, CI jamais exécutée, PR vers `develop` ».
- **Journaux** (`planning/README.md:110`, `PLAN_DE_TRAVAIL.md:423`) : ajouter « revues 1 et 2 ».
- **Matrice** (ligne 5.B.6) : remplacer « `Given_MissingRetryQueue_…` (copie `mandatory`) » par « `Given_MissingRetryQueue_…` et `Given_MissingDeadLetterQueue_…` (copie `mandatory`, file cible recréée, D10) ».

**Verification** :

- `grep -n "revue 1 rendue" docs/realisation/README.md planning/README.md` est vide ;
- `grep -c "MissingDeadLetterQueue" docs/realisation/recette/matrice-tracabilite.md` renvoie `1`.

**Decision** : A corriger

### REV-01-021 — Mentions ajoutées sans ponctuation, collées à la phrase précédente

**Gravite** : Mineur
**Emplacement** :

- `docs/realisation/recette/iteration-01.md:75` (« (couvert par le test automatisé 1.4) **Réserve acceptée… ») ;
- `:78` (« le maillon HTTP n'est pas observé **Réserve acceptée… ») ;
- `:81` (« = `Id` de la ligne **Réserve acceptée… ») ;
- `docs/realisation/implementation-notes/iteration-01.md:248` (« sans suppression du fichier **Soldé hors dépôt… »).

**Reference** : lisibilité de la trace (`docs/realisation/README.md`) ; décisions de l'utilisateur du 19/11/2026
**Constat** : les mentions des décisions de l'utilisateur ont été ajoutées en fin de cellule, sans point ni séparateur. Les cellules se lisent comme une seule phrase incorrecte (« … n'est pas observé Réserve acceptée … »).
**Correction attendue** : insérer « . » avant chacune des quatre mentions en gras (par exemple « … n'est pas observé. **Réserve acceptée…** »), sans autre changement.
**Verification** : `grep -nE "1\.4\) \*\*Réserve|observé \*\*Réserve|ligne \*\*Réserve|fichier \*\*Soldé" docs/realisation/recette/iteration-01.md docs/realisation/implementation-notes/iteration-01.md` ne renvoie rien. Préserver le CRLF des deux fichiers : ne pas utiliser `sed -i` sous Git Bash, ou contrôler ensuite que le nombre de CR est égal au nombre de LF.
**Decision** : A corriger

## Points verifies sans remarque

- **Ordre copie puis ack, pas de perte ni de doublon nouveau** :
  - l'ack (`:389`) suit toujours une copie confirmée, et la seconde publication n'a lieu qu'après un `basic.return`, donc une copie non routée. Il ne peut pas y avoir deux copies du même échec ;
  - le claim est libéré avant la copie (`:289-290`, `:341-342`), comme avant ;
  - si la copie est confirmée mais que l'ack échoue (canal fermé), l'original revient aussi : c'est un doublon at-least-once **préexistant**, avec le même `MessageId`, inchangé par cette revue.
- **Concurrence** : le délégué de redéclaration capture le canal de l'abonnement. Il s'exécute dans le dispatcher séquentiel de ce canal, donc sans accès concurrent. Les déclarations utilisent `CancellationToken.None` et sont bornées par le délai RPC du client.
- **Arrêt de l'hôte** : l'attente de 1 s n'est pas annulable. Elle retarde `StopAsync` d'au plus environ 1 s (1 130 ms mesurés sous M2, 19 ms sur le code livré sans boucle). Après la fermeture du canal, le `nack` échoue, mais le courtier a déjà remis le message en file : rien n'est perdu.
- **Isolation entre files** : un canal et un consommateur par abonnement (`:114-117`, `:149-156`). L'attente et l'arrêt éventuel (REV-01-019) ne touchent que la file concernée.
- **Tests** :
  - `Given_MissingRetryQueue_…` vérifie la recréation par un sondage passif qui échouerait sur une file absente (`:223`) ;
  - `Given_MissingDeadLetterQueue_…` attend les 4 appels, laisse 2 s à une éventuelle boucle, puis vérifie la DLQ et `x-retry-count` = 3 ;
  - conventions respectées : `MessagingTestNames`, nettoyage dans `finally`, Given_When_Then, XML en français.
- **Alignement des contrats** :
  - code, catalogue (`:26`, `:210`), README (`:408-409`), runbook (`:75`), D5, D11 et section « Revue 2 » de la note sont cohérents sur le cas nominal de REV-01-015 et sur REV-01-016. Exceptions : REV-01-019 (cas résiduel) et REV-01-020 (index) ;
  - le plan (`:45`) et la recette (`:9`) présentent `~/.profile` comme fait sur ce poste ;
  - Task 1b Steps 4 et 5 et Task 11 Step 1 restent non cochés : c'est exact, la CI n'a pas tourné et CT-01-006 n'est pas exécuté (seulement accepté).
- **CI** : aucun nouveau projet de tests d'intégration ; `ci.yml` n'avait pas à changer.
- **Totaux** : 829 tests unitaires et 24 tests d'intégration, exactement ceux de la note (`:299-301`).
