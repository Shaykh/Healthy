# Cahier de recette - Iteration 17 : Paiement en ligne

Périmètre : réservation avec paiement en ligne (simulateur d'agrégateur), retenue de 15 minutes, confirmation après vérification, échec et nouvel essai, paiement tardif, montant et modes proposés, « Mes paiements », remboursements automatiques et manuels, « Paiements » au portail pro, supervision au back-office, rendez-vous vus par le support, menu du web patient sur petit écran, application Patient et Seneya Pro.

Statut de la campagne : **jouée** le 29/12/2026 (blocs 1 à 8, applications Patient et Seneya Pro sur téléphone) ; volet cluster k3s après la fusion. Résultat et décision : [Synthèse](#synthèse). Cahier rédigé avec l'assistance d'une IA : à relire.

## Principe

- **Où jouer** : campagne web sur la **pile Compose locale** ; volets mobiles sur un **téléphone réel en USB** contre la même pile ; cluster k3s **après la fusion**.
- Chaque cas cite l'exigence et la tâche qui le livre. Statuts : **À jouer**, puis OK, KO, Non joué (avec justification).
- **Données fictives** seulement ; aucun vrai numéro payeur, aucune carte réelle. Aucun agrégateur réel n'est branché.
- Résultat d'un cas : une ligne au tableau « Campagne » ; un écart : une ligne au tableau « Anomalies ».

## Points d'attention (à lire avant de commencer)

1. **Interrupteur** : le paiement en ligne est désactivé par défaut (`Booking:OnlinePaymentEnabled`) ; la campagne le joue **activé**, sauf CT-17-009. Couper (terminal WSL, dans la copie du dépôt) : `HEALTHY_ONLINE_PAYMENT_ENABLED=false docker compose -f docker-compose.yml -f docker-compose.full.yml up -d appointment-api directory-api` ; réactiver avec `=true`.
2. **Simulateur** : le résultat d'un paiement dépend du **numéro payeur** (succès, refus, sans réponse, succès tardif, remboursement refusé). Numéros payeurs fictifs : succès `+2250700001000`, refus `+2250700001001`, sans réponse `+2250700001002`, succès tardif `+2250700001003` (16 minutes), remboursement refusé `+2250700001004`, notification perdue `+2250700001005`.
3. **Retenue de 15 minutes** : les cas d'expiration et de paiement tardif demandent d'attendre ; ils sont regroupés au bloc 4.
4. **Rattrapage** : toutes les 2 minutes ; « en attente depuis plus de 30 minutes » ne se joue à la main que sur le paiement ancien du jeu (D19).
5. **Heure d'Abidjan** (UTC+0) : en hiver le poste a une heure d'avance, en été deux.
6. **Effets différés** : SMS, confirmation et remboursement arrivent après quelques secondes ; recharger avant de conclure.
7. **Codes de connexion** et **limite de débit** : voir le [cahier 16](iteration-16.md#points-dattention-à-lire-avant-de-commencer).
8. **TOTP** : aucune remise en état ne doit dépendre d'une commande bloquée par un TOTP enregistré pendant la campagne. Charger le jeu **avant** les connexions à second facteur. La connexion de X (`platform-admin`) au back-office enregistre un TOTP, qui bloque ensuite tout rechargement du jeu (message explicite) : pour recharger, retirer l'identifiant `otp` de ce compte (console Keycloak, realm `professionals`, **Users**, **Credentials**). Aucune remise en état de ce cahier ne demande de recharger. Laisser `HEALTHY_PAYMENT_HOLD_MINUTES` et `HEALTHY_SIMULATOR_LATE_SUCCESS_SECONDS` non posées (15 minutes et 960 secondes).

## Avant de commencer (pile locale)

### Adresses

| Application | Adresse | Sert à |
| --- | --- | --- |
| Web patient | `http://localhost:4201` | patients |
| Portail pro | `http://localhost:4202` | facturation de l'établissement, agenda |
| Back-office | `http://localhost:4300` | supervision, assistance |
| Mailpit | `http://localhost:8025` | lire les SMS simulés |
| Keycloak (console) | `http://localhost:8080/admin` | comptes |
| Gateway (état) | `http://localhost:5160/health` | doit répondre 200 |

La base et le rôle de Payment sont à créer à la main sur un volume PostgreSQL déjà initialisé ([RUNBOOKS](../../RUNBOOKS.md), « Paiement en ligne (itération 17) »).

### Bloc 0. Préparation

Docker n'est disponible que sous WSL. Les conteneurs `healthy-*` ont un nom fixe : si une pile d'une autre copie du dépôt existe encore, même arrêtée, la retirer d'abord (sans `-v` : ses volumes sont gardés) :

```bash
P=$(docker inspect -f '{{index .Config.Labels "com.docker.compose.project"}}' healthy-postgres) && docker compose -p "$P" down
```

Puis, dans un terminal WSL :

```bash
rsync -a --delete --exclude bin --exclude obj --exclude node_modules --exclude .git /mnt/c/Cheick/healthy/ ~/hs-k3s/
cd ~/hs-k3s
docker compose -f docker-compose.yml -f docker-compose.full.yml up -d --build
curl http://localhost:5160/health
```

Si k3s tourne (conflit de ports) : `sudo systemctl stop k3s && sudo /usr/local/bin/k3s-killall.sh`. Puis, sous Windows (Git Bash), charger le jeu :

```bash
E2E__SeedEnabled=true E2E__AuthMode=Keycloak E2E__GatewayBaseUrl=http://localhost:5160 \
E2E__KeycloakBaseUrl=http://localhost:8080 E2E__KeycloakTokenUrl=http://localhost:8080/realms/professionals/protocol/openid-connect/token \
E2E__MailpitBaseUrl=http://localhost:8025 \
  dotnet test Healthy.E2E/Healthy.E2E.slnx --filter "Category=Seed"
```

La limite d'envoi de codes SMS peut faire échouer un chargement complet : attendre puis relancer (le jeu est idempotent). Enfin, connecter P1 puis P2 au web patient (code lu à `http://localhost:8080/realms/patients/sms-simulator/messages?phone=%2B2250700000001`, puis `…%2B2250700000002`).

### Commandes utiles

- Chargement du jeu : bloc 0 ([RUNBOOKS](../../RUNBOOKS.md), « Volet paiement du jeu de recette ») ; premier passage : plusieurs minutes.
- Interrupteur : point d'attention 1. Notification perdue : numéro `+2250700001005`, rien à couper.
- Journal d'audit : [RUNBOOKS](../../RUNBOOKS.md), « Consulter le journal d'audit des actions administratives ».
- Notification falsifiée : sans geste manuel, prouvée par les tests (CT-17-003).

### Comptes (jeu D19)

Patients : connexion par code SMS. Professionnels : mot de passe `seed-pro-password-1` (comptes `seed.*@recette.seneya.local`), `pro-dev-password` (comptes `platform-*`) ; valeurs de développement seulement.

| Repère | Rôle | Compte et donnée |
| --- | --- | --- |
| **P1** | Patiente avec une fille (Emma) | `+2250700000001` (Aya Kouassi) ; un paiement réussi (Emma, 20 000 FCFA, établissement 1), un remboursé, un en attente (signalé « ancien » 30 minutes après le premier chargement) |
| **P2** | Autre patient, sans lien | `+2250700000002` |
| **A1** | Acte avec acompte | **Koffi Assi** (`seed.pro05`), Polyclinique de Marcory (établissement 5), « Consultation avec acompte (jeu de recette) », 15 000 FCFA, acompte 5 000 |
| **A2** | Établissement à pourcentage d'acompte | **Awa Coulibaly** (`seed.pro07`), Clinique Les Palmiers (établissement 2, 30 %), « Consultation de pédiatrie » |
| **A3** | Établissement **sans paiement sur place** | **Mariam Diallo** (`seed.pro04`), Centre médical Deux Plateaux (établissement 4), « Consultation de gynécologie » |
| **A0** | Acte sans acompte, établissement à 0 % | **Aya Konaté** (`seed.pro01`), Cabinet de pédiatrie Niangon (établissement 1), « Consultation de pédiatrie longue (45 min) », 20 000 FCFA |
| **F** | `establishment_billing` (établissement 1) | `seed.billing@recette.seneya.local` ; TOTP demandé à la première connexion au portail |
| **X** | `platform_admin` | `platform-admin` |
| **S** | `support` | `platform-support` |

### Gestes répétés (web)

- **G1. Réserver en ligne** : fiche du praticien, acte, créneau, **Réserver ce créneau**, choisir « Payer en ligne » (aucun mode n'est présélectionné), **Réserver et passer au paiement** : l'écran de paiement s'ouvre. Noter le code.
- **G2. Payer** : choisir le moyen de paiement, saisir le « Numéro Mobile Money du payeur » (`+2250700001000` = succès, **sauf numéro indiqué dans l'étape**), **Payer {montant} FCFA** (tous les écrans affichent « FCFA », milliers séparés).
- **G3. Lire les SMS** : Mailpit, boîte `<numéro sans +>@sms.seneya.local`.
- **G4. Annuler** : « Mes rendez-vous », détail, **Annuler le rendez-vous**, lire le sort de la somme, confirmer.

### Cluster k3s (après la fusion)

Le déploiement continu n'est pas en place au 28/12/2026 (voir la [note](../implementation-notes/iteration-17.md#constats-de-laprès-fusion-de-litération-16-28122026)) : à vérifier avant ce volet. Base `HealthyPayment`, rôles et secrets à créer ([RUNBOOKS](../../RUNBOOKS.md), « Paiement en ligne (itération 17) »).

## Ordre de jeu

| Bloc | Cas | Comptes |
| --- | --- | --- |
| 0 | Préparation : jeu chargé, interrupteur activé, P1 et P2 connectés | tous |
| 1. Conditions, montant, modes | CT-17-008, 009 | P1, A1 à A3 |
| 2. Paiement réussi et proche | CT-17-001, 002, 004, 010 | P1, P2 |
| 3. Échec et concurrence | CT-17-005 | P1 |
| 4. Expiration et paiement tardif | CT-17-006, 007 | P1, P2 |
| 5. Annulation et déplacement | CT-17-011 à 014 | P1, A1, X |
| 6. Remboursement et supervision | CT-17-015 à 017 | F, X |
| 7. Support | CT-17-019 | S |
| 8. Écrans | CT-17-025 | tous |

## Cas de test

« Auto » : tests présents dans le dépôt, verts en local au point d'arrêt indiqué dans la [note](../implementation-notes/iteration-17.md) et en CI sur la PR #78 (`153ce2e4`, constaté par l'utilisateur le 29/12/2026). Un « … » abrège la fin d'un nom de test.

| CT | Cas | Couvre | Tâche | Type | Test automatisé ou procédure | Statut |
| --- | --- | --- | --- | --- | --- | --- |
| CT-17-001 | Réservation en ligne : « en attente de paiement », compte à rebours, créneau retiré de la fiche | US-031 c2, RG-034, D4 | 5, 9 | Auto + Manuel (bloc 2) | `OnlinePaymentTests`, `OnlinePaymentIntegrationTests`, `payment.component.spec`, `OnlineBookingViewModelTests` | Manuel OK (29/12/2026) ; auto OK, CI verte |
| CT-17-002 | Paiement validé : rendez-vous confirmé ; SMS dans la minute qui suit la notification, aucun avant | US-060 c1, RG-061, D3, D7 | 4, 5, 11 | Auto (E2E) + Manuel (bloc 2) | `PaymentFlowTests`, `OnlinePaymentIntegrationTests`, `PaymentNotificationTests`, `PaymentJourneyE2ETests` | Manuel OK (29/12/2026) ; auto OK, CI verte |
| CT-17-003 | Signature invalide, horodatage périmé, notification rejouée : aucune transition indue | US-060 c2, D7 | 4 | Auto | `SimulatorTests`, `PaymentWebhooksControllerTests`, `PaymentApiTests` (`Given_Webhook_When_SignatureProviderOrReferenceIsWrong_…`) | OK, CI verte (29/12/2026) |
| CT-17-004 | Écran fermé pendant le paiement puis rouvert : état réel affiché (web, application) | US-060 c3, D17 | 9, 10 | Auto + Manuel (bloc 2, mobile) | `payment.component.spec`, `PaymentViewModelTests`, `PaymentApiTests` (Core) | Manuel OK (web et application, 29/12/2026) ; auto OK, CI verte |
| CT-17-005 | Échec, puis nouvel essai avec un autre opérateur ; paiement déjà en cours : second refusé | US-060 c4, RG-062, D8 | 4, 9 | Auto + Manuel (bloc 3) | `PaymentApiTests` (`Given_TwoInitiationsAtOnce_…`), `PaymentFlowTests`, `PaymentJourneyE2ETests` | Manuel OK (29/12/2026) ; auto OK, CI verte |
| CT-17-006 | Sans paiement en 15 minutes : rendez-vous expiré, créneau libéré, liste d'attente servie | RG-034, D4 | 5 | Auto (horloge simulée) + Manuel (bloc 4) | `PaymentHoldExpiryHostedServiceTests`, `OnlinePaymentIntegrationTests` | Manuel OK (29/12/2026) ; auto OK, CI verte |
| CT-17-007 | Paiement après expiration : créneau libre, confirmé ; créneau pris, remboursé et patient prévenu | RG-063, D9 | 5, 6 | Auto (concurrence) + Manuel (bloc 4) | `OnlinePaymentIntegrationTests` (`Given_LatePaymentAgainstAnotherBookingOfTheSlot_…`), `PaymentFlowTests`, `PaymentJourneyE2ETests` | Manuel OK (29/12/2026) ; auto OK, CI verte |
| CT-17-008 | Montant : acompte de l'acte, pourcentage, tarif entier, arrondi, plafond ; figé après un changement de tarif | RG-060, D5 | 5 | Auto + Manuel (bloc 1) | `PaymentModeRuleTests`, `OnlinePaymentTests` | Manuel OK (29/12/2026) ; auto OK, CI verte |
| CT-17-009 | Modes proposés selon l'établissement et l'acompte ; interrupteur désactivé : comportement de l'itération 16 | US-061 c1, D6 | 5 | Auto + Manuel (bloc 1) | `PaymentModeRuleTests`, `booking.component.spec`, `OnlineBookingViewModelTests` | Manuel OK (web et application, 29/12/2026) ; auto OK, CI verte |
| CT-17-010 | Paiement pour ma fille, visible dans mon historique ; patient étranger : `404` | US-063, RG-004 | 4, 9 | Auto + Manuel (bloc 2) | `PaymentApiTests` (`Given_GuardianAndDependent_…`), `my-payments.component.spec`, `MyPaymentsViewModelTests` | Manuel OK (29/12/2026) ; auto OK, CI verte |
| CT-17-011 | Annulation à 48 h : remboursement intégral et SMS ; annulation par la patiente d'un rendez-vous en attente de paiement : notification de l'application, **aucun SMS** (par l'établissement : SMS) | US-035 c1, US-064 | 6, 7 | Auto + Manuel (bloc 5) | `PaymentApiTests`, `UnconfirmedCancellationTests`, `PaymentNotificationTests`, `PaymentJourneyE2ETests` | Manuel OK (29/12/2026) ; auto OK, CI verte |
| CT-17-012 | Annulation tardive : acompte retenu et annoncé avant confirmation ; tarif entier remboursé | US-035 c2, RG-036, D10 | 5, 6, 9 | Auto + Manuel (bloc 5) | `PaymentApiTests` (`Given_LateDepositCancellation_…`), `appointment-detail.component.spec` | Manuel OK (29/12/2026) ; auto OK, CI verte |
| CT-17-013 | Déplacement : paiement reporté ; déplacer hors délai puis annuler ne rend pas l'acompte | US-036 c2, RG-037, D10 | 5 | Auto + Manuel (bloc 5) | `OnlinePaymentTests`, `PaymentJourneyE2ETests` | Manuel OK (29/12/2026) ; auto OK, CI verte |
| CT-17-014 | Annulation ou suspension par l'établissement ou la plateforme : remboursement intégral, SMS | US-064, RG-038, RG-064 | 6, 7 | Auto + Manuel (bloc 5) | `PaymentApiTests`, `OnlinePaymentTests`, `PaymentNotificationTests` | Manuel OK (29/12/2026) ; auto OK, CI verte |
| CT-17-015 | Remboursement manuel partiel puis total ; montant supérieur au reste refusé ; deux demandes simultanées : plafond tenu ; motif relu par l'établissement, jamais par le patient ni la supervision | US-068, RG-072, D11 | 6, 9 | Auto (concurrence) + Manuel (bloc 6) | `PaymentApiTests` (`Given_PartialRefund_…`, `Given_TwoFullRefundsAtOnce_…`, `Given_ManualRefund_When_ReadByEachCaller_…`), pro-portal `payments.component.spec` | Manuel OK (29/12/2026) ; auto OK, CI verte |
| CT-17-016 | Notification perdue : le rattrapage confirme ; en attente depuis plus de 30 minutes : signalé avec ses transitions | US-069, RG-070, D7, D15 | 4, 6 | Auto (horloge simulée) + Manuel (bloc 6) | `PaymentApiTests` (`Given_NotificationLost_When_Reconciled_…`, `Given_Supervision_…`), backoffice `platform-payment-detail.component.spec` | Manuel OK (29/12/2026) ; auto OK, CI verte |
| CT-17-017 | Remboursement refusé par l'agrégateur : trois essais, puis alerte | D11, D15 | 6 | Auto + Manuel (bloc 6) | `PaymentApiTests` (`Given_RefundRefusedByTheProvider_When_TriedThreeTimes_…`), `platform-payment-list.component.spec` | Manuel OK (29/12/2026) ; auto OK, CI verte |
| CT-17-018 | Journal des transitions non modifiable, source présente | RG-069, D1 | 4 | Auto (base) | `PaymentRlsAndConstraintTests` (`Given_TheTransitionLog_When_UpdatingOrDeleting_…`) | OK, CI verte (29/12/2026) |
| CT-17-019 | Support : rendez-vous sans acte ni motif ; consultation journalisée | US-016, RG-019, D16 | 7, 9 | Auto + Manuel (bloc 7) | `SupportListPatientAppointmentsTests`, `SupportAppointmentsViewTests`, `SupportAccountsControllerTests`, `support-appointments.component.spec`, `AdminActionRecordedHandlersTests` | Manuel OK (29/12/2026) ; auto OK, CI verte |
| CT-17-020 | Isolation entre établissements et entre patients sur chaque table ; vues système limitées à leurs colonnes | D1, D15, D16 | 4, 6, 7 | Auto (croisé, architecture) | `PaymentRlsAndConstraintTests`, `PaymentSystemAccessArchitectureTests`, `BookingArchitectureTests`, `SupportAppointmentsViewTests` | OK, CI verte (29/12/2026) |
| CT-17-021 | Matrice des politiques, `x-policy`, `Idempotency-Key`, routes de la Gateway | POL-101, 120, 160 à 162, 192, 193 | 4, 6, 7 | Auto | `ContractCoverageTests` (Payment, Appointment, Gateway), `BookingControllersTests`, `PlatformRoutingTests`, `AnonymousRateLimitingTests`, `SupportRoutingTests` | OK, CI verte (29/12/2026) |
| CT-17-022 | Événements conformes à leur fiche ; ni numéro payeur, ni motif, ni carte dans un événement, un journal ou un SMS ; champs réservés : `redirectUrl` au patient tant que la transaction est ouverte, motif à l'établissement, transitions et frais à la supervision ; `WasConfirmed` conforme | D13, catalogue | 4 à 7 | Auto | `PlatformEventContractTests`, `EventClassificationRulesTests`, `PaymentConsumedEventsContractTests`, `PaymentApiTests` (`Given_Card_When_Reading_…`) | OK, CI verte (29/12/2026) |
| CT-17-023 | Simulateur et secret par défaut refusés en Production | D2, D7 | 4 | Auto | `SimulatorTests` (`Given_Production_When_ValidatingTheSimulatorOrTheDefaultSecret_Then_Refused`) | OK, CI verte (29/12/2026) |
| CT-17-024 | Parcours complet : réservation, paiement, déplacement, annulation, remboursement (`PaymentJourneyE2ETests`) | US-031, 035, 036, 060, 064 | 11 | Auto (E2E) | `PaymentJourneyE2ETests` | OK, CI verte (29/12/2026) |
| CT-17-025 | Écrans lisibles, `fr` et `en`, à 390 et 768 pixels et sur téléphone ; menu regroupé | D17, D18, ANO-16-010 | 9, 10 | Manuel (bloc 8, mobile) | Pas-à-pas (bloc 8 et campagne mobile) | Manuel OK (web, 29/12/2026) ; applications OK (29/12/2026), ANO-17-010 à 013 rejouées |
| CT-17-026 | Hors connexion : paiement refusé, état du dernier paiement non présenté comme à jour | D17 | 10 | Auto (Core) + Manuel (téléphone) | `PaymentViewModelTests`, `payment.component.spec` (hors connexion) | Manuel OK (téléphone, 29/12/2026) ; auto OK, CI verte |
| CT-17-027 | Paiement réussi jamais confirmé par le rendez-vous : signalé après 15 minutes, pas avant ; confirmation reçue : aucune alerte ; acompte retenu à une annulation tardive : aucune alerte | US-069, D15 | 4, 6 | Auto (horloge simulée) | `SuccessNotAppliedTests`, `PaymentFlowTests`, `AppointmentConsumedEventsContractTests` | OK, CI verte (29/12/2026) |

## Pas-à-pas des cas manuels

**Les étapes ci-dessous n'ont pas été jouées une à une : à essayer avant la campagne.**

### Bloc 1. Conditions, montant et modes (CT-17-008, 009)

| # | Action | Résultat attendu |
| --- | --- | --- |
| 1 | P1, `http://localhost:4201`, fiche d'A1 (recherche « Koffi Assi »), acte avec acompte, un créneau | Avant la réservation : tarif, montant à payer en ligne égal à l'acompte, « acompte retenu en cas d'annulation tardive », délai ; les deux modes, avec la précision que l'acompte ne concerne que le paiement en ligne |
| 2 | Fiche d'A2 (recherche « Awa Coulibaly »), acte sans acompte | Montant = pourcentage du tarif, arrondi au franc supérieur |
| 3 | A0 : acte sans acompte d'un établissement à 0 % | Montant = tarif entier ; « remboursé même hors délai » |
| 4 | Fiche d'A3 (recherche « Mariam Diallo ») | « En ligne » seul |
| 5 | Se connecter d'abord au portail `http://localhost:4202` avec `seed.pro02` (administrateur de l'établissement d'A2, TOTP demandé : point d'attention 8). P1 réserve chez A2 avec le paiement en ligne, sans payer (3 600 FCFA). Portail : **Mon établissement**, **Paramètres**, **Modifier les paramètres**, « Acompte (%) » de 30 à 50, **Enregistrer**. Dans les 15 minutes, P1 rouvre son rendez-vous, puis un autre créneau d'A2 | Rendez-vous déjà pris : 3 600 FCFA, inchangé ; nouveau créneau : 6 000 FCFA |
| 5 bis | Sur A1, web puis application : confirmer **sans choisir** de mode | Message « Choisissez un mode de paiement avant de confirmer. », aucun rendez-vous créé ; sur A3 (mode unique), aucune question |
| 6 | Désactiver l'interrupteur (point d'attention 1), rouvrir A1 et A3 | A1 : « Paiement sur place » seul, comme à l'itération 16 ; A3 : aucun créneau, message d'indisponibilité |
| 7 | **Remise en état** : réactiver l'interrupteur, remettre « Acompte (%) » à 30 chez A2 (`seed.pro02`), annuler le rendez-vous de l'étape 5 s'il n'a pas expiré | Jeu inchangé |

### Bloc 2. Paiement réussi et proche (CT-17-001, 002, 004, 010)

| # | Action | Résultat attendu |
| --- | --- | --- |
| 1 | P1 : G1 chez A1 | « En attente de paiement », compte à rebours de 15 minutes ; le créneau a disparu de la fiche ; aucun SMS (G3) |
| 2 | Fermer l'onglet, rouvrir « Mes rendez-vous », le rendez-vous | Même état, compte à rebours cohérent (CT-17-004) |
| 3 | G2 avec `+2250700001000` (succès) ; fermer pendant l'attente, rouvrir | État réel, puis « Confirmé » |
| 4 | Lire les SMS | SMS de confirmation dans la minute, un seul, sans acte ni motif |
| 5 | Agenda du praticien | Statut « En attente de paiement » avant l'étape 3, « Confirmé » après |
| 6 | P1 : réserver pour sa fille et payer avec `+2250700001000` ; « Mes paiements » | Les deux paiements, numéro masqué (CT-17-010) |
| 7 | P2 : ouvrir l'adresse de l'écran de paiement de la fille (`http://localhost:4201/rendez-vous/<id>/paiement`, copiée à l'étape 6) | Aucune donnée du rendez-vous ni du paiement : message « introuvable » (`404`) |
| 8 | **Remise en état** : P1 annule les deux rendez-vous (à plus de 24 h) | Remboursements intégraux |

### Bloc 3. Échec et concurrence (CT-17-005)

| # | Action | Résultat attendu |
| --- | --- | --- |
| 1 | P1 : G1, puis G2 avec `+2250700001001` (refus) | « Le paiement n'a pas abouti : … », le formulaire reste affiché (pas de bouton « Réessayer ») ; notification de l'application, **aucun SMS** |
| 2 | Changer d'opérateur, payer avec `+2250700001002` (sans réponse) | Attente |
| 3 | Dans un second onglet **ouvert sur l'écran de paiement avant l'étape 2**, lancer un autre paiement (un onglet ouvert après montre déjà l'attente) | « Un paiement est déjà en cours pour ce rendez-vous. » |
| 4 | **Remise en état** : P1 annule le rendez-vous, encore en attente de paiement | Créneau libéré ; notification de l'application, **aucun SMS** d'annulation (CT-17-011) |

### Bloc 4. Expiration et paiement tardif (CT-17-006, 007)

| # | Action | Résultat attendu |
| --- | --- | --- |
| 1 | P2 est **déjà inscrit** sur la liste d'attente d'Aya Konaté par le jeu (« Mes rendez-vous », « Mes inscriptions ») ; sur une fiche, le bouton d'inscription n'apparaît que si aucun créneau n'est libre sur les jours affichés. P1 : G1 chez **Aya Konaté**, **pour Emma** (P1 a déjà trois rendez-vous à venir chez elle, le maximum), sans payer ; attendre 16 minutes | « Expiré », créneau de nouveau public, offre à P2, notification d'expiration à P1, aucun SMS d'expiration |
| 2 | P1 : G1 puis G2 avec `+2250700001003` (succès tardif, 16 minutes) ; laisser expirer sans reprendre le créneau | À la réception du succès : « Confirmé », SMS de confirmation |
| 3 | Recommencer avec `+2250700001003`, P2 réservant le créneau libéré avant le succès tardif | Rendez-vous de P1 non confirmé ; remboursement intégral, SMS et notification à P1 |
| 4 | **Remise en état** : annuler les rendez-vous créés ; laisser P2 inscrit chez Aya Konaté (état du jeu) | Créneaux libres |

### Bloc 5. Annulation et déplacement (CT-17-011 à 014)

| # | Action | Résultat attendu |
| --- | --- | --- |
| 1 | Rendez-vous payé à plus de 48 h : G4 | « Vous serez remboursé intégralement » ; puis SMS de remboursement (CT-17-011) |
| 2 | Rendez-vous avec **acompte** à moins de 24 h : G4 | Avant confirmation : acompte non remboursé ; aucun remboursement ensuite (CT-17-012) |
| 3 | Même chose avec un **tarif entier** | Remboursement intégral |
| 4 | Rendez-vous payé par acompte, à moins de 24 h : **Déplacer** à la semaine suivante, puis annuler | Aucun nouveau paiement ; l'acompte reste retenu (CT-17-013) |
| 5 | A1 annule depuis l'agenda un rendez-vous payé, à moins de 24 h | Remboursement intégral, SMS (CT-17-014) |
| 6 | P1 : G1 sans payer ; A1 annule le rendez-vous en attente depuis l'agenda | SMS d'annulation et notification, aucun remboursement (CT-17-011) |
| 7 | **Remise en état** : aucun rendez-vous de ce bloc ne reste à venir | – |

Facultatif (CT-17-012) : sur un rendez-vous payé dont 5 000 FCFA ont déjà été remboursés par F, ouvrir l'annulation (web et application) ; le reste est annoncé, jamais le montant initial.

La suspension avec annulation (CT-17-014) est prouvée par les tests ; la jouer à la main est facultatif et se fait en dernier.

### Bloc 6. Remboursement et supervision (CT-17-015 à 017)

| # | Action | Résultat attendu |
| --- | --- | --- |
| 1 | F (`seed.billing@recette.seneya.local`, `http://localhost:4202`, TOTP à la première connexion) : « Paiements », paiement d'Emma (20 000 FCFA), « Détail », « Rembourser » 25 000 | Refusé : dépasse le reste remboursable |
| 2 | Rembourser 5 000, motif « geste commercial » (aide de saisie : aucune donnée de santé) | Remboursement « Demandé » ou « En cours » puis « Effectué » ; paiement « Réussi » avec 5 000 remboursés ; rendez-vous maintenu ; SMS au patient |
| 3 | Rembourser 15 000 | Paiement « Remboursé » |
| 3 bis | F rouvre le paiement ; puis P1 le lit dans « Mes paiements » et X en supervision | Motif « geste commercial » visible de F seulement ; absent pour P1 et pour X (CT-17-015) |
| 4 | P1 réserve A0 **pour Emma** (P1 a déjà trois rendez-vous à venir chez Aya Konaté, le maximum) et paie avec `+2250700001004` (remboursement refusé) ; F le rembourse ; attendre une douzaine de minutes | Trois essais espacés de 5 minutes, puis échec ; alerte en supervision (CT-17-017) |
| 5 | X (`platform-admin`, `http://localhost:4300`) : « Paiements », filtre « Alerte » | Le paiement ancien en attente est signalé ; son détail montre les transitions et leur source, frais et commission à 0, aucun nom de patient (CT-17-016) |
| 6 | P1 paie un rendez-vous chez A1 avec `+2250700001005` (notification perdue), attendre 2 à 3 minutes | Rendez-vous confirmé au bout de 2 minutes environ. La source « Rattrapage » se lit **au back-office seulement** (X, « Paiements », « Détail » de ce paiement, « Journal des transitions ») : ni le portail pro ni le patient ne l'affichent |
| 7 | **Remise en état** : annuler les rendez-vous créés aux étapes 4 et 6 (aucune commande) | Aucun rendez-vous de ce bloc à venir |

### Bloc 7. Support (CT-17-019)

| # | Action | Résultat attendu |
| --- | --- | --- |
| 1 | S (`platform-support`, `http://localhost:4300`) : assistance, chercher P1 par « Téléphone (format E.164) » `+2250700000001`, « Rechercher », volet « Rendez-vous », « Voir les rendez-vous » | Date, praticien, lieu, statut, code ; **aucun** acte, type, motif ni montant |
| 2 | Chercher un compte sans rendez-vous | Message neutre |
| 3 | Vérifier le journal d'audit (RUNBOOKS) | Consultation tracée avec l'auteur et la date |

### Bloc 8. Écrans (CT-17-025)

Parcourir paiement, « Mes paiements », « Paiements » (portail pro, back-office) et le volet support, en `fr` puis `en`, à 390, 768 et 1 280 pixels : rien ne déborde ; après une action, le message est visible sans défilement ; sous 40rem, le web patient regroupe ses liens sous un bouton « Menu » ; états vides et erreurs traduits.

## Campagne mobile (téléphone réel en USB)

Mise en place : [cahier 15](iteration-15.md), « Campagne mobile », étapes 1 à 8 (débogage USB, k3s arrêté, pile Compose sans `HEALTHY_KC_HOSTNAME`), puis jeu du bloc 0. **À essayer avant la campagne.** Commandes (PowerShell, à la racine du dépôt) :

```powershell
& "$env:ANDROID_HOME\platform-tools\adb.exe" devices
& "$env:ANDROID_HOME\platform-tools\adb.exe" reverse tcp:5160 tcp:5160
& "$env:ANDROID_HOME\platform-tools\adb.exe" reverse tcp:8080 tcp:8080
dotnet build Healthy.Mobile/src/Healthy.Mobile.Patient -f net10.0-android -c Debug -p:HealthyDevHost=localhost -t:Run
dotnet build Healthy.Mobile/src/Healthy.Mobile.Pro -f net10.0-android -c Debug -p:HealthyDevHost=localhost -t:Run
```

Numéros payeurs : point d'attention 2. P1 se connecte par SMS (bloc 0).

### Application Patient (CT-17-004, 025, 026)

| # | Action | Résultat attendu |
| --- | --- | --- |
| 1 | Choisir « Payer en ligne », **Retenir le créneau et payer**, payer avec `+2250700001000` (succès) | Attente puis « Confirmé » ; SMS dans Mailpit |
| 2 | Payer avec `+2250700001002` (sans réponse), tuer l'application, la rouvrir sur le rendez-vous | État réel, compte à rebours cohérent |
| 3 | Moyen « Carte bancaire », **Ouvrir la page de paiement** | La page de l'agrégateur simulé s'ouvre dans le navigateur du système ; le retour ne vaut pas preuve |
| 4 | « Mes paiements » | Liste par date, numéro masqué |
| 5 | Écran de paiement ouvert, couper la Gateway (`adb reverse --remove tcp:5160` ; si la connexion déjà ouverte persiste : `adb kill-server`, puis reposer 8080 seul), tenter de payer (CT-17-026) | Refus avec message de connexion nécessaire ; dernier état non présenté comme à jour |
| 6 | Redirection rétablie. Fiche de Koffi Assi, créneau : **Confirmer le rendez-vous** sans choisir de mode (CT-17-009, étape 5 bis du bloc 1) | Message demandant de choisir un mode de paiement ; aucun rendez-vous créé |
| 7 | Fiche de l'établissement Polyclinique de Marcory (ANO-17-009) | Horaires en français, du lundi au vendredi, une ligne par jour |
| 8 | **Remise en état** : annuler les rendez-vous créés | – |

### Seneya Pro

| # | Action | Résultat attendu |
| --- | --- | --- |
| 1 | `seed.pro07@recette.seneya.local` / `seed-pro-password-1` ; au préalable, P1 retient un créneau chez lui sans payer. Onglet **Agenda** | Statut « En attente de paiement » |
| 2 | Raccourci « Prochain rendez-vous » | Ouvre le prochain rendez-vous |

## Campagne

| CT | Date | Version testée | Testeur | Résultat | Anomalie | Commentaire |
| --- | --- | --- | --- | --- | --- | --- |
| CT-17-008 | 29/12/2026 | `34046ccf` (pile Compose) | Utilisateur | OK | ANO-17-002, ANO-17-003 | Bloc 1, étapes 1 à 5. L'arrondi au franc supérieur n'est pas visible (30 % de 12 000 tombe juste) : prouvé par `PaymentModeRuleTests` |
| CT-17-009 | 29/12/2026 | `34046ccf` (pile Compose) | Utilisateur | OK (web) | ANO-17-001 | Bloc 1, étapes 1, 4, 5 bis et 6 ; remise en état contrôlée (interrupteur activé, acompte à 30 %). Étape 5 bis sur l'application : jouée ensuite, ligne plus bas |
| CT-17-001 | 29/12/2026 | `34046ccf` (pile Compose) | Utilisateur | OK | ANO-17-005 | Bloc 2 |
| CT-17-002 | 29/12/2026 | `34046ccf` (pile Compose) | Utilisateur | OK | ANO-17-004 | Bloc 2 |
| CT-17-004 | 29/12/2026 | `34046ccf` (pile Compose) | Utilisateur | OK (web) | – | Bloc 2 ; application : campagne mobile |
| CT-17-005 | 29/12/2026 | `34046ccf` (pile Compose) | Utilisateur | OK | – | Bloc 3 |
| CT-17-006 | 29/12/2026 | `34046ccf` (pile Compose) | Utilisateur | OK | ANO-17-006 | Bloc 4 |
| CT-17-007 | 29/12/2026 | `34046ccf` (pile Compose) | Utilisateur | OK | ANO-17-006 | Bloc 4 |
| CT-17-011 | 29/12/2026 | `559a62d5` (pile Compose) | Utilisateur | OK | – | Bloc 5, constaté en base : étape 1 (`RV-45TZDA`, remboursé) ; annulation par la patiente avant paiement (`RV-B6RBT5`, application seulement) ; étape 6, annulation par l'établissement avant paiement (`RV-K3QYQ8`, SMS envoyé, aucun paiement ni remboursement) |
| CT-17-012 | 29/12/2026 | `ea0d9dfe` (pile Compose) | Utilisateur | OK | – | Bloc 5, constaté en base : acompte retenu (`RV-3U4JBG`) ; tarif entier annulé hors délai (`RV-CC9G25`), remboursement intégral demandé automatiquement (refusé ensuite par le simulateur, numéro en `04`) |
| CT-17-013 | 29/12/2026 | `559a62d5` (pile Compose) | Utilisateur | OK | – | Bloc 5, étape 4, constaté en base : `RV-K8GQAH` déplacé d'une semaine sans nouveau paiement, délai d'annulation d'origine conservé, annulé par la patiente, acompte de 5 000 FCFA retenu |
| CT-17-014 | 29/12/2026 | `ea0d9dfe` (pile Compose) | Utilisateur | OK | – | Bloc 5, étape 5 constatée en base (remboursement intégral malgré le délai dépassé) |
| CT-17-015 | 29/12/2026 | `559a62d5` (pile Compose) | Utilisateur | OK | ANO-17-007 | Bloc 6 : `RV-HZ66AB`, 5 000 puis 15 000 FCFA remboursés, rendez-vous resté confirmé (constaté en base) |
| CT-17-016 | 29/12/2026 | `559a62d5` (pile Compose) | Utilisateur | OK | – | Bloc 6, étapes 5 et 6 : `RV-FWRWGJ` confirmé en 2 minutes, source « Rattrapage » lue au back-office (l'étape ne disait pas où la lire, cahier précisé) |
| CT-17-017 | 29/12/2026 | `559a62d5` (pile Compose) | Utilisateur | OK | – | Bloc 6, étape 4 constatée en base : deux remboursements en échec après trois essais chacun |
| CT-17-019 | 29/12/2026 | `559a62d5` (pile Compose) | Utilisateur | OK | – | Bloc 7. Journal d'audit contrôlé en base : recherches et ouvertures (`support-view`, y compris une recherche sans résultat) et lectures de rendez-vous (`support-view-appointments`) des deux comptes consultés, avec auteur et date |
| CT-17-025 | 29/12/2026 | `8333b2ee` (pile Compose) | Utilisateur | OK (web) | ANO-17-008, ANO-17-009 | Bloc 8 ; application : campagne mobile |
| CT-17-010 | 29/12/2026 | `34046ccf` (pile Compose) | Utilisateur | OK | – | Bloc 2 |
| CT-17-009 | 29/12/2026 | `a5d8a8f2` (application Patient Debug, téléphone Android 12 en USB, pile Compose) | Utilisateur | OK (application) | – | Étape 6 : aucun rendez-vous créé sans mode choisi (constaté en base) |
| CT-17-004 | 29/12/2026 | `a5d8a8f2` (application Patient Debug, téléphone Android 12 en USB, pile Compose) | Utilisateur | OK (application) | ANO-17-012 | Constaté en base : étape 1 (`RV-Q8DQEZ`, 3 600 FCFA, confirmé par notification, SMS envoyé, numéro masqué) et étape 3 (`RV-A9H43E`, carte, 5 000 FCFA, confirmé par notification). Étape 2, jouée ensuite sur l'APK optimisé : `RV-95DURM`, numéro en `02`, paiement en attente, état réel et compte à rebours cohérents à la réouverture |
| CT-17-026 | 29/12/2026 | `a5d8a8f2` (application Patient Debug, téléphone Android 12 en USB, pile Compose) | Utilisateur | OK | – | Étape 5 : `RV-D5BJPN` retenu, aucun paiement créé (constaté en base) ; message lu par l'utilisateur |
| CT-17-025 | 29/12/2026 | `a5d8a8f2` (application Patient Debug, téléphone Android 12 en USB, pile Compose) | Utilisateur | OK (application Patient) | ANO-17-010, ANO-17-011 | Étapes 4 et 7. Étape 8, remise en état : `RV-Q8DQEZ` et `RV-A9H43E` annulés et remboursés en totalité (constaté en base) |
| CT-17-025 | 29/12/2026 | `a5d8a8f2` (Seneya Pro, même téléphone) | Utilisateur | OK (Seneya Pro) | ANO-17-013 | Statut « En attente de paiement » (`RV-2S2PZP`, retenu puis expiré sans paiement, constaté en base) et « Prochain rendez-vous » |
| CT-17-004, CT-17-025 | 29/12/2026 | Contenu de `153ce2e4` (applications Debug optimisées, même téléphone) | Utilisateur | OK | ANO-17-010 à 013 | Rejeu des anomalies : flèche de retour, fluidité, compte à rebours, texte de l'agenda |

## Anomalies

| Anomalie | CT | Constat | Cause | Correction | Statut |
| --- | --- | --- | --- | --- | --- |
| ANO-17-001 | CT-17-009 (bloc 1, étape 1) | La fiche d'un praticien annonce « Sur place » seul dans « Moyens de paiement », alors que le créneau propose aussi le paiement en ligne ; un établissement sans paiement sur place n'annonce aucun moyen | Directory déduisait `online` du seul pourcentage d'acompte (règle de l'itération 14) | Même règle que les conditions de réservation, décidée à la lecture (`PublicPaymentMeans`, interrupteur partagé `Booking:OnlinePaymentEnabled`) ; libellé « En ligne » (web, application) ; `PublicPaymentMeansTests` rouge (3 cas) puis vert | Corrigée, rejouée **OK** (29/12/2026) |
| ANO-17-002 | CT-17-008 (bloc 1, étape 5) | Étape injouable : le portail pro liste et ajoute des actes, mais ne permet pas d'en modifier le tarif ou l'acompte | Le contrat porte `updateAct`, sans écran correspondant ; étape écrite sans être essayée | Étape réécrite avec le pourcentage d'acompte de l'établissement ; le changement de tarif d'un acte reste prouvé par `OnlinePaymentTests` ; écran de modification reporté à l'itération 18 (décision de l'utilisateur, 29/12/2026) | Cahier corrigé, étape rejouée **OK** (29/12/2026) |
| ANO-17-003 | CT-17-008 (ergonomie, relevée au bloc 1, étape 5) | Le nom du praticien ou de l'établissement d'un rendez-vous n'est pas un lien vers sa fiche | Carte de rendez-vous en texte seul, sans route de fiche | Web patient : liens dans le détail du rendez-vous, « Mes rendez-vous », la liste d'attente, et de la fiche du praticien vers celle de l'établissement ; portail pro inchangé (texte) ; tests rouges puis verts | Corrigée sur le web, rejouée **OK** (29/12/2026) ; application Patient reportée à l'itération 18 (décision de l'utilisateur, 29/12/2026) |
| ANO-17-004 | Cahier (bloc 2) | Les étapes ne donnent pas le numéro payeur à saisir | Numéros cités seulement au point d'attention 2 | Numéro complet écrit dans chaque étape concernée (blocs 2, 3, 4, 6 et mobile) et dans le geste G2 | Corrigée |
| ANO-17-005 | Agenda professionnel (ergonomie, relevée au bloc 2) | La vue Semaine empile au même niveau les plages de disponibilité et les rendez-vous, alors que ceux-ci ont lieu pendant les plages ; illisible avec beaucoup de rendez-vous | Présentation en liste de cartes de l'itération 15, conçue avant les rendez-vous | Quatre présentations étudiées ; « fil de la journée » retenu par l'utilisateur, avec lignes alternées et périodes libres en un seul bloc ([maquette](../../cadrage/maquettes/README.md)) | Reportée à l'itération 18, web et mobile (décision de l'utilisateur, 29/12/2026) |
| ANO-17-006 | Notifications (ergonomie, relevée au bloc 4) | Rien ne signale les notifications non lues ni l'arrivée d'une nouvelle ; les lues se distinguent mal | Écran de l'itération 16 : liseré et mention « Non lue » seulement | `unreadCount` ajouté à `PagedNotifications` ; web patient : pastille sur « Notifications » et sur le bouton « Menu », annonce d'une nouvelle notification (relecture toutes les 30 secondes, onglet visible), lues grisées ; tests ajoutés | Corrigée sur le web, rejouée **OK** (29/12/2026) ; application Patient reportée à l'itération 18 (décision de l'utilisateur, 29/12/2026) |
| ANO-17-007 | CT-17-015 (ergonomie, relevée au bloc 6) | Portail pro, « Paiements » : le détail s'ouvre toujours au-dessus de la liste ; seul son titre le relie au paiement | Panneau unique placé avant la liste | Détail affiché dans le cadre du paiement, sous sa ligne ; « Détail » l'ouvre et le referme ; il se ferme au changement de filtre ou de page, et reste au-dessus de la liste seulement si le paiement en sort après un remboursement ; back-office non concerné (page de détail) ; tests rouges puis verts | Corrigée, rejouée **OK** (29/12/2026) |
| ANO-17-008 | CT-17-025 (bloc 8) | Web patient sur téléphone : logo, langue, « Mon compte » et « Menu » se replient sur trois lignes sans alignement | Largeur insuffisante pour une ligne, repli laissé au hasard | Téléphone : deux lignes alignées, logo et « Mon compte », puis « Menu » et langue. Même cause corrigée au-delà de 1 152 pixels (outils rejetés seuls sous la navigation, aggravé par la pastille : seuil porté à 1 600 pixels) et sur la navigation du portail pro (débordement à 320 pixels). Rendu contrôlé sur maquette (styles réels, HTML reproduit) de 320 à 1 610 pixels | Corrigée, rejouée **OK** (29/12/2026) |
| ANO-17-009 | CT-17-025 (bloc 8, itération 12) | Portail pro, « Mon établissement » : jours des horaires en anglais et dans le désordre. Même donnée ignorée sur la fiche publique du web patient (« horaires non renseignés ») et clés brutes dans l'application Patient | Objet libre du contrat affiché clé par clé ; les plages en liste n'étaient pas lues | Règle commune `openingHoursLines` (web) et `OpeningHoursText` (application) : jours traduits, du lundi au dimanche, une ligne par jour ; un texte saisi reste affiché tel quel. Titres des cartes de section ramenés à gauche (un bloc vide de `mat-card-header` les décalait vers le centre), portail et back-office | Corrigée, rejouée **OK** sur le web (29/12/2026) ; et sur l'application (29/12/2026) |
| ANO-17-010 | CT-17-025 (application, campagne mobile) | La flèche de retour, en haut à gauche, disparaît souvent | Cause probable, lue dans les sources de MAUI et non reproduite : `Shell.ForegroundColor` n'est pas défini, MAUI prend le blanc par défaut, invisible sur la barre blanche | Couleur du titre donnée à la flèche, dans les deux thèmes et les deux applications ; `ShellAppearanceTests` rouge (2 cas) puis vert | Corrigée, rejouée **OK** (29/12/2026) |
| ANO-17-011 | CT-17-025 (application, campagne mobile) | Passage lent d'un écran à l'autre, y compris avec un APK optimisé | Mesuré : blocages de 3 à 4 secondes, sur la fiche d'un praticien et sur « Notifications ». Fiche : création en rafale de boutons de créneaux. La liste des jours était annoncée jour par jour et la page reconstruisait tous les créneaux à chaque annonce, puis de nouveau au toucher d'un créneau. Même défaut, moins visible : créneaux de remplacement, personnes, « Mes paiements », praticiens de l'agenda. « Notifications » : 50 cartes construites d'un coup, à chaque ouverture et à chaque retour. Les écrans de l'APK d'essai étaient aussi interprétés à l'ouverture (réglage Debug de MAUI) | `ItemList` remplace une liste en une seule annonce ; toucher un créneau ne change que le style de son bouton ; « Notifications » ne dessine que les lignes visibles et ne se reconstruit que si la liste a changé ; tests rouges puis verts. **Second lot** (fiche d'un praticien et « Mes rendez-vous » encore lents) : la carte de la fiche était recréée à chaque changement d'état de l'écran, elle n'est plus créée qu'une fois, quand on y arrive en faisant défiler ; créneaux dessinés jour par jour ; au retour sur la fiche, seuls les créneaux et le favori sont relus ; « Mes rendez-vous » ne dessine que les cartes visibles, et rien si la liste n'a pas changé | Corrigée, rejouée **OK** (29/12/2026) |
| ANO-17-012 | CT-17-004 (application, campagne mobile) | Le compte à rebours du paiement saute parfois une seconde (11:37 puis 11:35) | Compteur arrêté pendant chaque lecture du serveur, recalé toutes les 3 secondes sur une valeur arrondie, et minuterie d'une seconde qui dérive | Compteur avancé quatre fois par seconde, même pendant un échange ; un écart d'une seconde avec le serveur ne le déplace plus ; tests rouges puis verts. **Rejoué, KO** : retour de 13:59 à 14:00. Mesuré : l'horloge de WSL, où tourne la pile, retarde puis saute de 3,6 secondes toutes les 36 secondes environ, et l'application se recalait dès 2 secondes d'écart. Elle ne se recale plus qu'au-delà de 5 secondes ; tests rouges puis verts | Corrigée, rejouée **OK** (29/12/2026) |
| ANO-17-013 | CT-17-025 (Seneya Pro, campagne mobile) | Texte des rendez-vous de l'agenda coupé, sur une seule ligne | Rangée horizontale sans largeur bornée : le texte ne passe jamais à la ligne | Grille à deux colonnes, texte à la ligne ; test rouge puis vert | Corrigée, rejouée **OK** (29/12/2026) |

## Synthèse

| Cas | Nombre | Résultat |
| --- | --- | --- |
| Avec volet manuel (001, 002, 004 à 017, 019, 025, 026) | 19 | 19 OK |
| Automatiques seuls (003, 018, 020 à 024, 027) | 8 | 8 OK (CI de la PR #78 verte, constaté par l'utilisateur) |

**Anomalies : 13.** Douze corrigées et rejouées ou relues, dont deux sur le web seulement (ANO-17-003 et 006, application Patient reportée) ; une reportée en entier (ANO-17-005, « fil de la journée »). ANO-17-002 a corrigé le cahier ; l'écran de modification d'un acte est reporté. Tous les reports vont à l'itération 18, par décision de l'utilisateur. Aucune anomalie ouverte n'empêche un parcours.

**Décision : recette acceptée avec trois réserves**, prononcée par l'utilisateur le 29/12/2026, pour une fusion vers `develop` :

- cluster k3s non joué (après la fusion : base, rôle et secrets de Payment à créer) ; **levée le 30/12/2026** : déploiement, `smoke-recette.sh` et recette manuelle courte OK sur `f15f2d78` ([note](../implementation-notes/iteration-17.md)) ;
- application Patient figée environ 5 secondes au lancement (Xiaomi, Android 12, APK Debug optimisé) : à traiter au plus tard au durcissement (itération 19) ;
- web patient : le compte à rebours peut sauter si l'horloge du serveur est instable, comme celle de WSL.

Limites connues à la conception : simulateur seul (aucune preuve sur un agrégateur réel) ; ni reçu ni facture (itération 18) ; paiement en ligne désactivé en Production ; avis du DPO (vue du support, conservation des transactions) et avis juridique (circuit des fonds) requis avant toute donnée réelle.
