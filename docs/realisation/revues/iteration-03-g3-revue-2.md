# Iteration 03 - Groupe 3 (taches 6 et 7) - Revue 2

**Base** : `d74be17` (aucun commit depuis ; diff `git diff d74be17` et fichiers non suivis) · **Relecteur** : sous-agent relecteur · **Verdict** : Corrections requises (deux points mineurs, documentaires)

> Contre-revue réalisée le 23/11/2026 sur la branche `iteration/03_autorisation_tests_api`.
>
> - **Périmètre** : vérification des points REV-03-018 à REV-03-023 de `docs/realisation/revues/iteration-03-g3-revue-1.md` (avec l'arbitrage de l'orchestrateur), et du traitement décrit dans `docs/realisation/implementation-notes/iteration-03.md`, section « Traitement de la revue 1 (groupe 3) » (`:446-457`).
> - **Numérotation** : les nouveaux points commencent à REV-03-024.

## Synthese

Les six points du tour 1 sont corrigés. Le code et les tests sont conformes, et aucune régression n'est constatée.

**Validations rejouées par le relecteur** (WSL, copie `~/hs-it` resynchronisée par `rsync -a --delete --exclude bin --exclude obj`) :

| Commande | Résultat |
| --- | --- |
| 7 projets `Healthy.*/tests/*.IntegrationTests`, `--filter "Category=Integration"` | **208 verts, 0 échec** : Billing 44, Patient 24, Staff 22, Inventory 24, MedicalRecords 27, Appointment 34, Notification 33 |
| `dotnet test Healthy.<S>/Healthy.<S>.slnx --filter "Category!=Integration"` (9 solutions) | **979 verts, 0 échec** : Shared 223, Appointment 209, Billing 103, Inventory 88, MedicalRecords 89, Notification 47, Patient 115, Staff 91, Gateway 14 (977 + 2 tests REV-03-020) |
| Mutation sur copie jetable `~/hs-mut` (supprimée ensuite) : `await unitOfWork.SaveChangesAsync(cancellationToken);` retiré de `UpdatePatientCommandHandler.cs:41` et de `UpdateItemCommandHandler.cs:39` | **Rouge** : `PatientsApiTests.Given_Receptionist_When_RunningPatientLifecycle_…` échoue sur la relecture de `firstName` (1 échec sur 24) ; `ItemsApiTests.Given_Receptionist_When_RunningItemLifecycle_…` échoue sur la relecture de `name` (1 échec sur 24) |

Il reste deux incohérences mineures dans la note d'itération, introduites ou laissées par le traitement :

- une phrase rendue absurde par le renommage global (REV-03-024) ;
- un total de tests unitaires périmé dans la décision de sortie (REV-03-025).

## Statut des points du tour 1

| Point | Statut | Preuve |
| --- | --- | --- |
| REV-03-018 (majeur) | **Corrigé** | Relecture par `GET` après le `PUT` dans les 4 cycles de vie : `InvoicesApiTests.cs:57` (`amount` = 200), `PatientsApiTests.cs:62` (`firstName`), `StaffApiTests.cs:83-85` (`firstName`, `department`), `ItemsApiTests.cs:74-76` (`name`, `quantity`) ; report relu dans `AppointmentsApiTests.cs:124` (`startTime`). Mutation rejouée par le relecteur sur Patient et Items : rouge (voir Synthèse). |
| REV-03-019 (majeur) | **Corrigé** | `docs/PLAN_DE_TRAVAIL.md:253-260` : lignes 5.B.1 à 5.B.8 contiguës ; paragraphe « Défauts de production révélés… » à `:262`, après une ligne vide. Contenu inchangé ; fichier entièrement CRLF (429 CR pour 429 LF). |
| REV-03-020 (mineur) | **Corrigé** | `DeleteInvoiceCommandHandlerTests.cs:81-98` et `DeleteMedicalRecordCommandHandlerTests.cs:78-95` : `DeleteAsync` renvoie `Result.Failure`, assertions `IsFailure`, code d'erreur et `SaveChangesAsync` `Times.Never`. Nommage `GivenX_WhenY_ThenZ` aligné sur les tests voisins du fichier. Billing Application 63, MedicalRecords Application 47 (rejoué). |
| REV-03-021 (mineur) | **Corrigé** | Les 4 `IntegrationCollection.cs` (Patient, Staff, Inventory, Appointment) ne déclarent plus que `ICollectionFixture<PostgreSqlFixture>` ; commentaire XML en français exact. Aucune occurrence de `RabbitMqFixture` ni de `MessagingTestNames` dans les sources de ces 4 projets de tests (seules des DLL de `bin`/`obj` correspondent). 4 projets verts (24, 22, 24, 34). |
| REV-03-022 (mineur) | **Corrigé** | `PLAN_DE_TRAVAIL.md:253` : 5.B.1 « ✅ tests verts en local (… migrations EF des 7 services appliquées par `ApiFactoryBase`), CI à constater ». Note `:463` : condition 1 « revue du groupe 3 en cours », état « En cours ». Voir REV-03-025 pour la condition 3. |
| REV-03-023 (mineur) | **Corrigé** (une séquelle : REV-03-024) | `AppointmentsApiTests.cs:41`, `:112`, `:133` renommés `Given_CreatedAppointment_…` ; aucune occurrence de `Given_SeededAppointment` hors de la revue 1 et de la section de traitement (`iteration-03.md:455`, citation volontaire de l'ancien nom). Classe et fichier `AppointmentRepositoryPostgreSqlTests.cs:18`, XML élargi à la numérotation annuelle (`:11-15`) ; `AppointmentRepositoryOverlapTests` n'est plus cité que dans `iteration-03.md:455`. `matrice-tracabilite.md:44` et `iteration-03.md:365`, `:442` mis à jour. `README.md:281` reprend les deux cas de `SECURITE.md` § 4. |

## Points

### REV-03-024 — Phrase de la note rendue absurde par le renommage global

**Gravite** : Mineur
**Emplacement** : `docs/realisation/implementation-notes/iteration-03.md:377`

**Reference** :

- REV-03-023 et arbitrage de l'orchestrateur (« répercuter les nouveaux noms dans … la note ») ;
- `CLAUDE.md`, règle 4 (décisions et écarts consignés dans la note).

**Constat** :

- La phrase se lit : « Les tests `Given_CreatedAppointment_…` sont renommés `Given_CreatedAppointment_…` (revue 1 du groupe 3, REV-03-023) ».
- Le remplacement de `Given_SeededAppointment` par `Given_CreatedAppointment` a aussi touché l'ancien nom, que cette phrase devait conserver. Elle ne trace plus le renommage.
- La revue 1 demandait de « citer les anciens noms dans la note » : c'est fait à `:455`, mais `:377` est désormais contradictoire et sans objet.

**Correction attendue** : rétablir l'ancien nom dans cette phrase, soit « Les tests `Given_SeededAppointment_…` sont renommés `Given_CreatedAppointment_…` (revue 1 du groupe 3, REV-03-023) », en préservant les fins de ligne CRLF du fichier.

**Verification** :

- `iteration-03.md:377` cite `Given_SeededAppointment_…` puis `Given_CreatedAppointment_…`.
- Une recherche de `Given_SeededAppointment` dans le dépôt (hors `docs/realisation/revues/`) ne renvoie que `iteration-03.md:377` et `:455`.
- Le fichier reste entièrement CRLF (nombre de CR égal au nombre de LF).

**Decision** : A corriger

### REV-03-025 — Total des tests unitaires périmé dans la décision de sortie

**Gravite** : Mineur
**Emplacement** :

- `docs/realisation/implementation-notes/iteration-03.md:465` (condition 3) ;
- `docs/realisation/implementation-notes/iteration-03.md:457` (totaux du traitement de la revue 1).

**Reference** :

- plan, Task 7, Step 4 (statuts à jour) ;
- `CLAUDE.md`, règle 4 ;
- REV-03-020 (deux tests unitaires ajoutés).

**Constat** :

- La condition 3 de la décision de sortie annonce « 977 unitaires ». Après REV-03-020, le total des 9 solutions est **979** (rejoué par le relecteur : Billing 103, MedicalRecords 89, autres inchangés).
- La ligne `:457` ne donne que les totaux Billing et MedicalRecords ; aucun total à 9 solutions postérieur au traitement n'est consigné, alors que la décision de sortie s'y réfère.

**Correction attendue** :

- Condition 3 (`:465`) : « Fait en local (979 unitaires, 208 + 38 intégration, 0 échec) ; CI non constatée ».
- Ligne `:457` : ajouter le total des 9 solutions, par exemple « unitaires 9 solutions : 979 (Shared 223, Appointment 209, Billing 103, Inventory 88, MedicalRecords 89, Notification 47, Patient 115, Staff 91, Gateway 14), 0 échec ».
- À la clôture de cette contre-revue, mettre à jour la condition 1 (`:463`) avec la référence de la revue (`iteration-03-g3-revue-2.md`), comme prévu par REV-03-022.

**Verification** :

- Une recherche de `977 unitaires` dans `iteration-03.md` ne renvoie plus que des lignes historiques (`:391`, `:400`), pas la décision de sortie.
- `:465` et `:457` donnent 979, cohérent avec `dotnet test` des 9 solutions (`--filter "Category!=Integration"`).
- Le fichier reste entièrement CRLF.

**Decision** : A corriger

## Points verifies sans remarque

- **Mutations REV-03-018.** Rejouées par le relecteur sur Patient et Items (voir Synthèse) : le cycle de vie devient rouge sur l'assertion de relecture ajoutée, et sur elle seule (23 tests sur 24 restent verts). La mutation Billing et Appointment décrite dans la note (`:450`) est cohérente avec le code des tests.
- **Arbitrage REV-03-018.** Toutes les relectures ajoutées sont vertes sans modification de production : aucun nouveau défaut, aucun correctif hors périmètre.
- **Renommages.** Aucun `Given_SeededAppointment` ni `AppointmentRepositoryOverlapTests` dans le code, `planning/`, `PLAN_DE_TRAVAIL.md`, le cahier de recette ou la matrice. Les occurrences restantes de `SeedAppointmentAsync` (`planning/iteration-03-autorisation-et-tests-api.md:163`, note `:377`) désignent l'ancien helper, pas un test : correctes.
- **Tableau 5.B.** Un seul tableau de 5.B.1 à 5.B.8, en-tête intact ; paragraphe des défauts après la ligne 5.B.8.
- **README.** `:281` conforme à `SECURITE.md` § 4 ; les autres mentions de Swagger (`:133`, `:176`, `:458`) restent cohérentes (Development seulement, protection en production).
- **Décision de sortie.** Conditions 1 (« En cours »), 2, 4, 5 et 6 cohérentes avec l'état réel ; statuts de `planning/README.md` et `docs/realisation/README.md` (« 🟡 tests verts ; recette manuelle CT-03-006 à jouer ») alignés. Seule la condition 3 est périmée (REV-03-025).
- **Fins de ligne.** Tous les fichiers modifiés ou ajoutés depuis la revue 1 sont entièrement CRLF (nombre de CR égal au nombre de LF), dont `PLAN_DE_TRAVAIL.md`, `README.md`, la note, la matrice, les tests modifiés et `AppointmentRepositoryPostgreSqlTests.cs`. Les quatre fichiers restés en LF dans l'arbre de travail (`Healthy.{Patient,Staff,Inventory}.slnx`, `Healthy.Appointment.Api.Tests.csproj`) n'ont pas été touchés par le traitement ; `core.autocrlf=true` normalise au commit, sans effet sur le diff.
- **Langue et conventions.** Commentaires ajoutés (`// Relecture : …`, XML des collections et de la classe renommée) en français ; noms de code en anglais ; `[Trait("Category","Integration")]` et `[Collection("Integration")]` conservés. Aucun test supprimé ni affaibli : les tests modifiés ne font que gagner des assertions.
- **Totaux de la note.** Les 208 tests d'intégration (`:457`) et les totaux Billing 103 et MedicalRecords 89 correspondent aux exécutions du relecteur.

## Arbitrage de l'orchestrateur (23/11/2026)

REV-03-024 et REV-03-025 corrigés directement par l'orchestrateur dans la note (pas de troisième tour, limite de deux tours). Détail : section « Traitement de la revue 2 (groupe 3) ».
