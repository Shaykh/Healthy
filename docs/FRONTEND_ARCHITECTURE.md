# Architecture du back-office (ex-Dashboard)

Ce document décrit l'architecture **réelle** du projet `backoffice` du workspace `Healthy.Web` (ex-Dashboard, déplacé à l'itération 10, D1), l'application web d'administration de Healthy, après l'itération 07 (migration vers Angular 22 et remplacement de PrimeNG). Il remplace la proposition générique d'architecture frontale des itérations précédentes. Pour démarrer l'application et connaître ses écrans, voir le [README de Healthy.Web](../Healthy.Web/README.md). Le choix de la bibliothèque de composants est justifié dans l'[ADR 0002](adr/0002-bibliotheque-composants-dashboard.md).

---

## 1. Principes

- **Une seule application** (SPA) qui n'appelle que la **Gateway** : aucune URL de service n'est connue du navigateur.
- **Mêmes droits que le backend** : les politiques d'autorisation de l'interface reprennent celles de `Healthy.Shared` (voir [docs/SECURITE.md](SECURITE.md)) ; le backend reste l'autorité, l'interface ne fait que masquer ou rediriger.
- **Composants standalone, sans module**, détection de changements **sans Zone** (zoneless) et stratégie `OnPush` (par défaut en Angular 22, aucun composant ne la déclare).
- **Deux langues** (anglais et français) chargées à l'exécution ; les libellés ne sont jamais écrits en dur dans les gabarits.

## 2. Pile technique

Versions déclarées dans `Healthy.Web/package.json` (fourchettes semver) ; Node 24 est utilisé par la CI (`.github/workflows/ci.yml`) et par l'image Docker.

| Domaine | Choix | Où |
| --- | --- | --- |
| Framework | Angular 22 (`@angular/*` 22.3) | `package.json` |
| Composants et thème | Angular Material 22 et CDK, thème Material 3 clair, palette primaire verte | `src/styles.scss` |
| Icônes | Material Symbols, police auto-hébergée (`@material-symbols/font-400`, jeu `rounded`, charte Vitalité), déclarée dans `angular.json` et par `MAT_ICON_DEFAULT_OPTIONS` | `angular.json`, `app.config.ts` |
| Internationalisation | `@jsverse/transloco` 8, fichiers `public/i18n/en.json` et `fr.json` de l'application, fusionnés avec les clés communes de `projects/shared/i18n/assets` (publiées sous `i18n/shared/`) | `projects/shared/i18n/` |
| Authentification | `keycloak-js` 26 (Authorization Code + PKCE), paramétré par le jeton `AUTH_CONFIG` | `projects/shared/auth/` |
| Programmation réactive | RxJS 7.8 et signaux Angular | partout |
| Compilation | `@angular/build` (builder `application`) | `angular.json` |
| Tests | Vitest 5 sous jsdom (sans navigateur), lancé par `ng test` ; couverture v8 | `angular.json`, `package.json` |
| Analyse statique | ESLint 10 avec `angular-eslint` (règles de gabarit et d'accessibilité) ; `ng lint` | `eslint.config.js` |

Le choix d'Angular Material plutôt que PrimeNG (licence commerciale à clé à partir de PrimeNG 22) et les alternatives étudiées sont dans l'[ADR 0002](adr/0002-bibliotheque-composants-dashboard.md) ; ils ne sont pas répétés ici.

## 3. Vue d'ensemble

```text
 Navigateur (SPA Angular)
   ├── @healthy/shared/auth, /http, /i18n, /ui, /establishment : bibliothèques partagées (sources de projects/shared)
   │     session Keycloak (PKCE), intercepteurs (Gateway, jeton, corrélation, établissement), messages d'erreur,
   │     Transloco et chargeur HTTP, composants génériques, établissement actif
   ├── core/auth     : politiques, rôles, gardes de routes du back-office
   ├── layout        : coque d'administration (navigation, langue, session, fil d'Ariane)
   ├── features      : écrans par domaine (admin, patients, staff)
   └── thème         : charte Vitalité (Healthy.DesignSystem), clair ou sombre selon le système
        │                         │
        ▼                         ▼
   Keycloak (OIDC)          Gateway (YARP) ──► API des services
```

Le Dashboard est servi comme un ensemble de fichiers statiques (voir § 9) ; il appelle la Gateway et Keycloak depuis le navigateur de l'utilisateur.

## 4. Structure du code

Les bibliothèques partagées sont dans `Healthy.Web/projects/shared/` (alias `@healthy/shared/http`, `/i18n`, `/auth`, `/ui`, `/establishment`, consommées depuis les sources, sans construction ; une règle ESLint interdit à `shared` d'importer une application et à une application d'en importer une autre) : `http` (intercepteurs, `CorrelationIdService`, `httpErrorDetail`, jeton `GATEWAY_CONFIG`), `i18n` (`provideAppTransloco()`, chargeur qui fusionne `i18n/shared/<langue>.json` et `i18n/<langue>.json`, aides de test), `auth` (`AuthService`, `authGuard`, jetons `AUTH_CONFIG` et `AUTH_POLICY_ROLES`), `ui` (`NotificationService`, `ConfirmService`, `TranslocoPaginatorIntl`, options par défaut des champs de formulaire, fil d'Ariane, composants de présentation des écrans : voir § 8) et `establishment` (`ActiveEstablishmentService`, `establishmentInterceptor`).

Le client d'API est **généré** depuis `docs/api-reference/openapi.yaml` par `ng-openapi-gen` (`npm run generate:api`, configuration `projects/shared/api/ng-openapi-gen.json`) dans `projects/shared/api/src/generated/` (versionné, exclu du lint et de la couverture, en LF) ; l'alias `@healthy/shared/api` expose les fonctions et modèles générés et `provideHealthyApi()` (URL racine = `GATEWAY_CONFIG`). Le job `web` régénère puis échoue sur tout écart. Aucun type d'API n'est écrit à la main.

Deux applications complètent le workspace, **connectées à Keycloak depuis l'itération 11** (`patient-web` : realm `patients`, client `healthy-patient-web`, connexion par numéro de téléphone et code SMS lu par le simulateur en développement ; `pro-portal` : realm `professionals`, client `healthy-pro-web`, avec le **sélecteur d'établissement** dans la coque, alimenté par le claim `establishments`, choix mémorisé par `ActiveEstablishmentService`, choix automatique s'il n'y en a qu'un, aucun s'il n'y en a aucun ; message traduit pour `403 establishment.not_member`). Elles n'appellent encore aucune API métier : `projects/patient-web` (port 4201, densité 0, cibles de 48 px) et `projects/pro-portal` (port 4202, densité compacte, enregistre `establishmentInterceptor`). Même organisation que le back-office : `layout/shell/` (en-tête au logo Seneya, sélecteur de langue, pied de page), `features/home/`, `features/not-found/` (route `**`), `public/env.js` et `public/i18n/{fr,en}.json` (clés propres ; les clés communes viennent de `i18n/shared/`). Préfixe de sélecteur `hy`. Pas d'image Docker (D13).

Sous `Healthy.Web/projects/backoffice/src/app/` :

| Dossier | Rôle |
| --- | --- |
| `app.config.ts`, `app.routes.ts`, `app.component.ts` | Configuration de l'application (fournisseurs), routes, composant racine |
| `core/auth/` | `policyGuard`, `Policies` et `Roles` (miroirs des constantes de `Healthy.Shared`), `provideBackofficeAuth()` (fournit `AUTH_CONFIG` et `AUTH_POLICY_ROLES`), page `AccessDeniedComponent` ; `AuthService` et `authGuard` sont dans `@healthy/shared/auth` |
| `core/navigation/` | `AppBreadcrumbComponent`, `BreadcrumbService` (fil d'Ariane) |
| `core/platform/` | `GatewayHealthService` (appel de `GET /health` de la Gateway) |
| `layout/admin-shell/` | Coque d'administration : menu latéral, sélecteur de langue, session, contenu |
| `features/admin/` | Tableau de bord d'accueil (santé de la Gateway, indicateurs) |
| `features/patients/` | Liste, détail, formulaire, modèles et service d'API des patients |
| `features/staff/` | Liste, détail, formulaire, modèles et service d'API du personnel |
| `testing/` | Surcharge de l'environnement pour les tests, exclue de la couverture |

Un domaine suit le modèle `features/<domaine>/` : composants de liste, de détail et de formulaire, `models/` pour les types des requêtes et réponses, et un service d'API par domaine qui n'utilise que des chemins relatifs (`/api/v1/...`). Les routes de domaine sont chargées à la demande (`loadComponent`).

## 5. Appels d'API

Le client HTTP est `HttpClient` (`provideHttpClient(withXhr(), withInterceptors([...]))`). Trois intercepteurs fonctionnels s'appliquent, dans cet ordre :

1. `gatewayBaseUrlInterceptor` : préfixe par `gatewayUrl` les chemins relatifs ; une URL est considérée comme absolue seulement si elle commence par `http://` ou `https://` (insensible à la casse) ;
2. `authBearerInterceptor` : ajoute `Authorization: Bearer <jeton>` quand une session existe ;
3. `correlationIdInterceptor` : ajoute `X-Correlation-ID`, un identifiant fixe pour la durée de l'onglet, que la Gateway et les API reprennent dans leurs journaux (voir le README racine).

Les fichiers de traduction (`/i18n/<langue>.json`) sont chargés par un `HttpClient` construit sur `HttpBackend` : ils échappent aux intercepteurs (pas de préfixe de Gateway, pas de jeton).

### Configuration d'exécution

Les valeurs sont lues dans `src/environments/` :

- développement (`environment.development.ts`) : Gateway `http://localhost:5160`, Keycloak `http://localhost:8080` (realm `professionals`, client public `healthy-backoffice`, code d'autorisation avec PKCE ; voir `docker/keycloak/realm-professionals.json`) ;
- production (`environment.ts`) : valeurs lues dans `window.__env`, défini par `env.js` (voir `public/env.js`) ; sans valeur, `gatewayUrl` est vide (appels vers la même origine) et Keycloak est désactivé.

Dans l'image Docker, `env.js` est régénéré au démarrage du conteneur depuis les variables `DASHBOARD_GATEWAY_URL`, `DASHBOARD_KEYCLOAK_ENABLED`, `DASHBOARD_KEYCLOAK_URL`, `DASHBOARD_KEYCLOAK_REALM` et `DASHBOARD_KEYCLOAK_CLIENT_ID` (`Healthy.Web/projects/backoffice/docker/40-env.sh`) : une même image sert tous les environnements.

## 6. Authentification et droits

- **Session** : `AuthService.initKeycloak()` est exécuté à l'initialisation de l'application (`provideAppInitializer`). Avec Keycloak activé, `keycloak-js` démarre en mode `check-sso` avec PKCE (`S256`) et sans iframe de contrôle de session ; à l'expiration du jeton, `updateToken(60)` tente de le renouveler. Si Keycloak est désactivé (`enabled: false`), aucun jeton n'est envoyé : ce mode suppose des API en mode Development (voir [docs/SECURITE.md](SECURITE.md), § 5).
- **Deux realms** (itération 11, D1) : l'application choisit son realm et son client par `AUTH_CONFIG` (`environment.keycloak` : URL, realm, client) ; `patient-web` → `patients`, `pro-portal` et back-office → `professionals`. Le realm `healthy` n'existe plus. Le claim `establishments` (`[{"id","roles"}]`) est lu par `AuthService` (signal `establishments`) et alimente le sélecteur ; la Gateway valide l'établissement transmis (`X-Establishment-Id`).
- **Rôles** : les rôles effectifs réunissent les rôles du realm (`realm_access.roles`) et ceux du client (`resource_access.<clientId>.roles`), comme la transformation de claims du backend.
- **Politiques** : `Policies` et `Roles` reproduisent les noms de politiques et de rôles de `Healthy.Shared.Infrastructure.Authorization` ; `AuthService.satisfiesPolicy()` applique la même règle que `RequireRole` (au moins un des rôles listés). La liste des politiques et la matrice des droits sont dans [docs/SECURITE.md](SECURITE.md) et ne sont pas dupliquées ici.
- **Routes** : `authGuard` protège la coque (connexion si aucune session) ; `policyGuard(Policies.…)` protège chaque route de domaine et redirige vers `/access-denied` quand la politique n'est pas satisfaite. Si l'initialisation de Keycloak a échoué, la coque affiche l'erreur et les routes protégées redirigent vers l'accueil.

Les gardes ne remplacent pas le contrôle du backend : un appel direct à la Gateway avec un jeton insuffisant reste refusé par l'API.

## 7. Internationalisation

- Langues `fr` (par défaut et repli, décision du 04/12/2026) et `en` ; les clés sont dans `public/i18n/en.json` et `fr.json`, regroupées par zone (`shell`, `ui`, `httpError`…). Toute nouvelle chaîne s'ajoute dans les deux fichiers.
- La langue choisie est conservée dans `localStorage` (clé `healthy.lang`), prioritaire sur la langue par défaut, et reportée sur l'attribut `lang` du document au démarrage (`index.html` porte `lang="fr"`). Sans langue mémorisée, l'application démarre en français ; la langue du navigateur n'est pas détectée.
- Les libellés du paginateur Material sont traduits par `TranslocoPaginatorIntl`.
- **Échec de chargement** : le chargeur absorbe l'erreur et renvoie une traduction vide ; l'application reste utilisable. Si seule la langue choisie échoue, les libellés de la langue de repli (français) s'affichent ; si toutes les langues échouent, les clés s'affichent à la place des libellés. Comme l'échec est absorbé avant Transloco, ni les nouvelles tentatives de chargement de Transloco ni un rechargement de la langue en échec n'ont lieu avant un rechargement de la page (comportement figé par `transloco-app.config.spec.ts`).
- **Messages d'erreur** (`httpErrorDetail`) : le message principal est traduit (clés `httpError.*`) selon le statut HTTP ; le `detail` et les messages de champ d'un ProblemDetails de validation sont affichés à la suite, dans la langue renvoyée par l'API (qui reste en anglais).

## 8. Interface

- **Coque** : menu latéral (entrées filtrées par politique), barre supérieure avec sélecteur de langue et état de session, fil d'Ariane, zone de contenu.
- **Composants Material** : tables, paginateur, boutons, champs, boîtes de dialogue, indicateurs de progression. Les icônes passent par `mat-icon` et la police Material Symbols.
- **Notifications** : `NotificationService` au-dessus de `MatSnackBar`, qui n'affiche qu'un message à la fois : les messages sont mis en file et affichés l'un après l'autre.
- **Confirmations** : `ConfirmService` ouvre une boîte de dialogue (`MatDialog`) et appelle `accept` ou `reject` ; Échap ou un clic à l'extérieur valent refus.
- **Listes** : pagination côté serveur (`page`, `pageSize`) pour les patients et le personnel.
- **Accessibilité** : les règles `templateAccessibility` d'`angular-eslint` sont actives dans `ng lint`.

### Présentation des écrans

Les écrans du portail professionnel et les écrans du back-office livrés à l'itération 12 présentent leurs informations comme le tableau de bord du back-office (`features/admin/admin-dashboard`). Règles (RCT-12-16) :

1. **Page** : en-tête de page (titre `h1`, introduction courte en `--hy-color-text-secondary`, lien de retour éventuel, actions de page à droite), puis des sections. Dans le back-office, la coque porte déjà le `h1` : le titre de page est un `h2` (`level` = 2) et les cartes de section un `h3`.
2. **Section** : carte Material `appearance="outlined"` avec un titre et, si utile, une action d'en-tête alignée à droite (par exemple « Modifier les informations »).
3. **Informations en lecture** : grille de libellés et valeurs (`dl`, deux colonnes sur grand écran, une sur petit), libellé en petites capitales, valeur en texte principal ; valeur absente : « Non renseigné » en `--hy-color-text-muted`.
4. **Statuts** : badge à sévérité, toujours avec un texte (jamais la couleur seule). Correspondance (`statusSeverity`) : `verified`, `published`, `active` : succès ; `pending_verification`, `pending`, `invited` : information ; `draft`, `revoked`, `expired` : neutre ; `rejected`, `suspended` : danger ; statut inconnu : neutre.
5. **Listes** : données tabulaires (membres, actes, file des vérifications, référentiels, résultats de recherche) en `mat-table` dans une carte ; objets riches (sites, justificatifs) en grille de cartes. État vide : icône, message et, si une action existe, son bouton.
6. **Messages** : erreurs et confirmations dans un encadré coloré (`danger`, `success`, `info`, `warning`), avec `role="alert"` (danger) ou `role="status"` ; chargement comme `hd-loading`.
7. **Charte** : uniquement les rôles `--hy-*` (aucune couleur en dur, contrôlé par `.github/scripts/check-hardcoded-colors.sh`), espacements `--hy-space-*`, contraste conforme, mode sombre par les jetons.
8. **Accessibilité** : hiérarchie de titres, `dl`/`dt`/`dd` pour les informations, tableaux avec `scope="col"`, focus visible, cibles tactiles `--hy-density-touch-target`.

Composants de `@healthy/shared/ui` (standalone, `OnPush`, préfixe `app-ui-`) :

| Composant | Rôle |
| --- | --- |
| `PageHeaderComponent` (`app-ui-page-header`) | Titre (`title`, `level` 1 ou 2), `intro`, `backLink` et `backLabel`, contenu projeté `[actions]` |
| `SectionCardComponent` (`app-ui-section-card`) | Carte de section : `title`, `level` (2 ou 3), `intro`, `required` (marqueur « * »), contenu projeté `[actions]` (en-tête) et contenu principal |
| `InfoListComponent` (`app-ui-info-list`) | `items` (`{ label, value }`) et `emptyLabel` ; rend un `dl` en grille |
| `StatusBadgeComponent` (`app-ui-status-badge`) | `label` et `severity` (`success`, `info`, `warning`, `danger`, `neutral`) |
| `EmptyStateComponent` (`app-ui-empty-state`) | `icon`, `message`, action en contenu projeté |
| `NoticeComponent` (`app-ui-notice`) | Encadré de message : `severity`, `role` (par défaut `alert` pour `danger`, `status` sinon), contenu projeté |
| `statusSeverity(status)` | Sévérité d'un statut métier (règle 4) |

Une action projetée dans `[actions]` doit être le seul nœud racine de son `@if` (sinon Angular signale NG8011 et ne la place pas dans l'en-tête). **Tout nouvel écran utilise ces composants et ces règles** ; les libellés nouveaux sont ajoutés en français et en anglais.

## 9. Build, tests et déploiement

| Sujet | Détail |
| --- | --- |
| Développement | `npm start` (`ng serve`) : `http://localhost:4200`, configuration `development` |
| Build | `npm run build` (`ng build`, configuration `production` par défaut) ; budgets du bundle initial : avertissement à 1,1 Mo, erreur à 1,5 Mo (`angular.json`) |
| Tests | `npm test` (`ng test`) : Vitest sous jsdom, sans navigateur. La couverture (`--coverage`) exclut `src/app/testing/**`, `src/environments/**` et `*.spec.ts` ; les **seuils** (lignes et branches) sont dans `angular.json`, cible `test`, `coverageThresholds` : ils suivent la règle du cliquet décrite dans [docs/CHAINE_CI_CD.md](CHAINE_CI_CD.md) |
| Analyse statique | `npm run lint` (`ng lint`) |
| CI | Le job `web` exécute `npm ci`, le contrôle du client généré, `npx ng build` et `npx ng test --watch=false --coverage` des quatre projets (`shared`, `backoffice`, `patient-web`, `pro-portal`), `ng lint` et le script des couleurs en dur ; le job `quality` exécute aussi `ng lint` (voir [docs/CHAINE_CI_CD.md](CHAINE_CI_CD.md)) |
| Image Docker | `Healthy.Web/projects/backoffice/Dockerfile` (contexte : racine du dépôt) : build Node 24 (`ng build backoffice`), puis `nginx-unprivileged` (port 8080, utilisateur non root) qui sert les fichiers, replie les routes inconnues sur `index.html` et répond à `/health/live`. Dans la pile « full », le Dashboard est publié sur `http://localhost:4300` |

## 10. Ajouter un écran

1. Créer `features/<domaine>/` avec ses modèles, son service d'API (chemins relatifs `/api/v1/...`) et ses composants standalone.
2. Déclarer la route dans `app.routes.ts` avec `loadComponent` et `policyGuard(Policies.…)` correspondant à la politique de l'API (voir [docs/SECURITE.md](SECURITE.md)).
3. Ajouter l'entrée de menu dans la coque et les libellés dans `en.json` et `fr.json`.
4. Afficher les erreurs avec `httpErrorDetail(err, this.transloco)` et `NotificationService`.
5. Écrire les tests Vitest du composant et du service ; la couverture ne doit pas passer sous les seuils.

## 11. Limites connues

- Seuls les domaines Patients et Personnel (et le tableau de bord d'accueil) sont implémentés ; Appointment, MedicalRecords, Billing, Inventory et Notification n'ont pas d'écran (liste détaillée dans le [README de Healthy.Web](../Healthy.Web/README.md)).
- Pas de test de connexion PKCE en navigateur : inscrit au backlog (5.C.4 de [docs/PLAN_DE_TRAVAIL.md](PLAN_DE_TRAVAIL.md)).
- Les messages renvoyés par les API (`detail`, messages de champ) ne sont pas traduits.
- Un seul thème (clair).
