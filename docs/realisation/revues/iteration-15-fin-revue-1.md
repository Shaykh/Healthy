# Iteration 15 - Fin d'itération (taches 1 a 10) - Revue 1

**Base** : `3dcdc08` (commit du plan, exclu) ; périmètre : `git diff 3dcdc08..cd67684`, soit 4 commits (`c12ed2a`, `632d5cb`, `cf540f5`, `cd67684` ; points d'arrêt 1 à 4) ; l'arbre de travail non commité (documentation de la Task 11, modifiée en parallèle) est hors périmètre · **Relecteur** : sous-agent relecteur · **Verdict** : Corrections requises (aucun Bloquant, 2 Majeurs, 6 Mineurs)

> Revue réalisée le 22/12/2026 sur la branche `iteration/15_agenda`, en contexte vierge. C'est la revue unique de fin d'itération.
>
> - **Références** :
>   - plan `planning/iteration-15-agenda-et-disponibilites.md` (D1 à D17, Tasks 1 à 10, critères d'acceptation 1 à 8) ;
>   - note `docs/realisation/implementation-notes/iteration-15.md`, vérifiée contre le code ;
>   - cahier `docs/realisation/recette/iteration-15.md` ;
>   - `CLAUDE.md`, `docs/api-reference/openapi.yaml` (tags Rendez-vous, Agenda, Annuaire), `docs/events/catalogue-evenements.md` (§ 4 « Plateforme (itération 15) », § 6.2) ;
>   - `docs/cadrage/HEALTHY-Securite.md` (§ 2.4, § 3, § 4 : POL-100, POL-153, POL-154), DAT § 7.
> - **Hors périmètre** : Task 11 (documentation D15, campagne, PR) et D17 (constats de clôture des itérations 13 et 14), en cours.
> - **Décisions de l'utilisateur, non remises en cause** (vérifiées comme appliquées) :
>   - point d'arrêt 1 : contrat validé (choix de forme 1 à 8), `getAgenda` borné à 42 jours (`appointment.invalid_agenda_query`), pas de jeton hors ligne pour `healthy-pro-mobile` ;
>   - point d'arrêt 2 : table transverse `ProfessionalStates` hors RLS (liste figée), verrou consultatif de session au lieu de `pg_advisory_xact_lock`, seconde vue système `professional_occupied_periods`, exceptions 9.E.1 nommées ;
>   - point d'arrêt 3 : deux enregistrements par écriture de l'agenda, recalcul horaire de tous les couples, index partiel reporté à l'itération 19 ;
>   - point d'arrêt 4 : `getAgendaResources`, `PublicAct.onlineBooking` (lot A), authentification mobile mutualisée dans `Healthy.Mobile.UI` (lot B), noms d'établissement de Seneya Pro par la fiche publique, blocages du portail pro tirés de `getAgenda`.
> - **Numérotation** : `REV-15-001` et suivants.

## Synthese

**Itération livrée et conforme au plan dans l'ensemble.** Les tâches 1 à 10 sont réalisées (Task 1 Step 4, D17, ouvert sur décision de l'utilisateur) ; les écarts sont consignés dans la note et les décisions de l'utilisateur sont appliquées dans le code.

Points sensibles contrôlés dans le code :

- **Contrat d'abord** : les huit opérations servies par Appointment (`listAvailableSlots`, `getAgenda`, `getAgendaResources`, `listAvailabilityRules`, `createAvailabilityRule`, `updateAvailabilityRule`, `deleteAvailabilityRule`, `blockSlots`, `unblockSlots`) portent leur `x-policy` (POL-100, POL-153, POL-154) et leur ABAC. Le code applique la politique correspondante : `[AllowAnonymous]` pour `/slots`, `Policies.ReadAgenda` pour `AgendaController`, `Policies.ManageAvailability` pour les plages et les blocages. Les onze codes `appointment.*` du contrat sont exactement ceux d'`AgendaErrors` et sont traduits en `fr` et `en` (`shared/i18n`). `Idempotency-Key` est posé par `[Idempotent]` sur les deux créations (`AvailabilityRulesController.cs:43`, `SlotsController.cs:53`).
- **Isolation** :
  - RLS forcée et politique `establishment_isolation` sur les sept tables de l'agenda (`AddAgenda.cs:13-14`, `:321-322`) ;
  - exceptions figées (`Appointments`, `OutboxMessages`, `ProcessedIntegrationMessages`, `ProfessionalStates`) ;
  - le rôle `healthy_appointment_system` ne reçoit que `SELECT` sur les deux vues et sur les colonnes qu'elles exposent, avec des politiques dédiées (`AddAgenda.cs:45-62`) ;
  - test croisé par table et tests des colonnes des vues dans `AgendaRlsAndConstraintTests`.
- **Concurrence** :
  - contrainte `slots_no_overlap` sans condition d'établissement ; `23P01` traduit dans `AppointmentUnitOfWork` puis en `appointment.block_overlap` ;
  - verrou consultatif pris dans un `await using`, donc libéré sur toutes les branches ; connexion fermée dans un `finally` (`ProfessionalLock.cs:38-50`) ;
  - test de concurrence entre deux établissements (CT-15-002).
- **Créneaux** :
  - pas égal à la durée de l'acte depuis le début de la plage, délai minimal, horizon, fuseau en configuration (`Africa/Abidjan`), marge d'un jour de part et d'autre de la fenêtre ;
  - périodes occupées de tous les établissements lues par la vue système (début et fin seulement) ;
  - identifiant UUID v5 (RFC 9562, octets de version et de variante corrects).
- **Prochaine disponibilité** : publication par `IOutboxWriter` seulement au changement, dans le même enregistrement que la ligne `NextAvailabilities`. Tâche horaire par portée et contexte d'établissement, `FOR UPDATE SKIP LOCKED`, erreurs journalisées et avalées par praticien. Les consommateurs rejouent sans effet de bord (garde par date ou par version, égalité acceptée, donc le recalcul est rejoué après un échec).
- **Clients** :
  - code généré régénéré (non relu fichier par fichier) ;
  - aucune couleur en dur, ni dans les composants web (`--hy-*`) ni dans le MAUI (`ThemeColors`, clés `Hy…`) ;
  - clé de session Patient `healthy.session` inchangée et figée par un test ;
  - `X-Establishment-Id` posé par `ActiveEstablishmentHandler` ;
  - aucun cache des créneaux ; trafic en clair en Debug seulement pour Pro (ressource conditionnée, contrôle `aapt2` du job `mobile` étendu à l'APK Pro).

Écarts relevés :

- **Deux Majeurs** :
  - REV-15-001 : les plages d'un praticien dont l'appartenance est révoquée restent actives pour le contrôle de chevauchement, et personne ne peut les supprimer ;
  - REV-15-002 : le rôle système d'Appointment ne reçoit silencieusement aucun droit sur une base existante, et aucune procédure du commit ne le traite (recette k3s).
- **Six Mineurs** : stabilité de la prochaine disponibilité après suppression de la dernière plage, motif de blocage non borné (`500`), promesse « non publié » du contrat non tenue, test d'`Idempotency-Key` absent, motif de blocage en clair dans le cache mobile, trace et catalogue en retard.

**Commandes rejouées par le relecteur** (Windows, sans Docker) :

| Commande | Résultat |
| --- | --- |
| `dotnet test Healthy.Appointment/Healthy.Appointment.slnx --filter "Category!=Integration"` | Domain 119, Application 227, Infrastructure 43, Architecture 17, Api 46 : tout vert |
| `dotnet test Healthy.Gateway/Healthy.Gateway.slnx --filter "Category!=Integration"` | 88 sur 88 |
| `dotnet test Healthy.Directory/Healthy.Directory.slnx --filter "Category!=Integration"` | 101, 102, 32, 17, 36 : tout vert |
| `dotnet test Healthy.Shared/Healthy.Shared.slnx --filter "Category!=Integration"` | 61, 61, 144, 502, 121 : tout vert |
| `dotnet test Healthy.Mobile/tests/Healthy.Mobile.Core.Tests` / `Healthy.Mobile.ArchitectureTests` | 438 sur 438 / 38 sur 38 |
| `npx ng test shared` / `pro-portal` / `patient-web` `--watch=false` | 39, 27 et 35 fichiers, tous verts |
| `npx ng lint` | propre |

Non rejoué (consigné par l'orchestrateur, Docker sous WSL) : intégration Appointment 65 sur 65, Directory 65 sur 65, E2E 55 sur 55, Seed 4 sur 4, APK Release sans trafic en clair.

## Points

### REV-15-001 — Plages d'une appartenance révoquée : elles bloquent les nouvelles plages du praticien ailleurs (RG-033) et personne ne peut les supprimer

**Gravite** : Majeur
**Emplacement** :

- `Healthy.Appointment/src/Healthy.Appointment.Application/Agenda/AvailabilityRuleChecker.cs:51` : le contrôle de chevauchement lit toutes les plages de la vue système, sans tenir compte de l'appartenance ;
- `Healthy.Appointment/src/Healthy.Appointment.Application/Agenda/AgendaAccess.cs:27-29` : `EnsureCanManageAsync` répond `404` `appointment.professional_not_found` dès que le praticien n'a plus d'appartenance active ;
- `Healthy.Appointment/src/Healthy.Appointment.Application/Commands/DeleteAvailabilityRule/DeleteAvailabilityRuleCommandHandler.cs:20` : la suppression passe par ce contrôle ;
- `Healthy.Appointment/src/Healthy.Appointment.Application/IntegrationEvents/MembershipChangedIntegrationEventHandler.cs:43-45` : la révocation met à jour la projection et recalcule, sans toucher aux plages ;
- `Healthy.Appointment/src/Healthy.Appointment.Application/Queries/GetAgenda/GetAgendaQueryHandler.cs:39` : sans `professionalIds`, le secrétariat lit toutes les plages de l'établissement, y compris celles d'un praticien parti.

**Reference** : critère d'acceptation 1 (« une plage qui recoupe une autre plage du même praticien est refusée, quel que soit l'établissement ») ; D4 (« appartenance révoquée : créneaux recalculés », CT-15-014) ; D5 ; D7 et POL-154 (le secrétariat gère les plages de tout praticien de l'établissement).
**Constat** :

- Un praticien P a des plages dans l'établissement A. Son appartenance à A est révoquée (`staff.membership-changed`, `Status = revoked`). Ses plages restent dans `AvailabilityRules`, donc dans `professional_availability_windows`.
- Quand P crée dans l'établissement B une plage aux mêmes heures, `CheckOverlapAsync` la refuse en `409` `appointment.availability_overlap` (`sameEstablishment = false`) à cause d'une plage morte.
- Personne ne peut retirer cette plage :
  - P n'a plus accès à A ;
  - le secrétariat et l'administrateur de A reçoivent `404` `appointment.professional_not_found` sur `DELETE /availability-rules/{id}`, parce que `EnsureCanManageAsync` exige une appartenance active.
- Les créneaux publics et la prochaine disponibilité sont bien éteints, car `ListAvailableSlotsQueryHandler` et `NextAvailabilityRecalculator` testent l'appartenance. Seul le contrôle de chevauchement l'ignore.
- L'agenda du secrétariat de A continue d'afficher les plages du praticien parti.
- Aucun test ne couvre « appartenance révoquée puis plage dans un autre établissement ».

**Correction attendue** :

1. Dans `MembershipChangedIntegrationEventHandler`, quand l'événement rend le praticien sans appartenance active de praticien dans l'établissement (statut `revoked` ou `expired`, ou rôle `practitioner` retiré) :
   - supprimer ses plages de cet établissement (`IAgendaRepository`, méthode dédiée) ;
   - enregistrer, puis recalculer comme aujourd'hui.

   Le rejeu reste sans effet : il n'y a plus de plage à supprimer.
2. Ajouter les tests :
   - Application (`ProjectionConsumersTests`) : `Given_RevokedMembership_When_Consumed_Then_TheRulesOfThatEstablishmentAreDeleted` ;
   - intégration (`AgendaApiTests`) : `Given_ARevokedMembershipInOneEstablishment_When_CreatingTheSameHoursInAnother_Then_Accepted`, qui échoue avant la correction (`409`) ;
   - le cas « agenda du secrétariat sans les plages d'un praticien révoqué ».
3. Consigner la règle dans la note et dans le catalogue (consommateur `staff.membership-changed` d'Appointment).

**Verification** :

- `dotnet test Healthy.Appointment/Healthy.Appointment.slnx --filter "Category!=Integration"` vert, avec le nouveau test du consommateur.
- Passe d'intégration d'Appointment sous WSL : le nouveau test est vert, et rouge si la suppression est retirée du consommateur.

**Decision** : A corriger (arbitrage de l'utilisateur, 22/12/2026 : à la révocation de l'appartenance, le consommateur **supprime** les plages et les blocages du praticien dans cet établissement et recalcule la prochaine disponibilité ; une suspension ne supprime rien)

### REV-15-002 — Rôle `healthy_appointment_system` : sur une base existante, la migration n'accorde aucun droit sans le signaler, et aucune procédure ne le traite

**Gravite** : Majeur
**Emplacement** :

- `Healthy.Appointment/src/Healthy.Appointment.Infrastructure/Migrations/20261221183322_AddAgenda.cs:48` : `IF EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'healthy_appointment_system')`, sans `ELSE` ni avertissement ;
- `docker/postgres/init.sh` et `deploy/k8s/base/postgres/init.sh` : le rôle n'est créé qu'à l'initialisation d'un volume neuf ;
- `docs/RUNBOOKS.md` (commit `cd67684`) : aucune mention de `healthy_appointment_system` ;
- `docs/realisation/implementation-notes/iteration-15.md:186` : la note demande de créer le rôle à la main, sans dire quand ni comment.

**Reference** : D15 (pile et documentation) ; Task 11 Step 2 (campagne sur le cluster k3s, dont la base PostgreSQL existe depuis l'itération 13) ; `CLAUDE.md`, « Exploitation … dans les runbooks » ; sécurité § 3 (moindre privilège).
**Constat** :

- Sur le cluster de recette, le volume PostgreSQL est déjà initialisé, donc `init.sh` ne crée pas le rôle. Si les migrations passent d'abord, le bloc `DO` saute les `GRANT` et les deux politiques `system_read_*`, sans rien signaler.
- Créer ensuite le rôle ne rétablit pas les droits : la migration est déjà appliquée. `AppointmentSystemDbContext` échoue alors à chaque création ou modification de plage, à chaque lecture des créneaux publics et à chaque passage de la tâche horaire (`500`, ou erreur journalisée).
- Ni le commit ni le runbook ne donnent l'ordre à suivre (rôle, puis Secret `HEALTHY_DB_APPOINTMENT_SYSTEM_PASSWORD`, puis migrations), ni le script de rattrapage des droits.
- Le cas a déjà existé pour `healthy_directory_system` (itération 12) ; il est reproduit ici.

**Correction attendue** :

1. `docs/RUNBOOKS.md`, section « Rôle système d'Appointment (itération 15) », pour une base existante :
   - `CREATE ROLE healthy_appointment_system LOGIN NOSUPERUSER NOBYPASSRLS … PASSWORD …`, `GRANT CONNECT`, `GRANT USAGE` (contenu de `init-appointment.sql`) ;
   - ajout de la clé au Secret `healthy-secrets` ;
   - **puis** migrations ;
   - si la migration est déjà passée, rejouer le contenu de `SystemRoleGrantsSql` à la main, sous `healthy_migrator` (texte SQL complet dans le runbook) ;
   - requête de contrôle : `SELECT grantee, privilege_type FROM information_schema.role_table_grants WHERE grantee = 'healthy_appointment_system'`.
2. Dans la migration, ajouter une branche `ELSE RAISE WARNING 'healthy_appointment_system is missing: system grants skipped';`. C'est une modification en place, acceptable tant que la migration n'est pas fusionnée (précédent consigné au point d'arrêt 2).
3. Reporter la procédure dans le cahier (prérequis de la campagne k3s).

**Verification** :

- La procédure du runbook est jouée sur le cluster k3s avant le smoke test.
- La requête de contrôle liste `SELECT` sur les deux vues et sur `AvailabilityRules` et `Slots`.
- Une création de plage sur la recette répond `201`.
- `dotnet test Healthy.Appointment/Healthy.Appointment.slnx --filter "Category!=Integration"` reste vert (`AgendaModelAndMigrationTests`).

**Decision** : A corriger

### REV-15-003 — Prochaine disponibilité : une valeur publiée n'est plus jamais corrigée si le recalcul échoue à la suppression de la dernière plage

**Gravite** : Mineur
**Emplacement** :

- `Healthy.Appointment/src/Healthy.Appointment.Infrastructure/Persistence/NextAvailabilityHostedService.cs:48` : les couples traités viennent de la vue des plages ;
- `Healthy.Appointment/src/Healthy.Appointment.Infrastructure/Persistence/ProfessionalWindowsReader.cs:24` ;
- `Healthy.Appointment/src/Healthy.Appointment.Application/Commands/DeleteAvailabilityRule/DeleteAvailabilityRuleCommandHandler.cs:26` : `TryRecomputeAsync` avale l'erreur.

**Reference** : D8 (« sans recalcul périodique, la prochaine disponibilité deviendrait fausse avec le temps ») ; décision de l'utilisateur au point d'arrêt 3, point 1 (« un échec du recalcul ne fait pas échouer l'écriture, la tâche horaire rattrape ») ; critère d'acceptation 6.
**Constat** :

- La tâche horaire ne parcourt que les couples (établissement, praticien) qui ont encore au moins une plage.
- Cas non rattrapé :
  1. la dernière plage d'un praticien est supprimée ;
  2. le recalcul qui suit échoue (erreur journalisée, valeur non nulle restée dans `NextAvailabilities`) ;
  3. le praticien n'apparaît plus dans aucune exécution de la tâche horaire, et l'annuaire garde indéfiniment une `next_available_at` fausse.
- La garantie sur laquelle repose la décision du point d'arrêt 3 ne vaut donc pas pour ce cas.

**Correction attendue** :

1. Dans `NextAvailabilityHostedService.RunOnceAsync`, ajouter aux couples de la vue les praticiens de chaque établissement qui ont une ligne `NextAvailabilities` non nulle. La table est sous RLS, donc on la lit sous le contexte de chaque établissement déjà connu par la vue ou par la projection `Sites`, sans nouveau droit du rôle système.
2. Ajouter le test d'intégration `Given_AStoredValueWithoutAnyRule_When_TheHourlyTaskRuns_Then_NullIsPublished`.

**Verification** :

- Le nouveau test d'intégration est vert sous WSL.
- Les deux tests existants de la tâche horaire (`AgendaReadAndAvailabilityTests`) restent verts.

**Decision** : A corriger

### REV-15-004 — `blockSlots` : un motif de plus de 500 caractères provoque un `500`, au lieu d'un refus `400`

**Gravite** : Mineur
**Emplacement** :

- `Healthy.Appointment/src/Healthy.Appointment.Domain/Agenda/OccupiedSlot.cs:47` : `CreateBlock` ne borne pas `reason` ;
- `Healthy.Appointment/src/Healthy.Appointment.Infrastructure/Persistence/Configurations/AgendaConfigurations.cs:32` : `HasMaxLength(500)` ;
- `docs/api-reference/openapi.yaml:4784` : `BlockInput.reason` sans `maxLength`.

**Reference** : `CLAUDE.md`, « Erreurs : problem+json avec un code stable » ; D2 (`400` `appointment.invalid_block`).
**Constat** :

- Le portail pro limite la saisie à 200 caractères. L'API, elle, accepte n'importe quelle longueur.
- Au-delà de 500 caractères, PostgreSQL refuse l'écriture (`22001`) et `AppointmentUnitOfWork` ne traduit que `23P01`. L'appelant reçoit donc un `500`, sans code `appointment.*`.

**Correction attendue** :

1. Dans `OccupiedSlot.CreateBlock`, refuser un motif de plus de 500 caractères (après `Trim`) par `AgendaErrors.InvalidBlock("The reason cannot exceed 500 characters.")`.
2. Ajouter `maxLength: 500` à `BlockInput.reason` dans le contrat, puis régénérer les deux clients.
3. Ajouter le test Domain `Given_TooLongReason_When_CreatingABlock_Then_InvalidBlock`.

**Verification** :

- `dotnet test Healthy.Appointment/Healthy.Appointment.slnx --filter "Category!=Integration"` vert.
- `npm run generate:api` et `generate-api.ps1` ne laissent que les fichiers attendus dans `git status --porcelain`.

**Decision** : A corriger

### REV-15-005 — `listAvailableSlots` promet une liste vide pour un praticien « non publié », mais aucun critère de publication n'est appliqué

**Gravite** : Mineur
**Emplacement** :

- `Healthy.Appointment/src/Healthy.Appointment.Application/Queries/ListAvailableSlots/ListAvailableSlotsQueryHandler.cs:73-77` : seuls l'acte (existant, non supprimé, réservable en ligne, du praticien), l'appartenance active et la suspension sont contrôlés ;
- `docs/api-reference/openapi.yaml:1965` : « Un praticien ou un acte inconnu, **non publié** ou non réservable en ligne renvoie une liste vide » ;
- `docs/realisation/implementation-notes/iteration-15.md:144` (choix de forme 7).

**Reference** : `CLAUDE.md`, « si le code diverge, corriger d'abord le contrat » ; POL-100 (route anonyme : rien de plus que les fiches publiques).
**Constat** :

- Appointment n'a aucune projection de l'état de publication (fiche de l'annuaire, vérification de l'établissement). Un praticien qui a des plages dans un établissement non encore publié voit donc ses créneaux servis par la route anonyme.
- La contrepartie est limitée (horaires seulement, sans identité), mais le contrat annonce le contraire.

**Correction attendue** :

1. Aligner la description de `listAvailableSlots` sur les critères réellement appliqués : « praticien inconnu, suspendu ou sans appartenance active de praticien ; acte inconnu, supprimé, d'un autre praticien ou non réservable en ligne ». Corriger de même le choix de forme 7 de la note.
2. Consigner l'absence de critère de publication comme limite assumée, à soumettre à l'utilisateur ; ajouter le critère demanderait une projection `directory.listing-changed` dans Appointment.

**Verification** :

- La relecture du contrat et de la note montre le même libellé.
- `ContractCoverageTests` d'Appointment reste vert.
- Clients régénérés : aucun écart attendu (description seulement), ce que `git status --porcelain` confirme.

**Decision** : A corriger

### REV-15-006 — `Idempotency-Key` des créations de l'agenda : aucun test, alors que CT-15-015 le donne pour automatisé

**Gravite** : Mineur
**Emplacement** :

- `Healthy.Appointment/src/Healthy.Appointment.Api/Controllers/AvailabilityRulesController.cs:43` et `SlotsController.cs:53` : `[Idempotent]` présent ;
- `Healthy.Appointment/tests/` : aucun test ne cite `Idempotent` ni n'envoie une création sans clé ; les tests d'intégration ajoutent toujours l'en-tête (`AgendaApiHost.cs:98`) ;
- `docs/realisation/recette/iteration-15.md:80` (CT-15-015 « Auto »).

**Reference** : critère d'acceptation 7 ; CT-15-015 ; `CLAUDE.md`, « Écritures : `Idempotency-Key` sur les créations … par l'attribut `[Idempotent]` ».
**Constat** : si l'on retire l'attribut d'une des deux actions, aucun test n'échoue. Les autres services le prouvent par un test de contrôleur, par exemple Compliance (`CoverageControllersTests`).
**Correction attendue** :

1. Dans `Healthy.Appointment.Api.Tests/Controllers/AgendaControllersTests.cs`, ajouter `Given_CreationActions_When_Reflected_Then_TheyCarryIdempotent` : `[Idempotent]` présent sur `AvailabilityRulesController.Create` et `SlotsController.Block`.
2. Ajouter dans `AgendaApiTests` `Given_NoIdempotencyKey_When_CreatingARuleOrABlock_Then_400`.
3. Reporter les noms dans CT-15-015.

**Verification** :

- `dotnet test Healthy.Appointment/Healthy.Appointment.slnx --filter "Category!=Integration"` vert, et rouge si l'attribut est retiré de `Create`.
- Le test d'intégration est vert sous WSL.

**Decision** : A corriger

### REV-15-007 — Seneya Pro : le motif des blocages est mis en cache en clair dans les préférences et survit à l'expiration de la session

**Gravite** : Mineur
**Emplacement** :

- `Healthy.Mobile/src/Healthy.Mobile.Core/Agenda/AgendaApi.cs:66` : `block.Reason` copié dans `AgendaItem.Label` ;
- `Healthy.Mobile/src/Healthy.Mobile.Core/ViewModels/AgendaViewModel.cs:159` : instantané entier sérialisé dans le cache ;
- `Healthy.Mobile/src/Healthy.Mobile.Pro/Services/DeviceServices.cs:7-13` : `PreferencesKeyValueStore` (`Preferences.Default`, non chiffré) ;
- `Healthy.Mobile/src/Healthy.Mobile.Pro/Pages/AccountPage.xaml.cs:43` : le cache n'est effacé qu'à la déconnexion explicite.

**Reference** : D12 (« dernier agenda en cache marqué Données du <date> ») ; `CLAUDE.md`, « Données de santé … jamais dans un journal » ; principe de données minimales de la sécurité.
**Constat** :

- Le motif d'un blocage est un texte libre saisi par le praticien ou le secrétariat, par exemple « hospitalisation », « congé maternité ». Il est écrit en clair dans `SharedPreferences`.
- Il y reste après l'expiration de la session de 12 heures, puisque seule la déconnexion explicite l'efface.
- Le cache des créneaux est bien absent, conformément à D10. Le cache de l'agenda, lui, n'a besoin que des heures et des types pour l'affichage hors connexion.

**Correction attendue** :

1. Ne pas mettre `Label` en cache pour les blocages (le mot « Blocage » suffit hors connexion), ou stocker l'agenda en cache par `SecureStorage`.
2. Effacer le cache quand `SessionService` constate une session expirée ou révoquée, comme à la déconnexion.
3. Ajouter le test Core `Given_ABlockWithAReason_When_Cached_Then_TheReasonIsNotStored`, et un test d'effacement à l'expiration.

**Verification** :

- `dotnet test Healthy.Mobile/tests/Healthy.Mobile.Core.Tests` vert.
- `dotnet format Healthy.Mobile/Healthy.Mobile.slnx --verify-no-changes` propre.

**Decision** : A corriger

### REV-15-008 — Trace et catalogue en retard sur le code

**Gravite** : Mineur
**Emplacement** :

- `docs/realisation/implementation-notes/iteration-15.md:73-74` : « Tasks 7 à 11 | À faire » et Task 6 « Step 5 … », alors que le point d'arrêt 4 est commité (`cd67684`) ;
- `planning/iteration-15-agenda-et-disponibilites.md:138`, `:148`, `:178` : les cases des points d'arrêt 2, 3 et 4 ne sont pas cochées ;
- `docs/events/catalogue-evenements.md:584` : `directory.site-changed` au statut « Spécifié (itération 15) », alors que le producteur et le consommateur sont réalisés et testés ;
- `docs/events/catalogue-evenements.md:576` et `:607` : les consommateurs Appointment de `staff.professional-suspended` et de `staff.professional-profile-changed` sont décrits comme alimentant `establishment_practitioners`, alors que les deux alimentent `ProfessionalStates` (décision du 21/12/2026, note, point 1 des décisions de la Task 4) ;
- `docs/events/catalogue-evenements.md:483` : « publié … à chaque création, modification ou désactivation d'un site », alors que seule la création publie (Directory n'a ni modification ni désactivation de site, écart consigné dans la note).

**Reference** : `CLAUDE.md`, « Fait foi : … catalogue. Si le code diverge, corriger d'abord le contrat » et « Toute décision ou écart … est consigné dans la note » ; D15, D16.
**Constat** : l'état du code (quatre points d'arrêt commités, consommateurs sur `ProfessionalStates`, publication à la seule création de site) n'est pas celui que décrivent la note, le plan et le catalogue. Le catalogue ne figure pas dans la liste des documents repris en parallèle par la Task 11.
**Correction attendue** :

1. Note : tableau « Avancement des taches » à jour (Tasks 4 à 10 faites, points d'arrêt 2 à 4 commités avec leurs références).
2. Plan : cases des points d'arrêt 2, 3 et 4 cochées.
3. Catalogue :
   - `directory.site-changed` « Réalisé (itération 15) » ;
   - consommateurs Appointment de `staff.professional-suspended` et `staff.professional-profile-changed` : « projection `professional_states` (transverse) » ;
   - phrase de publication de `directory.site-changed` : « à la création d'un site (seule opération de Directory à l'itération 15 ; modification et désactivation à brancher quand elles existeront) et par `publish-sites` ».
4. Reporter la règle de REV-15-001 dans la ligne `staff.membership-changed`.

**Verification** :

- Relecture croisée de la note, du plan et du catalogue avec `git log --oneline 3dcdc08..HEAD`.
- `dotnet test Healthy.Shared/Healthy.Shared.slnx --filter "FullyQualifiedName~PlatformEventContractTests"` reste vert.

**Decision** : Corrigé pendant la tâche 11, étape 1 (catalogue, note, plan), à vérifier en contre-revue

## Points verifies sans remarque

- **Contrat et clients** :
  - toutes les routes nouvelles sont au contrat avec `x-service: Appointment`, `x-policy` et `x-abac` ; `ContractCoverageTests` vert ; `legacy-endpoints.txt` inchangée (D1) ;
  - `NotYetRouted` réduite au webhook de paiement (D13) ;
  - `PublicAct.onlineBooking` (lot A) exposé par Directory sans migration (la colonne existait) ;
  - le web patient et l'application Patient filtrent les actes réservables en ligne.
- **Gateway** :
  - `slots-v1` anonyme en `GET` seulement ; `429` démontré pour `/api/v1/slots` (`AnonymousRateLimitingTests`) ;
  - routes de l'agenda, des ressources, des plages et des blocages protégées et dirigées vers `appointment-api` (`PlatformRoutingTests`).
- **Droits (D7)** :
  - `AgendaAccess` juge `404` avant `403` ;
  - `practitioner` limité à lui-même pour la gestion ; `replacement` en lecture de son agenda seulement ; `reception` en lecture sans gestion (refusée par POL-154 avant le handler) ;
  - `getAgendaResources` n'expose ni tarif, ni e-mail, ni rôle ;
  - `IAccessGuard` non utilisé, justifié dans la note (codes du contrat).
- **Aucune fuite entre établissements** :
  - `getAgenda`, les blocages et `getAgendaResources` lisent sous la RLS ;
  - les vues système n'exposent que les colonnes prévues (sept, puis trois) ;
  - `409` `availability_overlap` donne jour, heures et `sameEstablishment`, sans identifiant ;
  - `block_overlap` né d'une autre clinique ne révèle que « occupé ».
- **Verrou consultatif** :
  - libéré dans un `await using` sur toutes les branches, y compris les retours d'échec des références et du chevauchement ; connexion fermée dans un `finally` ;
  - limite acceptée : si `pg_advisory_unlock` échoue (connexion rompue), son exception masque l'erreur d'origine. Le verrou tombe de toute façon avec la session.
- **Événements** :
  - `SiteChangedIntegrationEvent` est `internal`, sans adresse ni position ; `SlotsChangedIntegrationEvent` est publié avec l'établissement dans l'enveloppe ; champs conformes aux fiches (`PlatformEventContractTests`, 37 événements ; compteur de classification 53) ;
  - `publish-sites` est idempotente, établissement par établissement, sous contexte.
- **Conventions** :
  - outbox seule (`IOutboxWriter`) ; CQRS à décorateurs, sans nouvelle interface à ajouter à `CqrsConventions` ;
  - `FromServicesResolutionTests` couvre les nouveaux contrôleurs (chaîne système ajoutée) ;
  - XML et documentation en français, journaux et exceptions en anglais, tests `Given_When_Then`.
- **Tests existants modifiés, sans affaiblissement** :
  - `ActRepublicationNoSideEffectTests` : même intention, contrôle d'IL des méthodes de dépôt appelées par le consommateur ;
  - exceptions 9.E.1 nommées (`AvailabilityWindow`, `ProfessionalAvailabilityWindowRow`) ;
  - règle des packages de Pro remplacée par « seul UI embarque OidcClient et Biometric », plus « pas de Mapsui dans Pro » et « aucune réimplémentation dans Patient ou Pro » ;
  - test « aucun agenda » de la fiche patient remplacé par 14 tests de créneaux ;
  - compteurs d'événements portés de 52 à 53 et de 36 à 37.
- **Docker et déploiement** :
  - `init-appointment.sql`, `init.sql` et `init.sh` identiques entre `docker/postgres` et `deploy/k8s/base/postgres` (`diff` sans écart) ;
  - `--context ${s}DbContext` dans l'image des migrations ;
  - chaîne système factice dans `run-migrations.sh` ; secret généré par `create-secrets-recette.sh --init` ;
  - variable de déploiement d'`appointment-api`.
- **Mobile** :
  - `healthy-pro-mobile` inchangé et figé par un test (public, PKCE S256, sans `offline_access`, redirection par schéma) ;
  - durée de session de 12 heures par `SessionPolicy` mutualisée ;
  - établissement actif relu dans le claim à chaque accès, choix mémorisé ignoré s'il n'est plus dans le claim ;
  - aucune écriture de l'agenda dans Pro (test d'architecture).
- **Web** :
  - `AgendaScope` masque les actions selon POL-153 et POL-154 ; garde de route `AGENDA_MANAGE_ROLES` sur `/agenda/availability` ;
  - blocages en pointillés (`border: 2px dashed`) ;
  - créneaux du web patient sans cache, vidés hors connexion, 3 jours en « données réduites », « Réservation disponible prochainement » ;
  - clé d'idempotence par soumission.

**Non vérifié par le relecteur** :

- passes d'intégration, E2E et `Seed` sous WSL (chiffres de l'orchestrateur repris tels quels) ;
- `dotnet format` des solutions touchées ; couverture mesurée et cliquet ;
- absence d'écart des clients régénérés (`git diff --exit-code` après régénération) ;
- `kustomize build` et `kubeconform` (absents du poste, selon la note) ;
- APK Release et `aapt2` ;
- connexion réelle de Seneya Pro à Keycloak (TOTP, biométrie, CT-15-021) et écrans MAUI (CT-15-013, CT-15-022, manuels) ;
- mesures D14 (consignées dans la note : créneaux en 13 à 30 ms de médiane, agenda en 11 à 20 ms).
