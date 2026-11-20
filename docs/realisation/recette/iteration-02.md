# Cahier de recette - Iteration 02 : Idempotence des consommateurs

Périmètre : défauts 2.1 à 2.5 du chantier 2, dette 7.2 à 7.4 du store EF, tests 5.B.7 et 5.B.8. Plan : [planning/iteration-02-idempotence-consommateurs.md](../../../planning/iteration-02-idempotence-consommateurs.md). Contrat : [catalogue des événements](../../events/catalogue-evenements.md) (§2.3, §3.3, §5).

Statut de la campagne : **close avec réserve** (20/11/2026). Les tests automatisés CT-02-001 à CT-02-006 sont **verts en local** (sous WSL, rejoués après la revue 1) ; CT-02-007 (manuel) n'est **pas joué**, réserve acceptée par l'utilisateur. La CI n'a pas encore été exécutée (aucune PR). Voir la [note de l'itération](../implementation-notes/iteration-02.md).

## Prérequis de l'environnement de recette

1. Poste Windows avec .NET SDK 10 ; Docker disponible **sous WSL uniquement** (Ubuntu), avec le SDK exigé par `global.json` (10.0.403) installé sous WSL : voir les prérequis du [cahier de l'itération 01](iteration-01.md).
2. Copie du dépôt sous WSL, hors `/mnt/c`, sans `bin` ni `obj` :

   ```powershell
   wsl bash -lc 'rsync -a --delete --exclude bin --exclude obj /mnt/c/Cheick/healthy/ ~/hs-it/'
   ```

3. Tests automatisés d'intégration (Testcontainers : PostgreSQL et RabbitMQ éphémères, aucun état à préparer ; les services démarrent dans le test via `WebApplicationFactory`) :

   ```powershell
   wsl bash -lc 'cd ~/hs-it && dotnet test Healthy.Billing/Healthy.Billing.slnx --filter "Category=Integration"'
   wsl bash -lc 'cd ~/hs-it && dotnet test Healthy.MedicalRecords/Healthy.MedicalRecords.slnx --filter "Category=Integration"'
   wsl bash -lc 'cd ~/hs-it && dotnet test Healthy.Notification/Healthy.Notification.slnx --filter "Category=Integration"'
   wsl bash -lc 'cd ~/hs-it && dotnet test Healthy.Shared/Healthy.Shared.slnx --filter "Category=Integration"'
   ```

4. Tests unitaires (Windows), sans Docker :

   ```powershell
   foreach ($s in git ls-files '*.slnx' | ? { $_ -notin 'healthy.slnx','Healthy.E2E/Healthy.E2E.slnx' }) { dotnet test $s --filter "Category!=Integration" }
   ```

5. Cas manuel (CT-02-007) : environnement local complet (`docker compose up -d` : PostgreSQL, RabbitMQ, Redis, Keycloak sous WSL), migrations appliquées pour Appointment, Billing et Notification (`dotnet ef database update`, voir [RUNBOOKS](../../RUNBOOKS.md)), services Appointment, Billing et Notification démarrés, console RabbitMQ sur `http://localhost:15672` (`guest` / `guest`). Les API exigent un jeton Keycloak (voir les réserves de CT-01-006 pour l'itération 01) : prévoir un utilisateur de test avec les rôles nécessaires.

## Cas de test

| CT | Cas | Défaut | Type | Test automatisé |
| --- | --- | --- | --- | --- |
| CT-02-001 | `appointment.completed` livré 2 fois avec deux `MessageId` différents : 1 facture | 2.3 | Auto | `Healthy.Billing.IntegrationTests` : `AppointmentCompletedIdempotencyTests.Given_SameEventDeliveredTwiceWithDifferentMessageIds_When_Consumed_Then_SingleInvoice` |
| CT-02-002 | Facture émise puis événement rejoué : pas de nouveau brouillon | 2.3 | Auto | `AppointmentCompletedIdempotencyTests.Given_InvoiceAlreadyIssued_When_EventReplayed_Then_NoNewDraft` |
| CT-02-003 | `patient.created` livré 2 fois : 1 dossier « Registration » | 2.1 | Auto | `Healthy.MedicalRecords.IntegrationTests` : `PatientCreatedIdempotencyTests.Given_SameEventDeliveredTwiceWithDifferentMessageIds_When_Consumed_Then_SingleRegistrationRecord` |
| CT-02-004 | Notification : chaque événement (8 abonnements) livré 2 fois : 1 notification | 2.5 | Auto | `Healthy.Notification.IntegrationTests` : `NotificationIdempotencyTests.Given_SameEventDeliveredTwiceWithDifferentMessageIds_When_Consumed_Then_SingleNotification` (`Theory`, 8 cas) |
| CT-02-005 | Échec de validation du handler : DLQ directe, sans retry (Billing, MedicalRecords) | 2.4 | Auto | `AppointmentCompletedIdempotencyTests.Given_ValidationFailure_When_Consumed_Then_MessageGoesStraightToDlqWithoutRetry` ; `PatientCreatedIdempotencyTests.Given_ValidationFailure_When_Consumed_Then_MessageGoesStraightToDlqWithoutRetry` |
| CT-02-006 | Redémarrage du service entre deux livraisons du même message : le message n'est pas retraité (store durable ; la ligne métier est supprimée entre les deux livraisons pour que la clé métier ne puisse pas masquer un store non durable, REV-02-002) | 2.2 | Auto | `…Given_ServiceRestartedBetweenTwoDeliveries_When_SameMessageRedelivered_Then_NotReprocessed` dans les trois projets |
| CT-02-007 | Parcours réel : terminer un rendez-vous dans Swagger Appointment : brouillon visible dans Billing et notification créée | 2.3, 2.5 | Manuel | Swagger Appointment, Billing, Notification |

Tests de l'itération rattachés aux défauts de la dette 7.2 à 7.4 et à 5.B.7 (store EF, tâche 5) : `Healthy.Shared.Infrastructure.IntegrationTests` (claim concurrent, claim expiré, prolongation « traité ») et tests unitaires de `AddIntegrationEventConsumer` (D7) ; 5.B.8 (flux inter-services) est couvert par CT-02-001 et CT-02-003.

## Détail

### CT-02-001 à CT-02-006 (automatisés)

Exécuter les commandes des prérequis 3 et 4. Critère : le test nommé est vert. Principe commun : l'API réelle du service démarre dans le test (`WebApplicationFactory`) sur une base PostgreSQL migrée et un exchange RabbitMQ unique (jamais `healthy.exchange`) ; le test publie des messages bruts au format producteur (même charge, donc même `EventId`) avec deux `MessageId` différents (CT-02-001, 003, 004) ou le même `MessageId` avant et après un redémarrage du service (CT-02-006) ; il attend l'acquittement du consommateur (15 s) puis vérifie la base du service.

Avant correctif (au point d'arrêt 1), les tests de doublon et d'échec définitif sont rouges (sorties consignées dans la [note de l'itération](../implementation-notes/iteration-02.md)) ; CT-02-001 et CT-02-006 de Billing sont des tests de caractérisation (verts dès l'écriture : le pré-contrôle sur les brouillons et le store durable existent déjà).

### CT-02-007 (manuel)

1. Créer un patient, un membre du personnel et un rendez-vous (Swagger Appointment), puis le confirmer.
2. Terminer le rendez-vous : `POST /api/v1/appointments/{id}/complete` (Swagger Appointment).
3. Attendu côté Billing (`GET /api/v1/invoices`, filtré sur le patient) : **une** facture brouillon liée à l'`AppointmentId`.
4. Attendu côté Notification (`GET /api/v1/notifications`, cible le patient) : **une** notification « rendez-vous terminé ».
5. Console RabbitMQ : les files `billing.appointment.completed` et `notification.appointment.completed` sont vides ; leurs DLQ aussi.
6. Rejouer l'événement (copier le corps et le `MessageId` d'un message publié, republier sur l'exchange avec la clé `appointment.completed`) : aucun second effet (une facture, une notification).

## Synthèse de campagne

Campagne du 20/11/2026 sur le poste de développement (unitaires sous Windows, intégration sous WSL : copie `rsync` dans `~/hs-it`, Docker et Testcontainers). Résultat en CI : à constater après commit.

| CT | Résultat | Date | Observations |
| --- | --- | --- | --- |
| CT-02-001 | OK (local) | 20/11/2026 | Billing : 5 tests d'intégration verts (CT-02-001, 002, 005, 006 et la course `CreateInvoiceConcurrencyTests`) ; caractérisation devenue preuve de D6 |
| CT-02-002 | OK (local) | 20/11/2026 | Index `IX_Invoices_AppointmentId_Unique` (tous statuts) et pré-contrôle `GetByAppointmentIdAsync` |
| CT-02-003 | OK (local) | 20/11/2026 | MedicalRecords : 4 tests d'intégration verts (CT-02-003, 005, 006 et la course) ; index `IX_MedicalRecords_PatientId_Registration_Unique` |
| CT-02-004 | OK (local) | 20/11/2026 | Notification : 10 tests d'intégration verts (8 cas, CT-02-006 et la course `NotificationConcurrencyTests`) ; `SourceEventId` et index unique |
| CT-02-005 | OK (local) | 20/11/2026 | Billing et MedicalRecords : DLQ directe sans retry ; sans objet pour Notification (aucun chemin `Validation`) |
| CT-02-006 | OK (local) | 20/11/2026 | Store durable `ProcessedMessageStoreEfCore` dans les trois services. Test renforcé le 20/11/2026 (REV-02-002), **rejoué sous WSL le 20/11/2026 : OK** ; il échoue bien quand le store en mémoire remplace le store durable |
| CT-02-007 | Non joué (réserve acceptée) | 20/11/2026 | Manuel : réserve acceptée par l'utilisateur à la clôture ; migrations de l'itération appliquées en local, sauf `ProcessedMessageStatus` |

**Décision de campagne** (20/11/2026) : CT-02-001 à 006 conformes en local ; **campagne close avec réserve** : CT-02-007 non joué (accepté par l'utilisateur). Le résultat en CI reste à constater sur la PR vers `develop`.
