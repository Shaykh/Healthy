# Iteration 12 - RCT-12-20 : recherche des professionnels et des établissements par l'administrateur

**Goal:** Dans le back-office, l'écran **Suspensions** retrouve par nom (ou par e-mail pour un professionnel) tout professionnel ou établissement, quel que soit son statut (vérifié, publié, suspendu…), et plus seulement les dossiers en attente de vérification.
**Origine:** retour de recette du 11/12/2026 (CT-12-015 : « la recherche ne retourne rien sur des entités pourtant bien présentes »). Cause : la recherche par nom ne parcourt que la file des vérifications en attente (D12) ; un compte vérifié ou publié n'est trouvé que par son UUID ; le contrat n'a aucune route de recherche pour l'administrateur. Décision de l'utilisateur : deux nouvelles routes, contrat d'abord.
**Architecture:** contrat (`docs/api-reference/openapi.yaml`) puis Staff (professionnels) et Directory (établissements), clients générés (Angular et Kiota), écran Suspensions. **Extension de D3** (rôle système de Directory) : une **troisième vue en lecture seule**, `admin_establishment_search` (identifiant, nom, type, statut ; aucune donnée de santé, aucune adresse), lue par le contexte système comme `pending_establishment_verifications` et `practitioner_establishments` ; à consigner dans la note et au DAT § 3 (même traitement que l'extension du point d'arrêt 2).
**Reference executable:** `supportSearchProfessionals` (Staff, recherche par e-mail, POL-193) ; `listPendingEstablishmentVerifications` (Directory : `PendingVerificationReader`, `DirectorySystemDbContext`, vue créée dans une migration) ; `backoffice/src/app/features/suspensions/suspensions.service.ts`.

## Décisions

| N° | Décision |
| --- | --- |
| R1 | `GET /api/v1/admin/professionals?q=` : `operationId` `adminSearchProfessionals`, tag Administration, `x-service: Staff`, `x-policy: POL-192`, `x-abac: none`. `q` obligatoire, 2 à 100 caractères après rognage. Recherche insensible à la casse, « contient », sur prénom, nom, prénom + nom, et e-mail (professionnels non supprimés). Au plus 20 résultats, triés par nom puis prénom. Réponse : tableau de `AdminProfessionalSummary` (`id`, `firstName`, `lastName`, `email`, `profession`, `verificationStatus` avec l'énumération de `ProfessionalProfile`). |
| R2 | `GET /api/v1/admin/establishments?q=` : `operationId` `adminSearchEstablishments`, tag Administration, `x-service: Directory`, `x-policy: POL-192`, `x-abac: none`. Mêmes règles pour `q`, recherche sur le nom, au plus 20 résultats triés par nom. Réponse : tableau de `EstablishmentSummary` (schéma existant). |
| R3 | Erreurs : `q` absent ou hors bornes → `400` problem+json de validation ; `401` et `403` comme les autres routes ; aucune `404` (liste vide). Aucune entrée au journal d'audit : une recherche n'est pas une consultation de dossier (D14 inchangé). |
| R4 | Écran Suspensions : la recherche par UUID est conservée ; un texte non UUID appelle la route du type choisi (professionnel ou établissement) ; chaque résultat affiche le nom, l'e-mail pour un professionnel, et le statut réel en badge (`statusSeverity`) ; « Suspendre » n'est proposé que pour un compte non suspendu, « Lever la suspension » que pour un compte suspendu (règles existantes, appliquées au statut réel au lieu de `pending`). Moins de 2 caractères : message local, aucun appel. |

## Tâches

### Task 1: Contrat et clients générés

- [x] Step 1: Ajouter R1 et R2 à `openapi.yaml` (paramètre `q`, schémas, réponses 200, 400, 401, 403), dans le style des routes voisines.
- [x] Step 2: `cd Healthy.Web; npm run generate:api` puis `pwsh Healthy.Mobile/scripts/generate-api.ps1` ; ne jamais modifier le code généré à la main ; `dotnet build` du mobile et `dotnet test Healthy.Mobile/tests/Healthy.Mobile.Core.Tests` (+ `ArchitectureTests`) verts.

### Task 2: Staff, `adminSearchProfessionals`

- [x] Step 1: Tests rouges : validateur (`q` vide, 1 caractère, 101 caractères), handler (correspondance nom, prénom, prénom + nom, e-mail, casse ignorée, supprimés exclus, limite 20, tri), test API (200, 400, 403 sans `platform_admin`), `ContractCoverageTests` et `FromServicesResolutionTests` verts.
- [x] Step 2: Requête CQRS (`IQuery`, handler à arité 2 injecté en `[FromServices]`), méthode de dépôt (`ILike` Npgsql ou équivalent traduisible), contrôleur avec `[Authorize(Policy = Policies.AdministerPlatform)]` (POL-192). Ajouter les nouvelles interfaces à `CqrsConventions` si nécessaire.
- [x] Step 3: `dotnet test Healthy.Staff/Healthy.Staff.slnx --filter "Category!=Integration"`, `dotnet format Healthy.Staff/Healthy.Staff.slnx --verify-no-changes`. Écrire le test d'intégration de la requête (PostgreSQL, `[Trait("Category","Integration")]`, `[Collection("Integration")]`) dans le projet d'intégration existant de Staff ; ne pas l'exécuter (Docker n'est disponible que sous WSL ; l'orchestrateur le jouera).

### Task 3: Directory, `adminSearchEstablishments`

- [x] Step 1: Tests rouges : validateur, handler, test API (200, 400, 403), `ContractCoverageTests`, `FromServicesResolutionTests`.
- [x] Step 2: Migration créant la vue `admin_establishment_search` (colonnes de R2 uniquement, établissements non supprimés) et le droit `SELECT` du rôle système sur cette vue seulement, dans le style de la migration de `practitioner_establishments` ; entité sans clé dans `DirectorySystemDbContext` ; lecteur (`IAdminEstablishmentSearchReader`) ; requête CQRS et contrôleur (POL-192).
- [x] Step 3: Test d'intégration (projet existant de Directory) : deux établissements de deux administrateurs différents, la recherche de l'administrateur de plateforme les retrouve tous les deux (test croisé), et le rôle système n'a toujours aucun droit sur les tables. Ne pas l'exécuter (voir Task 2).
- [x] Step 4: `dotnet test Healthy.Directory/Healthy.Directory.slnx --filter "Category!=Integration"`, `dotnet format … --verify-no-changes`.

### Task 4: Back-office, écran Suspensions

- [x] Step 1: Tests rouges dans `suspensions.service.spec.ts` et `suspension-search.component.spec.ts` (R4) : recherche par nom d'un professionnel vérifié et d'un établissement publié, e-mail affiché, statut réel en badge, « Lever la suspension » pour un suspendu, moins de 2 caractères bloqué localement, UUID inchangé, erreur serveur traduite.
- [x] Step 2: Implémenter ; le texte d'aide de la recherche indique « nom, e-mail ou identifiant » (professionnel) et « nom ou identifiant » (établissement), fr et en.
- [x] Step 3: `npx ng test backoffice --watch=false --coverage` (branches ≥ 76,02 %), `npx ng lint`, `npx ng build backoffice`, contrôle des couleurs.

### Task 5: Documentation et trace

- [x] Step 1: DAT § 3 (`docs/cadrage/HEALTHY-Architecture-Technique.md`) : troisième vue du rôle système de Directory ; `docs/RUNBOOKS.md` si une commande d'exploitation change (sinon rien).
- [x] Step 2: Note de réalisation `docs/realisation/implementation-notes/iteration-12.md` : section « RCT-12-20 » juste avant « ## Limites restantes » (constat, cause, décisions R1 à R4, extension de D3, tests, validations, tests d'intégration écrits et non joués).
- [x] Step 3: Cahier de recette `docs/realisation/recette/iteration-12.md` : étape « Suspension (CT-12-015) » mise à jour (recherche par nom ou e-mail) ; plage au dernier numéro ; puce RCT-12-20.

## Contraintes d'exécution

- Ne toucher que le contrat, les clients générés, `Healthy.Staff`, `Healthy.Directory`, l'écran Suspensions du back-office et ses libellés, les documents de la Task 5 et ce plan ; ne pas toucher la pile Docker.
- Fins de ligne préservées ; code généré en LF (`.gitattributes`).
- Note et cahier modifiés **en fin de travail**, par insertions ciblées.
- Ni commit ni push.

## Historique du plan

| Date | Modification |
| --- | --- |
| 11/12/2026 | Plan rédigé (retour de recette CT-12-015) ; nouvelles routes décidées par l'utilisateur ; extension de D3 (troisième vue du rôle système de Directory) |
