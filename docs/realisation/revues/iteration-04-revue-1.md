# Iteration 04 - Tests d'architecture (taches 1 a 4) - Revue 1

**Base** : `f682e6f` (diff `git diff f682e6f HEAD` : 39 fichiers ; le travail est en réalité **commité** dans `68d2dd7` (Task 1, plans) et `beb8d80` (Tasks 1 à 4), arbre de travail propre) · **Relecteur** : sous-agent relecteur · **Verdict** : Corrections requises

> Revue réalisée le 24/11/2026 sur la branche `iteration/04-tests-architecture`.
>
> - **Périmètre** : plan `planning/iteration-04-tests-architecture.md` (révisé le 24/11/2026), Tasks 1 à 4, décisions D1 à D7, critères d'acceptation et décision de sortie ; `docs/PLAN_DE_TRAVAIL.md` § 5.A ; `CLAUDE.md` ; note `docs/realisation/implementation-notes/iteration-04.md`.
> - **Compatibilité itération 05** : vérifiée contre `planning/iteration-05-remplacement-mediatr.md` (D1, Task 3 Step 6, Task 13, risques).
> - **Numérotation** : première revue de l'itération, points `REV-04-001` et suivants.

## Synthese

Les quatre tâches sont réalisées et le livrable est propre dans son ensemble : bibliothèque de règles unique dans `Healthy.Shared.Testing/Architecture/` (D2), interfaces CQRS en paramètre (`CqrsConventions`, D5), contrôle de non-vacuité sur chaque règle, 5.A.4 par espace de noms (D6), 5.A.7 écrite et en `Skip` dans les 8 projets, résultat de règle testable (`ArchitectureRuleResult`) qui permet de prouver l'échec sur des types fautifs isolés par espace de noms dans l'assembly de tests de Shared (jamais passée aux règles des vrais services). Conventions respectées : `Given_When_Then`, Shouldly, classes `sealed`, messages en anglais, `///` en français (sauf REV-04-001). Le job `backend` de `ci.yml` (filtre `Category!=Integration`, matrice des 9 solutions) exécute les nouveaux projets sans modification.

**Validations rejouées par le relecteur** (poste Windows, dépôt à `beb8d80`) :

| Commande | Résultat |
| --- | --- |
| `dotnet test Healthy.<S>/Healthy.<S>.slnx --filter "FullyQualifiedName~ArchitectureTests"` (Shared + 7 services) | Vert : Shared 24 réussis + 1 ignoré ; chaque service 6 réussis + 1 ignoré (5.A.7) |
| `dotnet test Healthy.<S>/Healthy.<S>.slnx --filter "Category!=Integration"` (9 solutions) | **1054 tests, 0 échec, 8 ignorés** : Shared 248, Gateway 14, Appointment 216, Billing 111, Inventory 95, MedicalRecords 96, Notification 54, Patient 122, Staff 98 (identique à la note) |
| Sonde jetable (projet hors dépôt, dans le répertoire temporaire de session, référençant `Healthy.Shared.Testing`) appliquant les règles à des types construits pour l'occasion | 5.A.4 détecte un `IMessagePublisher` résolu par `IServiceProvider` dans une méthode `async` (bon) ; 5.A.6 détecte un gestionnaire d'arité 2 mal nommé (bon) ; **5.A.5 ne signale pas une commande imbriquée sans validateur** (REV-04-002) ; **5.A.3 ne signale pas un type de l'espace de noms global dépendant d'un autre service** (REV-04-003) |

Aucune violation réelle n'existe sur `develop`, ce qui confirme l'analyse du plan. Le risque identifié par le plan lui-même — **la règle qui ne vérifie rien** — n'est en revanche couvert qu'en partie : la non-vacuité est vérifiée par règle et par service, pas par interface ni par type, si bien que plusieurs violations réelles peuvent encore passer inaperçues (REV-04-002 à REV-04-005), dont une directement exposée par la coexistence prévue à l'itération 05 (REV-04-004).

Neuf points : **cinq majeurs** (REV-04-001 à REV-04-005) et **quatre mineurs** (REV-04-006 à REV-04-009). Aucun bloquant.

**Conclusion : conforme avec réserves.** Les règles fonctionnent et sont vertes ; les cinq points majeurs doivent être corrigés avant la clôture, car l'itération 04 a pour décision de sortie de servir de garde-fou à l'itération 05.

## Points

### REV-04-001 — Commentaires français corrompus (double encodage UTF-8) dans les 14 fichiers des projets de services

**Gravite** : Majeur
**Emplacement** :

- `Healthy.<S>/tests/Healthy.<S>.ArchitectureTests/ArchitectureTests.cs:6`, `:7` et `:55` pour les 7 services (Appointment, Billing, Inventory, MedicalRecords, Notification, Patient, Staff) ;
- `Healthy.<S>/tests/Healthy.<S>.ArchitectureTests/Healthy.<S>.ArchitectureTests.csproj:3` pour les 7 services.

**Reference** : `CLAUDE.md`, « Langue » (`///` en français) et « Particularités » (« Préserver les fins de ligne et l'encodage des fichiers modifiés par script ») ; plan, Task 3 Step 1.
**Constat** : les caractères accentués sont encodés deux fois en UTF-8. Exemple, `ArchitectureTests.cs:6` de Patient : « `/// RÃ¨gles d'architecture du service Patient (chantier 5.A), appliquÃ©es …` » ; octets `52 C3 83 C2 A8 67 6C 65 73` au lieu de `52 C3 A8 67 6C 65 73`. `grep -c "Ã"` renvoie 3 sur chaque `ArchitectureTests.cs` et 1 sur chaque `.csproj` de service, 0 sur les fichiers de Shared (écrits correctement). Le défaut est le signe d'une génération par script qui a relu de l'UTF-8 comme du Latin-1. Accessoirement, ces 14 fichiers n'ont pas de saut de ligne final (dernier octet `}` ou `>`), contrairement aux fichiers de Shared (`0D 0A`).
**Correction attendue** : réécrire les 14 fichiers en UTF-8 correct (contenu identique aux textes français voulus : « Règles », « appliquées », « définies », « Règle », « activée », « itération », « règles partagées »), fins de ligne CRLF, saut de ligne final.
**Verification** : `grep -c "Ã" Healthy.*/tests/Healthy.*.ArchitectureTests/*.cs Healthy.*/tests/Healthy.*.ArchitectureTests/*.csproj` renvoie 0 partout ; `tail -c 2 <fichier> | xxd -p` renvoie `0d0a` ; les tests d'architecture restent verts.
**Decision** : A corriger

### REV-04-002 — 5.A.5 ignore les commandes et requêtes imbriquées : l'exclusion D7 est appliquée au-delà de son périmètre

**Gravite** : Majeur
**Emplacement** : `Healthy.Shared/tests/Healthy.Shared.Testing/Architecture/ConventionRules.cs:67-73` (`ApplicationTypes`, filtre `!t.IsNested`), utilisé par `EveryCommandAndQueryHasValidator` (`:20-22`).
**Reference** : plan, D7 (« exclus des règles **de nommage et de `sealed`** ») ; plan, Task 2 Step 2, 5.A.5 (« pour **chaque** type concret implémentant une interface de commande / requête ») ; `PLAN_DE_TRAVAIL.md` 5.A.5.
**Constat** : `ApplicationTypes` exclut tous les types imbriqués, et cette liste sert aussi à 5.A.5. Une commande déclarée dans une classe englobante (forme « feature slice » courante : `public static class CreateX { public sealed record Command : ICommand; … }`) n'est donc jamais soumise à l'exigence de validateur. Prouvé par la sonde : `P.Application.Feature.NestedCommand : ICommand`, sans validateur, n'est **pas** signalée par 5.A.5 alors que la commande non imbriquée voisine l'est. D7 ne vise que le nommage et `sealed`, pour éviter les faux positifs dus aux types générés ; une commande imbriquée n'est pas un faux positif. Par ailleurs, les types générés par le compilateur n'implémentent jamais `ICommand`/`IQuery`, donc l'exclusion n'apporte rien à 5.A.5.
**Correction attendue** : pour 5.A.5, ne filtrer que les types `[CompilerGenerated]` (garder les types imbriqués), côté commandes/requêtes **et** côté validateurs (un validateur imbriqué doit compter). Conserver l'exclusion des imbriqués pour 5.A.6 seulement, conformément à D7. Ajouter dans `Faulty/FaultyTypes.cs` une commande imbriquée sans validateur (dans `Faulty.Conventions.Application`) et l'assertion correspondante dans `Given_CommandAndQueryWithoutValidator_When_CheckingRule5A5_Then_BothAreReported` (ou un test dédié).
**Verification** : le nouveau test échoue avant la correction (test rouge, règle 5 de `CLAUDE.md`) et passe après ; les 7 tests 5.A.5 de services restent verts.
**Decision** : A corriger

### REV-04-003 — 5.A.1 à 5.A.3 ne vérifient que les types de l'espace de noms de la couche : `Program` (composition root) échappe à 5.A.3

**Gravite** : Majeur
**Emplacement** : `Healthy.Shared/tests/Healthy.Shared.Testing/Architecture/LayerRules.cs:72` (`ResideInNamespaceStartingWith(ns)`), utilisé par `NoDependencyOnOtherServices` (`:39-56`) ; `Healthy.<S>/src/Healthy.<S>.Api/Program.cs` (instructions de niveau supérieur et `public partial class Program;` dans l'espace de noms global, `Program.cs:19` pour Patient).
**Reference** : plan, Task 2 Step 2, 5.A.3 (« **aucune assembly** d'un service ne dépend d'un autre service ») ; `PLAN_DE_TRAVAIL.md` 5.A.3 ; décision de sortie (garde-fou de l'itération 05).
**Constat** : le filtrage par espace de noms a été introduit pour isoler les types fautifs dans une seule assembly de tests (note, « Écarts au plan »), mais il s'applique aussi aux vrais services. Tout type hors de `<Préfixe>.<Couche>` n'est pas contrôlé ; c'est le cas de `Program`, c'est-à-dire précisément la racine de composition où un câblage vers un autre service apparaîtrait d'abord (une `ProjectReference` ajoutée puis un `using Healthy.Billing.Infrastructure;` dans `Program.cs`). Prouvé par la sonde : un type de l'espace de noms global dépendant de `Other.Thing` laisse `NoDependencyOnOtherServices(svc, ["Other"])` au vert. La note le consigne en « Limites restantes », mais c'est un écart à la lettre du plan (« aucune assembly ») qui affaiblit la règle sans nécessité : sur `develop`, toutes les déclarations `namespace` des projets `src` des services commencent par `Healthy.<S>.<Couche>` (vérifié par `grep`), donc vérifier l'assembly entière ne crée pas de faux positif.
**Correction attendue** : pour les vrais services, appliquer 5.A.1 à 5.A.3 à **tous les types de l'assembly** (`Types.InAssembly(assembly)`), en ne gardant le filtre par espace de noms que comme option utilisée par les tests des règles (par exemple un paramètre `ServiceAssemblies.TypeScope` ou un booléen `restrictToLayerNamespace`, faux par défaut). Garder la non-vacuité. Ajouter un test des règles avec un type de l'espace de noms global (ou hors préfixe) dépendant de `Faulty.OtherService`, qui doit être signalé en mode « assembly entière ». Mettre à jour la note (« Écarts au plan », « Limites restantes »).
**Verification** : nouveau test rouge puis vert ; les 7 × 3 tests 5.A.1 à 5.A.3 de services restent verts ; une mutation temporaire ajoutant dans `Program.cs` de Patient une référence à un type `Healthy.Billing.*` (avec `ProjectReference` temporaire) fait échouer 5.A.3 de Patient.
**Decision** : A corriger

### REV-04-004 — Non-vacuité par service et non par interface : une interface CQRS oubliée dans `CqrsConventions` passe inaperçue pendant la coexistence de l'itération 05

**Gravite** : Majeur
**Emplacement** : `Healthy.Shared/tests/Healthy.Shared.Testing/Architecture/ConventionRules.cs:24-28` et `:45-49` (non-vacuité : « au moins une commande », « au moins un gestionnaire ») ; `CqrsConventions.cs:21-25` (`Default`).
**Reference** : plan 04, D5 et risque « Règle vide » ; plan 05, D1 (nouvelles interfaces `Cqrs` à côté de `Common`), Task 3 Step 6, risque « Règles d'architecture 5.A.5 / 5.A.6 vides dans les services migrés ».
**Constat** : la non-vacuité ne détecte que le cas où **aucun** type n'est reconnu dans le service. Elle ne détecte pas l'oubli d'**une** interface. Scénario réaliste à l'itération 05 : la Task 3 Step 6 ajoute à `CqrsConventions` `Cqrs.ICommand`, `Cqrs.IQuery<>` et les gestionnaires mais oublie `Cqrs.ICommand<>` ; Billing migre ; ses commandes à résultat (`CreateInvoiceCommand`, `UpdateInvoiceCommand`) ne sont plus reconnues, la règle 5.A.5 reste verte grâce à `GetInvoicesQuery`, et une commande sans validateur ajoutée ensuite ne serait pas détectée. Même raisonnement si `Cqrs.ICommandHandler<,>` est oublié (gestionnaires d'arité 2 non soumis à `sealed` ni au suffixe). La seule protection actuelle est la règle de `CLAUDE.md` (« toute nouvelle interface CQRS est ajoutée à `CqrsConventions` »), c'est-à-dire la discipline. Sur `develop`, les 41 types Application dont le nom finit par `Command` ou `Query` sont exactement les 41 commandes et requêtes (vérifié par `grep`) : un contrôle de complétude par le nom est donc possible sans faux positif.
**Correction attendue** : ajouter aux règles 5.A.5 et 5.A.6 un contrôle de complétude inverse : tout type concret de la couche Application dont le nom finit par `Command` ou `Query` doit être reconnu comme commande/requête par `CqrsConventions`, et tout type dont le nom finit par `CommandHandler` ou `QueryHandler` doit être reconnu comme gestionnaire ; sinon échec avec un message du type « `X` looks like a command but implements no interface declared in `CqrsConventions` ». Ajouter dans `Faulty/` un type `OrphanCommand` (nom en `Command`, sans interface de `Default`) et un `OrphanCommandHandler`, avec un test qui prouve l'échec. Mentionner ce contrôle dans la note et dans le plan 05 (Task 3 Step 6 : il fera échouer un oubli).
**Verification** : nouveau test rouge puis vert ; tests de services verts ; mutation temporaire retirant `typeof(ICommand<>)` de `CqrsConventions.Default` : les tests 5.A.5 des services ayant des commandes à résultat (Billing, Patient…) **échouent** (aujourd'hui ils restent verts).
**Decision** : A corriger

### REV-04-005 — Les tests des règles ne couvrent ni `ICommand<T>` ni `ICommandHandler<,>` (arité 2)

**Gravite** : Majeur
**Emplacement** : `Healthy.Shared/tests/Healthy.Shared.ArchitectureTests/Faulty/FaultyTypes.cs:27-51` (cas propre : `ICommand`, `ICommandHandler<>`, `IQuery<>`, `IQueryHandler<,>`) et `:127-151` (cas fautifs : `ICommand`, `IQuery<int>`, `ICommandHandler<>`, `IQueryHandler<,>`).
**Reference** : plan, Task 2 Step 2, 5.A.6 (« arités 1 et 2 ») ; critère d'acceptation « Chaque règle est prouvée par un test qui la fait échouer sur un type fautif » ; `planning/iteration-05` D1 (arité 1 dérivée de l'arité 2).
**Constat** : deux des six interfaces de `CqrsConventions.Default` ne sont exercées par aucun type, ni propre ni fautif. Retirer `typeof(ICommand<>)` ou `typeof(ICommandHandler<,>)` de `Default` laisse les 22 tests des règles au vert, et aussi les tests de services (voir REV-04-004). La sonde montre que la détection fonctionne aujourd'hui (gestionnaire d'arité 2 mal nommé signalé, commande `ICommand<Result<int>>` sans validateur signalée), mais rien ne la protège d'une régression lors de la réécriture de `CqrsConventions` à l'itération 05 (ajout des interfaces `Cqrs`, puis retrait de celles de `Common` en Task 13).
**Correction attendue** : dans `Faulty.Conventions.Application`, ajouter une commande `ICommand<int>` sans validateur et un gestionnaire `ICommandHandler<…, int>` non `sealed` ou mal nommé ; dans `Faulty.Clean.Application`, ajouter une commande `ICommand<int>` validée et son gestionnaire d'arité 2 correct. Compléter les assertions des tests 5.A.5 et 5.A.6.
**Verification** : mutation temporaire retirant `typeof(ICommandHandler<,>)` puis `typeof(ICommand<>)` de `Default` : au moins un test de `ArchitectureRulesTests` échoue à chaque fois ; état normal : tout vert.
**Decision** : A corriger

### REV-04-006 — Les tests des règles 5.A.1, 5.A.2 et des règles Shared ne prouvent pas toutes les dépendances interdites

**Gravite** : Mineur
**Emplacement** : `Healthy.Shared/tests/Healthy.Shared.ArchitectureTests/Faulty/FaultyTypes.cs:61-97` ; `ArchitectureRulesTests.cs:25-34` (5.A.1) et `:53-61` (5.A.2) ; `SharedArchitectureTests.cs:13-23`.
**Reference** : critère d'acceptation « Chaque règle est prouvée par un test qui la fait échouer sur un type fautif » ; plan, Task 2 Step 2 (listes explicites d'espaces de noms interdits).
**Constat** : 5.A.1 interdit 8 espaces de noms, les tests en prouvent 3 (Application, MediatR, EF Core) ; Infrastructure, Api, `Healthy.Shared.Application`, `Healthy.Shared.Infrastructure` et `Healthy.Shared.Web` peuvent être retirés de la liste (`LayerRules.cs:21-24`) sans qu'aucun test n'échoue. 5.A.2 interdit 5 espaces de noms, les tests en prouvent 2 (Api, `Healthy.Shared.Infrastructure`, `Healthy.Shared.Web` non prouvés). Les règles `SharedDomainIsIndependent` et `SharedApplicationIsIndependent` n'ont aucun test d'échec (espace de noms codé en dur, donc non testables sur les types fautifs).
**Correction attendue** : ajouter un type fautif par espace de noms interdit non couvert (une dépendance vers `Faulty.Layering.Api.ApiMarker`, vers `Healthy.Shared.Infrastructure.*` et `Healthy.Shared.Web.*` sont faisables depuis l'assembly de tests) et les assertions correspondantes ; pour les règles Shared, factoriser la liste interdite (par exemple `LayerRules.SharedDomainForbidden`) et la tester via `Check` sur un espace de noms fautif, ou consigner dans la note que ces deux règles ne sont prouvées que par `Check`.
**Verification** : retirer temporairement chaque entrée des listes de `LayerRules.cs` fait échouer au moins un test ; état normal vert.
**Decision** : A corriger

### REV-04-007 — 5.A.4 : nom de `IMessagePublisher` en chaîne littérale, et gestionnaires hors de `DomainEvents.Handlers` non détectés

**Gravite** : Mineur
**Emplacement** : `Healthy.Shared/tests/Healthy.Shared.Testing/Architecture/MessagingRules.cs:11` (`"Healthy.Shared.Application.Common.IMessagePublisher"`) et `:20-26` (non-vacuité sur « un type quelconque » de l'espace de noms).
**Reference** : plan, D6 et risque « Règle 5.A.4 difficile à exprimer » ; `CLAUDE.md`, « Outbox obligatoire ».
**Constat** : si `IMessagePublisher` change d'espace de noms (le plan 05 réorganise `Common` et envisage en Task 13 Step 2 de déplacer des abstractions), la chaîne ne correspond plus à rien et la règle reste verte, la non-vacuité étant satisfaite par n'importe quel type de l'espace de noms. Par ailleurs, D6 assume qu'un gestionnaire créé hors de `DomainEvents.Handlers` n'est pas vu (consigné dans la note), mais rien ne signale ce placement alors que l'interface est connue (`INotificationHandler<DomainEventNotification<>>` aujourd'hui, `IDomainEventHandler<>` à l'itération 05).
**Correction attendue** : utiliser `typeof(IMessagePublisher).FullName!` (le projet référence déjà `Healthy.Shared.Application`, `Healthy.Shared.Testing.csproj:25`) ; optionnellement, ajouter à `CqrsConventions` une liste `DomainEventHandlerInterfaces` et un contrôle « tout type implémentant l'une de ces interfaces réside dans `DomainEvents.Handlers` », que l'itération 05 complétera avec `IDomainEventHandler<>`.
**Verification** : compilation ; tests 5.A.4 (Shared et services) verts ; si le contrôle optionnel est ajouté, un type fautif implémentant l'interface hors de l'espace de noms le fait échouer.
**Decision** : A corriger

### REV-04-008 — Message du `Skip` de 5.A.7 inexact pour les services

**Gravite** : Mineur
**Emplacement** : `Healthy.<S>/tests/Healthy.<S>.ArchitectureTests/ArchitectureTests.cs:56` (7 services).
**Reference** : plan, D3 et critère « Règle 5.A.7 écrite, activable par la suppression d'un `Skip` » ; `CLAUDE.md`, « Langue » (messages en anglais, exacts).
**Constat** : le message affirme « fails today because every layer still references MediatR ». Les projets Domain ne référencent pas MediatR (aucune occurrence dans `Healthy.*/src/*.Domain/` ; le plan le constate pour 5.A.1). Le message induit en erreur celui qui activera la règle.
**Correction attendue** : « …fails today because the Application, Infrastructure and Api layers still reference MediatR. » (ou une formulation équivalente exacte).
**Verification** : `grep -n "every layer" Healthy.*/tests/*.ArchitectureTests/ArchitectureTests.cs` vide.
**Decision** : A corriger

### REV-04-009 — Note et suivi de réalisation partiellement inexacts

**Gravite** : Mineur
**Emplacement** :

- `docs/realisation/implementation-notes/iteration-04.md:7` (« n'est **pas encore commité** … modification non commitée ») et `:57` (« aucun commit ») ;
- `docs/realisation/implementation-notes/iteration-04.md:48` (« 980 (946 à la base de l'itération 03, augmentée par les tests livrés par **cette** itération) ») ;
- `docs/realisation/README.md:93` (tableau « Statut » : « 04 à 08 | – | ⬜ »).

**Reference** : `CLAUDE.md`, « Façon de travailler » règle 4 ; `docs/realisation/README.md` (trace).
**Constat** : le plan révisé et le travail sont commités (`68d2dd7`, `beb8d80`, corps « Iteration 04 (tasks 1 to 4) ») ; la note dit le contraire. La baseline 980 est la base `f682e6f`, augmentée par l'itération **03**, pas par la présente itération (qui porte le total à 1054). L'itération 04 n'apparaît pas dans le tableau de statut du README de réalisation alors que sa section a été ajoutée. Les statuts de `PLAN_DE_TRAVAIL.md` § 5.A (5.A.1 à 5.A.6 « verts en local, CI à constater », 5.A.7 « `Skip` ») sont, eux, exacts.
**Correction attendue** : dans la note, remplacer les mentions « pas encore commité » / « aucun commit » par les références des commits ; corriger « par cette itération » en « par l'itération 03 » ; ajouter une ligne 04 au tableau « Statut » du README (par exemple « 🟡 tests verts en local ; revue 1 en cours ; CI à constater sur la PR ») et ramener la ligne générique à « 05 à 08 ». Consigner dans la note les corrections issues de cette revue.
**Verification** : relecture des lignes citées ; `grep -n "aucun commit\|pas encore commité" docs/realisation/implementation-notes/iteration-04.md` vide.
**Decision** : A corriger

## Points verifies sans remarque

- **Task 1** : note `iteration-04.md` (décisions D1 à D7 avec leur statut, état au démarrage, baseline, avancement) et section « Iteration 04 » de `docs/realisation/README.md` présentes.
- **Task 2, paramètres** : `ServiceAssemblies` (record, préfixe, 4 assemblies, `HasDomainEvents`, espaces de noms dérivés, 6 autres préfixes) et `CqrsConventions` (record, `Default` sur `Healthy.Shared.Application.Common`, détection par définition générique ouverte via `GetInterfaces()`, donc interfaces héritées comprises) conformes à D5. Le passage à quatre listes (suffixe `CommandHandler` / `QueryHandler` selon la nature) et le sixième fichier `ArchitectureRuleResult.cs` sont des écarts justifiés et consignés.
- **Listes d'espaces de noms** : 5.A.1 (`<P>.Application/Infrastructure/Api`, `Healthy.Shared.Application/Infrastructure/Web`, EF Core, MediatR), 5.A.2 (`<P>.Infrastructure/Api`, `Healthy.Shared.Infrastructure/Web`, EF Core), 5.A.3 (6 autres préfixes, `OtherServicePrefixes` testé) et règles Shared conformes à la lettre du plan (Task 2 Step 2, Task 3 Step 2).
- **5.A.4** : détecte un champ, un paramètre de constructeur principal et une résolution par `IServiceProvider` dans une machine d'état `async` (sonde) ; non-vacuité conditionnée par `HasDomainEvents` (Notification à `false`, testé dans les deux sens).
- **5.A.6** : `sealed` et suffixes vérifiés pour les arités 1 et 2 (sonde), validateurs suffixés `Validator` ; exclusions D7 (`[CompilerGenerated]`, imbriqués) conformes au plan pour cette règle ; cas propre avec gestionnaire `async` vert.
- **5.A.7** : `NoMediatRDependency` vérifie les assemblies entières et sa non-vacuité ; prouvée en échec (`Given_AssemblyUsingMediatR_When_CheckingRule5A7_Then_RuleFails`) ; `Skip` dans les 8 projets, activable par simple retrait.
- **Isolement des types fautifs** : ils vivent dans `Healthy.Shared.ArchitectureTests`, sous `Healthy.Shared.ArchitectureTests.Faulty.<Cas>.<Couche>` ; aucune règle de service ne reçoit cette assembly, et `SharedArchitectureTests` ne passe que `Healthy.Shared.Domain` et `Healthy.Shared.Application`.
- **Preuve que les règles voient les vrais types** : mutation consignée dans la note (retrait de `sealed` sur `DeletePatientCommandHandler`), cohérente avec le code.
- **Task 3** : 7 projets de services + Shared ; références `Healthy.<S>.Api` et `Healthy.Shared.Testing` ; types marqueurs par couche ; packages de test identiques aux projets existants (`Microsoft.NET.Test.Sdk` 18.4.0, Shouldly 4.3.0, xunit 2.9.3, runner 3.1.5) ; projets ajoutés aux 8 `.slnx` ; `healthy.slnx` non concerné (ne liste aucun projet de tests). Aucun trait `Integration`, donc pas d'ajout au job `integration`, conformément à `CLAUDE.md`.
- **CI** : `.github/workflows/ci.yml:37-42`, job `backend`, `dotnet test Healthy.<S>/Healthy.<S>.slnx --filter "Category!=Integration"` sur la matrice des 9 solutions : les nouveaux projets sont exécutés sans modification.
- **Task 4** : aucune violation sur `develop`, aucun `Skip` de dette (D3 sans objet), `NoValidatorRequiredAttribute` non créé (D4 révisée) ; `CLAUDE.md` mis à jour (commande des tests d'architecture et règle `CqrsConventions`) ; statuts 5.A.1 à 5.A.7 de `PLAN_DE_TRAVAIL.md` exacts.
- **Conventions** : noms `Given_When_Then`, Shouldly, classes de tests `sealed`, `///` et commentaires en français dans Shared, messages d'échec et de `Skip` en anglais ; aucun test existant supprimé ni affaibli (980 → 1054, +74 conformes au détail de la note).
- **Plan 05** : la Task 3 Step 6 (ajout des interfaces `Cqrs` à `CqrsConventions`) et la Task 13 (retrait de celles de `Common`, retrait du `Skip`) s'appuient correctement sur le livrable ; le retrait des interfaces de `Common` provoquera une erreur de compilation de `CqrsConventions.cs` (référence `using Healthy.Shared.Application.Common`), donc pas de règle silencieusement vide à cette étape. Le cas résiduel de coexistence partielle est traité par REV-04-004.
