# Cahier de recette - Iteration 15 : Agenda et disponibilités

Périmètre : plages de disponibilité récurrentes par jour, site et actes (refus de chevauchement entre établissements), blocages, créneaux libres calculés à la demande et visibles sur les fiches (web patient, application Patient, **sans réservation**), agenda du jour, de la semaine et du mois dans le portail pro, application **Seneya Pro** (connexion, établissement actif, agenda en lecture), publication de la prochaine disponibilité vers l'annuaire (tri par disponibilité, filtre « disponible avant »). Plan : [planning/iteration-15-agenda-et-disponibilites.md](../../../planning/iteration-15-agenda-et-disponibilites.md) ; note : [implementation-notes/iteration-15.md](../implementation-notes/iteration-15.md) ; matrice : [matrice-tracabilite.md](matrice-tracabilite.md).

Statut de la campagne : **cahier rédigé au point d'arrêt 1 (21/12/2026), noms des tests reportés au point d'arrêt 5 (22/12/2026), campagne manuelle à jouer par l'utilisateur** (Task 11, étape 2). Statut « OK (CI) » : test automatisé existant et vert à la dernière exécution locale (E2E 55 sur 55, Seed 4 sur 4, intégration Appointment 65 sur 65 et Directory 65 sur 65, tests unitaires verts, APK Release sans trafic en clair) ; **le constat de la CI de la PR fait foi**. Les cas manuels restent « À jouer ». Les libellés d'écran sont ceux livrés aux Tasks 7 à 9 (à confirmer à la campagne ; spécifications « Rendez-vous » § 5, [cadrage](../../cadrage/HEALTHY-Specifications-Fonctionnelles-RendezVous.md)).

## Principe

- Les cas **manuels** (portail pro, web patient) sont joués par l'utilisateur **sur le cluster k3s de recette** ; les volets mobiles (application Patient, Seneya Pro) sur un **téléphone réel en USB** contre la pile Compose locale (section « Campagne mobile ») ; les autres cas sont **automatisés** : résultat constaté par la CI de la PR (jobs `backend`, `integration`, `web`, `mobile`, `keycloak`, `k8s`, `e2e`).
- Chaque cas cite l'exigence (US, règle de gestion, décision `D<n>`) et la tâche qui le livre.
- Statuts : **Auto**, **À jouer**, **À jouer après la fusion**, puis OK, KO, Non joué (avec justification). « Auto + À jouer » : volet automatisé prouvé, volet manuel à jouer.
- **Pas de rendez-vous avant l'itération 16** : l'ancien modèle n'a pas d'établissement ; les rendez-vous de l'agenda (statuts en couleur, icône et mot) et le refus de blocage avec liste (RG-045) sont prouvés par des tests qui **posent** des périodes `booked` ; manuellement, l'agenda montre `appointments` vide. Le bouton de réservation n'existe pas : le choix d'un créneau affiche « Réservation disponible prochainement » (D10).
- **Heures à l'heure d'Abidjan** (UTC+0, RG-048) partout ; le serveur est en UTC.
- **Données fictives** seulement. **Aucune donnée de santé** : le motif d'un blocage n'est jamais affiché à la patiente.
- **Critères repris de l'itération 14** (D1) : US-020 c2 (tri par disponibilité), US-022 c2 (« disponible avant »), US-023 c1 (volet créneaux), vérifiés ici de bout en bout (CT-15-012, 013, 017).

## Prérequis de l'environnement de recette

Mêmes prérequis que le [cahier de l'itération 14](iteration-14.md) (accès depuis Windows et fichier `hosts`, autorité de recette, jeu de données, comptes patients P1 et P2, géolocalisation, deux profils de navigateur) et, pour les volets mobiles, ses prérequis 9 (téléphone en USB). Compléments de cette itération :

1. **Version testée** : commit de la branche `iteration/15_agenda` et images chargées dans k3s (`deploy/scripts/deploy-local-images.sh --build --restart`) ; reporter le commit dans le tableau « Campagne ». **Cluster existant : rebuild obligatoire** (nouvelles images Appointment, Directory, Gateway, portail pro, web patient) et, **avant** la migration `AddAgenda`, **rôle PostgreSQL `healthy_appointment_system`** à créer à la main avec la clé **`HEALTHY_DB_APPOINTMENT_SYSTEM_PASSWORD`** dans `deploy/secrets.recette.env` et le Secret `healthy-secrets` ([RUNBOOKS](../../RUNBOOKS.md), « Rôle système `healthy_appointment_system` sur un volume ou un cluster déjà initialisé ») ; un cluster initialisé avant l'itération 15 n'a pas ce rôle (`init.sh` ne rejoue pas). Pile Compose locale (campagne mobile) : même clé dans `.env`. Avant de jouer, dans WSL : `kubectl -n healthy get pods` (tous prêts) et `kubectl -n healthy get jobs` (`migrations` à `Complete`, migration `AddAgenda` appliquée).
2. **Jeu de données D11** (livré à la Task 10, **par l'API** de la Gateway, idempotent ; détail des plages : [RUNBOOKS](../../RUNBOOKS.md), « Volet agenda du jeu de recette ») : `dotnet test Healthy.E2E/Healthy.E2E.slnx --filter "Category=Seed"` avec l'URL de la Gateway de recette ([RUNBOOKS](../../RUNBOOKS.md), « Jeu de données de recette »). Contenu attendu en plus du jeu de l'itération 14 :
   - un **praticien sur deux établissements** (le praticien 3 du jeu) avec des **plages adjacentes** : lundi 8 h - 12 h au cabinet de cardiologie Riviera (établissement 3), lundi 12 h - 17 h au cabinet de Niangon (établissement 1) ; **dans les pas-à-pas, « cabinet » désigne l'établissement 3 et « clinique » l'établissement 1** (les heures du pas-à-pas sont des exemples : utiliser des heures qui recoupent celles du jeu) ;
   - un **praticien sans plage** (aucun créneau, `NextAvailableAt` nul) ;
   - une plage **non réservable en ligne** (visible dans l'agenda, aucun créneau public) ;
   - un **acte de 30 minutes** et un **acte de 45 minutes** sur une même plage ;
   - un **blocage** (période et motif fictif).
3. **Comptes professionnels** (realm `professionals`) : praticiens du jeu (`seed.pro01@recette.seneya.local` à `seed.pro12@recette.seneya.local`, mot de passe `seed-pro-password-1`) ; **un compte `secretary`**, **un compte `reception`** et **un compte `establishment_admin`** (TOTP exigé pour ce dernier) du cabinet de Niangon (établissement 1) ; un **`replacement`** (CT-15-009). Les comptes de rôle d'établissement sont créés par le jeu D11 (volet agenda du jeu `Seed`, Task 10), tous dans le cabinet de Niangon (établissement 1), mot de passe `seed-pro-password-1` (réglable par `E2E__SeedProPassword`) : `seed.secretary@recette.seneya.local` (`secretary`), `seed.reception@recette.seneya.local` (`reception`), `seed.estadmin@recette.seneya.local` (`establishment_admin`), `seed.replacement@recette.seneya.local` (`replacement`).
4. **Paramètres d'établissement** : défauts (horizon 60 jours, délai minimal 2 heures) ; CT-15-006 modifie le délai (écran Paramètres du portail pro, `establishment_admin`) puis le rétablit.
5. **Poste** : navigateur en largeur ordinateur **et** en largeur tablette (outils de développement, mode appareil, 1024 et 768 px de large) pour CT-15-018 ; outils de développement ouverts sur l'onglet Réseau.
6. **Volets mobiles** : section « Campagne mobile » ci-dessous (CT-15-013 volet mobile, CT-15-021, CT-15-022). Réservation en ligne des actes : seuls les actes `onlineBooking` sont proposés (la valeur vient de `PublicAct.onlineBooking`, déjà projetée ; un environnement qui a perdu des événements `staff.act-changed` exécute d'abord `republish-directory`, voir [RUNBOOKS](../../RUNBOOKS.md)).
7. **Client de Seneya Pro** : `healthy-pro-mobile` existe depuis l'itération 11 dans le realm `professionals` et **n'a pas été modifié** (public, PKCE S256, aucun `offline_access`, décision de l'utilisateur du 21/12/2026) ; `build-recette-realms.py --check` vert ; en recette, **aucun utilisateur de développement** (realm de recette).

## Campagne mobile (téléphone réel en USB)

Elle couvre **CT-15-013** (créneaux dans l'application Patient), **CT-15-021** et **CT-15-022** (Seneya Pro). Le téléphone n'atteint pas l'Ingress de k3s : il joint la **pile Compose locale** par `adb reverse`, avec des applications compilées en **Debug** pour l'hôte `localhost` (`-p:HealthyDevHost=localhost`) ; l'APK Release n'est pas concerné, sauf le constat de CT-15-022 (aucun trafic en clair), prouvé par le job `mobile`. Procédure commune : prérequis 9 du [cahier de l'itération 14](iteration-14.md) (étapes 1 à 5 et 9), avec ces ajouts :

1. **Téléphone** : débogage USB activé ; `& "$env:ANDROID_HOME\platform-tools\adb.exe" devices` liste l'appareil (`device`). Accès Internet pour les tuiles de carte ; **biométrie déclarée** sur le téléphone (empreinte ou visage, CT-15-021).
2. **WSL, arrêter k3s** puis **démarrer la pile Compose** depuis la copie du dépôt ([environnement-recette-locale.md](environnement-recette-locale.md)), sans `HEALTHY_KC_HOSTNAME` : `docker compose -f docker-compose.yml -f docker-compose.full.yml up -d --build`, migrations ([RUNBOOKS](../../RUNBOOKS.md)) ; `curl http://localhost:5160/health` répond.
3. **Jeu de données D11 sur cette pile** (les données de k3s n'y sont pas), avec `E2E__GatewayBaseUrl=http://localhost:5160`.
4. **Redirections** (à refaire après chaque débranchement) : `adb reverse tcp:5160 tcp:5160` (Gateway), `adb reverse tcp:8080 tcp:8080` (Keycloak) ; `adb reverse --list` les affiche. **Seneya Pro** redirige par le **schéma d'application** `ci.healthy.seneya.pro://callback` (aucune redirection de port supplémentaire).
9. **Non-régression de la connexion Patient (authentification mutualisée, lot B du point d'arrêt 4)** : installer la nouvelle version sur un téléphone où l'application Patient est déjà connectée : la session est reprise au démarrage sans nouvelle connexion (clé `healthy.session` inchangée) ; se déconnecter, se reconnecter par numéro et code SMS, relancer l'application, déverrouiller par la biométrie ; Seneya Pro et Seneya installées côte à côte gardent deux sessions séparées.
5. **Installer l'application Patient** : `dotnet build Healthy.Mobile/src/Healthy.Mobile.Patient -f net10.0-android -c Debug -p:HealthyDevHost=localhost -t:Run` ; **Seneya Pro** : `dotnet build Healthy.Mobile/src/Healthy.Mobile.Pro -f net10.0-android -c Debug -p:HealthyDevHost=localhost -t:Run`.
6. **Inscrire P1 sur cette pile** (`+2250700000001`) ; code SMS lu sur `http://localhost:8080/realms/patients/sms-simulator/messages?phone=%2B2250700000001`. Pour **Seneya Pro**, un professionnel du jeu D11 ; le TOTP d'un `establishment_admin` s'enrôle à la première connexion (application d'authentification sur un autre appareil, ou générateur de codes du poste).
7. **Mode avion** (hors connexion) : activé sur le téléphone pour les volets « hors connexion » (CT-15-013, CT-15-022) ; **Données réduites** : paramètre de l'application Patient.
8. **Après la campagne** : `docker compose -f docker-compose.yml -f docker-compose.full.yml down` (sans `-v`), relancer k3s, attendre les pods prêts, smoke test ; `adb reverse --remove-all`.

## Jeu de données et ordre de jeu

| Étape | Cas | Compte(s) |
| --- | --- | --- |
| 0 | Préparation : jeu D11 (prérequis 2), comptes (prérequis 3), P1 inscrite | tous |
| 1 | CT-15-020 (constat des clôtures 13 et 14, à faire en premier : indépendant du code) | utilisateur |
| 2 | CT-15-004, 001, 003 (plages) | praticien du jeu, `secretary` |
| 3 | CT-15-005, 006, 007 (créneaux, web patient) | anonyme |
| 4 | CT-15-008 (blocages) | praticien, `secretary` |
| 5 | CT-15-009, 010 (agenda et droits) | praticien, confrère, `secretary`, `reception`, `replacement` |
| 6 | CT-15-012 (prochaine disponibilité, recherche) | `secretary`, anonyme |
| 7 | CT-15-018 (écrans, largeur tablette, `fr` et `en`) | tous |
| 8 | Volets mobiles (« Campagne mobile ») : CT-15-013, 021, 022 | P1, praticien, `secretary` |

## Cas de test

| CT | Cas | Couvre | Tâche | Type | Profil | Test automatisé ou procédure | Statut |
| --- | --- | --- | --- | --- | --- | --- | --- |
| CT-15-001 | Plage du lundi 8 h - 12 h au cabinet : une plage du lundi 11 h - 13 h à la clinique est refusée avec le message de chevauchement ; plages adjacentes (12 h - 14 h) acceptées ; validités disjointes acceptées | US-039 c1, RG-033, D5 | 5 | Auto (Domain, intégration) + Manuel | Praticien, `secretary` | `AgendaDomainTests`, `AgendaApiTests` (`…409WithConflictsButAdjacentAndDisjointAreAccepted`, `…DisjointValidityPeriods…`), `AgendaRlsAndConstraintTests` ; pas-à-pas « Plages » | OK (CI) ; volet manuel À jouer |
| CT-15-002 | Deux créations concurrentes de plages qui se recoupent dans deux établissements : une seule réussit | RG-033, D5 | 5 | Auto (intégration, concurrence) | Tests | `AgendaApiTests.Given_TwoConcurrentOverlappingRulesInTwoEstablishments_When_Creating_Then_OnlyOneSucceeds` (verrou consultatif par praticien) ; `AgendaRlsAndConstraintTests` (contrainte d'exclusion) | OK (CI) |
| CT-15-003 | Plage non réservable en ligne : aucun créneau public ; plage visible dans l'agenda | US-039 c2 (volet patient ; volet secrétariat à l'itération 16), D3 | 5, 6 | Auto (intégration) + Manuel | Praticien, anonyme | `AgendaApiTests.Given_ARuleWithTwoActs_…NonOnlineRulesGiveNothing`, `GetAgendaQueryHandlerTests`, `AgendaSeedTests` ; pas-à-pas « Plages » | OK (CI) ; volet manuel À jouer |
| CT-15-004 | Plage invalide (heures inversées, acte d'un autre praticien, site d'un autre établissement, praticien inactif) refusée avec `appointment.invalid_availability_rule` ; modification et suppression d'une plage | US-039, D2 | 5 | Auto (API) + Manuel | Praticien, `secretary` | `AgendaApiTests` (`…InvalidRules…400InvalidAvailabilityRule`, `…UpdatingAndDeleting…`, matrice des rôles), `AvailabilityRuleHandlersTests`, `AgendaControllersTests` ; pas-à-pas « Plages » | OK (CI) ; volet manuel À jouer |
| CT-15-005 | Acte de 30 minutes : créneaux de 30 minutes seulement ; acte de 45 minutes sur la même plage : créneaux de 45 minutes | US-030 c1, RG-030 | 5, 8 | Auto (Domain, intégration) + Manuel | Anonyme | `SlotCalculatorTests`, `ListAvailableSlotsQueryHandlerTests`, `AgendaApiTests` (durées par acte), `AgendaSeedTests` ; pas-à-pas « Créneaux » | OK (CI) ; volet manuel À jouer |
| CT-15-006 | Créneau dans 1 heure absent (délai de 2 heures) ; délai porté à 0 par le paramètre : présent ; au-delà de l'horizon : absent | US-030 c2, RG-031, RG-030 | 5 | Auto (Domain, intégration) + Manuel | Anonyme, `establishment_admin` | `SlotCalculatorTests`, `AgendaApiTests.Given_NoticeAndHorizon_When_ListingSlots_Then_TheNoticeAndTheHorizonCutTheSlots` ; pas-à-pas « Créneaux » | OK (CI) ; volet manuel À jouer |
| CT-15-007 | Heures affichées à l'heure d'Abidjan (web patient, application, portail pro) | RG-048 | 7, 8, 9 | Auto (Domain, Vitest, Core) + Manuel | Tous | `SlotCalculatorTests`, `AgendaOccurrenceTests`, `agenda-window.spec.ts`, `slot-picker.component.spec.ts`, `AgendaViewModelTests`, `SlotPickerViewModelTests` ; constat dans les pas-à-pas | OK (CI) ; volet manuel À jouer |
| CT-15-008 | Blocage d'une plage contenant deux rendez-vous : refusé avec la liste ; blocage libre accepté, créneaux retirés, levée qui les rétablit ; blocage qui recoupe un blocage refusé | US-040, RG-045, D6 | 5, 7 | Auto (intégration, Vitest, E2E) + Manuel (sans rendez-vous avant l'itération 16) | Praticien, `secretary` | `AgendaApiTests` (`…BlockingAndUnblocking…`, `…TwoBookedPeriods_When_Blocking…`), `BlockHandlersTests`, `blocks.component.spec.ts`, `AgendaJourneyE2ETests` ; pas-à-pas « Blocages » | OK (CI) ; volet manuel À jouer |
| CT-15-009 | Un praticien qui ouvre l'agenda d'un confrère : refusé ; la secrétaire voit tous les praticiens de l'établissement ; un praticien d'un autre établissement : `404` ; `replacement` : son agenda seulement | US-041 c1, RG-047, POL-153, D7 | 6 | Auto (API, matrice des politiques) + Manuel | Praticien, confrère, `secretary`, `replacement` | `AgendaReadAndAvailabilityTests` (matrice des droits, établissement croisé), `GetAgendaQueryHandlerTests`, `GetAgendaResourcesQueryHandlerTests`, `AgendaControllerTests`, `AgendaSeedTests` (comptes D11) ; pas-à-pas « Agenda et droits » | OK (CI) ; volet manuel À jouer |
| CT-15-010 | Agenda jour, semaine, mois : plages, blocages en pointillés, statut de chaque rendez-vous en couleur, icône et mot (rendez-vous posés par le test avant l'itération 16) | US-041 c2, D9 | 7 | Auto (Vitest) + Manuel (volet rendez-vous à l'itération 16) | Praticien, `secretary` | `agenda-day.component.spec.ts` (composant `AgendaDay`), `agenda.component.spec.ts`, `agenda-scope.spec.ts` ; pas-à-pas « Agenda » | OK (CI) ; volet manuel À jouer |
| CT-15-011 | Isolation : plages, blocages et agenda d'un établissement invisibles depuis un autre (RLS, test croisé par table) ; la vue système n'expose que les colonnes prévues | P4, D1, D5 | 4, 5 | Auto (intégration, architecture) | Tests | `AgendaRlsAndConstraintTests` (RLS croisée par table, vues à sept et trois colonnes, rôle système sans autre droit), `AgendaModelAndMigrationTests`, `AgendaArchitectureTests` | OK (CI) |
| CT-15-012 | Prochaine disponibilité : création d'une plage, blocage, suppression, passage du temps (tâche horaire) : `appointment.slots-changed` publié seulement au changement ; la recherche trie par disponibilité, le filtre « disponible avant » retient le praticien | US-020 c2, US-022 c2, D8 | 6, 10 | Auto (intégration RabbitMQ, E2E) + Manuel | `secretary`, anonyme | `NextAvailabilityRecalculatorTests`, `NextAvailabilityCalculatorTests`, `NextAvailabilityHostedServiceTests`, `AgendaReadAndAvailabilityTests` (outbox au changement, tâche horaire `SKIP LOCKED`), `AgendaBrokerRoundTripTests`, **`AgendaJourneyE2ETests`** (tri, filtre, de bout en bout), `AgendaSeedTests` ; pas-à-pas « Prochaine disponibilité » | OK (CI), bout en bout ; volet manuel À jouer |
| CT-15-013 | Fiche praticien (web patient, application) : choix de l'acte, jours, créneaux ; « Réservation disponible prochainement » ; données réduites : 3 jours ; hors connexion : aucun créneau | US-030, US-023 c1, D10 | 8 | Auto (Vitest, Core, E2E) + Manuel (web, mobile) | Anonyme, P1 | `slot-picker.component.spec.ts`, `professional-profile.component.spec.ts` (patient-web), `SlotPickerViewModelTests`, `AvailabilityApiTests`, `AgendaJourneyE2ETests` ; pas-à-pas « Créneaux » et « Campagne mobile » | OK (CI) ; volet manuel À jouer |
| CT-15-014 | Projections : acte supprimé ou passé hors ligne, praticien suspendu, appartenance révoquée, site désactivé, paramètres modifiés : créneaux recalculés ; rejeu des événements sans effet de bord | D4 | 4 | Auto (unitaire, intégration) | Tests | `ProjectionConsumersTests` (rejeu, événement ancien ; révocation : plages et blocages supprimés, suspension : rien), `AgendaApiTests` (appartenance révoquée puis mêmes heures dans un autre établissement), `RecalculationTriggersTests`, `AgendaBrokerRoundTripTests`, `ActRepublicationNoSideEffectTests` | OK (CI) |
| CT-15-015 | Matrice des politiques des routes nouvelles (anonyme, patient, praticien, confrère, secrétaire, accueil, administrateur d'établissement, autre établissement) ; égalité `x-policy` ; `listAvailableSlots` anonyme et limité en débit ; `Idempotency-Key` des créations | POL-100, POL-153, POL-154 | 5, 6 | Auto (API, `ContractCoverageTests`, Gateway) | Tests | `ContractCoverageTests` (Appointment, Gateway), `AgendaApiTests` (matrice des rôles ; `Given_NoIdempotencyKey_When_CreatingARuleOrABlock_Then_400`), `AgendaControllersTests.Given_CreationActions_When_Reflected_Then_TheyCarryIdempotent`, `PlatformRoutingTests`, `AnonymousRoutesContractTests`, `AnonymousRateLimitingTests`, `GatewayE2ETests` | OK (CI) |
| CT-15-016 | Contrats d'événements : `appointment.slots-changed` et `directory.site-changed` conformes à leur fiche (aucune donnée personnelle) | Catalogue § 6 | 4, 6 | Auto (tests de contrat) | Tests | `PlatformEventContractTests`, `EventClassificationRulesTests`, `SiteSettingsAndReferentialCommandTests` | OK (CI) |
| CT-15-017 | Parcours de bout en bout : le praticien crée une plage, la patiente anonyme la voit trier la recherche et ses créneaux sur la fiche ; le praticien bloque, les créneaux disparaissent | US-030, US-039 à US-041 | 10 | Auto (E2E) | Tests | `AgendaJourneyE2ETests.Given_APublishedPractitioner_When_CreatingARuleAndABlock_Then_TheSearchSortsByAvailabilityAndTheSlotsAppearAndDisappear` ; jeu `Seed` : `AgendaSeedTests` | OK (CI), E2E 55 sur 55, Seed 4 sur 4 |
| CT-15-018 | Écrans « Disponibilités » et « Agenda » du portail pro (dont largeur tablette) et créneaux des fiches patients : lisibles, états vides et erreurs traduits, `fr` et `en` | Spécifications § 5, D9, D10 | 7, 8 | Manuel | Tous | Pas-à-pas « Écrans » | À jouer |
| CT-15-019 | Performance du calcul des créneaux et de l'agenda (D14) : temps relevés et consignés | D14 | 5, 6 | Auto (mesure) | Tests | `AgendaApiTests.Given_APractitionerWithRulesOnTwoSites_…MedianTimeIsMeasured`, `AgendaReadAndAvailabilityTests.Given_TenPractitioners_…` ; mesures dans la note (créneaux : médiane 13 à 30 ms ; agenda : 11 à 20 ms) | OK (mesuré) |
| CT-15-020 | Clôture des itérations 13 et 14 : CT-14-023 et CT-14-024 constatés | D17 | 1 | Manuel (constat) | Utilisateur | CT-14-023 : run `images` vert sur `develop` après `a6472bb` ; CT-14-024 et CT-13-026 partie 1 : Flux ([RUNBOOKS](../../RUNBOOKS.md), « Cluster de recette k3s et Flux ») | À constater par l'utilisateur |
| CT-15-021 | Seneya Pro : connexion au realm `professionals` (TOTP si `mfa_required`), déverrouillage biométrique, choix de l'établissement actif ; un patient ne peut pas s'y connecter | D12 | 9 | Auto (Core, architecture) + Manuel (téléphone en USB) | Praticien, `establishment_admin`, P1 | `ActiveEstablishmentTests`, `EstablishmentChoiceViewModelTests`, `SessionPolicyTests`, `SessionMaxAgeTests`, règles de `Healthy.Mobile.ArchitectureTests` (client `healthy-pro-mobile`, authentification seulement dans UI, clé `healthy.session` figée) ; pas-à-pas « Seneya Pro » | OK (CI) ; volet manuel À jouer |
| CT-15-022 | Seneya Pro : agenda jour et semaine du praticien (le sien seulement) et de la secrétaire (praticien choisi), plages, blocages, statuts ; hors connexion : agenda en cache daté ; aucun trafic en clair dans l'APK Release | US-041, RG-047, D12 | 9 | Auto (Core, job `mobile`) + Manuel (téléphone en USB) | Praticien, `secretary` | `AgendaViewModelTests`, `AgendaApiAndCacheTests`, `AgendaItemStylesTests`, job `mobile` (APK Release Patient et Pro sans trafic en clair) ; pas-à-pas « Seneya Pro » | OK (CI) ; volet manuel À jouer |

## Pas-à-pas des cas manuels

Libellés en français (bascule `en` par le sélecteur **Langue**). Règles des itérations 12 à 14 à constater partout : formulaires affichés à la demande, messages visibles sans défilement, champs obligatoires signalés, libellés et erreurs traduits, listes à `floatLabel`, couleurs de la charte uniquement. Un écart se note dans « Campagne » (`ANO-15-xxx`) et se décrit dans « Anomalies ».

### Constat des clôtures (CT-15-020 ; étape 1, utilisateur)

| # | Action | Résultat attendu |
| --- | --- | --- |
| 1 | GitHub, onglet Actions : dernier run du workflow `images` sur `develop` (après `a6472bb`) | **CT-14-023** : vert, images publiées, scan Trivy à 0 |
| 2 | Procédure « Cluster de recette k3s et Flux » ([RUNBOOKS](../../RUNBOOKS.md)) : amorcer Flux | **CT-14-024 et CT-13-026 partie 1** : digests mis à jour sur `deploy/recette` (jamais `develop`), application par Flux, Job `migrations` à `Complete`, `bash deploy/scripts/smoke-recette.sh https://api.recette.seneya.local` vert |
| 3 | Reporter les constats dans les cahiers et notes des itérations 13 et 14 | Les deux itérations sont déclarées closes dans `planning/README.md` (D17) |

### Plages (CT-15-001, 003, 004 ; étape 2)

| # | Action | Résultat attendu |
| --- | --- | --- |
| 1 | Portail pro, praticien 3 du jeu, établissement du cabinet, **Disponibilités** | Liste des plages (vide ou du jeu), bouton d'ajout ; formulaire affiché à la demande |
| 2 | Ajouter : **lundi**, **08:00** à **12:00**, site, actes (30 et 45 minutes), case **Réservable en ligne** cochée, validité de la semaine | Plage créée, visible dans la liste (jour, heures, site, actes) |
| 3 | Établissement de la clinique (sélecteur d'établissement actif), ajouter **lundi 11:00 - 13:00** | **CT-15-001** : refus avec le message de chevauchement traduit (jour, heures de la plage en conflit, mention « dans un autre établissement » ; **aucun nom ni identifiant** de l'autre établissement) |
| 4 | Ajouter **lundi 12:00 - 14:00** à la clinique | Acceptée (plages adjacentes) |
| 5 | Ajouter **lundi 11:00 - 13:00** à la clinique avec une validité **postérieure** à celle du cabinet | Acceptée (validités disjointes) |
| 6 | Ajouter une plage **12:00 - 08:00** ; puis une plage avec un acte d'un autre praticien (jeu, ou API) ; un site d'un autre établissement | **CT-15-004** : refus `appointment.invalid_availability_rule`, message traduit par cause (heures, acte, site) |
| 7 | Modifier une plage (heures, actes), puis la **supprimer** (confirmation) | Liste à jour ; la plage supprimée ne produit plus de créneau (CT-15-005) |
| 8 | Ajouter une plage avec **Réservable en ligne** décoché | **CT-15-003** : plage listée avec la mention « non réservable en ligne » ; absente des créneaux publics (CT-15-005) ; présente dans l'**Agenda** |
| 9 | `secretary` de l'établissement : mêmes écrans, **choisir le praticien** | Gère les plages de tout praticien de l'établissement ; le praticien, lui, ne voit que les siennes |

### Créneaux sur la fiche (CT-15-005, 006, 007, 013 ; étape 3, web, visiteuse anonyme)

| # | Action | Résultat attendu |
| --- | --- | --- |
| 1 | Fenêtre privée, fiche du praticien du jeu : section **Créneaux** | Choix de l'**acte** (seuls les actes réservables en ligne) ; **7 jours** affichés par défaut |
| 2 | Acte de **30 minutes**, puis acte de **45 minutes** sur la même plage | **CT-15-005** : créneaux de 30 minutes seulement, puis de 45 minutes seulement (début de plage, pas égal à la durée) |
| 3 | Le jour courant : créneaux dans moins de 2 heures | **CT-15-006** : absents (délai minimal) ; au-delà de l'horizon (60 jours) : aucun jour proposé |
| 4 | `establishment_admin` : délai minimal à **0** ; recharger la fiche | Un créneau dans 1 heure apparaît ; rétablir ensuite le délai à 2 heures |
| 5 | Comparer les heures à celles de la plage du portail pro (Abidjan) | **CT-15-007** : mêmes heures (UTC+0, aucun décalage) |
| 6 | Choisir un créneau | Message **« Réservation disponible prochainement »** ; aucun bouton de réservation |
| 7 | Praticien sans plage | État vide « Aucune disponibilité » traduit |
| 8 | Page en `en` | Libellés et jours traduits |

### Blocages (CT-15-008 ; étape 4)

| # | Action | Résultat attendu |
| --- | --- | --- |
| 1 | Portail pro, **Disponibilités**, section **Blocages** : ajouter un blocage de la plage de lundi, motif « absence » | Blocage listé ; sur la fiche patient, les créneaux de cette période **disparaissent** ; le motif n'apparaît **jamais** côté patient |
| 2 | Ajouter un blocage qui **recoupe** le précédent | **CT-15-008** : refus `appointment.block_overlap`, message traduit |
| 3 | **Lever** le blocage | Les créneaux **reviennent** sur la fiche |
| 4 | Blocage sur une période contenant des rendez-vous | **Non rejouable avant l'itération 16** (aucun rendez-vous dans l'agenda) : refus avec la liste des rendez-vous (`appointment.block_has_appointments`) prouvé par les tests d'intégration (période `booked` posée) |

### Agenda et droits (CT-15-009, 010 ; étape 5)

| # | Action | Résultat attendu |
| --- | --- | --- |
| 1 | Praticien 3, **Agenda**, vues **Jour**, **Semaine**, **Mois** | **CT-15-010** : plages (dont celle non réservable en ligne), **blocages en pointillés**, aucun rendez-vous (itération 16) ; heures d'Abidjan |
| 2 | Filtres **Praticien** et **Site** | Praticien : seul son nom est proposé ; filtre par site opérationnel |
| 3 | Confrère de l'établissement (autre praticien du même établissement) : forcer l'agenda de praticien 3 (adresse ou API) | **CT-15-009** : `403` `appointment.agenda_not_allowed`, message traduit |
| 4 | `secretary` : **Agenda** | Tous les praticiens de l'établissement, choix du praticien ; plages et blocages visibles |
| 5 | `reception` : **Agenda** | Lecture de tous les agendas ; **aucun** bouton de gestion des plages ni des blocages |
| 6 | Praticien d'un autre établissement (identifiant demandé dans l'établissement actif) | `404` `appointment.professional_not_found` |
| 7 | `replacement` : **Agenda** | Son propre agenda seulement (pas de période de remplacement au MVP) |
| 8 | Statut des rendez-vous (couleur, icône, mot) | **Non rejouable avant l'itération 16** : prouvé par le Vitest d'AgendaDay sur des rendez-vous posés par le test |

### Prochaine disponibilité (CT-15-012 ; étape 6)

| # | Action | Résultat attendu |
| --- | --- | --- |
| 1 | Praticien sans plage : recherche patient, **Trier par disponibilité** | Il figure **après** les praticiens disponibles (repli distance puis nom) |
| 2 | `secretary` : créer une plage pour ce praticien | Quelques secondes après (projection asynchrone), la recherche le **trie selon sa prochaine disponibilité** |
| 3 | Filtre **Disponible avant** une date postérieure à sa première disponibilité, puis antérieure | Retenu, puis exclu |
| 4 | Bloquer sa première disponibilité, puis lever | La prochaine disponibilité **avance** puis **revient** ; un seul événement par changement réel (journal de Directory ou file) |
| 5 | Supprimer sa dernière plage | Il n'a plus de disponibilité (`NextAvailableAt` nul) ; le filtre « disponible avant » l'exclut |
| 6 | Passage du temps | Constaté par les tests (tâche horaire) ; non rejouable manuellement |

### Écrans (CT-15-018 ; étape 7)

| # | Action | Résultat attendu |
| --- | --- | --- |
| 1 | **Disponibilités** et **Agenda**, en `fr` puis `en` | Libellés, états vides et erreurs traduits ; rôles de la charte seulement ; blocages en pointillés lisibles |
| 2 | Largeur **tablette** (768 et 1024 px) | Mise en page adaptée : vue jour lisible, formulaire utilisable, pas de défilement horizontal de la page |
| 3 | Fiche patient (web) : créneaux | Lisibles, jours défilables, créneau choisi signalé |

### Application Patient (CT-15-013 ; étape 8, téléphone en USB, P1)

| # | Action | Résultat attendu |
| --- | --- | --- |
| 1 | Fiche du praticien du jeu : **Créneaux** | Choix de l'acte, jours, créneaux ; heures d'Abidjan |
| 2 | Choisir un créneau | **« Réservation disponible prochainement »** |
| 3 | Activer **Données réduites** ; rouvrir la fiche | **3 jours** au lieu de 7 |
| 4 | **Mode avion**, rouvrir la fiche | **Aucun créneau** (jamais de créneau en cache), message « Hors connexion » |

### Seneya Pro (CT-15-021, 022 ; étape 8, téléphone en USB)

| # | Action | Résultat attendu |
| --- | --- | --- |
| 1 | Lancer **Seneya Pro**, **Se connecter** (praticien du jeu) | Page Keycloak du realm `professionals` dans le navigateur système ; retour dans l'application par le schéma `ci.healthy.seneya.pro://callback` |
| 2 | Compte `establishment_admin` (`mfa_required`) | Enrôlement puis saisie du **TOTP** par la page Keycloak, jamais par l'application |
| 3 | Compte multi-établissements : **choix de l'établissement actif** | Liste issue du claim `establishments` ; le choix est **mémorisé** (réouverture de l'application) ; chaque appel porte `X-Establishment-Id` |
| 4 | Fermer l'application, la rouvrir | **Déverrouillage biométrique** demandé avant l'agenda ; refus : retour à la connexion |
| 5 | Se connecter avec **P1** (compte du realm `patients`) | **CT-15-021** : refus, aucune session (autre realm) |
| 6 | Onglet **Agenda**, vues **Jour** et **Semaine** (praticien) | **CT-15-022** : son agenda seulement, plages, blocages en pointillés ; **lecture seule** (aucun bouton de gestion) |
| 7 | `secretary` : **choisir le praticien** | Agenda du praticien choisi ; un praticien étranger à l'établissement actif : refus |
| 8 | **Mode avion**, rouvrir l'agenda | Dernier agenda **en cache**, marqué **« Données du <date> »** |
| 9 | APK Release (job `mobile`) | Aucun trafic en clair vers `10.0.2.2` ni `localhost` (vérifié par le job) |

## Campagne

| CT | Date | Version testée | Testeur | Résultat | Anomalie | Commentaire |
| --- | --- | --- | --- | --- | --- | --- |
| CT-15-001 à CT-15-022 | | | | Non joué | | Campagne à jouer à la Task 11 (point d'arrêt 5) |

## Anomalies

| Anomalie | CT | Constat | Cause | Correction | Statut |
| --- | --- | --- | --- | --- | --- |
| | | | | | |

## Synthèse

À compléter à la fin de la campagne : cas **Auto** constatés par la CI de la PR, cas manuels OK, KO ou non joués avec justification, anomalies ouvertes, décision de recette de l'utilisateur. Détail de la réalisation : [note de l'itération 15](../implementation-notes/iteration-15.md).
