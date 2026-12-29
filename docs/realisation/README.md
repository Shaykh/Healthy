# Réalisation – Healthy

Ce dossier contient la **trace de réalisation** des itérations définies dans [planning/](../../planning/README.md). Le code reste dans les dossiers `Healthy.*/` ; ici se trouvent les notes, les revues et les cahiers de recette.

## Structure

| Dossier | Contenu |
| --- | --- |
| `implementation-notes/` | Une note par itération (`iteration-NN.md`) : décisions, avancement par tâche, état constaté, limites restantes |
| `revues/` | Revues du relecteur : `iteration-NN-gG-revue-R.md` (points `REV-NN-xxx`) |
| `recette/` | Cahiers de recette `iteration-NN.md` (cas `CT-NN-xxx`) et matrice de traçabilité |

## Références obligatoires

- [docs/PLAN_DE_TRAVAIL.md](../PLAN_DE_TRAVAIL.md) : les 9 chantiers et leurs critères d'acceptation ;
- [planning/](../../planning/README.md) : le découpage et le plan de chaque itération ;
- [docs/events/catalogue-evenements.md](../events/catalogue-evenements.md) : contrat des événements d'intégration ;
- [README.md](../../README.md) et [docs/RUNBOOKS.md](../RUNBOOKS.md) : comportement attendu et procédures d'exploitation ;
- [CLAUDE.md](../../CLAUDE.md) : conventions et façon de travailler.

## Règles de réalisation

1. Aucune route exposée sans apparaître dans le Swagger du service et être couverte par un test d'API.
2. Aucun événement publié sans entrée au [catalogue d'événements](../events/catalogue-evenements.md), mis à jour **avant** l'implémentation.
3. Toute migration de base est reproductible, versionnée et testable en local.
4. Aucun secret commité : variables d'environnement ou coffre de secrets. Les valeurs par défaut de développement (`guest`, `postgres`) ne servent jamais en production.
5. Rôles et claims restent alignés avec Keycloak et les politiques d'autorisation de `Healthy.Shared`.
6. Chaque endpoint et chaque événement critique a un test de contrat ; un correctif de bug commence par un test rouge qui le reproduit.
7. Suivre les conventions existantes avant d'introduire une nouvelle abstraction.
8. Dépendances externes sous licence libre (MIT, Apache 2.0, BSD), sauf décision consignée dans la note d'itération.

## Iteration 00 - Socle de pilotage et harnais de tests

Contrats auxquels l'implémentation reste alignée :

- [catalogue-evenements.md](../events/catalogue-evenements.md) : topologie (`healthy.exchange`, `healthy.dlx`, `<file>.dlq`) et comportement actuel du consommateur ;
- `Healthy.Shared` : `RabbitMQMessagePublisher`, `RabbitMQIntegrationEventConsumerHost`, `ProcessedMessageStoreEfCore`, `IHasOutbox` ;
- [docker-compose.yml](../../docker-compose.yml) : images `postgres:16-alpine` et `rabbitmq:3-management-alpine`, reprises à l'identique par les fixtures (D4).

Aucun comportement applicatif n'est modifié.

## Iteration 01 - Messagerie fiable

Contrats auxquels l'implémentation reste alignée :

- [catalogue-evenements.md](../events/catalogue-evenements.md) : enveloppe (`MessageId` stable, en-têtes `x-retry-count` et `x-last-error`, JSON camelCase), topologie (files `<file>.retry.<délai en ms>ms`, `<file>.dlq`), garanties de livraison, défauts 1.1 à 1.9 ;
- [RUNBOOKS.md](../RUNBOOKS.md) : rejeu depuis la DLQ, lecture des en-têtes de retry, bail de l'outbox ;
- `Healthy.Shared` : `RabbitMQMessagePublisher`, `RabbitMQIntegrationEventConsumerHost`, `EfCoreOutboxStore`, `OutboxProcessorHostedService`, `IOutboxWriter`, `IMessagePublisher`.

Note : [implementation-notes/iteration-01.md](implementation-notes/iteration-01.md) ; cahier de recette : [recette/iteration-01.md](recette/iteration-01.md).

## Iteration 02 - Idempotence des consommateurs

Contrats auxquels l'implémentation reste alignée :

- [catalogue-evenements.md](../events/catalogue-evenements.md) : §2.3 (clé d'idempotence métier, store durable et classement des échecs par abonnement : `Duplicate`, `Validation`, `NotFound`, `Conflict`), §3.3 (store asynchrone, durées de claim, purge), §5 (échec définitif, effet métier, défauts 2.1 à 2.5 et 7.2 à 7.4) ;
- [RUNBOOKS.md](../RUNBOOKS.md) : rejeu depuis la DLQ, migrations (contrôle de doublons avant les index uniques) ;
- `Healthy.Shared` : `IProcessedMessageStore`, `ProcessedMessageStoreEfCore`, `RabbitMQIntegrationEventConsumerHost`, `AddIntegrationEventConsumer` ; Billing, MedicalRecords, Notification : gestionnaires d'événements d'intégration.

Note : [implementation-notes/iteration-02.md](implementation-notes/iteration-02.md) ; cahier de recette : [recette/iteration-02.md](recette/iteration-02.md).

## Iteration 03 - Autorisation et tests d'API

Contrats auxquels l'implémentation reste alignée :

- [SECURITE.md](../SECURITE.md) : rôles, matrice ressource × rôle, catalogue des politiques `POL-001` à `POL-006` (dont `RequireStaffMember`, introduite par cette itération), endpoints anonymes, modes d'authentification ;
- [README.md](../../README.md) § Authorization (RBAC) ;
- [realm Keycloak](../../docker/keycloak/realm-healthy.json) : les six rôles de realm (`admin`, `user`, `doctor`, `nurse`, `receptionist`, `billing_staff`) ;
- `Healthy.Shared` : `AuthenticationServiceExtensions` (`AddKeycloakJwtAuthentication`, garde hors Development), `Policies`, `Roles`, `KeycloakRoleClaimsTransformation`.

Note : [implementation-notes/iteration-03.md](implementation-notes/iteration-03.md) ; cahier de recette : [recette/iteration-03.md](recette/iteration-03.md).

## Iteration 04 - Tests d'architecture

Contrats auxquels l'implémentation reste alignée :

- [CLAUDE.md](../../CLAUDE.md) : conventions (`Result` / `Error`, outbox obligatoire via `IOutboxWriter`, tests xUnit + Shouldly + Moq) ;
- [PLAN_DE_TRAVAIL.md](../PLAN_DE_TRAVAIL.md) § 5.A : règles d'architecture 5.A.1 à 5.A.6 (5.A.7 préparée, activée en fin d'itération 05) ;
- `Healthy.Shared.Application.Common` : `ICommand`, `ICommand<T>`, `IQuery<T>`, `ICommandHandler<TCommand>`, `ICommandHandler<,>`, `IQueryHandler<,>`, `IMessagePublisher`, `IOutboxWriter`.

Aucun comportement applicatif n'est modifié : pas de cahier de recette pour cette itération (comportement non observable).

Note : [implementation-notes/iteration-04.md](implementation-notes/iteration-04.md).

## Iteration 05 - Remplacement de MediatR

Contrats auxquels l'implémentation reste alignée :

- [CLAUDE.md](../../CLAUDE.md) : conventions (`Result` / `Error`, outbox obligatoire, tests xUnit + Shouldly + Moq, tests d'intégration) ;
- [PLAN_DE_TRAVAIL.md](../PLAN_DE_TRAVAIL.md) § chantier 4 : étapes 4.1 à 4.10, activation de la règle 5.A.7 ;
- [README.md](../../README.md) : description du pipeline des commandes et requêtes (mis à jour en Task 14) ;
- `CqrsConventions` (`Healthy.Shared/tests/Healthy.Shared.Testing/Architecture/`) : toute nouvelle interface CQRS y est déclarée, sinon les règles 5.A.5 et 5.A.6 ne la voient pas.

Aucun comportement applicatif n'est modifié (hors la catégorie de log, écart D11) : pas de cahier de recette dédié, la recette de bout en bout est la Task 14 du plan.

Note : [implementation-notes/iteration-05.md](implementation-notes/iteration-05.md).

## Iteration 07 - Migration Angular 19 → 22

Contrats auxquels l'implémentation reste alignée :

- [SECURITE.md](../SECURITE.md) : gardes RBAC du Dashboard alignées sur les politiques `POL-001` à `POL-006` (dont `RequireStaffMember`) ; realm de développement (`e2e-admin`, `recette-user`) ;
- [realm Keycloak](../../docker/keycloak/realm-healthy.json) : utilisateur de recette `recette-user` (rôle `user` seul, D9) ;
- [CHAINE_CI_CD.md](../CHAINE_CI_CD.md) et `.github/` : jobs `frontend`, `quality`, `audit`, `e2e`, Dependabot sans bloc `ignore` (retiré en Task 10), aucune exception d'audit npm ;
- `Healthy.Dashboard/` : code de référence ; `FRONTEND_ARCHITECTURE.md` et `Healthy.Dashboard/README.md` sont mis à jour à l'itération 08 (8.3.8).

Aucune fonctionnalité nouvelle ; changements de comportement décidés : D21 (notifications en file), D22 (aspect) ; anomalies AN-07-04 à AN-07-07 corrigées ; la recette de référence (`f8ec977`, Angular 21 + Material 21) puis la campagne finale (Angular 22) rejouent CT-07-001 à 008.

ADR : [0002-bibliotheque-composants-dashboard.md](../adr/0002-bibliotheque-composants-dashboard.md) (remplacement de PrimeNG par Angular Material, décisions D16 à D22, statut « accepté » le 27/11/2026).

Note : [implementation-notes/iteration-07.md](implementation-notes/iteration-07.md) ; cahier de recette : [recette/iteration-07.md](recette/iteration-07.md).

## Iteration 08 - Documentation et commentaires XML en français

Contrats auxquels l'implémentation reste alignée :

- [CLAUDE.md](../../CLAUDE.md) : langue (documentation et `///` en français, code, logs et exceptions en anglais) ;
- [PLAN_DE_TRAVAIL.md](../PLAN_DE_TRAVAIL.md) § chantier 8 : 8.1 à 8.3 ;
- [catalogue-evenements.md](../events/catalogue-evenements.md), [SECURITE.md](../SECURITE.md), [CHAINE_CI_CD.md](../CHAINE_CI_CD.md) : sources de vérité des documents traduits ;
- [glossaire-traduction.md](glossaire-traduction.md) : vocabulaire et style communs (D1), validé par l'utilisateur le 30/11/2026 ;
- [scripts/controle-anglais.ps1](scripts/controle-anglais.ps1) : contrôle local des marqueurs anglais résiduels (D10), exceptions justifiées dans [scripts/controle-anglais.exceptions.txt](scripts/controle-anglais.exceptions.txt).

Un lot de correctifs précède la traduction (Task 2 : reports de l'itération 07, AN-07-09, AN-07-01 à 03, REV-07-018, et `IncludeXmlComments` pour Swagger) ; ensuite, aucune traduction ne change de comportement. Pendant la recette, deux anomalies du Dashboard ont été corrigées sur décision de l'utilisateur : REV-08-011 (santé dégradée de la Gateway affichée avec le détail par service) et AN-08-01 (longueurs maximales des formulaires Patient et Personnel alignées sur l'API).

Note : [implementation-notes/iteration-08.md](implementation-notes/iteration-08.md) ; cahier de recette : [recette/iteration-08.md](recette/iteration-08.md) ; revues de fin d'itération : [revues/iteration-08-fin-revue-1.md](revues/iteration-08-fin-revue-1.md), [revues/iteration-08-fin-revue-2.md](revues/iteration-08-fin-revue-2.md). Bilan final des 9 chantiers : [PLAN_DE_TRAVAIL.md](../PLAN_DE_TRAVAIL.md#bilan-final-01122026).

## Iteration 09 - Socle back-end de la plateforme

Contrats auxquels l'implémentation reste alignée :

- [docs/cadrage/HEALTHY-Architecture-Technique.md](../cadrage/HEALTHY-Architecture-Technique.md) § 2, 3, 9 et 12 : résolution de l'établissement, politique RLS type (`NULLIF`, `WITH CHECK`), rôle de base non propriétaire, messagerie et outbox, défense en profondeur ;
- [docs/cadrage/HEALTHY-Guide-Conception-Technique.md](../cadrage/HEALTHY-Guide-Conception-Technique.md) § A.1 et A.5 à A.9 : format d'erreurs, idempotence, conventions ;
- [docs/cadrage/HEALTHY-Securite.md](../cadrage/HEALTHY-Securite.md) § 1 et 5 : établissement actif, claim `establishments` (format `[{"id":"<uuid>","roles":["…"]}]`) ;
- [docs/api-reference/openapi.yaml](../api-reference/openapi.yaml) : contrat REST (couverture des routes par `OpenApiContractCoverage`) ;
- [catalogue-evenements.md](../events/catalogue-evenements.md) § 3 et 6 : enveloppe d'événements v2, mise à jour **avant** l'implémentation (Task 9) ;
- [CLAUDE.md](../../CLAUDE.md) : CQRS à décorateurs, `Result` / `Error`, outbox obligatoire, tests d'architecture, langue.

Décisions D1 à D14 du plan : rôles PostgreSQL séparés `healthy_migrator` et `healthy_app` (D2), contexte et variables de session positionnées à chaque ouverture de connexion (D3, D4), `Error` à catégorie et code stable (D5), classification et enveloppe des événements (D6, D7), idempotence à réservation atomique (D8), couverture du contrat (D9), validation de l'établissement actif à la Gateway (D10), filtre EF lu sur le `DbContext` (D11), règle `IgnoreQueryFilters` par analyse Mono.Cecil (D12), `WITH CHECK` (D13), erreurs sans corps (D14). D1 reporte les ports et simulateurs d'intégrations externes aux itérations qui les consomment.

Note : [implementation-notes/iteration-09.md](implementation-notes/iteration-09.md) ; cahier de recette : [recette/iteration-09.md](recette/iteration-09.md).

## Iteration 10 - Socle front et mobile

Contrats auxquels l'implémentation reste alignée :

- [docs/cadrage/HEALTHY-Architecture.md](../cadrage/HEALTHY-Architecture.md) § 3 et 9 : couche des applications clientes (décisions C6 et C12) ;
- [docs/cadrage/HEALTHY-Architecture-Technique.md](../cadrage/HEALTHY-Architecture-Technique.md) § 13 et 15 : jobs CI Angular et MAUI, budget mobile ;
- [docs/cadrage/HEALTHY-Guide-Conception-Technique.md](../cadrage/HEALTHY-Guide-Conception-Technique.md) parties B, C et D.2 : workspace web, applications mobiles, clients générés ;
- [docs/api-reference/openapi.yaml](../api-reference/openapi.yaml) : contrat REST dont sont générés les clients Angular et .NET (aucune route ajoutée par cette itération) ;
- [Healthy.DesignSystem/README.md](../../Healthy.DesignSystem/README.md) et [ADR 0003](../adr/0003-charte-graphique-et-jetons-de-design.md) : charte Vitalité (jetons, polices, dictionnaires XAML) ;
- [docs/FRONTEND_ARCHITECTURE.md](../FRONTEND_ARCHITECTURE.md) et [docs/CHAINE_CI_CD.md](../CHAINE_CI_CD.md) ;
- [CLAUDE.md](../../CLAUDE.md) : conventions, langue.

Décisions D1 à D14 du plan : déplacement du Dashboard par `git mv` en `Healthy.Web/projects/backoffice` (D1), bibliothèques partagées consommées depuis les sources (D2), thème Vitalité et mode sombre selon le système (D3), couleurs en dur interdites et contrôlées en CI (D4), clients générés et versionnés, `ng-openapi-gen` (D5) et Kiota (D6), solution `Healthy.Mobile` hors de `healthy.slnx` (D7), ressources de la charte liées depuis `Healthy.DesignSystem` et police Material Symbols Rounded (D8), traductions `errors.gateway.*` (D9), établissement actif côté web (D10), jobs CI `web`, `design-system`, `mobile` (D11), job iOS manuel et hebdomadaire (D12), image Docker du seul back-office (D13), cliquet de couverture par projet (D14).

Note : [implementation-notes/iteration-10.md](implementation-notes/iteration-10.md) ; cahier de recette : [recette/iteration-10.md](recette/iteration-10.md).

## Iteration 11 - Identité

Contrats auxquels l'implémentation reste alignée :

- [docs/cadrage/HEALTHY-Architecture-Technique.md](../cadrage/HEALTHY-Architecture-Technique.md) § 3 et 4 : deux realms, authenticator OTP SMS, claims spécifiques, deux schémas JWT Bearer ;
- [docs/cadrage/HEALTHY-Securite.md](../cadrage/HEALTHY-Securite.md) § 2 à 5 et 9 à 10 : rôles, attributs contextuels, catalogue POL-1xx, implémentation, tests de la couche d'autorisation ;
- [docs/cadrage/HEALTHY-Guide-Conception-Technique.md](../cadrage/HEALTHY-Guide-Conception-Technique.md) A.4, A.7, A.11, A.13, B.2, C.2 : `IAccessGuard`, tests, authenticator Keycloak (Java), sélecteur d'établissement, mobile ;
- [docs/cadrage/HEALTHY-Specifications-Fonctionnelles-Comptes.md](../cadrage/HEALTHY-Specifications-Fonctionnelles-Comptes.md) : US-001 (critères 1 à 3), US-002, US-017, RG-001 à RG-003 ;
- [docs/api-reference/openapi.yaml](../api-reference/openapi.yaml) : `securitySchemes`, `x-policy`, `x-abac` (aucune route ajoutée par cette itération) ;
- [docs/SECURITE.md](../SECURITE.md) : politiques actuelles POL-001 à POL-006 ;
- [CLAUDE.md](../../CLAUDE.md) : conventions, langue.

Décisions D1 à D18 du plan : deux realms `patients` et `professionals` (realm `healthy` supprimé, D1), clients publics PKCE et durées (D2), authenticator OTP SMS en Java (D3), SMS derrière un port avec simulateur seul (D4), claims et attributs en lecture seule (D5), TOTP conditionnel (D6), deux schémas JWT (D7), politiques POL-100 à POL-193 (D8), `IAccessGuard` (D9), contrôle `x-policy` (D10), connexion web et sélecteur d'établissement (D11), connexion mobile Patient et biométrie (D12), Pro mobile reporté à l'itération 15 (D13), REV-10-013 (D14), CI (D15), identité de développement (D16), découpage de US-001 (D17), matrice de traçabilité (D18).

Note : [implementation-notes/iteration-11.md](implementation-notes/iteration-11.md) ; cahier de recette : [recette/iteration-11.md](recette/iteration-11.md) ; matrice : [recette/matrice-tracabilite.md](recette/matrice-tracabilite.md).

## Iteration 12 - Professionnels, établissements, vérification

Contrats auxquels l'implémentation reste alignée :

- [docs/cadrage/HEALTHY-Architecture-Technique.md](../cadrage/HEALTHY-Architecture-Technique.md) § 2, 3, 5.3, 6, 7, 9 et 10 : services Directory et Compliance, RLS et vue de la file, vérification d'un professionnel, modèle de données, messagerie et outbox, intégrations (stockage objet, e-mails) ;
- [docs/cadrage/HEALTHY-Securite.md](../cadrage/HEALTHY-Securite.md) § 4 (POL-110, 111, 140, 141, 190 à 193) et § 7 (audit) ;
- [docs/cadrage/HEALTHY-Guide-Conception-Technique.md](../cadrage/HEALTHY-Guide-Conception-Technique.md) A.1 à A.12, B.2, D.2, D.3 ;
- [docs/cadrage/HEALTHY-Specifications-Fonctionnelles-Comptes.md](../cadrage/HEALTHY-Specifications-Fonctionnelles-Comptes.md) : US-007 à US-015, US-016 (comptes professionnels), US-019, RG-010 à RG-019, RG-082, RG-083, § 3 (cycle de vie) et § 5 (écrans) ; [chapeau](../cadrage/HEALTHY-Specifications-Fonctionnelles.md) § 3.2 et § 5 ;
- [docs/api-reference/openapi.yaml](../api-reference/openapi.yaml) : 13 opérations ajoutées (dont `revokeMembership`) et `listPendingVerifications` scindée (Task 3) ;
- [docs/events/catalogue-evenements.md](../events/catalogue-evenements.md) § 4 (« Plateforme (itération 12) »), § 6.2 et § 6.3 ;
- [CLAUDE.md](../../CLAUDE.md) : conventions, langue.

Décisions D1 à D18 du plan : US-016 partielle (D1), contrat d'abord (D2), Directory (D3), Compliance (D4), stockage objet (D5), extension de Staff (D6), synchronisation Keycloak (D7), e-mails par Notification (D8), création d'établissement et RG-016 (D9), publication et suspension (D10), paramètres d'établissement (D11), back-office (D12), `own-agenda` (D13), journal d'audit (D14), référentiels (D15), portail pro (D16), pile et CI (D17), traçabilité (D18).

Note : [implementation-notes/iteration-12.md](implementation-notes/iteration-12.md) ; cahier de recette : [recette/iteration-12.md](recette/iteration-12.md) ; matrice : [recette/matrice-tracabilite.md](recette/matrice-tracabilite.md).

## Iteration 13 - Comptes patients et environnement de recette

Contrats auxquels l'implémentation reste alignée :

- [docs/cadrage/HEALTHY-Architecture-Technique.md](../cadrage/HEALTHY-Architecture-Technique.md) § 3, 5, 7, 10 et 13 : isolation par patient (`app.patient_id`), modèle de données (Patient, Compliance, Notification), SMS, infrastructure et déploiement continu de la recette ;
- [docs/cadrage/HEALTHY-Securite.md](../cadrage/HEALTHY-Securite.md) § 4 (POL-100, POL-120, POL-193, `self-or-guardian`) et § 8 (audit) ;
- [docs/cadrage/HEALTHY-Guide-Conception-Technique.md](../cadrage/HEALTHY-Guide-Conception-Technique.md) A.1 à A.12, B.2, C, D.2, D.3 ;
- [docs/cadrage/HEALTHY-Specifications-Fonctionnelles-Comptes.md](../cadrage/HEALTHY-Specifications-Fonctionnelles-Comptes.md) : US-001 (critère 4), US-003 à US-006, US-016 (comptes patients), US-018, RG-001 à RG-009, RG-019, RG-080 et § 5 (écrans) ; [chapeau](../cadrage/HEALTHY-Specifications-Fonctionnelles.md) § 6 (stratégie et environnements de recette) ;
- [docs/api-reference/openapi.yaml](../api-reference/openapi.yaml) : 5 opérations ajoutées (`updateDependent`, `removeDependent`, `addDependentGuardian`, `getConsentRequirements`, `supportGetAccount`) et schémas des tags Patients, Conformité, Administration corrigés (Task 3) ;
- [docs/events/catalogue-evenements.md](../events/catalogue-evenements.md) § 4 (« Plateforme (itération 13) »), § 6.2 et § 6.3 ;
- [CLAUDE.md](../../CLAUDE.md) : conventions, langue.

Décisions D1 à D17 du plan : découpage des US (D1), contrat d'abord (D2), second responsable par numéro (D3), consentements dans Compliance (D4), délégations et projection `guardianships` (D5), extension de Patient et claim `patient_id` (D6), RG-008 reporté (D7), SMS par Notification (D8), support (D9), suppression de compte (D10), écrans patients (D11), reprises de l'itération 11 (D12), environnement de recette k3s (D13), déploiement continu Flux CD (D14), images web (D15), pile et CI (D16), traçabilité (D17).

Note : [implementation-notes/iteration-13.md](implementation-notes/iteration-13.md) ; cahier de recette : [recette/iteration-13.md](recette/iteration-13.md) ; matrice : [recette/matrice-tracabilite.md](recette/matrice-tracabilite.md).

## Iteration 14 - Annuaire

Contrats auxquels l'implémentation reste alignée :

- [docs/cadrage/HEALTHY-Architecture-Technique.md](../cadrage/HEALTHY-Architecture-Technique.md) § 3, 7 et 13 : projection `search_entries` (PostGIS, `unaccent`, `pg_trgm`), `public_acts`, `favorites` (RLS par `app.patient_id`), `directory_listings`, `coverage_catalog_versions` ;
- [docs/cadrage/HEALTHY-Securite.md](../cadrage/HEALTHY-Securite.md) § 4 (POL-100, POL-120 : ABAC `self` pour les favoris, POL-192 : `adminImportCoverageCatalog`) ;
- [docs/cadrage/HEALTHY-Guide-Conception-Technique.md](../cadrage/HEALTHY-Guide-Conception-Technique.md) A.1 à A.12, B.2, C ;
- [docs/cadrage/HEALTHY-Specifications-Fonctionnelles-Annuaire.md](../cadrage/HEALTHY-Specifications-Fonctionnelles-Annuaire.md) : US-020 à US-028, RG-020 à RG-029 et § 4 (écrans) ;
- [docs/api-reference/openapi.yaml](../api-reference/openapi.yaml) : 1 opération ajoutée (`adminImportCoverageCatalog`) ; `searchDirectory`, fiches publiques, favoris et `getCoverageCatalog` complétés (Task 3) ;
- [docs/events/catalogue-evenements.md](../events/catalogue-evenements.md) § 4 (« Plateforme (itération 14) ») et § 6.2 : `staff.professional-profile-changed`, `directory.listing-changed`, `compliance.coverage-catalog-imported` ;
- [CLAUDE.md](../../CLAUDE.md) : conventions, langue.

Décisions D1 à D17 du plan : prochaine disponibilité sans agenda (D1), contrat d'abord (D2), projection `search_entries` (D3), alimentation (D4), recherche (D5), fiches (D6), quartiers (D7), favoris (D8), catalogue CMU (D9), écrans patients (D10), itinéraire et partage (D11), cartes (D12), jeu de données de recette (D13), Keycloak 26.8.3 (D14), clôture de l'itération 13 (D15), pile, CI et documentation (D16), traçabilité (D17).

Note : [implementation-notes/iteration-14.md](implementation-notes/iteration-14.md) ; cahier de recette : [recette/iteration-14.md](recette/iteration-14.md) ; matrice : [recette/matrice-tracabilite.md](recette/matrice-tracabilite.md).

## Iteration 15 - Agenda et disponibilités

Contrats auxquels l'implémentation reste alignée :

- [docs/cadrage/HEALTHY-Architecture-Technique.md](../cadrage/HEALTHY-Architecture-Technique.md) § 4 et 7 : tables d'Appointment sous RLS (`availability_rules`, `slots` : occupation seulement, `acts`, `establishment_practitioners`, `booking_settings`, `sites`, `next_availabilities`) et vue système `professional_availability_windows` ; écarts D3 et D5 ;
- [docs/cadrage/HEALTHY-Securite.md](../cadrage/HEALTHY-Securite.md) § 2.4 (client `healthy-pro-mobile`), § 3 (`own-agenda`) et § 4 (POL-100, POL-153, POL-154 : `deleteAvailabilityRule`, `unblockSlots`) ;
- [docs/cadrage/HEALTHY-Guide-Conception-Technique.md](../cadrage/HEALTHY-Guide-Conception-Technique.md) A.1 à A.12, B.2, C ;
- [docs/cadrage/HEALTHY-Specifications-Fonctionnelles-RendezVous.md](../cadrage/HEALTHY-Specifications-Fonctionnelles-RendezVous.md) : US-030, US-039 à US-041, RG-030, RG-031, RG-033, RG-045, RG-047, RG-048 et § 5 (écrans) ;
- [docs/cadrage/HEALTHY-Specifications-Fonctionnelles-Annuaire.md](../cadrage/HEALTHY-Specifications-Fonctionnelles-Annuaire.md) : critères repris de l'itération 14 (US-020 c2, US-022 c2, US-023 c1) ;
- [docs/api-reference/openapi.yaml](../api-reference/openapi.yaml) : 2 opérations ajoutées (`deleteAvailabilityRule`, `unblockSlots`) ; `listAvailableSlots`, `getAgenda`, `listAvailabilityRules`, `createAvailabilityRule`, `updateAvailabilityRule` et `blockSlots` complétés (Task 3) ;
- [docs/events/catalogue-evenements.md](../events/catalogue-evenements.md) § 4 (« Plateforme (itération 15) ») et § 6.2 : `directory.site-changed`, `appointment.slots-changed` (producteur) et consommateurs d'Appointment ;
- [CLAUDE.md](../../CLAUDE.md) : conventions, langue.

Décisions D1 à D17 du plan : ancien modèle conservé à côté (D1), contrat d'abord (D2), créneaux calculés et occupation matérialisée (D3), projections d'Appointment et `directory.site-changed` (D4), chevauchement entre établissements (D5), blocages (D6), agenda et droits (D7), prochaine disponibilité (D8), écrans du portail pro (D9), créneaux côté patient (D10), jeu de recette étendu (D11), Seneya Pro : connexion et agenda en lecture (D12), Gateway (D13), performance (D14), pile, CI et documentation (D15), traçabilité (D16), clôture des itérations 13 et 14 (D17).

Note : [implementation-notes/iteration-15.md](implementation-notes/iteration-15.md) ; cahier de recette : [recette/iteration-15.md](recette/iteration-15.md) ; matrice : [recette/matrice-tracabilite.md](recette/matrice-tracabilite.md).

## Iteration 16 - Réservation et notifications

Contrats auxquels l'implémentation reste alignée :

- [docs/cadrage/HEALTHY-Architecture-Technique.md](../cadrage/HEALTHY-Architecture-Technique.md) § 4 et 7 : `appointments` sous double politique RLS (établissement ou patient et personnes à charge), `guardianships`, `listings`, `waitlist_entries`, `waitlist_offers` ; Notification : `scheduled_notifications`, `notification_preferences`, `app_notifications` ;
- [docs/cadrage/HEALTHY-Securite.md](../cadrage/HEALTHY-Securite.md) § 2.4 (clés d'accès WebAuthn, D16), § 4 (POL-100, 102, 120, 150, 151, 152 : routes de l'itération 16), § 7 (audit) et § 9 (clé perdue) ;
- [docs/cadrage/HEALTHY-Guide-Conception-Technique.md](../cadrage/HEALTHY-Guide-Conception-Technique.md) A.1 à A.12, B.2, C ;
- [docs/cadrage/HEALTHY-Specifications-Fonctionnelles-RendezVous.md](../cadrage/HEALTHY-Specifications-Fonctionnelles-RendezVous.md) : US-031 à US-038, US-045, US-046, RG-032 à RG-041, RG-043, RG-045, RG-048, RG-049 et § 3 et 5 ; [Comptes](../cadrage/HEALTHY-Specifications-Fonctionnelles-Comptes.md) : RG-004 ;
- [docs/api-reference/openapi.yaml](../api-reference/openapi.yaml) : 5 opérations ajoutées (`getBookingConditions`, `listMyWaitlistEntries`, `leaveWaitlist`, `getWaitlistOffer`, `getMyNotificationPreferences`) ; `bookAppointment`, `listMyAppointments`, `getAppointment`, `cancelAppointment`, `rescheduleAppointment`, `joinWaitlist`, `listMyNotifications`, `markNotificationRead`, `updateMyNotificationPreferences` et `listAvailableSlots` complétés (Task 3) ;
- [docs/events/catalogue-evenements.md](../events/catalogue-evenements.md) § 4 (« Plateforme (itération 16) ») et § 6.2 : `appointment.booked`, `appointment.cancelled.v2`, `appointment.rescheduled.v2`, `appointment.slot-released`, `notification.delivery-failed` et consommateurs nouveaux ; fiches de l'ancien modèle marquées retirées (Task 4) ;
- [CLAUDE.md](../../CLAUDE.md) : conventions, langue.

Décisions D1 à D20 du plan : ancien modèle retiré (D1), contrat d'abord (D2), rendez-vous et créneau en une transaction (D3), limites du patient (D4), paiement sur place seul (D5), double portée RLS (D6), responsables (D7), publication de la fiche (D8), agenda sans nom de patient et annulation par l'établissement (D9), suspensions (D10), notifications (D11), liste d'attente non exclusive (D12), clients patients (D13), calendrier (D14), enrôlement TOTP sur téléphone (D15), clés d'accès WebAuthn (D16), Gateway (D17), jeu de recette (D18), pile et documentation (D19), traçabilité (D20).

Note : [implementation-notes/iteration-16.md](implementation-notes/iteration-16.md) ; cahier de recette : [recette/iteration-16.md](recette/iteration-16.md) ; matrice : [recette/matrice-tracabilite.md](recette/matrice-tracabilite.md).

## Iteration 17 - Paiement en ligne

Plan : [planning/iteration-17-paiement-en-ligne.md](../../planning/iteration-17-paiement-en-ligne.md). Contrats :

- [docs/cadrage/HEALTHY-Specifications-Fonctionnelles-Paiement.md](../cadrage/HEALTHY-Specifications-Fonctionnelles-Paiement.md) (US-060, US-063, US-064, US-068, US-069, RG-060 à RG-064, RG-069 à RG-072, codes `payment.*`) et [Rendez-vous](../cadrage/HEALTHY-Specifications-Fonctionnelles-RendezVous.md) (RG-034, RG-036, RG-037) ;
- [docs/api-reference/openapi.yaml](../api-reference/openapi.yaml) et [catalogue](../events/catalogue-evenements.md) § 4 et § 6 ;
- [sécurité](../cadrage/HEALTHY-Securite.md) § 4 et § 7 ; [DAT](../cadrage/HEALTHY-Architecture-Technique.md) § 5.1, § 7, § 10.

Décisions D1 à D20 du plan : service Payment et simulateur (D1, D2), événements seulement (D3), retenue et montant (D4 à D6), vérification et paiement tardif (D7 à D9), remboursements (D10, D11), notifications et données minimales (D12, D13), contrat, supervision et support (D14 à D16), écrans et reprises (D17, D18), jeu et traçabilité (D19, D20).

Note : [implementation-notes/iteration-17.md](implementation-notes/iteration-17.md) ; cahier de recette : [recette/iteration-17.md](recette/iteration-17.md) ; matrice : [recette/matrice-tracabilite.md](recette/matrice-tracabilite.md).

## Statut

| Itération | Sujet | Statut | Note |
| --- | --- | --- | --- |
| 00 | Socle de pilotage et harnais de tests | ✅ Close le 19/11/2026 (revues 1 et 2, catalogue validé ; commits `7751928`, `a30780f`) | [iteration-00](implementation-notes/iteration-00.md) |
| 01 | Messagerie fiable | ✅ Close le 20/11/2026 : PR #3 fusionnée dans `develop` (`61bac0d`), CI verte ; revues 1 à 4 soldées ; réserves CT-01-003, 006 et 009 acceptées le 19/11/2026 ; checks obligatoires sur `develop` à régler par l'utilisateur | [iteration-01](implementation-notes/iteration-01.md) |
| 02 | Idempotence des consommateurs | ✅ Close le 20/11/2026 avec réserves : revue 1 soldée (`9617d20`) ; CT-02-007 non joué (réserve acceptée) ; PR #5 fusionnée, CI verte sur les PR suivantes (constat du 01/12/2026) | [iteration-02](implementation-notes/iteration-02.md) |
| 03 | Autorisation et tests d'API | ✅ Close le 01/12/2026 : tâches 1 à 7 réalisées ; matrice de `docs/SECURITE.md` validée le 20/11/2026 ; PR #6 fusionnée, CI verte ; CT-03-006 joué OK le 01/12/2026 (rattrapage pendant la recette de l'itération 08) | [iteration-03](implementation-notes/iteration-03.md) |
| 04 | Tests d'architecture | ✅ Close le 01/12/2026 : tâches 1 à 4 livrées (commits `62e30c8`, `68d2dd7`, `beb8d80`), tests verts en local ; revue 1 (REV-04-001 à 009) et revue 2 (REV-04-010 à 013) traitées ; PR #7 fusionnée, CI verte | [iteration-04](implementation-notes/iteration-04.md) |
| 05 | Remplacement de MediatR | ✅ close le 25/11/2026 avec réserves : tâches 1 à 15 réalisées (MediatR supprimé, règle 5.A.7 active, parcours de bout en bout joué, AN-01 corrigée) ; tests verts en local (1230 unitaires, 249 d'intégration) ; `Healthy.E2E` non verts reportés à l'itération 06 (D18) ; revue de fin d'itération faite (D16) ; CI verte ; PR #8 fusionnée dans `develop` (`c662ec9`) | [iteration-05](implementation-notes/iteration-05.md) |
| 06 | Industrialisation | 🟡 tâches 1 à 13 réalisées ; non close : validations après fusion (D16) à faire par l'utilisateur | [iteration-06](implementation-notes/iteration-06.md) |
| 07 | Migration Angular 19 → 22 et remplacement de PrimeNG | ✅ close le 30/11/2026 (recette prononcée OK par l'utilisateur le 30/11/2026, CI de la PR verte) : Angular 22.3 + Angular Material 22.3, Vitest, zoneless et OnPush, audit npm à 0 vulnérabilité sans exception ; 244 tests verts ; anomalies de recette AN-07-08 à 10 corrigées | [iteration-07](implementation-notes/iteration-07.md) |
| 08 | Documentation et commentaires XML en français | ✅ Close le 01/12/2026 : Tasks 1 à 15 réalisées (glossaire validé le 30/11/2026, revues de fin d'itération traitées, CI de la PR verte) ; recette jouée OK (CT-08-001 à 007, anomalies REV-08-011 et AN-08-01 corrigées pendant la séance ; rattrapage CT-03-006 OK) ; constats D15 consolidés, bilan final des 9 chantiers dans `docs/PLAN_DE_TRAVAIL.md` | [iteration-08](implementation-notes/iteration-08.md) |
| 09 | Socle back-end de la plateforme | ✅ Close le 04/12/2026 : tâches 1 à 12 réalisées, revue de fin d'itération traitée, recette jouée et acceptée (CT-09-001 à 011), CI de la PR verte ; PR #52 fusionnée dans `develop` (`bf3785b`) | [iteration-09](implementation-notes/iteration-09.md) |
| 10 | Socle front et mobile | ✅ Close le 07/12/2026 : tâches 1 à 11 réalisées, revue de fin d'itération traitée, recette jouée et prononcée OK (anomalie ANO-10-001 corrigée ; CT-10-012 iOS reporté à l'itération 11), CI de la PR verte ; branche `iteration/10_socle_front_mobile` (base du diff `f228580`) | [iteration-10](implementation-notes/iteration-10.md) |
| 11 | Identité | ✅ Close le 08/12/2026 : tâches 1 à 11 réalisées, revue de fin d'itération traitée (deux tours), recette OK avec réserves (ANO-11-001 corrigée ; CT-11-017 iOS et mesure sur appareil réel à lever au plus tard à la recette de l'itération 13), CI de la PR verte ; branche `iteration/11_identite` (base du diff `cc663bd`) | [iteration-11](implementation-notes/iteration-11.md) |
| 12 | Professionnels, établissements, vérification | ✅ Close le 11/12/2026 : tâches 1 à 13 réalisées, revue de fin d'itération traitée (REV-12-001 à 007), recette jouée et prononcée OK sans réserve (anomalies RCT-12-01 à 21 corrigées), CI de la PR verte ; branche `iteration/12_professionnels` (base du diff `3edda8a`) | [iteration-12](implementation-notes/iteration-12.md) |
| 13 | Comptes patients et environnement de recette | 🟡 En cours : Tasks 1 à 3 réalisées (trace, cahier de recette CT-13-001 à 026, contrat et clients régénérés) ; point d'arrêt 1 en attente de validation de l'utilisateur (contrat, textes de consentement) ; branche `iteration/13_comptes_patients` (base du diff `c69aeb0`) | [iteration-13](implementation-notes/iteration-13.md) |
| 14 | Annuaire | 🟡 En cours : Tasks 1 à 12 et Task 13 Step 1 réalisées, revues de fin d'itération traitées (REV-14-001 à 015) ; recette jouée avant la fusion (18 et 21/12/2026, web sur k3s, mobile sur téléphone USB), sauf CT-14-023 et CT-14-024 ; amorçage de Flux, CT-13-026 partie 1 et clôture des itérations 13 et 14 après la fusion ; branche `iteration/14_annuaire` (base du diff `65457a0`) | [iteration-14](implementation-notes/iteration-14.md) |
| 15 | Agenda et disponibilités | 🟡 En recette : Tasks 1 à 10 réalisées (points d'arrêt 1 à 4 commités) et Task 11 étape 1 (documentation, seuils) ; **non close** : campagne manuelle, revue de fin d'itération, CI de la PR ; D17 (clôture des itérations 13 et 14) à relever par l'utilisateur ; branche `iteration/15_agenda` (base du diff `3dcdc08`) | [iteration-15](implementation-notes/iteration-15.md) |
| 16 | Réservation et notifications | 🟡 En recette : Tasks 1 à 10 et 12 réalisées (points d'arrêt 1 à 4 commités), Task 11 en cours ; campagne mobile jouée le 24/12/2026 ; **non close** : campagne web, revue de fin d'itération, CI de la PR | [iteration-16](implementation-notes/iteration-16.md) |
| 17 | Paiement en ligne | 🟡 Réalisée, recette à jouer : Tasks 1 à 11 commitées (points d'arrêt 1 à 4), documentation de la Task 12 rédigée ; **non close** : revue de fin d'itération, campagne manuelle, CI de la PR ; branche `iteration/17_paiement_en_ligne` (base du diff `bd6bc418`) | [iteration-17](implementation-notes/iteration-17.md) |
