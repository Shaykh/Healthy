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
| Task 6 : remboursements et supervision | Steps 1 à 4 faits (point d'arrêt 2) |
| Task 7 : notifications et support | Faite (point d'arrêt 3) |
| Task 8 : exploitation | Faite sauf Step 3 (`ci-local.sh`) et la mise en service de Flux (Step 4), voir le point d'arrêt 3 |
| Tasks 9 à 11 : web, mobile, jeu et E2E | Faites (point d'arrêt 4) |
| Task 12 : documentation et campagne | Documentation rédigée, revue de fin faite et corrigée (point d'arrêt 5) ; campagne et PR à venir ; `ci-local.sh` non joué (remplacé par la CI) |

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

## Point d'arrêt 3 : décisions R1 à R6, Tasks 7 et 8 (28/12/2026)

Contenu produit avec l'assistance d'une IA (Claude Code), à relire avant diffusion ; les textes des SMS et de la page simulée en particulier.

### Décisions appliquées (utilisateur, 28/12/2026)

| N° | Décision appliquée |
| --- | --- |
| R1 | Page statique `/simulator/checkout/{reference}` servie par Payment si le simulateur est actif (jamais en Production), routée par la Gateway seulement si `SimulatorCheckout:Enabled` (faux par défaut ; vrai en compose et en recette). Ni champ, ni script, ni donnée, ni état ; référence validée et jamais recopiée. Hors `openapi.yaml` |
| R2, R3 | `refundPayment` accepté pour toute transaction encaissée avec un reste remboursable, y compris `failed` à succès tardif ; la part d'un remboursement manuel échoué peut être redemandée |
| R4 | Montant en ligne égal au tarif : `full_fee`, règle unique dans `PaymentModeRule` |
| R5 | L'inscription en liste d'attente est soldée à la confirmation ; l'offre utilisée est consommée dès la réservation (aucune seconde offre ouverte pour le créneau) |
| R6 | Alerte `refund_pending_too_long` : remboursement `requested` ou `pending` 24 heures après sa création |

Changements de contrat (`openapi.yaml`) : valeur `refund_pending_too_long` de `PaymentAlert` ; descriptions de `refundPayment`, `listPlatformPayments`, `bookAppointment`, `joinWaitlist`, des conditions de réservation et d'`OnlineAmountKind`. Catalogue : statuts passés à « Réalisé ». Clients Angular et .NET régénérés, deux passes identiques.

Alertes de supervision : `refund_failed` seulement s'il reste un montant dû et qu'un remboursement échoué n'est pas couvert par des remboursements aboutis postérieurs ; `success_not_applied` disparaît une fois le paiement intégralement remboursé.

### Task 7

**Notification (D12, D13).** Consommateurs `payment.failed`, `payment.refunded` et `appointment.expired` (files `notification.<routing key>`), destinataire `BookedByPatientId`. Échec et expiration : notification de l'application seule. Remboursement : SMS et notification de l'application, non désactivable. `appointment.cancelled.v2` avec `WasConfirmed` faux et `CancelledBy = patient` : application seule ; les autres cas sont inchangés. Migration `AddRefundAmountToScheduledNotifications` (`AmountXof`, effacée dès l'envoi terminé). L'annulation et le déplacement n'annulent plus que confirmation, rappel et déplacement en attente ; `appointment.expired` ne touche pas l'état du rendez-vous ; un rendez-vous jamais confirmé n'a pas de rappel. Suppression du compte : envois en attente et notifications purgés, un remboursement abouti ensuite n'est pas notifié. Une `Cause` inconnue est un échec permanent.

Textes à relire (gabarits SMS en version 3, ASCII, 160 caractères au plus) :

- annulation : « Seneya : remboursement de {montant} FCFA effectue suite a l'annulation du RDV {code}. »
- paiement non appliqué : « Seneya : votre paiement pour le RDV {code} n'a pas pu etre applique. {montant} FCFA vous sont rembourses. »
- manuel : « Seneya : remboursement de {montant} FCFA effectue sur votre paiement du RDV {code}. »
- échec (application) : « Seneya : le paiement du RDV {code} n'a pas abouti. Vous pouvez reessayer tant que le creneau est retenu. »
- expiration (application) : « Seneya : le delai de paiement du RDV {code} est depasse, le creneau n'est plus retenu. »

**Support (D16).** `supportListPatientAppointments` dans Appointment (POL-193), vue `support_patient_appointments` (`security_invoker`, colonnes `PatientId`, `Code`, `Start`, `ProfessionalDisplayName`, `SiteName`, `Status`), lue par le rôle `healthy_appointment_system` ; migration `AddSupportAppointmentsView` (droits par colonne, politique `support_read`, `guardianships` en lecture pour l'évaluation de la politique patient ; avertissement si le rôle manque). `404` `appointment.*` seulement si ni rendez-vous ni profil non effacé. Chaque consultation écrit `appointment.admin-action-recorded` (`support-view-appointments`), consommé par Compliance. Route Gateway `support-appointments-v1`, plus précise que celle de Patient.

### Task 8

Livré dans le dépôt : Dockerfile de Payment, base `HealthyPayment` et rôles (`init-payment.sql`), compose, migrations, k8s (base, overlay, politiques réseau, sondes, image Flux), scripts de déploiement et smoke test, matrices de CI, images (17), Dependabot, seuil de couverture, `ci-local.sh`, runbook et `CHAINE_CI_CD.md`.

`Booking__OnlinePaymentEnabled`, `Payment__Provider=Simulator` et `SimulatorCheckout__Enabled` sont posés dans `deploy/k8s/overlays/recette` seulement, jamais dans la base : un futur overlay de production n'en hérite pas. Deux réserves : la base porte déjà, par convention antérieure, des valeurs propres à la recette (par exemple `https://patient.recette.seneya.local` dans Notification) ; l'`appsettings.json` de Payment garde `Payment:Provider=Simulator`, que la garde refuse en Production.

Step 4 (Flux) : manifestes et runbook faits ; `flux install`, jetons GitHub et branche `deploy/recette` restent à faire par l'utilisateur (runbook, section Flux). Case non cochée.

### Tests écrits avant le code

Constatés rouges : contrat de Shared (50e événement, classification) ; R4 (domaine et application) ; R5 (application) ; R2, R3, R6 (intégration Payment, 3 échecs) ; page simulée et route Gateway ; support (application, Gateway, gestionnaire Compliance) ; Notification, annulation d'un rendez-vous non confirmé (2 échecs sur 5) et consommateurs de paiement (échec de compilation).

Non constatés rouges : test d'intégration R5 ; tests de la vue support ; consommateur d'audit d'Appointment ; purge, contrat des événements consommés et consommateurs d'intégration de Notification (écrits après le code).

### Modifications de tests existants

| Fichier | Modification et justification |
| --- | --- |
| `PaymentModeRuleTests` | Cas « égal au tarif » passés à `full_fee` (décision R4), cas ajoutés |
| `OnlinePaymentTests`, `BookingFakes`, `OnlinePaymentIntegrationTests` | Cas R4 et R5 ajoutés ; le gestionnaire reçoit la liste d'attente |
| `PaymentApiTests` | Cas R2, R3, R6 ajoutés |
| `PlatformEventContractTests`, `EventClassificationRulesTests` | 50 et 60 événements (`appointment.admin-action-recorded`) ; méthode renommée |
| `ContractCoverageHost`, `ContractCoverageTests` (Payment) | Exclusion facultative ; une seule exception exacte : `GET /simulator/checkout/{reference}` |
| `SupportRoutingTests`, `AdminActionRecordedHandlersTests`, `AdminAuditConsumerTests` | Cas ajoutés |
| `ConsentsApiTests`, `NotificationScenario` | Files nouvelles ajoutées à la préparation ; aucune assertion modifiée |
| `AgendaArchitectureTests`, `DependencyInjectionTests` | `SupportAppointmentsReader` autorisé à lire le contexte système ; port simulé |
| `AgendaRlsAndConstraintTests` | Le rôle système lit désormais les six colonnes de la vue support sur `Appointments` : `count(*)` n'est plus refusé ; remplacé par le refus des colonnes `ActLabel` et `CancellationReason` (D16) |
| `AgendaModelAndMigrationTests` | Trois vues figées au lieu de deux (vue support, D16) |
| `test-detect-changes.sh` | Payment dans la détection |
| Appointment `AgendaBrokerRoundTripTests`, `AgendaReadAndAvailabilityTests` (commit `7b08580b`) | Le jour visé par les plages passe du premier lundi à venir à J+3 : le résultat de la prochaine disponibilité ne dépend plus du jour ni de l'heure d'exécution (le calcul part de l'instant courant) ; assertions équivalentes (REV-17-007) |

### Défauts trouvés aux vérifications et corrections

| Constat | Correction |
| --- | --- |
| Image de migrations : la construction échouait sur Payment (deux contextes EF) | `--context PaymentDbContext` dans `docker/migrations/Dockerfile` ; commande ajoutée au runbook |
| Intégration Appointment : 7 échecs (colonne `Type` au lieu de `Kind` dans le nouveau test ; droit `EstablishmentId` inutile ; connexions PostgreSQL épuisées par les bases du nouveau test) | Test corrigé, droit retiré, réserves de connexions vidées ; rejeu vert |
| E2E `BookingJourneyE2ETests` : échec sur la pile avec le paiement en ligne activé (`on_site` attendu seul) | Assertion exacte `["online", "on_site"]`, rouge puis vert (2 sur 2) |
| Couverture Appointment à 92 % pour un seuil de 93 % (la CI aurait échoué) | Tests unitaires ajoutés (`BookingEdgeCasesTests`, `PaymentHoldExpiryHostedServiceTests`, `SupportAccountsControllerTests`) ; écrits après le code, aucun défaut de production révélé |

`BookingJourneyE2ETests` s'ajoute aux tests existants modifiés ; `AdminActionRecordedHandlersTests` a reçu deux cas de plus (doublon et échec de persistance).

### Validations du point d'arrêt 3 (28/12/2026)

| Vérification | Résultat réel |
| --- | --- |
| Unitaires et architecture : Appointment | 107, 319, 50, 51, 23 réussis |
| Unitaires et architecture : Compliance | 58, 67, 14, 11, 19 réussis |
| Unitaires : Shared, Gateway, Notification | 954 (61, 177, 67, 124, 525), 104, 281 réussis |
| Mobile Core et architecture | 637 et 77 réussis |
| Couverture (méthode de `ci-local`) : Appointment | avant 92 %, après 93,4 % (seuil 93) |
| Couverture : Compliance | avant 89,1 %, après 89,3 % (seuil 89) |
| Couverture : Payment, Notification | 50,4 % (seuil 47) ; 91,3 % (seuil 90) |
| Intégration sous WSL : Payment, Appointment, Notification, Compliance | 32, 76, 39, 36 réussis |
| `dotnet format --verify-no-changes` (Shared, Payment, Appointment, Notification, Compliance, Gateway, Mobile) | Aucun écart |
| `validate-k8s.sh` (kustomize, kubeconform) ; `docker compose config` | 67 et 38 ressources valides ; aucune erreur |

Pile complète sous WSL (copie, projet compose isolé, arrêtée ensuite) :

- a. réservation en ligne, `appointment.payment-requested` consommé par Payment, paiement réussi consommé par Appointment : confirmé ;
- b. notification signée du simulateur par la Gateway (204, transition `webhook`) ; notification forgée : 401 ; page simulée : 200 ;
- c. confirmation, annulation, remboursement ; SMS de confirmation, d'annulation et de remboursement lus dans Mailpit ;
- d. notification perdue : transition `succeeded` par `polling` environ 2 minutes après ;
- e. mémoire : `payment-api` 88 Mio ; conteneurs de la pile (sans les interfaces web) environ 2,1 Gio.

La vérification b à d a été faite par un test temporaire, non versionné.

**`ci-local.sh` n'a pas été joué au point d'arrêt 3** : poste trop chargé (WSL sans réponse à deux reprises, tests d'un autre projet en parallèle). Sur décision de l'utilisateur, la passe complète est confiée à la CI GitHub ; elle n'est pas déclarée réussie, et le Step 3 de la Task 8 reste non coché. Non vérifiés ici : E2E complets, builds et tests web, APK, semgrep, gitleaks, audit des dépendances.

`CLAUDE.md` (commande `dotnet ef`) ne cite que Directory et Appointment pour `--context` : Payment est à ajouter par l'utilisateur.

**Passe complète par la CI** (28/12/2026) : tous les jobs de la PR en brouillon sont verts, `integration` compris (constaté par l'utilisateur). Le Step 3 de la Task 8 reste non coché : il demande une passe de `ci-local.sh`.

**Job `integration` découpé** (demande de l'utilisateur, hors plan) : quatre groupes en parallèle (`INTEGRATION_GROUPS` de `detect-changes.sh`), réunis par un job de synthèse qui garde le nom de check obligatoire `integration`. Répartition faite sur le nombre de tests et les images communes (MinIO, Keycloak), à ajuster sur les durées mesurées. Un échec n'arrête plus les solutions suivantes du groupe. La couverture d'intégration, non bloquante, est publiée par groupe et non plus fusionnée. La libération de disque n'est faite que pour le groupe qui construit MinIO.

## Point d'arrêt 4 : Tasks 9 à 11

Produit avec l'assistance d'une IA (Claude Code, trois délégués en parallèle : web patient ; portail pro et back-office ; mobile), à relire avant diffusion ; les libellés des écrans en particulier.

### Règle d'idempotence des écrans (orchestrateur, au point d'arrêt 4)

`IdempotencyFilter` conserve et rejoue les réponses 2xx et 4xx et libère les 5xx. Après un `409` `payment.appointment_not_ready`, ou tout autre `4xx` reçu du traitement, le nouvel essai prend une **nouvelle** `Idempotency-Key`. La même clé et le même corps ne sont gardés que si l'issue est inconnue ou la demande non traitée (réseau, délai dépassé, `5xx`, `401`, `429`, `idempotency.in_progress`). Le numéro payeur n'est dans aucune donnée persistée, même en empreinte. Appliqué au web patient, au remboursement du portail pro, à l'application Patient et aux E2E (clé neuve à chaque essai).

### Task 9 : web patient, portail pro et back-office

- **Web patient** : modes proposés, montant en ligne (acompte ou tarif entier), précision « L'acompte ne concerne que le paiement en ligne. », sort exact du montant ; sans `online`, écrans de l'itération 16. Quand les deux modes existent, aucun n'est présélectionné (décision du 28/12/2026, ci-dessous). `/rendez-vous/:id/paiement` (moyen de paiement en texte et pictogramme, numéro, compte à rebours depuis `holdRemainingSeconds`, attente, échec et nouvel essai, confirmation, paiement tardif, remboursements ; relecture toutes les 5 s, « Actualiser », refus hors connexion, carte dans un nouvel onglet) ; `/paiements` (« Mes paiements ») ; « Payer » au détail et dans la liste ; notifications `payment_failed` et `payment_refunded` liées au paiement ; bouton « Menu » sous 40rem ; effacement de `sessionStorage`, y compris à la déconnexion (jeton `AUTH_SESSION_END` de `shared`).
- **Portail pro** : `/payments` (`establishment_admin`, `establishment_billing` ; filtres, détail, remboursement avec motif obligatoire et aide « aucune donnée de santé ») ; statut « En attente de paiement » dans l'agenda, rendez-vous annulable.
- **Back-office** : `/payments` et `/payments/{id}` (alertes dont `refund_pending_too_long`, frais, commission, remboursements sans motif, journal des transitions) ; volet « Rendez-vous » de l'assistance, lu à la demande (« La consultation est journalisée. »). Le nom de l'établissement est lu par la route existante `supportGetEstablishments`. Les filtres `establishmentId` et `olderThanMinutes` ne sont pas exposés à l'écran.
- Choix à relire : `formatXof` et les sévérités de statut sont dupliqués entre les deux applications  ; les montants étaient affichés en « XOF » (web) avant la décision du 28/12/2026 ; quitter la réservation après une issue inconnue efface la clé (le serveur refuse alors le doublon).

### Task 10 : applications mobiles

- **Patient** : choix « Payer en ligne » ou « Payer sur place » (aucun présélectionné), écran de paiement (`payment?appointmentId=`, relecture toutes les 3 s, horloge monotone, carte dans le navigateur du système, refus hors connexion et état marqué non à jour), « Mes paiements » (onglet Compte, première page de 100), détail (« Payer », sort exact du montant avant annulation). Un rendez-vous `pending_payment` n'entre pas dans la copie hors connexion. Manifeste Android : `<queries>` `VIEW` `http` et `https`.
- **Pro** : raccourci « Prochain rendez-vous » (au plus 5 fenêtres de 42 jours, ouvre le jour en vue Jour) ; le statut « En attente de paiement » existait déjà.

### Task 11 : jeu de recette et E2E

- **`PaymentJourneyE2ETests`** : un seul test, pour tenir la durée. Deux paiements tardifs sont lancés d'abord ; pendant leur attente, échec puis nouvel essai avec un autre opérateur, confirmation (un seul SMS), déplacement, annulation remboursée. L'état « expiré » est lu auprès du serveur avant le paiement tardif ; les deux issues de D9 sont couvertes (créneau libre : confirmé ; créneau repris : remboursé). Si la pile a une retenue de plus de 3 minutes, le test échoue aussitôt avec les deux variables à poser.
- **Variables** `HEALTHY_PAYMENT_HOLD_MINUTES` (15 par défaut) et `HEALTHY_SIMULATOR_LATE_SUCCESS_SECONDS` (960 par défaut), exposées dans `docker-compose.full.yml` sur des réglages existants (`Booking:PaymentHoldMinutes`, `Payment:Simulator:LateSuccessDelaySeconds`) ; 2 et 210 posés à la seule étape « Build and start the full stack » du job `e2e` (limite de 30 minutes inchangée) et dans `ci-local-wsl.sh` (accord de l'orchestrateur). Documentées dans `.env.example`, `CHAINE_CI_CD.md` et le README des E2E.
- **Jeu de recette (D19)** : acte avec acompte chez `seed.pro05` (propre, pour ne pas heurter la limite de trois rendez-vous avec le praticien de référence), 30 % d'acompte sur l'établissement 2, compte `seed.billing` (`establishment_billing`, établissement 1), un paiement réussi (personne à charge), un remboursé, un en attente (numéro en `02`). Aucune écriture en base : le paiement en attente est signalé « ancien » 30 minutes après son premier chargement.
- **TOTP** : le jeu s'arrête avant toute écriture, avec les comptes et la manière de retirer l'identifiant, si un compte auquel il se connecte à chaque passage a un second facteur. `seed.billing` n'est plus connecté après son invitation : un TOTP enregistré sur lui ne bloque pas le rechargement.

### Tests écrits avant ou après le code

Web patient : avant pour le paiement, la réservation en ligne, le détail, la liste, le menu, les notifications, la fiche, `AUTH_SESSION_END` et `sessionStorage` (état rouge non constaté par une exécution séparée) ; après pour « Mes paiements » et six cas de branches. Portail pro et back-office : écrits avec le code, aucun constaté rouge. Mobile : après le code, sauf `AgendaNextAppointmentTests` (avant, jamais exécuté en échec). E2E et jeu : après le code.

### Tests existants modifiés

Aucune assertion retirée ni affaiblie.

| Fichier | Modification et justification |
| --- | --- |
| patient-web `route-breadcrumb.component.spec`, `app.routes.spec`, `shell.component.spec` | Nouvelles routes et liens (2 liens passent à 3, libellés « Menu » et « Mes paiements ») |
| shared `auth.service.spec`, `auth.service.init.spec` | Cas ajoutés, champ `onAuthLogout` des doublures |
| pro-portal `app.routes.spec`, `shell.component.spec`, `route-breadcrumb.component.spec`, `agenda.component.spec` | `/payments` et statut en attente |
| back-office `app-breadcrumb.component.spec`, `support.service.spec`, `admin-shell.component.spec` | `/payments` et volet support (listes exactes complétées) |
| Mobile `BookingScreensTests` | Routes `payment` et `payments`, test ajouté (ni conservation, ni saisie de carte, ni WebView) |
| E2E `RecetteSeeder` (jeu) | Création d'un compte non praticien extraite en `EnsureStaffAccountAsync` ; contrôle du second facteur en tête de `RunAsync` |
| E2E `BookingSeedTests` (jeu) | L'établissement sans paiement sur place attendait `not_bookable` ; avec le paiement en ligne activé (D6) il propose `paymentModes` = `["online"]`. L'ancienne assertion contredisait D6 ; la fiche non publiée reste contrôlée comme avant |

### Défaut trouvé et corrigé

Détail d'un rendez-vous (web patient) : les volets « Annuler » et « Déplacer » s'ouvraient hors de l'écran à 390 pixels (titre et message non visibles sans défilement). `openPanel` donne désormais le focus au titre du volet (`tabindex="-1"`) et l'amène à l'écran. Test rouge d'abord pour le focus (2 échecs) ; l'assertion de défilement a été ajoutée avec le correctif.

### Contrôle visuel (390, 768, 1 280 pixels ; Edge, pile isolée)

Vus : fiche, réservation, paiement (formulaire, échec, attente, réussi, remboursé), rendez-vous, détail en attente, volets d'annulation (390 et 1 280), « Mes paiements », notifications, menu ; portail pro (liste, détail, remboursement refusé et demandé, agenda) ; back-office (liste, détail, volet support). Aucun débordement horizontal de page signalé ; le focus revient au bouton « Menu » après Échap. Les écrans non vus à ce premier passage et les constats qui en bloquaient la clôture sont traités dans « Contrôle visuel complété » ci-dessous.

### Validations (28/12/2026)

| Contrôle | Résultat |
| --- | --- |
| `ng test --coverage` | shared 359/359 (lignes 99,31 %, branches 94,6 %) ; patient-web 571/571 (99,76 ; 100), après un premier passage avec un échec sur un test de recherche (5,1 s, poste chargé) ; pro-portal 485/485 (99,67 ; 100) ; backoffice 389/389 (92,1 ; 80,62) |
| `ng build` (3 applications, production et development), `ng lint`, couleurs en dur (web, mobile) | OK |
| Mobile | Core 698/698, architecture 80, couverture Core 98,3 % (seuil 98), `dotnet format` OK, APK Release Patient et Pro construites |
| E2E | `dotnet format` OK ; tests du jeu sans pile 27/27 ; `PaymentJourneyE2ETests` réussi en 5 min 30 (retenue 2 min, succès tardif 210 s), au-dessus des 3 à 4 minutes visées : job `e2e` estimé à 22 minutes sur 30 ; `BookingJourneyE2ETests` 2/2 |
| Jeu `Seed` | `PaymentSeedTests` réussi deux fois (7 min 52 puis 5 s) ; les cinq autres tests `Seed` 5/5 après correction de `BookingSeedTests` ; arrêt sur TOTP enregistré constaté |

### Non vérifié

Parcours et rendu sur téléphone (CT-17-004, 025, 026, raccourci Pro), ouverture réelle du navigateur, appels mobiles à la Gateway réelle, contrôle du trafic en clair de l'APK (job `mobile`) ; CI GitHub ; `ci-local.sh` non lancé ; `Category=Seed` non exécutée d'un seul tenant après la correction (limite de codes SMS) ; étapes du cahier non jouées une à une.

### Décisions de l'utilisateur (28/12/2026)

1. **« FCFA » partout** où un montant ou un libellé est lu, en français et en anglais, écrans antérieurs compris. `formatXof` et le tube `xof` sont dans `shared` (les deux copies des portails le réexportent) ; mobile : `{0:N0}`. API, contrat, noms `...Xof`, événements et clients générés inchangés. Notification affichait déjà « FCFA » (SMS, milliers séparés par une espace ASCII) : non modifiée. Contrôle : `git grep --untracked XOF` sur les sources d'interface, Notification et Payment, hors code généré, tests et commentaires `///` : aucune occurrence ; des tests gardent la règle (`i18n-currency.spec.ts`, `CurrencyDisplayTests`). Le code de devise de Billing (donnée, sans écran) reste `XOF`.
2. **Aucun mode présélectionné** quand les deux sont proposés ; confirmer sans choix affiche « Choisissez un mode de paiement avant de confirmer. » sans appel au serveur (web : focus sur le choix ; mobile : bouton actif, message en tête). Un seul mode : aucune question. Les E2E envoient le mode à l'API : inchangés.

### Corrections après relecture du point d'arrêt 4

| Correction | Test constaté rouge |
| --- | --- |
| Un succès remplace l'erreur affichée et inversement (`NotificationService` partagé, donc les trois applications, qui avaient le même défaut) | `notification.service.spec` |
| Volet « Rendez-vous » de l'assistance : cartes empilées sous 40rem, rôles de tableau explicites | `support-appointments.component.spec` |
| Remboursement d'issue inconnue : paiement relu, saisie gardée, invitation à vérifier les remboursements | `payments.component.spec` |
| Mobile : état « paiement tardif », relu jusqu'à confirmation ou remboursement | `PaymentViewModelTests` |
| Web patient, 390 px : libellé du bouton « Ouvrir la page de paiement » rogné | Contrôle visuel (CSS, sans test) |

### Tests existants modifiés (suite)

| Fichier | Modification et justification |
| --- | --- |
| shared `notification.service.spec` (file d'attente) | Le second message passe d'`error` à `success` : une gravité opposée remplace désormais au lieu d'attendre ; la mise en file reste vérifiée. `FakeSnackBarRef` gagne `dismiss` |
| patient-web `booking.component.spec` | « sur place présélectionné » devient « aucun présélectionné » ; le cas « sur place » coche désormais le mode (décision 2) |
| patient-web, specs de montants (détail, réservation, paiement, fiche, carte de résultat, recherche, mes paiements) | Attentes « XOF » ou nombre brut remplacées par « N,NNN FCFA » (décision 1) |
| Mobile `OnlineBookingViewModelTests` | `CanConfirm` vrai sans choix, message et aucun appel à la confirmation (décision 2) |

### Contrôle visuel complété (Task 9, étape 4)

`ng serve` (configuration production, pour lire `env.js`) et réponses d'API simulées dans le navigateur, rien de versionné. Vus à 390, 768 et 1 280 pixels : expiré, paiement tardif, attente par carte, « Mes paiements » vide, remboursement abouti côté patient, volets d'annulation, liste et détail, refus sans choix de mode, `fr` et `en` ; portail pro (liste, issue inconnue, succès après erreur, actes) ; back-office (liste, détail, volet support en cartes). Aucun débordement horizontal signalé. Corrigé après captures : bouton carte rogné ; « FCFA » détaché de son montant (espace insécable) ; code de rendez-vous et tarif coupés en deux (`nowrap`). **Étape 4 cochée.**

Constats restants, non corrigés : sur un rendez-vous annulé ou expiré, l'écran de paiement affiche encore « Montant à payer » ; web patient à 390 : en-tête sur trois lignes ; bouton de fermeture du message flottant sous le texte à 390 ; antérieurs à l'itération : « 1 janvier », barre latérale du back-office en tête à 390, tableau des actes défilant à 390.

### Validations après corrections et décisions

| Contrôle | Résultat |
| --- | --- |
| `ng test --coverage` | shared 365/365 (lignes 99,32 %, branches 94,76 %) ; patient-web 574/574 (99,76 ; 100) ; pro-portal 490/490 (99,67 ; 100) ; backoffice 390/390 (92,09 ; 80,62) |
| `ng build` (production et development), `ng lint`, couleurs en dur | OK |
| Mobile | Core 701/701, architecture 83/83, couverture Core 98,3 % (seuil 98), `dotnet format` OK, APK Release Patient et Pro (0 erreur) |

E2E non rejoués : ni leur code ni les services n'ont changé depuis les validations ci-dessus.

**Correction de l'orchestrateur à la relecture du point d'arrêt 4** : l'écran de paiement (web patient et application Patient) annonçait « Montant à payer » même une fois le rendez-vous payé, annulé ou expiré. Le libellé devient « Montant » dès que rien n'est plus à payer (`amountDue`, `IsAmountDue`). Tests écrits d'abord et constatés rouges (4 cas de chaque côté), puis verts.

**Cache des images du job `e2e`** (demande de l'utilisateur, hors plan) : le job lit le cache de couches écrit par `images.yml` au lieu de tout reconstruire (`docker/bake-action` v7.5.0 épinglée par SHA, `.github/scripts/e2e-bake-override.sh`) ; détail dans `CHAINE_CI_CD.md`. Le découpage du job a été écarté : 62 % du temps était la construction, que chaque groupe aurait refaite. Vérifié sous WSL : les 17 images portent le nom attendu par compose ; image de la Gateway construite et chargée sans cache GitHub disponible. Mesuré dans la CI (premier run) : construction 24 s et démarrage 1 min 02, soit 1 min 26 au lieu de 10 min 10 ; cas favorable, le commit ne changeant que la CI et la documentation. Une modification de `Healthy.Shared` reconstruit tous les services .NET.

**Correction après la CI du lot cache** : 14 tests E2E sur 73 (`GatewayE2ETests`, `GatewayResilienceE2ETests`) recevaient `401`. La fixture demandait le jeton par défaut (`e2e-admin`) une seule fois, pour 5 minutes, et `GatewayE2EFixture.SendAsync` ne passait pas par le renouvellement de `SeedTokens` ; `PaymentJourneyE2ETests` porte la suite à 10 minutes environ. Le jeton par défaut est désormais renouvelé avant son expiration, un jeton imposé part toujours tel quel. Test sans pile `GatewayE2EFixtureTests`, constaté rouge puis vert. Durée des jetons du realm inchangée.

## Point d'arrêt 5 : Task 12, documentation (29/12/2026)

Rédigé avec l'assistance d'une IA (Claude Code), à relire avant diffusion. Base : `4bfc4a6a`. Documentation seulement : ni code, ni test, ni configuration.

- **Mis à jour** : `CLAUDE.md` (bloc « Paiement en ligne », liste des services, `--context`, mentions de l'itération 16) ; README racine et des services Appointment, Compliance, Directory, Gateway, Web et Mobile ; `Healthy.Payment/README.md` créé ; statuts du catalogue ; DAT et spécifications ; RUNBOOKS (une phrase) ; cahiers 16 et 17 ; matrice ; `planning/README.md` et `docs/realisation/README.md`.
- **Phrase corrigée au RUNBOOKS** : elle annonçait qu'un paiement non appliqué répond `payment.not_refundable`. Depuis la décision R2, un paiement encaissé, y compris un succès tardif resté `failed`, reste remboursable (`PaymentTransaction.WasCollected`, `RefundPaymentCommandHandler`).
- **Catalogue** : champs des fiches de paiement comparés aux contrats partagés, aucun écart relevé.
- **Step 1 de la Task 12 non coché** : il demande aussi `ci-local.sh` complet, **non joué** ; sur décision de l'utilisateur, la passe complète est confiée à la CI GitHub.

## Etat constate

État au 29/12/2026, d'après les preuves consignées plus haut ; elles n'ont pas été rejouées pour cette rédaction.

- Livré : service Payment et simulateur, retenue et expiration, paiement tardif, remboursements automatiques et manuels, notifications, support, supervision, exploitation (compose, k8s, CI, 17 images), web patient, portail pro, back-office, applications Patient et Pro, jeu de recette, E2E.
- Tests : unitaires, architecture, intégration (WSL), web et mobiles verts en local aux points d'arrêt 2 à 4 ; `PaymentJourneyE2ETests` et `BookingJourneyE2ETests` réussis en local au point d'arrêt 4.
- CI GitHub : verte sur la PR en brouillon au point d'arrêt 3 (constaté par l'utilisateur), sur un commit antérieur aux écrans. Verte aussi sur `4bfc4a6a`, `e2e` compris (constaté par l'utilisateur, 29/12/2026) ; à constater de nouveau après les corrections de la revue.
- Revue de fin d'itération faite et traitée (29/12/2026) : voir « Corrections de la revue de fin d'itération ».
- Campagne web et téléphone jouée le 29/12/2026 : 19 cas manuels OK, 13 anomalies ([synthèse](../recette/iteration-17.md#synthèse)). CI de la PR #78 verte sur `153ce2e4` (constaté par l'utilisateur). Volet k3s après la fusion.

## Corrections de la revue de fin d'itération

29/12/2026, avec l'assistance d'une IA (Claude Code), à relire. Revue : [iteration-17-fin-revue-1.md](../revues/iteration-17-fin-revue-1.md), sept points.

| Point | Correctif | Tests : rouge constaté, puis vert |
| --- | --- | --- |
| REV-17-001 | La soumission à l'agrégateur ne dépend plus de la requête (appel puis enregistrement, 30 s chacun) ; un délai dépassé laisse la transaction `initiated`. La référence d'une notification signée sert à l'interrogation quand la transaction n'en a pas ; montant et référence marchande toujours exigés, et une réponse sans la référence marchande de la transaction n'est alors ni rattachée ni prise pour un échec | `PaymentFlowTests` : requête annulée, délai, notification sans référence, succès tardif (4 rouges) ; 4 cas de refus ajoutés en garde |
| REV-17-003 | Seule l'annulation de l'hôte interrompt ; rattrapage et remboursements dans deux blocs séparés ; mêmes filtres côté Appointment | `PaymentFlowTests` (2), `PaymentMaintenanceHostedServiceTests` (2), `PaymentHoldExpiryHostedServiceTests` (2) |
| REV-17-004 | `IdempotencyOptions.FingerprintKey` facultative (HMAC-SHA256, sinon SHA-256 inchangé) ; Payment la dérive du secret de notification avec une étiquette fixe | `IdempotencyFilterTests` (1 rouge, 1 garde), `IdempotencyFingerprintKeyTests` sur l'hôte réel |
| REV-17-005 | Web patient et application Patient lisent le paiement (`listMyPayments`) : reste remboursable annoncé, aucun remboursement supplémentaire si tout est remboursé ou en cours, formule sans montant si le paiement est illisible. Portail pro non concerné (il n'annonce aucun montant à l'annulation) | Web : 7 échecs puis 589/589 ; mobile : cas nouveaux en échec puis 719/719 |
| REV-17-006 | Entrée `transition` de `failed` à `failed` au remboursement d'un succès tardif | `PaymentTransactionTests` (1) |
| REV-17-002 | Décision de l'utilisateur : option complète et procédure de rejeu (ci-dessous) | `PaymentFlowTests` (3 rouges) ; intégration `SuccessNotAppliedTests` écrite avec le correctif, non constatée rouge |
| REV-17-007 | Deux classes ajoutées aux tests modifiés du point d'arrêt 2 | - |

**REV-17-002** : Payment consomme `appointment.booked` (file `payment.appointment.booked`, réservations `online` seulement ; aucun événement ni champ nouveau) et date l'application sur la transaction (`AppliedAt`, conservée après la suppression d'un compte). Aucun cas légitime de confirmation en ligne sans paiement réussi n'a été trouvé (la confirmation ne suit que `payment.succeeded`, succès tardif compris) : sans lui, reprise puis file morte. Migration `AddPaymentAppliedAt` : colonne facultative, vue `platform_payments`, droit de colonne du rôle de supervision, reprise des succès existants sans `UnappliedAt` (la RLS `FORCE` est suspendue dans la transaction, sans quoi la reprise ne verrait aucune ligne). Alerte : reste dû et (`UnappliedAt`, ou `succeeded` sans `AppliedAt` depuis plus de 15 minutes, `RetrySchedule.SuccessNotAppliedAfter`) ; jauge `healthy.payment.success_not_applied` ; description du contrat précisée et clients régénérés ; procédure au [RUNBOOKS](../../RUNBOOKS.md), « Succès non appliqué ».

**Tests existants touchés** : aucune assertion retirée ni affaiblie. `PaymentFlowTests` (le faux exécuteur respecte désormais l'annulation, horloge injectable), `PaymentApiTests` (`SucceededPaymentAsync` annonce aussi la confirmation, comme la chaîne réelle), trois fichiers de tests mobiles et la spec web du détail (doublure du paiement pour REV-17-005).

**Effet au déploiement** : une requête de Payment rejouée avec la même `Idempotency-Key` à travers la mise en service (ou un changement du secret de notification) est refusée `422` pendant 24 heures.

Validations de ce lot : `dotnet build healthy.slnx` 0 erreur (2 avertissements XML, projets non touchés) ; hors intégration, Shared, Payment, Appointment et Gateway verts, couverture de lignes 72,3 % (seuil 72), 57,5 % (47, relevé à 57), 93,4 % (93) et 89,6 % (89) ; `dotnet format --verify-no-changes` des quatre solutions (deux écarts de Payment corrigés puis revérifiés) ; intégration sous WSL : Payment 37/37, Shared (idempotence) 8/8, Appointment (`OnlinePayment`) 9/9 ; web patient 589/589 (lignes 99,77 %, branches 100 %), lint et build ; mobile Core 719/719 (98,3 %), architecture 83/83, `dotnet format`. Clients régénérés : seul le client Kiota change (description de l'alerte). Non exécutés : E2E, `Seed`, `ci-local.sh`, APK, contrôle visuel, CI GitHub.

## Campagne de recette : corrections (29/12/2026)

- **ANO-17-001** (fiche annonçant « Sur place » seul alors que le créneau propose le paiement en ligne). Directory déduisait `online` du seul pourcentage d'acompte, règle de l'itération 14 devenue fausse. Le moyen `online` est désormais décidé **à la lecture** (`PublicPaymentMeans`) : interrupteur `Booking:OnlinePaymentEnabled` vrai et, pour un praticien, au moins un acte réservable en ligne au tarif non nul ; pour un établissement, un praticien publié au tarif non nul. Aucune reconstruction de la projection n'est nécessaire.
- **Exploitation** : l'interrupteur se pose à la **même valeur** sur `appointment-api` et `directory-api` (compose, recette, RUNBOOKS), sinon la fiche et le créneau se contredisent.
- **Contrat** : seules les descriptions de `acceptedPaymentMeans` changent ; clients régénérés.
- **Tests existants modifiés** : `SearchDirectoryQueryTests` (nouveau paramètre d'options des gestionnaires) et la spec `professional-profile` (libellé « En ligne »). Nouveau : `PublicPaymentMeansTests` (7 cas, 3 rouges avec l'ancienne règle).
- **ANO-17-002** : l'étape 5 du bloc 1 demandait une modification d'acte que le portail pro ne permet pas (liste et ajout seulement). Étape réécrite avec le pourcentage d'acompte de l'établissement ; écran de modification reporté à l'itération 18 (décision de l'utilisateur).
- **ANO-17-003** (ergonomie, demande de l'utilisateur) : `AppointmentCard` accepte `practitionerLink` et `siteLink` ; le web patient les fournit, le portail pro garde du texte. La fiche du praticien mène à celle de l'établissement. Le détail affiche aussi le nom de l'établissement ; « Mes rendez-vous » n'a que le nom du site, seul porté par le contrat. Tests existants complétés : `appointment-card`, `appointment-detail`, `my-appointments`, `site-card`.
- **ANO-17-004** : numéros payeurs écrits dans chaque étape du cahier. **ANO-17-005** : agenda professionnel illisible quand plages et rendez-vous se mélangent ; « fil de la journée » retenu et reporté à l'itération 18 ([maquette et décisions](../../cadrage/maquettes/README.md)).
- **ANO-17-006** (ergonomie, demande de l'utilisateur) : `PagedNotifications.unreadCount` (requis) compte les non lues de toutes les pages. Web patient : `NotificationWatch` relit la première page toutes les 30 secondes, seulement onglet visible et inscription terminée, et au retour à l'écran ; il alimente la pastille (« 99+ » au-delà de 99) et annonce les nouvelles par leur titre seul, jamais à la première lecture ni pour une notification déjà affichée. Choix d'une relecture plutôt que d'un canal poussé (aucun dans la plateforme) : l'annonce suit l'envoi de 45 secondes au plus en fonctionnement normal (tâche d'envoi de 15 s, puis relecture). Un échec de relecture est silencieux. La session n'en est pas allongée : le site renouvelle déjà son jeton à chaque expiration. Application mobile non modifiée, hors client régénéré.
- **ANO-17-007** (ergonomie, demande de l'utilisateur) : dans « Paiements » du portail pro, le détail s'ouvre sous la ligne de son paiement (`aria-expanded`, focus rendu au bouton à la fermeture). Le test existant d'un échec d'ouverture appuie désormais deux fois sur « Détail », le premier appui refermant le détail ouvert.
- **ANO-17-008** (en-têtes) : corrections de feuilles de style seulement. Web patient : sous 40rem, `shell__tools` en `display: contents` pour ranger logo, compte, menu et langue sur deux lignes ; la navigation garde sa propre ligne jusqu'à 100rem (72rem auparavant), largeur réelle nécessaire avec la police de la charte et la pastille. Portail pro : sous 40rem, navigation sur sa propre ligne, avec retour à la ligne.
- **ANO-17-009** (horaires des sites) : `openingHoursLines` (`@healthy/shared/ui`) remplace deux lectures différentes de `openingHours`, et `OpeningHoursText` applique la même règle à l'application. Quatre tests existants figeaient l'ancien affichage (clés brutes, valeurs sans jour, nombres et vides rendus) : attentes réécrites selon la nouvelle règle, sans cas retiré. Le portail n'enregistre qu'un texte libre (`text`), affiché tel que saisi quelle que soit la langue ; une saisie par jour reste à décider.
- **ANO-17-010** (application) : `Shell.ForegroundColor` défini dans les deux `AppShell.xaml` (couleur du titre) ; sans lui, MAUI dessine la flèche de retour en blanc. `ShellAppearanceTests` lit la source XAML.
- **ANO-17-011 à 013** (applications) : `ItemList<T>` (`ReplaceWith`, une seule annonce) pour les listes dont la page construit les vues par code ; `SlotPickerView` et `AgendaPage` changent le style des boutons au lieu de les reconstruire. `PaymentViewModel.TickAsync` avance le compteur avant de regarder si une lecture est en cours et garde son repère si le serveur diffère de 5 secondes au plus (horloge de WSL recalée par à-coups de 3,6 secondes ; le web, qui se recale à chaque lecture, garde ce défaut d'affichage sur un serveur à l'horloge instable). `AgendaDayView` : grille au lieu d'une rangée horizontale. Une mesure de fluidité en Debug n'est représentative qu'avec la compilation anticipée **et** la compilation des écrans, forcée par `-p:MauiXamlInflator=XamlC -p:_MauiForceXamlCForDebug=True` : en Debug, MAUI les interprète à l'ouverture, et la première option seule ne fait que les valider. `NotificationsPage` : `CollectionView` hors de tout `ScrollView`, et `ItemList` n'annonce rien si le contenu est identique (retour sur l'écran sans reconstruction). Second lot : `MyAppointmentsPage` en `CollectionView` groupée (`AppointmentGroup` et `SlotDayModel` comparés par contenu) ; `DirectoryMapView.CreateWhenReached` crée la carte au défilement et ignore des marqueurs identiques ; `SlotPickerView` dessine un jour à la fois ; `RefreshAsync` (créneaux, fiche) au retour sur la fiche d'un praticien ou d'un établissement. Conséquence assumée : la fiche elle-même (tarifs, lieux) n'est relue qu'à une nouvelle ouverture ; le récapitulatif relit toujours les conditions auprès du serveur. Une réponse tardive pour un acte abandonné est désormais ignorée.
- **Couverture de `Mobile.Core`** : 97,2 % en CI après ANO-17-009 (seuil 98 %), parce que la mesure comptait le code que .NET génère pour les expressions régulières (`RegexGenerator.g.cs`). Ce fichier rejoint le client Kiota parmi le code généré exclu (`COVERAGE_FILE_FILTERS`, `ci.yml` et `ci-local.sh`) ; seuil inchangé, 98,8 % sur le code écrit (4 424 lignes sur 4 477).
- **RUNBOOKS** : `"AppliedAt"` ajouté aux droits de rattrapage de `PaymentTransactions` (oubli trouvé en préparant la pile).

## Volet k3s après la fusion (30/12/2026)

PR #78 fusionnée (`f15f2d78`). Déploiement par images locales construites depuis ce commit (17 images), Flux non installé.

- Sauvegarde préalable des neuf bases ; rôle `healthy_payment_system` et base `HealthyPayment` créés à la main, **avant** la migration ; Job `migrations` terminé en 32 secondes.
- Rattrapages joués dans l'ordre, ceux de l'itération 16 compris (cluster resté à une version antérieure) : `republish-directory`, `publish-sites`, `rebuild-search --republish`, `republish-consents`, `republish-profiles`, `publish-settings` ; files et files mortes vides ensuite.
- `smoke-recette.sh` : **OK**, base, rôle et vues de Payment compris.
- **Keycloak** : la base est persistante sur k3s, contrairement à ce que disait le runbook. Les realms du cluster datent du 18/12/2026 et n'avaient pas le thème `seneya-pro`.
- **Remise à neuf** (décision de l'utilisateur, 30/12/2026) : volumes `data-postgres-0`, `keycloak-data` et `minio-data` supprimés (RabbitMQ conservé, files vides), redéploiement en 1 min 45, realms réimportés, thème `seneya-pro` servi, `smoke-recette.sh` **OK**. Vingt anciens pods en échec retenaient les volumes : supprimés.
- **Jeu de recette** chargé par `PaymentSeedTests` (6 min 31), avec le client temporaire `healthy-e2e` (procédure de l'[itération 14](iteration-14.md)), supprimé et absence vérifiée après chaque passage. En base : 18 professionnels, 7 établissements, 3 patients, 7 rendez-vous (5 confirmés, 1 en attente de paiement, 1 annulé), 3 paiements (réussi, en attente, remboursé) ; files et files mortes vides. `RecetteSeedTests` et `AgendaSeedTests` ensuite : 4 sur 4, comptes inchangés (aucun doublon). `BookingSeedTests` non joué (limite de codes SMS).
- Un premier passage avait échoué : l'adresse de retour du client web patient était écrite en dur dans `PatientOtpLogin` (`localhost:4201`), refusée par le realm de recette. Les volets réservation et paiement ne pouvaient donc pas être chargés sur k3s. Réglage `E2E__PatientRedirectUri` ajouté, défaut inchangé (`PatientOtpLoginTests`, rouge puis vert).
- Reprise du nœud bloquée après `k3s-killall.sh` (cgroups vides) : dépannage ajouté aux [RUNBOOKS](../../RUNBOOKS.md).
- Défaut de déploiement constaté : un service peut démarrer avant la fin des migrations quand le témoin de la passe précédente existe encore (11 erreurs de Notification en 10 secondes, sans suite). Non corrigé.
- **Recette manuelle courte sur le cluster : OK** (utilisateur, 30/12/2026, sept étapes : connexion et paiements du jeu, paiement réussi, SMS, paiement refusé, annulation, « Paiements » du portail pro et du back-office).
- WSL nettoyé ensuite (demande de l'utilisateur) : copies, images, journaux et sauvegarde d'avant la remise à neuf supprimés ; k3s arrêté et désactivé au démarrage, données du cluster conservées. Avant Flux : `sudo systemctl enable --now k3s`, puis ramener les services à une instance (ils sont à zéro) en réappliquant les manifestes ; les images locales sont à reconstruire si le nœud ne les a plus.
- Reste : Flux et `deploy/recette`.

## Limites restantes

- Simulateur seul : rien n'est prouvé contre un agrégateur réel ; ni reçu ni facture (itération 18).
- Le paramètre `fields` du contrat n'est pas appliqué par les listes de Payment.
- Remboursement accepté mais jamais abouti chez l'agrégateur : alerte après 24 heures, résolution hors plateforme.
- La page de paiement par carte du simulateur vise `localhost` en développement (ni émulateur, ni autre poste).
- Écrans : bouton de fermeture du message flottant sous le texte.
- Application Patient figée environ 5 secondes au lancement (téléphone de recette, APK Debug optimisé, mesuré deux fois) : cause non étudiée.
- Web patient : compte à rebours recalé à chaque lecture, il peut sauter si l'horloge du serveur est instable.
- `Category=Seed` non exécutée d'un seul tenant après la correction du point d'arrêt 4 (limite de codes SMS).
- **Reporté à l'itération 18** (décisions de l'utilisateur, 29/12/2026) : écran de modification d'un acte (ANO-17-002) ; « fil de la journée » de l'agenda, web et mobile (ANO-17-005) ; sur l'application Patient, liens vers les fiches du praticien et de l'établissement (ANO-17-003), compteur de notifications non lues, annonce des nouvelles et lues grisées (ANO-17-006).
- Flux et branche `deploy/recette` non en place ; run `images` de la PR #77 non vérifié.
- Supervision : l'alerte `success_not_applied` **ne détecte pas** une annulation restée en file morte côté Payment (`payment.appointment.cancelled.v2.dlq`) : le remboursement n'est jamais créé.
- Fausse alerte possible : confirmation publiée avant la déclaration de la file `payment.appointment.booked` (première mise en service), paiement réussi entre la migration et le démarrage de la nouvelle version, ou message en file morte. La reprise tient pour appliqués les succès antérieurs, sans le vérifier.

## Conditions avant mise en production

Liste propre à l'itération 17 ; celles de l'[itération 16](iteration-16.md#conditions-avant-mise-en-production) restent dues. Aucune n'est remplie à ce jour.

| N° | Condition |
| --- | --- |
| 1 | Contrat avec un agrégateur réel et adaptateur `IPaymentProvider` (authentification des notifications, remboursements, hôte de redirection), essayé sur son bac à sable ; `Booking:OnlinePaymentEnabled` reste faux d'ici là |
| 2 | Avis du DPO : vue des rendez-vous pour le support, conservation des transactions 10 ans, données transmises à l'agrégateur |
| 3 | Avis juridique sur le circuit des fonds (encaissement, reversement, acompte retenu) |
| 4 | Secrets propres à la production (notification de 32 caractères au moins, rôle `healthy_payment_system`), tirés et gardés hors du dépôt |
| 5 | Frais de l'agrégateur et commission de la plateforme fixés (à 0 aujourd'hui) |
| 6 | Alertes et métriques `healthy.payment.*` raccordées à une supervision, avec une personne désignée pour les traiter |
| 7 | Factures et reçus (itération 18), si la réglementation les impose au premier encaissement réel |
| 8 | Alerte d'exploitation sur les files mortes du paiement (liste au RUNBOOKS, « Succès non appliqué »), dont `payment.appointment.cancelled.v2.dlq` que la supervision ne détecte pas, avec une personne désignée |

## Decision de sortie

**Recette acceptée avec trois réserves** par l'utilisateur le 29/12/2026 ([synthèse](../recette/iteration-17.md#synthèse)). Revue de fin d'itération traitée, campagne web et téléphone jouée, CI de la PR verte : sortie vers `develop` par la PR #78. L'itération est close à la fusion ; restent ensuite le volet k3s, les rattrapages au déploiement et Flux. **Pas de mise en production** tant que les conditions ci-dessus ne sont pas levées.
