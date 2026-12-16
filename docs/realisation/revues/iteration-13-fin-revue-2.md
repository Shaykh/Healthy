# Iteration 13 - Fin d'itération (taches 1 a 14) - Revue 2 (contre-revue)

**Base** : `a4cfa60` ; périmètre : `git diff a4cfa60..4e945d0` (commit `4e945d0`, « fix(patient): address end-of-iteration review 1 »), lu dans le contexte de `git diff c69aeb0..4e945d0` ; corrections tracées dans la section « Corrections post-revue (revue de fin 1) » de `docs/realisation/implementation-notes/iteration-13.md:502` · **Relecteur** : sous-agent relecteur · **Verdict** : Conforme (1 Mineur nouveau, non bloquant)

> Contre-revue réalisée le 14/12/2026 sur la branche `iteration/13_comptes_patients`, en contexte vierge.
>
> - **Revue précédente** : `docs/realisation/revues/iteration-13-fin-revue-1.md` (REV-13-001 à 006, tous « A corriger »).
> - **Références** : `CLAUDE.md` ; plan `planning/iteration-13-comptes-patients-et-recette.md` (D3, D6, D8, D10, D14) ; `docs/api-reference/openapi.yaml` ; `docs/events/catalogue-evenements.md` § 4 ; `docs/cadrage/HEALTHY-Securite.md` ; `docs/cadrage/HEALTHY-Architecture-Technique.md` § 7.
> - **Numérotation** : les nouveaux points commencent à `REV-13-007`.

## Synthese

**Les six points de la revue 1 sont corrigés.** Pour chacun, la preuve est dans le code, et un test fige la correction, sauf pour la documentation. Les contrôles de non-régression demandés ont été faits :

- **Tests adaptés** : aucun n'est affaibli (détail dans « Points vérifiés sans remarque »).
- **Migrations** :
  - Patient `PhoneUniqueIncludesPendingDeletion` : `Up` et `Down` symétriques. `CREATE OR REPLACE` conserve le propriétaire et les droits (`REVOKE PUBLIC`, `GRANT healthy_app`). `search_path` et `SECURITY DEFINER` sont repris, et la fonction ne renvoie toujours qu'un `uuid`.
  - Notification `PurgedPatientContactHasNoPhone` : simple contrainte `CHECK`, réversible.
- **RLS** : aucune politique n'est modifiée.
- **`deletionCancelledAt`** et `CancelPendingDeletionFilter` : inchangés. L'annulation d'une suppression n'est plus exposée à la violation d'index, puisque le numéro reste réservé.
- **Garde-fou Flux** : `check-flux-cel.py` n'utilise que la bibliothèque standard (`re`, `sys`), donc ni PyYAML ni `setup-python` sur `ubuntu-latest`. Il est appelé par `validate-k8s.sh:39`, lui-même lancé par le job `k8s` et par `scripts/ci-local/ci-local-wsl.sh:30`.
- **Clients générés** : à jour, puisque la régénération des deux clients laisse un `git status --porcelain` vide.

**Un point mineur nouveau.** La correction de REV-13-005 élargit aussi, sans le dire, la recherche par téléphone de `addDependentGuardian`. Un compte en attente de suppression peut désormais être désigné second responsable d'une personne à charge (REV-13-007).

**Limites déclarées par l'implémenteur** : aucune ne devient un point.

- **`account-deleted` reçu avant `registered`** : `registered` précède la suppression effective d'au moins 30 jours (D10), donc l'inversion suppose une panne longue de la file `registered`. Le cas échoue bruyamment : reprise, puis file d'échec. Sa procédure de rejeu est documentée (`docs/RUNBOOKS.md:489`), et ce n'est pas le scénario de REV-13-003.
- **Garde-fou limité à deux règles CEL** : ce sont les seules règles du CRD `ImagePolicy` qui touchent les champs utilisés par les manifestes. Le contrôle sur serveur (`--dry-run=server`) relève de l'amorçage de Flux, laissé à l'utilisateur et consigné dans la note.
- **`ErrorCodeCoverageTests` limité aux codes littéraux** : le relecteur a cherché tous les littéraux `"patient.…"` et `"compliance.…"` des sources de Patient et de Compliance. Les seuls absents du contrat sont `patient.created` et `patient.updated`, qui sont des clés de routage d'événements (`PatientCreatedEventHandler.cs`, `PatientUpdatedEventHandler.cs`), pas des codes d'erreur. Aucun code n'est construit dynamiquement.

**Statut des points de la revue 1** :

| Point | Gravité | Statut | Preuve |
| --- | --- | --- | --- |
| REV-13-001 : `ImagePolicy` sans `spec.interval` | Majeur | **Corrigé** | `deploy/k8s/flux/images.yaml:29` (et les 15 autres) : 16 `digestReflectionPolicy: Always` pour 16 `interval: 5m` sous `ImagePolicy` (32 `interval: 5m` au total, avec les 16 `ImageRepository`). Garde-fou `deploy/scripts/check-flux-cel.py:13-30`, appelé par `deploy/scripts/validate-k8s.sh:36-40`. Le relecteur l'a rejoué sous WSL : « 16 ImagePolicy checked » sur le fichier corrigé, et code retour 1 avec les 16 politiques nommées sur `git show a4cfa60:deploy/k8s/flux/images.yaml`. La seconde règle du CRD (`interval` seulement avec `Always`) est aussi contrôlée, de même que l'absence d'`ImagePolicy`. Le `--dry-run=server` n'a pas été fait : la note l'explique (`iteration-13.md:511`), et il est reporté à l'amorçage de Flux par l'utilisateur. |
| REV-13-002 : synchronisation Keycloak sur la valeur de l'événement | Majeur | **Corrigé** | Le gestionnaire `phone-changed` pousse `patient.PhoneNumber` (`IdentitySyncHandlers.cs:51-57`), et ne fait rien si la fiche n'a plus de numéro. `deletion-requested` n'agit que si le statut est `DeletionPending` (`:83`). Tests unitaires : `DeletionSupportAndIdentityTests.cs:356` (fiche Z, événement Y, Keycloak reçoit Z, jamais Y), `:371` et `:384`. Test d'intégration sur RabbitMQ et Keycloak réels : `IdentitySyncBrokerKeycloakTests.cs:109`. Commentaires XML, note et CT-13-019 sont à jour. |
| REV-13-003 : `patient_contacts` recréée après la purge | Mineur | **Corrigé** | Pierre tombale : `PatientContact.cs:28` (`IsPurged`), `:41` (`Apply` ignore un contact purgé), `:51-58` (`Purge`). Les gestionnaires ignorent un contact purgé : `PatientPhoneChangedIntegrationEventHandler.cs:21`, `PatientDeletionRequestedIntegrationEventHandler.cs:19`, `PatientAccountDeletedIntegrationEventHandler.cs:23`. Contrainte `CK_PatientContacts_PurgedHasNoPhone` (migration `20261214173439`). Aucun filtre de requête global ne masque les lignes à `DeletedAt` renseigné : seul `ApplyEstablishmentQueryFilters` existe, et `PatientContact` n'est pas `IEstablishmentScoped`. Les lectures voient donc bien la pierre tombale. Tests : `SmsEventHandlersTests.cs:174`, `:193`, `:206` ; `PatientContactTests` (deux tests) ; `SmsInfrastructureTests` ; test d'intégration `SmsConsumersTests.cs:130`. DAT, catalogue, README et RUNBOOKS de Notification sont alignés. |
| REV-13-004 : codes d'erreur absents du contrat | Mineur | **Corrigé** | La boucle de vérification de la revue 1 ne renvoie aucun 0 pour les six codes. Trois codes Compliance de l'itération 12 sont ajoutés en plus (`openapi.yaml`, `uploadVerificationDocument` et `getVerificationDocument`). Le test `ErrorCodeCoverageTests` est ajouté dans les deux API (`Healthy.Patient.Api.Tests/Contract/ErrorCodeCoverageTests.cs:203-213`, et son équivalent dans Compliance) ; la limite reste acceptable (voir plus haut). L'écart 5 de la note est corrigé (`iteration-13.md:166`). Côté client, Kiota est régénéré (commentaires seulement) et le client Angular reste inchangé, ce que la régénération du relecteur confirme. |
| REV-13-005 : unicité du téléphone limitée à `Active` | Mineur | **Corrigé** (voir REV-13-007 pour un effet de bord) | Migration `20261214174908_PhoneUniqueIncludesPendingDeletion.cs:19` et `:35-50` (filtre `"Status" <> 'Deleted'`, strictement équivalent à `IN ('Active','DeletionPending')` puisque `PatientStatus` n'a que trois valeurs, `PatientStatus.cs:4-14`) et `Down` symétrique `:53-67`. Configuration (`PatientConfiguration.cs:95`) et instantané sont alignés. Tests : `DeletionSupportAndIdentityTests.cs:229` ; `PatientDbContextTests` (index et fonction) ; en intégration, `AccountsApiTests.Given_PhoneOfAnAccountPendingDeletion_When_SupportAssignsIt_Then_Conflict409`, `PatientsTableRlsTests.cs:143` et `:179`. Le contrat de `supportChangePatientPhone` est reformulé. |
| REV-13-006 : documentation et trace | Mineur | **Corrigé** | Tableau d'avancement (`iteration-13.md:70-78`) : plus aucune tâche livrée « À faire » ni « en attente ». La seule occurrence restante, ligne 51, appartient au tableau des actions de l'utilisateur (CT-11-017) et reste exacte. `CLAUDE.md:30` : support en lecture seule plus `SupportPhoneChange`, et les quatre motifs. `images.yml:3` annonce 16 composants, avec `grep -c "{ component:"` égal à 32. `docs/CHAINE_CI_CD.md` et le cahier sont aussi corrigés, et la contradiction sur `migrations` est levée. |

**Validations rejouées par le relecteur** (Windows, sans Docker sauf mention, 14/12/2026) :

| Commande | Résultat |
| --- | --- |
| `dotnet test Healthy.Patient/Healthy.Patient.slnx --filter "Category!=Integration"` | Domain 35, Application 124 (+4), Infrastructure 76 (+2), Api 46 (+2), ArchitectureTests 18 : **299 verts** |
| `dotnet test Healthy.Notification/Healthy.Notification.slnx --filter "Category!=Integration"` | Domain 18 (+2), Application 104 (+3), Infrastructure 38 (+1), Api 5, ArchitectureTests 11 : **176 verts** |
| `dotnet test Healthy.Compliance/Healthy.Compliance.slnx --filter "Category!=Integration"` | Domain 43, Application 53, Infrastructure 14, ArchitectureTests 11, Api 11 (+2) : **132 verts** |
| `dotnet format Healthy.Notification/Healthy.Notification.slnx --verify-no-changes` | sans écart |
| `cd Healthy.Web && npm run generate:api` puis `git status --porcelain` | 93 modèles, 13 services ; **sortie vide** |
| `pwsh Healthy.Mobile/scripts/generate-api.ps1` puis `git status --porcelain` | **sortie vide** (client Kiota cohérent avec `openapi.yaml`) |
| WSL : `python3 deploy/scripts/check-flux-cel.py` sur `images.yaml` corrigé puis sur sa version `a4cfa60` | « 16 ImagePolicy checked » ; puis code retour 1, avec les 16 politiques nommées |
| Recherche des littéraux `"patient.*"` et `"compliance.*"` absents de `openapi.yaml` | seuls `patient.created` et `patient.updated`, qui sont des clés de routage |

Passes d'intégration (WSL, Testcontainers) non rejouées. Elles sont consignées vertes dans la note et seront rejouées par la CI de la PR. Les tests d'intégration ajoutés ou adaptés ont été relus un par un (voir plus bas).

## Points

### REV-13-007 — `addDependentGuardian` accepte désormais un compte en attente de suppression comme second responsable

**Gravite** : Mineur
**Emplacement** :

- `Healthy.Patient/src/Healthy.Patient.Application/Commands/AddDependentGuardian/AddDependentGuardian.cs:66-67` : le commentaire parle encore d'un « compte actif », mais l'appel `FindActiveAccountIdByPhoneAsync` couvre désormais `DeletionPending` ;
- `Healthy.Patient/src/Healthy.Patient.Infrastructure/Migrations/20261214174908_PhoneUniqueIncludesPendingDeletion.cs:19` : nouveau corps de la fonction ;
- `Healthy.Patient/src/Healthy.Patient.Application/Deletion/AccountDeletionProcessor.cs:42-47` : à l'échéance, les proches sans autre responsable sont anonymisés ;
- `Healthy.Patient/src/Healthy.Patient.Application/Commands/RemoveDependent/RemoveDependent.cs:51-55` : le contrôle du dernier représentant légal ne regarde pas le statut de l'autre responsable.

**Reference** : D3 (second responsable désigné par le numéro d'un compte patient) ; D10 et `RequestAccountDeletion` (refus pour le seul représentant légal, `patient.deletion_blocked_by_dependent`) ; `CLAUDE.md`, « Façon de travailler », règle 4 (tout écart consigné dans la note).

**Constat** :

- La fonction `patient_find_active_account_by_phone` sert à **trois** appelants : `SupportChangePatientPhone.cs:49`, `UpdateMyPatientProfile.cs:105` et `AddDependentGuardian.cs:67`. REV-13-005 visait les deux premiers, c'est-à-dire l'unicité du numéro.
- Pour le troisième, la nouvelle règle change le comportement. Avant, le numéro d'un compte `DeletionPending` donnait `404`. Désormais, ce compte est désigné second responsable, représentant légal compris.
- Ce changement n'est ni décidé, ni consigné dans la note (section REV-13-005, `iteration-13.md:538-543`, qui ne cite que le support et D7), ni testé : `ProfileAndDependentsTests` ne couvre pas ce cas.
- Conséquence possible :
  1. le représentant légal A d'un mineur C désigne B, en délai de suppression, comme représentant légal ;
  2. A retire ensuite son propre lien, ce que `RemoveDependent` accepte, puisqu'un autre représentant légal existe ;
  3. à l'échéance de B, `AccountDeletionProcessor` constate que C n'a plus d'autre responsable et l'anonymise.

  Le refus de suppression pour le seul représentant légal (D10) est donc contourné, au détriment d'un mineur.
- Le trou de `RemoveDependent`, qui ne tient pas compte du statut de l'autre responsable, existait déjà : B pouvait être représentant légal avant de demander sa suppression. La correction de REV-13-005 lui ouvre seulement un chemin de plus. D'où la gravité mineure.

**Correction attendue** :

1. Test rouge d'abord : `Given_PhoneOfAnAccountPendingDeletion_When_AddingAsSecondGuardian_Then_NotFoundAndNothingPublished` dans `ProfileAndDependentsTests`.
2. Rétablir pour `addDependentGuardian` la recherche des seuls comptes actifs, sans toucher à l'unicité. Deux possibilités :
   - une seconde fonction `SECURITY DEFINER` bornée de la même manière (`search_path` fixé, `REVOKE PUBLIC`, `GRANT healthy_app`, retour `uuid`), ajoutée par une **nouvelle** migration ;
   - un paramètre de statut sur la fonction existante.

   Le refus garde le `404` indistinguable (D3).
3. Corriger le commentaire de `AddDependentGuardian.cs:66`.
4. Consigner dans la note, section REV-13-005, l'effet sur `addDependentGuardian`, et le trou préexistant de `RemoveDependent` comme limite connue. Autre possibilité : le corriger en ne comptant que les représentants légaux `Active`.

**Verification** :

- `dotnet test Healthy.Patient/Healthy.Patient.slnx --filter "Category!=Integration"` vert, nouveau test compris.
- Sous WSL, `dotnet test Healthy.Patient/Healthy.Patient.slnx --filter "Category=Integration"` vert. Si une fonction SQL est ajoutée, `PatientsTableRlsTests` vérifie qu'elle ne renvoie que l'identifiant d'un compte `Active`.
- `grep -n "addDependentGuardian\|AddDependentGuardian" docs/realisation/implementation-notes/iteration-13.md` renvoie la ligne de la section REV-13-005.

**Decision** : A corriger (décision de l'utilisateur le 14/12/2026)

## Points verifies sans remarque

- **Tests existants adaptés, aucun affaibli** :
  - **Notification, quatre tests qui vérifiaient `Remove`** :
    - `Given_AccountDeleted_When_Handling_Then_SmsIsSentBeforeTheContactIsPurged` (`SmsEventHandlersTests.cs:128`). L'ordre « SMS avant purge » reste figé. Le rappel du SMS échoue en `purged-too-early` si le contact est déjà purgé, et le test vérifie ensuite `IsPurged` et un numéro vide. L'assertion est plus précise qu'un simple appel à `Remove`.
    - `Given_SendFailure_When_AccountDeleted_Then_ContactIsNotPurged` : `IsPurged == false` et aucune sauvegarde, assertion équivalente.
    - `SmsInfrastructureTests` : la ligne doit exister, purgée et sans numéro.
    - `SmsConsumersTests.Given_AccountDeleted_When_EventDeliveredTwice_…` : `DeletedAt != null && Phone == ""` sur une base réelle.

    Chaque assertion porte sur l'état observable de la nouvelle règle.
  - **Deux tests unitaires de synchronisation** (`Given_PhoneChanged_When_Syncing_…`, `Given_DeletionRequested_When_Syncing_…`) : seule la mise en place change, pour rendre la fiche cohérente avec l'événement (`ChangePhone`, `RequestDeletion`). Les `Verify` et l'ordre « téléphone puis sessions » sont inchangés.
  - **`AccountDeletionTests.Given_DeletionRequestedAndPhoneChanged_…`** : l'incohérence entre la fiche et l'événement est remplacée par un vrai changement de numéro par l'API du support et par une vraie demande de suppression. Les assertions (`Phone == newPhone`, `LogoutCount` 1 puis 2) sont inchangées. Le scénario est plus réaliste. La portée neuve est justifiée par l'état suivi du contexte précédent.
  - **`PatientsTableRlsTests`, test de la fonction** (`:143`) : l'ancienne assertion « `DeletionPending` ne révèle rien » est **remplacée** par l'assertion inverse et exacte, `ShouldBe(pending)`, puisque la règle a changé. Un cas « compte `Deleted` : rien » est ajouté. Le seed pose bien `KeycloakUserId` (`PatientDatabase.cs:40-47`), donc c'est le filtre de statut qui est testé. La lecture directe de la fiche de A par B reste refusée (`count = 0`). Le nombre d'affirmations augmente.
  - **`PatientKeycloakFixture.ReadUserAsync`** : `null` sur un `404` des sessions a la même sémantique que le `null` existant sur un `404` de l'utilisateur, c'est-à-dire un compte supprimé. Les appelants qui exigent un compte (`!`) échouent toujours s'il manque. Les attentes de type `?.Username == X` ne sont pas satisfaites par `null`. Seule l'attente « compte supprimé » (`IdentitySyncBrokerKeycloakTests.cs:104`) l'accepte, et c'est le résultat voulu.
- **Migration Patient** :
  - l'index garde son nom ;
  - le `Down` restaure dans l'ordre la fonction puis l'index filtré sur `Active` ;
  - l'instantané et `PatientConfiguration` sont alignés.

  Le risque d'échec sur une base qui porte déjà un doublon actif et en attente est consigné. Aucun cas n'existe en recette, puisque l'ancien index l'interdisait dans un sens et Keycloak dans l'autre.
- **Migration Notification** : la contrainte `"DeletedAt" IS NULL OR "Phone" = ''` est compatible avec `Phone` `IsRequired` (chaîne vide) ; `Down` la supprime ; le test du modèle vérifie la contrainte.
- **REV-13-002, interactions** :
  - après anonymisation, `phone-changed` ne pousse rien (numéro nul), et `deletion-requested` ne ferme rien (statut `Deleted`) ; le compte est de toute façon supprimé par `account-deleted` ;
  - le test d'intégration de bout en bout `Given_RealSessionAndPhoneDeletionEvents_…` reste valable sans modification, puisque le changement de numéro passe par l'API.
- **REV-13-003, autres lecteurs** : `PatientContacts` n'est lu que par les quatre gestionnaires patient, et tous traitent la pierre tombale. Aucun autre envoi de SMS ne lit la projection.
- **Garde-fou Flux** :
  - lecture par expressions régulières de la sortie normalisée de `kustomize` (indentation de deux espaces), avec un échec explicite si aucune `ImagePolicy` n'est trouvée, ce qui évite un vert silencieux ;
  - aucune dépendance hors de la bibliothèque standard ;
  - messages en anglais, docstring en français.

  La variable `FLUX_BUILT_OVERRIDE` (`validate-k8s.sh:39`) ne sert qu'à la preuve du rouge et n'est positionnée nulle part dans la CI.
- **Contrat** :
  - les codes ajoutés le sont uniquement dans les `description` (aucun schéma, aucun `operationId` modifié) ;
  - `ContractCoverageTests` de Patient et de Compliance restent verts ;
  - la reformulation du `409` de `supportChangePatientPhone` est conforme à la nouvelle règle.
- **Règles du dépôt** :
  - aucun fichier de test supprimé ;
  - `IPatientContactRepository.Remove` est retiré avec son implémentation, et sans autre appelant ;
  - commentaires XML et note en français, journaux en anglais (`IdentitySyncHandlers.cs:53`, `:85`) ;
  - pas de numéro de téléphone dans les nouveaux journaux.
