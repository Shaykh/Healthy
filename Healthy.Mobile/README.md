# Healthy.Mobile

Applications mobiles **.NET MAUI** de la plateforme Seneya : **Seneya** (patients, `ci.healthy.seneya.patient`) et **Seneya Pro** (professionnels, `ci.healthy.seneya.pro`). Socle de l'itération 10 : coque à deux onglets (Accueil, Paramètres), charte Vitalité, client d'API généré ; aucune authentification, aucun appel d'API et aucune donnée personnelle stockée à ce stade (connexion : itération 11).

La solution est **hors de `healthy.slnx`** : `dotnet build healthy.slnx` n'exige pas la charge de travail MAUI.

## Structure

| Projet | Cible | Rôle |
| --- | --- | --- |
| `src/Healthy.Mobile.Core` | `net10.0` | Client d'API généré (Kiota, `Api/Generated/`), `ApiProblem` (problem+json, décision sur le `code` stable), gestionnaire HTTP `CorrelationIdHandler` (`X-Correlation-ID`), `HealthyApiOptions` (URL de la Gateway), localisation (`.resx` français neutre et anglais, messages `errors.<code>`), ViewModels. **Aucune dépendance à MAUI**, à un projet d'application ni à `Healthy.Shared`. |
| `src/Healthy.Mobile.UI` | `net10.0-android` (+ `net10.0-ios`) | Ressources de la charte **liées** depuis `Healthy.DesignSystem` (3 XAML de `dist/maui/`, 8 polices de `fonts/maui/`), `HealthyApplication` (fusion des ressources dans l'ordre exigé), `UseHealthyDesignSystem()` (polices et alias), pages Accueil et Paramètres. |
| `src/Healthy.Mobile.Patient`, `src/Healthy.Mobile.Pro` | `net10.0-android` (+ `net10.0-ios`) | Applications : `MauiProgram`, `AppShell`, `.resx` propres (titre, accueil), icône et écran de démarrage Seneya liés depuis `Healthy.DesignSystem/assets/logos/`. Elles ne se référencent pas. |
| `tests/Healthy.Mobile.Core.Tests` | `net10.0` | xUnit, Shouldly. |
| `tests/Healthy.Mobile.ArchitectureTests` | `net10.0` | NetArchTest sur Core ; lecture des `.csproj` et des sources pour les projets MAUI (non chargeables par un projet `net10.0`). |

Cibles : Android (API 26 minimum, `SupportedOSPlatformVersion`) toujours ; iOS (15) seulement sur macOS ou avec `-p:HealthyMobileIos=true`, et `-p:HealthyMobileAndroid=false` retire Android (voir `build/Maui.props`). La cible iOS ne se construit qu'en CI, sur macOS (workflow `mobile-ios.yml`, déclenchement manuel et hebdomadaire).

## Prérequis du poste

À installer **une fois, par le développeur** (rien n'est installé par les scripts du dépôt) :

| Prérequis | Version constatée au 04/12/2026 |
| --- | --- |
| SDK .NET | 10.0.403 (`global.json`), SDK 10.0.400 pour les manifestes de charges de travail |
| Charge de travail | `dotnet workload install maui-android` : `maui-android` **10.0.110** (ensemble de charges de travail 10.0.404 ; la CI épingle `--version 10.0.404`) |
| Android SDK | plateformes android-34 à 37.0, build-tools 36.0.0, platform-tools, emulator, image système `android-37.0` ; variable `ANDROID_HOME` |
| JDK | 21 (`JAVA_HOME`) |
| Émulateur ou appareil | AVD `Medium_Phone_API_37.0` (x86_64) ; appareil Android d'entrée de gamme pour la mesure du budget (CT-10-011) |

Pas de charge de travail iOS sous Windows (pas de Mac) : la cible `net10.0-ios` est construite par la CI (`mobile-ios.yml`). Sur macOS : `dotnet workload install maui` (Android et iOS).

## Commandes

```powershell
dotnet test Healthy.Mobile/tests/Healthy.Mobile.Core.Tests
dotnet test Healthy.Mobile/tests/Healthy.Mobile.ArchitectureTests
dotnet build Healthy.Mobile/src/Healthy.Mobile.Patient -f net10.0-android -c Release   # APK : bin/Release/net10.0-android/ci.healthy.seneya.patient-Signed.apk
dotnet build Healthy.Mobile/src/Healthy.Mobile.Pro -f net10.0-android -c Release
dotnet format Healthy.Mobile/Healthy.Mobile.slnx --verify-no-changes
```

Installer sur un émulateur ou un appareil branché : `adb install -r <apk>` ou `dotnet build Healthy.Mobile/src/Healthy.Mobile.Patient -f net10.0-android -t:Install`. Depuis l'émulateur Android, la Gateway de développement est `http://10.0.2.2:5160` (valeur par défaut de `HealthyApiOptions` en Debug) ; en Release, la valeur par défaut est le premier serveur du contrat, à surcharger par la section `HealthyApi` de la configuration.

## Client d'API généré (Kiota)

Le client est généré depuis `docs/api-reference/openapi.yaml` (79 opérations) par l'outil **local** `microsoft.openapi.kiota` (version exacte dans `.config/dotnet-tools.json`, aucune installation globale), **versionné** dans `src/Healthy.Mobile.Core/Api/Generated/` et contrôlé par la CI : régénération puis `git diff --exit-code`.

```powershell
pwsh Healthy.Mobile/scripts/generate-api.ps1
```

```bash
bash Healthy.Mobile/scripts/generate-api.sh      # commande équivalente (CI) : dotnet tool restore, puis dotnet kiota generate --clean-output ...
```

Ne jamais modifier à la main le dossier `Generated/` (il est vidé à chaque génération). Les fichiers du dossier sont forcés en LF (`.gitattributes`), comme le contrat. Le code généré est exclu de `dotnet format` et des analyseurs (`Healthy.Mobile/.editorconfig`, `generated_code`) et de la mesure de couverture (`check-coverage.sh`). Une erreur HTTP se lit par `ApiProblem` (`ApiProblemReader.ReadAsync`, ou `ApiProblem.From` sur le `Problem` levé par le client) ; le message affiché se déduit du `code` stable (`Localizer.ErrorMessage`).

## Charte et ressources

Les ressources de la charte ne sont **jamais copiées** : `Healthy.Mobile.UI.csproj` lie `Healthy.DesignSystem/dist/maui/*.xaml` et `fonts/maui/*.ttf` (éléments `MauiXaml` et `MauiFont` avec `Link`), et les applications lient les logos (`MauiIcon`, `MauiSplashScreen`, `MauiImage`). Toute modification de `Healthy.DesignSystem/tokens/` se répercute après `npm run check` et commit de `dist/`. Les interfaces n'utilisent que les rôles (`HyTextPrimaryLight`…), avec `AppThemeBinding` pour le thème clair et sombre ; icônes par la police `MaterialSymbolsRounded`.

## Budget (guide de conception C.2)

Démarrage à froid < 4 s, APK < 40 Mo, mémoire < 200 Mo, mesurés sur un Android d'entrée de gamme réel (CT-10-011). Le job `mobile` publie la taille des APK Release dans son résumé et avertit au-delà de 40 Mo (non bloquant jusqu'à l'itération 19).
