#!/usr/bin/env bash
# Interdit les couleurs en dur dans les feuilles de style (.scss, .css) d'un répertoire (D4 de l'itération 10, règle de CLAUDE.md :
# « jamais une couleur en dur », les interfaces n'utilisent que les rôles --hy-color-* de la charte).
#
# Usage : check-hardcoded-colors.sh <repertoire>      (CI : Healthy.Web/projects)
#   Motifs refusés : #RGB, #RRGGBB, #RRGGBBAA (hexadécimal de 3 à 8 chiffres), rgb(, rgba(, hsl(, hsla(.
#   Admis : transparent, currentColor, inherit et var(--hy-...) (aucun de ces motifs n'est refusé).
#   Les lignes de commentaire de ligne (// ...) sont ignorées.
#   Exceptions : .github/hardcoded-colors-allowlist.txt (variable HARDCODED_COLORS_ALLOWLIST pour un autre fichier) ;
#   une ligne « chemin:motif » (le chemin se termine par le chemin relevé, le motif est un texte contenu dans la ligne),
#   précédée d'un commentaire (#) qui justifie l'exception.
# Sortie : code 1 et liste des occurrences (fichier:ligne:texte), sinon code 0.
set -euo pipefail

dir="${1:?directory to scan}"
allowlist="${HARDCODED_COLORS_ALLOWLIST:-.github/hardcoded-colors-allowlist.txt}"

if [ ! -d "${dir}" ]; then
  echo "::error::Directory not found: ${dir}"
  exit 2
fi

pattern='#[0-9a-fA-F]{3,8}\b|rgba?\(|hsla?\('

# Exceptions : une entrée « chemin:motif » par ligne ; lignes vides et commentaires (#) ignorés.
entries=()
if [ -f "${allowlist}" ]; then
  while IFS= read -r line || [ -n "${line}" ]; do
    line="${line%$'\r'}"
    case "${line}" in '' | '#'*) continue ;; esac
    entries+=("${line}")
  done < "${allowlist}"
fi

is_allowed() { # $1 = fichier, $2 = texte de la ligne
  local entry path motif
  for entry in "${entries[@]+"${entries[@]}"}"; do
    path="${entry%%:*}"
    motif="${entry#*:}"
    if [[ "$1" == *"${path}" && "$2" == *"${motif}"* ]]; then
      return 0
    fi
  done
  return 1
}

found=0
while IFS= read -r hit; do
  file="${hit%%:*}"
  rest="${hit#*:}"
  text="${rest#*:}"
  # Commentaire de ligne (// ...) : ignoré.
  if [[ "${text}" =~ ^[[:space:]]*// ]]; then
    continue
  fi
  if is_allowed "${file}" "${text}"; then
    continue
  fi
  echo "${file}:${rest}"
  found=1
done < <(grep -rnE --include='*.scss' --include='*.css' "${pattern}" "${dir}" | tr -d '\r' || true)

if [ "${found}" -ne 0 ]; then
  echo "::error::Hardcoded colors found: use the --hy-color-* roles (or add a justified entry to ${allowlist})"
  exit 1
fi
echo "No hardcoded color in ${dir}"
