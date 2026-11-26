#!/usr/bin/env bash
# Analyse les rapports d'audit des dependances (D9, D34) : echec sur un avis High ou Critical, sauf exception active
# listee dans .github/audit-exceptions.md.
#
# Usage : check-audit.sh <fichier-exceptions> <rapport.json>...
#   Rapports acceptes : sortie de `dotnet list <solution> package --vulnerable --include-transitive --format json`
#                       et de `npm audit --json`.
#   AUDIT_TODAY (AAAA-MM-JJ) : date du jour (defaut : date UTC), utile aux tests.
set -euo pipefail

exceptions="${1:?exceptions file}"
shift
today="${AUDIT_TODAY:-$(date -u +%F)}"
summary="${GITHUB_STEP_SUMMARY:-/dev/null}"

# Exceptions actives : identifiant|package (minuscules) pour chaque ligne de tableau dont la date de reexamen n'est pas depassee.
active=$(mktemp)
trap 'rm -f "${active}" "${findings:-}"' EXIT
while IFS='|' read -r _ id pkg _ review _; do
  id=$(echo "${id}" | xargs)
  pkg=$(echo "${pkg}" | xargs)
  review=$(echo "${review}" | xargs)
  [[ "${review}" =~ ^[0-9]{4}-[0-9]{2}-[0-9]{2}$ ]] || continue
  if [[ "${review}" < "${today}" ]]; then
    echo "::warning::Audit exception ${id} (${pkg}) expired on ${review}: it no longer applies"
    continue
  fi
  echo "${id,,}|${pkg,,}" >> "${active}"
done < <(grep '^|' "${exceptions}")

findings=$(mktemp)
for report in "$@"; do
  if jq -e 'has("projects")' "${report}" > /dev/null 2>&1; then
    # dotnet list package : paquets de premier niveau et transitifs, un avis par vulnerabilite
    if jq -e '[.problems[]? | select(.level == "error")] | length > 0' "${report}" > /dev/null; then
      echo "::error::dotnet list package reported errors in ${report}"
      jq -r '.problems[] | "\(.level): \(.text)"' "${report}"
      exit 1
    fi
    jq -r '.projects[]? | .frameworks[]? | ((.topLevelPackages // []) + (.transitivePackages // []))[]
           | .id as $id | .vulnerabilities[]?
           | [(.advisoryurl | split("/") | last), $id, (.severity | ascii_downcase)] | @tsv' "${report}" >> "${findings}"
  elif jq -e 'has("vulnerabilities")' "${report}" > /dev/null 2>&1; then
    # npm audit : les avis sont les elements objet de `via`
    jq -r '.vulnerabilities | to_entries[] | .value.via[]? | select(type == "object")
           | [(.url | split("/") | last), .name, (.severity | ascii_downcase)] | @tsv' "${report}" >> "${findings}"
  else
    echo "::error::Unrecognized audit report: ${report}"
    exit 1
  fi
done
sort -u "${findings}" -o "${findings}"

failed=0
{
  echo "### Dependency audit"
  echo
  echo "| Advisory | Package | Severity | Status |"
  echo "| --- | --- | --- | --- |"
} >> "${summary}"
while IFS=$'\t' read -r id pkg severity; do
  [ -n "${id}" ] || continue
  status="reported"
  case "${severity}" in
    high | critical)
      if grep -qxF "${id,,}|${pkg,,}" "${active}"; then
        status="exception"
      else
        status="BLOCKING"
        failed=1
        echo "::error::${severity} vulnerability ${id} in ${pkg} (add a dated exception to ${exceptions} or upgrade)"
      fi
      ;;
  esac
  echo "| ${id} | ${pkg} | ${severity} | ${status} |" >> "${summary}"
  echo "${severity} ${id} ${pkg}: ${status}"
done < "${findings}"

if [ ! -s "${findings}" ]; then
  echo "No vulnerability reported."
  echo "| (none) | | | |" >> "${summary}"
fi
exit "${failed}"
