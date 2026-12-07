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
| 3.1 | Les policies existent et s'appliquent dans tous les modes (Development sans Authority : identité à rôles configurables, D1 et D2) | CT-03-001, CT-03-007, CT-03-006 | `AuthorizationModeTests.Given_DevelopmentWithoutAuthority_When_GetInvoices_Then_200` (vert, non-régression : 500 déjà corrigé par REV-02-003 de façon permissive) ; `AuthorizationModeTests.Given_DevelopmentWithReceptionistRole_When_GetInvoices_Then_403` ; CT-03-006 manuel | Corrigé (Task 4, D1 et D2) : CT-03-001 et CT-03-007 verts sous WSL (20/11/2026) ; tests unitaires `AuthenticationServiceExtensionsTests` verts ; validation finale du 20/11/2026 verte ; CT-03-006 (Keycloak réel) **OK le 01/12/2026** : fait |
| 3.2 | `NotificationsController` : policy dédiée `RequireStaffMember` (D6) au lieu de `[Authorize]` nu | CT-03-003, CT-03-004 | `NotificationsAuthorizationTests` (matrice : `user` refusé, 5 rôles du personnel acceptés) | Fait : policy appliquée au contrôleur (Task 4) ; matrice (`user` refusé, 5 rôles du personnel acceptés) couverte par `NotificationsAuthorizationTests`, verts (validation finale du 20/11/2026) ; CT-03-003 et CT-03-004 verts |
| 3.3 | Garde hors Development : `Authority` vide fait échouer le démarrage | CT-03-005 | Tests unitaires de la garde (REV-02-003) ; démarrage `Production` via la fabrique d'API (Task 5 et 6) | Code livré par REV-02-003 ; CT-03-005 `AuthorizationModeTests.Given_ProductionWithoutAuthority_When_Starting_Then_Throws` **vert** (validation finale sous WSL, 20/11/2026) : fait |
| 5.B.2 | API par service : cycle de vie des endpoints sur PostgreSQL via `WebApplicationFactory` (D8) | – | `<Ressource>ApiTests` dans les 7 projets `IntegrationTests` | Fait, tests verts en local (Task 6, parties A et B et Step 7 : 208 tests d'intégration verts sur les 7 projets, WSL, validation finale du 20/11/2026 ; CI à constater sur la PR ; cycles de vie complets ; correctifs D9 étendue couverts par des tests unitaires et par `AppointmentRepositoryPostgreSqlTests`) |
| 5.B.3 | Autorisation : 200 / 401 / 403 selon la matrice de [SECURITE.md](../../SECURITE.md) | CT-03-002, CT-03-003, CT-03-004 | `<Ressource>AuthorizationTests` dans les 7 projets `IntegrationTests` | Fait, tests verts en local (Task 6 : matrice couverte pour les 7 services, y compris la cellule « 201 » du POST Appointments ; CT-03-002 à 004 verts ; CI à constater sur la PR) |

## Iteration 08 - Documentation et commentaires en français (Task 2 : correctifs reportés)

| Identifiant | Exigence | CT | Test automatisé | Statut |
| --- | --- | --- | --- | --- |
| AN-07-09 | `Authentication:Audience` obligatoire avec une `Authority` ; déclarée dans chaque `appsettings.json` d'API | CT-08-001, CT-08-002 | `AuthenticationServiceExtensionsTests.Given_AuthorityWithoutAudience_When_Registering_Then_Throws` | Corrigé, test vert (Windows) ; CT-08-001 et CT-08-002 OK (01/12/2026) |
| AN-07-01 | Messages de champ d'un ProblemDetails de validation restitués | CT-08-003 | `http-error.util.spec.ts` : `Given_ProblemJsonWithValidationErrors_When_Formatted_Then_ReturnsFieldMessages` | Corrigé, test vert ; CT-08-003 OK (01/12/2026) |
| AN-07-02 | URL absolue = `http://` ou `https://` seulement | – | `http-interceptors.spec.ts` : `Given_RelativePathStartingWithHttp_When_Request_Then_PrefixedByGatewayUrl` | Corrigé, test vert |
| AN-07-03 | Messages d'erreur HTTP traduits selon le statut | CT-08-004 | `http-error.util.spec.ts` : `Given_FrenchActiveLang_When_Formatted_Then_ReturnsFrenchStatusMessageAndApiDetailUnchanged` | Corrigé, test vert ; CT-08-004 OK (01/12/2026) |
| REV-07-018 | Échec de chargement de toutes les langues sans erreur RxJS non gérée | – | `transloco-app.config.spec.ts` : `Given_AllLanguagesFailToLoad_When_RenderingTranslatedLabel_Then_NoUnhandledErrorAndApplicationSurvives` | Corrigé, test vert |
| REV-08-011 | Page d'accueil : santé dégradée (503) affichée avec le détail par service ; erreurs HTTP traduites | CT-08-006 | `gateway-health.service.spec.ts` : `Given_DegradedBackends_When_GetHealthReturns503WithHealthBody_Then_ReturnsBodyWithLatency` ; `admin-dashboard.component.spec.ts` : `Given_HttpError_When_RequestFails_Then_TranslatedStatusMessageIsShown` | Corrigé le 01/12/2026, tests verts ; CT-08-006 OK (01/12/2026) |
| AN-08-01 | Formulaires Patient et Personnel : longueurs maximales alignées sur l'API, message de longueur traduit (au lieu de « Obligatoire ») | CT-08-007 | `patient-form.component.spec.ts` et `staff-form.component.spec.ts` : `Given_<champ>_AboveApiLimit_When_Blurred_Then_MaxLengthMessageShownAndSubmitDisabled`, `Given_Email_AboveApiLimit_…`, `…_AtApiLimit_When_Rendered_Then_SubmitEnabled` | Corrigé le 01/12/2026, tests verts ; CT-08-007 OK (01/12/2026) |
| D12 | Descriptions des commentaires XML dans le document Swagger | CT-08-005 | `ApiSwaggerDocumentationTests.Given_DevelopmentApi_When_GetSwaggerDocument_Then_ContainsControllerActionSummary` | Mécanisme livré, test vert ; CT-08-005 OK (01/12/2026) |

## Iteration 11 - Identité

US-001 critère 4 (âge minimal, RG-003), profil, consentement initial et `patient.registered` : **itération 13** (D17).

| Identifiant | Exigence | CT | Test automatisé | Statut |
| --- | --- | --- | --- | --- |
| US-001 c1 | Numéro valide jamais inscrit : code reçu, compte créé à la vérification (rôle `patient`), session ouverte (RG-001, RG-002) | CT-11-001, CT-11-004 | `PhoneNumberTest`, `OtpServiceTest`, `SmsOtpFlowIT` ; manuel : `patient-web`, application Patient | Authenticator livré (Task 3), test vert ; volets web et mobile aux Tasks 8 et 10 |
| US-001 c2 | Trois codes erronés : nouveau code exigé ; code de plus de 5 minutes refusé (RG-002) | CT-11-002 | `OtpServiceTest`, `SmsOtpFlowIT` | Livré (Task 3), test vert |
| US-001 c3 | Sixième envoi dans l'heure refusé avec l'heure de nouvel essai (RG-002) | CT-11-003 | `OtpServiceTest`, `SmsOtpFlowIT` ; manuel | Livré (Task 3), test vert |
| US-002 c1 | Appareil connecté depuis moins de 90 jours : déverrouillage biométrique, sans OTP | CT-11-005 | Tests de `Healthy.Mobile.Core.Tests/Authentication` ; manuel (appareil) | Task 10 |
| US-002 c2 | Session révoquée ou jeton de plus de 90 jours : nouvel OTP | CT-11-006 | Idem ; manuel | Task 10 |
| US-017 c1 | Établissement dont le professionnel n'est pas membre : `403 establishment.not_member` | CT-11-007 | Gateway ; cas E2E avec un vrai jeton `professionals` | Task 9 |
| US-017 c2 | Sélecteur d'établissement, agenda filtré (partiel, D11 : l'agenda arrive à l'itération 15) | CT-11-008 | Specs Vitest ; manuel | Task 8 |
| D2, D5 | Claims `patient_id`, `establishments`, `professional_id`, `platform_roles`, audience `healthy-api` ; attributs en lecture seule | CT-11-009 | `RealmClaimsIT` | Task 4 |
| D6 | TOTP exigé pour `establishment_admin`, `platform_admin`, `verifier` | CT-11-015 | `RealmClaimsIT` ; manuel | Task 4 |
| D7 | Jetons des deux realms acceptés, autre émetteur ou audience refusés | CT-11-010 | Tests de `Healthy.Shared.Infrastructure.Tests` et `Healthy.Gateway.Tests` | Task 5 |
| D8, D9 | Politiques POL-1xx et `IAccessGuard` | CT-11-011, CT-11-012 | Tests de `Healthy.Shared` | Task 6 |
| D10 | Politique d'une route égale à son `x-policy` | CT-11-013 | `ContractCoverage` (essai par mutation) | Task 7 |
| D1 | Back-office et E2E sur le realm `professionals` | CT-11-014 | `Healthy.E2E` | Task 4 (realm) et Task 9 |
| REV-10-013, D14 | Trafic en clair limité au Debug | CT-11-016 | Contrôle de l'APK en CI | Task 10 |
| CT-10-012 (repris) | Compilation iOS | CT-11-017 | `mobile-ios.yml` (manuel) | Task 11 |
