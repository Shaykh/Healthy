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
| D12 | Un second appel de `AddCqrsHandlers` sur la même collection lève `InvalidOperationException` (message en anglais), pour éviter une double décoration ; test dédié | Orchestrateur (point d'arrêt 2) |
| D13 | Contrainte `where TResult : Result` portée par les quatre interfaces `Cqrs` concernées et par tous les décorateurs (une commande ou requête à résultat non `Result` ne compile plus) | Orchestrateur (revue g2) |
| D14 | Fichiers de service migrés **qui importent `Cqrs`** : pas d'import de `Common` ; `using` de `Cqrs`, alias des types non génériques de `Common`, noms complets pour ses types génériques ; retour à `using ...Common;` en Task 13 (les autres fichiers gardent `using ...Common;`, précision de la revue g3, REV-05-019) | Utilisateur (revue g2) |
| D15 | Chaque service a un test unitaire qui vérifie que tout paramètre `[FromServices]` de toute action de contrôleur est résolvable dans le conteneur réel de l'API (actions et paramètres énumérés par réflexion) ; helper `Healthy.Shared.Testing/Api/FromServicesResolution.cs`, testé dans `Healthy.Shared.Web.Tests` | Orchestrateur (revue g3) |
| D16 | Plus de revue de code aux points d'arrêt 4 et 5 : une revue unique en contexte vierge couvre les tâches 6 à 15 (la Task 15 ayant été ajoutée ensuite par D19) en fin d'itération (après la Task 14, diff depuis `08cfbfa`) ; les points d'arrêt restent des points de validation et de commit. La revue du groupe 4 lancée avant cette décision a été arrêtée sans produire de document | Utilisateur (point d'arrêt 4, 24/11/2026) |
| D17 | Task 13, Step 2 : l'espace de noms `Healthy.Shared.Application.Cqrs` est gardé ; le retrait de D14 se limite aux alias et noms complets de types de `Common`, qui redeviennent `using Healthy.Shared.Application.Common;`, les `using ...Cqrs;` restant | Utilisateur (point d'arrêt 6, 25/11/2026) |
| D18 | Task 14, Step 2 : tests `Healthy.E2E` non verts (15/22 avec jeton, 16/22 en identité de développement), causes préexistantes (`Healthy.E2E` et Gateway inchangés depuis `f17a688`) : écart accepté, reporté à l'itération 06 (E2E déterministes) | Utilisateur (point d'arrêt 6, 25/11/2026) |
| D19 | Anomalie préexistante AN-01 (numérotation annuelle cassée après suppression logique, Patient, Staff, Billing) corrigée dans l'itération : Task 15 ajoutée au plan (tests rouges, numéro suivant = plus grand numéro de l'année, lignes supprimées comprises, + 1) | Utilisateur (point d'arrêt 6, 25/11/2026) |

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
| Billing (pilote) | Fait, commit `08cfbfa` ; correctif AN-01 (Task 15) commit `5707a6d` |
| Patient | Fait, commit `e1021eb` ; correctif AN-01 (Task 15) commit `5707a6d` |
| Staff | Fait, commit `51414ad` ; correctif AN-01 (Task 15) commit `5707a6d` |
| Inventory | Fait, commit `a2b4528` |
| MedicalRecords | Fait, commit `efa79bd` |
| Notification | Fait, commit `0d090c2` |
| Appointment | Fait, commit `71b7137` |
| Shared | Fait (Tasks 3, 4 et 13), MediatR retiré, commit `bca0e4e` |

Revue de code des tâches 6 à 15 (Task 15 ajoutée par D19) : unique, en fin d'itération (D16), faite : revue 1 (REV-05-025 à REV-05-028, corrigés), contre-revue 2 conforme (REV-05-029, mineur, corrigé sans troisième tour sur décision de l'utilisateur).

## Avancement des tâches

| Tâche | Statut |
| --- | --- |
| Task 1 : note, section README, tests de référence | Fait |
| Task 2 : tests de caractérisation (4.1) | Fait (point d'arrêt 1 : validé) |
| Task 3 : abstractions et décorateurs (4.2) | Fait (point d'arrêt 2 : validé) |
| Task 4 : dispatcher d'événements de domaine | Fait (point d'arrêt 2 : validé) |
| Task 5 : Billing (4.3) | Fait (point d'arrêt 3 : validé) |
| Task 6 : Patient (4.4) | Fait (validé) |
| Task 7 : Staff (4.5) | Fait (validé) |
| Task 8 : Inventory (4.6) | Fait (validé) |
| Task 9 : MedicalRecords (4.7) | Fait (validé) |
| Task 10 : Notification (4.9) | Fait (validé) |
| Task 11 : Appointment (4.8) | Fait (validé) |
| Task 12 : vérification | Fait (25/11/2026 : `git grep` des usages MediatR dans `Healthy.*/src` hors Shared vide, après les commits `efa79bd`, `0d090c2`, `71b7137`) |
| Task 13 : nettoyage et règle 5.A.7 (4.10) | Fait (25/11/2026 : MediatR retiré de Shared, D14 retiré par service selon D17, 5.A.7 active, 1213 tests unitaires et 246 d'intégration verts ; validé) |
| Task 14 : recette et clôture | Steps 1 à 4 faits (25/11/2026) ; E2E non verts reportés (D18) ; revue de fin d'itération (D16) faite (revues 1 et 2) ; documentation commit `f3b97f7` ; CI verte ; **itération close le 25/11/2026** |
| Task 15 : numérotation annuelle après suppression logique (AN-01, D19) | Fait (25/11/2026 : correctif dans les 3 dépôts, 12 tests unitaires et 3 d'intégration ajoutés, rouges avant, verts après ; tri corrigé après la revue de fin d'itération, voir « Corrections post-revue de fin d'itération (D16) » ; validé) |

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

## Task 3 : abstractions et décorateurs (4.2)

Livré dans `Healthy.Shared/src/Healthy.Shared.Application/Cqrs/` (aucune dépendance MediatR ; aucun fichier de `Healthy.<Service>/` modifié, MediatR et les interfaces de `Common` restent en place : coexistence).

### Livraison

| Élément | Fichiers |
| --- | --- |
| Interfaces (D1, D5) | `ICommand.cs` (`ICommand<out TResult>`, `ICommand : ICommand<Result>`), `ICommandHandler.cs` (`ICommandHandler<in TCommand, TResult>` avec `HandleAsync`, `ICommandHandler<in TCommand>` dérivé de la forme à deux paramètres, sans membre propre), `IQuery.cs`, `IQueryHandler.cs`, `IDomainEventHandler.cs` (`Task HandleAsync(TEvent, CancellationToken)`) |
| Décorateurs | `Decorators/{Logging,Validation}{Command,Query}HandlerDecorator.cs` et `Decorators/RetryCommandHandlerDecorator.cs` : `public sealed` |
| Enregistrement | `CqrsServiceCollectionExtensions.cs` : `AddCqrsHandlers(this IServiceCollection, Assembly)` |
| Package | Scrutor **7.0.0** ajouté à `Healthy.Shared.Application.csproj` (version déjà dans le cache NuGet local) |

Choix d'implémentation :

- **Visibilité des décorateurs** : `public sealed` (pas `internal`) : Scrutor les ferme par réflexion et les tests de l'itération les référencent par leur type.
- **Logging** : gabarits, niveaux, constantes `LogPropertyNames`, `RequestName = typeof(TCommand).Name` (ou `TQuery`), `RequestId` au format Guid `N` et `ICorrelationIdProvider` reproduits à l'identique de `LoggingBehavior` ; seule la catégorie change (D11) : `Healthy.Shared.Application.Cqrs.Decorators.LoggingCommandHandlerDecorator` / `LoggingQueryHandlerDecorator`.
- **Validation** : même logique que `ValidationBehavior` (`IEnumerable<IValidator<T>>`, messages joints par « ; », `Error.Validation`, `Result.FromError(typeof(TResult), error)`), contrainte `where TResult : Result`.
- **Retry** : commandes seulement, via `IApplicationRetryPipeline`.
- **Enregistrement (D9)** : `Scan` limité aux interfaces `ICommandHandler<,>`, `IQueryHandler<,>` et `IDomainEventHandler<>` (cycle de vie scoped, classes non publiques incluses ; écart avec MediatR, qui enregistre en transient : voir REV-05-014) ; `ICommandHandler<TCommand>` (arité 1) n'est donc pas résolvable. Décoration par `TryDecorate` : commandes Retry, Validation, Logging (le dernier enregistré est le plus externe) ; requêtes Validation, Logging. Les événements de domaine ne sont pas décorés.
- **D12** (décision de l'orchestrateur, ajoutée au tableau des décisions ci-dessus et au plan) : un témoin privé (`CqrsHandlersMarker`) est enregistré au premier appel ; un second appel sur la même collection lève `InvalidOperationException` (« AddCqrsHandlers has already been called on this service collection... »), pour éviter une double décoration.

### Constat : types de résultat des commandes et requêtes des 7 services

`git grep` sur `Healthy.*/src/*.cs` (hors Shared) des déclarations `ICommand`, `ICommand<...>`, `IQuery<...>` : toutes les commandes sont soit sans type (`ICommand`, 6 : résultat `Result`), soit `ICommand<Result>` (5) ou `ICommand<Result<X>>` ; toutes les requêtes sont `IQuery<Result<...>>` (`Result<PagedResult<...>>`, `Result<IEnumerable<...>>` ou `Result<XResponse>`). Un `grep` des `ICommand<` / `IQuery<` ne contenant pas `Result` est **vide**. La contrainte `where TResult : Result` des décorateurs de validation est donc sans effet sur les services existants ; aucune exception à consigner.

### Scrutor 7.0.0

Se comporte comme prévu : `Scan` + `As(Func<Type, IEnumerable<Type>>)` et `TryDecorate` sur des génériques ouverts ; les tests d'ordre prouvent que les trois décorateurs sont appliqués pour des résultats `Result` et `Result<T>`. **Réserve (revue g2, REV-05-011)** : `TryDecorate` **ignore en silence** un gestionnaire dont le résultat ne satisfait pas la contrainte `where TResult : Result` d'un décorateur (le décorateur n'est pas fermé, aucune erreur) ; une commande à résultat non `Result` aurait perdu sa validation sans signal. D13 supprime ce cas : la contrainte est portée par les interfaces `Cqrs`, donc vérifiée à la compilation. Aucun blocage.

### Step 4 : caractérisation rejouée sur les décorateurs

- `Characterization/DecoratorPipelineCharacterizationTests.cs` : sous-classe `sealed` de `PipelineCharacterizationTests` (`ConfigurePipeline` = `AddCqrsHandlers`, envoi par les gestionnaires résolus sous `ICommandHandler<X, Result>` / `IQueryHandler<X, ...>`). **`PipelineCharacterizationTests.cs` n'est pas modifié** : les 23 tests de la classe de base passent sur les deux variantes sans changement d'assertion.
- `CharacterizationTypes.cs` : messages et handlers implémentent aussi les interfaces `Cqrs` (alias de `using` `SharedCqrs`, car un espace de noms de test `...Tests.Cqrs` masquait l'alias `Cqrs`) ; chaque handler expose `HandleAsync`, `Handle` y délègue (un seul compteur d'appels dans la sonde).
- Deux tests propres à la variante (D11, `PipelineLogs.Count.ShouldBe(2)` puis `ShouldAllBe`) : catégorie `LoggingCommandHandlerDecorator` pour une commande, `LoggingQueryHandlerDecorator` pour une requête.

### Step 5 : tests d'ordre

`tests/Healthy.Shared.Application.Tests/Cqrs/CqrsServiceCollectionExtensionsTests.cs` (6 tests) : la chaîne est parcourue par réflexion sur le champ qui référence le gestionnaire décoré ; commande à deux paramètres : Logging, Validation, Retry, handler ; handler déclaré en arité 1 résolu sous `ICommandHandler<X, Result>` : même chaîne ; `ICommandHandler<X>` non résolvable (`GetService` nul, `GetRequiredService` lève) ; requête : Logging, Validation, handler (sans Retry) ; `IDomainEventHandler<>` enregistré et non décoré ; second appel de `AddCqrsHandlers` : `InvalidOperationException` (D12).

### Step 6 : tests d'architecture

- `CqrsConventions.Default` reçoit les interfaces `Cqrs` à côté de celles de `Common` (alias `Common` et `SharedCqrs`), et `IDomainEventHandler<>` rejoint `INotificationHandler<>` dans `DomainEventHandlerInterfaces` ; commentaire XML mis à jour.
- Types fautifs ajoutés (aucun cas supprimé) : `Faulty.CqrsInterfaces.Application` (commande et requête `Cqrs` sans validateur, handler mal nommé et non scellé, handler de requête non scellé) et `MisplacedCqrsDomainEventHandler` (`IDomainEventHandler<>` hors `DomainEvents.Handlers`). Trois tests ajoutés à `ArchitectureRulesTests.cs` : 5.A.4, 5.A.5, 5.A.6 voient les interfaces `Cqrs`. Architecture Shared : 42 -> 45 (dont 1 ignoré).
- Les règles des 7 services restent vertes (les services n'utilisent pas encore les interfaces `Cqrs`).

## Task 4 : dispatcher d'événements de domaine (D6, D10)

`DomainEventDispatcher` : constructeur `(IServiceProvider serviceProvider, ILogger<DomainEventDispatcher> logger)`. Pour chaque événement : appel séquentiel des `IDomainEventHandler<T>` résolus (`GetServices`), puis, si `GetService<IPublisher>()` n'est pas nul, publication de `DomainEventNotification<T>` (chemin MediatR, retiré en Task 13). Logs, cache de délégués compilés et comportement d'erreur inchangés ; commentaire XML de la classe réécrit en français. Les 7 services enregistrent déjà `AddScoped<IDomainEventDispatcher, DomainEventDispatcher>()` : non touchés (le dispatcher étant scoped, `IServiceProvider` est celui de la portée).

`DomainEventDispatcherTests.cs` : les 6 tests existants sont conservés (le mock `IMediator` est enregistré comme `IPublisher` ; assertions inchangées) ; 7 tests ajoutés : nouveaux handlers seuls (ordre d'enregistrement), nouveaux handlers en lot, anciens handlers seuls (vrai MediatR), les deux sans double traitement (chacun appelé une fois), dispatcher résolu et fonctionnel dans un conteneur sans `AddMediatR` (`ValidateScopes` et `ValidateOnBuild`), événement sans aucun handler ni MediatR, handler en échec (exception propagée, handlers suivants et publisher non appelés). Infrastructure.Tests : 130 -> 137.

## Validations des tâches 3 et 4

`dotnet test Healthy.Shared/Healthy.Shared.slnx --filter "Category!=Integration"` : vert, **330 tests (329 réussis, 1 ignoré, 0 échec)** (Domain 51, Application 83, Infrastructure 137, Architecture 45, Web 14) ; référence 265, après la revue 1 de la Task 2 : 289, soit +41 pour les tâches 3 et 4.

Coexistence (dispatcher modifié utilisé par tous les services), les 9 solutions, `--filter "Category!=Integration"` : 0 échec ; décomptes identiques à la référence pour les 8 autres solutions : Appointment 216, Billing 111, Inventory 95, MedicalRecords 96, Notification 54, Patient 122, Staff 98, Gateway 14.

Intégration sous WSL (copie fraîche sans `bin`, `obj`, `node_modules`, `.git`, solutions lancées l'une après l'autre, `--logger "console;verbosity=normal"`) : **246 tests réussis, 0 échec**, décomptes identiques à la référence (Shared 38, Appointment 34, Billing 44, Inventory 24, MedicalRecords 27, Notification 33, Patient 24, Staff 22). Aucun échec, donc pas d'instabilité Shared à relever cette fois. Remarque : le résumé « Passed! » n'est pas imprimé avec `verbosity=normal` ; les décomptes viennent des lignes `Passed` / `Failed` par test. Une première passe (sortie trop filtrée) n'avait pas fourni de décompte ; la seconde est celle consignée.

`dotnet build healthy.slnx` : succès, 0 avertissement, 0 erreur.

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

## Corrections post-revue 1 (groupe 2)

Revue : [iteration-05-g2-revue-1.md](../revues/iteration-05-g2-revue-1.md) (REV-05-011 à REV-05-014, tous retenus ; la revue n'est modifiée que par une ligne « Correction » sous chaque point). Arbitrages de l'orchestrateur et de l'utilisateur consignés ici (D13, D14) et dans le tableau « Choix de cadrage » du plan. Le dispatcher et les services ne sont pas modifiés : tests d'intégration WSL non rejoués.

| Point | Correction |
| --- | --- |
| REV-05-011 (D13) | `where TResult : Result` sur `ICommand<out TResult>`, `IQuery<out TResult>`, `ICommandHandler<in TCommand, TResult>`, `IQueryHandler<in TQuery, TResult>` et sur les décorateurs Logging et Retry (Validation l'avait déjà) : une commande ou une requête dont le résultat n'est pas un `Result` ne compile plus. Types fautifs `CqrsQueryWithoutValidator` et `UnsealedCqrsQueryHandler` réécrits avec `Result<int>` (mêmes preuves 5.A.5 et 5.A.6, aucun test supprimé). Test ajouté : `Given_InvalidValueCommand_When_HandledThroughDecorators_Then_ValidationFailureIsReturnedAsTypedResult` (commande `Result<string>` invalide : `Result<string>` d'échec, handler non appelé), en plus du test d'ordre de la commande `Result<string>` et de la caractérisation. Phrase sur Scrutor corrigée (voir ci-dessus) |
| REV-05-012 (D14) | Convention d'imports pour les fichiers de service migrés consignée (D14) et ajoutée au plan : Task 5 Step 1, mode opératoire des Tasks 6 à 11, liste Modify de la Task 13 (retrait des alias et des noms complets). Aucun code de service modifié |
| REV-05-013 | `AddCqrsHandlers` lève `InvalidOperationException` (« No command, query or domain event handler found in assembly ... ») si le scan n'ajoute aucun gestionnaire de commande, de requête ni d'événement de domaine ; la garde s'exécute avant l'enregistrement du témoin D12 et des décorateurs (rien n'est enregistré). Un assembly sans requête reste accepté. Tests : `Given_AssemblyWithoutCqrsHandler_When_AddingCqrsHandlers_Then_ThrowsInvalidOperationException` (assembly de référence `ServiceCollection`, collection restée vide) et `Given_AssemblyWithCommandsButNoQuery_When_AddingCqrsHandlers_Then_IsAcceptedAndCommandsAreDecorated` (assembly dynamique avec une commande et son gestionnaire, sans requête). Commentaire XML (`<exception>`) mis à jour |
| REV-05-014 | Durée de vie **scoped conservée** (plan Task 3 Step 3). Écart avec MediatR consigné : MediatR enregistre handlers et behaviors en **transient**, les gestionnaires et décorateurs sont désormais **scoped** (une instance partagée par portée). Sans effet : les gestionnaires et décorateurs sont sans état propre, et il n'y a qu'une résolution par portée (requête HTTP ou message consommé). Test ajouté `Given_AddCqrsHandlers_When_Scanning_Then_HandlersAreRegisteredOnlyUnderCqrsInterfacesAsScoped` : tous les descripteurs (hors témoin D12) sont scoped et enregistrés sous les seuls `ICommandHandler<,>`, `IQueryHandler<,>` et `IDomainEventHandler<>` fermés attendus, ni sous le type concret, ni sous `ICommandHandler<X>`, ni sous une interface de `Common` |

Décisions ajoutées :

| ID | Décision | Statut |
| --- | --- | --- |
| D13 | Contrainte `where TResult : Result` portée par les quatre interfaces `Cqrs` concernées et par tous les décorateurs | Orchestrateur (revue g2) |
| D14 | Fichiers de service migrés : pas d'import de `Common` ; `using` de `Cqrs`, alias des types non génériques de `Common` (`using IUnitOfWork = Healthy.Shared.Application.Common.IUnitOfWork;`), noms complets pour ses types génériques ; retour à `using Healthy.Shared.Application.Common;` en Task 13 | Utilisateur (revue g2) |

Décomptes : `Healthy.Shared.Application.Tests` 83 -> 87 (+4) ; Architecture et Infrastructure inchangés ; voir « Validations » ci-dessous pour Shared et les 8 autres solutions.

Validations : `dotnet test Healthy.Shared/Healthy.Shared.slnx --filter "Category!=Integration"` vert, **334 tests (333 réussis, 1 ignoré, 0 échec)** (Domain 51, Application 87, Infrastructure 137, Architecture 45, Web 14) ; les 8 autres solutions vertes, décomptes inchangés (Appointment 216, Billing 111, Inventory 95, MedicalRecords 96, Notification 54, Patient 122, Staff 98, Gateway 14) ; `dotnet build healthy.slnx` : succès, 0 avertissement, 0 erreur.

## Corrections post-revue 2 (groupe 2)

Revue : [iteration-05-g2-revue-2.md](../revues/iteration-05-g2-revue-2.md) (contre-revue : REV-05-011 à REV-05-014 confirmés corrigés). Deux points mineurs restants ; la limite de deux tours étant atteinte, l'utilisateur a décidé le 24/11/2026 de les **corriger sans troisième tour** ; corrections faites par l'orchestrateur :

| Point | Correction |
| --- | --- |
| REV-05-015 | `Given_AssemblyWithCommandsButNoQuery_..._Then_IsAcceptedAndCommandsAreDecorated` résout désormais le gestionnaire de l'assembly dynamique et vérifie la chaîne `Logging → Validation → Retry → DynamicCommandHandler` ; mutation (décorations des commandes retirées) : test rouge, puis fichier restauré à l'identique |
| REV-05-016 | Plan : D14 et la ligne Modify de la Task 13 renvoient à la décision du Step 2, avec les deux cas (abstractions déplacées dans `Common` ou espace `Cqrs` gardé) ; le Step 2 précède ce retrait |

## Task 5 : Billing, service pilote (4.3)

Statut : **fait, revues 1 et 2 du groupe 3 traitées** (point d'arrêt 3). Seule modification de `Healthy.Shared/` : le helper de test D15 (`Healthy.Shared.Testing/Api/FromServicesResolution.cs`, voir « Corrections post-revue 1 (groupe 3) » et « Corrections post-revue 2 (groupe 3) »). Aucun commit. Base de comparaison : `dde404b`.

### Livraison

| Couche | Changement |
| --- | --- |
| Application | 3 commandes, 2 requêtes : interfaces `Cqrs` ; 5 handlers : `ICommandHandler<,>` / `IQueryHandler<,>`, `HandleAsync`, `sealed` (paramètre renommé `command` / `query`) ; `InvoiceCreatedEventHandler` et `InvoiceUpdatedEventHandler` : `IDomainEventHandler<T>`, `HandleAsync(T domainEvent, ...)`, toujours dans `DomainEvents.Handlers` et toujours par `IOutboxWriter` ; `AppointmentCompleted...` et `AppointmentCancelled...IntegrationEventHandler` : injection de `ICommandHandler<CreateInvoiceCommand, Result<InvoiceResponse>>` / `ICommandHandler<UpdateInvoiceCommand, Result<InvoiceResponse>>` à la place d'`IMediator` ; `DependencyInjection.cs` : `AddValidatorsFromAssembly` + `AddCqrsHandlers(Assembly.GetExecutingAssembly())` |
| Packages | `PackageReference` MediatR retiré des `.csproj` Application et Infrastructure |
| Api | `InvoicesController` sans constructeur ; chaque action reçoit son handler en `[FromServices]` (premier paramètre, D4) ; routes, verbes, codes, `[Authorize]`, corps de réponse inchangés |
| Documentation | `Healthy.Billing/README.md` : la mention « CQRS (MediatR) » est réécrite (sinon le `git grep` du plan n'est pas vide) |
| Tests | voir ci-dessous |

### Tests : adaptations et décomptes

Aucun test affaibli ; assertions inchangées. **3 tests propres à MediatR de `DependencyInjectionTests` sont supprimés et remplacés** (règle 5 de `CLAUDE.md` : justification ci-dessous, REV-05-020).

- `InvoicesControllerTests` (Api.Tests) : 5 mocks de handlers (un par couple message / résultat) à la place de `Mock<IMediator>` ; `new InvoicesController()` ; chaque appel d'action passe le handler en premier argument. 17 tests inchangés.
- Handlers d'intégration (`*IntegrationEventHandlerTests`) : `Mock<ICommandHandler<...>>` ; `m.Send` devient `m.HandleAsync`.
- Handlers de commande et de requête : `Handle` devient `HandleAsync`.
- `DependencyInjectionTests` : les 3 tests propres à MediatR sont remplacés (correspondance et justification dans le tableau ci-dessous) ; ajouts : appel double de `AddApplicationServices` (D12), non-vacuité de l'énumération, théories par réflexion (une par commande : chaîne Logging, Validation, Retry, handler ; une par requête : Logging, Validation, handler ; une par handler d'événement de domaine : résolu une fois), contrôle des 2 `IDomainEventHandler<>` (`InvoiceCreated`, `InvoiceUpdated`). Les dépendances sont simulées avec Moq ; `ILogger<>` par `NullLogger<>` (le projet de tests ne référence pas `Microsoft.Extensions.Logging`, aucun package ajouté).
- `InvoiceDomainEventHandlersTests` (nouveau, 3 tests) : les gestionnaires d'événements de domaine n'avaient aucun test unitaire ; ils écrivent dans l'outbox. Les tests figent la clé de routage, le nom du type d'événement et la **charge utile complète** : désérialisation par `IntegrationEventJson.Options`, comparaison champ par champ des 9 champs du catalogue (§ Billing) et de `OccurredOn`, présence des noms JSON du catalogue, champs facultatifs nuls (REV-05-021).
- `FromServicesResolutionTests` (Api.Tests, nouveau, 1 test) : D15, voir « Corrections post-revue 1 (groupe 3) ».
- `CreateInvoiceConcurrencyTests` (intégration) : résolution de `ICommandHandler<CreateInvoiceCommand, Result<InvoiceResponse>>` au lieu d'`IMediator` ; commentaire de `BillingScenario` mis à jour.

Correspondance des 3 tests supprimés de `DependencyInjectionTests` (règle 5 de `CLAUDE.md`) :

| Test supprimé (MediatR) | Remplacé par | Justification |
| --- | --- | --- |
| `...ThenRegistersMediatR` (descripteur `IMediator` présent) | `...ThenRegistersCqrsHandlers` | Le médiateur n'existe plus ; le test équivalent vérifie la présence de descripteurs `ICommandHandler<,>` et `IQueryHandler<,>` ; la résolution effective est en plus vérifiée par les théories |
| `...ThenRegistersPipelineBehaviors` (au moins un `IPipelineBehavior<,>`) | Théories `GivenCommand_..._ThenChainIsLoggingValidationRetryHandler` (une par commande) et `GivenQuery_..._ThenChainIsLoggingValidationHandlerWithoutRetry` (une par requête) | Plus fortes : elles résolvent chaque handler et vérifient la présence **et l'ordre** de la chaîne de décorateurs (Retry exclu des requêtes), pour chaque message |
| `...ThenRegistersHandlers` (au moins un `IRequestHandler<,>` ou `<>`) | `...ThenRegistersCqrsHandlers` et résolution de chaque handler par les théories | Mêmes descripteurs, plus résolution effective ; les handlers d'événements de domaine sont aussi résolus |

| Projet de tests Billing | Avant | Après |
| --- | ---: | ---: |
| Domain.Tests | 8 | 8 |
| Application.Tests | 64 | 75 (+11 : DI +8 nets, domaine +3) |
| Infrastructure.Tests | 15 | 15 |
| Api.Tests | 17 | 18 (+1 : D15) |
| ArchitectureTests | 7 (1 ignoré) | 7 (1 ignoré) |
| **Total unitaire** | **111** | **123** |
| IntegrationTests (WSL) | 44 | 44 (inchangé) |

### Validations

- `dotnet test Healthy.Billing/Healthy.Billing.slnx --filter "Category!=Integration"` : vert, 123 (122 réussis, 1 ignoré : 5.A.7) après les corrections de la revue 1 du groupe 3 (121 à la livraison initiale).
- `git grep -n "MediatR" -- "Healthy.Billing/*" ":(exclude)Healthy.Billing/tests/Healthy.Billing.ArchitectureTests"` : **vide**. `git grep "IMediator\|ISender\|INotificationHandler\|IRequestHandler" -- "Healthy.Billing/*"` : vide.
- Les 8 autres solutions, `Category!=Integration` : 0 échec, décomptes inchangés par rapport à la référence (Shared 334 depuis la revue g2 : Domain 51, Application 87, Infrastructure 137, Architecture 45, Web 14 ; Appointment 216 ; Inventory 95 ; MedicalRecords 96 ; Notification 54 ; Patient 122 ; Staff 98 ; Gateway 14).
- `dotnet build healthy.slnx` : succès, 0 avertissement, 0 erreur.
- **Règle 5.A.7 (preuve temporaire)** : `Skip` retiré de `Healthy.Billing.ArchitectureTests`, test exécuté : **vert** (7 réussis, 0 ignoré) : ni Domain, ni Application, ni Infrastructure, ni Api de Billing ne dépendent de `MediatR` (le package reste référencé par `Healthy.Shared.*`, mais la règle ne porte que sur les assemblies du service). `Skip` ensuite **restauré à l'identique** (fichier recopié depuis une sauvegarde, `git status` propre sur ce projet) ; le retrait définitif reste en Task 13.
- Intégration sous WSL : copie fraîche (`rsync -a --exclude bin --exclude obj --exclude node_modules --exclude .git`), `Healthy.Billing.slnx` seule, `--filter "Category=Integration" --logger "console;verbosity=normal"` : **44 réussis, 0 échec** sur 44 (durée 1,04 min). Seul Billing reçoit `AppointmentCompleted` / `AppointmentCancelled` dans ses tests d'intégration (les consommateurs sont dans l'hôte de Billing) : les autres solutions n'ont pas été rejouées (Shared, dispatcher et services inchangés depuis la dernière passe).

### Écarts et décisions

- **D14 appliquée aux fichiers qui importent `Cqrs`** (précision reportée dans le plan : D14, Task 5 Step 1, Task 13 ; REV-05-019) : les fichiers qui n'ont pas besoin de `Cqrs` gardent `using Healthy.Shared.Application.Common;` (pas d'ambiguïté possible) : `Healthy.Billing.Infrastructure/DependencyInjection.cs`, `BillingUnitOfWork.cs` et les 3 tests de handlers de commande (`Create`, `Update`, `Delete`). Rien à retirer pour eux en Task 13.
- Alias introduits (à reconvertir en Task 13) : `IDomainEventDispatcher`, `IUnitOfWork`, `UniqueConstraintViolationException` (handlers), `IOutboxWriter` (handlers d'événements de domaine et leurs tests), `IntegrationEventFailure` (classe statique, l'alias fonctionne), `PermanentIntegrationEventException` (tests). Nom complet : `Healthy.Shared.Application.Common.IIntegrationEventHandler<T>` (générique).
- Paramètres de handlers renommés (`request` devient `command` / `query`) : cosmétique, cohérent avec les interfaces `Cqrs`.
- Tests ajoutés hors liste du plan : `InvoiceDomainEventHandlersTests` (3) et `FromServicesResolutionTests` (1, D15).

### Mode opératoire (référence des Tasks 6 à 11)

Étapes, dans l'ordre. Remplacer `<S>` par le service.

1. **Inventaire.**

   ```powershell
   git grep -n "IMediator\|ISender\|INotificationHandler\|IRequestHandler\|IPipelineBehavior\|MediatR" -- "Healthy.<S>/*"
   git grep -ln "Healthy.Shared.Application.Common" -- "Healthy.<S>/*"
   git grep -n "ICommand\|IQuery\|ICommandHandler\|IQueryHandler" -- "Healthy.<S>/src/*"
   ```

   Relever : commandes, requêtes, handlers (dont arité 1 : `ICommandHandler<X>`, `ICommand` sans résultat), handlers d'événements de domaine, handlers d'intégration qui utilisent `IMediator`, `.csproj` avec MediatR (Application, et Infrastructure s'il l'est), README du service. Noter les décomptes de tests par projet **avant**.
2. **Commandes et requêtes** : remplacer `using Healthy.Shared.Application.Common;` par `using Healthy.Shared.Application.Cqrs;`. Si le fichier utilise d'autres types de `Common`, voir D14 ci-dessous.
3. **Handlers de commande et de requête** : même remplacement d'import ; `Handle` devient `HandleAsync` ; garder `sealed` ; renommer le paramètre en `command` / `query` (remplacement par `\brequest\b`, après avoir vérifié que le mot n'apparaît pas dans un commentaire). Un handler à arité 1 reste déclaré `ICommandHandler<X>` (la forme est résolue sous `ICommandHandler<X, Result>`, D9).
4. **Handlers d'événements de domaine** : `INotificationHandler<DomainEventNotification<T>>` devient `IDomainEventHandler<T>` ; `Handle(DomainEventNotification<T> notification, ...)` devient `HandleAsync(T domainEvent, ...)` ; supprimer `var domainEvent = notification.DomainEvent;` ; retirer `using MediatR;` ; rester dans `DomainEvents.Handlers`, écrire par `IOutboxWriter` (alias).
5. **Handlers d'intégration** : remplacer `IMediator` par le(s) `ICommandHandler<X, Result<...>>` utilisé(s) (forme à arité 2, même pour une commande à arité 1 : `ICommandHandler<X, Result>`), `mediator.Send(cmd, ct)` par `handler.HandleAsync(cmd, ct)` ; ajouter `using Healthy.Shared.Domain.Common;` (pour `Result`) et le `using` des DTO.
6. **`DependencyInjection.cs` (Application)** : `AddValidatorsFromAssembly` + `services.AddCqrsHandlers(Assembly.GetExecutingAssembly());`, retirer le bloc `AddMediatR`, `using MediatR;` et `using Healthy.Shared.Application.Behaviors;`, ajouter `using Healthy.Shared.Application.Cqrs;`. Attention : le second appel de `AddCqrsHandlers` sur la même collection lève (D12) ; vérifier qu'aucune composition racine n'appelle `AddApplicationServices` deux fois.
7. **`.csproj`** : retirer `<PackageReference Include="MediatR" ... />` de l'Application **et** de l'Infrastructure (s'il y est).
8. **Api** : retirer le constructeur `IMediator` / `ISender` ; ajouter `[FromServices] ICommandHandler<Cmd, Result<Dto>> handler` (ou `IQueryHandler<Query, Result<Dto>>`) comme **premier paramètre** de chaque action (obligatoire avant les paramètres optionnels, ex. `GetList` avec valeurs par défaut) ; `mediator.Send(x, ct)` devient `handler.HandleAsync(x, ct)` ; ajouter `using Healthy.Shared.Application.Cqrs;` et `using Healthy.Shared.Domain.Common;`. Rien d'autre ne change (routes, verbes, `ProducesResponseType`, `[Authorize]`). Les handlers `[FromServices]` n'apparaissent pas dans OpenAPI. **Commande à arité 1** (`ICommand`, sans résultat) : le contrôleur injecte `[FromServices] ICommandHandler<Cmd, Result> handler`, **jamais** `ICommandHandler<Cmd>` (non enregistré, D9 : `ICommandHandler<Cmd>` compile, les tests de contrôleur avec mock restent verts, et l'erreur 500 n'apparaît qu'à la première requête, D4). Exemple : `ConfirmAppointmentCommand` : `[FromServices] ICommandHandler<ConfirmAppointmentCommand, Result> handler`. Actions concernées : Appointment (`ConfirmAppointmentCommand`, `CancelAppointmentCommand`, `UpdateAppointmentNotesCommand`, `CompleteAppointmentCommand`, `MarkAppointmentAsNoShowCommand`) et Notification (`MarkNotificationAsReadCommand`). Ne pas confondre avec une commande déclarée `ICommand<Result>` (comme `DeleteInvoiceCommand` de Billing), qui n'a que la forme à arité 2. Le test D15 (étape 9) garde cette erreur.
9. **Tests unitaires** :
   - contrôleur : un `Mock<I...Handler<,>>` par couple message / résultat, `new Controller()`, handler passé en premier argument des actions ;
   - handlers d'intégration : `Mock<ICommandHandler<X, Result<...>>>`, `m.Send` devient `m.HandleAsync` ;
   - handlers de commande / requête : `.Handle(` devient `.HandleAsync(` ;
   - `DependencyInjectionTests` : recenser **tous** les tests propres à MediatR (`git grep -n "IMediator\|IPipelineBehavior\|IRequestHandler" -- "Healthy.<S>/tests/*"`), pas seulement 3 ; les remplacer par un équivalent au moins aussi fort et consigner dans la note la correspondance test supprimé, test de remplacement, justification (règle 5 de `CLAUDE.md`, voir le tableau de la Task 5). Ajouter les théories par réflexion du projet Billing (`Healthy.Billing.Application.Tests/DependencyInjectionTests.cs` sert de modèle : énumération des commandes, requêtes et handlers d'événements par réflexion, chaîne parcourue par les champs d'instance, dépendances par `Mock.Of`, `ILogger<>` par `NullLogger<>`) ;
   - **Particularité Notification** : `Healthy.Notification.Application.Tests` n'a **pas** de `DependencyInjectionTests` : en créer un (aucun test à remplacer) sur le modèle de Billing ; Notification n'a **aucun** événement de domaine : retirer du modèle la partie « événements de domaine » (non-vacuité sur ce type, théorie `DomainEventHandlerNames` : xUnit refuse une théorie sans données, test nominatif des handlers) et la remplacer par une assertion explicite `DomainEventHandlerTypes().ShouldBeEmpty()` qui documente le cas ; la non-vacuité ne porte que sur les commandes et les requêtes ;
   - **Particularité Appointment** : **4** tests MediatR dans `Healthy.Appointment.Application.Tests/DependencyInjectionTests.cs` : `...ThenRegistersMediatR`, `...ThenRegistersPipelineBehaviors`, `...ThenRegistersHandlers` et `...ThenPipelineBehaviorsAreInCorrectOrder` ; ce dernier (présence de `LoggingBehavior` et `ValidationBehavior`, ordre déduit de l'enregistrement) est remplacé par les théories de chaîne par commande et par requête (Logging, Validation, Retry, handler), plus fortes : justifier dans la note ; le test nominatif des `IDomainEventHandler<>` liste les **6** handlers d'Appointment ; dans `Healthy.Appointment.Infrastructure.Tests/DependencyInjectionTests.cs`, le commentaire `// Adds MediatR` (ligne 74) fait échouer le `git grep` : le réécrire en français (`// Enregistre les gestionnaires CQRS`) ; les tests Infrastructure des autres services appellent `AddApplicationServices` une seule fois (vérifié par `git grep`) : D12 ne les concerne pas ;
   - handlers d'événements de domaine : un test par handler (`HandleAsync`) s'il n'en existe pas, qui vérifie la **charge utile complète** écrite par `IOutboxWriter` (clé de routage, nom de type, désérialisation et comparaison des champs du catalogue) ;
   - **test D15** : copier `Healthy.Billing.Api.Tests/Controllers/FromServicesResolutionTests.cs` dans `Healthy.<S>.Api.Tests` (conteneur construit comme dans `Program`, hôte non démarré, environnement Development, chaînes de connexion en mémoire ; ajouter la `ProjectReference` vers `Healthy.Shared.Testing` si elle manque, aucun package) ; adapter les appels de la composition racine aux méthodes de `Program` du service (`AddApplicationServices`, `AddInfrastructureServices`, `AddApiHealthChecks`, etc.) ; **garder ce test aligné sur `Program.cs`** (forme « à défaut » de D15 : la fabrique des tests d'API `ApiFactoryBase` exige Docker). Ce que le test garde : la résolution de chaque paramètre `[FromServices]` (helper) **et**, l'environnement Development activant `ValidateOnBuild`, toute injection par constructeur non résolvable (handlers d'intégration, handlers CQRS décorés), qui fait échouer `builder.Build()` ;
   - **tests de contrôleur de Notification** : les `Mock<IMediator>` y sont déclarés **localement dans chaque test** (pas de champ de classe) : remplacer chacun par le mock du handler concerné, test par test, sans regrouper les tests ;
   - tests d'intégration : `IMediator` devient le handler résolu par `GetRequiredService<ICommandHandler<X, Result<...>>>()` ; **ne jamais supprimer ni affaiblir** une assertion.
10. **README du service** : réécrire en français la mention de MediatR (sinon le `git grep` n'est pas vide).
11. **Vérifier** (check-list) :

    ```powershell
    dotnet build Healthy.<S>/Healthy.<S>.slnx
    dotnet test Healthy.<S>/Healthy.<S>.slnx --filter "Category!=Integration"
    git grep -n "MediatR" -- "Healthy.<S>/*" ":(exclude)Healthy.<S>/tests/Healthy.<S>.ArchitectureTests"     # vide
    git grep -n "IMediator\|ISender\|INotificationHandler\|IRequestHandler" -- "Healthy.<S>/*"            # vide
    git grep -nE "I(Command|Query)Handler<[A-Za-z]+>[ )]" -- "Healthy.<S>/src/*"                          # vide : aucune injection à arité 1 (contrôleurs, handlers d'intégration)
    foreach ($s in git ls-files '*.slnx' | ? { $_ -notin 'healthy.slnx','Healthy.E2E/Healthy.E2E.slnx' }) { dotnet test $s --filter "Category!=Integration" }
    dotnet build healthy.slnx
    ```

    Le test D15 (`FromServicesResolutionTests`) fait partie de `dotnet test` de la solution ; mutation à refaire une fois par service au besoin : ajouter temporairement une action avec un `[FromServices]` non enregistré (par exemple `IFormatProvider`) : le test doit devenir rouge ; restaurer à l'identique.

    Preuve 5.A.7 : retirer temporairement le `Skip` de la règle dans `Healthy.<S>.ArchitectureTests`, exécuter, consigner, **restaurer à l'identique** (copie de sauvegarde, pas de `sed -i` : le fichier doit rester byte-identique). Puis copie fraîche vers WSL (`rm -rf ~/hs-it; rsync -a --exclude bin --exclude obj --exclude node_modules --exclude .git /mnt/c/Cheick/healthy/ ~/hs-it/`) et `wsl bash -lc 'cd ~/hs-it/Healthy.<S> && dotnet test Healthy.<S>.slnx --filter "Category=Integration" --logger "console;verbosity=normal"'` ; ajouter les solutions dont les tests publient des événements consommés par `<S>` (ou consomment les siens) si elles en ont. Les décomptes viennent des lignes `Passed` / `Failed` par test.
12. **Note** : section de la tâche (livré, décomptes avant / après par projet, alias introduits, écarts), tableau d'avancement ; cocher le plan.

**Convention D14 en pratique (exemples Billing)** :

- Fichier qui importait `Common` pour `ICommand` / `IQuery` / `ICommandHandler` / `IQueryHandler` uniquement : `using Healthy.Shared.Application.Cqrs;` seul (`CreateInvoiceCommand.cs`, `GetInvoicesQueryHandler.cs`).
- Fichier qui utilise aussi des types non génériques de `Common` : `using Healthy.Shared.Application.Cqrs;` et un alias par type, placé après les `using` :

  ```csharp
  using Healthy.Shared.Application.Cqrs;
  using IDomainEventDispatcher = Healthy.Shared.Application.Common.IDomainEventDispatcher;
  using IUnitOfWork = Healthy.Shared.Application.Common.IUnitOfWork;
  using UniqueConstraintViolationException = Healthy.Shared.Application.Common.UniqueConstraintViolationException;
  ```

  (`CreateInvoiceCommandHandler.cs`) ; même chose pour `IOutboxWriter`, `IntegrationEventFailure` (classe statique), `PermanentIntegrationEventException`.
- Type **générique** de `Common` (un alias ne peut pas désigner un générique ouvert) : nom complet à l'endroit d'usage, par exemple `: Healthy.Shared.Application.Common.IIntegrationEventHandler<AppointmentCompletedIntegrationEvent>`.
- Fichier qui n'importe pas `Cqrs` : aucune ambiguïté, il garde `using Healthy.Shared.Application.Common;` (D14 amendée, REV-05-019).
- **Cas Notification** : `Notification.Application/DependencyInjection.cs` importe `Common` (8 enregistrements `services.AddScoped<IIntegrationEventHandler<...>, ...>()`, types génériques) et aurait besoin de `Cqrs` pour `AddCqrsHandlers`. Deux formes conformes à D14 : (a) importer `Cqrs` et écrire les **8** types en nom complet (`Healthy.Shared.Application.Common.IIntegrationEventHandler<PatientCreatedIntegrationEvent>`, etc.) ; (b) ne pas importer `Cqrs` et appeler `Healthy.Shared.Application.Cqrs.CqrsServiceCollectionExtensions.AddCqrsHandlers(services, Assembly.GetExecutingAssembly())` (un seul nom complet, le fichier garde `using ...Common;` et n'a rien à reconvertir en Task 13). Forme recommandée : (b), à confirmer en revue de la Task 10.

**Pièges rencontrés** :

| Piège | Solution |
| --- | --- |
| Après retrait de MediatR, les handlers d'intégration compilent mal tant que `mediator.Send` est là : les erreurs apparaissent en cascade (`'object' ne contient pas de définition pour 'IsSuccess'`) | Remplacer le champ injecté et l'appel ensemble (étape 5) |
| `[FromServices]` avant des paramètres à valeur par défaut | Handler en premier paramètre |
| Projet de tests Application sans `Microsoft.Extensions.Logging` : `AddLogging()` introuvable | `services.AddSingleton(typeof(ILogger<>), typeof(NullLogger<>))` (aucun package ajouté) |
| La décoration remplace le descripteur d'un handler : `services.Single(s => s.ServiceType == ...)` n'est pas fiable sur la collection brute | Vérifier la chaîne par résolution, pas par les descripteurs |
| README du service citant MediatR : fait échouer le `git grep` | Réécrire la ligne (étape 10) |
| `[FromServices] ICommandHandler<Cmd>` (arité 1) compile et passe les tests de contrôleur, mais n'est pas résolvable (D9) : erreur 500 à la première requête | Forme `ICommandHandler<Cmd, Result>` (étape 8) ; test D15 et recherche `git grep` de la check-list |
| Test D15 : `AddSharedApiDefaults` exige `Authentication:Authority` hors Development | Construire le conteneur avec `WebApplicationOptions { EnvironmentName = Environments.Development }` et des chaînes de connexion en mémoire ; l'hôte n'est jamais démarré (aucun accès PostgreSQL / RabbitMQ). Development active `ValidateOnBuild` : le test garde aussi les injections par constructeur. Le test reproduit les appels de `Program.cs` (la fabrique `ApiFactoryBase` exige Docker) : le mettre à jour avec `Program.cs` |
| Création de la mutation D15 avec `ICommandHandler<DeleteInvoiceCommand>` : ne compile pas (`DeleteInvoiceCommand` est `ICommand<Result>`, pas `ICommand`) | Utiliser un type non enregistré (par exemple `IFormatProvider`) pour la mutation |
| `sed -i` sur un fichier à fins de ligne CRLF : risque d'altération (Git signale la conversion) | Scripts Python lisant en binaire, normalisant `\r\n` puis restaurant ; sauvegarde et `cp` pour la restauration du `Skip` |
| Fenêtre WSL : un `&` dans une commande lancée en arrière-plan détache la sortie | Lancer `wsl ...` directement avec `run_in_background` |
| `git worktree add` sous `.../scratchpad/...` pour mesurer les décomptes « avant » : `Filename too long` (chemin Windows trop long) | Créer le worktree dans un chemin court (`git worktree add -f C:/hsb HEAD`), mesurer, puis `git worktree remove --force` |
| Logs WSL d'intégration : les lignes `Failed executing DbCommand` et `Failed to determine the https port` comptent comme des « Failed » si on cherche `Failed` sans ancrage | Compter les lignes `^\s+Passed ` / `^\s+Failed ` par test, ou lire le résumé `Total tests` / `Passed` de fin de sortie (`Test Run Successful.`) ; le test de concurrence MedicalRecords journalise volontairement des violations d'unicité |
| Projet de tests Application sans `PackageReference` `Microsoft.Extensions.DependencyInjection` (cas de Notification, sans `DependencyInjectionTests` préexistant) : `ServiceProvider` / `BuildServiceProvider(ServiceProviderOptions)` introuvables (seule l'abstraction arrive par transitivité) | Ajouter le `PackageReference` `Microsoft.Extensions.DependencyInjection` à la version déjà utilisée par Billing (10.0.6), seul ajout au `.csproj` de tests ; à consigner comme écart |
| Scripts Python lancés depuis Git Bash : un chemin `/tmp/x.py` lu **dans** le script n'est pas résolu par Python Windows ; dans une chaîne non brute, `Healthy.Shared\tests\...` devient une tabulation | Passer le script en argument ou utiliser le chemin Windows ; échapper les antislashs et relire le diff du `.csproj` |
| Mutation D15 sur une action à arité 1 : changer seulement le contrôleur rend les tests de contrôleur (mocks typés) non compilables, et l'échec n'est plus celui du test D15 | Changer aussi, temporairement, le type du mock correspondant dans les tests de contrôleur ; restaurer les deux fichiers (SHA-1) |

**Temps passé** : environ 25 minutes d'exécution (rédaction du code et des tests : ~15 min ; validations des 9 solutions : ~5 min ; WSL : environ 3 min), pour 1 service de 5 messages, 2 événements de domaine, 2 handlers d'intégration. Estimation pour les services suivants : de l'ordre de 20 à 30 minutes par service de taille comparable (Appointment, 207 tests, 6 événements de domaine et 5 handlers à arité 1, plus long).

## Task 6 : Patient (4.4)

Statut : **fait** (mode opératoire de la Task 5 appliqué à la lettre ; livré par le commit `e1021eb`). Aucun fichier de `Healthy.Shared/src` ni d'un autre service modifié. Pas de case dédiée dans le plan pour la Task 6 (tableau des Tasks 6 à 11) : la trace est ici seulement.

### Livraison

| Couche | Changement |
| --- | --- |
| Application | 4 commandes (`CreatePatient`, `UpdatePatient`, `UpdateLastActivityDate`, `DeletePatient`) et 2 requêtes (`GetPatientById`, `GetPatients`) : interfaces `Cqrs` ; 6 handlers : `HandleAsync`, `sealed`, paramètre renommé `command` / `query` ; `PatientCreatedEventHandler` et `PatientUpdatedEventHandler` : `IDomainEventHandler<T>`, `HandleAsync(T domainEvent, ...)`, toujours dans `DomainEvents.Handlers` et par `IOutboxWriter` ; `DependencyInjection.cs` : `AddValidatorsFromAssembly` + `AddCqrsHandlers(Assembly.GetExecutingAssembly())` ; aucun handler d'intégration (rien à migrer) ; aucun handler à arité 1 (`DeletePatientCommand` est `ICommand<Result>`) |
| Packages | `PackageReference` MediatR retiré des `.csproj` Application **et** Infrastructure |
| Api | `PatientsController` sans constructeur ; chaque action reçoit son handler en `[FromServices]` en premier paramètre (D4), y compris `GetList` (avant les paramètres à valeur par défaut) ; routes, verbes, codes, `[Authorize]` inchangés |
| Documentation | `Healthy.Patient/README.md` : « CQRS (MediatR) » réécrit en « CQRS à décorateurs (journalisation, validation, nouvelle tentative) » |
| Tests | voir ci-dessous |

### Tests : adaptations et décomptes

Aucun test affaibli ; assertions inchangées. **3 tests propres à MediatR de `DependencyInjectionTests` supprimés et remplacés** (règle 5 de `CLAUDE.md`).

- `PatientsControllerTests` : 6 mocks de handlers (un par couple message / résultat), `new PatientsController()`, handler en premier argument ; les 22 tests existants sont inchangés.
- Handlers de commande et de requête : `Handle` devient `HandleAsync`.
- `Infrastructure.Tests/Outbox/ProducerExchangeConfigurationTests` : appelait `PatientCreatedEventHandler.Handle(new DomainEventNotification<...>(...))` (non relevé par le `git grep` d'inventaire du mode opératoire, qui ne cherche pas `Handle(`) ; devient `HandleAsync(domainEvent, ...)`, assertions inchangées. **Piège ajouté** : l'inventaire ne voit pas les tests d'Infrastructure qui appellent un handler d'événement de domaine par `Handle(` ; la compilation de la solution les révèle.
- `DependencyInjectionTests` (Application.Tests) : modèle Billing (théories par réflexion : une par commande, chaîne Logging, Validation, Retry, handler ; une par requête ; une par handler d'événement de domaine ; non-vacuité ; D12 ; contrôle nominatif des 2 `IDomainEventHandler<>` `PatientCreated` / `PatientUpdated`). Dépendances simulées : `IPatientRepository`, `IUnitOfWork`, `IDomainEventDispatcher`, `IOutboxWriter`, `ICorrelationIdProvider`, `IApplicationRetryPipeline`, `ILogger<>` par `NullLogger<>`.
- `PatientDomainEventHandlersTests` (nouveau, 3 tests) : clé de routage, nom de type, **charge utile complète** (6 champs du catalogue, § Patient, plus `OccurredOn`, noms JSON, champs facultatifs nuls).
- `FromServicesResolutionTests` (Api.Tests, nouveau, 1 test) : D15, aligné sur `Program.cs` de Patient (`AddSharedApiDefaults("Patient API")`, `AddApplicationServices`, `AddInfrastructureServices`, `AddApiHealthChecks`) ; `ProjectReference` vers `Healthy.Shared.Testing` ajoutée à `Healthy.Patient.Api.Tests.csproj` (aucun package).

Correspondance des 3 tests supprimés de `DependencyInjectionTests` :

| Test supprimé (MediatR) | Remplacé par | Justification |
| --- | --- | --- |
| `...ThenRegistersMediatR` | `...ThenRegistersCqrsHandlers` | Le médiateur n'existe plus ; vérifie la présence des descripteurs `ICommandHandler<,>` et `IQueryHandler<,>` ; la résolution effective est vérifiée par les théories |
| `...ThenRegistersPipelineBehaviors` | Théories `GivenCommand_..._ThenChainIsLoggingValidationRetryHandler` (4) et `GivenQuery_..._ThenChainIsLoggingValidationHandlerWithoutRetry` (2) | Plus fortes : résolution de chaque handler, présence et ordre de la chaîne, Retry exclu des requêtes |
| `...ThenRegistersHandlers` | `...ThenRegistersCqrsHandlers` et résolution de chaque handler par les théories | Mêmes descripteurs, plus résolution effective ; handlers d'événements de domaine résolus aussi |

| Projet de tests Patient | Avant | Après |
| --- | ---: | ---: |
| Domain.Tests | 8 | 8 |
| Application.Tests | 51 | 63 (+12 : DI +9 nets, domaine +3) |
| Infrastructure.Tests | 34 | 34 |
| Api.Tests | 22 | 23 (+1 : D15) |
| ArchitectureTests | 7 (1 ignoré) | 7 (1 ignoré) |
| **Total unitaire** | **122** | **135** |
| IntegrationTests (WSL) | 24 | 24 (inchangé) |

### Alias D14 introduits (à reconvertir en Task 13)

`IUnitOfWork` (4 handlers de commande), `IDomainEventDispatcher` (`CreatePatientCommandHandler`, `UpdatePatientCommandHandler`), `IOutboxWriter` (2 handlers d'événements de domaine, `PatientDomainEventHandlersTests`, `DependencyInjectionTests`), plus `IUnitOfWork` et `IDomainEventDispatcher` dans `DependencyInjectionTests`. Aucun type générique de `Common` en nom complet (pas de handler d'intégration). Les fichiers qui n'importent pas `Cqrs` gardent `using Healthy.Shared.Application.Common;` (Infrastructure, tests de handlers, `ProducerExchangeConfigurationTests`).

### Validations

- `dotnet build Healthy.Patient/Healthy.Patient.slnx` : 0 avertissement, 0 erreur ; `dotnet test ... --filter "Category!=Integration"` : vert, 135 (134 réussis, 1 ignoré : 5.A.7).
- `git grep -n "MediatR" -- "Healthy.Patient/*" ":(exclude)Healthy.Patient/tests/Healthy.Patient.ArchitectureTests"`, `git grep -n "IMediator\|ISender\|INotificationHandler\|IRequestHandler" -- "Healthy.Patient/*"` et `git grep -nE "I(Command|Query)Handler<[A-Za-z]+>[ )]" -- "Healthy.Patient/src/*"` : **vides**.
- Les 9 solutions, `Category!=Integration` : 0 échec (Appointment 216 ; Billing 123 ; Gateway 14 ; Inventory 95 ; MedicalRecords 96 ; Notification 54 ; Patient 135 ; Shared 344 dont 1 ignoré ; Staff 98) ; `dotnet build healthy.slnx` : 0 avertissement, 0 erreur.
- **Mutation D15** : action `[HttpGet("probe")] Probe([FromServices] IFormatProvider handler)` ajoutée temporairement à `PatientsController` : le test devient rouge (`PatientsController.Probe(IFormatProvider handler): service System.IFormatProvider is not registered.`) ; contrôleur restauré, SHA-1 identique avant et après (`c779ece504485a304e4cfacbff85c9573a90172a`).
- **Règle 5.A.7 (preuve temporaire)** : `Skip` retiré de `Healthy.Patient.ArchitectureTests`, exécution : **vert** (7 réussis, 0 ignoré) ; fichier restauré par copie de sauvegarde, SHA-1 identique (`2c8cba72b9b329db893586381687d29a08cc267c`), `git status` propre sur ce fichier.
- Intégration sous WSL (copie fraîche, `Healthy.Patient.slnx`, `Category=Integration`) : **24 réussis, 0 échec** sur 24 (17,6 s). Aucune autre solution rejouée : Notification et MedicalRecords consomment `patient.created`, mais leur code n'est pas modifié.

### Écarts

- Aucun écart au plan ; le validateur de `UpdateLastActivityDate` existait déjà (rien à créer).
- Test d'Infrastructure `ProducerExchangeConfigurationTests` à adapter (voir ci-dessus) : non listé par le mode opératoire.

## Task 7 : Staff (4.5)

Statut : **fait** (mode opératoire de la Task 5 appliqué à la lettre ; livré par le commit `51414ad`). Aucun fichier de `Healthy.Shared/src`, de Patient ni d'un autre service modifié. Pas de case dédiée dans le plan pour la Task 7 : la trace est ici seulement.

### Livraison

| Couche | Changement |
| --- | --- |
| Application | 3 commandes (`CreateStaff`, `UpdateStaff`, `DeleteStaff`) et 2 requêtes (`GetStaff`, `GetStaffById`) : interfaces `Cqrs` ; 5 handlers : `HandleAsync`, `sealed`, paramètre renommé `command` / `query` ; `StaffCreatedEventHandler` et `StaffUpdatedEventHandler` : `IDomainEventHandler<T>`, `HandleAsync(T domainEvent, ...)`, toujours dans `DomainEvents.Handlers` et par `IOutboxWriter` ; `DependencyInjection.cs` : `AddValidatorsFromAssembly` + `AddCqrsHandlers(Assembly.GetExecutingAssembly())` ; aucun handler d'intégration ; aucun handler à arité 1 (`DeleteStaffCommand` est `ICommand<Result>`) |
| Packages | `PackageReference` MediatR retiré des `.csproj` Application **et** Infrastructure |
| Api | `StaffController` sans constructeur ; chaque action reçoit son handler en `[FromServices]` en premier paramètre (D4), y compris `GetList` (avant les paramètres à valeur par défaut) ; routes, verbes, codes, `[Authorize]` inchangés |
| Documentation | `Healthy.Staff/README.md` : « CQRS (MediatR) » réécrit en « CQRS à décorateurs (journalisation, validation, nouvelle tentative) » |
| Tests | voir ci-dessous |

### Tests : adaptations et décomptes

Aucun test affaibli ; assertions inchangées. **3 tests propres à MediatR de `DependencyInjectionTests` supprimés et remplacés** (règle 5 de `CLAUDE.md`). Inventaire élargi : `\.Handle(` et `DomainEventNotification` cherchés dans tous les projets de tests de Staff (y compris Infrastructure.Tests) : seuls les tests de handlers de commande et de requête appellent `.Handle(` ; **aucun** test d'Infrastructure n'appelle un handler d'événement de domaine (contrairement à Patient).

- `StaffControllerTests` : 5 mocks de handlers (un par couple message / résultat : `GetStaffById`, `GetStaff`, `CreateStaff`, `UpdateStaff`, `DeleteStaff`), `new StaffController()`, handler en premier argument ; les 17 tests existants sont inchangés.
- Handlers de commande et de requête : `Handle` devient `HandleAsync`.
- `DependencyInjectionTests` (Application.Tests) : modèle Billing / Patient (théories par réflexion : une par commande, chaîne Logging, Validation, Retry, handler ; une par requête ; une par handler d'événement de domaine ; non-vacuité ; D12 ; contrôle nominatif des 2 `IDomainEventHandler<>` `StaffCreated` / `StaffUpdated`). Dépendances simulées : `IStaffRepository`, `IUnitOfWork`, `IDomainEventDispatcher`, `IOutboxWriter`, `ICorrelationIdProvider`, `IApplicationRetryPipeline`, `ILogger<>` par `NullLogger<>`.
- `StaffDomainEventHandlersTests` (nouveau, 3 tests) : clé de routage, nom de type, **charge utile complète** (11 champs du catalogue, § Staff, dont `Schedule` en `HH:mm`, plus `OccurredOn`, noms JSON, champs facultatifs nuls et listes vides).
- `FromServicesResolutionTests` (Api.Tests, nouveau, 1 test) : D15, aligné sur `Program.cs` de Staff (`AddSharedApiDefaults("Staff API")`, `AddApplicationServices`, `AddInfrastructureServices`, `AddApiHealthChecks`) ; `ProjectReference` vers `Healthy.Shared.Testing` ajoutée à `Healthy.Staff.Api.Tests.csproj` (aucun package).

Correspondance des 3 tests supprimés de `DependencyInjectionTests` :

| Test supprimé (MediatR) | Remplacé par | Justification |
| --- | --- | --- |
| `...ThenRegistersMediatR` | `...ThenRegistersCqrsHandlers` | Le médiateur n'existe plus ; vérifie la présence des descripteurs `ICommandHandler<,>` et `IQueryHandler<,>` ; la résolution effective est vérifiée par les théories |
| `...ThenRegistersPipelineBehaviors` | Théories `GivenCommand_..._ThenChainIsLoggingValidationRetryHandler` (3) et `GivenQuery_..._ThenChainIsLoggingValidationHandlerWithoutRetry` (2) | Plus fortes : résolution de chaque handler, présence et ordre de la chaîne, Retry exclu des requêtes |
| `...ThenRegistersHandlers` | `...ThenRegistersCqrsHandlers` et résolution de chaque handler par les théories | Mêmes descripteurs, plus résolution effective ; handlers d'événements de domaine résolus aussi |

| Projet de tests Staff | Avant | Après |
| --- | ---: | ---: |
| Domain.Tests | 17 | 17 |
| Application.Tests | 35 | 46 (+11 : DI +8 nets, domaine +3) |
| Infrastructure.Tests | 22 | 22 |
| Api.Tests | 17 | 18 (+1 : D15) |
| ArchitectureTests | 7 (1 ignoré) | 7 (1 ignoré) |
| **Total unitaire** | **98** | **110** |
| IntegrationTests (WSL) | 22 | 22 (inchangé) |

### Alias D14 introduits (à reconvertir en Task 13)

`IUnitOfWork` (3 handlers de commande), `IDomainEventDispatcher` (`CreateStaffCommandHandler`, `UpdateStaffCommandHandler`), `IOutboxWriter` (2 handlers d'événements de domaine, `StaffDomainEventHandlersTests`, `DependencyInjectionTests`), plus `IUnitOfWork` et `IDomainEventDispatcher` dans `DependencyInjectionTests`. Aucun type générique de `Common` en nom complet (pas de handler d'intégration). Les fichiers qui n'importent pas `Cqrs` gardent `using Healthy.Shared.Application.Common;` (Infrastructure : `DependencyInjection.cs`, `StaffUnitOfWork.cs`, `DependencyInjectionTests`).

### Validations

- `dotnet build Healthy.Staff/Healthy.Staff.slnx` : 0 avertissement, 0 erreur ; `dotnet test ... --filter "Category!=Integration"` : vert, 110 (109 réussis, 1 ignoré : 5.A.7).
- `git grep -n "MediatR" -- "Healthy.Staff/*" ":(exclude)Healthy.Staff/tests/Healthy.Staff.ArchitectureTests"`, `git grep -n "IMediator\|ISender\|INotificationHandler\|IRequestHandler" -- "Healthy.Staff/*"` et `git grep -nE "I(Command|Query)Handler<[A-Za-z]+>[ )]" -- "Healthy.Staff/src/*"` : **vides** ; `git grep -n "DomainEventNotification\|\.Handle("` sur Staff : vide aussi.
- Les 9 solutions, `Category!=Integration` : 0 échec (Appointment 216 ; Billing 123 ; Gateway 14 ; Inventory 95 ; MedicalRecords 96 ; Notification 54 ; Patient 135 ; Shared 344 dont 1 ignoré ; Staff 110) ; `dotnet build healthy.slnx` : 0 avertissement, 0 erreur.
- **Mutation D15** : action `[HttpGet("probe")] Probe([FromServices] IFormatProvider handler)` ajoutée temporairement à `StaffController` : le test devient rouge (`StaffController.Probe(IFormatProvider handler): service System.IFormatProvider is not registered.`) ; contrôleur restauré, SHA-1 identique avant et après (`7188644f9409c96998ecb2007fc2f1eaa140b33e`).
- **Règle 5.A.7 (preuve temporaire)** : `Skip` retiré de `Healthy.Staff.ArchitectureTests`, exécution : **vert** (7 réussis, 0 ignoré) ; fichier restauré par copie de sauvegarde, SHA-1 identique (`65be7b6f6fd24ec9624cc36907eb3c29a7824fe6`), `git status` propre sur ce fichier.
- Intégration sous WSL (copie fraîche, `Healthy.Staff.slnx`, `Category=Integration`) : **22 réussis, 0 échec** sur 22 (18,3 s). Aucune autre solution rejouée : Staff publie `staff.staff.created` / `updated`, consommés par personne.

### Écarts

- Aucun écart au plan. Aucun nouveau piège (le piège des `.Handle(` d'Infrastructure.Tests, ajouté par la Task 6, ne s'appliquait pas : recherche vide).

## Task 8 : Inventory (4.6)

Statut : **fait** (mode opératoire de la Task 5 appliqué à la lettre ; livré par le commit `a2b4528`). Aucun fichier de `Healthy.Shared/src`, de Patient, de Staff ni d'un autre service modifié. Pas de case dédiée dans le plan pour la Task 8 : la trace est ici seulement.

### Livraison

| Couche | Changement |
| --- | --- |
| Application | 4 commandes (`CreateItem`, `UpdateItem`, `AdjustItemQuantity`, `DeleteItem`) et 2 requêtes (`GetItemById`, `GetItems`) : interfaces `Cqrs` ; 6 handlers : `HandleAsync`, `sealed`, paramètre renommé `command` / `query` ; `InventoryItemCreatedEventHandler` et `InventoryItemUpdatedEventHandler` : `IDomainEventHandler<T>`, `HandleAsync(T domainEvent, ...)`, toujours dans `DomainEvents.Handlers` et par `IOutboxWriter` (alias) ; `DependencyInjection.cs` : `AddValidatorsFromAssembly` + `AddCqrsHandlers(Assembly.GetExecutingAssembly())` ; aucun handler d'intégration ; aucun handler à arité 1 (`DeleteItemCommand` est `ICommand<Result>`) |
| Packages | `PackageReference` MediatR retiré du `.csproj` Application ; le `.csproj` Infrastructure ne référençait **pas** MediatR (rien à retirer) |
| Api | `ItemsController` sans constructeur ; chaque action reçoit son handler en `[FromServices]` en premier paramètre (D4), y compris `GetList` (avant les paramètres à valeur par défaut) ; routes, verbes, codes, `[Authorize]` inchangés |
| Documentation | `Healthy.Inventory/README.md` : « CQRS (MediatR) » réécrit en « CQRS à décorateurs (journalisation, validation, nouvelle tentative) » |
| Tests | voir ci-dessous |

### Tests : adaptations et décomptes

Aucun test affaibli ; assertions inchangées. **3 tests propres à MediatR de `DependencyInjectionTests` supprimés et remplacés** (règle 5 de `CLAUDE.md`). Inventaire élargi : `\.Handle(` et `DomainEventNotification` cherchés dans tous les projets de tests (y compris Infrastructure.Tests) : seuls les tests de handlers de commande et de requête appellent `.Handle(` (14 appels, 6 fichiers) ; **aucun** test d'Infrastructure n'appelle un handler d'événement de domaine.

- `ItemsControllerTests` : 6 mocks de handlers (un par couple message / résultat : `GetItemById`, `GetItems`, `CreateItem`, `UpdateItem`, `AdjustItemQuantity`, `DeleteItem`), `new ItemsController()`, handler en premier argument ; les 20 usages du mock du médiateur sont remplacés un à un, les 21 tests existants sont inchangés.
- Handlers de commande et de requête : `Handle` devient `HandleAsync`.
- `DependencyInjectionTests` (Application.Tests) : modèle Billing / Staff (théories par réflexion : une par commande, chaîne Logging, Validation, Retry, handler ; une par requête ; une par handler d'événement de domaine ; non-vacuité ; D12 ; contrôle nominatif des 2 `IDomainEventHandler<>` `InventoryItemCreated` / `InventoryItemUpdated`). Dépendances simulées : `IInventoryItemRepository`, `IUnitOfWork`, `IDomainEventDispatcher`, `IOutboxWriter`, `ICorrelationIdProvider`, `IApplicationRetryPipeline`, `ILogger<>` par `NullLogger<>`.
- `InventoryDomainEventHandlersTests` (nouveau, 2 tests) : clé de routage, nom de type, **charge utile complète** (6 champs du catalogue, § Inventory : `itemId`, `itemCode`, `name`, `category`, `unit`, `quantity`, plus `OccurredOn`).
- `FromServicesResolutionTests` (Api.Tests, nouveau, 1 test) : D15, aligné sur `Program.cs` d'Inventory (`AddSharedApiDefaults("Inventory API")`, `AddApplicationServices`, `AddInfrastructureServices`, `AddApiHealthChecks`) ; `ProjectReference` vers `Healthy.Shared.Testing` ajoutée à `Healthy.Inventory.Api.Tests.csproj` (aucun package).

Correspondance des 3 tests supprimés de `DependencyInjectionTests` :

| Test supprimé (MediatR) | Remplacé par | Justification |
| --- | --- | --- |
| `...ThenRegistersMediatR` | `...ThenRegistersCqrsHandlers` | Le médiateur n'existe plus ; vérifie la présence des descripteurs `ICommandHandler<,>` et `IQueryHandler<,>` ; la résolution effective est vérifiée par les théories |
| `...ThenRegistersPipelineBehaviors` | Théories `GivenCommand_..._ThenChainIsLoggingValidationRetryHandler` (4) et `GivenQuery_..._ThenChainIsLoggingValidationHandlerWithoutRetry` (2) | Plus fortes : résolution de chaque handler, présence et ordre de la chaîne, Retry exclu des requêtes |
| `...ThenRegistersHandlers` | `...ThenRegistersCqrsHandlers` et résolution de chaque handler par les théories | Mêmes descripteurs, plus résolution effective ; handlers d'événements de domaine résolus aussi |

| Projet de tests Inventory | Avant | Après |
| --- | ---: | ---: |
| Domain.Tests | 7 | 7 |
| Application.Tests | 35 | 46 (+11 : DI +9 nets, domaine +2) |
| Infrastructure.Tests | 25 | 25 |
| Api.Tests | 21 | 22 (+1 : D15) |
| ArchitectureTests | 7 (1 ignoré) | 7 (1 ignoré) |
| **Total unitaire** | **95** | **107** |
| IntegrationTests (WSL) | 24 | 24 (inchangé) |

### Alias D14 introduits (à reconvertir en Task 13)

`IUnitOfWork` (3 handlers de commande), `IDomainEventDispatcher` (`CreateItemCommandHandler`, `UpdateItemCommandHandler`), `IOutboxWriter` (2 handlers d'événements de domaine, `InventoryDomainEventHandlersTests`, `DependencyInjectionTests`), plus `IUnitOfWork` et `IDomainEventDispatcher` dans `DependencyInjectionTests`. Aucun type générique de `Common` en nom complet. Les fichiers qui n'importent pas `Cqrs` gardent `using Healthy.Shared.Application.Common;` (Infrastructure : `DependencyInjection.cs`, `InventoryUnitOfWork.cs`, `DependencyInjectionTests`).

### Validations

- `dotnet build Healthy.Inventory/Healthy.Inventory.slnx` : 0 avertissement, 0 erreur ; `dotnet test ... --filter "Category!=Integration"` : vert, 107 (106 réussis, 1 ignoré : 5.A.7).
- `git grep -n "MediatR" -- "Healthy.Inventory/*" ":(exclude)Healthy.Inventory/tests/Healthy.Inventory.ArchitectureTests"`, `git grep -n "IMediator\|ISender\|INotificationHandler\|IRequestHandler" -- "Healthy.Inventory/*"` et `git grep -nE "I(Command|Query)Handler<[A-Za-z]+>[ )]" -- "Healthy.Inventory/src/*"` : **vides** ; `git grep -n "DomainEventNotification\|\.Handle("` sur Inventory : vide aussi.
- Les 9 solutions, `Category!=Integration` : 0 échec (Appointment 216 ; Billing 123 ; Gateway 14 ; Inventory 107 ; MedicalRecords 96 ; Notification 54 ; Patient 135 ; Shared 341 ; Staff 110 ; totaux, avec 1 test ignoré par solution sauf Gateway) ; `dotnet build healthy.slnx` : 0 avertissement, 0 erreur.
- **Mutation D15** : action `[HttpGet("probe")] Probe([FromServices] IFormatProvider handler)` ajoutée temporairement à `ItemsController` : le test devient rouge (`ItemsController.Probe(IFormatProvider handler): service System.IFormatProvider is not registered.`) ; contrôleur restauré, SHA-1 identique avant et après (`873d8135144731a73e9d3b889d785537f6116ad3`).
- **Règle 5.A.7 (preuve temporaire)** : `Skip` retiré de `Healthy.Inventory.ArchitectureTests`, exécution : **vert** (7 réussis, 0 ignoré) ; fichier restauré par copie de sauvegarde, SHA-1 identique (`1fae342694396de2b107eac75b6ad198c4c8162a`), `git status` propre sur ce fichier.
- Intégration sous WSL (copie fraîche, `Healthy.Inventory.slnx`, `Category=Integration`) : **24 réussis, 0 échec** sur 24 (15,0 s). Aucune autre solution rejouée : Inventory publie `inventory.item.created` / `updated`, sans consommateur (catalogue).

### Écarts

- Aucun écart au plan. Aucun nouveau piège (le `.csproj` Infrastructure ne référençait pas MediatR ; aucun `.Handle(` d'événement de domaine dans les tests d'Infrastructure).

## Task 9 : MedicalRecords (4.7)

Statut : **fait** (mode opératoire de la Task 5 appliqué à la lettre ; livré par le commit `efa79bd`). Aucun fichier de `Healthy.Shared`, des autres services, du plan ni du catalogue modifié. Pas de case dédiée dans le plan pour la Task 9 : la trace est ici seulement.

### Livraison

| Couche | Changement |
| --- | --- |
| Application | 3 commandes (`CreateMedicalRecord`, `UpdateMedicalRecord`, `DeleteMedicalRecord`) et 2 requêtes (`GetMedicalRecordById`, `GetMedicalRecordsByPatientId`) : interfaces `Cqrs` ; 5 handlers : `HandleAsync`, `sealed`, paramètre renommé `command` / `query` ; `MedicalRecordCreatedEventHandler` et `MedicalRecordUpdatedEventHandler` : `IDomainEventHandler<T>`, `HandleAsync(T domainEvent, ...)`, toujours dans `DomainEvents.Handlers` et par `IOutboxWriter` (alias) ; `DependencyInjection.cs` : `AddValidatorsFromAssembly` + `AddCqrsHandlers(Assembly.GetExecutingAssembly())` ; aucun handler à arité 1 (`DeleteMedicalRecordCommand` est `ICommand<Result>`) |
| Handler d'intégration | `PatientCreatedIntegrationEventHandler` (seul handler d'intégration utilisant `IMediator` des 7 services) : `IMediator` remplacé par `ICommandHandler<CreateMedicalRecordCommand, Result<MedicalRecordResponse>>` (paramètre `createHandler`), `mediator.Send(command, ct)` par `createHandler.HandleAsync(command, ct)` ; `using Healthy.Shared.Domain.Common;` et `using Healthy.MedicalRecords.Application.DTOs;` ajoutés ; logique inchangée (idempotence, `IntegrationEventFailure`) |
| Packages | `PackageReference` MediatR retiré du `.csproj` Application ; le `.csproj` Infrastructure ne référençait **pas** MediatR (rien à retirer) |
| Api | `MedicalRecordsController` sans constructeur ; chaque action reçoit son handler en `[FromServices]` en premier paramètre (D4), y compris `GetByPatientId` (avant les paramètres à valeur par défaut) ; routes, verbes, codes, `[Authorize]` inchangés |
| Documentation | `Healthy.MedicalRecords/README.md` : « CQRS (MediatR) » réécrit en « CQRS à décorateurs » |
| Tests | voir ci-dessous |

### Tests : adaptations et décomptes

Aucun test affaibli ; assertions inchangées. **3 tests propres à MediatR de `DependencyInjectionTests` supprimés et remplacés** (règle 5 de `CLAUDE.md`). Inventaire élargi : `\.Handle(` et `DomainEventNotification` cherchés dans tous les projets de tests : seuls les tests de handlers de commande et de requête appellent `.Handle(` (18 appels, 6 fichiers) ; aucun test d'Infrastructure ne l'appelle ni ne cite MediatR.

- `MedicalRecordsControllerTests` : 5 mocks de handlers (un par couple message / résultat : `GetMedicalRecordById`, `GetMedicalRecordsByPatientId`, `CreateMedicalRecord`, `UpdateMedicalRecord`, `DeleteMedicalRecord`), `new MedicalRecordsController()`, handler en premier argument ; les usages du mock du médiateur sont remplacés un à un, les 17 tests existants sont inchangés.
- Handlers de commande et de requête : `Handle` devient `HandleAsync`.
- `PatientCreatedIntegrationEventHandlerTests` (7 tests, inchangés dans leurs assertions) : `Mock<IMediator>` devient `Mock<ICommandHandler<CreateMedicalRecordCommand, Result<MedicalRecordResponse>>>`, `m.Send` devient `m.HandleAsync` ; `PermanentIntegrationEventException` par alias D14 (le fichier importe désormais `Cqrs`).
- `DependencyInjectionTests` (Application.Tests) : modèle Inventory / Billing (théories par réflexion : une par commande (3), chaîne Logging, Validation, Retry, handler ; une par requête (2) ; une par handler d'événement de domaine (2) ; non-vacuité ; D12 ; contrôle nominatif des 2 `IDomainEventHandler<>` `MedicalRecordCreated` / `MedicalRecordUpdated`). Dépendances simulées : `IMedicalRecordRepository`, `IUnitOfWork`, `IDomainEventDispatcher`, `IOutboxWriter`, `ICorrelationIdProvider`, `IApplicationRetryPipeline`, `ILogger<>` par `NullLogger<>`.
- `MedicalRecordDomainEventHandlersTests` (nouveau, 2 tests) : clé de routage, nom de type, **charge utile complète** comparée au catalogue (§ MedicalRecords : `recordId`, `patientId`, `recordType`, `title`, `recordDate`, plus `OccurredOn`) et **absence** de `content` (le catalogue précise que le contenu ne figure pas dans l'événement). Aucun champ facultatif : le cas des valeurs nulles ne s'applique pas.
- `FromServicesResolutionTests` (Api.Tests, nouveau, 1 test) : D15, aligné sur `Program.cs` de MedicalRecords (`AddSharedApiDefaults("Medical Records API")`, `AddApplicationServices`, `AddInfrastructureServices`, `AddApiHealthChecks`) ; `ProjectReference` vers `Healthy.Shared.Testing` ajoutée à `Healthy.MedicalRecords.Api.Tests.csproj` (aucun package). Il garde aussi la construction du handler d'intégration (`ValidateOnBuild` en Development).
- **Test de concurrence** (`CreateMedicalRecordConcurrencyTests`, IntegrationTests) : `services.GetRequiredService<IMediator>().Send(command)` devient `services.GetRequiredService<ICommandHandler<CreateMedicalRecordCommand, Result<MedicalRecordResponse>>>().HandleAsync(command, CancellationToken.None)` ; les 3 assertions (un seul enregistrement, une seule réussite, chaque perdant `Duplicate`) et les 8 créations concurrentes sont inchangées. Commentaire XML de `MedicalRecordsScenario.WithScopeAsync` réécrit (« envoyer une commande MediatR » devient « résoudre le gestionnaire d'une commande »).

Correspondance des 3 tests supprimés de `DependencyInjectionTests` :

| Test supprimé (MediatR) | Remplacé par | Justification |
| --- | --- | --- |
| `...ThenRegistersMediatR` | `...ThenRegistersCqrsHandlers` | Le médiateur n'existe plus ; vérifie la présence des descripteurs `ICommandHandler<,>` et `IQueryHandler<,>` ; la résolution effective est vérifiée par les théories |
| `...ThenRegistersPipelineBehaviors` | Théories `GivenCommand_..._ThenChainIsLoggingValidationRetryHandler` (3) et `GivenQuery_..._ThenChainIsLoggingValidationHandlerWithoutRetry` (2) | Plus fortes : résolution de chaque handler, présence et ordre de la chaîne, Retry exclu des requêtes |
| `...ThenRegistersHandlers` | `...ThenRegistersCqrsHandlers` et résolution de chaque handler par les théories | Mêmes descripteurs, plus résolution effective ; handlers d'événements de domaine résolus aussi |

Décompte Application.Tests : 47 - 3 + 11 (DI : `RegistersCqrsHandlers` 1, D12 1, non-vacuité 1, théories commandes 3, requêtes 2, handlers d'événements 2, contrôle nominatif 1) + 2 (handlers d'événements de domaine) = 57.

| Projet de tests MedicalRecords | Avant | Après |
| --- | ---: | ---: |
| Domain.Tests | 4 | 4 |
| Application.Tests | 47 | 57 (+10 : DI +8 nets, domaine +2) |
| Infrastructure.Tests | 21 | 21 |
| Api.Tests | 17 | 18 (+1 : D15) |
| ArchitectureTests | 7 (1 ignoré) | 7 (1 ignoré) |
| **Total unitaire** | **96** | **107** |
| IntegrationTests (WSL) | 27 | 27 (inchangé) |

Décomptes « avant » mesurés sur un worktree du HEAD `a2b4528` (par projet), pas seulement repris de la Task 1.

### Alias D14 introduits (à reconvertir en Task 13)

`IUnitOfWork` (3 handlers de commande), `IDomainEventDispatcher` (`CreateMedicalRecordCommandHandler`, `UpdateMedicalRecordCommandHandler`), `UniqueConstraintViolationException` (`CreateMedicalRecordCommandHandler`), `IOutboxWriter` (2 handlers d'événements de domaine, `MedicalRecordDomainEventHandlersTests`, `DependencyInjectionTests`), `IntegrationEventFailure` (`PatientCreatedIntegrationEventHandler`), `PermanentIntegrationEventException` (`PatientCreatedIntegrationEventHandlerTests`), plus `IUnitOfWork` et `IDomainEventDispatcher` dans `DependencyInjectionTests`. **Un nom complet de type générique** : `Healthy.Shared.Application.Common.IIntegrationEventHandler<PatientCreatedIntegrationEvent>` dans `PatientCreatedIntegrationEventHandler` (un alias ne peut pas désigner un générique ouvert). Les fichiers qui n'importent pas `Cqrs` gardent `using Healthy.Shared.Application.Common;` (Infrastructure : `DependencyInjection.cs`, `MedicalRecordUnitOfWork.cs`, `DependencyInjectionTests`).

### Validations

- `dotnet build Healthy.MedicalRecords/Healthy.MedicalRecords.slnx` : 0 avertissement, 0 erreur ; `dotnet test ... --filter "Category!=Integration"` : vert, 107 (106 réussis, 1 ignoré : 5.A.7) : Domain 4, Application 57, Infrastructure 21, Api 18, Architecture 7 (6 + 1 ignoré).
- `git grep -n "MediatR" -- "Healthy.MedicalRecords/*" ":(exclude)Healthy.MedicalRecords/tests/Healthy.MedicalRecords.ArchitectureTests"`, `git grep -n "IMediator\|ISender\|INotificationHandler\|IRequestHandler" -- "Healthy.MedicalRecords/*"` et `git grep -nE "I(Command|Query)Handler<[A-Za-z]+>[ )]" -- "Healthy.MedicalRecords/src/*"` : **vides** ; `git grep -n "DomainEventNotification\|\.Handle("` sur MedicalRecords : vide aussi.
- Les 9 solutions, `Category!=Integration` : 0 échec (Appointment 216 ; Billing 123 ; Gateway 14 ; Inventory 107 ; MedicalRecords 107 ; Notification 54 ; Patient 135 ; Shared 341 ; Staff 110 ; soit **1207 tests**, avec 1 test ignoré par solution sauf Gateway) ; `dotnet build healthy.slnx` : 0 avertissement, 0 erreur.
- **Mutation D15** : action `[HttpGet("probe")] Probe([FromServices] IFormatProvider handler)` ajoutée temporairement à `MedicalRecordsController` : le test devient rouge (`MedicalRecordsController.Probe(IFormatProvider handler): service System.IFormatProvider is not registered.`) ; contrôleur restauré, SHA-1 identique avant et après (`e6dcc21c886998cb05c0e31718ac4856fa947472`).
- **Règle 5.A.7 (preuve temporaire)** : `Skip` retiré de `Healthy.MedicalRecords.ArchitectureTests`, exécution : **vert** (7 réussis, 0 ignoré) ; fichier restauré par copie de sauvegarde, SHA-1 identique (`cdf9109cbd5e97f72edc020504b48037325f5850`), `git status` propre sur ce fichier.
- Intégration sous WSL (copie fraîche, `Healthy.MedicalRecords.slnx`, `Category=Integration`) : **27 réussis, 0 échec** sur 27 (`Test Run Successful`, y compris `CreateMedicalRecordConcurrencyTests` et les 3 tests `PatientCreatedIdempotencyTests`). Aucune autre solution rejouée : Patient (éditeur de `patient.created`) n'est pas modifié depuis son passage en Task 6 ; aucun autre service ne consomme les événements de MedicalRecords (catalogue).

### Écarts

- Aucun écart au plan. Nouveau piège consigné au tableau du mode opératoire (worktree à chemin court pour mesurer l'« avant » ; comptage des lignes `Failed` des logs WSL).

## Task 10 : Notification (4.9)

Statut : **fait** (mode opératoire de la Task 5 appliqué à la lettre ; livré par le commit `0d090c2`). Aucun fichier de `Healthy.Shared`, des autres services, du plan ni du catalogue modifié. Pas de case dédiée dans le plan pour la Task 10 : la trace est ici seulement. Le répertoire `Healthy.Notification/` n'a pas de README propre (le README racine cite MediatR pour les journaux et le retry : hors périmètre de la tâche, à traiter en Task 13).

### Livraison

| Couche | Changement |
| --- | --- |
| Application | 1 commande (`MarkNotificationAsRead`, **arité 1** : `ICommand`, handler déclaré `ICommandHandler<MarkNotificationAsReadCommand>`) et 2 requêtes (`GetNotificationById`, `GetNotifications`) : interfaces `Cqrs` ; 3 handlers : `HandleAsync`, `sealed`, paramètre renommé `command` / `query` ; aucun événement de domaine ni dispatcher ; `DependencyInjection.cs` : `AddValidatorsFromAssembly` + `AddCqrsHandlers`, **forme (b)** de D14 (voir ci-dessous) |
| Handlers d'intégration | Les 8 handlers (`Patient`, `Invoice`, `Appointment` x6) **n'utilisent pas `IMediator`** (vérifié par `git grep` : aucune occurrence) : rien à migrer, leurs fichiers ne sont pas modifiés (ils gardent `using Healthy.Shared.Application.Common;`) ; leurs 8 enregistrements `services.AddScoped<IIntegrationEventHandler<...>, ...>()` sont inchangés |
| Packages | `PackageReference` MediatR retiré du `.csproj` Application ; le `.csproj` Infrastructure ne référençait **pas** MediatR (rien à retirer) |
| Api | `NotificationsController` sans constructeur ; chaque action reçoit son handler en `[FromServices]` en premier paramètre (D4), y compris `GetList` (avant les paramètres à valeur par défaut) ; **`MarkAsRead` injecte `ICommandHandler<MarkNotificationAsReadCommand, Result>`** (arité 2, D9) ; routes, verbes, codes, `[Authorize]` inchangés |
| Documentation | Aucun README de service à réécrire |
| Tests | voir ci-dessous |

**`DependencyInjection.cs` (convention D14, cas Notification)** : forme **(b)** recommandée appliquée : le fichier n'importe pas `Cqrs`, garde `using Healthy.Shared.Application.Common;` (types génériques `IIntegrationEventHandler<...>`) et appelle `Healthy.Shared.Application.Cqrs.CqrsServiceCollectionExtensions.AddCqrsHandlers(services, Assembly.GetExecutingAssembly())` en nom qualifié, avec un commentaire en français. Rien à reconvertir en Task 13 pour ce fichier.

### Tests : adaptations et décomptes

Aucun test affaibli ; assertions inchangées. **Aucun test supprimé** : `Healthy.Notification.Application.Tests` n'avait pas de `DependencyInjectionTests` (aucun test MediatR à remplacer). Inventaire élargi : `\.Handle(` et `DomainEventNotification` cherchés dans tous les projets de tests : un seul appel `.Handle(` (`GetNotificationsQueryHandlerTests`) ; aucun test d'Infrastructure ni d'intégration ne cite MediatR ni n'appelle de handler.

- `NotificationsControllerTests` (2 tests) : chaque test déclare localement son mock ; `Mock<IMediator>` remplacé, test par test, par `Mock<IQueryHandler<GetNotificationByIdQuery, Result<NotificationResponse>>>` ; `new NotificationsController()`, handler en premier argument de `GetById` ; assertions inchangées.
- `GetNotificationsQueryHandlerTests` : `Handle` devient `HandleAsync`.
- `DependencyInjectionTests` (Application.Tests, **nouveau**, 10 tests), sur le modèle Billing / MedicalRecords : retour de la collection, enregistrement des 3 validateurs, présence des descripteurs `ICommandHandler<,>` et `IQueryHandler<,>`, D12 (second appel : `InvalidOperationException`), non-vacuité (commandes et requêtes seulement), assertion explicite `DomainEventHandlerTypes().ShouldBeEmpty()` (aucun événement de domaine), test propre à la commande à arité 1 (`ICommandHandler<MarkNotificationAsReadCommand, Result>` résolvable, `ICommandHandler<MarkNotificationAsReadCommand>` non résolvable, D9), théories par réflexion : 1 commande (chaîne Logging, Validation, Retry, handler) et 2 requêtes (Logging, Validation, handler). Dépendances simulées : `INotificationRepository`, `ICorrelationIdProvider`, `IApplicationRetryPipeline`, `ILogger<>` par `NullLogger<>`. Pas de théorie ni de test nominatif sur les événements de domaine.
- `FromServicesResolutionTests` (Api.Tests, `Controllers/`, nouveau, 1 test) : D15, aligné sur `Program.cs` de Notification (`AddSharedApiDefaults("Notification API")`, `AddApplicationServices`, `AddInfrastructureServices`, `AddApiHealthChecks`) ; `ProjectReference` vers `Healthy.Shared.Testing` ajoutée à `Healthy.Notification.Api.Tests.csproj`. Il garde aussi la construction des 8 handlers d'intégration (`ValidateOnBuild` en Development).
- Tests d'intégration (WSL) : aucun changement de code.

| Projet de tests Notification | Avant | Après |
| --- | ---: | ---: |
| Domain.Tests | 4 | 4 |
| Application.Tests | 34 | 44 (+10 : DI) |
| Infrastructure.Tests | 7 | 7 |
| Api.Tests | 2 | 3 (+1 : D15) |
| ArchitectureTests | 7 (1 ignoré) | 7 (1 ignoré) |
| **Total unitaire** | **54** | **65** |
| IntegrationTests (WSL) | 33 | 33 (inchangé) |

Décomptes « avant » : relevés par projet sur l'arbre de travail avant toute modification de Notification (Notification est indépendant des modifications de MedicalRecords).

### Écarts

- **`PackageReference` ajouté** à `Healthy.Notification.Application.Tests.csproj` : `Microsoft.Extensions.DependencyInjection` 10.0.6 (version déjà utilisée par Billing et MedicalRecords pour le même test) ; nécessaire pour `ServiceProvider` / `BuildServiceProvider(ServiceProviderOptions)` du nouveau `DependencyInjectionTests`. Aucun package de production ajouté.
- Pas d'autre écart. Nouveaux pièges consignés au tableau du mode opératoire (package du projet de tests, scripts Python depuis Git Bash).

### Alias D14 introduits

**Aucun** : aucun fichier migré n'a besoin d'un type de `Common` en plus de `Cqrs`. `DependencyInjection.cs` garde `using ...Common;` (forme b). Rien à reconvertir en Task 13 pour Notification.

### Validations

- `dotnet build Healthy.Notification/Healthy.Notification.slnx` : 0 avertissement, 0 erreur ; `dotnet test ... --filter "Category!=Integration"` : vert, 65 (64 réussis, 1 ignoré : 5.A.7) : Domain 4, Application 44, Infrastructure 7, Api 3, Architecture 7 (6 + 1 ignoré).
- `git grep -n "MediatR" -- "Healthy.Notification/*" ":(exclude)Healthy.Notification/tests/Healthy.Notification.ArchitectureTests"`, `git grep -n "IMediator\|ISender\|INotificationHandler\|IRequestHandler" -- "Healthy.Notification/*"` et `git grep -nE "I(Command|Query)Handler<[A-Za-z]+>[ )]" -- "Healthy.Notification/src/*"` : **vides** ; `git grep -n "DomainEventNotification\|\.Handle("` sur Notification : vide aussi.
- Les 9 solutions, `Category!=Integration` : 0 échec (Appointment 216 ; Billing 123 ; Gateway 14 ; Inventory 107 ; MedicalRecords 107 ; Notification 65 ; Patient 135 ; Shared 341 ; Staff 110 ; soit **1218 tests**, avec 1 test ignoré par solution sauf Gateway) ; `dotnet build healthy.slnx` : 0 avertissement, 0 erreur.
- **Mutation D15 (1)** : action `[HttpGet("probe")] Probe([FromServices] IFormatProvider handler)` ajoutée temporairement à `NotificationsController` : le test devient rouge (`NotificationsController.Probe(IFormatProvider handler): service System.IFormatProvider is not registered.`) ; contrôleur restauré, SHA-1 identique avant et après (`ce5de96789e48a656bd09470a1117fcac79b7c4d`).
- **Mutation D15 (2), arité 1** : `ICommandHandler<MarkNotificationAsReadCommand, Result>` remplacé temporairement par `ICommandHandler<MarkNotificationAsReadCommand>` dans `MarkAsRead` : le test devient rouge (`NotificationsController.MarkAsRead(ICommandHandler`1 handler): service ...ICommandHandler`1[...MarkNotificationAsReadCommand] is not registered.`) ; contrôleur restauré, SHA-1 identique (`ce5de96789e48a656bd09470a1117fcac79b7c4d`).
- **Règle 5.A.7 (preuve temporaire)** : `Skip` retiré de `Healthy.Notification.ArchitectureTests`, exécution : **vert** (7 réussis, 0 ignoré) ; fichier restauré par copie de sauvegarde, SHA-1 identique (`3cc5b90acbb61b29be60a7c7d9e173eba68c341c`), `git status` propre sur ce fichier.
- Intégration sous WSL (copie fraîche, `Healthy.Notification.slnx`, `Category=Integration`, `--logger "console;verbosity=normal"`) : **33 réussis, 0 échec** sur 33 (`Test Run Successful`). Les 52 lignes `Failed` des logs sont des `Failed executing DbCommand` (violations d'unicité attendues) et des `Failed to determine the https port`, pas des tests. Aucune autre solution rejouée : Patient, Billing et Appointment (éditeurs des événements consommés) ne sont pas modifiés depuis leur dernier passage ; Notification ne publie aucun événement.

## Task 11 : Appointment (4.8)

Statut : **fait** (mode opératoire de la Task 5 appliqué à la lettre ; livré par le commit `71b7137`). Aucun fichier de `Healthy.Shared`, des autres services, du plan ni du catalogue modifié. Pas de case dédiée dans le plan pour la Task 11 : la trace est ici seulement. Le `README.md` d'Appointment ne cite ni MediatR ni le médiateur : rien à réécrire.

### Livraison

| Couche | Changement |
| --- | --- |
| Application | 7 commandes (`CreateAppointment`, `RescheduleAppointment` en `ICommand<Result<AppointmentResponse>>` ; **5 à arité 1** : `ConfirmAppointment`, `CancelAppointment`, `UpdateAppointmentNotes`, `CompleteAppointment`, `MarkAppointmentAsNoShow`, handlers toujours déclarés `ICommandHandler<X>`) et 4 requêtes (`GetAppointmentById`, `GetAppointmentsByDateRange`, `GetAppointmentsByPatientId`, `GetAppointmentsByStaffId`) : interfaces `Cqrs` ; 11 handlers : `HandleAsync`, `sealed`, paramètre renommé `command` / `query` ; les 6 handlers d'événements de domaine (`AppointmentCreated`, `Confirmed`, `Rescheduled`, `Cancelled`, `Completed`, `NoShow`) : `IDomainEventHandler<T>`, `HandleAsync(T domainEvent, ...)`, toujours dans `DomainEvents.Handlers` et par `IOutboxWriter` (alias) ; `DependencyInjection.cs` : `AddValidatorsFromAssembly` + `AddCqrsHandlers(Assembly.GetExecutingAssembly())` |
| Handlers d'intégration | **Aucun** dans Appointment (`git grep IIntegrationEventHandler` vide) : rien à migrer, aucun usage d'`IMediator` hors contrôleur |
| Packages | `PackageReference` MediatR retiré des `.csproj` Application **et** Infrastructure (ce dernier ne l'utilisait pas) |
| Api | `AppointmentsController` sans constructeur ; chaque action reçoit son handler en `[FromServices]` en premier paramètre (D4), y compris `GetByDateRange` (avant les paramètres à valeur par défaut) ; **les 5 actions à arité 1 (`Confirm`, `Cancel`, `UpdateNotes`, `Complete`, `MarkAsNoShow`) injectent `ICommandHandler<X, Result>`**, jamais `ICommandHandler<X>` (D9) ; routes, verbes, codes, `[Authorize]` inchangés |
| Documentation | Aucun changement (README sans mention de MediatR) |
| Tests | voir ci-dessous |

### Tests : adaptations et décomptes

Aucun test affaibli ; assertions inchangées. **4 tests propres à MediatR de `DependencyInjectionTests` supprimés et remplacés** (règle 5 de `CLAUDE.md`). Inventaire élargi : `\.Handle(` et `DomainEventNotification` cherchés dans **tous** les projets de tests : les 11 fichiers de tests de handlers de commande et de requête (`_handler.Handle(` devient `_handler.HandleAsync(`) et un test d'Infrastructure (`ProducerExchangeConfigurationTests` appelait `AppointmentCancelledEventHandler.Handle(new DomainEventNotification<...>(...))` : devient `HandleAsync(domainEvent, ...)`, assertions inchangées, comme pour Patient) ; aucun test d'intégration n'appelle un handler ni ne cite MediatR.

- `AppointmentsControllerTests` : le champ `Mock<IMediator>` est remplacé par 11 champs `Mock<I...Handler<,>>` (un par couple message / résultat), `new AppointmentsController()`, handler passé en premier argument de chaque action ; les 24 tests existants sont inchangés (`m.Send` devient `m.HandleAsync`).
- Handlers de commande et de requête : `Handle` devient `HandleAsync`.
- `DependencyInjectionTests` (Application.Tests) : 4 tests conservés (retour de la collection, validateurs x2, résolution des validateurs) ; ajouts : descripteurs `ICommandHandler<,>` / `IQueryHandler<,>`, D12 (second appel : `InvalidOperationException`), non-vacuité (commandes, requêtes, handlers d'événements, commandes à arité 1), théories par réflexion (7 commandes : chaîne Logging, Validation, Retry, handler ; 4 requêtes : Logging, Validation, handler ; 6 handlers d'événements de domaine résolus), test nominatif des **6** `IDomainEventHandler<>`, liste exacte des **5 commandes à arité 1** et, par commande à arité 1 (théorie de 5 cas), `ICommandHandler<X, Result>` résolvable et `ICommandHandler<X>` non résolvable (D9). Dépendances simulées : `IAppointmentRepository`, `IUnitOfWork`, `IDomainEventDispatcher`, `IOutboxWriter`, `ICorrelationIdProvider`, `IApplicationRetryPipeline`, `ILogger<>` par `NullLogger<>`.
- `AppointmentDomainEventHandlersTests` (nouveau, `DomainEvents/Handlers/`, 7 tests : 6 événements, `Cancelled` avec motif renseigné et vide) : clé de routage, nom de type, **charge utile complète** comparée au catalogue (§ Appointment : `appointmentId`, `patientId`, `staffId`, `startTime`, `endTime`, anciens et nouveaux créneaux, `reason`, plus `eventId` et `occurredOn`), noms JSON, absence de champ hors catalogue, désérialisation. Aucun champ facultatif nul dans ces 6 événements (`Reason` est une chaîne obligatoire, testée vide).
- `FromServicesResolutionTests` (Api.Tests, `Controllers/`, nouveau, 1 test) : D15, aligné sur `Program.cs` d'Appointment (`AddSharedApiDefaults("Appointment API")`, `AddApplicationServices`, `AddInfrastructureServices`, `AddApiHealthChecks`) ; `ProjectReference` vers `Healthy.Shared.Testing` ajoutée à `Healthy.Appointment.Api.Tests.csproj` (aucun package). Il garde aussi la construction des handlers CQRS décorés et des 6 gestionnaires d'événements de domaine (`ValidateOnBuild`).
- `Infrastructure.Tests/DependencyInjectionTests` : le commentaire `// Adds MediatR` devient `// Enregistre les gestionnaires CQRS` ; `AddApplicationServices` n'y est appelé qu'une fois par test (D12 non concernée).

Correspondance des 4 tests supprimés de `DependencyInjectionTests` :

| Test supprimé (MediatR) | Remplacé par | Justification |
| --- | --- | --- |
| `...ThenRegistersMediatR` | `...ThenRegistersCqrsHandlers` | Le médiateur n'existe plus ; vérifie la présence des descripteurs `ICommandHandler<,>` et `IQueryHandler<,>` ; la résolution effective est vérifiée par les théories |
| `...ThenRegistersPipelineBehaviors` | Théories `GivenCommand_..._ThenChainIsLoggingValidationRetryHandler` (7) et `GivenQuery_..._ThenChainIsLoggingValidationHandlerWithoutRetry` (4) | Plus fortes : résolution de chaque handler, présence et ordre de la chaîne, Retry exclu des requêtes |
| `...ThenRegistersHandlers` | `...ThenRegistersCqrsHandlers` et résolution de chaque handler par les théories | Mêmes descripteurs, plus résolution effective ; handlers d'événements de domaine résolus aussi |
| `...ThenPipelineBehaviorsAreInCorrectOrder` | Les mêmes théories de chaîne par commande et par requête | Le test supprimé vérifiait seulement la présence de `LoggingBehavior` et `ValidationBehavior` (assertion `>= 2`, sans ordre réel ni Retry) ; les théories résolvent chaque handler et comparent la chaîne complète dans l'ordre (Logging, Validation, Retry, handler) : plus fortes |

| Projet de tests Appointment | Avant | Après |
| --- | ---: | ---: |
| Domain.Tests | 68 | 68 |
| Application.Tests | 84 | 114 (+30 : DI +23 nets, domaine +7) |
| Infrastructure.Tests | 33 | 33 |
| Api.Tests | 24 | 25 (+1 : D15) |
| ArchitectureTests | 7 (1 ignoré) | 7 (1 ignoré) |
| **Total unitaire** | **216** | **247** |
| IntegrationTests (WSL) | 34 | 34 (inchangé) |

Décomptes « avant » : relevés par projet sur l'arbre de travail avant toute modification d'Appointment (l'estimation de 207 tests du plan est antérieure aux ajouts des itérations précédentes : le total de référence est 216).

### Écarts

- Pas d'écart au plan ni de package ajouté. Le test D15 est le seul ajout au `.csproj` de tests Api (`ProjectReference`).
- Un script de modification du `.csproj` de tests a d'abord produit une tabulation à la place de `\t` dans `..\Healthy.Shared\tests\...` (piège déjà consigné) ; détecté par l'avertissement MSB9008, corrigé et relu dans le diff.
- Piège ajouté : pour que la mutation D15 sur une action à arité 1 devienne rouge **sur le test D15**, les tests de contrôleur typés doivent compiler ; la mutation modifie donc aussi, temporairement, le type du mock de `Confirm` dans `AppointmentsControllerTests` (sinon l'échec est une erreur de compilation, pas le test D15).

### Alias D14 introduits (à reconvertir en Task 13)

`IUnitOfWork` et `IDomainEventDispatcher` (handlers de commande `Cancel`, `Complete`, `Confirm`, `Create`, `MarkAsNoShow`, `Reschedule` ; `IUnitOfWork` seul pour `UpdateAppointmentNotes`), `IOutboxWriter` (les 6 handlers d'événements de domaine, `DependencyInjectionTests`, `AppointmentDomainEventHandlersTests`), plus `IUnitOfWork` et `IDomainEventDispatcher` dans `DependencyInjectionTests`. Aucun type générique de `Common` en nom complet (pas de handler d'intégration). Les fichiers qui n'importent pas `Cqrs` gardent `using Healthy.Shared.Application.Common;` (Infrastructure, tests de handlers, `ProducerExchangeConfigurationTests`).

### Validations

- `dotnet build Healthy.Appointment/Healthy.Appointment.slnx` : 0 avertissement, 0 erreur ; `dotnet test ... --filter "Category!=Integration"` : vert, 247 (246 réussis, 1 ignoré : 5.A.7) : Domain 68, Application 114, Infrastructure 33, Api 25, Architecture 7 (6 + 1 ignoré).
- `git grep -n "MediatR" -- "Healthy.Appointment/*" ":(exclude)Healthy.Appointment/tests/Healthy.Appointment.ArchitectureTests"`, `git grep -n "IMediator\|ISender\|INotificationHandler\|IRequestHandler" -- "Healthy.Appointment/*"` et `git grep -nE "I(Command|Query)Handler<[A-Za-z]+>[ )]" -- "Healthy.Appointment/src/*"` : **vides** ; `git grep -n "DomainEventNotification\|\.Handle("` sur Appointment : vide aussi.
- Les 9 solutions, `Category!=Integration` : 0 échec (Appointment 247 ; Billing 123 ; Gateway 14 ; Inventory 107 ; MedicalRecords 107 ; Notification 65 ; Patient 135 ; Shared 341 ; Staff 110 ; soit **1249 tests**, avec 1 test ignoré par solution sauf Gateway) ; `dotnet build healthy.slnx` : 0 avertissement, 0 erreur.
- **Mutation D15 (1)** : action `[HttpGet("probe")] Probe([FromServices] IFormatProvider handler)` ajoutée temporairement à `AppointmentsController` : le test devient rouge (`AppointmentsController.Probe(IFormatProvider handler): service System.IFormatProvider is not registered.`) ; contrôleur restauré, SHA-1 identique avant et après (`55bce7d8c32ff328a0d3f090cf9ca642461b85b2`).
- **Mutation D15 (2), arité 1** : `ICommandHandler<ConfirmAppointmentCommand, Result>` remplacé temporairement par `ICommandHandler<ConfirmAppointmentCommand>` dans `Confirm` (et le type du mock de `Confirm` dans les tests de contrôleur, voir écarts) : les tests de contrôleur restent verts, le test D15 devient rouge (`AppointmentsController.Confirm(ICommandHandler`1 handler): service ...ICommandHandler`1[...ConfirmAppointmentCommand] is not registered.`) ; contrôleur et tests restaurés, SHA-1 identiques (contrôleur `55bce7d8c32ff328a0d3f090cf9ca642461b85b2`, tests `8486b15046df7ed00b0009a444b8d54d9d49fc21`).
- **Règle 5.A.7 (preuve temporaire)** : `Skip` retiré de `Healthy.Appointment.ArchitectureTests`, exécution : **vert** (7 réussis, 0 ignoré) ; fichier restauré par copie de sauvegarde, SHA-1 identique (`a3f60a01dce0ad50ce3fe61c16e549bcf474599f`), `git status` propre sur ce fichier.
- Intégration sous WSL (copie fraîche, `--filter "Category=Integration"`, `--logger "console;verbosity=normal"`) : Appointment **34 réussis, 0 échec** sur 34 (`Test Run Successful`) ; Billing (consomme `appointment.completed` et `appointment.cancelled`) **44 réussis, 0 échec** sur 44 ; Notification (consomme les 6 événements d'Appointment) **33 réussis, 0 échec** sur 33. Les lignes `Failed` des logs (25, 48 et 52) sont des `Failed executing DbCommand` (violations d'unicité attendues) et non des tests ; décomptes lus dans le résumé de fin. Note de procédure : `wsl bash -lc` est nécessaire (sans shell de connexion, le SDK 10.0.115 de `/usr/lib/dotnet` est trouvé à la place du 10.0.403 exigé par `global.json`).

## Corrections post-revue 1 (groupe 3)

Revue : [iteration-05-g3-revue-1.md](../revues/iteration-05-g3-revue-1.md) (REV-05-017 à REV-05-021, tous retenus ; la revue n'est modifiée que par les lignes « Decision » et « Correction » sous chaque point). Arbitrages de l'orchestrateur consignés ici (D15) et dans le plan.

| Point | Correction |
| --- | --- |
| REV-05-017 (D15) | Helper `Healthy.Shared/tests/Healthy.Shared.Testing/Api/FromServicesResolution.cs` (`Verify(IServiceProvider, assemblies, filtre facultatif)` : contrôleurs concrets dérivés de `ControllerBase`, actions publiques hors `[NonAction]`, chaque paramètre `[FromServices]` résolu dans une portée du conteneur ; échec explicite pour un service non enregistré ou dont la résolution lève ; échec de non-vacuité si aucun paramètre n'est trouvé) ; 5 tests du helper dans `Healthy.Shared.Web.Tests/Testing/` (succès avec `[NonAction]` ignoré, service non enregistré, forme à arité 1 non enregistrée, aucun paramètre, assembly sans contrôleur) ; `ProjectReference` vers `Healthy.Shared.Testing` ajoutée à `Healthy.Shared.Web.Tests.csproj` et `Healthy.Billing.Api.Tests.csproj` (aucun package). Test de Billing `Healthy.Billing.Api.Tests/Controllers/FromServicesResolutionTests.cs` : conteneur construit comme dans `Program` (`AddSharedApiDefaults`, `AddApplicationServices`, `AddInfrastructureServices`, `AddApiHealthChecks`, environnement Development, configuration en mémoire), hôte non démarré, sans Docker. **Mutation** : action `Probe([FromServices] IFormatProvider handler)` ajoutée temporairement à `InvoicesController` : le test devient rouge (`InvoicesController.Probe(IFormatProvider handler): service System.IFormatProvider is not registered.`, seul échec, 17 réussis sur 18) ; contrôleur restauré (SHA-1 identique avant et après). Un essai avec `ICommandHandler<DeleteInvoiceCommand>` (arité 1) ne compile pas, `DeleteInvoiceCommand` étant `ICommand<Result>` : la forme à arité 1 est prouvée par le test du helper. Mode opératoire : étape 8 (forme `ICommandHandler<Cmd, Result>`, exemples, actions d'Appointment et de Notification), étape 9 (test D15), check-list (`git grep` des injections à arité 1 et test D15). Plan : D15 ajoutée, ligne de risque « Handler à arité 1 injecté » corrigée (erreur à la première requête, pas au démarrage ; mitigation : test D15 et recherche) |
| REV-05-018 | Mode opératoire, étape 9 : service sans `DependencyInjectionTests` (Notification : en créer un), service sans événement de domaine (Notification : assertion `ShouldBeEmpty`, ni non-vacuité ni théorie sur ce type), recensement de **tous** les tests MediatR (Appointment : 4, dont `...PipelineBehaviorsAreInCorrectOrder` remplacé par les théories de chaîne, plus fortes) et commentaire `// Adds MediatR` de `Appointment.Infrastructure.Tests`. Vérification des autres services par `git grep` : Patient, Staff, Inventory et MedicalRecords ont 3 tests MediatR dans leur `DependencyInjectionTests` Application (conforme au modèle) et leurs événements de domaine (2 par service) ; leurs tests Infrastructure appellent `AddApplicationServices` une seule fois et ne citent pas MediatR. Particularités ajoutées : tests de contrôleur de Notification avec `Mock<IMediator>` locaux à chaque test (pas de champ), handler d'intégration de MedicalRecords et test de concurrence (étapes 5 et 9 déjà couvertes) |
| REV-05-019 | Plan : D14 (tableau), Task 5 Step 1 et Task 13 (liste Modify) amendés : la convention ne vaut que pour les fichiers qui importent `Healthy.Shared.Application.Cqrs`. Mode opératoire : cas de `Notification.Application/DependencyInjection.cs` (8 noms complets, ou appel qualifié de `AddCqrsHandlers` sans import de `Cqrs`, forme recommandée, à confirmer en revue de la Task 10) |
| REV-05-020 | Section Task 5, « Tests : adaptations et décomptes » : « Aucun test supprimé » remplacé par « Aucun test affaibli ; 3 tests supprimés et remplacés » ; tableau de correspondance test supprimé, test de remplacement, justification |
| REV-05-021 | `InvoiceDomainEventHandlersTests` : charge utile capturée, désérialisée par `IntegrationEventJson.Options` et comparée champ par champ au catalogue (9 champs et `OccurredOn`), noms JSON du catalogue contrôlés, cas des champs facultatifs nuls ; 2 tests deviennent 3. **Mutation** : `Currency = domainEvent.Description ?? ""` dans `InvoiceCreatedEventHandler` : le test de création devient rouge (seul échec) ; handler restauré (SHA-1 identique) |

Décomptes : Billing 121 -> 123 (Application.Tests 74 -> 75, Api.Tests 17 -> 18) ; `Healthy.Shared.Web.Tests` 14 -> 19 (+5), Shared 334 -> 339. Code de production de Billing inchangé par ces corrections : tests d'intégration WSL non rejoués.

Validation complète constatée par l'orchestrateur (l'exécution de l'implémenteur a été interrompue par une limite d'usage avant la fin) : les 9 solutions, `--filter "Category!=Integration"`, 0 échec ; Shared 339 (1 ignoré), Billing 123 (1 ignoré), Appointment 216, Gateway 14, Inventory 95, MedicalRecords 96, Notification 54, Patient 122, Staff 98 (1 ignoré chacun sauf Gateway), soit **1157 tests** ; `dotnet build healthy.slnx` : 0 avertissement, 0 erreur.

## Corrections post-revue 2 (groupe 3)

Revue : [iteration-05-g3-revue-2.md](../revues/iteration-05-g3-revue-2.md) (contre-revue : REV-05-017 à REV-05-021 confirmés corrigés ; mutations rejouées par le relecteur, dont une commande `ICommand` à arité 1 injectée sous `ICommandHandler<X>` : test D15 rouge). Trois points mineurs restants ; limite de deux tours atteinte : l'utilisateur a décidé le 24/11/2026 de les **corriger sans troisième tour** ; corrections faites par l'orchestrateur (l'implémenteur étant arrêté par une limite d'usage) :

| Point | Correction |
| --- | --- |
| REV-05-022 | Test rouge d'abord (paramètres `[FromServices]` optionnels signalés à tort), puis le helper ignore les paramètres optionnels (valeur par défaut, type valeur nullable, type de référence annoté nullable) ; test de l'action héritée d'un contrôleur abstrait ajouté ; `Healthy.Shared.Web.Tests` 19 -> 21 |
| REV-05-023 | `<summary>` du test D15 de Billing, ligne de risque du plan et mode opératoire (étape 9, piège D15) : ce que garde le test (`[FromServices]` et, par `ValidateOnBuild` en Development, les injections par constructeur), motif de la forme « à défaut » (`ApiFactoryBase` exige Docker), alignement obligatoire sur `Program.cs` |
| REV-05-024 | Mode opératoire, étape 9 : particularité des tests de contrôleur de Notification (`Mock<IMediator>` locaux) |

Validation après ces corrections : les 9 solutions, `--filter "Category!=Integration"`, 0 échec : Shared 341 (1 ignoré), Billing 123, autres inchangées, soit **1159 tests** ; `dotnet build healthy.slnx` : 0 avertissement, 0 erreur. Aucun code de production modifié : intégration WSL non rejouée (Billing 44/44 constaté à la livraison).

## Task 13 : nettoyage de Shared et règle 5.A.7 (4.10)

Statut : **fait** (25/11/2026, livré par le commit `bca0e4e`, Tasks 12-13). Décision D17 appliquée : l'espace de noms `Healthy.Shared.Application.Cqrs` est gardé ; le retrait de D14 se limite aux alias et noms complets de types de `Common`.

### Livré dans Healthy.Shared

- **Supprimés (src)** : `Healthy.Shared.Application/Behaviors/{ApplicationRetryBehavior,LoggingBehavior,ValidationBehavior}.cs` ; `Common/{ICommand,ICommandHandler,IQuery,IQueryHandler,DomainEventNotification}.cs`.
- **Supprimés (tests)** : `Application.Tests/Common/{ApplicationRetryBehaviorTests,LoggingBehaviorTests,ValidationBehaviorTests}.cs` ; `Application.Tests/Characterization/MediatRPipelineCharacterizationTests.cs`.
- **`DomainEventDispatcher`** : plus de `using MediatR`, plus de résolution de `IPublisher`, plus de publication de `DomainEventNotification<T>` ; il n'appelle que les `IDomainEventHandler<T>` ; résumé XML réécrit.
- **`.csproj`** : `PackageReference` MediatR retiré de `Healthy.Shared.Application` et de `Healthy.Shared.Infrastructure` (aucun package ajouté : la compilation n'a pas eu besoin de remplaçant).
- **Commentaires XML** : `LogPropertyNames.cs` (RequestName, RequestId : plus de mention de MediatR) et `ApplicationRetryServiceCollectionExtensions.cs` (réécrit en français, renvoie à `AddCqrsHandlers`).
- **`CharacterizationTypes.cs`** : retrait des interfaces et méthodes `Handle` de `Common` ; les alias `SharedCqrs` n'étaient plus nécessaires et sont remplacés par `using Healthy.Shared.Application.Cqrs;` ; `PipelineCharacterizationTests.cs` et `DecoratorPipelineCharacterizationTests.cs` inchangés.
- **`CqrsConventions.Default`** (`Healthy.Shared.Testing/Architecture`) : ne contient plus que les interfaces `Cqrs` (`ICommand`, `ICommand<>` ; `IQuery<>` ; `ICommandHandler<>`, `ICommandHandler<,>` ; `IQueryHandler<,>` ; `IDomainEventHandler<>`), plus de `INotificationHandler<>` ni de `using MediatR`.
- **Tests d'architecture** : `FaultyTypes.cs` réécrit sur les interfaces `Cqrs` (commandes et requêtes à résultat `Result<int>` au lieu de `int`, la contrainte D13 `where TResult : Result` l'impose ; méthodes `HandleAsync`) ; `MisplacedDomainEventHandler` est désormais un `IDomainEventHandler<MisplacedEvent>` (preuve du contrôle de placement de 5.A.4) ; `MisplacedCqrsDomainEventHandler` est conservé (le test qui le cible existe toujours : aucun cas supprimé). Nouveau `Faulty/FakeMediatR.cs` (`namespace MediatR { public interface IMediator; }`) : `DomainDependsOnMediatR` et `SharedDomainDependsOnMediatR` en dépendent (`global::MediatR.IMediator`) ; le projet de tests ne référence pas le package. `ArchitectureRulesTests.cs` : les deux tests « conventions amputées » (`Given_ConventionsMissingResultCommandInterface...`, `Given_ConventionsMissingTwoArgumentHandlerInterface...`) visent maintenant `Cqrs.ICommand` et `Cqrs.ICommandHandler<>` (arité 1) au lieu des interfaces de `Common`, avec les mêmes assertions. `SharedArchitectureTests.cs` : l'assembly Application est repérée par `typeof(Cqrs.ICommand)`.
- **5.A.7 active** : `Skip` retiré dans `SharedArchitectureTests` et dans `ArchitectureTests.cs` des 7 services (commentaire remplacé : « activée à la fin de l'itération 05 »). Plus aucun test ignoré dans les solutions métier (restent 3 `Skip` manuels de `Healthy.E2E`, hors périmètre).

### Tests supprimés et couverture de remplacement (règle 5 de `CLAUDE.md`)

Le code testé disparaît (les `*Behavior` et la variante MediatR du pipeline) ; le comportement reste couvert par la classe de base `PipelineCharacterizationTests` (23 tests), rejouée sur les décorateurs par la sous-classe `DecoratorPipelineCharacterizationTests` (+2 tests de catégorie de log, D11), et par `CqrsServiceCollectionExtensionsTests` (ordre de la chaîne).

| Test supprimé | Couverture désormais | Justification |
| --- | --- | --- |
| `ApplicationRetryBehaviorTests` : `GivenQueryRequest_..._ThenCallsNextWithoutPipeline` | `Given_QueryWithTransientFailure_When_Sent_Then_IsNotRetriedAndExceptionPropagates` | Une requête n'est pas rejouée : même assertion, sur le décorateur |
| `GivenCommandRequest_..._ThenExecutesNextViaPipeline`, `GivenCommandWithGenericResponse_...` | `Given_ValidCommand_...`, `Given_ValidValueCommand_...`, `Given_CommandWithTwoTransientFailures_...`, `Given_ValueCommandWithTwoTransientFailures_...` | La commande, avec ou sans valeur, passe par le pipeline de retry ; les tests de caractérisation le vérifient avec la vraie politique (plus fort que le mock de `IApplicationRetryPipeline`) |
| `GivenCommand_WhenPipelineThrows_ThenExceptionPropagates` | `Given_CommandAlwaysTransientlyFailing_...GivesUpAfterFourCalls...`, `Given_CommandWithNonTransientFailure_...` | Propagation de l'exception après épuisement ou échec non transitoire |
| `LoggingBehaviorTests` : `GivenRequest_..._ThenLogsStartAndEnd` | `Given_SuccessfulCommand_..._LogsStartThenEndWithStructuredProperties`, `Given_SuccessfulQuery_...` | Gabarits, niveaux et propriétés figés |
| `GivenException_WhenHandling_ThenLogsError` | `Given_HandlerThrowing_When_Sent_Then_LogsStartThenErrorWithExceptionAndNoEnd` | Même assertion |
| `ValidationBehaviorTests` : `GivenNoValidators_...`, `GivenValidRequest_...` | `Given_CommandWithoutValidator_...`, `Given_ValidCommand_...` | Sans validateur ou valide : le handler est appelé une fois |
| `GivenInvalidRequest_...`, `GivenInvalidRequestWithGenericResult_...` | `Given_InvalidCommand_...`, `Given_InvalidValueCommand_...`, `Given_InvalidQuery_...` | Message joint, `Result` / `Result<T>` typé, handler non appelé |
| `MediatRPipelineCharacterizationTests` (23 tests hérités + `Given_MediatRPipeline_When_Sent_Then_LogCategoryIsLoggingBehavior`) | `DecoratorPipelineCharacterizationTests` (mêmes 23 tests hérités + 2 tests de catégorie) | La variante MediatR n'existe plus ; la caractérisation figée en Task 2 reste rejouée à l'identique sur les décorateurs. L'écart de catégorie de log est D11 |
| `DomainEventDispatcherTests` : `GivenOnlyOldMediatRHandlers_...ThenNotificationHandlerIsCalledOnce`, `GivenNewAndOldHandlers_...ThenEachIsCalledExactlyOnce` | aucun (le chemin hérité disparaît) | Coexistence D6 retirée ; la double publication n'est plus possible |

Les autres tests du dispatcher (`ThenPublishesNotification`, `ThenPublishesAllEvents`, `DoesNotPublish`, `ThenThrowsException`, `...WithoutMediatR`, etc.) ont été **réécrits** sur un `IDomainEventHandler<TestDomainEvent>` enregistreur au lieu d'un mock de `IPublisher` (mêmes scénarios : événement unique, lot, liste vide, exception, collection nulle, élément nul, ordre, conteneur à portée avec `ValidateOnBuild`, aucun gestionnaire, gestionnaire en échec) ; renommés pour ne plus parler de publication ni de MediatR. Bilan : 13 -> 11 tests.

### Retrait de D14 par service (D17)

Script Python en binaire (fins de ligne et BOM conservés) sur 58 fichiers, plus `Notification.Application/DependencyInjection.cs` à la main (59 au total) : chaque alias `using X = Healthy.Shared.Application.Common.X;` supprimé et remplacé par `using Healthy.Shared.Application.Common;` (placé par ordre alphabétique) ; `Healthy.Shared.Application.Common.IIntegrationEventHandler<...>` réécrit `IIntegrationEventHandler<...>` ; les `using Healthy.Shared.Application.Cqrs;` restent. Aucune ambiguïté (CS0104) : les anciennes interfaces de `Common` n'existent plus.

| Service | Fichiers D14 (src / tests) | Détail |
| --- | ---: | --- |
| Appointment | 13 / 2 | `IUnitOfWork`, `IDomainEventDispatcher`, `IOutboxWriter` |
| Billing | 7 / 4 | + `IntegrationEventFailure`, `UniqueConstraintViolationException`, `PermanentIntegrationEventException` ; `IIntegrationEventHandler<...>` des 2 handlers d'intégration |
| Inventory | 6 / 2 | `IUnitOfWork`, `IDomainEventDispatcher`, `IOutboxWriter` |
| MedicalRecords | 6 / 3 | + `IntegrationEventFailure`, `UniqueConstraintViolationException`, `PermanentIntegrationEventException`, `IIntegrationEventHandler<PatientCreatedIntegrationEvent>` |
| Notification | 1 / 0 | `DependencyInjection.cs` : `services.AddCqrsHandlers(Assembly.GetExecutingAssembly());` avec `using Healthy.Shared.Application.Cqrs;` et `using ...Common;` (le nom qualifié et son commentaire D14 « forme b » disparaissent) |
| Patient | 6 / 2 | `IUnitOfWork`, `IDomainEventDispatcher`, `IOutboxWriter` |
| Staff | 5 / 2 | idem |

Contrôle : `git grep -nE "^using \w+ = Healthy\.Shared\.Application"` et `git grep -n SharedCqrs` : vides.

### Décomptes avant / après (unitaires, `Category!=Integration`)

« Avant Task 13 » : état du dépôt au départ de la tâche (HEAD `71b7137`, 7 services migrés), mesuré le 25/11/2026 ; la référence de la Task 1 (base `f17a688`) date d'avant les ajouts des Tasks 2 à 11 (caractérisation, théories de chaîne, tests de handlers d'événements, test D15, etc.).

| Solution | Référence Task 1 | Avant Task 13 | Après Task 13 | Ignorés après |
| --- | ---: | ---: | ---: | ---: |
| Shared | 265 (1 ignoré) | 341 (1 ignoré) | **305** | 0 |
| Appointment | 216 (1) | 247 (1) | 247 | 0 |
| Billing | 111 (1) | 123 (1) | 123 | 0 |
| Inventory | 95 (1) | 107 (1) | 107 | 0 |
| MedicalRecords | 96 (1) | 107 (1) | 107 | 0 |
| Notification | 54 (1) | 65 (1) | 65 | 0 |
| Patient | 122 (1) | 135 (1) | 135 | 0 |
| Staff | 98 (1) | 110 (1) | 110 | 0 |
| Gateway | 14 | 14 | 14 | 0 |
| **Total** | **1071 (8 ignorés)** | **1249 (8 ignorés)** | **1213 (0 ignoré)** | **0** |

Détail Shared (-36) : Application 87 -> 53 (-34 : 10 tests de `*BehaviorTests` + 24 de la variante MediatR), Infrastructure 137 -> 135 (-2, dispatcher), Architecture 45 (44 réussis + 1 ignoré -> 45 réussis, 5.A.7 active), Domain 51 et Web 21 inchangés. Services : mêmes totaux, mais le test 5.A.7 passe de « ignoré » à « réussi » dans chacun (6 + 1 ignoré -> 7 réussis par projet d'architecture) : **les 8 tests ignorés de la référence sont maintenant actifs et verts**. Écart au total de la référence (1071 -> 1213, +142) : les ajouts des Tasks 2 à 11, aucune suppression hors tableau ci-dessus.

### Validations (25/11/2026)

- `git grep -n "MediatR" -- "*.cs" "*.csproj" ":(exclude)Healthy.Shared/tests/Healthy.Shared.Testing/Architecture" ":(exclude)Healthy.Shared/tests/Healthy.Shared.ArchitectureTests"` : **vide hors les 7 `ArchitectureTests.cs` des services** (voir Écarts : ils nomment `MediatR` comme espace de noms interdit, 5.A.1 et 5.A.7). `git grep -n "PackageReference.*MediatR" -- "*.csproj"` : vide.
- `git grep -n "Healthy.Shared.Application.Common\.[A-Z]" -- "Healthy.*/src/*.cs" "Healthy.*/tests/*.cs"` : 3 occurrences légitimes, toutes dans Shared : un `<see cref>` en anglais de `IntegrationEventConsumerServiceCollectionExtensions.cs` (nom complet dans un commentaire XML, sans `using`) et deux `global::Healthy.Shared.Application.Common.IMessagePublisher` des types fautifs de `FaultyTypes.cs` (dépendance volontairement nommée en entier). Aucune dans les 7 services.
- 9 solutions, `dotnet test --filter "Category!=Integration"` : 0 échec, 0 ignoré, 1213 tests (tableau ci-dessus).
- `dotnet build healthy.slnx` : 0 avertissement, 0 erreur.
- Intégration sous WSL, copie fraîche (`rm -rf ~/hs-it`, `rsync -a --exclude bin --exclude obj --exclude node_modules --exclude .git`), une exécution par solution, décomptes du résumé de fin (`Test Run Successful.`) :

| Solution | Référence Task 1 | Après Task 13 |
| --- | ---: | ---: |
| Shared | 38 | 38 / 38 |
| Appointment | 34 | 34 / 34 |
| Billing | 44 | 44 / 44 |
| Inventory | 24 | 24 / 24 |
| MedicalRecords | 27 | 27 / 27 |
| Notification | 33 | 33 / 33 |
| Patient | 24 | 24 / 24 |
| Staff | 22 | 22 / 22 |
| **Total** | **246** | **246 / 246** |

  Identique à la référence, 0 échec ; le test d'intégration instable de Shared signalé dans « Limites restantes » ne s'est pas reproduit (38 / 38).

### Écarts

- Les 7 `ArchitectureTests.cs` des services (et leurs noms de tests `...NorMediatR`, `...CheckingMediatR...`) contiennent encore le mot `MediatR` : ils appliquent 5.A.1 et 5.A.7, donc nomment l'espace de noms interdit, comme les règles de Shared. Le `git grep` du plan n'exclut que les deux répertoires de Shared ; l'exclusion des `Healthy.<S>.ArchitectureTests` (déjà utilisée par le mode opératoire des Tasks 5 à 11) devrait être ajoutée au plan et au critère d'acceptation. Les noms de tests ne sont pas renommés (règle 5 : aucun cas modifié sans nécessité). **Décision de l'orchestrateur (25/11/2026)** : exclusion ajoutée au Step 3 de la Task 13 (`":(exclude,glob)Healthy.*/tests/Healthy.*.ArchitectureTests/**"`) et au critère d'acceptation, dans l'esprit de l'exception existante (règles qui nomment `MediatR` comme espace de noms interdit) ; avec cette exclusion, le `git grep` est vide (vérifié).
- `MisplacedCqrsDomainEventHandler` reste dans `FaultyTypes.cs` à côté de `MisplacedDomainEventHandler` (désormais aussi sur `IDomainEventHandler<>`) : les deux types prouvent le même contrôle, mais leurs tests existent tous les deux et ne sont pas supprimés.
- Le contenu de `FaultyTypes.cs` change de signature (`Result<int>` au lieu de `int`) : imposé par D13, sans effet sur les règles (les types sont seulement lus par réflexion).
- `git rm` a d'abord indexé les suppressions ; elles ont été désindexées (`git reset -q`), le dépôt reste sans index préparé.

## Task 14 : recette de bout en bout (Steps 1 à 4)

Jouée le 25/11/2026 par un sous-agent, sous WSL, sur une copie du dépôt (`~/hs-e2e`, HEAD `bca0e4e`) ; dépôt non modifié. Environnement : SDK 10.0.403, PostgreSQL 16.16, RabbitMQ 3.13.7, Redis 7.4.12, Keycloak 25.0.6 ; migrations EF des 7 services appliquées par `dotnet-ef` (elles ne s'appliquent pas au démarrage) ; 8 `/health` à 200.

**Ajustements d'environnement** (copie WSL, variables d'environnement ou Keycloak à chaud, jamais le dépôt) : PostgreSQL sur 5433 et Redis sur 6380 (ports occupés par d'autres conteneurs), projet compose `hs-e2e` ; chaînes de connexion par variables ; destinations de la Gateway redirigées vers les ports http des API (`appsettings.json` vise les ports HTTPS 7006 à 7013) ; JWT (`Authority`, `Audience`, `RequireHttpsMetadata=false`) par variables ; dans Keycloak, utilisateur `recette` (rôles admin, doctor, receptionist, billing_staff), mapper d'audience `healthy-api`, durée de jeton 1 h. Nettoyage : processus arrêtés, `docker compose -p hs-e2e down -v`.

| Étape | Statut | Constat |
| --- | --- | --- |
| 1. Création d'un patient | OK | 201, `PAT-2026-00001`, `patient.created` publié par l'outbox |
| 2. Dossier « Registration » et notification | OK | dossier visible après 2,4 s, notification `PatientCreated` |
| 3. Rendez-vous créé, confirmé, terminé | OK | 201, 204, 204 ; statut `Completed` ; 3 événements, 3 notifications |
| 4. Brouillon de facture et notifications | OK (précision) | brouillon créé en **USD** (valeur codée en dur) : XOF relève de l'itération 06 ; notification `InvoiceCreated` |
| 5. Annulation d'un autre rendez-vous → brouillon annulé | OK (données préparées) | inatteignable par l'API seule ; 5a : annulation sans brouillon consommée et acquittée sans effet ; 5b : brouillon rattaché au rendez-vous en base, passé à `Cancelled` en 4 s, `billing.invoice.updated` publié |
| 6. Facture manuelle → `billing.invoice.created` et notification | OK | 201 `INV-2026-00003`, notification en 7 s, même identifiant d'événement que l'outbox |

Contrôles transverses : 15 messages outbox partis au premier essai ; files RabbitMQ vides, 11 DLQ comprises ; aucun doublon de notification ; aucune ligne `fail:` / `crit:` ni exception pendant le parcours ; le décorateur Logging journalise chaque commande et requête (autant de `[START]` que de `[END]`, y compris depuis les gestionnaires d'intégration de Billing et MedicalRecords) ; une pile d'appels confirme l'ordre Logging → Validation → Retry → gestionnaire.

**`Healthy.E2E`** : 15 réussis sur 22 avec jeton Keycloak (échecs : `ProblemDetails_On4xx_HasContentTypeAndExpectedFields` ×2, réponse 401 sans corps ; `Gateway_UnknownRoute_Returns404` ×2, 401 au lieu de 404 ; jeton non envoyé par ces tests), 16 sur 22 en identité de développement (échecs : `Gateway_ProxiesToApi_Returns200Or401` sur `/api/appointments` 405, `/api/medicalrecords` 405, `/api/notifications` 400 : pas de liste à la racine, routes identiques sur `develop`), 3 ignorés à chaque fois ; faux vert : `CrossService_…` passe alors que la création de patient a reçu un 500 (AN-01). Écart accepté et reporté à l'itération 06 (D18).

**Anomalies relevées** (toutes antérieures à l'itération : le code concerné n'a changé que par le renommage `Handle` → `HandleAsync`) :

| ANO | Gravité | Description | Suite |
| --- | --- | --- | --- |
| AN-01 | Majeure | Numérotation annuelle cassée après suppression logique (numéro suivant = lignes visibles + 1, index unique couvrant les lignes supprimées) : Patient et Staff 500, Billing 409 et brouillon automatique en DLQ | Corrigée en Task 15 (D19) |
| AN-02 | Mineure | `Healthy.E2E` non verts | Itération 06 (D18) |
| AN-03 | Mineure | Brouillon automatique en USD, le plan attendait XOF | Itération 06 (devise XOF) |
| AN-04 | Mineure | Étape 5 du parcours inatteignable par l'API seule | Formulation du plan précisée |
| AN-05 | Mineure | `X-Correlation-ID` dupliqué par la Gateway (`recette-it05, recette-it05` dans les journaux des API) | À planifier (itération 06) |
| AN-06 | Mineure | Notification `PatientCreated` avec `source` « MedicalRecords » au lieu de Patient | À planifier (itération 06) |
| AN-07 | Mineure | API Staff : `staffType` refusé en chaîne, seul l'entier passe | À planifier (itération 06) |
| AN-08 | Mineure | Realm Keycloak de dev sans utilisateur ni mapper d'audience `healthy-api` : aucun jeton accepté sans configuration manuelle | À planifier (itération 06) |

### Steps 3 et 4 : documentation

Réalisés le 25/11/2026 (documentation seule, aucun code ni test touché ; aucun commit).

- **`CLAUDE.md`** : une puce « CQRS à décorateurs » ajoutée à « Conventions » (abstractions de `Healthy.Shared.Application.Cqrs`, `HandleAsync`, pipeline Logging -> Validation -> Retry, `AddCqrsHandlers` une seule fois par collection, injection à arité 2 (D9) et en `[FromServices]` (D4), test `FromServicesResolutionTests` (D15), règle 5.A.7). Le fichier ne contenait aucune mention de MediatR : rien à retirer ; la puce évite le mot pour que `git grep MediatR -- README.md CLAUDE.md` reste vide.
- **`docs/PLAN_DE_TRAVAIL.md`** : statuts 4.1 à 4.10 et 5.A.7 passés à ✅ (suivis de « revue de fin d'itération à faire » pour 4.x), ligne du chantier 4 du tableau de synthèse passée à 🟡 (même forme que le chantier 3). L'historique (constats, journal des décisions, critères d'acceptation du chantier 4) n'est pas réécrit : les cases du chantier 4 restent à cocher à la clôture, après la revue D16.
- **`README.md`** : « MediatR request logs » remplacé par « the command and query logs written by the logging decorator » ; « all MediatR commands » remplacé par la description du pipeline à décorateurs (`Logging` -> `Validation` -> `Retry`, `AddCqrsHandlers`, retry sur les commandes seulement), en anglais (le passage en français reste à l'itération 08). Rien d'autre ne change. L'étape 8.3.3 du PLAN reste « à faire » : seule la partie « mentions MediatR » est réalisée par anticipation, la traduction relève de l'itération 08.
- **Statuts** : `planning/README.md` (itération 05 « en revue de fin d'itération ») et `docs/realisation/README.md` ; section « Reports de l'itération 05 » ajoutée à `planning/iteration-06-industrialisation.md` (AN-02, AN-03, AN-05 à AN-08), le reste du plan 06 est inchangé.
- **Plan 05** : Steps 3 et 4 de la Task 14 cochés ; critères d'acceptation cochés seulement quand ils sont vrais (voir « Décision de sortie »).

## Task 15 : numérotation annuelle après suppression logique (AN-01)

Réalisée le 25/11/2026 (D19), sur HEAD `bca0e4e` plus modifications non commitées.

### Tests ajoutés

Unitaires (EF InMemory, un fichier par service : `PatientRepositoryTests`, `StaffRepositoryTests`, `InvoiceRepositoryTests`), 4 tests par service, mêmes noms :

- `Given_SoftDeletedNumberInYear_When_GettingNextNumber_Then_ReturnsNumberAfterHighestIncludingDeleted` (`00001`, `00002` supprimée, attendu 3) ;
- `Given_HighestNumberSoftDeletedWithGap_When_GettingNextNumber_Then_ReturnsNumberAfterHighest` (`00001`, `00003` supprimée, attendu 4) ;
- `Given_NumbersOfAnotherYear_When_GettingNextNumber_Then_OtherYearIsIgnored` (`2025-00002` et `2024-00009`, attendu 3) ;
- `Given_NonNumericSuffix_When_GettingNextNumber_Then_ReturnsInternalFailure` (suffixe `ABCDE`, `Error("Internal", ...)`).

Intégration (PostgreSQL, Testcontainers, 1 test par service, dans les classes d'API existantes, hôte `*ApiHost` et fixture existants, aucun nouveau projet) : création, suppression, nouvelle création dans la même année par l'API, la seconde réussit (201) avec un numéro distinct :

- `PatientsApiTests.Given_DeletedPatient_When_CreatingAnotherInSameYear_Then_CreationSucceedsWithDistinctNumber` ;
- `StaffApiTests.Given_DeletedStaff_When_CreatingAnotherInSameYear_Then_CreationSucceedsWithDistinctNumber` ;
- `InvoicesApiTests.Given_DeletedInvoice_When_CreatingAnotherInSameYear_Then_CreationSucceedsWithDistinctNumber`.

### Sortie rouge avant le correctif

Unitaires (Windows, `dotnet test Healthy.<S>/Healthy.<S>.slnx --filter "Category!=Integration"`, correctif non appliqué) : 4 échecs sur 4 nouveaux tests dans chaque service, aucun autre échec :

```text
Healthy.Patient.Infrastructure.Tests...PatientRepositoryTests.Given_NonNumericSuffix_When_GettingNextNumber_Then_ReturnsInternalFailure [FAIL]
...PatientRepositoryTests.Given_NumbersOfAnotherYear_When_GettingNextNumber_Then_OtherYearIsIgnored [FAIL]
...PatientRepositoryTests.Given_SoftDeletedNumberInYear_When_GettingNextNumber_Then_ReturnsNumberAfterHighestIncludingDeleted [FAIL]
...PatientRepositoryTests.Given_HighestNumberSoftDeletedWithGap_When_GettingNextNumber_Then_ReturnsNumberAfterHighest [FAIL]
```

Mêmes 4 échecs pour `StaffRepositoryTests` (Staff) et `InvoiceRepositoryTests` (Billing). Le cas « autre année » échoue lui aussi avant le correctif : l'ancien calcul comptait les lignes visibles du préfixe (1) au lieu de lire le plus grand numéro (2).

Intégration (WSL, copie fraîche du dépôt avant correctif, `--filter "FullyQualifiedName~CreatingAnotherInSameYear"`) : les 3 tests échouent (`Total tests: 1`, `Failed: 1` dans chaque solution). Patient et Staff : `DbUpdateException` à l'enregistrement (violation de l'index unique), réponse 500 `An unexpected error occurred` ; Billing : échec de la création (le statut exact n'a pas été relevé, le filtre de la sortie l'écartant ; 409 attendu d'après AN-01).

### Correctif

`GetNextPatientNumberInYearAsync`, `GetNextEmployeeNumberInYearAsync`, `GetNextInvoiceNumberInYearAsync` : `IgnoreQueryFilters()`, numéros du préfixe de l'année, tri décroissant par longueur du numéro puis par valeur (`OrderByDescending(x => x.Number.Length).ThenByDescending(x => x.Number)`, traduit en SQL par `length()` ; les suffixes ont 5 chiffres au minimum et 6 ou plus au-delà de 99 999, l'ordre lexicographique seul étant donc faux : REV-05-025), premier numéro, `suffixe + 1`, `1` si aucun ; suffixe non numérique : `Result.Failure<int>(new Error("Internal", "Error getting next <x> number: unexpected number format '<numéro>'"))`. Signatures, format des numéros et handlers inchangés. Commentaires XML des trois méthodes dans `IPatientRepository`, `IStaffRepository`, `IInvoiceRepository` rédigés en français (ceux de Staff et Billing n'existaient pas).

### Décomptes avant / après

Unitaires (`Category!=Integration`, somme des projets de la solution) :

| Solution | Avant | Après | Dont `Infrastructure.Tests` |
| --- | --- | --- | --- |
| Patient | 135 | 139 | 34 -> 38 |
| Staff | 110 | 114 | 22 -> 26 |
| Billing | 123 | 127 | 15 -> 19 |

Intégration (WSL, copie fraîche, `Category=Integration`, résumé de fin) : Patient 24 -> 25, Staff 22 -> 23, Billing 44 -> 45 ; 25/25, 23/23 et 45/45 réussis (« avant » = après moins le test ajouté).

### Validations

- `dotnet test` des 3 solutions, `Category!=Integration` : 0 échec (139, 114, 127 tests) ;
- `dotnet build healthy.slnx` : 0 avertissement, 0 erreur ;
- intégration WSL : 25/25 (Patient), 23/23 (Staff), 45/45 (Billing).

### Écarts

- Les tests unitaires ajoutés sont au nombre de 4 par service (3 cas du plan et le cas du suffixe non numérique de l'étape 2).
- Les tests d'intégration passent par l'API dans les trois services (Billing compris : création par `POST /api/invoices`).
- Hors périmètre, comme prévu : la concurrence entre deux créations simultanées (voir « Limites restantes »).

## Corrections post-revue de fin d'itération (D16)

Revue : `docs/realisation/revues/iteration-05-fin-revue-1.md` (REV-05-025 à REV-05-028, tous retenus, décision « A corriger »). Corrections réalisées le 25/11/2026, sur HEAD `bca0e4e` plus modifications non commitées.

| Point | Correction |
| --- | --- |
| REV-05-025 (Majeur) | Test rouge `Given_SixDigitSuffix_When_GettingNextNumber_Then_ReturnsNumberAfterNumericHighest` ajouté dans `PatientRepositoryTests`, `StaffRepositoryTests`, `InvoiceRepositoryTests` (`<PFX>-2025-99999` et `<PFX>-2025-100000`, attendu 100001). Correctif dans les 3 repositories : `OrderByDescending(x => x.Number.Length).ThenByDescending(x => x.Number)` (reste inchangé : `IgnoreQueryFilters`, préfixe de l'année, suffixe non numérique -> `Internal`). Affirmation « l'ordre lexicographique suit l'ordre numérique » corrigée dans le commentaire du code, le plan (Task 15, Step 2) et la note (section Task 15) |
| REV-05-026 (Mineur) | Commentaires `//` des 3 repositories réécrits en français ; 2 `<summary>` de `LogPropertyNames.cs` (`RequestName`, `RequestId`) réécrits en français |
| REV-05-027 (Mineur) | Tests `GivenPatientUpdatedEventWithoutOptionalFields_WhenHandling_ThenOptionalFieldsAreNullInPayload` et `GivenStaffUpdatedEventWithoutOptionalFields_WhenHandling_ThenOptionalFieldsAreNullAndListsEmptyInPayload` ajoutés. Mutation `Email = domainEvent.Email ?? ""` dans `PatientUpdatedEventHandler` : le nouveau test devient rouge (seul échec des 4 tests du fichier), puis le handler est restauré (aucune différence git) |
| REV-05-028 (Mineur) | Périmètre D16 « tâches 6 à 15 (Task 15 ajoutée par D19) » dans le plan (revue de code) et la note (D16, avancement, décision de sortie) ; « aucun commit » remplacé par le commit de chaque section (Task 6 `e1021eb`, Task 7 `51414ad`, Task 8 `a2b4528`, Task 9 `efa79bd`, Task 10 `0d090c2`, Task 11 `71b7137`, Task 13 `bca0e4e`) ; `<summary>` du test d'intégration Billing : « avant le correctif, la création échouait sur cet index unique » (plus d'affirmation 409) |

### Sortie rouge de REV-05-025 (avant correctif)

`dotnet test Healthy.<S>/Healthy.<S>.slnx --filter "FullyQualifiedName~SixDigitSuffix"` : 1 échec dans chacune des 3 solutions, seul test exécuté.

```text
Healthy.Patient.Infrastructure.Tests.Persistence.Repositories.PatientRepositoryTests.Given_SixDigitSuffix_When_GettingNextNumber_Then_ReturnsNumberAfterNumericHighest [FAIL]
   Shouldly.ShouldAssertException : result.Value
    should be
100001
    but was
100000
```

Même échec (`100001` attendu, `100000` obtenu) pour `StaffRepositoryTests` (Staff) et `InvoiceRepositoryTests` (Billing).

### Décomptes

| Solution | Avant | Après | Détail |
| --- | ---: | ---: | --- |
| Patient | 139 | 141 | +1 `Infrastructure.Tests` (39), +1 `Application.Tests` (64) |
| Staff | 114 | 116 | +1 `Infrastructure.Tests` (27), +1 `Application.Tests` (47) |
| Billing | 127 | 128 | +1 `Infrastructure.Tests` (20) |
| **Total des 9 solutions** | **1225** | **1230** | 0 échec, 0 ignoré |

Intégration inchangée en nombre (249) : aucun test d'intégration ajouté.

### Validations

- `dotnet test <s> --filter "Category!=Integration"` sur les 9 solutions (hors `healthy.slnx` et E2E) : 0 échec, 0 ignoré, 1230 tests (Appointment 247, Billing 128, Gateway 14, Inventory 107, MedicalRecords 107, Notification 65, Patient 141, Shared 305, Staff 116) ;
- `dotnet build healthy.slnx` : 0 avertissement, 0 erreur ;
- intégration sous WSL, copie fraîche du dépôt, `Category=Integration` : Patient 25/25, Staff 23/23, Billing 45/45. Les tests d'intégration de la Task 15 passent avec le nouveau tri : sa traduction SQL par Npgsql (`length()`) est confirmée.


**Contre-revue (revue 2)** : [iteration-05-fin-revue-2.md](../revues/iteration-05-fin-revue-2.md), verdict **Conforme** ; REV-05-025 à REV-05-028 confirmés corrigés (mutations rejouées par le relecteur dans les 3 repositories et sur `StaffUpdatedEventHandler`, fichiers restaurés à l'identique) ; 1 point nouveau, mineur : REV-05-029 (décision de sortie restée à 1225 tests unitaires, statuts de la revue non mis à jour). Limite de deux tours atteinte : l'utilisateur a décidé le 25/11/2026 de le **corriger sans troisième tour** ; correction faite par l'orchestrateur (note : décompte 1230 et statuts de la revue ; `planning/README.md`, `docs/realisation/README.md`, `docs/PLAN_DE_TRAVAIL.md` : revue de fin d'itération faite). Documentation seule, aucun test à rejouer.

## Etat constaté (fin d'itération, 25/11/2026)

Ce que l'itération livre réellement, sur HEAD `bca0e4e` plus les modifications de la Task 15 et de la documentation de la Task 14, commitées ensuite (`5707a6d`, `f3b97f7`).

- **MediatR a disparu** : plus de `PackageReference`, plus de `using MediatR` hors les règles d'architecture qui le nomment comme espace de noms interdit et leurs preuves (`git grep` du plan, avec les trois exclusions, vide) ; le README et `CLAUDE.md` n'en parlent plus.
- **Pipeline à décorateurs** : `Healthy.Shared.Application.Cqrs` (D1), `AddCqrsHandlers` (D3, D12), Logging -> Validation -> Retry (D2), handlers injectés à arité 2 (D9), `[FromServices]` dans les actions (D4), test de résolution par API (D15). Les 7 services sont migrés (un commit chacun, D8).
- **Règle 5.A.7 active** dans Shared et les 7 services : plus aucun test ignoré dans les solutions métier.
- **Parcours de bout en bout** : 6 étapes OK (Task 14, Step 1), avec deux précisions (devise USD au lieu de XOF, étape 5 jouée avec un brouillon préparé en base). `Healthy.E2E` non vert (15/22 ou 16/22), écart accepté (D18).
- **AN-01 corrigée** (D19, Task 15) ; AN-02 à AN-08 non corrigées, reportées (voir « Limites restantes »).

### Décomptes finaux comparés à la référence de la Task 1 (base `f17a688`)

Tests unitaires (`dotnet test <solution> --filter "Category!=Integration"`, 9 solutions, hors `healthy.slnx` et E2E) : Shared, Appointment, Inventory, MedicalRecords, Notification et Gateway mesurés à la Task 13 (code inchangé depuis) ; Patient, Staff et Billing mesurés après les corrections post-revue de fin d'itération (D16).

| Solution | Référence Task 1 | Fin d'itération | Écart | Ignorés (réf. -> fin) |
| --- | ---: | ---: | ---: | --- |
| Shared | 265 | 305 | +40 | 1 -> 0 |
| Appointment | 216 | 247 | +31 | 1 -> 0 |
| Billing | 111 | 128 | +17 | 1 -> 0 |
| Inventory | 95 | 107 | +12 | 1 -> 0 |
| MedicalRecords | 96 | 107 | +11 | 1 -> 0 |
| Notification | 54 | 65 | +11 | 1 -> 0 |
| Patient | 122 | 141 | +19 | 1 -> 0 |
| Staff | 98 | 116 | +18 | 1 -> 0 |
| Gateway | 14 | 14 | 0 | 0 -> 0 |
| **Total** | **1071** | **1230** | **+159** | **8 -> 0** |

0 échec. L'écart vient des ajouts de l'itération (caractérisation, tests d'ordre de la chaîne, tests de handlers d'événements, test D15, Task 15 : +12, corrections post-revue de fin d'itération : +5), moins les tests supprimés et remplacés de la Task 13 (voir son tableau). Les 8 tests ignorés de la référence (5.A.7) sont actifs et verts.

Tests d'intégration (WSL, `--filter "Category=Integration"`) :

| Solution | Référence Task 1 | Fin d'itération |
| --- | ---: | ---: |
| Shared | 38 | 38 |
| Appointment | 34 | 34 |
| Billing | 44 | 45 |
| Inventory | 24 | 24 |
| MedicalRecords | 27 | 27 |
| Notification | 33 | 33 |
| Patient | 24 | 25 |
| Staff | 22 | 23 |
| **Total** | **246** | **249** |

0 échec ; +3 = les tests de la Task 15 (Patient, Staff, Billing). Les 5 autres solutions ont été passées à la Task 13 (246/246) et leur code n'a pas changé depuis. Le dernier passage de Patient, Staff et Billing date des corrections post-revue de fin d'itération (D16).

## Limites restantes

- **Échec d'intégration non identifié** : 1 test sur 38 de `Healthy.Shared.Infrastructure.IntegrationTests` a échoué lors de la première exécution de référence sous WSL (exécution concurrente d'autres suites), sans que son nom soit relevé ; il n'a pas pu être identifié a posteriori et ne s'est pas reproduit en deux réexécutions. À surveiller lors des passes d'intégration suivantes (Task 5 et suivantes) ; relever alors le nom du test pour distinguer une régression d'une instabilité connue.
- Le logger n'est capturé que par catégorie et gabarit : la caractérisation ne fige pas l'ordre des propriétés au-delà du gabarit exact.
- **Concurrence sur la numérotation annuelle** : deux créations simultanées peuvent lire le même plus grand numéro et produire le même numéro suivant ; l'index unique en rejette une (500 pour Patient et Staff, 409 pour Billing). Défaut préexistant, hors périmètre de la Task 15 (AN-01) ; à traiter par une séquence PostgreSQL ou une nouvelle tentative.
- **Échec d'intégration de Shared : instabilité non reproduite** : le test d'intégration de Shared qui avait échoué à la référence (nom non relevé) ne s'est plus reproduit dans les passes suivantes (38 / 38 aux tâches 3 et 4 puis à la Task 13). Il reste non identifié ; à surveiller à la CI de la PR.
- **Anomalies de la recette (Task 14), reportées à l'itération 06** (tableau de la section « Task 14 », « Anomalies relevées »). AN-02 : `Healthy.E2E` non verts (D18, causes relevées : jeton non envoyé par certains tests, routes de liste inexistantes sur Appointment, MedicalRecords et Notification, faux verts dont `CrossService_…`) ; AN-03 : brouillon automatique en USD, devise XOF attendue (tâche « devise et montant du brouillon ») ; AN-05 : `X-Correlation-ID` dupliqué par la Gateway ; AN-06 : notification `PatientCreated` avec `source` « MedicalRecords » ; AN-07 : API Staff, `staffType` refusé en chaîne ; AN-08 : realm Keycloak de dev sans utilisateur ni mapper d'audience `healthy-api`. AN-04 (étape 5 inatteignable par l'API seule) est soldée par la précision de la formulation du plan ; AN-01 est corrigée (Task 15). Toutes sont antérieures à l'itération. Elles sont inscrites au plan de l'itération 06 (« Reports de l'itération 05 »).
- **CI constatée verte** le 25/11/2026 sur la PR de la branche `iteration/05_replace_mediatr` (jobs `backend`, `integration`, `frontend`, HEAD `f3b97f7`) : le test d'intégration instable de Shared ne l'a pas fait échouer.

## Décision de sortie

État au 25/11/2026 (après la revue de fin d'itération, ses corrections et la CI de la PR).

| Condition du plan | État |
| --- | --- |
| MediatR a disparu (code, `.csproj`, README, `CLAUDE.md`) | Remplie |
| Règle d'architecture 5.A.7 active | Remplie (Shared et 7 services, tests verts) |
| `ICommandHandler<TCommand>` (arité 1) non résolvable ; chaîne de décorateurs vérifiée | Remplie (tests d'ordre, `DependencyInjectionTests` par service, D15) |
| Tests de caractérisation identiques sur MediatR (Task 2) puis sur les décorateurs | Remplie (23 tests de base rejoués, Task 3 Step 4) |
| Tous les tests verts, nombre consigné et comparé à la référence | **Partielle** : unitaires (1230) et intégration (249) verts ; `Healthy.E2E` non vert, écart accepté (D18) |
| Parcours de bout en bout validé, sans anomalie | **Partielle** : 6 étapes OK, AN-01 corrigée ; AN-02 à AN-08 restent, reportées à l'itération 06 |
| CI de la PR verte (`backend`, `integration`, `frontend`) | Remplie (constatée par l'utilisateur, 25/11/2026) |

**Clôture : prononcée le 25/11/2026, avec réserves**, sur décision de l'utilisateur après la CI verte. Revue de fin d'itération (D16) faite (revue 1 corrigée, contre-revue 2 conforme, REV-05-029 corrigé) ; commits `5707a6d` (Task 15) et `f3b97f7` (documentation). Réserves acceptées : les deux critères partiels ci-dessus (`Healthy.E2E` non vert, D18 ; anomalies préexistantes AN-02, AN-03, AN-05 à AN-08 reportées à l'itération 06 et listées dans son plan). Reste à l'utilisateur : la fusion de la PR dans `develop`.

**L'itération 06 peut s'appuyer sur** : un socle sans MediatR (`Healthy.Shared.Application.Cqrs`, `AddCqrsHandlers`, règle 5.A.7 gardée en CI par les tests d'architecture) ; une base de tests chiffrée (1230 unitaires, 249 d'intégration, 0 ignoré) ; les anomalies AN-02, AN-03, AN-05 à AN-08 déjà qualifiées et listées dans son plan.
