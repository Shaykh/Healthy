# Iteration 08 - Fin d'itération (taches 1 a 15) - Revue 1

**Base** : `503b189` ; périmètre : `git diff 503b189` sur l'arbre de travail, soit les 7 commits `40bdd39` à `7222036` (Tasks 1 à 10) plus les modifications non commitées (Tasks 11 à 14 et Task 15 Step 1) ; aucun fichier non suivi · **Relecteur** : sous-agent relecteur · **Verdict** : Corrections requises (points mineurs uniquement, aucun Bloquant ni Majeur)

> Revue réalisée le 01/12/2026 sur la branche `iteration/08_documentation_fr`. C'est la revue unique de fin d'itération (Task 15 Step 3).
>
> - **Références** : plan `planning/iteration-08-documentation-et-commentaires-fr.md` (D1 à D16, Tasks 1 à 15, critères d'acceptation) ; note `docs/realisation/implementation-notes/iteration-08.md` ; glossaire `docs/realisation/glossaire-traduction.md` (fait foi pour les termes) ; `docs/events/catalogue-evenements.md` ; `docs/SECURITE.md` ; `docs/PLAN_DE_TRAVAIL.md` (chantier 8) ; cahier `docs/realisation/recette/iteration-08.md` ; `CLAUDE.md`.
> - **Décisions validées** (D1 à D16) : non remises en cause ; seule la conformité de la réalisation est contrôlée.
> - **Hors défaut** : la recette manuelle (CT-08-001, 003, 004, 005) et le bilan final D15 (constats attendus de l'utilisateur) sont à jouer ou à fournir par l'utilisateur ; ils ne sont pas comptés comme des défauts. L'échec de `GatewayHealthEndpointsTests.Given_BackendsDown_When_GetHealthReady_Then_SameAnswerAsAggregatedHealth` sur ce poste (services de l'utilisateur actifs, vert sous WSL) est connu et n'est pas relevé.
> - **Numérotation** : `REV-08-001` et suivants. Gravités : Bloquant, Majeur, Mineur, Remarque (sans correction de code exigée). **Préexistant** : défaut déjà présent sur `503b189`.

## Synthese

**Correctifs de la Task 2.** Les cinq reports de l'itération 07 et D12 sont réalisés et testés, avec le rouge consigné dans la note pour chacun :

- AN-07-09 : garde d'audience inconditionnelle dès qu'une `Authority` est renseignée ; `healthy-api` dans les sept `appsettings.json` d'API, comme la Gateway.
- D12 : `IncludeXmlComments` sur les `Healthy.*.xml` à côté de l'exécutable.
- AN-07-01 : messages de champ restitués.
- AN-07-02 : test d'URL absolue par `/^https?:\/\//i`.
- AN-07-03 : message principal traduit par statut HTTP, `detail` de l'API conservé (D8).
- REV-07-018 : échec absorbé dans le chargeur.

Aucune régression de démarrage n'est trouvée : la seule configuration qui renseigne une `Authority` hors tests est `docker-compose.full.yml` (CI `e2e` comprise), qui fixe déjà `Authentication__Audience: healthy-api` (`docker-compose.full.yml:12-14`). Les tests qui fixent une `Authority` héritent de l'audience de `appsettings.json` (Gateway, Billing) ou la fournissent (`AuthenticationServiceExtensionsTests`, `ApiDefaultsExtensionsTests`). Les tests remplacés (`http-error.util.spec.ts`) figeaient le comportement à corriger ; le remplacement est justifié dans la note.

Trois réserves mineures :

- la validation d'audience elle-même n'est figée par aucun test (REV-08-001) ;
- le correctif REV-07-018 supprime les nouvelles tentatives de Transloco, et la documentation décrit imparfaitement le repli (REV-08-002) ;
- un commentaire anglais subsiste sur l'intercepteur modifié (REV-08-003).

**D16.** Le montage `/var/lib/postgresql` est correct pour les images 18+ et vérifié sous WSL sur volume neuf. Le cas d'un volume 16 existant, décrit par le runbook, n'a pas été observé (REV-08-007).

**Documentation.** Échantillon d'affirmations contrôlées dans le code, toutes exactes (voir « Points vérifiés sans remarque ») :

- valeurs par défaut de l'outbox, du consommateur, du magasin d'idempotence, de `ApplicationRetry`, du circuit breaker et du rate limiting ;
- noms des files de retry et de DLQ ;
- 16 événements et 11 abonnements ;
- ports `launchSettings.json` et routes de la Gateway ;
- politiques des contrôleurs ;
- versions et budgets du Dashboard, ordre des intercepteurs, options `keycloak-js`, jobs de CI ;
- registre des risques (seuil de Shared, absence de `Meter`, CORS de la Gateway).

Les liens relatifs et les ancres de tous les Markdown modifiés hors `docs/realisation/` et `planning/` sont valides (contrôle scripté : 0 cible ni ancre absente). Le glossaire n'est pas appliqué de façon uniforme : « clé de routage » dans les README de composants, « file morte » et « publisher » dans le README racine (REV-08-005, REV-08-006).

**Commentaires XML.** Échantillon de 5 à 7 fichiers par solution, soit 52 fichiers. Les traductions sont fidèles et plusieurs reformulations sont plus exactes que l'anglais. Contrôles dans le code :

- `IAppointmentRepository.AddWithCodeGenerationAsync` (aucune transaction propre) ;
- `HasOverlappingAppointmentAsync` (exclusion des annulés et des absences) ;
- `Invoice.Create` (XOF, date du jour UTC) ;
- `SwaggerExtensions` (404, 503) ;
- `Error` (mapping 400 et 409 de `ErrorResultExtensions`).

Le diff `.cs` hors fichiers de la Task 2 ne contient **que** des lignes `///` (contrôle `git diff 503b189 -U0` : sortie vide), et les fins de ligne sont inchangées sur tous les fichiers modifiés. Une seule référence XML est perdue sur tout le diff (REV-08-004). `Directory.Build.props` est conforme à D7 et D13.

**Validations rejouées par le relecteur** (copie hors arbre, binaires de l'arbre verrouillés par les services de l'utilisateur) :

- `controle-anglais.ps1` sur tout le dépôt : code 0 ;
- `dotnet build --no-incremental` des 10 solutions : **0 avertissement, 0 erreur** ;
- `dotnet test --filter "Category!=Integration"` des 9 solutions : tout vert, sauf l'échec connu de la Gateway et un échec isolé de `Healthy.Shared.Infrastructure.Tests`, non reproduit sur 8 exécutions (REV-08-010) ;
- `dotnet format --verify-no-changes` (Shared, Appointment, Notification) : code 0.

Tests du Dashboard non rejoués (résultats de la note : 256 verts, couverture 87,28 / 76,55 pour des seuils de 86 / 73).

**Critères d'acceptation.**

| Critère | État |
| --- | --- |
| AN-07-01, 02, 03, REV-07-018, AN-07-09 corrigés, rouge puis vert ; démarrage refusé sans `Audience` ; PKCE au backlog | Rempli (tests, note, `PLAN_DE_TRAVAIL.md` 5.C.4). Démarrage sans variable d'audience : prouvé en intégration pour Billing (`TestAuthenticationKitTests`, vert sous WSL), CT-08-001 à jouer pour Patient et Staff |
| Descriptions `///` dans Swagger, en français | Mécanisme prouvé (`ApiSwaggerDocumentationTests`) ; rendu réel : CT-08-005 à jouer |
| 14 Markdown + README Notification en français, 8.3.1 à 8.3.8, plus de PrimeNG, Karma ni `@ngneat/transloco` hors historique, aucun lien cassé | Rempli. Mentions restantes : historique de `PLAN_DE_TRAVAIL.md`, ADR 0002, `CHAINE_CI_CD.md:80`, `.github/audit-exceptions.md:15` ; statuts 8.3.x à mettre à jour par la Task 15 Step 4. Réserves de glossaire : REV-08-005, REV-08-006 |
| Rejeu DLQ réussi à partir du texte français | Rempli (note, Task 4 Step 2) |
| Script de contrôle sans occurrence non justifiée | Rempli (code 0, 3 exceptions ciblées) |
| Diff C# limité aux `///`, 0 CS1591 dans Shared, 0 CS1573 | Rempli (vérifié) |
| Recette CT-08-001 à 005 jouée | À jouer par l'utilisateur (non compté comme défaut) |
| Solutions vertes, formatage, seuils de couverture | Rempli pour les tests unitaires et d'architecture (rejoués), le build et le formatage. Intégration : verte sous WSL au point d'arrêt 2, à rejouer en fin d'itération par l'orchestrateur |

**Décompte** : 0 Bloquant, 0 Majeur, 8 Mineur, 3 Remarque.

## Points

### REV-08-001 — La validation de l'audience JWT n'est figée par aucun test après la réécriture du bloc

**Gravite** : Mineur
**Emplacement** : `Healthy.Shared/src/Healthy.Shared.Infrastructure/Authentication/AuthenticationServiceExtensions.cs:74-79` ; `Healthy.Shared/tests/Healthy.Shared.Infrastructure.Tests/Authentication/AuthenticationServiceExtensionsTests.cs` (aucune assertion sur `JwtBearerOptions`)
**Reference** : plan, Task 2 Step 1 (AN-07-09) ; `docs/SECURITE.md`, ligne du mode Keycloak (« Jeton validé (émetteur, durée, audience) ») ; `CLAUDE.md`, façon de travailler, règle 5
**Constat** : la Task 2 a réécrit la configuration du `JwtBearer`. Le bloc conditionnel et le `TokenValidationParameters ??=` ont été retirés, et `ValidateAudience = true` / `ValidAudience = audience.Trim()` sont désormais inconditionnels. Le nouveau test couvre seulement la levée d'exception quand l'audience est absente. `git grep "ValidAudience\|ValidateAudience\|JwtBearerOptions" -- "*/tests/*.cs"` ne renvoie rien. Une régression qui désactiverait la validation d'audience (l'objet même d'AN-07-09 : « sans audience, le jeton d'un autre client du même realm serait accepté ») resterait donc verte. Il en irait de même pour `ValidateIssuer` et `ValidateLifetime`.
**Correction attendue** : ajouter dans `AuthenticationServiceExtensionsTests` un test, par exemple `Given_AuthorityAndAudience_When_Registering_Then_JwtBearerValidatesAudienceIssuerAndLifetime`. Il construit le fournisseur avec `Authority` et l'audience `" healthy-api "`, résout `IOptionsMonitor<JwtBearerOptions>.Get(JwtBearerDefaults.AuthenticationScheme)` et vérifie :

- `Audience == "healthy-api"` ;
- `TokenValidationParameters.ValidateAudience` à `true` ;
- `ValidAudience == "healthy-api"` ;
- `ValidateIssuer` et `ValidateLifetime` à `true`.

**Verification** : le test est vert ; il devient rouge si l'on retire `ValidateAudience = true` (essai consigné dans la note).
**Decision** : A corriger (orchestrateur, 01/12/2026 : retenu)
**Traitement** : Test `AuthenticationServiceExtensionsTests.Given_AuthorityAndAudience_When_Registering_Then_JwtBearerValidatesAudienceIssuerAndLifetime` ajouté (audience `" healthy-api "` rognée ; `Audience`, `ValidateAudience`, `ValidAudience`, `ValidateIssuer`, `ValidateLifetime`). Vert (41 tests de la classe). Contrôle par mutation : `ValidateAudience = false` temporairement dans `AuthenticationServiceExtensions.cs` donne 1 échec (`options.TokenValidationParameters.ValidateAudience`), fichier rétabli ensuite, 41 verts. Consigné dans la note.

### REV-08-002 — REV-07-018 : l'échec absorbé dans le chargeur supprime les nouvelles tentatives de Transloco ; repli décrit de façon inexacte

**Gravite** : Mineur
**Emplacement** : `Healthy.Dashboard/src/app/core/i18n/transloco-http.loader.ts:22` ; `Healthy.Dashboard/src/app/core/i18n/transloco-app.config.ts` (`fallbackLang: 'en'`, `missingHandler.useFallbackTranslation: true`) ; `docs/FRONTEND_ARCHITECTURE.md:103` ; note `iteration-08.md`, Task 2 Step 6 (« Limite consignée »)
**Reference** : plan, Task 2 Step 6 (REV-07-018) ; D4 (affirmation revérifiée contre le code) ; `CLAUDE.md`, façon de travailler, règle 4 (écart consigné)
**Constat** :

- `catchError(() => of({}))` transforme chaque échec HTTP en succès avant que Transloco ne le voie. Les nouvelles tentatives intégrées de Transloco (`failedRetries`) ne se déclenchent donc plus, même pour une erreur passagère d'un seul chargement. Cette conséquence n'est pas consignée : la note ne mentionne que l'absence de rechargement avant rafraîchissement de la page.
- `FRONTEND_ARCHITECTURE.md:103` affirme que « les clés s'affichent à la place des libellés ». Avec `useFallbackTranslation: true`, quand seule la langue choisie (`fr`) échoue, une clé absente est cherchée dans la langue de repli `en`, chargée à part. Ce sont alors les libellés anglais qui devraient s'afficher, et les clés seulement quand toutes les langues échouent. Ce point est à confirmer par un test : seul le cas « toutes les langues échouent » est testé (`transloco-app.config.spec.ts`).

**Correction attendue** :

- Ajouter un test `Given_OnlyFrenchFailsToLoad_When_RenderingTranslatedLabel_Then_EnglishFallbackLabelShown` dans `transloco-app.config.spec.ts` (`fr.json` en 500, `en.json` servi) et en consigner le résultat.
- Corriger `FRONTEND_ARCHITECTURE.md:103` selon le comportement constaté, par exemple : « libellés de la langue de repli (anglais) si seule la langue choisie échoue ; clés si toutes échouent ».
- Soit rétablir des nouvelles tentatives dans le chargeur (`retry({ count: 2, delay: … })` avant `catchError`, avec un test), soit consigner la perte des nouvelles tentatives dans la note (« Limite consignée » du Step 6) et dans le commentaire de `transloco-http.loader.ts`.

**Verification** : le nouveau test est vert ; `FRONTEND_ARCHITECTURE.md` et la note décrivent le comportement observé dans ce test ; `npx ng test --watch=false --coverage` et `npx ng lint` restent verts.
**Decision** : A corriger (orchestrateur : retenu ; le comportement du repli est d'abord établi par un test, la documentation suit le test)
**Traitement** : Test `Given_OnlyFrenchFailsToLoad_When_RenderingTranslatedLabel_Then_EnglishFallbackLabelShown` ajouté (`fr.json` en 500, `en.json` servi) : le libellé anglais s'affiche. Le test des langues toutes en échec affirme désormais aussi que la clé `shell.signIn` s'affiche. `docs/FRONTEND_ARCHITECTURE.md` (§ 7) et le commentaire de `transloco-http.loader.ts` décrivent ces deux cas et la perte des nouvelles tentatives de Transloco ; limite consignée dans la note. Correctif de REV-07-018 inchangé. `npx ng test --watch=false --coverage` : 257 verts, 87,61 / 76,55 / 87,28 ; `npx ng lint` vert.

### REV-08-003 — Commentaire JSDoc resté en anglais sur l'intercepteur modifié par la Task 2

**Gravite** : Mineur
**Emplacement** : `Healthy.Dashboard/src/app/core/http/http-interceptors.ts:10`
**Reference** : `CLAUDE.md`, Conventions, « Langue » (commentaires de tout code nouveau ou modifié en français) ; plan, périmètre exclu (« code et commentaires du Dashboard (TypeScript) : seul leur README est traité, **hors code modifié par la Task 2** »)
**Constat** : le corps de `gatewayBaseUrlInterceptor` a changé (AN-07-02) et la constante ajoutée juste au-dessus porte un commentaire français (ligne 7). Son propre commentaire reste en anglais : `/** Prepends Gateway base URL for relative paths (e.g. `/api/v1/...`). */`.
**Correction attendue** : traduire, par exemple `/** Préfixe par l'URL de la Gateway les chemins relatifs (par exemple `/api/v1/...`) ; une URL absolue (`http://` ou `https://`) est laissée telle quelle. */`.
**Verification** : `git grep -n "Prepends" -- Healthy.Dashboard/src` ne renvoie rien ; `npx ng lint` reste vert.
**Decision** : A corriger (orchestrateur : retenu)
**Traitement** : JSDoc traduit en français ; `git grep -n "Prepends" -- Healthy.Dashboard/src` ne renvoie rien ; `npx ng lint` vert.

### REV-08-004 — Référence XML `<see cref>` perdue à la traduction

**Gravite** : Mineur
**Emplacement** : `Healthy.Shared/src/Healthy.Shared.Web/ErrorResultExtensions.cs:16`
**Reference** : D3 (« balises XML et références conservées ») ; glossaire, § 1 et § 4 (« une référence à un type ou membre passe par `<see cref>` ou `<c>` »)
**Constat** : l'anglais portait `<see cref="ProblemDetails.Extensions"/>["code"]`. La traduction porte `<c>Extensions["code"]</c>`. C'est la seule référence XML retirée sur l'ensemble du diff (comparaison scriptée, fichier par fichier, des `cref`, `paramref`, `typeparamref`, `name` et `langword` des lignes `///` retirées et ajoutées).
**Correction attendue** : rétablir la référence, par exemple `/// Le code de domaine est dans <see cref="ProblemDetails.Extensions"/> (clé <c>"code"</c>) ; <see cref="ProblemDetails.Detail"/> contient le message de l'erreur.`
**Verification** : `git diff 503b189 -U0 -- Healthy.Shared/src/Healthy.Shared.Web/ErrorResultExtensions.cs` montre `cref="ProblemDetails.Extensions"` en ligne ajoutée ; `dotnet build Healthy.Shared/Healthy.Shared.slnx --no-incremental` : 0 avertissement ; `controle-anglais.ps1 Healthy.Shared` : code 0.
**Decision** : A corriger (orchestrateur : retenu)
**Traitement** : Référence `<see cref="ProblemDetails.Extensions"/>` rétablie (texte français) ; visible en ligne ajoutée de `git diff 503b189 -U0` ; `dotnet test` de Shared (build sans avertissement), `dotnet format --verify-no-changes` code 0, `controle-anglais.ps1` code 0.

### REV-08-005 — « Clé de routage » dans les README de composants, contre le glossaire et la normalisation des `///`

**Gravite** : Mineur
**Emplacement** :

- `Healthy.Appointment/README.md:90` ;
- `Healthy.Billing/README.md:82`, `:89` ;
- `Healthy.Inventory/README.md:78` ;
- `Healthy.MedicalRecords/README.md:79`, `:86` ;
- `Healthy.Notification/README.md:77`, `:79` ;
- `Healthy.Patient/README.md:78` ;
- `Healthy.Staff/README.md:81`.

**Reference** : glossaire, § 2 (« routing key (f.) » conservé en anglais) ; note, Tasks 11 à 14 (« clé de routage » normalisé en « routing key » dans les `///`) ; D1 (cohérence entre Markdown et code)
**Constat** :

- Les en-têtes de tableaux et la prose de ces sept README emploient « Clé de routage ».
- Le README racine (`README.md:327`, `:331`, `:338`, `:384`), `docs/RUNBOOKS.md` (`:38`, `:49`, `:54` à `:60`) et les `///` (normalisés aux Tasks 11 à 14) emploient « routing key ».
- Le catalogue des événements (`docs/events/catalogue-evenements.md:22`, `:41`, `:66`) emploie aussi « clé de routage ». Il est antérieur à l'itération, déjà en français et hors périmètre de la traduction : c'est probablement la source de l'écart.

**Correction attendue** : remplacer « Clé de routage » ou « clé de routage » par « Routing key » ou « routing key » dans les sept README. Ajouter au glossaire, § 2, une phrase sur le catalogue : soit il conserve « clé de routage » (document de référence antérieur, synonyme toléré), soit il est aligné par une correction du contrat.
**Verification** : `git grep -n -i "clé de routage" -- "Healthy.*/README.md" README.md docs/RUNBOOKS.md` ne renvoie rien ; le glossaire mentionne le cas du catalogue ; `controle-anglais.ps1` : code 0.
**Decision** : A corriger (orchestrateur : README alignés sur « routing key » ; le catalogue conserve « clé de routage », synonyme toléré consigné au glossaire, sans modification du contrat)
**Traitement** : « Clé de routage » / « clé de routage » remplacés par « Routing key » / « routing key » dans les sept README (11 occurrences) ; phrase ajoutée au glossaire, § 2 (le catalogue, antérieur, conserve « clé de routage », synonyme toléré ; catalogue non modifié). `git grep -n -i "clé de routage" -- "Healthy.*/README.md" README.md docs/RUNBOOKS.md` : vide.

### REV-08-006 — README racine et runbook : « file morte » et « publisher » au lieu des termes du glossaire

**Gravite** : Mineur
**Emplacement** : `README.md:350`, `:375`, `:391` (« file morte ») et `:388` (« le publisher RabbitMQ ») ; `docs/RUNBOOKS.md:34` (« **file morte** (DLQ) »)
**Reference** : glossaire, § 2 (« DLQ, dead-letter : première occurrence d'un document : « file de messages en échec (dead-letter queue, DLQ) » ») et § 3 / § 6 point 5 (« publisher » traduit par « producteur », `IMessagePublisher` en code)
**Constat** :

- La première mention de la DLQ dans `README.md` (ligne 350) est « file morte (DLQ) », reprise lignes 375 et 391.
- Dans `RUNBOOKS.md`, l'intitulé de la ligne 32 applique le glossaire, mais la ligne 34 introduit « file morte ».
- `README.md:388` écrit « le publisher RabbitMQ » en prose.
- Les README de composants appliquent correctement la forme du glossaire (par exemple `Healthy.Billing/README.md:92`).

**Correction attendue** : `README.md:350` « file de messages en échec (dead-letter queue, DLQ) » puis « DLQ » ou « file DLQ » aux lignes 375 et 391 ; `RUNBOOKS.md:34` « copié dans la DLQ » ; `README.md:388` « le producteur RabbitMQ (`RabbitMQMessagePublisher`) ».
**Verification** : `git grep -n "file morte\|publisher RabbitMQ" -- README.md docs/RUNBOOKS.md` ne renvoie rien ; `controle-anglais.ps1 README.md` et `controle-anglais.ps1 docs/RUNBOOKS.md` : code 0.
**Decision** : A corriger (orchestrateur : retenu)
**Traitement** : `README.md` : « file de messages en échec (dead-letter queue, DLQ) » à la première mention, puis « la DLQ » ; « le producteur RabbitMQ (`RabbitMQMessagePublisher`) » ; `docs/RUNBOOKS.md:34` : « copié dans la **DLQ** ». `git grep -n "file morte\|publisher RabbitMQ" -- README.md docs/RUNBOOKS.md` : vide ; `controle-anglais.ps1` code 0.

### REV-08-007 — D16 : symptôme d'un volume PostgreSQL 16 existant affirmé sans vérification

**Gravite** : Mineur
**Emplacement** : `docs/RUNBOOKS.md:174` (« Un volume créé par une image 16 n'est **pas lisible** par PostgreSQL 19 sans migration ») ; `docker-compose.yml:15-18` ; note `iteration-08.md`, « D16 : correction du montage du volume PostgreSQL » (vérification sur **volume neuf** uniquement)
**Reference** : D16 (« procédure de recréation du volume local dans le runbook ») ; D4 (affirmation revérifiée contre le code, sinon retirée ou marquée « à confirmer »)
**Constat** : la procédure vise le développeur qui a déjà un volume `healthy_healthy_postgres_data` créé par l'image 16 (c'est le cas du poste de l'utilisateur, d'après la note). Avant D16, ce volume était monté sur `/var/lib/postgresql/data`, avec les fichiers du cluster à sa racine. Il est maintenant monté sur `/var/lib/postgresql`. Le comportement de `postgres:19-alpine` dans ce cas n'a pas été observé : refus de démarrer, ou initialisation silencieuse d'un cluster neuf dans le sous-dossier versionné à côté des anciens fichiers, avec des bases vides et `init.sql` rejoué. Le message de la ligne 174 n'est donc pas prouvé, alors que c'est lui qui permet au développeur de reconnaître la situation et d'appliquer la procédure.
**Correction attendue** : rejouer sous WSL, dans un projet Compose isolé comme pour la vérification D16 :

1. créer un volume avec `postgres:16-alpine` monté sur `/var/lib/postgresql/data` et y écrire une table ;
2. relancer avec le `docker-compose.yml` actuel ;
3. consigner le symptôme réel dans la note (journal du conteneur, état `healthy` ou non, bases visibles) ;
4. reformuler `RUNBOOKS.md:174` d'après ce constat (message d'erreur cité, ou « le conteneur démarre sur une base vide et les anciennes données restent dans le volume ») ;
5. ou, à défaut de rejeu, marquer la phrase « à confirmer » (D4).

**Verification** : la note contient le résultat du rejeu (commandes et constat) ; la phrase du runbook correspond au constat ; `controle-anglais.ps1 docs/RUNBOOKS.md` : code 0.
**Decision** : A corriger (orchestrateur : rejouer le cas d'un volume 16 existant sous WSL, projet isolé ; à défaut, marquer « à confirmer »)
**Traitement** : Rejeu sous WSL, projet Compose isolé `hs-d16` (conteneur `hs-d16-postgres`, port 55432, volume `hs-d16_healthy_postgres_data`) : voir la note. Constat : le conteneur `postgres:19-alpine` s'arrête (code 1) avec « Error: in 18+, these Docker images are configured to store database data in a format which is compatible with "pg_ctlcluster"… there appears to be PostgreSQL data in: /var/lib/postgresql ». `docs/RUNBOOKS.md` reformulé d'après ce message. Nettoyage : `compose down -v` du seul projet isolé ; conteneurs `healthy-*` et volume `healthy_healthy_postgres_data` intacts.

### REV-08-008 — Section « Iteration 08 » de `docs/realisation/README.md` restée à l'état du point d'arrêt 1

**Gravite** : Mineur
**Emplacement** : `docs/realisation/README.md:120` (glossaire « à valider par l'utilisateur »), `:125` (cahier de recette « à créer »), `:139` (statut « tâche 1 réalisée sauf le glossaire à valider… (point d'arrêt 1) »)
**Reference** : `CLAUDE.md`, Organisation (« Trace : docs/realisation/ ») et façon de travailler, règle 4 ; méthode de relecture (« note de réalisation à jour »)
**Constat** : le glossaire a été validé le 30/11/2026, le cahier `recette/iteration-08.md` existe et les Tasks 2 à 14 et la Task 15 Step 1 sont faites. L'index de la trace affirme encore l'inverse.
**Correction attendue** : ligne 120, « validé par l'utilisateur le 30/11/2026 » ; ligne 125, lien vers [recette/iteration-08.md](recette/iteration-08.md) et vers la présente revue ; ligne 139, statut réel (« Tasks 1 à 14 et Task 15 Step 1 réalisées ; recette, relecture et bilan en cours »), à mettre à jour de nouveau à la clôture (Task 15 Step 4).
**Verification** : lecture de `docs/realisation/README.md` ; le contrôle des liens de la Task 3 Step 2 appliqué au fichier ne signale aucune cible absente.
**Decision** : A corriger (orchestrateur : retenu)
**Traitement** : `docs/realisation/README.md` (section « Iteration 08 » et ligne de statut) mis à l'état réel : glossaire validé le 30/11/2026, liens vers le cahier et la présente revue, statut « en cours » avec recette, constats D15 et bilan à faire.

### REV-08-009 — Parité des images PostgreSQL rompue entre le compose (19) et Testcontainers (16)

**Gravite** : Remarque
**Emplacement** : `docker-compose.yml:8` (`postgres:19-alpine`) ; `Healthy.Shared/tests/Healthy.Shared.Testing/Containers/PostgreSqlFixture.cs:16` (`postgres:16-alpine`)
**Reference** : décision D4 de l'itération 00 (« Images épinglées identiques au `docker-compose.yml` : `postgres:16-alpine` … Parité dev / test ») ; préexistant (montée Dependabot `f39ba91`, avant la base)
**Constat** : les tests d'intégration et la CI `integration` tournent sur PostgreSQL 16, alors que le développement local et la pile « full » (y compris le job `e2e`) tournent sur PostgreSQL 19 depuis la montée Dependabot. D16 a rendu le compose utilisable sans traiter cet écart. L'écart n'est consigné ni dans la note ni dans `RISKS_AND_IMPROVEMENTS.md`.
**Correction attendue** : sans correction de code dans cette itération. Consigner l'écart, soit dans `docs/RISKS_AND_IMPROVEMENTS.md` (section « Code et tests »), soit au backlog de `PLAN_DE_TRAVAIL.md` (aligner `PostgreSqlFixture.Image` sur la version du compose, ou épingler le compose), et le citer dans la note.
**Verification** : `git grep -n "postgres:16-alpine\|postgres:19" -- docs/RISKS_AND_IMPROVEMENTS.md docs/PLAN_DE_TRAVAIL.md` renvoie la ligne ajoutée.
**Decision** : A corriger, consignation seulement (orchestrateur : limite restante dans la note)
**Traitement** : Consigné dans la note, « Traitement de la revue 1 » (limite restante, à reprendre au backlog) ; aucun code modifié.

### REV-08-010 — Échec isolé de `Healthy.Shared.Infrastructure.Tests`, non reproduit

**Gravite** : Remarque
**Emplacement** : `Healthy.Shared/tests/Healthy.Shared.Infrastructure.Tests` (test non identifié)
**Reference** : Task 15 Step 1 (« toutes les solutions vertes »)
**Constat** : à la première exécution de `dotnet test Healthy.Shared/Healthy.Shared.slnx --no-build --filter "Category!=Integration"` (copie hors arbre, 01/12/2026), le projet a affiché « échec : 1, réussite : 144 ». Le test en cause n'a pas été capturé. Huit exécutions suivantes ont été vertes : 5 du projet seul et 3 de la solution, avec journal `trx`. Le diff de l'itération ne touche dans ce projet que les `///` et `AuthenticationServiceExtensionsTests` (déterministe). L'origine est probablement un test dépendant du temps, préexistant.
**Correction attendue** : aucune dans l'immédiat. Si l'échec réapparaît (poste ou CI), relancer avec `--logger "trx"`, identifier le test et l'inscrire dans la note.
**Verification** : sans objet tant que l'échec n'est pas reproduit.
**Decision** : Ecarté (orchestrateur : confirmé ; non reproduit, à surveiller ; mentionné dans la note)
**Traitement** : Écarté ; mention dans la note (à surveiller, `--logger "trx"` si l'échec réapparaît).

### REV-08-011 — Tableau de bord d'accueil : message d'erreur HTTP non traduit, hors du périmètre d'AN-07-03

**Gravite** : Remarque
**Emplacement** : `Healthy.Dashboard/src/app/features/admin/admin-dashboard/admin-dashboard.component.ts:96` (`return err.message || \`HTTP ${err.status}\`;`)
**Reference** : plan, Task 2 Step 5 (AN-07-03, limité à `http-error.util.ts`) ; cahier `recette/iteration-08.md`, CT-08-004 étape 3 (« jamais le texte anglais en dur ») ; préexistant
**Constat** : `formatHealthError` traduit l'erreur réseau (statut 0). Pour tout autre statut, en particulier le 503 de `/health` quand un backend est arrêté, il renvoie `HttpErrorResponse.message`, texte anglais d'Angular (« Http failure response for …: 503 … »). Ce chemin n'utilise pas `httpErrorDetail`. Ce n'est pas un défaut de la Task 2, mais un reste de la même famille qu'AN-07-03.
**Correction attendue** : sans correction exigée dans cette itération. Inscrire au backlog (5.C) l'usage de `httpErrorDetail(err, this.transloco)` dans `formatHealthError`, ou le consigner dans la note comme limite connue.
**Verification** : ligne de backlog ou mention dans la note.
**Decision** : A corriger, consignation seulement (orchestrateur : limite restante dans la note, backlog)
**Traitement** : Consigné dans la note comme limite restante (usage de `httpErrorDetail` dans `formatHealthError`, à inscrire au backlog 5.C) ; aucun code modifié.

## Points verifies sans remarque

**Task 2 (correctifs).**

- `AuthenticationServiceExtensions.cs:59-62` :
  - garde placée après la branche Development, donc sans effet sur le mode sans `Authority` ;
  - message d'exception en anglais, commentaire et `<exception>` en français.
- `appsettings.json` : section `"Authentication": { "Authority": "", "Audience": "healthy-api" }` présente dans les 7 API et la Gateway ; `Authority` vide conserve le schéma de développement.
- Environnements qui renseignent une `Authority` :
  - `docker-compose.full.yml:12-14` (audience fixée), utilisé par le job `e2e` de `ci.yml` ;
  - tests de la Gateway (audience héritée de son `appsettings.json`) ;
  - `TestAuthenticationKitTests` de Billing (audience héritée, intégration verte sous WSL d'après la note).
  - Aucun autre fichier `*.yml` ni `*.json` ne fixe `Authentication__Authority`.
- `ApiDefaultsExtensions.cs:48-50` :
  - énumération de `Healthy.*.xml` sans erreur si absent ;
  - XML des projets référencés copié par la compilation et la publication (`dotnet publish` des Dockerfile sans option contraire) ;
  - `GenerateDocumentationFile` réactivé seulement dans `Healthy.Shared.Web.Tests.csproj`, commenté.
- `ApiSwaggerDocumentationTests` : Kestrel sur `127.0.0.1:0`, sans Docker ; résumé français attendu dans `/swagger/v1/swagger.json`.
- Dashboard :
  - `httpErrorDetail(err, transloco)` : clés par statut (0, 400 et 422, 401, 403, 404, 409, 429, 5xx, autres) ;
  - `title` ajouté seulement pour `generic` ; `detail` et messages de champ ajoutés tels quels ;
  - 12 appels mis à jour dans les 4 composants appelants (`git grep httpErrorDetail`) ;
  - clés `httpError.*` identiques en FR et EN (`public/i18n/fr.json:229-240`, `en.json:229-240`).
- `ABSOLUTE_HTTP_URL = /^https?:\/\//i` couvre `httpfoo/bar` et `HTTPS://`.
- Neutralisation `config.onUnhandledError` du fil d'Ariane conservée avec justification écrite (chargeur factice du spec).
- Tests adaptés des composants : attentes enrichies (`<message traduit> <detail>`), non affaiblies.
- `docs/SECURITE.md` (mode Keycloak) et `environnement-recette-locale.md` mis à jour ; `recette/iteration-07.md` intact (trace historique).
- `PLAN_DE_TRAVAIL.md` : ligne 5.C.4 au backlog.
- Cahier `recette/iteration-08.md` : messages attendus vérifiés dans le code. `Date of birth cannot be in the future.` et `First name cannot exceed 100 characters.` viennent de `CreatePatientCommandValidator.cs:16,28` ; le formulaire accepte 200 caractères (`patient-form.component.ts:64`).

**D16.**

- `docker-compose.yml:15-18` : montage `/var/lib/postgresql`, commentaire français.
- Aucune autre occurrence de configuration de `postgresql/data`.
- Procédure du runbook :
  - nom du volume `healthy_healthy_postgres_data` cohérent (pas de clé `name:` dans le compose, volume `healthy_postgres_data`) ;
  - `init.sql` crée bien les 7 bases ;
  - ancre `README.md#démarrage-rapide-première-installation` valide.

**Documentation (affirmations contrôlées dans le code).**

- `README.md`, messagerie et outbox :
  - `OutboxProcessor` : `IntervalSeconds` 5, `BatchSize` 50 plafonné à 100, `LeaseSeconds` 60, `MaxPublishAttempts` 0 (`OutboxProcessorOptions.cs`), annulation à la moitié du bail (`OutboxProcessorHostedService.cs:98`) ;
  - `MaxRetryCount` 3, délais 5 s, 30 s et 2 min, files `<file>.retry.<ms>ms` (`RabbitMQIntegrationEventConsumerHost.cs:700`) et `.dlq`, en-têtes `x-retry-count` et `x-last-error` ;
  - `ProcessedMessages` : 5 min, 7 j, 60 min ; `ApplicationRetry` : 3 et 500 ms ;
  - 16 événements, 11 abonnements (Billing 2, MedicalRecords 1, Notification 8 : `DependencyInjection.cs` des trois services).
- `README.md`, ports, routes et outillage :
  - ports HTTP et HTTPS de chaque service et de la Gateway conformes aux `launchSettings.json` ;
  - routes versionnées et non versionnées de la Gateway (`appsettings.json`, 14 routes) ;
  - `global.json` 10.0.403 avec `latestFeature`.
- `Healthy.Gateway/README.md` : `PermitLimit` 100 et `WindowSeconds` 60 ; circuit breaker 0,5, 5, 30, 30 et 10 (`CircuitBreakerOptions.cs`) ; `ActivityTimeout` 00:00:30.
- `Healthy.Notification/README.md` (nouveau) :
  - `RequireStaffMember`, `page` 1 et `pageSize` 20 ;
  - 8 files et routing keys conformes au code ;
  - index `IX_Notifications_SourceEventId_TargetId_Type_Unique`.
- `Healthy.Billing/README.md` : `RequireBillingStaff`, routes, statuts 0 à 3, `Billing:DraftInvoice`.
- `docs/FRONTEND_ARCHITECTURE.md` :
  - versions (`package.json`) et budgets 1,1 et 1,5 Mo ;
  - exclusions et seuils de couverture (`angular.json`) ;
  - ordre des intercepteurs (`app.config.ts:41-45`) ;
  - `check-sso`, `S256`, `checkLoginIframe: false`, `updateToken(60)` (`auth.service.ts:45-52`) ;
  - client `healthy-api`, `/health/live` dans `nginx.conf` ;
  - jobs `frontend` et `quality` (`ci.yml`).
- `docs/RISKS_AND_IMPROVEMENTS.md` : seuil Shared 60 (`.github/coverage-thresholds.json`), aucun `Meter` dans Shared, `Cors:AllowAnyOrigin: true` sur la Gateway, aucun `UseForwardedHeaders`, aucune migration au démarrage ; lignes « *(Addressed)* » retirées (D5).
- Liens : 0 cible ni ancre absente dans les 18 Markdown modifiés hors `docs/realisation/` et `planning/`. Ancres accentuées incluses, par exemple `RUNBOOKS.md#pile-complète-en-conteneurs-compose--full-`.
- Catalogue des événements : seule modification, la route `/api/v1/medicalrecords` corrigée (conforme au contrôleur), consignée par l'orchestrateur.

**Commentaires XML.**

- Échantillon relu (diff) : Shared 6, Gateway 5, Patient 5, Staff 5, Billing 5, Inventory 5, MedicalRecords 4, Appointment 7 (dont le contrôleur), Notification 6, soit 48 fichiers, plus 4 fichiers de Shared relus en entier.
- E2E : aucun fichier modifié ; les 45 lignes `///` étaient déjà en français (note, contrôle anglais code 0).
- Balises intactes, `<inheritdoc/>` conservés.
- Aucun `<summary>` ajouté ni retiré dans les services : nombres de `+` et de `-` égaux par solution. Les seuls ajouts sont les `<param>` de D13 et les membres de Shared (D7).
- `Directory.Build.props` :
  - `NoWarn` sans `CS1573` ;
  - `CS1591` retiré du `NoWarn` par condition pour `Healthy.Shared*` hors `*Tests` et `*.Testing`, sans props dans `Healthy.Shared/` ;
  - aucun `#pragma warning disable CS1591/CS1573` ni `NoWarn` dans un `.csproj`.
- Fins de ligne : aucune bascule LF et CRLF sur les fichiers modifiés (comparaison scriptée base et arbre).

**Script de contrôle (D10).**

- `controle-anglais.ps1` : marqueurs du plan complétés ; exclusions (`Migrations/`, `planning/`, `docs/realisation/`, `CHANGELOG.md`) conformes au plan ; blocs et extraits de code retirés.
- Une exception sans raison fait échouer le script.
- Les 3 exceptions sont des citations littérales, limitées par chemin (`docs/adr/0002-*`, `docs/RUNBOOKS.md`, `Healthy.Appointment/tests/*`) : aucune n'est trop large.
- Exécution sur tout le dépôt : sortie vide, code 0.
