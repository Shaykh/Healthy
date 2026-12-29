# SENEYA – Guide de conception technique

- **Statut** : phase 2 du cadrage, validé le 02/12/2026.
- **Portée** : conventions de code de la plateforme, par couche. Elles **prolongent** celles des itérations 00 à 08 (résumées dans [`CLAUDE.md`](../../CLAUDE.md) et le [README](../../README.md)) ; en cas de conflit, ce guide prime pour le code nouveau, et l'écart est consigné dans la note de réalisation.
- **Références** : [DAT](HEALTHY-Architecture-Technique.md), [sécurité](HEALTHY-Securite.md), [`openapi.yaml`](../api-reference/openapi.yaml), [catalogue d'événements](../events/catalogue-evenements.md), [charte Vitalité](../../Healthy.DesignSystem/README.md).

## Sommaire

- [Partie A – Back-end .NET](#partie-a--back-end-net)
- [Partie B – Web Angular](#partie-b--web-angular)
- [Partie C – Mobile .NET MAUI](#partie-c--mobile-net-maui)
- [Partie D – Transverse](#partie-d--transverse)

---

## Partie A – Back-end .NET

### A.1 Organisation et dépendances

- Clean Architecture par service : `Domain` ← `Application` ← `Infrastructure`, `Api` (existant). Le domaine ne dépend d'aucun paquet d'infrastructure ; l'application ne référence ni EF Core ni ASP.NET Core.
- Règles vérifiées par les projets `*.ArchitectureTests` (NetArchTest). **Nouvelles règles partagées** dans `Healthy.Shared.Testing/Architecture/` :
  - toute entité d'un service multi-établissements implémente `IEstablishmentScoped` (liste d'exceptions explicite) ;
  - aucun type de `Infrastructure` n'utilise un rôle de base contournant la RLS, sauf ceux listés dans `RlsBypassAllowList` ;
  - aucune classe de `Api` n'injecte directement un `DbContext`.
- Bibliothèques : celles déjà retenues (FluentValidation, Polly, Asp.Versioning, Npgsql, NetArchTest, xUnit, Shouldly, Moq, Testcontainers). Nouvelles, sous licence libre : `NetTopologySuite` et `Npgsql.EntityFrameworkCore.PostgreSQL.NetTopologySuite` (PostGIS), `AWSSDK.S3` ou `Minio` (stockage objet), `VaultSharp` (client OpenBao, compatible API Vault).

### A.2 Nommage

| Élément | Convention | Exemple |
| --- | --- | --- |
| Commande | Verbe à l'impératif + objet + `Command` | `BookAppointmentCommand` |
| Requête | `Get`/`Search` + objet + `Query` | `SearchDirectoryQuery` |
| Événement de domaine | Objet + participe passé + `DomainEvent` | `AppointmentBookedDomainEvent` |
| Événement d'intégration | Objet + participe passé + `IntegrationEvent` ; routing key `<domaine>.<objet>-<action>` | `AppointmentBookedIntegrationEvent`, `appointment.booked` |
| Code d'erreur stable | `<domaine>.<raison>` en snake_case | `appointment.slot_unavailable` |
| Politique | Constante `Policies.<Nom>` + identifiant `POL-1xx` | `Policies.BookAppointment` (POL-120) |
| Tests | `Given_When_Then` (existant) | `Given_HeldSlot_When_SecondBooking_Then_Conflict` |

Langue : noms de code, journaux et messages d'exception en anglais ; commentaires XML et documentation en français (existant).

### A.3 Domaine

- Agrégats petits, invariants dans les méthodes, constructeurs privés + fabriques renvoyant `Result<T>`.
- Montants : value object `MoneyXof` (entier, jamais de `decimal` à virgule pour le franc CFA), existant à étendre depuis `MonetaryRules`.
- Numéro de téléphone : value object `PhoneNumber` normalisé E.164 (`+225` et 10 chiffres).
- Statuts : value objects à transitions explicites ; toute transition illégale renvoie une erreur `<domaine>.invalid_transition`.

```csharp
public sealed class Appointment : AggregateRoot, IEstablishmentScoped
{
    public Guid EstablishmentId { get; private set; }
    public AppointmentStatus Status { get; private set; } = AppointmentStatus.PendingPayment;

    public Result Confirm(DateTimeOffset now)
    {
        if (Status != AppointmentStatus.PendingPayment && Status != AppointmentStatus.Pending)
            return Result.Failure(AppointmentErrors.InvalidTransition(Status, AppointmentStatus.Confirmed));

        Status = AppointmentStatus.Confirmed;
        RaiseDomainEvent(new AppointmentBookedDomainEvent(Id, EstablishmentId, now));
        return Result.Success();
    }
}
```

### A.4 Application : CQRS à décorateurs

- Abstractions existantes de `Healthy.Shared.Application.Cqrs`, pipeline Logging → Validation → Retry (commandes). Handlers injectés sous la forme à arité 2 et en `[FromServices]` ; test `FromServicesResolutionTests` par API (existant).
- **Contrôle ABAC dans le handler**, après chargement de la ressource (voir [sécurité](HEALTHY-Securite.md), § 5) :

```csharp
internal sealed class GetAppointmentByIdQueryHandler(
    IAppointmentRepository repository,
    IAccessGuard guard)
    : IQueryHandler<GetAppointmentByIdQuery, Result<AppointmentResponse>>
{
    public async Task<Result<AppointmentResponse>> HandleAsync(
        GetAppointmentByIdQuery query, CancellationToken cancellationToken)
    {
        var appointment = await repository.GetByIdAsync(query.Id, cancellationToken);
        if (appointment is null)
            return AppointmentErrors.NotFound(query.Id);

        // Le patient concerné, son responsable légal ou un membre de l'établissement.
        var access = guard.CanReadAppointment(appointment.PatientId, appointment.EstablishmentId);
        if (access.IsFailure)
            return AppointmentErrors.NotFound(query.Id); // 404 plutôt que 403 : ne pas révéler l'existence

        return appointment.ToResponse();
    }
}
```

### A.5 Erreurs et format problem+json

L'`Error` existant porte une catégorie (`NotFound`, `Conflict`, `Validation`…) traduite en statut HTTP par `ErrorResultExtensions`. **Évolution** : il porte en plus un **code stable** (`appointment.slot_unavailable`), exposé dans l'extension `code` ; la catégorie passe dans l'extension `category`. Les clients traduisent à partir du code stable, jamais à partir du texte. **Migration en une fois** (décision C11) dans l'itération du socle : tous les services et le Dashboard passent au nouveau format dans le même lot.

```json
{
  "type": "https://healthy.ci/problems/appointment.slot_unavailable",
  "title": "Conflict",
  "status": 409,
  "detail": "The selected slot is no longer available.",
  "code": "appointment.slot_unavailable",
  "category": "Conflict",
  "correlationId": "4f1c…"
}
```

Les erreurs de validation gardent `errors` (champ → messages) ; aucun détail interne (pile, SQL) n'est renvoyé.

### A.6 Conventions d'API

| Sujet | Règle |
| --- | --- |
| Routes | `/api/v1/<ressource-au-pluriel>` en kebab-case ; actions métier en sous-ressource verbale : `POST /appointments/{id}/cancel` (existant) |
| Pagination | `page` (à partir de 1) et `pageSize` (défaut 20, max 100), réponse `PagedResult<T>` (existant) ; tri par `sort=champ,-autre` |
| Champs partiels | `fields=id,name,nextAvailableAt` sur les listes destinées au mobile (P7) |
| Idempotence | En-tête `Idempotency-Key` obligatoire sur les `POST` de création et de paiement ; conservé 24 h |
| Concurrence | `ETag` / `If-Match` sur les modifications d'agrégats éditables (version EF Core) ; `412` en cas de conflit |
| Dates | ISO 8601 avec fuseau ; stockage UTC ; affichage en heure d'Abidjan (UTC+0, sans heure d'été) |
| Montants | Entiers en XOF, champ suffixé `Xof` : `feeXof` ; affichés « FCFA » à l'utilisateur, avec séparateur de milliers |
| Contrat | Chaque opération a un `operationId` stable et une extension `x-policy` ; un test de couverture compare les routes exposées à `openapi.yaml` |

### A.7 Autorisation

- Endpoint : `[Authorize(Policy = Policies.X)]` sur chaque action (jamais seulement sur la classe si les actions diffèrent).
- Établissement : `EstablishmentContextMiddleware` (Shared) sur toutes les API ; une action qui exige un établissement actif porte `[RequireEstablishment]`.
- Ressource : `IAccessGuard` dans le handler (A.4).
- Tests : une classe `<Controller>AuthorizationTests` par contrôleur, qui parcourt la matrice de [sécurité](HEALTHY-Securite.md) (existant pour les 7 services).

### A.8 Persistance et migrations

- EF Core, une configuration `IEntityTypeConfiguration<T>` par entité ; filtres globaux posés automatiquement pour `IEstablishmentScoped` dans le `DbContext` de base.
- Politique RLS créée **dans la migration** qui crée la table (SQL brut via `migrationBuilder.Sql`), et test d'intégration associé.
- Index nommés explicitement ; aucune migration destructive sans étape de transition (ajout, copie, bascule, suppression dans une itération suivante).
- Requêtes de lecture : `AsNoTracking()`, projections directes vers les DTO.

```csharp
public sealed class SiteConfiguration : IEntityTypeConfiguration<Site>
{
    public void Configure(EntityTypeBuilder<Site> builder)
    {
        builder.ToTable("sites");
        builder.Property(s => s.Location).HasColumnType("geography (point)");
        builder.HasIndex(s => s.Location).HasMethod("gist").HasDatabaseName("ix_sites_location");
        builder.HasIndex(s => s.EstablishmentId).HasDatabaseName("ix_sites_establishment_id");
    }
}
```

### A.9 Événements et outbox

- Règles existantes : gestionnaire d'événement de domaine → `IOutboxWriter` ; options JSON partagées `IntegrationEventJson.Options` ; consommateurs idempotents.
- Tout nouvel événement : entrée au catalogue **avant** le code, champs `EventVersion`, `Producer`, `EstablishmentId`, `DataClassification` renseignés ; test de contrat qui sérialise un exemple et le compare au catalogue.
- Un événement classé `health` ne transporte que des identifiants.

### A.10 Résilience, journalisation, observabilité

- Polly (existant) pour les appels sortants : délai, retry exponentiel avec gigue sur les erreurs transitoires, circuit breaker par intégration.
- Journaux structurés ; **masquage obligatoire** des numéros de téléphone, des OTP et de toute donnée de santé (enrichisseur partagé `SensitiveDataMasking`).
- Traces OpenTelemetry (existant) ; métriques métier nommées `healthy.<domaine>.<mesure>` (`healthy.payment.failed_total`).

### A.11 Tests

| Niveau | Outil | Obligatoire pour |
| --- | --- | --- |
| Unitaires | xUnit, Shouldly, Moq | Domaine (invariants, transitions), handlers |
| Architecture | NetArchTest | Chaque service (règles A.1) |
| Intégration | Testcontainers (PostgreSQL + PostGIS, RabbitMQ) | Dépôts, RLS (**test croisé entre deux établissements** pour chaque table multi-établissements), consommateurs |
| API | `WebApplicationFactory` | Matrice d'autorisation, problem+json, idempotence |
| Contrat | Tests de couverture OpenAPI, sérialisation des événements | Chaque route et chaque événement |
| Bout en bout | Existant (`Healthy.E2E`) | Parcours critiques du MVP |

Seuils de couverture : règle du cliquet existante (`.github/coverage-thresholds.json`).

### A.12 Configuration et secrets

- `appsettings.json` sans secret ; secrets par variables d'environnement en local (`.env`, non commité) et depuis OpenBao en recette et production.
- Chaque intégration externe a un **simulateur** activable par configuration (`Payment:Provider=Simulator`), utilisé en développement, en CI et pour la recette sans contrat.

### A.13 Authenticator Keycloak (Java)

- Projet Maven `Healthy.Keycloak/healthy-keycloak-sms-otp/` (Java 21), seule exception au tout .NET, limitée à l'authenticator et à son client SMS.
- Tests JUnit et test d'intégration avec un conteneur Keycloak ; image Keycloak construite avec le JAR (`/opt/keycloak/providers`).

---

## Partie B – Web Angular

### B.1 Workspace

```text
Healthy.Web/                      # workspace Angular (remplace l'ancien Dashboard : fait à l'itération 10)
├── projects/
│   ├── patient-web/              # web patient (densité confortable)
│   ├── pro-portal/               # portail professionnel et établissement (densité compacte)
│   ├── backoffice/               # back-office de l'exploitant (reprise du Dashboard actuel)
│   └── shared/                   # sources partagées (alias `@healthy/shared/*`) : http, i18n, auth, ui, establishment, api (client généré)
└── angular.json
```

- Migration du Dashboard actuel : il est devenu `projects/backoffice` **à l'itération 10** (décision C12, prévu à l'origine à l'itération 09 ; réalisé par `git mv` avec l'historique), avant l'ajout des autres applications ; son architecture (standalone, zoneless, OnPush, Transloco, Vitest) est la référence ([FRONTEND_ARCHITECTURE.md](../FRONTEND_ARCHITECTURE.md)).
- Thème : `hy.theme($density)` de Healthy.DesignSystem ; seules les variables `--hy-*` sont utilisées dans les feuilles de style (contrôle CI : `.github/scripts/check-hardcoded-colors.sh`). Les bibliothèques `shared` sont consommées **depuis les sources** (alias TypeScript, sans `ng-packagr`) ; une règle ESLint interdit l'import d'une application par une autre.

### B.2 Conventions

- Composants standalone, signaux, `OnPush` par défaut (existant) ; fonctionnalités chargées à la demande par route.
- Client API **généré depuis `openapi.yaml`** par `ng-openapi-gen` dans `shared/api/src/generated/` (`npm run generate:api`), **versionné** et contrôlé par la CI ; aucun type d'API écrit à la main.
- État serveur : services par domaine exposant des signaux ; pas de bibliothèque de gestion d'état globale au MVP.
- Formulaires réactifs typés ; messages d'erreur à partir du `code` stable de problem+json (clé de traduction `errors.<code>`).
- Établissement actif : `ActiveEstablishmentService` et `establishmentInterceptor` (`shared/establishment`, branchés dans `pro-portal`) ajoutent `X-Establishment-Id` ; le sélecteur dans la coque est réalisé à l'itération 11 (`EstablishmentSelectorComponent`).
- Accessibilité : règles `angular-eslint` actives (existant), cibles de 48 px pour le web patient, focus visible de la charte.

### B.3 Tests

Vitest sous jsdom (existant) ; tests des services API avec un client généré simulé ; tests de composants pour les parcours critiques (recherche, créneaux, paiement).

---

## Partie C – Mobile .NET MAUI

### C.1 Structure

```text
Healthy.Mobile/                   # hors de healthy.slnx (Healthy.Mobile.slnx)
├── src/
│   ├── Healthy.Mobile.Core/          # net10.0 sans MAUI : client API généré (Kiota), ApiProblem, localisation, ViewModels ; stockage local et synchronisation plus tard
│   ├── Healthy.Mobile.UI/            # bibliothèque MAUI : ressources de la charte (dist/maui), polices, pages communes
│   ├── Healthy.Mobile.Patient/       # app Patient (Android, iOS)
│   └── Healthy.Mobile.Pro/           # app Pro (Android, iOS ; tablette plus tard)
├── tests/                        # Healthy.Mobile.Core.Tests (xUnit), Healthy.Mobile.ArchitectureTests (NetArchTest)
└── scripts/                      # generate-api.ps1 / generate-api.sh (Kiota)
```

### C.2 Conventions

- **MVVM** avec CommunityToolkit.Mvvm (MIT) ; injection de dépendances de MAUI ; navigation par Shell.
- **Ressources de la charte** : `HealthyColors.xaml`, `HealthyTokens.xaml`, `HealthyStyles.xaml` et les polices **liés** (éléments `MauiXaml` et `MauiFont` avec `Link`, pas de copie) depuis `Healthy.DesignSystem` par `Healthy.Mobile.UI`, fusionnés dans l'ordre par `HealthyApplication.xaml` ; polices enregistrées par `UseHealthyDesignSystem()`. Les ViewModels (dérivés d'`ObservableObject`) vivent dans Core, testables sans MAUI.
- **Client API** généré depuis `openapi.yaml` par **Kiota** (outil local à version exacte, code **versionné** et contrôlé par la CI) ; erreurs lues en `ApiProblem` et décidées sur le `code` stable ; en-tête `X-Correlation-ID` ajouté par un `DelegatingHandler`.
- **Authentification** : `WebAuthenticator` + PKCE vers Keycloak ; jetons dans `SecureStorage` ; déverrouillage biométrique pour réutiliser le jeton de rafraîchissement. **Réalisé à l'itération 11 (application Patient)** : client OIDC `Duende.IdentityModel.OidcClient` (Apache-2.0) derrière `IAuthenticationService` de Core, biométrie `Plugin.Maui.Biometric` (MIT) derrière `IDeviceUnlock`, règle de décision connexion / déverrouillage / OTP (`SessionPolicy`) dans Core, testée sans MAUI ; seul le jeton de rafraîchissement hors ligne est stocké ; `HttpClient` fourni par `IHttpClientFactory` ; trafic en clair vers `10.0.2.2` limité au Debug (REV-10-013).
- **Stockage local** : SQLite chiffrée (SQLCipher) via `sqlite-net` ; file de synchronisation selon le DAT § 11.
- **Sobriété** : images redimensionnées côté serveur, pagination, `fields=` ; mode « données réduites » (pas d'images d'annuaire) activable.
- **Budget Android d'entrée de gamme** (à mesurer dès la première itération mobile) : démarrage à froid < 4 s, APK < 40 Mo, mémoire < 200 Mo.

### C.3 Tests

xUnit sur `Healthy.Mobile.Core` (lecture des erreurs, gestionnaire HTTP, localisation, ViewModels ; synchronisation et conflits plus tard) ; règles d'architecture par NetArchTest sur Core et par lecture des `.csproj` pour les projets MAUI (non chargeables par un projet `net10.0`) ; tests manuels sur un appareil d'entrée de gamme dans chaque cahier de recette mobile.

---

## Partie D – Transverse

### D.1 Git et commits

- Branches : `develop` (intégration), `main` (production), `iteration/NN_<sujet>`, `feature/<sujet>` (existant).
- Commits : Conventional Commits en anglais, corps `Iteration NN (tasks x to y)` (existant, [`CLAUDE.md`](../../CLAUDE.md)) ; aucun commit sans relecture explicite.

### D.2 Contrats et génération

- **Règle de précédence** : `docs/cadrage/` et les contrats de `docs/` (`api-reference/openapi.yaml`, `events/catalogue-evenements.md`) priment sur le code. En cas de divergence, on corrige d'abord le contrat (avec validation), puis le code.
- Les clients web et mobile sont générés depuis `openapi.yaml` ; une modification du contrat régénère les clients dans le même lot.

### D.3 Données de test

- Jeux de données fictifs ivoiriens (noms, communes d'Abidjan, numéros `+225 07 00 00 00 xx` réservés aux tests) ; jamais de données réelles hors production. L'outil d'anonymisation existant (`Healthy.Tools`) sert pour toute copie de production.

### D.4 Checklist de pull request

- [ ] Contrats à jour (route dans `openapi.yaml`, événement au catalogue) avant le code
- [ ] Politique `POL-xxx` sur chaque nouvelle action, tests de la matrice d'autorisation
- [ ] Entités multi-établissements : `IEstablishmentScoped`, politique RLS dans la migration, test croisé
- [ ] Aucune donnée de santé hors MedicalRecords et Telehealth ; accès journalisés
- [ ] Aucun secret, aucun numéro de téléphone réel, journaux masqués
- [ ] Tests au vert, couverture au-dessus du cliquet, `dotnet format` et `ng lint` sans écart
- [ ] Interfaces : rôles de la charte uniquement (`--hy-*`, `Hy…`), libellés FR et EN
- [ ] Note de réalisation mise à jour (décisions, écarts)

## Écarts constatés à l'itération 12

- **Handlers sans événement de domaine** : Directory et Notification écrivent l'outbox directement par `IOutboxWriter` depuis le handler de commande (`HasDomainEvents: false` dans leurs tests d'architecture) ; l'écriture reste dans la transaction métier.
- **Codes d'erreur de validation métier** (`directory.setting_out_of_bounds`, `verification.reason_required`) : portés par le domaine, car le décorateur de validation ne renvoie que `common.validation` ; FluentValidation ne contrôle que la forme.
- **Contexte d'établissement** : un handler d'administration ou un consommateur qui agit sur un établissement cible appelle `IEstablishmentContextAccessor.Use(cible)` et le contexte de données le relit à chaque requête (`IEstablishmentFilterSource`).
- **Entités racines** : `Establishment` n'est pas `IEstablishmentScoped` (filtre et RLS sur sa colonne `Id`).
- **Web** : membres, actes et paramètres du portail pro sont derrière `establishmentAdminGuard` ; les rôles de plateforme du back-office sont lus par `AuthService.hasRole` ; le rafraîchissement du jeton après une écriture qui change un claim passe par `TokenRefreshService.refreshUntil` (attente bornée à 30 s).
- **Fichiers** : un fichier déposé est contrôlé par sa signature, jamais par l'extension ni le `Content-Type`.
