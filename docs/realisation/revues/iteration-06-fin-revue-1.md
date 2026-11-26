# Iteration 06 - Fin d'itération (taches 1 a 13) - Revue 1

**Base** : `d987cd0` ; périmètre : `git diff d987cd0`, soit les commits `e1341e5` (points d'arrêt 1 : Tasks 1 à 5 et 13), `4365624` (D23), `45a641d` (point d'arrêt 2 : Tasks 6 et 7), `b612727` (formatage), `1108b02` (point d'arrêt 3 : Tasks 8 et 9), plus l'arbre de travail non commité du point d'arrêt 4 (Tasks 10 à 12 : `images.yml`, `release.yml`, `cliff.toml`, `CHANGELOG.md`, `docs/CHAINE_CI_CD.md`, `docs/adr/`, `Healthy.Dashboard/Dockerfile`, `CLAUDE.md`, `README.md`, statuts, plan et note) · **Relecteur** : sous-agent relecteur · **Verdict** : Corrections requises

> Revue réalisée le 26/11/2026 sur la branche `iteration/06_industrialisation` (revue unique de fin d'itération).
>
> - **Périmètre** : plan `planning/iteration-06-industrialisation.md` (D1 à D17, Tasks 1 à 13, critères d'acceptation, décision de sortie) ; note `docs/realisation/implementation-notes/iteration-06.md` (D1 à D37, qui font foi) ; `CLAUDE.md` ; `README.md` ; `docs/events/catalogue-evenements.md` ; `docs/SECURITE.md` ; `docs/RUNBOOKS.md` ; `docs/CHAINE_CI_CD.md` ; `docs/adr/0001-shared-en-project-reference.md`.
> - **Décisions validées** (D18 à D37) : non remises en cause ; seule la conformité de l'implémentation à ces décisions est contrôlée.
> - **Numérotation** : points `REV-06-001` et suivants.

## Synthese

**Workflows (Tasks 8 à 11).** Les quatre workflows respectent D14 :

- `permissions: contents: read` à la racine et répété dans chaque job ; écritures limitées à `images.yml` `publish` (`packages: write`), à l'appel `images` de `release.yml` (`packages: write`) et au job `release` (`contents: write`) ; ni `id-token` ni `attestations` (D35) ;
- aucun `pull_request_target` ; toutes les actions sont épinglées par SHA complet avec la version en commentaire (seule exception : l'appel local `./.github/workflows/images.yml`) ;
- aucune expression `${{ github.* }}`, `steps.*` ou `inputs.*` interpolée dans un `run:` : `github.event.number`, `github.ref_name` et les sorties d'étapes passent par `env:` ou par des entrées `with:` ;
- outils tiers sans action tierce (D33, D37) : Semgrep et Trivy par image épinglée par digest, gitleaks et git-cliff par binaire de release dont la somme SHA-256 est vérifiée (`sha256sum --check`) **avant** extraction.

Les déclencheurs sont conformes :

- D11 : `images.yml` construit et scanne sans publier sur PR (filtre de chemins), publie sur `push` vers `develop` (`sha-<court>`, `develop`) et sur `workflow_call` (`X.Y.Z`, et `X.Y` hors pré-version) ;
- D33 : `code-security.yml` sur PR vers `develop` et `main`, chaque lundi et `workflow_dispatch` ;
- D36 : `release.yml` sur tag `v*.*.*`, contrôle SemVer, ascendance de `origin/main` et section `## [X.Y.Z]` de `CHANGELOG.md`, sans modifier le dépôt ;
- D37 : `publish` dépend de `scan` et ne s'exécute pas sur PR.

`docs/CHAINE_CI_CD.md` décrit fidèlement les quatre workflows. Deux réserves :

- l'affirmation « les couches publiées sont celles qui ont été scannées » dépend d'un succès de cache non garanti (REV-06-002) ;
- la procédure de release mélange deux branches (REV-06-004).

Les `ARG VERSION` / `REVISION` placés avant les `RUN` des Dockerfiles invalident le cache à chaque commit (REV-06-003).

**Scripts.** `check-audit.sh` échoue fermé dans tous les cas lus :

- rapport non reconnu ou absent (glob littéral) ;
- erreur npm (`{"error": …}` sans clé `vulnerabilities`) ;
- `problems` de niveau erreur de `dotnet list` ;
- exception expirée (comparaison ISO, valable jusqu'au jour inclus) ;
- ligne d'exception mal formée : ignorée, donc l'avis bloque.

`check-coverage.sh` échoue lui aussi fermé, mais sans message quand aucun rapport Cobertura n'existe : la sortie de ReportGenerator est jetée (REV-06-005).

**Code .NET (Tasks 2 à 5 et 13).**

- **Publisher (7.1).** Connexion, canal et exchange sont paresseux ; aucun `GetResult()` ne subsiste. `DisposeAsync` est sans interblocage : `CloseAsync` déclenche `ConnectionShutdownAsync` avec l'initiateur `Application`, qui sort avant le sémaphore.
- **Health check.** `RabbitMqHealthConnectionProvider` est asynchrone, borné à 5 s, rouvre la connexion si besoin et est libéré par le conteneur.
- **Consommateur (D18, D23).**
  - reprise par file unique (`_recoveries`), attente 1 s → 30 s ;
  - pas de recréation si la connexion est coupée (la récupération automatique du client s'en charge) ;
  - première tentative de démarrage bornée à 5 s, puis tâche de fond ;
  - un échec partiel ne duplique pas les abonnements (`_channels.ContainsKey`) ;
  - `StopAsync` attend la tâche de fond et les reprises.
- **XOF (D19, D20).** `"XOF"` est codé en dur aux 5 endroits prévus. La règle de rejet est appliquée par FluentValidation, par l'agrégat et par l'option du brouillon (`ValidateOnStart`).
- **Anomalies reportées et liveness.**
  - AN-05 : retrait de l'en-tête puis ajout ;
  - AN-06 : `"Patient"` ;
  - AN-07 : convertisseur entier ou nom, sortie toujours en entier ;
  - liveness (7.6) : `Predicate = _ => false` sur la Gateway et les API ;
  - compteur annuel (D21) : `INSERT … ON CONFLICT DO UPDATE … RETURNING`, initialisation dans la même instruction, repli InMemory.
- **Conventions.**
  - aucune nouvelle interface CQRS, donc `CqrsConventions` inchangé à juste titre ;
  - aucun gestionnaire d'événement de domaine ajouté ;
  - nommage `Given…When…Then` (avec ou sans `_`, deux styles déjà présents dans le dépôt).
- **Langue.** Quelques commentaires XML nouveaux ou modifiés sont en anglais (REV-06-007).

**Tests.** Aucun fichier de test supprimé (`git diff d987cd0 --diff-filter=D` vide). Les deux seules assertions retirées sont justifiées :

- `GetString()` devient `GetString()!` (CS8604) ;
- `Source.ShouldBe("MedicalRecords")` devient `"Patient"` (AN-06).

Les preuves du rouge sont consignées pour chaque correctif :

- publisher, health check, liveness, AN-05, AN-06 et AN-07 ;
- compteur : rouge constaté sous WSL sur le code d'avant ;
- D23 : rouge obtenu en rétablissant le `throw`.

Les E2E n'ont plus aucun `ShouldBeOneOf`, `Skip` ni retour anticipé. Les seuls `return` restants sont :

- la fixture en mode Development (pas de jeton à obtenir) ;
- la boucle d'attente de santé, qui asserte ensuite le statut 200.

Les tests de l'ancienne version (route versionnée, proxy Billing) sont fusionnés dans la théorie `Gateway_ProxiesToApi_WhenAuthenticated_Returns200Json`.

**Docker (Tasks 6, 7).**

- utilisateur non root partout (`$APP_UID`, `101` après `apk upgrade`) ;
- images de base et d'infrastructure épinglées par digest (D6, D30) ;
- `.dockerignore` exclut `.git`, les tests et les dossiers de documentation ;
- aucun secret réel : identifiants de développement par défaut (`postgres`, `guest`, `admin`, `e2e-dev-password`) documentés dans `RUNBOOKS.md`.

`docs/SECURITE.md` affirme toutefois encore que le realm ne définit aucun utilisateur (REV-06-001).

**Commit de formatage `b612727`.** 202 fichiers `.cs`, +366/−340 (+323/−297 en ignorant les espaces). Une fois les blancs retirés, chaque ligne supprimée réapparaît à l'identique parmi les lignes ajoutées : le multiensemble est équilibré, aucune ligne n'a d'occurrence impaire. Seuls l'ordre des `using`, l'indentation et le BOM changent. Aucun changement de comportement.

**Statuts.** Aucun document ne déclare l'itération close :

- `planning/README.md`, `docs/realisation/README.md` et `PLAN_DE_TRAVAIL.md` : « 🟡 … non close », 6.5 « ✅ évalué » seulement ;
- plan : Task 8 Step 5, Task 9 Steps 4-5, Task 10 Step 5, Task 11 Step 4 et Task 12 Step 4 non cochés ; les 12 critères d'acceptation sont non cochés ;
- note : « Décision de sortie (proposition, itération NON close) » liste les conditions D16.

Le tableau d'avancement de la note est en revanche périmé (REV-06-008).

**Validations rejouées par le relecteur** (poste Windows, arbre de travail non commité) :

| Commande | Résultat |
| --- | --- |
| `dotnet test Healthy.<S>/Healthy.<S>.slnx --filter "Category!=Integration"` (9 solutions) | Vert, **1288 tests, 0 échec, 0 ignoré** : Shared 316 (51 / 53 / 45 / 26 / 141), Gateway 19, Appointment 247, Billing 158 (19 / 94 / 20 / 7 / 18), Inventory 107, MedicalRecords 107, Notification 65, Patient 141 (8 / 64 / 39 / 7 / 23), Staff 128 (17 / 47 / 27 / 7 / 30) ; conforme aux décomptes de la note |
| `dotnet build Healthy.E2E/Healthy.E2E.slnx` | 0 avertissement, 0 erreur |
| `dotnet format Healthy.<S>/Healthy.<S>.slnx --verify-no-changes` (10 solutions, E2E comprise) | Code retour 0 pour les 10 |
| `git grep -nE "uses: [^@]+@(v[0-9]\|main\|master)" -- .github/workflows` | Vide |
| `git grep -nE "uses: " -- .github/workflows \| grep -vE "@[0-9a-f]{40} # v"` | Seul `uses: ./.github/workflows/images.yml` (appel local) |
| `git grep -n pull_request_target -- .github` | Vide |
| `git grep -n 'Version="' -- "*.csproj"` ; `git grep -n '<TargetFramework>' -- "*.csproj"` | Vides |
| Projets `*Tests` sans `coverlet.collector` | Seul `Healthy.E2E.Tests` (hors seuil de couverture, attendu) |
| `git show b612727` : lignes ± sans blancs, comptées (`sort \| uniq -c`) | Aucune ligne de compte impair : formatage pur |
| `dotnet reportgenerator "-reports:<dossier vide>/**/coverage.cobertura.xml" …` | Code 1, « No report files specified » sur la sortie standard (REV-06-005) |

Les passes d'intégration (264 verts) et E2E (23/23 dans les deux modes) de l'orchestrateur et de l'implémenteur n'ont pas été rejouées : aucun point de cette revue ne dépend de Docker.

Un point majeur (REV-06-001) et sept points mineurs (REV-06-002 à REV-06-008). Aucun point bloquant.

## Points

### REV-06-001 — `docs/SECURITE.md` affirme que le realm ne définit aucun utilisateur ; il définit désormais un administrateur de développement

**Gravite** : Majeur
**Emplacement** : `docs/SECURITE.md:22` ; `docker/keycloak/realm-healthy.json` (utilisateur `e2e-admin`, `credentials` `e2e-dev-password`, `realmRoles: ["admin"]`, mapper `healthy-api-audience`)
**Reference** : `CLAUDE.md` § Organisation (« Si le code diverge, corriger d'abord le contrat ») ; `docs/SECURITE.md:5` (realm cité comme source de vérité) ; plan Task 7 Step 3 (AN-08) ; axe 4 de la revue (identifiants de développement documentés uniquement)
**Constat** : `docs/SECURITE.md:22` dit : « Le realm ne définit aucun utilisateur (`"users": []`) ni rôle composite : les rôles sont attribués à la main ». Depuis `45a641d`, le realm importé par `docker compose` crée `e2e-admin`, rôle realm `admin`, mot de passe connu, *password grant* autorisé sur le client public `healthy-api`, et un mapper d'audience `healthy-api`.

Le document de sécurité, qui fait foi, est donc faux. Il passe sous silence le seul compte privilégié à mot de passe public du dépôt. Ce compte est documenté dans `docs/RUNBOOKS.md:159` et `Healthy.E2E/README.md:61`, mais pas dans le contrat de sécurité.

La réserve « uniquement pour le développement et les E2E » n'est écrite nulle part dans `SECURITE.md`. Rien n'interdit non plus d'importer ce realm hors développement.

`git diff d987cd0 --stat -- docs/SECURITE.md` est vide : le document n'a pas été touché par l'itération.
**Correction attendue** : mettre à jour `docs/SECURITE.md` (§ des rôles, ligne 22) :

- le realm de développement définit l'utilisateur `e2e-admin` (mot de passe de développement `e2e-dev-password`, rôle `admin`), destiné au développement local et aux E2E (AN-08) ;
- le client `healthy-api` porte un mapper d'audience `healthy-api` et autorise le *password grant* (`directAccessGrantsEnabled`) ;
- ce realm ne doit **jamais** être importé dans un environnement autre que le développement ; un environnement réel crée ses utilisateurs sans mot de passe connu et désactive le *password grant* ;
- rôles composites : toujours aucun.

Consigner la correction dans la note (section Task 7).
**Verification** :

- `grep -n '"users": \[\]' docs/SECURITE.md` ne renvoie rien ;
- `grep -n "e2e-admin" docs/SECURITE.md` renvoie la nouvelle mention ;
- la phrase « jamais importé hors développement » est présente.

**Decision** : A corriger

### REV-06-002 — « Scan avant publication » : l'image poussée n'est l'image scannée que si le cache GHA est trouvé

**Gravite** : Mineur
**Emplacement** : `.github/workflows/images.yml:72` (commentaire « the layer cache is reused by the publish job »), `:84-85` (`cache-to` du job `scan`), `:176-191` (`publish` reconstruit avec `cache-from` seulement) ; `docs/CHAINE_CI_CD.md:101-105`
**Reference** : D37 (« une image avec une vulnérabilité `CRITICAL` ou `HIGH` corrigeable n'est jamais poussée ») ; D12 ; plan Task 10 Step 3
**Constat** : `scan` et `publish` sont deux jobs, donc deux builders Buildx distincts. Le seul lien entre les couches scannées et les couches poussées est le cache `type=gha`, dans la même portée.

En cas d'absence du cache, `publish` reconstruit sans erreur, puis pousse une image qui n'a jamais été scannée. Trois causes possibles :

- éviction (quota de 10 Go par dépôt, alimenté par 9 portées `mode=max` contenant les couches du SDK, plus celles des PR) ;
- export en échec ;
- indisponibilité du service de cache.

Or le contenu de cette image peut différer :

- `RUN apt-get update && apt-get install curl` des images .NET ;
- `RUN apk upgrade` du Dashboard ;
- ces deux étapes tirent les paquets du jour.

`docs/CHAINE_CI_CD.md:105` présente l'identité des couches comme un fait (« les couches publiées sont celles qui ont été scannées »). La probabilité est faible : les deux jobs s'enchaînent dans la même exécution. Mais la garantie de D37 n'est pas tenue par construction.
**Correction attendue** (au choix, à consigner dans la note) :

- **Option a (recommandée).** Dans `publish`, avant `Build and push` :
  - construire avec `load: true` sur le **même** builder ;
  - lancer le même Trivy bloquant ;
  - pousser ensuite : le second build réutilise le cache local du builder, donc l'image poussée est celle qui vient d'être scannée dans le job.
- **Option b.** Après le push, scanner le digest publié (`trivy image <image>@<digest>`), en bloquant. Reformuler alors `CHAINE_CI_CD.md:105` : un échec signale a posteriori une image poussée sans scan identique.

Dans les deux cas, reformuler `CHAINE_CI_CD.md:105` et le commentaire `images.yml:72` pour décrire la garantie réelle.
**Verification** :

- `actionlint` sans erreur ;
- option a : dans `images.yml`, l'étape Trivy du job `publish` précède `Build and push` ;
- au premier run sur `develop` (D16), le journal de `publish` montre le tableau Trivy puis toutes les étapes `CACHED` dans `Build and push`.

**Decision** : A corriger, **option a** (arbitrage de l'orchestrateur, 26/11/2026)

### REV-06-003 — `ARG VERSION` / `ARG REVISION` déclarés avant les `RUN` de l'étape finale : cache invalidé à chaque commit

**Gravite** : Mineur
**Emplacement** :

- `Healthy.Billing/src/Healthy.Billing.Api/Dockerfile:15-16` puis `:22-24` ;
- même structure dans les 6 autres Dockerfiles d'API et `Healthy.Gateway/src/Healthy.Gateway/Dockerfile:15-16` / `:22-24` ;
- `Healthy.Dashboard/Dockerfile:13-14` puis `:21-22` (`RUN apk upgrade`).

`docker/migrations/Dockerfile:31-32` n'est pas concerné : aucun `RUN` ne suit.
**Reference** : D6 (« le digest rend le build reproductible ») ; D15 (cache des couches Docker) ; plan Task 6 Step 1
**Constat** : avec BuildKit, tout `RUN` qui suit un `ARG` reçoit la variable dans son environnement. Une valeur différente provoque donc un échec de cache à ce `RUN` et sur toutes les couches suivantes. `REVISION` vaut `github.sha` (`images.yml:83`, `:188`) et change à chaque commit. Conséquences :

- `apt-get update && apt-get install curl` (et `apk upgrade` pour le Dashboard), puis `COPY --from=build`, sont réexécutés à chaque construction, même sans changement de code ;
- le contenu système des images varie d'un commit à l'autre (paquets Debian ou Alpine du jour) ;
- le cache `type=gha` ne sert plus pour l'étape finale (D15).

Les étiquettes n'ont pas besoin d'être en tête : `LABEL` ne crée pas de couche.
**Correction attendue** : dans les 9 Dockerfiles publiés, déplacer `ARG VERSION`, `ARG REVISION` et le bloc `LABEL` **à la fin** de l'étape finale, juste avant `ENTRYPOINT` (ou `HEALTHCHECK` pour le Dashboard). Faire de même dans `docker/migrations/Dockerfile` par cohérence. Aucun autre changement.
**Verification** :

- `docker buildx build -f Healthy.Billing/src/Healthy.Billing.Api/Dockerfile --build-arg REVISION=a --load -t t:a .`, puis la même commande avec `REVISION=b` : la seconde affiche `CACHED` pour `RUN apt-get …` et `COPY --from=build` ;
- `docker inspect t:b --format '{{ index .Config.Labels "org.opencontainers.image.revision" }}'` vaut `b` ;
- même contrôle pour le Dashboard (`RUN apk upgrade` en `CACHED`).

**Decision** : A corriger

### REV-06-004 — Procédure de release : changelog généré sur `release/vX.Y.Z` mais PR ouverte depuis `develop`

**Gravite** : Mineur
**Emplacement** : `docs/CHAINE_CI_CD.md:141` (« Sur une branche `release/vX.Y.Z` issue de `develop`, générer le journal ») et `:148` (« Ouvrir une PR `develop` vers `main` (contenant le `CHANGELOG.md` à jour) ») ; `CLAUDE.md:46` (« dans la PR develop vers main ») ; note D36 (`iteration-06.md:52`)
**Reference** : D36 ; plan Task 11 Step 3 (procédure de release documentée)
**Constat** : suivie à la lettre, la procédure place le commit du changelog sur `release/vX.Y.Z`. Ce commit n'est jamais fusionné dans `develop`. La PR `develop` → `main` ne le contient donc pas, et le job `verify` de `release.yml` (`release.yml:45-48`) refuse le tag, faute de section `## [X.Y.Z]`.

L'échec est visible (fermé), mais la procédure documentée ne fonctionne pas telle quelle.
**Correction attendue** : choisir un seul chemin et l'écrire partout (`CHAINE_CI_CD.md` étapes 2 et 3, `CLAUDE.md:46`, D36 si sa formulation change) :

- **soit** PR `release/vX.Y.Z` → `develop` (changelog), puis PR `develop` → `main` ;
- **soit** PR `release/vX.Y.Z` → `main`, puis fusion de `main` dans `develop` après le tag.

**Verification** : `grep -n "release/v\|PR \`develop\` vers \`main\`" docs/CHAINE_CI_CD.md CLAUDE.md` décrit un chemin unique où le commit du changelog est un ancêtre du commit tagué de `main`.
**Decision** : A corriger

### REV-06-005 — `check-coverage.sh` : échec muet quand aucun rapport Cobertura n'est trouvé

**Gravite** : Mineur
**Emplacement** : `.github/scripts/check-coverage.sh:20-26` (`dotnet reportgenerator … > /dev/null`)
**Reference** : D31 ; plan Task 8 Step 1 ; axe 2 de la revue (fichiers absents)
**Constat** : sans fichier `coverage.cobertura.xml` dans `<results>`, ReportGenerator renvoie le code 1. Le seul message (« … found no matching files. No report files specified. ») part sur la sortie standard, que le script jette. `set -e` arrête le script avant le contrôle explicite de la ligne 29.

Exemples de causes : collecteur absent d'un nouveau projet de tests, chemin `--results-directory` modifié.

Résultat : le job `backend` échoue, ce qui est correct (pas de faux vert), mais sans annotation `::error::` ni explication. Preuve : `dotnet reportgenerator "-reports:<dossier vide>/**/coverage.cobertura.xml" "-targetdir:…" "-reporttypes:JsonSummary"` renvoie `exit=1` avec ce texte sur la sortie standard.

La note (`iteration-06.md:510`) annonce une « erreur explicite » pour une solution « sans données » ; c'est vrai seulement si des rapports existent mais ne couvrent aucun assembly retenu.
**Correction attendue** :

- avant l'appel à ReportGenerator, tester la présence d'au moins un rapport (`find "${results}" -name coverage.cobertura.xml -print -quit | grep -q .`) ;
- sinon, émettre `::error::No coverlet report (coverage.cobertura.xml) under ${results}` et `exit 1` ;
- rediriger la sortie de ReportGenerator vers un fichier affiché en cas d'échec, plutôt que vers `/dev/null`.

**Verification** : `bash .github/scripts/check-coverage.sh Staff <dossier vide> <sortie>` (WSL, `jq` disponible) affiche l'annotation `::error::No coverlet report…` et renvoie 1. Avec les résultats réels, le comportement est inchangé : seuil Staff à 88, succès.
**Decision** : A corriger

### REV-06-006 — `actions/checkout` sans `persist-credentials: false` dans des jobs qui exécutent des outils tiers

**Gravite** : Mineur
**Emplacement** :

- `.github/workflows/code-security.yml:30` : `semgrep`, dépôt monté dans l'image tierce par `-v "${GITHUB_WORKSPACE}:/src"`, `.git/config` compris ;
- `.github/workflows/code-security.yml:64` : `gitleaks` ;
- `.github/workflows/images.yml:57`, `:145` ;
- `.github/workflows/ci.yml:29`, `:64`, `:156`, `:174`, `:212`, `:250` ;
- `.github/workflows/release.yml:76`.

**Reference** : D14 (« la CI ne doit pas devenir le point d'entrée d'une attaque ») ; plan 6.11
**Constat** : par défaut, `actions/checkout` écrit le `GITHUB_TOKEN` du job dans `.git/config` du répertoire de travail, où il reste pendant tout le job. Deux cas l'exposent :

- l'image Semgrep (code tiers, épinglé mais non audité) reçoit ce fichier par le montage du dépôt ;
- les autres jobs exécutent `npm ci` et des builds dont les scripts de paquets ont accès au répertoire.

Les jetons n'ont que `contents: read` (ou `packages: write` dans `publish`, où il n'est pas utilisé par git). Le risque est donc limité à la lecture du dépôt privé, mais aucun de ces jobs n'a besoin de git authentifié après le checkout.

Seul `release.yml:28` (`verify`, qui fait `git fetch origin main`) en a besoin.
**Correction attendue** : ajouter `with: persist-credentials: false` aux checkouts listés (le job `gitleaks` garde `fetch-depth: 0`). Laisser `release.yml:28` tel quel, avec un commentaire indiquant que le `git fetch` en dépend.
**Verification** :

- `grep -c "persist-credentials: false" .github/workflows/*.yml` donne ci 6, code-security 2, images 2, release 1 ;
- `actionlint` sans erreur ;
- à la PR de test (Task 8 Step 5), les jobs restent verts.

**Decision** : A corriger

### REV-06-007 — Langue : commentaires XML nouveaux ou modifiés en anglais

**Gravite** : Mineur
**Emplacement** :

- `Healthy.Patient/src/Healthy.Patient.Infrastructure/Persistence/Configurations/AnnualNumberCounterConfiguration.cs:7`, idem Staff et Billing (`/// EF Core configuration of the annual number counter table (D21).`, fichiers nouveaux) ;
- `Healthy.Gateway/src/Healthy.Gateway/Middleware/CorrelationIdProxyTransform.cs:13` (résumé réécrit pour AN-05) ;
- `Healthy.Billing/src/Healthy.Billing.Application/IntegrationEvents/AppointmentCompletedIntegrationEventHandler.cs:16` (ligne modifiée, mi-anglais mi-français) ;
- `Healthy.Shared/src/Healthy.Shared.Infrastructure/Messaging/RabbitMQIntegrationEventConsumerHost.cs:681` (commentaire `//` réécrit pour D18).

**Reference** : `CLAUDE.md` § Conventions, Langue (« documentation, commentaires XML et notes en français pour tout code nouveau ou modifié »)
**Constat** : ces commentaires ont été créés ou réécrits par l'itération et restent en anglais. Le reste du code nouveau de l'itération est commenté en français.
**Correction attendue** : traduire ces 6 commentaires en français, sans changer les identifiants, les journaux ni les messages d'exception.
**Verification** :

- `git grep -n "EF Core configuration of the annual" -- "*.cs"` est vide ;
- `git grep -n "Adds a request transform\|Creates a draft invoice\|unacknowledged message on channel closure" -- "*.cs"` est vide ;
- `dotnet build` des solutions Patient, Staff, Billing, Gateway et Shared : 0 avertissement.

**Decision** : A corriger

### REV-06-008 — Note : avancement et consignes de commit périmés

**Gravite** : Mineur
**Emplacement** :

- `docs/realisation/implementation-notes/iteration-06.md:88-96` (Tasks 2 à 9 « à valider au point d'arrêt 1 / 2 / 3 ») ;
- `:461` (« Formatage initial … : à committer à part ») ;
- `:595` (« committer d'abord le formatage seul ») ;
- `:605` (« le commit de formatage est consigné et non committé »).

**Reference** : `CLAUDE.md` § Façon de travailler, règle 4 (décisions et écarts consignés dans la note) ; méthode de revue (note de réalisation à jour)
**Constat** : les points d'arrêt 1 à 3 ont été validés et commités (`e1341e5`, `4365624`, `45a641d`, `b612727`, `1108b02`), et le formatage est isolé dans `b612727` comme le demande D8. Pourtant la note :

- présente encore ces tâches comme « à valider » ;
- donne une consigne de commit déjà exécutée ;
- ne cite aucun de ces commits : `grep -n "e1341e5\|b612727\|1108b02" iteration-06.md` est vide.

Un lecteur ne peut pas relier les sections de la note aux commits relus.
**Correction attendue** :

- tableau « Avancement des taches » : « Fait, validé au point d'arrêt N (commit `…`) » pour les Tasks 1 à 9 ;
- `:461`, `:595`, `:605` : indiquer que le formatage est commité à part (`b612727`) ;
- ajouter une ligne de suivi de cette revue (REV-06-001 à 008 et leur traitement).

**Verification** :

- `grep -n "à valider au point d'arrêt [123]" docs/realisation/implementation-notes/iteration-06.md` est vide ;
- `grep -n "b612727" docs/realisation/implementation-notes/iteration-06.md` renvoie au moins une ligne.

**Decision** : A corriger

## Points verifies sans remarque

- **Task 2 (6.2, 6.3)** :
  - `Directory.Packages.props` centralise toutes les versions ; aucun `Version=` ni `<TargetFramework>` dans les `.csproj` ;
  - exceptions motivées (Gateway `RootNamespace`/`AssemblyName`, `Shared.Web` `OutputType`, `Shared.Testing` `IsTestProject`) ;
  - `Directory.Build.props` conforme à D3 et D4 : `WarningsAsErrors=nullable`, `NoWarn` CS1591 et CS1573 justifiés, `ContinuousIntegrationBuild` sous `GITHUB_ACTIONS` ;
  - `.editorconfig` racine sans `end_of_line` (justifié) ;
  - clé de cache NuGet sur `Directory.Packages.props` et `**/*.csproj` dans les 5 jobs .NET.
- **Task 3 (7.1, 7.7, D18, D23)** :
  - publisher paresseux, exchange déclaré une fois par canal, canal libéré si la déclaration échoue, `IAsyncDisposable` ;
  - sonde RabbitMQ asynchrone, `Degraded`, délai 5 s ;
  - consommateur conforme à D18 et D23 (voir Synthèse) ;
  - catalogue (§ DLQ, démarrage sans courtier, publisher) et `RUNBOOKS.md` mis à jour ;
  - tests unitaires et d'intégration nommés selon la convention, `MessagingTestNames`, aucun `healthy.exchange`.
- **Task 4 (7.5, AN-03, D19, D20)** :
  - `"XOF"` aux 5 endroits ;
  - `DraftInvoiceOptions` liée à `Billing:DraftInvoice`, validée au démarrage (devise, longueur, montant négatif, décimales XOF) ;
  - règle de précision appliquée en création et en modification (FluentValidation et agrégat), aucune migration nécessaire (constat exact : aucune valeur par défaut de colonne) ;
  - attendu `"USD"` → `"XOF"` justifié par D19.
- **Task 5 (7.6)** :
  - Gateway et API exposent `/health/live` (aucune sonde), `/health` et `/health/ready` (alias), anonymes ;
  - JSON agrégé de la Gateway inchangé ;
  - `HEALTHCHECK` des images sur `/health/live`.
- **Task 13** :
  - AN-05 : test Kestrel réel, valeur unique, rouge consigné ;
  - AN-06 : contrat du catalogue vérifié avant correction (producteur Patient) ;
  - AN-07 : convertisseur qui n'altère pas la sortie, cohérence avec les autres API consignée ;
  - compteur D21 : SQL paramétré (aucune concaténation), concurrence couverte par 3 tests d'intégration (10 créations simultanées), rouge constaté, migrations par service, procédure `RUNBOOKS.md`.
- **Task 6 (6.4)** :
  - 10 Dockerfiles multi-étapes (D27), contexte racine, non root, digests, étiquettes OCI, `curl` pour le `HEALTHCHECK` (D26) ;
  - compose « full » avec `service_healthy` et `service_completed_successfully`, ports de D28, deux modes d'authentification (D25), émetteur unique (D24) ;
  - écart `Authentication__Audience` consigné.
- **Task 7 (5.C.1, 5.C.2, AN-02, AN-08)** :
  - un statut attendu par scénario et par mode ;
  - 3 anciens `Skip` activés (arrêt, pause et événement) avec restauration dans un `finally` ;
  - collection non parallèle ;
  - parcours inter-services strict (201 exigé à chaque étape).
- **Task 8 (6.1, 6.6, 6.7)** :
  - jobs `quality`, `audit` et `e2e` (sans `needs`) ;
  - seuils de couverture = mesure arrondie à l'entier inférieur (D31), cliquet signalé par `::notice::` ;
  - 81 exceptions npm datées et validées par l'utilisateur (D34) ;
  - `ng lint` sans règle désactivée ;
  - `.gitignore` corrigé pour `.github/coverage-thresholds.json`.
- **Task 9 (6.8)** :
  - `code-security.yml` conforme à D33 ;
  - allowlist gitleaks limitée à un fichier ET un texte ;
  - Dependabot sur `nuget`, `npm`, `github-actions`, `docker` (10 dossiers), `docker-compose`, groupes `minor-and-patch`, préfixe `chore(deps)`.
- **Tasks 10 et 11 (6.9, 6.10)**, hors REV-06-002 à 004 :
  - matrice des 9 composants, `migrations` non publiée ;
  - `sbom: true`, `provenance: mode=max`, vérification par `imagetools inspect` (D35) ;
  - `concurrency` qui n'annule jamais une publication ;
  - nom d'image en minuscules ;
  - contrôles SemVer, d'ascendance et de section ;
  - notes git-cliff limitées à la plage `<tag précédent>..<tag>` ;
  - pré-release si `-` ;
  - `cliff.toml` en français avec `chore(deps)` groupés.
- **Task 12** :
  - ADR 0001 complète (contexte, 3 options, décision D5, conditions de révision) ;
  - `CHAINE_CI_CD.md` couvre tous les éléments du Step 2 ;
  - badges et section « Démarrage rapide » du README (`.env.example` existe) ;
  - `CLAUDE.md` court ;
  - risque `angular-eslint` ajouté au plan 07.
- **Dashboard** :
  - `env.js` servi par une `location` exacte prioritaire sur l'expression régulière des fichiers statiques, `no-store` ;
  - repli sur les valeurs par défaut quand `window.__env` est vide ;
  - `environment.development.ts` inchangé.
- **CI** : le job `integration` contient toujours les 8 projets d'intégration. Aucun projet d'intégration n'a été créé par l'itération (règle CLAUDE.md respectée).
- **Fins de ligne** : `git diff --stat` et `git diff --ignore-cr-at-eol --stat` de l'arbre de travail sont identiques (9 fichiers, +197/−35).
