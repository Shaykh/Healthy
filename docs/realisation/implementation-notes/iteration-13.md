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
| Task 3 : contrat | Steps 1 à 4 faits, validée au point d'arrêt 1 (voir « Avancement Task 3 ») |
| Tasks 4 à 7 | Faites, validées au point d'arrêt 2 (voir leurs sections et « Corrections du point d'arrêt 2 ») |
| Task 8 : Notification, SMS | Faite (voir « Avancement Task 8 ») |
| Task 9 : Gateway et parcours E2E | Faite, validée au point d'arrêt 3 (voir « Avancement Task 9 ») |
| Tasks 10 à 12 | Faites, validées au point d'arrêt 4 (commit `8e4a7ac`) |
| Tasks 13 et 14 | Faites (commit `a4cfa60`), hors étapes laissées à l'utilisateur : amorçage de Flux et preuve du déploiement continu (Task 13 Steps 3 et 4), recette manuelle (Task 14 Steps 2 et 3) ; corrigées par la revue de fin 1 (voir « Corrections post-revue (revue de fin 1) ») |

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
5. **`getMyPatientProfile`** : `404` tant que le profil n'est pas créé (premier `updateMyPatientProfile`) ; aucun code d'erreur dédié (**corrigé par REV-13-004** : le code `patient.profile_not_found` est émis et désormais au contrat).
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

## Point d'arrêt 1 : décisions validées (utilisateur, 14/12/2026)

- Textes de consentement provisoires `terms_of_use` et `data_processing`, version `2026-12` : validés ; ce sont ceux de `Consents:CurrentVersions` (Compliance, Task 7) et de l'`example` de `getConsentRequirements`.
- Statuts HTTP : `400` pour `patient.underage` et `compliance.unknown_consent_version` ; `403` pour `compliance.consent_requires_legal_representative` ; `409` pour `patient.phone_already_used`, `patient.guardian_limit_reached`, `patient.last_legal_representative`, `patient.deletion_blocked_by_dependent` et `patient.deletion_already_requested`.
- `Consents` = objet `{patientId, consentsComplete, items}`.
- `removeDependent` retire seulement le lien de responsabilité de l'appelant (la personne n'est pas supprimée).
- Fiches d'événements du catalogue § 4 validées telles que rédigées (noms de champs dont `ChangedFields`, `ChangedAt`, `AddedByPatientId`) ; les 13 records de `Healthy.Shared.IntegrationEvents` ont été vérifiés champ pour champ contre ces fiches.

## Avancement Task 4 : identité et infrastructure locale

**Livré**

- Realm `patients` : client confidentiel `healthy-patient-admin` (secret de développement dans l'export et `.env.example`, variable `HEALTHY_KC_PATIENT_ADMIN_SECRET` dans `docker-compose.yml` et `docker-compose.full.yml`). Son compte de service n'a que `view-users` et `manage-users` de `realm-management` ; aucun droit sur `professionals`.
- `docker-compose.full.yml` : `patient-api` reçoit `Keycloak__Admin__Provider|BaseUrl|Realm|ClientId|ClientSecret` et `Redis__ConnectionString` (`Provider` = `Http` par défaut, `Simulator` via `HEALTHY_KC_PATIENT_ADMIN_PROVIDER`).
- REV-11-011 (authenticator) : plafond par adresse IP (20 par heure par défaut) et plafond global horaire (1000), options `max-sends-per-address`, `max-sends-global`, `trusted-proxies` (variables `KC_SPI_AUTHENTICATOR_HEALTHY_SMS_OTP_*`). `X-Forwarded-For` n'est lu que si le pair TCP est un proxy de confiance (adresses ou CIDR), première entrée non fiable en partant de la droite ; sans proxy configuré l'en-tête est ignoré. Compteurs consommés seulement quand le SMS part ; refus avec le message existant de RG-002. Valeurs par défaut documentées dans `Healthy.Keycloak/README.md` et `docs/RUNBOOKS.md`.
- Tests : JUnit (`OtpServiceTest` étendu, `ClientAddressResolverTest`), `PatientAdminClientIT` (5), `SendCeilingsIT` (3 ; CT-13-024).

**Écarts**

- `editUsernameAllowed` passe à `true` dans le realm `patients` : sans cela l'API d'administration refuse le changement de nom d'utilisateur exigé par D9 (RG-080) ; l'utilisateur ne peut toujours pas le modifier lui-même.
- La pile de développement relève le plafond par adresse à 200 (`HEALTHY_SMS_MAX_SENDS_PER_ADDRESS`) car navigateurs locaux et E2E partagent une adresse ; aucun proxy de confiance par défaut. **Pour la recette k3s (Task 13), renseigner `trusted-proxies` avec le réseau de l'Ingress.**
- Les clés `Keycloak__Admin__*` de Patient ne sont posées que dans `docker-compose.full.yml`.

**Validations** : `./mvnw -B test` (Windows) 45 tests verts ; `./mvnw -B clean verify` (WSL) 45 unitaires et 32 d'intégration verts ; `docker compose up -d --build` : 6 services démarrés, `client_credentials` de `healthy-patient-admin` vérifié à la main.

## Avancement Task 7 : Compliance, consentements et projection des délégations

**Livré**

- Shared : `IGuardianshipReader.IsLegalRepresentativeAsync` (et `NoGuardianshipReader`) ; 13 records d'événements dans `Healthy.Shared.IntegrationEvents` (11 `patient.*`, `compliance.consent-granted` et `-revoked`) conformes aux fiches ; `Infrastructure/Guardianships/` (entité, mapping, projection, lecteur EF, quatre consommateurs, `AddGuardianshipProjection<TContext>()`, `AddGuardianshipSubscriptions(prefix)`) ; `PatientRlsMigrationExtensions` (politique `patient_isolation`, option `includeGuardians`) ; `PlatformEventContractTests` étendu (19 à 32 événements, comptage d'architecture 35 à 48, `patient.admin-action-recorded` `Internal` exclu de la règle « Patient = Personal », test dédié).
- Compliance : agrégat `Consent`, commandes `GrantConsent` / `RevokeConsent`, requêtes `ListMyConsents` / `GetConsentRequirements` (port `IConsentCatalog`, `Consents:CurrentVersions` dans `appsettings.json`), `ConsentsController`, consommateur de `patient.admin-action-recorded` (journal d'audit, `SourcePatient`).
- Migration `20261214092454_ConsentsAndGuardianships` : `consents` (RLS `patient_isolation` activée et forcée ; accès si `patient_id = app.patient_id` ou lien `guardianships` actif du patient courant ; index unique du consentement actif par nature) et `guardianships` (sans RLS : identifiants et nature du lien seulement).
- Routes : `getConsentRequirements` (anonyme), `listMyConsents`, `grantConsent` (`[Idempotent]`), `revokeConsent`. Événements publiés : `compliance.consent-granted`, `compliance.consent-revoked`. Consommés : `patient.admin-action-recorded` et les quatre `patient.dependent-*` ; `patient.account-deleted` n'est volontairement pas consommé (consentements conservés, vérifié par un test d'intégration).
- Files à ajouter aux runbooks de rejeu DLQ : `compliance.patient.admin-action-recorded`, `compliance.patient.dependent-added`, `-guardian-added`, `-updated`, `-removed`.

**Écarts**

1. Nature de consentement inconnue : `400` de validation générique (le contrat ne définit pas de code stable dédié).
2. `openapi.yaml` ne déclare pas `404` sur `grantConsent` ni `403` sur `revokeConsent`, que les handlers renvoient (hors portée, aidant) : à ajouter au contrat puis régénérer les clients Angular et Kiota (point en suspens, voir le compte rendu).
3. `getConsentRequirements` porte `[AllowAnonymous]` et non `[Authorize(Policy = Public)]` : `ContractCoverageTests` l'exige pour `x-policy: POL-100`.
4. Comportements ajoutés : `grantConsent` sur un consentement déjà actif de la même version renvoie l'existant (`201`, aucun événement) ; un consentement actif d'une version périmée est retiré puis remplacé ; `revokeConsent` d'un consentement déjà retiré renvoie `200` sans événement ; `consentsComplete` vaut `false` si aucun texte requis n'est configuré.
5. Projection `guardianships` : deux livraisons concurrentes de la même paire peuvent lever une violation d'unicité ; l'exception est propagée, le message est rejoué (retry puis DLQ). Pas d'`INSERT … ON CONFLICT` brut (alertes Semgrep `csharp-sqli`).

**Validations** : Compliance 43 + 51 + 14 + 11 + 9 tests verts ; Shared 61 + 61 + 134 + 121 + 497 ; Staff (non-régression) 85 + 159 + 65 + 15 + 56 ; `dotnet format` Shared et Compliance propre ; intégration WSL Compliance 23 verts, projection Shared 7 verts.

## Avancement Task 5 : Patient, profil, couvertures, proches

**Livré**

- Domaine : `Patient` étendu ; `Accounts/` (`PatientStatus`, `PatientErrors`, `PhoneNumbers`, `Coverage`, `Dependency`, `DeletionRequest`), `IPatientAccountRepository`. RG-003 (`patient.underage`), RG-005 (`missingFields`), RG-006 (`verified = false`), RG-004 (2 responsables au plus, dernier représentant légal d'un mineur).
- Application : 11 commandes et requêtes avec validateurs et handlers (`UpdateMyPatientProfile`, `GetMyPatientProfile`, `AddDependent`, `AddDependentGuardian`, `UpdateDependent`, `RemoveDependent`, `ListMyDependents`, `RequestAccountDeletion`, `CancelPendingAccountDeletion`, `SupportSearchAccounts`, `SupportGetAccount`, `SupportChangePatientPhone`). Les appels à `IAccessGuard` sont dans les handlers (règle d'architecture 11.A.1).
- Routes (POL-120, sous `api/v1/patients/me`) : `GET`/`PUT` du profil, `GET` des proches, `POST` d'un proche et `POST …/dependents/{id}/guardians` (`[Idempotent]`), `PUT`/`DELETE` d'un proche, `POST deletion-request` (202). Routes héritées `/api/patients` et leurs tests inchangés ; listes figées inchangées.
- `PatientGuardianshipReader` (Patient) remplace `NoGuardianshipReader` et implémente `IsGuardianAsync` et `IsLegalRepresentativeAsync` sur `dependencies`.
- Base : migration `20261214092557_AddPatientAccounts`. Colonnes ajoutées à `Patients` : `Gender`, `Address`, `CommuneCode`, `EmergencyContactName/Phone`, `KeycloakUserId`, `Status`, `DeletionRequestedAt`, `DeletionEffectiveAt` ; tables `Coverages`, `DeletionRequests`, `Dependencies`, `ProcessedIntegrationMessages`. `Patients` sans RLS (routes héritées, synchronisation et tâche la lisent ; **remplacé** au point d'arrêt 2 : voir « Corrections du point d'arrêt 2 »). RLS activée et forcée sur `Coverages` et `DeletionRequests` (`patient_isolation`). `Dependencies` : politique `patient_isolation` = `guardian = app.patient_id OR dependent = app.patient_id OR patient_is_guardian_of(dependent)` ; la fonction `patient_is_guardian_of(uuid)` est `LANGUAGE sql STABLE SECURITY DEFINER SET search_path = public, pg_temp`, propriété du rôle de migration, `EXECUTE` révoqué à PUBLIC et accordé à `healthy_app` ; RLS non forcée sur cette table pour que la fonction (propriétaire) lise hors RLS sans récursion, `healthy_app` y restant soumis.
- Événements publiés : `patient.registered`, `patient.profile-updated`, `patient.dependent-added`, `-guardian-added`, `-updated`, `-removed`, `patient.phone-changed` (Task 6), `patient.deletion-requested`, `-cancelled`, `patient.account-deleted`, `patient.admin-action-recorded`.

**Écarts**

- Le téléphone reste dans la colonne existante `PhoneNumber` (pas de `phone_e164`) ; le statut est stocké en chaînes `Active`, `DeletionPending`, `Deleted`.
- Le téléphone est lu dans le claim `phone_number`, à défaut `preferred_username` (égal au numéro dans le realm ; le realm n'a aucun mapper de téléphone, aucun changement de realm).
- Relation du second responsable : `"other"` par défaut (l'entrée du contrat n'en porte pas) ; ajouter un responsable déjà lié réussit de façon idempotente.
- La recherche du support ne filtre pas sur `Status = 'Active'` : un compte en attente de suppression reste trouvable.
- Aucun indicateur « suppression annulée » dans le contrat (**tranché** au point d'arrêt 2 : `PatientProfile.deletionCancelledAt`).
- Certains tests unitaires ont été écrits après le code (rouge d'abord non strictement respecté pour ceux-là).

## Avancement Task 6 : Patient, synchronisation Keycloak, support, suppression

**Livré**

- Port `IPatientIdentityAdmin` (`SetPatientIdAsync`, `ChangePhoneAsync`, `LogoutAllSessionsAsync`, `DeleteUserAsync`) ; adaptateur HTTP sur l'API d'administration (client `healthy-patient-admin`, `Keycloak:Admin:ClientSecret`, jamais journalisé) et simulateur (`Keycloak:Admin:Provider`).
- Consommateurs de ses propres événements, une file par clé (rejouable depuis la DLQ) : `patient.identity-sync.registered`, `.phone-changed`, `.deletion-requested`, `.account-deleted` (`ProcessedIntegrationMessages` pour l'idempotence).
- Support : vue en lecture seule `support_patient_accounts` (`GRANT SELECT` à `healthy_app`) ; routes `supportSearchAccounts`, `supportGetAccount`, `supportChangePatientPhone` (POL-193) ; téléphone masqué sauf les 2 derniers chiffres ; `409 patient.phone_already_used` ; `patient.admin-action-recorded` (`support-view`, `support-change-phone`).
- Suppression (D10) : refus si seul représentant légal, `deletion_effective_at` = +30 jours, révocation des sessions, annulation à la première requête authentifiée suivante (`CancelPendingDeletionFilter`), tâche de fond horaire `AccountDeletionHostedService` / `DueAccountDeletions` (`FOR UPDATE SKIP LOCKED`, horloge injectée, contexte patient posé par patient), anonymisation, suppression du compte Keycloak sur `patient.account-deleted`.
- Tests d'intégration (WSL, 49 sur 49) : `AccountsApiTests` (profil, mineur, proches, limite de responsables, numéro inconnu indistinguable, dernier représentant, support, 409, outbox), `AccountDeletionTests` (annulation, échéance avec horloge, exécution unique avec deux instances, proches sans autre responsable, synchronisation rejouée), `IdentityAdminKeycloakTests` (CT-13-019 contre l'image du dépôt et `realm-patients.json` : attribut, nom d'utilisateur et téléphone, sessions, suppression, rejeu, indisponibilité et mauvais secret), `PatientRlsIsolationTests` (14, RLS et vue de support). Hôte de test `AccountsApiHost` (API sous `healthy_app`, horloge réglable).

**Écarts et limites**

- Les consommateurs `patient.identity-sync.*` sont testés par appel direct des handlers, pas de bout en bout par RabbitMQ ni par rejeu de la DLQ (**levé** au point d'arrêt 2 : `IdentitySyncBrokerKeycloakTests`).
- Fermeture de sessions : le test vérifie le succès de l'appel et une liste de sessions vide, sans session réelle ouverte (pas de connexion OTP en test) (**levé** au point d'arrêt 2).
- Le claim `patient_id` est vérifié comme attribut Keycloak, pas dans un jeton émis (**levé** au point d'arrêt 2).
- Projets d'intégration : `ci.yml` et `scripts/ci-local/ci-local-wsl.sh` listaient déjà les projets Patient, Compliance et Shared ; aucune modification.
- Contrat : `grantConsent` gagne `404` (`patientId` hors de la portée) ; clients Angular (aucun changement généré) et Kiota (`ConsentsRequestBuilder.cs`, `kiota-lock.json`) régénérés.

## Avancement Task 8 : Notification, SMS (D8)

**Livré**

- **Port `ISmsSender`** (`Healthy.Notification.Application/Sms/`) et `SmsMessage` ; **simulateur Mailpit** `MailpitSmsSender` (`Sms:Provider` = `Mailpit`, défaut ; variable de pile `HEALTHY_SMS_PROVIDER`) : chaque SMS est déposé par SMTP (serveur `Email:Smtp`) avec le destinataire **`<numéro E.164 sans « + »>@sms.seneya.local`** (forme **sans `+`**, choisie parce qu'elle est une partie locale d'adresse toujours valide ; la recherche Mailpit par `to:` fonctionne par sous-chaîne, testée par `MailpitSmsSender.ToRecipientAddress`), objet `SMS`, texte brut. `SimulatorSmsSender` (`Sms:Provider` = `Simulator`, mémoire) pour les tests, refusé en Production. Tout autre fournisseur est refusé au démarrage : **pas d'adaptateur HTTP** (point ouvert 3, limite consignée).
- **Projection `patient_contacts`** : table `PatientContacts` (`Id` = identifiant du patient, `Phone`, `LastEventAt` ; transverse, sans RLS), alimentée par `patient.registered` (aucun SMS de bienvenue) et `patient.phone-changed`, insensible à l'ordre (événement plus ancien ignoré), purgée à `patient.account-deleted`.
- **`sms_log`** : table `SmsLogs` (le DAT nomme `sms_log` ; la convention des tables de Notification est le pluriel en PascalCase, comme `EmailDeliveries`) : `SourceEventId`, `Template`, `Recipient` (clé opaque `<patientId>`, `<patientId>:old`, `<patientId>:new`), `PatientId`, `MaskedPhone` (`+***89`), `Status` (`sent`), `SentAt` ; **aucun texte, aucun numéro en clair** ; index unique `(SourceEventId, Template, Recipient)` (idempotence). Numéro masqué (`MaskedPhone`) dans tous les journaux ; le texte n'est jamais journalisé.
- **Gabarits `fr`, version `1`** (`SmsTemplates`, ASCII, 160 caractères au plus, testés un par un) :
  - `phone-changed-old` (133 caractères) : « Seneya : le numero de telephone de votre compte a ete modifie. Si vous n'etes pas a l'origine de ce changement, contactez le support. »
  - `phone-changed-new` (86) : « Seneya : ce numero est desormais celui de votre compte. Connectez-vous avec ce numero. »
  - `deletion-requested` (119) : « Seneya : la suppression de votre compte est effective le 13/01/2027. Pour l'annuler, reconnectez-vous avant cette date. » (date d'effet `dd/MM/yyyy`)
  - `account-deleted` (67) : « Seneya : votre compte a ete supprime. Merci d'avoir utilise Seneya. »
- **Consommateurs et files** : `notification.patient.registered`, `notification.patient.phone-changed` (SMS à l'ancien **et** au nouveau numéro, RG-080, numéros pris dans l'événement), `notification.patient.deletion-requested`, `notification.patient.account-deleted` (SMS **puis** purge du contact ; rejeu après purge sans effet si le SMS est déjà parti). Idempotence : `SmsLogs` (même `EventId`, deux `MessageId`) et magasin `ProcessedIntegrationMessages`. Échec d'envoi : l'exception remonte (reprise à paliers puis `<file>.dlq`), aucune ligne de `SmsLogs` n'est écrite, le contact n'est pas purgé. Contact absent (`deletion-requested` avant `registered`) : échec transitoire, reprise puis DLQ.
- **Migration** `AddPatientContactsAndSmsLog` (Notification) ; `docker-compose.full.yml` : `Sms__Provider: ${HEALTHY_SMS_PROVIDER:-Mailpit}` (Notification partage déjà `Email__Smtp__Host: mailpit`) ; `.env.example`. Patient et Compliance étaient déjà dans le compose avec `HEALTHY_KC_PATIENT_ADMIN_SECRET`, `Keycloak__Admin__*` et le job de migrations (les neuf services).
- **Tests** (hors intégration, Notification : 168 au total) : Application (`SmsTemplatesTests`, `SmsDispatcherTests`, `SmsEventHandlersTests`), Domain (`PatientContactTests`), Infrastructure (`SmsInfrastructureTests`, `SmsConsumedEventsContractTests`) ; intégration (WSL, `SmsConsumersTests`, 6) : projection sans SMS de bienvenue, SMS aux deux numéros avec événement livré deux fois, suppression demandée, suppression effective puis purge, contact manquant, **reprise puis DLQ** quand le fournisseur est indisponible. Cahier : CT-13-020 et CT-13-022 mis à jour avec les noms exacts. `RUNBOOKS.md` : section « Comptes patients : SMS simulés et files de rejeu » (lecture dans l'API de Mailpit, requête de `SmsLogs`, files `patient.identity-sync.*`, `compliance.patient.*`, `notification.patient.*`).

**Écarts et limites**

- Les tests ont été écrits avec l'implémentation, sans phase rouge séparée (nouvelle fonctionnalité sans code préexistant ; le premier passage les a trouvés verts).
- **Pas d'adaptateur HTTP d'agrégateur** ; en Production, `Sms:Provider=Mailpit` reste accepté (c'est un dépôt SMTP, aucun SMS réel ne part) : tant qu'aucun agrégateur n'est branché, aucun patient ne reçoit de SMS en production. À reprendre avec le contrat de l'agrégateur.
- `sms_log` ne trace que les envois réussis (`Status` = `sent`) ; un échec est journalisé (numéro masqué) puis repris ou placé en DLQ, sans ligne `failed` (elle casserait l'unicité utilisée pour l'idempotence).
- `sms_log` conserve l'identifiant du patient et le numéro masqué après la purge du contact (preuve d'envoi, aucune donnée directement identifiante).
- Le premier passage WSL a révélé une course dans mon propre test (`Given_DeletionRequested_When_EventDeliveredTwice_…`) : les compteurs d'acquittement de la console RabbitMQ sont échantillonnés et peuvent précéder l'effet ; les tests attendent maintenant l'effet en base ou dans le simulateur (`EventuallyAsync`) avant d'asserter.

## Avancement Task 9 : Gateway et parcours E2E

**Livré**

- **Gateway** (`appsettings.json`) : `patients-v1` (`/api/v1/patients/{**catch-all}` vers `patient-api`, déjà présente), nouvelles routes `consents-v1` (`/api/v1/consents/{**catch-all}` vers `compliance-api`) et `support-accounts-v1` (`/api/v1/support/accounts/{**catch-all}` vers `patient-api`, plus spécifique que `support-v1` de Staff). Tests : `PlatformRoutingTests` (trois cas de plus), `SupportRoutingTests.Given_PatientAccountPath_When_Proxying_Then_TheOwningServiceAnswers` (trois vrais backends, six cas). `ContractCoverageTests` de la Gateway ne porte que `legacy-endpoints.txt` : non concerné.
- **Route anonyme `consents-requirements-v1`** (`/api/v1/consents/requirements`, `"AuthorizationPolicy": "anonymous"`, plus spécifique que `consents-v1`) : `getConsentRequirements` est anonyme (POL-100) mais la Gateway refusait `401` toute requête sans jeton (la politique par défaut de YARP s'applique aux routes sans politique) ; découvert par le premier passage E2E, corrigé ici ; test `Given_ConsentRequirementsRoute_When_ReadingProxyConfiguration_Then_ItIsAnonymousAndOtherConsentRoutesAreNot`. **Constat hors tâche** : les routes publiques de Directory (`/api/v1/directory/*`, anonymes au contrat) répondent aussi `401` par la Gateway (vérifié sur `/api/v1/directory/referentials/commune`) ; non modifié ici, à traiter avant les écrans publics (itération 14).

- **E2E** (`Healthy.E2E/tests/Healthy.E2E.Tests/PatientAccountE2ETests.cs`, 3 tests ; `PatientOtpLogin` étendu par ajouts : `SignInWithTokensAsync`, `RefreshAsync`) : voir CT-13-021 du cahier pour les noms exacts et le parcours. Les tests E2E existants sont inchangés. Numéros : `PatientOtpLogin.NewPhoneNumber()` (`+225` plus dix chiffres aléatoires), uniques par exécution, au lieu de `+225 07 00 00 00 xx` (collisions sur l'unicité du téléphone entre deux exécutions sur la même pile).
- `docker-compose.full.yml` : Patient et Compliance démarrés avec ce qu'il faut (`HEALTHY_KC_PATIENT_ADMIN_SECRET`, `Keycloak__Admin__*`, migrations, adresses de cluster de la Gateway) ; seule la configuration SMS de Notification a été ajoutée (Task 8).

**Écarts**

- Les tests de routes de la Gateway ont été écrits avec les routes (pas d'état rouge intermédiaire). Le test E2E est écrit avant la pile complète mais n'a pas été observé rouge.
- Le premier passage E2E sous WSL a échoué sur trois hypothèses du test (pas du code) corrigées ensuite : (1) route anonyme de la Gateway (ci-dessus) ; (2) un numéro tronqué est refusé `400` (E.164 invalide) et non « aucun résultat » : le test vérifie `400` puis `200` sans résultat pour un numéro valide inconnu (recherche exacte, RG-019) ; (3) le retrait du seul représentant légal d'un mineur est refusé `409 patient.last_legal_representative` : le test ajoute un second représentant légal (second compte inscrit, `addDependentGuardian` par numéro, D3) avant le retrait, puis demande la suppression ; la réponse de `supportChangePatientPhone` ne porte que le numéro masqué.
- **Résultats (WSL, 14/12/2026)** : pile complète reconstruite (`docker compose -f docker-compose.yml -f docker-compose.full.yml up -d --build`) ; `dotnet test Healthy.E2E/Healthy.E2E.slnx` : **31 sur 31** (28 existants inchangés et 3 nouveaux) ; `dotnet test Healthy.Notification/Healthy.Notification.slnx --filter "Category=Integration"` : **48 sur 48** ; Gateway hors intégration : 72 sur 72.

## Validations du point d'arrêt 2

Voir le compte rendu (nombres de tests par solution et passe WSL).

## Corrections du point d'arrêt 2

Trois corrections décidées par l'utilisateur au point d'arrêt 2 (14/12/2026) ; les tâches 4 à 7 restent non commitées, ces corrections les complètent.

**Décision de l'utilisateur (14/12/2026)** : le paramètre de session nommé `app.patient_system` (portée `IPatientSystemAccess`, quatre motifs fermés, tests d'architecture) est **accepté** pour l'accès système à `Patients`, sans second rôle PostgreSQL (écart 1 ci-dessous levé).

### Correction 1 : bandeau « suppression annulée » (D10)

- Contrat d'abord : `PatientProfile.deletionCancelledAt` (`string`, `date-time`, nullable, `readOnly`) dans `openapi.yaml` ; clients Angular (`patient-profile.ts`) et Kiota (`PatientProfile.cs`, `kiota-lock.json`) régénérés. D10 mis à jour dans le plan (une ligne à l'historique) et CT-13-011 dans le cahier.
- Patient : colonne `Patients.DeletionCancelledAt`, posée par `Patient.CancelDeletion` (dernière annulation conservée, effacée par `Anonymise`), exposée par `ToProfile` donc par `getMyPatientProfile` et par les autres réponses de profil. Migration **nouvelle** `20261214101050_AddDeletionCancelledAt` (générée par `dotnet ef`) : la migration `AddPatientAccounts` n'est commitée nulle part, mais elle n'a pas été amendée afin de ne pas toucher à son `Designer` ; le même jeu de migrations s'applique donc à toute base déjà migrée pendant le développement.
- Tests : domaine (`Given_PendingDeletion_When_Cancelling_Then_ActiveAgain` étendu, `Given_ActivePatientNeverCancelled_…`, `Given_CancelledThenRequestedAgain_…`) ; intégration `AccountDeletionTests` (date absente avant, présente après la reconnexion).

### Correction 2 : `Patients` sous RLS activée et forcée (refus de l'écart par l'utilisateur)

Migration **nouvelle** `20261214101142_PatientsRowLevelSecurity` (SQL dans `RlsSql`, inverse dans `RevokeSql`). Inventaire des accès à `Patients` (code et SQL) et mécanisme retenu pour chacun :

| Chemin d'accès | Mécanisme |
| --- | --- |
| Routes `self` `/patients/me` (profil, couvertures, suppression, annulation à la reconnexion) | Politique `patient_self_or_guardian` : `Id = app.patient_id` **ou** `KeycloakUserId = app.keycloak_user_id`. La seconde variable est posée à chaque ouverture de connexion par `PatientAccountRlsInterceptor` depuis le `sub` du jeton validé (`ICurrentUser.Subject`) : seule clé connue avant la résolution de l'identifiant. Création au premier appel (`updateMyPatientProfile`) : couverte par le `WITH CHECK` de la même politique (la ligne porte le `sub` de l'appelant ; un autre `sub` est refusé `42501`). |
| Proches (lecture, modification, `listMyDependents`, `updateDependent`, `removeDependent`) | Même politique, par `patient_is_guardian_of("Id")` (fonction de la migration précédente, `SECURITY DEFINER`, lit `Dependencies` hors RLS) : un responsable (ou co-responsable) lit et modifie la fiche de son proche ; le patient B ne lit ni ne modifie celle d'un proche de A. |
| `addDependent` (création de la fiche du proche puis du lien) | Politique `patient_dependent_creation` (`FOR INSERT`) : `KeycloakUserId IS NULL` et un contexte patient présent. Le lien est créé dans la même transaction ; l'ordre des écritures est donc **indifférent** (testé dans les deux ordres). La personne créée n'est ensuite lisible que de ses responsables. Sans contexte, ou avec un `sub`, l'insertion est refusée. |
| `addDependentGuardian` et contrôles d'unicité du téléphone (`409`) | Fonction `patient_find_active_account_by_phone(text) RETURNS uuid` (`SECURITY DEFINER`, `STABLE`, `search_path` fixé, `EXECUTE` à `healthy_app` seulement) : identifiant du **seul** compte actif (identité liée, statut actif, non supprimé) de ce numéro, rien d'autre. `IPatientAccountRepository.FindActiveAccountByPhoneAsync` (renvoyait une fiche) devient `FindActiveAccountIdByPhoneAsync` (renvoie un `Guid?`) ; `IsPhoneUsedByAnotherActiveAccountAsync` utilise la même fonction. La réponse `404` indistinguable de D3 est conservée (test existant vert). |
| Compteur de numéros de patient (`NextPatientNumberAsync`) | Découvert à l'inventaire : l'initialisation du compteur annuel lisait `MAX(PatientNumber)` sur toute la table, ce que la RLS aurait réduit aux fiches du patient (collision sur l'index unique). Fonction `patient_max_number_sequence(text, integer) RETURNS integer` (`SECURITY DEFINER`, entier seul) ; `PatientRepository` l'appelle. Testé : `Given_LegacyPatientsAndAYear_When_AnAccountIsCreated_…`. |
| Routes héritées `/api/patients` (personnel) | Portée système nommée `PatientSystemReason.LegacyStaffRoutes`, ouverte par `LegacyStaffSystemAccessFilter` (filtre d'action posé par `[ServiceFilter]` sur `PatientsController` seulement, donc **après** l'autorisation `RequireReceptionistOrAbove`). |
| Consommateurs `patient.identity-sync.*` | Portée `IdentitySynchronisation`, ouverte par les deux handlers qui lisent une fiche (`phone-changed`, `deletion-requested`) ; `registered` n'accède pas à la base ; `account-deleted` lit `DeletionRequests` sous le contexte du patient (inchangé). |
| `supportChangePatientPhone` | Portée `SupportPhoneChange`, ouverte par le handler seul (lecture et écriture de la fiche d'un compte quelconque, après POL-193). |
| Tâche de suppression | Portée `AccountDeletionTask` pour la **liste** des comptes échus (`DueAccountDeletions.ListDueAsync`) ; chaque patient est ensuite traité sous son propre contexte (`app.patient_id`). Correction induite : `AccountDeletionProcessor` enregistre l'anonymisation des proches **avant** le retrait des liens (une fiche de proche n'est écrivable que tant que le lien existe) ; test `Given_SoleDependent_When_Processing_Then_TheDependentIsSavedBeforeItsLinkIsRemoved`. |
| Vue `support_patient_accounts` et fonctions `SECURITY DEFINER` sous `FORCE` | `FORCE` soumet aussi le propriétaire (rôle de migration), et la vue (non `security_invoker`) comme les fonctions s'exécutent avec ses droits. Politique `patient_owner_read` (`FOR SELECT TO CURRENT_USER USING (true)`, créée par le rôle de migration) : seul le propriétaire lit tout ; les services ne l'utilisent jamais. La vue reste lisible par `healthy_app` sans contexte (test dédié). |
| `IGuardianshipReader` (`PatientGuardianshipReader`) | Ne lit que `Dependencies` : aucun accès à `Patients`, inchangé. |
| Consommateurs MedicalRecords et Notification des événements `patient.*` | Ne lisent pas la base de Patient (événements seulement) : inchangés ; leurs tests d'intégration sont verts. |

**Mécanisme d'accès système retenu** (pas de second rôle de base de données : voir « Écarts ») : variable de session `app.patient_system = 'on'`, posée à chaque ouverture de connexion par `PatientAccountRlsInterceptor` **uniquement** quand `IPatientSystemAccess.IsActive` (`AsyncLocal` du flux, singleton `PatientSystemAccess`), c'est-à-dire dans un bloc `using (access.Begin(PatientSystemReason.…))`. Jamais active par défaut. Motifs : liste fermée `LegacyStaffRoutes`, `IdentitySynchronisation`, `SupportPhoneChange`, `AccountDeletionTask`. Politique `patient_system_access` (`USING` et `WITH CHECK` sur `app.patient_system = 'on'`). Preuve qu'aucun autre chemin ne l'ouvre : `PatientSystemAccessArchitectureTests` (types Application : les trois handlers ; Infrastructure : `DueAccountDeletions`, implémentation, intercepteur, enregistrement ; Api : le filtre, porté par `PatientsController` seul et jamais par le contrôleur `/me` ; Domain : aucun ; liste des motifs figée) et `PatientSystemAccessTests` (inactif par défaut, imbrication, fermeture, isolement par flux) ; `PatientsRlsAccessPathsTests` vérifie en base que la variable n'est `on` que dans le bloc.

**Fonctions SQL** : `patient_find_active_account_by_phone(text)`, `patient_max_number_sequence(text, integer)` (nouvelles) et `patient_is_guardian_of(uuid)` (tâche 5). **Politiques de `Patients`** : `patient_self_or_guardian`, `patient_dependent_creation`, `patient_system_access`, `patient_owner_read`.

**Tests ajoutés** : `PatientsTableRlsTests` (12 : lecture et écriture croisées entre A, B et un proche de A, sub seul, premier appel et `WITH CHECK`, création d'un proche dans les deux ordres, insertion sans contexte, responsables d'un proche, recherche par téléphone limitée à un identifiant, séquence maximale, portée système, vue de support sous `FORCE`, RLS activée et forcée avec les quatre politiques) ; `PatientsRlsAccessPathsTests` (4 : routes héritées sous `healthy_app`, compteur annuel, routes `/me` croisées avec un proche, portée système en base) ; `PatientSystemAccessArchitectureTests` (7) ; `PatientSystemAccessTests` (4) ; unitaires : ouverture des portées par les handlers (`DeletionSupportAndIdentityTests`), ordre d'enregistrement de la suppression ; `PatientDatabase` accepte `keycloakUserId` et `system` pour poser les variables.

### Correction 3 : tests manquants de CT-13-019

Réalisés par un fork, uniquement des tests (`IdentitySyncBrokerKeycloakTests`, `TcpProxy`, `OtpBrowser`, variables du conteneur Keycloak de test dans `PatientKeycloakFixture`) :

- `Given_PatientRegisteredOnTheBroker_When_TheConsumerRuns_Then_PatientIdIsInKeycloakAndInTheNextIssuedToken` : jeton émis par le parcours OTP sans `patient_id`, `PUT /me`, `patient.registered` par l'outbox puis RabbitMQ réel, attribut posé dans Keycloak, nouveau jeton **réellement émis** porteur du claim.
- `Given_RealSessionAndPhoneDeletionEvents_When_ConsumersRun_Then_PhoneChangesSessionIsClosedAndKeycloakAccountIsDeleted` : session ouverte, changement de numéro par le support, jeton de rafraîchissement refusé, demande de suppression, échéance (horloge), suppression du compte Keycloak ; quatre consommateurs, files mortes vides.
- `Given_RealSession_When_LogoutAllSessionsIsCalled_Then_TheRefreshTokenIsRefusedAfterHavingWorked` : rafraîchissement accepté, puis refusé (`invalid_grant`) après `LogoutAllSessionsAsync`, session réelle ouverte avant.
- `Given_KeycloakDown_When_RegisteredIsConsumed_Then_RetriedThenDeadLetteredAndReplayedFromTheDlqAppliesTheEffectExactlyOnce` : Keycloak coupé (relais TCP), reprise puis file `patient.identity-sync.registered.dlq` ; Keycloak rétabli, rejeu depuis la DLQ : effet appliqué une fois (1 lecture et 1 écriture vues par le relais) ; deux rejeux supplémentaires sans appel de plus.
- Parcours OTP : simulateur de SMS activé **sur le conteneur de test seulement** (`KC_SPI_SMS_SENDER_PROVIDER=simulator`, `KC_SPI_SMS_SENDER_SIMULATOR_ENABLED=true`, plafond par adresse relevé), comme `docker-compose.yml` ; `realm-patients.json` inchangé, aucun flux activé dans le realm de production.
- Limites : le test de la DLQ remplace les paliers de reprise par une reprise à 200 ms (les paliers par défaut, 5 s, 30 s, 2 min, le rendraient trop long) ; « une seule fois » est prouvé par le comptage des appels HTTP du relais, l'adaptateur ne réécrivant pas une valeur déjà à jour ; les files `patient.identity-sync.*` ont des noms fixes, nettoyés avant et après chaque test, seul l'exchange est unique (`MessagingTestNames`, jamais `healthy.exchange`).
- CT-13-019 mis à jour dans le cahier (noms exacts).

### Écarts et décisions

1. **Pas de second rôle de base de données** (contrairement au rôle système de Directory, itération 12) : Directory protégeait deux vues en lecture seule ; ici les chemins système doivent lire et écrire `Patients` entièrement (routes héritées, synchronisation, support), ce qu'un second rôle ne borne pas mieux qu'une politique, tout en exigeant un rôle, un secret, une chaîne de connexion et un second `DbContext` par chemin. Le paramètre de session posé par une portée nommée, avec tests d'architecture, est l'option que l'utilisateur a prévue en l'absence d'équivalent. Risque résiduel : un code qui écrit directement `set_config('app.patient_system', …)` ; la relecture couvre ce cas, et le test d'architecture empêche toute nouvelle classe de dépendre du port.
2. Les migrations `AddDeletionCancelledAt` et `PatientsRowLevelSecurity` sont nouvelles ; `AddPatientAccounts` n'est pas amendée (voir correction 1).
3. `FindActiveAccountByPhoneAsync` renommé `FindActiveAccountIdByPhoneAsync` (type de retour `Guid?`) : changement de port du domaine, limité à Patient.
4. `AccountDeletionProcessor` effectue deux `SaveChanges` dans la transaction de la source des suppressions (ordre imposé par la RLS).
5. Le `sub` d'un professionnel (realm `professionals`) est aussi posé dans `app.keycloak_user_id` sur les routes héritées ; il ne correspond à aucun `KeycloakUserId` de patient (identifiants distincts par realm) et ces routes passent de toute façon par la portée système.
6. Les tests Patient sous `PatientApiFactory` (routes héritées, base administrateur) ne sont pas soumis à la RLS ; les routes héritées sont donc aussi exercées sous `healthy_app` par `PatientsRlsAccessPathsTests`.

## Corrections du point d'arrêt 3

Deux corrections décidées par l'utilisateur au point d'arrêt 3 (14/12/2026) ; les tâches 8 et 9 restent non commitées.

### Correction 1 : `Sms:Provider=Mailpit` refusé en Production

- **Règle** : en environnement `Production`, `Sms:Provider` vaut `Mailpit` (y compris par défaut, la clé étant absente) ou `Simulator` : Notification refuse de démarrer (`InvalidOperationException`, message `Sms:Provider 'Mailpit' is not allowed in the Production environment.`), comme le simulateur de stockage ou d'administration Keycloak à l'itération 12. Développement et recette k3s (non Production) sont inchangés.
- **Test** (rouge puis vert) : `Given_ProductionEnvironment_When_SmsProviderIsMailpit_Then_StartupFails` (cas `Mailpit` et clé absente), `SmsInfrastructureTests`.
- **Conséquence** : tant qu'aucun adaptateur d'agrégateur n'existe, Notification ne démarre pas en Production avec les SMS ; documenté dans `docs/RUNBOOKS.md` (« Comptes patients : SMS simulés »).

### Correction 2 : routes anonymes du contrat refusées en `401` par la Gateway (anomalie de l'itération 12)

- **Constat** : un appel sans jeton à une route publique de Directory (`GET /api/v1/directory/search`, `.../professionals/{id}`, `.../establishments/{id}`, `.../referentials/{kind}`) par la Gateway recevait `401`, alors que le contrat les déclare anonymes (POL-100, `security: []`).
- **Cause** : la Gateway applique la politique de repli `RequireAuthenticatedUser` à toutes les routes proxy ; la route `directory-v1` (`/api/v1/directory/{**catch-all}`) n'avait pas `AuthorizationPolicy: anonymous` (comme `consents-requirements-v1` ajoutée à la Task 9). Passée inaperçue à l'itération 12 : aucun test ne comparait la configuration de la Gateway au contrat.
- **Inventaire** des opérations anonymes de `openapi.yaml` : 4 de Directory, `GET /api/v1/consents/requirements` (déjà corrigée), et `GET /api/v1/slots`, `GET /api/v1/coverage/catalog`, `POST /api/v1/payments/webhooks/{provider}` dont les services n'existent pas encore (aucune route de Gateway : liste `NotYetRouted` du test, à vider à leur livraison).
- **Correction** : quatre routes anonymes dédiées, `GET` seulement et plus spécifiques que `directory-v1` (qui reste protégée) : `directory-search-v1`, `directory-professionals-public-v1`, `directory-establishments-public-v1`, `directory-referentials-public-v1` (`/api/v1/directory/referentials/{kind}` : le détail `/{kind}/{code}`, protégé, reste sur `directory-v1`).
- **Tests** : `AnonymousRoutesContractTests` (Gateway, dérivé de `openapi.yaml`) : `Given_AnonymousOperationsOfTheContract_...Then_EachRouteIsAnonymous` (rouge avant correction : 4 échecs), `Given_ProtectedOperationsOfTheContract_...Then_NoAnonymousRouteServesThem`, `Given_AnonymousRoutesOfTheGateway_...Then_EachOneIsBackedByAnAnonymousOperation`. E2E (`GatewayE2ETests`) : `Gateway_AnonymousContractRoute_WithoutToken_IsNotRefusedWith401` (5 routes) et `Gateway_ProtectedDirectoryRoute_WithoutToken_IsStillRefusedWith401`.
- **Écart** : `search`, `getDirectoryProfessional` et `getDirectoryEstablishment` (fiches publiques) ne sont pas encore implémentées dans Directory (le service répond lui-même `401`, politique de repli, sur ces chemins) : leurs routes de Gateway sont posées et couvertes par le test du contrat, mais le cas E2E n'appelle que les routes anonymes implémentées (`referentials/{kind}`, `consents/requirements`).
- Anomalie ajoutée au registre de l'itération 12 (`recette/iteration-12.md`, « Anomalies »).

## Task 10 : écrans du web patient

**Livré** : features `onboarding` (profil puis consentements, refus de l'âge côté client et serveur, rafraîchissement du jeton jusqu'au claim `patient_id`, borné à 30 s), `profile` (bandeau `missingFields`, commune de `listReferentials`, couverture « non vérifiée » en section de `/profile`), `dependents` (ajout, modification, retrait, second responsable par téléphone), `consents` (aidant en lecture seule), `account-deletion` ; gardes `registrationGuard` et `onboardingGuard` ; bandeau « suppression annulée » une fois par date (`localStorage`, clé `hy.patient.deletionCancelledShown`) ; signal `AuthService.patientId`. Traductions `errors.patient.*` et `errors.compliance.*` (`fr`, `en`) et clés équivalentes des `ErrorMessages*.resx` (`ErrorCatalogSyncTests` vert). Tests : 147 (patient-web), 262 (shared) ; couverture patient-web : lignes 98,82 %, branches 100 %. **Seuil** (`angular.json`) : lignes 92 à 98, branches 100 maintenu.

**Écarts** : couverture en section de `/profile` et non en page ; helpers (`ActionFeedback`, fil d'Ariane) copiés de pro-portal et non mutualisés ; relations proposées `child`, `parent`, `spouse`, `other` (le contrat les laisse libres) ; composants d'écran écrits avec leurs specs sans passage rouge intermédiaire.

## Task 11 : application Patient et REV-11-008

**Livré** : `BearerTokenHandler` rafraîchit avant expiration (marge 30 s) ou sur `401`, une seule fois, puis rejoue la requête (corps, en-têtes, `Idempotency-Key`) ; `SessionService` verrouille le rafraîchissement ; `JwtClaims`. Tests : `BearerTokenHandlerTests.Given_ExpiredAccessToken_When_Sending_Then_RefreshedOnceAndRetried`, `Given_SecondUnauthorized_When_Sending_Then_NoThirdAttempt`. Pages Profil, Inscription, Proches, Consentements, Suppression (styles `Hy…`, bandeaux hors `ScrollView`), ViewModels testés (Core.Tests : 218, ArchitectureTests : 21 dont `MauiXamlRuntimeTests`). Couverture `Mobile.Core` 98,1 %, **seuil 97 à 98**. **APK Release : 33 174 902 octets (31,6 Mio)**, budget de 40 Mo tenu ; aucun trafic en clair dans le manifeste.

**Écarts** : le Debug interprète le XAML et n'a pas vu une liaison `Picker.ItemsSource` sur liste en lecture seule que le Release refuse (corrigée par `ReadOnlyCollection`) ; `TranslateKeyConverter` étendu (préfixe de clé par `ConverterParameter`) ; genre `female`/`male` et relations libres côté serveur ; `Healthy.Mobile.Pro` non construit ici (à confirmer par la CI) ; `mobile-ios.yml` non déclenché.

## Task 12 : Support du back-office pour les comptes patients

**Livré** : `SupportPatientSearchComponent` dans la page `/support` : recherche E.164 guidée (aide, erreur de format sans appel, état « aucun résultat », `400` traduit), fiche avec téléphone masqué, changement de numéro (formulaire à la demande, `identityCheck` obligatoire, confirmation explicite, `409 patient.phone_already_used` traduit dans le formulaire). Menu Support déjà conditionné par `RequireSupport` (test existant d'`admin-shell`). 324 tests ; couverture lignes 91,45 %, branches 77,87 %. **Seuil** (`angular.json`) : lignes 89 à 91, branches 75 à 77.

**Écarts** : section dans la page et non onglet (préserve les tests existants) ; pas d'indicateur de chargement distinct (bouton désactivé). Les seuils web sont dans `angular.json` ; `.github/coverage-thresholds.json` ne porte que `Mobile.Core` (97 à 98) : aucun seuil n'a baissé.

## Corrections du point d'arrêt 4

### Correction 1 : la redirection vers les consentements ne joue qu'à la fin d'inscription (D4)

**Décision de l'utilisateur** : seule l'absence **d'historique** des consentements `terms_of_use` et `data_processing` renvoie à `/onboarding/consents` ; un patient qui en a retiré un après l'inscription (`consentsComplete = false`, historique présent) garde l'accès au profil, aux proches, aux consentements et à la suppression, avec un bandeau.

**Faisabilité** : `listMyConsents` renvoie l'historique complet, retirés compris (description de l'opération et champ `revokedAt` de `Consent`) : aucune modification de `openapi.yaml`.

**Correction** (`patient-web`) : `PatientSession.consentsEverGranted` (les deux natures présentes dans `items`, ou `consentsComplete` vrai) ; `complete` et les gardes (`registrationGuard`, `onboardingGuard`) s'appuient sur lui ; `consentsWithdrawn` (inscription terminée et `consentsComplete` faux) pilote un bandeau d'avertissement de la coque (`shell.consentsWithdrawn.*`, `fr` et `en`, composant `app-ui-notice`, rôles de la charte, lien vers `/consents`). Tests rouges d'abord : `registration.guard.spec` (retiré après inscription : non redirigé), `patient-session.spec` (jamais accordé, retiré, une seule nature), `shell.component.spec` (bandeau avec lien, absence de bandeau). Le pas-à-pas de CT-13-003 (étape 4) et de CT-13-009 est complété dans la recette.

**Application Patient** : aucune modification. Sa seule redirection vers l'inscription (`ProfilePage`, `AccountPage`) est déclenchée par l'absence de profil (`404`), jamais par l'état des consentements ; le retrait d'un consentement n'y redirige donc pas, et `ConsentsPage` affiche déjà `consents.incomplete` (`IsIncomplete`). Pas de bandeau ajouté sur les autres pages du compte (hors du périmètre demandé : pas de redirection à corriger).

### Mobile : reprise d'une inscription interrompue (point d'arrêt 5, lot de la Task 13)

**Constat.** Dans l'application Patient, une inscription interrompue entre le profil et les consentements ne ramenait jamais à l'étape des consentements, alors que le web le fait et que D4 l'exige. La conclusion de la correction 1 (« application Patient : aucune modification ») était donc fausse pour ce cas : seule la redirection sur retrait d'un consentement était correcte.

**Correction.** Le service `RegistrationGate` (Core, `Patients/RegistrationGate.cs`) évalue l'étape d'inscription : profil absent (`404`, inscription à faire), consentements jamais accordés, inscription complète, ou indéterminé (erreur serveur, aucune redirection). « Jamais accordés » : le profil existe et l'historique de `listMyConsents` ne contient ni `terms_of_use` ni `data_processing`, retirés compris ; un consentement **retiré** après l'inscription ne redirige donc pas (règle du web). L'évaluation a lieu après la connexion (page Compte) et à l'ouverture des pages Profil, Proches et Consentements (les siens) ; la page de suppression de compte n'est volontairement pas contrôlée. La redirection mène à `onboarding?step=consents` : `OnboardingViewModel.ResumeAtConsentsAsync` charge les textes en vigueur et ouvre l'étape des consentements, le profil étant déjà créé.

**Tests.** 7 tests (`RegistrationGateTests`), écrits d'abord en rouge (types absents) : profil absent, aucun consentement, autres natures seulement, consentements accordés, consentements retirés (pas de redirection), erreur serveur (pas de redirection), reprise du ViewModel à l'étape des consentements. `Healthy.Mobile.Core.Tests` 225/225 ; `Healthy.Mobile.ArchitectureTests` 21/21 ; `dotnet format Healthy.Mobile/Healthy.Mobile.slnx --verify-no-changes` vert ; `dotnet build Healthy.Mobile/src/Healthy.Mobile.Patient -f net10.0-android -c Release` vert (0 erreur, 24 avertissements NU1608 AndroidX préexistants, 4 min).

## Task 13 : environnement de recette k3s et déploiement continu (D13 à D15)

**Statut : images, manifestes, scripts, job `k8s` livrés ; cluster k3s installé par l'utilisateur (v1.37.3+k3s1, WSL, systemd) puis déploiement réalisé par l'agent le 14/12/2026 : Job de migrations terminé, smoke test vert, restauration d'un pod constatée. Flux non amorcé (action GitHub, utilisateur).** Durée : construction des 16 images sous WSL (premier passage, cache froid, quelques minutes par image) ; premier `apply` à 17:58, **déploiement redéployé** après correctifs (18:07:49 `apply`, **18:10:35 tous les pods prêts et Job de migrations terminé, soit 2 min 46 s** images déjà construites, import compris ; migrations : 29 s) ; smoke test vert à 18:10 ; suppression d'un pod `patient-api` à 18:10:47, nouveau pod prêt à 18:11:02 (**15 s**) et smoke test de nouveau vert. Le déploiement continu depuis `develop` (CT-13-026, partie 1) reste à prouver après la fusion.

### Step 1 : images web

`patient-web` et `pro-portal` : Dockerfile sur le modèle de `backoffice` (nginx-unprivileged, utilisateur 101, base épinglée par digest), configuration d'exécution `window.__env` générée au démarrage par `40-env.sh` (`PATIENT_WEB_*`, `PRO_PORTAL_*` : URL de la Gateway, activation, autorité, realm, client Keycloak), `/health/live`, repli SPA. Ajout à `images.yml` (scan Trivy et publication) et à `docker-compose.full.yml` (ports 4201 et 4202, alignés sur les URI de redirection des realms). Vérifié sous WSL : construction, démarrage (`docker run` isolé, la pile `hs-it` n'a pas été touchée), page, santé, `/env.js`, utilisateur non root ; `docker compose config` valide. Écart : démarrage par `docker run` et non par `compose up` dans le projet `hs-it` (contexte de build à resynchroniser) ; Trivy non rejoué en local (CI seulement).

`images.yml` publie aussi **`migrations`, `keycloak` et `minio`** (16 composants : 9 API, la Gateway, 3 applications web, `migrations`, `keycloak`, `minio`) : les manifestes de recette les référencent (`ghcr.io/shaykh/healthy-*`) et Flux les suit (16 `ImageRepository`) ; le contexte de construction de MinIO est `./docker/minio` (champ `context` de la matrice, défaut `.`). Écart : `migrations` n'était volontairement pas publiée jusque-là.

### Step 2 : manifestes Kustomize, Flux et CI

- `deploy/k8s/base/` (un dossier par composant : PostgreSQL PostGIS en `StatefulSet` à un réplica, RabbitMQ, Redis, Keycloak, MinIO, Mailpit, Job de migrations, 9 API, Gateway, `backoffice`, `patient-web`, `pro-portal`, NetworkPolicies, configuration) et `deploy/k8s/overlays/recette/` (images par digest, hôtes, Ingress Traefik TLS). **Images du projet : digests de substitution `sha256:000…` (aucune image publiée) que Flux remplace** ; images tierces : digests de `docker-compose.yml`.
- **Realms de recette** générés par `deploy/scripts/build-recette-realms.py` (realms de développement inchangés) : aucun utilisateur de développement, pas de client `healthy-e2e`, redirections en hôtes de recette, `sslRequired=external` ; trois comptes de recette dans `professionals` (`recette-admin`, `recette-verifier`, `recette-support`, mot de passe `HEALTHY_RECETTE_PASSWORD`).
- **Environnement `Staging`**, jamais `Production` (Mailpit et simulateurs refusés en Production) ; contrôlé par `validate-k8s.sh`.
- **Émetteur Keycloak** : `KC_HOSTNAME=https://auth.recette.seneya.local` (navigateur) ; pods : métadonnées sur `http://keycloak:8080`, émetteur repris des métadonnées (même modèle que Compose, D24) ; ni CoreDNS ni `hostAliases`. `trusted-proxies` de l'authenticator : `10.42.0.0/16` (réseau des pods k3s, où tourne Traefik) ; plafond par adresse relevé à 200 par heure en recette.
- **Migrations avant les services sans accès à l'API Kubernetes** : Job à trois étapes (témoin `public.healthy_migrations_done`), `initContainer wait-for-migrations` sur chaque service ; Kustomization Flux en `force: true` (un Job est immuable).
- Sondes `/health/live` et `/health/ready`, requêtes et limites, `securityContext` non root (`seccompProfile`, `capabilities.drop: ALL`), Pod Security `baseline` en `enforce` et `restricted` en `warn`, NetworkPolicies (refus par défaut, DNS, Traefik vers les seuls pods exposés, un label `uses-*` par dépendance, Gateway vers les API).
- **Flux** (`deploy/k8s/flux/`) : deux sources Git de la branche `deploy/recette` (lecture pour la Kustomization, écriture pour l'automatisation d'images seule), 16 `ImageRepository` et `ImagePolicy` (étiquette mobile `develop`, `digestReflectionPolicy: Always`), `ImageUpdateAutomation` poussant **sur `deploy/recette`**. Pas de `flux bootstrap`.
- Scripts : `install-tools.sh`, `validate-k8s.sh`, `create-secrets-recette.sh` (fichier `deploy/secrets.recette.env` ignoré par git, exemple versionné), `create-tls-recette.sh`, `smoke-recette.sh`, `deploy-local-images.sh` (premier déploiement non versionné), `build-recette-realms.py`.
- **CI** : job `k8s` de `ci.yml` (`install-tools.sh kustomize kubeconform`, `validate-k8s.sh`, sans action tierce), sortie `k8s` de `detect-changes.sh` (`deploy/`, `docker/keycloak/`, `docker/postgres/`) et ses tests ; `ci-local` rejoue le job `k8s` dans la passe WSL ; `.gitignore` et `.gitattributes` (`deploy/**` en LF).
- **Validations** (sous WSL, outils installés dans `~/.local/bin` : kubectl v1.37.4, kustomize v5.8.3, kubeconform v0.8.0, flux 2.10.2, sommes SHA-256 épinglées) : `validate-k8s.sh` vert (63 ressources valides, 36 ressources Flux valides avec le catalogue de CRD, garde-fous : aucune image sans digest, aucun reste de développement, jamais `Production`) ; scripts de secrets et TLS rejoués avec un faux `kubectl` ; `test-detect-changes.sh` vert.

### Step 3 : cluster

**Réalisé le 14/12/2026 (sous WSL, namespace `healthy`).** `sudo` n'était pas disponible à l'agent : l'utilisateur a installé k3s v1.37.3+k3s1 (service systemd, `--write-kubeconfig-mode 644`, kubeconfig copié) et ajouté une seule règle sudoers : `sudo -n /usr/local/bin/k3s ctr images import -` (binaire k3s : sha256 `08ff1663…ec3c`). La pile Compose `hs-it` avait été arrêtée (volumes conservés). Procédure suivie : copie du dépôt hors de `/mnt/c` (`~/hs-k3s`, `rsync` sans `bin`, `obj`, `node_modules`), `create-secrets-recette.sh --init` puis sans option, `create-tls-recette.sh`, `K3S_IMPORT="sudo -n /usr/local/bin/k3s ctr images import -" bash deploy/scripts/deploy-local-images.sh --build` (images `healthy-local/<composant>:local`, overlay copié dans un dossier temporaire : aucun digest versionné modifié), puis `SMOKE_RESOLVE_IP=127.0.0.1 SMOKE_CACERT=deploy/tls/ca.crt bash deploy/scripts/smoke-recette.sh recette.seneya.local` : **SMOKE: OK** (Gateway et 9 services, 17 Deployments, 2 StatefulSets, Job de migrations, découverte OIDC des deux realms avec l'émetteur public, trois applications web, Mailpit). Une route protégée sans jeton répond `401` via Traefik et la Gateway.

**Défauts trouvés au premier déploiement, corrigés dans les manifestes** : (1) le Job de migrations échouait (`Couldn't set port`) : Kubernetes injecte `POSTGRES_PORT=tcp://…` (variables de liaison de services) qui écrase le réglage de l'image ; correctif : `enableServiceLinks: false` sur tous les Deployments, StatefulSets et Jobs (patch de l'overlay) ; (2) RabbitMQ en `CrashLoopBackOff` (`.erlang.cookie must be accessible by owner only`) : `fsGroup` rend le cookie lisible du groupe ; correctif : `fsGroup` retiré du StatefulSet (volume `local-path` en 0777), PVC recréé. `validate-k8s.sh` reste vert (63 et 36 ressources).

### Écarts et limites de la Task 13

1. **Flux non amorcé** (jeton GitHub, branche `deploy/recette`, fusion : utilisateur) ; la mémoire de WSL (7,8 Go) a suffi (environ 3,5 Go de requêtes, pile Compose arrêtée) mais fixer `memory=` dans `.wslconfig` reste conseillé.
2. **Manifestes lus sur `deploy/recette`** : une évolution de `deploy/` sur `develop` n'arrive qu'après fusion de `develop` dans `deploy/recette` (procédure au RUNBOOKS) ; un workflow d'automatisation serait une action vers GitHub, laissée à l'utilisateur.
3. Hôtes en `.local` (conflit mDNS possible hors Windows) ; Keycloak en `start-dev` sur H2 avec volume persistant (parité avec Compose, `start` à l'itération 20) ; pas de `readOnlyRootFilesystem` (non testable sans cluster) ; version des schémas `kubeconform` 1.36.0 à aligner sur la version de k3s installée ; limite de débit de la Gateway (100 requêtes par minute et par adresse) pouvant gêner la recette derrière une seule adresse.
4. Limites héritées traitées par les manifestes : `trusted-proxies` (renseigné) ; Mailpit refusé en Production (recette en `Staging`).

## Task 14 : documentation et préparation de la campagne

- **Step 1** : `README.md`, `CLAUDE.md` (puce « Comptes patients et recette »), `docs/RUNBOOKS.md` (cluster de recette, installation, premier déploiement, accès Windows, Flux pas à pas, arrêt et redémarrage, tâche de suppression, plafonds d'OTP ; la lecture des SMS simulés et le rejeu de la synchronisation patient existaient déjà), `docs/SECURITE.md`, `docs/CHAINE_CI_CD.md` (job `k8s`, images, déploiement continu), README de Patient et Notification (Compliance : déjà à jour), écarts du DAT, 13 événements du catalogue § 6.2 passés à « Réalisé (itération 13) ».
- **Step 2** : cahier de recette prêt à jouer (URL, TLS, comptes, SMS dans Mailpit, statuts : 7 CT « Auto », 16 « Auto + À jouer », 2 « À jouer », CT-13-026 en deux parties) et matrice à jour. **Non faits (utilisateur)** : CT-11-017 (`mobile-ios.yml` jamais déclenché), mesure de démarrage sur appareil réel, déroulé de la recette sur k3s.
- **Step 3** : voir « Résultat de `ci-local.sh` » ci-dessous.

## État constaté (14/12/2026)

- **Contrat, services, écrans** : Tasks 1 à 12 livrées et validées aux points d'arrêt 1 à 4 ; reprise mobile ci-dessus.
- **Recette automatisée** : 23 CT sur 26 portent un volet automatisé nommé (cahier) ; le résultat de CI de la PR reste à constater.
- **Environnement k3s** : déployé et vérifié (smoke test vert, Job de migrations terminé, restauration d'un pod constatée) ; déploiement continu par Flux non prouvé.
- **Recette manuelle** : non jouée.

## Limites restantes

1. **Déploiement continu à prouver** (CT-13-026, partie 1 : Flux amorcé par l'utilisateur, fusion sur `develop`, digests mis à jour sur `deploy/recette`) ; les images déployées sont des images locales (`healthy-local/*:local`) tant que rien n'est publié sur GHCR.
2. **Adaptateur HTTP de l'agrégateur SMS** non livré (contrat inconnu ; simulateur Mailpit) : au plus tard avant la recette de l'itération 16 ; plafonds d'OTP livrés.
3. **CloudNativePG** (PostgreSQL en `StatefulSet` à un réplica) et **OpenBao** (secrets Kubernetes) : itérations 19 et 20.
4. **Contrat `gender` sans liste fermée** (valeur libre) à fermer avec les référentiels.
5. **Routes Directory `search`, fiche d'un professionnel et fiche d'un établissement** non servies : hors du smoke test ; **cas E2E Directory à rétablir à l'itération 14**.
6. Textes de consentement provisoires (version `2026-12`) ; CT-11-017 et mesure sur appareil réel à faire ; Keycloak de recette en `start-dev`.

## Décision de sortie proposée

**Itération non close.** Proposition : clore l'itération 13 après (1) fusion de la PR, amorçage de Flux et preuve du déploiement continu (CT-13-026, partie 1), (2) CI de la PR verte, (3) recette manuelle jouée sur le cluster k3s, (4) revue de fin d'itération, (5) `mobile-ios.yml` et mesure sur appareil réel ou réserve renouvelée par écrit. Le cluster étant opérationnel, la Task 13 n'a plus à être détachée en itération 13 bis.

État au 16/12/2026 : (3) fait, **recette prononcée par l'utilisateur** sous la seule réserve de CT-13-026 partie 1 (7 anomalies et 1 évolution corrigées et rejouées, voir « Retours de recette » et le cahier) ; (4) fait (revues de fin 1 et 2) ; (5) fait (`mobile-ios.yml` vert sur la branche, mesure sur un appareil Android réel dans les budgets). Restent (1) et (2) : CI de la PR, fusion, puis CT-13-026 partie 1 par Flux.

## Résultat de `ci-local.sh` (14/12/2026)

Deux passages complets (journaux `ci-local-it13-final` et `-final2` dans `%TEMP%`). Le premier a échoué sur des **collisions de construction** (CS2012 sur `Healthy.Shared.Testing`, `deps.json` verrouillé) et sur un conflit de port 9000 : la pile Compose `hs-it` (conteneurs `healthy-*` à nom fixe) tournait encore pendant la passe WSL ; elle a été arrêtée, volumes conservés. Le second passage donne, **après correction** :

| Job | Résultat |
| --- | --- |
| `changes`, `audit`, `semgrep`, `gitleaks`, `k8s` | vert |
| `backend` (11 solutions, tests et formats) | vert ; **couverture Patient 74,4 % sous le seuil 88 %** et **Compliance 86,1 % sous 88 %** : corrigées par des tests unitaires (Patient : adaptateur Keycloak, simulateur, contrôleurs, filtre d'annulation, dépôts et intercepteur RLS ; 88,7 % ; Compliance : gestionnaires `ConsentGranted` et `ConsentRevoked` ; 89,1 %), sans toucher au seuil ni à la mesure |
| `integration` (11 projets) | vert au premier passage (Patient 69/69) ; au second, 3 échecs de Patient (`IdentityAdminKeycloakTests` : `docker build healthy-keycloak:test` échoué sous charge) : **flaky sous charge**, vert au premier passage |
| `web` | vert ; `pro-portal` : un délai de 5 s de Vitest dépassé sous charge au second passage (vert isolé : 99,55 % de lignes) |
| `design-system`, `quality` | vert |
| `mobile` | vert après correction : **`Mobile.Core` 97,8 % sous le seuil 98 %** (code de la reprise d'inscription non couvert) : 2 tests ajoutés (profil en erreur serveur, textes indisponibles à la reprise), 98,2 % ; APK Patient et Pro, couleurs, trafic en clair : verts |
| `e2e` (pile complète, 34 tests) | vert au second passage (les 2 échecs du premier passage venaient du conflit de port) |

Les couvertures corrigées et le détail du dernier tour sont revérifiés localement hors `ci-local` (`dotnet test` des solutions Patient et Compliance, mesure Mobile.Core, `ng test pro-portal`). Le message « the pass modified tracked files » du script s'explique par l'arbre de travail non propre (la PR n'est pas commitée).

## Corrections post-revue (revue de fin 1)

Revue : `docs/realisation/revues/iteration-13-fin-revue-1.md`. Les six points sont retenus par l'orchestrateur (14/12/2026) ; chaque correction a commencé par un test rouge (sauf la configuration de Flux, prouvée par le garde-fou rouge puis vert).

### REV-13-001 : `ImagePolicy` de Flux sans `spec.interval`

- **Constat** : les 16 `ImagePolicy` déclaraient `digestReflectionPolicy: Always` sans `interval`, ce que la règle CEL du CRD de Flux 2.10.2 refuse ; `kubeconform` n'évalue pas les règles CEL.
- **Correction** : `interval: 5m` sur les 16 politiques (`deploy/k8s/flux/images.yaml`) ; nouveau garde-fou `deploy/scripts/check-flux-cel.py`, appelé par `validate-k8s.sh` sur la sortie de `kustomize build deploy/k8s/flux`. Il échoue si une `ImagePolicy` a `Always` sans `interval`, si elle a un `interval` sans `Always` (seconde règle du CRD), ou si aucune `ImagePolicy` n'est trouvée.
- **Preuve** : sous WSL, `validate-k8s.sh` échoue sur l'ancien `images.yaml` (`git show HEAD:`, les 16 politiques nommées) et passe sur le nouveau (« 16 ImagePolicy checked », « k8s validation OK »). `flux install --export --components-extra=image-reflector-controller,image-automation-controller` (flux 2.10.2) : le CRD `ImagePolicy` porte bien les deux règles, respectées par les 16 politiques.
- **Limite** : seules ces deux règles CEL sont contrôlées ; le `kubectl apply --dry-run=server` de la revue n'a pas été fait (il exigerait d'installer les CRD de Flux dans le cluster de recette, interdit ici). Flux n'est pas installé.

### REV-13-002 : rejeu hors d'ordre de la synchronisation Keycloak

- **Constat** : `PatientPhoneChangedIdentitySyncHandler` poussait le numéro de l'événement ; un rejeu de la DLQ après un second changement rendait l'ancien numéro. `PatientDeletionRequestedIdentitySyncHandler` fermait les sessions même après une annulation.
- **Correction** : le consommateur `phone-changed` pousse `patient.PhoneNumber` (état de la base) et ne fait rien si la fiche n'a plus de numéro ; le consommateur `deletion-requested` ne ferme les sessions que si `Status == DeletionPending`. `account-deleted` n'avait pas ce défaut : il agit sur la demande de suppression **exécutée** (donc le patient est bien supprimé), puis efface l'identifiant ; inchangé.
- **Tests** (rouges d'abord) : `Given_OlderPhoneChangedReplayed_When_Consumed_Then_KeycloakReceivesTheCurrentPhoneOfTheDatabase`, `Given_PatientWithoutPhone_When_PhoneChangedIsConsumed_Then_NothingIsPushed`, `Given_DeletionCancelled_When_DeletionRequestedIsReplayed_Then_NoSessionIsClosed` (`Healthy.Patient.Application.Tests`) ; intégration sur RabbitMQ et Keycloak réels : `Given_OlderPhoneChangedReplayedOnTheBroker_When_TheConsumerRuns_Then_KeycloakKeepsTheCurrentPhoneOfTheDatabase` (`IdentitySyncBrokerKeycloakTests`). CT-13-019 complété.
- **Écart** : `Given_PhoneChanged_When_Syncing_…`, `Given_DeletionRequested_When_Syncing_…` et, en intégration, `AccountDeletionTests.Given_DeletionRequestedAndPhoneChanged_When_IdentityHandlersRun_…` (numéro changé et suppression demandée par l'API avant la consommation, portée de service neuve pour la fiche relue) ont été adaptés (la fiche porte désormais le numéro de l'événement, la demande est en cours), sans affaiblissement : la vérification du faux `IPatientIdentityAdmin` est identique.
- **Robustesse du banc** : `PatientKeycloakFixture.ReadUserAsync` renvoie `null` si l'utilisateur est supprimé entre la lecture du compte et celle des sessions (course révélée par `Given_RealSessionAndPhoneDeletionEvents_…`, qui échouait par `404`).
- **Limite** : un rejeu de `phone-changed` ferme encore toutes les sessions du compte (sans conséquence : le patient se reconnecte).

### REV-13-003 : projection `patient_contacts` recréée après la purge

- **Constat** : `patient.account-deleted` supprimait la ligne ; un `registered` ou `phone-changed` tardif recréait le contact (numéro d'un compte supprimé conservé sans échéance).
- **Correction** : pierre tombale. `PatientContact.Purge()` vide le numéro et renseigne `DeletedAt` (la ligne reste) ; `Apply` et `PatientContactProjection.ApplyAsync` ignorent un contact purgé ; les gestionnaires `phone-changed` et `deletion-requested` n'envoient aucun SMS à un contact purgé ; `IPatientContactRepository.Remove` supprimé. Migration Notification **nouvelle** `20261214173439_PurgedPatientContactHasNoPhone` : contrainte `CK_PatientContacts_PurgedHasNoPhone` (`"DeletedAt" IS NULL OR "Phone" = ''`).
- **Tests** : `Given_ContactPurged_When_RegisteredOrPhoneChangedArrivesLate_Then_NoContactIsRecreated`, `Given_ContactPurged_When_DeletionRequestedArrivesLate_Then_NoSmsIsSent`, `Given_ContactPurgedAndSmsSent_When_AccountDeletedIsReplayed_Then_NothingHappens` (Application), `Given_Contact_When_Purged_Then_PhoneIsErasedAndTheRowStaysAsTombstone`, `Given_PurgedContact_When_ApplyingANewerPhone_Then_TheTombstoneIsKept` (Domain), `Given_Model_When_Inspecting_PatientContacts_Then_APurgedRowMustHaveNoPhone` (Infrastructure), et en intégration (RabbitMQ et PostgreSQL réels) `Given_ContactPurged_When_RegisteredOrPhoneChangedArrivesLate_Then_NoContactIsRecreatedAndNoSmsIsSent`.
- **Écart** : quatre tests existants vérifiaient `Remove` (supprimé) ; ils vérifient maintenant la ligne purgée à numéro vide, sans affaiblissement (`Given_AccountDeleted_When_Handling_Then_SmsIsSentBeforeTheContactIsPurged`, `Given_SendFailure_When_AccountDeleted_Then_ContactIsNotPurged`, le test d'infrastructure du contact et du journal, l'assertion de `Given_AccountDeleted_When_EventDeliveredTwice_…`). Documents alignés : DAT, catalogue, README et RUNBOOKS de Notification.
- **Limite** : un `account-deleted` reçu avant tout `registered` (aucune ligne) lève toujours une exception pour reprise et ne crée pas de pierre tombale ; le cas est l'inverse de celui de la revue.

### REV-13-004 : codes d'erreur émis et absents du contrat

- **Constat** : six codes (`patient.legal_representative_required`, `patient.profile_not_found`, `patient.not_found`, `patient.invalid_phone`, `patient.invalid_coverage`, `compliance.unknown_consent_kind`) n'étaient pas dans `openapi.yaml` ; quatre codes Compliance des justificatifs (itération 12) non plus.
- **Correction** : codes ajoutés aux `description` des opérations concernées, sous la forme des codes existants (`getMyPatientProfile`, `updateMyPatientProfile`, `updateDependent`, `addDependentGuardian`, `supportGetAccount`, `supportChangePatientPhone`, `supportSearchAccounts`, `grantConsent`, `uploadVerificationDocument`, `getVerificationDocument`) ; plus `compliance.file_required`, `compliance.unknown_document_kind` et `compliance.document_not_found`. Client Kiota régénéré (commentaires seulement, dix fichiers), client Angular inchangé (les descriptions n'y passent pas). Les traductions `fr` et `en` du web et du mobile existaient déjà (`ErrorCatalogSyncTests` vert).
- **Tests** : `ErrorCodeCoverageTests` dans `Healthy.Patient.Api.Tests` et `Healthy.Compliance.Api.Tests` (`Given_ErrorCodesEmittedByTheService_When_ComparedToTheContract_Then_EveryCodeIsDocumented`, `Given_ErrorCodeFactories_When_Scanned_Then_TheCodesOfThisIterationAreFound`) : rouge contre l'`openapi.yaml` de `HEAD` (cinq codes listés), vert ensuite.
- **Limite** : le test ne lit que les codes littéraux des fabriques `Error.*` et de `WithErrorCode`.
- **Écart 5 de la Task 3** : `getMyPatientProfile` a bien un code dédié, `patient.profile_not_found` (`404`) ; corrigé dans l'écart.

### REV-13-005 : unicité du téléphone et comptes en attente de suppression

- **Constat** : l'index `IX_Patients_PhoneNumber_ActiveAccounts` et `patient_find_active_account_by_phone` ne couvraient que `Active` ; le support pouvait réattribuer le numéro d'un compte `DeletionPending`, et l'annulation de sa suppression violait l'index.
- **Correction** : le numéro est occupé par tout compte dont le statut n'est pas `Deleted`. Migration Patient **nouvelle** `20261214174908_PhoneUniqueIncludesPendingDeletion` : index recréé avec le filtre `"KeycloakUserId" IS NOT NULL AND "Status" <> 'Deleted'` (nom conservé) et `CREATE OR REPLACE` de la fonction `SECURITY DEFINER` (mêmes garde-fous : `search_path` fixé, droits d'exécution conservés, identifiant seul renvoyé) ; `Down` rétablit l'état précédent. `IsPhoneUsedByAnotherActiveAccountAsync` passe par la même fonction : le changement de numéro par le support vers un compte en attente de suppression donne `409` `patient.phone_already_used`. Compatible avec D7 (ne vise que les patients sans compte). Contrat : le `409` est reformulé dans `openapi.yaml` (« y compris un compte en attente de suppression »).
- **Tests** : `Given_NewPhoneOfAnAccountPendingDeletion_When_SupportChangesPhone_Then_ConflictAndNothingPublished` (Application) ; `Given_Model_When_InspectingThePhoneIndex_Then_AccountsPendingDeletionOccupyTheirNumber` et `Given_PhoneMigration_When_ReadingTheFunction_Then_ItCoversAllNonDeletedAccounts` (Infrastructure) ; intégration : `Given_PhoneOfAnAccountPendingDeletion_When_SupportAssignsIt_Then_Conflict409` (`AccountsApiTests`), `Given_AccountPendingDeletion_When_AnotherAccountTakesItsPhone_Then_TheUniqueIndexRefusesIt` et `Given_PhoneOfAnotherAccount_When_SearchingByPhone_Then_OnlyTheIdentifierOfAnOccupyingAccountIsReturned` (`PatientsTableRlsTests`, ex `…AnActiveAccountIsReturned`).
- **Écarts** : le test RLS de la fonction affirmait que le numéro d'un compte `DeletionPending` ne révélait aucun compte ; il affirme maintenant le contraire (nouvelle règle), et le cas « compte supprimé : rien » est ajouté. Le nom de l'index et de la fonction contient toujours « active » (conservé pour ne pas multiplier les migrations ; commentaires XML mis à jour). Une base de développement qui porterait déjà un compte actif et un compte en attente de même numéro ferait échouer la migration (aucun cas en recette).
- **Effet sur `addDependentGuardian` (revue 2, REV-13-007)** : la fonction `patient_find_active_account_by_phone` servait aussi à `addDependentGuardian` ; l'élargissement ouvrait la désignation d'un compte en attente de suppression comme second responsable. Corrigé par une seconde fonction (comptes `Active` seulement) ; le trou préexistant de `RemoveDependent` (statut de l'autre représentant légal ignoré) est corrigé aussi : voir « Corrections post-revue (revue de fin 2) ».

### REV-13-006 : documentation et trace

- Tableau d'avancement de la note mis à jour ; `CLAUDE.md` (support : vue en lecture seule et portée `SupportPhoneChange` ; quatre motifs de `app.patient_system`) ; décompte à 16 composants dans `images.yml`, la note, `docs/CHAINE_CI_CD.md` (deux endroits, dont une contradiction sur `migrations`) et `docs/realisation/recette/iteration-13.md`. « 14 composants » de `Healthy.DesignSystem/README.md` concerne la vitrine du design system : inchangé.

## Corrections post-revue (revue de fin 2)

Décision de l'utilisateur (14/12/2026) : REV-13-007 corrigé tout de suite, sans nouveau tour de revue.

### REV-13-007 : second responsable en attente de suppression, et représentant légal en attente

- **Constat (revue 2)** : la correction de REV-13-005 faisait que `addDependentGuardian` acceptait le numéro d'un compte `DeletionPending` ; `removeDependent` et `requestAccountDeletion` comptaient comme « autre représentant légal » un compte lui-même en attente. Un mineur pouvait ainsi être anonymisé à l'échéance de l'autre représentant légal (D10 contourné).
- **Correction** : migration Patient **nouvelle** `20261214200000_GuardianCandidateActiveOnly`, deux fonctions `SECURITY DEFINER` (`search_path` fixé, `REVOKE ALL … FROM PUBLIC`, `EXECUTE` pour `healthy_app`, `Down` qui les supprime) ; l'unicité du téléphone de REV-13-005 (index et `patient_find_active_account_by_phone`) est **inchangée** :
  - `patient_find_guardian_candidate_by_phone(text)` : identifiant du compte de statut `Active` seulement. `addDependentGuardian` l'appelle (`FindGuardianCandidateIdByPhoneAsync`) ; un compte en attente ou supprimé donne le même `404` `access.out_of_scope` qu'un numéro inconnu (D3). Commentaire de `AddDependentGuardian.cs` corrigé.
  - `patient_is_co_guardian_pending_deletion(uuid)` : `true` si le compte est `DeletionPending` **et** partage une personne à charge avec l'appelant (`patient_is_guardian_of`, donc sous le contexte `app.patient_id`) ; `false` sinon, sans jamais révéler le statut d'un compte étranger. Nécessaire parce que la RLS de `Patients` empêche l'appelant de lire la fiche de son co-responsable. Paramètre de statut sur la fonction existante écarté : la seconde fonction garde chaque garde-fou lisible isolément.
  - `RemoveDependent` : un autre représentant légal en attente de suppression ne compte plus ; le retrait du lien de A est refusé (`409` `patient.last_legal_representative`) s'il n'en reste aucun d'actif.
  - `IsSoleLegalRepresentativeOfAnyDependentAsync` (`requestAccountDeletion`) : même règle ; la demande de A est refusée (`patient.deletion_blocked_by_dependent`) si le seul autre représentant légal est en attente. Le dépôt interroge la fonction pour chaque autre représentant légal (au plus un par personne à charge, RG-004), au lieu d'une seule requête EF.
- **`AccountDeletionProcessor` (comportement retenu)** : inchangé dans son code (documentation de la classe complétée). Les deux refus ci-dessus rendent inatteignable, par l'API, l'état « deux représentants légaux d'un même mineur tous deux en attente » : à l'échéance de B, A est donc forcément actif et conserve son lien, et le mineur n'est pas anonymisé. En cas de concurrence stricte (deux demandes simultanées), les échéances sont traitées une à une : à la première, l'autre lien existe encore (le mineur est conservé), à la seconde il n'y a plus d'autre responsable et le mineur est anonymisé, ce qui est le résultat de D10/RG-007 (aucun représentant légal ne reste). Aucune décision fonctionnelle hors D10 et RG-007 n'a été nécessaire ; cas figé par `Given_TwoLegalRepresentativesBothDue_When_Processing_Then_OnlyTheLastOneAnonymisesTheMinor`.
- **Tests rouges d'abord** (échec constaté avant la correction des gestionnaires pour les deux premiers) :
  - Application : `Given_PhoneOfAnAccountPendingDeletion_When_AddingAsSecondGuardian_Then_NotFoundAndNothingPublished`, `Given_OtherLegalRepresentativePendingDeletion_When_Removing_Then_LastLegalRepresentativeAndLinkKept`, `Given_CaregiverIsTheOnlyOtherGuardian_When_LegalRepresentativeRemoves_Then_LastLegalRepresentative` (garde-fou), `Given_OtherLegalRepresentativePendingDeletion_When_RequestingDeletion_Then_BlockedByDependent`, `Given_OtherLegalRepresentativeActive_When_RequestingDeletion_Then_Accepted`, `Given_TwoLegalRepresentativesBothDue_When_Processing_Then_OnlyTheLastOneAnonymisesTheMinor`. Le dépôt mémoire de test (`AccountFakes`) porte les deux nouvelles méthodes, avec la règle du dépôt EF.
  - Infrastructure : `Given_GuardianMigration_When_ReadingTheSql_Then_FunctionsAreBoundedAndDownIsSymmetric`.
  - Intégration Patient : `AccountsApiTests.Given_PhoneOfAnAccountPendingDeletion_When_AddingAsSecondGuardian_Then_404IndistinguishableFromUnknownAndNoLink` (scénario de la revue : A désigne B en attente, refus, aucun lien, aucun événement), `AccountsApiTests.Given_OtherLegalRepresentativePendingDeletion_When_RemovingTheLinkOrDeletingTheAccount_Then_409LastLegalRepresentativeAndBlockedByDependent`, `PatientsTableRlsTests.Given_GuardianCandidateSearch_When_PhoneOfPendingOrDeletedAccount_Then_OnlyAnActiveAccountIsReturned`, `PatientsTableRlsTests.Given_CoGuardianPendingDeletion_When_Asking_Then_OnlyACoGuardianOfTheCallerRevealsItsStatus` (test croisé : A voit le statut de son co-responsable, B et un étranger non).
- **Écart (test existant adapté, non affaibli)** : `PatientAccountPersistenceTests.Given_Dependencies_When_Querying_Then_BothDirectionsAndRemoval` affirmait `IsSoleLegalRepresentativeOfAnyDependentAsync == false` avec un second représentant légal. Ce cas appelle désormais la fonction SQL, inconnue de la base InMemory : l'assertion est remplacée par le décompte des deux représentants légaux, et le résultat « faux » est couvert sur PostgreSQL par `AccountsApiTests` (demande admise avec un autre représentant légal actif, refusée s'il est en attente).
- **Contrat et clients** : descriptions de `requestAccountDeletion`, `removeDependent` et `addDependentGuardian` complétées dans `openapi.yaml` ; client Kiota régénéré (trois fichiers et `kiota-lock.json`) ; client Angular régénéré sans écart (les descriptions ne sont pas reprises).
- **Cahier de recette** : CT-13-006, CT-13-007 et CT-13-010 mis à jour (tests, pas-à-pas « Proches » étape 4 complétée et étape 5 ajoutée, « Suppression de compte » étape 1).
- **Limite** : un co-responsable qui annule sa suppression (reconnexion) redevient compté ; l'état du lien n'est pas figé, ce qui est voulu (la règle suit le statut courant).

### Documentation issue du redéploiement

- **`docs/RUNBOOKS.md`** (« Premier déploiement », dépannage) : les images gardent le tag `local`, `kubectl apply` ne recrée pas les pods. Le script `deploy/scripts/deploy-local-images.sh` accepte `--restart` (relance chaque Deployment importé, Keycloak et MinIO compris, puis `rollout status --timeout=300s`) ; la procédure manuelle (`kubectl -n healthy rollout restart deployment`) est documentée. Le Job `migrations`, immuable, reste à supprimer à la main avant réapplication.
- **Message `libgssapi_krb5.so.2` du Job de migrations** : cause identifiée, la bibliothèque GSS/Kerberos optionnelle, cherchée par la pile réseau de .NET pour l'authentification GSSAPI de Npgsql, est absente de l'image finale (`mcr.microsoft.com/dotnet/aspnet:10.0`, épinglée par digest). Décision : **documenté sans effet, paquet non installé** (RUNBOOKS, dépannage). Raisons : la pile n'utilise que SCRAM ; installer `libgssapi-krb5-2` ajouterait une bibliothèque Kerberos inutilisée à une image minimale épinglée (surface d'attaque, scan Trivy) ; la version d'un paquet Debian ne s'épingle pas de façon stable (retrait des anciennes versions du dépôt à chaque correctif de sécurité), ce qui casserait la reproductibilité voulue par l'épinglage par digest.

### Résultat de `ci-local.sh` après la revue de fin 2 (14/12/2026)

- Tous les jobs verts, sauf : (1) `backend` Shared, Gateway et Appointment, en collision de construction `CS2012` sur la sortie partagée (Defender), relancés en séquentiel avec couverture : verts (Shared 70,2 % >= 60 %, Gateway 89,2 % >= 88 %, Appointment 93,8 % >= 93 %) ; (2) `mobile-generated-client` en échec parce que le client Kiota régénéré (REV-13-007) n'est pas encore commité : le contrôle compare au dépôt, il passera avec le commit des trois fichiers générés et de `kiota-lock.json` ; (3) `Healthy.Notification.IntegrationTests`, un test (`EmailConsumersTests.Given_TeamAddress_When_ProfessionalAndEstablishmentSubmitted_Then_TwoAlertsAreSent`, délai de 15 s) en échec sous charge (passe Windows et WSL en parallèle), vert isolé (5/5 de la classe).
- Couverture Patient : 88,3 % (seuil 88 %), seuils inchangés.

## Retours de recette

### ANO-13-001 (15/12/2026) : `patient-web` appelait `https://api.healthy.ci`

Constat (étape 0 de la campagne, P2) : après la connexion, l'accueil n'affiche ni le lien « Terminer mon inscription » ni le menu ; la console montre `GET https://api.healthy.ci/api/v1/patients/me net::ERR_NAME_NOT_RESOLVED`, et la Gateway ne reçoit aucun appel. Cause : `app.config.ts` de `patient-web` n'enregistrait pas `provideHealthyApi()`, si bien que `ApiConfiguration.rootUrl` gardait la valeur générée depuis `servers` d'`openapi.yaml`. Les tests de composants simulent `Api` et l'E2E passe par l'API : aucun ne le voyait. Correction : test rouge `appConfig (patient-web)` `Given_TheGeneratedApiClient_When_ACallIsMade_Then_ItTargetsTheGatewayWithTheBearerToken` (requête reçue : `https://api.healthy.ci/api/v1/patients/me`), puis `provideHealthyApi()` ajouté ; `ng test patient-web` (154 tests), `ng lint patient-web` et `ng build patient-web` verts. Limite : l'accueil n'affiche pas `PatientSession.loadError`, ce qui a rendu l'échec silencieux.

### ANO-13-002 (15/12/2026) : consentement non éclairé sur « Mes consentements » (web et mobile)

Constat (recette, majeure) : Accorder et Rétablir enregistraient le consentement en un clic sans montrer le texte en vigueur, et un texte accepté ne pouvait pas être relu. Aucun changement de contrat, d'API ni de client généré (`getConsentRequirements` fournit déjà `text` et `version`).

- **Tests rouges d'abord** (constatés en échec sur le code d'origine). Web (`consents.component.spec.ts`, 9 échecs sur 18) : `Given_ARevokedConsent_When_Restoring_Then_TheCurrentTextIsShownAndNothingIsSentBeforeAcceptance`, `Given_TheTextShown_When_Accepting_Then_TheConsentIsGrantedForTheDisplayedVersion`, `Given_TheTextShown_When_Cancelling_Then_NoCall`, `Given_AGrantedConsent_When_ReadingTheText_Then_TheTextAndVersionAreShown`, `Given_ACarer_When_ReadingTheText_Then_TextShownAndNoWriteAction`, `Given_ARequirementWithoutText_When_Rendered_Then_NoReadingNorGrantingIsPossible`. Mobile (`ConsentsViewModelTests`) : mêmes six noms (le dernier `Given_NoTextForTheKind_When_RestoringOrReading_Then_NothingIsShownNorSent`) ; rouges par échec de compilation (membres `ReadTextCommand`, `AcceptShownCommand`, `CancelShownCommand`, `IsTextShown`, `ShownText`, `ShownVersion`, `IsAcceptingShown`, `IsReadingShown` absents).
- **Tests existants adaptés (non affaiblis)** : un clic sur Rétablir n'appelle plus l'API directement. Web : `...RevokingThenRestoring...` (vérifie désormais qu'aucun appel n'a lieu avant l'acceptation, puis clique « J'ai lu et j'accepte »), `Given_AKindNeverGranted_When_Granting...` et `Given_ADependentWhoseLegalRepresentativeIAm...` cliquent l'acceptation ; les exigences de test portent un `text`. Mobile : `Given_RevokedConsent_When_Toggling_Then_GrantedAgainWithCurrentVersionForTheDependent` est remplacé par `Given_TheTextShown_When_Accepting_Then_TheConsentIsGrantedForTheDisplayedVersion` (même assertion sur l'appel, après `AcceptShownCommand`).
- **Correction web** (`consents.component.{ts,html,scss}`, `public/i18n/{fr,en}.json`) : bouton « Lire le texte » par consentement d'inscription (tous états, aidant compris, `aria-expanded` et `aria-controls`), panneau `role="region"` avec texte, version et « Fermer le texte » ; Accorder et Rétablir ouvrent le même panneau avec « J'ai lu et j'accepte » (libellé `onboarding.consents.accept`) et « Annuler » ; `grantConsent` n'est appelé qu'après l'acceptation, pour la version affichée. Texte absent : « Lire » et « Accorder/Rétablir » désactivés. Jetons `--hy-*` uniquement. Le changement de personne referme le panneau.
- **Correction mobile** (`ConsentsViewModel`, `ConsentsPage.xaml(.cs)`, `AppStrings(.en).resx`) : `ReadTextCommand` (afficher/masquer, lecture seule, permise à l'aidant), `ToggleCommand` : retrait direct comme avant, rétablissement = affichage du texte en vigueur (`IsAcceptingShown`), `AcceptShownCommand` (« J'ai lu et j'accepte », `consents.accept_label`) puis `GrantConsentAsync` avec la version affichée, `CancelShownCommand` sans appel ; texte absent : erreur `consents.text_unavailable`, aucun appel. Panneau unique en tête de page (texte, version, boutons), styles de la charte (`HyCard`, `HySecondaryButton`, bouton par défaut) ; nouvelles clés `consents.read_text`, `consents.close_text`, `consents.cancel`, `consents.text_unavailable`. Sur mobile, seuls les consentements déjà enregistrés (accordés ou retirés) sont listés : « Lire le texte » concerne ces lignes (l'acceptation initiale reste celle de l'inscription).
- **Limites** : pas de déplacement programmatique du focus vers le panneau ouvert (web) ; vérification visuelle et lecteur d'écran à faire en recette.
- **Validations** : web `ng test patient-web --coverage` 160 tests verts, branches 100 % (deux gardes défensives inatteignables retirées du code, le bouton désactivé et l'absence du bouton d'acceptation sans texte les remplaçant), `ng lint patient-web` et `ng build patient-web` verts ; mobile `Healthy.Mobile.Core.Tests` 232 verts, `Healthy.Mobile.ArchitectureTests` 21 verts (un échec intermédiaire corrigé : style `HyPrimaryButton` inexistant), `dotnet format Healthy.Mobile.slnx --verify-no-changes` propre, `dotnet build Healthy.Mobile.Patient -f net10.0-android -c Debug` 0 erreur.

### ANO-13-003 (15/12/2026) : refus d'une opération à réponse vide affiché « Conflit… »

Constat (CT-13-006, n° 6) : le retrait du dernier représentant légal d'Awa affiche « Conflit avec l'état actuel des données. » au lieu de « Cette opération laisserait un mineur sans représentant légal. ». Le serveur répond bien `409` en problem+json avec `code` = `patient.last_legal_representative`. Cause : pour une opération à réponse `204` (`removeDependent` et quatre autres), `ng-openapi-gen` génère `responseType: 'text'` ; le corps d'erreur arrive donc en chaîne JSON et `httpErrorDetail` (`Healthy.Web/projects/shared/http/http-error.util.ts`) ne lisait le `code` que d'un objet. Les tests des écrans simulaient un corps déjà décodé. Correction : test rouge `Given_AProblemJsonReadAsText_When_Formatted_Then_ItIsParsedAndTheCodeIsTranslated` (reçu : le message générique du 409), puis décodage d'un corps texte en objet JSON (`problemBody`) ; texte non JSON ou scalaire ignorés (deux tests). Validations : `ng test` avec couverture de `shared` (265), `patient-web` (160), `backoffice` (324), `pro-portal` (295) et `ng lint` verts ; `patient-web` et `backoffice` redéployés dans k3s, smoke test vert.

### ANO-13-004 (15/12/2026) : message bilingue pour un numéro sans compte

Constat (CT-13-007, étape 3, n° 10) : « Élément introuvable. The resource was not found. ». Le refus porte le code partagé `access.out_of_scope` (`AccessGuardErrors.OutOfScope`, réponse indistinguable de D3) ; sans clé `errors.access.out_of_scope`, `httpErrorDetail` affiche le message du statut suivi du `detail` anglais. Correction : traductions fr et en dans `Healthy.Web/projects/shared/i18n/assets` ; tests rouges (`shared-translations.spec.ts` : présence de la traduction de chaque code d'erreur des comptes patients documenté dans `openapi.yaml`, et message unique sans `detail` anglais), test de `DependentsComponent` aligné sur le code réel. `ng test` avec couverture de `shared`, `patient-web` (160), `backoffice` (324), `pro-portal` (295) et `ng lint` verts ; applications web redéployées, smoke test vert.

### EVO-13-001 (15/12/2026) : détail des proches et second responsable désactivé

**Décision** (utilisateur, 15/12/2026) : web et mobile. (1) « Ajouter un second responsable » est désactivé quand le proche a déjà deux responsables, avec l'explication visible « Ce proche a déjà deux responsables. » ; (2) un détail consultable du proche (prénom, nom, date de naissance, sexe, relation, rôle de l'appelant, liste des responsables avec leur rôle, « Vous » pour l'appelant).

**Contrat** (`docs/api-reference/openapi.yaml`) : `PatientProfile.guardians` (facultatif, tableau de `DependentGuardian` : `firstName`, `lastName`, `legalRepresentative`, `self`), renseigné **seulement** par `listMyDependents` (description de l'opération mise à jour) ; ni téléphone ni identifiant de compte d'un autre responsable (minimisation). Aucune route ni aucun événement nouveau (catalogue inchangé). Clients régénérés (`npm run generate:api`, `generate-api.ps1`), puis relancés une seconde fois : aucun écart.

**Fonction SQL, sans portée système** : la RLS de `Patients` (`patient_self_or_guardian`) cache la fiche de l'autre responsable. La portée `app.patient_system` (quatre motifs figés par `PatientSystemAccessArchitectureTests`) n'est pas utilisée : migration `20261215100000_DependentGuardiansFunction` (`Down` : `DROP FUNCTION`) qui crée la fonction `SECURITY DEFINER` `patient_dependent_guardians(dependent uuid)` (`search_path` fixé, `REVOKE` à `PUBLIC`, `EXECUTE` à `healthy_app`, comme `patient_is_guardian_of`). Elle ne renvoie rien si l'appelant (`app.patient_id`) n'est pas responsable de la personne (`patient_is_guardian_of`) ; sinon, par responsable : `first_name`, `last_name`, `legal_representative`, `is_self`, triés par date de lien. Les comptes supprimés (`Status = 'Deleted'` ou `DeletedAt` renseigné) sont écartés ; un responsable `DeletionPending` apparaît (il est encore responsable). Le périmètre de lecture ne dépasse donc pas celui de la fiche déjà accessible au responsable, et seuls prénom et nom d'un co-responsable sont révélés.

**Code** : `IPatientAccountRepository.GetDependentGuardiansAsync` (+ `DependentGuardianView`), `PatientAccountRepository` (une requête par proche, au plus quelques proches), `ListMyDependentsQueryHandler` (renseigne `Guardians` via `ToProfile(..., guardians)`), `DependentGuardianDto`. Les autres opérations qui renvoient un proche (`addDependent`, `updateDependent`, `addDependentGuardian`) ne renseignent pas `guardians` (contrat : liste seulement).

**Web** (`dependents.component.{ts,html,scss}`, `public/i18n/{fr,en}.json`) : bouton désactivé avec texte d'aide visible relié par `aria-describedby` ; bouton « Détail » (`aria-expanded`, `aria-controls`) qui déplie une région (`role="region"`, `aria-labelledby`) sous la ligne ; « Fermer le détail » rend le focus au bouton ; jetons de charte seulement. **Mobile** (`DependentsViewModel`, `DependentItem`, `DependentGuardianItem`, `PatientModels`, `PatientAccountApi`, `DependentsPage.xaml(.cs)`, `AppStrings(.en).resx`) : `CanAddGuardian`/`GuardianLimitReached`, `ShowGuardianFormCommand` non exécutable à deux responsables (`CanExecute` et garde interne), bouton désactivé et libellé d'explication, carte de détail (`ShowDetailCommand`, `CloseDetailCommand`).

**Tests rouges d'abord** (constatés) : Application `Given_DependentWithTwoGuardians_When_Listing_Then_GuardiansCarryNameRoleAndSelfWithoutPhone` (échec : `Guardians` nul, handler d'origine) ; web `dependents.component.spec.ts` (échec de compilation : clés `guardianLimitReached`, `guardianYou` absentes de `fr`/`en`) ; mobile (échec de compilation : `Guardians`, `DependentGuardianModel`, `CanAddGuardian`, `ShowDetailCommand`, etc. absents). **Puis verts** : Application (+ `Given_OwnProfile_When_Reading_Then_GuardiansAreAbsent`) ; intégration `PatientsTableRlsTests.Given_DependentWithTwoGuardians_When_EachGuardianAsksTheirNames_Then_BothSeeTheListWithSelfAndAStrangerSeesNothing` (croisé : deux responsables voient la liste avec `self` correct, un tiers et un appelant sans contexte n'obtiennent rien, le compte supprimé est écarté, le responsable en attente de suppression apparaît) ; web `Given_ADependentWithTwoGuardians_When_Rendered_Then_AddGuardianIsDisabledWithTheReason`, `...OneGuardian...AddGuardianIsEnabled`, `...OpeningTheDetail_Then_IdentityRelationshipAndGuardiansWithRolesAreShown`, `...TheDetail_When_Closed_Then_FocusReturnsToTheTrigger`, `...TriggerIsPressedAgain...Collapsed`, `...WithoutGuardianList...` ; mobile `DependentsViewModelTests` (3 nouveaux) et `PatientAccountApiTests` (conversion de `guardians`).

**Validations** : `dotnet build` et `dotnet test Healthy.Patient.slnx --filter "Category!=Integration"` verts (Application 132) ; intégration WSL ciblée : `PatientsTableRlsTests` 16 verts, `RlsAccessPaths`, `PatientRlsIsolation`, `AccountsApiTests` 23 verts (`ContractCoverageTests` et tests d'architecture verts) ; `dotnet format` Patient et Mobile sans écart ; web `ng test patient-web --coverage` 166 verts (branches 100 %), `ng test shared --coverage` vert, `ng lint`, `ng build patient-web` verts ; mobile `Healthy.Mobile.Core.Tests` 236 verts, `Healthy.Mobile.ArchitectureTests` 21 verts, `dotnet build Healthy.Mobile.Patient -f net10.0-android -c Debug` sans erreur.

**Écarts** : (1) le test d'intégration a été écrit après la migration et n'a donc pas été constaté rouge (la fonction n'existait pas avant) ; le rouge est constaté sur le test Application. (2) `ErrorCatalogSyncTests` échouait déjà avant ce lot (clé `errors.access.out_of_scope` ajoutée au catalogue web par ANO-13-003/004 sans les `ErrorMessages(.en).resx` mobiles) : clé ajoutée aux deux `.resx` avec les textes du catalogue web, hors périmètre strict mais nécessaire pour rendre `Healthy.Mobile.Core.Tests` vert. (3) Vérification visuelle (web, Android) et lecteur d'écran à faire en recette.

### ANO-13-005 (15/12/2026) : fiche patient du support relue à chaque clic

Constat (CT-13-013) : après **Voir la fiche**, le bouton reste actif ; chaque clic relit la fiche (`getSupportPatientAccount`), donc une nouvelle ligne `support-view` au journal d'audit ; l'utilisateur ne trouve pas comment relancer une recherche. Les tests du composant appelaient ses méthodes directement, sans passer par le DOM. Correction (`backoffice/.../support-patient-search`) : tests par le DOM, dont `Given_TheRecordShown_When_ClickingViewAgain_Then_TheButtonIsDisabledAndNoSecondCallIsMade` rouge (`['a1','a1']` reçu) ; `view` ignore la fiche déjà affichée ou un appel en cours, bouton désactivé (`aria-pressed`) ; bouton **Nouvelle recherche** (`newSearch`) qui vide le numéro, les résultats et la fiche et replace le curseur ; relecture forcée après un changement de numéro (`loadAccount`, test dédié). Le test de relance d'une recherche avec un autre numéro passait déjà par le DOM : le blocage décrit tient à l'absence d'action explicite, d'où le bouton. `ng test backoffice` (couverture) et `ng lint backoffice` verts.

### ANO-13-006 (15/12/2026) : traductions gardées en cache une heure

Constat (CT-13-013) : le bouton **Nouvelle recherche** du back-office s'affiche par sa clé alors que le serveur sert bien `supportPatients.newSearch`. Cause : les `nginx.conf` de `backoffice`, `patient-web` et `pro-portal` appliquaient `expires 1h` à tout `.json`, y compris `/i18n/fr.json` et `/i18n/en.json`, qui ne portent pas d'empreinte ; après un déploiement, le navigateur gardait l'ancienne traduction. Correction : contrôle ajouté à `deploy/scripts/smoke-recette.sh` (en-tête `Cache-Control` de `/i18n/fr.json` de chaque application : rouge sur les trois, `max-age=3600`), puis `location ^~ /i18n/` avec `Cache-Control: no-cache` (revalidation par ETag) dans les trois configurations ; `nginx -t` correct ; applications redéployées, smoke test vert.

### ANO-13-007 (16/12/2026) : consentement en double dans l'application Patient

Constat (étape 10, application Patient, **Mes consentements**) : après un accord, un retrait puis un rétablissement de « Traitement des données », deux cartes « Traitement des données » s'affichent (l'une en vigueur, l'autre retirée, chacune avec son action) ; chaque nouveau retrait suivi d'un rétablissement en ajoute une. Cause : `listMyConsents` renvoie l'historique (un enregistrement par accord) et `ConsentsViewModel` créait une carte par enregistrement, alors que le web présente une carte par nature (état courant) et l'historique dans un tableau séparé. Correction (`Healthy.Mobile.Core/ViewModels/ConsentsViewModel.cs`) : un seul élément par nature, celui en vigueur, sinon le dernier accordé ; tests `Given_AHistoryWithSeveralRecordsOfTheSameKind_When_Loading_Then_OneItemPerKindShowingTheCurrentState` et `Given_ARestoredConsent_When_TheListIsReloaded_Then_NoDuplicateItemAppears` rouges puis verts ; 250 tests Mobile.Core verts, `dotnet format` conforme. L'application mobile n'affiche pas l'historique détaillé (le web le garde) : écart assumé, sans incidence sur les règles (date et version du consentement courant affichées).

### Couverture après les retours de recette (16/12/2026)

Constat (CI locale, cliquet de `.github/coverage-thresholds.json`, fichier inchangé) : couverture de lignes **Patient 87,9 % < 88 %** et **Mobile.Core 97,8 % < 98 %**. Le code ajouté pendant la recette (EVO-13-001, ANO-13-002) et l'infrastructure sans Docker (tâche de suppression, gestion des défaillances du repository) n'étaient pas assez couverts. Aucun code de production ni configuration de couverture modifiés, aucune exclusion ajoutée.

Tests ajoutés :
- Patient, `Healthy.Patient.Infrastructure.Tests` : `PatientRepositoryFailureTests` (9 tests, chaque opération du repository renvoie une erreur `Internal` quand la persistance échoue, contexte libéré) ; `AccountDeletionHostedServiceTests` (7 tests : fournée vide, un contexte patient par compte, compte pris par une autre instance, échec isolé, annulation propagée, boucle de la tâche de fond au démarrage et en échec).
- Patient, `Healthy.Patient.Api.Tests` : `LegacyStaffSystemAccessFilterTests` (2 tests : portée `LegacyStaffRoutes` ouverte puis refermée, même en cas d'échec de l'action).
- Mobile.Core, `Healthy.Mobile.Core.Tests` : dans `AccountViewModelTests`, clés de message et d'état de la Gateway ; dans `ApiProblemReaderTests`, formes d'erreurs du client généré (texte, `UntypedString`, `UntypedArray`, nul, nombre) et corps JSON qui n'est pas un objet.

Résultats (mesure identique à `ci-local.sh`) : **Patient 91,0 %** (seuil 88), **Mobile.Core 98,6 %** (seuil 98). Les chemins SQL du repository (compteur annuel, vue du support, `FOR UPDATE SKIP LOCKED`) restent couverts par les tests d'intégration seulement.

## Scan des images (workflow `images`) et disque des runners (16/12/2026)

Constat : le workflow `images` échoue sur `scan` pour toutes les images sauf `backoffice`, `patient-web` et `pro-portal` (Trivy, CRITICAL/HIGH avec correctif disponible) ; les jobs `integration` et `e2e` de `ci.yml` échouent sur la compilation de MinIO (`no space left on device`).

- **Images .NET** (dix services et `docker/migrations`) : 8 vulnérabilités HIGH du runtime .NET 10.0.15, corrigées en 10.0.16. Digests mis à jour : `aspnet:10.0@sha256:70aed277…` (runtime 10.0.16) et `sdk:10.0@sha256:8e275ae1…` (SDK 10.0.405). Validation : image Appointment reconstruite sous WSL, commande Trivy de la CI : 0 vulnérabilité (les autres images partagent la même base). `global.json` reste à 10.0.403 (`rollForward: latestFeature`), sans effet sur les images.
- **MinIO** (`docker/minio/Dockerfile`, option A retenue par l'utilisateur : même release `RELEASE.2025-10-15T17-29-55Z`, le projet amont étant archivé) : 85 vulnérabilités (Alpine, bibliothèque standard Go 1.24.8, dépendances). Compilation avec `golang:1.26-alpine` épinglé par digest (`GOTOOLCHAIN=local`), montée des dépendances signalées par `go get` à des versions exactes, `go mod tidy -e` (un import de test de `go-openapi/testify`, absent du binaire, fait échouer `tidy` sans `-e`), `apk upgrade` dans l'image d'exécution. Validation : scan Trivy de la CI à 0 ; `minio --version` : même release et commit `9e49d5e7`, Go 1.26.12 ; `MinioFixtureTests` (3 tests : seau privé, chiffrement au repos, liens signés) verts sous WSL sur l'image reconstruite. La liste des montées est à revoir à chaque nouvelle vulnérabilité signalée dans `usr/bin/minio`.
- **Disque des runners** : la compilation Go de MinIO (caches de modules et de compilation de plusieurs gigaoctets) épuise le disque dans `integration` (fixture `healthy-minio:test`, les 83 tests de `Healthy.Shared.Infrastructure.IntegrationTests` échouent ensemble) et dans `e2e` (16 images construites en parallèle). Étape « Free disk space » ajoutée en tête de ces deux jobs (suppression d'Android, Swift, GHC, CodeQL et Boost préinstallés, `docker image prune`, `df -h` avant et après), en shell, sans action tierce. Vérifiable seulement sur GitHub.
- **Keycloak : reporté à l'itération 14** (décision de l'utilisateur, 16/12/2026). Le scan de `quay.io/keycloak/keycloak:25.0.6` signale 109 vulnérabilités (dont `keycloak-services` 25.0.6, corrigé à partir de 26.6.4 seulement). La montée en 26.8.3 a été essayée : le fournisseur compile et ses 45 tests unitaires passent, mais 23 des 32 tests d'intégration échouent. Causes identifiées : (1) clients `healthy-staff-admin` et `healthy-patient-admin` : `401` sur l'API d'administration (portée `basic`, donc `sub`, absente de leurs portées par défaut) ; (2) audience `healthy-api` absente des jetons professionnels (`account` seulement) ; (3) parcours de connexion (OTP SMS avec le thème `seneya`, inscription, enrôlement TOTP) qui n'aboutissent plus aux pages attendues. À faire aussi : `KC_BOOTSTRAP_ADMIN_USERNAME`/`PASSWORD` à la place de `KEYCLOAK_ADMIN*` (compose, k8s, fixtures Java et .NET, runbook), options SPI au nouveau format (`--spi-<spi>--<fournisseur>--<option>`, avertissement sur `KC_SPI_SMS_SENDER_SIMULATOR_ENABLED`). Tant que la migration n'est pas faite, `scan (keycloak)` et `publish (keycloak)` restent rouges.
- **Publication image par image** (décision de l'utilisateur, 16/12/2026) : `publish` dépendait de tous les `scan`, donc l'échec de Keycloak bloquait la publication des 15 autres images (et les digests suivis par Flux). GitHub Actions ne sait pas lier une branche de matrice à une seule branche d'une autre : `publish` garde `needs: scan` mais s'exécute avec `!cancelled()`, et chaque image n'est poussée qu'après le scan Trivy bloquant de son propre job `publish` (garantie D37 inchangée). `docs/CHAINE_CI_CD.md` mis à jour. Effet : le run `images` reste rouge tant que Keycloak l'est, et `release.yml` échoue de même (version incomplète).
- **Piège d'environnement** : une copie WSL contenant un `target/` ancien du fournisseur empêche Keycloak de démarrer (`PlatformRolesMapper` introuvable, déjà relevé à l'itération 12) ; lancer `./mvnw -B clean verify`.
- **Écart à la règle du test rouge** : changements de configuration d'images et de CI, sans test unitaire possible ; le rouge est le scan Trivy et les jobs en échec, refaits en local (sauf le disque des runners).
- **Images Alpine et cache de build (17/12/2026)** : `scan (backoffice)` et `scan (pro-portal)` échouent sur CVE-2026-38754 (busybox, `busybox-binsh`, `ssl_client` 1.37.0-r32, corrigé en r33). Les Dockerfile web font déjà `apk upgrade`, mais le calque est resservi par le cache GHA (`cache-from: type=gha`) depuis un build antérieur au correctif : un `apk upgrade` exécuté le 17/12 installe r34. Correction durable : argument de build `APK_REFRESH` (date UTC du jour, calculée par `images.yml` et passée aux trois constructions) déclaré juste avant `apk upgrade` dans les trois images web et dans l'image d'exécution de MinIO ; le calque n'est réutilisé que le même jour. Valeur par défaut `local` (compose, CI `integration` et `e2e` sans cache GHA). Les images .NET (Ubuntu, sans `apt upgrade`) ne sont pas concernées : leur correctif passe par le digest de base.
