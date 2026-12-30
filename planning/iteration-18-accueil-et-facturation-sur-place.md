# Iteration 18 - Accueil et facturation sur place

> Plan rédigé avec l'assistance d'une IA (Claude Code), **à relire avant validation**. Statut : points ouverts **tranchés le 30/12/2026** (§ « Décisions de l'utilisateur ») ; **plan validé le 30/12/2026**.

**Goal:** Le secrétariat réserve pour un patient qui appelle ou se présente, l'accueil enregistre les arrivées et suit la file d'attente, le praticien mène le rendez-vous à son terme, l'établissement encaisse sur place et clôture sa journée, et le patient retrouve ses factures et ses reçus.
**Architecture:** **Billing** est refondu sur le modèle de la plateforme (établissement, RLS, factures alimentées par les événements). **Appointment** reçoit la réservation par le secrétariat, l'arrivée, la file et la fin du rendez-vous. **Patient** reçoit le patient non réclamé et les lectures limitées à l'établissement. Aucun appel HTTP entre services : événements et outbox.
**Tech Stack:** .NET 10, ASP.NET Core, EF Core + Npgsql, PostgreSQL 19, RabbitMQ (outbox), YARP, PDFsharp/MigraDoc (MIT, D11), xUnit, Shouldly, Moq, Testcontainers ; Angular 22, Angular Material, Vitest ; .NET MAUI 10 ; GitHub Actions ; k3s de recette.
**Reference executable:** `Healthy.*/` ; contrats : `docs/api-reference/openapi.yaml`, `docs/events/catalogue-evenements.md` § 6, spécifications [rendez-vous](../docs/cadrage/HEALTHY-Specifications-Fonctionnelles-RendezVous.md) et [paiement](../docs/cadrage/HEALTHY-Specifications-Fonctionnelles-Paiement.md), `docs/cadrage/HEALTHY-Securite.md` (POL-130, 131, 150 à 156, 170), [maquette de l'agenda](../docs/cadrage/maquettes/README.md).

## Analyse de l'itération 17 et de l'existant

- **Itération 17 close** (PR #78, `f15f2d78`), recette acceptée avec trois réserves ; volet k3s recetté le 30/12/2026. **Restent** : Flux et branche `deploy/recette`, un service qui peut démarrer avant la fin des migrations, application Patient figée environ 5 secondes au lancement (itération 19 au plus tard).
- **Reports à reprendre ici** : modification d'un acte au portail pro (ANO-17-002) ; « fil de la journée » (ANO-17-005) ; sur l'application Patient, liens vers les fiches (ANO-17-003) et notifications non lues (ANO-17-006) ; factures, reçus, encaissement et clôture (US-062, US-065 à 067, reçu de US-063) ; réservation et déplacement par le secrétariat, noms des patients dans l'agenda (US-042, US-039 c2) ; patient non réclamé (RG-008, reporté depuis l'itération 13).
- **Billing est l'ancien modèle** : ni établissement ni RLS, statuts sans `partially_paid`, factures modifiables et supprimables, routes `/api/invoices` héritées, numérotation annuelle **globale** alors que RG-065 la veut **par établissement**.
- **Événements** : `appointment.patient-arrived` et `billing.invoice.settled` sont seulement spécifiés ; `appointment.completed` et `appointment.noshow` sont à recréer ; `appointment.booked` porte le **tarif** et `payment.succeeded` le **montant payé en ligne** ; aucun événement ne porte le nom d'un patient.
- **Écarts du contrat et du cadrage**, à corriger en Task 3 avant tout code :
  - aucune route pour l'écriture inverse (US-065 c2) ni pour le détail d'une facture ;
  - `Invoice` sans lignes d'encaissement, `QueueEntry` sans site ni statut ;
  - RG-042 autorise l'accueil à déclarer une absence, POL-156 la réserve au praticien ;
  - `rescheduleAppointment` est fermé au secrétariat (POL-152) ;
  - la ligne 18 du planning cite US-012 pour les actes : il s'agit d'**US-011**.
- **Consentement** : la réservation exige le consentement `data_processing` et un profil complet ; un patient sans compte n'a ni l'un ni l'autre (D3).

## Objectif

Couvrir une journée d'établissement de bout en bout : appel, réservation, arrivée, consultation, encaissement, reçu, clôture. Toute somme encaissée est tracée par une écriture jamais modifiée, et aucun patient n'est visible d'un établissement avec lequel il n'a pas de lien.

## Périmètre

**Inclus :** US-039 c2 (volet secrétariat), US-042, US-043, US-044, US-062, US-065, US-066, US-067, reçu de US-063 ; RG-008, RG-042, RG-044, RG-046, RG-065 à RG-068 ; écran des actes (US-011) ; « fil de la journée » ; reprises ANO-17-003 et 006.

**Exclus :** adaptateur réel de l'agrégateur de paiement ; export comptable et statistiques (FIN-010, FIN-011) ; abonnements et commissions ; tiers payant CMU ; appel du patient depuis la file (`called_at`)  ; fusion de dossiers d'adultes ; chiffrement, charge et AIPD (itération 19).

### Choix de cadrage

| # | Décision | Justification |
| --- | --- | --- |
| D1 | **Billing refondu** : `Invoices`, `Settlements` (ajout seul : ni `UPDATE` ni `DELETE` pour `healthy_app`), `InvoiceNumberCounters` (par établissement et année), projections `BillableAppointments`, `guardianships`, `patient_names`. Double RLS (établissement ou patient et personnes à charge). L'ancien agrégat, ses routes et ses deux événements sont **retirés** ; les anciennes factures sont **supprimées** à la migration, après sauvegarde de la base. | Modèle éprouvé aux itérations 16 et 17 ; une facture supprimable contredit RG-066. |
| D2 | **Patient non réclamé** : patient sans `KeycloakUserId`, créé par `registerPatientForEstablishment` (nom, prénom, date de naissance, téléphone). À l'inscription avec le même téléphone, nom et date de naissance confirmés, le dossier est rattaché. La création répond de la même façon que le dossier existe ailleurs ou non. | RG-008 ; l'existence d'un dossier hors établissement n'est pas révélée. |
| D3 | **Réservation par le secrétariat** : `bookAppointment` sous `active-establishment`, `on_site` seul, sans condition de consentement ni de profil complet, hors délai minimal (RG-031), limites de RG-035 maintenues. L'agent atteste avoir informé le patient ; l'attestation est journalisée. Validé par le DPO (CR du 18/12/2026). | RG-044 ; exiger un consentement dans l'application rendrait US-042 impossible. |
| D4 | **Liens établissement-patient** : projection `establishment_patients` dans Patient, alimentée par la création et par `appointment.booked`. Recherche et lecture limitées à ces liens (`404` sinon). Consultation d'une fiche journalisée. | POL-130, US-042 c2. |
| D5 | **Noms des patients** : événements `patient.*` complétés du nom affiché (classe `personal`), projeté dans Appointment et Billing, purgé à la suppression du compte, sans appel entre services. Rattrapage par `republish-profiles`. | Agenda, file, caisse et reçu en ont besoin ; pas d'appel entre services. Validé par le DPO (CR du 18/12/2026). |
| D6 | **Cycle de vie** : `arrived`, `in_consultation`, `completed`, `no_show` s'ajoutent. Arrivée le jour même seulement ; file d'un site triée par heure de rendez-vous puis d'arrivée. Absence à partir de 15 minutes, par le praticien **ou l'accueil** (RG-042 ; POL-156 corrigée). Le secrétariat peut déplacer. | RG-041, RG-042, RG-046. |
| D7 | **Patient sans rendez-vous** : réservation du créneau libre en cours ou suivant, issu des plages ; aucun rendez-vous hors plage. | Écran « Accueil » des spécifications ; la contrainte `slots_no_overlap` reste la seule règle d'occupation. |
| D8 | **Création des factures** : en ligne, dès que `appointment.booked` et `payment.succeeded` sont reçus, dans n'importe quel ordre ; sur place, à `appointment.patient-arrived`. Montant : le tarif. Tarif payé en ligne : `paid` ; acompte : `partially_paid`, solde au guichet. Une facture par rendez-vous (index unique). Tarif nul : pas de facture. | RG-065 ; les montants sont figés sur le rendez-vous. |
| D9 | **Annulation, absence, remboursement** : annulation remboursable, facture `cancelled` ; acompte retenu, facture ramenée à l'acompte et `paid` ; absence, facture ramenée aux sommes reçues (`cancelled` si rien). Un `payment.refunded` ajoute une écriture inverse. **À valider par la comptabilité.** | RG-064 ; évite des impayés fictifs. |
| D10 | **Encaissement** (`cash`, `mobile_money`, `card`) : partiel permis, jamais au-delà du solde (verrou), `Idempotency-Key`. Correction par écriture inverse motivée, une fois par encaissement ; le motif ne quitte pas Billing. | RG-066, US-065. |
| D11 | **Reçu PDF** généré à la demande pour une facture soldée, sans acte ni motif : numéro, établissement, patient, date, montant, moyens. **PDFsharp/MigraDoc** avec police embarquée. | RG-067 ; licence MIT (règle 7 du planning). QuestPDF est écarté pour sa licence. |
| D12 | **Clôture** calculée à la lecture sur la **date d'enregistrement** des écritures (Abidjan), par site et moyen de paiement, paiements en ligne à part. Une journée passée ne change plus, sans tâche de figement. | RG-068 ; les écritures sont en ajout seul. |
| D13 | **Reprise de l'existant** : `republish-appointments` (Appointment) et `republish-payments` (Payment) publient des événements **dédiés**, `appointment.snapshot` (lu par Billing et Patient) et `payment.snapshot` (lu par Billing, montant remboursé compris) ; rejeu sans effet. `appointment.booked` et `payment.succeeded` ne sont **jamais** republiés. | D20 de l'itération 17 ; Notification dédoublonne la confirmation par la date de l'événement : republier `appointment.booked` renverrait un SMS à chaque patient. |
| D14 | **« Fil de la journée »** selon la maquette : portail pro et Seneya Pro ; une section par praticien ; la bande des sept jours remplace la vue Semaine ; vue Mois conservée ; bloc libre affiché à partir de la durée de l'acte le plus court. Le filtre de site s'applique aux rendez-vous (test rouge d'abord). | Maquette retenue le 29/12/2026 ; tranche les points qu'elle laissait ouverts. |

### Précisions pour le contrat (30/12/2026)

| # | Précision |
| --- | --- |
| P1 | `getInvoice` : `GET /api/v1/invoices/{invoiceId}`, POL-170, avec ses encaissements. `reverseSettlement` : `POST /api/v1/invoices/{invoiceId}/settlements/{settlementId}/reversal`, POL-170, `Idempotency-Key`, motif obligatoire (500 caractères au plus). Le motif n'est rendu que par `getInvoice`, jamais au patient. |
| P2 | `bookAppointment` par le secrétariat : `patientId` et `patientInformed: true` obligatoires, `paymentMode = on_site`. `BookedByPatientId` devient facultatif dans les événements ; absent, le destinataire est le patient, ou son responsable s'il est à charge. |
| P3 | **POL-157 `DeclareNoShow`** (praticien et remplaçant sur leur agenda ; accueil et secrétariat sur l'établissement) pour `markNoShow` ; POL-156 garde `startConsultation` et `completeAppointment`. |
| P4 | `getQueue` : `siteId` obligatoire. |
| P5 | Nom affiché : champ `DisplayName` additif de `patient.registered`, `patient.profile-updated`, `patient.dependent-added` et `patient.dependent-updated` ; `patient.registered-by-establishment` porte aussi le téléphone. |
| P6 | `billing.invoice.settled` : notification de l'application seulement, aucun SMS. |
| P7 | **Dossier déjà connu** (décision du 30/12/2026) : téléphone, nom et date de naissance exactement identiques, l'établissement est lié au dossier existant ; sinon, nouveau dossier. Réponse identique dans les deux cas. La fiche lue par l'établissement est réduite : ni couverture, ni adresse, ni existence d'un compte. |
| P8 | **Mineur** (décision du 30/12/2026) : le secrétariat crée l'enfant **avec son responsable** (nom, prénom, téléphone, lien) ; l'enfant est une personne à charge (RG-003), le responsable suit P7. |
| P9 | **SMS d'une réservation du secrétariat pour une personne à charge** (décision du 30/12/2026) : envoyés à **chaque** responsable actif ; le dédoublonnage de Notification tient donc compte du destinataire. Une réservation faite par un responsable reste notifiée à lui seul. |
| P10 | **Créneaux du secrétariat** : `listEstablishmentSlots`, `GET /api/v1/agenda/slots`, POL-153, sans délai minimal ni condition de réservation en ligne, créneau en cours compris (D7). La fiche du praticien peut ne pas être publiée ; une suspension bloque toujours. |
| P11 | **Auteur d'un encaissement** : `recordedBy` (identifiant) conservé sur chaque écriture, rendu par `getInvoice` aux rôles de l'établissement, jamais au patient. |
| P12 | **Noms des établissements et des sites** dans Billing : projections de `directory.listing-changed` et `directory.site-changed` ; rattrapage par les commandes existantes. |
| P13 | Règles retenues : une écriture inverse et un paiement en ligne ne s'annulent pas par `reverseSettlement` ; `billing.invoice.settled` n'est pas publié par une reprise ; remboursements de `payment.snapshot` identifiés par `RefundId`. |
| P14 | **Responsable créé par le secrétariat** : date de naissance obligatoire, rôle de représentant légal. S'il a déjà un compte, il est prévenu dans l'application de l'ajout de l'enfant (cas couvert par le CR du DPO, selon l'utilisateur). |
| P15 | **Horizon** de réservation de l'établissement maintenu pour le secrétariat. |
| P16 | **Annulation d'une erreur de saisie** : `cancelArrival` (`POST /api/v1/appointments/{appointmentId}/arrive/cancel`, POL-155, `arrived` vers `confirmed`) et `cancelNoShow` (`POST …/no-show/cancel`, POL-157, `no_show` vers `confirmed`), **le jour du rendez-vous seulement**, journalisées. Événements `appointment.arrival-cancelled` et `appointment.noshow-cancelled` : Billing annule la facture sur place sans somme reçue, la garde sinon, la rouvre à une nouvelle arrivée (même numéro), et rétablit le tarif après une absence annulée. Aucun encaissement n'est effacé. |
| P17 | **Enfant déjà lié à l'établissement** (même nom, prénom et date de naissance) : `409` `patient.possible_duplicate` avec les fiches réduites déjà visibles ; l'agent ajoute le responsable à l'enfant existant (`addEstablishmentPatientGuardian`, `POST /api/v1/patients/{patientId}/guardians`, POL-131, deux responsables au plus) ou confirme une autre personne (`confirmNewPatient: true`). L'autre responsable est prévenu dans l'application. |
| P18 | **Enfant connu ailleurs** : le dossier est créé sous B sans attendre et **rien n'est dit à l'agent ni à B**. Une demande est adressée aux représentants légaux A de chaque enfant identique ayant moins de deux responsables ; à l'inscription de A s'il n'a pas de compte. Validité 30 jours. A voit l'enfant concerné et B par son prénom et l'initiale de son nom, jamais l'établissement ; l'écran dit que B verra les rendez-vous de l'enfant et que l'accord est définitif. `listMyGuardianRequests`, `acceptGuardianRequest`, `declineGuardianRequest` (POL-120) ; événement `patient.guardian-requested` (application seulement, aucun SMS). Refus ou silence : les dossiers restent séparés, sans information de B ni de l'établissement. |
| P19 | **Fusion** à l'accord de A : le dossier de A est conservé et prévaut, B devient second responsable, le dossier créé sous B est vidé de ses données et gardé comme **alias**. Événement `patient.merged` (`SourcePatientId`, `TargetPatientId`, `MergedAt`), consommé par Appointment, Billing, Payment, Notification et Compliance, qui rattachent leurs données au dossier conservé et résolvent l'alias pour tout événement tardif. Rejeu sans effet. Deux rendez-vous qui se chevauchent sont conservés (exception marquée dans `appointments_patient_no_overlap`). Motif de portée système `PatientMerge`. Preuves de consentement et journaux ne sont pas réécrits. **Irréversible**, journalisée. |
| P20 | **Échéance d'une demande** : 30 jours à compter de sa création, ou de l'inscription de A s'il n'avait pas de compte ; `patient.guardian-requested` est alors publié à cette inscription. |
| P21 | **Droits après fusion** : B, représentant légal, gère aussi les consentements de l'enfant ; chacun voit les rendez-vous pris par l'autre. L'écran d'accord le dit. |
| P22 | **Limite de deux responsables** : le refus `patient.guardian_limit_reached` rendu à l'agent est accepté, l'enfant étant déjà lié à l'établissement. |
| P23 | **Autre personne confirmée** par l'agent (`confirmNewPatient`) : aucune demande au responsable de l'homonyme lié à l'établissement. |

## Livrables

| Livrable | Chemin cible | Résultat attendu |
| --- | --- | --- |
| Contrat | `openapi.yaml`, catalogue § 6, sécurité, DAT, spécifications | Validé avant le code ; clients régénérés |
| Billing | `Healthy.Billing/` | Factures, encaissements, reçus, clôture ; ancien modèle retiré |
| Accueil | `Healthy.Appointment/`, `Healthy.Patient/` | Secrétariat, arrivée, file, fin de rendez-vous, patient non réclamé |
| Interfaces | `Healthy.Web/`, `Healthy.Mobile/` | Accueil, caisse, clôture, factures, agenda, actes, reprises |
| Exploitation | compose, `deploy/`, `.github/`, `docs/RUNBOOKS.md` | Rôles, rattrapages, CI |
| Recette | `docs/realisation/recette/iteration-18.md`, matrice, `Healthy.E2E/` | Cahier, jeu, parcours d'une journée |
| Trace | `docs/realisation/implementation-notes/iteration-18.md` | Décisions, écarts, limites |

## Tâches principales

### Task 1: Initialiser la trace de réalisation

**Files:** Create: `docs/realisation/implementation-notes/iteration-18.md` ; Modify: `planning/README.md`

- [x] **Step 1:** note : référence de base (`git rev-parse HEAD`), D1 à D14, décisions de l'utilisateur, P1 à P6, validations attendues.
- [x] **Step 2:** consigner l'état de Flux (non installé au 30/12/2026).

### Task 2: Rédiger le cahier de recette

**Files:** Create: `docs/realisation/recette/iteration-18.md`

- [ ] **Step 1:** format des cahiers 16 et 17 (liens directs, comptes, commandes prêtes à coller, campagne mobile) ; chaque étape manuelle essayée sur la pile avant d'être confiée (leçon d'ANO-17-002 et 004).

| CT | Objet | Couvre | Type |
| --- | --- | --- | --- |
| CT-18-001 | Appelant inconnu : création, réservation, SMS de confirmation | US-042 c1, RG-044, D2, D3 | Auto (E2E) + Manuel |
| CT-18-002 | Patient d'un autre établissement invisible ; création sans révélation d'un dossier existant | US-042 c2, D2, D4 | Auto |
| CT-18-003 | Inscription d'une personne non réclamée : dossier rattaché ; nom ou date différents : aucun rattachement | RG-008 | Auto + Manuel |
| CT-18-004 | Bloquer ou déplacer : conflit refusé, déplacement par le secrétariat | US-039 c2, D6 | Auto + Manuel |
| CT-18-005 | Arrivée et file d'attente triée ; arrivée un autre jour refusée ; patient sans rendez-vous | US-043, RG-046, D7 | Auto + Manuel |
| CT-18-006 | Absence refusée à 14 minutes, acceptée à 15 ; démarrage et fin ; transitions interdites | US-044, RG-041, RG-042 | Auto (horloge simulée) + Manuel |
| CT-18-007 | Facture à l'arrivée ; numérotation par établissement sans doublon en concurrence | RG-065, D8 | Auto |
| CT-18-008 | Facture d'un paiement en ligne (tarif, acompte), dans les deux ordres d'arrivée ; rejeu et reprise | RG-065, D8, D13 | Auto + Manuel |
| CT-18-009 | 15 000 FCFA : 10 000 puis 5 000 ; dépassement refusé, y compris en concurrence | US-065 c1, D10 | Auto + Manuel |
| CT-18-010 | Écriture inverse motivée ; origine visible ; journal non modifiable | US-065 c2, RG-066 | Auto + Manuel |
| CT-18-011 | Filtre « impayées » | US-066 | Auto + Manuel |
| CT-18-012 | Annulation, acompte retenu, absence, remboursement : état de la facture | D9 | Auto + Manuel |
| CT-18-013 | Reçu PDF pour moi et pour ma fille ; facture étrangère : `404` ; sans acte ni motif | US-062, US-063, RG-067 | Auto + Manuel |
| CT-18-014 | Clôture par moyen et par site ; journée passée inchangée après une écriture inverse | US-067, RG-068, D12 | Auto (horloge simulée) + Manuel |
| CT-18-015 | Isolation par établissement et par patient sur chaque table ; politiques, `x-policy`, Gateway | POL-130, 131, 150 à 156, 170 | Auto (croisé, architecture) |
| CT-18-016 | Événements conformes ; noms purgés à la suppression du compte ; aucun nom dans les journaux | D5, catalogue | Auto |
| CT-18-017 | Modifier un acte ; les rendez-vous pris gardent leur montant | US-011, ANO-17-002 | Auto + Manuel |
| CT-18-018 | « Fil de la journée » : blocs libres, « Hors plage », annulés repliés, filtre de site, clavier, lecteur d'écran, thème sombre, `en` | D14, ANO-17-005 | Auto + Manuel (web, téléphone) |
| CT-18-019 | Application Patient : liens vers les fiches, non lues, factures et reçu | ANO-17-003, 006, US-062 | Auto (Core) + Manuel (téléphone) |
| CT-18-020 | Journée complète : réservation, arrivée, consultation, encaissement, reçu, clôture | US-042 à 044, 065, 067 | Auto (E2E) + Manuel |
| CT-18-021 | Créneaux du secrétariat ; suspension bloquante | US-039 c2, D7, P10 | Auto + Manuel |
| CT-18-022 | Enfant créé avec son responsable ; SMS à chaque responsable | RG-003, RG-039, P8, P9 | Auto + Manuel |
| CT-18-023 | Auteur d'un encaissement ; noms sur le reçu et la clôture | P11, P12 | Auto + Manuel |
| CT-18-024 | Annulation d'une arrivée, sans puis avec encaissement ; nouvelle arrivée : même numéro de facture | P16, RG-041, RG-065 | Auto + Manuel |
| CT-18-025 | Annulation d'une absence le jour même, tarif rétabli ; refusée le lendemain ou si le créneau est repris | P16, RG-042 | Auto (horloge simulée) + Manuel |
| CT-18-026 | Homonyme dans l'établissement : refus « doublon possible », ajout du responsable ou confirmation ; troisième responsable refusé | P17, RG-004 | Auto + Manuel |
| CT-18-027 | Enfant connu ailleurs : aucune réponse à l'établissement ni au demandeur ne le révèle ni ne signale la demande | P18, D2 | Auto |
| CT-18-028 | Demande : ce que voit le responsable ; refus et silence de 30 jours laissent les dossiers séparés | P18, US-084 | Auto (horloge simulée) + Manuel |
| CT-18-029 | Accord et fusion : rendez-vous, factures, paiements, envois, consentements sous le dossier conservé ; rejeu sans effet ; événement tardif résolu | P19 | Auto + Manuel |
| CT-18-030 | Fusion avec deux rendez-vous qui se chevauchent : les deux sont conservés ; isolation entre établissements après fusion | P19, RG-035 | Auto (croisé) |

### Task 3: Mettre le contrat à jour

**Files:** Modify: `openapi.yaml`, catalogue, sécurité, DAT, spécifications ; clients générés

- [x] **Step 1:** OpenAPI : routes manquantes (détail de facture, écriture inverse), schémas `Invoice`, `Settlement`, `QueueEntry`, `DailyClosing`, `Appointment` (nom du patient pour l'établissement) complétés, codes `billing.*`, `appointment.*`, `patient.*`.
- [x] **Step 2:** catalogue : `patient.registered-by-establishment`, nom affiché (D5), `appointment.patient-arrived`, `appointment.completed`, `appointment.noshow`, `appointment.snapshot`, `payment.snapshot`, `billing.invoice.settled` ; retrait de `billing.invoice.created` et `.updated`.
- [x] **Step 3:** sécurité, DAT, spécifications : D3, D6, D8, D9, POL-150, 152, 156, 157, ligne 18 du planning (US-011).
- [x] **Step 4:** régénérer les deux clients ; couverture du contrat verte. **Point d'arrêt 1.**

### Task 4: Patient non réclamé et lectures de l'établissement (D2, D4, D5)

**Files:** Modify: `Healthy.Patient/`, `Healthy.Gateway/`, `Healthy.Shared/`

- [ ] **Step 1:** création, recherche, lecture ; projection `establishment_patients` sous RLS, test croisé.
- [ ] **Step 2:** rattachement à l'inscription ; nouveau motif de portée système justifié dans `PatientSystemAccessArchitectureTests`.
- [ ] **Step 3:** noms dans les événements et rattrapage ; contact SMS du patient sans compte dans Notification.

### Task 5: Appointment, secrétariat et accueil (D3, D6, D7)

**Files:** Modify: `Healthy.Appointment/`, `Healthy.Notification/`

- [ ] **Step 1:** réservation et déplacement par le secrétariat ; les tests du parcours patient restent inchangés.
- [ ] **Step 2:** arrivée, file d'attente, démarrage, fin, absence ; événements par l'outbox.
- [ ] **Step 3:** noms dans l'agenda et la file ; filtre de site étendu aux rendez-vous ; `republish-appointments`. **Point d'arrêt 2.**

### Task 6: Refondre Billing (D1, D8, D9, D13)

**Files:** Modify: `Healthy.Billing/`, `Healthy.Payment/` (`republish-payments`), `Healthy.Notification/`

- [ ] **Step 1:** modèle, migration, RLS, droits d'ajout seul, numérotation par établissement ; retrait de l'ancien modèle, des routes héritées et de leurs lignes dans les listes figées (justification écrite des tests supprimés).
- [ ] **Step 2:** consommateurs idempotents, tests de chaque ordre d'arrivée et du rejeu.
- [ ] **Step 3:** reprise des paiements existants.

### Task 7: Encaissements, reçus, clôture (D10 à D12)

**Files:** Modify: `Healthy.Billing/`, `Healthy.Gateway/`

- [ ] **Step 1:** `listInvoices`, détail, encaissement, écriture inverse ; concurrence.
- [ ] **Step 2:** `listMyInvoices`, `getInvoiceReceipt` ; rendu du PDF vérifié dans le conteneur Linux.
- [ ] **Step 3:** `getDailyClosing` ; `billing.invoice.settled` consommé par Notification. **Point d'arrêt 3.**

### Task 7 bis: Demandes de responsable et fusion (P17 à P19)

**Files:** Modify: `Healthy.Patient/`, `Healthy.Appointment/`, `Healthy.Billing/`, `Healthy.Payment/`, `Healthy.Notification/`, `Healthy.Compliance/`

- [ ] **Step 1:** détection dans l'établissement, ajout d'un responsable, demande, accord, refus, échéance ; test : aucune réponse ne révèle un dossier d'ailleurs.
- [ ] **Step 2:** `patient.merged` : alias et rattachement dans chaque service ; tests de rejeu, d'ordre et de chevauchement ; test croisé après fusion.
- [ ] **Step 3:** runbook : contrôle d'une fusion et reprise d'un service en retard. **Point d'arrêt 3 bis.**

### Task 8: Exploitation

**Files:** Modify: compose, `.env.example`, `docker/`, `deploy/`, `.github/`, `scripts/ci-local/`, `docs/RUNBOOKS.md`

- [ ] **Step 1:** rôles, secrets, politiques réseau, smoke test, seuil de couverture, groupe d'intégration.
- [ ] **Step 2:** les services attendent la fin des migrations au déploiement (défaut constaté sur k3s le 30/12/2026).
- [ ] **Step 3:** runbook : migration de Billing sur un environnement existant, ordre des rattrapages, reprise d'une facture manquante.

### Task 9: Portail pro

**Files:** Modify: `Healthy.Web/projects/pro-portal/`, `shared/`

- [ ] **Step 1:** « Accueil » (rendez-vous du jour, « Arrivé », file), prise de rendez-vous et création de patient (mineur avec responsable, « doublon possible » : ajouter le responsable ou confirmer une autre personne), annulation d'une arrivée ou d'une absence.
- [ ] **Step 2:** « Caisse » et « Clôture ».
- [ ] **Step 3:** modification d'un acte ; « fil de la journée » et commandes de fin de rendez-vous.
- [ ] **Step 4:** rendu contrôlé en image à 390, 768 et 1 280 pixels. **Point d'arrêt 4.**

### Task 10: Web patient et applications mobiles

**Files:** Modify: `Healthy.Web/projects/patient-web/`, `Healthy.Mobile/`

- [ ] **Step 1:** « Mes paiements et reçus » (web et application Patient), téléchargement et partage du PDF ; « Demandes de responsable » (accepter, refuser, avertissement avant l'accord).
- [ ] **Step 2:** application Patient : liens vers les fiches, notifications non lues.
- [ ] **Step 3:** Seneya Pro : « fil de la journée », nom du patient ; aucun nom dans le cache hors connexion sans chiffrement.

### Task 11: Jeu de recette et E2E

**Files:** Modify: `Healthy.E2E/`

- [ ] **Step 1:** volet accueil et caisse de `Seed`, idempotent : patient non réclamé, rendez-vous du jour, factures impayée, partielle et soldée.
- [ ] **Step 2:** `ReceptionDayE2ETests` (CT-18-020). **Point d'arrêt 5.**

### Task 12: Documentation et campagne

**Files:** Modify: `CLAUDE.md`, `README.md`, README des services touchés, runbooks, matrice, `planning/README.md`

- [ ] **Step 1:** documentation, statuts du catalogue, matrice.
- [ ] **Step 2:** revue de fin d'itération, campagne web et téléphone par l'utilisateur, cluster k3s après la fusion.
- [ ] **Step 3:** PR. **Point d'arrêt 6.**

## Dépendances

- **Itération 17** : close. Aucune dépendance au contrat d'agrégateur (simulateur).
- **Utilisateur** : validation du contrat au point d'arrêt 1 ; téléphone de recette.
- **DPO** : saisie par le secrétariat (D3) et noms dans les événements (D5) **validés, CR du 18/12/2026** (l'utilisateur confirme le 30/12/2026 que le CR couvre l'attestation de l'agent et la copie des noms dans Appointment et Billing ; CR non versé au dépôt). Le CR couvre aussi la demande adressée à A et la fusion (P18, P19), selon l'utilisateur (30/12/2026). Les autres avis demandés à l'itération 17 (vue du support, conservation des transactions) ne sont pas couverts par cette mention.
- **Comptabilité** : mentions obligatoires d'une facture et d'un reçu en Côte d'Ivoire, traitement de l'acompte retenu (D9). Non vérifié à ce jour.

## Critères d'acceptation

1. Le secrétariat crée un patient et réserve ; le SMS part ; un patient sans lien avec l'établissement reste invisible (US-042).
2. Arrivée, file, consultation et absence suivent RG-041, RG-042 et RG-046.
3. Chaque rendez-vous facturable a une seule facture, numérotée par établissement, y compris les paiements de l'itération 17 (RG-065).
4. Une facture se solde en plusieurs encaissements, jamais au-delà ; toute correction passe par une écriture inverse (RG-066).
5. Le patient télécharge le reçu d'une facture soldée, pour lui ou un proche (RG-067).
6. La clôture totalise par moyen et par site ; une journée passée ne change plus (RG-068).
7. Chaque table est isolée, chaque route respecte son `x-policy`, chaque événement sa fiche.
8. Un acte se modifie au portail pro ; le « fil de la journée » est conforme à la maquette, web et mobile.
9. Aucun test supprimé ou affaibli sans justification écrite ; couverture au-dessus du cliquet ; CI verte.

## Tests et validations

```
dotnet build healthy.slnx
dotnet test Healthy.<Service>/Healthy.<Service>.slnx --filter "Category!=Integration"   # Shared, Billing, Appointment, Patient, Payment, Notification, Compliance, Gateway
dotnet test Healthy.<Service>/Healthy.<Service>.slnx --filter "Category=Integration"    # sous WSL, mêmes services avec base
dotnet format Healthy.<Service>/Healthy.<Service>.slnx --verify-no-changes
cd Healthy.Web && npm ci && npm run generate:api && npx ng lint && npx ng test <projet> --watch=false --coverage && npx ng build <projet>
pwsh Healthy.Mobile/scripts/generate-api.ps1 && dotnet test Healthy.Mobile/tests/Healthy.Mobile.Core.Tests && dotnet test Healthy.Mobile/tests/Healthy.Mobile.ArchitectureTests
docker compose -f docker-compose.yml -f docker-compose.full.yml up -d --build && dotnet test Healthy.E2E/Healthy.E2E.slnx   # sous WSL
kustomize build deploy/k8s/overlays/recette | kubeconform -strict -summary
```

## Risques

| Risque | Impact | Mitigation |
| --- | --- | --- |
| **Itération trop large** (refonte de Billing, accueil, agenda, quatre interfaces) | Élevé | Six points d'arrêt ; en cas de dérive, l'écran des actes, les reprises mobiles puis le « fil de la journée » sortent en premier, sur décision de l'utilisateur |
| Facture manquante ou en double (ordre des événements, rejeu) | Élevé | Index unique par rendez-vous, inbox, tests de chaque ordre, rattrapages |
| Diffusion des noms de patients dans deux nouvelles bases | Élevé | Nom seul, RLS, purge, test ; validé par le DPO (CR du 18/12/2026) |
| Rattachement d'un dossier à la mauvaise personne | Élevé | Téléphone vérifié par code, nom et date exacts, journalisation |
| Doublons de patients adultes non réclamés | Moyen | Rapprochement exact (P7) ; fusion des adultes hors périmètre |
| **Fusion à tort** (homonyme) : B accède aux rendez-vous de l'enfant d'un autre | Élevé | Accord explicite et informé de A ; aucun rapprochement automatique ; validé par le DPO (CR du 18/12/2026) |
| **Fusion partielle** entre services | Élevé | Alias dans chaque service, rejeu sans effet, tests de chaque ordre d'arrivée, reprise au runbook |
| Retrait de l'ancien Billing : factures existantes supprimées (accepté) | Moyen | Sauvegarde de la base avant migration, vérifiée ; aucune production |
| Police ou rendu PDF absents dans le conteneur | Moyen | Police embarquée, test sous Linux dès la Task 7 |

## Décision de sortie

L'itération est close quand les critères 1 à 9 sont remplis, la recette jouée et la PR fusionnée avec la CI verte. L'itération 19 s'appuie sur la facturation et l'accueil pour la charge, l'accessibilité et l'AIPD. Aucune donnée réelle avant l'avis de la comptabilité et la levée des conditions de production des itérations 16 et 17.

## Exécution proposée

| Point d'arrêt | Tâches | Contenu |
| --- | --- | --- |
| 1 | 1 à 3 | Trace, cahier, **contrat** validé avant tout code |
| 2 | 4 et 5 | Patient, secrétariat, accueil |
| 3 | 6 et 7 | Billing |
| 3 bis | 7 bis | Demandes de responsable et fusion |
| 4 | 8 et 9 | Exploitation, portail pro |
| 5 | 10 et 11 | Web patient, mobile, E2E |
| 6 | 12 | Documentation, revue de fin, campagne, PR |

Chaque point d'arrêt : implémenteur neuf, point d'avancement toutes les 5 minutes environ, délégation parallèle permise ; tests unitaires des solutions touchées, intégration sous WSL en une passe ; relecteur en contexte vierge **une seule fois, en fin d'itération** ; message de commit et `git add` exacts proposés, commit par l'utilisateur.

**Charge estimée : ≈ 26 j/h** (contre 6 au découpage initial) : 18 au plan, 2 pour les mineurs et les SMS multiples, 1 pour P16, 4 à 5 pour la fusion.

## Décisions de l'utilisateur (30/12/2026)

| N° | Question | Décision |
| --- | --- | --- |
| 1 | Découpage | **Une seule itération** (≈ 18 j/h) |
| 2 | Réservation par le secrétariat (D3) | Attestation de l'agent, journalisée ; validé par le DPO (CR du 18/12/2026) |
| 3 | Noms des patients (D5) | Transmis par les événements |
| 4 | Acompte retenu et absence (D9) | Facture ramenée aux sommes reçues ; à confirmer par la comptabilité |
| 5 | Factures de l'ancien Billing (D1) | Suppression à la migration, après sauvegarde |
| 6 | Vue Semaine (D14) | Remplacée par la bande des sept jours |

## Historique du plan

| Date | Modification |
| --- | --- |
| 30/12/2026 | Plan proposé (D1 à D14), six points à trancher |
| 30/12/2026 | Six points tranchés par l'utilisateur ; une seule itération |
| 30/12/2026 | D3 (réservation par le secrétariat) et D5 (noms dans les événements) validées par le DPO (CR du 18/12/2026, selon l'utilisateur) |
| 30/12/2026 | **Plan validé par l'utilisateur** ; D13 corrigée (événements de reprise dédiés), précisions P1 à P6, attente des migrations déplacée en Task 8 |
| 30/12/2026 | Après la rédaction du contrat : P7 à P13 (décisions de l'utilisateur sur les dossiers connus, les mineurs, les SMS et les ajouts techniques) |
| 30/12/2026 | P14 à P19 (décisions de l'utilisateur) : annulation d'une arrivée ou d'une absence, fusion des dossiers d'enfant avec accord ; Task 7 bis ; charge ≈ 26 j/h |
| 30/12/2026 | **Contrat validé par l'utilisateur (point d'arrêt 1)**, avec P20 à P23 ; Tasks 4 et 5 à lancer après les commits, Task 6 après l'avis de la comptabilité |
