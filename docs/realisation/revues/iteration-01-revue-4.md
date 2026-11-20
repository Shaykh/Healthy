# Iteration 01 - Messagerie fiable (taches 1 a 11) - Revue 4

**Base** : `3d89823` (diff relu : arbre de travail non commité, `git diff HEAD` et fichiers non suivis ; périmètre ciblé : fichiers modifiés depuis la revue 3) · **Relecteur** : sous-agent relecteur · **Verdict** : Conforme (trois points mineurs à traiter ou à écarter par écrit dans le lot de commit, sans nouvelle contre-revue)

> Contre-revue ciblée de la revue 3 (`iteration-01-revue-3.md`, REV-01-019 à 021), réalisée le 19/11/2026. La revue 3 demandait une contre-revue si le code de `ForwardAsync` changeait, ce qui est le cas. Les revues 1 à 3 ne sont pas refaites. Les corrections ont été vérifiées dans le code, les tests et les documents, pas dans la note. Les nouveaux constats sont numérotés à partir de REV-01-022.
>
> L'arbre de travail Windows n'a pas été modifié, hormis l'ajout du présent document : `git status --porcelain` et l'empreinte SHA-256 de `git diff HEAD` (`d9c77b90…c70a4e`) sont identiques au début et à la fin de la revue.
>
> Les mutations ont été faites dans une copie WSL jetable, `~/hs-it-rev04`, avec suppression de tous les `bin`/`obj` de `Healthy.Shared` avant **chaque** exécution. Le fichier muté a été restauré après chaque mutation (`cmp` identique). `diff -rq` entre la copie et le dépôt ne montre ensuite aucun écart, et la copie a été supprimée.

## Synthese

Les trois constats de la revue 3 sont levés.

- **REV-01-019** est corrigé par l'option 1 (code), sans recréation du canal.
  - Le `nack` de `ForwardAsync` est protégé par un `try/catch` (`RabbitMQIntegrationEventConsumerHost.cs:399-410`). Un échec est journalisé en `Critical` et n'est plus propagé.
  - Aucun original n'est acquitté sans copie confirmée. Aucune exception ne sort plus de `ForwardAsync`.
  - Les deux nouveaux tests unitaires sont discriminants. Le test « canal fermé » est rouge sans le `try/catch` ; les deux tests sont rouges sans `Task.Delay`. La règle 5 est démontrée par mutation.
  - Le catalogue, D11 et le XML décrivent le comportement réel. Le runbook aussi, à une réserve près (REV-01-022).
- **REV-01-020** : les index, le journal et la matrice sont à jour.
- **REV-01-021** : la ponctuation est corrigée aux quatre endroits.

**Limite « consommateur non repris après fermeture du canal »** : elle est **acceptable pour clore l'itération**.

- **Plan** : D11 (plan `:94`, Task 8 `:324`) exige que la copie soit confirmée avant l'ack et que l'original soit rejeté avec requeue en cas d'échec. Les deux garanties tiennent : rien n'est acquitté, et le courtier remet en file les messages non acquittés à la fermeture du canal.
- **Périmètre** : ni le plan ni D11 ne prévoient la recréation des canaux de consommation.
- **Préexistant** : la limite existait déjà avant le correctif, pour toute erreur de canal (un ack sur canal fermé, par exemple). Le correctif ne la crée pas : il la rend **visible** (`Critical`).
- **Exploitation** : le déclencheur reste théorique (revue 3), l'action du runbook est définie (`RUNBOOKS.md:75`), et la limite est consignée (note `:313`, `:332`).

Elle doit cependant être **acceptée explicitement par l'utilisateur** à la clôture, et rattachée à une itération si une reprise automatique est voulue (voir les conditions de clôture).

Trois points **mineurs** sont nouveaux :

- **REV-01-022** : le runbook donne `PRECONDITION_FAILED` comme exemple du cas où le canal **reste ouvert**. Or cette erreur ferme toujours le canal ; le catalogue la range d'ailleurs, à juste titre, dans le cas du canal fermé.
- **REV-01-023** : le nom du second test promet un « nack avec requeue », mais le test ne vérifie pas `requeue: true`. Une mutation `requeue: false` le laisse vert. Le résumé XML de la classe de tests est par ailleurs périmé.
- **REV-01-024** : un arrêt de l'hôte pendant l'attente de 1 s produit désormais un journal `Critical` trompeur, qui annonce un consommateur arrêté « jusqu'au redémarrage ».

Aucun point bloquant ni majeur. Suites : build sans erreur, **831 tests unitaires** et **24 tests d'intégration**, tous verts.

**Conditions de clôture** (hors du pouvoir du relecteur) :

1. traiter ou écarter par écrit REV-01-022 à REV-01-024 dans le lot de commit. Les vérifications par `grep` ou par test indiquées suffisent. Aucune contre-revue n'est nécessaire, sauf si `ForwardAsync` change au-delà de la condition de journalisation de REV-01-024 ;
2. **acceptation explicite par l'utilisateur** de la limite « consommateur arrêté sur l'instance après fermeture du canal » (note `:332`). Il est recommandé de la nommer dans le point 6 de la décision de sortie (note `:346`). La recréation du canal ou l'arrêt de l'application (`IHostApplicationLifetime.StopApplication`) relève d'un choix d'architecture : la rattacher à une itération ultérieure ou l'écarter par écrit ;
3. relecture et accord explicite de l'utilisateur, puis commit (règle 1) ;
4. Task 1b, Steps 4 et 5 : pousser la branche, exécuter le workflow et faire décider de la protection de branche ;
5. Task 11 : PR de clôture vers `develop`, avec les jobs `backend`, `integration` et `frontend` verts (D12) ;
6. validation du runbook et du catalogue par l'utilisateur.

### Validations exécutées par le relecteur (19/11/2026)

| Commande | Résultat |
| --- | --- |
| `git status --porcelain` et `git diff HEAD \| sha256sum` (début et fin) | Identiques (`d9c77b900e8cb1d2…c70a4e`) ; seul ajout : le présent document |
| `dotnet --version` (Windows) | `10.0.403` |
| `dotnet build Healthy.Shared/Healthy.Shared.slnx` | OK : 0 erreur, 4 avertissements `NU1903` (`Microsoft.OpenApi` 2.4.1, préexistants) |
| `dotnet test <slnx> --filter "Category!=Integration"` sur les 9 solutions suivies (hors `healthy.slnx` et E2E) | **831 réussis, 0 échec, 0 ignoré** : Appointment 208, Billing 83, Gateway 11, Inventory 87, MedicalRecords 68, Notification 23, Patient 114, **Shared 146** (Domain 50, Application 16, Infrastructure **69**, Web 11), Staff 91. Conforme à la note (`:320`) : 829 + 2 |
| WSL : `rsync -a --delete --exclude bin --exclude obj` vers `~/hs-it`, suppression des `bin`/`obj` restants de `Healthy.Shared`, puis la commande de `CLAUDE.md:40` **telle quelle** | **24 réussis, 0 échec, 0 ignoré** (42 s ; SDK 10.0.403, Docker 28.5.2). Conforme à la note (`:321`). `diff -rq` entre `~/hs-it/Healthy.Shared` et le dépôt (hors `bin`/`obj`) : aucun écart |
| Mutations dans `~/hs-it-rev04` (tableau « Règle 5 ») | Voir ci-dessous ; restauration contrôlée par `cmp`, puis `diff -rq` sans écart ; copie supprimée |
| Vérifications de la revue 3 : `grep -nE "1\.4\) \*\*Réserve\|observé \*\*Réserve\|ligne \*\*Réserve\|fichier \*\*Soldé"` (recette, note) ; `grep -n "revue 1 rendue"` (deux index) ; `grep -c "MissingDeadLetterQueue"` (matrice) ; `grep -n "par seconde et par message" docs/RUNBOOKS.md` | Vide ; vide ; `1` ; vide |
| Fins de ligne et encodage | Voir ci-dessous : aucun fichier mixte, aucun BOM |
| CI GitHub Actions | **Non exécutée** (branche jamais poussée) : hors du pouvoir du relecteur |

### Règle 5 : les nouveaux tests échouent-ils sans le correctif ?

Les deux tests visés ont été exécutés par `--filter "FullyQualifiedName~Given_CopyReturnedTwice"`, après suppression des `bin`/`obj` :

- `Given_CopyReturnedTwiceAndClosedChannel_When_Forwarding_Then_NoExceptionNoAckAndCriticalLogAfterOneSecondDelay`, noté **T1** ;
- `Given_CopyReturnedTwiceAndOpenChannel_When_Forwarding_Then_NackedWithRequeueAfterOneSecondDelay`, noté **T2**.

| Mutation (copie WSL) | T1 | T2 |
| --- | --- | --- |
| Aucune (code livré) | Vert (1 s) | Vert (1 s) |
| M1 : `try/catch` du `nack` retiré (`:399-410` remplacés par `await channel.BasicNackAsync(…, requeue: true);`) | **Rouge** : `AlreadyClosedException` propagée hors de `ForwardAsync` (`:399`) | Vert (attendu : canal ouvert) |
| M2 : `await Task.Delay(RequeueDelayOnCopyFailure);` (`:398`) supprimé | **Rouge** (`stopwatch.Elapsed`, 261 ms) | **Rouge** (`nackedAt`, 10 ms) |
| M3 : `requeue: true` remplacé par `requeue: false` (`:401`) | **Rouge** (`Verify(BasicNackAsync(7, false, true))`) | **Vert** : REV-01-023 |

Conclusions :

- **Règle 5 satisfaite pour REV-01-019** : T1 prouve le `try/catch` (M1), et T1 comme T2 prouvent l'attente (M2). L'affirmation de la note (`:307`) est confirmée. M3 est détecté par T1, donc aucun comportement n'est sans test ; seul le nom de T2 promet plus que ce qu'il vérifie (REV-01-023).
- **Robustesse de la borne de 900 ms** : les deux assertions ne posent qu'une **borne basse** (`:141`, `:171`). `Task.Delay(1 s)` ne se termine jamais avant son échéance, à la résolution de l'horloge près (environ 15 ms sous Windows), ce qui laisse 100 ms de marge. Une machine lente allonge la mesure sans jamais la faire échouer : le risque d'instabilité en CI est **négligeable**. Coût : environ 1 s par test, soit 2 s ajoutées à la suite.
- **Indépendance** : chaque test crée son hôte, son canal simulé et son journal, sans état partagé : la parallélisation de xUnit ne les perturbe pas. Le constructeur de l'hôte ne se connecte pas (connexion dans `StartAsync`) : aucun courtier n'est requis.
- **Aucun test existant supprimé ni affaibli** : le fichier de tests est nouveau depuis `3d89823`, et ses 9 cas de REV-01-008 sont intacts (`:23-94`). Infrastructure.Tests passe de 67 à 69 tests.

### Fins de ligne et encodage

Méthode : octets CR et LF comptés par `tr`, `git ls-files --eol`, 3 premiers octets lus par `od`. Fichiers modifiés depuis la revue 3 : ceux dont la date de modification est postérieure à `iteration-01-revue-3.md`, soit 10 fichiers.

| Fichier | LF | CR | Convention |
| --- | --- | --- | --- |
| `Healthy.Shared/src/Healthy.Shared.Infrastructure/Messaging/RabbitMQIntegrationEventConsumerHost.cs` | 482 | 0 | LF (attendu) |
| `Healthy.Shared/tests/Healthy.Shared.Infrastructure.Tests/Messaging/RabbitMQIntegrationEventConsumerHostTests.cs` | 174 | 0 | LF (attendu) |
| `docs/events/catalogue-evenements.md` | 240 | 240 | CRLF |
| `docs/RUNBOOKS.md` | 139 | 139 | CRLF |
| `docs/PLAN_DE_TRAVAIL.md` | 424 | 424 | CRLF |
| `docs/realisation/README.md` | 58 | 58 | CRLF |
| `docs/realisation/implementation-notes/iteration-01.md` | 348 | 348 | CRLF |
| `docs/realisation/recette/iteration-01.md` | 88 | 88 | CRLF |
| `docs/realisation/recette/matrice-tracabilite.md` | 20 | 20 | CRLF |
| `planning/README.md` | 110 | 110 | CRLF |

- **Aucun fichier mixte** : pour chaque fichier, CR = 0 ou CR = LF. Tous se terminent par un saut de ligne.
- **Aucun BOM** : les fichiers commencent par `us…` (`757369`) ou `# …` (`2320`).
- Même contrôle sur les **33 fichiers** de `git status` (27 modifiés, 6 non suivis) : aucun fichier mixte, aucun BOM.
  - En LF : les deux fichiers ci-dessus, `planning/iteration-01-messagerie-fiable.md` (inchangé depuis la revue 3) et les documents de revue 1 à 3, comme la présente revue.
  - L'index étant en LF (`i/lf`, `core.autocrlf=true`), ces écarts de l'arbre de travail n'ont aucun effet sur le commit.

## Suivi des constats de la revue 3

| Constat | Statut | Preuve |
| --- | --- | --- |
| REV-01-019 (cas « canal fermé » : `nack` qui lève, consommateur arrêté silencieusement ; attente de 1 s non testée) | **Levé** (option 1, sans recréation du canal ; limite acceptable, voir la synthèse) ; reliquats mineurs : REV-01-022 à 024 | Détail ci-dessous |
| REV-01-020 (index, journaux, matrice) | **Levé** | `docs/realisation/README.md:57` et `planning/README.md:53` : « revues 1, 2 et 3 rendues (REV-01-001 à 021) … réserves CT-01-003, 006 et 009 acceptées le 19/11/2026 ; clôture en attente : relecture et commit, CI jamais exécutée, PR vers `develop` ». CT-01-006 n'y figure plus comme condition. Journaux `planning/README.md:110` et `PLAN_DE_TRAVAIL.md:423` : « revues 1, 2 et 3 ». Matrice `:20` : « `Given_MissingRetryQueue_…` et `Given_MissingDeadLetterQueue_…` (copie `mandatory`, file cible recréée, D10) ». Les deux `grep` de vérification sont conformes (vide ; `1`) |
| REV-01-021 (ponctuation) | **Levé** | Recette `:75` « (couvert par le test automatisé 1.4). \*\*Réserve… », `:78` « n'est pas observé. \*\*Réserve… », `:81` « = `Id` de la ligne. \*\*Réserve… » ; note `:248` « sans suppression du fichier. \*\*Soldé… ». `grep` de vérification vide ; CRLF préservé (CR = LF dans les deux fichiers) |

Détail de REV-01-019 :

- **Code** (`ForwardAsync`, `:367-412`) :
  - l'ack (`:392`) n'est atteint qu'après une copie confirmée, directe (`:383`) ou après redéclaration (`:388-389`) ;
  - toute exception du `try` (`:370-393`) mène au `catch` (`:394`) : journal `Critical` (`:396-397`), attente (`:398`), puis `nack(requeue: true)` (`:401`), lui-même protégé (`:399-410`) ;
  - le second journal `Critical` (`:407-409`) décrit l'état réel : canal fermé, message remis en file par le courtier, consommateur arrêté jusqu'au redémarrage ;
  - la méthode passe de `private` à `internal` (`:367`) ; l'accès des tests repose sur l'`InternalsVisibleTo` existant (`Healthy.Shared.Infrastructure.csproj:16`).
- **Aucune exception ne sort de `ForwardAsync`** : M1 le prouve. Ses appelants (`OnMessageReceivedAsync:297`, `DeadLetterAsync:351`) l'appellent en dernière instruction.
- **Hors périmètre, inchangés depuis `3d89823`** : les `BasicAckAsync` non protégés de `:220` (doublon), `:269` (pas de gestionnaire) et `:347` (DLQ désactivée) peuvent encore lever sur un canal fermé. Le canal étant alors déjà mort, le consommateur est arrêté de toute façon : la seule perte est un journal. Ce n'est pas une régression ; à reprendre avec la limite de la condition de clôture 2.
- **Autres files** : un canal et un consommateur par abonnement (`:114-117`, `:149-156`). Le `try/catch` n'a aucun effet sur les autres files.
- **Documentation** :
  - XML `:355-366` : décrit le rejet avec requeue, puis le cas du canal fermé et l'arrêt du consommateur ;
  - catalogue `:210` : « **Cas du canal fermé** … le consommateur de cette file reste arrêté sur l'instance jusqu'à son redémarrage (le canal n'est pas recréé) » ;
  - D11 (note `:23`) : « si le `nack` échoue (canal fermé), l'échec est journalisé … le consommateur de la file reste arrêté sur l'instance » ;
  - runbook `:75` : deux journaux cités, action « corriger la file … puis redémarrer l'instance », « pour la file, sur l'instance » ; exemple erroné : REV-01-022 ;
  - limites de la note (`:313`, `:332`) et attente non injectable (`:314`).

## Points

### REV-01-022 — Runbook : `PRECONDITION_FAILED` donné comme exemple du cas où le canal reste ouvert

**Gravite** : Mineur
**Emplacement** : `docs/RUNBOOKS.md:75` (« Si la redéclaration échoue aussi (par exemple `PRECONDITION_FAILED` sur des arguments différents), l'original n'est jamais acquitté : l'instance journalise en `Critical` (`Could not publish the copy …`), attend 1 s puis le remet en file (au plus environ une redélivrance par seconde pour la file, sur l'instance). Si l'échec ferme le canal, … »)
**Reference** : REV-01-019 (alignement du runbook sur le comportement réel) ; catalogue §5 `:210`, qui fait foi (`CLAUDE.md`, « Organisation ») ; AMQP 0-9-1 (`PRECONDITION_FAILED`, code 406, est une exception de canal)
**Constat** :

- **Erreur de canal** : `PRECONDITION_FAILED` sur `queue.declare` est une exception de **canal**. Le courtier ferme toujours le canal, et le `nack` qui suit échoue. Le relecteur ne l'a pas mesuré dans cette revue, mais la revue 3 l'a mesuré (mutation M3 : consommateur arrêté, deux messages prêts).
- **Effet** : le runbook présente ce cas comme une redélivrance d'environ une par seconde. Il n'en ajoute qu'ensuite une variante « si l'échec ferme le canal ». Un exploitant qui lit l'exemple attend un message qui boucle. Il trouvera en fait une file **non consommée**, et pourrait ne pas redémarrer l'instance.
- **Contradiction avec le catalogue** : le catalogue (`:210`) range correctement `PRECONDITION_FAILED` dans le « Cas du canal fermé ». Les deux documents se contredisent.
- **Remarque** : le premier journal `Critical` (`Could not publish the copy …; requeueing the original message after …`, `RabbitMQIntegrationEventConsumerHost.cs:396-397`) est **aussi** émis dans le cas du canal fermé, avant le second. Le runbook ne le dit pas.

**Correction attendue** : dans `docs/RUNBOOKS.md:75`, retirer « (par exemple `PRECONDITION_FAILED` sur des arguments différents) » de la phrase sur le canal ouvert. Remplacer « Si l'échec ferme le canal » par « Si l'échec ferme le canal (cas d'une erreur de déclaration, par exemple `PRECONDITION_FAILED` sur des arguments différents) », et ajouter que les deux journaux `Critical` apparaissent alors à la suite. Préserver le CRLF du fichier.
**Verification** :

- `grep -n "par exemple \`PRECONDITION_FAILED\` sur des arguments différents), l'original" docs/RUNBOOKS.md` est vide ;
- `grep -c "PRECONDITION_FAILED" docs/RUNBOOKS.md` renvoie au moins `1`, sur la phrase du canal fermé ;
- le nombre de CR de `docs/RUNBOOKS.md` reste égal à son nombre de LF.

**Decision** : A corriger

### REV-01-023 — Second test : le nom promet un `nack` avec requeue que le test ne vérifie pas ; résumé de classe périmé

**Gravite** : Mineur
**Emplacement** : `Healthy.Shared/tests/Healthy.Shared.Infrastructure.Tests/Messaging/RabbitMQIntegrationEventConsumerHostTests.cs` :

- `:149` (nom `…_Then_NackedWithRequeueAfterOneSecondDelay`) ;
- `:164` (`BasicNackAsync(It.IsAny<ulong>(), It.IsAny<bool>(), It.IsAny<bool>(), …)`) ;
- `:171-172` (assertions : délai et absence d'ack seulement) ;
- `:16` (résumé de classe) ;
- `:7` (`using System.Diagnostics;` entre `Moq` et `RabbitMQ.Client`) ;
- `:118-122` (configuration dupliquée de `CreateHost`, `:53-64`).

**Reference** : conventions de test de `CLAUDE.md` (`Given_When_Then` : le `Then` décrit ce qui est vérifié) ; règle 5 ; lisibilité
**Constat** :

- **Assertion manquante** : T2 configure le `nack` avec `It.IsAny<bool>()` pour `requeue` et ne vérifie que l'instant du `nack` et l'absence d'ack. Avec la mutation M3 (`requeue: false`), T2 reste **vert**. Le comportement est néanmoins couvert par T1 (`:140`, `Verify(BasicNackAsync(7, false, true))`), qui devient rouge : aucun trou de couverture, mais le nom de T2 promet une vérification qu'il ne fait pas.
- **Résumé périmé** : le résumé de classe (`:16`) annonce seulement « Robustesse du consommateur (REV-01-008) : en-tête de compteur de retry hors norme et options incohérentes ». La classe couvre désormais aussi `ForwardAsync` (REV-01-019).
- **Détails de forme** : `using System.Diagnostics;` est mal placé, et T1 duplique la construction de configuration de `CreateHost` au lieu d'accepter un journal en paramètre.

**Correction attendue** :

- dans T2, ajouter `channel.Verify(c => c.BasicNackAsync(7, false, true, It.IsAny<CancellationToken>()), Times.Once);` ;
- compléter le résumé `:16`, par exemple : « … et transfert d'une copie en échec (REV-01-019 : attente avant le `nack`, canal fermé) » ;
- facultatif : déplacer le `using`, et donner à `CreateHost` un paramètre `ILogger<…>? logger = null` réutilisé par T1 et T2.

**Verification** :

- `grep -c "BasicNackAsync(7, false, true" Healthy.Shared/tests/Healthy.Shared.Infrastructure.Tests/Messaging/RabbitMQIntegrationEventConsumerHostTests.cs` renvoie `2` ;
- en remplaçant localement `requeue: true` par `requeue: false` à `RabbitMQIntegrationEventConsumerHost.cs:401`, T1 **et** T2 sont rouges (puis restaurer) ;
- `grep -n "REV-01-019" …/RabbitMQIntegrationEventConsumerHostTests.cs` renvoie la ligne du résumé de classe en plus de `:110` et `:146` ;
- Infrastructure.Tests reste à 69 tests verts.

**Decision** : A corriger

### REV-01-024 — Arrêt de l'hôte pendant l'attente de 1 s : journal `Critical` trompeur

**Gravite** : Mineur
**Emplacement** :

- `Healthy.Shared/src/Healthy.Shared.Infrastructure/Messaging/RabbitMQIntegrationEventConsumerHost.cs:398` (`Task.Delay` sans jeton) ;
- `:403-409` (second `Critical` : « the consumer of this subscription is stopped on this instance until the application restarts ») ;
- `:463-474` (`StopAsync` ferme les canaux) ;
- note `docs/realisation/implementation-notes/iteration-01.md:314` (« l'attente de 1 s n'est pas injectable »).

**Reference** : REV-01-019 (le journal doit décrire l'état réel) ; revue 3, « Points vérifiés » (arrêt de l'hôte)
**Constat** :

- **Enchaînement** : si `StopAsync` survient pendant l'attente de 1 s (cas résiduel en cours pendant un déploiement), il ferme le canal de l'abonnement (`:469`). L'attente n'est pas annulable, et le `nack` qui la suit vise un canal fermé.
- **Avant le correctif** : l'exception sortait silencieusement.
- **Depuis le correctif** : le second `Critical` annonce un consommateur « arrêté jusqu'au redémarrage de l'application », alors que l'application **est** en train de s'arrêter normalement.
- **Conséquences** : aucune sur les données (le message est remis en file par le courtier) ni sur l'arrêt (retard d'au plus environ 1 s, déjà relevé par la revue 3, `StopAsync` 1 130 ms). Seule une alerte d'exploitation fausse peut survenir, dans un cas lui-même rare.
- **Mesure** : non faite par le relecteur. L'analyse repose sur la lecture du code et sur l'ordre de fermeture mesuré par la revue 3.

**Correction attendue** (au choix) :

1. **Code** : poser un indicateur d'arrêt dans `StopAsync` (par exemple un `CancellationTokenSource _stopping` annulé en tête de `StopAsync`). Le passer à `Task.Delay(RequeueDelayOnCopyFailure, _stopping.Token)`, en attrapant `OperationCanceledException`. Dans le `catch` du `nack`, journaliser en `Information` (« host stopping; the broker requeues the message ») si l'arrêt est demandé, sinon en `Critical` comme aujourd'hui. Ajouter un test unitaire : `StopAsync` appelé pendant `ForwardAsync`, puis aucun journal `Critical` « consumer of », et une durée nettement inférieure à 1 s.
2. **Ou documentation seule** : ajouter au runbook (`:75`) que ce second `Critical`, émis pendant un arrêt ou un redémarrage de l'instance, est sans objet. Consigner l'écart dans la note (« Écarts et décisions de la revue 3 »).

**Verification** :

- option 1 : le nouveau test est rouge sur le code actuel et vert après ; T1 et T2 restent verts ; la suite d'intégration reste à 24 tests verts ;
- option 2 : `grep -n "arrêt" docs/RUNBOOKS.md` renvoie une ligne qui cite le journal `Could not nack`.

**Decision** : A corriger (ou écarter par écrit dans la note : impact limité à la journalisation)

## Points verifies sans remarque

- **Ordre copie puis ack, pas de perte** : inchangé par REV-01-019. Le `try/catch` n'entoure que le `nack`, et l'ack reste conditionné à une copie confirmée (`:383-392`).
- **Cas « copie confirmée mais ack en échec »** : il mène au même `catch`, avec un premier `Critical` (« Could not publish the copy ») inexact. C'est un comportement **préexistant** : l'ack était déjà dans ce `try` à la revue 3. Le doublon at-least-once (même `MessageId`) a déjà été relevé et accepté par la revue 3.
- **Isolation entre files** : un canal par abonnement ; ni l'attente ni l'arrêt d'un consommateur ne touchent les autres files.
- **Visibilité `internal`** : limitée à l'assembly et à `Healthy.Shared.Infrastructure.Tests` (`InternalsVisibleTo`) ; aucune API publique ne change.
- **Langue** : le XML ajouté (`:362-365`) et les résumés des tests (`:96`, `:109-113`, `:145-147`) sont en français. Le message de journal (`:408`), le commentaire `//` (`:405-406`) et les noms de code sont en anglais, comme le veut `CLAUDE.md`.
- **Nommage** : T1 et T2 suivent `Given_When_Then`, réserve faite de REV-01-023 pour T2.
- **Plan** : la limite ne contredit ni D11 (plan `:94`) ni la Task 8 Step 2 (`:324`, « Échec de la republication : `BasicNackAsync(requeue: true)` ») : le `nack` est tenté dans tous les cas, et quand il échoue, le courtier assure le requeue.
- **Statuts** : `PLAN_DE_TRAVAIL.md:255-257` (5.B.4 à 5.B.6) indiquent « en attente de revue et de CI ». Ces lignes sont inchangées depuis `3d89823`, hors périmètre des revues 3 et 4, et restent lisibles : la relecture de l'utilisateur est due. Remarque sans constat.
- **CI** : aucun nouveau projet de tests ; `ci.yml` n'avait pas à changer.

## Prêt à commiter

Avec réserve des conditions 1 et 2 : **oui**, une fois REV-01-022 à 024 traités ou écartés par écrit. `git status --short` liste **33 entrées**, plus le présent document :

- **Code** (11) : `Healthy.Shared/src/Healthy.Shared.Application/Common/IMessagePublisher.cs`, `…/Common/IOutboxWriter.cs`, `Healthy.Shared/src/Healthy.Shared.Infrastructure/Healthy.Shared.Infrastructure.csproj`, `…/Messaging/IntegrationEventConsumerBuilder.cs`, `…/Messaging/IntegrationEventConsumerOptions.cs`, `…/Messaging/RabbitMQIntegrationEventConsumerHost.cs`, `…/Messaging/RabbitMQMessagePublisher.cs`, `…/Outbox/EfCoreOutboxStore.cs`, `…/Outbox/IOutboxStore.cs`, `…/Outbox/OutboxProcessorHostedService.cs`, `Healthy.Shared/src/Healthy.Shared.IntegrationEvents/IntegrationEventJson.cs`.
- **Tests modifiés** (6) : `Healthy.Shared/tests/Healthy.Shared.Infrastructure.IntegrationTests/Infrastructure/OutboxTestData.cs`, `…/Messaging/ConsumerRetryAndDlqTests.cs`, `…/Messaging/PublisherReliabilityTests.cs`, `Healthy.Shared/tests/Healthy.Shared.Infrastructure.Tests/Messaging/IntegrationEventConsumerBuilderTests.cs`, `…/Outbox/OutboxProcessorLeaseGuardTests.cs`, `Healthy.Shared/tests/Healthy.Shared.Testing/Messaging/RabbitMqTestClient.cs`.
- **Tests nouveaux, non suivis** (3) : `Healthy.Shared/tests/Healthy.Shared.Infrastructure.IntegrationTests/Outbox/OutboxStoreLeaseOwnershipTests.cs`, `Healthy.Shared/tests/Healthy.Shared.Infrastructure.Tests/Messaging/IntegrationEventJsonTests.cs`, `Healthy.Shared/tests/Healthy.Shared.Infrastructure.Tests/Messaging/RabbitMQIntegrationEventConsumerHostTests.cs`.
- **Documentation** (10) : `README.md`, `docs/PLAN_DE_TRAVAIL.md`, `docs/RUNBOOKS.md`, `docs/events/catalogue-evenements.md`, `docs/realisation/README.md`, `docs/realisation/implementation-notes/iteration-01.md`, `docs/realisation/recette/iteration-01.md`, `docs/realisation/recette/matrice-tracabilite.md`, `planning/README.md`, `planning/iteration-01-messagerie-fiable.md`.
- **Revues, non suivies** (4) : `docs/realisation/revues/iteration-01-revue-1.md`, `-revue-2.md`, `-revue-3.md` et le présent `-revue-4.md`. Ce sont des pièces de la trace (`CLAUDE.md`, « Organisation ») : elles doivent être commitées.

**Rien à exclure** :

- aucun fichier temporaire, artefact de mutation ou sortie de test dans l'arbre ;
- les `bin`/`obj` produits par le build sont ignorés (`git status` inchangé avant et après les exécutions Windows) ;
- `CLAUDE.md`, `.claude/` et `ci.yml` ne sont pas modifiés.

Hors dépôt : la copie WSL `~/hs-it`, prévue par `CLAUDE.md`, est conservée ; la copie de mutation `~/hs-it-rev04` et ses scripts ont été supprimés.

Rappel : messages en anglais au format Conventional Commits, corps `Iteration 01 (tasks 1b to 11)` ou équivalent (règle 2).
