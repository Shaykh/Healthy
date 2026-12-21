# Iteration 14 - Notes de realisation

Annuaire : recherche et fiches publiques (praticiens, établissements), favoris, catalogue de couverture CMU, cartes ; puis migration vers Keycloak 26.8.3 et clôture de l'itération 13 (CT-13-026 partie 1). Services Directory, Patient et Compliance (un événement de Staff) ; web patient, back-office, portail pro, application Patient. Plan : [planning/iteration-14-annuaire.md](../../../planning/iteration-14-annuaire.md) ; cahier de recette : [recette/iteration-14.md](../recette/iteration-14.md) ; matrice : [recette/matrice-tracabilite.md](../recette/matrice-tracabilite.md).

## Portée

Livrer l'annuaire du MVP (US-020 à US-028) sur le web patient et l'application Patient, avec Directory, Patient et Compliance, l'import du catalogue CMU dans le back-office et la position des sites dans le portail pro ; migrer vers Keycloak 26.8.3, publier toutes les images et clore l'itération 13 par la preuve du déploiement continu. Exclus : créneaux et `listAvailableSlots` (itération 15), avis et sponsorisation (H4), rendu côté serveur des fiches partagées, cache Redis de l'annuaire (itération 19), laboratoires, imagerie, pharmacies, vérification de l'affiliation CMU.

## Decisions initiales

**Référence de base** : branche `iteration/14_annuaire`, **déjà créée** avant l'implémentation à partir de `develop` (fusion de l'itération 13 et des correctifs du scan des images) ; le plan de l'itération y est commité en `65457a019c98fb5de04a710b8bd57b54e85fe0c8` (`docs(planning): plan iteration 14 directory and Keycloak 26 migration`, `git rev-parse HEAD` au démarrage de la Task 1). **La référence de base du diff à relire est `65457a0`** (`git diff 65457a0`).

Décisions du plan (voir « Choix de cadrage » du plan, reprises telles quelles ; points ouverts tranchés par l'utilisateur le 17/12/2026) :

| ID | Décision (résumé) | Statut |
| --- | --- | --- |
| D1 | Prochaine disponibilité sans agenda : projection et consommateur de `appointment.slots-changed` livrés ici, tri replié sur la distance ; critères US-020 c2, US-022 c2, US-023 c1 (créneaux) vérifiés à l'itération 15 | Plan ; renvois **portés par la matrice (Task 1)** |
| D2 | Contrat d'abord : `searchDirectory` (`radiusKm`, `sort`, listes fermées, `directory.invalid_search`), fiches enrichies, favoris, `adminImportCoverageCatalog`, `getCoverageCatalog` | Plan ; **posé (Task 3)** |
| D3 | Projection `search_entries` (une ligne par praticien et site, par établissement et site), hors RLS (exception figée par un test d'architecture), recalcul par clé, `rebuild-search` | Plan ; contrat de données **posé (Task 3, DAT § 7)**, code Task 4 |
| D4 | Alimentation : `staff.professional-profile-changed` (nouveau), `staff.act-changed`, `appointment.slots-changed`, `compliance.coverage-catalog-imported` ; **écart sur `staff.professional-registered`, voir « Points à valider »** | Plan ; événements **posés (Task 3)**, code Tasks 4 et 8 |
| D5 | Recherche : filtres, géographie, tri, regroupement par praticien, pagination par 20, `fields` | Plan ; contrat **posé (Task 3)**, code Task 5 |
| D6 | Fiches publiques praticien et établissement, `404` `directory.not_found` | Plan ; contrat **posé (Task 3)**, code Task 5 |
| D7 | Quartiers des 13 communes d'Abidjan amorcés par migration | Plan ; **liste proposée ci-dessous, à valider (point d'arrêt 1)**, code Task 4 |
| D8 | Favoris dans Patient (`favorites`, RLS par `app.patient_id`), projection `directory_listings`, `directory.listing-changed` | Plan ; contrat et événement **posés (Task 3)**, code Task 7 |
| D9 | Catalogue CMU : versions, import atomique, `compliance.coverage-catalog-imported`, écran du back-office | Plan ; contrat et événement **posés (Task 3)**, code Task 8 |
| D10 | Écrans patients (web et mobile), routes publiques, mode « données réduites », cache hors connexion | Plan ; Tasks 9 et 10 |
| D11 | Itinéraire et partage (rendu côté client, sans aperçu de lien) | Plan ; Tasks 9 et 10 |
| D12 | Cartes : Leaflet (web), Mapsui (mobile), carte désactivée en « données réduites », position du site dans le portail pro | Plan ; Tasks 9 et 10 |
| D13 | Jeu de données de recette créé par l'API (catégorie `Seed`) | Plan ; Task 11 |
| D14 | Migration vers Keycloak 26.8.3 (trois causes à corriger) | Plan ; Task 12 |
| D15 | Clôture de l'itération 13 : Flux amorcé par l'utilisateur, CT-13-026 partie 1 | Plan ; Task 13, après la fusion |
| D16 | Pile, CI (job `integration`), cliquets de couverture, documentation | Plan ; Tasks 4 à 13 |
| D17 | Matrice de traçabilité complétée | Plan ; **livré (Task 1)** |

### Réponses aux points ouverts (utilisateur, 17/12/2026)

| N° | Question | Réponse |
| --- | --- | --- |
| 1 | Prochaine disponibilité sans agenda (D1) | Projection prête, tri replié sur la distance, critères vérifiés à l'itération 15 |
| 2 | Partage d'une fiche (D11) | Rendu côté client, sans aperçu de lien |
| 3 | Carte (D12) | Carte aussi côté patient (Leaflet, Mapsui), désactivée en données réduites |
| 4 | Catalogue CMU (D9) | Import JSON versionné par `platform_admin` depuis le back-office, jeu de recette fictif |

## Prérequis du poste

| Prérequis | Pour | Constat au 17/12/2026 |
| --- | --- | --- |
| Docker sous WSL, copie du dépôt hors de `/mnt/c` (par exemple `~/hs-it14`), projet compose distinct (`hy-it14`) | Tests d'intégration (Testcontainers, PostGIS), Keycloak 26, pile complète, `Healthy.E2E` | Présent (constat des itérations 12 et 13) ; à utiliser à partir de la Task 4 |
| Cluster k3s de recette (un nœud), accès de l'utilisateur au cluster | Campagne manuelle (Task 13), amorçage de Flux (D15) | Fourni par l'utilisateur ; Flux **non amorcé** à ce jour |
| JDK 21 et wrapper Maven versionné, copie sans `target/` sous WSL | `./mvnw -B clean verify` (Task 12) | Présent (itération 11) |
| Navigateur, émulateur Android ou appareil réel | Recette manuelle (web patient, back-office, portail pro, application Patient, cartes) | À fournir (utilisateur) à la recette |
| Accès aux tuiles OpenStreetMap | Cartes en développement et en recette (D12) | Réseau sortant requis ; fournisseur de production à choisir avant l'itération 20 |

## Validations attendues

| Quand | Validation |
| --- | --- |
| Task 1 | Note, matrice et section du `docs/realisation/README.md` ; référence de base consignée |
| Task 2 | Cahier de recette CT-14-001 à 025 rédigé |
| Task 3 | Clients Angular et Kiota régénérés et compilés ; `ContractCoverageTests` de Directory, Patient, Compliance, Staff et de la Gateway verts ; lecture stricte du YAML (sans clé en double) ; **liste des quartiers validée par l'utilisateur** |
| Tasks 4 à 6 | Point d'arrêt 2 (projection, recherche et fiches, Gateway, E2E anonymes ; intégration en une passe sous WSL : Directory, Staff) |
| Tasks 7 et 8 | Point d'arrêt 3 (favoris, catalogue CMU ; intégration : Patient, Compliance) |
| Tasks 9 à 11 | Point d'arrêt 4 (web patient, portail pro, application Patient, jeu de recette) |
| Tasks 12 et 13 | Point d'arrêt 5 (Keycloak 26.8.3, documentation, campagne, Flux et clôture de l'itération 13) |

## Avancement des taches

| Tâche | Statut |
| --- | --- |
| Task 1 : trace de réalisation | Steps 1 à 3 faits (voir « Avancement Task 1 ») |
| Task 2 : cahier de recette | Step 1 fait (voir « Avancement Task 2 ») |
| Task 3 : contrat | Steps 1 à 4 faits ; Step 5 (point d'arrêt 1) en attente de validation de l'utilisateur (voir « Avancement Task 3 ») |
| Task 4 : Directory, projection et Staff | Steps 1 à 6 faits (voir « Avancement Task 4 » et « Avancement Tasks 4 et 5 ») |
| Task 5 : recherche et fiches | Steps 1 à 4 faits ; CT-14-021 mesuré |
| Task 6 : Gateway et E2E anonymes | Steps 1 et 2 faits ; E2E écrits, exécution sous WSL : voir « Validations des Tasks 4 à 6 » ; Step 3 (point d'arrêt 2) en attente de validation |

## Avancement Task 9 : web patient et portail pro

Steps 1 à 3 faits (`Healthy.Web` seul ; client d'API généré non modifié ; aucun commit).

**Livré**
- **Routes publiques (step 1)** : dans `patient-web`, la coque n'a plus de garde ; `''`, `search`, `professionals/:id`, `establishments/:id` et `coverage` sont publiques ; `favorites`, `onboarding`, `profile`, `dependents`, `consents` et `account-deletion` restent derrière `authGuard`.
- **Écrans (step 2)** : recherche (filtres dans l'URL, « autour de moi », rayon 1 à 50, pagination, aperçu), fiches praticien et établissement, favoris (proposés après connexion : `?favorite=add` rejoué au retour), couverture CMU ; navigation de la coque et accès depuis l'accueil ; libellés et erreurs problem+json `fr` et `en` (clés `errors.directory.*`, `errors.patient.favorite_*`, `errors.compliance.coverage_catalog_*`). Itinéraire et partage (D11) : `geo:` sur mobile, lien de cartes en ligne sinon ; partage = lien de la fiche publique (`HEALTHY_PATIENT_WEB_BASE_URL`) avec bouton « copier le lien ». Géolocalisation demandée à l'usage seulement ; un refus renvoie au choix d'une commune.
- **Carte (step 3)** : composant partagé `app-ui-map` (`shared/map`, Leaflet chargé à la demande). URL des tuiles et attribution en configuration d'exécution (`PATIENT_WEB_MAP_TILE_URL`, `PATIENT_WEB_MAP_ATTRIBUTION`, `PATIENT_WEB_DIRECTIONS_URL`, `HEALTHY_PATIENT_WEB_BASE_URL`, `PRO_PORTAL_MAP_TILE_URL`, `PRO_PORTAL_MAP_ATTRIBUTION`). Mode « données réduites » (`hy.patient.reducedData`, défaut `navigator.connection.saveData`) : aucune carte, Leaflet non chargé, aucune tuile, champs réduits demandés à la recherche. `pro-portal` : choix du quartier (filtré par commune, remis à zéro au changement de commune), carte cliquable qui renseigne latitude et longitude (6 décimales), la position saisie ou géolocalisée marque la carte ; quartier affiché dans la liste des sites.
- **Leaflet 1.9.4** (version exacte, D12), licence **BSD-2-Clause**. Pas de `@types/leaflet` (aucune dépendance supplémentaire) : déclaration ambiante minimale `shared/map/leaflet.d.ts`. `leaflet.css` du paquet ajouté aux `styles` de `patient-web` et `pro-portal` ; `allowedCommonJsDependencies: ["leaflet"]` (le module n'est pas ESM). Marqueurs : `divIcon` stylés par les rôles `--hy-color-*` ; `check-hardcoded-colors.sh` : aucune couleur en dur.

**Écarts et décisions**
- **Position des résultats (écart levé)** : `DirectoryEntry` ne portait pas de position ; le contrat est étendu (`DirectoryEntry.location`, position du site retenu, client régénéré par l'implémenteur). Les marqueurs de la carte des résultats lisent désormais `entry.location` ; le service de repli `ResultPositions` (lecture des fiches publiques, cache, état « localisation en cours ») est supprimé. Test rouge constaté d'abord (2 échecs d'assertion : marqueurs et note « sans position »). Les résultats sans `location` restent signalés par la note « sans position connue ».
- L'accueil `/` devient public : le test de routes « racine + garde → login » a été déplacé sur `/profile`, et la liste des clés de fil d'Ariane attendues du test de `route-breadcrumb` étendue (changements justifiés, aucun test supprimé ni affaibli).
- `pro-portal` : un test existant n'attendait qu'une commune, la commune ajoutée au jeu de test a été retirée. Un test a été ajouté à `profile.component.spec.ts` (genre `male` envoyé) : la branche correspondante (ligne 241) n'était pas couverte et empêchait le seuil de branches à 100 %.
- **Chemins publics alignés avec le mobile** : les fiches du web patient sont servies sous `/directory/professionals/:id` et `/directory/establishments/:id` (routes, liens des cartes de résultat, favoris, couverture, fiche établissement et lien de partage `shareUrl`). `search` et `coverage` restent à la racine. Rouge constaté d'abord (10 échecs d'assertion sur les URL), puis vert. Les anciens chemins `/professionals/:id` et `/establishments/:id` ne sont plus servis (rien n'était encore publié).
- `HEALTHY_PATIENT_WEB_BASE_URL` n'est pas ajoutée à `docker-compose.full.yml` (hors périmètre confié).
- Le canal de compte rendu vers l'implémenteur (`SendMessage`) était injoignable : aucun point d'avancement intermédiaire n'a pu être envoyé.

**Tests rouges constatés (exécution, échec d'assertion)**, contre un squelette ou une fonction vide :
| Sous-ensemble | Rouges | Cause |
| --- | --- | --- |
| `shared/map` (composant) | 8 sur 10 | assertions (aucune carte créée, aucune tuile, aucun marqueur) |
| `directory-query`, `directory-links` | 22 | assertions sur les paramètres et liens (fonctions vides) |
| `reduced-data`, `favorites.service` | 6 sur 8 | assertions ; un `TypeError` |
| `app.routes` (routes publiques) | 5 | `login` appelé sur une route devenue publique |
| `directory-referentials` | 3 | assertions (`result-positions` supprimé avec le repli) |
| `search` | 23 sur 26 | assertions contre le composant vide |
| `record-actions` | 9 sur 10 | assertions et `TypeError` (clic sur un bouton absent) ; le premier rouge venait en partie d'une erreur d'installation du test (NG04002), corrigée puis reconfirmée contre un squelette |
| `site-card` | 9 sur 10 | assertions |
| fiches praticien, établissement, favoris, couverture | 28 sur 30 | assertions (`expected '' to contain …`, longueur 0) |
| coque et accueil | 3 | navigation et CTA absents |
| `pro-portal` (quartiers et carte) | 12 sur 15 | pas de `app-ui-map` ni de liste de quartiers (assertions) |

Les tests ajoutés ensuite pour atteindre 100 % de branches (réponses périmées, états de chargement, refus, fiches minimales, code de quartier inconnu, genre `male`) ont été écrits après l'implémentation, sans rouge préalable.

**Validations**
| Commande | Résultat |
| --- | --- |
| `ng test patient-web --coverage` | 340 verts ; branches 100 % |
| `ng test pro-portal --coverage` | 312 verts ; seuils atteints |
| `ng test shared --coverage` | 292 verts ; seuils atteints |
| `ng lint` | OK (réf. triple barre de `leaflet-loader.ts` justifiée par un commentaire `eslint-disable`) |
| `ng build patient-web`, `ng build pro-portal` | OK, sans avertissement |
| `npm audit --omit=dev` | 0 vulnérabilité (la CI lance `npm audit --json`, analysé par `check-audit.sh`, `jq` absent du poste) |
| `check-hardcoded-colors.sh Healthy.Web/projects` | aucune couleur en dur |

`.github/coverage-thresholds.json` ne porte aucune clé web (seuils dans `angular.json`) : rien à relever.

## Avancement Task 1 : trace de réalisation de l'itération 14

- **Step 1 : branche.** Branche `iteration/14_annuaire` créée avant l'implémentation depuis `develop` ; référence de base `65457a019c98fb5de04a710b8bd57b54e85fe0c8` (voir « Decisions initiales »).
- **Step 2 : note et README.** Cette note ; section « Iteration 14 - Annuaire » de [docs/realisation/README.md](../README.md) (contrats, décisions D1 à D17, ligne de statut « En cours »).
- **Step 3 : matrice.** Section « Iteration 14 » de [recette/matrice-tracabilite.md](../recette/matrice-tracabilite.md) (D17) : une ligne par critère d'US-020 à US-028, les politiques, les événements, les écrans, la performance, Keycloak 26 et CT-13-026 partie 1. Critères reportés à l'itération 15 avec leur renvoi (D1) : US-020 c2 (tri par disponibilité), US-022 c2 (« disponible avant ») et US-023 c1 (créneaux).

## Avancement Task 2 : cahier de recette

[recette/iteration-14.md](../recette/iteration-14.md) : CT-14-001 à CT-14-025, prérequis (jeu de données D13, comptes de recette), pas-à-pas des cas manuels. Les tests automatisés pas encore écrits sont décrits par leur objet ; leurs noms exacts sont à reporter à la réalisation des Tasks 4 à 12. Libellés d'écrans déduits des spécifications § 4 (à confirmer aux Tasks 9 et 10). Le cahier renvoie à `docs/realisation/recette/donnees/catalogue-cmu-recette.json` (Task 8) et à la section « Jeu de données de recette » de `docs/RUNBOOKS.md` (Task 11), qui n'existent pas encore.

## Avancement Task 3 : contrat

### Step 1 : `openapi.yaml`

Fichier : [docs/api-reference/openapi.yaml](../../api-reference/openapi.yaml). 99 opérations avant, **100 après** (1 ajoutée, aucune retirée).

Opération **ajoutée** :

| operationId | Méthode et chemin | Service | Politique | ABAC |
| --- | --- | --- | --- | --- |
| `adminImportCoverageCatalog` | `PUT /api/v1/admin/coverage/catalog` (`Idempotency-Key`, `200`, corps `CoverageCatalogImport`) | Compliance | POL-192 | none |

Opérations **modifiées** :

- `searchDirectory` : `radiusKm` (défaut 5, de 1 à 50, appliqué avec `lat` et `lon`), `sort` (`availability` par défaut, `distance`, `fee`), `mode` (`in_person`, `teleconsultation`, `home_visit`) et `gender` (`female`, `male`) en listes fermées, bornes de `lat`, `lon`, `maxFeeXof`, réponse `400` `directory.invalid_search` (`radiusKm` hors bornes, `lat` sans `lon` ou l'inverse, coordonnées hors bornes, `sort=distance` sans position, `maxFeeXof` négatif), description du regroupement par praticien et du repli du tri (D1, D5).
- `getProfessionalPublicProfile` et `getEstablishmentPublicProfile` : descriptions, `404` `directory.not_found` pour une fiche non publiée.
- `addFavorite` : `Idempotency-Key`, `409` `patient.favorite_limit_reached` (51e favori) et `patient.favorite_already_exists`, `404` `directory.not_found`, `400` `common.validation` ; `listMyFavorites` : description (`available`, RG-028). `x-abac: self` était déjà celui du contrat ; la POL-120 de la sécurité est corrigée en conséquence.
- `getCoverageCatalog` : `404` `compliance.coverage_catalog_missing` tant que rien n'est importé.

Schémas **ajoutés** : `PublicSite` (site publié : position, point de repère, horaires, établissement), `PublicAct` (durée, tarif, acompte, `cmuCovered`), `PublicPractitionerSummary`, `CoveredService`, `CoverageCatalogImport`. Schémas **modifiés** : `DirectoryEntry` (+ `siteId`, `landmark`, descriptions de `distanceMeters`, `feeMinXof`, `acceptsCmu`, `nextAvailableAt`), `ProfessionalPublicProfile` (`practiceSites` en `PublicSite`, `acts` en `PublicAct`, + `feeMinXof`), `EstablishmentPublicProfile` (`sites` en `PublicSite`, + `acceptedPaymentMeans`, `practitioners`), `CoverageCatalog` (`coveredServices` en `CoveredService`, + `referenceDate`).

Codes d'erreur documentés : `directory.invalid_search` (`400`), `directory.not_found` (`404`), `patient.favorite_limit_reached` (`409`), `patient.favorite_already_exists` (`409`), `compliance.invalid_coverage_catalog` (`400`), `compliance.coverage_catalog_missing` (`404`). Lecture du YAML sans clé en double et références `$ref` toutes résolues (vérifiées par un script d'analyse ponctuel, 100 `operationId` uniques).

### Step 2 : catalogue

[docs/events/catalogue-evenements.md](../../events/catalogue-evenements.md) :

- § 6.2 : lignes **ajoutées** `staff.professional-profile-changed`, `directory.listing-changed`, `compliance.coverage-catalog-imported` (statut « Spécifié (itération 14) », « Réalisé » posé à la clôture) ; lignes **modifiées** `staff.act-changed` (Directory : `public_acts`), `staff.professional-verified`, `staff.professional-suspended`, `staff.membership-changed` (Directory : recalcul de `search_entries`), `appointment.slots-changed` (consommateur de Directory spécifié ici, producteur à l'itération 15 ; `NextAvailableAt` nul sans disponibilité).
- § 4 : nouvelle section « Plateforme (itération 14) » : fiche de chaque événement (champs, types, classes), tous classés `public` ; le journal d'audit reçoit l'action `import-coverage-catalog` (`SubjectKind` `coverage-catalog`, écrite directement par Compliance).
- § 6.3 inchangée (voir le point à valider sur `staff.professional-registered`).

### Step 3 : sécurité, DAT, spécifications

- [HEALTHY-Securite.md](../../cadrage/HEALTHY-Securite.md) § 4 : POL-120 (ABAC `self` pour les favoris, `Idempotency-Key` d'`addFavorite`) ; POL-192 (`adminImportCoverageCatalog`).
- [HEALTHY-Architecture-Technique.md](../../cadrage/HEALTHY-Architecture-Technique.md) § 7 : `search_entries` (colonnes de D3, **écart** : `specialty_codes text[]` au lieu de `specialty_ids uuid[]`, comme `commune_code` à l'itération 13 ; table hors RLS), `public_acts`, `coverage_catalog` versionné (`coverage_catalog_versions`), `favorites` (RLS par `app.patient_id`), `directory_listings`.
- [HEALTHY-Specifications-Fonctionnelles-Annuaire.md](../../cadrage/HEALTHY-Specifications-Fonctionnelles-Annuaire.md) : US-028, contrat `adminImportCoverageCatalog` ajouté (un seul changement hors liste du plan).

### Step 4 : clients régénérés

- Angular : `npm run generate:api` (99 modèles, 13 services) ; changements sous `Healthy.Web/projects/shared/api/src/generated/` seulement (5 modèles et 1 fonction créés, `models.ts`, `functions.ts`, `search-directory.ts`, `add-favorite.ts` et les modèles modifiés mis à jour).
- Kiota : `pwsh Healthy.Mobile/scripts/generate-api.ps1` ; Kiota écrit en CRLF sous Windows : les fichiers générés ont été **ramenés en LF** (fins de ligne forcées par `.gitattributes`, aucune modification de contenu) ; 12 fichiers modifiés, `CoverageCatalog_coveredServices.cs` supprimé (remplacé par `CoveredService`), 6 modèles et 4 builders créés (`PublicSite`, `PublicAct`, `PublicPractitionerSummary`, `CoveredService`, `CoverageCatalogImport`, `PublicSite_openingHours`, requête `Admin/Coverage`, trois types de paramètres de `search`), `kiota-lock.json` mis à jour. Sur ce poste, `git status` continue de lister environ 190 autres fichiers générés comme modifiés alors que leur empreinte est identique à celle de l'index (`git diff` ne montre que les 12 fichiers réellement changés) : état de cache de l'index lié aux fins de ligne, sans effet sur la CI Linux ; à constater au `git add`.

### Step 5 : point d'arrêt 1

Validation de l'utilisateur le 17/12/2026 (décisions ci-dessous) ; contrat et liste des quartiers acceptés.

### Décisions de l'utilisateur (17/12/2026)

| Point | Décision |
| --- | --- |
| 1. `staff.professional-registered` | **Profil seul** : Directory ne consomme pas l'événement d'inscription ; Staff publie `staff.professional-profile-changed` aussi à l'inscription (Task 4). Règle 6.3 inchangée. |
| 2. Classification de `staff.professional-profile-changed` | **`public`** (attributs destinés à la fiche ; Directory décide seul de la publication selon la vérification). |
| 3. `gender` | **Contraindre Staff** : liste fermée (`female`, `male`, non renseigné) à la Task 4, migration ramenant les valeurs existantes ; Directory reprend la valeur telle quelle. Contrat de Staff (`openapi.yaml`) à aligner au début de la Task 4, avant le code, avec régénération des clients. |
| 4. Schémas `PublicSite`, `PublicAct`, `PublicPractitionerSummary` | Validé. |
| 5. `Idempotency-Key` sur `adminImportCoverageCatalog` | Validé. |
| 6. `specialty_codes text[]` (DAT § 7) | Validé. |
| 7. Quartiers (D7) | **Validés tels quels**, amorcés par la migration de la Task 4 ; à vérifier auprès d'un référent local pendant la recette, corrections par migration ultérieure (désactivation, jamais suppression). |

## Points à valider au point d'arrêt 1

1. **`staff.professional-registered` (classé `personal`, porte l'e-mail) et Directory.** Le plan (D4, Task 3 Step 2) prévoit que Directory le consomme pour le nom affiché, mais la règle 6.3 réserve l'e-mail d'un professionnel à Notification seule. **Recommandation retenue dans le contrat** : Directory **ne consomme pas** cet événement ; `staff.professional-profile-changed` (classé `public`, sans e-mail) est publié **aussi à l'inscription** et porte l'état complet des attributs publics (nom affiché, genre, profession, spécialités, bio). Aucun changement de la règle 6.3 ni de la liste des consommateurs de `staff.professional-registered`. Alternative : Directory devient consommateur autorisé (modifier 6.3, ne lire que `FirstName` et `LastName`, ne jamais stocker l'e-mail) ; plus simple côté Staff, mais élargit l'exception sur l'e-mail. **Écart au plan** : la Task 3 Step 2 listait ce consommateur ; la Task 4 Step 4 (Staff) devra publier l'événement à l'inscription.
2. **Classification `public` de `staff.professional-profile-changed`.** Il circule aussi pour un professionnel non encore vérifié (donc non publié) ; le nom y est « public » au sens de la fiche future. Si l'utilisateur préfère `internal`, seul le catalogue change.
3. **`gender`.** Le profil Staff est un texte libre (30 caractères au plus) ; le contrat de recherche impose `female` ou `male`. La projection (Task 4) devra normaliser ou ignorer les autres valeurs, ou le profil Staff devra être contraint. À trancher.
4. **Contrats de fiche** : `PublicSite`, `PublicAct` et `PublicPractitionerSummary` remplacent `Site` et `Act` dans les fiches publiques (`Site` porte `complete`, indicateur interne de RG-012 ; `Act` porte `professionalId`). Aucune donnée non publique n'est exposée.
5. **Import du catalogue** : idempotence par `Idempotency-Key` (le plan ne la mentionnait pas, mais la convention de la plateforme l'impose aux écritures) ; réponse `200` avec le catalogue importé.
6. `appointment.slots-changed` : `NextAvailableAt` devient nullable (plus aucune disponibilité), précision nécessaire au consommateur.

## Liste des quartiers proposée (D7) : à valider par l'utilisateur

**Source : connaissance générale, sans référentiel officiel consulté ; la liste est à vérifier par l'utilisateur** (orthographe, découpage, présence des quartiers utiles à la recette, rattachement à la bonne commune). Principes : quartiers principaux seulement, `kind = neighbourhoods`, `parentCode` = code de la commune déjà amorcée dans Directory (`abobo`, `adjame`, `anyama`, `attecoube`, `bingerville`, `cocody`, `koumassi`, `marcory`, `plateau`, `port-bouet`, `songon`, `treichville`, `yopougon` : 13 communes vérifiées dans `Healthy.Directory/src/Healthy.Directory.Infrastructure/Seed/referentials.json`), code stable = `<commune>-<quartier>` en minuscules sans accent (plusieurs noms existent dans deux communes), aucune suppression ultérieure (désactivation seulement).

| Commune (`parentCode`) | Quartiers (code : libellé) |
| --- | --- |
| Abobo (`abobo`) | `abobo-abobo-baoule` : Abobo-Baoulé ; `abobo-abobo-te` : Abobo-Té ; `abobo-anonkoua-koute` : Anonkoua-Kouté ; `abobo-avocatier` : Avocatier ; `abobo-belleville` : Belleville ; `abobo-clouetcha` : Clouetcha ; `abobo-ndotre` : N'Dotré ; `abobo-pk-18` : PK 18 ; `abobo-sagbe` : Sagbé ; `abobo-samake` : Samaké |
| Adjamé (`adjame`) | `adjame-220-logements` : 220 Logements ; `adjame-bracodi` : Bracodi ; `adjame-liberte` : Liberté ; `adjame-paillet` : Paillet ; `adjame-village` : Adjamé Village ; `adjame-williamsville` : Williamsville |
| Anyama (`anyama`) | `anyama-centre` : Anyama Centre ; `anyama-ebimpe` : Ébimpé ; `anyama-agnissankoi` : Agnissankoi |
| Attécoubé (`attecoube`) | `attecoube-abobodoume` : Abobodoumé ; `attecoube-agban` : Agban ; `attecoube-boribana` : Boribana ; `attecoube-locodjro` : Locodjro ; `attecoube-sante` : Santé |
| Bingerville (`bingerville`) | `bingerville-centre` : Bingerville Centre ; `bingerville-akandje` : Akandjé ; `bingerville-feh-kesse` : Féh Kessé ; `bingerville-santai` : Santaï |
| Cocody (`cocody`) | `cocody-ambassades` : Ambassades ; `cocody-angre` : Angré ; `cocody-blockhauss` : Blockhauss ; `cocody-danga` : Danga ; `cocody-deux-plateaux` : Deux Plateaux ; `cocody-faya` : Faya ; `cocody-mpouto` : M'Pouto ; `cocody-riviera-2` : Riviera 2 ; `cocody-riviera-3` : Riviera 3 ; `cocody-riviera-golf` : Riviera Golf ; `cocody-riviera-palmeraie` : Riviera Palmeraie ; `cocody-saint-jean` : Saint-Jean |
| Koumassi (`koumassi`) | `koumassi-centre` : Koumassi Centre ; `koumassi-grand-campement` : Grand Campement ; `koumassi-prodomo` : Prodomo ; `koumassi-remblais` : Remblais ; `koumassi-sicogi` : Sicogi ; `koumassi-soweto` : Soweto |
| Marcory (`marcory`) | `marcory-anoumabo` : Anoumabo ; `marcory-bietry` : Biétry ; `marcory-residentiel` : Marcory Résidentiel ; `marcory-sans-fil` : Sans Fil ; `marcory-zone-4` : Zone 4 |
| Plateau (`plateau`) | `plateau-centre` : Plateau Centre ; `plateau-cite-administrative` : Cité administrative ; `plateau-indenie` : Indénié |
| Port-Bouët (`port-bouet`) | `port-bouet-adjouffou` : Adjouffou ; `port-bouet-aeroport` : Aéroport ; `port-bouet-gonzagueville` : Gonzagueville ; `port-bouet-jean-folly` : Jean-Folly ; `port-bouet-vridi` : Vridi |
| Songon (`songon`) | `songon-agban` : Songon Agban ; `songon-dagbe` : Songon Dagbé ; `songon-kassemble` : Songon Kassemblé ; `songon-mbrathe` : Songon M'Brathé |
| Treichville (`treichville`) | `treichville-arras` : Arras ; `treichville-avenue-16` : Avenue 16 ; `treichville-belleville` : Belleville ; `treichville-biafra` : Biafra ; `treichville-habitat` : Habitat |
| Yopougon (`yopougon`) | `yopougon-ananeraie` : Ananeraie ; `yopougon-andokoi` : Andokoi ; `yopougon-gesco` : Gesco ; `yopougon-maroc` : Maroc ; `yopougon-millionnaire` : Millionnaire ; `yopougon-niangon` : Niangon ; `yopougon-selmer` : Selmer ; `yopougon-sicogi` : Sicogi ; `yopougon-sideci` : Sideci ; `yopougon-toit-rouge` : Toit Rouge ; `yopougon-wassakara` : Wassakara |

Total : 79 quartiers (correction d'une erreur de comptage : la liste annonçait 68 ; les 13 communes totalisent 10+6+3+5+4+12+6+5+3+5+4+5+11 = 79). Le jeu de recette (D13) devra utiliser des quartiers de cette liste (par exemple `yopougon-niangon`, `cocody-riviera-2`).

## Validations de la Task 3

| Commande | Résultat |
| --- | --- |
| `cd Healthy.Web; npm run generate:api` | OK : 99 modèles, 13 services |
| `pwsh Healthy.Mobile/scripts/generate-api.ps1` | OK |
| `npx ng build patient-web`, `backoffice`, `pro-portal` (le projet `shared` n'a pas de cible `build`) | OK (clients générés compilés) |
| `npx ng test shared --watch=false` | 282 tests verts |
| `dotnet test Healthy.Mobile/tests/Healthy.Mobile.Core.Tests` | 250 tests verts (le client Kiota compile) |
| `dotnet test` (filtre `Category!=Integration` et `Contract`, `Anonymous` ou `Polic`) : Directory.Api.Tests, Patient.Api.Tests, Compliance.Api.Tests, Staff.Api.Tests, Gateway.Tests | Verts (2, 7, 4, 21, 10) : une route du contrat non encore servie ne fait pas échouer `ContractCoverageTests` (il échoue seulement pour une route exposée absente du contrat, et sur l'égalité des politiques des routes exposées) ; `ErrorCodeCoverageTests` ne vérifie que le sens code émis vers contrat |
| `dotnet test` Shared.Web.Tests (`Contract`, `Polic`) et Shared.ArchitectureTests (`PlatformEventContract`) | Verts (40, 66) : les nouveaux événements n'ont pas de classe, donc pas encore de test de contrat (à écrire aux Tasks 4, 7 et 8) |
| Lint de l'OpenAPI | Aucun outil de lint de contrat dans le dépôt ni dans `ci.yml` (seul le contrôle de régénération des clients) ; lecture stricte du YAML et résolution des `$ref` vérifiées par script ponctuel |

Aucun code de service modifié ; aucun test existant supprimé ni affaibli.

## Avancement Task 4 : Staff, profil public et genre fermé

Ordre suivi pour le contrat Staff (demande du coordinateur) : (1) `openapi.yaml` aligné d'abord (`gender` en liste fermée sur `ProfessionalProfileInput` et `ProfessionalProfile`), (2) clients Angular et Kiota régénérés (fichiers en LF), (3) écrans et tests web/mobile corrigés, (4) code Staff.

- Événement `staff.professional-profile-changed` (public : `ProfessionalId`, `DisplayName`, `Gender?`, `Profession?`, `SpecialtyCodes`, `Bio?`), état complet des attributs publics, publié par l'outbox à l'inscription et à chaque modification du profil (`UpdateMyProfessionalProfileCommandHandler`).
- Genre : liste fermée `female`, `male`, non renseigné (`Genders`), validation, contrainte `CK_Professionals_Gender` ; migration `ProfessionalGenderClosedList` qui normalise les valeurs existantes (casse et espaces ignorés, toute autre valeur devient `NULL`).
- Écran du profil du portail pro : seules les deux valeurs sont proposées.
- Les trois tests Staff qui affirmaient « aucun événement » à l'inscription affirment désormais « seulement l'événement de profil ».
- Contrat : `PlatformEventContractTests` couvre `staff.professional-profile-changed`, `directory.listing-changed`, `appointment.slots-changed` et `compliance.coverage-catalog-imported` (36 événements ; classification : 52 événements, les nouveaux sont `Public`).

## Avancement Tasks 4 et 5 : Directory, projection, recherche et fiches

- **Projection** (`search_entries`, D3) : `SearchProjectionBuilder` (Domain, pur) calcule une ligne par (praticien, site) et par (établissement, site) pour un établissement `Published` ; un praticien apparaît s'il est vérifié, membre `practitioner` actif, avec un profil et au moins un acte non supprimé dans cet établissement. Texte normalisé en C# (`TextNormalizer`) ; `SearchVector` (`to_tsvector('french', …)`) et `Location` (geography) sont des colonnes générées stockées ; index GIN, GiST, trigramme et btree. Table **sans RLS** (exception figée par `PublicTablesArchitectureTests`, qui impose aussi l'absence de colonne de contact ou de santé) ; `SearchEntry` et `PublicAct` exposent `EstablishmentId` sans être `IEstablishmentScoped` (exceptions de la règle 9.E.1, listées).
- **Recalcul par clé** : `SearchProjector` compare l'état voulu et l'état stocké et met à jour en place ; `directory.listing-changed` n'est écrit (outbox) que si le nom ou la publication change. Chaque entité de projection garde la date de l'événement (`UpdatedAt`) et ignore un événement plus ancien ; les actes gardent une pierre tombale (ordre indifférent, rejeu sans effet : CT-14-016).
- **Consommateurs** : `staff.professional-profile-changed`, `staff.act-changed` (échec définitif sans `EstablishmentId`), `appointment.slots-changed`, `compliance.coverage-catalog-imported` (ne recalcule que la différence symétrique) ; `membership-changed` et `professional-*` existants recalculent via `PublicationRefresh`. Les commandes AddSite, UpdateEstablishment, UpdateEstablishmentSettings, VerifyEstablishment et SuspendEstablishment recalculent après `SaveChanges`.
- **`rebuild-search`** : commande CLI `dotnet Healthy.Directory.Api.dll rebuild-search` (aucune route HTTP), idempotente ; runbook dans [RUNBOOKS.md](../../RUNBOOKS.md).
- **Quartiers** (D7) : migration de données `SeedNeighbourhoods` (fichier embarqué `Seed/neighbourhoods.json`, 79 entrées, codes `<commune>-<quartier>`, `parentCode` = commune). La liste de la note annonçait 68 quartiers : **correction d'une erreur de comptage**, la liste en contient 79 (confirmé par le coordinateur). Le test `RlsIsolationTests` attend 124 entrées de référentiel (45 + 79).
- **Recherche** (`GET /api/v1/directory/search`, anonyme) : requête SQL unique (`SqlQueryRaw`), CTE filtrée, `DISTINCT ON (Kind, TargetId)` (un praticien multi-sites sur une ligne, site le plus proche), total par `count(*) OVER()`, tri disponibilité (défaut), distance ou tarif ; texte : recherche plein texte OU similarité (`similarity`, `word_similarity`, seuil `Directory:Search:SimilarityThreshold`, défaut 0,5, **retenu par l'utilisateur le 17/12/2026, à ajuster en recette sur le jeu de données D13**). Rayon 5 km par défaut, 1 à 50 km. `directory.invalid_search` décidé par le gestionnaire (latitude sans longitude, bornes, `sort=distance` sans position, tarif négatif, mode ou genre hors liste, page hors 1 à 100). `fields` réduit la réponse dans le contrôleur (`id` et `kind` toujours présents).
- **Fiches** : `GET /api/v1/directory/professionals/{id}` et `/establishments/{id}` ; `404` `directory.not_found` si la cible n'est pas publiée.

### Décisions et écarts de la projection

- `acceptedPaymentMeans` est dérivé des paramètres : `on_site` si le paiement sur place est autorisé, `online` si le pourcentage d'acompte est supérieur à 0.
- `services` de la fiche établissement = union des codes de spécialité de ses praticiens publiés.
- `modes` vaut toujours `["in_person"]` : Staff ne porte aucun modèle de mode de consultation.
- Deux migrations (`AddSearchProjection`, `SeedNeighbourhoods`) au lieu d'une : la seconde est une migration de données sans modèle.
- Cohérence : les gestionnaires de commande recalculent après un premier `SaveChanges` (deux validations distinctes) ; en cas d'échec entre les deux, `rebuild-search` est le remède.
- Un changement de nom de praticien présent dans plusieurs établissements produit un événement `directory.listing-changed` par établissement recalculé (doublons tolérés : le consommateur est idempotent par clé).
- **Processus** : pour Directory, le code de production a été écrit avant les tests (la règle « test rouge d'abord » n'a pas été suivie) ; les tests ont ensuite été ajoutés et vérifiés. Staff a respecté l'ordre.

### Mesure de CT-14-021

Test `SearchPerformanceTests` (PostgreSQL + PostGIS réels, WSL), 2 000 entrées insérées en masse puis `ANALYZE`, 15 mesures après échauffement par scénario, appel HTTP complet :

| Scénario | Médiane | Maximum |
| --- | --- | --- |
| `q=praticien` + position + rayon 10 km | 13,6 ms | 20,1 ms |
| `q=pediatre` + commune + tri distance | 12,3 ms | 21,6 ms |
| filtres seuls (spécialité, genre, CMU, tarif) | 4,1 ms | 5,4 ms |
| texte avec faute de frappe | 14,9 ms | 25,1 ms |

Objectif : moins de 300 ms ; atteint avec une large marge. Poste de développement, base vide hors ces lignes ; à confirmer sur la recette.

## Avancement Task 6 : Gateway et E2E anonymes

- Routes ajoutées à la Gateway : `coverage-catalog-public-v1` (`GET /api/v1/coverage/catalog`, anonyme) et `admin-coverage-v1` (`/api/v1/admin/coverage/{**catch-all}`, politique par défaut), toutes deux vers Compliance (le service n'expose pas encore ces routes : Tasks 7 et 8).
- `NotYetRouted` réduite à `GET /api/v1/slots` (`listAvailableSlots`) **et au webhook de paiement `POST /api/v1/payments/webhooks/{provider}`**, qui y figurait déjà ; le plan ne citait que `listAvailableSlots` : le webhook reste hors Gateway (**décision de l'utilisateur du 17/12/2026** : conservé dans `NotYetRouted`, relève des itérations de paiement).
- `AnonymousRateLimitingTests` : plafond abaissé à 3 requêtes par minute, `429` démontré sur les cinq routes anonymes.
- E2E : cas `search` et fiches rétablis ; étape 12 ajoutée au parcours du Dr Kouassi (recherche anonyme, fiche praticien avec un acte à 15 000 XOF, fiche établissement, `404 directory.not_found`).

## Validations des Tasks 4 à 6

| Commande | Résultat |
| --- | --- |
| `dotnet test Healthy.Directory.slnx --filter "Category!=Integration"` | vert : Domain 101, Application 94, Infrastructure 32, Api 3, Architecture 16 |
| `dotnet test Healthy.Shared.slnx --filter "Category!=Integration"` | vert (Architecture 142, Infrastructure 501, Web 121, Application 61, Domain 61) |
| Staff, Gateway (tests sans Docker) | verts (Staff : Domain 94, Application 162, Infrastructure 66, Architecture 15, Api 56 ; Gateway 82) |
| `dotnet format … --verify-no-changes` (Directory, Shared, Staff, Gateway) | OK (après correction des espaces blancs des nouveaux fichiers) |
| Web : `ng test shared` 282, `ng test pro-portal` 295, `ng lint`, `ng build` des trois applications | verts |
| `dotnet test Healthy.Mobile/tests/Healthy.Mobile.Core.Tests` | 250 verts |
| Intégration Directory (WSL, copie hors `/mnt/c`) | 62 verts (dont 12 cas de recherche et la mesure CT-14-021) |
| Intégration Staff (WSL) | 45 verts |
| E2E (pile complète sous WSL, mode Keycloak, 17/12/2026) | **38 sur 39 verts** (seul échec retiré ensuite, voir ci-après, sans nouveau passage) ; `GET /api/v1/coverage/catalog` sans jeton répondait `401` : la Gateway laisse passer la requête (route `coverage-catalog-public-v1` anonyme, requête visible dans les journaux de Compliance), mais Compliance ne sert pas encore la route (Task 8) et sa politique par défaut exige l'authentification. **Décision de l'utilisateur** : le cas `[InlineData("/api/v1/coverage/catalog")]` de `Gateway_AnonymousContractRoute_WithoutToken_IsNotRefusedWith401` est retiré et sera rétabli à la Task 8. Pile construite en série (`COMPOSE_PARALLEL_LIMIT=1`, `COMPOSE_BAKE=false`) : la construction parallèle faisait tomber WSL (`Wsl/Service/0x8007274c`) ; SDK de `~/.dotnet` (10.0.403) à mettre dans le `PATH`, le `dotnet` du système (10.0.115) ne satisfait pas `global.json`. Parcours du Dr Kouassi (étape 12 : recherche, fiches, `404 directory.not_found`) vert. |

Le test `RlsIsolationTests.Given_TransverseTables_When_ReadingWithoutContext_Then_TheyAreVisible` passe de 45 à 124 entrées (45 + 79 quartiers amorcés) : changement légitime de la valeur attendue, aucun test affaibli.

## Ecarts au plan

- Task 3 Step 2 : Directory ne consomme pas `staff.professional-registered` ; `staff.professional-profile-changed` est publié aussi à l'inscription (point n° 1, validé par l'utilisateur le 17/12/2026).
- Staff : le genre du profil devient une liste fermée (point n° 3, décision de l'utilisateur du 17/12/2026) ; travail ajouté à la Task 4.
- DAT § 7 : `specialty_codes text[]` à la place de `specialty_ids uuid[]` (cohérent avec `commune_code`).
- Spécifications « Annuaire » : une référence de contrat ajoutée à US-028 (hors liste de fichiers du plan).

## Avancement Task 7 : Patient, favoris (D8)

- **Domaine** : `Favorite` (`IPatientScoped`, 50 au plus, nature `professional` ou `establishment`) et `DirectoryListing` (projection publique : nature, identifiant, nom affiché, publication, date de l'événement appliqué ; un événement plus ancien est ignoré). `IFavoriteRepository`.
- **Application** : `AddFavoriteCommand` (`[Idempotent]` à l'API), `RemoveFavoriteCommand`, `ListMyFavoritesQuery`, consommateur `DirectoryListingChangedIntegrationEventHandler` (file `patient.directory.listing-changed`, clé `directory.listing-changed` ; nature inconnue : échec définitif). L'anonymisation du compte (`AccountDeletionProcessor`) supprime les favoris dans la transaction de la tâche horaire, sous le contexte du patient.
- **Persistance** : migration `AddFavorites` ; tables `favorites` (RLS activée et **forcée** par `app.patient_id`, unique par patient, nature et cible) et `directory_listings` (**sans RLS**). Les tables portent les noms du plan (minuscules, `snake_case`) alors que les tables existantes de Patient sont en PascalCase : écart de forme, aucune incidence fonctionnelle.
- **Aucun motif ajouté à `app.patient_system`** : le consommateur n'écrit que la table publique ; la tâche de suppression passe sous le contexte du patient. `PatientSystemAccessArchitectureTests` est inchangé.
- **Exception « table publique sans RLS »** (`directory_listings`) : données publiques seulement (aucune colonne de contact, de santé ni d'identité de patient), figée par `PublicTablesArchitectureTests` (liste figée des entités sans portée patient, colonnes de la projection exactes, `Favorite` portant `IPatientScoped`).
- **Décisions de l'utilisateur du 17/12/2026** : (1) ajouter une cible existante mais **non publiée** répond `404` `directory.not_found` (conservé) ; la description d'`addFavorite` précise « cible inconnue de l'annuaire ou non publiée » ; (2) retirer un favori inexistant ou d'un autre patient répond `404` **`patient.favorite_not_found`** (`PatientErrors.FavoriteNotFound`), code ajouté à la description de `removeFavorite` au contrat (clients Angular et Kiota régénérés, LF) ; test écrit d'abord et constaté en échec (assertion sur `patient.favorite_not_found`, valeur obtenue `favorite.not_found`). Ordre des refus d'`addFavorite` : nature inconnue (`400`), profil absent, cible inconnue ou non publiée (`404`), doublon (`409`), limite (`409`).
- `AccountDeletionProcessor` reçoit `IFavoriteRepository` en dernier paramètre : les deux tests qui le construisent (`DeletionSupportAndIdentityTests`, `AccountDeletionHostedServiceTests`) passent un dépôt de test ; aucune assertion modifiée.
- **Test rouge d'abord** : les tests de la Task 7 (Domain `FavoriteTests`, Application `Favorites/FavoriteTests`, tests de contrôleur, intégration `FavoritesRlsIsolationTests` et `FavoritesApiTests`) ont été **écrits avant le code de production** (domaine et application d'abord), mais **aucun n'a été exécuté avant l'implémentation** : leur échec était certain par non-compilation (types absents), sans avoir été constaté. Écart à la règle « constater le rouge ». Pour compenser, voir la vérification de la politique RLS ci-dessous.

## Avancement Task 8 : Compliance, catalogue CMU (D9)

- Compliance : versions du catalogue CMU en ajout seul (`coverage_catalog_versions`, `coverage_catalog_services`, sans RLS, `REVOKE UPDATE, DELETE, TRUNCATE` à `healthy_app`). La version en vigueur est la plus récemment importée (remplacement atomique par simple ajout). L'import écrit en une seule validation la version, la ligne d'audit `import-coverage-catalog` (`IAdminAuditRepository.Stage`, sans validation propre) et l'événement `compliance.coverage-catalog-imported` (outbox). Validation du contenu dans le domaine (`compliance.invalid_coverage_catalog`). Lecture anonyme `getCoverageCatalog` avec `updatedAt` (date d'import), `404 compliance.coverage_catalog_missing` avant import.
- **Écart au plan (décision de l'utilisateur du 17/12/2026)** : route `GET /api/v1/admin/coverage/catalog/versions` (`listCoverageCatalogVersions`, POL-192) ajoutée au contrat pour l'historique de l'écran ; clients Angular et Kiota régénérés (`importedBy` est un identifiant, jamais un nom ni un e-mail). Directory consommait déjà `compliance.coverage-catalog-imported` (point d'arrêt 2) : rien à ajouter.
- Écran back-office `/coverage` (route `/coverage` plutôt que `/coverage-catalog`, pour réutiliser la clé de fil d'Ariane) : dépôt JSON, aperçu, confirmation, historique. Jeu de recette **fictif** : `docs/realisation/recette/donnees/catalogue-cmu-recette.json` (identifiants d'établissements fictifs, à remplacer par ceux de la recette). Cas E2E anonyme `/api/v1/coverage/catalog` rétabli. Runbook : section « Catalogue CMU : import et historique ».
- Le refus sans `platform_admin` repose sur la politique des routes d'administration (test de réflexion et intégration), le gestionnaire ne revérifie pas le rôle.
- **Test rouge d'abord** (fork) : Compliance, les tests ont été écrits avant le code ; le premier `dotnet build` a échoué en `CS0246`/`CS0234` (types absents) : rouge par non-compilation, constaté. Back-office : `ng test backoffice --include "**/coverage-catalog/**"` a échoué avant le code avec `TS2307` (module absent).

## Validations des Tasks 7 et 8

| Commande | Résultat |
| --- | --- |
| `dotnet test Healthy.Patient.slnx --filter "Category!=Integration"` | vert : Domain 43, Application 153, Infrastructure 93, Architecture 21, Api 51 |
| `dotnet test Healthy.Compliance.slnx --filter "Category!=Integration"` et Gateway | verts (fork) : Compliance Domain 58, Application 61, Infrastructure 14, Architecture 11, Api 19 ; Gateway 82 |
| `dotnet format … --verify-no-changes` (Patient, Compliance) | OK (après `dotnet format` sur l'encodage de la migration et l'ordre des imports) |
| Web : `ng test backoffice --coverage` (351), `ng lint`, `ng build backoffice` | verts (fork) |
| Intégration Patient (WSL) | 90 sur 90 verts (dont `FavoritesApiTests` 8 et `FavoritesRlsIsolationTests` 5) |
| Intégration Compliance (WSL) | 32 sur 33 au premier passage ; l'échec (`Given_SameIdempotencyKey_When_ImportingTwice…`, `422 idempotency.key_reused`) était un **défaut du test** (corps différent à chaque appel) : corps unique, 9 sur 9 verts ensuite sur `CoverageCatalogApiTests` |
| **Contrôle négatif** (copie WSL seulement : politique RLS de `favorites` retirée de la migration, `MaxPerPatient` relevé à 5 000) | 5 échecs sur 13 : les 4 tests croisés de `FavoritesRlsIsolationTests` (hors lecture publique) et la limite de 50 ; la copie a ensuite été resynchronisée (`rsync --delete`) avant la construction des images, vérifié identique à `/mnt/c` (règle et migration) |
| E2E (pile `hs-it` reconstruite en série, mode Keycloak) | 39 sur 39 verts, cas `/api/v1/coverage/catalog` rétabli compris |

## Avancement Task 10 : application Patient

**Livré** (`Healthy.Mobile.{Core,UI,Patient}`, Android ; aucune modification de `Healthy.Mobile.Pro`, ni des clients Kiota générés) :

- **Core** (`Healthy.Mobile.Core/Directory/` et `ViewModels/`, sans dépendance à MAUI) : modèles et ports (`IDirectoryApi`, `IDirectoryCache`, `IDataSavingSettings`, `ILocationProvider`, `INativeActions`, `IKeyValueStore`), adaptateur Kiota `DirectoryApi` (recherche, fiches, référentiels, favoris avec `Idempotency-Key`, catalogue CMU ; erreurs problem+json rendues en `ApiResult`), `StoredDirectoryCache` (JSON dans un stockage clé-valeur : derniers résultats, derniers favoris ; contenu illisible = pas de cache), `ShareLinks`, `MapMarkers`, `DirectoryOptions` (section `HealthyDirectory` : `PatientWebBaseUrl`, `TileUrlTemplate`, `TileAttribution`), view models `SearchViewModel`, `ProfessionalViewModel`, `EstablishmentViewModel`, `FavoritesViewModel`, `CoverageViewModel`.
- **Patient** : pages Recherche (champ unique, filtres de RG-024, bascule liste et carte, « Autour de moi », choix de la commune si la localisation est refusée, « Élargir la recherche » quand rien n'est trouvé, interrupteur « Mode données réduites »), Fiche praticien, Fiche établissement, Favoris (« Indisponible » écrit et grisé), Couverture CMU (message si le catalogue est absent) ; onglets Recherche et Favoris ajoutés, **Recherche devient le premier onglet** (l'annuaire est public : l'application n'ouvre plus sur la connexion) ; géolocalisation demandée à l'usage (`Permissions.LocationWhenInUse`, refus : commune) ; itinéraire `Map.OpenAsync` (intention `geo:` déclarée dans `<queries>`), sans position adresse et point de repère copiés ; partage natif (`Share.RequestAsync`) du lien `HEALTHY_PATIENT_WEB_BASE_URL` + `/directory/professionals/{id}` ou `/directory/establishments/{id}` (**chemins à servir par le web patient**, constante unique dans `ShareLinks`) ; libellés fr et en (`AppStrings*.resx`), messages d'erreur par code stable (`ErrorMessages*.resx` alignés sur le catalogue web : `directory.not_found`, `directory.invalid_search`, `patient.favorite_*`, `compliance.coverage_catalog_missing` ; `ErrorCatalogSyncTests` vert).
- **Mode « données réduites »** (paramètre mémorisé dans les préférences, interrupteur de l'écran Recherche) : `fields` réduit (`SearchViewModel.ReducedFields`), carte désactivée, **aucune tuile jamais demandée** : `DirectoryMapView` ne crée la carte Mapsui (donc le fond de carte) qu'à l'activation et la détruit à la désactivation ; hors connexion, même règle (liste en cache seulement). Tests Core : `MapAllowed` faux, bascule sans effet, carte refermée au changement de réglage.
- **Hors connexion** : à la première page d'une recherche ou des favoris, une panne de connexion (502, 503, 504) affiche le cache avec le bandeau « Hors connexion : … enregistré le <date> » ; une erreur métier n'utilise jamais le cache ; favoris en lecture seule hors connexion ; le cache des favoris est effacé à la détection d'une session absente.
- **Mapsui** : paquet **`Mapsui.Maui` 5.3.0, licence MIT** (nuspec NuGet vérifié le 17/12/2026), version épinglée dans `Directory.Packages.props` (gestion centralisée) et référencée par le seul projet Patient (absent de Pro et de Core) ; dépendances transitives BruTile 6.0.0, SkiaSharp 3.119.4. Le paquet cible net9.0 (android35.0) et dépend de `Microsoft.Maui.Controls` 9.0.120 : résolu sur 10.0.110 sans erreur (avertissements NU1608 sur des paquets Xamarin.AndroidX, sans effet sur le build). Tuiles : URL et attribution lues de la configuration (OpenStreetMap par défaut), en-tête `User-Agent` posé (politique d'usage d'OSM), jamais de clé.

**Écarts et décisions**

- **Contrat** : `DirectoryEntry` n'avait aucune position (carte des résultats impossible) ; décision de l'utilisateur : `location` ajouté au contrat (porté par l'implémenteur). `DirectoryEntry.location` est servi et le client Kiota régénéré : `DirectoryApi` renseigne `Position` depuis `Location` (test d'adaptateur rouge par assertion `entry.Position` avant le code), les marqueurs de la carte des résultats sont donc branchés (limite levée).
- **Horaires** de la fiche établissement : l'objet libre `openingHours` est rendu en lignes `clé : valeur` (aucun format n'est défini au contrat).
- **Aperçu de lien** : sans aperçu (rendu côté client, D11).
- **Images à la demande** (D10) : l'annuaire n'expose aucune image ; le mode « données réduites » agit sur `fields` et la carte.
- **Quartier** : filtre non proposé sur mobile (commune seulement) ; le critère existe côté API.
- **Onglets** : cinq onglets (Recherche, Favoris, Compte, Accueil, Paramètres). Au démarrage, la session n'est reprise que sur l'onglet Compte (biométrie) : un utilisateur déjà connecté voit « Connectez-vous » sur Favoris tant qu'il n'a pas ouvert Compte (le bouton y mène).
- **Format** : fichiers neufs en LF ; l'ordre des `using` de `MauiProgram.cs` corrigé par `dotnet format`.
- Fichier hors `Healthy.Mobile` modifié : `Directory.Packages.props` (une ligne `PackageVersion`).
- Non couvert par des tests automatiques (comportement natif ou rendu) : pages XAML, `DirectoryMapView`, géolocalisation, `Map.OpenAsync`, partage ; ils relèvent de la recette manuelle (CT-14-004, 010, 011, 020, 025) sur émulateur ou appareil. Le XAML est compilé par XamlC en Release (une erreur de type `Picker.ItemsSource` y a été corrigée).

**Tests rouges constatés** (`dotnet test Healthy.Mobile.Core.Tests`, squelettes inertes aux signatures finales d'abord, puis implémentation) :

| Comportement | Tests | Résultat avant implémentation |
| --- | --- | --- |
| Recherche (champs réduits, carte interdite, cache, hors connexion, localisation accordée ou refusée, commune, élargissement, pagination, marqueurs, tarif invalide, filtres), favoris, fiches (itinéraire, partage, favori, connexion requise), couverture, liens de partage, marqueurs | 46 | 46 en échec : 33 par assertion Shouldly (`ShouldAssertException`), 13 par `InvalidOperationException`/`ArgumentOutOfRangeException`/`NullReferenceException` (un appel jamais fait, une fiche non chargée), aucun par compilation |
| Adaptateur Kiota `DirectoryApi` | 15 | 15 en échec (7 assertions, 8 `InvalidOperationException` : aucune requête envoyée) |
| `StoredDirectoryCache` | 5 | 2 en échec par assertion (relecture après sauvegarde) ; les 3 autres (rien en cache, contenu corrompu, effacement) passaient avec le squelette, vrais trivialement |
| Effacement des seuls favoris (cache et session absente) | 2 | 2 en échec par assertion |
| Mode « indifférent » des listes de filtres (`any` : aucun filtre) | 1 | **non constaté en échec** : implémentation écrite avec le test (écart à la règle) |
| Position des résultats (`location`) dans l'adaptateur | 1 | échec par assertion (`entry.Position`) constaté avant le code |
| Horaires dans l'adaptateur (assertion ajoutée à un test existant) | 1 | échec de compilation (`CS8603`) corrigé avant d'avoir vu l'assertion échouer (écart à la règle) |

**Validations** : voir le tableau ci-dessous (complété en fin de lot).

| Commande | Résultat |
| --- | --- |
| `dotnet test Healthy.Mobile/tests/Healthy.Mobile.Core.Tests` | 324 verts (250 avant, 74 ajoutés) |
| `dotnet test Healthy.Mobile/tests/Healthy.Mobile.ArchitectureTests` | 21 verts |
| `dotnet format Healthy.Mobile/Healthy.Mobile.slnx --verify-no-changes` | OK (après correction de l'ordre des `using`) |
| `dotnet build Healthy.Mobile/src/Healthy.Mobile.Patient -f net10.0-android -c Release` | OK (0 erreur, XAML compilé) |
| `dotnet list Healthy.Mobile.slnx package --vulnerable --include-transitive` | aucun paquet vulnérable (rapport sans entrée `frameworks`) ; `check-audit.sh` non exécutable ici (`jq` absent du poste), à confirmer par la CI |
| `bash .github/scripts/check-hardcoded-colors.sh Healthy.Mobile/src` | aucune couleur en dur |

**Couverture de `Healthy.Mobile.Core`** (mesure comme la CI, code généré exclu) : 96,9 % (2275/2347) avant, **98,8 % (2320/2347)** après, pour un cliquet à 98 % (seuil inchangé, aucun code exclu). Ajout de `Directory/CoverageGapTests.cs` (13 tests) : branches d'un code **déjà correct** (retrait refusé hors connexion, partage sans fiche chargée, erreurs de fiche et de favori, valeurs d'énumération et horaires de types variés, erreur serveur sans corps problem+json, membres calculés et sémantique de valeur des modèles). Ce sont des tests de couverture, non écrits rouges : aucun comportement nouveau, aucun défaut trouvé. Reste non couvert : l'expression régulière E164 générée et quelques lignes de `Dependents`, `Consents` et `ProfileViewModel` (hors annuaire).

## Écart au contrat : `DirectoryEntry.location` (point d'arrêt 4)

- **Constat** : un résultat de recherche (`DirectoryEntry`) ne portait pas de position (seulement `distanceMeters`), ce qui rendait impossible la carte des résultats de D12. **Décision de l'utilisateur (17/12/2026)** : ajouter `location` (`GeoPoint`, optionnel : position du site retenu `siteId`, absente si le site n'a pas de position).
- **Fait** : contrat d'abord (`openapi.yaml`, description de `siteId` et propriété `location`) ; Directory : `DirectorySearchRow.Latitude/Longitude`, `DirectoryEntryResponse.Location` (omise de la réponse JSON quand elle est nulle, comme les autres champs ; incluse dans `fields` si demandée), colonnes lues par la requête de recherche unique ; clients Angular et Kiota régénérés (un seul agent) puis marqueurs web et mobile branchés sur `entry.location` (les forks avaient d'abord lu la position dans les fiches publiques, code de repli supprimé).
- **Test rouge d'abord, constaté par exécution** : `Given_RowWithSitePosition_When_Searching_Then_TheEntryCarriesTheSiteLocation` ; après ajout des paramètres et du champ avec une valeur toujours nulle, il échoue par **assertion** (`result.Value.Items[0].Location` attendu non nul) ; puis implémentation (vert). Le premier essai, avant les squelettes, échouait à la compilation (types absents), non retenu comme rouge. Intégration (PostgreSQL réel, WSL) : `SearchDirectoryTests` étendu (position de `Yao Kouassi` = 5,340 / -4,090) : 62 tests verts.
- **Chemins publics de partage (coordination web et mobile)** : le mobile partage `{HEALTHY_PATIENT_WEB_BASE_URL}/directory/professionals/{id}` et `/directory/establishments/{id}` ; le web patient servait `/professionals/:id` : **aligné sur le mobile** (fiches sous `/directory/...`, `search` et `coverage` à la racine ; anciens chemins non servis ; 10 tests rouges par assertion puis verts).

## Avancement Task 11 : jeu de données de recette (D13)

- **Livré** (`Healthy.E2E/tests/Healthy.E2E.Tests/Seed/`) : `RecetteDataSet` (12 praticiens fictifs `seed.proNN@recette.seneya.local`, 6 établissements sur Yopougon, Cocody, Marcory et Plateau avec un quartier du référentiel, une position et un point de repère, 13 appartenances dont le praticien 3 sur deux établissements, praticien 12 suspendu, acte avec acompte de 3 000 XOF au cabinet de Niangon, établissements 1 et 4 conventionnés) ; `RecetteSeeder` (création **par l'API** de la Gateway : compte Keycloak par `healthy-staff-admin`, profil, trois justificatifs, vérification par `platform-verifier`, établissement, site, justificatif d'autorisation, soumission et vérification, invitation lue dans Mailpit puis acceptation, acte, suspension et import du catalogue CMU par `platform-admin`) ; `SeedFactAttribute` ; `RecetteSeedTests` (catégorie `Seed`) ; `SeedFactAttributeTests`.
- **Idempotence** : chaque étape lit l'état avant d'écrire (compte Keycloak `409` toléré, profil, statut, établissement par son nom dans `mine`, site, justificatif, appartenance, acte, catalogue en vigueur comparé à la source et aux identifiants). Preuve : trois passages consécutifs réussis (puis un quatrième après l'import manuel du runbook) sur la pile `hs-it`, aucun doublon ensuite : 6 établissements du jeu (une ligne chacun, base de Directory), 12 praticiens `seed.pro%` pour 12 adresses distinctes et 13 actes pour 13 appartenances (base de Staff) ; l'annuaire (vu par la Gateway) compte exactement les 11 praticiens publiés (le suspendu est absent, une ligne par praticien) et 6 établissements ; filtre « CMU acceptée » : les deux établissements conventionnés.
- **Catalogue CMU** : le fichier `catalogue-cmu-recette.json` est lu tel quel, mais ses identifiants d'établissements fictifs sont **remplacés** par ceux des établissements conventionnés créés par le jeu (point resté ouvert au point d'arrêt 3, résolu). Si le catalogue en vigueur diffère (source ou identifiants), une nouvelle version est importée ; sinon rien n'est fait. Constaté : après l'import manuel du runbook (identifiants fictifs), le jeu a rétabli le catalogue aligné.
- **Garde-fou** : `SeedFact` est ignoré tant que `E2E__SeedEnabled=true` n'est pas posé (constaté : `dotnet test Healthy.E2E.slnx` sans l'interrupteur, 2 ignorés), et `ci.yml` filtre en plus `Category!=Seed` pour le job `e2e` (une ligne ajoutée au plan : écart mineur, défense en profondeur). Le test `SeedFactAttributeTests` vérifie l'ignorance par défaut.
- **Défauts du jeu trouvés par l'exécution réelle** (corrigés) : (1) hors `practice`, le créateur n'a que `establishment_admin` (`EstablishmentCreatedIntegrationEventHandler`), donc l'établissement « clinic » restait `verified` faute de praticien (RG-013) : le jeu ajoute le rôle `practitioner` par `PUT /memberships/{id}` ; (2) le jeton d'invitation se lit dans le lien de l'e-mail et commence par l'identifiant de l'établissement (le texte ne cite pas son nom) ; (3) une recherche textuelle trouve aussi un praticien par le **nom de son établissement** (D3) : « pediatre » à Yopougon renvoie aussi la cardiologue du cabinet de pédiatrie, l'assertion est donc d'appartenance (praticiens 1 et 7 trouvés, 12 jamais) ; (4) la limitation de débit anonyme (100 requêtes par minute) a renvoyé `429` aux lectures répétées : les lectures anonymes du jeu attendent puis reprennent.
- **Contrôles sur le jeu** : « pediatre » à Yopougon trouve Aya Konaté et Awa Coulibaly, la faute légère « pediatrre » aussi (RG-023), jamais la suspendue ; mesure de CT-14-021 par la Gateway (15 appels par requête, médianes) : 3,0 à 9,0 ms pour le texte, la position avec rayon et la spécialité (maximum 77 ms, premier appel) ; objectif de 300 ms atteint, sur 17 entrées seulement (la mesure à 2 000 entrées reste celle de la Task 5).
- **Runbook** : section « Jeu de données de recette » de `docs/RUNBOOKS.md`. La commande `curl` d'import du catalogue a été **jouée** sur la pile (`200`, version visible dans l'historique) : elle suppose un jeton `platform_admin` que le runbook n'expliquait pas ; l'obtention du jeton (flux par mot de passe du client `healthy-e2e`, compte `platform-admin` de développement) a été ajoutée.
- **Numéros** : établissements `+2250700000201` à `+2250700000206` (série `+22507000002xx` du plan de numérotation de recette, hors des numéros de patients `+22507000000xx` et `+22507000001xx`).
- Non joué : le jeu contre le **cluster k3s** (comptes de vérification et d'administration du realm de recette, hôtes `*.recette.seneya.local`) ; réglages documentés au runbook.

## Validations des Tasks 9 à 11 (point d'arrêt 4)

| Commande | Résultat |
| --- | --- |
| `npx ng test shared`, `patient-web`, `pro-portal --watch=false --coverage` | 292, 340 (branches 100 %), 312 verts, seuils de `angular.json` tenus (aucune clé web dans `.github/coverage-thresholds.json`) |
| `npx ng lint`, `npx ng build patient-web`, `pro-portal` | verts, sans avertissement ; `npm audit --omit=dev` : aucune vulnérabilité (Leaflet 1.9.4, BSD-2-Clause) ; `check-audit.sh` non rejoué (`jq` absent) |
| `dotnet test Healthy.Mobile.Core.Tests` / `ArchitectureTests` | 337 / 21 verts ; `dotnet format … --verify-no-changes` OK ; `dotnet build … Healthy.Mobile.Patient -f net10.0-android -c Release` OK (Mapsui.Maui 5.3.0, MIT) |
| Couverture `Healthy.Mobile.Core` (mesure de la CI : coverlet, ReportGenerator, client Kiota exclu) | 96,9 % au premier passage (**sous le cliquet de 98 %**, détecté par la mesure) puis **98,8 %** après 13 tests de couverture de code correct (non écrits en rouge, consigné) ; seuil inchangé, non relevé (gain trop faible pour un seuil stable) |
| `dotnet test Healthy.Directory.slnx --filter "Category!=Integration"` ; `dotnet format` | verts (101, 95, 32, 16, 3) ; format OK |
| `dotnet test Healthy.E2E.slnx` hors WSL (jeu `Seed` ignoré) | garde-fou vert, 2 `Seed` ignorés ; format OK |
| WSL (copie `~/hs-it`, pile `hs-it` construite en série, `COMPOSE_PARALLEL_LIMIT=1`) : `/health` | 200 |
| WSL : E2E (`Category!=Seed`, mode Keycloak) | 40 sur 40 verts |
| WSL : intégration Directory | 62 sur 62 verts (dont la position `location` de la recherche) |
| WSL : jeu `Seed`, passes 1 à 3 (et 4e après l'import manuel du runbook) | 2 tests verts à chaque passe ; aucun doublon (6 établissements, 12 praticiens, 13 actes) |

Incident d'environnement : la VM WSL s'arrêtait à vide entre deux commandes (conteneurs sortis en code 255, journal `Wsl/Service/0x8007274c` vu une fois) ; pile relancée par `docker compose up -d` et un processus `wsl` de maintien. Jamais de `wsl --shutdown`.

### Décisions de l'utilisateur au point d'arrêt 4 (18/12/2026)

| Point | Décision |
| --- | --- |
| Rôle `practitioner` du créateur d'un établissement hors cabinet, donné par le jeu de données (`PUT /memberships`) ; le service ne l'octroie qu'aux cabinets (comportement existant, inchangé) | Validé |
| Filtre `--filter "Category!=Seed"` ajouté au job `e2e` de `ci.yml` | Validé |
| Seuil de couverture de `Healthy.Mobile.Core` laissé à 98 % (98,8 % mesuré) | Validé |
| Recette manuelle de l'annuaire | Reportée par l'utilisateur ; la pile WSL `hs-it` est arrêtée (`docker compose down`, volumes conservés : le jeu de données est encore présent au prochain `up -d`) |

## Avancement Task 12 : migration vers Keycloak 26.8.3 (D14)

**Patch de l'essai du 16/12/2026** appliqué (`git apply`, 14 fichiers) après relecture : image et digest (`quay.io/keycloak/keycloak:26.8.3@sha256:d4b6ba7b…`), `keycloak.version` 26.8.3, variables d'amorçage `KC_BOOTSTRAP_ADMIN_USERNAME`/`PASSWORD`, fixtures Java et .NET, compose, déploiement k8s, textes. Aucun écart de fond relevé à la relecture.

**Rouge constaté (Step 1)** : `./mvnw -B clean verify` sous WSL (copie sans `target/`) : 45 tests unitaires verts, **32 tests d'intégration dont 23 en échec** (20 échecs et 3 erreurs), comme à l'essai. Piège d'environnement : le JDK 21 de la VM WSL n'a pas `javac` (`release version 21 not supported`) ; les builds locaux sous WSL utilisent `JAVA_HOME=/usr/lib/jvm/java-25-openjdk-amd64`. Le bytecode reste celui de Java 21 (`maven.compiler.release` = 21 dans le pom ; `javap` : major version 65), et la CI reste en JDK 21.

**Causes réelles (Step 2)** : l'analyse de l'essai n'en identifiait que trois, partiellement exactes ; chaque correction a été précédée de la constatation du test rouge.

| Cause | Constat | Correction |
| --- | --- | --- |
| (1) `401` de l'API d'administration (`StaffAdminClientIT`, `PatientAdminClientIT`) | Le jeton portait déjà `sub`. Journal Keycloak (`org.keycloak.services:debug`) : `Expected audience not available in the token`. **Keycloak 26.8 contrôle l'audience de l'API d'administration** (`AdminRoot`, `AdminApiAudienceMapper`, portée `kc-admin-api`, option `audienceCheckEnabled` vraie par défaut). | Portées par défaut des clients `healthy-staff-admin` et `healthy-patient-admin` : **`basic` (prévue par D14) et `kc-admin-api`** ; le contrôle d'audience reste actif (moindre privilège inchangé). |
| (2) audience `healthy-api` absente des jetons professionnels (`aud` = `account`) | Le mapper `oidc-audience-mapper` avec `included.client.audience` n'écrit plus l'audience d'un client qui n'existe pas (`healthy-api` n'est pas un client). | Mappers explicites avec **`included.custom.audience`** (realms `professionals` et `patients`) : `aud` = `["healthy-api","account"]`. |
| (3a) pages attendues non atteintes (OTP SMS, TOTP, inscription : « Cookie de redémarrage de la connexion non trouvé ») | Keycloak 26.8 pose `Secure; SameSite=None` sur les cookies d'un hôte de boucle locale même en HTTP (mesuré à `curl`). Un navigateur les accepte pour `localhost` ; `java.net.CookieManager` et `CookieContainer` (.NET) ne renvoient jamais un cookie `Secure` sur `http://`. Pour une origine HTTP non locale (`10.0.2.2`, avec `KC_HOSTNAME=http://10.0.2.2:…`) Keycloak pose `SameSite=Lax` **sans** `Secure` (accepté par une WebView) ; la recette est en HTTPS (Traefik TLS, `KC_PROXY_HEADERS`). | **Aucun changement de déploiement.** Les navigateurs de test gardent les cookies par nom sans tenir compte de `Secure` : `LocalCookieJar` (`OidcBrowser`, tests du fournisseur), `LoopbackCookieHandler` (`Healthy.Shared.Testing` pour les tests Patient, copie dans `Healthy.E2E.Tests`). |
| (3b) inscription sans champ de mot de passe (`ProfessionalRegistrationIT`) | Keycloak 26 n'affiche plus le mot de passe à l'inscription quand « Verify Email » est actif (le compte le fixe après vérification), sauf option `always_set_password_on_register_form` de l'exécution `registration-password-action`. | Flux d'inscription `pro-registration` dans `realm-professionals.json` (formulaire : création du profil puis mot de passe avec l'option à `true`), lié par `registrationFlow` : **comportement fonctionnel inchangé** (mot de passe demandé à l'inscription, adresse vérifiée ensuite). |

**Autres points de D14** : options des fournisseurs au nouveau format `KC_SPI_<SPI>__<FOURNISSEUR>__<OPTION>` (compose, k8s, fixtures, README du fournisseur, runbook ; l'ancien format est signalé « legacy format » par Keycloak 26 pour `simulator-enabled`) ; `deploy/scripts/build-recette-realms.py` inchangé (il dérive les realms de recette de `docker/keycloak/`, **régénérés**, `--check` vert). **`KEYCLOAK_ADMIN` et `KEYCLOAK_ADMIN_PASSWORD` renommés partout en `KC_BOOTSTRAP_ADMIN_USERNAME` et `KC_BOOTSTRAP_ADMIN_PASSWORD`** (décision de l'utilisateur du 18/12/2026, qui remplace le choix initial de conserver les anciens noms d'entrée) : `.env.example`, compose, secret Kubernetes `healthy-secrets` (clés), `create-secrets-recette.sh`, `deploy/secrets.recette.env.example`, runbook ; un poste existant renomme ses deux clés (marche à suivre au runbook), et le Secret de recette est recréé. Textes « Keycloak 25 » de la documentation XML des adaptateurs d'administration passés à 26.

**Écart à la règle du test rouge** : les corrections des realms et des variables sont de la configuration ; le rouge est celui des 23 tests d'intégration existants (aucun test affaibli ni supprimé) ; les pots à cookies de test sont du code de test sans test propre (leur preuve est le passage des tests de parcours).

## Validations des Tasks 12 et 13 (point d'arrêt 5, 18/12/2026)

| Commande | Résultat |
| --- | --- |
| Rouge initial : `./mvnw -B clean verify` après le patch (WSL, `JAVA_HOME` JDK 25, bytecode 21) | 45 unitaires verts, 32 intégration dont **23 en échec** |
| `./mvnw -B clean verify` après corrections, puis après le renommage des options SPI et des variables | 45 + **32 sur 32** verts (deux fois) |
| WSL : intégration Staff, Patient, Shared, Notification (Keycloak réel pour Staff et Patient) | 45, 90, 83, 49 verts |
| WSL : pile construite en série (`COMPOSE_PARALLEL_LIMIT=1`), `/health` | 200 ; le conteneur Keycloak porte `KC_BOOTSTRAP_ADMIN_USERNAME` et `KC_BOOTSTRAP_ADMIN_PASSWORD` |
| WSL : E2E (`E2E__AuthMode=Keycloak`, hors `Seed`) | 40 sur 40 verts (avant et après le renommage) |
| Scan Trivy de l'image Keycloak (`healthy/keycloak:dev`, image Trivy épinglée de `images.yml`, `--severity CRITICAL,HIGH --ignore-unfixed --exit-code 1`) | **exit 0, aucune vulnérabilité** (avant et après le renommage) |
| `deploy/scripts/validate-k8s.sh` (kustomize, kubeconform `-strict`, Flux, garde-fous) | vert ; realms de recette régénérés (`--check` OK) |
| `dotnet test` hors intégration Shared (886) ; `dotnet format --verify-no-changes` Shared, Staff, Patient, Directory, E2E | verts |
| Vitest `backoffice` | 351 sur 351 |
| `scripts/ci-local/ci-local.sh` complet (13:18 à 14:10) | **KO au premier passage pour des causes toutes traitées**, voir ci-dessous |

### `ci-local.sh` : constats et rejeux isolés

| Échec | Cause | Rejeu isolé |
| --- | --- | --- |
| `backend Appointment` et `Shared` (`CS2012`) | course de build de `Healthy.Shared` entre trois solutions testées en parallèle (verrou sur `obj`) | Appointment 93,8 % (seuil 93), Gateway 89,2 %, Shared 70 % : verts |
| `format-Patient` | `PatientKeycloakFixture.cs` en LF après `git apply` (fichiers CRLF du poste) | corrigé (fins de ligne rétablies) ; format vert |
| **Couverture Directory 73,8 % < 77 %** | ~200 lignes de lecture et de projection SQL (`DirectorySearchReader`, `SearchProjector`) ne sont couvertes que par l'intégration ; les contrôleurs `EstablishmentsController` (0 sur 66) et `PublicDirectoryController` (0 sur 20) n'avaient aucun test unitaire | 33 tests unitaires de contrôleurs (`EstablishmentsControllerTests`, `PublicDirectoryControllerTests`, handlers simulés) : **78,2 %**. Tests de couverture de code correct, non écrits en rouge ; seuil laissé à 77 % (marge 1,2 point) |
| `web-test-backoffice` | délai Vitest de 5 s dépassé sous charge (le script le signale) | 351 sur 351 seul |
| Intégration Shared et Patient | course de build entre les deux couloirs WSL | Shared 83, Patient 90 verts |
| Intégration Notification | `Eventually` de 15 s dépassé sous charge | 49 sur 49 |
| Job keycloak | échec du démarrage du conteneur sous charge (WSL à 16 de charge) | `./mvnw -B clean verify` 32 sur 32 (deux fois) |
| `k8s` | `docker/postgres/*.sql` en CRLF dans la copie de travail de ce poste, alors que `.gitattributes` impose LF (le script compare avec `deploy/k8s/base/postgres/`) | artefact local ; vert sur une copie en LF |

Les autres jobs de `ci-local.sh` sont verts : detect-changes, audit, client Angular généré (`git diff` vide), builds web (production et développement), tests web, lint, couleurs, favicon, mobile (couleurs, client Kiota, Core 98 %+, architecture, format, APK Patient et Pro, trafic en clair), format de toutes les solutions, tests unitaires de toutes les solutions, intégration Staff, Appointment, Inventory, MedicalRecords, Compliance, Directory (62), Billing, E2E (40), gitleaks, semgrep. **Une coupure transitoire de WSL (`0x8007274c`) s'est produite sous la charge** de la passe complète ; la passe s'est poursuivie, sans `wsl --shutdown`. Le script ne réessaie pas : les rejeux ci-dessus sont isolés et séquentiels. Piège à retenir : sur ce poste, la passe complète en parallèle produit des courses de build et des délais dépassés ; un rejeu séquentiel par job est le bon diagnostic.

### Seuils de couverture (cliquet, D16)

Mesures de `ci-local.sh` : Patient 90,8 % (seuil 88 relevé à **90**), Compliance 90 % (88 relevé à **89**), Directory 78,2 % (77 inchangé), Staff 88,4 % (88), Notification 88,7 % (83), MedicalRecords 92,2 % (90), Billing 90 % (89), Inventory 89,5 % (88), Gateway 89,2 % (88), Appointment 93,8 % (93), Shared 70 % (60) : seuils des services non touchés laissés tels quels.

### Décision de l'utilisateur du 18/12/2026 : tout renommer

`KEYCLOAK_ADMIN` et `KEYCLOAK_ADMIN_PASSWORD` n'existent plus : `KC_BOOTSTRAP_ADMIN_USERNAME` et `KC_BOOTSTRAP_ADMIN_PASSWORD` partout, sans conversion (voir « Autres points de D14 » : ce choix remplace la conservation des anciens noms d'entrée). `git grep KEYCLOAK_ADMIN` ne trouve plus que l'explication de migration du runbook et les notes des itérations passées.

### Rejets et reports

Task 13 Steps 2 et 3 (campagne sur le cluster k3s, amorçage de Flux, CT-13-026 partie 1, CT-14-023, clôture des itérations 13 et 14) : **reportés par l'utilisateur** ; pas-à-pas dans `docs/RUNBOOKS.md` (Keycloak 26, Flux) et dans le cahier (`docs/realisation/recette/iteration-14.md`). Rien n'a été exécuté sur le cluster.

## Revue de fin 1 (18/12/2026) : correction de REV-14-001 à REV-14-010

Les dix constats (4 majeurs, 6 mineurs) de `docs/realisation/revues/iteration-14-fin-revue-1.md` sont **tous fondés** et corrigés sur décision de l'utilisateur ; le détail (test rouge, constat d'échec, test vert, commit proposé) est dans la section « Correction » de chaque constat. Aucun test existant supprimé ; modifications de tests existantes, justifiées :

- `Given_NewCatalogue_When_Handled_Then_OnlyAddedOrRemovedEstablishmentsAreRecalculated` (REV-14-002) : configure la nouvelle lecture de l'état projeté (égal à l'ancien catalogue) ; mêmes assertions. Le constructeur de `SearchProjectionConsumerTests` configure cette lecture à vide par défaut (doublure Moq).
- `Given_PublishedProfessional_When_Adding_Then_TheFavoriteIsStoredUnderThePatientContext` (REV-14-005) : l'assertion `UnitOfWork.Saves == 1` est retirée, la validation étant faite par `AddWithinLimitAsync` dans sa transaction ; la persistance est prouvée par les tests d'intégration de `FavoritesApiTests` (inchangés, verts). Le handler ne reçoit plus `IUnitOfWork`.
- Appels de `PublicAct.Apply` des tests du domaine : nouveau paramètre `professionalId` (REV-14-001).

### Décisions de l'utilisateur

- REV-14-003 : proposition validée (commande `republish-directory` de Staff, option `--republish` de `rebuild-search`, runbook avec `kubectl exec`, aucun manifeste ni contrat modifié), avec la condition de prouver l'absence d'effet de bord dans Appointment. Constat : **Appointment ne consomme pas `staff.act-changed`** (aucun handler, aucune souscription) ; preuve par `ActRepublicationNoSideEffectTests`. Sur décision de l'utilisateur, le catalogue porte « Appointment (durées : prévu, non réalisé, itération 15, agenda) » ; aucune autre modification de ce contrat que cette ligne et la phrase de la fiche `staff.professional-profile-changed` (REV-14-010). Le commentaire XML de `ActChangedIntegrationEvent` (« consommé par Directory et Appointment », code partagé) n'est pas modifié ici.

### Réalisé

- **REV-14-001** : `PublicAct.Apply` applique le praticien. L'établissement d'un acte ne change jamais dans Staff (`Act.Update` n'a pas ce paramètre) : vérifié, non appliqué.
- **REV-14-002** : le recalcul compare le catalogue reçu aux lignes de recherche qui portent `AcceptsCmu` (`ISearchProjectionRepository.GetEstablishmentsAcceptingCmuAsync`) ; un établissement conventionné non publié est recalculé à chaque import (sans effet, coût négligeable).
- **REV-14-003** : Staff `republish-directory` (`RepublishDirectoryCommandHandler` : professionnels puis, par établissement ayant des liens d'appartenance, les actes sous contexte d'établissement ; construction des événements partagée avec `UpdateMyProfessionalProfile` par `ProfessionalEvents`) ; Directory `rebuild-search --republish` (`ISearchProjector.RepublishListingsAsync` : un `directory.listing-changed` par cible publiée, et par établissement ou praticien connu non publié). Runbook : « Amorçage d'un environnement existant ». DAT : écarts 10 et 11.
- **REV-14-004** : étape 13 du parcours du Dr Kouassi (`PlatformJourneyE2ETests`), CT-14-019 mis à jour.
- **REV-14-005** : `IFavoriteRepository.AddWithinLimitAsync` (transaction, stratégie d'exécution, `SELECT … FOR UPDATE` sur la ligne du patient sous la RLS de `app.patient_id`, contrôle du doublon et de la limite, interception de l'unicité).
- **REV-14-006** : colonnes exactes des cinq projections publiques figées ; essai de mutation (`Contact` ajouté à `SearchEntry`) : le test échoue, essai annulé.
- **REV-14-007** : une requête `searchDirectory` par page (50, au plus 5 pages, 30 noms au plus) au lieu d'un appel par établissement ; erreur de recherche sans effet sur l'affichage du catalogue.
- **REV-14-008** : tests de contrôleurs qui vérifient les arguments transmis et les réponses ; mutations d'essai (arguments échangés dans `Search`, motif de suspension remplacé) : deux tests échouent, mutations annulées.
- **REV-14-009** : `PatientShareRate` nullable, refus `compliance.invalid_coverage_catalog` avant toute écriture.
- **REV-14-010** : trace mise à jour (statut, matrice, fiche d'événement, `CLAUDE.md` limité au nom des tables, DAT).

### Rouges constatés (WSL, ancien code compilé dans une copie neuve)

| Constat | Test d'intégration | Échec observé sur l'ancien code |
| --- | --- | --- |
| REV-14-001 | `Given_ActReassignedToAnotherPractitioner_When_ActChangedIsConsumed_Then_TheActMovesAndBothRowsAreRecalculated` | `items … should not contain "Yao Kouassi"` |
| REV-14-003 | `Given_ExactProjection_When_RebuildingWithRepublish_Then_EveryPublishedTargetEmitsListingChanged` | `CountAsync(Listing) should be before + 6 but was before` |
| REV-14-005 (limite) | `Given_FortyNineFavorites_When_EightAddsRunConcurrently_Then_OnlyOneIsAddedAndTheLimitHolds` | nombre de `201` différent de 1 |
| REV-14-005 (doublon) | `Given_TheSameTarget_When_EightAddsRunConcurrently_…` | **resté vert** sur l'ancien code : la course n'est pas reproduite par ce test ; défaut fondé par lecture du code, non prouvé par un rouge |

Piège rencontré : `rsync -a` préserve les dates de modification ; après avoir restauré le code final sur la copie, MSBuild a réutilisé les binaires de l'ancien code (premier « vert » en échec sur l'ancien comportement). Les trois fichiers restaurés ont été touchés avant le vrai passage vert.

### Validations

- Hors Docker (Windows) : `dotnet test … --filter "Category!=Integration"` verts pour Directory (101, 99, 32, 36, 17), Patient (43, 155, 93, 21, 51), Compliance (58, 62, 14, 11, 19), Staff (94, 165, 66, 15, 56), Appointment (architecture 13, API 27) et Gateway (82) ; `dotnet format --verify-no-changes` propre pour Directory, Patient, Compliance, Staff, Appointment et E2E ; `ng test patient-web --coverage` 343 verts, branches 100 % ; `ng lint` et `ng build patient-web` sans erreur. Aucun changement de contrat : clients générés inchangés (non régénérés).
- Couverture de Directory mesurée à 77,4 % (seuil 77 ; 78,2 % avant : `RepublishListingsAsync` n'est couvert que par l'intégration).
- Intégration (WSL, code final) : Directory 64, Patient 92, Compliance 33, Staff 45 verts.
### Passe WSL sur la pile complète (`hs-it`, 18/12/2026)

- **E2E complet** (`E2E__AuthMode=Keycloak`, hors `Seed`) : 42 tests, 40 réussis, 2 ignorés (`Seed`), 0 échec ; `PlatformJourneyE2ETests.Given_NewProfessional_When_RunningJourney32_Then_TheEstablishmentIsPublished` vert, étape 13 (CT-14-019) comprise.
- **Contrôle négatif CT-14-019** : souscription `patient.directory.listing-changed` retirée dans la **copie WSL seulement** (`~/hs-it`), image `patient-api` reconstruite : le parcours échoue (`System.TimeoutException : 'favorite added once the listing reached Patient' did not happen within 60 s`). Copie puis resynchronisée sur le code final (souscription présente), `patient-api` et `directory-api` reconstruits, `/health` 200.
- **Option `--republish`** : `Healthy.Directory.Api/Program.cs` ne la lisait pas (le runbook n'aurait rien fait) ; corrigé (`new RebuildSearchCommand(Republish: args.Contains("--republish"))`), build et `dotnet format` verts. Pas de test automatisé du point d'entrée (CLI) : constaté par exécution sous WSL.
- **Runbook de republication joué** (`docker exec`, sans effacer de projection) : `republish-directory` → « 37 professional(s) and 37 act(s) queued » ; `rebuild-search --republish` → « 25 establishment(s) rebuilt » ; ensuite `directory_listings` de Patient compte 62 lignes pour 58 cibles publiées en recherche (les 4 autres : cibles non publiées), la recherche anonyme répond. Limite : le cas « projection vide puis remplie » n'est prouvé que par le test d'intégration (rouge/vert ci-dessus), pas rejoué sur la pile.
- **Seed** : **échec** (`400 staff.practitioner_requires_verification` à l'invitation du praticien 12, déjà suspendu). La base de la pile contenait un jeu de recette posé à 08:52 par un passage précédent ; la pile ayant été recréée (`down` sans volumes), Keycloak a perdu ses utilisateurs et la base a gardé les siens : le rejeu a recréé des professionnels (11 e-mails en double dans `Professionals`, doublons visibles dans la recherche, par exemple « Awa Coulibaly » deux fois). Le Seed n'est donc pas rejouable après suspension du praticien 12 sur une base dont Keycloak a été réinitialisé. Hors périmètre de la revue, non corrigé ; **remise à zéro recommandée avant la recette** (`docker compose -p hs-it … down -v` puis reconstruction et Seed), non faite sans accord car elle efface les volumes.
- Dette signalée : le consommateur Staff de `MembershipChangedIntegrationEvent` journalise des `404` Keycloak (utilisateurs absents après la réinitialisation de Keycloak) ; effet de la même cause.

## Jeu de données de recette : deux défauts corrigés (18/12/2026)

### Constats et causes

1. **Test dépendant du moment** : `Given_TheSeededDataset_When_Searching_...` s'arrêtait dès que deux praticiens apparaissaient, puis affirmait l'absence du suspendu (12) ; sur une pile neuve la suspension n'avait pas encore atteint la projection (cohérence à terme). L'assistant `EventuallyAsync` du premier test rendait aussi la main à l'échéance sans erreur explicite.
2. **Jeu non rejouable après réinitialisation de Keycloak** : `RecetteSeeder` décidait de l'existence d'un praticien **par Keycloak** (création du compte, `409` toléré) puis par `GET /professionals/me` avec le jeton du compte. Un compte Keycloak recréé porte un autre sujet : `GET /me` répondait `404` et le jeu créait un second profil (même e-mail, d'où 11 doublons dans `Professionals` et dans la recherche) ; le praticien 12, déjà suspendu côté ancien profil, échouait ensuite en `400 staff.practitioner_requires_verification` à l'invitation.

### Correctifs (dossier `Seed/` seulement)

- `SeedWait.UntilAsync` : attente bornée (90 s) de l'état final **complet**, `TimeoutException` nommant l'attendu et le dernier état observé ; horloge et attente injectables. Utilisée par les deux tests, par la reprise de la faute de frappe et par `EventuallyAsync` du générateur.
- `SeedAccountResolver` (port `ISeedAccountGateway`) : le jeu interroge d'abord Staff (`GET /api/v1/admin/professionals?q=<e-mail>`, `platform_admin`, correspondance exacte) puis Keycloak (administration, `view-users`). Profil absent : création du compte Keycloak ; profil unique et compte présent : rien ; profil sans compte Keycloak, ou doublons : arrêt avec un message qui renvoie à la remise à zéro du runbook, **sans rien créer**. Choix de l'arrêt plutôt que de la recréation du compte : l'API ne permet pas de rattacher un nouveau sujet Keycloak à un profil existant (aucune modification de service ni de contrat).
- Runbook : paragraphes « Attentes » et « État partiel et remise à zéro » de la section du jeu.

### Tests (sans Docker, doublures)

- Rouges constatés d'abord, sur assertion, avec le comportement fautif simulé (attente qui rend la main au premier état ; création inconditionnelle du compte Keycloak) : `SeedWaitTests` (2 sur 3 : l'état partiel est rendu comme final, aucune `TimeoutException`) et `SeedAccountResolverTests` (4 sur 5 : compte créé malgré un profil existant ou des doublons, pas d'arrêt).
- Verts après les correctifs : `SeedWaitTests` (3) et `SeedAccountResolverTests` (5) ; garde-fou `SeedFactAttributeTests` vert, 2 tests `Seed` ignorés par défaut. `dotnet build` et `dotnet format --verify-no-changes` OK.
- Incident de méthode : le filtre `Category!=Integration&Category!=Seed` demandé exécute aussi les E2E de la Gateway, qui visent `localhost:5160` par défaut ; un premier passage complet a donc touché la pile en cours de recette (lectures et jetons ; 46 verts, 2 échecs `GatewayResilienceE2ETests` car `docker` est absent de Windows, rien n'a été lancé). Les rejeux suivants ne visent que `FullyQualifiedName~Seed`.

### Validation réelle reportée après la recette

Contre une pile neuve (aucun volume), puis une 2e passe, puis une 3e après `docker compose stop keycloak` et suppression de son seul volume (doit s'arrêter avec le message de remise à zéro, sans doublon) ; sous WSL :

```bash
E2E__SeedEnabled=true E2E__AuthMode=Keycloak E2E__GatewayBaseUrl=http://localhost:5160 \
E2E__KeycloakBaseUrl=http://localhost:8080 E2E__KeycloakTokenUrl=http://localhost:8080/realms/professionals/protocol/openid-connect/token \
E2E__MailpitBaseUrl=http://localhost:8025 \
  dotnet test Healthy.E2E/Healthy.E2E.slnx --filter "Category=Seed"
```

## Mise en place de la recette sur k3s (18/12/2026)

### Remise à zéro des données (décision de l'utilisateur)

Keycloak 26.8.3 ne démarrait pas sur la base H2 du volume `keycloak-data`, créée par Keycloak 25 (« Wrong user name or password », redémarrages en boucle). Sur décision de l'utilisateur, **remise à zéro complète** : tous les déploiements ramenés à zéro, suppression des volumes `data-postgres-0`, `data-rabbitmq-0`, `keycloak-data` et `minio-data` et du Job `migrations`, puis redéploiement (`deploy-local-images.sh --restart`). Smoke test : **SMOKE: OK**. Cette montée de version sur un volume existant reste à documenter dans les runbooks (suite à donner).

### Jeu de recette par un client temporaire (décision de l'utilisateur)

Les realms de recette ne contiennent pas le client `healthy-e2e` (retiré volontairement par `build-recette-realms.py`), alors que les tests `Seed` obtiennent leurs jetons par *password grant* de ce client. Sur décision de l'utilisateur, solution ponctuelle :

1. ajout de `healthy-e2e` (définition reprise de `docker/keycloak/realm-professionals.json`) au realm `professionals` de la recette, par l'API d'administration de Keycloak (compte d'amorçage, secrets lus sans affichage) ;
2. exécution des tests `Seed` avec les comptes `recette-admin` (fixture et administrateur de plateforme) et `recette-verifier` ;
3. **suppression du client** (piège `EXIT`, donc même en cas d'échec : HTTP 204), puis **vérification de son absence** (« client healthy-e2e absent du realm de recette: OK »).

Une première exécution a échoué avant toute écriture (la fixture demandait par défaut le compte de développement `e2e-admin`, absent de la recette) ; le client a été supprimé et l'absence vérifiée, puis l'exécution a été relancée avec `E2E__KeycloakUsername=recette-admin`. Seconde exécution réussie (environ 3 min 30). Le client a été supprimé de nouveau, et son absence vérifiée.

Annuaire de la recette après le jeu : 11 praticiens et 6 établissements, dont 4 praticiens et 2 établissements acceptant la CMU ; aucun doublon ; le praticien suspendu est absent.

Suite à donner : une authentification durable des tests `Seed` sur la recette (flux navigateur, sans *password grant*), et la documentation des variables `E2E__KeycloakUsername` et `E2E__KeycloakPassword` dans les runbooks.

## Retour de recette : libellé du bouton carte (18/12/2026)

**Constat** (CT-14-001, 002, 003) : sur la page de recherche, le bouton de bascule vers la carte affichait la clé `directory.search.map` au lieu de « Carte » (fr) ou « Map » (en).

**Cause** : dans `fr.json` et `en.json`, `directory.search.map` est un **objet** (`aria`, `error`, `disabled`, `noPosition`, `empty`, `previewOpen`, `previewClose`) ; il ne peut pas porter en plus un texte. Transloco ne trouvait aucune traduction et affichait la clé. Les tests Vitest ne vérifiaient pas le libellé du bouton, d'où l'absence de détection.

**Correction** : clé `directory.search.map.label` ajoutée aux deux fichiers (« Carte » / « Map ») et utilisée par `search.component.html`. Aucun changement de contrat ni de comportement.

**Suite donnée** : test de non-régression `Given_TheMapViewIsOffered_When_Rendered_Then_TheButtonShowsItsTranslatedLabelNotItsKey` ajouté ; cas rejoué et vérifié en recette le 18/12/2026 (REV-14-014). Reste à faire, hors itération : rechercher d'autres clés utilisées à la fois comme texte et comme préfixe d'un groupe.

## Retour de recette : libellés des filtres illisibles après rechargement (18/12/2026)

**Constat** : après un rechargement (F5) de `/search`, dans la zone « Filtres », le libellé de chaque liste déroulante (Spécialité, Commune, Sexe du praticien, Type de consultation) chevauche la valeur affichée (« Toutes les spécialités », « Indifférent »). Le tri n'est pas touché.

**Cause** : un `<select matNativeControl>` ne fait flotter son libellé que si la valeur est non vide ou si la première option a un texte (`MatInput.shouldLabelFloat`). Au rechargement, la première option (`value=""`, texte traduit) est encore vide au premier rendu, faute de traductions chargées. Ensuite, `mat-form-field` (OnPush) n'est pas averti quand le texte de l'option change. En navigation interne, les traductions sont déjà chargées, d'où l'absence du défaut. Le tri n'est pas touché, car sa valeur n'est jamais vide.

**Correction** : `floatLabel="always"` sur les six champs à sélection native de `search.component.html` (rendu identique à l'état attendu). Test : `Given_NativeSelectFilters_When_Rendered_Then_TheirLabelsAlwaysFloat`, rouge puis vert.

**Suite à donner** : d'autres écrans ont le même motif (`select matNativeControl` dont la première option est traduite et vide de valeur) : backoffice (référentiels, personnel, suspensions), patient-web (proches, inscription, profil, couverture), pro-portal (établissement, actes, profil). À vérifier écran par écran, hors du périmètre de ce retour.

## Retour de recette : cartes des fiches (18/12/2026)

**Constat** (CT-14-008, 009) : sur les fiches praticien et établissement, la carte de chaque site reste grise avec « La carte n’a pas pu être chargée. » ; le cadre de la carte et ce message débordent de la fiche et chevauchent la section suivante (« Moyens de paiement »).

**Cause de l'échec de chargement (ANO-14-03)** : Leaflet 1.9 est un module UMD (CommonJS). Dans le bundle de production, le chunk chargé par `import('leaflet')` n'exporte que `default` (constaté dans l'image déployée) ; `leaflet.map` est donc `undefined` et `MapComponent.start` passe en erreur. Les tests remplacent `LeafletLoader`, le défaut n'était visible qu'en production. Touche toutes les cartes (recherche, fiches, portail pro).

**Correction** : `leafletFrom` (`projects/shared/map/leaflet-loader.ts`) prend l'export `default` quand il porte l'API, sinon le module tel quel ; test `leaflet-loader.spec.ts`, rouge puis vert.

**Cause du débordement (ANO-14-04)** : `site-card` fixait la hauteur de l'hôte de la carte à 16rem, alors que le canevas partagé a une hauteur minimale de 20rem. **Correction** : hauteur fixe retirée (la carte prend 20rem dans la fiche).

**« Aucun créneau »** : conforme à D1, la fiche praticien n'affiche aucun créneau ; elle affiche le message `directory.professional.noSlots` (« La prise de rendez-vous arrive bientôt… ») sous les actes. Aucune modification.

**Vérification (21/12/2026)** : CT-14-008 et CT-14-009 rejoués sur l'image `patient-web` de `c02fe15` : OK ; ANO-14-03 et ANO-14-04 vérifiées.

## Retour de recette : format du fichier du catalogue CMU (21/12/2026)

**Constat** (CT-14-014, 015, ANO-14-05) : l'écran « Catalogue CMU » du back-office demande un fichier JSON sans dire lequel ; l'administrateur ne connaît le format qu'en cas de refus (`coverageCatalog.errors.invalidShape` ou `compliance.invalid_coverage_catalog`), sans le détail des règles.

**Évolution** : panneau repliable « Format attendu du fichier » sous le bouton de dépôt (élément natif `details`, accessible au clavier, sans dépendance) : un champ par ligne, avec sa règle (celles du schéma `CoverageCatalogImport` et de `CoverageCatalogVersion.Import` : source de 200 caractères au plus, date non future, au moins une prestation à code unique, part de 0 à 1, UUID sans doublon), puis un exemple. L'exemple est la constante `CATALOG_FILE_EXAMPLE` de `coverage-catalog-file.ts` ; deux tests vérifient qu'il est accepté par `parseCatalogFile` et que le panneau nomme tous les champs, traduits (fr, en). Tests rouges puis verts. Aucun changement de contrat ni de serveur.

**Étape 1 de CT-14-014 non rejouable (décision du 21/12/2026)** : le message « référentiel absent » n'est observable qu'avant le premier import ; le jeu de données D13 a importé le catalogue le 18/12 sur la recette. Plutôt que de vider les tables du catalogue de Compliance (perte des versions de la recette), l'étape est déclarée non rejouable et reste prouvée par les tests automatisés (Compliance, web patient, mobile), cités dans le cahier.

**« Importé par » (décision de l'utilisateur du 21/12/2026)** : l'historique garde l'identifiant de l'administrateur, pas son nom ; la règle du contrat (`importedBy`, « jamais un nom ni un e-mail », 17/12/2026) est maintenue. L'ajout d'un champ `importedByName` renseigné depuis le jeton à l'import a été proposé et écarté.

**Limite** : le back-office n'offre pas de liste des établissements avec leur identifiant ; l'administrateur doit obtenir les UUID par ailleurs (fiche publique `/establishments/{id}`, recherche de l'annuaire). Hors du périmètre de ce retour.

## Recette mobile sur téléphone branché en USB (21/12/2026, ANO-14-07)

**Constat** : l'utilisateur préfère jouer les volets mobiles sur un téléphone plutôt que sur l'émulateur. En Debug, les adresses par défaut de l'application (Gateway, Keycloak, web patient) étaient figées sur `10.0.2.2`, l'hôte de l'émulateur, et le trafic en clair n'était admis que vers cet hôte : un téléphone ne pouvait joindre aucune pile.

**Décision de l'utilisateur (21/12/2026)** : téléphone en USB contre la **pile Compose locale**, par `adb reverse` (option écartée : téléphone en Wi-Fi vers k3s, qui demandait une résolution DNS de `*.recette.seneya.local` sur le téléphone, l'exposition de l'Ingress de WSL sur le réseau, la confiance dans l'autorité de recette et une compilation dédiée).

**Réalisation** : constante `DevelopmentHost` (Healthy.Mobile.Core), `10.0.2.2` par défaut, `localhost` avec `-p:HealthyDevHost=localhost` (symbole `HEALTHY_DEV_HOST_LOCALHOST` défini en Debug seulement ; toute autre valeur fait échouer la compilation) ; les trois adresses par défaut de Debug en dérivent. `network_security_config.xml` (Debug seulement) admet aussi `localhost`, sans sous-domaine ni `base-config`. Release inchangé : ni le fichier ni la référence dans l'APK (job `mobile`, `aapt2`). Tests rouges puis verts : `DevelopmentHostTests` (hôte par défaut, adresses dérivées) ; le test d'architecture de la configuration réseau attend désormais `10.0.2.2` **et** `localhost`, et vérifie en plus `includeSubdomains="false"` sur chaque domaine (test adapté, non affaibli : la liste reste fermée). Procédure : prérequis 9 du cahier de recette, README de Healthy.Mobile.

## Retour de recette mobile : hauteur du panneau de recherche (21/12/2026, ANO-14-08)

**Constat** : sur téléphone, le panneau de recherche (champ, boutons, filtres, données réduites, bascule) ne prend pas toute la hauteur de l'écran ; il faut le faire défiler pour en voir le bas.

**Cause** : `SearchPage.xaml` plaçait le panneau dans un `ScrollView` plafonné à 320 (`MaximumHeightRequest`), et réservait le reste de l'écran à la liste des résultats, même vide.

**Correction** : en vue **liste**, le panneau est l'**en-tête** (`CollectionView.Header`) de la liste : la page défile d'un seul tenant, panneau puis résultats, sans défilement imbriqué. En vue **carte**, la carte a besoin d'une hauteur propre (un défilement autour d'elle gênerait ses gestes) : le même panneau est déplacé par le code-behind (`PlaceSearchPanel`, sur le changement de `ShowMap`) dans un hôte défilant au-dessus de la carte, plafonné comme avant. Une seule instance du panneau : les liaisons et les choix de filtres sont conservés d'une vue à l'autre. Tests `SearchPageLayoutTests` (lecture du XAML : panneau en en-tête de la liste, aucune hauteur imposée sur lui ni ses ancêtres), rouges puis verts.

## Retour de recette mobile : rangées de boutons coupées (21/12/2026, ANO-14-09)

**Constat** : sur téléphone, sous le champ de recherche, seuls « Rechercher » et « Autour de moi » sont entièrement visibles ; « Filtres » est coupé par le bord de l'écran.

**Cause** : les rangées de boutons sont des `HorizontalStackLayout`, qui ne passent jamais à la ligne. Même défaut, selon la largeur de l'écran et la taille des caractères, pour « Liste / Carte / Couverture CMU » (recherche) et « Favori / Partager » (fiches praticien et établissement).

**Correction** : les quatre rangées de plusieurs boutons deviennent des `FlexLayout` avec `Wrap="Wrap"` (marge de 8 à droite et en bas de chaque bouton, à la place de l'espacement). Règle `ButtonRowLayoutTests` sur tout le XAML mobile : aucun `HorizontalStackLayout` ne porte deux boutons ou plus, et un `FlexLayout` qui en porte passe à la ligne ; rouge sur les quatre rangées, puis verte.

## Retour de recette mobile : arrêt à l'ouverture d'une fiche (21/12/2026, ANO-14-10)

**Constat** (bloquant) : un clic sur un praticien des résultats arrête l'application. Journal Android : `System.Reflection.AmbiguousMatchException: Ambiguous match found for 'Healthy.Mobile.Patient.Pages.ProfessionalPage System.String Id'`, levée par `ShellContent.ApplyQueryAttributes`.

**Cause** : `ProfessionalPage` et `EstablishmentPage` recevaient le paramètre de navigation `id` dans une propriété `string? Id`, qui masque `Element.Id` (`Guid`) de MAUI. Shell affecte la cible de `[QueryProperty]` par réflexion sur son nom et trouve deux propriétés `Id`. Aucun test n'ouvrait une fiche par la navigation Shell (les ViewModels sont testés seuls) ; le défaut n'apparaît qu'à l'exécution.

**Correction** : propriété renommée `ProfileId` sur les deux fiches, clé de navigation `id` inchangée (recherche, favoris, praticiens d'un établissement, liens partagés). Règle `QueryPropertyTests` : aucune cible de `[QueryProperty]` ne porte le nom d'un membre public hérité de `ContentPage` (`Id`, `Title`, `Parent`, `BindingContext`…) ; rouge sur les deux fiches, puis verte.

## Retour de recette mobile : arrêt à l'affichage d'une carte (21/12/2026, ANO-14-11)

**Constat** (bloquant) : une fois ANO-14-10 corrigée, l'ouverture d'une fiche arrête toujours l'application, plus loin : `Microsoft.Maui.Platform.HandlerNotFoundException: Unable to find a IElementHandler corresponding to SkiaSharp.Views.Maui.Controls.SKGLView`.

**Cause** : le contrôle Mapsui (`DirectoryMapView`, fiches et vue carte de la recherche) dessine dans une surface SkiaSharp dont le gestionnaire MAUI n'est enregistré que par `UseSkiaSharp()` ; `MauiProgram` de l'application Patient ne l'appelait pas. Aucune carte n'avait été affichée sur un appareil avant cette recette (le volet mobile de CT-14-025 était à jouer ; ANO-14-10 masquait le défaut sur les fiches).

**Correction** : `.UseSkiaSharp()` dans `MauiProgram`. Règle `MapHostingTests` : toute application qui référence `Mapsui.Maui` appelle `UseSkiaSharp()` ; rouge, puis verte.

## Retour de recette mobile : arrêt à la bascule Liste / Carte (21/12/2026, ANO-14-12)

**Constat** (bloquant, CT-14-025) : un clic sur « Carte » arrête l'application. Journal Android : `java.lang.IllegalStateException: The specified child already has a parent`, dans `ScrollViewHandler.InsertInsetView`.

**Cause** : régression introduite par la correction d'ANO-14-08. En vue carte, le code-behind déplaçait le panneau de recherche de l'en-tête de la liste vers un `ScrollView` au-dessus de la carte ; retirer l'en-tête d'une `CollectionView` ne détache pas tout de suite la vue native, que le `ScrollView` tentait d'ajouter à son tour. Les tests d'ANO-14-08 lisaient le XAML et ne pouvaient pas voir ce défaut d'exécution.

**Correction** : le panneau ne change plus jamais de parent ; il reste l'en-tête de la liste dans les deux vues. Le code-behind (`ApplyViewMode`) ne règle plus que la source des résultats (vide en vue carte) et la hauteur des lignes de la grille : vue liste, la liste prend tout l'écran et la ligne de la carte est nulle ; vue carte, la liste garde un tiers (le panneau y défile) et la carte deux tiers. L'hôte `MapPanelHost` est supprimé. `SearchPageLayoutTests` vérifie en plus que le code-behind n'affecte ni `Header` ni `Content` et que la liste reste visible dans les deux vues ; rouge, puis vert. Le comportement d'ANO-14-08 en vue liste (vérifié sur le téléphone) est inchangé.

## Retour de recette mobile : bouton de vue active et panneau sans défilement en vue carte (21/12/2026, ANO-14-13)

**Constat** (CT-14-025, mobile) : les boutons « Liste » et « Carte » ont la même apparence, alors que le web marque la vue active depuis ANO-14-06 ; en vue carte, une partie du panneau de recherche est dans une zone qui défile, ce qui gêne la saisie.

**Cause** : les deux boutons portaient le style secondaire en dur ; la correction d'ANO-14-12 fixait la liste (dont le panneau est l'en-tête) au tiers de l'écran, plus petit que le panneau.

**Correction** : comme sur le web, le bouton de la vue active prend le style principal (rempli) et l'autre le style secondaire ; aucun n'est désactivé, pour la même raison qu'au web ; l'indication sémantique « Vue affichée » (`search.view.active`) signale la vue active aux lecteurs d'écran. En vue carte, la ligne de la liste prend la hauteur mesurée du panneau, plafonnée à 60 % de l'espace disponible pour garder une carte utilisable (`SearchMapLayout.PanelHeight`, Core, testé) ; la carte prend le reste. Sur un petit écran où le panneau dépasse ce plafond, il défile encore : c'est un choix assumé, la carte restant prioritaire en vue carte. Le panneau ne change toujours pas de parent (ANO-14-12). Tests `SearchMapLayoutTests` (nouveau) et `SearchPageLayoutTests` complété, rouges puis verts.

**Second essai** (même jour) : sur le téléphone de test (écran d'environ 870 unités), le panneau complet dépasse encore 60 % de la hauteur et défile. Plutôt que de réduire la carte, le panneau est **allégé en vue carte** : le titre (déjà affiché par la barre de navigation), l'interrupteur « données réduites » (qui désactive la carte) et le bouton « Couverture CMU » ne sont affichés qu'en vue liste. La règle de hauteur devient : hauteur naturelle du panneau tant que la carte garde au moins `MinMapHeight` (240 unités) ; au-delà (filtres ouverts), le panneau défile ; sur un écran trop bas (paysage), panneau et carte se partagent la hauteur. Tests `SearchMapLayoutTests` réécrits et `SearchPageLayoutTests` complété (éléments masqués en vue carte), rouges puis verts.

**Complément** (revue de fin 2, REV-14-011) : la hauteur du panneau est aussi recalculée quand le bandeau de message change de taille ; sans cela, un message affiché en vue carte faisait passer la carte sous `MinMapHeight`.

## Retour de recette : bascule Liste / Carte de la recherche (21/12/2026)

**Constat** (CT-14-025, ANO-14-06) : les boutons « Liste » et « Carte » de la recherche du web patient ont la même apparence (contour) ; rien n'indique visuellement la vue affichée.

**Cause** : la vue active n'était signalée que par `aria-pressed`, lu par les lecteurs d'écran mais sans rendu.

**Correction** : le bouton de la vue active est **rempli**, l'autre en **contour** (`[matButton]` lié à la vue) ; `aria-pressed` est conservé. Le bouton actif n'est pas désactivé : un bouton désactivé paraîtrait indisponible (contraste réduit) et sortirait de l'ordre de tabulation ; un clic sur la vue active ne change rien. Tests `Given_TheListView…` et `Given_TheMapView…_Then_OnlyThe…ButtonIsMarkedAsTheActiveView`, rouges puis verts.

## Revue de fin 2 (21/12/2026) : correction de REV-14-011 à REV-14-015

Les cinq constats mineurs de `docs/realisation/revues/iteration-14-fin-revue-2.md` (retours de recette, `3552788..da960f4`) sont **tous fondés** et corrigés sur décision de l'utilisateur. Aucun test supprimé ; une assertion renommée et renforcée (REV-14-012).

### Réalisé

- **REV-14-011** : `Banner.SizeChanged` déclenche `ApplyRowHeights` (`SearchPage.xaml.cs`). Test : `SearchPageLayoutTests.Given_SearchPage_When_SwitchingViews_Then_TheCodeBehindAppliesTheCoreRulesForButtonsAndRowHeights` exige les trois abonnements (panneau, page, bandeau) ; rouge (« should contain »), puis vert.
- **REV-14-012** :
  - résumé de `SearchPageLayoutTests` corrigé (le panneau reste l'en-tête dans les deux vues) ;
  - décision « vue active » déplacée en Core : `SearchViewButtons.IsActive(SearchViewKind, bool showMap)`, appelée par `ApplyViewMode` ; tests `SearchViewButtonsTests` (vue liste, vue carte), rouges (CS0103) puis verts ;
  - le test d'architecture `…_TheActiveViewButtonIsMarkedAndThePanelIsSizedWithoutScrolling` est renommé `…_TheCodeBehindAppliesTheCoreRulesForButtonsAndRowHeights` : il prouve le raccordement à la règle de Core, pas le rendu ;
  - `MapHostingTests` ignore les lignes en commentaire ; `QueryPropertyTests` reconnaît aussi la chaîne littérale (`[QueryProperty("Id", …)]`) ;
  - contrôles négatifs, annulés ensuite (fichiers restaurés à l'octet près) : `// .UseSkiaSharp()` dans `MauiProgram.cs` fait échouer `MapHostingTests` (« uses Mapsui but does not call UseSkiaSharp() ») ; `[QueryProperty("Id", "other")]` sur `ProfessionalPage` fait échouer `QueryPropertyTests`.
- **REV-14-013** : `patient-web/public/i18n/fr.json` et `en.json` remis en CRLF, comme les autres fichiers de traduction ; par rapport à `3552788`, une seule ligne ajoutée par fichier. Avec `core.autocrlf=true`, l'index ne garde le CRLF que si les fichiers sont ajoutés par `git -c core.autocrlf=false add`.
- **REV-14-014** : en-tête du cahier (campagne jouée les 18 et 21/12/2026, CT-14-023 et CT-14-024 après la fusion) ; versions testées : `8cf2b65` pour CT-14-025 web, `1f86e02` pour CT-14-022 et CT-14-020 web, `3b48628` puis `28fc63e` pour les volets mobiles ; matrice US-020 c1 à c3 « OK (web, 18/12/2026) » ; « suite donnée » d'ANO-14-01 ; `docs/realisation/README.md` et `CLAUDE.md` (hôte `localhost` en Debug).
- **REV-14-015** : `const isRecord = (value` ; contenu de `<CollectionView.Header>` réindenté d'un niveau (`git diff -w` vide).

### Vérifications

- `dotnet test Healthy.Mobile/tests/Healthy.Mobile.Core.Tests` : 347 sur 347 ; `dotnet test Healthy.Mobile/tests/Healthy.Mobile.ArchitectureTests` : 31 sur 31 ; `dotnet format Healthy.Mobile/Healthy.Mobile.slnx --verify-no-changes` : sortie 0.
- Web : `npx ng lint` sans erreur (4 projets) ; `npx ng test patient-web` : 347 sur 347 ; `npx ng test backoffice` : 353 sur 353.
- Non rejoué sur le téléphone : REV-14-011 (message du bandeau en vue carte) ; le comportement de la bascule est inchangé par REV-14-012.

## CI locale avant la PR (21/12/2026) : couverture de Patient sous le seuil

**Constat** : `ci-local.sh` mesure la couverture unitaire de Patient à 89,5 %, sous le seuil de 90 % fixé le 18/12 (`3b60444`). Le correctif de REV-14-005 (`786fd02`, ajout sous verrou de ligne) a ensuite ajouté au `FavoriteRepository` 58 lignes de SQL que seuls les tests d'intégration (PostgreSQL) exercent.

**Correction** : le seuil n'est pas baissé (cliquet). Six tests unitaires sur des règles non couvertes :
- `ProfileAndDependentsTests` : le seul représentant légal d'un mineur ne peut pas se déclarer aidant (`patient.last_legal_representative`, rien n'est publié) ; avec un autre représentant légal, le changement est publié (`legalRepresentative`) ; date de naissance future refusée ;
- `PatientAccountTests` : sujet d'identité absent, prénom ou nom vides et date de naissance future refusés à l'inscription, à la création d'une personne à charge et à la mise à jour ; nouveau téléphone invalide refusé, ancien numéro conservé.

Couverture mesurée comme la CI (`reportgenerator`, mêmes filtres) : **90,1 %** (2 415 lignes sur 2 680). La marge est faible : toute évolution de l'infrastructure de Patient devra apporter ses tests unitaires.

**Bilan de la CI locale** (`ci-local.sh` sur `4b8e919`, puis rejeux) : tout est vert.
- Backend : tests et seuils de couverture de toutes les solutions (Patient à 90,1 % après les tests ci-dessus) ; `dotnet format` ; audit NuGet et npm.
- Intégration (WSL) : 10 solutions, 501 tests. Notification a d'abord eu 1 échec sur 49 (`SmsConsumersTests`, 404 de l'API de gestion de RabbitMQ sous charge), puis 49 sur 49 au rejeu seul.
- Pile complète et E2E : 48 réussis, 2 ignorés ; Keycloak (`mvnw verify`), gitleaks, semgrep OK.
- `k8s` : échec de la copie locale, pas du dépôt. Les trois scripts de `docker/postgres` étaient en CRLF sur le disque Windows alors que l'index et `.gitattributes` les veulent en LF ; la comparaison octet par octet avec `deploy/k8s/base/postgres` échouait. Réécrits en LF (empreinte Git inchangée), le contrôle passe.
- Web : builds, lint, couleurs, favicon OK. `backoffice`, `patient-web` et `pro-portal` ont d'abord eu 6 dépassements du délai de 5 s sous la charge de la passe WSL ; rejoués seuls, 353, 347 et 312 tests réussis.
- Mobile : couleurs, client généré, Core, couverture, architecture, format, APK Patient et Pro, trafic en clair absent de l'APK Release : OK.

## Après la fusion (21/12/2026) : images bloquées par le scan Trivy (CT-14-023)

**Constat** : sur `develop`, après la fusion de la PR #74, le run `images` échoue sur les jobs `publish` des images .NET (constaté sur `compliance-api`, `directory-api`, `gateway`, `inventory-api`, `medicalrecords-api`). Trivy signale CVE-2026-150246 (HIGH, corrigée) sur les paquets `login` et `passwd` `1:4.13+dfsg1-4ubuntu3.2` de l'image de base Ubuntu 24.04.

**Cause** : la base `mcr.microsoft.com/dotnet/aspnet:10.0`, épinglée par digest (`70aed277…`, construite le 15/12), embarque les paquets vulnérables. Le correctif Ubuntu est arrivé après ; le code n'est pas en cause.

**Correction** (branche `fix/aspnet-base-image`) : nouveau digest `48d99854…` de `aspnet:10.0` (construit le 18/12, même runtime 10.0.16, `login` et `passwd` en `1:4.13+dfsg1-4ubuntu3.4`) dans les 11 Dockerfiles (10 services et `docker/migrations`). Pas de mise à jour de paquets par `apt-get` dans les Dockerfiles : la base reste la seule source des paquets système, épinglée par digest (D6). L'image SDK de l'étape de construction n'est pas publiée et ne change pas.

**Vérification** : `compliance-api` reconstruite sur la nouvelle base dans WSL, puis Trivy (même image épinglée et mêmes options que `images.yml` : `--severity CRITICAL,HIGH --ignore-unfixed --exit-code 1`) : 0 vulnérabilité, sortie 0. CT-14-023 reste à constater sur le run `images` de `develop` après la fusion du correctif.
