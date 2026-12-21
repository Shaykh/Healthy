#!/bin/sh
# Génère /tmp/env.js depuis les variables d'environnement du conteneur (exécuté par l'entrypoint nginx).
# Le navigateur appelle la Gateway et Keycloak : les URL sont celles vues depuis le poste de l'utilisateur.
set -eu

cat > /tmp/env.js <<JS
window.__env = {
  gatewayUrl: "${PRO_PORTAL_GATEWAY_URL:-}",
  keycloak: {
    enabled: ${PRO_PORTAL_KEYCLOAK_ENABLED:-false},
    url: "${PRO_PORTAL_KEYCLOAK_URL:-}",
    realm: "${PRO_PORTAL_KEYCLOAK_REALM:-professionals}",
    clientId: "${PRO_PORTAL_KEYCLOAK_CLIENT_ID:-healthy-pro-web}"
  },
  map: {
    tileUrl: "${PRO_PORTAL_MAP_TILE_URL:-}",
    attribution: "${PRO_PORTAL_MAP_ATTRIBUTION:-}"
  }
};
JS
