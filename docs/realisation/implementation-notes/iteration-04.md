# Iteration 04 - Notes de realisation

Tests d'architecture : les règles de dépendance entre couches et les conventions du projet (outbox, validateur par commande ou requête, handlers `sealed`) sont vérifiées automatiquement, avant la migration MediatR de l'itération 05. Plan : [planning/iteration-04-tests-architecture.md](../../../planning/iteration-04-tests-architecture.md).

## Decisions initiales

**Référence de base** : `f682e6f` (fusion de la PR #6 `iteration/03_autorisation_tests_api` dans `develop`). Elle délimite le diff à relire. Le plan a été **révisé le 24/11/2026 avant démarrage** (relecture du plan contre le code) ; il est commité dans `62e30c8`. Les commits de l'itération sont `68d2dd7` (Task 1, note et section README) et `beb8d80` (tâches 2 à 4, règles et projets de tests). Le plan de l'itération 05 a été ajusté le même jour (D1 avec `ICommandHandler<TCommand>`, Task 3 Step 6, Task 6, Task 13, risques).

Décisions du plan (voir « Choix de cadrage » du plan). **D5, D6 et D7 ont été ajoutées par la révision du 24/11/2026**, et D4 révisée le même jour ; cet écart au plan initial est consigné ici (règle 4 de `CLAUDE.md`).

| ID | Décision | Statut | Justification |
| --- | --- | --- | --- |
| D1 | NetArchTest.Rules (MIT) | Plan | API fluide simple, suffisante pour ces règles ; ArchUnitNET écarté (plus verbeux) |
| D2 | Règles écrites une fois dans `Healthy.Shared.Testing/Architecture/`, paramétrées par les assemblies du service | Plan | Un seul endroit à maintenir ; coût accepté : les projets de tests d'architecture chargent aussi les dépendances d'intégration de `Healthy.Shared.Testing` |
| D3 | Violation existante = test marqué `Skip` avec un identifiant de dette dans la note, jamais supprimé | Plan | Garder l'itération courte ; la dette reste visible |
| D4 | Règle 5.A.5 stricte ; l'attribut `[NoValidatorRequired]` n'est créé qu'au premier cas réel, avec justification en commentaire et décision consignée dans la note | Révisée (24/11/2026) | Les 41 commandes et requêtes ont déjà un validateur : un attribut sans usage serait du code de production mort |
| D5 | Les interfaces ciblées (commandes, requêtes, handlers) sont des **paramètres** des règles (`CqrsConventions`) ; chaque règle vérifie qu'elle s'applique à au moins un type (non-vacuité) | Plan (ajoutée le 24/11/2026) | L'itération 05 ajoute `Healthy.Shared.Application.Cqrs.*` à côté de `Common.*` : une règle codée en dur passerait au vert sans rien vérifier |
| D6 | La règle 5.A.4 identifie les handlers d'événements de domaine par leur espace de noms `*.Application.DomainEvents.Handlers` | Plan (ajoutée le 24/11/2026) | L'interface MediatR `INotificationHandler<DomainEventNotification<T>>` est remplacée à l'itération 05 ; l'espace de noms ne change pas |
| D7 | Les types générés par le compilateur (`[CompilerGenerated]`, machines d'état `async`, closures) et les types imbriqués sont exclus des règles de nommage et de `sealed` | Plan (ajoutée le 24/11/2026) | Évite les faux positifs |

## Etat constaté au démarrage

Constat du 24/11/2026 (relecture du plan avant démarrage), détaillé règle par règle dans la section « Analyse de l'itération précédente » du plan. En résumé :

- règles 5.A.1 à 5.A.6 : **aucune violation attendue** sur `develop` (Domain ne référence que `Healthy.Shared.Domain` ; aucun `using Microsoft.EntityFrameworkCore` dans Application ; aucune référence de projet entre services ; 16 handlers d'événements de domaine tous dans `*.Application.DomainEvents.Handlers`, `IMessagePublisher` utilisé seulement dans `Infrastructure/DependencyInjection.cs` ; 41 commandes et requêtes pour 41 validateurs ; 41 handlers `sealed` correctement suffixés) ;
- interfaces présentes dans `Healthy.Shared.Application.Common` : `ICommand`, `ICommand<T>`, `IQuery<T>`, `ICommandHandler<TCommand>` (arité 1, 6 handlers d'Appointment et de Notification), `ICommandHandler<,>`, `IQueryHandler<,>` ;
- le vrai risque n'est pas la violation mais la règle qui ne vérifie rien (D5) ;
- l'itération 03 est fusionnée dans `develop` mais **non close** (cas manuel CT-03-006 à jouer) : sans effet bloquant sur l'itération 04 ;
- les tests d'architecture ne portent pas le trait `Integration` : le job `backend` de `ci.yml` les exécute sans modification.

## Baseline de tests unitaires (24/11/2026, base `f682e6f`)

`foreach … dotnet test <solution> --filter "Category!=Integration"` sur les 9 solutions (hors `healthy.slnx` et E2E), **avant** toute modification de code : **980 tests, 0 échec, 0 ignoré** (état de `f682e6f`, c'est-à-dire **après l'itération 03** : aucun test de l'itération 04 n'y figure).

| Solution | Total |
| --- | --- |
| Shared | 223 |
| Appointment | 209 |
| Billing | 104 |
| Inventory | 88 |
| MedicalRecords | 89 |
| Notification | 47 |
| Patient | 115 |
| Staff | 91 |
| Gateway | 14 |
| **Total** | **980** |

La baseline de référence pour cette itération est **980** (946 à la base de l'itération 03, augmentée par les tests livrés par l'itération 03) ; le nombre de tests unitaires ne doit pas baisser, sauf justification écrite. Exécution dans le dépôt, sans modification de code.

## Avancement des tâches

| Tâche | Statut |
| --- | --- |
| Task 1 : note et section README | Fait |
| Task 2 : règles partagées | Fait |
| Task 3 : projets de tests par service | Fait |
| Task 4 : violations éventuelles et clôture | Fait (point d'arrêt unique du plan atteint ; commité dans `beb8d80`) |
| Revue 1 (REV-04-001 à 009) | Corrigée, relue par la revue 2 (voir « Revue 1 ») |
| Revue 2 (REV-04-010 à 013) | Corrigée, à relire (voir « Revue 2 ») |

## Task 2 : règles partagées

Livré dans `Healthy.Shared/tests/Healthy.Shared.Testing/Architecture/` (NetArchTest.Rules 1.3.2 ajouté à `Healthy.Shared.Testing.csproj`, commentaire d'en-tête mis à jour, référence de projet explicite vers `Healthy.Shared.Application`) :

| Fichier | Contenu |
| --- | --- |
| `ServiceAssemblies.cs` | record : préfixe d'espace de noms, assemblies Domain / Application / Infrastructure / Api, `HasDomainEvents` ; espaces de noms dérivés et liste des 7 préfixes de services |
| `CqrsConventions.cs` | record (D5) : cinq listes (interfaces de commande, de requête, de gestionnaire de commande, de gestionnaire de requête, et, depuis la revue 1, de gestionnaire d'événement de domaine) ; `Default` = interfaces de `Healthy.Shared.Application.Common` ; détection par interface générique ouverte |
| `LayerRules.cs` | 5.A.1, 5.A.2, 5.A.3 + règles Shared (Domain, Application) |
| `MessagingRules.cs` | 5.A.4 (D6) et 5.A.7 (`NoMediatRDependency`) |
| `ConventionRules.cs` | 5.A.5 et 5.A.6 par réflexion (D7 : `[CompilerGenerated]` exclus des deux règles ; types imbriqués exclus de 5.A.6 seulement, 5.A.5 les inclut depuis la revue 1, REV-04-002) |
| `ArchitectureRuleResult.cs` | résultat d'une règle (`IsSuccessful`, `Failures`, `ThrowIfFailed()`) |

Principe : chaque règle renvoie un résultat au lieu de lever directement, ce qui permet de tester son **échec** sur des types fautifs ; les tests de service appellent `ThrowIfFailed()`. Les règles 5.A.1 à 5.A.3 vérifient **toute l'assembly** par défaut (revue 1, REV-04-003) et ne se restreignent à l'espace de noms de la couche que sur demande (`restrictToLayerNamespace: true`, utilisé par les seuls tests des règles) ; elles échouent si l'ensemble vérifié est vide (non-vacuité) ; 5.A.4 n'exige des types que si `HasDomainEvents` (tous sauf Notification), 5.A.5 et 5.A.6 exigent au moins une commande/requête, respectivement un gestionnaire.

Tests des règles : `Healthy.Shared.ArchitectureTests/ArchitectureRulesTests.cs` (22 tests à la livraison initiale, 39 après les revues 1 et 2) sur les types fautifs du dossier `Faulty/` : dépendance interdite vers une autre couche, EF Core, MediatR, un autre service ; handler utilisant `IMessagePublisher` ; commande et requête sans validateur ; handler non `sealed` ou mal nommé ; validateur mal nommé ; cas propre (gestionnaire `async`, donc machine d'état imbriquée) ; `CqrsConventions` vide, espace de noms vide, service sans gestionnaire alors que `HasDomainEvents`. Les types fautifs vivent dans l'assembly de tests de Shared, qui n'est jamais passée aux règles appliquées aux vrais services, et dans des espaces de noms distincts `Faulty.<Cas>.<Couche>` ; les tests des règles de couche restreignent la règle à l'espace de noms du cas (`restrictToLayerNamespace: true`) ou, pour les tests « assembly entière », appellent la règle sans argument (revues 1 et 2).

## Task 3 : projets de tests par service

- 7 projets `Healthy.<S>.ArchitectureTests` (`ArchitectureTests.cs`, une méthode par règle 5.A.1 à 5.A.6, plus 5.A.7 en `Skip`) : références `Healthy.<S>.Api` et `Healthy.Shared.Testing` ; packages de test identiques aux autres projets de tests du service ; assemblies obtenues par type marqueur (agrégat pour Domain, `DependencyInjection` pour Application et Infrastructure, `Program` pour Api). Notification : `HasDomainEvents: false`.
- `Healthy.Shared.ArchitectureTests` : règles Shared (Domain ne dépend ni d'Application, Infrastructure, Web, EF Core, MediatR ; Application ne dépend ni d'Infrastructure, Web, EF Core), 5.A.7 en `Skip`, et les tests des règles (Task 2).
- Chaque projet est ajouté au `.slnx` de son service. `healthy.slnx` (racine) ne liste que les projets `Api` et `Healthy.Shared.Web`, aucun projet de tests : **non modifié**, pas de `dotnet build healthy.slnx` nécessaire.
- Les projets ne portent pas le trait `Integration`.
- **Step 3** : `foreach (… git ls-files '*.slnx' …) { dotnet test $s --filter "FullyQualifiedName~ArchitectureTests" }` : vert partout. Shared 24 réussis + 1 ignoré ; chaque service 6 réussis + 1 ignoré (5.A.7) ; Gateway : aucun test (VSTest l'indique sans échec).
- **Step 4** : le job `backend` de `.github/workflows/ci.yml` exécute `dotnet test Healthy.<solution>/Healthy.<solution>.slnx --filter "Category!=Integration"` pour la matrice `Shared, Gateway, Appointment, Billing, Inventory, MedicalRecords, Notification, Patient, Staff`. Les projets de tests d'architecture étant dans chaque `.slnx` et sans trait `Integration`, ils sont exécutés **sans modification de `ci.yml`** (constaté sur la suite locale équivalente ci-dessous ; l'exécution CI elle-même reste à constater après la PR). Le job `integration` n'est pas concerné.

## Task 4 : violations et clôture

- **Violations trouvées : aucune** sur les 7 services et Shared, conformément à l'analyse du plan. Aucun `Skip` de dette (D3) ; aucune correction de code de production nécessaire.
- **D4** : `NoValidatorRequiredAttribute` **non créé** (aucun cas réel).
- **Preuve que les règles voient les vrais types** : mutation temporaire (retrait de `sealed` sur `DeletePatientCommandHandler`) : la règle 5.A.6 de Patient échoue avec `DeletePatientCommandHandler must be sealed` ; le fichier a été restauré.
- Mises à jour : `CLAUDE.md` (commande des tests d'architecture, règle « toute nouvelle interface CQRS est ajoutée à `CqrsConventions` »), `docs/PLAN_DE_TRAVAIL.md` (5.A.1 à 5.A.6 : verts en local, CI à constater ; 5.A.7 : règle écrite, `Skip` jusqu'à la fin de l'itération 05), cases du plan cochées.

## Résultats des vérifications (24/11/2026)

| Vérification | Résultat |
| --- | --- |
| Tests d'architecture (Task 3 Step 3), toutes solutions | 0 échec ; Shared 24 + 1 ignoré, chaque service 6 + 1 ignoré |
| Suite unitaire complète (`Category!=Integration`), 9 solutions | **1054 tests : 1046 réussis, 8 ignorés (5.A.7 ×8), 0 échec** (980 de base + 74 : 25 Shared + 7 × 7 services) ; **après la revue 1 : 1069 tests, voir « Revue 1 »** |
| `dotnet build healthy.slnx` | Non applicable : fichier non modifié |
| Non-vacuité (D5) | Prouvée : `CqrsConventions` vide, espace de noms vide, service avec événements de domaine sans gestionnaire échouent (tests des règles) |

Détail des ajouts par solution : Shared 223 -> 248 ; Appointment 209 -> 216 ; Billing 104 -> 111 ; Inventory 88 -> 95 ; MedicalRecords 89 -> 96 ; Notification 47 -> 54 ; Patient 115 -> 122 ; Staff 91 -> 98 ; Gateway 14.

## Écarts au plan et décisions prises en cours de route

- **`ArchitectureRuleResult.cs`** : sixième fichier dans `Architecture/` (le plan en liste cinq), nécessaire pour tester l'échec des règles.
- **`CqrsConventions` à quatre listes** à la livraison initiale (commandes, requêtes, gestionnaires de commande, gestionnaires de requête ; **cinq** depuis la revue 1 avec `DomainEventHandlerInterfaces`, voir « Revue 1 ») au lieu de deux : permet à 5.A.6 d'exiger le bon suffixe (`CommandHandler` ou `QueryHandler`) selon la nature du gestionnaire.
- **Filtrage par espace de noms** : à la livraison initiale, les règles 5.A.1 à 5.A.3 ne visaient que les types de `<Préfixe>.<Couche>` pour que les types fautifs soient isolés par cas, au prix d'un trou (`Program`). Corrigé par la revue 1 (REV-04-003) : mode « assembly entière » par défaut, filtre conservé en option pour les tests des règles.
- 5.A.7 écrite avec `[Fact(Skip = ...)]` dans chaque projet (7 services + Shared), à activer en retirant le `Skip` à la fin de l'itération 05.
- Nommage des projets Shared : fichiers `ArchitectureRulesTests.cs` et `SharedArchitectureTests.cs` (le plan ne fixe pas de nom).

## Limites restantes

- Les règles 5.A.4 à 5.A.6 restent bornées à l'espace de noms `<Préfixe>.Application` (5.A.5 et 5.A.6) ou `DomainEvents.Handlers` (5.A.4) : un type de l'assembly Application hors de `<Préfixe>.Application` n'est pas vu par 5.A.5 et 5.A.6. Les vérifications de dépendance 5.A.1 à 5.A.3 couvrent en revanche l'assembly entière (`Program` compris).
- 5.A.4 repose sur l'espace de noms `DomainEvents.Handlers` (D6) : un gestionnaire créé ailleurs est désormais **signalé** s'il implémente une interface de `CqrsConventions.DomainEventHandlerInterfaces` (REV-04-007), mais seulement pour ces interfaces connues (`INotificationHandler<>` aujourd'hui).
- 5.A.4 détecte la dépendance à `IMessagePublisher` (champ, paramètre, appel) dans les types du namespace, pas son injection indirecte par un autre service.
- 5.A.7 inactive (`Skip`) jusqu'à la fin de l'itération 05.
- L'exécution CI des nouveaux projets reste à constater après la PR. **Levée le 01/12/2026** : CI de la PR #7 verte (constat de l'utilisateur consigné au bilan final de l'itération 08, D15) ; PR fusionnée dans `develop` (`cf558e9`, 24/11/2026). **Itération 04 close le 01/12/2026.**

## Revue 1

Revue : [iteration-04-revue-1.md](../revues/iteration-04-revue-1.md) (REV-04-001 à REV-04-009, tous « A corriger »). Les cinq points majeurs et les quatre mineurs sont traités ci-dessous ; la revue elle-même n'est pas modifiée (la colonne « Decision » y est déjà renseignée, et le suivi vit dans cette note, comme pour les itérations précédentes). Le total passe de 1054 à **1069** (Shared 263 (+15) ; les 7 services sont inchangés à 7 tests d'architecture chacun, dont 1 ignoré). Aucun test existant n'a été supprimé ni affaibli ; deux tests de Shared ont seulement vu leur construction de `CqrsConventions` adaptée à la cinquième liste (REV-04-007) et les appels des règles de couche ont reçu `restrictToLayerNamespace: true` pour continuer à isoler les types fautifs (REV-04-003).

| Point | Test rouge constaté | Correction |
| --- | --- | --- |
| REV-04-001 | Sans objet (point non comportemental : encodage et fin de fichier ; aucun test ne peut le caractériser) | 14 fichiers (`ArchitectureTests.cs` et `.csproj` des 7 services) relus en UTF-8 par inversion exacte du double encodage (UTF-8 lu comme Latin-1), CRLF conservés, saut de ligne final ajouté. Recherche de la séquence de double encodage dans les fichiers suivis : plus aucune occurrence hors `favicon.ico` (binaire) |
| REV-04-002 | `Given_NestedCommandWithoutValidator_When_CheckingRule5A5_Then_ItIsReported` : **rouge** (commande imbriquée `NestedFeature.NestedCommandWithoutValidator` non signalée) | `ApplicationTypes(service, includeNested)` : 5.A.5 inclut les imbriqués (commandes, requêtes **et** validateurs) et n'exclut que `[CompilerGenerated]` ; 5.A.6 garde l'exclusion D7. Test complémentaire `Given_NestedCommandWithNestedValidator_…` (commande et validateur imbriqués acceptés) |
| REV-04-003 | `Given_TypeOutsideLayerNamespaces_When_CheckingRule5A3OnWholeAssemblies_Then_OffenderIsReported` : **rouge** (paramètre ajouté d'abord sans effet, puis test écrit : type `Faulty.OutsideLayers.OutsideTypeDependingOnOtherService` non signalé) | `LayerRules.Check(…, restrictToLayerNamespace = true)` public ; `DomainIsIndependent`, `ApplicationDoesNotDependOnInfrastructure` et `NoDependencyOnOtherServices` prennent `restrictToLayerNamespace = false` (assembly entière, non-vacuité conservée) ; les règles Shared restent sur leur espace de noms. Les tests des types fautifs passent `true` ; le test « assembly entière » et son pendant « espace de noms de couche : non vu » documentent la différence. Aucun service réel n'est devenu rouge (D3 sans objet). Mutation : référence temporaire de `Healthy.Patient.Api` vers `Healthy.Billing.Domain` utilisée par `Program` : 5.A.3 de Patient échoue (« Program depends on a forbidden namespace »), puis fichiers restaurés |
| REV-04-004 | `Given_TypeNamedCommandOrQueryWithoutCqrsInterface_…5A5…`, `Given_ConventionsMissingResultCommandInterface_…5A5…`, `Given_TypeNamedHandlerWithoutCqrsInterface_…5A6…`, `Given_ConventionsMissingTwoArgumentHandlerInterface_…5A6…` : **rouges** (types `OrphanCommand`, `OrphanQuery`, `OrphanCommandHandler`, `OrphanQueryHandler` non signalés ; interface oubliée non détectée) | Contrôle de complétude `UnrecognisedByName` : 5.A.5 signale tout type concret `*Command` / `*Query` n'implémentant aucune interface de commande/requête de `CqrsConventions`, 5.A.6 tout `*CommandHandler` / `*QueryHandler` sans interface de handler (message « X looks like a command but implements no interface declared in CqrsConventions »). Exclusions D7 de chaque règle respectées. Aucun faux positif sur les 7 services. Mutation : retrait de `typeof(ICommand<>)` puis de `typeof(ICommandHandler<,>)` de `CqrsConventions.Default` : les tests 5.A.5 / 5.A.6 de Billing et Patient **échouent** (ils restaient verts auparavant), de même qu'au moins un test de Shared à chaque fois ; état restauré. Mention ajoutée au plan de l'itération 05 (Task 3 Step 6) |
| REV-04-005 | Les nouveaux tests sur `ICommand<T>` et `ICommandHandler<,>` sont **verts d'emblée** (la détection fonctionnait) ; la preuve de leur utilité est la mutation ci-contre | Types `CleanResultCommand` (+ validateur, gestionnaire d'arité 2), `ResultCommandWithoutValidator` et `ResultCommandRunner` (gestionnaire d'arité 2 mal nommé et non scellé) ; tests `Given_ResultCommandWithoutValidator_…`, `Given_UnsealedMisnamedHandlerWithTwoTypeArguments_…`. Mutations rejouées : retrait de `ICommand<>`, de `ICommandHandler<,>` (deux variantes), de `IQuery<>` et de `IQueryHandler<,>` de `Default` : au moins un test de Shared échoue à chaque fois ; état normal vert |
| REV-04-006 | Tests complétés **verts d'emblée** (les listes étaient correctes, seule la preuve manquait) ; preuve par mutation | Types fautifs ajoutés pour chaque espace de noms interdit (Infrastructure, Api, `Healthy.Shared.Application`, `Healthy.Shared.Infrastructure`, `Healthy.Shared.Web` pour 5.A.1 ; Api, Shared.Infrastructure, Shared.Web pour 5.A.2) ; listes rendues publiques (`DomainForbiddenNamespaces`, `ApplicationForbiddenNamespaces`, `SharedDomainForbiddenNamespaces`, `SharedApplicationForbiddenNamespaces`) et testées avec leur cardinalité ; règles Shared prouvées en échec via `LayerRules.Check` sur `Faulty.SharedDomain` / `Faulty.SharedApplication`. Mutation : retrait un à un de chacune des 21 entrées des quatre listes : au moins un test échoue à chaque fois ; état restauré |
| REV-04-007 | `Given_DomainEventHandlerOutsideHandlersNamespace_When_CheckingRule5A4_Then_OffenderIsReported` : **rouge** (`MisplacedDomainEventHandler` non signalé) | `typeof(IMessagePublisher).FullName!` au lieu de la chaîne. Détection optionnelle de la revue implémentée : `CqrsConventions` reçoit une cinquième liste `DomainEventHandlerInterfaces` (`INotificationHandler<>` par défaut ; l'itération 05 y ajoutera `IDomainEventHandler<>`) et 5.A.4 signale tout type de l'assembly Application qui l'implémente hors de `DomainEvents.Handlers`. Aucun type concerné dans les 7 services |
| REV-04-008 | Sans objet (message de `Skip`) | Message : « …fails today because the Application, Infrastructure and Api layers still reference MediatR. » dans les 7 services ; `grep "every layer"` vide (libellé encore inexact : corrigé par REV-04-010, voir « Revue 2 ») |
| REV-04-009 | Sans objet (documentation) | Note : commits réels (`62e30c8`, `68d2dd7`, `beb8d80`), baseline 980 rattachée à l'état après l'itération 03, mentions d'un travail non commité retirées ; ligne 04 ajoutée au tableau « Statut » de `docs/realisation/README.md` (ligne générique ramenée à « 05 à 08 ») et alignée dans `planning/README.md` ; sections « Écarts » et « Limites restantes » mises à jour |

### Écarts et décisions de la revue 1

- **REV-04-003** : le paramètre est `restrictToLayerNamespace` (faux par défaut) sur les trois règles de couche ; `LayerRules.Check` est devenue publique (défaut `true`) pour permettre les tests des règles Shared (REV-04-006). Les règles Shared gardent leur filtre par espace de noms (`Healthy.Shared.Domain`, `Healthy.Shared.Application`), car leurs assemblies contiennent d'autres espaces de noms légitimes.
- **REV-04-006** : `Healthy.Shared.ArchitectureTests` référence désormais `Healthy.Shared.Web` (nécessaire pour prouver l'interdiction de `Healthy.Shared.Web` ; ce projet ne contient que des classes statiques, la référence passe par `typeof`). Ajout de test uniquement, aucune dépendance de production.
- **REV-04-007** : `CqrsConventions` a un cinquième paramètre obligatoire ; `DomainEventHandlersUseOutbox` prend un paramètre optionnel `conventions` (défaut `CqrsConventions.Default`), les appels des services sont inchangés. Le contrôle est limité aux interfaces listées : un handler d'événement de domaine d'un nouveau type d'interface non déclarée reste invisible (même discipline que pour les interfaces CQRS).
- **REV-04-004** : le contrôle par le nom suppose la convention de nommage du dépôt (41 commandes/requêtes, 41 handlers, constatés sans faux positif) ; un type de transport nommé `*Command` ou `*Query` sans être une commande devrait être renommé.

## Revue 2

Revue : [iteration-04-revue-2.md](../revues/iteration-04-revue-2.md) (REV-04-010 à REV-04-013, quatre points mineurs, tous « A corriger » ; les points de la revue 1 y sont confirmés soldés). La revue n'est pas modifiée. Le total passe de 1069 à **1071** (Shared 263 -> 265 : +2 tests ; les 7 services sont inchangés à 7 tests d'architecture chacun, dont 1 ignoré). Aucun test existant n'a été supprimé ni affaibli.

| Point | Test rouge / preuve | Correction |
| --- | --- | --- |
| REV-04-010 | Sans objet (message de `Skip`, non comportemental) ; recherche : `git grep "Infrastructure and Api layers"` ne trouve plus aucune occurrence dans le code (seule reste la citation historique de l'ancien libellé dans le tableau de la revue 1 ci-dessus) ; `git grep -c "Application and Api layers"` renvoie 1 par fichier, pour les 7 services | Message du `Skip` de 5.A.7 : « …fails today because the Application and Api layers still reference MediatR. » dans les 7 services (UTF-8 sans BOM, CRLF et saut de ligne final conservés) |
| REV-04-011 | `Given_TypeOutsideLayerNamespaces_When_CheckingRule5A1OnWholeAssemblies_…` et `…5A2OnWholeAssemblies_…` : verts d'emblée (le défaut est correct), **preuve par mutation** : défaut de `restrictToLayerNamespace` passé à `true` sur `DomainIsIndependent` et `ApplicationDoesNotDependOnInfrastructure` : les **deux nouveaux tests sont rouges** (assertions `ShouldContain` des lignes 49 et 95), puis défaut restauré à `false` (diff contre la sauvegarde : seules les modifications voulues ci-dessous) | Nouveau type fautif `Faulty.OutsideLayers.OutsideTypeDependingOnEntityFramework` (dépend de `DbContext`, interdit en 5.A.1 comme en 5.A.2) ; les deux tests appellent la règle **sans** `restrictToLayerNamespace`. Défaut inverse de `LayerRules.Check` : l'argument `restrictToLayerNamespace` est rendu **obligatoire** (plus de défaut `true`) ; les deux seuls appelants (tests des règles Shared, `ArchitectureRulesTests.cs`) passent désormais `restrictToLayerNamespace: true` explicitement, donc comportement identique ; les règles Shared de `LayerRules` le passaient déjà ; aucun vrai service ni test ne change de comportement (suite verte, nombres inchangés) |
| REV-04-012 | Sans objet (documentation et commentaire) ; `grep "quatre listes\|22 tests"` ne renvoie plus que des mentions explicitement historiques | Note : `CqrsConventions` à cinq listes, D7 limitée à 5.A.6 pour les types imbriqués (5.A.5 les inclut), `ArchitectureRulesTests.cs` : 22 tests à la livraison puis 39, filtre `restrictToLayerNamespace` décrit, ligne REV-04-008 de la revue 1 renvoyant à REV-04-010 ; `Faulty/FaultyTypes.cs:2-4` : commentaire aligné sur le code |
| REV-04-013 | Sans objet (plan, aucun code) | `planning/iteration-05-remplacement-mediatr.md`, Task 13 : Files et Step 1 complétés (retrait des interfaces de `Common` et de `INotificationHandler<>` / `using MediatR` de `CqrsConventions.Default`, `IDomainEventHandler<>` conservé ; réécriture des types fautifs de `FaultyTypes.cs` dont `MisplacedDomainEventHandler` sur `Cqrs` / `IDomainEventHandler<>`, sans supprimer de cas ; faux type `MediatR.IMediator` dans `Faulty/FakeMediatR.cs` de l'assembly de tests pour garder la preuve de 5.A.7) ; Step 3 : `git grep` avec exclusion des deux répertoires de règles et de preuves, vérification séparée du `PackageReference` ; critère d'acceptation « Aucune référence à `MediatR` » assorti de la même exception |

### Écarts et décisions de la revue 2

- **REV-04-011** : l'option « rendre obligatoire » a été retenue pour `Check` plutôt qu'un alignement du défaut sur `false`, car les règles Shared exigent `true` : un défaut ne conviendrait à aucun des deux usages.
- **REV-04-013** : exclusion du `git grep` au niveau des répertoires (et non du seul faux type), car les règles et leurs preuves contiennent aussi les chaînes `MediatR` (constantes, noms `DomainDependsOnMediatR`). Le grep de la Task 5 Step 4 (`"Healthy.Billing/*"`) matchera le message du `Skip` de 5.A.7 de Billing tant que le `Skip` existe : la commande de la Task 5 Step 4 exclut donc désormais `Healthy.Billing/tests/Healthy.Billing.ArchitectureTests` (modifié le 24/11/2026 lors de la relecture du traitement de la revue 2).

### Vérifications (24/11/2026)

| Vérification | Résultat |
| --- | --- |
| Tests d'architecture, 8 solutions | 0 échec ; Shared 41 + 1 ignoré (39 tests de règles + 3 tests Shared, dont 1 ignoré), chaque service 6 + 1 ignoré |
| Suite unitaire (`Category!=Integration`), 9 solutions | **1071 tests, 0 échec, 8 ignorés** : Shared 265, Gateway 14, Appointment 216, Billing 111, Inventory 95, MedicalRecords 96, Notification 54, Patient 122, Staff 98 (1069 + 2) |
| `git diff -- '*/src/*'` | Vide : aucun code de production modifié |
