# Healthy.Payment

Service du **paiement en ligne** des rendez-vous (itération 17) : initiation, confirmation, remboursements, « Mes paiements », vue de l'établissement et supervision. **Simulateur d'agrégateur seul** derrière le port `IPaymentProvider` : aucun paiement réel n'est possible, et le simulateur est refusé en `Production`. Rédigé avec l'assistance d'une IA : à relire.

## Principes

- Il n'appelle aucun service : il reçoit d'Appointment ce qui est à payer (`appointment.payment-requested`) et répond par événements.
- **Un paiement n'est réussi qu'après une notification signée et la vérification auprès de l'agrégateur**, ou par le rattrapage (toutes les 2 minutes pendant 30 minutes, puis chaque heure pendant 24 heures ; au-delà, ouvert et signalé).
- Une fois la transaction `initiated` écrite, l'appel à l'agrégateur et l'enregistrement de sa réponse ne dépendent plus de la requête du client (30 secondes au plus chacun) ; la référence d'une notification signée sert à interroger l'agrégateur quand la transaction n'en a pas.
- Au plus une transaction ouverte et une réussie par rendez-vous ; un succès tardif sur une transaction `failed` la laisse `failed` et déclenche un remboursement intégral.
- Remboursements automatiques (annulation, paiement non appliqué) ou manuels par l'établissement, plafonnés au montant payé ; trois essais, puis alerte. Le motif saisi n'est jamais publié ni journalisé.
- **Supervision `success_not_applied`** : argent encaissé, reste à rembourser, et soit le rendez-vous a déclaré le paiement inapplicable, soit il ne l'a pas confirmé 15 minutes après le succès (jauge `healthy.payment.success_not_applied` ; [RUNBOOKS](../docs/RUNBOOKS.md)).
- Le numéro payeur n'est conservé que masqué ; aucune donnée de carte. L'empreinte d'idempotence du corps est un HMAC dont la clé est dérivée du secret de notification : elle ne permet pas de retrouver le numéro par essais.

## Isolation

Tables sous RLS par établissement ou par patient (personnes à charge par la projection `guardianships`), journal `PaymentEvents` en ajout seul. Deux contextes EF : `PaymentDbContext` et `PaymentSystemDbContext`. La portée système est en lecture seule, à motifs fermés (`OwnershipCheck`, `NotificationLookup`, `Reconciliation`, `RefundFollowUp`, `AccountDeletion`, `PaymentSystemAccessArchitectureTests`). La supervision lit des vues sans nom de patient par le rôle `healthy_payment_system`.

## API

Contrat : [openapi.yaml](../docs/api-reference/openapi.yaml) (`x-service: Payment`) ; codes `payment.*` : [spécifications du paiement](../docs/cadrage/HEALTHY-Specifications-Fonctionnelles-Paiement.md).

| Méthode | Route | Politique | Description |
| --- | --- | --- | --- |
| POST | `/api/v1/payments` | POL-160 | initier (`Idempotency-Key`) |
| GET | `/api/v1/payments` | POL-162 | paiements de l'établissement actif |
| GET | `/api/v1/payments/mine` | POL-120 | « Mes paiements » |
| GET | `/api/v1/payments/{paymentId}` | POL-161 | détail, champs selon l'appelant |
| POST | `/api/v1/payments/{paymentId}/refunds` | POL-162 | remboursement manuel (`Idempotency-Key`, motif obligatoire) |
| POST | `/api/v1/payments/webhooks/{provider}` | POL-101, anonyme | notification signée (`X-Payment-Signature`, `X-Payment-Timestamp`, fenêtre de 5 minutes) |
| GET | `/api/v1/admin/payments`, `/{paymentId}` | POL-192 | supervision ; la consultation d'un détail est journalisée |

## Événements

Publie `payment.succeeded`, `payment.failed`, `payment.refunded` et `payment.admin-action-recorded`. Consomme `appointment.payment-requested`, `appointment.booked` (réservations en ligne : date d'application du paiement), `appointment.cancelled.v2`, `appointment.payment-unapplied`, `patient.account-deleted` et `patient.dependent-*`. Fiches : [catalogue](../docs/events/catalogue-evenements.md).

## Configuration

- `ConnectionStrings:DefaultConnection` (`healthy_app`), `ConnectionStrings:PaymentSystem` (`healthy_payment_system`), `ConnectionStrings:RabbitMQ` ;
- `Payment:Provider` (`Simulator`), `Payment:Webhook:Secret` (obligatoire ; en `Production`, ni la valeur par défaut ni moins de 32 caractères), `Payment:AllowedRedirectHosts` ;
- `Payment:Simulator:NotificationUrl`, `CheckoutBaseUrl`, `SuccessDelaySeconds` (5), `LateSuccessDelaySeconds` (960), `RefundDelaySeconds` (5) ;
- `Payment:Maintenance:Enabled` et `IntervalSeconds` (15) : tâche de fond (rattrapage, remboursements).

Scénarios du simulateur, selon les deux derniers chiffres du numéro payeur : `01` refus, `02` sans réponse, `03` succès tardif, `04` remboursement refusé, `05` notification perdue ; tout autre numéro, et la carte, réussissent.

## Exécution et migrations

```bash
dotnet run --project Healthy.Payment/src/Healthy.Payment.Api/Healthy.Payment.Api.csproj   # http://localhost:5174
cd Healthy.Payment/src/Healthy.Payment.Api
dotnet ef database update --project ../Healthy.Payment.Infrastructure/Healthy.Payment.Infrastructure.csproj --context PaymentDbContext
```

Créer la base `HealthyPayment` et le rôle `healthy_payment_system` **avant** la migration sur un PostgreSQL déjà initialisé : [RUNBOOKS](../docs/RUNBOOKS.md), « Paiement en ligne (itération 17) » (réglages, secrets, rattrapages, incidents).

## Tests

```bash
dotnet test Healthy.Payment/Healthy.Payment.slnx --filter "Category!=Integration"
dotnet test Healthy.Payment/Healthy.Payment.slnx --filter "Category=Integration"   # Docker requis (WSL)
```
