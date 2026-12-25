# Cahier de recette - Iteration 14 : Annuaire

Périmètre : recherche de praticiens et d'établissements (texte, commune, quartier, autour de soi, filtres, tri, pagination, données réduites), fiches praticien et établissement, itinéraire, partage, favoris, couverture CMU (catalogue importé par l'exploitant), cartes (Leaflet sur le web, Mapsui sur mobile), projection de recherche de Directory ; migration vers Keycloak 26.8.3, publication de toutes les images, clôture de l'itération 13 (CT-13-026 partie 1). Plan : [planning/iteration-14-annuaire.md](../../../planning/iteration-14-annuaire.md) ; note : [implementation-notes/iteration-14.md](../implementation-notes/iteration-14.md) ; matrice : [matrice-tracabilite.md](matrice-tracabilite.md) ; spécifications : [Annuaire](../../cadrage/HEALTHY-Specifications-Fonctionnelles-Annuaire.md).

Statut de la campagne : **jouée avant la fusion** (18 et 21/12/2026) : tous les cas manuels sont OK, web sur le cluster k3s et mobile sur un téléphone en USB contre la pile Compose locale ; anomalies ANO-14-01 à ANO-14-13 corrigées et vérifiées. Restent **CT-14-023** (images.yml) et **CT-14-024** (Flux), à constater après la fusion. Les cas automatisés citent les tests réalisés (statut **Auto**, constaté par la CI de la PR).

## Principe

- Les cas **manuels** (écrans `patient-web`, back-office, portail pro, application Patient, Mailpit, partage) sont joués par l'utilisateur **sur l'environnement de recette k3s**, sauf les volets mobiles ; les autres sont **automatisés** : résultat constaté par la CI de la PR (jobs `backend`, `integration`, `web`, `mobile`, `keycloak`, `k8s`, `e2e`, `images`).
- Chaque cas cite l'exigence (US, règle de gestion, décision `D<n>`) et la tâche qui le livre.
- Statuts : **Auto**, **À jouer**, **À jouer après la fusion**, puis OK, KO, Non joué (avec justification). « Auto + À jouer » : volet automatisé prouvé, volet manuel à jouer.
- **Critères reportés à l'itération 15** (D1) : livrés **jusqu'à l'API**, vérifiés de bout en bout quand l'agenda existe : US-020 c2 (tri par disponibilité), US-022 c2 (« disponible avant »), US-023 c1 (volet créneaux). Tant qu'aucune disponibilité n'existe, le tri par défaut retombe sur la distance puis sur le nom ; la fiche n'affiche pas de créneaux. CT-14-002 (partiel), CT-14-006 et CT-14-008 portent ce renvoi ; la matrice aussi.
- **Données fictives** seulement : établissements, praticiens, numéros (`+225 07 00 00 00 xx`) et catalogue CMU de recette (source « recette, fictif », aucune donnée officielle de la CNAM). **Aucune donnée de santé.**
- Sponsorisation et avis exclus (H4) : `sponsored` vaut toujours `false`, aucun écran.

## Prérequis de l'environnement de recette

Mêmes prérequis que le [cahier de l'itération 13](iteration-13.md), « Prérequis de l'environnement de recette » (points 1 à 8 : accès depuis Windows et fichier `hosts`, autorité de recette, OTP lu dans le simulateur de Keycloak, SMS dans Mailpit, comptes professionnels `recette-*`, volets mobiles sur pile locale en Debug). Compléments de cette itération :

1. **Version testée** : commit de la branche `iteration/14_annuaire` et images chargées dans k3s (`deploy/scripts/deploy-local-images.sh --build --restart`) ; reporter le commit dans le tableau « Campagne ». Avant de jouer, dans WSL : `kubectl -n healthy get pods` (tous prêts) et `kubectl -n healthy get jobs` (`migrations` à `Complete`).
2. **Jeu de données D13** (annuaire fictif, créé **par l'API** par les tests de catégorie `Seed` de `Healthy.E2E`, contre l'URL de la Gateway ; idempotent) : dans WSL ou sous Windows, `dotnet test Healthy.E2E/Healthy.E2E.slnx --filter "Category=Seed"` avec l'URL de Gateway de recette ([RUNBOOKS](../../RUNBOOKS.md), « Jeu de données de recette », livré à la tâche 11). Contenu attendu : au moins **6 établissements sur 4 communes** (dont Yopougon), **12 praticiens** dont un sur **deux établissements**, un **suspendu**, un praticien **sans acte**, un acte **avec acompte**, un établissement **conventionné** (CMU) ; quartiers amorcés par la migration (D7, liste validée au point d'arrêt 1). Relever dans le tableau « Campagne » les noms réels créés (le cahier les désigne par leur rôle : « le pédiatre de Yopougon », « le praticien bi-site », « le praticien suspendu », etc.).
3. **Catalogue CMU de recette** : fichier fictif `docs/realisation/recette/donnees/catalogue-cmu-recette.json` (livré à la tâche 8), à importer dans CT-14-014.
4. **Comptes patients** (fictifs, inscription par OTP comme à l'itération 13) : **P1** `+2250700000001` (Aya KOUASSI) et **P2** `+2250700000002` (Yao KOUASSI), inscription complète (profil et consentements) ; le numéro `+2250700000003` ne sert qu'aux tests automatisés d'isolation.
5. **Comptes professionnels** : `recette-admin` (`platform_admin`, import du catalogue CMU, CT-14-014 et CT-14-015) ; `recette-support` (sans droit d'import : refus) ; un professionnel de portail pro pour CT-14-020 (compte du jeu D13 ou `recette-verifier` selon le runbook).
6. **Géolocalisation** : sur le web, autoriser la position dans le navigateur (Edge ou Chrome, page `https://patient.recette.seneya.local`) ; pour des résultats prévisibles, simuler la position à Yopougon (outils de développement, Capteurs : latitude `5.3364`, longitude `-4.0870`). Sur émulateur : position réglée dans les paramètres étendus.
7. **Tuiles de carte** : OpenStreetMap (développement et recette, D12) ; le poste doit joindre `tile.openstreetmap.org`.
8. **Poste** : deux profils de navigateur (patiente connectée / visiteuse anonyme en fenêtre privée), outils de développement ouverts sur l'onglet Réseau pour CT-14-025.
9. **Volets mobiles sur un téléphone Android branché en USB** (étape 8 ; alternative à l'émulateur du prérequis 7 de l'itération 13). Le téléphone n'atteint pas l'Ingress de k3s : il joint la **pile Compose locale** par `adb reverse`, avec une application compilée en **Debug** pour l'hôte `localhost` (`-p:HealthyDevHost=localhost`, ANO-14-07) ; l'APK Release n'est pas concerné.
   1. **Téléphone** : options pour les développeurs et **débogage USB** activés ; brancher, accepter l'empreinte du poste ; sous Windows, `& "$env:ANDROID_HOME\platform-tools\adb.exe" devices` liste l'appareil (`device`, pas `unauthorized`). Accès Internet (Wi-Fi ou données) pour les tuiles OpenStreetMap ; position activée (CT-14-004, 010, 025).
   2. **WSL, arrêter k3s** (ports 80 et 443, ressources) : `sudo systemctl stop k3s && sudo /usr/local/bin/k3s-killall.sh`.
   3. **WSL, démarrer la pile Compose** depuis la copie du dépôt ([environnement-recette-locale.md](environnement-recette-locale.md)), **sans** `HEALTHY_KC_HOSTNAME` (l'émetteur par défaut `http://localhost:8080` est celui que voit le téléphone) : `docker compose -f docker-compose.yml -f docker-compose.full.yml up -d --build`, puis les migrations ([RUNBOOKS](../../RUNBOOKS.md)) ; `curl http://localhost:5160/health` répond.
   4. **Jeu de données D13 sur cette pile** (les données de k3s n'y sont pas) : commande du [RUNBOOKS](../../RUNBOOKS.md), « Jeu de données de recette », avec `E2E__GatewayBaseUrl=http://localhost:5160` ; elle importe aussi le catalogue CMU de recette.
   5. **Redirections** (à refaire après chaque débranchement) : `adb reverse tcp:5160 tcp:5160` (Gateway), `adb reverse tcp:8080 tcp:8080` (Keycloak), `adb reverse tcp:4201 tcp:4201` (web patient, liens partagés) ; `adb reverse --list` les affiche.
   6. **Installer et lancer** l'application : `dotnet build Healthy.Mobile/src/Healthy.Mobile.Patient -f net10.0-android -c Debug -p:HealthyDevHost=localhost -t:Run`.
   7. **Inscrire P1 sur cette pile** (`+2250700000001`) ; le code SMS se lit sur le poste : `http://localhost:8080/realms/patients/sms-simulator/messages?phone=%2B2250700000001`.
   8. **Limite (CT-14-011)** : le lien partagé est `http://localhost:4201/…` ; il s'ouvre sur ce téléphone (redirection active), pas chez un destinataire. Vérifier la forme du lien et le partage natif (WhatsApp ou SMS) ; l'ouverture sans compte est déjà prouvée sur le web.
   9. **Après les volets mobiles** : `docker compose -f docker-compose.yml -f docker-compose.full.yml down` (sans `-v`), `sudo systemctl start k3s`, attendre les pods prêts, puis le smoke test ; `adb reverse --remove-all`.

## Jeu de données et ordre de jeu

| Étape | Cas | Compte(s) |
| --- | --- | --- |
| 0 | Préparation : jeu D13 (prérequis 2), P1 et P2 inscrites, état initial du catalogue CMU (rien d'importé) | `recette-admin`, P1, P2 |
| 1 | CT-14-001, 002, 003 | visiteuse anonyme |
| 2 | CT-14-004, 005 | anonyme, mobile |
| 3 | CT-14-008, 009 | anonyme |
| 4 | CT-14-010, 011 | anonyme, mobile |
| 5 | CT-14-012 (puis CT-14-003 volet « dépublication » si non joué) | P1 |
| 6 | CT-14-014 (avant import puis import), CT-14-015 | `recette-admin`, `recette-support`, P1 |
| 7 | CT-14-020, 025 | tous |
| 8 | Volets mobiles (prérequis 9 sur téléphone en USB, ou prérequis 7 de l'itération 13 sur émulateur) : CT-14-004, 010, 011, 012, 014, 020, 025 | pile locale |
| 9 | CT-14-022 (manuel), CT-14-024 | après la tâche 12 et la fusion |

## Cas de test

| CT | Cas | Couvre | Tâche | Type | Profil | Test automatisé ou procédure | Statut |
| --- | --- | --- | --- | --- | --- | --- | --- |
| CT-14-001 | « pediatre » sans accent et avec une faute légère trouve les pédiatres ; recherche par nom et par établissement | US-020 c1, RG-023 | 4, 5, 9 | Auto (intégration PostgreSQL) + Manuel | Visiteuse | Tests d'intégration de la recherche (`unaccent`, `pg_trgm`, seuil de similarité en configuration) ; Vitest `SearchComponent` ; pas-à-pas « Recherche » | OK (web, 18/12/2026, après ANO-14-01 et ANO-14-02) |
| CT-14-002 | Commune Yopougon : seuls les résultats de Yopougon ; quartier ; tri par distance tant qu'aucune disponibilité (D1) | US-020 c2 (partiel, D1), RG-021, RG-022 | 5, 9 | Auto (intégration) + Manuel | Visiteuse | Intégration : filtre par `communeCode` et `neighbourhoodCode`, tri de repli distance puis nom ; pas-à-pas « Recherche ». **Tri par disponibilité : vérifié à l'itération 15** | OK (web, 18/12/2026, après ANO-14-01 et ANO-14-02) ; tri par disponibilité : itération 15 |
| CT-14-003 | Praticien suspendu, vérification retirée, établissement non publié, praticien sans acte : absents | US-020 c3, RG-020 | 4, 5 | Auto (intégration, contrat d'événement) + Manuel | Visiteuse, administrateur | Intégration de la projection (un événement de Staff, Compliance ou Directory retire les lignes) ; pas-à-pas « Recherche » (praticien suspendu du jeu D13 absent) | OK (web, 18/12/2026, après ANO-14-01 et ANO-14-02 ; volet « dépublication » le 21/12/2026) |
| CT-14-004 | Autour de moi : distance par résultat, rayon par défaut 5 km, bornes 1 à 50 ; refus de la géolocalisation : choix de la commune | US-021, RG-022 | 5, 9, 10 | Auto (API, intégration) + Manuel (mobile, web) | Visiteuse | API : `400` `directory.invalid_search` (rayon hors bornes, `lat` sans `lon`, `sort=distance` sans position) ; intégration : `distanceMeters` seulement avec une position ; Core mobile (géolocalisation refusée) ; pas-à-pas « Autour de moi » | OK (web, 18/12/2026 ; mobile, 21/12/2026) |
| CT-14-005 | Filtres combinés (CMU, tarif maximal, mode, sexe, spécialité) : tous les résultats satisfont tous les filtres | US-022 c1, RG-024 | 5, 9 | Auto (intégration) + Manuel | Visiteuse | Intégration des combinaisons de filtres ; pas-à-pas « Filtres » | OK (web, 18/12/2026) |
| CT-14-006 | « Disponible avant » et tri par disponibilité sur des valeurs posées par `appointment.slots-changed` (événement publié par le test) | US-022 c2, RG-021 (jusqu'à l'API, D1) | 4, 5 | Auto (intégration RabbitMQ) | Sans objet | Intégration : événement publié par le test, `next_available_at` posée, `availableBefore` et `sort=availability` ; **vérifié de bout en bout à l'itération 15** | Auto (jusqu'à l'API) |
| CT-14-007 | Pagination par 20, `fields` réduit ; un praticien multi-sites n'occupe qu'une ligne | RG-027, D5 | 5 | Auto (API, intégration) | Sans objet | API et intégration : page de 20, `fields` réduit, regroupement par praticien (site le plus proche, ou premier par nom sans position ; règle précisée à l'itération 16, ANO-16-003) | Auto |
| CT-14-008 | Fiche praticien : deux établissements et leurs lieux, actes, tarif « à partir de », acompte, badge vérifié ; fiche non publiée : `404` | US-023 (hors créneaux, D1), RG-025, RG-026 | 5, 9 | Auto (API, intégration) + Manuel | Visiteuse | API : `getProfessionalPublicProfile`, `404` `directory.not_found` ; pas-à-pas « Fiche praticien ». **Créneaux : vérifiés à l'itération 15** (la fiche n'en affiche pas) | OK (web, 21/12/2026) |
| CT-14-009 | Fiche établissement : sites, horaires, point de repère, moyens de paiement, praticiens publiés | US-024 | 5, 9 | Auto (API) + Manuel | Visiteuse | API : `getEstablishmentPublicProfile` ; pas-à-pas « Fiche établissement » | OK (web, 21/12/2026) |
| CT-14-010 | Itinéraire : application de cartes ouverte sur le site ; sans position : adresse et point de repère copiés | US-025 | 9, 10 | Manuel (mobile, web) | Visiteuse | Pas-à-pas « Itinéraire et partage » ; Vitest et Core (construction du lien `geo:` et du lien de cartes en ligne) | OK (web et mobile, 21/12/2026) |
| CT-14-011 | Partage par WhatsApp ou SMS : le destinataire ouvre la fiche sur le web patient sans compte | US-026 | 9, 10 | Manuel | Visiteuse | Pas-à-pas « Itinéraire et partage » (lien `HEALTHY_PATIENT_WEB_BASE_URL`, sans aperçu de lien : limite connue D11) | OK (web et mobile, 21/12/2026) |
| CT-14-012 | Favoris : ajout, retrait, 51e refusé avec un message, doublon refusé ; favori dépublié grisé « Indisponible » | US-027, RG-028 | 7, 9, 10 | Auto (Domain, API, intégration) + Manuel | Patiente | Domain et API : `409` `patient.favorite_limit_reached`, `patient.favorite_already_exists`, `Idempotency-Key` de `addFavorite`, `available = false` ; pas-à-pas « Favoris » | OK (web et mobile, 21/12/2026) |
| CT-14-013 | Isolation des favoris : un patient ne lit ni ne retire ceux d'un autre (RLS, test croisé) | P4, D8 | 7 | Auto (intégration) | Sans objet | Test croisé entre deux patients sur `favorites` (RLS par `app.patient_id`, `404` pour la cible d'un autre) | Auto |
| CT-14-014 | Catalogue CMU : import par l'administrateur de la plateforme (aperçu, confirmation, historique), date affichée ; avant import : message ; import invalide refusé ; refus sans `platform_admin` ; action au journal d'audit | US-028, RG-029, D9 | 8, 9, 10 | Auto (API, intégration) + Manuel (back-office, web, mobile) | Administrateur, support, patiente | API : `adminImportCoverageCatalog` (atomicité, version en vigueur, `400` `compliance.invalid_coverage_catalog`, `403` sans rôle), `404` `compliance.coverage_catalog_missing` avant import, ligne `admin_audit_log` ; Vitest `CoverageCatalogComponent` ; pas-à-pas « Catalogue CMU » | OK (web, 21/12/2026 ; étape 1 non rejouable, prouvée par les tests) ; mobile OK (21/12/2026) |
| CT-14-015 | Établissement conventionné : filtre « CMU acceptée » et mention sur la fiche après import | US-022, D9 | 4, 5, 8, 9 | Auto (intégration) + Manuel | Visiteuse | Intégration : `compliance.coverage-catalog-imported` consommé, `accepts_cmu` recalculé ; pas-à-pas « Catalogue CMU » (suite) | OK (web, 21/12/2026) |
| CT-14-016 | Projection : rejeu des événements sans effet de bord, reconstruction complète identique, ordre des événements indifférent | D3, D4 | 4 | Auto (intégration) | Sans objet | Rejeu, permutation des événements, commande `rebuild-search` (idempotente) comparée à l'état courant | Auto |
| CT-14-017 | Matrice des politiques des routes nouvelles ou servies (anonyme, patient, autre patient : `404`, professionnel, administrateur) ; égalité `x-policy` ; limitation de débit des routes anonymes | POL-100, POL-120, POL-192 | 3, 5, 6, 7, 8 | Auto (API, `ContractCoverageTests`, Gateway) | Sans objet | `ContractCoverageTests` (Directory, Patient, Compliance, `Healthy.Gateway.Tests`), `PolicyCoverageTests` (`Healthy.Shared.Web.Tests`), test de limitation de débit des routes anonymes | Auto |
| CT-14-018 | Contrats d'événements : `staff.professional-profile-changed`, `directory.listing-changed`, `compliance.coverage-catalog-imported` conformes à leur fiche (classification `public`, aucune adresse ni téléphone) | Catalogue § 6 | 3, 4, 7, 8 | Auto (tests de contrat) | Sans objet | `PlatformEventContractTests` (`Healthy.Shared.ArchitectureTests`) ; tests de contrat côté consommateurs (Directory, Patient) | Auto |
| CT-14-019 | Parcours de bout en bout : recherche anonyme, fiche, connexion, favori, dépublication puis favori indisponible ; cas anonymes `search` et fiches rétablis | US-020 à 027 | 6, 11 | Auto (E2E) | Sans objet | `Healthy.E2E` : `PlatformJourneyE2ETests.Given_NewProfessional_When_RunningJourney32_Then_TheEstablishmentIsPublished` (étape 12 : recherche anonyme et fiches ; étape 13 : favori, dépublication, favori indisponible, REV-14-004) | Auto |
| CT-14-020 | Écrans `patient-web`, application Patient (données réduites, hors connexion), back-office (catalogue CMU), portail pro (carte du site, quartiers) : lisibles, états vides et erreurs traduits, `fr` et `en` | Spécifications § 4, D10, D12 | 8, 9, 10 | Manuel | Tous | Pas-à-pas « Écrans et mobile » | OK (web et mobile, 21/12/2026) |
| CT-14-025 | Carte des résultats (web et mobile) : marqueurs de la page, position de l'utilisatrice si autorisée, aperçu puis fiche ; carte de la fiche ; en mode « données réduites », aucune tuile chargée (constat réseau) | D12 | 9, 10 | Auto (Vitest, Core) + Manuel | Visiteuse | Vitest du composant de carte partagé, tests Core (sélection des marqueurs, mode réduit) ; pas-à-pas « Cartes » | OK (web et mobile, 21/12/2026) |
| CT-14-021 | Performance de la recherche sur le jeu de recette (D5) : temps relevé et consigné | D5 | 5 | Auto (mesure) | Sans objet | Mesure sur 2 000 entrées, objectif moins de 300 ms côté service, `EXPLAIN` consigné dans la note | Auto |
| CT-14-022 | Keycloak 26 : connexion par OTP SMS (thème `seneya`), inscription, enrôlement TOTP, synchronisation des claims (`healthy-staff-admin`, `healthy-patient-admin`), audience `healthy-api` | D14 | 12 | Auto (JUnit, intégration, E2E) + Manuel | Patiente, professionnel | `./mvnw -B clean verify` (32 tests d'intégration du fournisseur), intégrations Staff et Patient sur Keycloak réel, E2E ; pas-à-pas « Keycloak 26 » | Auto : 32 sur 32, Staff 45, Patient 90, E2E 40 (18/12/2026) ; manuel : OK (web, 21/12/2026) |
| CT-14-023 | Toutes les images publiées après un scan Trivy vert, Keycloak compris | D14 | 12, 13 | Auto (`images.yml`) | Sans objet | Jobs `scan` et `publish` de `images.yml` (aucune vulnérabilité, Keycloak 26.8.3 compris) | Auto (après la fusion) |
| CT-14-024 | Reprise de CT-13-026 partie 1 : Flux amorcé, digests mis à jour sur `deploy/recette`, Job de migrations, smoke test vert | D15 | 13 | Manuel (constat) + Auto (smoke test) | Utilisateur (accès au cluster) | `deploy/scripts/smoke-recette.sh` ; pas-à-pas « Flux » | À jouer après la fusion |

## Pas-à-pas des cas manuels

Libellés en français (bascule `en` par le sélecteur **Langue**). Règles des itérations 12 et 13 à constater partout : formulaires affichés à la demande, messages visibles sans défilement, champs obligatoires signalés, libellés et erreurs traduits, couleurs de la charte uniquement. Un écart se note dans « Campagne » (`ANO-14-xxx`) et se décrit dans « Anomalies ». Les libellés d'écran exacts sont ceux des spécifications § 4 ; à ajuster ici après la réalisation des tâches 9 et 10.

### Recherche (CT-14-001, 002, 003 ; étape 1, visiteuse anonyme)

| # | Action | Résultat attendu |
| --- | --- | --- |
| 1 | Fenêtre privée : ouvrir `https://patient.recette.seneya.local` puis la recherche | Accessible **sans connexion** ; champ unique et raccourcis de spécialités |
| 2 | Saisir `pediatre` (sans accent) | **CT-14-001** : les pédiatres du jeu D13 sont listés (carte : nom, spécialité, commune, tarif « à partir de », badge vérifié) |
| 3 | Saisir `pediatrre` (faute légère) | Les mêmes pédiatres sont trouvés |
| 4 | Saisir le nom d'un praticien du jeu, puis le nom d'un établissement | Le praticien, puis les praticiens et fiches de l'établissement, sont trouvés |
| 5 | Filtre Commune `Yopougon` | **CT-14-002** : seuls des résultats de Yopougon ; choisir ensuite un quartier : seuls les résultats du quartier |
| 6 | Sans position ni disponibilité : lire l'ordre | Ordre par nom (repli D1, aucune disponibilité) ; avec une position : par distance |
| 7 | Chercher le praticien suspendu, celui dont la vérification est retirée (si créé), celui sans acte, un établissement non publié | **CT-14-003** : aucun n'apparaît, ni dans la liste ni par son nom |
| 8 | Recherche sans résultat (`zzzz`) | État « aucun résultat » proposant d'élargir le rayon ou la commune |

### Autour de moi (CT-14-004 ; étape 2)

| # | Action | Résultat attendu |
| --- | --- | --- |
| 1 | **Autour de moi**, autoriser la position (prérequis 6) | Résultats avec la **distance** de chaque praticien ; rayon par défaut **5 km** |
| 2 | Régler le rayon à 1 puis 50 km | Les résultats changent ; valeurs hors 1 à 50 impossibles ou refusées avec un message traduit |
| 3 | Recharger en **refusant** la position | Message et proposition de choisir une commune ; aucun blocage |
| 4 | Mobile : même parcours ; autorisation demandée à l'usage | Distance affichée ; refus : choix de la commune |

### Filtres (CT-14-005 ; étape 2)

| # | Action | Résultat attendu |
| --- | --- | --- |
| 1 | Combiner : CMU acceptée, tarif maximal (ex. 15 000 XOF), mode (cabinet ou téléconsultation), sexe, spécialité | **Tous** les résultats satisfont **tous** les filtres (vérifier chaque carte et ouvrir deux fiches) |
| 2 | Retirer un filtre à la fois | La liste s'élargit à chaque retrait ; pagination par 20 (RG-027) |

### Fiche praticien et fiche établissement (CT-14-008, 009 ; étape 3)

| # | Action | Résultat attendu |
| --- | --- | --- |
| 1 | Ouvrir la fiche du praticien bi-site | **CT-14-008** : badge vérifié ; deux établissements avec leurs lieux (adresse, point de repère, horaires) ; actes avec durée et tarif ; l'acte avec acompte l'indique ; tarif « à partir de » ; **aucun créneau** (D1, itération 15) |
| 2 | Ouvrir l'adresse d'une fiche d'un praticien suspendu (lien direct ou ancien favori) | Fiche **introuvable** (`directory.not_found`), message traduit |
| 3 | Ouvrir la fiche d'un établissement | **CT-14-009** : sites, horaires, point de repère, moyens de paiement, praticiens publiés (lien vers leur fiche) ; mention « CMU acceptée » si conventionné (après CT-14-015) |

### Itinéraire et partage (CT-14-010, 011 ; étape 4)

| # | Action | Résultat attendu |
| --- | --- | --- |
| 1 | Fiche d'un site avec position : **Itinéraire** | **CT-14-010** : lien vers l'application de cartes (mobile : `geo:` ou `Map.OpenAsync` centré sur le site ; web : carte en ligne) |
| 2 | Fiche d'un site **sans** position | Adresse et point de repère **copiés** dans le presse-papiers, avec confirmation |
| 3 | **Partager** : mobile, partage natif (WhatsApp ou SMS) ; web : **Copier le lien** | **CT-14-011** : le lien est de la forme `<HEALTHY_PATIENT_WEB_BASE_URL>/…` vers la fiche **publique** |
| 4 | Ouvrir ce lien dans une fenêtre privée, sans compte | La fiche s'affiche sans connexion (aucun aperçu de lien dans WhatsApp : limite connue D11) |

### Favoris (CT-14-012 ; étape 5, P1)

| # | Action | Résultat attendu |
| --- | --- | --- |
| 1 | Anonyme, tenter d'ajouter un favori | Invitation à se connecter ; après connexion (P1), le favori est proposé de nouveau |
| 2 | P1 : ajouter un praticien et un établissement aux favoris ; **Mes favoris** | Les deux sont listés ; ajout répété : refus « déjà dans vos favoris » (`patient.favorite_already_exists`) |
| 3 | Retirer un favori | Il disparaît de la liste |
| 4 | Ajouter des favoris jusqu'à 50 (jeu D13 puis scénario automatisé, ou script de l'API), tenter le 51e | Refus traduit (`patient.favorite_limit_reached`), message visible |
| 5 | `recette-admin` suspend le praticien favori (ou dépublie l'établissement) ; P1 recharge **Mes favoris** | Le favori est **grisé « Indisponible »** (`available = false`) et non cliquable vers une fiche ; il peut être retiré |

### Catalogue CMU (CT-14-014, 015 ; étape 6)

**Format du fichier** (schéma `CoverageCatalogImport` de l'[OpenAPI](../../api-reference/openapi.yaml)) : un objet JSON en UTF-8, qui remplace en entier la version en vigueur.

| Champ | Type | Règle |
| --- | --- | --- |
| `source` | texte | Obligatoire, 1 à 200 caractères ; affiché dans l'aperçu et l'historique |
| `referenceDate` | date `AAAA-MM-JJ` | Obligatoire, non future |
| `coveredServices` | tableau | Au moins une prestation ; chacune : `code` (texte, unique dans le fichier), `label` (texte), `patientShareRate` (nombre de 0 à 1 : part restant à la charge du patient, `0.2` = 20 %) |
| `conventionedEstablishmentIds` | tableau d'UUID | Obligatoire (éventuellement vide) ; identifiants uniques d'établissements de la recette, sinon le filtre « CMU acceptée » ne trouve rien (CT-14-015) |

```json
{
  "source": "FICTIF - jeu de recette Seneya, sans valeur officielle (aucune donnée de la CNAM)",
  "referenceDate": "2026-12-01",
  "coveredServices": [
    { "code": "FICT-CONSULT-GEN", "label": "[Fictif] Consultation de médecine générale", "patientShareRate": 0.1 }
  ],
  "conventionedEstablishmentIds": ["<UUID d'un établissement de la recette>"]
}
```

Toute règle non respectée renvoie `400` `compliance.invalid_coverage_catalog` et aucune version n'est créée. Fichiers : [`catalogue-cmu-recette.json`](donnees/catalogue-cmu-recette.json) (identifiants d'établissements fictifs : le jeu de données D13 les remplace à l'import ; pour un dépôt manuel, y reporter ceux de la recette) et [`catalogue-cmu-invalide.json`](donnees/catalogue-cmu-invalide.json) (aucune prestation, étape 3). Identifiants des établissements conventionnés en vigueur : `GET https://api.recette.seneya.local/api/v1/coverage/catalog` (anonyme), champ `conventionedEstablishmentIds`.

| # | Action | Résultat attendu |
| --- | --- | --- |
| 1 | P1, **Couverture CMU** (avant tout import) | Message « référentiel absent » (`compliance.coverage_catalog_missing`), sans erreur technique. **Non rejouable sur la recette du 21/12/2026** : le jeu de données D13 a importé le catalogue le 18/12 ; prouvé par les tests automatisés (Compliance : `CoverageControllersTests.Given_NoCatalog_When_Reading_Then_NotFound`, `CoverageCatalogQueriesTests.Given_NoCatalogImported_When_Reading_Then_NotFoundWithStableCode` ; web patient : `cmu-coverage.component.spec.ts` ; mobile : `CoverageViewModelTests.Given_NoCatalogImported_When_Loading_Then_AMissingMessageIsShownNotAnError`) |
| 2 | `recette-support`, back-office, écran **Catalogue CMU** | Accès refusé (rôle `platform_admin` requis) |
| 2 bis | `recette-admin`, **Catalogue CMU** : ouvrir **Format attendu du fichier** | Chaque champ et sa règle, puis un exemple (ANO-14-05) |
| 3 | `recette-admin`, **Catalogue CMU** : déposer un fichier **invalide** (JSON mal formé ou sans prestation) | Refus avec message traduit (`compliance.invalid_coverage_catalog`) ; aucune version créée |
| 4 | Déposer `catalogue-cmu-recette.json` | **Aperçu** : nombre de prestations et d'établissements ; source « recette, fictif » visible ; **Confirmer** |
| 5 | Historique | Une version, avec source, date de référence, date d'import, auteur |
| 6 | Réimporter une seconde version | L'ancienne est conservée dans l'historique ; la nouvelle est en vigueur |
| 7 | Journal d'audit (`kubectl -n healthy exec` sur Compliance ou requête du [RUNBOOKS](../../RUNBOOKS.md), « Journal d'audit ») | Une action d'administration par import, avec l'auteur |
| 8 | P1, **Couverture CMU** (web puis mobile) | Prestations couvertes, part restant à la charge, établissements conventionnés et **date de mise à jour** |
| 9 | **CT-14-015** : recherche avec le filtre **CMU acceptée** | Seuls les établissements conventionnés (et leurs praticiens) ; la fiche porte la mention |

### Cartes (CT-14-025 ; étape 7)

| # | Action | Résultat attendu |
| --- | --- | --- |
| 1 | Recherche, bascule **Liste / Carte** | Marqueurs des résultats **de la page courante** ayant une position ; marqueur de la position de l'utilisatrice si autorisée |
| 2 | Toucher un marqueur | Aperçu, puis la fiche |
| 3 | Fiche : carte du site | Le site est centré ; attribution des tuiles visible |
| 4 | Activer **Données réduites** (mobile : paramètre de l'application) ; outils de développement, onglet Réseau | **Carte désactivée** (liste seule) ; **aucune requête de tuile** vers le fournisseur (constat réseau) ; images à la demande |
| 5 | Hors connexion (mobile, mode avion) | Derniers résultats et favoris du cache, marqués « hors connexion » ; pas de carte |

### Écrans et mobile (CT-14-020 ; étape 7 puis 8)

| # | Action | Résultat attendu |
| --- | --- | --- |
| 1 | `patient-web` : recherche, fiches, couverture accessibles sans connexion ; favoris et profil derrière la connexion | Routage public correct ; états vides et erreurs traduits en `fr` et `en` |
| 2 | Back-office : écran **Catalogue CMU** | Lisible, fil d'Ariane, états vides |
| 3 | Portail pro : écran d'un site | Position fixée **sur la carte** ou par **Utiliser ma position** ; quartier proposé dans la liste de la commune (liste D7) ; enregistrement puis la position apparaît dans la recherche patient |
| 4 | Application Patient (pile locale, Debug) : recherche, fiche, favoris, couverture, itinéraire, partage ; gros caractères et plein soleil | Lisible ; rôles de la charte seulement ; messages traduits |

### Keycloak 26 (CT-14-022 ; étape 9)

| # | Action | Résultat attendu |
| --- | --- | --- |
| 1 | Patient : connexion par numéro et OTP (code lu au simulateur) ; thème `seneya` | Parcours complet, thème Seneya affiché, jeton avec `patient_id` après inscription |
| 2 | Inscription d'un nouveau numéro fictif | Compte créé |
| 3 | Professionnel : connexion, enrôlement TOTP à la première connexion | Parcours complet ; jeton d'audience `healthy-api` |
| 4 | Création d'un professionnel (invitation) ou changement de téléphone patient | Claims synchronisés (`professional_id`, `establishments`, `patient_id`) |

### Flux (CT-14-024 ; étape 9, après la fusion)

Procédure : [RUNBOOKS](../../RUNBOOKS.md), « Cluster de recette k3s et Flux ». L'utilisateur amorce Flux, puis constate : digests mis à jour sur `deploy/recette` (jamais `develop`), application par Flux, Job `migrations` à `Complete`, `bash deploy/scripts/smoke-recette.sh https://api.recette.seneya.local` vert. Le constat clôt CT-13-026 partie 1 et l'itération 13.

## Campagne

| CT | Date | Version testée | Testeur | Résultat | Anomalie | Commentaire |
| --- | --- | --- | --- | --- | --- | --- |
| CT-14-001 | 18/12/2026 | `9d30e31` (image locale `patient-web`) | Utilisateur | OK (web) | ANO-14-01, ANO-14-02 (corrigées) | Rejoué après redéploiement de `patient-web` |
| CT-14-002 | 18/12/2026 | idem | Utilisateur | OK (web) | ANO-14-01, ANO-14-02 (corrigées) | Tri par disponibilité reporté à l'itération 15 (D1) |
| CT-14-003 | 18/12/2026 | idem | Utilisateur | OK (web) | ANO-14-01, ANO-14-02 (corrigées) | |
| CT-14-004 | 18/12/2026 | idem | Utilisateur | OK (web) | | Volet mobile à jouer |
| CT-14-005 | 18/12/2026 | idem | Utilisateur | OK (web) | | |
| CT-14-008 | 21/12/2026 | `c02fe15` (image locale `patient-web`) | Utilisateur | OK (web) | ANO-14-03, ANO-14-04 (corrigées) | Rejoué après correction des cartes ; aucun créneau (D1, itération 15) |
| CT-14-009 | 21/12/2026 | idem | Utilisateur | OK (web) | ANO-14-03, ANO-14-04 (corrigées) | Rejoué après correction des cartes |
| CT-14-010 | 21/12/2026 | idem | Utilisateur | OK (web) | | Volet mobile à jouer |
| CT-14-011 | 21/12/2026 | idem | Utilisateur | OK (web) | | Volet mobile à jouer ; sans aperçu de lien (limite connue D11) |
| CT-14-012 | 21/12/2026 | idem | Utilisateur | OK (web) | | Volet mobile à jouer |
| CT-14-003 | 21/12/2026 | idem | Utilisateur | OK (web) | | Volet « dépublication » : praticien suspendu pendant CT-14-012, absent de la recherche, fiche introuvable (`directory.not_found`) |
| CT-14-014 | 21/12/2026 | `1f86e02` (image locale `backoffice`) | Utilisateur | OK (web) | ANO-14-05 (corrigée) | Étape 1 non rejouable (catalogue déjà importé par le jeu D13), prouvée par les tests ; volet mobile à jouer |
| CT-14-015 | 21/12/2026 | idem | Utilisateur | OK (web) | | |
| CT-14-025 | 21/12/2026 | `8cf2b65` (image locale `patient-web` reconstruite avec le correctif d'ANO-14-06  ; autres images inchangées) | Utilisateur | OK (web) | ANO-14-06 (corrigée) | Rejoué après redéploiement de `patient-web` (bascule Liste / Carte vérifiée) ; volet mobile à jouer |
| CT-14-022 | 21/12/2026 | `1f86e02` (images locales) | Utilisateur | OK (web) | | |
| CT-14-020 | 21/12/2026 | `1f86e02` (images locales) | Utilisateur | OK (web) | | Écrans web (patient, back-office, portail pro) ; application Patient à jouer |
| CT-14-004 | 21/12/2026 | `3b48628` (application Patient Debug (`-p:HealthyDevHost=localhost`), pile Compose locale, téléphone Xiaomi M2007J20CG en USB) | Utilisateur | OK (mobile) | ANO-14-08 à 11 (corrigées pendant la séance) | Volet mobile |
| CT-14-010 | 21/12/2026 | idem | Utilisateur | OK (mobile) | | Volet mobile |
| CT-14-011 | 21/12/2026 | idem | Utilisateur | OK (mobile) | | Volet mobile ; lien `http://localhost:4201/…` sur la pile locale (prérequis 9, point 8) |
| CT-14-012 | 21/12/2026 | idem | Utilisateur | OK (mobile) | | Volet mobile |
| CT-14-025 | 21/12/2026 | `28fc63e` (idem, dernier correctif de la séance) | Utilisateur | OK (mobile) | ANO-14-12, ANO-14-13 (corrigées pendant la séance) | Volet mobile : bascule Liste / Carte, vue active marquée, panneau sans défilement en vue carte ; étape 4 (« Données réduites » : carte désactivée, liste seule) OK |
| CT-14-014 | 21/12/2026 | `28fc63e` (idem) | Utilisateur | OK (mobile) | | Volet mobile : écran « Couverture CMU » (étape 8) |
| CT-14-020 | 21/12/2026 | `28fc63e` (idem) | Utilisateur | OK (mobile) | | Volet mobile : écrans de l'application Patient (données réduites, hors connexion, états vides et erreurs, `fr` et `en`) |

## Anomalies

| Anomalie | CT | Constat | Cause | Correction | Statut |
| --- | --- | --- | --- | --- | --- |
| ANO-14-01 | CT-14-001, 002, 003 | Le bouton de bascule vers la carte affiche la clé `directory.search.map` | `directory.search.map` est un groupe de clés, sans texte propre | Clé `directory.search.map.label` (fr, en) ; test du libellé (commit `8d532ba`) | Corrigée, vérifiée le 18/12/2026 |
| ANO-14-02 | CT-14-001, 002, 003 | Après un rechargement de `/search`, les libellés des listes déroulantes des filtres chevauchent la valeur affichée | Libellé d'un `select matNativeControl` non flottant tant que les traductions ne sont pas chargées | `floatLabel="always"` sur les six listes ; test rouge puis vert (commit `9d30e31`) | Corrigée, vérifiée le 18/12/2026 |
| ANO-14-03 | CT-14-008, 009 | Les cartes des fiches restent grises : « La carte n’a pas pu être chargée » | Bundle de production : `import('leaflet')` n'expose que `default`, `leaflet.map` est indéfini | `leafletFrom` dans `LeafletLoader` ; test rouge puis vert (commit `c02fe15`) | Corrigée, vérifiée le 21/12/2026 |
| ANO-14-04 | CT-14-008, 009 | Le cadre de la carte et son message débordent de la fiche du site | Hôte de la carte limité à 16rem, canevas d'au moins 20rem | Hauteur fixe retirée de `site-card` (commit `c02fe15`) | Corrigée, vérifiée le 21/12/2026 |
| ANO-14-05 | CT-14-014 | L'écran « Catalogue CMU » ne présente pas le format du fichier JSON attendu | Évolution : seules les erreurs de dépôt évoquaient le format | Panneau « Format attendu du fichier » (champs, règles, exemple valide) ; tests rouges puis verts | Corrigée, vérifiée le 21/12/2026 |
| ANO-14-06 | CT-14-025 | Les boutons « Liste » et « Carte » se ressemblent : rien n'indique la vue affichée | Les deux boutons en contour ; la vue active n'était signalée que par `aria-pressed` (lecteurs d'écran) | Bouton de la vue active rempli, l'autre en contour (`[matButton]`) ; tests rouges puis verts | Corrigée, vérifiée le 21/12/2026 |
| ANO-14-07 | Volets mobiles | L'application Patient en Debug ne joint aucune pile depuis un téléphone réel | Adresses de Debug figées sur `10.0.2.2` (hôte de l'émulateur) et clair admis vers cet hôte seulement | Hôte de Debug choisi à la compilation (`-p:HealthyDevHost=localhost`), clair admis vers `localhost` en Debug, `adb reverse` (prérequis 9) ; tests rouges puis verts | Corrigée, vérifiée le 21/12/2026 (téléphone) |
| ANO-14-08 | CT-14-020, 004 (mobile) | Recherche mobile : le panneau de recherche ne prend pas toute la hauteur de l'écran ; il faut le faire défiler pour en voir le bas | Panneau dans une zone défilante plafonnée à 320 (`MaximumHeightRequest`), le reste de l'écran réservé à la liste, même vide | Vue liste : panneau en en-tête de la liste, qui défile d'un seul tenant ; vue carte : panneau déplacé au-dessus de la carte ; tests rouges puis verts (`SearchPageLayoutTests`) | Corrigée, vérifiée le 21/12/2026 (téléphone) |
| ANO-14-09 | CT-14-020 (mobile) | Recherche mobile : sous le champ, seuls « Rechercher » et « Autour de moi » sont visibles en entier ; « Filtres » est coupé | Rangées de boutons en `HorizontalStackLayout`, qui ne passe jamais à la ligne (même défaut : « Liste / Carte / Couverture CMU », « Favori / Partager » des fiches) | Rangées de plusieurs boutons en `FlexLayout` avec `Wrap="Wrap"` (4 rangées) ; règle `ButtonRowLayoutTests` sur tout le XAML mobile, rouge puis verte | Corrigée, vérifiée le 21/12/2026 (téléphone) |
| ANO-14-10 | CT-14-008, 009 (mobile) | **Bloquante** : un clic sur un praticien des résultats arrête l'application | `AmbiguousMatchException` : la propriété de navigation `Id` (texte) des fiches praticien et établissement masque `Element.Id` (Guid) ; Shell l'affecte par réflexion et trouve deux propriétés | Propriété renommée `ProfileId` (clé de navigation `id` inchangée) sur les deux fiches ; règle `QueryPropertyTests` (aucune propriété de navigation ne porte le nom d'un membre hérité de la page), rouge puis verte | Corrigée, vérifiée le 21/12/2026 (téléphone) |
| ANO-14-11 | CT-14-008, 009, 025 (mobile) | **Bloquante** : après ANO-14-10, l'ouverture d'une fiche (et de toute carte) arrête l'application | `HandlerNotFoundException` pour `SKGLView` : la surface SkiaSharp des cartes Mapsui n'est pas enregistrée au démarrage (`UseSkiaSharp()` absent) | `UseSkiaSharp()` dans `MauiProgram` ; règle `MapHostingTests` (une application qui référence Mapsui appelle `UseSkiaSharp()`), rouge puis verte | Corrigée, vérifiée le 21/12/2026 (téléphone) |
| ANO-14-12 | CT-14-025 (mobile) | **Bloquante** : un clic sur « Carte » (ou « Liste » après la carte) arrête l'application | Régression d'ANO-14-08 : le panneau de recherche était déplacé de l'en-tête de la liste vers un hôte au-dessus de la carte ; sa vue Android restait attachée à l'ancien parent (`The specified child already has a parent`) | Le panneau ne change plus de parent : il reste en en-tête de la liste ; en vue carte, la liste n'a plus de résultats et garde un tiers de l'écran, la carte deux tiers (hauteurs des lignes) ; `SearchPageLayoutTests` complété, rouge puis vert | Corrigée, vérifiée le 21/12/2026 |
| ANO-14-13 | CT-14-025 (mobile) | Mineure : les boutons « Liste » et « Carte » ont la même apparence (pas de vue active visible, contrairement au web après ANO-14-06) ; en vue carte, une partie du panneau de recherche défile dans un tiers de l'écran | Style fixe des deux boutons ; hauteur de la liste fixée au tiers de l'écran en vue carte, quelle que soit la taille du panneau | Bouton de la vue active en style principal (rempli), l'autre en style secondaire, indication « Vue affichée » pour les lecteurs d'écran ; en vue carte, panneau allégé (titre, interrupteur « données réduites » et bouton « Couverture CMU » affichés en vue liste seulement) à sa hauteur naturelle, la carte gardant au moins 240 unités (`SearchMapLayout`), et la carte le reste ; `SearchMapLayoutTests` et `SearchPageLayoutTests`, rouges puis verts. Premier essai (panneau complet plafonné à 60 %) : défilement persistant sur le téléphone de test | Corrigée, vérifiée le 21/12/2026 |

Détail : [note de l'itération 14](../implementation-notes/iteration-14.md), sections « Retour de recette ».
