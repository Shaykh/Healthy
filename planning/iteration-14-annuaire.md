# Iteration 14 - Annuaire

**Goal:** Une patiente, connectée ou non, cherche un praticien ou un établissement par spécialité, par lieu ou autour d'elle, filtre les résultats, consulte les fiches (actes, tarifs, acompte, lieux, badge vérifié), obtient l'itinéraire, partage une fiche, gère ses favoris et consulte ce que couvre la CMU et où ; la plateforme passe ensuite à **Keycloak 26**, ce qui rend toutes les images publiables et permet de prouver le déploiement continu de la recette (clôture de l'itération 13).
**Architecture:** **Directory** tient la projection de recherche `search_entries` (DAT § 7, PostGIS, `unaccent`, `pg_trgm`), alimentée par les événements de Staff, de Compliance et d'Appointment, et sert les routes publiques (POL-100) ; **Patient** tient les favoris et une projection `directory_listings` (disponibilité et nom des fiches) ; **Compliance** tient le catalogue de couverture CMU, importé par l'exploitant ; la Gateway sert déjà les routes anonymes de l'annuaire. Keycloak 26.8.3 : image, realms, authenticator OTP SMS, fixtures et déploiements.
**Tech Stack:** .NET 10, ASP.NET Core, EF Core + Npgsql (NetTopologySuite), PostgreSQL 19 + PostGIS, RabbitMQ (outbox), Keycloak 25.0 puis **26.8.3** (authenticator OTP SMS en Java 21), xUnit, Shouldly, Moq, Testcontainers ; Angular 22.3, Angular Material, Vitest ; .NET MAUI 10 ; k3s, Kustomize, Flux CD ; GitHub Actions.
**Reference executable:** `Healthy.Directory/`, `Healthy.Patient/`, `Healthy.Compliance/`, `Healthy.Staff/` (un événement), `Healthy.Shared/`, `Healthy.Gateway/`, `Healthy.Keycloak/`, `Healthy.Web/projects/{shared,patient-web,pro-portal,backoffice}/`, `Healthy.Mobile/`, `Healthy.E2E/`, `docker/`, `deploy/k8s/`, `.github/workflows/` ; contrats : [`openapi.yaml`](../docs/api-reference/openapi.yaml) (tags Annuaire, Patients, Couverture, Administration) ; [catalogue](../docs/events/catalogue-evenements.md) § 6.2 ; [spécifications « Annuaire »](../docs/cadrage/HEALTHY-Specifications-Fonctionnelles-Annuaire.md) (US-020 à US-028, RG-020 à RG-029, § 4 écrans) ; [sécurité](../docs/cadrage/HEALTHY-Securite.md) § 4 (POL-100, POL-120, POL-192) ; [DAT](../docs/cadrage/HEALTHY-Architecture-Technique.md) § 3, 7 et 13 ; [guide de conception](../docs/cadrage/HEALTHY-Guide-Conception-Technique.md) A.1 à A.12, B.2, C ; [hypothèses](../docs/besoins/analyse-ecarts-et-hypotheses.md) H4 (sponsorisation) et CMU informative.

## Analyse de l'itération 13 et de l'existant

- **Itération 13 fusionnée** (PR #71, puis correctifs du scan des images #72 et #73), recette prononcée le 16/12/2026 sous **une seule réserve : CT-13-026 partie 1** (Flux amorcé, digests mis à jour sur `deploy/recette`, déploiement appliqué). Elle est **bloquée par Keycloak** : le cluster tire `ghcr.io/shaykh/healthy-keycloak`, que `publish (keycloak)` ne pousse pas tant que le scan Trivy de Keycloak 25.0.6 échoue (109 vulnérabilités, `keycloak-services` corrigé en 26.x seulement). Flux n'est pas encore amorcé (utilisateur, 17/12/2026). Essai de montée en 26.8.3 (16/12/2026, patch conservé hors dépôt) : fournisseur compilé et 45 tests unitaires verts, **23 tests d'intégration sur 32 en échec** pour trois causes identifiées (note de l'itération 13, « Scan des images »).
- **Directory** : établissements, sites (position `geography(Point,4326)` indexée GiST, point de repère, horaires en texte), paramètres, projection des appartenances `EstablishmentPractitioners` et des états `ProfessionalStates`, référentiels (`specialties`, `professions`, `communes`, `neighbourhoods` : **aucun quartier amorcé**) ; extensions `postgis`, `unaccent`, `pg_trgm` créées. RLS `establishment_isolation` sur les tables d'établissement ; rôle système limité à des vues en lecture seule (trois depuis RCT-12-20, `CLAUDE.md` en annonce deux : à corriger). **Aucune route publique** de recherche ni de fiche, aucune table de recherche ; Directory ne connaît **ni le nom des praticiens, ni leurs actes** (`staff.act-changed` et `staff.professional-registered` non consommés).
- **Staff** : `Act` (durée, tarif, acompte, `CmuCovered`, `OnlineBooking`), `Professional` (nom, genre, spécialités, bio) ; **aucun événement de modification du profil** (nom, genre, bio, spécialités après l'inscription).
- **Patient** : aucun favori (contrat prêt : `listMyFavorites`, `addFavorite`, `removeFavorite`, routées par `patients-v1`).
- **Compliance** : `getCoverageCatalog` non implémenté ni routé (`NotYetRouted`) ; **aucune opération d'import** du catalogue ni des établissements conventionnés.
- **Appointment** : ni créneaux ni `appointment.slots-changed` (itération 15) : la **prochaine disponibilité** (tri par défaut RG-021, filtre « disponible avant », créneaux de la fiche) n'a pas de source avant l'itération 15.
- **Gateway** : routes anonymes de l'annuaire déjà posées (`directory-search-v1`, fiches, référentiels) ; limitation de débit en place (politique par défaut).
- **Clients** : clients générés prêts (Angular et Kiota) ; **aucun écran** d'annuaire ; `patient-web` place toutes ses routes derrière `authGuard`.
- **E2E** : les cas anonymes `search` et fiches ont été retirés à l'itération 13 (routes non servies) : **à rétablir ici** (limite n° 5 de l'itération 13).
- **Écarts du contrat** relevés à la préparation (corrigés en Task 3 avant tout code) : `radiusKm` sans défaut ni bornes (RG-022 : 5 km, de 1 à 50) ; aucun paramètre de tri (RG-021) ; `mode` et `gender` sans liste fermée ; aucun code d'erreur d'annuaire ; favoris sans refus de la limite de 50 (RG-028) ni du doublon ; POL-120 déclare `self-or-guardian` et le contrat `self` pour les favoris ; aucune opération d'import du catalogue CMU ; aucun événement de profil de praticien, de fiche d'annuaire ni de catalogue CMU.

## Objectif

Livrer l'annuaire du MVP (US-020 à US-028) sur le web patient et l'application Patient, avec Directory, Patient et Compliance, l'import du catalogue CMU dans le back-office et la position des sites dans le portail pro ; puis migrer vers Keycloak 26, publier toutes les images et clore l'itération 13 par la preuve du déploiement continu.

## Périmètre

**Inclus :** US-020 à US-028 (critères dépendant de l'agenda : jusqu'à l'API, D1) ; projection de recherche et routes publiques (D3 à D6) ; événement de profil de praticien (D4) ; quartiers amorcés (D7) ; favoris et projection des fiches dans Patient (D8) ; catalogue CMU, import et écran du back-office (D9) ; écrans publics et favoris de `patient-web` et de l'application Patient, itinéraire, partage (D10, D11) ; carte des résultats (web patient, application Patient) et position d'un site sur une carte dans le portail pro (D12) ; jeu de données de recette (D13) ; cas E2E anonymes rétablis ; **migration vers Keycloak 26.8.3** (D14) ; amorçage de Flux et **CT-13-026 partie 1**, clôture de l'itération 13 (D15).

**Exclus :** créneaux, `listAvailableSlots` et publication de `appointment.slots-changed` (itération 15) ; avis ANN-019 et sponsorisation BIZ-009 (H4 : champ `sponsored` toujours `false`, aucun écran) ; rendu côté serveur et aperçus de lien des fiches partagées (Q8 du cadrage, version 2) ; cache Redis de l'annuaire (mesuré à l'itération 19) ; laboratoires, imagerie, pharmacies (phase 3) ; vérification de l'affiliation CMU (déclarative, H CMU).

### Choix de cadrage

| N° | Décision | Justification |
| --- | --- | --- |
| D1 | **Prochaine disponibilité sans agenda** (point ouvert 1) : `search_entries.next_available_at` et le consommateur de `appointment.slots-changed` sont livrés et testés ici (événement publié par le test) ; tant que la valeur est nulle, le tri par défaut (RG-021) retombe sur la distance, puis sur le nom ; `availableBefore` ne retient que les entrées dont `next_available_at` est antérieure (aucune avant l'itération 15) ; la fiche n'affiche pas de créneaux. **Livrés jusqu'à l'API, vérifiés à l'itération 15** : US-020 c2 (tri par disponibilité), US-022 c2, US-023 c1 (volet créneaux). La matrice porte ces renvois. | Les itérations 14 et 15 sont parallélisables au découpage ; le contrat de l'événement existe (catalogue § 6.2), seul son producteur manque. |
| D2 | **Contrat d'abord (Task 3)** : `searchDirectory` : `radiusKm` (défaut 5, de 1 à 50, appliqué seulement avec `lat` et `lon`), `sort` (`availability` par défaut, `distance`, `fee`), `mode` et `gender` en listes fermées, `400` `directory.invalid_search` (bornes, `lat` sans `lon`, `sort=distance` sans position) ; `DirectoryEntry` : `siteId`, `landmark`, `distanceMeters` seulement avec une position, `feeMinXof` « à partir de » (RG-025) ; `ProfessionalPublicProfile` : actes avec durée, tarif, acompte, `cmuCovered` (RG-025), lieux avec position, point de repère et horaires ; `EstablishmentPublicProfile` : sites, horaires, point de repère, moyens de paiement, praticiens publiés (US-024) ; `404` `directory.not_found` pour une fiche non publiée ; favoris : `x-abac: self` (POL-120 corrigée en conséquence), `409` `patient.favorite_limit_reached` (RG-028) et `patient.favorite_already_exists`, `Idempotency-Key` sur `addFavorite` ; **`adminImportCoverageCatalog`** (`PUT /api/v1/admin/coverage/catalog`, POL-192, corps `CoverageCatalogImport` : source, date de référence, prestations, identifiants des établissements conventionnés ; `400` `compliance.invalid_coverage_catalog`) ; `getCoverageCatalog` : `404` `compliance.coverage_catalog_missing` tant que rien n'est importé. Catalogue § 6.2 : `staff.professional-profile-changed` (D4), `directory.listing-changed` (D8), `compliance.coverage-catalog-imported` (D9), fiches (§ 4). Clients régénérés. | Règle « contrat d'abord » (`CLAUDE.md`) ; chaque ajout répond à une règle, un critère ou un écran. |
| D3 | **Projection `search_entries`** (Directory, DAT § 7) : **une ligne par (praticien, site)** et **une ligne par (établissement, site)** publiés (RG-020) ; colonnes du DAT plus `establishment_id`, `commune_code`, `neighbourhood_code`, `landmark`, `specialty_codes`, `profession_code`, `verified`, `accepts_cmu`, `published` ; `search_vector` (`tsvector`, configuration française sans accents : nom, spécialités, établissement) et index trigrammes sur le nom sans accents (RG-023 : faute de frappe légère, seuil de similarité en configuration) ; index GiST sur la position, btree sur `next_available_at`. **Données publiques seulement** (aucun téléphone, aucune donnée de santé) : la table n'est **pas sous RLS**, exception consignée et figée par un test d'architecture (liste des tables publiques de Directory). **Recalcul par clé** : chaque événement entraîne le recalcul complet des lignes d'un établissement (dans la portée de cet établissement) ou d'un praticien (pour chacun de ses établissements, lus par la vue système `practitioner_establishments`) ; idempotent, rejouable ; commande d'administration de reconstruction complète (`rebuild-search`, documentée dans les runbooks). | DAT § 7 et Architecture § 142 (index alimenté par les événements) ; le recalcul par clé évite les mises à jour partielles incohérentes et rend le rejeu sans effet de bord. |
| D4 | **Alimentation** : Directory consomme en plus `staff.professional-registered` (nom affiché), **`staff.professional-profile-changed`** (nouveau, publié par Staff à chaque modification du profil : nom affiché, genre, profession, spécialités, bio ; classification `public`), `staff.act-changed` (table `public_acts` : libellé, durée, tarif, acompte, `CmuCovered`, `OnlineBooking`), `compliance.coverage-catalog-imported` (D9) et `appointment.slots-changed` (D1) ; ses propres changements (établissement publié ou suspendu, site ajouté ou modifié, paramètres) recalculent directement. | DAT P2 (aucune lecture de la base d'un autre service) ; le nom et les actes manquent aujourd'hui à Directory. |
| D5 | **Recherche (US-020 à US-022)** : filtres combinables de RG-024 ; recherche géographique de RG-022 (commune et quartier, ou position et rayon ; sans les deux : toutes les entrées) ; tri de RG-021 et D1 ; résultats regroupés **par praticien** (le site le plus proche, ou le premier par nom sans position) ; pagination par 20 (RG-027) et `fields` (données réduites, guide de conception) ; `sponsored` toujours `false` (H4). Une requête par page, mesurée sur le jeu de données de recette (objectif : moins de 300 ms côté service pour 2 000 entrées, consigné dans la note). | RG-020 à RG-024, RG-027 ; un praticien multi-sites ne doit pas occuper plusieurs lignes de résultats. |
| D6 | **Fiches (US-023, US-024)** : `getProfessionalPublicProfile` (identité publique, badge vérifié RG-026, actes avec tarif et acompte RG-025, lieux de chaque établissement publié) et `getEstablishmentPublicProfile` (sites, horaires, point de repère, moyens de paiement des paramètres, praticiens publiés), lus depuis `search_entries` et `public_acts` ; fiche non publiée : `404` `directory.not_found`. Les cas E2E anonymes `search` et fiches sont rétablis. | Spécifications § 4 ; limite n° 5 de l'itération 13. |
| D7 | **Quartiers** : référentiel `neighbourhoods` amorcé par migration pour les 13 communes d'Abidjan (quartiers principaux, liste à valider au point d'arrêt 1), rattachés à leur commune (`parentCode`) ; l'écran de site du portail pro les propose. | RG-022 (recherche par quartier) ; aucun quartier n'existe aujourd'hui. |
| D8 | **Favoris (US-027)** : table `favorites` dans Patient (`patient_id`, `target_kind`, `target_id`, `created_at`), unique par cible, **RLS par `app.patient_id`** comme `Patients`, test croisé entre deux patients ; 50 au plus (`409` `patient.favorite_limit_reached`), doublon refusé (`409` `patient.favorite_already_exists`) ; nom affiché et disponibilité lus dans une projection **`directory_listings`** de Patient, alimentée par **`directory.listing-changed`** (nouveau, publié par Directory à chaque recalcul : type, identifiant, nom affiché, publié ou non ; classification `public`) ; un favori dont la fiche n'est plus publiée est renvoyé avec `available = false` (RG-028). Favoris anonymisés avec le compte (D10 de l'itération 13). | DAT P2 ; RG-028 ; même modèle d'isolation que l'itération 13. |
| D9 | **Catalogue CMU (US-028, RG-029)** (point ouvert 4) : Compliance tient `coverage_catalog_versions` (source, date de référence, date d'import, auteur) et ses lignes (prestations couvertes, part restant à la charge, établissements conventionnés) ; `adminImportCoverageCatalog` (POL-192) remplace le catalogue en vigueur **atomiquement** par une nouvelle version (l'ancienne est conservée), publie `compliance.coverage-catalog-imported` (identifiants des établissements conventionnés, date) et une action d'administration au journal d'audit ; `getCoverageCatalog` sert la version en vigueur avec sa date (`updatedAt`). **`acceptsCmu` d'une entrée** = établissement conventionné ; l'acte affiche en plus sa prise en charge (`cmuCovered`). Écran « Catalogue CMU » du back-office : dépôt d'un fichier JSON, aperçu (nombre de prestations et d'établissements), confirmation, historique des versions. Jeu de recette **fictif et marqué comme tel** (aucune donnée officielle de la CNAM n'est disponible). | Hypothèse CMU (affichage informatif, sans convention CNAM) ; journal d'audit de l'itération 12. |
| D10 | **Écrans patients** (`patient-web` et application Patient, spécifications § 4) : **Recherche** (champ unique, raccourcis de spécialités, filtres, liste de cartes, état « aucun résultat » proposant d'élargir le rayon ou la commune), **Fiche praticien** (badge, actes et tarifs, acompte, lieux, itinéraire, partage, favori), **Fiche établissement**, **Mes favoris** (grisé « Indisponible »), **Couverture CMU** (prestations, part restante, établissements conventionnés, date de mise à jour ; référentiel absent : message). `patient-web` : routes **publiques** pour la recherche, les fiches et la couverture (sans `authGuard`, routage restructuré) ; favori proposé après connexion. Mobile : autorisation de géolocalisation demandée à l'usage (refus : choix de la commune, US-021 c1), distance affichée (US-021 c2), **mode « données réduites »** (paramètre de l'application : `fields` réduit, images à la demande), derniers résultats et favoris en cache local marqués « hors connexion ». Règles de recette des itérations 12 et 13 appliquées d'emblée (messages visibles, libellés et erreurs traduits `fr` et `en`, rôles de la charte uniquement). | Spécifications § 4 ; guide B.2 et C ; RG-027. |
| D11 | **Itinéraire et partage (US-025, US-026)** (point ouvert 2) : itinéraire : mobile `Map.OpenAsync` sur la position du site, web lien vers l'application de cartes du téléphone (`geo:` sur mobile, lien de cartes en ligne sinon, fournisseur configurable) ; site sans position : adresse et point de repère copiés. Partage : lien vers la fiche **publique** du web patient (`HEALTHY_PATIENT_WEB_BASE_URL`), partage natif sur mobile (WhatsApp, SMS), bouton « Copier le lien » sur le web ; rendu côté client, **sans aperçu de lien** (limite consignée). | Spécifications US-025, US-026 ; Q8 du cadrage (rendu côté serveur en version 2). |
| D12 | **Cartes** (point ouvert 3, tranché le 17/12/2026 : carte aussi côté patient) : tuiles dont l'URL et l'attribution sont en configuration (OpenStreetMap en développement et en recette ; fournisseur de production à choisir avant l'itération 20, consigné). **Web** (`patient-web`, `pro-portal`) : **Leaflet** (BSD-2-Clause) ; **mobile** : **Mapsui** (MIT, sans clé Google, contrairement à MAUI Maps sur Android). Côté patient : bascule **Liste / Carte** sur l'écran de recherche (marqueurs des résultats de la page courante ayant une position, marqueur de la position de l'utilisatrice si autorisée, toucher un marqueur ouvre un aperçu puis la fiche) et carte du site sur la fiche ; **mode « données réduites » : carte désactivée** (liste seule, tuiles jamais chargées) ; hors connexion : liste en cache seulement. Portail pro : la position d'un site se fixe sur la carte ou par « utiliser ma position ». | Écart du DAT « pas de carte dans le portail pro (itération 14) » ; positions justes nécessaires à la recherche géographique ; la carte côté patient est un choix de l'utilisateur, bornée par le mode « données réduites » (forfaits limités, persona Awa). |
| D13 | **Jeu de données de recette** : établissements et praticiens fictifs (au moins 6 établissements sur 4 communes, 12 praticiens dont un sur deux établissements, un suspendu, un acte avec acompte, un établissement conventionné) créés **par l'API** (parcours de création et de vérification déjà prouvé par `PlatformJourneyE2ETests`), par des tests de catégorie `Seed` lancés contre une URL de Gateway ; numéros et e-mails fictifs du plan de numérotation de recette. | Aucune donnée d'annuaire n'existe ; passer par l'API garantit des événements et des projections réels. |
| D14 | **Migration vers Keycloak 26.8.3** (en fin d'itération, décision de l'utilisateur du 17/12/2026) : appliquer le patch de l'essai du 16/12/2026 (image, `pom.xml`, fixtures Java et .NET, compose, k8s, runbook) ; corriger les trois causes : (1) portée `basic` (donc `sub`) ajoutée aux portées par défaut de `healthy-staff-admin` et `healthy-patient-admin` ; (2) audience `healthy-api` des jetons professionnels (mapper d'audience explicite) ; (3) parcours de connexion (OTP SMS et thème `seneya`, inscription, enrôlement TOTP) mis au niveau de Keycloak 26 ; variables `KC_BOOTSTRAP_ADMIN_USERNAME` et `KC_BOOTSTRAP_ADMIN_PASSWORD`, options SPI au nouveau format ; `deploy/scripts/build-recette-realms.py` aligné. Preuves : 32 tests d'intégration du fournisseur verts (`./mvnw -B clean verify`), intégrations Staff et Patient (Keycloak réel) et E2E verts, **scan Trivy de l'image à 0**. | Report décidé à l'itération 13 ; seul obstacle restant à la publication de toutes les images. |
| D15 | **Clôture de l'itération 13** : après la fusion de cette itération et la publication de toutes les images, l'utilisateur amorce Flux (`deploy/k8s/flux/`, runbook), constate la mise à jour des digests sur `deploy/recette`, l'application par Flux, le Job de migrations et le smoke test (**CT-13-026 partie 1**) ; la note et le cahier de l'itération 13 sont complétés et l'itération 13 déclarée close dans `planning/README.md`. | Seule réserve de la recette de l'itération 13. |
| D16 | **Pile, CI et documentation** : projets d'intégration nouveaux ou étendus (Directory, Patient, Compliance) ajoutés au job `integration` dans cette itération ; seuils de couverture relevés (cliquet) ; `CLAUDE.md` (vues du rôle système de Directory, annuaire, Keycloak 26), `README.md`, `docs/RUNBOOKS.md` (reconstruction de la projection, import du catalogue CMU, jeu de données de recette, Keycloak 26, Flux), écarts du DAT. | Règles de `CLAUDE.md`. |
| D17 | **Traçabilité** : matrice complétée (US-020 à US-028 ; critères reportés à l'itération 15, D1) ; CT-13-026 partie 1. | Adaptation P3. |

## Livrables

| Livrable | Chemin cible | Résultat attendu |
| --- | --- | --- |
| Note, recette, matrice | `docs/realisation/implementation-notes/iteration-14.md`, `docs/realisation/recette/iteration-14.md`, `docs/realisation/recette/matrice-tracabilite.md` | Trace, CT-14-001 à 025, D17 |
| Contrat | `docs/api-reference/openapi.yaml`, `docs/events/catalogue-evenements.md`, `docs/cadrage/HEALTHY-Securite.md` § 4, clients générés (Angular, Kiota) | D2 ; fiches d'événements |
| Directory | `Healthy.Directory/src/…` (projection, recalcul, consommateurs, routes publiques, quartiers, reconstruction), tests | D3 à D7 |
| Staff | `staff.professional-profile-changed` publié | D4 |
| Patient | `Healthy.Patient/src/…` (favoris, `directory_listings`), tests | D8 |
| Compliance | `Healthy.Compliance/src/…` (catalogue CMU, import, audit), tests | D9 |
| Gateway | route `getCoverageCatalog` et import d'administration ; `NotYetRouted` réduite ; tests | D2, D9 |
| Web | `patient-web` (recherche avec bascule liste et carte, fiches, favoris, couverture, routes publiques), `backoffice` (catalogue CMU), `pro-portal` (carte du site, quartiers), `shared` (composant de carte Leaflet) | D10 à D12 |
| Mobile | `Healthy.Mobile/src/Healthy.Mobile.{Core,UI,Patient}/` (recherche avec carte Mapsui, fiches, favoris, couverture, géolocalisation, données réduites, cache) | D10 à D12 |
| E2E et données | `Healthy.E2E/` (cas anonymes rétablis, parcours annuaire et favoris, catégorie `Seed`) | D6, D13 |
| Keycloak 26 | `docker/keycloak/`, `Healthy.Keycloak/`, fixtures, `docker-compose*.yml`, `deploy/k8s/`, `deploy/scripts/build-recette-realms.py` | D14 |
| Clôture de l'itération 13 | `docs/realisation/implementation-notes/iteration-13.md`, `docs/realisation/recette/iteration-13.md`, `planning/README.md` | D15 |
| Documentation | `CLAUDE.md`, `README.md`, `docs/RUNBOOKS.md`, README de Directory, Patient, Compliance, écarts du DAT | D16 |

## Tâches principales

### Task 1: Initialiser la trace de réalisation de l'itération 14

**Files:**
- Create: `docs/realisation/implementation-notes/iteration-14.md`
- Modify: `docs/realisation/README.md` (section « Iteration 14 - Annuaire » : contrats ci-dessus ; statut), `docs/realisation/recette/matrice-tracabilite.md`

- [x] **Step 1:** créer la branche `iteration/14_annuaire` depuis `develop` à jour ; consigner la référence de base (`git rev-parse HEAD`).
- [x] **Step 2:** créer la note (décisions D1 à D17, réponses aux points ouverts, validations attendues, prérequis : Docker sous WSL, cluster k3s de recette, accès de l'utilisateur au cluster pour Flux).
- [x] **Step 3:** compléter la matrice (D17) : une ligne par critère d'US, critères reportés à l'itération 15 avec leur renvoi.

### Task 2: Rédiger le cahier de recette

**Files:** Create: `docs/realisation/recette/iteration-14.md`

- [x] **Step 1:** cas de test dérivés des critères d'acceptation, prérequis (jeu de données D13, comptes de recette), pas-à-pas des cas manuels joués sur le cluster k3s (volets mobiles : émulateur ou appareil réel) :

| CT | Objet | Couvre | Type |
| --- | --- | --- | --- |
| CT-14-001 | « pediatre » sans accent et avec une faute légère trouve les pédiatres ; recherche par nom et par établissement | US-020 c1, RG-023 | Auto (intégration PostgreSQL) + Manuel |
| CT-14-002 | Commune Yopougon : seuls les résultats de Yopougon ; quartier ; tri par distance tant qu'aucune disponibilité (D1) | US-020 c2 (partiel, D1), RG-021, RG-022 | Auto (intégration) + Manuel |
| CT-14-003 | Praticien suspendu, vérification retirée, établissement non publié, praticien sans acte : absents | US-020 c3, RG-020 | Auto (intégration, contrat d'événement) + Manuel |
| CT-14-004 | Autour de moi : distance par résultat, rayon par défaut 5 km, bornes 1 à 50 ; refus de la géolocalisation : choix de la commune | US-021, RG-022 | Auto (API, intégration) + Manuel (mobile, web) |
| CT-14-005 | Filtres combinés (CMU, tarif maximal, mode, sexe, spécialité) : tous les résultats satisfont tous les filtres | US-022 c1, RG-024 | Auto (intégration) + Manuel |
| CT-14-006 | « Disponible avant » et tri par disponibilité sur des valeurs posées par `appointment.slots-changed` (événement publié par le test) | US-022 c2, RG-021 (jusqu'à l'API, D1) | Auto (intégration RabbitMQ) |
| CT-14-007 | Pagination par 20, `fields` réduit ; un praticien multi-sites n'occupe qu'une ligne | RG-027, D5 | Auto (API, intégration) |
| CT-14-008 | Fiche praticien : deux établissements et leurs lieux, actes, tarif « à partir de », acompte, badge vérifié ; fiche non publiée : `404` | US-023 (hors créneaux, D1), RG-025, RG-026 | Auto (API, intégration) + Manuel |
| CT-14-009 | Fiche établissement : sites, horaires, point de repère, moyens de paiement, praticiens publiés | US-024 | Auto (API) + Manuel |
| CT-14-010 | Itinéraire : application de cartes ouverte sur le site ; sans position : adresse et point de repère copiés | US-025 | Manuel (mobile, web) |
| CT-14-011 | Partage par WhatsApp ou SMS : le destinataire ouvre la fiche sur le web patient sans compte | US-026 | Manuel |
| CT-14-012 | Favoris : ajout, retrait, 51e refusé avec un message, doublon refusé ; favori dépublié grisé « Indisponible » | US-027, RG-028 | Auto (Domain, API, intégration) + Manuel |
| CT-14-013 | Isolation des favoris : un patient ne lit ni ne retire ceux d'un autre (RLS, test croisé) | P4, D8 | Auto (intégration) |
| CT-14-014 | Catalogue CMU : import par l'administrateur de la plateforme (aperçu, confirmation, historique), date affichée ; avant import : message ; import invalide refusé ; refus sans `platform_admin` ; action au journal d'audit | US-028, RG-029, D9 | Auto (API, intégration) + Manuel (back-office, web, mobile) |
| CT-14-015 | Établissement conventionné : filtre « CMU acceptée » et mention sur la fiche après import | US-022, D9 | Auto (intégration) + Manuel |
| CT-14-016 | Projection : rejeu des événements sans effet de bord, reconstruction complète identique, ordre des événements indifférent | D3, D4 | Auto (intégration) |
| CT-14-017 | Matrice des politiques des routes nouvelles ou servies (anonyme, patient, autre patient : `404`, professionnel, administrateur) ; égalité `x-policy` ; limitation de débit des routes anonymes | POL-100, POL-120, POL-192 | Auto (API, `ContractCoverageTests`, Gateway) |
| CT-14-018 | Contrats d'événements : `staff.professional-profile-changed`, `directory.listing-changed`, `compliance.coverage-catalog-imported` conformes à leur fiche (classification `public`, aucune adresse ni téléphone) | Catalogue § 6 | Auto (tests de contrat) |
| CT-14-019 | Parcours de bout en bout : recherche anonyme, fiche, connexion, favori, dépublication puis favori indisponible ; cas anonymes `search` et fiches rétablis | US-020 à 027 | Auto (E2E) |
| CT-14-020 | Écrans `patient-web`, application Patient (données réduites, hors connexion), back-office (catalogue CMU), portail pro (carte du site, quartiers) : lisibles, états vides et erreurs traduits, `fr` et `en` | Spécifications § 4, D10, D12 | Manuel |
| CT-14-025 | Carte des résultats (web et mobile) : marqueurs de la page, position de l'utilisatrice si autorisée, aperçu puis fiche ; carte de la fiche ; en mode « données réduites », aucune tuile chargée (constat réseau) | D12 | Auto (Vitest, Core) + Manuel |
| CT-14-021 | Performance de la recherche sur le jeu de recette (D5) : temps relevé et consigné | D5 | Auto (mesure) |
| CT-14-022 | Keycloak 26 : connexion par OTP SMS (thème `seneya`), inscription, enrôlement TOTP, synchronisation des claims (`healthy-staff-admin`, `healthy-patient-admin`), audience `healthy-api` | D14 | Auto (JUnit, intégration, E2E) + Manuel |
| CT-14-023 | Toutes les images publiées après un scan Trivy vert, Keycloak compris | D14 | Auto (`images.yml`) |
| CT-14-024 | Reprise de CT-13-026 partie 1 : Flux amorcé, digests mis à jour sur `deploy/recette`, Job de migrations, smoke test vert | D15 | Manuel (constat) + Auto (smoke test) |

### Task 3: Mettre le contrat à jour (D2, D4, D8, D9)

**Files:**
- Modify: `docs/api-reference/openapi.yaml`, `docs/events/catalogue-evenements.md`, `docs/cadrage/HEALTHY-Securite.md` (§ 4 : POL-120 `self` pour les favoris, `adminImportCoverageCatalog` dans POL-192), `docs/cadrage/HEALTHY-Architecture-Technique.md` (§ 7 : `search_entries` (D3), `public_acts`, `favorites`, `directory_listings`, `coverage_catalog_versions`)
- Regenerate: `Healthy.Web/projects/shared/api/src/generated/`, `Healthy.Mobile/src/Healthy.Mobile.Core/Api/Generated/`

- [x] **Step 1:** appliquer D2 à `openapi.yaml` (paramètres, schémas, codes d'erreur, `adminImportCoverageCatalog`, `Idempotency-Key` de `addFavorite`).
- [x] **Step 2:** catalogue § 6.2 : trois événements nouveaux (D4, D8, D9) avec producteur, consommateurs, champs, classification `public` ; consommateurs nouveaux de `staff.professional-registered`, `staff.act-changed` et `appointment.slots-changed` par Directory.
- [x] **Step 3:** sécurité et DAT (fichiers ci-dessus) ; liste des quartiers à valider (D7).
- [x] **Step 4:** régénérer les deux clients ; `git status --porcelain` ne montre que les fichiers générés attendus.
- [x] **Step 5:** **point d'arrêt 1** : validation du contrat et de la liste des quartiers par l'utilisateur avant tout code de service.

### Task 4: Directory, projection de recherche (D3, D4, D7)

**Files:** `Healthy.Directory/src/{Domain,Application,Infrastructure,Api}/…` ; migration `AddSearchProjection` (tables `search_entries`, `public_acts`, index, quartiers) ; `Healthy.Staff/src/…` (publication de `staff.professional-profile-changed`) ; tests Domain, Application, Infrastructure, intégration, architecture.

- [x] **Step 1:** test rouge : un praticien vérifié, membre `practitioner` actif d'un établissement publié, avec un acte, produit une ligne par site ; sans acte, suspendu ou retiré : aucune ligne.
- [x] **Step 2:** entités et migration ; exception « table publique sans RLS » figée par un test d'architecture.
- [x] **Step 3:** service de recalcul par établissement et par praticien ; consommateurs (`staff.professional-registered`, `staff.professional-profile-changed`, `staff.act-changed`, `staff.professional-*`, `staff.membership-changed`, `compliance.coverage-catalog-imported`, `appointment.slots-changed`) et déclencheurs internes ; publication de `directory.listing-changed` par l'outbox.
- [x] **Step 4:** Staff : `staff.professional-profile-changed` publié à chaque modification du profil (test de contrat).
- [x] **Step 5:** commande `rebuild-search` (reconstruction complète, idempotente) ; tests de rejeu et d'ordre indifférent (CT-14-016).
- [x] **Step 6:** quartiers amorcés (D7).

### Task 5: Directory, recherche et fiches publiques (D5, D6)

**Files:** `Healthy.Directory/src/{Application,Infrastructure,Api}/…` (requêtes `SearchDirectory`, `GetProfessionalPublicProfile`, `GetEstablishmentPublicProfile`, contrôleur public) ; `Contract/legacy-*.txt` inchangées ; tests API, intégration PostgreSQL, `FromServicesResolutionTests`, `CqrsConventions`.

- [x] **Step 1:** tests rouges des critères de CT-14-001 à 009 (intégration sur PostgreSQL réel avec PostGIS).
- [x] **Step 2:** requête de recherche (filtres, géographie, tri, regroupement par praticien, pagination, `fields`) ; validation (`directory.invalid_search`).
- [x] **Step 3:** fiches publiques ; `404` `directory.not_found`.
- [x] **Step 4:** mesure de CT-14-021 consignée.

### Task 6: Gateway et E2E anonymes

**Files:** `Healthy.Gateway/src/Healthy.Gateway/appsettings.json` (route `coverage-catalog-public-v1`, route d'administration du catalogue), tests de la Gateway ; `Healthy.E2E/…` (cas anonymes rétablis).

- [x] **Step 1:** `NotYetRouted` réduite à `listAvailableSlots` (et au webhook de paiement, déjà présent) ; limitation de débit des routes anonymes vérifiée par un test.
- [x] **Step 2:** cas E2E `search` et fiches rétablis.
- [x] **Step 3:** **point d'arrêt 2** (tâches 4 à 6).

### Task 7: Patient, favoris (D8)

**Files:** `Healthy.Patient/src/…` (agrégat ou entité `Favorite`, `directory_listings`, consommateur de `directory.listing-changed`, routes), migration avec RLS ; anonymisation (D10 de l'itération 13) étendue aux favoris ; tests Domain, API, intégration croisée.

- [x] **Step 1:** tests rouges (limite de 50, doublon, indisponible, isolation entre deux patients).
- [x] **Step 2:** implémentation, idempotence de `addFavorite`.

### Task 8: Compliance, catalogue CMU (D9)

**Files:** `Healthy.Compliance/src/…` (versions du catalogue, import, lecture, audit, événement), migration ; tests ; `Healthy.Web/projects/backoffice/` (écran « Catalogue CMU ») ; jeu de recette fictif `docs/realisation/recette/donnees/catalogue-cmu-recette.json`.

- [x] **Step 1:** tests rouges (import valide et invalide, atomicité, version en vigueur, date, refus sans `platform_admin`, journal d'audit).
- [x] **Step 2:** service et route ; écran du back-office (Vitest) ; cas E2E anonyme `/api/v1/coverage/catalog` de `Gateway_AnonymousContractRoute_WithoutToken_IsNotRefusedWith401` rétabli (retiré au point d'arrêt 2, décision de l'utilisateur du 17/12/2026).
- [ ] **Step 3:** **point d'arrêt 3** (tâches 7 et 8).

### Task 9: Web patient et portail pro (D10 à D12)

**Files:** `Healthy.Web/projects/patient-web/` (routes publiques, recherche, fiches, favoris, couverture, itinéraire, partage), `pro-portal/` (carte Leaflet du site, quartiers), `shared/` ; tests Vitest.

- [ ] **Step 1:** routage public sans `authGuard` pour la recherche, les fiches et la couverture ; tests.
- [ ] **Step 2:** écrans et composants (charte uniquement) ; `fr` et `en`.
- [ ] **Step 3:** composant de carte Leaflet partagé (URL des tuiles et attribution en configuration d'exécution) : bascule liste et carte de la recherche, carte de la fiche (`patient-web`), position du site (`pro-portal`) ; désactivé en mode « données réduites ».

### Task 10: Application Patient (D10, D11)

**Files:** `Healthy.Mobile/src/Healthy.Mobile.{Core,UI,Patient}/` ; tests Core et architecture.

- [ ] **Step 1:** pages Recherche (bascule liste et carte Mapsui), Fiche praticien, Fiche établissement, Favoris, Couverture ; géolocalisation à l'usage ; itinéraire et partage natifs.
- [ ] **Step 2:** mode « données réduites » et cache local (derniers résultats, favoris) marqués « hors connexion ».

### Task 11: Jeu de données de recette (D13)

**Files:** `Healthy.E2E/tests/…` (catégorie `Seed`), `docs/RUNBOOKS.md`.

- [ ] **Step 1:** jeu D13 créé par l'API contre une URL de Gateway (pile Compose ou cluster k3s) ; idempotent (relance sans doublon).
- [ ] **Step 2:** **point d'arrêt 4** (tâches 9 à 11), recette manuelle de l'annuaire possible.

### Task 12: Migration vers Keycloak 26.8.3 (D14)

**Files:** `docker/keycloak/`, `Healthy.Keycloak/healthy-keycloak-sms-otp/` (pom, tests d'intégration), fixtures .NET (Staff, Patient, Shared), `docker-compose*.yml`, `deploy/k8s/base/keycloak/`, `deploy/scripts/build-recette-realms.py`, `docs/RUNBOOKS.md`, `README.md`, documentation XML des adaptateurs d'administration.

- [ ] **Step 1:** appliquer le patch de l'essai du 16/12/2026 ; constater les 23 tests rouges (`./mvnw -B clean verify` sous WSL, copie sans `target/`).
- [ ] **Step 2:** corriger les causes (1) à (3) de D14 ; tests verts.
- [ ] **Step 3:** intégrations Staff et Patient (Keycloak réel), pile complète et E2E ; scan Trivy de l'image à 0.

### Task 13: Documentation, campagne et clôture de l'itération 13 (D15, D16)

**Files:** documentation de D16 ; cahier et note des itérations 13 et 14 ; `planning/README.md`.

- [ ] **Step 1:** documentation alignée ; `ci-local.sh` complet.
- [ ] **Step 2:** campagne de recette sur le cluster k3s (CT-14-xxx manuels).
- [ ] **Step 3:** après la fusion : Flux amorcé par l'utilisateur, CT-13-026 partie 1 et CT-14-023 constatés ; itérations 13 et 14 déclarées closes.
- [ ] **Step 4:** **point d'arrêt 5** (tâches 12 et 13).

## Dépendances

- **Itération 13** : profils patients et RLS par `app.patient_id` (favoris), journal d'audit, environnement de recette ; **itération 12** : établissements, sites, appartenances, actes, vérification.
- **Itération 15** (parallèle) : producteur de `appointment.slots-changed` et `listAvailableSlots` (D1).
- **Utilisateur** : validation du contrat et des quartiers au point d'arrêt 1 ; accès au cluster et amorçage de Flux (D15) ; recette.
- **Externe** : aucune (tuiles OpenStreetMap en développement et en recette ; fournisseur de production attendu pour l'itération 20).

## Critères d'acceptation

1. Une patiente, connectée ou non, trouve des praticiens par texte (sans accent, faute légère), par commune ou quartier, ou autour d'elle avec la distance ; les profils non publiables n'apparaissent pas (US-020, US-021, RG-020 à RG-023).
2. Les filtres de RG-024 se combinent ; la pagination et le mode « données réduites » respectent RG-027 (US-022).
3. Les fiches praticien et établissement montrent lieux, actes, tarifs, acompte, badge vérifié ; une fiche non publiée est introuvable (US-023, US-024, RG-025, RG-026).
4. L'itinéraire s'ouvre sur le site ; une fiche partagée s'ouvre sur le web patient sans compte (US-025, US-026).
5. Les favoris respectent la limite de 50 et signalent une fiche indisponible ; l'isolation entre patients est prouvée (US-027, RG-028).
6. Le catalogue CMU importé par l'exploitant est consultable avec sa date ; les établissements conventionnés sont filtrables (US-028, RG-029).
7. Tri par disponibilité et filtre « disponible avant » prouvés au niveau de l'API sur des disponibilités posées par événement, vérifiés de bout en bout à l'itération 15 (D1).
8. Chaque route respecte son `x-policy` ; chaque événement publié est conforme à sa fiche ; la projection se reconstruit à l'identique.
9. Keycloak 26.8.3 en service, tous les tests du fournisseur et le parcours E2E verts, toutes les images publiées ; CT-13-026 partie 1 constaté et itération 13 close.
10. Aucun test existant supprimé ou affaibli sans justification écrite ; couverture au-dessus du cliquet ; CI verte.

## Tests et validations

```
dotnet build healthy.slnx
dotnet test Healthy.<Service>/Healthy.<Service>.slnx --filter "Category!=Integration"   # Shared, Directory, Staff, Patient, Compliance, Gateway
dotnet test Healthy.<Service>/Healthy.<Service>.slnx --filter "Category=Integration"    # sous WSL : Directory, Staff, Patient, Compliance
dotnet format Healthy.<Service>/Healthy.<Service>.slnx --verify-no-changes               # chaque solution touchée
cd Healthy.Keycloak/healthy-keycloak-sms-otp && ./mvnw -B clean verify                   # sous WSL, copie sans target/
cd Healthy.Web && npm ci && npm run generate:api && npx ng lint && npx ng test <projet> --watch=false --coverage && npx ng build <projet>   # shared, patient-web, pro-portal, backoffice
pwsh Healthy.Mobile/scripts/generate-api.ps1 && dotnet test Healthy.Mobile/tests/Healthy.Mobile.Core.Tests && dotnet test Healthy.Mobile/tests/Healthy.Mobile.ArchitectureTests
dotnet build Healthy.Mobile/src/Healthy.Mobile.Patient -f net10.0-android -c Release
docker compose -f docker-compose.yml -f docker-compose.full.yml up -d --build && dotnet test Healthy.E2E/Healthy.E2E.slnx   # sous WSL
kustomize build deploy/k8s/overlays/recette | kubeconform -strict -summary
bash deploy/scripts/smoke-recette.sh https://<hôte de recette>
git status --porcelain   # vide après régénération des clients
bash scripts/ci-local/ci-local.sh   # avant la PR
```

Validation documentaire : `CLAUDE.md`, `README.md`, `RUNBOOKS.md`, README des services, catalogue (statuts et fiches), écarts du DAT ; note, cahier et matrice complets ; note et cahier de l'itération 13 clos.

## Risques

| Risque | Impact | Mitigation |
| --- | --- | --- |
| Charge supérieure au découpage (6 j/h) : projection, trois services, trois clients web, mobile, cartes et Keycloak 26 | Élevé | Réestimée à **≈ 12 j/h** (≈ 9,5 pour l'annuaire, dont ≈ 1 pour les cartes côté patient, ≈ 2 pour Keycloak 26, ≈ 0,5 pour la clôture de l'itération 13) ; cinq points d'arrêt ; un lot non terminé est reporté et consigné plutôt que livré incomplet |
| Incohérence de la projection (événements perdus, désordre) | Moyen | Recalcul complet par clé, outbox, idempotence, reconstruction complète documentée, tests de rejeu et d'ordre |
| Table publique sans RLS (D3) : fuite d'une donnée non publique | Moyen | Colonnes publiques seulement, test d'architecture figé, revue du schéma au point d'arrêt 2 |
| Performance de la recherche (texte, trigrammes, géographie) | Moyen | Index dédiés, mesure CT-14-021, `EXPLAIN` consigné ; cache reporté à l'itération 19 |
| Prochaine disponibilité absente jusqu'à l'itération 15 (D1) | Faible | Repli documenté du tri, critères reportés dans la matrice |
| Keycloak 26 : régressions des parcours de connexion et du thème | Élevé | Lot en fin d'itération, tests d'intégration du fournisseur et E2E, Keycloak 25 conservé tant que le lot n'est pas vert (aucun mélange de versions sur `develop`) |
| Tuiles OpenStreetMap : politique d'usage ; consommation de données mobiles par la carte | Moyen | Développement et recette seulement, URL en configuration, fournisseur de production à choisir (itération 20) ; carte désactivée en mode « données réduites », tuiles chargées seulement à l'affichage de la carte |
| Données fictives prises pour réelles (catalogue CMU) | Faible | Source « recette, fictif » affichée, jamais importé en production |

## Décision de sortie

L'itération est close quand les critères 1 à 10 sont remplis, la recette jouée sur l'environnement k3s et la PR fusionnée avec la CI verte. L'itération 15 (agenda) peut alors publier `appointment.slots-changed` vers une projection prête et servir `listAvailableSlots` à des fiches existantes ; l'itération 16 (réservation) part des fiches et des favoris.

## Exécution proposée

| Point d'arrêt | Tâches | Contenu |
| --- | --- | --- |
| 1 | 1 à 3 | Trace, recette, **contrat** (OpenAPI, catalogue, sécurité, DAT, clients régénérés), quartiers : validation de l'utilisateur avant tout code de service |
| 2 | 4 à 6 | Projection de recherche, recherche et fiches publiques, événement de Staff, Gateway, E2E anonymes |
| 3 | 7 et 8 | Favoris (Patient), catalogue CMU (Compliance, back-office) |
| 4 | 9 à 11 | Web patient, portail pro, application Patient, jeu de données de recette |
| 5 | 12 et 13 | Keycloak 26.8.3, documentation, campagne, Flux et clôture de l'itération 13 |

Chaque point d'arrêt : implémenteur neuf (Sonnet), avec un point d'avancement par `SendMessage` environ toutes les 5 minutes, délégation parallèle permise ; validations unitaires des solutions touchées, intégration et pile complète sous WSL en une passe ; relecteur en contexte vierge (Opus) **une seule fois en fin d'itération** ; message de commit proposé à chaque point d'arrêt (Conventional Commits en anglais, corps `Iteration 14 (tasks x to y)`) avec la commande `git add` exacte, commit par l'utilisateur après relecture.

## Points ouverts (tranchés par l'utilisateur le 17/12/2026)

| N° | Question | Recommandation | Alternative | Décision |
| --- | --- | --- | --- | --- |
| 1 | Prochaine disponibilité sans agenda (D1) | Projection et consommateur livrés ici, tri replié sur la distance, critères liés à la disponibilité vérifiés à l'itération 15 | Faire l'itération 15 avant ou en même temps (deux branches) ; ou un producteur provisoire de disponibilités (code jetable) | Recommandation retenue |
| 2 | Partage d'une fiche (D11) | Fiches publiques du web patient en rendu côté client, sans aperçu de lien | Rendu côté serveur (Angular SSR) des fiches pour les aperçus WhatsApp : plus de charge (≈ 1,5 j/h) et un serveur Node à exploiter | Recommandation retenue |
| 3 | Carte (D12) | Carte Leaflet avec tuiles configurables dans le portail pro seulement (position du site) ; aucune carte côté patient au MVP | Aucune carte : position par « utiliser ma position » ou saisie ; ou carte aussi côté patient (résultats sur carte, plus de données mobiles) | **Carte aussi côté patient** (D12 : Leaflet sur le web, Mapsui sur mobile, désactivée en données réduites) |
| 4 | Catalogue CMU (D9) | Import JSON versionné par l'administrateur de la plateforme depuis le back-office, jeu de recette fictif | Catalogue en fichier de configuration déployé (aucun écran, pas d'historique) ; import CSV | Recommandation retenue |

## Historique du plan

| Date | Modification |
| --- | --- |
| 17/12/2026 | Plan rédigé (D1 à D17) ; migration vers Keycloak 26 placée en fin d'itération et Flux non amorcé (décisions de l'utilisateur du 17/12/2026) ; points ouverts 1 à 4 soumis à l'utilisateur |
| 17/12/2026 | Points ouverts tranchés par l'utilisateur : (1) disponibilité : projection prête, critères vérifiés à l'itération 15 (D1) ; (2) partage en rendu côté client (D11) ; (3) **carte aussi côté patient** (D12 : Leaflet, Mapsui, désactivée en données réduites ; CT-14-025) ; (4) import JSON du catalogue CMU dans le back-office (D9) ; charge ≈ 12 j/h |
