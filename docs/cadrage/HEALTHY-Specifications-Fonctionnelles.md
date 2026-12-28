# SENEYA – Spécifications fonctionnelles du MVP

- **Statut** : phase 3 du cadrage, validées le 02/12/2026.
- **Périmètre** : MVP (hypothèse H5, [cadrage](README.md)) ; les phases suivantes du cahier auront leurs propres spécifications.
- **Références** : [cahier des besoins v1.1](../besoins/cahier-besoins-plateforme-sante-ci.md), [architecture](HEALTHY-Architecture.md), [sécurité](HEALTHY-Securite.md) (POL-1xx), [`openapi.yaml`](../api-reference/openapi.yaml) (`operationId`), [catalogue d'événements](../events/catalogue-evenements.md) § 6, [charte Vitalité](../../Healthy.DesignSystem/README.md) (composants des écrans).

Ce document est le **chapeau** ; le détail est découpé par domaine :

| Domaine | Fichier | Règles | User stories |
| --- | --- | --- | --- |
| Comptes, établissements, vérification, back-office | [HEALTHY-Specifications-Fonctionnelles-Comptes.md](HEALTHY-Specifications-Fonctionnelles-Comptes.md) | RG-001 à RG-019, RG-080 à RG-085 | US-001 à US-019, US-080 à US-089 |
| Annuaire | [HEALTHY-Specifications-Fonctionnelles-Annuaire.md](HEALTHY-Specifications-Fonctionnelles-Annuaire.md) | RG-020 à RG-029 | US-020 à US-029 |
| Rendez-vous, agenda, accueil, notifications | [HEALTHY-Specifications-Fonctionnelles-RendezVous.md](HEALTHY-Specifications-Fonctionnelles-RendezVous.md) | RG-030 à RG-059 | US-030 à US-059 |
| Paiement et facturation | [HEALTHY-Specifications-Fonctionnelles-Paiement.md](HEALTHY-Specifications-Fonctionnelles-Paiement.md) | RG-060 à RG-079 | US-060 à US-079 |

## 1. Personas et rôles

| Persona | Description | Rôle (sécurité) | Interfaces |
| --- | --- | --- | --- |
| **Awa**, 34 ans, Yopougon | Mère de deux enfants, Android d'entrée de gamme, forfait de données limité, paie avec Orange Money ; lit le français mais préfère les parcours courts et illustrés | `patient` (responsable de ses enfants) | App Patient |
| **Koffi**, 67 ans, Cocody | Retraité hypertendu, peu à l'aise avec les applications ; sa fille gère ses rendez-vous | `patient` (personne à charge de sa fille, aidante) | Web patient, SMS |
| **Dr Aya Kouassi** | Médecin généraliste, cabinet individuel à Cocody et vacations dans une clinique | `professional` ; `practitioner` + `establishment_admin` (cabinet), `practitioner` (clinique) | Portail pro, App Pro |
| **Mariam** | Secrétaire et accueil du cabinet du Dr Kouassi, prend les rendez-vous par téléphone | `secretary`, `reception` | Portail pro |
| **M. Bamba** | Directeur administratif de la Clinique Sainte-Marie (Yopougon), 12 praticiens | `establishment_admin`, `establishment_billing` | Portail pro |
| **Fatou** | Agente de vérification de l'exploitant | `verifier` | Back-office |
| **Yao** | Agent de support de l'exploitant | `support` | Back-office |
| **Ibrahim** | Administrateur de la plateforme | `platform_admin` | Back-office |

## 2. Périmètre du MVP

| Module | Inclus | Exclus (phase) |
| --- | --- | --- |
| Comptes patients | Inscription par téléphone et OTP, profil, personnes à charge, couverture déclarative, consentements, suppression | Profil médical PAT-007 (2), historique des connexions PAT-014 (2), photo PAT-006 (2) |
| Professionnels et établissements | Profil, justificatifs, vérification, établissement et sites, membres et rôles, actes et tarifs | Services, salles et équipements ETA-004/007/008 (2), remplacements avancés (2), hôpitaux HOP (3) |
| Annuaire | Recherche multicritère et géographique, fiches, favoris, partage, itinéraire, prestations CMU | Avis patients ANN-019 et sponsorisation BIZ-009 (après avis de l'Ordre, H4) |
| Rendez-vous et agenda | Créneaux, réservation pour soi ou un proche, annulation, déplacement, liste d'attente, rappels, agenda, disponibilités, blocages, accueil, file d'attente | Questionnaire et documents préalables RDV-008/009 (2), synchronisation avec des agendas externes AGE-015 (2) |
| Paiement et facturation | Paiement en ligne par l'agrégateur, paiement sur place, factures, reçus, remboursements, clôture journalière, supervision | Tiers payant et CMU automatisés (3), commissions et abonnements BIZ (à confirmer), export comptable FIN-011 (2) |
| Notifications | SMS et e-mail, notifications dans l'application, préférences | Push (2), messagerie COM-004/005 (2) |
| Back-office | Vérification, suspension, référentiels, assistance, supervision des paiements, tableau de bord d'activité, rôles de l'exploitant, incidents, paramètres de la plateforme et des établissements | Modération des avis (après H4), campagnes, contenu éditorial (2) |

## 3. Parcours principaux

### 3.1 Awa prend rendez-vous pour sa fille et paie avec Orange Money

```mermaid
sequenceDiagram
  actor Awa
  participant App as App Patient
  participant API as Plateforme
  participant OM as Orange Money (via agrégateur)
  Awa->>App: recherche « pédiatre » à Yopougon
  App->>API: searchDirectory
  Awa->>App: choisit la clinique, jeudi 9 h 30, pour sa fille
  App->>API: bookAppointment (patientId = fille)
  API-->>App: rendez-vous en attente de paiement (15 min)
  Awa->>App: payer avec Orange Money
  App->>API: initiatePayment
  API->>OM: demande de paiement
  OM-->>Awa: validation sur son téléphone
  OM->>API: notification signée
  API-->>Awa: SMS « RDV confirme jeudi 04/12 a 9h30 »
  API-->>Awa: SMS de rappel la veille
```

### 3.2 Le Dr Kouassi rejoint la plateforme

```mermaid
flowchart LR
  A[Compte professionnel] --> B[Profil + justificatifs]
  B --> C{Vérification<br/>back-office}
  C -->|refus motivé| B
  C -->|validé| D[Création du cabinet<br/>+ site + actes + disponibilités]
  D --> E{Vérification<br/>établissement}
  E -->|validé| F[Publié dans l'annuaire]
```

### 3.3 Mariam enregistre un rendez-vous pris par téléphone puis l'arrivée du patient

Mariam recherche le patient par téléphone dans l'établissement (ou le crée, RG-008), choisit un créneau dans l'agenda, réserve en paiement sur place ; le patient reçoit le SMS de confirmation. Le jour venu, elle enregistre l'arrivée : le patient entre dans la file d'attente et la facture est créée ; elle encaisse en espèces.

## 4. Cycles de vie (synthèse)

Les cycles détaillés sont dans chaque domaine : rendez-vous (RendezVous § 3), paiement (Paiement § 3), vérification des professionnels et établissements (Comptes § 3).

## 5. Paramètres par établissement

Plusieurs règles ont une **valeur par défaut** modifiable par l'établissement (`establishment_admin`), dans des bornes fixées par la plateforme :

Ces paramètres se règlent par US-019 (établissement) dans les bornes fixées par US-083 (plateforme).

| Paramètre | Défaut | Bornes | Règle |
| --- | --- | --- | --- |
| Horizon de réservation | 60 jours | 7 à 180 | RG-030 |
| Délai minimal avant un rendez-vous | 2 h | 0 à 72 h | RG-031 |
| Délai d'annulation gratuite | 24 h | 0 à 72 h | RG-036 |
| Paiement sur place autorisé | Oui | – | RG-034 |
| Acompte en ligne | Aucun | 0 à 100 % du tarif | RG-060 |
| Rappels | La veille à 18 h et 2 h avant | – | RG-039 |

## 6. Stratégie de recette

| Niveau | Couvre | Automatisé | Qui |
| --- | --- | --- | --- |
| Unitaires, architecture | Règles de gestion RG-xxx du domaine, transitions d'état | Oui (CI) | Agents, CI |
| Intégration | Persistance, RLS (tests croisés), consommateurs d'événements, adaptateurs simulés | Oui (CI, Testcontainers) | Agents, CI |
| API et autorisation | Matrice POL-1xx, problem+json, idempotence | Oui (CI) | Agents, CI |
| Bout en bout | Parcours 3.1 à 3.3 sur la pile complète, simulateurs de paiement et de SMS | Oui (job `e2e`) | CI |
| Recette manuelle | Ergonomie et lisibilité (plein soleil, gros caractères), appareil Android d'entrée de gamme réel, réseau 3G bridé, SMS et paiement réels en environnement de test des agrégateurs, accessibilité | Non | Utilisateur (MOA) |

- **Environnements** : `dev` (local), `recette` (cluster k3s réduit, simulateurs ou bacs à sable des agrégateurs), `production`.
- **Jeux de données** : fictifs et ivoiriens (communes d'Abidjan, numéros réservés aux tests `+225 07 00 00 00 xx`), jamais de données réelles.
- **Critères d'acceptation globaux d'une itération** : aucune anomalie bloquante ni majeure ouverte ; les mineures sont acceptées en réserve par l'utilisateur ; tous les cas automatisés sont verts en CI.
- **Classification des anomalies** : **bloquante** (parcours impossible, sécurité ou isolation violée, perte de données ou d'argent), **majeure** (règle de gestion non respectée, contournement possible), **mineure** (ergonomie, libellé).
- **Traçabilité** : `docs/realisation/recette/matrice-tracabilite.md` relie chaque US à ses cas de test (CT) et à ses tests automatisés.

## 7. Traçabilité avec le cahier des besoins

Chaque US cite les identifiants du cahier qu'elle couvre. Les exigences MUST du cahier **hors MVP** sont rattachées à une phase ultérieure dans les tableaux de périmètre des domaines ; aucune n'est abandonnée sans décision.

## 8. Glossaire

| Terme | Définition |
| --- | --- |
| Acte | Prestation réservable d'un professionnel (motif) avec une durée, un tarif et, le cas échéant, un acompte |
| Agrégateur de paiement | Prestataire agréé qui donne accès à plusieurs moyens de paiement (Orange Money, MTN, Moov, Wave, carte) par un seul contrat (C5) |
| Appartenance | Lien entre un professionnel et un établissement, avec des rôles |
| CMU | Couverture maladie universelle, gérée par la CNAM |
| Créneau | Période réservable d'un professionnel sur un site, issue d'une règle de disponibilité |
| Établissement | Cabinet, clinique, centre médical ou maternité inscrit sur la plateforme ; unité d'isolation des données |
| Établissement actif | Établissement au titre duquel un professionnel agit pour une requête |
| File d'attente | Liste des patients arrivés sur un site, dans l'ordre de passage |
| Liste d'attente | Inscription d'un patient pour être prévenu si un créneau se libère |
| OTP | Code à usage unique envoyé par SMS |
| Personne à charge | Patient (enfant, parent âgé) dont un autre patient gère les rendez-vous |
| Point de repère | Indication de localisation usuelle à Abidjan (« face à la pharmacie… ») |
| Responsable | Patient qui gère une personne à charge ; représentant légal ou aidant |
| Site | Lieu physique d'exercice d'un établissement |
| XOF | Franc CFA BCEAO ; montants entiers ; affiché « FCFA » à l'utilisateur |
