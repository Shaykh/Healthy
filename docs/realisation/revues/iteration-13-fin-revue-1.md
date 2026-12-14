# Iteration 13 - Fin d'itération (taches 1 a 14) - Revue 1

**Base** : `c69aeb0` (commit du plan, exclu) ; périmètre : `git diff c69aeb0..HEAD`, soit les commits `b2d9345` (Tasks 1 à 3), `eb1a15b` (Tasks 4 à 7), `777ded1` (Tasks 8 et 9), `8e4a7ac` (Tasks 10 à 12) et `a4cfa60` (Tasks 13 et 14) ; arbre de travail propre · **Relecteur** : sous-agent relecteur · **Verdict** : Corrections requises (aucun Bloquant, 2 Majeurs, 4 Mineurs)

> Revue réalisée le 14/12/2026 sur la branche `iteration/13_comptes_patients`, en contexte vierge. C'est la revue unique de fin d'itération.
>
> - **Références** :
>   - plan `planning/iteration-13-comptes-patients-et-recette.md` (D1 à D17, Tasks 1 à 14, critères d'acceptation 1 à 10, historique) ;
>   - note `docs/realisation/implementation-notes/iteration-13.md` ;
>   - cahier `docs/realisation/recette/iteration-13.md` et matrice `docs/realisation/recette/matrice-tracabilite.md` ;
>   - `CLAUDE.md`, `docs/api-reference/openapi.yaml`, `docs/events/catalogue-evenements.md` (§ 4 « Plateforme (itération 13) », § 6, règle 6.3) ;
>   - `docs/cadrage/HEALTHY-Securite.md` § 4 et § 8, spécifications « Comptes » (RG-001 à RG-009, RG-019, RG-080), DAT § 3, 7, 10, 12 et 13.
> - **Décisions de l'utilisateur, non remises en cause** :
>   - point d'arrêt 1 : textes de consentement `2026-12`, statuts HTTP, forme objet de `Consents`, sémantique de `removeDependent`, fiches d'événements ;
>   - point d'arrêt 2 : `deletionCancelledAt`, RLS activée et forcée sur `Patients` avec la portée nommée `app.patient_system` (quatre motifs, sans second rôle), tests CT-13-019 sur RabbitMQ et Keycloak réels ;
>   - point d'arrêt 3 : `Sms:Provider=Mailpit` refusé en Production, routes anonymes du contrat dans la Gateway ;
>   - point d'arrêt 4 : redirection vers les consentements seulement en l'absence d'historique ; reprise de l'inscription mobile (`RegistrationGate`).
>
>   Elles sont vérifiées comme appliquées (voir « Points vérifiés sans remarque »).
> - **Hors défaut** : relèvent de l'utilisateur et sont consignés comme tels dans la note :
>   - amorçage de Flux et preuve du déploiement continu (CT-13-026, partie 1) ;
>   - recette manuelle ;
>   - CT-11-017 (`mobile-ios.yml`) et mesure sur appareil réel ;
>   - CI de la PR.
>
>   REV-13-001 porte sur un défaut des manifestes, que l'amorçage de Flux révélera.
> - **Numérotation** : `REV-13-001` et suivants.

## Synthese

**Itération livrée et conforme au plan dans l'ensemble.** Les quatorze tâches sont réalisées, à l'exception des étapes laissées à l'utilisateur (Task 13 Steps 3 et 4 pour la partie Flux, Task 14 Steps 2 et 3) :

- contrat (99 opérations, 13 événements avec leurs fiches, règle 6.3 précisée) ;
- identité (client `healthy-patient-admin`, plafonds d'OTP) ;
- Patient (profil, couvertures, proches, support, suppression, synchronisation Keycloak) ;
- Compliance (consentements, projection `guardianships` partagée) ;
- Notification (SMS par Mailpit, `sms_log`, `patient_contacts`) ;
- Gateway, E2E, web patient, application Patient (REV-11-008), Support du back-office ;
- environnement k3s (déployé, smoke test vert d'après la note), documentation.

Points sensibles contrôlés dans le code :

- **RLS de Patient** :
  - `Patients` est sous RLS activée et forcée, avec quatre politiques nommées (`20261214101142_PatientsRowLevelSecurity.cs:49-69`) ;
  - `Coverages` et `DeletionRequests` sont sous RLS activée et forcée ; `Dependencies` passe par `patient_is_guardian_of` (`20261214092557_AddPatientAccounts.cs:22-65`) ;
  - les trois fonctions `SECURITY DEFINER` ont un `search_path` fixé, `EXECUTE` révoqué à `PUBLIC` et accordé à `healthy_app`, et un retour minimal (`uuid`, `integer`, `boolean`).
- **Portée système** :
  - `app.patient_system` est posée à **chaque ouverture** de connexion par l'intercepteur, à partir d'un `AsyncLocal` (`PatientAccountRlsInterceptor.cs:33-35`, `PatientSystemAccess.cs:57-70`) : une connexion remise dans le pool est réécrite à la réouverture ;
  - une valeur fixée dans une méthode `async` ne remonte pas à l'appelant, et `Dispose` restaure la valeur précédente ;
  - la portée n'est ouverte que par les quatre types prévus : `LegacyStaffSystemAccessFilter`, `SupportChangePatientPhone`, les deux consommateurs `identity-sync` et `DueAccountDeletions.ListDueAsync`. `PatientSystemAccessArchitectureTests` le vérifie.
- **Isolation de Compliance** :
  - `consents` est sous RLS activée et forcée, élargie aux seuls liens actifs de `guardianships` (`PatientRlsMigrationExtensions.BuildSql`) ;
  - tests croisés sur deux patients réels : `PatientsTableRlsTests`, `PatientRlsIsolationTests` et `ConsentsApiTests.Given_ConsentOfAnotherPatient_…`.
- **Accès hors portée et ABAC** :
  - D3 : `404` identique pour un numéro inconnu et pour une personne hors portée (`AddDependentGuardian.cs`, même `AccessGuardErrors.OutOfScope`) ;
  - l'aidant est en lecture seule sur les consentements (`GrantConsentCommandHandler`, `RevokeConsentCommandHandler`), et un représentant légal mineur ne peut se rétrograder en aidant.
- **Support** : téléphone masqué sauf les deux derniers chiffres (`PhoneNumbers.Mask`) ; consultation et changement journalisés par `patient.admin-action-recorded`, par l'outbox ; le numéro cherché n'est jamais journalisé.
- **Suppression (D10)** :
  - refus pour le seul représentant légal ; sessions révoquées par le consommateur ;
  - annulation par un jeton dont l'`iat` est postérieur à la demande (`CancelPendingAccountDeletion.cs:38`) ;
  - tâche horaire `FOR UPDATE SKIP LOCKED` (`DueAccountDeletions.cs:116`) ;
  - liste anonymisée conforme à D10 (`Patient.cs:268-285`) ;
  - proches sans autre responsable anonymisés avant le retrait des liens ;
  - consentements non consommés par Compliance, donc conservés ; SMS envoyé avant la purge (`PatientAccountDeletedIntegrationEventHandler.cs:34-37`).
- **Outbox** : aucun `IMessagePublisher` dans un gestionnaire ; seules les deux inscriptions DI habituelles subsistent.
- **Synchronisation Keycloak** :
  - secret jamais journalisé (`KeycloakPatientIdentityAdmin.cs:160-231`) ;
  - droits `view-users` et `manage-users` du seul realm `patients` ;
  - `patient_id` et `phone_number` non modifiables par l'utilisateur (profil déclaratif du realm).
- **Recette k3s** :
  - images par digest, `securityContext` non root, ressources, sondes, NetworkPolicies avec refus par défaut, environnement `Staging` contrôlé par `validate-k8s.sh` ;
  - realms de recette sans utilisateurs de développement ni `healthy-e2e`, secrets par variables ;
  - `deploy/secrets.recette.env` et `deploy/tls/` ignorés par git ; binaires à somme vérifiée, actions épinglées par SHA.

**Constats.**

- **Deux écarts majeurs** :
  - les 16 `ImagePolicy` de Flux seront refusées par l'API Kubernetes (`digestReflectionPolicy: Always` sans `spec.interval`), ce qui empêche le déploiement continu de D14 (REV-13-001) ;
  - la synchronisation du téléphone dans Keycloak applique la valeur de l'événement et non l'état de la base, si bien qu'un rejeu hors d'ordre depuis la DLQ rend au compte un ancien numéro (REV-13-002).
- **Quatre réserves mineures** :
  - projection `patient_contacts` recréée après la purge (REV-13-003) ;
  - codes d'erreur émis mais absents du contrat (REV-13-004) ;
  - unicité du téléphone limitée aux comptes actifs, qui peut faire échouer l'annulation d'une suppression (REV-13-005) ;
  - documentation et trace (REV-13-006).

**Validations rejouées par le relecteur** (Windows, sans Docker, 14/12/2026) :

| Commande | Résultat |
| --- | --- |
| `dotnet test Healthy.Patient/Healthy.Patient.slnx --filter "Category!=Integration"` | Domain 35, Application 120, Infrastructure 74, ArchitectureTests 18, Api 44 : **291 verts** |
| Couverture de Patient, mesurée comme la CI (`--collect:"XPlat Code Coverage"` puis `ReportGenerator`, filtres de `.github/scripts/check-coverage.sh`) | **88,7 %** de lignes, pour un seuil de 88 : passe, avec 0,7 point de marge |
| `dotnet test Healthy.Compliance/Healthy.Compliance.slnx --filter "Category!=Integration"` | Domain 43, Application 53, Infrastructure 14, ArchitectureTests 11, Api 9 : **130 verts** |
| `dotnet test Healthy.Notification/Healthy.Notification.slnx --filter "Category!=Integration"` | Domain 16, Application 101, Infrastructure 37, ArchitectureTests 11, Api 5 : **170 verts** |
| `dotnet test Healthy.Gateway/Healthy.Gateway.slnx --filter "Category!=Integration"` | **75 verts** |
| `dotnet test Healthy.Shared/Healthy.Shared.slnx --filter "Category!=Integration"` | Domain 61, Application 61, ArchitectureTests 134, Web 121, Infrastructure 497 : **874 verts** |
| `dotnet test Healthy.Mobile/tests/Healthy.Mobile.Core.Tests` et `Healthy.Mobile.ArchitectureTests` | **227** et **21 verts** |
| `npx ng test patient-web --watch=false --coverage` | 22 fichiers, **153 verts** ; lignes 98,84 % (seuil 98), branches 100 % (seuil 100) |
| `npx ng test backoffice --watch=false` | 28 fichiers, **324 verts** |
| `npx ng lint` | « All files pass linting » (quatre projets) |
| `bash .github/scripts/check-hardcoded-colors.sh Healthy.Web/projects` | « No hardcoded color » |
| Parité des clés `fr`/`en` (`patient-web`, `backoffice`, `shared/i18n`) ; codes `patient.*` et `compliance.*` émis par le code présents dans `shared/i18n` | parité exacte (171, 344 et 107 clés) ; tous les codes sont traduits |
| Noms de tests cités par le cahier (`Given_…`, `…Tests`) : présence dans le code (`git grep` sur `*.cs`, `*.ts`, `*.java`) | 158 noms extraits ; seuls 3 noms ne correspondent à aucun test, et ce sont des variables d'environnement (`HEALTHY_KC_HOSTNAME`, `HEALTHY_RECETTE_PASSWORD`, `SMOKE_RESOLVE_IP`) : **tous les tests cités existent** |
| `flux install --export` (flux 2.10.2 sous WSL) : règles CEL du CRD `ImagePolicy` | règle « spec.interval must be set when spec.digestReflectionPolicy is set to 'Always' » (voir REV-13-001) |

Passes d'intégration (WSL), Keycloak (`mvnw verify`), E2E, `dotnet format` et régénération des clients : non rejouées. Elles sont consignées dans la note (`ci-local.sh` : `integration` 11 projets, `e2e` 34 tests, `quality` vert) et seront rejouées par la CI de la PR.

## Points

### REV-13-001 — Les `ImagePolicy` de Flux sont refusées par l'API : `digestReflectionPolicy: Always` sans `spec.interval`

**Gravite** : Majeur
**Emplacement** : `deploy/k8s/flux/images.yaml:28` (même défaut sur les 16 `ImagePolicy` du fichier, par exemple `:56`) ; `deploy/scripts/validate-k8s.sh:35`
**Reference** : plan D14 (« l'automatisation d'images de Flux met à jour les digests de l'overlay de recette ») ; critère d'acceptation 9 ; CT-13-026, partie 1 ; Task 13 Step 2 (manifestes Flux validés)
**Constat** :

- Chaque `ImagePolicy` déclare `digestReflectionPolicy: Always` sans `spec.interval`. Le CRD installé par Flux 2.10.2 (`flux install --export`, composant `image-reflector-controller`) porte la règle de validation CEL `has(self.interval) || !has(self.digestReflectionPolicy) || self.digestReflectionPolicy != 'Always'`, avec le message « spec.interval must be set when spec.digestReflectionPolicy is set to 'Always' ».
- `kubectl apply -k deploy/k8s/flux`, la procédure du RUNBOOKS après `flux install`, sera donc refusé par l'API sur les 16 politiques. Sans politique, ni l'automatisation d'images ni le remplacement des digests de substitution `sha256:000…` ne fonctionnent : le déploiement continu de D14 ne peut pas démarrer.
- Le job `k8s` n'a rien vu : `kubeconform` valide le schéma OpenAPI des CRD mais n'évalue pas les règles CEL (`x-kubernetes-validations`). Les schémas sont en outre lus sur la branche `main` du catalogue public, sans version figée (`validate-k8s.sh:11`).
- Ce défaut serait apparu à l'amorçage de Flux par l'utilisateur.

**Correction attendue** :

1. Ajouter `interval: 5m` (ou la valeur de l'`ImageRepository`) au `spec` des 16 `ImagePolicy` de `deploy/k8s/flux/images.yaml`.
2. Ajouter à `validate-k8s.sh` un garde-fou que `kubeconform` n'assure pas : toute `ImagePolicy` qui déclare `digestReflectionPolicy: Always` porte `interval`. Ce peut être un contrôle `yq` ou `python3` sur la sortie de `kustomize build deploy/k8s/flux`, ou une validation `kubectl apply --dry-run=server` dans la passe WSL de `ci-local` si un cluster est disponible.
3. Consigner la correction dans la note, Task 13.

**Verification** :

- `kustomize build deploy/k8s/flux | grep -c "digestReflectionPolicy: Always"` égale le nombre d'`interval:` sous les `ImagePolicy` (16).
- `bash deploy/scripts/validate-k8s.sh` échoue sur une copie de `images.yaml` dont une politique n'a pas d'`interval`, et passe sur le fichier corrigé.
- Sous WSL, sur le cluster k3s, après `flux install` : `kubectl apply -k deploy/k8s/flux --dry-run=server` sans erreur.

**Decision** : A corriger (retenu par l'orchestrateur le 14/12/2026)

### REV-13-002 — La synchronisation du téléphone pousse la valeur de l'événement et non l'état de la base : un rejeu hors d'ordre rend un ancien numéro au compte Keycloak

**Gravite** : Majeur
**Emplacement** : `Healthy.Patient/src/Healthy.Patient.Application/IntegrationEvents/IdentitySyncHandlers.cs:49` (et `:68-74` pour `deletion-requested`)
**Reference** :

- plan, « Analyse de l'itération 12 » : synchronisation qui « recalcule l'attribut complet depuis la base sur ses propres événements (modèle repris ici, D6) » ;
- D6 : file `patient.identity-sync`, « rejouable depuis la DLQ » ;
- CT-13-019 : « rejeu depuis la DLQ sans effet de bord » ;
- RG-080.

**Constat** :

- `PatientPhoneChangedIdentitySyncHandler` lit la fiche du patient, sous la portée `IdentitySynchronisation`, puis appelle `identity.ChangePhoneAsync(subject, integrationEvent.NewPhone, …)`. Il applique donc le numéro **porté par l'événement**, et non `patient.PhoneNumber`, l'état courant.
- Scénario : le support change le numéro de X en Y (événement A), Keycloak est indisponible, A part en DLQ. Le support change ensuite le numéro de Y en Z (événement B), qui réussit : Keycloak a pour nom d'utilisateur Z. Le rejeu de A depuis la DLQ, procédure du RUNBOOKS, remet le nom d'utilisateur à Y. Patient garde Z, et le patient ne peut plus se connecter avec son numéro réel.
- Le test de rejeu (`Given_KeycloakDown_…_ReplayedFromTheDlqAppliesTheEffectExactlyOnce`) ne couvre que `patient.registered`, pour lequel la valeur est immuable.
- Même défaut, en moins grave, sur `deletion-requested` : un rejeu tardif, après une annulation (`patient.deletion-cancelled`), ferme toutes les sessions d'un compte redevenu actif. Le statut n'est pas contrôlé.

**Correction attendue** :

1. Test rouge d'abord. Dans `PatientPhoneChangedIdentitySyncHandler`, pousser `patient.PhoneNumber`, l'état de la base. Si la fiche n'a plus de numéro (patient anonymisé), ne rien faire.
2. Dans `PatientDeletionRequestedIdentitySyncHandler`, ne fermer les sessions que si `patient.Status == PatientStatus.DeletionPending`.
3. Adapter le commentaire XML, consigner dans la note et compléter CT-13-019 dans le cahier.

**Verification** :

- Test unitaire `Given_OlderPhoneChangedReplayed_When_Consumed_Then_KeycloakReceivesTheCurrentPhoneOfTheDatabase` dans `Healthy.Patient.Application.Tests` : la fiche porte Z, l'événement porte Y, et le faux `IPatientIdentityAdmin` reçoit Z.
- Test unitaire `Given_DeletionCancelled_When_DeletionRequestedIsReplayed_Then_NoSessionIsClosed`.
- `dotnet test Healthy.Patient/Healthy.Patient.slnx --filter "Category!=Integration"` vert.

**Decision** : A corriger (retenu par l'orchestrateur le 14/12/2026)

### REV-13-003 — La projection `patient_contacts` est recréée après la purge par un événement tardif

**Gravite** : Mineur
**Emplacement** : `Healthy.Notification/src/Healthy.Notification.Application/IntegrationEvents/PatientContactProjection.cs:12-16` ; appels dans `PatientRegisteredIntegrationEventHandler.cs:20` et `PatientPhoneChangedIntegrationEventHandler.cs:25`
**Reference** : D8 (« projection `patient_contacts` … purgée à `patient.account-deleted` », « insensible à l'ordre » selon la note, Task 8) ; D10 et RG-007 (téléphone effacé à l'échéance)
**Constat** :

- `patient.account-deleted` supprime la ligne (`PatientAccountDeletedIntegrationEventHandler.cs:37`) sans laisser de trace.
- Un `patient.registered` ou un `patient.phone-changed` livré ensuite, par exemple un rejeu de DLQ après une panne de Mailpit ou de l'agrégateur, ne trouve pas de ligne. `ApplyAsync` crée alors un nouveau contact : le numéro du patient supprimé est de nouveau conservé, sans échéance.
- La protection par date (`LastEventAt`) ne joue que si la ligne existe. La projection n'est donc pas insensible à l'ordre vis-à-vis de la purge.

**Correction attendue** :

- Conserver une pierre tombale : ligne gardée avec `Phone` vidé et `DeletedAt`, ou table des patients purgés. Un événement de contact pour un patient purgé est ignoré.
- Test rouge d'abord, consigné dans la note.

**Verification** :

- Test `Given_ContactPurged_When_RegisteredOrPhoneChangedArrivesLate_Then_NoContactIsRecreated` dans `Healthy.Notification.Application.Tests`.
- `dotnet test Healthy.Notification/Healthy.Notification.slnx --filter "Category!=Integration"` vert.

**Decision** : A corriger (retenu par l'orchestrateur le 14/12/2026)

### REV-13-004 — Codes d'erreur émis par le code et absents du contrat

**Gravite** : Mineur
**Emplacement** :

- `Healthy.Patient/src/Healthy.Patient.Domain/Accounts/PatientErrors.cs:14`, `:37` et `:41` ;
- `Healthy.Patient/src/Healthy.Patient.Application/Queries/SupportGetAccount/SupportGetAccount.cs:36` ;
- `Healthy.Patient/src/Healthy.Patient.Application/Commands/SupportChangePatientPhone/SupportChangePatientPhone.cs:47` ;
- `docs/api-reference/openapi.yaml:1596` (`getMyPatientProfile`) et `:1697` (`updateDependent`).

**Reference** : `CLAUDE.md`, conventions de la plateforme (« Contrat d'abord » ; « Erreurs : problem+json avec un code stable `<domaine>.<raison>` » ; « si le code diverge, corriger d'abord le contrat ») ; D2 (codes d'erreur) ; note, écart 5 de la Task 3 (« `404` … aucun code d'erreur dédié »)
**Constat** :

- Six codes stables sont renvoyés par les services et traduits dans `shared/i18n` et dans `ErrorMessages*.resx`, sans figurer nulle part dans `openapi.yaml` (`grep -c` égal à 0 pour chacun) :
  - `patient.legal_representative_required` (`403` de l'aidant sur `updateDependent` et `addDependentGuardian`) ;
  - `patient.profile_not_found` (`404` de `getMyPatientProfile`) ;
  - `patient.not_found` (`supportGetAccount`, `supportChangePatientPhone`) ;
  - `patient.invalid_phone` ;
  - `patient.invalid_coverage` ;
  - `compliance.unknown_consent_kind`.
- La note affirme pour `getMyPatientProfile` qu'il n'y a « aucun code d'erreur dédié », alors que `patient.profile_not_found` est émis et que le web s'appuie sur le `404`.

**Correction attendue** :

- Documenter ces codes dans la `description` des opérations concernées, comme les autres codes de l'itération, puis régénérer les deux clients (les descriptions passent dans les commentaires générés).
- Corriger l'écart 5 de la note.

**Verification** :

- `for c in patient.legal_representative_required patient.profile_not_found patient.not_found patient.invalid_phone patient.invalid_coverage compliance.unknown_consent_kind; do grep -c "$c" docs/api-reference/openapi.yaml; done` : aucun 0.
- `cd Healthy.Web && npm run generate:api && git status --porcelain projects/shared/api` puis `pwsh Healthy.Mobile/scripts/generate-api.ps1` : clients à jour et commités.

**Decision** : A corriger (retenu par l'orchestrateur le 14/12/2026)

### REV-13-005 — Unicité du téléphone limitée aux comptes `Active` : un numéro en attente de suppression peut être réattribué, puis l'annulation échoue en silence

**Gravite** : Mineur
**Emplacement** :

- `Healthy.Patient/src/Healthy.Patient.Infrastructure/Migrations/20261214092557_AddPatientAccounts.cs:236` (filtre de `IX_Patients_PhoneNumber_ActiveAccounts`) ;
- `Healthy.Patient/src/Healthy.Patient.Infrastructure/Migrations/20261214101142_PatientsRowLevelSecurity.cs:29` (`patient_find_active_account_by_phone`) ;
- `Healthy.Patient/src/Healthy.Patient.Api/Filters/CancelPendingDeletionFilter.cs:29-31`.

**Reference** : D10 et RG-007 (« annulables par une reconnexion ») ; US-018 c3 (`409` si le numéro est celui d'un autre compte) ; D6 (unicité parmi les comptes actifs, posée pour RG-008 et non pour les comptes en attente de suppression)
**Constat** :

- Un compte `DeletionPending` n'est pas « actif » au sens de l'index filtré et de la fonction. `supportChangePatientPhone` accepte donc d'attribuer à un autre compte le numéro d'un patient en délai de suppression : pas de `409`.
- La synchronisation Keycloak échoue ensuite, puisque le nom d'utilisateur est pris, et part en DLQ.
- Si le patient d'origine se reconnecte, `CancelDeletion` le repasse `Active`. L'enregistrement viole l'index unique, et `CancelPendingDeletionFilter` journalise l'exception sans bloquer. La demande reste en cours et le compte sera anonymisé à l'échéance, malgré la reconnexion.

**Correction attendue** :

- Considérer qu'un compte `DeletionPending` occupe son numéro : filtre `"Status" IN ('Active', 'DeletionPending')` de l'index et de la fonction, par une **nouvelle** migration, et même règle dans `IsPhoneUsedByAnotherActiveAccountAsync`.
- Tests rouges d'abord ; consigner dans la note.

**Verification** :

- Test d'intégration (WSL) `Given_PhoneOfAnAccountPendingDeletion_When_SupportAssignsIt_Then_Conflict409` dans `AccountsApiTests`.
- Test de migration : la définition de l'index et de la fonction contient `DeletionPending`.
- `dotnet test Healthy.Patient/Healthy.Patient.slnx --filter "Category=Integration"` vert sous WSL.

**Decision** : A corriger (retenu par l'orchestrateur le 14/12/2026)

### REV-13-006 — Documentation et trace : tableau d'avancement périmé, `CLAUDE.md` inexact sur la portée système, décompte des images

**Gravite** : Mineur
**Emplacement** : `docs/realisation/implementation-notes/iteration-13.md:73-77` ; `CLAUDE.md:30` ; `.github/workflows/images.yml:3`
**Reference** : `CLAUDE.md`, « Façon de travailler », règle 4 (trace tenue dans la même tâche) ; plan Task 14 Step 1 (documentation alignée sur le réalisé)
**Constat** :

1. Le tableau « Avancement des taches » de la note indique encore :
   - Task 3 « en attente de validation de l'utilisateur (point d'arrêt 1) » ;
   - Task 9 « en attente de validation » ;
   - Tasks 10 à 14 « À faire ».

   Or les sections suivantes de la note les décrivent comme livrées.
2. `CLAUDE.md:30` est inexact sur deux points :
   - il affirme que « le rôle de support ne lit que la vue `support_patient_accounts` », alors que `supportChangePatientPhone` lit et écrit `Patients` sous la portée `SupportPhoneChange` ;
   - il décrit la portée `app.patient_system` comme servant à la « tâche de suppression, jointures sans contexte patient », alors qu'elle couvre quatre motifs fermés : `LegacyStaffRoutes`, `IdentitySynchronisation`, `SupportPhoneChange`, `AccountDeletionTask`. Ce sont eux que `PatientSystemAccessArchitectureTests` fige.
3. L'en-tête de `images.yml` annonce « 14 published components » et énumère 9 API, la Gateway, 3 applications web, `migrations`, `keycloak` et `minio`, soit **16** entrées de matrice ; c'est aussi le nombre d'`ImageRepository` de Flux. La note (Task 13 Step 1) reprend « 14 composants ».

**Correction attendue** :

- Mettre à jour le tableau d'avancement de la note.
- Corriger la puce de `CLAUDE.md` : support = vue en lecture seule plus portée `SupportPhoneChange` pour le changement de numéro ; liste des quatre motifs.
- Corriger le décompte à 16 dans `images.yml` et dans la note.

**Verification** :

- `grep -n "À faire\|en attente" docs/realisation/implementation-notes/iteration-13.md` ne renvoie plus de ligne du tableau d'avancement pour une tâche livrée.
- `grep -n "LegacyStaffRoutes" CLAUDE.md` renvoie la puce de l'itération 13.
- `grep -c "{ component:" .github/workflows/images.yml` vaut 32 (deux matrices de 16) et l'en-tête annonce 16.

**Decision** : A corriger (retenu par l'orchestrateur le 14/12/2026)

## Points verifies sans remarque

- **Contrat d'abord (D2, D4)** :
  - les 5 opérations ajoutées portent `operationId`, `x-service`, `x-policy` et `x-abac` ;
  - `IdempotencyKey` figure sur `addDependent`, `addDependentGuardian` et `grantConsent`, et `[Idempotent]` est sur exactement ces trois actions (`MyPatientAccountController.cs:197` et `:248`, `ConsentsController.cs:53`) ;
  - `getConsentRequirements` est anonyme (`[AllowAnonymous]`), avec une route Gateway `anonymous` dédiée ;
  - `AnonymousRoutesContractTests` confronte la configuration de la Gateway au contrat ;
  - le doublon `'403'` était absent, et le test de lecture stricte du YAML est livré ;
  - le `403` et le `404` de `grantConsent` et `revokeConsent` sont bien au contrat.
- **Politiques** : les routes `/me` relèvent de `Policies.PatientSelf` (POL-120), les routes de support de `Policies.SupportAccounts` (POL-193) ; `ContractCoverageTests` de Patient et de Compliance sont verts ; les listes `legacy-endpoints.txt` et `legacy-policies.txt` sont inchangées (aucune hausse).
- **Événements** :
  - les 13 records de `Healthy.Shared.IntegrationEvents` sont conformes aux fiches du § 4 (`PlatformEventContractTests`, 32 événements) ;
  - `patient.admin-action-recorded` est classé `Internal` ;
  - le téléphone figure seulement dans `patient.registered` et `patient.phone-changed` (`SmsConsumedEventsContractTests.Given_PhoneEvents_…`), consommés uniquement par Notification et par Patient lui-même (`git grep` des abonnements) ;
  - aucune donnée de santé ni valeur de profil dans un événement : `ChangedFields` ne porte que des noms de champs.
- **Outbox** : tous les gestionnaires de Patient, de Compliance (`ConsentGrantedEventHandler`, `ConsentRevokedEventHandler`) et de Notification écrivent par `IOutboxWriter` ; aucun `IMessagePublisher` dans un gestionnaire.
- **Portée système (décision du point d'arrêt 2)** :
  - jamais active par défaut ;
  - réécrite à chaque ouverture de connexion, donc sans effet de pool ;
  - `AsyncLocal` isolé par flux et restauré par `Dispose` ;
  - le filtre des routes héritées n'est posé que sur `PatientsController` (`[ServiceFilter]`), après l'autorisation ;
  - motifs figés par test d'architecture.
- **Fonctions `SECURITY DEFINER`** : `search_path = public, pg_temp`, `REVOKE ALL … FROM PUBLIC`, `GRANT EXECUTE` à `healthy_app` seul ; elles ne renvoient qu'un `uuid`, un `integer` ou un `boolean`. La politique `patient_owner_read` est limitée à `CURRENT_USER`, le rôle de migration.
- **Projection `guardianships`** : idempotente, insensible à l'ordre (date du dernier événement, pierre tombale `RemovedAt`), avec un lecteur qui exclut les liens retirés. `PatientGuardianshipReader` remplace `NoGuardianshipReader` dans Patient ; `NoGuardianshipReader` reste le défaut ailleurs.
- **Suppression** :
  - exécution unique : `FOR UPDATE SKIP LOCKED` dans une transaction ; stratégie d'exécution avec `ChangeTracker.Clear` ; `AccountDeletionTests` avec deux instances ;
  - horloge injectée ;
  - anonymisation : nom, prénom, téléphone, e-mail, adresse, commune, contact d'urgence ; année de naissance seule ; couvertures supprimées ; liens retirés avec `patient.dependent-removed` ; `patient.account-deleted` porte l'identifiant seul ;
  - compte Keycloak supprimé par le consommateur, puis identifiant effacé de `DeletionRequests`.
- **Notification et SMS** :
  - gabarits ASCII de 160 caractères au plus, testés un par un ;
  - `SmsLogs` ne garde ni texte ni numéro en clair (numéro masqué) ;
  - idempotence par l'index `(SourceEventId, Template, Recipient)` et par `ProcessedIntegrationMessages` ;
  - SMS aux deux numéros sur `phone-changed` ;
  - `Mailpit` et `Simulator` refusés en Production (`DependencyInjection.cs`, `AddSmsSender`), avec test ;
  - numéros masqués dans tous les journaux (relecture des `Log*` ajoutés par le diff).
- **Plafonds d'OTP (REV-11-011)** :
  - `X-Forwarded-For` n'est lu que si le pair TCP est un proxy de confiance ;
  - l'en-tête est lu depuis la droite, et une entrée illisible le fait écarter (`ClientAddressResolver.java:70-90`) ;
  - plafond global horaire ;
  - `ClientAddressResolverTest`, `OtpServiceTest` et `SendCeilingsIT`.
- **Gateway** : routes `consents-v1`, `consents-requirements-v1` (anonyme) et `support-accounts-v1` (plus spécifique que `support-v1`) ; `SupportRoutingTests` avec trois backends réels. Journalisation du forwarder YARP au niveau `Warning` (REV-12-001), donc numéro cherché non journalisé.
- **Web patient** :
  - gardes `registrationGuard` et `onboardingGuard`, avec la décision du point d'arrêt 4 appliquée (`consentsEverGranted`) ;
  - bandeau `deletionCancelledAt` montré une fois par date ;
  - aidant en lecture seule ;
  - traductions `fr` et `en` complètes ; rôles de la charte uniquement ;
  - seuil de couverture relevé à 98 % de lignes (branches 100 %).
- **Mobile** :
  - `BearerTokenHandler` : un seul rafraîchissement, second `401` rendu tel quel ; requête clonée avec son corps mis en mémoire tampon, ses en-têtes (dont `Idempotency-Key`) et ses options ;
  - `RegistrationGate` (reprise à l'étape des consentements) ;
  - seuil `Mobile.Core` relevé de 97 à 98.
- **Back-office** : recherche E.164 guidée, fiche au téléphone masqué, changement de numéro avec motif obligatoire, confirmation et `409` traduit ; seuils relevés à 91 % des lignes et 77 % des branches.
- **Recette k3s** :
  - `securityContext` (`runAsNonRoot`, `seccompProfile`, `capabilities.drop: ALL`), requêtes et limites, sondes `startup`, `readiness` et `liveness` ;
  - `automountServiceAccountToken: false` ;
  - NetworkPolicies avec refus par défaut ;
  - `ASPNETCORE_ENVIRONMENT=Staging`, garde-fou de `validate-k8s.sh` ;
  - realms de recette générés (`build-recette-realms.py`, contrôle `--check`), sans utilisateurs de développement ni `healthy-e2e`, avec des secrets en `${…}` ;
  - automatisation d'images qui ne pousse que sur `deploy/recette` ;
  - Dockerfiles `patient-web` et `pro-portal` sur `nginx-unprivileged` (`USER 101`), bases épinglées par digest ;
  - job `k8s` : outils installés par `install-tools.sh`, à somme SHA-256 vérifiée, actions épinglées par SHA.
- **Règles du dépôt** :
  - aucun fichier de test supprimé ; les tests modifiés sont étendus ou renommés en plus strict (`PlatformEventContractTests` de 19 à 32 événements, `app.routes.spec.ts`, `home.component.spec.ts`, `AdminAuditConsumerTests` étendu à `patient`) ;
  - `.github/coverage-thresholds.json` ne baisse aucun seuil ;
  - projets d'intégration de Patient, Compliance, Notification et Shared présents dans le job `integration` ;
  - documentation et commentaires XML en français, code et journaux en anglais.
- **Traçabilité** : la matrice porte une section « Iteration 13 » (US-001 c4 à US-018, REV-11-008, REV-11-011, CT-11-017, renvois de D1) ; tous les tests automatisés cités par le cahier existent.
