# Iteration 05 - Notes de realisation

Remplacement de MediatR par des handlers injectés directement et un pipeline transverse (Logging, Validation, Retry) porté par des décorateurs, sans changement de comportement. Plan : [planning/iteration-05-remplacement-mediatr.md](../../../planning/iteration-05-remplacement-mediatr.md).

## Portée

Réaliser les étapes 4.1 à 4.10 du chantier 4 de `docs/PLAN_DE_TRAVAIL.md` et activer la règle d'architecture 5.A.7. Migration en un seul bloc mais incrémentale : MediatR et décorateurs coexistent le temps de migrer les services un par un (Billing, Patient, Staff, Inventory, MedicalRecords, Notification, Appointment), MediatR est supprimé en fin d'itération. Exclu : toute évolution fonctionnelle.

## Decisions initiales

**Référence de base** : `f17a688` (commit du plan révisé après analyse du code, sur `develop` après la fusion de la PR #7 `iteration/04-tests-architecture`, `cf558e9`). Elle délimite le diff à relire.

Décisions du plan (voir « Choix de cadrage » du plan), reprises telles quelles :

| ID | Décision | Statut |
| --- | --- | --- |
| D1 | Nouvelles abstractions dans `Healthy.Shared.Application.Cqrs` (`ICommand`, `ICommand<TResult>`, `IQuery<TResult>`, `ICommandHandler<TCommand>`, `ICommandHandler<,>`, `IQueryHandler<,>`, `IDomainEventHandler<>`) ; `ICommandHandler<TCommand>` dérive de `ICommandHandler<TCommand, Result>` ; les anciennes (`Common.*`, liées à `IRequest`) restent jusqu'à la Task 13 | Plan |
| D2 | Ordre des décorateurs identique à l'existant : Logging -> Validation -> Retry -> handler ; Retry sur les commandes uniquement ; Logging et Validation sur commandes et requêtes ; le comportement relevé en Task 2 fait foi | Plan |
| D3 | Enregistrement via Scrutor (`Scan` + `Decorate`), encapsulé dans `services.AddCqrsHandlers(Assembly)` | Plan |
| D4 | Contrôleurs : handler injecté dans l'action (`[FromServices] ICommandHandler<...> handler`) | Plan |
| D5 | Méthode `Task<TResult> HandleAsync(TCommand command, CancellationToken cancellationToken)` | Plan |
| D6 | Pendant la coexistence, `DomainEventDispatcher` appelle les `IDomainEventHandler<T>` et, si `IPublisher` est enregistré, publie aussi via MediatR ; chemin MediatR retiré à la Task 13 | Plan |
| D7 | Ordre de migration : Billing (pilote), Patient, Staff, Inventory, MedicalRecords, Notification, Appointment | Plan |
| D8 | Un commit par service, chacun vert de bout en bout | Plan |
| D9 | Handlers enregistrés seulement sous leurs interfaces à arité 2 (`ICommandHandler<,>`, `IQueryHandler<,>`) et `IDomainEventHandler<>` ; `ICommandHandler<TCommand>` (arité 1) non résolvable ; contrôleurs et handlers d'intégration injectent `ICommandHandler<TCommand, Result>` | Plan |
| D10 | `DomainEventDispatcher` reçoit `IServiceProvider` (et non `IMediator`) ; `IPublisher` optionnel via `GetService` pendant la coexistence | Plan |
| D11 | Écart de comportement accepté : la catégorie de log passe de `LoggingBehavior<,>` à `Logging{Command,Query}HandlerDecorator<,>` ; messages, niveaux et propriétés (`LogPropertyNames`) identiques | Plan |

Correspondance Task -> étape du PLAN (Task 1, Step 3, telle qu'écrite dans le plan) : Task 2 = 4.1 ; Tasks 3-4 = 4.2 ; Task 5 = 4.3 (Billing) ; Task 6 = 4.4 (Patient) ; Task 7 = 4.5 (Staff) ; Task 8 = 4.6 (Inventory) ; Task 9 = 4.7 (MedicalRecords) ; Task 10 = 4.9 (Notification) ; Task 11 = 4.8 (Appointment) ; Task 13 = 4.10 et 5.A.7. L'ordre D7 inverse Notification et Appointment par rapport à la numérotation du PLAN. Les tâches 12 et 14 (vérification, recette) n'ont pas d'étape du PLAN propre.

## Validations attendues

| Quand | Commande |
| --- | --- |
| À chaque tâche de service | `dotnet test Healthy.<S>/Healthy.<S>.slnx --filter "Category!=Integration"` ; `git grep -n "MediatR" -- "Healthy.<S>/*"` (hors tests d'architecture) ; les autres services restent verts |
| Fin de chaque service et de l'itération | tests d'intégration sous WSL (`--filter "Category=Integration"`) |
| Task 13 | `git grep` sans MediatR hors règles d'architecture et leurs preuves ; suite unitaire de toutes les solutions ; `dotnet build healthy.slnx` ; tests d'intégration sous WSL ; nombre de tests comparé à la référence ci-dessous |
| Task 14 | Recette de bout en bout (stack locale) et `Healthy.E2E` |

## Avancement par service

| Service | Statut |
| --- | --- |
| Billing (pilote) | À faire |
| Patient | À faire |
| Staff | À faire |
| Inventory | À faire |
| MedicalRecords | À faire |
| Notification | À faire |
| Appointment | À faire |

## Avancement des tâches

| Tâche | Statut |
| --- | --- |
| Task 1 : note, section README, tests de référence | Fait |
| Task 2 : tests de caractérisation (4.1) | Fait (point d'arrêt 1 : relevé et tests à valider) |
| Task 3 : abstractions et décorateurs (4.2) | À faire |
| Task 4 : dispatcher d'événements de domaine | À faire |
| Task 5 : Billing (4.3) | À faire |
| Tasks 6 à 11 : autres services | À faire |
| Task 12 : vérification | À faire |
| Task 13 : nettoyage et règle 5.A.7 (4.10) | À faire |
| Task 14 : recette et clôture | À faire |

## Task 1 : trace et tests de référence

Note et section de `docs/realisation/README.md` créées. Référence de tests relevée le 24/11/2026 sur la base `f17a688`, **avant toute modification de code**.

### Référence : tests unitaires (sans Docker)

`dotnet test <solution> --filter "Category!=Integration"` sur les 9 solutions suivies par git, hors `healthy.slnx` et `Healthy.E2E/Healthy.E2E.slnx`. Les 8 tests 5.A.7 sont ignorés (`Skip`) : attendu.

| Solution | Total | Réussis | Ignorés | Échecs |
| --- | ---: | ---: | ---: | ---: |
| Shared | 265 | 264 | 1 | 0 |
| Appointment | 216 | 215 | 1 | 0 |
| Billing | 111 | 110 | 1 | 0 |
| Inventory | 95 | 94 | 1 | 0 |
| MedicalRecords | 96 | 95 | 1 | 0 |
| Notification | 54 | 53 | 1 | 0 |
| Patient | 122 | 121 | 1 | 0 |
| Staff | 98 | 97 | 1 | 0 |
| Gateway | 14 | 14 | 0 | 0 |
| **Total** | **1071** | **1063** | **8** | **0** |

Identique au total de fin d'itération 04 (1071). Détail Shared : Domain 51, Application 28, Infrastructure 130, Architecture 42 (dont 1 ignoré), Web 14. Les projets `*.IntegrationTests` sont filtrés (VSTest signale « aucun test ne correspond au filtre »), sans échec.

### Référence : tests d'intégration (WSL)

Procédure de `CLAUDE.md` : copie du dépôt (`rsync -a --exclude bin --exclude obj`, avec en plus `--exclude node_modules --exclude .git`) vers `~/hs-it`, puis `wsl bash -lc 'cd ~/hs-it/Healthy.<S> && dotnet test Healthy.<S>.slnx --filter "Category=Integration"'`. Docker 28.5.2 et le SDK 10.0.403 sont disponibles sous WSL ; copie faite avant toute modification de code.

| Solution | Total | Réussis | Ignorés | Échecs |
| --- | ---: | ---: | ---: | ---: |
| Shared | 38 | 38 | 0 | 0 (voir remarque) |
| Appointment | 34 | 34 | 0 | 0 |
| Billing | 44 | 44 | 0 | 0 |
| Inventory | 24 | 24 | 0 | 0 |
| MedicalRecords | 27 | 27 | 0 | 0 |
| Notification | 33 | 33 | 0 | 0 |
| Patient | 24 | 24 | 0 | 0 |
| Staff | 22 | 22 | 0 | 0 |
| **Total** | **246** | **246** | **0** | **0** |

Remarque (réserve) : lors de la première exécution de Shared, lancée pendant que d'autres suites tournaient en parallèle sur la machine, **1 test sur 38 a échoué** ; son nom n'a pas été relevé (filtre de sortie trop restrictif) et **n'a pas pu être identifié a posteriori** (deux réexécutions isolées : 38 sur 38). Voir « Limites restantes ».

## Task 2 : tests de caractérisation (4.1)

### Step 1 : relevé du comportement actuel

Sources : `Healthy.Shared/src/Healthy.Shared.Application/Behaviors/*.cs`, `Healthy.Shared.Infrastructure/Resilience/ApplicationRetryPipeline.cs` et `ApplicationRetryOptions.cs`, `Healthy.Shared.Domain/Common/Result.cs` et `Error.cs`, `Healthy.Shared.Application/Logging/LogPropertyNames.cs`, `DependencyInjection.cs` de la couche Application de Billing (le plan indique l'enregistrement identique dans les 7 services).

- **Ordre du pipeline** (`AddMediatR` puis trois `AddBehavior`) : `LoggingBehavior` (externe) -> `ValidationBehavior` -> `ApplicationRetryBehavior` (interne) -> handler.
- **Périmètre du retry** : commandes uniquement. `ApplicationRetryBehavior.IsCommand` teste `typeof(ICommand).IsAssignableFrom(requestType)` ou l'implémentation de `ICommand<>` ; une requête passe directement à `next` sans toucher au pipeline de retry. Logging et Validation s'appliquent aux commandes et aux requêtes.
- **Retry : implémentation** (`ApplicationRetryPipeline`, dans `Healthy.Shared.Infrastructure`, et non dans Application : `IApplicationRetryPipeline` est seulement l'interface) : Polly `AddRetry`, `MaxRetryAttempts = 3` (soit 4 appels au maximum), délai initial `InitialDelayMs = 500` ms, backoff exponentiel avec jitter ; options liées à la section `ApplicationRetry`. Un `LogWarning` « Application retry attempt {Attempt} for critical operation after transient failure » est émis à chaque nouvelle tentative (catégorie `ApplicationRetryPipeline`).
- **Exceptions transitoires** (`IsTransient`) : `TimeoutException` ; `NpgsqlException` dont `IsTransient` est vrai ; `DbUpdateException` dont l'`InnerException` est elle-même transitoire (récursif). `OperationCanceledException` : jamais transitoire. Toute autre exception : non transitoire (propagée sans nouvelle tentative). Le retry de la caractérisation utilise `TimeoutException`.
- **Forme du `Result` d'échec de validation** : si aucun `IValidator<TRequest>` n'est enregistré, `next` est appelé. Sinon les `ValidateAsync` de tous les validateurs sont lancés successivement puis attendus ensemble (`Task.WhenAll`), les erreurs sont agrégées dans l'ordre des validateurs puis des règles ; s'il y en a, le handler n'est pas appelé et le résultat est `Result.FromError(typeof(TResponse), Error.Validation(string.Join("; ", messages)))`. `Error.Validation(message)` = `new Error("Validation", message)` ; le type renvoyé est `Result` ou `Result<T>` selon `TResponse` (`FromError` lève `InvalidOperationException` pour tout autre type de réponse). Aucune exception n'est levée pour une validation échouée.
- **Logs** (`LoggingBehavior<TRequest, TResponse>`, catégorie `Healthy.Shared.Application.Behaviors.LoggingBehavior` : `ILogger<T>` n'affiche pas les paramètres génériques) : `RequestName = typeof(TRequest).Name`, `RequestId = Guid.NewGuid().ToString("N")` (32 caractères), `CorrelationId = ICorrelationIdProvider.GetCorrelationId()` (peut être `null`).
  - `[START] {RequestName} {RequestId} {CorrelationId}`, niveau Information ;
  - `[END] {RequestName} {RequestId} {CorrelationId} Completed in {ElapsedMilliseconds}ms`, niveau Information (aussi pour un échec de validation, qui est un `Result`) ;
  - `[ERROR] {RequestName} {RequestId} {CorrelationId} Failed after {ElapsedMilliseconds}ms`, niveau Error, avec l'exception ; l'exception est ensuite relancée (`throw;`). Pas de `[END]` dans ce cas ;
  - `ElapsedMilliseconds` est un `long` issu d'un `Stopwatch`.
  - Noms de propriétés fournis par `LogPropertyNames` (`RequestName`, `RequestId`, `CorrelationId`, `ElapsedMilliseconds`).
- **Catégorie de log et D11** : actuellement `LoggingBehavior`. Elle passera à `Logging{Command,Query}HandlerDecorator` (écart accepté D11) ; la caractérisation ne fige pas la catégorie dans la classe de base, seule la variante MediatR l'asserte (`Given_MediatRPipeline_When_Sent_Then_LogCategoryIsLoggingBehavior`).
- **Contrainte relevée pour la Task 3** : `Result.FromError` n'accepte que `Result` / `Result<T>`, ce qui justifie la contrainte `where TResult : Result` prévue au plan (Task 3 Step 2) ; la vérification que tous les messages des 7 services renvoient un `Result` reste à faire en Task 3.

### Step 2 : tests de caractérisation

Livré dans `Healthy.Shared/tests/Healthy.Shared.Application.Tests/Characterization/` :

| Fichier | Contenu |
| --- | --- |
| `PipelineCharacterizationTests.cs` | Classe de base **abstraite** : 23 `[Fact]` boîte noire (20 à la livraison initiale, 23 après la revue 1). Construit un `ServiceCollection` (validateurs FluentValidation de test, `ApplicationRetryPipeline` réel avec `MaxRetryAttempts = 3` et `InitialDelayMs = 1`, `ICorrelationIdProvider` simulé à `corr-123`, journalisation capturée, `HandlerProbe`), appelle `ConfigurePipeline(IServiceCollection)` puis les quatre méthodes d'envoi abstraites `SendCommandAsync`, `SendValueCommandAsync`, `SendUnvalidatedCommandAsync`, `SendQueryAsync` (aucune dépendance à la technologie de médiation dans la classe) |
| `MediatRPipelineCharacterizationTests.cs` | Sous-classe `sealed` : `AddMediatR` + `AddBehavior` Logging, Validation, ApplicationRetry dans cet ordre, envoi par `ISender` ; plus 1 test propre à la variante (catégorie de log, D11) |
| `CharacterizationTypes.cs` | `CharacterizationCommand` (`ICommand`, arité 1), `CharacterizationValueCommand` (`ICommand<Result<string>>`), `CharacterizationQuery`, `CharacterizationUnvalidatedCommand` (`ICommand<Result<string>>`, sans validateur), leurs validateurs et handlers, `HandlerProbe` (compteur d'appels `Calls`, compteur d'exécutions du validateur de `CharacterizationCommand` `ValidationCalls`, nombre d'échecs avant succès, exception à lever, échec métier à renvoyer `BusinessFailure`, délai simulé), `CapturingLoggerProvider` |

Cas couverts : succès (commande `Result`, commande `Result<T>`, requête) ; commande invalide -> `Error.Validation("Name is required; Name is too short")` (deux messages joints par « ; »), un seul message sans séparateur, handler non appelé ; commande `Result<T>` et requête invalides -> `Result<string>` d'échec typé ; 2 `TimeoutException` -> succès au 3e appel (commande `Result` et `Result<T>`) ; échec transitoire permanent -> 4 appels puis exception propagée ; requête avec exception transitoire -> 1 appel, exception propagée (pas de retry) ; exception non transitoire sur commande -> 1 appel ; échec de validation -> 0 appel même avec un handler transitoire ; logs d'un succès ([START] puis [END], RequestName, RequestId commun, CorrelationId, ElapsedMilliseconds >= 20 pour un handler de 30 ms) pour commande et requête ; logs d'une exception ([START] puis [ERROR] avec l'exception, sans [END]) ; échec métier renvoyé par le handler -> 1 appel, `Result` renvoyé inchangé, [START]/[END], aucun avertissement de retry ; commande sans validateur -> handler appelé une fois, succès ; **ordre observable** : un échec de validation produit quand même [START]/[END] (Logging externe à Validation) ; une commande retentée ne produit qu'un [START] et un [END] ou [ERROR] alors que le pipeline de retry émet deux avertissements (Logging externe à Retry) ; une commande retentée deux fois (3 appels du handler) n'exécute son validateur qu'une fois (Validation externe à Retry).

Les tests de la Task 3 ajouteront une sous-classe pour les décorateurs sans modifier les assertions de la classe de base (la classe elle-même survit à la Task 13) ; **`CharacterizationTypes.cs` sera en revanche adapté** : en Task 3, les trois messages (et le message sans validateur) implémentent aussi les interfaces `Cqrs` et leurs handlers exposent `HandleAsync` en plus de `Handle` ; en Task 13, les interfaces `Common` et les méthodes `Handle` en sont retirées, avec `MediatRPipelineCharacterizationTests.cs`. Les tests existants `Common/*BehaviorTests.cs` sont inchangés.

### Step 3 : validation

`dotnet test Healthy.Shared/Healthy.Shared.slnx --filter "Category!=Integration"` : vert. **Avant : 265 tests (264 réussis, 1 ignoré) ; après la livraison initiale : 286 (+21) ; après la revue 1 : 289 (288 réussis, 1 ignoré, 0 échec ; +3)**, soit +24 par rapport à la référence (voir « Corrections post-revue 1 »).

### Écarts au plan

- **Référence de projet ajoutée** : `Healthy.Shared.Application.Tests.csproj` référence maintenant `Healthy.Shared.Infrastructure`. Choix d'implémentation (le plan ne l'impose pas) : seul le vrai pipeline Polly caractérise le retry réel, transitoires compris ; `ApplicationRetryPipeline` vit dans Infrastructure, que le projet ne référençait pas. Polly, EF Core et Npgsql arrivent par transitivité ; la référence **reste après la Task 13**, puisque le décorateur de retry utilisera encore l'implémentation d'Infrastructure. Aucun package ajouté ni code de production modifié.
- **« Fabrique de pipeline »** : réalisée par la classe de base abstraite et ses méthodes abstraites (décision de l'orchestrateur), et non par une fabrique objet.
- **Catégorie de log** : assertée seulement dans la sous-classe MediatR (voir D11).
- **Test de log supplémentaire** : la caractérisation affirme aussi les deux avertissements du pipeline de retry (`Application retry attempt`) pour prouver que le retry est à l'intérieur du logging.

## Corrections post-revue 1

Revue : [iteration-05-g1-revue-1.md](../revues/iteration-05-g1-revue-1.md) (REV-05-001 à REV-05-007, tous retenus ; la revue n'est modifiée que par une ligne « Correction » sous chaque point). Test de caractérisation : 49 -> 52 dans `Healthy.Shared.Application.Tests` (base : 20 -> 23 `[Fact]`, plus 1 test de variante MediatR), **Shared 286 -> 289 (288 réussis, 1 ignoré, 0 échec)**, total des 9 solutions 1092 -> 1095 ; les autres solutions sont inchangées. Aucun test existant supprimé ni affaibli.

| Point | Correction |
| --- | --- |
| REV-05-001 | Le validateur de `CharacterizationCommand` compte ses exécutions (`HandlerProbe.ValidationCalls`, règle `Must` toujours vraie). Test de la classe de base `Given_CommandRetriedAfterTransientFailures_When_Sent_Then_ValidatorsRunOnlyOnce` (`Calls == 3`, `ValidationCalls == 1`) : l'ordre Validation externe à Retry est désormais figé et rejoué contre les décorateurs en Task 3. **Mutation** : inversion de `ValidationBehavior` et `ApplicationRetryBehavior` dans la sous-classe MediatR : le nouveau test devient rouge (seul échec), puis ordre rétabli. Phrase « ordre observable » de la section Step 2 complétée (Validation externe à Retry) |
| REV-05-002 | Consigné ici (Step 2, section « Écarts ») : la classe de base est réutilisable telle quelle, `CharacterizationTypes.cs` sera adapté en Task 3 (interfaces `Cqrs` et `HandleAsync` en plus de `Common` / `Handle`, aucune assertion modifiée) et nettoyé en Task 13 (interfaces `Common`, `Handle`). Le plan est complété : Task 3 Step 4 et Task 13 (liste Modify seulement ; le Step 1 de la Task 13 est inchangé) |
| REV-05-003 | `MediatRPipelineCharacterizationTests` : `PipelineLogs.Count.ShouldBe(2)` avant `ShouldAllBe` ; même forme à reprendre dans la variante à décorateurs |
| REV-05-004 | Gabarits comparés exactement (`StartTemplate`, `EndTemplate`, `ErrorTemplate`, constantes de la classe de base) dans tous les tests de logs ; messages [START] et [END] comparés exactement, [ERROR] par début et fin (durée variable) |
| REV-05-005 | `HandlerProbe.BusinessFailure` et test `Given_CommandReturningBusinessFailure_When_Sent_Then_ResultIsReturnedUnchangedWithoutRetry` (1 appel, `Error` identique, [START]/[END], aucun avertissement de retry) ; `CharacterizationUnvalidatedCommand`, son handler, la méthode abstraite `SendUnvalidatedCommandAsync` et le test `Given_CommandWithoutValidator_…` (handler appelé une fois, succès). L'API abstraite de la classe de base est maintenant à quatre méthodes d'envoi |
| REV-05-006 | `using MediatR;` retiré de `CharacterizationTypes.cs` (le fichier passe toujours par les interfaces `Common`) |
| REV-05-007 | Justification de la référence de projet réécrite (choix d'implémentation, transitivité Polly / EF Core / Npgsql, référence conservée après la Task 13) ; « exécutés en parallèle » remplacé par « lancés successivement puis attendus ensemble » ; échec d'intégration de Shared consigné comme réserve non identifiable a posteriori (les tests d'intégration n'ont pas été relancés pour cette correction) ; au prochain passage sous WSL (Task 5), ajouter `--logger "console;verbosity=normal"` pour relever le nom du test s'il réapparaît |

## Corrections post-revue 2

Revue : [iteration-05-g1-revue-2.md](../revues/iteration-05-g1-revue-2.md) (contre-revue : REV-05-001 à REV-05-007 confirmés corrigés, mutation Validation/Retry rejouée par le relecteur). Trois points mineurs restants (REV-05-008 à REV-05-010). La limite de deux tours de revue étant atteinte, l'utilisateur a décidé le 24/11/2026 de les **corriger sans troisième tour** ; corrections faites par l'orchestrateur :

| Point | Correction |
| --- | --- |
| REV-05-008 | Section Task 2, Step 2 : quatre méthodes d'envoi, types `CharacterizationUnvalidatedCommand`, `ValidationCalls`, `BusinessFailure` décrits ; « Cas couverts » complété |
| REV-05-009 | Décomptes « +21 », « +3 », « +24 par rapport à la référence » ; ligne REV-05-002 : seule la liste Modify de la Task 13 a été complétée |
| REV-05-010 | Commentaire XML de `PipelineCharacterizationTests.cs` sans le mot « MediatR » (la classe survit à la Task 13 et ne doit pas faire échouer son `git grep`) |

## Limites restantes

- **Échec d'intégration non identifié** : 1 test sur 38 de `Healthy.Shared.Infrastructure.IntegrationTests` a échoué lors de la première exécution de référence sous WSL (exécution concurrente d'autres suites), sans que son nom soit relevé ; il n'a pas pu être identifié a posteriori et ne s'est pas reproduit en deux réexécutions. À surveiller lors des passes d'intégration suivantes (Task 5 et suivantes) ; relever alors le nom du test pour distinguer une régression d'une instabilité connue.
- Le logger n'est capturé que par catégorie et gabarit : la caractérisation ne fige pas l'ordre des propriétés au-delà du gabarit exact.
