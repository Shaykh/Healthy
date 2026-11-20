# Iteration 02 - Idempotence des consommateurs (taches 1 a 10) - Revue 1

**Base** : `develop` (diff `git diff develop...HEAD`, commits `3847e10`, `d8ef7ee`, `134abcb`, `6710171`) · **Relecteur** : sous-agent relecteur · **Verdict** : Corrections requises

> Revue réalisée le 20/11/2026 sur la branche `iteration/02_idempotence_consumers` (HEAD `6710171`). L'arbre de travail est propre (`git status --short` vide, avant et après les validations). Les constats sont numérotés à partir de REV-02-001.

## Synthese

Les défauts 2.1 à 2.5 et la dette 7.2 à 7.4 sont traités dans le code, et le plan est suivi tâche par tâche. Points confirmés dans le code :

- **Store asynchrone (D2 à D4)** : `TryClaimAsync` en une seule instruction `INSERT … ON CONFLICT … WHERE "ExpiresAtUtc" < now()` (atomique, horloge de la base) ; `MarkProcessedAsync` en upsert ; `RemoveClaimAsync` en `ExecuteDeleteAsync` ; plus aucun appel synchrone ni recherche de texte.
- **Store durable par défaut (D7)** : exception au démarrage sans `IProcessedMessageStoreDbContext` ; les trois services l'enregistrent avant `AddIntegrationEventConsumer`.
- **Échec définitif (D5)** : `PermanentIntegrationEventException` pour `Validation` seulement, DLQ directe, claim libéré.
- **Doublons (D8, D9)** : `Duplicate` seul succès ; `23505` traduit par `UniqueViolationTranslation` et reconnu par nom d'index.
- **Index d'unicité métier** dans les trois services, avec migrations, Designer et snapshot cohérents.
- **Tests** : 3 projets d'intégration, présents dans leur `.slnx` et dans le job `integration` de `ci.yml`.

L'itération n'est pas clôturable en l'état. Un point **bloquant** et deux points **majeurs** restent ouverts :

1. **REV-02-001 (Bloquant)** : un claim « en cours » abandonné par un crash fait **acquitter sans traitement** la redélivrance du même message pendant 5 min. L'effet métier est alors perdu (aucune facture, aucun dossier, aucune notification). Le défaut existait avant l'itération (TTL de 24 h). Mais D4 et le runbook affirment désormais l'inverse (« un claim abandonné redevient réclamable »), et aucun test ne couvre ce cas.
2. **REV-02-002 (Majeur)** : CT-02-006 ne prouve plus le store durable. Depuis les clés métier, le test passerait aussi avec le store en mémoire.
3. **REV-02-003 (Majeur)** : le correctif d'autorisation, hors périmètre, est fusionné dans le commit de l'itération alors que la note annonce un commit séparé. Il rend toutes les politiques permissives dès que `Authentication:Authority` est absent, sans garde d'environnement.

Cinq points mineurs (REV-02-004 à REV-02-008) complètent la revue : suppression logique Billing, contrainte API MedicalRecords non documentée, horloges mêlées dans le store, langue des commentaires XML, statuts et documents périmés.

**Steps non cochés, à juste titre** : Task 10 Step 2 (CT-02-007 manuel) n'est pas coché, ce qui est justifié et consigné (`iteration-02.md:329`). En revanche, Task 10 Step 1b est coché dans le plan alors que la validation par l'utilisateur est en attente (voir REV-02-008).

**Conditions de clôture** :

- corriger REV-02-001 à REV-02-003 ;
- traiter ou écarter, avec justification écrite, REV-02-004 à REV-02-008 ;
- relancer la suite d'intégration sous WSL ;
- jouer CT-02-007 ;
- obtenir une CI verte.

### Validations exécutées par le relecteur (20/11/2026)

| Commande | Résultat |
| --- | --- |
| `git status --short` (début et fin de revue) | Vide : arbre propre |
| `dotnet build` des solutions Shared, Billing, MedicalRecords, Notification, Gateway | OK : **0 avertissement, 0 erreur** pour chacune |
| `dotnet test <slnx> --no-build --filter "Category!=Integration"` | **0 échec** : Shared **179** (51 Domain / 28 Application / 12 Web / **88** Infrastructure) ; Billing **99** (8/17/61/13) ; MedicalRecords **81** (4/39/17/21) ; Notification **47** (4/2/34/7) ; Gateway 11. Billing, MedicalRecords et Notification sont conformes à la note ; Shared compte **3 tests de plus** que la note (176), à cause de `AuthenticationServiceExtensionsTests` (REV-02-008) |
| Tests d'intégration (`Category=Integration`) | **Non exécutés** par le relecteur : Docker n'est pas disponible côté Windows (consigne de l'appelant). Les 52 tests verts annoncés par la note (`iteration-02.md:314`) ne sont pas vérifiés |
| `git grep -nE "SaveChanges\(\)\|\.(TryClaim\|MarkProcessed\|RemoveClaim)\(" -- "Healthy.Shared/src/Healthy.Shared.Infrastructure/Messaging/*"` | Vide (critère d'acceptation atteint) |
| `git grep -n ProcessedMessageStoreInMemory -- "*/src/*"` | 3 fichiers, tous dans `Healthy.Shared/…/Messaging/` (critère atteint) |
| `git grep -n '"healthy.exchange"' -- "*/tests/*IntegrationTests/*"` | Vide |
| `git grep -n IntegrationTests -- "*.slnx"` et `ci.yml` | Les 3 nouveaux projets sont dans leur `.slnx` et ont chacun une étape dans le job `integration` (`.trx` distinct) |
| `git ls-files --eol` sur les 124 fichiers du diff | Index en LF partout (118 en CRLF dans l'arbre de travail, 6 en LF) ; aucun fichier mixte |

## Points

### REV-02-001 — Un claim abandonné fait acquitter la redélivrance sans traitement : effet métier perdu après un crash

**Gravite** : Bloquant
**Emplacement** : `Healthy.Shared/src/Healthy.Shared.Infrastructure/Messaging/RabbitMQIntegrationEventConsumerHost.cs:218-224` (claim refusé, donc ack), `:293-298` (`RemoveClaimAsync` hors `try`) ; `Healthy.Shared/src/Healthy.Shared.Infrastructure/Messaging/ProcessedMessageStoreEfCore.cs:52-58` ; `docs/RUNBOOKS.md:73`
**Reference** : objectif du plan (« un échec métier n'est jamais acquitté silencieusement ») ; D4 (« un claim abandonné redevient vite réclamable ») ; risque « Claim de 5 min » du plan ; catalogue §3.3 et §5 (« sans doublon d'effet »)
**Constat** :

- **Pas de distinction entre « en cours » et « traité »** : la table ne porte que `MessageId`, `ProcessedAtUtc` et `ExpiresAtUtc`. `TryClaimAsync` renvoie `false` dans les deux cas, et l'hôte acquitte alors **sans traitement** (`:218-224`).
- **Scénario de perte (une instance)** :
  1. Billing réserve le message M de `appointment.completed` à t0 (claim jusqu'à t0 + 5 min).
  2. Le processus est tué pendant `CreateInvoiceCommand`, avant le commit.
  3. Le courtier remet M en file à la fermeture de la connexion.
  4. Le service redémarre en moins de 5 min et reçoit M : `ON CONFLICT … WHERE "ExpiresAtUtc" < now()` n'affecte aucune ligne, donc `false`, donc `BasicAckAsync`.

  Aucune facture n'est créée, et le message a disparu. Avec deux instances, c'est pire : la redélivrance arrive **immédiatement** sur l'autre instance.
- **Pourquoi D4 ne joue pas** : D4 rend le claim réclamable après 5 min, mais la seule copie du message a déjà été acquittée entre-temps. La justification de D4 et le runbook (`RUNBOOKS.md:73`, « Un claim abandonné (instance tuée) redevient réclamable après ce délai ») décrivent donc un comportement qui ne se produit pas.
- **Variante sans crash** : un gestionnaire échoue parce que la base est indisponible. `RemoveClaimAsync` (`:296-297`) échoue alors lui aussi. L'exception sort de `OnMessageReceivedAsync` sans copie en retry ni `nack` : le message reste non acquitté sur le canal, et le claim reste actif. Si le canal est rouvert dans les 5 min, c'est le même scénario de perte.
- **Origine** : le défaut existait déjà (TTL de 24 h, donc pire). L'itération le réduit sans le corriger, alors que son objectif et D4 le couvrent explicitement. Aucun test ne simule un claim actif non traité.

**Correction attendue** :

1. **Distinguer l'état** : rendre `ProcessedAtUtc` nullable et ne le renseigner que dans `MarkProcessedAsync`, ou ajouter une colonne `Status`. Prévoir une migration dans les 3 services.
2. **Résultat à trois états** : `TryClaimAsync` renvoie `Claimed`, `AlreadyProcessed` ou `InProgress`.
3. **Sur `InProgress`, ne pas acquitter** : copier le message dans la file de retry du premier palier **sans** incrémenter `x-retry-count`, ou bien faire un `nack` avec requeue après un délai borné. Le message revient alors après l'expiration du claim et il est traité.
4. **Ne plus laisser fuir les exceptions du store** : entourer `RemoveClaimAsync` (`:296`, et `DeadLetterAsync`) d'un `try/catch` qui journalise puis poursuit vers le retry ou la DLQ (le claim expirera). Protéger aussi `TryClaimAsync` (`:219`) : en cas d'exception, faire un `nack` avec requeue après le délai de `RequeueDelayOnCopyFailure`.
5. Mettre à jour D4 dans la note, le catalogue (§3.3) et `RUNBOOKS.md:73`.

Si l'utilisateur choisit de reporter la correction, la consigner comme limite connue : note, catalogue §5 « Limites » et runbook, avec l'acceptation explicite de l'utilisateur. Le point passe alors à « Écarté ».

**Verification** :

- Nouveau test d'intégration Shared, `Given_ActiveUnprocessedClaim_When_MessageRedelivered_Then_NotAcknowledgedAndProcessedAfterClaimExpiry` : insérer à la main une ligne de claim non traitée qui expire dans 3 s, publier le message, puis vérifier que le gestionnaire est appelé une fois (sous 15 s) et que le message n'est pas acquitté sans traitement.
- Test unitaire du consommateur : un `RemoveClaimAsync` qui lève produit quand même la copie en retry.
- Les suites `Category!=Integration` et `Category=Integration` restent vertes.

**Decision** : A corriger

### REV-02-002 — CT-02-006 ne discrimine plus le store durable

**Gravite** : Majeur
**Emplacement** : `Healthy.Billing/tests/Healthy.Billing.IntegrationTests/Consumers/AppointmentCompletedIdempotencyTests.cs:89` ; `Healthy.MedicalRecords/tests/Healthy.MedicalRecords.IntegrationTests/Consumers/PatientCreatedIdempotencyTests.cs:63` ; `Healthy.Notification/tests/Healthy.Notification.IntegrationTests/Consumers/NotificationIdempotencyTests.cs:64`
**Reference** : plan, CT-02-006 (« Redémarrage du service entre deux livraisons → pas de doublon (store durable) ») ; critère d'acceptation « Les trois consommateurs utilisent le store durable » ; recette `iteration-02.md`, CT-02-006 (défaut 2.2)
**Constat** :

- **Ce que fait le test** : il republie le **même** corps (même `EventId`, même clé naturelle) après redémarrage, puis vérifie qu'il n'existe qu'une ligne métier.
- **Pourquoi il ne prouve plus rien** : depuis les tâches 7 à 9, le pré-contrôle par clé métier et les index uniques suffisent à garantir ce résultat. Avec `WithProcessedMessageStore<ProcessedMessageStoreInMemory>()`, la seconde livraison serait retraitée, aboutirait à `Duplicate`, et le test resterait vert.
- **Conséquence** : le rouge constaté au point d'arrêt 2 (MedicalRecords, Notification) venait de l'absence de clé métier, pas du store. Le critère « store durable » ne repose plus que sur le grep et sur les tests unitaires d'enregistrement (D7). Aucun test ne vérifie qu'une ligne `ProcessedIntegrationMessages` survit au redémarrage, ni que le gestionnaire n'est **pas** rappelé.

**Correction attendue** : rendre chacun des 3 tests discriminant, de l'une des deux façons suivantes :

- **Variante A** : après la première livraison, supprimer la ligne métier (`DELETE FROM "Invoices"`, `"MedicalRecords"` ou `"Notifications"` pour la clé concernée), redémarrer, relivrer le même `MessageId`, puis vérifier qu'il reste **0** ligne métier. Le claim durable a empêché le retraitement.
- **Variante B** : vérifier qu'une ligne `ProcessedIntegrationMessages` existe pour le `MessageId` avec `ExpiresAtUtc > now() + interval '6 days'`, et vérifier que le gestionnaire n'est pas rappelé (compteur de logs ou `ITestOutputHelper`).

Mettre à jour le XML des tests (qui décrit encore l'état d'avant correctif) et la recette.

**Verification** :

- Remplacer temporairement, dans une copie, le store par `ProcessedMessageStoreInMemory` : les 3 tests CT-02-006 échouent. Restaurer le store durable : ils passent.
- Résultat consigné dans la note.

**Decision** : A corriger

### REV-02-003 — Correctif d'autorisation hors périmètre, fusionné dans le commit de l'itération, sans garde d'environnement

**Gravite** : Majeur
**Emplacement** : `Healthy.Shared/src/Healthy.Shared.Infrastructure/Authentication/AuthenticationServiceExtensions.cs:34-45` ; `Healthy.Shared/tests/Healthy.Shared.Infrastructure.Tests/Authentication/AuthenticationServiceExtensionsTests.cs:32-46` ; commit `6710171` ; `docs/realisation/implementation-notes/iteration-02.md:343`
**Reference** : périmètre du plan (« Exclus ») ; note, écart 7 (« à committer séparément (`fix(auth): …`) ») ; `CLAUDE.md`, Façon de travailler 1 et 2 ; README:451 (« Empty authority disables JWT validation (dev-only) »)
**Constat** :

- **Commit mélangé** : le corps du commit `6710171` agrège trois messages (`feat(consumers)`, `fix(build)`, `fix(auth)`). Le correctif d'autorisation n'a donc pas été relu ni commité séparément, contrairement à la note.
- **Passage de fermé à ouvert** : avant, une `Authority` vide laissait les politiques nommées introuvables, et tout point d'accès protégé répondait 500 (refus par défaut). Désormais, les 5 politiques acceptent toute requête (`RequireAssertion(_ => true)`), **quel que soit l'environnement**.
- **Configuration par défaut concernée** : aucun `appsettings.json` de service ne définit `Authentication:Authority` (seule la Gateway le définit, vide). Un déploiement qui oublie la variable expose donc tous les points d'accès (dossiers médicaux, factures) sans authentification ni erreur au démarrage. Le README dit « dev-only », mais rien ne l'impose dans le code.
- **Test insuffisant** : le test vérifie seulement que les politiques existent. Il ne vérifie ni que le mode permissif est réservé au développement, ni qu'avec une `Authority` les politiques exigent bien les rôles.

**Correction attendue** :

1. N'enregistrer les politiques permissives que si l'environnement est `Development` ou `Testing`, ou si un indicateur explicite `Authentication:Disabled=true` est posé. Sinon, lever une `InvalidOperationException` au démarrage (« Authentication:Authority is required outside Development »).
2. Ajouter les tests correspondants :
   - `Given_NoAuthorityOutsideDevelopment_When_Registering_Then_Throws` ;
   - `Given_Authority_When_EvaluatingPolicy_Then_RoleRequired` (un utilisateur sans rôle est refusé).
3. Mettre à jour l'écart 7 de la note : le correctif est commité dans `6710171`, l'historique n'étant pas réécrit. Le correctif de la garde se fera dans un commit `fix(auth)` distinct.

**Verification** :

- `dotnet test Healthy.Shared/Healthy.Shared.slnx --filter "Category!=Integration"` : les nouveaux tests passent.
- Démarrage local en `Development` sans Keycloak : la création d'un patient par Swagger répond toujours 201.
- Démarrage en `Production` sans `Authority` : le démarrage échoue avec le message attendu.

**Decision** : A corriger

### REV-02-004 — Billing : le pré-contrôle ignore les factures supprimées logiquement, alors que l'index les compte

**Gravite** : Mineur
**Emplacement** : `Healthy.Billing/src/Healthy.Billing.Infrastructure/Persistence/Repositories/InvoiceRepository.cs:34-39` ; `Healthy.Billing/src/Healthy.Billing.Infrastructure/Persistence/Configurations/InvoiceConfiguration.cs:81` (filtre `DeletedAt == null`)
**Reference** : D6 ; note, écart 2 des tâches 7 à 10 (même cas traité pour MedicalRecords par `IgnoreQueryFilters`)
**Constat** :

- **Incohérence** : `GetByAppointmentIdAsync` applique le filtre de suppression logique, alors que `IX_Invoices_AppointmentId_Unique` porte sur toutes les lignes.
- **Scénario** : une facture liée à A est supprimée par `DELETE /api/v1/invoices/{id}`. Un `POST` avec le même `AppointmentId` passe le pré-contrôle, échoue sur `23505`, puis reçoit `409 Duplicate` (« An invoice already exists »), alors que `GET` ne montre aucune facture. Côté consommateur, le résultat reste correct (`Duplicate`, donc acquitté), mais au prix d'un aller-retour en base.
- **Écart non consigné** : MedicalRecords a fait le choix inverse et l'a consigné. Billing n'est pas mentionné.

**Correction attendue** :

- Ajouter `.IgnoreQueryFilters()` à `GetByAppointmentIdAsync`, avec un commentaire en français identique à celui de MedicalRecords, plus un test de dépôt (facture supprimée logiquement, donc trouvée).
- Ou bien consigner le choix inverse dans la note et dans le catalogue §2.3 (message 409 trompeur accepté).

**Verification** : `dotnet test Healthy.Billing/Healthy.Billing.slnx --filter "Category!=Integration"` : le nouveau test `Given_SoftDeletedInvoice_When_GettingByAppointmentId_Then_Found` passe.
**Decision** : A corriger

### REV-02-005 — MedicalRecords : l'API refuse désormais un second dossier « Registration » (409), sans que ce soit documenté

**Gravite** : Mineur
**Emplacement** : `Healthy.MedicalRecords/src/Healthy.MedicalRecords.Application/Commands/CreateMedicalRecord/CreateMedicalRecordCommandHandler.cs:46-51` ; `docs/events/catalogue-evenements.md:90` et `:101`
**Reference** : D6 (même conséquence documentée pour Billing) ; règle « le contrat fait foi » (`CLAUDE.md`, Organisation)
**Constat** :

- **Effet sur l'API** : l'index `IX_MedicalRecords_PatientId_Registration_Unique` s'applique aussi à `POST /api/v1/medical-records`. Un second dossier de type `Registration` pour un patient renvoie désormais 409 `Duplicate`.
- **Documentation absente** : pour Billing, le catalogue documente cette conséquence (`:101`, « Contrainte métier (D6) »). Pour MedicalRecords, ni la ligne 3 du §2.3 (`:90`) ni la note n'en parlent.
- **Sensibilité à la casse** : le filtre de l'index compare exactement `'Registration'`. Un `RecordType` saisi `registration` échappe à la contrainte.

**Correction attendue** :

- Ajouter au catalogue §2.3 une phrase « Contrainte métier » pour MedicalRecords : un seul dossier `Registration` par patient, y compris par l'API (409).
- Préciser dans la note si la casse de `RecordType` est normalisée par le validateur ; sinon, la normaliser ou la consigner comme limite.

**Verification** :

- `grep -n "Registration" docs/events/catalogue-evenements.md` montre la contrainte sur l'API.
- Le cas de casse est tranché dans la note (`iteration-02.md`).

**Decision** : A corriger

### REV-02-006 — Store durable : horloges applicative et base mêlées, nom de table écrit en dur

**Gravite** : Mineur
**Emplacement** : `Healthy.Shared/src/Healthy.Shared.Infrastructure/Messaging/ProcessedMessagePurgeHostedService.cs:55` ; `ProcessedMessageStoreEfCore.cs:34` (`HasBeenProcessedAsync`), `:53`, `:90`
**Reference** : D4 (« l'horloge est celle de la base », XML de `ProcessedMessageStoreEfCore`) ; itération 01 (noms de table de l'outbox lus dans le modèle EF)
**Constat** :

- **Deux horloges** : le claim et le marquage calculent l'expiration avec `now()` (horloge de PostgreSQL), mais la purge et `HasBeenProcessedAsync` comparent avec `DateTime.UtcNow` (horloge de l'application). Si l'horloge de l'application avance de plus de quelques minutes sur celle de la base, la purge supprime un claim « en cours » encore valide. Un second consommateur peut alors le reprendre : c'est la fenêtre de doublon que D4 voulait fermer (la clé métier reste le rempart).
- **Nom de table en dur** : le SQL brut écrit `"ProcessedIntegrationMessages"`, alors que l'itération 01 lit les noms de l'outbox dans le modèle EF. Un `DbContext` qui changerait le nom ou le schéma casserait le store au premier message, sans erreur au démarrage.

**Correction attendue** :

- Purger en SQL avec l'horloge de la base (`DELETE FROM … WHERE "ExpiresAtUtc" < now()`), et faire de même pour `HasBeenProcessedAsync`.
- Lire le nom de table et le schéma par `dbContext.Model.FindEntityType(typeof(ProcessedIntegrationMessage))!.GetTableName()` et `GetSchema()`, comme pour l'outbox.

**Verification** :

- Le test d'intégration de purge existant (`ProcessedMessageStoreEfCoreTests`) reste vert.
- `grep -n "DateTime.UtcNow" Healthy.Shared/src/Healthy.Shared.Infrastructure/Messaging/ProcessedMessage*.cs` est vide.

**Decision** : A corriger

### REV-02-007 — Commentaires XML nouveaux ou modifiés en anglais

**Gravite** : Mineur
**Emplacement** : `Healthy.Billing/src/Healthy.Billing.Domain/Repositories/IInvoiceRepository.cs:15` ; `Healthy.Billing/src/Healthy.Billing.Application/IntegrationEvents/AppointmentCompletedIntegrationEventHandler.cs:14` ; `Healthy.Notification/src/Healthy.Notification.Infrastructure/Persistence/NotificationDbContext.cs:10`
**Reference** : `CLAUDE.md`, Conventions, Langue (« commentaires XML (`///`) … en français pour tout code nouveau ou modifié »)
**Constat** : ces trois lignes `///` ont été ajoutées ou modifiées en anglais. Tous les autres commentaires XML nouveaux de l'itération sont en français.
**Correction attendue** : traduire les trois lignes, par exemple :

- « Renvoie la facture liée au rendez-vous, quel que soit son statut (clé métier d'idempotence, D6). » ;
- « Idempotent : si une facture existe déjà pour ce rendez-vous (quel que soit son statut), la création est ignorée. » ;
- « Implémente `IProcessedMessageStoreDbContext` pour l'idempotence durable du consommateur. »
**Verification** : `git diff develop...HEAD -U0 -- '*.cs' | grep -E '^\+\s*///' | grep -vE '[àâçéèêëîïôûùü]|<inheritdoc|<summary>|</summary>|<param|<c>|<see'` ne renvoie plus ces trois lignes ; le build reste à 0 avertissement.
**Decision** : A corriger

### REV-02-008 — Statuts, compteurs et descriptions périmés après le commit

**Gravite** : Mineur
**Emplacement** : `docs/realisation/README.md:68` ; `planning/README.md:113` ; `docs/realisation/implementation-notes/iteration-02.md:299-312` ; `planning/iteration-02-idempotence-consommateurs.md:190` ; `docs/events/catalogue-evenements.md:131` ; XML des tests d'intégration (`AppointmentCompletedIdempotencyTests.cs:41`, `:66` ; `PatientCreatedIdempotencyTests.cs:41`, `:60` ; `NotificationIdempotencyTests.cs:61`)
**Reference** : `CLAUDE.md`, Façon de travailler 4 (note tenue dans la même tâche) ; plan, Task 10 Step 1b (« Validation par l'utilisateur »)
**Constat** : plusieurs documents ne correspondent plus à l'état réel :

- **Statut de `docs/realisation/README.md`** (`:68`) : il indique encore « tâches 1 à 4 réalisées … en attente de la validation du point d'arrêt 1 ».
- **Historique de `planning/README.md`** (`:113`) : il indique « tâches 7 à 10 réalisées (non commitées …) », alors qu'elles sont commitées dans `6710171`.
- **Compteurs de la note** (`:303`, `:312`) : elle annonce Shared 176 et un total de 914. Le relecteur mesure Shared **179** et un total de **917** (+3 tests d'autorisation, REV-02-003).
- **Plan, Task 10 Step 1b** (`:190`) : cochée, alors que la note (`:325`, `:347`) indique que la validation du runbook par l'utilisateur est en attente.
- **Catalogue §3.3** (`:131`) : il cite encore `TryClaim(messageId)` et `RemoveClaim`, les noms synchrones supprimés par D2.
- **XML des tests d'intégration** : il décrit l'état d'**avant** correctif (« Aujourd'hui l'unicité ne porte que sur les brouillons », « Aujourd'hui MedicalRecords utilise le store en mémoire »), ce qui trompe le lecteur une fois les tests verts.

**Correction attendue** :

- Aligner les deux statuts sur « tâches 1 à 10 commitées ; reste revue, CT-02-007, CI ».
- Corriger le tableau de la note (Shared 179 = 51/28/12/88, total 917) en expliquant l'écart.
- Décocher Task 10 Step 1b jusqu'à la validation.
- Remplacer, dans le catalogue §3.3, `TryClaim` et `RemoveClaim` par `TryClaimAsync` et `RemoveClaimAsync`.
- Réécrire les XML de tests au présent : « vérifie que … » plutôt que « Aujourd'hui … ».

**Verification** :

- `grep -n "point d'arrêt 1 (D7" docs/realisation/README.md` est vide.
- `grep -n "non commitées" planning/README.md` est vide.
- `grep -n "TryClaim(" docs/events/catalogue-evenements.md` est vide.
- `grep -n "Aujourd'hui" Healthy.*/tests/*IntegrationTests/Consumers/*.cs` est vide.
- Le tableau de la note donne 917.

**Decision** : A corriger

## Points verifies sans remarque

- **Arbre de travail** : propre avant et après la revue. Le diff `develop...HEAD` couvre 124 fichiers (4 commits).
- **Couverture du plan** :
  - Tasks 1 à 9 réalisées, conformément aux livrables ;
  - Task 10 Step 2 (CT-02-007) non jouée, ce qui est justifié et consigné ;
  - Task 4 : factories conformes (`UseSetting` de `DefaultConnection`, `RabbitMQ`, `RabbitMQ:ExchangeName` issu de `MessagingTestNames`, `RateLimiting:Disabled`) ; migrations appliquées avant le démarrage de l'hôte ; `public partial class Program;` avec XML en français.
- **Store (D2, D3, D4)** :
  - `TryClaimAsync` atomique : une instruction, nombre de lignes affectées, `WHERE` qualifié par la table ;
  - `catch PostgresException { SqlState: UniqueViolation }` à la place de `IsDuplicateKey` ;
  - deux durées validées strictement positives ; purge enregistrée seulement avec le store EF ;
  - `MarkProcessedAsync` recrée la ligne si le claim a été purgé ;
  - store en mémoire aligné (reprise d'un claim expiré par `TryUpdate`, sans verrou).
- **D7** : détection de `IProcessedMessageStoreDbContext` dans la `IServiceCollection`, exception explicite, cas `WithIdempotency(false)` consigné (décision 9). Les trois services l'enregistrent **avant** `AddIntegrationEventConsumer` (`Billing DependencyInjection.cs:43/55`, `MedicalRecords :37/48`, `Notification :39/44`).
- **D5** :
  - `catch (PermanentIntegrationEventException)` placé avant le `catch` général ; `DeadLetterAsync` libère le claim, copie confirmée avec `x-last-error`, puis ack ;
  - test d'intégration Shared `Given_PermanentFailure_When_Consumed_Then_StraightToDlqWithoutRetryAndClaimReleased` (une seule tentative, `x-retry-count` = 0, rejeu retraité) ;
  - `IntegrationEventFailure` : seul `Validation` est définitif, tous les autres codes passent par une `InvalidOperationException`.
- **D8 et D9** :
  - `UniqueViolationTranslation` ne convertit que `23505`, et l'Application ne référence pas Npgsql ;
  - `CreateInvoiceCommandHandler` : index d'idempotence ou pré-contrôle rejoué, donc `Duplicate`, sinon `Conflict` (décision 5, consignée) ;
  - `NotificationRepository.AddAsync` : `Duplicate` sur l'index nommé, `Internal` sinon, et plus jamais `Conflict` ;
  - `ApplicationRetryBehavior` ne réessaie pas une `PostgresException` 23505 (`IsTransient` renvoie false).
- **Billing (D6)** :
  - `AppointmentCancelled` reste limité aux brouillons, et un `NotFound` signifie toujours « rien à annuler » ;
  - migration `InvoiceAppointmentIdUnique` avec un `Down` symétrique (recrée l'index des brouillons) ; Designer et snapshot cohérents ;
  - ancien nom d'index absent du code hors migrations.
- **Billing, migrations historiques** : les attributs `[DbContext]` et `[Migration]` ajoutés à `InitialCreate` et `AddAppointmentIdToInvoices` relèvent d'une décision de l'utilisateur, consignée (`iteration-02.md:123-129`). Le risque résiduel est documenté dans le runbook (insertion manuelle de l'historique).
- **MedicalRecords** :
  - index **nommé** (pas de fusion avec `IX_MedicalRecords_PatientId`), couvert par un test de configuration ;
  - deux migrations distinctes ; `IgnoreQueryFilters` justifié.
- **Notification** :
  - `SourceEventId` nullable ; index filtré `IS NOT NULL` ; les 8 gestionnaires renseignent `EventId` (8 tests `NotificationSourceEventIdTests`) ;
  - aucun gestionnaire ne crée deux notifications de même cible et de même type pour un même événement ;
  - aucun envoi externe (courriel, SMS), donc l'effet est entièrement en base.
- **Contrôle de doublons avant les migrations** : exécuté et consigné honnêtement (Billing : table absente, MedicalRecords : 0 ligne, sans portée sur les autres environnements) ; requêtes reprises dans le runbook.
- **Tests** :
  - `[Trait("Category", "Integration")]` et `[Collection]` présents sur les 6 classes d'intégration des services et sur `ProcessedMessageStoreEfCoreTests` ;
  - exchange unique, jamais `healthy.exchange` ; files fixes purgées avant et après chaque scénario ;
  - nommage Given_When_Then.
- **Tests modifiés, justifiés dans la note** (`iteration-02.md:186-197`, `:249-255`) : les assertions « ne lève pas » remplacées par « lève » traduisent le changement de comportement voulu (D5), et un test `Duplicate` est ajouté dans chaque fichier. L'`InlineData` retiré correspond à l'index supprimé. Aucun test n'est supprimé sans justification.
- **Tests écrits avec ou après le code** (règle 5) : l'écart est consigné (décision 10 de la tâche 6, « Rouge avant vert » de la tâche 9).
- **CI** : 3 étapes ajoutées au job `integration` sur le modèle de Shared, avec un `.trx` distinct et le même artefact ; aucune action ajoutée ou modifiée.
- **Correctif `NU1903`** : épinglage de `Microsoft.OpenApi` 2.7.5 commenté dans les deux `.csproj` et consigné ; build à 0 avertissement vérifié.
- **Outbox obligatoire** : aucun gestionnaire de domaine ajouté ou modifié n'injecte `IMessagePublisher`.
- **Fins de ligne et encodage** : préservés (BOM des migrations générées conservé).
