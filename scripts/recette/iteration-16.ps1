#requires -Version 7.0
<#
.SYNOPSIS
    Aide à la recette de l'itération 16, pile Compose locale seulement (données fictives).
.DESCRIPTION
    À charger dans PowerShell 7 depuis la racine du dépôt : . ./scripts/recette/iteration-16.ps1
    Mode d'emploi : docs/realisation/recette/iteration-16.md, « Outils de la campagne ».
    Aucun jeton ni mot de passe n'est affiché. Les comptes sont ceux du jeu « Seed ».
#>

$RecetteRoot = Split-Path (Split-Path $PSScriptRoot)
$RecetteGateway = 'http://localhost:5160'
$RecetteKeycloak = 'http://localhost:8080'
$RecetteMailpit = 'http://localhost:8025'
$RecettePatientWeb = 'http://localhost:4201'
$RecettePhones = @{ P1 = '+2250700000001'; P2 = '+2250700000002' }
if (-not $global:RecetteSessions) { $global:RecetteSessions = @{} }

# Jeton d'un compte professionnel du jeu (client de développement healthy-e2e).
function Get-RecetteProToken([string]$Account) {
    (Invoke-RestMethod -Method Post "$RecetteKeycloak/realms/professionals/protocol/openid-connect/token" -Body @{
        grant_type = 'password'; client_id = 'healthy-e2e'; username = "$Account@recette.seneya.local"; password = 'seed-pro-password-1'
    }).access_token
}

function Read-RecetteToken([string]$Token) {
    $part = $Token.Split('.')[1].Replace('-', '+').Replace('_', '/')
    $part = $part.PadRight($part.Length + (4 - $part.Length % 4) % 4, '=')
    [Text.Encoding]::UTF8.GetString([Convert]::FromBase64String($part)) | ConvertFrom-Json
}

# Appel de la Gateway : affiche le statut HTTP, puis le code d'erreur ou le résultat.
function Invoke-RecetteApi([string]$Method, [string]$Path, [string]$Token, $Body, [string]$Establishment) {
    $headers = @{ Authorization = "Bearer $Token" }
    if ($Method -ne 'GET') { $headers['Idempotency-Key'] = [guid]::NewGuid().ToString() }
    if ($Establishment) { $headers['X-Establishment-Id'] = $Establishment }
    $options = @{ Method = $Method; Uri = "$RecetteGateway$Path"; Headers = $headers; SkipHttpErrorCheck = $true }
    if ($null -ne $Body) { $options.Body = ($Body | ConvertTo-Json -Depth 5); $options.ContentType = 'application/json' }
    $response = Invoke-WebRequest @options
    $text = if ($response.Content -is [byte[]]) { [Text.Encoding]::UTF8.GetString($response.Content) } else { $response.Content }
    [pscustomobject]@{ Status = [int]$response.StatusCode; Data = $(if ($text) { $text | ConvertFrom-Json }) }
}

<# .SYNOPSIS Affiche l'adresse web de chaque fiche du jeu, y compris la fiche non publiée de seed.pro13. #>
function Show-RecetteLinks {
    $rows = foreach ($n in 1..13) {
        $account = 'seed.pro{0:00}' -f $n
        $id = (Read-RecetteToken (Get-RecetteProToken $account)).professional_id
        $profile = Invoke-RestMethod "$RecetteGateway/api/v1/directory/professionals/$id" -SkipHttpErrorCheck -StatusCodeVariable status
        [pscustomobject]@{
            Compte = $account
            Praticien = $(if ($status -eq 200) { $profile.displayName } else { 'fiche non publiée' })
            Adresse = "$RecettePatientWeb/directory/professionals/$id"
        }
    }
    $rows | Format-Table -AutoSize -Wrap
}

<# .SYNOPSIS Affiche le dernier code de connexion envoyé à P1, P2 ou à un numéro. #>
function Show-RecetteCode([string]$Patient = 'P1') {
    $phone = $RecettePhones[$Patient] ?? $Patient
    $messages = Invoke-RestMethod "$RecetteKeycloak/realms/patients/sms-simulator/messages?phone=$([uri]::EscapeDataString($phone))"
    if (-not $messages) { "Aucun code pour $phone"; return }
    $messages[-1].message
}

<# .SYNOPSIS Affiche les derniers SMS (hors codes de connexion) reçus par P1 ou P2, heure d'Abidjan. #>
function Show-RecetteSms([string]$Patient = 'P1', [int]$Last = 5) {
    $phone = ($RecettePhones[$Patient] ?? $Patient).TrimStart('+')
    $found = Invoke-RestMethod "$RecetteMailpit/api/v1/search?query=to:$phone@sms.seneya.local&limit=$Last"
    foreach ($message in $found.messages) {
        $text = (Invoke-RestMethod "$RecetteMailpit/api/v1/message/$($message.ID)").Text.Trim()
        '{0:dd/MM HH:mm:ss}  ({1} caractères)  {2}' -f ([datetime]$message.Created).ToUniversalTime(), $text.Length, $text
    }
}

<# .SYNOPSIS Affiche les envois planifiés, envoyés, annulés ou en échec (heures d'Abidjan). #>
function Show-RecetteReminders([string]$Code) {
    $where = if ($Code -match '^RV-[A-Z0-9]{6}$') { "WHERE `"Code`" = '$Code'" } else { '' }
    $sql = 'SELECT "Code", "Kind", "Status", "Attempts", date_trunc(''second'', "DueAt") AS "DueAt", date_trunc(''second'', "NextAttemptAt") AS "NextAttemptAt" ' +
        "FROM `"ScheduledNotifications`" $where ORDER BY `"DueAt`" DESC LIMIT 30;"
    $sql | wsl docker exec -i -e PGPASSWORD=healthy_migrator_dev healthy-postgres psql -h 127.0.0.1 -U healthy_migrator -d HealthyNotification
}

<# .SYNOPSIS Active (provider_error) ou désactive (none) l'échec de tous les SMS ; seul le conteneur de Notification est recréé. #>
function Set-RecetteSmsFailure([ValidateSet('provider_error', 'timeout', 'invalid_recipient', 'none')][string]$Mode) {
    $label = { param($name) (wsl docker inspect healthy-postgres | ConvertFrom-Json)[0].Config.Labels.$name }
    $project = & $label 'com.docker.compose.project'
    $directory = & $label 'com.docker.compose.project.working_dir'
    wsl --cd $directory env "HEALTHY_SMS_FAILURE_MODE=$Mode" docker compose -p $project -f docker-compose.yml -f docker-compose.full.yml up -d --no-deps --no-build --wait notification-api
    if ($LASTEXITCODE -eq 0) { "Mode des SMS : $Mode" } else { Write-Error "Le conteneur de Notification n'a pas redémarré." }
}

<# .SYNOPSIS Recharge le jeu de recette (idempotent) ; consomme un code SMS de P1 et un de P2. #>
function Reset-RecetteData {
    $saved = $env:E2E__SeedEnabled, $env:E2E__AuthMode
    try {
        $env:E2E__SeedEnabled = 'true'; $env:E2E__AuthMode = 'Keycloak'
        dotnet test (Join-Path $RecetteRoot 'Healthy.E2E/Healthy.E2E.slnx') --filter 'Category=Seed'
    }
    finally { $env:E2E__SeedEnabled, $env:E2E__AuthMode = $saved }
}

# Session patient par code SMS (consomme un des cinq codes par heure du numéro la première fois, puis se renouvelle).
function Get-RecettePatientToken([string]$Patient) {
    $tokenUrl = "$RecetteKeycloak/realms/patients/protocol/openid-connect/token"
    $client = 'healthy-patient-web'
    if ($global:RecetteSessions[$Patient]) {
        $renewed = Invoke-RestMethod -Method Post $tokenUrl -SkipHttpErrorCheck -StatusCodeVariable status -Body @{
            grant_type = 'refresh_token'; client_id = $client; refresh_token = $global:RecetteSessions[$Patient]
        }
        if ($status -eq 200) { $global:RecetteSessions[$Patient] = $renewed.refresh_token; return $renewed.access_token }
    }

    $encode = { param($bytes) [Convert]::ToBase64String($bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_') }
    $verifier = & $encode ([Security.Cryptography.RandomNumberGenerator]::GetBytes(32))
    $challenge = & $encode ([Security.Cryptography.SHA256]::HashData([Text.Encoding]::ASCII.GetBytes($verifier)))
    $redirect = "$RecettePatientWeb/callback"
    $cookies = @{}
    # Redirections et cookies suivis à la main : les cookies « Secure » de Keycloak ne sont pas renvoyés en HTTP par .NET.
    $send = {
        param($Uri, $Form)
        for ($hop = 0; $hop -lt 10; $hop++) {
            $options = @{ Uri = $Uri; MaximumRedirection = 0; SkipHttpErrorCheck = $true; ErrorAction = 'SilentlyContinue' }
            if ($cookies.Count) { $options.Headers = @{ Cookie = (($cookies.GetEnumerator() | ForEach-Object { "$($_.Key)=$($_.Value)" }) -join '; ') } }
            if ($Form) { $options.Method = 'Post'; $options.Body = $Form }
            $page = Invoke-WebRequest @options
            foreach ($cookie in @($page.Headers['Set-Cookie'])) {
                if ($cookie) { $name, $value = $cookie.Split(';')[0].Split('=', 2); $cookies[$name] = $value }
            }
            $location = @($page.Headers['Location'])[0]
            if (-not $location) { return $page.Content }
            if ($location.StartsWith($redirect)) { return $location }
            $Uri = [uri]::new([uri]$Uri, $location).AbsoluteUri; $Form = $null
        }
    }
    $action = { param($html) [Net.WebUtility]::HtmlDecode([regex]::Match($html, '<form[^>]*action="([^"]*)"').Groups[1].Value) }

    $start = & $send "$RecetteKeycloak/realms/patients/protocol/openid-connect/auth?client_id=$client&redirect_uri=$([uri]::EscapeDataString($redirect))&response_type=code&scope=openid&state=recette&code_challenge=$challenge&code_challenge_method=S256"
    $codePage = & $send (& $action $start) @{ phone = $RecettePhones[$Patient] }
    if ($codePage -notmatch 'kc-sms-code-form') { throw "Aucun code envoyé à $Patient : cinq codes par heure au plus, réessayer plus tard." }
    $sms = [regex]::Match((Show-RecetteCode $Patient), '(?<!\d)\d{6}(?!\d)').Value
    $final = & $send (& $action $codePage) @{ code = $sms }
    $code = [regex]::Match($final, '[?&]code=([^&]+)').Groups[1].Value
    if (-not $code) { throw "La connexion de $Patient n'a pas abouti." }
    $session = Invoke-RestMethod -Method Post $tokenUrl -Body @{ grant_type = 'authorization_code'; client_id = $client; redirect_uri = $redirect; code = $code; code_verifier = $verifier }
    $global:RecetteSessions[$Patient] = $session.refresh_token
    $session.access_token
}

# Premier créneau libre de seed.pro07 (31 prochains jours).
function Get-RecetteSlot {
    $id = (Read-RecetteToken (Get-RecetteProToken 'seed.pro07')).professional_id
    $act = (Invoke-RestMethod "$RecetteGateway/api/v1/directory/professionals/$id").acts[0].id
    $from = [datetime]::UtcNow.ToString('yyyy-MM-ddTHH:mm:ssZ'); $to = [datetime]::UtcNow.AddDays(30).ToString('yyyy-MM-ddTHH:mm:ssZ')
    $slots = Invoke-RestMethod "$RecetteGateway/api/v1/slots?professionalId=$id&actId=$act&from=$from&to=$to"
    $slot = $slots | Select-Object -First 1
    if (-not $slot) { throw 'Aucun créneau libre chez seed.pro07.' }
    @{ professionalId = $id; siteId = $slot.siteId; actId = $act; start = $slot.start; slotId = $slot.id }
}

function Write-RecetteResult($Result, [int]$Status, [string]$Code) {
    $actual = "$($Result.Status) $($Result.Data.code)"
    if ($actual -eq "$Status $Code") { "OK  $actual" } else { "KO  reçu : $actual ; attendu : $Status $Code" }
}

<# .SYNOPSIS CT-16-005 : une réservation « payée en ligne » est refusée. #>
function Test-RecetteOnlinePayment {
    $body = (Get-RecetteSlot) + @{ paymentMode = 'online' }
    Write-RecetteResult (Invoke-RecetteApi POST '/api/v1/appointments' (Get-RecettePatientToken P1) $body) 409 'appointment.payment_mode_unavailable'
}

<# .SYNOPSIS CT-16-006 : la fiche non publiée de seed.pro13 n'offre aucun créneau. #>
function Test-RecetteUnpublishedSlots {
    $token = Get-RecetteProToken 'seed.pro13'
    $claims = Read-RecetteToken $token
    $acts = Invoke-RecetteApi GET '/api/v1/acts' $token $null $claims.establishments[0].id
    $from = [datetime]::UtcNow.ToString('yyyy-MM-ddTHH:mm:ssZ'); $to = [datetime]::UtcNow.AddDays(30).ToString('yyyy-MM-ddTHH:mm:ssZ')
    $slots = Invoke-WebRequest "$RecetteGateway/api/v1/slots?professionalId=$($claims.professional_id)&actId=$($acts.Data[0].id)&from=$from&to=$to"
    if ($slots.StatusCode -eq 200 -and $slots.Content -eq '[]') { 'OK  200, liste de créneaux vide' } else { "KO  $($slots.StatusCode) $($slots.Content)" }
}

<# .SYNOPSIS CT-16-007 : P2 ne peut pas réserver pour l'enfant de P1. #>
function Test-RecetteOtherChild {
    $children = Invoke-RecetteApi GET '/api/v1/patients/me/dependents' (Get-RecettePatientToken P1)
    $child = @($children.Data)[0].id
    if (-not $child) { throw 'P1 n''a pas de proche : relancer le jeu.' }
    $body = (Get-RecetteSlot) + @{ paymentMode = 'on_site'; patientId = $child }
    Write-RecetteResult (Invoke-RecetteApi POST '/api/v1/appointments' (Get-RecettePatientToken P2) $body) 404 'appointment.patient_not_found'
}

<# .SYNOPSIS CT-16-015 : annuler un rendez-vous déjà annulé (ou passé) est refusé. Un rendez-vous à venir n'est jamais touché. #>
function Test-RecetteCancelTwice([Parameter(Mandatory)][string]$Code) {
    $token = Get-RecettePatientToken P1
    $items = (Invoke-RecetteApi GET '/api/v1/appointments/mine?scope=past&pageSize=100' $token).Data.items
    $appointment = $items | Where-Object code -eq $Code | Select-Object -First 1
    if (-not $appointment) { throw "$Code n'est pas dans « Passés et annulés » de P1 : l'annuler d'abord à l'écran." }
    Write-RecetteResult (Invoke-RecetteApi POST "/api/v1/appointments/$($appointment.id)/cancel" $token @{}) 409 'appointment.invalid_transition'
}
