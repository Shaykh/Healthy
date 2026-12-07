<#
.SYNOPSIS
  Régénère le client d'API .NET (Kiota) de Healthy.Mobile.Core depuis docs/api-reference/openapi.yaml (D6).
.DESCRIPTION
  Le client généré est versionné ; la CI exécute la commande équivalente (generate-api.sh) puis `git diff --exit-code`.
  La version de Kiota est fixée dans .config/dotnet-tools.json (outil local, aucune installation globale).
  Commande équivalente pour bash : Healthy.Mobile/scripts/generate-api.sh
#>
$ErrorActionPreference = 'Stop'
$root = Resolve-Path (Join-Path $PSScriptRoot '..\..')
Push-Location $root
try {
    dotnet tool restore
    if ($LASTEXITCODE -ne 0) { throw 'dotnet tool restore failed' }
    dotnet kiota generate `
        --openapi docs/api-reference/openapi.yaml `
        --language CSharp `
        --class-name HealthyApiClient `
        --namespace-name Healthy.Mobile.Core.Api.Generated `
        --output Healthy.Mobile/src/Healthy.Mobile.Core/Api/Generated `
        --exclude-backward-compatible `
        --clean-output `
        --log-level Warning
    if ($LASTEXITCODE -ne 0) { throw 'kiota generate failed' }
}
finally {
    Pop-Location
}
