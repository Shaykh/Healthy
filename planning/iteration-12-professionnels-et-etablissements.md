# Iteration 12 - Professionnels, établissements, vérification

**Goal:** Un professionnel crée son compte, renseigne son profil, dépose ses justificatifs et le soumet ; il crée son établissement et ses sites, invite ses membres, définit ses actes et tarifs et règle les paramètres de l'établissement ; la vérificatrice examine les dossiers dans le back-office et les valide ou les refuse, l'administrateur de la plateforme suspend et gère les référentiels, le support retrouve un compte professionnel ; un établissement vérifié comptant un praticien vérifié passe à l'état « publié », prêt pour l'annuaire de l'itération 14.
**Architecture:** Deux nouveaux services, **Directory** (établissements, sites, référentiels, paramètres ; PostgreSQL + PostGIS) et **Compliance** (justificatifs sur stockage objet MinIO, journal d'audit des actions administratives), et l'extension de **Staff** (professionnels, appartenances, invitations, actes) selon le [DAT](../docs/cadrage/HEALTHY-Architecture-Technique.md) § 2, 3, 5.3, 6, 7, 9 et 10. Les échanges passent par l'outbox et les événements du [catalogue](../docs/events/catalogue-evenements.md) § 6 ; Staff tient les attributs Keycloak `professional_id` et `establishments` (claims livrés à l'itération 11). Premières routes métier de la plateforme : politiques POL-110, 111, 140, 141, 190 à 193, `IAccessGuard`, contrôle `x-policy`, RLS et tests croisés s'y appliquent dès la première route.
**Tech Stack:** .NET 10, ASP.NET Core, EF Core + Npgsql (+ NetTopologySuite pour PostGIS), FluentValidation, RabbitMQ (outbox existante), PostgreSQL 19 + PostGIS, MinIO (client S3), Mailpit (SMTP de développement), Keycloak 25.0 (API d'administration), xUnit, Shouldly, Moq, Testcontainers ; Angular 22.3, Angular Material, client généré (`ng-openapi-gen`), Vitest ; GitHub Actions.
**Reference executable:** `Healthy.Directory/`, `Healthy.Compliance/` (nouveaux), `Healthy.Staff/`, `Healthy.Notification/`, `Healthy.Gateway/`, `Healthy.Shared/`, `Healthy.Web/projects/{shared,pro-portal,backoffice}/`, `docker/`, `docker-compose*.yml`, `Healthy.E2E/`, `.github/workflows/` ; contrats : [`openapi.yaml`](../docs/api-reference/openapi.yaml) (tags Établissements, Professionnels, Vérification, Administration, référentiels) ; [catalogue](../docs/events/catalogue-evenements.md) § 6 ; [spécifications « Comptes »](../docs/cadrage/HEALTHY-Specifications-Fonctionnelles-Comptes.md) (US-007 à US-015, US-019 ; RG-010 à RG-019, RG-082, RG-083 ; § 3 cycle de vie, § 5 écrans) ; [chapeau](../docs/cadrage/HEALTHY-Specifications-Fonctionnelles.md) § 3.2 et § 5 (paramètres) ; [sécurité](../docs/cadrage/HEALTHY-Securite.md) § 4 (POL-110 à 193) et § 8 (audit) ; [guide de conception](../docs/cadrage/HEALTHY-Guide-Conception-Technique.md) A.1 à A.12, B.2, D.2, D.3.

## Analyse de l'itération 11 et de l'existant

- **Itération 11 close le 08/12/2026** : realms `patients` et `professionals`, authenticator OTP SMS, deux émetteurs dans les services et la Gateway, politiques POL-100 à POL-193 (constante = identifiant), `IAccessGuard` (`self`, `self-or-guardian`, `active-establishment`), `ICurrentUser`, contrôle `x-policy` (`legacy-policies.txt`), sélecteur d'établissement du portail pro. **Aucune route de `openapi.yaml` n'est encore servie** par une implémentation de la plateforme : cette itération livre les premières.
- **Attributs Keycloak** : `establishments` (JSON), `professional_id` et `mfa_required` sont renseignés **à la main** dans le realm exporté ; l'itération 11 a prévu leur alimentation par Staff ici (D5, D6). Le realm `professionals` n'autorise pas l'inscription (`registrationAllowed: false`) et n'a pas de serveur SMTP.
- **Staff existant** : agrégat hérité `Staff` (nom, matricule, service, planning) et routes `/api/staff` figées dans `legacy-endpoints.txt` ; aucune notion de professionnel vérifié, d'appartenance ni d'acte. Le DAT § 7 prévoit une table `professionals` « étendue de `Staff` » (D6 tranche).
- **Notification existant** : notifications **internes** seulement (table `Notification`), aucun envoi d'e-mail ni de SMS ; le port `IEmailSender` du DAT § 10 n'existe pas.
- **Infrastructure locale** : image `postgres:19-alpine` sans PostGIS ; ni MinIO ni serveur SMTP dans la pile ; la fixture Testcontainers partagée utilise `postgres:16-alpine`.
- **Écarts du contrat** relevés à la préparation (corrigés en Task 3 avant tout code, D2) : pas de route pour accepter une invitation, lister les membres, lister mes établissements, lire un établissement et ses sites côté administrateur, lister les justificatifs d'un dossier ; statut `verified` absent de `Establishment` (le cycle de vie, § 3 des spécifications, a `verified` puis `published`) ; motif de refus absent de `ProfessionalProfile` et `Establishment` (US-007 critère 2) ; option d'annulation absente de `SuspensionInput` (US-014 critère 2) ; `listPendingVerifications` servie par Staff alors qu'elle liste aussi les établissements de Directory ; événements nécessaires absents du catalogue (création d'établissement, dépôt de justificatif, refus, invitation, audit).
- **Reprises de l'itération 11** : aucune n'est due à cette itération (REV-11-008, REV-11-011, CT-11-017 et la mesure sur appareil réel vont à l'itération 13). Le check `keycloak` obligatoire sur `develop` reste à l'utilisateur.

## Objectif

Livrer le parcours « le Dr Kouassi rejoint la plateforme » (chapeau § 3.2) de bout en bout, jusqu'à l'état « publié » : comptes professionnels, profils et justificatifs, établissements, sites, membres, actes, paramètres, vérification et suspension en back-office, référentiels ; avec les services Directory et Compliance, l'extension de Staff, la synchronisation des claims Keycloak et l'envoi d'e-mails.

## Périmètre

**Inclus :** US-007, US-008, US-009, US-010, US-011 (critère 2 ; critère 1 jusqu'à l'API, D1), US-012, US-013 (jusqu'à l'état `published`, D1), US-014 (critère 1 : statut et événements ; D1), US-015, US-016 (comptes professionnels, D1), US-019 (critère 1 ; critère 2 : valeurs versionnées, D11) ; services Directory et Compliance ; extension de Staff ; synchronisation Keycloak (D7) ; e-mails (D8) ; MinIO, PostGIS, Mailpit ; écrans du portail pro et du back-office ; parcours E2E 3.2 ; journal d'audit des actions administratives (ADM-020, D14).

**Exclus :** US-016 pour les comptes **patients** (`supportSearchAccounts`, servie par Patient : itération 13, avec US-018, D1) ; recherche dans l'annuaire, fiches publiques, projection `search_entries` (itération 14 : la visibilité « dans les 2 minutes » de US-013 et l'absence du profil suspendu dans les résultats de US-014 s'y vérifient) ; blocage des réservations, annulation et remboursement des rendez-vous d'un suspendu (itérations 16 et 17, sur les événements livrés ici) ; application du délai en vigueur à la réservation (itération 16, D11) ; paramètres de la plateforme `getPlatformSettings` et `updatePlatformSettings` (US-083, itération 19 : les bornes sont des constantes ici, D11) ; OpenBao et SSE-KMS (itération 19, D5) ; analyse antivirus des justificatifs (risque consigné) ; carte des sites (itération 14, D16) ; application Pro mobile (itération 15) ; consentements, journal d'accès du patient, catalogue CMU de Compliance (itérations 13 et 14) ; migration des routes héritées `/api/staff`.

### Choix de cadrage

| N° | Décision | Justification |
| --- | --- | --- |
| D1 | **Découpage des US** : **US-016 partielle** (décision de l'utilisateur du 08/12/2026) : ici, le support retrouve un **compte professionnel** par e-mail (identité, statut de vérification, établissements et rôles, sans justificatif), consultation journalisée (RG-019, D14) ; la recherche des comptes **patients** par téléphone (`supportSearchAccounts`, servie par Patient, qui n'a de profils qu'à l'itération 13) suit à l'itération 13 avec US-018, et les « rendez-vous sans motif » à l'itération 16. Critères livrés jusqu'à l'API ici et vérifiés par l'itération consommatrice : US-011 c1 (fiche publique, 14), US-013 (visibilité dans l'annuaire, 14), US-014 c1 (résultats et créneaux, 14 et 16) et c2 (annulation et remboursement, 16 et 17), US-019 c2 (délai à la réservation, 16). La matrice de traçabilité porte ces renvois. | Une US n'est recettée que lorsqu'un écran ou une route permet de l'observer ; les événements publiés ici sont le contrat des itérations suivantes. Pour US-016, l'utilisateur a préféré livrer dès maintenant l'assistance aux professionnels, premiers utilisateurs de la plateforme (alternative écartée : tout reporter à l'itération 13). |
| D2 | **Contrat d'abord (Task 3)**, corrections de `openapi.yaml` (ajouts, P8) : `getMyEstablishments` (`GET /api/v1/establishments/mine`, Directory, POL-110) ; `getEstablishment` et `listSites` (`GET /api/v1/establishments/{id}`, `GET …/sites`, Directory, POL-111) ; `listMembers` (`GET /api/v1/memberships`, Staff, POL-111) ; `getInvitation` et `acceptInvitation` (`GET`, `POST /api/v1/invitations/{token}[/accept]`, Staff, POL-140, `self` : l'e-mail du jeton doit être celui de l'invitation) ; `listVerificationDocuments` (`GET /api/v1/documents?subjectId=`, Compliance, POL-191) ; **`listPendingVerifications` scindée** en `listPendingProfessionalVerifications` (`GET /api/v1/verifications/professionals`, Staff) et `listPendingEstablishmentVerifications` (`GET /api/v1/verifications/establishments`, Directory), même schéma `PagedVerifications` ; `getProfessionalForVerification` et `getEstablishmentForVerification` (dossier du back-office, POL-190) ; `supportSearchProfessionals` (`GET /api/v1/support/professionals?email=`, Staff, POL-193, schéma `SupportProfessionalAccount` : identité, e-mail, statut de vérification, appartenances et rôles ; aucun justificatif ni motif de refus) (D1). Schémas : `Establishment.status` + `verified`, + `rejectionReason`, `publicationBlockers` ; `ProfessionalProfile` + `rejectionReason`, `orderNumber`, `gender`, `bio`, `documents` ; `SuspensionInput` + `cancelUpcomingAppointments` (défaut `false`) ; `Membership` + `professionalEmail`, `expiresAt`, statut `expired`. Catalogue § 6 : D8, D9, D14 et fiches (§ 4) de chaque événement publié ici. | Règle « contrat d'abord » (`CLAUDE.md`) ; chaque ajout répond à un critère d'acceptation ou à un écran du § 5. La scission évite qu'un service serve des données d'un autre (DAT P2) ; alternative : Staff tient une projection des établissements soumis (un événement de plus, une duplication). |
| D3 | **Service Directory** (nouveau, `Healthy.Directory/`, structure type DAT § 2, base `HealthyDirectory` avec `postgis`, `unaccent`, `pg_trgm`) : `establishments` (racine d'établissement : `id` = `establishment_id`), `sites` (`location geography(Point)`, index GiST), `establishment_settings` (D11), référentiels `specialties`, `professions`, `communes`, `neighbourhoods` (transverses, non soumis à la RLS), projection `establishment_practitioners` (D10). Politique RLS sur chaque table d'établissement, créée dans la migration. Les actions du back-office sur un établissement (`verify`, `reject`, `suspend`) **positionnent explicitement le contexte d'établissement de la cible** avant d'écrire (même mécanisme que les consommateurs, DAT § 3) ; la file des établissements en attente est lue par une vue `pending_establishment_verifications` (+ vue `practitioner_establishments`, décision PA2) sous un rôle de lecture « système » réservé à Directory, **signalé par un test d'architecture** (DAT § 3 : seule exception autorisée). | DAT § 3, 6 et 7. Le rôle système est circonscrit à une vue en lecture seule, sans donnée personnelle. |
| D4 | **Service Compliance** (nouveau, `Healthy.Compliance/`, base `HealthyCompliance`) livré ici pour deux usages : `verification_documents` (métadonnées : `subject_kind`, `subject_id`, `kind`, `file_name`, `content_type`, `size_bytes`, `object_key`, `uploaded_by`, `uploaded_at`) et `admin_audit_log` (ajout seul, D14). Droits de dépôt (POL-140) : justificatif de professionnel si `subjectId` = claim `professional_id` ; justificatif d'établissement si le claim `establishments` donne `establishment_admin` sur `subjectId` ; sinon `404`. Lecture (POL-191) : le professionnel ou l'administrateur d'établissement propriétaire, ou `verifier` et `platform_admin` ; **chaque lecture par un rôle de plateforme est écrite dans `admin_audit_log`** (US-012 critère 1). Consentements, journal d'accès et catalogue CMU : itérations 13 et 14. | DAT § 5.3 et § 7 ; un justificatif n'est pas une donnée de santé, mais une donnée personnelle sensible (pièce d'identité). |
| D5 | **Stockage objet** : port `IDocumentStore` (`PutAsync`, `GetReadUrlAsync`, `DeleteAsync`) dans Compliance.Application ; adaptateur S3 (`AWSSDK.S3`, Apache-2.0, compatible MinIO) et **simulateur** en mémoire activable par configuration (`DocumentStore:Provider` = `S3` ou `Simulator`). MinIO dans `docker-compose.yml` (image épinglée par digest, AGPL-3.0 acceptée en usage interne, décision C10), seau `healthy-verification-documents` privé créé au démarrage, **chiffrement côté serveur avec une clé statique de développement** (`MINIO_KMS_SECRET_KEY`) en attendant OpenBao (itération 19). Liens signés de **5 minutes**, émis avec l'URL publique de MinIO (`DocumentStore:PublicEndpoint`, distincte de l'URL interne en pile Docker). Fichiers acceptés : PDF, JPEG, PNG, **10 Mo au plus**, type vérifié par la signature du contenu (pas l'extension), nom de fichier assaini ; clé d'objet = identifiant aléatoire (jamais le nom fourni). | DAT § 8 et § 10 ; convention « intégration externe derrière un port avec simulateur ». L'écart hôte interne/hôte public a déjà coûté un correctif pour Keycloak (itération 11, D24). |
| D6 | **Extension de Staff** : nouveaux agrégats `Professional` (`keycloak_user_id` unique, identité, `profession`, `specialty_codes`, `order_number`, `gender`, `bio`, `verification_status` selon le § 3 des spécifications, `rejection_reason`, `submitted_at`, `verified_at`, `verified_by`), `Membership` (`professional_id` nullable tant que l'invitation n'est pas acceptée, `establishment_id`, `roles`, `status` invited, active, revoked, expired ; jeton d'invitation stocké par son empreinte SHA-256, `expires_at` = +7 jours) et `Act` (`establishment_id`, `professional_id`, `label`, `duration_minutes`, `fee_xof`, `deposit_xof`, `cmu_covered`, `online_booking`). **L'agrégat hérité `Staff` et ses routes ne changent pas** (tables distinctes) : écart au DAT § 7 (« étendue de `Staff` ») consigné. `updateMyProfessionalProfile` crée le professionnel au premier appel (clé : `sub` du jeton) ; un profil `pending` ou `verified` modifié dans ses champs vérifiés (profession, numéro d'Ordre) repasse à `draft` (re-soumission). Règles : RG-010 (pièces exigées selon la profession : professions à Ordre définies dans le référentiel `professions` de Directory, reçu par `directory.referential-changed`, D15), RG-011, RG-014, RG-016, RG-017 (au moins un `establishment_admin` actif), RG-018. `memberships` et `acts` sous RLS ; `professionals` transverse. | Toucher la table héritée imposerait de migrer le back-office et l'E2E hérités dans la même itération ; deux modèles côte à côte, le plus récent faisant foi pour la plateforme. |
| D7 | **Synchronisation Keycloak par Staff** : port `IProfessionalIdentityAdmin` (`SetProfessionalIdAsync`, `SetEstablishmentsAsync`, `SetMfaRequiredAsync`) ; adaptateur HTTP sur l'API d'administration de Keycloak avec un **client confidentiel `healthy-staff-admin`** du realm `professionals` (flux client credentials, rôles de service `view-users` et `manage-users` de `realm-management`, secret par variable `HEALTHY_KC_STAFF_ADMIN_SECRET`, valeur de développement dans le realm exporté seulement) ; simulateur en mémoire pour les tests. Déclenchement : Staff **consomme ses propres événements** `staff.professional-registered` et `staff.membership-changed` (file dédiée `staff.identity-sync`, idempotence existante) et **recalcule l'attribut complet** depuis sa base (appartenances `active` du professionnel), ce qui rend la synchronisation insensible à l'ordre et rejouable depuis la DLQ. `mfa_required` suit la présence d'un rôle `establishment_admin` actif. Inscription des professionnels : `registrationAllowed` et `verifyEmail` activés dans `professionals`, SMTP du realm vers Mailpit en développement. Le portail pro rafraîchit le jeton (`updateToken` forcé) après la création du profil, la création d'un établissement et l'acceptation d'une invitation, en attendant au plus 30 s que le claim attendu apparaisse (message « création en cours » au-delà). | DAT § 3 (« synchronisées dans Keycloak par événement `staff.membership-changed` ») ; un appel direct à Keycloak dans la transaction métier serait perdu en cas d'échec. Le rôle `manage-users` est large : réduction par les permissions fines de Keycloak à l'itération 19 (risque consigné). |
| D8 | **E-mails** (point ouvert 2) : **Notification est le seul émetteur** d'e-mails ; port `IEmailSender` dans Notification.Application, adaptateur SMTP (`MailKit`, MIT) et simulateur en mémoire ; **Mailpit** (MIT, image épinglée) dans la pile de développement pour Keycloak et Notification. Les adresses e-mail parviennent à Notification par deux événements classés `personal` : `staff.professional-registered` (`ProfessionalId`, `Email`, `FirstName`, `LastName`, alimente une projection `professional_contacts`) et `staff.member-invited` (`MembershipId`, `EstablishmentId`, `Email`, `Roles`, `ExpiresAt`, lien d'invitation) ; la règle 6.3 du catalogue est précisée en ce sens (aucun téléphone ni contenu médical ; l'e-mail d'un professionnel seulement dans ces deux événements, consommés par Notification seulement). E-mails livrés : invitation, profil vérifié ou refusé (motif), établissement vérifié, refusé ou suspendu (à ses administrateurs, projection `establishment_admins` alimentée par `staff.membership-changed`), professionnel suspendu, alerte de nouvelle soumission à l'adresse de l'équipe de vérification (`Notification:VerificationTeamEmail`). Textes en français, gabarits versionnés dans Notification. | DAT § 10 (`IEmailSender`) ; un seul service porteur des gabarits et des préférences de contact. Alternative : chaque service envoie ses propres e-mails par un port partagé (aucune adresse dans les événements, mais gabarits dispersés et trois services à relier au SMTP). |
| D9 | **Création d'établissement et RG-016** : `createEstablishment` (Directory) crée un brouillon et publie `directory.establishment-created` (`EstablishmentId`, `Kind`, `CreatedByKeycloakUserId`) ; Staff crée l'appartenance du créateur avec le rôle `establishment_admin`, plus `practitioner` si l'établissement est un cabinet (`practice`) **et** que le créateur est vérifié (RG-011 prime : sinon `practitioner` est ajouté automatiquement à sa vérification). Un professionnel sans profil Staff peut créer un établissement (le profil est créé au premier appel de Staff, D6). Staff ne consomme plus `directory.establishment-verified` (aucun effet : une appartenance est active dès l'acceptation, RG-017) : correction du catalogue. | Respecte DAT P2 (aucune écriture d'un service dans la base d'un autre). |
| D10 | **Publication (RG-013) et suspension (RG-015)** : Directory tient la projection `establishment_practitioners` (`staff.membership-changed`, `staff.professional-verified`, `staff.professional-suspended`) ; un établissement `verified` passe à `published` dès qu'il compte un praticien vérifié membre actif, et revient à `verified` quand il n'en a plus (`publicationBlockers` explique pourquoi, US-009 c2). Suspension : `suspendProfessional` (Staff) et `suspendEstablishment` (Directory), motif obligatoire, `until` facultatif, `cancelUpcomingAppointments` transmis dans `staff.professional-suspended` et `directory.establishment-suspended` (consommés par Appointment et Payment aux itérations 16 et 17) ; levée de la suspension par `verifyProfessional` ou `verifyEstablishment` sur un dossier `suspended` (transition `suspended → verified` du § 3). Publication observable ici par le statut ; dans l'annuaire à l'itération 14. | Spécifications § 3 ; l'annuaire consommera les mêmes événements. |
| D11 | **Paramètres d'établissement (US-019)** : valeurs par défaut et **bornes du chapeau § 5 en constantes** (`EstablishmentSettingsBounds`, Directory.Domain) jusqu'à US-083 (itération 19, qui les rendra paramétrables) ; validation par FluentValidation (critère 1 : 100 h refusées, borne 72 h, code `directory.setting_out_of_bounds`). Chaque modification crée une **version** (`establishment_settings` : valeurs, `effective_from` = instant d'enregistrement, auteur) et publie `directory.establishment-settings-changed` avec les valeurs effectives ; la non-rétroactivité (critère 2) est appliquée par Appointment, qui fige les paramètres à la réservation (itération 16). Paramètres créés avec les valeurs par défaut à la création de l'établissement. | RG-082, RG-083 ; l'historique sert aussi l'audit. |
| D12 | **Back-office** : écrans **Vérifications** (deux files fusionnées côté client, dossier avec justificatifs ouverts par lien de 5 minutes, validation, refus avec motif obligatoire, état vide « Aucune vérification en attente »), **Suspensions** (recherche par identifiant ou nom dans les files et dossiers, suspension avec motif et option d'annulation, levée) , **Référentiels** (liste et `upsertReferential`, activation et désactivation) et **Support** (recherche d'un compte professionnel par e-mail, fiche administrative, état « Aucun résultat » ; D1) ; accès par `platform_roles` (`verifier`, `platform_admin`, `support`), chaque menu masqué sans son rôle ; client Angular généré. Les écrans hérités du back-office ne changent pas. | Spécifications § 5 (« Vérifications », « Support ») ; POL-190 à 193. |
| D13 | **Condition `own-agenda` pour les actes** (POL-141) : ajoutée à `IAccessGuard` dès maintenant (`IsOwnAgenda(professionalId)` : vrai pour un `establishment_admin` de l'établissement actif, ou pour un `practitioner` dont `professional_id` est celui de l'acte) ; Appointment la réutilisera (itérations 15 et 16). | D9 de l'itération 11 la plaçait avec Appointment ; POL-141 en a besoin dès les actes. Avance consignée. |
| D14 | **Journal d'audit des actions administratives** (sécurité § 8, ADM-020) : Staff et Directory publient `staff.admin-action-recorded` et `directory.admin-action-recorded` (`ActorId`, `ActorRoles`, `Action` : verify, reject, suspend, lift-suspension, upsert-referential, support-view (consultation d'un compte par le support, RG-019) ; `SubjectKind`, `SubjectId`, `Reason`, `OccurredAt` ; `internal`), écrits par l'outbox dans la même transaction que l'action ; Compliance les ajoute à `admin_audit_log` (aucune mise à jour ni suppression applicative, refus prouvé par un test sur la base : le rôle `healthy_app` n'a pas les droits `UPDATE` et `DELETE` sur cette table). Les lectures de justificatifs par un rôle de plateforme y sont écrites directement (D4). Consultation du journal : pas d'écran au MVP (requête SQL documentée dans `docs/RUNBOOKS.md`). | Sécurité § 8 (« journal d'audit de chaque service, publié vers Compliance », conservation 5 ans en hypothèse) ; US-012 critère 1. |
| D15 | **Référentiels** (US-015) : Directory sert `listReferentials` (POL-100) et `upsertReferential` (POL-192) pour `specialties`, `professions` (avec `requires_order_registration`), `communes`, `neighbourhoods` ; une entrée désactivée n'est plus proposée mais reste lisible par les profils qui la portent (critère 1) ; `directory.referential-changed` (`Kind`, `Code`, `Active`, attributs ; `public`) permet à Staff de valider codes de spécialité et professions (projection locale). **Données initiales** (migration de données, fichier versionné dans `Healthy.Directory.Infrastructure/Seed/`) : les 13 communes du district d'Abidjan (zone du pilote), une liste de professions et de spécialités **proposée par l'orchestrateur, à valider par l'utilisateur au point d'arrêt 1** ; les quartiers sont saisis par le back-office. | Spécifications US-015 ; zone pilote : Abidjan (architecture § 1). |
| D16 | **Portail pro** (`pro-portal`) : écrans **Profil professionnel** (identité, profession, spécialités, numéro d'Ordre, dépôt et liste des justificatifs, soumission, statut de vérification, motif de refus en bandeau `danger`, badge « Profil vérifié »), **Mon établissement** (création, informations, sites, membres et invitations, actes, paramètres, statut avec l'explication « vérifié, non publié ») et **Invitation** (lien reçu par e-mail : connexion ou inscription, puis acceptation). Position d'un site : bouton « utiliser ma position » (géolocalisation du navigateur) ou saisie de la latitude et de la longitude, la commune seule étant acceptée (US-008 c2) ; **pas de carte** ici (la bibliothèque cartographique arrive avec l'annuaire, itération 14). Sélecteur d'établissement alimenté par `getMyEstablishments` (noms) en plus du claim. Formulaires réactifs, messages d'erreur problem+json traduits (`fr`, `en`), rôles de la charte uniquement. | Spécifications § 5 ; guide B.2. Une carte sans recherche géographique n'apporte rien à la saisie. |
| D17 | **Pile et CI** : image PostgreSQL remplacée par une image **PostGIS** de même version majeure (19), épinglée par digest, pour la pile et pour une fixture Testcontainers `PostGisFixture` (Shared.Testing) ; si aucune image officielle PostGIS 19 n'existe au Step 1 de la Task 4, image construite depuis `postgres:19` avec le paquet `postgresql-19-postgis-3` (décision consignée). Bases `HealthyDirectory` et `HealthyCompliance` dans `docker/postgres/init-database.sql` (rôles `healthy_app` et `healthy_migrator`) ; image de migrations, `healthy.slnx`, `docker-compose.full.yml` (`directory-api`, `compliance-api`, `minio`, `mailpit`), Gateway (routes et clusters des nouveaux préfixes), matrice `backend`, job `integration` (projets d'intégration des deux services, règle `CLAUDE.md`), `detect-changes.sh` (règles des nouveaux dossiers), `images.yml`, seuils de couverture initiaux des nouveaux projets (cliquet). | `CLAUDE.md` (projets d'intégration ajoutés au job dans la même itération) ; DAT § 6 (PostGIS pour Directory). |
| D18 | **Traçabilité** : matrice complétée (US-007 à US-015, US-019 ; critères reportés avec l'itération de vérification, D1). | Adaptation P3. |

## Livrables

| Livrable | Chemin cible | Résultat attendu |
| --- | --- | --- |
| Note, recette, matrice | `docs/realisation/implementation-notes/iteration-12.md`, `docs/realisation/recette/iteration-12.md`, `docs/realisation/recette/matrice-tracabilite.md` | Trace, CT-12-001 à 025, D18 |
| Contrat | `docs/api-reference/openapi.yaml`, `docs/events/catalogue-evenements.md`, clients générés (Angular, Kiota) | D2, D8, D9, D14, D15 ; fiches d'événements |
| Infrastructure locale | `docker-compose.yml`, `docker-compose.full.yml`, `docker/postgres/`, `docker/keycloak/realm-professionals.json` (inscription, SMTP, client `healthy-staff-admin`), `Healthy.Shared/tests/Healthy.Shared.Testing/Containers/` | D5, D7, D17 |
| Compliance | `Healthy.Compliance/` (solution, 4 couches, tests unitaires, architecture, API, intégration) | D4, D5, D14 |
| Directory | `Healthy.Directory/` (idem) | D3, D9 à D11, D15 |
| Staff | `Healthy.Staff/src/…` (agrégats, commandes, requêtes, consommateurs, adaptateur Keycloak), tests | D6, D7, D9, D13 |
| Notification | `Healthy.Notification/src/…` (`IEmailSender`, SMTP, gabarits, consommateurs, projections) | D8 |
| Gateway | `Healthy.Gateway/src/…/appsettings*.json`, tests | D17 |
| Web | `Healthy.Web/projects/pro-portal/`, `backoffice/`, `shared/` | D12, D16 |
| E2E | `Healthy.E2E/` (parcours 3.2) | CT-12-022 |
| CI | `.github/workflows/ci.yml`, `images.yml`, `.github/scripts/detect-changes.sh`, `.github/coverage-thresholds.json` | D17 |
| Documentation | `README.md`, `CLAUDE.md`, `docs/RUNBOOKS.md` (MinIO, Mailpit, synchronisation Keycloak, journal d'audit), `docs/SECURITE.md`, `docs/CHAINE_CI_CD.md`, README des services, écarts du DAT et du guide | Alignée sur le réalisé |

## Tâches principales

### Task 1: Initialiser la trace de réalisation de l'itération 12

**Files:**
- Create: `docs/realisation/implementation-notes/iteration-12.md`
- Modify: `docs/realisation/README.md` (section « Iteration 12 - Professionnels, établissements, vérification » : contrats ci-dessus ; statut), `docs/realisation/recette/matrice-tracabilite.md`

- [x] **Step 1:** créer la branche `iteration/12_professionnels` depuis `develop` à jour (après la fusion de l'itération 11) ; consigner la référence de base (`git rev-parse HEAD`).
- [x] **Step 2:** créer la note (décisions D1 à D18, validations attendues, prérequis : Docker sous WSL pour l'intégration et la pile complète).
- [x] **Step 3:** compléter la matrice (D18) : une ligne par critère d'US de l'itération, critères reportés avec leur itération de vérification ; US-016 en deux lignes (comptes professionnels ici, comptes patients à l'itération 13).

### Task 2: Rédiger le cahier de recette

**Files:** Create: `docs/realisation/recette/iteration-12.md`

- [x] **Step 1:** cas de test dérivés des critères d'acceptation (pas-à-pas des cas manuels, e-mails lus dans Mailpit, justificatifs de test fournis dans `Healthy.E2E/TestData/`) :

| CT | Objet | Couvre | Type |
| --- | --- | --- | --- |
| CT-12-001 | Un professionnel s'inscrit (e-mail vérifié par Mailpit), crée son profil ; le jeton suivant porte `professional_id` | US-007, D7 | Auto (intégration Keycloak, E2E) + Manuel |
| CT-12-002 | Soumission sans justificatif d'inscription à l'Ordre refusée en nommant la pièce manquante ; avec les trois pièces, statut `pending` | US-007 c1, RG-010 | Auto (Domain, API) + Manuel |
| CT-12-003 | Profil refusé : motif visible, correction puis nouvelle soumission | US-007 c2, RG-014 | Auto (API) + Manuel |
| CT-12-004 | Justificatifs : PDF, JPEG, PNG de 10 Mo au plus acceptés ; autre type (signature) ou taille refusés ; dépôt pour un autre professionnel ou un établissement non administré : `404` | D4, D5 | Auto (API, intégration MinIO) |
| CT-12-005 | Création d'un établissement : le créateur en est `establishment_admin` (et `practitioner` pour un cabinet s'il est vérifié) ; le claim `establishments` le reflète après rafraîchissement | US-008 c1, RG-016, D7, D9 | Auto (intégration, E2E) + Manuel |
| CT-12-006 | Site sans position avec commune et point de repère accepté | US-008 c2, RG-012 | Auto (API) + Manuel |
| CT-12-007 | Soumission d'un établissement sans autorisation déposée refusée en l'indiquant | US-009 c1, RG-012 | Auto (API) + Manuel |
| CT-12-008 | Établissement vérifié sans praticien vérifié : « vérifié, non publié » avec l'explication ; publié dès qu'un praticien vérifié est membre actif ; revient à « vérifié » s'il le perd | US-009 c2, US-013, RG-013, D10 | Auto (Domain, intégration) + Manuel |
| CT-12-009 | `practitioner` refusé à un professionnel non vérifié (`secretary`, `reception` acceptés) ; retrait du dernier `establishment_admin` refusé ; invitation de plus de 7 jours expirée | US-010, RG-011, RG-017 | Auto (Domain, API) |
| CT-12-010 | Invitation reçue par e-mail, acceptée par le bon compte (un autre compte : `404`) ; l'établissement apparaît dans le sélecteur | US-010, D2, D8 | Auto (API, E2E) + Manuel |
| CT-12-011 | Acte de 25 min à 15 000 XOF enregistré et listé ; 7 min refusées (multiple de 5), bornes 5 et 240 ; un praticien ne gère que ses actes, l'administrateur tous | US-011 c2 (c1 : API), RG-018, D13 | Auto (Domain, API) + Manuel |
| CT-12-012 | File de vérification : dossier en attente, justificatifs ouverts par lien valable 5 minutes (expiré ensuite), lecture journalisée | US-012 c1, D4, D14 | Auto (intégration) + Manuel |
| CT-12-013 | Refus sans motif refusé ; validation : e-mail au professionnel (Mailpit) et badge « Profil vérifié » | US-012 c2, c3, D8 | Auto (API, Notification) + Manuel |
| CT-12-014 | Validation et refus motivé d'un établissement, e-mail aux administrateurs | US-013, RG-014 | Auto (API) + Manuel |
| CT-12-015 | Suspension d'un professionnel ou d'un établissement : statut `suspended`, retrait de la publication, événement avec `cancelUpcomingAppointments` ; levée | US-014 c1 (partiel, D1), RG-015, D10 | Auto (intégration, contrat d'événement) + Manuel |
| CT-12-016 | Spécialité désactivée : absente de `listReferentials` actifs, conservée sur les profils qui la portent | US-015, D15 | Auto (API) + Manuel |
| CT-12-017 | Paramètres : 100 h de délai d'annulation refusées (borne 72 h) ; une modification crée une version et publie l'événement avec les valeurs effectives | US-019 c1 (c2 : D11), RG-083 | Auto (API, contrat d'événement) + Manuel |
| CT-12-018 | Matrice des politiques des nouvelles routes (rôle dans l'établissement actif, autre établissement, rôle de plateforme, anonyme) ; égalité `x-policy` | POL-110, 111, 140, 141, 190 à 192 | Auto (API, `ContractCoverageTests`) |
| CT-12-019 | Isolation : tests croisés entre deux établissements sur `sites`, `establishment_settings`, `memberships`, `acts`, `establishment_practitioners` ; rôle système limité à la vue de la file | P4, D3 | Auto (intégration, architecture) |
| CT-12-020 | Journal d'audit : chaque validation, refus, suspension, levée et modification de référentiel y figure ; `UPDATE` et `DELETE` refusés au rôle applicatif | D14 | Auto (intégration) |
| CT-12-021 | Synchronisation Keycloak : appartenances actives → attribut `establishments` ; `mfa_required` suit `establishment_admin` ; rejouée depuis la DLQ sans effet de bord | D7 | Auto (intégration Keycloak) |
| CT-12-022 | Parcours 3.2 de bout en bout sur la pile complète : inscription, profil, justificatifs, vérification, établissement, site, acte, vérification, état `published` | Chapeau § 3.2 | Auto (E2E) |
| CT-12-023 | Contrats d'événements : chaque événement publié ici est conforme à sa fiche (champs, classification, aucune donnée hors règle 6.3) | Catalogue § 6 | Auto (tests de contrat) |
| CT-12-024 | Écrans : portail pro et back-office lisibles et utilisables (états vides, erreurs traduites, `fr` et `en`) | Spécifications § 5 | Manuel |
| CT-12-025 | Support : recherche d'un professionnel par e-mail (identité, statut, établissements, aucun justificatif) ; aucun résultat ; consultation au journal d'audit ; refusée sans `support` ni `platform_admin` | US-016 (comptes professionnels, D1), RG-019, POL-193 | Auto (API, intégration) + Manuel |

### Task 3: Mettre le contrat à jour (D2, D8, D9, D14, D15)

**Files:**
- Modify: `docs/api-reference/openapi.yaml`, `docs/events/catalogue-evenements.md`, `docs/cadrage/HEALTHY-Securite.md` (§ 4 : nouvelles opérations dans les colonnes des politiques), `docs/cadrage/HEALTHY-Architecture-Technique.md` (§ 7 : écart de D6 ; § 3 : vue de D3)
- Regenerate: `Healthy.Web/projects/shared/api/src/generated/`, `Healthy.Mobile/src/Healthy.Mobile.Core/Api/Generated/`

- [x] **Step 1:** routes et schémas de D2 (avec `operationId`, `x-service`, `x-policy`, `x-abac`, `IdempotencyKey` sur `acceptInvitation`, codes d'erreur `<domaine>.<raison>` documentés : `staff.missing_document`, `staff.practitioner_requires_verification`, `staff.last_establishment_admin`, `staff.invitation_expired`, `staff.act_duration_invalid`, `directory.missing_authorisation`, `directory.setting_out_of_bounds`, `compliance.unsupported_file_type`, `compliance.file_too_large`, `verification.reason_required`) ; `listPendingVerifications` retirée.
- [x] **Step 2:** catalogue § 6 : nouvelles lignes `staff.professional-registered`, `staff.professional-rejected`, `staff.member-invited`, `staff.admin-action-recorded`, `directory.establishment-created`, `directory.establishment-rejected`, `directory.referential-changed`, `directory.admin-action-recorded`, `compliance.verification-document-added` (`DocumentId`, `SubjectKind`, `SubjectId`, `Kind` ; consommé par Staff et Directory pour RG-010 et RG-012) ; `CancelUpcomingAppointments` dans les deux événements de suspension ; consommateurs corrigés (D9) ; règle 6.3 précisée (D8) ; fiche § 4 de chaque événement publié à cette itération, statut « Réalisé (itération 12) » posé à la Task 13.
- [x] **Step 3:** régénérer les deux clients ; `ContractCoverageTests` des services touchés toujours verts (les routes ajoutées ne sont pas encore servies : le test vérifie la couverture des routes **exposées**).
- [x] **Step 4: Vérifier**
```
cd Healthy.Web && npm run generate:api && git status --porcelain projects/shared/api
npx ng build pro-portal && npx ng build backoffice
pwsh Healthy.Mobile/scripts/generate-api.ps1
dotnet test Healthy.Staff/Healthy.Staff.slnx --filter "FullyQualifiedName~ContractCoverage"
```
Expected: clients régénérés et compilés ; liste des professions et spécialités initiales (D15) jointe au point d'arrêt 1 pour validation.

### Task 4: Préparer l'infrastructure locale et les fixtures de test (D5, D7, D17)

**Files:**
- Modify: `docker-compose.yml` (PostGIS, `minio`, `mailpit`), `docker-compose.full.yml`, `docker/postgres/init-database.sql`, `docker/keycloak/realm-professionals.json` (inscription, `verifyEmail`, SMTP, client `healthy-staff-admin`), `.env.example` si présent
- Create: `Healthy.Shared/tests/Healthy.Shared.Testing/Containers/PostGisFixture.cs`, `MinioFixture.cs`
- Test: `Healthy.Keycloak/healthy-keycloak-sms-otp/src/test/…/RealmClaimsIT.java` (inscription d'un professionnel, jeton du client `healthy-staff-admin` limité à `realm-management`)

- [x] **Step 1:** choisir et épingler les images (PostGIS 19 ou image construite, D17 ; MinIO ; Mailpit) ; licences consignées.
- [x] **Step 2:** tests rouges d'abord : extension `postgis` disponible dans la base de test ; seau MinIO privé, lien signé lisible puis expiré ; inscription d'un professionnel avec e-mail reçu par Mailpit ; le client `healthy-staff-admin` modifie un attribut d'utilisateur et ne peut pas créer de realm.
- [x] **Step 3:** implémenter ; les tests d'intégration existants passent sur l'image PostGIS sans modification.
- [x] **Step 4: Vérifier** (sous WSL)
```
docker compose up -d && docker compose ps
cd Healthy.Keycloak/healthy-keycloak-sms-otp && ./mvnw -B verify
dotnet test Healthy.Shared/Healthy.Shared.slnx --filter "Category=Integration"
```
Expected: vert ; aucun conteneur de l'utilisateur touché (projet compose distinct).

### Task 5: Créer le service Compliance (D4, D5, D14)

**Files:**
- Create: `Healthy.Compliance/` (solution, Domain, Application, Infrastructure, Api, Dockerfile ; tests Domain, Application, Api, Architecture, Integration ; `Contract/legacy-endpoints.txt` vide)
- Modify: `healthy.slnx`, image de migrations, `.github/workflows/ci.yml`, `.github/scripts/detect-changes.sh`

- [x] **Step 1:** squelette conforme au DAT § 2 (CQRS à décorateurs, `AddCqrsHandlers`, `FromServicesResolutionTests`, `ContractCoverageTests`, tests d'architecture partagés, rôles `healthy_app` et `healthy_migrator`).
- [x] **Step 2:** tests rouges d'abord : dépôt (droits de D4, types et taille de D5, clé d'objet aléatoire, `Idempotency-Key`), lecture (lien de 5 minutes, journalisation des lectures de plateforme), liste par dossier, consommation des événements d'audit (idempotente), refus de `UPDATE`/`DELETE` sur `admin_audit_log`, publication de `compliance.verification-document-added` (contrat).
- [x] **Step 3:** implémenter (port `IDocumentStore`, adaptateur S3, simulateur, migrations avec droits du rôle applicatif).
- [x] **Step 4: Vérifier**
```
dotnet test Healthy.Compliance/Healthy.Compliance.slnx --filter "Category!=Integration"
dotnet test Healthy.Compliance/Healthy.Compliance.slnx --filter "Category=Integration"   # WSL
dotnet format Healthy.Compliance/Healthy.Compliance.slnx --verify-no-changes
```
Expected: vert.

### Task 6: Créer le service Directory : établissements, sites, paramètres, référentiels (D3, D10, D11, D15)

**Files:**
- Create: `Healthy.Directory/` (même structure que la Task 5 ; `Seed/` des référentiels)
- Modify: `healthy.slnx`, image de migrations, `.github/workflows/ci.yml`, `.github/scripts/detect-changes.sh`

- [x] **Step 1:** squelette (comme Task 5) ; NetTopologySuite ; migrations avec extensions, RLS et vue de la file (D3).
- [x] **Step 2:** tests rouges d'abord : cycle de vie du § 3 (transitions permises et interdites) ; RG-012 (site complet, commune seule acceptée, autorisation déposée connue par `compliance.verification-document-added`) ; RG-013 et projection `establishment_practitioners` ; bornes et versions des paramètres (D11) ; référentiels (désactivation, D15) ; tests croisés entre deux établissements ; politiques et `x-policy` des routes servies ; contrats des événements publiés ; test d'architecture du rôle système.
- [x] **Step 3:** implémenter les routes Directory de D2 et du contrat (hors `searchDirectory`, fiches publiques et paramètres de plateforme, itérations 14 et 19) ; `[Idempotent]` sur les créations qui déclarent `IdempotencyKey`.
- [x] **Step 4: Vérifier**
```
dotnet test Healthy.Directory/Healthy.Directory.slnx --filter "Category!=Integration"
dotnet test Healthy.Directory/Healthy.Directory.slnx --filter "Category=Integration"   # WSL
dotnet format Healthy.Directory/Healthy.Directory.slnx --verify-no-changes
```
Expected: vert ; le point d'arrêt 2 joue une passe d'intégration unique sous WSL (Shared, Compliance, Directory).

### Task 7: Étendre Staff : professionnels, vérification, appartenances, invitations, actes (D6, D9, D10, D13)

**Files:**
- Modify: `Healthy.Staff/src/…` (agrégats `Professional`, `Membership`, `Act`, commandes, requêtes, contrôleurs, migrations avec RLS), `Healthy.Shared/src/…/Authorization/` (`IsOwnAgenda`, D13), `CqrsConventions` si de nouvelles interfaces apparaissent
- Test: `Healthy.Staff/tests/…`, `Healthy.Shared/tests/…`

- [x] **Step 1:** tests rouges d'abord : RG-010 (pièces selon la profession), RG-011, RG-014, RG-016 (D9), RG-017 (expiration à 7 jours, dernier administrateur, acceptation par l'e-mail du jeton), RG-018 ; transitions de vérification et suspension ; `own-agenda` ; `supportSearchProfessionals` (champs exposés, consultation journalisée, CT-12-025) ; tests croisés sur `memberships` et `acts` ; politiques des routes ; contrats de `staff.*` ; consommateurs `directory.establishment-created`, `directory.referential-changed`, `compliance.verification-document-added` idempotents.
- [x] **Step 2:** implémenter ; les routes héritées `/api/staff` et leurs tests restent inchangés ; `legacy-endpoints.txt` inchangé (ne fait que décroître).
- [x] **Step 3: Vérifier**
```
dotnet test Healthy.Staff/Healthy.Staff.slnx --filter "Category!=Integration"
dotnet test Healthy.Shared/Healthy.Shared.slnx --filter "Category!=Integration"
dotnet format Healthy.Staff/Healthy.Staff.slnx --verify-no-changes
```
Expected: vert.

### Task 8: Synchroniser les claims Keycloak depuis Staff (D7)

**Files:**
- Create: port `IProfessionalIdentityAdmin` (Staff.Application), adaptateur Keycloak et simulateur (Staff.Infrastructure), consommateur `staff.identity-sync`
- Test: `Healthy.Staff/tests/Healthy.Staff.IntegrationTests/` (conteneur Keycloak de l'image du dépôt, realm `professionals` importé)

- [x] **Step 1:** tests rouges d'abord : attribut `establishments` recalculé depuis les appartenances actives (ajout, changement de rôles, révocation, expiration) ; `professional_id` posé à l'inscription du profil ; `mfa_required` ajouté puis retiré ; rejeu du même message sans double effet ; Keycloak indisponible : message en reprise puis DLQ (CT-12-021).
- [x] **Step 2:** implémenter ; secret du client par configuration (`Keycloak:Admin:ClientSecret`), jamais journalisé.
- [x] **Step 3: Vérifier** : `dotnet test Healthy.Staff/Healthy.Staff.slnx --filter "Category=Integration"` (WSL) ; vert.

### Task 9: Envoyer les e-mails par Notification (D8)

**Files:**
- Modify: `Healthy.Notification/src/…` (`IEmailSender`, adaptateur SMTP, simulateur, gabarits `fr`, consommateurs, projections `professional_contacts` et `establishment_admins`, migrations), `docker-compose.full.yml` (SMTP vers Mailpit)
- Test: `Healthy.Notification/tests/…`

- [x] **Step 1:** tests rouges d'abord : un e-mail par événement de D8, destinataire issu de la projection, aucun e-mail en double au rejeu ; gabarits sans donnée hors du besoin ; adresse journalisée masquée ; échec SMTP : reprise puis DLQ.
- [x] **Step 2:** implémenter.
- [x] **Step 3: Vérifier**
```
dotnet test Healthy.Notification/Healthy.Notification.slnx --filter "Category!=Integration"
dotnet test Healthy.Notification/Healthy.Notification.slnx --filter "Category=Integration"   # WSL
```
Expected: vert.

### Task 10: Brancher la Gateway et jouer le parcours 3.2 sur la pile complète (D17)

**Files:**
- Modify: `Healthy.Gateway/src/…/appsettings*.json` (routes `/api/v1/establishments`, `/api/v1/directory`, `/api/v1/professionals`, `/api/v1/verifications/…`, `/api/v1/memberships`, `/api/v1/invitations`, `/api/v1/acts`, `/api/v1/documents` ; clusters `directory-api`, `compliance-api`), `Healthy.Gateway/tests/…` (`ContractCoverageTests`), `docker-compose.full.yml`, `Healthy.E2E/`, `.github/workflows/ci.yml` (job `e2e`), `images.yml`
- Test: `Healthy.E2E/` (CT-12-022)

- [x] **Step 1:** test E2E rouge d'abord : parcours 3.2 complet avec un professionnel inscrit par l'API de Keycloak (client `healthy-e2e`), une vérificatrice et un administrateur de plateforme du realm de développement, e-mails lus par l'API de Mailpit ; tests E2E existants inchangés.
- [x] **Step 2:** implémenter le routage ; taille maximale des requêtes de dépôt (10 Mo + marge) alignée entre la Gateway et Compliance.
- [x] **Step 3: Vérifier** (sous WSL, une passe pour le point d'arrêt)
```
docker compose -f docker-compose.yml -f docker-compose.full.yml up -d --build && dotnet test Healthy.E2E/Healthy.E2E.slnx
dotnet test Healthy.Gateway/Healthy.Gateway.slnx --filter "Category!=Integration"
```
Expected: vert ; nombre de tests E2E consigné.

### Task 11: Écrans du portail pro (D16)

**Files:**
- Modify: `Healthy.Web/projects/pro-portal/src/app/` (features `profile`, `establishment`, `invitation`), `shared/establishment/` (noms via `getMyEstablishments`, rafraîchissement du jeton, D7), `shared/i18n/assets/{fr,en}.json` (`errors.staff.*`, `errors.directory.*`, `errors.compliance.*`), `Healthy.Mobile/src/Healthy.Mobile.Core/Resources/` (clés `errors.*`, `ErrorCatalogSyncTests`)
- Test: specs Vitest

- [x] **Step 1:** tests rouges d'abord : formulaires (validations locales alignées sur le contrat, erreurs problem+json traduites), statut et motif, explication « vérifié, non publié », dépôt de fichier (type et taille vérifiés avant l'envoi), invitation (acceptation puis apparition dans le sélecteur), garde des écrans réservés à `establishment_admin`.
- [x] **Step 2:** implémenter (Angular Material, rôles de la charte, OnPush, zoneless) ; réajuster le seuil de couverture de `pro-portal` (cliquet).
- [x] **Step 3: Vérifier**
```
cd Healthy.Web && npx ng test pro-portal --watch=false --coverage && npx ng test shared --watch=false --coverage
cd Healthy.Web && npx ng lint && npx ng build pro-portal
bash .github/scripts/check-hardcoded-colors.sh Healthy.Web/projects
dotnet test Healthy.Mobile/tests/Healthy.Mobile.Core.Tests
```
Expected: vert.

### Task 12: Écrans du back-office (D12)

**Files:**
- Modify: `Healthy.Web/projects/backoffice/src/app/features/` (`verifications`, `suspensions`, `referentials`, `support`), navigation selon `platform_roles`, traductions
- Test: specs Vitest

- [x] **Step 1:** tests rouges d'abord : file fusionnée et état vide, dossier et ouverture des justificatifs, refus sans motif bloqué, suspension avec option d'annulation, référentiels, support (recherche, fiche, aucun résultat) ; chaque menu masqué sans son rôle de plateforme.
- [x] **Step 2:** implémenter ; seuil de couverture du back-office (cliquet).
- [x] **Step 3: Vérifier** *(réalisé : tests, lint et build verts ; le parcours manuel sur la pile complète reste à jouer par l'utilisateur à la recette)*
```
cd Healthy.Web && npx ng test backoffice --watch=false --coverage && npx ng lint && npx ng build backoffice
```
Expected: vert ; parcours manuel du portail pro et du back-office constaté sur la pile complète et consigné.

### Task 13: Documenter et préparer la campagne

**Files:**
- Modify: `README.md`, `CLAUDE.md` (nouveaux services, MinIO, Mailpit, variables `HEALTHY_KC_STAFF_ADMIN_SECRET` et MinIO), `docs/RUNBOOKS.md` (MinIO, Mailpit, rejouer la synchronisation Keycloak, consulter le journal d'audit), `docs/SECURITE.md`, `docs/CHAINE_CI_CD.md`, README des services Directory, Compliance, Staff, Notification, écarts du DAT et du guide, statut des événements au catalogue
- Modify: note, cahier de recette, matrice

- [x] **Step 1:** documentation alignée sur le réalisé.
- [x] **Step 2:** campagne de recette : pas-à-pas des cas manuels prêts ; état constaté, limites restantes, décision de sortie proposée.
- [ ] **Step 3: Vérifier** *(non coché : ne peut être constaté qu'après le push et l'ouverture de la PR par l'utilisateur)* : CI de la PR verte (`changes`, `backend` dont Directory et Compliance, `integration`, `web`, `design-system`, `mobile`, `keycloak`, `quality`, `audit`, `e2e`, `semgrep`, `gitleaks`).

## Dépendances

- Itération 11 close (08/12/2026) ; PR fusionnée dans `develop` avant la création de la branche.
- **Utilisateur** : validation du contrat et des référentiels initiaux au point d'arrêt 1 ; recette.
- **Poste** : Docker sous WSL (intégration, pile complète, Keycloak) ; navigateur pour la recette manuelle.
- **Externe** : aucune (MinIO, Mailpit, simulateurs ; aucun relais SMTP réel avant la recette de l'itération 13).

## Critères d'acceptation

1. Un professionnel s'inscrit, renseigne son profil, dépose ses justificatifs et le soumet ; une pièce manquante est nommée ; un refus affiche son motif et permet une nouvelle soumission (US-007).
2. Il crée son établissement, dont il devient administrateur, ajoute un site (commune seule acceptée), dépose l'autorisation et soumet ; sans autorisation, la soumission est refusée (US-008, US-009).
3. Il invite des membres par e-mail ; RG-011 et RG-017 sont respectées ; l'établissement accepté apparaît dans le sélecteur (US-010).
4. Il définit ses actes selon RG-018 et règle les paramètres dans les bornes ; chaque modification de paramètres est versionnée et publiée (US-011, US-019).
5. La vérificatrice traite les dossiers dans le back-office (liens de 5 minutes, lectures journalisées, refus motivé obligatoire, e-mails) ; un établissement vérifié avec un praticien vérifié est `published`, sinon « vérifié, non publié » avec l'explication (US-012, US-013).
6. L'administrateur suspend et lève la suspension ; les événements portent l'option d'annulation ; il gère les référentiels ; le support retrouve un compte professionnel par e-mail, consultation journalisée (US-014 partiel, US-015, US-016 partiel).
7. Les claims `establishments`, `professional_id` et `mfa_required` sont tenus par Staff ; chaque nouvelle route respecte son `x-policy`, la RLS est prouvée par des tests croisés, chaque événement publié est conforme à sa fiche ; les actions administratives sont au journal d'audit.
8. Parcours 3.2 vert en E2E ; aucun test existant supprimé ou affaibli sans justification écrite ; couverture au-dessus du cliquet ; CI verte.

## Tests et validations

```
dotnet build healthy.slnx
dotnet test Healthy.<Service>/Healthy.<Service>.slnx --filter "Category!=Integration"   # Shared, Staff, Directory, Compliance, Notification, Gateway
dotnet test Healthy.<Service>/Healthy.<Service>.slnx --filter "Category=Integration"    # sous WSL : Shared, Staff, Directory, Compliance, Notification
dotnet format Healthy.<Service>/Healthy.<Service>.slnx --verify-no-changes               # chaque solution touchée
cd Healthy.Keycloak/healthy-keycloak-sms-otp && ./mvnw -B verify                         # sous WSL
cd Healthy.Web && npm ci && npm run generate:api && npx ng lint && npx ng test <projet> --watch=false --coverage && npx ng build <projet>   # shared, pro-portal, backoffice
pwsh Healthy.Mobile/scripts/generate-api.ps1 && dotnet test Healthy.Mobile/tests/Healthy.Mobile.Core.Tests
docker compose -f docker-compose.yml -f docker-compose.full.yml up -d --build && dotnet test Healthy.E2E/Healthy.E2E.slnx   # sous WSL
git status --porcelain   # vide après régénération des clients
```

Validation documentaire : `CLAUDE.md`, `README.md`, `RUNBOOKS.md`, `SECURITE.md`, `CHAINE_CI_CD.md`, README des services, catalogue (statuts et fiches), écarts du DAT ; note, cahier et matrice complets.

## Risques

| Risque | Impact | Mitigation |
| --- | --- | --- |
| Charge supérieure à l'estimation (9 j/h) : deux services nouveaux, Staff, Notification, Keycloak, deux interfaces web | Élevé | Réestimée à **≈ 11,5 j/h** (US-016 partielle incluse, D1) ; carte reportée (D16) ; quatre points d'arrêt ; un lot non terminé est reporté et consigné plutôt que livré incomplet |
| Image PostGIS indisponible pour PostgreSQL 19 | Moyen | Image construite depuis `postgres:19` (D17) ; vérifiée au premier step de la Task 4 |
| Rôle `manage-users` du client `healthy-staff-admin` trop large | Moyen | Secret hors dépôt hors développement ; jamais journalisé ; permissions fines de Keycloak à l'itération 19 (consigné en limite) |
| Liens signés inutilisables depuis le navigateur (hôte interne de MinIO) | Moyen | `DocumentStore:PublicEndpoint` (D5), vérifié par la recette manuelle (CT-12-012) |
| Justificatif malveillant (fichier piégé) | Moyen | Types limités et vérifiés par signature, taille bornée, lecture par lien vers le stockage (jamais servi par l'application) ; analyse antivirus à décider à l'itération 19 (consignée) |
| Délai entre une action et le claim à jour (synchronisation asynchrone, jeton de 5 min) | Moyen | Rafraîchissement forcé et attente bornée dans le portail (D7) ; message explicite |
| Rôle « système » de Directory qui s'étendrait au-delà de la file | Moyen | Vue en lecture seule, test d'architecture (D3) |
| E-mails dans des événements (D8) | Faible | Classification `personal`, deux événements nommés, consommateur unique, règle 6.3 précisée |

## Décision de sortie

L'itération est close quand les critères 1 à 8 sont remplis, la recette jouée et la PR fusionnée avec la CI verte. L'itération 14 (annuaire) peut alors s'appuyer sur les établissements publiés, les sites géolocalisés, les référentiels et les événements `staff.*` et `directory.*` ; l'itération 15 (agenda) sur les appartenances, les actes et `own-agenda` ; l'itération 16 sur les paramètres versionnés et les événements de suspension.

## Exécution proposée

| Point d'arrêt | Tâches | Contenu |
| --- | --- | --- |
| 1 | 1 à 3 | Trace, recette, **contrat** (OpenAPI, catalogue, clients régénérés) et référentiels initiaux : validation de l'utilisateur avant tout code de service |
| 2 | 4 à 6 | Infrastructure locale (PostGIS, MinIO, Mailpit, realm), services Compliance et Directory |
| 3 | 7 à 10 | Staff, synchronisation Keycloak, e-mails, Gateway et parcours E2E 3.2 |
| 4 | 11 à 13 | Portail pro, back-office, documentation et campagne |

Chaque point d'arrêt : implémenteur neuf (Sonnet), avec un point d'avancement par `SendMessage` environ toutes les 5 minutes ; validations unitaires des solutions touchées, intégration et pile complète sous WSL en une passe ; relecteur en contexte vierge (Opus) **une seule fois en fin d'itération** ; message de commit proposé à chaque point d'arrêt (Conventional Commits en anglais, corps `Iteration 12 (tasks x to y)`) avec la commande `git add` exacte, commit par l'utilisateur après relecture.

## Historique du plan

| Date | Modification |
| --- | --- |
| 08/12/2026 | Plan rédigé (D1 à D18) ; points ouverts 1 et 2 (D1, D8) soumis à l'utilisateur |
| 08/12/2026 | Points ouverts tranchés par l'utilisateur : D1, **US-016 partielle** ici (comptes professionnels, `supportSearchProfessionals`, écran Support, CT-12-025 ; comptes patients à l'itération 13) ; D8, e-mails envoyés par Notification seule (recommandation) ; charge ≈ 11,5 j/h |
| 08/12/2026 | Décisions de l'utilisateur au point d'arrêt 1 : (1) événement `directory.establishment-submitted` ; (2) `Name` dans `directory.establishment-verified`, `-rejected`, `-suspended` ; (3) code `directory.missing_site` ; (4) route `revokeMembership` (`DELETE /api/v1/memberships/{membershipId}`, POL-111) ; (5) jeton d'invitation conservé dans `staff.member-invited` (risque consigné) ; (6) référentiels validés, `infirmier` sans Ordre exigé ; commande `ng build shared` de la Task 3 corrigée |
| 09/12/2026 | Décisions de l'utilisateur au point d'arrêt 2 : (PA2) D3 étendu par la vue `practitioner_establishments` (établissements actifs d'un professionnel, identifiants seulement), seconde vue en lecture seule du rôle système de Directory ; DAT § 3 mis à jour ; rappels de D11 : `PT<n>H`, `PT<n>M` ou `D-1@HH:MM`, défaut `["D-1@18:00","PT2H"]` ; MinIO construit depuis les sources (`docker/minio/Dockerfile`, tag `RELEASE.2025-10-15T17-29-55Z`) ; simulateur de stockage refusé en Production ; `registrationEmailAsUsername` conservé ; levée automatique d'une suspension à `until` : limite restante |
| 09/12/2026 | Point d'arrêt 4 : Tasks 11 et 12 réalisées (portail pro et back-office, tests et builds verts ; parcours manuel à jouer à la recette), Task 13 Steps 1 et 2 (documentation, cahier de recette préparé) ; Step 3 (CI de la PR) en attente du push ; statut « en recette » |
| 11/12/2026 | Retour de recette RCT-12-14 (formulaires affichés à la demande) : plan dédié [iteration-12-rct-12-14-formulaires-a-la-demande.md](iteration-12-rct-12-14-formulaires-a-la-demande.md), confié à un implémenteur |
| 11/12/2026 | Retour de recette RCT-12-16 (présentation des écrans dans le style du tableau de bord) : plan dédié [iteration-12-rct-12-16-presentation-des-ecrans.md](iteration-12-rct-12-16-presentation-des-ecrans.md), exécuté après RCT-12-14 (décision de l'utilisateur) |
| 11/12/2026 | Retours de recette RCT-12-17 (« Mon profil » pour les rôles non soignants) et RCT-12-18 (noms repris de l'inscription) : plan dédié [iteration-12-rct-12-17-18-profil-des-membres.md](iteration-12-rct-12-17-18-profil-des-membres.md), exécuté après RCT-12-16 |
| 11/12/2026 | Retour de recette RCT-12-20 (CT-12-015, recherche des Suspensions limitée à la file en attente) : décision de l'utilisateur, deux routes de recherche réservées à `platform_admin` (`adminSearchProfessionals`, `adminSearchEstablishments`) et extension de D3 (vue `admin_establishment_search`) ; plan dédié [iteration-12-rct-12-20-recherche-administrateur.md](iteration-12-rct-12-20-recherche-administrateur.md) |
| 11/12/2026 | Retour de recette RCT-12-21 (Support : identifiant technique de l'établissement affiché) : décision de l'utilisateur, route `supportGetEstablishments` de Directory (POL-193) sur la vue `admin_establishment_search` ; plan dédié [iteration-12-rct-12-21-noms-des-etablissements-support.md](iteration-12-rct-12-21-noms-des-etablissements-support.md) |
| 11/12/2026 | Recette prononcée OK par l'utilisateur (anomalies RCT-12-01 à RCT-12-21 corrigées pendant la campagne) ; clôture à la fusion de la PR, CI verte |
| 11/12/2026 | **Itération close** : recette OK sans réserve, revue de fin d'itération traitée, CI de la PR verte |
