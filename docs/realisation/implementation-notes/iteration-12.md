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
