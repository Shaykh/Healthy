# Iteration 16 - Fin d'itération (corrections de la revue 1 et correctifs de l'essai sur téléphone) - Revue 2

**Base** : `f0ed6346` ; périmètre : `git diff f0ed6346` (arbre de travail non commité) et fichiers non suivis · **Relecteur** : sous-agent relecteur (contre-revue) · **Verdict** : Corrections requises (aucun Bloquant, 1 Majeur, 6 Mineurs)

> Contre-revue du 24/12/2026 sur la branche `iteration/16_reservation`, réalisée avec l'assistance d'une IA : à relire avant décision.
>
> - **Lecture seule.** Aucun build, test, WSL, Docker ni npm n'a été lancé (CI locale en cours sur le même dossier). Les constats sont déduits du code. Toutes les commandes des champs « Vérification » sont **non exécutées**.
> - **Références** : [revue 1](iteration-16-fin-revue-1.md) (points et arbitrage), [note de l'itération 16](../implementation-notes/iteration-16.md) (« Corrections de la revue de fin d'itération »), `openapi.yaml`, catalogue des événements, spécifications Comptes, `CLAUDE.md`.
> - **Exclus** : code généré (web, mobile), `.Designer.cs` et `*ModelSnapshot.cs`, sauf cohérence avec la migration `AddReviewFixes`.
> - **Abréviations** : `HA` = `Healthy.Appointment/src/Healthy.Appointment`, `HN` = `Healthy.Notification/src/Healthy.Notification`, `HAT` = `Healthy.Appointment/tests/Healthy.Appointment`.

## Synthese

Les deux Bloquants et les dix Majeurs de la revue 1 sont corrigés dans le code. Sur les 20 points, 18 sont corrigés et 2 le sont partiellement (REV-16-015 et 020 : commentaires et documents). Aucune régression bloquante ou majeure n'a été trouvée dans les corrections. Aucun test existant n'est supprimé ni affaibli.

Le seul Majeur est un oubli que la revue 1 n'avait pas vu : trois critères d'acceptation reportés à l'itération 16 par l'itération 13 ne sont ni livrés ni reportés de nouveau (REV-16-021). En particulier, un patient qui a retiré son consentement peut toujours réserver.

Les Mineurs portent sur une limite mal décrite (022), le retour arrière de la migration (023), un fichier aux fins de ligne abîmées (024) et la trace des tests (025).

## Statut des points de la revue 1

| Point | Statut | Preuve |
| --- | --- | --- |
| REV-16-001 (Bloquant) | **Corrigé** | `HA.Application/IntegrationEvents/ProfessionalSuspendedIntegrationEventHandler.cs:46` : pas d'annulation sans `CancelUpcomingAppointments`. Cas contraire testé : `HAT.Application.Tests/Booking/ReviewFixesTests.cs` (`Given_SuspensionWithoutCancellation_…`). |
| REV-16-002 (Bloquant) | **Corrigé** | `RescheduleAppointmentCommandHandler.cs:39-40` : `404` sans `patient_id`. Test par rôle (quatre rôles) et test d'intégration avec le secrétariat. |
| REV-16-003 | **Corrigé** | `JoinWaitlistCommandHandler.cs:40-55` (inscription échue close) et `:62` ; `AppointmentUnitOfWork.cs:45` (`23505` traduit). Intégration : réinscription et trois inscriptions concurrentes. |
| REV-16-004 | **Corrigé** | `WaitlistOfferService.cs:44-54` (offre ouverte contrôlée puis remplacée) ; `WaitlistOfferExpiryService.cs:33-60` (une transaction par offre, chaque offre tentée une fois) ; `WaitlistOfferGate.cs:15` (suivi EF vidé). |
| REV-16-005 | **Corrigé** | `ReleaseId` : `WaitlistOffer.cs:70`, `BookingProjectionRepositories.cs:72`, repris par la tâche (`WaitlistOfferExpiryService.cs:76`), donc pas de boucle. Tests unitaire et d'intégration. |
| REV-16-006 | **Corrigé** | `WaitlistOfferService.cs:50` et `:78-86` : mêmes contrôles que la réservation. Tests : délai minimal, suspension, plage supprimée. |
| REV-16-007 | **Corrigé** | `AppointmentConfiguration.cs:33` (`xmin`) ; `AppointmentUnitOfWork.cs:46` ; `409` dans `CancelAppointmentCommandHandler.cs:79` et `RescheduleAppointmentCommandHandler.cs:103`. Intégration : lecture périmée, annulations concurrentes, annulation et déplacement. |
| REV-16-008 | **Corrigé** | `NotificationDeliveryService.cs:39-40` (une portée par envoi), `:80` (statut et bail relus), `:120` (appel borné) ; `SmsDispatcher.cs:41-42` (trace écrite même si l'appel est annulé). Tests unitaires et d'intégration. |
| REV-16-009 | **Corrigé** | `PatientAccountDeletedIntegrationEventHandler.cs:31-95` ; `AnonymisedDependentIds` rempli par `AccountDeletionProcessor.cs:46-54` ; catalogue à jour. Limite à compléter : REV-16-022. |
| REV-16-010 | **Corrigé** | `ListMyWaitlistEntriesQueryHandler.cs` (filtre et `404`), `LeaveWaitlistCommandHandler.cs:17`, `ListMyAppointmentsQueryHandler.cs` (`appointment.invalid_query`) ; `invalid_cancellation` dans le contrat et les messages web et mobiles. |
| REV-16-011 | **Corrigé** | Motif rendu par `GetAppointmentQueryHandler.cs` seulement. Absent des listes, des événements, des journaux, des SMS et de la copie mobile (tests dédiés). Affiché en texte brut sur les trois écrans. |
| REV-16-012 | **Corrigé** | `HAT.ArchitectureTests/PatientContextArchitectureTests.cs` fige les trois types concernés. Documents non alignés : REV-16-020. |
| REV-16-013 | **Corrigé** | Condition 10 de la note. |
| REV-16-014 | **Corrigé** | `RescheduleAppointmentCommandHandler.cs:101` (ancienne période) ; `Appointment.cs`, `Reschedule` (même créneau refusé). Deux tests. |
| REV-16-015 | **Partiellement corrigé** | Portées réduites (annulation, déplacement, suspensions). Des commentaires restent faux : voir plus bas. |
| REV-16-016 | **Corrigé** | `BookAppointmentCommandHandler.cs`, branche `planned.IsFailure` (`offer_taken`). Test dédié. |
| REV-16-017 | **Corrigé** | `NextAvailabilityRecalculator.cs:122-124`. Test dédié. |
| REV-16-018 | **Corrigé** | `intent-keys.ts` (`401` et `429`) et `IdempotencyKeys.cs` (`429`), avec tests. |
| REV-16-019 | **Corrigé** | Trois commentaires repris ; collision du code consignée dans les limites de la note. |
| REV-16-020 | **Partiellement corrigé** | Les trois écarts cités sont corrigés. D'autres sont apparus avec les corrections : voir plus bas. |

## Points

### REV-16-015 (reste) — Commentaires qui annoncent encore des offres à la suspension

**Gravite** : Mineur
**Emplacement** : `HA.Application/Booking/UpcomingAppointmentsCanceller.cs:8` et `:12` ; `HA.Application/Booking/IAppointmentSystemAccess.cs:6` ; `HA.Application/Booking/WaitlistOfferService.cs:9-10`
**Reference** : REV-16-015, correction attendue (« corriger les commentaires »)
**Constat** : `UpcomingAppointmentsCanceller.cs` n'a pas été modifié. Il annonce toujours des « offres de liste d'attente » et demande « la portée système de l'appelant », alors qu'il n'en crée aucune et que les gestionnaires n'ouvrent plus cette portée. Les deux autres fichiers citent encore la suspension parmi les causes d'une offre.
**Correction attendue** : retirer ces mentions dans les trois fichiers ; dans `IAppointmentSystemAccess.cs`, `WaitlistSlotRelease` couvre l'annulation et le déplacement.
**Verification** : `git grep -n -i "suspension" -- Healthy.Appointment/src/Healthy.Appointment.Application/Booking` ne renvoie plus de mention d'une offre faite à la suspension.
**Decision** : A corriger

### REV-16-020 (reste) — Documents en retard sur les corrections

**Gravite** : Mineur
**Emplacement** et **constat** :

- `docs/cadrage/HEALTHY-Securite.md:145` : « **Écart avec D6** : aucune portée patient nommée ni test d'architecture qui la fige ». Faux depuis `PatientContextArchitectureTests`. Même mention dans `docs/realisation/recette/iteration-16.md:95` (CT-16-023, « À jouer (partiel) ») et `docs/realisation/recette/matrice-tracabilite.md:233`.
- `CLAUDE.md:36` (« trois motifs fermés ») et `Healthy.Appointment/README.md:9` : `AccountDeletion` manque. La liste des événements consommés (`README.md:119`) omet `patient.account-deleted`.
- `docs/cadrage/HEALTHY-Architecture-Technique.md:238` : `waitlist_offers` sans `release_id`, avec l'ancien index unique `(entry_id, slot_id)`.
- `docs/realisation/implementation-notes/iteration-16.md:872` : jeton `xmin` « sur le rendez-vous et sa période ». Seul le rendez-vous en porte un, ce qui suffit.
- `docs/realisation/recette/iteration-16.md` : aucun cas ne couvre la suppression d'un compte avec des rendez-vous à venir (REV-16-009) ni l'affichage du motif d'annulation (REV-16-011).

**Reference** : REV-16-020 ; règle « note à jour »
**Correction attendue** : aligner chaque document cité ; ajouter deux cas au cahier et à la matrice (compte supprimé : tests d'intégration ; motif affiché au patient et à l'établissement, absent des listes : tests et manuel).
**Verification** : `git grep -n "Écart avec D6" -- docs/cadrage` et `git grep -n "trois motifs fermés" -- CLAUDE.md` ne renvoient rien ; `git grep -n "AccountDeletion" -- CLAUDE.md Healthy.Appointment/README.md` renvoie les deux fichiers.
**Decision** : A corriger

### REV-16-021 — Trois critères reportés à l'itération 16 ni livrés ni tracés

**Gravite** : Majeur
**Emplacement** : `docs/realisation/recette/matrice-tracabilite.md:116` et `:130` ; `HA.Application/Commands/BookAppointment/BookAppointmentCommandHandler.cs:41-93` ; `Healthy.Web/projects/patient-web/src/app/core/registration.guard.ts:20-25` ; `docs/realisation/implementation-notes/iteration-16.md:506`
**Reference** : décision D1 de l'itération 13 ; RG-005, RG-009 ; US-003 c1, US-005 c1, US-006 c2
**Constat** : l'itération 13 a renvoyé ces critères à l'itération 16. Le plan, la note et le cahier de l'itération 16 ne les citent pas, et la matrice les laisse « à l'itération 16 ».

- **US-005 c1, RG-009** : après le retrait du consentement au traitement des données, la réservation doit demander de le rétablir. Le web affiche un bandeau (`layout/shell/shell.component.html:51-56`), mais le garde laisse passer et l'écran de réservation ne bloque rien ; l'application Patient ne contrôle rien à la réservation. La note écrit que « le serveur reste l'autorité », alors qu'Appointment ne fait aucun contrôle. Le patient réserve donc sans consentement valide.
- **US-003 c1, RG-005** : un profil sans sexe doit être complété avant de réserver. `missingFields` ne sert qu'aux écrans de profil.
- **US-006 c2** : avec un rendez-vous à venir, la demande de suppression doit proposer de l'annuler d'abord. Rien n'est proposé, et l'écran (`patient-web/public/i18n/fr.json`, `deletion.effects`) ne dit pas que les rendez-vous seront annulés à l'échéance, règle ajoutée par REV-16-009.

**Correction attendue** : décision de l'utilisateur, critère par critère : livrer, ou reporter à une itération nommée. Dans les deux cas, mettre à jour la matrice et la note, et corriger la phrase de la ligne 506. En cas de report, inscrire US-005 c1 dans les conditions avant mise en production (avis du DPO). Au minimum maintenant : annoncer l'annulation des rendez-vous dans l'écran de suppression (web et application).
**Verification** : `git grep -n "US-005 c1\|US-003 c1\|US-006 c2" -- docs/realisation` montre un statut décidé pour chacun ; si livré, un test par critère.
**Decision** : A corriger

### REV-16-022 — Proche gardé par un autre responsable : plus aucun SMS, limite incomplète

**Gravite** : Mineur
**Emplacement** : `HN.Application/IntegrationEvents/AppointmentIntegrationEventHandlers.cs:71`, `:104`, `:168` ; `HN.Application/Appointments/NotificationDeliveryService.cs:100-104` ; `docs/realisation/implementation-notes/iteration-16.md:874`
**Reference** : RG-038, RG-039, RG-049 ; arbitrage de REV-16-009 (« un proche qui garde un responsable n'est pas touché »)
**Constat** : les SMS d'un rendez-vous vont au compte qui l'a réservé (`BookedByPatientId`). Quand ce compte est supprimé, ses rappels en attente sont effacés et ses envois suivants sont abandonnés (« account deleted »). Si l'enfant garde un autre responsable, son rendez-vous est maintenu, mais personne n'est prévenu d'un rappel ni d'une annulation par l'établissement. La note ne signale cette limite que pour les inscriptions en liste d'attente. Le cas est rare : le rendez-vous doit avoir été pris plus de 30 jours à l'avance.
**Correction attendue** : compléter la limite de la note et l'ajouter aux conditions avant mise en production, ou adresser ces SMS à un responsable restant.
**Verification** : relecture de la note ; si corrigé, un test « responsable supprimé, second responsable présent, annulation par l'établissement : un SMS au second ».
**Decision** : A corriger

### REV-16-023 — Retour arrière de `AddReviewFixes` en échec dès qu'un inscrit a reçu deux offres

**Gravite** : Mineur
**Emplacement** : `HA.Infrastructure/Migrations/20261224200959_AddReviewFixes.cs`, méthode `Down`
**Reference** : règle de réalisation 3 (migrations reproductibles) ; REV-16-005
**Constat** : `Down` recrée l'index unique `(EntryId, SlotId)`. Or la correction permet désormais plusieurs offres pour ce couple : la création de l'index échoue alors et le retour arrière est bloqué. L'aller est sûr : les offres existantes prennent un `ReleaseId` nul et l'ancien index garantissait leur unicité.
**Correction attendue** : dans `Down`, supprimer avant l'index les offres en double (garder la plus récente par couple), ou documenter la limite dans le runbook, comme pour `AddBooking`.
**Verification** : sous WSL, sur une base qui contient deux offres du même couple, `dotnet ef database update AddBooking --context AppointmentDbContext` réussit, puis la remontée aussi.
**Decision** : A corriger

### REV-16-024 — Retour chariot isolé dans `IAppointmentRepository.cs`

**Gravite** : Mineur
**Emplacement** : `HA.Domain/Repositories/IAppointmentRepository.cs:43`
**Reference** : `CLAUDE.md`, « Préserver les fins de ligne »
**Constat** : la ligne 43 finit par `\r\r\n`. À cause de ce caractère, git ne normalise plus le fichier (`git ls-files --eol` : `i/lf w/-text`). Le diff montre tout le fichier modifié (44 ajouts, 38 retraits) et le commit y écrirait des CRLF.
**Correction attendue** : retirer le caractère en trop.
**Verification** : `git ls-files --eol <fichier>` affiche `i/lf w/crlf` et `git diff --numstat` ne compte plus que les lignes réellement changées.
**Decision** : A corriger

### REV-16-025 — Trace des tests des corrections incomplète

**Gravite** : Mineur
**Emplacement** : `docs/realisation/implementation-notes/iteration-16.md:866-879` et `:886` ; `HAT.Application.Tests/Booking/ReviewFixesTests.cs`
**Reference** : `CLAUDE.md`, façon de travailler, règles 4 et 5
**Constat** :

- la section des corrections ne donne aucun résultat de test, et la ligne 886 précise que les chiffres datent d'avant ;
- elle ne justifie que trois tests modifiés. Quatre autres l'ont été sans mention, à juste titre (voir « Tests existants modifiés ») ;
- la reprise de la suppression de compte après un échec partiel, annoncée par `PatientAccountDeletedIntegrationEventHandler.cs:82`, n'a pas de test : les deux tests rejouent un traitement complet.

**Correction attendue** : consigner les résultats après la CI locale ; citer les quatre tests et leur raison ; ajouter un test où l'enregistrement échoue après la première annulation, puis où le rejeu termine sans second événement pour le premier rendez-vous.
**Verification** : relecture de la note ; `dotnet test Healthy.Appointment/Healthy.Appointment.slnx --filter "FullyQualifiedName~ReviewFixesTests"`.
**Decision** : A corriger

## Tests existants modifiés

Aucun n'est affaibli.

| Test | Modification | Avis |
| --- | --- | --- |
| `WaitlistAndSuspensionTests` (deux cas) et `BookingApiTests` (un cas), suspension | `CancelUpcomingAppointments = true` | Justifié et consigné ; cas contraire ajouté |
| `WaitlistAndSuspensionTests.Given_TwoWaiting_…` | Une deuxième offre immédiate est refusée ; les offres sont échues à la main | Justifié (REV-16-004), renforcé ; non consigné |
| `CancelAndRescheduleTests.Given_Appointment_When_ReschedulingOntoOwnOverlappingPeriod_…` | Vrai recouvrement au lieu du même créneau | Justifié (REV-16-014) ; non consigné |
| `AgendaBrokerRoundTripTests` | `OnSitePaymentAllowed = true` dans l'événement | Justifié (REV-16-017) ; non consigné |
| `WaitlistViewModelTests` (mobile) | Une inscription introuvable quitte la liste | Justifié (REV-16-010) ; cas d'issue inconnue ajouté ; non consigné |
| `MyAppointmentsViewModelTests` (mobile) | `IsEmpty` faux sans copie locale | Justifié et consigné (ANO-16-001) |
| `BookingArchitectureTests`, `PlatformEventContractTests` | Motif `AccountDeletion` et champ `AnonymisedDependentIds` ajoutés aux listes figées | Justifié par REV-16-009 |
| Autres (doublures, constructeurs, paramètres) | Adaptation de signature | Sans effet sur les assertions |

## Points verifies sans remarque

- **Liste d'attente** : la tâche et une libération du même créneau se sérialisent par le verrou de ligne et le contrôle d'occupation. Le cas résiduel (deux offres ouvertes) demande une réservation et une annulation pendant la transaction de la tâche ; il est couvert par la limite de la note.
- **Conflits hors requêtes** : dans les consommateurs, `ConcurrentUpdateException` remonte et le message est repris. Les suspensions acceptent un événement de même date, donc la reprise termine le travail. La levée simultanée d'un même blocage donnait déjà un `500` : pas de régression.
- **RLS et portées** : `AccountDeletion` lit les rendez-vous sous la politique en lecture seule et les modifie sous la portée de l'établissement. La tâche des offres pose l'établissement dans sa transaction. Au déplacement, la portée système s'ouvre avant le verrou du patient, ce que les politiques exigent.
- **Compte supprimé** : toutes les inscriptions des personnes concernées sont closes avant la première annulation ; aucune n'est candidate au créneau d'une autre. Rejeu sans effet, ordre indifférent avec la purge de Notification (testé dans les deux sens). Une réservation concurrente supposerait une connexion, qui annule la demande de suppression.
- **Notification** : bail relu à l'identique avant l'envoi ; ligne supprimée, annulée ou reprise pendant le lot sans effet sur les autres. Une nouvelle offre a un nouvel identifiant : son SMS n'est pas pris pour un doublon.
- **Motif d'annulation** : la réponse d'annulation ne le porte pas ; les clients relisent le détail. Les rôles de l'agenda ont tous accès au détail (POL-151 et POL-153 identiques).
- **Migration** : instantané et `Designer` cohérents (`xmin` sur `Appointment`, aucune colonne créée).
- **Annuaire** : le site retenu suit la règle du contrat ; ordre stable, total et pagination cohérents ; valeurs passées en paramètres.
- **Jeu de recette** : `SeedTokens` renouvelle avant expiration, sans reprendre un `401` ; aucun secret ajouté.
- **Mobile** : effacement à la fin et au début de session, réponse tardive neutralisée, réglages conservés ; état « sans copie » distinct de la liste vide.

## Limites de la revue

- Rien n'a été exécuté : aucun résultat de test n'est confirmé.
- Non contrôlé : exactitude des clients générés, rendu des écrans, comportement sur téléphone, pile complète, manifestes de déploiement.
- Lecture partielle : `docs/RUNBOOKS.md`, cahier et matrice (recherches ciblées), pages XAML (différences seulement), nouveaux tests de `Healthy.Shared` (parcourus).
- Les autres critères reportés par l'itération 13 (US-004 c1, US-016) n'ont pas été vérifiés.

## Arbitrage (24/12/2026)

Deuxième et dernier tour. Les corrections ci-dessous sont contrôlées par l'orchestrateur (lecture du code) et par les tests, pas par un relecteur en contexte vierge.

| Point | Décision |
| --- | --- |
| REV-16-015, 020 | Corrigés |
| REV-16-021 | Décision de l'utilisateur : livrer US-005 c1, US-003 c1 et US-006 c2 dans l'itération 16. US-016 (rendez-vous vus par le support) : reporté à l'itération 17 |
| REV-16-022 | Limite consignée ; condition 11 avant mise en production |
| REV-16-023, 024, 025 | Corrigés |
