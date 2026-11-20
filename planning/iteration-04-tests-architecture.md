# Iteration 04 - Tests d'architecture

**Goal:** Les règles de dépendance entre couches et les conventions du projet sont vérifiées automatiquement, avant la migration MediatR qui va remanier toutes les couches Application.
**Architecture:** Un projet `Healthy.<S>.ArchitectureTests` par service, qui s'appuie sur une bibliothèque de règles partagée dans `Healthy.Shared/tests/Healthy.Shared.Testing/Architecture/`.
**Tech Stack:** NetArchTest.Rules 1.3.2 (MIT), xUnit, Shouldly.
**Reference executable:** les assemblies Domain / Application / Infrastructure / Api des 7 services ; contrats : `CLAUDE.md` (conventions), `docs/PLAN_DE_TRAVAIL.md` § 5.A.

## Analyse de l'itération précédente

Cette itération ne dépend que de l'itération 00 ; elle peut se dérouler en parallèle de 01 à 03.

(À compléter avant démarrage.)

## Objectif

Livrer les règles 5.A.1 à 5.A.6. La règle 5.A.7 (aucune référence à MediatR) est préparée mais n'est activée qu'en fin d'itération 05.

## Périmètre

**Inclus :** règles de dépendance, conventions de nommage, outbox obligatoire, validateur par commande/requête, handlers `sealed`.

**Exclus :** front (règles ESLint éventuelles à l'itération 07).

### Choix de cadrage

| ID | Décision | Alternatives | Justification |
| --- | --- | --- | --- |
| D1 | NetArchTest.Rules | ArchUnitNET (Apache 2.0, plus riche mais plus verbeux) | API fluide simple, suffisante pour ces règles ; licence MIT |
| D2 | Règles écrites une fois dans `Healthy.Shared.Testing/Architecture/LayerRules.cs`, paramétrées par les assemblies du service | Copier les règles dans chaque service | Un seul endroit à maintenir |
| D3 | Violation existante = test marqué `Skip` avec un identifiant de dette dans la note, jamais supprimé | Corriger tout de suite | Garder l'itération courte ; la dette reste visible |
| D4 | La règle « validateur par commande » est contournable par l'attribut `[NoValidatorRequired]` (avec justification en commentaire) | Règle stricte | Certaines commandes sans paramètre n'ont rien à valider |

## Livrables

| Livrable | Chemin cible | Résultat attendu |
| --- | --- | --- |
| Règles partagées | `Healthy.Shared/tests/Healthy.Shared.Testing/Architecture/` | `LayerRules`, `ConventionRules`, `MessagingRules` |
| Tests par service | `Healthy.<S>/tests/Healthy.<S>.ArchitectureTests/` (×7) + Shared | Règles exécutées pour chaque service |
| Attribut | `Healthy.Shared/src/Healthy.Shared.Application/Common/NoValidatorRequiredAttribute.cs` | D4 |

## Tâches principales

### Task 1: Initialiser la trace de réalisation de l'itération 04

- [ ] **Step 1:** Note `iteration-04.md` et section dans `docs/realisation/README.md`.

### Task 2: Écrire les règles partagées

**Files:** Create `Healthy.Shared/tests/Healthy.Shared.Testing/Architecture/{LayerRules,ConventionRules,MessagingRules,ServiceAssemblies}.cs`

- [ ] **Step 1:** `ServiceAssemblies` (record) : Domain, Application, Infrastructure, Api, préfixe d'espace de noms.
- [ ] **Step 2:** Règles :
  - **5.A.1** : Domain ne dépend pas de `*.Application`, `*.Infrastructure`, `*.Api`, `Microsoft.EntityFrameworkCore`, `MediatR`.
  - **5.A.2** : Application ne dépend pas de `*.Infrastructure`, `*.Api`, `Microsoft.EntityFrameworkCore` (vérifier l'existant : si Application référence EF, consigner l'écart selon D3).
  - **5.A.3** : aucune assembly d'un service ne dépend d'un autre service (liste des 7 préfixes).
  - **5.A.4** : les types d'Application dont le nom se termine par `EventHandler` et qui gèrent un **événement de domaine** ne dépendent pas de `IMessagePublisher`.
  - **5.A.5** : pour chaque type implémentant `ICommand`, `ICommand<>` ou `IQuery<>`, il existe un `AbstractValidator<T>` (sauf `[NoValidatorRequired]`).
  - **5.A.6** : les classes implémentant `ICommandHandler<,>` ou `IQueryHandler<,>` se terminent par `CommandHandler` / `QueryHandler` et sont `sealed` ; les validateurs se terminent par `Validator`.
  - **5.A.7** (préparée, non activée) : aucune assembly ne dépend de `MediatR`.

### Task 3: Projets de tests par service

**Files:** Create `Healthy.<S>/tests/Healthy.<S>.ArchitectureTests/{csproj, ArchitectureTests.cs}` pour les 7 services, plus `Healthy.Shared/tests/Healthy.Shared.ArchitectureTests/` (Shared.Domain sans dépendance d'infrastructure) ; Modify les `.slnx`

- [ ] **Step 1:** Une classe par service, une méthode `[Fact]` par règle.
- [ ] **Step 2: Vérifier**
  Run:

  ```powershell
  foreach ($s in git ls-files '*.slnx' | ? { $_ -notin 'healthy.slnx','Healthy.E2E/Healthy.E2E.slnx' }) { dotnet test $s --filter "FullyQualifiedName~ArchitectureTests" }
  ```

  Expected: vert, ou violations marquées `Skip` avec un identifiant de dette (D3).

### Task 4: Traiter les violations simples et clôturer

- [ ] **Step 1:** Corriger les violations triviales : `sealed` manquant, nommage. Les autres sont consignées dans « Limites restantes ».
- [ ] **Step 2:** Mettre à jour `CLAUDE.md` (commande des tests d'architecture), la note et les statuts (5.A.1 à 5.A.6).

## Dépendances

Itération 00 close.

## Critères d'acceptation

- [ ] Règles 5.A.1 à 5.A.6 exécutées pour les 7 services et Shared.
- [ ] Toute violation est soit corrigée, soit en `Skip` avec un identifiant de dette.
- [ ] Règle 5.A.7 écrite, activable par la suppression d'un `Skip`.

## Tests et validations

Voir Task 3, Step 2, puis exécution complète de toutes les solutions.

## Risques

| Risque | Impact | Mitigation |
| --- | --- | --- |
| Faux positifs (types générés, migrations) | Bruit | Exclure les espaces de noms `*.Migrations` |
| Règle 5.A.4 difficile à exprimer (distinguer domaine et intégration) | Couverture partielle | S'appuyer sur l'espace de noms `DomainEvents.Handlers` |

## Décision de sortie

Clôture quand les tests d'architecture sont verts. Ils servent de garde-fou à l'itération 05.

## Exécution proposée

- **Point d'arrêt unique : tâches 1 à 4.**
