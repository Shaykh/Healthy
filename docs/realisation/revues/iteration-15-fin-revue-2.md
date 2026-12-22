# Iteration 15 - Fin d'itération (taches 1 a 10, corrections de la revue 1 et Task 11 étape 1) - Revue 2

**Base** : `cd67684` ; périmètre : `git diff cd67684` (arbre de travail non commité) et fichiers non suivis (`AgendaControllersFlowTests.cs`, `AgendaRepositoryTests.cs`) · **Relecteur** : sous-agent relecteur (contre-revue) · **Verdict** : Corrections requises (aucun Bloquant, aucun Majeur, 3 Mineurs de documentation)

> Contre-revue du 22/12/2026 sur la branche `iteration/15_agenda`, en contexte vierge. Elle vérifie les points REV-15-001 à REV-15-008 de la [revue 1](iteration-15-fin-revue-1.md) et cherche les régressions introduites par les corrections.
>
> - **Références** : `CLAUDE.md`, revue 1 (décisions d'arbitrage), note `docs/realisation/implementation-notes/iteration-15.md` (section « Corrections de la revue de fin 1 »), `docs/api-reference/openapi.yaml`, `docs/events/catalogue-evenements.md`, `docs/RUNBOOKS.md`, DAT, cahier `docs/realisation/recette/iteration-15.md`.
> - **Limites 12 et 13** de la note : soumises à l'utilisateur, non rejugées ; leur description a été vérifiée (voir « Points vérifiés sans remarque »).

## Synthese

Les sept corrections de code et de contrat (REV-15-001 à 007) sont **réelles, conformes à la correction attendue et aux décisions**, et couvertes par des tests qui échoueraient sans elles. REV-15-008 est **partiellement** corrigé : la fiche détaillée de `directory.site-changed` dans le catalogue n'a pas suivi la ligne du tableau.

Aucune régression de code relevée :

- aucun test existant supprimé ni affaibli ; le seul retrait (`RuleFor(x => x.Reason).MaximumLength(500)` du validateur) est remplacé par la règle du domaine, testée à trois niveaux ;
- les tests ajoutés pour la couverture (`AgendaRepositoryTests`, `AgendaControllersFlowTests`, tâche horaire, Mobile.Core) portent des assertions utiles (filtres, ordre, portée d'établissement, codes HTTP, en-tête `Location`, paramètres transmis) ;
- le client Kiota ne change que par la description de `listAvailableSlots` et `kiota-lock.json`, ce qui est cohérent avec un `maxLength` ignoré par Kiota et ng-openapi-gen (régénération non rejouée ici, vérifiée par l'orchestrateur).

Trois écarts de documentation restent, tous Mineurs :

- REV-15-009 : reliquat de REV-15-008 (fiche du catalogue, référence de commit du point d'arrêt 3) ;
- REV-15-010 : le README d'Appointment promet encore la liste vide pour un praticien « non publié », contraire au contrat corrigé par REV-15-005 ;
- REV-15-011 : trace d'avancement contradictoire (couverture « sous le cliquet » dans `planning/README.md`, case `ci-local.sh complet` cochée alors que la note dit le contraire, chiffre d'intégration périmé).

**Commandes rejouées par le relecteur** (Windows, sans Docker) :

| Commande | Résultat |
| --- | --- |
| `dotnet test Healthy.Appointment/Healthy.Appointment.slnx --filter "Category!=Integration"` | Domain 120, Application 239, Infrastructure 51, Architecture 17, Api 54 : tout vert (chiffres identiques à la note) |
| `dotnet test Healthy.Mobile/tests/Healthy.Mobile.Core.Tests` | 456 sur 456 |
| `dotnet test Healthy.Shared/Healthy.Shared.slnx --filter "FullyQualifiedName~PlatformEventContractTests"` | vert |

Non rejoué (consigné par l'orchestrateur) : intégration Appointment sous WSL (69 sur 69), régénération des clients, `dotnet format`, mesure de couverture (Appointment 93,6 %, Mobile.Core 98,4 %), APK Release Pro.

## Statut des points de la revue 1

| Point | Statut | Preuve |
| --- | --- | --- |
| REV-15-001 (Majeur) | **Corrigé** | `MembershipChangedIntegrationEventHandler.cs:45-54` : suppression des plages (`ListRulesAsync`, `RemoveRule`) et des blocages (`ListAllBlocksAsync`, `RemoveOccupied`) quand aucune appartenance de l'établissement n'est `IsActivePractitioner` (statut `revoked`, `expired` ou rôle retiré ; `AgendaPractitioner.cs:37`), puis enregistrement et recalcul (`:56-58`). Le contrôle s'exécute après la garde d'événement ancien (`:39-43`) : rejeu sans effet. La suspension passe par `ProfessionalSuspendedIntegrationEventHandler`, non modifié ; Staff n'a pas de statut d'appartenance « suspendu » (`Healthy.Staff.Domain/MembershipStatus.cs:4-16`), donc rien n'est supprimé à la suspension, conformément à la décision. `ListAllBlocksAsync` ne prend que l'état `blocked` (`AgendaRepository.cs:127-128`), sous RLS. Tests : `ProjectionConsumersTests.cs:135-210` (révoqué et expiré, autre établissement et autre praticien intacts, rejeu ; rôle retiré ; appartenance active ; suspension) ; intégration `AgendaApiTests.cs:380-407` (`409` avant, `201` après, plages et agenda du secrétariat de A vides, plages de B intactes). Catalogue (ligne `staff.membership-changed`), runbook (« Révocation d'une appartenance ») et CT-15-014 (`iteration-15.md:79`) à jour. |
| REV-15-002 (Majeur) | **Corrigé** | Branche `ELSE RAISE WARNING` dans `20261221183322_AddAgenda.cs:58-59`, figée par `AgendaModelAndMigrationTests.cs:71`. Modification en place justifiée dans la note (`iteration-15.md:416`). Runbook, section « Rôle système `healthy_appointment_system` sur un volume ou un cluster déjà initialisé » : ordre clé, rôle, migration, rattrapage SQL identique au bloc `SystemRoleGrantsSql` (`AddAgenda.cs:48-56`), recherche de l'avertissement dans le journal du Job `migrations`, contrôle. Prérequis du cahier : `recette/iteration-15.md:21`. Écart accepté : le contrôle demandé (`information_schema.role_table_grants`) est remplacé par `pg_roles` et un `GET /api/v1/slots`, qui lit toujours la vue des plages (`ListAvailableSlotsQueryHandler.cs:52`) et échoue donc sans les droits. Procédure non jouée sur k3s (campagne, Task 11 étape 2). |
| REV-15-003 | **Corrigé** (limite 12 décrite) | `NextAvailabilityHostedService.cs:50-71` : ajout, par établissement connu de la vue, des praticiens ayant une valeur publiée non nulle (`AgendaRepository.cs:135-136`, sous RLS, contexte posé avant la création de la portée) ; échec de la lecture journalisé sans arrêter la passe. Tests : `NextAvailabilityHostedServiceTests.cs:85-103` ; intégration `AgendaReadAndAvailabilityTests.cs:343-367` (valeur nulle publiée). La variante « établissements de la projection `Sites` » n'est pas retenue ; la limite est consignée (note, limite 12 ; runbook, « Tâche horaire »). |
| REV-15-004 | **Corrigé** (voie `appointment.invalid_block` dans le domaine) | `OccupiedSlot.cs:21-22` (`MaxReasonLength = 500`) et `:55-57` (refus après `Trim`) ; règle retirée du validateur (`BlockSlotsCommandValidator.cs:9-11`) ; `maxLength: 500` au contrat (`openapi.yaml:4786`). Tests : Domain `AgendaDomainTests.cs:160-166` (501 refusé, 500 entouré d'espaces accepté), Application `BlockHandlersTests.cs:130-135`, intégration `AgendaApiTests.cs:426-439`. La note rectifie le constat de la revue 1 : le validateur répondait déjà `400` `common.validation`, pas `500` (`iteration-15.md:429`). |
| REV-15-005 | **Corrigé** (contrat et note), voir REV-15-010 pour le README | `openapi.yaml:1965` énumère les critères réellement appliqués et dit l'absence de critère de publication ; choix de forme 7 de la note aligné (`iteration-15.md:145`) ; Kiota régénéré (`SlotsRequestBuilder.cs:43`). |
| REV-15-006 | **Corrigé** | `AgendaControllersTests.cs:109-114` (réflexion de `[Idempotent]` sur `Create` et `Block`) ; intégration `AgendaApiTests.cs:409-424` (`400` `idempotency.key_required` pour les deux créations) ; noms reportés dans CT-15-015 (`recette/iteration-15.md:80`). |
| REV-15-007 | **Corrigé** | Libellé des blocages retiré avant la mise en cache (`AgendaViewModel.cs:159-161`) ; `SessionService` lève `SessionCleared` à chaque effacement (`SessionService.cs:48-51`, `:188-192`) ; Pro y branche `IAgendaCache.Clear()` (`Healthy.Mobile.Pro/MauiProgram.cs:38-48`, cache singleton `:55`). Tests : `AgendaViewModelTests.cs` (`Given_ABlockWithAReason_When_Cached_Then_TheReasonIsNotStored`, contrôle de la sérialisation), `SessionServiceTests.cs` (expiration, révocation, déconnexion ; session valide sans événement). Branchement de `MauiProgram` couvert par le seul build, consigné dans la note. |
| REV-15-008 | **Partiellement corrigé** | Fait : tableau d'avancement de la note (`iteration-15.md:73-75`), cases des points d'arrêt 2 à 4 du plan, ligne de tableau `directory.site-changed` (`catalogue-evenements.md:584`), consommateurs Appointment sur `professional_states` (`:576`, `:607`), règle de REV-15-001 (`staff.membership-changed`). Reste : voir REV-15-009. |

## Points

### REV-15-009 — Reliquat de REV-15-008 : fiche de `directory.site-changed` et référence du point d'arrêt 3

**Gravite** : Mineur
**Emplacement** :

- `docs/events/catalogue-evenements.md:483` : la fiche détaillée dit toujours « Publié par Directory dans la transaction de chaque création, modification ou désactivation d'un site », alors que la ligne du tableau (`:584`) et la note (limite 7, `iteration-15.md:480`) disent « à la création seulement » ;
- `docs/realisation/implementation-notes/iteration-15.md:72` : Task 6 « Step 5 (point d'arrêt 3) : pile complète et E2E sous WSL », sans la mention « validé et commité (`cf540f5`) » donnée pour les points d'arrêt 2 (`632d5cb`) et 4 (`cd67684`).

**Reference** : REV-15-008, corrections attendues 1 et 3 ; `CLAUDE.md`, « Fait foi : … catalogue ».
**Constat** : le catalogue se contredit entre la fiche et le tableau ; la trace d'avancement ne donne pas la référence du point d'arrêt 3.
**Correction attendue** :

1. `catalogue-evenements.md:483` : remplacer le début par « Publié par Directory dans la transaction de la création d'un site (outbox ; Directory n'a ni modification ni désactivation de site à l'itération 15, publication à brancher avec ces opérations), et une fois par site existant par la commande de rattrapage `publish-sites` … ».
2. `iteration-15.md:72` : « Steps 1 à 5 faits ; point d'arrêt 3 validé et commité (`cf540f5`) ; décisions … ».

**Verification** :

- `grep -n "modification ou désactivation d'un site" docs/events/catalogue-evenements.md` ne renvoie rien.
- `grep -n "cf540f5" docs/realisation/implementation-notes/iteration-15.md` renvoie la ligne de la Task 6.
- `dotnet test Healthy.Shared/Healthy.Shared.slnx --filter "FullyQualifiedName~PlatformEventContractTests"` reste vert.

**Decision** : A corriger

### REV-15-010 — README d'Appointment : la promesse « non publié » corrigée au contrat par REV-15-005 y subsiste

**Gravite** : Mineur
**Emplacement** :

- `Healthy.Appointment/README.md:74` (ajouté par la Task 11 étape 1) : « praticien ou acte inconnu, non publié ou non réservable en ligne : liste vide » ;
- `docs/realisation/implementation-notes/iteration-15.md:141` (choix de forme 3) : `appointment.invalid_block` décrit pour « `to` non postérieur à `from` » seulement, alors que le domaine l'emploie aussi pour un motif de plus de 500 caractères (REV-15-004).

**Reference** : REV-15-005 (contrat aligné sur le code : `openapi.yaml:1965`) ; REV-15-004 ; `CLAUDE.md`, « Si le code diverge, corriger d'abord le contrat » (la documentation ne doit pas dire le contraire du contrat).
**Constat** : le README du service, nouvelle documentation de l'itération, reprend l'ancienne description de `listAvailableSlots` que REV-15-005 a retirée du contrat ; le lecteur du README croit à un filtrage par publication qui n'existe pas (limite 13).
**Correction attendue** :

1. `Healthy.Appointment/README.md:74` : « liste vide pour un praticien inconnu, suspendu ou sans appartenance active de praticien, ou pour un acte inconnu, supprimé, d'un autre praticien ou non réservable en ligne (aucun critère de publication de la fiche) ».
2. `iteration-15.md:141` : « `appointment.invalid_block` (`blockSlots` : `to` non postérieur à `from`, motif de plus de 500 caractères, REV-15-004) ».

**Verification** :

- `grep -rn "non publié ou non réservable" Healthy.Appointment/README.md docs/api-reference/openapi.yaml` ne renvoie rien.
- Relecture : README, contrat et choix de forme 7 de la note donnent les mêmes critères.

**Decision** : A corriger

### REV-15-011 — Trace d'avancement contradictoire : couverture, `ci-local.sh`, chiffre d'intégration

**Gravite** : Mineur
**Emplacement** :

- `planning/README.md:111` : « couverture d'Appointment et de Mobile.Core sous le cliquet (voir la note) », alors que la note la donne au-dessus du cliquet après les corrections (`iteration-15.md:452`, `:470`, limite 11) ;
- `planning/iteration-15-agenda-et-disponibilites.md:184` : « [x] Step 1 : documentation alignée ; `ci-local.sh` complet », alors que la note écrit « `ci-local.sh` complet non rejoué à cette étape » (`iteration-15.md:469`) et le garde parmi les conditions de sortie (`:490`) ;
- `docs/realisation/implementation-notes/iteration-15.md:469` : « intégration Appointment 65 sur 65 » dans « État constaté », alors que les validations des corrections donnent 69 sur 69 (`:461`).

**Reference** : `CLAUDE.md`, « Façon de travailler », point 4 (toute décision ou écart consigné dans la note) ; REV-15-008 (trace alignée sur l'état réel) ; règle de réalisation : une case cochée vaut étape réalisée.
**Constat** : le plan déclare réalisée une étape que la note dit non faite, et le tableau des itérations annonce une couverture sous le cliquet qui ne l'est plus. Le lecteur ne sait pas si `ci-local.sh` a été joué avant la PR.
**Correction attendue** :

1. `planning/README.md:111` : remplacer « couverture d'Appointment et de Mobile.Core sous le cliquet (voir la note) » par « revue de fin 1 traitée (contre-revue en cours) ; couverture d'Appointment et de Mobile.Core remise au-dessus du cliquet ».
2. `planning/iteration-15-agenda-et-disponibilites.md:184` : décocher la case, ou la scinder (« [x] documentation alignée » ; « [ ] `ci-local.sh` complet ») tant que `ci-local.sh` n'a pas été joué en entier ; la cocher seulement avec le résultat consigné dans la note.
3. `iteration-15.md:469` : « intégration Appointment 69 sur 69 (après la revue de fin 1) et Directory 65 sur 65 ».

**Verification** :

- `grep -n "sous le cliquet" planning/README.md` ne renvoie rien.
- La case `ci-local.sh` du plan et la phrase de la note `:469` disent la même chose.
- `grep -n "65 sur 65" docs/realisation/implementation-notes/iteration-15.md` ne cite plus l'intégration Appointment dans « État constaté ».

**Decision** : A corriger

## Points verifies sans remarque

- **REV-15-001, cas limites** :
  - une invitation sans `ProfessionalId` ne déclenche rien ;
  - une invitation ou une nouvelle appartenance d'un praticien qui garde une appartenance active de praticien dans l'établissement ne supprime rien (contrôle sur toutes ses appartenances de l'établissement, sous RLS) ;
  - les périodes `booked` et `held` (itération 16) ne sont jamais supprimées par ce chemin ;
  - un échec du recalcul après l'enregistrement fait rejouer le message ; l'égalité de date est acceptée par `Apply`, donc le recalcul est rejoué sans nouvelle suppression.
- **REV-15-003** : le contexte d'établissement est posé avant la création de la portée ; dédoublonnage des couples ; le test « échec de la lecture » prouve que les couples de la vue restent traités.
- **Limites 12 et 13** (note, `iteration-15.md:483-484`) : bien décrites. La 12 précise le cas non repris (établissement sans aucune autre plage) et le moyen de rattrapage (recalcul explicite) ; la 13 dit l'absence de critère de publication et ce qu'il faudrait (projection `directory.listing-changed`). Le runbook (« Tâche horaire ») et le contrat sont cohérents avec elles.
- **Contrat et clients** :
  - seules deux modifications dans `openapi.yaml` (description de `listAvailableSlots`, `maxLength` de `BlockInput.reason`) ;
  - client Kiota cohérent (description, `kiota-lock.json`) ; client Angular sans écart attendu (ni description d'opération ni `maxLength` dans le code généré) ;
  - aucun changement de route, donc `ContractCoverageTests` et `legacy-*.txt` non concernés.
- **Tests ajoutés pour la couverture** : assertions réelles. `AgendaRepositoryTests` contrôle la portée de l'établissement actif, l'ordre, l'exclusion des actes supprimés et les valeurs publiées non nulles ; `AgendaControllersFlowTests` contrôle les codes, `Location` et les paramètres transmis ; les tests Mobile.Core contrôlent les codes de problème, les statuts du contrat, la reconstruction d'un index corrompu et l'en-tête `X-Establishment-Id`. Aucune exclusion de couverture ajoutée ; les seuils ne baissent pas (`Shared` de 60 à 70, `Gateway` de 88 à 89 ; Appointment 93, Mobile.Core 98 inchangés).
- **Documentation de la Task 11 étape 1, conforme au code** :
  - `CLAUDE.md` (entrée « Agenda et disponibilités ») : tables, RLS, vues système, `ProfessionalStates` hors RLS, deux contextes EF et `--context`, routes et politiques, Seneya Pro, jeu D11 ;
  - `README.md` ; DAT (`establishment_practitioners` par appartenance, verrou consultatif de session) ;
  - `RUNBOOKS.md` (rôle système, `publish-sites`, prochaine disponibilité, révocation, fuseau) ;
  - catalogue (statuts « Réalisé », consommateurs Appointment), sous réserve de REV-15-009 ;
  - CT-15-014 et CT-15-015 du cahier.
- **Conventions** : outbox seule (le recalcul publie par `IOutboxWriter`), XML et commentaires en français, journaux et exceptions en anglais, tests `Given_When_Then`, aucune nouvelle interface CQRS.

**Non vérifié par le relecteur** : intégration sous WSL (69 sur 69 selon l'orchestrateur), régénération des clients, `dotnet format`, mesure de couverture, APK Release, procédure du runbook sur le cluster k3s.
