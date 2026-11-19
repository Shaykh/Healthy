# Matrice de traçabilité

Identifiant du plan de travail, cas de recette, test automatisé. Statuts renseignés à la clôture de chaque itération.

## Iteration 01 - Messagerie fiable

| Identifiant | Exigence | CT | Test automatisé | Statut |
| --- | --- | --- | --- | --- |
| 1.1 | `MessageId` stable | CT-01-001 | `PublisherReliabilityTests.Given_OutboxMessage_When_PublishedTwice_Then_MessageIdIsIdentical` | Test rouge écrit |
| 1.2 | Publisher confirms, un nack fait échouer la publication | CT-01-002, CT-01-009 | `PublisherReliabilityTests.Given_BrokerNack_When_Publishing_Then_OutboxRowStaysPending` ; CT-01-009 manuel | Test rouge écrit |
| 1.3 | Claim libéré avant la DLQ, rejeu possible | CT-01-003 | `ConsumerRetryAndDlqTests.Given_MessageInDlq_When_Replayed_Then_HandlerIsInvoked` | Test rouge écrit |
| 1.4 | Retry différé | CT-01-004 | `ConsumerRetryAndDlqTests.Given_TransientHandlerFailure_When_RecoveringWithinRetryBudget_Then_NoDlq` | Test rouge écrit |
| 1.5 | Compteur porté par le message | CT-01-004 | idem 1.4 (le compteur en mémoire disparaît, D6) | Test rouge écrit |
| 1.6 | Outbox sûre en multi-instance | CT-01-005 | `OutboxProcessorConcurrencyTests.Given_TwoProcessors_When_ProcessingSameOutbox_Then_EachMessagePublishedOnce` | Test rouge écrit |
| 1.7 | Span de publication, `traceparent` | CT-01-006 | Manuel (exporteur console ou Jaeger) | À faire |
| 1.8 | Format JSON commun | CT-01-007 | `SmokeTests.Given_ProducerFormatPayload_When_ConsumerHostReceivesIt_Then_HandlerGetsPopulatedEvent` | Test rouge écrit |
| 1.9 | Exchange configurable côté producteurs | CT-01-008 | `ProducerExchangeConfigurationTests` dans `Healthy.Patient.Infrastructure.Tests` et `Healthy.Appointment.Infrastructure.Tests` | Tests rouges écrits |
| 5.B.4 | Outbox : rollback, aucune ligne | CT-01-010 | `OutboxTransactionTests.Given_RolledBackTransaction_When_EnqueuingOutboxMessage_Then_NoOutboxRow` | Vert dès l'écriture (caractérisation) |
| 5.B.5 | Publication : `MessageId` stable, confirmation, verrouillage | CT-01-001, 002, 005 | tests 1.1, 1.2, 1.6 | Test rouge écrit |
| 5.B.6 | Consommation : DLQ après N échecs, rejeu | CT-01-003, 004 | tests 1.3, 1.4 (idempotence : itération 02) | Test rouge écrit |
