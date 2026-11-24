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
| Task 2 : règles partagées | À faire |
| Task 3 : projets de tests par service | À faire |
| Task 4 : violations éventuelles et clôture | À faire |

## Limites restantes

Aucune à ce stade.
