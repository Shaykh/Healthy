# Healthy.Compliance

Microservice de conformité de la plateforme Seneya (nom de code `Healthy`), créé à l'itération 12 pour deux usages : les **justificatifs de vérification** des professionnels et des établissements, et le **journal d'audit des actions administratives**. Les consentements, le journal d'accès du patient et le catalogue CMU (contrat déjà posé) sont livrés aux itérations 13 et 14.

## Structure

```text
Healthy.Compliance/
├── Healthy.Compliance.slnx
├── src/
│   ├── Healthy.Compliance.Api/             # Contrôleur des documents, configuration, health checks
│   ├── Healthy.Compliance.Application/     # Port IDocumentStore, commandes, requêtes, consommateurs d'audit
│   ├── Healthy.Compliance.Domain/          # VerificationDocument, AdminAuditEntry
│   └── Healthy.Compliance.Infrastructure/  # EF Core, PostgreSQL, adaptateur S3 (MinIO), simulateur, outbox
└── tests/                                  # Domain, Application, Infrastructure, Api, ArchitectureTests, IntegrationTests (Docker)
```

## Exécution

Port 5173 (HTTP) ; pile complète : `compliance-api`, port hôte 5173 (attend MinIO sain). Gateway : `/api/v1/documents`, corps limité à 12 Mio.

## API (`/api/v1/documents`)

| Opération | Politique | Règle |
| --- | --- | --- |
| `uploadVerificationDocument` | POL-140, `self`, `[Idempotent]` | dépôt multipart pour son profil (claim `professional_id`) ou pour un établissement qu'on administre ; sinon `404` |
| `listVerificationDocuments`, `getVerificationDocument` | POL-191 | le propriétaire, `verifier` ou `platform_admin` ; lien signé de 5 minutes ; **chaque lecture par un rôle de plateforme est écrite dans le journal d'audit** |

Fichiers : PDF, JPEG, PNG reconnus par leur signature (jamais l'extension ni le `Content-Type`), 10 Mo au plus (`compliance.file_too_large`, `compliance.unsupported_file_type`), nom assaini, clé d'objet aléatoire `documents/{guid}`.

## Stockage (D5)

Port `IDocumentStore` : adaptateur S3 (`AWSSDK.S3`, compatible MinIO) ou simulateur mémoire ; `DocumentStore:Provider` = `S3` (défaut) ou `Simulator` (refusé en `Production`). Configuration : `DocumentStore:ServiceUrl` (interne), `DocumentStore:PublicEndpoint` (adresse que le navigateur joint, base des liens signés), `AccessKey`, `SecretKey`, `BucketName` (`healthy-verification-documents`, privé, créé au démarrage), `ServerSideEncryptionKeyId`. Exploitation : [docs/RUNBOOKS.md](../docs/RUNBOOKS.md).

## Journal d'audit (D14)

Table `admin_audit_log`, **ajout seul** : la migration retire `UPDATE`, `DELETE` et `TRUNCATE` au rôle `healthy_app` (test sur base réelle). Alimentée de façon idempotente (`source_event_id`) par `staff.admin-action-recorded` et `directory.admin-action-recorded`, et directement par les lectures de justificatifs (`read-document`, `read-documents`). Requête de consultation : [docs/RUNBOOKS.md](../docs/RUNBOOKS.md).

## Événements

Publié : `compliance.verification-document-added` (identifiants seulement, jamais le nom du fichier). Consommés : `staff.admin-action-recorded`, `directory.admin-action-recorded`. Fiches : [catalogue](../docs/events/catalogue-evenements.md).

## Tests

```bash
dotnet test Healthy.Compliance/Healthy.Compliance.slnx --filter "Category!=Integration"
dotnet test Healthy.Compliance/Healthy.Compliance.slnx --filter "Category=Integration"   # Docker requis (WSL), PostGIS et MinIO
```
