# SENEYA – Dossier d'architecture technique (DAT)

- **Statut** : phase 2 du cadrage, validé le 02/12/2026.
- **Entrées** : [architecture générale](HEALTHY-Architecture.md) (validée), [cadrage](README.md) (C1 à C10), [analyse d'écarts](../besoins/analyse-ecarts-et-hypotheses.md) (H1 à H8), code des itérations 00 à 08.
- **Compagnons** : [guide de conception](HEALTHY-Guide-Conception-Technique.md), [sécurité](HEALTHY-Securite.md), contrats [`openapi.yaml`](../api-reference/openapi.yaml) et [catalogue d'événements](../events/catalogue-evenements.md).

> Les tables et routes détaillées ici couvrent le MVP ; elles ont été confrontées aux [spécifications fonctionnelles](HEALTHY-Specifications-Fonctionnelles.md) (phase 3). Les colonnes de détail sont figées par l'itération qui implémente chaque table.

## Sommaire

1. [Principes architecturaux](#1-principes-architecturaux)
2. [Structure type d'un service](#2-structure-type-dun-service)
3. [Résolution de l'établissement et isolation](#3-résolution-de-létablissement-et-isolation)
4. [Identité et authentification](#4-identité-et-authentification)
5. [Flux principaux](#5-flux-principaux)
6. [Persistance par service](#6-persistance-par-service)
7. [Modèle de données du MVP](#7-modèle-de-données-du-mvp)
8. [Chiffrement et protection des données de santé](#8-chiffrement-et-protection-des-données-de-santé)
9. [Messagerie et outbox](#9-messagerie-et-outbox)
10. [Intégrations externes](#10-intégrations-externes)
11. [Synchronisation mobile et conflits](#11-synchronisation-mobile-et-conflits)
12. [Défense en profondeur](#12-défense-en-profondeur)
13. [Infrastructure et CI/CD](#13-infrastructure-et-cicd)
14. [Observabilité, engagements, alertes](#14-observabilité-engagements-alertes)
15. [Risques identifiés](#15-risques-identifiés)

## 1. Principes architecturaux

| N° | Principe | Conséquence |
| --- | --- | --- |
| P1 | **Contrat d'abord** | Toute route figure dans `openapi.yaml`, tout événement dans le catalogue, avant d'être codée ; des tests vérifient la couverture |
| P2 | **Une base par service, aucune lecture directe d'une autre base** | Les données d'un autre service s'obtiennent par événement (projection locale) ou par un appel HTTP de lecture |
| P3 | **Outbox pour tout effet de bord** | Aucun `IMessagePublisher` appelé depuis un gestionnaire ; écriture via `IOutboxWriter` dans la transaction métier (règle existante) |
| P4 | **Isolation par établissement prouvée** | Filtre EF Core, RLS PostgreSQL et tests croisés (§ 3) |
| P5 | **Données de santé confinées** | Seuls MedicalRecords et Telehealth stockent du contenu médical, chiffré ; les autres services n'en portent que des identifiants |
| P6 | **Le serveur fait foi** | Réservation, paiement, annulation : jamais confirmés côté client sans réponse du serveur ; paiement confirmé uniquement par webhook vérifié |
| P7 | **Sobriété réseau** | Pagination obligatoire, champs sélectionnables, compression, clés d'idempotence pour les reprises |
| P8 | **Évolution par ajout** | Nouveaux champs optionnels, nouvelles versions d'événements (`.v2`) plutôt que des ruptures |

## 2. Structure type d'un service

Inchangée par rapport aux itérations 00 à 08 (Clean Architecture, CQRS à décorateurs, tests d'architecture). Elle est étendue par le contexte d'établissement, le journal d'accès et la classification des données.

```text
Healthy.<Service>/
├── Healthy.<Service>.slnx
├── src/
│   ├── Healthy.<Service>.Domain/          # agrégats, value objects, événements de domaine, Result/Error
│   ├── Healthy.<Service>.Application/     # commandes, requêtes, handlers, validateurs, DTO, gestionnaires d'événements
│   ├── Healthy.<Service>.Infrastructure/  # EF Core (DbContext, configurations, migrations), dépôts, adaptateurs externes
│   └── Healthy.<Service>.Api/             # contrôleurs, politiques, Program.cs, Dockerfile
└── tests/
    ├── *.Domain.Tests, *.Application.Tests, *.Infrastructure.Tests, *.Api.Tests
    ├── *.ArchitectureTests                # règles partagées NetArchTest + règles d'établissement (nouvelles)
    └── *.IntegrationTests                 # Testcontainers PostgreSQL (PostGIS pour Directory) + RabbitMQ
```

Ajouts à `Healthy.Shared` :

| Composant | Couche | Rôle |
| --- | --- | --- |
| `IEstablishmentContext` | Application | Établissement actif de la requête (ou absent pour un patient) |
| `EstablishmentContextMiddleware` | Web | Lit `X-Establishment-Id` propagé par la Gateway, vérifie le claim d'appartenance, alimente le contexte |
| `EstablishmentRlsConnectionInterceptor` | Infrastructure | Intercepteur de connexion EF Core : `set_config('app.establishment_id', …)` et `set_config('app.patient_id', …)` à chaque ouverture de connexion (chaîne vide sans contexte). Réalisé à l'itération 09 (le nom du plan, `EstablishmentRlsInterceptor`, est précisé) |
| `IEstablishmentScoped` | Domain | Marqueur des entités portant `EstablishmentId` (filtre global automatique) |
| `IHealthDataAccessLogger` | Application | Publie un enregistrement d'accès vers Compliance (via outbox) |
| `IFieldEncryptor` | Infrastructure | Chiffrement applicatif des colonnes de santé (§ 8) |
| `IdempotencyFilter` | Web | Filtre de l'attribut `[Idempotent]` : rejoue la réponse d'une écriture déjà traitée pour un même en-tête `Idempotency-Key` (UUID obligatoire), s'appuie sur `IIdempotencyStore` (réservation atomique Redis `SET NX PX` ou mémoire verrouillée, instance unique). Réalisé à l'itération 09 ; aucune action existante n'est encore annotée |

## 3. Résolution de l'établissement et isolation

```mermaid
sequenceDiagram
  participant C as Client (portail pro)
  participant G as Gateway
  participant S as Service
  participant DB as PostgreSQL
  C->>G: GET /api/v1/appointments (Bearer, X-Establishment-Id: E1)
  G->>G: valider le jeton ; E1 ∈ claim establishments ?
  alt non membre
    G-->>C: 403 problem+json (establishment.not_member)
  else membre
    G->>S: requête + X-Establishment-Id: E1
    S->>S: EstablishmentContextMiddleware (revérifie le claim)
    S->>DB: SET app.establishment_id = 'E1' ; SELECT … (filtre EF : EstablishmentId = E1)
    DB-->>S: lignes de E1 uniquement (politique RLS)
    S-->>C: 200
  end
```

- **Claim `establishments`** : liste des établissements du professionnel et de son rôle dans chacun (`[{ "id": "…", "roles": ["practitioner"] }]`), ajoutée au jeton par un mapper Keycloak à partir des appartenances gérées par Staff (synchronisées dans Keycloak par événement `staff.membership-changed`).
- **Rôle effectif** : les rôles de l'établissement actif, et non l'union de tous les établissements.
- **Politique RLS type** (sur chaque table portant `establishment_id`) :

```sql
ALTER TABLE appointments ENABLE ROW LEVEL SECURITY;
ALTER TABLE appointments FORCE ROW LEVEL SECURITY;
CREATE POLICY establishment_isolation ON appointments
  USING (
    establishment_id = NULLIF(current_setting('app.establishment_id', true), '')::uuid
    OR patient_id = NULLIF(current_setting('app.patient_id', true), '')::uuid
  )
  WITH CHECK (
    establishment_id = NULLIF(current_setting('app.establishment_id', true), '')::uuid
    OR patient_id = NULLIF(current_setting('app.patient_id', true), '')::uuid
  );
```

- Les variables valent la chaîne vide quand le contexte est absent (connexions poolées, réinitialisées à chaque ouverture) : `NULLIF` la convertit en `NULL`, ce qui ne donne aucune ligne au lieu d'une erreur de conversion `''::uuid`. Au niveau base, une écriture au titre d'un patient est acceptée dans tout établissement ; son contrôle relève de la couche applicative (`IAccessGuard`).
- Le filtre global EF Core lit l'établissement et le patient actifs sur l'instance du `DbContext` (le modèle est mis en cache par type de contexte : un filtre lisant un objet extérieur figerait les valeurs de la première requête).

- Le rôle de base de données de l'application **n'est pas propriétaire** des tables (sinon la RLS est contournée) ; les migrations s'exécutent avec un rôle distinct.
- **Tâches techniques** (consommateurs d'événements, tâches planifiées) : elles positionnent explicitement l'établissement de l'événement traité ; un rôle de base « système » contournant la RLS n'est autorisé que pour les projections transverses de Directory, et il est signalé par un test d'architecture. **Itération 12 (D3)** : Directory l'utilise pour trois vues en lecture seule, identifiants et libellés seulement : `pending_establishment_verifications` (file de vérification du back-office, sans donnée personnelle), `practitioner_establishments` (établissements actifs d'un professionnel, pour réagir à ses événements ; décision PA2) et `admin_establishment_search` (identifiant, nom, type et statut des établissements non supprimés, pour la recherche de l'administrateur de plateforme ; extension RCT-12-20, 11/12/2026 : le rôle reçoit `SELECT` sur la vue, sur les colonnes `Kind` et `DeletedAt` en plus des colonnes déjà accordées, et une politique `SELECT` sur les établissements non supprimés ; aucune adresse, aucun contact, aucun paramètre) ; les actions du back-office sur un établissement positionnent explicitement le contexte d'établissement de la cible avant d'écrire.
- **Exception de Staff à la RLS (itération 12, D13, acceptée au point d'arrêt 3 du 09/12/2026)** : `MembershipLinks`, lien transverse d'un professionnel vers ses appartenances, n'est pas `IEstablishmentScoped` (donc hors RLS) et ne porte que des identifiants, des rôles, un statut et l'expiration, jamais une adresse ni un nom. Elle est écrite dans la même transaction que l'appartenance et lue par **trois lecteurs** seulement : la synchronisation des claims Keycloak, la recherche du support (US-016) et l'octroi du rôle `practitioner` à la vérification du professionnel (RG-016). Pour ce dernier, Staff consomme son propre événement `staff.professional-verified` (file `staff.practitioner-grant`). Un test d'architecture de Staff (`Given_ApplicationAssembly_When_CheckingMembershipLinkReaders_…`) échoue à toute lecture supplémentaire, et un second limite l'accès côté Infrastructure.

## 4. Identité et authentification

| Élément | Realm patients | Realm professionnels |
| --- | --- | --- |
| Identifiant | Numéro de téléphone (E.164, `+225…`) | Adresse e-mail |
| Facteurs | OTP SMS (6 chiffres, 5 minutes, 3 essais, 5 envois par heure) ; biométrie locale pour déverrouiller | Mot de passe + TOTP obligatoire pour `establishment_admin`, `platform_admin`, `verifier` ; recommandé pour les autres ; **clé d'accès WebAuthn** sans mot de passe ni TOTP (itération 16, D16, satisfait `mfa_required`), mot de passe + TOTP en secours |
| Clients | `healthy-patient-mobile` (public, PKCE), `healthy-patient-web` (public, PKCE) | `healthy-pro-web`, `healthy-pro-mobile`, `healthy-backoffice` (publics, PKCE) |
| Durées | Jeton d'accès 5 min ; rafraîchissement 90 jours glissants sur l'appareil de confiance, révocable (NFR-014) | Jeton d'accès 5 min ; session 12 h |
| Claims spécifiques | `patient_id` | `establishments`, `professional_id`, `platform_roles` |

- **Authenticator OTP SMS** : SPI Java Keycloak (`healthy-keycloak-sms-otp`), qui appelle l'agrégateur SMS par HTTP ; construit et testé dans un projet Maven du dépôt, packagé dans l'image Keycloak. Inscription (US-001) : le compte Keycloak est créé à la vérification de l'OTP ; le premier appel `updateMyPatientProfile` crée le patient (rattachement d'un patient non réclamé selon RG-008) et publie `patient.registered`.
- **Validation par les services** : deux schémas JWT Bearer (un par émetteur), même audience `healthy-api` ; la transformation de claims existante est étendue aux claims ci-dessus.
- **Mode Development** (existant) : l'identité de développement accepte des claims `establishments` et `patient_id` configurables, pour exercer les mêmes politiques en local.
- **Réalisé à l'itération 11, écarts au présent document** : (1) le fournisseur est livré avec le seul adaptateur **`simulator`** (port `SmsSender`, ressource `/realms/patients/sms-simulator/messages` active en développement seulement) ; l'adaptateur HTTP de l'agrégateur arrive quand son contrat est connu (avant la recette de l'itération 13) ; (2) `platform_roles` porte **tous** les rôles du realm (mapper standard, aucun mapper Java) et **les services ne retiennent que** `platform_admin`, `verifier`, `support`, `moderator` ; (3) le TOTP de `establishment_admin` s'appuie sur un rôle technique `mfa_required` attribué avec le rôle (Keycloak ne conditionne pas un sous-flux sur un attribut JSON) ; (4) les cinq rôles hérités (`admin`, `doctor`, `nurse`, `receptionist`, `billing_staff`) sont **temporairement** des rôles du realm `professionals`, le realm `healthy` étant supprimé ; (5) un client de test `healthy-e2e` (flux par mot de passe) n'existe que dans les realms de développement ; (6) le claim `establishments` est tenu par un attribut d'utilisateur JSON en lecture seule pour l'utilisateur, alimenté à partir de l'itération 12 (Staff) et `patient_id` de l'itération 13 (Patient) ; (7) le schéma JWT est choisi par le **chemin** `/realms/<nom>` de `iss` (l'hôte public de Keycloak diffère de l'URL interne en pile Docker) ; (8) la connexion de l'application **Pro** mobile est reportée à l'itération 15 (D13).
- **Réalisé à l'itération 12, écarts au présent document** : (1) **Staff** : les agrégats `Professional`, `Membership` et `Act` sont ajoutés dans des tables distinctes, l'agrégat hérité `Staff` n'est pas « étendu » (§ 7) ; (2) la synchronisation Keycloak passe par **deux files** `staff.identity-sync.<routing key>` (une file, un type d'événement) et recalcule l'attribut complet ; `registrationEmailAsUsername` est actif dans le realm `professionals` ; (3) **MinIO** est construit depuis les sources (`docker/minio/Dockerfile`, dépôt amont archivé), chiffrement par clé statique de développement en attendant OpenBao (itération 19) ; (4) Directory lit **trois vues** en lecture seule sous un rôle système (`pending_establishment_verifications`, `practitioner_establishments`, et `admin_establishment_search` ajoutée par RCT-12-20) et Staff lit `MembershipLinks` hors RLS (trois lecteurs déclarés), exceptions signalées par des tests d'architecture ; (5) Directory et Compliance ne déclarent aucune route héritée sauf `/health` (liste figée à 3) ; (6) les e-mails sont envoyés par Notification seule (`IEmailSender`, MailKit, Mailpit), et deux événements `personal` portent l'adresse d'un professionnel ; (7) la levée automatique d'une suspension à `until` n'est pas faite (levée par `verify*`) ; (8) pas de carte dans le portail pro (**levé à l'itération 14**, D12 : la position d'un site se fixe sur une carte Leaflet) ; (9) conteneurs à nom fixe : un seul projet compose par poste.
- **Réalisé à l'itération 14, écarts au présent document** : (1) la **recherche** est une projection PostgreSQL (`search_entries`, `public_acts` : texte `tsvector` sans accents, trigrammes, PostGIS), sans moteur de recherche dédié ni cache Redis (mesuré à l'itération 19) ; ces tables **publiques sont hors RLS**, exception figée par un test d'architecture ; (2) Directory **ne consomme pas** `staff.professional-registered` (classé `personal`, porte l'e-mail) : Staff publie `staff.professional-profile-changed`, classé `public`, aussi à l'inscription ; (3) la **prochaine disponibilité** n'a pas de producteur avant l'itération 15 : `next_available_at` reste nul, le tri par disponibilité retombe sur la distance puis le nom, et `availableBefore` ne retient aucune entrée ; (4) les résultats sont regroupés **par praticien** (à l'itération 14, le site le plus proche ; depuis l'itération 16, le site retenu suit le tri : le plus proche pour `distance` et `fee` avec une position, sinon celui de la prochaine disponibilité la plus proche) ; (5) le **catalogue CMU** est versionné dans Compliance (import par l'exploitant, information déclarative sans convention CNAM) et `accepts_cmu` d'une entrée vaut « établissement conventionné » ; (6) les **favoris** sont tenus par Patient (RLS par `app.patient_id`) avec une projection `directory_listings` alimentée par `directory.listing-changed` ; (7) les **cartes** utilisent Leaflet (web) et Mapsui (mobile), tuiles configurables (OpenStreetMap en développement et en recette, fournisseur de production à choisir avant l'itération 20) ; (8) les fiches partagées sont rendues côté client, sans aperçu de lien (rendu côté serveur reporté, version 2) ; (9) **Keycloak 26.8.3** remplace la 25.0 (publication de toutes les images) ; (10) les tables de Directory portent le nom EF Core en PascalCase (`SearchEntries`, `PublicActs`, `PractitionerProfiles`, `PractitionerAvailabilities`, `CoverageCatalogStates`), et non `search_entries` ni `public_acts` du § 7 (Patient et Compliance utilisent `snake_case`) ; (11) la republication de l'existant (`republish-directory` de Staff, `rebuild-search --republish` de Directory) alimente l'annuaire à partir des données antérieures à l'itération 14 (REV-14-003, `docs/RUNBOOKS.md`).
- **Contrat de l'itération 15 (agenda), écarts au présent document** : (1) **D3** : la table `slots` ne contient que les périodes **occupées** (`held`, `booked`, `blocked`) ; les créneaux libres sont **calculés à la demande** (plages valides, durée de l'acte, horizon et délai minimal), l'état `free` n'est jamais matérialisé et l'identifiant d'un créneau libre est un UUID v5 déterministe (praticien, site, acte, début) ; (2) **D5** : la contrainte d'exclusion ne couvre pas les plages récurrentes ; le chevauchement entre établissements (RG-033) est refusé à la création et à la modification d'une plage, par lecture de la vue système `professional_availability_windows` (une exception à la RLS, figée par un test d'architecture) et verrou consultatif par praticien ; (3) l'ancien agrégat `Appointment` coexiste avec ces tables jusqu'à l'itération 16 (D1) ; (4) **table transverse `professional_states`** (hors RLS, suspension et nom affiché : les événements `staff.professional-suspended` et `staff.professional-profile-changed` n'ont pas d'établissement ; décision de l'utilisateur du 21/12/2026) ; (5) la prochaine disponibilité est publiée par site (`next_availabilities`, D8), recalculée à chaque changement et par une tâche horaire. **Constats de réalisation (point d'arrêt 5)** : (6) **verrou consultatif** : `pg_advisory_lock` de session sur une connexion tenue ouverte jusqu'après l'enregistrement, non `pg_advisory_xact_lock` (la stratégie de reprise EF Core interdit une transaction utilisateur) ; même garantie de sérialisation par praticien ; (7) **noms** : tables et colonnes en PascalCase (`AvailabilityRules`, `Slots`, `NextAvailabilities`…) comme les migrations existantes, la vue système gardant son nom `professional_availability_windows` ; (8) **`establishment_practitioners`** est clé par l'identifiant de l'appartenance (un professionnel peut avoir plusieurs appartenances successives), sans unique `(establishment_id, professional_id)` ; le nom affiché est porté par `professional_states` ; (9) **deux vues système** (`professional_availability_windows`, `professional_occupied_periods`) lues par le rôle `healthy_appointment_system` (variable `HEALTHY_DB_APPOINTMENT_SYSTEM_PASSWORD`) ; (10) la vue publique des créneaux lit les périodes occupées de **tous** les établissements du praticien par la seconde vue, le calcul des plages restant sous RLS ; (11) l'index partiel des périodes bloquées est reporté à l'itération 19 (performance).
- **Contrat de l'itération 16 (réservation et notifications), écarts au présent document** : (1) **D16** : politique WebAuthn **sans mot de passe** du realm `professionals` (vérification de l'utilisateur requise, clé résidente, identifiant de partie de confiance = hôte de Keycloak) ; la connexion par clé d'accès remplace mot de passe et TOTP et satisfait `mfa_required`, mot de passe + TOTP restent le secours ([sécurité § 2.4](HEALTHY-Securite.md)) ; (2) **D15** : thème de connexion `seneya-pro` du realm `professionals` (lien `otpauth://` sur écran étroit) ; (3) `appointments` est sous **double politique RLS** (établissement pour les professionnels, patient et personnes à charge pour le patient), voir § 7.
- **Réalisé à l'itération 13, écarts au présent document** : (1) **Patient** étend la table héritée `patients` (colonne `commune_code` au lieu de `commune_id`, téléphone dans `PhoneNumber`, statuts `Active`, `DeletionPending`, `Deleted`) ; l'accès système à `Patients` passe par le paramètre de session `app.patient_system` et non par un second rôle PostgreSQL ; (2) `sms_log` est la table `SmsLogs` (convention de Notification) et ne trace que les envois réussis ; (3) **pas d'adaptateur HTTP d'agrégateur SMS** : simulateur dans Mailpit seulement ; (4) la **recette** est un cluster k3s local à un nœud : PostgreSQL en `StatefulSet` à un réplica (et non CloudNativePG, itération 20), secrets Kubernetes (et non OpenBao, itération 19), Keycloak en `start-dev` sur H2 avec volume persistant (durcissement à l'itération 20), Flux CD tirant la branche `deploy/recette` ; (5) pods non root et NetworkPolicies de base, **sans** `readOnlyRootFilesystem` (non validable sans cluster à ce stade) ; (6) le contrat `gender` n'a pas de liste fermée ; (7) les routes `search`, fiche d'un professionnel et fiche d'un établissement de Directory ne sont pas encore servies (hors smoke test).

## 5. Flux principaux

### 5.1 Réservation avec paiement en ligne

> **Réalisé à l'itération 17** (D1 à D16). Appointment et Payment ne communiquent que **par événements** et outbox : aucun appel HTTP entre services. Simulateur seul (aucun contrat d'agrégateur) ; paiement en ligne désactivé par défaut (`Booking:OnlinePaymentEnabled`).

```mermaid
sequenceDiagram
  participant P as App Patient
  participant A as Appointment
  participant Y as Payment
  participant AG as Agrégateur
  participant N as Notification
  P->>A: POST /appointments (créneau, paymentMode = online, Idempotency-Key)
  A->>A: période held, statut pending_payment, montant figé, échéance 15 min
  A-->>P: 201 (montant, échéance)
  A-->>Y: appointment.payment-requested (projection PayableAppointments)
  P->>Y: POST /payments (appointmentId, opérateur, numéro) ; 409 tant que la projection n'est pas arrivée
  Y->>AG: InitiateAsync (référence = paymentId)
  AG-->>P: demande de validation sur le téléphone (ou page de l'agrégateur)
  AG->>Y: notification signée (par la Gateway)
  Y->>AG: GetStatusAsync (vérification serveur)
  Y-->>A: payment.succeeded ou payment.failed (outbox)
  A->>A: confirmed
  A-->>N: appointment.booked (outbox, à la confirmation)
  N-->>P: SMS de confirmation
  Note over A: sans paiement dans les 15 min : expired, créneau libéré, appointment.expired et appointment.slot-released
  Note over A,Y: succès après expiration : créneau libre, confirmé ; sinon appointment.payment-unapplied, puis remboursement intégral
```

Rattrapage : Payment interroge l'agrégateur toutes les 2 minutes pendant 30 minutes, puis toutes les heures pendant 24 heures, avec signalement en supervision (RG-070). Annulation : `appointment.cancelled.v2` (`RefundEligible`) déclenche le remboursement ; `payment.refunded` à son aboutissement.

### 5.2 Réservation avec paiement sur place

Même flux sans Payment : le rendez-vous passe directement à `Confirmed` si le professionnel l'autorise (PAY-004) ; Billing crée la facture à l'arrivée du patient et enregistre l'encaissement (PAY-005, FIN-005).

### 5.3 Vérification d'un professionnel

```mermaid
sequenceDiagram
  participant PR as Portail pro
  participant ST as Staff
  participant CM as Compliance
  participant BO as Back-office
  participant D as Directory
  PR->>ST: inscription + justificatifs
  ST->>CM: dépôt des documents (stockage objet chiffré)
  BO->>ST: valider (verifier)
  ST-->>D: staff.professional-verified
  D->>D: profil publié dans l'annuaire
```

## 6. Persistance par service

| Service | Base | Extensions | Multi-établissements | Particularités |
| --- | --- | --- | --- | --- |
| Patient | `HealthyPatient` | – | Non (portée patient) | Numéro de téléphone unique, normalisé E.164 |
| Staff | `HealthyStaff` | – | Partiel (appartenances, actes, tarifs) | Justificatifs : métadonnées seulement (fichiers dans Compliance) |
| Directory | `HealthyDirectory` (nouvelle) | `postgis`, `unaccent`, `pg_trgm` | Établissements : racine ; projection de recherche : transverse | Index GiST sur la position, GIN sur le texte |
| Appointment | `HealthyAppointment` | `btree_gist` | Oui | Contrainte d'exclusion sur les créneaux d'un même praticien (`EXCLUDE USING gist`) |
| Billing | `HealthyBilling` | – | Oui | Montants en XOF, entiers (pas de centimes). Itération 18 : double politique RLS (établissement, ou patient et personnes à charge), écritures d'encaissement en ajout seul, reçus PDF produits à la demande |
| Payment | `HealthyPayment` (nouvelle) | – | Oui | Journal immuable des transitions de transaction ; preuves de webhook conservées |
| Notification | `HealthyNotification` | – | Partiel | Journal d'envoi des SMS (sans contenu médical), préférences par patient |
| Compliance | `HealthyCompliance` (nouvelle) | – | Partiel | Journal d'accès en ajout seul (aucune mise à jour ni suppression applicative) |
| MedicalRecords | `HealthyMedicalRecords` | `pgcrypto` | Oui | Phase 2 |
| Telehealth | `HealthyTelehealth` (nouvelle) | – | Oui | Phase 2 |

Règles communes : migrations EF Core versionnées et appliquées par l'image de migrations existante ; tables `OutboxMessages` et `ProcessedIntegrationMessages` dans chaque base (existant) ; horodatages en `timestamptz` UTC ; suppression logique uniquement là où la conservation légale l'impose.

## 7. Modèle de données du MVP

> Confirmé par les spécifications fonctionnelles (statuts, contraintes RG-032 à RG-035, RG-066) ; colonnes de détail figées par l'itération qui implémente chaque table.

### Directory

| Table | Colonnes principales | Index et contraintes |
| --- | --- | --- |
| `establishments` | `id`, `name`, `kind` (cabinet, clinique, centre, hôpital), `status` (draft, pending_verification, verified, published, rejected, suspended), `rejection_reason`, `legal_id`, `phone`, `created_at` | unique `legal_id` |
| `sites` | `id`, `establishment_id`, `name`, `commune_id`, `neighbourhood_id`, `address_line`, `landmark` (point de repère, GEO-002), `location geography(Point)`, `opening_hours jsonb`, `accessibility jsonb` | GiST `location` |
| `care_services` | `id`, `establishment_id`, `site_id`, `name`, `specialty_id` | – |
| `specialties`, `professions` (`requires_order_registration`), `communes`, `neighbourhoods` | référentiels transverses (hors RLS), `active` pour la désactivation | unique `code` |
| `establishment_settings` | versions des paramètres d'un établissement (valeurs, `effective_from`, auteur ; itération 12, D11) | RLS ; unique `(establishment_id, version)` |
| `establishment_practitioners` | projection (`establishment_id`, `professional_id`, `verified`, `active` ; itération 12, D10) alimentée par `staff.membership-changed`, `staff.professional-verified` et `staff.professional-suspended` | RLS |
| `search_entries` | projection de recherche, **une ligne par (praticien, site)** et **une par (établissement, site)** publiés (itération 14, D3) : `id`, `kind` (professional, establishment), `subject_id`, `establishment_id`, `site_id`, `display_name`, `specialty_codes text[]`, `profession_code`, `commune_code`, `neighbourhood_code`, `landmark`, `location`, `fee_min_xof`, `accepts_cmu`, `modes` (présentiel, téléconsultation, domicile), `gender`, `verified`, `published`, `next_available_at`, `search_vector tsvector` (configuration française sans accents : nom, spécialités, établissement), `sponsored_until` (toujours nul, H4). **Écart** : `specialty_codes` (codes du référentiel) remplace `specialty_ids uuid[]`, comme `commune_code` à l'itération 13. **Données publiques seulement ; table hors RLS** (exception figée par un test d'architecture) ; recalcul complet par clé (établissement ou praticien), idempotent, reconstruction complète par `rebuild-search` | GIN `search_vector`, trigrammes (`pg_trgm`) sur le nom sans accents, GiST `location`, btree `next_available_at` |
| `public_acts` | projection des actes publiés (itération 14, D4) : `act_id`, `professional_id`, `establishment_id`, `label`, `duration_minutes`, `fee_xof`, `deposit_xof`, `cmu_covered`, `online_booking`, alimentée par `staff.act-changed` ; données publiques, hors RLS | unique `act_id` ; btree `professional_id` |

### Appointment

> **Itération 15 (agenda et disponibilités)** : tables `availability_rules`, `slots`, `acts`, `establishment_practitioners`, `booking_settings`, `sites`, `next_availabilities` et vue système `professional_availability_windows`, **sous RLS par établissement** (`establishment_isolation`), sauf la vue système et la table transverse `professional_states` (voir ci-dessous). Les rendez-vous relèvent de l’itération 16 (ci-dessous) ; `queue_entries` reste à venir.

> **Réalisé à l'itération 16 (réservation, D1 à D12, D19)** : l'ancien agrégat est **supprimé** (migration `AddBooking`, aucune donnée de production) ; `appointments` devient le rendez-vous de la plateforme (cycle de vie § 3 des spécifications, **confirmé** à la réservation sur place seulement : `pending_payment` et `expired` arrivent avec Payment, itération 17) sous **double politique RLS** ; `waitlist_entries` est reprise et complétée de `waitlist_offers` ; `guardianships` et `listings` sont des projections ; `queue_entries` reste à l'itération 18. Les colonnes ci-dessous sont celles de l'itération 16 ; les tables de données patient sont sous RLS, avec un test croisé (deux établissements, deux patients) ; `guardianships` et `listings` en sont exclues. Les noms de colonnes ci-dessous sont logiques (le code les écrit en `PascalCase`, sauf `guardianships`).

| Table | Colonnes principales | Index et contraintes |
| --- | --- | --- |
| `availability_rules` | `id`, `establishment_id`, `professional_id`, `site_id`, `weekday`, `start_time`, `end_time`, `act_ids uuid[]`, `online_booking`, `valid_from`, `valid_to` | RLS ; index `(professional_id, weekday)` |
| `slots` | `id`, `establishment_id`, `professional_id`, `site_id`, `period tstzrange`, `state` (**`held`, `booked`, `blocked` seulement**, `free` non matérialisé), `reason` (blocage seulement, jamais affiché au patient) | RLS ; `EXCLUDE USING gist (professional_id WITH =, period WITH &&)` (extension `btree_gist`), sans condition d'établissement : RG-032 et RG-033 pour les périodes occupées |
| `acts` | projection de `staff.act-changed` : `act_id`, `professional_id`, `establishment_id`, `label`, `duration_minutes`, `online_booking`, `deleted` | RLS ; unique `act_id` |
| `establishment_practitioners` | projection de `staff.membership-changed` : `membership_id`, `establishment_id`, `professional_id`, `roles`, `active` (le nom affiché et la suspension sont dans `professional_states`) | RLS ; clé = identifiant de l'appartenance (plusieurs appartenances successives possibles), index `(professional_id)` et `(establishment_id)` |
| `professional_states` (**table transverse, hors RLS**) | projection de `staff.professional-suspended` et `staff.professional-profile-changed` : `professional_id`, `display_name`, `suspended`, `suspended_until` (identifiant, drapeau et nom public seulement) | Écart à D4, validé par l'utilisateur le 21/12/2026 : ces deux événements n'ont pas d'établissement, donc aucune ligne par établissement ne peut les recevoir sous RLS ; table hors RLS (exception figée par `AgendaModelAndMigrationTests`), lue seulement en interne (validation des plages, créneaux, agenda), jamais exposée telle quelle ; unique `professional_id` |
| `booking_settings` | projection de `directory.establishment-settings-changed` : `establishment_id`, `booking_horizon_days`, `minimum_notice_hours`, `version` | RLS ; unique `establishment_id` |
| `sites` | projection de `directory.site-changed` : `establishment_id`, `site_id`, `name`, `active` | RLS ; unique `site_id` |
| `next_availabilities` | dernière valeur publiée par `appointment.slots-changed` : `establishment_id`, `professional_id`, `site_id`, `next_available_at`, `published_at` | RLS ; unique `(professional_id, site_id)` ; lecture `FOR UPDATE SKIP LOCKED` par la tâche horaire |
| `professional_availability_windows` (**vue système, lecture seule**) | `professional_id`, `weekday`, `start_time`, `end_time`, `valid_from`, `valid_to`, `establishment_id` (aucune autre colonne) : plages de tous les établissements d'un praticien, pour refuser un chevauchement entre établissements (RG-033, D5) | hors RLS ; lue par un rôle système dédié, figée par un test d'architecture ; sérialisation par verrou consultatif de session (`pg_advisory_lock`) sur le praticien |
| `professional_occupied_periods` (**vue système, lecture seule**) | `professional_id`, `start`, `end` (ni établissement, ni site, ni état, ni motif) : périodes occupées d'un praticien dans tous les établissements, pour retirer des créneaux publics ceux qu'occupe un autre établissement (RG-033, D3) | hors RLS ; même rôle système, même contexte ; figée par les tests de modèle, de migration et d'intégration |
| `appointments` | `id` (identique à l’identifiant de la période `booked` de `slots`), `code` (`RV-` et six caractères), `establishment_id`, `professional_id`, `site_id`, `act_id`, `patient_id`, `booked_by_patient_id` (responsable pour un proche, RG-043), `start`, `end`, `status` (**`confirmed` et `cancelled`** à l’itération 16 ; les autres états du cycle § 3 sont réservés), `payment_mode` (`on_site` seul), `kind`, `amount_xof`, libellés figés (`act_label`, `professional_display_name`, `site_name`), `cancellable_free_until`, `cancelled_by` (patient, establishment), `cancellation_reason` (**texte libre de 500 caractères au plus**, lu par le patient et l’établissement seulement, jamais dans un événement, un journal ni un SMS) | **RLS double** : `establishment_isolation` (`app.establishment_id`) ou `patient_isolation` (`app.patient_id`, et personnes à charge lues dans `guardianships`), plus `appointment_system_read` (lecture seule sous `app.appointment_system`) ; unique `code` ; **`EXCLUDE USING gist (patient_id, période) WHERE (statut actif)`** (`appointments_patient_no_overlap`, RG-035, tous établissements) ; index `(patient_id, start)` et `(establishment_id, professional_id, start)` |
| `guardianships` (projection) | `dependent_patient_id`, `guardian_patient_id`, `guardian_kind`, `relationship`, `removed_at`, `last_event_at`, alimentée par `patient.dependent-*` (D7) | **hors RLS** (les politiques des rendez-vous et de la liste d’attente la lisent sans contexte ; exception figée par `BookingModelAndMigrationTests`) ; clé `(dependent_patient_id, guardian_patient_id)` ; implémentation générique de `Healthy.Shared.Infrastructure` |
| `listings` (projection) | `kind` (professional, establishment), `target_id`, `display_name`, `published`, `last_event_at`, alimentée par `directory.listing-changed` (D8) ; données publiques ; une fiche absente vaut non publiée | hors RLS ; clé `(kind, target_id)` ; exception figée par un test d’architecture |
| `booking_consents` (projection) | `consent_id`, `patient_id`, `revoked`, alimentée par `compliance.consent-granted` et `-revoked`, nature `data_processing` seulement | hors RLS (consommateurs sans contexte patient, identifiants seulement) ; clé `consent_id`, index `patient_id` ; exception figée par test |
| `booking_profiles` (projection) | `patient_id`, `missing_fields` (noms de champs, jamais de valeur), `erased`, `last_event_at`, alimentée par les événements de Patient | hors RLS ; clé `patient_id` ; absente : profil inconnu, réservation refusée ; exception figée par test |
| `waitlist_entries` | `id`, `professional_id` (inscription par praticien, tous établissements : aucun `establishment_id`), `patient_id`, `registered_by_patient_id` (responsable pour un proche), `professional_display_name`, `wanted_from`, `wanted_to` (échéance), `status`, `created_at` | RLS patient et portée système nommée ; unique `(patient_id, professional_id)` pour le statut actif ; index `(professional_id, status)` |
| `waitlist_offers` | `id`, `entry_id`, `patient_id`, `recipient_patient_id`, `slot_establishment_id` (pas de RLS d’établissement), `slot_id`, `professional_id`, `site_id`, `act_id`, libellés figés, `start`, `end`, `expires_at` (30 minutes), `status` (open, taken, expired), `release_id` (libération du créneau à laquelle répond l’offre) | RLS patient et portée système nommée ; unique `(entry_id, slot_id, release_id)` ; index `(status, expires_at)` et `(slot_id, status)` ; offres échues traitées par la tâche périodique (D12) |
| `queue_entries` | `id`, `establishment_id`, `site_id`, `appointment_id`, `arrived_at`, `called_at` | – |

> **Contrat de l'itération 18, P16 et P19 (spécifié)** : retours `arrived` vers `confirmed` et `no_show` vers `confirmed` le jour même ; `appointments` reçoit `overlap_exempt` (vrai pour les chevauchements nés d'une fusion), exclu de `appointments_patient_no_overlap`. **Fusion** : chaque service lit sous le motif système `PatientMerge` puis écrit dans le contexte de chaque ligne (les portées système existantes d'Appointment et de Payment restent en lecture seule) ; rejouable, alias enregistré en premier. Patient reçoit aussi un motif pour le rapprochement à la création (P7, P17, P18).

> **Contrat de l'itération 18 (spécifié, à réaliser à la Task 5)** : `appointments.status` reçoit `arrived`, `in_consultation`, `completed` et `no_show`, avec les dates correspondantes (`arrived_at`, `started_at`, `completed_at`, `no_show_at`) ; `booked_by_patient_id` devient facultatif (réservation du secrétariat, P2) ; une projection des noms affichés des patients (`patient_names`, D5) sert l'agenda et la file d'attente. La file d'attente (`getQueue`) est prévue en lecture des `appointments` aux états `arrived` et `in_consultation` : la table `queue_entries` ci-dessus n'est pas requise par le contrat, son maintien sera tranché à la Task 5.

### Billing

> **Contrat de l'itération 18 (spécifié, à réaliser aux Tasks 6 et 7 ; D1, D8 à D12)** : l'ancien modèle de factures est supprimé. Tables sous **double politique RLS** (établissement, ou patient et personnes à charge), avec test croisé par table ; outbox et inbox. Noms logiques.

| Table | Colonnes principales | Index et contraintes |
| --- | --- | --- |
| `invoices` | `id`, `invoice_number`, `establishment_id`, `site_id`, `patient_id`, `booked_by_patient_id`, `appointment_id`, `appointment_code`, `appointment_start`, `amount_xof`, `status` (issued, partially_paid, paid, cancelled), `issue_date` | unique `appointment_id` ; unique `(establishment_id, invoice_number)` ; aucun acte ni motif |
| `settlements` | `id`, `invoice_id`, `kind` (payment, reversal), `amount_xof` (positif), `means` (cash, mobile_money, card, online), `recorded_at`, `reversed_settlement_id`, `reason` (écriture inverse, jamais rendu au patient ni publié), `recorded_by` (auteur, P11, jamais rendu au patient ; nul pour une écriture automatique), références `payment_id` et `refund_id` | **ajout seul** (ni `UPDATE` ni `DELETE` pour `healthy_app`, RG-066) ; unique `reversed_settlement_id`, `payment_id` et `refund_id` quand ils sont renseignés |
| `invoice_number_counters` | `establishment_id`, `year`, `last_value` | clé `(establishment_id, year)`, incrément verrouillé : numérotation par établissement et par année (D8) |
| `billable_appointments` (projection) | `appointment_id`, `code`, `establishment_id`, `site_id`, `patient_id`, `booked_by_patient_id`, `start`, `amount_xof`, `payment_mode`, `status` | alimentée par `appointment.*` et `appointment.snapshot` ; unique `appointment_id` |
| `guardianships` (projection) | alimentée par `patient.dependent-*` (implémentation générique de `Healthy.Shared.Infrastructure`) | – |
| `patient_names` (projection) | `patient_id`, `display_name`, `erased`, `last_event_at`, alimentée par les événements de Patient (D5) | effacé à `patient.account-deleted` ; les factures sont conservées |
| `establishment_names`, `site_names` (projections) | noms des établissements et des sites (P12), alimentées par `directory.listing-changed` et `directory.site-changed` ; données publiques, hors RLS (à figer par un test d'architecture) | clé par établissement, par site |

### Payment

> **Réalisé à l'itération 17** (D1, D8, D13, D15) : service nouveau, base `HealthyPayment`. Tables de paiement sous **double politique RLS** (établissement, ou patient et personnes à charge), avec test croisé par table ; outbox et inbox. Noms logiques.

| Table | Colonnes principales | Index et contraintes |
| --- | --- | --- |
| `payment_transactions` | `id`, `establishment_id`, `appointment_id`, `patient_id`, `booked_by_patient_id`, `amount_xof`, `provider` (code de l'agrégateur), `channel` (orange, mtn, moov, wave, card), `payer_phone_masked` (**jamais le numéro complet**), `status` (initiated, pending, succeeded, failed, refunded), `failure_reason`, `provider_reference`, `refunded_amount_xof`, `provider_fee_xof` et `platform_commission_xof` (0 tant que le contrat n'est pas connu, RG-071), `created_at`, `completed_at` | au plus **une ouverte et une réussie** par rendez-vous (index uniques partiels, D8, RG-062) |
| `payment_events` | `transaction_id`, `kind` (transition, late_success), `from_status`, `to_status`, `source` (request, webhook, polling, back_office, event), `payload_hash`, `occurred_at` | **ajout seul** : ni `UPDATE` ni `DELETE` pour `healthy_app` (RG-069) |
| `refunds` | `id`, `transaction_id`, `amount_xof`, `cause` (cancellation, unapplied_payment, manual), `reason` (manuel seulement), `status` (requested, pending, succeeded, failed), `attempts`, `created_at`, `completed_at` | cumul borné au montant payé, sous verrou (RG-072) ; trois essais |
| `payable_appointments` (projection) | `appointment_id`, `code`, `patient_id`, `booked_by_patient_id`, `amount_xof`, `expires_at`, alimentée par `appointment.payment-requested` | unique `appointment_id` |
| `guardianships` (projection) | alimentée par `patient.dependent-*` (implémentation générique de `Healthy.Shared.Infrastructure`) | – |
| vues de supervision (**lecture seule**) | paiements, transitions et remboursements, sans nom de patient | rôle `healthy_payment_system`, colonnes figées par test (D15) |

Appointment (itération 17) : `appointments` reçoit le mode `online`, `online_amount_xof`, `online_amount_kind` (deposit, full_fee) et `hold_expires_at` ; `slots` porte l'état `held` ; `booking_settings` reçoit `deposit_percent` ; vue en lecture seule `support_patient_appointments` (D16) ; portée système : motifs `PaymentHoldExpiry` et `PaymentResult`.

### Patient, Staff, Compliance

| Table | Service | Colonnes principales |
| --- | --- | --- |
| `patients` (étendue) | Patient | + `phone_e164` (unique parmi les comptes actifs : filtré sur `keycloak_user_id` non nul et `status` actif), `gender`, `address`, `commune_code`, `email`, `emergency_contact`, `keycloak_user_id` (unique), `status` (`active`, `deletion_pending`), `deletion_requested_at`, `deletion_effective_at`. **Écart (itération 13, D6)** : `commune_code` (code du référentiel de Directory) remplace `commune_id` ; les colonnes héritées et les routes `/api/patients` sont conservées. **Itération 18 (D2)** : `keycloak_user_id` nul pour un patient créé par un établissement et non réclamé ; rattachement à l'inscription (RG-008) |
| `establishment_patients` | Patient | `establishment_id`, `patient_id`, `linked_at`, origine (création par l'établissement, rendez-vous) ; alimentée par `registerPatientForEstablishment`, `appointment.booked` et `appointment.snapshot` ; unique `(establishment_id, patient_id)` ; **RLS par établissement** (itération 18, D4) |
| `guardian_requests` | Patient | `id`, `guardian_patient_id` (sollicité), `child_patient_id` (son enfant), `requester_patient_id`, `source_patient_id` (dossier créé sous le demandeur), `status` (pending, accepted, declined, expired, closed), `created_at`, `expires_at` (30 jours ; nul tant que le sollicité n'a pas de compte, le délai part de son inscription, P20), `responded_at` ; lue par le sollicité sous `app.patient_id` ; aucun établissement (itération 18, P18) |
| `patient_aliases` | Patient, puis Appointment, Billing, Payment, Notification, Compliance | `source_patient_id` (clé), `target_patient_id`, `merged_at` ; hors RLS (identifiants seulement, exception à figer par test) ; dans Patient, le dossier source est vidé de ses données et gardé (itération 18, P19) |
| `dependencies` | Patient | `guardian_patient_id`, `dependent_patient_id`, `relationship`, `legal_representative` ; au plus 2 responsables par personne à charge (RG-004, D3) |
| `coverages` | Patient | `patient_id`, `kind` (cmu, insurance), `number`, `insurer_code`, `valid_to` (déclaratif ; non vérifié au MVP, RG-006) |
| `deletion_requests` | Patient | `patient_id`, `requested_at`, `effective_at`, `cancelled_at`, `executed_at` (itération 13, D10) |
| `support_patient_accounts` (vue en lecture seule) | Patient | identité, téléphone, statut, nombre de proches ; aucune couverture ni proche nominatif (itération 13, D9) |
| `professionals` (étendue de `Staff`) | Staff | + `verification_status`, `order_number`, `gender`, `bio`, `keycloak_user_id`. **Écart (itération 12, D6)** : `professionals` est une **nouvelle table** à côté de l'agrégat hérité `Staff`, qui est conservé tel quel (ses routes `/api/staff` sont figées) ; le modèle récent fait foi pour la plateforme |
| `memberships` | Staff | `professional_id` (nul tant que l'invitation n'est pas acceptée), `establishment_id`, `roles text[]`, `status` (invited, active, revoked, expired), empreinte SHA-256 du jeton d'invitation, `expires_at` (itération 12) |
| `acts` | Staff | `establishment_id`, `professional_id`, `label`, `duration_minutes`, `fee_xof`, `deposit_xof`, `cmu_covered` |
| `verification_documents` | Compliance | `subject_kind`, `subject_id`, `kind`, `file_name`, `content_type`, `size_bytes`, `object_key` (aléatoire), `uploaded_by`, `uploaded_at` (itération 12, D4) |
| `admin_audit_log` | Compliance | `actor_id`, `actor_roles`, `action`, `subject_kind`, `subject_id`, `reason`, `occurred_at` (ajout seul : pas de `UPDATE` ni de `DELETE` pour le rôle applicatif ; itération 12, D14) |
| `consents` | Compliance | `patient_id`, `kind`, `version`, `granted_at`, `granted_by_patient_id`, `revoked_at` ; RLS par `app.patient_id` (itération 13, D4) |
| `guardianships` (projection) | Compliance (puis Appointment et Payment) | `guardian_patient_id`, `dependent_patient_id`, `legal_representative`, alimentée par les événements `patient.dependent-*` ; implémentation générique dans `Healthy.Shared.Infrastructure` (itération 13, D5) |
| `patient_contacts` (projection) | Notification | `patient_id`, `phone_e164`, alimentée par `patient.registered` et `patient.phone-changed`, purgée à `patient.account-deleted` (numéro effacé, ligne conservée comme pierre tombale : un événement tardif ne la recrée pas ; itération 13, D8) |
| `scheduled_notifications` | Notification | `id`, `recipient_patient_id` (le patient qui reçoit : le responsable pour une personne à charge, RG-039), `kind` (confirmation, reminder, cancellation, rescheduling, waitlist_offer), `appointment_id`, `waitlist_offer_id`, `due_at`, `next_attempt_at`, `status` (scheduled, sent, cancelled, failed), `attempts`, `sent_at`, `code`, `professional_id`, `site_id`, `start`, `expires_at` ; **hors RLS** (tâche système) ; unique `(appointment_id, kind, due_at)`, qui devient `(appointment_id, kind, due_at, recipient_patient_id)` à l'itération 18 (P9) ; lecture `FOR UPDATE SKIP LOCKED` ; aucun texte (gabarits, D11). Tables d’appui : `appointment_schedules` (ordre des événements et rappels de la réservation), `reminder_settings` (RLS par établissement), `display_names` (itération 16) |
| `notification_preferences` | Notification | `patient_id`, `reminders`, `email` (les SMS obligatoires ne sont pas des préférences, RG-049) ; RLS par `app.patient_id` ; lues **à l’envoi** ; supprimées à `patient.account-deleted` (itération 16, D11) |
| `app_notifications` | Notification | `id`, `patient_id`, `scheduled_notification_id` (unique), `kind`, `appointment_id`, `waitlist_offer_id`, `title`, `body` (même contenu que le SMS, sans motif ni spécialité), `occurred_at`, `read_at` ; RLS par `app.patient_id` ; supprimées à `patient.account-deleted`. Le contrat remplace l’entité `Notification` de l’ancien modèle, qui subsiste pour `patient.created` et `billing.invoice.created` sans lecture par l’API (dette, itération 18) |
| `sms_log` | Notification | `patient_id`, numéro masqué, gabarit, statut, date d'envoi ; **sans contenu** (itération 13, D8) |
| `health_data_access_log` | Compliance | `patient_id`, `actor_id`, `actor_kind`, `establishment_id`, `resource`, `action`, `reason`, `occurred_at` (ajout seul) |
| `coverage_catalog` | Compliance | prestations couvertes par la CMU, établissements conventionnés (référentiel importé) ; **itération 14 (D9)** : versionné par `coverage_catalog_versions` (`source`, `reference_date`, `imported_at`, `imported_by`, version en vigueur) et ses lignes (prestations : `code`, `label`, `patient_share_rate` ; établissements conventionnés), l'ancienne version est conservée |
| `favorites` | Patient | `patient_id`, `target_kind` (professional, establishment), `target_id`, `created_at` ; unique `(patient_id, target_kind, target_id)` ; 50 au plus par patient (RG-028) ; **RLS par `app.patient_id`** comme `patients` ; anonymisés avec le compte (itération 14, D8) |
| `directory_listings` (projection) | Patient | `target_kind`, `target_id`, `display_name`, `published`, alimentée par `directory.listing-changed` ; données publiques, hors RLS (itération 14, D8) |

## 8. Chiffrement et protection des données de santé

| Donnée | Mécanisme |
| --- | --- |
| Transport | TLS 1.2+ partout ; certificats internes gérés dans le cluster (cert-manager, Apache-2.0) |
| Colonnes de santé (MedicalRecords, Telehealth, et notes médicales éventuelles) | **Chiffrement d'enveloppe** : clé de données par établissement, chiffrée par une clé maîtresse dans OpenBao (moteur Transit) ; AES-256-GCM côté application via `IFieldEncryptor` ; rotation de la clé maîtresse sans réécriture des données |
| Documents | Stockage objet MinIO, chiffrement côté serveur (SSE-KMS adossé à OpenBao), liens signés de 5 minutes |
| Sauvegardes | Chiffrées, conservées dans le pays, restauration testée chaque trimestre |
| Appareil mobile | SQLite chiffrée (SQLCipher, licence BSD), clé dans le Keystore Android ou le Keychain iOS |
| Journaux | Aucune donnée de santé ni numéro de téléphone complet dans les journaux (masquage `+225 07 •• •• •• 11`) |

## 9. Messagerie et outbox

L'infrastructure existante (outbox, DLQ, retry à paliers, consommateurs idempotents à trois états) est conservée. L'**enveloppe** évolue de façon compatible : on ajoute des champs à la classe de base `IntegrationEvent` et des en-têtes AMQP, sans en retirer.

| Champ (corps) | Type | Rôle |
| --- | --- | --- |
| `EventId` | `Guid` | Existant |
| `OccurredOn` | `DateTime` | Existant |
| `EventVersion` | `int` | Nouveau : version du schéma (défaut 1) |
| `Producer` | `string` | Nouveau : service producteur |
| `CorrelationId` | `string?` | Nouveau : identifiant de corrélation HTTP d'origine |
| `EstablishmentId` | `Guid?` | Nouveau : établissement concerné, absent pour un événement transverse au patient |
| `DataClassification` | `string` | Nouveau : `public`, `internal`, `personal`, `health` |

Règles : un événement `health` ne contient que des identifiants ; un consommateur qui traite un événement d'établissement positionne le contexte d'établissement avant d'écrire (RLS). Nouveaux événements du MVP : voir le [catalogue](../events/catalogue-evenements.md), section « Événements cibles de la plateforme ».

## 10. Intégrations externes

| Intégration | Port (Application) | Adaptateur (Infrastructure) | Résilience |
| --- | --- | --- | --- |
| Agrégateur de paiement | `IPaymentProvider` : `InitiateAsync`, `GetStatusAsync`, `RefundAsync`, `GetRefundStatusAsync` (un remboursement aboutit plus tard, itération 17), `VerifyWebhook` | Un adaptateur par agrégateur ; simulateur pour le développement et les tests | Délai 10 s, retry idempotent sur `GetStatusAsync`, **interrogation de rattrapage** des transactions `pending` toutes les 2 minutes pendant 30 minutes, puis toutes les heures pendant 24 heures ; notification signée HMAC-SHA256 avec horodatage (5 minutes) ; simulateur refusé en Production |
| Agrégateur SMS | `ISmsSender` | Adaptateur HTTP ; simulateur qui écrit dans un journal | File dédiée, retry à paliers, bascule possible vers un second agrégateur |
| E-mail | `IEmailSender` | SMTP (relais) | Retry |
| Stockage objet | `IDocumentStore` | Client S3 (MinIO) | – |
| Vidéo (phase 2) | `IVideoRoomProvider` | SDK serveur LiveKit | – |
| CNAM (plus tard) | `ICoverageVerifier` | À définir avec la CNAM | Repli : couverture déclarative |

Les **webhooks entrants** passent par la Gateway sur une route dédiée sans jeton utilisateur, avec vérification de signature, filtrage par adresse IP de l'agrégateur si disponible, puis vérification du statut par un appel serveur à serveur avant toute transition.

## 11. Synchronisation mobile et conflits

| Donnée | Stratégie | Conflit |
| --- | --- | --- |
| Rendez-vous, reçus, fiches favorites | Cache en lecture, rafraîchi à l'ouverture et par notification | Le serveur fait foi |
| Préférences, favoris | Écriture différée (file locale) | Dernier écrivain gagne, horodatage serveur |
| Notes de l'app Pro en mode dégradé (phase 2) | Écriture différée avec `version` | Rejet `409` et fusion manuelle proposée |
| Réservation, annulation, paiement | **Jamais différés** | Sans réseau : action refusée avec message explicite |

Toute écriture porte un en-tête `Idempotency-Key` (UUID généré par le client) ; une reprise après coupure renvoie la même réponse sans double effet.

## 12. Défense en profondeur

| Couche | Contrôle |
| --- | --- |
| Bord | TLS, limitation de débit par adresse IP et par utilisateur (OTP : 5 envois par heure et par numéro), taille des requêtes bornée, en-têtes de sécurité |
| Identité | Deux realms, MFA pour les privilèges, révocation des appareils, détection des connexions anormales (Keycloak) |
| Gateway | Validation du jeton et de l'établissement actif |
| Service | Politique d'endpoint (RBAC), contrôle ABAC dans le handler (relation de soin, délégation), validation FluentValidation |
| Données | RLS PostgreSQL, chiffrement des colonnes de santé, rôle applicatif non propriétaire |
| Réseau du cluster | NetworkPolicies Kubernetes : chaque service ne joint que sa base, RabbitMQ et ses dépendances déclarées |
| Supervision | Journal d'accès aux données de santé, alertes sur les accès inhabituels (volume, horaire) |
| Chaîne logicielle | Existant : actions épinglées, Semgrep, gitleaks, Trivy, audit des dépendances, SBOM |

## 13. Infrastructure et CI/CD

```mermaid
flowchart LR
  subgraph k3s[Cluster k3s, 3 nœuds, hébergeur ivoirien]
    ING[Ingress TLS] --> GW[Gateway]
    GW --> SVC[Services]
    SVC --> PGP[(PostgreSQL primaire)]
    PGP --> PGR[(Réplique)]
    SVC --> MQ[RabbitMQ]
    SVC --> RD[Redis]
    SVC --> MIN[(MinIO)]
    SVC --> BAO[OpenBao]
    KC[Keycloak] --> PGP
    OT[Collecteur OTel] --> PRO[Prometheus, Loki, Tempo, Grafana]
  end
  BK[(Sauvegardes chiffrées<br/>second site dans le pays)]
  PGP -. WAL et sauvegardes .-> BK
  MIN -. réplication .-> BK
```

| Sujet | Choix |
| --- | --- |
| Environnements | `dev` (local, Docker Compose existant), `recette` (cluster k3s réduit), `production`. **Itération 13 (D13)** : la recette est un cluster k3s **à un nœud, local** (repli prévu, aucun hébergeur choisi), PostgreSQL en `StatefulSet` (CloudNativePG à l'itération 20), Ingress Traefik avec TLS, simulateurs actifs (SMS dans Mailpit), realms sans utilisateurs ni client de développement |
| Manifestes | Kustomize par environnement dans `deploy/k8s/` (`base/`, `overlays/recette/`, créé à l'itération 13, D14) ; secrets injectés depuis OpenBao (itération 19) ; en recette, `Secret` Kubernetes créés par un script depuis un fichier local non versionné |
| PostgreSQL dans le cluster | Opérateur CloudNativePG (Apache-2.0) : primaire, réplique, sauvegardes continues (WAL) vers MinIO du second site |
| CI | Existant (`ci.yml`, `code-security.yml`, `images.yml`, `release.yml`) ; ajout des jobs : Angular workspace (3 apps), MAUI Android (Ubuntu), MAUI iOS (macOS, H8), authenticator Keycloak (Maven), tests de contrat OpenAPI |
| CD | Déploiement en recette à chaque fusion sur `develop` ; production sur tag `vX.Y.Z` après validation ; migrations exécutées par un Job Kubernetes avant le déploiement des services. **Itération 13 (D14)** : modèle par tirage avec **Flux CD** (Apache-2.0) : images référencées par digest, mise à jour des digests de l'overlay de recette sur une branche dédiée `deploy/recette` (jamais sur `develop`), aucun accès entrant au cluster depuis GitHub ; job CI `k8s` (`kustomize build`, `kubeconform`) et smoke test après déploiement |
| Mobile | Builds signés par la CI, publication manuelle sur les stores au MVP |

## 14. Observabilité, engagements, alertes

| Signal | Source | Alerte (exemples) |
| --- | --- | --- |
| Disponibilité des parcours | Sondes synthétiques (recherche, réservation simulée) | < 99,5 % sur 1 h glissante |
| Latence | Traces OTel | p95 > 800 ms sur 10 min (recherche, réservation) |
| Paiements | Métriques Payment | taux d'échec > 10 % sur 15 min ; transaction `pending` > 30 min |
| SMS et OTP | Métriques Notification et Keycloak | taux d'échec d'envoi > 5 % ; délai de livraison > 2 min |
| Messagerie | RabbitMQ | DLQ non vide ; file > 1 000 messages |
| Sécurité | Journal d'accès, Keycloak | accès de santé hors horaires ou en volume anormal ; pics d'échecs d'OTP |

Tableaux de bord : un par parcours (recherche, réservation, paiement, notification) et un technique par service. Engagements : disponibilité 99,5 %, RPO 15 min, RTO 4 h (architecture générale § 15).

## 15. Risques identifiés

| Risque | Impact | Probabilité | Mitigation |
| --- | --- | --- | --- |
| Fuite de données entre établissements | Critique | Moyenne | Double filtre (EF Core et RLS), tests croisés obligatoires, rôle applicatif non propriétaire |
| Retard des contrats (agrégateurs, hébergeur) | Élevé (calendrier) | Élevée | Démarches lancées dès le cadrage ; simulateurs pour développer sans contrat |
| Confirmation de paiement erronée | Élevé | Moyenne | Webhook signé + vérification serveur + rattrapage ; journal immuable |
| Double réservation d'un créneau | Élevé | Moyenne | Contrainte d'exclusion PostgreSQL, statut `held` à durée limitée |
| Indisponibilité de l'agrégateur SMS (OTP impossible) | Élevé | Moyenne | Second agrégateur en secours ; connexion biométrique par appareil de confiance |
| Maintien du SPI Java de Keycloak par une équipe .NET | Moyen | Moyenne | Code minimal, tests automatisés, montée de version de Keycloak testée en CI |
| Exploitation de k3s et de ses composants (CloudNativePG, OpenBao, MinIO) | Élevé | Moyenne | Runbooks, recette d'exploitation avant la production, contrat d'infogérance à étudier |
| Performance des apps MAUI sur Android d'entrée de gamme | Moyen | Moyenne | Mesure sur un appareil réel dès la première itération mobile ; budget de démarrage et de taille |
| Évolution réglementaire (télémédecine, données de santé) | Moyen | Moyenne | Fonctionnalités désactivables par paramètre ; avis juridique avant chaque phase |
