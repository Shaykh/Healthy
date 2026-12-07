<#
.SYNOPSIS
  Mesure de référence du budget Android (CT-10-011) : taille de l'APK, démarrage à froid et mémoire des applications Patient et Pro.
.DESCRIPTION
  Prérequis : un seul appareil branché en débogage USB (`adb devices` le liste avec l'état `device`), les deux applications installées
  en Release (CT-10-010) et les APK construits (`dotnet build … -f net10.0-android -c Release`).
  adb est lu dans $env:ANDROID_HOME\platform-tools : rien n'est installé ni ajouté au PATH.
  Pour chaque application :
  - taille de l'APK signé (budget 40 Mo) ;
  - démarrage à froid : `am start -W -S` (arrêt forcé puis lancement), `TotalTime`, moyenne de -Runs mesures (budget 4 s) ;
  - mémoire : `dumpsys meminfo`, `TOTAL PSS` quelques secondes après le dernier lancement (budget 200 Mo).
  Le script n'échoue pas sur un budget dépassé : les valeurs sont à consigner dans la note (budget bloquant à l'itération 19).
.PARAMETER Runs
  Nombre de démarrages à froid par application (5 par défaut).
.EXAMPLE
  pwsh Healthy.Mobile/scripts/measure-android.ps1
#>
param([int] $Runs = 5)

$ErrorActionPreference = 'Stop'
$adb = Join-Path $env:ANDROID_HOME 'platform-tools\adb.exe'
if (-not $env:ANDROID_HOME -or -not (Test-Path $adb)) { throw "adb not found: set ANDROID_HOME to the Android SDK (expected $adb)." }
$root = Resolve-Path (Join-Path $PSScriptRoot '..\..')

$devices = @(& $adb devices | Select-Object -Skip 1 | Where-Object { $_ -match '\tdevice$' })
if ($devices.Count -ne 1) { throw "Exactly one authorized device is expected, found $($devices.Count) (see 'adb devices')." }

function Assert-ScreenUnlocked {
    # Écran éteint ou verrouillé : Android renvoie « LaunchState: UNKNOWN » sans TotalTime, la mesure est impossible.
    $awake = (& $adb shell dumpsys power | Select-String 'mWakefulness=Awake') -ne $null
    $locked = (& $adb shell dumpsys window | Select-String 'isKeyguardShowing=true') -ne $null
    if (-not $awake -or $locked) {
        throw 'The device screen is off or locked: unlock it, keep it on (Developer options > Stay awake while charging), then run again.'
    }
}

function Get-Prop([string] $name) { (& $adb shell getprop $name).Trim() }
Assert-ScreenUnlocked
Write-Host ("Device: {0} {1} ({2}), Android {3} (API {4}), RAM {5}" -f `
    (Get-Prop 'ro.product.manufacturer'), (Get-Prop 'ro.product.model'), (Get-Prop 'ro.product.device'),
    (Get-Prop 'ro.build.version.release'), (Get-Prop 'ro.build.version.sdk'),
    ((& $adb shell cat /proc/meminfo | Select-Object -First 1) -replace '\s+', ' ').Trim())

$apps = @(
    @{ Name = 'Patient'; Package = 'ci.healthy.seneya.patient'; Project = 'Healthy.Mobile.Patient' },
    @{ Name = 'Pro'; Package = 'ci.healthy.seneya.pro'; Project = 'Healthy.Mobile.Pro' }
)

$results = foreach ($app in $apps) {
    $apk = Join-Path $root "Healthy.Mobile\src\$($app.Project)\bin\Release\net10.0-android\$($app.Package)-Signed.apk"
    $apkMb = if (Test-Path $apk) { [math]::Round((Get-Item $apk).Length / 1MB, 1) } else { $null }

    $activity = (& $adb shell cmd package resolve-activity --brief $app.Package | Select-Object -Last 1).Trim()
    if ($activity -notmatch '/') { throw "$($app.Package) is not installed on the device (run CT-10-010 first)." }

    $times = for ($i = 1; $i -le $Runs; $i++) {
        $output = & $adb shell am start -W -S $activity
        $line = $output | Select-String 'TotalTime:\s*(\d+)'
        if (-not $line) {
            Assert-ScreenUnlocked
            throw "No TotalTime for $activity :`n$($output -join "`n")"
        }
        $ms = [int] $line.Matches[0].Groups[1].Value
        Write-Host ("  {0} cold start {1}/{2}: {3} ms" -f $app.Name, $i, $Runs, $ms)
        Start-Sleep -Seconds 2
        $ms
    }

    Start-Sleep -Seconds 3
    $meminfo = & $adb shell dumpsys meminfo $app.Package
    $pss = $meminfo | Select-String 'TOTAL PSS:\s*(\d+)'
    if (-not $pss) { $pss = $meminfo | Select-String '^\s*TOTAL\s+(\d+)' }
    $pssMb = if ($pss) { [math]::Round([int] $pss.Matches[0].Groups[1].Value / 1024, 1) } else { $null }
    & $adb shell am force-stop $app.Package

    [pscustomobject]@{
        Application    = $app.Name
        'APK (Mo)'     = $apkMb
        'Froid moy (ms)' = [int] ($times | Measure-Object -Average).Average
        'Froid min-max (ms)' = "{0}-{1}" -f ($times | Measure-Object -Minimum).Minimum, ($times | Measure-Object -Maximum).Maximum
        'PSS (Mo)'     = $pssMb
        'Budgets'      = (@(
            $(if ($null -eq $apkMb -or $apkMb -gt 40) { 'APK' }),
            $(if (($times | Measure-Object -Average).Average -gt 4000) { 'froid' }),
            $(if ($null -eq $pssMb -or $pssMb -gt 200) { 'mémoire' })
        ) | Where-Object { $_ }) -join ', ' | ForEach-Object { if ($_) { "DÉPASSÉ : $_" } else { 'OK' } }
    }
}

# Tailles en Mio (1 Mio = 1 048 576 octets), comparées aux budgets de 40 Mo et 200 Mo.
$results | Format-Table -AutoSize -Wrap
