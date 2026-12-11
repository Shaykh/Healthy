# Healthy.Staff

Microservice de gestion du personnel du système de gestion hospitalière Seneya (nom de code `Healthy`). Le personnel comprend les **membres médicaux** (médecins, infirmiers, techniciens…) et les **membres non médicaux** (réception, administration, maintenance…). Chaque membre a un type (`StaffType` : `Medical` ou `NonMedical`), un rôle, un numéro d'employé généré (`EMP-{année}-{numéro sur 5 chiffres}`, par exemple `EMP-2026-00001`), des coordonnées, un **service** d'affectation (`Department`, par exemple Urgences ou Chirurgie, obligatoire pour le personnel médical), des **spécialités** (personnel médical) et un **planning** hebdomadaire récurrent. Il publie un événement à la création et à la mise à jour d'un membre.

Une entrée de planning (`StaffScheduleEntry`) porte `DayOfWeek` (0 pour dimanche à 6 pour samedi), `StartTime` et `EndTime` ; l'heure de fin doit suivre l'heure de début.

## Itération 12 : professionnels, appartenances, invitations, actes

En plus de l'agrégat hérité `Staff` (`/api/staff`, inchangé, tables distinctes), le service porte les agrégats `Professional`, `Membership` et `Act` (tables `professionals`, `memberships`, `acts` ; RLS sur `memberships` et `acts`, `professionals` transverse). Il synchronise les claims Keycloak d'un professionnel (`professional_id`, `establishments`, `mfa_required`) par le client `healthy-staff-admin`.

**Routes `/api/v1` (18)** :

| Domaine | Opérations (politique) |
| --- | --- |
| Profil | `getMyProfessionalProfile`, `updateMyProfessionalProfile`, `submitProfessionalForVerification` (POL-140) |
| Vérification (back-office) | `verifyProfessional`, `rejectProfessional`, `listPendingProfessionalVerifications`, `getProfessionalForVerification` (POL-190) ; `suspendProfessional` (POL-192) |
| Support | `supportSearchProfessionals` (POL-193, consultation journalisée) |
| Membres | `listMembers`, `inviteMember`, `updateMemberRoles`, `revokeMembership` (POL-111) |
| Invitations | `getInvitation`, `acceptInvitation` (POL-140, `self`) |
| Actes | `listActs`, `createAct`, `updateAct` (POL-141, condition `own-agenda`) |

Règles : RG-010 (pièces exigées selon la profession), RG-011, RG-014, RG-016, RG-017 (au moins un `establishment_admin` actif), RG-018 (acte de 5 à 240 minutes, multiple de 5). Un acte n'est attribuable qu'à un praticien actif de l'établissement (`staff.act_professional_not_practitioner`). L'invitation expire au bout de 7 jours ; le jeton n'est conservé que par son empreinte SHA-256 et le lien est construit par `Invitations:BaseUrl` (`HEALTHY_INVITATIONS_BASE_URL` en pile complète, `http://localhost:4202/invitation` par défaut).

**Configuration propre** : `Keycloak:Admin:Provider` (`Http` par défaut ; `Simulator` pour les tests, refusé en `Production`), `Keycloak:Admin:ClientSecret` (variable `HEALTHY_KC_STAFF_ADMIN_SECRET`), `Invitations:BaseUrl`, `Redis:ConnectionString` (`[Idempotent]` sur `inviteMember`, `acceptInvitation`, `createAct`). Procédure de rejeu de la synchronisation : [docs/RUNBOOKS.md](../docs/RUNBOOKS.md).

## Structure

```text
Healthy.Staff/
├── Healthy.Staff.slnx
├── src/
│   ├── Healthy.Staff.Api/             # Contrôleur, configuration, health checks
│   ├── Healthy.Staff.Application/     # CQRS à décorateurs : commandes, requêtes, DTO, validateurs, handlers d'événements de domaine
│   ├── Healthy.Staff.Domain/          # Agrégat Staff, StaffType, StaffScheduleEntry, événements de domaine
│   └── Healthy.Staff.Infrastructure/  # EF Core, PostgreSQL, repository, outbox
└── tests/
    ├── Healthy.Staff.Domain.Tests/
    ├── Healthy.Staff.Application.Tests/
    ├── Healthy.Staff.Infrastructure.Tests/
    ├── Healthy.Staff.Api.Tests/
    ├── Healthy.Staff.ArchitectureTests/
    └── Healthy.Staff.IntegrationTests/   # Docker requis (Testcontainers)
```

Les conventions communes (pipeline CQRS à décorateurs, outbox, `Result` / `Error`) sont décrites dans le [README racine](../README.md) et dans `CLAUDE.md`.

## Exécution

```bash
dotnet run --project Healthy.Staff/src/Healthy.Staff.Api/Healthy.Staff.Api.csproj
```

| Accès | Adresse |
| --- | --- |
| HTTP | <http://localhost:5168> |
| HTTPS | <https://localhost:7010> |
| Swagger (environnement `Development` uniquement) | <http://localhost:5168/swagger> |
| Pile complète en conteneurs (`docker-compose.full.yml`) | port hôte 5168 (le conteneur écoute sur 8080) |

L'infrastructure (PostgreSQL, RabbitMQ) doit tourner : `docker compose up -d` à la racine du dépôt.

## Configuration

Fichier `src/Healthy.Staff.Api/appsettings.json` :

- `ConnectionStrings:DefaultConnection` : base PostgreSQL `HealthyStaff` (`localhost:5432` par défaut) ;
- `ConnectionStrings:RabbitMQ` et `RabbitMQ:ExchangeName` (`healthy.exchange`) : publication des événements ;
- `Authentication:Realms:Patients:Authority` et `Authentication:Realms:Professionals:Authority` (vides par défaut) et `Authentication:Audience` (`healthy-api`) : voir [docs/SECURITE.md](../docs/SECURITE.md), § 5.

Les autres sections (CORS, limitation de débit, OpenTelemetry, nouvelles tentatives applicatives, outbox) sont communes à toutes les API et décrites dans le [README racine](../README.md#configuration).

## Base de données et migrations

PostgreSQL, base `HealthyStaff`. Appliquer les migrations depuis `Healthy.Staff/src/Healthy.Staff.Api` :

```bash
dotnet ef database update --project ../Healthy.Staff.Infrastructure/Healthy.Staff.Infrastructure.csproj
```

La procédure pour tous les services (et le service `migrations` de la pile complète) est dans [docs/RUNBOOKS.md](../docs/RUNBOOKS.md#migrations-de-bases-de-données).

## API

Routes de `StaffController`, disponibles sous `/api/staff` et `/api/v1/staff`. Toutes exigent la politique `RequireReceptionistOrAbove` (rôles `admin`, `doctor`, `nurse`, `receptionist`) ; le catalogue des politiques est dans [docs/SECURITE.md](../docs/SECURITE.md), § 2.

| Méthode | Route | Description |
| --- | --- | --- |
| GET | `/api/staff/{id}` | Obtient un membre du personnel par identifiant |
| GET | `/api/staff` | Liste paginée (paramètres de requête facultatifs : `search`, `staffType` (0 pour `Medical`, 1 pour `NonMedical`), `role`, `page` à 1 par défaut, `pageSize` à 20 par défaut) |
| POST | `/api/staff` | Crée un membre du personnel |
| PUT | `/api/staff/{id}` | Met à jour un membre du personnel |
| DELETE | `/api/staff/{id}` | Suppression logique |

Champs d'un membre : `EmployeeNumber` (généré), `StaffType`, `FirstName`, `LastName`, `Role`, `Department`, `Specialties` (liste de chaînes), `Schedule` (liste d'entrées `dayOfWeek`, `startTime`, `endTime`), `Email`, `PhoneNumber`.

## Événements d'intégration

Le service publie les deux événements hérités ci-dessous, écrits dans l'outbox par les handlers d'événements de domaine (`IOutboxWriter`), et, depuis l'itération 12, `staff.professional-registered`, `-submitted`, `-verified`, `-rejected`, `-suspended`, `-verification-withdrawn`, `staff.member-invited`, `staff.membership-changed`, `staff.act-changed` et `staff.admin-action-recorded` (fiches au § 4 du catalogue, statut « Réalisé (itération 12) »). Il consomme `directory.establishment-created` (appartenance du créateur, RG-016), `compliance.verification-document-added` (RG-010), `referential-changed` de Directory (projection des professions et spécialités) et ses propres `staff.professional-registered`, `staff.membership-changed` (files `staff.identity-sync.<routing key>`) et `staff.professional-verified` (file `staff.practitioner-grant`). Le contrat (enveloppe, fiche de chaque événement, garanties) est le [catalogue des événements](../docs/events/catalogue-evenements.md), § 2.1 et § 4.

| Routing key | Déclencheur | Consommateurs |
| --- | --- | --- |
| `staff.staff.created` | Création d'un membre | aucun |
| `staff.staff.updated` | Mise à jour d'un membre | aucun |

## Tests

```bash
dotnet test Healthy.Staff/Healthy.Staff.slnx --filter "Category!=Integration"            # unitaires et architecture, sans Docker
dotnet test Healthy.Staff/Healthy.Staff.slnx --filter "FullyQualifiedName~ArchitectureTests"   # architecture seule
dotnet test Healthy.Staff/Healthy.Staff.slnx --filter "Category=Integration"             # Docker requis
```

Sur un poste Windows où Docker n'est disponible que sous WSL, voir la section « Tests » du [README racine](../README.md#tests).
