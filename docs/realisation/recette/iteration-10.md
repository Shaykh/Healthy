# Cahier de recette - Iteration 10 : Socle front et mobile

Périmètre : workspace Angular `Healthy.Web` (back-office déplacé depuis le Dashboard, bibliothèques partagées, squelettes `patient-web` et `pro-portal`), charte Vitalité du back-office, clients d'API générés (Angular et .NET), solution `Healthy.Mobile` (applications MAUI Patient et Pro), CI qui construit, teste et contrôle chacune d'elles. Plan : [planning/iteration-10-socle-front-et-mobile.md](../../../planning/iteration-10-socle-front-et-mobile.md) ; note : [implementation-notes/iteration-10.md](../implementation-notes/iteration-10.md).

Statut de la campagne : **jouée le 07/12/2026, prononcée OK par l'utilisateur**, une anomalie (ANO-10-001, icône d'onglet) corrigée puis vérifiée. Tous les cas sont OK, sauf CT-10-012 (compilation iOS), **non joué** : reporté par l'utilisateur et repris à l'itération 11 (voir la synthèse en fin de document).

## Principe

- CT-10-001 (volet pile complète), CT-10-002, CT-10-005 (volet navigateur), CT-10-006 (volet back-office), CT-10-010 et CT-10-011 sont **manuels** ; les autres cas sont **automatisés** : leur résultat est constaté par la CI de la PR (jobs `web`, `design-system`, `mobile`, `mobile-ios`).
- Chaque cas cite l'exigence (critère d'acceptation du plan, décision `D<n>`) et la tâche qui le livre.
- Un cas est « OK » si les résultats attendus sont obtenus. Statuts : À jouer, OK, KO, Non joué (avec justification). Un cas qui n'a pas de verdict absolu (CT-10-011 : mesure) est « OK » quand les valeurs sont consignées.
- Les **essais par mutation** (CT-10-003, 004, 008) consistent à introduire volontairement l'écart que le contrôle doit détecter, constater l'échec, puis retirer la mutation ; la commande, la sortie résumée et le retrait sont consignés dans la note de réalisation.

## Prérequis de l'environnement de recette

Voir [environnement-recette-locale.md](environnement-recette-locale.md) ; points propres à cette itération.

1. **Web** : Node.js 24 et npm ; `cd Healthy.Web && npm ci`.
2. **Pile complète** (CT-10-001, 006) : Docker, donc sous WSL, depuis une copie du dépôt hors de `/mnt/c` sans sorties de build (pas de Docker sous Windows sur ce poste) :

   ```bash
   rsync -a --delete --exclude bin --exclude obj --exclude node_modules --exclude dist --exclude coverage /mnt/c/Cheick/healthy/ ~/hs-it/
   cd ~/hs-it && docker compose -f docker-compose.yml -f docker-compose.full.yml up -d --build
   curl -i http://localhost:5160/health      # attendu : 200
   ```

   Le back-office est servi sur `http://localhost:4300` (port publié par le compose « full » ; `4200` est le port du serveur de développement `ng serve`). Connexion avec l'utilisateur de développement `e2e-admin` (mot de passe `e2e-dev-password`, realm `healthy`, voir `docker/keycloak/realm-healthy.json`). Si un conteneur ou un port de la machine est déjà pris (par exemple Redis sur `6379`), publier Redis sur un autre port : `REDIS_PORT=6390`. Arrêt : `docker compose -f docker-compose.yml -f docker-compose.full.yml down -v` **depuis `~/hs-it` seulement** (efface les volumes de la copie).
3. **Mobile** (CT-10-009 à 012) : SDK .NET du dépôt (`global.json`), charge de travail MAUI `maui-android` (et `maui` sur macOS), SDK Android et JDK selon la documentation MAUI de .NET 10, **installés par l'utilisateur** (procédure consignée dans la note et le `README` de `Healthy.Mobile`) ; un émulateur Android puis un **appareil Android d'entrée de gamme réel**, fourni par l'utilisateur (modèle et version d'Android consignés).
4. **Navigateur** pour les cas manuels du web (CT-10-002, 005, 006), en clair et en sombre (préférence du système d'exploitation).

## Cas de test

| CT | Cas | Exigence | Tâche | Type | Test automatisé ou procédure | Statut |
| --- | --- | --- | --- | --- | --- | --- |
| CT-10-001 | Le back-office, déplacé dans le workspace, se construit, passe ses tests et son lint, et fonctionne comme avant (parcours patients, personnel, administration ; connexion Keycloak) | Critère 1, D1, D13 | 4 | Auto (CI `web`) + Manuel (pile complète) | Job `web` ; pas-à-pas ci-dessous | **OK le 07/12/2026** (recette de l'utilisateur) ; volet automatique constaté en local (176 tests `backoffice`, 135 `shared`, couverture au-dessus des seuils, lint propre) |
| CT-10-002 | Le back-office porte la charte Vitalité : couleurs, polices Lexend et Atkinson, densité compacte, icônes arrondies, mode sombre selon le système ; nouvelles captures de référence | Critère 2, D3 | 6 | Manuel | Pas-à-pas ci-dessous ; captures avant et après jointes à la note | **OK le 07/12/2026** (recette de l'utilisateur), après correction de l'icône d'onglet (ANO-10-001) ; barre latérale claire en mode sombre acceptée provisoirement (limite 5 de la note) |
| CT-10-003 | Une couleur en dur (feuille de style, `styles` d'un composant, attribut `style`, couleur nommée ou fonctionnelle moderne, XAML ou `.csproj` du mobile) fait échouer la CI | Critère 2, D4 | 6 | Auto (script `.github/scripts/check-hardcoded-colors.sh`, appelé par le job `web` ; essai par mutation consigné) | `.github/scripts/check-hardcoded-colors.sh Healthy.Web/projects` puis `… Healthy.Mobile/src` | OK le 04/12/2026 en local (code 0 sur l'état livré ; script étendu par la revue, REV-10-003 : mutations `#123456` dans le `styles` de `breadcrumb.component.ts`, `color: white` dans un `.scss`, `TextColor="#FF0000"` dans `HomePage.xaml`, `oklch(` : code 1 avec l'occurrence listée, mutations retirées, code 0) ; jobs `web` et `mobile` de la PR à constater |
| CT-10-004 | Un jeton modifié dans `Healthy.DesignSystem/tokens` sans régénération de `dist/` fait échouer la CI | Critère 6, D11 | 3 | Auto (job `design-system`, essai par mutation consigné) | `npm run check` puis `git diff --exit-code -- dist` | OK le 04/12/2026 en local (mutation : `git diff --exit-code -- dist` en échec, code 1, 4 fichiers de `dist/` ; mutation retirée, code 0) ; job de la CI à constater |
| CT-10-005 | `patient-web` et `pro-portal` démarrent, affichent la coque Seneya (logo, densité propre à chacun), changent de langue (fr, en), affichent une page 404 traduite | Critère 3, D2, D3 | 8 | Auto (Vitest : `shell.component.spec.ts` : logo, sélecteur de langue, pied de page, changement de langue ; `app.routes.spec.ts` : accueil et page 404 `**`, dans `projects/patient-web` et `projects/pro-portal`) + Manuel (navigateur) | Tests des deux projets ; `npx ng serve patient-web` (4201) et `npx ng serve pro-portal` (4202) | **OK le 07/12/2026** (recette de l'utilisateur) : volet automatisé (local, 04/12/2026) et volet navigateur, après correction de l'icône d'onglet (ANO-10-001) |
| CT-10-006 | Erreurs : un problem+json `gateway.upstream_unavailable` affiche le message traduit ; un code inconnu retombe sur le message par statut | Critère 3, D9 | 5 | Auto (Vitest : `shared-translations.spec.ts`, tests `Given_GatewayUpstreamUnavailableProblem_When_FormattedInFrench_Then_TranslatedMessage`, `Given_GatewayUpstreamTimeoutProblem_When_FormattedInEnglish_Then_TranslatedMessage` et `Given_UnknownCode_When_Formatted_Then_FallsBackToStatusMessage`) + Manuel (back-office, Gateway sans service amont) | Tests de `httpErrorDetail` sur les fichiers de traduction partagés réels ; pas-à-pas ci-dessous | **OK le 07/12/2026** (recette de l'utilisateur) : volets automatique et manuel |
| CT-10-007 | `pro-portal` ajoute `X-Establishment-Id` quand un établissement est actif, et seulement vers la Gateway | Critère 3, D10 | 5, 8 | Auto (Vitest : `establishment.interceptor.spec.ts` et `active-establishment.service.spec.ts` dans `projects/shared/establishment`) | Tests de `establishmentInterceptor` (en-tête ajouté si actif et URL de la Gateway ; absent sans établissement, vers une autre origine, ou pour un hôte au préfixe trompeur) et de `ActiveEstablishmentService` | OK le 04/12/2026 en local : volet `shared` et branchement prouvé par `app.config.spec.ts` de `pro-portal` (`Given_AnActiveEstablishment_When_AGatewayCallIsMade_Then_TheEstablishmentInterceptorAddsTheHeader`, `Given_NoActiveEstablishment_...`) et de `patient-web` (`Given_AnActiveEstablishment_..._Then_TheEstablishmentInterceptorIsNotRegistered`) |
| CT-10-008 | Une opération modifiée dans `openapi.yaml` sans régénération des clients fait échouer la CI (web et mobile) | Critère 4, D5, D6 | 7, 10 | Auto (CI : étape « Check generated API client » du job `web` ; `api.spec.ts` : `Given search filters, When searchDirectory is invoked, Then it sends a GET with the query parameters to the gateway` ; essai par mutation consigné) | `npm run generate:api` puis `git diff --exit-code` (web) ; `dotnet kiota generate` puis `git diff --exit-code` (mobile) | Volet web OK le 04/12/2026 en local (mutation rouge puis retirée, voir la note) ; volet mobile OK le 04/12/2026 en local (mutation d'un nom de paramètre dans `openapi.yaml` : régénération Kiota, 2 fichiers différents dont `kiota-lock.json`, donc `git diff --exit-code` en échec une fois le client versionné ; mutation retirée) ; job `mobile` de la PR à constater |
| CT-10-009 | Client .NET : une réponse problem+json est lue en `ApiProblem` avec son `code` ; les règles d'architecture du mobile sont actives | Critère 5, D6, D7 | 9 | Auto (`Healthy.Mobile.Core.Tests`, `Healthy.Mobile.ArchitectureTests`) | `dotnet test` des deux projets | OK (local) le 04/12/2026 : `Healthy.Mobile.Core.Tests` 41 tests verts (dont `ErrorCatalogSyncTests` : catalogue d'erreurs du mobile identique à celui du web), `Healthy.Mobile.ArchitectureTests` 11 tests verts, règle « Patient et Pro ne se référencent pas » prouvée par mutation ; job `mobile` de la PR à constater |
| CT-10-010 | Les applications Patient et Pro s'installent sur Android (émulateur puis appareil), affichent la coque Shell à la charte (polices, couleurs, icônes, icône d'application et écran de démarrage Seneya), en clair et en sombre | Critère 5, D8 | 9 | Manuel | Pas-à-pas ci-dessous | Émulateur OK le 04/12/2026 (AVD `Medium_Phone_API_37.0`, API 37, x86_64) : installation, charte clair et sombre, polices, icônes, changement de langue (captures `mobile-*.png` dans `iteration-10-captures/`) ; **appareil réel OK le 07/12/2026** (Xiaomi M2007J20CG, Poco X3 NFC, Android 12, API 31, joué par l'utilisateur) : les deux APK s'installent et affichent la charte |
| CT-10-011 | Mesure de référence sur un Android d'entrée de gamme réel : taille de l'APK, démarrage à froid, mémoire, pour les deux applications | Critère 7, D11 | 9, 10 | Manuel (valeurs consignées, non bloquant) | Pas-à-pas ci-dessous | **OK le 07/12/2026, budgets tenus** sur un appareil de **milieu de gamme** (Xiaomi M2007J20CG, Poco X3 NFC, 2020, Android 12, API 31, 5,5 Gio de mémoire vive) : APK 29,6 Mio pour chacune (budget 40 Mo) ; démarrage à froid moyen de 1011 ms pour Patient (983 à 1087) et de 1459 ms pour Pro (994 à 3032, une mesure isolée à 3032 ms, les quatre autres sous 1180 ms) (budget 4 s) ; PSS 135,0 et 132,4 Mio (budget 200 Mo). L'appareil n'étant pas d'entrée de gamme, ces valeurs sont probablement optimistes : mesure à refaire sur un entrée de gamme (2 à 3 Go de mémoire vive) avant l'itération 19 (voir la note, limites) |
| CT-10-012 | Les deux applications compilent pour iOS (selon D12) | Critère 5, D12 | 10 | Auto (job `mobile-ios`) | Premier déclenchement manuel (`workflow_dispatch`) du job | **Non joué : reporté par l'utilisateur le 07/12/2026**. Le premier déclenchement de `mobile-ios.yml` est repris au plan de l'itération 11 (limite 2 de la note). Le job n'est pas obligatoire (D12) |

## Détail

### CT-10-001 : le back-office dans le workspace

**Automatisé.** Le job `web` de la CI exécute, dans `Healthy.Web`, `npm ci`, `npx ng build backoffice` et `npx ng test backoffice --watch=false --coverage` ; le job `quality` exécute `npx ng lint`. **Attendu** : `backoffice` 176 et `shared` 135 tests verts, soit les 280 d'avant le déplacement plus les nouveaux (2 de la correction de la langue ; 133 tests déplacés vers `shared` à la Task 5 puis 2 ajoutés), **aucun test supprimé** ; couverture au-dessus des seuils d'`angular.json` (`backoffice` 87 % des lignes et 75 % des branches, `shared` 93 / 90, `patient-web` et `pro-portal` 91 / 100), lint propre, `git grep -n "Healthy.Dashboard"` limité à l'historique.

**Manuel (pile complète).** Terminal WSL, voir le prérequis 2.

1. Construire et démarrer la pile ; **attendu** : l'image du back-office se construit (`docker compose ... images backoffice`), tous les services sont `healthy`.
2. Ouvrir `http://localhost:4300` ; **attendu** : redirection vers Keycloak ; connexion avec `e2e-admin` ; retour sur l'accueil du back-office (santé de la plateforme).
3. Patients : lister, rechercher, créer, ouvrir une fiche, la modifier, la supprimer avec confirmation. Personnel : même parcours. Administration : l'accueil affiche l'état de la Gateway et des clusters. **Attendu** : comportement identique à celui d'avant le déplacement.
4. Changer de langue (fr, en) puis recharger ; **attendu** : la langue est conservée.

### CT-10-002 : la charte Vitalité du back-office

1. Ouvrir le back-office dans un navigateur, système en clair ; relever les couleurs (forêt et terracotta de la charte, plus l'émeraude de Material), les polices (titres en Lexend, texte en Atkinson Hyperlegible Next), la densité (tableaux et champs compacts : `data-density="compact"` sur `<html>`), les icônes (jeu arrondi `material-symbols-rounded`).
2. Passer le système en sombre ; **attendu** : l'interface suit `prefers-color-scheme` sans bascule manuelle, avec les rôles sombres des jetons.
3. Comparer aux captures de référence **avant** (états du Dashboard au point d'arrêt 1) et **après** jointes à la note.

### CT-10-003 : aucune couleur en dur

1. `bash .github/scripts/check-hardcoded-colors.sh Healthy.Web/projects` ; **attendu** : code de sortie 0.
2. Mutation : ajouter `color: #123456;` dans une feuille de style de `Healthy.Web/projects/backoffice/src`, puis dans le `styles` d'un composant partagé (`breadcrumb.component.ts`), puis `color: white;` ; relancer ; **attendu** : échec avec le fichier et la ligne. Retirer la mutation.
3. `bash .github/scripts/check-hardcoded-colors.sh Healthy.Mobile/src` ; **attendu** : code 0 ; mutation `TextColor="#FF0000"` dans `HomePage.xaml` : échec. Retirer la mutation.

### CT-10-004 : `dist/` à jour

Automatisé par le job `design-system`. Essai par mutation (joué à la Task 3) : modifier une valeur de `Healthy.DesignSystem/tokens/` sans `npm run build` ; `npm run check` régénère `dist/` puis `git diff --exit-code -- dist` échoue (code 1). Retirer la mutation, relancer : code 0.

### CT-10-005 : coques `patient-web` et `pro-portal`

1. `cd Healthy.Web && npx ng serve patient-web` (`http://localhost:4201`) puis `npx ng serve pro-portal` (`http://localhost:4202`).
2. **Attendu** pour chacune : au premier démarrage (aucune langue mémorisée, `localStorage` vide), l'application s'affiche en **français** (`<html lang="fr">`) ; l'en-tête affiche le logo Seneya, le pied de page est présent, le sélecteur de langue passe de fr à en et inversement (attribut `lang` du document mis à jour), la page d'accueil statique s'affiche, une route inconnue (`/n-importe-quoi`) affiche la page 404 traduite.
3. Densité : `patient-web` en densité standard (cibles de 48 px), `pro-portal` compacte (`data-density="compact"`).
4. Aucune authentification n'est demandée (itération 11).

### CT-10-006 : erreurs `gateway.*`

**Automatisé.** Les tests de `httpErrorDetail` couvrent la clé `errors.gateway.upstream_unavailable` (fr et en) et la retombée sur le message par statut pour un code inconnu.

**Manuel (back-office).** Sur la pile complète, arrêter un service amont (`docker compose ... stop patient-api`) puis ouvrir la liste des patients : **attendu** : le message traduit de `gateway.upstream_unavailable` (502) s'affiche dans la langue active ; redémarrer le service. Un code inconnu (non traduit) affiche le message du statut HTTP.

### CT-10-007 : établissement actif

**Automatisé.** Les tests de `establishmentInterceptor` vérifient que l'en-tête `X-Establishment-Id` est ajouté quand un établissement est actif et que l'URL cible la Gateway, absent sinon, absent vers une autre origine ; ceux de `ActiveEstablishmentService` vérifient le signal et la persistance en `sessionStorage` ; ceux de `pro-portal` et de `patient-web` vérifient que seul `pro-portal` enregistre l'intercepteur.

### CT-10-008 : clients générés synchronisés avec le contrat

Automatisé en CI, volets web (job `web`) et mobile (job `mobile`). Essai par mutation, pour chaque volet : modifier un paramètre d'une opération de `docs/api-reference/openapi.yaml` sans régénérer le client ; **attendu** : `git diff --exit-code` en échec. Retirer la mutation.

### CT-10-009 : client .NET et règles d'architecture du mobile

`dotnet test Healthy.Mobile/tests/Healthy.Mobile.Core.Tests` (lecture d'un problem+json en `ApiProblem` avec `Code`, `Category`, erreurs de validation et `CorrelationId` ; réponse non problem+json en `ApiProblem` générique par statut ; en-tête `X-Correlation-Id`) et `dotnet test Healthy.Mobile/tests/Healthy.Mobile.ArchitectureTests` (Core sans dépendance à `Microsoft.Maui` ni à un projet d'application ; Patient et Pro sans référence mutuelle ; ViewModels dérivés d'`ObservableObject`).

### CT-10-010 : installation et charte sur Android

0. **`adb`** est fourni par le SDK Android (`platform-tools`) mais n'est pas dans le PATH par défaut. Dans la session PowerShell de la recette, sans rien modifier sur le poste : `Set-Alias adb "$env:ANDROID_HOME\platform-tools\adb.exe"`. Sur le téléphone, activer les options pour les développeurs et le « débogage USB », brancher le câble, puis accepter l'empreinte du poste à l'invite « Autoriser le débogage USB ? ». `adb devices` doit lister l'appareil avec l'état `device` : `unauthorized` signifie que l'invite n'a pas été acceptée, et une liste vide que le câble ou le mode USB n'est pas le bon (choisir « Transfert de fichiers »).
1. Construire chaque application en Release (`dotnet build Healthy.Mobile/src/Healthy.Mobile.Patient -f net10.0-android -c Release`, idem `Pro`, environ 3 minutes chacune), puis l'installer sur un émulateur (API 26 ou plus) puis sur l'appareil réel branché en débogage USB : `adb install -r Healthy.Mobile/src/Healthy.Mobile.Patient/bin/Release/net10.0-android/ci.healthy.seneya.patient-Signed.apk` (et `ci.healthy.seneya.pro-Signed.apk`). Lancer l'application depuis le lanceur du téléphone. Sur l'émulateur, un message « le lanceur ne répond pas » peut apparaître juste après le démarrage (accélération logicielle) : choisir « Attendre ».
2. **Attendu** : l'icône d'application et l'écran de démarrage Seneya s'affichent ; le Shell présente l'accueil et les paramètres ; polices Lexend et Atkinson, couleurs de la charte, icônes Material Symbols Rounded (aucun carré vide, y compris sur l'appareil d'entrée de gamme).
3. Passer le système en sombre ; **attendu** : les rôles sombres s'appliquent.

### CT-10-011 : mesure de référence du budget Android

Sur l'appareil d'entrée de gamme, avec les deux applications installées (CT-10-010) :

1. Garder le téléphone branché, **déverrouillé et écran allumé** pendant toute la mesure. Un écran éteint ou verrouillé ne permet pas de mesurer le démarrage (Android répond `LaunchState: UNKNOWN`). Le plus simple : Options pour les développeurs > « Rester activé » (pendant la charge).
2. Depuis la racine du dépôt : `pwsh Healthy.Mobile/scripts/measure-android.ps1`. Le script affiche l'appareil (modèle, version d'Android, mémoire vive). Pour chaque application, il mesure :
   - la taille de l'APK (budget 40 Mo) ;
   - le démarrage à froid, en moyenne de 5 lancements (`am start -W -S`, `TotalTime` ; budget 4 s) ;
   - la mémoire (`dumpsys meminfo`, `TOTAL PSS` ; budget 200 Mo).

   Il se termine par un tableau récapitulatif. Il n'échoue pas quand un budget est dépassé, et ne demande aucun réglage du poste (il lit `adb` dans `$env:ANDROID_HOME`). Pendant les lancements, l'application s'ouvre et se ferme à l'écran : ne pas toucher le téléphone.
3. Recopier dans la note la ligne « Device » et le tableau final. Référence indicative sur l'émulateur de développement (non représentative) : 3 219 ms.

Les valeurs sont consignées dans la note même si un budget est dépassé (le dépassement devient une limite restante ; le budget est bloquant à l'itération 19).

### CT-10-012 : compilation iOS

Déclencher une première fois le job `mobile-ios` par `workflow_dispatch` ; **attendu** : construction non signée des deux applications réussie sur `macos-26` ; le journal affiche `xcodebuild -version` (**Xcode 26.6**) et `dotnet workload list` (ensemble **10.0.401** : `maui-ios` 10.0.20, .NET for iOS **26.5.10318**). L'ensemble iOS est abaissé à 10.0.401 car 10.0.404 exige Xcode 27.2, absent des images `macos-26` (REV-10-006) ; le job Android garde 10.0.404. **Point à confirmer** : l'association du manifeste MAUI 10.0.20 et de `Microsoft.Maui.Controls` 10.0.110 (minimum exigé : 10.0.0) ; en cas d'échec, appliquer la procédure « Monter les versions MAUI » du README de `Healthy.Mobile`.

## Matrice critères d'acceptation et cas

| Critère du plan | Cas |
| --- | --- |
| 1. Back-office dans `Healthy.Web/projects/backoffice` avec son historique, tests, lint et image, comportement inchangé | CT-10-001 |
| 2. Charte Vitalité du back-office, aucune couleur en dur vérifiée en CI | CT-10-002, CT-10-003 |
| 3. `patient-web` et `pro-portal` : démarrage, charte, marque, traductions, établissement actif | CT-10-005, CT-10-006, CT-10-007 |
| 4. Clients Angular et .NET générés et contrôlés en CI | CT-10-008 |
| 5. Applications MAUI : compilation Android (CI) et iOS, installation, charte, erreurs par `code` stable | CT-10-009, CT-10-010, CT-10-012 |
| 6. La CI échoue si `Healthy.DesignSystem/dist` n'est pas à jour | CT-10-004 |
| 7. Mesure de référence du budget Android consignée | CT-10-011 |
| 8. Aucun test supprimé ou affaibli, couverture au-dessus du cliquet, CI verte | Constat de fin d'itération (Task 11) |

## Synthèse de campagne

**État au 07/12/2026 (recette jouée par l'utilisateur)** : cas manuels CT-10-001, 002, 005, 006, 010 et 011 OK ; CT-10-012 non joué (reporté) ; anomalie ANO-10-001 corrigée et vérifiée. Les cas automatisés ont été constatés en local ; leur constat en CI suit la PR. **État au 04/12/2026 (fin de la Task 11, avant recette)**, conservé pour l'historique : cas automatisés constatés **en local** (« OK (local) ») ; la CI de la PR (jobs `web`, `design-system`, `mobile`, `quality`, `audit`, `e2e`, `semgrep`, `gitleaks`) reste à constater. **Aucun cas manuel n'est déclaré joué** : ils sont à jouer par l'utilisateur, dans cet ordre conseillé.

| CT | Type | Statut | Reste à faire par l'utilisateur |
| --- | --- | --- | --- |
| CT-10-001 | Auto + manuel | OK le 07/12/2026 | Aucun |
| CT-10-002 | Manuel | OK le 07/12/2026 (après ANO-10-001) | Aucun |
| CT-10-003 | Auto | OK (local), mutation jouée | Constater le job `web` |
| CT-10-004 | Auto | OK (local), mutation jouée | Constater le job `design-system` |
| CT-10-005 | Auto + manuel | OK le 07/12/2026 (après ANO-10-001) | Aucun |
| CT-10-006 | Auto + manuel | OK le 07/12/2026 | Aucun |
| CT-10-007 | Auto | OK (local) | Constater le job `web` |
| CT-10-008 | Auto | OK (local), volets web et mobile, mutations jouées et retirées | Constater les jobs `web` et `mobile` |
| CT-10-009 | Auto | OK (local) | Constater le job `mobile` |
| CT-10-010 | Manuel | OK (émulateur le 04/12/2026, appareil réel le 07/12/2026) | Aucun |
| CT-10-011 | Manuel | OK le 07/12/2026, budgets tenus, sur un **milieu de gamme** (Poco X3 NFC) | Refaire la mesure sur un vrai entrée de gamme avant l'itération 19 |
| CT-10-012 | Auto (CI) | Non joué : reporté le 07/12/2026 | Premier déclenchement manuel de `mobile-ios.yml`, repris au plan de l'itération 11 |

Critère 8 du plan (aucun test supprimé ou affaibli, couverture au-dessus du cliquet, CI verte) : **rempli le 07/12/2026** : CI de la PR verte, constatée par l'utilisateur. Aucun test supprimé. Un seul test a été assoupli, avec justification écrite et preuve par mutation (seuil de temps de `Healthy.Shared`, voir la note). Aucun seuil de couverture n'a été baissé.

## Anomalies de recette

| N° | Constat (recette de l'utilisateur, 07/12/2026) | Cas | Correction | Statut |
| --- | --- | --- | --- | --- |
| ANO-10-001 | Aucune icône Seneya n'apparaît dans l'onglet du navigateur pour le back-office, le portail pro et le portail patient. Les trois applications servaient le `favicon.ico` par défaut d'Angular, hérité du Dashboard. | CT-10-002, CT-10-005 | Chaque `index.html` déclare `<link rel="icon" type="image/svg+xml" href="assets/logos/seneya-icone-app.svg">`, l'icône de la charte prévue pour le favicon (README de la charte), déjà publiée en `assets/logos`. Les trois `public/favicon.ico` sont retirés. Le script `.github/scripts/check-web-favicon.sh`, appelé par le job `web`, fait échouer la CI si une application ne déclare plus l'icône. | Corrigé, vérifié en recette le 07/12/2026 (cas web OK) |
