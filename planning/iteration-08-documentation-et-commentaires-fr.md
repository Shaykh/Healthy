# Iteration 08 - Documentation et commentaires XML en français

**Goal:** Toute la documentation Markdown et tous les commentaires de documentation XML (`///`) sont en français, et la documentation décrit l'état réel de la solution après les itérations 00 à 07 et les correctifs qu'elle a reportés.
**Architecture:** Un lot de correctifs en tête (reports de l'itération 07 et affichage des `///` dans Swagger, D11 et D12), avec tests rouges d'abord. Ensuite, les lots de traduction ne changent aucun comportement : seuls les documents, les commentaires `///` et la configuration de la documentation XML changent. La documentation XML de la bibliothèque partagée est contrôlée à la compilation (CS1591), les paramètres partiellement documentés partout (CS1573).
**Tech Stack:** Markdown, Mermaid, C# (`///`), MSBuild, Swashbuckle, Angular 22, `@jsverse/transloco`, Vitest.
**Reference executable:**

- les 14 fichiers Markdown du § 8.1 de `docs/PLAN_DE_TRAVAIL.md`, plus le README à créer pour Notification ;
- **3 803 lignes `///` dans 486 fichiers `.cs`** hors migrations (mesure du 30/11/2026 ; 1 930 lignes et 361 fichiers au 19/11/2026), dont 1 538 dans `tests/` ; environ 890 lignes contiennent déjà des marqueurs français (estimation) ;
- **172 avertissements CS1591** dans `Healthy.Shared` si la règle est réactivée, **25 CS1573** dans le code de production (mesures du 30/11/2026) ;
- sources de vérité : code, `docs/events/catalogue-evenements.md`, `docs/SECURITE.md`, `docs/CHAINE_CI_CD.md`, ADR `0001` et `0002`, notes de réalisation 00 à 07.

Mesure par solution (30/11/2026, lignes `///`, dont tests) :

| Solution | Lignes | Fichiers | Dont tests |
| --- | ---: | ---: | ---: |
| Healthy.Shared | 1 824 | 153 | 756 |
| Healthy.Appointment | 448 | 75 | 117 |
| Healthy.Billing | 357 | 58 | 158 |
| Healthy.Patient | 294 | 55 | 98 |
| Healthy.Staff | 261 | 49 | 71 |
| Healthy.Notification | 211 | 41 | 108 |
| Healthy.MedicalRecords | 157 | 20 | 114 |
| Healthy.Inventory | 118 | 19 | 57 |
| Healthy.Gateway | 88 | 11 | 14 |
| Healthy.E2E | 45 | 5 | 45 |

## Analyse des itérations précédentes

Les itérations 01 à 07 ont modifié la messagerie, l'idempotence, l'authentification, le pipeline CQRS, les tests, la CI et les conteneurs, ainsi que le front.

- Les documents créés pendant ces itérations (catalogue, sécurité, chaîne CI/CD, ADR, notes, `CLAUDE.md`, `.claude/agents/`, `.github/audit-exceptions.md`) sont déjà en français.
- Depuis l'itération 00, `CLAUDE.md` impose le français pour les commentaires XML nouveaux ou modifiés : une part des `///` est déjà en français.
- **Documentation XML (itération 06)** : `Directory.Build.props` **racine** active `GenerateDocumentationFile` pour tous les projets de production avec `NoWarn CS1591;CS1573` ; les projets `*Tests` et `*.Testing` ne génèrent pas de documentation. Il n'existe pas de `Healthy.Shared/Directory.Build.props` : en créer un masquerait le props racine (MSBuild n'importe que le plus proche). CS1591 est donc réactivé par une condition dans le props racine.
- **CS1573** (paramètres partiellement documentés) : 25 occurrences (contrôleur Appointment 12, `Appointment.CreateAsync` 5, `Invoice.Create` 8) ; la note de l'itération 06 et le commentaire du props racine annoncent leur correction « avec la documentation XML à l'itération 08 » (D13).
- **Swagger** : `AddSwaggerGen` (`Healthy.Shared.Web/ApiDefaults/ApiDefaultsExtensions.cs`) n'appelle pas `IncludeXmlComments` : les `///` n'apparaissent pas aujourd'hui dans Swagger, contrairement à l'intention du § 8.2 du plan de travail. La Gateway (`Healthy.Gateway/Extensions/SwaggerExtensions.cs`) relaie les documents OpenAPI des services : elle en bénéficiera sans modification (D12).
- **README racine** (532 lignes, majoritairement en anglais) : pipeline à décorateurs déjà décrit en anglais (itération 05, 8.3.3 partiel) ; mode « auth désactivée » revalidé sur le fond (itération 03, 8.3.7) ; badges et « Démarrage rapide avec la pile complète » déjà en français (itération 06). Restent faux : lignes 35, 178 et 185 (Angular 19, PrimeNG 19, PrimeIcons, `@primeuix/themes`, `@ngneat/transloco`).
- **`Healthy.Dashboard/README.md`** : PrimeNG, `@primeuix/themes`, PrimeIcons, `@ngneat/transloco`, commandes de test Karma (lignes 20-21, 54-58, 102). **`docs/FRONTEND_ARCHITECTURE.md`** : document de proposition générique (React, Vue ou Angular), cite PrimeNG (ligne 32) et ne décrit pas le Dashboard réel (REV-07-015, D14).
- **`docs/RUNBOOKS.md`** (224 lignes) est mixte : sections en français ajoutées par les itérations 01 à 06 (idempotence, `RetryDelays`, bail de l'outbox, pile complète, migrations) ; sections encore en anglais : RabbitMQ, DLQ, Outbox processor, Database migrations, Gateway.
- **`docs/RISKS_AND_IMPROVEMENTS.md`** : registre en anglais, plusieurs lignes « *(Addressed)* » ; ne reflète pas les chantiers 1 à 9.
- **Reports de l'itération 07** (note `iteration-07.md`, « Reporté à l'itération 08 ») : AN-07-01 (`httpErrorDetail` n'affiche pas les erreurs de validation), AN-07-02 (URL relative commençant par `http` prise pour absolue), AN-07-03 (messages d'erreur en anglais non traduits), REV-07-018 (erreur RxJS non gérée du pipe `transloco` quand toutes les langues échouent), correctif de code d'AN-07-09 (`Authentication:Audience` absent des `appsettings.json` des API : tout jeton rejeté hors pile Docker complète), test de connexion PKCE en navigateur (AN-07-08), documentation 8.3.8. Traités par la Task 2 (D11), sauf le test PKCE (backlog).
- **Statuts** : itération 06 fusionnée (PR #9) mais **non close** (validations D16 sur GitHub) ; itérations 03 (CT-03-006) et 04 en 🟡 ; tableau de bord de `PLAN_DE_TRAVAIL.md` non à jour pour les chantiers 2, 3, 5, 6 et 7 (D15).
- **Volume** : le nombre de lignes `///` a doublé depuis le 19/11/2026 (tests ajoutés par les itérations 01 à 06) ; `Healthy.Shared` représente près de la moitié du volume, d'où un point d'arrêt dédié.

## Objectif

Réaliser 8.1, 8.2 et 8.3 ; solder les reports de l'itération 07 (sauf le test PKCE en navigateur) et la configuration de la documentation XML annoncée par l'itération 06 (CS1591 pour Shared, CS1573, Swagger).

## Périmètre

**Inclus :**

- les correctifs AN-07-01, AN-07-02, AN-07-03, REV-07-018 et AN-07-09 (D11) ; `IncludeXmlComments` (D12) ;
- les 14 fichiers Markdown du § 8.1, plus le README manquant de Notification ;
- les corrections 8.3.1 à 8.3.8 (8.3.8 étendu à Angular Material, Material Symbols, ADR 0002, Vitest, zoneless et OnPush, REV-07-015) ;
- les `///` de `src/` et `tests/` de toutes les solutions .NET ;
- CS1591 pour `Healthy.Shared` (D7) ; CS1573 partout (D13).

**Exclus :**

- test de connexion PKCE en navigateur (AN-07-08) : inscrit au backlog du plan de travail (D11) ;
- commentaires `//` ordinaires (traduits seulement s'ils sont touchés par ailleurs) ;
- messages de log et d'exception, messages d'erreur et de validation renvoyés par les API (D8) ;
- migrations EF générées ;
- fichiers déjà en français (`planning/`, `docs/realisation/`, documents créés depuis l'itération 00 : voir l'analyse) ;
- `CHANGELOG.md` (généré par git-cliff à partir des messages de commit, en anglais par convention) ;
- code et commentaires de `Healthy.Tools/Anomysation` (Python) et du Dashboard (TypeScript) : seul leur README est traité, hors code modifié par la Task 2.

### Choix de cadrage

| ID | Décision | Justification |
| --- | --- | --- |
| D1 | Glossaire de traduction fixé avant tout (`docs/realisation/glossaire-traduction.md`) : termes gardés en anglais (outbox, DLQ, circuit breaker, health check, rate limiting, claim, gateway, handler, payload, routing key…) et termes traduits | Cohérence entre Markdown et code, et entre contributeurs |
| D2 | **Noms de fichiers inchangés** (`README.md`, `RUNBOOKS.md`, `FRONTEND_ARCHITECTURE.md`…) | Pas de liens cassés |
| D3 | Code, clés de configuration, routes, commandes, noms de files et d'événements jamais traduits ; balises XML et références conservées (`<see cref>`, `<paramref>`, `<typeparam>`, `<inheritdoc/>`) | Exactitude, pas de référence cassée |
| D4 | Markdown : chaque affirmation technique est **revérifiée contre le code** ; une affirmation non vérifiable est retirée ou marquée « à confirmer » | 8.3 : la doc actuelle contient des erreurs |
| D5 | `RISKS_AND_IMPROVEMENTS.md` est réécrit en registre des risques **restants**, avec un renvoi vers `PLAN_DE_TRAVAIL.md` ; les lignes « *(Addressed)* » sont retirées | Il affirme aujourd'hui qu'aucun risque ne reste |
| D6 | XML : traduction des balises `<summary>`, `<remarks>`, `<param>`, `<returns>`, `<exception>`, en reformulant si l'anglais est imprécis | Qualité, pas seulement traduction |
| D7 | CS1591 réactivé pour les projets `Healthy.Shared.*` de production uniquement, par une condition sur `$(MSBuildProjectName)` dans le `Directory.Build.props` racine (pas de props dans `Healthy.Shared/`, qui masquerait le props racine) | API publique partagée ; documenter chaque membre public des services serait du bruit |
| D8 | Messages de log et d'exception, et messages d'erreur et de validation renvoyés par les API, **non traduits** | Stabilité des alertes, des recherches de logs et du contrat des API ; la traduction pour l'utilisateur relève du Dashboard (D11) |
| D9 | Correctifs d'abord, puis Markdown, puis XML solution par solution ; un commit par lot | La documentation décrit l'état corrigé ; revue lisible, retour arrière ciblé |
| D10 | Les occurrences anglaises légitimes signalées par le script de contrôle (termes du glossaire, citations de code, noms propres) sont justifiées dans `docs/realisation/scripts/controle-anglais.exceptions.txt` (motif et raison) ; le script reste un outil local, non branché en CI | Le critère « aucune occurrence non justifiée » doit être vérifiable ; une heuristique lexicale en CI produirait des faux positifs bloquants |
| D11 | Reports de l'itération 07 traités dans un **lot dédié en tête** (Task 2), test rouge d'abord : AN-07-09, AN-07-01, AN-07-02, AN-07-03, REV-07-018. Le test de connexion PKCE en navigateur (introduction d'un outil comme Playwright) est inscrit au backlog de `PLAN_DE_TRAVAIL.md` | Décision de l'utilisateur (30/11/2026, O1) ; la documentation (8.3.7, 8.3.8) décrit l'état corrigé ; un nouvel outil de test dépasse le cadre de l'itération |
| D12 | `IncludeXmlComments` ajouté dans `AddSharedApiDefaults` (fichiers XML des assemblies `Healthy.*` présents à côté de l'exécutable) ; écart au « diff limité aux `///` » consigné, limité à la Task 2 | Décision de l'utilisateur (30/11/2026, O2) ; intention du § 8.2 du plan de travail |
| D13 | CS1573 : les 25 paramètres manquants sont documentés (Tasks 10 et 13) et `CS1573` est retiré du `NoWarn` du props racine à la clôture (Task 15) | Engagement de l'itération 06 (note, commentaire du props racine) |
| D14 | `docs/FRONTEND_ARCHITECTURE.md` est **réécrit** pour décrire l'architecture réelle du Dashboard (Angular 22, Angular Material + CDK, `@jsverse/transloco`, Vitest, zoneless, OnPush, `keycloak-js` PKCE, intercepteurs, structure `core/` et `features/`), avec renvoi vers l'ADR 0002 ; les pistes génériques (React, Vue) sont retirées | Décision de l'utilisateur (30/11/2026, O4) ; REV-07-015 |
| D15 | Bilan final : l'utilisateur fournit les constats manquants (validations D16 de l'itération 06 sur GitHub, CT-03-006, CI de l'itération 04) au point d'arrêt 1 ; l'itération 08 consolide les statuts des chantiers 1 à 9 avant le bilan | Décision de l'utilisateur (30/11/2026, O5) |
| D16 | Montage du volume PostgreSQL corrigé pour les images 18+ (bump Dependabot `f39ba91`), vérifié sous WSL ; procédure de recréation du volume local dans le runbook | Décision de l'utilisateur (30/11/2026) : `docker compose up -d` échouait sur un volume neuf |

## Livrables

| Livrable | Chemin cible | Résultat attendu |
| --- | --- | --- |
| Correctifs reportés | `Healthy.Shared/src/Healthy.Shared.Infrastructure/Authentication/`, `appsettings.json` des API, `Healthy.Shared/src/Healthy.Shared.Web/ApiDefaults/`, `Healthy.Dashboard/src/app/core/` et `public/i18n/` | D11, D12 ; tests rouges puis verts |
| Cahier de recette | `docs/realisation/recette/iteration-08.md` | CT-08-001 à 005 (Task 2) |
| Glossaire | `docs/realisation/glossaire-traduction.md` | D1 |
| Script de contrôle | `docs/realisation/scripts/controle-anglais.ps1` et `controle-anglais.exceptions.txt` | Liste les marqueurs anglais résiduels (Markdown hors blocs et extraits de code, `///` hors attributs), moins les exceptions justifiées (D10) |
| Markdown traduit et à jour | 14 fichiers + `Healthy.Notification/README.md` | Français, exacts |
| Commentaires XML traduits | `Healthy.*/src/**/*.cs`, `Healthy.*/tests/**/*.cs` | Français |
| Contrôle de la documentation XML | `Directory.Build.props` (racine) | CS1591 actif pour `Healthy.Shared.*`, CS1573 actif partout ; 0 avertissement |

## Tâches principales

### Task 1: Initialiser la trace, le glossaire et l'outillage

- [x] **Step 1:** Note `iteration-08.md` et section dans `docs/realisation/README.md`.
- [x] **Step 2:** Glossaire (D1), validé par l'utilisateur (**point d'arrêt**).
- [x] **Step 3:** Mesure des `///` par solution, à consigner dans la note (référence : tableau ci-dessus) :

  ```powershell
  git ls-files "*.cs" | ? { $_ -notmatch "Migrations" } | % { $n = (Select-String -Path $_ -Pattern "^\s*///").Count; if ($n) { [pscustomobject]@{ S = ($_ -split '/')[0]; N = $n } } } | Group-Object S | % { "$($_.Name) : $(($_.Group | Measure-Object N -Sum).Sum)" }
  ```

  Et le nombre de CS1591 de Shared (attendu : 172 au 30/11/2026) :

  ```powershell
  dotnet build Healthy.Shared/Healthy.Shared.slnx --no-incremental -p:NoWarn=CS1573 2>&1 | Select-String "warning CS1591" | % Line | Sort-Object -Unique | Measure-Object
  ```

- [x] **Step 3 bis:** Script de contrôle : paramètre de chemin (solution ou fichier) ; marqueurs anglais fréquents (`the`, `and`, `should`, `which`, `Gets`, `Returns`, `Represents`, `Adds`, `Creates`, `when`, `of`) ; hors blocs de code et extraits `` `…` `` en Markdown, hors attributs `cref` / `name` en XML ; exceptions lues dans `controle-anglais.exceptions.txt` (D10) ; sortie `fichier:ligne`, code de sortie non nul s'il reste une occurrence. Essai sur un fichier déjà en français (attendu : vide) et sur un fichier en anglais (attendu : non vide).
- [x] **Step 4:** Constats demandés à l'utilisateur (D15) : validations D16 de l'itération 06 (images GHCR, attestation, pré-version), CT-03-006, CI de l'itération 04 ; réponses consignées dans la note.

### Task 2: Correctifs reportés de l'itération 07 et Swagger (D11, D12)

**Files:** Modify `Healthy.Shared/src/Healthy.Shared.Infrastructure/Authentication/AuthenticationServiceExtensions.cs`, `Healthy.*/src/Healthy.*.Api/appsettings.json`, `Healthy.Shared/src/Healthy.Shared.Web/ApiDefaults/ApiDefaultsExtensions.cs`, `Healthy.Dashboard/src/app/core/` (`http-error.util.ts`, `gatewayBaseUrlInterceptor`, configuration Transloco), `Healthy.Dashboard/public/i18n/{fr,en}.json`, `docs/realisation/recette/environnement-recette-locale.md` ; Create `docs/realisation/recette/iteration-08.md`

Chaque correctif commence par un test rouge (règle 5 de `CLAUDE.md`).

- [x] **Step 1: AN-07-09.** `AddKeycloakJwtAuthentication` fait échouer le démarrage quand `Authority` est renseigné sans `Audience` (message d'exception en anglais) ; chaque API déclare `Authentication:Audience` = `healthy-api` dans son `appsettings.json`, comme la Gateway. Retirer `$env:Authentication__Audience` des prérequis de recette devenus inutiles ; mettre à jour `docs/SECURITE.md` si la règle y figure.
- [x] **Step 2: D12.** `IncludeXmlComments` dans `AddSharedApiDefaults` ; test : le document `/swagger/v1/swagger.json` d'une API (environnement Development) contient le `summary` d'une action.
- [x] **Step 3: AN-07-01.** `httpErrorDetail` restitue les messages des champs d'un ProblemDetails de validation (`errors`) ; le test qui fige le comportement actuel (`Given_ProblemJsonWithValidationErrors_…_ReturnsTitleNotFieldMessages`) est remplacé par le comportement attendu, avec justification dans la note.
- [x] **Step 4: AN-07-02.** `gatewayBaseUrlInterceptor` ne considère comme absolue qu'une URL `http://` ou `https://` (test rouge avec `httpfoo/bar`).
- [x] **Step 5: AN-07-03.** Les messages produits par `http-error.util.ts` passent par Transloco (clés FR et EN), choisis selon le statut HTTP ; le `detail` et les messages de champ renvoyés par l'API restent dans leur langue (D8) et sont affichés en complément.
- [x] **Step 6: REV-07-018.** Vérifier si `@jsverse/transloco` 8 gère l'erreur dans son pipe ; sinon, `missingHandler` ou stratégie de repli, avec un test au niveau de l'application quand toutes les langues échouent ; la neutralisation de `config.onUnhandledError` dans `app-breadcrumb.component.spec.ts` est retirée si elle devient inutile.
- [x] **Step 7:** Backlog : ligne « test de connexion PKCE en navigateur (AN-07-08) » ajoutée au chantier 5.C de `docs/PLAN_DE_TRAVAIL.md`.
- [x] **Step 8:** Cahier de recette `iteration-08.md` : CT-08-001 (connexion au Dashboard et liste des patients sans variable d'audience), CT-08-002 (démarrage refusé avec `Authority` sans `Audience`), CT-08-003 (erreur de validation lisible), CT-08-004 (message d'erreur traduit en français et en anglais, par exemple membre du personnel introuvable), CT-08-005 (descriptions Swagger en français, joué à la Task 15).
- [x] **Step 9: Vérifier** :

  ```powershell
  dotnet test Healthy.Shared/Healthy.Shared.slnx --filter "Category!=Integration"
  dotnet test Healthy.<Service>/Healthy.<Service>.slnx --filter "Category!=Integration"   # chaque API dont l'appsettings.json change
  dotnet format Healthy.Shared/Healthy.Shared.slnx --verify-no-changes
  cd Healthy.Dashboard; npx ng test --watch=false --coverage; npx ng lint
  ```

  Expected: tous verts ; seuils de couverture du Dashboard (`angular.json`) respectés, jamais abaissés ; tests d'intégration des API (WSL) verts au point d'arrêt.

### Task 3: README racine (8.1, 8.3)

**Files:** Modify `README.md`

- [x] **Step 1:** Traduire en corrigeant :
  - **8.3.1** : événements consommés ; renvoyer au catalogue au lieu de dupliquer ;
  - **8.3.2** : garanties de livraison et d'idempotence (itérations 01-02) ;
  - **8.3.3** : pipeline à décorateurs (itération 05 ; texte anglais déjà corrigé, à traduire et vérifier) ;
  - **8.3.4** : section Tests, avec les 4 familles (unitaires, architecture, intégration, E2E) et leurs commandes (`CLAUDE.md`), Docker sous WSL pour l'intégration ;
  - **8.3.7** : authentification, mode Development, `Authentication:Audience` obligatoire avec `Authority` (Task 2), renvoi vers `docs/SECURITE.md` ;
  - **8.3.8** : lignes 35, 178 et 185 : Angular 22, Angular Material + CDK, Material Symbols, `@jsverse/transloco`, Vitest, Node 24, renvoi vers l'ADR 0002 ;
  - Swagger : descriptions issues des commentaires XML (D12) ;
  - démarrage avec le compose « full » et la CI (itération 06), renvoi vers `docs/CHAINE_CI_CD.md`.
- [x] **Step 2:** Liens internes (`git grep -n "](" -- README.md`) : chaque cible relative existe.

### Task 4: Documents `docs/`

**Files:** Modify `docs/RUNBOOKS.md` (8.3.6 : files `.retry`, rejeu DLQ, bail de l'outbox ; traduire les sections anglaises, vérifier les sections françaises), `docs/RISKS_AND_IMPROVEMENTS.md` (8.3.5, D5), `docs/FRONTEND_ARCHITECTURE.md` (D14)

- [x] **Step 1:** Traduire et mettre à jour ; réécrire `FRONTEND_ARCHITECTURE.md` (D14).
- [x] **Step 2:** Rejouer la procédure de rejeu DLQ en suivant le texte français à la lettre (pile Docker sous WSL), résultat consigné dans la note.
- [x] **Step 3:** Liens internes des trois fichiers : chaque cible relative existe.

### Task 5: README des composants

**Files:** Modify `Healthy.{Appointment,Billing,Inventory,MedicalRecords,Patient,Staff}/README.md`, `Healthy.Gateway/README.md`, `Healthy.E2E/README.md`, `Healthy.Dashboard/README.md`, `Healthy.Tools/Anomysation/README.md` ; Create `Healthy.Notification/README.md`

- [x] **Step 1:** Pour chaque service, vérifier contre le code :
  - routes ;
  - événements publiés et consommés (catalogue) ;
  - policy (`docs/SECURITE.md`) ;
  - ports (`launchSettings.json`, `docker-compose.full.yml`).
  Puis traduire.
- [x] **Step 2:** `Healthy.Dashboard/README.md` (8.3.8, REV-07-015) : retirer PrimeNG, `@primeuix/themes`, PrimeIcons, `@ngneat/transloco` et Karma ; décrire Angular Material, Material Symbols auto-hébergées, `MatSnackBar`, `@jsverse/transloco`, `ng test` sous Vitest (sans navigateur), seuils de couverture dans `angular.json`, renvoi vers l'ADR 0002 et vers `FRONTEND_ARCHITECTURE.md`.
- [x] **Step 3:** Créer le README de Notification sur le modèle des autres.
- [x] **Step 4:** Liens internes de chaque README : chaque cible relative existe.

### Task 6: Commentaires XML de `Healthy.Shared` (8.2, D7)

- [x] **Step 1:** Traduire les `///` (D3, D6, glossaire).
- [x] **Step 2:** Réactiver CS1591 pour `Healthy.Shared.*` (D7) et documenter les 172 membres publics manquants.
- [x] **Step 3: Vérifier** : bloc « Vérification d'un lot XML » ci-dessous, plus 0 avertissement CS1591 dans `Healthy.Shared`.

### Tasks 7 à 14: Commentaires XML des autres solutions

Une tâche par solution, dans l'ordre : Gateway (7), Patient (8), Staff (9), Billing (10), Inventory (11), MedicalRecords (12), Appointment (13), Notification avec E2E (14). Billing (`Invoice.Create`, 8 paramètres) et Appointment (contrôleur, 12 ; `Appointment.CreateAsync`, 5) complètent les `<param>` manquants (D13).

- [x] **Step 1:** Traduire les `///`.
- [x] **Step 2:** Vérification d'un lot XML :

  ```powershell
  dotnet build Healthy.<S>/Healthy.<S>.slnx
  dotnet format Healthy.<S>/Healthy.<S>.slnx --verify-no-changes
  pwsh docs/realisation/scripts/controle-anglais.ps1 Healthy.<S>
  git diff -U0 -- "Healthy.<S>/*.cs" | Select-String "^[+-](?![+-])" | Select-String -NotMatch "^[+-]\s*///"   # attendu : vide
  dotnet test Healthy.<S>/Healthy.<S>.slnx --filter "Category!=Integration"
  ```

  Expected:
  - build sans nouvel avertissement ;
  - formatage conforme (job `quality` bloquant) ;
  - zéro marqueur anglais non justifié ;
  - aucune ligne hors `///` modifiée (le diff part du commit de la Task 2) ;
  - tests unitaires et d'architecture verts.

### Task 15: Contrôle global, relecture et clôture

- [x] **Step 1:** Retirer `CS1573` du `NoWarn` du props racine (D13) et mettre à jour son commentaire ; script de contrôle sur tout le dépôt ; toutes les solutions vertes, 0 avertissement CS1591 (Shared) et CS1573.
- [x] **Step 2:** Recette CT-08-001 à 005 (Swagger d'une API et de la Gateway : descriptions affichées en français).
- [x] **Step 3:** Relecture par le sous-agent relecteur : correctifs de la Task 2 ; cohérence de la doc avec le code et le glossaire ; échantillon de commentaires XML par solution.
- [x] **Step 4:** Note, statuts 8.1 à 8.3 ; statuts des chantiers 1 à 9 consolidés avec les constats de l'utilisateur (D15) ; tableau de bord de `docs/PLAN_DE_TRAVAIL.md` entièrement à jour ; bilan final des 9 chantiers.

## Dépendances

- Itération 07 close (30/11/2026) : la documentation du front décrit l'état final.
- Itération 06 fusionnée dans `develop` (PR #9) : `GenerateDocumentationFile` est actif et la chaîne CI/CD est en place ; ses validations D16 sur GitHub ne bloquent pas la traduction, mais conditionnent le statut du chantier 6 dans le bilan final (D15).

## Critères d'acceptation

- [x] AN-07-01, AN-07-02, AN-07-03, REV-07-018 et AN-07-09 corrigés, chacun prouvé par un test rouge puis vert ; une API démarre sans variable d'environnement d'audience et refuse de démarrer avec `Authority` sans `Audience` ; test PKCE en navigateur inscrit au backlog.
- [x] Les descriptions `///` d'une API apparaissent dans Swagger, en français.
- [x] 14 fichiers Markdown en français, plus le README de Notification ; 8.3.1 à 8.3.8 corrigés ; plus aucune mention de PrimeNG, Karma ou `@ngneat/transloco` hors historique ; aucun lien interne cassé.
- [x] Une procédure du runbook (rejeu DLQ) rejouée avec succès à partir du texte français.
- [x] Script de contrôle sans occurrence non justifiée sur tout le dépôt.
- [x] Diff C# des lots de traduction (Tasks 6 à 14) limité aux `///` ; plus la configuration de `Directory.Build.props` ; 0 avertissement CS1591 dans `Healthy.Shared`, 0 CS1573 partout.
- [x] Recette CT-08-001 à 005 jouée.
- [x] Toutes les solutions vertes, formatage conforme ; seuils de couverture tenus (cliquet).

## Tests et validations

Voir Task 1, Step 3 bis ; Task 2, Step 9 ; Task 3, Step 2 ; Task 4, Steps 2 et 3 ; Task 5, Step 4 ; Tasks 6 à 14, Step 2 ; Task 15.

## Risques

| Risque | Impact | Mitigation |
| --- | --- | --- |
| Démarrage refusé d'une API dont l'environnement définit `Authority` sans `Audience` (AN-07-09) | Service indisponible après déploiement | `appsettings.json` des API complétés dans le même lot ; message d'exception explicite ; `docker-compose.full.yml` déjà conforme ; CT-08-001 et 002 |
| Traduction littérale de termes techniques | Documentation moins claire | Glossaire validé (D1) |
| Information obsolète recopiée | Documentation fausse en français | D4 : vérification contre le code |
| Modification accidentelle de code | Régression | Contrôle du diff à chaque lot, tests complets |
| Volume répétitif (≈ 3 800 lignes, le double de l'estimation initiale) | Qualité inégale, charge sous-estimée | Glossaire ; point d'arrêt dédié à Shared ; relecteur sur un échantillon ; charge réestimée à la Task 1 |
| Conflits avec des branches ouvertes | Fusions pénibles | Planifier quand peu de branches sont ouvertes ; un commit par lot |
| Heuristique du script de contrôle (faux positifs et faux négatifs) | Critère non vérifiable ou trop bruyant | Exceptions justifiées (D10) ; relecture humaine de l'échantillon |

## Décision de sortie

Clôture du chantier 8 et du plan de travail : bilan final dans `docs/PLAN_DE_TRAVAIL.md`.

## Exécution proposée

- **Point d'arrêt 1 : tâche 1** (glossaire, outillage, mesures, constats D15).
- **Point d'arrêt 2 : tâche 2** (correctifs reportés et Swagger ; tests d'intégration sous WSL).
- **Point d'arrêt 3 : tâches 3 et 4** (README racine, `docs/`).
- **Point d'arrêt 4 : tâche 5** (README des composants).
- **Point d'arrêt 5 : tâche 6** (XML de Shared, CS1591).
- **Point d'arrêt 6 : tâches 7 à 10** (XML Gateway, Patient, Staff, Billing).
- **Point d'arrêt 7 : tâches 11 à 15** (XML Inventory, MedicalRecords, Appointment, Notification ; clôture).

**Charge** : 6 jours-homme prévus au découpage ; volume `///` doublé et lot de correctifs ajouté : réestimation à consigner dans la note au point d'arrêt 1.

## Historique du plan

| Date | Modification | Origine |
| --- | --- | --- |
| 19/11/2026 | Rédaction initiale | Découpage du plan de travail |
| 30/11/2026 | Relecture avant réalisation, confrontée au dépôt : mesures refaites (3 803 lignes `///`, 172 CS1591 dans Shared, 25 CS1573) ; analyse des itérations précédentes complétée (props racine, CS1573, Swagger sans `IncludeXmlComments`, README mixtes, reports de l'itération 07, statuts non clos) ; D7 précisé (props racine) ; D8 étendu aux messages des API ; D10 (exceptions du script) ; exclusions précisées (`CHANGELOG.md`, code Python et TypeScript) ; 8.3.8 étendu (REV-07-015) ; vérification des lots complétée (`dotnet format`, tests unitaires) ; liens vérifiés pour tous les fichiers ; point d'arrêt dédié à Shared | Analyse du plan demandée par l'utilisateur |
| 30/11/2026 | Décisions de l'utilisateur : D11 (reports de l'itération 07 en lot dédié en tête, test PKCE au backlog), D12 (`IncludeXmlComments`), D14 (`FRONTEND_ARCHITECTURE.md` réécrit), D15 (constats fournis par l'utilisateur pour le bilan) ; D13 (CS1573) retenue par défaut, conformément à l'engagement de l'itération 06 ; nouvelle Task 2 et cahier de recette CT-08-001 à 005 ; tâches renumérotées (3 à 15) ; sept points d'arrêt | Arbitrage O1 à O5 du 30/11/2026 |
| 30/11/2026 | D16 : montage du volume PostgreSQL de `docker-compose.yml` corrigé (`/var/lib/postgresql`, images 18+) ; procédure de recréation du volume dans `docs/RUNBOOKS.md` | Constat du rejeu DLQ (Task 4), décision de l'utilisateur |
| 01/12/2026 | REV-08-011 corrigé pendant la recette au lieu du backlog 5.C : santé dégradée (503) affichée avec le détail par service, erreurs HTTP traduites sur la page d'accueil ; cas de recette CT-08-006 ajouté | Constat de recette et décision de l'utilisateur |
| 01/12/2026 | AN-08-01 corrigé pendant la recette : longueurs maximales des formulaires Patient et Personnel alignées sur l'API, message de longueur traduit au lieu de « Obligatoire » ; cas de recette CT-08-007 ajouté | Constat de recette (CT-08-003) et décision de l'utilisateur (option B) |
| 01/12/2026 | **Itération close** : recette jouée OK (CT-08-001 à 007, rattrapage CT-03-006), Task 15 terminée, critères d'acceptation remplis ; bilan final des 9 chantiers dans `docs/PLAN_DE_TRAVAIL.md` | Clôture |
