#!/usr/bin/env bash
# Validation des manifestes de recette : job `k8s` de ci.yml et ci-local.sh (D14). Prérequis : kustomize et kubeconform dans le PATH
# (bash deploy/scripts/install-tools.sh kustomize kubeconform).
#   1. fichiers dérivés à jour (realms de recette, scripts SQL de PostgreSQL) ;
#   2. `kustomize build` des overlays puis `kubeconform -strict -summary` ;
#   3. manifestes Flux (CRD validées avec le catalogue public de schémas, puis règle CEL de l'ImagePolicy vérifiée à part) ;
#   4. garde-fous : aucune image sans digest, aucun reste du développement, aucun environnement Production.
set -euo pipefail
cd "$(dirname "${BASH_SOURCE[0]}")/../.."
K8S_VERSION=1.36.0
CRD_SCHEMAS='https://raw.githubusercontent.com/datreeio/CRDs-catalog/main/{{.Group}}/{{.ResourceKind}}_{{.ResourceAPIVersion}}.json'

echo "== Derived files are up to date"
python3 deploy/scripts/build-recette-realms.py --check
for f in init.sh init.sql init-database.sql init-directory.sql init-appointment.sql init-payment.sql; do
  cmp -s "docker/postgres/${f}" "deploy/k8s/base/postgres/${f}" || { echo "deploy/k8s/base/postgres/${f} differs from docker/postgres/${f}: copy it" >&2; exit 1; }
done

echo "== kustomize build + kubeconform (overlays)"
for overlay in deploy/k8s/overlays/*/; do
  echo "-- ${overlay}"
  built="$(mktemp)"
  kustomize build "${overlay}" > "${built}"
  kubeconform -strict -summary -kubernetes-version "${K8S_VERSION}" < "${built}"
  # Garde-fous.
  if grep -E '^\s*(- )?image: ' "${built}" | grep -v '@sha256:' ; then echo "An image is not referenced by digest" >&2; exit 1; fi
  if grep -E 'healthy-e2e|dev-secret|e2e-dev-password|pro-dev-password' "${built}" ; then echo "Development leftovers in ${overlay}" >&2; exit 1; fi
  if grep -A1 'name: ASPNETCORE_ENVIRONMENT' "${built}" | grep -qE 'Production' || grep -E '^\s+ASPNETCORE_ENVIRONMENT: Production' "${built}"; then
    echo "ASPNETCORE_ENVIRONMENT must not be Production in a recette overlay (simulators are refused in Production)" >&2; exit 1
  fi
  rm -f "${built}"
done

echo "== Flux manifests"
kustomize build deploy/k8s/flux | kubeconform -strict -summary -kubernetes-version "${K8S_VERSION}" -schema-location default -schema-location "${CRD_SCHEMAS}"
echo "== Flux CEL rules (not evaluated by kubeconform)"
flux_built="$(mktemp)"
kustomize build deploy/k8s/flux > "${flux_built}"
python3 deploy/scripts/check-flux-cel.py "${FLUX_BUILT_OVERRIDE:-${flux_built}}"
rm -f "${flux_built}"
echo "k8s validation OK"
