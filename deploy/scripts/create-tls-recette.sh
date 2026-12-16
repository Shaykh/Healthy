#!/usr/bin/env bash
# Autorité de recette auto-signée et certificat des hôtes de recette ; crée le Secret `recette-tls` (Ingress Traefik).
#   bash deploy/scripts/create-tls-recette.sh [domaine]        (défaut : recette.seneya.local)
# Sortie (non versionnée, deploy/tls/) : ca.crt (À IMPORTER comme autorité racine de confiance sur le poste du navigateur et du MAUI),
# tls.crt, tls.key. Idempotent : l'autorité existante est conservée, le certificat est refait à chaque appel.
set -euo pipefail
cd "$(dirname "${BASH_SOURCE[0]}")/../.."
DOMAIN="${1:-recette.seneya.local}"
OUT=deploy/tls
HOSTS=(api auth backoffice patient pro mail s3)
mkdir -p "${OUT}"
umask 077
if [ ! -f "${OUT}/ca.key" ]; then
  openssl genrsa -out "${OUT}/ca.key" 4096 2> /dev/null
  openssl req -x509 -new -nodes -key "${OUT}/ca.key" -sha256 -days 3650 -subj "/O=Seneya/CN=Seneya recette CA" \
    -addext "basicConstraints=critical,CA:TRUE" -addext "keyUsage=critical,keyCertSign,cRLSign" -out "${OUT}/ca.crt"
fi
san=""
for h in "${HOSTS[@]}"; do san+="DNS:${h}.${DOMAIN},"; done
san="${san%,}"
openssl genrsa -out "${OUT}/tls.key" 2048 2> /dev/null
openssl req -new -key "${OUT}/tls.key" -subj "/O=Seneya/CN=api.${DOMAIN}" -out "${OUT}/tls.csr"
printf 'subjectAltName=%s\nextendedKeyUsage=serverAuth\nbasicConstraints=CA:FALSE\n' "${san}" > "${OUT}/san.ext"
openssl x509 -req -in "${OUT}/tls.csr" -CA "${OUT}/ca.crt" -CAkey "${OUT}/ca.key" -CAcreateserial -days 397 -sha256 \
  -extfile "${OUT}/san.ext" -out "${OUT}/tls.crt" 2> /dev/null
rm -f "${OUT}/tls.csr" "${OUT}/san.ext"
kubectl apply -f deploy/k8s/base/namespace/namespace.yaml > /dev/null
kubectl -n healthy create secret tls recette-tls --cert="${OUT}/tls.crt" --key="${OUT}/tls.key" --dry-run=client -o yaml | kubectl apply -f -
echo "Certificate for: ${san}"
echo "Import ${OUT}/ca.crt in the trusted root authorities of the workstation (see docs/RUNBOOKS.md)."
