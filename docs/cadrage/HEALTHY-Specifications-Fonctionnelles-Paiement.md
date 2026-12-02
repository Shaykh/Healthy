# HEALTHY – Spécifications fonctionnelles : paiement et facturation

- **Statut** : validées le 02/12/2026. Chapeau : [HEALTHY-Specifications-Fonctionnelles.md](HEALTHY-Specifications-Fonctionnelles.md).
- **Services** : Payment (paiement en ligne via l'agrégateur), Billing (factures, encaissements sur place, clôture), Appointment, Notification.

## 1. Périmètre

| Inclus (MVP) | Exclus |
| --- | --- |
| PAY-001 à PAY-013 (un seul agrégateur, C5) ; FIN-001 à FIN-003, FIN-005 à FIN-009, FIN-012 ; ETA-016, ETA-017 ; ADM-009, ADM-012 ; NFR-024 | FIN-004 détaillé par opérateur (phase 2), FIN-010 statistiques et FIN-011 export comptable (phase 2) ; BIZ-001 à BIZ-009 abonnements et commissions (modèle économique à confirmer) ; tiers payant CMU CI-009, CI-010 (phase 3) |

## 2. Règles de gestion

| ID | Règle |
| --- | --- |
| RG-060 | Le montant payé en ligne est le tarif de l'acte, ou l'acompte s'il en est défini un ; il est affiché avant la confirmation de la réservation. |
| RG-061 | Un paiement n'est **réussi** qu'après une notification signée de l'agrégateur **et** la confirmation de son statut par un appel serveur ; le retour de l'application ou d'une page de redirection ne suffit jamais. |
| RG-062 | Un rendez-vous a au plus un paiement en ligne réussi ; après un échec, le patient peut réessayer tant que le créneau est retenu. |
| RG-063 | Un paiement réussi après l'expiration du créneau confirme le rendez-vous si le créneau est encore libre ; sinon il est remboursé intégralement et automatiquement, et le patient est prévenu. |
| RG-064 | Remboursements : intégral si l'établissement annule, si la plateforme suspend avec annulation, ou si le patient annule dans le délai gratuit ; acompte retenu si le patient annule hors délai ; aucun remboursement automatique en cas d'absence. |
| RG-065 | Une facture est créée à la confirmation d'un rendez-vous payé en ligne (soldée par le paiement) ou à l'arrivée d'un patient qui paie sur place ; numérotation annuelle par établissement (existante). |
| RG-066 | Encaissement sur place : espèces, Mobile Money au guichet ou carte ; partiel autorisé ; la facture est soldée quand le cumul atteint le montant ; un encaissement n'est jamais modifié, il est annulé par une écriture inverse motivée. |
| RG-067 | Le patient télécharge un reçu (PDF) pour toute facture soldée, pour lui ou une personne à sa charge. |
| RG-068 | La clôture journalière d'un site totalise les encaissements par moyen de paiement et les paiements en ligne de la journée ; elle se consulte à tout moment et se fige à minuit (heure d'Abidjan). |
| RG-069 | Toute transition d'un paiement (initié, en attente, réussi, échoué, remboursé) est conservée dans un journal non modifiable avec sa source (notification, vérification, back-office). |
| RG-070 | Un paiement resté « en attente » plus de 30 minutes est vérifié auprès de l'agrégateur ; au-delà, il est signalé en supervision. |
| RG-071 | Les frais de l'agrégateur et une éventuelle commission de la plateforme sont enregistrés sur chaque transaction (taux du contrat) ; leur répartition entre plateforme et établissement est à confirmer avec le modèle économique. |
| RG-072 | Un remboursement est initié par l'établissement (`establishment_billing`, `establishment_admin`) ou automatiquement (RG-063, RG-064) ; il ne dépasse jamais le montant payé. |

## 3. Cycle de vie d'un paiement en ligne

```mermaid
stateDiagram-v2
  [*] --> initiated: initiatePayment
  initiated --> pending: demande acceptée par l'agrégateur
  initiated --> failed: refus immédiat
  pending --> succeeded: notification signée + vérification (RG-061)
  pending --> failed: échec, annulation par le payeur, délai dépassé
  succeeded --> refunded: remboursement total
  succeeded --> succeeded: remboursement partiel (montant remboursé cumulé)
  failed --> [*]
  refunded --> [*]
```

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
**Couvre** : PAY-013 · **Règles** : RG-004 · **Politique** : POL-160 (`self-or-guardian`) · **Contrats** : `initiatePayment`
**Critères d'acceptation**
- Étant donné le rendez-vous de ma fille, quand je paie, alors le reçu est au nom de ma fille et le paiement apparaît dans mon historique.

### US-064 — Être remboursé
**Couvre** : PAY-010, PAY-011 · **Règles** : RG-063, RG-064, RG-072 · **Politique** : POL-120, POL-161 · **Contrats** : `getPayment` · `payment.refunded`
**Critères d'acceptation**
- Étant donné un rendez-vous annulé par l'établissement, quand l'annulation est enregistrée, alors le remboursement intégral est initié automatiquement et je reçois un SMS quand il aboutit.

### US-065 — Encaisser sur place
**En tant qu'**agente d'accueil **je veux** enregistrer un paiement en espèces ou au guichet **afin de** solder la facture du patient.
**Couvre** : PAY-005, FIN-002, FIN-003, FIN-005, FIN-007, ETA-016 · **Règles** : RG-065, RG-066 · **Politique** : POL-170 · **Contrats** : `listInvoices`, `recordOnSiteSettlement` · `billing.invoice.settled`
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

### US-069 — Superviser les paiements de la plateforme
**En tant qu'**administrateur **je veux** suivre les transactions, les échecs et les paiements en attente **afin de** détecter un incident ou une fraude.
**Couvre** : ADM-009, ADM-021, NFR-024 · **Règles** : RG-069, RG-070, RG-071 · **Politique** : POL-192 · **Contrats** : `listPlatformPayments`
**Critères d'acceptation**
- Étant donné un paiement en attente depuis plus de 30 minutes, quand j'ouvre la supervision, alors il est signalé avec l'historique de ses transitions.

### US-070 à US-079 — Réservées

## 5. Écrans

| Écran | Interface | Contenu principal | États particuliers |
| --- | --- | --- | --- |
| Paiement | App, web patient | Montant, choix de l'opérateur (logos absents, noms et pictogrammes), numéro payeur, instructions « Validez sur votre téléphone » | En attente (avec délai), échec (réessayer, autre opérateur), succès (récapitulatif) |
| Mes paiements et reçus | App, web patient | Liste par date, statut, bouton « Reçu » | Remboursement en cours |
| Caisse | Portail pro, tablette | Factures du jour, encaissement, écriture inverse | Facture soldée |
| Clôture | Portail pro | Totaux par moyen de paiement et par site | Journée figée |
| Paiements de l'établissement | Portail pro | Transactions en ligne, remboursements | – |
| Supervision des paiements | Back-office | Transactions, filtres de statut, alertes, historique des transitions | Aucune alerte |
