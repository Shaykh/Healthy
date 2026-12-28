# Iteration 17 - Notes de realisation

Paiement en ligne : la patiente paie son rendez-vous, ou celui d'un proche, par Mobile Money (simulateur) ; le créneau est retenu 15 minutes, confirmé après vérification auprès de l'agrégateur, remboursé selon des règles affichées avant la réservation. Plan : [planning/iteration-17-paiement-en-ligne.md](../../../planning/iteration-17-paiement-en-ligne.md) ; cahier : [recette/iteration-17.md](../recette/iteration-17.md).

Rédigée avec l'assistance d'une IA : à relire.

## Portée

US-016 (rendez-vous), US-031 c2, US-035 c1 et c2, US-036 c2, US-060, US-061 c1, US-063 (hors reçu), US-064, US-068, US-069 ; web patient, application Patient, portail pro, back-office ; reprises D18. **Exclus** : adaptateur d'agrégateur réel, factures et reçus (itération 18), reversement, paramètres de plateforme à l'écran.

## Decisions initiales

**Référence de base** : branche `iteration/17_paiement_en_ligne`, `bd6bc418b61dc8b31b5214d1a267aa568c453810` (`git rev-parse HEAD` au démarrage de la Task 1, arbre propre).

Décisions du plan (voir « Choix de cadrage », reprises telles quelles) :

| ID | Décision (résumé) |
| --- | --- |
| D1 | Service `Healthy.Payment`, tables sous double RLS, journal `PaymentEvents` en ajout seul |
| D2 | Simulateur seul derrière `IPaymentProvider` ; refusé en Production |
| D3 | Événements seulement entre Appointment et Payment ; `appointment.booked` à la confirmation |
| D4 | Retenue de 15 minutes bornée au début ; tâche d'expiration ; motifs `PaymentHoldExpiry` et `PaymentResult` |
| D5 | Montant : acompte de l'acte, sinon pourcentage de l'établissement, sinon tarif ; figé |
| D6 | Modes proposés ; interrupteur `Booking:OnlinePaymentEnabled` désactivé par défaut |
| D7 | Réussite : notification signée et vérification serveur, ou rattrapage |
| D8 | Au plus une transaction ouverte et une réussie par rendez-vous |
| D9 | Paiement tardif : confirmation si le créneau est libre, sinon remboursement |
| D10 | Remboursement automatique ; `RefundEligible` ; déplacer ne rouvre pas le délai |
| D11 | Remboursement manuel borné, motif obligatoire et jamais publié |
| D12 | SMS pour le remboursement ; échec et expiration dans l'application seulement ; complété au point d'arrêt 1 : annulation par le patient d'un rendez-vous jamais confirmé, application seule |
| D13 | Données minimales : numéro payeur masqué seulement |
| D14 | Contrat complété : `listMyPayments`, `getPlatformPayment`, `supportListPatientAppointments` |
| D15 | Supervision par vues en lecture seule (`healthy_payment_system`) |
| D16 | Support : rendez-vous sans acte ni motif ; avis du DPO avant toute donnée réelle |
| D17 | Écrans ; paiement retrouvable après fermeture ; refus hors connexion |
| D18 | Reprises : menu sur petit écran, `sessionStorage`, Seneya Pro, `ci-local.sh` |
| D19 | Jeu de recette, compatible avec un TOTP enregistré ou arrêt clair |
| D20 | Traçabilité ; factures et reçus à l'itération 18 |

### Précisions du plan (arbitrages de l'orchestrateur, 28/12/2026)

| N° | Précision | Où |
| --- | --- | --- |
| A1 | Un succès reçu pour une transaction déjà `failed` laisse le statut `failed` ; il est journalisé (entrée `late_success`) et un remboursement intégral est créé et rattaché : l'index « une réussie par rendez-vous » n'est jamais heurté (D8) | Spécifications paiement § 3, `PaymentTransition`, catalogue |
| A2 | `refunded` seulement au remboursement **total abouti** ; un partiel laisse `succeeded` avec un montant remboursé cumulé | Spécifications § 3, `Payment.refundedAmountXof` |
| A3 | `payment.succeeded`, `payment.failed`, `payment.refunded` et `appointment.expired` portent `PatientId` et `BookedByPatientId` (messages à `BookedByPatientId`, RG-039) ; `Code` là où Notification en a besoin | Catalogue |
| A4 | `payment.refunded` porte une cause fermée (`cancellation`, `unapplied_payment`, `manual`) ; jamais le motif saisi | Catalogue, `RefundCause` |
| A5 | `appointment.payment-unapplied` : `AppointmentId`, `PaymentId`, cause fermée | Catalogue |
| A6 | Webhook : en-têtes documentés ; `204` aussi pour une notification rejouée ; `401`, `404`. Le contrat ne documente `413` ni `429` nulle part : ils ne sont cités que dans la description | `openapi.yaml` |
| A7 | `payerPhone` en entrée seulement, réponses masquées ; aucun nom de patient côté exploitant ; transitions, frais et commission sur des schémas dédiés à la supervision (`PlatformPayment`, `PlatformPaymentDetail`) | `openapi.yaml` |
| A8 | `Appointment` : `onlineAmountXof`, `onlineAmountKind`, `holdExpiresAt` (réutilisé), `holdRemainingSeconds` (calculé par le serveur) ; `amountXof` reste le tarif. `BookingConditions` : `onlineAmountXof`, `onlineAmountKind`, `lateCancellationRefund` | `openapi.yaml` |
| A9 | Mentions « sur place seulement à l'itération 16 » retirées, les deux états de l'interrupteur décrits ; `appointment.payment_mode_unavailable` reste le refus d'un mode non proposé | `openapi.yaml` |
| A10 | `appointment.booked` : format inchangé, date de publication déplacée à la confirmation | Catalogue |

## Constats de l'après-fusion de l'itération 16 (28/12/2026)

| Point | Constat |
| --- | --- |
| Fusion | PR #77 fusionnée le 28/12/2026 à 13:22 (`addd065b`) ; `origin/develop` à ce commit |
| Run `images` | **Non vérifié** : `gh` est installé mais non authentifié sur le poste. **À vérifier par l'utilisateur avant la Task 4** |
| Déploiement Flux | **Pas en place** : la branche `deploy/recette` n'existe pas sur `origin`, et le cluster k3s local (nœud Ready, v1.37.3+k3s1) n'a pas les CRD Flux (`kustomization` inconnu). Rien n'a donc pu être déployé après la fusion. Aucune réparation tentée |

**Décision de l'utilisateur (28/12/2026)** : le Flux absent du k3s et la branche `deploy/recette` inexistante sont traités au **point d'arrêt 3** (Task 8). Le run `images` de la PR #77 reste à vérifier par l'utilisateur ; le Step 2 de la Task 1 reste non coché.

La campagne sur le cluster k3s et les nouveaux écrans sur téléphone de l'itération 16 restent également à constater.

## Validations attendues

| Quand | Validation |
| --- | --- |
| Point d'arrêt 1 (Tasks 1 à 3) | Clients régénérés ; builds et lint Angular, tests Core mobile ; tests unitaires de Gateway, Appointment, Notification, Patient, Compliance et Shared ; YAML valide ; **contrat validé par l'utilisateur** |
| Point d'arrêt 2 (Tasks 4 à 6) | Unitaires des solutions touchées ; intégration sous WSL en une passe |
| Point d'arrêt 3 (Tasks 7 et 8) | Notification, support, exploitation ; passe complète de `ci-local.sh` sans rejeu |
| Point d'arrêt 4 (Tasks 9 à 11) | Web, mobile, jeu de recette, E2E ; rendu contrôlé en image |
| Point d'arrêt 5 (Task 12) | Documentation, revue de fin, campagne, CI de la PR, 17 images |

## Avancement des taches

| Tâche | Statut |
| --- | --- |
| Task 1 : trace de réalisation | Step 1 fait ; Step 2 constaté, un point à vérifier par l'utilisateur (non coché) |
| Task 2 : cahier de recette | Rédigé ; essai des étapes sur la pile dû à la Task 11 (Step 1 non coché) |
| Task 3 : contrat | Steps 1 à 4 faits ; **point d'arrêt 1 : contrat validé le 28/12/2026**, décisions appliquées |
| Task 4 : service Payment | Steps 1 à 6 faits (point d'arrêt 2) |
| Task 5 : Appointment, retenue et résultat | Steps 1 à 5 faits (point d'arrêt 2) |
| Task 6 : remboursements et supervision | Steps 1 à 4 faits ; **point d'arrêt 2 : à relire** |
| Tasks 7 à 12 | Non commencées |

## Avancement Task 1 : trace de réalisation de l'itération 17

- **Step 1** : cette note ; section « Iteration 17 » de [docs/realisation/README.md](../README.md) ; section de la [matrice](../recette/matrice-tracabilite.md) (statuts « Prévu ») ; ligne 17 de [planning/README.md](../../../planning/README.md).
- **Step 2** : voir « Constats de l'après-fusion ». Non coché.

## Avancement Task 2 : cahier de recette

[recette/iteration-17.md](../recette/iteration-17.md) : CT-17-001 à CT-17-026, blocs jouables, campagne mobile. Les écrans et le jeu D19 n'existent pas encore : libellés, comptes, numéros payeurs et commandes propres au paiement sont marqués « à fixer (Task 11) », et aucune étape n'a été essayée sur la pile. Cette partie du Step 1 reste due, la case n'est pas cochée.

## Avancement Task 3 : contrat

### Step 1 : `openapi.yaml`

- **Routes nouvelles (3)** : `listMyPayments` (`GET /api/v1/payments/mine`, POL-120) ; `getPlatformPayment` (`GET /api/v1/admin/payments/{paymentId}`, POL-192) ; `supportListPatientAppointments` (`GET /api/v1/support/accounts/{patientId}/appointments`, POL-193, service Appointment).
- **Opérations complétées** : `initiatePayment`, `listEstablishmentPayments` (filtres `status`, `appointmentCode`, `from`, `to`), `getPayment`, `receivePaymentWebhook` (en-têtes), `refundPayment` (`409`), `listPlatformPayments` (filtres `alert`, `establishmentId`, `from`, `to` ; réponse `PagedPlatformPayments`), `listAvailableSlots`, `getBookingConditions`, `bookAppointment`, `listMyAppointments`, `getAppointment`, `cancelAppointment`, `rescheduleAppointment`, `getAgenda`, `listMyNotifications`, `supportGetAccount`.
- **Schémas nouveaux** : `PaymentChannel`, `PaymentStatus`, `PaymentFailureReason`, `RefundCause`, `PaymentAlert`, `PaymentTransition`, `PlatformPayment`, `PagedPlatformPayments`, `PlatformPaymentDetail`, `OnlineAmountKind`, `SupportAppointment`, `PagedSupportAppointments`. **Complétés** : `Payment`, `PaymentInput`, `Refund`, `RefundInput`, `Appointment`, `BookingConditions`, `BookingInput` (description), `Notification` (`kind` : `appointment_expired`, `payment_failed`, `payment_refunded`).
- **Codes** : tableau complet des `payment.*` dans les [spécifications du paiement § 4 bis](../../cadrage/HEALTHY-Specifications-Fonctionnelles-Paiement.md).
- **Mécanisme des routes non réalisées** : `ContractCoverageTests` ne contrôle que les routes exposées ; aucune liste figée n'est touchée. La Gateway garde l'entrée `NotYetRouted` du webhook, à retirer à la Task 4.

### Step 2 : catalogue

Section « Plateforme (itération 17) » (fiches champ par champ classées), § 6.2 (statut « Spécifié (itération 17) »), § 6.3, journal d'audit (actions `view-payment`, `support-view-appointments`, sujet `payment`). `RefundEligible` ajouté à `appointment.cancelled.v2` (absent = vrai). Consommateurs : Payment retiré des deux suspensions et de `directory.establishment-settings-changed` (le montant est calculé par Appointment, D5), ajouté à `patient.dependent-*` (projection `guardianships`, D1) et `patient.account-deleted` (D13) ; Notification retirée de `payment.succeeded` (la confirmation passe par `appointment.booked`, D12).

### Step 3 : sécurité, DAT, spécifications

Sécurité § 4 (politiques des trois routes, précisions de l'itération 17, rôle `healthy_payment_system`) et § 7 ; DAT § 5.1, § 7 (Payment et compléments d'Appointment) et § 10 ; RG-060 et RG-064, cycle de vie et codes (paiement) ; RG-034, RG-036, RG-037 et transition `expired` vers `confirmed` (rendez-vous).

### Step 4 : clients régénérés

- Angular : `npm run generate:api`. Kiota : `pwsh Healthy.Mobile/scripts/generate-api.ps1` ; **sortie en CRLF sous Windows** (défaut connu, D18), reconvertie en LF. Une seconde régénération des deux clients donne des fichiers identiques (empreinte comparée).
- Kiota : `Payment_status` et `PaymentInput_channel` disparaissent au profit des schémas partagés `PaymentStatus` et `PaymentChannel` ; aucun code applicatif ne les utilisait.

## Décisions au point d'arrêt 1 (utilisateur, 28/12/2026)

Contrat **validé** avec les recommandations. Les questions ci-dessous gardent l'option prise, sauf :

| Point | Décision | Où |
| --- | --- | --- |
| Q4 | Champ additif `WasConfirmed` (`bool`, classe T) dans `appointment.cancelled.v2` : faux si `pending_payment` ; absent = vrai. `WasConfirmed` faux et `CancelledBy = patient` : notification de l'application seule, sans SMS ; tous les autres cas (dont l'annulation par l'établissement d'un rendez-vous en attente) : SMS et application | Catalogue, RG-039, `cancelAppointment`, `listMyNotifications`, D12 |
| Q6 | `Refund.reason` facultatif, rendu aux rôles de l'établissement actif seulement (`getPayment` côté établissement, `listEstablishmentPayments`, `refundPayment`) ; absent pour le patient et en supervision ; jamais dans un événement, un journal ni un SMS | `openapi.yaml`, sécurité, spécifications |
| `redirectUrl` | Rendue au patient seulement, tant que la transaction est ouverte ; retirée de `PlatformPayment` et `PlatformPaymentDetail` | `openapi.yaml`, sécurité |
| Flux et `deploy/recette` | Traitement reporté au point d'arrêt 3 (Task 8) | Plan |

## Questions au point d'arrêt 1

Choix non fixés par le plan ni par les arbitrages ; l'option prise est réversible.

| N° | Question | Option prise |
| --- | --- | --- |
| Q1 | Noms des en-têtes et chaîne signée du webhook | `X-Payment-Signature`, `X-Payment-Timestamp` ; HMAC de `<horodatage>.<corps brut>` (l'horodatage est ainsi signé) |
| Q2 | `initiatePayment` : distinguer le rendez-vous d'autrui de celui pas encore connu ? | Autrui : `404` `payment.appointment_not_found` (convention « hors portée ») ; inconnu de Payment : `409` `payment.appointment_not_ready`. Conséquence : l'existence d'un identifiant déjà connu de l'appelant est déductible |
| Q3 | Notification signée portant une référence inconnue | `204` sans effet (le rattrapage couvre une course) |
| Q4 | Annulation d'un rendez-vous `pending_payment` : SMS d'annulation alors qu'aucune confirmation n'est partie ? | **Tranchée** : voir « Décisions au point d'arrêt 1 » |
| Q5 | Succès tardif alors que le praticien ou l'établissement est suspendu | Cause `slot_unavailable` (« pris ou plus réservable »), remboursement |
| Q6 | Motif d'un remboursement manuel : relu par l'établissement ou l'exploitant ? | **Tranchée** : voir « Décisions au point d'arrêt 1 » |
| Q7 | Resserrements sur des schémas jamais implémentés | `RefundInput.amountXof` minimum 1 (était 0), motif 500 au plus ; champs obligatoires ajoutés à `Payment` |
| Q8 | Filtres des listes | Ceux du Step 1 |
| Q9 | « Mes paiements » : libellés du praticien et du lieu | Code du rendez-vous seulement (Payment ne les connaît pas, D3) ; l'écran ouvre le rendez-vous |
| Q10 | Agrégateur injoignable à l'initiation (ni refus, ni accord) | Aucun code d'erreur nouveau : transaction laissée `initiated`, réglée par le rattrapage ; à préciser à la Task 4 |
| Q11 | `payment.succeeded` n'est plus consommé par Notification | « Reçu » reporté à l'itération 18 |

## Ecarts au plan et constats de la préparation

- Le plan ne cite pas, parmi les fichiers de la Task 3, les notifications de l'application : `Notification.kind` est complété pour D12.
- Gateway : `/api/v1/support/accounts/{patientId}/appointments` devra avoir une route plus précise que celle de Patient (Task 7), et les routes `/api/v1/payments` viennent avec la Task 4.

## Validations de la Task 3

| Commande | Résultat (28/12/2026) |
| --- | --- |
| Lecture de `openapi.yaml` par `js-yaml` | Valide : 112 opérations, identifiants uniques, `x-service`, `x-policy`, `x-abac` partout, aucune référence cassée |
| `npm run generate:api`, `generate-api.ps1`, puis seconde régénération | Identiques (Kiota reconverti en LF) |
| `npx ng build` patient-web, pro-portal, backoffice ; `npx ng lint` | OK |
| `npx ng test` shared, patient-web, pro-portal, backoffice | 357, 510, 437 et 353 réussis |
| Mobile : tests Core, tests d'architecture | 637 et 77 réussis |
| `dotnet test` (`Category!=Integration`) Shared | 61, 67, 517, 159, 124 réussis |
| idem Gateway | 91 réussis |
| idem Appointment | 88, 253, 48, 23, 48 réussis |
| idem Notification | 39, 139, 57, 11, 11 réussis |
| idem Patient | 48, 167, 93, 51, 21 réussis |
| idem Compliance | 58, 63, 14, 11, 19 réussis |
| `ContractCoverage` de Directory, Staff, Billing, Inventory | 2 réussis chacun |
| `ContractCoverage` de MedicalRecords | 2 réussis |
| `git diff --check` | Aucune erreur (avertissements de fin de ligne seulement) |

Non exécutés à ce point d'arrêt : tests d'intégration (Docker), `dotnet format`, APK Android, `ci-local.sh` (aucun code métier modifié).

**Rejeu après les décisions du point d'arrêt 1 (28/12/2026)** : `openapi.yaml` valide (112 opérations, aucune référence cassée) ; seconde régénération identique, LF ; `ng build` des trois applications et `ng lint` OK ; `ng test shared` 357 ; mobile Core 637, architecture 77 ; Gateway 91, Appointment 460, Notification 257, Compliance 165, tous réussis ; `git diff --check` sans erreur. Les tests Angular des applications et ceux de Shared et Patient n'ont pas été rejoués.

## Point d'arrêt 2 : Tasks 4 à 6 (28/12/2026)

Deux sous-agents en parallèle (Payment : Tasks 4 et 6 ; Appointment : Task 5), après les événements partagés posés par le coordinateur du point d'arrêt. Relecture ciblée (remboursements, confirmation et expiration, migration de Payment) et validation finale par ce dernier. **Une relecture humaine reste due avant commit**, en priorité la migration de Payment (RLS, droits) et les règles de remboursement.

**Tests rouges d'abord** : non constatés pour Payment (code écrit avant les tests) ni pour les événements partagés ; pour Appointment, constatés pour `PaymentModeRule` seulement.

### Arbitrages de l'orchestrateur

| N° | Arbitrage |
| --- | --- |
| B1 | Appel à l'agrégateur jamais dans une transaction de base : `initiated` validée, `InitiateAsync` (référence : `paymentId`), puis résultat. Agrégateur injoignable : reste `initiated`, `201`, rattrapage ; référence inconnue après 2 minutes : `failed` / `provider_error` ; après 24 heures : ouverte et signalée, jamais échouée d'office |
| B2 | Simulateur sans état : scénario, instant et montant lus dans la référence qu'il fabrique, sans numéro payeur ; vraie notification signée ; refusé en Production, comme un secret absent ou par défaut |
| B3 | Une notification valide ne fait que déclencher la vérification serveur ; un montant ou une référence discordants ne confirment jamais |
| B4 | Remboursement automatique calculé sous verrou ; annulation et paiement non appliqué ne produisent qu'un remboursement, quel que soit l'ordre ; un remboursement `failed` libère son montant ; référence de remboursement idempotente |
| B5 | Champs selon l'appelant : `redirectUrl` au patient (transaction ouverte), motif aux rôles de l'établissement, transitions, frais et commission en supervision |
| B6 | Portée système de Payment à motifs fermés ; Appointment ajoute exactement `PaymentHoldExpiry` et `PaymentResult` |
| B7 | Pourcentage d'acompte en arithmétique entière, arrondi au franc supérieur, plafonné ; règle unique |
| B8 | Interrupteur `Booking:OnlinePaymentEnabled` faux par défaut ; désactivé, expiration et résultat d'une retenue en cours restent traités |
| B9 | `WasConfirmed` et `RefundEligible` produits ici ; consommateur Notification à la Task 7 |
| B10 | Horloge injectée ; concurrence testée sur PostgreSQL |
| B11 | Exploitation reportée à la Task 8 |

Coordination : une annulation d'un rendez-vous `pending_payment` porte `RefundEligible = true` ; le rejeu d'un `payment.succeeded` déjà appliqué ne produit jamais `appointment.payment-unapplied`.

### Événements partagés

Sept événements ajoutés à `Healthy.Shared.IntegrationEvents` (`appointment.payment-requested`, `appointment.payment-unapplied`, `appointment.expired`, `payment.succeeded`, `payment.failed`, `payment.refunded`, `payment.admin-action-recorded`) et champs `RefundEligible`, `WasConfirmed` de `appointment.cancelled.v2` (absents = vrai). `appointment.admin-action-recorded` vient à la Task 7.

### Task 4 et Task 6 : Payment

- Service `Healthy.Payment` (quatre projets, six projets de tests), migration `20261228133758_InitialCreate` : transactions, journal en ajout seul, remboursements, `PayableAppointments`, `guardianships`, double RLS, index uniques partiels, vues de supervision.
- Gateway : routes `/api/v1/payments`, webhook anonyme (`POST`, 16 Kio, débit limité), `/api/v1/admin/payments`, cluster `payment-api` (port 5174) ; l'entrée `NotYetRouted` du webhook est retirée.
- Compliance : consommation de `payment.admin-action-recorded` (`view-payment`, sujet `payment`).
- Simulateur : le scénario dépend des deux derniers chiffres du numéro payeur : `01` refus, `02` sans réponse, `03` succès tardif (960 s), `04` remboursement refusé, `05` notification perdue ; tout autre numéro, et la carte, réussissent (5 s).
- Portée système **en lecture seule**, cinq motifs : `OwnershipCheck`, `NotificationLookup`, `Reconciliation`, `RefundFollowUp`, `AccountDeletion`.

### Task 5 : Appointment

- Règle unique `PaymentModeRule` (réservation, créneaux libres, prochaine disponibilité, conditions) ; `DepositPercent` projeté dans `BookingSettings`.
- Réservation en ligne (`pending_payment`, période `held`), expiration à la minute, `payment.succeeded` et `payment.failed`, reprise `expired` vers `confirmed`, `appointment.payment-unapplied`, `RefundEligible`, `WasConfirmed`.
- Migration `20261228133616_AddOnlinePayment`.
- Directory : commande `publish-settings` (aucune commande existante ne rattrapait `DepositPercent`) ; elle republie la version courante sous le même numéro.

### Modifications de tests existants

Aucune assertion retirée ni affaiblie (diff relu fichier par fichier).

| Fichier | Nature | Justification |
| --- | --- | --- |
| Appointment `Agenda/GetAgendaQueryHandlerTests` | Constructeur (horloge) | Mécanique |
| Appointment `Agenda/ListAvailableSlotsQueryHandlerTests` | Constructeur (réglages de réservation) | Mécanique |
| Appointment `Booking/CancelAndRescheduleTests`, `ReviewFixesTests`, `WaitlistAndSuspensionTests` | Constructeurs (horloge) | Mécanique : secondes restantes de la retenue |
| Appointment `Agenda/AgendaFakes`, `BookingFakes`, `Booking/BookingWorld` | Doublures | Nouvelles dépendances et nouveaux événements de domaine |
| Appointment `DependencyInjectionTests` | Test renommé de trois à six gestionnaires, doublures ajoutées | Trois événements de domaine ajoutés ; l'égalité reste exacte |
| Appointment `AgendaArchitectureTests` | Liste admise élargie à `PaymentSucceededIntegrationEventHandler` | Ne reprend pas un créneau d'un praticien suspendu (D9) |
| Appointment `BookingArchitectureTests` | Deux usages et deux motifs de portée système ajoutés | B6 ; listes toujours exactes |
| Appointment `AppointmentLifecycleTests` | `expired` vers `confirmed` : interdit devient permis | Assertion contraire au contrat validé (RG-063) |
| Shared `PlatformEventContractTests`, `EventClassificationRulesTests` | 42 vers 49 fiches, 52 vers 59 types ; exceptions de classification `internal` ; champs de `cancelled.v2` | Événements du catalogue |
| Shared `Testing/PostgreSqlFixture` | Rôle `healthy_payment_system` | Nouveau rôle |
| Gateway `AnonymousRoutesContractTests` | `NotYetRouted` vidée | Route livrée |
| Gateway `AnonymousRateLimitingTests`, `PlatformRoutingTests` ; Compliance (trois fichiers) ; Directory `SiteSettingsAndReferentialCommandTests` | Ajouts de cas | Nouvelles routes, file et commande |

### Cas de course et champs réservés

| Cas | Test |
| --- | --- |
| Notification et rattrapage simultanés ; double notification | Payment `Given_NotificationsAndReconciliationAtOnce_...`, `Given_PayableAppointment_When_PayingThenNotified_...` |
| Deux initiations ; deux remboursements | Payment `Given_TwoInitiationsAtOnce_...`, `Given_TwoFullRefundsAtOnce_...` |
| Annulation et paiement non appliqué ; annulation avant succès | Payment `Given_CancellationAndUnappliedPayment_...`, `Given_CancellationBeforeTheSuccess_...` |
| Paiement contre expiration, annulation, autre réservation ; double livraison | Appointment `OnlinePaymentIntegrationTests` (`Given_PaymentAgainstExpiry_...`, `Given_PaymentAgainstCancellation_...`, `Given_LatePaymentAgainstAnotherBookingOfTheSlot_...`, `Given_TheSamePaymentDeliveredTwiceConcurrently`) |
| `redirectUrl` ; motif selon l'appelant, profils cumulés compris | Payment `Given_Card_When_Reading_...`, `Given_ManualRefund_When_ReadByEachCaller_...` |
| Isolation, journal en ajout seul, index uniques, rôle de supervision | Payment `PaymentRlsAndConstraintTests` |

Les tests de concurrence ne prouvent pas l'absence de toute course.

### Écarts et décisions à relire

- Le « verrou de la transaction » est un verrou consultatif par rendez-vous.
- Au plus un remboursement automatique par paiement ; après son échec, seul le manuel reste.
- Un succès reçu pour un rendez-vous annulé porte la cause `unapplied_payment`.
- Le paramètre `fields` du contrat n'est pas appliqué par les listes de Payment.
- Webhook : `204` si l'agrégateur est injoignable pendant la vérification (le rattrapage reprend).
- `security_invoker` : `healthy_payment_system` lit trois colonnes de `guardianships`.
- Reprise d'un créneau refusée (`slot_unavailable`) aussi pour : trois rendez-vous à venir, chevauchement, suspension, plus d'appartenance active ; profil effacé : `appointment_cancelled`.
- Second paiement réussi d'un rendez-vous confirmé : `slot_unavailable`, faute de motif plus précis au contrat.
- Le délai gratuit non rouvert au déplacement vaut pour tous les modes de paiement.

### Contrôle de l'orchestrateur : épreuve des tests par mutation

Les tests ayant été écrits après le code, 16 règles ont été cassées une par une dans des copies jetables : 14 sont détectées (signature, fenêtre, montant, plafond, droit au remboursement, motif, `redirectUrl`, acompte retenu, tarif entier, délai après déplacement, `WasConfirmed`, rejeu, arrondi, période confirmée).

| Mutation non détectée | Conclusion |
| --- | --- |
| Verrou de ligne de la tâche d'expiration (Appointment) | Pas de trou : le jeton de version `xmin` du rendez-vous refuse l'écriture concurrente |
| Verrou consultatif des paiements (Payment) | **Trou de test** : seule protection du plafond de remboursement. Ajout de `Given_TheAppointmentLockHeld_When_TwoFullRefundsAreRequested_...` (croisement forcé), qui échoue sans le verrou ; `PaymentTransactionRunner.LockKeyOf` rendu public pour ce test. Intégration Payment : 28 réussis |

Constat de relecture : un remboursement resté `pending` chez l'agrégateur, sans échec, n'est jamais signalé en supervision (R6).

### Questions au point d'arrêt 2

| N° | Question |
| --- | --- |
| R1 | Carte : `redirectUrl` du simulateur vise `/simulator/checkout/...`, qu'aucune route ne sert (hors contrat). La page répond 404 ; le paiement aboutit après le délai. Faut-il une page, et où ? |
| R2 | Succès tardif dont le remboursement automatique échoue trois fois : la demande manuelle répond `payment.not_refundable` ; la supervision signale, sans action possible |
| R3 | Remboursement manuel en cours puis annulation : le reste seul est remboursé ; si le manuel échoue ensuite, sa part n'est pas reprise |
| R4 | Un acompte égal au tarif (ou 100 %) reste de nature `deposit`, donc retenu en cas d'annulation tardive : voulu ? |
| R5 | L'inscription en liste d'attente est soldée dès la réservation `pending_payment`, même si elle expire : la réactiver ? |
| R6 | Remboursement accepté mais jamais abouti chez l'agrégateur : aucune alerte. Le signaler après 24 heures ? |

### À reprendre à la Task 8

- Base `HealthyPayment` ; rôle `healthy_payment_system` à créer **avant** la migration (sinon les droits des vues sont omis), avec `CONNECT` et `USAGE` sur le schéma ; `CONNECT` à `healthy_app` ; création manuelle sur un volume ou un cluster existant.
- Secrets : `HEALTHY_PAYMENT_WEBHOOK_SECRET` vers `Payment__Webhook__Secret` (32 caractères au moins en Production), `HEALTHY_DB_PAYMENT_SYSTEM_PASSWORD` (nom proposé).
- Configuration : `ConnectionStrings__DefaultConnection` et `__PaymentSystem`, `Payment__AllowedRedirectHosts`, `Payment__Simulator__NotificationUrl` (la Gateway) et `__CheckoutBaseUrl` ; `Booking__OnlinePaymentEnabled` (false), `Booking__PaymentHoldMinutes` (15), `Booking__PaymentExpiry__Enabled` ; adresse du cluster `payment-api` de la Gateway (sans lui, `/health` est dégradé).
- Migrations `InitialCreate` (`--context PaymentDbContext`) et `AddOnlinePayment` ; files `appointment.payment.*` et `payment.*`.
- Rattrapages : `republish-profiles` (Patient, après création des files de Payment, pour les proches déjà connus) et `publish-settings` (Directory, `DepositPercent`).
- Dockerfile, compose, k8s, matrices et job `integration` de la CI, images, seuil de couverture, runbook.

### Non vérifié

- Aucun parcours par RabbitMQ entre Appointment et Payment ; envoi HTTP de la notification du simulateur à travers la Gateway, boucle de la tâche de fond de Payment et pile complète non joués.
- Métriques `healthy.payment.*` non testées ; absence de numéro et de motif dans les journaux de Payment vérifiée sur les parcours réussi et remboursement seulement.

### Validations du point d'arrêt 2

| Commande (28/12/2026) | Résultat |
| --- | --- |
| `dotnet build healthy.slnx` | 0 erreur (passe incrémentale) |
| `dotnet test` (`Category!=Integration`) Shared | 61, 67, 175, 124, 524 réussis |
| idem Payment | 19, 12, 23, 14, 6 réussis (74) |
| idem Appointment | 105, 289, 48, 48, 23 réussis (513) |
| idem Compliance | 58, 64, 14, 11, 19 réussis (166) |
| idem Directory | 101, 103, 32, 17, 36 réussis (289) |
| idem Gateway | 96 réussis |
| idem Notification | 39, 139, 57, 11, 11 réussis (257) |
| `dotnet format --verify-no-changes` : Shared, Payment, Appointment, Compliance, Directory, Gateway | Aucun écart |
| Intégration sous WSL (copie `~/hs-it17`) : Payment, Appointment, Compliance, Directory | 27, 71, 35, 73 réussis |

Pendant la tâche, deux échecs d'intégration non reproduits au rejeu ont été relevés par le sous-agent Appointment : un dépassement de délai Npgsql à la création d'une base PostGIS (Directory) et un seuil de temps (`...MedianTimeIsMeasured`, Appointment, test non modifié), sur une machine chargée. La passe finale ci-dessus est entièrement verte.

Non exécutés : tests Angular et mobiles (aucun code client modifié), APK, `ci-local.sh`, `dotnet test` de Patient, Staff, Billing, Inventory et MedicalRecords.
