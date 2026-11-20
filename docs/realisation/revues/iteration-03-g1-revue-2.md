# Iteration 03 - Groupe 1 (taches 1 a 3) - Revue 2

**Base** : `302d7b1` (diff `git diff 302d7b1` et fichiers non suivis ; rien n'est commité depuis la base) · **Relecteur** : sous-agent relecteur · **Verdict** : Corrections requises (mineures uniquement)

> Contre-revue réalisée le 20/11/2026 sur la branche `iteration/03_autorisation_tests_api`. Elle vérifie les points REV-03-001 à REV-03-006 de la [revue 1](iteration-03-g1-revue-1.md), y compris l'arbitrage de l'orchestrateur et les décisions de l'utilisateur, puis cherche les incohérences introduites par les corrections. Les nouveaux constats sont numérotés à partir de REV-03-007.

## Synthese

Les six points du tour 1 sont traités. Les corrections ne portent que sur des documents ; aucun fichier `src/` ni aucun test n'a changé (`git status --short` : mêmes fichiers que le tour 1, plus la revue 1). Les tests d'intégration n'ont donc pas été relancés.

| Point du tour 1 | Statut | Preuve |
| --- | --- | --- |
| REV-03-001 (Majeur) — tests du mode Development neutralisés par la Task 5 | **Corrigé** (consigné ; code à la Task 5, comme prévu par l'arbitrage) | Plan `planning/iteration-03-autorisation-et-tests-api.md:131` (`protected virtual bool UseTestAuthentication => true`, fabrique Billing à `false` pour `AuthorizationModeTests`) ; note `iteration-03.md:132` (décision, vérifications après la Task 5, test témoin à consigner) |
| REV-03-002 (Mineur) — format de `Authentication:Development:Roles` et colonne « Anonyme » | **Corrigé**, avec une réserve sur le test prévu (voir REV-03-009) | `SECURITE.md:72` (colonne « Anonyme » hors Development) et `:96` (virgules, espaces ignorés, `admin` si absente ou vide, variable `Authentication__Development__Roles`) ; plan `:166` (Task 4, Step 2) |
| REV-03-003 (Mineur) — Gateway et Swagger | **Corrigé**, avec une précision restante (voir REV-03-010) | `SECURITE.md:41` (§ 2), `:74` (§ 3), `:80-85` (§ 4) ; conforme à `ApiDefaultsExtensions.cs:67-79` (Swagger avant `UseAuthentication`) et à `Gateway/Program.cs:33-45` |
| REV-03-004 (Mineur) — statuts du cahier et nom du test Notifications | **Corrigé** | Cahier `recette/iteration-03.md:5`, `:35`, `:41` ; matrice `matrice-tracabilite.md` (ligne 3.2 : `NotificationsAuthorizationTests`) |
| REV-03-005 (Mineur) — dépendances dans `planning/README.md` | **Corrigé** dans le tableau, mais le diagramme et la note de parallélisation sont restés incohérents (voir REV-03-008) | `planning/README.md:55` (« 00, 01, 02 ») |
| REV-03-006 (Mineur) — job `integration` rouge si poussé avant la Task 4 | **Correctement consigné, décision de l'utilisateur attendue** | Note `iteration-03.md:121` et `:141` (recommandation : commit local, pas de push avant la Task 4, jamais de `Skip`). La vérification du tour 1 (« la note contient la décision ») reste à satisfaire au point d'arrêt 1 |

Les décisions de l'utilisateur (matrice validée telle quelle ; `/health` du Gateway corrigé à la Task 4) sont bien reportées : `SECURITE.md:7`, `:81`, `:87` ; plan `:126` (Task 2, Step 2 cochée) et `:169` (Task 4, Step 5) ; note `:123-126` (avec l'écart au périmètre explicité).

Nouveaux points, tous mineurs : statuts « matrice à valider » restés en l'état après la validation (REV-03-007) ; diagramme de `planning/README.md` contraire aux nouvelles dépendances (REV-03-008) ; test du format des rôles non inscrit dans la Task 4, Step 4 (REV-03-009) ; Swagger du Gateway sans mention de l'environnement (REV-03-010).

**Conditions de passage du point d'arrêt 1** : corriger REV-03-007 à REV-03-010 (ou les écarter avec justification) et obtenir la décision de l'utilisateur sur REV-03-006.

## Points

### REV-03-007 — Statuts « matrice à valider » non mis à jour après la validation

**Gravite** : Mineur
**Emplacement** :

- `docs/realisation/README.md:80` (« point d'arrêt 1 : matrice de `docs/SECURITE.md` à valider ») ;
- `docs/realisation/implementation-notes/iteration-03.md:65` (« **Step 2, validation de la matrice par l'utilisateur, non coché : c'est le point d'arrêt 1** ») et `:68` (cahier « état « à exécuter » »).

**Reference** : CLAUDE.md, façon de travailler (règle 4) ; décision de l'utilisateur du 20/11/2026 (matrice validée), reportée dans `SECURITE.md:7`, le plan `:126` et la note `:125`.
**Constat** : la matrice est validée et le Step 2 est coché dans le plan, mais deux documents disent encore le contraire. La note se contredit elle-même : `:65` (« non coché ») contre `:125` (« Task 2, Step 2 cochée »). La mention `:68` (« état à exécuter ») ne correspond plus au cahier (CT-03-001 vert, CT-03-007 rouge attendu).
**Correction attendue** :

- `docs/realisation/README.md:80` : remplacer par « tâches 1 à 3 réalisées, matrice validée le 20/11/2026 ; point d'arrêt 1 : décision REV-03-006 et revue en cours » (ou formulation équivalente) ;
- note `:65` : « Step 2 : matrice validée le 20/11/2026 (voir « Décisions de l'utilisateur ») » ; `:68` : préciser « état initial à exécuter ; voir le cahier pour l'état courant » ou supprimer la parenthèse.

**Verification** : `grep -n "à valider\|non coché" docs/realisation/README.md docs/realisation/implementation-notes/iteration-03.md` ne renvoie plus aucune ligne relative à la matrice (la ligne `:117`, titre de section, peut rester).
**Decision** : A corriger

### REV-03-008 — `planning/README.md` : diagramme et parallélisation contraires aux nouvelles dépendances

**Gravite** : Mineur
**Emplacement** : `planning/README.md:65` (`I00 --> I03[03 Autorisation]`) et `:77` (« 03 et 04 peuvent se dérouler en parallèle de 01-02 ») ; note `iteration-03.md:140` (« Le diagramme mermaid n'a pas été modifié »).
**Reference** : REV-03-005 ; révision du plan du 20/11/2026 (`planning/iteration-03-autorisation-et-tests-api.md:229`, « Itérations 01 et 02 closes ») ; tableau `planning/README.md:55` (« 00, 01, 02 »).
**Constat** : le tableau annonce désormais que 03 dépend de 00, 01 et 02, mais le diagramme ne montre que `00 → 03` et le texte affirme que 03 peut se dérouler en parallèle de 01-02. La note constate que le diagramme n'est pas modifié sans justifier ce choix. Le pilotage contient donc deux affirmations contradictoires.
**Correction attendue** : dans `planning/README.md`, remplacer `I00 --> I03[03 Autorisation]` par `I02 --> I03[03 Autorisation]` (00 reste atteint par transitivité) et réécrire la puce `:77` en « 04 peut se dérouler en parallèle de 01-02 ; 03 dépend de 02 depuis la révision du 20/11/2026 ». Mettre à jour la note `:140` en conséquence. À défaut, justifier dans la note pourquoi le diagramme garde la dépendance historique.
**Verification** : `grep -n "I03\|parallèle de 01-02" planning/README.md` montre `I02 --> I03` et aucune puce annonçant 03 parallèle à 01-02.
**Decision** : A corriger

### REV-03-009 — Le test unitaire du format de `Authentication:Development:Roles` n'est pas inscrit au plan

**Gravite** : Mineur
**Emplacement** : `planning/iteration-03-autorisation-et-tests-api.md:166` (Task 4, Step 2 : format, sans test) et `:168` (Task 4, Step 4 : « un test par rôle configuré (autorisé / refusé) ») ; note `iteration-03.md:133` (« Un test unitaire du format (un rôle, puis plusieurs) est prévu à la Task 4, Step 2 »).
**Reference** : REV-03-002, vérification (« un test unitaire couvre le format retenu, avec un rôle puis plusieurs rôles ») ; plan, Task 4.
**Constat** : la note annonce un test du format à la Task 4, Step 2, mais ce Step ne prévoit aucun test, et le Step 4 (où sont listés les tests unitaires) ne couvre que l'autorisation par rôle. Les cas propres au format (plusieurs rôles, espaces, valeur vide → `admin`) risquent de ne pas être testés.
**Correction attendue** : compléter la Task 4, Step 4 du plan : « tests du format de `Authentication:Development:Roles` : un rôle, plusieurs rôles séparés par des virgules avec espaces, clé absente et clé vide → `admin` ». Corriger la note `:133` pour renvoyer au Step 4.
**Verification** : `grep -n "plusieurs rôles\|clé vide" planning/iteration-03-autorisation-et-tests-api.md` renvoie la ligne du Step 4 ; à la Task 4, ces tests existent dans `Healthy.Shared.Infrastructure.Tests/Authentication/`.
**Decision** : A corriger

### REV-03-010 — `SECURITE.md` § 4 : environnement de Swagger du Gateway non précisé

**Gravite** : Mineur
**Emplacement** : `docs/SECURITE.md:83` ; code `Healthy.Gateway/src/Healthy.Gateway/Program.cs:37-38` (`UseGatewaySwaggerUI` seulement si `IsDevelopment()`) et `:42` (`MapGatewaySwaggerEndpoints` sans condition, donc `GET /swagger/docs/{clusterId}.json` dans tous les environnements).
**Reference** : REV-03-003 (exactitude du § 4 par rapport au code) ; plan, Task 2, Step 1.
**Constat** : la ligne regroupe Swagger UI et `/swagger/docs/{clusterId}.json` du Gateway sans environnement. Or Swagger UI n'existe qu'en Development, alors que `/swagger/docs/{clusterId}.json` est exposé dans tous les environnements, y compris en production derrière la politique de repli. Par ailleurs, le « 401 si anonyme » n'est vrai qu'avec Keycloak : en Development sans `Authority`, le schéma `Development` (D2) authentifie toute requête (ce que `:72` dit pour la matrice, mais pas pour ce tableau).
**Correction attendue** : scinder la ligne `:83` en deux :

- « Swagger UI | Gateway (Development uniquement) | Soumis à la politique de repli » ;
- « `GET /swagger/docs/{clusterId}.json` | Gateway (tous environnements) | Soumis à la politique de repli : 401 si anonyme avec Keycloak, sans RBAC ».

Ajouter sous le tableau que, en mode Development (§ 5), toute requête est authentifiée.
**Verification** : relire `SECURITE.md` § 4 et le comparer avec `Gateway/Program.cs:37-42`.
**Decision** : A corriger

## Points verifies sans remarque

- **Périmètre** : `git status --short` identique au tour 1, plus `docs/realisation/revues/iteration-03-g1-revue-1.md`. Aucun fichier `src/` ni `tests/` modifié depuis le tour 1, comme annoncé.
- **REV-03-001** : la décision du plan (`:131`) et celle de la note (`:132`) sont identiques à l'arbitrage. Le Step 2 de la Task 5 (`:133`) fait dériver les trois fabriques de `ApiFactoryBase` sans contredire l'option `false` pour `AuthorizationModeTests`. Le test actuel (`AuthorizationModeTests.cs:49`) n'utilise aucun en-tête `X-Test-Roles` (`grep` vide).
- **REV-03-002** : le format retenu est identique dans `SECURITE.md:96`, le plan `:166` et la note `:133`. CT-03-007 (`receptionist`, valeur simple) reste compatible.
- **REV-03-003** : la description est exacte par rapport au code :
  - Swagger des API placé avant `UseAuthentication` et seulement en Development (`ApiDefaultsExtensions.cs:67-76`) ;
  - `/health` des API anonyme (`:79`), celui du Gateway sans `AllowAnonymous` (`Gateway/Program.cs:45`) ;
  - `UseGatewaySwaggerUI` après `UseAuthorization` (`Gateway/Program.cs:34-38`), `MapReverseProxy()` sans metadata d'autorisation (`:40`) ;
  - politique de repli enregistrée seulement dans la branche Keycloak (`AuthenticationServiceExtensions.cs:89`), ce que la note (`:77`) et `SECURITE.md` (cible D1) distinguent bien.
- **REV-03-004** : cahier et matrice de traçabilité cohérents entre eux et avec la note (`:94-115`).
- **Décision `/health` du Gateway** : l'écart au périmètre (« pas d'autorisation à la Gateway ») est consigné explicitement (note `:126`) et le Step 5 de la Task 4 prévoit un test avec `Authority` renseignée (plan `:169`).
- **Task 4, Step 2 et Step 5 ; Task 5, Step 1** (compléments de l'orchestrateur) : cohérents avec D2, D3, D4, D7 et `SECURITE.md` § 5.
- **Matrice de `SECURITE.md`** : inchangée depuis le tour 1 (validée telle quelle) ; seules les sections § 2 à § 5 ont été complétées.
- **Langue et fins de ligne** : documents en français ; `SECURITE.md`, note, cahier et `planning/README.md` en UTF-8 et CRLF, comme au tour 1.

## Arbitrage de l'orchestrateur (20/11/2026)

- **REV-03-007 à REV-03-010** : corrigés directement par l'orchestrateur, sur décision de l'utilisateur (pas de troisième tour, conformément à la limite de deux tours). Détail dans la note, section « Traitement de la revue 2 (groupe 1) ».
- **REV-03-006** : décision de l'utilisateur : commit local du groupe 1, pas de push avant que la Task 4 rende CT-03-007 vert ; jamais de `Skip`.
