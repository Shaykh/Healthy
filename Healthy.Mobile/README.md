# Healthy.Mobile

Applications mobiles **.NET MAUI** de la plateforme Seneya : **Seneya** (patients, `ci.healthy.seneya.patient`) et **Seneya Pro** (professionnels, `ci.healthy.seneya.pro`). Socle de l'itération 10 (coque, charte Vitalité, client d'API généré) ; **itération 11 : Seneya (patient) se connecte** par numéro de téléphone et code SMS, se déverrouille par la biométrie, et appelle `GET /health` de la Gateway (voir « Connexion de l'application Patient »). **Itération 15 : Seneya Pro se connecte** (OIDC, TOTP par la page Keycloak, biométrie) et lit l'agenda en lecture seule ; **Itération 16 : Seneya (patient) réserve et suit ses rendez-vous** (voir « Réservation » ci-dessous). `SecureStorage` garde le jeton de rafraîchissement et, depuis l'itération 16, une copie chiffrée des prochains rendez-vous.

La solution est **hors de `healthy.slnx`** : `dotnet build healthy.slnx` n'exige pas la charge de travail MAUI.

## Structure

| Projet | Cible | Rôle |
| --- | --- | --- |
| `src/Healthy.Mobile.Core` | `net10.0` | Client d'API généré (Kiota, `Api/Generated/`) bâti sur `IHttpClientFactory` (`AddHealthyApiClient`, REV-10-013), `ApiProblem` (problem+json, décision sur le `code` stable), gestionnaires HTTP `CorrelationIdHandler` (`X-Correlation-ID`) et `BearerTokenHandler`, `HealthyApiOptions` (URL de la Gateway), `GatewayHealthChecker` (`GET /health`), **`Authentication/`** (`SessionPolicy` : règle de décision connexion / déverrouillage / OTP ; `SessionService` ; interfaces `IAuthenticationService`, `ISecureTokenStore`, `IDeviceUnlock`, implémentées dans `Healthy.Mobile.UI`), `AccountViewModel`, localisation (`.resx` français neutre et anglais, messages `errors.<code>`), ViewModels. **Aucune dépendance à MAUI**, à un projet d'application ni à `Healthy.Shared`. |
| `src/Healthy.Mobile.UI` | `net10.0-android` (+ `net10.0-ios`) | Ressources de la charte **liées** depuis `Healthy.DesignSystem` (3 XAML de `dist/maui/`, 8 polices de `fonts/maui/`), `HealthyApplication` (fusion des ressources dans l'ordre exigé), `UseHealthyDesignSystem()` (polices et alias), pages Accueil et Paramètres. |
| `src/Healthy.Mobile.Patient`, `src/Healthy.Mobile.Pro` | `net10.0-android` (+ `net10.0-ios`) | Applications : `MauiProgram`, `AppShell`, `.resx` propres (titre, accueil), icône et écran de démarrage Seneya liés depuis `Healthy.DesignSystem/assets/logos/`. Elles ne se référencent pas. **L'authentification mobile est écrite une seule fois dans `Healthy.Mobile.UI/Authentication/`** (client OIDC `Duende.IdentityModel.OidcClient` sur `WebAuthenticator`, `SecureStorage`, biométrie `Plugin.Maui.Biometric` ; seul UI embarque ces bibliothèques, règle d'architecture) et chaque application fournit ses options (`HealthyAuthOptions` : realm, client, redirection, durée de session, clé de stockage). **Patient** ajoute `Pages/AccountPage` (clé de session `healthy.session`, **figée par un test**) ; **Pro** (itération 15) : client `healthy-pro-mobile`, clé `healthy.pro.session`, `Pages/AccountPage` (connexion, déverrouillage, choix de l'établissement actif) et `Pages/AgendaPage`, pas la carte. |
| `tests/Healthy.Mobile.Core.Tests` | `net10.0` | xUnit, Shouldly. |
| `tests/Healthy.Mobile.ArchitectureTests` | `net10.0` | NetArchTest sur Core ; lecture des `.csproj` et des sources pour les projets MAUI (non chargeables par un projet `net10.0`). |

Cibles : Android (API 26 minimum, `SupportedOSPlatformVersion`) toujours ; iOS (15) seulement sur macOS ou avec `-p:HealthyMobileIos=true`, et `-p:HealthyMobileAndroid=false` retire Android (voir `build/Maui.props`). La cible iOS ne se construit qu'en CI, sur macOS (workflow `mobile-ios.yml`, déclenchement manuel et hebdomadaire).

## Prérequis du poste

À installer **une fois, par le développeur** (rien n'est installé par les scripts du dépôt) :

| Prérequis | Version constatée au 04/12/2026 |
| --- | --- |
| SDK .NET | 10.0.403 (`global.json`), SDK 10.0.400 pour les manifestes de charges de travail |
| Charge de travail Android | `dotnet workload install maui-android` : `maui-android` **10.0.110** (ensemble de charges de travail 10.0.404 ; la CI épingle `--version 10.0.404`) |
| Android SDK | plateformes android-34 à 37.0, build-tools 36.0.0, platform-tools, emulator, image système `android-37.0` ; variable `ANDROID_HOME` |
| JDK | 21 (`JAVA_HOME`) |
| Émulateur ou appareil | AVD `Medium_Phone_API_37.0` (x86_64) ; appareil Android d'entrée de gamme pour la mesure du budget (CT-10-011) |

Pas de charge de travail iOS sous Windows (pas de Mac) : la cible `net10.0-ios` est construite par la CI (`mobile-ios.yml`, image `macos-26`, Xcode 26.6, qui affiche `xcodebuild -version` et `dotnet workload list`). Sur macOS : `dotnet workload install maui-ios --version 10.0.401` avec Xcode 26.6 (l'ensemble 10.0.404 exigerait Xcode 27.2).

## Monter les versions MAUI (procédure)

Trois éléments forment un ensemble et se relèvent **ensemble**, dans une seule PR : le paquet `Microsoft.Maui.Controls` (`Directory.Packages.props`), l'ensemble de charges de travail (`--version 10.0.4xx` dans `ci.yml`, job `mobile`, et dans `mobile-ios.yml`) et, pour iOS, la version de Xcode exigée par ce jeu (notes de version de .NET for iOS, <https://github.com/dotnet/macios/releases>, rubrique « Xcode x.y is required with this release »). Dependabot ne propose donc **pas** `Microsoft.Maui.Controls` (entrées `ignore` de `.github/dependabot.yml`).

1. Choisir l'ensemble de charges de travail (`dotnet workload search`, `dotnet workload update --print-download-link-only`) et relever la version de `maui-android` qu'il porte.
2. Aligner `Microsoft.Maui.Controls` sur cette version, puis les `--version` des deux workflows.
3. Relever le Xcode de `mobile-ios.yml` (image `macos-N` qui le porte et, si nécessaire, `sudo xcode-select -s /Applications/Xcode_<version>.app`).
4. Mettre à jour le tableau des prérequis ci-dessus et la note de réalisation, puis déclencher `mobile-ios` à la main.

Couples constatés au 04/12/2026, avec `Microsoft.Maui.Controls` **10.0.110** commun aux deux plateformes :

| Plateforme | Ensemble (`--version`) | Contenu | Xcode |
| --- | --- | --- | --- |
| Android (`ci.yml`, job `mobile`) | **10.0.404** | `maui-android` 10.0.110 | sans objet |
| iOS (`mobile-ios.yml`) | **10.0.401** | .NET for iOS **26.5.10318**, manifeste MAUI 10.0.20 | **26.6** (`/Applications/Xcode_26.6.app`, image `macos-26`) |

Les deux ensembles **diffèrent volontairement** : 10.0.404 porte .NET for iOS 27.2.10000, qui exige Xcode 27.2 (macOS 26.6 ou plus), absent de l'image `macos-26` (Xcode 26.0.1 à 26.6). Les ensembles 10.0.401.1 à 10.0.403 portent iOS 27.0 ou 27.1 (Xcode 27.0 ou 27.1), également absents ; 10.0.400.x et 10.0.401 portent iOS 26.5 (Xcode 26.6). Le paquet `Microsoft.Maui.Controls` 10.0.110 n'impose qu'une charge de travail MAUI d'au moins 10.0.0 (`MauiMinimumSupportedWorkloadVersion`), que le manifeste 10.0.20 de l'ensemble iOS satisfait. **Montée conjointe** : appliquer la procédure ci-dessus aux deux plateformes ; aligner de nouveau iOS sur l'ensemble Android quand une image de runner porte le Xcode exigé par le .NET for iOS de cet ensemble (README des images : Xcode 27.2 pour 10.0.404), puis supprimer la différence d'ensemble et son commentaire dans `mobile-ios.yml`. Si l'association du manifeste MAUI 10.0.20 et du paquet 10.0.110 se révélait incompatible au premier déclenchement de `mobile-ios` (CT-10-012), les issues sont d'attendre l'image portant Xcode 27.2 ou de construire iOS sur un exécuteur auto-hébergé.

## Commandes

```powershell
dotnet test Healthy.Mobile/tests/Healthy.Mobile.Core.Tests
dotnet test Healthy.Mobile/tests/Healthy.Mobile.ArchitectureTests
dotnet build Healthy.Mobile/src/Healthy.Mobile.Patient -f net10.0-android -c Release   # APK : bin/Release/net10.0-android/ci.healthy.seneya.patient-Signed.apk
dotnet build Healthy.Mobile/src/Healthy.Mobile.Pro -f net10.0-android -c Release
dotnet format Healthy.Mobile/Healthy.Mobile.slnx --verify-no-changes
```

Installer sur un émulateur ou un appareil branché (Debug : l'URL de la Gateway et de Keycloak vue depuis l'émulateur est `10.0.2.2`, voir la section suivante) : `adb install -r <apk>` ou `dotnet build Healthy.Mobile/src/Healthy.Mobile.Patient -f net10.0-android -t:Install`. La Gateway de développement vue depuis l'émulateur Android est `http://10.0.2.2:5160` (valeur par défaut de `HealthyApiOptions` en Debug) ; en Release, la valeur par défaut est le premier serveur du contrat, à surcharger par la section `HealthyApi` de la configuration.

## Connexion de l'application Patient (itération 11)

Parcours (US-001, US-002, D12, D17) : au démarrage, `SessionPolicy` décide d'après le jeton de rafraîchissement mémorisé (`SecureStorage`) : **aucun jeton** → connexion par SMS ; **moins de 90 jours** → déverrouillage par la biométrie ou le code de l'appareil (`BiometricPrompt`, biométrie faible ou code de l'appareil), puis rafraîchissement du jeton **sans OTP** (la fenêtre de 90 jours est glissante) ; **jeton refusé par Keycloak** (session révoquée) **ou de 90 jours ou plus** → nouvelle connexion par OTP avec un message. Sans verrouillage d'écran sur l'appareil, le déverrouillage est impossible : l'application le dit et propose la connexion par SMS. Après connexion, l'écran Compte affiche « Compte créé, profil à compléter » (le profil est l'écran de l'itération 13) et le résultat de `GET /health` de la Gateway. Le client OIDC est `healthy-patient-mobile` (public, PKCE S256, portée `openid offline_access`, redirection `ci.healthy.seneya.patient://callback`) ; l'adresse du realm se règle par la section `HealthyAuth` de la configuration (`HealthyAuthOptions` : `Authority`, `ClientId`, `RedirectUri`, `Scope`), celle de la Gateway par `HealthyApi`.

**Pile de développement pour l'émulateur** (sous WSL ou ailleurs ; Docker) : l'émulateur joint le poste par `10.0.2.2` et doit ouvrir l'émetteur annoncé par Keycloak, donc :

```bash
HEALTHY_KC_HOSTNAME=http://10.0.2.2:8080 docker compose -f docker-compose.yml -f docker-compose.full.yml up -d --build
```

Les services valident l'émetteur `http://10.0.2.2:8080/realms/patients` (schéma choisi par le chemin `/realms/patients` ; voir `HEALTHY_AUTH_AUTHORITY_PATIENTS` dans [docs/RUNBOOKS.md](../docs/RUNBOOKS.md)) ; la console d'administration reste sur `http://localhost:8080`. Le code SMS se lit sur le poste par le simulateur : `curl "http://localhost:8080/realms/patients/sms-simulator/messages?phone=%2B2250700000000"`.

**Téléphone branché en USB** (itération 14, ANO-14-07) : un appareil réel ne joint pas `10.0.2.2`. Compiler en Debug pour l'hôte `localhost` (`-p:HealthyDevHost=localhost`, constante `DevelopmentHost` de Healthy.Mobile.Core ; toute autre valeur que `10.0.2.2` ou `localhost` est refusée) et rediriger les ports du téléphone vers le poste ; la pile se démarre **sans** `HEALTHY_KC_HOSTNAME` (émetteur par défaut `http://localhost:8080`) :

```powershell
$adb = "$env:ANDROID_HOME\platform-tools\adb.exe"
& $adb devices                                   # l'appareil doit être « device » (débogage USB autorisé)
5160, 8080, 4201 | ForEach-Object { & $adb reverse "tcp:$_" "tcp:$_" }   # Gateway, Keycloak, web patient ; à refaire après chaque débranchement
dotnet build Healthy.Mobile/src/Healthy.Mobile.Patient -f net10.0-android -c Debug -p:HealthyDevHost=localhost -t:Run
```

**Trafic en clair (REV-10-013, D14)** : en **Debug seulement**, `Platforms/Android/DebugOnly/Resources/xml/network_security_config.xml` autorise le clair vers `10.0.2.2` et `localhost` (rien d'autre ; pas de `base-config`), référencé par `MainApplication` sous `#if DEBUG` ; le manifeste commun n'autorise rien. L'APK **Release** n'embarque ni le fichier ni la référence : le job `mobile` de `ci.yml` le vérifie avec `aapt2` (étape « Release APKs forbid cleartext traffic »), et des tests d'architecture contrôlent les sources. Contrôle local :

```powershell
& "$env:ANDROID_HOME\build-tools\36.0.0\aapt2.exe" dump xmltree --file AndroidManifest.xml <apk> | Select-String networkSecurityConfig   # Release : aucune ligne
```

En Release, la valeur par défaut des deux adresses est celle du contrat OpenAPI (`https://api.healthy.ci`, `https://auth.healthy.ci/realms/patients`) à surcharger par la configuration.

**Bibliothèques** (versions dans `Directory.Packages.props`, licences vérifiées le 07/12/2026) : `Duende.IdentityModel.OidcClient` 7.1.1 (Apache-2.0, cible `net10.0`), `Plugin.Maui.Biometric` 0.1.2 (MIT ; dépend de `FreakyKit.Utils`, MIT, et des liaisons `Xamarin.AndroidX.Biometric`, cible `net10.0-android36.0`). Le plugin biométrique tire des liaisons AndroidX dont les versions diffèrent de celles résolues par MAUI : des avertissements `NU1608` sont émis à la restauration, sans effet constaté sur la compilation. Révoquer une session pour jouer CT-11-006 : [docs/RUNBOOKS.md](../docs/RUNBOOKS.md). Pas-à-pas de la recette : [docs/realisation/recette/iteration-11.md](../docs/realisation/recette/iteration-11.md).

## Client d'API généré (Kiota)

Le client est généré depuis `docs/api-reference/openapi.yaml` (79 opérations) par l'outil **local** `microsoft.openapi.kiota` (version exacte dans `.config/dotnet-tools.json`, aucune installation globale), **versionné** dans `src/Healthy.Mobile.Core/Api/Generated/` et contrôlé par la CI : régénération puis `git diff --exit-code`.

```powershell
pwsh Healthy.Mobile/scripts/generate-api.ps1
```

```bash
bash Healthy.Mobile/scripts/generate-api.sh      # commande équivalente (CI) : dotnet tool restore, puis dotnet kiota generate --clean-output ...
```

Ne jamais modifier à la main le dossier `Generated/` (il est vidé à chaque génération). Les fichiers du dossier sont forcés en LF (`.gitattributes`), comme le contrat. Le code généré est exclu de `dotnet format` et des analyseurs (`Healthy.Mobile/.editorconfig`, `generated_code`) et de la mesure de couverture (variable `COVERAGE_FILE_FILTERS` de `check-coverage.sh`, fixée dans le job `mobile`). Une erreur HTTP se lit par `ApiProblem` (`ApiProblemReader.ReadAsync`, ou `ApiProblem.From` sur le `Problem` levé par le client) ; le message affiché se déduit du `code` stable (`Localizer.ErrorMessage`).

## Charte et ressources

Les ressources de la charte ne sont **jamais copiées** : `Healthy.Mobile.UI.csproj` lie `Healthy.DesignSystem/dist/maui/*.xaml` et `fonts/maui/*.ttf` (éléments `MauiXaml` et `MauiFont` avec `Link`), et les applications lient les logos (`MauiIcon`, `MauiSplashScreen`, `MauiImage`). Toute modification de `Healthy.DesignSystem/tokens/` se répercute après `npm run check` et commit de `dist/`. Les interfaces n'utilisent que les rôles (`HyTextPrimaryLight`…), avec `AppThemeBinding` pour le thème clair et sombre ; icônes par la police `MaterialSymbolsRounded`. La couleur de l'icône et de l'écran de démarrage vient de `dist/maui/HealthyBrand.props` (`HyBrandPrimary`, importé par `build/Maui.props`) : aucune couleur en dur dans les projets, contrôle `check-hardcoded-colors.sh Healthy.Mobile/src` dans le job `mobile`. Les messages d'erreur (`Localization/ErrorMessages*.resx`) recopient le sous-arbre `errors` de `Healthy.Web/projects/shared/i18n/assets` ; le test `ErrorCatalogSyncTests` échoue au moindre écart (seule clé propre au mobile : `errors.common.unknown`).

## Budget (guide de conception C.2)

Démarrage à froid < 4 s, APK < 40 Mo, mémoire < 200 Mo, mesurés sur un Android d'entrée de gamme réel (CT-10-011). Le job `mobile` publie la taille des APK Release dans son résumé et avertit au-delà de 40 Mo (non bloquant jusqu'à l'itération 19).

## Réservation et suivi des rendez-vous (Seneya, itération 16)

- **Réservation** : créneau, récapitulatif (mode de paiement, montant, conditions d'annulation), confirmation avec un code. La confirmation vient toujours du serveur.
- **Écrans** : Mes rendez-vous (détail, annulation, déplacement, ajout au calendrier, partage de la fiche), liste d'attente et offre, notifications, préférences (rappels par SMS ; la préférence e-mail est masquée).
- **Hors connexion** : « Mes rendez-vous » affiche les prochains rendez-vous mémorisés, avec leur date (« Données du … »). Annuler et déplacer demandent une connexion.
- **Copie locale** : chiffrée par l'appareil (`SecureStorage`), propre au compte. Elle garde l'horaire, le praticien, le lieu, le statut, le code et le prénom de la personne. Ni acte, ni motif, ni montant. Elle est effacée à la déconnexion et à une nouvelle connexion. Sans copie, l'écran le dit au lieu d'annoncer « aucun rendez-vous ».
- **Annuaire** : la dernière recherche et les favoris mémorisés (préférences, en clair) sont effacés aux mêmes moments.
- **Seneya Pro** : l'agenda affiche les rendez-vous, en lecture seule.

## Paiement en ligne (itération 17)

- **Seneya** : choix « Payer en ligne » ou « Payer sur place » (aucun présélectionné), écran de paiement (compte à rebours, relecture, carte dans le navigateur du système, refus hors connexion), « Mes paiements » (onglet Compte), sort du montant annoncé avant une annulation. Un rendez-vous en attente de paiement n'entre pas dans la copie hors connexion.
- **Seneya Pro** : raccourci « Prochain rendez-vous ».
- Montants en « FCFA » ; parcours sur téléphone à constater ([cahier 17](../docs/realisation/recette/iteration-17.md#campagne-mobile-téléphone-réel-en-usb)).

## Seneya Pro : connexion et agenda en lecture (itération 15, D12)

- **Connexion** : client public `healthy-pro-mobile` du realm `professionals` (code d'autorisation, PKCE S256, redirection `ci.healthy.seneya.pro://callback`), portée `openid` **sans `offline_access`** (REV-11-004 : pas de jeton hors ligne). Le mot de passe et, quand `mfa_required` l'exige, le code TOTP (enrôlement compris) sont saisis dans la page Keycloak, jamais dans l'application. Le jeton de rafraîchissement est en `SecureStorage` ; au démarrage, `SessionPolicy` (Core, partagée avec l'application Patient) décide : moins de **12 heures** (`SessionPolicy.ProfessionalMaxAge`, session du realm) → déverrouillage biométrique puis rafraîchissement, sinon nouvelle connexion. Adresse du realm : section `HealthyAuth` (`Authority`), par défaut `http://<hôte de développement>:8080/realms/professionals` en Debug.
- **Établissement actif** : choisi dans l'onglet **Compte** parmi le claim `establishments` (noms lus à la fiche publique de l'établissement), mémorisé dans les préférences, posé en `X-Establishment-Id` sur chaque appel (`ActiveEstablishmentHandler`) ; un seul établissement est actif d'office. Déconnexion : choix et agenda en cache effacés.
- **Agenda** (onglet Agenda) : jour et semaine, **lecture seule** (plages, blocages en pointillés, rendez-vous avec statut en couleur, icône et mot ; composant `AgendaDayView` de `Healthy.Mobile.UI`). Praticien et remplaçant : leur agenda seulement (claim `professional_id`) ; secrétariat, accueil et administration : choix du praticien parmi ceux de `getAgendaResources` (sites, praticiens et actes de l'établissement actif). Hors connexion : dernier agenda lu pour la même fenêtre, marqué « Données du <date> » ; sinon état vide hors connexion.
- **Créneaux côté Patient** (US-030) : la fiche praticien propose les actes, puis 7 jours de créneaux (3 en mode « données réduites ») par `SlotPickerView` ; le choix d'un créneau ouvre la réservation (itération 16, voir « Réservation » ci-dessous). Hors connexion : aucun créneau, jamais de cache.
- **Trafic en clair** : Debug seulement (`network_security_config.xml` de `Platforms/Android/DebugOnly/`, référencé sous `#if DEBUG`), vérifié sur les APK Release des deux applications par le job `mobile` ; téléphone en USB : `-p:HealthyDevHost=localhost` et `adb reverse tcp:5160 tcp:5160`, `tcp:8080 tcp:8080`.

