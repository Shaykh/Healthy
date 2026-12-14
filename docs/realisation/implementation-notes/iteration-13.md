# Iteration 13 - Notes de realisation

Comptes patients et environnement de recette : fin d'inscription (profil, âge minimal, consentements initiaux), identité et couverture déclarative, proches, consentements, suppression de compte, récupération d'accès par le support ; services Patient, Compliance et Notification ; reprises de l'itération 11 ; environnement de recette k3s et déploiement continu. Plan : [planning/iteration-13-comptes-patients-et-recette.md](../../../planning/iteration-13-comptes-patients-et-recette.md) ; cahier de recette : [recette/iteration-13.md](../recette/iteration-13.md) ; matrice : [recette/matrice-tracabilite.md](../recette/matrice-tracabilite.md).

## Portée

Livrer la gestion complète du compte patient (US-001 critère 4, US-003 à US-006, US-016 pour les comptes patients, US-018) sur le web patient, l'application Patient et le back-office ; lever les réserves de l'itération 11 ; mettre en service l'environnement de recette k3s sur lequel la recette de l'itération est jouée (voir « Périmètre » du plan). Exclus : réservation et ses contrôles (itération 16), rendez-vous du support et proposition d'annuler les rendez-vous futurs avant suppression (itération 16), RG-008 patient non réclamé (itération 16, D7), favoris (itération 14), `getMyAccessLog` (version 2), préférences de notification (itération 16), textes légaux paramétrables (US-083, itération 19), adaptateur HTTP de l'agrégateur SMS (contrat inconnu), OpenBao, CloudNativePG, supervision complète et production (itérations 19 et 20), migration des routes héritées `/api/patients`.

## Decisions initiales

**Référence de base** : branche `iteration/13_comptes_patients`, **déjà créée** avant l'implémentation à partir de `develop` (fusion de l'itération 12, PR #70) ; le plan de l'itération y est commité en `c69aeb06b3bb5ecffae26964819c9874b908f98d` (`docs(planning): plan iteration 13`, `git rev-parse HEAD` au démarrage de la Task 1). **La référence de base du diff à relire est `c69aeb0`** (`git diff c69aeb0`).

Décisions du plan (voir « Choix de cadrage » du plan, reprises telles quelles ; points ouverts tranchés par l'utilisateur le 11/12/2026) :

| ID | Décision (résumé) | Statut |
| --- | --- | --- |
| D1 | Découpage des US : critères livrés jusqu'à l'API et vérifiés à l'itération 16 (US-003 c1, US-004 c1, US-005 c1, US-006 c2, US-016 sans motif) | Plan ; renvois **portés par la matrice (Task 1)** |
| D2 | Contrat d'abord : routes, schémas, codes d'erreur | Plan ; **posé (Task 3)** |
| D3 | Second responsable d'un proche ajouté par le numéro de téléphone d'un compte patient (point ouvert 1) ; `addDependent` crée toujours une nouvelle personne | Plan ; contrat **posé (Task 3)**, code Task 5 |
| D4 | Consentements dans Compliance (`consents`, RLS par `app.patient_id`, versions en configuration, `terms_of_use` et `data_processing` à l'inscription) | Plan ; contrat **posé (Task 3)**, code Task 7 |
| D5 | `IGuardianshipReader` étendu, projection générique `guardianships` dans `Healthy.Shared.Infrastructure` | Plan ; événements **posés (Task 3)**, code Tasks 5 et 7 |
| D6 | Extension de la table `patients` héritée (point ouvert 2), claim `patient_id` par `IPatientIdentityAdmin` et le client `healthy-patient-admin` | Plan ; contrat **posé (Task 3)**, code Tasks 4 à 6 |
| D7 | RG-008 reporté à l'itération 16 | Plan |
| D8 | SMS par Notification (`ISmsSender`, simulateur Mailpit, `sms_log`, `patient_contacts`), pas d'adaptateur HTTP (point ouvert 3) ; règle 6.3 précisée | Plan ; règle **posée (Task 3)**, code Task 8 |
| D9 | Support : `supportSearchAccounts`, `supportGetAccount`, `supportChangePatientPhone` par une vue en lecture seule ; journal d'audit | Plan ; contrat **posé (Task 3)**, code Task 6 |
| D10 | Suppression de compte : 30 jours, annulation par reconnexion, anonymisation à l'échéance par tâche de fond | Plan ; contrat **posé (Task 3)**, code Task 6 |
| D11 | Écrans patients (web, mobile) et leçons de la recette de l'itération 12 | Plan ; Tasks 10 et 11 |
| D12 | Reprises de l'itération 11 : REV-11-008, REV-11-011, CT-11-017, mesure sur appareil réel | Plan ; Tasks 4 et 11, recette |
| D13 | Environnement de recette : cluster k3s à un nœud, local (point ouvert 4) | Plan ; Task 13 |
| D14 | Déploiement continu : Kustomize, images par digest, Flux CD tirant le dépôt, branche `deploy/recette` | Plan ; Task 13 |
| D15 | Images `patient-web` et `pro-portal` | Plan ; Task 13 |
| D16 | Pile et CI : realm `patients`, variables, `detect-changes.sh`, job `k8s`, `images.yml`, cliquets de couverture | Plan ; Tasks 4 à 13 |
| D17 | Matrice de traçabilité complétée | Plan ; **livré (Task 1)** |

### Réponses aux points ouverts (utilisateur, 11/12/2026)

| N° | Question | Réponse |
| --- | --- | --- |
| 1 | Second responsable d'un proche (D3) | Par le numéro de téléphone du compte du second responsable, saisi par le représentant légal |
| 2 | Modèle de données de Patient (D6) | Extension de la table `patients` héritée (une seule identité patient) |
| 3 | Agrégateur SMS (D8) | Contrat inconnu : simulateur seul (dépôt dans Mailpit), adaptateur HTTP reporté et consigné en limite ; plafonds d'OTP livrés quoi qu'il arrive |
| 4 | Environnement de recette (D13, D14) | k3s local, lot conservé dans l'itération 13, Flux CD |

## Prérequis du poste

| Prérequis | Pour | Constat au 14/12/2026 |
| --- | --- | --- |
| Docker sous WSL, copie du dépôt hors de `/mnt/c` (par exemple `~/hs-it13`), projet compose distinct (`hy-it13`) | Tests d'intégration (Testcontainers), Keycloak, pile complète, `Healthy.E2E` | Présent (constat de l'itération 12) ; à utiliser à partir de la Task 4 |
| Machine du cluster de recette (machine virtuelle ou WSL du poste, un nœud k3s, joignable du réseau local) | Task 13 et recette (D13) | **À fournir (utilisateur) avant la Task 13** |
| Appareil Android réel et `measure-android.ps1` | Mesure de démarrage (D12) | À fournir (utilisateur) à la recette |
| Déclenchement de `mobile-ios.yml` sur la branche | CT-11-017 (D12) | À faire dès le point d'arrêt 4 (utilisateur) |
| JDK 21 et wrapper Maven versionné | `./mvnw -B clean verify` (plafonds d'OTP, client `healthy-patient-admin`) | Présent (itération 11) |
| Navigateur, émulateur Android | Recette manuelle (web patient, back-office, Mailpit, application Patient) | À fournir (utilisateur) |

## Validations attendues

| Quand | Validation |
| --- | --- |
| Task 1 | Note, matrice et section du `docs/realisation/README.md` ; référence de base consignée |
| Task 2 | Cahier de recette CT-13-001 à 026 rédigé |
| Task 3 | Clients Angular et Kiota régénérés et compilés ; `ContractCoverageTests` de Patient et Compliance et tests de la Gateway verts ; lecture stricte du YAML (sans clé en double) ; textes de consentement validés par l'utilisateur |
| Tasks 4 à 7 | Point d'arrêt 2 (identité, Patient, Compliance et projection des délégations ; intégration en une passe sous WSL : Shared, Patient, Compliance) |
| Tasks 8 et 9 | Point d'arrêt 3 (SMS par Notification, Gateway, parcours E2E) |
| Tasks 10 à 12 | Point d'arrêt 4 (web patient, application Patient, Support du back-office ; `mobile-ios.yml`) |
| Tasks 13 et 14 | Point d'arrêt 5 (environnement k3s, documentation, campagne sur la recette) |

## Avancement des taches

| Tâche | Statut |
| --- | --- |
| Task 1 : trace de réalisation | Steps 1 à 3 faits (voir « Avancement Task 1 ») |
| Task 2 : cahier de recette | Step 1 fait (voir « Avancement Task 2 ») |
| Task 3 : contrat | Steps 1 à 4 faits ; **en attente de validation de l'utilisateur (point d'arrêt 1)** (voir « Avancement Task 3 ») |
| Tasks 4 à 14 | À faire |

## Avancement Task 1 : trace de réalisation de l'itération 13

### Step 1 : branche

Branche `iteration/13_comptes_patients` créée depuis `develop` à jour (fusion de l'itération 12) avant l'implémentation ; référence de base `c69aeb06b3bb5ecffae26964819c9874b908f98d` (voir « Decisions initiales »).

### Step 2 : note et README

Cette note ; section « Iteration 13 - Comptes patients et environnement de recette » de [docs/realisation/README.md](../README.md) (contrats, décisions D1 à D17, ligne de statut « En cours »).

### Step 3 : matrice de traçabilité

Section « Iteration 13 » de [recette/matrice-tracabilite.md](../recette/matrice-tracabilite.md) (D17) : une ligne par critère d'US (US-001 c4 et fin d'inscription, US-003 c1 et c2, US-004 c1 à c3, US-005, US-006 c1 et c2, US-016 comptes patients, US-018 c1 à c3), les politiques, la synchronisation Keycloak, les SMS, le parcours, les événements, les écrans, REV-11-011, REV-11-008 et CT-11-017, la recette k3s. Les critères reportés portent leur itération de vérification (D1) : US-003 c1, US-004 c1, US-005 et US-006 c2 à l'itération 16.

## Avancement Task 2 : cahier de recette

[recette/iteration-13.md](../recette/iteration-13.md) : CT-13-001 à CT-13-026 (Couvre, Tâche, Type, Profil, test ou procédure, statut « À jouer »), prérequis de l'environnement de recette k3s (URL à préciser à la Task 13, comptes de recette : numéros fictifs `+225 07 00 00 00 0x`, lecture des SMS simulés dans Mailpit, destinataire `<numéro>@sms.seneya.local`), volets mobiles (émulateur ou appareil réel), pas-à-pas des cas manuels. Les tests automatisés pas encore écrits citent le projet de tests visé, « nom exact à compléter ». Libellés d'écrans indicatifs, à confirmer aux Tasks 10 à 12 ; la lecture du code OTP en recette suppose le simulateur de Keycloak activé dans l'overlay de recette (à confirmer à la Task 13).

## Avancement Task 3 : contrat

### Step 1 : `openapi.yaml`

Fichier : [docs/api-reference/openapi.yaml](../../api-reference/openapi.yaml). 94 opérations avant, **99 après** (5 ajoutées, aucune retirée). Chaque opération porte `operationId`, `x-service`, `x-policy`, `x-abac` ; les codes d'erreur sont documentés dans la `description` de l'opération, comme à l'itération 12.

Opérations **ajoutées** :

| operationId | Méthode et chemin | Service | Politique | ABAC |
| --- | --- | --- | --- | --- |
| `updateDependent` | `PUT /api/v1/patients/me/dependents/{dependentId}` | Patient | POL-120 | self-or-guardian |
| `removeDependent` | `DELETE /api/v1/patients/me/dependents/{dependentId}` (`204`) | Patient | POL-120 | self-or-guardian |
| `addDependentGuardian` | `POST /api/v1/patients/me/dependents/{dependentId}/guardians` (`Idempotency-Key`, `201`) | Patient | POL-120 | self-or-guardian |
| `getConsentRequirements` | `GET /api/v1/consents/requirements` (anonyme) | Compliance | POL-100 | none |
| `supportGetAccount` | `GET /api/v1/support/accounts/{patientId}` | Patient | POL-193 | none |

Opérations **modifiées** : `getMyPatientProfile` (description, `404` avant la création du profil), `updateMyPatientProfile` (description : création au premier appel, téléphone repris du compte, `patient.underage`), `addDependent` (description), `requestAccountDeletion` (description, `409`), `listMyConsents` (paramètre `patientId`, description, `404`, réponse `Consents` devenue un objet), `grantConsent` (description), `revokeConsent` (description), `supportSearchAccounts` (paramètre `email` retiré, `phone` obligatoire et exact, description), `supportChangePatientPhone` (description, `409`).

Schémas **ajoutés** : `EmergencyContact`, `DependentGuardianInput`, `SupportPatientAccount`, `ConsentRequirement`, `ConsentRequirements`. Schémas **modifiés** : `PatientProfile` (+ `email`, `communeCode`, `address`, `emergencyContact`, `status`, `deletionEffectiveAt`, `missingFields`, `relationship`, `legalRepresentative`), `PatientProfileInput` (`emergencyContact` en `$ref`, `phone` ignoré par `updateMyPatientProfile`), `Coverage` (+ `verified`, en lecture seule, toujours `false`), `PatientSummary` (+ `status`), `ConsentInput.kind` (+ `terms_of_use`, `data_processing`), `Consent` (+ `patientId`, `grantedByPatientId`), `Consents` (tableau remplacé par un objet `{patientId, consentsComplete, items}`).

Codes d'erreur documentés : `patient.underage` (`400`), `patient.phone_already_used` (`409`), `patient.guardian_limit_reached` (`409`), `patient.last_legal_representative` (`409`), `patient.deletion_blocked_by_dependent` (`409`), `patient.deletion_already_requested` (`409`), `compliance.consent_requires_legal_representative` (`403`), `compliance.unknown_consent_version` (`400`).

Doublon `'403'` de `supportChangePatientPhone` : **absent du fichier** à la préparation de la Task (un seul `'403'`, et le fichier se charge sans erreur avec `js-yaml` strict et YamlDotNet) ; aucune suppression à faire. Le test de lecture stricte demandé est livré malgré tout (voir Step 3).

### Step 2 : catalogue

[docs/events/catalogue-evenements.md](../../events/catalogue-evenements.md) :

- § 6.2, lignes **modifiées** : `patient.registered` (+ `Phone`, consommateurs Patient et Notification ; **Compliance ne le consomme plus**, D4), `patient.dependent-added` (+ `GuardianKind`, consommateur Compliance), `compliance.consent-granted` et `-revoked` (+ `GrantedByPatientId`). Lignes **ajoutées** : `patient.profile-updated`, `patient.dependent-guardian-added`, `patient.dependent-updated`, `patient.dependent-removed`, `patient.phone-changed`, `patient.deletion-requested`, `patient.deletion-cancelled`, `patient.account-deleted`, `patient.admin-action-recorded`. Statut « **Spécifié (itération 13)** » (« Réalisé (itération 13) » sera posé à la Task 14, pas avant).
- § 6.3 : règle 6.3 précisée (D8) : le téléphone d'un patient figure dans `patient.registered` et `patient.phone-changed` seulement, classés `personal`, consommés par Notification seule (et par Patient pour la synchronisation de son propre compte Keycloak).
- § 4 : nouvelle section « Plateforme (itération 13) » : fiche de chaque événement (champs, types, classes, classification) ; le journal d'audit reçoit l'action `support-change-phone`, le `SubjectKind` `patient` et l'événement `patient.admin-action-recorded`.

### Step 3 : autres documents de contrat et clients

- [docs/cadrage/HEALTHY-Securite.md](../../cadrage/HEALTHY-Securite.md) § 4 : `getConsentRequirements` dans POL-100 ; `updateDependent`, `removeDependent`, `addDependentGuardian` dans POL-120 ; `supportGetAccount` dans POL-193.
- [docs/cadrage/HEALTHY-Architecture-Technique.md](../../cadrage/HEALTHY-Architecture-Technique.md) § 7 : colonnes de `patients` (D6, **écart** : `commune_code` au lieu de `commune_id`), `dependencies` (2 responsables au plus), `coverages`, `deletion_requests`, vue `support_patient_accounts`, `consents.granted_by_patient_id`, projections `guardianships` et `patient_contacts`, `sms_log` ; § 13 : recette k3s à un nœud et déploiement par Flux CD (D13, D14).
- [docs/cadrage/HEALTHY-Specifications-Fonctionnelles-Comptes.md](../../cadrage/HEALTHY-Specifications-Fonctionnelles-Comptes.md) : références de contrats des US-001, 003, 004, 006, 016 et 018 alignées (`patient.profile-updated` au lieu de `patient.updated`, nouvelles opérations et événements).
- Clients générés (jamais modifiés à la main) : Angular (`npm run generate:api` : 93 modèles, 13 services ; 21 fichiers changés ou créés sous `projects/shared/api/src/generated/`) et Kiota (`generate-api.ps1` : 18 fichiers réellement modifiés ; les autres fichiers apparaissent modifiés à cause des fins de ligne CRLF écrites par Kiota sous Windows, sans différence de contenu, la CI sous Linux régénérant en LF).
- Test de lecture stricte : [`ContractCoverageTests`](../../../Healthy.Patient/tests/Healthy.Patient.Api.Tests/Contract/ContractCoverageTests.cs) de Patient reçoit `Given_OpenApiContract_When_ReadStrictly_Then_NoObjectHasADuplicateKey` (analyse des événements YamlDotNet : aucune clé répétée dans un même objet) et `Given_YamlWithDuplicateResponseKey_When_ReadStrictly_Then_TheDuplicateIsReported` (preuve que le détecteur voit un `'403'` dupliqué).

`ContractCoverageTests` traite une route du contrat **non encore implémentée** sans échec : il n'échoue que pour une route exposée absente du contrat (et pour une égalité `x-policy` sur les routes exposées) ; les 5 routes ajoutées (`x-service: Patient` et `Compliance`) n'ont donc pas de test rouge avant la Task 5 et la Task 7.

### Step 4 : validations (Windows, 14/12/2026)

| Commande | Résultat |
| --- | --- |
| `cd Healthy.Web && npm run generate:api && git status --porcelain projects/shared/api` | Génération réussie ; 21 fichiers changés ou créés (11 modifiés, 10 créés) |
| `npx ng build patient-web`, `backoffice`, `pro-portal` | 3 builds réussis |
| `npx ng lint` | Réussi (backoffice, shared, patient-web, pro-portal) |
| `pwsh Healthy.Mobile/scripts/generate-api.ps1` ; `dotnet build Healthy.Mobile/src/Healthy.Mobile.Core` | Génération réussie ; 0 avertissement, 0 erreur |
| `dotnet test Healthy.Mobile/tests/Healthy.Mobile.Core.Tests` | 97 tests verts |
| `dotnet test Healthy.Patient/Healthy.Patient.slnx --filter "FullyQualifiedName~ContractCoverage"` | 4 tests verts (2 existants, 2 nouveaux) |
| `dotnet test Healthy.Compliance/Healthy.Compliance.slnx --filter "FullyQualifiedName~ContractCoverage"` | 2 tests verts |
| `dotnet test Healthy.Gateway/Healthy.Gateway.slnx --filter "Category!=Integration"` | 62 tests verts |

### Textes de consentement provisoires (version `2026-12`)

**À valider par l'utilisateur au point d'arrêt 1 ; texte juridique définitif à fournir par la MOA avant la production** (limite consignée, itération 20). Ils sont l'`example` du schéma `ConsentRequirements` (`getConsentRequirements`) et seront repris dans la configuration `Consents:CurrentVersions` de Compliance (Task 7).

- `terms_of_use` : « Conditions d'utilisation de Seneya (version provisoire 2026-12). Seneya vous permet de rechercher un professionnel de santé, de prendre rendez-vous et de gérer votre compte ainsi que celui de vos proches. Vous vous engagez à fournir des informations exactes, à ne pas utiliser le compte d'un tiers et à n'ajouter comme proche qu'une personne dont vous êtes le représentant légal ou l'aidant. Votre compte est lié à votre numéro de téléphone. Vous pouvez demander sa suppression à tout moment : elle prend effet 30 jours après la demande et est annulée si vous vous reconnectez avant cette date. Seneya ne fournit aucun conseil médical ; en cas d'urgence, appelez le 185 (SAMU). »
- `data_processing` : « Traitement de vos données personnelles (version provisoire 2026-12). Seneya traite vos données d'identité, de contact et de couverture, ainsi que celles des proches que vous déclarez, pour gérer votre compte, vos rendez-vous et vos paiements. Vos données de santé ne sont accessibles qu'aux professionnels qui vous prennent en charge, et chaque accès est journalisé. Vos données ne sont ni vendues ni utilisées à des fins publicitaires. Vous pouvez retirer ce consentement à tout moment ; sans lui, vous pouvez seulement rechercher des professionnels. Vous disposez d'un droit d'accès, de rectification et de suppression de vos données (loi n° 2013-450 du 19 juin 2013 relative à la protection des données à caractère personnel). »

### Écarts et choix du contrat (à valider au point d'arrêt 1)

1. **Statuts HTTP** non fixés par le plan, choisis ainsi : `409` pour les refus d'état (`patient.guardian_limit_reached`, `patient.last_legal_representative`, `patient.deletion_blocked_by_dependent`, `patient.deletion_already_requested`, `patient.phone_already_used`) ; `403` pour `compliance.consent_requires_legal_representative` (aidant) ; `400` pour `patient.underage` et `compliance.unknown_consent_version`.
2. **`Consents`** passe d'un tableau à un objet `{patientId, consentsComplete, items}` pour porter l'indicateur `consentsComplete` de D4 ; aucun consommateur des clients générés n'utilise encore `listMyConsents`.
3. **`updateDependent` et `removeDependent`** : la modification est réservée au représentant légal (l'aidant reçoit `403`) ; `removeDependent` retire **le lien de responsabilité de l'appelant** (la personne n'est pas supprimée), refusé si cela laisse un mineur sans représentant légal. `x-abac: self-or-guardian`, `404` pour une personne hors portée.
4. **`supportSearchAccounts`** : `phone` devient obligatoire (recherche exacte, RG-019) ; la recherche et la fiche sont journalisées (`support-view`).
5. **`getMyPatientProfile`** : `404` tant que le profil n'est pas créé (premier `updateMyPatientProfile`) ; aucun code d'erreur dédié.
6. **`GuardianKind`** (`legal_representative`, `caregiver`) est redondant avec `LegalRepresentative` dans `patient.dependent-added`, comme le demande le plan ; les deux sont conservés (compatibilité de la ligne existante).
7. **Champs d'événements** complétés par des horodatages et identifiants non listés au plan (`UpdatedAt`, `ChangedAt`, `RemovedAt`, `RequestedAt`, `EffectiveAt`, `CancelledAt`, `AddedByPatientId`, `ChangedFields`) ; `patient.account-deleted` ne porte que `PatientId`. Noms de classes proposés (`PatientRegisteredIntegrationEvent`, `DependentAddedIntegrationEvent`, `ConsentGrantedIntegrationEvent`…), à confirmer au code (Tasks 5 à 7). Le test `PlatformEventContractTests` (19 événements de l'itération 12) sera étendu avec les événements de cette itération au moment de leur création en code.
8. **Consommateurs** : Patient consomme ses propres `patient.registered`, `patient.phone-changed`, `patient.deletion-requested` et `patient.account-deleted` (files `patient.identity-sync.*`) ; Compliance consomme `patient.dependent-*` et `patient.admin-action-recorded`, et ne consomme plus `patient.registered` (D4).
9. **DAT** : `commune_code` remplace `commune_id` (écart consigné au § 7).
10. **Gateway** : aucune route ajoutée à la Gateway à cette Task (Task 9) ; ses 62 tests restent verts.
11. Doublon `'403'` absent (voir Step 1).

### Questions pour l'utilisateur (point d'arrêt 1)

1. Valider les deux textes de consentement provisoires (version `2026-12`) ci-dessus.
2. Valider les statuts HTTP du contrat (écart 1) et le changement de forme de `Consents` (écart 2).
3. Valider la sémantique de `removeDependent` (retrait du seul lien de l'appelant, écart 3).
4. Confirmer le recensement des événements (fiches du § 4) avant tout code de service.
