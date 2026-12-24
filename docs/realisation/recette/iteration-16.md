# Cahier de recette - Iteration 16 : Réservation et notifications

Périmètre : réservation d'un créneau pour soi ou pour un proche (paiement sur place seulement), « Mes rendez-vous », annulation et déplacement par la patiente, liste d'attente et offres, SMS de confirmation, de rappel, d'annulation, de déplacement et d'offre (simulateur lu dans Mailpit) et notifications de l'application, préférences de rappel, ajout au calendrier, rendez-vous dans l'agenda du portail pro et de Seneya Pro avec annulation par l'établissement (RG-045 de bout en bout), suspension d'un praticien ou d'un établissement, retrait de l'ancien modèle de rendez-vous, enrôlement TOTP sur téléphone et clés d'accès WebAuthn du realm `professionals` (ANO-15-014).

Statut de la campagne : **à jouer** (cahier rédigé à la Task 2, avant le code ; les identifiants du jeu D18, les libellés exacts des écrans et les adresses sont à **confirmer** et à reprendre ici à la fin des Tasks 7 à 10, avant la campagne : les valeurs marquées « à confirmer » ne sont pas encore figées). Statut « OK (CI) » : test automatisé existant et vert ; **le constat de la CI de la PR fait foi**. Les cas manuels restent « À jouer ».

## Principe

- Les cas **manuels** web (web patient, portail pro) sont joués **sur le cluster k3s de recette** ; les volets mobiles (application Patient, Seneya Pro) sur un **téléphone réel en USB** contre la pile Compose locale (section « Campagne mobile ») ; les SMS (simulateur) se lisent dans **Mailpit** ; les autres cas sont **automatisés**.
- Chaque cas cite l'exigence (US, règle de gestion, décision `D<n>`) et la tâche qui le livre.
- Statuts : **Auto**, **À jouer**, puis OK, KO, Non joué (avec justification).
- Les libellés entre guillemets ou en gras sont ceux **affichés en français** (à vérifier dans les fichiers de traduction au moment de la campagne) ; un libellé différent à l'écran est une anomalie.
- **Données fictives** seulement. **Aucune donnée de santé** : ni les SMS, ni les notifications, ni les événements ne portent de motif ni de spécialité.

## Points d'attention (à lire avant de commencer)

1. **Heure d'Abidjan et heure du poste** : toutes les heures affichées et envoyées par SMS sont à l'heure d'Abidjan (UTC+0) ; le poste est à l'heure de Paris : **10:00 à Abidjan = 11:00 à Paris**.
2. **Paiement sur place seul** : il n'existe ni paiement en ligne, ni rétention de 15 minutes, ni acompte, ni remboursement avant l'itération 17 ; le mode « en ligne » est refusé et un établissement sans paiement sur place n'est pas réservable en ligne (D5).
3. **Agenda sans nom de patient** : l'agenda affiche « Patient » et le code du rendez-vous jusqu'à l'itération 18 (D9).
4. **Propagation asynchrone** : SMS, notifications, projections (fiche publiée, responsables, nom du praticien) et offres de la liste d'attente arrivent **après quelques secondes** (événements par l'outbox) ; recharger ou attendre avant de conclure. L'enchaînement de l'offre au suivant (30 minutes) est rejoué par les tests à horloge simulée ; en manuel, on observe la première offre.
5. **Rappels** : un rappel « 2 h » demande un rendez-vous dans plus de 2 heures et moins de 3 heures (délai minimal de l'établissement : 2 heures) ; le rappel « la veille à 18 h » est replanifié au déplacement. Les rappels se règlent par les paramètres de l'établissement **en vigueur à la réservation**.
6. **Une seule session par navigateur** : deux profils de navigateur (patiente, professionnel) ; menu du compte pour changer de compte.
7. **Limite de débit** des routes publiques (créneaux, conditions) : 100 requêtes par minute, puis `429`.
8. **Clés d'accès** : WebAuthn exige un contexte sécurisé ; sur l'hôte de recette, le certificat de l'autorité de recette doit être reconnu **par le téléphone** ; sinon utiliser `localhost` par `adb reverse`. L'émulateur par `10.0.2.2` ne convient pas.
9. **Remise en état** : chaque pas-à-pas termine par une étape qui annule les rendez-vous, retire les inscriptions et rétablit les préférences et paramètres modifiés.

## Prérequis de l'environnement de recette

1. **Accès depuis Windows** : comme à l'itération 15 (adresse de l'Ingress dans `hosts`, autorité de recette `deploy/tls/ca.crt` dans les racines de confiance, `https://api.recette.seneya.local/health` sans alerte). Adresses : portail pro `https://pro.recette.seneya.local`, web patient `https://patient.recette.seneya.local`, API `https://api.recette.seneya.local`, Keycloak `https://auth.recette.seneya.local`, **Mailpit `https://mail.recette.seneya.local`** (SMS simulés : destinataire `<numéro>@sms.seneya.local`).
2. **Version testée** : commit de la branche `iteration/16_reservation` à renseigner à la campagne (images construites et chargées dans le cluster, migrations `AddBooking` d'Appointment et de Notification appliquées ; **les données de développement de l'ancien modèle de rendez-vous sont perdues**, voir le runbook).
3. **Rôle PostgreSQL `healthy_appointment_system`** : déjà créé à l'itération 15.
4. **Jeu de données D18** (volet réservation du jeu `Seed`, par l'API de la Gateway, idempotent) : procédure du [RUNBOOKS](../../RUNBOOKS.md), « Jeu de données de recette » (à compléter à la Task 10). Contenu : tableau « Jeu de données » ci-dessous.
5. **Mot de passe des comptes professionnels** : `seed-pro-password-1` pour tous les comptes `seed.*@recette.seneya.local` ; patients par code SMS (simulateur de Keycloak, `GET /realms/patients/sms-simulator/messages?phone=…`).
6. **Poste** : Edge ou Chrome, deux profils ; outils de développement (F12, onglet Réseau) ; Mailpit ouvert dans un onglet.
7. **Simulateur SMS en mode échec** (CT-16-010) : option de configuration de Notification posée par la Task 6 (nom exact et procédure : [RUNBOOKS](../../RUNBOOKS.md), « Simulateur SMS en mode échec », à confirmer).
8. **Téléphone** (CT-16-013, 018, 029, 030) : Android réel en USB, débogage USB, **biométrie déclarée** et **gestionnaire de clés d'accès** (compte Google), `adb`, JDK 21, charge de travail MAUI.

## Jeu de données (D18, à confirmer à la Task 10)

| Élément | Contenu attendu |
| --- | --- |
| Patiente **P1** (`+2250700000001`, Aya KOUASSI) | Compte du jeu D18, avec **une personne à charge** (**P1-E**, enfant dont P1 est responsable) |
| Patient **P2** | Second compte, **non responsable** de P1-E (CT-16-007, 023) |
| Praticien de référence | `seed.pro01` (Aya Konaté, Cabinet de pédiatrie Niangon) : plage du mercredi, actes de 30 et 45 minutes ; **trois rendez-vous futurs** de P1 avec ce praticien, **un rendez-vous passé** (jeu) |
| Praticien dans deux établissements | `seed.pro03` (Niangon et Riviera) : chevauchement entre établissements (CT-16-004) |
| Établissement **sans paiement sur place** | Établissement du jeu avec `onSitePaymentAllowed = false` (CT-16-005) |
| Fiche **non publiée** | Praticien du jeu dont la fiche n'est pas publiée (CT-16-006) |
| Liste d'attente | **Une inscription** de P2 sur le praticien de référence (CT-16-017) |
| Comptes professionnels | `seed.pro01` (praticien), `seed.secretary`, `seed.reception`, `seed.estadmin` (`establishment_admin`, TOTP), `seed.replacement` |

Les identifiants (UUID) des établissements, praticiens et actes sont ceux du jeu : voir le tableau du jeu D11 de l'itération 15 et celui qui sera ajouté à la Task 10.

## Ordre de jeu

| Étape | Cas | Compte(s) |
| --- | --- | --- |
| 0 | Préparation : prérequis 1 à 8 ; contrôle du jeu D18 | tous |
| 1 | CT-16-005, 006, 008 (conditions, refus) | anonyme, P1 |
| 2 | CT-16-002, 004, 007 (réservation, limites, proche) | P1, P2, Mailpit |
| 3 | CT-16-001 (concurrence, manuel à deux navigateurs) | P1, P2 |
| 4 | CT-16-012, 014, 015, 016 (Mes rendez-vous, annulation, déplacement) | P1, `seed.secretary` |
| 5 | CT-16-009, 010, 019, 020 (SMS, rappels, préférences, notifications) | P1, Mailpit |
| 6 | CT-16-017 (liste d'attente et offre) | P1, P2 |
| 7 | CT-16-021, 022 (agenda, blocage, suspension) | `seed.pro01`, `seed.secretary`, `seed.estadmin`, administrateur de plateforme |
| 8 | CT-16-018, 028 (calendrier, écrans) | P1, `seed.secretary` |
| 9 | Campagne mobile : CT-16-013, 018, 028, 029, 030 | P1, praticiens |

## Cas de test

| CT | Cas | Couvre | Tâche | Type | Profil | Test automatisé ou procédure | Statut |
| --- | --- | --- | --- | --- | --- | --- | --- |
| CT-16-001 | Deux réservations simultanées du même créneau : une réussit, l'autre reçoit « Ce créneau vient d'être pris » et les créneaux suivants | US-031 c1, RG-032, D3 | 4, 7 | Auto (intégration, concurrence) + Manuel | P1, P2 | Test d'intégration de réservation concurrente (`23P01`, `alternatives`) ; pas-à-pas « Réservation » | À jouer |
| CT-16-002 | Réservation sur place : rendez-vous confirmé, SMS de confirmation dans Mailpit, notification de l'application, rendez-vous dans l'agenda du praticien | US-031 c3, US-033, US-046, D3, D9 | 4, 6, 7, 10 | Auto (intégration, E2E) + Manuel | P1, `seed.pro01` | Tests d'intégration ; `BookingJourneyE2ETests` ; pas-à-pas « Réservation » | À jouer |
| CT-16-003 | Même demande renvoyée avec la même `Idempotency-Key` : un seul rendez-vous | US-031 c4 | 4 | Auto (API, intégration) | Tests | Tests d'API et d'intégration d'idempotence | À jouer |
| CT-16-004 | Quatrième rendez-vous futur avec le même praticien refusé avec un message ; deux rendez-vous qui se chevauchent dans deux établissements refusés | US-031 c5, RG-035, D4 | 4 | Auto (intégration croisée) + Manuel | P1 | Tests d'intégration (contrainte `appointments_patient_no_overlap`, verrou par patient) ; pas-à-pas « Limites » | À jouer |
| CT-16-005 | Paiement en ligne refusé ; établissement sans paiement sur place : réservation indisponible avec le message prévu | D5 | 4 | Auto (API) + Manuel | P1 | Tests d'API (`appointment.payment_mode_unavailable`, `appointment.not_bookable`) ; pas-à-pas « Conditions et refus » | À jouer |
| CT-16-006 | Créneau devenu invalide entre l'affichage et la réservation (bloqué, délai minimal passé, plage non réservable en ligne, fiche dépubliée, praticien suspendu, identifiant falsifié) : refusé | D3, D8, D10, REV-15-005 | 4, 5 | Auto (intégration) | Tests | Tests d'intégration de revalidation | À jouer |
| CT-16-007 | Réservation pour ma fille : rendez-vous à son nom, SMS à moi ; pour un patient dont je ne suis pas responsable : `404` | US-032, RG-043, RG-004, D7 | 4, 6 | Auto (API, intégration) + Manuel | P1, P2 | Tests d'API ; pas-à-pas « Proche » | À jouer |
| CT-16-008 | Conditions affichées avant la réservation (tarif, paiement sur place, délai d'annulation gratuite) | RG-036, D2, D13 | 4, 7, 8 | Auto (Vitest, Core) + Manuel | Anonyme, P1 | Specs Vitest, tests Core ; pas-à-pas « Conditions et refus » | À jouer |
| CT-16-009 | Rappels : rendez-vous jeudi 9 h 30, SMS mercredi 18 h puis 2 h avant, sans motif ni spécialité ; rendez-vous annulé : aucun rappel ; déplacé : rappels replanifiés | US-033 c1, c2, RG-039, D11 | 6 | Auto (intégration, horloge simulée) + Manuel (rappel « 2 h » sur un rendez-vous proche) | P1 | Tests d'intégration de planification ; pas-à-pas « SMS et rappels » | À jouer |
| CT-16-010 | Échec d'envoi : trois essais puis `notification.delivery-failed` et métrique | US-033 c3, D11 | 6 | Auto (intégration) + Manuel (simulateur en mode échec) | P1 | Tests d'intégration ; pas-à-pas « Échec d'envoi » | À jouer |
| CT-16-011 | Gabarits SMS : sans accents, 160 caractères au plus, sans motif ni spécialité, heure d'Abidjan | RG-039, RG-048 | 6 | Auto (Domain) | Tests | Tests de gabarits | À jouer |
| CT-16-012 | Mes rendez-vous : les miens et ceux de mes enfants, à venir puis passés (web, application) | US-034 c1 | 4, 7, 8 | Auto (API, Vitest, Core) + Manuel | P1 | Tests d'API, Vitest, Core ; pas-à-pas « Mes rendez-vous » | À jouer |
| CT-16-013 | Application hors connexion : prochains rendez-vous en cache « Données du <date> » ; annulation refusée « Connexion nécessaire pour annuler » | US-034 c2, US-035 c3 | 8 | Auto (Core) + Manuel | P1 (téléphone) | Tests Core (cache daté, refus hors connexion) ; section « Campagne mobile » | À jouer |
| CT-16-014 | Annulation par la patiente avant et après le délai gratuit (avertissement affiché, aucun frais sans paiement en ligne) ; SMS ; période libérée, créneau de nouveau public | US-035, RG-036, D5 | 4, 6, 7 | Auto (intégration) + Manuel | P1 | Tests d'intégration ; pas-à-pas « Annulation » | À jouer |
| CT-16-015 | Annulation par l'établissement depuis l'agenda : SMS au patient ; transition interdite (annuler un rendez-vous annulé) : `appointment.invalid_transition` | RG-038, RG-041, D9 | 4, 7 | Auto (API) + Manuel | `seed.secretary` | Tests d'API ; pas-à-pas « Annulation par l'établissement » | À jouer |
| CT-16-016 | Déplacement : nouveau créneau pris entre-temps, échec et rendez-vous initial conservé ; déplacement réussi : ancien créneau libéré, SMS | US-036, RG-037, D3 | 4, 6, 7 | Auto (intégration) + Manuel | P1 | Tests d'intégration ; pas-à-pas « Déplacement » | À jouer |
| CT-16-017 | Liste d'attente : deux inscrits, créneau libéré, offre au premier ; sans réservation en 30 minutes, offre au second ; offre ouverte après réservation d'un autre : « créneau pris » ; inscription expirée ; retrait | US-037, RG-040, D12 | 5, 7 | Auto (intégration, horloge simulée) + Manuel | P1, P2 | Tests d'intégration ; pas-à-pas « Liste d'attente » | À jouer |
| CT-16-018 | Ajouter au calendrier : événement sans motif ni acte (application), fichier `.ics` (web) | US-038, D14 | 7, 8 | Auto (Core, Vitest) + Manuel | P1 | Tests Core et Vitest ; pas-à-pas « Calendrier » | À jouer |
| CT-16-019 | Préférences : rappels désactivés, aucun rappel, confirmation et annulation toujours envoyées ; SMS obligatoires signalés comme non désactivables | US-045, RG-049 | 6, 7 | Auto (intégration) + Manuel | P1 | Tests d'intégration ; pas-à-pas « Préférences » | À jouer |
| CT-16-020 | Notifications de l'application : même information que le SMS ; marquer comme lue | US-046 | 6, 7 | Auto (API) + Manuel | P1 | Tests d'API ; pas-à-pas « Notifications » | À jouer |
| CT-16-021 | Agenda (portail pro, Seneya Pro) : rendez-vous avec statut en couleur, icône et mot, « Patient » et code ; blocage d'une plage avec deux rendez-vous refusé avec leur liste, puis accepté après leur annulation | US-041 c2, US-040, RG-045, D9 | 5, 7, 8 | Auto (intégration, Vitest) + Manuel | `seed.pro01`, `seed.secretary` | Tests d'intégration, Vitest ; pas-à-pas « Agenda et blocage » | À jouer |
| CT-16-022 | Suspension d'un praticien ou d'un établissement avec annulation demandée : rendez-vous à venir annulés, SMS ; sans annulation : plus de réservation, rendez-vous conservés | D10 | 5 | Auto (intégration) | Tests | Tests d'intégration des suspensions | À jouer |
| CT-16-023 | Isolation : rendez-vous d'un établissement invisibles depuis un autre ; d'un patient invisibles d'un autre patient ; portée patient figée | D6 | 4 | Auto (intégration croisée, architecture) | Tests | Tests croisés (établissements, patients), test d'architecture de la portée | À jouer |
| CT-16-024 | Matrice des politiques des routes nouvelles (anonyme, patient, responsable, autre patient, praticien, secrétaire, accueil, autre établissement) ; égalité `x-policy` ; `Idempotency-Key` ; routes de la Gateway | POL-100, POL-102, POL-120, POL-150 à POL-152 | 4, 5, 6 | Auto (API, `ContractCoverageTests`, Gateway) | Tests | `ContractCoverageTests` (Appointment, Notification), `Healthy.Gateway.Tests` | À jouer |
| CT-16-025 | Contrats d'événements : `appointment.booked`, `appointment.cancelled.v2`, `appointment.rescheduled.v2`, `appointment.slot-released`, `notification.delivery-failed` conformes à leur fiche (aucun téléphone, motif ni texte libre) | Catalogue § 6 | 4, 5, 6 | Auto (tests de contrat) | Tests | `PlatformEventContractTests`, `EventClassificationRulesTests` | À jouer |
| CT-16-026 | Ancien modèle retiré : routes `/api/appointments/...` absentes, `legacy-endpoints.txt` réduite, aucun événement `Appointment*IntegrationEvent` ancien | D1 | 4 | Auto (`ContractCoverageTests`, architecture) | Tests | `ContractCoverageTests`, tests d'architecture | À jouer |
| CT-16-027 | Parcours de bout en bout : recherche, fiche, réservation, confirmation, Mes rendez-vous, déplacement, annulation, offre à l'inscrit | US-031 à US-037 | 10 | Auto (E2E) | Test | `BookingJourneyE2ETests` (job `e2e`) | À jouer |
| CT-16-028 | Écrans (réservation, Mes rendez-vous, liste d'attente, notifications, préférences, agenda) lisibles, états vides et erreurs traduits, `fr` et `en`, web et téléphone | Spécifications § 5, D13 | 7, 8 | Manuel | P1, `seed.secretary` | Pas-à-pas « Écrans » ; section « Campagne mobile » | À jouer |
| CT-16-029 | Enrôlement TOTP sur téléphone : bouton « Ajouter à mon application d'authentification » ouvre l'application avec le compte ; clé en secours ; e-mail d'invitation décrivant le parcours par ordinateur | ANO-15-014, D15 | 9 | Auto (rendu du gabarit) + Manuel (téléphone en USB) | `seed.estadmin` (nouveau compte invité) | Tests du gabarit de page et d'e-mail ; section « Campagne mobile » | À jouer |
| CT-16-030 | Clé d'accès : enrôlement après une connexion par mot de passe et TOTP ; connexion suivante au portail pro et à Seneya Pro par l'empreinte, sans TOTP, claim `mfa_required` satisfait ; secours par mot de passe et TOTP ; clé retirée par le support | ANO-15-014, D16 | 9 | Auto (export du realm, fournisseur) + Manuel (téléphone en USB, ordinateur) | `seed.estadmin` | Tests de configuration du realm ; section « Campagne mobile » | À jouer |

## Pas-à-pas des cas manuels

Les pas-à-pas ci-dessous donnent les actions et les résultats attendus ; **les libellés précis des boutons et messages sont ceux des écrans livrés aux Tasks 7 et 8** (à reprendre ici avant la campagne ; les lignes marquées « à confirmer » ne sont pas figées).

### Conditions et refus (CT-16-005, 006, 008 ; étape 1)

| # | Action | Résultat attendu |
| --- | --- | --- |
| 1 | Web patient, **sans connexion** : fiche du praticien de référence, choisir un acte puis un créneau | Les **conditions** s'affichent avant toute réservation : tarif de l'acte, « paiement sur place », délai d'annulation gratuite (en heures) (CT-16-008) |
| 2 | Même créneau : sans connexion, tenter de réserver | Invitation à se connecter (à confirmer) |
| 3 | Fiche du praticien de l'**établissement sans paiement sur place** (jeu D18) | Message « Réservation en ligne bientôt disponible pour cet établissement » ; aucun créneau réservable (CT-16-005) |
| 4 | Fiche **non publiée** (jeu D18) : adresse directe de l'API `GET /api/v1/slots?professionalId=…&actId=…` | Liste vide (CT-16-006 volet fiche) |
| 5 | Appel d'API `POST /api/v1/appointments` avec `paymentMode = online` (outil de développement, jeton de P1) | `409` `appointment.payment_mode_unavailable` (CT-16-005) |

### Réservation (CT-16-001, 002 ; étape 2 et 3)

Profils : P1 (navigateur A), P2 (navigateur B), `seed.pro01` (portail pro).

| # | Action | Résultat attendu |
| --- | --- | --- |
| 1 | P1 connectée, fiche du praticien de référence, créneau du mercredi, **Réserver** | Récapitulatif : patient (**moi**), praticien, lieu, date et heure, tarif, « paiement sur place », conditions d'annulation ; bouton de confirmation |
| 2 | Confirmer | Confirmation avec le **code** du rendez-vous ; statut « Confirmé » |
| 3 | Mailpit, boîte `+2250700000001@sms.seneya.local` | SMS de confirmation : code, praticien, site, date et heure d'Abidjan ; **sans accent**, 160 caractères au plus, **sans motif ni spécialité** (CT-16-002, 011) |
| 4 | Application ou web, **Notifications** | Notification de même contenu ; marquer comme lue |
| 5 | Portail pro, `seed.pro01`, **Agenda**, semaine du rendez-vous | Rendez-vous affiché avec statut en couleur, icône et mot, « Patient » et le code (CT-16-002, 021) |
| 6 | **Concurrence (CT-16-001)** : P1 (A) et P2 (B) ouvrent le récapitulatif du **même** créneau libre ; P1 confirme, **puis** P2 confirme | P2 : « Ce créneau vient d'être pris » et **trois créneaux suivants** proposés ; un seul rendez-vous existe pour ce créneau |
| 7 | **Remise en état** : annuler le rendez-vous créé (pas-à-pas « Annulation ») | Rendez-vous annulé |

### Limites (CT-16-004 ; étape 2)

| # | Action | Résultat attendu |
| --- | --- | --- |
| 1 | P1 a déjà **trois** rendez-vous futurs avec le praticien de référence (jeu D18) ; réserver un quatrième créneau | Refus avec message (« trop de rendez-vous à venir avec ce praticien », à confirmer) ; `appointment.too_many_upcoming` |
| 2 | P1 réserve un créneau chez le praticien à deux établissements (`seed.pro03`, Niangon), puis un créneau **qui chevauche** dans l'autre établissement (Riviera) | Refus (« vous avez déjà un rendez-vous à cette heure », à confirmer) ; `appointment.patient_overlap` |
| 3 | **Remise en état** | Rendez-vous créés annulés |

### Proche (CT-16-007 ; étape 2)

| # | Action | Résultat attendu |
| --- | --- | --- |
| 1 | P1, réservation : choix du patient **P1-E** (enfant) | Récapitulatif au **nom de P1-E** |
| 2 | Confirmer | Rendez-vous au nom de P1-E ; **SMS à P1** (Mailpit, `+2250700000001@sms.seneya.local`), aucun SMS à un autre numéro |
| 3 | P2 : appel d'API `POST /api/v1/appointments` avec le `patientId` de P1-E | `404` `appointment.patient_not_found` (existence non révélée) |
| 4 | **Remise en état** : annuler | Rendez-vous annulé |

### Mes rendez-vous, annulation, déplacement (CT-16-012, 014, 015, 016 ; étape 4)

| # | Action | Résultat attendu |
| --- | --- | --- |
| 1 | P1, **Mes rendez-vous** | Rendez-vous **à venir** puis **passés**, regroupés par personne (P1 et P1-E) ; carte avec statut en couleur, icône et mot |
| 2 | Ouvrir un rendez-vous | Détail : praticien, lieu, heure, tarif, « paiement sur place », conditions, boutons **Annuler**, **Déplacer**, **Ajouter au calendrier** |
| 3 | **Annuler** un rendez-vous **dans** le délai gratuit | Confirmation ; SMS d'annulation ; le rendez-vous passe en « Annulé » ; le créneau redevient réservable (fiche anonyme) |
| 4 | **Annuler** un rendez-vous **après** le délai gratuit (rendez-vous dans moins de 24 h) | **Avertissement du délai** affiché avant confirmation ; annulation acceptée, **aucun frais** (D5) |
| 5 | **Déplacer** : choisir un autre créneau (sélecteur de créneaux) puis confirmer | Rendez-vous déplacé (même code) ; SMS de déplacement ; ancien créneau libre |
| 6 | **Déplacement en échec (CT-16-016)** : P1 ouvre le sélecteur ; P2 réserve le créneau visé ; P1 confirme | « Ce créneau vient d'être pris » avec alternatives ; le rendez-vous **initial reste intact** |
| 7 | **Annulation par l'établissement (CT-16-015)** : `seed.secretary`, **Agenda**, ouvrir un rendez-vous, **Annuler** | Confirmation ; statut « Annulé » ; SMS au patient (Mailpit) ; annuler de nouveau : refus `appointment.invalid_transition` |
| 8 | **Remise en état** | Tous les rendez-vous créés annulés ; jeu D18 rétabli par `Seed` si besoin |

### SMS, rappels, échec d'envoi (CT-16-009, 010 ; étape 5)

| # | Action | Résultat attendu |
| --- | --- | --- |
| 1 | Réserver un rendez-vous **dans 2 h 30 environ** (créneau du jour, délai minimal 2 h) | SMS de confirmation immédiat |
| 2 | Attendre l'échéance du rappel « 2 h » (environ 30 minutes ; tâche périodique, à confirmer) | SMS de rappel dans Mailpit, **sans motif ni spécialité** ; notification de l'application correspondante (CT-16-009) |
| 3 | Réserver un rendez-vous **jeudi 9 h 30** | Le rappel « la veille 18 h » est planifié (vérifiable dans la table `scheduled_notifications`, requête du runbook) ; annuler le rendez-vous : le rappel passe à « annulé » (aucun SMS) ; déplacé : échéances replanifiées |
| 4 | **Échec (CT-16-010)** : activer le **mode échec** du simulateur SMS (prérequis 7) ; réserver | Aucun SMS ; **trois essais** espacés (journal de Notification) puis `notification.delivery-failed` (journal) et métrique de supervision incrémentée ; aucune donnée personnelle dans le journal |
| 5 | **Remise en état** : désactiver le mode échec, annuler les rendez-vous | Simulateur normal |

### Liste d'attente (CT-16-017 ; étape 6)

| # | Action | Résultat attendu |
| --- | --- | --- |
| 1 | P1 : fiche d'un praticien **sans créneau libre** (jeu D18) | « Aucun créneau disponible » et bouton **Me prévenir quand un créneau se libère** (à confirmer) |
| 2 | S'inscrire (fenêtre souhaitée facultative) | Inscription visible dans « Mes inscriptions » ; P2 est déjà inscrit **avant** P1 (jeu D18) |
| 3 | Un rendez-vous du praticien dans la fenêtre est **annulé** (`seed.secretary`) | **Offre au premier inscrit** (P2) : SMS avec le lien `/rendez-vous/offre/{offerId}` (Mailpit) et notification ; P1 n'a rien reçu |
| 4 | P2 ouvre le lien | Récapitulatif du créneau offert et de l'échéance de 30 minutes ; **Réserver** |
| 5 | P1 réserve le même créneau **avant** P2 (offre non exclusive) | P1 obtient le créneau ; P2 ouvre ensuite l'offre : « créneau pris » (`appointment.offer_taken`) |
| 6 | **Sans réservation pendant 30 minutes** (rejeu de test à horloge simulée ; en manuel, attendre l'échéance ou abaisser le délai par configuration, à confirmer) | L'offre passe au second inscrit |
| 7 | **Retrait** : P1, « Mes inscriptions », **Me retirer** | Inscription retirée ; plus d'offre pour P1 |
| 8 | **Remise en état** | Rendez-vous annulés, inscriptions retirées |

### Préférences et notifications (CT-16-019, 020 ; étape 5)

| # | Action | Résultat attendu |
| --- | --- | --- |
| 1 | P1, **Préférences de notification** | « Rappels » et « E-mails » (activés par défaut) ; mention que les **SMS de confirmation, d'annulation et de déplacement ne peuvent pas être désactivés** |
| 2 | Désactiver **Rappels**, enregistrer ; réserver un rendez-vous dans 2 h 30 | SMS de **confirmation** envoyé ; **aucun rappel** à l'échéance ; l'annulation envoie encore son SMS (CT-16-019) |
| 3 | **Notifications** | Liste : chaque SMS envoyé a sa notification de même contenu ; **Marquer comme lue** : la notification passe en lue |
| 4 | **Remise en état** : réactiver **Rappels** | Préférences d'origine |

### Calendrier (CT-16-018 ; étape 8)

| # | Action | Résultat attendu |
| --- | --- | --- |
| 1 | Web, détail d'un rendez-vous, **Ajouter au calendrier** | Fichier `.ics` téléchargé : titre « Rendez-vous Seneya », praticien, lieu, début et fin ; **ni motif ni acte** |
| 2 | Application (section « Campagne mobile ») | L'événement s'ouvre par l'application d'agenda ou le partage ; mêmes champs, sans motif ni acte |

### Agenda, blocage et suspension (CT-16-021, 022 ; étape 7)

| # | Action | Résultat attendu |
| --- | --- | --- |
| 1 | Portail pro, `seed.pro01`, **Agenda** : deux rendez-vous sur la plage du mercredi (jeu D18 ou réservés par P1) | Rendez-vous avec **statut en couleur, icône et mot** (« Confirmé »), « Patient » et le code, jamais de nom |
| 2 | **Gérer les disponibilités**, **Bloquer une période** couvrant les deux rendez-vous | **Refus** avec la **liste** des deux rendez-vous (RG-045) |
| 3 | Annuler les deux rendez-vous (pas-à-pas « Mes rendez-vous », étape 7), puis bloquer de nouveau | Blocage accepté ; créneaux retirés |
| 4 | **Remise en état** : lever le blocage | Créneaux rétablis |
| 5 | **Suspension (CT-16-022, API et tests seulement)** | Prouvée par les tests d'intégration ; en manuel, l'administrateur de plateforme suspend le praticien d'essai avec **annulation des rendez-vous à venir** : rendez-vous annulés, SMS, plus de réservation ; levée de la suspension en fin de cas |

### Écrans (CT-16-028 ; étape 8)

| # | Action | Résultat attendu |
| --- | --- | --- |
| 1 | Parcourir **réservation**, **Mes rendez-vous**, **liste d'attente**, **notifications**, **préférences**, **agenda** en `fr` puis en `en` (sélecteur de langue) | Libellés traduits, aucun message technique, états vides (« Aucun rendez-vous à venir ») et erreurs traduits ; rôles de la charte, boutons sans troncature |
| 2 | Largeur téléphone (F12, mode appareil) et largeur tablette | Écrans lisibles, sans recouvrement |

## Campagne mobile (téléphone réel en USB)

Elle couvre **CT-16-013** (hors connexion), **CT-16-018** (calendrier), **CT-16-028** (écrans mobiles), **CT-16-029** (enrôlement TOTP) et **CT-16-030** (clé d'accès). Procédure de mise en place **identique à celle de l'itération 15** ([cahier 15](iteration-15.md), « Campagne mobile », étapes 1 à 10) : téléphone en débogage USB, arrêt de k3s, pile Compose (sans `HEALTHY_KC_HOSTNAME`), rôle `healthy_appointment_system`, jeu de données par `Seed` avec `E2E__GatewayBaseUrl=http://localhost:5160` (volet réservation compris), redirections `adb reverse tcp:5160 tcp:5160` et `adb reverse tcp:8080 tcp:8080` (à refaire après chaque reconnexion), installation des applications Debug (`-p:HealthyDevHost=localhost`), P1 inscrite par code SMS. **Pour la clé d'accès** : l'hôte Keycloak doit être `localhost` (contexte sécurisé, par `adb reverse`) ou l'hôte de recette en TLS reconnu par le téléphone ; l'identifiant de partie de confiance du realm est l'hôte de Keycloak (voir `HEALTHY-Securite.md`, § 2.4).

### Application Patient (CT-16-013, 018, 028 ; P1)

| # | Action | Résultat attendu |
| --- | --- | --- |
| 1 | Fiche d'un praticien, choisir un acte et un créneau | Récapitulatif (moi ou proche, praticien, lieu, heure, tarif, « paiement sur place », conditions) ; confirmer : rendez-vous confirmé, SMS dans Mailpit |
| 2 | **Mes rendez-vous** | À venir puis passés, par personne ; détail, **Annuler**, **Déplacer**, **Ajouter au calendrier** |
| 3 | **Hors connexion (CT-16-013)** : fermer les rendez-vous, couper la Gateway fiche ouverte (le mode avion ne coupe pas `adb reverse` : voir les constats de méthode du cahier 15 : retirer la redirection de la Gateway **fiche ouverte**, puis rouvrir) | **Prochains rendez-vous** affichés avec le bandeau « Données du <date> » |
| 4 | Hors connexion, **Annuler** | Refus « Connexion nécessaire pour annuler » ; idem pour le déplacement |
| 5 | Rétablir la redirection, **Ajouter au calendrier** (CT-16-018) | Événement sans motif ni acte (titre « Rendez-vous Seneya », praticien, lieu, heure) ouvert par l'agenda du téléphone ou le partage |
| 6 | Notifications et préférences | Même contenu que le SMS ; SMS obligatoires signalés comme non désactivables |

### Seneya Pro (CT-16-021, 029, 030)

| # | Action | Résultat attendu |
| --- | --- | --- |
| 1 | Connexion de `seed.pro01`, onglet **Agenda**, vue **Semaine** | Rendez-vous en lecture : statut en couleur, icône et mot, « Patient » et le code |
| 2 | **Enrôlement TOTP sur téléphone (CT-16-029)** : compte neuf invité par e-mail (Mailpit) ; ouvrir l'e-mail d'invitation | L'e-mail décrit le **parcours nominal** : première connexion sur **ordinateur** au portail pro, QR code scanné par le téléphone |
| 3 | Sur le **téléphone** (page de configuration du TOTP, écran étroit), bouton **Ajouter à mon application d'authentification** | Le lien `otpauth://` ouvre l'application d'authentification avec le compte (émetteur `Seneya Pro`) ; la **clé à saisir** reste affichée en secours ; le code à 6 chiffres est accepté |
| 4 | **Clé d'accès (CT-16-030)** : après une connexion par mot de passe et TOTP (portail pro, ordinateur), accepter la **proposition d'enrôlement** d'une clé d'accès ; valider par l'empreinte du téléphone | Clé d'accès enregistrée sur le compte |
| 5 | Se déconnecter ; connexion au portail pro puis à Seneya Pro **par clé d'accès** (empreinte) | Connexion **sans mot de passe ni code TOTP** ; le claim `mfa_required` est satisfait (accès aux écrans réservés à l'administrateur d'établissement) |
| 6 | **Secours** : connexion par mot de passe puis TOTP | Fonctionne comme avant |
| 7 | **Retrait par le support** : la clé d'accès est retirée du compte (procédure du [RUNBOOKS](../../RUNBOOKS.md), « Retrait d'une clé d'accès ») | La connexion suivante repasse par mot de passe et TOTP ; action journalisée |
| 8 | Repli à consigner si la clé d'accès ne tient pas dans l'onglet personnalisé de Seneya Pro | Clé d'accès au portail pro seulement ; TOTP conservé pour Seneya Pro (risque du plan) |
| 9 | APK Release (job `mobile`) | Aucun trafic en clair (vérifié par le job) |

## Campagne

| CT | Date | Version testée | Testeur | Résultat | Anomalie | Commentaire |
| --- | --- | --- | --- | --- | --- | --- |
| (à renseigner pendant la campagne) | | | | | | |

## Anomalies

| Anomalie | CT | Constat | Cause | Correction | Statut |
| --- | --- | --- | --- | --- | --- |
| (aucune) | | | | | |

## Synthèse

Statut : **à jouer**. Cas automatisés : CT-16-003, 006, 011, 022 à 027. Cas manuels web : CT-16-001, 002, 004, 005, 007 à 010, 012, 014 à 021, 028. Cas manuels mobiles : CT-16-013, 018, 028, 029, 030. Décision : à prononcer par l'utilisateur à la clôture (revue de fin d'itération, CI de la PR verte).

Limites connues : paiement en ligne à l'itération 17 ; réservation et déplacement par le secrétariat, patients d'établissement (nom du patient dans l'agenda) à l'itération 18 ; aucun e-mail patient (préférence « E-mails » sans effet).
