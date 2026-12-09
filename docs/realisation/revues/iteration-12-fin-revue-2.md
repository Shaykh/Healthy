# Iteration 12 - Fin d'itération (taches 1 a 13) - Revue 2 (contre-revue)

**Base** : `ef16379` (HEAD) ; périmètre : `git diff HEAD` + fichiers non suivis (hors `docs/realisation/revues/`), soit les corrections post-revue tracées dans la section « Corrections post-revue (REV-12-001 à 005) » de `docs/realisation/implementation-notes/iteration-12.md:556` · **Relecteur** : sous-agent relecteur · **Verdict** : Conforme (2 Mineurs nouveaux, non bloquants)

> Contre-revue réalisée le 09/12/2026 sur la branche `iteration/12_professionnels`, en contexte vierge.
>
> - **Revue précédente** : `docs/realisation/revues/iteration-12-fin-revue-1.md` (REV-12-001 à 005, tous « A corriger »). La correction 3 de REV-12-001, facultative (hachage du chemin dans la clé Redis d'idempotence), a été retenue par l'orchestrateur et elle est vérifiée ici.
> - **Références** : `CLAUDE.md` ; plan `planning/iteration-12-professionnels-et-etablissements.md` ; `docs/api-reference/openapi.yaml` ; `docs/events/catalogue-evenements.md` § 4 (« Plateforme (itération 12) ») ; `docs/cadrage/HEALTHY-Securite.md` (POL-141).
> - **Numérotation** : les nouveaux points commencent à `REV-12-006`.

## Synthese

**Les cinq points de la revue 1 sont corrigés.** Pour chacun, la preuve est dans le code et un test le fige. Les contrôles de non-régression demandés sont faits :

- **`IdempotencyFilter`** : seul le format de clé change. Le chemin et la requête sont remplacés par leur empreinte SHA-256 (`IdempotencyFilter.cs:59`, `:147-148`). Le reste est inchangé : contrôle de l'en-tête, empreinte du corps, réservation, rejeu, libération sur 5xx ou exception. Les 116 tests existants de `Healthy.Shared.Web.Tests` restent verts, sans modification d'assertion. Seule la signature de l'aide `StartAsync` change, par un paramètre facultatif.
- **Changement de format pendant un déploiement** : il n'a aucun effet en pratique. Avant l'itération 12, aucune action n'était annotée `[Idempotent]` : `git grep "\[Idempotent" 3edda8a -- '*.cs'` ne renvoie rien hors tests. Les six actions annotées (`DocumentsController.cs:44`, `EstablishmentsController.cs:39` et `:124`, `ActsController.cs:36`, `MembershipsController.cs:42` et `:96`) sont livrées par cette même itération, avec le nouveau format. Aucune réservation ni réponse conservée à l'ancien format ne peut donc exister en production au moment du déploiement. La conséquence aurait été la suivante : un client rejouant après la bascule, pendant la rétention de 24 h, aurait vu son opération exécutée une seconde fois. Cette remarque vaudra pour tout futur changement de format, une fois des clés en service (voir REV-12-007).
- **`establishmentRoleGuard`** : la garde est conforme à la correction attendue.
  - Elle est paramétrable, et `establishmentAdminGuard` en devient le cas particulier, avec le même export public.
  - `members` et `settings` restent réservées à l'administrateur.
  - Sans Keycloak, la garde laisse passer, comme avant.
- **`ActsComponent`, mode praticien** :
  - le mode ne s'active que pour un praticien qui n'est pas administrateur, avec Keycloak actif (`acts.component.ts:53`) ;
  - dans ce mode, le composant n'appelle pas `listMembers` (`:125`) et prend `professionalId` dans le jeton (`:87-89`) ;
  - le mode administrateur est inchangé (spec existant sans assertion modifiée, et spec `Given_AnAdmin_When_Opened_Then_MembersAreLoadedAsBefore`).
- **`PlatformEventContractTests`** : le relecteur a comparé ligne à ligne les 19 entrées du test aux tableaux du § 4 du catalogue (lignes 263 à 370). Champs propres et classifications concordent. `EstablishmentId`, que les fiches de `staff.membership-changed`, `staff.member-invited`, `staff.act-changed` et des événements de Directory listent, appartient à l'enveloppe (`IntegrationEvent.cs:22`) et est exclu à juste titre. Le relecteur a aussi rejoué la preuve du rouge de REV-12-001 (voir plus bas).

**Deux points mineurs nouveaux.** Aucun n'appelle une nouvelle contre-revue :

- en mode praticien, la création d'un acte échoue sans message quand le jeton ne porte pas `professional_id` (REV-12-006) ;
- `docs/RUNBOOKS.md` affirme qu'aucune action n'est annotée `[Idempotent]`, ce qui est faux depuis l'itération 12 (REV-12-007).

**Statut des points de la revue 1** :

| Point | Gravité | Statut | Preuve |
| --- | --- | --- | --- |
| REV-12-001 : jeton et adresse dans les journaux de la Gateway | Majeur | **Corrigé** | `Healthy.Gateway/src/Healthy.Gateway/appsettings.json:7` (`"Yarp.ReverseProxy.Forwarder": "Warning"`, `Yarp` reste à `Information`) ; test `Healthy.Gateway/tests/Healthy.Gateway.Tests/Middleware/SensitiveLoggingTests.cs:48` ; correction 3 dans `Healthy.Shared/src/Healthy.Shared.Web/Idempotency/IdempotencyFilter.cs:59` et `:147-148`, figée par `IdempotencyFilterTests.cs:314` et `:331` ; commentaires XML (`IIdempotencyStore.cs:40`) et `docs/RUNBOOKS.md:451` à jour ; limite restante consignée dans la note (« Limites restantes », jeton d'invitation). Le relecteur a rejoué le rouge : avec `Logging__LogLevel__Yarp.ReverseProxy.Forwarder=Information`, le test échoue sur `Proxying to http://…/api/v1/invitations/…SECRETTOKEN` et `…?email=a%40b.ci` ; sans cette variable, il est vert. Aucun `docker-compose*.yml` ni workflow ne surcharge `Logging__LogLevel`. |
| REV-12-002 : écran des actes réservé à l'administrateur | Majeur | **Corrigé** | `Healthy.Web/projects/shared/establishment/establishment-role.guard.ts` (garde, `hasEstablishmentRole`, `ESTABLISHMENT_PRACTITIONER_ROLE`) ; `establishment-admin.guard.ts` (cas particulier) ; `pro-portal/src/app/app.routes.ts:43-44` ; `acts.component.ts:53`, `:87-89`, `:125` ; lien « Actes » au praticien dans `establishment.component.html:66-74`. Specs : `establishment-role.guard.spec.ts`, `acts.component.spec.ts` (bloc « mode praticien »), `app.routes.spec.ts`, `establishment.component.spec.ts`. Écart consigné dans la note : aucun écran de modification d'acte, donc l'exigence « ses seuls actes en modification » est sans objet, ce que vérifie un spec. CT-12-011 et la ligne US-011 c2 de la matrice sont à jour. |
| REV-12-003 : conformité des événements non figée | Majeur | **Corrigé** | `Healthy.Shared/tests/Healthy.Shared.ArchitectureTests/PlatformEventContractTests.cs` couvre les 19 événements : ensemble exact des propriétés propres, classification, charge utile `EstablishmentSettingsPayload`, et égalité avec le contenu des espaces de noms. Routing keys de Directory : `EstablishmentCommandTests.cs:105`, `:166-171` (`Name`, `EstablishmentId`, `RejectedAt`), `:183` et `SiteSettingsAndReferentialCommandTests.cs:109`. Les 19 routing keys sont vérifiées au moins une fois dans les tests d'application des producteurs (recherche du relecteur), par exemple `ProfessionalCommandTests.cs:280` et `:298`, `VerificationDocumentAddedEventHandlerTests.cs:17`. CT-12-023 est à jour. |
| REV-12-004 : règle 5.A.3 aveugle à Directory et Compliance | Majeur | **Corrigé** | `Healthy.Shared/tests/Healthy.Shared.Testing/Architecture/ServiceAssemblies.cs:35-36` ; commentaires corrigés (`ServiceAssemblies.cs:25` et `:54`, `LayerRules.cs:59`) ; test renommé `…KeepsEight` (`ArchitectureRulesTests.cs:147`), avec 8 attendus et la présence des deux préfixes (assertion renforcée, justification dans la note) ; écarts 6 (Task 5) et 10 (Task 6) marqués corrigés. Les tests d'architecture de Shared, Staff, Directory et Compliance sont verts. |
| REV-12-005 : documentation et trace | Mineur | **Corrigé** | `grep -n "P1D"` dans la note : seule occurrence à la ligne 590, qui trace la correction elle-même. Commentaire XML corrigé (`EstablishmentSettingsChangedIntegrationEvent.cs:16`), conforme à la fiche du catalogue. Cahier : `grep -c "\| À jouer \|"` donne 1 (CT-12-024, manuel pur). Les cas automatisés sont « OK » avec leur référence, les cas mixtes « Volet auto vert, manuel à jouer ». Cahier, note et matrice sont cohérents. |

**Validations rejouées par le relecteur** (Windows, sans Docker, 09/12/2026) :

| Commande | Résultat |
| --- | --- |
| `dotnet build healthy.slnx` | 0 avertissement, 0 erreur |
| `dotnet test Healthy.Shared/Healthy.Shared.slnx --filter "Category!=Integration"` | Domain 60, Application 61, ArchitectureTests 107 (67 avant la correction, +40 avec `PlatformEventContractTests`), Web 118 (+2), Infrastructure 479 : **825 verts** |
| `dotnet test Healthy.Gateway/Healthy.Gateway.slnx --filter "Category!=Integration"` | **57 verts** (+1, `SensitiveLoggingTests`) |
| `dotnet test Healthy.Staff/Healthy.Staff.slnx --filter "Category!=Integration"` | 85 + 148 + 65 + 15 + 55 : **368 verts** |
| `dotnet test Healthy.Directory/Healthy.Directory.slnx --filter "Category!=Integration"` | 71 + 38 + 26 + 3 + 14 : **152 verts** |
| `dotnet test Healthy.Compliance/Healthy.Compliance.slnx --filter "Category!=Integration"` | 39 + 30 + 14 + 11 + 6 : **100 verts** |
| Preuve du rouge de `SensitiveLoggingTests` (variable d'environnement qui remet le transfert à `Information`, sans toucher aux fichiers) | rouge, avec les deux messages YARP attendus ; vert sans la variable |
| `npx ng test shared --watch=false` (et `--coverage`) | 27 fichiers, **207 verts** (+5) ; seuils respectés |
| `npx ng test pro-portal --watch=false` (et `--coverage`) | 13 fichiers, **124 verts** (+9) ; seuils respectés |
| `npx ng lint` | « All files pass linting » pour tous les projets |

Tests web lancés seuls, sans tests .NET en parallèle. Passes d'intégration (WSL) non rejouées (consigne) ; aucune correction ne touche un test d'intégration. `RedisIdempotencyStoreTests.cs:30` construit ses propres clés (`idem:test:<guid>`) et ne dépend pas du format.

## Points

### REV-12-006 — Mode praticien : la création d'un acte échoue sans message si le jeton ne porte pas `professional_id`

**Gravite** : Mineur
**Emplacement** :

- `Healthy.Web/projects/pro-portal/src/app/features/establishment/acts/acts.component.ts:87-93` : `professionalId` reçoit `''`, le formulaire est invalide, puis `return` ;
- `acts.component.html:33-46` : le seul message lié à `professionalId` (`acts.errors.required`) est dans le champ masqué en mode praticien ;
- `acts.component.spec.ts:184` (`Given_APractitionerWithoutProfessionalIdInTheToken_When_ActCreated_Then_NothingIsSent`) : vérifie l'absence d'appel, pas l'information de l'utilisateur.

**Reference** : REV-12-002, correction 2 ; spécifications § 5 (erreurs traduites, CT-12-024).

**Constat** :

- Un praticien dont le jeton n'a pas encore `professional_id` clique sur « Ajouter ». C'est le cas d'un jeton non rafraîchi après la synchronisation Keycloak (D7).
- Il ne voit ni erreur, ni champ en rouge, ni bandeau : `acts__error` reste vide.
- Le cas est rare, puisqu'un `practitioner` est par construction un professionnel vérifié. Mais l'échec est silencieux.

**Correction attendue** : en mode praticien, si `auth.professionalId()` est nul, afficher un message traduit dans `acts__error` et ne pas envoyer la requête. Par exemple, une clé `acts.errors.profileMissing` en `fr` et `en`, invitant à se reconnecter ou à rafraîchir la session. Autre possibilité : désactiver le bouton « Ajouter » avec ce même message.

**Verification** :

- Compléter le spec de la ligne 184 : après soumission, `ui.el.querySelector('.acts__error')?.textContent` contient le libellé `en` de la nouvelle clé, et `createAct` n'est pas appelé.
- `npx ng test pro-portal --watch=false --coverage` vert, au-dessus des seuils.
- Parité des clés `fr`/`en`, `npx ng lint` vert.

**Decision** : A corriger. Corrigé par l'orchestrateur le 09/12/2026 (spec rouge puis verte, clé `acts.errors.noProfessionalId` en fr et en).

### REV-12-007 — `docs/RUNBOOKS.md` affirme qu'aucune action n'est annotée `[Idempotent]`

**Gravite** : Mineur
**Emplacement** : `docs/RUNBOOKS.md:454` : « Aucune action des services n'est annotée `[Idempotent]` à ce jour : le mécanisme sert les créations du MVP (itérations suivantes) ».

**Reference** : Task 13 du plan (documentation alignée sur le réalisé) ; règle 4 de « Façon de travailler » ; section « Idempotence » du runbook, modifiée par la correction de REV-12-001.

**Constat** :

- L'itération 12 annote six actions : `createEstablishment`, `addSite`, `inviteMember`, `acceptInvitation`, `createAct` et `uploadVerificationDocument`.
- La ligne voisine (451) a été mise à jour pour le nouveau format de clé, mais pas celle-ci, qui est désormais fausse.
- Le runbook ne signale pas non plus qu'un changement du format de clé, une fois des actions en service, rend invisibles les réservations et les réponses conservées sous l'ancien format. Un client qui rejoue pendant la rétention (24 h) verrait alors son opération exécutée une seconde fois. Ce n'est pas le cas de ce changement, puisque les actions et le nouveau format arrivent ensemble. Mais l'exploitant doit le savoir pour les suivants.

**Correction attendue** :

1. Remplacer la ligne 454 par la liste des six opérations annotées (itération 12).
2. Ajouter : « Tout changement du format de clé rend inopérantes les clés existantes pendant `ResponseRetentionHours` : à déployer avec une période de double lecture ou hors des heures d'usage ».

**Verification** : `grep -n "Aucune action des services" docs/RUNBOOKS.md` ne renvoie rien ; `grep -n "acceptInvitation" docs/RUNBOOKS.md` renvoie la nouvelle ligne.

**Decision** : A corriger. Corrigé par l'orchestrateur le 09/12/2026 (six actions listées, conséquence d'un futur changement de format consignée).

## Points verifies sans remarque

- **Non-régression de `IdempotencyFilter`** :
  - le seul changement de comportement est le format de la clé (`IdempotencyFilter.cs:59`) ;
  - deux requêtes qui ne diffèrent que par la chaîne de requête donnent toujours deux clés distinctes (`IdempotencyFilterTests.cs:314`), et la clé est stable pour un même chemin (`:331`) ;
  - les journaux d'avertissement du filtre (`Could not store…`, `Could not release…`) écrivent la clé, désormais hachée, ce qui ferme aussi cette copie du jeton ;
  - le format est documenté au même endroit dans le commentaire XML, `IIdempotencyStore` et le runbook.
- **Gateway** : le relèvement porte sur la seule catégorie `Yarp.ReverseProxy.Forwarder`, et le reste de `Yarp` garde le niveau `Information`. Aucun autre fichier `appsettings.*.json` n'existe pour la Gateway. Le test passe par la vraie configuration de l'hôte (`WebApplicationFactory<Program>`) et un vrai relais Kestrel. Il échoue donc si quelqu'un remet la catégorie au niveau `Information`.
- **Gardes web** :
  - `establishmentRoleGuard` renvoie vers `/establishment` un rôle absent ou un autre établissement, et laisse passer sans Keycloak (spec dédié) ;
  - `establishmentAdminGuard` garde son nom et son export : aucun appelant à modifier ;
  - un praticien qui est aussi administrateur est en mode complet (`practitionerOnly` faux).
- **Liste des actes en mode praticien** : elle montre tous les actes de l'établissement, ce qui est conforme au contrat de `listActs` (`x-abac: active-establishment`, sans filtre). Aucune commande de modification n'existe.
- **`PlatformEventContractTests`** :
  - les fiches sont recopiées dans le test, comme la revue 1 le permettait, plutôt que lues dans le Markdown. Le commentaire XML impose de corriger la fiche d'abord ;
  - le test d'appartenance aux espaces de noms détecte un 20e événement ajouté sans fiche ;
  - les types des champs (`Guid?`, `DateTime?`) ne sont pas vérifiés : ce n'était pas demandé, et les classes concordent aujourd'hui avec le catalogue.
- **Tests existants** :
  - aucun test supprimé ;
  - deux modifications, toutes deux justifiées dans la note : `…KeepsSix` devenu `…KeepsEight` avec une assertion renforcée, et le spec d'`ActsComponent` qui fournit un `AuthService` sans Keycloak, sans assertion changée ;
  - dans les tests de Directory, des assertions sont ajoutées, aucune n'est retirée. La ligne d'origine de `rejectEstablishment` est découpée sans perte (`Reason` toujours vérifié).
- **Langue et conventions** : commentaires XML et notes en français, noms de tests `Given_When_Then`, messages de journal en anglais. Aucun fichier généré (clients d'API) n'est modifié.
- **Trace** : la section « Corrections post-revue » de la note décrit chaque correction, ses tests, la preuve du rouge et ses écarts. La limite restante sur le jeton d'invitation est mise à jour : corps du message, outbox, composants placés devant la Gateway.
