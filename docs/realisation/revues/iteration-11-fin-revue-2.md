# Iteration 11 - Fin d'itération (taches 1 a 11) - Revue 2 (contre-revue)

**Base** : `d074d38` (HEAD) ; périmètre : corrections non commitées de l'arbre de travail (`git diff HEAD`, 27 fichiers suivis modifiés, plus `Healthy.Keycloak/healthy-keycloak-sms-otp/src/test/java/ci/healthy/keycloak/it/SimulatorDisabledIT.java` non suivi) ; diff complet de l'itération : `git diff cc663bd` · **Relecteur** : sous-agent relecteur · **Verdict** : Conforme (aucun Bloquant, aucun Majeur ; 4 Mineurs à corriger avant le commit)

> Contre-revue réalisée le 07/12/2026 sur la branche `iteration/11_identite`, en contexte vierge. La revue précédente est `docs/realisation/revues/iteration-11-fin-revue-1.md`. Son champ **Decision** fait foi (arbitrage validé par l'utilisateur).
>
> - **Références** : revue 1 (REV-11-001 à 012) ; plan `planning/iteration-11-identite.md` ; note `docs/realisation/implementation-notes/iteration-11.md` (« Validations du point d'arrêt 2 », « Corrections d'alignement post-revue », « Limites restantes ») ; `CLAUDE.md` ; contrats cités par la revue 1.
> - **Validations WSL** (Docker), reprises de l'orchestrateur sans pouvoir être rejouées :
>   - `./mvnw -B clean verify` : 32 unitaires et 18 d'intégration, dont `SimulatorDisabledIT` ;
>   - intégration .NET : Shared 70, Billing 50, Patient 26, Staff 30, Inventory 24, Appointment 34, MedicalRecords 27, Notification 33 ;
>   - pile complète et E2E : 26 sur 26 ;
>   - build Android Release de l'application Patient : réussi.
> - **Numérotation** : les nouveaux points commencent à `REV-11-013`.

## Synthese

**Les douze points de la revue 1 sont traités conformément à leur décision.**

- **Corrigés** (001 à 007, 010, 012), chacun avec un test pertinent quand la revue en demandait un :
  - le simulateur n'est plus enregistré sans activation explicite ;
  - un jeton illisible donne 401 ;
  - la vérification de l'OTP consomme l'entrée par un `take` atomique ;
  - `professionals` ne délivre plus de jeton hors ligne ;
  - les validations du point d'arrêt 2 sont consignées ;
  - l'ancienne clé `Authentication:Authority` fait échouer le démarrage ;
  - la déconnexion mobile efface la session avant la révocation.
- **Corrigé partiellement** (009), selon les termes de la décision : force brute activée et testée ; contournement du TOTP par `healthy-e2e` consigné dans la note, `docs/SECURITE.md` et `Healthy.Keycloak/README.md`.
- **Consignés** (008, 011) en « Limites restantes », point 0.

**Aucune régression constatée** sur les cinq zones sensibles :

- activation du simulateur ;
- refus de l'ancienne clé dans les 7 API et la Gateway ;
- `take` atomique ;
- force brute sans effet sur l'E2E ;
- déconnexion mobile.

**Quatre réserves mineures**, de qualité de test et de trace :

- le test de concurrence de l'OTP ne force pas la course qu'il annonce (REV-11-013) ;
- le test Gateway de REV-11-002 ne vérifie pas le problem+json (REV-11-014) ;
- la note n'a pas repris les validations jouées après les corrections (REV-11-015) ;
- une trace de débogage est restée dans `RealmClaimsIT` (REV-11-016).

**Validations rejouées par le relecteur** (Windows, sans Docker, 07/12/2026) :

| Commande | Résultat |
| --- | --- |
| `cd Healthy.Keycloak/healthy-keycloak-sms-otp && ./mvnw -B test` | **32 verts** (`NoOtpInLogsTest` 1, `OtpServiceTest` 14 en 2,126 s, `PhoneNumberTest` 15, `SimulatorSmsSenderTest` 2), BUILD SUCCESS |
| `dotnet test Healthy.Shared/Healthy.Shared.slnx --filter "Category!=Integration"` | Domain 60, Application 61, ArchitectureTests 67, Web 116, Infrastructure 451 : **755 verts** (747 + 8 nouveaux cas) |
| `dotnet test Healthy.Gateway/Healthy.Gateway.slnx --filter "Category!=Integration"` | **43 verts** (41 + 2) |
| `dotnet test Healthy.Mobile/tests/Healthy.Mobile.Core.Tests` | **97 verts** (95 + 2) |
| `dotnet build healthy.slnx` | 0 avertissement, 0 erreur |
| `dotnet test Healthy.Billing/Healthy.Billing.slnx --filter "Category!=Integration"` | 19 + 96 + 20 + 11 + 20 : **166 verts** |
| `dotnet test Healthy.Patient/Healthy.Patient.slnx --filter "Category!=Integration"` | 8 + 64 + 39 + 11 + 25 : **147 verts** |
| `dotnet format Healthy.{Shared,Gateway}/….slnx --verify-no-changes` ; idem `Healthy.Mobile.slnx` limité aux fichiers touchés | Aucun écart |
| `iconv -f utf-8 -t utf-8` sur les 28 fichiers du diff | Tous en UTF-8, dont `RealmClaimsIT.java` |
| `git ls-files --eol` sur les fichiers du diff | Index en LF pour tous (`i/lf`) : aucune fin de ligne modifiée dans le contenu versionné |

### Suivi des points de la revue 1

| Point | Décision | État | Preuve |
| --- | --- | --- | --- |
| REV-11-001 | A corriger | **Corrigé** | `SimulatorSmsSenderProviderFactory.java:29-34` : `isSupported` lit `enabled`, faux par défaut. `SmsSimulatorResourceProviderFactory.java:21-23` : même portée `sms-sender.simulator`. Activation explicite : `docker-compose.yml:88` et `KeycloakFixture.java:28`. Test : `SimulatorDisabledIT` (conteneur sans aucune option SPI, `404` attendu ; rouge puis vert consigné, note l. 436). Documentation : `docs/RUNBOOKS.md:355,361`, `Healthy.Keycloak/README.md:12-13,59`, cahier l. 29, écart 2 de la Task 3 (note l. 122) |
| REV-11-002 | A corriger | **Corrigé** (réserve REV-11-014) | `AuthenticationServiceExtensions.cs:166-176` : `catch (ArgumentException or FormatException)`, puis schéma de repli. Tests : `MultiRealmAuthenticationTests.cs:151` (3 jetons de la revue) et `GatewayTwoRealmsTests.cs:108` (401) |
| REV-11-003 | A corriger | **Corrigé** (réserve REV-11-013) | `OtpStateStore.take` ; `KeycloakOtpStateStore.java:38-41` (`singleUseObjects.remove`, qui renvoie la valeur retirée). `OtpService.verify` : `take`, puis réécriture seulement si un essai reste. `InMemoryOtpStateStore` synchronisé. Course sur les envois acceptée et consignée (note l. 124). Test : `OtpServiceTest.Given_ConcurrentVerifications_…` |
| REV-11-004 | A corriger | **Corrigé** | `offline_access` retiré des rôles par défaut et des portées optionnelles des 4 clients (`realm-professionals.json`, diff l. 101-423). Test : `RealmClaimsIT.java:120` (accepte `invalid_scope` ou un jeton de rafraîchissement `typ` = `Refresh`). Décision D2 consignée (note l. 447-448, `docs/SECURITE.md:24`) |
| REV-11-005 | A corriger | **Corrigé** | Note l. 270-285 : date et décomptes par commande. Les deux classes de Billing figurent dans la passe d'intégration (Billing 50). Renvois des l. 198 et 204 valides |
| REV-11-006 | A corriger, refus au démarrage compris | **Corrigé** | `AuthenticationServiceExtensions.cs:65-67`, appelée par la Gateway (`Program.cs:20`) et par les 7 API (`ApiDefaultsExtensions.cs:55`). Tests : `AuthenticationServiceExtensionsTests.cs:62` (Production, Development) et `:86` (clé vide, blanche ou absente tolérée). Guide de recette : `git grep -nE "Authentication__Authority\|realms/healthy"` vide |
| REV-11-007 | A corriger | **Corrigé** | `SessionService.cs:115-124` : effacement avant la révocation, erreurs absorbées hors annulation de l'appelant. `OidcAuthenticationService.cs:86` : `TaskCanceledException` interceptée hors annulation. Test : `SessionServiceTests.cs:162` (`TaskCanceledException`, `UriFormatException`) |
| REV-11-008 | Limite restante | **Consigné** | Note l. 473 (« Limites restantes », point 0), avec la correction planifiée et le test prévu |
| REV-11-009 | A corriger partiellement | **Corrigé selon la décision** | `realm-professionals.json:21-28` : `bruteForceProtected`, `failureFactor` 5, `permanentLockout` false. Test : `RealmClaimsIT.java:134` (verrouillage confirmé par `attackDetection`, l. 165). Contournement du TOTP consigné : note l. 475, `docs/SECURITE.md:24`, `Healthy.Keycloak/README.md:55` |
| REV-11-010 | A corriger (reformulation seule) | **Corrigé** | Javadoc `OtpService.java:17-26` ; `Healthy.Keycloak/README.md:11` ; note l. 104. Mécanisme inchangé, conformément à la décision |
| REV-11-011 | Limite restante | **Consigné** | Note l. 474 ; phrase « le coût est borné » retirée de l'écart 4 (l. 124) |
| REV-11-012 | A corriger | **Corrigé** | La recherche `aucun rôle composite\|arrive à l'itération 11\|34 unitaires et 14` est vide sur les trois fichiers. `RUNBOOKS.md:361` aligné. `RealmClaimsIT.java` passe `iconv` en UTF-8, fins de ligne inchangées (`i/lf`) |

## Points

### REV-11-013 — Le test de concurrence de l'OTP ne force pas la course qu'il annonce : la barrière est rompue avant les vérifications

**Gravite** : Mineur
**Emplacement** :

- `Healthy.Keycloak/healthy-keycloak-sms-otp/src/test/java/ci/healthy/keycloak/sms/OtpServiceTest.java:171-177` : `barrier.await(2, TimeUnit.SECONDS)`, toute exception ignorée ;
- `:179-183` : rendez-vous sur `get` ;
- `:207` : `concurrent.requestCode(PHONE)` à travers le magasin à rendez-vous ;
- `OtpService.java:84` : `requestCode` appelle `store.get(sendsKey)` ;
- note `docs/realisation/implementation-notes/iteration-11.md:444` (« magasin à rendez-vous qui force la course »).

**Reference** : REV-11-003, vérification (« un magasin en mémoire bloque `get`/`take` le temps de lancer N vérifications parallèles ; avant correction, le test est rouge ») ; `CLAUDE.md`, « Façon de travailler » point 5 (test rouge d'abord).

**Constat** :

- `requestCode`, appelé sur un seul fil avant les vérifications, passe par `RendezVousStore.get`. Il attend seul à la barrière de 12 parties, jusqu'au délai de 2 s.
- La `TimeoutException` rompt la `CyclicBarrier`, et elle le reste : chaque `rendezVous()` suivant lève aussitôt `BrokenBarrierException`, ignorée.
- Les 12 vérifications ne sont donc jamais synchronisées. Le temps de la classe (2,126 s, dont 2 s d'attente inutile) le confirme.
- Après la correction, le test est vert de façon déterministe (`take` synchronisé), donc sans défaut fonctionnel.
- Mais avant la correction, son rouge dépendait de l'ordonnancement des fils : il ne prouve pas de façon fiable la régression qu'il garde. La note affirme le contraire.

**Correction attendue** :

1. Ne faire passer par la barrière que les vérifications. Par exemple :
   - émettre le code par un `OtpService` construit sur le magasin interne, sans rendez-vous ;
   - ou armer le rendez-vous (drapeau `armed`) après `requestCode`.
2. Faire échouer le test si la barrière est rompue ou expirée (`fail(...)` dans le `catch`), au lieu de l'ignorer.
3. Corriger la phrase de la note l. 444 si le comportement change.

**Verification** :

- `./mvnw -B test -Dtest=OtpServiceTest` : vert, et `OtpServiceTest` dure nettement moins de 2 s.
- Essai par mutation consigné dans la note : remplacer temporairement `store.take(key)` par `store.get(key)` dans `OtpService.verify`. Le test est alors rouge à chaque exécution, sur 5 exécutions successives. Retirer ensuite la mutation.

**Decision** : A corriger

### REV-11-014 — Le test Gateway de REV-11-002 ne vérifie ni le problem+json ni le code, et omet un des trois jetons

**Gravite** : Mineur
**Emplacement** : `Healthy.Gateway/tests/Healthy.Gateway.Tests/Authentication/GatewayTwoRealmsTests.cs:104-118` : deux `InlineData` (`aaa.bbb.ccc`, `iss` numérique), seule assertion `StatusCode == Unauthorized` (l. 117).
**Reference** : REV-11-002, vérification (« `Authorization: Bearer aaa.bbb.ccc` répond `401` problem+json ») ; `CLAUDE.md`, « Erreurs » (problem+json avec un code stable `<domaine>.<raison>`) ; modèle existant `StatusCodeProblemDetailsTests.cs:32-38` (`ReadProblemAsync` : statut puis `application/problem+json`).

**Constat** :

- Le test prouve le 401, donc l'absence d'erreur 500. C'est l'essentiel.
- Il ne vérifie pas la forme de la réponse demandée par la revue : `application/problem+json`, code `auth.unauthenticated`.
- Il omet le jeton dont la charge utile n'est pas du JSON (`eyJhbGciOiJSUzI1NiJ9.bm90LWpzb24.c2ln`), couvert seulement côté Shared.

**Correction attendue** :

- Ajouter `[InlineData("eyJhbGciOiJSUzI1NiJ9.bm90LWpzb24.c2ln")]`.
- Vérifier `response.Content.Headers.ContentType!.MediaType` = `application/problem+json` et le code `auth.unauthenticated` du corps, comme `StatusCodeProblemDetailsTests.Given_AnonymousCallOnProxiedRoute_When_Requested_Then_401AuthUnauthenticated`.

**Verification** : `dotnet test Healthy.Gateway/Healthy.Gateway.slnx --filter "FullyQualifiedName~Given_UnreadableJwsLookingToken"` : 3 cas verts, avec les deux nouvelles assertions.
**Decision** : A corriger

### REV-11-015 — La note ne consigne pas les validations jouées après les corrections et garde deux mentions périmées

**Gravite** : Mineur
**Emplacement** : `docs/realisation/implementation-notes/iteration-11.md`

- l. 431 : « Les passes .NET d'intégration, la pile complète et l'E2E restent à rejouer par l'orchestrateur » ;
- l. 458 : `OidcAuthenticationService` « à constater à la construction de l'APK » ;
- l. 270-285 (« Validations du point d'arrêt 2 ») : la ligne d'intégration (294 verts, l. 280) ne dit pas si la passe inclut les corrections post-revue ;
- `docs/realisation/recette/iteration-11.md`, CT-11-001, 003 et 015 : constat « 31 unitaires et 15 d'intégration ».

**Reference** : `CLAUDE.md`, « Façon de travailler » point 4 (trace dans la note) ; REV-11-005 ; critère d'acceptation 8 du plan.

**Constat** :

- L'orchestrateur a joué sous WSL, après les corrections :
  - les tests d'intégration .NET des 8 projets (294 verts) ;
  - la pile complète et l'E2E (26 sur 26) ;
  - le build Android Release de Patient, qui compile `OidcAuthenticationService`.
- La note les présente encore comme à faire, ou ne les distingue pas de la passe du point d'arrêt 2.
- Les volets automatiques du cahier datent de la passe Maven d'avant la revue (31 et 15). La passe post-revue (32 et 18, dont `SimulatorDisabledIT`) n'y figure pas.
- Le décompte « 31 et 15 » demandé par REV-11-012 reste exact pour la passe qu'il date. Seule manque la mention de la passe post-revue.

**Correction attendue** :

- l. 431 : remplacer « restent à rejouer » par les résultats datés :
  - intégration .NET des 8 projets, avec le décompte par projet ;
  - pile complète et `Healthy.E2E` (26 sur 26) ;
  - build Android Release de Patient.
- l. 458 : « constaté : build Android Release de Patient réussi le 07/12/2026 ».
- l. 280 : préciser si la passe d'intégration a été jouée avant ou après les corrections post-revue.
- Cahier, CT-11-001, 003 et 015 : ajouter « après la revue : 32 unitaires et 18 d'intégration verts (07/12/2026) ».

**Verification** :

- `git grep -n "restent à rejouer\|à constater à la construction de l'APK" -- docs/realisation/implementation-notes/iteration-11.md` est vide.
- `git grep -n "32 unitaires et 18" -- docs/realisation/recette/iteration-11.md` renvoie 3 lignes.

**Decision** : A corriger

### REV-11-016 — Trace de débogage laissée dans `RealmClaimsIT`

**Gravite** : Mineur
**Emplacement** : `Healthy.Keycloak/healthy-keycloak-sms-otp/src/test/java/ci/healthy/keycloak/it/RealmClaimsIT.java:159` : `System.out.println("Lockout observed: HTTP " + locked.statusCode() + " " + locked.body());`
**Reference** : `CLAUDE.md`, « Conventions » (lisibilité des tests) ; aucun autre test du module n'écrit sur la sortie standard.
**Constat** :

- La ligne a servi à observer le code de réponse pendant la mise au point (HTTP 401, consigné note l. 464).
- Elle pollue la sortie de `./mvnw -B verify` et les rapports Surefire et Failsafe de CI.
- Elle n'apporte rien aux assertions qui suivent (l. 160-165).

**Correction attendue** : supprimer la ligne.
**Verification** :

- `git grep -n "System.out" -- Healthy.Keycloak/healthy-keycloak-sms-otp/src/test` est vide.
- `./mvnw -B test` vert ; le test d'intégration n'est pas modifié sur le fond.

**Decision** : A corriger

## Points verifies sans remarque

**Activation explicite du simulateur (REV-11-001).**

- L'option `spi-sms-sender-simulator-enabled` est aussi l'option standard d'activation d'un fournisseur par Keycloak (`spi-<spi>-<fournisseur>-enabled`, vraie par défaut). Le `isSupported` de la fabrique la relit avec la valeur par défaut `false`. Les deux lectures concordent : sans l'option, aucun fournisseur ; avec `true`, enregistrement.
- La ressource lit explicitement la portée `sms-sender.simulator` (`Config.scope(SmsSenderSpi.NAME, SimulatorSmsSenderProviderFactory.ID)`), et non sa propre portée `realm-restapi-extension.sms-simulator` : bonne portée.
- **Image** :
  - `docker/keycloak/Dockerfile` (inchangé) fait `kc.sh build` sans l'option, donc l'image construite n'enregistre pas le simulateur ;
  - un démarrage `start --optimized` reste fermé ;
  - la pile de développement (`command: start-dev`, `docker-compose.yml:69`) refait l'augmentation et lit `KC_SPI_SMS_SENDER_SIMULATOR_ENABLED`, ce que confirme l'E2E 26 sur 26.
- `SimulatorDisabledIT` démarre le conteneur sans **aucune** variable SPI. C'est exactement le cas par défaut visé par la revue. Il vérifie le `404`, et l'absence de numéro dans le corps.
- La fixture partagée et la pile activent l'option. Aucun autre fichier de configuration ou de CI ne référence le simulateur (`git grep KC_SPI_SMS`).

**Refus de l'ancienne clé (REV-11-006).**

- Les 8 `appsettings.json` (7 API et Gateway) ne portent que `Realms:Patients:Authority`, `Realms:Professionals:Authority` et `Audience`. Aucun `appsettings.*.json` ne contient l'ancienne clé.
- Aucune occurrence de `Authentication__Authority` ou `Authentication:Authority` dans les `*.yml`, `*.json`, `*.sh`, `*.ps1`, `Dockerfile` ou fabriques de tests, hors tests dédiés de Shared. Le démarrage d'aucun hôte n'est donc cassé ; l'intégration .NET et l'E2E sont verts.
- Le contrôle s'applique avant la garde d'environnement : il vaut pour Development comme pour Production. Une valeur vide ou blanche est tolérée, donc un `Authentication__Authority=` hérité ne bloque pas.
- Les documents des itérations 01 à 08 citent encore l'ancienne clé. Ils restent historiques, comme la note l'indique.

**`take` atomique (REV-11-003).**

- `verify` ne fait plus aucun `remove` séparé. Les trois issues sont correctes :
  - code valide : l'entrée reste consommée ;
  - dernier essai : l'entrée n'est pas réécrite ;
  - essai restant : réécriture avec la durée de vie restante (`remaining(expiresAt, now)`).
- Une requête concurrente reçoit `Expired`, géré par l'authenticator (`smsCodeExpired`, `SmsOtpAuthenticator.java:101`).
- `InMemoryOtpStateStore.take` est synchronisé, sur le même moniteur que `get`, `put` et `remove`.

**Force brute dans `professionals` (REV-11-009).**

- `Healthy.E2E` n'envoie que des mots de passe valides : `GatewayE2EFixture.cs:124-138` (`e2e-admin`) et `IdentityE2ETests.cs:57,70` (`pro-multi`). Les connexions réussies n'alimentent pas le compteur d'échecs.
- Le test de verrouillage crée son propre utilisateur (`lock-<uuid>`) : aucun utilisateur partagé de la fixture n'est verrouillé pour les autres tests du conteneur commun.
- `realm-patients.json` est inchangé : l'OTP y est borné par RG-002.

**Jetons hors ligne (REV-11-004).**

- Le rôle `offline_access` reste défini dans le realm, mais n'est plus attribué par défaut ni proposé par aucun client.
- Le realm `patients` (90 jours voulus, NFR-014) est intact.
- L'application Pro n'a aucun paquet d'authentification (D13). Le retrait du client `healthy-pro-mobile` n'a donc aucun effet à cette itération, et la décision est renvoyée à l'itération 15 (`docs/SECURITE.md:24`).

**Déconnexion mobile (REV-11-007).**

- Le jeton d'accès et le magasin sont effacés avant tout appel réseau.
- L'annulation demandée par l'appelant reste propagée, après l'effacement.
- Les tests existants de déconnexion restent verts (Core 97).
- La compilation de `OidcAuthenticationService` est attestée par le build Android Release de l'orchestrateur.

**Conventions.**

- Javadoc, commentaires et `///` en français ; messages d'exception en anglais : `The configuration key 'Authentication:Authority' is obsolete…`.
- Commentaires de `docker-compose.yml` en anglais, comme l'existant.
- Nommage `Given_When_Then` des 9 nouveaux tests (Java et .NET).
- Aucun test existant supprimé ni affaibli : le diff ne retire aucune assertion, il n'en ajoute que dans `Fakes.cs`, les tests et la fixture.
- Aucune nouvelle interface CQRS : `CqrsConventions` est inchangée, à juste titre.
- Encodage UTF-8 de tous les fichiers touchés, contenu versionné en LF inchangé.
