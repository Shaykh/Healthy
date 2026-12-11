# Iteration 12 - RCT-12-21 : noms des établissements dans la recherche du support

**Goal:** Dans le back-office, la fiche d'un compte trouvé par **Support** affiche, pour chaque appartenance, le nom et le statut de l'établissement au lieu de son identifiant technique.
**Origine:** retour de recette du 11/12/2026 (« le résultat de recherche par email affiche le code technique de l'établissement »). Cause : `supportSearchProfessionals` (Staff) ne renvoie que `establishmentId` ; Staff ne connaît pas les noms ; le rôle `support` n'a accès à aucune route de Directory qui les donne. Décision de l'utilisateur : une route de Directory, contrat d'abord.
**Prérequis:** RCT-12-20 commité (vue `admin_establishment_search` du rôle système de Directory, contrôleur `AdminEstablishmentsController`, lecteur `IAdminEstablishmentSearchReader`, routes de la Gateway `/api/v1/admin/...`).
**Architecture:** contrat, Directory, Gateway, clients générés, écran Support. **Aucun nouveau droit en base** : la lecture passe par la vue `admin_establishment_search` déjà ouverte au rôle système.

## Décisions

| N° | Décision |
| --- | --- |
| S1 | `GET /api/v1/support/establishments?ids=<uuid>,<uuid>…` : `operationId` `supportGetEstablishments`, tag Administration (ou celui de `supportSearchProfessionals`), `x-service: Directory`, `x-policy: POL-193` (`support`, `platform_admin`), `x-abac: none`. `ids` obligatoire, 1 à 50 UUID distincts (sérialisation `form`, `explode: false`). Réponse : tableau de `EstablishmentSummary` (schéma existant) pour les identifiants trouvés, établissements non supprimés ; un identifiant inconnu est simplement absent (pas de `404`). |
| S2 | Erreurs : `ids` absent, vide, plus de 50 ou un UUID invalide → `400` problem+json de validation ; `401`, `403` comme ailleurs. Pas d'entrée au journal d'audit : la consultation du compte est déjà journalisée par `supportSearchProfessionals` (`support-view`, RG-019) ; les noms d'établissements ne sont pas des données personnelles. |
| S3 | Gateway : route `support-establishments-v1` vers `directory-api` (`/api/v1/support/establishments/{**catch-all}`), **déclarée avant** la route existante `/api/v1/support/{**catch-all}` vers Staff si l'ordre ou la spécificité l'exige (vérifier par un test de routage que `/api/v1/support/professionals` va toujours à Staff et `/api/v1/support/establishments` à Directory). |
| S4 | Écran Support : après la recherche, un seul appel S1 avec les identifiants des appartenances (aucun appel sans appartenance) ; chaque ligne affiche le nom (identifiant en repli tant que le nom n'est pas connu, en cas d'échec de S1 ou d'établissement absent), le type traduit si un libellé existe, et le statut de l'établissement en badge (`statusSeverity`) à côté du statut de l'appartenance. Un échec de S1 n'empêche pas l'affichage de la fiche (message discret, ou repli silencieux sur l'identifiant : choisir et consigner). |

## Tâches

### Task 1: Contrat et clients générés

- [x] Step 1: Ajouter S1 à `openapi.yaml`.
- [x] Step 2: `cd Healthy.Web; npm run generate:api` puis `pwsh Healthy.Mobile/scripts/generate-api.ps1` (jamais de modification à la main) ; tests du mobile verts.

### Task 2: Directory et Gateway

- [x] Step 1: Tests rouges : validateur (absent, vide, 51 identifiants, UUID invalide, doublons dédupliqués), handler (lecteur appelé avec les identifiants, inconnus ignorés), test API (200, 400, 403 pour un professionnel ou un vérificateur, 200 pour `support` et `platform_admin`), `ContractCoverageTests`, `FromServicesResolutionTests`, test de routage de la Gateway (S3).
- [x] Step 2: Méthode `GetByIdsAsync` sur `IAdminEstablishmentSearchReader` (vue existante), requête CQRS, contrôleur (POL-193), route de la Gateway.
- [x] Step 3: Test d'intégration de Directory (projet existant) : deux établissements de deux administrateurs, un compte `support` obtient les deux noms, un identifiant inconnu est absent, un établissement supprimé est absent. Écrit, non exécuté (l'orchestrateur le joue sous WSL).
- [x] Step 4: `dotnet test` hors intégration de Directory et de la Gateway, `dotnet format --verify-no-changes`.

### Task 3: Back-office, écran Support

- [x] Step 1: Tests rouges dans `support.service.spec.ts` et `support-search.component.spec.ts` (S4) : noms et statuts affichés, un seul appel pour plusieurs appartenances, aucun appel sans appartenance, repli sur l'identifiant (échec, absent), assertions existantes conservées.
- [x] Step 2: Implémenter ; libellés fr et en.
- [x] Step 3: `npx ng test backoffice --watch=false --coverage` (branches ≥ 76,97 %), `npx ng lint`, `npx ng build backoffice`, contrôle des couleurs.

### Task 4: Trace

- [x] Step 1: Note de réalisation : section « RCT-12-21 » juste avant « ## Limites restantes ».
- [x] Step 2: Cahier de recette : étape « Support (CT-12-025) » (nom et statut de l'établissement attendus), plage au dernier numéro, puce RCT-12-21.

## Contraintes d'exécution

- Ne toucher que le contrat, les clients générés, `Healthy.Directory`, `Healthy.Gateway`, l'écran Support du back-office et ses libellés, les deux documents de la Task 4 et ce plan ; pas la pile Docker.
- Fins de ligne préservées ; note et cahier modifiés en fin de travail, par insertions ciblées.
- Ni commit ni push.

## Historique du plan

| Date | Modification |
| --- | --- |
| 11/12/2026 | Plan rédigé (retour de recette Support) ; route de Directory décidée par l'utilisateur ; exécution après le commit de RCT-12-20 |
