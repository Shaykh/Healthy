# Cahier de recette - Iteration 16 : Réservation et notifications

Périmètre : réservation d'un créneau pour soi ou pour un proche (paiement sur place seulement), « Mes rendez-vous », annulation et déplacement par la patiente, liste d'attente et offres, SMS de confirmation, de rappel, d'annulation, de déplacement et d'offre (simulateur lu dans Mailpit) et notifications de l'application, préférences de rappel, ajout au calendrier, rendez-vous dans l'agenda du portail pro et de Seneya Pro avec annulation par l'établissement (RG-045 de bout en bout), suspension d'un praticien ou d'un établissement, retrait de l'ancien modèle de rendez-vous, enrôlement TOTP sur téléphone et clés d'accès WebAuthn du realm `professionals` (ANO-15-014).

Statut de la campagne : **à jouer** (cahier rédigé à la Task 2, puis aligné sur les écrans et le jeu livrés à la Task 11, avec l'assistance d'une IA : à relire). Statut « OK (local) » : test automatisé vert, résultat consigné dans la [note de réalisation](../implementation-notes/iteration-16.md) ; **le constat de la CI de la PR fait foi**, et il n'est pas encore fait. Les cas manuels restent « À jouer ».

## Principe

- Les cas **manuels** web (web patient, portail pro) sont joués **sur le cluster k3s de recette** ; les volets mobiles (application Patient, Seneya Pro) sur un **téléphone réel en USB** contre la pile Compose locale (section « Campagne mobile ») ; les SMS (simulateur) se lisent dans **Mailpit** ; les autres cas sont **automatisés**.
- Chaque cas cite l'exigence (US, règle de gestion, décision `D<n>`) et la tâche qui le livre.
- Statuts : **Auto**, **À jouer**, puis OK, KO, Non joué (avec justification).
- Les libellés entre guillemets ou en gras sont ceux **affichés en français** (relevés dans les fichiers de traduction) ; un libellé différent à l'écran est une anomalie.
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
4. **Jeu de données D18** (volet réservation du jeu `Seed`, par l'API de la Gateway, idempotent) : procédure du [RUNBOOKS](../../RUNBOOKS.md), « Volet réservation du jeu de recette (itération 16, D18) ». Contenu : tableau « Jeu de données » ci-dessous.
5. **Mot de passe des comptes professionnels** : `seed-pro-password-1` pour tous les comptes `seed.*@recette.seneya.local` ; patients par code SMS (simulateur de Keycloak, `GET /realms/patients/sms-simulator/messages?phone=…`).
6. **Poste** : Edge ou Chrome, deux profils ; outils de développement (F12, onglet Réseau) ; Mailpit ouvert dans un onglet.
7. **Simulateur SMS en mode échec** (CT-16-010) : `Sms__FailureMode=provider_error` sur `notification-api` ; procédure : [RUNBOOKS](../../RUNBOOKS.md), « Simulateur SMS en mode échec (recette) ».
8. **Téléphone** (CT-16-013, 018, 029, 030) : Android réel en USB, débogage USB, **biométrie déclarée** et **gestionnaire de clés d'accès** (compte Google), `adb`, JDK 21, charge de travail MAUI.

## Jeu de données (D18)

| Élément | Contenu |
| --- | --- |
| Patiente **P1** | `+2250700000001`, Aya Kouassi, avec une personne à charge : **Emma Kouassi** (notée P1-E) |
| Patient **P2** | `+2250700000002`, Moussa Ouedraogo, **non responsable** d'Emma |
| Rendez-vous futurs de P1 | Trois avec `seed.pro01` (Cabinet de pédiatrie Niangon), un par mercredi, « Consultation de pédiatrie » |
| Rendez-vous passé de P1 | Un avec **`seed.pro09`** (Polyclinique de Marcory), « Contrôle rapide (jeu de recette) » |
| Liste d'attente | P2 inscrit sur `seed.pro01` |
| Praticien pour réserver | `seed.pro07` (Clinique Les Palmiers), jeudi 9 h à 13 h |
| Sans paiement sur place | Centre médical Deux Plateaux, `seed.pro04`, vendredi 8 h à 12 h |
| Fiche **non publiée** | `seed.pro13` (Akissi Nguessan), « Cabinet non publié (jeu de recette) » en brouillon |
| Comptes de l'établissement 1 (Niangon) | `seed.secretary`, `seed.reception`, `seed.estadmin`, `seed.replacement` (`@recette.seneya.local`) |

Un numéro de patient est limité à **5 codes SMS par heure**. Le jeu n'a ni fenêtres en ligne superposées ni troisième patient : certains pas-à-pas créent une plage temporaire.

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
| CT-16-003 | Même demande renvoyée avec la même `Idempotency-Key` : un seul rendez-vous | US-031 c4 | 4 | Auto (API, intégration) | Tests | Tests d'API et d'intégration d'idempotence | OK (local) |
| CT-16-004 | Quatrième rendez-vous futur avec le même praticien refusé avec un message ; deux rendez-vous qui se chevauchent dans deux établissements refusés | US-031 c5, RG-035, D4 | 4 | Auto (intégration croisée) + Manuel | P1 | Tests d'intégration (contrainte `appointments_patient_no_overlap`, verrou par patient) ; pas-à-pas « Limites » | À jouer |
| CT-16-005 | Paiement en ligne refusé ; établissement sans paiement sur place : réservation indisponible avec le message prévu | D5 | 4 | Auto (API) + Manuel | P1 | Tests d'API (`appointment.payment_mode_unavailable`, `appointment.not_bookable`) ; pas-à-pas « Conditions et refus » | À jouer |
| CT-16-006 | Créneau devenu invalide entre l'affichage et la réservation (bloqué, délai minimal passé, plage non réservable en ligne, fiche dépubliée, praticien suspendu, identifiant falsifié) : refusé | D3, D8, D10, REV-15-005 | 4, 5 | Auto (intégration) | Tests | Tests d'intégration de revalidation | OK (local) |
| CT-16-007 | Réservation pour ma fille : rendez-vous à son nom, SMS à moi ; pour un patient dont je ne suis pas responsable : `404` | US-032, RG-043, RG-004, D7 | 4, 6 | Auto (API, intégration) + Manuel | P1, P2 | Tests d'API ; pas-à-pas « Proche » | À jouer |
| CT-16-008 | Conditions affichées avant la réservation (tarif, paiement sur place, délai d'annulation gratuite) | RG-036, D2, D13 | 4, 7, 8 | Auto (Vitest, Core) + Manuel | Anonyme, P1 | Specs Vitest, tests Core ; pas-à-pas « Conditions et refus » | À jouer |
| CT-16-009 | Rappels : rendez-vous jeudi 9 h 30, SMS mercredi 18 h puis 2 h avant, sans motif ni spécialité ; rendez-vous annulé : aucun rappel ; déplacé : rappels replanifiés | US-033 c1, c2, RG-039, D11 | 6 | Auto (intégration, horloge simulée) + Manuel (rappel « 2 h » sur un rendez-vous proche) | P1 | Tests d'intégration de planification ; pas-à-pas « SMS et rappels » | À jouer |
| CT-16-010 | Échec d'envoi : trois essais puis `notification.delivery-failed` et métrique | US-033 c3, D11 | 6 | Auto (intégration) + Manuel (simulateur en mode échec) | P1 | Tests d'intégration ; pas-à-pas « Échec d'envoi » | À jouer |
| CT-16-011 | Gabarits SMS : sans accents, 160 caractères au plus, sans motif ni spécialité, heure d'Abidjan | RG-039, RG-048 | 6 | Auto (Domain) | Tests | Tests de gabarits | OK (local) |
| CT-16-012 | Mes rendez-vous : les miens et ceux de mes enfants, à venir puis passés (web, application) | US-034 c1 | 4, 7, 8 | Auto (API, Vitest, Core) + Manuel | P1 | Tests d'API, Vitest, Core ; pas-à-pas « Mes rendez-vous » | À jouer |
| CT-16-013 | Application hors connexion : prochains rendez-vous en cache « Données du <date> » ; annulation refusée « Connexion nécessaire pour annuler » | US-034 c2, US-035 c3 | 8 | Auto (Core) + Manuel | P1 (téléphone) | Tests Core (cache daté, refus hors connexion) ; section « Campagne mobile » | OK (téléphone, 24/12/2026) |
| CT-16-014 | Annulation par la patiente avant et après le délai gratuit (avertissement affiché, aucun frais sans paiement en ligne) ; SMS ; période libérée, créneau de nouveau public | US-035, RG-036, D5 | 4, 6, 7 | Auto (intégration) + Manuel | P1 | Tests d'intégration ; pas-à-pas « Annulation » | À jouer |
| CT-16-015 | Annulation par l'établissement depuis l'agenda : SMS au patient ; transition interdite (annuler un rendez-vous annulé) : `appointment.invalid_transition` | RG-038, RG-041, D9 | 4, 7 | Auto (API) + Manuel | `seed.secretary` | Tests d'API ; pas-à-pas « Annulation par l'établissement » | À jouer |
| CT-16-016 | Déplacement : nouveau créneau pris entre-temps, échec et rendez-vous initial conservé ; déplacement réussi : ancien créneau libéré, SMS | US-036, RG-037, D3 | 4, 6, 7 | Auto (intégration) + Manuel | P1 | Tests d'intégration ; pas-à-pas « Déplacement » | À jouer |
| CT-16-017 | Liste d'attente : deux inscrits, créneau libéré, offre au premier ; sans réservation en 30 minutes, offre au second ; offre ouverte après réservation d'un autre : « créneau pris » ; inscription expirée ; retrait | US-037, RG-040, D12 | 5, 7 | Auto (intégration, horloge simulée) + Manuel | P1, P2 | Tests d'intégration ; pas-à-pas « Liste d'attente » | À jouer |
| CT-16-018 | Ajouter au calendrier : événement sans motif ni acte (application), fichier `.ics` (web) | US-038, D14 | 7, 8 | Auto (Core, Vitest) + Manuel | P1 | Tests Core et Vitest ; pas-à-pas « Calendrier » | OK sur téléphone (24/12/2026) ; web à jouer |
| CT-16-019 | Préférences : rappels désactivés, aucun rappel, confirmation et annulation toujours envoyées ; SMS obligatoires signalés comme non désactivables | US-045, RG-049 | 6, 7 | Auto (intégration) + Manuel | P1 | Tests d'intégration ; pas-à-pas « Préférences » | À jouer |
| CT-16-020 | Notifications de l'application : même information que le SMS ; marquer comme lue | US-046 | 6, 7 | Auto (API) + Manuel | P1 | Tests d'API ; pas-à-pas « Notifications » | À jouer |
| CT-16-021 | Agenda (portail pro, Seneya Pro) : rendez-vous avec statut en couleur, icône et mot, « Patient » et code ; blocage d'une plage avec deux rendez-vous refusé avec leur liste, puis accepté après leur annulation | US-041 c2, US-040, RG-045, D9 | 5, 7, 8 | Auto (intégration, Vitest) + Manuel | `seed.pro01`, `seed.secretary` | Tests d'intégration, Vitest ; pas-à-pas « Agenda et blocage » | À jouer |
| CT-16-022 | Suspension d'un praticien ou d'un établissement avec annulation demandée : rendez-vous à venir annulés, SMS ; sans annulation : plus de réservation, rendez-vous conservés | D10 | 5 | Auto (intégration) | Tests | Tests d'intégration des suspensions | OK (local) |
| CT-16-023 | Isolation : rendez-vous d'un établissement invisibles depuis un autre ; d'un patient invisibles d'un autre patient ; portée patient figée | D6 | 4 | Auto (intégration croisée, architecture) | Tests | `BookingRlsAndConstraintTests` (établissements, patients, portée système), `PatientContextArchitectureTests`, `BookingArchitectureTests` | OK (local) |
| CT-16-024 | Matrice des politiques des routes nouvelles (anonyme, patient, responsable, autre patient, praticien, secrétaire, accueil, autre établissement) ; égalité `x-policy` ; `Idempotency-Key` ; routes de la Gateway | POL-100, POL-102, POL-120, POL-150 à POL-152 | 4, 5, 6 | Auto (API, `ContractCoverageTests`, Gateway) | Tests | `ContractCoverageTests` (Appointment, Notification), `Healthy.Gateway.Tests` | OK (local) |
| CT-16-025 | Contrats d'événements : `appointment.booked`, `appointment.cancelled.v2`, `appointment.rescheduled.v2`, `appointment.slot-released`, `notification.delivery-failed` conformes à leur fiche (aucun téléphone, motif ni texte libre) | Catalogue § 6 | 4, 5, 6 | Auto (tests de contrat) | Tests | `PlatformEventContractTests`, `EventClassificationRulesTests` | OK (local) |
| CT-16-026 | Ancien modèle retiré : routes `/api/appointments/...` absentes, `legacy-endpoints.txt` réduite, aucun événement `Appointment*IntegrationEvent` ancien | D1 | 4 | Auto (`ContractCoverageTests`, architecture) | Tests | `ContractCoverageTests`, tests d'architecture | OK (local) |
| CT-16-027 | Parcours de bout en bout : recherche, fiche, réservation, confirmation, Mes rendez-vous, déplacement, annulation, offre à l'inscrit | US-031 à US-037 | 10 | Auto (E2E) | Test | `BookingJourneyE2ETests` (job `e2e`) | OK (local) |
| CT-16-028 | Écrans (réservation, Mes rendez-vous, liste d'attente, notifications, préférences, agenda) lisibles, états vides et erreurs traduits, `fr` et `en`, web et téléphone | Spécifications § 5, D13 | 7, 8 | Manuel | P1, `seed.secretary` | Pas-à-pas « Écrans » ; section « Campagne mobile » | OK sur téléphone (24/12/2026, `fr`) ; web et `en` à jouer |
| CT-16-029 | Enrôlement TOTP sur téléphone : bouton « Ajouter à mon application d'authentification » ouvre l'application avec le compte ; clé en secours ; e-mail d'invitation décrivant le parcours par ordinateur | ANO-15-014, D15 | 9 | Auto (rendu du gabarit) + Manuel (téléphone en USB) | `seed.estadmin` (nouveau compte invité) | Tests du gabarit de page et d'e-mail ; section « Campagne mobile » | OK sur téléphone (24/12/2026) ; e-mail d'invitation à relire |
| CT-16-030 | Clé d'accès : enrôlement après une connexion par mot de passe et TOTP ; connexion suivante au portail pro et à Seneya Pro par l'empreinte, sans TOTP, claim `mfa_required` satisfait ; secours par mot de passe et TOTP ; clé retirée par le support | ANO-15-014, D16 | 9 | Auto (export du realm, fournisseur) + Manuel (téléphone en USB, ordinateur) | `seed.estadmin` | Tests de configuration du realm ; section « Campagne mobile » | OK sur téléphone (24/12/2026) ; retrait par le support à jouer |
| CT-16-031 | « Mot de passe oublié » d'un compte avec TOTP : le code est demandé avant le nouveau mot de passe | D16, sécurité § 2.4 | 9 | Auto (Keycloak) + Manuel | `pro-estab-admin` | `ResetPasswordMfaIT` ; « Campagne mobile », clé d'accès, étape 8 | OK (24/12/2026) |
| CT-16-032 | Compte connecté par mot de passe seul qui devient administrateur d'établissement : sessions fermées, portail pro avec bandeau de reconnexion | Sécurité § 2.4 | 9, 10 | Auto (E2E, Keycloak, Staff) + Manuel | Compte professionnel neuf | `SecondFactorSessionE2ETests`, `SecondFactorPathsIT`, `KeycloakProfessionalIdentityAdminTests` ; pas-à-pas « Sessions fermées » | À jouer |
| CT-16-033 | Retrait d'un second facteur : trace d'administration (auteur, compte, date, adresse IP, sans contenu) | Sécurité § 7 | 9 | Auto (Keycloak) + Manuel | Support | `ProRealmConfigurationIT`, `SupportRemovalAuditIT` ; pas-à-pas « Trace d'administration » | À jouer |
| CT-16-034 | Copie hors connexion chiffrée, sans acte ni motif, à jour après un déplacement fait dans l'application | US-034 c2, REV-15-007 | 8 | Auto (Core) + Manuel | P1 (téléphone) | `AppointmentSecureCacheTests`, `AppointmentLocalTests`, `AppointmentCacheUpdateTests` ; « Campagne mobile », application Patient, étapes 7 et 8 | OK (24/12/2026) |
| CT-16-035 | Compte supprimé (et proche sans autre responsable) : rendez-vous à venir annulés, créneaux libérés, inscriptions closes, motifs effacés ; proche qui garde un responsable : inchangé | US-006, REV-16-009 | 5 | Auto (intégration) | Tests | `ReviewFixesTests`, `BookingApiTests`, `AccountDeletionTests` (Patient) | OK (local) |
| CT-16-036 | Motif d'annulation visible par le patient ou son responsable et par l'établissement, dans le détail d'un rendez-vous annulé seulement ; absent des listes, de l'agenda et du SMS | V11, REV-16-011 | 4, 7, 8 | Auto (API, Vitest, Core) + Manuel | P1, `seed.secretary` | Annuler avec un motif, ouvrir le détail (web, application), puis le rendez-vous dans l'agenda du portail pro | À jouer |
| CT-16-037 | Consentement au traitement retiré : recherche possible, réservation refusée avec un lien pour le rétablir ; rétabli : réservation acceptée | US-005 c1, RG-009 | 4, 7, 8 | Auto + Manuel | P1 | Mes consentements, retirer, réserver, rétablir, réserver (web et application) | À jouer |
| CT-16-038 | Profil sans sexe (soi ou proche) : réservation refusée, champ à compléter indiqué | US-003 c1, RG-005 | 4, 7, 8 | Auto + Manuel | P1 | Profil incomplet, réserver, compléter, réserver | À jouer |
| CT-16-039 | Suppression du compte avec un rendez-vous à venir : proposition de l'annuler d'abord, effet annoncé | US-006 c2 | 7, 8 | Auto + Manuel | P1 | Mon compte, supprimer | À jouer |

## Pas-à-pas des cas manuels

Les pas-à-pas ci-dessous donnent les actions et les résultats attendus ; les libellés sont ceux des écrans livrés, en français.

### Conditions et refus (CT-16-005, 006, 008 ; étape 1)

| # | Action | Résultat attendu |
| --- | --- | --- |
| 1 | Web patient, **sans connexion** : fiche de `seed.pro07`, choisir un acte puis un créneau | « Conditions de réservation » avant toute réservation : tarif, paiement sur place, délai d'annulation gratuite (CT-16-008) |
| 2 | **Réserver ce créneau** | « La réservation demande de vous connecter. » |
| 3 | Fiche de `seed.pro04` (Centre médical Deux Plateaux) | « Réservation en ligne bientôt disponible pour cet établissement. » ; aucun créneau réservable (CT-16-005) |
| 4 | Fiche **non publiée** de `seed.pro13` (identifiant : claim `professional_id` de son jeton) : adresse web de la fiche, puis `GET /api/v1/slots?professionalId=…&actId=…` | « Cette fiche n'existe pas ou n'est plus publiée. » ; liste de créneaux vide (CT-16-006) |
| 5 | Appel d'API `POST /api/v1/appointments` avec `paymentMode = online` (outil de développement, jeton de P1) | `409` `appointment.payment_mode_unavailable` (CT-16-005) |

### Réservation (CT-16-001, 002 ; étape 2 et 3)

Profils : P1 (navigateur A), P2 (navigateur B), `seed.pro07` (portail pro). P1 a déjà trois rendez-vous avec `seed.pro01` : réserver avec `seed.pro07`.

| # | Action | Résultat attendu |
| --- | --- | --- |
| 1 | P1 connectée, fiche de `seed.pro07`, créneau du jeudi, **Réserver ce créneau** | « Récapitulatif du rendez-vous » : personne, praticien, lieu, date et heure, tarif, « Paiement sur place », « Conditions d’annulation » |
| 2 | **Confirmer le rendez-vous** | « Rendez-vous confirmé, code RV-XXXXXX. » |
| 3 | Mailpit, boîte `+2250700000001@sms.seneya.local` | SMS de confirmation : code, praticien, site, date et heure d'Abidjan ; **sans accent**, 160 caractères au plus, **sans motif ni spécialité** (CT-16-002, 011) |
| 4 | Application ou web, **Notifications** | Notification de même contenu ; marquer comme lue |
| 5 | Portail pro, `seed.pro07`, **Agenda**, semaine du rendez-vous | Rendez-vous avec statut en couleur, icône et mot, « Patient » et le code (CT-16-002, 021) |
| 6 | **Concurrence (CT-16-001)** : P1 (A) et P2 (B) ouvrent le récapitulatif du **même** créneau libre ; P1 confirme, **puis** P2 confirme | P2 : « Ce créneau vient d’être pris. » et « Créneaux suivants » (trois au plus) ; un seul rendez-vous existe pour ce créneau |
| 7 | **Remise en état** : annuler le rendez-vous créé (pas-à-pas « Annulation ») | Rendez-vous annulé |

### Limites (CT-16-004 ; étape 2)

| # | Action | Résultat attendu |
| --- | --- | --- |
| 1 | P1 a déjà **trois** rendez-vous futurs avec `seed.pro01` ; réserver un quatrième créneau | « La limite de 3 rendez-vous à venir avec ce praticien est atteinte. … » ; `appointment.too_many_upcoming` |
| 2 | `seed.pro07` crée une plage temporaire un **mercredi** à l'heure d'un rendez-vous de P1 avec `seed.pro01` ; P1 réserve ce créneau | « Cette personne a déjà un rendez-vous à la même heure. » ; `appointment.patient_overlap` (deux établissements) |
| 3 | **Remise en état** : supprimer la plage temporaire | Plages du jeu seules |

### Proche (CT-16-007 ; étape 2)

| # | Action | Résultat attendu |
| --- | --- | --- |
| 1 | P1, réservation : choix de **Emma Kouassi** | Récapitulatif au **nom de P1-E** |
| 2 | Confirmer | Rendez-vous au nom de P1-E ; **SMS à P1** (Mailpit, `+2250700000001@sms.seneya.local`), aucun SMS à un autre numéro |
| 3 | P2 : appel d'API `POST /api/v1/appointments` avec le `patientId` de P1-E | `404` `appointment.patient_not_found` (existence non révélée) |
| 4 | **Remise en état** : annuler | Rendez-vous annulé |

### Mes rendez-vous, annulation, déplacement (CT-16-012, 014, 015, 016 ; étape 4)

| # | Action | Résultat attendu |
| --- | --- | --- |
| 1 | P1, **Mes rendez-vous** | « À venir » et « Passés et annulés » (dont `seed.pro09`), filtre « Pour qui » ; statut en couleur, icône et mot |
| 2 | **Voir le détail** | Praticien, lieu, heure, tarif, paiement sur place, conditions ; **Annuler le rendez-vous**, **Déplacer**, **Ajouter au calendrier** |
| 3 | **Annuler le rendez-vous** puis **Confirmer l’annulation**, **dans** le délai gratuit (motif facultatif : ne rien saisir de médical) | SMS d'annulation ; rendez-vous annulé ; créneau de nouveau réservable |
| 4 | Annuler un rendez-vous **après** le délai gratuit (dans moins de 24 h) | « Le délai d’annulation sans frais est dépassé. … » ; annulation acceptée, **aucun frais** (D5) |
| 5 | **Déplacer**, « Choisir un nouveau créneau », **Confirmer le déplacement** | Même code ; SMS de déplacement ; ancien créneau libre |
| 6 | **Déplacement en échec (CT-16-016)** : P1 ouvre le sélecteur ; P2 réserve le créneau visé ; P1 confirme | « Ce créneau vient d’être pris. » ; « Votre rendez-vous initial est conservé. » |
| 7 | **Annulation par l'établissement (CT-16-015)** : `seed.secretary`, **Agenda**, **Détail** d'un rendez-vous de `seed.pro01`, **Annuler le rendez-vous** et confirmer | « Rendez-vous annulé. » ; SMS au patient ; plus de bouton d'annulation. Le refus `appointment.invalid_transition` se vérifie par l'API |
| 8 | **Remise en état** | Tous les rendez-vous créés annulés ; jeu D18 rétabli par `Seed` si besoin |

### SMS, rappels, échec d'envoi (CT-16-009, 010 ; étape 5)

| # | Action | Résultat attendu |
| --- | --- | --- |
| 1 | `seed.pro07` crée une plage temporaire du jour ; P1 réserve un créneau **dans 2 h 30 environ** | SMS de confirmation |
| 2 | Attendre l'échéance du rappel « 2 h » (tâche toutes les 15 secondes) | SMS de rappel dans Mailpit, **sans motif ni spécialité**, et notification correspondante (CT-16-009) |
| 3 | Réserver un rendez-vous **jeudi 9 h 30** | Le rappel « la veille 18 h » est planifié (table `ScheduledNotifications`, requête du [RUNBOOKS](../../RUNBOOKS.md), « Rappels et SMS en échec ») ; annuler le rendez-vous : le rappel passe à « annulé » (aucun SMS) ; déplacé : échéances replanifiées |
| 4 | **Échec (CT-16-010)** : activer le mode échec (prérequis 7) ; réserver | Aucun SMS ; trois essais puis statut `failed` après environ 6 minutes, `notification.delivery-failed` et métrique `notification.delivery.failed` ; aucune donnée personnelle dans le journal |
| 5 | **Remise en état** : désactiver le mode échec, annuler les rendez-vous | Simulateur normal |

### Liste d'attente (CT-16-017 ; étape 6)

| # | Action | Résultat attendu |
| --- | --- | --- |
| 1 | P1 : fiche de `seed.pro06` (aucune plage) | « Aucun créneau disponible sur cette période. » et **Me prévenir quand un créneau se libère** ; si le bouton manque, le signaler |
| 2 | **M’inscrire**, puis « Mes inscriptions » | Inscription visible |
| 3 | `seed.secretary` annule un rendez-vous de P1 avec `seed.pro01` | **Offre à P2** (déjà inscrit) : SMS avec le lien `/rendez-vous/offre/{offerId}` et notification ; P1, qui libère le créneau, n'en reçoit pas |
| 4 | P1 réserve ce créneau **avant** P2 (offre non exclusive), puis P2 ouvre le lien | « Ce créneau a déjà été réservé. » |
| 5 | Libérer de nouveau le créneau ; P2 ouvre la nouvelle offre | « Un créneau s’est libéré », échéance de 30 minutes ; la réservation réussit |
| 6 | Passage au second inscrit après 30 minutes | **Automatique seulement** (tests à horloge simulée) : le délai n'est pas configurable et le jeu n'a pas de troisième patient |
| 7 | P1, « Mes inscriptions », **Me retirer** | Inscription retirée |
| 8 | **Remise en état** : annuler les rendez-vous, retirer les inscriptions, relancer `Seed` | Jeu rétabli |

### Préférences et notifications (CT-16-019, 020 ; étape 5)

| # | Action | Résultat attendu |
| --- | --- | --- |
| 1 | P1, « Préférences de notification » | « Rappels par SMS (la veille et 2 h avant le rendez-vous) » ; « SMS toujours envoyés » et « Ces SMS ne peuvent pas être désactivés. » ; **aucune ligne e-mail** |
| 2 | Désactiver les rappels, **Enregistrer** ; réserver un rendez-vous dans 2 h 30 | SMS de **confirmation** envoyé ; **aucun rappel** à l'échéance ; l'annulation envoie encore son SMS (CT-16-019) |
| 3 | **Notifications** | Liste : chaque SMS envoyé a sa notification de même contenu ; **Marquer comme lue** : la notification passe en lue ; « Voir le rendez-vous » ou « Voir l’offre » ouvre la cible |
| 4 | **Remise en état** : réactiver les rappels | Préférences d'origine |

### Calendrier (CT-16-018 ; étape 8)

| # | Action | Résultat attendu |
| --- | --- | --- |
| 1 | Web, détail d'un rendez-vous, **Ajouter au calendrier** | Fichier `.ics` téléchargé : titre « Rendez-vous Seneya », praticien, lieu, début et fin ; **ni motif ni acte** |
| 2 | Application (section « Campagne mobile ») | L'événement s'ouvre par l'application d'agenda ou le partage ; mêmes champs, sans motif ni acte |

### Agenda, blocage et suspension (CT-16-021, 022 ; étape 7)

| # | Action | Résultat attendu |
| --- | --- | --- |
| 1 | P1 a un rendez-vous avec `seed.pro01` un mercredi ; P2 en réserve un autre la même matinée. Portail pro, `seed.pro01`, **Agenda** | Deux rendez-vous avec statut en couleur, icône et mot, « Patient » et le code, jamais de nom |
| 2 | **Gérer les disponibilités**, **Ajouter un blocage** couvrant les deux rendez-vous | **Refus** : « Rendez-vous à traiter avant de bloquer cette période : » et la liste (RG-045) |
| 3 | `seed.secretary` annule les deux rendez-vous, puis bloquer de nouveau | Blocage accepté ; créneaux retirés |
| 4 | **Remise en état** : **Lever le blocage**, relancer `Seed` | Créneaux rétablis |
| 5 | **Suspension (CT-16-022, API et tests seulement)** | Prouvée par les tests d'intégration ; en manuel, l'administrateur de plateforme suspend le praticien d'essai avec **annulation des rendez-vous à venir** : rendez-vous annulés, SMS, plus de réservation ; levée de la suspension en fin de cas |

### Écrans (CT-16-028 ; étape 8)

| # | Action | Résultat attendu |
| --- | --- | --- |
| 1 | Parcourir **réservation**, **Mes rendez-vous**, **liste d'attente**, **notifications**, **préférences**, **agenda** en `fr` puis en `en` (sélecteur de langue) | Libellés traduits, aucun message technique, états vides (« Aucun rendez-vous à venir ») et erreurs traduits ; rôles de la charte, boutons sans troncature |
| 2 | Largeur téléphone (F12, mode appareil) et largeur tablette | Écrans lisibles, sans recouvrement |

### Sessions fermées (CT-16-032)

| # | Action | Résultat attendu |
| --- | --- | --- |
| 1 | Compte professionnel neuf, vérifié, sans TOTP, connecté au portail pro par mot de passe | Connecté |
| 2 | Créer un établissement (le compte devient administrateur) | Dans les 5 minutes au plus : « Votre session est terminée. Reconnectez-vous pour continuer : une double authentification peut vous être demandée. » |
| 3 | **Se reconnecter** | Enrôlement du TOTP demandé ; retour à la page en cours |
| 4 | Ouvrir de nouveau une invitation déjà acceptée | « Invitation déjà acceptée. » et « Ouvrir mon établissement » |

### Trace d'administration (CT-16-033)

| # | Action | Résultat attendu |
| --- | --- | --- |
| 1 | Sur un compte d'essai, retirer le TOTP selon le [RUNBOOKS](../../RUNBOOKS.md), « Téléphone perdu d'un professionnel » | Identifiant retiré, sessions fermées |
| 2 | Lire les événements d'administration du realm `professionals` | Auteur, compte, date, adresse IP ; aucun contenu. En recette, noter si l'adresse IP est interne au cluster |
| 3 | Consigner à la main | Ligne au registre ; la base Keycloak n'est pas persistante : la trace se perd à la recréation |

## Campagne mobile (téléphone réel en USB)

Elle couvre **CT-16-013** (hors connexion), **CT-16-018** (calendrier), **CT-16-028** (écrans mobiles), **CT-16-029** (enrôlement TOTP) et **CT-16-030** (clé d'accès). Procédure de mise en place **identique à celle de l'itération 15** ([cahier 15](iteration-15.md), « Campagne mobile », étapes 1 à 10) : téléphone en débogage USB, arrêt de k3s, pile Compose (sans `HEALTHY_KC_HOSTNAME`), rôle `healthy_appointment_system`, jeu de données par `Seed` avec `E2E__GatewayBaseUrl=http://localhost:5160` (volet réservation compris), redirections `adb reverse tcp:5160 tcp:5160` et `adb reverse tcp:8080 tcp:8080` (à refaire après chaque reconnexion), installation des applications Debug (`-p:HealthyDevHost=localhost`), P1 inscrite par code SMS. **Pour la clé d'accès** : l'hôte Keycloak doit être `localhost` (contexte sécurisé, par `adb reverse`) ou l'hôte de recette en TLS reconnu par le téléphone ; l'identifiant de partie de confiance du realm est l'hôte de Keycloak (voir `HEALTHY-Securite.md`, § 2.4).

### Application Patient (CT-16-013, 018, 028 ; P1)

| # | Action | Résultat attendu |
| --- | --- | --- |
| 1 | Fiche de `seed.pro07`, choisir un acte et un créneau | « Récapitulatif » (personne, praticien, lieu, heure, tarif, « Paiement sur place. ») ; **Confirmer le rendez-vous** : « Rendez-vous confirmé », SMS dans Mailpit |
| 2 | **Mes rendez-vous** | À venir puis passés, par personne ; détail, **Annuler le rendez-vous**, **Déplacer**, **Ajouter à mon calendrier**, **Partager la fiche du praticien** |
| 3 | **Hors connexion (CT-16-013)** : fermer les rendez-vous, couper la Gateway fiche ouverte (le mode avion ne coupe pas `adb reverse` : voir les constats de méthode du cahier 15 : retirer la redirection de la Gateway **fiche ouverte**, puis rouvrir) | **Prochains rendez-vous** affichés avec « Données du <date> » ; appareil déverrouillé sans serveur : « Mes rendez-vous (hors connexion) » |
| 4 | Hors connexion, ouvrir un rendez-vous | « Connexion nécessaire pour annuler » et « Connexion nécessaire pour déplacer » |
| 5 | Rétablir la redirection, **Ajouter à mon calendrier** (CT-16-018) | Événement sans motif ni acte (titre « Rendez-vous Seneya », praticien, lieu, heure) ouvert par l'agenda du téléphone ou le partage |
| 6 | Notifications et préférences (« Recevoir les rappels de rendez-vous ») | Même contenu que le SMS ; aucune ligne e-mail |
| 7 | **CT-16-034** : en ligne, ouvrir « Mes rendez-vous », **Déplacer** un rendez-vous, puis couper la Gateway et rouvrir | La copie montre la **nouvelle** heure seulement ; ni acte, ni motif, ni montant |
| 8 | Se déconnecter, se reconnecter, sans Gateway pour la liste | La copie précédente est effacée |

### Seneya Pro (CT-16-021, 029, 030)

| # | Action | Résultat attendu |
| --- | --- | --- |
| 1 | Connexion de `seed.pro01`, onglet **Agenda**, vue **Semaine** | Rendez-vous en lecture : statut en couleur, icône et mot, « Patient » et le code |
| 2 | Compte neuf invité par e-mail (Mailpit) : ouvrir l'invitation | L'e-mail décrit le parcours nominal : première connexion sur **ordinateur**, QR code scanné par le téléphone |

#### TOTP et clé d'accès sur téléphone (CT-16-029, 030, 031)

Préalable : pile locale avec Keycloak **recréé** (`docker compose up -d --build --force-recreate keycloak` ; un realm existant n'est pas réimporté, voir le [RUNBOOKS](../../RUNBOOKS.md), « Réimport des realms Keycloak ») ; téléphone en USB, verrouillage par empreinte, Chrome à jour ; `HEALTHY_KC_HOSTNAME` par défaut.

| # | Action | Résultat attendu |
| --- | --- | --- |
| 1 | `adb reverse` pour les ports 8080, 4202, 5160 et 8025 | `adb reverse --list` montre les quatre |
| 2 | Chrome du téléphone : `http://localhost:4202`, `pro-estab-admin` / `pro-dev-password` (compte sans TOTP ; sinon le retirer) | Page d'enrôlement aux couleurs Seneya, **Ajouter à mon application d’authentification**, clé en secours, QR code |
| 3 | Toucher le bouton, revenir, saisir le code | L'application d'authentification propose « Seneya Pro » ; puis « Ajouter une clé d’accès (facultatif) » avec « Annuler » |
| 4 | **Enregistrer**, empreinte, nommer la clé | Retour au portail, connecté |
| 5 | Se déconnecter, choisir la clé d'accès, empreinte | Connecté sans mot de passe ni TOTP |
| 6 | Seneya Pro (APK Debug, `-p:HealthyDevHost=localhost`), clé d'accès puis empreinte | Retour dans l'application, agenda |
| 7 | Secours : identifiant et mot de passe | Code TOTP demandé, puis connecté, sans nouvelle proposition sur ce navigateur |
| 8 | **Mot de passe oublié** (CT-16-031), lien lu dans Mailpit | Code TOTP demandé avant le nouveau mot de passe |
| 9 | Retrait de la clé par le support ([RUNBOOKS](../../RUNBOOKS.md), « Téléphone perdu d'un professionnel ») | Connexion suivante par mot de passe et TOTP |
| 10 | APK Release (job `mobile`) | Aucun trafic en clair |

**Repli** : si à l'étape 6 la clé n'est pas proposée ou échoue alors que l'étape 5 réussit, consigner : clé d'accès au portail pro seulement, TOTP dans Seneya Pro.

**Recette** : le téléphone doit reconnaître le certificat de `auth.recette.seneya.local` ; le realm `professionals` du cluster doit être réimporté.

## Campagne

| CT | Date | Version testée | Testeur | Résultat | Anomalie | Commentaire |
| --- | --- | --- | --- | --- | --- | --- |
| CT-16-013 | 24/12/2026 | branche `iteration/16_reservation`, `f0ed6346`, pile locale, APK Debug | Utilisateur | OK |  | Liste datée, relue après redémarrage de l'application ; annulation et déplacement refusés hors connexion |
| CT-16-018 | 24/12/2026 | branche `iteration/16_reservation`, `f0ed6346`, pile locale, APK Debug | Utilisateur | OK (téléphone) |  | Événement ouvert dans l'agenda du téléphone |
| CT-16-028 | 24/12/2026 | branche `iteration/16_reservation`, `f0ed6346`, pile locale, APK Debug | Utilisateur | OK (téléphone, `fr`) | ANO-16-001 | Réservation, trois rendez-vous au plus, annulation, déplacement, notifications, préférences ; agenda de Seneya Pro : « Patient » et code |
| CT-16-029 | 24/12/2026 | branche `iteration/16_reservation`, `f0ed6346`, pile locale, APK Debug | Utilisateur | OK (téléphone) |  | Le bouton ouvre l'application d'authentification avec « Seneya Pro » |
| CT-16-030 | 24/12/2026 | branche `iteration/16_reservation`, `f0ed6346`, pile locale, APK Debug | Utilisateur | OK (téléphone) |  | Clé d'accès acceptée dans Chrome et dans Seneya Pro : repli inutile. Étape 9 (retrait par le support) non jouée |
| CT-16-031 | 24/12/2026 | branche `iteration/16_reservation`, `f0ed6346`, pile locale, APK Debug | Utilisateur | OK |  | Code TOTP demandé avant le nouveau mot de passe |
| CT-16-034 | 24/12/2026 | branche `iteration/16_reservation`, `f0ed6346`, pile locale, APK Debug | Utilisateur | OK | ANO-16-002 | Nouvelle heure seule dans la copie ; après déconnexion, ni rendez-vous, ni code, ni session dans le stockage de l'application |

Téléphone : Xiaomi M2007J20CG, Android 12, Chrome 159.

## Anomalies

| Anomalie | CT | Constat | Cause | Correction | Statut |
| --- | --- | --- | --- | --- | --- |
| ANO-16-001 | CT-16-028 | Serveur injoignable et aucune copie locale : « Mes rendez-vous » affiche « aucun rendez-vous » | L'état vide ne distingue pas « rien à venir » de « rien de connu » | Message propre à l'absence de copie | Corrigé (tests Core) ; à revoir sur téléphone |
| ANO-16-002 | CT-16-034 | Après déconnexion, la dernière recherche et les favoris restent sur le téléphone | Cache de l'annuaire non effacé à la déconnexion | Effacement à la déconnexion | Corrigé (tests Core) ; à revoir sur téléphone |
| ANO-16-003 | Jeu `Seed` | Recherche d'un praticien sur deux sites : un site sans créneau peut être retenu ; le jeu échoue (« tooEarly ») | Choix du site par son nom, sans tenir compte de la prochaine disponibilité | Choix par disponibilité ou par distance selon le tri | Corrigé (intégration Directory), vérifié sur pile neuve le 24/12/2026 |
| ANO-16-004 | Jeu `Seed` | Échec au-delà de 5 minutes d'exécution | Jeton d'administration demandé une seule fois | Renouvellement du jeton | Corrigé (tests unitaires), vérifié sur pile neuve le 24/12/2026 |
| ANO-16-005 | CT-16-028 (web) | Web patient, connecté : le menu s'étale sur quatre lignes | Deux navigations de largeur égale, trois liens ajoutés à l'itération 16 | Écrans du compte regroupés dans un menu « Mon compte » ; navigation sous la première ligne sur écran étroit | Corrigé (Vitest, captures à trois largeurs) ; validé par l'utilisateur le 25/12/2026 |

## Synthèse

Statut : **en cours** ; campagne mobile jouée le 24/12/2026 (7 cas, réserves au tableau « Campagne »), cas web à jouer. Cas automatisés (verts en local, CI de la PR à constater) : CT-16-003, 006, 011, 022 à 027, 035. Cas manuels web : CT-16-001, 002, 004, 005, 007 à 010, 012, 014 à 021, 028, 032, 033, 036 à 039. Reste à jouer après la campagne mobile : retrait d'une clé d'accès par le support (CT-16-030, étape 9), écrans en anglais (CT-16-028), e-mail d'invitation (CT-16-029). Décision : à prononcer par l'utilisateur à la clôture (revue de fin d'itération, CI de la PR verte).

Limites connues : paiement en ligne à l'itération 17 ; réservation et déplacement par le secrétariat, patients d'établissement (nom du patient dans l'agenda) à l'itération 18 ; aucun e-mail patient (préférence e-mail masquée) ; aucun rejeu d'un envoi en échec.
