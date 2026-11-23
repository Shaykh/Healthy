# Cahier de recette - Iteration 03 : Autorisation et tests d'API

Périmètre : défauts 3.1 à 3.3 du chantier 3 (policies, garde hors Development, notifications), tests 5.B.2 (tests d'API sur vraie base) et 5.B.3 (tests 200 / 401 / 403). Plan : [planning/iteration-03-autorisation-et-tests-api.md](../../../planning/iteration-03-autorisation-et-tests-api.md). Contrat : [docs/SECURITE.md](../../SECURITE.md).

Statut de la campagne : **tests automatisés verts, recette manuelle CT-03-006 à jouer** (CT-03-001 à CT-03-005 et CT-03-007 verts en local sous WSL le 20/11/2026 ; CI à constater sur la PR). Voir la [note de l'itération](../implementation-notes/iteration-03.md).

## Prérequis de l'environnement de recette

1. Poste Windows avec .NET SDK 10 ; Docker disponible **sous WSL uniquement** (Ubuntu), avec le SDK exigé par `global.json` installé sous WSL : voir les prérequis du [cahier de l'itération 01](iteration-01.md).
2. Copie du dépôt sous WSL, hors `/mnt/c`, sans `bin` ni `obj` :

   ```powershell
   wsl bash -lc 'rsync -a --delete --exclude bin --exclude obj /mnt/c/Cheick/healthy/ ~/hs-it/'
   ```

3. Tests automatisés d'intégration (Testcontainers : PostgreSQL et RabbitMQ éphémères ; les services démarrent dans le test via `WebApplicationFactory`) :

   ```powershell
   wsl bash -lc 'cd ~/hs-it/Healthy.Billing && dotnet test tests/Healthy.Billing.IntegrationTests --filter "Category=Integration"'
   ```

   (à répéter pour les autres services une fois leurs projets `IntegrationTests` créés, Task 6).
4. Tests unitaires (Windows), sans Docker :

   ```powershell
   foreach ($s in git ls-files '*.slnx' | ? { $_ -notin 'healthy.slnx','Healthy.E2E/Healthy.E2E.slnx' }) { dotnet test $s --filter "Category!=Integration" }
   ```

5. Cas manuel (CT-03-006) : voir le pas-à-pas ci-dessous (`docker compose up -d` pour Keycloak sous WSL).

## Cas de test

| CT | Cas | Défaut | Type | Test prévu | État |
| --- | --- | --- | --- | --- | --- |
| CT-03-001 | Development sans Authority : GET `/api/invoices` → 200 | 3.1 | Auto | `Healthy.Billing.IntegrationTests` : `AuthorizationModeTests.Given_DevelopmentWithoutAuthority_When_GetInvoices_Then_200` (non-régression : 3.1 corrigé par REV-02-003) | Vert (20/11/2026, non-régression) |
| CT-03-002 | Sans identité → 401 sur chaque API | 3.1, 5.B.3 | Auto | `<Ressource>AuthorizationTests` des 7 projets `IntegrationTests` (`Theory`, ligne « anonyme » de la matrice) | Vert (validation finale sous WSL, 20/11/2026) pour les 7 services |
| CT-03-003 | Rôle non autorisé → 403 (une ligne par cellule « 403 » de la matrice) | 3.1, 3.2, 5.B.3 | Auto | `<Ressource>AuthorizationTests` des 7 projets (`Theory` alimentée par la matrice de [SECURITE.md](../../SECURITE.md)) | Vert (validation finale sous WSL, 20/11/2026) pour les 7 services (cellules « 403 » de la matrice, MedicalRecords et Notifications compris) |
| CT-03-004 | Rôle autorisé → 200 (une ligne par cellule « 200 » de la matrice) | 3.1, 5.B.3 | Auto | `<Ressource>AuthorizationTests` des 7 projets | Vert (validation finale sous WSL, 20/11/2026) pour les 7 services ; Appointments : le POST asserte de nouveau **201** pour admin, doctor, nurse, receptionist (D9 étendue, Task 6 Step 7) |
| CT-03-005 | Production sans Authority → échec du démarrage (`InvalidOperationException`), via la fabrique d'API (lève la réserve de l'itération 02) | 3.3 | Auto | `AuthorizationModeTests.Given_ProductionWithoutAuthority_When_Starting_Then_Throws` (`BillingRealAuthenticationApiFactory`, environnement `Production`) | Vert (20/11/2026, WSL ; validation finale incluse) |
| CT-03-006 | Keycloak réel : utilisateur `receptionist` via le Dashboard → Patients OK, MedicalRecords refusé | 3.1, 3.2 | Manuel | Pas-à-pas ci-dessous | À exécuter |
| CT-03-007 | Development sans Authority, `Authentication:Development:Roles=receptionist` : GET `/api/invoices` → 403 | 3.1 (D2) | Auto | `AuthorizationModeTests.Given_DevelopmentWithReceptionistRole_When_GetInvoices_Then_403` (test rouge de la Task 3, vert après la Task 4) | Vert (20/11/2026, WSL) après la Task 4 ; rouge constaté avant (Task 3) |

Rattachement : 5.B.2 (cycle de vie des endpoints sur PostgreSQL, décision D8) est couvert par les tests `<Ressource>ApiTests` des 7 projets (Task 6) ; il n'a pas de CT propre. Parties A et B écrites (7 services). D9 corrigé (suppression de facture, PATCH `last-activity`, PATCH `quantity`, migrations Staff) ; Les 5 tests rouges de la partie B sont **corrigés** (D9 étendue, Step 7, 20/11/2026) : notes de rendez-vous et suppression de dossier médical persistées, détection de chevauchement traduisible par EF Core, bornes d'année en UTC. Intégration : 208 tests verts sur les 7 projets (9 tests de repository Appointment ajoutés). Voir la note, section « Avancement Task 6, Step 7 (D9 étendue) ».

## Détail

### CT-03-001 à CT-03-005 et CT-03-007 (automatisés)

Exécutés par les commandes des prérequis (3 et 4). Résultat attendu : tous verts. CT-03-007 était rouge avant la Task 4 (les politiques permissives de REV-02-003 acceptaient tous les rôles) ; il est vert depuis (20/11/2026).

### CT-03-006 (manuel) : receptionist via Keycloak

**Objectif** : vérifier de bout en bout, avec un vrai jeton Keycloak, que le rôle `receptionist` accède aux Patients et pas aux dossiers médicaux.

**Pas-à-pas Keycloak** (le realm `healthy` est importé par `docker compose up -d` ; il ne contient aucun utilisateur) :

1. Démarrer l'infrastructure : `docker compose up -d` (sous WSL), puis ouvrir la console Keycloak `http://localhost:8080` (compte administrateur de `docker-compose.yml`).
2. Realm `healthy`, **Users**, **Add user** : identifiant `recette-receptionist`, e-mail vérifié. Onglet **Credentials** : définir un mot de passe, **Temporary** désactivé.
3. Onglet **Role mapping**, **Assign role** : choisir **Filter by realm roles** et attribuer `receptionist` uniquement.
4. Démarrer Patient, MedicalRecords et la Gateway avec `Authentication:Authority=http://localhost:8080/realms/healthy` et `Authentication:RequireHttpsMetadata=false` (variables d'environnement `Authentication__Authority`, `Authentication__RequireHttpsMetadata`), ainsi que le Dashboard avec Keycloak activé (`environment.development.ts`, `keycloak.enabled = true`, `url`, `realm = healthy`, `clientId = healthy-api`).
5. Se connecter au Dashboard avec `recette-receptionist` : la page **Patients** s'affiche et la liste se charge (HTTP 200).
6. Ouvrir la page **Medical Records** (ou appeler `GET /api/medicalrecords/patient/{id}` avec le jeton) : l'accès est **refusé** (403 ; le Dashboard n'affiche pas l'entrée ou redirige).
7. Contre-épreuve : `GET /api/patients` sans jeton → 401.

**Résultat attendu** : Patients accessibles, MedicalRecords refusé, anonyme refusé. Consigner la date et le résultat dans la note de l'itération.

**État** : à exécuter (Task 7, Step 2).
