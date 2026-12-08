#!/bin/sh
# Génère /tmp/env.js depuis les variables d'environnement du conteneur (exécuté par l'entrypoint nginx).
# Le navigateur appelle la Gateway et Keycloak : les URL sont celles vues depuis le poste de l'utilisateur.
set -eu

cat > /tmp/env.js <<JS
window.__env = {
  gatewayUrl: "${DASHBOARD_GATEWAY_URL:-}",
  keycloak: {
    enabled: ${DASHBOARD_KEYCLOAK_ENABLED:-false},
    url: "${DASHBOARD_KEYCLOAK_URL:-}",
    realm: "${DASHBOARD_KEYCLOAK_REALM:-professionals}",
    clientId: "${DASHBOARD_KEYCLOAK_CLIENT_ID:-healthy-backoffice}"
  }
};
JS
