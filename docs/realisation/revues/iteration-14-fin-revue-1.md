# Iteration 14 - Fin d'itération (taches 1 a 12 et 13 Step 1) - Revue 1

**Base** : `65457a0` (commit du plan, exclu) ; périmètre : `git diff 65457a0..HEAD`, soit 18 commits de `1538c24` à `b84a7c6` (points d'arrêt 1 à 5) ; arbre de travail propre · **Relecteur** : sous-agent relecteur · **Verdict** : Corrections requises (aucun Bloquant, 4 Majeurs, 6 Mineurs)

> Revue réalisée le 18/12/2026 sur la branche `iteration/14_annuaire`, en contexte vierge. C'est la revue unique de fin d'itération.
>
> - **Références** :
>   - plan `planning/iteration-14-annuaire.md` (D1 à D17, Tasks 1 à 13, critères d'acceptation 1 à 10) ;
>   - note `docs/realisation/implementation-notes/iteration-14.md`, vérifiée contre le code ;
>   - cahier `docs/realisation/recette/iteration-14.md` et matrice `docs/realisation/recette/matrice-tracabilite.md` ;
>   - `CLAUDE.md`, `docs/api-reference/openapi.yaml`, `docs/events/catalogue-evenements.md` (§ 4 « Plateforme (itération 14) », § 6.2) ;
>   - `docs/cadrage/HEALTHY-Securite.md` § 4 (POL-100, POL-120, POL-192), DAT § 7 et écarts, spécifications « Annuaire » (RG-020 à RG-029).
> - **Hors périmètre** : Task 13 Steps 2 à 4 (campagne k3s, amorçage de Flux, CT-13-026 partie 1, CT-14-023, clôture des itérations 13 et 14), reportés par l'utilisateur après la fusion.
> - **Décisions de l'utilisateur, non remises en cause** (vérifiées comme appliquées) :
>   - point d'arrêt 1 : Directory ne consomme pas `staff.professional-registered` ; `staff.professional-profile-changed` classé `public` ; genre en liste fermée ; schémas `PublicSite`, `PublicAct`, `PublicPractitionerSummary` ; `Idempotency-Key` de l'import ; `specialty_codes text[]` ; 79 quartiers ;
>   - point d'arrêt 2 : webhook de paiement conservé dans `NotYetRouted` ; seuil de similarité 0,5 ; cas E2E `/api/v1/coverage/catalog` retiré puis rétabli à la Task 8 ;
>   - point d'arrêt 3 : `404 directory.not_found` pour une cible non publiée ; `patient.favorite_not_found` ; route `listCoverageCatalogVersions` ;
>   - point d'arrêt 4 : `DirectoryEntry.location` ; rôle `practitioner` donné par le jeu ; filtre `Category!=Seed` ; seuil de `Mobile.Core` à 98 % ;
>   - point d'arrêt 5 : `KC_BOOTSTRAP_ADMIN_*` partout, sans conversion.
> - **Numérotation** : `REV-14-001` et suivants.

## Synthese

**Itération livrée et conforme au plan dans l'ensemble.** Les tâches 1 à 12 et la Task 13 Step 1 sont réalisées ; les écarts au plan sont consignés dans la note et validés par l'utilisateur.

Points sensibles contrôlés dans le code :

- **Contrat d'abord** :
  - 101 opérations ; les routes servies (`searchDirectory`, fiches, favoris, `getCoverageCatalog`, `adminImportCoverageCatalog`, `listCoverageCatalogVersions`) portent leur `x-policy` (POL-100, POL-120, POL-192) et leur ABAC ; `ContractCoverageTests` verts dans Directory, Patient, Compliance et la Gateway ;
  - les sept codes nouveaux (`directory.invalid_search`, `directory.not_found`, `patient.favorite_*`, `compliance.invalid_coverage_catalog`, `compliance.coverage_catalog_missing`) figurent au contrat et sont traduits `fr` et `en` (`shared/i18n`, `ErrorMessages*.resx`) ;
  - clients générés : aucun fichier modifié hors régénération (constat de la note, non rejoué ici).
- **Événements** : les quatre classes nouvelles (`ProfessionalProfileChanged`, `DirectoryListingChanged`, `CoverageCatalogImported`, `SlotsChanged`) portent `[EventClassification(Public)]`, ne contiennent ni téléphone, ni adresse, ni e-mail, ni donnée de santé, et correspondent champ à champ à leur fiche (`catalogue-evenements.md:423-470`). Publication par l'outbox partout (`SearchProjector.cs:131`, `CoverageCatalogImportedEventHandler.cs`, `UpdateMyProfessionalProfileCommandHandler.cs:76`).
- **Isolation** :
  - `favorites` est sous RLS activée et **forcée** par `app.patient_id` (`20261217154327_AddFavorites.cs:54-60`) ; tests croisés `FavoritesRlsIsolationTests` et `FavoritesApiTests.Given_TwoPatients_…`, contrôle négatif consigné dans la note ;
  - tables publiques hors RLS (`SearchEntries`, `PublicActs`, `PractitionerProfiles`, `PractitionerAvailabilities`, `CoverageCatalogStates`, `directory_listings`) : listes figées par `PublicTablesArchitectureTests` (Directory et Patient), exception 9.E.1 limitée à `SearchEntry` et `PublicAct` ;
  - catalogue CMU en ajout seul (`REVOKE UPDATE, DELETE, TRUNCATE`).
- **Routes anonymes** : `[AllowAnonymous]` côté service, `AuthorizationPolicy: anonymous` côté Gateway, `429` démontré sur les cinq routes (`AnonymousRateLimitingTests`).
- **Keycloak 26.8.3** :
  - portées `basic` et `kc-admin-api` sur `healthy-staff-admin` et `healthy-patient-admin` ; le contrôle d'audience de l'API d'administration reste actif ;
  - audience `healthy-api` par `included.custom.audience` ;
  - flux `pro-registration` (mot de passe demandé à l'inscription) ;
  - options SPI au format `__` ; `KC_BOOTSTRAP_ADMIN_*` partout (`git grep KEYCLOAK_ADMIN` ne trouve que l'explication du runbook) ;
  - aucun secret en clair ajouté ;
  - les pots à cookies (`LocalCookieJar`, `LoopbackCookieHandler`) ne servent qu'aux tests : le déploiement n'est pas modifié, et la recette passe par HTTPS. Le défaut qu'ils contournent est propre aux clients HTTP de test, pas aux navigateurs (voir « Non vérifié »).
- **Justesse** :
  - requête de recherche unique et paramétrée (`DirectorySearchReader.cs:21-124`) : filtres de RG-024, rayon de 5 km par défaut, bornes de 1 à 50, regroupement `DISTINCT ON (Kind, TargetId)` sur le site le plus proche, tri de D1 (disponibilité, puis distance, puis nom), `fields`, `sponsored` toujours faux ;
  - fiches lues depuis la projection, `404` identique pour une fiche inconnue ou non publiée ;
  - import CMU en une seule validation (version, audit, outbox) ;
  - jeu `Seed` ignoré par défaut (`SeedFact`) et exclu du job `e2e`.
- **Conventions** :
  - CQRS à décorateurs, handlers en `[FromServices]` vérifiés par `FromServicesResolutionTests` ;
  - aucune interface CQRS nouvelle (rien à ajouter à `CqrsConventions`) ;
  - fichiers nouveaux en LF dans l'index (215 sur 215) ;
  - documentation XML en français, logs et exceptions en anglais ;
  - seuils de couverture relevés (Patient 90, Compliance 89) ou inchangés (cliquet respecté) ;
  - projets d'intégration de Directory, Patient et Compliance déjà présents dans le job `integration`.

**Constats.**

- **Quatre écarts majeurs** :
  - une réattribution d'acte à un autre praticien (permise par Staff) est ignorée par Directory (REV-14-001) ;
  - après un échec partiel, le consommateur du catalogue CMU ne recalcule plus rien au nouvel essai : `accepts_cmu` reste faux (REV-14-002) ;
  - aucune voie pour alimenter les projections à partir de l'existant (professionnels et actes antérieurs à l'itération 14) ni pour resynchroniser `directory_listings` (REV-14-003) ;
  - le parcours E2E « favori, dépublication, favori indisponible » (CT-14-019) n'existe pas, alors que le cahier le donne pour automatisé (REV-14-004).
- **Six réserves mineures** :
  - favoris en concurrence (REV-14-005) ;
  - test des tables publiques de Directory moins strict que celui de Patient (REV-14-006) ;
  - page « Couverture CMU » à N appels (REV-14-007) ;
  - tests de contrôleurs écrits pour la couverture (REV-14-008) ;
  - `patientShareRate` absent accepté comme 0 (REV-14-009) ;
  - trace et documentation en retard (REV-14-010).

**Validations rejouées par le relecteur** (Windows, sans Docker, 18/12/2026) :

| Commande | Résultat |
| --- | --- |
| `dotnet test Healthy.Directory/Healthy.Directory.slnx --filter "Category!=Integration"` | Domain 101, Application 95, Infrastructure 32, ArchitectureTests 16, Api 34 : **278 verts** |
| `dotnet test Healthy.Patient/Healthy.Patient.slnx --filter "Category!=Integration"` | Domain 43, Application 153, Infrastructure 93, ArchitectureTests 21, Api 51 : **361 verts** |
| `dotnet test Healthy.Compliance/Healthy.Compliance.slnx --filter "Category!=Integration"` | Domain 58, Application 61, Infrastructure 14, ArchitectureTests 11, Api 19 : **163 verts** |
| `dotnet test Healthy.Staff/Healthy.Staff.slnx --filter "Category!=Integration"` | Domain 94, Application 162, Infrastructure 66, ArchitectureTests 15, Api 56 : **393 verts** |
| `dotnet test Healthy.Gateway/Healthy.Gateway.slnx --filter "Category!=Integration"` | **82 verts** |
| `npx ng test patient-web --watch=false` | 35 fichiers, **340 verts** |
| `bash .github/scripts/check-hardcoded-colors.sh` sur `Healthy.Web/projects` et `Healthy.Mobile/src` | aucune couleur en dur |
| Parité des clés `fr`/`en` (`patient-web`, `backoffice`, `pro-portal`, `shared/i18n`) | parité exacte (340, 372, 244, 115 clés) |
| `git ls-files --eol` sur les 215 fichiers ajoutés | tous `i/lf` |
| Codes d'erreur émis par le code nouveau et présents dans `openapi.yaml` | 7 sur 7 |

Non rejoués :

- passes d'intégration (WSL) ;
- `./mvnw -B clean verify` ;
- E2E ;
- scan Trivy ;
- `dotnet format` ;
- régénération des clients ;
- couverture mesurée ;
- tests Vitest `shared`, `backoffice`, `pro-portal` et tests de `Healthy.Mobile`.

Ils sont consignés dans la note (`ci-local.sh` : KO au premier passage, causes traitées, rejeux isolés verts) et seront rejoués par la CI de la PR.

## Points

### REV-14-001 — Une réattribution d'acte à un autre praticien est ignorée par Directory : l'acte reste attaché à l'ancien praticien

**Gravite** : Majeur
**Emplacement** :

- `Healthy.Directory/src/Healthy.Directory.Domain/PublicAct.cs:66` : `Apply` ne reçoit ni `professionalId` ni `establishmentId` ;
- `Healthy.Directory/src/Healthy.Directory.Application/IntegrationEvents/ActChangedIntegrationEventHandler.cs:35` ;
- cause côté Staff : `Healthy.Staff/src/Healthy.Staff.Application/Commands/UpdateAct/UpdateActCommandHandler.cs:39-54`.

**Reference** : D3 et D4 (`public_acts` alimentée par `staff.act-changed`, recalcul par clé) ; RG-020 (un praticien sans acte n'est pas publié) ; RG-025 (tarif « à partir de ») ; CT-14-003, CT-14-008 ; critère d'acceptation 3.
**Constat** :

- `updateAct` permet de changer le professionnel d'un acte (`command.ProfessionalId != act.ProfessionalId`, contrôle `own-agenda` sur les deux), puis publie `staff.act-changed` avec le nouveau `ProfessionalId`.
- Le consommateur de Directory trouve l'acte par `ActId` et appelle `act.Apply(label, durée, tarif, …)`. `ProfessionalId` n'est jamais mis à jour.
- Conséquences après recalcul :
  - l'ancien praticien garde l'acte : il reste publié même si c'était son seul acte (RG-020), avec un tarif « à partir de » faux ;
  - le nouveau praticien ne l'a pas : il est absent s'il n'a pas d'autre acte ;
  - la fiche (`GetProfessionalAsync`) montre l'acte chez le mauvais praticien.
- `rebuild-search` ne corrige rien, puisque la source (`PublicActs`) est fausse.
- Aucun test ne couvre ce cas : `SearchProjectionStateTests` et `SearchDirectoryTests` ne réattribuent jamais un acte.

**Correction attendue** :

1. Test rouge d'abord (Domain et intégration). `PublicAct.Apply` reçoit et applique `professionalId`. L'établissement d'un acte ne change pas dans Staff : le vérifier, ou l'appliquer aussi.
2. `ActChangedIntegrationEventHandler` recalcule l'établissement, ce qui couvre les deux praticiens.
3. Consigner dans la note (Task 4).

**Verification** :

- Test `Given_ActReassignedToAnotherPractitioner_When_ActChangedIsConsumed_Then_TheActMovesAndBothRowsAreRecalculated` dans `Healthy.Directory.Application.Tests` : l'ancien praticien sans autre acte disparaît, le nouveau apparaît avec le tarif de l'acte.
- Cas d'intégration équivalent dans `SearchDirectoryTests` (WSL).
- `dotnet test Healthy.Directory/Healthy.Directory.slnx --filter "Category!=Integration"` vert.

**Decision** : A corriger

**Correction** (18/12/2026) : constat fondé (`PublicAct.Apply` ne recevait pas le praticien).
- Fait : `PublicAct.Apply` reçoit et applique `professionalId` ; `ActChangedIntegrationEventHandler` le transmet. L'établissement d'un acte ne change jamais dans Staff (`Act.Update` n'a pas ce paramètre) : vérifié, non appliqué. Le recalcul de l'établissement couvre l'ancien et le nouveau praticien.
- Test rouge puis vert : `Given_ActReassignedToAnotherPractitioner_When_ActChangedIsConsumed_Then_TheActMovesAndTheEstablishmentIsRecalculated` (`SearchProjectionConsumerTests`) : rouge sur `act.ProfessionalId should be <nouveau> but was <ancien>`, vert après correction. Intégration `SearchDirectoryTests.Given_ActReassignedToAnotherPractitioner_When_ActChangedIsConsumed_Then_TheActMovesAndBothRowsAreRecalculated` (PostGIS, WSL) : rouge sur l'ancien code (`items … ShouldNotContain "Yao Kouassi"`), vert sur le code corrigé.
- Commit proposé : `fix(directory): move a reassigned act to its new practitioner`.

### REV-14-002 — Catalogue CMU : après un échec partiel du recalcul, le nouvel essai ne recalcule plus rien

**Gravite** : Majeur
**Emplacement** : `Healthy.Directory/src/Healthy.Directory.Application/IntegrationEvents/CoverageCatalogImportedIntegrationEventHandler.cs:32-46`
**Reference** :

- D3 (« recalcul par clé ; idempotent, rejouable ») et D9 (`acceptsCmu` = établissement conventionné) ;
- risque « Incohérence de la projection » du plan ;
- CT-14-015, CT-14-016 ; critère d'acceptation 6.

**Constat** :

- Le handler enregistre d'abord le nouvel état (`state.Apply`, puis `SaveChangesAsync`, ligne 40). Il calcule ensuite la différence symétrique entre l'ancien et le nouvel ensemble, puis recalcule chaque établissement concerné, chacun dans sa propre transaction.
- Si un recalcul échoue en cours de boucle (erreur transitoire de PostgreSQL, arrêt du pod), le message est rejoué. Au nouvel essai :
  - `state.Apply` accepte le même `ImportedAt` (`<` strict) ;
  - mais `previous` vaut déjà le nouvel ensemble, donc `changed` est vide et **aucun** établissement n'est recalculé.
- Les établissements non encore traités gardent un `AcceptsCmu` faux, ou vrai à tort pour un établissement retiré. Ni le rejeu depuis la DLQ, ni un nouvel envoi du même événement ne les corrigent : seul `rebuild-search` les rattrape.
- Les autres consommateurs (`PractitionerProfile`, `PublicAct`, `PractitionerAvailability`) n'ont pas ce défaut : leur nouvel essai recalcule toujours la clé entière.

**Correction attendue** :

1. Test rouge d'abord : faux projecteur qui échoue au deuxième établissement, puis nouvel essai du même événement.
2. Rendre le nouvel essai complet, par exemple en recalculant l'union du nouvel ensemble et des établissements dont des lignes portent `AcceptsCmu = true` (lecture dans `SearchEntries`), au lieu de la différence avec l'état enregistré. Autre solution : conserver l'ensemble précédent dans `CoverageCatalogStates` jusqu'à la fin de la boucle.
3. Consigner dans la note.

**Verification** :

- Test `Given_RebuildFailsMidway_When_TheSameEventIsRetried_Then_EveryChangedEstablishmentIsRecalculated` dans `Healthy.Directory.Application.Tests/Search/SearchProjectionConsumerTests.cs`.
- `dotnet test Healthy.Directory/Healthy.Directory.slnx --filter "Category!=Integration"` vert.

**Decision** : A corriger

**Correction** (18/12/2026) : constat fondé (le nouvel essai ne recalculait rien).
- Fait : la différence se fait désormais entre le catalogue reçu et l'état **projeté** (nouvelle lecture `GetEstablishmentsAcceptingCmuAsync` : établissements dont une ligne de `SearchEntries` porte `AcceptsCmu`), et non avec l'ancien état enregistré. Un nouvel essai après un échec partiel recalcule donc tout ce qui diffère encore.
- Test rouge puis vert : `Given_RebuildFailsMidway_When_TheSameEventIsRetried_Then_EveryChangedEstablishmentIsRecalculated` : rouge sur `rebuilt … should be [4 établissements] but was []`, vert après correction. Le test `Given_NewCatalogue_When_Handled_Then_OnlyAddedOrRemovedEstablishmentsAreRecalculated` configure la nouvelle lecture (état projeté = ancien catalogue) : même assertion, pas d'affaiblissement.
- Commit proposé : `fix(directory): make the CMU catalogue recalculation complete on retry`.

### REV-14-003 — Projections sans amorçage ni resynchronisation : données antérieures à l'itération 14 absentes de l'annuaire, `directory_listings` irrécupérable

**Gravite** : Majeur
**Emplacement** :

- `Healthy.Staff/src/Healthy.Staff.Application/Commands/UpdateMyProfessionalProfile/UpdateMyProfessionalProfileCommandHandler.cs:76`, seul producteur de `staff.professional-profile-changed` ;
- `Healthy.Directory/src/Healthy.Directory.Infrastructure/Persistence/SearchProjector.cs:111-136` (`:120` : aucun événement si rien ne change) ;
- `docs/RUNBOOKS.md:470-485`.

**Reference** :

- D3 (« idempotent, rejouable ; commande d'administration de reconstruction complète ») et D4 (alimentation par les événements de Staff) ;
- D8 (`directory_listings` alimentée par `directory.listing-changed`) ;
- critère d'acceptation 8 (« la projection se reconstruit à l'identique ») ;
- CT-14-016 ; DAT P2.

**Constat** :

- Directory ne connaît un praticien que par `staff.professional-profile-changed` (nouveau) et ses actes que par `staff.act-changed` (non consommé jusqu'ici). Rien ne republie ces événements pour l'existant : ni commande de Staff, ni migration, ni runbook. Un professionnel inscrit et vérifié, avec des actes créés avant le déploiement de l'itération 14 (par exemple sur le cluster de recette de l'itération 13), n'a ni `PractitionerProfile` ni `PublicAct` dans Directory. Il **n'apparaît jamais** dans l'annuaire tant qu'il ne modifie pas son profil et chacun de ses actes.
- `rebuild-search` ne reconstruit qu'à partir des projections locales de Directory. Il ne republie `directory.listing-changed` que si le nom ou la publication **change** (`SearchProjector.cs:120`) : un `rebuild-search` sur une projection exacte n'émet rien.
- `directory_listings` (Patient) ne peut donc pas être resynchronisée. Une file de Patient créée après les premières publications de Directory, un message abandonné ou une base restaurée suffisent à rendre une fiche inconnue de Patient. `addFavorite` répond alors `404 directory.not_found` pour une fiche bien publiée (`AddFavorite.cs:48-50`), sans aucun remède documenté.
- Le jeu `Seed` crée de nouvelles données par l'API, ce qui masque le défaut en développement.

**Correction attendue** :

1. **Staff** : commande d'exploitation idempotente (sur le modèle de `rebuild-search`, par exemple `dotnet Healthy.Staff.Api.dll republish-directory`). Elle écrit dans l'outbox un `staff.professional-profile-changed` par professionnel inscrit et un `staff.act-changed` par acte, avec la date courante.
2. **Directory** : option de `rebuild-search` (par exemple `--republish-listings`) qui écrit un `directory.listing-changed` pour **chaque** cible publiée, et pour chaque cible retirée connue, même sans changement.
3. **Runbook** : ordre d'amorçage d'un environnement existant (Staff, puis Directory, puis Patient), à jouer à la mise en service de l'itération 14 sur la recette. Tests rouges d'abord, consignés dans la note.

**Verification** :

- Test d'application Staff : `Given_ExistingProfessionalsAndActs_When_Republishing_Then_OneEventPerProfessionalAndActIsInTheOutbox`.
- Intégration Directory (WSL) : `Given_ExactProjection_When_RebuildingWithRepublish_Then_EveryPublishedTargetEmitsListingChanged`.
- Runbook joué sur la pile Compose (WSL), le constat étant consigné dans la note :
  1. pile existante sans annuaire, puis commande de Staff, puis `rebuild-search` ;
  2. un praticien antérieur est trouvé par `GET /api/v1/directory/search` ;
  3. `addFavorite` réussit pour lui.

**Decision** : A corriger

**Correction** (18/12/2026) : constat fondé. **Solution validée par l'utilisateur le 18/12/2026** (commande de Staff, option `--republish` de Directory, runbook, `kubectl exec`, aucun manifeste ni contrat modifié) avec une condition sur Appointment.
- Fait : (1) Staff : `dotnet Healthy.Staff.Api.dll republish-directory` (`RepublishDirectoryCommand`) écrit dans l'outbox un `staff.professional-profile-changed` par professionnel et un `staff.act-changed` par acte (contexte d'établissement ouvert par établissement ayant des liens d'appartenance, les actes étant sous RLS). (2) Directory : `rebuild-search --republish` (`RebuildSearchCommand(Republish)`, `ISearchProjector.RepublishListingsAsync`) écrit un `directory.listing-changed` par cible publiée et par cible connue non publiée. (3) Runbook : section « Amorçage d'un environnement existant » (ordre Staff, attente, Directory, attente, contrôles ; `kubectl exec` pour la recette k3s).
- **Condition Appointment** : `staff.act-changed` n'a **aucun** consommateur dans Appointment (ni handler, ni souscription ; le catalogue l'annonçait comme consommateur prévu). La republication n'y a donc aucun effet de bord ; preuve : `ActRepublicationNoSideEffectTests` (`Healthy.Appointment.ArchitectureTests`, 2 tests, qui échoueront le jour où un consommateur est ajouté). Catalogue corrigé sur décision de l'utilisateur : « Appointment (durées : prévu, non réalisé, itération 15, agenda) ». Appointment n'est pas modifié : validations hors intégration vertes.
- Tests rouge puis vert : `Given_ExistingProfessionalsAndActs_When_Republishing_Then_OneEventPerProfessionalAndActIsInTheOutbox` (Staff, rouge sur le compte d'événements) ; `Given_RepublishOption_When_Handled_Then_ListingsAreRepublishedAfterTheRebuild` (Directory, rouge sur l'ordre des appels) ; intégration `Given_ExactProjection_When_RebuildingWithRepublish_Then_EveryPublishedTargetEmitsListingChanged` (rouge sur l'ancien code : aucun événement émis, vert ensuite). Runbook joué sur la pile Compose (WSL) : voir la note, « Revue de fin 1 ».
- Commits proposés : `feat(staff): add the republish-directory operations command` ; `feat(directory): republish every listing with rebuild-search --republish`.

### REV-14-004 — CT-14-019 : aucun parcours E2E « favori, dépublication, favori indisponible », alors que le cahier le donne pour automatisé

**Gravite** : Majeur
**Emplacement** :

- `Healthy.E2E/tests/Healthy.E2E.Tests/PlatformJourneyE2ETests.cs:140` : l'étape 12 s'arrête à la recherche et aux fiches anonymes ;
- `docs/realisation/recette/iteration-14.md:66` (CT-14-019, statut « Auto ») ;
- livrable « E2E et données » du plan.

**Reference** : plan, Livrables (« `Healthy.E2E/` : cas anonymes rétablis, **parcours annuaire et favoris**, catégorie `Seed` ») ; CT-14-019 ; critères d'acceptation 5 et 8 ; règle « test présent pour chaque critère d'acceptation ».
**Constat** :

- `git grep -i favori -- Healthy.E2E` ne trouve rien. Aucun test E2E ne fait connexion patient, `addFavorite`, dépublication (suspension du praticien ou de l'établissement), puis `listMyFavorites` avec `available = false`.
- Le cahier marque pourtant CT-14-019 « Auto », et la note n'en signale pas l'absence.
- La chaîne réelle Directory → RabbitMQ → Patient (`directory.listing-changed`, file `patient.directory.listing-changed`) n'est prouvée nulle part :
  - `FavoritesApiTests` alimente `directory_listings` en appelant le handler ;
  - `SearchDirectoryTests` vérifie seulement la présence de l'événement dans l'outbox.
- Une erreur de liaison (routing key, file, désérialisation) passerait inaperçue jusqu'à la recette manuelle.

**Correction attendue** :

1. Ajouter à `Healthy.E2E` un cas (étape du parcours du Dr Kouassi ou test dédié) : patient connecté par OTP (`PatientOtpLogin`), `addFavorite` sur le praticien publié, `listMyFavorites` avec `available = true`, suspension du praticien par `platform-admin`, puis attente (`Eventually`) de `available = false`. Le doublon (`409`) peut s'y ajouter.
2. Mettre à jour CT-14-019 (nom du test) et la note.

**Verification** :

- `dotnet test Healthy.E2E/Healthy.E2E.slnx --filter "Category!=Seed"` sous WSL (pile complète, `E2E__AuthMode=Keycloak`) : le nouveau cas est vert, et rouge si la souscription `patient.directory.listing-changed` est retirée de `Healthy.Patient.Infrastructure/DependencyInjection.cs:82`.
- Constat consigné dans la note.

**Decision** : A corriger

**Correction** (18/12/2026) : constat fondé (aucun cas E2E).
- Fait : étape 13 ajoutée au parcours du Dr Kouassi (`PlatformJourneyE2ETests.Given_NewProfessional_When_RunningJourney32_Then_TheEstablishmentIsPublished`) : patient connecté par OTP (`PatientOtpLogin`), profil, `addFavorite` (rejoué jusqu'à l'arrivée de la fiche dans `directory_listings` par RabbitMQ), doublon `409`, `available = true`, suspension du praticien par `platform-admin`, attente de `available = false` et fiche `404`. CT-14-019 (cahier) et la note mis à jour.
- Vert : E2E complet sous WSL en mode Keycloak, 40 réussis et 2 ignorés (`Seed`), étape 13 comprise. Rouge : avec la souscription `patient.directory.listing-changed` retirée (copie WSL seulement), le parcours échoue (`TimeoutException : favorite added once the listing reached Patient did not happen within 60 s`). Détail dans la note.
- Commit proposé : `test(e2e): add the favourite and unpublication journey (CT-14-019)`.

### REV-14-005 — Favoris : limite de 50 et doublon non garantis en concurrence (dépassement possible, `500` au lieu de `409`)

**Gravite** : Mineur
**Emplacement** : `Healthy.Patient/src/Healthy.Patient.Application/Commands/AddFavorite/AddFavorite.cs:52-65`
**Reference** : RG-028 ; D8 (« 50 au plus », « doublon refusé (`409`) ») ; `CLAUDE.md` (problem+json à code stable).
**Constat** :

- La limite est contrôlée par `CountAsync`, sans verrou ni contrainte en base : deux ajouts simultanés au 50e favori peuvent tous deux passer (51 favoris).
- Le doublon simultané est arrêté par l'index unique, mais `UniqueConstraintViolationException` (traduction partagée de `23505`) n'est pas interceptée : la réponse est une erreur serveur au lieu de `409 patient.favorite_already_exists`.
- Le commentaire XML (« L'unicité en base reste le garde-fou ») annonce une garantie que la réponse HTTP ne tient pas.

**Correction attendue** :

1. Intercepter `UniqueConstraintViolationException` au `SaveChangesAsync` et renvoyer `PatientErrors.FavoriteAlreadyExists`.
2. Pour la limite, au choix : verrouiller le patient (`SELECT … FOR UPDATE` sur sa ligne) dans la transaction, ou accepter et consigner l'écart dans la note (impact faible).
3. Test rouge d'abord.

**Verification** :

- Test d'application `Given_UniqueViolationOnSave_When_AddingAFavorite_Then_409AlreadyExists` (dépôt de test qui lève l'exception).
- `dotnet test Healthy.Patient/Healthy.Patient.slnx --filter "Category!=Integration"` vert.

**Decision** : A corriger

**Correction** (18/12/2026) : constat fondé pour la limite et pour la réponse au doublon.
- Fait : `IFavoriteRepository.AddWithinLimitAsync` : dans une transaction (stratégie d'exécution), verrou `SELECT … FOR UPDATE` de la ligne du patient, revérification du doublon et de la limite, insertion ; `UniqueConstraintViolationException` est interceptée (`409 patient.favorite_already_exists`). Le handler garde ses contrôles préalables (ordre des refus inchangé). Le handler ne valide plus par l'unité de travail : l'assertion `Saves.ShouldBe(1)` de `Given_PublishedProfessional_When_Adding_Then_TheFavoriteIsStoredUnderThePatientContext` est retirée (persistance prouvée par les tests d'intégration ci-dessous).
- Tests rouge puis vert : `Given_UniqueViolationOnSave_When_AddingAFavorite_Then_409AlreadyExists` et `Given_LimitReachedUnderLockAfterTheChecks_When_AddingAFavorite_Then_409LimitReached` (rouges sur `result.IsFailure should be true but was false`). Intégration en concurrence (WSL) : `Given_FortyNineFavorites_When_EightAddsRunConcurrently_Then_OnlyOneIsAddedAndTheLimitHolds` : **rouge** sur l'ancien code (plus d'un `201`, assertion sur le nombre de `201`), vert sur le code corrigé ; le volet **limite** est donc prouvé par un rouge. Les rouges ont tourné sur une compilation de l'ancien code (copie `~/hs-it` neuve, ancien code posé avant la première construction).
- Volet **doublon** (`500` au lieu de `409`) : fondé **par lecture du code** (le handler n'interceptait pas `UniqueConstraintViolationException`, et rien en aval ne la traduit : aucune occurrence dans `Healthy.Shared.Web`), mais **non reproduit par exécution** : `Given_TheSameTarget_When_EightAddsRunConcurrently_Then_OneIsCreatedAndTheOthersAre409NeverA500` est resté vert sur l'ancien code, car les huit requêtes du test hôte en mémoire ne provoquent pas la vraie course (les contrôles `ExistsAsync` passent après la validation de la première). Ce volet n'est **pas** présenté comme prouvé par un rouge : il est couvert par la correction (interception sous verrou) et par un test garde, et le relecteur n'a pas eu tort sur le fond.
- Commit proposé : `fix(patient): serialise favourite additions under a patient row lock`.

### REV-14-006 — Le test des tables publiques de Directory ne fige pas les colonnes, contrairement à celui de Patient

**Gravite** : Mineur
**Emplacement** : `Healthy.Directory/tests/Healthy.Directory.ArchitectureTests/PublicTablesArchitectureTests.cs:31-34` et `:57-68`
**Reference** : D3 (« exception … figée par un test d'architecture ») ; risque « Table publique sans RLS » (« colonnes publiques seulement, test d'architecture figé ») ; `Healthy.Patient/tests/Healthy.Patient.ArchitectureTests/PublicTablesArchitectureTests.cs` (colonnes exactes de `DirectoryListing`).
**Constat** :

- Le test de Directory fige la **liste des entités** hors portée. Pour les colonnes, il ne fait que refuser des fragments de nom (`Phone`, `Email`, `Birth`, …).
- Une colonne non publique au nom neutre, ajoutée à `SearchEntries` ou à `PractitionerProfiles`, passerait sans revue : par exemple `OrderNumber`, `Contact`, `MobileNumber`, `Rccm` ou `Status`.
- `PractitionerProfiles` reçoit déjà les profils des professionnels **non vérifiés** (événement publié dès l'inscription) : c'est la table la plus exposée à une dérive.
- Patient fige au contraire la liste exacte des colonnes de sa projection.

**Correction attendue** : figer, pour chacune des cinq projections publiques, la liste exacte des colonnes (comme Patient), en gardant le refus par fragments comme filet de sécurité.
**Verification** :

- `dotnet test Healthy.Directory/Healthy.Directory.slnx --filter "FullyQualifiedName~ArchitectureTests"` vert.
- Le test échoue si l'on ajoute une propriété `Contact` à `SearchEntry` (essai local, non commité).

**Decision** : A corriger

**Correction** (18/12/2026) : constat fondé.
- Fait : `PublicTablesArchitectureTests.Given_PublicProjections_When_ReadingTheirColumns_Then_TheColumnsAreTheFrozenOnes` fige la liste exacte des colonnes des cinq projections (`SearchEntry`, `PublicAct`, `PractitionerProfile`, `PractitionerAvailability`, `CoverageCatalogState`) ; le refus par fragments est conservé.
- Rouge puis vert : rouge avec des listes vides (échec sur `actual[entity] should be [] but was […]`), vert avec les colonnes réelles. Essai de mutation : propriété `Contact` ajoutée à `SearchEntry` : le test échoue ; essai annulé (non commité).
- Commit proposé : `test(directory): freeze the columns of the public projections`.

### REV-14-007 — Page « Couverture CMU » du web patient : un appel anonyme par établissement conventionné

**Gravite** : Mineur
**Emplacement** : `Healthy.Web/projects/patient-web/src/app/features/directory/cmu-coverage/cmu-coverage.component.ts:155` et `:168-179`
**Reference** : US-028 (« où ») ; D5 et D10 (données réduites, persona Awa) ; limitation de débit anonyme de la Gateway (100 requêtes par minute et par adresse, `docs/RUNBOOKS.md`, « Jeu de données de recette »).
**Constat** :

- Pour nommer les établissements conventionnés, la page appelle `getEstablishmentPublicProfile` **une fois par identifiant** du catalogue.
- Avec un catalogue réel (des dizaines à des centaines d'établissements), une seule visite consomme le quota anonyme de l'adresse, partagé derrière un NAT d'opérateur mobile : les `429` suivent, et la consommation de données est inutile.
- Le jeu de recette (2 établissements) ne le montre pas.

**Correction attendue** : lister les établissements conventionnés par `searchDirectory` avec `acceptsCmu=true` (paginé, `fields=id,displayName,commune`), au lieu de N lectures de fiche. Mettre à jour les tests Vitest du composant.
**Verification** :

- `npx ng test patient-web --watch=false` vert.
- Un test du composant vérifie qu'**une** requête `searchDirectory` (avec `acceptsCmu=true`) est émise pour un catalogue de 30 établissements, et aucune lecture de fiche.

**Decision** : A corriger

**Correction** (18/12/2026) : constat fondé (appel par identifiant).
- Fait : la page lit les établissements conventionnés par `searchDirectory` (`acceptsCmu=true`, `fields=id,displayName,commune`, 50 par page, au plus 5 pages, arrêt à 30 établissements nommés) ; plus aucune lecture de fiche ; une erreur de recherche laisse le catalogue affiché sans noms.
- Rouge puis vert : `Given_ACatalogueOf30Establishments_When_Opened_Then_OneSearchRequestNamesThemAndNoRecordIsRead` et le test de nommage (rouges sur `expected [{…}] received []`), verts ensuite ; tests ajoutés pour les pages multiples et l'échec de la recherche. `ng test patient-web` 343 verts, branches 100 %.
- Commit proposé : `fix(web): name the CMU establishments with one search request`.

### REV-14-008 — Tests de contrôleurs de Directory écrits pour la couverture : ils prouvent peu

**Gravite** : Mineur
**Emplacement** :

- `Healthy.Directory/tests/Healthy.Directory.Api.Tests/Controllers/PublicDirectoryControllerTests.cs:74` et `:99` (`ReturnsAsync(Result.Success<…>(null!))`) ;
- `Healthy.Directory/tests/Healthy.Directory.Api.Tests/Controllers/EstablishmentsControllerTests.cs` (handlers en `It.IsAny`, sans vérification de la commande transmise pour la plupart des actions).

**Reference** : `CLAUDE.md`, « Façon de travailler » n° 5 (test rouge d'abord) ; note, « `ci-local.sh` : constats » (33 tests de couverture, seuil de 77 % atteint avec 1,2 point de marge) ; critère d'acceptation 10.
**Constat** :

- Ces tests, ajoutés après coup pour franchir le seuil, vérifient surtout la traduction succès ou échec vers un code HTTP. Le mappage requête → commande (identifiant de route, corps, `X-Establishment-Id`) n'est vérifié que pour quelques actions (`GetMine`, `GetProfessional`).
- Deux tests renvoient une valeur `null!` comme succès : ils passeraient même si le contrôleur sérialisait mal la fiche.
- La marge du cliquet de Directory (1,2 point) repose sur eux ; la note le reconnaît (« tests de couverture de code correct ») sans en mesurer la valeur.

**Correction attendue** :

1. Pour chaque action de `EstablishmentsController`, remplacer `It.IsAny` par une vérification de la commande ou de la requête transmise (`It.Is<…>(c => c.EstablishmentId == Id && …)`).
2. Remplacer les `null!` par une fiche minimale réelle et vérifier `OkObjectResult.Value`.

**Verification** :

- `dotnet test Healthy.Directory/Healthy.Directory.slnx --filter "Category!=Integration"` vert.
- Mutation manuelle (inverser deux arguments dans une action du contrôleur, non commitée) : au moins un test échoue.

**Decision** : A corriger

**Correction** (18/12/2026) : constat fondé.
- Fait : chaque action de `EstablishmentsController` vérifie la commande ou la requête transmise (identifiant de route, corps, valeurs absentes) et la valeur de la réponse (`ShouldBeSameAs`) ; les deux `null!` sont remplacés par une fiche réelle ; deux tests ajoutés pour `PublicDirectoryController` (tous les critères de recherche dans l'ordre, pagination de l'enveloppe). Aucun test supprimé (24 tests conservés dans `EstablishmentsControllerTests`).
- Rouge puis vert : ces tests ne couvrent pas un défaut de production ; la preuve est la mutation (non commitée) : arguments `commune`/`neighbourhood` échangés dans `Search`, et motif de suspension remplacé par `null` : 2 tests échouent, puis verts une fois les mutations annulées. Couverture de Directory mesurée à 77,4 % (seuil 77) après ajout de `RepublishListingsAsync` (couvert seulement par l'intégration).
- Commit proposé : `test(directory): make the controller tests assert the transmitted arguments`.

### REV-14-009 — Import du catalogue CMU : `patientShareRate` absent accepté et enregistré à 0

**Gravite** : Mineur
**Emplacement** : `Healthy.Compliance/src/Healthy.Compliance.Api/Controllers/AdminCoverageController.cs:66` (`public decimal PatientShareRate`, non nullable) ; contrat `docs/api-reference/openapi.yaml:4828-4831` (`required: code, label, patientShareRate`).
**Reference** : D9 (« import invalide refusé », `400 compliance.invalid_coverage_catalog`) ; RG-029 (part restant à la charge) ; contrat d'abord.
**Constat** :

- Une prestation sans `patientShareRate` est désérialisée à `0` puis acceptée : la prestation est présentée au patient comme **entièrement prise en charge**.
- Le contrat déclare pourtant le champ obligatoire, et le runbook annonce que « toute erreur renvoie `400` ».
- `code` et `label` absents sont refusés, mais par le domaine (chaîne vide) ; `patientShareRate` n'a pas d'équivalent.

**Correction attendue** :

1. Test rouge d'abord. Rendre `PatientShareRate` nullable dans `CoveredServiceRequest` et `CoveredServiceInput`.
2. Refuser l'absence par `compliance.invalid_coverage_catalog` (« each service needs a patient share »).

**Verification** :

- Test d'API ou d'application `Given_ServiceWithoutPatientShare_When_Importing_Then_400InvalidCoverageCatalogAndNothingIsWritten`.
- `dotnet test Healthy.Compliance/Healthy.Compliance.slnx --filter "Category!=Integration"` vert.

**Decision** : A corriger

**Correction** (18/12/2026) : constat fondé.
- Fait : `PatientShareRate` nullable dans `CoveredServiceRequest` et `CoveredServiceInput` ; le handler refuse l'absence par `compliance.invalid_coverage_catalog` (« each service needs a patient share ») avant toute écriture.
- Test rouge puis vert : `Given_ServiceWithoutPatientShare_When_Importing_Then_400InvalidCoverageCatalogAndNothingIsWritten` : rouge sur `result.IsFailure should be true but was false` (la part absente était enregistrée à 0), vert après correction.
- Commit proposé : `fix(compliance): refuse a covered service without patient share`.

### REV-14-010 — Trace et documentation en retard sur le code

**Gravite** : Mineur
**Emplacement** :

- `docs/realisation/README.md:240` : statut « Tasks 1 à 3 réalisées ; point d'arrêt 1 en attente » ;
- `docs/realisation/recette/matrice-tracabilite.md:145-175` : toutes les lignes de l'itération 14 restent « À livrer (Task n) », par exemple `:163-164` ;
- `docs/realisation/recette/iteration-14.md:66` : CT-14-019 « Auto », voir REV-14-004 ;
- `docs/events/catalogue-evenements.md:438` : « publié à l'inscription (nom affiché, **sans le reste du profil**) », alors que le code publie l'état complet (`UpdateMyProfessionalProfileCommandHandler.cs:76-87`) ;
- `CLAUDE.md:32` et DAT § 7 nomment `search_entries` et `public_acts`, alors que les tables sont `SearchEntries` et `PublicActs`. Le runbook dit `SearchEntries` ; Patient et Compliance utilisent bien `snake_case`.

**Reference** : `CLAUDE.md`, « Façon de travailler » n° 4 ; D16 et D17 ; règles de réalisation (`docs/realisation/README.md`).
**Constat** : la note est à jour, mais le statut de l'itération, la matrice (D17) et une fiche d'événement décrivent un état antérieur ou inexact. Un lecteur de la matrice conclut qu'aucun critère n'est livré ; un lecteur de `CLAUDE.md` cherche une table `search_entries` qui n'existe pas.
**Correction attendue** :

1. Mettre à jour la ligne « 14 » du statut (Tasks 1 à 12 et 13 Step 1 réalisées ; recette, Flux et clôture après la fusion).
2. Passer chaque ligne de la matrice à son statut réel, avec le nom du test (et les renvois de D1).
3. Corriger la phrase de la fiche `staff.professional-profile-changed` (« état public complet, à l'inscription comme à chaque modification »).
4. Écrire `SearchEntries` et `PublicActs` (ou « table `SearchEntries` (`search_entries` du DAT) ») dans `CLAUDE.md`, et signaler l'écart de nommage dans les écarts du DAT.

**Verification** :

- `grep -c "À livrer (Task" docs/realisation/recette/matrice-tracabilite.md` ne compte plus aucune ligne de l'itération 14 hors renvois à l'itération 15.
- `grep -n "sans le reste du profil" docs/events/catalogue-evenements.md` est vide.
- `grep -n "search_entries" CLAUDE.md` renvoie une mention qui cite aussi `SearchEntries`.

**Decision** : A corriger

**Correction** (18/12/2026) : constat fondé.
- Fait : statut de l'itération 14 (`docs/realisation/README.md`) ; matrice de traçabilité (statuts réels et noms de tests, plus aucune ligne « À livrer (Task » ; l'itération 12 n'est pas modifiée) ; fiche `staff.professional-profile-changed` (état public complet, à l'inscription comme à chaque modification) ; `CLAUDE.md` (`SearchEntries` et `PublicActs`, avec le nom du DAT) ; écart de nommage au DAT (écarts de l'itération 14, points 10 et 11) ; cahier CT-14-019 (nom du test).
- Vérifications : `grep -c "À livrer (Task" matrice-tracabilite.md` renvoie 0 ; `grep -n "sans le reste du profil" catalogue-evenements.md` est vide ; `grep -n "search_entries" CLAUDE.md` renvoie une mention qui cite aussi `SearchEntries`.
- Commit proposé : `docs(iteration-14): bring the trace up to date after the end-of-iteration review`.

## Points verifies sans remarque

- **Contrat (Task 3)** :
  - `searchDirectory` : `radiusKm` (défaut 5, de 1 à 50), `sort`, listes fermées `mode` et `gender`, `400 directory.invalid_search` décidé par le handler (`SearchDirectoryQueryHandler.cs:101-124`), validateur FluentValidation limité à la forme (choix documenté en XML) ;
  - fiches `PublicSite`, `PublicAct`, `PublicPractitionerSummary` sans donnée non publique ; `DirectoryEntry.location` ajouté contrat d'abord ;
  - POL-120 `self` et POL-192 alignées dans `HEALTHY-Securite.md:108` ; `Idempotency-Key` sur `addFavorite` et l'import.
- **Événements** :
  - `PlatformEventContractTests` et `EventClassificationRulesTests` couvrent les quatre événements (52 au total), avec les exceptions de classification justifiées en commentaire ;
  - Directory ne consomme pas `staff.professional-registered` (règle 6.3 respectée) ;
  - souscriptions RabbitMQ déclarées : `Healthy.Directory.Infrastructure/DependencyInjection.cs:74-77`, `Healthy.Patient.Infrastructure/DependencyInjection.cs:82`.
- **Projection** :
  - calcul pur et déterministe (`SearchProjectionBuilder`) : établissement `Published` requis, praticien vérifié, membre `practitioner` actif, avec un profil et au moins un acte non supprimé ;
  - mise à jour en place sans réécriture inutile (`SearchProjector.cs:87-108`) ; `listing-changed` non émis si le praticien reste publié ailleurs (`:123-129`) ;
  - dates d'événement gardées par chaque projection (`occurredAt < UpdatedAt` : le nouvel essai d'un même événement réapplique) ;
  - colonnes générées `Location` et `SearchVector`, index GIN, trigrammes, GiST et btree ; mesure de CT-14-021 consignée (médiane inférieure à 15 ms sur 2 000 entrées).
- **Recherche** :
  - SQL assemblé à partir de fragments constants, toutes les valeurs passées en paramètres (aucune injection), texte normalisé avant la requête (`TextNormalizer`) ;
  - `gender` sans effet sur les établissements, conformément au contrat ; total exact sur une page au-delà de la dernière.
- **Favoris** :
  - ordre des refus conforme à la décision du point d'arrêt 3 ; `available = false` par jointure à gauche (RG-028) ;
  - favoris supprimés à l'anonymisation, sous le contexte du patient, sans nouveau motif `app.patient_system` (`PatientSystemAccessArchitectureTests` inchangé).
- **Catalogue CMU** :
  - version, audit (`import-coverage-catalog`) et outbox en une validation (`ImportCoverageCatalogCommandHandler.cs:41-46`) ;
  - `404 compliance.coverage_catalog_missing` avant import ; `importedBy` en identifiant seulement, sur la route d'administration ; jeu de recette marqué « fictif ».
- **Gateway** : routes `coverage-catalog-public-v1` (anonyme, `GET` seulement) et `admin-coverage-v1` (politique par défaut) ; `NotYetRouted` réduite à `listAvailableSlots` et au webhook (décision de l'utilisateur).
- **Web** :
  - routes publiques sans `authGuard` (`app.routes.ts`), favoris derrière la garde ;
  - Leaflet 1.9.4 (BSD-2-Clause) chargé à la demande, jamais en mode « données réduites » ; tuiles et attribution en configuration d'exécution ;
  - rôles de la charte uniquement ; parité `fr`/`en` exacte ; écran du back-office (aperçu, confirmation, historique).
- **Mobile** :
  - Mapsui 5.3.0 (MIT) dans le seul projet Patient, carte créée à l'activation et détruite à la désactivation, `User-Agent` posé ;
  - cache hors connexion limité aux erreurs de connexion (502, 503, 504) ; valeurs par défaut de Release alignées sur celles de l'API (`healthy.ci`).
- **Jeu `Seed`** : création par l'API, idempotence prouvée par trois passages (note) ; `SeedFact` ignoré sans `E2E__SeedEnabled=true` ; filtre `Category!=Seed` dans `ci.yml:643`.
- **Keycloak 26** :
  - image et `keycloak.version` alignées (26.8.3, épinglée par digest) ; realms de recette régénérés par `build-recette-realms.py` ;
  - tests du fournisseur adaptés sans affaiblissement (mêmes assertions, variables renommées).
- **Tests existants** : aucun supprimé.
  - Modifications justifiées dans la note : 45 → 124 entrées de référentiel ; trois tests de Staff passés de « aucun événement » à « seulement l'événement de profil » ; route `/` publique ; `NotYetRouted` réduite ; exception 9.E.1 listée nommément.
  - Écarts au test rouge avoués (Directory au point d'arrêt 2, Task 7 sans exécution du rouge) : les tests d'intégration de Directory (`SearchDirectoryTests`, 12 cas sur PostGIS réel) et le contrôle négatif de la RLS de `favorites` prouvent les comportements, sauf les cas relevés en REV-14-001, REV-14-002 et REV-14-008.

**Non vérifié par le relecteur** :

- passes d'intégration et E2E sous WSL ;
- `./mvnw -B clean verify` (32 sur 32 selon la note) ;
- scan Trivy ;
- `dotnet format` ;
- absence d'écart des clients régénérés ;
- couverture mesurée (Directory 78,2 %, Patient 90,8 %, Compliance 90 % selon la note) ;
- connexion réelle d'un navigateur et de l'application Android à Keycloak 26 : cookies `Secure` sur `localhost`, `10.0.2.2` en Debug ; CT-14-022 manuel ;
- écrans mobiles et cartes (CT-14-010, 011, 020, 025, manuels) ;
- jeu `Seed` contre le cluster k3s.
