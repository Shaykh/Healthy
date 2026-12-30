# SENEYA – Spécifications fonctionnelles : rendez-vous, agenda, accueil, notifications

- **Statut** : validées le 02/12/2026. Chapeau : [HEALTHY-Specifications-Fonctionnelles.md](HEALTHY-Specifications-Fonctionnelles.md).
- **Services** : Appointment, Notification ; Patient (patients d'établissement), Staff (actes), Payment (paiement en ligne).

## 1. Périmètre

| Inclus (MVP) | Exclus |
| --- | --- |
| RDV-001 à RDV-007, RDV-010 à RDV-017, RDV-019 à RDV-022 ; AGE-001 à AGE-014 ; PRO-008, PRO-009 ; SEC-003 à SEC-006 ; ETA-012 à ETA-014 ; COM-002, COM-003, COM-009, COM-010 (lien d'assistance) | RDV-008 questionnaire, RDV-009 documents, RDV-018 préparation (phase 2) ; AGE-015 synchronisation externe (phase 2) ; COM-001 push (phase 2) ; COM-004 à COM-008 messagerie et rappels médicaux (phase 2) ; SEC-007 à SEC-010 (phase 2, sauf traçabilité déjà assurée) |

## 2. Règles de gestion

| ID | Règle |
| --- | --- |
| RG-030 | Les créneaux sont générés à partir des règles de disponibilité (jour, plage, site, actes) ; leur durée est celle de l'acte choisi ; ils sont réservables jusqu'à l'horizon de l'établissement (défaut 60 jours). |
| RG-031 | Un créneau n'est plus réservable en ligne moins de 2 heures avant son début (paramétrable de 0 à 72 h) ; le secrétariat peut toujours réserver. |
| RG-032 | Un créneau ne peut porter qu'un rendez-vous actif ; deux réservations simultanées du même créneau donnent une seule réussite, l'autre reçoit `appointment.slot_unavailable`. |
| RG-033 | Un praticien ne peut avoir deux créneaux qui se chevauchent, **quel que soit l'établissement**. |
| RG-034 | Paiement sur place (si l'établissement l'autorise) : le rendez-vous est confirmé immédiatement. Paiement en ligne : le créneau est retenu 15 minutes (statut « en attente de paiement ») ; sans paiement réussi dans ce délai, le rendez-vous expire et le créneau est libéré. La retenue est bornée au début du rendez-vous ; un rendez-vous en attente de paiement compte dans la limite de RG-035, s'annule mais ne se déplace pas (itération 17, D4). |
| RG-035 | Un patient a au plus 3 rendez-vous futurs actifs avec un même praticien et jamais deux rendez-vous qui se chevauchent. **Itération 18 (P19)** : une fusion de dossiers conserve les rendez-vous qui se chevauchent et peut dépasser la limite de 3 ; les limites s'appliquent ensuite aux nouvelles réservations. |
| RG-036 | Le patient annule sans frais jusqu'à 24 heures avant (paramétrable) ; plus tard, l'annulation reste possible et, pour un rendez-vous payé en ligne par **acompte**, l'acompte est retenu ; un **tarif entier** payé est remboursé même hors délai (D10). Les conditions, dont le sort de la somme, sont affichées **avant** la réservation et avant l'annulation. |
| RG-037 | Déplacer un rendez-vous réserve le nouveau créneau puis libère l'ancien, en une seule opération ; les règles de délai de RG-036 s'appliquent ; un paiement déjà fait est reporté, sans nouveau paiement ni remboursement ; déplacer après la fin du délai gratuit ne rouvre pas ce délai (D10). |
| RG-038 | Un rendez-vous annulé par l'établissement est remboursé intégralement et le patient est prévenu par SMS. |
| RG-039 | SMS envoyés : confirmation immédiate (toujours), rappel la veille à 18 h et 2 heures avant (désactivables par le patient), annulation et déplacement (toujours). Destinataire : le patient, ou son responsable pour une personne à charge. Contenu conforme au composant SmsMessage : sans accents, 160 caractères, **sans motif ni spécialité**. **Exception** (itération 17) : quand le patient annule un rendez-vous jamais confirmé (en attente de paiement), seule une notification de l'application est créée, sans SMS ; l'annulation par l'établissement envoie toujours le SMS. **Itération 18 (P9)** : pour une personne à charge dont la réservation vient du secrétariat, **chaque** responsable actif reçoit les SMS ; une réservation faite par un responsable reste notifiée à lui seul. |
| RG-040 | Liste d'attente : quand un créneau correspondant se libère, une offre est envoyée par SMS aux inscrits dans l'ordre d'inscription, valable 30 minutes ; le premier qui réserve l'obtient ; l'inscription expire à la date de fin souhaitée ; elle n'est soldée qu'à la **confirmation** du rendez-vous (sur place : à la réservation ; en ligne : après paiement, paiement tardif compris), l'offre utilisée étant consommée dès la réservation. |
| RG-041 | Statuts et transitions : voir § 3 ; toute autre transition est refusée (`appointment.invalid_transition`). Deux retours (itération 18, P16) : arrivée annulée et absence annulée, le jour du rendez-vous seulement. |
| RG-042 | « Absent » est déclarable à partir de 15 minutes après l'heure du rendez-vous, par le praticien (ou son remplaçant) sur son agenda, l'accueil ou le secrétariat (POL-157, itération 18). Une absence saisie par erreur s'annule le jour même par les mêmes rôles. |
| RG-043 | Pour une personne à charge, la réservation est faite par un de ses responsables (RG-004) ; le rendez-vous est au nom de la personne à charge. |
| RG-044 | Le secrétariat réserve pour un patient de l'établissement ou crée le patient (RG-008) ; le paiement est alors sur place. La réservation n'exige ni consentement enregistré dans l'application ni profil complet ; l'agent atteste avoir informé le patient et l'attestation est journalisée (D3, itération 18, validée par le DPO, CR du 18/12/2026). Le délai minimal de RG-031 ne s'applique pas ; les limites de RG-035 restent. Un patient sans rendez-vous reçoit le créneau libre en cours ou suivant des plages : aucun rendez-vous hors plage (D7). Pour un enfant, le secrétariat le crée avec son responsable (RG-003). Les créneaux se lisent sans délai minimal ni condition de réservation en ligne, créneau en cours compris (P10) ; la fiche du praticien peut ne pas être publiée, une suspension bloque toujours. |
| RG-045 | Bloquer une plage qui contient des rendez-vous est refusé tant qu'ils ne sont pas annulés ou déplacés. |
| RG-046 | L'arrivée est enregistrée le jour du rendez-vous ; la file d'attente d'un site est ordonnée par heure de rendez-vous, puis par heure d'arrivée. |
| RG-047 | Le praticien voit son agenda dans chaque établissement où il exerce ; secrétariat, accueil et `establishment_admin` voient les agendas de tous les praticiens de l'établissement actif. |
| RG-048 | Les heures sont affichées à l'heure d'Abidjan (UTC+0, sans heure d'été). |
| RG-049 | Un patient peut désactiver les rappels et les e-mails ; il ne peut pas désactiver les SMS de confirmation, d'annulation et de déplacement. |

## 3. Cycle de vie d'un rendez-vous

```mermaid
stateDiagram-v2
  [*] --> pending_payment: réservation, paiement en ligne
  [*] --> confirmed: réservation, paiement sur place
  pending_payment --> confirmed: payment.succeeded
  pending_payment --> expired: 15 min sans paiement
  pending_payment --> cancelled: annulation
  expired --> confirmed: paiement tardif, créneau encore libre (RG-063)
  confirmed --> arrived: arrivée (accueil)
  confirmed --> cancelled: annulation (patient ou établissement)
  confirmed --> no_show: absence (RG-042)
  arrived --> in_consultation: démarrage (praticien)
  arrived --> completed: fin directe
  arrived --> confirmed: arrivée annulée, le jour même (P16)
  no_show --> confirmed: absence annulée, le jour même (P16)
  in_consultation --> completed: fin
  expired --> [*]
  cancelled --> [*]
  no_show --> [*]: après le jour du rendez-vous
  completed --> [*]
```

Le statut « en attente » (`pending`) du contrat est réservé à une confirmation manuelle par l'établissement, non utilisée au MVP.

## 4. User stories

### US-030 — Voir les créneaux disponibles
**En tant que** patient **je veux** voir les créneaux libres d'un praticien pour un motif **afin de** choisir mon heure.
**Couvre** : RDV-001, RDV-005, RDV-006, ANN-006 · **Règles** : RG-030, RG-031, RG-048 · **Politique** : POL-100 · **Contrats** : `listAvailableSlots`
**Critères d'acceptation**
- Étant donné un acte de 30 minutes, quand je l'ai choisi, alors seuls des créneaux de 30 minutes sont proposés.
- Étant donné un créneau dans 1 heure, quand j'affiche les créneaux, alors il n'apparaît pas (délai de 2 heures).

### US-031 — Réserver un créneau
**En tant que** patient **je veux** réserver un créneau et voir le prix avant de confirmer **afin d'**avoir un rendez-vous garanti.
**Couvre** : RDV-002 à RDV-004, RDV-010, PAY-012 · **Règles** : RG-005, RG-032, RG-034, RG-035, RG-036 · **Politique** : POL-150 · **Contrats** : `bookAppointment` · `appointment.booked`, `appointment.slots-changed`
**Critères d'acceptation**
- Étant donné deux patients qui réservent le même créneau au même instant, quand les deux demandes arrivent, alors une seule réussit et l'autre voit « Ce créneau vient d'être pris » avec les créneaux suivants.
- Étant donné le paiement en ligne choisi, quand la réservation réussit, alors le rendez-vous est « en attente de paiement » avec un compte à rebours de 15 minutes.
- Étant donné le paiement sur place, quand la réservation réussit, alors le rendez-vous est confirmé et le SMS part.
- Étant donné une coupure réseau pendant l'envoi, quand l'application renvoie la même demande, alors un seul rendez-vous est créé (clé d'idempotence).
- Étant donné que j'ai déjà 3 rendez-vous futurs avec ce praticien, quand je réserve, alors c'est refusé avec un message.

### US-032 — Réserver pour un proche
**Couvre** : RDV-007, PAY-013 · **Règles** : RG-043, RG-004 · **Politique** : POL-150 (`self-or-guardian`) · **Contrats** : `bookAppointment` (`patientId`)
**Critères d'acceptation**
- Étant donné ma fille à ma charge, quand je réserve pour elle, alors le rendez-vous est à son nom et je reçois les SMS.
- Étant donné un patient dont je ne suis pas responsable, quand je tente de réserver pour lui, alors c'est refusé sans révéler s'il existe.

### US-033 — Recevoir la confirmation et les rappels
**Couvre** : RDV-013, COM-002, COM-003, GEO-006 · **Règles** : RG-039, RG-049 · **Politique** : – (Notification, sur événement) · **Contrats** : `appointment.booked`, `appointment.cancelled`, `appointment.rescheduled`
**Critères d'acceptation**
- Étant donné un rendez-vous confirmé jeudi à 9 h 30, quand mercredi 18 h arrive, alors je reçois un SMS de rappel sans motif ni spécialité.
- Étant donné un rendez-vous annulé, quand l'heure du rappel arrive, alors aucun rappel n'est envoyé.
- Étant donné un échec d'envoi du SMS, quand l'agrégateur répond une erreur, alors l'envoi est retenté et l'échec final est visible en supervision.

### US-034 — Consulter mes rendez-vous
**Couvre** : RDV-014 · **Politique** : POL-120, POL-151 · **Contrats** : `listMyAppointments`, `getAppointment`
**Critères d'acceptation**
- Étant donné des rendez-vous pour moi et mes enfants, quand j'ouvre « Mes rendez-vous », alors je vois les miens et les leurs, à venir puis passés.
- Étant donné l'application hors connexion, quand je l'ouvre, alors je vois mes prochains rendez-vous en cache, marqués « Données du <date> ».

### US-035 — Annuler un rendez-vous
**Couvre** : RDV-012, AGE-007 · **Règles** : RG-036, RG-038 · **Politique** : POL-152 · **Contrats** : `cancelAppointment` · `appointment.cancelled`
**Critères d'acceptation**
- Étant donné un rendez-vous dans 48 heures payé en ligne, quand je l'annule, alors je suis remboursé intégralement.
- Étant donné un rendez-vous dans 3 heures avec un acompte de 5 000 FCFA, quand je l'annule, alors on m'indique avant confirmation que l'acompte n'est pas remboursé.
- Étant donné l'application hors connexion, quand j'annule, alors l'action est refusée avec « Connexion nécessaire pour annuler ».

### US-036 — Déplacer un rendez-vous
**Couvre** : RDV-011, AGE-006 · **Règles** : RG-037 · **Politique** : POL-152 · **Contrats** : `rescheduleAppointment` · `appointment.rescheduled`
**Critères d'acceptation**
- Étant donné un nouveau créneau pris entre-temps, quand je confirme le déplacement, alors il échoue et mon rendez-vous initial est conservé.
- Étant donné un déplacement réussi, quand il est enregistré, alors mon paiement est reporté et je reçois un SMS.

### US-037 — Être prévenu quand un créneau se libère
**Couvre** : RDV-015, RDV-016, AGE-012 · **Règles** : RG-040 · **Politique** : POL-150 · **Contrats** : `joinWaitlist`, `bookAppointment` · `appointment.slot-released`
**Critères d'acceptation**
- Étant donné deux inscrits, quand un créneau se libère, alors le premier inscrit reçoit l'offre ; s'il ne réserve pas en 30 minutes, le second la reçoit.
- Étant donné une offre déjà utilisée par un autre patient, quand j'ouvre le lien, alors on m'indique que le créneau est pris.

### US-038 — Ajouter à mon calendrier et partager
**Couvre** : RDV-019, RDV-021 · **Politique** : – (fonctions du téléphone) · **Contrats** : aucun
**Critères d'acceptation**
- Étant donné un rendez-vous confirmé, quand je touche « Ajouter au calendrier », alors l'événement est créé dans le calendrier du téléphone sans le motif.

### US-039 — Définir mes disponibilités
**En tant que** praticien **je veux** définir mes plages récurrentes par site et par acte **afin que** les patients réservent en ligne.
**Couvre** : PRO-008, AGE-009, AGE-010, ETA-009 · **Règles** : RG-030, RG-033 · **Politique** : POL-154 · **Contrats** : `listAvailabilityRules`, `createAvailabilityRule`, `updateAvailabilityRule` · `appointment.slots-changed`
**Critères d'acceptation**
- Étant donné une plage le lundi de 8 h à 12 h au cabinet, quand j'ajoute une plage le lundi de 11 h à 13 h à la clinique, alors c'est refusé (chevauchement entre établissements).
- Étant donné une plage non réservable en ligne, quand un patient cherche, alors ses créneaux n'apparaissent pas, mais le secrétariat peut y réserver.

### US-040 — Bloquer une période
**Couvre** : PRO-009, AGE-008, AGE-011 · **Règles** : RG-045 · **Politique** : POL-154 · **Contrats** : `blockSlots`
**Critères d'acceptation**
- Étant donné une plage avec deux rendez-vous, quand je la bloque, alors c'est refusé avec la liste des rendez-vous à traiter.

### US-041 — Consulter l'agenda
**En tant que** praticien ou secrétaire **je veux** voir l'agenda du jour, de la semaine ou du mois **afin d'**organiser les consultations.
**Couvre** : AGE-001 à AGE-004, AGE-013, AGE-014, ETA-006, ETA-014 · **Règles** : RG-047 · **Politique** : POL-153 · **Contrats** : `getAgenda`
**Critères d'acceptation**
- Étant donné un praticien, quand il ouvre l'agenda d'un confrère, alors c'est refusé ; la secrétaire, elle, voit tous les praticiens de l'établissement.
- Étant donné l'agenda du jour, quand il s'affiche, alors chaque rendez-vous montre son statut (couleur, icône et mot).

### US-042 — Prendre un rendez-vous pour un patient
**En tant que** secrétaire **je veux** réserver pour un patient qui appelle **afin qu'**il n'ait pas besoin de l'application.
**Couvre** : RDV-022, SEC-003, SEC-004, AGE-005 · **Règles** : RG-008, RG-044 · **Politiques** : POL-130, POL-131, POL-150 · **Contrats** : `searchEstablishmentPatients`, `getEstablishmentPatient`, `registerPatientForEstablishment`, `listEstablishmentSlots`, `bookAppointment`
**Critères d'acceptation**
- Étant donné un appelant inconnu, quand je crée le patient puis réserve, alors il reçoit le SMS de confirmation.
- Étant donné un patient d'un autre établissement, quand je le recherche, alors il n'apparaît pas tant qu'il n'a pas de rendez-vous dans le mien.

### US-043 — Enregistrer l'arrivée et gérer la file d'attente
**Couvre** : SEC-005, SEC-006, ETA-012, ETA-013 · **Règles** : RG-046 · **Politique** : POL-155 · **Contrats** : `markPatientArrived`, `getQueue` · `appointment.patient-arrived`
**Critères d'acceptation**
- Étant donné un patient arrivé, quand l'accueil l'enregistre, alors il apparaît dans la file d'attente du site et la facture est créée si le paiement est sur place.

### US-044 — Mener le rendez-vous jusqu'à son terme
**Couvre** : AGE-014, RDV-017 · **Règles** : RG-041, RG-042 · **Politiques** : POL-156, POL-157 (absence) · **Contrats** : `startConsultation`, `completeAppointment`, `markNoShow` · `appointment.completed`, `appointment.noshow`, `cancelArrival`, `cancelNoShow` · `appointment.arrival-cancelled`, `appointment.noshow-cancelled`
**Critères d'acceptation**
- Étant donné un rendez-vous à 9 h, quand le praticien déclare l'absence à 9 h 10, alors c'est refusé ; à 9 h 15, c'est accepté.

### US-045 — Choisir mes notifications
**Couvre** : COM-009 · **Règles** : RG-049 · **Politique** : POL-120 · **Contrats** : `updateMyNotificationPreferences`
**Critères d'acceptation**
- Étant donné les rappels désactivés, quand un rendez-vous approche, alors aucun rappel n'est envoyé, mais la confirmation et l'annulation le sont toujours.

### US-046 — Consulter mes notifications dans l'application
**Couvre** : COM-001 (partiel, sans push), COM-010 · **Politique** : POL-102 · **Contrats** : `listMyNotifications`, `markNotificationRead`
**Critères d'acceptation**
- Étant donné un SMS de confirmation envoyé, quand j'ouvre l'application, alors la même information figure dans mes notifications.
- Étant donné des notifications non lues, quand je suis connecté au web patient, alors leur nombre est affiché dans l'en-tête et une nouvelle notification est annoncée à l'écran ; les notifications lues sont grisées.

### US-047 à US-059 — Réservées

## 4 bis. Codes d'erreur ajoutés à l'itération 18 (accueil)

| Code | Statut | Opération | Cause |
| --- | --- | --- | --- |
| `appointment.patient_required` | 400 | `bookAppointment` (secrétariat) | `patientId` absent |
| `appointment.patient_information_required` | 400 | `bookAppointment` (secrétariat) | `patientInformed` absent ou faux (D3) |
| `appointment.invalid_query` | 400 | `getQueue` | `siteId` absent (P4) |
| `appointment.site_not_found` | 404 | `getQueue` | Site étranger à l'établissement actif |
| `appointment.arrival_not_today` | 409 | `markPatientArrived` | Rendez-vous d'un autre jour (RG-046) |
| `appointment.no_show_too_early` | 409 | `markNoShow` | Moins de 15 minutes après l'heure prévue (RG-042) |
| `appointment.correction_not_today` | 409 | `cancelArrival`, `cancelNoShow` | Rendez-vous d'un autre jour (P16) |

## 5. Écrans

| Écran | Interface | Contenu principal | États particuliers |
| --- | --- | --- | --- |
| Choix du créneau | App, web patient | Acte, jours, créneaux (SlotPicker), tarif et moyens de paiement, conditions d'annulation | Aucun créneau : proposer la liste d'attente ; créneau pris pendant le choix |
| Récapitulatif et paiement | App, web patient | Patient (soi ou proche), praticien, lieu, heure, montant, choix « en ligne » ou « sur place » (aucun présélectionné quand les deux sont proposés) | Compte à rebours de 15 minutes ; expiration |
| Mes rendez-vous | App, web patient | À venir, passés, par personne (AppointmentCard) | Hors connexion : cache daté ; aucune réservation : invitation à chercher |
| Agenda | Portail pro, App Pro, tablette | Vue jour, semaine, mois (AgendaDay), filtres par praticien et site | Plage bloquée en pointillés |
| Disponibilités | Portail pro | Plages récurrentes par jour, site et actes, exceptions | Chevauchement refusé |
| Accueil | Portail pro, tablette | Rendez-vous du jour, bouton « Arrivé », file d'attente, annulation d'une arrivée ou d'une absence saisie par erreur (le jour même, avec confirmation) | Patient sans rendez-vous : prise de rendez-vous immédiate ; enfant : « doublon possible » (ajouter le responsable à l'enfant existant, ou confirmer une autre personne) |
| Préférences de notification | App, web patient | Rappels, e-mail | SMS obligatoires signalés comme tels |
