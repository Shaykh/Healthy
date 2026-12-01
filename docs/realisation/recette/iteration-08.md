# Cahier de recette - Iteration 08 : Documentation et commentaires en français

Périmètre : correctifs reportés de l'itération 07 et Swagger (Task 2 : AN-07-09, AN-07-01, AN-07-02, AN-07-03, REV-07-018, D12). La documentation Markdown et les commentaires XML en français (Tasks 3 à 15) relèvent de la relecture et des contrôles de l'itération, pas de ce cahier. Plan : [planning/iteration-08-documentation-et-commentaires-fr.md](../../../planning/iteration-08-documentation-et-commentaires-fr.md). Note : [implementation-notes/iteration-08.md](../implementation-notes/iteration-08.md).

Statut de la campagne : **jouée, OK** (séance du 01/12/2026). CT-08-001 à 007 OK, dont CT-08-006 et 007 ajoutés pendant la séance pour les anomalies REV-08-011 et AN-08-01, corrigées le jour même ; rattrapage CT-03-006 OK. CT-08-005 ne peut être joué qu'**à la Task 15** : les descriptions Swagger en français n'existent qu'après la traduction des commentaires XML des contrôleurs.

## Principe

- CT-08-001, 003, 004 et 005 sont **manuels** (navigateur, Keycloak, Swagger) ; CT-08-002 est **automatisé** (son pas-à-pas manuel est facultatif).
- Les mécanismes de CT-08-003 et CT-08-004 (restitution des messages de champ, messages traduits par statut HTTP) et de CT-08-005 (`IncludeXmlComments`) sont aussi prouvés par des tests automatisés, cités dans chaque cas ; le cas manuel contrôle le rendu réel.
- Un cas est « OK » si les résultats attendus sont obtenus.

## Prérequis de l'environnement de recette

Voir [environnement-recette-locale.md](environnement-recette-locale.md) (étapes 1 à 5, puis la section Keycloak pour l'utilisateur de recette) ; ci-dessous les points propres à cette recette.

0. **Volume PostgreSQL** : depuis le passage à `postgres:19-alpine` et le nouveau montage (D16), un volume créé en PostgreSQL 16 n'est plus lisible (le conteneur s'arrête avant d'être sain). Recréer le volume local selon `docs/RUNBOOKS.md` (« Montée de PostgreSQL 16 vers 18 ou plus : recréer le volume local »), puis migrer les bases.
1. **Infrastructure** (terminal WSL) : `docker compose up -d postgres rabbitmq keycloak` ; Keycloak répond sur `http://localhost:8080` après environ une minute. Bases Patient et Staff migrées (étape 2 de l'environnement de recette locale).
2. **Services en mode Keycloak**, un terminal PowerShell neuf par service, avec **uniquement** :

   ```powershell
   $env:Authentication__Authority = 'http://localhost:8080/realms/healthy'
   $env:Authentication__RequireHttpsMetadata = 'false'
   ```

   **Aucune variable `Authentication__Audience`** : l'audience `healthy-api` vient de l'`appsettings.json` de chaque API et de la Gateway (AN-07-09). Puis `dotnet run --project Healthy.<Service>/src/Healthy.<Service>.Api --launch-profile https` pour **Patient** et **Staff**, et `dotnet run --project Healthy.Gateway/src/Healthy.Gateway` pour la Gateway.
3. **Dashboard** : `cd Healthy.Dashboard; npm ci; npm start` ; ouvrir `http://localhost:4200` dans une fenêtre de navigation privée.
4. **Compte** : `e2e-admin` / `e2e-dev-password` (rôle `admin`, realm de développement `docker/keycloak/realm-healthy.json`). Comptes de développement uniquement.

## Cas de test

| CT | Cas | Corrige | Type | Test automatisé ou compte | Statut |
| --- | --- | --- | --- | --- | --- |
| CT-08-001 | Connexion au Dashboard et liste des patients **sans** variable d'audience | AN-07-09 | Manuel | `e2e-admin` | OK (01/12/2026) |
| CT-08-002 | Démarrage refusé quand `Authority` est renseignée sans `Audience` | AN-07-09 | Auto | `AuthenticationServiceExtensionsTests.Given_AuthorityWithoutAudience_When_Registering_Then_Throws` (Healthy.Shared.Infrastructure.Tests) | OK (01/12/2026) |
| CT-08-003 | Erreur de validation lisible (messages de l'API restitués) | AN-07-01 | Manuel | `e2e-admin` ; mécanisme : `http-error.util.spec.ts`, `Given_ProblemJsonWithValidationErrors_When_Formatted_Then_ReturnsFieldMessages` | OK (01/12/2026, joué avant AN-08-01) |
| CT-08-004 | Message d'erreur traduit en français et en anglais (membre du personnel introuvable) | AN-07-03 | Manuel | `e2e-admin` ; mécanisme : `http-error.util.spec.ts`, `Given_FrenchActiveLang_When_Formatted_Then_ReturnsFrenchStatusMessageAndApiDetailUnchanged` | OK (01/12/2026) |
| CT-08-006 | Santé de la plateforme affichée quand la Gateway est dégradée (503) | REV-08-011 | Manuel | `e2e-admin` ; mécanisme : `gateway-health.service.spec.ts`, `Given_DegradedBackends_When_GetHealthReturns503WithHealthBody_Then_ReturnsBodyWithLatency` ; `admin-dashboard.component.spec.ts`, `Given_HttpError_When_RequestFails_Then_TranslatedStatusMessageIsShown` | OK (01/12/2026) |
| CT-08-007 | Formulaires Patient et Personnel : longueurs maximales de l'API, message de longueur traduit | AN-08-01 | Manuel | `e2e-admin` ; mécanisme : `patient-form.component.spec.ts` et `staff-form.component.spec.ts`, `Given_<champ>_AboveApiLimit_When_Blurred_Then_MaxLengthMessageShownAndSubmitDisabled` | OK (01/12/2026) |
| CT-08-005 | Descriptions Swagger en français (joué à la Task 15) | D12 | Manuel | Aucun compte (mode développement) ; mécanisme : `ApiSwaggerDocumentationTests.Given_DevelopmentApi_When_GetSwaggerDocument_Then_ContainsControllerActionSummary` (Healthy.Shared.Web.Tests) | OK (01/12/2026) |

## Détail

### CT-08-001 : connexion et liste des patients sans variable d'audience

Prérequis : services Patient, Staff et Gateway démarrés comme ci-dessus, **sans** `Authentication__Audience`.

1. Dans chacun des trois terminaux de service, vérifier l'absence de la variable : `Get-ChildItem Env:Authentication__*`. **Attendu** : seules `Authentication__Authority` et `Authentication__RequireHttpsMetadata` sont listées.
2. Ouvrir `http://localhost:4200`. **Attendu** : redirection vers la page de connexion Keycloak du realm `healthy`.
3. Se connecter avec `e2e-admin` / `e2e-dev-password`. **Attendu** : retour sur le tableau de bord, nom `e2e-admin` visible dans l'en-tête, aucune bannière d'erreur de connexion.
4. Menu **Patients**. **Attendu** : la liste s'affiche (au moins une ligne si des patients existent, sinon le message « Aucun patient » / « No patients found. »), **sans** erreur 401. Dans l'onglet Réseau (F12), la requête `GET /api/v1/Patients` répond 200.
5. Menu **Personnel** (Staff). **Attendu** : même résultat, requête `GET /api/v1/Staff` en 200 (c'est le cas qui échouait avant la correction : Staff ne déclarait pas l'audience dans son `appsettings.json`, AN-07-09).
6. Se déconnecter.

**Résultat (01/12/2026) : OK.** `GET /api/v1/Patients` répond 200, sans aucun 401, avec les services démarrés sans `Authentication__Audience`. Le message de liste vide anglais « No patients found. » est conforme : en anglais, « No » suivi d'un nom dénombrable prend le pluriel.

### CT-08-002 : démarrage refusé avec `Authority` sans `Audience`

**Automatisé.** Depuis la racine du dépôt (PowerShell), sans Docker :

```powershell
dotnet test Healthy.Shared/Healthy.Shared.slnx --filter "FullyQualifiedName~Given_AuthorityWithoutAudience_When_Registering_Then_Throws"
```

**Attendu** : 4 cas verts (`Development` avec audience absente ou vide, `Production` avec audience blanche, `Staging` avec audience absente) ; le message d'exception contient `Authentication:Audience is required when Authentication:Authority is set`.

**Contrôle manuel facultatif** (terminal PowerShell neuf) :

```powershell
$env:Authentication__Authority = 'http://localhost:8080/realms/healthy'
$env:Authentication__Audience = ' '
dotnet run --project Healthy.Staff/src/Healthy.Staff.Api --launch-profile https
```

**Attendu** : le service ne démarre pas ; l'erreur affichée est `System.InvalidOperationException: Authentication:Audience is required when Authentication:Authority is set. Set it to the expected token audience (e.g. healthy-api).` Fermer ensuite le terminal (la variable y reste active).

**Résultat (01/12/2026) : OK.**

### CT-08-003 : erreur de validation lisible

Prérequis : CT-08-001 joué (session `e2e-admin`), langue française choisie dans le sélecteur « Langue ».

1. Menu **Patients**, « Nouveau patient ». Renseigner un prénom, un nom, une **date de naissance dans le futur** (par exemple l'an prochain) ; valider.
2. **Attendu** : le formulaire accepte la saisie (la date n'est contrôlée que par l'API) ; une notification d'erreur « Échec de la création » affiche « Les données envoyées sont invalides. » **suivie du message de l'API** (en anglais : `Date of birth cannot be in the future.`). Le message n'est plus le seul titre générique `Bad Request`.
3. Recommencer avec un **prénom de 101 caractères** (le formulaire accepte 200, l'API 100). **Attendu** : « Les données envoyées sont invalides. » suivi de `First name cannot exceed 100 characters.`.
4. Annuler le formulaire : aucun patient n'est créé.

**Résultat (01/12/2026) : OK.** Étape 2 : « Les données envoyées sont invalides. Date of birth cannot be in the future. ». Le message bilingue est conforme à D8 : le message principal est traduit par le Dashboard, le message de l'API est restitué tel quel, en anglais. Étape 3 : avec un prénom de plus de 200 caractères, le formulaire bloquait la saisie en affichant à tort « Obligatoire » (anomalie AN-08-01) ; avec exactement 101 caractères, le résultat attendu est obtenu.

**Depuis la correction d'AN-08-01** (même jour), le formulaire limite le prénom à 100 caractères, comme l'API : l'étape 3 ne peut plus atteindre l'API. Le refus d'une saisie trop longue est désormais vérifié par CT-08-007 ; la restitution des messages de l'API reste vérifiée par l'étape 2.

### CT-08-004 : message traduit en français et en anglais

Prérequis : session `e2e-admin`.

1. Langue **Français**. Saisir dans la barre d'adresse `http://localhost:4200/staff/00000000-0000-0000-0000-000000000000` (identifiant inexistant). **Attendu** : message d'erreur de la page ou notification « Élément introuvable. » suivi du `detail` de l'API, **en anglais** (par exemple `Staff member … not found`), car il est restitué tel que reçu (D8). Capture facultative.
2. Passer en **English** (sélecteur « Language »), recharger l'adresse précédente. **Attendu** : « Item not found. » suivi du même `detail` anglais.
3. Arrêter le service Staff (`Ctrl+C`), ouvrir **Personnel** en français. **Attendu** : message d'erreur du statut (réponse d'erreur de la Gateway : « Erreur du serveur : réessayez plus tard. » ou « Erreur réseau : … » selon le cas), en français, jamais le texte anglais en dur d'avant la correction. Redémarrer le service Staff.

**Résultat (01/12/2026) : OK.**

### CT-08-005 : descriptions Swagger en français (à jouer à la Task 15)

Prérequis : API Patient démarrée en mode développement (sans variable d'authentification), après la Task 15.

1. Ouvrir `https://localhost:7007/swagger`. **Attendu** : la page Swagger UI du document `v1`.
2. Déplier une action du contrôleur Patients (par exemple `GET /api/v1/Patients`). **Attendu** : le résumé (`summary`) et la description affichés sont **en français**, repris des commentaires XML `///` du contrôleur.
3. Ouvrir `https://localhost:7007/swagger/v1/swagger.json` et rechercher `summary`. **Attendu** : les textes sont ceux des commentaires XML, en français ; aucune action sans résumé pour les contrôleurs documentés.
4. Répéter sur une seconde API (par exemple Staff, `https://localhost:7010/swagger`).

**Résultat (01/12/2026) : OK.**

### CT-08-006 : santé de la plateforme avec une Gateway dégradée

Ajouté le 01/12/2026 pendant la recette (REV-08-011, constat de l'utilisateur). Prérequis : services Patient, Staff et Gateway démarrés comme pour CT-08-001, **les cinq autres services arrêtés** ; Dashboard reconstruit avec le correctif (`npm start` relancé).

1. Ouvrir `http://localhost:4200` et se connecter avec `e2e-admin`. **Attendu** : la page d'accueil, section « Santé de la plateforme et performances », affiche le statut global **Degraded** (pastille orange) et le tableau des services : `patient-api` et `staff-api` en Healthy, `appointment-api`, `billing-api`, `inventory-api`, `medicalrecords-api` et `notification-api` en Degraded. Aucun message `Http failure response…`.
2. Onglet Réseau (F12) : la requête `GET /health` répond **503**. C'est attendu : la Gateway ne répond 200 que si toutes les sondes sont saines.
3. Arrêter la Gateway (`Ctrl+C`), cliquer sur « Rafraîchir l’état ». **Attendu** : message d'erreur réseau **en français**, avec un bouton « Réessayer ». Redémarrer la Gateway, cliquer sur « Réessayer » : le tableau revient.

**Résultat (01/12/2026) : OK.**

### CT-08-007 : longueurs maximales dans les formulaires Patient et Personnel

Ajouté le 01/12/2026 pendant la recette (AN-08-01, constat de l'utilisateur à l'étape 3 de CT-08-003). Prérequis : session `e2e-admin`, langue française, Dashboard relancé avec le correctif (`npm start`).

1. Menu **Patients**, « Nouveau patient ». Saisir un prénom de **101 caractères** (par exemple 101 fois `A`), puis quitter le champ. **Attendu** : bordure rouge et message « 100 caractères maximum » (et non « Obligatoire ») ; bouton « Créer » grisé.
2. Ramener le prénom à **100 caractères**. **Attendu** : plus de message sur le champ ; avec un nom et une date de naissance passée, le bouton « Créer » est actif.
3. Vider le prénom. **Attendu** : message « Obligatoire ».
4. Passer en **English**, saisir de nouveau 101 caractères. **Attendu** : « At most 100 characters ».
5. Revenir en français. Menu **Personnel**, « Nouveau membre du personnel » : saisir 101 caractères dans **Rôle**, puis dans **Service**. **Attendu** : « 100 caractères maximum » sous chaque champ, bouton grisé.
6. Annuler les deux formulaires : aucun enregistrement n'est créé.

Limites appliquées (celles des validateurs de l'API) : prénom, nom, rôle et service 100 ; e-mail 255 ; téléphone 50.

**Résultat (01/12/2026) : OK.**

## Rattrapage : CT-03-006 (itération 03)

Décision de l'utilisateur du 01/12/2026 : CT-03-006, jamais joué, est joué pendant la séance de recette de l'itération 08. Son pas-à-pas fait foi : [recette/iteration-03.md, CT-03-006](iteration-03.md#ct-03-006-manuel--receptionist-via-keycloak). Adaptations dues aux itérations suivantes :

- **Audience** : ne pas définir `Authentication__Audience` ; elle vient de l'`appsettings.json` de chaque API et de la Gateway (AN-07-09, itération 08).
- **Origines web Keycloak** : le realm déclare `http://localhost:4200` (AN-07-08) ; si le Keycloak local a été importé avant le 30/11/2026, recréer son volume ou ajouter l'origine dans la console (client `healthy-api`, « Web origins »).
- **Volume PostgreSQL** : voir le prérequis 0 ci-dessus.

Résultat à reporter dans la colonne **État** de CT-03-006 du cahier de l'itération 03, dans sa note ([iteration-03.md](../implementation-notes/iteration-03.md)) et dans le bilan final de l'itération 08 (D15).

**Résultat (01/12/2026) : OK.** Reporté dans le cahier et la note de l'itération 03, qui est close.
