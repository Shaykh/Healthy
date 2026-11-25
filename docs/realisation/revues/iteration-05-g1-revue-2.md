# Iteration 05 - Groupe 1 (taches 1 a 2) - Revue 2

**Base** : `f17a688` (rien n'est commité : `git diff f17a688` sur 3 fichiers suivis, plus les fichiers non suivis `Healthy.Shared/tests/Healthy.Shared.Application.Tests/Characterization/` (3 fichiers), `docs/realisation/implementation-notes/iteration-05.md` et `docs/realisation/revues/iteration-05-g1-revue-1.md`) · **Relecteur** : sous-agent relecteur · **Verdict** : Corrections requises

> Contre-revue (tour 2) réalisée le 24/11/2026 sur la branche `iteration/05_replace_mediatr`.
>
> - **Périmètre** : corrections des points REV-05-001 à REV-05-007 de la [revue 1](iteration-05-g1-revue-1.md), et recherche de régressions ou de défauts introduits par ces corrections. Les références sont celles du tour 1 : plan, Tasks 1 et 2, D1 à D11, Task 3 Step 4 et Task 13 complétés ; `CLAUDE.md` ; la note, sections « Corrections post-revue 1 » et « Limites restantes » ; `Behaviors/*.cs` et `ApplicationRetryPipeline.cs`.
> - **Arbitrages de l'orchestrateur, non rouverts** : le test d'ordre Validation -> Retry et les cas de REV-05-005 sont placés dans la classe de base abstraite. L'échec d'intégration non identifié de la référence n'est pas rejoué : il est consigné en limite restante, à surveiller en Task 5.
> - **Numérotation** : les nouveaux points commencent à `REV-05-008`.

## Synthese

Les sept points du tour 1 sont corrigés dans le code, et la correction est prouvée.

- **Ordre Validation -> Retry (REV-05-001)** : il est désormais figé. Le relecteur a refait la mutation : le nouveau test échoue, et lui seul (`ValidationCalls` attendu 1, obtenu 3).
- **Assertions** : elles sont renforcées (gabarits exacts, décompte avant `ShouldAllBe`) sans qu'aucune ne soit affaiblie.
- **Nouveaux chemins** : l'échec métier et le message sans validateur sont caractérisés dans la classe de base, de façon non vacuement verte.
- **Dépendances de la classe de base** : elle ne dépend toujours ni de MediatR ni de `Common`.
- **Robustesse** : aucune fragilité nouvelle liée au temps.

Les décomptes de la note se vérifient : Shared 289, Application.Tests 52, total 1095 (1071 + 21 + 3).

Il reste trois points **mineurs**, tous documentaires, sans incidence sur les tests :

- la note n'a pas été mise à jour partout où la correction l'annonçait (REV-05-008) ;
- deux inexactitudes dans la note (REV-05-009) ;
- un commentaire XML de la classe de base nomme `MediatR` : la classe survit à la Task 13, et la vérification `git grep` de cette tâche le relèvera (REV-05-010).

**Validations rejouées par le relecteur** (poste Windows, arbre de travail non commité) :

| Commande | Résultat |
| --- | --- |
| `dotnet test Healthy.Shared/Healthy.Shared.slnx --filter "Category!=Integration"` | Vert : **289 tests, 288 réussis, 1 ignoré (5.A.7), 0 échec** (Domain 51, Application 52, Web 14, Architecture 42 dont 1 ignoré, Infrastructure 130). Conforme à la note (`iteration-05.md:143`, `:154`) |
| `dotnet test Healthy.Shared/tests/Healthy.Shared.Application.Tests --no-build`, 2 exécutions supplémentaires | 52/52 à chaque fois (353 ms, 343 ms) : pas d'instabilité |
| Mutation REV-05-001 (voir ci-dessous) | 1 échec sur 52 : `Given_CommandRetriedAfterTransientFailures_When_Sent_Then_ValidatorsRunOnlyOnce`, `ValidationCalls` attendu 1, obtenu 3 (`PipelineCharacterizationTests.cs:460`) ; tous les autres tests restent verts |
| Après restauration : `dotnet build … --no-incremental` puis `dotnet test Healthy.Shared/tests/Healthy.Shared.Application.Tests --no-build` | 52/52 |

**Mutation REV-05-001** : dans `MediatRPipelineCharacterizationTests.cs`, les lignes 23 (`ValidationBehavior`) et 24 (`ApplicationRetryBehavior`) ont été inversées par un script binaire qui préserve les fins de ligne CRLF. Après le test, le fichier a été restauré depuis une copie. SHA-256 avant et après : `a26df2a120548cb76a10d10166bb21ed0d696b03c56583712bcc5d40e36abab4`, identique ; `cmp` ne signale aucune différence et `git status --short` est inchangé. Remarque d'exécution : la copie avait conservé l'horodatage d'origine, si bien que la première exécution après restauration a réutilisé l'assembly mutée, encore rouge. Une recompilation `--no-incremental` rétablit 52/52. Ce n'est pas un défaut du code.

Tests d'intégration non rejoués : les corrections ne touchent aucun projet d'intégration, et l'arbitrage les exclut.

## Points

### REV-05-008 — Note : la description de la Task 2 (Step 2) n'a pas été mise à jour avec les corrections annoncées

**Gravite** : Mineur
**Emplacement** : `docs/realisation/implementation-notes/iteration-05.md:133`, `:135`, `:137`, `:158`, `:162`
**Reference** : revue 1, REV-05-001, correction attendue : « Compléter la phrase « ordre observable » de la note » ; REV-05-005, vérification : « La note est mise à jour (« Cas couverts », décompte des tests) » ; `CLAUDE.md`, « Façon de travailler » 4.
**Constat** :
- La ligne `:158` affirme : « Phrase « ordre observable » de la section Step 2 complétée (Validation externe à Retry) ». Or la phrase « Cas couverts » (`:137`) ne cite toujours que deux relations : Logging externe à Validation et Logging externe à Retry. Elle ne mentionne ni l'ordre Validation externe à Retry, ni le test `…_ValidatorsRunOnlyOnce`, ni l'échec métier, ni le message sans validateur.
- `:133` énumère trois méthodes d'envoi abstraites (`SendCommandAsync`, `SendValueCommandAsync`, `SendQueryAsync`) alors qu'il y en a quatre (`SendUnvalidatedCommandAsync`, `PipelineCharacterizationTests.cs:43-44`). C'est pourtant ce que dit `:162`.
- `:135` décrit `CharacterizationTypes.cs` sans `CharacterizationUnvalidatedCommand` et son handler, sans `HandlerProbe.BusinessFailure` ni `ValidationCalls`, et sans la dépendance du validateur de `CharacterizationCommand` à `HandlerProbe` (`CharacterizationTypes.cs:30`, `:38-44`, `:85-91`, `:131-136`).

La section Step 2 est celle que la Task 3 relira pour écrire la sous-classe à décorateurs : elle doit décrire l'API et les types réels.
**Correction attendue** :
- Compléter `:137` : ajouter à l'« ordre observable » « les validateurs ne s'exécutent qu'une fois pour une commande retentée trois fois (Validation externe à Retry) », puis ajouter les cas « échec métier renvoyé par le handler -> `Result` inchangé, 1 appel, [START]/[END], aucun avertissement de retry » et « commande sans validateur -> handler appelé une fois, succès ».
- Ajouter `SendUnvalidatedCommandAsync` à `:133`.
- Compléter `:135` avec `CharacterizationUnvalidatedCommand` et son handler, `BusinessFailure`, `ValidationCalls` et le validateur qui reçoit la sonde.

**Verification** : `grep -n "SendUnvalidatedCommandAsync\|ValidationCalls\|BusinessFailure\|Validation externe à Retry" docs/realisation/implementation-notes/iteration-05.md` renvoie des lignes dans la section « Step 2 : tests de caractérisation », et pas seulement dans le tableau « Corrections post-revue 1 ».
**Decision** : A corriger

**Correction** : Note `iteration-05.md` (Task 2, Step 2) : quatre méthodes d'envoi listées, `CharacterizationUnvalidatedCommand`, `ValidationCalls` et `BusinessFailure` décrits ; « Cas couverts » complété (échec métier, commande sans validateur, Validation externe à Retry). Corrigé par l'orchestrateur, sans troisième tour, sur décision de l'utilisateur.

### REV-05-009 — Note : écart « +24 après la revue 1 » et plan « Step 1 » de la Task 13 annoncé mais non modifié

**Gravite** : Mineur
**Emplacement** : `docs/realisation/implementation-notes/iteration-05.md:143`, `:159` ; `planning/iteration-05-remplacement-mediatr.md:216`, `:220-224`
**Reference** : `CLAUDE.md`, « Façon de travailler » 4 (décisions et écarts consignés exactement) ; plan, Task 1 Step 2 (référence de tests, base du critère d'acceptation).
**Constat** :
- `:143` indique « après la revue 1 : 289 (…) : **+24 après la revue 1** ». L'écart dû à la revue 1 est de +3 (286 -> 289, comme en `:154`) ; +24 est l'écart avec la référence (265 -> 289). La phrase se contredit avec `:154`.
- `:159` affirme : « Le plan est complété : Task 3 Step 4 et Task 13 (liste Modify et Step 1) ». Le diff du plan ne modifie que Task 3 Step 4 (`:140`) et la liste « Modify » de la Task 13 (`:216`). Le Step 1 de la Task 13 (`:220-224`) est inchangé et ne cite ni `CharacterizationTypes.cs` ni `MediatRPipelineCharacterizationTests.cs`. La mention dans « Modify » suffit au sens de REV-05-002 ; c'est l'affirmation de la note qui est inexacte.

**Correction attendue** : à `:143`, remplacer « +24 après la revue 1 » par « +24 par rapport à la référence, dont +3 après la revue 1 ». À `:159`, remplacer « (liste Modify et Step 1) » par « (liste Modify) ». Variante : ajouter réellement au Step 1 de la Task 13 une sous-case « tests de caractérisation : supprimer `MediatRPipelineCharacterizationTests.cs`, retirer de `CharacterizationTypes.cs` les interfaces `Common` et les méthodes `Handle` ». Toute modification du plan requiert l'accord de l'orchestrateur.
**Verification** : `grep -n "+24 après la revue 1\|liste Modify et Step 1" docs/realisation/implementation-notes/iteration-05.md` ne renvoie plus rien, ou, pour la variante, `sed -n 220,226p planning/iteration-05-remplacement-mediatr.md` montre la sous-case de caractérisation.
**Decision** : A corriger

**Correction** : Note : « +21 », « +3 » puis « soit +24 par rapport à la référence » ; ligne REV-05-002 réécrite (« liste Modify seulement ; le Step 1 de la Task 13 est inchangé »). Corrigé par l'orchestrateur, sans troisième tour, sur décision de l'utilisateur.

### REV-05-010 — Le commentaire XML de la classe de base nomme `MediatR` : la vérification de la Task 13 le relèvera

**Gravite** : Mineur
**Emplacement** : `Healthy.Shared/tests/Healthy.Shared.Application.Tests/Characterization/PipelineCharacterizationTests.cs:17`
**Reference** : plan, critère d'acceptation `:259` (« Aucune référence à `MediatR` dans le code (`*.cs`, `*.csproj`) », exceptions limitées aux répertoires d'architecture et à `docs/`, `planning/`) ; Task 13 Step 3 (`:230`, `git grep -n "MediatR" -- "*.cs" …` attendu vide) ; consigne de la Task 2 (classe de base indépendante de MediatR et non modifiée après la Task 2) ; revue 1, REV-05-006 (même logique pour `CharacterizationTypes.cs`).
**Constat** : le `<summary>` de la classe de base contient « chaque variante (MediatR aujourd'hui, décorateurs ensuite) ». Cette classe est destinée à survivre à la Task 13 sans modification (plan `:216` : « la classe de base `PipelineCharacterizationTests.cs` et la sous-classe à décorateurs restent »). Or `git grep -n "MediatR" -- "*.cs"` de la Task 13 Step 3 n'exclut pas `Healthy.Shared.Application.Tests` et renverra cette ligne. Le critère d'acceptation sera alors en échec, ou il faudra modifier la classe de base à la Task 13, ce que la liste « Modify » de la Task 13 ne prévoit pas. Le défaut existait déjà au tour 1, mais n'avait pas été relevé.
**Correction attendue** : reformuler dès maintenant le commentaire sans le mot `MediatR` (par exemple « chaque variante (médiateur actuel, puis décorateurs) »), ce qui ne change que la documentation, aucune assertion. Variante : ajouter cette reformulation à la liste « Modify » de la Task 13, avec l'accord de l'orchestrateur pour modifier le plan.
**Verification** : `grep -n "MediatR" Healthy.Shared/tests/Healthy.Shared.Application.Tests/Characterization/PipelineCharacterizationTests.cs` ne renvoie rien ; `dotnet test Healthy.Shared/tests/Healthy.Shared.Application.Tests` reste à 52/52.
**Decision** : A corriger

**Correction** : Commentaire XML de `PipelineCharacterizationTests.cs` reformulé (« behaviors du médiateur ») : `git grep -n MediatR` sur `PipelineCharacterizationTests.cs` est vide. Corrigé par l'orchestrateur, sans troisième tour, sur décision de l'utilisateur.

## Points verifies sans remarque

**Points du tour 1 vérifiés comme corrigés :**

- **REV-05-001** (ordre Validation -> Retry) : corrigé.
  - Le validateur de `CharacterizationCommand` reçoit la sonde et compte ses exécutions par une règle `Must` toujours vraie (`CharacterizationTypes.cs:38-44`, `:79`, `:85`, `:88`).
  - Le test `Given_CommandRetriedAfterTransientFailures_When_Sent_Then_ValidatorsRunOnlyOnce` est dans la classe de base (`PipelineCharacterizationTests.cs:448-461`) et vérifie `Calls == 3` et `ValidationCalls == 1`.
  - La mutation rejouée par le relecteur le fait échouer seul (1 au lieu de 3) ; le fichier a été restauré à l'identique, SHA-256 vérifié.
  - La règle `Must` ne produit jamais d'erreur, ce qui laisse intacts les messages de validation attendus (`:149-150`, `:162`). Le validateur est enregistré en singleton avec la sonde, elle-même singleton (`:82`, `:88`), donc il n'y a pas de durée de vie incohérente.
  - Seule la mise à jour de la note reste incomplète (REV-05-008).
- **REV-05-002** (adaptation de `CharacterizationTypes.cs`) : corrigé.
  - Dans la note, `:139` et `:159` décrivent l'adaptation des types en Task 3 et leur nettoyage en Task 13.
  - Dans le plan, Task 3 Step 4 (`:140`) prévoit les interfaces `Cqrs` avec alias, `HandleAsync`, la classe de base intouchée et la catégorie D11 avec décompte ; la liste « Modify » de la Task 13 (`:216`) prévoit la suppression de la variante MediatR et le retrait des éléments `Common` de `CharacterizationTypes.cs`.
  - La classe de base ne contient ni `using MediatR` ni `using Healthy.Shared.Application.Common` (`PipelineCharacterizationTests.cs:1-10`), et ses quatre méthodes d'envoi ne sont typées que par les messages de test.
  - Seule l'inexactitude « Step 1 » de la note subsiste (REV-05-009).
- **REV-05-003** (test D11 vacuement vert) : corrigé. `harness.PipelineLogs.Count.ShouldBe(2)` précède `ShouldAllBe` (`MediatRPipelineCharacterizationTests.cs:55-57`), et la même forme est imposée à la future variante (plan `:140`).
- **REV-05-004** (gabarits) : corrigé.
  - Les constantes `StartTemplate`, `EndTemplate` et `ErrorTemplate` (`PipelineCharacterizationTests.cs:26-28`) sont identiques caractère pour caractère aux gabarits de `LoggingBehavior.cs`, ce que confirme le passage vert sur la variante MediatR.
  - Elles sont comparées par `ShouldBe` dans tous les tests de logs (`:292`, `:302`, `:322-323`, `:340`, `:342`, `:364-365`, `:377-378`, `:392-393`, `:410-411`, `:430-431`).
  - Les messages [START] et [END] sont comparés exactement (`:300`, `:310`). Le message [ERROR] est vérifié par son début complet et sa fin `ms` (`:349-350`), ce qui est acceptable puisque la durée varie.
  - Aucune assertion du tour 1 n'est affaiblie : chaque `ShouldStartWith` sur un gabarit est remplacé par une égalité.
- **REV-05-005** (chemins non caractérisés) : corrigé, dans la classe de base comme l'a arbitré l'orchestrateur.
  - Échec métier (`:416-433`) : `Error.Conflict` comparé par égalité, `Calls == 1`, [START]/[END] et aucun avertissement de retry. Le test n'est pas vacuement vert : un décorateur qui retenterait sur `IsFailure` ferait passer `Calls` à 2 ou plus.
  - Message sans validateur (`:435-446`) : `Name` vide, `result.Value == "handled:"`, `Calls == 1`. Un pipeline qui exigerait un validateur ou en appliquerait un autre ferait échouer le test.
  - Les types correspondants sont `CharacterizationTypes.cs:26-30`, `:90-91`, `:126` et `:130-136`. Le décompte de la note reste à compléter (REV-05-008).
- **REV-05-006** (`using MediatR` inutile) : corrigé. `grep -n "MediatR" …/CharacterizationTypes.cs` ne renvoie rien, et le projet compile.
- **REV-05-007** (note) : corrigé.
  - `grep -n "Le plan demande un"` ne renvoie plus rien. La justification de la référence de projet est réécrite (`:147` : choix d'implémentation, transitivité Polly, EF Core et Npgsql, référence conservée après la Task 13).
  - « Lancés successivement puis attendus ensemble » remplace « en parallèle » (`:117`), conformément à `ValidationBehavior.cs`.
  - L'échec d'intégration non identifié est consigné en réserve (`:105`) et en limite restante à surveiller en Task 5 (`:168`), conformément à l'arbitrage.

**Recherche de régressions :**

- **Dépendances de la classe de base** : aucune nouvelle dépendance à MediatR ni à `Common` (`using` de `PipelineCharacterizationTests.cs:1-10`). La seule occurrence textuelle de « MediatR » est le commentaire relevé en REV-05-010.
- **Robustesse au temps** : la seule borne temporelle reste `ElapsedMilliseconds >= 20` pour un délai de 30 ms (`:283`, `:309`), avec une marge suffisante. Les nouveaux tests n'ajoutent ni délai ni assertion de durée, et le retry tourne avec `InitialDelayMs = 1` (`:94`). Trois exécutions vertes consécutives ont été observées par le relecteur, plus 4 au tour 1.
- **Compteurs** : `ValidationCalls` et `Calls` sont incrémentés par `Interlocked` (`CharacterizationTypes.cs:88`, `:105`). Conteneur, sonde et capture de logs sont propres à chaque test : rien n'est partagé entre tests parallèles.
- **Décomptes** : Shared 51 + 52 + 14 + 42 + 130 = 289. Application.Tests 28 + 24 = 52 : 23 tests de base et 1 de variante, plus les 28 tests existants. Total 1071 + 21 + 3 = 1095, les autres solutions étant inchangées par le diff. La note est cohérente (`:143`, `:154`), à la formulation « +24 » près (REV-05-009).
- **Tests existants** : `Common/*BehaviorTests.cs` ne sont pas modifiés (aucun diff sur `Healthy.Shared.Application.Tests` hors `.csproj` et `Characterization/`). Aucun test n'est supprimé ni affaibli.
- **Conventions** (`CLAUDE.md`) : nommage `Given_When_Then`, Shouldly ; les commentaires `///` nouveaux ou modifiés sont en français, les messages et noms de code en anglais ; classes `sealed`. Fins de ligne CRLF préservées.
- **Plan** : seules les cases des Tasks 1 et 2 sont cochées. Les compléments de Task 3 Step 4 et de la liste « Modify » de la Task 13 correspondent à REV-05-002 et REV-05-003.
- **README de réalisation** : section « Iteration 05 » et ligne de statut inchangées depuis le tour 1, toujours exactes (point d'arrêt 1 à valider).
