# Iteration 05 - Groupe 3 (tache 5) - Revue 1

**Base** : `dde404b` (rien n'est commité : `git diff dde404b` sur 33 fichiers suivis, dont 31 sous `Healthy.Billing/`, la note et le plan, plus le fichier non suivi `Healthy.Billing/tests/Healthy.Billing.Application.Tests/DomainEvents/Handlers/InvoiceDomainEventHandlersTests.cs`) · **Relecteur** : sous-agent relecteur · **Verdict** : Corrections requises

> Revue réalisée le 24/11/2026 sur la branche `iteration/05_replace_mediatr`.
>
> - **Périmètre** : plan `planning/iteration-05-remplacement-mediatr.md`, Task 5 (point d'arrêt 3), décisions D1 à D14, et Tasks 6 à 11 et 13, qui reprennent le mode opératoire ; `CLAUDE.md` (règle 5, conventions de tests, langue) ; note `docs/realisation/implementation-notes/iteration-05.md`, section « Task 5 » et son mode opératoire ; contrat `docs/events/catalogue-evenements.md` (§ Billing) et `README.md`.
> - **Code de référence relu** : `git show dde404b:` de `InvoicesController.cs`, des 5 handlers de commande et de requête, des 2 handlers d'événements de domaine et des 2 handlers d'intégration ; API Shared `Healthy.Shared/src/Healthy.Shared.Application/Cqrs/**` (vide dans `git diff dde404b --stat -- Healthy.Shared`, donc non modifiée) ; pour juger le mode opératoire : contrôleurs, `DependencyInjection.cs` et `DependencyInjectionTests.cs` de Notification, Appointment, MedicalRecords, Patient, Staff et Inventory.
> - **Numérotation** : suite des revues du groupe 2, points `REV-05-017` et suivants.

## Synthese

La Task 5 est réalisée et ses 5 Steps sont cochés dans le plan. `Healthy.Shared/` n'est pas modifié.

**Comportement inchangé.**

- `InvoicesController` : routes, verbes, `ProducesResponseType`, `[Authorize(Policy = Policies.RequireBillingStaff)]` et corps de réponse sont identiques à `dde404b`. Seuls changent la suppression du constructeur `IMediator`, l'ajout en premier paramètre d'un handler `[FromServices]` à arité 2 et le remplacement de `mediator.Send` par `handler.HandleAsync`.
- Handlers de commande et de requête : la logique est identique, seul le paramètre `request` est renommé `command` / `query`.
- Les 2 handlers d'événements de domaine écrivent toujours par `IOutboxWriter`, avec les mêmes clés de routage (`billing.invoice.created` / `.updated`), le même nom de type et la même charge utile, conforme au catalogue (§ Billing, lignes 182-194). Ils restent dans `DomainEvents.Handlers`.
- Les 2 handlers d'intégration envoient les mêmes commandes, avec la même idempotence (pré-contrôle, `Duplicate` comme succès) et la même conversion d'erreur (`IntegrationEventFailure`).
- `DependencyInjection.cs` : `AddValidatorsFromAssembly` + `AddCqrsHandlers`, sans `AddMediatR`.

**Tests.** Revus un par un dans `git diff dde404b -- Healthy.Billing/tests` :

- Les 17 tests du contrôleur gardent leurs assertions. Seuls changent le mock (un `Mock<I...Handler<,>>` par couple message / résultat) et le premier argument des actions.
- Les tests des handlers d'intégration et des handlers de commande / requête ne changent que par `Send`/`Handle` → `HandleAsync` ; les `Verify` et `Times` sont inchangés.
- Le test d'intégration de concurrence résout le handler au lieu d'`IMediator`.

Les 3 tests propres à MediatR de `DependencyInjectionTests` ont chacun un équivalent au moins aussi fort :

- « IMediator enregistré » → `...ThenRegistersCqrsHandlers` (descripteurs `ICommandHandler<,>` et `IQueryHandler<,>`) ;
- « handlers enregistrés » → le même test, plus la résolution effective de chaque handler ;
- « behaviors enregistrés » → les théories de chaîne, plus fortes : elles vérifient l'ordre, et pour chaque message.

Les théories énumèrent réellement par réflexion les commandes (`ICommand<>`, ce qui couvre aussi `ICommand : ICommand<Result>`, donc l'arité 1), les requêtes et les handlers d'événements de domaine. Elles parcourent la chaîne par résolution, non par les descripteurs.

**Mutation du relecteur** : ajout, après `AddCqrsHandlers`, d'un `AddScoped<ICommandHandler<DeleteInvoiceCommand, Result>, DeleteInvoiceCommandHandler>()` qui contourne le pipeline. Résultat : `GivenCommand_..._ThenChainIsLoggingValidationRetryHandler(commandName: "DeleteInvoiceCommand")` échoue, seul (1 échec sur 14). Le fichier a ensuite été restauré à l'octet près (SHA-1 `3c2824e4…` identique avant et après), et le projet repasse à 74 sur 74.

La justification du remplacement est écrite (`iteration-05.md:293`), mais la phrase d'en-tête « Aucun test supprimé » est inexacte (REV-05-020).

**Retrait de MediatR.**

- `git grep -n "MediatR" -- "Healthy.Billing/*" ":(exclude)Healthy.Billing/tests/Healthy.Billing.ArchitectureTests"` est vide, et aucun `PackageReference` MediatR ne subsiste dans Billing.
- `git diff dde404b -- Healthy.Billing/tests/Healthy.Billing.ArchitectureTests` est vide.
- Preuve 5.A.7 refaite par le relecteur : `Skip` retiré par remplacement binaire exact, puis exécution (7 réussis, 0 ignoré). Le fichier a été restauré depuis une copie (SHA-1 `5b1829bd…` identique) et recompilé en `--no-incremental` : 6 réussis, 1 ignoré. `git status` est propre sur ce projet.

**D9 / D14.** Aucune injection à arité 1 dans Billing. Les alias consignés (`iteration-05.md:319`) correspondent exactement à `git grep "= Healthy.Shared.Application.Common\."`, et le nom complet `IIntegrationEventHandler<T>` est utilisé aux 2 endroits concernés. L'application de D14 aux seuls fichiers qui importent `Cqrs` respecte l'esprit de la décision (éviter CS0104) mais pas sa lettre, et le plan n'est pas amendé (REV-05-019).

**Mode opératoire.** Il est précis et exact pour Patient, Staff, Inventory et MedicalRecords : le handler `PatientCreated` relève de l'étape 5, et `CreateMedicalRecordConcurrencyTests` / `MedicalRecordsScenario` de l'étape 9 et de la check-list. Il ne s'applique pas littéralement à Notification ni à Appointment, sur deux points :

- l'injection des commandes à arité 1 dans les contrôleurs n'est ni décrite ni gardée, alors que l'erreur ne se manifeste qu'à la requête (REV-05-017) ;
- le modèle de `DependencyInjectionTests` échoue sur un service sans événement de domaine, Notification n'a pas de `DependencyInjectionTests`, et Appointment a 4 tests MediatR, pas 3 (REV-05-018).

**Forme.**

- Les commentaires ajoutés (XML et `//`) sont en français ; code, logs et exceptions sont en anglais.
- Les handlers sont `sealed`, les tests nommés `GivenX_WhenY_ThenZ` comme l'existant.
- Les fins de ligne CRLF sont préservées dans les 33 fichiers comparés à `dde404b`, et le nouveau fichier est en CRLF.
- Les décomptes de la note sont exacts (voir tableau).

**Validations rejouées par le relecteur** (poste Windows, arbre de travail non commité) :

| Commande | Résultat |
| --- | --- |
| `dotnet test Healthy.Billing/Healthy.Billing.slnx --filter "Category!=Integration"` | Vert : **121 tests, 120 réussis, 1 ignoré (5.A.7), 0 échec** (Domain 8, Application 74, Infrastructure 15, Api 17, Architecture 7 dont 1 ignoré). Conforme à la note (`iteration-05.md:296-305`) |
| `dotnet build healthy.slnx` | Succès, 0 avertissement, 0 erreur |
| `git grep -n "MediatR" -- "Healthy.Billing/*" ":(exclude)Healthy.Billing/tests/Healthy.Billing.ArchitectureTests"` | Vide (code retour 1) ; le fichier non suivi ne contient pas non plus `MediatR` |
| `git diff dde404b -- Healthy.Billing/tests/Healthy.Billing.ArchitectureTests` | Vide |
| Preuve 5.A.7 temporaire (voir ci-dessus) | 7 sur 7 sans `Skip`, puis restauration exacte et 6 + 1 ignoré |
| Mutation de contournement du pipeline (voir ci-dessus) | 1 échec attendu, puis restauration exacte et 74 sur 74 |

Ni l'intégration sous WSL (44 sur 44 selon la note) ni les 8 autres solutions n'ont été rejouées : aucun de leurs fichiers ni de Shared n'est modifié depuis `dde404b`.

Deux points majeurs (REV-05-017, REV-05-018) portent sur le mode opératoire, référence des Tasks 6 à 11 ; ils sont à corriger avant la Task 6. Trois points mineurs complètent la revue (REV-05-019 à REV-05-021). Aucun point bloquant ; le code de Billing lui-même est conforme.

## Points

### REV-05-017 — Commandes à arité 1 dans les contrôleurs : forme d'injection non décrite, erreur visible seulement à la requête

**Gravite** : Majeur
**Emplacement** : `docs/realisation/implementation-notes/iteration-05.md:342` (mode opératoire, étape 8), `:351-358` (check-list) ; `planning/iteration-05-remplacement-mediatr.md:278` (risque « Handler à arité 1 injecté sous `ICommandHandler<X>` ») ; cas concernés : `Healthy.Appointment/src/Healthy.Appointment.Api/Controllers/AppointmentsController.cs:174`, `:201`, `:256`, `:279`, `:302`, `Healthy.Notification/src/Healthy.Notification.Api/Controllers/NotificationsController.cs:73`
**Reference** : D4, D9 ; plan Task 5 Step 5 (mode opératoire « fait référence pour les tâches 6 à 11 ») ; Tasks 10 et 11 (« `MarkNotificationAsRead` à arité 1 », « 5 handlers à arité 1 ») ; critère d'acceptation « tous les handlers résolus passent par la chaîne de décorateurs ».
**Constat** : l'étape 8 prescrit `[FromServices] ICommandHandler<Cmd, Result<Dto>>` sans traiter les commandes `ICommand` sans résultat. Seule l'étape 5, qui concerne les handlers d'intégration, mentionne `ICommandHandler<X, Result>`. Or 6 actions de contrôleur (5 dans Appointment, 1 dans Notification) envoient une commande à arité 1. Écrire `[FromServices] ICommandHandler<ConfirmAppointmentCommand> handler` compile, puisque l'interface existe et expose `HandleAsync`. Les tests unitaires de contrôleur, qui passent un mock, restent verts. La résolution n'échoue qu'**à la requête**, par une erreur 500 : avec D4, les paramètres `[FromServices]` sont résolus au model binding, ni au démarrage ni par `ValidateOnBuild`. Seuls les tests d'API d'intégration, exécutés sous WSL, le détecteraient, et seulement pour les actions effectivement appelées. La mitigation du plan (`:278` : « échec de résolution au démarrage ») est donc inexacte avec D4. La check-list ne contient aucune recherche de cette forme.
**Correction attendue** :
1. Étape 8 du mode opératoire : préciser que, pour une commande `ICommand` (arité 1), le contrôleur injecte `[FromServices] ICommandHandler<Cmd, Result> handler`, jamais `ICommandHandler<Cmd>`. Citer les 6 actions ci-dessus.
2. Ajouter à la check-list une recherche dont le résultat attendu est vide, par exemple `git grep -nE "I(Command|Query)Handler<[A-Za-z]+> [a-zA-Z]+[,)]" -- "Healthy.<S>/src/*Api*" "Healthy.<S>/src/*IntegrationEvents*"`.
3. Ajouter dans `Healthy.Billing.Api.Tests` (modèle à reprendre par service, étape 9) un test par réflexion. Il parcourt les actions des contrôleurs de l'assembly Api et vérifie que chaque paramètre `[FromServices]` est un `ICommandHandler<,>` ou un `IQueryHandler<,>` fermé à deux arguments. Ce test échoue sur une forme à arité 1, sans Docker.
4. Corriger le risque `:278` du plan : « échec de résolution à la première requête (D4), détecté par le test de réflexion des paramètres `[FromServices]` ».
**Verification** :
- L'étape 8 mentionne `ICommandHandler<Cmd, Result>`, et la check-list contient la recherche.
- Le nouveau test de Billing passe. Remplacer temporairement, dans `InvoicesController.Delete`, `ICommandHandler<DeleteInvoiceCommand, Result>` par un type à un argument (fichier de test jetable ou contrôleur factice de l'assembly de tests) le fait échouer, puis on restaure.
- `dotnet test Healthy.Billing/Healthy.Billing.slnx --filter "Category!=Integration"` est vert.
**Decision** : A corriger

**Correction** : Décision D15 : helper `Healthy.Shared.Testing/Api/FromServicesResolution.cs` (énumération par réflexion, non-vacuité) et ses 5 tests dans `Healthy.Shared.Web.Tests` ; test `FromServicesResolutionTests` dans `Healthy.Billing.Api.Tests` (conteneur construit comme dans `Program`, hôte non démarré, sans Docker). Mutation : action `Probe([FromServices] IFormatProvider)` ajoutée temporairement à `InvoicesController` : test rouge, puis contrôleur restauré (SHA-1 identique) ; la forme à arité 1 est prouvée par le test du helper (`DeleteInvoiceCommand` étant `ICommand<Result>`, `ICommandHandler<DeleteInvoiceCommand>` ne compile pas). Mode opératoire : étape 8 (forme `ICommandHandler<Cmd, Result>`, actions d'Appointment et de Notification), étape 9 (test D15), check-list (`git grep` des injections à arité 1 : forme `git grep -nE "I(Command|Query)Handler<[A-Za-z]+>[ )]" -- "Healthy.<S>/src/*"`, plus le test D15). Plan : D15 ajoutée et risque corrigé (erreur à la première requête, mitigation D15). Voir la note, « Corrections post-revue 1 (groupe 3) ».

### REV-05-018 — Le modèle de `DependencyInjectionTests` ne s'applique pas littéralement à Notification ni à Appointment

**Gravite** : Majeur
**Emplacement** : `docs/realisation/implementation-notes/iteration-05.md:347` (étape 9, « remplacer les 3 tests […] le projet Billing sert de modèle ») ; modèle `Healthy.Billing/tests/Healthy.Billing.Application.Tests/DependencyInjectionTests.cs:93`, `:137-151`, `:153-163` ; `Healthy.Notification/tests/Healthy.Notification.Application.Tests/` (aucun `DependencyInjectionTests.cs`) ; `Healthy.Appointment/tests/Healthy.Appointment.Application.Tests/DependencyInjectionTests.cs:111` ; `Healthy.Appointment/tests/Healthy.Appointment.Infrastructure.Tests/DependencyInjectionTests.cs:74`
**Reference** : plan Task 5 Step 5 et Tasks 6 à 11 (« appliquer à l'identique le mode opératoire ») ; Task 10 (« Pas d'événement de domaine ») ; Task 5 Step 3 (« `DependencyInjectionTests` sur la chaîne de décorateurs ») ; risque « Décoration de génériques ouverts avec contraintes → test d'ordre de la chaîne sur chaque type de commande (`DependencyInjectionTests` par service) » ; règle 5 de `CLAUDE.md`.
**Constat** : appliqué tel quel, le modèle produit trois écarts.
- **Notification** : le projet `Healthy.Notification.Application.Tests` n'a pas de `DependencyInjectionTests.cs`. Il n'y a donc rien à « remplacer », et l'étape 9 ne dit pas de créer le fichier : le service perdrait le contrôle de chaîne exigé par le risque du plan. Si le modèle Billing est recopié, `DomainEventHandlerTypes().ShouldNotBeEmpty()` (`:93`) échoue, puisque Notification n'a aucun événement de domaine. La théorie `[MemberData(nameof(DomainEventHandlerNames))]` (`:137-151`) échoue aussi : xUnit refuse une théorie sans données. Quant au test `..._ThenInvoiceCreatedAndUpdatedAreHandled` (`:153-163`), il est propre à Billing.
- **Appointment** : il y a **4** tests propres à MediatR, et non 3. Le quatrième, `GivenServiceCollection_WhenAddingApplicationServices_ThenPipelineBehaviorsAreInCorrectOrder` (`:111`), vérifie l'ordre des behaviors. L'étape 9 ne dit pas par quoi le remplacer (la théorie de chaîne par commande, qui est plus forte) ni que ce retrait doit être justifié dans la note (règle 5).
- **Appointment Infrastructure.Tests** : le commentaire `// Adds MediatR` (`:74`) ferait échouer le `git grep` de la check-list. L'étape 9 ne couvre que les tests Application, Api et intégration.
**Correction attendue** : compléter l'étape 9 du mode opératoire.
1. Si le service n'a pas de `DependencyInjectionTests`, le créer (Notification).
2. Si le service n'a aucun handler d'événement de domaine, retirer du modèle la partie « événements de domaine » : non-vacuité, théorie et test nominatif. La remplacer par une assertion explicite `DomainEventHandlerTypes().ShouldBeEmpty()` qui documente le cas.
3. Adapter le test nominatif des `IDomainEventHandler<>` à la liste du service.
4. Recenser **tous** les tests MediatR (`git grep -n "IMediator\|IPipelineBehavior\|IRequestHandler" -- "Healthy.<S>/tests/*"`), et non « les 3 ». Pour chacun, nommer dans la note son équivalent : Appointment `...PipelineBehaviorsAreInCorrectOrder` → théorie de chaîne.
5. Mentionner les commentaires des tests Infrastructure (Appointment `:74`).
Optionnellement, pour éviter ces adaptations, rendre le modèle Billing tolérant : non-vacuité limitée aux commandes et requêtes, théorie d'événements de domaine alimentée seulement si la liste n'est pas vide.
**Verification** : l'étape 9 de `iteration-05.md` traite les cas « pas de `DependencyInjectionTests` », « pas d'événement de domaine » et « plus de 3 tests MediatR ». Une copie à blanc du modèle dans `Healthy.Notification.Application.Tests`, suivant ces consignes, compile et passe, à vérifier à la Task 10 par le décompte consigné.
**Decision** : A corriger

**Correction** : Étape 9 du mode opératoire complétée : création d'un `DependencyInjectionTests` pour Notification, retrait de la partie « événements de domaine » (assertion `ShouldBeEmpty`, ni non-vacuité ni théorie) pour un service sans événement de domaine, recensement de tous les tests MediatR (Appointment : 4, dont `...PipelineBehaviorsAreInCorrectOrder` remplacé par les théories de chaîne, plus fortes), commentaire `// Adds MediatR` de `Appointment.Infrastructure.Tests`. Autres services vérifiés par `git grep` (Patient, Staff, Inventory, MedicalRecords : 3 tests MediatR, conforme au modèle ; tests Infrastructure sans MediatR et à appel unique de `AddApplicationServices`) ; tests de contrôleur de Notification avec `Mock<IMediator>` locaux ajoutés comme particularité.

### REV-05-019 — D14 appliquée aux seuls fichiers qui importent `Cqrs` : écart de lettre non reporté dans le plan, cas de Notification non décrit

**Gravite** : Mineur
**Emplacement** : `planning/iteration-05-remplacement-mediatr.md:78` (D14), `:161` (Task 5 Step 1) ; `docs/realisation/implementation-notes/iteration-05.md:318`, `:379` ; cas à venir : `Healthy.Notification/src/Healthy.Notification.Application/DependencyInjection.cs:5`, `:35-42`
**Reference** : D14 (« les fichiers de service migrés (Tasks 5 à 11) n'importent plus `Healthy.Shared.Application.Common` ») ; Task 13 (Modify, retrait de la convention D14) ; `CLAUDE.md` (« Si le code diverge, corriger d'abord le contrat » ; règle 4 : écart consigné).
**Constat** : 5 fichiers de Billing gardent `using Healthy.Shared.Application.Common;` : `Infrastructure/DependencyInjection.cs`, `BillingUnitOfWork.cs` et les 3 tests de handlers de commande. Ce choix est cohérent avec l'esprit de D14, puisque CS0104 ne survient que si un nom ambigu est utilisé dans un fichier qui importe les deux espaces. Il simplifie aussi la Task 13 : rien à reconvertir pour ces fichiers. L'écart est consigné dans la note (`:318`), mais D14 et la Task 5 Step 1 ne sont pas amendés : un implémenteur des Tasks 6 à 11 qui lit le plan appliquerait la lettre. Par ailleurs, le mode opératoire ne décrit pas le cas d'un fichier qui doit importer `Cqrs` tout en utilisant beaucoup de génériques de `Common`. C'est le cas de `Healthy.Notification.Application/DependencyInjection.cs` : il aura besoin de `Cqrs` pour `AddCqrsHandlers` et utilise 8 fois `IIntegrationEventHandler<>`, que la convention oblige alors à écrire en nom complet.
**Correction attendue** :
- Amender D14 (`:78`) et la Task 5 Step 1 (`:161`) : la convention vaut pour « les fichiers migrés qui importent `Healthy.Shared.Application.Cqrs` ». Les autres gardent `using Healthy.Shared.Application.Common;` et la Task 13 n'a rien à y changer.
- Ajouter à la « Convention D14 en pratique » l'exemple de `Notification.Application/DependencyInjection.cs`, avec 8 noms complets `Healthy.Shared.Application.Common.IIntegrationEventHandler<…>`. Si un autre choix est retenu, le soumettre à décision et le consigner.
**Verification** : `grep -n "importent .*Cqrs" planning/iteration-05-remplacement-mediatr.md` renvoie D14 amendée, et la note contient l'exemple Notification.
**Decision** : A corriger

**Correction** : Plan : D14 (tableau), Task 5 Step 1 et Task 13 (liste Modify) amendés (« les fichiers qui importent `Healthy.Shared.Application.Cqrs` ; les autres gardent `using Healthy.Shared.Application.Common;` »). Mode opératoire, « Convention D14 en pratique » : cas de `Notification.Application/DependencyInjection.cs` (8 noms complets, ou appel qualifié de `AddCqrsHandlers` sans import de `Cqrs`, forme recommandée, à confirmer en revue de la Task 10).

### REV-05-020 — Note : « Aucun test supprimé » contredit le remplacement de 3 tests, correspondance non détaillée

**Gravite** : Mineur
**Emplacement** : `docs/realisation/implementation-notes/iteration-05.md:288`, `:293`
**Reference** : règle 5 de `CLAUDE.md` (« aucun test existant n'est supprimé ni affaibli sans justification écrite ») ; règle 4 (écart consigné).
**Constat** : la note affirme « Aucun test supprimé ni affaibli » (`:288`), puis indique que 3 tests sont « remplacés par `...ThenRegistersCqrsHandlers` » (`:293`). Trois méthodes de test sont bien supprimées. La justification existe, mais sans correspondance un à un ni argument de force. Les équivalents sont réels (voir Synthèse), mais la note ne permet pas de le vérifier sans relire le diff. Elle servira aussi de modèle à Appointment (4 tests, REV-05-018).
**Correction attendue** :
- Reformuler `:288` : « Aucun test affaibli ; 3 tests propres à MediatR supprimés et remplacés, voir ci-dessous ».
- Donner la correspondance :
  - `...ThenRegistersMediatR` → `...ThenRegistersCqrsHandlers` (descripteurs `ICommandHandler<,>` / `IQueryHandler<,>`) ;
  - `...ThenRegistersPipelineBehaviors` → théories `GivenCommand_..._ThenChainIsLoggingValidationRetryHandler` et `GivenQuery_..._ThenChainIsLoggingValidationHandlerWithoutRetry` (ordre et présence par message, plus forts) ;
  - `...ThenRegistersHandlers` → `...ThenRegistersCqrsHandlers` + résolution par les théories.
**Verification** : la section Task 5 de la note contient les 3 correspondances, et `:288` ne dit plus « Aucun test supprimé ».
**Decision** : A corriger

**Correction** : Note, section Task 5 : « Aucun test supprimé » remplacé par « Aucun test affaibli ; 3 tests propres à MediatR supprimés et remplacés » ; tableau de correspondance : `...ThenRegistersMediatR` vers `...ThenRegistersCqrsHandlers`, `...ThenRegistersPipelineBehaviors` vers les théories de chaîne (ordre et présence par message, plus fortes), `...ThenRegistersHandlers` vers `...ThenRegistersCqrsHandlers` et la résolution par les théories, avec la justification de chacune (règle 5 de `CLAUDE.md`).

### REV-05-021 — Tests des handlers d'événements de domaine : la charge utile n'est vérifiée que par le numéro de facture

**Gravite** : Mineur
**Emplacement** : `Healthy.Billing/tests/Healthy.Billing.Application.Tests/DomainEvents/Handlers/InvoiceDomainEventHandlersTests.cs:32`, `:50` ; `docs/realisation/implementation-notes/iteration-05.md:294`
**Reference** : contrat `docs/events/catalogue-evenements.md:182-194` (structure de `InvoiceCreatedIntegrationEvent` / `InvoiceUpdatedIntegrationEvent`) ; convention outbox de `CLAUDE.md`.
**Constat** : ces 2 tests, ajoutés hors du plan, sont utiles et figent la clé de routage et le nom de type par des littéraux. La charge utile, elle, n'est contrôlée que par `json.Contains("INV-2026-00001")` : un champ du catalogue omis, renommé ou mal mappé (`Status`, `Amount`, `Currency`, `PatientId`, etc.) laisserait le test vert. La note (`:294`) annonce pourtant que la « charge utile » est vérifiée.
**Correction attendue** : capturer la charge utile (`Callback` ou `It.Is<string>` avec désérialisation) et la désérialiser en `InvoiceCreatedIntegrationEvent` / `InvoiceUpdatedIntegrationEvent` avec `IntegrationEventJson.Options`. Comparer ensuite chaque champ du catalogue aux valeurs de l'événement de domaine : `InvoiceId`, `PatientId`, `InvoiceNumber`, `Status` en texte, `Amount`, `Currency`, `IssueDate`, `DueDate`, `Description`. À défaut, corriger la note pour ne pas prétendre davantage que ce qui est vérifié.
**Verification** : une mutation temporaire (par exemple `Currency = domainEvent.Description` dans `InvoiceCreatedEventHandler`) fait échouer le test, puis on restaure. `dotnet test Healthy.Billing/Healthy.Billing.slnx --filter "Category!=Integration"` est vert.
**Decision** : A corriger

**Correction** : `InvoiceDomainEventHandlersTests` : la charge utile est capturée, désérialisée par `IntegrationEventJson.Options` et comparée champ par champ aux 9 champs du catalogue et à `OccurredOn` (`Status` en texte), les noms JSON du catalogue sont contrôlés, et un cas à champs facultatifs nuls est ajouté (2 tests deviennent 3). Mutation : `Currency = domainEvent.Description ?? ""` dans `InvoiceCreatedEventHandler` : test de création rouge (seul échec), puis handler restauré (SHA-1 identique).

## Points verifies sans remarque

- **Plan** : Task 5 Steps 1 à 5 réalisés et cochés (`planning/...:159-193`). Tableau d'avancement et tableau des tâches de la note mis à jour.
- **API Shared non modifiée** : `git diff dde404b --stat -- Healthy.Shared` est vide. `ICommand : ICommand<Result>` et `ICommandHandler<TCommand> : ICommandHandler<TCommand, Result>` sont conformes à D1 et D9.
- **Contrôleur** : routes `api/[controller]` et `api/v{version:apiVersion}/[controller]`, verbes, `ProducesResponseType`, politique d'autorisation, `CreatedAtAction` et `NoContent` sont inchangés par rapport à `git show dde404b:...InvoicesController.cs`. Le handler est en premier paramètre, obligatoire avant les paramètres optionnels de `GetList`. Les types injectés sont tous à arité 2 (D4, D9).
- **Handlers** : `sealed`, `HandleAsync`, logique identique (pré-contrôles D6/D9 de `CreateInvoiceCommandHandler` conservés, gestion de `UniqueConstraintViolationException` inchangée).
- **Événements de domaine** : `IDomainEventHandler<InvoiceCreatedEvent>` / `<InvoiceUpdatedEvent>` dans `DomainEvents.Handlers`, écriture par `IOutboxWriter` (jamais `IMessagePublisher`), charge utile identique à `dde404b` et conforme au catalogue.
- **Handlers d'intégration** : `ICommandHandler<CreateInvoiceCommand, Result<InvoiceResponse>>` et `ICommandHandler<UpdateInvoiceCommand, Result<InvoiceResponse>>` injectés. Commandes, idempotence et conversion `IntegrationEventFailure` sont identiques. Le brouillon reste en `USD`, valeur antérieure et hors du périmètre de cette tâche.
- **Packages** : `PackageReference` MediatR retiré des `.csproj` Application et Infrastructure de Billing. `README.md` de Billing réécrit (le `git grep` est vide).
- **`DependencyInjectionTests`** :
  - non-vacuité ;
  - énumération par réflexion ;
  - chaîne Logging → Validation → Retry → handler pour chaque commande, et Logging → Validation → handler pour chaque requête, par résolution dans une portée avec `ValidateScopes` ;
  - D12 (double appel) ;
  - handlers d'événements de domaine résolus une seule fois.
  La mutation du relecteur est détectée.
- **Tests d'intégration** : `CreateInvoiceConcurrencyTests` garde ses assertions. Le commentaire de `BillingScenario` est mis à jour en français.
- **Règle 5.A.7** : `Skip` intact (diff vide) ; preuve temporaire verte et restauration exacte vérifiées par le relecteur.
- **Alias D14** : la liste de la note (`:319`) est exacte et complète pour Billing, ce qui permet la reconversion en Task 13.
- **Langue et forme** : commentaires ajoutés en français, code, logs et exceptions en anglais, nommage `GivenX_WhenY_ThenZ` conforme à l'existant, CRLF préservé.
- **Décomptes** : Billing 111 → 121 (Application 64 → 74, soit 11 tests ajoutés et 3 retirés dans `DependencyInjectionTests`, plus 2 tests d'événements de domaine) ; autres projets Billing inchangés. Conformes à l'exécution du relecteur.
- **Mode opératoire, parties exactes** : inventaire, étapes 2 à 7 et 10, pièges (`[FromServices]` avant les paramètres optionnels, `NullLogger<>`, vérification par résolution, CRLF), check-list et procédure WSL. Le renommage `request` → `command` / `query` ne crée aucune collision dans les handlers de commande et de requête des autres services (recherche de `var query` / `var command` : seule occurrence dans un handler d'intégration, hors du champ de l'étape 3).
