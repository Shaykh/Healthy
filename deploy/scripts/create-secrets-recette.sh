#!/usr/bin/env bash
# Crée (ou met à jour) les Secrets Kubernetes de la recette depuis un fichier local NON versionné (D13 ; OpenBao à l'itération 19).
#   bash deploy/scripts/create-secrets-recette.sh --init            génère deploy/secrets.recette.env avec des valeurs aléatoires
#   bash deploy/scripts/create-secrets-recette.sh [fichier]         crée les secrets (défaut : deploy/secrets.recette.env)
# Secrets créés dans l'espace `healthy` : healthy-secrets (toutes les clés ci-dessous) ; ghcr-pull si GHCR_USER et GHCR_TOKEN sont
# renseignés (aussi dans flux-system, pour l'ImageRepository de Flux si l'espace existe).
set -euo pipefail
cd "$(dirname "${BASH_SOURCE[0]}")/../.."
DEFAULT_FILE=deploy/secrets.recette.env
NS=healthy
REQUIRED=(POSTGRES_PASSWORD HEALTHY_DB_APP_PASSWORD HEALTHY_DB_MIGRATOR_PASSWORD HEALTHY_DB_DIRECTORY_SYSTEM_PASSWORD HEALTHY_DB_APPOINTMENT_SYSTEM_PASSWORD
  HEALTHY_DB_PAYMENT_SYSTEM_PASSWORD HEALTHY_PAYMENT_WEBHOOK_SECRET
  RABBITMQ_USER RABBITMQ_PASSWORD KC_BOOTSTRAP_ADMIN_USERNAME KC_BOOTSTRAP_ADMIN_PASSWORD HEALTHY_KC_STAFF_ADMIN_SECRET HEALTHY_KC_PATIENT_ADMIN_SECRET
  HEALTHY_RECETTE_PASSWORD MINIO_ROOT_USER MINIO_ROOT_PASSWORD MINIO_KMS_SECRET_KEY)

rand() { openssl rand -base64 33 | tr -d '/+=\n' | cut -c1-32; }

if [ "${1:-}" = "--init" ]; then
  [ ! -e "${DEFAULT_FILE}" ] || { echo "${DEFAULT_FILE} already exists: not overwritten" >&2; exit 1; }
  umask 077
  {
    echo "# Généré par create-secrets-recette.sh --init ; ne jamais committer."
    echo "POSTGRES_PASSWORD=$(rand)"
    echo "HEALTHY_DB_APP_PASSWORD=$(rand)"
    echo "HEALTHY_DB_MIGRATOR_PASSWORD=$(rand)"
    echo "HEALTHY_DB_DIRECTORY_SYSTEM_PASSWORD=$(rand)"
    echo "HEALTHY_DB_APPOINTMENT_SYSTEM_PASSWORD=$(rand)"
    echo "HEALTHY_DB_PAYMENT_SYSTEM_PASSWORD=$(rand)"
    echo "HEALTHY_PAYMENT_WEBHOOK_SECRET=$(rand)"
    echo "RABBITMQ_USER=healthy"
    echo "RABBITMQ_PASSWORD=$(rand)"
    echo "KC_BOOTSTRAP_ADMIN_USERNAME=admin"
    echo "KC_BOOTSTRAP_ADMIN_PASSWORD=$(rand)"
    echo "HEALTHY_KC_STAFF_ADMIN_SECRET=$(rand)"
    echo "HEALTHY_KC_PATIENT_ADMIN_SECRET=$(rand)"
    echo "HEALTHY_RECETTE_PASSWORD=$(rand)"
    echo "MINIO_ROOT_USER=healthy-minio"
    echo "MINIO_ROOT_PASSWORD=$(rand)"
    echo "MINIO_KMS_SECRET_KEY=healthy-recette-key:$(openssl rand -base64 32)"
    echo "GHCR_USER="
    echo "GHCR_TOKEN="
  } > "${DEFAULT_FILE}"
  echo "Written ${DEFAULT_FILE} (mode 600). HEALTHY_RECETTE_PASSWORD is the password of the 3 recette accounts."
  exit 0
fi

file="${1:-${DEFAULT_FILE}}"
[ -f "${file}" ] || { echo "Missing ${file}: run with --init or copy deploy/secrets.recette.env.example" >&2; exit 1; }

declare -A v=()
while IFS= read -r line || [ -n "${line}" ]; do
  line="${line%$'\r'}"
  case "${line}" in ''|'#'*) continue ;; esac
  v["${line%%=*}"]="${line#*=}"
done < "${file}"
for k in "${REQUIRED[@]}"; do
  [ -n "${v[$k]:-}" ] || { echo "Missing value for ${k} in ${file}" >&2; exit 1; }
done
[ "${#v[HEALTHY_PAYMENT_WEBHOOK_SECRET]}" -ge 32 ] || { echo "HEALTHY_PAYMENT_WEBHOOK_SECRET must be at least 32 characters" >&2; exit 1; }
case "${v[MINIO_KMS_SECRET_KEY]}" in healthy-recette-key:*) ;; *) echo "MINIO_KMS_SECRET_KEY must start with healthy-recette-key:" >&2; exit 1 ;; esac

kubectl apply -f deploy/k8s/base/namespace/namespace.yaml > /dev/null
args=()
for k in "${REQUIRED[@]}"; do args+=(--from-literal="${k}=${v[$k]}"); done
kubectl -n "${NS}" create secret generic healthy-secrets "${args[@]}" --dry-run=client -o yaml | kubectl apply -f -

if [ -n "${v[GHCR_USER]:-}" ] && [ -n "${v[GHCR_TOKEN]:-}" ]; then
  for ns in "${NS}" flux-system; do
    kubectl get namespace "${ns}" > /dev/null 2>&1 || continue
    kubectl -n "${ns}" create secret docker-registry ghcr-pull --docker-server=ghcr.io \
      --docker-username="${v[GHCR_USER]}" --docker-password="${v[GHCR_TOKEN]}" --dry-run=client -o yaml | kubectl apply -f -
  done
fi
echo "Secrets applied in namespace ${NS}."
