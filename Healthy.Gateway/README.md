# Healthy.Gateway

Gateway d'API YARP (Yet Another Reverse Proxy) du système de gestion hospitalière Seneya (nom de code `Healthy`) : point d'entrée unique vers les dix API de services. Elle relaie les requêtes selon le préfixe du chemin, authentifie les appelants, limite le débit, protège chaque backend par un circuit breaker, agrège leur santé et regroupe leurs documents Swagger. Le rôle de la Gateway dans l'architecture est décrit dans le [README racine](../README.md#healthygateway-yarp).

## Structure

```text
Healthy.Gateway/
├── Healthy.Gateway.slnx
├── src/Healthy.Gateway/
│   ├── Program.cs
│   ├── Extensions/    # Health checks agrégés, Swagger
│   ├── Middleware/    # Propagation de l'identifiant de corrélation vers les backends
│   ├── Resilience/    # Circuit breaker par cluster
│   └── appsettings.json
└── tests/Healthy.Gateway.Tests/   # Authentification, santé, circuit breaker, corrélation
```

## Ports

| Accès | Adresse |
| --- | --- |
| HTTP | <http://localhost:5160> |
| HTTPS | <https://localhost:7011> |
| Pile complète en conteneurs (`docker-compose.full.yml`) | port hôte 5160 (le conteneur écoute sur 8080) |

## Santé

- `GET /health` : santé agrégée, anonyme ; sonde le `/health` de chaque backend (et Redis quand il est configuré). Répond 200 si toutes les sondes sont saines, 503 sinon ; le JSON détaille l'état et la durée de chaque sonde ;
- `GET /health/ready` : alias de `/health` ;
- `GET /health/live` : vivacité sans dépendance, anonyme, 200 tant que le processus répond.

## Routes

Chaque préfixe est relayé tel quel, avec ou sans le segment de version : `/api/<ressource>/...` et `/api/v1/<ressource>/...` vont au même cluster. Les adresses ci-dessous sont celles de `appsettings.json` (HTTPS en développement local).

| Préfixe | Cluster | Backend (HTTPS) |
| --- | --- | --- |
| `/api/patients` | `patient-api` | `localhost:7007` |
| `/api/staff` | `staff-api` | `localhost:7010` |
| `/api/invoices` | `billing-api` | `localhost:7012` |
| `/api/items` | `inventory-api` | `localhost:7008` |
| `/api/medicalrecords` | `medicalrecords-api` | `localhost:7009` |
| `/api/appointments` | `appointment-api` | `localhost:7006` |
| `/api/notifications` | `notification-api` | `localhost:7013` |

Routes ajoutées à l'itération 17 (`v1` seulement ; cluster `payment-api`, `http://localhost:5174`) :

| Chemin | Cluster | Particularité |
| --- | --- | --- |
| `/api/v1/payments` | `payment-api` | authentifiée |
| `POST /api/v1/payments/webhooks/{provider}` | `payment-api` | **anonyme**, corps de 16 Kio au plus, débit limité ; signature vérifiée par Payment |
| `/api/v1/admin/payments` | `payment-api` | authentifiée |
| `/api/v1/support/accounts/{patientId}/appointments` | `appointment-api` | plus précise que la route de Patient |
| `/simulator/checkout/{reference}` | `payment-api` | page statique du simulateur, seulement si `SimulatorCheckout:Enabled` (faux par défaut) |

Le tableau ci-dessus ne reprend que les préfixes d'origine ; la liste complète est dans `appsettings.json`. Les routes de chaque service sont décrites dans le README du service. Exemple : `https://localhost:7011/api/invoices` est relayé vers `https://localhost:7012/api/invoices`.

**Authentification** : les routes relayées sont soumises à la politique de repli (utilisateur authentifié) : un appelant anonyme reçoit 401 avant tout relais quand Keycloak est activé. La Gateway n'applique pas le contrôle d'accès par rôle, vérifié par chaque API (voir [docs/SECURITE.md](../docs/SECURITE.md), § 4 et § 5).

## Exécution

Depuis la racine du dépôt :

```bash
dotnet run --project Healthy.Gateway/src/Healthy.Gateway/Healthy.Gateway.csproj
```

Ou depuis ce dossier :

```bash
cd Healthy.Gateway
dotnet run --project src/Healthy.Gateway/Healthy.Gateway.csproj
```

Les API appelées doivent tourner sur les ports ci-dessus (voir le README de chaque service), sans quoi `/health` répond 503 et les appels relayés échouent.

## Swagger

Dans l'environnement `Development`, `/swagger` sert une interface unique avec une liste déroulante : le document OpenAPI de chaque backend est récupéré par la Gateway sur `/swagger/docs/<cluster>.json` (par exemple `patient-api`), qui relaie le `/swagger/v1/swagger.json` du backend. Cet endpoint est soumis à la politique de repli (401 si l'appelant est anonyme avec Keycloak).

## Configuration

Fichier `src/Healthy.Gateway/appsettings.json` :

- `ReverseProxy` (`Routes`, `Clusters`) : routes et adresses des backends (`Destinations:default:Address`). Pour un autre environnement, surcharger les adresses dans `appsettings.Development.json` ou par variables d'environnement (par exemple `ReverseProxy__Clusters__patient-api__Destinations__default__Address`), comme le fait `docker-compose.full.yml` avec les adresses des conteneurs ;
- `Authentication:Realms:Patients:Authority` et `Authentication:Realms:Professionals:Authority` (vides par défaut) et `Authentication:Audience` (`healthy-api`) : voir [docs/SECURITE.md](../docs/SECURITE.md), § 5 ;
- `Cors` : voir le [README racine](../README.md#configuration) ;
- `RateLimiting` : fenêtre fixe par adresse IP ou par utilisateur authentifié (`Default:PermitLimit` à 100 et `Default:WindowSeconds` à 60 par défaut ; `Disabled: true` la désactive) ; `/health` et `/swagger` ne sont pas limités ;
- `Redis` (`ConnectionString`, vide par défaut, et `InstanceName`) : cache distribué facultatif ;
- `CircuitBreaker` (section facultative) : `FailureRatio` (0,5), `MinimumThroughput` (5), `SamplingDurationSeconds` (30), `BreakDurationSeconds` (30) et `ConnectTimeoutSeconds` (10) ; quand un cluster échoue de façon répétée, le circuit s'ouvre et la Gateway répond 503 pour ce cluster jusqu'à la fin de la durée d'ouverture.

L'identifiant de corrélation (`X-Correlation-ID`) est repris de la requête ou généré, transmis aux backends et renvoyé dans la réponse.

### Timeouts (Gateway → backends)

- **Délai d'activité de la requête** : chaque cluster a `ReverseProxy:Clusters:<id>:HttpRequest:ActivityTimeout` (valeur du dépôt : `00:00:30`). Sans activité (aucun octet envoyé ou reçu) pendant cette durée, le proxy annule la requête et la Gateway répond 504. À augmenter par cluster si un backend a besoin de plus de temps (par exemple des rapports longs).
- **Délai de connexion** : la connexion TCP au backend est limitée par `CircuitBreaker:ConnectTimeoutSeconds` (10 par défaut). À augmenter si les backends acceptent lentement les connexions (par exemple au démarrage à froid).

Un backend lent ou bloqué ne retient donc pas indéfiniment les connexions de la Gateway ; ajuster ces valeurs à l'environnement. Procédure d'exploitation : [docs/RUNBOOKS.md](../docs/RUNBOOKS.md#santé-et-délais-dattente-de-la-gateway).

## Tests

```bash
dotnet test Healthy.Gateway/Healthy.Gateway.slnx --filter "Category!=Integration"
```

Les tests de bout en bout contre la pile complète sont dans [Healthy.E2E](../Healthy.E2E/README.md).
