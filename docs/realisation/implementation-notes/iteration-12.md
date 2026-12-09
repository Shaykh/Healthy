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
5. **Taille de requête** : limite de corps de 32 Mo (413 au-delà) ; au-delà de 10 Mo et jusqu'à 32 Mo, le fichier est refusé par `compliance.file_too_large`.
6. **`AllServicePrefixes`** de Shared (préfixes de services) non étendu à Compliance ni Directory : hors périmètre de cette tâche.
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
- **Paramètres versionnés (D11)** : chaque `PUT` crée une version (valeurs absentes conservées) ; défauts 60 jours, 2 h, 24 h, paiement sur place oui, acompte 0 %, rappels `P1D` et `PT2H` ; bornes 7 à 180, 0 à 72, 0 à 72, 0 à 100 ; hors bornes : `directory.setting_out_of_bounds`.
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
10. **`ServiceAssemblies.AllServicePrefixes`** de Shared non étendu à Directory (hors périmètre).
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
