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
| D16 | Montage du volume PostgreSQL corrigé pour les images 18+ (`docker-compose.yml`), vérifié sous WSL ; procédure de recréation du volume local dans le runbook | Utilisateur, 30/11/2026 (constat du rejeu DLQ, Task 4) |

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
| Task 1 : trace, glossaire et outillage | Steps 1, 3 et 3 bis faits ; **Step 2 (glossaire) validé par l'utilisateur le 30/11/2026** ; Step 4 : constats fournis par l'utilisateur le 01/12/2026 (voir ci-dessous) |
| Task 2 : correctifs reportés de l'itération 07 et Swagger (D11, D12) | Steps 1 à 9 faits (voir « Avancement Task 2 ») ; tests d'intégration verts sous WSL (30/11/2026) ; point d'arrêt 2 soumis à l'utilisateur |
| Task 3 : README racine | Steps 1 et 2 faits (voir « Avancement Task 3 ») ; point d'arrêt 3 soumis à l'utilisateur |
| Task 4 : documents `docs/` | Steps 1 à 3 faits, rejeu DLQ réussi sous WSL (voir « Avancement Task 4 ») ; point d'arrêt 3 soumis à l'utilisateur |
| Task 5 : README des composants | Steps 1 à 4 faits (voir « Avancement Task 5 ») ; point d'arrêt 4 soumis à l'utilisateur |
| Task 6 : commentaires XML de `Healthy.Shared` (D7) | Steps 1 à 3 faits (voir « Avancement Task 6 ») ; CS1591 : 172 avant, 0 après ; point d'arrêt 5 soumis à l'utilisateur |
| Task 7 : commentaires XML de `Healthy.Gateway` | Fait (voir « Avancement Tasks 7 à 10 ») ; point d'arrêt 6 |
| Task 8 : commentaires XML de `Healthy.Patient` | Fait (voir « Avancement Tasks 7 à 10 ») ; point d'arrêt 6 |
| Task 9 : commentaires XML de `Healthy.Staff` | Fait (voir « Avancement Tasks 7 à 10 ») ; point d'arrêt 6 |
| Task 10 : commentaires XML de `Healthy.Billing` (D13) | Fait (voir « Avancement Tasks 7 à 10 ») ; CS1573 Billing : 8 avant, 0 après ; point d'arrêt 6 |
| Task 11 : commentaires XML d'`Healthy.Inventory` | Fait (voir « Avancement Tasks 11 à 14 ») ; point d'arrêt 7 |
| Task 12 : commentaires XML de `Healthy.MedicalRecords` | Fait (voir « Avancement Tasks 11 à 14 ») ; point d'arrêt 7 |
| Task 13 : commentaires XML d'`Healthy.Appointment` (D13) | Fait ; CS1573 Appointment : 17 avant, 0 après ; point d'arrêt 7 |
| Task 14 : commentaires XML de `Healthy.Notification` et `Healthy.E2E` | Fait ; point d'arrêt 7 |
| Task 15 : contrôle global, relecture et clôture | Fait : Step 1 (voir « Avancement Task 15 ») ; Step 2, recette jouée OK le 01/12/2026 ; Step 3, revues 1 et 2 de fin d'itération traitées ; Step 4, bilan (voir « Bilan final et clôture ») |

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

**Réponses de l'utilisateur** :

- **01/12/2026, constats 1 à 3 bis (itération 06)** : l'itération 06 **n'est pas publiée** : ni images GHCR, ni attestation/SBOM vérifiés, ni pré-version `v0.1.0-rc.1`. Conséquence pour le bilan : chantier 6 et itération 06 restent **non clos** (validations D16 à faire), à reporter comme tels.
- **01/12/2026, constat 4 (CT-03-006)** : jamais joué ; l'utilisateur le joue pendant la séance de recette de l'itération 08 (section « Rattrapage : CT-03-006 » du cahier `recette/iteration-08.md`, avec les adaptations dues aux itérations 07 et 08). **Joué OK le 01/12/2026** : itération 03 et chantier 3 clos.
- **01/12/2026, constat 5 (CI de l'itération 04)** : CI de la PR #7 **verte** (constat de l'utilisateur) ; 5.A.1 à 5.A.6 peuvent passer à ✅ au bilan.
- **01/12/2026, CI de la PR de l'itération 08** : **verte** (constat de l'utilisateur), après les correctifs `cross-spawn` (audit), montage PostgreSQL (D16) et autorisations gitleaks. Le job `e2e` vert vaut vérification de la pile complète avec PostgreSQL 19 jusqu'au `/health` de la Gateway (point laissé à la CI au point d'arrêt 3).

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

## Avancement Task 3 : README racine (8.1, 8.3)

`README.md` entièrement en français (532 lignes avant, 493 après : les tableaux d'événements dupliqués sont remplacés par un renvoi vers le catalogue ; le reste est traduit et vérifié). Méthode : D4, chaque affirmation technique relue contre le code ou la configuration ; aucune ligne de code modifiée. Ancres internes créées pour les renvois des autres documents : `#démarrage-rapide-première-installation`, `#résilience-de-la-messagerie-nouvelles-tentatives-et-idempotence`, `#découverte-de-services-et-topologie`, `#liste-de-contrôle-production-et-déploiement`.

### Affirmations corrigées (ancien, nouveau, preuve)

| Point | Ancien | Nouveau | Preuve |
| --- | --- | --- | --- |
| 8.3.8 (lignes 35, 178, 185) | « Angular 19, **PrimeNG** 19, **PrimeIcons**, **@primeuix/themes** (Aura), **@ngneat/transloco** » | Angular 22 (standalone, sans Zone, `OnPush`), Angular Material et CDK, Material Symbols auto-hébergées, `keycloak-js`, `@jsverse/transloco` 8, Vitest ; renvoi vers l'ADR 0002 et `docs/FRONTEND_ARCHITECTURE.md` | `Healthy.Dashboard/package.json` ; `app.config.ts` (`provideZonelessChangeDetection`, `MAT_ICON_DEFAULT_OPTIONS`) ; `angular.json` (`outlined.css`, `runner: vitest`) ; aucun `changeDetection` explicite dans `src/app` (OnPush par défaut d'Angular 22, note de l'itération 07, D23) |
| Prérequis Node | « Node.js LTS » | Node.js 24 | `.github/workflows/ci.yml` (`node-version: 24`, jobs `frontend`, `quality`, `audit`) ; `Healthy.Dashboard/Dockerfile` (`node:24-alpine`) ; aucun `.nvmrc` suivi par git |
| Prérequis SDK | « .NET 10 SDK or later » | SDK .NET 10 fixé par `global.json` (10.0.403, `rollForward: latestFeature`) | `global.json` |
| 8.3.1 | Notification consomme « e.g. PatientCreated, InvoiceCreated, AppointmentCancelled, AppointmentCompleted » ; trois tableaux dupliquant le catalogue (publiés, consommés ou non, consommateurs) | Notification consomme **huit** événements ; renvoi vers le catalogue (§ 2.1, 2.2, 3, 4, 5) ; un seul tableau de synthèse des effets chez les consommateurs | Catalogue § 2.2 (abonnements 4 à 11 : Notification) |
| 8.3.2 | Garanties décrites sans publisher confirms, sans claim « en cours », sans copie `mandatory` ; tableau « Retries + DLQ » | Section « Résilience de la messagerie » complète : connexion paresseuse, outbox, confirmations, bail, files `.retry` par palier, `x-retry-count`, DLQ, claim en cours, magasin durable, défauts de `OutboxProcessor` (`BatchSize` 50, `IntervalSeconds` 5, `LeaseSeconds` 60, `MaxPublishAttempts` 0) ; renvoi vers catalogue § 5 et runbook | `RabbitMQMessagePublisher.cs` (`CreateChannelOptions(publisherConfirmationsEnabled: true…)`, `mandatory: false`) ; `RabbitMQIntegrationEventConsumerHost.cs` (`mandatory: true`, `x-retry-count`, `x-last-error`, empreinte SHA-256 du corps, `healthy.dlx`) ; `IntegrationEventConsumerOptions.cs` ; `OutboxProcessorOptions.cs` ; `ProcessedMessageOptions.cs` |
| 8.3.3 | « Command and query handlers are wrapped by a decorator pipeline (Logging, Validation, Retry) » | Commandes : Logging, Validation, Retry, handler ; requêtes : Logging, Validation, handler (pas de Retry) ; arité 2 des handlers ; `FromServicesResolutionTests` ; nouvelle section « Pipeline CQRS à décorateurs » | `CqrsServiceCollectionExtensions.cs` (liste des `TryDecorate`, commentaire XML) ; `CLAUDE.md` |
| 8.3.4 | « Unit Tests : `dotnet test` » (à la racine ; `healthy.slnx` ne contient aucun projet de tests) ; « Integration Tests : `cd Healthy.Patient; dotnet test` » (lance aussi les tests unitaires, sans le filtre `Category=Integration`) | Section Tests à quatre familles (unitaires, architecture, intégration, E2E) plus Dashboard, avec les commandes de `CLAUDE.md`, Docker sous WSL, seuils de couverture | `healthy.slnx` (projets d'API et `Healthy.Shared.Web` seulement) ; arborescence `Healthy.*/tests/` ; `.github/workflows/ci.yml` (jobs `backend`, `integration`, `frontend`, `e2e`) ; `Healthy.E2E/README.md` |
| 8.3.7 | Authentification sans mention de l'audience ; « `[Authorize(Roles = "...")]` » | `Authentication:Audience` obligatoire dès que `Authority` est renseignée (échec au démarrage sinon), déjà déclarée à `healthy-api` dans les `appsettings.json` ; mode Development inchangé ; renvoi vers `docs/SECURITE.md` § 5 ; liste des politiques et matrice **retirées** du README (renvoi) | `AuthenticationServiceExtensions.cs` (Task 2) ; `Healthy.*/src/*.Api/appsettings.json` (`"Audience": "healthy-api"`) ; `docs/SECURITE.md` § 5 |
| Swagger (D12) | « use the backend's Swagger for full docs » | Descriptions issues des commentaires XML (`IncludeXmlComments` des fichiers `Healthy.*.xml`), relayées par la Gateway sans modification | `ApiDefaultsExtensions.cs` ; `SwaggerExtensions.cs` de la Gateway (relais de `/swagger/v1/swagger.json`) |
| Compose « full » et CI | Section « full » déjà française, sans lien vers la CI | Puce ajoutée sur la CI et renvoi vers `docs/CHAINE_CI_CD.md` | `docs/CHAINE_CI_CD.md`, `ci.yml` |
| Production, variable d'environnement de cluster | `GATEWAY__REVERSEPROXY__CLUSTERS__PATIENT-API__DESTINATIONS__DEFAULT__ADDRESS` | `ReverseProxy__Clusters__patient-api__Destinations__default__Address` | `docker-compose.full.yml` (lignes 128 à 130) ; aucun préfixe d'environnement dans `Healthy.Gateway/src/Healthy.Gateway/Program.cs` |
| Migrations (démarrage détaillé) | « Repeat for Staff, Billing, Inventory, MedicalRecords, Appointment » (Notification omise) | Notification ajoutée | Bloc du démarrage rapide (7 services) ; `docker/migrations/run-migrations.sh` |
| Structure | Dossiers `docker/` et `Healthy.Tools/` absents ; sous-projets de Shared incomplets | Ajoutés | Arborescence du dépôt ; `Healthy.Shared/src` (Domain, Application, Infrastructure, IntegrationEvents, Web, HealthChecks) |
| Production, migrations | « do not rely on auto-migrate at startup unless… » | Les API n'appliquent pas les migrations au démarrage ; le job `migrations` du compose « full » en est un exemple | `git grep "Migrate()\|MigrateAsync"` : aucun résultat dans `Healthy.*/src` |

Conservé tel quel après vérification : ports et URL des services (`launchSettings.json`), routes de la Gateway et valeurs par défaut (`appsettings.json`, `CircuitBreakerOptions.cs`), santé et sondes (`HealthCheckExtensions.cs`, `ApiDefaultsExtensions.cs`), limitation de débit (`RateLimitingServiceCollectionExtensions.cs`), `ApplicationRetry` (`ApplicationRetryOptions.cs`, 3 et 500), noms des méthodes du builder de consommateur (`IntegrationEventConsumerBuilder.cs`), sept bases (`docker/postgres/init.sql`).

### Retiré ou marqué

- **Retiré** : tableau des 16 événements publiés, tableau « consommés ou non » et « Résumé » (dupliquaient le catalogue, 8.3.1) ; liste des politiques par API et matrice (dupliquaient `docs/SECURITE.md`).
- **À confirmer (non revérifié, conservé comme indication)** : « attendre environ 30 secondes » après `docker compose up -d` (durée non mesurée ; les health checks du compose font référence) ; « API : CRUD REST des rendez-vous (voir le README du service) » (contenu du README d'Appointment vérifié à la Task 5) ; descriptions Swagger « rédigées en français » (vrai pour les commentaires déjà traduits ; l'ensemble le sera à la fin des Tasks 6 à 14).
- **Constat hors périmètre** : `docker compose up -d` échoue sur un **volume neuf** (voir « Step 2 : rejeu » ci-dessous et `docs/RISKS_AND_IMPROVEMENTS.md`) ; le démarrage rapide du README suppose un compose fonctionnel. Aucune modification de `docker-compose.yml` (aucune ligne de code ne change dans ces tâches) : décision à prendre par l'orchestrateur.

### Liens (Step 2)

71 liens relatifs et ancres des quatre fichiers (README et les trois documents de `docs/`) vérifiés par un script local jetable (cibles et ancres Markdown calculées comme GitHub, hors blocs de code, sauf les liens placés dans l'arborescence du README) : **0 lien cassé**.

### Contrôle de langue

`pwsh docs/realisation/scripts/controle-anglais.ps1 README.md` : **sortie vide, code 0** (147 lignes signalées avant). Aucune exception ajoutée pour le README.

## Avancement Task 4 : documents `docs/`

Volumes (lignes avant, après) : `docs/RUNBOOKS.md` 224, 246 ; `docs/RISKS_AND_IMPROVEMENTS.md` 100, 56 ; `docs/FRONTEND_ARCHITECTURE.md` 201, 139.

### `docs/RUNBOOKS.md` (8.3.6)

Sections anglaises traduites (RabbitMQ : console, ligne de commande ; processeur de l'outbox ; migrations ; Gateway), sections françaises vérifiées. Corrections :

| Ancien | Nouveau | Preuve |
| --- | --- | --- |
| `x-last-error` d'un échec définitif « commence par le code d'erreur (`[Validation] …`) » | Contient le code entre crochets (`… : [Validation] …`) | **Rejeu du 30/11/2026** : `x-last-error` = « Failed to create draft invoice for appointment 3333…: [Validation] Patient ID is required. » |
| `Timestamp` toujours présent | Posé par le producteur, absent d'un message publié à la main | `RabbitMQMessagePublisher.cs:217` ; rejeu |
| `traceparent` toujours présent | Présent si le message d'origine le portait | Rejeu (message publié sans `traceparent`) |
| « Quatre migrations de l'itération 02 » | « Cinq migrations » (`InvoiceAppointmentIdUnique`, `RegistrationRecordUnique`, `AddProcessedIntegrationMessages` MedicalRecords et Notification, `AddNotificationSourceEventId`) | Dossiers `Migrations/` de Billing, MedicalRecords, Notification |
| Options de l'outbox sans défauts | `BatchSize` 50, `IntervalSeconds` 5, `MaxPublishAttempts` 0 ; aucune clé dans les `appsettings.json` | `OutboxProcessorOptions.cs` ; `git grep OutboxProcessor -- "*appsettings*.json"` : aucun résultat |
| Identifiants RabbitMQ : `RABBITMQ_DEFAULT_USER` / `RABBITMQ_DEFAULT_PASS` | `RABBITMQ_USER` / `RABBITMQ_PASSWORD` (`.env`, compose) | `docker-compose.yml`, `.env.example` |
| Liens vers des ancres anglaises du README | Ancres françaises du nouveau README | Vérification de liens |

Vérifié et conservé : noms des files `.retry` par palier (`.retry.5000ms`, `.30000ms`, `.120000ms`, observés sur RabbitMQ lors du rejeu), `x-message-ttl`, DLX `healthy.dlx`, `MaxRetryCount` 3, `x-dotnet-pub-seq-no` (en-tête ajouté par le client RabbitMQ aux copies confirmées, observé), troncature de `x-last-error` à 1 000 (`MaxLastErrorLength`), bail de l'outbox (`LockedUntilUtc`, `LockedBy`, `FOR UPDATE SKIP LOCKED`, `MarkFailedAsync` conditionné à `LockedBy`, messages « Lease guard »), options `ProcessedMessages:*` et leurs défauts, ports hôte du compose « full », variables `DASHBOARD_*`, utilisateur `e2e-admin`, variables de `run-migrations.sh`.

**Ajout** : sous-section « Équivalent par l'API HTTP de la console » (trois appels `curl`, ceux effectivement rejoués) ; exemple Docker `docker exec healthy-rabbitmq rabbitmqctl …` (conteneur nommé par `docker-compose.yml`).

### `docs/RISKS_AND_IMPROVEMENTS.md` (8.3.5, D5)

Réécrit en registre des risques **restants** au 30/11/2026, avec renvoi vers `docs/PLAN_DE_TRAVAIL.md` (backlog dont 5.C.4). **Retirés** (traités) : lignes « Addressed » (ProblemDetails, `ToObjectResult`, délais de la Gateway, lot de l'outbox, déploiement OpenTelemetry, métriques, intégration, runbooks) ; sensibilité de la sonde de santé (sonde `/health/live`, `MapGatewayHealthEndpoints`) ; validateurs (règle d'architecture 5.A.5, `ConventionRules.EveryCommandAndQueryHasValidator`) ; migrations `AddOutboxTraceContext` (présentes pour les 6 producteurs) ; dépendances (job `audit`, Dependabot) ; `Nullable` (`Directory.Build.props`). **Conservés, chacun vérifié** :

| Risque | Preuve |
| --- | --- |
| Valeurs par défaut de développement versionnées | `Healthy.*/src/*.Api/appsettings.json` (`Password=postgres`), `.env.example`, `docker-compose.yml` (`admin`, `start-dev`) |
| Realm de développement | `docker/keycloak/realm-healthy.json` (`e2e-admin`) |
| CORS permissif par défaut | `CorsServiceCollectionExtensions.cs` ; `appsettings.json` de la Gateway (`AllowAnyOrigin: true`) ; aucune section `Cors` dans Billing |
| Limitation de débit locale à l'instance, sans en-têtes transférés | `RateLimitingServiceCollectionExtensions.cs` ; `git grep ForwardedHeaders` : aucun résultat |
| Données personnelles, ordre, DLX partagé, absence de version | Catalogue § 5 (« Limites complémentaires ») |
| Pas de supervision de la DLQ ni de l'outbox | `git grep "new Meter\|AddMeter" -- Healthy.Shared/src` : aucun résultat |
| `MaxPublishAttempts` à 0 | `OutboxProcessorOptions.cs` |
| Une facture par rendez-vous | Catalogue § 2.3 (D6) |
| Événements sans consommateur | Catalogue § 2.1 (huit) |
| Disjoncteur par cluster sans état exposé | `Healthy.Gateway/src/Healthy.Gateway/Resilience/` ; aucun endpoint |
| Readiness agrégée de la Gateway | `HealthCheckExtensions.cs` (503 si non `Healthy`) |
| Image PostgreSQL du compose | **Constaté le 30/11/2026** (rejeu DLQ) : voir ci-dessous |
| Aucune cible de déploiement, migrations non appliquées au démarrage | `docs/PLAN_DE_TRAVAIL.md` (chantier 6) ; `git grep "Migrate()"` : aucun résultat |
| Validations D16 de l'itération 06 | `docs/PLAN_DE_TRAVAIL.md` 6.9 et 6.10 |
| SQL brut limité à Shared (risque d'injection **écarté**, vigilance conservée) | `git grep "ExecuteSqlRaw\|SqlQueryRaw\|FromSqlRaw"` : uniquement `Healthy.Shared.Infrastructure` (outbox, magasin d'idempotence, purge), noms de tables issus des métadonnées EF, valeurs paramétrées |
| Couverture de Shared à son seuil | `docs/CHAINE_CI_CD.md` (« Point de vigilance », 60 %) ; `.github/coverage-thresholds.json` |
| Test PKCE en navigateur, Dashboard partiel, `ProjectReference` | `docs/PLAN_DE_TRAVAIL.md` 5.C.4 ; `src/app/features/` (patients et staff) ; ADR 0001 |

### `docs/FRONTEND_ARCHITECTURE.md` (D14, REV-07-015)

**Réécrit** : le document de proposition générique (React, Vue, TanStack Query, Tailwind, PrimeNG, micro-frontends…) est remplacé par la description du Dashboard réel : principes, pile et versions, structure `core/` `layout/` `features/` `shared/ui/` `testing/`, intercepteurs (`gatewayBaseUrlInterceptor`, jeton, corrélation) et ordre d'application, configuration d'exécution (`environment*.ts`, `env.js`, variables `DASHBOARD_*`, `40-env.sh`), authentification `keycloak-js` (PKCE `S256`, `check-sso`), rôles et gardes (`authGuard`, `policyGuard`, `Policies`, `Roles`), Transloco (chargeur HTTP, échec absorbé, `httpErrorDetail`), interface (Material, `NotificationService`, `ConfirmService`, `TranslocoPaginatorIntl`), build, tests Vitest et seuils de couverture (`angular.json`), image Docker nginx, procédure d'ajout d'un écran, limites connues. Renvois vers l'ADR 0002, `docs/SECURITE.md`, `docs/CHAINE_CI_CD.md` et `Healthy.Dashboard/README.md` (dont le contenu sera mis à jour à la Task 5). Toutes les affirmations ont été vérifiées dans `Healthy.Dashboard/` (fichiers cités dans le document). Mentions de PrimeNG conservées : deux, uniquement pour renvoyer à l'ADR 0002 (historique).

### Step 2 : rejeu de la procédure « Rejouer un message de la DLQ »

**Environnement.** Docker n'est disponible que sous WSL. Des conteneurs `healthy-postgres`, `healthy-rabbitmq` et `healthy-keycloak` tournaient déjà sous WSL (ports 5432, 5672, 15672, 8080 occupés, probablement utilisés par les services du poste) : **ils n'ont pas été touchés** et aucun message n'y a été publié. Le rejeu a utilisé un projet Compose isolé (`-p hsreplay`), un fichier de surcharge **hors dépôt** (`~/hs-it-replay.yml` : ports hôte `55432`, `55672`, `56672`, sans `container_name`) et la copie `~/hs-it` du dépôt.

```powershell
wsl bash -lc 'rsync -a --delete --exclude bin --exclude obj --exclude node_modules --exclude .angular /mnt/c/Cheick/healthy/ ~/hs-it/'
wsl bash -lc 'cd ~/hs-it && docker compose -p hsreplay -f docker-compose.yml -f ~/hs-it-replay.yml up -d postgres rabbitmq'
```

**Constat 1 (défaut du compose, hors périmètre)** : `postgres` (image `postgres:19-alpine`, volume sur `/var/lib/postgresql/data`) s'arrête sur volume neuf avec « Error: in 18+, these Docker images are configured to store database data in a format which is compatible with "pg_ctlcluster" … there appears to be PostgreSQL data in: /var/lib/postgresql/data (unused mount/volume) ». Montée de 16 à 19 par Dependabot le 26/11/2026 (`f39ba91`). Contournement du rejeu (surcharge hors dépôt) : `image: postgres:16-alpine` (déjà présente localement). Corrigé ensuite par D16 (voir plus bas).

**Production d'un message en DLQ.** Migration de Billing (`dotnet ef database update` sur `HealthyBilling`, port 55432, dernière migration `AddAnnualNumberCounter`), puis API Billing lancée dans WSL (`dotnet run --no-launch-profile`, `ASPNETCORE_ENVIRONMENT=Development`, `ASPNETCORE_URLS=http://localhost:55170`, `ConnectionStrings__RabbitMQ=amqp://guest:guest@localhost:55672/`). Le consommateur déclare `billing.appointment.completed`, ses trois files `.retry.5000ms`, `.30000ms`, `.120000ms` et `.dlq`. Publication d'un message `appointment.completed` au `patientId` vide (échec définitif, `Validation`) par l'API HTTP de la console (`POST /api/exchanges/%2F/healthy.exchange/publish`, `message_id=1111…`) : `{"routed":true}`. Journal Billing : « Permanent failure processing integration event AppointmentCompletedIntegrationEvent (MessageId=1111…); moving it straight to the dead-letter queue without retry. … [Validation] Patient ID is required. » ; `billing.appointment.completed.dlq` = 1 message.

**Procédure suivie à la lettre** (console remplacée par les appels HTTP équivalents, voir l'ajout du runbook) :

| Étape du texte | Action | Résultat |
| --- | --- | --- |
| Inspecter (étapes 1 à 4) | `POST /api/queues/%2F/billing.appointment.completed.dlq/get` avec `ackmode: reject_requeue_true` | Corps lu ; en-têtes : `x-retry-count: 0`, `x-last-error: Failed to create draft invoice for appointment 3333…: [Validation] Patient ID is required.`, `x-dotnet-pub-seq-no: 1` ; `exchange: ""` et `routing_key: billing.appointment.completed.dlq` (copie publiée par l'exchange par défaut) ; `message_id: 1111…` ; **pas de `Timestamp` ni de `traceparent`** (message publié à la main). Liaison de la file principale : `healthy.exchange -> appointment.completed` (routing key d'origine retrouvée comme le texte l'indique). |
| Corriger la cause (étape 5, rejeu 2) | Corps corrigé : `patientId` non vide | — |
| Publier (rejeu 3) | `POST /api/exchanges/%2F/healthy.exchange/publish`, routing key `appointment.completed`, `message_id=1111…` (**d'origine**), `content_type=application/json`, aucun en-tête `x-retry-count` | `{"routed":true}` |
| Vérifier (rejeu 4) | Journal Billing ; base `HealthyBilling` | « Draft invoice created for completed appointment: InvoiceId=c9cd1905-… » ; table `Invoices` : 1 ligne (`PatientId` 4444…, `AppointmentId` 3333…, `Status` 0) ; `ProcessedIntegrationMessages` : `MessageId` 1111…, traité (`ProcessedAtUtc` renseigné) : **le `MessageId` d'origine a pu être republié**, le claim ayant été libéré par l'échec définitif, comme l'annonce le texte |
| Retirer la copie (rejeu 5) | `get` avec `ackmode: ack_requeue_false`, `count: 1` | `billing.appointment.completed.dlq` = 0 |
| Paragraphe d'idempotence | Republication du même corps et du même `MessageId` | Message acquitté sans second effet : toujours **1** facture (le journal montre l'`INSERT … ON CONFLICT` du magasin, pas de nouvelle création) |

**Résultat : succès, une correction apportée au texte** (`x-last-error` ne « commence » pas par le code d'erreur : le code figure entre crochets après le message ; voir le tableau du runbook), plus deux précisions (`Timestamp`, `traceparent` selon l'origine du message). Aucun autre écart entre le texte et le comportement.

**Nettoyage.** API Billing arrêtée ; `docker compose -p hsreplay down -v` (le volume `hsreplay_healthy_postgres_data` appartenait au seul projet `hsreplay`, créé pour le rejeu ; le volume `healthy_healthy_postgres_data` préexistant n'a pas été touché) ; 0 conteneur et 0 volume `hsreplay` restants ; `healthy-postgres`, `healthy-rabbitmq` et `healthy-keycloak` toujours en service ; `~/hs-it-replay.yml` et `~/billing-replay.log` conservés dans le répertoire personnel WSL. La copie `~/hs-it` reste en place (rsync à chaque point d'arrêt).

### D16 : correction du montage du volume PostgreSQL (complément du point d'arrêt 3)

- **Constat** : voir « Constat 1 » du rejeu DLQ ci-dessus : `docker compose up -d` échouait sur volume neuf (`postgres:19-alpine`, montage sur `/var/lib/postgresql/data`). L'utilisateur a choisi le 30/11/2026 de corriger le montage (D16).
- **Correctif** : `docker-compose.yml`, service `postgres` : `healthy_postgres_data:/var/lib/postgresql` (avec commentaire en français renvoyant à D16 et au runbook). Preuve du chemin : le message d'erreur de l'image recommande « a single mount at /var/lib/postgresql » ; aucune variable `PGDATA` n'a été nécessaire (vérification ci-dessous). `git grep -n "postgresql/data"` : seule occurrence de configuration, `docker-compose.yml` ; ni `docker-compose.full.yml` ni `.github/workflows/*.yml` (le job `e2e` utilise le compose) ne montent ce chemin ; les occurrences restantes sont des notes historiques.
- **Vérification sous WSL** (copie `~/hs-it` rsync à jour, projet isolé `hsverif`, surcharge hors dépôt `~/hs-it-verif.yml` qui ne décale que les ports ; conteneurs `healthy-*` intacts) :
  - `docker compose -p hsverif -f docker-compose.yml -f ~/hs-it-verif.yml up -d postgres` sur volume neuf : conteneur **healthy** ;
  - `pg_isready` : « accepting connections » ; `select version()` : **PostgreSQL 19.0** ; les sept bases `Healthy*` créées par `init.sql` ;
  - table `verif` créée dans `HealthyBilling`, `docker restart`, conteneur de nouveau healthy, `select x from verif` : **42** (données conservées) ;
  - `docker compose -f docker-compose.yml -f docker-compose.full.yml config` : sans erreur ;
  - nettoyage : `down -v` du seul projet `hsverif` ; 0 volume `hsverif` restant.
- **Non vérifié** : le démarrage de la pile « full » complète jusqu'au `/health` de la Gateway (construction de neuf images, durée disproportionnée pour un changement limité au volume de `postgres`) ; la CI (`e2e`) le fera sur la PR.
- **Documentation** : `docs/RUNBOOKS.md`, procédure « Montée de PostgreSQL 16 vers 18 ou plus : recréer le volume local » ; risque retiré de `docs/RISKS_AND_IMPROVEMENTS.md` ; le démarrage rapide du README n'y faisait pas allusion (inchangé).
- **Écart** : un fichier de configuration (`docker-compose.yml`) est modifié, hors des seuls `.md` ; décision D16 de l'utilisateur. Exception retirée du fichier d'exceptions : `in 18\+, these Docker images` n'est plus utilisée.

### Contrôle de langue et liens (Task 4)

- `controle-anglais.ps1` sur chacun des trois fichiers de `docs/` : **sortie vide, code 0**. Avant : RUNBOOKS 14, RISKS 33, FRONTEND_ARCHITECTURE 54 lignes signalées.
- Exceptions ajoutées à `controle-anglais.exceptions.txt` (2, avec chemin pour ne pas élargir) : `Failed to create draft invoice for appointment` pour `docs/RUNBOOKS.md` (message d'exception de l'API cité tel quel, D8) ; `in 18\+, these Docker images` pour `docs/RISKS_AND_IMPROVEMENTS.md` (message d'erreur de l'image PostgreSQL cité tel quel).
- Step 3 : liens relatifs et ancres des trois fichiers : voir « Liens (Step 2) » de la Task 3 ; **0 lien cassé**.
- Fins de ligne : CRLF conservées sur les fichiers modifiés (0 ligne LF seule), vérifié.

### Écarts au plan (Tasks 3 et 4)

- **README raccourci** (D4, plan : « peut être raccourci là où il duplique ») : tableaux d'événements remplacés par un renvoi au catalogue ; liste des politiques remplacée par un renvoi à `docs/SECURITE.md`.
- **Ajouts non listés au Step 1** : section « Pipeline CQRS à décorateurs » (8.3.3 demande de décrire le pipeline), sous-section « Équivalent par l'API HTTP de la console » du runbook (commandes réellement rejouées), mention de `Healthy.Tools` et `docker/` dans la structure.
- **Rejeu sous WSL** : projet Compose isolé et surcharge hors dépôt (ports et image PostgreSQL), parce que les conteneurs `healthy-*` du poste occupaient les ports et que `postgres:19-alpine` ne démarre pas sur volume neuf ; la console est atteinte sur `56672` au lieu de `15672` ; la console web n'a pas été manipulée, ses appels HTTP équivalents l'ont été.
- **Liens du runbook vers `Healthy.Gateway/README.md`** : ancres `#timeouts-gateway--backends` et `#configuration` vérifiées sur le README actuel de la Gateway ; **la Task 5 devra les conserver ou mettre à jour le runbook** si les intitulés changent.
- **Défaut du compose non corrigé** (constat 1) : décision à prendre hors itération 08 (aucune ligne de code ne change ici).

## Avancement Task 5 : README des composants (8.1, 8.3)

Méthode : chaque affirmation technique a été revérifiée contre le code (contrôleurs, `launchSettings.json`, `appsettings.json`, `docker-compose.full.yml`, `Program.cs`, domaine, `package.json`, `angular.json`, `src/`, tests E2E, `ci.yml`). Les README de services suivent un plan commun (rôle, structure, exécution, configuration, base de données et migrations, API avec politique, événements, tests) et renvoient aux documents de référence (catalogue des événements, `docs/SECURITE.md`, `docs/RUNBOOKS.md`) au lieu de les dupliquer. Aucun fichier de code n'est modifié.

### Livré par fichier (lignes avant, après)

| Fichier | Lignes | Contenu |
| --- | ---: | --- |
| `Healthy.Appointment/README.md` | 210, 107 | Modèle générique (« Planned Endpoints », « TBD ») remplacé par la description réelle : routes, statuts et transitions, événements publiés, ports |
| `Healthy.Billing/README.md` | 63, 104 | Traduit et complété : politique, `Billing:DraftInvoice:*`, événements publiés et consommés, tests |
| `Healthy.Inventory/README.md` | 66, 91 | Idem (`PATCH …/quantity`, `IsLowStock`) |
| `Healthy.MedicalRecords/README.md` | 63, 100 | Idem (consommation de `patient.created`, index unique `Registration`) |
| `Healthy.Patient/README.md` | 59, 91 | Idem (`PATCH …/last-activity`) |
| `Healthy.Staff/README.md` | 63, 94 | Idem (planning, `staffType`) |
| `Healthy.Notification/README.md` | 0 (créé), 100 | Nouveau : rôle, structure, routes, huit événements consommés, idempotence, politique `RequireStaffMember`, ports, tests, migrations |
| `Healthy.Gateway/README.md` | 48, 98 | Traduit et complété (septième route, santé, authentification, Swagger, configuration) ; `## Configuration` et `### Timeouts (Gateway → backends)` conservés |
| `Healthy.E2E/README.md` | 102, 79 | Traduit ; mode « processus hôte » retiré ; job `e2e` décrit |
| `Healthy.Dashboard/README.md` | 102, 106 | Réécrit (8.3.8, REV-07-015) |
| `Healthy.Tools/Anomysation/README.md` | 94, 127 | Traduit ; `--encoding` et validation de la configuration documentés ; reproductibilité marquée « à confirmer » |
| `README.md` (racine) | 493, 493 | Deux lignes : API d'Appointment (levée du renvoi vague) et filtre `staffType` de Staff |

### Affirmations corrigées (ancien, nouveau, preuve)

| Fichier | Ancien | Nouveau | Preuve |
| --- | --- | --- | --- |
| Appointment | « API endpoints will be documented here », huit routes « planned » (`PUT /{id}`, `DELETE /{id}` « Cancel », `GET /availability`) | Onze routes réelles : `GET {id}`, `patient/{id}`, `staff/{id}`, `date-range` (`startDate` et `endDate` obligatoires, `patientId` et `staffId` facultatifs), `POST`, `POST {id}/confirm`, `POST {id}/cancel`, `PUT {id}/reschedule`, `PUT {id}/notes`, `POST {id}/complete`, `POST {id}/no-show` ; ni `DELETE` ni `availability` | `AppointmentsController` (attributs `[Http*]`, `[Route]`, `[FromQuery]`) |
| Appointment | « Database (TBD - PostgreSQL/SQL Server) » | PostgreSQL, base `HealthyAppointment` | `appsettings.json` ; `Infrastructure/Migrations` |
| Appointment | « Ce service peut communiquer avec Patient, Staff, MedicalRecords » | Aucun appel sortant ; `PatientId` et `StaffId` ne sont pas validés auprès des autres services | Aucun `HttpClient` ni `AddHttpClient` dans `Healthy.Appointment/src` |
| Appointment | Ni événements ni politique | Six événements publiés par l'outbox, aucun consommé ; politique `RequireReceptionistOrAbove` | `Application/DomainEvents/Handlers/*` (`IOutboxWriter`) ; catalogue § 2.1 ; `[Authorize(Policy = …)]` |
| Appointment | Statuts non décrits | `Scheduled`, `Confirmed`, `Completed`, `Cancelled`, `NoShow` et transitions ; report refusé si annulé ou terminé ; 409 sur chevauchement | `AppointmentStatus.CanTransitionTo`, `Appointment.Reschedule`, handlers de création et de report (`Error.Conflict`), `ErrorResultExtensions` (Conflict vers 409) |
| Tous les services | Couches « Presentation » ; tests « Domain, Application, Api » | Couches `Api`, `Application`, `Domain`, `Infrastructure` ; six projets de tests (ajout de `Infrastructure.Tests`, `ArchitectureTests`, `IntegrationTests`) | Contenu de `Healthy.<Service>/src` et `tests` |
| Billing, Inventory, MedicalRecords, Patient, Staff | `dotnet test` nu | Commandes par solution avec les filtres `Category!=Integration`, `FullyQualifiedName~ArchitectureTests`, `Category=Integration` ; WSL renvoyé au README racine | `CLAUDE.md`, README racine (Tests) |
| Billing, Inventory, MedicalRecords, Patient, Staff | Aucune politique d'autorisation | Une politique par contrôleur : `RequireBillingStaff` (Billing), `RequireReceptionistOrAbove` (Patient, Staff, Inventory), `RequireMedicalRecords` (MedicalRecords) | `[Authorize(Policy = …)]` des contrôleurs ; `docs/SECURITE.md` § 2 (POL-003 à POL-005) |
| Billing, MedicalRecords | Événements consommés absents | Billing consomme `appointment.completed` et `appointment.cancelled`, MedicalRecords `patient.created` (files, effets, DLQ, idempotence) | `AddSubscription<…>` des `DependencyInjection.cs` ; catalogue § 2.2 et § 2.3 |
| Billing | Section `Billing:DraftInvoice` absente | `Billing:DraftInvoice:Currency` (`XOF`) et `DefaultAmount` (0) | `appsettings.json`, `DraftInvoiceOptions` |
| Billing | « `status` 0–3 » | Statuts nommés `Draft` (0), `Issued` (1), `Paid` (2), `Cancelled` (3) ; `page` et `pageSize` par défaut (1 et 20) | `InvoiceStatus`, `InvoicesController.GetList` |
| Billing, MedicalRecords | Contraintes d'unicité absentes | Une facture par rendez-vous ; un dossier `Registration` par patient (409 à la création) | Catalogue § 2.3 (index `IX_Invoices_AppointmentId_Unique`, `IX_MedicalRecords_PatientId_Registration_Unique`) |
| Patient | « `PAT-{Year}-{Sequence}` » | `PAT-{année}-{numéro sur 5 chiffres}` ; route `PATCH …/last-activity` | `CreatePatientCommandHandler` (`:D5`) ; `PatientsController` |
| Patient | Chaîne de connexion sans RabbitMQ ; Swagger « when running with https profile » | `ConnectionStrings:RabbitMQ` et `RabbitMQ:ExchangeName` présents ; Swagger servi en `Development` en HTTP comme en HTTPS (le profil de lancement n'ouvre Swagger que pour Inventory et MedicalRecords) | `Healthy.Patient.Api/appsettings.json` ; `launchSettings.json` (`launchUrl`) |
| Staff | Filtres peu détaillés | `search`, `staffType`, `role`, `page`, `pageSize` ; planning (`DayOfWeek` de 0 à 6, fin après début) ; `Department` obligatoire pour le personnel médical | `StaffController.GetList`, `StaffScheduleEntry.Create`, `Staff.Create` |
| Notification | README absent | Créé : liste avec `targetId` obligatoire (rejeté s'il est vide), politique `RequireStaffMember` (rôle `user` refusé), huit files, aucune publication (pas d'outbox) | `NotificationsController`, `GetNotificationsQueryValidator`, `AddSubscription<…>` (huit), aucun `IOutboxWriter` dans `Healthy.Notification/src` |
| Gateway | Six routes (Notification absente) | Sept routes, versionnées et non versionnées, dont `/api/notifications` vers `localhost:7013` | `appsettings.json` (`ReverseProxy`) |
| Gateway | Authentification, Swagger et circuit breaker non décrits | `/health` anonyme (503 si une sonde n'est pas saine), routes relayées soumises à la politique de repli (401 si anonyme), pas de RBAC à la Gateway, Swagger agrégé par `/swagger/docs/<cluster>.json`, valeurs par défaut du circuit breaker | `HealthCheckExtensions.WriteAggregatedResponseAsync`, `docs/SECURITE.md` § 4, `SwaggerExtensions`, `CircuitBreakerOptions` |
| Gateway | Délais d'attente | Inchangés (30 s, 10 s), plus la réponse 504 au délai d'activité | `appsettings.json` ; test E2E `Gateway_Timeout_WhenBackendSlow_Returns504` |
| E2E | Prérequis « Gateway et au moins l'API Billing » et mode « processus hôte » | Pile complète obligatoire : `/health` exige les sept backends `Healthy` et les tests de résilience exécutent `docker compose` sur `billing-api` | `GatewayE2ETests.Gateway_Health_Returns200_WithAllBackendsHealthy`, `GatewayResilienceE2ETests`, `ComposeRunner` |
| E2E | Jeton non situé | Jeton obtenu par le processus de test (fixture, *password grant* sur `e2e-admin`) ; ordre de lecture des réglages : variable `E2E__<nom>`, `appsettings.E2E.json`, défaut | `GatewayE2EFixture.Setting` et `RequestTokenAsync` |
| E2E | Idées de tests mêlées à la description ; `/swagger/docs/billing.json` | Section séparée « Pistes de tests supplémentaires » ; cluster `billing-api` | `appsettings.json` (identifiant de cluster) ; aucune de ces pistes dans `GatewayE2ETests` |
| E2E | Job CI non décrit | Job `e2e` : démarrage de la pile, attente de `/health` (450 s), tests en mode Keycloak, artefacts `trx-e2e` et `e2e-compose-logs` | `.github/workflows/ci.yml`, job `e2e` |
| Dashboard | PrimeNG (thème Aura), `@primeuix/themes`, PrimeIcons, `@ngneat/transloco` | Angular Material 22 et CDK, Material Symbols auto-hébergées, `@jsverse/transloco` 8 | `package.json` ; `angular.json` (styles) ; `app.config.ts` (`MAT_ICON_DEFAULT_OPTIONS`) |
| Dashboard | Tests et couverture non décrits | `ng test` sous Vitest sans navigateur, `--coverage`, `coverageThresholds` (lignes et branches) dans `angular.json`, jobs `frontend` et `quality` | `angular.json` (`@angular/build:unit-test`, `runner: vitest`) ; `ci.yml` |
| Dashboard | Notifications et paginateur PrimeNG ; « translate or map API error messages » en suite | `MatSnackBar` (`NotificationService`) ; messages principaux traduits (`httpError.*`, Task 2, AN-07-03), messages de l'API laissés en anglais (D8) | `notification.service.ts`, `http-error.util.ts`, `public/i18n/en.json` |
| Dashboard | Accueil « décrivant comment étendre l'application » | Accueil : santé de la Gateway, cartes d'indicateurs métier **espaces réservés**, texte de présentation ; routes `/patients`, `/patients/:id`, `/staff`, `/staff/:id`, `/access-denied` | `app.routes.ts`, `admin-dashboard.component.html`, `en.json` (`dashboard.kpi`) |
| Dashboard | Budgets, image et configuration d'exécution non décrits | Budgets du bundle initial (1,1 Mo et 1,5 Mo), `env.js` régénéré par `docker/40-env.sh` depuis `DASHBOARD_*` ; `env.example` précisé comme simple aide-mémoire | `angular.json`, `docker/40-env.sh`, `public/env.js`, `environment.ts` |
| Anomysation | `--encoding` absente ; `--output` non précisé pour `--dry-run` ; règles sans valeurs par défaut | `--encoding` documentée ; `--output` obligatoire même avec `--dry-run` ; validation de la configuration décrite ; `value` de `constant` (chaîne vide) et `scope` de `pseudonymise` (`<table>.<colonne>`) par défaut | `cli.py` (`required=True`), `config/loader.py` (`VALID_RULES`), `engine/rules/constant.py` et `pseudonymise.py` |
| Racine | Appointment : « CRUD REST des rendez-vous (voir le README du service) » ; Staff : « recherche, rôle et pagination » | Routes réelles d'Appointment avec lien ; « recherche, type, rôle et pagination » | `AppointmentsController` ; `StaffController.GetList` (`staffType`) |

### Retiré ou marqué « à confirmer »

- **Anomysation, reproductibilité de `fake_email` et `fake_name`** (marqué « à confirmer » dans le README) : le README annonçait « même graine, même sortie » pour toutes les règles. À la lecture, `faker_rules.py` initialise Faker avec `hash(...)` de Python sur une chaîne, salé par processus (`PYTHONHASHSEED`) : la reproductibilité de ces deux règles n'est pas garantie. **Non exécuté** : Python n'est pas installé sur ce poste (alias du Microsoft Store) ; l'affirmation vient de la lecture du code. À vérifier par l'utilisateur ou à corriger hors itération 08 (aucun code Python n'est modifié ici).
- **Retraits** : Appointment : sections génériques sans contrepartie (« Planned Endpoints », dépendances supposées, « Database Schema », « Deployment », « Troubleshooting », « Contributing », « License », « Contact », conseils de style de code) ; E2E : mode « processus hôte » (faux, voir ci-dessus) ; Dashboard : feuille de route par domaine, remplacée par le tableau des domaines sans écran.
- Aucune autre affirmation marquée « à confirmer ».

### Contrôle de langue et liens (Task 5)

- `controle-anglais.ps1` sur chacun des 11 fichiers (dix README modifiés plus Notification) : **sortie vide, code 0**. Avant : Appointment 48, E2E 37, Dashboard 34, Anomysation 11, Gateway 9, Inventory 7, Patient 7, MedicalRecords 5, Staff 5, Billing 4 lignes signalées. **Aucune exception ajoutée** à `controle-anglais.exceptions.txt`.
- **Notification** : le script ne lit que les fichiers suivis par git ; le fichier étant neuf, il a été contrôlé après `git add -N`, puis l'index a été rétabli par `git reset -q -- Healthy.Notification/README.md` (le fichier reste non suivi).
- **Liens (Step 4)** : script jetable hors dépôt (cibles `](…)` hors blocs de code et extraits en code ; existence du fichier ; ancre calculée selon les règles de GitHub : minuscules, ponctuation retirée, espaces en tirets) sur les 11 README, le README racine, `docs/RUNBOOKS.md` et `docs/FRONTEND_ARCHITECTURE.md` : **129 liens, 0 cassé**. L'ancre du runbook vers la Gateway (`#timeouts-gateway--backends`) et celle du README racine (`#configuration`) existent toujours.
- Fins de ligne : les onze README, le README racine, la note et le plan sont en CRLF dans l'arbre de travail (`w/crlf`).

### Écarts au plan (Task 5)

- **Intitulé de la Gateway** : l'intitulé conservé est `### Timeouts (Gateway → backends)`, sous `## Configuration`, comme avant (et non `##`) : l'ancre GitHub est identique ; le runbook n'est pas modifié.
- **README racine modifié** (deux lignes) : levée du renvoi vague d'Appointment (demandée), et filtre `staffType` de Staff constaté à la vérification.
- **Réduction de volume** : Appointment passe de 210 à 107 lignes et E2E de 102 à 79 : contenu générique ou obsolète retiré (D4), sans perte d'information vérifiable.
- **Constat hors périmètre** : `docs/events/catalogue-evenements.md` (§ 2.3, contrainte MedicalRecords) cite la route `POST /api/v1/medical-records` ; la route réelle est `/api/v1/medicalrecords` (`MedicalRecordsController`, Gateway). Non corrigé ici (le catalogue n'est pas dans la liste de la Task 5) : à corriger dans un lot sur `docs/`.
- `docs/PLAN_DE_TRAVAIL.md` (tableau d'avancement des README) non modifié : consolidation prévue à la Task 15.

### Correction du catalogue (orchestrateur)

Constat de l'implémenteur : `docs/events/catalogue-evenements.md` (§ 2.3, contrainte MedicalRecords) citait `POST /api/v1/medical-records` ; la route réelle est `/api/v1/medicalrecords` (`MedicalRecordsController`, `[Route("api/v{version:apiVersion}/[controller]")]`). Corrigé par l'orchestrateur au point d'arrêt 4 (un mot, sans effet sur le contrat des événements).

## Avancement Task 6 : commentaires XML de `Healthy.Shared` (8.2, D7)

### Livré

- **Traduction (Step 1)** : 153 fichiers `.cs` suivis de `Healthy.Shared` portent des `///` (1 833 lignes mesurées avant intervention, `src/` et `tests/`, hors migrations). **103 fichiers modifiés** (50 étaient déjà conformes au glossaire) ; le diff compte **325 lignes `///` supprimées ou remplacées et 520 ajoutées** (soit 195 lignes de plus, dont la documentation des 172 membres du Step 2). Aucune ligne hors `///` n'a changé dans les `.cs` (contrôle ci-dessous : vide).
- **Méthode** : correspondances ligne à ligne (fichier, numéro de ligne, nouveau texte) appliquées par un script jetable hors dépôt qui ne remplace que des lignes `///` entières et conserve BOM et fins de ligne ; les 172 insertions du Step 2 utilisent les numéros de ligne relevés dans la sortie du compilateur. Une passe de normalisation lexicale, limitée au texte hors balises et hors `<c>`, harmonise 55 lignes déjà françaises avec le glossaire : « gestionnaire » en « handler » (hors « gestionnaire d'exceptions », § 6 point 1), « publisher » en « producteur », « store » en « magasin », « consumer host » en « hôte consommateur », « dispatcher » en « répartiteur », « unit of work » en « unité de travail ».
- **Termes conservés** (glossaire § 2) : outbox, DLQ, exchange, routing key, handler, pipeline, payload, claim, middleware, health check, retry, gateway ; balises et références (`<see cref>`, `<paramref>`, `<typeparamref>`, `<inheritdoc/>`, `<c>`) inchangées.
- **CS1591 (Step 2), mécanisme retenu dans le `Directory.Build.props` racine** : `CS1591` reste dans le `NoWarn` commun ; un `PropertyGroup` conditionnel le retire pour les seuls projets de production `Healthy.Shared.*` :

  ```xml
  <PropertyGroup Condition="$(MSBuildProjectName.StartsWith('Healthy.Shared')) And !$(MSBuildProjectName.EndsWith('Tests')) And !$(MSBuildProjectName.EndsWith('.Testing'))">
    <NoWarn>$(NoWarn.Replace('CS1591', ''))</NoWarn>
  </PropertyGroup>
  ```

  Le commentaire D4 du props est mis à jour (en français) ; `CS1573` reste dans le `NoWarn` (retrait à la Task 15, D13). Il n'y a pas de props dans `Healthy.Shared/`.
- **Membres publics documentés (172)** : propriétés et constantes de `Result`, `Error`, `Entity`, `PagedResult<T>`, `Policies`, `Roles`, `OutboxMessage`, des événements d'intégration (dont `MedicalRecordCreated/UpdatedIntegrationEvent`, sans résumé de type auparavant), constructeurs, `Equals`/`GetHashCode`/opérateurs, `IUnitOfWork.SaveChangesAsync`, `StopAsync`/`Dispose` de l'hôte consommateur, intercepteur d'audit, etc. Deux implémentations d'interface (`EfCoreOutboxStore.ClaimPendingAsync`, `ApplicationRetryPipeline.ExecuteAsync`) utilisent `<inheritdoc />` ; les autres ont un texte propre (rôle, valeur par défaut, invariant, exception levée).

### Mesures

| Mesure | Avant | Après |
| --- | --- | --- |
| `dotnet build Healthy.Shared/Healthy.Shared.slnx --no-incremental`, avertissements `CS1591` (dédupliqués par membre) | 172 | **0** |
| Autres avertissements de la solution Shared | 0 | 0 |
| Marqueurs anglais signalés par `controle-anglais.ps1 Healthy.Shared` | 201 lignes (69 fichiers) | **0** |

### Reformulations notables (anglais imprécis ou inexact corrigé)

- `Healthy.Shared.Domain/Common/Entity.cs` : « Gets or sets » sur des propriétés à setter `protected` devenu « Obtient » ; ajout de « (UTC) » (les dates sont posées avec `DateTime.UtcNow`) ; `Delete` et `Restore` précisent qu'ils renseignent `DeletedAt` et mettent à jour `UpdatedAt`.
- `Healthy.Shared.Application/Pagination/PagedResult.cs` : « 0 when TotalCount is 0 » incomplet ; `TotalPages` vaut aussi 0 quand `PageSize` n'est pas strictement positif (le code le teste).
- `Healthy.Shared.Application/Common/IMessagePublisher.cs` : « message queue » remplacé par la réalité (publication sur un exchange avec une routing key).
- `Healthy.Shared.Infrastructure/Middleware/GlobalExceptionMiddleware.cs` : le résumé ne disait pas que la réponse est toujours HTTP 500 et que le message et la pile de l'exception ne sont ajoutés qu'en Development ; précisé d'après le code.
- `Healthy.Shared.Infrastructure/RateLimiting/RateLimitingServiceCollectionExtensions.cs` : « PermitLimit is 0 » corrigé en « inférieur ou égal à 0 » (le code teste `<= 0`) ; valeurs par défaut (100 requêtes, 60 s) ajoutées.
- `Healthy.Shared.Domain/Common/Result{T}.cs` : `Then(Func)` et `Then(Action)` étaient décrits comme des opérations distinctes ; ce sont des alias de `Bind` et de `OnSuccess`, précisé avec `<see cref>`.
- `Healthy.Shared.Infrastructure/DomainEvents/DomainEventDispatcher.cs` (membre documenté) : la répartition par lot ignore les événements `null` avec un avertissement, d'après le code.
- `Healthy.Shared.Infrastructure/Messaging/RabbitMQMessagePublisher.cs` : « Uses Polly retry » précisé en stratégie de nouvelle tentative Polly ; `OutboxMessage.cs` : « Null = ligne libre » exprimé avec `<see langword="null"/>`.

### Vérification du lot

| Commande | Résultat |
| --- | --- |
| `dotnet build Healthy.Shared/Healthy.Shared.slnx --no-incremental` | 0 avertissement, 0 erreur (aucun `CS1591`, aucun nouvel avertissement par rapport à `d409f0d`) |
| `dotnet format Healthy.Shared/Healthy.Shared.slnx --verify-no-changes` | code 0, aucune sortie |
| `pwsh docs/realisation/scripts/controle-anglais.ps1 Healthy.Shared` | sortie vide, code 0 |
| `git diff -U0 -- "Healthy.Shared/*.cs"` filtré sur les lignes hors `///` | vide (0 ligne) |
| `dotnet test Healthy.Shared/Healthy.Shared.slnx --filter "Category!=Integration"` | Domain.Tests 51, Application.Tests 53, ArchitectureTests 45, Web.Tests 27, Infrastructure.Tests 145 : tous verts (321 tests) |
| `dotnet build Healthy.Billing/Healthy.Billing.slnx --no-incremental` | sur une copie temporaire hors arbre (les services de l'utilisateur verrouillent les binaires, MSB3027 dans l'arbre) : 0 avertissement, 0 erreur ; aucun `CS1591` hors Shared. Copie supprimée. |

Le script de contrôle n'a **pas** reçu de nouvelle exception (aucune occurrence légitime n'a été signalée dans Shared) ; `controle-anglais.exceptions.txt` est inchangé. Le mot « Task » dans « Itération 06, Task 3 » (identifiant de section du plan, non listé comme marqueur) est conservé.

### Écarts au plan (Task 6)

- Le texte de tâche annonce « 1 824 lignes » ; la mesure au 01/12/2026 avec `git grep` donne 1 833 lignes dans 153 fichiers (écart de quelques lignes selon le traitement des lignes `///` vides) : sans incidence.
- La première version du `PropertyGroup` conditionnel (`StartsWith('Healthy.Shared')` seul) retirait aussi `CS1591` pour les projets de tests (344 avertissements bruts au lieu de 172) ; la condition exclut désormais les projets dont le nom finit par `Tests` ou `.Testing`, conformément au plan (« les projets de tests ne sont pas concernés »).
- Les tests d'intégration ne sont pas relancés : seuls des commentaires ont changé, et le build, le format et les tests unitaires le confirment.

## Avancement Tasks 7 à 10 : commentaires XML de Gateway, Patient, Staff et Billing (8.2)

Les Tasks 7 à 14 partagent une seule liste de steps dans le plan (Step 1 : traduire ; Step 2 : vérification d'un lot XML). Elle couvre aussi Inventory, MedicalRecords, Appointment et Notification : **les cases du plan ne sont donc pas cochées** (solutions faites : Gateway, Patient, Staff, Billing ; restent Inventory, MedicalRecords, Appointment, Notification).

**Méthode** (identique à la Task 6) : extraction des blocs `///` de chaque fichier `.cs` suivi (`src/` et `tests/`, hors migrations), réécriture bloc par bloc, application par un script jetable hors dépôt qui ne remplace que des lignes `///` entières et conserve BOM et fins de ligne ; normalisation lexicale des blocs déjà français selon le glossaire (« gestionnaire » en « handler », « dépôt » en « repository », « dispatcher » en « répartiteur », « clé de routage » en « routing key », « charge utile » en « payload », « policy » en « politique d'autorisation », « store » en « magasin des messages traités »). Aucun fichier créé ; aucune ligne hors `///` modifiée ; BOM inchangés ; fins de ligne : après intervention, `git ls-files --eol` donnait `w/crlf` pour tous les fichiers modifiés sauf un `w/lf` (`ProducerExchangeConfigurationTests.cs`), remis en CRLF.

**Environnement** : les services de l'utilisateur tournent sur le poste et verrouillent les binaires (MSB3027 dans l'arbre) ; build, format et tests ont donc été exécutés sur une copie temporaire hors arbre (`robocopy` sans `bin`, `obj`, `.git`, `node_modules`, `Healthy.Dashboard`), supprimée à la fin. Le script de contrôle et le contrôle du diff sont exécutés dans l'arbre.

### Avancement Task 7 : Gateway

- **Livré** : 8 fichiers modifiés (sur 11 portant des `///`), 29 lignes `///` supprimées ou remplacées, 29 ajoutées. Les 3 autres (`Program.cs`, `GatewayAuthenticationTests.cs`, `GatewayHealthEndpointsTests.cs`) étaient déjà conformes.
- **Reformulations notables** :
  - `Extensions/SwaggerExtensions.cs`, `AddGatewaySwagger` : le résumé disait que la méthode « enregistre un endpoint qui relaie la spécification de chaque service » ; elle enregistre en réalité le client HTTP `SwaggerProxy` et le document `gateway` (l'endpoint est mappé par `MapGatewaySwaggerEndpoints`). Corrigé.
  - `MapGatewaySwaggerEndpoints` : précisé qu'il répond 404 pour un cluster inconnu et 503 si le service est injoignable (d'après le code).
  - `HealthCheckExtensions.AddBackendHealthChecks` : précisé qu'un cluster sans adresse ou dont l'URL est invalide est ignoré.
  - `CircuitBreakerOptions` : « half-open » rendu par « semi-ouvert », « connect timeout » par « délai d'attente de connexion ».
- **Vérification** : `dotnet build` 0 avertissement, 0 erreur ; `dotnet format --verify-no-changes` code 0 ; `controle-anglais.ps1 Healthy.Gateway` code 0, sortie vide ; diff hors `///` vide ; tests : `Healthy.Gateway.Tests` 18 verts sur 19.
- **Échec préexistant, sans lien avec le lot** : `GatewayHealthEndpointsTests.Given_BackendsDown_When_GetHealthReady_Then_SameAnswerAsAggregatedHealth` (attend 503, reçoit 200). Il échoue à l'identique sur une extraction de `HEAD` (`git archive`, sans modification) : il dépend de l'environnement du poste, pas des commentaires.

### Avancement Task 8 : Patient

- **Livré** : 47 fichiers modifiés (sur 55), 84 lignes `///` supprimées ou remplacées, 84 ajoutées.
- **Reformulations notables** :
  - `IPatientRepository.GetByIdAsync` : erreur `NotFound` précisée ; `GetByPatientNumberAsync` : résultat `null` (et non erreur) quand le numéro est inconnu (d'après `PatientRepository`).
  - `Infrastructure/DependencyInjection.cs` et `Application/DependencyInjection.cs` : le résumé générique « services » détaille ce qui est enregistré (base de données, unité de travail, outbox, repository, messagerie ; validateurs FluentValidation et handlers CQRS).
  - `PatientUnitOfWork` : formulation précisée (valider après avoir réparti les événements de domaine, en une seule transaction).
  - `Patient.Create` : `<param>` traduits ; le format `PAT-YYYY-NNNNN` devient `PAT-AAAA-NNNNN` dans la prose.
  - `PatientsControllerTests` : « Unit tests » précisé (handlers simulés avec Moq).
  - Blocs français harmonisés : « dépôt » en « repository » (`AnnualNumberCounter`), « gestionnaire » en « handler », « dispatcher » en « répartiteur », « clé de routage » en « routing key », « charge utile » en « payload », « writer » en `<c>EfCoreOutboxWriter</c>`.
- **Vérification** : build 0 avertissement ; format code 0 ; contrôle anglais code 0 ; diff hors `///` vide ; tests : Domain 8, Architecture 7, Application 64, Infrastructure 39, Api 23, tous verts (141).

### Avancement Task 9 : Staff

- **Livré** : 37 fichiers modifiés (sur 49), 77 lignes `///` supprimées ou remplacées, 77 ajoutées.
- **Reformulations notables** :
  - `StaffController` (liste) : « staff type (0=Medical, 1=NonMedical) » conservé en valeurs de code, filtres décrits (type de personnel, rôle).
  - `StaffScheduleEntry` : « Must be after StartTime » rendu avec `<c>StartTime</c>` ; `DayOfWeek` : 0 = dimanche à 6 = samedi (d'après `StaffScheduleEntry.Create`).
  - `Staff.Specialties` et `Schedule` (listes de support) : consigne d'accès en lecture seule rendue avec `<c>` ; « service staffing » en « effectifs des services ».
  - « staff member » rendu uniformément par « membre du personnel ».
  - Blocs français harmonisés comme pour Patient.
- **Vérification** : build 0 avertissement ; format code 0 ; contrôle anglais code 0 ; diff hors `///` vide ; tests : Domain 17, Application 47, Architecture 7, Api 30, Infrastructure 27, tous verts (128).

### Avancement Task 10 : Billing (D13)

- **Livré** : 39 fichiers modifiés (sur 58), 73 lignes `///` ajoutées pour 65 supprimées ou remplacées (soit +8 : les `<param>` de `Invoice.Create`).
- **CS1573 (D13)** : `Invoice.Create` ne documentait que `appointmentId` ; ajout de `<param>` pour `patientId`, `invoiceNumber`, `status`, `amount`, `currency`, `issueDate`, `dueDate` et `description` (contraintes et valeurs par défaut relevées dans le code : identifiant non vide, numéro obligatoire, montant non négatif et précision XOF, devise `XOF`, date du jour UTC).

  | Mesure | Avant | Après |
  | --- | --- | --- |
  | `dotnet build Healthy.Billing/Healthy.Billing.slnx --no-incremental -p:NoWarn=CS1591`, avertissements `CS1573` dans `Healthy.Billing` (dédupliqués) | 8 | **0** |

  La mesure « avant » est faite sur une extraction de `HEAD` (`git archive`). `CS1573` reste dans le `NoWarn` du props racine (retrait à la Task 15).
- **Reformulations notables** :
  - `CreateInvoiceCommandHandler` : « vrai si » rendu par `<see langword="true"/>`.
  - `AppointmentCancelledIntegrationEventHandler` : le brouillon annulé est celui lié à `AppointmentId` ; `AppointmentCompletedIntegrationEventHandler` : ligne anglaise et lignes françaises fusionnées en un résumé homogène.
  - `Application/DependencyInjection.cs` : mentionne aussi les options `DraftInvoiceOptions` (validées au démarrage), absentes du résumé anglais.
  - `AuthorizationModeTests` : « policies » en « politiques d'autorisation » ; `AppointmentCompletedIdempotencyTests` : « store en mémoire » en « magasin des messages traités en mémoire ».
- **Vérification** : build 0 avertissement ; format code 0 ; contrôle anglais code 0 ; diff hors `///` vide ; tests : Domain 19, Application 94, Infrastructure 20, Architecture 7, Api 18, tous verts (158). Les tests d'intégration ne sont pas relancés (seuls des commentaires changent).

### Exceptions du script de contrôle (Tasks 7 à 10)

Aucune exception ajoutée : `controle-anglais.exceptions.txt` est inchangé.

### Écarts (Tasks 7 à 10)

- Les cases à cocher des Tasks 7 à 14 ne sont pas cochées (liste de steps commune aux huit solutions).
- Le test `GatewayHealthEndpointsTests` cité ci-dessus échoue de manière préexistante dans l'environnement du poste.
- Les volumes annoncés (88, 294, 261, 357 lignes) ne sont pas recomptés à l'identique : les chiffres ci-dessus portent sur les lignes `///` effectivement modifiées.

## Avancement Tasks 11 à 14 : commentaires XML d'Inventory, MedicalRecords, Appointment et Notification (8.2)

**Méthode** : identique aux Tasks 7 à 10 (extraction des blocs `///` de chaque `.cs` suivi hors migrations, réécriture bloc par bloc, application par un script jetable hors dépôt qui ne remplace que des lignes `///` entières et conserve BOM et fins de ligne). Normalisation lexicale des blocs déjà français selon le glossaire : « gestionnaire » en « handler », « dépôt » (repository) en « repository », « dispatcher » en « répartiteur », « clé de routage » en « routing key », « charge utile » en « payload », « store en mémoire » en « magasin des messages traités en mémoire », « writer » en `<c>EfCoreOutboxWriter</c>`. Aucun fichier créé ; aucune ligne hors `///` modifiée ; BOM inchangés ; fins de ligne : tous les fichiers modifiés restent `w/crlf` (aucune remise en CRLF nécessaire).

**Environnement** : comme au lot précédent, les services de l'utilisateur verrouillent les binaires ; build, format et tests sont exécutés sur une copie temporaire hors arbre (`robocopy` sans `bin`, `obj`, `.git`, `node_modules`, `Healthy.Dashboard`) et, pour les mesures « avant », sur une extraction de `HEAD` (`git archive`). Les deux copies sont supprimées à la fin. Le script de contrôle et le contrôle du diff tournent dans l'arbre.

### Avancement Task 11 : Inventory

- **Livré** : 12 fichiers modifiés (sur 19 portant des `///`), 26 lignes `///` supprimées ou remplacées, 26 ajoutées.
- **Reformulations notables** : `InventoryItem.IsLowStock` : le résumé anglais disait « sous la quantité minimale » alors que le code teste `Quantity <= MinimumQuantity` ; devenu « inférieure ou égale à la quantité minimale (seuil de réapprovisionnement) ». `InventoryDbContext` : « base du stock », `IHasOutbox` en `<c>`. Handlers d'événements de domaine de test : routing key et payload (glossaire).
- **Vérification** : build 0 avertissement ; format code 0 ; contrôle anglais code 0 ; diff hors `///` vide ; tests : Domain 7, Application 46, Infrastructure 25, Architecture 7, Api 22, tous verts (107).

### Avancement Task 12 : MedicalRecords

- **Livré** : 7 fichiers modifiés (sur 20), 20 lignes `///` supprimées ou remplacées, 20 ajoutées.
- **Reformulations notables** : `PatientCreatedIntegrationEventHandler` : le résumé mêlait anglais et français (la phrase d'idempotence était déjà en français) ; fusionné en un résumé homogène. `PatientCreatedIdempotencyTests` : « store en mémoire » en « magasin des messages traités en mémoire ».
- **Vérification** : build 0 avertissement ; format code 0 ; contrôle anglais code 0 ; diff hors `///` vide ; tests : Domain 4, Application 57, Infrastructure 21, Architecture 7, Api 18, tous verts (107).

### Avancement Task 13 : Appointment (D13)

- **Livré** : 68 fichiers modifiés (sur 75), 162 lignes `///` supprimées ou remplacées, 180 ajoutées (soit +18 : les 17 `<param>` manquants du contrôleur (12) et de `Appointment.CreateAsync` (5), plus un résumé passé sur deux lignes).
- **CS1573 (D13)** :
  - contrôleur : `<param name="handler">` ajouté aux 11 actions (injecté par `[FromServices]`) et `<param name="request">` à `Cancel` (12) ;
  - `Appointment.CreateAsync` : `<param>` ajoutés pour `patientId`, `staffId`, `appointmentTime`, `conflictChecker` et `notes` (5) ; `code` conservé et traduit.

  | Mesure | Avant (extraction de `HEAD`) | Après |
  | --- | --- | --- |
  | `dotnet build Healthy.Appointment/Healthy.Appointment.slnx --no-incremental -p:NoWarn=CS1591`, avertissements `CS1573` (lignes uniques) | 17 (12 projet Api, 5 projet Domain) | **0** |

- **Reformulations notables** :
  - `IAppointmentRepository.AddWithCodeGenerationAsync` : le résumé anglais affirmait que le code est généré « de façon atomique dans une transaction pour éviter les conditions de concurrence » ; le code (`AppointmentRepository`) compte les rendez-vous du membre du personnel dans l'année, ajoute un, puis ajoute l'entité au contexte, sans transaction propre : l'enregistrement relève de l'unité de travail. Reformulé d'après le code.
  - `IAppointmentRepository.HasOverlappingAppointmentAsync` : précisé que les rendez-vous annulés ou en absence et le rendez-vous exclu ne comptent pas (le code les filtre).
  - `Appointment.GenerateCode` : motif `{YY}{StaffCode}{NumberInYear}` détaillé (année sur deux chiffres, numéro sur quatre chiffres complété par des zéros).
  - `AppointmentTime.CreateWithoutPastValidation` : « pour un report ou un enregistrement historique ».
  - Résumés de test : « Unit tests for … » en « Tests unitaires de … » ; `AppointmentsControllerTests` précise que les handlers sont simulés (Moq).
- **Vérification** : build 0 avertissement ; format code 0 ; contrôle anglais code 0 (après exception, voir plus bas) ; diff hors `///` vide ; tests : Domain 68, Application 114, Infrastructure 33, Architecture 7, Api 25, tous verts (247).

### Avancement Task 14 : Notification et E2E

- **Notification** : 32 fichiers modifiés (sur 41), 42 lignes `///` supprimées ou remplacées, 48 ajoutées (+6 : blocs mixtes fusionnés et résumés complétés).
  - **Reformulations notables** : `Application/DependencyInjection.AddApplicationServices` mentionne aussi les handlers d'événements d'intégration enregistrés ; `Infrastructure/DependencyInjection.AddInfrastructureServices` détaille ce qu'il enregistre (base de données, repository, idempotence des messages, abonnements aux événements d'intégration, d'après le code) ; handlers d'événements d'intégration : `<c>…IntegrationEvent</c>` en code, « crée une notification pour le patient » ; `NotificationDbContext` : bloc mixte anglais et français homogénéisé.
  - **Vérification** : build 0 avertissement ; format code 0 ; contrôle anglais code 0 ; diff hors `///` vide ; tests : Domain 4, Application 44, Infrastructure 7, Architecture 7, Api 3, tous verts (65).
- **E2E** : 0 fichier modifié (les 45 lignes `///` des 5 fichiers étaient déjà en français et conformes au glossaire). Build 0 avertissement ; format code 0 ; contrôle anglais code 0 ; diff vide. Les tests E2E exigent la pile complète : non lancés.

### Exceptions du script de contrôle (Tasks 11 à 14)

Une exception ajoutée dans `controle-anglais.exceptions.txt` : `Cannot write DateTime with Kind=Unspecified`, limitée à `Healthy.Appointment/tests/*` (citation littérale d'un message d'exception de Npgsql, bibliothèque tierce, dans le commentaire de `AppointmentRepositoryPostgreSqlTests`).

### Écarts (Tasks 11 à 14)

- Un premier filtre de sélection des blocs à traduire (mots anglais) a masqué des blocs ; les blocs restants ont été contrôlés par recherche des termes du glossaire à normaliser. Un seul cas résiduel a ainsi été corrigé (« store en mémoire », MedicalRecords).
- Le test `GatewayHealthEndpointsTests.Given_BackendsDown_When_GetHealthReady_Then_SameAnswerAsAggregatedHealth` échoue toujours sur ce poste (services de l'utilisateur actifs ; vert sous WSL) : voir Task 15.

## Avancement Task 15 : contrôle global (Step 1 uniquement)

Les Steps 2 à 4 (recette CT-08-001 à 005, relecture, bilan et statuts) ne sont pas faits ici.

- **`Directory.Build.props` (D13)** : `CS1573` retiré du `NoWarn` (`<NoWarn>$(NoWarn);CS1591</NoWarn>`) ; commentaire D4 mis à jour en français (CS1573 n'est plus ignoré ; CS1591 reste ignoré hors `Healthy.Shared.*` de production, D7).
- **Script de contrôle sur tout le dépôt** : `pwsh docs/realisation/scripts/controle-anglais.ps1` sans argument : sortie vide, **code 0**. Une seule exception ajoutée sur l'ensemble des Tasks 11 à 15 (voir ci-dessus) ; aucune occurrence nouvelle à traduire.
- **Toutes les solutions** (copie temporaire hors arbre, `dotnet build --no-incremental`, `dotnet format --verify-no-changes`, `dotnet test --filter "Category!=Integration"`) :

  | Solution | Avertissements (CS1591, CS1573, autres) | `dotnet format` | Tests unitaires et d'architecture |
  | --- | --- | --- | --- |
  | Shared | 0, 0, 0 | code 0 | Domain 51, Application 53, Architecture 45, Web 27, Infrastructure 145 : 321 verts |
  | Gateway | 0, 0, 0 | code 0 | 18 verts sur 19 (échec préexistant lié au poste, voir ci-dessous) |
  | Patient | 0, 0, 0 | code 0 | Domain 8, Application 64, Infrastructure 39, Architecture 7, Api 23 : 141 verts |
  | Staff | 0, 0, 0 | code 0 | Domain 17, Application 47, Infrastructure 27, Architecture 7, Api 30 : 128 verts |
  | Billing | 0, 0, 0 | code 0 | Domain 19, Application 94, Infrastructure 20, Architecture 7, Api 18 : 158 verts |
  | Inventory | 0, 0, 0 | code 0 | Domain 7, Application 46, Infrastructure 25, Architecture 7, Api 22 : 107 verts |
  | MedicalRecords | 0, 0, 0 | code 0 | Domain 4, Application 57, Infrastructure 21, Architecture 7, Api 18 : 107 verts |
  | Appointment | 0, 0, 0 | code 0 | Domain 68, Application 114, Infrastructure 33, Architecture 7, Api 25 : 247 verts |
  | Notification | 0, 0, 0 | code 0 | Domain 4, Application 44, Infrastructure 7, Architecture 7, Api 3 : 65 verts |
  | E2E | 0, 0, 0 | code 0 | non lancés (pile complète requise) |

  Aucun avertissement de compilation, toutes solutions confondues (donc aucun nouveau par rapport à `7222036`).
- **Échec connu** : `GatewayHealthEndpointsTests.Given_BackendsDown_When_GetHealthReady_Then_SameAnswerAsAggregatedHealth` (attend 503, reçoit 200) échoue sur ce poste tant que les services de l'utilisateur répondent (constat des points d'arrêt 2 et 6, vert sous WSL) ; non corrigé, hors périmètre.
- Les tests d'intégration ne sont pas relancés : seuls des commentaires et la propriété MSBuild `NoWarn` changent.

### Avis GHSA-ghv9-86vm-4v8m sur `cross-spawn` (orchestrateur, 01/12/2026)

- **Constat** : le job `audit` de la CI échoue sur un avis **critique** publié vers le 29/11/2026 (`cross-spawn` `>=7.0.0 <7.1.0`, injection de commande sous Windows lors du lancement de fichiers batch). `cross-spawn@7.0.6` est une dépendance transitive de développement d'`eslint@10.15.0` (`^7.0.6`) ; il n'est pas embarqué dans l'application. Avis extérieur à l'itération (il touche aussi `develop`).
- **Correctif** : `npm update cross-spawn` dans `Healthy.Dashboard` : 7.0.6 → 7.1.2, seul `package-lock.json` change (version, URL, intégrité) ; aucune exception d'audit ajoutée (la règle impose de corriger quand un correctif existe).
- **Vérifications** : `npm audit` : 0 vulnérabilité ; `ng test --watch=false --coverage` : 257 tests verts (30 fichiers) ; `ng lint` : propre ; `ng build` : réussi.
- **Commit séparé** proposé (`fix(deps)`), réutilisable dans une PR vers `develop` si l'utilisateur veut remettre `develop` au vert avant la fusion de l'itération.

### Job `gitleaks` en échec (orchestrateur, 01/12/2026)

- **Constats** (scan de tout l'historique, gitleaks 8.30.1) : (1) règle `curl-auth-user`, `docs/RUNBOOKS.md` lignes 72, 77 et 82, commit `d3e56ca` (point d'arrêt 3) : exemples `curl -u guest:guest`, identifiants RabbitMQ de développement par défaut ; (2) règle `generic-api-key`, `docs/realisation/implementation-notes/iteration-06.md` ligne 585, commit `1108b02` (itération 06, **antérieur** à l'itération 08) : nom de clé `Authentication:Disabled=true`, non couvert par l'autorisation existante (limitée à la revue de l'itération 02). Aucun vrai secret.
- **Correctifs** : runbook : `-u "${RABBITMQ_USER}:${RABBITMQ_PASSWORD}"` (variables du `.env` de la pile Docker) ; `.gitleaks.toml` : autorisation existante étendue à la note de l'itération 06 (même texte, condition AND chemin et texte) ; nouvelle autorisation limitée au commit `d3e56ca` ET au fichier `docs/RUNBOOKS.md` (l'historique publié n'est pas réécrit).
- **Vérification** : gitleaks 8.30.1 (archive à somme SHA-256 vérifiée, celle de `code-security.yml`) sous WSL, `gitleaks git --config .gitleaks.toml --redact --exit-code 1` sur une copie du dépôt avec l'arbre de travail commité localement : 231 commits, **aucune fuite**, code 0.
- **Second échec** (commit `4163b53`) : la puce « Constats » ci-dessus cite elle-même le nom de clé et n'était pas couverte (scan local lancé avant de l'écrire). Autorisation élargie aux fichiers `docs/realisation/**/*.md`, toujours limitée au texte exact `Authentication:Disabled=true` ; scan relancé **après** toutes les modifications, commit `4163b53` compris : 233 commits, aucune fuite, code 0.

### Passe d'intégration de clôture (orchestrateur, 01/12/2026)

Copie du dépôt sous WSL (`~/hs-it`, arbre de travail du point d'arrêt 7, Docker) : `--filter "Category=Integration"` : Shared.Infrastructure 40/40, Billing 50/50, Patient 26/26, Staff 30/30, Inventory 24/24, Appointment 34/34, MedicalRecords 27/27, Notification 33/33 ; `Healthy.Gateway.slnx` (tous les tests) 19/19, y compris le test de santé en échec sur le poste Windows. Aucun échec.

## Traitement de la revue 1 (fin d'itération)

Revue : [iteration-08-fin-revue-1.md](../revues/iteration-08-fin-revue-1.md). Arbitrage de l'orchestrateur (01/12/2026) : REV-08-001 à 008 corrigés, REV-08-009 et 011 consignés, REV-08-010 écarté.

**REV-08-001 : validation de l'audience figée.** Test ajouté dans `AuthenticationServiceExtensionsTests` : `Given_AuthorityAndAudience_When_Registering_Then_JwtBearerValidatesAudienceIssuerAndLifetime` (audience configurée avec des espaces, rognée ; vérifie `Audience`, `ValidateAudience`, `ValidAudience`, `ValidateIssuer`, `ValidateLifetime`). Le code étant déjà correct, pas de rouge initial ; contrôle par mutation, comme à l'itération 07 : avec `ValidateAudience = false` dans `AuthenticationServiceExtensions.cs`, la classe de tests passe à 1 échec sur 41 (`options.TokenValidationParameters.ValidateAudience`) ; fichier rétabli ensuite, 41 verts.

**REV-08-002 : repli de Transloco et nouvelles tentatives.** Comportement établi par des tests Vitest dans `transloco-app.config.spec.ts` avant toute correction de texte : quand seul le français échoue (500) et que l'anglais est servi, le libellé anglais s'affiche (`Given_OnlyFrenchFailsToLoad_When_RenderingTranslatedLabel_Then_EnglishFallbackLabelShown`, vert) ; quand toutes les langues échouent, la clé (`shell.signIn`) s'affiche (assertion ajoutée au test existant). La revue avait donc raison : `docs/FRONTEND_ARCHITECTURE.md` (§ 7) est corrigé en conséquence, ainsi que le commentaire de `transloco-http.loader.ts` ; la phrase de la Step 6 ci-dessus (« Les clés s'affichent alors à la place des libellés ») ne vaut que lorsque toutes les langues échouent. **Limite assumée** (suite de REV-07-018) : `catchError(() => of({}))` transforme l'échec en succès avant que Transloco ne le voie, donc ses nouvelles tentatives intégrées (`failedRetries`) ne se déclenchent plus, et la langue en échec n'est pas rechargée avant un rechargement de la page. Le correctif de REV-07-018 est inchangé (pas de `retry` ajouté).

**REV-08-003.** JSDoc de `gatewayBaseUrlInterceptor` traduit en français (`http-interceptors.ts`) ; seul ce commentaire est touché dans ce fichier.

**REV-08-004.** `<see cref="ProblemDetails.Extensions"/>` rétabli dans `ErrorResultExtensions.cs`, avec le texte français (« Le code de domaine est dans … (clé `"code"`) »).

**REV-08-005.** « Clé de routage » remplacé par « Routing key » (et « clé de routage » par « routing key ») dans les sept README de services. Glossaire, § 2 : phrase ajoutée, le catalogue des événements (document de référence antérieur) conserve « clé de routage », synonyme toléré ; catalogue non modifié.

**REV-08-006.** `README.md` : « file de messages en échec (dead-letter queue, DLQ) » à la première mention, puis « DLQ » ; « le producteur RabbitMQ (`RabbitMQMessagePublisher`) » ; `docs/RUNBOOKS.md:34` : « copié dans la DLQ ».

**REV-08-007 : volume PostgreSQL 16 réutilisé par PostgreSQL 19 (rejeu sous WSL).** Copie du dépôt dans `~/hs-it` (rsync), projet Compose isolé `hs-d16` : conteneur `hs-d16-postgres` (surcharge de `container_name`, port 55432), volume `hs-d16_healthy_postgres_data`, sans toucher aux conteneurs `healthy-*`. Étapes : (1) `docker run postgres:16-alpine` avec le volume sur `/var/lib/postgresql/data` et `docker/postgres/init.sql` ; création de la table `d16_proof` (une ligne) ; les 7 bases `Healthy*` sont créées ; arrêt et suppression du conteneur ; (2) `docker compose -p hs-d16 -f docker-compose.yml -f <surcharge> up -d postgres` avec le `docker-compose.yml` actuel (`postgres:19-alpine`, montage `/var/lib/postgresql`). **Constat** : le conteneur s'arrête aussitôt avec le code 1 (jamais `healthy`) ; journal : `Error: in 18+, these Docker images are configured to store database data in a format which is compatible with "pg_ctlcluster" (specifically, using major-version-specific directory names)…` puis `Counter to that, there appears to be PostgreSQL data in: /var/lib/postgresql`, avec renvoi à `pg_upgrade`. Il n'y a donc ni initialisation silencieuse d'un cluster neuf ni base vide : le refus est explicite et les anciennes données restent dans le volume. `docs/RUNBOOKS.md` (section « Montée de PostgreSQL 16 vers 18 ou plus ») reformulé d'après ce message. Nettoyage : `docker compose -p hs-d16 down -v` (le volume est supprimé avec le projet), fichiers temporaires retirés ; `healthy-postgres`, `healthy-rabbitmq`, `healthy-keycloak` et le volume `healthy_healthy_postgres_data` n'ont pas été touchés.

**REV-08-008.** `docs/realisation/README.md`, section « Iteration 08 » : glossaire validé le 30/11/2026, liens vers le cahier de recette et la revue, statut « Tasks 1 à 14 et Task 15 Step 1 réalisées… recette, constats D15 et bilan à faire » ; à mettre à jour de nouveau à la clôture (Task 15 Step 4).

**Revue 2 (contre-revue, corrections décidées par l'utilisateur le 01/12/2026).** REV-08-012 : « clé de routage » remplacé par « routing key » dans six `///` de Shared (`IOutboxWriter`, `MessagingTestNames`, `RabbitMqTestClient` x3, `OutboxTestData`) ; le commentaire `//` de `ConsumerRetryAndDlqTests.cs:172` n'est pas touché ; `git grep -n -i "clé de routage" -- "*.cs"` ne renvoie que lui. REV-08-013 : assertion de comptage ajoutée au test « seul le français échoue » (une seule requête `/i18n/fr.json`), verte : la phrase de `FRONTEND_ARCHITECTURE.md:103` sur l'absence de nouvelles tentatives est donc bien figée par le spec ; commentaire du spec reformulé. Revue : [iteration-08-fin-revue-2.md](../revues/iteration-08-fin-revue-2.md).

### Limites restantes

- **REV-08-009 : parité des images PostgreSQL rompue** (préexistant, montée Dependabot `f39ba91`). Le compose (développement local, pile « full », job `e2e`) utilise `postgres:19-alpine`, alors que `PostgreSqlFixture.Image` (tests d'intégration, job `integration`) reste sur `postgres:16-alpine` : la décision D4 de l'itération 00 (parité dev et test) n'est plus tenue. Aucun code modifié dans cette itération. À reprendre au backlog : aligner `PostgreSqlFixture.Image` sur la version du compose, ou épingler le compose.
- **REV-08-011 : message d'erreur HTTP non traduit sur le tableau de bord d'accueil** (préexistant). `formatHealthError` (`admin-dashboard.component.ts:96`) renvoie `HttpErrorResponse.message`, en anglais, pour tout statut autre que 0 (par exemple le 503 de `/health`), sans passer par `httpErrorDetail`. Hors du périmètre d'AN-07-03. À reprendre au backlog 5.C : utiliser `httpErrorDetail(err, this.transloco)`. À savoir pour CT-08-004 étape 3. **Corrigé le 01/12/2026 pendant la recette**, voir « Correctif REV-08-011 » ci-dessous.
- **REV-08-010 : écart écarté.** Échec isolé de `Healthy.Shared.Infrastructure.Tests` à une exécution de la revue, non reproduit (8 exécutions vertes) ; test probablement dépendant du temps, préexistant. À surveiller ; si l'échec réapparaît, relancer avec `--logger "trx"`, identifier le test et l'inscrire ici. Pendant ce traitement : 146 tests verts.

### Validations du traitement de la revue 1

- `dotnet test Healthy.Shared/Healthy.Shared.slnx --filter "Category!=Integration"` : Domain 51, Application 53, Infrastructure 146, Architecture 45, Web 27, tous verts ; `dotnet format Healthy.Shared/Healthy.Shared.slnx --verify-no-changes` : code 0.
- Dashboard : `npx ng test --watch=false --coverage` : 257 verts, couverture 87,61 % (statements), 76,55 % (branches), 87,28 % (lignes), seuils 86 / 73 tenus ; `npx ng lint` : propre.
- `pwsh docs/realisation/scripts/controle-anglais.ps1` sur tout le dépôt : code 0.
- Diff des `.cs` depuis `503b189` : hors fichiers de la Task 2 (`AuthenticationServiceExtensions`, `ApiDefaultsExtensions` et leurs tests), uniquement des lignes `///`.

## Correctif REV-08-011 pendant la recette (orchestrateur, 01/12/2026)

**Constat de l'utilisateur.** Pendant la recette, avec seuls Patient et Staff démarrés (prérequis de CT-08), la page d'accueil du Dashboard affiche `Http failure response for http://localhost:5160/health: 503 Service Unavailable`. Le 503 lui-même est attendu : la Gateway ne répond 200 sur `/health` que si toutes les sondes sont saines, et le corps de la réponse contient le détail par service (vérifié : `patient-api` et `staff-api` Healthy, les cinq autres Degraded). Deux défauts du Dashboard s'ajoutent : le message technique anglais d'Angular (REV-08-011, consigné plus haut en limite) et, non relevé par la revue, le **tableau des services masqué** alors que la réponse 503 le contient.

**Décision de l'utilisateur.** Corriger dans l'itération 08 plutôt que reporter au backlog 5.C.

**Correctif** (test rouge d'abord) :

- `gateway-health.service.ts` : un 503 dont le corps a la forme du `/health` agrégé (`status` texte, `entries` objet) est renvoyé comme un résultat, avec la latence ; toute autre erreur, ou un 503 sans ce corps, est propagée. Test `Given_DegradedBackends_When_GetHealthReturns503WithHealthBody_Then_ReturnsBodyWithLatency` (rouge : l'erreur était propagée) ; le test existant `Given_GatewayDown_When_GetHealth_Then_PropagatesError` (503 au corps texte) reste vert.
- `admin-dashboard.component.ts` : pour un statut autre que 0, `formatHealthError` passe par `httpErrorDetail(err, this.transloco)`. Test `Given_HttpError_When_RequestFails_Then_TranslatedStatusMessageIsShown` (rouge : `Http failure response for … 502 Bad Gateway`).
- La page affiche donc, Gateway dégradée, le statut global « Degraded » (pastille orange) et le tableau des sept services.

**Validations.** `npx ng test --watch=false --coverage` : 259 tests verts (30 fichiers), couverture 87,86 % (statements), 78,33 % (branches), 87,53 % (lignes), seuils tenus ; `npx ng lint` : propre. `npx prettier --check` signale ces fichiers, comme avant la modification (fins de ligne CRLF de l'arbre de travail) ; Prettier n'est pas un contrôle de la CI. Recette : CT-08-006 ajouté au cahier.

## AN-08-01 : longueurs maximales des formulaires Patient et Personnel (orchestrateur, 01/12/2026)

**Constat de l'utilisateur** (CT-08-003, étape 3). Avec un prénom très long, le formulaire Patient affiche la bordure rouge et le message « Obligatoire », et le bouton « Créer » reste grisé. Deux défauts préexistants : (1) chaque `mat-error` affiche toujours le même message, quelle que soit l'erreur, donc un dépassement de longueur est signalé comme un champ obligatoire ; (2) les limites du Dashboard (200 caractères) ne sont pas celles de l'API (100), si bien qu'un texte de 101 à 200 caractères n'est refusé que par l'API, avec un message en anglais. Le formulaire Personnel a les deux mêmes défauts.

**Décision de l'utilisateur** (option B) : corriger dans l'itération 08 en affichant un message de longueur traduit et en alignant les limites du Dashboard sur celles de l'API. Le formulaire Personnel est corrigé dans le même lot, pour le même défaut.

**Correctif** (tests rouges d'abord : 4 dans `patient-form.component.spec.ts`, 6 dans `staff-form.component.spec.ts`) :

- `PATIENT_FIELD_MAX_LENGTHS` et `STAFF_FIELD_MAX_LENGTHS` reprennent les limites de `CreatePatientCommandValidator`, `CreateStaffCommandValidator` et des validateurs de mise à jour : prénom, nom, rôle et service 100 ; e-mail 255 (contrôle ajouté, absent jusque-là) ; téléphone 50.
- Gabarits : message `patientForm.maxLength` ou `staffForm.maxLength` (« {{max}} caractères maximum » / « At most {{max}} characters ») quand l'erreur est `maxlength`, sinon le message existant (« Obligatoire » ou « E-mail invalide ») ; message de longueur ajouté sous le téléphone et le service, qui n'en avaient pas.
- Tests de limite : 100 caractères acceptés, 101 refusés.

**Effet sur la recette.** L'étape 3 de CT-08-003 ne peut plus atteindre l'API (le formulaire arrête 101 caractères) ; elle a été jouée et validée avant le correctif. Le refus dans le formulaire est vérifié par le nouveau cas CT-08-007 ; la restitution des messages de l'API (AN-07-01) reste vérifiée par l'étape 2 de CT-08-003 et par les tests de `http-error.util.spec.ts`.

**Validations.** `npx ng test --watch=false --coverage` : 271 tests verts (30 fichiers), couverture 87,93 % (statements), 78,33 % (branches), 87,6 % (lignes), seuils tenus ; `npx ng lint` : propre ; `npx ng build` : réussi.

## Bilan final et clôture (orchestrateur, 01/12/2026)

### Recette (Task 15, Step 2)

Séance de l'utilisateur du 01/12/2026, cahier [recette/iteration-08.md](../recette/iteration-08.md) :

| Cas | Résultat |
| --- | --- |
| CT-08-001 : connexion et listes sans variable d'audience (AN-07-09) | OK |
| CT-08-002 : démarrage refusé avec `Authority` sans `Audience` (AN-07-09) | OK |
| CT-08-003 : erreur de validation lisible (AN-07-01) | OK (message bilingue conforme à D8 ; étape 3 jouée avant AN-08-01) |
| CT-08-004 : messages traduits selon le statut (AN-07-03) | OK |
| CT-08-005 : descriptions Swagger en français (D12) | OK |
| CT-08-006 : santé dégradée affichée (REV-08-011, ajouté pendant la séance) | OK après correctif |
| CT-08-007 : longueurs maximales des formulaires (AN-08-01, ajouté pendant la séance) | OK après correctif |
| CT-03-006 : rattrapage de l'itération 03 (Keycloak réel) | OK |

Constats de la séance hors anomalie : le volume PostgreSQL local, créé avant D16, empêchait `healthy-postgres` de démarrer (procédure ajoutée à `environnement-recette-locale.md`) ; le 503 de `/health` de la Gateway est normal quand des services sont arrêtés.

### État constaté

| Point | État |
| --- | --- |
| Correctifs reportés de l'itération 07 (AN-07-01, 02, 03, 09, REV-07-018) et D12 | Livrés, test rouge puis vert ; recette OK |
| 8.1 : 14 fichiers Markdown, plus le README de Notification | Traduits et mis à jour (Tasks 3 à 5) |
| 8.2 : commentaires XML des 10 solutions | Traduits (Tasks 6 à 14) ; 0 CS1591 dans `Healthy.Shared`, 0 CS1573 partout |
| 8.3.1 à 8.3.8 | Corrigés (Tasks 3 à 5) ; rejeu DLQ réussi à partir du texte français |
| Script de contrôle `controle-anglais.ps1` sur tout le dépôt | Code 0 |
| Revue de fin d'itération | Revues 1 et 2 traitées (REV-08-001 à 013) |
| Anomalies de recette | REV-08-011 et AN-08-01 corrigées le 01/12/2026 |
| Tests | Unitaires verts sur toutes les solutions ; intégration verte sous WSL (passe de clôture) ; Dashboard 271 tests Vitest verts, seuils de couverture tenus |
| CI de la PR | Verte (constat de l'utilisateur, 01/12/2026), après les correctifs `cross-spawn`, D16 et gitleaks ; de nouveau verte avec les correctifs de recette et le commit de clôture (constat de l'utilisateur, 02/12/2026) |

### Constats D15 consolidés

| Constat | Effet sur le bilan |
| --- | --- |
| Itération 06 non publiée (images GHCR, attestation et SBOM, pré-version `v0.1.0-rc.1`, autres validations D16) | Itération 06 et chantier 6 **non clos** |
| CT-03-006 joué OK | Itération 03 et chantier 3 **clos** |
| CI de la PR #7 (itération 04) verte | 5.A.1 à 5.A.6 ✅ ; itération 04 **close** |
| CI de la PR de l'itération 08 verte, job `e2e` compris | 5.C.1 et 5.C.2 exécutés en CI ; pile complète vérifiée avec PostgreSQL 19 |

Statuts reportés dans `docs/PLAN_DE_TRAVAIL.md` (tableau de bord, chantiers 1 à 9, bilan final), `planning/README.md` et `docs/realisation/README.md`.

### Limites restantes à la clôture

- **Chantier 6 non clos** : les validations D16 de l'itération 06 sont à faire par l'utilisateur sur GitHub (liste dans la note de l'itération 06, « Décision de sortie »).
- **REV-08-009** : parité des images PostgreSQL rompue entre le compose (`postgres:19-alpine`) et `PostgreSqlFixture.Image` (`postgres:16-alpine`) ; au backlog.
- **REV-08-010** : échec isolé non reproduit de `Healthy.Shared.Infrastructure.Tests` ; à surveiller.
- **5.C.4** : test de connexion PKCE en navigateur, au backlog.
- **Messages de l'API en anglais** dans le Dashboard (D8) : leur traduction serait une évolution (messages localisés côté API ou traduction par code d'erreur), non demandée.
- **Prettier** signale les fichiers du Dashboard à fins de ligne CRLF ; il n'est pas un contrôle de la CI.

### Décision de sortie

| # | Condition (plan, « Critères d'acceptation ») | État |
| --- | --- | --- |
| 1 | Correctifs reportés prouvés par un test rouge puis vert ; démarrage sans variable d'audience, refus sans `Audience` ; PKCE au backlog | Fait |
| 2 | Descriptions `///` en français dans Swagger | Fait (CT-08-005) |
| 3 | 14 fichiers Markdown et README de Notification ; 8.3.1 à 8.3.8 ; plus de PrimeNG, Karma ni `@ngneat/transloco` hors historique ; liens internes valides | Fait |
| 4 | Rejeu DLQ à partir du texte français | Fait (Task 4) |
| 5 | Script de contrôle sans occurrence non justifiée | Fait |
| 6 | Diff C# des lots de traduction limité aux `///` et à `Directory.Build.props` ; 0 CS1591 (Shared), 0 CS1573 | Fait |
| 7 | Recette CT-08-001 à 005 jouée | Fait (et CT-08-006, 007) |
| 8 | Solutions vertes, formatage conforme, seuils de couverture tenus | Fait |

**Décision : itération 08 close le 01/12/2026.** Chantier 8 clos. Le bilan final des 9 chantiers est dans `docs/PLAN_DE_TRAVAIL.md`, section « Bilan final ».
