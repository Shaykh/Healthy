# Iteration 05 - Fin d'itération (taches 6 a 15) - Revue 1

**Base** : `08cfbfa` (fin du groupe 3, Billing, déjà revu) ; périmètre : `git diff 08cfbfa`, soit les commits `e1021eb` (Patient), `51414ad` (Staff), `a2b4528` (Inventory), `efa79bd` (MedicalRecords), `0d090c2` (Notification), `71b7137` (Appointment), `bca0e4e` (Tasks 12-13), plus l'arbre de travail non commité (Task 15 : 12 fichiers sous `Healthy.{Patient,Staff,Billing}/` ; Task 14 Steps 3-4 : `CLAUDE.md`, `README.md`, `docs/PLAN_DE_TRAVAIL.md`, `planning/README.md`, `docs/realisation/README.md`, `planning/iteration-06-industrialisation.md`, plan et note de l'itération 05) · **Relecteur** : sous-agent relecteur · **Verdict** : Corrections requises

> Revue réalisée le 25/11/2026 sur la branche `iteration/05_replace_mediatr` (décision D16 : revue unique des tâches 6 à 15).
>
> - **Périmètre** : plan `planning/iteration-05-remplacement-mediatr.md` (D1 à D15, Tasks 6 à 15, risques, critères d'acceptation, décision de sortie, exécution proposée) ; note `docs/realisation/implementation-notes/iteration-05.md` (D16 à D19, mode opératoire, sections Task 6 à 15, état constaté, limites, décision de sortie) ; `CLAUDE.md` ; `README.md` ; `docs/events/catalogue-evenements.md` (§ 2.1 et § 4) ; `docs/PLAN_DE_TRAVAIL.md` (chantier 4, 5.A.7).
> - **Revues antérieures** : REV-05-001 à REV-05-024 (groupes 1 à 3) ; aucune régression constatée (voir « Points vérifiés »).
> - **Numérotation** : points `REV-05-025` et suivants.

## Synthese

**Migration des 6 services (Tasks 6 à 11).** Le mode opératoire est appliqué dans chaque service :

- interfaces `Cqrs`, `HandleAsync`, handlers `sealed` ;
- handlers d'événements de domaine en `IDomainEventHandler<T>`, toujours dans `DomainEvents.Handlers` et toujours par `IOutboxWriter` ;
- `AddCqrsHandlers` à la place de `AddMediatR` ;
- `PackageReference` MediatR retiré ;
- contrôleurs sans constructeur, avec un handler `[FromServices]` en premier paramètre.

Le diff des 7 contrôleurs (`git diff 08cfbfa HEAD -- "Healthy.*/src/*Api/Controllers/*.cs"`), une fois retirées les lignes `[FromServices]`, `HandleAsync` et `mediator.Send`, ne contient que :

- le retrait de `using MediatR` et du constructeur `IMediator` ;
- l'ajout des `using` `Cqrs` / `Domain.Common` ;
- le passage des signatures sur plusieurs lignes.

Routes, verbes, `[Authorize]` et `ProducesResponseType` sont donc inchangés. Les 41 paramètres `[FromServices]` sont tous à arité 2 (D9), dont les 6 commandes `ICommand` en `ICommandHandler<X, Result>`. La recherche `git grep -nE "I(Command|Query)Handler<[A-Za-z]+>[ )]" -- "Healthy.*/src/*"` est vide.

Le handler d'intégration de MedicalRecords injecte `ICommandHandler<CreateMedicalRecordCommand, Result<MedicalRecordResponse>>` ; sa logique est inchangée.

Les 7 tests D15 reproduisent exactement les 4 appels de chaque `Program.cs` (`AddSharedApiDefaults("<nom>")`, `AddApplicationServices`, `AddInfrastructureServices`, `AddApiHealthChecks`).

**Tests.** Le décompte des assertions (`Should*`, `Verify(`, `Assert.`) et des `[Fact]`/`[Theory]` est identique avant et après dans chaque fichier de test modifié et non supprimé : tests de contrôleur, de handlers, d'intégration et `ProducerExchangeConfigurationTests`. Aucune assertion n'est donc retirée.

Les tests MediatR supprimés (3 par service, 4 pour Appointment) ont une correspondance écrite dans la note, et leurs remplacements existent :

- descripteurs `ICommandHandler<,>` / `IQueryHandler<,>` ;
- théories de chaîne par réflexion ;
- non-vacuité ;
- D12 ;
- résolution des `IDomainEventHandler<>`.

Notification reçoit un `DependencyInjectionTests`, avec `DomainEventHandlerTypes().ShouldBeEmpty()` et un test D9 propre à la commande à arité 1. Appointment a une théorie D9 sur ses 5 commandes à arité 1.

Les tests des handlers d'événements de domaine désérialisent la charge utile et la comparent au catalogue, champ par champ, pour les 13 événements de ces 6 services. Une seule lacune : le cas des champs facultatifs nuls n'est testé que pour les handlers `Created` de Patient et de Staff (REV-05-027).

**Task 13.**

- `DomainEventDispatcher` n'appelle plus que les `IDomainEventHandler<T>`.
- `CqrsConventions.Default` ne contient plus que les interfaces `Cqrs`.
- `FaultyTypes.cs` est réécrit sans perte de type fautif ; `MisplacedDomainEventHandler` passe sur `IDomainEventHandler<>`.
- `FakeMediatR.cs` maintient les preuves 5.A.1 et 5.A.7. `Given_AssemblyUsingMediatR_When_CheckingRule5A7_Then_RuleFails` et ses voisins restent verts, et chacun asserte l'échec de la règle sur `DomainDependsOnMediatR` / `SharedDomainDependsOnMediatR`.
- Le `Skip` de 5.A.7 est retiré dans les 8 projets : 0 test ignoré.
- Le retrait de D14 est complet : aucun alias `using X = Healthy.Shared.Application...`, aucun `SharedCqrs` dans le code ; les seules occurrences de `Healthy.Shared.Application.Common.` en nom complet sont les 3 cas légitimes de Shared.
- Les suppressions de tests (10 tests de behaviors, 24 de la variante MediatR, 2 du dispatcher) sont justifiées une à une, dans un tableau de la note.

L'exclusion `":(exclude,glob)Healthy.*/tests/Healthy.*.ArchitectureTests/**"` est **légitime**. Dans ces 7 projets, `MediatR` n'apparaît que dans :

- des noms de tests ;
- un commentaire ;
- l'appel `MessagingRules.NoMediatRDependency(...)`.

Une vraie dépendance y serait de toute façon détectée par la recherche `PackageReference.*MediatR`, qui n'exclut rien.

**Task 15 (AN-01).**

- Tests rouges consignés avant le correctif (`iteration-05.md:991-1004`).
- Correctif conforme au Step 2 : `IgnoreQueryFilters`, plus grand numéro + 1, suffixe non numérique → `Error("Internal", ...)`.
- 3 tests d'intégration réels par l'API.

**L'hypothèse « ordre lexicographique = ordre numérique » est fausse au-delà de 99 999** : le numéro suivant est formaté en `:D5`, qui donne 6 chiffres à partir de 100 000. Le correctif crée alors une collision permanente, régression par rapport au calcul précédent (REV-05-025).

**Documentation.** `CLAUDE.md`, `README.md` (en anglais, comme prévu jusqu'à l'itération 08), `PLAN_DE_TRAVAIL.md`, `planning/README.md`, `docs/realisation/README.md` et la section « Reports de l'itération 05 » du plan 06 sont exacts et cohérents avec le code. Les Tasks 7 et 4 du plan 06 existent bien (E2E déterministes, devise).

Les critères d'acceptation sont cochés à juste titre ; les deux critères partiels ne sont pas cochés. Les décomptes de la note (1225 unitaires, 0 ignoré) sont confirmés par l'exécution du relecteur.

Les fins de ligne sont préservées : `git diff --stat` et `git diff --ignore-cr-at-eol --stat` sont identiques (20 fichiers, +551/-44 pour l'arbre de travail ; 244 fichiers depuis `08cfbfa`), et les 13 fichiers ajoutés sont entièrement en CRLF.

Deux écarts de langue (REV-05-026) et des incohérences mineures de la note et du plan (REV-05-028) complètent la revue.

**Validations rejouées par le relecteur** (poste Windows, arbre de travail non commité) :

| Commande | Résultat |
| --- | --- |
| `dotnet test <s> --filter "Category!=Integration"` sur les 9 solutions (hors `healthy.slnx` et E2E) | Vert, **1225 tests, 0 échec, 0 ignoré** : Appointment 247 (68 / 114 / 33 / 7 / 25), Billing 127 (8 / 75 / 19 / 7 / 18), Gateway 14, Inventory 107 (7 / 46 / 25 / 7 / 22), MedicalRecords 107 (4 / 57 / 21 / 7 / 18), Notification 65 (4 / 44 / 7 / 7 / 3), Patient 139 (8 / 63 / 38 / 7 / 23), Shared 305 (51 / 53 / 135 / 45 / 21), Staff 114 (17 / 46 / 26 / 7 / 18). Conforme à `iteration-05.md:1048-1059` |
| `dotnet build healthy.slnx` | Succès, 0 avertissement, 0 erreur |
| `git grep -n "MediatR" -- "*.cs" "*.csproj" ":(exclude)Healthy.Shared/tests/Healthy.Shared.Testing/Architecture" ":(exclude)Healthy.Shared/tests/Healthy.Shared.ArchitectureTests" ":(exclude,glob)Healthy.*/tests/Healthy.*.ArchitectureTests/**"` | Vide (code retour 1) |
| `git grep -n "PackageReference.*MediatR" -- "*.csproj"` | Vide |
| `git grep -n "INotificationHandler\|IRequestHandler\|IMediator\|ISender" -- "Healthy.*/src/*.cs" ":!Healthy.Shared/*"` (Task 12) | Vide |
| `git grep -n "MediatR" -- README.md CLAUDE.md "Healthy.*/README.md"` | Vide |
| `git grep -nE "I(Command|Query)Handler<[A-Za-z]+>[ )]" -- "Healthy.*/src/*"` | Vide |
| `git grep -nE "^using \w+ = Healthy\.Shared\.Application"` ; `git grep -n SharedCqrs -- "*.cs"` | Vides |
| `[string]::CompareOrdinal("PAT-2026-100000","PAT-2026-99999")` | `-8` : le numéro à 6 chiffres est classé **avant** `99999` (REV-05-025) |

L'intégration sous WSL (249 sur 249 selon la note) n'a pas été rejouée. Le correctif demandé par REV-05-025 se vérifie sans Docker, par des tests unitaires InMemory.

Un point majeur (REV-05-025) ; trois points mineurs (REV-05-026 à REV-05-028). Aucun point bloquant.

## Points

### REV-05-025 — Correctif AN-01 : le plus grand numéro est lu par ordre lexicographique, faux à partir du 100 000e numéro de l'année (régression)

**Gravite** : Majeur
**Emplacement** :
- tri et commentaire dans les 3 repositories : `Healthy.Patient/src/Healthy.Patient.Infrastructure/Persistence/Repositories/PatientRepository.cs:116`, `:120` ; `Healthy.Staff/src/Healthy.Staff.Infrastructure/Persistence/Repositories/StaffRepository.cs:133`, `:137` ; `Healthy.Billing/src/Healthy.Billing.Infrastructure/Persistence/Repositories/InvoiceRepository.cs:139`, `:143` ;
- formatage du numéro : `Healthy.Patient/src/Healthy.Patient.Application/Commands/CreatePatient/CreatePatientCommandHandler.cs:26`, `Healthy.Staff/src/Healthy.Staff.Application/Commands/CreateStaff/CreateStaffCommandHandler.cs:27`, `Healthy.Billing/src/Healthy.Billing.Application/Commands/CreateInvoice/CreateInvoiceCommandHandler.cs:31` (`{n:D5}`) ;
- hypothèse écrite : `planning/iteration-05-remplacement-mediatr.md:274`, `docs/realisation/implementation-notes/iteration-05.md:1008`.

**Reference** : plan Task 15 Step 2 (« les suffixes sont sur 5 chiffres complétés de zéros : l'ordre lexicographique suit l'ordre numérique ») ; D19 ; règle 5 de `CLAUDE.md` (un correctif commence par un test rouge) ; règle 4 (écart ou limite consigné).
**Constat** : `:D5` fixe un **minimum** de 5 chiffres, pas un maximum : le 100 000e numéro de l'année s'écrit `PAT-2026-100000`. Or `OrderByDescending(p => p.PatientNumber)` classe `PAT-2026-99999` après `PAT-2026-100000`, puisque `'9' > '1'`, que ce soit en ordinal, dans EF InMemory ou avec les collations PostgreSQL usuelles. Preuve : `[string]::CompareOrdinal("PAT-2026-100000","PAT-2026-99999")` vaut `-8`.

Conséquence : une fois `…-100000` créé, la méthode renvoie toujours `99999 + 1 = 100000`, et **toutes** les créations suivantes de l'année échouent sur l'index unique :

- Patient et Staff : 500 ;
- Billing : 409, et le brouillon automatique part en DLQ, symptômes identiques à AN-01.

L'ancien calcul (`CountAsync + 1`) continuait au-delà de 99 999 en l'absence de suppression : c'est donc une **régression** introduite par le correctif. Le seuil est atteignable pour les factures d'un établissement de santé, et moins probable pour les patients et le personnel. L'hypothèse fausse est écrite comme un fait dans le plan, la note et le commentaire du code, aucun test ne couvre la bascule, et rien n'est consigné en limite restante.

**Correction attendue** :
1. **Test rouge d'abord**, dans chacun des 3 `*RepositoryTests` (InMemory) : `Given_SixDigitSuffix_When_GettingNextNumber_Then_ReturnsNumberAfterNumericHighest`. Lignes `<PFX>-2025-99999` et `<PFX>-2025-100000`, résultat attendu `100001`. Le test doit échouer avant le correctif (renvoi de `100000`) ; consigner la sortie.
2. Correctif : ordonner d'abord par longueur puis par valeur, `.OrderByDescending(p => p.PatientNumber.Length).ThenByDescending(p => p.PatientNumber)` (traduit par Npgsql en `length(...)`). À défaut, lire tous les suffixes de l'année et prendre le maximum numérique. Garder le cas « suffixe non numérique → `Internal` ».
3. Corriger la phrase de l'hypothèse aux 3 endroits : commentaire de code, plan `:274`, note `:1008`. Par exemple : « suffixes complétés à 5 chiffres au minimum : tri par longueur puis par valeur ».
4. Si l'utilisateur préfère ne pas corriger : consigner la limite (seuil de 99 999 numéros par an et par service, effet, contournement) dans « Limites restantes » de la note et dans « Reports de l'itération 05 » du plan 06, et retirer l'affirmation fausse du plan, de la note et du code.

**Verification** :
- Le nouveau test est rouge avant le correctif et vert après, dans les 3 solutions.
- `dotnet test Healthy.{Patient,Staff,Billing}/Healthy.{…}.slnx --filter "Category!=Integration"` est vert (139 + 1, 114 + 1, 127 + 1).
- `grep -rn "lexicographique suit l'ordre numérique\|highest string is the highest number" planning docs Healthy.*/src` ne renvoie plus que des formulations corrigées.

**Decision** : A corriger
**Correction** : test rouge `Given_SixDigitSuffix_When_GettingNextNumber_Then_ReturnsNumberAfterNumericHighest` dans les 3 `*RepositoryTests` (échec : 100000 au lieu de 100001), puis tri par longueur puis par valeur dans les 3 repositories ; hypothèse fausse corrigée dans le code, le plan et la note ; unitaires verts, intégration WSL 25/25, 23/23, 45/45 (note, section « Corrections post-revue de fin d'itération (D16) »).

### REV-05-026 — Langue : commentaires ajoutés ou réécrits en anglais (Task 15, `LogPropertyNames`)

**Gravite** : Mineur
**Emplacement** :
- `Healthy.Patient/src/Healthy.Patient.Infrastructure/Persistence/Repositories/PatientRepository.cs:115-116` ;
- `Healthy.Staff/src/Healthy.Staff.Infrastructure/Persistence/Repositories/StaffRepository.cs:132-133` ;
- `Healthy.Billing/src/Healthy.Billing.Infrastructure/Persistence/Repositories/InvoiceRepository.cs:138-139` ;
- `Healthy.Shared/src/Healthy.Shared.Application/Logging/LogPropertyNames.cs:13`, `:16`.

**Reference** : `CLAUDE.md` « Langue » (documentation et commentaires en français pour tout code nouveau ou modifié) ; plan Task 13, liste Modify (« commentaires XML citant MediatR (`LogPropertyNames.cs`, `ApplicationRetryServiceCollectionExtensions.cs`, **à réécrire en français**) ») ; pratique de l'itération (commentaires `//` réécrits en français : mode opératoire, étape 9, `// Adds MediatR`).
**Constat** : tous les commentaires ajoutés depuis `08cfbfa` sont en français, à deux exceptions près :
- les 2 commentaires `//` ajoutés par la Task 15 dans chacun des 3 repositories, en anglais : « Soft-deleted rows are included… », « Suffixes are zero-padded… » ;
- les 2 `<summary>` de `LogPropertyNames.cs`, réécrits à la Task 13 mais laissés en anglais, alors que le plan demande de les réécrire en français. `ApplicationRetryServiceCollectionExtensions.cs` l'a bien été.

La note (`:842`) ne signale pas l'écart pour `LogPropertyNames.cs`.

**Correction attendue** :
- Traduire en français les 6 lignes `//` (en tenant compte de la reformulation demandée par REV-05-025).
- Traduire les 2 `<summary>` modifiés de `LogPropertyNames.cs`, par exemple « Nom de la requête ou de l'opération (par exemple le nom du type de la commande ou de la requête). » et « Identifiant unique de la requête ou de l'opération (un par exécution de gestionnaire). ».

**Verification** : `git diff 08cfbfa -- "*.cs" | grep -E "^\+\s*//" | grep -iE "\b(the|are|is|rows|name of|unique id)\b"` est vide. Le build de `healthy.slnx` donne 0 avertissement.
**Decision** : A corriger
**Correction** : commentaires `//` des 3 repositories et 2 `<summary>` de `LogPropertyNames.cs` réécrits en français.

### REV-05-027 — Handlers `Updated` de Patient et de Staff : cas des champs facultatifs nuls non testé

**Gravite** : Mineur
**Emplacement** : `Healthy.Patient/tests/Healthy.Patient.Application.Tests/DomainEvents/Handlers/PatientDomainEventHandlersTests.cs:92` (seul cas nul, sur `PatientCreatedEventHandler`) ; `Healthy.Staff/tests/Healthy.Staff.Application.Tests/DomainEvents/Handlers/StaffDomainEventHandlersTests.cs:112` (seul cas nul et listes vides, sur `StaffCreatedEventHandler`) ; handlers non couverts sur ce cas : `Healthy.Patient/src/Healthy.Patient.Application/DomainEvents/Handlers/PatientUpdatedEventHandler.cs:29-30`, `Healthy.Staff/src/Healthy.Staff.Application/DomainEvents/Handlers/StaffUpdatedEventHandler.cs:28-32`
**Reference** : mode opératoire, étape 9 (« charge utile complète […] comparaison des champs du catalogue ») ; catalogue § Patient (`Email`, `PhoneNumber` : `string?`) et § Staff (`Department`, `Email`, `PhoneNumber` : `string?` ; `Specialties`, `Schedule` : listes) ; contrôle demandé (« vérifier qu'aucun cas utile ne manque, ex. champs facultatifs »).
**Constat** : `PatientUpdatedEventHandler` et `StaffUpdatedEventHandler` sont des classes distinctes de leurs homologues `Created`, avec leur propre mappage. Aucun test n'exerce leurs champs facultatifs à `null` ni, pour Staff, des listes `Specialties` et `Schedule` vides. Une régression propre à `Updated` laisserait les tests verts :
- `Email = domainEvent.Email ?? ""` ;
- `Specialties = domainEvent.Specialties?.ToList()` qui lève sur une liste nulle.

Les autres services sont complets : Inventory et MedicalRecords n'ont aucun champ facultatif au catalogue, et Appointment n'a que `Reason`, obligatoire, testé avec une valeur vide.
**Correction attendue** : ajouter `GivenPatientUpdatedEventWithoutOptionalFields_WhenHandling_ThenOptionalFieldsAreNullInPayload` et `GivenStaffUpdatedEventWithoutOptionalFields_WhenHandling_ThenOptionalFieldsAreNullAndListsEmptyInPayload` sur le modèle des tests `Created`. À défaut, transformer ces tests en théories sur les deux handlers.
**Verification** : mutation temporaire `Email = domainEvent.Email ?? ""` dans `PatientUpdatedEventHandler` : le nouveau test devient rouge (seul échec), puis on restaure. `dotnet test Healthy.Patient/Healthy.Patient.slnx` et `Healthy.Staff/Healthy.Staff.slnx` (`Category!=Integration`) sont verts, avec un test de plus par solution.
**Decision** : A corriger
**Correction** : tests `GivenPatientUpdatedEventWithoutOptionalFields_...` et `GivenStaffUpdatedEventWithoutOptionalFields_...` ajoutés ; mutation `Email ?? ""` rouge puis restaurée.

### REV-05-028 — Note et plan : périmètre D16 sans la Task 15, statuts « aucun commit » périmés, statut 409 non observé

**Gravite** : Mineur
**Emplacement** :
- `planning/iteration-05-remplacement-mediatr.md:329` ;
- `docs/realisation/implementation-notes/iteration-05.md:32` (D16), `:61`, `:1101` (« tâches 6 à 14 ») ;
- `iteration-05.md:436`, `:497`, `:556`, `:615`, `:681`, `:739`, `:834` (« aucun commit ») ;
- `Healthy.Billing/tests/Healthy.Billing.IntegrationTests/Api/InvoicesApiTests.cs:86` (« avant le correctif : 409 »), à comparer à `iteration-05.md:1004`.

**Reference** : règle 4 de `CLAUDE.md` (décision ou écart consigné dans la note) ; D16 ; D19.
**Constat** :
- La revue unique couvre les tâches 6 à **15** : la Task 15 a été ajoutée après D16 et elle est relue ici. Pourtant le plan (`:329`), D16 (`:32`), l'avancement (`:61`) et la décision de sortie (`:1101`) parlent toujours des « tâches 6 à 14 ».
- Les sections Task 6 à 11 et 13 disent encore « aucun commit », alors que les commits `e1021eb` à `bca0e4e` existent et que le tableau d'avancement (`:52-59`) les cite.
- Le `<summary>` du test d'intégration de Billing affirme « avant le correctif : 409 », alors que la note précise que le statut exact n'a pas été relevé (`:1004` : « 409 attendu d'après AN-01 »).

**Correction attendue** :
- Remplacer « tâches 6 à 14 » par « tâches 6 à 15 » aux 4 endroits, en précisant que la Task 15 a été ajoutée par D19.
- Remplacer « aucun commit » par le commit de chaque section (Task 6 `e1021eb`, … Task 13 `bca0e4e`).
- Dans le `<summary>` de Billing, écrire « avant le correctif : création refusée (409 attendu, AN-01) », ou relever le statut réel au prochain passage WSL et le consigner.

**Verification** : `grep -n "6 à 14" planning/iteration-05-remplacement-mediatr.md docs/realisation/implementation-notes/iteration-05.md` ne renvoie plus de mention du périmètre de la revue ; `grep -n "aucun commit" docs/realisation/implementation-notes/iteration-05.md` ne renvoie plus les sections Task 6 à 13 ; le `<summary>` de `InvoicesApiTests.cs:86` est cohérent avec `iteration-05.md:1004`.
**Decision** : A corriger
**Correction** : périmètre « tâches 6 à 15 » dans le plan et la note ; « aucun commit » remplacé par les commits des Tasks 6 à 11 et 13 ; `<summary>` de Billing sans affirmation 409.

## Points verifies sans remarque

- **Commits et périmètre** :
  - un commit par service (D8), dans l'ordre D7, puis `bca0e4e` pour les Tasks 12-13 ;
  - aucun fichier de `Healthy.E2E`, `Healthy.Gateway`, `Healthy.Dashboard`, `.github` ni du catalogue modifié depuis `08cfbfa` ;
  - aucun nouveau projet de tests d'intégration : les tests de la Task 15 vont dans les classes existantes, donc `ci.yml` n'a rien à changer.
- **Contrôleurs (D4, D9)** : 41 paramètres `[FromServices]`, tous à arité 2, toujours en premier paramètre, y compris avant les paramètres optionnels (`GetList`, `GetByDateRange`, `GetByPatientId`). Les 5 actions à arité 1 d'Appointment et `MarkAsRead` de Notification injectent `ICommandHandler<X, Result>`.
- **Handlers d'intégration** :
  - MedicalRecords : `IMediator` remplacé par le handler à arité 2 ; idempotence et `IntegrationEventFailure` inchangées ;
  - Notification : les 8 handlers d'intégration ne sont pas modifiés et leurs enregistrements sont inchangés ;
  - Appointment n'en a aucun.
- **Événements de domaine et outbox** :
  - les 13 handlers des 6 services écrivent par `IOutboxWriter` ;
  - clés de routage conformes au catalogue § 2.1, nom de type figé par un littéral ;
  - charge utile désérialisée par `IntegrationEventJson.Options` et comparée champ par champ au § 4 :
    - Patient : 6 champs ;
    - Staff : 11 champs, dont `Schedule` en `HH:mm` ;
    - Inventory : 6 champs ;
    - MedicalRecords : 5 champs, plus l'absence de `content` ;
    - Appointment : 6 événements, motif d'annulation vide compris, absence de champ hors catalogue ;
  - `OccurredOn` est contrôlé partout.
- **`DependencyInjectionTests`** :
  - théories par réflexion (chaîne Logging → Validation → Retry → handler pour les commandes, sans Retry pour les requêtes), non-vacuité, D12, contrôle nominatif des handlers d'événements de domaine ;
  - Notification : `ShouldBeEmpty` et D9 ;
  - Appointment : liste exacte des 5 commandes à arité 1 et théorie D9.
  - La correspondance des tests supprimés (3 ou 4 par service) est écrite dans la note.
- **Tests D15** : les 6 nouveaux `FromServicesResolutionTests` sont alignés ligne à ligne sur `Program.cs` (environnement Development, `ValidateOnBuild`). Les mutations consignées incluent l'arité 1 pour Notification et Appointment.
- **Aucune assertion affaiblie** : les nombres d'assertions et de tests sont identiques avant et après dans chaque fichier de test modifié depuis `08cfbfa`, hors ajouts.
- **Task 13** :
  - `Behaviors/*`, anciennes interfaces de `Common` et `DomainEventNotification` supprimés ;
  - `PackageReference` MediatR retiré de Shared ;
  - `DomainEventDispatcher` sans `IPublisher` ;
  - `CqrsConventions.Default` limité à `Cqrs` ;
  - les 2 tests « conventions amputées » visent `Cqrs.ICommand` / `Cqrs.ICommandHandler<>` avec la même sémantique ;
  - `FaultyTypes.cs` : aucun type fautif retiré (`Result<int>` imposé par D13) ;
  - `FakeMediatR.cs` : preuves 5.A.1 / 5.A.7 effectives (tests verts qui assertent l'échec des règles) ;
  - suppressions justifiées dans la note (`iteration-05.md:848-864`) : la caractérisation (23 tests de base) reste rejouée sur les décorateurs.
- **D14 / D17** : plus aucun alias ni nom complet de `Common` dans les services ; les `using ...Cqrs;` restent (D17) ; `CharacterizationTypes.cs` sans `SharedCqrs`.
- **Task 15, hors REV-05-025** :
  - `IgnoreQueryFilters()` n'écarte que le filtre `DeletedAt == null`, le seul `HasQueryFilter` des 3 entités ;
  - `NumberStyles.None` + `InvariantCulture` refusent signe et espaces ;
  - 4 tests unitaires par service et 1 test d'intégration par service, par l'API ;
  - sortie rouge consignée ;
  - commentaires XML des interfaces en français ;
  - signatures et handlers inchangés ;
  - concurrence consignée en limite restante.
- **Documentation (Task 14 Steps 3-4)** :
  - `CLAUDE.md` : puce CQRS exacte (arité 2, `[FromServices]`, D15, 5.A.7), sans le mot MediatR ;
  - `README.md` : 2 mentions remplacées en anglais, cohérentes avec D2 (retry sur les commandes seulement) ;
  - `PLAN_DE_TRAVAIL.md` : 4.1 à 4.10 et 5.A.7 à ✅ « revue à faire », chantier 4 à 🟡, critères du chantier non cochés avant clôture ;
  - `planning/README.md` et `docs/realisation/README.md` à jour ;
  - plan 06 : AN-02, AN-03, AN-05 à AN-08 reportées vers des tâches existantes.
- **Critères d'acceptation du plan 05** : les 3 premiers sont cochés à juste titre ; « Tous les tests verts » et « Parcours sans anomalie » restent non cochés, avec leur motif (D18, AN-02 à AN-08).
- **Décomptes de la note** : 1225 unitaires, 0 ignoré, conformes à l'exécution ; détail Shared −36 (10 + 24 + 2) cohérent ; +12 unitaires et +3 d'intégration pour la Task 15.
- **Revues antérieures** : helper D15 (`FromServicesResolution.cs`, REV-05-017 / 022) non modifié ; test de charge utile de Billing (REV-05-021) modifié seulement par le retrait de D14 ; mode opératoire (REV-05-018 / 024) suivi pour Notification et Appointment.
- **Forme** : fins de ligne CRLF préservées (stats identiques avec et sans `--ignore-cr-at-eol`, nouveaux fichiers entièrement en CRLF) ; nommage `Given…_When…_Then…` ; code, logs et exceptions en anglais.
