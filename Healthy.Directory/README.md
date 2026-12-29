# Healthy.Directory

Microservice de l'annuaire de la plateforme Seneya (nom de code `Healthy`), créé à l'itération 12 : **établissements** (brouillon, vérification, publication, suspension), **sites** géolocalisés, **paramètres d'établissement versionnés** (US-019) et **référentiels** (communes, quartiers, professions, spécialités). Depuis l'itération 14 : **recherche publique** (`searchDirectory`) et **fiches publiques** de praticiens et d'établissements, servies à partir d'une projection de recherche.

## Structure

```text
Healthy.Directory/
├── Healthy.Directory.slnx
├── src/
│   ├── Healthy.Directory.Api/             # Contrôleurs, configuration, health checks
│   ├── Healthy.Directory.Application/     # Commandes, requêtes, validateurs, consommateurs d'événements
│   ├── Healthy.Directory.Domain/          # Establishment, Site, EstablishmentSettings (bornes), référentiels
│   └── Healthy.Directory.Infrastructure/  # EF Core, PostgreSQL/PostGIS, RLS, outbox, données initiales
└── tests/                                 # Domain, Application, Infrastructure, Api, ArchitectureTests, IntegrationTests (Docker)
```

Conventions communes : [README racine](../README.md) et `CLAUDE.md`.

## Exécution

Port 5172 (HTTP) ; pile complète : `directory-api`, port hôte 5172. L'infrastructure (PostGIS, RabbitMQ) doit tourner : `docker compose up -d`.

## API (19 opérations servies, `/api/v1`)

| Domaine | Opérations (politique) |
| --- | --- |
| Établissements | `createEstablishment` (`[Idempotent]`), `getMyEstablishments` (POL-110) ; `getEstablishment`, `updateEstablishment`, `submitEstablishmentForVerification` (POL-111) |
| Sites | `listSites`, `addSite` (`[Idempotent]`) (POL-111) ; commune seule acceptée, position facultative |
| Paramètres | `getEstablishmentSettings`, `updateEstablishmentSettings` (POL-111) : bornes 7 à 180 jours, 0 à 72 h, `directory.setting_out_of_bounds` hors bornes ; chaque modification crée une version |
| Vérification | `verifyEstablishment`, `rejectEstablishment` (motif obligatoire), `listPendingEstablishmentVerifications`, `getEstablishmentForVerification` (POL-190) ; `suspendEstablishment` (POL-192) |
| Référentiels | `listReferentials` (public), `upsertReferential` (POL-192) |
| Annuaire public (itération 14) | `searchDirectory` (`GET /directory/search`), `getProfessionalPublicProfile` (`/directory/professionals/{id}`), `getEstablishmentPublicProfile` (`/directory/establishments/{id}`) : anonymes (POL-100), `404` `directory.not_found` pour une fiche non publiée, `400` `directory.invalid_search` |

Recherche (D3 à D6) : filtres de RG-024 (spécialité, commune, quartier, position et rayon de 1 à 50 km avec 5 par défaut, prix maximal, CMU, mode, genre, disponible avant), tri `availability` (défaut), `distance` ou `fee`, résultats **regroupés par praticien**, 20 par page, `fields` pour les données réduites ; `sponsored` toujours `false` (H4). `next_available_at` n'a pas de producteur avant l'itération 15 : le tri par disponibilité retombe sur la distance puis le nom. Seuil de similarité du texte : `Directory:Search:SimilarityThreshold` (0,5).

Cycle de vie : brouillon ou refusé, `pending_verification` (RG-012 : un site complet puis l'autorisation déposée ; codes `directory.missing_site`, `directory.missing_authorisation`), `verified` ou `rejected`, `published` dès qu'un praticien vérifié est membre actif (RG-013, `publicationBlockers` explique l'attente), `suspended` (levée par `verifyEstablishment`).

## Données et isolation

Base `HealthyDirectory` (extensions `postgis`, `unaccent`, `pg_trgm` ; `Sites.Location` en `geography(Point,4326)`, index GiST). RLS forcée (`establishment_isolation`) sur les tables d'établissement ; référentiels transverses. Un **rôle système** `healthy_directory_system` (chaîne `ConnectionStrings:DirectorySystem`) ne lit que trois vues sans donnée personnelle (`pending_establishment_verifications`, `practitioner_establishments`, `admin_establishment_search`), signalé par un test d'architecture. **Projection de recherche** (itération 14) : `SearchEntries` (une ligne par praticien et site, une par établissement et site, publiés ; colonnes publiques seulement, `search_vector` français sans accents, index trigrammes, GiST sur la position) et `PublicActs` (actes publiés) sont **hors RLS**, exception figée par `PublicTablesArchitectureTests`. Recalcul complet par clé (établissement ou praticien), idempotent ; reconstruction : `dotnet Healthy.Directory.Api.dll rebuild-search` ([docs/RUNBOOKS.md](../docs/RUNBOOKS.md)). Données initiales (`Seed/referentials.json`) : 13 communes d'Abidjan, 10 professions, 22 spécialités ; les quartiers principaux des communes sont amorcés par la migration `SeedNeighbourhoods` (D7).

## Événements

Publiés (outbox) : `directory.establishment-created`, `-submitted`, `-verified`, `-rejected`, `-suspended`, `-settings-changed`, `directory.referential-changed`, `directory.admin-action-recorded`, **`directory.listing-changed`** (nom ou publication d'une fiche, consommé par Patient). Consommés : `staff.professional-profile-changed`, `staff.act-changed`, `appointment.slots-changed`, `compliance.coverage-catalog-imported`, `staff.membership-changed`, `staff.professional-verified`, `staff.professional-suspended`, `staff.professional-verification-withdrawn`, `compliance.verification-document-added`. Fiches : [catalogue](../docs/events/catalogue-evenements.md), § 4 et § 6.

Rattrapage (itération 17) : `dotnet Healthy.Directory.Api.dll publish-settings` republie `directory.establishment-settings-changed` (dont `DepositPercent`) sous le numéro de version courant ; voir le [RUNBOOKS](../docs/RUNBOOKS.md).

## Tests

```bash
dotnet test Healthy.Directory/Healthy.Directory.slnx --filter "Category!=Integration"
dotnet test Healthy.Directory/Healthy.Directory.slnx --filter "Category=Integration"   # Docker requis (WSL), image PostGIS
```
