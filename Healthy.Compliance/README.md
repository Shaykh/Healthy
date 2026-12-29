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

Table `admin_audit_log`, **ajout seul** : la migration retire `UPDATE`, `DELETE` et `TRUNCATE` au rôle `healthy_app` (test sur base réelle). Alimentée de façon idempotente (`source_event_id`) par `staff.admin-action-recorded`, `directory.admin-action-recorded`, `patient.admin-action-recorded`, `payment.admin-action-recorded` et `appointment.admin-action-recorded`, et directement par les lectures de justificatifs (`read-document`, `read-documents`). Requête de consultation : [docs/RUNBOOKS.md](../docs/RUNBOOKS.md).

## Consentements (itération 13, D4, D5)

Table `consents` (transverse au patient, **RLS `patient_isolation`** par `app.patient_id`, étendue aux personnes à charge par la projection `guardianships`), un consentement par version de texte ; le retrait conserve la ligne, le rétablissement en crée une nouvelle (index unique sur le consentement actif d'une nature). Routes : `getConsentRequirements` (anonyme), `listMyConsents` (`consentsComplete`, RG-009), `grantConsent` (`Idempotency-Key`), `revokeConsent`. Textes et versions en vigueur : `Consents:CurrentVersions` (liste de `Kind`, `Version`, `Required`, `Text` ; textes provisoires `2026-12` dans `appsettings.json`) ; toute autre version : `400` `compliance.unknown_consent_version`. Pour une personne à charge, seul un **représentant légal** accorde ou retire (`403` `compliance.consent_requires_legal_representative` pour un aidant, `404` hors portée). Les consentements sont conservés après `patient.account-deleted` (preuve, RG-007 : événement non consommé).

La projection `guardianships` (table par service, code générique dans `Healthy.Shared.Infrastructure.Guardianships`) est alimentée de façon idempotente et insensible à l'ordre par `patient.dependent-added`, `-guardian-added`, `-updated` et `-removed` (pierre tombale du retrait) ; `IGuardianshipReader` la lit (`IsGuardianAsync`, `IsLegalRepresentativeAsync`).

## Catalogue de couverture CMU (itération 14, D9, US-028)

Tables `coverage_catalog_versions` (source, date de référence, date d'import, auteur ; ajout seul, la plus récente est en vigueur) et `coverage_catalog_services` (prestations couvertes, part restant à la charge, établissements conventionnés), sans RLS (données publiques). Routes (`/api/v1`) : `adminImportCoverageCatalog` (`PUT /admin/coverage/catalog`, POL-192, `[Idempotent]`, `400` `compliance.invalid_coverage_catalog`, remplacement atomique par une nouvelle version), `listCoverageCatalogVersions` (`GET /admin/coverage/catalog/versions`, `platform_admin`) et `getCoverageCatalog` (`GET /coverage/catalog`, anonyme, `404` `compliance.coverage_catalog_missing` avant tout import). L'import écrit dans une seule transaction la version, la ligne `import-coverage-catalog` du journal d'audit et l'événement `compliance.coverage-catalog-imported` (identifiants des établissements conventionnés). Information **déclarative** : aucune convention avec la CNAM, jeu de recette fictif ; procédure : [docs/RUNBOOKS.md](../docs/RUNBOOKS.md).

## Événements

Publiés : `compliance.verification-document-added` (identifiants seulement, jamais le nom du fichier), `compliance.consent-granted` et `compliance.consent-revoked` (identifiants, nature et version), `compliance.coverage-catalog-imported`. Consommés : `staff.admin-action-recorded`, `directory.admin-action-recorded`, `patient.admin-action-recorded`, `payment.admin-action-recorded`, `appointment.admin-action-recorded` (journal d'audit) et `patient.dependent-*` (projection `guardianships`). Fiches : [catalogue](../docs/events/catalogue-evenements.md).

## Tests

```bash
dotnet test Healthy.Compliance/Healthy.Compliance.slnx --filter "Category!=Integration"
dotnet test Healthy.Compliance/Healthy.Compliance.slnx --filter "Category=Integration"   # Docker requis (WSL), PostGIS et MinIO
```
