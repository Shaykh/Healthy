# Environnement de recette locale (cas manuels)

Ce document décrit, étape par étape, comment préparer le poste pour jouer les **cas de recette manuels** des cahiers d'itération. Les cas automatisés n'en ont pas besoin : leurs tests démarrent eux-mêmes une base et un courtier jetables.

Chaque cas manuel indique les étapes de ce document à faire au préalable et les services à démarrer.

## Ce qu'il faut savoir avant de commencer

- **Deux modes d'authentification.** Sans réglage particulier, les services tournent en **mode développement** : chaque requête est authentifiée comme un utilisateur fictif `admin`, sans Keycloak ni jeton. Le **mode Keycloak** n'est utile que pour les cas qui testent les droits avec un vrai jeton (par exemple CT-03-006). Sauf mention contraire, un cas manuel se joue en mode développement.
- **Les variables d'environnement restent actives dans le terminal.** Une variable définie par `$env:...` dans un terminal PowerShell s'applique à tout ce qu'on y lance ensuite, jusqu'à sa fermeture. Un service lancé dans un terminal où traînent `Authentication__Realms__Professionals__Authority` ou `Authentication__Realms__Patients__Authority` est en mode Keycloak et répond 401 à toute requête sans jeton (l'ancienne clé d'émetteur unique est supprimée : un service la trouvant renseignée refuse de démarrer). Utiliser des terminaux neufs, et les fermer à la fin.
- **Où taper les commandes.** Les commandes `docker` et `psql` se tapent dans un **terminal WSL** (Ubuntu), car Docker n'est disponible que sous WSL sur ce poste. Les commandes `dotnet` et `npm` se tapent dans **PowerShell 7**, à la racine du dépôt (`C:\Cheick\healthy`).
- **La Gateway n'a pas de page d'accueil.** `http://localhost:5160/` répond 404 (ou 401 en mode Keycloak). Les adresses utiles sont `/health`, `/swagger` et `/api/...`. Pour les cas manuels, on utilise plutôt le Swagger de chaque service.

## Adresses et ports

| Composant | Adresse | Identifiants |
| --- | --- | --- |
| Console RabbitMQ | `http://localhost:15672` | `guest` / `guest` |
| Console Keycloak | `http://localhost:8080` | `admin` / `admin` (valeurs par défaut de `docker-compose.yml`) |
| PostgreSQL | `localhost:5432` | `healthy_app` / `healthy_app_dev` (services), `healthy_migrator` / `healthy_migrator_dev` (migrations), `postgres` / `postgres` (administration) |
| Patient | `https://localhost:7007/swagger` | aucun en mode développement |
| Appointment | `https://localhost:7006/swagger` | idem |
| MedicalRecords | `https://localhost:7009/swagger` | idem |
| Staff | `https://localhost:7010/swagger` | idem |
| Billing | `https://localhost:7012/swagger` | idem |
| Inventory | `https://localhost:7008/swagger` | idem |
| Notification | `https://localhost:7013/swagger` | idem |
| Gateway | `http://localhost:5160` | idem |
| Dashboard | `http://localhost:4200` | compte Keycloak |

## Étape 1 : démarrer l'infrastructure

Dans un terminal WSL, **depuis le dépôt Windows** (et non depuis la copie `~/hs-it` utilisée pour les tests automatisés) :

```bash
cd /mnt/c/Cheick/healthy
docker compose up -d postgres rabbitmq keycloak
docker compose ps
```

Résultat attendu : `healthy-postgres` et `healthy-rabbitmq` en état `healthy`, et `healthy-keycloak` en état `Up` (Keycloak met environ une minute à répondre). Redis n'est nécessaire pour aucun cas de recette.

| Message d'erreur | Cause | Remède |
| --- | --- | --- |
| `The container name "/healthy-…" is already in use` | Les conteneurs ont été créés depuis un autre dossier (par exemple `~/hs-it`), donc par un autre projet Compose | `docker compose -p hs-it down`, puis relancer |
| `Bind for 0.0.0.0:<port> failed: port is already allocated` | Un conteneur d'un autre projet utilise ce port | `docker ps` pour le repérer, puis `docker stop <nom>` le temps de la recette (pour Redis, voir aussi `REDIS_PORT` dans `.env.example`) |
| `healthy-postgres` absent de `docker ps`, en état `Exited (1)` dans `docker ps -a`, et `docker logs healthy-postgres` affiche `in 18+, these Docker images are configured to store database data in a format which is compatible with "pg_ctlcluster"` | Le volume `healthy_healthy_postgres_data` a été créé avant le passage à PostgreSQL 19 et au montage sur `/var/lib/postgresql` (itération 08, décision D16). Son ancien format est refusé | Recréer le volume, ce qui **efface les données locales** : `docker compose rm -sf postgres`, `docker volume rm healthy_healthy_postgres_data`, puis relancer la commande ci-dessus. Refaire ensuite l'étape 2, car les bases repartent vides |

## Étape 2 : mettre les bases à jour

À refaire **après chaque récupération de code**. Commencer par les contrôles de doublons de [RUNBOOKS.md](../../RUNBOOKS.md), section « Database migrations ». Ils ne renvoient normalement aucune ligne. Ensuite, dans PowerShell :

```powershell
foreach ($s in 'Patient','Staff','Billing','Inventory','MedicalRecords','Appointment','Notification') {
  Push-Location "Healthy.$s/src/Healthy.$s.Api"
  dotnet ef database update --project "../Healthy.$s.Infrastructure/Healthy.$s.Infrastructure.csproj" --connection "Host=localhost;Port=5432;Database=Healthy$s;Username=healthy_migrator;Password=healthy_migrator_dev"
  Pop-Location
}
```

Résultat attendu : `Done.` sept fois. Si cette étape est oubliée, un service démarre mais affiche en boucle `column "…" does not exist` dans sa console.

## Étape 3 : approuver le certificat HTTPS de développement (une fois par poste)

```powershell
dotnet dev-certs https --trust
```

Accepter la boîte de dialogue Windows.

## Étape 4 : démarrer un service en mode développement

Un **terminal PowerShell neuf** par service, à la racine du dépôt. Toujours utiliser le **profil `https`** : la Gateway et les adresses Swagger ci-dessus utilisent les ports HTTPS. Exemple pour Patient :

```powershell
Get-ChildItem env:Authentication*   # doit ne rien afficher ; sinon fermer ce terminal et en ouvrir un autre
dotnet run --project Healthy.Patient/src/Healthy.Patient.Api --launch-profile https
```

Remplacer `Patient` par le nom du service voulu (`Appointment`, `Billing`, `Notification`, etc.). Résultat attendu : une ligne `Now listening on: https://localhost:<port>`, sans ligne `fail:` répétée.

Pour conserver la sortie du service, par exemple pour y chercher des traces, rediriger la sortie dans un fichier :

```powershell
dotnet run --project Healthy.Patient/src/Healthy.Patient.Api --launch-profile https *> patient.log
```

**Utiliser Swagger** : ouvrir l'adresse Swagger du service, déplier l'opération, cliquer sur **Try it out**, remplir les champs, puis **Execute**. Le code HTTP et la réponse s'affichent sous **Server response**. En mode développement, il n'y a pas de bouton **Authorize** à utiliser.

Si le terminal affiche `address already in use`, une instance précédente tourne encore. L'arrêter par `Ctrl+C` dans son terminal, ou par `Get-Process Healthy.* | Stop-Process`, puis relancer.

## Étape 5 (mode Keycloak uniquement) : utilisateur de recette et jeton

Deux realms sont importés par `docker compose up -d` : **patients** (connexion par code SMS) et **professionals** (professionnels, back-office). Les cas de ce document utilisent le realm **professionals**.

1. Console Keycloak, choisir le realm **professionals** (en haut à gauche, pas **master**).
2. Utiliser un utilisateur de développement du realm : `e2e-admin` (mot de passe `e2e-dev-password`, rôle `admin`), `pro-multi` (`pro-dev-password`, rôle `doctor`, deux établissements), `pro-estab-admin`, `platform-admin`, `platform-verifier`, `platform-support` (`pro-dev-password`) ou `recette-user` (`recette-dev-password`, aucun rôle métier, cas « accès refusé »). Liste complète : [docs/SECURITE.md](../../SECURITE.md).
3. Pour un autre utilisateur : **Users**, puis **Create new user** (**Username**, **Email** avec **Email verified** activé, **First name**, **Last name**), onglet **Credentials**, **Set password** (**Temporary** désactivé), onglet **Role mapping**, **Assign role** : cocher le ou les rôles demandés par le cas.
4. Démarrer les services comme à l'étape 4, en ajoutant d'abord dans chaque terminal (et dans celui de la Gateway) :

   ```powershell
   $env:Authentication__Realms__Professionals__Authority = 'http://localhost:8080/realms/professionals'
   $env:Authentication__Realms__Patients__Authority = 'http://localhost:8080/realms/patients'
   $env:Authentication__RequireHttpsMetadata = 'false'
   ```

   L'audience `healthy-api` vient de la section `Authentication` du fichier `appsettings.json` de chaque API (et de la Gateway) : aucune variable `Authentication__Audience` n'est à définir (AN-07-09, itération 08). Un service dont un émetteur est renseigné sans audience refuse de démarrer, de même qu'un service où l'ancienne clé d'émetteur unique est renseignée.

5. Pour obtenir un jeton et appeler une API (client `healthy-e2e`, réservé au développement, seul client du flux par mot de passe) :

   ```powershell
   $token = (Invoke-RestMethod -Method Post http://localhost:8080/realms/professionals/protocol/openid-connect/token -Body @{
     client_id = 'healthy-e2e'; grant_type = 'password'; username = '<utilisateur>'; password = '<mot de passe>'
   }).access_token
   (Invoke-WebRequest http://localhost:5160/api/patients -Headers @{ Authorization = "Bearer $token" } -SkipHttpErrorCheck).StatusCode
   ```

## Outils de contrôle

**Lire une table** (terminal WSL). Exemple : les dernières lignes de l'outbox de Patient.

```bash
docker exec healthy-postgres psql -U postgres -d HealthyPatient -c 'SELECT "Id", "RoutingKey", "ProcessedAtUtc", "AttemptCount", "Error" FROM "OutboxMessages" ORDER BY "CreatedAtUtc" DESC LIMIT 3;'
```

Bases : `HealthyPatient`, `HealthyStaff`, `HealthyBilling`, `HealthyInventory`, `HealthyMedicalRecords`, `HealthyAppointment`, `HealthyNotification`.

**Console RabbitMQ.** Onglet **Queues** : nombre de messages par file (`Ready`). Onglet **Exchanges**, puis `healthy.exchange`, puis **Publish message** : publier un message à la main. Lire et rejouer une DLQ : voir [RUNBOOKS.md](../../RUNBOOKS.md), sections « Inspect the dead-letter queue » et « Re-publish a message from the DLQ ».

## Remettre le poste en état

- Arrêter les services (`Ctrl+C`) et **fermer leurs terminaux**.
- Si un terminal doit être réutilisé après un cas en mode Keycloak, y lancer : `Remove-Item env:Authentication__* -ErrorAction SilentlyContinue`.
- Le courtier doit être redémarré s'il a été arrêté pendant un cas : `docker start healthy-rabbitmq` (terminal WSL).
- L'infrastructure peut rester démarrée. Pour l'arrêter : `docker compose stop` (terminal WSL, depuis le dépôt).
