# Cahier de recette - Iteration 07 : Migration Angular 19 → 22

Périmètre : chantier 9 (9.1 à 9.9), Dashboard uniquement, sans changement fonctionnel. Plan : [planning/iteration-07-migration-angular.md](../../../planning/iteration-07-migration-angular.md). Note : [implementation-notes/iteration-07.md](../implementation-notes/iteration-07.md).

Statut de la campagne : **recette de référence sur Angular 19 : à jouer** (par l'utilisateur ; aucun résultat n'est consigné ici tant qu'elle n'est pas jouée). Les campagnes suivantes (après les Tasks 3, 4, 6 puis campagne finale en Task 10) comparent chaque cas aux captures de référence.

## Principe

- **Task 5 avancée (D15)** : Transloco est passé à `@jsverse/transloco` 8 sur Angular 19. Les captures de référence se prennent de préférence **sur le commit d'avant la Task 5** (Tasks 1 et 2 seulement) ; sinon la référence est « Angular 19 + `@jsverse/transloco` 8 » (sans différence visuelle attendue) et l'indiquer ici à la prise des captures : « Référence prise sur : ______ ».
- Les 8 cas sont **manuels** (navigateur, connexion Keycloak) et se rejouent à l'identique à chaque étape (D3).
- Les captures de la référence sont prises **sur Angular 19, avant la Task 3**, et rangées dans `docs/realisation/recette/captures/iteration-07/` (dossier à créer par l'utilisateur), nommées `CT-07-00X-<étape>-ng19.png` ; les campagnes suivantes utilisent le suffixe `-ng20`, `-ng21`, `-ng22`.
- Un cas est « OK » si les résultats attendus sont obtenus **et** si l'aspect visuel (thème PrimeNG) est comparable à la capture de référence.

## État de la référence et des campagnes (27/11/2026)

- Les captures de référence ne sont **pas encore prises** : `docs/realisation/recette/captures/iteration-07/` est absent. Elles se prennent sur `f3589de` (Angular 19, Transloco `@ngneat`) ou `a9f0e8c` (Angular 19, Transloco `@jsverse`, sans différence visuelle attendue) **par un checkout séparé** (par exemple `git worktree add ../healthy-ref a9f0e8c`, puis `npm ci` dans `Healthy.Dashboard`), jamais sur la branche de travail qui porte Angular 20 ou plus.
- La comparaison CT-07-001 à 008 de la **Task 3 (Angular 20, PrimeNG 20)** est **à jouer** par l'utilisateur ; idem pour la Task 4 le moment venu. Aucun résultat n'est consigné ici.

## Prérequis de l'environnement de recette

Voir [environnement-recette-locale.md](environnement-recette-locale.md) (étapes 1 à 5) ; ci-dessous la version propre à cette recette.

1. **Ports libres** : 5432 (PostgreSQL), 5672 et 15672 (RabbitMQ), **8080 (Keycloak)**, 5160 (Gateway), 7007 (Patient), 7010 (Staff), 4200 (Dashboard). Constat du 27/11/2026 : 8080 est libre (Windows et WSL) ; en revanche, sous WSL, des conteneurs étrangers au dépôt occupent 5432 (`docker-my-rock-db-1`) et 6379 (`redis-extranet`) : arrêter celui du 5432 le temps de la campagne (`docker stop docker-my-rock-db-1`) ; Redis n'est pas nécessaire.
2. **Infrastructure** (terminal WSL, depuis `/mnt/c/Cheick/healthy`) :

   ```bash
   docker compose up -d postgres rabbitmq keycloak
   docker compose ps
   ```

   Keycloak met environ une minute à répondre sur `http://localhost:8080`. **Le realm est importé au premier démarrage seulement** : si le volume Keycloak existe déjà d'une campagne précédente, `recette-user` n'existe pas ; supprimer le volume (`docker compose down -v` : détruit aussi les données PostgreSQL locales) ou créer l'utilisateur à la main selon l'étape 3 de [CT-03-006](iteration-03.md).
3. **Bases à jour** (PowerShell, racine du dépôt) : migrations Patient et Staff (`dotnet ef database update …`, voir l'environnement de recette locale, étape 2).
4. **Services en mode Keycloak**, un terminal PowerShell neuf par service, avec `$env:Authentication__Authority = 'http://localhost:8080/realms/healthy'` et `$env:Authentication__RequireHttpsMetadata = 'false'`, puis `dotnet run --project Healthy.<Service>/src/Healthy.<Service>.Api --launch-profile https` pour **Patient**, **Staff** et `Healthy.Gateway/src/Healthy.Gateway` (la Gateway valide aussi le jeton).
5. **Dashboard** : `cd Healthy.Dashboard; npm ci; npm start` ; ouvrir `http://localhost:4200` (configuration `development` : Keycloak `http://localhost:8080`, realm `healthy`, client `healthy-api`, Gateway `http://localhost:5160`).
6. **Navigateur** : fenêtre de navigation privée ou profil vierge (pas de session Keycloak ni de langue mémorisée) ; consigner la version du navigateur.

### Comptes de recette (realm de développement `docker/keycloak/realm-healthy.json`)

| Compte | Mot de passe | Rôle realm | Usage |
| --- | --- | --- | --- |
| `e2e-admin` | `e2e-dev-password` | `admin` | CT-07-001, 003 à 008 |
| `recette-user` | `recette-dev-password` | `user` seul (aucun rôle métier) | CT-07-002 |

Comptes de développement uniquement, jamais en environnement réel (voir `docs/SECURITE.md`).

### Données

- Patients : au moins 25 patients en base (pour exercer la pagination), dont un nom contenant `Test` pour la recherche. À créer par Swagger Patient ou par le Dashboard (CT-07-003).
- Staff : au moins 25 membres (idem), de types Medical et NonMedical, rôles variés.
- Le patient et le membre du personnel créés par CT-07-003 et CT-07-004 sont supprimés en fin de cas : l'état de départ est retrouvé.

## Cas de test

| CT | Cas | Type | Compte | Statut référence (Angular 19) |
| --- | --- | --- | --- | --- |
| CT-07-001 | Connexion Keycloak (PKCE), puis déconnexion | Manuel | `e2e-admin` | À jouer |
| CT-07-002 | Utilisateur sans le rôle requis → page « accès refusé » | Manuel | `recette-user` | À jouer |
| CT-07-003 | Patients : liste (pagination, recherche), détail, création, modification, suppression | Manuel | `e2e-admin` | À jouer |
| CT-07-004 | Staff : mêmes actions | Manuel | `e2e-admin` | À jouer |
| CT-07-005 | Changement de langue FR/EN, persistance après rechargement | Manuel | `e2e-admin` | À jouer |
| CT-07-006 | Erreur API (backend arrêté) → message lisible, correlation ID transmis | Manuel | `e2e-admin` | À jouer |
| CT-07-007 | Tableau de bord admin : état de santé de la Gateway | Manuel | `e2e-admin` | À jouer |
| CT-07-008 | Fil d'Ariane et navigation | Manuel | `e2e-admin` | À jouer |

## Détail

### CT-07-001 : connexion et déconnexion

1. Ouvrir `http://localhost:4200` (aucune session). **Attendu** : redirection vers la page de connexion Keycloak du realm `healthy` (URL `http://localhost:8080/realms/healthy/protocol/openid-connect/auth…` avec `code_challenge` et `code_challenge_method=S256` : PKCE). Capture `CT-07-001-login-ng19.png`.
2. Se connecter avec `e2e-admin` / `e2e-dev-password`. **Attendu** : retour sur `http://localhost:4200/`, tableau de bord affiché, nom `e2e-admin` visible dans l'en-tête, bouton « Sign out » ; aucune bannière d'erreur de connexion. Capture `CT-07-001-dashboard-ng19.png`.
3. Menu de navigation. **Attendu** : liens Dashboard, Patients et Staff visibles (rôle `admin`).
4. Cliquer « Sign out ». **Attendu** : déconnexion Keycloak puis retour à l'application, qui redemande la connexion (retour à l'étape 1).

### CT-07-002 : accès refusé

1. Se connecter avec `recette-user` / `recette-dev-password`. **Attendu** : tableau de bord affiché (la route racine ne requiert que la connexion) ; les liens Patients et Staff **absents** du menu. Capture `CT-07-002-menu-ng19.png`.
2. Saisir `http://localhost:4200/patients` dans la barre d'adresse. **Attendu** : page « Access denied » avec le texte « Your account does not have permission to open this section of the admin app. », la politique requise `RequireReceptionistOrAbove` et le bouton « Back to dashboard ». URL `/access-denied?policy=RequireReceptionistOrAbove`. Capture `CT-07-002-denied-ng19.png`.
3. Répéter avec `/staff`. **Attendu** : même page, même politique.
4. « Back to dashboard ». **Attendu** : retour à `/`.
5. Se déconnecter.

### CT-07-003 : Patients

Connecté en `e2e-admin`, menu Patients.

1. **Liste** : tableau (Patient #, Name, Date of birth, Email, Phone, Last activity), pagination ; changer de page. **Attendu** : le texte « Showing x to y of N » suit la page ; aucune erreur. Capture `CT-07-003-liste-ng19.png`.
2. **Recherche** : saisir `Test` puis « Search ». **Attendu** : liste filtrée ; une recherche sans résultat affiche « No patients found. ».
3. **Détail** : ouvrir un patient. **Attendu** : carte « Details » (naissance, e-mail, téléphone, dernière activité), fil d'Ariane avec le nom complet. Capture `CT-07-003-detail-ng19.png`.
4. **Création** : « New patient », renseigner prénom, nom, date de naissance (obligatoires), e-mail valide ; « Create ». **Attendu** : toast « Patient created », patient dans la liste. Contrôle de validation : champs vides → « Required », e-mail invalide → « Invalid email ». Capture `CT-07-003-creation-ng19.png`.
5. **Modification** : sur le détail, « Edit », changer le téléphone, « Save changes ». **Attendu** : toast « Patient updated », valeur mise à jour.
6. **Suppression** : « Delete », confirmer. **Attendu** : boîte « Confirm delete », toast « Deleted », retour à la liste sans le patient.

### CT-07-004 : Staff

Mêmes étapes que CT-07-003, menu Staff, avec en plus : filtre par type (All types, Medical, Non-medical) et filtre par rôle. Capture `CT-07-004-liste-ng19.png`, `CT-07-004-detail-ng19.png`, `CT-07-004-creation-ng19.png`. Création : prénom, nom, type, rôle, spécialités et planning selon le formulaire.

### CT-07-005 : langue

1. Sélecteur « Language » de l'en-tête : choisir « Français ». **Attendu** : libellés du menu, des tableaux, et des boutons passent en français sans rechargement. Capture `CT-07-005-fr-ng19.png`.
2. Recharger la page (F5). **Attendu** : la langue française est conservée (clé `healthy.lang` du `localStorage`) ; l'attribut `lang` de `<html>` vaut `fr`.
3. Repasser en « English », recharger. **Attendu** : anglais conservé.

### CT-07-006 : erreur API

1. Arrêter l'API Patient (`Ctrl+C` dans son terminal), laisser la Gateway.
2. Ouvrir Patients. **Attendu** : message d'erreur lisible (toast « Patients » avec le détail renvoyé : erreur réseau ou réponse d'erreur de la Gateway), pas d'écran vide ni de blocage. Capture `CT-07-006-erreur-ng19.png`.
3. Onglet Réseau des outils de développement (F12) : ouvrir la requête `GET /api/v1/Patients`. **Attendu** : en-tête de requête `X-Correlation-ID` présent (UUID), **identique** pour toutes les requêtes du même onglet ; en-tête `Authorization: Bearer …` présent. Noter la valeur. Capture `CT-07-006-reseau-ng19.png`.
4. Redémarrer l'API Patient (même terminal, même mode Keycloak).

### CT-07-007 : état de santé de la Gateway

1. Tableau de bord (`/`). **Attendu** : carte « Platform health & performance » avec le statut agrégé, les sondes par service et la mesure « Gateway health RTT » ; bouton « Refresh health ». Capture `CT-07-007-sante-ng19.png`.
2. « Refresh health ». **Attendu** : valeurs rafraîchies.
3. Arrêter la Gateway puis « Refresh health ». **Attendu** : message « Unable to reach Gateway /health. ». Redémarrer la Gateway.

### CT-07-008 : fil d'Ariane et navigation

1. Dashboard → Patients → un patient. **Attendu** : fil d'Ariane « … > Patients > <nom du patient> », chaque segment amont cliquable ; le lien « Patients » ramène à la liste.
2. Même parcours côté Staff. **Attendu** : segment final = nom du membre.
3. Un identifiant de patient inexistant dans l'URL. **Attendu** : libellé de repli (« Patient <id> »), pas d'écran blanc.
4. Boutons précédent / suivant du navigateur. **Attendu** : navigation cohérente, fil d'Ariane à jour.
5. Menu : lien actif surligné (Dashboard, Patients, Staff).

## Remise en état

Arrêter les services et fermer leurs terminaux ; `Remove-Item env:Authentication__* -ErrorAction SilentlyContinue` si un terminal est réutilisé ; relancer le conteneur arrêté pour le 5432 si besoin (`docker start docker-my-rock-db-1`).

## Synthèse de campagne

| Campagne | Date | Angular | Résultat | Écarts |
| --- | --- | --- | --- | --- |
| Référence | – | 19.2 | À jouer | – |
| Après Task 3 | – | 20 | Non jouée | – |
| Après Task 4 | – | 21 | Non jouée | – |
| Après Task 6 | – | 22 | Non jouée | – |
| Finale (Task 10) | – | 22 | Non jouée | – |

## Automatisation

Le filet de tests unitaires de la Task 2 (97 tests Karma / Jasmine sur Angular 19.2, 27/11/2026) couvre gardes, policies, intercepteurs, `httpErrorDetail` et services API ; il ne remplace pas ces cas manuels (connexion Keycloak réelle, rendu PrimeNG).
