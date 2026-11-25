# Iteration 05 - Remplacement de MediatR par le pattern Decorator

**Goal:** Remplacer MediatR dans toute la solution par des handlers injectés directement, avec un pipeline transverse (Logging, Validation, Retry) porté par des décorateurs, sans changement de comportement, puis interdire MediatR par une règle d'architecture.
**Architecture:**

- Nouvelles abstractions CQRS sans dépendance dans `Healthy.Shared` ;
- décorateurs ;
- enregistrement par scan et décoration ;
- dispatcher d'événements de domaine fondé sur `IDomainEventHandler<T>`.

Migration en un seul bloc, mais **incrémentale à l'intérieur de l'itération** : MediatR et décorateurs coexistent le temps de migrer les services un par un, chaque étape restant verte ; MediatR est supprimé en fin d'itération.
**Tech Stack:** .NET 10, Scrutor 7.0.0 (MIT), FluentValidation, Polly.
**Reference executable:** `Healthy.Shared/src/Healthy.Shared.Application/{Common,Behaviors}/`, `Healthy.Shared/src/Healthy.Shared.Infrastructure/DomainEvents/`, les 7 services ; contrats : `CLAUDE.md`, `docs/PLAN_DE_TRAVAIL.md` § chantier 4.

## Analyse des itérations précédentes

Les itérations 02, 03 et 04 apportent les filets nécessaires :

- tests d'intégration des consommateurs (02) ;
- tests d'API CRUD et de droits des 7 services (03) ;
- règles d'architecture, dont 5.A.7 préparée (04). Les interfaces CQRS vérifiées par 5.A.5 et 5.A.6 sont un paramètre des règles (`CqrsConventions`), et chaque règle échoue si elle ne trouve aucun type (non-vacuité, décision D5 de l'itération 04). La règle 5.A.4 repère les handlers d'événements de domaine par l'espace de noms `DomainEvents.Handlers`, qui ne change pas ici.

Pipeline actuel (relevé dans `Healthy.Billing/src/Healthy.Billing.Application/DependencyInjection.cs`, identique dans les 7 services) : `LoggingBehavior` (externe) → `ValidationBehavior` → `ApplicationRetryBehavior` (interne) → handler.

Périmètre mesuré (PLAN, chantier 4) et état constaté le 24/11/2026 (branche `iteration/04-tests-architecture`, commit `e2ac2b6`) :

| Élément | PLAN | Constaté |
| --- | ---: | ---: |
| Fichiers de handlers commande / requête (hors Shared) | 43 | 41 |
| Handlers d'événements de domaine (`INotificationHandler<>`) | 16 | 16 |
| Fichiers utilisant `IMediator` / `ISender` | 28 | 31 |
| Behaviors à convertir | 3 | 3 |
| Fichiers de tests référençant MediatR (hors tests d'architecture) | 21 | 25 |
| Handlers à arité 1 (`ICommandHandler<TCommand>`) | – | 6 (Appointment : 5, Notification : 1) |
| Handlers d'intégration utilisant `IMediator` | – | 3 (Billing : 2, MedicalRecords : 1) |
| `.csproj` avec `PackageReference` MediatR | – | 13 (Application des 7 services, Infrastructure de Appointment, Billing, Patient et Staff, `Healthy.Shared.Application`, `Healthy.Shared.Infrastructure`) |

Constats complémentaires :

- `ApplicationRetryBehavior` ne s'applique qu'aux commandes (`IsCommand` sur `ICommand` / `ICommand<>`) ; `LoggingBehavior` et `ValidationBehavior` s'appliquent aux commandes **et** aux requêtes.
- `DomainEventDispatcher` reçoit `IMediator` par constructeur : il n'est plus constructible dans un service qui retire `AddMediatR` (voir D10).
- Les `.csproj` Infrastructure de Appointment, Billing, Patient et Staff référencent MediatR sans l'utiliser dans leur code.
- Deux commentaires XML de Shared citent MediatR hors des fichiers supprimés : `Healthy.Shared.Application/Logging/LogPropertyNames.cs` et `Healthy.Shared.Infrastructure/Resilience/ApplicationRetryServiceCollectionExtensions.cs`.
- Le nombre de tests de référence (812 dans le PLAN) est antérieur aux itérations 01 à 04 : il est relevé en Task 1.

## Objectif

Réaliser 4.1 à 4.10 et activer la règle 5.A.7.

## Périmètre

**Inclus :**

- tests de caractérisation ;
- abstractions, décorateurs, enregistrement, dispatcher ;
- migration des 7 services (Application, Api, handlers d'intégration, tests) ;
- suppression des behaviors, des anciennes interfaces, de `DomainEventNotification<T>` et du package MediatR.

**Exclus :** toute évolution fonctionnelle.

### Choix de cadrage

| ID | Décision | Alternatives | Justification |
| --- | --- | --- | --- |
| D1 | Nouvelles abstractions dans **`Healthy.Shared.Application.Cqrs`** (`ICommand`, `ICommand<TResult>`, `IQuery<TResult>`, `ICommandHandler<TCommand>`, `ICommandHandler<,>`, `IQueryHandler<,>`, `IDomainEventHandler<>`) ; `ICommandHandler<TCommand>` **dérive de** `ICommandHandler<TCommand, Result>`, pour que le scan et les décorateurs le couvrent ; les anciennes (`Common.*`, liées à `IRequest`) restent jusqu'à la Task 13 | Modifier les interfaces en place ; pas de handler à arité 1 | Chaque service migre séparément et la solution reste verte à chaque commit ; 6 handlers existants (Appointment, Notification) utilisent l'arité 1 |
| D2 | Ordre des décorateurs identique à l'existant : Logging → Validation → Retry → handler. Retry appliqué aux commandes uniquement ; Logging et Validation aux commandes et aux requêtes. **Le comportement réel relevé en Task 2 fait foi.** | Retry sur les requêtes | README : « all MediatR commands » ; confirmé dans `ApplicationRetryBehavior.IsCommand` (constat du 24/11/2026) |
| D3 | Enregistrement via Scrutor (`Scan` + `Decorate`), encapsulé dans `services.AddCqrsHandlers(Assembly)` | Extension maison (≈ 80 lignes) | Éprouvé, licence MIT ; une seule méthode exposée, remplaçable plus tard |
| D4 | Contrôleurs : handler injecté **dans l'action** (`[FromServices] ICommandHandler<CreateInvoiceCommand, Result<InvoiceResponse>> handler`) | Injection par constructeur ; dispatcher maison | Dépendance explicite et minimale, pas de médiateur caché |
| D5 | Méthode `Task<TResult> HandleAsync(TCommand command, CancellationToken cancellationToken)` | Conserver `Handle` | Convention .NET asynchrone |
| D6 | Pendant la coexistence, `DomainEventDispatcher` appelle les `IDomainEventHandler<T>` **et**, si `IPublisher` est enregistré, publie aussi via MediatR ; le chemin MediatR est retiré à la Task 13 | Deux dispatchers | Services migrés et non migrés fonctionnent avec le même Shared |
| D7 | Ordre de migration : **Billing (pilote)**, puis Patient, Staff, Inventory, MedicalRecords, Notification, Appointment | – | Billing a des consommateurs et des événements, et une taille moyenne ; Appointment (207 tests) en dernier |
| D8 | Un commit par service, chacun vert de bout en bout | – | Retour arrière ciblé |
| D9 | Les handlers ne sont enregistrés que sous leurs interfaces **à arité 2** (`ICommandHandler<,>`, `IQueryHandler<,>`) et sous `IDomainEventHandler<>` ; `ICommandHandler<TCommand>` (arité 1) n'est **pas** résolvable. Contrôleurs et handlers d'intégration injectent toujours `ICommandHandler<TCommand, Result>` | Décorer aussi `ICommandHandler<>` ; `AsImplementedInterfaces()` sans filtre | `AsImplementedInterfaces()` enregistrerait aussi `ICommandHandler<X>`, que `Decorate(typeof(ICommandHandler<,>))` ne décore pas : une injection sous cette forme contournerait le pipeline sans erreur |
| D10 | `DomainEventDispatcher` ne dépend plus de `IMediator` par constructeur : il reçoit `IServiceProvider` (résolution de `IEnumerable<IDomainEventHandler<T>>` et, pendant la coexistence, de `IPublisher` **optionnel** via `GetService`) | Garder `AddMediatR` dans les services migrés jusqu'à la Task 13 | Sans cela, le dispatcher n'est plus constructible dès qu'un service retire `AddMediatR` |
| D11 | Écart de comportement accepté : la catégorie de log passe de `LoggingBehavior<,>` à `Logging{Command,Query}HandlerDecorator<,>` ; les messages, niveaux et propriétés (`LogPropertyNames`) restent identiques | Conserver la catégorie par un `ILogger` nommé | Seule la catégorie change ; à consigner dans la note et la caractérisation |
| D12 | Un second appel de `AddCqrsHandlers` sur la même collection de services lève `InvalidOperationException` (message en anglais) ; un témoin privé enregistré au premier appel le détecte | Laisser le second appel décorer une seconde fois ; ignorer silencieusement | Une double décoration (double journalisation, double nouvelle tentative) serait silencieuse et faussée ; décision de l'orchestrateur (point d'arrêt 2), test dédié |
| D13 | Les quatre interfaces `Cqrs` concernées (`ICommand<TResult>`, `IQuery<TResult>`, `ICommandHandler<,>`, `IQueryHandler<,>`) portent `where TResult : Result`, donc tous les décorateurs aussi ; une commande ou une requête qui ne renvoie pas un `Result` ne compile plus | Garde à l'exécution dans `AddCqrsHandlers` ; contrainte sur les seuls décorateurs de validation | Scrutor ignore en silence un décorateur dont la contrainte de type n'est pas satisfaite : sans contrainte sur les interfaces, une commande à résultat non `Result` perdrait sa validation sans erreur (REV-05-011) ; décision de l'orchestrateur |
| D14 | Pendant la coexistence, les fichiers de service migrés (Tasks 5 à 11) **qui importent `Healthy.Shared.Application.Cqrs`** n'importent plus `Healthy.Shared.Application.Common` (les autres fichiers gardent `using Healthy.Shared.Application.Common;` : pas d'ambiguïté possible, rien à reconvertir en Task 13) : ils importent `Healthy.Shared.Application.Cqrs` et aliasent chaque type **non générique** de `Common` utilisé (`using IUnitOfWork = Healthy.Shared.Application.Common.IUnitOfWork;`) ; les types **génériques** de `Common` (ex. `IIntegrationEventHandler<T>`) sont écrits avec leur nom complet. En Task 13, aliases et noms complets redeviennent `using Healthy.Shared.Application.Common;` ; leur forme finale dépend de la décision de la Task 13 Step 2 (voir ce Step) | Alias d'espace de noms `SharedCqrs` et noms qualifiés ; renommer les interfaces `Cqrs` | `ICommand`, `IQuery<>`, `ICommandHandler<>`, `ICommandHandler<,>`, `IQueryHandler<,>` existent dans `Common` et `Cqrs` : importer les deux donne CS0104 ; un alias ne peut pas désigner un générique ouvert (REV-05-012) ; choix de l'utilisateur |
| D15 | Chaque service a un test unitaire qui vérifie que **tout paramètre `[FromServices]` de toute action de contrôleur de l'API est résolvable** dans le conteneur réel de l'API (portée créée depuis la `WebApplicationFactory` du service, ou à défaut le conteneur construit comme dans `Program`, hôte non démarré), contrôleurs, actions et paramètres énumérés par réflexion ; logique écrite une fois dans `Healthy.Shared/tests/Healthy.Shared.Testing/Api/FromServicesResolution.cs` (helper de test, avec ses propres tests dans `Healthy.Shared.Web.Tests`, non-vacuité comprise) | Contrôle par `git grep` seul ; test d'API d'intégration seul (Docker, actions appelées seulement) | Avec D4, un paramètre `[FromServices]` est résolu à la liaison des paramètres, donc **à la première requête** : ni le démarrage ni `ValidateOnBuild` ne signalent `ICommandHandler<X>` (arité 1, non enregistré, D9) ou une dépendance oubliée (REV-05-017) ; seule modification de `Healthy.Shared/` de la Task 5 ; décision de l'orchestrateur |

## Livrables

| Livrable | Chemin cible | Résultat attendu |
| --- | --- | --- |
| Tests de caractérisation | `Healthy.Shared/tests/Healthy.Shared.Application.Tests/Characterization/` | Comportement figé, rejoué sur les décorateurs |
| Abstractions et décorateurs | `Healthy.Shared/src/Healthy.Shared.Application/Cqrs/**` | D1 à D3, D5 |
| Dispatcher | `Healthy.Shared/src/Healthy.Shared.Infrastructure/DomainEvents/DomainEventDispatcher.cs` | D6, puis sans MediatR |
| 7 services migrés | `Healthy.<S>/src/**`, `Healthy.<S>/tests/**` | Plus aucune référence à MediatR |
| Shared nettoyé | `Behaviors/`, anciennes interfaces de `Common/`, `DomainEventNotification.cs` supprimés | – |
| Règle active | tests d'architecture 5.A.7 | Sans `Skip` |

## Tâches principales

### Task 1: Initialiser la trace de réalisation de l'itération 05

- [x] **Step 1:** Note `iteration-05.md` (base, D1-D11, tableau d'avancement par service) et section dans `docs/realisation/README.md`.
- [x] **Step 2:** Relever et consigner le **nombre de tests de référence** par solution (unitaires sans Docker, intégration sous WSL), base de comparaison du critère d'acceptation.
- [x] **Step 3:** Consigner la correspondance Task → étape du PLAN : Task 2 = 4.1 ; Tasks 3-4 = 4.2 ; Task 5 = 4.3 (Billing) ; 6 = 4.4 (Patient) ; 7 = 4.5 (Staff) ; 8 = 4.6 (Inventory) ; 9 = 4.7 (MedicalRecords) ; 10 = 4.9 (Notification) ; 11 = 4.8 (Appointment) ; 13 = 4.10 et 5.A.7. L'ordre D7 inverse Notification et Appointment par rapport à la numérotation du PLAN.

### Task 2: Tests de caractérisation (4.1)

**Files:** Read `Healthy.Shared/src/Healthy.Shared.Application/Behaviors/*.cs`, `Healthy.Shared/tests/Healthy.Shared.Application.Tests/Common/*BehaviorTests.cs` ; Create `Healthy.Shared/tests/Healthy.Shared.Application.Tests/Characterization/PipelineCharacterizationTests.cs`

- [x] **Step 1:** Relever et consigner :
  - l'ordre exact du pipeline ;
  - les requêtes concernées par le retry ;
  - les exceptions considérées comme transitoires ;
  - la forme du `Result` d'échec de validation ;
  - les propriétés de log (`LogPropertyNames`) et la catégorie de log (écart accepté D11).
- [x] **Step 2:** Tests boîte noire sur le pipeline MediatR actuel, réutilisables contre les décorateurs via une fabrique de pipeline :
  - commande invalide → `Result` d'échec, handler non appelé ;
  - 2 exceptions transitoires → succès à la 3e tentative ;
  - requête avec exception transitoire → comportement relevé ;
  - logs : début, fin, durée, `RequestName`.
- [x] **Step 3: Vérifier** : `dotnet test Healthy.Shared/Healthy.Shared.slnx` → vert.

### Task 3: Abstractions et décorateurs (4.2)

**Files:** Create `Healthy.Shared/src/Healthy.Shared.Application/Cqrs/*.cs`, `Cqrs/Decorators/{Logging,Validation,Retry}{Command,Query}HandlerDecorator.cs`, `Cqrs/CqrsServiceCollectionExtensions.cs` ; Modify `Healthy.Shared.Application.csproj` (+ Scrutor 7.0.0)

- [x] **Step 1:** Interfaces (D1, D5). `ICommand` (sans résultat) renvoie `Result`.
- [x] **Step 2:** Décorateurs : chacun implémente l'interface décorée et reçoit `inner` par constructeur.
  - Validation : reprend le mécanisme actuel de construction du `Result` d'échec (`Result.FromError(typeof(TResult), error)`) ; contrainte `where TResult : Result` sur le décorateur, après avoir vérifié que toutes les commandes et requêtes des 7 services renvoient un `Result` ou un `Result<T>` (sinon, consigner l'exception et l'option retenue dans la note).
  - Retry : utilise `IApplicationRetryPipeline`.
- [x] **Step 3:** `AddCqrsHandlers(Assembly assembly)`, enregistrement limité aux interfaces à arité 2 (D9) :

  ```csharp
  static bool IsCqrsHandlerInterface(Type i) => i.IsGenericType
      && (i.GetGenericTypeDefinition() == typeof(ICommandHandler<,>)
          || i.GetGenericTypeDefinition() == typeof(IQueryHandler<,>)
          || i.GetGenericTypeDefinition() == typeof(IDomainEventHandler<>));

  services.Scan(s => s.FromAssemblies(assembly)
      .AddClasses(c => c.AssignableToAny(typeof(ICommandHandler<,>), typeof(IQueryHandler<,>), typeof(IDomainEventHandler<>)), publicOnly: false)
      .As(t => t.GetInterfaces().Where(IsCqrsHandlerInterface))
      .WithScopedLifetime());
  // Le dernier décorateur enregistré est le plus externe : Retry, puis Validation, puis Logging
  services.TryDecorate(typeof(ICommandHandler<,>), typeof(RetryCommandHandlerDecorator<,>));
  services.TryDecorate(typeof(ICommandHandler<,>), typeof(ValidationCommandHandlerDecorator<,>));
  services.TryDecorate(typeof(ICommandHandler<,>), typeof(LoggingCommandHandlerDecorator<,>));
  // idem IQueryHandler<,> selon le périmètre relevé en Task 2
  ```

- [x] **Step 4:** Rejouer les tests de caractérisation contre les décorateurs (mêmes assertions) : ajouter une sous-classe `PipelineCharacterizationTests` pour les décorateurs (`ConfigurePipeline` avec `AddCqrsHandlers`, envoi par les handlers résolus) **sans toucher aux tests de la classe de base**. Seuls les types de test de `Characterization/CharacterizationTypes.cs` sont adaptés : les trois messages (et `CharacterizationUnvalidatedCommand`) implémentent aussi les interfaces `Cqrs` (alias de `using` : mêmes noms dans `Common` et `Cqrs`) et leurs handlers exposent `HandleAsync` en plus de `Handle`. La sous-classe asserte la catégorie `Logging{Command,Query}HandlerDecorator` (D11), avec `PipelineLogs.Count.ShouldBe(2)` avant `ShouldAllBe`.
- [x] **Step 5:** Test d'ordre : résoudre `ICommandHandler<X, Result>` et parcourir la chaîne `Logging → Validation → Retry → handler`. Même test pour un handler déclaré en `ICommandHandler<X>` (arité 1), résolu sous `ICommandHandler<X, Result>` ; et test que `ICommandHandler<X>` **n'est pas** résolvable (D9). Test d'ordre `Logging → Validation → handler` pour une requête (pas de Retry).
- [x] **Step 6:** Tests d'architecture : ajouter les interfaces de `Cqrs` à `CqrsConventions` (`Healthy.Shared/tests/Healthy.Shared.Testing/Architecture/`), à côté de celles de `Common`. Pendant la coexistence, les règles 5.A.5 et 5.A.6 couvrent ainsi les services migrés et non migrés. Un contrôle de complétude par le nom (revue 1 de l'itération 04, REV-04-004) fait échouer 5.A.5 / 5.A.6 si une interface est oubliée : tout type `*Command` / `*Query` / `*CommandHandler` / `*QueryHandler` doit en implémenter une de `CqrsConventions`. Ajouter aussi `IDomainEventHandler<>` à `DomainEventHandlerInterfaces` (contrôle de placement de 5.A.4, REV-04-007).
- [x] **Step 7: Vérifier** : `dotnet test Healthy.Shared/Healthy.Shared.slnx` → vert.

### Task 4: Dispatcher d'événements de domaine (D6)

**Files:** Modify `DomainEventDispatcher.cs`, `DomainEventDispatcherTests.cs`

- [x] **Step 1:** Constructeur `(IServiceProvider serviceProvider, ILogger<DomainEventDispatcher> logger)` à la place de `IMediator` (D10). Résoudre `IEnumerable<IDomainEventHandler<T>>` et les appeler séquentiellement ; puis publier via MediatR si `serviceProvider.GetService<IPublisher>()` n'est pas nul. Le cache de délégués compilés est conservé.
- [x] **Step 2:** Tests : nouveaux handlers seuls ; anciens seuls ; les deux, sans double traitement ; dispatcher résolu et fonctionnel dans un conteneur **sans** `AddMediatR` (cas d'un service migré).

### Task 5: Migrer Billing, le service pilote (4.3)

**Files:** `Healthy.Billing/src/Healthy.Billing.Application/**` (commandes, requêtes, handlers, `DomainEvents/Handlers/**`, `IntegrationEvents/**`, `DependencyInjection.cs`, `.csproj`), `Healthy.Billing/src/Healthy.Billing.Infrastructure/Healthy.Billing.Infrastructure.csproj` (retrait du `PackageReference` MediatR, inutilisé), `Healthy.Billing/src/Healthy.Billing.Api/Controllers/InvoicesController.cs`, `Healthy.Billing/tests/**` ; D15 : `Healthy.Shared/tests/Healthy.Shared.Testing/Api/FromServicesResolution.cs` (helper) et son test dans `Healthy.Shared/tests/Healthy.Shared.Web.Tests/Testing/`

- [x] **Step 1:** Application :
  - interfaces `Cqrs`, `HandleAsync`, `sealed` ;
  - imports selon la **convention D14** (pour les fichiers qui importent `Healthy.Shared.Application.Cqrs`, pas d'`using Healthy.Shared.Application.Common;` ; les autres fichiers le gardent : `using Healthy.Shared.Application.Cqrs;`, alias de chaque type non générique de `Common`, nom complet pour les génériques de `Common`) ;
  - `IDomainEventHandler<InvoiceCreatedEvent>` et `<InvoiceUpdatedEvent>` ;
  - handlers d'intégration : injection du `ICommandHandler<CreateInvoiceCommand, …>` au lieu d'`IMediator` ;
  - `DependencyInjection.cs` : `AddValidatorsFromAssembly` + `AddCqrsHandlers(...)`, sans `AddMediatR` ;
  - `.csproj` Application et Infrastructure : retrait du `PackageReference` MediatR.
- [x] **Step 2:** Api : handlers en `[FromServices]` par action (D4). Routes, codes HTTP et `[Authorize]` inchangés.
- [x] **Step 3:** Tests :
  - contrôleur avec mocks de handlers ;
  - `DependencyInjectionTests` sur la chaîne de décorateurs ;
  - handlers d'intégration avec un `ICommandHandler` simulé ;
  - test D15 de résolution des paramètres `[FromServices]` des contrôleurs (`Healthy.Billing.Api.Tests`, helper `Healthy.Shared.Testing`).
- [x] **Step 4: Vérifier**
  Run:

  ```powershell
  dotnet test Healthy.Billing/Healthy.Billing.slnx --filter "Category!=Integration"
  git grep -n "MediatR" -- "Healthy.Billing/*" ":(exclude)Healthy.Billing/tests/Healthy.Billing.ArchitectureTests"
  foreach ($s in git ls-files '*.slnx' | ? { $_ -notin 'healthy.slnx','Healthy.E2E/Healthy.E2E.slnx' }) { dotnet test $s --filter "Category!=Integration" }
  ```

  Puis les tests d'intégration du service sous WSL (Docker indisponible côté Windows, voir `CLAUDE.md`) :

  ```powershell
  wsl bash -lc 'cd ~/hs-it/Healthy.Billing && dotnet test Healthy.Billing.slnx --filter "Category=Integration"'
  ```

  Expected:
  - Billing vert (unitaires, architecture ; intégration sous WSL) ;
  - `git grep` vide ;
  - les 6 autres services restent verts (coexistence).
- [x] **Step 5:** Consigner le **mode opératoire** dans la note : étapes, pièges, temps passé. Il fait référence pour les tâches 6 à 11.

### Tasks 6 à 11: Migrer les 6 autres services (une tâche par service, ordre D7)

Pour chaque service `<S>`, appliquer à l'identique le mode opératoire de la Task 5 (Steps 1 à 4, **convention D14 d'imports incluse**) et mettre à jour le tableau d'avancement. Chaque service reçoit aussi son test D15 (`FromServicesResolutionTests` dans `Healthy.<S>.Api.Tests`, modèle Billing) ; les particularités de Notification et d'Appointment sont décrites dans le mode opératoire de la note.

| Task | Service | Point d'attention |
| --- | --- | --- |
| 6 | Patient | Le validateur de `UpdateLastActivityDate` existe déjà (constaté le 24/11/2026) ; retrait de MediatR du `.csproj` Infrastructure |
| 7 | Staff | Retrait de MediatR du `.csproj` Infrastructure |
| 8 | Inventory | – |
| 9 | MedicalRecords | Handler d'intégration `PatientCreated` (seul handler d'intégration utilisant `IMediator`) |
| 10 | Notification | Pas d'événement de domaine ni de dispatcher ; les 8 handlers d'intégration n'utilisent pas `IMediator` (rien à migrer de ce côté) ; `MarkNotificationAsRead` à arité 1 (D9) ; contrôleur |
| 11 | Appointment | 6 événements de domaine ; 5 handlers à arité 1 (D9) ; retrait de MediatR du `.csproj` Infrastructure ; 207 tests |

### Task 12: Vérifier qu'aucun service n'utilise encore MediatR

- [x] **Step 1:** Vérifications :

  ```powershell
  git grep -n "INotificationHandler\|IRequestHandler\|IMediator\|ISender" -- "Healthy.*/src/*.cs" ":!Healthy.Shared/*"
  ```

  Expected: vide.

### Task 13: Nettoyer Healthy.Shared et activer la règle (4.10)

**Files:**

- Delete: `Healthy.Shared/src/Healthy.Shared.Application/Behaviors/*.cs`, les anciennes `Common/{ICommand,ICommandHandler,IQuery,IQueryHandler}.cs`, `Common/DomainEventNotification.cs`, `tests/.../Common/*BehaviorTests.cs`
- Modify: `DomainEventDispatcher.cs` (retrait du chemin MediatR et de la résolution de `IPublisher`), `Healthy.Shared.*.csproj` (retrait du package), commentaires XML citant MediatR (`Healthy.Shared.Application/Logging/LogPropertyNames.cs`, `Healthy.Shared.Infrastructure/Resilience/ApplicationRetryServiceCollectionExtensions.cs`, à réécrire en français), tests de caractérisation : suppression de `MediatRPipelineCharacterizationTests.cs` et retrait de `CharacterizationTypes.cs` de ses éléments `Common` / MediatR (interfaces `Common` des messages, méthodes `Handle` des handlers), faute de quoi le projet de tests ne compile plus ; la classe de base `PipelineCharacterizationTests.cs` et la sous-classe à décorateurs restent, tests d'architecture : 5.A.7 (retrait du `Skip`) et `CqrsConventions` (retrait des anciennes interfaces de `Common`)
- Modify (retrait de la convention D14) : les fichiers des 7 services migrés (`Healthy.<S>/src/**`, `Healthy.<S>/tests/**`) qui importent `Healthy.Shared.Application.Cqrs` (les autres gardent déjà `using Healthy.Shared.Application.Common;`) : les alias de types non génériques de `Common` et les noms complets de ses types génériques redeviennent `using Healthy.Shared.Application.Common;` ; à faire **après** la décision du Step 2 : si les abstractions sont déplacées dans `Common`, retirer aussi les `using Healthy.Shared.Application.Cqrs;` des 7 services et les alias `SharedCqrs` des tests de Shared (`Characterization/CharacterizationTypes.cs`) ; si l'espace de noms `Cqrs` est gardé, les deux `using` coexistent sans ambiguïté une fois les anciennes interfaces de `Common` supprimées
- Modify (tests d'architecture, revue 2 REV-04-013) : `Healthy.Shared/tests/Healthy.Shared.Testing/Architecture/CqrsConventions.cs` (retrait de `INotificationHandler<>` et du `using MediatR`), `Healthy.Shared/tests/Healthy.Shared.ArchitectureTests/Faulty/FaultyTypes.cs` et `ArchitectureRulesTests.cs` (types fautifs fondés sur MediatR ou `DomainEventNotification` réécrits)
- Create: `Healthy.Shared/tests/Healthy.Shared.ArchitectureTests/Faulty/FakeMediatR.cs` (faux type `MediatR.IMediator`, voir Step 1)

- [x] **Step 1:** Supprimer et adapter. Sans cette étape, `CqrsConventions.cs` et `FaultyTypes.cs` ne compilent plus (ils n'ont MediatR que de façon transitive, par `Healthy.Shared.Application`) :
  - [x] retirer de `CqrsConventions.Default` les interfaces de `Common` (`ICommand`, `ICommand<>`, `IQuery<>`, `ICommandHandler<>`, `ICommandHandler<,>`, `IQueryHandler<,>`) et `INotificationHandler<>`, ainsi que le `using MediatR` ; `IDomainEventHandler<>` (ajouté en Task 3 Step 6) reste dans `DomainEventHandlerInterfaces` ;
  - [x] réécrire les types fautifs de `FaultyTypes.cs` qui reposent sur MediatR ou `DomainEventNotification` avec les interfaces `Healthy.Shared.Application.Cqrs` et `IDomainEventHandler<>`, dont `MisplacedDomainEventHandler` (sur `IDomainEventHandler<>`, preuve du contrôle de placement de 5.A.4) ; **aucun cas de test n'est supprimé** (règle 5 de `CLAUDE.md`) ;
  - [x] garder la preuve que 5.A.1, 5.A.7 et les règles Shared interdisent `MediatR` : ajouter dans l'assembly de tests `Healthy.Shared.ArchitectureTests` un faux type `namespace MediatR { public interface IMediator; }` (fichier `Faulty/FakeMediatR.cs`) ; NetArchTest compare les espaces de noms, pas les assemblies, donc les types fautifs `DomainDependsOnMediatR` et `SharedDomainDependsOnMediatR` en dépendent comme avant le retrait du package ; le projet de tests ne référence jamais le package MediatR ;
  - [x] tests d'architecture : retrait du `Skip` de 5.A.7 (7 services et Shared).
- [x] **Step 2:** Décision au point d'arrêt : garder l'espace de noms `Cqrs` ou déplacer les abstractions dans `Common`. Cette décision fixe la forme du retrait de la convention D14 (liste Modify ci-dessus) ; elle est donc prise **avant** ce retrait. **Décision (D17, utilisateur, 25/11/2026) : l'espace de noms `Healthy.Shared.Application.Cqrs` est gardé.** Le retrait de D14 se limite donc aux alias de types non génériques de `Common` et aux noms complets de ses types génériques, qui redeviennent `using Healthy.Shared.Application.Common;` ; les `using Healthy.Shared.Application.Cqrs;` restent ; les alias `SharedCqrs` des tests de caractérisation restent seulement s'ils sont encore nécessaires une fois les éléments `Common` / MediatR retirés de `CharacterizationTypes.cs`, sinon ils redeviennent un `using` simple.
- [x] **Step 3: Vérifier**
  Run:

  ```powershell
  git grep -n "MediatR" -- "*.cs" "*.csproj" ":(exclude)Healthy.Shared/tests/Healthy.Shared.Testing/Architecture" ":(exclude)Healthy.Shared/tests/Healthy.Shared.ArchitectureTests" ":(exclude,glob)Healthy.*/tests/Healthy.*.ArchitectureTests/**"
  foreach ($s in git ls-files '*.slnx' | ? { $_ -notin 'healthy.slnx','Healthy.E2E/Healthy.E2E.slnx' }) { dotnet test $s --filter "Category!=Integration" }
  dotnet build healthy.slnx
  ```

  Puis tous les tests d'intégration sous WSL (copie à jour du dépôt, voir `CLAUDE.md`).

  Expected: `git grep` vide ; tout vert (unitaires, architecture, intégration) ; solution racine compilable ; nombre de tests comparé à la référence de la Task 1. Les deux répertoires exclus contiennent les règles qui **nomment** `MediatR` comme espace de noms interdit (5.A.1, 5.A.7, règles Shared) et leurs preuves, dont le faux type `FakeMediatR.cs` ; ils ne référencent pas le package. Vérifier séparément l'absence du package : `git grep -n "PackageReference.*MediatR" -- "*.csproj"` → vide.

### Task 14: Recette de bout en bout et clôture

- [x] **Step 1:** Stack locale complète (infra Docker, Gateway, 7 API). Parcours :
  1. création d'un patient ;
  2. dossier « Registration » créé et notification émise ;
  3. rendez-vous créé, confirmé puis terminé ;
  4. brouillon de facture en XOF créé et notifications émises ;
  5. annulation d'un autre rendez-vous → brouillon annulé ;
  6. création manuelle de facture → événement `billing.invoice.created` et notification.

  Joué le 25/11/2026 sous WSL (HEAD `bca0e4e`) : 6 étapes OK. Précisions : étape 4, le brouillon automatique est en **USD** (XOF relève de l'itération 06, la formulation « en XOF » anticipait) ; étape 5, inatteignable par l'API seule (un brouillon n'existe qu'après la fin du rendez-vous, qui ne peut alors plus être annulé) : jouée avec un brouillon rattaché au rendez-vous en base. Anomalie préexistante **AN-01** relevée (voir Task 15). Détail : note, section Task 14.
- [x] **Step 2:** E2E (`Healthy.E2E`) au vert. **Non atteint, reporté à l'itération 06 (D18, utilisateur, 25/11/2026)** : 15/22 avec jeton Keycloak, 16/22 en identité de développement ; causes préexistantes (jeton non envoyé par certains tests, routes de liste inexistantes sur Appointment, MedicalRecords et Notification, faux verts), `Healthy.E2E` et la Gateway inchangés par l'itération ; l'itération 06 prévoit des E2E déterministes.
- [x] **Step 3:** `CLAUDE.md` (convention CQRS à décorateurs ; injection sous la forme à arité 2, D9), note, statuts 4.1 à 4.10 et 5.A.7, journal des décisions.
- [x] **Step 4:** `README.md` (fait foi) : remplacer les mentions du pipeline MediatR (« MediatR request logs », « all MediatR commands ») par la description du pipeline à décorateurs. Réalise par anticipation l'étape 8.3.3 du PLAN (le passage en français reste à l'itération 08). Les mentions historiques de MediatR dans `docs/` (PLAN, planning, notes de réalisation) sont conservées.

### Task 15: Corriger la numérotation annuelle après suppression logique (AN-01, D19)

Anomalie **préexistante** relevée par la recette (Task 14, Step 1), corrigée dans l'itération sur décision de l'utilisateur (D19, 25/11/2026). `GetNext{Patient,Employee,Invoice}NumberInYearAsync` renvoie `nombre de lignes visibles du préfixe + 1` : le filtre de requête global `DeletedAt == null` exclut les lignes supprimées logiquement, alors que l'index unique (`IX_Patients_PatientNumber`, `IX_Staff_EmployeeNumber`, `IX_Invoices_InvoiceNumber`) les couvre. Après une suppression, chaque création suivante de l'année reprend un numéro existant : Patient et Staff répondent 500 (23505), Billing 409, et le brouillon automatique de Billing (`AppointmentCompleted`) part en nouvelles tentatives puis en DLQ.

**Files:**

- Modify: `Healthy.Patient/src/Healthy.Patient.Infrastructure/Persistence/Repositories/PatientRepository.cs` (`GetNextPatientNumberInYearAsync`), `Healthy.Staff/src/Healthy.Staff.Infrastructure/Persistence/Repositories/StaffRepository.cs` (`GetNextEmployeeNumberInYearAsync`), `Healthy.Billing/src/Healthy.Billing.Infrastructure/Persistence/Repositories/InvoiceRepository.cs` (`GetNextInvoiceNumberInYearAsync`) ; commentaires XML (en français) des trois méthodes dans les interfaces `I{Patient,Staff,Invoice}Repository`
- Test: `Healthy.<S>/tests/Healthy.<S>.Infrastructure.Tests/Persistence/Repositories/{Patient,Staff,Invoice}RepositoryTests.cs` (EF InMemory, qui applique les filtres de requête) ; `Healthy.<S>/tests/Healthy.<S>.IntegrationTests/` (PostgreSQL, Testcontainers), dans la forme des tests existants du projet

- [x] **Step 1: Tests rouges d'abord** (règle 5 de `CLAUDE.md`), pour chacun des 3 services :
  - unitaire (repository, InMemory) : `Given_SoftDeletedNumberInYear_When_GettingNextNumber_Then_ReturnsNumberAfterHighestIncludingDeleted` : lignes `<PFX>-<année>-00001` et `-00002`, la seconde supprimée logiquement → `3` ; plus un cas « numéro le plus haut supprimé, trou au milieu » (`00001` et `00003` présentes, `00003` supprimée → `4`) et un cas « autre année ignorée » ;
  - intégration (PostgreSQL) : créer, supprimer, créer à nouveau dans la même année → la seconde création réussit avec un numéro distinct (prouve la contrainte réelle de l'index unique). Pour Billing, utiliser la création par commande ou API selon la forme des tests existants.
  Exécuter : les tests unitaires échouent avant le correctif (consigner la sortie).
- [x] **Step 2: Correctif** : dans les 3 méthodes, ignorer les filtres de requête (`IgnoreQueryFilters()`), ne garder que les numéros du préfixe de l'année, prendre le **plus grand** numéro (les suffixes sont complétés de zéros à 5 chiffres au minimum et passent à 6 chiffres ou plus au-delà de 99 999, donc l'ordre lexicographique ne suit pas l'ordre numérique : tri décroissant par longueur du numéro puis par valeur, `OrderByDescending(x => x.Number.Length).ThenByDescending(x => x.Number)`, correction de REV-05-025) et renvoyer `suffixe + 1` (`1` si aucun) ; un suffixe non numérique renvoie `Result.Failure` (`Error("Internal", ...)`, message en anglais), comme les autres erreurs de la méthode. Signatures, format des numéros et handlers inchangés. Hors périmètre : la concurrence entre deux créations simultanées (préexistante, consignée en limite restante).
- [x] **Step 3: Vérifier**
  Run:

  ```powershell
  dotnet test Healthy.Patient/Healthy.Patient.slnx --filter "Category!=Integration"
  dotnet test Healthy.Staff/Healthy.Staff.slnx --filter "Category!=Integration"
  dotnet test Healthy.Billing/Healthy.Billing.slnx --filter "Category!=Integration"
  dotnet build healthy.slnx
  ```

  Puis sous WSL (copie fraîche) les tests d'intégration de Patient, Staff et Billing.
  Expected: tests nouveaux rouges avant, verts après ; aucune régression ; décomptes consignés.

## Dépendances

Itérations 02, 03 et 04 closes.

## Critères d'acceptation

- [x] Tests de caractérisation identiques et verts sur MediatR (Task 2) puis sur les décorateurs.
- [x] Aucune référence à `MediatR` dans le code (`*.cs`, `*.csproj`) ni dans le `README.md` ; règle 5.A.7 active. Seules exceptions : les règles d'architecture qui nomment `MediatR` comme espace de noms interdit et leurs preuves (`Healthy.Shared/tests/Healthy.Shared.Testing/Architecture/`, `Healthy.Shared/tests/Healthy.Shared.ArchitectureTests/`, dont le faux type `MediatR.IMediator` de `Faulty/FakeMediatR.cs`, et les projets `Healthy.<S>/tests/Healthy.<S>.ArchitectureTests/` des 7 services, qui appliquent 5.A.1 et 5.A.7 ; précision du 25/11/2026, voir la note, Task 13, « Écarts »), et les documents de pilotage et de trace (`docs/`, `planning/`) qui en gardent l'historique ; aucun `PackageReference` MediatR. Le critère « `git grep MediatR` vide hors historique » du PLAN (chantier 4) est précisé en ce sens dans le PLAN.
- [x] `ICommandHandler<TCommand>` (arité 1) non résolvable ; tous les handlers résolus passent par la chaîne de décorateurs (D9).
- [ ] Tous les tests verts (nombre consigné et comparé à la référence de début d'itération). Unitaires (1230, 0 échec, 0 ignoré) et intégration (249/249) verts, décomptes comparés dans la note (« Etat constaté ») ; **non coché** : `Healthy.E2E` non vert (D18, reporté à l'itération 06) ; réserve acceptée à la clôture (25/11/2026).
- [ ] Parcours de bout en bout (Task 14) sans anomalie. Les 6 étapes sont OK et AN-01 est corrigée (D19) ; **non coché** : AN-02 à AN-08 subsistent, reportées à l'itération 06 (note, « Limites restantes ») ; réserve acceptée à la clôture (25/11/2026).

## Tests et validations

Voir Task 5, Step 4 ; Task 13, Step 3 ; Task 14.

## Risques

| Risque | Impact | Mitigation |
| --- | --- | --- |
| Décoration de génériques ouverts avec contraintes | Décorateur non appliqué en silence | Test d'ordre de la chaîne sur chaque type de commande (Task 3, Step 5 ; `DependencyInjectionTests` par service) |
| Handler à arité 1 injecté sous `ICommandHandler<X>` (contrôleur ou handler d'intégration) | Contrôleur (`[FromServices]`, D4) : échec de résolution à la première requête, pas au démarrage ; sans le test, erreur 500 en production. Handler d'intégration (injection par constructeur) : échec à `Build()` quand `ValidateOnBuild` est actif (Development), sinon à la réception du premier message | D9 : forme à arité 1 non enregistrée (test Task 3, Step 5) ; D15 : test de résolution des paramètres `[FromServices]` par service, sans Docker ; recherche `git grep` des injections à arité 1 dans la check-list |
| Dispatcher non constructible dans un service migré | Échec au démarrage ou en test d'API | D10 : `IPublisher` optionnel ; test sans `AddMediatR` (Task 4) |
| Différence subtile de comportement (logs, retry) | Régression invisible | Caractérisation **avant** (Task 2) |
| Règles d'architecture 5.A.5 / 5.A.6 vides dans les services migrés (nouvelles interfaces non déclarées) | Garde-fou inopérant pendant la migration | Interfaces `Cqrs` ajoutées à `CqrsConventions` dès la Task 3 (Step 6) ; contrôle de non-vacuité livré à l'itération 04 |
| Double publication d'un événement de domaine pendant la coexistence | Doublon d'outbox | Un handler est soit `IDomainEventHandler`, soit `INotificationHandler`, jamais les deux ; test dédié (Task 4) |
| Volume (≈ 150 fichiers) | Revue lourde | Points d'arrêt rapprochés ; relecteur en contexte vierge à chaque groupe ; un commit par service |

## Décision de sortie

Clôture quand MediatR a disparu, la règle d'architecture est active et le parcours de bout en bout est validé.

## Exécution proposée

- **Point d'arrêt 1 : tâches 1 et 2** (caractérisation : valider le comportement relevé).
- **Point d'arrêt 2 : tâches 3 et 4** (socle Shared).
- **Point d'arrêt 3 : tâche 5** (Billing pilote et mode opératoire).
- **Point d'arrêt 4 : tâches 6 à 8** (Patient, Staff, Inventory).
- **Point d'arrêt 5 : tâches 9 à 11** (MedicalRecords, Notification, Appointment).
- **Point d'arrêt 6 : tâches 12 à 14** (nettoyage, recette).

**Revue de code (D16, décision de l'utilisateur du 24/11/2026)** : à partir du point d'arrêt 4, les points d'arrêt 4 et 5 ne comportent plus de revue de code ; ils restent des points de validation et de commit (validations de la check-list exécutées, commit par service selon D8). Une **revue unique en contexte vierge** couvre l'ensemble des tâches 6 à 15 (la Task 15 ayant été ajoutée par D19) à la fin de l'itération, après la Task 14 et avant la clôture, sur le diff depuis `08cfbfa` (fin du groupe 3) ; corrections et contre-revue suivent la règle habituelle (deux tours au maximum).
