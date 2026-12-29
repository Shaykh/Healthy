#!/usr/bin/env bash
# Détermine les jobs de ci.yml concernés par les fichiers modifiés d'une pull request.
#
# Usage :
#   git diff --name-only HEAD^1 HEAD | bash .github/scripts/detect-changes.sh   # pull request : fichiers sur l'entrée standard
#   bash .github/scripts/detect-changes.sh --all                                # push, workflow_dispatch : tous les jobs
#
# Sorties (dans $GITHUB_OUTPUT, sinon sur la sortie standard) :
#   backend        liste JSON des solutions à tester (job backend, en matrice) ;
#   integration    true si une solution dotée de tests d'intégration est concernée ;
#   integration_groups  matrice JSON des groupes d'intégration à jouer, réduits aux solutions concernées ;
#   format         solutions à vérifier par dotnet format (job quality), séparées par des espaces ;
#   web, design_system, mobile, keycloak, e2e, audit, k8s : true ou false.
#
# Règle de prudence : un fichier qui ne relève d'aucune règle et n'est pas déclaré sans effet (documentation, planning…)
# déclenche tous les jobs. Toute modification de ce script, de son test ou de ci.yml déclenche aussi tous les jobs.
set -euo pipefail

SOLUTIONS=(Shared Gateway Appointment Billing Inventory MedicalRecords Notification Patient Staff Compliance Directory Payment)
# Groupes du job d'intégration, joués en parallèle (un runner par groupe) : <nom>:<solutions>. Une solution dotée d'un projet
# *.IntegrationTests figure dans un seul groupe (vérifié par test-detect-changes.sh). Shared et Compliance partagent l'image MinIO
# compilée depuis les sources, Patient et Staff l'image Keycloak.
INTEGRATION_GROUPS=(
  "platform:Shared Compliance"
  "accounts:Patient Staff"
  "booking:Appointment Payment"
  "services:Directory Notification Billing Inventory MedicalRecords"
)

declare -A backend=()
all=false web=false design_system=false mobile=false keycloak=false e2e=false audit=false k8s=false format_e2e=false
unknown=()

all_backend() { local s; for s in "${SOLUTIONS[@]}"; do backend[$s]=1; done; }

classify() {
  local f="$1"

  # Audit des dépendances : manifestes NuGet et npm, exceptions datées et script d'analyse (indépendant des règles suivantes).
  case "$f" in
    *.csproj | Directory.Packages.props | global.json | Healthy.Web/package.json | Healthy.Web/package-lock.json | \
      .github/audit-exceptions.md | .github/scripts/check-audit.sh)
      audit=true ;;
  esac

  # L'image Keycloak copie ces fichiers du design system (docker/keycloak/Dockerfile) : indépendant des règles suivantes.
  case "$f" in
    Healthy.DesignSystem/dist/css/healthy-tokens.css | Healthy.DesignSystem/dist/css/healthy-fonts.css | \
      Healthy.DesignSystem/fonts/web/*.woff2 | Healthy.DesignSystem/fonts/OFL-*.txt)
      keycloak=true ;;
  esac

  case "$f" in
    .github/workflows/ci.yml | .github/scripts/detect-changes.sh | .github/scripts/test-detect-changes.sh)
      all=true ;;
    # Fichiers .NET racine : SDK, versions centralisées, propriétés communes (Healthy.Mobile les importe), outils locaux, style.
    Directory.Build.props | Directory.Packages.props | global.json | .config/dotnet-tools.json | .editorconfig)
      all_backend; mobile=true; e2e=true; format_e2e=true ;;
    .github/coverage-thresholds.json | .github/scripts/check-coverage.sh)
      all_backend; mobile=true ;;
    .github/audit-exceptions.md | .github/scripts/check-audit.sh)
      mobile=true ;;
    .github/scripts/check-hardcoded-colors.sh | .github/hardcoded-colors-allowlist.txt)
      web=true; mobile=true ;;
    .github/scripts/check-web-favicon.sh)
      web=true ;;
    .github/scripts/e2e-bake-override.sh)
      e2e=true ;;
    # Contrat REST : ContractCoverageTests de chaque API et de la Gateway, clients générés Angular et Kiota.
    docs/api-reference/openapi.yaml)
      all_backend; web=true; mobile=true ;;
    # Catalogue des événements : lu par les tests des gestionnaires d'événements de domaine.
    docs/events/catalogue-evenements.md)
      all_backend ;;
    # Toutes les solutions référencent Healthy.Shared (ProjectReference).
    Healthy.Shared/*)
      all_backend; e2e=true ;;
    Healthy.Gateway/* | Healthy.Appointment/* | Healthy.Billing/* | Healthy.Inventory/* | Healthy.MedicalRecords/* | \
      Healthy.Notification/* | Healthy.Patient/* | Healthy.Staff/* | Healthy.Compliance/* | Healthy.Directory/* | Healthy.Payment/*)
      local solution="${f%%/*}"
      backend[${solution#Healthy.}]=1; e2e=true ;;
    Healthy.E2E/*)
      e2e=true; format_e2e=true ;;
    # Le back-office est une image de la pile complète (e2e).
    Healthy.Web/*)
      web=true; e2e=true ;;
    # dist/ est lu par les trois applications web, l'image du back-office et les applications MAUI.
    Healthy.DesignSystem/*)
      design_system=true; web=true; mobile=true; e2e=true ;;
    Healthy.Mobile/*)
      mobile=true ;;
    # Le test d'intégration de l'authenticator importe les realms de docker/keycloak ; les realms de recette en sont dérivés (job k8s).
    Healthy.Keycloak/* | docker/keycloak/*)
      keycloak=true; e2e=true; k8s=true ;;
    # Manifestes de l'environnement de recette (Kustomize, Flux, scripts) : job k8s seulement.
    deploy/*)
      k8s=true ;;
    # Les scripts SQL de PostgreSQL sont copiés dans les manifestes (job k8s) et montés dans la pile complète.
    docker/postgres/*)
      e2e=true; k8s=true ;;
    # L'image MinIO construite depuis les sources est utilisée par MinioFixture (Shared.Testing : tests de Shared et de Compliance) et par la pile complète.
    docker/minio/*)
      backend[Shared]=1; backend[Compliance]=1; e2e=true ;;
    docker/* | docker-compose.yml | docker-compose.full.yml | .dockerignore | .env.example)
      e2e=true ;;
    # Sans effet sur ci.yml : documentation, planning, autres workflows (déclencheurs propres), outils hors CI.
    docs/* | planning/* | *.md | .claude/* | Healthy.Tools/* | .github/workflows/* | .github/dependabot.yml | \
      .gitignore | .gitleaks.toml | cliff.toml | healthy.slnx)
      ;;
    *)
      unknown+=("$f"); all=true ;;
  esac
}

if [[ "${1:-}" == "--all" ]]; then
  all=true
else
  while IFS= read -r file || [[ -n "$file" ]]; do
    file="${file%$'\r'}"
    [[ -z "$file" ]] && continue
    classify "$file"
  done
fi

if [[ "$all" == true ]]; then
  all_backend
  web=true design_system=true mobile=true keycloak=true e2e=true audit=true k8s=true format_e2e=true
fi

backend_json="" format="" integration=false
for s in "${SOLUTIONS[@]}"; do
  if [[ -n "${backend[$s]:-}" ]]; then
    backend_json+="${backend_json:+,}\"$s\""
    format+="${format:+ }$s"
  fi
done
groups_json=""
for g in "${INTEGRATION_GROUPS[@]}"; do
  selected=""
  for s in ${g#*:}; do
    [[ -n "${backend[$s]:-}" ]] && selected+="${selected:+ }$s"
  done
  if [[ -n "$selected" ]]; then
    integration=true
    groups_json+="${groups_json:+,}{\"group\":\"${g%%:*}\",\"solutions\":\"${selected}\"}"
  fi
done
[[ "$format_e2e" == true ]] && format+="${format:+ }E2E"

{
  echo "backend=[${backend_json}]"
  echo "integration=${integration}"
  echo "integration_groups=[${groups_json}]"
  echo "format=${format}"
  echo "web=${web}"
  echo "design_system=${design_system}"
  echo "mobile=${mobile}"
  echo "keycloak=${keycloak}"
  echo "e2e=${e2e}"
  echo "audit=${audit}"
  echo "k8s=${k8s}"
} >> "${GITHUB_OUTPUT:-/dev/stdout}"

if [[ -n "${GITHUB_STEP_SUMMARY:-}" ]]; then
  {
    echo "### Jobs concernés"
    echo
    echo "| Sortie | Valeur |"
    echo "| --- | --- |"
    echo "| backend | \`[${backend_json}]\` |"
    echo "| integration | \`[${groups_json}]\` |"
    echo "| format | ${format:-(aucune)} |"
    echo "| web | ${web} |"
    echo "| design-system | ${design_system} |"
    echo "| mobile | ${mobile} |"
    echo "| keycloak | ${keycloak} |"
    echo "| e2e | ${e2e} |"
    echo "| audit | ${audit} |"
    echo "| k8s | ${k8s} |"
    if [[ ${#unknown[@]} -gt 0 ]]; then
      echo
      echo "Fichiers sans règle (tous les jobs lancés) : ${unknown[*]}"
    fi
  } >> "${GITHUB_STEP_SUMMARY}"
fi
