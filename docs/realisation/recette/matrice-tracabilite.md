# Matrice de traçabilité

Identifiant du plan de travail, cas de recette, test automatisé. Statuts renseignés à la clôture de chaque itération.

## Iteration 01 - Messagerie fiable

| Identifiant | Exigence | CT | Test automatisé | Statut |
| --- | --- | --- | --- | --- |
| 1.1 | `MessageId` stable | CT-01-001 | `PublisherReliabilityTests.Given_OutboxMessage_When_PublishedTwice_Then_MessageIdIsIdentical` | Corrigé, test vert (WSL, 19/11/2026) ; CI verte sur la PR #3 (20/11/2026) |
| 1.2 | Publisher confirms, un nack fait échouer la publication | CT-01-002, CT-01-009 | `PublisherReliabilityTests.Given_BrokerNack_When_Publishing_Then_OutboxRowStaysPending` ; CT-01-009 manuel | Corrigé, test vert ; CT-01-009 joué (19/11/2026) ; CI verte sur la PR #3 (20/11/2026) |
| 1.3 | Claim libéré avant la DLQ, rejeu possible | CT-01-003 | `ConsumerRetryAndDlqTests.Given_MessageInDlq_When_Replayed_Then_HandlerIsInvoked` ; manuel : rejeu selon le runbook (partiel, message illisible) | Corrigé, test vert ; CT manuel partiel ; CI verte sur la PR #3 (20/11/2026) |
| 1.4 | Retry différé | CT-01-004 | `ConsumerRetryAndDlqTests.Given_TransientHandlerFailure_When_RecoveringWithinRetryBudget_Then_NoDlq` | Corrigé, test vert ; CI verte sur la PR #3 (20/11/2026) |
| 1.5 | Compteur porté par le message | CT-01-004 | idem 1.4 (le compteur en mémoire disparaît, D6) | Corrigé, test vert ; CI verte sur la PR #3 (20/11/2026) |
| 1.6 | Outbox sûre en multi-instance | CT-01-005 | `OutboxProcessorConcurrencyTests.Given_TwoProcessors_When_ProcessingSameOutbox_Then_EachMessagePublishedOnce` ; garde de bail par publication : `OutboxProcessorLeaseGuardTests.Given_PublicationOutlastingHalfLease_…` ; propriété du bail : `OutboxStoreLeaseOwnershipTests` (intégration) | Corrigé, test vert ; CI verte sur la PR #3 (20/11/2026) |
| 1.7 | Span de publication, `traceparent` | CT-01-006 | Auto (partiel) + Manuel : `PublisherReliabilityTests.Given_OutboxRowWithTraceParent_When_Published_Then_MessageCarriesSameTraceId` (maillon outbox vers message, sans listener) ; manuel : exporteur console ou Jaeger | Code livré ; maillon outbox vers message prouvé par test vert ; **CT-01-006 non exécuté** (maillon HTTP non joué, réserve), observation partielle outbox vers consommateur |
| 1.8 | Format JSON commun | CT-01-007 | `SmokeTests.Given_ProducerFormatPayload_When_ConsumerHostReceivesIt_Then_HandlerGetsPopulatedEvent` | Corrigé, test vert ; CI verte sur la PR #3 (20/11/2026) |
| 1.9 | Exchange configurable côté producteurs | CT-01-008 | `ProducerExchangeConfigurationTests` dans `Healthy.Patient.Infrastructure.Tests` et `Healthy.Appointment.Infrastructure.Tests` | Corrigé, tests verts (Windows) ; CI verte sur la PR #3 (20/11/2026) |
| 5.B.4 | Outbox : rollback, aucune ligne | CT-01-010 | `OutboxTransactionTests.Given_RolledBackTransaction_When_EnqueuingOutboxMessage_Then_NoOutboxRow` | Vert dès l'écriture (caractérisation), toujours vert ; CI verte sur la PR #3 (20/11/2026) |
| 5.B.5 | Publication : `MessageId` stable, confirmation, verrouillage | CT-01-001, 002, 005 | tests 1.1, 1.2, 1.6 | Corrigé, tests verts ; CI verte sur la PR #3 (20/11/2026) |
| 5.B.6 | Consommation : DLQ après N échecs, rejeu | CT-01-003, 004 | tests 1.3, 1.4 ; `ConsumerRetryAndDlqTests` : `Given_PermanentHandlerFailure_…` (D10, 4 appels), `Given_UnreadableBody_…` (D11, DLQ directe), `Given_ExistingQueuesFromPreviousVersion_…` (files existantes), `Given_MissingRetryQueue_…` et `Given_MissingDeadLetterQueue_…` (copie `mandatory`, file cible recréée, D10), `Given_HandlerSucceededButMarkProcessedFails_…` (pas de rappel du gestionnaire) (idempotence : itération 02) | Corrigé (retry et DLQ), tests verts ; idempotence hors périmètre ; CI verte sur la PR #3 (20/11/2026) |

## Iteration 02 - Idempotence des consommateurs

| Identifiant | Exigence | CT | Test automatisé | Statut |
| --- | --- | --- | --- | --- |
| 2.1 | MedicalRecords : un seul dossier « Registration » par patient | CT-02-003 | `PatientCreatedIdempotencyTests.Given_SameEventDeliveredTwiceWithDifferentMessageIds_When_Consumed_Then_SingleRegistrationRecord` (`Healthy.MedicalRecords.IntegrationTests`) | Tests verts en local (20/11/2026) ; itération close le 20/11/2026 ; CI à constater sur la PR |
| 2.2 | Store d'idempotence durable pour MedicalRecords et Notification | CT-02-006 | `…Given_ServiceRestartedBetweenTwoDeliveries_When_SameMessageRedelivered_Then_NotReprocessed` (discriminant depuis REV-02-002 : ligne métier supprimée entre les deux livraisons) ; `ConsumerRetryAndDlqTests.Given_ActiveUnprocessedClaim_…` et `Given_ProcessedMessage_…` (REV-02-001) | Tests verts en local (20/11/2026) ; itération close le 20/11/2026 ; CI à constater sur la PR |
| 2.3 | Billing : une facture par `AppointmentId`, tous statuts | CT-02-001, CT-02-002, CT-02-007 | `AppointmentCompletedIdempotencyTests.Given_SameEventDeliveredTwiceWithDifferentMessageIds_…` (vert, caractérisation) et `Given_InvoiceAlreadyIssued_When_EventReplayed_Then_NoNewDraft` (**rouge**) ; CT-02-007 manuel | Tests verts en local (20/11/2026), `CreateInvoiceCommandHandlerTests` et course Billing ; CT-02-007 manuel non joué (réserve acceptée, 20/11/2026) ; itération close le 20/11/2026 ; CI à constater sur la PR |
| 2.4 | Échec définitif en DLQ directe, échec transitoire réessayé | CT-02-005 | `Given_ValidationFailure_When_Consumed_Then_MessageGoesStraightToDlqWithoutRetry` (Billing et MedicalRecords, **rouges**) | Tests verts en local (20/11/2026) ; itération close le 20/11/2026 ; CI à constater sur la PR |
| 2.5 | Notification : une notification par événement et abonnement | CT-02-004, CT-02-007 | `NotificationIdempotencyTests.Given_SameEventDeliveredTwiceWithDifferentMessageIds_When_Consumed_Then_SingleNotification` (`Theory`, 8 cas, **rouges**) ; CT-02-007 manuel | Tests verts en local (20/11/2026), 8 cas, `NotificationConcurrencyTests` ; CT-02-007 manuel non joué (réserve acceptée, 20/11/2026) ; itération close le 20/11/2026 ; CI à constater sur la PR |
| 5.B.7 | `ProcessedMessageStoreEfCore` : clé dupliquée réelle (23505), claim concurrent, claim expiré, durée « traité » | – | À écrire dans `Healthy.Shared.Infrastructure.IntegrationTests` (tâche 5) | Tests verts en local (`ProcessedMessageStoreEfCoreTests`, 8 tests, 20/11/2026) ; itération close le 20/11/2026 ; CI à constater sur la PR |
| 5.B.8 | Flux inter-services : `appointment.completed` vers facture brouillon ; `patient.created` vers dossier MedicalRecords | CT-02-001, CT-02-003 | Tests de la tâche 4 (côté consommateur, avec publication brute) | Tests verts en local (20/11/2026) ; itération close le 20/11/2026 ; CI à constater sur la PR |
| 7.2 | Store EF asynchrone | – | Tests de la tâche 5 | Tests verts en local (20/11/2026) ; itération close le 20/11/2026 ; CI à constater sur la PR |
| 7.3 | Doublon détecté par `SqlState == "23505"` | – | Tests de la tâche 5 | Tests verts en local (20/11/2026) ; itération close le 20/11/2026 ; CI à constater sur la PR |
| 7.4 | Purge des lignes expirées, claim expiré réclamable | – | Tests de la tâche 5 | Tests verts en local (20/11/2026) ; itération close le 20/11/2026 ; CI à constater sur la PR |

## Iteration 03 - Autorisation et tests d'API

| Identifiant | Exigence | CT | Test automatisé | Statut |
| --- | --- | --- | --- | --- |
| 3.1 | Les policies existent et s'appliquent dans tous les modes (Development sans Authority : identité à rôles configurables, D1 et D2) | CT-03-001, CT-03-007, CT-03-006 | `AuthorizationModeTests.Given_DevelopmentWithoutAuthority_When_GetInvoices_Then_200` (vert, non-régression : 500 déjà corrigé par REV-02-003 de façon permissive) ; `AuthorizationModeTests.Given_DevelopmentWithReceptionistRole_When_GetInvoices_Then_403` ; CT-03-006 manuel | Corrigé (Task 4, D1 et D2) : CT-03-001 et CT-03-007 verts sous WSL (20/11/2026) ; tests unitaires `AuthenticationServiceExtensionsTests` verts ; CT-03-006 manuel à jouer |
| 3.2 | `NotificationsController` : policy dédiée `RequireStaffMember` (D6) au lieu de `[Authorize]` nu | CT-03-003, CT-03-004 | `NotificationsAuthorizationTests` (matrice : `user` refusé, 5 rôles du personnel acceptés) | Policy appliquée au contrôleur (Task 4, 20/11/2026) ; tests d'API de la matrice à écrire (Task 6) |
| 3.3 | Garde hors Development : `Authority` vide fait échouer le démarrage | CT-03-005 | Tests unitaires de la garde (REV-02-003) ; démarrage `Production` via la fabrique d'API (Task 5 et 6) | Code livré par REV-02-003 ; CT-03-005 `AuthorizationModeTests.Given_ProductionWithoutAuthority_When_Starting_Then_Throws` vert sous WSL (20/11/2026) |
| 5.B.2 | API par service : cycle de vie des endpoints sur PostgreSQL via `WebApplicationFactory` (D8) | – | `<Ressource>ApiTests` dans les 7 projets `IntegrationTests` | À faire (Task 6) |
| 5.B.3 | Autorisation : 200 / 401 / 403 selon la matrice de [SECURITE.md](../../SECURITE.md) | CT-03-002, CT-03-003, CT-03-004 | `<Ressource>AuthorizationTests` dans les 7 projets `IntegrationTests` | À faire (Task 6) |
