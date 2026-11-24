# Iteration 04 - Tests d'architecture (taches 1 a 4) - Revue 2

**Base** : `beb8d80` (HEAD ; traitement de la revue 1 non commité : `git diff beb8d80`, 25 fichiers, et `docs/realisation/revues/iteration-04-revue-1.md` non suivi) · **Relecteur** : sous-agent relecteur · **Verdict** : Corrections requises (quatre points mineurs, aucun bloquant ni majeur)

> Contre-revue réalisée le 24/11/2026 sur la branche `iteration/04-tests-architecture`.
>
> - **Périmètre** : vérification des points REV-04-001 à REV-04-009 de `docs/realisation/revues/iteration-04-revue-1.md` et du traitement décrit dans `docs/realisation/implementation-notes/iteration-04.md`, section « Revue 1 » ; revue du diff de correction (régressions, nouveaux défauts) ; cohérence avec `planning/iteration-05-remplacement-mediatr.md`.
> - **Numérotation** : les nouveaux points commencent à REV-04-010.

## Synthese

Les cinq points majeurs de la revue 1 sont soldés et **prouvés par mutation rejouée par le relecteur**, pas seulement déclarés dans la note. Le diff de correction ne casse rien : les 1069 tests revendiqués sont retrouvés à l'unité, le build de Shared ne produit aucun avertissement, et aucun test existant n'est affaibli. Les adaptations de tests existants (`restrictToLayerNamespace: true`, cinquième liste de `CqrsConventions`) conservent exactement la sémantique d'avant et sont justifiées par écrit dans la note.

Quatre points mineurs restent :

- le message de `Skip` de 5.A.7 reste inexact : l'Infrastructure des services ne dépend pas de MediatR (REV-04-010, reliquat de REV-04-008) ;
- le mode « assembly entière » n'est protégé par un test que pour 5.A.3, pas pour 5.A.1 ni 5.A.2 (REV-04-011) ;
- la note et un commentaire de `FaultyTypes.cs` décrivent encore l'état d'avant la revue (REV-04-012) ;
- le plan 05 n'anticipe pas, en Task 13, l'impact de la suppression de MediatR sur les tests d'architecture eux-mêmes (REV-04-013).

**Validations rejouées par le relecteur** (poste Windows, arbre de travail en l'état ; chaque mutation faite sur une copie de sauvegarde du fichier puis restaurée par copie, `cmp` identique ; `git diff` et `git status --porcelain` comparés avant et après : identiques) :

| Commande | Résultat |
| --- | --- |
| `dotnet test Healthy.<S>/Healthy.<S>.slnx --filter "Category!=Integration"` (9 solutions) | **1069 tests, 0 échec, 8 ignorés** : Shared 263, Gateway 14, Appointment 216, Billing 111, Inventory 95, MedicalRecords 96, Notification 54, Patient 122, Staff 98 (identique à la note) |
| `dotnet test Healthy.<S>/Healthy.<S>.slnx --filter "FullyQualifiedName~ArchitectureTests"` (Shared + 7 services) | Vert : Shared 39 réussis + 1 ignoré (37 tests de règles, 22 → 37, et 3 tests Shared) ; chaque service 6 réussis + 1 ignoré |
| `dotnet build Healthy.Shared/Healthy.Shared.slnx --no-incremental` | 0 avertissement, 0 erreur |
| M1 : retrait de `typeof(ICommand<>)` de `CqrsConventions.Default` | **Rouge** : 2 tests de Shared ; 5.A.5 de Billing (« `UpdateInvoiceCommand` looks like a command but implements no interface declared in CqrsConventions », idem `Delete`, `Create`), de Patient et d'Appointment |
| M2 : retrait de `typeof(ICommandHandler<,>)` | **Rouge** : 2 tests de Shared ; 5.A.6 de Patient, Billing et Appointment |
| M3 : `DomainEventHandlerInterfaces` vide | **Rouge** : `Given_DomainEventHandlerOutsideHandlersNamespace_…` ; services verts (aucun handler mal placé) |
| M4 : 5.A.5 revenue à `includeNested: false` | **Rouge** : `Given_NestedCommandWithoutValidator_…` |
| M5 : `ProjectReference` temporaire de `Healthy.Patient.Api` vers `Healthy.Billing.Domain`, `Console.WriteLine(Healthy.Billing.Domain.InvoiceStatus.Draft);` dans `Program.cs` | **Rouge** : 5.A.3 de Patient, « Program depends on a forbidden namespace (…, Healthy.Billing, …) » |
| M6 : défaut de `restrictToLayerNamespace` passé à `true` sur `DomainIsIndependent` et `ApplicationDoesNotDependOnInfrastructure` (`LayerRules.cs:46`, `:52`) | **Vert** partout (Shared 39 + 1, Patient 6 + 1) : voir REV-04-011 |
| M7 : `Skip` de 5.A.7 retiré dans chacun des 7 services | Types en échec uniquement dans **Application** (7 à 29 par service) et **Api** (1 contrôleur par service) ; **aucun** dans Infrastructure ni Domain : voir REV-04-010 |
| Encodage des 25 fichiers modifiés | Aucune séquence de double encodage (`C3 83`, `C3 82`) dans les fichiers suivis ; tous CRLF (nombre de CR = nombre de LF), saut de ligne final `0d0a`, pas de BOM (comme avant) |

## Statut des points de la revue 1

| Point | Statut | Preuve |
| --- | --- | --- |
| REV-04-001 (majeur) | **Soldé** | Les 14 fichiers de services : 0 occurrence de `Ã` ; octets `52 C3 A8 67 6C 65 73` (« Règles ») à `ArchitectureTests.cs:6` ; CRLF intégral, final `0d0a`. Le diff de ces fichiers ne contient que les lignes accentuées, le message de `Skip` et le saut de ligne final. Aucune séquence de double encodage dans tout le dépôt suivi. |
| REV-04-002 (majeur) | **Soldé** | `ConventionRules.cs:23` (`includeNested: true` pour 5.A.5, validateurs compris), `:50` (`false` pour 5.A.6, D7 respectée) ; `FaultyTypes.cs` `NestedFeature.NestedCommandWithoutValidator` et `CleanFeature.NestedValidatedCommand` + validateur imbriqué. Mutation M4 : rouge. |
| REV-04-003 (majeur) | **Soldé** (réserve REV-04-011) | `LayerRules.cs:46`, `:52`, `:62` : défaut `false` (assembly entière) ; les 21 appels des services passent sans argument (vérifié par `grep`, aucun `restrictToLayerNamespace` hors de `Healthy.Shared/tests`) ; non-vacuité conservée (`:97-102`). Tests `ArchitectureRulesTests.cs:101` et `:112`. Mutation M5 (Program de Patient) : rouge. Les vrais services restent verts. |
| REV-04-004 (majeur) | **Soldé** | `ConventionRules.cs:33-35` et `:61-62` (`UnrecognisedByName`, `:91-105`) ; tests `OrphanCommand`/`OrphanQuery`/`OrphanCommandHandler`/`OrphanQueryHandler` et interfaces retirées par `with`. Mutations M1 et M2 : les services ayant des commandes à résultat et des handlers d'arité 2 deviennent rouges (ils restaient verts à `beb8d80`). Aucun faux positif : 41 types `*Command`/`*Query` dans les couches Application, aucun hors Application (`git grep`). Plan 05 Task 3 Step 6 mis à jour. |
| REV-04-005 (majeur) | **Soldé** | `CleanResultCommand` + validateur + `CleanResultCommandHandler` (arité 2) ; `ResultCommandWithoutValidator` et `ResultCommandRunner` (non scellé, mal nommé). Mutations M1 et M2 : au moins deux tests de Shared rouges à chaque fois. |
| REV-04-006 (mineur) | **Soldé** | Un type fautif par espace de noms interdit (5.A.1 : 8/8 ; 5.A.2 : 5/5 ; Shared.Domain 5/5 ; Shared.Application 3/3), listes publiques testées en cardinalité (8, 5, 5, 3 = 21 entrées, nombre cité par la note). Règles Shared prouvées via `LayerRules.Check`. Référence `Healthy.Shared.ArchitectureTests` → `Healthy.Shared.Web` : projet de tests uniquement, commentaire français justifié, aucune dépendance de production ; build sans avertissement. |
| REV-04-007 (mineur) | **Soldé** | `MessagingRules.cs:12` (`typeof(IMessagePublisher).FullName!`) ; contrôle de placement `:27-33` borné à `<Préfixe>.Application`, hors `DomainEvents.Handlers`, types concrets ; cinquième liste `CqrsConventions.cs:24`, `:32`. Mutation M3 : rouge. Paramètre `conventions` optionnel : appels des services inchangés. Voir REV-04-013 pour la suite à l'itération 05. |
| REV-04-008 (mineur) | **Partiellement soldé** | « every layer » n'apparaît plus (`grep` vide), mais la nouvelle formulation cite à tort l'Infrastructure : voir REV-04-010. |
| REV-04-009 (mineur) | **Soldé** (séquelles : REV-04-012) | Note `:7` (commits `62e30c8`, `68d2dd7`, `beb8d80`), `:33` et `:48` (baseline rattachée à l'itération 03), `:57-58` ; aucune occurrence de « aucun commit » ni « pas encore commité » ; `docs/realisation/README.md:93-94` (ligne 04, ligne générique « 05 à 08 ») ; `planning/README.md:56` aligné. |

## Points

### REV-04-010 — Message de `Skip` de 5.A.7 encore inexact : l'Infrastructure ne dépend pas de MediatR

**Gravite** : Mineur
**Emplacement** : `Healthy.<S>/tests/Healthy.<S>.ArchitectureTests/ArchitectureTests.cs:56` (7 services : Appointment, Billing, Inventory, MedicalRecords, Notification, Patient, Staff).

**Reference** :

- REV-04-008 (« formulation équivalente exacte ») ;
- plan 04, D3 et critère « Règle 5.A.7 écrite, activable par la suppression d'un `Skip` » ;
- `CLAUDE.md`, « Langue » (messages en anglais).

**Constat** :

- Le message affirme « fails today because the Application, Infrastructure and Api layers still reference MediatR ».
- Mutation M7 (retrait du `Skip` dans chaque service) : les types en échec sont tous dans Application (handlers, commandes, requêtes, `DependencyInjection`, handlers d'événements de domaine) et dans Api (un contrôleur par service). Aucun type d'Infrastructure n'est signalé, dans aucun des 7 services.
- Cohérent avec les sources : `git grep "MediatR|IMediator|ISender|IPublisher|INotificationHandler|IRequest"` ne trouve aucun fichier dans `Healthy.<S>/src/Healthy.<S>.Infrastructure/`.

**Correction attendue** : dans les 7 fichiers, remplacer par « …fails today because the Application and Api layers still reference MediatR. ». Conserver UTF-8 sans BOM, CRLF et le saut de ligne final.

**Verification** :

- `grep -n "Infrastructure and Api layers" Healthy.*/tests/*.ArchitectureTests/ArchitectureTests.cs` ne renvoie rien ;
- `grep -c "Application and Api layers"` renvoie 1 par fichier ;
- les tests d'architecture restent verts (6 + 1 ignoré par service).

**Decision** : A corriger

### REV-04-011 — Le mode « assembly entière » de 5.A.1 et 5.A.2 n'est protégé par aucun test

**Gravite** : Mineur
**Emplacement** :

- `Healthy.Shared/tests/Healthy.Shared.Testing/Architecture/LayerRules.cs:46` et `:52` (défaut `restrictToLayerNamespace = false`) ;
- `Healthy.Shared/tests/Healthy.Shared.ArchitectureTests/ArchitectureRulesTests.cs:101` (seul test du mode par défaut, pour 5.A.3).

**Reference** :

- REV-04-003 (« pour les vrais services, appliquer 5.A.1 à 5.A.3 à tous les types de l'assembly ») ;
- critère d'acceptation « Chaque règle est prouvée par un test qui la fait échouer sur un type fautif » ;
- `CLAUDE.md`, règle 5.

**Constat** :

- Mutation M6 : passer le défaut à `true` sur `DomainIsIndependent` et `ApplicationDoesNotDependOnInfrastructure` laisse **tous** les tests verts (Shared 39 + 1, services 6 + 1).
- Une régression qui réintroduirait le trou de REV-04-003 pour Domain et Application (par exemple un type en espace de noms global dans l'assembly Domain dépendant d'EF Core) ne serait donc pas détectée.
- Le défaut de `NoDependencyOnOtherServices` est, lui, protégé par le test `:101`.
- Accessoirement, `LayerRules.Check` (`:92-93`) a le défaut inverse (`true`). C'est documenté dans la note (« Écarts et décisions de la revue 1 »), sans conséquence aujourd'hui, mais c'est un piège pour un futur appelant.

**Correction attendue** :

- Ajouter deux tests qui appellent `DomainIsIndependent(Layering)` et `ApplicationDoesNotDependOnInfrastructure(Layering)` **sans** argument.
- Chacun vérifie qu'un type hors des espaces de noms de couche est signalé. Par exemple, un type de `Faulty.OutsideLayers` dépendant de `Microsoft.EntityFrameworkCore` (`DbContext`), visible par les deux règles : EF Core est interdit en 5.A.1 comme en 5.A.2.
- Optionnel : aligner le défaut de `Check` sur celui des règles, ou le rendre obligatoire.

**Verification** :

- les nouveaux tests sont verts ;
- en rejouant M6 (défaut à `true` sur les deux règles), chacun devient rouge ;
- la suite complète reste à 0 échec.

**Decision** : A corriger

### REV-04-012 — Note et commentaire de `FaultyTypes.cs` décrivant encore l'état d'avant la revue 1

**Gravite** : Mineur
**Emplacement** :

- `docs/realisation/implementation-notes/iteration-04.md:70` : « `ConventionRules.cs` | 5.A.5 et 5.A.6 par réflexion (D7 : types imbriqués et `[CompilerGenerated]` exclus) ». Désormais, les imbriqués ne sont exclus que de 5.A.6.
- `iteration-04.md:67` : `CqrsConventions.cs` décrit avec quatre listes. `:107` (« `CqrsConventions` à quatre listes ») : il y en a désormais cinq (`DomainEventHandlerInterfaces`).
- `iteration-04.md:75` : « `ArchitectureRulesTests.cs` (22 tests) … espaces de noms distincts `Faulty.<Cas>.<Couche>` sur lesquels les règles filtrent ». Il y a désormais 37 tests, et les règles de couche ne filtrent plus par défaut.
- `Healthy.Shared/tests/Healthy.Shared.ArchitectureTests/Faulty/FaultyTypes.cs:2` : « les règles filtrent par espace de noms ». Même inexactitude dans un commentaire de code modifié par l'itération.

**Reference** : `CLAUDE.md`, « Façon de travailler » règle 4 et « Langue » (commentaires exacts) ; REV-04-009.

**Constat** : la section « Revue 1 » de la note est exacte, mais les sections Task 2 et « Écarts » qu'elle complète n'ont pas été reprises. Un lecteur de la Task 2 obtient une description contraire au code.

**Correction attendue** :

- Mettre à jour `:67`, `:70`, `:75` et `:107`, soit en corrigeant le texte, soit en ajoutant « (avant la revue 1 ; voir « Revue 1 ») » : D7 limitée à 5.A.6 pour les imbriqués, cinq listes, 37 tests de règles, filtre optionnel `restrictToLayerNamespace` pour les règles de couche.
- Dans `FaultyTypes.cs:2`, écrire par exemple : « les tests des règles restreignent les règles à l'espace de noms du cas (`restrictToLayerNamespace: true`) ou s'appuient sur des espaces de noms distincts ».
- Préserver CRLF et UTF-8.

**Verification** :

- `grep -n "22 tests\|quatre listes" docs/realisation/implementation-notes/iteration-04.md` ne renvoie que des mentions explicitement historiques ;
- relecture de `:70` et de `FaultyTypes.cs:2` ;
- le fichier `.cs` est en CRLF avec saut de ligne final.

**Decision** : A corriger

### REV-04-013 — Plan 05, Task 13 : la suppression de MediatR casse la compilation des tests d'architecture, sans consigne

**Gravite** : Mineur
**Emplacement** :

- `planning/iteration-05-remplacement-mediatr.md:190` (Task 13, « Modify » : seulement « 5.A.7 (retrait du `Skip`) et `CqrsConventions` (retrait des anciennes interfaces de `Common`) ») ;
- `:224` (critère « Aucune référence à `MediatR` dans la solution ») ;
- `Healthy.Shared/tests/Healthy.Shared.Testing/Architecture/CqrsConventions.cs:2` et `:32` (`using MediatR;`, `typeof(INotificationHandler<>)`, ajoutés par la revue 1) ;
- `Healthy.Shared/tests/Healthy.Shared.ArchitectureTests/Faulty/FaultyTypes.cs:9`, `:88`, `:208` (`IMediator`) et `:243-245` (`MisplacedDomainEventHandler : INotificationHandler<DomainEventNotification<…>>`, ajouté par la revue 1).

**Reference** :

- consigne de la revue 2 (« ajout dans le plan 05 cohérent avec ce que le code exige de l'itération 05 ») ;
- plan 04, décision de sortie (garde-fou de l'itération 05) ;
- `CLAUDE.md`, règle 5 (aucun test supprimé ni affaibli sans justification écrite).

**Constat** :

- Ces types n'ont MediatR que de façon transitive, par `Healthy.Shared.Application` : `Healthy.Shared.ArchitectureTests.csproj` et `Healthy.Shared.Testing.csproj` n'ont pas de `PackageReference` MediatR.
- La Task 13 supprime le package et `Common/DomainEventNotification.cs` ; `CqrsConventions.cs` et `FaultyTypes.cs` ne compileront donc plus.
- L'échec est bruyant (pas de règle silencieusement vide), mais la sortie la plus simple, supprimer les types fautifs MediatR, affaiblirait les seules preuves que 5.A.1, 5.A.7 et les règles Shared interdisent `MediatR`. La sortie inverse, garder MediatR dans un projet de tests, contredirait le critère `:224` et le `git grep -n "MediatR"` de la Task 13 Step 3.
- Le contrôle de placement de 5.A.4 (REV-04-007) n'est aujourd'hui prouvé que par un type MediatR. Il doit être réécrit sur `IDomainEventHandler<>`, et `INotificationHandler<>` doit être retiré de `DomainEventHandlerInterfaces`.
- Le Step 6 de la Task 3 (ajout de `IDomainEventHandler<>`) est, lui, correct et cohérent avec D1 (interface créée en Task 3 Step 1).

**Correction attendue** : compléter la Task 13 du plan 05 (« Files / Modify » et Step 1) :

- `CqrsConventions` : retrait de `INotificationHandler<>` et du `using MediatR` ;
- `Faulty/FaultyTypes.cs` et `ArchitectureRulesTests.cs` : types fautifs migrés vers les interfaces `Cqrs`, avec `MisplacedDomainEventHandler` sur `IDomainEventHandler<>` ;
- décision explicite sur la preuve de l'interdiction de `MediatR` après suppression du package : par exemple un type factice `namespace MediatR { public interface IMediator; }` dans l'assembly de tests (NetArchTest compare les espaces de noms), à exclure nommément du `git grep` de la Step 3 et du critère `:224`.

Cet écart est à consigner dans la note 04 (section « Revue 1 » ou « Revue 2 »).

**Verification** : relecture de `planning/iteration-05-remplacement-mediatr.md` Task 13. Les fichiers `CqrsConventions.cs`, `FaultyTypes.cs` et `ArchitectureRulesTests.cs` y sont cités, et la stratégie de preuve de l'interdiction de `MediatR` est écrite. Le critère d'acceptation « Aucune référence à `MediatR` » mentionne l'exception éventuelle.

**Decision** : A corriger

## Points verifies sans remarque

- **`restrictToLayerNamespace`** : défaut sûr (`false`) sur les trois règles de couche des services ; aucun appel de service ne le passe ; les règles Shared restent à `true`, justifié dans la note (assemblies Shared multi-espaces de noms) ; message de non-vacuité adapté aux deux modes (`LayerRules.cs:101`).
- **Tests existants adaptés** : les 9 appels passés à `restrictToLayerNamespace: true` reproduisent exactement le comportement de `beb8d80` (filtre par espace de noms). Les deux `new CqrsConventions([], [], [], [], [])` n'ajoutent qu'une liste vide. Aucune assertion retirée ni assouplie ; justification écrite dans la note (règle 5 de `CLAUDE.md`). 22 → 37 tests de règles, aucun supprimé.
- **Complétude par le nom** : appliquée aux seuls types concrets de `<Préfixe>.Application`, avec les exclusions D7 propres à chaque règle. Aucun faux positif sur les 7 services (41 `*Command`/`*Query`, aucun DTO homonyme). Faux négatifs résiduels assumés et consignés dans la note : types génériques (``Foo`1``) et handlers ne suivant pas la convention de nommage. Aucun cas sur `develop`.
- **Contrôle de placement 5.A.4** : `INotificationHandler<>` couvre toute notification MediatR et pas seulement `DomainEventNotification<>`. Aucun `INotificationHandler<` hors de `DomainEvents/Handlers` dans les sources des services (16 fichiers, tous dans le bon espace de noms). Un éventuel faux positif serait rouge, donc visible.
- **Référence `Healthy.Shared.ArchitectureTests` → `Healthy.Shared.Web`** : limitée au projet de tests, commentaire français, sans effet sur les services ni sur `healthy.slnx`.
- **Plan 05, Task 3 Step 6** : texte ajouté exact. Il décrit le contrôle de complétude et l'ajout de `IDomainEventHandler<>` à `DomainEventHandlerInterfaces`, cohérents avec le code et D1.
- **`docs/realisation/README.md`** et **`planning/README.md`** : ligne 04 exacte (tâches 1 à 4 commitées, revue 1 à relire, CI à constater) ; mise en forme du tableau conservée.
- **Conventions** : nouveaux tests en `Given_When_Then`, Shouldly ; `///` et commentaires en français ; messages d'échec en anglais ; aucun trait `Integration` (pas d'impact sur le job `integration` de `ci.yml`).
- **Encodage** : les 25 fichiers modifiés sont en UTF-8 sans BOM, CRLF intégral, saut de ligne final.

## Conclusion

**Conforme avec réserves.** Les neuf points de la revue 1 sont traités : huit soldés et prouvés (cinq majeurs par mutation rejouée), un partiellement (REV-04-008, reliquat REV-04-010). Les 1069 tests revendiqués (8 ignorés) sont confirmés et aucune régression n'est constatée. Les quatre points nouveaux sont mineurs : un message, un test de non-régression, deux mises à jour documentaires dont une dans le plan 05. Ils peuvent être corrigés dans le même lot avant le commit du traitement de la revue 1.
