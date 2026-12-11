# Iteration 12 - Fin d'itération (taches 1 a 13) - Revue 1

**Base** : `3edda8a` (commit du plan, exclu) ; périmètre : `git diff 3edda8a` + fichiers non suivis. Il comprend les commits `91a6126` (Tasks 1 à 3), `2fa9c00` (Tasks 4 à 6) et `37f59bb` (Tasks 7 à 10), ainsi que l'arbre de travail non commité du point d'arrêt 4 (Tasks 11 à 13) · **Relecteur** : sous-agent relecteur · **Verdict** : Corrections requises (4 Majeurs, 1 Mineur, aucun Bloquant)

> Revue réalisée le 09/12/2026 sur la branche `iteration/12_professionnels`, en contexte vierge. C'est la revue unique de fin d'itération.
>
> - **Références** : plan `planning/iteration-12-professionnels-et-etablissements.md` (D1 à D18, Tasks 1 à 13, critères d'acceptation 1 à 8, historique) ; note `docs/realisation/implementation-notes/iteration-12.md` ; cahier `docs/realisation/recette/iteration-12.md` ; matrice `docs/realisation/recette/matrice-tracabilite.md` ; `CLAUDE.md` ; `docs/api-reference/openapi.yaml` ; `docs/events/catalogue-evenements.md` § 4 (« Plateforme (itération 12) ») et § 6 ; `docs/cadrage/HEALTHY-Securite.md` § 4 et § 8 ; `docs/SECURITE.md` § 6 ; spécifications « Comptes » (US-007 à US-016, US-019).
> - **Décisions de l'utilisateur, non remises en cause** : D1 (US-016 partielle), D8 (e-mails par Notification seule), et les décisions des points d'arrêt 1, 2 et 3. Pour le point d'arrêt 1 : `directory.establishment-submitted`, `Name` dans les événements d'établissement, `directory.missing_site`, `revokeMembership`, jeton d'invitation dans `staff.member-invited`, référentiels. Pour le point d'arrêt 2 : vue `practitioner_establishments`, MinIO construit depuis les sources, rappels `D-1@HH:MM`, `registrationEmailAsUsername`. Pour le point d'arrêt 3 : `MembershipLinks` hors RLS, `staff.professional-verification-withdrawn`, limite de 12 Mio, portée `basic`, contrôle du praticien d'un acte, `Invitations:BaseUrl`. REV-12-001 ne remet pas en cause le jeton dans l'événement : il relève que la condition posée à son acceptation (« jamais journalisé ») n'est pas tenue.
> - **Hors défaut** : la recette manuelle (volets navigateur des CT-12-001 à 016, 024, 025) et la CI de la PR (Task 13, Step 3) relèvent de l'utilisateur.
> - **Numérotation** : `REV-12-001` et suivants.

## Synthese

**Itération livrée et conforme au plan dans l'ensemble.** Les treize tâches sont réalisées : contrat (91 opérations, 19 événements de plateforme avec leurs fiches), infrastructure (PostGIS 19, MinIO, Mailpit, realm), services Compliance et Directory, extension de Staff, synchronisation Keycloak, e-mails, Gateway, parcours E2E 3.2, portail pro, back-office, documentation et cahier de recette. Les écarts sont consignés dans la note, et les décisions des points d'arrêt y sont appliquées.

Points sensibles contrôlés dans le code :

- **Politiques et contrat** : chaque route servie porte la politique de son `x-policy` (`ContractCoverageTests` des trois services, `legacy-policies.txt` vide pour Directory et Compliance). Les `[Idempotent]` correspondent exactement aux opérations qui déclarent `IdempotencyKey` (`createEstablishment`, `addSite`, `inviteMember`, `acceptInvitation`, `createAct`, `uploadVerificationDocument`). L'ABAC est appliqué dans les handlers par `IAccessGuard`, avec `404` hors portée.
- **Back-office sur un établissement** : les actions `verify`, `reject` et `suspend` positionnent explicitement le contexte de la cible (`VerifyEstablishmentCommandHandler.cs:30`, `SuspendEstablishmentCommandHandler.cs:30`).
- **Isolation** : RLS créée dans les migrations, avec des tests croisés :
  - Directory : `Establishments`, `Sites`, `EstablishmentSettings`, `EstablishmentDocuments`, `EstablishmentPractitioners` ;
  - Staff : `Memberships`, `Acts` ;
  - Notification : `EstablishmentAdmins`.

  Les tables transverses sont justifiées (`Professionals`, `MembershipLinks`, `ReferentialEntries`, `ProfessionalContacts`, `verification_documents`, `admin_audit_log`). Le rôle système de Directory est limité à deux vues, ce que vérifient un test d'architecture et un test de migration.
- **Invitations** : jeton préfixé par l'établissement. Seule l'empreinte SHA-256 est stockée, et elle est comparée en temps constant. L'adresse du compte doit être celle de l'invitation (`AcceptInvitationCommandHandler.cs:40`). Une invitation expire à 7 jours.
- **Audit (D14)** : chaque action administrative est écrite par l'outbox dans la même transaction (`verify`, `reject`, `suspend`, `lift-suspension`, `upsert-referential`, `support-view`). Les lectures de justificatifs par un rôle de plateforme sont journalisées avant l'émission du lien (`GetVerificationDocumentLinkQueryHandler.cs:41-47`). `admin_audit_log` est en ajout seul, prouvé sur base réelle.
- **Justificatifs** : type reconnu par la signature, 10 Mo au plus, clé d'objet aléatoire, nom assaini. Le nom de fichier ne figure jamais dans l'événement. Un objet orphelin est supprimé si l'écriture en base échoue.
- **Outbox** : aucun handler n'utilise `IMessagePublisher`.

**Constats.**

- Quatre écarts majeurs :
  - le jeton d'invitation et l'adresse e-mail cherchée par le support sont écrits en clair dans les journaux de la Gateway (REV-12-001) ;
  - l'écran des actes est réservé à `establishment_admin`, alors que US-011 et POL-141 en font l'écran du praticien (REV-12-002) ;
  - la conformité des événements à leur fiche (critère 7, CT-12-023) n'est pas figée par des tests (REV-12-003) ;
  - la règle d'architecture 5.A.3 (aucune dépendance entre services) ne voit ni Directory ni Compliance (REV-12-004).
- Une réserve mineure : documentation et trace (REV-12-005).

**Validations rejouées par le relecteur** (Windows, sans Docker, 09/12/2026) :

| Commande | Résultat |
| --- | --- |
| `dotnet build healthy.slnx` | 0 avertissement, 0 erreur |
| `dotnet test Healthy.Staff/Healthy.Staff.slnx --filter "Category!=Integration"` | Domain 85, Application 148, ArchitectureTests 15, Infrastructure 65, Api 55 : **368 verts** |
| `dotnet test Healthy.Directory/Healthy.Directory.slnx --filter "Category!=Integration"` | Domain 71, Application 38, ArchitectureTests 14, Infrastructure 26, Api 3 : **152 verts** |
| `dotnet test Healthy.Compliance/Healthy.Compliance.slnx --filter "Category!=Integration"` | Domain 39, Application 30, ArchitectureTests 11, Infrastructure 14, Api 6 : **100 verts** |
| `dotnet test Healthy.Notification/Healthy.Notification.slnx --filter "Category!=Integration"` | Domain 13, Application 72, ArchitectureTests 11, Infrastructure 19, Api 5 : **120 verts** |
| `dotnet test Healthy.Gateway/Healthy.Gateway.slnx --filter "Category!=Integration"` | **56 verts** |
| `dotnet test Healthy.Shared/Healthy.Shared.slnx --filter "Category!=Integration"` | Domain 60, ArchitectureTests 67, Application 61, Web 116, Infrastructure 479 : **783 verts** |
| `dotnet test Healthy.Mobile/tests/Healthy.Mobile.Core.Tests` | **97 verts** (dont `ErrorCatalogSyncTests`) |
| `npx ng test shared --watch=false` | 26 fichiers, **202 verts** |
| `npx ng test pro-portal --watch=false` | 13 fichiers, **115 verts** |
| `npx ng test backoffice --watch=false` | **264 verts** lancé seul. Lancé en même temps que les tests .NET, 10 tests ont dépassé le délai de 5 s : à chaque fois le premier test d'un fichier, dont 7 fichiers antérieurs à l'itération (patients, staff, tableau de bord). C'est la charge du poste, non un défaut de l'itération. |
| `npx ng lint` | vert |
| `bash .github/scripts/check-hardcoded-colors.sh Healthy.Web/projects` | « No hardcoded color » |
| Parité des clés `fr`/`en` (`pro-portal`, `backoffice`, `shared/i18n`) et existence des clés utilisées dans les gabarits | aucune clé manquante (script du relecteur) |
| Codes d'erreur `staff.*`, `directory.*`, `compliance.*`, `verification.*` émis par le code : présence dans `shared/i18n/assets/{fr,en}.json` et `ErrorMessages.resx` | les 36 codes sont tous traduits |

Passes d'intégration (WSL), Keycloak et E2E : non rejouées (consigne). Elles sont consignées dans la note : Shared 76, Directory 38, Compliance 13, Staff 44, Notification 42, Keycloak 23 et E2E 28.

## Points

### REV-12-001 — Le jeton d'invitation et l'adresse cherchée par le support sont écrits en clair dans les journaux de la Gateway

**Gravite** : Majeur
**Emplacement** :

- `Healthy.Gateway/src/Healthy.Gateway/appsettings.json:6` : `"Yarp": "Information"` ;
- `Healthy.Staff/src/Healthy.Staff.Api/Controllers/MembershipsController.cs:84` et `:95` : jeton dans le chemin (`invitations/{token}`, `invitations/{token}/accept`), conforme au contrat ;
- `docs/api-reference/openapi.yaml`, `supportSearchProfessionals` (`GET /api/v1/support/professionals?email=`) ;
- contrats qui l'interdisent :
  - `docs/events/catalogue-evenements.md:299` : « jamais journalisé », « secret : ne jamais journaliser » ;
  - `docs/SECURITE.md:116` : « jamais dans un journal (adresse masquée), jamais le lien d'invitation dans un journal » ;
  - note, « Décisions du point d'arrêt 1 », point 5 : mitigation « aucune journalisation ».

**Reference** : décision 5 de l'utilisateur au point d'arrêt 1 (risque accepté **sous condition** de non-journalisation) ; `CLAUDE.md` (aucune donnée sensible dans un journal) ; D8 (« adresse journalisée masquée »).

**Constat** :

- YARP 2.3 écrit à chaque requête relayée, au niveau `Information`, le message `Proxying to {targetUrl} {version} {versionPolicy} {isStreaming}` (constaté dans `Yarp.ReverseProxy.dll` 2.3.0). `targetUrl` est l'URL complète de destination, chemin et requête compris.
- La Gateway garde la catégorie `Yarp` au niveau `Information` et aucun fichier ni variable de la pile ne la relève.
- Chaque `GET /api/v1/invitations/{token}` et chaque `POST …/accept` écrivent donc le jeton en clair dans le journal de la Gateway. Ce jeton est valable 7 jours et sert une seule fois. De même, chaque recherche du support y écrit l'adresse e-mail cherchée.
- Le service Staff, lui, n'écrit rien (`Microsoft.AspNetCore: Warning`). Le défaut est propre à la Gateway, qui n'a aucun test sur ce point.
- La mitigation principale reste en place : l'acceptation exige l'adresse du compte, d'où Majeur et non Bloquant. Mais la condition posée à l'acceptation du risque n'est pas tenue, et l'adresse d'un professionnel est une donnée personnelle.
- Accessoirement, `IdempotencyFilter.cs:59` (Shared) inclut le chemin, donc le jeton, dans la clé Redis de réservation de `acceptInvitation`. Ce n'est pas un journal, mais c'est une copie en clair hors de Staff, pour la durée de rétention de la réservation.

**Correction attendue** :

1. Dans `Healthy.Gateway/src/Healthy.Gateway/appsettings.json`, abaisser la catégorie du transfert, par exemple `"Yarp.ReverseProxy.Forwarder": "Warning"`, en conservant `Yarp` à `Information` pour le reste.
2. Autre possibilité : un filtre de journalisation qui masque le segment après `/invitations/` et le paramètre `email` dans les messages de la Gateway.
3. Facultatif : dans `IdempotencyFilter`, hacher le chemin dans la clé Redis (SHA-256) plutôt que de l'y écrire en clair.
4. Consigner la correction dans la note, à la section « Limites restantes » (jeton d'invitation).

**Verification** :

- Nouveau test dans `Healthy.Gateway.Tests` : un fournisseur de journaux qui capture les messages de l'hôte de test, un relais vers une destination simulée, puis `GET /api/v1/invitations/<jeton>` et `GET /api/v1/support/professionals?email=a%40b.ci`. Aucun message capturé ne contient `<jeton>` ni `a@b.ci`.
- Le test est rouge avant la correction.
- `dotnet test Healthy.Gateway/Healthy.Gateway.slnx --filter "Category!=Integration"` reste vert.

**Decision** : A corriger

### REV-12-002 — L'écran des actes est réservé à l'administrateur : le praticien de US-011 ne peut pas définir ses actes

**Gravite** : Majeur
**Emplacement** :

- `Healthy.Web/projects/pro-portal/src/app/app.routes.ts:36-40` : route `acts` gardée par `establishmentAdminGuard` ;
- `Healthy.Web/projects/pro-portal/src/app/features/establishment/acts/acts.component.ts:20` : « écran réservé à l'`establishment_admin` » ;
- note, Task 11 (« sous-écrans `members`, `acts`, `settings` protégés par `establishmentAdminGuard` »), sans écart consigné.

**Reference** :

- US-011 : « **En tant que praticien** je veux définir mes motifs de consultation, leur durée et leur tarif » ;
- POL-141 (`docs/cadrage/HEALTHY-Securite.md:94`) : « `practitioner` (ses actes), `establishment_admin` », condition `own-agenda` ;
- D13 ; CT-12-011 (« un praticien ne gère que ses actes, l'administrateur tous ») ; critère d'acceptation 4 du plan ;
- règle 4 de « Façon de travailler » (tout écart est consigné).

**Constat** :

- L'API est conforme : `createAct` et `updateAct` acceptent un `practitioner` pour ses propres actes (`own-agenda`, D13).
- Mais le portail renvoie tout utilisateur sans `establishment_admin` vers « Mon établissement ». Un praticien membre d'une clinique, qui n'en est pas l'administrateur, ne peut donc ni lister ni créer ses actes depuis l'interface. Or c'est l'acteur même de US-011.
- L'écran charge aussi `listMembers` (POL-111, réservé à l'administrateur) pour proposer les praticiens. Il échouerait donc pour un praticien même sans la garde.
- L'écart n'est ni consigné ni soumis à l'utilisateur. La Task 11 ne demandait la garde que pour les « écrans réservés à `establishment_admin` », ce que l'écran des actes n'est pas d'après POL-141.

**Correction attendue** :

1. Ouvrir la route `acts` à `establishment_admin` **ou** `practitioner` de l'établissement actif. Par exemple, une garde paramétrable `establishmentRoleGuard([...])` dans `shared/establishment`, `establishmentAdminGuard` devenant un cas particulier.
2. Dans `ActsComponent`, pour un utilisateur qui est praticien sans être administrateur :
   - ne pas appeler `listMembers` ;
   - fixer `professionalId` à `AuthService.professionalId()` ;
   - n'afficher en modification que ses propres actes.

   La liste reste celle de `listActs`, dont le contrat (`x-abac: active-establishment`) ne filtre pas.
3. Rendre le lien « Actes » visible au praticien.
4. Autre possibilité : soumettre l'écart à l'utilisateur et le consigner dans la note, la matrice (US-011 c2) et le cahier (CT-12-011).

**Verification** :

- Specs Vitest de la garde : un `practitioner` passe ; un `secretary` est renvoyé vers `/establishment` ; sans Keycloak, la garde laisse passer.
- Spec d'`ActsComponent` en mode praticien : aucun appel à `listMembers` ; `createAct` est appelé avec le `professionalId` du jeton ; aucun bouton de modification sur l'acte d'un autre praticien.
- `npx ng test pro-portal --watch=false --coverage` et `npx ng test shared --watch=false --coverage` verts, au-dessus des seuils ; `npx ng lint` vert.

**Decision** : A corriger

### REV-12-003 — La conformité des événements de la plateforme à leur fiche n'est pas figée par des tests (critère 7, CT-12-023)

**Gravite** : Majeur
**Emplacement** :

- `docs/realisation/recette/iteration-12.md`, ligne de CT-12-023 : « Tests de contrat des événements de Staff, Directory, Compliance » ;
- `Healthy.Directory/tests/Healthy.Directory.Application.Tests/Commands/EstablishmentCommandTests.cs:156-165` : seul test de `rejectEstablishment`, qui ne vérifie que `Reason`. Il ne vérifie ni la routing key `directory.establishment-rejected`, ni `Name`, ni `RejectedAt` ;
- aucune référence à `"directory.establishment-rejected"` dans les tests des trois services (recherche du relecteur) ;
- modèle existant : `Healthy.Staff/tests/Healthy.Staff.Application.Tests/DomainEvents/Handlers/StaffDomainEventHandlersTests.cs:15-18` (« Les tests figent la routing key, le nom du type d'événement et le payload complet (champs de `docs/events/catalogue-evenements.md`) »).

**Reference** :

- critère d'acceptation 7 du plan (« chaque événement publié est conforme à sa fiche ») ;
- CT-12-023 ; catalogue § 4 (« Plateforme (itération 12) ») et § 6.2 ;
- Task 5 Step 2, Task 6 Step 2 et Task 7 Step 1 (« contrats des événements publiés ») ;
- `CLAUDE.md` (« Contrat d'abord »).

**Constat** :

- Le relecteur a comparé à la main les 19 classes d'événements de plateforme (`Healthy.Shared.IntegrationEvents/{Staff,Directory,Compliance}`) aux fiches du § 4 : les champs et les classifications concordent aujourd'hui.
- Mais rien ne le garantit dans la durée :
  - `EventClassificationRulesTests` ne vérifie que l'attribut de classification ;
  - les tests des handlers vérifient quelques champs, pas l'ensemble ;
  - la routing key n'est pas vérifiée pour tous les événements.
- Un champ ajouté (par exemple une adresse dans un événement `internal`), un champ retiré ou une routing key mal orthographiée passerait sans échec. Le cas de `directory.establishment-rejected` le montre.
- Le cahier et la matrice présentent CT-12-023 comme couvert par des « tests de contrat » qui n'existent pas en tant que tels.

**Correction attendue** :

1. Ajouter un test de contrat qui fige, pour chacun des 19 événements de la plateforme, l'ensemble **exact** des propriétés publiques (hors enveloppe `IntegrationEvent`) et la classification de la fiche. Il peut prendre la forme d'une `[Theory]` dans `Healthy.Shared.ArchitectureTests`, par exemple `PlatformEventContractTests`. Il peut aussi lire les tableaux du § 4 du catalogue, comme le font les tests de domaine existants.
2. Dans chaque service, vérifier au moins une fois la routing key de chaque événement publié, à partir de l'entrée enregistrée par le faux `IOutboxWriter`. C'est le cas notamment de `directory.establishment-rejected`, `-suspended`, `-submitted`, `-settings-changed`, de `staff.professional-rejected`, `-suspended` et de `compliance.verification-document-added`.
3. Mettre à jour la colonne « Test automatisé » de CT-12-023 avec les noms des tests.

**Verification** :

- Le test est rouge si l'on ajoute une propriété factice à `EstablishmentRejectedIntegrationEvent`, puis vert une fois la propriété retirée.
- `dotnet test` hors intégration vert sur Shared, Staff, Directory et Compliance.

**Decision** : A corriger

### REV-12-004 — La règle 5.A.3 (aucune dépendance vers un autre service) ne voit ni Directory ni Compliance

**Gravite** : Majeur
**Emplacement** :

- `Healthy.Shared/tests/Healthy.Shared.Testing/Architecture/ServiceAssemblies.cs:26-35` : `AllServicePrefixes` ne liste que les 7 services historiques ;
- `ServiceAssemblies.cs:52-54` : « Préfixes des 6 autres services (règle 5.A.3) » ;
- `Healthy.Shared/tests/Healthy.Shared.ArchitectureTests/ArchitectureRulesTests.cs:147-153` (`…KeepsSix`) ;
- note, Task 5 écart 6 et Task 6 écart 10 (« non étendu […] hors périmètre »).

**Reference** :

- DAT P2 (aucun service ne lit ni n'écrit dans un autre) ;
- `CLAUDE.md`, « Tests d'architecture » (règles partagées, un projet par service) ;
- Task 5 Step 1 et Task 6 Step 1 du plan (« tests d'architecture partagés »).

**Constat** :

- La règle de non-dépendance entre services repose sur `OtherServicePrefixes`. Ni `Healthy.Directory` ni `Healthy.Compliance` n'y figurent. En conséquence :
  - les tests d'architecture de Staff, Notification et des autres services ne détectent pas une référence vers Directory ou Compliance ;
  - Directory ne détecte pas une référence vers Compliance, ni l'inverse.
- Or l'itération introduit précisément des échanges entre ces services. Ils passent aujourd'hui par des événements, sans violation constatée.
- Le plan ne place pas cette extension hors périmètre : les deux nouveaux services devaient recevoir les tests d'architecture partagés. La règle l'est à moitié.
- La correction tient en deux lignes.

**Correction attendue** :

1. Ajouter `"Healthy.Directory"` et `"Healthy.Compliance"` à `AllServicePrefixes` et corriger le commentaire (« 8 autres services »).
2. Adapter `Given_RealServicePrefix_When_ListingOtherServices_Then_ItExcludesItselfAndKeepsSix` : renommer en `…KeepsEight`, avec 8 attendus. Consigner la justification dans la note (« Tests existants modifiés »).
3. Retirer l'écart 6 de la Task 5 et l'écart 10 de la Task 6 de la note, ou les marquer comme corrigés.

**Verification** :

- `dotnet test <Service>.slnx --filter "FullyQualifiedName~ArchitectureTests"` vert pour les 9 services et Shared.
- Contrôle ponctuel, non commité : une référence factice de `Healthy.Staff.Application` vers un type de `Healthy.Directory.Domain` fait échouer la règle de Staff.

**Decision** : A corriger

### REV-12-005 — Documentation et trace non alignées sur le réalisé

**Gravite** : Mineur
**Emplacement** :

- `docs/realisation/implementation-notes/iteration-12.md:314` : « rappels `P1D` et `PT2H` ». La valeur réelle est `["D-1@18:00","PT2H"]` (`Healthy.Directory/src/Healthy.Directory.Domain/EstablishmentSettings.cs:39`, décision 4 du point d'arrêt 2).
- `Healthy.Shared/src/Healthy.Shared.IntegrationEvents/Directory/EstablishmentSettingsChangedIntegrationEvent.cs:16` : « Rappels (durées ISO 8601 avant le rendez-vous) ». C'est inexact pour `D-1@HH:MM`.
- `docs/realisation/recette/iteration-12.md`, tableau des cas (lignes 37 à 61) : les 25 cas sont tous « À jouer ».
  - Or la note (Task 13, « Livré », dernier paragraphe) annonce une colonne Statut « automatisé vert en local ou "volet auto vert, manuel à jouer" ».
  - De son côté, la matrice (lignes 88 à 112) porte « Livré […] tests automatisés verts en local ».
  - Les trois documents se contredisent.

**Reference** : Task 13, Steps 1 et 2 du plan ; règle 4 de « Façon de travailler » ; validation documentaire du plan.

**Constat** : écarts de rédaction sans effet sur le code. Ils peuvent toutefois induire la recette en erreur : le cahier laisse croire qu'aucun cas automatisé n'est constaté.

**Correction attendue** :

1. Note, ligne 314 : remplacer `P1D` par `D-1@18:00`.
2. Commentaire XML de `EstablishmentSettingsPayload.Reminders` : « `PT<n>H`, `PT<n>M` avant le rendez-vous ou `D-1@HH:MM` la veille (heure locale de l'établissement) ».
3. Cahier de recette : aligner la colonne Statut sur la note et la matrice. Cela vaut pour les cas entièrement automatisés (CT-12-004, 018 à 023) et pour le volet automatique des autres (« volet auto vert, manuel à jouer »). Autre possibilité : corriger la phrase de la note.

**Verification** :

- `grep -n "P1D" docs/realisation/implementation-notes/iteration-12.md` ne renvoie rien.
- `grep -c "| À jouer |" docs/realisation/recette/iteration-12.md` ne compte plus que les cas sans volet automatisé constaté.
- `dotnet build Healthy.Shared/Healthy.Shared.slnx` vert.

**Decision** : A corriger

## Points verifies sans remarque

**Contrat (Task 3).**

- 13 opérations ajoutées, `listPendingVerifications` scindée. Chaque opération porte `operationId`, `x-service`, `x-policy` et `x-abac`.
- Les codes d'erreur de la Task 3 sont documentés, ainsi que `directory.missing_site` et `staff.act_professional_not_practitioner`.
- `SupportProfessionalAccount` (`id`, `firstName`, `lastName`, `email`, `profession`, `verificationStatus`, `memberships`) ne porte aucun justificatif ni motif de refus. `SupportProfessionalAccountResponse` lui correspond.
- Les deux clients générés sont régénérés et n'ont pas été modifiés à la main.
- Catalogue : § 6.2 avec le statut « Réalisé (itération 12) », fiches § 4, règle 6.3 précisée (D8).

**Événements.**

- Classes conformes aux fiches à la date de la revue : champs et classifications, `personal` seulement pour `staff.professional-registered` et `staff.member-invited`.
- Aucun nom de fichier, téléphone ni donnée de santé (test `VerificationDocumentAddedEventHandlerTests`, propriété `FileName` absente).
- `directory.establishment-settings-changed` porte les valeurs effectives et la version.

**Staff (Tasks 7 et 8).**

- RG-010 (pièces selon la profession), RG-011 et RG-014.
- RG-016 : appartenance créée par le consommateur de `directory.establishment-created`.
- RG-017 : dernier administrateur protégé par `updateMemberRoles` comme par `revokeMembership`, expiration à 7 jours.
- RG-018 et `own-agenda` (D13) ; acte refusé pour un non-praticien (décision 5 du point d'arrêt 3).
- `staff.professional-registered` est publié au premier enregistrement du profil.
- Retrait de vérification publié quand la profession ou le numéro d'Ordre change.
- Recherche du support journalisée (`support-view`, sujet `none` sans résultat, adresse jamais écrite dans le journal d'audit).
- Synchronisation Keycloak recalculée en entier à chaque message ; secret ni journalisé ni mis dans une exception ; simulateur refusé en Production.
- Routes héritées `/api/staff` et `legacy-endpoints.txt` inchangés.

**Directory (Task 6).**

- Cycle de vie du § 3. RG-012 : site complet, puis autorisation. RG-013 : publication et retour à `verified`, `publicationBlockers`.
- Bornes D11 contrôlées dans le domaine (`directory.setting_out_of_bounds`) ; paramètres versionnés.
- `getMyEstablishments` lit les identifiants du claim (et non un paramètre), chacun dans son propre contexte RLS.
- Référentiels : `listReferentials` en `[AllowAnonymous]` (POL-100) et `upsertReferential` (POL-192) ; données initiales conformes à la décision du point d'arrêt 1 (`infirmier` sans Ordre).

**Compliance (Task 5).**

- Droits de dépôt et de lecture de D4. Un sujet hors portée et un document inconnu donnent le même `404`.
- Liens de 5 minutes (assertion de 295 à 300 s, justifiée par la granularité du SDK et consignée).
- Limite de 12 Mio alignée avec la Gateway.
- Consommateurs d'audit idempotents.

**Notification (Task 9).**

- `IEmailSender`, SMTP par MailKit et simulateur refusé en Production.
- Envoi dédupliqué par `(SourceEventId, Template, Recipient)`, sans adresse dans la trace.
- Adresse masquée dans les journaux ; ni objet ni corps (donc jamais le lien d'invitation).
- `EstablishmentAdmins` sous RLS, avec un test croisé.

**Gateway et E2E (Task 10).**

- Dix routes `…-v1` et deux clusters ; `PlatformRoutingTests` (12 cas).
- Parcours 3.2 de bout en bout jusqu'à `published` (`PlatformJourneyE2ETests`), tests E2E existants inchangés.

**Web (Tasks 11 et 12).**

- Aucune couleur en dur ; OnPush ; client généré utilisé par `Api.invoke`.
- `establishmentAdminGuard` sur `members` et `settings`.
- Menus et routes du back-office selon les rôles de plateforme (`RequireVerifier`, `RequirePlatformAdmin`, `RequireSupport`). Ces politiques sont alignées sur POL-190, 192 et 193. Les rôles sont lus dans `realm_access`, qui contient ceux de `platform_roles` (choix consigné).
- Motif de refus obligatoire (bouton bloqué, aucun appel sans motif).
- Justificatif ouvert par `window.open(…, 'noopener')`.
- Rafraîchissement forcé du jeton, avec une attente bornée à 30 s (D7).
- Traductions `fr`/`en` complètes, codes d'erreur recopiés dans le mobile.
- Seuils de couverture relevés (cliquet) : `backoffice` lignes 89, `pro-portal` lignes 98, `shared` branches 94.

**Conventions.**

- Commentaires XML et documentation en français ; messages de log et d'exception en anglais.
- `FromServicesResolutionTests` et `ContractCoverageTests` présents dans les API Compliance et Directory.
- Projets d'intégration de Directory et Compliance ajoutés au job `integration` de `ci.yml` (lignes 198 à 212) et à la matrice `backend`.
- Seuils .NET initiaux pour Compliance (88) et Directory (77), conformes aux mesures.
- `CLAUDE.md` mis à jour (paragraphe « Professionnels et établissements »).

**Tests existants.**

- Aucun fichier de test supprimé.
- Modifications justifiées dans la note :
  - `EventClassificationRulesTests` : le total passe de 16 à 35 événements, et le cas `Staff` est remplacé par un test plus précis ;
  - `RealmClaimsIT` : identifiant par adresse, `sub` vérifié ;
  - `admin-shell.component.spec` : liens étendus ;
  - assertion de durée des liens assouplie, pour une raison documentée.
- Aucune assertion de fond n'est affaiblie.
