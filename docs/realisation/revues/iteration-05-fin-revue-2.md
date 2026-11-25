# Iteration 05 - Fin d'itération (taches 6 a 15) - Revue 2

**Base** : `08cfbfa` (HEAD `bca0e4e` plus l'arbre de travail non commité : 23 fichiers suivis modifiés, `git diff --stat` +696/-55, plus le fichier non suivi `docs/realisation/revues/iteration-05-fin-revue-1.md`) · **Relecteur** : sous-agent relecteur · **Verdict** : Conforme (1 point mineur, aucun bloquant ni majeur)

> Contre-revue réalisée le 25/11/2026 sur la branche `iteration/05_replace_mediatr`.
>
> - **Périmètre** : vérification des corrections de REV-05-025 à REV-05-028 (revue `iteration-05-fin-revue-1.md`) ; diff des fichiers touchés depuis la revue 1 (3 repositories, 3 interfaces, 3 `*RepositoryTests`, 2 tests de handlers d'événements de domaine, `InvoicesApiTests.cs`, `LogPropertyNames.cs`, plan et note de l'itération 05) ; section « Corrections post-revue de fin d'itération (D16) » de la note (`iteration-05.md:1034-1076`) ; recherche de régressions.
> - **Non rejoué** : l'intégration sous WSL (déclarée verte, Patient 25, Staff 23, Billing 45). Aucun doute précis ne le justifie : le correctif ne change que l'ordre du tri, sa traduction SQL (`length()`) est exercée par les 3 tests d'intégration de la Task 15, et le cas à 6 chiffres est prouvé par les tests unitaires et la mutation ci-dessous.
> - **Numérotation** : suite de la revue 1, points `REV-05-029` et suivants.

## Synthese

Les 4 points de la revue 1 sont corrigés (voir « Points du tour 1 vérifiés corrigés »).

**REV-05-025, preuve par mutation.** Le relecteur a retiré temporairement, dans les 3 repositories, la ligne `.OrderByDescending(x => x.Number.Length)` et remplacé `.ThenByDescending(` par `.OrderByDescending(`, ce qui rétablit le tri lexicographique de la revue 1. Résultat, `dotnet test Healthy.<S>/Healthy.<S>.slnx --filter "FullyQualifiedName~Repositories"` :

| Solution | Résultat sous mutation | Seul échec |
| --- | --- | --- |
| Patient | 1 échec sur 20 (`Healthy.Patient.Infrastructure.Tests`) | `PatientRepositoryTests.Given_SixDigitSuffix_When_GettingNextNumber_Then_ReturnsNumberAfterNumericHighest` : attendu `100001`, obtenu `100000` |
| Staff | 1 échec sur 18 (`Healthy.Staff.Infrastructure.Tests`) | `StaffRepositoryTests.Given_SixDigitSuffix_...` : attendu `100001`, obtenu `100000` |
| Billing | 1 échec sur 18 (`Healthy.Billing.Infrastructure.Tests`) | `InvoiceRepositoryTests.Given_SixDigitSuffix_...` : attendu `100001`, obtenu `100000` |

Les 3 fichiers ont été restaurés à l'identique depuis une copie, contrôle par `git hash-object` avant et après :

| Fichier | SHA-1 avant | SHA-1 après restauration |
| --- | --- | --- |
| `PatientRepository.cs` | `0c018a1db0e207c85c928ace868dd121dd74830a` | `0c018a1db0e207c85c928ace868dd121dd74830a` |
| `StaffRepository.cs` | `10e2414a74e79dcf0775b4764f250627d947e2f7` | `10e2414a74e79dcf0775b4764f250627d947e2f7` |
| `InvoiceRepository.cs` | `6d13da78826c81b1aaf72dee7ec99ac3347b23d2` | `6d13da78826c81b1aaf72dee7ec99ac3347b23d2` |

`cmp` avec la copie : identiques ; `git diff --stat` des 3 fichiers inchangé (21 lignes chacun).

**REV-05-027, mutation complémentaire sur Staff** (la note ne consigne que celle de Patient). `Department = domainEvent.Department ?? ""` dans `StaffUpdatedEventHandler` : `GivenStaffUpdatedEventWithoutOptionalFields_..._ThenOptionalFieldsAreNullAndListsEmptyInPayload` devient rouge, seul échec (1 sur 4 de `StaffDomainEventHandlersTests`). Fichier restauré : SHA-1 `f5abb4836e7a62daad9ef0a4ce0ed0ee8357c98f` avant et après, aucune modification au sens de `git status`.

**Régressions.** Aucune dans le code. Depuis la revue 1, le code de production ne change que par :

- le tri des 3 repositories (`PatientRepository.cs:121-122`, `StaffRepository.cs:138-139`, `InvoiceRepository.cs:144-145`) ;
- les commentaires traduits.

`IgnoreQueryFilters`, le filtre du préfixe de l'année, `NumberStyles.None` + `InvariantCulture` et le cas « suffixe non numérique → `Internal` » sont inchangés ; les 4 tests unitaires de la Task 15 par service restent verts. Un suffixe non numérique de 5 caractères reste classé en tête parmi les suffixes de même longueur (`'A'` > `'9'`), donc toujours détecté. Les tests ajoutés n'affaiblissent rien : +5 tests, aucune assertion retirée. Fins de ligne préservées : `git diff --stat` et `git diff --ignore-cr-at-eol --stat` identiques (23 fichiers, +696/-55).

Seul reste un défaut de mise à jour de la note : le chiffre « 1225 unitaires » de la décision de sortie n'a pas été porté à 1230, et les statuts de la revue de fin d'itération sont restés à « à faire » (REV-05-029).

**Validations rejouées par le relecteur** (poste Windows, arbre de travail non commité, après restauration des mutations) :

| Commande | Résultat |
| --- | --- |
| Mutation REV-05-025 (tri lexicographique rétabli dans les 3 repositories), `--filter "FullyQualifiedName~Repositories"` | Rouge : 1 échec par solution, uniquement `Given_SixDigitSuffix_...` (100000 au lieu de 100001) ; fichiers restaurés, SHA-1 identiques |
| Mutation REV-05-027 (`Department ?? ""` dans `StaffUpdatedEventHandler`), `--filter "FullyQualifiedName~StaffDomainEventHandlersTests"` | Rouge : 1 échec sur 4, uniquement le nouveau test `Updated` ; fichier restauré, SHA-1 identique |
| `dotnet test Healthy.Patient/Healthy.Patient.slnx --filter "Category!=Integration"` | Vert, **141** (Domain 8, Application 64, Infrastructure 39, Architecture 7, Api 23), 0 ignoré |
| `dotnet test Healthy.Staff/Healthy.Staff.slnx --filter "Category!=Integration"` | Vert, **116** (17 / 47 / 27 / 7 / 18), 0 ignoré |
| `dotnet test Healthy.Billing/Healthy.Billing.slnx --filter "Category!=Integration"` | Vert, **128** (8 / 75 / 20 / 7 / 18), 0 ignoré |
| `dotnet test Healthy.Shared/Healthy.Shared.slnx --filter "Category!=Integration"` | Vert, **305** (Domain 51, Application 53, Architecture 45, Web 21, Infrastructure 135), 0 ignoré |
| `dotnet build healthy.slnx` | Succès, 0 avertissement, 0 erreur |
| `git diff -- "*.cs" \| grep -E "^\+\s*//" \| grep -iE "\b(the\|are\|is\|rows\|name of\|unique id)\b"` (vérification de REV-05-026) | Vide (code retour 1) |
| `grep -rn "lexicographique\|highest string is the highest number\|zero-padded" planning docs Healthy.*/src Healthy.*/tests` | Plus que des formulations corrigées (plan `:274`, note `:1008`, `:1040`, `<summary>` des 3 tests) et la revue 1 |

Décomptes conformes à la note (`iteration-05.md:1062-1067`, `:1073`).

## Points

### REV-05-029 — Note : décision de sortie restée à « 1225 unitaires » et statuts de la revue de fin d'itération non mis à jour après la revue 1

**Gravite** : Mineur
**Emplacement** :
- `docs/realisation/implementation-notes/iteration-05.md:1146` (« une base de tests chiffrée (1225 unitaires, 249 d'intégration, 0 ignoré) ») ;
- `iteration-05.md:61` (« Revue de code des tâches 6 à 15 [...] à faire »), `:80` (Task 14 : « revue de fin d'itération (D16) à venir »), `:1133` (« État au 25/11/2026 (avant la revue de fin d'itération) »), `:1144` (« Reste à faire : la revue de fin d'itération (D16) [...] puis ses corrections et au plus une contre-revue »).

**Reference** : règle 4 de `CLAUDE.md` (la note reflète les décisions et l'état, dans la même tâche) ; REV-05-028 (cohérence de la note) ; correction de REV-05-025 à REV-05-027 (+5 tests unitaires).
**Constat** :
- Les corrections ont porté le total unitaire à 1230 dans le tableau des corrections (`:1067`, `:1073`), dans « Décomptes finaux » (`:1102`), dans la décision de sortie (`:1141`) et dans le plan (`planning/iteration-05-remplacement-mediatr.md:297`). La phrase « L'itération 06 peut s'appuyer sur » (`:1146`) dit encore **1225**. Les deux chiffres coexistent dans la même section.
- La revue 1 est faite et ses 4 points sont corrigés (section `:1034`), mais l'avancement (`:61`), la Task 14 (`:80`) et la décision de sortie (`:1133`, `:1144`) présentent toujours la revue comme à faire, sans mention de la revue 1 ni de ses corrections. `:81` (Task 15) renvoie pourtant déjà à « Corrections post-revue de fin d'itération (D16) ».
- `docs/PLAN_DE_TRAVAIL.md` (« revue de fin d'itération à faire », `:84`, `:211-220`, `:245`) et `docs/realisation/README.md:107` peuvent rester en l'état jusqu'à la clôture, qui les mettra à jour : ils ne sont pas visés ici.

**Correction attendue** :
- `:1146` : remplacer « 1225 unitaires » par « 1230 unitaires ».
- `:61` : « Revue de code des tâches 6 à 15 (Task 15 ajoutée par D19) : unique, en fin d'itération (D16) ; revue 1 faite (`iteration-05-fin-revue-1.md`, REV-05-025 à 028 corrigés), contre-revue `iteration-05-fin-revue-2.md`. »
- `:80` : remplacer « revue de fin d'itération (D16) à venir » par « revue de fin d'itération (D16) : revue 1 et corrections faites, contre-revue faite ».
- `:1133` : « État au 25/11/2026 (après la revue de fin d'itération et sa contre-revue) ».
- `:1144` : retirer la revue, ses corrections et la contre-revue de « Reste à faire » ; garder le commit, la CI et la décision sur les critères partiels.

**Verification** :
- `grep -n "1225" docs/realisation/implementation-notes/iteration-05.md` ne renvoie plus que les lignes « avant » (`:1067`, colonne « Avant ») ou des mentions explicitement historiques.
- `grep -n "à faire\|à venir\|avant la revue" docs/realisation/implementation-notes/iteration-05.md` ne renvoie plus aucune ligne sur la revue de fin d'itération.

**Decision** : A corriger (utilisateur, 25/11/2026 : corrigé sans troisième tour)

**Correction** : faite par l'orchestrateur : `iteration-05.md`, décision de sortie à 1230 tests unitaires ; statuts de la revue de fin d'itération passés à « faite » dans la note (avancement, état constaté, décision de sortie), `planning/README.md`, `docs/realisation/README.md` et `docs/PLAN_DE_TRAVAIL.md`.

## Points du tour 1 vérifiés corrigés

- **REV-05-025** — Corrigé.
  - Test `Given_SixDigitSuffix_When_GettingNextNumber_Then_ReturnsNumberAfterNumericHighest` présent dans les 3 services : `PatientRepositoryTests.cs:198`, `StaffRepositoryTests.cs:194`, `InvoiceRepositoryTests.cs:211`. Données `<PFX>-2025-99999` et `<PFX>-2025-100000`, attendu `100001`, `<summary>` en français.
  - Le test échoue sans le tri par longueur : mutation du relecteur (voir Synthèse), rouge dans les 3 solutions, seul échec, `100000` au lieu de `100001`. Fichiers restaurés, SHA-1 identiques. La sortie rouge de l'implémenteur est consignée (`iteration-05.md:1046-1058`).
  - Tri `Length` puis valeur dans les 3 repositories : `PatientRepository.cs:121-122`, `StaffRepository.cs:138-139`, `InvoiceRepository.cs:144-145`. `IgnoreQueryFilters`, le préfixe et le cas `Internal` sont conservés.
  - Affirmation erronée retirée :
    - commentaire du code (`PatientRepository.cs:115-117`, `StaffRepository.cs:132-134`, `InvoiceRepository.cs:138-140`) : « complétés par des zéros à 5 chiffres au minimum (6 chiffres ou plus au-delà de 99 999) : le tri se fait par longueur puis par valeur » ;
    - plan (`planning/iteration-05-remplacement-mediatr.md:274`) : « l'ordre lexicographique ne suit pas l'ordre numérique » ;
    - note (`iteration-05.md:1008`) : « l'ordre lexicographique seul étant donc faux ».
  - Traduction SQL : la note (`:1076`) consigne le passage WSL des 3 tests d'intégration de la Task 15 avec le nouveau tri ; non rejoué (voir en-tête).
- **REV-05-026** — Corrigé. Les 3 commentaires `//` des repositories sont en français (voir ci-dessus). `LogPropertyNames.cs:13` et `:16` : les 2 `<summary>` sont réécrits en français, conformément à la formulation proposée. La recherche de la vérification est vide ; le build ne donne aucun avertissement.
- **REV-05-027** — Corrigé.
  - `PatientDomainEventHandlersTests.cs:106` : `PatientUpdatedEventHandler`, `Email` et `PhoneNumber` nuls, champs obligatoires comparés.
  - `StaffDomainEventHandlersTests.cs:130` : `StaffUpdatedEventHandler`, `Department`, `Email` et `PhoneNumber` nuls, `Specialties` et `Schedule` vides.
  - Mutations : Patient (`Email ?? ""`) consignée par l'implémenteur (`iteration-05.md:1042`) ; Staff (`Department ?? ""`) rejouée par le relecteur, rouge, seul échec, puis restaurée.
  - Décomptes : Application 63 -> 64 (Patient), 46 -> 47 (Staff).
- **REV-05-028** — Corrigé.
  - « tâches 6 à 15 (la Task 15 ayant été ajoutée par D19) » au plan (`:329`) et dans la note (D16 `:32`, avancement `:61`, décision de sortie `:1144`) ; `grep -n "6 à 14"` vide sur le plan et la note.
  - « aucun commit » remplacé par le commit de chaque section : `:436` `e1021eb`, `:497` `51414ad`, `:556` `a2b4528`, `:615` `efa79bd`, `:681` `0d090c2`, `:739` `71b7137`, `:834` `bca0e4e`. La seule occurrence restante (`:964`, Task 14 Steps 3-4, documentation) est exacte : ces fichiers ne sont pas commités.
  - `InvoicesApiTests.cs:84-87` : « avant le correctif, la création échouait sur cet index unique », sans affirmation de statut, cohérent avec `iteration-05.md:1004`.

## Points verifies sans remarque

- **Périmètre des corrections** : seuls changent, depuis la revue 1, les fichiers cités par les 4 corrections. Aucun fichier de contrôleur, de handler, de `Program.cs`, du catalogue, de `.github` ni d'un autre service n'est touché. Les autres sections de la note (Task 15 `:985-1030`, mesures historiques 135 -> 139, etc.) sont laissées en l'état, à juste titre : ce sont des mesures datées.
- **Décomptes** : Patient 141, Staff 116, Billing 128, Shared 305, conformes au tableau de la note (`:1062-1067`) et aux décomptes finaux (`:1092-1102`). Total 1230 cohérent avec le plan (`:297`) et `docs/realisation/README.md:107`. Seul écart : `:1146` (REV-05-029).
- **Aucun test supprimé ni affaibli** : `git diff --stat` des tests ne montre que des ajouts (8 fichiers, +325/-0).
- **Langue et nommage** : commentaires et `<summary>` ajoutés en français ; messages d'erreur (`Error getting next ... number: unexpected number format`) en anglais ; noms `Given_When_Then` (forme `GivenX_WhenY_ThenZ` conforme à celle du fichier de tests existant).
- **Forme** : fins de ligne CRLF préservées (stats identiques avec et sans `--ignore-cr-at-eol`). Les copies de sauvegarde des mutations sont hors du dépôt (répertoire temporaire de session) ; `git status --short` est identique à l'état initial, en dehors du présent document.
