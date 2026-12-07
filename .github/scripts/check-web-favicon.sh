#!/usr/bin/env bash
# Vérifie que chaque application web déclare l'icône Seneya de la charte comme favicon (recette de l'itération 10 :
# les applications affichaient l'icône Angular par défaut).
#
# Usage : check-web-favicon.sh <espace de travail Healthy.Web>      (CI : job web)
#   Pour chaque application (backoffice, patient-web, pro-portal) :
#   - src/index.html déclare <link rel="icon" type="image/svg+xml" href="assets/logos/seneya-icone-app.svg"> ;
#     le fichier est copié depuis Healthy.DesignSystem/assets/logos par scripts/copy-design-system.mjs et publié en assets/logos ;
#   - public/favicon.ico (icône Angular par défaut) est absent.
set -euo pipefail

workspace="${1:?usage: check-web-favicon.sh <Healthy.Web directory>}"
icon_link='<link rel="icon" type="image/svg+xml" href="assets/logos/seneya-icone-app.svg">'
status=0

for app in backoffice patient-web pro-portal; do
  index="${workspace}/projects/${app}/src/index.html"
  if ! grep -qF "${icon_link}" "${index}"; then
    echo "::error file=${index}::${app}: index.html does not declare the Seneya icon (${icon_link})"
    status=1
  fi
  if [ -e "${workspace}/projects/${app}/public/favicon.ico" ]; then
    echo "::error::${app}: the default Angular favicon.ico is still present in public/"
    status=1
  fi
done

if [ "${status}" -eq 0 ]; then
  echo "Seneya icon declared by every web application"
fi
exit "${status}"
