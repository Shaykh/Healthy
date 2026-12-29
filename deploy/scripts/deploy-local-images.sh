#!/usr/bin/env bash
# PREMIER DÉPLOIEMENT avec des images construites localement (avant la première publication sur GHCR). Rien de versionné n'est modifié :
# l'overlay est copié dans un dossier temporaire, ses images sont remplacées par les images locales (`kustomize edit set image`), puis appliqué.
#   bash deploy/scripts/deploy-local-images.sh [--build] [--tag local]
#     --build : construit d'abord les images (Docker, sous WSL) ; sans lui, les images `healthy-local/<composant>:<tag>` doivent exister.
#     --restart : après l'application, relance les Deployments applicatifs et Keycloak puis attend leurs déploiements : le tag `local` ne change pas, donc `apply` ne recrée pas les pods.
# Prérequis : cluster k3s démarré, `kubectl` pointé dessus, `sudo`/accès à `k3s ctr` pour importer les images (k3s utilise containerd, pas Docker),
# secrets et TLS créés (create-secrets-recette.sh, create-tls-recette.sh).
# Variable : K3S_IMPORT (commande d'import, défaut « sudo k3s ctr images import - »).
set -euo pipefail
cd "$(dirname "${BASH_SOURCE[0]}")/../.."
TAG=local; BUILD=0; RESTART=0
while [ $# -gt 0 ]; do case "$1" in --build) BUILD=1 ;; --restart) RESTART=1 ;; --tag) TAG="$2"; shift ;; *) echo "Unknown option $1" >&2; exit 2 ;; esac; shift; done
K3S_IMPORT="${K3S_IMPORT:-sudo k3s ctr images import -}"
declare -A DOCKERFILE=(
  [appointment-api]=Healthy.Appointment/src/Healthy.Appointment.Api/Dockerfile
  [billing-api]=Healthy.Billing/src/Healthy.Billing.Api/Dockerfile
  [inventory-api]=Healthy.Inventory/src/Healthy.Inventory.Api/Dockerfile
  [medicalrecords-api]=Healthy.MedicalRecords/src/Healthy.MedicalRecords.Api/Dockerfile
  [notification-api]=Healthy.Notification/src/Healthy.Notification.Api/Dockerfile
  [patient-api]=Healthy.Patient/src/Healthy.Patient.Api/Dockerfile
  [staff-api]=Healthy.Staff/src/Healthy.Staff.Api/Dockerfile
  [directory-api]=Healthy.Directory/src/Healthy.Directory.Api/Dockerfile
  [compliance-api]=Healthy.Compliance/src/Healthy.Compliance.Api/Dockerfile
  [payment-api]=Healthy.Payment/src/Healthy.Payment.Api/Dockerfile
  [gateway]=Healthy.Gateway/src/Healthy.Gateway/Dockerfile
  [backoffice]=Healthy.Web/projects/backoffice/Dockerfile
  [patient-web]=Healthy.Web/projects/patient-web/Dockerfile
  [pro-portal]=Healthy.Web/projects/pro-portal/Dockerfile
  [migrations]=docker/migrations/Dockerfile
  [keycloak]=docker/keycloak/Dockerfile
)
if [ "${BUILD}" = 1 ]; then
  for c in "${!DOCKERFILE[@]}"; do
    echo "== build ${c}"; docker build -q -f "${DOCKERFILE[$c]}" -t "healthy-local/${c}:${TAG}" .
  done
  echo "== build minio"; docker build -q -t "healthy-local/minio:${TAG}" docker/minio
fi
components=("${!DOCKERFILE[@]}" minio)
for c in "${components[@]}"; do
  echo "== import ${c}"
  docker save "healthy-local/${c}:${TAG}" | ${K3S_IMPORT}
done

work="$(mktemp -d)"; trap 'rm -rf "${work}"' EXIT
mkdir -p "${work}/deploy/k8s"
cp -r deploy/k8s/base "${work}/deploy/k8s/base"
cp -r deploy/k8s/overlays "${work}/deploy/k8s/overlays"
cd "${work}/deploy/k8s/overlays/recette"
# Une image locale n'a pas de digest dans le cluster : `digest` est retiré des entrées du projet, qui passent à `newName:newTag`.
python3 - "${TAG}" <<'PY'
import re, sys
tag = sys.argv[1]
path = "kustomization.yaml"
text = open(path, encoding="utf-8").read()
def fix(m):
    return f"  - name: ghcr.io/shaykh/healthy-{m.group(1)}\n    newName: docker.io/healthy-local/{m.group(1)}\n    newTag: {tag}"
text = re.sub(r"  - name: ghcr\.io/shaykh/healthy-([a-z-]+)\n    digest: \S+[^\n]*", fix, text)
open(path, "w", encoding="utf-8").write(text)
PY
kustomize build . | kubectl apply -f -
echo "Applied. Follow: kubectl -n healthy get pods -w ; migrations: kubectl -n healthy logs job/migrations -c migrate"
if [ "${RESTART}" = 1 ]; then
  # Le tag reste `local` : sans redémarrage, les pods gardent l'ancienne image. Le Job `migrations` n'est pas un Deployment (le supprimer avant de réappliquer, voir docs/RUNBOOKS.md).
  deployments=()
  for c in "${components[@]}"; do [ "${c}" = migrations ] || deployments+=("${c}"); done
  for d in "${deployments[@]}"; do kubectl -n healthy rollout restart "deployment/${d}"; done
  for d in "${deployments[@]}"; do kubectl -n healthy rollout status "deployment/${d}" --timeout=300s; done
fi
