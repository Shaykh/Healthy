# Iteration 00 - Notes de realisation

Mise en place des règles de travail, du catalogue d'événements et d'un harnais de tests d'intégration (PostgreSQL + RabbitMQ en conteneurs), sans modifier le comportement applicatif.

## Decisions initiales

**Référence de base** : `21f70dbd4fa9b41ded2f235cb77d39b5cc20bd65` (branche `chore/mise_a_niveau`). Elle délimite le diff à relire.

| ID | Décision | Justification |
| --- | --- | --- |
| D1 | Testcontainers plutôt qu'un `docker compose` partagé | Isolation par exécution, aucun état résiduel, utilisable en CI sans orchestration externe |
| D2 | Une fixture par collection xUnit (`ICollectionFixture`) | Un conteneur par test coûte de 3 à 10 s |
| D3 | `[Trait("Category", "Integration")]` sur les tests d'intégration | Boucle rapide sans Docker : `--filter "Category!=Integration"` |
| D4 | Images identiques au `docker-compose.yml` (`postgres:16-alpine`, `rabbitmq:3-management-alpine`) | Parité dev / test |
| D5 | Le catalogue décrit l'existant ; les évolutions y sont ajoutées par l'itération qui les réalise | Le contrat reflète la réalité à chaque instant |
| D6 | `PostgreSqlFixture.MigrateAsync<TContext>()` livré mais non appelé ; schéma des tests Shared par `EnsureCreatedAsync()` | API stable avant l'itération 03 ; 5.B.1 reste « partiel » |
| D7 | Isolation RabbitMQ par test : exchange, file et clé de routage uniques | Le broker est partagé par la collection |

## Validations attendues

```powershell
dotnet build Healthy.Shared/Healthy.Shared.slnx
dotnet test Healthy.Shared/Healthy.Shared.slnx --filter "Category!=Integration"
dotnet test Healthy.Shared/Healthy.Shared.slnx --filter "Category=Integration"   # Docker requis
git grep -n "AddSubscription<" -- "*/src/*.cs"
```

## Avancement Task 1

Livré : `docs/realisation/README.md` (structure, références, règles 1 à 8 adaptées, statut) et cette note.

## Avancement Task 2

Livré : `CLAUDE.md` à la racine.

## Avancement Task 3

Livré : `.claude/agents/implementeur.md` et `.claude/agents/relecteur.md`.

## Avancement Task 4

Livré : `docs/events/catalogue-evenements.md`. Les 16 événements et les 11 abonnements (Notification 8, Billing 2, MedicalRecords 1) correspondent à `git grep -n "AddSubscription<" -- "*/src/*.cs"`.

Constats consignés au catalogue, non prévus au plan : Notification (8 abonnements) et MedicalRecords (1) utilisent le magasin d'idempotence **en mémoire** ; seul Billing utilise `ProcessedMessageStoreEfCore`. Cela alimente l'itération 02.

## Avancement Task 5

Livré : `Healthy.Shared/tests/Healthy.Shared.Testing/` (net10.0, `IsTestProject=false`) : `PostgreSqlFixture` (`CreateDatabaseAsync`, `MigrateAsync<TContext>` statique et non appelé, D6), `RabbitMqFixture`, `RabbitMqTestClient`, `MessagingTestNames` (D7). Ajouté à `Healthy.Shared.slnx`. Build : 0 erreur.

Écarts mineurs au plan :

- `MigrateAsync<TContext>` est **statique** (il n'utilise pas l'état de la fixture) ; l'appel reste `PostgreSqlFixture.MigrateAsync<TContext>(cs, factory)`.
- `Microsoft.EntityFrameworkCore` 10.0.6 et `Microsoft.Extensions.Configuration` 10.0.6 ajoutés au projet (nécessaires à `MigrateAsync` et à `ToConfiguration`).
- `CreateDatabaseAsync` tronque le préfixe à 30 caractères pour respecter la limite PostgreSQL de 63.

## Avancement Task 6

Livré : `Healthy.Shared/tests/Healthy.Shared.Infrastructure.IntegrationTests/` : `IntegrationCollection`, `TestMessagingDbContext`, `SmokeTests` (3 tests, `Category=Integration`, collection `Integration`). Ajouté à `Healthy.Shared.slnx`.

Dans le test de consommation, les vérifications finales (ligne `ProcessedIntegrationMessages`, file vide) se font **après** `StopAsync` : un message non acquitté retournerait dans la file à la fermeture du canal, ce qui rend l'assertion « file vide » probante.

## Validations exécutées (19/11/2026)

| Commande | Résultat |
| --- | --- |
| `dotnet build Healthy.Shared/Healthy.Shared.slnx` | OK, 0 erreur (4 avertissements `NU1903` préexistants : `Microsoft.OpenApi` 2.4.1) |
| `dotnet test Healthy.Shared/Healthy.Shared.slnx --filter "Category!=Integration"` | OK : 129 tests (Domain 50, Application 16, Infrastructure 52, Web 11) |
| `dotnet test Healthy.Shared/Healthy.Shared.slnx --filter "Category=Integration"` (Windows) | Non exécutable : Docker absent côté Windows (`Failed to connect to Docker endpoint at 'npipe://./pipe/docker_engine'`) |
| Même test exécuté sous **WSL** (Ubuntu, Docker 28.5.2, .NET SDK 10.0.115), sur une copie de `Healthy.Shared` dans `~/hs-it` | **OK : 3 tests sur 3**, puis 2 exécutions répétées également vertes (2 s chacune) ; conteneurs nettoyés par Ryuk |
| `git grep -n "AddSubscription<" -- "*/src/*.cs"` | 11 abonnements (hors définition du builder), tous présents au catalogue |

Les 812 tests unitaires de l'ensemble des services n'ont pas été relancés : aucun fichier de service n'a été modifié.

## Etat constate

- Documents de pilotage livrés : `CLAUDE.md` (46 lignes), sous-agents `implementeur` et `relecteur`, `docs/realisation/`, catalogue de 16 événements et 11 abonnements.
- Harnais livré et compilé : fixtures, client de test, noms uniques, 3 tests de fumée.
- Comportement applicatif inchangé ; aucun test existant modifié.
- Les 3 tests d'intégration passent sous WSL contre de vrais conteneurs PostgreSQL et RabbitMQ, y compris en exécutions répétées. Le consumer host est donc bien piloté par le harnais, avec idempotence persistée.

## Limites restantes

- Les tests d'intégration ne s'exécutent pas depuis Windows (Docker absent) : ils tournent sous WSL, sur une copie du dépôt (`rsync` hors `bin`/`obj`) pour ne pas mélanger les sorties de build Linux et Windows. À reprendre en CI (itération 06).
- « Exécutions répétées » vérifié par 3 lancements successifs de la suite, chacun avec des conteneurs neufs (Testcontainers), pas par plusieurs lancements sur les mêmes conteneurs.
- Vérification que les deux agents apparaissent dans la liste de Claude Code (Task 3, step 2) non effectuée : à faire en session interactive (`/agents`).
- `MigrateAsync<TContext>()` jamais exercé (premier appel à l'itération 03) ; 5.B.1 reste « partiel » (D6).
- DLX `healthy.dlx` partagé (constante du consumer host).
- Catalogue à faire valider par l'utilisateur (décision de sortie).

## Decision de sortie

**Itération 00 non close.** Les 3 tests d'intégration sont au vert (WSL). Restent à remplir : relecture et validation du catalogue par l'utilisateur, revue du code (relecteur), puis commit. L'itération 01 démarre ensuite.
