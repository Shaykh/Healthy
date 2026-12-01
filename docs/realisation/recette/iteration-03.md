# Cahier de recette - Iteration 03 : Autorisation et tests d'API

Périmètre : défauts 3.1 à 3.3 du chantier 3 (policies, garde hors Development, notifications), tests 5.B.2 (tests d'API sur vraie base) et 5.B.3 (tests 200 / 401 / 403). Plan : [planning/iteration-03-autorisation-et-tests-api.md](../../../planning/iteration-03-autorisation-et-tests-api.md). Contrat : [docs/SECURITE.md](../../SECURITE.md).

Statut de la campagne : **jouée, close le 01/12/2026** (CT-03-001 à CT-03-005 et CT-03-007 verts en local sous WSL le 20/11/2026, puis en CI sur les PR suivantes ; CT-03-006 joué OK le 01/12/2026, pendant la séance de recette de l'itération 08). Voir la [note de l'itération](../implementation-notes/iteration-03.md).

## Prérequis de l'environnement de recette

Deux usages distincts, avec des prérequis distincts :

- **Cas automatisés** (CT-03-001 à CT-03-005, CT-03-007) : il suffit de lancer des tests. Ils démarrent eux-mêmes une base PostgreSQL et un RabbitMQ jetables ; **aucun service ni `docker compose` n'est nécessaire**.
- **Cas manuel** (CT-03-006) : il faut l'infrastructure locale (`docker compose`), des bases migrées, trois services, la Gateway et le Dashboard. Son pas-à-pas complet est dans la section [CT-03-006](#ct-03-006-manuel--receptionist-via-keycloak).

### Pour les cas automatisés

1. Poste Windows avec le .NET SDK de `global.json`. Docker n'est disponible que **sous WSL** (Ubuntu), où le même SDK doit être installé : voir les prérequis du [cahier de l'itération 01](iteration-01.md).
2. Tests unitaires, sous Windows, sans Docker (PowerShell, depuis la racine du dépôt) :

   ```powershell
   foreach ($s in git ls-files '*.slnx' | ? { $_ -notin 'healthy.slnx','Healthy.E2E/Healthy.E2E.slnx' }) { dotnet test $s --filter "Category!=Integration" }
   ```

   Résultat attendu : aucune ligne `Échoué!` / `Failed!`.
3. Copie du dépôt sous WSL, hors `/mnt/c`, sans `bin` ni `obj` (à refaire après chaque modification du code) :

   ```powershell
   wsl bash -lc 'rsync -a --delete --exclude bin --exclude obj /mnt/c/Cheick/healthy/ ~/hs-it/'
   ```

4. Tests d'intégration des 7 services, sous WSL (compter 2 à 3 minutes par service) :

   ```powershell
   wsl bash -lc 'cd ~/hs-it && for s in Patient Staff Billing Inventory MedicalRecords Appointment Notification; do dotnet test Healthy.$s/tests/Healthy.$s.IntegrationTests --filter "Category=Integration" 2>&1 | tail -1; done'
   ```

   Résultat attendu : 7 lignes `Passed!`, aucune `Failed!`.

## Cas de test

| CT | Cas | Défaut | Type | Test prévu | État |
| --- | --- | --- | --- | --- | --- |
| CT-03-001 | Development sans Authority : GET `/api/invoices` → 200 | 3.1 | Auto | `Healthy.Billing.IntegrationTests` : `AuthorizationModeTests.Given_DevelopmentWithoutAuthority_When_GetInvoices_Then_200` (non-régression : 3.1 corrigé par REV-02-003) | Vert (20/11/2026, non-régression) |
| CT-03-002 | Sans identité → 401 sur chaque API | 3.1, 5.B.3 | Auto | `<Ressource>AuthorizationTests` des 7 projets `IntegrationTests` (`Theory`, ligne « anonyme » de la matrice) | Vert (validation finale sous WSL, 20/11/2026) pour les 7 services |
| CT-03-003 | Rôle non autorisé → 403 (une ligne par cellule « 403 » de la matrice) | 3.1, 3.2, 5.B.3 | Auto | `<Ressource>AuthorizationTests` des 7 projets (`Theory` alimentée par la matrice de [SECURITE.md](../../SECURITE.md)) | Vert (validation finale sous WSL, 20/11/2026) pour les 7 services (cellules « 403 » de la matrice, MedicalRecords et Notifications compris) |
| CT-03-004 | Rôle autorisé → 200 (une ligne par cellule « 200 » de la matrice) | 3.1, 5.B.3 | Auto | `<Ressource>AuthorizationTests` des 7 projets | Vert (validation finale sous WSL, 20/11/2026) pour les 7 services ; Appointments : le POST asserte de nouveau **201** pour admin, doctor, nurse, receptionist (D9 étendue, Task 6 Step 7) |
| CT-03-005 | Production sans Authority → échec du démarrage (`InvalidOperationException`), via la fabrique d'API (lève la réserve de l'itération 02) | 3.3 | Auto | `AuthorizationModeTests.Given_ProductionWithoutAuthority_When_Starting_Then_Throws` (`BillingRealAuthenticationApiFactory`, environnement `Production`) | Vert (20/11/2026, WSL ; validation finale incluse) |
| CT-03-006 | Keycloak réel : utilisateur `receptionist` via le Dashboard → Patients OK, MedicalRecords refusé | 3.1, 3.2 | Manuel | Pas-à-pas ci-dessous | OK (01/12/2026, rattrapage pendant la recette de l'itération 08) |
| CT-03-007 | Development sans Authority, `Authentication:Development:Roles=receptionist` : GET `/api/invoices` → 403 | 3.1 (D2) | Auto | `AuthorizationModeTests.Given_DevelopmentWithReceptionistRole_When_GetInvoices_Then_403` (test rouge de la Task 3, vert après la Task 4) | Vert (20/11/2026, WSL) après la Task 4 ; rouge constaté avant (Task 3) |

Rattachement : 5.B.2 (cycle de vie des endpoints sur PostgreSQL, décision D8) est couvert par les tests `<Ressource>ApiTests` des 7 projets (Task 6) ; il n'a pas de CT propre. Parties A et B écrites (7 services). D9 corrigé (suppression de facture, PATCH `last-activity`, PATCH `quantity`, migrations Staff) ; Les 5 tests rouges de la partie B sont **corrigés** (D9 étendue, Step 7, 20/11/2026) : notes de rendez-vous et suppression de dossier médical persistées, détection de chevauchement traduisible par EF Core, bornes d'année en UTC. Intégration : 208 tests verts sur les 7 projets (9 tests de repository Appointment ajoutés). Voir la note, section « Avancement Task 6, Step 7 (D9 étendue) ».

## Détail

### CT-03-001 à CT-03-005 et CT-03-007 (automatisés)

Exécutés par les commandes des prérequis (étapes 2 et 4). Résultat attendu : tous verts. CT-03-007 était rouge avant la Task 4 (les politiques permissives de REV-02-003 acceptaient tous les rôles) ; il est vert depuis (20/11/2026).

### CT-03-006 (manuel) : receptionist via Keycloak

**Objectif** : vérifier de bout en bout, avec un vrai jeton Keycloak, que le rôle `receptionist` accède aux patients mais pas aux dossiers médicaux, et qu'un appel sans jeton est refusé.

**Durée** : environ 30 minutes la première fois (dont le téléchargement de l'image Keycloak et `npm ci`).

#### Ce qu'il faut savoir avant de commencer

- Le Dashboard **n'a pas de page Dossiers médicaux**. Le refus d'accès aux dossiers médicaux se vérifie donc par un appel direct à l'API, avec le jeton de l'utilisateur (étape 9).
- Les variables d'environnement définies dans un terminal PowerShell (`$env:...`) **restent actives dans ce terminal** et s'appliquent à tout ce qu'on y lance ensuite. Un service relancé plus tard dans ce terminal sera toujours en mode Keycloak, et renverra 401 à tout appel sans jeton. Utiliser des terminaux dédiés à la recette, et les fermer à la fin (étape 11).
- Ouvrir `http://localhost:5160/` dans un navigateur ne montre rien d'utile. La Gateway n'a pas de page d'accueil : elle répond 401 en mode Keycloak, et 404 sans Keycloak.

**Ports utilisés** : 5432 (PostgreSQL), 5672 et 15672 (RabbitMQ), 8080 (Keycloak), 7007 (Patient), 7009 (MedicalRecords), 5160 (Gateway), 4200 (Dashboard). Redis n'est pas nécessaire pour ce cas.

#### Étape 1 : démarrer l'infrastructure (une fois)

Dans un terminal WSL, **depuis le dépôt Windows** (`/mnt/c/Cheick/healthy`, pas depuis la copie `~/hs-it`) :

```bash
cd /mnt/c/Cheick/healthy
docker compose up -d postgres rabbitmq keycloak
docker compose ps
```

Résultat attendu : `healthy-postgres` et `healthy-rabbitmq` en état `healthy`, `healthy-keycloak` en état `Up`. Keycloak met environ une minute à répondre sur `http://localhost:8080`.

| Message d'erreur | Cause | Remède |
| --- | --- | --- |
| `The container name "/healthy-redis" is already in use` (ou un autre `healthy-*`) | Les conteneurs ont été créés depuis un autre dossier (par exemple `~/hs-it`), donc par un autre projet Compose | `docker compose -p hs-it down`, puis relancer la commande |
| `Bind for 0.0.0.0:<port> failed: port is already allocated` | Un conteneur d'un autre projet utilise ce port | `docker ps` pour l'identifier, puis l'arrêter (`docker stop <nom>`) le temps de la recette |

#### Étape 2 : mettre les bases à jour (après chaque récupération de code)

Dans PowerShell, depuis la racine du dépôt. Commencer par les contrôles de [RUNBOOKS.md](../../RUNBOOKS.md), section « Itération 02 : contrôle de doublons », puis lancer :

```powershell
foreach ($s in 'Patient','MedicalRecords') {
  Push-Location "Healthy.$s/src/Healthy.$s.Api"
  dotnet ef database update --project "../Healthy.$s.Infrastructure/Healthy.$s.Infrastructure.csproj"
  Pop-Location
}
```

Résultat attendu : `Done.` pour chacun des deux services. Si cette étape est oubliée, le service démarre mais écrit en boucle `column "LockedUntilUtc" does not exist` (ou une autre colonne absente) dans sa console.

#### Étape 3 : créer l'utilisateur de recette dans Keycloak (une fois)

Le realm `healthy` est importé au premier démarrage de Keycloak. Il ne contient aucun utilisateur.

1. Ouvrir `http://localhost:8080`, puis **Administration Console**. Se connecter avec `admin` / `admin` (valeurs par défaut de `docker-compose.yml`, ou valeurs de `.env`).
2. En haut à gauche, choisir le realm **healthy** (et non **master**).
3. **Users**, puis **Create new user** :
   - **Username** : `recette-receptionist` ;
   - **Email** : `recette-receptionist@example.com`, **Email verified** activé ;
   - **First name** : `Recette`, **Last name** : `Receptionist`.

   Cliquer sur **Create**. Ces champs sont nécessaires : sans eux, Keycloak demande de compléter le profil à la première connexion.
4. Onglet **Credentials**, **Set password** : choisir un mot de passe, désactiver **Temporary**, puis **Save**.
5. Onglet **Role mapping**, **Assign role** : dans la liste déroulante du filtre, choisir **Filter by realm roles**, cocher `receptionist` **uniquement**, puis **Assign**.

Résultat attendu : l'onglet **Role mapping** affiche `receptionist`, plus éventuellement `default-roles-healthy`, et aucun autre rôle métier (`admin`, `doctor`, `nurse`).

#### Étape 4 : approuver le certificat HTTPS de développement (une fois par poste)

La Gateway appelle les services en HTTPS (`https://localhost:7007`, `https://localhost:7009`).

```powershell
dotnet dev-certs https --trust
```

Accepter la boîte de dialogue Windows.

#### Étapes 5 à 7 : démarrer Patient, MedicalRecords et la Gateway en mode Keycloak

Ouvrir **trois nouveaux terminaux PowerShell** à la racine du dépôt, un par service. Dans chacun, définir les deux variables, puis lancer le service **avec le profil `https`**. Sans ce profil, le service n'écoute qu'en HTTP et la Gateway renvoie 502.

Terminal A (Patient) :

```powershell
$env:Authentication__Authority = 'http://localhost:8080/realms/healthy'
$env:Authentication__RequireHttpsMetadata = 'false'
dotnet run --project Healthy.Patient/src/Healthy.Patient.Api --launch-profile https
```

Terminal B (MedicalRecords) : mêmes deux lignes `$env:`, puis :

```powershell
dotnet run --project Healthy.MedicalRecords/src/Healthy.MedicalRecords.Api --launch-profile https
```

Terminal C (Gateway) : mêmes deux lignes `$env:`, puis :

```powershell
dotnet run --project Healthy.Gateway/src/Healthy.Gateway --launch-profile http
```

Résultat attendu dans chaque terminal : une ligne `Now listening on: ...` et aucune ligne `fail:` répétée. Si un terminal affiche `address already in use`, c'est qu'une instance précédente tourne encore. L'arrêter avec `Ctrl+C` dans son terminal, ou par `Get-Process Healthy.* | Stop-Process`, puis relancer.

Vérification, dans un quatrième terminal (PowerShell 7) :

```powershell
(Invoke-WebRequest http://localhost:5160/api/patients -SkipHttpErrorCheck).StatusCode
```

Résultat attendu : `401`. La Gateway est bien en mode Keycloak, et c'est la contre-épreuve « sans jeton » du cas. Un `200` signifie que les variables n'ont pas été prises en compte dans le terminal C. Un `502` signifie que Patient n'a pas été lancé avec `--launch-profile https`.

#### Étape 8 : se connecter au Dashboard

Le Dashboard est déjà configuré pour Keycloak dans `Healthy.Dashboard/src/environments/environment.development.ts` (`keycloak.enabled: true`, realm `healthy`, client `healthy-api`). Il n'y a rien à modifier.

```powershell
cd Healthy.Dashboard
npm ci        # première fois seulement
npm start
```

1. Ouvrir `http://localhost:4200`. Le navigateur est redirigé vers la page de connexion Keycloak.
2. Se connecter avec `recette-receptionist` et son mot de passe.
3. Dans le menu, ouvrir **Patients**.

Résultat attendu : la liste des patients s'affiche, éventuellement vide, sans message d'erreur. Pour le confirmer, ouvrir les outils de développement du navigateur (`F12`), onglet **Réseau** : la requête `GET http://localhost:5160/api/patients` a le statut **200**.

#### Étape 9 : vérifier le refus d'accès aux dossiers médicaux

Dans le quatrième terminal (PowerShell 7), demander un jeton pour l'utilisateur de recette, puis appeler l'API des dossiers médicaux par la Gateway. N'importe quel identifiant de patient convient : le refus intervient avant toute lecture.

```powershell
$token = (Invoke-RestMethod -Method Post http://localhost:8080/realms/healthy/protocol/openid-connect/token -Body @{
  client_id = 'healthy-api'; grant_type = 'password'
  username  = 'recette-receptionist'; password = 'admin'
}).access_token

$h = @{ Authorization = "Bearer $token" }
(Invoke-WebRequest http://localhost:5160/api/patients -Headers $h -SkipHttpErrorCheck).StatusCode
(Invoke-WebRequest http://localhost:5160/api/medicalrecords/patient/00000000-0000-0000-0000-000000000001 -Headers $h -SkipHttpErrorCheck).StatusCode
```

Résultat attendu : `200`, puis `403`.

#### Étape 10 : consigner le résultat

Reporter la date et les quatre statuts observés dans la colonne **État** de CT-03-006 et dans la note de l'itération ([iteration-03.md](../implementation-notes/iteration-03.md)) :

- 401 sans jeton (étape 7) ;
- 200 sur Patients dans le Dashboard (étape 8) ;
- 200 sur Patients avec le jeton (étape 9) ;
- 403 sur les dossiers médicaux avec le jeton (étape 9).

Le cas est **réussi** si les quatre statuts sont conformes. Tout autre statut est une **anomalie** à décrire : étape, URL, statut obtenu, extrait de la console du service concerné.

| Symptôme | Cause probable | Que faire |
| --- | --- | --- |
| 401 **avec** jeton, à l'étape 8 ou 9 | La Gateway exige l'audience `healthy-api` (`Authentication:Audience` dans `appsettings.json`), et le jeton Keycloak ne la porte pas (le realm ne définit pas de mapper d'audience). Risque identifié à la rédaction de ce cahier, non vérifié | Décoder le jeton (`$token.Split('.')[1]`, à coller dans un décodeur JWT local) et relever la valeur de `aud`. Consigner en anomalie |
| 403 sur Patients avec le jeton | Le rôle `receptionist` n'est pas dans le jeton | Revoir l'étape 3, point 5 ; se déconnecter du Dashboard et se reconnecter |
| 502 | Le service cible n'est pas lancé avec `--launch-profile https`, ou il est arrêté | Revoir les étapes 5 et 6 |
| `invalid_grant` à la demande de jeton | Mot de passe erroné, ou mot de passe encore **Temporary** | Revoir l'étape 3, point 4 |

#### Étape 11 : remettre le poste en état

Arrêter les services et le Dashboard (`Ctrl+C`) et **fermer les terminaux A, B et C**. Ils contiennent les variables `Authentication__*`. Pour réutiliser un terminal plutôt que de le fermer :

```powershell
Remove-Item env:Authentication__Authority, env:Authentication__RequireHttpsMetadata -ErrorAction SilentlyContinue
```

L'utilisateur `recette-receptionist` peut être conservé pour les campagnes suivantes.

**État** : **OK, joué le 01/12/2026** par l'utilisateur, pendant la séance de recette de l'itération 08 (section « Rattrapage : CT-03-006 » de [recette/iteration-08.md](iteration-08.md), avec ses adaptations : pas de variable `Authentication__Audience`, l'audience `healthy-api` venant de l'`appsettings.json` des API et de la Gateway depuis AN-07-09 ; origines web du client Keycloak corrigées par AN-07-08). Les quatre statuts sont conformes : 401 sans jeton (étape 7), 200 sur Patients dans le Dashboard (étape 8), 200 sur Patients avec le jeton puis 403 sur les dossiers médicaux (étape 9). Le risque d'un 401 avec jeton faute d'audience, noté à la rédaction du cahier, ne s'est pas produit.
