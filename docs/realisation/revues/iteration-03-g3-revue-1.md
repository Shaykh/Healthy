# Iteration 03 - Groupe 3 (taches 6 et 7) - Revue 1

**Base** : `d74be17` (diff `git diff d74be17` : 36 fichiers suivis, et fichiers non suivis ; rien n'est commité depuis la base) · **Relecteur** : sous-agent relecteur · **Verdict** : Corrections requises

> Revue réalisée le 20/11/2026 sur la branche `iteration/03_autorisation_tests_api`.
>
> - **Périmètre** : plan `planning/iteration-03-autorisation-et-tests-api.md`, Task 6 (Steps 1 à 7) et Task 7 (Steps 1, 3 et 4), décisions D1 à D9.
> - **D9 étendue** : validée par l'utilisateur ; elle fait foi.
> - **Task 7, Step 2** : CT-03-006 n'est pas joué, et c'est voulu.
> - **Contrats** : `docs/SECURITE.md`, `README.md`, `docs/RUNBOOKS.md`, `docs/PLAN_DE_TRAVAIL.md`.
> - **Numérotation** : les numéros continuent ceux du groupe 2 (dernier : REV-03-017).

## Synthese

Les tâches 6 et 7 sont réalisées. La matrice des droits est entièrement couverte, et les correctifs de production sont exacts et de portée minimale.

**Matrice des droits.** Les 49 cellules de `SECURITE.md` § 3 (7 ressources, 6 rôles et la colonne anonyme) sont toutes couvertes, chacune par deux tests (une lecture et une écriture). Les statuts attendus des 7 classes `*AuthorizationTests` correspondent exactement à la matrice (POL-003 à POL-006).

**Cycles de vie.** Ils suivent le tableau du Step 1. Les trois écarts consignés sont justifiés par le code :

- Billing n'a pas de recherche textuelle : `InvoicesController.cs:51-54` n'expose que les filtres `patientId` et `status`.
- Les mises à jour répondent 200 avec un corps : `PatientsController` renvoie `Ok(...)`. Le plan admet « 200/204 ».
- `targetId` est obligatoire pour la liste des notifications : `NotificationsController.cs:48` et `GetNotificationsQueryValidator.cs:13-15`.

**Correctifs D9.**

- Les 5 gestionnaires appellent désormais `SaveChangesAsync`. Le recensement est exact : une recherche des gestionnaires sans `SaveChangesAsync` ne renvoie plus que Notification, dont le dépôt enregistre lui-même.
- Les 3 migrations Staff portent les attributs `[DbContext]` et `[Migration]`. La procédure pour une base existante est dans le runbook.
- Le filtre de chevauchement compare désormais `Status` lui-même.
- **Bornes d'année en UTC (écart hors liste).** Le correctif est **correct et minimal** :
  - deux lignes par méthode ;
  - la référence est `request.StartTime`, en UTC, comme les colonnes `timestamptz` ;
  - il est couvert par deux tests PostgreSQL.

  Un seul détail : `GetAppointmentCountByStaffAndYearAsync` n'est appelée par aucun code de production. Sa correction reste sans risque et cohérente.

**Rouge avant correctif.** Il a été rejoué par le relecteur sur une copie jetable de `AppointmentRepository.cs` à l'état `d74be17` : `AppointmentRepositoryOverlapTests` échoue alors à **9 tests sur 9**.

- 7 échecs portent le message `could not be translated` sur `a.Status.Value`.
- 2 échecs portent le message `Cannot write DateTime with Kind=Unspecified`.

**Validations rejouées par le relecteur** (WSL, copies `~/hs-it` et `~/hs-rev` resynchronisées par `rsync -a --delete --exclude bin --exclude obj`) :

| Commande | Résultat |
| --- | --- |
| 7 projets `Healthy.*/tests/*.IntegrationTests`, `--filter "Category=Integration"` | **208 verts, 0 échec** : Billing 44, Patient 24, Staff 22, Inventory 24, MedicalRecords 27, Appointment 34, Notification 33. `CreateInvoiceConcurrencyTests` n'a pas échoué |
| `dotnet test Healthy.{Appointment,Billing,MedicalRecords,Patient,Inventory,Staff}/*.slnx --filter "Category!=Integration"` | Appointment 209, Billing 102, MedicalRecords 88, Patient 115, Inventory 88, Staff 91 : **0 échec** (identique à la note `:400`) |
| Mutation : `AppointmentRepository.cs` remis à `d74be17`, puis `AppointmentRepositoryOverlapTests` | 9 rouges sur 9 (rouge du Step 7 confirmé) |
| Mutation : `SaveChangesAsync` retiré de `UpdateInvoiceCommandHandler.cs:41`, puis `InvoicesApiTests` | **9 verts sur 9** : le défaut n'est pas détecté (REV-03-018) |

Six points :

- **un majeur** : les cycles de vie ne relisent pas la ressource après les `PUT`, alors que c'est la classe de défaut que l'itération a trouvée cinq fois (REV-03-018) ;
- **un majeur** : le tableau 5.B de `PLAN_DE_TRAVAIL.md` est cassé par un paragraphe inséré en son milieu (REV-03-019) ;
- **quatre mineurs** :
  - la nouvelle branche d'échec des gestionnaires de suppression n'est pas testée (REV-03-020) ;
  - un conteneur RabbitMQ inutile est démarré dans les 4 nouveaux projets (REV-03-021) ;
  - des statuts et des formulations sont périmés (REV-03-022) ;
  - des noms de tests sont trompeurs et une phrase du README est imprécise (REV-03-023).

## Points

### REV-03-018 — Les cycles de vie ne vérifient pas la persistance des `PUT` ni du report

**Gravite** : Majeur
**Emplacement** :

- `Healthy.Billing/tests/Healthy.Billing.IntegrationTests/Api/InvoicesApiTests.cs:52-55` ;
- `Healthy.Patient/tests/Healthy.Patient.IntegrationTests/Api/PatientsApiTests.cs:59-61` ;
- `Healthy.Staff/tests/Healthy.Staff.IntegrationTests/Api/StaffApiTests.cs:66-81` ;
- `Healthy.Inventory/tests/Healthy.Inventory.IntegrationTests/Api/ItemsApiTests.cs:62-72` ;
- `Healthy.Appointment/tests/Healthy.Appointment.IntegrationTests/Api/AppointmentsApiTests.cs:119-122` (report).

**Reference** :

- plan, Task 6, Step 1 : « cycle de vie bout en bout » ;
- critère d'acceptation « cycle de vie complet de ses endpoints sur PostgreSQL (D8) » ;
- 5.B.2 (« remplace l'usage d'EF InMemory pour les repositories ») ;
- décision de sortie du plan : les tests d'API doivent sécuriser l'itération 05.

**Constat** :

- **Ce que les tests vérifient.** Après `PUT /{id}` (Invoices, Patients, Staff, Items) et `PUT /{id}/reschedule` (Appointments), les tests n'assertent que le **corps de la réponse**. Ce corps est construit à partir de l'agrégat en mémoire.
- **Le défaut passe inaperçu.** C'est exactement le motif des 5 défauts D9 : « 200 sans enregistrer ».
- **Preuve par mutation.** Sur la copie jetable `~/hs-rev`, la ligne `await unitOfWork.SaveChangesAsync(cancellationToken);` de `UpdateInvoiceCommandHandler.cs:41` a été retirée. `InvoicesApiTests` reste alors **vert, 9 sur 9**.
- **Les bons exemples existent déjà.** MedicalRecords relit après le PUT (`MedicalRecordsApiTests.cs:60`). Patient et Inventory le font pour leur PATCH (`Given_PatchedLastActivity_…`, `Given_AdjustedQuantity_…`).
- **Portée.** Aujourd'hui, les gestionnaires concernés enregistrent bien (recensement vérifié) : aucun défaut n'est présent. Mais les tests ne protègent pas ces endpoints contre une régression lors du remplacement de MediatR (itération 05).

**Correction attendue** :

- Dans chacun des 4 cycles de vie, après le `PUT`, relire la ressource par `GET /{id}` et asserter le champ modifié :
  - Invoices : `amount` = 200 ;
  - Patients : `firstName` = "Alicia" ;
  - Staff : `firstName` = "Clara" et `department` = "Neurology" ;
  - Items : `name`.
- Dans `Given_SeededAppointment_When_Reschedule_Then_200WithNewSlot`, relire le rendez-vous et asserter `startTime`.
- Consigner l'ajout dans la note (section Task 6).

**Verification** :

- Les 5 tests modifiés sont verts sous WSL.
- Sur une copie jetable, retirer `SaveChangesAsync` de `UpdateInvoiceCommandHandler`, puis de `RescheduleAppointmentCommandHandler` : le cycle de vie Billing et le test de report deviennent rouges.

**Decision** : A corriger

### REV-03-019 — Tableau 5.B de `PLAN_DE_TRAVAIL.md` coupé par un paragraphe

**Gravite** : Majeur
**Emplacement** : `docs/PLAN_DE_TRAVAIL.md:256-258`

**Reference** :

- plan, Task 7, Step 4 (statuts 3.x, 5.B.2, 5.B.3) ;
- `CLAUDE.md` : `PLAN_DE_TRAVAIL.md` est le document de pilotage.

**Constat** :

- **Où.** Le paragraphe « **Défauts de production révélés et corrigés…** » est inséré, précédé d'une ligne vide (`:256`), entre la ligne 5.B.3 (`:255`) et la ligne 5.B.4 (`:258`).
- **Effet.** En Markdown, le tableau se termine à la ligne vide. Les lignes 5.B.4 à 5.B.8 (`:258-262`) n'ont plus d'en-tête et s'affichent comme du texte brut avec des barres verticales.
- **Conséquence.** Les statuts de cinq exigences (dont 5.B.7 et 5.B.8 de l'itération 02) ne sont plus lisibles dans la vue rendue du document de pilotage.

**Correction attendue** : déplacer le paragraphe (et sa ligne vide) **après** la dernière ligne du tableau 5.B, sans changer son contenu, en préservant les fins de ligne du fichier.

**Verification** :

- Dans le fichier, la ligne 5.B.4 suit immédiatement la ligne 5.B.3.
- Le paragraphe apparaît après la dernière ligne `| 5.B.n |`.
- L'aperçu Markdown affiche un seul tableau de 5.B.1 à la dernière ligne.

**Decision** : A corriger

### REV-03-020 — Branche « échec du dépôt avant l'enregistrement » non testée dans les gestionnaires de suppression

**Gravite** : Mineur
**Emplacement** :

- `Healthy.Billing/src/Healthy.Billing.Application/Commands/DeleteInvoice/DeleteInvoiceCommandHandler.cs:19-21` ;
- `Healthy.MedicalRecords/src/Healthy.MedicalRecords.Application/Commands/DeleteMedicalRecord/DeleteMedicalRecordCommandHandler.cs:16-18` ;
- tests : `DeleteInvoiceCommandHandlerTests.cs`, `DeleteMedicalRecordCommandHandlerTests.cs`.

**Reference** :

- `CLAUDE.md`, règle 5 (un correctif s'accompagne de tests) ;
- note `:286` et `:360` (« un échec du repository est renvoyé avant l'enregistrement »).

**Constat** :

- **Nouvelle branche sans test.** Le correctif ajoute une branche : si `DeleteAsync` échoue, le gestionnaire renvoie l'échec **sans** appeler `SaveChangesAsync`. Aucun test ne l'exerce.
- **Tests existants.** Ils couvrent le succès (avec `SaveChangesAsync` appelé une fois) et l'absence de l'entité (`DeleteAsync` jamais appelé). Ils ne couvrent pas l'échec du dépôt.
- **Comparaison.** Les gestionnaires `AdjustItemQuantity` et `UpdateLastActivityDate` avaient déjà cette branche avant le correctif. Ici, c'est un comportement nouveau, décrit dans la note.

**Correction attendue** : ajouter dans chacune des deux classes un test `Given…RepositoryDeleteFails_When…_Then…ReturnsFailureAndDoesNotSave`. Il :

- configure `DeleteAsync` pour renvoyer `Result.Failure(...)` ;
- asserte `IsFailure` et le code d'erreur ;
- vérifie `SaveChangesAsync` avec `Times.Never`.

**Verification** : `dotnet test Healthy.Billing/Healthy.Billing.slnx --filter "Category!=Integration"` et la même commande pour MedicalRecords sont verts, avec un test de plus chacun (Billing 103, MedicalRecords 89).

**Decision** : A corriger

### REV-03-021 — Conteneur RabbitMQ démarré sans usage dans les 4 nouveaux projets d'intégration

**Gravite** : Mineur
**Emplacement** : `Infrastructure/IntegrationCollection.cs:9`, dans :

- `Healthy.Patient/tests/Healthy.Patient.IntegrationTests/` ;
- `Healthy.Staff/tests/Healthy.Staff.IntegrationTests/` ;
- `Healthy.Inventory/tests/Healthy.Inventory.IntegrationTests/` ;
- `Healthy.Appointment/tests/Healthy.Appointment.IntegrationTests/`.

**Reference** :

- note, approche commune (`:230` : fabriques **sans courtier**) ;
- plan, risque « tests lents ou instables ».

**Constat** :

- **Fixture inutilisée.** La collection déclare `ICollectionFixture<RabbitMqFixture>`, et `RabbitMqFixture.InitializeAsync` démarre le conteneur (`RabbitMqFixture.cs:35`). Pourtant, aucune classe de ces 4 projets n'injecte `RabbitMqFixture` ni n'utilise `MessagingTestNames` (vérifié par recherche).
- **Origine.** C'est une copie du modèle Billing, où le courtier sert aux tests de consommateurs.
- **Coût.** Chaque projet démarre un conteneur RabbitMQ pour rien, soit quatre démarrages par passage du job `integration`.
- **Commentaire XML faux.** Il annonce « un conteneur RabbitMQ partagé par toutes les classes de test ».

**Correction attendue** :

- Retirer `ICollectionFixture<RabbitMqFixture>` des 4 collections.
- Ajuster le commentaire XML (en français) : « un conteneur PostgreSQL partagé ; API démarrées sans courtier ».

**Verification** :

- Une recherche de `RabbitMqFixture` dans `Healthy.{Patient,Staff,Inventory,Appointment}/tests` ne renvoie rien.
- Les 4 projets restent verts sous WSL (24, 22, 24, 34).
- `docker ps` pendant l'exécution n'affiche plus de conteneur `rabbitmq` lancé par Testcontainers pour ces projets.

**Decision** : A corriger

### REV-03-022 — Statuts et formulations périmés (5.B.1, décision de sortie)

**Gravite** : Mineur
**Emplacement** :

- `docs/PLAN_DE_TRAVAIL.md:253` (5.B.1) ;
- `docs/realisation/implementation-notes/iteration-03.md:450`.

**Reference** :

- plan, Task 7, Step 4 (statuts) ;
- `CLAUDE.md`, règle 4.

**Constat** :

- **5.B.1 annonce comme à venir ce qui est livré.** Il reste « 🟡 partiel (… ; application des migrations des services en itération 03) ». Or l'itération 03 applique désormais les migrations EF réelles des 7 services : `ApiFactoryBase` appelle `MigrateAsync<TDbContext>` avant chaque hôte, et `AppointmentRepositoryOverlapTests` le fait aussi. C'est d'ailleurs ce qui a révélé le défaut des migrations Staff.
- **Décision de sortie anticipée.** La condition 1 indique « Tâches 1 à 6 réalisées et revues : Fait ». La Task 6 fait l'objet de la présente revue, qui demande des corrections.

**Correction attendue** :

- **5.B.1** : mettre à jour le statut (par exemple « ✅ tests verts en local (itération 03 : migrations des 7 services appliquées par `ApiFactoryBase`), CI à constater ») ou dire précisément ce qui reste partiel.
- **Note `:450`** : écrire « Tâches 1 à 5 revues ; Task 6 en revue (groupe 3) » jusqu'à la clôture de cette revue, puis mettre l'état à jour avec la référence de la revue.

**Verification** : relecture de `PLAN_DE_TRAVAIL.md:253` et de la note `:450`. Ni l'un ni l'autre ne doit plus annoncer comme à venir une étape livrée, ni comme revue une tâche encore en revue.

**Decision** : A corriger

### REV-03-023 — Noms de tests trompeurs et phrase imprécise du README sur Swagger

**Gravite** : Mineur
**Emplacement** :

- `Healthy.Appointment/tests/Healthy.Appointment.IntegrationTests/Api/AppointmentsApiTests.cs:41`, `:112`, `:131` (`Given_SeededAppointment_…`) ;
- `Healthy.Appointment/tests/Healthy.Appointment.IntegrationTests/Infrastructure/AppointmentRepositoryOverlapTests.cs:18` (classe qui contient aussi les 2 tests de bornes d'année, `:96-127`) ;
- `README.md:281`.

**Reference** :

- `CLAUDE.md`, nommage `Given_When_Then` (le « Given » décrit l'état initial) ;
- plan, Task 7, Step 3 (section RBAC du README exacte) ;
- `docs/SECURITE.md` § 4.

**Constat** :

- **Noms d'Appointment.** Depuis le Step 7, ces tests créent le rendez-vous par `POST` (`CreateViaApiAsync`). « SeededAppointment » est donc faux. La note `:377` assume ce choix « pour la traçabilité », mais la traçabilité passe déjà par la note, qui peut citer l'ancien nom.
- **Classe `AppointmentRepositoryOverlapTests`.** Son nom ne couvre pas les tests de numérotation annuelle qu'elle contient.
- **README `:281`.** La phrase « Swagger is served by middleware and may require auth depending on host configuration » reste vague. Elle contredit `SECURITE.md` § 4 :
  - Swagger des API est anonyme, en Development uniquement ;
  - Swagger de la Gateway est soumis à la politique de repli.

**Correction attendue** :

- **Tests Appointment** : renommer en `Given_CreatedAppointment_…` et citer les anciens noms dans la note.
- **Classe de tests** : renommer en `AppointmentRepositoryPostgreSqlTests`, ou déplacer les 2 tests d'année dans une classe dédiée.
- **README `:281`** : remplacer par « Swagger UI and the OpenAPI documents of the APIs are anonymous and served in `Development` only; the Gateway Swagger is subject to the fallback policy (see docs/SECURITE.md § 4). »

**Verification** :

- Une recherche de `Given_SeededAppointment` dans `Healthy.Appointment/tests` ne renvoie rien.
- `Healthy.Appointment.IntegrationTests` reste vert (34).
- `README.md:281` reprend les deux cas de `SECURITE.md` § 4.

**Decision** : A corriger

## Points verifies sans remarque

- **Matrice des droits (critère d'acceptation).** Elle est complète et exacte, pour les 7 ressources :
  - Invoices (`InvoicesAuthorizationTests.cs:19-49`, POL-003 : admin et billing_staff accordés) ;
  - Patients, Staff, Items, Appointments (POL-004 : billing_staff et user refusés) ;
  - MedicalRecords (POL-005 : receptionist refusé) ;
  - Notifications (POL-006 : `user` refusé, 204 sur `PATCH /read`).

  Chaque ressource a deux `[Theory]` de 6 rôles et deux `[Fact]` anonymes en 401, soit 14 tests par ressource et 98 au total. Le POST Appointments asserte de nouveau 201 (`AppointmentsAuthorizationTests.cs:45-59`), conformément au Step 7.
- **Cycles de vie** (hors REV-03-018) :
  - 201 avec `Location` vérifiés ;
  - 404 en `application/problem+json` après suppression pour Invoices, Patients, Staff, Items et MedicalRecords ;
  - Appointments : lectures par `id`, `patient`, `staff` et `date-range`, `confirm` puis `complete`, `cancel` avec motif relu, `no-show` après `confirm`, 2 transitions invalides en 400 `problem+json`, chevauchement en 409 ;
  - Notifications : données insérées par le `DbContext` (D8), liste paginée, filtres, `PATCH read` relu, 404.
  - Bornes de pagination testées pour les 6 ressources paginées.
- **Correctifs D9 et D9 étendue.**
  - `IUnitOfWork` est injecté et `SaveChangesAsync` est appelé après le dépôt, comme dans les gestionnaires voisins. Les tests existants sont seulement adaptés au constructeur : aucun test supprimé ni affaibli (diff des 5 fichiers `*HandlerTests.cs`).
  - Le rouge est tracé : note `:282-284` pour le Step 6, `:359` pour le Step 7. Au Step 7, le rouge unitaire est une `MissingMethodException`, faute de constructeur. Le rouge fonctionnel est porté par les tests d'API cités à la même ligne : c'est acceptable.
- **Migrations Staff.** Les attributs `[DbContext(typeof(StaffDbContext))]` et `[Migration("<id>")]` sont posés avec des identifiants identiques aux noms de fichiers (diff des 3 fichiers). Les 22 tests Staff sont verts sur base neuve. La procédure du runbook (`RUNBOOKS.md:177-198`) distingue les deux cas : base sans colonnes, et base où elles existent déjà, avec contrôle préalable et `ProductVersion` 10.0.6, conforme au paquet `Microsoft.EntityFrameworkCore` 10.0.6.
- **Filtre de chevauchement.** `a.Status != AppointmentStatus.Cancelled && a.Status != AppointmentStatus.NoShow` (`AppointmentRepository.cs:123`) est traduit en SQL par le `ValueConverter`. Il est couvert par 7 cas PostgreSQL (`Scheduled`, `Confirmed`, `Cancelled`, `NoShow`, autre membre du personnel, créneau adjacent, exclusion par identifiant). Le recensement des `.Value` sur propriétés converties (note `:380-386`) est exact.
- **Isolation des tests.**
  - Base neuve par test : `CreateDatabaseAsync` dans chaque `*ApiHost.StartAsync` et dans `AppointmentRepositoryOverlapTests.NewContextAsync`.
  - Fabriques sans courtier : `ApiFactoryBase` reçoit `string.Empty` pour la chaîne et l'exchange, ce qui retire l'outbox, le consommateur et la purge.
  - Aucune occurrence de `healthy.exchange` dans les fichiers ajoutés.
  - `[Trait("Category","Integration")]` et `[Collection("Integration")]` sont présents sur toutes les nouvelles classes.
- **`ci.yml`.** Les 4 nouveaux projets (Patient, Staff, Inventory, Appointment) sont ajoutés au job `integration`, sur le modèle Billing (filtre, logger `trx`, dossier de résultats). Le commentaire « Future integration projects » est retiré. Les 7 projets et Shared sont présents.
- **Step 5.** `Microsoft.AspNetCore.Mvc.Testing` est retiré des `*.Api.Tests` d'Appointment, Inventory, MedicalRecords et Patient. Aucun usage n'y reste (recherche de `WebApplicationFactory`, `TestHost` et `Mvc.Testing` : rien). Il est conservé dans les projets `IntegrationTests`, qui l'utilisent.
- **`public partial class Program`.** Il est ajouté aux 4 API, avec un commentaire XML en français. Les nouveaux `.slnx` référencent les projets d'intégration.
- **Fins de ligne.** Les `.slnx` et `Healthy.Appointment.Api.Tests.csproj` étaient en LF à la base et le restent (0 CR avant et après).
- **Langue.** Commentaires XML en français dans tous les fichiers ajoutés. Code, messages et commentaire `//` du dépôt en anglais.
- **README.**
  - Le mode Development (`:83`) décrit une identité de développement, configurée par `Authentication:Development:Roles` (virgules, `admin` par défaut), avec les mêmes policies : conforme à `AuthenticationServiceExtensions` et à `SECURITE.md` § 5.
  - La section RBAC (`:269-280`) ajoute la ligne Notifications / `RequireStaffMember`, le rôle `user` sans accès et le renvoi vers `SECURITE.md`.
  - `/health` de la Gateway est indiqué comme anonyme (`:175`).
  - Le paragraphe « Enable auth in production » (`:455`) est relu et exact.
- **Statuts.**
  - 3.1 à 3.3 sont ✅, et le chantier 3 est 🟡.
  - Le seul critère non coché du chantier 3 et du plan est CT-03-006.
  - Le critère « avec auth : 401/403 » est coché avec la réserve explicite « jeton Keycloak réel non prouvé ».
  - Le cahier de recette et la matrice de traçabilité sont à jour (CT-03-001 à 005 et 007 verts, CT-03-006 « à exécuter »).
- **Limites et décision de sortie.** Elles sont cohérentes avec le plan (« clôture quand la recette Keycloak est jouée ») : CT-03-006 et la CI restent à faire par l'utilisateur, et l'écart des bornes UTC est signalé pour validation.
- **Validations.** 208 tests d'intégration et 693 tests unitaires des 6 services rejoués : 0 échec. `CreateInvoiceConcurrencyTests` n'a pas échoué, il n'a donc pas été relancé seul.

## Arbitrage de l'orchestrateur (20/11/2026)

Les 6 points sont retenus (« A corriger »). Précisions :

- **REV-03-018** : le recensement D9 n'a trouvé aucun autre gestionnaire fautif ; les relectures ajoutées doivent être vertes. Si l'une est rouge, ne pas corriger : s'arrêter et signaler (nouveau défaut, décision de l'utilisateur).
- **REV-03-023** : renommer les tests est autorisé (aucun affaiblissement) ; répercuter les nouveaux noms dans le cahier de recette, la matrice de traçabilité et la note.
- **Écart « bornes d'année UTC »** : jugé correct et minimal par la revue ; il reste présenté à l'utilisateur au point d'arrêt 3.
