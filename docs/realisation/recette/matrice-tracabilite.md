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
