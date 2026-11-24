# Iteration 05 - Groupe 3 (tache 5) - Revue 2

**Base** : `dde404b` (rien n'est commité : `git diff dde404b` sur 34 fichiers suivis, plus les fichiers non suivis `Healthy.Billing/tests/Healthy.Billing.Api.Tests/Controllers/FromServicesResolutionTests.cs`, `Healthy.Billing/tests/Healthy.Billing.Application.Tests/DomainEvents/Handlers/InvoiceDomainEventHandlersTests.cs`, `Healthy.Shared/tests/Healthy.Shared.Testing/Api/FromServicesResolution.cs`, `Healthy.Shared/tests/Healthy.Shared.Web.Tests/Testing/FromServicesResolutionTests.cs`) · **Relecteur** : sous-agent relecteur · **Verdict** : Corrections requises (3 points mineurs, aucun bloquant ni majeur)

> Contre-revue réalisée le 24/11/2026 sur la branche `iteration/05_replace_mediatr`.
>
> - **Périmètre** : vérification des corrections de REV-05-017 à REV-05-021 (revue `iteration-05-g3-revue-1.md`) ; décision D15 (helper `Healthy.Shared.Testing/Api/FromServicesResolution.cs`, ses tests, test de Billing) ; D14 amendée ; cohérence du plan (tableau D15, risque, Task 5 Files / Step 3, Tasks 6 à 11) et de la note (section Task 5, mode opératoire, « Corrections post-revue 1 (groupe 3) ») ; recherche de régressions.
> - **Arbitrages non rouverts** : D15 et l'emplacement du helper ; D14 amendée ; la forme (b) de `Notification.Application/DependencyInjection.cs`, laissée à la revue de la Task 10 (vérifiée seulement comme exacte et compatible avec D14, voir « Points verifies sans remarque »).
> - **Numérotation** : suite de la revue 1, points `REV-05-022` et suivants.

## Synthese

Les 5 points de la revue 1 sont corrigés (voir « Points du tour 1 vérifiés corrigés »). La seule modification de `Healthy.Shared/` est celle autorisée par D15 : le helper, ses 5 tests et la `ProjectReference` de `Healthy.Shared.Web.Tests.csproj` vers `Healthy.Shared.Testing` (`git diff dde404b --stat -- Healthy.Shared` ne montre que ce `.csproj`, le reste est non suivi). Le code de production de Billing est identique à celui de la revue 1.

**D15, examen du helper.**

- Énumération : contrôleurs concrets dérivés de `ControllerBase`, méthodes `Public | Instance` (donc héritées comprises, asynchrones comprises puisque seul le type de retour diffère), hors accesseurs, hors méthodes déclarées par `ControllerBase` / `object`, hors `[NonAction]` (`FromServicesResolution.cs:67-73`). Échec explicite, avec contrôleur, action, type et nom du paramètre, pour un service non enregistré ou dont la résolution lève (`:47-56`) ; non-vacuité (`:61-62`).
- Pas de faux positif pour un type que le framework fournit : la résolution se fait dans le conteneur réel de l'API (`ILogger<>`, `IOptions<>`, etc. y sont enregistrés), et le contrôle positif du relecteur (ci-dessous) passe.
- **Faux positif** en revanche pour un paramètre `[FromServices]` optionnel, qu'ASP.NET Core accepte (REV-05-022, prouvé par mutation). L'héritage d'actions fonctionne par construction mais n'est couvert par aucun test du helper (même point).

**D15, test de Billing.** Il reconstruit le conteneur avec exactement les 4 appels de `Program.cs:8-11` (`FromServicesResolutionTests.cs:32-35`), en environnement Development et sans démarrer l'hôte. Ce n'est pas `Program` lui-même : la `WebApplicationFactory` de Billing (`ApiFactoryBase`) migre la base et démarre le consommateur, donc exige Docker, ce qui justifie le recours à la forme « à défaut » de D15, mais ce motif n'est écrit nulle part. L'environnement Development active `ValidateOnBuild` : le test garde donc aussi les injections par constructeur des handlers d'intégration (prouvé par mutation), ce que ni le plan ni la note ne disent, et la ligne de risque du plan décrit mal ce cas (REV-05-023).

**Mutations du relecteur** (toutes restaurées, voir le tableau des validations) :

1. **Forme à arité 1 réelle.** Aucune commande `ICommand` (arité 1) n'existe dans Billing ni dans un assembly référencé par `Healthy.Billing.Api` (`DeleteInvoiceCommand` est `ICommand<Result>`). Le relecteur a donc ajouté temporairement à `DeleteInvoiceCommand.cs` une commande `ProbeCommand : ICommand` et un handler `ProbeCommandHandler : ICommandHandler<ProbeCommand>` (enregistré par `AddCqrsHandlers` sous la forme à arité 2), et à `InvoicesController` une action `Probe([FromServices] ICommandHandler<ProbeCommand> handler, ...)`. Résultat : **rouge**, seul échec (17 sur 18), message `InvoicesController.Probe(ICommandHandler`1 handler): service Healthy.Shared.Application.Cqrs.ICommandHandler`1[...ProbeCommand] is not registered.`
2. **Contrôle positif.** Même mutation avec `[FromServices] ICommandHandler<ProbeCommand, Result>` : **vert**, 18 sur 18. Le helper résout la chaîne décorée sans faux positif.
3. **Paramètre optionnel.** Action `Probe([FromServices] IFormatProvider? provider = null)` : **rouge** (`service System.IFormatProvider is not registered`), alors qu'ASP.NET Core lie ce paramètre à `null` sans erreur (REV-05-022).
4. **Constructeur d'un handler d'intégration.** Paramètre `IFormatProvider probe` ajouté au constructeur primaire de `AppointmentCancelledIntegrationEventHandler` : **rouge** dès `builder.Build()` (`AggregateException : Some services are not able to be constructed ... Unable to resolve service for type 'System.IFormatProvider' while attempting to activate 'Healthy.Billing.Application.IntegrationEvents.AppointmentCancelledIntegrationEventHandler'`), effet de `ValidateOnBuild` en Development (REV-05-023).

**Plan et note.** Le tableau D15 (`planning/iteration-05-remplacement-mediatr.md:79`), la Task 5 (Files `:158`, Step 3 `:172`, Steps cochés), le paragraphe des Tasks 6 à 11 (`:196`), D14 et la Task 13 sont cohérents entre eux et avec le code. La note contient la correspondance des 3 tests supprimés (`iteration-05.md:301-305`), les particularités de Notification et d'Appointment (`:358-359`) et le test D15 (`:361`, `:371`, `:376`, `:407-409`). Un écart : la ligne de correction de REV-05-018 annonce une particularité « contrôleur de Notification » absente du mode opératoire (REV-05-024).

**Régressions.** Aucune : Billing 123 (122 réussis, 1 ignoré), `Healthy.Shared.Web.Tests` 19 sur 19, compilation sans avertissement. La recherche de la check-list `git grep -nE "I(Command|Query)Handler<[A-Za-z]+>[ )]"` ne donne aucun faux positif sur les déclarations de handlers à arité 1 existantes d'Appointment et de Notification (elles se terminent en fin de ligne) et attrape bien la forme d'injection `ICommandHandler<X> handler`.

**Validations rejouées par le relecteur** (poste Windows, arbre de travail non commité) :

| Commande | Résultat |
| --- | --- |
| `dotnet test Healthy.Billing/Healthy.Billing.slnx --filter "Category!=Integration"` | Vert : **123 tests, 122 réussis, 1 ignoré (5.A.7), 0 échec** (Domain 8, Application 75, Infrastructure 15, Api 18, Architecture 7 dont 1 ignoré). Conforme à la note (`iteration-05.md:307-314`, `:319`, `:427`) |
| `dotnet test Healthy.Shared/tests/Healthy.Shared.Web.Tests` | Vert : **19 sur 19** (14 + 5 tests du helper) |
| Mutations 1 à 4 ci-dessus (`dotnet test Healthy.Billing/tests/Healthy.Billing.Api.Tests`) | 1 : rouge attendu ; 2 : vert ; 3 : rouge (faux positif) ; 4 : rouge (garde par `ValidateOnBuild`) |
| Restauration | `InvoicesController.cs` (SHA-1 `2afbc5b6…`), `DeleteInvoiceCommand.cs` (`77543351…`) et `AppointmentCancelledIntegrationEventHandler.cs` recopiés depuis des sauvegardes, SHA-1 identiques avant et après ; `git status` identique à l'état initial |
| `dotnet build Healthy.Billing/Healthy.Billing.slnx --no-incremental` puis `dotnet test ... --no-build --filter "Category!=Integration"` | 0 avertissement, 0 erreur ; 123 tests, 0 échec |

Non rejoués : `dotnet build healthy.slnx` et les 8 autres solutions (constatés verts par l'orchestrateur, 1157 tests ; seul `Healthy.Shared.Web.Tests` change hors de Billing, et il a été rejoué), intégration sous WSL (code de production de Billing inchangé depuis la revue 1).

## Points

### REV-05-022 — Helper D15 : faux positif sur un paramètre `[FromServices]` optionnel, actions héritées non testées

**Gravite** : Mineur
**Emplacement** : `Healthy.Shared/tests/Healthy.Shared.Testing/Api/FromServicesResolution.cs:44-51`, `:67-73` ; `Healthy.Shared/tests/Healthy.Shared.Web.Tests/Testing/FromServicesResolutionTests.cs:10`, `:24-45`
**Reference** : D15 (« tout paramètre `[FromServices]` [...] est résolvable », helper « avec ses propres tests [...] ») ; consigne de contre-revue (échec explicite et sans faux positif, actions héritées) ; règle 5 de `CLAUDE.md` (pas de garde-fou affaibli ou contourné).
**Constat** :
- Le helper exige que `GetService` renvoie une instance pour **tout** paramètre `[FromServices]` (`:50-51`). Or, depuis .NET 7, MVC traite comme optionnel un paramètre `[FromServices]` nullable ou à valeur par défaut (`ServicesModelBinderProvider` choisit alors le binder optionnel, qui lie `null`). Mutation 3 : `Probe([FromServices] IFormatProvider? provider = null)` fait échouer le test de Billing, alors que l'action fonctionne. Aucun cas n'existe aujourd'hui, mais un service qui en introduirait un (dépendance facultative) serait tenté de contourner le test (enregistrement factice, retrait de `[FromServices]`).
- Les 5 tests du helper ne couvrent pas une action héritée d'un contrôleur de base (seul `GetMethods` le garantit, sans test), cas que la consigne D15 cite. Une future modification de `ActionsOf` (par exemple `BindingFlags.DeclaredOnly`) passerait inaperçue.
**Correction attendue** :
1. Dans `Verify`, ne pas compter comme échec un paramètre optionnel : `parameter.HasDefaultValue` ou nullabilité annotée (`new NullabilityInfoContext().Create(parameter).WriteState == NullabilityState.Nullable`), ce qui reproduit la règle de MVC ; le paramètre reste compté dans `ParametersChecked`. Documenter la règle dans le `<remarks>` (en français).
2. Ajouter 2 tests au helper, dans `FromServicesResolutionTests.cs` : `Given_OptionalUnregisteredFromServicesParameter_When_Verifying_Then_Succeeds` (paramètre `IUnregisteredDependency? dependency = null`) et `Given_ActionInheritedFromAbstractBaseController_When_Verifying_Then_FailsOnUnregisteredDependency` (contrôleur abstrait public portant l'action, contrôleur concret vide qui en dérive, filtre sur le concret). Mettre à jour le `<summary>` de la classe de test.
3. Mettre à jour les décomptes de la note (`Healthy.Shared.Web.Tests` 19 -> 21, Shared 339 -> 341).
**Verification** :
- `dotnet test Healthy.Shared/tests/Healthy.Shared.Web.Tests` : 21 sur 21.
- Mutation 3 rejouée (action `Probe([FromServices] IFormatProvider? provider = null)` dans `InvoicesController`) : `Healthy.Billing.Api.Tests` reste vert ; mutation 1 (forme `ICommandHandler<ProbeCommand>` non nullable) reste rouge ; restaurer à l'identique (SHA-1).
- Remplacer temporairement `BindingFlags.Public | BindingFlags.Instance` par `... | BindingFlags.DeclaredOnly` à `FromServicesResolution.cs:68` : le test d'action héritée devient rouge ; restaurer.
**Decision** : A corriger

**Correction** : Test rouge d'abord : `Given_OptionalFromServicesParameters_When_Verifying_Then_TheyAreNotReported` (échec avant correctif), puis `FromServicesResolution` ignore les paramètres optionnels (`HasDefaultValue`, type valeur nullable, type de référence annoté nullable via `NullabilityInfoContext`), exclus aussi du décompte ; test ajouté `Given_ActionInheritedFromAbstractController_When_Verifying_Then_ItIsChecked`. `Healthy.Shared.Web.Tests` 19 -> 21. Corrigé par l'orchestrateur, sans troisième tour, sur décision de l'utilisateur.

### REV-05-023 — Périmètre réel du test D15 non documenté : garde par `ValidateOnBuild`, recours à la forme « à défaut », ligne de risque inexacte pour les handlers d'intégration

**Gravite** : Mineur
**Emplacement** : `planning/iteration-05-remplacement-mediatr.md:280` (risque « Handler à arité 1 injecté sous `ICommandHandler<X>` (contrôleur ou handler d'intégration) »), `:79` (D15) ; `docs/realisation/implementation-notes/iteration-05.md:361` (étape 9, test D15), `:408` (piège « Test D15 ») ; `Healthy.Billing/tests/Healthy.Billing.Api.Tests/Controllers/FromServicesResolutionTests.cs:15-19`, `:25`
**Reference** : D15 (« portée créée depuis la `WebApplicationFactory` du service, ou à défaut le conteneur construit comme dans `Program` ») ; règle 4 de `CLAUDE.md` (décision ou écart consigné) ; mode opératoire, référence des Tasks 6 à 11.
**Constat** :
- La ligne de risque range sous « Échec de résolution à la première requête (D4) » les contrôleurs **et** les handlers d'intégration. Un handler d'intégration reçoit ses dépendances par constructeur et est enregistré par `AddScoped` (`Healthy.Billing.Infrastructure/DependencyInjection.cs:53-54`) : une dépendance non résolvable échoue à la construction du conteneur en Development (`ValidateOnBuild`), à la réception du premier message ailleurs, jamais « à la première requête ».
- Le test D15 de Billing garde en fait ce second cas : construit en `Environments.Development` (`FromServicesResolutionTests.cs:25`), il déclenche `ValidateOnBuild` à `builder.Build()`. Mutation 4 : un paramètre de constructeur non enregistré dans `AppointmentCancelledIntegrationEventHandler` le fait échouer. Ce bénéfice n'est écrit ni dans le plan, ni dans la note, ni dans le `<summary>` du test ; la note présente l'environnement Development comme un simple contournement de `Authentication:Authority` (`:408`). Un implémenteur des Tasks 6 à 11 pourrait changer d'environnement (ou désactiver la validation) et perdre cette garde sans le savoir.
- Le test reproduit les appels de `Program` au lieu d'utiliser `Program` (forme « à défaut » de D15). Le motif (la `WebApplicationFactory` du service dérive de `ApiFactoryBase`, qui migre la base et démarre le consommateur, donc exige Docker) n'est pas écrit, ni l'obligation de garder le test aligné sur `Program.cs` quand celui-ci change.
**Correction attendue** :
1. Plan `:280`, colonne Impact : « contrôleur : échec à la première requête (D4) ; handler d'intégration : échec à la construction du conteneur en Development (`ValidateOnBuild`), au premier message sinon » ; colonne Mitigation : préciser que le test D15, construit en Development, couvre les deux cas.
2. Note, étape 9 (test D15) et piège `:408` : « l'environnement Development est requis : il évite `Authentication:Authority` **et** active `ValidateOnBuild`, qui garde aussi les injections par constructeur (handlers d'intégration) ; ne pas le changer » ; « la `WebApplicationFactory` du service exige Docker (base migrée, consommateur démarré) : d'où la forme « à défaut » de D15 ; tenir le test aligné sur `Program.cs` ».
3. `<summary>` de `FromServicesResolutionTests` (Billing) : mêmes deux précisions, en français, avec la mention « à garder aligné sur `Program.cs` ».
**Verification** :
- `grep -n "ValidateOnBuild" planning/iteration-05-remplacement-mediatr.md docs/realisation/implementation-notes/iteration-05.md Healthy.Billing/tests/Healthy.Billing.Api.Tests/Controllers/FromServicesResolutionTests.cs` renvoie au moins une ligne dans chacun des 3 fichiers.
- `grep -n "Docker" docs/realisation/implementation-notes/iteration-05.md` renvoie la justification de la forme « à défaut » à l'étape 9 ou au piège.
- Mutation 4 rejouée (paramètre `IFormatProvider probe` dans le constructeur d'`AppointmentCancelledIntegrationEventHandler`) : rouge ; restaurer à l'identique (SHA-1), `dotnet test Healthy.Billing/Healthy.Billing.slnx --filter "Category!=Integration"` vert.
**Decision** : A corriger

**Correction** : `<summary>` du test D15 de Billing complété (`ValidateOnBuild` en Development garde aussi les injections par constructeur ; `Program` non utilisé car `ApiFactoryBase` exige Docker ; test à garder aligné sur `Program.cs`) ; ligne de risque du plan scindée (contrôleur : première requête ; handler d'intégration : `Build()` avec `ValidateOnBuild`, sinon premier message) ; note : étape 9 et piège D15 complétés. Corrigé par l'orchestrateur, sans troisième tour, sur décision de l'utilisateur.

### REV-05-024 — Note : la correction de REV-05-018 annonce une particularité « contrôleur de Notification » absente du mode opératoire

**Gravite** : Mineur
**Emplacement** : `docs/realisation/implementation-notes/iteration-05.md:422` (« Particularités ajoutées : tests de contrôleur de Notification avec `Mock<IMediator>` locaux à chaque test (pas de champ) ») ; mode opératoire `:352-362` ; cas réel : `Healthy.Notification/tests/Healthy.Notification.Api.Tests/NotificationsControllerTests.cs:30`, `:45`
**Reference** : règle 4 de `CLAUDE.md` (la note reflète ce qui est fait) ; Task 5 Step 5 (mode opératoire, référence des Tasks 6 à 11).
**Constat** : `grep -n "locaux" docs/realisation/implementation-notes/iteration-05.md` ne renvoie que la ligne `:422` du tableau des corrections : la particularité annoncée n'a pas été écrite dans le mode opératoire (étape 9, puce « contrôleur », ni la puce « Particularité Notification » `:358`, qui ne traite que `DependencyInjectionTests`). Le constat est exact (`NotificationsControllerTests.cs` crée un `Mock<IMediator>` dans chaque test), et la consigne générique de l'étape 9 (« un `Mock<I...Handler<,>>` par couple message / résultat ») reste applicable : l'enjeu est la fidélité de la note, pas un risque de régression.
**Correction attendue** : ajouter à la puce « Particularité Notification » (`:358`) : « `NotificationsControllerTests` crée un `Mock<IMediator>` local dans chaque test (pas de champ) : le remplacer, test par test, par le `Mock<I...Handler<,>>` du couple message / résultat de l'action testée ; pour `MarkNotificationAsRead`, `Mock<ICommandHandler<MarkNotificationAsReadCommand, Result>>` (étape 8) ». À défaut, retirer la mention de la ligne `:422`.
**Verification** : `grep -n "locaux\|local dans chaque test" docs/realisation/implementation-notes/iteration-05.md` renvoie une ligne du mode opératoire (entre `:333` et `:414`), ou plus aucune ligne si la mention est retirée du tableau.
**Decision** : A corriger

**Correction** : Mode opératoire, étape 9 : puce « tests de contrôleur de Notification » (`Mock<IMediator>` locaux à chaque test, à remplacer test par test). Corrigé par l'orchestrateur, sans troisième tour, sur décision de l'utilisateur.

## Points du tour 1 vérifiés corrigés

- **REV-05-017** — Corrigé.
  - Étape 8 (`iteration-05.md:352`) : forme `[FromServices] ICommandHandler<Cmd, Result>`, interdiction de `ICommandHandler<Cmd>`, exemple `ConfirmAppointmentCommand`, liste exacte des 6 commandes d'Appointment et de Notification (concordante avec les 6 déclarations `ICommandHandler<X>` trouvées par `git grep` dans `Healthy.Appointment/src` et `Healthy.Notification/src`), distinction avec `DeleteInvoiceCommand` (`ICommand<Result>`).
  - Check-list (`:371`) : recherche `git grep -nE "I(Command|Query)Handler<[A-Za-z]+>[ )]"`, vide aujourd'hui sur `Healthy.*/src/*`, sans faux positif sur les déclarations existantes. Test D15 dans la check-list (`:376`).
  - Plan : D15 ajoutée (`:79`), risque reformulé (`:280`, précision restante en REV-05-023).
  - Test : helper et test de Billing livrés, verts ; la mutation à arité 1 réelle du relecteur (mutation 1) est détectée, le contrôle positif (mutation 2) passe. La forme de vérification retenue (résolution réelle plutôt que contrôle de forme par réflexion proposé en revue 1) est plus forte : elle couvre aussi toute dépendance oubliée.
- **REV-05-018** — Corrigé. Étape 9 (`:357-359`) : recensement de **tous** les tests MediatR par `git grep`, création d'un `DependencyInjectionTests` pour Notification, retrait de la partie « événements de domaine » remplacée par `DomainEventHandlerTypes().ShouldBeEmpty()`, 4 tests d'Appointment dont `...PipelineBehaviorsAreInCorrectOrder` avec son remplacement et l'obligation de justification, 6 handlers d'événements de domaine d'Appointment, commentaire `// Adds MediatR` de `Appointment.Infrastructure.Tests`. Seule réserve : la particularité « contrôleur de Notification » annoncée dans le tableau des corrections manque (REV-05-024).
- **REV-05-019** — Corrigé. D14 amendée (`planning/...:78`), Task 5 Step 1 (`:162`) et Task 13 (liste Modify) cohérents ; « Convention D14 en pratique » (`iteration-05.md:395-396`) traite le fichier sans `Cqrs` et le cas de `Notification.Application/DependencyInjection.cs`.
- **REV-05-020** — Corrigé. `:289` : « Aucun test affaibli ; [...] 3 tests propres à MediatR [...] supprimés et remplacés » ; tableau de correspondance `:301-305` avec justification pour chacun, conforme au diff.
- **REV-05-021** — Corrigé. `InvoiceDomainEventHandlersTests.cs` : capture de la charge utile (`:29-33`), présence des 9 noms JSON du catalogue (`:22-25`, `:116-122`), désérialisation par `IntegrationEventJson.Options` et comparaison des 9 champs de `docs/events/catalogue-evenements.md` § Billing plus `OccurredOn` (`:57-67`, `:87-97`), `Status` en texte, cas des champs facultatifs nuls (`:100-114`). 3 tests, verts.

## Points verifies sans remarque

- **Périmètre de `Healthy.Shared/`** : seuls le helper, ses tests et la `ProjectReference` de `Healthy.Shared.Web.Tests.csproj` ; `src/` de Shared non modifié. La `ProjectReference` de `Healthy.Billing.Api.Tests.csproj` vers `Healthy.Shared.Testing` suit le modèle existant (ArchitectureTests, IntegrationTests de Billing) ; aucun package ajouté.
- **Helper** : messages d'échec et d'exception en anglais, XML en français, `XunitException` levée par `ThrowIfFailed` avec la liste des échecs ; portée créée et libérée ; exceptions de résolution capturées et rapportées. Aucun `[FromKeyedServices]` dans le dépôt : sa non-prise en charge est sans objet aujourd'hui.
- **Forme (b) de Notification** (non tranchée ici) : `Healthy.Shared.Application.Cqrs.CqrsServiceCollectionExtensions.AddCqrsHandlers(IServiceCollection, Assembly)` existe sous ce nom (`CqrsServiceCollectionExtensions.cs:10`, `:32`), l'appel statique qualifié compile sans `using` de `Cqrs`, et le fichier qui garde `using Healthy.Shared.Application.Common;` sans importer `Cqrs` est conforme à D14 amendée. La forme (a) (8 noms complets) correspond bien aux 8 `IIntegrationEventHandler<...>` du fichier actuel.
- **Plan** : Task 5 Steps 1 à 5 cochés ; Files mentionne le helper et son test ; Step 3 mentionne le test D15 ; Tasks 6 à 11 imposent le test D15 par service.
- **Note** : décomptes exacts (Billing 121 -> 123 : Application 74 -> 75, Api 17 -> 18 ; `Healthy.Shared.Web.Tests` 14 -> 19) ; statut « en attente de contre-revue » ; mode opératoire complété pour Notification, Appointment et les autres services (Patient, Staff, Inventory, MedicalRecords : 3 tests MediatR, recherche `ISender` / `INotificationHandler` de la check-list sans homonyme dans ces services).
- **Revue 1** : seules les lignes « Decision » et « Correction » ajoutées sous chaque point.
- **Forme** : fichiers nouveaux en UTF-8 et CRLF ; tests nommés selon la convention du projet concerné (`Given_When_Then` dans Shared, `GivenX_WhenY_ThenZ` dans Billing, comme l'existant) ; commentaires en français, code et messages en anglais.
