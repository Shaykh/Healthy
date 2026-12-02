# Iteration 08 - Fin d'itération (taches 1 a 15) - Revue 2 (contre-revue)

**Base** : `503b189` ; périmètre : traitement de la revue 1, soit l'arbre de travail non commité au-dessus de `7222036` (`git diff`), relu contre la revue 1 ; aucun fichier non suivi hors `docs/realisation/revues/iteration-08-fin-revue-1.md` · **Relecteur** : sous-agent relecteur · **Verdict** : Conforme (2 points mineurs nouveaux, sans Bloquant ni Majeur ; leur traitement peut accompagner la clôture)

> Contre-revue réalisée le 01/12/2026 sur la branche `iteration/08_documentation_fr`.
>
> - **Références** : revue 1 `docs/realisation/revues/iteration-08-fin-revue-1.md` (REV-08-001 à 011, **Decision** et **Traitement**) ; note `docs/realisation/implementation-notes/iteration-08.md`, sections « Traitement de la revue 1 (fin d'itération) », « Limites restantes », « Validations du traitement de la revue 1 » ; glossaire `docs/realisation/glossaire-traduction.md` ; `CLAUDE.md`.
> - **Méthode** : chaque point de la revue 1 est vérifié contre la décision de l'orchestrateur, avec les vérifications qu'il prescrit ; les fichiers touchés par les corrections sont relus pour détecter un défaut nouveau. Les binaires de l'arbre n'étaient pas verrouillés : tests exécutés dans l'arbre, sans modification de fichier.
> - **Numérotation** : à partir de `REV-08-012`. Seuls les points restants ou nouveaux sont listés.

## Synthese

Les onze points de la revue 1 sont traités conformément aux décisions de l'orchestrateur : huit corrigés (REV-08-001 à 008), deux consignés dans la note comme limites restantes (REV-08-009, 011), un écarté et mentionné dans la note (REV-08-010). Aucune régression constatée.

- Le diff `.cs` hors fichiers de la Task 2 reste limité aux lignes `///` depuis `503b189`. Le diff `.cs` du traitement (au-dessus de `7222036`) ne contient, hors `///`, que le nouveau test de REV-08-001 et ses deux `using`.
- Les fins de ligne sont inchangées sur les 140 fichiers modifiés : aucun mélange LF et CRLF dans l'arbre, et `git diff --shortstat` est identique avec `--ignore-cr-at-eol`.
- Les liens ajoutés dans `docs/realisation/README.md` pointent vers des fichiers existants.

Deux points mineurs nouveaux, nés des corrections elles-mêmes :

- la phrase ajoutée au glossaire affirme que les `///` emploient « routing key », alors que six `///` de Shared, déjà en français avant l'itération, portent « clé de routage » (REV-08-012) ;
- `FRONTEND_ARCHITECTURE.md` présente comme « figée par » le spec l'absence de nouvelles tentatives de Transloco, que le spec n'affirme pas. Un commentaire du spec affirme même l'inverse (REV-08-013).

**Validations rejouées par le relecteur** (01/12/2026) :

- `dotnet test Healthy.Shared/Healthy.Shared.slnx --filter "FullyQualifiedName~AuthenticationServiceExtensionsTests"` : 41 réussis, 0 échec ;
- `dotnet test Healthy.Shared/Healthy.Shared.slnx --filter "Category!=Integration"` : Domain 51, Application 53, Architecture 45, Web 27, Infrastructure 146, tous verts, aucun avertissement de compilation ;
- `dotnet format Healthy.Shared/Healthy.Shared.slnx --verify-no-changes` : code 0 ;
- `npx ng test --watch=false --include src/app/core/i18n/transloco-app.config.spec.ts` : 2 tests verts ;
- `npx ng lint` : « All files pass linting » ;
- `pwsh docs/realisation/scripts/controle-anglais.ps1` (tout le dépôt) : code 0.

Non rejoués : suite complète du Dashboard avec couverture (résultat de la note : 257 verts, 87,61 / 76,55 / 87,28), contrôle par mutation de REV-08-001 (aucun fichier ne doit être modifié par le relecteur), rejeu D16 sous WSL (pas de Docker).

## Récapitulatif des points de la revue 1

| Point | Statut | Preuve |
| --- | --- | --- |
| REV-08-001 Validation d'audience non figée | Corrigé | `Healthy.Shared/tests/Healthy.Shared.Infrastructure.Tests/Authentication/AuthenticationServiceExtensionsTests.cs:113-129` : test `Given_AuthorityAndAudience_When_Registering_Then_JwtBearerValidatesAudienceIssuerAndLifetime`, audience `" healthy-api "`, assertions `Audience`, `ValidateAudience`, `ValidAudience`, `ValidateIssuer`, `ValidateLifetime` ; 41 verts ; mutation consignée dans la note (l. 721) |
| REV-08-002 Repli de Transloco, nouvelles tentatives | Corrigé (réserve nouvelle : REV-08-013) | `transloco-app.config.spec.ts:50-51` (clé affichée si tout échoue) et `:54-80` (libellé anglais si seul `fr` échoue), 2 verts ; `docs/FRONTEND_ARCHITECTURE.md:103` ; `transloco-http.loader.ts:13-17` ; note l. 723. Pas de `retry` ajouté : la perte des nouvelles tentatives est consignée, option prévue par la revue 1 |
| REV-08-003 JSDoc anglais de l'intercepteur | Corrigé | `http-interceptors.ts:10` en français ; `git grep -n "Prepends" -- Healthy.Dashboard/src` vide ; lint vert |
| REV-08-004 Référence `<see cref>` perdue | Corrigé | `ErrorResultExtensions.cs:16` : `<see cref="ProblemDetails.Extensions"/> (clé <c>"code"</c>)` en ligne ajoutée de `git diff 503b189 -U0` ; build sans avertissement, format code 0 |
| REV-08-005 « Clé de routage » dans les README | Corrigé (réserve nouvelle : REV-08-012) | 11 occurrences remplacées dans les sept README (`Healthy.Appointment/README.md:90`, `Healthy.Billing/README.md:82,89`, etc.) ; `git grep -n -i "clé de routage" -- "Healthy.*/README.md" README.md docs/RUNBOOKS.md` vide ; glossaire, `glossaire-traduction.md:48` ; catalogue non modifié, conforme à la décision |
| REV-08-006 « file morte » et « publisher » | Corrigé | `README.md:350` (première mention DLQ conforme au glossaire), `:375` « la DLQ », `:388` « le producteur RabbitMQ (`RabbitMQMessagePublisher`) » ; `docs/RUNBOOKS.md:34` « la **DLQ** » ; `git grep -n "file morte\|publisher RabbitMQ" -- README.md docs/RUNBOOKS.md` vide |
| REV-08-007 Symptôme d'un volume 16 non vérifié | Corrigé | Note l. 733 : rejeu WSL en projet isolé `hs-d16`, commandes, constat (arrêt code 1, message cité), nettoyage limité au projet isolé ; `docs/RUNBOOKS.md:174` reformulé d'après ce message ; contrôle anglais code 0 |
| REV-08-008 Index `docs/realisation/README.md` périmé | Corrigé | `docs/realisation/README.md:120` (glossaire validé le 30/11/2026), `:125` (liens vers `recette/iteration-08.md` et `revues/iteration-08-fin-revue-1.md`, cibles existantes), `:139` (statut réel, mise à jour prévue à la Task 15 Step 4) |
| REV-08-009 Parité PostgreSQL 19 / 16 | Consigné | Note, « Limites restantes », l. 739 (à reprendre au backlog) ; aucun code modifié, conforme à la décision « limite restante dans la note » |
| REV-08-010 Échec isolé de `Healthy.Shared.Infrastructure.Tests` | Écarté | Note l. 741 (à surveiller, `--logger "trx"`) ; non reproduit pendant cette contre-revue (146 verts) |
| REV-08-011 Message HTTP non traduit du tableau de bord | Consigné | Note, « Limites restantes », l. 740 (backlog 5.C, à savoir pour CT-08-004 étape 3) ; aucun code modifié |

## Points

### REV-08-012 — Le glossaire affirme « routing key » dans les `///`, alors que six `///` de Shared portent « clé de routage »

**Gravite** : Mineur
**Emplacement** :

- `docs/realisation/glossaire-traduction.md:48` (phrase ajoutée par REV-08-005 : « partout ailleurs (README, runbooks, `///`), on écrit « routing key » ») ;
- `Healthy.Shared/src/Healthy.Shared.Application/Common/IOutboxWriter.cs:14` ;
- `Healthy.Shared/tests/Healthy.Shared.Testing/Messaging/MessagingTestNames.cs:11` ;
- `Healthy.Shared/tests/Healthy.Shared.Testing/Messaging/RabbitMqTestClient.cs:32`, `:36`, `:138` ;
- `Healthy.Shared/tests/Healthy.Shared.Infrastructure.IntegrationTests/Infrastructure/OutboxTestData.cs:23`.

**Reference** : REV-08-005 (décision : « routing key » hors catalogue) ; glossaire, § 2 ; D1 (cohérence entre Markdown et code)
**Constat** :

- `git grep -n -i "clé de routage" -- "*.cs"` renvoie six lignes `///` de Shared et un commentaire `//` (`ConsumerRetryAndDlqTests.cs:172`).
- Ces lignes étaient déjà en français à `503b189` (`git grep -n -i "clé de routage" 503b189 -- "Healthy.Shared/*.cs"` : mêmes sept lignes). Elles n'ont donc pas été retraduites, alors que les `///` de Shared traduits à l'itération emploient « routing key » (`IMessagePublisher.cs:9`, `IntegrationEventConsumerBuilder.cs:19,22`, `OutboxMessage.cs:13`, etc.).
- La phrase ajoutée au glossaire est donc inexacte pour les `///`. Le même fichier de Shared mélange les deux termes : `IOutboxWriter.cs:14` (« Clé de routage ») et `IMessagePublisher.cs:9` (« routing key ») décrivent le même paramètre `routingKey`.

**Correction attendue** : remplacer « Clé de routage » ou « clé de routage » par « Routing key » ou « routing key » dans les six lignes `///` listées, sans toucher aux autres lignes. Le commentaire `//` de `ConsumerRetryAndDlqTests.cs:172` n'est pas un `///` (hors D3) : le laisser, pour que le diff `.cs` reste limité aux `///`. La phrase du glossaire reste alors exacte telle quelle.
**Verification** :

- `git grep -n -i "clé de routage" -- "*.cs"` ne renvoie que `ConsumerRetryAndDlqTests.cs:172` ;
- `git diff 503b189 -U0 -- "*.cs" ":!**/AuthenticationServiceExtensions*" ":!**/ApiDefaultsExtensions*" ":!**/ApiSwaggerDocumentationTests*"`, filtré des lignes `///`, ne renvoie que des en-têtes de diff ;
- `dotnet build Healthy.Shared/Healthy.Shared.slnx` : 0 avertissement ;
- `pwsh docs/realisation/scripts/controle-anglais.ps1` : code 0.

**Decision** : A corriger (utilisateur, 01/12/2026)
**Traitement** : « Clé de routage » remplacé par « Routing key » dans les six lignes `///` citées (`IOutboxWriter.cs:14`, `MessagingTestNames.cs:11`, `RabbitMqTestClient.cs:32`, `:36`, `:138`, `OutboxTestData.cs:23`). `git grep -n -i "clé de routage" -- "*.cs"` ne renvoie plus que le commentaire `//` de `ConsumerRetryAndDlqTests.cs:172`, laissé tel quel ; diff `.cs` limité aux `///`.

### REV-08-013 — Absence de nouvelles tentatives présentée comme « figée par » le spec, qui ne l'affirme pas et dont un commentaire dit l'inverse

**Gravite** : Mineur
**Emplacement** : `docs/FRONTEND_ARCHITECTURE.md:103` (« ni les nouvelles tentatives de chargement de Transloco ni un rechargement de la langue en échec n'ont lieu avant un rechargement de la page (comportement figé par `transloco-app.config.spec.ts`) ») ; `Healthy.Dashboard/src/app/core/i18n/transloco-app.config.spec.ts:36` (« Transloco charge la langue et son repli, avec des tentatives successives ») et `:37-45`, `:64-75` (boucles de 10 tours sans compte des requêtes)
**Reference** : REV-08-002 (décision : « la documentation suit le test ») ; D4 (affirmation revérifiée, sinon retirée ou marquée « à confirmer »)
**Constat** :

- Les deux tests figent le libellé affiché : la clé si tout échoue, l'anglais si seul `fr` échoue. Aucun n'affirme le nombre de requêtes `/i18n/fr.json` : la parenthèse « comportement figé par » couvre donc à tort la phrase sur les nouvelles tentatives.
- Le commentaire de la ligne 36 du spec, antérieur et conservé dans un fichier modifié par le traitement, affirme que Transloco charge « avec des tentatives successives ». C'est le contraire de la limite désormais documentée (`transloco-http.loader.ts:16-17`, note l. 723).

**Correction attendue** :

- Dans `Given_OnlyFrenchFailsToLoad_When_RenderingTranslatedLabel_Then_EnglishFallbackLabelShown`, compter les requêtes dont l'URL se termine par `/i18n/fr.json` sur l'ensemble des tours et affirmer qu'il y en a exactement une. Le comptage peut aussi être fait dans le test « toutes les langues échouent ».
- Si l'assertion est verte, reformuler le commentaire de la ligne 36, par exemple « Transloco charge la langue et son repli ; le chargeur absorbant l'échec, aucune nouvelle tentative n'a lieu : la boucle sert seulement à vider les requêtes en attente ».
- Si l'assertion est rouge, retirer de `FRONTEND_ARCHITECTURE.md:103`, du commentaire de `transloco-http.loader.ts` et de la note l'affirmation sur les nouvelles tentatives, et décrire le nombre de requêtes observé.

**Verification** :

- `npx ng test --watch=false --include src/app/core/i18n/transloco-app.config.spec.ts` vert avec l'assertion de comptage ;
- `FRONTEND_ARCHITECTURE.md:103`, le commentaire du chargeur et le commentaire du spec décrivent le comportement affirmé par le test ;
- `npx ng lint` vert ;
- `npx ng test --watch=false --coverage` : seuils tenus.

**Decision** : A corriger (utilisateur, 01/12/2026)
**Traitement** : Assertion ajoutée dans `Given_OnlyFrenchFailsToLoad_When_RenderingTranslatedLabel_Then_EnglishFallbackLabelShown` : une seule requête `/i18n/fr.json` (`expect(frenchRequests).toBe(1)`). Verte (2 tests verts). Commentaire du spec reformulé (aucune nouvelle tentative, la boucle vide les requêtes en attente) ; `FRONTEND_ARCHITECTURE.md:103` conservé, l'affirmation étant désormais figée par le test.

## Points verifies sans remarque

- **Conformité aux décisions** : REV-08-005 laisse le catalogue des événements inchangé (`git diff -- docs/events` vide), comme décidé. REV-08-009 et REV-08-011 sont consignés dans la note sans code, et REV-08-010 y est mentionné, comme décidé. REV-08-002 garde le correctif de REV-07-018 inchangé et consigne la perte des nouvelles tentatives (option de la revue 1).
- **REV-08-001** : le test résout `IOptionsMonitor<JwtBearerOptions>.Get(JwtBearerDefaults.AuthenticationScheme)`, vérifie le rognage de l'audience (`" healthy-api "` donne `"healthy-api"`), porte un `<summary>` français et suit le nommage `Given_When_Then`. Il correspond au code (`AuthenticationServiceExtensions.cs:77-81`).
- **REV-08-002** : le nouveau test sert `en.json` et renvoie 500 sur `fr.json` ; le test existant n'est pas affaibli (assertion ajoutée, aucune retirée). Le commentaire du chargeur et `FRONTEND_ARCHITECTURE.md:103` décrivent les deux cas observés. La phrase de la note sur la Step 6 (l. 233) est nuancée explicitement par la l. 723.
- **REV-08-006** : la première mention de la DLQ dans `README.md` est bien la ligne 350 et suit le glossaire. « publisher confirms » (`README.md:348`) est un terme technique entre parenthèses après « confirmation du courtier », hors du point.
- **REV-08-007** : la reformulation du runbook cite le message observé, indique que les données restent dans le volume et renvoie à `pg_upgrade`. La procédure (étapes 1 à 5) est inchangée et cohérente avec le constat. Le nettoyage décrit ne touche ni les conteneurs `healthy-*` ni le volume de l'utilisateur.
- **REV-08-008** : statut de l'itération 08 cohérent avec `planning/iteration-08-documentation-et-commentaires-fr.md`. Tasks 7 à 14 et Task 15 Step 1 sont cochées ; Steps 2 à 4 non cochées, en attente de la recette, de la relecture et de la clôture.
- **Glossaire** : la ligne 28 (« routing key … apparaît dans le catalogue ») reste exacte, car le catalogue emploie aussi « routing key » (`catalogue-evenements.md:122`, `:248`).
- **Script de contrôle** : `controle-anglais.exceptions.txt` porte 3 exceptions, dont `Cannot write DateTime with Kind=Unspecified`, ajoutée avant la revue 1 et déjà contrôlée par elle. Elle est limitée à `Healthy.Appointment/tests/*` et justifiée (citation Npgsql). Exécution sur tout le dépôt : code 0.
- **Diff C#** :
  - depuis `503b189`, hors `AuthenticationServiceExtensions*`, `ApiDefaultsExtensions*` et `ApiSwaggerDocumentationTests*` : aucune ligne ajoutée ou retirée hors `///` ;
  - au-dessus de `7222036` : seuls le nouveau test de REV-08-001 et ses `using` (`Microsoft.AspNetCore.Authentication.JwtBearer`, `Microsoft.Extensions.Options`) s'ajoutent aux `///`.
- **Fins de ligne et encodage** : dépôt en `core.autocrlf=true` (index LF, arbre CRLF, `git ls-files --eol`) ; les 140 fichiers modifiés sont entièrement en CRLF dans l'arbre, sans mélange (comptage scripté des CR par fichier) ; `git diff --shortstat` donne le même résultat avec et sans `--ignore-cr-at-eol` (480 insertions, 281 suppressions). Les Markdown touchés restent en UTF-8.
- **Dashboard** : `http-interceptors.ts` ne change que par le JSDoc (une ligne) ; `transloco-http.loader.ts` ne change que par son commentaire ; lint propre.
