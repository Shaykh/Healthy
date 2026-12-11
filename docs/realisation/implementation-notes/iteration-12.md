# Iteration 12 - Notes de realisation

Professionnels, établissements, vérification : comptes professionnels, profils et justificatifs, établissements, sites, membres, actes, paramètres, vérification et suspension en back-office, référentiels, support ; services Directory et Compliance, extension de Staff, synchronisation des claims Keycloak, e-mails par Notification. Plan : [planning/iteration-12-professionnels-et-etablissements.md](../../../planning/iteration-12-professionnels-et-etablissements.md) ; cahier de recette : [recette/iteration-12.md](../recette/iteration-12.md) ; matrice : [recette/matrice-tracabilite.md](../recette/matrice-tracabilite.md).

## Portée

Livrer le parcours « le Dr Kouassi rejoint la plateforme » (chapeau § 3.2) jusqu'à l'état « publié » (voir « Périmètre » du plan). Exclus : `supportSearchAccounts` pour les comptes patients (itération 13, D1), annuaire et projection `search_entries` (itération 14), blocage et annulation des rendez-vous d'un suspendu (itérations 16 et 17), paramètres de la plateforme (itération 19), OpenBao et SSE-KMS (itération 19), antivirus des justificatifs, carte des sites, application Pro mobile, consentements et journal d'accès du patient, migration des routes héritées `/api/staff`.

## Decisions initiales

**Référence de base** : branche `iteration/12_professionnels`, **déjà créée** avant l'implémentation à partir de `develop` (fusion de l'itération 11) ; le plan de l'itération y est commité en `3edda8a907c072fa32c6da62d6a5d697e438e7b2` (`docs(planning): plan iteration 12`). **La référence de base du diff à relire est `3edda8a`** (`git diff 3edda8a`).

Décisions du plan (voir « Choix de cadrage » du plan, reprises telles quelles ; D1 et D8 tranchées par l'utilisateur le 08/12/2026) :

| ID | Décision (résumé) | Statut |
| --- | --- | --- |
| D1 | US-016 partielle : comptes professionnels ici (`supportSearchProfessionals`), comptes patients à l'itération 13 ; critères reportés avec leur itération de vérification | Plan ; contrat **posé (Task 3)** |
| D2 | Contrat d'abord : routes et schémas ajoutés, `listPendingVerifications` scindée | Plan ; **livré (Task 3)** |
| D3 | Service Directory (PostGIS, RLS, vue de la file sous rôle système signalé par un test d'architecture) | Plan ; Task 6 |
| D4 | Service Compliance : justificatifs et `admin_audit_log` | Plan ; Task 5 |
| D5 | Port `IDocumentStore`, adaptateur S3 (MinIO), simulateur ; liens signés de 5 minutes ; PDF, JPEG, PNG de 10 Mo au plus | Plan ; Tasks 4 et 5 |
| D6 | Extension de Staff : `Professional`, `Membership`, `Act` ; agrégat hérité `Staff` inchangé | Plan ; Task 7 |
| D7 | Synchronisation Keycloak par Staff (client `healthy-staff-admin`, événements propres, recalcul complet) | Plan ; Task 8 |
| D8 | E-mails par Notification seule (`IEmailSender`, MailKit, Mailpit) ; règle 6.3 précisée | Plan ; règle **posée (Task 3)**, code Task 9 |
| D9 | `directory.establishment-created` ; RG-016 par Staff ; Staff ne consomme plus `directory.establishment-verified` | Plan ; contrat **posé (Task 3)** |
| D10 | Publication (RG-013) et suspension (RG-015), levée par `verify*` sur un dossier suspendu | Plan ; contrat **posé (Task 3)**, code Tasks 6 et 7 |
| D11 | Paramètres d'établissement : bornes en constantes, versions, événement | Plan ; contrat **posé (Task 3)**, code Task 6 |
| D12 | Back-office : Vérifications, Suspensions, Référentiels, Support | Plan ; Task 12 |
| D13 | Condition `own-agenda` ajoutée à `IAccessGuard` | Plan ; Task 7 |
| D14 | Journal d'audit des actions administratives (`*.admin-action-recorded`, `admin_audit_log`) | Plan ; contrat **posé (Task 3)**, code Tasks 5 à 7 |
| D15 | Référentiels (`listReferentials`, `upsertReferential`, `directory.referential-changed`), données initiales | Plan ; contrat **posé (Task 3)**, listes **à valider au point d'arrêt 1** |
| D16 | Portail pro : profil, établissement, invitation ; pas de carte | Plan ; Task 11 |
| D17 | Pile et CI : image PostGIS, MinIO, Mailpit, nouveaux services | Plan ; Tasks 4 à 6 et 10 |
| D18 | Matrice de traçabilité (P3) | Plan ; **livré (Task 1)** |

## Prérequis du poste

| Prérequis | Pour | Constat au 08/12/2026 |
| --- | --- | --- |
| Docker sous WSL, copie du dépôt hors de `/mnt/c` (par exemple `~/hs-it12`), projet compose distinct (`hy-it12`) | Tests d'intégration (Testcontainers), Keycloak, pile complète, `Healthy.E2E` | Présent (Docker sous WSL, constat de l'itération 11) ; à utiliser à partir de la Task 4 |
| JDK 21 et wrapper Maven versionné | `./mvnw -B verify` (realm, client `healthy-staff-admin`) | Présent (itération 11) |
| Navigateur | Recette manuelle (portail pro, back-office, Mailpit) | À fournir (utilisateur) |
| Images PostGIS 19, MinIO et Mailpit (épinglées par digest) | Pile et fixtures | À choisir et épingler (Task 4, Step 1) |

## Validations attendues

| Quand | Validation |
| --- | --- |
| Task 1 | Note, matrice et section du `docs/realisation/README.md` ; référence de base consignée |
| Task 2 | Cahier de recette CT-12-001 à 025 rédigé |
| Task 3 | Clients Angular et Kiota régénérés et compilés ; `ContractCoverageTests` de tous les services et de la Gateway verts ; politiques (`PolicyCoverageTests`) verts |
| Tasks 4 à 6 | Point d'arrêt 2 (infrastructure locale, Compliance, Directory ; intégration en une passe sous WSL) |
| Tasks 7 à 10 | Point d'arrêt 3 (Staff, synchronisation Keycloak, e-mails, Gateway, parcours E2E 3.2) |
| Tasks 11 à 13 | Point d'arrêt 4 (portail pro, back-office, documentation, campagne) |

## Avancement des taches

| Tâche | Statut |
| --- | --- |
| Task 1 : trace de réalisation | Steps 1 à 3 faits (voir « Avancement Task 1 ») |
| Task 2 : cahier de recette | Step 1 fait : CT-12-001 à 025 rédigés dans [recette/iteration-12.md](../recette/iteration-12.md) |
| Task 3 : contrat | Steps 1 à 4 faits (voir « Avancement Task 3 ») ; **point d'arrêt 1 soumis à l'utilisateur** (contrat, référentiels initiaux, questions ouvertes) |
| Tasks 4 à 6 : infrastructure, Compliance, Directory | Faites ; point d'arrêt 2 validé le 09/12/2026 |
| Tasks 7 à 10 : Staff, synchronisation Keycloak, e-mails, Gateway et E2E | Faites ; point d'arrêt 3 validé le 09/12/2026 |
| Tasks 11 et 12 : portail pro et back-office | Faites (Vitest, lint, build verts) ; parcours manuel à jouer à la recette |
| Task 13 : documentation et campagne | Steps 1 et 2 faits ; Step 3 (CI de la PR) non constatable avant le push |

## Avancement Task 1 : trace de réalisation de l'itération 12

### Step 1 : branche

La branche `iteration/12_professionnels` existait déjà (créée par l'orchestrateur depuis `develop` ; plan commité en `3edda8a907c072fa32c6da62d6a5d697e438e7b2`) : aucune branche créée par l'implémenteur (écart au libellé du Step 1, voulu). `git rev-parse HEAD` au départ : `3edda8a907c072fa32c6da62d6a5d697e438e7b2`, arbre propre ; c'est la **référence de base du diff**.

### Step 2 : note et README

Note créée (ce document : décisions D1 à D18, prérequis, validations attendues). `docs/realisation/README.md` : section « Iteration 12 - Professionnels, établissements, vérification » ajoutée (contrats, décisions, liens) et ligne 12 ajoutée au tableau de statut (en cours).

### Step 3 : matrice de traçabilité

La matrice **existait déjà** (une section par itération) : la section « Iteration 12 - Professionnels, établissements, vérification » y est **ajoutée** (D18) : une ligne par critère d'US de l'itération (US-007 à US-015, US-016 en deux lignes, US-019), les critères reportés portant leur itération de vérification (D1).

## Avancement Task 2 : cahier de recette

`docs/realisation/recette/iteration-12.md` : CT-12-001 à CT-12-025 (exigence, tâche qui livre le cas, type, test ou procédure, statut « À jouer »), prérequis de l'environnement de recette (pile complète sous WSL, projet compose `hy-it12`, Mailpit, MinIO, justificatifs de test) et **ébauche** des pas-à-pas manuels, à compléter à la Task 13 (Step 2) avec les écrans réellement livrés.

## Avancement Task 3 : contrat

### Step 1 : `openapi.yaml`

Fichier : [docs/api-reference/openapi.yaml](../../api-reference/openapi.yaml). 79 opérations avant, **91 après** (13 ajoutées dont `revokeMembership`, décision du point d'arrêt 1 ; 1 scindée en deux). Chaque opération porte `operationId`, `x-service`, `x-policy`, `x-abac` ; les codes d'erreur de l'itération sont documentés dans la `description` de l'opération qui les produit (le contrat ne portait pas encore de description d'erreurs par opération).

Opérations **ajoutées** :

| operationId | Méthode et chemin | Service | Politique | ABAC |
| --- | --- | --- | --- | --- |
| `getMyEstablishments` | `GET /api/v1/establishments/mine` | Directory | POL-110 | none |
| `getEstablishment` | `GET /api/v1/establishments/{establishmentId}` | Directory | POL-111 | active-establishment |
| `listSites` | `GET /api/v1/establishments/{establishmentId}/sites` | Directory | POL-111 | active-establishment |
| `listPendingEstablishmentVerifications` | `GET /api/v1/verifications/establishments` | Directory | POL-190 | none |
| `getEstablishmentForVerification` | `GET /api/v1/verifications/establishments/{establishmentId}` | Directory | POL-190 | none |
| `listPendingProfessionalVerifications` | `GET /api/v1/verifications/professionals` | Staff | POL-190 | none |
| `getProfessionalForVerification` | `GET /api/v1/verifications/professionals/{professionalId}` | Staff | POL-190 | none |
| `listMembers` | `GET /api/v1/memberships` | Staff | POL-111 | active-establishment |
| `getInvitation` | `GET /api/v1/invitations/{token}` | Staff | POL-140 | self |
| `acceptInvitation` | `POST /api/v1/invitations/{token}/accept` (`Idempotency-Key`) | Staff | POL-140 | self |
| `supportSearchProfessionals` | `GET /api/v1/support/professionals?email=` | Staff | POL-193 | none |
| `revokeMembership` | `DELETE /api/v1/memberships/{membershipId}` (`204`) | Staff | POL-111 | active-establishment |
| `listVerificationDocuments` | `GET /api/v1/documents?subjectId=` | Compliance | POL-191 | self \| none |

Opération **retirée** : `listPendingVerifications` (`GET /api/v1/verifications`, Staff), remplacée par `listPendingProfessionalVerifications` et `listPendingEstablishmentVerifications` (même schéma `PagedVerifications`, D2).

Opérations **modifiées** (description, paramètres) : `listReferentials` (`kind` énuméré : `specialties`, `professions`, `communes`, `neighbourhoods` ; paramètre `includeInactive`), `submitEstablishmentForVerification`, `submitProfessionalForVerification`, `inviteMember`, `updateMemberRoles`, `createAct`, `updateAct`, `updateEstablishmentSettings`, `uploadVerificationDocument`, `verify*`, `reject*`, `suspend*` (codes d'erreur et comportement documentés).

Schémas **ajoutés** : `EstablishmentSummary`, `EstablishmentSummaries`, `Sites`, `EstablishmentVerificationFile`, `SupportProfessionalAccount`, `SupportProfessionalAccounts`, `Memberships`, `Documents`, `DocumentRef`. Schémas **modifiés** : `Establishment` (+ statut `verified`, `rejectionReason`, `publicationBlockers`), `ProfessionalProfile` (+ `rejectionReason`, `orderNumber`, `gender`, `bio`, `documents`), `SuspensionInput` (+ `cancelUpcomingAppointments`, défaut `false` ; `reason` avec `minLength: 1`), `RejectionInput` (`reason` avec `minLength: 1`), `Membership` (+ `professionalEmail`, `expiresAt`, statut `expired`), `ReferentialItem` (+ `active`, `requiresOrderRegistration`), `Document` (+ `subjectKind`, `subjectId`), `DocumentUpload` (`subjectId` obligatoire), `EstablishmentSettings` (+ `version`, `effectiveFrom` en lecture seule).

Codes d'erreur documentés : `staff.missing_document`, `staff.practitioner_requires_verification`, `staff.last_establishment_admin`, `staff.invitation_expired`, `staff.act_duration_invalid`, `directory.missing_authorisation`, `directory.setting_out_of_bounds`, `compliance.unsupported_file_type`, `compliance.file_too_large`, `verification.reason_required`.

### Step 2 : catalogue

[docs/events/catalogue-evenements.md](../../events/catalogue-evenements.md) :

- § 6.2, lignes **ajoutées** : `staff.professional-registered`, `staff.professional-rejected`, `staff.member-invited`, `staff.admin-action-recorded`, `directory.establishment-created`, `directory.establishment-rejected`, `directory.referential-changed`, `directory.admin-action-recorded`, `compliance.verification-document-added`.
- § 6.2, lignes **modifiées** : `staff.professional-submitted` (consommateur précisé), `staff.professional-verified` (republié à la levée d'une suspension ; consommateur Directory précisé), `staff.professional-suspended` (+ `CancelUpcomingAppointments` ; consommateurs Payment et Notification), `staff.membership-changed` (consommateurs : Directory, Staff pour la synchronisation, Notification ; `ProfessionalId` absent avant l'acceptation ; statuts), `staff.act-changed` (+ `Label`, `DepositXof`, `OnlineBooking`), `directory.establishment-verified` (consommateur Staff **retiré**, D9), `directory.establishment-suspended` (+ `Until`, `CancelUpcomingAppointments`).
- § 6.3 : règle sur les adresses précisée (D8) : l'e-mail d'un professionnel figure dans `staff.professional-registered` et `staff.member-invited` seulement, consommés par Notification seule.
- § 4 : nouvelle section « Plateforme (itération 12) » : fiche de chaque événement publié ici (champs, types, classes, classification de l'événement) et du journal d'audit (D14). Le statut « Réalisé (itération 12) » sera posé à la Task 13.

### Step 3 : autres documents de contrat

- [docs/cadrage/HEALTHY-Securite.md](../../cadrage/HEALTHY-Securite.md) § 4 : nouvelles opérations dans les colonnes de POL-110, 111, 140, 190, 191, 193 ; § 7 (audit) : événements et table du journal.
- [docs/cadrage/HEALTHY-Architecture-Technique.md](../../cadrage/HEALTHY-Architecture-Technique.md) § 3 (vue de la file, D3) et § 7 (statuts d'établissement, `professions`, `establishment_settings`, `establishment_practitioners`, `verification_documents`, `admin_audit_log`, **écart de D6** : `professionals` est une nouvelle table à côté de `Staff`, `memberships` à statut et jeton).
- [docs/cadrage/HEALTHY-Specifications-Fonctionnelles-Comptes.md](../../cadrage/HEALTHY-Specifications-Fonctionnelles-Comptes.md) : références de contrats des US-008, 010, 012, 013 et 016 alignées (la référence à `listPendingVerifications` disparaît).

### Step 4 : clients générés et validations (Windows, 08/12/2026)

| Commande | Résultat |
| --- | --- |
| `cd Healthy.Web; npm run generate:api` | 86 modèles, 13 services ; fichiers générés ajoutés, `list-pending-verifications.ts` supprimé ; aucun fichier généré modifié à la main |
| `npx ng build pro-portal`, `npx ng build backoffice` | verts. **Écart** : `npx ng build shared` (commande du plan) échoue avec « Project target does not exist » : `shared` est une bibliothèque sans cible `build` ; la compilation du client est constatée par la construction de `pro-portal` et de `backoffice`, qui le consomment |
| `pwsh Healthy.Mobile/scripts/generate-api.ps1` | Kiota 1.39.0, génération réussie |
| `dotnet build Healthy.Mobile/src/Healthy.Mobile.Core` | 0 avertissement, 0 erreur |
| `dotnet test Healthy.Mobile/tests/Healthy.Mobile.Core.Tests` | 97 tests verts |

Les validations des solutions .NET (`ContractCoverageTests` de chaque service et de la Gateway, solution Shared, Gateway) sont consignées dans « Validations de la Task 3 » ci-dessous.

### Référentiels initiaux (D15, validés par l'utilisateur le 08/12/2026, `infirmier` sans Ordre exigé)

Codes en kebab-case ASCII, libellés français. Le fichier de données (`Healthy.Directory.Infrastructure/Seed/`) est créé à la Task 6 ; ces listes ne sont ici qu'une **proposition de l'orchestrateur**.

**Communes** (district d'Abidjan, 13) : `abobo` Abobo ; `adjame` Adjamé ; `anyama` Anyama ; `attecoube` Attécoubé ; `bingerville` Bingerville ; `cocody` Cocody ; `koumassi` Koumassi ; `marcory` Marcory ; `plateau` Plateau ; `port-bouet` Port-Bouët ; `songon` Songon ; `treichville` Treichville ; `yopougon` Yopougon.

**Professions** (code, libellé, `requires_order_registration`) :

| Code | Libellé | Ordre exigé |
| --- | --- | --- |
| `medecin` | Médecin | oui |
| `chirurgien-dentiste` | Chirurgien-dentiste | oui |
| `pharmacien` | Pharmacien | oui |
| `sage-femme` | Sage-femme | oui |
| `infirmier` | Infirmier | **non** (décision du 08/12/2026 ; proposition initiale : oui) |
| `kinesitherapeute` | Kinésithérapeute | non |
| `psychologue` | Psychologue | non |
| `orthophoniste` | Orthophoniste | non |
| `dieteticien` | Diététicien-nutritionniste | non |
| `technicien-laboratoire` | Technicien de laboratoire | non |

**Spécialités** (code, libellé) : `medecine-generale` Médecine générale ; `medecine-interne` Médecine interne ; `pediatrie` Pédiatrie ; `gynecologie-obstetrique` Gynécologie-obstétrique ; `cardiologie` Cardiologie ; `dermatologie` Dermatologie ; `ophtalmologie` Ophtalmologie ; `orl` ORL ; `gastro-enterologie` Gastro-entérologie ; `neurologie` Neurologie ; `psychiatrie` Psychiatrie ; `rhumatologie` Rhumatologie ; `endocrinologie-diabetologie` Endocrinologie-diabétologie ; `pneumologie` Pneumologie ; `nephrologie` Néphrologie ; `urologie` Urologie ; `infectiologie` Infectiologie ; `chirurgie-generale` Chirurgie générale ; `traumatologie-orthopedie` Traumatologie-orthopédie ; `radiologie` Radiologie ; `odontologie-generale` Odontologie générale ; `orthodontie` Orthodontie.

### Écarts et choix du contrat (validés par l'utilisateur au point d'arrêt 1)

Choix faits pour combler ce que D2 ne précisait pas, sans nouvelle route ni nouvel événement au-delà du plan :

1. **Chemins des dossiers de vérification** : `getProfessionalForVerification` et `getEstablishmentForVerification` sont servies sous `/api/v1/verifications/professionals/{professionalId}` et `/api/v1/verifications/establishments/{establishmentId}` (le plan ne donnait pas de chemin ; `GET /establishments/{id}` est déjà `getEstablishment`, POL-111, établissement actif). Le dossier professionnel est un `ProfessionalProfile` (avec `documents`), le dossier d'établissement un `EstablishmentVerificationFile` (établissement, sites, justificatifs).
2. **`documents` du profil et du dossier** : liste de `DocumentRef` (identifiant et type), alimentée par la **projection** de `compliance.verification-document-added` que Staff et Directory tiennent (RG-010, RG-012) ; le détail (nom, taille) et le lien de lecture viennent de Compliance (`listVerificationDocuments`, `getVerificationDocument`).
3. **`getInvitation` et `acceptInvitation` renvoient `Membership`** (statut `invited` ou `expired`, `professionalEmail`, `expiresAt`) : pas de schéma d'invitation distinct. Le nom de l'établissement n'est pas porté par Staff (voir question 3).
4. **`uploadVerificationDocument`** : `subjectId` devient **obligatoire** (D4 en a besoin pour les droits de dépôt) ; le type de dossier se déduit de `kind` : `establishment_authorisation` = établissement, `diploma`, `order_registration`, `practice_authorisation`, `identity` = professionnel (RG-010 : l'autorisation d'exercer remplace l'inscription à l'Ordre pour les professions sans Ordre). `Document` reçoit `subjectKind` et `subjectId` (liste par dossier).
5. **Référentiels** : `ReferentialItem` reçoit `active` et `requiresOrderRegistration` (D15 les exige, `upsertReferential` active et désactive) ; `listReferentials` accepte `includeInactive` (défaut `false`) pour le back-office ; `kind` est énuméré.
6. **`EstablishmentSettings`** : `version` et `effectiveFrom` en lecture seule (D11, valeurs versionnées).
7. **`supportSearchProfessionals`** renvoie une **liste** (vide quand rien n'est trouvé) plutôt qu'un `404` : l'état « Aucun résultat » du back-office n'est pas une erreur.
8. **`getMyEstablishments`** renvoie `id`, `name`, `kind`, `status` (sans rôles : ils viennent du claim `establishments`).
9. **`publicationBlockers`** : énumération à une valeur, `no_verified_practitioner` (RG-013) ; extensible.
10. **`staff.act-changed`** : trois champs ajoutés (`Label`, `DepositXof`, `OnlineBooking`) pour que Directory (tarif affiché, US-011 c1) et Payment (acompte) n'aient pas à rappeler Staff.
11. **`staff.member-invited`** porte `InvitationLink` (D8 : « lien d'invitation ») : le jeton y figure en clair le temps du transport et de l'outbox, alors que Staff n'en garde que l'empreinte ; classé secret, jamais journalisé (voir question 2).

### Questions ouvertes pour l'utilisateur (tranchées au point d'arrêt 1, voir « Décisions du point d'arrêt 1 »)

1. **Alerte de nouvelle soumission d'un établissement** (D8 : « alerte de nouvelle soumission à l'adresse de l'équipe de vérification ») : `staff.professional-submitted` existe pour les professionnels, mais aucun événement n'annonce la soumission d'un **établissement**. Ajouter `directory.establishment-submitted` (`EstablishmentId`, `SubmittedAt`) au catalogue, ou limiter l'alerte aux professionnels ? Non ajouté en l'absence de décision.
2. **Jeton d'invitation dans un événement** : `InvitationLink` transite par l'outbox et RabbitMQ en clair (valable 7 jours, à usage unique). Alternative : Notification appelle Staff pour obtenir le lien (appel de lecture), au prix d'un couplage. Accepter l'événement tel que posé ?
3. **Nom de l'établissement dans les e-mails** (« établissement vérifié, refusé ou suspendu ») : aucun événement `directory.*` ne porte le nom. Ajouter `Name` à `directory.establishment-created` (projection côté Notification) ou rédiger les e-mails sans le nom ?
4. **Retrait d'un membre** : le contrat n'a pas de route de révocation (`revoked` existe comme statut, `updateMemberRoles` ne retire que des rôles). US-010 ne l'exige pas ; la révocation est-elle hors périmètre de l'itération ?
5. **Soumission d'un établissement sans site complet** (RG-012) : un code d'erreur dédié n'est pas dans la liste du plan (seul `directory.missing_authorisation` l'est). Réutiliser `directory.missing_authorisation` pour l'autorisation et ajouter par exemple `directory.missing_site` pour le site ?
6. **Référentiels initiaux** (D15) : valider les listes ci-dessus, dont `infirmier` (Ordre exigé, à confirmer) et `kinesitherapeute` (non, à confirmer).

### Décisions du point d'arrêt 1 (utilisateur, 08/12/2026)

Les 8 choix de contrat listés dans « Écarts et choix du contrat » (chemins des dossiers, `documents` en `DocumentRef`, `Membership` pour les invitations, `subjectId` obligatoire, champs des référentiels, liste vide du support, champs de `staff.act-changed`, `InvitationLink`) sont **validés**. Décisions complémentaires, appliquées au contrat :

1. **`directory.establishment-submitted`** ajouté (`EstablishmentId`, `SubmittedAt` ; `internal` ; Directory ; consommé par Notification pour l'alerte à l'équipe de vérification, D8) : catalogue § 6.2 et fiche § 4 ; cité dans la description de `submitEstablishmentForVerification`.
2. **`Name`** (nom public) ajouté à `directory.establishment-verified`, `-rejected` et `-suspended` (§ 6.2 et fiches § 4), pour les e-mails aux administrateurs.
3. **Code `directory.missing_site`** : soumission sans site complet (RG-012), distinct de `directory.missing_authorisation` ; documenté sur `submitEstablishmentForVerification`.
4. **`revokeMembership`** : `DELETE /api/v1/memberships/{membershipId}`, Staff, POL-111, `active-establishment` ; retire un membre actif ou annule une invitation (statut `revoked`), refuse le retrait du dernier `establishment_admin` actif (`staff.last_establishment_admin`, RG-017), publie `staff.membership-changed` (statut `revoked`), `204`, `404` hors portée. Spécifications Comptes (US-010), Sécurité § 4 (POL-111), CT-12-009 et matrice alignés. Le contrat compte désormais **91 opérations**.
5. **Jeton d'invitation** conservé dans `staff.member-invited` (`personal`, consommateur Notification seul, jeton jamais journalisé, Staff ne stocke que l'empreinte SHA-256). **Risque accepté** : le lien (donc le jeton, valable 7 jours, usage unique) transite en clair par l'outbox et RabbitMQ ; mitigations : durée courte, usage unique, acceptation réservée au compte dont l'e-mail est celui de l'invitation (`404` sinon), aucune journalisation.
6. **Référentiels (D15)** : listes validées le 08/12/2026, **sauf `infirmier` : `requires_order_registration` = non** (`kinesitherapeute` : non, confirmé par la validation d'ensemble). La section ci-dessus est mise à jour ; ce sont les données à créer à la Task 6.
7. **Plan** : commande `npx ng build shared` (inexistante) remplacée par `npx ng build pro-portal` et `npx ng build backoffice` ; ligne ajoutée à « Historique du plan ».

### Validations de la Task 3

| Commande (Windows, 08/12/2026) | Résultat |
| --- | --- |
| `ContractCoverageTests` (filtre `FullyQualifiedName~ContractCoverage`) : Staff, Notification, Patient, Appointment, Billing, Inventory, MedicalRecords, Gateway | 2 tests verts par solution (les routes ajoutées ne sont pas encore servies : le test vérifie la couverture des routes exposées) |
| `dotnet test Healthy.Shared/Healthy.Shared.slnx --filter "Category!=Integration"` (dont `PolicyCoverageTests`) | 755 tests verts (60 + 61 + 67 + 116 + 451) |
| `dotnet test Healthy.Gateway/Healthy.Gateway.slnx --filter "Category!=Integration"` | 44 tests verts |
| `dotnet test Healthy.Mobile/tests/Healthy.Mobile.Core.Tests` | 97 tests verts |

Les fichiers Kiota générés sous Windows sont écrits en CRLF ; ils ont été ramenés en LF dans la copie de travail (`.gitattributes` : `eol=lf`), sans effet sur le contenu.

Aucun test d'intégration ni Docker à ce point d'arrêt (aucun code de service).

### Task 4 : infrastructure locale et fixtures de test (D5, D7, D17)

**Images retenues (Step 1, vérifiées le 08/12/2026, épinglées par digest)**

| Composant | Image | Licence | Choix |
| --- | --- | --- | --- |
| PostgreSQL + PostGIS | `postgis/postgis:19-3.7-alpine@sha256:e26b52b9482e07093cd79d8d302f5615bf452fd9d8584e2673762fd3394a1db4` | PostgreSQL (licence BSD) ; PostGIS GPL-2.0-or-later (extension serveur) | **Image officielle existante** pour PostgreSQL 19 (PostGIS 3.7) : aucune image construite depuis `postgres:19`. Même image pour la pile et pour `PostgreSqlFixture` (parité rétablie, REV-08-009) |
| MinIO | image construite depuis `docker/minio/Dockerfile` : sources du tag `RELEASE.2025-10-15T17-29-55Z`, étape de compilation `golang:1.24.8-alpine@sha256:3d78beb1…` (Go exigé par le `go.mod` du tag), image finale `alpine:3.22@sha256:49340b34…`, utilisateur non root (10001), healthcheck `wget` (décision du point d'arrêt 2) | GNU AGPLv3, usage interne (décision C10) | **Écart au plan, tranché par l'utilisateur** : le dépôt amont `minio/minio` est archivé (avril 2026) et ses images ne sont plus accessibles ; MinIO est donc compilé depuis les sources. Même définition pour la pile (`build:` du compose) et `MinioFixture` (`ImageFromDockerfileBuilder` : une seule définition, cache de couches Docker pour ne compiler qu'une fois par poste ou par exécuteur) |
| Mailpit | `axllent/mailpit:v1.34.1@sha256:1c0beb8db617aa61841cfcbb166529a6c246f606059038e3b0bf08d609fbfb3d` | MIT | Dernière version stable |

**Livré**

- `docker-compose.yml` : image PostGIS, services `minio` (SSE par clé statique `MINIO_KMS_SECRET_KEY` de développement) et `mailpit` (SMTP 1025, boîte web 8025), volume `healthy_minio_data` ; `docker-compose.full.yml` : `directory-api` (5172) et `compliance-api` (5173) ; `.env.example` (rôle système de Directory, MinIO, Mailpit, secret du client `healthy-staff-admin`).
- `docker/postgres/` : bases `HealthyDirectory` et `HealthyCompliance` ; rôle `healthy_directory_system` (`init.sql`, mot de passe `HEALTHY_DB_DIRECTORY_SYSTEM_PASSWORD`) ; `init-directory.sql` (extensions `postgis`, `unaccent`, `pg_trgm` en superutilisateur, droits du rôle système). `docker/migrations/` : `Directory` et `Compliance` ajoutés (chaîne factice du rôle système).
- `docker/keycloak/realm-professionals.json` : `registrationAllowed`, `verifyEmail` et `registrationEmailAsUsername` actifs, SMTP vers `mailpit:1025`, client confidentiel `healthy-staff-admin` (client credentials, portée `roles`, rôles de service `view-users` et `manage-users` de `realm-management`), secret de développement `healthy-staff-admin-dev-secret` (realm exporté et `.env.example` seulement).
- Fixtures `Healthy.Shared.Testing` : `PostgreSqlFixture` (image PostGIS, héritable), `PostGisFixture` (bases avec extensions ; le rôle système est ajouté par la Task 6), `MinioFixture` (seau privé `healthy-verification-documents`, client S3) ; tests `PostGisFixtureTests` (3) et `MinioFixtureTests` (3 : seau privé, lien signé lisible puis expiré, chiffrement) dans `Healthy.Shared.Infrastructure.IntegrationTests`.
- Tests Java : `ProfessionalRegistrationIT` (inscription, e-mail reçu par Mailpit, rôle par défaut), `StaffAdminClientIT` (4 : rôles limités à la gestion des utilisateurs, mise à jour des attributs, attribution de `mfa_required`, création de realm et modification du realm refusées) ; `KeycloakFixture` démarre Mailpit sur un réseau partagé (alias `mailpit`).
- Intégration : `Directory` et `Compliance` ajoutés à la matrice `backend`, au job `integration` de `ci.yml`, à `detect-changes.sh` (et son test), à `images.yml`, à `dependabot.yml`, à l'audit NuGet, à `healthy.slnx` ; seuils de couverture initiaux `Compliance` 88 et `Directory` 77 (`coverage-thresholds.json`, mesures 89,1 % et 78,3 %).

**Écarts et choix**

1. Image MinIO (voir plus haut) : tranché au point d'arrêt 2, construction depuis les sources ; aucune référence à une image tierce ne subsiste.
2. `registrationEmailAsUsername` ajouté (non prévu au plan) : l'attribut `username` du profil d'utilisateur n'est modifiable que par l'administrateur, l'inscription libre exige donc l'e-mail comme identifiant. Conséquence : le test existant `RealmClaimsIT.Given_RepeatedWrongPasswords…` crée désormais son utilisateur avec une adresse comme identifiant et `emailVerified` (`verifyEmail` bloquerait la connexion sinon) ; assertions inchangées.
3. **Constat pour la Task 8** : le client `healthy-staff-admin` ne peut pas lire un rôle par son nom (`GET …/roles/{nom}` exige `view-realm`, 403) ; l'attribution de `mfa_required` passe par `GET …/users/{id}/role-mappings/realm/available` (le jeton porte aussi `query-users` et `query-groups`, composites de `view-users`). Un client sans `scope roles` n'obtient aucun rôle dans le jeton, donc l'API d'administration répond 403.
4. Tests écrits en même temps que l'implémentation (pas de cycle rouge/vert séparé) pour cette tâche d'infrastructure.
5. Poste WSL : le SDK installé (10.0.115) est inférieur à `global.json` (10.0.403) ; la passe d'intégration supprime `global.json` **dans la copie `~/hs-it` seulement**. La copie exclut aussi `target/` (un `target/` Windows périmé de l'authenticator faisait échouer Keycloak : `PlatformRolesMapper` introuvable).
6. Un test de `Healthy.Compliance.Infrastructure.Tests` a échoué une fois pendant la mesure de couverture (machine chargée) puis passé à la relance (non identifié, à surveiller).
7. `EventClassificationRulesTests` : le total attendu d'événements passe de 16 à 29 (13 événements de l'itération 12 ajoutés à Shared) ; les événements de Staff publiés par la Task 7 s'y ajouteront.
8. `ApiFactoryBase` (Shared.Testing) : nouveau point d'extension `ConfigureNpgsql` (fournisseur Npgsql, utilisé pour `UseNetTopologySuite` par Directory) et propriété virtuelle `MigrationConnectionString` (la migration automatique de l'hôte se fait sous le rôle propriétaire quand l'API tourne sous `healthy_app`, qui n'a pas le droit de créer dans le schéma). `PostgreSqlFixture` : `max_connections=400` (erreur `53300 too many clients` quand les fixtures de plusieurs classes cohabitent).
9. Constats de la passe d'intégration, corrigés : la migration de données `SeedReferentials` de Directory (sans Designer) passe désormais les types de colonnes à `InsertData`/`DeleteData` ; le test d'idempotence des justificatifs rejoue les mêmes octets (une autre frontière multipart change l'empreinte du corps, donc `422 idempotency.key_reused`) ; `ConsumerRoundTripTests` de Directory pré-déclare ses files avec les arguments de l'hôte consommateur (DLX `healthy.dlx`), sinon `PRECONDITION_FAILED` ; `S3DocumentStore.GetReadUrlAsync` aligne l'échéance sur la seconde (le SDK mesure la durée en secondes entières depuis la seconde courante : le lien ne dépasse jamais 300 s) et les deux tests de durée (`StorageTests`, `S3DocumentStoreTests`) acceptent 295 à 300 s au lieu de `300` exact, qui échouait par intermittence (299 à 301 selon l'instant de la seconde et le démarrage à froid) : **assertion assouplie, justifiée par la granularité du SDK**.

### Décisions du point d'arrêt 2 (utilisateur, 09/12/2026)

1. **Autres services sur l'image PostGIS** : l'orchestrateur a joué sous WSL les tests d'intégration des autres services sur l'image PostGIS, tous verts (Patient 26, Staff 30, Appointment 34, Billing 50, Inventory 24, MedicalRecords 27, Notification 33). L'écart « non vérifié » du premier compte rendu est levé.
2. **MinIO construit depuis les sources** : `docker/minio/Dockerfile` (multi-étapes, images épinglées par digest, non root, healthcheck) ; `docker-compose.yml` (`build:`) et `MinioFixture` (`ImageFromDockerfileBuilder`, choix le plus simple : une seule définition et le cache de couches de Docker) l'utilisent ; `docker/minio/*` ajouté à `detect-changes.sh` (solutions Shared et Compliance, donc job `integration`, et e2e) et à son test. `depends_on` de `compliance-api` attend désormais `minio` sain. D5 inchangé (chiffrement `MINIO_KMS_SECRET_KEY`, seau privé, liens de 5 minutes).
3. **Vue `practitioner_establishments` acceptée (PA2)** : D3 étendu (une ligne dans l'historique du plan, mention « (+ vue `practitioner_establishments`, décision PA2) » dans D3) ; DAT § 3 : le rôle système de Directory lit deux vues, identifiants seulement. Les tests d'architecture et de migration vérifient que le contexte système n'est utilisé que par ses deux lecteurs et la DI, que son modèle ne mappe que les deux vues (colonnes d'identifiants et libellés) et que les droits du rôle se limitent à `SELECT` sur les deux vues et à des colonnes précises.
4. **Rappels (RG-039, chapeau § 5)** : `EstablishmentSettings.reminders` accepte `PT<n>H`, `PT<n>M` (n de 1 à 999) ou `D-1@HH:MM` (la veille à l'heure locale de l'établissement, fuseau `Africa/Abidjan`) ; `pattern` `^(PT[1-9][0-9]{0,2}[HM]|D-1@([01][0-9]|2[0-3]):[0-5][0-9])$`, défaut `["D-1@18:00","PT2H"]` dans `openapi.yaml`, le catalogue (fiche `directory.establishment-settings-changed`) et le domaine Directory. La validation du format est dans le domaine (`EstablishmentSettings.CreateNext`, constante `ReminderPattern`) et non dans le validateur FluentValidation : seul le domaine peut répondre le code stable `directory.setting_out_of_bounds` (le décorateur de validation ne renvoie que `common.validation`), comme pour les autres bornes. Clients Angular et Kiota régénérés (Kiota converti en LF) ; `ng build pro-portal`, `ng build backoffice` et `Healthy.Mobile.Core.Tests` (97) verts.
5. **`registrationEmailAsUsername` conservé** (déviation 2 de la Task 4 acceptée).
6. **Audit** : les actions `read-document` et `read-documents`, écrites directement par Compliance (D4), sont documentées au catalogue (§ 4, journal d'audit) ; `openapi.yaml` inchangé.
7. **Simulateur de stockage interdit en Production** : `AddInfrastructureServices(configuration, environment)` refuse `DocumentStore:Provider=Simulator` en `Production` (trois tests dans `DependencyInjectionTests`, aucun modèle équivalent dans le dépôt pour le simulateur SMS, qui est un fournisseur Keycloak).
8. **Suspension** : `until` reste informatif ; la levée passe par `verify*` ; la levée automatique est une limite restante. **Task 8** : l'attribution de `mfa_required` par `GET users/{id}/role-mappings/realm/available` est acceptée.

**Validations du point d'arrêt 2 (après les décisions, 09/12/2026)**

- Windows : `dotnet build healthy.slnx` 0 erreur, 0 avertissement ; tests hors intégration : Shared 768 (Domain 60, Application 61, Architecture 67, Infrastructure 464, Web 116), Compliance 100 (Domain 39, Application 30, Infrastructure 14, Architecture 11, Api 6), Directory 149 (Domain 71, Application 35, Infrastructure 26, Architecture 14, Api 3) ; `dotnet format --verify-no-changes` propre sur les trois solutions ; `test-detect-changes.sh` passe ; `ng build pro-portal`, `ng build backoffice`, `Healthy.Mobile.Core.Tests` 97 verts.
- WSL (une passe, copie `~/hs-it`) : `docker compose up -d --build minio` : image construite, conteneur **sain** (healthcheck), utilisateur 10001, version `RELEASE.2025-10-15T17-29-55Z (go1.24.8)`, `/minio/health/ready` répond 200, puis `down` ; intégration Shared 76, Compliance 12, Directory 38 verts ; `MinioFixtureTests` (3) et Compliance (12) rejoués sur l'image corrigée. Le seau privé est créé par la fixture et par l'initialiseur de l'API Compliance (testés par les intégrations de Compliance) ; le conteneur du compose n'est vérifié que par sa santé.
- Constat : le premier `Dockerfile` passait le tag entier à `gen-ldflags.go`, qui attend l'horodatage du tag et la variable `MINIO_RELEASE` ; la commande échouait en silence et le binaire se déclarait `DEVELOPMENT.GOGET`. Corrigé (horodatage du tag, échec de la construction si les options sont vides) et vérifié par la version affichée. Un volume nommé `healthy_minio_data` créé par une révision précédente de la branche (image tierce précédente, propriétaire root) empêche le démarrage : le supprimer (`docker compose down -v`), sans effet hors de cette branche.
- Autres services sur l'image PostGIS : voir « Décisions du point d'arrêt 2 », point 1.

**Validations des Tasks 4 à 6, premier compte rendu (09/12/2026)**

- Windows : `dotnet build healthy.slnx` 0 erreur, 0 avertissement ; tests hors intégration : Shared (Domain 60, Application 61, Architecture 67, Infrastructure 464, Web 116), Compliance (Domain 39, Application 30, Infrastructure 11, Architecture 11, Api 6), Directory (Domain 59, Application 35, Infrastructure 24, Architecture 14, Api 3) ; `dotnet format --verify-no-changes` propre sur Shared, Compliance et Directory ; `test-detect-changes.sh` passe.
- WSL (pile `hs12` : PostGIS, RabbitMQ, Redis, MinIO, Mailpit, Keycloak ; arrêtée avec `docker compose down` sans `-v`) : Shared 76 tests d'intégration, Directory 38, Compliance 12 (trois passages consécutifs verts après correction), Keycloak `./mvnw -B clean verify` : 32 tests unitaires et 23 d'intégration verts (`StaffAdminClientIT` 4, `RealmClaimsIT` 11, `SmsOtpFlowIT` 6, `ProfessionalRegistrationIT` 1, `SimulatorDisabledIT` 1). Un test de Shared (`ConsumerRetryAndDlqTests…ClaimExpiry`, dépendant du temps) a échoué une fois sous charge puis passé aux deux passages suivants : à surveiller.

### Task 5 : service Compliance (D4, D5, D14)

**Livré** : `Healthy.Compliance/` (solution, Domain, Application, Infrastructure, Api, Dockerfile, port 5173) et six projets de tests (Domain, Application, Infrastructure, Api, ArchitectureTests, IntegrationTests).

- **Routes servies** : `uploadVerificationDocument` (POL-140, `self`, `[Idempotent]`, multipart), `listVerificationDocuments` et `getVerificationDocument` (POL-191). Les consentements, le journal d'accès et la CMU ne sont pas de cette tâche.
- **Port `IDocumentStore`** : adaptateur S3 (clients interne et public, liens signés de 5 minutes, chiffrement par clé SSE-KMS si configurée) et simulateur mémoire ; `DocumentStore:Provider` = `S3` (défaut) ou `Simulator` ; valeur inconnue : démarrage en échec.
- **Règles D5** : PDF, JPEG, PNG reconnus par la signature (jamais l'extension ni le `Content-Type`), 10 Mo, nom assaini, clé d'objet aléatoire `documents/{guid}` sans nom de fichier ; codes `compliance.unsupported_file_type` et `compliance.file_too_large`.
- **Événements** : publie `compliance.verification-document-added` par l'outbox (identifiants seulement, jamais le nom du fichier) ; consomme, de façon idempotente (clé métier `source_event_id`), `staff.admin-action-recorded` et `directory.admin-action-recorded` (files `compliance.staff.admin-action-recorded` et `compliance.directory.admin-action-recorded`) vers `admin_audit_log`.
- **Ajout seul (D14)** : la migration retire `UPDATE`, `DELETE` et `TRUNCATE` sur `admin_audit_log` au rôle `healthy_app` ; test sur base réelle (`AdminAuditLogAppendOnlyTests`).
- **Droits de dépôt (D4)** : pas de port local relisant le claim `establishments` ; professionnel : `IAccessGuard.IsSelfProfessional(subjectId)` ; établissement : `IAccessGuard.IsActiveEstablishment(subjectId)` **et** rôle `establishment_admin` dans `ICurrentUser.ActiveEstablishmentRoles` ; sinon `404` (`access.out_of_scope`). **Lecture de D4** : un agent de plateforme (`verifier`, `platform_admin`, `ICurrentUser.PlatformRoles`) lit tout, chaque lecture est journalisée avant la réponse ; le propriétaire lit sans journalisation ; document inconnu et hors portée renvoient le même `404`.

**Écarts et choix**

1. **Journalisation des lectures** : deux actions `read-documents` (liste) et `read-document` (lien) ajoutées à `admin_audit_log` (extension de D14, la liste du contrat ne les citait pas) ; `subject_kind` de la liste déduit du premier document, sinon `unknown` ; `document` pour un lien. **Question à l'utilisateur** : les ajouter au catalogue et à `openapi.yaml` ?
2. **`legacy-endpoints.txt`** : le plan le veut vide, mais `ContractCoverageTests` échoue sur les routes `/health`, `/health/live`, `/health/ready` (non déclarées au contrat) ; les trois lignes `ANY /health*` y sont inscrites, plafond 3, comme dans les autres services.
3. **Tests écrits après le code** pour les projets unitaires (le plan demandait des tests rouges d'abord) ; les tests d'intégration couvrent les mêmes scénarios.
4. **Pas de RLS d'établissement** : `verification_documents` et `admin_audit_log` ne sont pas multi-établissements (le sujet d'un justificatif est un professionnel ou un établissement ; le journal est un registre de plateforme) ; l'ABAC est porté par `IAccessGuard` dans les handlers. Pas de test croisé d'établissements pour cette raison. Pour un justificatif d'établissement, l'`EstablishmentId` de l'enveloppe de l'événement est le `SubjectId`.
5. **Taille de requête** : limite de corps de 12 Mio (413 au-delà, ramenée de 32 Mio au point d'arrêt 3) ; au-delà de 10 Mo et jusqu'à 12 Mio, le fichier est refusé par `compliance.file_too_large`.
6. **`AllServicePrefixes`** de Shared (préfixes de services) non étendu à Compliance ni Directory : hors périmètre de cette tâche. **Corrigé à la revue (REV-12-004)** : les deux préfixes sont ajoutés.
7. **Secrets de développement** dans `appsettings.json` (compte MinIO de dev, clé SSE de dev), surchargés par la configuration du déploiement ; `Simulator` est refusé en Production (garde ajoutée au point d'arrêt 2).
8. **Image MinIO** : construite depuis les sources (voir Task 4), fixture `MinioFixture` sur le même `Dockerfile`.

**Tests**

| Projet | Tests |
| --- | --- |
| Domain.Tests | 39 |
| Application.Tests | 30 |
| Infrastructure.Tests | 11 |
| ArchitectureTests | 11 |
| Api.Tests (ContractCoverage, FromServicesResolution, contrôleur) | 6 |
| IntegrationTests (non exécutés ici, Docker requis : à lancer sous WSL) | 11 cas : API (6), journal en ajout seul (1), consommateurs (2), S3/MinIO (2) + factory et hôte ; à ajouter au job `integration` de `ci.yml` |

`dotnet build`, `dotnet test --filter "Category!=Integration"` et `dotnet format --verify-no-changes` sur `Healthy.Compliance/Healthy.Compliance.slnx` : verts (Windows, 08/12/2026). Les tests d'intégration compilent mais n'ont pas été exécutés.

### Task 6 : service Directory (D3, D10, D11, D15)

**Livré** : `Healthy.Directory/` (solution, Domain, Application, Infrastructure, Api, Dockerfile, port 5172) et six projets de tests (Domain, Application, Infrastructure, Api, ArchitectureTests, IntegrationTests). `Healthy.Shared` : sept événements `directory.*` (`EstablishmentCreated`, `Submitted`, `Verified`, `Rejected`, `Suspended`, `SettingsChanged`, `ReferentialChanged`), `EstablishmentClaims.GetMemberships(ClaimsPrincipal)` (liste des établissements du claim, pour `getMyEstablishments`) et `PostGisFixture` (rôle système de test, chaîne `ToDirectorySystemConnectionString`).

- **Routes servies (16)** : `listReferentials` (public), `upsertReferential` (POL-192), `createEstablishment` et `getMyEstablishments` (POL-110, la création en `[Idempotent]`), `getEstablishment`, `updateEstablishment`, `submitEstablishmentForVerification`, `listSites`, `addSite` (`[Idempotent]`), `getEstablishmentSettings`, `updateEstablishmentSettings` (POL-111, `active-establishment` contrôlé dans le handler par `IAccessGuard`, `404` hors portée), `verifyEstablishment`, `rejectEstablishment`, `listPendingEstablishmentVerifications`, `getEstablishmentForVerification` (POL-190), `suspendEstablishment` (POL-192).
- **Événements publiés** (outbox, dans la transaction métier) : les sept ci-dessus et `directory.admin-action-recorded` (audit D14 : `verify`, `lift-suspension`, `reject`, `suspend`, `upsert-referential`). **Consommés** (files `directory.<routing key>`, idempotents) : `staff.membership-changed`, `staff.professional-verified`, `staff.professional-suspended`, `compliance.verification-document-added` (sujet `establishment` seulement).
- **Cycle de vie** : brouillon ou refusé, puis `pending_verification` (RG-012 : site complet puis autorisation, codes `directory.missing_site` et `directory.missing_authorisation`), puis `verified` ou `rejected` (motif obligatoire, `verification.reason_required`) ; `verified` devient `published` dès qu'un praticien vérifié est membre actif (RG-013) et redevient `verified` quand il n'en reste aucun ; `verified` ou `published` devient `suspended` ; `verifyEstablishment` lève la suspension. Transition interdite : `directory.invalid_transition`.
- **Paramètres versionnés (D11)** : chaque `PUT` crée une version (valeurs absentes conservées) ; défauts 60 jours, 2 h, 24 h, paiement sur place oui, acompte 0 %, rappels `D-1@18:00` et `PT2H` ; bornes 7 à 180, 0 à 72, 0 à 72, 0 à 100 ; hors bornes : `directory.setting_out_of_bounds`.
- **Isolation (D3)** : la RLS (`establishment_isolation`, forcée) protège `Establishments` (colonne `Id`), `Sites`, `EstablishmentSettings`, `EstablishmentDocuments` et `EstablishmentPractitioners` ; `ReferentialEntries` et `ProfessionalStates` sont transverses. **Rôle système** `healthy_directory_system` (chaîne `ConnectionStrings:DirectorySystem`, `DirectorySystemDbContext` seul) : deux vues `security_invoker` (`pending_establishment_verifications` et `practitioner_establishments`), des `GRANT SELECT` par colonne d'identifiants et de libellés et trois politiques `FOR SELECT` dédiées ; aucun contact, site ni paramètre lisible. Les `GRANT` et politiques du rôle sont dans un bloc `IF EXISTS (pg_roles)`.
- **Géographie (D17)** : `Sites.Location` en `geography(Point,4326)` (index GiST), écrite par le dépôt à partir de la latitude et de la longitude (conservées aussi en colonnes lisibles) ; position facultative.
- **Données initiales (D15)** : migration `SeedReferentials` lue dans la ressource embarquée `Seed/referentials.json` : 13 communes, 10 professions (Ordre exigé pour médecin, chirurgien-dentiste, pharmacien, sage-femme ; **non pour infirmier**), 22 spécialités.

**Écarts et choix**

1. **Contexte d'établissement lu en direct** : `DirectoryDbContext` implémente `IEstablishmentFilterSource` avec des accesseurs qui relisent le contexte à chaque requête (et non à la construction), parce que les handlers d'administration et les consommateurs appellent `IEstablishmentContextAccessor.Use(cible)` après la création du contexte scoped. Le filtre global et la RLS restent alignés (l'intercepteur relit le même contexte à chaque ouverture de connexion). Deux constructeurs (`options` seul pour `ApiFactoryBase`, `options` et `IEstablishmentContext` pour l'injection).
2. **`Establishment` n'implémente pas `IEstablishmentScoped`** (il n'a pas de `EstablishmentId` : il est l'établissement) : filtre global sur `Id` et RLS sur la colonne `Id` (`establishmentColumn: "Id"`).
3. **Bornes et motifs contrôlés dans le domaine** : le décorateur de validation de Shared ne renvoie que `common.validation` ; les codes stables (`directory.setting_out_of_bounds`, `verification.reason_required`) sortent donc du domaine, les validateurs FluentValidation ne contrôlent que la forme.
4. **Pas d'événement de domaine** : les handlers de commande écrivent l'outbox directement par `IOutboxWriter` (comme Notification), d'où `HasDomainEvents: false` dans les tests d'architecture.
5. **Une table `ReferentialEntries`** (clé `Kind`, `Code`) au lieu de quatre tables.
6. **Garde contre le désordre** : `LastEventAt` (appartenance) et `UpdatedAt` (état du professionnel) ; un événement plus ancien que l'état courant est ignoré.
7. **Site « complet »** (RG-012) : commune, adresse ou point de repère, horaires ; la position n'est pas exigée.
8. **`legacy-endpoints.txt`** : le plan le veut vide, mais `ContractCoverageTests` échoue sur les trois routes `/health` (non déclarées au contrat) ; les trois lignes `ANY /health…` y figurent (plafond 3) ; `legacy-policies.txt` est vide (plafond 0). Même choix que Compliance.
9. **Tests écrits après le code** pour les projets unitaires (le plan demandait des tests rouges d'abord) ; les tests d'intégration couvrent les mêmes scénarios sur base réelle.
10. **`ServiceAssemblies.AllServicePrefixes`** de Shared non étendu à Directory (hors périmètre). **Corrigé à la revue (REV-12-004)**.
11. **Colonnes en PascalCase** (comme Staff) : la RLS est donc créée avec `establishmentColumn: "EstablishmentId"` (ou `"Id"`), pas le défaut `establishment_id`.
12. **`PostGisFixture`** : l'initialisation crée aussi le rôle `healthy_directory_system` (mot de passe de test) et accorde `CONNECT` et `USAGE` sur la base créée, comme `docker/postgres/init-directory.sql`.

**Questions ouvertes**

1. **Rappels par défaut** : tranché au point d'arrêt 2, voir « Décisions du point d'arrêt 2 » (`D-1@18:00` ou `PT<n>H`/`PT<n>M`, défaut `["D-1@18:00","PT2H"]`).
2. **Vue de la file** : `getEstablishmentForVerification` renvoie les justificatifs connus (identifiant et type) ; le nom et le lien de lecture restent à lire chez Compliance. Confirmer qu'aucune agrégation côté Directory n'est attendue.
3. **Suspension à échéance (`until`)** : `until` reste informatif, la levée passe par `verifyEstablishment` ; la levée automatique est une **limite restante** (à planifier avec les itérations 16 et 17 si elle est voulue).

**Variables de la pile** : `ConnectionStrings__DefaultConnection` (rôle `healthy_app`, base `HealthyDirectory`), `ConnectionStrings__DirectorySystem` (rôle `healthy_directory_system`, mot de passe `HEALTHY_DB_DIRECTORY_SYSTEM_PASSWORD`), `ConnectionStrings__RabbitMQ`, `RabbitMQ__ExchangeName`, `Authentication__Realms__*`, `Redis__ConnectionString` (idempotence) ; files créées au démarrage : `directory.staff.membership-changed`, `directory.staff.professional-verified`, `directory.staff.professional-suspended`, `directory.compliance.verification-document-added`.

**Tests**

| Projet | Tests |
| --- | --- |
| Domain.Tests | 59 |
| Application.Tests | 35 |
| Infrastructure.Tests | 24 |
| ArchitectureTests | 14 |
| Api.Tests (ContractCoverage, FromServicesResolution) | 3 |
| IntegrationTests (non exécutés ici, Docker requis : à lancer sous WSL) | 38 cas : RLS croisée par table (14), rôle système (13), données initiales et géographie (5), parcours API (5), consommateurs sur le courtier (1) ; à ajouter au job `integration` de `ci.yml` par le parent |

`dotnet build`, `dotnet test --filter "Category!=Integration"` (135 tests) et `dotnet format --verify-no-changes` sur `Healthy.Directory/Healthy.Directory.slnx` : verts (Windows, 08/12/2026). Risque non vérifié : le filtre en direct et les politiques du rôle système ne sont exercés que par les tests d'intégration (passe WSL du parent).

### Task 9 : e-mails par Notification (D8)

**Livré** : `Healthy.Notification` envoie les e-mails de la plateforme ; `Healthy.Shared` reçoit les cinq événements de Staff nécessaires (`ProfessionalRegistered`, `ProfessionalSubmitted`, `ProfessionalRejected`, `MemberInvited`, `ActChanged`), classés par l'orchestrateur avant les tâches 7 et 9 (`personal` pour les deux événements qui portent une adresse, `internal` pour les autres ; la règle de classification de Staff est adaptée en conséquence, voir « Tests existants modifiés »).

- **Port et adaptateurs** : `IEmailSender` (`Notification.Application.Email`), adaptateur SMTP `SmtpEmailSender` (MailKit 5.0.0, MIT, ajouté à `Directory.Packages.props`) et `SimulatorEmailSender` (mémoire) ; sélection par `Email:Provider` = `Smtp` (défaut) ou `Simulator`, valeur inconnue : démarrage en échec, simulateur **refusé en Production** (même garde que `DocumentStore`). `Email:Smtp:Host` est exigé pour l'adaptateur SMTP (échec à la résolution).
- **Envoi dédupliqué** : `EmailDispatcher` écrit une trace `EmailDeliveries` `(SourceEventId, Template, Recipient)` (index unique) **après** l'envoi réussi ; un rejeu (même `EventId`, autre `MessageId`) n'envoie rien. La trace ne contient ni adresse ni contenu (destinataire = clé opaque : identifiant du professionnel, de l'appartenance ou `verification-team`). Un échec SMTP laisse l'exception remonter : reprise différée puis file morte (mécanisme du consommateur de Shared).
- **Journaux** : adresse masquée (`k***@domaine`, `MaskedEmail`), ni objet ni corps (donc jamais le lien d'invitation) ; testé.
- **Gabarits** (`EmailTemplates`, version `1`, français, texte brut) : invitation, profil vérifié, profil refusé (motif), professionnel suspendu (motif, fin prévue), établissement vérifié, refusé (motif), suspendu (motif, fin prévue), alerte professionnel soumis, alerte établissement soumis. Aucun identifiant interne ni donnée de santé ; l'établissement est nommé par le champ `Name` des événements `directory.establishment-*` (PA1).
- **Consommateurs (11 files `notification.<routing key>`)** : `staff.professional-registered` (projection `ProfessionalContacts`, pas d'e-mail), `staff.membership-changed` (projection `EstablishmentAdmins`), `staff.member-invited` (invitation à l'adresse de l'événement), `staff.professional-verified`, `-rejected`, `-suspended` (au contact projeté ; contact absent : exception transitoire, donc reprise puis file morte), `directory.establishment-verified`, `-rejected`, `-suspended` (à chaque administrateur actif ; un administrateur sans contact projeté est ignoré avec un avertissement), `directory.establishment-submitted` et `staff.professional-submitted` (alerte à `Notification:VerificationTeamEmail`, ignorée si l'adresse n'est pas configurée, décision PA1).
- **Projections (choix confirmé par l'orchestrateur)** : `ProfessionalContacts` est **transverse** (un professionnel n'appartient pas à un établissement) : ni `IEstablishmentScoped` ni RLS. `EstablishmentAdmins` est par établissement : `IEstablishmentScoped`, **RLS dans la migration** (`EnableEstablishmentRls`, colonne `EstablishmentId`), le consommateur positionne le contexte de l'établissement de l'enveloppe (`IEstablishmentContextAccessor.Use`) et un **test croisé entre deux établissements** (`EstablishmentAdminsRlsTests`) le prouve. `NotificationDbContext` lit le contexte en direct (comme Directory) et garde son constructeur à un paramètre.
- **Migration** `20261209103244_AddEmailProjections` (trois tables, RLS de `EstablishmentAdmins`). **Configuration** : `Email:*` et `Notification:VerificationTeamEmail` dans `appsettings.json` (SMTP `localhost:1025` par défaut) ; `docker-compose.full.yml` (`notification-api` : `Email__Provider=Smtp`, `Email__Smtp__Host=mailpit`, port 1025, `HEALTHY_VERIFICATION_TEAM_EMAIL`, `HEALTHY_EMAIL_FROM`) et `.env.example`.

**Écarts et choix**

1. `legacy-endpoints.txt` et le contrat d'API ne changent pas : Notification n'ajoute aucune route.
2. `IEmailDispatcher` n'est pas une interface CQRS : `CqrsConventions` inchangé ; les tests d'architecture existants (11) restent verts.
3. `depends_on` de `notification-api` n'attend pas `mailpit` (ancre `backend-depends-on` partagée) : un envoi pendant le démarrage de Mailpit échoue puis est repris.
4. Aucun e-mail de bienvenue à l'inscription (hors liste de D8) ; l'événement `staff.professional-registered` n'alimente que la projection.
5. Seuil de couverture de Notification non relevé (non mesuré à cette étape).

**Tests existants modifiés** : `EventClassificationRulesTests` (Shared) : le total passe de 29 à 34 événements, et le cas du namespace `Staff` (tous `internal`) est remplacé par un test dédié (`Given_StaffEvents_…OnlyEventsCarryingEmailsArePersonal`) : deux événements de Staff sont désormais `personal` (D8). `NotificationScenario` (intégration) : liste des files étendue à 19, `NotificationApiFactory` : simulateur d'e-mails et adresse de l'équipe de vérification.

**Tests (Windows, 09/12/2026)** : Domain 13, Application 72, Infrastructure 19, Architecture 11, Api 5 (hors intégration, tous verts) ; `dotnet build healthy.slnx` 0 erreur 0 avertissement ; `dotnet format … --verify-no-changes` propre. Intégration (non exécutée ici, passe WSL de l'orchestrateur) : `EmailConsumersTests` (5 : un seul e-mail malgré une double livraison, invitation avec lien, administrateurs d'un établissement vérifié, deux alertes, contact manquant) et `EstablishmentAdminsRlsTests` (4 : lecture, écriture, insertion croisées, tables transverses).

### Task 7 : extension de Staff (D6, D9, D10, D13)

**Livré** (Healthy.Staff, Domain / Application / Infrastructure / Api ; aucune modification de `Healthy.Notification`).

- **Domain** : `Professional` (brouillon, soumis, vérifié, refusé, suspendu ; profil validé par les référentiels projetés), `Membership` (invitée, active, révoquée, expirée ; rôles ; dernier administrateur protégé), `Act` (RG-018 : durée de 5 à 240 minutes, multiple de 5), `InvitationToken`, `MembershipLink`, `ReferentialProjection`, `ProfessionalDocument`, `StaffErrors` (codes `staff.<raison>`) et trois dépôts.
- **Application** : 11 commandes et 7 requêtes (une classe par cas, validateur FluentValidation, handler scellé), 4 consommateurs d'événements, `IInvitationLinkBuilder`. Le contrôle ABAC `active-establishment` est appelé par chaque handler (règle 11.A.1) : `ActiveEstablishment.Resolve` reçoit `guard.IsActiveEstablishment` en paramètre et ne référence pas `IAccessGuard`.
- **Infrastructure** : `StaffDbContext` (`IEstablishmentFilterSource` lu en direct, `IProcessedMessageStoreDbContext`, constructeur à un paramètre conservé), six configurations, trois dépôts, `InvitationLinkBuilder` (`Invitations:BaseUrl`, défaut `http://localhost:4200/invitation`), abonnements du consommateur, migration `20261209105034_AddProfessionalsMembershipsActs` (créée avec `dotnet ef`, puis RLS forcée sur `Memberships` et `Acts` par `EnableEstablishmentRls` et données initiales des référentiels).
- **Api** : `ProfessionalsController`, `MembershipsController`, `ActsController` ; `[Idempotent]` sur `inviteMember`, `acceptInvitation` et `createAct`. Les routes héritées `/api/staff` et `legacy-endpoints.txt` ne changent pas (plafond de 8 inchangé).

**Routes (18, toutes `x-service: Staff`)** : `getMyProfessionalProfile`, `updateMyProfessionalProfile`, `submitProfessionalForVerification` (POL-140) ; `verifyProfessional`, `rejectProfessional`, `listPendingProfessionalVerifications`, `getProfessionalForVerification` (POL-190) ; `suspendProfessional` (POL-192) ; `supportSearchProfessionals` (POL-193) ; `listMembers`, `inviteMember`, `updateMemberRoles`, `revokeMembership` (POL-111, `active-establishment`) ; `getInvitation`, `acceptInvitation` (POL-140, `self`) ; `listActs`, `createAct`, `updateAct` (POL-141, `own-agenda`). Une ressource hors portée répond `404`.

**Événements publiés** (outbox) : `staff.professional-registered`, `staff.professional-submitted`, `staff.professional-verified`, `staff.professional-rejected`, `staff.professional-suspended`, `staff.member-invited`, `staff.membership-changed`, `staff.act-changed`, `staff.admin-action-recorded` (vérification, refus, suspension, consultation du support). **Consommés** : `directory.establishment-created` (file `staff.directory.establishment-created`), `directory.referential-changed` (`staff.directory.referential-changed`), `compliance.verification-document-added` (`staff.compliance.verification-document-added`), `staff.professional-verified` (`staff.practitioner-grant`). Les cinq événements nouveaux de Staff sont dans `Healthy.Shared.IntegrationEvents.Staff` ; le catalogue (§ 6.2) liste Staff parmi les consommateurs de `staff.professional-verified`, avant le code.

**Ajouts à Shared** (validés par l'orchestrateur) : `ICurrentUser.Email` (claim `email`) et `IAccessGuard.IsOwnAgenda(professionalId)` (réussit pour l'administrateur de l'établissement actif, ou pour le praticien dont `professional_id` correspond ; sinon `404`), avec leurs tests.

**Décisions et écarts à valider au point d'arrêt 3**

1. **`MembershipLinks` (exception à la RLS).** Le lien transverse d'un professionnel vers ses appartenances ne porte que des identifiants, des rôles, un statut et l'expiration (aucune adresse, aucun nom ; la colonne s'appelle `LinkedEstablishmentId`, la table n'est pas `IEstablishmentScoped`). Il est écrit dans la même transaction que l'appartenance. **Trois lecteurs** seulement : la synchronisation Keycloak (Task 8), la recherche du support (US-016) et l'octroi automatique de `practitioner` à la vérification (RG-016). Un test d'architecture (`Given_ApplicationAssembly_When_CheckingMembershipLinkReaders_…`) échoue à toute lecture supplémentaire, et un second limite l'accès côté Infrastructure.
2. **Jeton d'invitation** `{établissement:N}.{32 octets en base64url}` : le préfixe permet de positionner le contexte d'établissement avant la lecture sous RLS ; seule l'empreinte SHA-256 de la partie aléatoire est stockée, comparée en temps constant ; le jeton n'est jamais journalisé et ne figure que dans le lien de l'événement `staff.member-invited` (personnel). Jeton inconnu, mal formé ou adresse du compte différente : `404 staff.invitation_not_found`. Invitation valable 7 jours.
3. **Staff consomme son propre `staff.professional-verified`** pour l'octroi de `practitioner` (file dédiée, un `SaveChanges` par établissement sous son contexte, idempotent), faute de lecture transverse autrement. Le créateur d'un cabinet non vérifié reçoit `establishment_admin` et la promesse du rôle (`PendingPractitionerGrant`).
4. **Référentiels semés par la migration** (accord de l'orchestrateur) : 10 professions et 22 spécialités, avec `requiresOrderRegistration` (vrai pour médecin, chirurgien-dentiste, pharmacien, sage-femme), copiées de `Healthy.Directory/src/Healthy.Directory.Infrastructure/Seed/referentials.json` dans `ReferentialSeed`. Le test `Given_DirectorySeedFile_When_ComparedToTheStaffSeed_…` lit le fichier de Directory et échoue à toute dérive ; l'horodatage du seed (08/12/2026) est antérieur à tout événement, donc `directory.referential-changed` fait foi ensuite (mise à jour idempotente, événement plus ancien ignoré).
5. **Profil minimal** : à la création d'un établissement par un professionnel sans profil, le consommateur crée un profil sans adresse ni événement d'inscription ; l'adresse est complétée au premier `PUT /professionals/me`. La **Task 8** devra poser `professional_id` aussi pour ce profil minimal.
6. **Expiration lazy** : une invitation de plus de 7 jours est présentée avec le statut `expired` ; aucun événement ni tâche de fond.
7. **Limites connues** : (a) aucune vérification que le professionnel d'un acte est un praticien de l'établissement (seul l'`own-agenda` est contrôlé) ; (b) la modification du profil d'un professionnel vérifié le repasse à `draft` sans que Directory en soit informé ; (c) `CountActiveAdminsAsync` filtre les rôles en mémoire (colonne `jsonb` convertie, non traduisible), sur un nombre de membres réduit.
8. **Adresse du portail** : `Invitations:BaseUrl` vaut par défaut `http://localhost:4200/invitation` (port par défaut d'Angular, le portail professionnel n'a pas de port fixé dans `angular.json`) ; à fixer dans la configuration de déploiement (non ajouté à `docker-compose.full.yml`, hors périmètre).
9. Le contrat d'API et `legacy-policies.txt` ne changent pas : les routes et politiques de ces 18 opérations existaient déjà (Task 2). `CqrsConventions` est inchangé (aucune nouvelle interface CQRS).

**Tests existants modifiés** : `EventClassificationRulesTests` (Shared), partagé avec la Task 9 : total 29 → 34 événements ; le cas du namespace `Staff` est remplacé par un test dédié (D8 : deux événements `personal`). `DependencyInjectionTests` (Application de Staff) : le `BuildProvider` enregistre en doublures les nouvelles dépendances (dépôts, garde d'accès, utilisateur, contexte, lien d'invitation) ; aucune assertion n'est changée. `IntegrationCollection` (Staff) : ajout du conteneur RabbitMQ (existant, non démarré par les tests historiques qui n'en ont pas besoin). `healthy.slnx` et le job `integration` de `ci.yml` ne changent pas (le projet de tests d'intégration de Staff y figure déjà).

**Tests (Windows, 09/12/2026, hors intégration, tous verts)** : Domain 83, Application 128, Infrastructure 43, Api 55, Architecture 14 (Staff) ; Shared : Domain 60, Application 61, Architecture 67, Web 116, Infrastructure 478. `dotnet build healthy.slnx` : 0 erreur, 0 avertissement ; `dotnet format … --verify-no-changes` propre (Staff et Shared). Couverture de Staff mesurée avec le script de la CI : 88,2 % de lignes ; le seuil (88) ne peut pas être relevé, il est inchangé. **Intégration (écrits, non exécutés ici ; passe WSL de l'orchestrateur)** : `RlsIsolationTests` (test croisé entre deux établissements sur `Memberships` et `Acts` : lecture, écriture, suppression, insertion, filtre EF ; tables transverses lisibles, référentiels semés, liens visibles entre établissements), `PlatformApiTests` (parcours profil → soumission → vérification → invitation → acceptation → actes ; recherche du support journalisée sans l'adresse ; routes refusées sans jeton), `ConsumerRoundTripTests` (création d'établissement, justificatif, référentiel, octroi de `practitioner`, rejeu idempotent sur courtier).

**Questions pour l'orchestrateur** : (1) valider les trois lecteurs de `MembershipLinks` et le consommateur de son propre événement (écarts 1 et 3) ; (2) confirmer l'adresse par défaut du portail pour `Invitations:BaseUrl` ; (3) la limite 7 (a) (acte d'un non-praticien) est-elle acceptable pour cette itération ?

### Task 8 : synchronisation des claims Keycloak (D7)

**Livré** (Healthy.Staff ; aucune modification de la Gateway, de `Healthy.E2E` ni du realm).

- **Port** `IProfessionalIdentityAdmin` (Staff.Application, `Abstractions/`) : `SetProfessionalIdAsync`, `SetEstablishmentsAsync` (liste complète d'`IdentityEstablishment`, une liste vide écrit `[]`), `SetMfaRequiredAsync` ; opérations idempotentes (valeur complète, jamais un delta) ; `IdentityAdminException` (message sans secret).
- **Synchroniseur** `ProfessionalIdentitySynchronizer` (Application, `Identity/`) : relit le professionnel puis ses liens d'appartenance (`MembershipLinks`, quatrième lecteur documenté : le test d'architecture est mis à jour), ne retient que les appartenances **actives** (révoquée, invitée et expirée exclues), regroupe par établissement (rôles triés, établissements triés par identifiant), pose `professional_id`, `establishments` (JSON du claim, format de `EstablishmentClaims`) et `mfa_required` (présent si et seulement si `establishment_admin` actif quelque part). Recalcul **complet** à chaque message : insensible à l'ordre, rejouable depuis la DLQ. Journal : identifiants et effectifs seulement.
- **Consommateurs** `ProfessionalRegisteredIdentitySyncHandler` et `MembershipChangedIdentitySyncHandler` (files `staff.identity-sync.professional-registered` et `staff.identity-sync.membership-changed`, idempotence existante) ; une invitation non acceptée (`ProfessionalId` absent) n'a rien à synchroniser ; professionnel inconnu : `PermanentIntegrationEventException` ; Keycloak indisponible ou utilisateur introuvable : `IdentityAdminException` (reprise puis DLQ par l'hôte consommateur).
- **Profil minimal (écart 5 de la Task 7)** : la création d'établissement ne publie pas `staff.professional-registered` (le profil n'a pas d'adresse ; l'événement alimenterait `professional_contacts` de Notification avec une adresse vide). La synchronisation d'un `staff.membership-changed` posant toujours `professional_id`, le créateur sans profil obtient son `professional_id` à la création de l'établissement, sans événement ni modification du contrat.
- **Adaptateur HTTP** `KeycloakProfessionalIdentityAdmin` (Infrastructure, `Identity/`) : client `healthy-staff-admin` (client credentials) sur le realm `professionals` ; jeton mis en cache jusqu'à son expiration (marge de 30 s), renouvelé une fois sur un `401` ; attribut écrit en lisant l'utilisateur complet puis en le renvoyant modifié (les autres attributs et champs sont préservés), sans écriture si la valeur est déjà à jour ; `mfa_required` par `users/{id}/role-mappings/realm/available` (ajout) ou `role-mappings/realm` (retrait ; le client n'a pas `view-realm`, décision PA2) ; rôle absent du realm : échec explicite. Le secret n'est ni journalisé ni mis dans une exception (tests) ; un test d'architecture limite la lecture de `KeycloakAdminOptions` à l'adaptateur et à l'enregistrement.
- **Simulateur** `SimulatorProfessionalIdentityAdmin` (mémoire) ; sélection par `Keycloak:Admin:Provider` (`Http` par défaut, `Simulator` refusé en Production, valeur inconnue refusée), secret `Keycloak:Admin:ClientSecret` lu à l'authentification seulement (une configuration incomplète fait échouer la synchronisation, pas le démarrage). `AddInfrastructureServices` reçoit l'environnement (`Program.cs` le passe).
- **Pile** : `docker-compose.full.yml` (`staff-api` : `Keycloak__Admin__*`, secret `${HEALTHY_KC_STAFF_ADMIN_SECRET:-healthy-staff-admin-dev-secret}`, `HEALTHY_KC_STAFF_ADMIN_PROVIDER` pour le mode sans authentification) ; `.env.example` complété.
- **Catalogue** : files de synchronisation `staff.identity-sync.membership-changed` et `staff.identity-sync.professional-registered` portées aux lignes de `staff.membership-changed` et `staff.professional-registered` (§ 6.2).
- **Tests d'intégration** : `KeycloakFixture` (Shared.Testing, `Containers/`) construit l'image du dépôt (`docker/keycloak/Dockerfile`, fournisseur Java compris), importe `realm-professionals.json` et expose un client d'administration du realm maître ; `IdentitySyncKeycloakTests` (CT-12-021) : l'adaptateur contre le Keycloak réel (attributs, rôle, idempotence, utilisateur inconnu) et le consommateur de bout en bout sur le courtier (inscription, ajout, rejeu, révocation et deuxième établissement). **Écrits, non exécutés ici** (passe WSL de l'orchestrateur ; la première exécution construit l'image Keycloak, plusieurs minutes). `PlatformStaffApiFactory` accepte l'URL de Keycloak (simulateur sinon).

**Écarts et choix**

1. **Deux files au lieu de `staff.identity-sync`** (écart à D7, accepté par l'orchestrateur) : l'hôte consommateur de Shared lie une seule routing key par file (une file, un type d'événement) ; les deux événements ont donc chacun leur file `staff.identity-sync.<routing key>`. Le recalcul complet rend l'ordre d'arrivée indifférent.
2. **Reprise puis DLQ non rejouée dans les tests de Staff** : les paliers de reprise ne sont pas configurables (5 s, 30 s, 2 min) ; la mécanique est testée dans Shared. Staff vérifie que l'échec de Keycloak lève une exception non permanente (donc reprise, puis DLQ).
3. **Tests** : écrits avant le code (compilation rouge constatée pour les tests Application ; Infrastructure idem) ; les tests d'intégration compilent seulement.
4. **Limite** : trois appels Keycloak par message (lecture et écriture de l'utilisateur pour deux attributs, listes de rôles) ; sans écriture quand rien ne change. Le rôle `manage-users` reste large (risque consigné à D7, réduction à l'itération 19).
5. **Inscription des professionnels sans profil Staff** : tant que `PUT /professionals/me` n'a pas été appelé, `professional_id` est absent du jeton (le portail rafraîchit après la création du profil, D7).

**Tests (Windows, 09/12/2026, hors intégration)** : Staff Domain 83, Application 139 (dont 11 de synchronisation), Infrastructure 65 (dont 22 pour l'adaptateur, le simulateur et le choix du fournisseur), Architecture 15, Api 55 ; `dotnet build healthy.slnx` 0 erreur 0 avertissement ; `dotnet format Staff --verify-no-changes` propre ; couverture de Staff mesurée avec le script de la CI : 88,7 % de lignes (seuil 88 inchangé, entier).

**Question pour l'orchestrateur** : aucune demande de modification du realm ; `healthy-staff-admin` suffit (lecture de l'utilisateur, écriture des attributs, role-mappings).

### Task 10 : Gateway et parcours 3.2 sur la pile complète (D17)

**Livré**

- **Gateway** (`Healthy.Gateway/src/Healthy.Gateway/appsettings.json`) : dix routes `…-v1` ajoutées (`/api/v1/establishments`, `/api/v1/directory`, `/api/v1/verifications/establishments` vers `directory-api` ; `/api/v1/professionals`, `/api/v1/verifications/professionals`, `/api/v1/memberships`, `/api/v1/invitations`, `/api/v1/acts`, `/api/v1/support` vers `staff-api` ; `/api/v1/documents` vers `compliance-api`) et deux clusters (`directory-api` : `http://localhost:5172`, `compliance-api` : `http://localhost:5173` en développement). Les chemins suivent les contrôleurs servis (la liste du plan ne citait pas `/api/v1/support` ni `/api/v1/verifications/professionals` côté Staff : ajoutés, ce sont des routes du contrat). Santé agrégée et `/swagger/docs/{clusterId}.json` couvrent les deux clusters sans code (ils lisent la configuration).
- **Taille de requête** : la route `documents-v1` porte `MaxRequestBodySize` = 12 582 912 octets (12 Mio, ramenés de 32 Mio au point d'arrêt 3), identique à la limite de corps du dépôt de justificatifs de Compliance (`RequestLimitBytes`, soit 10 Mo de fichier plus la marge multipart) : un fichier de plus de 10 Mo reçoit la réponse métier `compliance.file_too_large` de Compliance et non un `413` sans code de la Gateway. Les autres routes gardent la limite par défaut de Kestrel.
- **Tests de la Gateway** (`PlatformRoutingTests`, 12 cas, écrits rouges d'abord) : chaque chemin vers le bon cluster, toute route vers un cluster existant, limite de la route des documents. `ContractCoverageTests` inchangé et vert (les routes YARP sont ignorées par construction).
- **Pile** (`docker-compose.full.yml`) : adresses de `directory-api` et `compliance-api` pour la Gateway, qui attend leur santé ; `staff-api` reçoit `Redis__ConnectionString` et attend Redis (`[Idempotent]` sur `inviteMember`, `acceptInvitation`, `createAct`).
- **E2E** (`Healthy.E2E/tests/Healthy.E2E.Tests/PlatformJourneyE2ETests.cs`) : CT-12-022, parcours 3.2 complet jusqu'à `published` (compte, profil, `professional_id` au jeton suivant, soumission refusée sans pièces puis acceptée, justificatifs par la Gateway vers MinIO, vérification par `platform-verifier` avec lien signé, e-mail lu dans Mailpit, création d'un cabinet, claim `establishments` au jeton suivant, site, autorisation, soumission, acte, vérification, état `published`, e-mail de l'établissement) et contrôle de 401 sans jeton sur cinq routes de la plateforme. Les tests E2E existants sont inchangés. Le README de `Healthy.E2E` décrit le parcours.

**Écarts et choix**

1. **Inscription par l'API d'administration** : le plan parle d'un professionnel « inscrit par l'API de Keycloak (client `healthy-e2e`) » ; `healthy-e2e` est un client public sans droit d'administration et le formulaire d'inscription est une page de navigateur. Le compte est donc créé par le client `healthy-staff-admin` (client credentials, secret de développement du realm exporté, surchargeable par `E2E__StaffAdminSecret`), puis le jeton est obtenu par le *password grant* de `healthy-e2e`. Le realm n'est pas modifié (les comptes `platform-verifier`, `platform-admin` et `platform-support` y existent déjà) : pas de `mvnw verify` à rejouer pour cette tâche. L'envoi de l'e-mail d'inscription et la vérification de l'adresse restent couverts par `ProfessionalRegistrationIT` (Java).
2. **Aucun e-mail de bienvenue** : le seul e-mail que reçoit le professionnel avant son établissement est « profil vérifié » ; le test compte les messages du destinataire dans Mailpit (au moins 1, puis au moins 2) plutôt que de comparer des objets.
3. **Fixture Keycloak** (`KeycloakFixture`, Task 8) : l'image est construite par la commande `docker build` (BuildKit) et non par le constructeur de Testcontainers, dont l'API classique refuse `COPY --chmod` du `Dockerfile` (`ImageBuildFailedException`, constaté à la passe WSL) ; `IdentitySyncKeycloakTests` pré-déclare ses deux files avec les arguments de l'hôte consommateur, comme `ConsumerRoundTripTests` (sinon les messages publiés avant la déclaration des files sont perdus). Deux corrections de tests d'intégration trouvées à la passe WSL.
4. Le `depends_on` de `staff-api` sur `keycloak` n'est pas ajouté : l'appel d'administration est repris puis mis en file morte s'il échoue au démarrage (D7).

**Constat de la passe WSL sur la Task 8 (course entre les deux files de synchronisation)** : `IdentitySyncKeycloakTests` (consommateur) échouait par `400 error-invalid-multivalued-size (field professional_id)` : les deux files (`professional-registered`, `membership-changed`) lisent puis réécrivent l'utilisateur Keycloak en même temps, et deux écritures concurrentes créent deux valeurs pour un même attribut. Réponse sur le fond (D7) : chaque message, quelle que soit la file, **recalcule l'état complet depuis la base de Staff** (`professional_id`, `establishments`, rôle `mfa_required`) et l'écrit en entier ; la dernière écriture est donc juste dans n'importe quel ordre (test `Given_RegistrationAndMembershipMessages_When_HandledInEitherOrder_Then_TheFinalStateIsComplete`) et un message en échec est repris puis mis en file morte, sa reprise réécrivant l'utilisateur complet et réparant un attribut en double. Le **verrou par utilisateur** de l'adaptateur (`KeycloakProfessionalIdentityAdmin`) n'est qu'une optimisation locale à une instance : avec plusieurs instances la course peut subsister, auquel cas la reprise ci-dessus la corrige. Le message d'erreur de Keycloak (`errorMessage` et `field`, jamais le corps brut ni le secret) figure désormais dans l'exception pour le diagnostic.

**Défauts trouvés par la passe WSL de la Task 10 (et corrigés)**

1. **Image de migrations** (`docker/migrations/Dockerfile`, Task 6) : `dotnet ef migrations bundle` échouait pour Directory (« More than one DbContext was found ») : Directory a un second contexte, en lecture seule, pour le rôle système (D3). Ajout de `--context DirectoryDbContext` pour ce seul service. Aucune CI ne construisait cette image avec Directory avant la pile complète.
2. **Realm `professionals`, rôle `professional`** : le composite du rôle par défaut déclaré dans le bloc `defaultRole` de l'export n'est pas importé par Keycloak (le rôle par défaut réel ne contenait que `offline_access`, `view-profile`, `manage-account`, constaté sur un conteneur) : un professionnel qui s'inscrit n'avait donc pas le rôle `professional` et recevait `403 auth.forbidden` de POL-140 sur `PUT /professionals/me`. Entrée `default-roles-professionals` ajoutée à `roles.realm` (composites `offline_access`, `uma_authorization`, `professional`, rôles de compte) ; `ProfessionalRegistrationIT` vérifie désormais les rôles **effectifs**.
3. **Realm `professionals`, claim `sub`** : Keycloak 25 ne délivre `sub` que par la portée `basic`, absente des portées par défaut des clients : `ICurrentUser.Subject` était vide (`401 common.unauthenticated` sur le profil). `basic` ajoutée aux portées par défaut des quatre clients publics (`healthy-backoffice`, `healthy-pro-web`, `healthy-e2e`, `healthy-pro-mobile`) ; `RealmClaimsIT` vérifie la présence de `sub`. **À signaler à l'utilisateur** : le realm `patients` n'est pas touché ici ; si Patient lit `sub`, la même absence s'y applique (non vérifié).
4. **Noms de conteneurs fixes** (`container_name: healthy-*` du compose) : deux projets compose ne peuvent pas coexister sur un poste (conflit constaté avec des conteneurs arrêtés du projet `hy-it11`) ; la passe utilise un fichier d'override local (`container_name: !reset null`, hors dépôt) pour ne pas toucher aux conteneurs d'autres projets. Point d'attention pour la documentation (Task 13).

**Validations de la passe WSL du point d'arrêt 3** (copie `~/hs-it`, Docker sous WSL, projet compose `hy-it12`, Redis sur 6390)

- Intégration Notification : 42 verts. Intégration Staff : 42 verts au premier passage, puis les deux tests Keycloak après correction (image par `docker build`, files pré-déclarées, état complet recalculé).
- Pile complète : 17 conteneurs sains ; `dotnet test Healthy.E2E/Healthy.E2E.slnx` : **28 tests verts** (27 existants et `PlatformJourneyE2ETests` : 2 tests, parcours 3.2 et 401 sans jeton). Au premier passage, le test de résilience `Gateway_Timeout_WhenBackendSlow_Returns504` a échoué (démarrage à froid, aucun changement de code) puis réussi aux passages suivants.

### Décisions du point d'arrêt 3 (utilisateur, 09/12/2026)

Appliquées après la remise des Tasks 7 à 10, tests rouges d'abord, contrat d'abord.

1. **`MembershipLinks` hors RLS : acceptée** (trois lecteurs : synchronisation Keycloak, support, octroi de `practitioner`), ainsi que la consommation par Staff de son propre `staff.professional-verified` (file `staff.practitioner-grant`). Documentée au DAT § 3 (à côté des vues de Directory). Le test d'architecture `Given_ApplicationAssembly_When_CheckingMembershipLinkReaders_…` la signale : il échoue à toute lecture supplémentaire (son commentaire renvoie à la décision) ; le second test limite l'accès côté Infrastructure.
2. **Nouvel événement `staff.professional-verification-withdrawn`** (`ProfessionalVerificationWithdrawnIntegrationEvent`, classification `internal`, `ProfessionalId`, producteur Staff, consommateur Directory) : fiche au § 4 et ligne du § 6.2 du catalogue, classe dans `Healthy.Shared.IntegrationEvents/Staff`, total de `EventClassificationRulesTests` porté de 34 à 35 (nouvelle classe, même justification que le lot précédent ; aucun test affaibli). Staff le publie par l'outbox quand un profil `verified` ou `pending` repasse à `draft` parce que la profession ou le numéro d'Ordre change (D6), dans `UpdateMyProfessionalProfileCommandHandler` (3 tests : verified et pending publient, la bio seule ne change rien, un brouillon ne publie rien). Directory le consomme (`ProfessionalVerificationWithdrawnIntegrationEventHandler`, file `directory.staff.professional-verification-withdrawn`) : `ProfessionalState` passe au statut `withdrawn` (donc `IsVerified` faux), puis la publication de chaque établissement du professionnel est recalculée sous son contexte (RG-013 : un établissement `published` sans praticien vérifié actif revient à `verified`, `publicationBlockers` à jour par le même calcul que pour la suspension). Idempotent : un événement plus ancien que l'état est ignoré, un état inconnu est créé `withdrawn` (un événement `verified` plus ancien arrivant ensuite est donc ignoré). L'horodatage est l'`OccurredOn` de l'enveloppe (le catalogue le liste déjà pour tous les événements : pas de champ `OccurredAt` dupliqué). Tests : 3 unitaires Directory, et le test d'intégration `ConsumerRoundTripTests` passe l'établissement de `published` à `verified` après réception. Aucun changement d'`openapi.yaml` ni des clients pour cet événement.
3. **Dépôts limités à 12 Mo** : `RequestLimitBytes` de `DocumentsController` (Compliance) et `MaxRequestBodySize` de la route `documents` de la Gateway à 12 MiB (12 582 912) ; test de la Gateway ajusté (`PlatformRoutingTests`) et nouveau test d'intégration Compliance (`Given_RequestBodyOverTwelveMebibytes_When_Posted_Then_TheRouteLimitIsTwelveMebibytesAndNothingIsWritten` : les points de terminaison `Upload` portent `IRequestSizeLimitMetadata` = 12 Mio et un corps de 12 Mio + 1 n'écrit rien). Écart : le serveur de test en mémoire n'applique pas `RequestSizeLimit` (un premier test attendant `413` a échoué sous WSL), le `413` lui-même relève donc de Kestrel et n'est pas éprouvé en intégration. La limite de fichier de 10 Mo reste dans le domaine (`compliance.file_too_large`).
4. **Realm `patients` : portée `basic`** ajoutée aux deux clients (`healthy-patient-web`, `healthy-patient-mobile`), même correction que pour `professionals` (Keycloak 25 met `sub` dans `basic`) ; `RealmClaimsIT` vérifie maintenant `sub` dans le jeton patient (assertion écrite avant la correction).
5. **Actes** : `createAct` et `updateAct` refusent un `professionalId` qui n'est pas membre **actif** avec le rôle `practitioner` de l'établissement actif, par `404` (convention ABAC, hors portée) de code `staff.act_professional_not_practitioner` (aucun `400` : le contrat ne contredit pas le `404`). `Membership.IsActivePractitioner` (Domain), contrôle dans les deux handlers (qui reçoivent `IMembershipRepository`) après `own-agenda` ; `updateAct` le contrôle toujours, même sans changement de professionnel. Contrat : réponse `404` ajoutée à `createAct` (elle manquait) et description des deux opérations ; clients régénérés (Angular : aucun écart ; .NET Kiota : `ActsRequestBuilder`, `WithActItemRequestBuilder`, `kiota-lock.json`). Tests : 2 Domain, 3 Application, et un cas dans `PlatformApiTests` (l'administrateur ne peut pas créer un acte pour un non-membre). La limite 7 (a) de la Task 7 est levée.
6. **`Invitations:BaseUrl`** fixé dans `docker-compose.full.yml` pour `staff-api` : `${HEALTHY_INVITATIONS_BASE_URL:-http://localhost:4202/invitation}`. Le port réel du portail professionnel est **4202** (`angular.json`, `pro-portal`, cohérent avec le realm `professionals`) et non 4300 : l'écart avec l'exemple de la consigne est volontaire. Variable de déploiement à documenter dans `docs/RUNBOOKS.md` à la Task 13.

**Information** : l'orchestrateur a rejoué sous WSL les intégrations de Shared (76), Directory (38), Compliance (12), Patient (26), Appointment (34), Billing (50), Inventory (24) et MedicalRecords (27), toutes vertes ; la question « Directory et Compliance non relancés » est levée.

**Remarque sur les clients générés** : le script Kiota réécrit tous les fichiers en CRLF sur ce poste ; Git les normalise en LF (`.gitattributes`), seuls les trois fichiers ci-dessus diffèrent réellement.

**Validations des décisions du point d'arrêt 3**

- Windows : `dotnet build healthy.slnx` sans erreur ni avertissement ; tests hors intégration verts : Shared (60, 67, 61, 116, 479), Staff (Domain 85, Application 148, Architecture 15, Api 55, Infrastructure 65), Directory (71, 38, 14, 3, 26), Compliance (39, 30, 11, 6, 14), Gateway 56 ; `dotnet format --verify-no-changes` propre sur Shared, Staff, Directory, Compliance et Gateway.
- WSL (copie `~/hs-it`, `global.json` supprimé dans la copie pour les tests seulement, projet compose `hy-it12`) : intégration Staff 44, Directory 38 (dont le retour de `published` à `verified` après `staff.professional-verification-withdrawn`), Compliance 13 (après remplacement du test `413`, voir plus haut) ; `./mvnw -B clean verify` vert (23 tests d'intégration, `sub` présent dans le jeton patient) ; pile complète de 17 conteneurs et E2E **28 verts** (parcours 3.2 inclus, `Invitations__BaseUrl` fixé). Première tentative de pile sans effet : `global.json` supprimé avant la construction des images (erreur de script, pas de code).

## Task 12 : écrans du back-office (D12)

**Livré** (`Healthy.Web/projects/backoffice`, tests Vitest écrits avant le code, client d'API généré utilisé tel quel par `Api.invoke`) :

- Accès par rôle de plateforme : politiques locales `RequireVerifier` (POL-190 : `verifier`, `platform_admin`), `RequirePlatformAdmin` (POL-192) et `RequireSupport` (POL-193 : `support`, `platform_admin`) dans `core/auth/policies.ts`, rôles dans `roles.ts` ; routes protégées par `policyGuard` ; menus du `AdminShellComponent` masqués sans le rôle (Keycloak désactivé : tous visibles, comme les menus existants) ; fil d'Ariane étendu.
- `features/verifications` : `VerificationsService` (deux files fusionnées côté client, plus ancienne soumission d'abord), `VerificationListComponent` (état vide « Aucune vérification en attente »), `VerificationDetailComponent` (dossier professionnel ou établissement, ouverture d'un justificatif par son lien signé dans un nouvel onglet, validation, refus dont le motif est obligatoire : bouton bloqué et aucun appel sans motif).
- `features/suspensions` : `SuspensionsService` et `SuspensionSearchComponent` (recherche par identifiant, dossier chargé directement, `404` = aucun résultat ; ou par nom dans la file des vérifications), suspension avec motif obligatoire, `until` facultatif et option `cancelUpcomingAppointments` (faux par défaut), levée d'une suspension par `verify*` (D10).
- `features/referentials` : liste par type (désactivés compris), ajout, modification, activation et désactivation par `upsertReferential` ; `requiresOrderRegistration` seulement pour les professions, `parentCode` seulement pour les quartiers.
- `features/support` : recherche par e-mail (validation locale), fiche administrative (identité, statut, établissements et rôles), état « Aucun résultat ».
- Traductions `fr` et `en` dans `backoffice/public/i18n` ; les codes d'erreur `staff.*`, `directory.*`, `compliance.*` viennent de `shared/i18n/assets` (Task 11).

**Écarts et décisions**

1. Les rôles de plateforme se lisent par `AuthService.hasRole` (rôles du realm, qui incluent ceux du claim `platform_roles`) : aucune modification de `shared/`.
2. La recherche de la page Suspensions par nom ne porte que sur la file des vérifications en attente (aucune route de liste des comptes vérifiés n'existe au contrat) ; un sujet vérifié se retrouve par son identifiant.
3. Le test de politique `RequireVerifier` et ses voisines, ainsi que les liens de menu, ont été écrits avec le code (modification triviale de tables existantes), les autres écrans tests d'abord.

**Validations** : `npx ng test backoffice --watch=false --coverage` : 264 tests verts, couverture lignes 89,81 % (seuil relevé de 87 à **89**), branches 75,87 % (seuil 75 inchangé) ; `npx ng lint backoffice` et `npx ng build backoffice` sans erreur ; `check-hardcoded-colors.sh` : aucune couleur en dur. **Le parcours manuel du back-office sur la pile complète n'est pas constaté** (aucun navigateur piloté) : il reste à jouer par l'utilisateur pendant la recette (CT-12-013 à 016, 025).

## Task 11 : écrans du portail pro (D16)

**Livré**

- `pro-portal` : écrans `profile` (identité, profession et spécialités du référentiel, numéro d'Ordre exigé selon `requiresOrderRegistration`, justificatifs avec type et taille vérifiés avant l'envoi, soumission, statut, motif de refus en bandeau `danger`, badge « Profil vérifié »), `establishment` (création, informations, sites avec commune seule acceptée, position par géolocalisation ou saisie sans carte, autorisation d'exercer, soumission, explication « vérifié, non publié »), sous-écrans `members`, `acts`, `settings` protégés par `establishmentAdminGuard`, et `invitation/:token`. Chargement différé des routes ; menu de la coque (`Mon profil`, `Mon établissement`) ; client d'API généré branché par `provideHealthyApi()` dans `app.config.ts` (aucun fichier généré modifié).
- `shared` : `AuthService.refreshToken()` (`updateToken(-1)` puis relecture des claims), signal `professionalId`, `login(path)` ; `authGuard` renvoie à l'adresse demandée après connexion (indispensable au lien d'invitation) ; `TokenRefreshService.refreshUntil` (rafraîchissement forcé, attente bornée à 30 s, D7) ; `EstablishmentNamesService` (`getMyEstablishments`, repli sur l'identifiant) utilisé par le sélecteur ; `establishmentAdminGuard`.
- Traductions : `errors.staff.*`, `errors.directory.*`, `errors.compliance.*` et `errors.verification.reason_required` (fr et en, `shared/i18n/assets`, couvrant aussi les codes du back-office) ; recopie dans `ErrorMessages.resx` et `ErrorMessages.en.resx` du mobile, `ErrorCatalogSyncTests` vert ; textes des écrans dans `pro-portal/public/i18n/{fr,en}.json`.

**Écarts et décisions**

- `httpErrorDetail` : le `detail` de `staff.missing_document` est ajouté au message traduit (ensemble `DETAIL_CODES`), car le contrat demande de nommer la pièce manquante ; les autres codes spécifiques n'affichent toujours que leur message traduit.
- `openingHours` (objet JSON libre au contrat) : le portail envoie `{ "text": "<saisie>" }` ; format structuré à fixer avec l'annuaire (itération 14).
- Les horaires sont facultatifs dans le formulaire (le serveur exige un site complet à la soumission : `directory.missing_site`).
- Le sélecteur de rôle de l'acte propose les membres actifs ayant le rôle `practitioner` et un `professionalId`.
- La mise à jour des rôles d'un membre (`updateMemberRoles`) n'a pas d'écran : invitation et retrait seulement (critère 3).
- Couverture : seuil `pro-portal` relevé à lignes 98 (branches 100, mesurées : lignes 99,3 %, branches 100 %) ; `shared` branches 93 vers 94 ; le dossier `src/app/testing/` (aides de test) est exclu de la couverture de `pro-portal`.
- TDD : les specs des écrans ont été écrites avant les composants et exécutées ensemble (la première exécution a été rouge sur 44 tests avant correction) ; les specs de `shared` ont été écrites avec leur implémentation.
- Parcours manuel sur la pile complète non joué par l'implémenteur (aucun navigateur) : à jouer pendant la recette (CT-12-001 à 011).

## Task 13 : documentation et préparation de la campagne

**Livré (Steps 1 et 2)**

- **Documentation alignée sur le réalisé** : `README.md` (structure, pile complète, ports, MinIO, Mailpit, Directory, Compliance, e-mails, nom fixe des conteneurs, variables), `CLAUDE.md` (paragraphe « Professionnels et établissements » : services, MinIO, Mailpit, `HEALTHY_KC_STAFF_ADMIN_SECRET`, variables MinIO, `HEALTHY_INVITATIONS_BASE_URL`, conteneurs à nom fixe, simulateurs refusés en Production), `docs/RUNBOOKS.md` (nouvelle section : conteneurs à nom fixe, MinIO, Mailpit, `HEALTHY_INVITATIONS_BASE_URL`, rejeu de la synchronisation Keycloak depuis la DLQ, requête SQL du journal d'audit ; ports de la pile), `docs/SECURITE.md` (§ 6 : politiques, justificatifs, audit, isolation, données personnelles, synchronisation, MFA), `docs/CHAINE_CI_CD.md` (matrice à onze solutions, images, intégration PostGIS et MinIO, seuils web), READMEs de Directory et Compliance (créés), de Staff et de Notification (mis à jour).
- **Contrats et cadrage** : statuts « Réalisé (itération 12) » des événements `staff.*`, `directory.*` et `compliance.verification-document-added` au catalogue § 6.2 (et correction de deux lignes `directory.establishment-rejected` et `-submitted` dont la colonne Statut était absente ou doublée) ; DAT : paragraphe « Réalisé à l'itération 12, écarts au présent document » ; guide de conception : section « Écarts constatés à l'itération 12 ».
- **Campagne** : cahier de recette `recette/iteration-12.md` (pas-à-pas des cas manuels avec les libellés réels des écrans, prérequis réels, colonne Statut : automatisé vert en local ou « volet auto vert, manuel à jouer », synthèse), matrice de traçabilité (statuts des lignes de l'itération 12), plan (cases des Tasks 11 à 13 cochées sauf le Step 3 de la Task 13), `planning/README.md` et `docs/realisation/README.md` : statut « en recette ».

**Écarts et choix**

1. **Step 3 non coché** : la CI de la PR (`changes`, `backend`, `integration`, `web`, `design-system`, `mobile`, `keycloak`, `quality`, `audit`, `e2e`, `semgrep`, `gitleaks`) n'existe qu'après le push et l'ouverture de la PR par l'utilisateur.
2. **Parcours manuel non constaté** : le « parcours manuel du portail pro et du back-office sur la pile complète » de la Task 12 n'a pas été joué (aucun navigateur piloté) ; il est décrit pas à pas dans le cahier et reste à jouer par l'utilisateur.
3. Le journal d'audit se consulte par une requête SQL en `healthy_migrator` (rôle propriétaire, lecture seule par convention) : aucun rôle de lecture dédié n'a été créé (hors périmètre).
4. Le portail pro n'est pas dans `docker-compose.full.yml` (seul le back-office l'est) : il se lance par `ng serve pro-portal` (port 4202). Le conteneuriser est une évolution à décider.
5. Le job `web` de la CI et les seuils de couverture des projets Angular sont dans `Healthy.Web/angular.json` ; `.github/coverage-thresholds.json` ne porte que les solutions .NET et n'a pas changé dans cette tâche.

## État constaté (09/12/2026, avant la recette)

| Contrôle | Résultat |
| --- | --- |
| `dotnet build healthy.slnx` | 0 erreur, 0 avertissement (point d'arrêt 3) |
| Tests .NET hors intégration (Windows) | Verts : Shared (Domain 60, Architecture 67, Application 61, Web 116, Infrastructure 479), Staff (Domain 85, Application 148, Architecture 15, Api 55, Infrastructure 65), Directory (71, 38, 14, 3, 26), Compliance (39, 30, 11, 6, 14), Gateway 56 ; `dotnet format --verify-no-changes` propre |
| Intégration (WSL) | Shared 76, Directory 38, Compliance 13, Staff 44, Notification 42, autres services sur PostGIS verts ; Keycloak `./mvnw -B verify` 23 tests d'intégration |
| E2E (pile complète, 17 conteneurs) | 28 verts dont le parcours 3.2 (CT-12-022) |
| Web | `pro-portal` 115 tests (lignes 99,28 %, branches 100 %), `shared` 202 (lignes 99,35 %, branches 94,27 %), `backoffice` 264 (lignes 89,81 %, branches 75,87 %) ; `ng lint`, `ng build pro-portal` et `ng build backoffice` verts ; aucune couleur en dur |
| Mobile | `Healthy.Mobile.Core.Tests` 97 verts (dont `ErrorCatalogSyncTests`) ; `dotnet format` vérifié |
| Clients générés | Aucun fichier généré modifié |
| Recette manuelle, CI de la PR | **Non constatées** (à jouer par l'utilisateur, puis CI après le push) |

## Corrections post-revue (REV-12-001 à 005)

Revue : `docs/realisation/revues/iteration-12-fin-revue-1.md` (non modifiée). Les cinq points sont traités ; aucun test existant n'est supprimé ni affaibli.

**REV-12-001 (Majeur) : jeton d'invitation et adresse cherchée dans les journaux de la Gateway.**

- *Correction 1* : `Healthy.Gateway/src/Healthy.Gateway/appsettings.json` : `"Yarp.ReverseProxy.Forwarder": "Warning"` ; `Yarp` reste à `Information` pour le reste. Aucun autre `appsettings.*.json` n'existe pour la Gateway et aucun fichier `docker-compose*.yml` ne surcharge `Logging__LogLevel` : rien ne relève la catégorie.
- *Correction 3 (retenue)* : `IdempotencyFilter` (Shared) calcule la clé de réservation avec l'empreinte SHA-256 (hexadécimal minuscule) du chemin et de la chaîne de requête : `idem:<sub>:<établissement ou none>:<méthode>:<SHA-256>:<clé>`. Comportement inchangé (la requête est toujours liée à sa clé, son chemin et sa requête). Commentaires XML de `IdempotencyFilter` et de `IIdempotencyStore` et ligne « Magasin » de `docs/RUNBOOKS.md` mis à jour ; les tests d'intégration Redis de Shared construisent leurs propres clés (`idem:test:<guid>`) et ne dépendent pas du format : pas de passe WSL nécessaire pour ce changement. L'historique (note de l'itération 09, REV-09-005) garde l'ancien format, daté.
- *Tests* : `SensitiveLoggingTests` (Gateway, nouveau) : fournisseur de journaux qui capture tous les messages, backend Kestrel simulé, `GET /api/v1/invitations/<jeton>` et `GET /api/v1/support/professionals?email=a%40b.ci` ; aucun message ne contient le jeton ni l'adresse. **Rouge avant la correction** (message YARP `Proxying to http://…/api/v1/invitations/<jeton> …` capturé), vert après. `IdempotencyFilterTests` (Shared) : `Given_PathAndQuery_When_ReservingKey_Then_StoreKeyHoldsTheirHashAndNeverTheClearText` (rouge avant : le chemin figurait en clair ; deux requêtes qui ne diffèrent que par la requête donnent deux clés distinctes, format `^idem:alice:none:POST:[0-9a-f]{64}:<clé>$`) et `Given_SameKeyBodyAndPath_When_ReservedTwice_Then_StoreKeyIsStable`.
- *Écart* : aucun. Limites restantes consignées dans « Limites restantes » (jeton d'invitation).

**REV-12-002 (Majeur) : écran des actes réservé à l'administrateur.**

- `shared/establishment` : `establishmentRoleGuard(roles)` (nouveau, `establishment-role.guard.ts`, avec `hasEstablishmentRole` et `ESTABLISHMENT_PRACTITIONER_ROLE`) ; `establishmentAdminGuard` en est le cas particulier `[establishment_admin]` ; `ESTABLISHMENT_ADMIN_ROLE` déplacé dans le même fichier (même export public).
- Portail pro : la route `acts` est ouverte à `establishment_admin` ou `practitioner` ; `members` et `settings` restent réservées à l'administrateur. `ActsComponent` : mode praticien (`practitionerOnly` : Keycloak actif, rôle `practitioner` sans `establishment_admin` dans l'établissement actif) : pas d'appel à `listMembers`, champ « praticien » absent, `professionalId` pris dans `AuthService.professionalId()` ; en mode administrateur ou sans Keycloak, comportement inchangé. « Mon établissement » : lien « Actes » visible au praticien (seul lien du bloc), « Membres » et « Paramètres » réservés à l'administrateur.
- *Tests (rouges d'abord)* : `establishment-role.guard.spec.ts` (praticien passe, secrétaire renvoyé vers `/establishment`, autre établissement renvoyé, sans Keycloak passe) ; `acts.component.spec.ts`, mode praticien (aucun appel à `listMembers`, `createAct` avec le `professionalId` du jeton, rien d'envoyé sans `professional_id`, aucun contrôle sur l'acte d'un autre praticien) ; `app.routes.spec.ts` (praticien : `acts` affiché, `members` et `settings` redirigés) ; `establishment.component.spec.ts` (praticien : seul le lien « Actes »). Le spec existant d'`ActsComponent` fournit désormais un `AuthService` sans Keycloak (nouvelle dépendance du composant), sans assertion modifiée.
- CT-12-011, pas-à-pas des actes du cahier et ligne US-011 c2 de la matrice mis à jour.
- *Écart* : l'écran n'offre aucune modification d'acte (`updateAct` n'est pas utilisé par le portail, ce qui n'était pas demandé à la Task 11) ; la consigne « modification de ses seuls actes » est donc satisfaite sans objet (aucun bouton sur aucune ligne, vérifié par un spec). Un écran de modification, s'il est voulu, relève d'une évolution : il devra n'offrir le bouton que sur les actes dont `professionalId` est celui du jeton.

**REV-12-003 (Majeur) : conformité des événements à leur fiche.**

- `PlatformEventContractTests` (`Healthy.Shared.ArchitectureTests`, nouveau, 40 cas) : pour les 19 événements de plateforme, ensemble exact des propriétés publiques propres (hors enveloppe `IntegrationEvent`) et classification de la fiche du § 4 du catalogue ; charge utile `EstablishmentSettingsPayload` ; ensemble des 19 types égal au contenu des espaces de noms `Staff` (hors `StaffCreated` et `StaffUpdated`), `Directory` et `Compliance`. Preuve du rouge : une propriété factice `Fake` ajoutée temporairement à `EstablishmentRejectedIntegrationEvent` fait échouer `…ReadingPublicProperties…(type: Directory.EstablishmentRejectedIntegrationEvent)` ; retirée, le test est vert et le fichier est inchangé.
- Routing keys : vérifiées au moins une fois pour chacun des 19 événements. Staff (10) et Compliance (1) l'étaient déjà (`PlatformFakes.Events(…, "<routing key>")`, `VerificationDocumentAddedEventHandlerTests`). Directory : ajout des assertions manquantes à `EstablishmentCommandTests` (`directory.establishment-submitted`, `-rejected` avec `Name`, `EstablishmentId` et `RejectedAt`, `-suspended`) et à `SiteSettingsAndReferentialCommandTests` (`directory.establishment-settings-changed`) ; assertions ajoutées, aucune retirée.
- Colonne « Test automatisé » de CT-12-023 mise à jour avec ces tests.
- *Écart* : la routing key n'est pas dans le test de Shared (elle est calculée par chaque service à l'appel de l'outbox) ; elle l'est dans les tests d'application de chaque service, comme le prévoit la revue.

**REV-12-004 (Majeur) : règle 5.A.3 et services Directory, Compliance.**

- `ServiceAssemblies.AllServicePrefixes` : ajout de `Healthy.Directory` et `Healthy.Compliance` (9 services, 8 autres par service) ; commentaires corrigés (`ServiceAssemblies`, `LayerRules`). Test existant modifié : `Given_RealServicePrefix_When_ListingOtherServices_Then_ItExcludesItselfAndKeepsSix` devient `…KeepsEight` (8 attendus, et présence de Directory et Compliance) : justification, le nombre de services a changé et la règle doit désormais les voir ; l'intention du test (exclure le service lui-même) est conservée.
- Aucune dépendance interdite n'est apparue : les tests d'architecture des 9 services et de Shared sont verts.
- Écarts 6 de la Task 5 et 10 de la Task 6 marqués corrigés.

**REV-12-005 (Mineur) : documentation et trace.**

- Note : `P1D` remplacé par `D-1@18:00` (Task 6). Commentaire XML de `EstablishmentSettingsPayload.Reminders` corrigé (`PT<n>H`, `PT<n>M` ou `D-1@HH:MM`, heure locale de l'établissement).
- Cahier de recette : colonne Statut alignée sur la note et la matrice. Cas entièrement automatisés prouvés verts (CT-12-004, 009, 018 à 023) : « OK » avec la référence du test et la date ; cas mixtes (16) : « Volet auto vert (09/12/2026, local), manuel à jouer » ; CT-12-024 (manuel pur) reste « À jouer ». CT-12-021 et 022 s'appuient sur les passes WSL consignées plus haut (Keycloak, E2E), non rejouées ici.

## Corrections de la contre-revue (REV-12-006 et 007)

Contre-revue `docs/realisation/revues/iteration-12-fin-revue-2.md` : verdict **Conforme**, REV-12-001 à 005 corrigés ; deux points mineurs nouveaux, corrigés par l'orchestrateur (09/12/2026).

- **REV-12-006** : en mode praticien, sans `professional_id` au jeton, `ActsComponent` affiche `acts.errors.noProfessionalId` (fr, en) dans la zone d'erreur visible au lieu d'échouer en silence sous le champ masqué. Spec `Given_APractitionerWithoutProfessionalIdInTheToken_When_ActCreated_Then_NothingIsSentAndAMessageIsShown`, rouge avant la correction.
- **REV-12-007** : `docs/RUNBOOKS.md` liste les six actions `[Idempotent]` et la conséquence d'un futur changement de format de clé (clés existantes inopérantes pendant 24 h, risque de double exécution d'un rejeu).
- Validations : `npx ng test pro-portal --watch=false --coverage` 124 verts, seuils tenus ; `npx ng lint` vert ; `npx ng build pro-portal` vert.

## CI rejouée en local avant la PR (10/12/2026)

**Décision de l'utilisateur** : avant chaque PR, tous les checks de `ci.yml` et `code-security.yml` sont rejoués en local, pour éviter les allers-retours de CI. Constat : la passe de fin d'itération n'avait joué ni `audit`, ni `semgrep`, ni `gitleaks`, ni les seuils de couverture .NET, ni les APK Release, ni `patient-web`, ni les builds `development`, et l'intégration et l'E2E dataient du point d'arrêt 3. Les scripts `scripts/ci-local/` (`ci-local.sh`, `ci-local-wsl.sh`, `ci-local-checks.py`) automatisent cette passe ; ils évaluent couverture et audit en Python parce que `jq` est absent du poste (Windows et WSL) ; documentation dans `docs/CHAINE_CI_CD.md`, « CI en local avant la PR », et commande dans `CLAUDE.md`. Ils ne sont pas exécutés par la CI (outil du poste).

**Résultats de la passe complète** (10/12/2026, commit `0ae9a3d`) :

- **Windows** : `test-detect-changes.sh` vert ; tests hors intégration des 11 solutions verts, couverture au-dessus de chaque seuil (Shared 72,6 %, Gateway 89,2 %, Appointment 93,8 %, Billing 90 %, Inventory 89,5 %, MedicalRecords 92,2 %, Notification 88 %, Patient 89,8 %, Staff 88,7 %, Compliance 89,1 %, Directory 79,8 %) ; `dotnet format --verify-no-changes` propre sur les 11 ; web : client Angular régénéré sans écart, builds de production et `development` des trois applications, tests avec couverture de `shared`, `backoffice`, `patient-web` et `pro-portal`, lint, couleurs, favicon ; mobile : client Kiota régénéré sans écart, tests Core (couverture 97,1 % pour un seuil de 97), architecture, format, couleurs, APK Release Patient (33,0 Mo) et Pro (31,2 Mo) sans configuration de trafic en clair ; audit NuGet (13 solutions) et npm : aucun avis High ou Critical (npm : un avis modéré `css-what` et un faible, non bloquants). `git status` vide après la passe.
- **WSL** : intégration des 10 projets verte (Shared 76, Billing 50, Patient 26, Staff 44, Inventory 24, Appointment 34, MedicalRecords 27, Notification 42, Compliance 13, Directory 38) ; Semgrep : 0 constat ; pile complète et E2E : **28 verts**.
- **Deux défauts trouvés, et corrigés** :
  1. **gitleaks** (aurait fait échouer la CI) : la clé KMS statique de MinIO (D5), valeur factice, dans `.env.example` et `MinioFixture.cs` (commit `2fa9c00`, déjà poussé). **Décision de l'utilisateur** : liste d'autorisation dans `.gitleaks.toml`, restreinte à ces deux fichiers ET à la valeur exacte, sous ses deux formes (base64 et décodée, gitleaks analysant aussi le décodage) ; scan de l'historique complet sans fuite, et contre-épreuve : une clé aléatoire au même endroit reste détectée. La clé statique reste une limite (OpenBao à l'itération 19).
  2. **E2E local** : les tests de résilience lancent `docker compose stop/start` sans `-p` ; avec un projet compose nommé, `COMPOSE_PROJECT_NAME` doit être exporté (2 échecs au premier passage, 28 verts ensuite). Corrigé dans `ci-local-wsl.sh` ; défaut de la passe locale, pas du code.
- `jq` est absent du poste : couverture et audit évalués en Python (`ci-local-checks.py`) avec les règles des scripts de la CI.

## Retours de recette

### RCT-12-01 : message de pièce manquante mi-français, mi-anglais (CT-12-002, 10/12/2026)

**Constat** (pas-à-pas « Inscription et profil ») : à la soumission sans pièce, le portail affichait le message traduit suivi du `detail` du serveur, en anglais et avec les codes bruts : « Une pièce justificative obligatoire est manquante : déposez-la avant de soumettre. Missing document(s) for the submission: diploma, identity, order_registration. » Cause : `httpErrorDetail` ajoutait le `detail` de `staff.missing_document` (ensemble `DETAIL_CODES`, Task 11) ; le serveur ne transmettait les pièces que dans ce texte anglais.

**Correction** (contrat d'abord) :

- **Contrat** : le schéma `Problem` porte l'extension `missingDocuments` (codes des pièces manquantes, pour `staff.missing_document` seulement) ; description de `submitProfessionalForVerification` mise à jour ; clients Angular et Kiota régénérés (seuls `Problem` et la description changent).
- **Shared** : `Error.Extensions` et `Error.WithExtension(name, value)` ; `ToObjectResult` recopie les extensions dans le problem+json, sans jamais remplacer `code`, `category` ni `correlationId`, et aucune pour une erreur interne.
- **Staff** : `StaffErrors.MissingDocument` porte `missingDocuments` (`StaffErrors.MissingDocumentsExtension`) ; le message anglais reste pour les journaux et les appels directs.
- **Web** : `httpErrorDetail` traduit `missingDocuments` par `documentKinds.<code>` (catalogue partagé, fr et en, les quatre pièces de RG-010 ; code brut si la clé manque) dans « À déposer : … » et n'affiche plus le `detail` ; `DETAIL_CODES` est supprimé. Résultat en français : « Une pièce justificative obligatoire est manquante : déposez-la avant de soumettre. À déposer : Diplôme, Pièce d’identité, Inscription à l’Ordre. »
- **Tests** (rouges avant la correction) : `ErrorTests`, `ErrorResultExtensionsTests` (extension présente, membre réservé conservé, rien pour une erreur interne), `ProfessionalTests` (extension), `PlatformApiTests` (intégration : `missingDocuments` dans la réponse), `http-error.util.spec.ts` (fr, en, code inconnu). Deux tests existants modifiés, justification : `http-error.util.spec.ts` et `profile.component.spec.ts` attendaient l'affichage du `detail` anglais, c'est-à-dire le défaut constaté ; ils vérifient désormais la liste traduite et l'absence du `detail`.

### RCT-12-02 : autorisation d'exercer absente du profil d'une profession sans Ordre (constaté en traitant RCT-12-01, corrigé sur accord de l'utilisateur, 10/12/2026)

**Constat** : pour une profession sans Ordre, le domaine exige `practice_authorisation` (ou `order_registration`, RG-010), mais l'écran « Mon profil » ne proposait que diplôme et pièce d'identité (`documentKinds` de `profile.component.ts`) : la soumission y était impossible depuis le portail. Compliance acceptait déjà ce type pour un professionnel ; seul l'écran était en cause.

**Correction** : `documentKinds` propose `practice_authorisation` quand la profession n'exige pas d'Ordre ; libellés « Autorisation d’exercer » et « Practice authorisation » dans `pro-portal/public/i18n`. Test rouge puis vert : `Given_AProfessionWithoutOrder_When_Selected_Then_ThePracticeAuthorisationIsRequestedAndUploadable` (`profile.component.spec.ts`).

### RCT-12-03 : champs et justificatifs obligatoires non signalés (10/12/2026)

**Demande** : marquer d'un astérisque, en rouge, les justificatifs obligatoires de « Mon profil professionnel », et traiter les cas semblables des autres formulaires.

**Recensement** (back-office, portail pro, web patient, applications mobiles) : Angular Material 22 affiche déjà l'astérisque des champs `matInput`, `matNativeControl` et `mat-select` portant `Validators.required`, mais dans la couleur du libellé. Trois cas n'étaient pas signalés : les justificatifs du profil (champs fichier hors Material), le **numéro d'Ordre** (obligatoire selon la profession, par un validateur de groupe que Material ne voit pas) et l'**autorisation d'exercer de l'établissement** (champ fichier). Le web patient n'a pas de formulaire ; l'unique formulaire mobile (langue, `SettingsPage`) a toujours une valeur.

**Correction** :

- **Charte** (`Healthy.DesignSystem/build.mjs`, `dist/scss/_material.scss` régénéré, `npm run check` : 58/58 contrastes conformes) : `hy.theme` colore en `--hy-color-danger-text` l'astérisque de Material et la nouvelle classe `hy-required-marker` des contrôles hors Material ; README, « Intégration dans Angular », point 5. Les trois applications en héritent.
- **Profil** : astérisque et `aria-required` sur chaque pièce, légende « Pièce obligatoire pour soumettre le profil. », suffixe `ui.requiredSuffix` (« (obligatoire) », catalogue partagé) dans l'`aria-label` ; numéro d'Ordre : `[required]="orderRequired()"`, qui affiche l'astérisque pour une profession à Ordre seulement.
- **Établissement** : astérisque dans le titre « Autorisation d’exercer », `aria-required` et suffixe sur le champ fichier.
- **Tests** (rouges puis verts) : `profile.component.spec.ts` (pièces marquées et légende, numéro d'Ordre selon la profession), `establishment.component.spec.ts` (autorisation marquée).

### RCT-12-04 : justificatif déposé non marqué « Déposé » avant un second dépôt (10/12/2026)

**Constat** : après le dépôt d'un justificatif depuis « Mon profil professionnel », la mention « Déposé » n'apparaissait pas ; elle n'apparaissait qu'après un second dépôt.

**Cause** : l'écran lisait les pièces dans le profil renvoyé par Staff, qui ne les connaît que par sa projection de `compliance.verification-document-added` : Compliance publie l'événement par son outbox (`Outbox:IntervalSeconds`, 5 s par défaut), puis Staff le consomme. Le rechargement du profil, juste après la réponse `201` de Compliance, arrivait avant la projection ; au dépôt suivant, la pièce précédente était projetée et s'affichait. Même cause pour la soumission : juste après un dépôt, elle pouvait être refusée en `staff.missing_document` pour une pièce pourtant déposée. Le test existant du dépôt supposait la projection immédiate, ce qui masquait le défaut. L'écran Établissement n'est pas concerné : il lit déjà ses justificatifs dans Compliance (`listVerificationDocuments`).

**Correction** (portail pro, aucun changement de contrat ni de service) :

- « Déposé » se lit dans Compliance (`listVerificationDocuments`, autorisé au professionnel concerné, POL-191), relu au chargement et après chaque dépôt ; la projection de Staff reste prise en compte.
- Soumission : un refus `staff.missing_document` dont toutes les pièces de `missingDocuments` sont présentes dans Compliance (relues) est relancé toutes les secondes, au plus 20 s (`DOCUMENT_PROJECTION_WAIT`) ; au-delà, ou pour une pièce réellement absente, le message traduit s'affiche (RCT-12-01).
- **Tests** : `Given_AFileUploaded_When_TheStaffProjectionIsNotYetUpdated_Then_TheKindIsMarkedUploadedAtOnce` et `Given_DocumentsUploadedButNotYetProjected_When_Submitted_Then_TheSubmissionIsRetriedUntilAccepted` (rouges puis verts) ; le refus d'une pièce réellement absente vérifie l'absence de nouvelle tentative. Test existant modifié, justification : `Given_AValidFile_When_Picked_…` simulait une projection de Staff immédiate (l'hypothèse fausse à l'origine du défaut) ; il lit désormais la pièce dans Compliance, avec les mêmes vérifications.

### RCT-12-05 : messages de succès et d'erreur invisibles en bas de page (10/12/2026)

**Constat** (CT-12-001, 002 et 004 prononcés OK) : sur « Mon profil professionnel », l'utilisateur qui enregistre ou soumet après avoir fait défiler la page jusqu'en bas ne voit ni le message de succès ni le message d'erreur, affichés en haut de l'écran.

**Recensement** : tous les écrans longs du portail pro affichent leurs messages en haut de page (Profil, Établissement, Membres, Paramètres, Actes) ; le profil et l'établissement n'ont même aucun message de succès pour un dépôt de justificatif ou une soumission (seul le statut change, en haut). Le back-office, lui, notifie ses actions par le `NotificationService` partagé (notification flottante en haut à droite, décision D21). L'écran d'invitation, court, n'est pas concerné.

**Correction** :

- **Portail pro** : service `ActionFeedback` (`core/action-feedback.ts`) au-dessus de `NotificationService` : succès traduit (3 s) et erreur (8 s, message souvent plus long). Chaque action des cinq écrans le notifie : profil (enregistrement, dépôt, soumission), établissement (création, informations, site, autorisation, soumission), membres (invitation, retrait), paramètres (enregistrement), actes (création) ; les erreurs du serveur, du contrôle local d'un fichier et l'absence d'identifiant de praticien aussi. Les messages en haut de l'écran restent : une erreur longue reste lisible après la disparition de la notification. Nouveaux libellés fr et en : `profile.submittedNotice`, `profile.documents.uploaded`, `establishment.created`, `establishment.infoSaved`, `establishment.submittedNotice`, `establishment.sites.added`, `establishment.authorisation.uploaded`, `members.revoked`, `acts.created`.
- **Charte** : les couleurs des notifications (`hd-snack--*`), jusqu'ici dans `backoffice/src/styles.scss`, passent dans `hy.theme` (`build.mjs`, `dist/scss/_material.scss` régénéré, 58/58 contrastes conformes), pour servir au portail pro ; README, « Intégration dans Angular », point 6.
- **Tests** : `action-feedback.spec.ts` ; faux service `testing/notifications.ts` dans les cinq specs d'écran, et une vérification de la notification ajoutée à 19 tests d'action existants (rouges avant la correction), sans autre modification de ces tests.

### RCT-12-06 : « Erreur réseau » sur le menu Vérifications du back-office (CT-12-003, 012, 013, 10/12/2026)

**Constat** : menu **Vérifications** : « Erreur réseau : la passerelle est-elle démarrée et l’URL gatewayUrl correcte (CORS compris) ? », alors que le tableau de bord indique tous les services sains.

**Diagnostic** (pile de recette `hy-it12`) : les deux files répondent par la Gateway (`200`, `Access-Control-Allow-Origin` présent, pré-vérification CORS `204`, jeton `platform-admin`) ; les métriques de la Gateway ne montrent **aucune** requête du navigateur sur ces routes depuis son démarrage. Cause : le back-office n'enregistrait pas `provideHealthyApi()` ; le client d'API généré (`ng-openapi-gen`) gardait son URL racine par défaut, `https://api.healthy.ci` (serveur de production du contrat), injoignable : statut `0`, donc « Erreur réseau ». Le tableau de bord et les écrans antérieurs passent par des services écrits à la main qui lisent `gatewayUrl`. Écrans touchés : tous ceux du back-office qui utilisent le client généré, soit **Vérifications, Référentiels, Support et Suspensions** (itération 12). Non détecté : les tests d'écran utilisent un faux client et les E2E ne pilotent pas le back-office.

**Correction** : `provideHealthyApi()` dans `backoffice/src/app/app.config.ts`, comme le portail pro. **Tests** : `backoffice/src/app/app.config.spec.ts` (nouveau, rouge avant la correction : la requête partait vers `https://api.healthy.ci`) vérifie qu'un appel du client généré vise `gatewayUrl` avec le jeton ; même garde-fou ajouté à `pro-portal/src/app/app.config.spec.ts`. L'image du back-office de la pile de recette doit être reconstruite.

### RCT-12-07 : session présentée comme expirée au bout de quelques minutes (CT-12-003, 005 à 008, 011 à 013, 017 prononcés OK, 10/12/2026)

**Constat** : après quelques minutes d'utilisation, un appel d'API échoue avec un message d'absence de connexion (« Vous n'êtes pas connecté ou votre session a expiré. Reconnectez-vous. », code `auth.unauthenticated`).

**Diagnostic** (pile `hy-it12`) : les métriques de la Gateway montrent des `401` sur les routes `verifications/*` avec `SecurityTokenExpiredException` (schémas `Professionals` et `Bearer`). Le jeton d'accès du realm vit 5 minutes (`accessTokenLifespan: 300`), la session SSO 12 heures. `authBearerInterceptor` envoyait `AuthService.getAccessToken()`, soit le jeton en mémoire, sans contrôler sa validité ; le seul renouvellement était `onTokenExpired`, un minuteur de keycloak-js déclenché à l'expiration, sans nouvel essai en cas d'échec et retardé par le navigateur dans un onglet en arrière-plan. Au-delà de 5 minutes, un jeton expiré partait donc dans les requêtes. Le `401` porte bien les en-têtes CORS (vérifié par `curl` avec `Origin`) : le message n'était donc pas une « Erreur réseau ». Les trois applications web sont concernées (intercepteur partagé). Ce défaut n'avait pas été détecté parce que les tests d'API et les E2E obtiennent un jeton neuf pour chaque scénario.

**Correction** : `AuthService.getValidAccessToken()` renouvelle le jeton s'il lui reste moins de 30 secondes (`updateToken(30)`, appels concurrents mutualisés par keycloak-js), relit alors ses claims, et rend le jeton courant si le renouvellement échoue (le serveur répond alors `401` et le message invite à se reconnecter, ce qui est juste quand la session est réellement expirée). `authBearerInterceptor` l'attend avant chaque envoi (`from(...)` puis `switchMap`). `onTokenExpired` est conservé.

**Tests** : `auth.service.spec.ts` (6 tests de `getValidAccessToken` : jeton de développement, sans Keycloak, renouvellement avec relecture des claims, jeton encore valable, échec du renouvellement, absence de jeton) et `http-interceptors.spec.ts` (`Given_ExpiredTokenRenewedBeforeRequest_When_Request_Then_SendsRenewedToken`), rouges avant la correction. L'intercepteur étant devenu asynchrone, les tests existants de l'intercepteur et les `app.config.spec.ts` des trois applications attendent la résolution des promesses (`flushPromises`) avant `expectOne`, sans autre modification. **Validations** : Vitest `shared` 216 (branches 94,31 %, seuil 94), `backoffice` 265, `patient-web` 16, `pro-portal` 133 ; `npx ng lint` sans erreur. Les images web de la pile de recette (back-office, portail pro, web patient) doivent être reconstruites.

**Écart antérieur constaté, puis traité** : la couverture des branches de `pro-portal` était à 97,96 % pour un seuil de 100 % (`profile.component.ts`, lignes 114, 177, 181 et 235, modifié par RCT-12-03 à 05), à l'identique sans cette correction, ce qui aurait fait échouer le job `web` de la CI. Ces branches sont désormais couvertes par 8 tests ajoutés à `profile.component.spec.ts`, sans modifier le code de production. Les tests portent sur : l'échec du chargement des référentiels ; les erreurs de soumission sans nouvelle tentative (erreur hors HTTP, réponse sans problème, autre code, `staff.missing_document` sans liste ou avec une liste vide) ; un justificatif sans type ; un profil sans identifiant. `pro-portal` : 150 tests, branches 205/205 (100 %).

### RCT-12-08 : « Élément introuvable » au dépôt de l'autorisation d'un cabinet (10/12/2026)

**Constat** : « Mon établissement », après le choix du fichier d'autorisation : « Élément introuvable. The resource was not found. »

**Diagnostic** : Compliance répond `404` au `POST /documents` (métriques de `hy-it12-compliance-api-1`), son refus « hors de portée ». Pour un établissement de type `practice`, l'écran envoyait `kind: practice_authorisation`. Or Compliance déduit le type de dossier de `kind` (`DocumentKinds.SubjectKindOf`, décision du contrat consignée ici à la Task 5, point 4) : seul `establishment_authorisation` désigne un établissement, `practice_authorisation` est une pièce de professionnel. Compliance cherchait donc un professionnel connecté dont l'identifiant serait celui de l'établissement, d'où le `404`. Directory, de son côté, n'accepte à la soumission que `establishment_authorisation` (`EstablishmentDocument.AuthorisationKind`) : même déposée, la pièce n'aurait pas débloqué la soumission. Ce défaut remonte à la Task 11 (choix du type selon le type d'établissement). Les E2E ne l'ont pas détecté parce que leur parcours crée une clinique.

**Correction** : `authorisationKind` vaut toujours `establishment_authorisation`. **Test** : `Given_APractice_When_APdfIsPicked_Then_UploadedAsPracticeAuthorisation` attendait le comportement fautif, contraire au contrat. Il est renommé `…Then_UploadedAsEstablishmentAuthorisation` et attend `establishment_authorisation` (rouge avant la correction) : c'est une correction de l'attendu, pas un affaiblissement.

### RCT-12-09 : sites enregistrés peu visibles, formulaire d'ajout toujours affiché (10/12/2026)

**Constat** : les sites enregistrés ne se distinguent pas du formulaire d'ajout. Demande de l'utilisateur : un formulaire qui n'apparaît qu'après un clic sur « Ajouter un site », et des sites enregistrés affichés en gras avec toutes les informations saisies.

**Correction** :

- **Écran** : chaque site est présenté en carte, avec le nom et les valeurs en gras et les libellés en texte secondaire : commune (libellé du référentiel, le code s'il est inconnu), adresse, point de repère, position et horaires (le texte saisi, sinon chaque entrée « clé : valeur »). Le formulaire est masqué derrière **Ajouter un site** et se referme après l'enregistrement ou par **Annuler**, qui efface la saisie. Il reste ouvert, avec la saisie, si le serveur refuse le site. Le bouton d'envoi devient « Enregistrer le site ».
- **Contrat (écart au plan)** : la réponse `Site` ne rendait pas les horaires. `openapi.yaml` lui ajoute `openingHours` (objet, facultatif) et `complete` (booléen, obligatoire ; voir RCT-12-10). L'ajout est rétrocompatible. Directory : `SiteResponse` et `DirectoryMappings`. Les clients Angular et Kiota sont régénérés (`site.ts`, `Site.cs`, `Site_openingHours.cs`, `kiota-lock.json`).

### RCT-12-10 : soumission refusée malgré un site et une autorisation (10/12/2026)

**Constat** : « Au moins un site complet est obligatoire avant de soumettre l'établissement. »

**Diagnostic** (base `HealthyDirectory`) : les deux sites de « Cabinet Johnson Health » n'ont que la commune ; aucun n'est complet au sens de RG-012 (`Site.IsComplete` : commune, adresse **ou** point de repère, **et** horaires). L'écran ne marquait obligatoires que le nom et la commune et ne disait pas ce qu'est un site complet. Par ailleurs, aucune autorisation n'était enregistrée (`EstablishmentDocuments` vide), conséquence de RCT-12-08. Le contrat n'a ni modification ni suppression de site : un site enregistré incomplet ne peut plus être complété.

**Correction** :

- **Formulaire** : il exige un site complet. Les horaires sont obligatoires (astérisque ; une saisie faite d'espaces est refusée), et l'adresse ou le point de repère est exigé (validateur de groupe, message « Renseignez une adresse ou un point de repère. »). La position reste facultative (CT-12-006). L'indication sous le formulaire décrit un site complet.
- **Sites existants** : un site renvoyé avec `complete: false` porte la mention « Site incomplet », avec ce qui lui manque et l'invitation à ajouter un site complet.
- **Message** `directory.missing_site` précisé (fr, en ; web et `.resx` du mobile, synchronisés par `ErrorCatalogSyncTests`) : « Au moins un site complet (commune, adresse ou point de repère, horaires) est obligatoire avant de soumettre l'établissement. »
- **Tests modifiés, avec justification** : `Given_OnlyANameAndACommune_When_SiteAdded_Then_AcceptedWithoutPosition` devient `Given_ACommuneALandmarkAndHoursWithoutPosition_When_SiteAdded_Then_AcceptedTheFormClosedAndTheListReloaded`. Ce que prouve CT-12-006 (aucune position exigée, commune et point de repère suffisent pour la localisation) est conservé ; seule l'acceptation d'un site sans point de repère ni horaires disparaît, puisqu'elle menait à l'impasse constatée. Les autres tests de sites ajoutent le point de repère et les horaires pour que leur formulaire soit valide, et ouvrent le formulaire avant d'agir, sans autre changement.

**Tests de RCT-12-08 à 10** : Directory, 2 tests d'application (`complete` et `openingHours` dans la réponse d'`addSite`) ; `establishment.component.spec.ts`, 10 nouveaux tests (formulaire à la demande, annulation, adresse ou point de repère, horaires obligatoires ou faits d'espaces, affichage complet en gras, horaires structurés et commune inconnue, site incomplet signalé) et 2 corrigés ; tous rouges avant la correction. **Validations** : Directory hors intégration, 154 verts ; `dotnet format --verify-no-changes` (Directory, Mobile) sans écart ; Vitest `pro-portal` 142 (`establishment.component.ts` à 100 %), `shared` 216, `backoffice` 265, `patient-web` 16 ; `npx ng lint pro-portal` et `npx ng build pro-portal` sans erreur ; `Healthy.Mobile.Core.Tests` 97, `Healthy.Mobile.ArchitectureTests` 21. Les tests d'intégration de Directory ne sont pas rejoués (seul le mapping de la réponse change). Il faut reconstruire les images Directory et portail pro de la pile de recette.

### RCT-12-11 : code à usage unique demandé sans indiquer son origine (10/12/2026)

**Constat** : à la reconnexion au back-office, après le mot de passe, une page demande « Code à usage unique » sans aucune précision sur l'origine de ce code.

**Diagnostic** : le flux `pro-browser` du realm `professionals` exige un TOTP (`auth-otp-form`) pour les comptes portant `mfa_required` : `platform_admin` et `verifier` l'incluent, Staff le pose pour `establishment_admin` (D7). À la première connexion, Keycloak fait enrôler une application d'authentification (QR code, page explicative). Aux connexions suivantes, le thème de base de Keycloak 25.0.6 (`login-otp.ftl`) n'affiche que le libellé `loginOtpOneTime`, « Code à usage unique », sans autre texte. Le runbook et le cahier de recette disaient seulement « TOTP exigé ».

**Correction** : `localizationTexts` du realm `professionals` (fr, en) surcharge `loginOtpOneTime` : « Code à 6 chiffres affiché par votre application d’authentification (FreeOTP, Google Authenticator ou Microsoft Authenticator), configurée lors de votre première connexion ». C'est une surcharge de libellé dans le realm exporté, sans thème personnalisé. Le realm étant déjà importé dans la pile de recette, les deux textes y ont été appliqués par l'API d'administration (`kcadm.sh`, sans effet sur les comptes). RUNBOOKS, nouvelle section « Code à usage unique (TOTP) » : enrôlement, connexions suivantes, réinitialisation d'une application perdue (suppression de l'identifiant `otp` dans la console), application d'une modification du realm à une pile déjà démarrée. Le cahier de recette (prérequis, point 3) décrit l'enrôlement.

**Test** : `TotpLoginPageIT` (nouveau, rouge avant la correction : la page du code ne contenait pas le texte attendu). Le test crée un compte avec `mfa_required`, enrôle une application TOTP en calculant le code à partir du secret de la page (HmacSHA1, 6 chiffres, 30 s), se reconnecte, puis vérifie que la page du code nomme l'application d'authentification. **Validations** : `./mvnw -B verify` sous WSL, `BUILD SUCCESS`, 24 tests d'intégration (23 + 1) et les tests unitaires. Le job `keycloak` de la CI l'exécute (failsafe, `*IT`).

### Constat sans défaut : site complet signalé « Site incomplet » (11/12/2026)

Un site saisi avec point de repère et horaires portait la mention d'incomplétude. Les données étaient complètes en base ; l'image `directory-api` de la pile de recette datait d'avant RCT-12-10 et ne renvoyait pas `complete`, que le portail (servi en local, à jour) lisait comme faux. Image reconstruite depuis le dépôt, aucun changement de code. De même, l'image `backoffice` datait d'avant RCT-12-07 (renouvellement du jeton absent) : reconstruite.

### RCT-12-12 : pas de fil d'Ariane dans le portail professionnel (11/12/2026)

**Constat** : les applications manquent de fil d'Ariane.

**Diagnostic** : le back-office en a un depuis l'itération 07 (`AppBreadcrumbComponent`, toutes ses routes couvertes, y compris celles de l'itération 12). Le portail pro n'en a pas, alors qu'il a deux niveaux (« Mon établissement », puis « Membres et invitations », « Actes et tarifs », « Paramètres ») ; ses pages de second niveau n'ont qu'un lien « Retour à mon établissement ». Le web patient n'a qu'une page (accueil) : un fil n'y montrerait que l'accueil, il n'est pas ajouté.

**Correction** : chaque route du portail pro déclare la clé de traduction de son niveau (`data.breadcrumb`) ; `RouteBreadcrumbComponent` (`layout/breadcrumb/`), placé en tête du contenu de la coque, parcourt la route active et rend le composant partagé `app-ui-breadcrumb` : accueil, niveaux intermédiaires en lien, page courante sans lien (`aria-current="page"`). La clé est lue sur la configuration de la route elle-même, pas sur les `data` héritées : l'enfant vide de `establishment` en hériterait et doublerait l'élément. Masqué sur l'accueil. Libellés `breadcrumb.*` en français et en anglais. Les liens « Retour » des pages sont conservés.

**Test** : `route-breadcrumb.component.spec.ts` (8 tests, rouge avant le composant et les libellés) : accueil sans fil, page de premier niveau, établissement affiché une seule fois, page imbriquée avec lien vers l'établissement, route à paramètre, adresse inconnue, changement de langue, et toutes les routes de l'application porteuses d'une clé traduite en fr et en en. `shell.component.spec.ts` vérifie la présence du fil. **Validations** : `pro-portal` 158 tests, branches 209/209 (100 %), lint, build, contrôle des couleurs en dur.

### RCT-12-13 : rôles non traduits dans « Membres et invitations » (11/12/2026)

**Constat** : la liste des membres affiche les codes des rôles, par exemple « establishment_admin, practitioner ».

**Diagnostic** : la liste joignait les codes bruts (`member.roles?.join(', ')`), alors que les libellés existaient (`members.roles.*`, utilisés par le formulaire d'invitation). Le même affichage brut existait dans le sélecteur d'établissement de l'en-tête (composant partagé, « Clinique (establishment_admin) ») et dans la fiche de la recherche du support au back-office, qui affichait aussi le statut brut de l'appartenance (`active`).

**Correction** : libellés des rôles et des statuts d'appartenance déplacés dans le catalogue partagé (`membership.roles.*`, `membership.status.*`, fr et en, `shared/i18n/assets`), retirés de pro-portal (`members.roles`, `members.status`). Les quatre écrans traduisent chaque rôle : liste et formulaire des membres, invitation, sélecteur d'établissement, recherche du support (rôles et statut).

**Test** : rouges avant la correction : `members.component.spec.ts` (rôles traduits dans la liste, aucun code brut), `establishment-selector.component.spec.ts` et `support-search.component.spec.ts`. Ces deux derniers attendaient les codes bruts (« secretary, reception », « establishment_admin ») : l'assertion est remplacée par les libellés traduits, ce qui la renforce (commentaire dans chaque test).

### RCT-12-15 : « Accès refusé » pour un membre invité après acceptation (11/12/2026)

**Constat** : une invitée (`alice@cooper.com`), après inscription et acceptation de l'invitation, voit « Accès refusé : votre compte n’a pas le rôle requis pour cette action. ».

**Diagnostic** : l'acceptation réussit (`POST /invitations/{token}/accept` 200 dans Staff). Le portail navigue ensuite vers « Mon établissement », dont la page lit l'établissement et ses sites (`getEstablishment`, `listSites`). Ces deux routes portent POL-111 (`establishment_admin`) : Directory répond 403 à tout autre membre. Les gardes des écrans Membres, Actes et Paramètres renvoient d'ailleurs tout non-administrateur vers cette même page : un praticien, une secrétaire ou un accueil y tombaient toujours sur ce refus. Le serveur est conforme au contrat ; le défaut est dans le portail.

**Correction** : la route « Mon établissement » charge `EstablishmentPageComponent` (`features/establishment/member/`), qui affiche la vue d'administration existante, ou, pour un membre de l'établissement actif sans le rôle `establishment_admin`, la nouvelle vue de membre `EstablishmentMemberComponent`. Cette vue montre le nom et le statut de l'établissement (`getMyEstablishments`, ouvert à tout membre), les rôles du jeton traduits, une mention « gérés par ses administrateurs », et le lien « Actes et tarifs » pour un praticien (POL-141). Elle n'appelle aucune route POL-111. Le choix suit le sélecteur d'établissement sans navigation. La vue d'administration reste affichée sans Keycloak, sans établissement, ou si l'établissement actif n'est pas dans le jeton. Le composant de la vue d'administration n'est pas modifié (l'implémenteur de RCT-12-14 y travaillait en parallèle).

**Test** : `establishment-member.component.spec.ts` (13 tests, rouge avant les composants) : vue de membre pour chaque rôle non administrateur, vue existante pour un administrateur, sans établissement, établissement hors du jeton ou sans Keycloak, bascule sans navigation, contenu de la vue (nom, statut, rôles, lien Actes pour le seul praticien, identifiant tant que le nom est inconnu). `app.routes.spec.ts` : le cas `/establishment` avec le rôle `secretary` attendait la vue d'administration, ce qui était le défaut ; il attend désormais la vue de membre, un cas « administrateur » vérifie la vue d'administration, et les redirections des non-administrateurs aboutissent à la vue de membre ; la doublure de `EstablishmentNamesService` reçoit `summaries`.

### RCT-12-14 : formulaires affichés à la demande (11/12/2026)

**Constat** : dans les écrans, les formulaires étaient affichés en permanence (profil, création et informations de l'établissement, invitation, ajout d'acte, paramètres, suspension, `input file` des justificatifs). Demande de l'utilisateur : n'afficher un formulaire qu'après un clic sur un bouton dédié, les informations étant d'abord lues. Modèle : le formulaire de site (RCT-12-09, `siteFormOpen`). Plan : `planning/iteration-12-rct-12-14-formulaires-a-la-demande.md`. Front seul, aucun changement de contrat.

**Décision** : un signal `…FormOpen` par formulaire, sans composant générique. Lecture d'abord (liste de définitions `dl`, « Non renseigné » pour une valeur vide) ; un bouton nomme l'action ; le formulaire remplace la lecture (modification) ou s'affiche sous la liste (ajout), le bouton d'ouverture est masqué et le focus va au premier champ ; « Annuler » referme, rétablit les valeurs courantes et rend le focus au bouton ; un enregistrement réussi referme ; une erreur locale ou du serveur laisse ouvert avec la saisie. Utilitaire partagé `core/focus.ts` (`focusAfterRender`, `afterNextRender`, avec son test) dans pro-portal ; le back-office l'inline (un seul usage).

**Écrans modifiés** :

- **Mon profil** : lecture (nom, genre, profession, spécialités en libellés, numéro d'Ordre si la profession l'exige, présentation) et **Modifier mon profil** ; sans profil, message et **Créer mon profil** (un signal `loaded` évite d'annoncer « aucun profil » pendant le chargement). Justificatifs : plus de champ fichier visible ; le champ est masqué (`hidden`) et le bouton **Déposer** / **Remplacer** (si la pièce est déposée) le déclenche par `click()`, avec le libellé accessible (« Déposer Diplôme (obligatoire) »). Les contrôles de type et de taille sont inchangés.
- **Mon établissement** : sans établissement, message et **Créer un établissement** ; informations en lecture et **Modifier les informations** ; sites inchangés (le focus va désormais au premier champ à l'ouverture et au bouton à l'annulation) ; autorisation : pièces listées (« Aucune pièce déposée pour le moment » sinon) et **Déposer l'autorisation** (champ masqué). Un seul formulaire ouvert à la fois : ouvrir les informations referme celui du site (saisie effacée), et inversement ; changer d'établissement actif referme les deux.
- **Membres et invitations** : **Inviter un membre**, formulaire refermé après l'envoi (confirmation « Invitation envoyée à … » conservée, masquée à la réouverture). **Actes et tarifs** : **Ajouter un acte**. **Paramètres** : valeurs en vigueur en lecture (horizon, préavis, annulation, acompte, paiement sur place « Oui/Non », rappels ou « Aucun ») et **Modifier les paramètres** ; la version reste affichée.
- **Back-office, Suspensions** : à la sélection d'un compte non suspendu, bouton **Suspendre** ; le formulaire n'apparaît qu'au clic ; changer de compte le referme ; « Lever la suspension » inchangé.

**Choix et écarts au plan** (option la plus proche de `siteFormOpen`) :

- **Téléphone** : la lecture du profil ne montre pas de téléphone, le modèle `ProfessionalProfile` n'en porte pas.
- **Paramètres sans lecture possible** : si les paramètres ne se chargent pas (erreur), la lecture et le bouton ne sont pas affichés, seule l'erreur l'est ; auparavant le formulaire restait saisissable avec les valeurs par défaut.
- **Création d'établissement acceptée mais claim non encore posé** : le formulaire de création se referme (création réussie) et le message « Création en cours » s'affiche ; le bouton de création reste visible comme avant (le formulaire l'était).
- **Suspensions, « Annuler »** : il referme le formulaire et vide la saisie sans abandonner la sélection du compte (auparavant il abandonnait la sélection, `clearSelection()` est conservée pour les autres usages).
- **Membres, Actes, Paramètres** : changer d'établissement actif ne referme pas le formulaire (comportement antérieur de ces écrans conservé) ; seul l'écran Mon établissement le fait.
- `apply()` du profil et `fillInfoForm()` utilisent `reset(valeurs)` au lieu de `patchValue` pour aussi effacer l'état « touché » (aucune erreur résiduelle à la réouverture).

**Tests adaptés, avec justification** (aucune assertion retirée ni affaiblie : le formulaire devant être ouvert pour saisir, chaque test ajoute le clic d'ouverture avant d'agir) :

- `profile.component.spec.ts` : 11 tests qui saisissent dans le formulaire (création, validations, numéro d'Ordre, premier enregistrement, jeton, erreur du serveur, ligne d'Ordre selon la profession, astérisque du numéro, autorisation d'exercer, référentiels en échec) ouvrent d'abord le formulaire ; `Given_ReferentialsFailToLoad…` lit la valeur du champ « Awa » après ouverture. Le test des astérisques garde ses assertions sur le champ masqué (`aria-required`, `aria-label`) ; le libellé accessible est en plus porté et vérifié sur le bouton.
- `establishment.component.spec.ts` : 4 tests de création et 2 tests d'informations ouvrent d'abord leur formulaire ; les tests de sites et de l'autorisation ne changent pas (le champ masqué porte les mêmes attributs).
- `members.component.spec.ts` : 5 tests d'invitation ouvrent le formulaire. `acts.component.spec.ts` : `fillAct` ouvre le formulaire ; 3 tests lisent ou saisissent après ouverture (la liste des praticiens proposés, l'absence du champ praticien pour un praticien non administrateur). `settings.component.spec.ts` : 9 tests de saisie ouvrent le formulaire. `suspension-search.component.spec.ts` : inchangé (ses tests appellent le composant directement).

**Tests ajoutés** (70, rouges avant l'implémentation sauf le test de l'utilitaire, écrit avec lui) : profil +20, établissement +19, membres +7, actes +6, paramètres +9, suspensions +8, `focus.spec.ts` +1. Ils couvrent, pour chaque écran, la lecture sans champ de saisie, le bouton, l'ouverture (préremplissage, bouton masqué, focus), l'annulation (saisie abandonnée, focus rendu, réouverture sur les valeurs courantes), la fermeture après succès, le maintien ouvert sur erreur serveur ou locale, un seul formulaire à la fois, le déclenchement du sélecteur de fichier (`click()` espionné) et les libellés « Déposer » / « Remplacer ».

**Validations** : Vitest `pro-portal` 234 tests verts ; branches 220/221 : tous les fichiers touchés sont à 100 %, le seul écart est `features/establishment/member/establishment-member.component.ts` (ligne 31, RCT-12-15, traité en parallèle, hors périmètre de ce point). Vitest `backoffice` 273 tests verts, branches 75,87 % (239/315, seuil 75 %, valeur de départ conservée). `shared` non touché, non rejoué. `npx ng lint` (4 projets) et `npx ng build pro-portal`, `npx ng build backoffice` sans erreur ; `.github/scripts/check-hardcoded-colors.sh` : aucune couleur en dur. Libellés fr et en ajoutés (`profile.*`, `establishment.*`, `members.*`, `acts.*`, `settings.*`) ; le libellé « Suspendre » du back-office réutilise `suspensions.suspend`.

### RCT-12-16 : présentation des écrans (11/12/2026)

**Constat** : « l'affichage des informations laisse à désirer ; un design un peu comme celui du tableau de bord serait mieux ». Plan : `planning/iteration-12-rct-12-16-presentation-des-ecrans.md` (tâches 1 à 5). Front seul (`Healthy.Web/projects/{shared,pro-portal,backoffice}`), aucun changement de contrat, de route, d'API ni de dépendance ; comportement des écrans inchangé.

**Livré** :

- **Composants de présentation** (`shared/ui`, standalone, `OnPush`, préfixe `app-ui-`, exportés par `index.ts`, tests écrits avant les composants) : `PageHeaderComponent`, `SectionCardComponent`, `InfoListComponent`, `StatusBadgeComponent` (type `Severity`), `EmptyStateComponent`, `NoticeComponent` et la fonction `statusSeverity` (correspondance de la règle 4, statut inconnu : neutre). Styles en rôles `--hy-*` uniquement (les jetons d'espacement sont nommés en pixels : `--hy-space-16` vaut 16 px).
- **Accueil du portail pro** : tableau de bord à deux tuiles (`hd-kpi-row`, `hd-stat-card`) « Mon profil » (badge du statut, lien `/profile`, invitation à créer le profil sur `404`) et « Mon établissement » (nom et badge du statut de l'établissement actif par `EstablishmentNamesService`, lien `/establishment`, invitation à créer s'il n'y en a pas) ; le texte « Les services arrivent bientôt » (`home.soon`) est supprimé. Aucune nouvelle route : `getMyProfessionalProfile` et `getMyEstablishments`. Une erreur de chargement est absorbée (tuile sans statut, lien conservé). Tests : `home.component.spec.ts` (nouveau, rouge avant le composant).
- **Portail pro** : Mon profil (statut en badge, motif de refus en encadré `danger`, informations en grille, justificatifs en cartes avec badge « Déposé » ou « À déposer »), Mon établissement (statut, informations, sites en grille de cartes, autorisation, liens d'administration en barre d'actions, bouton de soumission en pied de page), vue de membre, Membres et Actes (`mat-table` dans une carte, statut en badge, mention CMU en badge), Paramètres (informations en grille), Invitation (carte centrée), page introuvable (état vide avec bouton). Libellés nouveaux en fr et en anglais (`*.intro`, titres de cartes, en-têtes de colonnes, `profile.documents.todo`, `home.profile.*`, `home.establishment.*`).
- **Back-office** : file des vérifications (tableau dans une carte, type et statut « En attente » en badges), dossier (en-tête avec badges de type et de statut, informations en grille, sites et justificatifs en cartes avec action, décision dans une carte), suspensions (recherche en carte, résultats en tableau avec badge de statut, panneau du compte en carte avec badge), référentiels (tableau dans une carte, actif ou inactif en badge), support (fiche du compte en carte avec badge, appartenances en tableau avec badge).

**Choix et écarts au plan** (option la plus proche du tableau de bord) :

- **Niveau des titres dans le back-office** : sa coque porte déjà le `h1` (`shell__heading`). `PageHeaderComponent` reçoit une entrée `level` (1 par défaut, 2 pour le back-office) et `SectionCardComponent` une entrée `level` (2 par défaut, 3 sous un titre de page de niveau 2), pour garder une hiérarchie de titres valide (règle 8). Non prévu par le plan.
- **Marqueur d'obligation** : `SectionCardComponent` reçoit une entrée `required` (astérisque `hy-required-marker` après le titre) pour la carte « Autorisation d'exercer » ; non prévu par le plan.
- **Accueil sans client d'API** : `HomeComponent` résout `Api` à l'appel (`Injector`), comme `EstablishmentNamesService`, pour que les tests de routes (qui n'enregistrent pas `HttpClient`) continuent de rendre l'accueil.
- **Sites et valeurs de lecture** : les sites gardent leur `dl` propre (valeurs et nom en gras, test `RCT-12-09` sur la graisse) au lieu de `InfoListComponent`. Les rôles des membres restent un texte « A, B » (test existant), pas des badges. La grille d'informations des paramètres n'affiche jamais « Non renseigné » (les rappels vides affichent « Aucun », valeur de `emptyLabel`).
- **Barre d'actions** : un bouton projeté dans `[actions]` doit être le seul nœud racine de son `@if` (avertissement NG8011) ; la page Mon établissement a été découpée en conséquence (documenté dans `FRONTEND_ARCHITECTURE.md`).
- **Badge de statut des suspensions** : le libellé est celui de `verifications.status.<statut>` ; un statut non traduit affiche son code brut en neutre (`statusLabel`). La file des vérifications n'a pas de statut dans son modèle : toutes ses lignes portent le badge « En attente ».
- **Barre d'actions du dossier de vérification** : la décision (Valider, Refuser et formulaire de motif) est dans une carte « Décision » ; le bouton « Retour à la file » reste un bouton (`back()`).

**Tests adaptés, avec justification** (sélecteurs seulement, aucune assertion retirée) :

- `app.routes.spec.ts` : `h1.home__title` devient `h1` (2 assertions) et `h1.not-found__title` devient `h1` : le titre est désormais rendu par `app-ui-page-header`, dont le `h1` ne porte plus ces classes ; l'assertion d'absence de l'accueil sur la page introuvable (`h1.home__title` nul) devient `section.home` nul. Le contenu attendu (« Welcome », « Page not found », lien `a.not-found__link` vers `/`) est inchangé.
- `support-search.component.spec.ts` : `.support__memberships li` devient `.support__memberships .support__membership` (2 assertions) : les appartenances sont un tableau (ligne `tr`), non plus une liste. Les textes attendus (« Administrator, Practitioner », « Active ») sont inchangés.
- Tous les autres tests des écrans passent sans modification : les classes et attributs existants ont été conservés (sur l'élément hôte des composants projetés, par exemple `.profile__error`, `.establishment__info-summary`).

**Tests ajoutés** : `shared/ui` : 7 fichiers de test (en-tête, carte de section avec `level` et `required`, liste d'informations, badge, `statusSeverity`, état vide, encadré avec rôle par défaut) ; `pro-portal` : accueil (15), badges de statut du profil, de l'établissement, des membres, de la vue de membre et des justificatifs ; `backoffice` : badges de la file, du dossier, des résultats et du panneau de suspension (libellé traduit ou code brut), des référentiels et de la fiche support (statuts, champs absents).

**Validations** : Vitest `shared` 261 tests verts, branches 94,57 % (209/221) ; `pro-portal` 266 tests (235 au départ), branches 100 % (233/233) ; `backoffice` 285 tests (273 au départ), branches 76,02 % (241/317, seuil 75 %, plancher du plan 75,87 %) ; `patient-web` 16 tests verts. `npx ng lint` (4 projets), `npx ng build pro-portal`, `backoffice` et `patient-web` sans erreur ni avertissement ; `.github/scripts/check-hardcoded-colors.sh Healthy.Web/projects` : aucune couleur en dur. Fins de ligne préservées (CRLF ou LF selon le fichier). À revoir visuellement par l'utilisateur : fr et en, clair et sombre (voir le cahier de recette).

### RCT-12-17 : « Mon profil » pour les rôles non soignants (11/12/2026)

**Constat** : une secrétaire croyait devoir choisir une profession dans « Mon profil ». Décision : la liste des professions reste inchangée (rôle d'établissement et non profession de santé : US-010, RG-010, RG-011) ; le portail l'explique. Plan : `planning/iteration-12-rct-12-17-18-profil-des-membres.md` (tâche 1). Front seul (`Healthy.Web/projects/pro-portal`).

**Livré** :

- `core/non-clinical.ts` : `isNonClinicalOnly(memberships)`, vrai si le compte a au moins une appartenance et qu'aucune ne porte `practitioner`, `replacement` ou `establishment_admin` (test seul : `non-clinical.spec.ts`). Les composants y ajoutent la condition « Keycloak actif ».
- « Mon profil » : encadré d'information (`NoticeComponent` `info`, classe `profile__non-clinical`, clé `profile.nonClinicalNotice`, fr et en) en tête de page pour tout compte. Un compte non soignant seulement **sans profil** ne voit que cet encadré (ni statut, ni « Créer mon profil », ni justificatifs) ; avec un profil (ou un profil minimal), la page reste complète : consultable et modifiable.
- Accueil : la tuile « Mon profil » d'un compte non soignant seulement sans profil affiche « Aucune vérification nécessaire pour votre rôle » (`home.profile.notRequired`) au lieu de l'invitation, et son lien devient « Ouvrir mon profil » (vers la page qui explique).

**Choix** : le bandeau est affiché à tout compte, y compris praticien (règle 2 du plan). Les messages d'erreur et de confirmation restent visibles même quand seul l'encadré est affiché. `AuthService` est injecté dans `ProfileComponent` et `HomeComponent` : `home.component.spec.ts` et `profile.component.spec.ts` fournissent désormais un `AuthService` simulé (le jeton `AUTH_CONFIG` n'est pas fourni dans ces tests), sans retirer ni modifier d'assertion ; le cas « sans client d'API » de l'accueil reçoit le même fournisseur. La mise en page de « Mon profil » est ré-indentée (deux blocs sous `@if`), d'où un diff HTML plus large que le changement réel.

### RCT-12-18 : noms repris de l'inscription (11/12/2026)

**Constat** : le prénom et le nom saisis à l'inscription Keycloak devaient être ressaisis dans « Mon profil » (le profil minimal créé par Staff à l'acceptation d'une invitation a des noms vides). Plan : même fichier (tâche 2).

**Livré** :

- `AuthService.givenName()` et `familyName()` (11/12/2026, avant ce plan) : claims `given_name` et `family_name` de la portée `profile`, rognés, `null` si vides ; test `Given_NameClaims_When_SyncProfile_…` dans `auth.service.spec.ts`.
- `ProfileComponent.openForm()` : à l'ouverture du formulaire, un prénom ou un nom vide est rempli avec ceux du jeton ; une valeur enregistrée n'est jamais écrasée ; « Annuler » rétablit les valeurs enregistrées (vides comprises) et la réouverture refait le pré-remplissage ; rien n'est envoyé sans clic sur « Enregistrer ». Aucun changement de contrat ni de service.

**Tests ajoutés** : `non-clinical.spec.ts` (8 cas) ; `profile.component.spec.ts` : 7 cas de non soignant (encadré en tête, encadré seul sans profil, profil existant modifiable, 4 comptes au comportement inchangé)  et 7 cas de pré-remplissage ; `home.component.spec.ts` : 5 cas (message court, 3 comptes inchangés, profil existant).

**Validations** : Vitest `pro-portal` 293 tests (266 au départ), branches 100 % (249/249) ; `shared` 261 tests, branches 94,57 % (209/221) ; `ng lint`, `ng build pro-portal` et `check-hardcoded-colors.sh` verts.


### RCT-12-19 : « Modifier mon profil » proposé à un non-soignant qui ne peut pas enregistrer (11/12/2026)

**Constat** : les comptes non praticiens ont le bouton « Modifier mon profil » alors qu'ils ne pourront jamais enregistrer.

**Diagnostic** : la profession est obligatoire, dans le formulaire comme côté serveur (`UpdateMyProfessionalProfileCommandValidator`, `Profession` `NotEmpty`). L'acceptation d'une invitation crée un profil minimal sans profession (`Professional.CreateShell`). La règle de RCT-12-17 ne réduisait l'écran à l'encadré que « sans profil » : avec ce profil minimal, une secrétaire voyait le profil, les justificatifs et « Modifier mon profil », sans pouvoir aboutir ; l'accueil affichait un badge « Brouillon ».

**Correction** : un compte non soignant seulement dont le profil n'a pas de profession (aucun profil ou profil minimal) ne voit que l'encadré dans « Mon profil » (`noticeOnly`), et la tuile de l'accueil affiche « Aucune vérification nécessaire pour votre rôle », sans badge (`profileNotRequired`). Un profil réel (profession renseignée) reste consultable et modifiable. Limite : un non-soignant ne peut pas corriger son nom dans Seneya (il le fait dans son compte Keycloak) ; rendre la profession facultative changerait le contrat de `updateMyProfessionalProfile` et la règle RG-010.

**Test** : rouges avant la correction : `profile.component.spec.ts` (profil minimal sans profession : encadré seul, ni bouton, ni lecture, ni justificatifs) et `home.component.spec.ts` (profil minimal : message court, sans badge). Le test d'accueil « profil existant, tuile inchangée » utilisait un profil sans profession, cas désormais traité par le nouveau test : la profession `doctor` y est ajoutée pour garder le scénario « profil réel », assertions inchangées ; le test de profil équivalent porte un commentaire. **Validations** : `pro-portal` 295 tests, branches 253/253 (100 %), lint, build.

### RCT-12-20 : recherche des professionnels et des établissements par l'administrateur (11/12/2026)

**Constat** (CT-12-015) : dans l'écran Suspensions, la recherche par nom ne retournait rien pour des comptes pourtant présents. Plan : `planning/iteration-12-rct-12-20-recherche-administrateur.md` (tâches 1 à 5).

**Cause** : la recherche par nom ne parcourait que la file des vérifications en attente (D12) ; un professionnel vérifié ou un établissement publié n'était trouvé que par son UUID. Le contrat n'avait aucune route de recherche pour l'administrateur.

**Décisions** : R1 `GET /api/v1/admin/professionals?q=` (`adminSearchProfessionals`, Staff, POL-192) : « contient », insensible à la casse, sur prénom, nom, « prénom nom » et e-mail, 20 résultats au plus triés par nom puis prénom, réponse `AdminProfessionalSummary` (`id`, `firstName`, `lastName`, `email`, `profession`, `verificationStatus`). R2 `GET /api/v1/admin/establishments?q=` (`adminSearchEstablishments`, Directory, POL-192) : sur le nom, réponse `EstablishmentSummary`. `q` de 2 à 100 caractères après rognage, sinon `400` ; liste vide plutôt que `404` ; aucune entrée au journal d'audit (R3, D14 inchangé). R4 : l'écran garde la recherche par UUID ; un texte non UUID appelle la route du type choisi ; e-mail (professionnel) et statut réel en badge ; « Suspendre » ou « Lever la suspension » selon le statut réel ; moins de 2 caractères : message local, aucun appel ; aide « Nom, e-mail ou identifiant » / « Nom ou identifiant » (fr, en).

**Extension de D3** : troisième vue en lecture seule du rôle système de Directory, `admin_establishment_search` (`EstablishmentId`, `Name`, `Kind`, `Status` des établissements non supprimés ; aucune adresse, aucun contact, aucun paramètre), créée par la migration `20261211120000_AddAdminEstablishmentSearchView`. Comme les deux premières, la vue est `security_invoker` : le rôle `healthy_directory_system` reçoit `SELECT` sur la vue, `SELECT ("Kind", "DeletedAt")` sur `Establishments` (en plus de `Id`, `Name`, `Status`, `SubmittedAt`, `CreatedAt`) et une politique `system_read_search` (`DeletedAt IS NULL`). Conséquence assumée : par ces colonnes, le rôle lit désormais l'identifiant, le nom, le type, le statut et les dates de **tous** les établissements non supprimés, et non plus des seuls dossiers en attente ; il n'a toujours aucun droit d'écriture, ni sur le téléphone, l'identifiant légal ou les motifs. Lecteur `IAdminEstablishmentSearchReader` (implémenté par `AdminEstablishmentSearchReader`, seul avec les deux autres à toucher `DirectorySystemDbContext`). Consigné au DAT § 3 (D3 et réalisé à l'itération 12, point 4).

**Livré** : contrat (deux routes, schémas `AdminProfessionalSummary(ies)`), clients Angular (`ng-openapi-gen`) et .NET (Kiota) régénérés par les scripts, jamais modifiés à la main. Staff : `AdminSearchProfessionalsQuery`, validateur, handler, `IProfessionalRepository.SearchAsync` (`EF.Functions.ILike`, jokers `%`, `_` et `\` échappés, `AsNoTracking`), action `ProfessionalsController.AdminSearch` (`Policies.AdministerPlatform`). Directory : requête, validateur, handler, lecteur, vue, migration, `AdminEstablishmentsController` (`Policies.AdministerPlatform`). Back-office : `SuspensionsService.find` (routes de recherche, `MIN_SEARCH_LENGTH`), `SuspensionSearchComponent` (colonne e-mail pour un professionnel, message `queryTooShort`), libellés `suspensions.queryLabel.*`, `suspensions.queryTooShort`, `suspensions.columns.email`.

**Écart au plan** : la **Gateway** n'avait aucune route `/api/v1/admin/...` : sans elle, les deux routes ne sont pas joignables depuis le back-office. Deux routes YARP ajoutées dans `Healthy.Gateway/src/Healthy.Gateway/appsettings.json` (`admin-professionals-v1` vers `staff-api`, `admin-establishments-v1` vers `directory-api`), avec deux cas dans `PlatformRoutingTests` (rouges avant l'ajout). Le fichier n'est pas dans la liste du plan ; aucun autre écart. Professionnels « non supprimés » : `Professional` n'a pas de suppression logique, tous sont donc recherchés (un profil minimal sans nom l'est par son e-mail, et s'affiche sous son e-mail).

**Tests ajoutés** : Staff `AdminSearchProfessionalsTests` (validateur : vide, 1, 2, 100, 101 caractères, rognage ; handler : projection, terme rogné en minuscules et limite 20, aucune entrée d'audit, statuts) et une ligne de `PlatformControllersTests` (POL-192) ; Directory `AdminSearchEstablishmentsTests` (mêmes cas) et `ModelAndMigrationTests` (SQL de la migration : `security_invoker`, `SELECT` seulement, aucun champ de contact) ; Gateway : 2 cas de routage ; Vitest : `suspensions.service.spec.ts` (6 cas : professionnel, établissement, e-mail, 1 caractère sans appel, erreur serveur, nom vide) et `suspension-search.component.spec.ts` (7 cas : message local, disparition du message, professionnel vérifié avec e-mail et badge, établissement publié sans colonne e-mail, suspendu avec « Lever la suspension », aide par type, erreur 500 traduite). `ContractCoverageTests` et `FromServicesResolutionTests` de Staff et Directory verts. Rouges constatés avant le code : compilation des tests Staff (requête et handler absents), tests Vitest (`email` inconnu de `SuspensionTarget`), cas de routage de la Gateway (échec d'assertion) ; côté Directory, les tests ont été écrits avant le code applicatif et le code d'infrastructure, et les deux tests d'adaptation ci-dessous sont passés au rouge à l'ajout de la vue.

**Tests existants adaptés (justifiés, aucun retiré)** : `ModelAndMigrationTests.Given_SystemContext_…` (désormais trois vues et leurs colonnes) et `ArchitectureTests.Given_InfrastructureAssembly_When_CheckingTheSystemContext_…` (trois lecteurs, dont `AdminEstablishmentSearchReader`) : conséquence directe de l'extension de D3 décidée, la règle reste aussi stricte (liste exacte). `SystemRoleTests.Given_TheSystemRole_When_ReadingTheBaseColumnsItIsGranted_…` (intégration) : l'assertion « un seul établissement visible (le dossier en attente) » devient « deux non supprimés visibles, un supprimé masqué, un seul en attente », la politique `system_read_search` ouvrant la lecture des colonnes accordées à tous les établissements non supprimés. `suspensions.service.spec.ts` : le test « filtre la file par type et nom » est remplacé par les tests des nouvelles routes (la file n'est plus utilisée pour la recherche, comportement voulu par R4). `suspension-search.component.spec.ts` : deux tests utilisaient une saisie d'un caractère (`'x'`, `'a'`), désormais refusée localement ; ils utilisent `'xy'` et `'aw'`, assertions inchangées.

**Tests d'intégration écrits, non joués** (Docker sous WSL) : Staff `PlatformApiTests.Given_PlatformAdmin_When_SearchingProfessionals_…` (casse, « contient », prénom, nom, « prénom nom », e-mail, jokers `%` et `_`, tri, limite 20, 400 sans `q`, avec 1 caractère et avec 101, 403 pour le support et pour un professionnel, aucune entrée d'audit) ; Directory `DirectoryApiTests.Given_EstablishmentsOfTwoAdministrators_…` (test croisé : établissements de deux administrateurs, publié, brouillon, suspendu, supprimé masqué ; 400, 403, 401 ; réponse limitée à `id`, `kind`, `name`, `status`), `SystemRoleTests` (lecture de la vue sous le rôle système avec ses quatre colonnes ; lecteur réel ; refus `42501` de lire `AddressLine`, `RejectionReason`, de modifier, supprimer ou insérer dans `Establishments` ; le rôle applicatif sans contexte ne voit toujours aucun établissement).

**Validations** : `dotnet test` hors intégration : Staff 380, Directory 164, Gateway 59, `Healthy.Mobile.Core.Tests` 97, `Healthy.Mobile.ArchitectureTests` 21, tous verts ; `dotnet format --verify-no-changes` propre sur Staff, Directory, Gateway et Mobile ; Vitest `backoffice` 297 tests, branches 76,97 % (244/317) ; `npx ng lint` (4 projets), `npx ng build backoffice` et `check-hardcoded-colors.sh` verts.

### RCT-12-21 : noms des établissements dans la recherche du support (11/12/2026)

**Constat** (CT-12-025) : dans l'écran Support, le résultat d'une recherche par e-mail affichait le code technique de l'établissement de chaque appartenance. Plan : `planning/iteration-12-rct-12-21-noms-des-etablissements-support.md` (tâches 1 à 4).

**Cause** : `supportSearchProfessionals` (Staff) ne renvoie que `establishmentId` ; Staff ne connaît pas les noms, et le rôle `support` n'avait accès à aucune route de Directory qui les donne.

**Décisions** : S1 `GET /api/v1/support/establishments?ids=` (`supportGetEstablishments`, Directory, POL-193 donc `support` et `platform_admin`, `x-abac: none`) : 1 à 50 UUID séparés par des virgules (`style: form`, `explode: false`), réponse `EstablishmentSummary[]` pour les identifiants trouvés ; un identifiant inconnu ou supprimé est absent, sans `404`. S2 : `ids` absent, vide, invalide ou au-delà de 50 : `400` ; aucune entrée au journal d'audit (la consultation du compte l'est déjà par `supportSearchProfessionals`, RG-019 ; les noms d'établissements ne sont pas des données personnelles). S3 : route de la Gateway `support-establishments-v1` vers `directory-api`. S4 : un seul appel après la recherche, avec les identifiants distincts de toutes les appartenances (aucun appel sans appartenance) ; nom, type traduit et statut en badge (`statusSeverity`) dans la colonne Établissement, à côté du statut de l'appartenance.

**Aucun nouveau droit en base** : la lecture réutilise la vue `admin_establishment_search` et le lecteur `IAdminEstablishmentSearchReader` de RCT-12-20, qui reçoit la méthode `GetByIdsAsync` (pas de migration, pas de changement du DAT : la vue et ses colonnes sont inchangées).

**Choix consignés** : (1) `ids` est reçu en texte brut (`string`) et analysé par la requête (`SupportGetEstablishmentsQuery.ParseIds`), comme `q` en RCT-12-20 : les erreurs passent par le validateur (`400` problem+json) ; les doublons et la casse sont dédupliqués **avant** de compter la limite de 50 (60 fois le même UUID est accepté). (2) Un échec de S1 n'empêche pas l'affichage de la fiche : repli **silencieux** sur l'identifiant, sans notification (l'information principale du compte reste lisible ; un message d'erreur serait du bruit pour un complément d'affichage). (3) Type : libellés `support.kinds.*` (practice, clinic, medical_centre, hospital, maternity, repris du portail pro) ; un type ou un statut non traduit s'affiche en code brut. Statut de l'établissement : libellés existants `verifications.status.*`. (4) Le contrat porte `format: uuid` et `maxItems: 50` ; l'exclusion des doublons (« distincts ») est appliquée par le serveur et par le service Angular.

**Livré** : contrat (route `supportGetEstablishments`), clients Angular et .NET régénérés par les scripts (jamais modifiés à la main). Directory : `SupportGetEstablishmentsQuery` (+ validateur, handler), `IAdminEstablishmentSearchReader.GetByIdsAsync` (implémenté par `AdminEstablishmentSearchReader`, vue seule), `SupportEstablishmentsController` (`Policies.SupportAccounts`). Gateway : route `support-establishments-v1`. Back-office : `SupportService.getEstablishments`, `SupportSearchComponent` (`establishments`, `kindLabel`, `establishmentStatusLabel`), libellés `support.kinds.*` (fr, en), styles de la colonne.

**Écart au plan** : aucun sur le périmètre. Fichier de test d'intégration complété hors liste explicite : l'identité de test `TestIdentity.Support` ajoutée à `DirectoryApiHost.cs` (projet d'intégration de Directory, nécessaire au cas `support`).

**Tests ajoutés** : Directory `SupportGetEstablishmentsTests` (validateur : vide, espaces, virgule seule, UUID invalide, élément vide final, rognage, 50 acceptés et 51 refusés, doublons dédupliqués avant comptage, `null` ; handler : identifiants distincts transmis au lecteur, inconnus absents, liste vide sans erreur) ; Gateway `SupportRoutingTests` (deux vrais backends : `/api/v1/support/professionals` atteint Staff, `/api/v1/support/establishments` atteint Directory) et un cas de `PlatformRoutingTests` ; Vitest : `support.service.spec.ts` (appel unique avec identifiants distincts, aucun appel sans identifiant) et `support-search.component.spec.ts` (nom, type et statut affichés, un seul appel pour plusieurs appartenances et comptes, aucun appel sans appartenance ni sans compte, repli sur l'identifiant pour un absent et en cas d'échec sans notification, codes bruts non traduits). `ContractCoverageTests` et `FromServicesResolutionTests` de Directory verts. Rouges constatés avant le code : compilation des tests Directory (requête et handler absents), 2 échecs du routage Gateway (route absente : `/api/v1/support/establishments` allait à Staff), compilation des tests Vitest (`getEstablishments` absent) puis 2 échecs d'assertion de composant (appel sans compte, doublons). Aucun test existant retiré ni affaibli ni adapté.

**Tests d'intégration écrits, non joués** (Docker sous WSL) : Directory `DirectoryApiTests.Given_EstablishmentsOfTwoAdministrators_When_SupportReadsThemByIds_…` (test croisé : deux établissements, un inconnu, un supprimé masqué, doublon dédupliqué ; `support` et `platform_admin` obtiennent 200, `verifier` et administrateur d'établissement 403, anonyme 401 ; `ids` absent, vide, invalide ou au-delà de 50 : 400 ; réponse limitée à `id`, `kind`, `name`, `status`) et `SystemRoleTests.Given_TwoEstablishments_When_UsingTheRealReaderByIds_…` (lecteur réel sous le rôle système).

**Validations** : `dotnet test` hors intégration : Directory 177 (71 + 62 + 27 + 14 + 3), Gateway 62, `Healthy.Mobile.Core.Tests` 97, `Healthy.Mobile.ArchitectureTests` 21, tous verts ; `dotnet format --verify-no-changes` propre sur Directory, Gateway et Mobile ; Vitest `backoffice` 306 tests, branches 77,39 % (250/323) ; `npx ng lint`, `npx ng build backoffice` et `check-hardcoded-colors.sh` verts.

## Rejeu local de la CI (11/12/2026)

Premier passage de `scripts/ci-local/ci-local.sh` en échec, sans défaut du code de l'itération : `npm ci` bloqué (EBUSY) par le `ng serve` du portail pro, d'où tous les jobs web ; deux compilations .NET bloquées par un verrou de fichier (antivirus) ; pile de recette `hy-it12` encore démarrée sous WSL (ports occupés, 7 Go de mémoire), d'où l'échec du conteneur Keycloak de `./mvnw -B verify`, du `compose up` et des tests E2E, qui ont joint la pile de recette. Défaut du script corrigé : `rsync --exclude dist` excluait aussi `Healthy.DesignSystem/dist/`, versionné et copié par l'image du back-office (« /Healthy.DesignSystem/dist: not found ») ; seule `/Healthy.Web/dist` est désormais exclue (vérifié par un `rsync -n`). Rejeu à faire après l'arrêt du `ng serve` et de la pile `hy-it12`. Troisième passage : tout vert (E2E 28) sauf le job `keycloak`, en échec à presque chaque rejeu local alors que la CI GitHub est verte. Cause : le dossier `target/` du poste Windows (non versionné, daté du 07/12) contenait `META-INF/services/org.keycloak.protocol.ProtocolMapper` déclarant `PlatformRolesMapper`, classe retirée depuis ; `rsync` le copiait et `./mvnw -B verify` sans `clean` le conservait, d'où « Provider ci.healthy.keycloak.claims.PlatformRolesMapper not found » et un conteneur Keycloak sorti en code 1 (journal du conteneur capturé pour le diagnostic). Corrigé dans `ci-local-wsl.sh` : `target` exclu de la copie et `./mvnw -B clean verify`, comme une extraction propre de la CI ; rejoué sous WSL : `BUILD SUCCESS`, 24 tests d'intégration.

## Décision de sortie (11/12/2026)

Conditions de clôture du plan (« Décision de sortie ») :

1. **Critères 1 à 8 remplis** : volets automatiques verts (CI de la PR et CI locale complète, E2E 28 compris), volets écran joués en recette.
2. **Recette jouée et prononcée OK sans réserve** par l'utilisateur le 11/12/2026 : CT-12-001 à 025 OK ; anomalies RCT-12-01 à RCT-12-21 corrigées pendant la campagne et revérifiées sur la pile reconstruite.
3. **Revue de fin d'itération traitée** : REV-12-001 à 005, puis contre-revue (verdict Conforme, REV-12-006 et 007 corrigés).
4. **CI de la PR verte** le 11/12/2026 (constat de l'utilisateur) ; `scripts/ci-local/ci-local.sh` vert après deux correctifs du script (voir « Rejeu local de la CI »).

**Itération 12 close le 11/12/2026, recette OK sans réserve.**

- L'itération 14 (annuaire) peut s'appuyer sur les établissements publiés, les sites géolocalisés, les référentiels et les événements `staff.*` et `directory.*` ; l'itération 15 (agenda) sur les appartenances, les actes et `own-agenda` ; l'itération 16 sur les paramètres versionnés et les événements de suspension.
- Les critères reportés par D1 restent tracés dans la matrice : US-011 c1 et US-013 c1 (itération 14), US-014 (itérations 14, 16 et 17), US-019 c2 (itération 16) ; comptes patients du support (US-016) à l'itération 13.
- Reste à l'utilisateur : fusionner la PR dans `develop`.

## Limites restantes

- **Sites** : ni modification ni suppression dans le contrat. Un site incomplet enregistré avant RCT-12-10 reste listé (signalé « incomplet ») ; il faut ajouter un site complet. Routes `updateSite` et `deleteSite` à prévoir dans une itération ultérieure.
- **Levée automatique d'une suspension à `until`** : non faite ; `until` est informatif, la levée passe par `verify*`.
- **Jeton d'invitation** conservé dans `staff.member-invited` (risque accepté au point d'arrêt 1) ; consommé par Notification seule. Il n'est plus écrit dans les journaux de la Gateway (REV-12-001 : catégorie `Yarp.ReverseProxy.Forwarder` à `Warning`, test de capture) ni dans la clé Redis d'idempotence (chemin haché). Restent : le corps du message RabbitMQ et la table d'outbox de Staff (en clair, jusqu'à la purge de l'outbox) ; le chemin de l'URL reste visible de tout composant placé devant la Gateway (reverse proxy, journaux d'accès d'un équilibreur) : à traiter en production par la configuration de ces composants.
- **Rôle `manage-users`** du client `healthy-staff-admin` : large (permissions fines à l'itération 19) ; trois appels Keycloak par message de synchronisation.
- **Stockage** : clé de chiffrement statique de développement (OpenBao à l'itération 19) ; pas d'analyse antivirus des justificatifs (décision à l'itération 19).
- **Portail pro** : pas de carte (itération 14), horaires des sites en texte libre (`{ "text": … }`), pas d'écran de modification des rôles d'un membre (`updateMemberRoles`), non conteneurisé.
- **Back-office** : la recherche par nom des suspensions ne couvre que la file en attente (pas de route de liste des comptes vérifiés) ; un sujet vérifié se retrouve par son identifiant.
- **Critères reportés** (D1) : US-011 c1, US-013, US-014 (c1 et c2), US-019 c2 et US-016 pour les comptes patients, vérifiés aux itérations 13, 14, 16 et 17.
- **Journal d'audit** : pas d'écran (requête SQL documentée).
- **Un seul projet compose par poste** (conteneurs à nom fixe).
- **Test sensible au temps** : `Gateway_Timeout_WhenBackendSlow_Returns504` et `ConsumerRetryAndDlqTests…ClaimExpiry` ont échoué une fois à froid ou sous charge puis passé ; à surveiller.
- **Report de l'itération 11** : compilation iOS (CT-11-017), au plus tard à la recette de l'itération 13.

## Décision de sortie proposée

**Statut : recette prononcée OK par l'utilisateur le 11/12/2026, CI de la PR verte ; itération close (voir « Décision de sortie (11/12/2026) »).** Conditions de clôture (plan, « Décision de sortie ») : critères 1 à 8 remplis, recette jouée et prononcée par l'utilisateur, PR fusionnée avec la CI verte. Fait : revue de fin d'itération traitée (REV-12-001 à 007, deux tours) ; cas manuels du cahier joués (CT-12-001 à 017, 024, 025), anomalies RCT-12-01 à RCT-12-21 corrigées et revérifiées sur la pile reconstruite ; statuts du cahier, de la matrice, du plan et des deux README mis à jour. CI de la PR verte le 11/12/2026 (Task 13, Step 3) ; itération close le même jour. Reste à l'utilisateur : fusionner la PR dans `develop`.
