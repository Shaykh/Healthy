# Iteration 15 - Agenda et disponibilités

**Goal:** Un praticien (ou son secrétariat) définit ses plages récurrentes par site et par acte, bloque une période et consulte son agenda du jour, de la semaine ou du mois dans le portail pro et dans l'application Seneya Pro ; une patiente voit les créneaux libres d'un praticien pour un acte sur sa fiche (web patient et application Patient), et l'annuaire trie enfin par prochaine disponibilité.
**Architecture:** **Appointment** passe au modèle de la plateforme pour l'agenda : tables `availability_rules` et `slots` (DAT § 7) sous RLS par établissement, contrainte d'exclusion `btree_gist` sur les périodes occupées d'un praticien **tous établissements confondus** (RG-033) ; créneaux libres calculés à la demande à partir des règles, des actes, des paramètres de l'établissement et des périodes occupées ; projections locales alimentées par Staff (actes, appartenances, profils) et Directory (paramètres, sites) ; publication de `appointment.slots-changed` vers Directory, dont le consommateur existe depuis l'itération 14. Le rendez-vous lui-même (réservation, statuts) reste l'ancien agrégat jusqu'à l'itération 16.
**Tech Stack:** .NET 10, ASP.NET Core, EF Core + Npgsql, PostgreSQL 19 (`btree_gist`, `tstzrange`), RabbitMQ (outbox), xUnit, Shouldly, Moq, Testcontainers ; Angular 22.3, Angular Material, Vitest ; .NET MAUI 10 ; GitHub Actions ; k3s de recette.
**Reference executable:** `Healthy.Appointment/`, `Healthy.Directory/` (un événement), `Healthy.Shared/`, `Healthy.Gateway/`, `Healthy.Web/projects/{shared,pro-portal,patient-web}/`, `Healthy.Mobile/src/Healthy.Mobile.{Core,UI,Patient,Pro}/`, `docker/keycloak/` (client mobile du realm `professionals`), `Healthy.E2E/` ; contrats : [`openapi.yaml`](../docs/api-reference/openapi.yaml) (tags Rendez-vous, Agenda) ; [catalogue](../docs/events/catalogue-evenements.md) § 6.2 ; [spécifications « Rendez-vous »](../docs/cadrage/HEALTHY-Specifications-Fonctionnelles-RendezVous.md) (US-030, US-039 à US-041, RG-030, RG-031, RG-033, RG-045, RG-047, RG-048, § 5 écrans) ; [spécifications « Annuaire »](../docs/cadrage/HEALTHY-Specifications-Fonctionnelles-Annuaire.md) (critères reportés : US-020 c2, US-022 c2, US-023 c1) ; [sécurité](../docs/cadrage/HEALTHY-Securite.md) § 3 (`own-agenda`) et § 4 (POL-100, POL-153, POL-154) ; [DAT](../docs/cadrage/HEALTHY-Architecture-Technique.md) § 4 et 7 ; [guide de conception](../docs/cadrage/HEALTHY-Guide-Conception-Technique.md) A.1 à A.12, B.2, C ; charte (composants SlotPicker et AgendaDay, [Healthy.DesignSystem](../Healthy.DesignSystem/README.md)).

## Analyse de l'itération 14 et de l'existant

- **Itération 14 fusionnée** (PR #74, `d933634`), recette web et mobile jouée (ANO-14-01 à 13 corrigées pendant les séances), revues de fin 1 et 2 traitées. **Non déclarée close** dans le § 4 bis : CT-14-023 (images publiées, run `images` de `develop` après le correctif `a6472bb` de l'image de base) et CT-14-024 / CT-13-026 partie 1 (Flux) restent à constater par l'utilisateur. Ces constats ne bloquent pas le code de l'itération 15 ; ils sont repris en Task 1 (D17).
- **Directory** : la projection `search_entries` porte `next_available_at` et consomme `appointment.slots-changed` (tests avec un événement publié par le test, D1 de l'itération 14) ; tant que la valeur est nulle, le tri par défaut retombe sur la distance puis le nom, et `availableBefore` ne retient rien. **Livrés jusqu'à l'API, à vérifier de bout en bout ici** : US-020 c2, US-022 c2, US-023 c1 (volet créneaux). Les paramètres d'établissement (`BookingHorizonDays`, `MinimumNoticeHours`, `FreeCancellationHours`) sont versionnés et publiés par `directory.establishment-settings-changed` ; **aucun événement ne décrit les sites** (création, modification, désactivation).
- **Staff** : `staff.act-changed` (durée, `OnlineBooking`, `Deleted`), `staff.membership-changed` (rôles, statut), `staff.professional-profile-changed` (nom affiché), `staff.professional-suspended` publiés ; le consommateur Appointment de `staff.act-changed` est « prévu, non réalisé » au catalogue. Le rôle `replacement` existe, **sans période ni praticien remplacé** (remplacements avancés en phase 2).
- **Appointment** : **ancien modèle** antérieur à la plateforme : agrégat `Appointment` (`PatientId`, `StaffId`, `AppointmentTime`), routes `/api/appointments/...` figées dans `Contract/legacy-endpoints.txt`, aucune entité `IEstablishmentScoped`, aucune RLS, aucune projection, migrations limitées à l'outbox. Aucune des routes de l'agenda n'est servie.
- **Contrat** : `listAvailableSlots`, `getAgenda`, `listAvailabilityRules`, `createAvailabilityRule`, `updateAvailabilityRule`, `blockSlots` existent. **Écarts relevés à la préparation** (corrigés en Task 3 avant tout code) : `AvailabilityRule` (réponse) sans `actIds`, `onlineBooking`, `validFrom`, `validTo` ; aucune suppression de plage ni levée de blocage ; `listAvailabilityRules` sans filtre (praticien, site) ; `listAvailableSlots` sans `actId` obligatoire, sans fenêtre bornée ni `400`, `Slot` sans `actId` ; aucun refus `409` de chevauchement (RG-033) ni de blocage sur des rendez-vous (RG-045, « avec la liste des rendez-vous à traiter ») ; `Agenda` sans les plages de disponibilité (écran « Agenda ») ; aucun code d'erreur `appointment.*` de l'agenda.
- **Gateway** : `listAvailableSlots` est encore dans `NotYetRouted` (`AnonymousRoutesContractTests`) ; aucune route `/api/v1/slots`, `/api/v1/agenda`, `/api/v1/availability-rules`.
- **Clients** : portail pro sans écran d'agenda ni de disponibilités ; fiches praticien du web patient et de l'application Patient sans créneaux ; application **Pro** mobile au stade du socle (accueil et paramètres, **sans connexion**).
- **E2E et données** : jeu `Seed` de l'itération 14 (6 établissements, 12 praticiens, actes) sans aucune plage.

## Objectif

Livrer US-039 (disponibilités), US-040 (blocages), US-041 (agenda, portail pro et application Seneya Pro) et US-030 (créneaux visibles par la patiente, sans réservation) ; publier la prochaine disponibilité vers l'annuaire et vérifier de bout en bout les critères reportés de l'itération 14.

## Périmètre

**Inclus :** US-030, US-039, US-040, US-041 ; reprise de bout en bout de US-020 c2, US-022 c2, US-023 c1 (D1 de l'itération 14) ; contrat complété (D2) ; modèle des créneaux (D3) ; projections d'Appointment et événement `directory.site-changed` (D4) ; chevauchement entre établissements (D5) ; blocages (D6) ; agenda et droits (D7) ; prochaine disponibilité (D8) ; écrans « Disponibilités » et « Agenda » du portail pro (D9) ; créneaux sur les fiches patients (D10) ; jeu de recette étendu (D11) ; connexion professionnelle et agenda en lecture dans Seneya Pro (D12).

**Exclus :** réservation, annulation, déplacement, liste d'attente, SMS et rappels (itération 16, y compris US-039 c2 volet « le secrétariat peut y réserver », D3) ; accueil et file d'attente (itération 18) ; refonte de l'ancien agrégat `Appointment` et retrait des routes `/api/appointments/...` (itération 16) ; gestion des plages et blocages dans Seneya Pro (lecture seule de l'agenda, D12) ; périodes de remplacement (phase 2, D7) ; synchronisation avec des agendas externes AGE-015 (phase 2) ; jours fériés et fermetures d'établissement automatiques (blocages manuels seulement).

### Choix de cadrage

| N° | Décision | Justification |
| --- | --- | --- |
| D1 | **Ancien modèle conservé à côté** : les nouvelles tables de l'agenda sont créées dans `HealthyAppointment` avec les conventions de la plateforme (`IEstablishmentScoped`, RLS `establishment_isolation`, test croisé entre deux établissements par table) ; l'ancien agrégat et ses routes ne sont pas modifiés (la liste figée `legacy-endpoints.txt` ne change pas). | La refonte du rendez-vous appartient à l'itération 16 (réservation) ; la mélanger ici doublerait le lot sans livrable vérifiable. |
| D2 | **Contrat d'abord (Task 3)** : `AvailabilityRule` complet (`establishmentId`, `actIds`, `onlineBooking`, `validFrom`, `validTo`) ; **`deleteAvailabilityRule`** (`DELETE /api/v1/availability-rules/{ruleId}`, POL-154) ; `listAvailabilityRules` filtrable par `professionalId` et `siteId` ; `createAvailabilityRule` et `updateAvailabilityRule` : `409` `appointment.availability_overlap` (extension `conflicts` : jour, heures, `sameEstablishment`, sans identifiant ni nom de l'autre établissement), `400` `appointment.invalid_availability_rule` (heures, jour, acte hors du praticien ou de l'établissement, site inconnu, `validTo` avant `validFrom`) ; `listAvailableSlots` : `professionalId` et `actId` obligatoires, `siteId` facultatif, fenêtre `from`-`to` par défaut de 7 jours, au plus 31, `400` `appointment.invalid_slot_query` ; `Slot` : `actId`, `siteId`, `state` (seul `free` est servi en public) ; `blockSlots` : `201` `Block` (identifiant, période, motif), `409` `appointment.block_has_appointments` (extension `appointments` : identifiants et débuts), `409` `appointment.block_overlap` ; **`unblockSlots`** (`DELETE /api/v1/slots/block/{blockId}`, POL-154) ; `getAgenda` : `professionalIds` en liste, `siteId`, `availability` (plages de la période, site, `onlineBooking`), `blocks` ; `403` `appointment.agenda_not_allowed`, `404` `appointment.professional_not_found`. Catalogue § 6.2 : fiche détaillée d'`appointment.slots-changed` (producteur réalisé), **`directory.site-changed`** (D4), consommateurs nouveaux d'Appointment. Clients régénérés. | Règle « contrat d'abord » (`CLAUDE.md`) ; chaque ajout répond à une règle, un critère ou un écran (§ 5 « Disponibilités », « Agenda »). |
| D3 | **Créneaux calculés, occupation matérialisée** (point ouvert 1) : les créneaux libres ne sont pas stockés ; ils sont calculés à la demande depuis les plages valides, la **durée de l'acte** (pas égal à la durée, à partir du début de la plage, RG-030), l'horizon et le délai minimal de l'établissement (défauts 60 jours et 2 heures, RG-030, RG-031), moins les **périodes occupées**. La table `slots` ne contient que les périodes occupées (`held`, `booked`, `blocked`), protégées par `EXCLUDE USING gist (professional_id WITH =, period WITH &&)` sans condition d'établissement. Identifiant d'un créneau libre : **UUID v5 déterministe** (praticien, site, acte, début), que le serveur recalcule à la réservation (contrat de `bookAppointment` ajusté à l'itération 16). Une plage `onlineBooking = false` ne produit aucun créneau public ; elle apparaît dans l'agenda (D7) et sera réservable par le secrétariat à l'itération 16. **Écart du DAT** (`slots.state = free` non matérialisé) consigné. | Des actes de durées différentes sur une même plage produiraient des créneaux libres qui se chevauchent, incompatibles avec la contrainte d'exclusion ; le calcul évite une tâche de régénération sur 60 jours à chaque modification ; la contrainte reste la garantie de RG-032 et RG-033 à la réservation. |
| D4 | **Projections d'Appointment** (DAT P2, aucune lecture d'une autre base) : `acts` (`staff.act-changed` : praticien, établissement, durée, `OnlineBooking`, `Deleted`), `establishment_practitioners` (`staff.membership-changed`, `staff.professional-suspended` : rôles actifs, nom affiché par `staff.professional-profile-changed`), `booking_settings` (`directory.establishment-settings-changed` : horizon, délai minimal), `sites` (**`directory.site-changed`**, nouveau : `EstablishmentId`, `SiteId`, `Name`, `Active` ; classification `internal` ; publié par Directory à chaque création, modification ou désactivation d'un site, et une fois par site existant par une commande de rattrapage). Consommateurs idempotents (store durable de l'itération 02), rejouables. | La validation d'une plage (acte du praticien, site de l'établissement, praticien actif) et le calcul des créneaux (durée, horizon, délai) en dépendent. |
| D5 | **Chevauchement entre établissements (RG-033, US-039 c1)** : une plage nouvelle ou modifiée est refusée si elle recoupe, pour le même praticien et sur des validités qui se recoupent, une autre de ses plages (même jour, intervalles horaires qui se recoupent), **quel que soit l'établissement**. Lecture des plages des autres établissements par une **vue système en lecture seule** `professional_availability_windows` (praticien, jour, heures, validité, `establishment_id` ; aucune autre colonne), même modèle que les vues système de Directory, figée par un test d'architecture ; sérialisation par `pg_advisory_xact_lock` sur le praticien pendant la création ou la modification (deux plages concurrentes dans deux établissements : une seule réussit, test de concurrence). | La RLS masque les plages des autres établissements ; la contrainte d'exclusion ne couvre que les périodes occupées, pas les plages récurrentes. |
| D6 | **Blocages (US-040, RG-045)** : un blocage est une période `blocked` de `slots` (motif facultatif, jamais affiché au patient) ; refusé avec la liste des rendez-vous qui le recoupent (`409` `appointment.block_has_appointments`) ; un blocage qui recoupe un autre blocage du même praticien est refusé (`409` `appointment.block_overlap`, levée par la contrainte d'exclusion, quel que soit l'établissement) ; levée par `unblockSlots`. Les rendez-vous de l'agenda n'existant qu'à partir de l'itération 16, le refus est prouvé par des tests qui posent une période `booked`. | RG-045 ; la contrainte d'exclusion protège aussi le blocage contre une réservation concurrente à l'itération 16. |
| D7 | **Agenda et droits (US-041, RG-047, POL-153, POL-154)** : `getAgenda` rend, pour la période et les praticiens demandés de l'établissement actif, les plages (`availability`), les blocages (`blocks`) et les rendez-vous (`appointments`, **vides jusqu'à l'itération 16** : l'ancien modèle n'a pas d'établissement). `practitioner` : son agenda seulement (un confrère de l'établissement : `403` `appointment.agenda_not_allowed`) ; `secretary`, `reception`, `establishment_admin` : tous les praticiens de l'établissement ; un praticien hors de l'établissement : `404`. **`replacement`** : son propre agenda seulement, faute de période de remplacement (point ouvert 4). POL-154 : le praticien gère ses plages et blocages, le secrétariat et `establishment_admin` ceux de tout praticien de l'établissement ; `reception` lit sans gérer. Heures en `Africa/Abidjan` (RG-048, fuseau en configuration). | Spécifications US-041 ; sécurité § 3 et 4 ; remplacements avancés en phase 2. |
| D8 | **Prochaine disponibilité** : à chaque création, modification ou suppression de plage, blocage ou levée, et pour les acte ou paramètres consommés, Appointment recalcule la première disponibilité **réservable en ligne** du praticien **par site** et publie `appointment.slots-changed` (`ProfessionalId`, `SiteId`, `NextAvailableAt`, nul sans disponibilité) par l'outbox, seulement si la valeur change ; une **tâche horaire** recalcule les valeurs devenues passées ou entrées dans le délai minimal (`FOR UPDATE SKIP LOCKED`, comme l'anonymisation de l'itération 13), table `next_availabilities` (praticien, site, valeur publiée). Directory (consommateur existant) met à jour `search_entries` ; le tri par disponibilité, le filtre « disponible avant » et la fiche (US-020 c2, US-022 c2, US-023 c1) sont vérifiés de bout en bout. | DAT § 7 (index de recherche alimenté par événements) ; sans recalcul périodique, la prochaine disponibilité deviendrait fausse avec le temps. |
| D9 | **Écrans du portail pro** (spécifications § 5) : **Disponibilités** (plages récurrentes par jour, site et actes, case « réservable en ligne », validité ; chevauchement refusé avec le message de `conflicts` ; blocages listés, ajout et levée ; refus RG-045 avec la liste des rendez-vous) et **Agenda** (vues jour, semaine, mois ; filtres praticien et site ; plages, **blocages en pointillés**, rendez-vous avec statut en couleur, icône et mot, composant AgendaDay ; le secrétariat choisit le praticien, le praticien ne voit que le sien). Règles de recette des itérations 12 à 14 appliquées d'emblée (messages visibles, `fr` et `en`, rôles de la charte uniquement, états vides et erreurs traduits, `floatLabel` des listes). | US-039 à US-041 ; leçons des recettes 12 à 14. |
| D10 | **Créneaux côté patient (US-030)** (point ouvert 3) : sur la fiche praticien du web patient et de l'application Patient, choix de l'acte (actes réservables en ligne) puis des jours et créneaux (composant SlotPicker, heure d'Abidjan) ; **sans réservation** : le choix d'un créneau affiche « Réservation disponible prochainement » (bouton retiré à l'itération 16) ; mode « données réduites » : 3 jours au lieu de 7 ; hors connexion : aucun créneau (jamais de créneau en cache, il serait faux). | US-030 et volet créneaux de US-023 c1 ; l'écran sert de base à la réservation de l'itération 16. |
| D11 | **Jeu de recette étendu** : le jeu `Seed` de l'itération 14 reçoit des plages (un praticien sur deux établissements avec plages adjacentes, un praticien sans plage, une plage non réservable en ligne, un acte de 30 minutes et un de 45, un blocage), toujours par l'API et idempotent. | Recette manuelle et E2E de bout en bout. |
| D12 | **Seneya Pro : connexion et agenda en lecture** (point ouvert 2, tranché le 21/12/2026 : inclus) : connexion OIDC (code avec PKCE) au realm `professionals` par un client public mobile dédié (`healthy-pro-mobile`, redirection par schéma d'application ; **existe déjà** dans les exports de `docker/keycloak/` et de `deploy/k8s/` depuis l'itération 11 : à ajuster, pas à créer ; pas de jeton hors ligne, REV-11-004 maintenue), enrôlement et saisie TOTP par la page Keycloak quand `mfa_required` l'exige, jeton de rafraîchissement en `SecureStorage` et déverrouillage biométrique (même `SessionPolicy` que l'application Patient, mutualisée dans Core) ; **choix de l'établissement actif** parmi le claim `establishments` (en-tête `X-Establishment-Id`, mémorisé) ; onglet **Agenda** : vues jour et semaine, praticien choisi pour le secrétariat, plages, blocages en pointillés, statut des rendez-vous en couleur, icône et mot ; **lecture seule** (plages et blocages se gèrent dans le portail pro) ; hors connexion : dernier agenda en cache marqué « Données du <date> » ; trafic en clair en Debug seulement, comme l'application Patient. | Choix de l'utilisateur (≈ + 2,5 j/h) ; la lecture seule borne le lot ; la connexion servira l'accueil sur tablette (itération 18). |
| D13 | **Gateway** : routes `slots-v1` (anonyme, limitation de débit des routes publiques), `agenda-v1`, `availability-rules-v1` vers `appointment-api` ; `NotYetRouted` réduite au webhook de paiement ; tests de routage et de politique. | Contrat ; limite de l'itération 14. |
| D14 | **Performance** : calcul des créneaux d'un praticien sur 7 jours en moins de 100 ms côté service et `getAgenda` d'un établissement de 10 praticiens sur un mois en moins de 300 ms sur le jeu de recette, mesurés et consignés (`EXPLAIN` des requêtes de périodes occupées). | Le calcul à la demande (D3) doit rester borné ; cache reporté à l'itération 19. |
| D15 | **Pile, CI et documentation** : projet d'intégration d'Appointment étendu (déjà au job `integration` : vérifier) ; seuils de couverture relevés (cliquet) ; `CLAUDE.md` (agenda, vue système d'Appointment, `directory.site-changed`), `README.md`, `docs/RUNBOOKS.md` (rattrapage des sites, recalcul des prochaines disponibilités, plages du jeu de recette), README d'Appointment, écarts du DAT (D3, D5). | Règles de `CLAUDE.md`. |
| D16 | **Traçabilité** : matrice complétée (US-030, US-039 à US-041 ; US-020 c2, US-022 c2, US-023 c1 passés de « jusqu'à l'API » à « bout en bout » ; US-039 c2 volet secrétariat renvoyé à l'itération 16). | Adaptation P3. |
| D17 | **Clôture des itérations 13 et 14** : si elles ne sont pas encore constatées au démarrage, CT-14-023 (run `images` vert sur `develop` après `a6472bb`) et CT-14-024 / CT-13-026 partie 1 (Flux) sont relevés par l'utilisateur et reportés dans les notes et cahiers des itérations 13 et 14 ; les deux itérations sont déclarées closes dans `planning/README.md`. Aucun code de l'itération 15 n'en dépend. | Réserves restantes de l'itération 14. |

## Livrables

| Livrable | Chemin cible | Résultat attendu |
| --- | --- | --- |
| Note, recette, matrice | `docs/realisation/implementation-notes/iteration-15.md`, `docs/realisation/recette/iteration-15.md`, `docs/realisation/recette/matrice-tracabilite.md` | Trace, CT-15-001 à 022, D16 |
| Contrat | `docs/api-reference/openapi.yaml`, `docs/events/catalogue-evenements.md`, `docs/cadrage/HEALTHY-Securite.md` § 4 (POL-154 : `deleteAvailabilityRule`, `unblockSlots`), `docs/cadrage/HEALTHY-Architecture-Technique.md` § 7 (tables d'Appointment, D3, D5), clients générés (Angular, Kiota) | D2 |
| Appointment | `Healthy.Appointment/src/…` (plages, blocages, calcul des créneaux, agenda, projections, prochaine disponibilité, tâche horaire, vue système), migration `AddAgenda`, tests | D1, D3 à D8, D14 |
| Directory | `directory.site-changed` publié, commande de rattrapage | D4 |
| Gateway | routes de l'agenda et des créneaux, `NotYetRouted` réduite, tests | D13 |
| Web | `pro-portal` (Disponibilités, Agenda), `patient-web` (créneaux de la fiche), `shared` (composants SlotPicker et AgendaDay) | D9, D10 |
| Mobile | `Healthy.Mobile/src/Healthy.Mobile.{Core,UI,Patient}/` (créneaux de la fiche) ; `Healthy.Mobile/src/Healthy.Mobile.Pro/` et Core (connexion professionnelle, établissement actif, agenda en lecture) | D10, D12 |
| Keycloak | `docker/keycloak/` (client `healthy-pro-mobile` du realm `professionals`), `deploy/scripts/build-recette-realms.py` | D12 |
| E2E et données | `Healthy.E2E/` (parcours agenda et disponibilités, créneaux publics, tri par disponibilité ; `Seed` étendu) | D8, D11 |
| Documentation | `CLAUDE.md`, `README.md`, `docs/RUNBOOKS.md`, README d'Appointment, écarts du DAT ; clôture des itérations 13 et 14 | D15, D17 |

## Tâches principales

### Task 1: Initialiser la trace de réalisation de l'itération 15

**Files:**
- Create: `docs/realisation/implementation-notes/iteration-15.md`
- Modify: `docs/realisation/README.md` (section « Iteration 15 - Agenda et disponibilités » : contrats ci-dessus ; statut), `docs/realisation/recette/matrice-tracabilite.md`, `planning/README.md` (D17)

- [x] **Step 1:** créer la branche `iteration/15_agenda` depuis `develop` à jour ; consigner la référence de base (`git rev-parse HEAD`).
- [x] **Step 2:** créer la note (décisions D1 à D17, réponses aux points ouverts, validations attendues, prérequis : Docker sous WSL, cluster k3s de recette, téléphone en USB pour le volet mobile).
- [x] **Step 3:** compléter la matrice (D16).
- [ ] **Step 4:** D17 : relever avec l'utilisateur l'état de CT-14-023 et CT-14-024 ; s'ils sont constatés, compléter les notes et cahiers des itérations 13 et 14 et déclarer les deux itérations closes.

### Task 2: Rédiger le cahier de recette

**Files:** Create: `docs/realisation/recette/iteration-15.md`

- [x] **Step 1:** cas de test dérivés des critères d'acceptation, prérequis (jeu D11, comptes praticien, secrétaire, accueil, administrateur d'établissement), pas-à-pas des cas manuels (portail pro sur le cluster k3s, y compris en largeur tablette ; volets mobiles, application Patient et Seneya Pro, sur téléphone en USB, section « Campagne mobile ») :

| CT | Objet | Couvre | Type |
| --- | --- | --- | --- |
| CT-15-001 | Plage du lundi 8 h - 12 h au cabinet : une plage du lundi 11 h - 13 h à la clinique est refusée avec le message de chevauchement ; plages adjacentes (12 h - 14 h) acceptées ; validités disjointes acceptées | US-039 c1, RG-033, D5 | Auto (Domain, intégration croisée) + Manuel |
| CT-15-002 | Deux créations concurrentes de plages qui se recoupent dans deux établissements : une seule réussit | RG-033, D5 | Auto (intégration, concurrence) |
| CT-15-003 | Plage non réservable en ligne : aucun créneau public ; plage visible dans l'agenda | US-039 c2 (volet patient ; volet secrétariat à l'itération 16), D3 | Auto (intégration) + Manuel |
| CT-15-004 | Plage invalide (heures inversées, acte d'un autre praticien, site d'un autre établissement, praticien inactif) refusée avec `appointment.invalid_availability_rule` ; modification et suppression d'une plage | US-039, D2 | Auto (API) + Manuel |
| CT-15-005 | Acte de 30 minutes : créneaux de 30 minutes seulement ; acte de 45 minutes sur la même plage : créneaux de 45 minutes | US-030 c1, RG-030 | Auto (Domain, intégration) + Manuel |
| CT-15-006 | Créneau dans 1 heure absent (délai de 2 heures) ; délai porté à 0 par le paramètre : présent ; au-delà de l'horizon : absent | US-030 c2, RG-031, RG-030 | Auto (Domain, intégration) + Manuel |
| CT-15-007 | Heures affichées à l'heure d'Abidjan (web patient, application, portail pro) | RG-048 | Auto (Vitest, Core) + Manuel |
| CT-15-008 | Blocage d'une plage contenant deux rendez-vous : refusé avec la liste ; blocage libre accepté, créneaux retirés, levée qui les rétablit ; blocage qui recoupe un blocage refusé | US-040, RG-045, D6 | Auto (intégration) + Manuel (sans rendez-vous avant l'itération 16) |
| CT-15-009 | Un praticien qui ouvre l'agenda d'un confrère : refusé ; la secrétaire voit tous les praticiens de l'établissement ; un praticien d'un autre établissement : `404` ; `replacement` : son agenda seulement | US-041 c1, RG-047, POL-153, D7 | Auto (API, matrice des politiques) + Manuel |
| CT-15-010 | Agenda jour, semaine, mois : plages, blocages en pointillés, statut de chaque rendez-vous en couleur, icône et mot (rendez-vous posés par le test avant l'itération 16) | US-041 c2, D9 | Auto (Vitest) + Manuel (volet rendez-vous à l'itération 16) |
| CT-15-011 | Isolation : plages, blocages et agenda d'un établissement invisibles depuis un autre (RLS, test croisé par table) ; la vue système n'expose que les colonnes prévues | P4, D1, D5 | Auto (intégration, architecture) |
| CT-15-012 | Prochaine disponibilité : création d'une plage, blocage, suppression, passage du temps (tâche horaire) : `appointment.slots-changed` publié seulement au changement ; la recherche trie par disponibilité, le filtre « disponible avant » retient le praticien | US-020 c2, US-022 c2, D8 | Auto (intégration RabbitMQ, E2E) + Manuel |
| CT-15-013 | Fiche praticien (web patient, application) : choix de l'acte, jours, créneaux ; « Réservation disponible prochainement » ; données réduites : 3 jours ; hors connexion : aucun créneau | US-030, US-023 c1, D10 | Auto (Vitest, Core) + Manuel (web, mobile) |
| CT-15-014 | Projections : acte supprimé ou passé hors ligne, praticien suspendu, appartenance révoquée, site désactivé, paramètres modifiés : créneaux recalculés ; rejeu des événements sans effet de bord | D4 | Auto (intégration) |
| CT-15-015 | Matrice des politiques des routes nouvelles (anonyme, patient, praticien, confrère, secrétaire, accueil, administrateur d'établissement, autre établissement) ; égalité `x-policy` ; `listAvailableSlots` anonyme et limité en débit ; `Idempotency-Key` des créations | POL-100, POL-153, POL-154 | Auto (API, `ContractCoverageTests`, Gateway) |
| CT-15-016 | Contrats d'événements : `appointment.slots-changed` et `directory.site-changed` conformes à leur fiche (aucune donnée personnelle) | Catalogue § 6 | Auto (tests de contrat) |
| CT-15-017 | Parcours de bout en bout : le praticien crée une plage, la patiente anonyme la voit trier la recherche et ses créneaux sur la fiche ; le praticien bloque, les créneaux disparaissent | US-030, US-039 à US-041 | Auto (E2E) |
| CT-15-018 | Écrans « Disponibilités » et « Agenda » du portail pro (dont largeur tablette) et créneaux des fiches patients : lisibles, états vides et erreurs traduits, `fr` et `en` | Spécifications § 5, D9, D10 | Manuel |
| CT-15-019 | Performance du calcul des créneaux et de l'agenda (D14) : temps relevés et consignés | D14 | Auto (mesure) |
| CT-15-020 | Clôture des itérations 13 et 14 : CT-14-023 et CT-14-024 constatés | D17 | Manuel (constat) |
| CT-15-021 | Seneya Pro : connexion au realm `professionals` (TOTP si `mfa_required`), déverrouillage biométrique, choix de l'établissement actif ; un patient ne peut pas s'y connecter | D12 | Auto (Core) + Manuel (téléphone en USB) |
| CT-15-022 | Seneya Pro : agenda jour et semaine du praticien (le sien seulement) et de la secrétaire (praticien choisi), plages, blocages, statuts ; hors connexion : agenda en cache daté ; aucun trafic en clair dans l'APK Release | US-041, RG-047, D12 | Auto (Core, job `mobile`) + Manuel (téléphone en USB) |

### Task 3: Mettre le contrat à jour (D2, D4)

**Files:**
- Modify: `docs/api-reference/openapi.yaml`, `docs/events/catalogue-evenements.md`, `docs/cadrage/HEALTHY-Securite.md` (§ 4), `docs/cadrage/HEALTHY-Architecture-Technique.md` (§ 7 : `availability_rules`, `slots` (occupation seulement, D3), `acts`, `establishment_practitioners`, `booking_settings`, `sites`, `next_availabilities`, vue `professional_availability_windows`)
- Regenerate: `Healthy.Web/projects/shared/api/src/generated/`, `Healthy.Mobile/src/Healthy.Mobile.Core/Api/Generated/`

- [x] **Step 1:** appliquer D2 à `openapi.yaml` (schémas, paramètres, `deleteAvailabilityRule`, `unblockSlots`, codes d'erreur et extensions `conflicts` et `appointments`).
- [x] **Step 2:** catalogue § 6.2 : `directory.site-changed` (producteur, consommateur, champs, classification `internal`) ; `appointment.slots-changed` (producteur réalisé, règle de publication de D8) ; consommateurs Appointment de `staff.act-changed`, `staff.membership-changed`, `staff.professional-profile-changed`, `staff.professional-suspended`, `directory.establishment-settings-changed`.
- [x] **Step 3:** sécurité et DAT (fichiers ci-dessus) ; client `healthy-pro-mobile` décrit dans la sécurité (§ jetons) avant son ajout au realm.
- [x] **Step 4:** régénérer les deux clients ; `git status --porcelain` ne montre que les fichiers générés attendus.
- [x] **Step 5:** **point d'arrêt 1** : validation du contrat par l'utilisateur avant tout code de service.

### Task 4: Appointment, projections et `directory.site-changed` (D1, D4)

**Files:** `Healthy.Appointment/src/{Domain,Application,Infrastructure,Api}/…` (projections, consommateurs) ; migration `AddAgenda` (extension `btree_gist`, tables, RLS, vue système, contrainte d'exclusion) ; `Healthy.Directory/src/…` (publication de `directory.site-changed`, commande de rattrapage) ; tests Domain, Infrastructure, intégration (croisés), architecture, contrat.

- [x] **Step 1:** tests rouges : consommateurs idempotents et rejouables (CT-15-014) ; test croisé entre deux établissements pour chaque table ; colonnes de la vue système figées.
- [x] **Step 2:** migration et projections ; règle d'architecture « tables d'Appointment sous RLS sauf vue système listée ».
- [x] **Step 3:** Directory : `directory.site-changed` à chaque création, modification ou désactivation de site ; commande de rattrapage (`publish-sites`, idempotente, runbook) ; test de contrat.

### Task 5: Appointment, plages, blocages et créneaux (D3, D5, D6)

**Files:** `Healthy.Appointment/src/…` (agrégats `AvailabilityRule` et période occupée, service de calcul des créneaux, commandes et requêtes, contrôleurs) ; `CqrsConventions` ; `FromServicesResolutionTests` ; `ContractCoverageTests`.

- [x] **Step 1:** tests rouges de CT-15-001 à 006 et 008 (Domain pour le calcul : durée, pas, délai, horizon, fuseau ; intégration pour le chevauchement entre établissements et la concurrence).
- [x] **Step 2:** plages (`create`, `update`, `delete`, `list`) avec vue système et verrou consultatif ; `Idempotency-Key` sur la création.
- [x] **Step 3:** blocages (`blockSlots`, `unblockSlots`) sur la contrainte d'exclusion.
- [x] **Step 4:** `listAvailableSlots` (anonyme, identifiant déterministe) ; mesure de CT-15-019 (créneaux).
- [x] **Step 5:** **point d'arrêt 2** (tâches 4 et 5).

### Task 6: Agenda, prochaine disponibilité et Gateway (D7, D8, D13)

**Files:** `Healthy.Appointment/src/…` (`GetAgenda`, `next_availabilities`, publication, tâche horaire) ; `Healthy.Gateway/src/Healthy.Gateway/appsettings.json`, tests de la Gateway ; `Healthy.E2E/…`.

- [x] **Step 1:** tests rouges de CT-15-009, 012 et 015.
- [x] **Step 2:** `getAgenda` et ses droits (`IAccessGuard`, `own-agenda`) ; mesure de CT-15-019 (agenda).
- [x] **Step 3:** prochaine disponibilité : recalcul sur changement, publication seulement si la valeur change, tâche horaire ; vérification avec Directory (intégration ou E2E).
- [x] **Step 4:** routes de la Gateway ; `NotYetRouted` réduite ; cas E2E anonyme `listAvailableSlots`.
- [x] **Step 5:** **point d'arrêt 3** (tâche 6).

### Task 7: Portail pro, Disponibilités et Agenda (D9)

**Files:** `Healthy.Web/projects/pro-portal/` (fonctionnalité `agenda` : écrans Disponibilités et Agenda), `shared/` (composant AgendaDay) ; tests Vitest.

- [x] **Step 1:** écrans et composants (charte uniquement, `fr` et `en`, états vides et erreurs) ; choix du praticien pour le secrétariat, praticien limité au sien.
- [x] **Step 2:** affichage des conflits (`conflicts`) et des rendez-vous à traiter (`appointments`) ; blocages en pointillés ; mise en page adaptative (tablette).

### Task 8: Créneaux sur les fiches patients (D10)

**Files:** `Healthy.Web/projects/patient-web/` (fiche praticien), `shared/` (composant SlotPicker) ; `Healthy.Mobile/src/Healthy.Mobile.{Core,UI,Patient}/` (fiche praticien) ; tests Vitest, Core, architecture.

- [x] **Step 1:** web patient : choix de l'acte, jours, créneaux, message « Réservation disponible prochainement ».
- [x] **Step 2:** application Patient : même écran ; données réduites (3 jours) ; hors connexion sans créneaux.

### Task 9: Seneya Pro, connexion et agenda en lecture (D12)

**Files:** `docker/keycloak/` (client `healthy-pro-mobile`), `deploy/scripts/build-recette-realms.py` ; `Healthy.Mobile/src/Healthy.Mobile.Core/` (`SessionPolicy` mutualisée, établissement actif, gestionnaire `X-Establishment-Id`, cache de l'agenda), `Healthy.Mobile.UI/` (composant AgendaDay MAUI), `Healthy.Mobile.Pro/` (connexion, choix de l'établissement, onglet Agenda) ; tests Core et architecture.

- [x] **Step 1:** tests rouges Core : choix et mémorisation de l'établissement actif, en-tête posé sur chaque appel, agenda limité au praticien connecté, cache daté.
- [x] **Step 2:** client Keycloak et connexion (TOTP par la page Keycloak, biométrie) ; test d'intégration de l'export du realm si le fournisseur le permet, sinon cas manuel CT-15-021.
- [x] **Step 3:** onglet Agenda (jour, semaine, choix du praticien pour le secrétariat), `fr` et `en` ; APK Release sans trafic en clair (job `mobile`).

### Task 10: Jeu de recette et E2E (D11)

**Files:** `Healthy.E2E/tests/…` (catégorie `Seed`, parcours CT-15-017), `docs/RUNBOOKS.md`.

- [x] **Step 1:** jeu D11 par l'API, idempotent.
- [x] **Step 2:** parcours E2E CT-15-017.
- [x] **Step 3:** **point d'arrêt 4** (tâches 7 à 10), recette manuelle possible.

### Task 11: Documentation et campagne (D15, D16)

**Files:** documentation de D15 ; note, cahier et matrice ; `planning/README.md`.

- [x] **Step 1:** documentation alignée ; `ci-local.sh` complet.
- [ ] **Step 2:** campagne de recette sur le cluster k3s (portail pro, web patient) et sur téléphone en USB (application Patient, Seneya Pro).
- [ ] **Step 3:** **point d'arrêt 5** (tâche 11), revue de fin d'itération, PR.

## Dépendances

- **Itération 14** : projection `search_entries` et consommateur de `appointment.slots-changed`, fiches publiques, jeu `Seed` ; **itération 12** : établissements, sites, paramètres, appartenances, actes ; **itération 11** : politiques POL-1xx, `IAccessGuard` ; **itération 09** : contexte d'établissement, RLS, idempotence.
- **Itération 16** (suivante) : réservation sur les créneaux calculés (identifiant déterministe, contrainte d'exclusion), rendez-vous dans l'agenda, US-039 c2 volet secrétariat.
- **Utilisateur** : validation du contrat au point d'arrêt 1 ; constats de clôture des itérations 13 et 14 (D17) ; recette.
- **Externe** : aucune.

## Critères d'acceptation

1. Un praticien, ou le secrétariat, définit, modifie et supprime des plages par jour, site et actes ; une plage qui recoupe une autre plage du même praticien est refusée, quel que soit l'établissement, y compris en concurrence (US-039 c1, RG-033).
2. Une plage non réservable en ligne ne produit aucun créneau public et apparaît dans l'agenda (US-039 c2, volet patient).
3. Les créneaux publics ont la durée de l'acte choisi, respectent le délai minimal et l'horizon de l'établissement, à l'heure d'Abidjan (US-030, RG-030, RG-031, RG-048).
4. Un blocage qui contient des rendez-vous est refusé avec leur liste ; un blocage libre retire les créneaux, sa levée les rétablit (US-040, RG-045).
5. L'agenda (jour, semaine, mois) montre plages, blocages et statuts ; un praticien ne voit pas l'agenda d'un confrère, le secrétariat voit tous ceux de l'établissement (US-041, RG-047) ; dans Seneya Pro, un professionnel se connecte, choisit son établissement et consulte l'agenda en jour et en semaine, y compris hors connexion (D12).
6. La prochaine disponibilité est publiée et tenue à jour dans le temps ; l'annuaire trie par disponibilité et filtre « disponible avant » de bout en bout ; la fiche montre les créneaux (US-020 c2, US-022 c2, US-023 c1, US-030).
7. Chaque table d'Appointment de l'agenda est isolée par établissement (test croisé), seule la vue système listée y fait exception ; chaque route respecte son `x-policy` ; chaque événement publié est conforme à sa fiche.
8. Aucun test existant supprimé ou affaibli sans justification écrite ; couverture au-dessus du cliquet ; CI verte.

## Tests et validations

```
dotnet build healthy.slnx
dotnet test Healthy.<Service>/Healthy.<Service>.slnx --filter "Category!=Integration"   # Shared, Appointment, Directory, Gateway
dotnet test Healthy.<Service>/Healthy.<Service>.slnx --filter "Category=Integration"    # sous WSL : Appointment, Directory
dotnet format Healthy.<Service>/Healthy.<Service>.slnx --verify-no-changes               # chaque solution touchée
cd Healthy.Web && npm ci && npm run generate:api && npx ng lint && npx ng test <projet> --watch=false --coverage && npx ng build <projet>   # shared, pro-portal, patient-web
pwsh Healthy.Mobile/scripts/generate-api.ps1 && dotnet test Healthy.Mobile/tests/Healthy.Mobile.Core.Tests && dotnet test Healthy.Mobile/tests/Healthy.Mobile.ArchitectureTests
dotnet build Healthy.Mobile/src/Healthy.Mobile.Patient -f net10.0-android -c Release
dotnet build Healthy.Mobile/src/Healthy.Mobile.Pro -f net10.0-android -c Release
dotnet format Healthy.Mobile/Healthy.Mobile.slnx --verify-no-changes
docker compose -f docker-compose.yml -f docker-compose.full.yml up -d --build && dotnet test Healthy.E2E/Healthy.E2E.slnx   # sous WSL
kustomize build deploy/k8s/overlays/recette | kubeconform -strict -summary
bash deploy/scripts/smoke-recette.sh https://<hôte de recette>
git status --porcelain   # vide après régénération des clients
bash scripts/ci-local/ci-local.sh   # avant la PR
```

Validation documentaire : `CLAUDE.md`, `README.md`, `RUNBOOKS.md`, README d'Appointment, catalogue (statuts et fiches), écarts du DAT ; note, cahier et matrice complets.

## Risques

| Risque | Impact | Mitigation |
| --- | --- | --- |
| Charge supérieure au découpage (6 j/h) : modèle de plateforme dans Appointment, projections, calcul des créneaux, deux écrans pro, créneaux web et mobile | Élevé | Réestimée à **≈ 12,5 j/h** (≈ 4,5 back-end, ≈ 3 portail pro, ≈ 1,5 créneaux patients, ≈ 2,5 Seneya Pro, ≈ 1 recette et documentation) ; Seneya Pro en lecture seule (D12) ; un lot non terminé est reporté et consigné plutôt que livré incomplet |
| Chevauchement entre établissements mal détecté (RLS, concurrence) | Élevé | Vue système dédiée, verrou consultatif par praticien, test de concurrence, contrainte d'exclusion sur les périodes occupées |
| Calcul à la demande trop lent (horizon, nombre de praticiens) | Moyen | Fenêtre bornée à 31 jours, index GiST sur les périodes, mesures D14, cache à l'itération 19 |
| Prochaine disponibilité périmée (temps qui passe, événement perdu) | Moyen | Tâche horaire, outbox, publication au changement seulement, rejeu idempotent côté Directory |
| Identifiant déterministe insuffisant pour la réservation (itération 16) | Faible | Décision consignée ; ajustement du contrat de `bookAppointment` prévu en tête de l'itération 16 |
| Fuseau horaire (serveurs en UTC, affichage) | Faible | Fuseau `Africa/Abidjan` en configuration, tests de conversion côté service et clients |
| Seneya Pro : connexion OIDC et TOTP sur mobile (redirection, navigateur système), première mise en œuvre côté professionnel | Moyen | Même socle que l'application Patient (itération 11), page Keycloak pour le TOTP, recette sur téléphone réel en USB, lot placé au point d'arrêt 4 avec repli consigné (agenda reporté) s'il ne tient pas |
| Coexistence avec l'ancien agrégat `Appointment` | Faible | Tables et routes distinctes, liste figée inchangée, refonte à l'itération 16 |

## Décision de sortie

L'itération est close quand les critères 1 à 8 sont remplis, la recette jouée (cluster k3s et téléphone en USB) et la PR fusionnée avec la CI verte. L'itération 16 (réservation et notifications) part des créneaux calculés, de la contrainte d'exclusion et de l'agenda, et y ajoute les rendez-vous.

## Exécution proposée

| Point d'arrêt | Tâches | Contenu |
| --- | --- | --- |
| 1 | 1 à 3 | Trace, recette, **contrat** (OpenAPI, catalogue, sécurité, DAT, clients régénérés) : validation de l'utilisateur avant tout code de service |
| 2 | 4 et 5 | Projections, `directory.site-changed`, plages, blocages, créneaux publics |
| 3 | 6 | Agenda, prochaine disponibilité, Gateway, E2E anonyme |
| 4 | 7 à 10 | Portail pro, créneaux des fiches (web, mobile), Seneya Pro (connexion, agenda), jeu de recette et E2E |
| 5 | 11 | Documentation, campagne, revue de fin, PR |

Chaque point d'arrêt : implémenteur neuf (Sonnet), avec un point d'avancement par `SendMessage` environ toutes les 5 minutes, délégation parallèle permise ; validations unitaires des solutions touchées, intégration et pile complète sous WSL en une passe ; relecteur en contexte vierge (Opus) **une seule fois en fin d'itération** ; message de commit proposé à chaque point d'arrêt (Conventional Commits en anglais, corps `Iteration 15 (tasks x to y)`) avec la commande `git add` exacte, commit par l'utilisateur après relecture.

## Points ouverts (tranchés par l'utilisateur le 21/12/2026)

| N° | Question | Recommandation | Alternative | Décision |
| --- | --- | --- | --- | --- |
| 1 | Modèle des créneaux (D3) | Créneaux libres calculés à la demande ; seules les périodes occupées (réservées, retenues, bloquées) sont stockées, sous contrainte d'exclusion ; identifiant déterministe | Créneaux libres matérialisés sur 60 jours (tâche de régénération à chaque modification ; actes de durées différentes : un jeu de créneaux par acte, contrainte d'exclusion limitée aux créneaux occupés) | Recommandation retenue |
| 2 | Agenda dans l'application Pro mobile (D12) | Reporté : agenda dans le portail pro, adapté à la tablette | Connexion professionnelle et agenda en lecture dans Seneya Pro (≈ + 2,5 j/h) | **Inclus** (D12 : connexion, établissement actif, agenda jour et semaine en lecture ; Task 9 ; CT-15-021, 022 ; ≈ 12,5 j/h) |
| 3 | Créneaux côté patient (D10) | Affichés sur la fiche dès cette itération, sans réservation | Attendre l'itération 16 (critères US-030 et US-023 c1 vérifiés par l'API seulement) | Recommandation retenue |
| 4 | Rôle `replacement` (D7) | Son propre agenda seulement (pas de période de remplacement au MVP) | Accès à l'agenda de tous les praticiens de l'établissement, comme le secrétariat | Recommandation retenue |

## Historique du plan

| Date | Modification |
| --- | --- |
| 21/12/2026 | Plan rédigé (D1 à D17, ≈ 10 j/h) ; points ouverts 1 à 4 soumis à l'utilisateur |
| 21/12/2026 | Points ouverts tranchés par l'utilisateur : (1) créneaux calculés (D3) ; (2) **Seneya Pro incluse** (D12 : connexion professionnelle, établissement actif, agenda en lecture ; Task 9 ajoutée, tâches suivantes renumérotées ; CT-15-021, 022) ; (3) créneaux sur les fiches dès cette itération (D10) ; (4) `replacement` limité à son agenda (D7) ; charge ≈ 12,5 j/h |
| 21/12/2026 | Contrat validé au point d'arrêt 1 ; getAgenda borné à 42 jours (appointment.invalid_agenda_query) ; D17 reporté |
| 22/12/2026 | Point d'arrêt 4 : contrat complété par `getAgendaResources` (`GET /api/v1/agenda/resources`, POL-153, Appointment, route de Gateway `agenda-resources-v1`) sur décision de l'utilisateur : les écrans « Disponibilités » et « Agenda » ont besoin des sites, praticiens et actes que `practitioner`, `secretary` et `reception` ne peuvent pas lire par `listSites`, `listMembers` et `listActs` (POL-111, POL-141) ; clients régénérés |
| 22/12/2026 | Point d'arrêt 4, décisions de l'utilisateur : `PublicAct.onlineBooking` au contrat (lot A, sans nouvelle migration : la colonne existait) ; authentification mobile mutualisée dans `Healthy.Mobile.UI` (lot B) ; noms d'établissement de Seneya Pro par la fiche publique et blocages du portail pro par `getAgenda` acceptés |
