# Iteration 04 - Notes de realisation

Tests d'architecture : les règles de dépendance entre couches et les conventions du projet (outbox, validateur par commande ou requête, handlers `sealed`) sont vérifiées automatiquement, avant la migration MediatR de l'itération 05. Plan : [planning/iteration-04-tests-architecture.md](../../../planning/iteration-04-tests-architecture.md).

## Decisions initiales

**Référence de base** : `f682e6f` (fusion de la PR #6 `iteration/03_autorisation_tests_api` dans `develop`). Elle délimite le diff à relire. Le plan a été **révisé le 24/11/2026 avant démarrage** (relecture du plan contre le code) et n'est **pas encore commité** à cette date : il figure comme modification non commitée de `planning/iteration-04-tests-architecture.md`. Le plan de l'itération 05 a été ajusté le même jour (D1 avec `ICommandHandler<TCommand>`, Task 3 Step 6, Task 6, Task 13, risques).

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

`foreach … dotnet test <solution> --filter "Category!=Integration"` sur les 9 solutions (hors `healthy.slnx` et E2E), **avant** toute modification de code : **980 tests, 0 échec, 0 ignoré**.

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

La baseline de référence pour cette itération est **980** (946 à la base de l'itération 03, augmentée par les tests livrés par cette itération) ; le nombre de tests unitaires ne doit pas baisser, sauf justification écrite. Exécution dans le dépôt, sans modification de code.

## Avancement des tâches

| Tâche | Statut |
| --- | --- |
| Task 1 : note et section README | Fait |
| Task 2 : règles partagées | Fait |
| Task 3 : projets de tests par service | Fait |
| Task 4 : violations éventuelles et clôture | Fait (point d'arrêt unique du plan atteint ; aucun commit) |

## Task 2 : règles partagées

Livré dans `Healthy.Shared/tests/Healthy.Shared.Testing/Architecture/` (NetArchTest.Rules 1.3.2 ajouté à `Healthy.Shared.Testing.csproj`, commentaire d'en-tête mis à jour, référence de projet explicite vers `Healthy.Shared.Application`) :

| Fichier | Contenu |
| --- | --- |
| `ServiceAssemblies.cs` | record : préfixe d'espace de noms, assemblies Domain / Application / Infrastructure / Api, `HasDomainEvents` ; espaces de noms dérivés et liste des 7 préfixes de services |
| `CqrsConventions.cs` | record (D5) : interfaces de commande, de requête, de gestionnaire de commande, de gestionnaire de requête ; `Default` = interfaces de `Healthy.Shared.Application.Common` ; détection par interface générique ouverte |
| `LayerRules.cs` | 5.A.1, 5.A.2, 5.A.3 + règles Shared (Domain, Application) |
| `MessagingRules.cs` | 5.A.4 (D6) et 5.A.7 (`NoMediatRDependency`) |
| `ConventionRules.cs` | 5.A.5 et 5.A.6 par réflexion (D7 : types imbriqués et `[CompilerGenerated]` exclus) |
| `ArchitectureRuleResult.cs` | résultat d'une règle (`IsSuccessful`, `Failures`, `ThrowIfFailed()`) |

Principe : chaque règle renvoie un résultat au lieu de lever directement, ce qui permet de tester son **échec** sur des types fautifs ; les tests de service appellent `ThrowIfFailed()`. Chaque règle ne vise que les types de l'espace de noms de sa couche (`<Préfixe>.Domain`, etc.) et échoue si cet ensemble est vide (non-vacuité) ; 5.A.4 n'exige des types que si `HasDomainEvents` (tous sauf Notification), 5.A.5 et 5.A.6 exigent au moins une commande/requête, respectivement un gestionnaire.

Tests des règles : `Healthy.Shared.ArchitectureTests/ArchitectureRulesTests.cs` (22 tests) sur les types fautifs du dossier `Faulty/` : dépendance interdite vers une autre couche, EF Core, MediatR, un autre service ; handler utilisant `IMessagePublisher` ; commande et requête sans validateur ; handler non `sealed` ou mal nommé ; validateur mal nommé ; cas propre (gestionnaire `async`, donc machine d'état imbriquée) ; `CqrsConventions` vide, espace de noms vide, service sans gestionnaire alors que `HasDomainEvents`. Les types fautifs vivent dans l'assembly de tests de Shared, qui n'est jamais passée aux règles appliquées aux vrais services, et dans des espaces de noms distincts `Faulty.<Cas>.<Couche>` sur lesquels les règles filtrent.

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
| Suite unitaire complète (`Category!=Integration`), 9 solutions | **1054 tests : 1046 réussis, 8 ignorés (5.A.7 ×8), 0 échec** (980 de base + 74 : 25 Shared + 7 × 7 services) |
| `dotnet build healthy.slnx` | Non applicable : fichier non modifié |
| Non-vacuité (D5) | Prouvée : `CqrsConventions` vide, espace de noms vide, service avec événements de domaine sans gestionnaire échouent (tests des règles) |

Détail des ajouts par solution : Shared 223 -> 248 ; Appointment 209 -> 216 ; Billing 104 -> 111 ; Inventory 88 -> 95 ; MedicalRecords 89 -> 96 ; Notification 47 -> 54 ; Patient 115 -> 122 ; Staff 91 -> 98 ; Gateway 14.

## Écarts au plan et décisions prises en cours de route

- **`ArchitectureRuleResult.cs`** : sixième fichier dans `Architecture/` (le plan en liste cinq), nécessaire pour tester l'échec des règles.
- **`CqrsConventions` à quatre listes** (commandes, requêtes, gestionnaires de commande, gestionnaires de requête) au lieu de deux : permet à 5.A.6 d'exiger le bon suffixe (`CommandHandler` ou `QueryHandler`) selon la nature du gestionnaire.
- **Filtrage par espace de noms** : les règles 5.A.1 à 5.A.3 ne visent que les types de `<Préfixe>.<Couche>` (et non toute l'assembly) pour que les types fautifs soient isolés par cas ; un type placé hors de cet espace de noms échapperait donc à la règle (voir limites).
- 5.A.7 écrite avec `[Fact(Skip = ...)]` dans chaque projet (7 services + Shared), à activer en retirant le `Skip` à la fin de l'itération 05.
- Nommage des projets Shared : fichiers `ArchitectureRulesTests.cs` et `SharedArchitectureTests.cs` (le plan ne fixe pas de nom).

## Limites restantes

- Un type d'un service placé hors de son espace de noms de couche (par exemple `Program` en espace de noms global, ou un espace de noms mal nommé) n'est pas contrôlé par 5.A.1 à 5.A.3 ; la non-vacuité garantit seulement qu'au moins un type est vérifié par couche.
- 5.A.4 repose sur l'espace de noms `DomainEvents.Handlers` (D6) : un gestionnaire d'événement de domaine créé ailleurs n'est pas vu.
- 5.A.4 détecte la dépendance à `IMessagePublisher` (champ, paramètre, appel) dans les types du namespace, pas son injection indirecte par un autre service.
- 5.A.7 inactive (`Skip`) jusqu'à la fin de l'itération 05.
- L'exécution CI des nouveaux projets reste à constater après la PR.
