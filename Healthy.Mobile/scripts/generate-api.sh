#!/usr/bin/env bash
# Régénère le client d'API .NET (Kiota) de Healthy.Mobile.Core depuis docs/api-reference/openapi.yaml (D6).
# Équivalent bash de generate-api.ps1, utilisé par le job `mobile` de la CI (suivi de `git diff --exit-code`).
# La version de Kiota est fixée dans .config/dotnet-tools.json (outil local).
set -euo pipefail

cd "$(dirname "${BASH_SOURCE[0]}")/../.."

dotnet tool restore
dotnet kiota generate \
  --openapi docs/api-reference/openapi.yaml \
  --language CSharp \
  --class-name HealthyApiClient \
  --namespace-name Healthy.Mobile.Core.Api.Generated \
  --output Healthy.Mobile/src/Healthy.Mobile.Core/Api/Generated \
  --exclude-backward-compatible \
  --clean-output \
  --log-level Warning
