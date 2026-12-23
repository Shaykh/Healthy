# Cahier de recette - Iteration 15 : Agenda et disponibilités

Périmètre : plages de disponibilité récurrentes par jour, site et actes (refus de chevauchement entre établissements), blocages, créneaux libres calculés à la demande et visibles sur les fiches (web patient, application Patient, **sans réservation**), agenda du jour, de la semaine et du mois dans le portail pro, application **Seneya Pro** (connexion, établissement actif, agenda en lecture), publication de la prochaine disponibilité vers l'annuaire (tri par disponibilité, filtre « disponible avant »). Plan : [planning/iteration-15-agenda-et-disponibilites.md](../../../planning/iteration-15-agenda-et-disponibilites.md) ; note : [implementation-notes/iteration-15.md](../implementation-notes/iteration-15.md) ; matrice : [matrice-tracabilite.md](matrice-tracabilite.md).

Statut de la campagne : **environnement de recette prêt le 23/12/2026** (cluster k3s reconstruit, migration `AddAgenda` appliquée, jeu D11 chargé et contrôlé : `Seed` 4 sur 4, smoke test vert). Cahier **revu le 23/12/2026** : libellés, menus, comptes et parcours vérifiés dans le code livré (portail pro, web patient, applications mobiles) et dans les données réelles du cluster. Statut « OK (CI) » : test automatisé existant et vert à la dernière exécution locale ; **le constat de la CI de la PR fait foi**. Les cas manuels restent « À jouer ».

## Principe

- Les cas **manuels** (portail pro, web patient) sont joués **sur le cluster k3s de recette** ; les volets mobiles (application Patient, Seneya Pro) sur un **téléphone réel en USB** contre la pile Compose locale (section « Campagne mobile ») ; les autres cas sont **automatisés** : résultat constaté par la CI de la PR (jobs `backend`, `integration`, `web`, `mobile`, `keycloak`, `k8s`, `e2e`).
- Chaque cas cite l'exigence (US, règle de gestion, décision `D<n>`) et la tâche qui le livre.
- Statuts : **Auto**, **À jouer**, puis OK, KO, Non joué (avec justification). « OK (CI) ; volet manuel À jouer » : volet automatisé prouvé, volet manuel à jouer.
- Les libellés entre guillemets ou en gras sont ceux **affichés par l'application en français** (vérifiés dans les fichiers de traduction) ; un libellé différent à l'écran est une anomalie.
- **Données fictives** seulement. **Aucune donnée de santé** : le motif d'un blocage n'est jamais montré à la patiente.

## Points d'attention (à lire avant de commencer)

1. **Heure d'Abidjan et heure du poste.** Toutes les heures affichées (plages, créneaux, agenda) sont à l'**heure d'Abidjan (UTC+0)**, quelle que soit l'heure du poste. Le poste est à l'heure de Paris (UTC+1 en hiver) : **10:00 à Abidjan = 11:00 à Paris**. Pour les cas qui dépendent de « maintenant » (délai minimal, CT-15-006), calculer en heure d'Abidjan : heure de Paris moins 1 heure.
2. **Double authentification (TOTP).** Les comptes qui ont le rôle `establishment_admin` dans au moins un établissement doivent saisir un **code TOTP** après le mot de passe ; à la **première connexion**, Keycloak affiche un **QR code** à scanner avec une application d'authentification (FreeOTP, Google Authenticator ou Microsoft Authenticator) installée sur un téléphone, puis demande le code à 6 chiffres. Comptes concernés dans ce cahier : `seed.pro01` à `seed.pro06` (chacun administre son établissement), `seed.estadmin`. **Sans TOTP** : `seed.pro07` à `seed.pro11`, `seed.secretary`, `seed.reception`, `seed.replacement`. Les pas-à-pas privilégient les comptes sans TOTP ; un TOTP perdu se réinitialise par le [RUNBOOKS](../../RUNBOOKS.md), « Code à usage unique (TOTP) ».
3. **Une seule session par navigateur.** Keycloak garde la session : pour **changer de compte**, ouvrir le menu du compte en haut à droite (bouton portant l'adresse du compte connecté, libellé d'accessibilité « Menu du compte »), puis **Se déconnecter** ; la page de connexion revient. Pour comparer deux comptes **en même temps** (CT-15-009), utiliser **deux profils de navigateur** distincts (une fenêtre InPrivate partage la session des autres fenêtres InPrivate).
4. **Établissement actif.** Les données affichées (agenda, plages, praticiens, sites) sont celles de l'**établissement actif**, choisi dans l'en-tête : liste déroulante **Établissement** quand le compte appartient à plusieurs établissements, simple texte « Établissement : _nom_ » quand il n'en a qu'un. Changer d'établissement recharge l'écran.
5. **Rôles et menus.** L'entrée **Agenda** de la barre de navigation n'apparaît que pour les rôles qui lisent l'agenda (`practitioner`, `replacement`, `secretary`, `reception`, `establishment_admin`) ; le bouton **Gérer les disponibilités** (en haut de l'agenda) seulement pour ceux qui gèrent (`practitioner`, `secretary`, `establishment_admin`). Un praticien (ou remplaçant) **sans autre rôle** dans l'établissement actif ne voit **que son agenda** : aucun filtre **Praticien** ne lui est proposé.
6. **Propagation asynchrone.** Une plage ou un blocage modifie les créneaux **immédiatement** (calcul à la demande), mais la **prochaine disponibilité** de l'annuaire (tri de la recherche) n'est mise à jour qu'**après quelques secondes** (événement `appointment.slots-changed`) : recharger la recherche après 10 à 30 secondes.
7. **Fonctions sans écran.** Le filtre « disponible avant » (`availableBefore`) et l'horizon de réservation (60 jours) **n'ont pas d'écran** : le web patient montre 7 jours de créneaux sans navigation au-delà. Ces vérifications se font par l'**adresse de l'API** ouverte dans le navigateur (routes anonymes) : voir les pas-à-pas.
8. **Pas de rendez-vous avant l'itération 16.** L'agenda ne montre aucun rendez-vous ; le choix d'un créneau affiche « Réservation disponible prochainement. » (D10) ; le refus d'un blocage qui recoupe des rendez-vous (RG-045) est prouvé par les tests seulement.
9. **Limite de débit des routes publiques.** Au-delà de **100 requêtes par minute** depuis le poste (recherche, fiches, créneaux), la Gateway répond `429` et l'écran affiche « Trop de requêtes : réessayez dans un instant. » : attendre une minute.
10. **Données modifiées par les cas.** Les pas-à-pas ajoutent des plages et des blocages, et modifient un paramètre d'établissement ; chaque pas-à-pas se termine par une étape **« Remise en état »** qui supprime ce qu'il a créé. Ne **jamais supprimer** les plages du jeu D11 (tableau « Jeu de données ») : d'autres cas en dépendent.
11. **Après un redémarrage de WSL**, l'adresse de l'Ingress change : mettre à jour le fichier `hosts` (prérequis 1).

## Prérequis de l'environnement de recette

1. **Accès depuis Windows** (fait le 23/12/2026 ; à refaire après chaque redémarrage de WSL) :
   - Adresse de l'Ingress, dans un terminal WSL : `kubectl -n kube-system get svc traefik -o jsonpath='{.status.loadBalancer.ingress[0].ip}'` (le 23/12/2026 : `172.17.243.7`). `127.0.0.1` ne fonctionne pas depuis Windows.
   - Bloc-notes **en administrateur**, fichier `C:\Windows\System32\drivers\etc\hosts`, une ligne : `172.17.243.7 api.recette.seneya.local auth.recette.seneya.local backoffice.recette.seneya.local patient.recette.seneya.local pro.recette.seneya.local mail.recette.seneya.local s3.recette.seneya.local` ; enregistrer, puis `ipconfig /flushdns`.
   - Autorité de recette `C:\Cheick\healthy\deploy\tls\ca.crt` dans les **racines de confiance** (PowerShell sans droits d'administrateur) : `Import-Certificate -FilePath C:\Cheick\healthy\deploy\tls\ca.crt -CertStoreLocation Cert:\CurrentUser\Root`, répondre **Oui**, puis fermer et rouvrir le navigateur.
   - **Vérification** : `https://api.recette.seneya.local/health` s'ouvre **sans alerte de certificat** et affiche `Healthy`.

   | Application | Adresse |
   | --- | --- |
   | Portail pro | `https://pro.recette.seneya.local` |
   | Web patient | `https://patient.recette.seneya.local` (recherche : `/search`) |
   | API (routes anonymes ouvrables dans le navigateur) | `https://api.recette.seneya.local` |
   | Keycloak (page de connexion, simulateur d'OTP SMS) | `https://auth.recette.seneya.local` |
   | Mailpit (e-mails et SMS simulés) | `https://mail.recette.seneya.local` |

2. **Version testée** : commit `5c5b81e` de la branche `iteration/15_agenda` (`6b86dad` plus les correctifs de recette `eab1f4a`, ANO-15-001, et `5c5b81e`, ANO-15-002), images construites et chargées dans k3s le 23/12/2026 depuis ce contenu. Reporter cette version dans le tableau « Campagne ». **Vérification**, dans WSL : `kubectl -n healthy get pods` (tous `1/1 Running`), `kubectl -n healthy get jobs` (`migrations` à `Complete`).
3. **Rôle PostgreSQL `healthy_appointment_system`** (fait le 23/12/2026) : créé avant la migration `AddAgenda`, clé `HEALTHY_DB_APPOINTMENT_SYSTEM_PASSWORD` ajoutée à `deploy/secrets.recette.env` et au Secret `healthy-secrets` ([RUNBOOKS](../../RUNBOOKS.md), « Rôle système `healthy_appointment_system` sur un volume ou un cluster déjà initialisé »). À refaire seulement sur un cluster recréé avant l'itération 15.
4. **Jeu de données D11** (fait le 23/12/2026, `Seed` 4 sur 4) : créé **par l'API** de la Gateway, idempotent ; procédure et contenu : [RUNBOOKS](../../RUNBOOKS.md), « Jeu de données de recette » et « Volet agenda du jeu de recette ». Sur le cluster, le jeu exige le client temporaire `healthy-e2e` (procédure de la note de l'itération 14, « Jeu de recette par un client temporaire »). Contenu : tableau « Jeu de données » ci-dessous.
5. **Mot de passe des comptes du jeu** : `seed-pro-password-1` pour tous les comptes `seed.*@recette.seneya.local`. Les comptes `recette-admin`, `recette-verifier` et `recette-support` (mot de passe `HEALTHY_RECETTE_PASSWORD` de `deploy/secrets.recette.env`) **ne servent pas** dans ce cahier ; le TOTP de `recette-admin` a été retiré le 23/12/2026 pour le jeu D11 (il sera redemandé à sa prochaine connexion s'il est reconfiguré).
6. **Poste** : Edge ou Chrome, **deux profils de navigateur** (point d'attention 3) ; outils de développement (F12) ouverts sur l'onglet **Réseau** pour les cas qui lisent une requête ; mode appareil (Ctrl+Maj+M) pour les largeurs **1024** et **768 px** (CT-15-018) ; une application d'authentification sur un téléphone pour les comptes à TOTP.
7. **Paramètres d'établissement** : valeurs par défaut (horizon de réservation 60 jours, délai minimal 2 heures) dans tous les établissements du jeu ; CT-15-006 modifie le délai du Cabinet de pédiatrie Niangon puis le rétablit.

## Jeu de données (cluster de recette, 23/12/2026)

**Établissements** (identifiants utiles aux appels d'API des pas-à-pas) :

| N° | Établissement | Identifiant |
| --- | --- | --- |
| 1 | Cabinet de pédiatrie Niangon | `ca858837-292d-4e79-9b3b-4f31ba919e9e` |
| 2 | Clinique Les Palmiers | `972e70df-ff13-4986-b2e0-143c3f3f9fca` |
| 3 | Cabinet de cardiologie Riviera | `a47f41d6-20a9-493c-97ba-19a9abd39c52` |
| 4 | Centre médical Deux Plateaux | `4a702547-ef42-4d45-91a8-2d021db15798` |
| 5 | Polyclinique de Marcory | `8ea40f1a-0e83-46e8-8a4b-fc0984b41fae` |
| 6 | Cabinet du Plateau | `122986c5-e2fa-480b-b80b-27b89ccc5057` |

**Comptes utilisés** (realm `professionals`, connexion par adresse e-mail et mot de passe `seed-pro-password-1`) :

| Compte | Nom | Établissement(s) et rôle(s) | TOTP | Identifiant de praticien |
| --- | --- | --- | --- | --- |
| `seed.pro01@recette.seneya.local` | Aya Konaté | Niangon : `establishment_admin`, `practitioner` | oui | `5c9a31c1-35be-4e85-aa7e-4559c3d6ca34` |
| `seed.pro02@recette.seneya.local` | Yao Kouadio | Les Palmiers : `establishment_admin`, `practitioner` | oui | `ff1b49b8-a590-46ff-9091-5ae0c37faad6` |
| `seed.pro03@recette.seneya.local` | Fatou Traoré | Riviera : `establishment_admin`, `practitioner` ; Niangon : `practitioner` | oui | `3ada037b-dffb-453b-8bfa-b39a54629a4f` |
| `seed.pro06@recette.seneya.local` | Serge Kacou | Cabinet du Plateau : `establishment_admin`, `practitioner` | oui | `e5a7d549-4b7d-4188-95a7-e8335cbc8241` |
| `seed.pro07@recette.seneya.local` | Awa Coulibaly | Les Palmiers : `practitioner` | non | `a5dc95a8-28d6-4770-9a6d-00ccd1fa0f95` |
| `seed.pro10@recette.seneya.local` | Jean-Marc Yapi | Cabinet du Plateau : `practitioner` | non | `eeb244e2-2358-4750-84a2-33658f46d0b0` |
| `seed.secretary@recette.seneya.local` | Mariame Sidibé | Niangon : `secretary` | non | aucun |
| `seed.reception@recette.seneya.local` | Rosine Gnahoré | Niangon : `reception` | non | aucun |
| `seed.estadmin@recette.seneya.local` | Lucien Brou | Niangon : `establishment_admin` | oui | aucun |
| `seed.replacement@recette.seneya.local` | Paul Zadi | Niangon : `replacement` | non | aucun (pas de profil de praticien) |

Le praticien 12 (Estelle Boni, Niangon) est **suspendu** par conception du jeu : absent de l'annuaire et des listes de praticiens. Le praticien 2 (Yao Kouadio), suspendu pendant la campagne de l'itération 14 (CT-14-012), a été **réactivé** le 23/12/2026.

**Plages et blocage du jeu D11** (heures d'Abidjan, sans date de validité ; **à ne pas supprimer**) :

| Praticien | Établissement | Plage | Actes | Réservable en ligne |
| --- | --- | --- | --- | --- |
| Fatou Traoré (3) | Cabinet de cardiologie Riviera | lundi 08:00-12:00 | Consultation de cardiologie (30 min) | oui |
| Fatou Traoré (3) | Cabinet de pédiatrie Niangon | lundi 12:00-17:00 (adjacente à la précédente) | Consultation de cardiologie (30 min) | oui |
| Aya Konaté (1) | Cabinet de pédiatrie Niangon | mercredi 08:00-12:00 | Consultation de pédiatrie (30 min) ; Consultation de pédiatrie longue (45 min) | oui |
| Awa Coulibaly (7) | Clinique Les Palmiers | jeudi 09:00-13:00 | Consultation de pédiatrie (30 min) | oui |
| Yao Kouadio (2) | Clinique Les Palmiers | mardi 08:00-12:00 | Consultation de médecine générale (30 min) | **non** |

- **Blocage du jeu** : Aya Konaté, mercredi **6 janvier 2027, 10:00-11:00**, motif « Jeu de recette : blocage (fictif) » (hors de la fenêtre de 7 jours du web patient avant le 30/12).
- **Praticiens sans plage** : Serge Kacou (6), Jean-Marc Yapi (10) et les praticiens 4, 5, 8, 9, 11.
- **Prochaines disponibilités constatées le 23/12/2026** : Awa Coulibaly jeudi 24/12 09:00, Fatou Traoré lundi 28/12 12:00 (Niangon), Aya Konaté mercredi 30/12 08:00 ; Yao Kouadio et Serge Kacou : aucune.

## Ordre de jeu

| Étape | Cas | Compte(s) |
| --- | --- | --- |
| 0 | Préparation : prérequis 1 à 7 ; enrôler le TOTP de `seed.estadmin` (première connexion) | tous |
| 1 | CT-15-020 (constat des clôtures 13 et 14 : indépendant du code, à faire en premier) | utilisateur |
| 2 | CT-15-001, 003, 004 (plages) | `seed.secretary`, `seed.pro07` |
| 3 | CT-15-005, 006, 007, 013 web (créneaux sur la fiche) | anonyme, `seed.secretary`, `seed.estadmin` |
| 4 | CT-15-008 (blocages) | `seed.secretary`, anonyme |
| 5 | CT-15-009, 010 (agenda et droits) | `seed.pro03` ou `seed.pro07`, `seed.secretary`, `seed.reception`, `seed.replacement` |
| 6 | CT-15-012 (prochaine disponibilité, recherche) | `seed.pro10`, anonyme |
| 7 | CT-15-018 (écrans, largeur tablette, `fr` et `en`) | `seed.secretary`, anonyme |
| 8 | Volets mobiles (« Campagne mobile ») : CT-15-013 mobile, 021, 022 | P1, praticiens, `seed.secretary` |

## Cas de test

| CT | Cas | Couvre | Tâche | Type | Profil | Test automatisé ou procédure | Statut |
| --- | --- | --- | --- | --- | --- | --- | --- |
| CT-15-001 | Plage qui recoupe une plage du même praticien dans un autre établissement : refusée avec la liste des plages en conflit ; plages adjacentes acceptées ; validités disjointes acceptées | US-039 c1, RG-033, D5 | 5 | Auto (Domain, intégration) + Manuel | `seed.secretary` | `AgendaDomainTests`, `AgendaApiTests` (`…409WithConflictsButAdjacentAndDisjointAreAccepted`, `…DisjointValidityPeriods…`), `AgendaRlsAndConstraintTests` ; pas-à-pas « Plages » | OK (CI) ; volet manuel À jouer |
| CT-15-002 | Deux créations concurrentes de plages qui se recoupent dans deux établissements : une seule réussit | RG-033, D5 | 5 | Auto (intégration, concurrence) | Tests | `AgendaApiTests.Given_TwoConcurrentOverlappingRulesInTwoEstablishments_When_Creating_Then_OnlyOneSucceeds` (verrou consultatif par praticien) ; `AgendaRlsAndConstraintTests` (contrainte d'exclusion) | OK (CI) |
| CT-15-003 | Plage non réservable en ligne : aucun créneau public ; plage visible dans l'agenda | US-039 c2 (volet patient ; volet secrétariat à l'itération 16), D3 | 5, 6 | Auto (intégration) + Manuel | `seed.pro07`, anonyme | `AgendaApiTests.Given_ARuleWithTwoActs_…NonOnlineRulesGiveNothing`, `GetAgendaQueryHandlerTests`, `AgendaSeedTests` ; pas-à-pas « Plages » | OK (CI) ; volet manuel À jouer |
| CT-15-004 | Plage invalide refusée : à l'écran, heures inversées, site ou acte manquant (contrôle du formulaire) ; par l'API, acte d'un autre praticien, site d'un autre établissement, praticien inactif (`appointment.invalid_availability_rule`) ; modification et suppression d'une plage | US-039, D2 | 5 | Auto (API) + Manuel | `seed.secretary` | `AgendaApiTests` (`…InvalidRules…400InvalidAvailabilityRule`, `…UpdatingAndDeleting…`, matrice des rôles), `AvailabilityRuleHandlersTests`, `AgendaControllersTests` ; pas-à-pas « Plages » | OK (CI) ; volet manuel À jouer |
| CT-15-005 | Acte de 30 minutes : créneaux de 30 minutes ; acte de 45 minutes sur la même plage : créneaux de 45 minutes (pas égal à la durée, depuis le début de la plage) | US-030 c1, RG-030 | 5, 8 | Auto (Domain, intégration) + Manuel | Anonyme | `SlotCalculatorTests`, `ListAvailableSlotsQueryHandlerTests`, `AgendaApiTests` (durées par acte), `AgendaSeedTests` ; pas-à-pas « Créneaux » | OK (CI et manuel, 23/12/2026) |
| CT-15-006 | Créneau dans moins de 2 heures absent (délai minimal) ; délai porté à 0 : présent ; au-delà de l'horizon (60 jours) : absent (API) | US-030 c2, RG-031, RG-030 | 5 | Auto (Domain, intégration) + Manuel | Anonyme, `seed.secretary`, `seed.estadmin` | `SlotCalculatorTests`, `AgendaApiTests.Given_NoticeAndHorizon_When_ListingSlots_Then_TheNoticeAndTheHorizonCutTheSlots` ; pas-à-pas « Créneaux » | OK (CI et manuel, 23/12/2026) |
| CT-15-007 | Heures affichées à l'heure d'Abidjan (web patient, application, portail pro) | RG-048 | 7, 8, 9 | Auto (Domain, Vitest, Core) + Manuel | Tous | `SlotCalculatorTests`, `AgendaOccurrenceTests`, `agenda-window.spec.ts`, `slot-picker.component.spec.ts`, `AgendaViewModelTests`, `SlotPickerViewModelTests` ; constat dans les pas-à-pas | OK (CI ; manuel web, 23/12/2026) ; volet mobile À jouer |
| CT-15-008 | Blocage libre accepté, créneaux retirés, levée qui les rétablit ; blocage qui recoupe un blocage refusé ; blocage d'une période contenant des rendez-vous refusé avec la liste (tests seulement) | US-040, RG-045, D6 | 5, 7 | Auto (intégration, Vitest, E2E) + Manuel (sans rendez-vous avant l'itération 16) | `seed.secretary`, anonyme | `AgendaApiTests` (`…BlockingAndUnblocking…`, `…TwoBookedPeriods_When_Blocking…`), `BlockHandlersTests`, `blocks.component.spec.ts`, `AgendaJourneyE2ETests` ; pas-à-pas « Blocages » | OK (CI et manuel, 23/12/2026) |
| CT-15-009 | Un praticien qui demande l'agenda d'un confrère : `403` ; la secrétaire voit tous les praticiens de l'établissement ; un praticien d'un autre établissement : `404` ; l'accueil lit sans gérer ; `replacement` : son agenda seulement | US-041 c1, RG-047, POL-153, D7 | 6 | Auto (API, matrice des politiques) + Manuel | `seed.pro03`, `seed.secretary`, `seed.reception`, `seed.replacement` | `AgendaReadAndAvailabilityTests` (matrice des droits, établissement croisé), `GetAgendaQueryHandlerTests`, `GetAgendaResourcesQueryHandlerTests`, `AgendaControllerTests`, `AgendaSeedTests` (comptes D11) ; pas-à-pas « Agenda et droits » | OK (CI et manuel, 23/12/2026) |
| CT-15-010 | Agenda jour, semaine, mois : plages (réservables ou non), blocages en pointillés, compteurs du mois ; statut des rendez-vous en couleur, icône et mot (rendez-vous posés par le test avant l'itération 16) | US-041 c2, D9 | 7 | Auto (Vitest) + Manuel (volet rendez-vous à l'itération 16) | `seed.secretary`, `seed.pro07` | `agenda-day.component.spec.ts` (composant `AgendaDay`), `agenda.component.spec.ts`, `agenda-scope.spec.ts` ; pas-à-pas « Agenda et droits » | OK (CI ; manuel : vues jour, semaine, mois, plages et blocages, 23/12/2026) ; volet rendez-vous à l'itération 16 |
| CT-15-011 | Isolation : plages, blocages et agenda d'un établissement invisibles depuis un autre (RLS, test croisé par table) ; la vue système n'expose que les colonnes prévues | P4, D1, D5 | 4, 5 | Auto (intégration, architecture) | Tests | `AgendaRlsAndConstraintTests` (RLS croisée par table, vues à sept et trois colonnes, rôle système sans autre droit), `AgendaModelAndMigrationTests`, `AgendaArchitectureTests` | OK (CI) |
| CT-15-012 | Prochaine disponibilité : création d'une plage, blocage, suppression, passage du temps (tâche horaire) : `appointment.slots-changed` publié seulement au changement ; la recherche trie par disponibilité ; `availableBefore` retient ou exclut le praticien (API) | US-020 c2, US-022 c2, D8 | 6, 10 | Auto (intégration RabbitMQ, E2E) + Manuel | `seed.pro10`, anonyme | `NextAvailabilityRecalculatorTests`, `NextAvailabilityCalculatorTests`, `NextAvailabilityHostedServiceTests`, `AgendaReadAndAvailabilityTests` (outbox au changement, tâche horaire `SKIP LOCKED`), `AgendaBrokerRoundTripTests`, **`AgendaJourneyE2ETests`** (tri, filtre, de bout en bout), `AgendaSeedTests` ; pas-à-pas « Prochaine disponibilité » | OK (CI, bout en bout, et manuel, 23/12/2026) |
| CT-15-013 | Fiche praticien (web patient, application) : choix de l'acte, jours, créneaux ; « Réservation disponible prochainement » ; données réduites : 3 jours ; hors connexion : aucun créneau | US-030, US-023 c1, D10 | 8 | Auto (Vitest, Core, E2E) + Manuel (web, mobile) | Anonyme, P1 | `slot-picker.component.spec.ts`, `professional-profile.component.spec.ts` (patient-web), `SlotPickerViewModelTests`, `AvailabilityApiTests`, `AgendaJourneyE2ETests` ; pas-à-pas « Créneaux » et « Campagne mobile » | OK (CI ; manuel web, 23/12/2026) ; volet mobile À jouer |
| CT-15-014 | Projections : acte supprimé ou passé hors ligne, praticien suspendu, appartenance révoquée, site désactivé, paramètres modifiés : créneaux recalculés ; rejeu des événements sans effet de bord ; republication des appartenances (ANO-15-001) | D4 | 4 | Auto (unitaire, intégration) | Tests | `ProjectionConsumersTests` (rejeu, événement ancien ; révocation : plages et blocages supprimés, suspension : rien), `AgendaApiTests` (appartenance révoquée puis mêmes heures dans un autre établissement), `RecalculationTriggersTests`, `AgendaBrokerRoundTripTests`, `ActRepublicationNoSideEffectTests`, `RepublishDirectoryTests` | OK (CI et manuel, 23/12/2026) |
| CT-15-015 | Matrice des politiques des routes nouvelles (anonyme, patient, praticien, confrère, secrétaire, accueil, administrateur d'établissement, autre établissement) ; égalité `x-policy` ; `listAvailableSlots` anonyme et limité en débit ; `Idempotency-Key` des créations | POL-100, POL-153, POL-154 | 5, 6 | Auto (API, `ContractCoverageTests`, Gateway) | Tests | `ContractCoverageTests` (Appointment, Gateway), `AgendaApiTests` (matrice des rôles ; `Given_NoIdempotencyKey_When_CreatingARuleOrABlock_Then_400`), `AgendaControllersTests.Given_CreationActions_When_Reflected_Then_TheyCarryIdempotent`, `PlatformRoutingTests`, `AnonymousRoutesContractTests`, `AnonymousRateLimitingTests`, `GatewayE2ETests` | OK (CI) |
| CT-15-016 | Contrats d'événements : `appointment.slots-changed` et `directory.site-changed` conformes à leur fiche (aucune donnée personnelle) | Catalogue § 6 | 4, 6 | Auto (tests de contrat) | Tests | `PlatformEventContractTests`, `EventClassificationRulesTests`, `SiteSettingsAndReferentialCommandTests` | OK (CI) |
| CT-15-017 | Parcours de bout en bout : le praticien crée une plage, la patiente anonyme la voit trier la recherche et ses créneaux sur la fiche ; le praticien bloque, les créneaux disparaissent | US-030, US-039 à US-041 | 10 | Auto (E2E) | Tests | `AgendaJourneyE2ETests.Given_APublishedPractitioner_When_CreatingARuleAndABlock_Then_TheSearchSortsByAvailabilityAndTheSlotsAppearAndDisappear` ; jeu `Seed` : `AgendaSeedTests` | OK (CI) ; `Seed` 4 sur 4 sur le cluster (23/12/2026) |
| CT-15-018 | Écrans « Agenda » et « Disponibilités » du portail pro (dont largeur tablette), menu du compte, créneaux des fiches patients : lisibles, états vides et erreurs traduits, `fr` et `en` | Spécifications § 5, D9, D10 | 7, 8 | Manuel | `seed.secretary`, anonyme | Pas-à-pas « Écrans » | À jouer |
| CT-15-019 | Performance du calcul des créneaux et de l'agenda (D14) : temps relevés et consignés | D14 | 5, 6 | Auto (mesure) | Tests | `AgendaApiTests.Given_APractitionerWithRulesOnTwoSites_…MedianTimeIsMeasured`, `AgendaReadAndAvailabilityTests.Given_TenPractitioners_…` ; mesures dans la note (créneaux : médiane 13 à 30 ms ; agenda : 11 à 20 ms) | OK (mesuré) |
| CT-15-020 | Clôture des itérations 13 et 14 : CT-14-023 et CT-14-024 constatés | D17 | 1 | Manuel (constat) | Utilisateur | CT-14-023 : run `images` vert sur `develop` après `a6472bb` ; CT-14-024 et CT-13-026 partie 1 : Flux ([RUNBOOKS](../../RUNBOOKS.md), « Cluster de recette k3s et Flux ») | À constater par l'utilisateur |
| CT-15-021 | Seneya Pro : connexion au realm `professionals` (TOTP si `mfa_required`), déverrouillage biométrique, choix de l'établissement actif ; un patient ne peut pas s'y connecter | D12 | 9 | Auto (Core, architecture) + Manuel (téléphone en USB) | `seed.pro03`, `seed.pro07`, P1 | `ActiveEstablishmentTests`, `EstablishmentChoiceViewModelTests`, `SessionPolicyTests`, `SessionMaxAgeTests`, règles de `Healthy.Mobile.ArchitectureTests` (client `healthy-pro-mobile`, authentification seulement dans UI, clé `healthy.session` figée) ; pas-à-pas « Seneya Pro » | OK (CI) ; volet manuel À jouer |
| CT-15-022 | Seneya Pro : agenda jour et semaine du praticien (le sien seulement) et de la secrétaire (praticien choisi), plages, blocages ; hors connexion : agenda en cache daté ; aucun trafic en clair dans l'APK Release | US-041, RG-047, D12 | 9 | Auto (Core, job `mobile`) + Manuel (téléphone en USB) | `seed.pro07`, `seed.secretary` | `AgendaViewModelTests`, `AgendaApiAndCacheTests`, `AgendaItemStylesTests`, job `mobile` (APK Release Patient et Pro sans trafic en clair) ; pas-à-pas « Seneya Pro » | OK (CI) ; volet manuel À jouer |
| CT-15-023 | Menu du compte du portail pro (ANO-15-002) : identité, langue et déconnexion regroupées dans un menu déroulant ; Échap et clic extérieur le referment | Retour de recette du 23/12/2026 | Recette | Auto (Vitest) + Manuel | `seed.secretary` | `user-menu.component.spec.ts` (11 cas), `shell.component.spec.ts` ; pas-à-pas « Connexion au portail pro et menu du compte » | OK (CI et manuel, 23/12/2026) |

## Pas-à-pas des cas manuels

Libellés en français ; la bascule en anglais se fait par le menu du compte, liste **Langue**. Règles des itérations 12 à 14 à constater partout : formulaires affichés à la demande, messages visibles sans défilement, champs obligatoires signalés, libellés et erreurs traduits, couleurs de la charte uniquement. Un écart se note dans « Campagne » (`ANO-15-xxx`) et se décrit dans « Anomalies ».

### Constat des clôtures (CT-15-020 ; étape 1, utilisateur)

| # | Action | Résultat attendu |
| --- | --- | --- |
| 1 | GitHub, onglet **Actions** : dernier run du workflow `images` sur `develop` (après `a6472bb`) | **CT-14-023** : vert, images publiées, scan Trivy à 0 |
| 2 | Procédure « Cluster de recette k3s et Flux » ([RUNBOOKS](../../RUNBOOKS.md)) : amorcer Flux | **CT-14-024 et CT-13-026 partie 1** : digests mis à jour sur `deploy/recette` (jamais `develop`), application par Flux, Job `migrations` à `Complete`, `SMOKE_RESOLVE_IP=127.0.0.1 SMOKE_CACERT=deploy/tls/ca.crt bash deploy/scripts/smoke-recette.sh recette.seneya.local` vert (`SMOKE: OK`) |
| 3 | Reporter les constats dans les cahiers et notes des itérations 13 et 14 | Les deux itérations sont déclarées closes dans `planning/README.md` (D17) |

### Connexion au portail pro et menu du compte (CT-15-023 ; préalable à tous les pas-à-pas du portail)

| # | Action | Résultat attendu |
| --- | --- | --- |
| 1 | Ouvrir `https://pro.recette.seneya.local` | Redirection immédiate vers la page de connexion Keycloak, à une adresse qui commence par `https://auth.recette.seneya.local/realms/professionals/` |
| 2 | Saisir `seed.secretary@recette.seneya.local` et `seed-pro-password-1`, valider | Retour sur l'accueil du portail, titre « Portail professionnel Seneya » ; en-tête : logo, navigation **Mon profil**, **Agenda**, **Mon établissement**, texte « Établissement : Cabinet de pédiatrie Niangon » (un seul établissement), bouton du compte portant `seed.secretary@recette.seneya.local` suivi d'une flèche ▾ |
| 3 | Cliquer sur le bouton du compte | **CT-15-023** : un panneau s'ouvre sous le bouton, avec « Connecté : `seed.secretary@recette.seneya.local` », la liste **Langue** (Français, English) et le bouton **Se déconnecter** ; aucune liste de langue ni bouton de déconnexion ne reste visible dans la barre elle-même |
| 4 | Appuyer sur **Échap** | Le panneau se ferme ; le focus revient sur le bouton du compte (contour de focus visible) |
| 5 | Rouvrir le panneau, cliquer ailleurs dans la page | Le panneau se ferme |
| 6 | Rouvrir le panneau, **Langue** : English | Textes en anglais : navigation « My profile », « Agenda », « My establishment » ; bouton du compte « Account menu » pour les lecteurs d'écran ; panneau « Signed in as `seed.secretary@recette.seneya.local` », « Language », « Sign out » ; revenir à **Français** |
| 7 | **Se déconnecter** | Retour à la page de connexion Keycloak ; le compte suivant peut se connecter |
| 8 | Se connecter avec `seed.estadmin@recette.seneya.local` (première connexion) | Après le mot de passe, Keycloak affiche un **QR code** : le scanner avec l'application d'authentification, saisir le code à 6 chiffres, nommer l'appareil si demandé ; accès au portail. Connexions suivantes : la page demande le code affiché par l'application |

### Plages (CT-15-001, 003, 004 ; étape 2)

Compte : `seed.secretary` (Cabinet de pédiatrie Niangon). Les plages se gèrent dans l'écran **Disponibilités**, ouvert depuis l'agenda.

| # | Action | Résultat attendu |
| --- | --- | --- |
| 1 | Navigation **Agenda**, puis bouton **Gérer les disponibilités** (en haut à droite de l'agenda) | Écran « Disponibilités » (« Plages récurrentes et blocages d'un praticien. »), lien « Retour à l'agenda », liste **Praticien** sur « Choisissez un praticien » ; aucune section tant qu'aucun praticien n'est choisi |
| 2 | **Praticien** : Fatou Traoré | Section « Plages de disponibilité » : une ligne « Lundi 12:00–17:00 », site du Cabinet de pédiatrie Niangon, « Consultation de cardiologie », badge « Réservable en ligne », boutons **Modifier** et **Supprimer** ; la plage du lundi 08:00–12:00 au Cabinet de cardiologie Riviera n'est **pas** listée (autre établissement) ; section « Blocages » : « Aucun blocage dans les 42 prochains jours. » |
| 3 | **Ajouter une plage** : formulaire « Nouvelle plage » ; **Jour** Lundi, **Début** 09:00, **Fin** 10:00, **Site** le site de Niangon, cocher « Consultation de cardiologie (30 min) », laisser **Réservable en ligne** coché, **Enregistrer** | **CT-15-001** : refus, bandeau rouge « Cette plage chevauche une autre plage du praticien (même dans un autre établissement). Choisissez d'autres horaires ou un autre jour. » suivi de la liste « Lundi 08:00–12:00 (un autre établissement) » ; **aucun nom ni identifiant** de l'autre établissement |
| 4 | Même formulaire, **Début** 13:00, **Fin** 14:00 | Refus, liste « Lundi 12:00–17:00 (cet établissement) » |
| 5 | **Début** 17:00, **Fin** 18:00, **Enregistrer** | Acceptée (adjacente à 12:00–17:00), message « Plage créée. », ligne « Lundi 17:00–18:00 » ajoutée |
| 6 | **Ajouter une plage** : Lundi 18:00–19:00, **Valide jusqu'au** = dans 30 jours ; puis une autre Lundi 18:00–19:00, **Valide à partir du** = le lendemain de cette date | Les deux sont acceptées (validités disjointes) ; chaque ligne affiche « Valide du … au … » (« … » pour une borne absente) |
| 7 | **Ajouter une plage** : **Début** 12:00, **Fin** 08:00, **Enregistrer** | **CT-15-004** (contrôle du formulaire) : « L'heure de fin doit être postérieure à l'heure de début. », aucun envoi |
| 8 | Laisser **Site** sur « Choisir un site » ; puis décocher tous les actes | « Choisissez un site. » ; « Cochez au moins un acte. » |
| 9 | Ligne « Lundi 17:00–18:00 » : **Modifier**, **Fin** 18:30, **Enregistrer** | Formulaire « Modifier la plage » prérempli ; « Plage modifiée. », ligne « Lundi 17:00–18:30 » |
| 10 | **Supprimer** cette ligne | Boîte « Supprimer la plage » : « Les créneaux de cette plage ne seront plus proposés. Confirmer la suppression ? » ; **Oui** : « Plage supprimée. » |
| 11 | Acte d'un autre praticien, site d'un autre établissement, praticien inactif | **Non jouable à l'écran** (le formulaire ne propose que les sites de l'établissement actif et les actes du praticien choisi) : refus `appointment.invalid_availability_rule` prouvé par `AgendaApiTests` |
| 12 | **Remise en état** : supprimer les deux plages Lundi 18:00–19:00 créées au point 6 | Seule la plage du jeu « Lundi 12:00–17:00 » reste |
| 13 | **CT-15-003** : **Se déconnecter**, se connecter avec `seed.pro07@recette.seneya.local` (Awa Coulibaly, Clinique Les Palmiers, sans TOTP) ; **Agenda**, vue **Semaine** sur une semaine qui contient un mardi | La plage du **jeudi 09:00–13:00** (sienne) apparaît ; aucun filtre **Praticien** (praticienne sans autre rôle) ; la plage non réservable du mardi est celle de Yao Kouadio et n'est **pas** visible ici (agenda personnel) |
| 14 | Web patient, fenêtre de navigation privée : `https://patient.recette.seneya.local/directory/professionals/ff1b49b8-a590-46ff-9091-5ae0c37faad6` (Yao Kouadio) | **CT-15-003** : section « Créneaux disponibles », acte unique choisi d'office : jours tous grisés et « Aucun créneau disponible sur cette période. » (sa seule plage, le mardi, n'est pas réservable en ligne) |
| 15 | (Facultatif, compte à TOTP) `seed.pro02` (Yao Kouadio), **Agenda**, semaine contenant un mardi | La plage « Plage de disponibilité » du mardi 08:00–12:00 porte la mention « Non réservable en ligne » |

### Créneaux sur la fiche (CT-15-005, 006, 007, 013 ; étape 3)

| # | Action | Résultat attendu |
| --- | --- | --- |
| 1 | Fenêtre privée, `https://patient.recette.seneya.local/directory/professionals/5c9a31c1-35be-4e85-aa7e-4559c3d6ca34` (Aya Konaté) | Fiche « Fiche du praticien » ; section « Créneaux disponibles » ; liste **Acte** sur « Choisissez un acte pour voir les créneaux. » avec deux choix : « Consultation de pédiatrie » et « Consultation de pédiatrie longue (45 min) » (seuls les actes réservables en ligne) |
| 2 | **Acte** : Consultation de pédiatrie | **7 jours** à partir d'aujourd'hui, chacun avec « N créneau(x) » ; les jours sans créneau sont grisés ; boutons **Jours précédents** (désactivé) et **Jours suivants** (ANO-15-004). Si aucun mercredi de la fenêtre n'a de créneau (un mercredi après 09:30, délai minimal de 2 heures), **Jours suivants** : les 7 jours suivants, **Jours précédents** actif ; le mercredi : **08:00, 08:30, 09:00, 09:30, 10:00, 10:30, 11:00, 11:30** (CT-15-005, 30 minutes) ; **Jours précédents** ramène à aujourd'hui |
| 3 | **Acte** : Consultation de pédiatrie longue (45 min) | La fenêtre revient à aujourd'hui (repasser par **Jours suivants** si besoin) ; le mercredi : **08:00, 08:45, 09:30, 10:15, 11:00** (pas de 45 minutes depuis 08:00 ; 11:45 absent car il finirait après 12:00) |
| 4 | Comparer avec la plage du portail pro (mercredi 08:00–12:00) | **CT-15-007** : mêmes heures (heure d'Abidjan, aucun décalage avec le portail ; une heure de moins que l'heure de Paris) |
| 5 | Cliquer sur **09:30** | Le bouton est marqué choisi ; « Créneau choisi : _jour_ 09:30 _lieu_ (heure d'Abidjan) » puis bandeau « Réservation disponible prochainement. » ; **aucun** bouton de réservation |
| 6 | `https://patient.recette.seneya.local/directory/professionals/e5a7d549-4b7d-4188-95a7-e8335cbc8241` (Serge Kacou, sans plage) | Un seul acte réservable : il est choisi d'office, sans liste **Acte**, et nommé au-dessus des jours : « Acte : Consultation de médecine générale » (ANO-15-007) ; jours tous grisés et « Aucun créneau disponible sur cette période. » |
| 7 | **CT-15-006, délai minimal.** Relever l'heure d'Abidjan (heure de Paris moins 1 h), notée H. Portail pro, `seed.secretary`, **Gérer les disponibilités**, Aya Konaté : **Ajouter une plage** le **jour d'aujourd'hui**, de H arrondie à l'heure suivante jusqu'à H + 4 h (exemple : à 14:20 à Paris, H = 13:20, plage 14:00–17:00), acte « Consultation de pédiatrie », réservable en ligne | « Plage créée. » |
| 8 | Fiche d'Aya Konaté, acte « Consultation de pédiatrie », jour d'aujourd'hui | Les créneaux qui commencent **moins de 2 heures** après H sont **absents** ; les suivants sont présents (exemple : H = 13:20, premier créneau 15:30) |
| 9 | Se connecter avec `seed.estadmin` (TOTP) : **Mon établissement**, lien **Paramètres**, **Modifier les paramètres**, « Délai minimal avant un rendez-vous (heures) » : **0**, **Enregistrer** | « Paramètres enregistrés : une nouvelle version est en vigueur. » ; « Version en vigueur : N+1 » |
| 10 | Recharger la fiche d'Aya Konaté (après 10 secondes) | Le premier créneau de la plage du jour (exemple : 14:00) est maintenant **présent** |
| 11 | **Remise en état** : `seed.estadmin`, délai minimal remis à **2** ; `seed.secretary`, **supprimer** la plage du jour créée au point 7 | Paramètres à 2 heures ; plages d'Aya Konaté : seule « Mercredi 08:00–12:00 » |
| 12 | **Horizon (60 jours), par l'API.** Ouvrir dans le navigateur (anonyme) `https://api.recette.seneya.local/api/v1/slots?professionalId=5c9a31c1-35be-4e85-aa7e-4559c3d6ca34&actId=d04345ee-fc73-4bc7-8270-76ff550360f4&from=2027-02-10T00:00:00Z&to=2027-03-02T00:00:00Z` (Aya Konaté, Consultation de pédiatrie ; fenêtre de 20 jours qui chevauche le 60e jour pour une lecture le 23/12/2026, à décaler d'autant un autre jour) ; puis la même adresse avec `from=2027-02-01T00:00:00Z&to=2027-03-10T00:00:00Z` (37 jours). Si le jeu a été recréé (identifiants différents) : sur la fiche, ouvrir F12, onglet **Réseau**, filtre `slots`, **puis** choisir l'acte (la requête n'est faite qu'au choix de l'acte, et l'onglet n'enregistre que les requêtes postérieures à son ouverture) ; copier l'adresse de la requête et remplacer `from` et `to` | **CT-15-006** : la réponse JSON liste les créneaux des mercredis **10/02 et 17/02** ; **aucun** créneau le **24/02** (au-delà du 60e jour, le 21/02/2027 pour une lecture le 23/12/2026) ; avec une fenêtre de plus de 31 jours : erreur `400`, `code` `appointment.invalid_slot_query` |
| 13 | Page en anglais : web patient, en-tête, liste **Langue** : English | Libellés et noms des jours traduits (« Available slots », jours en anglais) ; revenir en français |

### Blocages (CT-15-008 ; étape 4)

Compte : `seed.secretary`, **Gérer les disponibilités**, **Praticien** : Aya Konaté. Prendre le **prochain mercredi** visible dans la fenêtre de 7 jours du web patient (noté M).

| # | Action | Résultat attendu |
| --- | --- | --- |
| 1 | Section « Blocages » : **Ajouter un blocage** ; **Du (date)** M, **Heure de début** 09:00, **Au (date)** M, **Heure de fin** 10:00, **Motif (facultatif)** « Absence (fictif) », **Enregistrer** | « Blocage ajouté. » ; ligne avec la période et le motif ; bouton **Lever le blocage** |
| 2 | Fiche web d'Aya Konaté, acte « Consultation de pédiatrie », jour M | Les créneaux **09:00** et **09:30** ont **disparu** ; les autres restent ; le motif n'apparaît **nulle part** côté patient |
| 3 | Portail : **Ajouter un blocage** M 09:30–10:30 | **CT-15-008** : refus « Ce blocage recoupe un autre blocage de ce praticien. » |
| 4 | **Ajouter un blocage** avec fin avant début (M 11:00 à M 10:00) | « La fin doit être postérieure au début. », aucun envoi |
| 5 | **Agenda**, vue **Jour** sur M, **Praticien** : Aya Konaté | Le blocage apparaît sous le libellé « Blocage », **bordure en pointillés**, à côté de la plage du mercredi |
| 6 | **Disponibilités**, **Lever le blocage** | Boîte « Lever le blocage » : « Les créneaux de la période seront de nouveau proposés. Confirmer ? » ; **Oui** : « Blocage levé. » ; sur la fiche web, 09:00 et 09:30 **reviennent** |
| 7 | Blocage d'une période contenant des rendez-vous | **Non jouable avant l'itération 16** (aucun rendez-vous) : refus « Ce blocage recoupe des rendez-vous : traitez-les d'abord (liste ci-dessous). » prouvé par `AgendaApiTests` (`…TwoBookedPeriods_When_Blocking…`) et `blocks.component.spec.ts` |
| 8 | Le blocage du jeu (6 janvier 2027, « Jeu de recette : blocage (fictif) ») | Listé dans « Blocages » d'Aya Konaté ; **ne pas le lever** |

### Agenda et droits (CT-15-009, 010 ; étape 5)

| # | Action | Résultat attendu |
| --- | --- | --- |
| 1 | `seed.secretary`, **Agenda** | « Agenda » (« Plages de disponibilité, blocages et rendez-vous, en heure d'Abidjan. »), boutons **Jour**, **Semaine**, **Mois**, **Précédent**, **Aujourd'hui**, **Suivant**, période affichée en titre, bouton **Gérer les disponibilités** ; filtres **Praticien** (« Tous les praticiens », Aya Konaté, Fatou Traoré ; **pas** Estelle Boni, suspendue) et **Site** (« Tous les sites ») |
| 2 | Vue **Semaine** avec « Tous les praticiens » | **CT-15-009** : plages d'Aya Konaté (mercredi) et de Fatou Traoré (lundi 12:00–17:00) avec le nom du praticien ; aucune plage du Cabinet de cardiologie Riviera |
| 3 | Vue **Mois** | Grille du mois ; cases avec « N plage(s) » et, le 6 janvier, « 1 blocage(s) » ; cliquer sur une case ouvre la vue **Jour** de ce jour |
| 4 | Vue **Jour** sur un mercredi | **CT-15-010** : « Plage de disponibilité » 08:00–12:00 « Réservable en ligne » ; un jour sans rien : « Aucune plage ni rendez-vous ce jour. » ; aucun rendez-vous (itération 16) |
| 5 | **Se déconnecter**, `seed.reception@recette.seneya.local`, **Agenda** | Mêmes plages en lecture ; **aucun** bouton **Gérer les disponibilités** ; l'adresse `https://pro.recette.seneya.local/agenda/availability` tapée à la main renvoie sur « Mon établissement » |
| 6 | **Se déconnecter**, `seed.replacement@recette.seneya.local`, **Agenda** | Aucun filtre **Praticien** ; aucune plage d'un confrère ; le compte du jeu n'a **pas de profil de praticien** : agenda vide ou message « Votre jeton ne porte pas d'identifiant de praticien… » (noter ce qui s'affiche) ; **Gérer les disponibilités** absent |
| 7 | **Confrère, par l'API.** Second profil de navigateur, `seed.pro03` (TOTP) ; **Établissement** : Cabinet de pédiatrie Niangon ; **Agenda** | Agenda de Fatou Traoré seule, aucun filtre **Praticien** (praticienne sans autre rôle à Niangon) |
| 8 | F12, **Réseau**, filtrer sur `agenda?` ; clic droit sur la requête `…/api/v1/agenda?…`, **Copier**, **Copier en tant que fetch** ; onglet **Console** : coller, remplacer `from=` … par le même texte en ajoutant `&professionalIds=5c9a31c1-35be-4e85-aa7e-4559c3d6ca34` (Aya Konaté) à la fin de l'adresse, ajouter `.then(r => r.json()).then(console.log)` et valider | **CT-15-009** : réponse `403`, `code` `appointment.agenda_not_allowed` |
| 9 | Même manipulation avec `professionalIds=a5dc95a8-28d6-4770-9a6d-00ccd1fa0f95` (Awa Coulibaly, autre établissement) | `404`, `code` `appointment.professional_not_found` |
| 10 | **Établissement** : Cabinet de cardiologie Riviera (même compte) | L'agenda montre la plage du lundi 08:00–12:00 ; le filtre **Praticien** apparaît (administratrice de cet établissement) |

### Prochaine disponibilité (CT-15-012 ; étape 6)

Compte : `seed.pro10@recette.seneya.local` (Jean-Marc Yapi, Cabinet du Plateau, sans plage, sans TOTP). Recherche anonyme : `https://patient.recette.seneya.local/search`.

| # | Action | Résultat attendu |
| --- | --- | --- |
| 1 | Recherche, champ « Nom, spécialité ou établissement » vide, **Trier par** : Disponibilité, **Rechercher** | Les praticiens disponibles viennent en tête, dans l'ordre de leur prochaine disponibilité (Awa Coulibaly, Fatou Traoré, Aya Konaté) ; Jean-Marc Yapi est **après** eux (repli distance puis nom) |
| 2 | Nouvel onglet : `https://api.recette.seneya.local/api/v1/directory/search?q=Yapi&availableBefore=2027-01-31T00:00:00Z` | Réponse JSON : **aucun** résultat (pas de disponibilité) |
| 3 | Portail pro, `seed.pro10`, **Agenda**, **Gérer les disponibilités** : **Ajouter une plage** **demain**, 09:00–12:00, site du Cabinet du Plateau, « Consultation de médecine interne (30 min) », réservable en ligne | « Plage créée. » ; aucune liste **Praticien** (sa propre page) |
| 4 | Attendre 30 secondes, recharger la recherche du point 1 | Jean-Marc Yapi est trié **selon sa prochaine disponibilité** (demain 09:00 ou plus tard selon le délai de 2 heures) |
| 5 | Recharger l'adresse du point 2 | Jean-Marc Yapi **figure** dans les résultats ; avec `availableBefore` antérieur à demain (exemple `2026-12-24T00:00:00Z` si demain est le 24) : **exclu** |
| 6 | Bloquer demain 09:00–10:00 (section « Blocages »), attendre 30 secondes, relire `https://api.recette.seneya.local/api/v1/directory/search?q=Yapi` | Le champ `nextAvailableAt` de l'entrée **recule** d'une heure (10:00 au lieu de 09:00, si le délai de 2 heures ne l'a pas déjà repoussé) ; lever le blocage, attendre 30 secondes : il **revient** |
| 7 | **Supprimer** la plage créée au point 3 (remise en état), attendre 30 secondes | Recherche du point 2 : de nouveau **aucun** résultat ; tri du point 1 : Jean-Marc Yapi repasse après les disponibles |
| 8 | Passage du temps (tâche horaire) | Constaté par les tests (`NextAvailabilityHostedServiceTests`) ; non rejouable manuellement |

### Écrans (CT-15-018 ; étape 7)

| # | Action | Résultat attendu |
| --- | --- | --- |
| 1 | `seed.secretary` : **Agenda** (trois vues) et **Disponibilités**, en français puis en anglais (menu du compte, **Langue**) | Libellés, états vides (« Aucune plage de disponibilité. », « Aucun blocage dans les 42 prochains jours. ») et erreurs traduits ; couleurs de la charte seulement ; blocages en pointillés lisibles |
| 2 | Mode appareil, largeur **1024 px** puis **768 px** | Vue jour lisible, vue semaine sans chevauchement de colonnes illisible, formulaires de plage et de blocage utilisables, **pas de défilement horizontal de la page** ; en-tête : navigation, établissement et bouton du compte passent à la ligne sans se recouvrir ; le panneau du compte reste entièrement visible |
| 3 | Fiche patient (web) : créneaux, en 768 px | Jours défilables ou repliés sur plusieurs lignes, créneau choisi signalé, texte « Réservation disponible prochainement. » lisible |

## Campagne mobile (téléphone réel en USB)

Elle couvre **CT-15-013** (créneaux dans l'application Patient), **CT-15-021** et **CT-15-022** (Seneya Pro). Le téléphone n'atteint pas l'Ingress de k3s : il joint la **pile Compose locale** par `adb reverse`, avec des applications compilées en **Debug** pour l'hôte `localhost`. Sur cette pile, le realm de Keycloak est celui de **développement** (les comptes du jeu y sont recréés par le jeu D11, mêmes adresses et même mot de passe).

1. **Téléphone** : options pour les développeurs et **débogage USB** activés ; brancher, accepter l'empreinte du poste ; `& "$env:ANDROID_HOME\platform-tools\adb.exe" devices` liste l'appareil avec l'état `device`. Accès Internet (tuiles de carte) ; **verrouillage d'écran et biométrie** déclarés (empreinte ou visage, CT-15-021).
2. **WSL, arrêter k3s** (conflit de ports ; commande avec `sudo`, à taper par l'utilisateur) : `sudo systemctl stop k3s && sudo /usr/local/bin/k3s-killall.sh`.
3. **Démarrer la pile Compose** depuis la copie WSL du dépôt à jour (`rsync -a --delete --exclude bin --exclude obj --exclude node_modules --exclude .git /mnt/c/Cheick/healthy/ ~/hs-k3s/`, puis `cd ~/hs-k3s`), **sans** `HEALTHY_KC_HOSTNAME` : `docker compose -f docker-compose.yml -f docker-compose.full.yml up -d --build`. **Vérification** : `curl http://localhost:5160/health` répond `Healthy`.
4. **Rôle `healthy_appointment_system` sur le volume Compose** : `docker exec healthy-postgres psql -U postgres -tAc "SELECT 1 FROM pg_roles WHERE rolname='healthy_appointment_system'"` ; s'il ne renvoie pas `1` (volume créé avant l'itération 15), créer le rôle avec le mot de passe par défaut `healthy_appointment_system_dev` (la clé est absente du `.env` du poste : la valeur par défaut de `docker-compose.yml` s'applique), procédure du [RUNBOOKS](../../RUNBOOKS.md), « Rôle système `healthy_appointment_system` sur un volume ou un cluster déjà initialisé », **avant** les migrations ; puis migrations ([RUNBOOKS](../../RUNBOOKS.md)) et `docker compose … restart appointment-api`.
5. **Jeu de données D11 sur cette pile**, sous Windows : commande du [RUNBOOKS](../../RUNBOOKS.md), « Jeu de données de recette », avec `E2E__GatewayBaseUrl=http://localhost:5160` (le realm de développement contient le client `healthy-e2e` : aucun client temporaire). **Vérification** : 4 tests sur 4.
6. **Redirections** (à refaire après chaque débranchement) : `adb reverse tcp:5160 tcp:5160` (Gateway) et `adb reverse tcp:8080 tcp:8080` (Keycloak) ; `adb reverse --list` les affiche. Seneya Pro revient de la page de connexion par le schéma `ci.healthy.seneya.pro://callback` (aucune redirection supplémentaire).
7. **Installer** l'application Patient : `dotnet build Healthy.Mobile/src/Healthy.Mobile.Patient -f net10.0-android -c Debug -p:HealthyDevHost=localhost -t:Run` ; **Seneya Pro** : `dotnet build Healthy.Mobile/src/Healthy.Mobile.Pro -f net10.0-android -c Debug -p:HealthyDevHost=localhost -t:Run`.
8. **Inscrire P1 sur cette pile** (`+2250700000001`, Aya KOUASSI) : application Patient, **Se connecter par SMS** ; code lu sous Windows à `http://localhost:8080/realms/patients/sms-simulator/messages?phone=%2B2250700000001` (le plus récent en dernier, valable 5 minutes, 3 essais).
9. **Non-régression de la connexion Patient** (authentification mutualisée) : si l'application Patient était déjà connectée avant l'installation, la session est reprise au démarrage sans nouvelle connexion (clé `healthy.session` inchangée) ; se déconnecter, se reconnecter par numéro et code SMS, relancer l'application, **Déverrouiller** par la biométrie ; Seneya Pro et Seneya installées côte à côte gardent deux sessions séparées.
10. **Après la campagne** : `docker compose -f docker-compose.yml -f docker-compose.full.yml down` (sans `-v`), `sudo systemctl start k3s`, attendre les pods prêts (`kubectl -n healthy get pods`), smoke test ; `adb reverse --remove-all`.

### Application Patient (CT-15-013 ; P1)

| # | Action | Résultat attendu |
| --- | --- | --- |
| 1 | Recherche « Konaté », ouvrir la fiche d'Aya Konaté, section « Créneaux disponibles » | « Choisissez un acte » ; les deux actes réservables ; « Créneaux des 7 prochains jours » |
| 2 | Choisir « Consultation de pédiatrie » | Jours et créneaux du mercredi 08:00 à 11:30 (heure d'Abidjan) |
| 3 | Choisir un créneau | « Réservation disponible prochainement » |
| 4 | Recherche : activer **Mode données réduites** ; rouvrir la fiche | « Créneaux des 3 prochains jours (mode données réduites) » |
| 5 | **Mode avion**, rouvrir la fiche | **Aucun créneau** ; « Hors connexion : les créneaux ne sont pas affichés, car ils seraient peut-être périmés. Reconnectez-vous pour les voir. » ; désactiver le mode avion |

### Seneya Pro (CT-15-021, 022)

| # | Action | Résultat attendu |
| --- | --- | --- |
| 1 | Lancer **Seneya Pro**, onglet **Compte** : « Votre compte Seneya Pro », **Se connecter** ; `seed.pro07@recette.seneya.local`, `seed-pro-password-1` | Page Keycloak du realm `professionals` dans le navigateur du téléphone ; retour dans l'application ; une seule appartenance : établissement actif Clinique Les Palmiers |
| 2 | Onglet **Agenda**, vues **Jour** et **Semaine** | **CT-15-022** : son agenda seulement (plage du jeudi 09:00–13:00, « Plage, réservable en ligne ») ; mention « Agenda en lecture seule : les plages et les blocages se gèrent dans le portail professionnel. » ; aucun bouton de gestion ; jour vide : « Rien de prévu ce jour. » |
| 3 | Fermer l'application, la rouvrir | Écran « Déverrouillez l'application avec votre empreinte, votre visage ou le code de votre appareil. », **Déverrouiller** : invite « Déverrouiller Seneya Pro » ; **Annuler** : « Déverrouillage refusé. » |
| 4 | **Compte**, **Se déconnecter** ; **Se connecter** avec `seed.pro03` (deux établissements, TOTP) | **CT-15-021** : après le mot de passe, la page Keycloak demande le **code TOTP** (enrôlement par QR code à la première connexion sur cette pile), jamais l'application ; puis « Choisissez l'établissement dans lequel vous travaillez. » avec les deux établissements |
| 5 | Choisir Cabinet de pédiatrie Niangon ; fermer et rouvrir l'application | L'établissement est **mémorisé** ; **Compte** : « Établissement actif » et **Changer d'établissement** |
| 6 | **Se déconnecter** ; **Se connecter** avec le numéro de P1 | **CT-15-021** : refus par Keycloak (compte inconnu du realm `professionals`), aucune session |
| 7 | `seed.secretary` : **Agenda**, liste **Praticien** | « Choisissez un praticien pour afficher son agenda. » ; agenda du praticien choisi (Aya Konaté ou Fatou Traoré) |
| 8 | **Mode avion**, rouvrir l'agenda de la même période | Dernier agenda **en cache**, marqué « Données du _date_ » ; période jamais chargée : « Hors connexion : aucun agenda enregistré pour cette période. » |
| 9 | APK Release (job `mobile`) | Aucun trafic en clair vers `10.0.2.2` ni `localhost` (vérifié par le job) |

## Campagne

| CT | Date | Version testée | Testeur | Résultat | Anomalie | Commentaire |
| --- | --- | --- | --- | --- | --- | --- |
| Mise en place | 23/12/2026 | `6b86dad` puis `eab1f4a` | Claude Code | OK | ANO-15-001 | Cluster reconstruit, `AddAgenda` appliquée, jeu D11 `Seed` 4 sur 4, smoke test vert |
| CT-15-023 | 23/12/2026 | `eab1f4a` | Utilisateur | KO | ANO-15-002 | En-tête du portail pro trop chargé (premier retour) ; corrigé, à rejouer |
| CT-15-023 | 23/12/2026 | `5c5b81e` | Utilisateur | OK | ANO-15-002 | Rejeu après correction : menu du compte conforme |
| CT-15-001, 003, 004 (pas-à-pas « Plages », étape 2) | 23/12/2026 | `5c5b81e` | Utilisateur | OK | | Plages de Fatou Traoré listées pour Niangon seulement, plage de Riviera absente, aucun blocage ; étapes suivantes en cours |
| CT-15-005 (pas-à-pas « Créneaux sur la fiche », étape 2) | 23/12/2026 | `5c5b81e` | Utilisateur | KO | ANO-15-004 | Aucun créneau un mercredi à 12:30 (heure d'Abidjan) ; corrigé, à rejouer |
| Redéploiement | 23/12/2026 | `6b41f40` + arbre de travail, depuis commité (`73c1e96`, `6a2fcdc`) | Claude Code | OK | ANO-15-003 à 005 | Images `patient-web` et `pro-portal` reconstruites et relancées seules ; navigation présente dans le bundle servi ; smoke test vert |
| CT-15-013 (pas-à-pas « Créneaux sur la fiche », étape 6) | 23/12/2026 | `6a2fcdc` | Utilisateur | KO | ANO-15-007 | Acte unique non visible ; corrigé, à rejouer |
| Redéploiement | 23/12/2026 | `6a2fcdc` + arbre de travail (ANO-15-006, ANO-15-007, non commités) | Claude Code | OK | ANO-15-006, 007 | Images `patient-web` et `pro-portal` reconstruites et relancées ; correctifs présents dans les fichiers servis ; smoke test vert |
| Redéploiement | 23/12/2026 | `6a2fcdc` + arbre de travail (ANO-15-008, non commité) | Claude Code | OK | ANO-15-008 | Image `pro-portal` reconstruite et relancée ; correctif présent dans les fichiers servis ; smoke test vert |
| CT-15-006 (pas-à-pas « Créneaux sur la fiche », étape 12) | 23/12/2026 | `6a2fcdc` | Utilisateur | Bloqué | | Filtre `slots` vide : consigne du cahier à revoir (la requête n'est faite qu'au choix de l'acte, après l'ouverture de F12) ; résultat attendu vérifié par l'API (10/02 et 17/02 présents, 24/02 absent, `400` au-delà de 31 jours) ; pas-à-pas corrigé (adresses directes), à rejouer |
| CT-15-005, 006, 007, 013 (pas-à-pas « Créneaux sur la fiche », étapes 1 à 12) | 23/12/2026 | `6a2fcdc` + arbre de travail | Utilisateur | OK | ANO-15-004, 005, 007 | Rejeu complet après corrections ; anomalies validées ; volets mobiles de CT-15-007 et CT-15-013 à jouer (« Campagne mobile ») |
| Anomalies du portail pro (écrans Agenda et Disponibilités) | 23/12/2026 | `6a2fcdc` + arbre de travail | Utilisateur | OK | ANO-15-003, 006, 008 | Corrections validées à l'écran |
| CT-15-008 (pas-à-pas « Blocages », étape 4) | 23/12/2026 | `6a2fcdc` + arbre de travail | Utilisateur | OK | | |
| CT-15-009, 010 (pas-à-pas « Agenda et droits », étape 5) | 23/12/2026 | `6a2fcdc` + arbre de travail | Utilisateur | OK | | Volet rendez-vous de CT-15-010 à l'itération 16 |
| CT-15-012 (étape 6) | 23/12/2026 | `6a2fcdc` + arbre de travail | Utilisateur | OK | | |
| CT-15-014 (étape 7) | 23/12/2026 | `6a2fcdc` + arbre de travail | Utilisateur | OK | | Fin de la campagne web |
| Mise en place de la campagne mobile | 23/12/2026 | `6a2fcdc` + arbre de travail | Claude Code | OK | | k3s arrêté par l'utilisateur ; pile Compose reconstruite et démarrée (Gateway `Healthy`, migrations jusqu'à `AddAgenda`, rôle `healthy_appointment_system` présent) ; jeu D11 `Seed` 4 sur 4 ; `adb reverse` 5160, 8080, 4201 ; applications Patient et Seneya Pro installées en Debug (`HealthyDevHost=localhost`) |
| CT-15-013 mobile (application Patient, étape 2) | 23/12/2026 | `6a2fcdc` + arbre de travail | Utilisateur | KO | ANO-15-009 | Plantage au choix d'un acte ; corrigé, applications réinstallées, à rejouer |
| CT-15-001 à CT-15-022 | | | | Non joué | | |

## Anomalies

| Anomalie | CT | Constat | Cause | Correction | Statut |
| --- | --- | --- | --- | --- | --- |
| ANO-15-001 | Mise en place (CT-15-014) | Jeu D11 en échec : la projection `EstablishmentPractitioners` d'Appointment ne comptait que 4 appartenances sur 17 ; aucune plage possible pour les praticiens antérieurs au déploiement | `republish-directory` ne republiait pas `staff.membership-changed` (le runbook l'affirmait) | `RepublishDirectoryCommandHandler` republie les appartenances ; test `RepublishDirectoryTests.Given_ExistingMemberships_When_Republishing_Then_OneMembershipChangedPerMembershipIsInTheOutbox` ; image Staff redéployée, 17 appartenances projetées | Corrigée (`eab1f4a`), constatée (jeu D11 4 sur 4) |
| ANO-15-002 | CT-15-023 | En-tête du portail pro trop chargé (navigation, établissement, nom, déconnexion, langue) | Tous les outils alignés dans la barre | Menu du compte déroulant (`hy-user-menu`) : identité, langue, déconnexion ; portail pro seul | Corrigée (`5c5b81e`), déployée et validée le 23/12/2026 (CT-15-023 OK) ; close |
| ANO-15-003 | Écran Agenda du portail pro | Liste « Site » collée à la grille de l'agenda | Aucune marge sous `.agenda__filters` | Marge `--hy-space-16` sous les filtres (`agenda.component.ts`) | Corrigée (`6b41f40`), déployée et validée le 23/12/2026 ; close |
| ANO-15-004 | CT-15-005 | Aucun créneau sur la fiche d'Aya Konaté un mercredi après-midi, alors que l'API renvoie ceux du mercredi suivant | La fiche n'affiche que les 7 jours à partir d'aujourd'hui, sans navigation ; sa seule plage du mercredi est épuisée et le mercredi suivant est hors de la fenêtre | Boutons « Jours précédents » et « Jours suivants » (web patient et application Patient), d'aujourd'hui à 180 jours ; pas-à-pas mis à jour | Corrigée (`73c1e96`), déployée et validée le 23/12/2026 ; close |
| ANO-15-005 | CT-15-005 | Fiche praticien (web patient) : liste **Acte** collée à la rangée des jours | Aucune marge sous `.professional__act-field` | Marge `--hy-space-16` sous la liste (`professional-profile.component.ts`) | Corrigée (`6a2fcdc`), déployée et validée le 23/12/2026 ; close |
| ANO-15-006 | CT-15-018 (écran Agenda du portail pro) | Liste **Praticien** : le libellé « Praticien » se superpose à « Tous les praticiens » | Material ne fait flotter le libellé d'une liste native que si sa première option a un texte ; la traduction n'est pas encore chargée au premier rendu et le champ n'est pas recalculé | `floatLabel="always"` (convention de la recherche patient et du back-office) sur les listes natives Agenda (praticien, site) et Disponibilités (praticien, jour, site) | Corrigée (non commitée), déployée et validée le 23/12/2026 ; close |
| ANO-15-007 | CT-15-013 (pas-à-pas « Créneaux sur la fiche », étape 6) | Fiche de Serge Kacou : acte unique choisi d'office, mais rien n'indique lequel (ni liste ni mention) | L'acte unique est sélectionné sans être affiché | Mention « Acte : _libellé_ » au-dessus des jours quand un seul acte est réservable en ligne (web patient ; l'application affiche déjà un bouton par acte) | Corrigée (non commitée), déployée et validée le 23/12/2026 ; close |
| ANO-15-008 | CT-15-018 (écran Disponibilités du portail pro) | Liste **Praticien** collée à la section « Plages de disponibilité » (même défaut qu'ANO-15-003, sur l'autre écran) | Aucune marge sous la liste | Marge `--hy-space-16` sous la liste (`availability.component.ts`) | Corrigée (non commitée), déployée et validée le 23/12/2026 ; close |
| ANO-15-009 | CT-15-013 (campagne mobile, application Patient) | L'application plante au choix d'un acte (puis d'un créneau) sur la fiche d'un praticien | Le code-behind applique au bouton choisi le style `HyButton`, style typographique de la charte qui cible `Label` (`LineHeight`) : `InvalidCastException` ; même erreur dans `SlotPickerView` et dans trois pages de Seneya Pro (choix d'établissement, vue Jour ou Semaine, praticien), qui auraient planté en CT-15-021 et 022 | `ButtonStyles.Selection(chosen)` (`Healthy.Mobile.UI`) : style principal implicite de `Button` pour le bouton choisi, `HySecondaryButton` sinon ; règle d'architecture étendue au code-behind (`MauiXamlRuntimeTests`) | Corrigée (non commitée), applications réinstallées, à rejouer |

## Synthèse

À compléter à la fin de la campagne : cas **Auto** constatés par la CI de la PR, cas manuels OK, KO ou non joués avec justification, anomalies ouvertes, décision de recette de l'utilisateur. Détail de la réalisation : [note de l'itération 15](../implementation-notes/iteration-15.md).
