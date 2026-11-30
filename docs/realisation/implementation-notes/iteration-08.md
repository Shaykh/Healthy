# Iteration 08 - Notes de realisation

Documentation et commentaires XML en français : correctifs reportés de l'itération 07 et Swagger (D11, D12), 14 fichiers Markdown et README manquant de Notification, `///` de toutes les solutions .NET, CS1591 pour `Healthy.Shared` et CS1573 partout. Plan : [planning/iteration-08-documentation-et-commentaires-fr.md](../../../planning/iteration-08-documentation-et-commentaires-fr.md).

## Portée

Réaliser 8.1, 8.2 et 8.3 de `docs/PLAN_DE_TRAVAIL.md` ; solder les reports de l'itération 07 (sauf le test de connexion PKCE en navigateur, AN-07-08, inscrit au backlog) ; activer le contrôle de la documentation XML annoncé par l'itération 06 (CS1591 pour Shared, CS1573 partout, Swagger). Exclus : commentaires `//` ordinaires, messages de log, d'exception et d'API (D8), migrations EF, fichiers déjà en français, `CHANGELOG.md`, code Python et TypeScript (voir « Exclus » du plan).

## Decisions initiales

**Référence de base** : `503b189` (branche `iteration/08_documentation_fr`, issue de `develop` après la fusion de la PR #48 ; plan relu et ajusté avant démarrage). Elle délimite le diff à relire.

Décisions du plan (voir « Choix de cadrage » du plan, reprises telles quelles) :

| ID | Décision (résumé) | Statut |
| --- | --- | --- |
| D1 | Glossaire de traduction fixé avant tout : `docs/realisation/glossaire-traduction.md` | Plan ; **glossaire validé par l'utilisateur le 30/11/2026** (propositions du § 6 retenues) |
| D2 | Noms de fichiers inchangés | Plan |
| D3 | Code, clés de configuration, routes, commandes, noms de files et d'événements jamais traduits ; balises et références XML conservées | Plan |
| D4 | Markdown : chaque affirmation technique revérifiée contre le code | Plan |
| D5 | `RISKS_AND_IMPROVEMENTS.md` réécrit en registre des risques restants | Plan |
| D6 | XML : traduction des balises `<summary>`, `<remarks>`, `<param>`, `<returns>`, `<exception>`, en reformulant si l'anglais est imprécis | Plan |
| D7 | CS1591 réactivé pour `Healthy.Shared.*` de production seulement, par condition sur `$(MSBuildProjectName)` dans le `Directory.Build.props` racine | Plan |
| D8 | Messages de log, d'exception et messages renvoyés par les API non traduits | Plan |
| D9 | Correctifs d'abord, puis Markdown, puis XML solution par solution ; un commit par lot | Plan |
| D10 | Exceptions du script de contrôle justifiées dans `controle-anglais.exceptions.txt` ; script local, non branché en CI | Plan |
| D11 | Reports de l'itération 07 en lot dédié en tête (Task 2), test rouge d'abord ; test PKCE au backlog | Utilisateur, 30/11/2026 (O1) |
| D12 | `IncludeXmlComments` dans `AddSharedApiDefaults` ; écart au « diff limité aux `///` » limité à la Task 2 | Utilisateur, 30/11/2026 (O2) |
| D13 | CS1573 : les 25 paramètres manquants sont documentés (Tasks 10 et 13) et `CS1573` retiré du `NoWarn` du props racine à la clôture (Task 15) | **Utilisateur, 30/11/2026 : choix par défaut validé** |
| D14 | `docs/FRONTEND_ARCHITECTURE.md` réécrit pour décrire l'architecture réelle du Dashboard | Utilisateur, 30/11/2026 (O4) |
| D15 | Bilan final : l'utilisateur fournit les constats manquants au point d'arrêt 1 ; statuts des chantiers 1 à 9 consolidés avant le bilan | Utilisateur, 30/11/2026 (O5) |

Trois choix par défaut du plan, **validés par l'utilisateur le 30/11/2026** et appliqués par la Task 2 et la Task 15 :

1. **D13** : CS1573 complété (25 paramètres) puis retiré du `NoWarn` du props racine à la clôture ;
2. **AN-07-09** : `AddKeycloakJwtAuthentication` refuse de démarrer quand `Authority` est renseigné sans `Audience`, **et** `Authentication:Audience` = `healthy-api` est déclaré dans chaque `appsettings.json` d'API ;
3. **AN-07-03** : le message principal est traduit côté Dashboard selon le statut HTTP (clés Transloco FR et EN) ; les messages renvoyés par l'API (`detail`, messages de champ) restent en anglais et sont affichés en complément (D8).

## Validations attendues

| Quand | Validation |
| --- | --- |
| Task 1 | Mesures consignées ; script de contrôle essayé sur un fichier français (vide) et un fichier anglais (non vide) ; glossaire validé par l'utilisateur ; constats D15 fournis |
| Task 2 | `dotnet test` sans Docker de Shared et de chaque API dont l'`appsettings.json` change ; `dotnet format --verify-no-changes` ; `npx ng test --watch=false --coverage` et `npx ng lint` ; tests d'intégration des API sous WSL au point d'arrêt |
| Tasks 3 à 5 | Liens internes (`git grep -n "](" -- <fichier>`) ; rejeu de la procédure DLQ à partir du texte français (Task 4, Step 2) |
| Tasks 6 à 14 | Vérification d'un lot XML : `dotnet build`, `dotnet format --verify-no-changes`, `controle-anglais.ps1`, diff limité aux `///`, tests unitaires et d'architecture ; 0 CS1591 dans Shared |
| Task 15 | Script de contrôle sur tout le dépôt sans occurrence non justifiée ; toutes les solutions vertes ; CT-08-001 à 005 joués ; relecture par le sous-agent relecteur ; statuts consolidés |

## Avancement des taches

| Tâche | Statut |
| --- | --- |
| Task 1 : trace, glossaire et outillage | Steps 1, 3 et 3 bis faits ; **Step 2 (glossaire) validé par l'utilisateur le 30/11/2026** ; **Step 4 : constats à fournir par l'utilisateur** (voir ci-dessous) |
| Task 2 : correctifs reportés de l'itération 07 et Swagger (D11, D12) | Steps 1 à 9 faits (voir « Avancement Task 2 ») ; tests d'intégration verts sous WSL (30/11/2026) ; point d'arrêt 2 soumis à l'utilisateur |
| Tasks 3 à 15 | À faire |

**Point d'arrêt 1 : tâche 1** (glossaire, outillage, mesures, constats D15).

## Avancement Task 1 : trace, glossaire et outillage

### Step 1 : note et README

Cette note et la section « Iteration 08 » de `docs/realisation/README.md` sont créées ; la ligne 08 du tableau de statut du README passe à « 🟡 en cours ». Les statuts de `docs/PLAN_DE_TRAVAIL.md` (chantier 8, 8.1 à 8.3) ne sont **pas** modifiés (itération non close) ; ils sont consolidés à la Task 15 (D15).

### Step 2 : glossaire (D1)

[glossaire-traduction.md](../glossaire-traduction.md) rédigé à partir du vocabulaire réel du dépôt (`git grep` des `///` et des README) et des documents déjà en français (`docs/SECURITE.md`, `docs/CHAINE_CI_CD.md`, `docs/events/catalogue-evenements.md`, `docs/RUNBOOKS.md`). Contenu : éléments jamais traduits (D3, D8), termes conservés en anglais avec justification, termes traduits, règles de style (registre, ponctuation, majuscules, formes types de `<summary>`, `<param>`, `<returns>`, `<exception>`), et § 6 : dix points à trancher avec une proposition. **Statut : validé par l'utilisateur le 30/11/2026**, les dix propositions du § 6 sont retenues telles quelles.

Constat qui a orienté une règle : aucun document ni fichier source du dépôt n'emploie d'espace insécable ; le glossaire prescrit l'espace simple.

### Step 3 : mesures

**`///` par solution** (commande du plan, hors migrations, fichiers suivis par git, 30/11/2026) :

| Solution | Lignes | Fichiers | Écart au plan |
| --- | ---: | ---: | --- |
| Healthy.Shared | 1 824 | 153 | aucun |
| Healthy.Appointment | 448 | 75 | aucun |
| Healthy.Billing | 357 | 58 | aucun |
| Healthy.Patient | 294 | 55 | aucun |
| Healthy.Staff | 261 | 49 | aucun |
| Healthy.Notification | 211 | 41 | aucun |
| Healthy.MedicalRecords | 157 | 20 | aucun |
| Healthy.Inventory | 118 | 19 | aucun |
| Healthy.Gateway | 88 | 11 | aucun |
| Healthy.E2E | 45 | 5 | aucun |
| **Total** | **3 803** | **486** | aucun |

La commande du plan ne sort que les lignes ; les fichiers ont été comptés par une variante (même filtre, `Count` du groupe).

**CS1591 de Shared** : `dotnet build Healthy.Shared/Healthy.Shared.slnx --no-incremental -p:NoWarn=CS1573 2>&1 | Select-String "warning CS1591" | % Line | Sort-Object -Unique | Measure-Object` : **172** lignes uniques, comme au tableau du plan (aucun écart). Le build a été exécuté par la seule mesure demandée ; aucun test.

### Step 3 bis : script de contrôle (D10)

Livrés : [scripts/controle-anglais.ps1](../scripts/controle-anglais.ps1) (PowerShell 7, commentaires en français, messages en anglais) et [scripts/controle-anglais.exceptions.txt](../scripts/controle-anglais.exceptions.txt) (format documenté en tête du fichier : `motif => raison` ou `motif => chemin => raison` ; motif en expression régulière .NET insensible à la casse appliquée à la ligne signalée, chemin en joker `-like`, raison obligatoire sous peine d'erreur).

Comportement :

- paramètre de chemin (dossier ou fichier, absolu ou relatif ; défaut : racine du dépôt) ;
- fichiers suivis par git uniquement (`git ls-files`), `*.md` et `*.cs` ; exclus : `Migrations/`, `planning/`, `docs/realisation/`, `CHANGELOG.md` ;
- Markdown : blocs ``` et `~~~`, extraits entre accents graves, URL, cibles de liens et balises HTML ignorés ;
- C# : seules les lignes `///` sont examinées ; balises et attributs (`cref`, `name`, `langword`…) retirés, contenu de `<c>…</c>` et `<code>…</code>` retiré (y compris sur plusieurs lignes), entités XML et extraits entre accents graves retirés ;
- recherche en mots entiers, insensible à la casse ; sortie `fichier:ligne: texte` ; code de sortie 1 s'il reste une occurrence, 0 sinon.

**Marqueurs** : ceux du plan (`the`, `and`, `should`, `which`, `Gets`, `Returns`, `Represents`, `Adds`, `Creates`, `when`, `of`) **complétés** de verbes et mots-outils qui n'existent pas en français : `sets`, `updates`, `deletes`, `contains`, `provides`, `defines`, `determines`, `configures`, `registers`, `ensures`, `initializes`, `handles`, `validates`, `executes`, `specifies`, `indicates`, `uses`, `throws`, `is`, `are`, `with`, `for`, `that`, `this`, `from`, `will`, `must`, `if`, `to`, `by`. Justification : sans ces ajouts, des `///` entièrement anglais (« Handler for… », « Command to… ») échappaient à la liste du plan. **Ajustement après essai** : `checks` avait été ajouté puis **retiré** : il signalait à tort les documents français (« Jobs et checks », terme GitHub conservé au glossaire, § 2). Limite connue : une ligne anglaise sans aucun de ces mots (par exemple « Billing service for … » sans marqueur, ou un nom seul) n'est pas détectée ; la relecture humaine de l'échantillon (plan, Task 15, Step 3) complète le script.

**Essais (30/11/2026)**

| Essai | Commande | Résultat |
| --- | --- | --- |
| Fichier français | `pwsh docs/realisation/scripts/controle-anglais.ps1 docs/SECURITE.md` | sortie vide, code 0 |
| Dossiers français | `... docs/events`, `... docs/adr`, `... docs/CHAINE_CI_CD.md` | sortie vide, code 0 (voir l'exception ci-dessous) |
| Fichier anglais | `... Healthy.Billing/README.md` | 4 lignes signalées (3, 12, 27, …), code 1 |
| `///` anglais | `... Healthy.Patient/src/Healthy.Patient.Application/Queries/GetPatientById/GetPatientByIdQueryHandler.cs` | `...GetPatientByIdQueryHandler.cs:10: /// Handler for getting a patient by ID.`, code 1 |

Une seule exception est inscrite au fichier : la citation du message console de PrimeNG 22 (« PrimeUI license is not configured. ») dans `docs/adr/0002-bibliotheque-composants-dashboard.md`, ligne 12, citation littérale d'une bibliothèque tierce. Les autres documents français ne produisent aucun faux positif.

**Décompte global actuel** (`pwsh docs/realisation/scripts/controle-anglais.ps1`, tout le dépôt, 30/11/2026) : **1 001 lignes signalées** (415 en Markdown, 586 en `///`), code de sortie 1. Par dossier :

| Dossier | Lignes signalées |
| --- | ---: |
| `README.md` (racine) | 147 |
| `docs/` (FRONTEND_ARCHITECTURE 54, RISKS_AND_IMPROVEMENTS 33, RUNBOOKS 14, autres 0 hors exception) | 101 |
| `Healthy.Shared` (src 194, tests 7) | 201 |
| `Healthy.Appointment` (src 116, README 48, tests 9) | 173 |
| `Healthy.Patient` (src 57, README 7, tests 9) | 73 |
| `Healthy.Staff` (src 57, README 5, tests 1) | 63 |
| `Healthy.Billing` (src 50, README 4) | 54 |
| `Healthy.E2E` (README) | 37 |
| `Healthy.Gateway` (src 26, README 9) | 35 |
| `Healthy.Dashboard` (README) | 34 |
| `Healthy.Notification` (src ; pas de README) | 30 |
| `Healthy.Inventory` (src 19, README 7) | 26 |
| `Healthy.MedicalRecords` (src 11, README 5) | 16 |
| `Healthy.Tools` (README Anomysation) | 11 |

Les totaux par dossier de ce tableau sont ceux de la sortie du script ; les sous-totaux par dossier de premier niveau ne sont pas exactement la somme des lignes du plan car le script ne compte que les lignes portant un marqueur (3 803 `///` au total dont environ 890 déjà en français).

Exemples de lignes signalées :

```text
Healthy.Shared/src/Healthy.Shared.Application/Pagination/PagedResult.cs:24: /// Creates a paged result.
Healthy.Appointment/src/Healthy.Appointment.Application/Commands/CancelAppointment/CancelAppointmentCommand.cs:6: /// Command to cancel an appointment.
Healthy.Gateway/src/Healthy.Gateway/Extensions/HealthCheckExtensions.cs:13: /// Adds URL health checks for each backend cluster destination and optional Redis check.
Healthy.Appointment/README.md:151: - **Domain Events**: Events that represent domain occurrences
README.md:250: - **Gateway**: `/api/notifications` and `/api/v1/notifications` route to Notification API.
```

Les lignes de `docs/RUNBOOKS.md` signalées correspondent aux sections encore en anglais décrites par le plan.

### Step 4 : constats demandés à l'utilisateur (D15)

Non demandés par l'implémenteur : à fournir par l'utilisateur avant le bilan final (Task 15, Step 4). Le statut de chacun est celui **au 30/11/2026 dans les documents** ; la colonne « Consigné » donne le fichier et la ligne.

| # | Constat attendu | Statut actuel dans les documents | Consigné (fichier:ligne) |
| --- | --- | --- | --- |
| 1 | **Itération 06, D16 : images GHCR publiées depuis `develop`** (`docker pull ghcr.io/shaykh/healthy-billing-api:develop` après `docker login ghcr.io`) ; visibilité des paquets décidée ; tags et images construites vérifiés (Task 10, Step 5) | Workflow livré, « publication et vérification après fusion dans `develop` (D16) » ; Task 10 : Step 5 « à faire par l'utilisateur après la fusion » | `docs/PLAN_DE_TRAVAIL.md:288` (6.9) ; `docs/realisation/implementation-notes/iteration-06.md:97` (statut Task 10), `:655` (« À faire par l'utilisateur (Step 5…) »), `:724` (liste de décision de sortie, point 3) |
| 2 | **Itération 06, D16 : attestation de provenance et SBOM** visibles par `docker buildx imagetools inspect … --format "{{ json .Provenance }}"` et `"{{ json .SBOM }}"` (provenance SLSA et SBOM SPDX par Buildx, D35 ; pas d'attestation GitHub sur dépôt privé) | Idem ligne 1 ; limite acceptée : provenance non signée | `docs/PLAN_DE_TRAVAIL.md:288` (6.9) ; `iteration-06.md:655` (suite de la même section) ; `:68` et `:758-760` (limite et table des validations GitHub, une seule ligne renseignée : CI de la PR « Verte » le 26/11/2026) |
| 3 | **Itération 06, D16 : pré-version `v0.1.0-rc.1`** de bout en bout (branche `main` à créer, `release.yml`, GitHub Release, 9 images `0.1.0-rc.1`) | « pré-version `v0.1.0-rc.1` à produire après fusion (D16) » ; Task 11 : Step 4 « à faire par l'utilisateur après les fusions » ; `main` absente de `origin` au dernier constat | `docs/PLAN_DE_TRAVAIL.md:289` (6.10) ; `iteration-06.md:98` (statut Task 11), `:678-682` (« À faire par l'utilisateur (Step 4…) »), `:725` (décision de sortie, point 4) ; `planning/README.md:58` (statut de l'itération 06) |
| 3 bis | **Itération 06, autres validations D16** (utile au statut du chantier 6) : première exécution de `code-security`, PR Dependabot verte, durée de la CI, protection des branches décidée | « non close : validations après fusion dans `develop` (D16) » ; chantier 6 « 🔄 (socle CI livré, itération 01) » dans le tableau de bord | `docs/PLAN_DE_TRAVAIL.md:86` (tableau de bord, chantier 6, **non à jour**) ; `iteration-06.md:722-723` et `:726` (liste de décision de sortie, points 1, 2 et 5) ; `docs/realisation/README.md:123` |
| 4 | **CT-03-006** : recette manuelle avec Keycloak réel (`receptionist` : Patients accepté, MedicalRecords refusé) | « 🟡 tests verts ; recette manuelle CT-03-006 à jouer » ; case non cochée dans le plan de travail | `docs/PLAN_DE_TRAVAIL.md:83` (chantier 3, tableau de bord) et `:163` (case « Recette manuelle avec Keycloak réel », non cochée) ; `planning/README.md:55` ; `docs/realisation/README.md:120` (ligne 03 du tableau de statut ; ligne 62 : titre de la section de l'itération) ; `iteration-03.md:430` (« À jouer »), `:436`, `:505` (« À jouer par l'utilisateur »), `:508` (décision : clôture après CT-03-006 joué et CI verte) |
| 5 | **CI de l'itération 04** : exécution CI des projets de tests d'architecture (les `Healthy.<Service>.ArchitectureTests`) constatée verte (la CI des PR des itérations 05, 06 et 07 les exécute dans le job `backend` : à confirmer par l'utilisateur) | « 🟡 tâches 1 à 4 livrées, tests verts en local ; … CI à constater sur la PR » ; 5.A.1 à 5.A.6 « verts en local, CI à constater » ; chantier 5 « ⬜ » dans le tableau de bord | `planning/README.md:56` ; `docs/realisation/README.md:121` (ligne 04) ; `iteration-04.md:85` (Step 4, job `backend`) et `:119` (« L'exécution CI des nouveaux projets reste à constater après la PR ») ; `docs/PLAN_DE_TRAVAIL.md:239-244` (5.A.1 à 5.A.6) et `:85` (chantier 5, tableau de bord) |

Les numéros de ligne sont ceux de la branche `iteration/08_documentation_fr` à la base `503b189` ; ils peuvent glisser si ces fichiers sont modifiés avant la consolidation.

### Réestimation de la charge (plan : « à consigner au point d'arrêt 1 »)

Prévu au découpage : 6 j/h. Volume constaté : 3 803 lignes `///` (dont environ 890 déjà en français) et 415 lignes Markdown signalées ; lot de correctifs de la Task 2 ajouté ; vérification d'un lot XML plus complète (`dotnet format`, tests unitaires). **Proposition d'implémenteur : environ 10 j/h** (Task 2 : 2 ; Tasks 3 à 5 : 3 ; Tasks 6 à 14 : 4 ; Task 15 : 1), à ajuster par l'utilisateur.

### Écarts au plan

- **Marqueurs du script** : liste du plan complétée (voir ci-dessus), `checks` retiré après essai ; ajustement justifié par les essais, sans effet sur les critères d'acceptation.
- **Script, extension** : l'extraction de code entre accents graves est aussi retirée dans les `///` (le plan ne la prévoit que pour le Markdown) ; sans conséquence sur les `///` actuels.
- Aucun autre écart ; aucun fichier `.cs`, README ou document hors ceux de la Task 1 n'a été modifié.

## Avancement Task 2 : correctifs reportés de l'itération 07 et Swagger (D11, D12)

Méthode : chaque correctif commence par un test rouge constaté, puis le correctif, puis le vert. Fins de ligne de chaque fichier conservées ; nouveaux fichiers en CRLF.

### Step 1 : AN-07-09 (audience obligatoire avec une Authority)

- **Rouge** : `AuthenticationServiceExtensionsTests.Given_AuthorityWithoutAudience_When_Registering_Then_Throws` (Theory, 4 cas : Development et audience absente ou vide, Production et audience blanche, Staging et audience absente) : 4 échecs (« Should.Throw ... but did not »), `AddKeycloakJwtAuthentication` ne levait rien.
- **Correctif** : `AuthenticationServiceExtensions.AddKeycloakJwtAuthentication` lève `InvalidOperationException` (« Authentication:Audience is required when Authentication:Authority is set. Set it to the expected token audience (e.g. healthy-api). ») quand `Authority` est renseignée et `Audience` absente ou blanche, quel que soit l'environnement ; la validation d'audience devient inconditionnelle (le bloc `if` et le `??=` devenus inutiles sont supprimés). Commentaires XML mis à jour en français.
- **Vert** : 40 tests de `AuthenticationServiceExtensionsTests` verts (les 4 nouveaux cas compris).
- **`appsettings.json`** : section `"Authentication": { "Authority": "", "Audience": "healthy-api" }` ajoutée aux 7 API (Appointment, Billing, Inventory, MedicalRecords, Notification, Patient, Staff), comme la Gateway ; `Authority` vide laisse le schéma de développement inchangé. `docker-compose.full.yml` fixe déjà `Authentication__Audience: healthy-api`, sans changement.
- **Tests adaptés (pas un affaiblissement)** : `AuthenticationServiceExtensionsTests.BuildProvider` fournit désormais `Authentication:Audience = healthy-api` par défaut (paramètre optionnel, mis à `null` par les nouveaux cas) ; `ApiDefaultsExtensionsTests` (3 tests qui fixent une `Authority`) ajoute la même audience. Les tests de la Gateway (`GatewayAuthenticationTests`, `GatewayHealthEndpointsTests`) et `TestAuthenticationKitTests` (Billing, intégration) renseignent `Authority` sans `Audience` mais héritent de `appsettings.json` (la Gateway déclarait déjà l'audience ; Billing la déclare désormais) : aucune modification nécessaire ; le second est un test d'intégration, à rejouer sous WSL.
- **Documentation** : `docs/realisation/recette/environnement-recette-locale.md` (variable `Authentication__Audience` retirée, remplacée par une phrase indiquant que l'audience vient de `appsettings.json`) ; `docs/SECURITE.md` (ligne du mode Keycloak : audience obligatoire avec l'`Authority`). `docs/realisation/recette/iteration-07.md` non modifié (trace historique).

### Step 2 : D12 (`IncludeXmlComments`)

- **Choix du projet de test** : `Healthy.Shared.Web.Tests` héberge déjà des tests qui démarrent une `WebApplication` Kestrel sur `127.0.0.1:0` sans Docker (`ApiHealthEndpointsTests`) ; aucun nouveau package. Aucun projet d'API n'a de test de ce type sans Docker. Test : `ApiSwaggerDocumentationTests.Given_DevelopmentApi_When_GetSwaggerDocument_Then_ContainsControllerActionSummary` (contrôleur de test public de premier niveau, ajouté comme partie d'application ; une classe imbriquée n'est pas découverte par MVC).
- **Rouge** : un premier essai était invalide (le document ne listait aucun chemin : contrôleur imbriqué non découvert) et a été corrigé ; rouge valide constaté ensuite **sans** le correctif : `Shouldly.ShouldAssertException : document should contain "Renvoie la sonde de documentation Swagger."` alors que le document contenait le chemin.
- **Correctif** : `AddSharedApiDefaults` (`ApiDefaultsExtensions`, `AddSwaggerGen`) inclut chaque fichier `Healthy.*.xml` trouvé dans `AppContext.BaseDirectory` (`IncludeXmlComments(..., includeControllerXmlComments: true)`) ; un fichier absent n'est pas une erreur (énumération). Le XML des assemblies de production est copié à côté de l'exécutable par la génération existante (`GenerateDocumentationFile`, props racine). La Gateway ne change pas.
- **Écart de configuration (test)** : le props racine désactive `GenerateDocumentationFile` pour les projets `*Tests` ; `Healthy.Shared.Web.Tests.csproj` la réactive (commentaire dans le csproj) pour que le XML du contrôleur de test existe. Sans effet sur les autres projets.
- **Vert** : `Healthy.Shared.Web.Tests` 27 tests verts.

### Step 3 : AN-07-01 (messages de champ d'un ProblemDetails de validation)

- **Rouge** : `http-error.util.spec.ts`, `Given_ProblemJsonWithValidationErrors_When_Formatted_Then_ReturnsFieldMessages` : `AssertionError: expected 'One or more validation errors occurre…' to contain 'First name is required.'`.
- **Remplacement justifié** : `Given_ProblemJsonWithValidationErrors_…_ReturnsTitleNotFieldMessages` figeait explicitement le comportement à corriger (AN-07-01) ; il est remplacé par le comportement attendu, comme le demande le plan (D11). Aucun autre test n'est affaibli.
- **Correctif** : `httpErrorDetail` aplatit le dictionnaire `errors` (`fieldErrorMessages`) et le restitue à la suite du `detail`. Vert : 8 tests du spec (avant le Step 5).

### Step 4 : AN-07-02 (URL absolue)

- **Rouge** : `http-interceptors.spec.ts`, `Given_RelativePathStartingWithHttp_When_Request_Then_PrefixedByGatewayUrl` (`httpfoo/bar` n'était pas préfixé : « Expected one matching request ... found none. Requests received are: GET httpfoo/bar ») et `Given_AbsoluteUrlInUpperCase_When_Request_Then_Unchanged` (`HTTPS://...` était préfixé à tort). Les échecs des autres tests du spec dans la même exécution viennent de `controller.verify()` en `afterEach` (requête restée en attente), pas d'un défaut propre.
- **Correctif** : `gatewayBaseUrlInterceptor` teste l'expression `/^https?:\/\//i`. Vert : 10 tests du spec.

### Step 5 : AN-07-03 (messages traduits selon le statut HTTP)

- **Choix** (validé, voir « Decisions initiales ») : le message principal est traduit selon le statut ; le `detail` et les messages de champ de l'API suivent tels quels (D8). Format : `<message traduit> <detail> <messages de champ>`, séparés par une espace. Le `title` n'est ajouté que pour un statut sans message dédié (clé `generic`).
- **Clés** (groupe `httpError`, `fr.json` et `en.json`) : `network` (0), `validation` (400, 422), `unauthorized` (401), `forbidden` (403), `notFound` (404), `conflict` (409), `tooManyRequests` (429), `server` (5xx), `generic` (autres, `{{status}}`), `unexpected` (erreur non HTTP).
- **Rouge** : `http-error.util.spec.ts` réécrit (16 tests, Transloco en mémoire `fr` et `en`) ; rouge par échec de compilation (la signature à deux paramètres n'existait pas). Tests : `Given_ProblemJsonWithDetail_When_Formatted_Then_ReturnsStatusMessageThenApiDetail`, `Given_ProblemJsonWithTitleOnly_…_ReturnsStatusMessageWithoutTitle`, `Given_Status%i_When_Formatted_Then_ReturnsMatchingMessage` (7 statuts), `Given_UnmappedStatus_…`, `Given_PlainTextBody_…`, `Given_FrenchActiveLang_When_Formatted_Then_ReturnsFrenchStatusMessageAndApiDetailUnchanged`, etc. Les anciens tests qui figeaient les messages anglais en dur (`Network error — check Gateway URL and CORS.`, `Unauthorized — …`, retour du seul `title`, `err.message`) sont remplacés par leurs équivalents traduits : le comportement attendu change par décision (D11), ce n'est pas un affaiblissement.
- **Correctif** : `httpErrorDetail(err, transloco)` : nouvelle signature (le service Transloco est passé en paramètre, car les appelants l'utilisent dans des `catchError`, hors contexte d'injection). Les 4 composants appelants (`patient-list`, `patient-detail`, `staff-list`, `staff-detail`, 12 appels) passent `this.transloco`, déjà injecté. Leurs 4 specs (8 tests, attentes `detail` de notification) sont adaptées : dictionnaire `HTTP_ERROR_EN` (nouvel export de `src/app/testing/transloco-testing.ts`) et attente `<message traduit> <detail>` (par exemple `Conflict with the current state of the data. Patient has appointments.`). Avant adaptation : 8 échecs attendus ; après : 254 tests verts.
- **Vert** : 16 tests du spec.

### Step 6 : REV-07-018 (échec total du chargement des langues)

- **Constat dans la bibliothèque** : `@jsverse/transloco` 8.4.0, `TranslocoPipe.transform` (`fesm2022/jsverse-transloco.mjs`) s'abonne à `langChanges$` par `.subscribe(() => this.updateValue(...))` sans gestionnaire d'erreur : une `TranslationLoadError` (langue et repli en échec) reste donc une erreur RxJS non gérée. Le service retente (`failedRetries`) puis lève après le repli ; aucune option de configuration n'absorbe l'erreur dans le pipe.
- **Rouge** : `transloco-app.config.spec.ts`, `Given_AllLanguagesFailToLoad_When_RenderingTranslatedLabel_Then_NoUnhandledErrorAndApplicationSurvives` (configuration réelle `provideAppTransloco`, `HttpTestingController` renvoyant 500 à toutes les tentatives, `config.onUnhandledError` capturé) : `expected [ …(1) ] to deeply equal []` (une `TranslationLoadError`). Un premier essai n'échouait pas pour la bonne raison (les tentatives de rechargement n'étaient pas toutes refusées) ; corrigé avant de constater le rouge.
- **Correctif retenu (le plus simple, sans modifier la bibliothèque)** : `TranslocoHttpLoader.getTranslation` absorbe l'échec (`catchError(() => of({}))`). Les clés s'affichent alors à la place des libellés. Test unitaire ajouté : `transloco-http.loader.spec.ts`, `Given_FileRequestFails_When_GetTranslation_Then_EmitsEmptyTranslationWithoutError`. **Limite consignée** : la langue en échec n'est pas rechargée avant un rechargement de la page (la traduction vide est mise en cache) ; l'application reste utilisable. Un `missingHandler` ou une stratégie de repli ne couvre pas ce cas (l'erreur naît du chargement, pas d'une clé manquante).
- **Neutralisation de `config.onUnhandledError` dans `app-breadcrumb.component.spec.ts`** : **conservée**. Essai : retirée, le spec produit deux `TranslationLoadError` non gérées, car ce spec utilise son propre chargeur factice qui échoue volontairement et non le chargeur de l'application. Le commentaire du spec le précise désormais ; la neutralisation reste limitée à ce seul test (`finally`).
- **Vert** : 256 tests Dashboard.

### Step 7 : backlog PKCE

Ligne `5.C.4` « Test de connexion PKCE en navigateur (AN-07-08) » ajoutée au chantier 5.C de `docs/PLAN_DE_TRAVAIL.md` (statut ⬜ backlog), format des lignes voisines.

### Step 8 : cahier de recette

`docs/realisation/recette/iteration-08.md` créé (CT-08-001 à 005, pas-à-pas, types Auto ou Manuel, statut « À jouer ») ; `docs/realisation/recette/matrice-tracabilite.md` : section « Iteration 08 » ajoutée (AN-07-09, AN-07-01, AN-07-02, AN-07-03, REV-07-018, D12 avec leurs tests).

### Step 9 : validations (Windows, sans Docker)

Poste Windows, sans Docker, filtre `Category!=Integration`. Les services Appointment, Billing, Gateway, Inventory, MedicalRecords, Notification, Patient et Staff tournaient sur le poste (processus `Healthy.*.Api.exe` de l'utilisateur, non arrêtés) et verrouillaient leurs binaires (erreurs de copie MSB3027 dans l'arbre de travail) : les solutions des API et de la Gateway ont donc été testées sur une **copie du dépôt hors de l'arbre** (`%TEMP%\hs-copy`, sans `bin`, `obj`, `node_modules`), à contenu identique.

| Commande | Résultat |
| --- | --- |
| `dotnet build Healthy.Shared/Healthy.Shared.slnx` (via les tests) | Vert |
| `dotnet test Healthy.Shared/Healthy.Shared.slnx --filter "Category!=Integration"` | Vert : Domain 51, Application 53, Architecture 45, Web 27 (dont `ApiSwaggerDocumentationTests`), Infrastructure 145 |
| Appointment | Vert : Domain 68, Application 114, Infrastructure 33, Architecture 7, Api 25 |
| Billing | Vert : 19, 94, 20, 7, 18 |
| Inventory | Vert : 7, 46, 25, 7, 22 |
| MedicalRecords | Vert : 4, 57, 21, 7, 18 |
| Notification | Vert : 4, 44, 7, 7, 3 |
| Patient | Vert : 8, 64, 39, 7, 23 |
| Staff | Vert : 17, 47, 27, 7, 30 |
| Gateway | 18 verts, **1 échec d'environnement** : `GatewayHealthEndpointsTests.Given_BackendsDown_When_GetHealthReady_Then_SameAnswerAsAggregatedHealth` attend 503 (« backends arrêtés ») et reçoit 200 parce que les services de l'utilisateur répondent sur le poste. Sans rapport avec la Task 2 ; à rejouer services arrêtés (ou sous WSL) |
| `dotnet format <solution> --verify-no-changes` (Shared, Billing, Gateway, Appointment, Inventory, MedicalRecords, Notification, Patient, Staff) | Aucune modification demandée |
| `npx ng test --watch=false --coverage` (Dashboard) | 30 fichiers, **256 tests verts** ; couverture lignes 87,28 %, branches 76,55 % (seuils `angular.json` 86 / 73 respectés, non modifiés) |
| `npx ng lint` | « All files pass linting. » |
| `npx ng build` | Vert |

Couverture des solutions .NET (`.github/coverage-thresholds.json`) : non mesurée en local ; le code ajouté (garde d'audience, `IncludeXmlComments`) est couvert par les nouveaux tests, aucun test n'est supprimé.

### Projets d'intégration à rejouer sous WSL (point d'arrêt 2)

- `Healthy.Billing.IntegrationTests` (`TestAuthenticationKitTests.Given_AuthorityConfigured_When_UsingTestScheme_Then_RolesHeaderDrivesAuthorization`, `AuthorizationModeTests` : authentification, `appsettings.json` modifié) ;
- les 6 autres projets `Healthy.<S>.IntegrationTests` des API (Appointment, Inventory, MedicalRecords, Notification, Patient, Staff : `appsettings.json` modifié, `AddSharedApiDefaults` modifié) ;
- `Healthy.Shared.Infrastructure.IntegrationTests` (Shared modifié ; aucun lien direct avec l'authentification).

**Résultat (orchestrateur, 30/11/2026, copie du dépôt sous WSL `~/hs-it`, Docker)** : `--filter "Category=Integration"` : Shared.Infrastructure 40/40, Billing 50/50, Patient 26/26, Staff 30/30, Inventory 24/24, Appointment 34/34, MedicalRecords 27/27, Notification 33/33 ; `Healthy.Gateway.slnx` (tous les tests) 19/19, y compris `Given_BackendsDown_When_GetHealthReady_Then_SameAnswerAsAggregatedHealth`, en échec sur le poste Windows uniquement parce que les services de l'utilisateur y répondaient. Fins de ligne CRLF rétablies par l'orchestrateur sur 5 fichiers réécrits en LF (`AuthenticationServiceExtensions.cs` et les 4 composants patients/staff).

### Écarts au plan (Task 2)

- **Step 2** : `GenerateDocumentationFile` réactivée dans `Healthy.Shared.Web.Tests.csproj` (voir ci-dessus) ; le test s'exécute sans Docker dans un projet de tests unitaires, non dans un projet d'intégration d'API.
- **Step 5** : signature de `httpErrorDetail` modifiée (service Transloco en second paramètre) ; `title` non affiché pour les statuts mappés ; export `HTTP_ERROR_EN` ajouté aux utilitaires de test.
- **Step 6** : correction dans le chargeur HTTP de l'application (limite consignée) ; neutralisation du spec du fil d'Ariane conservée (le chargeur factice du spec échoue volontairement).
- Aucun autre écart ; aucune route, aucun événement ni dépendance ajoutés.
