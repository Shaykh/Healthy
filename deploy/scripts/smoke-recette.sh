#!/usr/bin/env bash
# Smoke test de l'environnement de recette (D14) : santé de la Gateway (agrégat des 10 services), base et rôle système de Payment, état des déploiements, découverte OIDC des
# deux realms (émetteur = adresse publique de Keycloak) et page des trois applications web.
#   bash deploy/scripts/smoke-recette.sh [https://<domaine>|<domaine>]      (défaut : recette.seneya.local)
# Variables : SMOKE_CACERT (autorité de recette, sinon ~/deploy/tls/ca.crt du dépôt si présent, sinon vérification TLS standard),
#             SMOKE_RESOLVE_IP (adresse de Traefik : évite d'éditer le fichier hosts, ex. 127.0.0.1), SMOKE_INSECURE=1 (sans vérification TLS),
#             SMOKE_TIMEOUT (secondes d'attente de la Gateway, défaut 600), SMOKE_SKIP_KUBECTL=1.
# Code de sortie 0 si tout est vert.
set -uo pipefail
cd "$(dirname "${BASH_SOURCE[0]}")/../.."
arg="${1:-recette.seneya.local}"
DOMAIN="${arg#https://}"; DOMAIN="${DOMAIN#api.}"; DOMAIN="${DOMAIN%/}"
TIMEOUT="${SMOKE_TIMEOUT:-600}"
SERVICES=(appointment-api billing-api inventory-api medicalrecords-api notification-api patient-api staff-api directory-api compliance-api payment-api)
DEPLOYMENTS=(gateway backoffice patient-web pro-portal keycloak minio mailpit redis "${SERVICES[@]}")

curl_opts=(-sS --max-time 20)
if [ "${SMOKE_INSECURE:-0}" = "1" ]; then curl_opts+=(-k)
elif [ -n "${SMOKE_CACERT:-}" ]; then curl_opts+=(--cacert "${SMOKE_CACERT}")
elif [ -f deploy/tls/ca.crt ]; then curl_opts+=(--cacert deploy/tls/ca.crt); fi
if [ -n "${SMOKE_RESOLVE_IP:-}" ]; then
  for h in api auth backoffice patient pro mail s3; do curl_opts+=(--resolve "${h}.${DOMAIN}:443:${SMOKE_RESOLVE_IP}"); done
fi

failures=0
ok()   { echo "  OK   $*"; }
ko()   { echo "  FAIL $*"; failures=$((failures + 1)); }
get()  { curl "${curl_opts[@]}" "$@"; }

echo "== Gateway /health (aggregate of the 10 services), up to ${TIMEOUT}s"
deadline=$((SECONDS + TIMEOUT)); body=""; code=000
while :; do
  code="$(get -o /tmp/smoke-health.json -w '%{http_code}' "https://api.${DOMAIN}/health" 2> /dev/null || echo 000)"
  [ "${code}" = "200" ] && break
  [ "${SECONDS}" -lt "${deadline}" ] || break
  sleep 10
done
body="$(cat /tmp/smoke-health.json 2> /dev/null || true)"
if [ "${code}" = "200" ]; then ok "gateway /health = 200"; else ko "gateway /health = ${code} ${body:0:300}"; fi
for s in "${SERVICES[@]}"; do
  if grep -q "\"${s}\"" <<< "${body}"; then ok "gateway reports ${s}"; else ko "gateway does not report ${s}"; fi
done

if [ "${SMOKE_SKIP_KUBECTL:-0}" != "1" ] && command -v kubectl > /dev/null 2>&1; then
  echo "== Deployments"
  for d in "${DEPLOYMENTS[@]}"; do
    ready="$(kubectl -n healthy get deploy "${d}" -o jsonpath='{.status.readyReplicas}' 2> /dev/null || true)"
    if [ "${ready:-0}" -ge 1 ] 2> /dev/null; then ok "deployment ${d} ready"; else ko "deployment ${d} not ready"; fi
  done
  for s in postgres rabbitmq; do
    ready="$(kubectl -n healthy get sts "${s}" -o jsonpath='{.status.readyReplicas}' 2> /dev/null || true)"
    if [ "${ready:-0}" -ge 1 ] 2> /dev/null; then ok "statefulset ${s} ready"; else ko "statefulset ${s} not ready"; fi
  done
  mig="$(kubectl -n healthy get job migrations -o jsonpath='{.status.succeeded}' 2> /dev/null || true)"
  if [ "${mig:-0}" -ge 1 ] 2> /dev/null; then ok "job migrations succeeded"; else ko "job migrations not succeeded"; fi

  # Base et rôle absents sur un cluster déjà initialisé (init.sh ne s'exécute qu'à la création du volume) : /health ne voit pas le rôle
  # système, et sans lui avant la migration les droits des vues de supervision sont omis (docs/RUNBOOKS.md).
  echo "== Payment database and system role"
  sql() { kubectl -n healthy exec sts/postgres -- psql -U postgres -tA -v ON_ERROR_STOP=1 -d "$1" -c "$2" 2> /dev/null | tr -d '\r'; }
  if [ "$(sql postgres "SELECT 1 FROM pg_database WHERE datname = 'HealthyPayment'")" = "1" ]; then ok "database HealthyPayment exists"; else ko "database HealthyPayment is missing"; fi
  if [ "$(sql postgres "SELECT 1 FROM pg_roles WHERE rolname = 'healthy_payment_system' AND NOT rolsuper AND NOT rolbypassrls")" = "1" ]; then ok "role healthy_payment_system exists"; else ko "role healthy_payment_system is missing (or has too many rights)"; fi
  if [ "$(sql HealthyPayment "SELECT has_database_privilege('healthy_payment_system', current_database(), 'CONNECT') AND has_table_privilege('healthy_payment_system', 'public.platform_payments', 'SELECT') AND has_table_privilege('healthy_payment_system', 'public.platform_refunds', 'SELECT') AND has_table_privilege('healthy_payment_system', 'public.platform_payment_events', 'SELECT')")" = "t" ]; then
    ok "role healthy_payment_system reads the supervision views"; else ko "role healthy_payment_system cannot read the supervision views (created after the migration?)"; fi
fi

echo "== OIDC discovery (issuer must be the public address of Keycloak)"
for realm in patients professionals; do
  url="https://auth.${DOMAIN}/realms/${realm}/.well-known/openid-configuration"
  doc="$(get "${url}" 2> /dev/null || true)"
  issuer="$(grep -o '"issuer":"[^"]*"' <<< "${doc}" | head -1 | cut -d'"' -f4)"
  if [ "${issuer}" = "https://auth.${DOMAIN}/realms/${realm}" ]; then ok "realm ${realm} issuer ${issuer}"; else ko "realm ${realm}: issuer '${issuer}' from ${url}"; fi
done

echo "== Web applications"
for app in backoffice patient pro; do
  html="$(get "https://${app}.${DOMAIN}/" 2> /dev/null || true)"
  envjs="$(get "https://${app}.${DOMAIN}/env.js" 2> /dev/null || true)"
  if grep -qiE '<(app|hy)-root' <<< "${html}"; then ok "${app}.${DOMAIN} serves the application"; else ko "${app}.${DOMAIN}: no application root in the page"; fi
  if grep -q "https://api.${DOMAIN}" <<< "${envjs}" && grep -q "https://auth.${DOMAIN}" <<< "${envjs}"; then ok "${app} env.js points to the gateway and Keycloak"; else ko "${app} env.js is not configured"; fi
  # ANO-13-006 : les traductions ne portent pas d'empreinte ; elles sont revalidées à chaque chargement (sinon l'ancienne version reste une heure).
  i18n_cache="$(get -o /dev/null -D - "https://${app}.${DOMAIN}/i18n/fr.json" 2> /dev/null | tr -d '\r' | grep -i '^cache-control:' | head -1 || true)"
  if grep -qi 'no-cache' <<< "${i18n_cache}"; then ok "${app} translations are revalidated (${i18n_cache})"; else ko "${app} translations are cached without revalidation (${i18n_cache:-no Cache-Control})"; fi
done

echo "== Simulated mailbox"
code="$(get -o /dev/null -w '%{http_code}' "https://mail.${DOMAIN}/api/v1/info" 2> /dev/null || echo 000)"
if [ "${code}" = "200" ]; then ok "mailpit API reachable"; else ko "mailpit API = ${code}"; fi

echo
if [ "${failures}" -eq 0 ]; then echo "SMOKE: OK"; exit 0; fi
echo "SMOKE: ${failures} failure(s)"; exit 1
