# Iteration 04 - Tests d'architecture

**Goal:** Les règles de dépendance entre couches et les conventions du projet sont vérifiées automatiquement, avant la migration MediatR qui va remanier toutes les couches Application.
**Architecture:** Un projet `Healthy.<S>.ArchitectureTests` par service, qui s'appuie sur une bibliothèque de règles partagée dans `Healthy.Shared/tests/Healthy.Shared.Testing/Architecture/`.
**Tech Stack:** NetArchTest.Rules 1.3.2 (MIT), xUnit, Shouldly.
**Reference executable:** les assemblies Domain / Application / Infrastructure / Api des 7 services ; contrats : `CLAUDE.md` (conventions), `docs/PLAN_DE_TRAVAIL.md` § 5.A.

## Analyse de l'itération précédente

Cette itération ne dépend que de l'itération 00 ; elle peut se dérouler en parallèle de 01 à 03.

**État au 24/11/2026 (relecture du plan avant démarrage) :**

- L'itération 00 est close. L'itération 03 est fusionnée dans `develop` (PR #6, `f682e6f`) mais pas close : le cas manuel CT-03-006 reste à jouer. Cela ne bloque pas l'itération 04.
- Branche : `iteration/04-tests-architecture`, depuis `develop`.
- Relevé du code, règle par règle :

| Règle | Constat sur `develop` | Violation attendue |
| --- | --- | --- |
| 5.A.1 | Les 7 projets Domain ne référencent que `Healthy.Shared.Domain` (ni MediatR, ni EF) | Aucune |
| 5.A.2 | Aucun `using Microsoft.EntityFrameworkCore` dans les 7 couches Application | Aucune |
| 5.A.3 | Aucune `ProjectReference` d'un service vers un autre | Aucune |
| 5.A.4 | 16 handlers d'événements de domaine, tous dans `*.Application.DomainEvents.Handlers` ; `IMessagePublisher` n'est utilisé que dans `Infrastructure/DependencyInjection.cs` | Aucune |
| 5.A.5 | 41 commandes et requêtes, 41 `AbstractValidator<T>` correspondants | Aucune |
| 5.A.6 | 41 handlers, tous `sealed` et suffixés `CommandHandler` / `QueryHandler` ; validateurs suffixés `Validator` | Aucune |

- Les interfaces réellement présentes dans `Healthy.Shared.Application.Common` sont `ICommand`, `ICommand<T>`, `IQuery<T>`, `ICommandHandler<TCommand>` (arité 1, utilisée par 6 handlers d'Appointment et de Notification), `ICommandHandler<,>` et `IQueryHandler<,>`.
- Les tests d'architecture ne portent pas le trait `Integration` : le job `backend` de `.github/workflows/ci.yml` les exécute sans modification. Le job `integration` n'est pas concerné.
- Conséquence : les tests devraient être verts dès leur première exécution. Le vrai risque n'est pas la violation, mais la **règle qui ne vérifie rien** (voir D5) : l'itération 05 introduit de nouvelles interfaces CQRS et un nouveau type de handler d'événement de domaine.

## Objectif

Livrer les règles 5.A.1 à 5.A.6. La règle 5.A.7 (aucune référence à MediatR) est préparée mais n'est activée qu'en fin d'itération 05.

## Périmètre

**Inclus :** règles de dépendance, conventions de nommage, outbox obligatoire, validateur par commande/requête, handlers `sealed`.

**Exclus :** front (règles ESLint éventuelles à l'itération 07).

### Choix de cadrage

| ID | Décision | Alternatives | Justification |
| --- | --- | --- | --- |
| D1 | NetArchTest.Rules | ArchUnitNET (Apache 2.0, plus riche mais plus verbeux) | API fluide simple, suffisante pour ces règles ; licence MIT |
| D2 | Règles écrites une fois dans `Healthy.Shared.Testing/Architecture/`, paramétrées par les assemblies du service | Copier les règles dans chaque service ; projet séparé `Healthy.Shared.Testing.Architecture` | Un seul endroit à maintenir. Coût accepté : les projets de tests d'architecture chargent aussi les dépendances d'intégration de `Healthy.Shared.Testing` (Testcontainers, EF, Mvc.Testing) |
| D3 | Violation existante = test marqué `Skip` avec un identifiant de dette dans la note, jamais supprimé | Corriger tout de suite | Garder l'itération courte ; la dette reste visible |
| D4 | **Révisée le 24/11/2026.** La règle 5.A.5 est stricte. L'attribut `[NoValidatorRequired]` n'est créé qu'au premier cas réel, avec justification en commentaire et décision consignée dans la note | Créer l'attribut d'emblée | Les 41 commandes et requêtes ont déjà un validateur : un attribut sans usage serait du code de production mort |
| D5 | Les interfaces ciblées (commandes, requêtes, handlers) sont **des paramètres** des règles (`CqrsConventions`), et chaque règle vérifie qu'elle s'applique à **au moins un type** (non-vacuité) | Interfaces codées en dur | L'itération 05 ajoute `Healthy.Shared.Application.Cqrs.*` à côté de `Common.*` : une règle codée en dur sur `Common.*` passerait au vert sans rien vérifier dans les services migrés |
| D6 | La règle 5.A.4 identifie les handlers d'événements de domaine par leur **espace de noms** `*.Application.DomainEvents.Handlers` | Par l'interface `INotificationHandler<DomainEventNotification<T>>` | L'interface est un type MediatR, remplacé par `IDomainEventHandler<T>` à l'itération 05 ; l'espace de noms ne change pas |
| D7 | Les types générés par le compilateur (`[CompilerGenerated]`, machines d'état `async`, closures) et les types imbriqués sont exclus des règles de nommage et de `sealed` | Aucune exclusion | Évite les faux positifs |

## Livrables

| Livrable | Chemin cible | Résultat attendu |
| --- | --- | --- |
| Règles partagées | `Healthy.Shared/tests/Healthy.Shared.Testing/Architecture/` | `ServiceAssemblies`, `CqrsConventions`, `LayerRules`, `ConventionRules`, `MessagingRules` |
| Tests par service | `Healthy.<S>/tests/Healthy.<S>.ArchitectureTests/` (×7) + Shared | Règles exécutées pour chaque service |
| Attribut (conditionnel) | `Healthy.Shared/src/Healthy.Shared.Application/Common/NoValidatorRequiredAttribute.cs` | Seulement si un cas réel apparaît (D4) |

## Tâches principales

### Task 1: Initialiser la trace de réalisation de l'itération 04

- [x] **Step 1:** Note `iteration-04.md` et section dans `docs/realisation/README.md`.

### Task 2: Écrire les règles partagées

**Files:** Create `Healthy.Shared/tests/Healthy.Shared.Testing/Architecture/{ServiceAssemblies,CqrsConventions,LayerRules,ConventionRules,MessagingRules}.cs` ; Modify `Healthy.Shared/tests/Healthy.Shared.Testing/Healthy.Shared.Testing.csproj` (+ NetArchTest.Rules 1.3.2, commentaire d'en-tête : fixtures d'intégration **et** règles d'architecture)

- [x] **Step 1:** Paramètres :
  - `ServiceAssemblies` (record) : assemblies Domain, Application, Infrastructure, Api, et préfixe d'espace de noms du service (`Healthy.Patient`, …).
  - `CqrsConventions` (record, D5) : listes des interfaces de commande / requête (`ICommand`, `ICommand<>`, `IQuery<>`) et de handler (`ICommandHandler<>`, `ICommandHandler<,>`, `IQueryHandler<,>`). Une instance par défaut décrit les interfaces de `Healthy.Shared.Application.Common` ; l'itération 05 y ajoute celles de `Cqrs`.
  - NetArchTest ne gère pas les jokers (`*.Application`) : les espaces de noms interdits sont des **listes explicites** construites à partir de `ServiceAssemblies`, et incluent `Healthy.Shared.Infrastructure` et `Healthy.Shared.Web`.
- [x] **Step 2:** Règles :
  - **5.A.1** : Domain ne dépend ni de `<Préfixe>.Application`, `<Préfixe>.Infrastructure`, `<Préfixe>.Api`, ni de `Healthy.Shared.Application`, `Healthy.Shared.Infrastructure`, `Healthy.Shared.Web`, `Microsoft.EntityFrameworkCore`, `MediatR`.
  - **5.A.2** : Application ne dépend ni de `<Préfixe>.Infrastructure`, `<Préfixe>.Api`, ni de `Healthy.Shared.Infrastructure`, `Healthy.Shared.Web`, `Microsoft.EntityFrameworkCore`.
  - **5.A.3** : aucune assembly d'un service ne dépend d'un autre service (préfixes des 6 autres services).
  - **5.A.4** (D6) : les types de l'espace de noms `<Préfixe>.Application.DomainEvents.Handlers` ne dépendent pas de `IMessagePublisher`. Non-vacuité : au moins un type dans cet espace de noms quand le service a des événements de domaine (tous sauf Notification).
  - **5.A.5** : pour chaque type concret implémentant une interface de commande / requête de `CqrsConventions`, il existe un `AbstractValidator<T>` dans l'assembly Application. Règle écrite par réflexion (NetArchTest ne sait pas exprimer « il existe un type associé »). Non-vacuité : au moins une commande trouvée.
  - **5.A.6** : les classes implémentant une interface de handler de `CqrsConventions` (arités 1 et 2) se terminent par `CommandHandler` / `QueryHandler` et sont `sealed` ; les classes dérivant d'`AbstractValidator<>` se terminent par `Validator`. Exclusions D7. Non-vacuité : au moins un handler trouvé.
  - **5.A.7** (préparée, non activée) : aucune assembly ne dépend de `MediatR`.
- [x] **Step 3:** Tests des règles elles-mêmes, dans `Healthy.Shared.ArchitectureTests` : chaque règle échoue sur un type fautif écrit pour le test (dépendance interdite, handler non `sealed`, commande sans validateur, `CqrsConventions` vide → échec de non-vacuité).

### Task 3: Projets de tests par service

**Files:** Create `Healthy.<S>/tests/Healthy.<S>.ArchitectureTests/{csproj, ArchitectureTests.cs}` pour les 7 services, plus `Healthy.Shared/tests/Healthy.Shared.ArchitectureTests/` ; Modify les `.slnx`

- [x] **Step 1:** Une classe par service, une méthode `[Fact]` par règle. Chaque `Healthy.<S>.ArchitectureTests.csproj` référence le projet `Healthy.<S>.Api` (qui charge transitivement Domain, Application et Infrastructure) et `Healthy.Shared.Testing` ; les assemblies sont obtenues par un type marqueur de chaque couche (`typeof(<Type>).Assembly`).
- [x] **Step 2:** Shared : `Healthy.Shared.Domain` ne dépend ni de `Healthy.Shared.Application`, `Healthy.Shared.Infrastructure`, `Healthy.Shared.Web`, ni d'EF Core ou de MediatR ; `Healthy.Shared.Application` ne dépend ni de `Healthy.Shared.Infrastructure`, `Healthy.Shared.Web`, ni d'EF Core. Plus les tests des règles (Task 2, Step 3).
- [x] **Step 3: Vérifier**
  Run:

  ```powershell
  foreach ($s in git ls-files '*.slnx' | ? { $_ -notin 'healthy.slnx','Healthy.E2E/Healthy.E2E.slnx' }) { dotnet test $s --filter "FullyQualifiedName~ArchitectureTests" }
  ```

  Expected: vert (aucune violation attendue, voir l'analyse ci-dessus), ou violations marquées `Skip` avec un identifiant de dette (D3). La solution Gateway n'a pas de test d'architecture : VSTest l'indique sans échouer.
- [x] **Step 4:** Vérifier que le job `backend` de la CI exécute les nouveaux projets (aucune modification de `ci.yml` attendue : filtre `Category!=Integration`) et le consigner dans la note.

### Task 4: Traiter les violations éventuelles et clôturer

- [x] **Step 1:** Corriger les violations triviales : `sealed` manquant, nommage. Les autres sont consignées dans « Limites restantes ».
- [x] **Step 2:** Mettre à jour `CLAUDE.md` (commande des tests d'architecture ; règle : toute nouvelle interface CQRS est ajoutée à `CqrsConventions`), la note et les statuts (5.A.1 à 5.A.6).

## Dépendances

Itération 00 close.

## Critères d'acceptation

- [x] Règles 5.A.1 à 5.A.6 exécutées pour les 7 services et Shared.
- [x] Toute violation est soit corrigée, soit en `Skip` avec un identifiant de dette.
- [x] Les règles 5.A.4 à 5.A.6 échouent quand elles ne trouvent aucun type à vérifier (non-vacuité, D5).
- [x] Chaque règle est prouvée par un test qui la fait échouer sur un type fautif (Task 2, Step 3).
- [x] Règle 5.A.7 écrite, activable par la suppression d'un `Skip`.

## Tests et validations

Voir Task 3, Step 2, puis exécution complète de toutes les solutions.

## Risques

| Risque | Impact | Mitigation |
| --- | --- | --- |
| Règle vide : elle ne trouve aucun type (interfaces déplacées à l'itération 05, espace de noms renommé) et reste verte sans rien vérifier | Garde-fou inopérant pendant la migration MediatR | Interfaces en paramètre et contrôle de non-vacuité (D5) ; tests des règles sur des types fautifs |
| Faux positifs (types générés par le compilateur, types imbriqués) | Bruit, `Skip` injustifiés | Exclusions D7 |
| Règle 5.A.4 difficile à exprimer (distinguer domaine et intégration) | Couverture partielle | Espace de noms `DomainEvents.Handlers` (D6), stable avant et après l'itération 05 |

## Décision de sortie

Clôture quand les tests d'architecture sont verts et que leur non-vacuité est prouvée. Ils servent de garde-fou à l'itération 05.

## Exécution proposée

- **Point d'arrêt unique : tâches 1 à 4.**
