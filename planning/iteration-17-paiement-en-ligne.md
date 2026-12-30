# Iteration 17 - Paiement en ligne

**Goal:** Une patiente paie en ligne son rendez-vous, ou celui d'un proche, par Mobile Money ; le créneau est retenu 15 minutes, confirmé seulement après vérification auprès de l'agrégateur, et remboursé selon des règles affichées avant la réservation ; l'établissement consulte et rembourse ses paiements, l'exploitant les supervise, le support voit les rendez-vous d'un patient sans motif.
**Architecture:** Nouveau service **Payment** (base `HealthyPayment`, port `IPaymentProvider`, simulateur seul à cette itération). **Appointment** retient le créneau (`pending_payment`, période `held`), publie la demande de paiement, puis confirme, laisse expirer ou refuse le paiement ; les deux services ne communiquent que par événements et outbox. **Notification** prévient de l'échec, de l'expiration et du remboursement. **Compliance** journalise les consultations de l'exploitant et du support.
**Tech Stack:** .NET 10, ASP.NET Core, EF Core + Npgsql, PostgreSQL 19, RabbitMQ (outbox), YARP, xUnit, Shouldly, Moq, Testcontainers ; Angular 22, Angular Material, Vitest ; .NET MAUI 10 ; GitHub Actions ; k3s de recette.
**Reference executable:** `Healthy.*/` ; contrats : `docs/api-reference/openapi.yaml`, `docs/events/catalogue-evenements.md` § 6, `docs/cadrage/HEALTHY-Specifications-Fonctionnelles-Paiement.md`, `docs/cadrage/HEALTHY-Securite.md` (POL-101, POL-160 à 162, POL-192, POL-193), DAT § 5.1, § 7 et § 10.

## Analyse de l'itération 16 et de l'existant

- **Itération 16 fusionnée** (PR #77, `addd065b`), recette web et mobile jouée les 24 et 25/12/2026. **Restent à constater** : run `images` et déploiement Flux après la fusion, campagne sur le cluster k3s, nouveaux écrans mobiles sur téléphone. Les [conditions avant mise en production](../docs/realisation/implementation-notes/iteration-16.md#conditions-avant-mise-en-production) restent toutes ouvertes.
- **Reports à reprendre ici** : rendez-vous d'un patient visibles par le support (US-016, RG-019) ; US-031 c2, US-035 c1 et c2 ; volet paiement de US-036 c2 ; menu du web patient sur petit écran (ANO-16-010).
- **Appointment** est préparé : `pending_payment` et `expired` existent dans les statuts et les transitions, `held` dans les périodes occupées, `online` est refusé (`appointment.payment_mode_unavailable`). **À changer** : `appointment.booked` part dès la réservation (le SMS de confirmation partirait avant le paiement) ; `expired` n'a aucune sortie (RG-063 demande `expired` vers `confirmed`) ; un établissement sans paiement sur place est exclu à trois endroits (`BookingPlanner`, `ListAvailableSlotsQueryHandler`, `NextAvailabilityRecalculator`).
- **Acompte** : `depositXof` de l'acte arrive jusqu'à Appointment ; `depositPercent` de l'établissement est enregistré et publié, mais **aucun service ne s'en sert**.
- **Payment n'existe pas** (ni code, ni base, ni image). Billing n'écoute pas les événements de la plateforme (itération 18).
- **Aucun appel HTTP entre services** aujourd'hui : l'itération garde cette règle (D3).
- **Écarts du contrat** relevés à la préparation, corrigés en Task 3 avant tout code :
  - aucune route pour l'historique de mes paiements (US-063) ni pour le détail d'un paiement en supervision (US-069) ;
  - `Payment` sans date, montant remboursé, motif d'échec ni transitions ; `listEstablishmentPayments` sans filtre ; `refundPayment` sans `409` ;
  - `Appointment` sans montant à payer ni échéance de la retenue ;
  - `payment.refunded` sans destinataire ; aucun événement pour annoncer un paiement à attendre, ni un paiement arrivé trop tard.
- **Agrégateur** : aucun contrat signé (C5, question Q2 de l'architecture).

## Objectif

Rendre le paiement en ligne fiable de bout en bout avec un simulateur : aucun rendez-vous confirmé sans preuve, aucun paiement encaissé sans rendez-vous ni remboursement, toute transition tracée. L'adaptateur réel se branchera ensuite sur le port sans modifier le domaine.

## Périmètre

**Inclus :** US-016 (rendez-vous), US-031 c2, US-035 c1 et c2, US-036 c2 (paiement reporté), US-060, US-061 c1 (modes proposés), US-063 (paiement et historique), US-064, US-068, US-069 ; RG-034, RG-036, RG-037, RG-060 à RG-064 et RG-069 à RG-072 ; web patient, application Patient, portail pro, back-office ; reprises D18.

**Exclus :** adaptateur de l'agrégateur réel (lot séparé dès le contrat signé, D2) ; factures, reçus PDF, encaissement sur place, solde après acompte, clôture (itération 18 : US-062, US-065 à 067, volet « reçu » de US-063, RG-065 à RG-068) ; absence du patient (itération 18) ; reversement aux établissements et répartition des frais (RG-071, modèle économique) ; paramètres de la plateforme modifiables à l'écran (itération 19) ; collisions de la projection de recherche de Directory (session séparée, condition de production n° 6).

### Choix de cadrage

| # | Décision | Justification |
| --- | --- | --- |
| D1 | **Service `Healthy.Payment`** (quatre projets, structure des autres services). Tables : `PaymentTransactions`, `PaymentEvents` (ajout seul : ni `UPDATE` ni `DELETE` pour `healthy_app`, refus vérifié par test), `Refunds`, `PayableAppointments` et `guardianships` (projections), outbox et inbox. Double RLS comme `Appointments` : établissement **ou** patient et personnes à charge. | DAT § 7, RG-069 ; modèle éprouvé à l'itération 16. |
| D2 | **Simulateur seul** (décision 1). Port `IPaymentProvider` : `InitiateAsync`, `GetStatusAsync`, `RefundAsync`, `GetRefundStatusAsync` (ajouté : un remboursement aboutit plus tard), `VerifyWebhook`. Le simulateur envoie une **vraie notification signée par la Gateway** ; le scénario dépend du numéro payeur (succès, refus, sans réponse, succès tardif, remboursement refusé). `Payment:Provider=Simulator` est refusé en Production. | Le parcours testé est celui de la production ; seul le prestataire change. |
| D3 | **Événements seulement.** À la réservation en ligne, Appointment publie `appointment.payment-requested` (`AppointmentId`, `Code`, `PatientId`, `BookedByPatientId`, `AmountXof`, `ExpiresAt`), projeté dans `PayableAppointments` ; `appointment.booked` ne part qu'à la **confirmation**. Payer avant l'arrivée de la projection rend `409` `payment.appointment_not_ready`, réessayé automatiquement par les écrans. Le montant vient toujours du serveur. | Pas de premier appel synchrone entre services ; SMS de confirmation inchangé et envoyé au bon moment. |
| D4 | **Retenue de 15 minutes** (`Booking:PaymentHoldMinutes`), bornée au début du rendez-vous : période `held`, statut `pending_payment`. Tâche à la minute (`SKIP LOCKED`) : `expired`, période libérée, liste d'attente servie, `appointment.expired`. Le rendez-vous en attente compte dans la limite de 3 et dans les chevauchements ; il s'annule mais ne se déplace pas. Deux motifs s'ajoutent à la portée système : `PaymentHoldExpiry` et `PaymentResult`. | RG-034, RG-035 ; motifs fermés, test d'architecture mis à jour avec sa justification. |
| D5 | **Montant à payer** (décision 2) : `depositXof` de l'acte s'il est positif ; sinon `depositPercent` × tarif, arrondi au franc supérieur ; sinon le tarif entier ; jamais plus que le tarif. Montant et nature (acompte ou tarif) sont **figés** sur le rendez-vous. `BookingSettings` reçoit `DepositPercent` ; rattrapage des paramètres existants au déploiement. | RG-060 ; un changement de tarif ne touche pas une réservation prise. |
| D6 | **Modes proposés** (décision 4) : `online` si le paiement en ligne est activé et le montant positif ; `on_site` si l'établissement l'autorise, **même avec un acompte**. Aucun mode : non réservable. L'écran précise que l'acompte ne concerne que le paiement en ligne. Interrupteur `Booking:OnlinePaymentEnabled`, **désactivé par défaut** et en Production tant qu'aucun agrégateur réel n'est branché : le comportement est alors celui de l'itération 16. | US-061 c1 ; livraison sans risque avant le contrat. |
| D7 | **Un paiement n'est réussi qu'après notification signée et vérification serveur**, ou par le rattrapage, qui interroge lui-même l'agrégateur. Signature HMAC-SHA256 du corps brut avec horodatage (fenêtre de 5 minutes), comparaison à temps constant, secret `HEALTHY_PAYMENT_WEBHOOK_SECRET`. Signature invalide : `401`, aucune transition. Notification rejouée : sans effet. Rattrapage toutes les 2 minutes pendant 30 minutes, puis toutes les heures pendant 24 heures, avec signalement en supervision. | RG-061, RG-070, DAT § 10 ; un paiement tardif n'est jamais perdu. |
| D8 | **Au plus une transaction ouverte et une réussie par rendez-vous** (index uniques partiels). Après un échec : nouvelle transaction, autre opérateur possible, tant que le créneau est retenu. Un succès reçu pour une transaction déjà échouée est tracé puis remboursé. | RG-062 ; la base garantit la règle en cas de concurrence. |
| D9 | **Paiement tardif** : à `payment.succeeded`, Appointment confirme si le rendez-vous est en attente ; s'il a expiré, reprend le créneau encore libre sous `slots_no_overlap` et confirme ; sinon (créneau pris, rendez-vous annulé ou passé), publie `appointment.payment-unapplied`, et Payment rembourse intégralement. | RG-063. |
| D10 | **Remboursement automatique** (décision 3) : `appointment.cancelled.v2` reçoit le champ additif `RefundEligible`, faux seulement si le patient annule **hors délai** un rendez-vous payé par **acompte** ; un tarif entier est donc toujours remboursé. Payment rembourse le reste dû. Déplacer après la fin du délai gratuit ne rouvre pas ce délai. Compte supprimé : règle du patient. Suspension avec annulation : par ces mêmes événements, sans consommateur propre à la suspension dans Payment. | RG-036, RG-037, RG-038, RG-064 ; sans la règle sur le déplacement, un acompte retenu se récupérerait en déplaçant puis en annulant. |
| D11 | **Remboursement manuel** (POL-162) : total ou partiel, motif obligatoire, `Idempotency-Key`, cumul borné sous verrou (`409` `payment.refund_exceeds_balance`) ; il n'annule pas le rendez-vous. États `requested`, `pending`, `succeeded`, `failed` ; trois essais, puis supervision. Le motif n'est jamais dans un événement ni un journal ; l'aide de saisie demande de n'y mettre aucune donnée de santé. | RG-072, US-068. |
| D12 | **Notifications** : confirmation par le SMS existant ; échec et expiration dans l'application seulement ; **remboursement abouti ou paiement tardif remboursé : SMS et application**, non désactivable, sans acte ni motif. | US-064, RG-063 ; RG-039 ne prévoit pas de SMS pour l'échec ni l'expiration. |
| D13 | **Données minimales** : numéro payeur transmis à l'agrégateur puis **conservé masqué seulement** ; corps des notifications réduit à une empreinte et aux champs utiles ; carte saisie uniquement sur la page de l'agrégateur (`redirectUrl`, hôte vérifié) ; ni numéro, ni référence, ni nom dans les journaux. Conservation comptable de 10 ans **à confirmer** ; à la suppression du compte, les transactions sont gardées sans donnée directe. | Le remboursement passe par la référence de l'agrégateur : le numéro complet n'est plus utile ensuite. |
| D14 | **Contrat complété** : `listMyPayments` (`GET /api/v1/payments/mine`, POL-120), `getPlatformPayment` (`GET /api/v1/admin/payments/{paymentId}`, POL-192, transitions), `supportListPatientAppointments` (D16), champs et filtres manquants. Codes `payment.*`. | Contrat d'abord ; écarts relevés dans l'analyse. |
| D15 | **Supervision** (POL-192) : liste et détail par des **vues en lecture seule** pour le rôle `healthy_payment_system`, sans nom de patient. Alertes : en attente depuis plus de 30 minutes, remboursement en échec, succès non appliqué. Métriques `healthy.payment.*`. Frais de l'agrégateur et commission enregistrés sur chaque transaction, à 0 tant que le contrat n'est pas connu. Consultation d'un détail journalisée (`payment.admin-action-recorded`). | US-069, RG-070, RG-071 ; même schéma que Directory et Appointment. |
| D16 | **Support** (POL-193) : `GET /api/v1/support/accounts/{patientId}/appointments`, dans Appointment, par la vue `support_patient_appointments` : date, praticien, lieu, statut, code ; **ni acte, ni type, ni motif d'annulation**. Consultation journalisée (`appointment.admin-action-recorded`). Paginée, `404` si aucun compte ni rendez-vous n'est connu, sans distinguer les deux. | Décision du 24/12/2026 ; le nom du praticien peut révéler une spécialité : **avis du DPO avant toute donnée réelle**. |
| D17 | **Écrans** : paiement (montant, opérateur en texte et pictogramme sans logo, numéro, compte à rebours fourni par le serveur, attente, échec, succès) à une adresse propre au rendez-vous, donc retrouvable après fermeture ; « Mes paiements » ; « Paiements » au portail pro ; « Paiements » au back-office ; volet rendez-vous de l'assistance. L'agenda affiche « En attente de paiement ». Hors connexion : paiement refusé avec un message. | US-060 c3, spécifications § 5 ; le serveur fait foi (P6). |
| D18 | **Reprises** : menu du web patient sous 40rem (bouton « Menu », ANO-16-010) ; effacement des intentions de réservation gardées dans `sessionStorage`, y compris à la déconnexion (condition de production n° 9) ; raccourci « Prochain rendez-vous » de Seneya Pro ; `ci-local.sh` : compilation de Shared avant les passes parallèles (Windows et WSL) et fins de ligne du client Kiota sous Windows. | Décision du 25/12/2026 pour le menu ; les défauts de `ci-local.sh` ont produit trois faux échecs avant la PR #77. |
| D19 | **Jeu de recette** : numéros fictifs par scénario, acte avec acompte, établissement à pourcentage, établissement sans paiement sur place, paiement réussi, remboursé et en attente ancien. Le chargement doit fonctionner **même si un compte du jeu a enregistré un TOTP**, sans affaiblir le second facteur, ou s'arrêter avec un message clair. | Blocage constaté à la campagne 16 (commande C3). |
| D20 | **Traçabilité** : matrice complétée ; US-062, US-065 à 067 et le reçu de US-063 renvoyés à l'itération 18, qui créera aussi les factures des paiements déjà encaissés (RG-065) à partir d'une republication par Payment. | Adaptation P3. |

## Livrables

| Livrable | Chemin cible | Résultat attendu |
| --- | --- | --- |
| Contrat | `docs/api-reference/openapi.yaml`, catalogue § 6, sécurité, DAT, spécifications | Validé avant le code ; clients régénérés |
| Service Payment | `Healthy.Payment/` | Transactions, notifications, rattrapage, remboursements, vues de supervision |
| Appointment | `Healthy.Appointment/` | Retenue, confirmation, expiration, paiement tardif, vue du support |
| Notification, Compliance | `Healthy.Notification/`, `Healthy.Compliance/` | Messages de paiement ; journal d'audit complété |
| Interfaces | `Healthy.Web/`, `Healthy.Mobile/` | Paiement, historique, remboursement, supervision, support, reprises |
| Exploitation | compose, `docker/`, `deploy/`, `.github/`, `scripts/ci-local/` | Dix-septième image, base, rôles, secrets, CI |
| Recette | `docs/realisation/recette/iteration-17.md`, `Healthy.E2E/` | Cahier, jeu, parcours de bout en bout |
| Trace | `docs/realisation/implementation-notes/iteration-17.md`, matrice | Décisions, écarts, limites |

## Tâches principales

### Task 1: Initialiser la trace de réalisation de l'itération 17

**Files:** Create: `docs/realisation/implementation-notes/iteration-17.md` ; Modify: `planning/README.md`

- [x] **Step 1:** note : référence de base (`git rev-parse HEAD`), décisions D1 à D20, validations attendues, sections par tâche.
- [ ] **Step 2:** constater l'après-fusion de l'itération 16 (run `images`, déploiement Flux) et le consigner ; tout échec est traité avant la Task 4. *(28/12/2026 : constaté, un point à vérifier par l'utilisateur ; voir la note.)*

### Task 2: Rédiger le cahier de recette

**Files:** Create: `docs/realisation/recette/iteration-17.md`

- [x] **Step 1:** format du cahier 16 : liens directs, comptes, commandes prêtes à coller, blocs jouables dans l'ordre, campagne mobile. Chaque étape est essayée sur la pile avant d'être confiée à l'utilisateur ; les remises en état ne dépendent d'aucune commande bloquée par un TOTP enregistré pendant la campagne. *(28/12/2026 : cahier rédigé ; étapes essayées et corrigées pendant la campagne du 29/12/2026, ANO-17-002 et 004.)*

| CT | Objet | Couvre | Type |
| --- | --- | --- | --- |
| CT-17-001 | Réservation en ligne : « en attente de paiement », compte à rebours, créneau retiré de la fiche | US-031 c2, RG-034, D4 | Auto + Manuel |
| CT-17-002 | Paiement validé : rendez-vous confirmé ; SMS dans la minute qui suit la notification, aucun avant | US-060 c1, RG-061, D3, D7 | Auto (E2E) + Manuel |
| CT-17-003 | Signature invalide, horodatage périmé, notification rejouée : aucune transition indue | US-060 c2, D7 | Auto |
| CT-17-004 | Écran fermé pendant le paiement puis rouvert : état réel affiché (web, application) | US-060 c3, D17 | Auto + Manuel |
| CT-17-005 | Échec, puis nouvel essai avec un autre opérateur ; paiement déjà en cours : second refusé | US-060 c4, RG-062, D8 | Auto + Manuel |
| CT-17-006 | Sans paiement en 15 minutes : rendez-vous expiré, créneau libéré, liste d'attente servie | RG-034, D4 | Auto (horloge simulée) + Manuel |
| CT-17-007 | Paiement après expiration : créneau libre, confirmé ; créneau pris, remboursé et patient prévenu | RG-063, D9 | Auto (concurrence) + Manuel |
| CT-17-008 | Montant : acompte de l'acte, pourcentage, tarif entier, arrondi, plafond ; figé après un changement de tarif | RG-060, D5 | Auto + Manuel |
| CT-17-009 | Modes proposés selon l'établissement et l'acompte ; interrupteur désactivé : comportement de l'itération 16 | US-061 c1, D6 | Auto + Manuel |
| CT-17-010 | Paiement pour ma fille, visible dans mon historique ; patient étranger : `404` | US-063, RG-004 | Auto + Manuel |
| CT-17-011 | Annulation à 48 h : remboursement intégral et SMS | US-035 c1, US-064 | Auto + Manuel |
| CT-17-012 | Annulation tardive : acompte retenu et annoncé avant confirmation ; tarif entier remboursé | US-035 c2, RG-036, D10 | Auto + Manuel |
| CT-17-013 | Déplacement : paiement reporté ; déplacer hors délai puis annuler ne rend pas l'acompte | US-036 c2, RG-037, D10 | Auto + Manuel |
| CT-17-014 | Annulation ou suspension par l'établissement ou la plateforme : remboursement intégral, SMS | US-064, RG-038, RG-064 | Auto + Manuel |
| CT-17-015 | Remboursement manuel partiel puis total ; 20 000 sur 15 000 FCFA refusé ; deux demandes simultanées : plafond tenu | US-068, RG-072, D11 | Auto (concurrence) + Manuel |
| CT-17-016 | Notification perdue : le rattrapage confirme ; en attente depuis plus de 30 minutes : signalé avec ses transitions | US-069, RG-070, D7, D15 | Auto (horloge simulée) + Manuel |
| CT-17-017 | Remboursement refusé par l'agrégateur : trois essais, puis alerte | D11, D15 | Auto + Manuel |
| CT-17-018 | Journal des transitions non modifiable, source présente | RG-069, D1 | Auto (base) |
| CT-17-019 | Support : rendez-vous sans acte ni motif ; consultation journalisée | US-016, RG-019, D16 | Auto + Manuel |
| CT-17-020 | Isolation entre établissements et entre patients sur chaque table ; vues système limitées à leurs colonnes | D1, D15, D16 | Auto (croisé, architecture) |
| CT-17-021 | Matrice des politiques, `x-policy`, `Idempotency-Key`, routes de la Gateway | POL-101, 120, 160 à 162, 192, 193 | Auto |
| CT-17-022 | Événements conformes à leur fiche ; ni numéro payeur, ni motif, ni carte dans un événement, un journal ou un SMS | D13, catalogue | Auto |
| CT-17-023 | Simulateur et secret par défaut refusés en Production | D2, D7 | Auto |
| CT-17-024 | Parcours complet : réservation, paiement, déplacement, annulation, remboursement | US-031, 035, 036, 060, 064 | Auto (E2E) |
| CT-17-025 | Écrans lisibles, `fr` et `en`, à 390 et 768 pixels et sur téléphone ; menu regroupé | D17, D18, ANO-16-010 | Manuel |
| CT-17-026 | Hors connexion : paiement refusé, état du dernier paiement non présenté comme à jour | D17 | Auto (Core) + Manuel (téléphone) |

### Task 3: Mettre le contrat à jour (D3, D10, D14 à D16)

**Files:** Modify: `docs/api-reference/openapi.yaml`, `docs/events/catalogue-evenements.md`, `docs/cadrage/HEALTHY-Securite.md`, `docs/cadrage/HEALTHY-Architecture-Technique.md`, `docs/cadrage/HEALTHY-Specifications-Fonctionnelles-Paiement.md`, `docs/cadrage/HEALTHY-Specifications-Fonctionnelles-RendezVous.md` ; clients générés

- [x] **Step 1:** OpenAPI : routes de D14 et D16, schémas `Payment`, `PaymentTransition`, `Refund`, `Appointment` et `BookingConditions` complétés, filtres, codes `payment.*`, `409` manquants.
- [x] **Step 2:** catalogue : `appointment.payment-requested`, `appointment.payment-unapplied`, `payment.admin-action-recorded` et `appointment.admin-action-recorded` ajoutés ; `appointment.expired`, `payment.*` et `appointment.cancelled.v2` complétés (destinataire, `RefundEligible`) ; `appointment.booked` publié à la confirmation ; Payment retiré des consommateurs des suspensions.
- [x] **Step 3:** sécurité, DAT et spécifications : politiques des trois routes, rôle `healthy_payment_system`, règles D5, D6 et D10 écrites dans RG-036, RG-037, RG-060 et RG-064.
- [x] **Step 4:** régénérer les deux clients ; tests de couverture du contrat verts, routes non encore réalisées déclarées selon le mécanisme existant. **Point d'arrêt 1.**

### Task 4: Créer le service Payment (D1, D2, D7, D8, D13)

**Files:** Create: `Healthy.Payment/` (Domain, Application, Infrastructure, Api, tests unitaires, d'API, d'architecture et d'intégration) ; Modify: `healthy.slnx`, `Healthy.Gateway/`, `Healthy.Shared/` (événements)

- [x] **Step 1:** squelette, contexte EF, migration (tables, RLS, index uniques partiels, droits d'ajout seul, vues système), `ContractCoverageTests`, `FromServicesResolutionTests`, tests d'architecture.
- [x] **Step 2:** cycle de vie de la transaction et journal ; tests de toutes les transitions, permises et refusées.
- [x] **Step 3:** port et simulateur ; garde de Production.
- [x] **Step 4:** `initiatePayment`, `getPayment`, `listMyPayments` ; projections `PayableAppointments` et `guardianships`.
- [x] **Step 5:** `receivePaymentWebhook` : signature sur le corps brut, taille limitée, limitation de débit, route anonyme de la Gateway ; vérification serveur, puis `payment.succeeded` ou `payment.failed` par l'outbox.
- [x] **Step 6:** tâche de rattrapage avec horloge simulée ; tests de concurrence entre notification et rattrapage.

### Task 5: Appointment, retenue et résultat du paiement (D3 à D6, D9, D10)

**Files:** Modify: `Healthy.Appointment/`, `Healthy.Directory/` (rattrapage des paramètres, si aucune commande existante ne convient)

- [x] **Step 1:** calcul du montant et des modes ; `BookingSettings.DepositPercent` ; interrupteur ; les trois exclusions « sans paiement sur place » suivent la même règle unique.
- [x] **Step 2:** réservation en ligne : période `held`, échéance, `appointment.payment-requested` ; `appointment.booked` déplacé à la confirmation. Les tests existants du paiement sur place restent inchangés.
- [x] **Step 3:** tâche d'expiration ; libération et liste d'attente.
- [x] **Step 4:** consommation de `payment.succeeded` et `payment.failed` ; reprise après expiration ; `appointment.payment-unapplied` ; tests de course avec une autre réservation, une annulation et l'expiration.
- [x] **Step 5:** `RefundEligible` et délai gratuit après un déplacement ; annulation d'un rendez-vous en attente de paiement.

### Task 6: Remboursements et supervision (D10, D11, D15)

**Files:** Modify: `Healthy.Payment/`, `Healthy.Compliance/`

- [x] **Step 1:** remboursements automatiques (`appointment.cancelled.v2`, `appointment.payment-unapplied`), idempotents au rejeu, y compris si l'annulation arrive avant le succès du paiement.
- [x] **Step 2:** `refundPayment` et `listEstablishmentPayments` ; plafond sous verrou.
- [x] **Step 3:** suivi des remboursements, trois essais, `payment.refunded` à l'aboutissement.
- [x] **Step 4:** `listPlatformPayments`, `getPlatformPayment`, métriques, audit. **Point d'arrêt 2.**

### Task 7: Notification et support (D12, D16)

**Files:** Modify: `Healthy.Notification/`, `Healthy.Appointment/`, `Healthy.Compliance/`

- [x] **Step 1:** consommateurs `payment.failed`, `payment.refunded`, `appointment.expired` ; gabarit SMS de remboursement (sans accents, 160 caractères au plus) ; purge à la suppression du compte étendue.
- [x] **Step 2:** vue `support_patient_appointments`, route et audit ; test qui fige les colonnes exposées.

### Task 8: Exploitation et outillage (D1, D18)

**Files:** Modify: `docker-compose*.yml`, `.env.example`, `docker/postgres/init.sh`, `docker/migrations/`, `deploy/`, `.github/`, `scripts/ci-local/`, `docs/RUNBOOKS.md`

- [x] **Step 1:** image, base, rôles `healthy_app` et `healthy_payment_system`, secrets, sondes, politiques réseau, Flux, smoke test, Dependabot, seuil de couverture ; Payment ajouté aux matrices `backend`, `integration` et `images`.
- [x] **Step 2:** runbook : **création manuelle de la base et du rôle sur un volume ou un cluster déjà initialisé**, changement du secret de notification, paiement bloqué, remboursement en échec, rattrapage des paramètres.
- [ ] **Step 3:** `ci-local.sh` : compilation de Shared avant les passes parallèles, fins de ligne du client Kiota ; preuve par une passe complète sans rejeu.
- [ ] **Step 4:** déploiement continu absent (reporté du Step 2 de la Task 1, décision du 28/12/2026) : Flux à installer sur le k3s local (CRD absentes) et branche `deploy/recette` à créer ; les opérations sur le dépôt distant et le cluster se font avec l'utilisateur. **Point d'arrêt 3.**

### Task 9: Web patient, portail pro et back-office (D17, D18)

**Files:** Modify: `Healthy.Web/projects/patient-web/`, `pro-portal/`, `backoffice/`, `shared/`

- [x] **Step 1:** web patient : choix du mode, paiement, reprise, « Mes paiements », conditions d'annulation avec le sort exact du montant ; menu sur petit écran ; `sessionStorage`.
- [x] **Step 2:** portail pro : « Paiements » et remboursement ; statut « En attente de paiement » dans l'agenda.
- [x] **Step 3:** back-office : supervision, détail avec transitions ; volet rendez-vous de l'assistance.
- [x] **Step 4:** rendu contrôlé **en image** à 390, 768 et 1 280 pixels, avec messages visibles sans défilement après une action (leçon d'ANO-16-005, 009 et 010).

### Task 10: Applications mobiles (D17, D18)

**Files:** Modify: `Healthy.Mobile/`

- [x] **Step 1:** application Patient : paiement, reprise après fermeture, historique, refus hors connexion ; page de l'agrégateur ouverte dans le navigateur du système.
- [x] **Step 2:** Seneya Pro : statut « En attente de paiement », raccourci « Prochain rendez-vous ».

### Task 11: Jeu de recette et E2E (D19)

**Files:** Modify: `Healthy.E2E/`

- [x] **Step 1:** volet paiement de `Seed`, idempotent ; comportement avec TOTP enregistré.
- [x] **Step 2:** `PaymentJourneyE2ETests` : succès, échec et nouvel essai, paiement tardif, annulation remboursée. **Point d'arrêt 4.**

### Task 12: Documentation et campagne (D20)

**Files:** Modify: `CLAUDE.md`, `README.md`, README des services touchés, `docs/RUNBOOKS.md`, `docs/realisation/recette/`

- [x] **Step 1:** documentation, statuts du catalogue, matrice ; `ci-local.sh` complet. *(29/12/2026 : `ci-local.sh` remplacé par la CI GitHub, décision de l'utilisateur.)*
- [ ] **Step 2:** revue de fin d'itération, puis campagne web et téléphone par l'utilisateur ; cluster k3s après la fusion. *(29/12/2026 : revue traitée, campagne jouée ; reste le cluster k3s.)*
- [x] **Step 3:** PR. **Point d'arrêt 5.** *(#78, fusionnée le 30/12/2026.)*

## Dépendances

- **Itération 16** : fusionnée ; après-fusion constaté en Task 1.
- **Utilisateur** : validation du contrat au point d'arrêt 1 ; téléphone de recette ; consultation des agrégateurs (hors itération, mais elle fixe la date du paiement réel).
- **DPO** : vue du support (D16), conservation des transactions (D13). Ces avis ne bloquent pas le développement sur données fictives ; ils bloquent toute donnée réelle.
- **Juridique** : circuit des fonds entre patient, agrégateur, plateforme et établissement, à valider avant la signature.

## Critères d'acceptation

1. Une réservation en ligne retient le créneau 15 minutes ; elle n'est confirmée, et le SMS envoyé, qu'après vérification du paiement auprès de l'agrégateur (US-031 c2, US-060, RG-061).
2. Sans paiement, le rendez-vous expire et le créneau est libéré ; un paiement tardif confirme le rendez-vous ou est remboursé intégralement (RG-034, RG-063).
3. Un rendez-vous a au plus un paiement réussi ; un échec permet un nouvel essai tant que le créneau est retenu (RG-062).
4. Le montant, les modes de paiement et le sort de la somme en cas d'annulation sont affichés avant la réservation et avant l'annulation (RG-036, RG-060, US-061 c1).
5. Les remboursements automatiques et manuels suivent RG-064 et RG-072, ne dépassent jamais le montant payé, et le patient est prévenu par SMS à leur aboutissement (US-035, US-064, US-068).
6. Je paie pour un proche et retrouve ce paiement dans mon historique (US-063, hors reçu).
7. L'exploitant voit les paiements en attente depuis plus de 30 minutes avec leurs transitions ; le support voit les rendez-vous sans acte ni motif ; ces consultations sont journalisées (US-016, US-069).
8. Chaque table est isolée (tests croisés), chaque route respecte son `x-policy`, chaque événement sa fiche ; aucun numéro payeur complet n'est conservé.
9. Avec l'interrupteur désactivé, la réservation sur place fonctionne comme à l'itération 16.
10. Aucun test supprimé ou affaibli sans justification écrite ; couverture au-dessus du cliquet ; CI verte, 17 images comprises.

## Tests et validations

```
dotnet build healthy.slnx
dotnet test Healthy.<Service>/Healthy.<Service>.slnx --filter "Category!=Integration"   # Shared, Payment, Appointment, Notification, Compliance, Directory, Gateway
dotnet test Healthy.<Service>/Healthy.<Service>.slnx --filter "Category=Integration"    # sous WSL : Payment, Appointment, Notification, Compliance, Directory
dotnet format Healthy.<Service>/Healthy.<Service>.slnx --verify-no-changes               # chaque solution touchée
cd Healthy.Web && npm ci && npm run generate:api && npx ng lint && npx ng test <projet> --watch=false --coverage && npx ng build <projet>
pwsh Healthy.Mobile/scripts/generate-api.ps1 && dotnet test Healthy.Mobile/tests/Healthy.Mobile.Core.Tests && dotnet test Healthy.Mobile/tests/Healthy.Mobile.ArchitectureTests
dotnet build Healthy.Mobile/src/Healthy.Mobile.Patient -f net10.0-android -c Release     # idem Healthy.Mobile.Pro
docker compose -f docker-compose.yml -f docker-compose.full.yml up -d --build && dotnet test Healthy.E2E/Healthy.E2E.slnx   # sous WSL
kustomize build deploy/k8s/overlays/recette | kubeconform -strict -summary
bash scripts/ci-local/ci-local.sh   # avant la PR
git status --porcelain              # vide après régénération des clients
```

Validation documentaire : `CLAUDE.md`, README, runbooks, catalogue, sécurité, DAT, spécifications ; note, cahier et matrice complets.

## Risques

| Risque | Impact | Mitigation |
| --- | --- | --- |
| **Contrat de l'agrégateur** : le prestataire retenu fonctionne autrement que le simulateur (signature, remboursement partiel impossible, délais) | Élevé | Port minimal, états d'agrégateur traduits dans l'adaptateur ; `GetRefundStatusAsync` ; interrupteur désactivé ; critères de choix déjà posés (Q2) |
| **Circuit des fonds** : encaisser pour le compte des établissements peut relever d'une activité réglementée | Élevé | Avis juridique avant signature ; aucun reversement développé ici |
| Paiement encaissé sans rendez-vous, ou rendez-vous confirmé sans paiement (messages perdus, dans le désordre ou rejoués) | Élevé | Outbox et inbox, index uniques, rattrapage, `payment-unapplied`, tests de chaque ordre d'arrivée, alerte |
| Notification falsifiée sur une route publique | Élevé | Signature, horodatage et vérification serveur systématique : une notification seule ne confirme jamais |
| `appointment.booked` déplacé : confirmation en double ou absente | Moyen | Tests existants du paiement sur place inchangés ; test de contrat par mode |
| Itération large : un service nouveau, quatre interfaces et le déploiement | Élevé | Cinq points d'arrêt ; en cas de dérive, la supervision détaillée et les reprises D18 hors menu sortent en premier, sur décision de l'utilisateur |
| Mémoire de WSL et du k3s avec un service de plus | Moyen | Une seule pile à la fois ; limites mesurées au point d'arrêt 3 |
| Base ou rôle absents sur un environnement déjà initialisé | Moyen | Runbook et contrôle par le smoke test |

## Décision de sortie

L'itération est close quand les critères 1 à 10 sont remplis, la recette jouée et la PR fusionnée avec la CI verte. **Le paiement en ligne reste désactivé en Production** jusqu'au branchement et à la recette d'un agrégateur réel, avec les avis du DPO et juridique. L'itération 18 s'appuie sur les paiements réussis pour les factures, les reçus et le solde après acompte.

## Exécution proposée

| Point d'arrêt | Tâches | Contenu |
| --- | --- | --- |
| 1 | 1 à 3 | Trace, cahier, **contrat** : validation de l'utilisateur avant tout code |
| 2 | 4 à 6 | Payment, Appointment, remboursements, supervision |
| 3 | 7 et 8 | Notification, support, exploitation, `ci-local.sh` |
| 4 | 9 à 11 | Web, mobile, jeu de recette, E2E |
| 5 | 12 | Documentation, revue de fin, campagne, PR |

Chaque point d'arrêt : implémenteur neuf, point d'avancement toutes les 5 minutes environ, délégation parallèle permise pour les parties indépendantes ; tests unitaires des solutions touchées, intégration sous WSL en une passe ; relecteur en contexte vierge **une seule fois, en fin d'itération** ; message de commit et `git add` exacts proposés, commit par l'utilisateur.

## Décisions de l'utilisateur (28/12/2026)

| N° | Question | Décision |
| --- | --- | --- |
| 1 | Agrégateur (D2) | Pas encore choisi : simulateur, adaptateur réel dans un lot séparé |
| 2 | Calcul de l'acompte (D5) | Montant de l'acte d'abord, sinon pourcentage de l'établissement |
| 3 | Tarif entier payé, annulation hors délai (D10) | Remboursement intégral |
| 4 | Acte avec acompte dans un établissement qui accepte le paiement sur place (D6) | Les deux modes, au choix du patient |

**Retenus par défaut, à confirmer à la relecture :** pas de SMS pour un échec ou une expiration (D12) ; numéro payeur conservé masqué seulement (D13) ; déplacer hors délai ne rouvre pas l'annulation gratuite (D10) ; interrupteur désactivé en Production (D6).

## Historique du plan

| Date | Modification |
| --- | --- |
| 28/12/2026 | Plan rédigé (D1 à D20) après quatre décisions de l'utilisateur |
| 28/12/2026 | Contrat validé au point d'arrêt 1 : `WasConfirmed` (annulation par le patient d'un rendez-vous jamais confirmé sans SMS), motif de remboursement visible de l'établissement seul, `redirectUrl` réservée au patient ; Flux et `deploy/recette` traités à la Task 8 (Step 4) |
