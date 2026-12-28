#!/usr/bin/env bash
# Surcharge Bake du job e2e : complète la construction des images du compose « full » par le cache de couches de images.yml.
#
# Usage : bash .github/scripts/e2e-bake-override.sh > override.json
#   docker buildx bake -f docker-compose.yml -f docker-compose.full.yml -f override.json --load
#
# Pour chaque service construit :
#   tags        nom d'image attendu par docker compose (clé image, sinon <projet>-<service>), pour démarrer avec --no-build ;
#   cache-from  portée GHA du composant dans images.yml, qui porte le nom du service (lecture seule : seul images.yml écrit le cache) ;
#   args        même APK_REFRESH que images.yml (date du jour), sinon les couches finales Alpine ne seraient jamais reprises.
set -euo pipefail

docker compose -f docker-compose.yml -f docker-compose.full.yml config --format json |
  jq --arg refresh "$(date -u +%F)" '
    .name as $project
    | { target: (.services
        | with_entries(select(.value.build))
        | with_entries(.key as $service | .value = {
            tags: [.value.image // "\($project)-\($service)"],
            "cache-from": ["type=gha,scope=\($service)"],
            args: { APK_REFRESH: $refresh }
          })) }'
