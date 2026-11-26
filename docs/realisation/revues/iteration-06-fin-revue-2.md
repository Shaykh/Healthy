# Iteration 06 - Fin d'itération (taches 1 a 13) - Revue 2 (contre-revue)

**Base** : `d987cd0` (itération) ; corrections dans l'arbre de travail non commité au-dessus de `1108b02` (28 fichiers modifiés, plus les fichiers non suivis du point d'arrêt 4) · **Relecteur** : sous-agent relecteur · **Verdict** : Conforme (3 points mineurs restants, non bloquants)

> Contre-revue réalisée le 26/11/2026 sur la branche `iteration/06_industrialisation`. Elle vérifie les points REV-06-001 à REV-06-008 de [la revue 1](iteration-06-fin-revue-1.md) et recherche les régressions introduites par leurs corrections. Les décisions D1 à D37 de la note font foi et ne sont pas remises en cause. Seuls les points nouveaux sont détaillés (REV-06-009 et suivants) ; aucun point de la revue 1 ne reste ouvert.

## Synthese

Les huit corrections sont faites et vérifiées sur pièces. Aucune régression fonctionnelle :

- **Workflows.**
  - `permissions` inchangées : `contents: read` à la racine et par job, `packages: write` seulement dans `images.yml` `publish` et l'appel `images` de `release.yml`, `contents: write` seulement dans le job `release`.
  - Toutes les actions restent épinglées par SHA : le seul `uses:` sans SHA est l'appel local `./.github/workflows/images.yml`.
  - `persist-credentials: false` est présent partout où il était demandé ; `release.yml` `verify` le garde volontairement, avec un commentaire.
  - Dans `publish`, l'ordre est construction locale → Trivy bloquant → push.
- **Dockerfiles.** Dans les 10 Dockerfiles, aucun `RUN`, `COPY` ni `ADD` ne suit plus `ARG VERSION` / `ARG REVISION` dans l'étape finale (contrôle `awk`). Le diff ne fait que déplacer les lignes, plus l'`apk upgrade` du Dashboard, qui appartient au lot du point d'arrêt 4.
- **Script de couverture.** Il échoue fermé avec une annotation explicite, que le dossier soit vide ou absent.
- **Code `.cs`.** Les 6 fichiers ne changent que des commentaires.
- **Fins de ligne.** Elles sont préservées : `git diff --stat` et `git diff --ignore-cr-at-eol --stat` sont identiques (28 fichiers, +318/−116), et les fichiers modifiés restent en `i/lf w/lf`.

Trois points mineurs nouveaux, tous de cohérence ou de lisibilité, sans effet sur le comportement :

- REV-06-009 : le commentaire d'en-tête de `release.yml` décrit encore l'ancien chemin de release ;
- REV-06-010 : deux passages de la note décrivent encore `publish` d'avant REV-06-002 ;
- REV-06-011 : deux commandes du job `publish` ont perdu leurs continuations de ligne.

### Suivi des points de la revue 1

| Point | Gravite | Etat | Preuve |
| --- | --- | --- | --- |
| REV-06-001 | Majeur | Corrigé | `docs/SECURITE.md:22` mentionne le realm **de développement**, `e2e-admin` / `e2e-dev-password` / rôle `admin` (AN-08), le *password grant*, le mapper d'audience `healthy-api` et « ne doit **jamais être importé** dans un environnement autre que le développement » ; aucun rôle composite. `grep '"users": \[\]' docs/SECURITE.md` est vide. Le traitement est consigné dans la note (`iteration-06.md:735`). |
| REV-06-002 | Mineur | Corrigé (option a) | `.github/workflows/images.yml:184-196` construit en local (`load: true`) dans le job `publish`, sur son propre builder. `:197-205` lance Trivy de façon bloquante (`--exit-code 1`) **avant** `Build and push` (`:207-221`). Les commentaires `:7-8`, `:75-76` et `:182-183`, ainsi que `docs/CHAINE_CI_CD.md:102` et `:105`, décrivent la garantie réelle. Le contrôle des étapes `CACHED` reste à faire au premier run sur `develop` (D16), comme le prévoit le point. Voir REV-06-011 pour la forme. |
| REV-06-003 | Mineur | Corrigé | Les blocs `ARG VERSION` / `ARG REVISION` / `LABEL` sont déplacés juste avant `ENTRYPOINT` dans les 7 API, la Gateway et `docker/migrations/Dockerfile:39-44`, et juste avant `HEALTHCHECK` dans `Healthy.Dashboard/Dockerfile:22-27`. Aucun `RUN`, `COPY` ni `ADD` après ces `ARG` dans l'étape finale. Le contrôle `CACHED` a été fait sous WSL par l'implémenteur (`iteration-06.md:737`) et n'est pas rejoué ici (Docker absent côté Windows). |
| REV-06-004 | Mineur | Corrigé (chemin unique) ; reste une formulation, voir REV-06-009 | `docs/CHAINE_CI_CD.md:141`, `:147` et `:148` : changelog commité sur `release/vX.Y.Z`, PR vers `develop`, puis PR `develop` → `main` en fusion classique. Même chemin dans `CLAUDE.md` (bloc « Docker, qualité et release », ligne `git-cliff`), dans D36 (`iteration-06.md:52`) et dans la procédure de la Task 11 (`iteration-06.md:682`). Le commit du changelog est donc un ancêtre du commit tagué. |
| REV-06-005 | Mineur | Corrigé | `.github/scripts/check-coverage.sh:18-21` contrôle la présence d'un rapport avant ReportGenerator. `:32-36` écrit le journal dans `${out}/reportgenerator.log`, l'affiche et émet `::error::` en cas d'échec. Rejoué sous Git Bash : dossier vide puis dossier inexistant, chaque fois `::error::No coverlet report (coverage.cobertura.xml) under …` et `rc=1`. Le cas nominal (Staff, 88,2 % ≥ 88) a été constaté par l'implémenteur sous WSL (`jq` requis). |
| REV-06-006 | Mineur | Corrigé | `grep -c "persist-credentials: false"` donne ci 6, code-security 2, images 2, release 1. `gitleaks` garde `fetch-depth: 0` (`code-security.yml:68-69`). `release.yml:28-31` (`verify`) est conservé avec le commentaire « the `git fetch origin main` of the next step depends on them ». |
| REV-06-007 | Mineur | Corrigé | Les 6 commentaires sont traduits. Un commentaire `//` anglais de l'itération l'est aussi (`RabbitMQIntegrationEventConsumerHost.cs:230`, files de retry). Les `git grep` de la revue 1 sont vides. `git diff -U0 -- '*.cs'` ne contient aucune ligne ± hors commentaires. |
| REV-06-008 | Mineur | Corrigé ; reste un passage périmé ailleurs dans la note, voir REV-06-010 | `iteration-06.md:88-96` : Tasks 2 à 9 « validé au point d'arrêt N (commit `…`) ». `:461`, `:479`, `:595` et `:605` indiquent que le formatage est commité à part (`b612727`). Le suivi de revue est en `:731-742`. `grep "à valider au point d'arrêt [123]"` est vide. |

### Validations rejouées par le relecteur (poste Windows, arbre de travail non commité)

| Commande | Résultat |
| --- | --- |
| `dotnet test Healthy.<S>/Healthy.<S>.slnx --filter "Category!=Integration"` (Shared, Patient, Staff, Billing, Gateway) | Tout vert, 0 échec, 0 ignoré. Shared 316 (51 / 53 / 45 / 26 / 141), Patient 141 (8 / 64 / 39 / 7 / 23), Staff 128 (17 / 47 / 27 / 7 / 30), Billing 158 (19 / 94 / 20 / 7 / 18), Gateway 19 : décomptes identiques à la revue 1 |
| `dotnet format Healthy.<S>/Healthy.<S>.slnx --verify-no-changes` (mêmes 5 solutions) | Code retour 0 pour les 5 |
| `git grep -nE "uses: [^@]+@(v[0-9]\|main\|master)" -- .github/workflows` | Vide |
| `grep -rnE "uses: " .github/workflows \| grep -vE "@[0-9a-f]{40} # v"` | Seul `release.yml:62` (appel local `./.github/workflows/images.yml`) |
| `grep -c "persist-credentials: false" .github/workflows/*.yml` | ci 6, code-security 2, images 2, release 1 |
| `bash .github/scripts/check-coverage.sh Staff <vide> <sortie>` puis `<inexistant>` | `::error::No coverlet report…`, code 1 dans les deux cas |
| `awk` sur l'étape finale des 10 Dockerfiles (`RUN`, `COPY` ou `ADD` après `ARG VERSION` / `ARG REVISION`) | Aucun |
| `git diff -U0 -- '*.cs'`, lignes ± hors `//` et `///` | Aucune |
| `git ls-files --eol` sur les fichiers modifiés par script | `i/lf w/lf` (sauf `ci.yml`, `w/crlf` comme avant ; diff identique avec `--ignore-cr-at-eol`) |

`actionlint` n'a pas été relancé : l'implémenteur l'a passé sous WSL (rc=0), et les trois points ci-dessous ne relèvent pas de la syntaxe des workflows. Les constructions Docker et les tests d'intégration ne sont pas rejoués (Docker indisponible côté Windows) ; aucun point de cette revue n'en dépend.

## Points

### REV-06-009 — `release.yml` : le commentaire d'en-tête décrit encore l'ancien chemin de release

**Gravite** : Mineur
**Emplacement** : `.github/workflows/release.yml:4-5` ; secondairement `docs/CHAINE_CI_CD.md:26` (libellé Mermaid) et `:138`, `docs/realisation/implementation-notes/iteration-06.md:664`
**Reference** : REV-06-004 (« choisir un seul chemin et l'écrire partout ») ; D36
**Constat** : le chemin retenu est le suivant (`CHAINE_CI_CD.md:147-148`, D36, `CLAUDE.md`) :

1. génération et commit du journal sur `release/vX.Y.Z` ;
2. PR vers `develop` ;
3. puis PR `develop` → `main`.

Or `release.yml:4-5` affirme encore que `CHANGELOG.md` est généré « in the develop -> main pull request that prepares the version ». C'est la formulation à l'origine de REV-06-004. Trois autres libellés restent ambigus dans le même sens :

- `CHAINE_CI_CD.md:138` : « par la PR qui prépare la version » ;
- `iteration-06.md:664` : « régénéré dans la PR de version » ;
- le libellé du schéma, `CHAINE_CI_CD.md:26` : « PR develop vers main, CHANGELOG.md généré avant le tag ».

Le comportement n'est pas en cause : `verify` reste fermé et la procédure détaillée est juste. Mais le premier texte lu par qui ouvre le workflow contredit la procédure.
**Correction attendue** :

- `release.yml:4-5` : « CHANGELOG.md is generated BEFORE the tag, on a release/vX.Y.Z branch merged into develop by pull request, then carried to main by the develop -> main pull request (procedure in docs/CHAINE_CI_CD.md) » ;
- `CHAINE_CI_CD.md:138` : « par la branche `release/vX.Y.Z` (PR vers `develop`), puis la PR `develop` vers `main` » ;
- `iteration-06.md:664` : « régénéré sur `release/vX.Y.Z` avant la PR `develop` vers `main` » ;
- `CHAINE_CI_CD.md:26` : facultatif, par exemple « PR develop vers main (CHANGELOG.md venu de release/vX.Y.Z) ».

**Verification** : `grep -n "in the develop -> main pull request\|par la PR qui prépare la version\|dans la PR de version" .github/workflows/release.yml docs/CHAINE_CI_CD.md docs/realisation/implementation-notes/iteration-06.md` est vide.
**Decision** : A corriger

### REV-06-010 — Note : deux passages décrivent encore le job `publish` d'avant REV-06-002

**Gravite** : Mineur
**Emplacement** : `docs/realisation/implementation-notes/iteration-06.md:624` (Task 10, « Livré », description de `publish`) et `:689` (Task 12, contenu de `CHAINE_CI_CD.md` : « limite : `publish` reconstruit depuis le cache du job `scan` »)
**Reference** : `CLAUDE.md` § Façon de travailler, règle 4 ; REV-06-002 ; REV-06-008 (note à jour)
**Constat** : depuis REV-06-002 (option a), `publish` construit en local, scanne avec Trivy de façon bloquante, puis pousse (`images.yml:184-221`). La limite « reconstruit depuis le cache du job `scan` » a disparu de `CHAINE_CI_CD.md:105`. Pourtant :

- `:624` décrit `publish` comme « `docker/login-action` … `docker/build-push-action` avec `sbom: true` … », sans construction locale ni second scan ;
- `:689` annonce encore, comme contenu de `CHAINE_CI_CD.md`, la limite supprimée.

Les sections « Limites restantes » (`:711`) et « Suivi de revue » (`:736`) sont, elles, à jour. La note se contredit donc d'une section à l'autre.
**Correction attendue** :

- `:624` : insérer après `docker/metadata-action` « construction locale (`load: true`) sur le builder du job, Trivy bloquant (mêmes options que `scan`), puis » `docker/build-push-action` … (REV-06-002) ;
- `:689` : remplacer « limite : `publish` reconstruit depuis le cache du job `scan` » par « garantie : `publish` scanne l'image qu'il pousse, REV-06-002 ».

**Verification** : `grep -n "reconstruit depuis le cache du job" docs/realisation/implementation-notes/iteration-06.md` est vide ; `grep -n "Trivy bloquant" docs/realisation/implementation-notes/iteration-06.md` renvoie au moins la ligne de la Task 10.
**Decision** : A corriger

### REV-06-011 — `images.yml`, job `publish` : continuations de ligne perdues dans l'étape Trivy

**Gravite** : Mineur
**Emplacement** : `.github/workflows/images.yml:203` et `:205`
**Reference** : `CLAUDE.md` § Particularités (fichiers modifiés par script) ; cohérence avec le job `scan` (`images.yml:97-101`, `:104-105`)
**Constat** : les deux commandes ajoutées pour REV-06-002 ont perdu leurs `\` de continuation. Chacune tient sur une seule ligne, avec des suites de 13 à 15 espaces entre les arguments :

- `docker run --rm               -v /var/run/docker.sock:…               -v "${RUNNER_TEMP}/trivy-cache:…"               "${TRIVY_IMAGE}" "$@"` ;
- `trivy image … --exit-code 1             --format table …`.

C'est vraisemblablement un artefact de l'édition par script. Le Bash reste valide et le comportement est correct : `--exit-code 1` est bien passé, et l'étape échoue sur une vulnérabilité. Mais ces lignes sont illisibles, contrairement à l'étape équivalente du job `scan`, et un futur ajout d'option risque d'y être mal placé.
**Correction attendue** : réécrire `:202-205` sur le modèle du job `scan`, une option par ligne avec `\` en fin de ligne :

```yaml
          trivy() {
            docker run --rm \
              -v /var/run/docker.sock:/var/run/docker.sock \
              -v "${RUNNER_TEMP}/trivy-cache:/root/.cache/trivy" \
              "${TRIVY_IMAGE}" "$@"
          }
          trivy image --scanners vuln --severity CRITICAL,HIGH --ignore-unfixed --exit-code 1 \
            --format table "healthy-scan/${COMPONENT}:ci"
```

Conserver les fins de ligne LF du fichier.
**Verification** :

- `grep -nE "[^ ] {6,}[^ ]" .github/workflows/images.yml` est vide ;
- `actionlint .github/workflows/images.yml` sans erreur (WSL) ;
- `file .github/workflows/images.yml` sans « CRLF ».

**Decision** : A corriger

## Points verifies sans remarque

- **Ordre scan → push (D37).**
  - `publish` dépend toujours de `scan` (`needs: scan`) et ne s'exécute pas sur PR (`images.yml:127-128`).
  - Dans `publish`, l'étape Trivy (`:197`) précède `Build and push` (`:207`).
  - Les deux constructions du job partagent `file`, `build-args` et `labels`, donc les mêmes clés de cache de couches. Le second build ne diffère que par `push`, `sbom` et `provenance`, qui ne touchent pas les couches.
  - `cache-to` reste dans `scan` uniquement, `publish` n'écrit pas le cache GHA : pas de nouvelle écriture concurrente.
- **Permissions et épinglage.** Aucun bloc `permissions` modifié dans le diff, aucune nouvelle action, aucun `pull_request_target`. La nouvelle étape Trivy n'interpole aucune expression `${{ … }}` dans `run:` : `COMPONENT` passe par `env:`.
- **`persist-credentials`.** Les jobs qui exécutent des outils tiers ne gardent plus de jeton dans `.git/config` : Semgrep (montage du dépôt), `npm ci`, les builds et git-cliff. Dans `publish`, `docker/login-action` utilise `secrets.GITHUB_TOKEN` indépendamment du checkout, donc pas de régression de publication.
- **Dockerfiles.**
  - Images de base inchangées (digests identiques), utilisateur non root inchangé (`USER $APP_UID`, `USER 101` après `apk upgrade`).
  - `HEALTHCHECK` inchangés. Les `LABEL` OCI gardent les mêmes clés et valeurs ; seule leur position change.
- **Script de couverture.**
  - `set -euo pipefail` est sans effet sur le test `find … -print -quit | grep -q .` : `find` s'arrête après la première ligne, donc pas de SIGPIPE. Un dossier absent est traité comme vide (`2> /dev/null`).
  - Le `|| { … }` neutralise `set -e` pour ReportGenerator seulement, puis sort explicitement en 1.
  - `mkdir -p "${out}"` précède l'écriture du journal.
- **Procédure de release.** Le même chemin figure dans `CHAINE_CI_CD.md:141-157`, `CLAUDE.md`, D36 (`iteration-06.md:52`) et la Task 11 (`iteration-06.md:682`), réserve faite de REV-06-009. `release.yml` `verify` contrôle l'ascendance sur `origin/main` et la section `## [X.Y.Z]`, ce qui est cohérent avec ce chemin.
- **`.cs`.** Les 6 fichiers ne changent que des commentaires, désormais en français. Les identifiants, les messages de journal et les messages d'exception restent en anglais et ne sont pas modifiés.
- **Statuts.** `planning/README.md`, `docs/realisation/README.md`, `docs/PLAN_DE_TRAVAIL.md` et le tableau d'avancement de la note indiquent tous « 🟡 … non close » : aucun document ne déclare l'itération close, ce qui est conforme à D16.
- **Tests.** Aucun test supprimé ni modifié par les corrections : le diff ne touche aucun fichier de test, et les décomptes sont identiques à ceux de la revue 1.
