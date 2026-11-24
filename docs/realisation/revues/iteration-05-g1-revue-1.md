# Iteration 05 - Groupe 1 (taches 1 a 2) - Revue 1

**Base** : `f17a688` (rien n'est commité : diff `git diff f17a688` sur 3 fichiers suivis, plus les fichiers non suivis `Healthy.Shared/tests/Healthy.Shared.Application.Tests/Characterization/` (3 fichiers) et `docs/realisation/implementation-notes/iteration-05.md`) · **Relecteur** : sous-agent relecteur · **Verdict** : Corrections requises

> Revue réalisée le 24/11/2026 sur la branche `iteration/05_replace_mediatr`.
>
> - **Périmètre** : plan `planning/iteration-05-remplacement-mediatr.md`, Tasks 1 et 2 (point d'arrêt 1), décisions D1 à D11, critères d'acceptation ; `docs/PLAN_DE_TRAVAIL.md` § chantier 4 (étape 4.1) ; `CLAUDE.md` ; note `docs/realisation/implementation-notes/iteration-05.md` ; section « Iteration 05 » de `docs/realisation/README.md`.
> - **Code caractérisé, relu** : `Healthy.Shared.Application/Behaviors/{Logging,Validation,ApplicationRetry}Behavior.cs`, `Healthy.Shared.Infrastructure/Resilience/ApplicationRetryPipeline.cs` et `ApplicationRetryOptions.cs`, `Healthy.Shared.Domain/Common/Result.cs` (`FromError`) et `Error.cs`, `Healthy.Shared.Application/Logging/LogPropertyNames.cs`, `Common/{ICommand,ICommandHandler,IQuery,IQueryHandler}.cs`, `DependencyInjection.cs` des couches Application des 7 services.
> - **Numérotation** : première revue de l'itération 05, points `REV-05-001` et suivants.

## Synthese

Les tâches 1 et 2 sont réalisées. La note est initialisée (base, D1 à D11, correspondance Task -> étape du PLAN, avancement), la référence de tests est relevée par solution (1071 unitaires, 246 intégration sous WSL), la section README est ajoutée et le plan est coché. La caractérisation suit la consigne : une classe de base abstraite `PipelineCharacterizationTests` (20 `[Fact]`) sans `using MediatR` ni `using Healthy.Shared.Application.Common`, une sous-classe `sealed` `MediatRPipelineCharacterizationTests` qui reproduit exactement l'enregistrement des services (`AddMediatR` puis Logging, Validation, ApplicationRetry), avec le vrai `ApplicationRetryPipeline` (Polly). Les assertions sont fortes dans l'ensemble : `Error` comparé par égalité de record, `ShouldBeSameAs` sur l'exception propagée, `FailuresBeforeSuccess = 1` dans les cas « pas de retry », qui fait passer à 2 le nombre d'appels si un retry avait lieu, et nombre exact d'appels du handler.

Le relevé du Step 1 est exact au regard du code, à une imprécision de formulation près (REV-05-007). L'ordre, le périmètre du retry, les exceptions transitoires, la forme du `Result` d'échec, les gabarits et propriétés de log et la catégorie ont été vérifiés ligne à ligne. L'enregistrement est identique dans les 7 `DependencyInjection.cs`, et aucun autre `IPipelineBehavior`, pré- ou post-processeur n'existe hors tests.

**Validations rejouées par le relecteur** (poste Windows, arbre de travail non commité) :

| Commande | Résultat |
| --- | --- |
| `dotnet test Healthy.Shared/Healthy.Shared.slnx --filter "Category!=Integration"` | Vert : **286 tests, 285 réussis, 1 ignoré (5.A.7), 0 échec** (Domain 51, Application 49, Web 14, Architecture 42 dont 1 ignoré, Infrastructure 130). Conforme à la note (265 -> 286, +21) |
| `dotnet test Healthy.Shared/tests/Healthy.Shared.Application.Tests --no-build`, 3 exécutions supplémentaires | 49/49 à chaque fois (305 à 354 ms) : pas d'instabilité constatée |
| `dotnet build Healthy.Shared/tests/Healthy.Shared.Application.Tests --no-incremental` | 0 avertissement |

Tests d'intégration non rejoués : le diff ne touche aucun projet d'intégration, et Docker n'est disponible que sous WSL.

Robustesse : pas de risque de test instable identifié. Le retry tourne avec `InitialDelayMs = 1`, et le backoff exponentiel avec jitter reste de l'ordre de quelques millisecondes, sans aucune assertion sur le temps. La seule assertion temporelle (`ElapsedMilliseconds >= 20` pour un `Task.Delay(30)`) garde une marge suffisante, même avec la résolution d'horloge de Windows (15,6 ms). Chaque test construit son propre conteneur et son propre `CapturingLoggerProvider`, donc rien n'est partagé entre tests parallèles.

Deux points majeurs sont relevés. D'abord, l'ordre Validation -> Retry n'est pas observable : une inversion des décorateurs en Task 3 resterait verte (REV-05-001). Ensuite, la classe de base n'a pas de dépendance directe, mais les types qu'elle manipule implémentent les interfaces MediatR de `Common`. `CharacterizationTypes.cs` devra donc être modifié en Task 3 et en Task 13, ce que ni la note ni le plan ne disent (REV-05-002). S'y ajoutent cinq points mineurs (REV-05-003 à REV-05-007). Aucun point bloquant.

## Points

### REV-05-001 — L'ordre Validation -> Retry n'est pas figé par la caractérisation

**Gravite** : Majeur
**Emplacement** : `Healthy.Shared/tests/Healthy.Shared.Application.Tests/Characterization/PipelineCharacterizationTests.cs:343-402` ; `docs/realisation/implementation-notes/iteration-05.md:137`
**Reference** : plan, D2 (« Ordre des décorateurs identique à l'existant : Logging → Validation → Retry → handler ») et Task 2 Step 1 (« l'ordre exact du pipeline ») ; consigne de la Task 2 (« ordre du pipeline observable ») ; risque « Différence subtile de comportement (logs, retry) ».
**Constat** : la section « Ordre du pipeline (observable) » prouve deux relations. Logging est externe à Validation (un échec de validation produit [START]/[END], tests `:345-369`) et Logging est externe à Retry (un seul [START]/[END] pour trois appels, tests `:371-402`). Aucune assertion ne distingue en revanche Validation externe à Retry de Retry externe à Validation. Les validateurs ne comptent pas leurs exécutions, et `Given_InvalidCommandAndTransientHandler_When_Sent_Then_NoAttemptIsMade` (`:256-266`) reste vert dans les deux ordres, puisqu'un échec de validation est un `Result` et non une exception, donc n'est jamais retenté. Si la Task 3 enregistrait les décorateurs dans l'ordre Logging -> Retry -> Validation, les 20 tests resteraient verts alors que les validateurs (parfois asynchrones et accédant à la base dans les services) seraient rejoués à chaque tentative. La note (`:137`) annonce un « ordre observable » sans signaler ce trou.
**Correction attendue** : rendre l'exécution des validateurs observable, par exemple un compteur `ValidationCalls` sur `HandlerProbe`, incrémenté par une règle `Must`, ou un validateur qui reçoit la sonde par constructeur (enregistré comme les autres dans `CreateHarness`). Ajouter dans la classe de base un test `Given_CommandRetriedAfterTransientFailures_When_Sent_Then_ValidatorsRunOnlyOnce` : commande valide, deux `TimeoutException`, puis `Probe.Calls == 3` et `Probe.ValidationCalls == 1`. Compléter la phrase « ordre observable » de la note.
**Verification** : `dotnet test Healthy.Shared/tests/Healthy.Shared.Application.Tests --filter "FullyQualifiedName~Characterization"` est vert. Mutation temporaire : inverser les lignes `ValidationBehavior` et `ApplicationRetryBehavior` dans `MediatRPipelineCharacterizationTests.ConfigurePipeline` doit faire échouer le nouveau test (`ValidationCalls` vaut 3), puis on rétablit l'ordre.
**Decision** : A corriger
**Correction** : Compteur `ValidationCalls` sur `HandlerProbe` (règle `Must` du validateur de `CharacterizationCommand`) et test de la classe de base `Given_CommandRetriedAfterTransientFailures_When_Sent_Then_ValidatorsRunOnlyOnce` (3 appels, 1 validation). Mutation (inversion Validation / Retry dans la sous-classe MediatR) : le test échoue, puis ordre rétabli. Note complétée.

### REV-05-002 — Réutilisation contre les décorateurs : `CharacterizationTypes.cs` dépend des interfaces MediatR de `Common`, adaptation en Task 3 et Task 13 non consignée

**Gravite** : Majeur
**Emplacement** : `Healthy.Shared/tests/Healthy.Shared.Application.Tests/Characterization/CharacterizationTypes.cs:2`, `:13`, `:19`, `:25`, `:100-123` ; `docs/realisation/implementation-notes/iteration-05.md:139` ; `planning/iteration-05-remplacement-mediatr.md:216`
**Reference** : consigne de la Task 2 (« La Task 3 devra pouvoir ajouter une sous-classe "décorateurs" sans modifier les tests ») ; plan, Task 3 Step 4, Task 13 (Files « Delete … anciennes `Common/{ICommand,ICommandHandler,IQuery,IQueryHandler}.cs` ») et critère « Tests de caractérisation identiques » ; `CLAUDE.md`, « Façon de travailler » 4 (écart consigné dans la même tâche).
**Constat** : la classe de base n'a aucune dépendance MediatR ni `Common` et survivra telle quelle à la Task 13. Ses méthodes abstraites sont cependant typées par `CharacterizationCommand`, `CharacterizationValueCommand` et `CharacterizationQuery`, qui implémentent `Healthy.Shared.Application.Common.ICommand`, `ICommand<>` et `IQuery<>`, donc `MediatR.IRequest<>`. Leurs handlers implémentent `Common.ICommandHandler<>` et `IQueryHandler<,>` avec la méthode `Handle`. Une sous-classe « décorateurs » ne peut fonctionner sans changer ces types. Les décorateurs ne voient que `Cqrs.ICommandHandler<,>` et `HandleAsync` (D1, D5, D9), et Scrutor ne trouvera aucun handler à scanner. Il faudra donc, en Task 3, faire implémenter aux trois messages les interfaces `Cqrs` en plus de celles de `Common` (alias de `using` nécessaires, mêmes noms dans deux espaces de noms) et ajouter `HandleAsync` aux trois handlers. En Task 13, il faudra retirer de ce fichier les interfaces `Common` et les méthodes `Handle`, faute de quoi le projet ne compilera plus. La note (`:139`) dit seulement « ajouteront une sous-classe pour les décorateurs sans modifier la classe de base ». Le plan, Task 13 (`:216`), ne prévoit que le « retrait de la variante MediatR ». Le fichier qui casse à la suppression des interfaces n'est cité nulle part, contrairement à `CqrsConventions.cs` et `FaultyTypes.cs`, que le plan signale explicitement.
**Correction attendue** : consigner dans la note (Task 2, Step 2, et section « Écarts au plan ») que la classe de base est réutilisable telle quelle, mais que `CharacterizationTypes.cs` sera adapté. En Task 3, les messages implémentent les interfaces `Common` et `Cqrs`, et les handlers exposent `Handle` et `HandleAsync`, sans modifier aucune assertion. En Task 13, l'implémentation `Common` et les `Handle` sont retirés. Ajouter `CharacterizationTypes.cs` à la liste « Modify » de la Task 13 du plan, et préciser en Task 3 Step 4 que seuls les types de test sont adaptés. Le plan n'est modifié qu'avec l'accord de l'orchestrateur ; à défaut, la consignation dans la note suffit.
**Verification** : `grep -n "CharacterizationTypes" docs/realisation/implementation-notes/iteration-05.md planning/iteration-05-remplacement-mediatr.md` renvoie la mention de l'adaptation en Task 3 et en Task 13.
**Decision** : A corriger
**Correction** : Consigné dans la note (Step 2, Écarts, Corrections post-revue 1) et dans le plan : Task 3 Step 4 (adaptation de `CharacterizationTypes.cs` aux interfaces `Cqrs` / `HandleAsync`, sans toucher aux tests de la base) et Task 13 (suppression de la variante MediatR et des éléments `Common` / MediatR de `CharacterizationTypes.cs`).

### REV-05-003 — Test D11 vacuement vert si aucun log n'est émis

**Gravite** : Mineur
**Emplacement** : `Healthy.Shared/tests/Healthy.Shared.Application.Tests/Characterization/MediatRPipelineCharacterizationTests.cs:51-52`
**Reference** : plan, D11 (catégorie de log, écart accepté, « à consigner dans la note et la caractérisation ») ; méthode de revue (« pas de test vacuement vert »).
**Constat** : `harness.PipelineLogs.ShouldAllBe(e => e.Category == "...LoggingBehavior")` réussit sur une collection vide. Si `LoggingBehavior` n'était plus enregistré ou n'émettait rien, ce test resterait vert. Le défaut sera recopié dans la future assertion de la variante à décorateurs (`Logging...HandlerDecorator`) si le modèle est repris.
**Correction attendue** : ajouter `harness.PipelineLogs.Count.ShouldBe(2);` avant `ShouldAllBe`, et appliquer la même forme dans la future variante à décorateurs.
**Verification** : mutation temporaire, retrait de la ligne `LoggingBehavior` dans `ConfigurePipeline` : `Given_MediatRPipeline_When_Sent_Then_LogCategoryIsLoggingBehavior` doit échouer, puis on rétablit.
**Decision** : A corriger
**Correction** : `PipelineLogs.Count.ShouldBe(2)` ajouté avant `ShouldAllBe` dans le test D11 ; la forme est reprise dans le plan (Task 3 Step 4) pour la variante à décorateurs.

### REV-05-004 — Gabarits [END] et [ERROR] figés seulement par leur préfixe

**Gravite** : Mineur
**Emplacement** : `Healthy.Shared/tests/Healthy.Shared.Application.Tests/Characterization/PipelineCharacterizationTests.cs:283`, `:293`, `:301`, `:333`, `:340`
**Reference** : plan, D11 (« les messages, niveaux et propriétés (`LogPropertyNames`) restent identiques ») ; Task 2 Step 2 (« logs : début, fin, durée, `RequestName` ») ; `LoggingBehavior.cs:27`, `:40`, `:53`.
**Constat** : seul le message [START] est comparé exactement (`:291`). [END] et [ERROR] sont vérifiés par `Template.ShouldStartWith(...)` et `Message.ShouldContain("Completed in")` ou `("Failed after")`. Un décorateur qui changerait le gabarit, par exemple `Completed in {ElapsedMilliseconds} ms`, `Failed after …ms.` ou un autre ordre de propriétés, passerait la caractérisation, alors que D11 garantit des messages identiques. Ce changement casserait les requêtes de logs existantes (Seq, Elasticsearch).
**Correction attendue** : asserter l'égalité exacte des gabarits, par exemple `start.Template.ShouldBe("[START] {RequestName} {RequestId} {CorrelationId}")`, `end.Template.ShouldBe("[END] {RequestName} {RequestId} {CorrelationId} Completed in {ElapsedMilliseconds}ms")` et `error.Template.ShouldBe("[ERROR] {RequestName} {RequestId} {CorrelationId} Failed after {ElapsedMilliseconds}ms")`. Ajouter éventuellement `end.Message.ShouldBe($"... Completed in {elapsed}ms")`.
**Verification** : tests verts. Mutation temporaire : ajouter une espace avant `ms` dans le gabarit [END] de `LoggingBehavior.cs:40` fait échouer `Given_SuccessfulCommand_When_Sent_Then_LogsStartThenEndWithStructuredProperties`, puis on rétablit.
**Decision** : A corriger
**Correction** : Gabarits [START], [END] et [ERROR] comparés exactement par des constantes de la classe de base, dans tous les tests de logs ; messages [START] et [END] comparés exactement, [ERROR] par début et fin.

### REV-05-005 — Deux chemins du pipeline non caractérisés : échec métier renvoyé par le handler, message sans validateur

**Gravite** : Mineur
**Emplacement** : `Healthy.Shared/tests/Healthy.Shared.Application.Tests/Characterization/PipelineCharacterizationTests.cs:79-81` (les trois messages ont un validateur) ; `CharacterizationTypes.cs:65-96` (`HandlerProbe` ne sait renvoyer qu'un succès)
**Reference** : plan, Task 2 Step 1 et risque « Différence subtile de comportement (logs, retry) » ; `ValidationBehavior.cs:18-21` (aucun validateur -> `next`) ; `ApplicationRetryPipeline.cs:31` (`ShouldHandle` sur exceptions uniquement) ; `ApplicationRetryBehavior.cs:9` (« does not retry on … business rule failures »).
**Constat** : deux comportements que les décorateurs devront reproduire ne sont pas couverts. Le premier est l'échec métier : un handler qui renvoie `Result.Failure(...)`, le cas d'échec le plus courant dans les services, doit voir son `Result` renvoyé tel quel, sans nouvelle tentative, avec un [END]. Un `RetryCommandHandlerDecorator` qui traiterait `IsFailure` comme transitoire passerait la caractérisation. Le second est le message sans validateur : la note le relève (`iteration-05.md:117`), mais aucun test ne le fige, alors que de nombreux messages des services n'ont pas de validateur. Ajouter un message plus tard obligerait à modifier l'API abstraite de la classe de base, ce que la consigne veut éviter après la Task 2.
**Correction attendue** : (a) ajouter à `HandlerProbe` une option d'échec métier (par exemple `BusinessFailure : Error?`), puis un test : commande `Result` en échec métier, `Calls == 1`, `result.Error` identique, logs [START]/[END], aucun avertissement de retry. (b) ajouter un message de test sans validateur (par exemple `CharacterizationUnvalidatedCommand` et sa méthode d'envoi abstraite), puis un test : handler appelé une fois, succès. Faire les deux avant la Task 3, pour que l'API de la classe de base soit stable.
**Verification** : `dotnet test Healthy.Shared/tests/Healthy.Shared.Application.Tests --filter "FullyQualifiedName~Characterization"` est vert, avec 2 tests de plus dans la classe de base. La note est mise à jour (« Cas couverts », décompte des tests).
**Decision** : A corriger
**Correction** : `HandlerProbe.BusinessFailure` + test d'échec métier (1 appel, `Error` identique, [START]/[END], aucun avertissement de retry) ; `CharacterizationUnvalidatedCommand`, son handler, `SendUnvalidatedCommandAsync` abstraite et test du message sans validateur, tous dans la classe de base.

### REV-05-006 — `using MediatR;` inutile dans `CharacterizationTypes.cs`

**Gravite** : Mineur
**Emplacement** : `Healthy.Shared/tests/Healthy.Shared.Application.Tests/Characterization/CharacterizationTypes.cs:4`
**Reference** : plan, Task 13 (suppression du package) et critère « Aucune référence à `MediatR` dans le code » ; consigne de la Task 2 (types indépendants de MediatR autant que possible).
**Constat** : le fichier n'utilise aucun type de l'espace de noms `MediatR`. Les messages et handlers passent par `Healthy.Shared.Application.Common`, et `Handle` est implémentée à travers les interfaces de `Common`. Ce `using` ajoute une occurrence de `MediatR` hors de la sous-classe dédiée et rendra le fichier non compilable en Task 13, sans nécessité.
**Correction attendue** : supprimer `using MediatR;` (ligne 4).
**Verification** : `dotnet build Healthy.Shared/tests/Healthy.Shared.Application.Tests` réussit ; `grep -n "MediatR" Healthy.Shared/tests/Healthy.Shared.Application.Tests/Characterization/CharacterizationTypes.cs` ne renvoie plus rien.
**Decision** : A corriger
**Correction** : `using MediatR;` supprimé de `CharacterizationTypes.cs`.

### REV-05-007 — Note : justification de l'écart de référence de projet attribuée au plan, formulation imprécise sur la validation, échec d'intégration non identifié

**Gravite** : Mineur
**Emplacement** : `docs/realisation/implementation-notes/iteration-05.md:147`, `:117`, et la remarque sous le tableau « Référence : tests d'intégration (WSL) »
**Reference** : `CLAUDE.md`, « Façon de travailler » 4 (écarts consignés exactement) ; plan, Task 1 Step 2 (référence de tests, base du critère d'acceptation).
**Constat** :
- `:147` affirme que « Le plan demande un `IApplicationRetryPipeline` réel pour la caractérisation ». Le plan ne dit pas cela : la Task 2 parle de « tests boîte noire sur le pipeline MediatR actuel », et la Task 3 Step 2 de « Retry : utilise `IApplicationRetryPipeline` ». L'écart lui-même est **acceptable** : seul le vrai pipeline Polly caractérise le retry réel, transitoires compris, et l'emplacement des tests est imposé par le plan. Mais il est mal justifié, et la note ne dit pas qu'il amène aussi EF Core et Npgsql par transitivité dans `Healthy.Shared.Application.Tests`, ni que la référence ne disparaît pas en Task 13, puisque le décorateur de retry utilisera encore l'implémentation d'Infrastructure.
- `:117` : « tous les validateurs sont exécutés en parallèle (`Task.WhenAll`) ». En réalité, les `ValidateAsync` sont lancés l'un après l'autre par `Select` (`ValidationBehavior.cs:25-26`) puis attendus ensemble, et les validateurs synchrones s'exécutent séquentiellement. C'est le comportement à reproduire, pas un vrai parallélisme.
- Référence d'intégration : « 1 test sur 38 a échoué (nom non relevé) » pour Shared. La référence comporte donc un échec non identifié, ce qui rendra difficile, en Task 13, de distinguer une régression d'une instabilité connue.
**Correction attendue** : réécrire `:147` (« choix d'implémentation : le retry réel (Polly) est caractérisé, d'où la référence ; Polly, EF Core et Npgsql arrivent par transitivité ; la référence reste après la Task 13 »). Remplacer « exécutés en parallèle » par « lancés successivement puis attendus ensemble (`Task.WhenAll`), erreurs agrégées dans l'ordre des validateurs ». Pour l'échec d'intégration, l'inscrire comme réserve à lever et prévoir, au prochain passage sous WSL, `--logger "trx"` (ou `--logger "console;verbosity=normal"`) pour relever le nom du test s'il réapparaît.
**Verification** : relecture de la note. `grep -n "Le plan demande un" docs/realisation/implementation-notes/iteration-05.md` ne renvoie plus rien.
**Decision** : A corriger
**Correction** : Justification de l'écart de référence de projet réécrite, « en parallèle » remplacé par « lancés successivement puis attendus ensemble », échec d'intégration inscrit comme réserve non identifiable a posteriori (tests d'intégration non relancés) et dans « Limites restantes », à surveiller en Task 5 avec une sortie console détaillée.

## Points verifies sans remarque

- **Task 1, Step 1** : note créée avec la base `f17a688`, D1 à D11 recopiées fidèlement depuis le plan, tableaux d'avancement par service et par tâche, et validations attendues. Section « Iteration 05 » de `docs/realisation/README.md` rédigée en français, avec contrats, absence de cahier de recette justifiée (D11, recette en Task 14) et lien vers la note. Ligne de statut 05 ajoutée et ligne « 06 à 08 » ajustée.
- **Task 1, Step 2** : référence unitaire par solution (total 1071, 8 ignorés 5.A.7), cohérente avec la fin de l'itération 04. Le détail Shared (51 + 28 + 130 + 42 + 14 = 265) est arithmétiquement juste. Après modification, le relecteur constate 286 (Application 28 -> 49), comme dans la note. Référence d'intégration consignée par solution (246), sous réserve de REV-05-007.
- **Task 1, Step 3** : correspondance Task -> étape du PLAN exacte, avec l'inversion Notification et Appointment (D7) signalée.
- **Task 2, Step 1, relevé exact** :
  - ordre Logging -> Validation -> Retry, vérifié dans les 7 `DependencyInjection.cs` (Appointment, Billing, Patient, Staff `:24-26` ; Inventory, MedicalRecords `:18-20` ; Notification `:29-31`), sans aucun autre `IPipelineBehavior` hors tests ;
  - retry limité aux commandes (`ApplicationRetryBehavior.cs:20-23`, `:32-38`) ;
  - exceptions transitoires (`ApplicationRetryPipeline.cs:52-67`), y compris `OperationCanceledException` exclue et la récursion sur `DbUpdateException` ;
  - `MaxRetryAttempts = 3` et `InitialDelayMs = 500` (`ApplicationRetryOptions.cs:13`, `:18`), avertissement `OnRetry` ;
  - forme du `Result` d'échec (`ValidationBehavior.cs:33-46`, `Result.cs:42-56`, `Error.cs:23-24`) ;
  - gabarits et propriétés de log (`LoggingBehavior.cs:22-58`, `LogPropertyNames.cs`) ;
  - catégorie `Healthy.Shared.Application.Behaviors.LoggingBehavior`, confirmée par le test D11 vert ;
  - contrainte `where TResult : Result` correctement reportée à la vérification de la Task 3.
- **Task 2, Step 2, structure** :
  - classe de base abstraite sans `using MediatR` ni `using …Common` ;
  - sous-classe `sealed` configurée comme les services ;
  - un seul test propre à la variante (D11) ;
  - API abstraite (`ConfigurePipeline`, trois `Send*Async`) implémentable par une sous-classe à décorateurs : la classe de base elle-même survivra à la Task 13 (voir REV-05-002 pour les types).
- **Cas minimaux de la consigne** : tous présents.
  - Commande invalide, échec de forme exacte (`Error` comparé par égalité), handler non appelé.
  - Commandes `Result` et `Result<T>`.
  - Requête invalide, avec le type `Result<string>` vérifié.
  - Deux transitoires, puis succès à la 3e tentative (deux variantes).
  - Requête avec exception transitoire : aucun retry.
  - Exception non transitoire : aucun retry. Ces deux tests de non-retry sont non vacuement verts grâce à `FailuresBeforeSuccess = 1`.
  - Échec de validation : aucun appel.
  - Logs de succès et d'exception avec leurs propriétés.
  - Ordre Logging/Validation et Logging/Retry, sous réserve de REV-05-001.
- **Robustesse** : pas de délai réel significatif ni de dépendance au jitter de Polly (aucune assertion de durée sur le retry). Une seule borne temporelle (`>= 20` pour 30 ms), avec une marge suffisante. Conteneur et capture de logs propres à chaque test. Quatre exécutions vertes consécutives.
- **Conventions** (`CLAUDE.md`) : nommage `Given_When_Then`, xUnit + Shouldly + Moq, `///` et commentaire du `.csproj` en français, messages de validation et noms de code en anglais, classes `sealed`. Les tests existants `Common/*BehaviorTests.cs` ne sont pas modifiés ; aucun test n'est supprimé ni affaibli.
- **Écart de référence de projet** (`Healthy.Shared.Application.Tests.csproj` -> `Healthy.Shared.Infrastructure`) : acceptable et consigné. Aucune règle d'architecture ne porte sur les projets de tests, aucun package n'est ajouté et aucun code de production n'est modifié. La justification est à corriger (REV-05-007).
- **CI** : aucun projet de tests d'intégration créé, donc pas d'ajout au job `integration` de `ci.yml`. Le nouveau code est exécuté par le job `backend` (solution Shared, filtre `Category!=Integration`).
- **Plan** : seules les cases des Tasks 1 et 2 sont cochées, sans autre modification du plan.
