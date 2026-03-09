# Runbooks

Short procedures for common operations. For full setup and configuration see the [main README](../README.md).

---

## RabbitMQ

### Management UI

- **URL (local):** <http://localhost:15672>
- **Default credentials:** `guest` / `guest` (change in production; set via `RABBITMQ_DEFAULT_USER` / `RABBITMQ_DEFAULT_PASS` in Docker or your broker config.)
- **Docs:** [RabbitMQ Management](https://www.rabbitmq.com/management.html)

Use the UI to inspect queues, exchanges, connections, and message rates.

### List queues and exchanges (CLI)

From a host that can reach RabbitMQ (e.g. inside the container or with `rabbitmqctl` installed):

```bash
# List queues (name, message count, consumer count)
rabbitmqctl list_queues name messages consumers

# List exchanges
rabbitmqctl list_exchanges name type
```

### Inspect the dead-letter queue (DLQ)

Failed messages (after max retries) are sent to a **dead-letter queue** per consumer queue.

- **Dead-letter exchange:** `healthy.dlx`
- **DLQ naming:** main queue name + `.dlq` (e.g. `billing.appointment.completed.dlq`)

In the Management UI:

1. Open **Queues** and find the queue whose name ends with `.dlq`.
2. Click the queue → **Get messages** to inspect payload and headers.
3. Use the message body and headers to decide whether to fix and re-publish or discard.

### Re-publish a message from the DLQ

1. **Inspect** the message in the DLQ (Management UI → Queues → `<queuename>.dlq` → Get messages). Note the **routing key** and **payload** (and any headers if your consumers use them).
2. **Optional:** Fix or trim the payload if the failure was due to bad data.
3. **Publish back to the main flow:**
   - In the UI: go to **Exchanges** → `healthy.exchange` (or your configured `RabbitMQ:ExchangeName`).
   - Click **Publish message**.
   - Set **Payload** to the (possibly corrected) JSON body.
   - Set **Routing key** to the original routing key (e.g. `appointment.completed`).
   - **Properties** (optional): add `Content-Type: application/json` if your consumer expects it.
   - Publish.
4. **Remove the message from the DLQ** (Management UI: open the DLQ → **Purge messages** for the whole queue, or get/ack the single message after you have re-published it so it is not processed twice).

If you re-publish without removing from the DLQ, the message will be processed once from the main queue; you can purge or ack the copy in the DLQ to avoid confusion.

---

## Outbox processor

The outbox processor runs **inside each API process** that uses the outbox (Appointment, Billing, Patient, Staff, Inventory, MedicalRecords). It is a hosted service that polls the outbox table and publishes to RabbitMQ.

- **“Restart the outbox processor”** = restart the API host (e.g. restart the app, pod, or container). There is no separate process.
- **Config:** `OutboxProcessor` section: `BatchSize` (capped at 100), `IntervalSeconds`, `MaxPublishAttempts`. See [README – Outbox failure policy](../README.md#communication-between-services) and each API’s `appsettings.json`.

---

## Database migrations

Run EF Core migrations **per service** from the repository root. Use the same commands as in the [Quick start – Run migrations](../README.md#quick-start-first-time-setup):

```bash
cd Healthy.Patient/src/Healthy.Patient.Api && dotnet ef database update --project ../Healthy.Patient.Infrastructure/Healthy.Patient.Infrastructure.csproj && cd ../../..
cd Healthy.Staff/src/Healthy.Staff.Api && dotnet ef database update --project ../Healthy.Staff.Infrastructure/Healthy.Staff.Infrastructure.csproj && cd ../../..
cd Healthy.Billing/src/Healthy.Billing.Api && dotnet ef database update --project ../Healthy.Billing.Infrastructure/Healthy.Billing.Infrastructure.csproj && cd ../../..
cd Healthy.Inventory/src/Healthy.Inventory.Api && dotnet ef database update --project ../Healthy.Inventory.Infrastructure/Healthy.Inventory.Infrastructure.csproj && cd ../../..
cd Healthy.MedicalRecords/src/Healthy.MedicalRecords.Api && dotnet ef database update --project ../Healthy.MedicalRecords.Infrastructure/Healthy.MedicalRecords.Infrastructure.csproj && cd ../../..
cd Healthy.Appointment/src/Healthy.Appointment.Api && dotnet ef database update --project ../Healthy.Appointment.Infrastructure/Healthy.Appointment.Infrastructure.csproj && cd ../../..
cd Healthy.Notification/src/Healthy.Notification.Api && dotnet ef database update --project ../Healthy.Notification.Infrastructure/Healthy.Notification.Infrastructure.csproj && cd ../../..
```

Requires the EF Core tool: `dotnet tool install --global dotnet-ef`. Ensure the correct connection string (env or config) for the environment before running.

---

## Gateway health and timeouts

- **Health:** The Gateway’s `/health` endpoint aggregates backend health. If any backend is unhealthy, the Gateway returns **503**. See [README – Health and probes](../README.md#service-discovery-and-topology).
- **Timeouts:** To avoid slow or stuck backends holding connections, each cluster has an activity timeout and a connect timeout. See [Healthy.Gateway README – Timeouts](../Healthy.Gateway/README.md#timeouts-gateway--backends) and `ReverseProxy:Clusters:<id>:HttpRequest:ActivityTimeout`, `CircuitBreaker:ConnectTimeoutSeconds`.
