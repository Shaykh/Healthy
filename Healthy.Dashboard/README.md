# Healthy.Dashboard

Application web (SPA Angular) d'**administration du système** Seneya (nom de code `Healthy`). Elle n'appelle que la **Gateway** (aucune URL de service directe), avec des jetons Keycloak facultatifs dont les droits reprennent le contrôle d'accès par rôles du backend (voir le [README racine](../README.md#autorisation-rbac) et [docs/SECURITE.md](../docs/SECURITE.md)). L'architecture est décrite dans [docs/FRONTEND_ARCHITECTURE.md](../docs/FRONTEND_ARCHITECTURE.md) ; le choix de la bibliothèque de composants est justifié dans l'[ADR 0002](../docs/adr/0002-bibliotheque-composants-dashboard.md).

## Fonctionnalités

### Disponibles aujourd'hui

| Domaine | Contenu |
| --- | --- |
| **Coque** | Mise en page d'administration : menu latéral (entrées filtrées selon la politique de l'utilisateur), barre supérieure avec sélecteur de langue et état de session, contenu (`AdminShellComponent`) |
| **Accueil** | Santé de la plateforme (voir ci-dessous), cartes d'indicateurs métier (espaces réservés, sans donnée) et texte de présentation (`AdminDashboardComponent`) |
| **Accès à l'API** | `HttpClient` avec trois intercepteurs : préfixe de l'URL de la Gateway (`gatewayUrl`), `Authorization: Bearer` quand une session existe, `X-Correlation-ID` fixe pour la durée de l'onglet |
| **Connexion (Keycloak)** | `keycloak-js` : Authorization Code avec PKCE (`S256`), mode `check-sso`, initialisation au démarrage de l'application (`AuthService`) ; la coque affiche Se connecter ou Se déconnecter et le nom d'utilisateur quand `keycloak.enabled` est vrai |
| **Droits dans l'interface** | `authGuard` sur la coque et `policyGuard(Policies.…)` sur chaque route de domaine, avec les mêmes noms de politiques que le backend ; page `AccessDeniedComponent` sur `/access-denied`. Les rôles effectifs réunissent les rôles du realm et ceux du client, comme la Gateway |
| **Navigation** | Fil d'Ariane sous l'en-tête (`AppBreadcrumbComponent`, `BreadcrumbService` pour le libellé du dernier segment) |
| **Internationalisation** | `@jsverse/transloco` : `public/i18n/en.json` et `fr.json` chargés par HTTP, langue choisie dans la coque et conservée dans `localStorage` (clé `healthy.lang`), attribut `lang` du document mis à jour |
| **Messages d'erreur** | Le message principal d'une erreur HTTP est traduit selon le statut (clés `httpError.*` : réseau, validation, 401, 403, 404, 409, 429, serveur…) ; le `detail` et les messages de champ renvoyés par l'API sont affichés à la suite, en anglais |
| **Interface** | Angular Material (`mat-table`, `mat-paginator`, `MatDialog`…), icônes Material Symbols auto-hébergées, notifications par `MatSnackBar` (`NotificationService`), confirmations par boîte de dialogue (`ConfirmService`) |
| **Patients** | Routes `/patients` et `/patients/:id` : liste (recherche, pagination côté serveur), création (boîte de dialogue), détail (consultation, modification, suppression avec confirmation). Appels `/api/v1/Patients` par la Gateway ; politique `RequireReceptionistOrAbove` |
| **Personnel** | Routes `/staff` et `/staff/:id` : liste (recherche, filtres par type et par rôle, pagination), création (boîte de dialogue), détail (consultation, modification, suppression avec confirmation, tableau du planning). Appels `/api/v1/Staff` ; même politique `RequireReceptionistOrAbove` |

### Indicateurs de santé de l'accueil

| Indicateur | Source | Remarque |
| --- | --- | --- |
| **État global** | `/health` de la Gateway | `Healthy`, `Degraded` ou `Unhealthy` (agrégé à partir des backends) |
| **Durée de sonde côté serveur** | `/health` de la Gateway | `totalDuration` : temps passé à sonder les backends, en ms |
| **Sonde par cluster** | `/health` de la Gateway | `entries.<cluster>.duration` : latence du `/health` de chaque API, en ms |
| **Aller-retour de `/health`** | Navigateur | Temps entre l'envoi de `GET /health` et la réponse : réactivité perçue de la Gateway |
| **Indicateurs métier** | Espaces réservés | Cartes Patients, Rendez-vous et Factures sans donnée, en attendant des API de liste ou de reporting adaptées |

### Domaines sans écran

Appointment, MedicalRecords, Billing, Inventory et Notification n'ont pas d'écran. Chaque domaine à venir suit le modèle de `src/app/features/patients/` (voir [Ajouter un écran](../docs/FRONTEND_ARCHITECTURE.md#10-ajouter-un-écran)).

| Domaine | Routes de la Gateway | Politique du backend à reprendre |
| --- | --- | --- |
| Rendez-vous | `/api/v1/appointments` | `RequireReceptionistOrAbove` |
| Dossiers médicaux | `/api/v1/medicalrecords` | `RequireMedicalRecords` |
| Facturation | `/api/v1/invoices` | `RequireBillingStaff` |
| Inventaire | `/api/v1/items` | `RequireReceptionistOrAbove` |
| Notifications | `/api/v1/notifications` | `RequireStaffMember` |

## Pile technique

Versions déclarées dans `package.json` (fourchettes semver).

- **Angular 22** : composants standalone, sans Zone (`provideZonelessChangeDetection`) ;
- **[Angular Material](https://material.angular.dev/) et CDK** : composants et thème Material 3 clair (`src/styles.scss`) ;
- **Material Symbols** : police d'icônes auto-hébergée (`@material-symbols/font-400`, jeu `outlined`), déclarée dans `angular.json` ;
- **[keycloak-js](https://www.keycloak.org/docs/latest/securing_apps/#_javascript_adapter)** : client OIDC du navigateur (PKCE) ;
- **[@jsverse/transloco](https://jsverse.gitbook.io/transloco)** : internationalisation à l'exécution (pipe `transloco`, `TranslocoService.translate()`) ;
- **Vitest** sous jsdom (sans navigateur), lancé par `ng test`, avec `@vitest/coverage-v8` ; **ESLint** avec `angular-eslint` (`ng lint`).

## Prérequis

- [Node.js](https://nodejs.org/) 24 (version utilisée par la CI et par l'image Docker) et npm ;
- Gateway **Healthy.Gateway** et API en marche pour exercer les appels (voir le [README racine](../README.md#démarrage-rapide-avec-la-pile-complète-compose--full-)) ; Keycloak si `keycloak.enabled` est vrai.

## Démarrage rapide

```bash
cd Healthy.Dashboard
npm install
npm start
```

Ouvrir `http://localhost:4200/`. La configuration de développement (`src/environments/environment.development.ts`) vise la Gateway sur `http://localhost:5160` et Keycloak sur `http://localhost:8080` (realm `healthy`, client public `healthy-api`, voir `docker/keycloak/realm-healthy.json`). Mettre `keycloak.enabled` à `false` pour travailler sans fournisseur d'identité (les API doivent alors tourner en mode Development, voir [docs/SECURITE.md](../docs/SECURITE.md), § 5). Langues de l'interface : anglais et français (traductions dans `public/i18n/`).

## Build, tests et analyse

```bash
npm run build                                   # build de production (ng build)
npm test                                        # tests Vitest sous jsdom, sans navigateur (ng test)
npx ng test --watch=false --coverage            # une exécution avec couverture, comme la CI
npm run lint                                    # ESLint (ng lint)
```

- **Build de production** : la configuration utilise `src/environments/environment.ts` : `gatewayUrl` vide (appels vers la même origine) et Keycloak désactivé tant que `env.js` ne fournit pas de valeurs. Budgets du bundle initial : avertissement à 1,1 Mo, erreur à 1,5 Mo (`angular.json`).
- **Configuration d'exécution (image Docker)** : `public/env.js` est vide par défaut ; dans l'image, il est régénéré au démarrage du conteneur depuis les variables `DASHBOARD_GATEWAY_URL`, `DASHBOARD_KEYCLOAK_ENABLED`, `DASHBOARD_KEYCLOAK_URL`, `DASHBOARD_KEYCLOAK_REALM` et `DASHBOARD_KEYCLOAK_CLIENT_ID` (`docker/40-env.sh`). Le fichier `env.example` n'est qu'un aide-mémoire : Angular ne lit pas de fichier `.env`. Détails : [docs/RUNBOOKS.md](../docs/RUNBOOKS.md) et [docs/FRONTEND_ARCHITECTURE.md](../docs/FRONTEND_ARCHITECTURE.md#5-appels-dapi).
- **Couverture** : exclut `src/app/testing/**`, `src/environments/**` et `*.spec.ts`. Les **seuils** (lignes et branches) sont dans `angular.json`, cible `test`, `coverageThresholds` ; ils suivent la règle du cliquet (jamais à la baisse), voir [docs/CHAINE_CI_CD.md](../docs/CHAINE_CI_CD.md).
- **CI** : le job `frontend` exécute `npm ci`, `npx ng build` et `npx ng test --watch=false --coverage` ; le job `quality` exécute `ng lint`.

## Organisation du code

| Chemin | Rôle |
| --- | --- |
| `src/app/core/auth/` | `AuthService` (Keycloak, `effectiveRoles`, `satisfiesPolicy()`), `authGuard`, `policyGuard`, `Policies` et `Roles` (miroirs du backend), `AccessDeniedComponent` |
| `src/app/core/http/` | Intercepteurs, `CorrelationIdService`, `httpErrorDetail` (messages d'erreur traduits) |
| `src/app/core/i18n/` | `provideAppTransloco()`, `TranslocoHttpLoader`, `TRANSLATION_STORAGE_LANG_KEY` |
| `src/app/core/navigation/` | `AppBreadcrumbComponent`, `BreadcrumbService` |
| `src/app/core/platform/` | `GatewayHealthService` (`GET /health` de la Gateway) |
| `src/app/layout/` | Coque d'administration (menu, sélecteur de langue, fil d'Ariane, contenu) |
| `src/app/features/` | Domaines : `admin/` (accueil), `patients/`, `staff/` (composants, modèles, service d'API) ; les autres domaines s'ajoutent à côté |
| `src/app/shared/ui/` | `NotificationService` (`MatSnackBar`), `ConfirmService` (`MatDialog`), `TranslocoPaginatorIntl`, options par défaut des champs |
| `src/app/testing/` | Aides de test (Transloco en mémoire, surcharge de l'environnement) |
| `public/i18n/` | Fichiers de traduction `en.json` et `fr.json` : toute nouvelle chaîne s'ajoute dans les deux |

## Suites possibles

1. Ajouter les écrans des domaines restants, avec `policyGuard(Policies.…)` aligné sur la politique de chaque API (voir le tableau ci-dessus).
2. Aligner `LOCALE_ID` et `DatePipe` sur la langue Transloco active.
3. Raccorder les indicateurs métier à des API de liste ou de reporting.
4. Traduire ou faire correspondre les messages renvoyés par les API (aujourd'hui en anglais, D8 de l'itération 08).
5. Ajouter un test de connexion PKCE en navigateur (inscrit au backlog, 5.C.4 de [docs/PLAN_DE_TRAVAIL.md](../docs/PLAN_DE_TRAVAIL.md)).
