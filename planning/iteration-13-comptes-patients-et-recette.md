# Iteration 13 - Comptes patients et environnement de recette

**Goal:** Une patiente termine son inscription (profil, âge minimal, consentements initiaux), complète son identité et sa couverture déclarative, ajoute ses proches, gère ses consentements et peut demander la suppression de son compte ; elle retrouve son compte après un changement de téléphone ou, si elle a perdu son numéro, grâce au support, qui la retrouve aussi par téléphone dans le back-office ; la plateforme tourne sur un **environnement de recette k3s** déployé automatiquement à chaque fusion sur `develop`.
**Architecture:** Extension du service **Patient** (profil, couvertures, proches, demande de suppression, support) et de **Compliance** (consentements, projection des délégations) selon le [DAT](../docs/cadrage/HEALTHY-Architecture-Technique.md) § 3, 5, 7, 10 et 13 ; Patient tient le claim `patient_id` du realm `patients` (même mécanisme que Staff à l'itération 12, D7) ; **Notification** envoie ses premiers SMS par le port `ISmsSender` ; `IGuardianshipReader` reçoit sa première implémentation réelle. Manifestes Kustomize `deploy/k8s/` et déploiement continu vers un cluster k3s réduit (DAT § 13).
**Tech Stack:** .NET 10, ASP.NET Core, EF Core + Npgsql, FluentValidation, RabbitMQ (outbox), PostgreSQL 19 + PostGIS, Keycloak 25.0 (API d'administration, authenticator OTP SMS en Java 21), Mailpit, xUnit, Shouldly, Moq, Testcontainers ; Angular 22.3, Angular Material, Vitest ; .NET MAUI 10 (Android, iOS par la CI) ; k3s, Kustomize, Flux CD (D14) ; GitHub Actions.
**Reference executable:** `Healthy.Patient/`, `Healthy.Compliance/`, `Healthy.Notification/`, `Healthy.Shared/`, `Healthy.Gateway/`, `Healthy.Keycloak/`, `Healthy.Web/projects/{shared,patient-web,backoffice}/`, `Healthy.Mobile/`, `Healthy.E2E/`, `docker/`, `docker-compose*.yml`, `deploy/k8s/` (nouveau), `.github/workflows/` ; contrats : [`openapi.yaml`](../docs/api-reference/openapi.yaml) (tags Patients, Conformité, Administration) ; [catalogue](../docs/events/catalogue-evenements.md) § 6 ; [spécifications « Comptes »](../docs/cadrage/HEALTHY-Specifications-Fonctionnelles-Comptes.md) (US-001 c4, US-003 à US-006, US-016, US-018 ; RG-001 à RG-009, RG-019, RG-080 ; § 5 écrans) ; [chapeau](../docs/cadrage/HEALTHY-Specifications-Fonctionnelles.md) § 6 (stratégie et environnements de recette) ; [sécurité](../docs/cadrage/HEALTHY-Securite.md) § 4 (POL-120, POL-193, `self-or-guardian`) et § 8 (audit) ; [guide de conception](../docs/cadrage/HEALTHY-Guide-Conception-Technique.md) A.1 à A.12, B.2, C, D.2, D.3.

## Analyse de l'itération 12 et de l'existant

- **Itération 12 close le 11/12/2026**, recette OK sans réserve : services Directory et Compliance, extension de Staff, synchronisation Keycloak par un client d'administration confidentiel (`healthy-staff-admin`) qui recalcule l'attribut complet depuis la base sur ses propres événements (modèle repris ici, D6), e-mails par Notification seule (`IEmailSender`, Mailpit), journal d'audit `admin_audit_log` alimenté par les événements `*.admin-action-recorded`, écran Support du back-office (comptes professionnels). Les leçons de la recette (21 anomalies d'ergonomie : formulaires à la demande, messages visibles, fil d'Ariane, libellés traduits, présentation des écrans) s'appliquent dès la conception des écrans patients (D11).
- **Patient existant** : agrégat hérité `Patient` (nom, prénom, date de naissance, e-mail, téléphone libre, `PatientNumber`), routes `/api/patients` figées (`legacy-endpoints.txt`, `legacy-policies.txt`), événements hérités `patient.created` et `patient.updated` consommés par MedicalRecords et Notification. **Aucune route de la plateforme n'est servie par Patient.** Le DAT § 7 prévoit la table `patients` **étendue** (`phone_e164` unique, `gender`, `address`, `commune_id`, `keycloak_user_id`, `status`) et les tables `dependencies` et `coverages`.
- **Identité** : le realm `patients` crée le compte Keycloak à la vérification de l'OTP (itération 11) ; le mapper du claim `patient_id` existe, mais l'attribut n'est **jamais alimenté** ; `IGuardianshipReader` n'a que l'implémentation vide `NoGuardianshipReader` (D9 de l'itération 11). Le fournisseur OTP n'a que l'adaptateur `simulator`.
- **Notification** : e-mails seulement ; aucun port SMS (`ISmsSender`, DAT § 10) ni journal d'envoi des SMS.
- **Clients** : `patient-web` n'a que l'accueil et la connexion ; l'application MAUI Patient n'a que la page Compte (connexion, biométrie). `patient-web` et `pro-portal` ne sont pas conteneurisés.
- **Infrastructure** : pile Docker Compose locale seulement ; **aucun manifeste Kubernetes** (`deploy/k8s/` à créer, DAT § 13) ; `images.yml` publie déjà sur GHCR à chaque poussée sur `develop` (tags `sha-<court>` et `develop`), après scan Trivy.
- **Écarts du contrat** relevés à la préparation (corrigés en Task 3 avant tout code, D2) : `PatientProfile` sans adresse, commune, e-mail, contact d'urgence, ni indicateur de complétude (RG-005), ni mention « non vérifiée » des couvertures (RG-006), ni demande de suppression en cours ; aucune route pour modifier ou retirer un proche, ni pour ajouter un second responsable (RG-004) ; `listMyConsents` sans paramètre pour les consentements d'un proche (`self-or-guardian`) ; `ConsentInput.kind` sans les conditions d'utilisation (RG-009) ; aucune fiche administrative pour le support ; `PatientSummary` sans statut ; **clé `'403'` en double** dans `supportChangePatientPhone` ; événements nécessaires absents du catalogue (profil modifié v2, proche retiré, numéro changé, suppression demandée, annulée, effective, action administrative de Patient).
- **Reprises de l'itération 11** (dues au plus tard à cette recette) : **REV-11-008** (jeton d'accès mobile jamais renouvelé : à corriger avec les premiers écrans métier mobiles), **REV-11-011** (limite d'envois d'OTP par numéro seulement : borne par adresse IP et plafond global avant tout adaptateur SMS réel), **CT-11-017** (compilation iOS par `mobile-ios.yml`) et la **mesure de démarrage sur appareil réel** (réserve). Reprise de l'itération 12 : **US-016 pour les comptes patients**.

## Objectif

Livrer la gestion complète du compte patient (US-001 c4, US-003 à US-006, US-016 patients, US-018) sur le web patient, l'application Patient et le back-office, avec Patient, Compliance et Notification ; lever les réserves de l'itération 11 ; mettre en service l'environnement de recette k3s et son déploiement continu, sur lequel la recette de cette itération est jouée.

## Périmètre

**Inclus :** US-001 critère 4 (âge minimal) et fin de l'inscription (profil, consentements initiaux, `patient.registered`, claim `patient_id`) ; US-003 ; US-004 (critères 2 et 3 ; critère 1 jusqu'à l'API, D1) ; US-005 (retrait et rétablissement ; effet sur la réservation jusqu'à l'API, D1) ; US-006 (critère 1 ; critère 2 à l'itération 16, D1) ; US-016 pour les comptes patients (sans les rendez-vous, D1) ; US-018 ; consentements dans Compliance ; délégations (`IGuardianshipReader`, D5) ; SMS par Notification (D8) ; écrans `patient-web`, application Patient, back-office (Support) ; REV-11-008, REV-11-011, CT-11-017, mesure sur appareil réel ; environnement de recette k3s, conteneurisation des applications web, déploiement continu (D13 à D15).

**Exclus :** réservation et ses contrôles (profil complet, consentement, choix du proche : itération 16, sur les données livrées ici) ; rendez-vous du support et proposition d'annuler les rendez-vous futurs avant suppression (itération 16) ; rattachement d'un patient non réclamé (RG-008 : avec la création des patients par le secrétariat, itération 16, D7) ; favoris (itération 14) ; journal d'accès aux données de santé `getMyAccessLog` (version 2, avec MedicalRecords) ; préférences de notification (itération 16) ; textes légaux paramétrables (US-083, itération 19 : versions en configuration ici, D4) ; adaptateur HTTP de l'agrégateur SMS (contrat inconnu, point ouvert 3) ; OpenBao, cluster de production, CloudNativePG, supervision complète (itérations 19 et 20) ; migration des routes héritées `/api/patients`.

### Choix de cadrage

| N° | Décision | Justification |
| --- | --- | --- |
| D1 | **Découpage des US** (même principe que D1 de l'itération 12 : une US n'est recettée que lorsqu'un écran ou une route l'observe) : livrés et recettés ici US-001 c4, US-003 c2, US-004 c2 et c3, US-005 (retrait visible, statut exposé), US-006 c1, US-016 (identité, téléphone masqué, statut), US-018 c1 à c3. **Livrés jusqu'à l'API, vérifiés à l'itération 16** : US-003 c1 (profil incomplet à la réservation : indicateur `missingFields` livré ici), US-004 c1 (choix du proche à la réservation), US-005 c1 (réservation conditionnée au consentement : statut et événements livrés ici), US-006 c2 (rendez-vous futurs avant suppression), US-016 (rendez-vous sans motif). La matrice porte ces renvois. | Les rendez-vous n'existent qu'à l'itération 16 ; les données et événements livrés ici en sont le contrat. |
| D2 | **Contrat d'abord (Task 3)**, corrections de `openapi.yaml` : `PatientProfile` + `address`, `communeCode`, `email`, `emergencyContact`, `status` (`active`, `deletion_pending`), `deletionEffectiveAt`, `missingFields` (RG-005 : liste des champs manquants pour réserver), `relationship` et `legalRepresentative` (quand le profil est lu comme proche) ; `Coverage` + `verified` (toujours `false` au MVP, RG-006) ; `updateDependent` (`PUT /api/v1/patients/me/dependents/{dependentId}`) et `removeDependent` (`DELETE …/{dependentId}`, refusé si cela laisse un mineur sans représentant légal) ; `addDependentGuardian` (`POST …/{dependentId}/guardians`, D3) ; `listMyConsents` + paramètre `patientId` (proche ; défaut : soi) ; `ConsentInput.kind` + `terms_of_use` et `data_processing` (RG-009 ; les valeurs existantes restent pour la version 2) ; `getConsentRequirements` (`GET /api/v1/consents/requirements`, anonyme, POL-100 : textes et versions en vigueur) ; `supportGetAccount` (`GET /api/v1/support/accounts/{patientId}`, POL-193, schéma `SupportPatientAccount` : identité, téléphone masqué sauf les 2 derniers chiffres, statut, proches sans détail, date d'inscription ; aucun rendez-vous avant l'itération 16) ; `PatientSummary` + `status` ; `supportSearchAccounts` : paramètre `email` retiré (un compte patient n'a pas d'e-mail obligatoire ; recherche par téléphone E.164 exact, RG-019) ; doublon `'403'` de `supportChangePatientPhone` supprimé, `409` ajouté (numéro déjà utilisé, US-018 c3). Codes d'erreur : `patient.underage`, `patient.phone_already_used`, `patient.guardian_limit_reached`, `patient.last_legal_representative`, `patient.deletion_blocked_by_dependent`, `patient.deletion_already_requested`, `compliance.consent_requires_legal_representative`, `compliance.unknown_consent_version`. Catalogue § 6 : D6, D8, D9, D10, fiches (§ 4) de chaque événement publié ici. | Règle « contrat d'abord » (`CLAUDE.md`) ; chaque ajout répond à un critère d'acceptation ou à un écran du § 5. |
| D3 | **Second responsable d'un proche (RG-004)** (point ouvert 1, tranché le 11/12/2026 selon la recommandation) : le représentant légal d'un proche ajoute un second responsable en saisissant **le numéro de téléphone d'un compte patient existant** et la nature de sa responsabilité (représentant légal ou aidant) ; refus si le proche a déjà 2 responsables (`patient.guardian_limit_reached`, US-004 c2) ou si le numéro ne correspond à aucun compte (`404`, sans dire si le numéro existe : réponse identique). `addDependent` crée toujours une **nouvelle** personne à charge (aucun rapprochement par nom et date de naissance). | Un rapprochement par identité révélerait l'existence d'un mineur à un tiers. Alternative : invitation par lien ou code (plus sûre, mais un parcours de plus à réaliser et à recetter). |
| D4 | **Consentements dans Compliance** : table `consents` (`patient_id`, `kind`, `version`, `granted_at`, `granted_by_patient_id`, `revoked_at`), sous RLS par `app.patient_id` (DAT § 3) ; versions en vigueur des textes dans la configuration de Compliance (`Consents:CurrentVersions`, textes servis par `getConsentRequirements`) en attendant US-083 (itération 19) ; un consentement est accordé pour une version précise, toute autre version est refusée (`compliance.unknown_consent_version`). **Inscription (RG-009)** : `patient-web` et l'application affichent les textes puis appellent `grantConsent` (`terms_of_use`, `data_processing`) juste après le profil ; sans ces deux consentements, le patient ne peut que rechercher (indicateur `consentsComplete` exposé par `listMyConsents`, contrôle à la réservation à l'itération 16). Proche : seul un **représentant légal** accorde ou retire (`compliance.consent_requires_legal_representative`, US-004 c3) ; un aidant lit. Événements `compliance.consent-granted` et `compliance.consent-revoked` (identifiants, `Kind`, `Version`). | DAT § 7 (`consents` dans Compliance) ; le catalogue prévoyait que Compliance reçoive `patient.registered` pour des « consentements initiaux » : remplacé par l'appel explicite du client (un consentement doit être un acte du patient), correction du catalogue. |
| D5 | **Délégations (`IGuardianshipReader`)** : le port est étendu de `IsLegalRepresentativeAsync(guardianPatientId, patientId)` ; Patient l'implémente sur sa table `dependencies` ; Compliance (et plus tard Appointment et Payment) tient une **projection `guardianships`** alimentée par `patient.dependent-added`, `patient.dependent-guardian-added`, `patient.dependent-updated` et `patient.dependent-removed` ; l'implémentation EF générique de la projection et de son consommateur est placée dans `Healthy.Shared.Infrastructure` (une table par service, migration dans chaque service), avec un test d'intégration partagé. `NoGuardianshipReader` reste l'implémentation par défaut des services sans projection. | DAT P2 (aucune lecture de la base d'un autre service) ; les itérations 16 et 17 réutilisent la projection sans la recoder. Alternative écartée : claim `dependents` dans le jeton (taille du jeton, latence de mise à jour jusqu'au rafraîchissement). |
| D6 | **Extension de Patient** (point ouvert 2, tranché le 11/12/2026 selon la recommandation) : la table `patients` héritée est **étendue** (DAT § 7 : `phone_e164` unique parmi les comptes actifs, filtré sur `keycloak_user_id` non nul et `status` actif, `gender`, `address`, `commune_code`, `email`, `emergency_contact`, `keycloak_user_id` unique, `status`, `deletion_requested_at`, `deletion_effective_at`), plus `coverages`, `dependencies` et `deletion_requests` ; **les routes et événements hérités ne changent pas** (colonnes nouvelles facultatives). `updateMyPatientProfile` crée le patient au premier appel (clé : `sub` du jeton ; téléphone repris du compte Keycloak, jamais du corps de la requête : le changement de numéro passe par l'OTP ou le support) et publie `patient.registered` ; RG-003 (`patient.underage` en dessous de 18 ans, message invitant un adulte à ajouter la personne comme proche, US-001 c4) ; RG-005 (`missingFields`) ; RG-006 (couvertures déclaratives, `verified = false`). Tables transverses au patient (sans `establishment_id`) : RLS par `app.patient_id` pour les routes `self`, rôle de support passant par une vue en lecture seule (D9). **Claim `patient_id`** : port `IPatientIdentityAdmin` (`SetPatientIdAsync`, `ChangePhoneAsync`, `LogoutAllSessionsAsync`, `DeleteUserAsync`), adaptateur sur l'API d'administration avec un client confidentiel **`healthy-patient-admin`** du realm `patients` (`HEALTHY_KC_PATIENT_ADMIN_SECRET`), simulateur pour les tests ; déclenché par la consommation de ses propres événements (file `patient.identity-sync`, rejouable depuis la DLQ) ; les clients forcent le rafraîchissement du jeton après la création du profil (attente bornée à 30 s, comme D7 de l'itération 12). | Une seule identité patient (les rendez-vous, factures et dossiers médicaux référencent `patients.id`), contrairement aux professionnels (itération 12, D6 : nouvelle table). Alternative : nouvelle table `patient_accounts` liée à `patients` (isole l'héritage, mais deux identifiants à réconcilier dans chaque service). |
| D7 | **RG-008 (patient non réclamé)** : reporté à l'itération qui crée les patients sans compte (secrétariat, parcours 3.3, itération 16) ; ici, l'unicité du téléphone ne porte que sur les comptes actifs, ce qui laisse la place au rattachement. | Aucun patient non réclamé ne peut exister avant l'itération 16 (les patients hérités sont des données de test). |
| D8 | **SMS par Notification** : port `ISmsSender` dans Notification.Application, **simulateur** qui dépose chaque SMS dans **Mailpit** (destinataire `<numéro>@sms.seneya.local`, objet « SMS », texte brut) en développement et en recette, lisible par l'API de Mailpit dans les tests E2E ; **pas d'adaptateur HTTP à cette itération** (point ouvert 3 : contrat de l'agrégateur inconnu au 11/12/2026, report consigné en limite) ; journal d'envoi `sms_log` (numéro masqué, gabarit, statut, sans contenu) ; texte en ASCII de 160 caractères au plus (gabarits versionnés, `fr`). Le téléphone parvient à Notification par une projection `patient_contacts` alimentée par `patient.registered` et `patient.phone-changed`, **événements classés `personal` consommés par Notification seule** : la règle 6.3 du catalogue est précisée comme pour les e-mails des professionnels (D8 de l'itération 12). SMS livrés : changement de numéro (ancien et nouveau numéro, RG-080), suppression demandée (date d'effet, moyen d'annuler), suppression effective (envoyé avant la purge du contact). Aucun SMS de bienvenue (coût, aucune exigence). | DAT § 10 ; un seul émetteur de messages ; Mailpit évite un simulateur de plus et une route de développement hors contrat. |
| D9 | **Support (US-016, US-018)** : `supportSearchAccounts` (téléphone E.164 exact, aucun résultat partiel), `supportGetAccount` et `supportChangePatientPhone` (POL-193) lisent par une vue en lecture seule `support_patient_accounts` (identité, téléphone, statut ; aucune couverture ni proche nominatif) ; chaque consultation et chaque changement publient `patient.admin-action-recorded` (`support-view`, `support-change-phone` avec le texte `identityCheck` en motif), ajoutés au journal d'audit par Compliance (D14 de l'itération 12). Changement de numéro : refus si le nouveau numéro est celui d'un autre compte actif (`409`, US-018 c3) ; mise à jour de Patient et du compte Keycloak (nom d'utilisateur et attribut de téléphone), **révocation de toutes les sessions** du compte, `patient.phone-changed`, SMS aux deux numéros (D8). | RG-019, RG-080 ; même modèle que la recherche des professionnels de l'itération 12. |
| D10 | **Suppression de compte (US-006, RG-007)** : `requestAccountDeletion` refusée si le patient est le seul représentant légal d'un proche (`patient.deletion_blocked_by_dependent`) ; elle fixe `deletion_effective_at` = +30 jours, publie `patient.deletion-requested` et **révoque toutes les sessions** du compte : toute requête authentifiée ultérieure du patient est donc une reconnexion par OTP, et la première requête vers Patient **annule la demande** (`patient.deletion-cancelled`), ce que l'écran affiche (bandeau « suppression annulée » : PatientProfile.deletionCancelledAt, date de la dernière annulation, nulle si aucune, que le client montre s'il ne l'a pas encore montrée pour cette date ; décision du point d'arrêt 2). À l'échéance, une tâche de fond de Patient (instances multiples : `FOR UPDATE SKIP LOCKED`, exécution horaire, horloge injectée) **anonymise** les données administratives (nom, prénom, téléphone, e-mail, adresse, contact d'urgence ; date de naissance réduite à l'année ; couvertures supprimées ; délégations retirées, proches sans autre responsable anonymisés de même), supprime le compte Keycloak et publie `patient.account-deleted` (identifiant seul) : Notification envoie le SMS de confirmation puis purge le contact ; Compliance conserve les consentements (preuve) ; factures et paiements conservés (RG-007). | RG-007 (« annulables par une reconnexion ») ; la révocation des sessions rend la reconnexion observable sans événement de connexion de Keycloak. Alternative : écouteur d'événements Keycloak (SPI Java de plus, à tester et exploiter). |
| D11 | **Écrans patients** (`patient-web` et application Patient, spécifications § 5) : **Profil** (identité, adresse, commune du référentiel de Directory, contact d'urgence ; bandeau « profil incomplet » listant `missingFields`), **Couverture** (CMU ou assurance, mention « non vérifiée »), **Proches** (liste avec la relation, ajout, modification, retrait, second responsable), **Consentements** (liste, date, version, retrait et rétablissement ; lecture seule pour un aidant), **Supprimer mon compte** (confirmation explicite, date d'effet, refus motivé). Fin d'inscription : profil puis consentements (textes de `getConsentRequirements`) avant l'accès au reste. Règles issues de la recette de l'itération 12 appliquées d'emblée : formulaires affichés à la demande, messages de succès et d'erreur visibles sans défilement, champs obligatoires signalés, libellés et codes d'erreur traduits (`fr`, `en`), fil d'Ariane web, rôles de la charte uniquement ; mobile : mêmes écrans en XAML (`Hy…`), gros caractères et lisibilité en plein soleil (chapeau § 6). | Spécifications § 5 ; guide B.2 et C ; leçons RCT-12-03 à 05, 12 à 16. |
| D12 | **Reprises de l'itération 11** : **REV-11-008** : `DelegatingHandler` de Core qui rafraîchit le jeton avant expiration ou, sur `401`, une seule fois puis rejoue la requête (test `BearerTokenHandlerTests.Given_ExpiredAccessToken_When_Sending_Then_RefreshedOnceAndRetried`), indispensable aux premiers écrans métier mobiles. **REV-11-011** : dans l'authenticator, limite d'envois par adresse IP (`X-Forwarded-For` de confiance seulement) et **plafond global horaire** configurables, refus avec le message existant de RG-002 ; tests JUnit et d'intégration ; obligatoire avant tout adaptateur SMS réel. **CT-11-017** : `mobile-ios.yml` déclenché manuellement sur la branche ; un échec est une anomalie de l'itération 11 à corriger ici. **Mesure de démarrage sur appareil réel** : `measure-android.ps1` sur l'appareil fourni par l'utilisateur, à la recette. | Engagements de la note de l'itération 11 (« Limites restantes », point 0). |
| D13 | **Environnement de recette** (point ouvert 4, tranché le 11/12/2026 : k3s local, lot conservé dans l'itération) : **cluster k3s réduit à un nœud** (DAT § 13 : « recette, cluster k3s réduit »), **local** (repli prévu au découpage, aucun hébergeur choisi) sur une machine virtuelle ou sous WSL du poste, joignable du réseau local seulement ; le passage chez l'hébergeur se fera sans changer les manifestes (overlay dédié). Composants : PostgreSQL (même image PostGIS que la pile locale, `StatefulSet` à un réplica, volume local ; CloudNativePG reporté à l'itération 20, écart consigné), RabbitMQ, Redis, Keycloak (image du dépôt, realms de recette sans utilisateurs de développement ni client `healthy-e2e`), MinIO, Mailpit (boîte des e-mails et des SMS simulés), services, Gateway, `backoffice`, `patient-web`, `pro-portal` ; **Ingress Traefik de k3s** avec TLS (certificat auto-signé d'une autorité de recette, ou Let's Encrypt si un nom public existe) ; migrations par un **Job Kubernetes** avant le déploiement des services (DAT § 13). Secrets : `Secret` Kubernetes créés par un script à partir d'un fichier local non versionné (OpenBao à l'itération 19) ; jeux de données fictifs (chapeau § 6 : numéros `+225 07 00 00 00 xx`). | DAT § 13 et chapeau § 6 ; un nœud suffit à la recette fonctionnelle, la haute disponibilité se prouve à l'itération 20. |
| D14 | **Déploiement continu** : manifestes **Kustomize** (`deploy/k8s/base/`, `deploy/k8s/overlays/recette/`), images référencées **par digest** ; **Flux CD** (Apache-2.0) installé dans le cluster, qui **tire** le dépôt et les images GHCR (aucun accès entrant au cluster depuis GitHub) ; à chaque publication d'images sur `develop` (`images.yml`), l'automatisation d'images de Flux met à jour les digests de l'overlay de recette sur une **branche dédiée `deploy/recette`** (jamais sur `develop`), puis Flux applique. Validation en CI : job `k8s` (`kustomize build` des overlays et validation des schémas par `kubeconform`, binaire à somme vérifiée) ; smoke test après déploiement (`deploy/scripts/smoke-recette.sh` : santé de la Gateway et de chaque service, découverte OIDC des deux realms, page des trois applications web). | DAT § 13 (« déploiement en recette à chaque fusion sur `develop` ») ; un modèle par tirage fonctionne aussi bien chez un hébergeur que pour un cluster local non exposé. Alternatives : exécuteur GitHub auto-hébergé dans le cluster (accès sortant seulement, mais un exécutable de CI avec des droits sur le cluster) ; `kubectl apply` depuis GitHub Actions (exige un cluster exposé). |
| D15 | **Conteneurisation des applications web** : images `patient-web` et `pro-portal` (nginx non root, configuration d'exécution injectée au démarrage : URL de la Gateway, autorités Keycloak), comme `backoffice` ; ajout à `images.yml` et à `docker-compose.full.yml`. | Limite restante de l'itération 12 ; préalable à D13. |
| D16 | **Pile et CI** : realm `patients` (client `healthy-patient-admin`, D6), variables `HEALTHY_KC_PATIENT_ADMIN_SECRET`, configuration SMS (D8) ; projets d'intégration nouveaux ou étendus ajoutés au job `integration` dans cette itération (règle de `CLAUDE.md`) ; `detect-changes.sh` (`deploy/`), job `k8s` (D14), `images.yml` (D15) ; seuils de couverture relevés (cliquet) ; suppression des événements hérités `patient.*` **non** faite (consommateurs hérités). | Règles de `CLAUDE.md` et du plan de travail. |
| D17 | **Traçabilité** : matrice complétée (US-001 c4, US-003 à US-006, US-016 patients, US-018 ; critères reportés avec l'itération de vérification, D1 ; reprises REV-11-008, REV-11-011, CT-11-017). | Adaptation P3. |

## Livrables

| Livrable | Chemin cible | Résultat attendu |
| --- | --- | --- |
| Note, recette, matrice | `docs/realisation/implementation-notes/iteration-13.md`, `docs/realisation/recette/iteration-13.md`, `docs/realisation/recette/matrice-tracabilite.md` | Trace, CT-13-001 à 026, D17 |
| Contrat | `docs/api-reference/openapi.yaml`, `docs/events/catalogue-evenements.md`, `docs/cadrage/HEALTHY-Securite.md` § 4, clients générés (Angular, Kiota) | D2, D4, D5, D8 à D10 ; fiches d'événements |
| Identité | `docker/keycloak/realm-patients.json` (client `healthy-patient-admin`), `Healthy.Keycloak/healthy-keycloak-sms-otp/` (REV-11-011) | D6, D12 |
| Patient | `Healthy.Patient/src/…` (extension de l'agrégat, couvertures, proches, suppression, support, synchronisation Keycloak, tâche de fond), tests (dont nouveau projet d'intégration si absent) | D3, D6, D7, D9, D10 |
| Compliance | `Healthy.Compliance/src/…` (consentements, projection des délégations, textes en vigueur) | D4, D5 |
| Shared | `IGuardianshipReader` étendu, projection générique des délégations, `CqrsConventions` si besoin | D5 |
| Notification | `Healthy.Notification/src/…` (`ISmsSender`, simulateur Mailpit, `sms_log`, `patient_contacts`, gabarits SMS) | D8 |
| Gateway | routes `/api/v1/patients`, `/api/v1/consents`, `/api/v1/support/accounts` ; tests | D16 |
| Web | `Healthy.Web/projects/patient-web/`, `backoffice/` (Support patients), `shared/` ; Dockerfiles `patient-web` et `pro-portal` | D11, D15 |
| Mobile | `Healthy.Mobile/src/Healthy.Mobile.{Core,UI,Patient}/` (écrans, `DelegatingHandler`) | D11, D12 |
| E2E | `Healthy.E2E/` (parcours compte patient, support) | CT-13-021 |
| Recette | `deploy/k8s/`, `deploy/scripts/`, `.github/workflows/` (job `k8s`) | D13, D14 |
| Documentation | `README.md`, `CLAUDE.md`, `docs/RUNBOOKS.md` (recette k3s, Flux, rejouer la synchronisation patient, tâche de suppression, SMS simulés), `docs/SECURITE.md`, `docs/CHAINE_CI_CD.md`, README de Patient, Compliance, Notification, écarts du DAT | Alignée sur le réalisé |

## Tâches principales

### Task 1: Initialiser la trace de réalisation de l'itération 13

**Files:**
- Create: `docs/realisation/implementation-notes/iteration-13.md`
- Modify: `docs/realisation/README.md` (section « Iteration 13 - Comptes patients et environnement de recette » : contrats ci-dessus ; statut), `docs/realisation/recette/matrice-tracabilite.md`

- [x] **Step 1:** créer la branche `iteration/13_comptes_patients` depuis `develop` à jour (après la fusion de l'itération 12) ; consigner la référence de base (`git rev-parse HEAD`).
- [x] **Step 2:** créer la note (décisions D1 à D17, réponses aux points ouverts, validations attendues, prérequis : Docker sous WSL, machine du cluster de recette selon D13, appareil Android réel pour D12).
- [x] **Step 3:** compléter la matrice (D17) : une ligne par critère d'US, critères reportés avec leur itération de vérification ; reprises de l'itération 11.

### Task 2: Rédiger le cahier de recette

**Files:** Create: `docs/realisation/recette/iteration-13.md`

- [x] **Step 1:** cas de test dérivés des critères d'acceptation ; prérequis de l'environnement de recette (URL, comptes de recette, lecture des SMS simulés dans Mailpit) ; pas-à-pas des cas manuels **joués sur l'environnement de recette k3s** (D13), sauf les volets mobiles (émulateur ou appareil réel) :

| CT | Objet | Couvre | Type |
| --- | --- | --- | --- |
| CT-13-001 | Fin d'inscription : profil créé au premier enregistrement, téléphone repris du compte, `patient.registered`, jeton suivant porteur de `patient_id` | US-001, D6 | Auto (API, intégration Keycloak, E2E) + Manuel |
| CT-13-002 | Date de naissance de moins de 18 ans refusée avec l'invitation à se faire ajouter comme proche | US-001 c4, RG-003 | Auto (Domain, API) + Manuel |
| CT-13-003 | Consentements initiaux : textes affichés, `terms_of_use` et `data_processing` accordés ; sans eux, seule la recherche est proposée ; version inconnue refusée | RG-009, D4 | Auto (API) + Manuel |
| CT-13-004 | Profil sans sexe : `missingFields` le signale, bandeau « profil incomplet » | US-003 c1 (partiel, D1), RG-005 | Auto (Domain, API, Vitest) + Manuel |
| CT-13-005 | Numéro CMU saisi : affiché avec la mention « non vérifiée » ; assurance avec assureur et échéance | US-003 c2, RG-006 | Auto (API, Vitest) + Manuel |
| CT-13-006 | Ajout d'un enfant comme représentant légal, d'un parent âgé comme aidant ; modification et retrait ; retrait refusé s'il laisse un mineur sans représentant légal | US-004, RG-003, RG-004 | Auto (Domain, API) + Manuel |
| CT-13-007 | Second responsable ajouté par numéro ; troisième refusé ; numéro inconnu : réponse indistinguable | US-004 c2, RG-004, D3 | Auto (Domain, API) + Manuel |
| CT-13-008 | Aidant : consentements du proche en lecture seule (modification refusée, `403` ou code dédié) ; représentant légal : modification permise | US-004 c3, RG-004, D5 | Auto (API Compliance, intégration de la projection) + Manuel |
| CT-13-009 | Retrait puis rétablissement du consentement au traitement des données ; statut et événements publiés | US-005, D4 | Auto (API, contrat d'événement) + Manuel |
| CT-13-010 | Demande de suppression : date d'effet à +30 jours, sessions fermées, SMS ; refus si seul représentant légal d'un proche | US-006, RG-007, D10 | Auto (Domain, API, intégration) + Manuel |
| CT-13-011 | Reconnexion pendant le délai : demande annulée, bandeau affiché | RG-007, D10 | Auto (intégration) + Manuel |
| CT-13-012 | Échéance atteinte (horloge avancée) : données anonymisées, compte Keycloak supprimé, SMS de confirmation, consentements conservés ; exécution unique avec deux instances | US-006 c1, RG-007, D10 | Auto (intégration) |
| CT-13-013 | Support : recherche par téléphone (identité, téléphone masqué sauf 2 chiffres, statut) ; aucun résultat ; consultation au journal d'audit ; refus sans `support` ni `platform_admin` | US-016 (patients), RG-019, POL-193 | Auto (API, intégration) + Manuel |
| CT-13-014 | Nouveau téléphone, même numéro : un OTP suffit, profil, proches et consentements retrouvés | US-018 c1 | Manuel (appareil ou second navigateur) |
| CT-13-015 | Numéro perdu : changement par le support, SMS aux deux numéros, anciennes sessions fermées, connexion avec le nouveau numéro, action au journal d'audit | US-018 c2, RG-080, D9 | Auto (intégration, E2E) + Manuel |
| CT-13-016 | Nouveau numéro déjà utilisé par un autre compte : refusé (`409`) | US-018 c3 | Auto (API) + Manuel |
| CT-13-017 | Matrice des politiques des nouvelles routes (soi, proche représentant légal, aidant, autre patient : `404`, professionnel, rôle de plateforme, anonyme) ; égalité `x-policy` | POL-120, POL-193, POL-100 | Auto (API, `ContractCoverageTests`) |
| CT-13-018 | Isolation : un patient ne lit ni n'écrit le profil, les proches ou les consentements d'un autre (RLS par `app.patient_id`, tests croisés entre deux patients) | P4, D6 | Auto (intégration) |
| CT-13-019 | Synchronisation Keycloak : `patient_id` posé, téléphone changé, sessions révoquées, compte supprimé ; rejeu depuis la DLQ sans effet de bord ; Keycloak indisponible : reprise puis DLQ | D6, D9, D10 | Auto (intégration Keycloak) |
| CT-13-020 | SMS : un SMS par événement de D8, au bon destinataire, aucun en double au rejeu, numéro masqué dans les journaux, gabarit sans donnée de santé | D8 | Auto (Notification, intégration) |
| CT-13-021 | Parcours de bout en bout sur la pile complète : inscription, profil, consentements, proche, retrait d'un consentement, demande de suppression puis annulation ; support : recherche et changement de numéro | US-001 à 006, 016, 018 | Auto (E2E) |
| CT-13-022 | Contrats d'événements : chaque événement publié ici conforme à sa fiche (champs, classification, règle 6.3 précisée) | Catalogue § 6 | Auto (tests de contrat) |
| CT-13-023 | Écrans `patient-web`, application Patient et Support du back-office lisibles et utilisables (états vides, erreurs traduites, `fr` et `en`, plein soleil et gros caractères sur mobile) | Spécifications § 5 | Manuel |
| CT-13-024 | Limites d'OTP : plafond par adresse IP et plafond global refusés avec le message de RG-002 | REV-11-011 | Auto (JUnit, intégration Keycloak) |
| CT-13-025 | Mobile : jeton expiré rafraîchi une fois et requête rejouée ; compilation iOS (`mobile-ios.yml`) ; mesure de démarrage sur appareil réel | REV-11-008, CT-11-017, réserve de l'itération 11 | Auto (Core, `mobile-ios.yml`) + Manuel (appareil) |
| CT-13-026 | Recette k3s : fusion sur `develop`, images publiées, digests mis à jour sur `deploy/recette`, Flux applique, Job de migrations, smoke test vert ; restauration après suppression d'un pod | D13, D14 | Manuel (constat) + Auto (smoke test) |

### Task 3: Mettre le contrat à jour (D2, D4, D5, D8 à D10)

**Files:**
- Modify: `docs/api-reference/openapi.yaml`, `docs/events/catalogue-evenements.md`, `docs/cadrage/HEALTHY-Securite.md` (§ 4 : nouvelles opérations dans POL-100, POL-120, POL-193), `docs/cadrage/HEALTHY-Architecture-Technique.md` (§ 7 : colonnes de D6, `consents.granted_by_patient_id`, `sms_log`, projections ; § 13 : D13 et D14)
- Regenerate: `Healthy.Web/projects/shared/api/src/generated/`, `Healthy.Mobile/src/Healthy.Mobile.Core/Api/Generated/`

- [x] **Step 1:** routes, schémas et codes d'erreur de D2 (avec `operationId`, `x-service`, `x-policy`, `x-abac`, `IdempotencyKey` sur `addDependent`, `addDependentGuardian`, `grantConsent`) ; doublon `'403'` retiré (un test de lecture stricte du YAML, sans clé en double, est ajouté au test de couverture de Patient).
- [x] **Step 2:** catalogue § 6 : `patient.registered` (+ `Phone`, classé `personal`, D8), `patient.profile-updated` (identifiants et champs modifiés, sans valeur), `patient.dependent-added` (+ `GuardianKind`), `patient.dependent-guardian-added`, `patient.dependent-updated`, `patient.dependent-removed`, `patient.phone-changed` (`OldPhone`, `NewPhone`, `personal`, Notification seule), `patient.deletion-requested`, `patient.deletion-cancelled`, `patient.account-deleted`, `patient.admin-action-recorded` ; `compliance.consent-granted` et `-revoked` (+ `GrantedByPatientId`) ; consommateurs (Compliance ne consomme plus `patient.registered`, D4) ; règle 6.3 précisée (téléphone d'un patient seulement dans `patient.registered` et `patient.phone-changed`, consommés par Notification seule) ; fiche § 4 de chaque événement, statut « Réalisé (itération 13) » posé à la Task 14.
- [x] **Step 3:** régénérer les deux clients ; `ContractCoverageTests` des services touchés verts.
- [x] **Step 4: Vérifier**
```
cd Healthy.Web && npm run generate:api && git status --porcelain projects/shared/api
npx ng build patient-web && npx ng build backoffice
pwsh Healthy.Mobile/scripts/generate-api.ps1
dotnet test Healthy.Patient/Healthy.Patient.slnx --filter "FullyQualifiedName~ContractCoverage"
dotnet test Healthy.Compliance/Healthy.Compliance.slnx --filter "FullyQualifiedName~ContractCoverage"
```
Expected: clients régénérés et compilés ; textes de consentement initiaux (`terms_of_use`, `data_processing`, version `2026-12`) **proposés par l'orchestrateur, à valider par l'utilisateur au point d'arrêt 1** (le texte juridique définitif reste à fournir par la MOA avant la production : limite consignée).

### Task 4: Identité et infrastructure locale (D6, D8, D12, D16)

**Files:**
- Modify: `docker/keycloak/realm-patients.json` (client `healthy-patient-admin`, rôles de service `view-users`, `manage-users`), `docker-compose*.yml`, `.env.example` si présent
- Modify: `Healthy.Keycloak/healthy-keycloak-sms-otp/src/main/…` (REV-11-011), tests JUnit et `…IT.java`

- [x] **Step 1:** tests rouges d'abord : le client `healthy-patient-admin` modifie un attribut, change le nom d'utilisateur, ferme les sessions et supprime un utilisateur du realm `patients`, et ne peut rien sur `professionals` ; plafond par adresse IP et plafond global (CT-13-024), `X-Forwarded-For` ignoré hors proxy de confiance.
- [x] **Step 2:** implémenter ; paramètres des plafonds dans la configuration du fournisseur (valeurs par défaut documentées).
- [x] **Step 3: Vérifier** (sous WSL)
```
cd Healthy.Keycloak/healthy-keycloak-sms-otp && ./mvnw -B clean verify
docker compose up -d && docker compose ps
```
Expected: vert.

### Task 5: Étendre Patient : profil, couvertures, proches (D3, D6, D7)

**Files:**
- Modify: `Healthy.Patient/src/…` (agrégat, entités `Coverage`, `Dependency`, commandes, requêtes, contrôleurs, migrations avec RLS et vue de support), `Healthy.Shared/src/…/Identity/IGuardianshipReader.cs` (D5), `CqrsConventions` si de nouvelles interfaces apparaissent
- Test: `Healthy.Patient/tests/…` (Domain, Application, Api, Architecture, Integration)

- [x] **Step 1:** tests rouges d'abord : création au premier appel (téléphone du jeton, `patient.registered`), RG-001, RG-003, RG-005 (`missingFields`), RG-006, RG-004 (2 responsables, représentant légal et aidant, dernier représentant légal d'un mineur), D3 (numéro inconnu indistinguable) ; politiques et `x-policy` des routes servies ; tests croisés entre deux patients ; contrats des événements `patient.*` ; routes héritées et leurs tests inchangés.
- [x] **Step 2:** implémenter ; `[Idempotent]` sur les créations qui déclarent `IdempotencyKey` ; implémentation de `IGuardianshipReader` par Patient.
- [x] **Step 3: Vérifier**
```
dotnet test Healthy.Patient/Healthy.Patient.slnx --filter "Category!=Integration"
dotnet test Healthy.Shared/Healthy.Shared.slnx --filter "Category!=Integration"
dotnet format Healthy.Patient/Healthy.Patient.slnx --verify-no-changes
```
Expected: vert.

### Task 6: Patient : synchronisation Keycloak, support, suppression (D6, D9, D10)

**Files:**
- Create: port `IPatientIdentityAdmin` (Patient.Application), adaptateur Keycloak et simulateur (Patient.Infrastructure), consommateur `patient.identity-sync`, tâche de fond de suppression
- Test: `Healthy.Patient/tests/Healthy.Patient.IntegrationTests/` (conteneur Keycloak de l'image du dépôt, realm `patients` importé)

- [x] **Step 1:** tests rouges d'abord : CT-13-019 (attribut, téléphone, sessions, suppression, rejeu, indisponibilité) ; support (vue, téléphone masqué, `409`, journal d'audit par `patient.admin-action-recorded`) ; suppression (refus de RG-007, sessions fermées, annulation à la première requête, anonymisation à l'échéance avec horloge injectée, exécution unique avec deux instances, proches sans autre responsable).
- [x] **Step 2:** implémenter ; secret du client par configuration (`Keycloak:Admin:ClientSecret`), jamais journalisé.
- [x] **Step 3: Vérifier** : `dotnet test Healthy.Patient/Healthy.Patient.slnx --filter "Category=Integration"` (WSL) ; vert ; projet ajouté au job `integration` s'il est nouveau.

### Task 7: Compliance : consentements et projection des délégations (D4, D5)

**Files:**
- Modify: `Healthy.Compliance/src/…` (agrégat `Consent`, routes `listMyConsents`, `grantConsent`, `revokeConsent`, `getConsentRequirements`, migrations avec RLS), `Healthy.Shared/src/Healthy.Shared.Infrastructure/…` (projection générique des délégations et son consommateur)
- Test: `Healthy.Compliance/tests/…`, `Healthy.Shared/tests/…` (intégration de la projection)

- [x] **Step 1:** tests rouges d'abord : versions en vigueur, version inconnue refusée, représentant légal et aidant (CT-13-008), retrait et rétablissement (historique conservé), RLS par patient, projection idempotente et insensible à l'ordre des événements, contrats de `compliance.consent-*`, consentements conservés après `patient.account-deleted`.
- [x] **Step 2:** implémenter.
- [x] **Step 3: Vérifier**
```
dotnet test Healthy.Compliance/Healthy.Compliance.slnx --filter "Category!=Integration"
dotnet test Healthy.Compliance/Healthy.Compliance.slnx --filter "Category=Integration"   # WSL
dotnet test Healthy.Shared/Healthy.Shared.slnx --filter "Category=Integration"           # WSL
```
Expected: vert ; le point d'arrêt 2 joue une passe d'intégration unique sous WSL (Shared, Patient, Compliance).

### Task 8: Notification : SMS (D8)

**Files:**
- Modify: `Healthy.Notification/src/…` (`ISmsSender`, simulateur Mailpit, `sms_log`, `patient_contacts`, gabarits, consommateurs, migrations), `docker-compose.full.yml`
- Test: `Healthy.Notification/tests/…`

- [x] **Step 1:** tests rouges d'abord : CT-13-020 ; SMS aux deux numéros sur `patient.phone-changed` ; SMS de confirmation puis purge sur `patient.account-deleted` ; texte ASCII de 160 caractères au plus ; échec d'envoi : reprise puis DLQ.
- [x] **Step 2:** implémenter.
- [x] **Step 3: Vérifier**
```
dotnet test Healthy.Notification/Healthy.Notification.slnx --filter "Category!=Integration"
dotnet test Healthy.Notification/Healthy.Notification.slnx --filter "Category=Integration"   # WSL
```
Expected: vert.

### Task 9: Brancher la Gateway et jouer le parcours sur la pile complète

**Files:**
- Modify: `Healthy.Gateway/src/…/appsettings*.json` (routes `/api/v1/patients`, `/api/v1/consents`, `/api/v1/support/accounts`), `Healthy.Gateway/tests/…`, `docker-compose.full.yml`, `Healthy.E2E/`
- Test: `Healthy.E2E/` (CT-13-021)

- [x] **Step 1:** test E2E rouge d'abord : parcours de CT-13-021 avec un patient inscrit par l'OTP simulé (code lu par le simulateur de Keycloak), SMS lus par l'API de Mailpit, un agent de support du realm de développement ; tests E2E existants inchangés.
- [x] **Step 2:** implémenter le routage.
- [x] **Step 3: Vérifier** (sous WSL, une passe pour le point d'arrêt)
```
docker compose -f docker-compose.yml -f docker-compose.full.yml up -d --build && dotnet test Healthy.E2E/Healthy.E2E.slnx
dotnet test Healthy.Gateway/Healthy.Gateway.slnx --filter "Category!=Integration"
```
Expected: vert ; nombre de tests E2E consigné.

### Task 10: Écrans du web patient (D11)

**Files:**
- Modify: `Healthy.Web/projects/patient-web/src/app/features/` (`onboarding`, `profile`, `dependents`, `consents`, `account-deletion`), `shared/` (rafraîchissement du jeton après la création du profil, commune depuis `listReferentials`), `shared/i18n/assets/{fr,en}.json` (`errors.patient.*`, `errors.compliance.*`), `Healthy.Mobile/src/Healthy.Mobile.Core/Resources/` (clés `errors.*`, `ErrorCatalogSyncTests`)
- Test: specs Vitest

- [x] **Step 1:** tests rouges d'abord : fin d'inscription (profil puis consentements, refus de l'âge), bandeau de profil incomplet, couverture « non vérifiée », proches (ajout, modification, retrait, second responsable, refus traduits), consentements (aidant en lecture seule), suppression (confirmation, refus, bandeau d'annulation) ; règles de D11 issues de la recette de l'itération 12.
- [x] **Step 2:** implémenter (Angular Material, rôles de la charte, OnPush, zoneless) ; seuil de couverture de `patient-web` (cliquet).
- [x] **Step 3: Vérifier**
```
cd Healthy.Web && npx ng test patient-web --watch=false --coverage && npx ng test shared --watch=false --coverage
cd Healthy.Web && npx ng lint && npx ng build patient-web
bash .github/scripts/check-hardcoded-colors.sh Healthy.Web/projects
dotnet test Healthy.Mobile/tests/Healthy.Mobile.Core.Tests
```
Expected: vert.

### Task 11: Écrans de l'application Patient et reprise REV-11-008 (D11, D12)

**Files:**
- Modify: `Healthy.Mobile/src/Healthy.Mobile.Core/` (`DelegatingHandler` de rafraîchissement, services et ViewModels des écrans), `Healthy.Mobile.UI/`, `Healthy.Mobile.Patient/Pages/` (Profil, Proches, Consentements, Suppression), `AppShell.xaml`
- Test: `Healthy.Mobile/tests/Healthy.Mobile.Core.Tests/`, `Healthy.Mobile.ArchitectureTests/`

- [x] **Step 1:** tests rouges d'abord : `BearerTokenHandlerTests.Given_ExpiredAccessToken_When_Sending_Then_RefreshedOnceAndRetried` (et pas de seconde tentative sur un second `401`) ; ViewModels des écrans (mêmes règles que le web) ; XAML compilable en Debug (`MauiXamlRuntimeTests`).
- [x] **Step 2:** implémenter (contrôles et styles `Hy…` seulement) ; seuil de couverture de `Mobile.Core` (cliquet).
- [x] **Step 3: Vérifier**
```
dotnet test Healthy.Mobile/tests/Healthy.Mobile.Core.Tests
dotnet test Healthy.Mobile/tests/Healthy.Mobile.ArchitectureTests
dotnet format Healthy.Mobile/Healthy.Mobile.slnx --verify-no-changes
dotnet build Healthy.Mobile/src/Healthy.Mobile.Patient -f net10.0-android -c Release
```
Expected: vert ; taille de l'APK consignée (budget de 40 Mo).

### Task 12: Écran Support du back-office pour les comptes patients (D9)

**Files:**
- Modify: `Healthy.Web/projects/backoffice/src/app/features/support/` (onglet ou recherche par téléphone, fiche administrative, changement de numéro avec saisie des éléments vérifiés et confirmation), traductions
- Test: specs Vitest

- [x] **Step 1:** tests rouges d'abord : recherche (format E.164 guidé, aucun résultat), fiche (téléphone masqué), changement de numéro (motif obligatoire, `409` traduit, confirmation), menu masqué sans `support` ni `platform_admin`.
- [x] **Step 2:** implémenter ; seuil de couverture du back-office (cliquet).
- [x] **Step 3: Vérifier**
```
cd Healthy.Web && npx ng test backoffice --watch=false --coverage && npx ng lint && npx ng build backoffice
```
Expected: vert.

### Task 13: Environnement de recette k3s et déploiement continu (D13 à D15)

**Files:**
- Create: `Healthy.Web/projects/patient-web/Dockerfile`, `Healthy.Web/projects/pro-portal/Dockerfile` (et configuration d'exécution), `deploy/k8s/base/` (un dossier par composant), `deploy/k8s/overlays/recette/`, `deploy/k8s/flux/` (sources Git et OCI, automatisation d'images vers `deploy/recette`), `deploy/scripts/{create-secrets-recette.sh,smoke-recette.sh}`
- Modify: `.github/workflows/images.yml` (deux images web), `.github/workflows/ci.yml` (job `k8s`), `.github/scripts/detect-changes.sh`, `docker-compose.full.yml` (deux applications web)

- [x] **Step 1:** images web : construites, non root, configuration d'exécution injectée, scannées par Trivy ; démarrées dans la pile complète.
- [x] **Step 2:** manifestes : `kustomize build deploy/k8s/overlays/recette` puis `kubeconform -strict` verts en CI (job `k8s`) ; ressources bornées (requêtes et limites), sondes `live` et `ready` sur les routes de santé existantes, `securityContext` non root, NetworkPolicies de base (chaque service vers sa base, RabbitMQ, Redis ; DAT § 12).
- [ ] **Step 3:** installation du cluster selon D13 (procédure dans `docs/RUNBOOKS.md`), Flux amorcé sur le dépôt (jeton en lecture seule, sauf la branche `deploy/recette`), secrets créés par le script ; premier déploiement, Job de migrations, smoke test.
- [ ] **Step 4: Vérifier**
```
kustomize build deploy/k8s/overlays/recette | kubeconform -strict -summary
bash deploy/scripts/smoke-recette.sh https://<hôte de recette>
flux get kustomizations && flux get images all
```
Expected: smoke test vert ; une fusion de test sur `develop` (ou une poussée d'images sur la branche) est déployée sans intervention (CT-13-026) ; durée constatée consignée.

### Task 14: Documenter et préparer la campagne

**Files:**
- Modify: `README.md`, `CLAUDE.md` (Patient étendu, client `healthy-patient-admin`, SMS simulés dans Mailpit, environnement de recette et Flux, variables), `docs/RUNBOOKS.md` (cluster de recette, Flux, secrets, rejouer la synchronisation patient, tâche de suppression, lecture des SMS simulés, plafonds d'OTP), `docs/SECURITE.md`, `docs/CHAINE_CI_CD.md` (job `k8s`, déploiement continu), README de Patient, Compliance, Notification, écarts du DAT, statut des événements au catalogue
- Modify: note, cahier de recette, matrice

- [x] **Step 1:** documentation alignée sur le réalisé.
- [ ] **Step 2:** campagne de recette sur l'environnement k3s : pas-à-pas prêts ; CT-11-017 déclenché ; mesure sur appareil réel ; état constaté, limites restantes, décision de sortie proposée.
- [ ] **Step 3: Vérifier** : CI de la PR verte (`changes`, `backend` dont Patient, Compliance, Notification, `integration`, `web`, `design-system`, `mobile`, `keycloak`, `k8s`, `quality`, `audit`, `e2e`, `semgrep`, `gitleaks`) ; `bash scripts/ci-local/ci-local.sh` vert avant la PR.

## Dépendances

- Itération 12 close (11/12/2026) ; PR fusionnée dans `develop` avant la création de la branche.
- **Utilisateur** : validation du contrat et des textes de consentement au point d'arrêt 1 ; machine (virtuelle ou WSL) du cluster de recette local (D13) avant la Task 13 ; appareil Android réel et déclenchement de `mobile-ios.yml` à la recette ; recette.
- **Poste** : Docker sous WSL (intégration, pile complète, Keycloak) ; navigateur ; émulateur Android.
- **Externe** : aucune (simulateurs, cluster local) ; le contrat de l'agrégateur SMS et l'hébergeur restent attendus pour les itérations 16 et 20.

## Critères d'acceptation

1. Une patiente termine son inscription : profil (moins de 18 ans refusé), consentements initiaux versionnés, claim `patient_id` dans le jeton suivant (US-001 c4, RG-009).
2. Elle complète son profil et sa couverture déclarative (« non vérifiée ») ; un profil incomplet est signalé avec les champs manquants (US-003).
3. Elle ajoute, modifie et retire ses proches ; RG-004 est respectée (deux responsables au plus, aidant sans droit sur les consentements, dernier représentant légal d'un mineur) (US-004).
4. Elle retire et rétablit ses consentements ; statut et événements disponibles pour la réservation (US-005).
5. Elle demande la suppression de son compte : refus motivé si elle est seule représentante légale d'un proche ; annulation par reconnexion ; anonymisation et SMS à l'échéance (US-006 c1, RG-007).
6. Le support retrouve un compte par téléphone (téléphone masqué, consultation journalisée) et change le numéro d'un patient qui l'a perdu (SMS aux deux numéros, sessions fermées, refus d'un numéro déjà utilisé) (US-016 patients, US-018).
7. Chaque nouvelle route respecte son `x-policy` ; l'isolation entre patients est prouvée par des tests croisés ; chaque événement publié est conforme à sa fiche ; les actions du support sont au journal d'audit.
8. REV-11-008 et REV-11-011 corrigées ; CT-11-017 joué ; mesure sur appareil réel faite (ou réserve renouvelée par décision écrite de l'utilisateur).
9. L'environnement de recette k3s est déployé automatiquement à chaque fusion sur `develop`, smoke test vert ; la recette de l'itération y est jouée.
10. Parcours E2E vert ; aucun test existant supprimé ou affaibli sans justification écrite ; couverture au-dessus du cliquet ; CI verte.

## Tests et validations

```
dotnet build healthy.slnx
dotnet test Healthy.<Service>/Healthy.<Service>.slnx --filter "Category!=Integration"   # Shared, Patient, Compliance, Notification, Gateway
dotnet test Healthy.<Service>/Healthy.<Service>.slnx --filter "Category=Integration"    # sous WSL : Shared, Patient, Compliance, Notification
dotnet format Healthy.<Service>/Healthy.<Service>.slnx --verify-no-changes               # chaque solution touchée
cd Healthy.Keycloak/healthy-keycloak-sms-otp && ./mvnw -B clean verify                   # sous WSL
cd Healthy.Web && npm ci && npm run generate:api && npx ng lint && npx ng test <projet> --watch=false --coverage && npx ng build <projet>   # shared, patient-web, backoffice
pwsh Healthy.Mobile/scripts/generate-api.ps1 && dotnet test Healthy.Mobile/tests/Healthy.Mobile.Core.Tests && dotnet test Healthy.Mobile/tests/Healthy.Mobile.ArchitectureTests
dotnet build Healthy.Mobile/src/Healthy.Mobile.Patient -f net10.0-android -c Release
docker compose -f docker-compose.yml -f docker-compose.full.yml up -d --build && dotnet test Healthy.E2E/Healthy.E2E.slnx   # sous WSL
kustomize build deploy/k8s/overlays/recette | kubeconform -strict -summary
bash deploy/scripts/smoke-recette.sh https://<hôte de recette>
git status --porcelain   # vide après régénération des clients
bash scripts/ci-local/ci-local.sh   # avant la PR
```

Validation documentaire : `CLAUDE.md`, `README.md`, `RUNBOOKS.md`, `SECURITE.md`, `CHAINE_CI_CD.md`, README des services, catalogue (statuts et fiches), écarts du DAT ; note, cahier et matrice complets.

## Risques

| Risque | Impact | Mitigation |
| --- | --- | --- |
| Charge supérieure à l'estimation du découpage (8 j/h) : trois services, Keycloak, trois clients (web, mobile, back-office) et un environnement de recette | Élevé | Réestimée à **≈ 13 j/h** (≈ 9,5 pour les comptes patients, ≈ 3,5 pour la recette k3s) ; cinq points d'arrêt ; le lot k3s (Task 13) reste détachable en itération 13 bis si la charge dérape, sur décision de l'utilisateur ; un lot non terminé est reporté et consigné plutôt que livré incomplet |
| Extension de la table `patients` héritée (D6) : régression des routes et consommateurs hérités | Moyen | Colonnes facultatives, tests hérités inchangés, événements hérités conservés, intégration MedicalRecords et Notification rejouée |
| Téléphone dans deux événements (D8) | Moyen | Classification `personal`, consommateur unique (Notification), règle 6.3 précisée, test de contrat ; même précédent que l'itération 12 |
| Anonymisation incomplète ou irréversible à tort (D10) | Élevé | Délai de 30 jours, annulation par reconnexion, liste des champs anonymisés testée, exécution unique prouvée, horloge injectée ; aucune suppression des factures |
| Ressources du poste insuffisantes pour k3s local en plus de la pile Docker (repli de D13) | Moyen | Cluster sur une machine virtuelle ou une machine dédiée ; requêtes et limites des pods ; arrêt de la pile Compose pendant la recette |
| Exposition de l'environnement de recette | Moyen | Réseau local ou liste d'adresses autorisées, TLS, realms sans utilisateurs ni clients de développement, simulateurs (aucun SMS réel tant que REV-11-011 n'est pas en place) |
| Agrégateur SMS non choisi (Q2 du cadrage, confirmé le 11/12/2026) | Moyen | Simulateur dans Mailpit ; adaptateur HTTP reporté et consigné en limite (au plus tard avant la recette de l'itération 16, qui envoie les SMS de rendez-vous) ; plafonds d'OTP livrés quoi qu'il arrive |
| Textes juridiques des consentements non fournis | Faible | Textes provisoires validés au point d'arrêt 1, versions en configuration ; texte définitif exigé avant la production (itération 20) |
| Compilation iOS en échec (CT-11-017) | Moyen | Traité comme anomalie de l'itération 11, corrigé dans cette itération ; `mobile-ios.yml` déclenché dès le point d'arrêt 4 |

## Décision de sortie

L'itération est close quand les critères 1 à 10 sont remplis, la recette jouée sur l'environnement k3s et la PR fusionnée avec la CI verte. L'itération 14 (annuaire) peut alors s'appuyer sur les profils patients (favoris) et l'environnement de recette ; l'itération 16 (réservation) sur `missingFields`, les consentements, les délégations (`IGuardianshipReader` et la projection partagée), les SMS de Notification et les événements de suppression.

## Exécution proposée

| Point d'arrêt | Tâches | Contenu |
| --- | --- | --- |
| 1 | 1 à 3 | Trace, recette, **contrat** (OpenAPI, catalogue, clients régénérés) et textes de consentement : validation de l'utilisateur avant tout code de service |
| 2 | 4 à 7 | Identité (client d'administration, plafonds d'OTP), Patient, Compliance et projection des délégations |
| 3 | 8 et 9 | SMS par Notification, Gateway et parcours E2E |
| 4 | 10 à 12 | Web patient, application Patient (REV-11-008), Support du back-office ; déclenchement de `mobile-ios.yml` |
| 5 | 13 et 14 | Environnement de recette k3s et déploiement continu, documentation, campagne sur la recette |

Chaque point d'arrêt : implémenteur neuf (Sonnet), avec un point d'avancement par `SendMessage` environ toutes les 5 minutes, délégation parallèle permise ; validations unitaires des solutions touchées, intégration et pile complète sous WSL en une passe ; relecteur en contexte vierge (Opus) **une seule fois en fin d'itération** ; message de commit proposé à chaque point d'arrêt (Conventional Commits en anglais, corps `Iteration 13 (tasks x to y)`) avec la commande `git add` exacte, commit par l'utilisateur après relecture.

## Points ouverts (tranchés par l'utilisateur le 11/12/2026)

| N° | Question | Recommandation | Alternative | Décision |
| --- | --- | --- | --- | --- |
| 1 | Ajout d'un second responsable à un proche (D3) | Par le numéro de téléphone du compte du second responsable, saisi par le représentant légal | Invitation par lien ou code à usage unique (plus sûre, un parcours de plus) | Recommandation retenue |
| 2 | Modèle de données de Patient (D6) | Étendre la table `patients` héritée (une seule identité patient, DAT § 7) | Nouvelle table de comptes liée aux patients hérités (comme Staff à l'itération 12) | Recommandation retenue |
| 3 | Agrégateur SMS : son contrat d'API est-il connu ? | S'il l'est : adaptateur HTTP dans Notification et dans l'authenticator, après les plafonds d'OTP ; sinon : simulateur seul, adaptateur reporté (consigné) | — | Contrat inconnu : simulateur seul |
| 4 | Environnement de recette (D13, D14) : hébergeur disponible ? et périmètre de l'itération | Machine virtuelle chez l'hébergeur si disponible, sinon k3s local en repli ; Flux CD ; lot conservé dans l'itération 13 (≈ 13 j/h) | Détacher le lot k3s en itération 13 bis (≈ 3,5 j/h), en parallèle de l'itération 14 ; exécuteur GitHub auto-hébergé au lieu de Flux | k3s local, lot conservé dans l'itération 13, Flux CD |

## Historique du plan

| Date | Modification |
| --- | --- |
| 11/12/2026 | Plan rédigé (D1 à D17) ; points ouverts 1 à 4 soumis à l'utilisateur |
| 11/12/2026 | Points ouverts tranchés par l'utilisateur : (1) second responsable par numéro (D3) ; (2) extension de la table `patients` (D6) ; (3) contrat de l'agrégateur SMS inconnu : simulateur seul, adaptateur reporté (D8) ; (4) environnement de recette k3s local, conservé dans l'itération, Flux CD (D13, D14) ; charge ≈ 13 j/h |
| 14/12/2026 | Point d'arrêt 2, corrections décidées par l'utilisateur : (1) D10 : `PatientProfile.deletionCancelledAt` pour le bandeau « suppression annulée » ; (2) `Patients` sous RLS activée et forcée, avec un accès explicite par chemin (D6 : politiques par `sub`, proches, portée système nommée, fonctions `SECURITY DEFINER` bornées) ; (3) tests de CT-13-019 par RabbitMQ et Keycloak réels (DLQ, rejeu, jeton, session) |
