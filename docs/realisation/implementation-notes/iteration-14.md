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
