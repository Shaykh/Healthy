#!/usr/bin/env bash
# Recette de l'itération 09 : rejoue les cas automatisés (CT-09-002 à CT-09-011) hors CI et affiche un bilan par cas.
#
# Usage, depuis la racine du dépôt :
#   bash docs/realisation/recette/iteration-09-tests-automatises.sh sans-docker   # Git Bash sous Windows : .NET + Dashboard
#   bash docs/realisation/recette/iteration-09-tests-automatises.sh integration   # terminal WSL (Docker requis), sur une copie du dépôt
#
# Mode « integration » : lancer depuis une copie hors de /mnt/c, sans bin ni obj, pour ne pas partager les sorties de build avec Windows :
#   rsync -a --delete --exclude bin --exclude obj --exclude node_modules /mnt/c/Cheick/healthy/ ~/hs-it/ && cd ~/hs-it
# Les conteneurs de test (PostgreSQL, RabbitMQ, Redis) sont créés puis supprimés par Testcontainers ; la pile docker compose n'est pas utilisée.
set -uo pipefail

mode="${1:-}"
if [[ "$mode" != "sans-docker" && "$mode" != "integration" ]]; then
  echo "Usage: $0 sans-docker|integration" >&2
  exit 2
fi
if [[ ! -f healthy.slnx ]]; then
  echo "Run this script from the repository root (healthy.slnx not found)." >&2
  exit 2
fi
if ! command -v dotnet >/dev/null 2>&1; then
  echo "dotnet not found in PATH: run the script from an interactive terminal (WSL: 'wsl', then the command)." >&2
  exit 2
fi

declare -a results=()
failures=0

# run <cas> <libellé> <projet de tests> <filtre>
run() {
  local case_id="$1" label="$2" project="$3" filter="$4"
  echo
  echo "=== ${case_id} : ${label}"
  echo "    dotnet test ${project} --filter \"${filter}\""
  local output
  output=$(dotnet test "$project" --filter "$filter" 2>&1)
  local code=$?
  local summary
  summary=$(grep -E "(Passed|Failed|Réussi|Échec)!" <<<"$output" | sed -E 's/, ([Dd]uration|durée).*//' | tail -n 1)
  if [[ $code -eq 0 && -n "$summary" ]]; then
    results+=("OK  ${case_id}  ${label}  (${summary})")
  else
    results+=("KO  ${case_id}  ${label}  (${summary:-aucun test exécuté, voir la sortie ci-dessus})")
    failures=$((failures + 1))
    echo "$output" | tail -n 40
  fi
  echo "    ${summary:-aucun résumé}"
}

if [[ "$mode" == "sans-docker" ]]; then
  run "CT-09-006" "établissement actif à la Gateway" \
    Healthy.Gateway/tests/Healthy.Gateway.Tests "FullyQualifiedName~EstablishmentHeaderMiddlewareTests"
  run "CT-09-006" "revérification par les services" \
    Healthy.Shared/tests/Healthy.Shared.Web.Tests "FullyQualifiedName~EstablishmentContextMiddlewareTests"
  run "CT-09-007" "format d'erreurs (services)" \
    Healthy.Shared/tests/Healthy.Shared.Web.Tests "FullyQualifiedName~StatusCodeProblemDetailsTests|FullyQualifiedName~ErrorResultExtensionsTests"
  run "CT-09-007" "aucun message d'exception renvoyé" \
    Healthy.Shared/tests/Healthy.Shared.Infrastructure.Tests "FullyQualifiedName~GlobalExceptionMiddlewareTests"
  run "CT-09-007" "format d'erreurs (Gateway)" \
    Healthy.Gateway/tests/Healthy.Gateway.Tests "FullyQualifiedName~StatusCodeProblemDetailsTests"
  run "CT-09-008" "enveloppe v2, compatibilité, corrélation" \
    Healthy.Shared/tests/Healthy.Shared.Infrastructure.Tests "FullyQualifiedName~EfCoreOutboxWriterTests|FullyQualifiedName~IntegrationEventEnvelopeCompatibilityTests|FullyQualifiedName~ConsumedEventCorrelationTests"
  run "CT-09-008" "classification obligatoire (Shared)" \
    Healthy.Shared/tests/Healthy.Shared.ArchitectureTests "FullyQualifiedName~EventClassificationRulesTests|FullyQualifiedName~EveryEventTypeIsClassified"
  run "CT-09-008" "doublon traité comme un succès" \
    Healthy.Shared/tests/Healthy.Shared.Application.Tests "FullyQualifiedName~IntegrationEventFailureTests"
  for service in Patient Staff Billing Inventory MedicalRecords Appointment Notification; do
    run "CT-09-008" "classification obligatoire (${service}, règle 9.M.1)" \
      "Healthy.${service}/tests/Healthy.${service}.ArchitectureTests" "FullyQualifiedName~EveryEventTypeIsClassified"
  done
  run "CT-09-009" "filtre d'idempotence" \
    Healthy.Shared/tests/Healthy.Shared.Web.Tests "FullyQualifiedName~IdempotencyFilterTests"
  run "CT-09-010" "mécanisme de couverture du contrat" \
    Healthy.Shared/tests/Healthy.Shared.Web.Tests "FullyQualifiedName~OpenApiContractCoverageTests"
  for service in Patient Staff Billing Inventory MedicalRecords Appointment Notification; do
    run "CT-09-010" "couverture du contrat (${service})" \
      "Healthy.${service}/tests/Healthy.${service}.Api.Tests" "FullyQualifiedName~ContractCoverageTests"
  done
  run "CT-09-010" "couverture du contrat (Gateway)" \
    Healthy.Gateway/tests/Healthy.Gateway.Tests "FullyQualifiedName~ContractCoverageTests"

  echo
  echo "=== CT-09-007 : messages d'erreur du Dashboard"
  echo "    npx ng test backoffice --watch=false --include projects/backoffice/src/app/core/http/http-error.util.spec.ts"
  if (cd Healthy.Web && npx ng test backoffice --watch=false --include projects/backoffice/src/app/core/http/http-error.util.spec.ts); then
    results+=("OK  CT-09-007  messages d'erreur du Dashboard (http-error.util.spec.ts)")
  else
    results+=("KO  CT-09-007  messages d'erreur du Dashboard (http-error.util.spec.ts)")
    failures=$((failures + 1))
  fi
else
  if ! docker info >/dev/null 2>&1; then
    echo "Docker is not reachable: run this mode from a WSL terminal with Docker started." >&2
    exit 2
  fi
  integration=Healthy.Shared/tests/Healthy.Shared.Infrastructure.IntegrationTests
  run "CT-09-002" "attributs du rôle applicatif" \
    "$integration" "Category=Integration&FullyQualifiedName~DatabaseRoleTests"
  run "CT-09-003 à 005, 011" "isolation par établissement (RLS, pool, DbContext successifs)" \
    "$integration" "Category=Integration&FullyQualifiedName~EstablishmentIsolationTests"
  run "CT-09-008" "enveloppe v2 de bout en bout (PostgreSQL, RabbitMQ)" \
    "$integration" "Category=Integration&FullyQualifiedName~EventEnvelopeV2Tests"
  run "CT-09-009" "idempotence sous concurrence (Redis)" \
    "$integration" "Category=Integration&FullyQualifiedName~RedisIdempotencyStoreTests"
fi

echo
echo "================ Bilan (${mode}) ================"
printf '%s\n' "${results[@]}"
echo "Cas en échec : ${failures}"
exit $(( failures > 0 ? 1 : 0 ))
