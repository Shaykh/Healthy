# Iteration 14 - Fin d'itération, retours de recette (commits `e40d630` à `da960f4`) - Revue 2

**Base** : `3552788` (exclu) ; périmètre : `git diff 3552788..HEAD`, soit 22 commits de `e40d630` à `da960f4` (18 au 21/12/2026) ; arbre de travail propre · **Relecteur** : sous-agent relecteur · **Verdict** : Corrections requises (aucun Bloquant, aucun Majeur, 5 Mineurs)

> Revue réalisée le 21/12/2026 sur la branche `iteration/14_annuaire`, en contexte vierge. Elle ne couvre que les correctifs et évolutions issus de la campagne de recette ; la [revue 1](iteration-14-fin-revue-1.md) a couvert tout ce qui précède (`65457a0..b84a7c6`) et ses constats ne sont pas repris.
>
> - **Références** :
>   - `CLAUDE.md` (charte, langue, tests, trafic en clair limité au Debug, fins de ligne, « Façon de travailler » n° 4 et 5) ;
>   - cahier `docs/realisation/recette/iteration-14.md` (CT, campagne, ANO-14-01 à 13), matrice `docs/realisation/recette/matrice-tracabilite.md`, note `docs/realisation/implementation-notes/iteration-14.md` ;
>   - `docs/api-reference/openapi.yaml` (`adminSearchProfessionals`, `CoverageCatalogImport`), `Healthy.Mobile/README.md`, `docs/RUNBOOKS.md` (« Jeu de données de recette »).
> - **Décisions de l'utilisateur, non remises en cause** (vérifiées comme appliquées) : recette mobile sur téléphone USB contre la pile Compose locale par `adb reverse` ; remise à zéro de la recette k3s et client `healthy-e2e` temporaire ; étape 1 de CT-14-014 déclarée non rejouable ; `importedBy` reste un identifiant ; panneau de recherche allégé en vue carte.
> - **Numérotation** : suite de la revue 1, `REV-14-011` et suivants.

## Synthese

**Les correctifs de recette sont fondés, ciblés et testés.** Chaque anomalie ANO-14-01 à ANO-14-13 a sa cause consignée, un correctif limité et un test (rouge puis vert selon la note). Aucun test n'est supprimé. Une seule assertion est élargie, avec une justification écrite (voir « Points vérifiés »).

Points sensibles contrôlés dans le code :

- **Trafic en clair** :
  - `localhost` n'est admis qu'en Debug, par le seul `network_security_config.xml` de `DebugOnly`, avec `includeSubdomains="false"` ;
  - `DevelopmentHost` n'est lu que dans des branches `#if DEBUG` (`HealthyApiOptions.cs:9-14`, `HealthyAuthOptions.cs:9-17`, `DirectoryOptions.cs:9-14`) ;
  - le symbole `HEALTHY_DEV_HOST_LOCALHOST` n'est défini qu'en Debug, et une valeur inconnue de `HealthyDevHost` fait échouer la compilation (`Healthy.Mobile.Core.csproj:111-117`) ;
  - le contrôle `aapt2` de l'APK Release (job `mobile`) est inchangé.
- **SearchPage** :
  - le panneau ne change plus de parent (`SearchPage.xaml:30-127`), ce qui supprime la cause d'ANO-14-12 ;
  - abonnements :
    - `SearchViewModel` est transitoire, comme `SearchPage` (`MauiProgram.cs:67,72`), et `Items` est une collection unique (`SearchViewModel.cs:73`). Réaffecter `ItemsSource` ne perd donc aucune mise à jour, et l'abonnement à `PropertyChanged` ne fuit pas ;
    - aucune boucle de mise en page : la hauteur de la ligne ne change pas la largeur de l'en-tête ;
  - valeurs non mesurées : `-1` et `0` neutralisés par `SearchMapLayout.PanelHeight` (tests `[InlineData(0|-1, …)]`), avec un repli 1/3 – 2/3.
- **Web** :
  - le chargement de Leaflet par l'export `default` est testé (`leaflet-loader.spec.ts`) ;
  - `floatLabel="always"` est posé sur les six `select matNativeControl` ;
  - bouton de la vue active : `[matButton]` « filled » ou « outlined », `aria-pressed` conservé ;
  - format du catalogue CMU : l'exemple est validé par `parseCatalogFile` (deux tests), et les règles affichées correspondent à `CoverageCatalogVersion.Import` (`:50-63` : 200 caractères, date non future, code unique, part de 0 à 1, UUID sans doublon) ;
  - styles : seulement des rôles `--hy-color-*` et `--hy-radius-*` (`coverage-catalog-page.component.scss:13-45`).
- **Jeu de recette** :
  - `SeedAccountResolver` interroge d'abord Staff par `adminSearchProfessionals` (tableau, correspondance exacte de l'e-mail recherchée après coup), puis s'arrête sans rien créer sur un état non rejouable ;
  - `SeedWait` attend l'état final complet et lève une `TimeoutException` explicite ; c'est au moins aussi strict que l'ancienne boucle, qui rendait la main à l'échéance avant un `ShouldBe` ;
  - le runbook est complété.
- **Traductions** :
  - `directory.search.map.label` (fr et en) ;
  - `coverageCatalog.format.*` : 10 clés, identiques en fr et en ;
  - `search.view.active` dans les deux `AppStrings*.resx`.
- **Langue** : commentaires XML et notes en français ; noms, messages d'exception et de test en anglais ; tests nommés `Given_When_Then`.

**Constats.** Cinq points mineurs, sans effet sur le verdict de la recette :

- une robustesse de la vue carte mobile (REV-14-011) ;
- des tests d'architecture qui lisent la source et prouvent peu (REV-14-012) ;
- une conversion des fins de ligne de deux fichiers de traduction (REV-14-013) ;
- une trace de recette en partie incohérente (REV-14-014) ;
- deux défauts de lisibilité (REV-14-015).

## Points

### REV-14-011 — Vue carte mobile : la hauteur du panneau n'est pas recalculée quand le bandeau de message apparaît

**Gravite** : Mineur
**Emplacement** :

- `Healthy.Mobile/src/Healthy.Mobile.Patient/Pages/SearchPage.xaml.cs:37-39` : seuls `SearchPanel.SizeChanged` et `Root.SizeChanged` déclenchent `ApplyRowHeights` ;
- `Healthy.Mobile/src/Healthy.Mobile.Patient/Pages/SearchPage.xaml.cs:74` : `Banner.Height` entre dans le calcul ;
- `Healthy.Mobile/src/Healthy.Mobile.Patient/Controls/StatusBanner.xaml.cs:39` : le bandeau est un `ContentView` toujours présent, dont seule la bordure interne change de visibilité.

**Reference** : ANO-14-13 (« la carte gardant au moins 240 unités », `SearchMapLayout.MinMapHeight`) ; CT-14-025.
**Constat** :

- En vue carte, la ligne du panneau reçoit une hauteur fixe calculée avec la hauteur du bandeau **au moment du calcul**.
- Quand un message d'erreur ou de succès s'affiche ensuite, le bandeau grandit. Ni la grille racine (taille de la page inchangée) ni le panneau ne changent de taille : `ApplyRowHeights` n'est pas rappelée.
- La carte (ligne `*`) absorbe seule la hauteur du message. Avec un panneau proche de son plafond (filtres ouverts), elle passe sous `MinMapHeight`, contrairement à la règle annoncée par ANO-14-13 et par le résumé de `SearchMapLayout`.
- Le recalcul n'a lieu qu'au prochain changement de taille du panneau.

**Correction attendue** :

1. Ajouter `Banner.SizeChanged += (_, _) => ApplyRowHeights();` dans le constructeur.
2. Compléter `SearchPageLayoutTests.Given_SearchPage_When_SwitchingViews_…` (ou un test dédié) avec `codeBehind.ShouldContain("Banner.SizeChanged")`.
3. Consigner le point dans la section ANO-14-13 de la note.

**Verification** :

- `dotnet test Healthy.Mobile/tests/Healthy.Mobile.ArchitectureTests` vert.
- Sur le téléphone : vue carte, filtres ouverts, provoquer un message du bandeau (par exemple une erreur de l'API). La carte garde au moins 240 unités, et le panneau défile s'il le faut.

**Decision** : A corriger

### REV-14-012 — Tests d'architecture de la recherche mobile : un résumé périmé et des assertions qui ne prouvent pas le comportement annoncé

**Gravite** : Mineur
**Emplacement** :

- `Healthy.Mobile/tests/Healthy.Mobile.ArchitectureTests/SearchPageLayoutTests.cs:8` : « en vue carte, il est déplacé au-dessus de la carte (code-behind), dans un hôte défilant » ;
- `Healthy.Mobile/tests/Healthy.Mobile.ArchitectureTests/SearchPageLayoutTests.cs:58-65` ;
- `Healthy.Mobile/tests/Healthy.Mobile.ArchitectureTests/MapHostingTests.cs:35` ;
- `Healthy.Mobile/tests/Healthy.Mobile.ArchitectureTests/QueryPropertyTests.cs:14`.

**Reference** : `CLAUDE.md`, « Conventions » (tests) et « Façon de travailler » n° 5 ; ANO-14-10, ANO-14-11, ANO-14-12, ANO-14-13 ; REV-14-008 (même nature, côté Directory).
**Constat** :

- **Résumé de classe** : il décrit le comportement d'ANO-14-08 qu'ANO-14-12 a retiré, et contredit le test `…_TheSearchPanelNeverChangesParent` de la même classe.
- **Test `Given_SearchPage_When_SwitchingViews_Then_TheActiveViewButtonIsMarkedAndThePanelIsSizedWithoutScrolling`** : il ne vérifie que la présence de trois sous-chaînes (`ListViewButton.Style =`, `MapViewButton.Style =`, `SearchMapLayout.PanelHeight(`). Il passerait avec les styles inversés (bouton de la carte rempli en vue liste) ou avec un panneau qui défile. Son nom promet plus que ce qu'il prouve.
- **`MapHostingTests`** : il cherche `.UseSkiaSharp()` dans le texte de `MauiProgram.cs`. Un appel mis en commentaire satisfait la règle.
- **`QueryPropertyTests`** : il ne reconnaît que la forme `nameof(...)`. `[QueryProperty("Id", "id")]` échappe à la règle.
- Ces limites tiennent à l'impossibilité de charger les projets MAUI dans un projet `net10.0`, ce que la note dit. Mais elles ne sont pas signalées, et la décision « vue active » n'est pas testée.

**Correction attendue** :

1. Corriger le résumé de `SearchPageLayoutTests` : le panneau reste l'en-tête dans les deux vues (ANO-14-12), avec des hauteurs de ligne réglées par le code-behind.
2. Déplacer la décision de style dans Core et la tester : par exemple `SearchViewButtons.IsPrimary(bool showMap, SearchViewKind kind)` ou équivalent, appelé par `ApplyViewMode`, avec un test `Given_MapView_When_StylingTheViewButtons_Then_OnlyTheMapButtonIsPrimary` (et l'inverse). Sinon, renommer le test pour dire ce qu'il prouve (« le code-behind règle les styles et la hauteur »).
3. `MapHostingTests` : ignorer les lignes commentées (`//`) avant la recherche. `QueryPropertyTests` : accepter aussi une chaîne littérale (`\[QueryProperty\((?:nameof\((?<name>\w+)\)|"(?<name>\w+)")`).

**Verification** :

- `dotnet test Healthy.Mobile/tests/Healthy.Mobile.ArchitectureTests` et `dotnet test Healthy.Mobile/tests/Healthy.Mobile.Core.Tests` verts.
- Contrôle négatif consigné dans la note : avec `// .UseSkiaSharp()`, ou avec `[QueryProperty("Id", "id")]` sur une page, la règle concernée échoue.

**Decision** : A corriger

### REV-14-013 — Fichiers de traduction du web patient convertis de CRLF en LF

**Gravite** : Mineur
**Emplacement** :

- `Healthy.Web/projects/patient-web/public/i18n/fr.json` (commit `8d532ba`) ;
- `Healthy.Web/projects/patient-web/public/i18n/en.json` (commit `8d532ba`).

**Reference** : `CLAUDE.md`, « Particularités » : « Préserver les **fins de ligne** et l'encodage des fichiers modifiés par script ».
**Constat** :

- `git diff 3552788..HEAD --stat` compte 865 lignes modifiées par fichier, pour une seule clé ajoutée (`directory.search.map.label`) : `git diff -w --ignore-cr-at-eol` ne montre qu'une ligne par fichier.
- Chaque fichier passe de 432 CR à 0 dans l'index ; `git ls-files --eol` donne `i/lf w/lf`, contre `i/crlf` pour les fichiers voisins du back-office et de `shared/i18n`.
- Aucune règle `.gitattributes` ne couvre ces fichiers.
- Conséquence : le `git blame` de tout le fichier est attribué au correctif d'ANO-14-01, et le diff de la PR est bruité.

**Correction attendue** : rétablir les fins de ligne CRLF des deux fichiers, sans autre modification. Sinon, décider d'une normalisation par `.gitattributes` pour tous les fichiers de traduction, et la consigner dans la note.
**Verification** :

- `git diff 3552788..HEAD --stat -- Healthy.Web/projects/patient-web/public/i18n/` affiche `1 insertion(+)` par fichier ;
- `git ls-files --eol Healthy.Web/projects/patient-web/public/i18n/` affiche `i/crlf` ;
- `npx ng test patient-web --watch=false` vert.

**Decision** : A corriger

### REV-14-014 — Trace de la recette : statut, versions testées et matrice en partie incohérents

**Gravite** : Mineur
**Emplacement** :

- `docs/realisation/recette/iteration-14.md:5` : « Statut de la campagne : **en préparation** (Task 2, point d'arrêt 1, 17/12/2026) » ;
- `docs/realisation/recette/iteration-14.md:230-232` : CT-14-025 (web) « Version testée `1f86e02` », avec ANO-14-06 corrigée ; CT-14-022 et CT-14-020 « idem » ;
- `docs/realisation/recette/iteration-14.md:233-239` : volets mobiles sans commit (« Pile Compose locale, application Patient Debug… ») ;
- `docs/realisation/recette/matrice-tracabilite.md:151-153` : US-020 c1, c2 et c3 « volet manuel À jouer en recette » ;
- `docs/realisation/implementation-notes/iteration-14.md:605` : « Suite à donner : test de non-régression sur le libellé du bouton […] Non rejoué en recette à la date de la note » ;
- `docs/realisation/README.md:240` : « recette […] après la fusion » ;
- `CLAUDE.md:74` : « trafic en clair vers `10.0.2.2` en **Debug seulement** », sans `localhost` (ANO-14-07).

**Reference** : `CLAUDE.md`, « Façon de travailler » n° 4 ; D16 et D17 (cahier et matrice) ; prérequis 1 du cahier (« reporter le commit dans le tableau Campagne ») ; REV-14-010 (même nature, revue 1).
**Constat** :

- **Statut du cahier** : la campagne est presque entièrement jouée (tous les cas manuels sont OK, sauf CT-14-024, après la fusion), mais l'en-tête la dit « en préparation ».
- **Version de CT-14-025 (web)** : le correctif d'ANO-14-06 est le commit `8cf2b65` (21/12, 13:58), **postérieur** à `1f86e02` (12:17). La version testée inscrite ne peut pas contenir le correctif constaté. Il en va de même pour les lignes « idem » qui suivent.
- **Volets mobiles** : ils ne citent aucun commit, alors que sept correctifs (`a883939` à `28fc63e`) ont été livrés pendant la séance. Le résultat final de CT-14-025 (ANO-14-13) porte sur `28fc63e`.
- **Matrice** : US-020 c1 à c3 restent « À jouer », alors que CT-14-001 à 003 sont OK depuis le 18/12 (cahier, lignes 58-60 et 217-219).
- **Note** : la « suite à donner » d'ANO-14-01 est faite. Le test `Given_TheMapViewIsOffered_When_Rendered_Then_TheButtonShowsItsTranslatedLabelNotItsKey` existe, et le cas a été rejoué le 18/12.
- **Statut global et `CLAUDE.md`** : ils ne reflètent ni la recette jouée avant la fusion ni l'hôte `localhost` admis en Debug. `Healthy.Mobile/README.md` est à jour sur ce point.

**Correction attendue** :

1. Mettre à jour l'en-tête du cahier : campagne jouée les 18 et 21/12/2026, CT-14-023 et CT-14-024 après la fusion.
2. Corriger les versions testées : `8cf2b65` (ou le commit réellement déployé) pour CT-14-025, CT-14-022 et CT-14-020 côté web ; le dernier commit de la séance (`28fc63e`) pour les volets mobiles, ou le commit de chaque rejeu.
3. Matrice, lignes 151-153 : « volet manuel OK (web, 18/12/2026) ».
4. Note, ligne 605 : marquer la suite comme faite (nom du test, rejeu du 18/12). Garder la recherche d'autres clés à double usage si elle reste à faire.
5. `docs/realisation/README.md:240` : recette jouée sauf CT-14-023 et CT-14-024. `CLAUDE.md:74` : « vers `10.0.2.2` (émulateur) et `localhost` (téléphone USB, `adb reverse`) en **Debug seulement** ».

**Verification** :

- `grep -n "en préparation" docs/realisation/recette/iteration-14.md` est vide ;
- `grep -n "1f86e02" docs/realisation/recette/iteration-14.md` ne cite plus CT-14-025 ;
- `grep -n "US-020 c[123]" docs/realisation/recette/matrice-tracabilite.md | grep "À jouer"` est vide ;
- `grep -n "localhost" CLAUDE.md` renvoie la ligne du trafic en clair.

**Decision** : A corriger

### REV-14-015 — Lisibilité : espace manquant et indentation de l'en-tête de la liste

**Gravite** : Mineur
**Emplacement** :

- `Healthy.Web/projects/backoffice/src/app/features/coverage-catalog/coverage-catalog-file.ts:26` : `const isRecord =(value: unknown)` ;
- `Healthy.Mobile/src/Healthy.Mobile.Patient/Pages/SearchPage.xaml:30-127` : le contenu de `<CollectionView.Header>` n'est pas indenté (`<VerticalStackLayout x:Name="SearchPanel">` au même niveau que la balise parente).

**Reference** : `CLAUDE.md`, « Conventions » ; `.editorconfig` de `Healthy.Web` (indentation de 2).
**Constat** :

- Une espace a été supprimée par mégarde lors de l'ajout de `CATALOG_FILE_EXAMPLE`. Ni `ng lint` ni `dotnet format` ne la détectent, puisqu'il n'y a pas de Prettier et que le XAML n'est pas formaté.
- Dans `SearchPage.xaml`, l'en-tête de près de 100 lignes est difficile à délimiter à la lecture.

**Correction attendue** :

1. `const isRecord = (value: unknown)…`.
2. Réindenter d'un niveau les lignes 31 à 126 de `SearchPage.xaml`, sans autre changement.

**Verification** :

- `git diff -w` sur `SearchPage.xaml` est vide hors de cette réindentation ;
- `npx ng lint` vert ;
- `dotnet test Healthy.Mobile/tests/Healthy.Mobile.ArchitectureTests` vert.

**Decision** : A corriger

## Points verifies sans remarque

- **Tests existants** : aucun fichier supprimé, aucun test retiré.
  - Seule modification d'assertion : `MobileArchitectureTests.Given_PatientProject_When_Read_Then_NetworkSecurityConfigIsADebugOnlyResourceLimitedToTheDevelopmentHosts` (renommé). Les domaines attendus passent de `["10.0.2.2"]` à `["10.0.2.2", "localhost"]`, liste fermée, et une assertion `includeSubdomains="false"` est ajoutée. L'élargissement est justifié dans la note (`iteration-14.md:649`) ; la règle Release (`aapt2`) est intacte.
  - `RecetteSeedTests` : mêmes assertions finales, attente plus stricte (`TimeoutException` au lieu d'un retour à l'échéance).
- **ANO-14-10** : `ProfileId` sur les deux fiches, clé de navigation `id` inchangée (`OpenAsync`, `SearchPage.xaml.cs:193-194`).
- **ANO-14-11** : `.UseSkiaSharp()` est appelé avant `UseHealthyDesignSystem()` (`MauiProgram.cs:27`).
- **ANO-14-09** : `ButtonRowLayoutTests` parcourt tout le XAML mobile (hors `bin` et `obj`) ; quatre rangées converties.
- **ANO-14-13** :
  - les éléments masqués en vue carte (titre, interrupteur « données réduites », bouton « Couverture CMU ») sont sans perte fonctionnelle : la carte n'existe pas en mode « données réduites » (`MapAllowed`), et ces éléments restent accessibles en vue liste ;
  - le style nul rétablit le style implicite des boutons (rôles de la charte), et l'indication sémantique « Vue affichée » est traduite (fr, en).
- **ANO-14-03** : `leafletFrom` vérifie `typeof module.default?.map === 'function'` avant de retenir l'export `default` ; il retombe sur le module en développement et en test.
- **ANO-14-04** : la hauteur fixe de 16rem est retirée ; le commentaire en français explique pourquoi.
- **ANO-14-05** :
  - panneau `details` natif (clavier) ;
  - textes traduits fr et en ;
  - le test vérifie l'absence de clé brute (`not.toContain('coverageCatalog.format')`) ;
  - fichier `catalogue-cmu-invalide.json` fictif, en LF.
- **Fichiers nouveaux** : 14 sur 14 en LF dans l'index.
- **Données** : toutes les données de recette citées (noms, numéros `+225 07 00 00 00 0x`, UUID d'exemple) sont fictives ; aucun secret ajouté (secrets de développement déjà présents, lus par `Setting(...)`).

**Commandes exécutées par le relecteur** (21/12/2026, poste Windows) :

| Commande | Résultat |
| --- | --- |
| `dotnet test Healthy.Mobile/tests/Healthy.Mobile.Core.Tests` | 345 réussis sur 345 |
| `dotnet test Healthy.Mobile/tests/Healthy.Mobile.ArchitectureTests` | 31 réussis sur 31 |
| `dotnet format Healthy.Mobile/Healthy.Mobile.slnx --verify-no-changes` | Sortie 0 (avertissements de chargement de l'espace de travail seulement) |
| `npx ng test shared --watch=false` | 294 sur 294 (36 fichiers) |
| `npx ng test patient-web --watch=false` | 347 sur 347 (35 fichiers) |
| `npx ng test backoffice --watch=false` | 353 sur 353 (31 fichiers) |
| `npx ng lint` | « All files pass linting » (4 projets), sortie 0 |

**Non vérifié par le relecteur** :

- tests `SeedWaitTests` et `SeedAccountResolverTests` de `Healthy.E2E` : non exécutés, pour ne pas lancer par mégarde les E2E de la Gateway contre une pile (incident consigné dans la note, `iteration-14.md:564`) ;
- validation réelle du jeu de données sur pile neuve, puis en 2e et 3e passe : reportée par la note (`iteration-14.md:566`) ;
- compilation Android Debug avec `-p:HealthyDevHost=localhost` et contrôle `aapt2` de l'APK Release ;
- comportement à l'exécution sur l'appareil : constaté par l'utilisateur (CT-14-025, ANO-14-13), notamment la conservation du focus de la saisie dans l'en-tête d'une `CollectionView` quand la source change ;
- passes d'intégration et E2E (Docker, WSL).
