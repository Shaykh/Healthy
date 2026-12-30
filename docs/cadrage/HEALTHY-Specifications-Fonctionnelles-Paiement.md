# SENEYA – Spécifications fonctionnelles : paiement et facturation

- **Statut** : validées le 02/12/2026. Chapeau : [HEALTHY-Specifications-Fonctionnelles.md](HEALTHY-Specifications-Fonctionnelles.md).
- **Services** : Payment (paiement en ligne via l'agrégateur), Billing (factures, encaissements sur place, clôture), Appointment, Notification.

## 1. Périmètre

| Inclus (MVP) | Exclus |
| --- | --- |
| PAY-001 à PAY-013 (un seul agrégateur, C5) ; FIN-001 à FIN-003, FIN-005 à FIN-009, FIN-012 ; ETA-016, ETA-017 ; ADM-009, ADM-012 ; NFR-024 | FIN-004 détaillé par opérateur (phase 2), FIN-010 statistiques et FIN-011 export comptable (phase 2) ; BIZ-001 à BIZ-009 abonnements et commissions (modèle économique à confirmer) ; tiers payant CMU CI-009, CI-010 (phase 3) |

## 2. Règles de gestion

| ID | Règle |
| --- | --- |
| RG-060 | Montant payé en ligne : l'**acompte de l'acte** s'il est positif ; sinon le **pourcentage d'acompte de l'établissement** appliqué au tarif, arrondi au franc supérieur ; sinon le tarif entier ; **jamais plus que le tarif**. Un montant en ligne **égal au tarif** est de nature « tarif entier » (`full_fee`) quelle qu'en soit l'origine (acompte de l'acte, pourcentage de 100 %, plafonnement). Montant et nature (acompte ou tarif) sont figés sur le rendez-vous et affichés avant la confirmation de la réservation (D5). Modes proposés : en ligne si le paiement en ligne est activé et le montant positif ; sur place si l'établissement l'autorise, même avec un acompte (D6). |
| RG-061 | Un paiement n'est **réussi** qu'après une notification signée de l'agrégateur **et** la confirmation de son statut par un appel serveur ; le retour de l'application ou d'une page de redirection ne suffit jamais. |
| RG-062 | Un rendez-vous a au plus un paiement en ligne réussi ; après un échec, le patient peut réessayer tant que le créneau est retenu. |
| RG-063 | Un paiement réussi après l'expiration du créneau confirme le rendez-vous si le créneau est encore libre ; sinon il est remboursé intégralement et automatiquement, et le patient est prévenu. |
| RG-064 | Remboursements : **intégral** (reste dû) si l'établissement annule, si la plateforme suspend avec annulation, si le patient annule dans le délai gratuit, ou si le patient annule hors délai un **tarif entier** (tout montant égal au tarif, RG-060) ; **l'acompte seul est retenu** si le patient annule hors délai un rendez-vous payé par acompte (la suppression du compte suit la règle du patient) ; aucun remboursement automatique en cas d'absence. Automatique et asynchrone (D10). |
| RG-065 | Une facture est créée à la confirmation d'un rendez-vous payé en ligne (soldée par le paiement du tarif entier, **partiellement payée** après un acompte, solde au guichet) ou à l'arrivée d'un patient qui paie sur place ; montant : le tarif ; une facture au plus par rendez-vous ; tarif nul : aucune facture ; numérotation annuelle **par établissement** (D8, itération 18). **P16** : une arrivée annulée annule la facture sur place sans somme reçue (elle est gardée sinon) ; une nouvelle arrivée la rouvre sous le même numéro ; une absence annulée rétablit le tarif. Aucun encaissement n'est effacé. |
| RG-066 | Encaissement sur place : espèces, Mobile Money au guichet ou carte ; partiel autorisé ; la facture est soldée quand le cumul atteint le montant ; un encaissement n'est jamais modifié, il est annulé par une écriture inverse motivée. **Itération 18 (D10)** : moyens au guichet `cash`, `mobile_money`, `card` ; jamais au-delà du solde ; une seule écriture inverse par encaissement ; le motif ne quitte pas Billing et n'est jamais rendu au patient. L'auteur de chaque écriture est conservé et rendu aux seuls rôles de facturation de l'établissement (P11). |
| RG-067 | Le patient télécharge un reçu (PDF) pour toute facture soldée, pour lui ou une personne à sa charge. |
| RG-068 | La clôture journalière d'un site totalise les encaissements par moyen de paiement et les paiements en ligne de la journée ; elle se consulte à tout moment et se fige à minuit (heure d'Abidjan). |
| RG-069 | Toute transition d'un paiement (initié, en attente, réussi, échoué, remboursé) est conservée dans un journal non modifiable avec sa source (notification, vérification, back-office). |
| RG-070 | Un paiement resté « en attente » plus de 30 minutes est vérifié auprès de l'agrégateur ; au-delà, il est signalé en supervision. |
| RG-071 | Les frais de l'agrégateur et une éventuelle commission de la plateforme sont enregistrés sur chaque transaction (taux du contrat) ; leur répartition entre plateforme et établissement est à confirmer avec le modèle économique. |
| RG-072 | Un remboursement est initié par l'établissement (`establishment_billing`, `establishment_admin`) ou automatiquement (RG-063, RG-064) ; il ne dépasse jamais le montant payé. |

**État d'une facture selon le rendez-vous (itération 18, D9 ; à valider par la comptabilité)** :

| Cas | Effet sur la facture |
| --- | --- |
| Annulation remboursable | `cancelled` |
| Annulation avec acompte retenu (RG-064) | Ramenée à l'acompte, `paid` |
| Absence | Ramenée aux sommes reçues ; `cancelled` si rien n'a été reçu |
| `payment.refunded` | Écriture inverse ajoutée |

La clôture (RG-068) est calculée à la lecture sur la date d'enregistrement des écritures (heure d'Abidjan) ; une écriture inverse compte le jour où elle est saisie, une journée passée ne change donc plus (D12). Le reçu (RG-067) ne porte ni acte ni motif (D11).

> **Recette et développement (simulateur).** L'adresse de paiement ouvre une page statique qui annonce une simulation : aucun champ de saisie, aucune donnée de transaction, aucun script, aucun changement d'état ; le paiement aboutit par la notification. Elle n'est servie que si le simulateur est actif (jamais en Production) et la Gateway ne la route que par `SimulatorCheckout:Enabled` (désactivé par défaut).

## 3. Cycle de vie d'un paiement en ligne

```mermaid
stateDiagram-v2
  [*] --> initiated: initiatePayment
  initiated --> pending: demande acceptée par l'agrégateur
  initiated --> failed: refus immédiat
  pending --> succeeded: notification signée + vérification (RG-061), ou rattrapage
  pending --> failed: échec, annulation par le payeur, délai dépassé
  succeeded --> refunded: remboursement total abouti
  succeeded --> succeeded: remboursement partiel abouti (montant remboursé cumulé)
  failed --> failed: succès tardif reçu (journalisé, remboursé intégralement)
  refunded --> [*]
```

- Une transaction passe à `refunded` seulement quand le **remboursement total a abouti** ; un partiel la laisse `succeeded` avec un montant remboursé cumulé.
- Un succès reçu pour une transaction déjà `failed` (après un nouvel essai, par exemple) ne change pas son statut : il est inscrit au journal des transitions (entrée dédiée `late_success`) et un **remboursement intégral** est créé et rattaché (D8). L'index « une réussie par rendez-vous » n'est ainsi jamais heurté.
- Remboursement : `requested`, `pending`, `succeeded` ou `failed` ; trois essais, puis signalement en supervision (D11).
- Le motif d'un remboursement manuel est relu par les rôles de l'établissement actif seulement ; ni le patient ni la supervision ne le reçoivent, et il ne figure jamais dans un événement, un journal ni un SMS.

## 4. User stories

### US-060 — Payer en ligne avec Mobile Money
**En tant que** patiente **je veux** payer mon rendez-vous avec Orange Money **afin de** le garantir sans passer à la caisse.
**Couvre** : PAY-001, PAY-002, PAY-006, PAY-007, PAY-012 · **Règles** : RG-060, RG-061, RG-062, RG-069 · **Politiques** : POL-160, POL-161, POL-101 · **Contrats** : `initiatePayment`, `getPayment`, `receivePaymentWebhook` · `payment.succeeded`, `payment.failed`
**Critères d'acceptation**
- Étant donné un rendez-vous en attente de paiement, quand je valide le paiement sur mon téléphone, alors le rendez-vous est confirmé et je reçois le SMS dans la minute qui suit la notification de l'agrégateur.
- Étant donné une notification dont la signature est invalide, quand elle arrive, alors elle est rejetée et le paiement reste en attente.
- Étant donné que je ferme l'application pendant le paiement, quand je la rouvre, alors l'état réel du paiement est affiché.
- Étant donné un paiement échoué, quand le créneau est encore retenu, alors je peux réessayer, éventuellement avec un autre opérateur.

### US-061 — Payer sur place
**Couvre** : PAY-004 · **Règles** : RG-034 (RendezVous), RG-065 · **Politique** : POL-150 · **Contrats** : `bookAppointment` (`paymentMode = on_site`)
**Critères d'acceptation**
- Étant donné un établissement qui n'accepte pas le paiement sur place pour un acte avec acompte, quand je réserve, alors seul le paiement en ligne est proposé.

### US-062 — Retrouver mes paiements, factures et reçus
**Couvre** : PAY-008, PAY-009, PAY-011 · **Règles** : RG-067 · **Politiques** : POL-120, POL-161 · **Contrats** : `listMyInvoices`, `getInvoiceReceipt`, `getPayment`
**Critères d'acceptation**
- Étant donné une facture soldée, quand je touche « Reçu », alors un PDF à mon nom (ou au nom de mon enfant) est téléchargé, avec le montant en FCFA et l'établissement.

### US-063 — Payer pour un proche
**Couvre** : PAY-013 · **Règles** : RG-004 · **Politique** : POL-160, POL-120 (`self-or-guardian`) · **Contrats** : `initiatePayment`, `listMyPayments`
**Critères d'acceptation**
- Étant donné le rendez-vous de ma fille, quand je paie, alors le reçu est au nom de ma fille et le paiement apparaît dans mon historique.

### US-064 — Être remboursé
**Couvre** : PAY-010, PAY-011 · **Règles** : RG-063, RG-064, RG-072 · **Politique** : POL-120, POL-161 · **Contrats** : `getPayment`, `listMyPayments` · `payment.refunded`
**Critères d'acceptation**
- Étant donné un rendez-vous annulé par l'établissement, quand l'annulation est enregistrée, alors le remboursement intégral est initié automatiquement et je reçois un SMS quand il aboutit.

### US-065 — Encaisser sur place
**En tant qu'**agente d'accueil **je veux** enregistrer un paiement en espèces ou au guichet **afin de** solder la facture du patient.
**Couvre** : PAY-005, FIN-002, FIN-003, FIN-005, FIN-007, ETA-016 · **Règles** : RG-065, RG-066 · **Politique** : POL-170 · **Contrats** : `listInvoices`, `getInvoice`, `recordOnSiteSettlement`, `reverseSettlement` · `billing.invoice.settled`
**Critères d'acceptation**
- Étant donné une facture de 15 000 FCFA, quand j'encaisse 10 000 puis 5 000 FCFA, alors elle est soldée après le second encaissement.
- Étant donné une erreur de saisie, quand je veux la corriger, alors j'enregistre une écriture inverse motivée ; l'encaissement d'origine reste visible.

### US-066 — Suivre les factures et les impayés
**Couvre** : FIN-006, FIN-008 · **Politique** : POL-170 · **Contrats** : `listInvoices` (filtre de statut)
**Critères d'acceptation**
- Étant donné le filtre « impayées », quand j'affiche les factures, alors seules celles dont le solde est positif apparaissent.

### US-067 — Consulter la clôture de la journée
**Couvre** : FIN-009 · **Règles** : RG-068 · **Politique** : POL-170 · **Contrats** : `getDailyClosing`
**Critères d'acceptation**
- Étant donné la journée en cours, quand j'ouvre la clôture, alors je vois le total par moyen de paiement et le nombre de factures du site.

### US-068 — Rembourser un paiement
**Couvre** : FIN-012, ETA-017, ADM-012 · **Règles** : RG-064, RG-072 · **Politique** : POL-162 · **Contrats** : `listEstablishmentPayments`, `refundPayment` · `payment.refunded`
**Critères d'acceptation**
- Étant donné un paiement de 15 000 FCFA, quand je demande un remboursement de 20 000 FCFA, alors c'est refusé.
- Étant donné un remboursement manuel avec un motif, quand l'établissement rouvre le paiement, alors il lit le motif ; le patient, lui, ne le voit pas.

### US-069 — Superviser les paiements de la plateforme
**En tant qu'**administrateur **je veux** suivre les transactions, les échecs et les paiements en attente **afin de** détecter un incident ou une fraude.
**Couvre** : ADM-009, ADM-021, NFR-024 · **Règles** : RG-069, RG-070, RG-071 · **Politique** : POL-192 · **Contrats** : `listPlatformPayments`, `getPlatformPayment`
**Critères d'acceptation**
- Étant donné un paiement en attente depuis plus de 30 minutes, quand j'ouvre la supervision, alors il est signalé avec l'historique de ses transitions.
- Étant donné un remboursement encore `requested` ou `pending` 24 heures après sa création, quand j'ouvre la supervision, alors le paiement porte l'alerte `refund_pending_too_long` (liste, détail et filtre).
- Étant donné un paiement réussi que le rendez-vous n'a pas confirmé après 15 minutes et non remboursé en totalité, quand j'ouvre la supervision, alors il porte l'alerte `success_not_applied`.

### US-070 à US-079 — Réservées

## 4 bis. Codes d'erreur `payment.*` (itération 17)

| Code | Statut | Opération | Cause |
| --- | --- | --- | --- |
| `payment.invalid_request` | 400 | `initiatePayment` | Canal inconnu, numéro absent (Mobile Money) ou mal formé |
| `payment.invalid_query` | 400 | listes | Filtre inconnu, période incohérente |
| `payment.invalid_refund` | 400 | `refundPayment` | Montant nul ou négatif, motif absent ou trop long |
| `payment.invalid_notification` | 400 | `receivePaymentWebhook` | Corps signé illisible |
| `payment.invalid_signature` | 401 | `receivePaymentWebhook` | Signature ou horodatage absent, invalide ou périmé |
| `payment.appointment_not_found` | 404 | `initiatePayment` | Rendez-vous d'un autre patient (existence non révélée) |
| `payment.patient_not_found` | 404 | `listMyPayments` | Personne hors de la portée de l'appelant |
| `payment.not_found` | 404 | `getPayment`, `refundPayment`, `getPlatformPayment` | Paiement inconnu ou hors portée |
| `payment.unknown_provider` | 404 | `receivePaymentWebhook` | Agrégateur inconnu |
| `payment.appointment_not_ready` | 409 | `initiatePayment` | Rendez-vous pas encore connu de Payment (D3) ; réessai automatique des écrans |
| `payment.appointment_not_payable` | 409 | `initiatePayment` | Rendez-vous confirmé, annulé, expiré, retenue échue ou sur place |
| `payment.already_in_progress` | 409 | `initiatePayment` | Une transaction est ouverte (RG-062) |
| `payment.already_paid` | 409 | `initiatePayment` | Une transaction a réussi |
| `payment.not_refundable` | 409 | `refundPayment` | Paiement jamais encaissé ou déjà remboursé en totalité ; un paiement `failed` dont le succès est arrivé tard est remboursable, et la part d'un remboursement manuel échoué peut être redemandée |
| `payment.refund_exceeds_balance` | 409 | `refundPayment` | Montant supérieur au reste remboursable (RG-072) |

## 4 ter. Codes d'erreur `billing.*` (itération 18)

| Code | Statut | Opération | Cause |
| --- | --- | --- | --- |
| `billing.invalid_query` | 400 | `listInvoices`, `listMyInvoices`, `getDailyClosing` | Filtre, date ou période invalide |
| `billing.invalid_settlement` | 400 | `recordOnSiteSettlement` | Montant ou moyen invalide |
| `billing.invalid_reversal` | 400 | `reverseSettlement` | Motif absent ou de plus de 500 caractères |
| `billing.invoice_not_found` | 404 | lectures et écritures d'une facture | Facture inconnue ou hors portée |
| `billing.settlement_not_found` | 404 | `reverseSettlement` | Écriture inconnue pour cette facture |
| `billing.amount_exceeds_balance` | 409 | `recordOnSiteSettlement` | Montant supérieur au solde |
| `billing.invoice_cancelled` | 409 | `recordOnSiteSettlement` | Facture annulée |
| `billing.settlement_already_reversed` | 409 | `reverseSettlement` | Encaissement déjà contre-passé |
| `billing.settlement_not_reversible` | 409 | `reverseSettlement` | Écriture inverse ou paiement en ligne |
| `billing.receipt_unavailable` | 409 | `getInvoiceReceipt` | Facture non soldée |

## 5. Écrans

Itération 17 : les montants s'affichent en « FCFA » (`XOF` dans l'API) ; quand les deux modes de paiement sont proposés, aucun n'est présélectionné.

| Écran | Interface | Contenu principal | États particuliers |
| --- | --- | --- | --- |
| Paiement | App, web patient | Montant, choix de l'opérateur (logos absents, noms et pictogrammes), numéro payeur, instructions « Validez sur votre téléphone » | En attente (avec délai), échec (réessayer, autre opérateur), succès (récapitulatif) |
| Mes paiements et reçus | App, web patient | Liste par date, statut, bouton « Reçu » | Remboursement en cours |
| Caisse | Portail pro, tablette | Factures du jour, encaissement, écriture inverse | Facture soldée |
| Clôture | Portail pro | Totaux par moyen de paiement et par site | Journée figée |
| Paiements de l'établissement | Portail pro | Transactions en ligne, remboursements | – |
| Supervision des paiements | Back-office | Transactions, filtres de statut, alertes, historique des transitions | Aucune alerte |
