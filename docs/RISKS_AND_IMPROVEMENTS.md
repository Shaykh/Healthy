# Risques restants et pistes d'amélioration

Ce registre ne liste que les risques **encore ouverts** au 30/11/2026, après les chantiers 1 à 9 du [plan de travail](PLAN_DE_TRAVAIL.md). Les risques traités par ces chantiers (format d'erreur ProblemDetails, extraction de `ToObjectResult`, délais d'attente de la Gateway, plafond du lot de l'outbox, sonde de liveness, métriques et environnement OpenTelemetry, validateurs obligatoires par commande et requête, audit des dépendances, runbooks, E2E) ne figurent plus ici : leur état est tenu par le plan de travail et les notes de réalisation (`docs/realisation/`).

Les actions à planifier, dont le test de connexion PKCE en navigateur (5.C.4), sont dans le backlog du [plan de travail](PLAN_DE_TRAVAIL.md). Chaque risque ci-dessous a été vérifié dans le code ou la configuration à la date indiquée ; la colonne « Constat » dit où.

---

## Sécurité

| Sujet | Constat | Recommandation |
| --- | --- | --- |
| **Valeurs par défaut de développement versionnées** | Les `appsettings.json` des API contiennent `Password=healthy_app_dev` (rôle `healthy_app`, itération 09) et `amqp://guest:guest@…` ; `.env.example` et les fichiers compose portent les mêmes défauts (PostgreSQL `postgres` pour l'administration, `healthy_app_dev` et `healthy_migrator_dev` pour les rôles des services et des migrations, RabbitMQ `guest`, Keycloak `admin` / `admin`, Keycloak lancé en `start-dev`). | Ne jamais déployer ces fichiers tels quels : surcharger par variables d'environnement ou un gestionnaire de secrets (voir la liste de contrôle de production du [README](../README.md#liste-de-contrôle-production-et-déploiement)). `.env` est ignoré par git. |
| **Realms Keycloak de développement** | `docker/keycloak/realm-professionals.json` et `realm-patients.json` créent des utilisateurs aux mots de passe de développement (`e2e-admin` / `e2e-dev-password`, rôle `admin`, etc.), le client `healthy-e2e` autorisé au flux par mot de passe, et le simulateur SMS expose les codes OTP sans authentification (`/realms/patients/sms-simulator`). | Ne pas importer ces realms ni activer le simulateur hors développement ; créer les realms et les clients de production (publics, PKCE, sans *password grant*) avec un adaptateur SMS réel. |
| **CORS permissif par défaut** | Sans section `Cors`, toute origine est autorisée (`CorsServiceCollectionExtensions`) ; les `appsettings.json` des API n'en déclarent pas et celui de la Gateway fixe `AllowAnyOrigin: true`. | En production, déclarer `Cors:AllowAnyOrigin: false` et `Cors:AllowedOrigins` sur la Gateway et sur toute API appelée par un navigateur. |
| **Limitation de débit locale à chaque instance** | Le limiteur (`AddApiRateLimiting`) est une fenêtre fixe en mémoire, partitionnée par `sub` du jeton ou par adresse IP distante ; aucun `UseForwardedHeaders` n'est configuré. Derrière un répartiteur de charge, les clients partagent l'adresse IP du répartiteur, et plusieurs instances n'ont pas de compteur commun. | Configurer les en-têtes transférés si un reverse proxy est ajouté ; traiter la limitation à la périphérie si plusieurs instances de la Gateway sont déployées. |

## Messagerie et événements

| Sujet | Constat | Recommandation |
| --- | --- | --- |
| **Données personnelles dans les événements** | Plusieurs événements d'intégration contiennent des données personnelles ou de santé en clair, sans classification dans l'enveloppe ([catalogue](events/catalogue-evenements.md), section 5). | Définir une classification et réduire le contenu des événements avant d'exposer le courtier à d'autres consommateurs. |
| **Ordre et versions des événements** | L'ordre des messages n'est pas garanti ; le DLX `healthy.dlx` est partagé par tous les services ; les événements n'ont ni version ni identifiant de corrélation applicatif (catalogue, section 5). | Ajouter un champ de version avant toute évolution incompatible d'un événement ; ne pas supposer un ordre entre files. |
| **Pas de supervision de la DLQ ni de l'outbox** | Aucun compteur applicatif n'existe pour les messages en DLQ ni pour les lignes d'outbox en erreur (aucun `Meter` dans `Healthy.Shared`) : seuls les journaux, la console RabbitMQ et la table `OutboxMessages` permettent de les repérer. | Alerter sur la longueur des files `*.dlq` (métriques RabbitMQ) et sur les lignes d'`OutboxMessages` dont `Error` est renseigné (voir [docs/RUNBOOKS.md](RUNBOOKS.md)). |
| **Nouvelles tentatives de l'outbox illimitées par défaut** | `OutboxProcessor:MaxPublishAttempts` vaut 0 par défaut (nouvelles tentatives sans limite) ; une ligne qui échoue durablement est retentée à chaque scrutation. | Fixer une valeur par environnement et surveiller `AttemptCount` et `Error`. |
| **Une seule facture par rendez-vous** | L'index unique `IX_Invoices_AppointmentId_Unique` interdit un avoir ou une refacturation pour un même rendez-vous (catalogue, § 2.3, décision D6 de l'itération 02). | Rouvrir la décision si le besoin métier apparaît. |
| **Événements sans consommateur** | Huit événements sont publiés sans consommateur (catalogue, § 2.1). | À l'ajout d'un consommateur, mettre à jour le catalogue et prévoir un magasin d'idempotence durable (déjà fourni par `AddIntegrationEventConsumer`). |

## Résilience et exploitation

| Sujet | Constat | Recommandation |
| --- | --- | --- |
| **Disjoncteur par cluster** | La Gateway a un disjoncteur Polly par cluster ; aucun état n'est exposé (pas d'endpoint d'inspection) et il n'existe pas de mode dégradé global quand tous les backends sont indisponibles. | Exposer l'état des disjoncteurs si l'exploitation en a besoin. |
| **Readiness agrégée de la Gateway** | `/health` et `/health/ready` renvoient 503 dès qu'un backend est indisponible ; seule `/health/live` ne dépend d'aucun backend. | Utiliser `/health/live` comme sonde de vivacité d'un orchestrateur. |
| **Aucune cible de déploiement** | Le dépôt fournit des images, un compose « full » et un job de migrations ; il ne définit pas d'environnement de déploiement. Les migrations ne sont pas appliquées au démarrage des API. | Définir la cible et l'ordre migration puis API avant la première mise en production (voir [docs/CHAINE_CI_CD.md](CHAINE_CI_CD.md) et [docs/RUNBOOKS.md](RUNBOOKS.md)). |
| **Découverte de services** | Les adresses des backends sont configurées explicitement dans `ReverseProxy:Clusters` ; il n'y a pas de client de découverte. | Suffisant à l'échelle actuelle ; documenter le DNS interne si un orchestrateur est adopté. |
| **Validations après fusion de l'itération 06** | Publication des images sur GHCR, vérification de la provenance et des SBOM, pré-version `v0.1.0-rc.1` : à faire après la fusion dans `develop` (décision D16 ; plan de travail, 6.9 et 6.10). La provenance produite par Buildx n'est pas signée (limite acceptée). | Les jouer, puis consigner le résultat dans la note de l'itération 06. |

## Code et tests

| Sujet | Constat | Recommandation |
| --- | --- | --- |
| **SQL brut limité à Shared** | `ExecuteSqlRaw`, `SqlQueryRaw` et `FromSqlRaw` sont utilisés uniquement dans `Healthy.Shared.Infrastructure` (outbox, magasin d'idempotence, purge) ; les noms de tables viennent des métadonnées EF et les valeurs sont passées en paramètres. Aucun service n'en utilise. | Continuer à interdire le SQL brut construit avec une entrée utilisateur. |
| **Couverture de Shared à son seuil** | Le seuil de couverture de `Healthy.Shared` est à sa valeur mesurée (60 %) ([docs/CHAINE_CI_CD.md](CHAINE_CI_CD.md)) : toute baisse fait échouer le job `backend`. | Ajouter des tests à Shared avant de modifier sa logique ; ne jamais baisser le seuil (règle du cliquet). |
| **Connexion PKCE du Dashboard non testée en navigateur** | Les tests du Dashboard (Vitest, jsdom) ne jouent pas la connexion Keycloak réelle ; les origines web du client `healthy-api` ne sont vérifiées que manuellement (AN-07-08, backlog 5.C.4 du plan de travail). | Introduire un outil de test en navigateur dans un chantier dédié. |
| **Dashboard partiel** | Seuls les domaines Patients et Personnel ont un écran (voir [docs/FRONTEND_ARCHITECTURE.md](FRONTEND_ARCHITECTURE.md)). | Planifier les écrans manquants (rendez-vous, dossiers médicaux, facturation, inventaire, notifications). |
| **Publication de `Healthy.Shared` en `ProjectReference`** | Une modification de Shared touche les sept services ; décision conservée à l'itération 06 ([ADR 0001](adr/0001-shared-en-project-reference.md)). | Réévaluer si les services doivent se déployer indépendamment. |

---

## Priorités

- **Haute** : aucune ne bloque le développement local. Avant un déploiement hors développement : valeurs par défaut versionnées, realm de développement, CORS et cible de déploiement.
- **Moyenne** : supervision de la DLQ et de l'outbox, classification des données des événements, validations de l'itération 06.
- **Faible** : disjoncteurs, découverte de services, écrans du Dashboard.
