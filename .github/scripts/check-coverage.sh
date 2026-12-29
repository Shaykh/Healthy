#!/usr/bin/env bash
# Mesure la couverture de lignes d'une solution et la compare au seuil de .github/coverage-thresholds.json (D31).
#
# Usage : check-coverage.sh <nom> <repertoire-resultats-coverlet> <repertoire-sortie>
#   <nom>   : nom de la solution (cle du fichier de seuils) ; les assemblies mesures sont Healthy.<nom>*
#   COVERAGE_ENFORCE=false : publie la couverture sans seuil (job d'integration, non bloquant)
#   COVERAGE_ASSEMBLY_PREFIX : surcharge du prefixe d'assemblies (defaut : Healthy.<nom>)
#   COVERAGE_THRESHOLDS : fichier de seuils (defaut : .github/coverage-thresholds.json)
#   COVERAGE_FILE_FILTERS : filtres de fichiers de ReportGenerator (defaut : -*Migrations*) ; le job mobile y ajoute le client Kiota genere
#                           (-*Healthy.Mobile.Core*Api*Generated*) et le code genere par .NET pour les expressions regulieres (-*RegexGenerator.g.cs), pour que le filtre ne touche pas les solutions back-end
set -euo pipefail

name="${1:?name}"
results="${2:?coverlet results directory}"
out="${3:?output directory}"
prefix="${COVERAGE_ASSEMBLY_PREFIX:-Healthy.${name}}"
thresholds="${COVERAGE_THRESHOLDS:-.github/coverage-thresholds.json}"
enforce="${COVERAGE_ENFORCE:-true}"
file_filters="${COVERAGE_FILE_FILTERS:--*Migrations*}"

if ! find "${results}" -name coverage.cobertura.xml -print -quit 2> /dev/null | grep -q .; then
  echo "::error::No coverlet report (coverage.cobertura.xml) under ${results}"
  exit 1
fi

dotnet tool restore > /dev/null
mkdir -p "${out}"
# Tests, assemblies de tests (Testing) et migrations EF sont exclus de la mesure ; le client d'API genere (Kiota) l'est par COVERAGE_FILE_FILTERS.
dotnet reportgenerator \
  "-reports:${results}/**/coverage.cobertura.xml" \
  "-targetdir:${out}" \
  "-reporttypes:JsonSummary;MarkdownSummaryGithub" \
  "-assemblyfilters:+${prefix}*;-*Tests*;-*.Testing" \
  "-filefilters:${file_filters}" \
  "-title:${name}" > "${out}/reportgenerator.log" 2>&1 || {
  cat "${out}/reportgenerator.log"
  echo "::error::ReportGenerator failed for ${name} (see the log above)"
  exit 1
}

line=$(jq '.summary.linecoverage' "${out}/Summary.json")
if [ "${line}" = "null" ]; then
  echo "::error::No coverage data for assemblies '${prefix}*' in ${results}"
  exit 1
fi
floor=$(jq -n --argjson l "${line}" '$l | floor')

summary="${GITHUB_STEP_SUMMARY:-/dev/null}"
{
  echo "### Coverage: ${name}"
  echo
  echo "Line coverage: **${line}%** (floor ${floor}%)."
} >> "${summary}"

if [ "${enforce}" != "true" ]; then
  echo "Coverage ${name}: ${line}% (not enforced)."
  echo "Threshold: none (informational)." >> "${summary}"
  cat "${out}/SummaryGithub.md" >> "${summary}"
  exit 0
fi

threshold=$(jq -r --arg s "${name}" '.[$s] // empty' "${thresholds}")
if [ -z "${threshold}" ]; then
  echo "::error::No coverage threshold for '${name}' in ${thresholds}"
  exit 1
fi

echo "Threshold: **${threshold}%**." >> "${summary}"
cat "${out}/SummaryGithub.md" >> "${summary}"

if [ "${floor}" -lt "${threshold}" ]; then
  echo "::error::Line coverage of ${name} is ${line}% (floor ${floor}%), below the threshold of ${threshold}%"
  exit 1
fi
if [ "${floor}" -gt "${threshold}" ]; then
  echo "::notice::Coverage of ${name} (floor ${floor}%) is above its threshold (${threshold}%): raise the threshold in ${thresholds} (ratchet rule, D7)"
fi
echo "Coverage ${name}: ${line}% >= ${threshold}%."
