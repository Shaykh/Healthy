#!/usr/bin/env bash
# ci-local.sh : rejoue en local les jobs de .github/workflows/ci.yml et code-security.yml avant la création d'une PR
# (poste Windows + Git Bash, Docker sous WSL, jq non requis). Détail : docs/CHAINE_CI_CD.md, « CI en local ».
# Toute évolution des workflows (job, step, seuil) se reporte ici dans la même PR.
#
# Usage : bash ci-local.sh [--no-wsl] [--no-mobile] [--repo <chemin>] [--out <dossier>]
#   --no-wsl     : saute la passe WSL (intégration, pile complète + E2E, k8s, gitleaks, semgrep)
#   --no-mobile  : saute le job mobile (builds Android longs)
#   --repo       : racine du dépôt (défaut : celle qui contient ce script)
#   --out        : dossier des journaux (défaut : $TEMP/ci-local-<horodatage>)
#
# Parallélisme (choisi pour éviter les faux échecs sous charge) :
#   - Healthy.Shared compilé seul d'abord (Windows et WSL), pour éviter les collisions de compilation ;
#   - ensuite : audit NuGet/npm (Windows) et passe WSL complète (autre machine virtuelle) ;
#   - tests unitaires .NET 3 solutions à la fois, en parallèle des builds web (pas de délai dans les builds) ;
#   - tests web ensuite, seuls (délai Vitest de 5 s sensible à la charge), puis job mobile.
# jq est absent du poste : la couverture et l'audit sont évalués en Python avec les mêmes règles que
# .github/scripts/check-coverage.sh et check-audit.sh.
set -uo pipefail

REPO="$(git -C "$(dirname "${BASH_SOURCE[0]}")" rev-parse --show-toplevel)"
OUT=""
WSL=1
MOBILE=1
while [ $# -gt 0 ]; do
  case "$1" in
    --no-wsl) WSL=0 ;;
    --no-mobile) MOBILE=0 ;;
    --repo) REPO="$2"; shift ;;
    --out) OUT="$2"; shift ;;
    *) echo "Unknown option $1" >&2; exit 2 ;;
  esac
  shift
done
OUT="${OUT:-$(cygpath -m "${TEMP:-/tmp}")/ci-local-$(date +%Y%m%d-%H%M%S)}"
HERE="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
mkdir -p "$OUT/audit"
S="$OUT/summary.txt"
: > "$S"
cd "$REPO" || exit 2
export REPO OUT S

SOLUTIONS="Shared Gateway Appointment Billing Inventory MedicalRecords Notification Patient Staff Compliance Directory Payment"

log() { echo "$(date +%H:%M:%S) $*" | tee -a "$S"; }
# run <nom> <commande...> : exécute, journalise dans $OUT/<nom>.log, consigne le code de sortie.
run() {
  local name="$1"; shift
  ( "$@" ) > "$OUT/$name.log" 2>&1
  local code=$?
  log "$name exit=$code"
  return $code
}
export -f log run

log "ci-local: $(git log --oneline -1); logs in $OUT"
[ -z "$(git status --porcelain)" ] || log "WARNING: working tree not clean (the CI tests the pushed commit)"

# --- Passe WSL en arrière-plan (intégration, pile complète + E2E, k8s, gitleaks, semgrep) ---
WSL_PID=""
if [ "$WSL" = 1 ]; then
  WOUT="$OUT/wsl"; mkdir -p "$WOUT"
  # Chemin Git Bash (/c/...) vers chemin WSL (/mnt/c/...).
  to_wsl() { local m; m="$(cygpath -m "$1")"; echo "/mnt/$(echo "${m:0:1}" | tr A-Z a-z)${m:2}"; }
  MSYS_NO_PATHCONV=1 wsl bash "$(to_wsl "$HERE/ci-local-wsl.sh")" "$(to_wsl "$REPO")" "$(to_wsl "$WOUT")" > "$WOUT/driver.log" 2>&1 &
  WSL_PID=$!
  log "WSL pass started (pid $WSL_PID)"
fi

# --- Healthy.Shared compilé avant toute passe parallèle : sinon les solutions écrivent en même temps dans ses obj/bin (faux échecs) ---
run build-shared dotnet build Healthy.Shared/Healthy.Shared.slnx

# --- changes : tests du script de détection ---
run detect-changes bash .github/scripts/test-detect-changes.sh

# --- audit (en arrière-plan, simple lecture) ---
audit() {
  for s in $SOLUTIONS E2E; do
    dotnet restore "Healthy.$s/Healthy.$s.slnx" > /dev/null 2>&1
    dotnet list "Healthy.$s/Healthy.$s.slnx" package --vulnerable --include-transitive --no-restore --format json > "$OUT/audit/nuget-$s.json" 2> /dev/null
  done
  dotnet restore Healthy.Mobile/Healthy.Mobile.slnx > /dev/null 2>&1
  dotnet list Healthy.Mobile/Healthy.Mobile.slnx package --vulnerable --include-transitive --no-restore --format json > "$OUT/audit/nuget-Mobile.json" 2> /dev/null
  (cd Healthy.Web && npm audit --json > "$OUT/audit/npm.json") || true
  python "$HERE/ci-local-checks.py" audit "$REPO/.github/audit-exceptions.md" "$OUT/audit"
}
export -f audit
export SOLUTIONS HERE
run audit audit &
AUDIT_PID=$!

# --- web : npm ci et client généré (prérequis des builds) ---
(cd Healthy.Web && run npm-ci npm ci)
(cd Healthy.Web && run web-generated-client bash -c 'npm run generate:api && git diff --exit-code -- projects/shared/api/src/generated && test -z "$(git status --porcelain -- projects/shared/api/src/generated)"')

# --- backend : 3 solutions à la fois, en parallèle des builds web ---
backend() {
  local s="$1"
  rm -rf "$OUT/res-$s"
  dotnet test "Healthy.$s/Healthy.$s.slnx" --filter "Category!=Integration" --collect:"XPlat Code Coverage" \
    --results-directory "$OUT/res-$s" > "$OUT/backend-$s.log" 2>&1
  local t=$?
  dotnet tool restore > /dev/null 2>&1
  dotnet reportgenerator "-reports:$OUT/res-$s/**/coverage.cobertura.xml" "-targetdir:$OUT/cov-$s" \
    "-reporttypes:JsonSummary" "-assemblyfilters:+Healthy.$s*;-*Tests*;-*.Testing" "-filefilters:-*Migrations*" > /dev/null 2>&1
  python "$HERE/ci-local-checks.py" coverage "$REPO/.github/coverage-thresholds.json" "$s" "$OUT/cov-$s/Summary.json" >> "$OUT/backend-$s.log" 2>&1
  local c=$?
  log "backend $s tests=$t coverage=$c $(tail -1 "$OUT/backend-$s.log")"
}
export -f backend
webbuilds() {
  cd Healthy.Web || return 1
  for p in backoffice patient-web pro-portal; do
    run "web-build-$p" npx ng build "$p"
    run "web-build-dev-$p" npx ng build "$p" --configuration development
  done
}
echo $SOLUTIONS | tr ' ' '\n' | xargs -P 3 -I{} bash -c 'backend {}' &
BACKEND_PID=$!
webbuilds &
WEBBUILD_PID=$!
wait $BACKEND_PID $WEBBUILD_PID

# --- quality : dotnet format (toutes les solutions, en parallèle par 3) ---
echo $SOLUTIONS | tr ' ' '\n' | xargs -P 3 -I{} bash -c 'run format-{} dotnet format Healthy.{}/Healthy.{}.slnx --verify-no-changes'

# --- web : tests seuls (sensibles à la charge), lint, couleurs, favicon ---
(
  cd Healthy.Web || exit 1
  for p in shared backoffice patient-web pro-portal; do run "web-test-$p" npx ng test "$p" --watch=false --coverage; done
  run web-lint npx ng lint
)
run web-colors bash .github/scripts/check-hardcoded-colors.sh Healthy.Web/projects
run web-favicon bash .github/scripts/check-web-favicon.sh Healthy.Web

# --- mobile ---
if [ "$MOBILE" = 1 ]; then
  run mobile-colors bash .github/scripts/check-hardcoded-colors.sh Healthy.Mobile/src
  # Sous Windows, Kiota écrit des CRLF alors que .gitattributes force LF : conversion avant le contrôle (la CI génère sous Linux).
  run mobile-generated-client bash -c 'pwsh Healthy.Mobile/scripts/generate-api.ps1 && find Healthy.Mobile/src/Healthy.Mobile.Core/Api/Generated -type f -exec sed -i "s/\r$//" {} + && git diff --exit-code -- Healthy.Mobile/src/Healthy.Mobile.Core/Api/Generated && test -z "$(git status --porcelain -- Healthy.Mobile/src/Healthy.Mobile.Core/Api/Generated)"'
  rm -rf "$OUT/res-mobile"
  run mobile-core dotnet test Healthy.Mobile/tests/Healthy.Mobile.Core.Tests --collect:"XPlat Code Coverage" --results-directory "$OUT/res-mobile"
  dotnet reportgenerator "-reports:$OUT/res-mobile/**/coverage.cobertura.xml" "-targetdir:$OUT/cov-mobile" "-reporttypes:JsonSummary" \
    "-assemblyfilters:+Healthy.Mobile.Core*;-*Tests*;-*.Testing" "-filefilters:-*Migrations*;-*Healthy.Mobile.Core*Api*Generated*;-*RegexGenerator.g.cs" > /dev/null 2>&1
  run mobile-coverage python "$HERE/ci-local-checks.py" coverage .github/coverage-thresholds.json Mobile.Core "$OUT/cov-mobile/Summary.json"
  run mobile-architecture dotnet test Healthy.Mobile/tests/Healthy.Mobile.ArchitectureTests
  run mobile-format dotnet format Healthy.Mobile/Healthy.Mobile.slnx --verify-no-changes
  run mobile-apk-patient dotnet build Healthy.Mobile/src/Healthy.Mobile.Patient -f net10.0-android -c Release
  run mobile-apk-pro dotnet build Healthy.Mobile/src/Healthy.Mobile.Pro -f net10.0-android -c Release
  apkcheck() {
    local aapt="${ANDROID_HOME}/build-tools/36.0.0/aapt2.exe" status=0 apk m
    for apk in Healthy.Mobile/src/Healthy.Mobile.Patient/bin/Release/net10.0-android/*-Signed.apk Healthy.Mobile/src/Healthy.Mobile.Pro/bin/Release/net10.0-android/*-Signed.apk; do
      m="$("$aapt" dump xmltree --file AndroidManifest.xml "$apk")"
      grep -q 'package=' <<< "$m" || { echo "cannot read manifest of $apk"; status=1; continue; }
      unzip -l "$apk" | grep -q network_security_config && { echo "$apk embeds network_security_config"; status=1; }
      grep -qiE 'networkSecurityConfig|usesCleartextTraffic' <<< "$m" && { echo "$apk enables cleartext"; status=1; }
      echo "$(basename "$apk") $(stat -c %s "$apk") bytes (budget 40000000)"
    done
    return $status
  }
  run mobile-apk-cleartext apkcheck
fi

wait $AUDIT_PID
[ -z "$(git status --porcelain)" ] || log "WARNING: the pass modified tracked files (git status not empty)"

if [ -n "$WSL_PID" ]; then
  log "waiting for the WSL pass..."
  wait "$WSL_PID"
  cat "$OUT/wsl/summary.txt" >> "$S" 2> /dev/null
fi

echo
echo "===== Summary ($S) ====="
cat "$S"
if grep -qE 'exit=[1-9]|tests=[1-9]|coverage=[1-9]' "$S"; then echo "RESULT: KO"; exit 1; fi
echo "RESULT: OK"
