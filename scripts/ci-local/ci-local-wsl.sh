#!/usr/bin/env bash
# ci-local-wsl.sh : volet Docker de ci-local.sh, exécuté sous WSL.
#   jobs integration, keycloak, e2e et k8s de ci.yml ; semgrep et gitleaks de code-security.yml.
# Les versions (image semgrep, gitleaks) sont celles de code-security.yml : les tenir alignées.
# Usage (appelé par ci-local.sh) : bash ci-local-wsl.sh <dépôt /mnt/c/...> <dossier de sortie /mnt/c/...>
#
# Parallélisme : gitleaks et semgrep tournent dès le début ; l'intégration suit deux couloirs simultanés,
# l'un pour les projets lourds ou sensibles au temps (Keycloak, délais, RabbitMQ), l'autre pour les légers ;
# la pile complète + E2E vient ensuite, seule.
set -u
export PATH="$HOME/.dotnet:$PATH" DOTNET_ROOT="$HOME/.dotnet"
SRC="${1:?repo}"
OUT="${2:?out}"
WORK="$HOME/hs-ci"
mkdir -p "$OUT"
S="$OUT/summary.txt"
: > "$S"
log() { echo "$(date +%H:%M:%S) [wsl] $*" >> "$S"; }

# Seule la sortie de build Angular est exclue : `Healthy.DesignSystem/dist/` est versionné et copié par l'image du back-office.
# `target/` (Maven) est exclu : une sortie périmée du poste Windows ferait échouer le démarrage de Keycloak (fournisseur retiré encore déclaré) ; le `clean` du job keycloak vide celle de la copie.
rsync -a --delete --exclude bin --exclude obj --exclude node_modules --exclude /Healthy.Web/dist --exclude .angular --exclude target "$SRC/" "$WORK/"
cd "$WORK" || exit 2
log "copy ready: $(git log --oneline -1)"

# --- k8s : manifestes de recette (job k8s ; binaires à somme vérifiée dans ~/.local/bin) ---
(
  export PATH="$HOME/.local/bin:$PATH"
  bash deploy/scripts/install-tools.sh kustomize kubeconform > "$OUT/k8s.log" 2>&1 \
    && bash deploy/scripts/validate-k8s.sh >> "$OUT/k8s.log" 2>&1
  log "k8s exit=$?"
)

# --- semgrep et gitleaks (lecture seule, en arrière-plan) ---
(
  GV=8.30.1
  GS=551f6fc83ea457d62a0d98237cbad105af8d557003051f41f3e7ca7b3f2470eb
  A="gitleaks_${GV}_linux_x64.tar.gz"
  mkdir -p "$HOME/tools/gitleaks" && cd "$HOME/tools/gitleaks" || exit 1
  [ -f "$A" ] || curl -fsSL -o "$A" "https://github.com/gitleaks/gitleaks/releases/download/v${GV}/$A"
  echo "$GS  $A" | sha256sum --check - > /dev/null || { log "gitleaks checksum mismatch exit=1"; exit 1; }
  tar -xzf "$A" gitleaks
  cd "$WORK" || exit 1
  "$HOME/tools/gitleaks/gitleaks" git --config .gitleaks.toml --redact --verbose --exit-code 1 \
    --report-format sarif --report-path "$OUT/gitleaks.sarif" . > "$OUT/gitleaks.log" 2>&1
  log "gitleaks exit=$?"
) &
STATIC1=$!
(
  docker run --rm -v "$WORK:/src" -v "$OUT:/out" \
    semgrep/semgrep@sha256:6e1b04340e60e910fbb4ddbf3c857ab0918f064417ad5ac530014ccb3cf8c8f1 \
    semgrep scan --config p/default --error --severity ERROR --metrics=off --sarif-output=/out/semgrep.sarif /src \
    > "$OUT/semgrep.log" 2>&1
  log "semgrep exit=$?"
) &
STATIC2=$!

# --- intégration : deux couloirs ---
# Healthy.Shared compilé avant les deux couloirs : sinon ils écrivent en même temps dans ses obj/bin (faux échecs).
dotnet build Healthy.Shared/Healthy.Shared.slnx > "$OUT/build-shared.log" 2>&1
log "build-shared exit=$?"
integ() {
  local p="$1" n
  n=$(basename "$p")
  dotnet test "$p" --filter "Category=Integration" > "$OUT/$n.log" 2>&1
  log "$n exit=$? $(grep -E '^(Passed|Failed)!' "$OUT/$n.log" | tail -1 | cut -c1-90)"
}
(
  for p in Healthy.Shared/tests/Healthy.Shared.Infrastructure.IntegrationTests \
           Healthy.Staff/tests/Healthy.Staff.IntegrationTests \
           Healthy.Notification/tests/Healthy.Notification.IntegrationTests \
           Healthy.Billing/tests/Healthy.Billing.IntegrationTests; do integ "$p"; done
) &
LANE1=$!
(
  for p in Healthy.Patient/tests/Healthy.Patient.IntegrationTests \
           Healthy.Inventory/tests/Healthy.Inventory.IntegrationTests \
           Healthy.Appointment/tests/Healthy.Appointment.IntegrationTests \
           Healthy.MedicalRecords/tests/Healthy.MedicalRecords.IntegrationTests \
           Healthy.Compliance/tests/Healthy.Compliance.IntegrationTests \
           Healthy.Directory/tests/Healthy.Directory.IntegrationTests \
           Healthy.Payment/tests/Healthy.Payment.IntegrationTests; do integ "$p"; done
) &
LANE2=$!
wait $LANE1 $LANE2

# --- keycloak : fournisseur OTP SMS et realms (tests JUnit + intégration) ---
# `clean` : comme la CI, partir d'une sortie vide (aucune classe ni déclaration de service périmée).
(cd Healthy.Keycloak/healthy-keycloak-sms-otp && ./mvnw -B clean verify) > "$OUT/keycloak.log" 2>&1
log "keycloak exit=$?"

# --- pile complète + E2E (projet compose isolé, sans noms de conteneurs fixes) ---
cat > "$OUT/override.yml" <<'YML'
services:
  postgres: { container_name: !reset null }
  rabbitmq: { container_name: !reset null }
  redis: { container_name: !reset null }
  keycloak: { container_name: !reset null }
  minio: { container_name: !reset null }
  mailpit: { container_name: !reset null }
YML
REDIS_PORT=6379
ss -ltn | grep -q ':6379 ' && REDIS_PORT=6390
# Les tests de résilience E2E lancent eux-mêmes `docker compose stop/start` sans -p : le nom du projet passe par l'environnement.
export REDIS_PORT COMPOSE_PROJECT_NAME=hy-ci
# Mêmes valeurs que le job e2e de ci.yml : retenue courte et succès tardif, pour le parcours de paiement tardif. Exportées pour aussi valoir
# aux `docker compose` lancés par les tests de résilience.
export HEALTHY_PAYMENT_HOLD_MINUTES=2 HEALTHY_SIMULATOR_LATE_SUCCESS_SECONDS=210
C="docker compose -p hy-ci -f docker-compose.yml -f docker-compose.full.yml -f $OUT/override.yml"
$C down -v --remove-orphans > /dev/null 2>&1
# Construction limitée à deux images à la fois : la machine virtuelle WSL du poste (7 Go) gèle si toutes les images
# se construisent en parallèle (constaté à l'itération 15). Réglable par COMPOSE_PARALLEL_LIMIT.
export COMPOSE_BAKE=false COMPOSE_PARALLEL_LIMIT="${COMPOSE_PARALLEL_LIMIT:-2}"
$C build > "$OUT/compose-up.log" 2>&1
$C up -d >> "$OUT/compose-up.log" 2>&1
log "compose up exit=$?"
healthy=1
for _ in $(seq 1 120); do curl -fsS -o /dev/null http://localhost:5160/health && { healthy=0; break; }; sleep 5; done
log "gateway-health exit=$healthy"
E2E__AuthMode=Keycloak dotnet test Healthy.E2E/Healthy.E2E.slnx > "$OUT/e2e.log" 2>&1
log "e2e exit=$? $(grep -E '^(Passed|Failed)!' "$OUT/e2e.log" | tail -1 | cut -c1-90)"
$C ps --format '{{.Service}} {{.Status}}' > "$OUT/compose-ps.txt"
$C logs --no-color --timestamps > "$OUT/compose-logs.txt" 2>&1
$C down -v > /dev/null 2>&1

wait $STATIC1 $STATIC2
log "WSL pass finished"
