#!/bin/sh
# Génère /tmp/env.js depuis les variables d'environnement du conteneur (exécuté par l'entrypoint nginx).
# Le navigateur appelle la Gateway et Keycloak : les URL sont celles vues depuis le poste de l'utilisateur.
set -eu

cat > /tmp/env.js <<JS
window.__env = {
  gatewayUrl: "${PATIENT_WEB_GATEWAY_URL:-}",
  keycloak: {
    enabled: ${PATIENT_WEB_KEYCLOAK_ENABLED:-false},
    url: "${PATIENT_WEB_KEYCLOAK_URL:-}",
    realm: "${PATIENT_WEB_KEYCLOAK_REALM:-patients}",
    clientId: "${PATIENT_WEB_KEYCLOAK_CLIENT_ID:-healthy-patient-web}"
  },
  directory: {
    tileUrl: "${PATIENT_WEB_MAP_TILE_URL:-}",
    attribution: "${PATIENT_WEB_MAP_ATTRIBUTION:-}",
    directionsUrl: "${PATIENT_WEB_DIRECTIONS_URL:-}",
    publicBaseUrl: "${HEALTHY_PATIENT_WEB_BASE_URL:-}"
  }
};
JS
