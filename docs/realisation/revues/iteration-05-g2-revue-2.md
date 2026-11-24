# Iteration 05 - Groupe 2 (taches 3 a 4) - Revue 2

**Base** : `1cfe924` (rien n'est commité : `git diff 1cfe924` sur 9 fichiers suivis, plus les fichiers non suivis `Healthy.Shared/src/Healthy.Shared.Application/Cqrs/`, `Healthy.Shared/tests/Healthy.Shared.Application.Tests/Characterization/DecoratorPipelineCharacterizationTests.cs`, `Healthy.Shared/tests/Healthy.Shared.Application.Tests/Cqrs/CqrsServiceCollectionExtensionsTests.cs` et la revue 1) · **Relecteur** : sous-agent relecteur · **Verdict** : Corrections requises

> Contre-revue réalisée le 24/11/2026 sur la branche `iteration/05_replace_mediatr`.
>
> - **Périmètre** : vérification des corrections de REV-05-011 à REV-05-014 (revue `iteration-05-g2-revue-1.md`), de la cohérence de D13 et D14 dans le plan et la note, et recherche de régressions introduites par ces corrections.
> - **Arbitrages non rouverts** : D13, D14, durée de vie scoped (REV-05-014), garde « aucun gestionnaire » seulement (un assembly sans requête est accepté).
> - **Numérotation** : suite de la revue 1, à partir de `REV-05-015`.

## Synthese

Les quatre points de la revue 1 sont corrigés sur le fond (voir « Points du tour 1 vérifiés corrigés »).

- **D13.** La contrainte est portée par les quatre interfaces et les cinq décorateurs. Une sonde du relecteur (projet jetable dans le répertoire temporaire, supprimé ensuite) confirme qu'un `record IntCmd : ICommand<int>` ne compile plus (`error CS0315`).
- **Garde REV-05-013.** Elle compare le nombre de descripteurs CQRS avant et après le scan, ce qui l'empêche de se déclencher à tort : un appel légitime ajoute toujours au moins un descripteur, et le second appel est intercepté plus tôt par D12. Elle s'exécute avant l'enregistrement du témoin et des décorateurs, et le test vérifie que la collection reste vide.
- **Test des descripteurs (REV-05-014).** Le filtre `ServiceType.Name != "CqrsHandlersMarker"` repose sur une chaîne. Il échoue toutefois de manière sûre : si le témoin est renommé, son descripteur, non générique, fait échouer le `ShouldAllBe` au lieu de passer en silence. Le test inclut aussi les descripteurs à clé créés par Scrutor 7 pour les gestionnaires décorés, qui sont scoped et de même `ServiceType` (constaté par sonde).
- **Non-régression.** La classe de base `PipelineCharacterizationTests.cs` et `MediatRPipelineCharacterizationTests.cs` ne sont pas modifiés depuis `1cfe924`. `ArchitectureRulesTests.cs` et `FaultyTypes.cs` ne comportent que des ajouts : aucun cas supprimé, et les types fautifs réécrits en `Result<int>` gardent leurs assertions. Aucun fichier de `Healthy.<Service>/` n'est modifié.

Deux points mineurs restent :

- le test d'acceptation d'un assembly sans requête annonce une décoration qu'il ne vérifie pas (REV-05-015) ;
- la ligne Modify de la Task 13 relative à D14 n'est pas conditionnée à la décision du Step 2, ce que demandait la correction de REV-05-012 (REV-05-016).

Aucun point bloquant ni majeur. Ces deux points ne bloquent pas le démarrage de la Task 5.

**Validations rejouées par le relecteur** (poste Windows, arbre de travail non commité) :

| Commande | Résultat |
| --- | --- |
| `dotnet test Healthy.Shared/Healthy.Shared.slnx --filter "Category!=Integration"` | Vert : **334 tests, 333 réussis, 1 ignoré (5.A.7), 0 échec** (Domain 51, Application 87, Web 14, Architecture 45 dont 1 ignoré, Infrastructure 137). Conforme à l'attendu et à la note |
| `dotnet build healthy.slnx` | Succès, 0 avertissement, 0 erreur |
| `dotnet test Healthy.Appointment/Healthy.Appointment.slnx --filter "Category!=Integration"` | Vert : **216 tests, 215 réussis, 1 ignoré** (Domain 68, Application 84, Infrastructure 33, Api 24, Architecture 7 dont 1 ignoré). Identique à la référence |
| Sonde D13 : `ICommand<int>` | Erreur de compilation CS0315, comme attendu |
| Sonde de descripteurs Scrutor après `AddCqrsHandlers` (une commande) | Descripteur non keyé : `ImplementationType` nul et `ImplementationFactory` non nulle (décoré) ; trois descripteurs keyés `…+Decorated`, tous scoped |

Tests d'intégration non rejoués : ni le dispatcher ni les services ne sont modifiés par les corrections, et Docker n'est disponible que sous WSL.

## Points

### REV-05-015 — Le test « commandes sans requête » ne vérifie pas la décoration annoncée par son nom

**Gravite** : Mineur
**Emplacement** : `Healthy.Shared/tests/Healthy.Shared.Application.Tests/Cqrs/CqrsServiceCollectionExtensionsTests.cs:150-160` ; `docs/realisation/implementation-notes/iteration-05.md:249`
**Reference** : REV-05-013 (correction : « un assembly sans requête reste accepté ») ; `CLAUDE.md`, Conventions (nommage `Given_When_Then`) ; risque du plan « Décoration de génériques ouverts avec contraintes → décorateur non appliqué en silence ».
**Constat** : le test s'intitule `Given_AssemblyWithCommandsButNoQuery_When_AddingCqrsHandlers_Then_IsAcceptedAndCommandsAreDecorated`, mais il ne vérifie que deux choses : la présence d'un descripteur `ICommandHandler<,>` et l'absence de descripteur `IQueryHandler<,>` (`:156-159`). Le descripteur `ICommandHandler<,>` existe dès le scan, avant toute décoration. Le test resterait donc vert si les `TryDecorate` des commandes étaient retirés ou ne s'appliquaient plus à cet assembly. La note (`:249`) reprend ce nom et laisse croire que la décoration est prouvée dans ce cas. La sonde du relecteur montre qu'un gestionnaire décoré se distingue sans ambiguïté : son descripteur non keyé a un `ImplementationType` nul et une `ImplementationFactory` non nulle, et il existe trois descripteurs keyés (un par décorateur).
**Correction attendue** : ajouter au test une assertion de décoration, par exemple sur le descripteur non keyé `ICommandHandler<DynamicCommand, Result>` : `d.ImplementationType.ShouldBeNull()` et `d.ImplementationFactory.ShouldNotBeNull()`. On peut aussi vérifier `services.Count(d => d.IsKeyedService && d.ServiceType == thatInterface).ShouldBe(3)`. Si la décoration ne doit pas être vérifiée ici, il faut plutôt renommer le test (`..._Then_IsAcceptedAndCommandHandlersAreRegistered`) et mettre à jour la ligne REV-05-013 de la note.
**Verification** : neutraliser temporairement les trois `TryDecorate(typeof(ICommandHandler<,>), …)` de `CqrsServiceCollectionExtensions.cs:61-63` : le test échoue ; les restaurer : il passe. Ou bien `grep -n "IsAcceptedAndCommandsAreDecorated" Healthy.Shared docs -r` ne renvoie plus rien, en cas de renommage. `dotnet test Healthy.Shared/tests/Healthy.Shared.Application.Tests --filter "FullyQualifiedName~CqrsServiceCollectionExtensionsTests"` est vert.
**Decision** : A corriger

**Correction** : Le test résout le gestionnaire de l'assembly dynamique et vérifie la chaîne `Logging → Validation → Retry → DynamicCommandHandler`. Mutation : les trois `TryDecorate` des commandes mis en commentaire, le test échoue ; fichier restauré à l'identique (`cmp`). Corrigé par l'orchestrateur, sans troisième tour, sur décision de l'utilisateur.

### REV-05-016 — Retrait de D14 en Task 13 non conditionné à la décision du Step 2

**Gravite** : Mineur
**Emplacement** : `planning/iteration-05-remplacement-mediatr.md:221` (liste Modify de la Task 13), `:230` (Task 13 Step 2), `:78` (D14, dernière phrase)
**Reference** : REV-05-012, correction attendue (« la liste Modify de la Task 13 mentionne le retrait des qualifications ou alias dans les fichiers des services, **selon la décision du Step 2** ») ; D14 ; `CLAUDE.md`, « Façon de travailler » 4.
**Constat** : la ligne ajoutée indique seulement que les alias et noms complets « redeviennent `using Healthy.Shared.Application.Common;` ». Or le Step 2 de la même tâche (`:230`) laisse ouverte l'alternative « garder l'espace de noms `Cqrs` ou déplacer les abstractions dans `Common` », et le résultat diffère selon le cas :
- **`Cqrs` conservé** : les fichiers gardent `using Healthy.Shared.Application.Cqrs;` à côté de `using Healthy.Shared.Application.Common;`, sans ambiguïté une fois les anciennes interfaces supprimées ;
- **abstractions déplacées dans `Common`** : il faut en plus retirer `using Healthy.Shared.Application.Cqrs;` de tous les fichiers migrés, ainsi que l'alias `SharedCqrs` des fichiers de test de Shared (`CharacterizationTypes.cs`, `FaultyTypes.cs`, `CqrsConventions.cs`).

Ni la ligne `:221` ni D14 (`:78`) ne font ce lien, alors que la correction le demandait explicitement. Il n'y a pas de risque silencieux, puisque l'oubli se voit à la compilation, mais l'ordre des opérations de la Task 13 reste implicite.
**Correction attendue** : compléter la ligne `:221`, par exemple : « … redeviennent `using Healthy.Shared.Application.Common;`, après la décision du Step 2 : si les abstractions restent dans `Cqrs`, le `using …Cqrs;` est conservé ; si elles sont déplacées dans `Common`, le `using …Cqrs;` et les alias `SharedCqrs` des tests de Shared sont aussi retirés ». Ajouter un renvoi au Step 2 dans la dernière phrase de D14 (`:78`).
**Verification** : `grep -n "Step 2" planning/iteration-05-remplacement-mediatr.md` renvoie une mention dans la ligne Modify « retrait de la convention D14 » (et dans D14).
**Decision** : A corriger

**Correction** : Plan : D14 renvoie à la Task 13 Step 2 ; la ligne Modify « retrait de la convention D14 » est à faire après la décision du Step 2, avec les deux cas (déplacement dans `Common` : retrait des `using ...Cqrs;` des services et des alias `SharedCqrs` de Shared ; `Cqrs` gardé : coexistence des deux `using`) ; le Step 2 rappelle qu'il précède ce retrait. Corrigé par l'orchestrateur, sans troisième tour, sur décision de l'utilisateur.

## Points du tour 1 vérifiés corrigés

- **REV-05-011 (D13)** : la contrainte `where TResult : Result` est en place sur toutes les interfaces et tous les décorateurs concernés :
  - `Cqrs/ICommand.cs:9-10`, `Cqrs/IQuery.cs:9-10`, `Cqrs/ICommandHandler.cs:9-11` et `Cqrs/IQueryHandler.cs:8-10` ;
  - `Decorators/LoggingCommandHandlerDecorator.cs:20`, `LoggingQueryHandlerDecorator.cs:20`, `RetryCommandHandlerDecorator.cs:17`, `ValidationCommandHandlerDecorator.cs:17` et `ValidationQueryHandlerDecorator.cs:17`.

  `ICommand<int>` ne compile plus (CS0315, sonde). Les types fautifs ont été réécrits en `Result<int>` (`FaultyTypes.cs:325`, `:334-337`), et les tests 5.A.5 et 5.A.6 associés sont inchangés et verts. Le test `Given_InvalidValueCommand_When_HandledThroughDecorators_Then_ValidationFailureIsReturnedAsTypedResult` a été ajouté (`CqrsServiceCollectionExtensionsTests.cs:190-202`). La phrase sur Scrutor est corrigée dans la note (`iteration-05.md:183`), avec la réserve « ignore en silence ». D13 figure dans le tableau du plan (`:77`) et dans la note (`:29`, `:256`).
- **REV-05-012 (D14)** : la convention est consignée dans le plan (`:78`), dans la Task 5 Step 1 (`:161`), dans le mode opératoire des Tasks 6 à 11 (`:194`) et dans la liste Modify de la Task 13 (`:221`) ; elle figure aussi dans la note (`:30`, `:248`, `:257`). Les exemples cités existent bien dans `Common` (`IUnitOfWork.cs`, `IIntegrationEventHandler.cs`), et aucun code de service n'est modifié. Le seul reste, le conditionnement au Step 2, fait l'objet de REV-05-016.
- **REV-05-013** : la garde est en place à `CqrsServiceCollectionExtensions.cs:43`, `:52-56`, avec un message en anglais qui cite l'assembly. Elle s'exécute avant le témoin D12 (`:58`) et les décorateurs. Le XML `<exception>` est mis à jour (`:27-31`). Tests : collection restée vide (`CqrsServiceCollectionExtensionsTests.cs:138-148`), assembly sans requête accepté (`:150-160`, voir REV-05-015). La garde ne peut pas se déclencher à tort : elle compare les décomptes avant et après le scan, et un assembly qui ne contient que des gestionnaires d'événements de domaine est accepté, conformément à l'arbitrage.
- **REV-05-014** : la durée de vie scoped est conservée, et l'écart avec le transient de MediatR est consigné et justifié (`iteration-05.md:174`, `:250`). Le test `Given_AddCqrsHandlers_When_Scanning_Then_HandlersAreRegisteredOnlyUnderCqrsInterfacesAsScoped` (`CqrsServiceCollectionExtensionsTests.cs:162-188`) couvre :
  - la durée de vie scoped de tous les descripteurs, y compris les descripteurs keyés de Scrutor ;
  - leurs `ServiceType`, limités aux seules interfaces `Cqrs` fermées (ce qui exclut les interfaces `Common` et MediatR des types de caractérisation) ;
  - la présence des cinq interfaces attendues, et l'absence du type concret et de la forme à arité 1.

## Points verifies sans remarque

- **Classe de base de caractérisation** : `git diff 1cfe924 -- …/PipelineCharacterizationTests.cs …/MediatRPipelineCharacterizationTests.cs` est vide. `DecoratorPipelineCharacterizationTests` est inchangé dans son principe : résolution sous l'arité 2 et assertions D11 précédées de `PipelineLogs.Count.ShouldBe(2)`.
- **Tests existants (règle 5 de `CLAUDE.md`)** : `ArchitectureRulesTests.cs` (+3 tests) et `FaultyTypes.cs` (+1 espace de noms, +1 type) ne contiennent que des ajouts par rapport à `1cfe924`. Les 6 tests historiques de `DomainEventDispatcherTests` sont conservés. Application.Tests passe de 83 à 87 (+4, conforme à la note).
- **Cohérence plan / note pour D13** : le tableau du plan, la Task 3 Step 2 (contrainte sur le décorateur, vérification préalable des 7 services, toujours valide) et la note (décisions, section Scrutor, corrections) concordent. D13 et D14 apparaissent deux fois dans la note (tableau initial et section « Corrections post-revue 1 (groupe 2) ») : c'est une duplication sans contradiction.
- **Cohérence D14** : D14 s'applique aux fichiers de service migrés. Les fichiers de test de Shared (`CharacterizationTypes.cs`, `FaultyTypes.cs`, `CqrsConventions.cs`), qui importent `Common` et un alias `SharedCqrs`, n'en relèvent pas et compilent.
- **Périmètre** : `git status` ne montre aucun fichier modifié sous `Healthy.<Service>/` hors Shared. MediatR et les interfaces `Common` sont toujours présents (coexistence).
- **Conventions** : XML en français, message d'exception en anglais, types de test `sealed`, nommage `Given_When_Then` des nouveaux tests.
- **Note** : décomptes exacts (Shared 334 dont 1 ignoré ; Appointment 216 ; build vert). Le décompte « (6 tests) » de la section Step 5 (`iteration-05.md:193`) décrit l'état avant la revue, et la section « Corrections post-revue 1 (groupe 2) » le complète (+4).
