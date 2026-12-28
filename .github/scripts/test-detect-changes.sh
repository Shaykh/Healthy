#!/usr/bin/env bash
# Test de detect-changes.sh : chaque cas donne une liste de fichiers modifiés et les sorties attendues.
# Lancé par le job changes de ci.yml avant la détection ; en local : bash .github/scripts/test-detect-changes.sh
set -uo pipefail

script="$(dirname "$0")/detect-changes.sh"
failures=0

# expect <nom du cas> <fichiers séparés par des espaces ou --all> <sortie=valeur>...
expect() {
  local name="$1" files="$2"; shift 2
  local actual
  if [[ "$files" == "--all" ]]; then
    actual="$(GITHUB_OUTPUT=/dev/stdout GITHUB_STEP_SUMMARY='' bash "$script" --all)"
  else
    actual="$(tr ' ' '\n' <<< "$files" | GITHUB_OUTPUT=/dev/stdout GITHUB_STEP_SUMMARY='' bash "$script")"
  fi
  local pair
  for pair in "$@"; do
    if ! grep -qxF -- "$pair" <<< "$actual"; then
      echo "FAIL [$name] expected '$pair', got:"
      sed 's/^/    /' <<< "$actual"
      failures=$((failures + 1))
    fi
  done
}

ALL_BACKEND='backend=["Shared","Gateway","Appointment","Billing","Inventory","MedicalRecords","Notification","Patient","Staff","Compliance","Directory","Payment"]'
NONE=(backend=[] integration=false integration_groups=[] format= web=false design_system=false mobile=false keycloak=false e2e=false audit=false k8s=false)

ALL_GROUPS='integration_groups=[{"group":"platform","solutions":"Shared Compliance"},{"group":"accounts","solutions":"Patient Staff"},{"group":"booking","solutions":"Appointment Payment"},{"group":"services","solutions":"Directory Notification Billing Inventory MedicalRecords"}]'

expect "documentation only" "docs/CHAINE_CI_CD.md planning/iteration-12.md README.md" "${NONE[@]}"
expect "other workflow" ".github/workflows/images.yml .github/dependabot.yml" "${NONE[@]}"
expect "push or dispatch" "--all" "$ALL_BACKEND" integration=true "format=Shared Gateway Appointment Billing Inventory MedicalRecords Notification Patient Staff Compliance Directory Payment E2E" \
  web=true design_system=true mobile=true keycloak=true e2e=true audit=true k8s=true
expect "ci.yml itself" ".github/workflows/ci.yml" "$ALL_BACKEND" web=true mobile=true keycloak=true e2e=true audit=true k8s=true
expect "unknown root file" ".gitattributes" "$ALL_BACKEND" web=true mobile=true keycloak=true e2e=true
expect "one service" "Healthy.Billing/src/Healthy.Billing.Domain/Invoice.cs" 'backend=["Billing"]' integration=true format=Billing \
  e2e=true web=false mobile=false keycloak=false audit=false
expect "compliance and directory" "Healthy.Compliance/src/Healthy.Compliance.Api/Program.cs Healthy.Directory/src/Healthy.Directory.Api/Program.cs" 'backend=["Compliance","Directory"]' integration=true "format=Compliance Directory" e2e=true
expect "payment" "Healthy.Payment/src/Healthy.Payment.Api/Program.cs" 'backend=["Payment"]' integration=true format=Payment e2e=true
expect "gateway only" "Healthy.Gateway/src/Healthy.Gateway/Program.cs" 'backend=["Gateway"]' integration=false format=Gateway e2e=true
expect "shared" "Healthy.Shared/src/Healthy.Shared.Web/Foo.cs" "$ALL_BACKEND" integration=true e2e=true web=false mobile=false
expect "service csproj" "Healthy.Staff/src/Healthy.Staff.Api/Healthy.Staff.Api.csproj" 'backend=["Staff"]' audit=true
expect "central packages" "Directory.Packages.props" "$ALL_BACKEND" mobile=true audit=true e2e=true \
  "format=Shared Gateway Appointment Billing Inventory MedicalRecords Notification Patient Staff Compliance Directory Payment E2E"
expect "contract" "docs/api-reference/openapi.yaml" "$ALL_BACKEND" web=true mobile=true e2e=false keycloak=false
expect "event catalogue" "docs/events/catalogue-evenements.md" "$ALL_BACKEND" web=false mobile=false
expect "web" "Healthy.Web/projects/patient-web/src/app/app.ts" backend=[] web=true e2e=true mobile=false audit=false format=
expect "web dependencies" "Healthy.Web/package-lock.json" web=true audit=true
expect "design system" "Healthy.DesignSystem/tokens/color.json" design_system=true web=true mobile=true e2e=true backend=[] keycloak=false
# Image Keycloak : le theme seneya-pro copie des jetons et des polices du design system (docker/keycloak/Dockerfile, pom.xml).
expect "design system tokens used by the keycloak image" "Healthy.DesignSystem/dist/css/healthy-tokens.css" keycloak=true e2e=true design_system=true web=true mobile=true backend=[] k8s=false
expect "design system font sheet used by the keycloak image" "Healthy.DesignSystem/dist/css/healthy-fonts.css" keycloak=true e2e=true
expect "design system fonts used by the keycloak image" "Healthy.DesignSystem/fonts/web/inter.woff2" keycloak=true e2e=true
expect "design system font licences used by the keycloak image" "Healthy.DesignSystem/fonts/OFL-Inter.txt" keycloak=true e2e=true
expect "design system file unused by the keycloak image" "Healthy.DesignSystem/dist/maui/Colors.xaml" keycloak=false e2e=true design_system=true
expect "mobile" "Healthy.Mobile/src/Healthy.Mobile.Core/Foo.cs" mobile=true backend=[] web=false e2e=false format=
expect "keycloak provider" "Healthy.Keycloak/healthy-keycloak-sms-otp/pom.xml" keycloak=true e2e=true backend=[]
expect "keycloak realms" "docker/keycloak/realm-patients.json" keycloak=true e2e=true k8s=true
expect "recette manifests" "deploy/k8s/overlays/recette/kustomization.yaml deploy/scripts/smoke-recette.sh" k8s=true e2e=false keycloak=false web=false mobile=false backend=[] audit=false
expect "postgres init scripts" "docker/postgres/init.sh" k8s=true e2e=true backend=[]
expect "service without manifests" "Healthy.Billing/src/Healthy.Billing.Domain/Invoice.cs" k8s=false
expect "minio image" "docker/minio/Dockerfile" 'backend=["Shared","Compliance"]' integration=true e2e=true keycloak=false web=false
expect "compose" "docker-compose.full.yml" e2e=true keycloak=false backend=[]
expect "e2e project" "Healthy.E2E/tests/Healthy.E2E.Tests/FooTests.cs" e2e=true format=E2E backend=[]
expect "e2e image build" ".github/scripts/e2e-bake-override.sh" e2e=true web=false mobile=false backend=[]
expect "audit exceptions" ".github/audit-exceptions.md" audit=true mobile=true backend=[]
expect "coverage thresholds" ".github/coverage-thresholds.json" "$ALL_BACKEND" mobile=true web=false
expect "hardcoded colors" ".github/hardcoded-colors-allowlist.txt" web=true mobile=true backend=[]
expect "crlf input" $'Healthy.Patient/src/Foo.cs\r' 'backend=["Patient"]'

# Groupes d'intégration : réduits aux solutions concernées, groupe absent si aucune ne l'est.
expect "all integration groups" "--all" "$ALL_GROUPS"
expect "shared runs every integration group" "Healthy.Shared/src/Healthy.Shared.Web/Foo.cs" "$ALL_GROUPS"
expect "one integration group" "Healthy.Payment/src/Foo.cs" 'integration_groups=[{"group":"booking","solutions":"Payment"}]'
expect "two integration groups" "Healthy.Staff/src/Foo.cs Healthy.Billing/src/Foo.cs" \
  'integration_groups=[{"group":"accounts","solutions":"Staff"},{"group":"services","solutions":"Billing"}]'
expect "no integration group for the gateway" "Healthy.Gateway/src/Foo.cs" integration_groups=[]

# Tout projet *.IntegrationTests du dépôt est joué par un groupe, et un seul : un projet oublié ne serait jamais exécuté.
root="$(cd "$(dirname "$0")/../.." && pwd)"
on_disk="$(cd "$root" && for d in Healthy.*/tests/*.IntegrationTests; do s="${d%%/*}"; echo "${s#Healthy.}"; done | sort)"
in_groups="$(GITHUB_OUTPUT=/dev/stdout GITHUB_STEP_SUMMARY='' bash "$script" --all | grep '^integration_groups=' | grep -o '"solutions":"[^"]*"' | cut -d'"' -f4 | tr ' ' '\n' | sort)"
if [[ "$on_disk" != "$in_groups" ]]; then
  echo "FAIL [integration projects] INTEGRATION_GROUPS differs from the *.IntegrationTests projects (< repository, > groups):"
  diff <(echo "$on_disk") <(echo "$in_groups") | sed 's/^/    /'
  failures=$((failures + 1))
fi

if [[ "$failures" -gt 0 ]]; then
  echo "${failures} assertion(s) failed"
  exit 1
fi
echo "detect-changes.sh: all cases pass"
