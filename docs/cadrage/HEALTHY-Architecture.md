# HEALTHY – Architecture générale de la plateforme

- **Statut** : phase 1 du cadrage, validée le 02/12/2026 (décisions C9 et C10 ajoutées au gate).
- **Entrées** : [cadrage](README.md) (décisions C1 à C8), [analyse d'écarts](../besoins/analyse-ecarts-et-hypotheses.md) (hypothèses H1 à H8), [cahier des besoins v1.1](../besoins/cahier-besoins-plateforme-sante-ci.md), solution existante (itérations 00 à 08).
- **Suite** : architecture technique détaillée (DAT), guide de conception, document de sécurité, contrats (phase 2).

## Sommaire

1. [Contexte et objectifs](#1-contexte-et-objectifs)
2. [Vue d'ensemble](#2-vue-densemble)
3. [Applications clientes](#3-applications-clientes)
4. [Couche API et identité](#4-couche-api-et-identité)
5. [Services](#5-services)
6. [Messagerie](#6-messagerie)
7. [Couche données](#7-couche-données)
8. [Modèle de données](#8-modèle-de-données)
9. [Stack technique](#9-stack-technique)
10. [Multi-établissements](#10-multi-établissements)
11. [Mode dégradé et mobile hors connexion](#11-mode-dégradé-et-mobile-hors-connexion)
12. [Sécurité et conformité](#12-sécurité-et-conformité)
13. [Rôles et permissions](#13-rôles-et-permissions)
14. [Infrastructure et déploiement](#14-infrastructure-et-déploiement)
15. [Observabilité et engagements de service](#15-observabilité-et-engagements-de-service)
16. [Questions ouvertes et recommandations](#16-questions-ouvertes-et-recommandations)

## 1. Contexte et objectifs

Healthy devient une **plateforme de santé numérique** pour la Côte d'Ivoire. Les patients y cherchent un professionnel vérifié, prennent rendez-vous et paient ; les professionnels et les établissements y gèrent leur agenda, leur accueil et leur facturation ; l'exploitant valide, supervise et audite. Le dossier médical, la téléconsultation, les ordonnances et les partenaires (laboratoires, pharmacies, assureurs) suivent, sans refonte du socle.

| Paramètre (pilote, C4) | Valeur retenue pour le dimensionnement |
| --- | --- |
| Zone | Abidjan |
| Établissements | environ 50 (cabinets, cliniques, centres médicaux) la première année ; architecture prévue pour plusieurs milliers |
| Professionnels | environ 300 |
| Patients | environ 50 000 comptes la première année |
| Rendez-vous | jusqu'à 6 000 par jour (300 praticiens × 20) ; pointes le matin |
| SMS | environ 12 000 par jour (confirmation et rappel), plus les OTP |
| Paiements en ligne | hypothèse de 30 % des rendez-vous |
| Échéance | MVP en 6 mois ; réalisation par l'utilisateur et des agents Claude (C8) |

Objectifs d'architecture, par ordre de priorité :

1. **Confidentialité et traçabilité** des données de santé (NFR-005 à 008, § 10.1 du cahier).
2. **Isolation entre établissements** (H1) et accès transverse du patient à ses propres données.
3. **Sobriété pour le terminal et le réseau** : Android d'entrée de gamme, 3G instable, données mobiles chères (GEO-005, GEO-007, NFR-012).
4. **Évolutivité par ajout** : chaque phase du cahier ajoute des services ou des modules, sans réécrire ceux du MVP.
5. **Continuité avec l'existant** : on étend la solution des itérations 00 à 08 plutôt que de repartir de zéro.

## 2. Vue d'ensemble

```mermaid
flowchart TB
  subgraph Clients
    MP[App MAUI Patient<br/>Android, iOS]
    WP[Web patient<br/>Angular]
    MPRO[App MAUI Pro<br/>Android, iOS, tablette]
    PRO[Portail pro et établissement<br/>Angular]
    BO[Back-office<br/>Angular]
  end
  subgraph Bord
    GW[Gateway YARP<br/>routage, limitation de débit, résolution de l'établissement]
    KC[Keycloak<br/>realm patients : OTP SMS<br/>realm professionnels : MFA]
  end
  subgraph Services
    PAT[Patient]
    STF[Staff → Professionnels]
    APT[Appointment → Agenda]
    DIR[Directory<br/>annuaire, établissements]
    BIL[Billing]
    PAY[Payment]
    NOT[Notification]
    CMP[Compliance<br/>consentements, documents, couverture, accès]
    MED[MedicalRecords<br/>phase 2]
    TEL[Telehealth<br/>phase 2]
    INV[Inventory<br/>gelé]
  end
  subgraph Données
    PG[(PostgreSQL<br/>une base par service<br/>PostGIS pour Directory)]
    RD[(Redis)]
    S3[(Stockage objet<br/>documents chiffrés)]
  end
  MQ{{RabbitMQ<br/>outbox, DLQ}}
  subgraph Externes
    AGP[Agrégateur de paiement]
    SMS[Agrégateur SMS]
    MAIL[Relais e-mail]
    LK[LiveKit<br/>phase 2]
    CNAM[CNAM<br/>plus tard]
  end
  OBS[OpenTelemetry → métriques, journaux, traces]

  Clients --> GW
  Clients -. jetons .-> KC
  GW --> Services
  Services --> PG
  Services --> MQ
  GW --> RD
  CMP --> S3
  PAY --> AGP
  NOT --> SMS
  NOT --> MAIL
  KC --> SMS
  TEL --> LK
  Services -.-> OBS
```

Principes : un seul point d'entrée (la Gateway), une base par service, des échanges synchrones limités aux lectures nécessaires et des **événements d'intégration par outbox** pour tout effet de bord entre services (règle existante).

## 3. Applications clientes

Décision C6 : deux applications MAUI et trois applications Angular, toutes à la [charte Vitalité](../../Healthy.DesignSystem/README.md).

| Application | Utilisateurs | Stack | Points clés |
| --- | --- | --- | --- |
| **App Patient** | Patients et accompagnants | .NET MAUI (Android, iOS) | Densité confortable ; recherche, rendez-vous, paiement, proches ; cache local et file de synchronisation (§ 11) ; poids d'installation surveillé |
| **Web patient** | Patients, en particulier sans application | Angular (responsive, mobile d'abord) | Mêmes parcours que l'app ; pages d'annuaire indexables par les moteurs de recherche (rendu côté serveur à étudier en phase 2) |
| **App Pro** | Médecins, infirmiers, secrétaires en mobilité | .NET MAUI (Android, iOS, tablette) | Densité compacte ; agenda du jour, accueil, file d'attente ; plus tard consultation et téléconsultation |
| **Portail pro et établissement** | Professionnels, secrétariats, directions d'établissement, partenaires (phase 3) | Angular | Agenda multi-praticiens, paramétrage des créneaux, accueil, facturation, administration de l'établissement ; menus selon le rôle et l'établissement actif |
| **Back-office** | Exploitant : administration, vérification, support, modération | Angular (évolution du Dashboard actuel) | Validation des professionnels et établissements, référentiels, supervision des paiements, audit |

Les trois applications Angular partagent un **workspace** (bibliothèques communes : authentification, client HTTP, composants de la charte, traductions). Les deux applications MAUI partagent une bibliothèque commune (client API, stockage local, composants XAML de la charte).

## 4. Couche API et identité

- **Gateway YARP** (existante) : point d'entrée unique, routage par préfixe, limitation de débit, circuit breakers. Nouveau rôle : **valider l'établissement actif** (en-tête `X-Establishment-Id` confronté aux appartenances du jeton) et le propager aux services (§ 10).
- **Versioning** : `/api/v1/...` (existant), évolutions compatibles dans la même version, nouvelle version pour toute rupture.
- **Keycloak** (C3), deux realms :
  - **patients** : connexion par numéro de téléphone et OTP SMS (authenticator Java dédié, branché sur l'agrégateur SMS), puis jeton de rafraîchissement longue durée sur l'appareil de confiance (NFR-014) ; biométrie de l'appareil pour déverrouiller la session (PAT-002) ;
  - **professionnels** : identifiant et mot de passe, **MFA obligatoire** pour les comptes à privilèges (NFR-020), appartenances aux établissements portées par un claim ;
  - l'exploitant utilise le realm professionnels avec des rôles de plateforme (realm dédié à trancher en phase 2).
- Les services valident les jetons des **deux émetteurs** ; l'audience reste `healthy-api`.
- **Accès serveur à serveur** (webhooks de l'agrégateur, tâches planifiées) : clients techniques Keycloak en *client credentials*, ou signature vérifiée pour les webhooks entrants.

## 5. Services

Décision C2 : on étend les 7 services existants (Inventory gelé) et on en crée **4**. Les noms de code restent en anglais ; les services existants gardent leur nom pour éviter une migration coûteuse.

| Service | Statut | Responsabilités | Données possédées | Événements émis (exemples) | Phase |
| --- | --- | --- | --- | --- | --- |
| **Patient** | Étendu | Compte patient, profil administratif, personnes à charge et représentants légaux, contact d'urgence, informations CMU et assurance déclaratives, préférences | Patients, liens de dépendance, coordonnées | `patient.registered`, `patient.dependent-added`, `patient.updated` | MVP |
| **Staff** (Professionnels) | Étendu | Compte professionnel, vérification des titres, spécialités autorisées, appartenances aux établissements, tarifs et actes (motifs, durées), remplaçants | Professionnels, justificatifs, appartenances, actes | `staff.professional-verified`, `staff.membership-changed`, `staff.fees-changed` | MVP |
| **Directory** (Référentiel) | **Nouveau** | Établissements, sites, services, salles ; référentiels (spécialités, communes, quartiers, points de repère) ; **index de recherche** de l'annuaire, alimenté par les événements des autres services | Établissements, référentiels, projection de recherche (PostGIS) | `directory.establishment-verified`, `directory.establishment-updated` | MVP |
| **Appointment** (Agenda) | Étendu | Règles de disponibilité, créneaux, rendez-vous et leurs 7 statuts, liste d'attente, arrivées et file d'attente d'accueil, blocages, absences | Plages, créneaux, rendez-vous, liste d'attente | `appointment.booked`, `appointment.cancelled`, `appointment.patient-arrived`, `appointment.slot-released` | MVP |
| **Billing** | Étendu | Honoraires, factures, encaissements (espèces, sur place), acomptes, impayés, clôture journalière, exports | Factures, encaissements | `billing.invoice.created`, `billing.invoice.settled` | MVP |
| **Payment** | **Nouveau** | Paiements en ligne par l'agrégateur (port `IPaymentProvider`), webhooks vérifiés, rapprochement, remboursements, commissions | Transactions, preuves de paiement, rapprochements | `payment.succeeded`, `payment.failed`, `payment.refunded` | MVP |
| **Notification** | Étendu | Canaux SMS et e-mail (push en phase 2), modèles, préférences, rappels planifiés, notifications dans l'application | Notifications, modèles, préférences, journal d'envoi | `notification.delivery-failed` | MVP |
| **Compliance** (Conformité) | **Nouveau** | Consentements (PAT-013, TEL-004), **journal des accès aux données de santé** (NFR-007, DMP-015), documents chiffrés (stockage objet), référentiel de couverture (CMU, établissements conventionnés, prestations couvertes) | Consentements, journal d'accès, métadonnées de documents, référentiels de couverture | `compliance.consent-granted`, `compliance.consent-revoked` | MVP (consentements, couverture, journal) puis phase 2 (documents) |
| **MedicalRecords** | Étendu | Profil médical (PAT-007), consultations, comptes rendus, constantes, antécédents, vaccinations ; modèle aligné sur FHIR | Données médicales structurées (chiffrées) | `medicalrecords.consultation-closed` | Phase 2 |
| **Telehealth** (Télésanté) | **Nouveau** | Salles de téléconsultation (LiveKit), salle d'attente, ordonnances (PDF, QR de vérification, signature) | Sessions, ordonnances | `telehealth.session-ended`, `telehealth.prescription-issued` | Phase 2 |
| **Inventory** | Gelé (H3) | Inchangé | Inchangé | Inchangé | – |

Hors services métier : le **support utilisateur** (tickets, ADM-015) passe par un outil du marché au MVP (question ouverte Q6) ; la **modération** et la **détection de fraude** sont des écrans du back-office sur les données des services concernés.

**Pourquoi 4 nouveaux services et non 8 (C2)** : chaque service coûte une solution, une base, une image, des jobs de CI et des migrations. À 50 établissements et avec une réalisation par agents, regrouper les domaines qui changent ensemble (annuaire et établissements, documents et consentements) réduit ce coût ; la frontière interne est tenue par des modules et des tests d'architecture, ce qui permet de scinder plus tard sans refonte.

## 6. Messagerie

- **RabbitMQ** (existant), exchange `healthy.exchange`, outbox obligatoire, consommateurs idempotents, DLQ et rejeu (itérations 01 et 02).
- **Enveloppe** étendue de deux champs : `establishmentId` (absent pour les événements transverses au patient) et `dataClassification` (`public`, `interne`, `personnelle`, `sante`). Un événement classé `sante` ne transporte que des identifiants, jamais de contenu médical.
- **Événements clés du MVP** :

```mermaid
sequenceDiagram
  participant P as App Patient
  participant A as Appointment
  participant Y as Payment
  participant B as Billing
  participant N as Notification
  participant D as Directory
  P->>A: réserver un créneau
  A-->>A: verrou du créneau, statut En attente de paiement ou Confirmé
  P->>Y: payer (agrégateur)
  Y-->>A: payment.succeeded
  A-->>N: appointment.booked
  A-->>B: appointment.booked
  A-->>D: disponibilités modifiées (index de recherche)
  N-->>P: SMS de confirmation, puis rappel la veille
```

- Le catalogue des événements (`docs/events/catalogue-evenements.md`) reste le contrat ; il est complété en phase 2.

## 7. Couche données

| Composant | Usage | Remarques |
| --- | --- | --- |
| **PostgreSQL** | Une base par service (existant) | Row-Level Security pour l'isolation des établissements (H1) ; colonnes de santé chiffrées au niveau applicatif (NFR-006) |
| **PostGIS** | Recherche géographique de Directory (C7) | Plein texte PostgreSQL (configuration française, sans accents) pour les noms et spécialités |
| **Redis** | Cache de la Gateway et des lectures fréquentes (annuaire, créneaux) ; verrous courts de réservation | Jamais de donnée de santé en cache |
| **Stockage objet compatible S3** | Documents (justificatifs des professionnels, puis documents médicaux) | Chiffrement côté serveur et par objet ; liens signés de courte durée ; MinIO (AGPL-3.0, accepté en usage interne non modifié, décision C10) |
| **Gestion des clés et secrets** | Clés de chiffrement des données de santé, secrets des services | OpenBao (MPL-2.0, fork libre de Vault, dont la licence BUSL est exclue par la règle 8) ou service de l'hébergeur |
| **SQLite** (mobile) | Cache local et file de synchronisation des apps MAUI | Chiffré sur l'appareil (§ 11) |

## 8. Modèle de données

Vue par domaine, à détailler dans le DAT. Les identifiants sont des UUID ; chaque table d'un service multi-établissements porte `EstablishmentId` (§ 10).

```mermaid
erDiagram
  ESTABLISHMENT ||--o{ SITE : "exploite"
  ESTABLISHMENT ||--o{ CARE_SERVICE : "propose"
  SITE ||--o{ ROOM : "contient"
  PROFESSIONAL ||--o{ MEMBERSHIP : "exerce via"
  ESTABLISHMENT ||--o{ MEMBERSHIP : "emploie"
  PROFESSIONAL ||--o{ ACT : "propose (motif, durée, tarif)"
  PROFESSIONAL ||--o{ AVAILABILITY_RULE : "définit"
  AVAILABILITY_RULE ||--o{ SLOT : "génère"
  SLOT ||--o| APPOINTMENT : "réservé par"
  PATIENT ||--o{ APPOINTMENT : "prend"
  PATIENT ||--o{ DEPENDENCY : "est responsable de"
  APPOINTMENT ||--o| INVOICE : "donne lieu à"
  INVOICE ||--o{ PAYMENT_TRANSACTION : "réglée par"
  PATIENT ||--o{ CONSENT : "accorde"
  PATIENT ||--o{ COVERAGE : "déclare (CMU, assurance)"
```

| Domaine | Service propriétaire | Portée |
| --- | --- | --- |
| Établissement, site, service, salle | Directory | Par établissement (l'établissement est lui-même la racine) |
| Référentiels (spécialités, communes, quartiers) | Directory | Plateforme |
| Professionnel, justificatifs | Staff | Plateforme (un professionnel exerce dans plusieurs établissements) |
| Appartenance, actes, tarifs | Staff | Par établissement |
| Règles de disponibilité, créneaux, rendez-vous, file d'attente | Appointment | Par établissement ; lecture par le patient concerné |
| Patient, personnes à charge, couverture déclarée | Patient | Plateforme (le patient n'appartient à aucun établissement) |
| Facture, encaissement | Billing | Par établissement |
| Transaction de paiement | Payment | Par établissement |
| Consentement, journal d'accès | Compliance | Par patient, consultable par le patient |

## 9. Stack technique

| Domaine | Choix | Statut |
| --- | --- | --- |
| Back-end | .NET 10, ASP.NET Core, Clean Architecture par service, CQRS à décorateurs, FluentValidation, EF Core + Npgsql | Existant |
| Passerelle | YARP | Existant, étendu (établissement actif) |
| Identité | Keycloak, deux realms ; authenticator OTP SMS en Java (SPI) | Existant, étendu (C3) |
| Messagerie | RabbitMQ, outbox, consommateurs idempotents | Existant |
| Données | PostgreSQL (+ PostGIS, RLS), Redis, stockage objet S3 | Étendu |
| Web | Angular 22, Angular Material 3 thémé par Healthy.DesignSystem, Transloco | Existant, étendu (workspace à 3 applications) |
| Mobile | .NET MAUI (Android, iOS), SQLite, MVVM | **Nouveau** |
| Vidéo | LiveKit auto-hébergé (phase 2, H6) | Nouveau |
| Paiement, SMS, e-mail | Agrégateur de paiement agréé (C5), agrégateur SMS local, relais SMTP | Nouveau (contrats à signer) |
| Observabilité | OpenTelemetry (existant) vers une pile de collecte (§ 15) | Étendu |
| CI/CD | GitHub Actions (existant) ; ajout des jobs MAUI Android et iOS (H8) | Étendu |

Communication entre services : **HTTP synchrone** seulement pour une lecture nécessaire à une décision immédiate (vérifier qu'un créneau existe avant paiement) ; **événements** pour tout le reste. Pas d'appel synchrone en chaîne de plus d'un saut.

## 10. Multi-établissements

Décision H1 : **base partagée par service, colonne `EstablishmentId`, filtres globaux EF Core et Row-Level Security PostgreSQL**.

```mermaid
flowchart LR
  J[Jeton : appartenances<br/>establishment ids] --> G[Gateway : établissement actif<br/>X-Establishment-Id ∈ appartenances ?]
  G -->|oui| S[Service : contexte d'établissement]
  G -->|non| R[403]
  S --> F[Filtre global EF Core]
  S --> V["SET app.establishment_id<br/>(par connexion)"]
  V --> L[Politique RLS PostgreSQL]
```

- **Hiérarchie** : plateforme → établissement (cabinet individuel ou clinique) → sites → services. Un professionnel peut appartenir à plusieurs établissements (RDV-005, PRO-005).
- **Double protection** : le filtre EF Core protège le code ; la politique RLS protège la base même en cas d'oubli de filtre ou de requête SQL brute.
- **Accès du patient** : le patient n'a pas d'établissement actif ; ses lectures passent par des requêtes « portée patient » (ses rendez-vous, ses factures dans tous les établissements), avec une politique RLS dédiée sur l'identifiant patient.
- **Onboarding** : un établissement est créé par son responsable (ETA-001), reste **non publié** tant que le back-office n'a pas vérifié ses documents (ETA-002), puis apparaît dans l'annuaire.
- **Preuve d'étanchéité** : tests d'architecture (toute entité d'un service multi-établissements porte `EstablishmentId`) et tests d'intégration croisés (un utilisateur d'un établissement A n'obtient jamais une donnée de B).

## 11. Mode dégradé et mobile hors connexion

- **Lecture hors connexion** (apps MAUI) : rendez-vous à venir, fiches des praticiens favoris, reçus ; données chiffrées sur l'appareil, purgées à la déconnexion.
- **Écriture différée** (GEO-011, GEO-012) : seulement pour les opérations non transactionnelles (préférences, brouillons, notes de l'app Pro en mode dégradé), avec horodatage, version (`ETag`) et règle de conflit explicite par type de donnée.
- **Jamais différées** : réservation, annulation, paiement. Une réservation n'est affichée comme confirmée qu'après la réponse du serveur (§ 9.3 du cahier).
- **Réseau lent** : réponses paginées et compressées, images servies en WebP et en tailles adaptées, champs filtrés (`fields=`) pour les listes, reprises automatiques idempotentes (clé d'idempotence sur les écritures).
- **Sans application** : le web patient couvre les mêmes parcours ; SMS pour confirmation et rappel ; USSD plus tard (COULD).

## 12. Sécurité et conformité

| Exigence | Réponse d'architecture |
| --- | --- |
| Chiffrement en transit (NFR-005) | TLS partout, y compris entre services et vers la base |
| Chiffrement des données de santé au repos (NFR-006) | Chiffrement applicatif des colonnes de santé (clés par établissement ou par patient, gérées par le service de clés), chiffrement du stockage objet et des sauvegardes |
| Journal des accès (NFR-007, DMP-015) | Chaque lecture ou modification d'une donnée de santé publie un enregistrement d'accès vers Compliance (qui, quoi, quand, au titre de quel établissement) ; le patient le consulte |
| Traçabilité des modifications (NFR-008, CON-011) | Historisation des entités médicales (version et auteur) |
| Séparation administratif / médical (§ 10.1, point 8) | Données médicales dans MedicalRecords et Telehealth uniquement ; les autres services n'en portent que les identifiants |
| Consentements (PAT-013) | Gérés par Compliance, vérifiés avant tout partage ou téléconsultation |
| Hébergement (H2) | En Côte d'Ivoire ; aucune donnée personnelle hors pays sans autorisation (CDN limité aux fichiers statiques sans donnée personnelle) |
| Rétention | Politique par type de donnée (à fixer en phase 2 avec le juridique) ; suppression du compte (PAT-015) sous réserve des obligations de conservation |
| Tests de sécurité (NFR-021) | Chaîne existante (Semgrep, gitleaks, Trivy, audit des dépendances) ; tests d'intrusion avant la mise en production |

## 13. Rôles et permissions

Synthèse ; le détail (matrice, politiques POL-xxx, ABAC) sera dans `HEALTHY-Securite.md`, qui reprend et étend `docs/SECURITE.md`.

| Famille | Rôles proposés | Portée |
| --- | --- | --- |
| Patient | `patient` ; délégation sur les personnes à charge | Ses propres données et celles des personnes dont il est responsable |
| Professionnel | `practitioner` (médecin, infirmier, sage-femme… précisé par la spécialité vérifiée), `secretary`, `replacement` | Établissements dont il est membre ; données médicales seulement avec une relation de soin |
| Établissement | `establishment_admin`, `establishment_billing`, `reception` | Son établissement |
| Exploitant | `platform_admin`, `verifier`, `support`, `moderator` | Plateforme ; aucun accès aux données de santé |

Correspondance avec les rôles actuels : `admin` → `platform_admin` ; `doctor` et `nurse` → `practitioner` ; `receptionist` → `reception` ou `secretary` ; `billing_staff` → `establishment_billing`.

**Contrôle d'accès** : RBAC à la politique d'endpoint (existant) **plus** ABAC dans les handlers : appartenance à l'établissement actif, relation de soin avec le patient, délégation du patient.

## 14. Infrastructure et déploiement

| Sujet | Recommandation | Alternative |
| --- | --- | --- |
| Hébergement | Hébergeur en Côte d'Ivoire (H2), deux zones ou deux sites pour le plan de reprise | – |
| Orchestration | **Kubernetes léger (k3s, Apache-2.0) sur 3 nœuds au minimum** (décision C9) : redémarrage et montée en charge automatiques, déploiements progressifs | Docker Compose sur machines virtuelles (écarté : haute disponibilité manuelle, NFR-011) ; Kubernetes géré de l'hébergeur (non retenu par défaut) |
| Données | PostgreSQL en primaire + réplique, sauvegardes chiffrées hors site (dans le pays) | Base gérée de l'hébergeur si disponible |
| Livraison | Images déjà publiées sur GHCR et scannées (existant) ; déploiement par manifestes versionnés et environnement de recette distinct | – |
| Applications mobiles | Publication Google Play et App Store ; APK direct possible pour les apps Pro des établissements | – |

## 15. Observabilité et engagements de service

- **Collecte** : OpenTelemetry (existant) → collecteur OpenTelemetry → Prometheus (métriques), Loki (journaux), Tempo (traces), tableaux de bord Grafana. Grafana, Loki et Tempo sont sous AGPL-3.0 : acceptés en usage interne, non modifiés et non redistribués (décision C10).
- **Alertes métier** en plus des alertes techniques : taux d'échec des paiements, des SMS et des OTP, délai de confirmation des paiements, rendez-vous non confirmés.
- **Engagements proposés pour le pilote** :

| Indicateur | Cible proposée |
| --- | --- |
| Disponibilité des parcours patient | 99,5 % par mois |
| Temps de réponse de la recherche et de la réservation | 95 % des requêtes en moins de 800 ms côté serveur |
| RPO (perte de données maximale) | 15 minutes |
| RTO (délai de reprise) | 4 heures |

## 16. Questions ouvertes et recommandations

| N° | Question | Recommandation |
| --- | --- | --- |
| Q1 | Compilation et signature iOS (H8) | Runner macOS de GitHub, compte Apple Developer de l'organisation |
| Q2 | Agrégateur de paiement (C5) et agrégateur SMS | Consultation de 2 ou 3 prestataires agréés ; critères : couverture des opérateurs, webhooks signés, environnement de test, frais |
| Q3 | Hébergeur en Côte d'Ivoire (H2) | Exiger Kubernetes ou des machines virtuelles, stockage objet, deux sites ; avis juridique ARTCI |
| Q4 | Avis de l'Ordre des médecins (H4) | Demande formelle avant la phase où les avis sont développés ; fonctionnalités désactivables par paramètre |
| Q5 | Realm de l'exploitant | Realm dédié si des prestataires externes font le support ; sinon realm professionnels |
| Q6 | Outil de support (ADM-015) | Outil de ticketing du marché au MVP, intégré par lien et identifiant de compte |
| Q7 | ~~Licences AGPL (MinIO, Grafana, Loki, Tempo)~~ | Tranchée : acceptées en usage interne non modifié (C10) |
| Q8 | Rendu côté serveur du web patient (référencement de l'annuaire) | À étudier en phase 2 : Angular SSR ou pages statiques générées pour les fiches publiques |

Recommandations prioritaires :

1. **Lancer tôt les démarches externes** (agrégateurs, hébergeur, Ordre) : ce sont elles, et non le code, qui fixent le calendrier du MVP.
2. **Commencer par le socle multi-établissements et l'identité patient** (itérations 09 et 10) : tout le reste en dépend, et une erreur d'isolation est la plus coûteuse à corriger.
3. **Mesurer le poids et le comportement réseau des apps MAUI dès la première itération mobile**, sur un Android d'entrée de gamme réel.
