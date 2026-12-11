# Cahier de recette - Iteration 12 : Professionnels, établissements, vérification

Périmètre : comptes professionnels, profils et justificatifs, établissements, sites, membres et invitations, actes et tarifs, paramètres d'établissement, vérification et suspension en back-office, référentiels, support (comptes professionnels), journal d'audit des actions administratives ; services Directory et Compliance, extension de Staff, synchronisation des claims Keycloak, e-mails par Notification. Plan : [planning/iteration-12-professionnels-et-etablissements.md](../../../planning/iteration-12-professionnels-et-etablissements.md) ; note : [implementation-notes/iteration-12.md](../implementation-notes/iteration-12.md) ; matrice : [matrice-tracabilite.md](matrice-tracabilite.md).

Statut de la campagne : **en cours (10/12/2026)** : cas automatisés verts en local, cas manuels joués en partie par l'utilisateur (vérification d'un professionnel, établissement), les autres à jouer, CI de la PR à constater ; voir la synthèse.

## Principe

- Les cas **manuels** (volets navigateur : portail pro, back-office, Mailpit) sont joués par l'utilisateur ; les autres sont **automatisés** : leur résultat est constaté par la CI de la PR (jobs `backend`, `integration`, `web`, `keycloak`, `e2e`).
- Chaque cas cite l'exigence (critère du plan, décision `D<n>`, US, règle de gestion) et la tâche qui le livre.
- Statuts : À jouer, OK, KO, Non joué (avec justification).
- **Critères reportés** (D1) : US-011 c1 (fiche publique, itération 14), US-013 (visibilité dans l'annuaire, 14), US-014 c1 (résultats et créneaux, 14 et 16) et c2 (annulation et remboursement, 16 et 17), US-019 c2 (délai à la réservation, 16) : ici, seuls l'API et les événements sont vérifiés ; la matrice porte les renvois.
- Les e-mails sont **lus dans Mailpit** (interface `http://localhost:8025` en pile locale, API `GET /api/v1/messages`).
- **Aucun justificatif, téléphone ni donnée de santé** dans un événement, un journal ou un e-mail de test.

## Prérequis de l'environnement de recette

Voir [environnement-recette-locale.md](environnement-recette-locale.md) ; points propres à cette itération (valeurs réelles, Task 13). Les conteneurs de `docker-compose.yml` ont un **nom fixe** : un projet compose par poste ; un fichier d'override local (`container_name: !reset null`, hors dépôt) permet une seconde pile, voir [RUNBOOKS](../../RUNBOOKS.md).

1. **Docker, donc sous WSL**, depuis une copie du dépôt hors de `/mnt/c` sans sorties de build, avec un projet compose distinct pour ne toucher à aucun conteneur existant :

   ```bash
   rsync -a --delete --exclude bin --exclude obj --exclude node_modules --exclude /Healthy.Web/dist --exclude .angular --exclude coverage --exclude target /mnt/c/Cheick/healthy/ ~/hs-it12/
   cd ~/hs-it12 && docker compose -p hy-it12 -f docker-compose.yml -f docker-compose.full.yml up -d --build
   ```

   Arrêt : `docker compose -p hy-it12 -f docker-compose.yml -f docker-compose.full.yml down -v`.
2. **Services de la pile** (Task 4 à 6 et 10) : PostGIS, RabbitMQ, Redis, Keycloak (realm `professionals` avec inscription, `verifyEmail` et SMTP vers Mailpit), **MinIO** (seau privé `healthy-verification-documents`), **Mailpit**, `directory-api`, `compliance-api`, `staff-api`, `notification-api`, Gateway.
3. **Justificatifs de test** : fichiers PDF, JPEG et PNG de votre choix (aucun jeu n'est versionné), plus un fichier d'une autre nature renommé `.pdf` et un fichier de plus de 10 Mo pour les refus (CT-12-004).
4. **Utilisateurs de développement** (mots de passe de développement) : un professionnel inscrit par le formulaire d'inscription de Keycloak (les E2E le créent par le client `healthy-staff-admin`), une vérificatrice (`verifier`), un administrateur de plateforme (`platform_admin`), un agent de support (`support`) : voir `docker/keycloak/realm-professionals.json`.
5. **Ports et URL** : Gateway `http://localhost:5160`, portail pro et back-office (pas-à-pas de la Task 13), Mailpit `http://localhost:8025`, MinIO (URL publique configurée par `DocumentStore:PublicEndpoint`).

## Cas de test

| CT | Cas | Exigence | Tâche | Type | Test automatisé ou procédure | Statut |
| --- | --- | --- | --- | --- | --- | --- |
| CT-12-001 | Un professionnel s'inscrit (e-mail vérifié par Mailpit), crée son profil ; le jeton suivant porte `professional_id` | US-007, D7 | 4, 7, 8, 10, 11 | Auto (intégration Keycloak, E2E) + Manuel | Test d'inscription de `RealmClaimsIT`, test d'intégration de la synchronisation (Staff), parcours E2E 3.2 ; pas-à-pas « Inscription et profil » | Volet auto vert (09/12/2026, local), manuel à jouer |
| CT-12-002 | Soumission sans justificatif d'inscription à l'Ordre refusée en nommant la pièce manquante ; avec les trois pièces, statut `pending` | US-007 c1, RG-010 | 7, 11 | Auto (Domain, API) + Manuel | Tests Domain et API de Staff (`staff.missing_document`) ; pas-à-pas « Inscription et profil » | Volet auto vert (09/12/2026, local), manuel à jouer |
| CT-12-003 | Profil refusé : motif visible, correction puis nouvelle soumission | US-007 c2, RG-014 | 7, 11, 12 | Auto (API) + Manuel | Tests API de Staff (refus, nouvelle soumission) ; pas-à-pas « Vérification d'un professionnel » | OK (10/12/2026) : volet auto vert (09/12/2026, local), volet manuel joué par l'utilisateur |
| CT-12-004 | Justificatifs : PDF, JPEG, PNG de 10 Mo au plus acceptés ; autre type (signature) ou taille refusés ; dépôt pour un autre professionnel ou un établissement non administré : `404` | D4, D5 | 5 | Auto (API, intégration MinIO) | Tests API et d'intégration de Compliance (`compliance.unsupported_file_type`, `compliance.file_too_large`) | OK (09/12/2026, local) : API de Compliance (`compliance.unsupported_file_type`, `compliance.file_too_large`), intégration MinIO sous WSL (Compliance 13) |
| CT-12-005 | Création d'un établissement : le créateur en est `establishment_admin` (et `practitioner` pour un cabinet s'il est vérifié) ; le claim `establishments` le reflète après rafraîchissement | US-008 c1, RG-016, D7, D9 | 6, 7, 8, 10, 11 | Auto (intégration, E2E) + Manuel | Consommateur de `directory.establishment-created` (Staff), synchronisation Keycloak, parcours E2E 3.2 ; pas-à-pas « Établissement » | OK (10/12/2026) : volet auto vert (09/12/2026, local), volet manuel joué par l'utilisateur |
| CT-12-006 | Site sans position avec commune et point de repère accepté | US-008 c2, RG-012 | 6, 11 | Auto (API) + Manuel | Tests API de Directory (`addSite`) ; pas-à-pas « Établissement » | OK (10/12/2026) : volet auto vert (09/12/2026, local), volet manuel joué par l'utilisateur |
| CT-12-007 | Soumission d'un établissement sans autorisation déposée refusée en l'indiquant | US-009 c1, RG-012 | 6, 11 | Auto (API) + Manuel | Tests API de Directory (`directory.missing_authorisation`, `directory.missing_site`) ; pas-à-pas « Établissement » | OK (10/12/2026) : volet auto vert (09/12/2026, local), volet manuel joué par l'utilisateur |
| CT-12-008 | Établissement vérifié sans praticien vérifié : « vérifié, non publié » avec l'explication ; publié dès qu'un praticien vérifié est membre actif ; revient à « vérifié » s'il le perd | US-009 c2, US-013, RG-013, D10 | 6, 11 | Auto (Domain, intégration) + Manuel | Tests Domain (cycle de vie), intégration (projection `establishment_practitioners`) ; pas-à-pas « Établissement » | OK (10/12/2026) : volet auto vert (09/12/2026, local), volet manuel joué par l'utilisateur |
| CT-12-009 | `practitioner` refusé à un professionnel non vérifié (`secretary`, `reception` acceptés) ; retrait du dernier `establishment_admin` refusé (par `updateMemberRoles` et par `revokeMembership`) ; retrait d'un membre et annulation d'une invitation ; invitation de plus de 7 jours expirée | US-010, RG-011, RG-017 | 7 | Auto (Domain, API) | Tests Domain et API de Staff (`staff.practitioner_requires_verification`, `staff.last_establishment_admin`, `staff.invitation_expired`, `revokeMembership`) | OK (09/12/2026, local) : tests Domain et API de Staff (`staff.practitioner_requires_verification`, `staff.last_establishment_admin`, `staff.invitation_expired`) |
| CT-12-010 | Invitation reçue par e-mail, acceptée par le bon compte (un autre compte : `404`) ; l'établissement apparaît dans le sélecteur | US-010, D2, D8 | 7, 9, 10, 11 | Auto (API, E2E) + Manuel | Tests API de Staff (`getInvitation`, `acceptInvitation`), e-mail d'invitation (Notification), parcours E2E ; pas-à-pas « Invitation » | Volet auto vert (09/12/2026, local), manuel à jouer |
| CT-12-011 | Acte de 25 min à 15 000 XOF enregistré et listé ; 7 min refusées (multiple de 5), bornes 5 et 240 ; un praticien ne gère que ses actes, l'administrateur tous (portail : le praticien non administrateur ouvre « Actes » sans liste des membres et crée avec son propre `professional_id`, REV-12-002) | US-011 c2 (c1 : API), RG-018, D13 | 7, 11 | Auto (Domain, API) + Manuel | Tests Domain et API de Staff (`staff.act_duration_invalid`, `own-agenda`), specs Vitest de `ActsComponent` (mode praticien) et de `establishmentRoleGuard` ; pas-à-pas « Établissement » | OK (10/12/2026) : volet auto vert (09/12/2026, local), volet manuel joué par l'utilisateur |
| CT-12-012 | File de vérification : dossier en attente, justificatifs ouverts par lien valable 5 minutes (expiré ensuite), lecture journalisée | US-012 c1, D4, D14 | 5, 12 | Auto (intégration) + Manuel | Tests d'intégration de Compliance (lien, journal) ; pas-à-pas « Vérification d'un professionnel » | OK (10/12/2026) : volet auto vert (09/12/2026, local), volet manuel joué par l'utilisateur |
| CT-12-013 | Refus sans motif refusé ; validation : e-mail au professionnel (Mailpit) et badge « Profil vérifié » | US-012 c2, c3, D8 | 7, 9, 11, 12 | Auto (API, Notification) + Manuel | Tests API de Staff (`verification.reason_required`), tests de Notification ; pas-à-pas « Vérification d'un professionnel » | OK (10/12/2026) : volet auto vert (09/12/2026, local), volet manuel joué par l'utilisateur |
| CT-12-014 | Validation et refus motivé d'un établissement, e-mail aux administrateurs | US-013, RG-014 | 6, 9, 12 | Auto (API) + Manuel | Tests API de Directory, tests de Notification ; pas-à-pas « Vérification d'un établissement » | Volet auto vert (09/12/2026, local), manuel à jouer |
| CT-12-015 | Suspension d'un professionnel ou d'un établissement : statut `suspended`, retrait de la publication, événement avec `cancelUpcomingAppointments` ; levée | US-014 c1 (partiel, D1), RG-015, D10 | 6, 7, 12 | Auto (intégration, contrat d'événement) + Manuel | Tests d'intégration et de contrat des événements de suspension ; pas-à-pas « Suspension » | Volet auto vert (09/12/2026, local), manuel à jouer |
| CT-12-016 | Spécialité désactivée : absente de `listReferentials` actifs, conservée sur les profils qui la portent | US-015, D15 | 6, 7, 12 | Auto (API) + Manuel | Tests API de Directory et de Staff (projection) ; pas-à-pas « Référentiels » | Volet auto vert (09/12/2026, local), manuel à jouer |
| CT-12-017 | Paramètres : 100 h de délai d'annulation refusées (borne 72 h) ; une modification crée une version et publie l'événement avec les valeurs effectives | US-019 c1 (c2 : D11), RG-083 | 6, 11 | Auto (API, contrat d'événement) + Manuel | Tests API de Directory (`directory.setting_out_of_bounds`), contrat de `directory.establishment-settings-changed` ; pas-à-pas « Établissement » | OK (10/12/2026) : volet auto vert (09/12/2026, local), volet manuel joué par l'utilisateur |
| CT-12-018 | Matrice des politiques des nouvelles routes (rôle dans l'établissement actif, autre établissement, rôle de plateforme, anonyme) ; égalité `x-policy` | POL-110, 111, 140, 141, 190 à 192 | 5, 6, 7 | Auto (API, `ContractCoverageTests`) | `ContractCoverageTests` de Compliance, Directory, Staff ; tests de matrice des politiques | OK (09/12/2026, local) : `ContractCoverageTests` de Compliance, Directory, Staff |
| CT-12-019 | Isolation : tests croisés entre deux établissements sur `sites`, `establishment_settings`, `memberships`, `acts`, `establishment_practitioners` ; rôle système limité à la vue de la file | P4, D3 | 6, 7 | Auto (intégration, architecture) | Tests d'intégration croisés (Directory, Staff), test d'architecture du rôle système | OK (09/12/2026) : tests croisés d'intégration (WSL : Directory 38, Staff 44) et test d'architecture du rôle système |
| CT-12-020 | Journal d'audit : chaque validation, refus, suspension, levée et modification de référentiel y figure ; `UPDATE` et `DELETE` refusés au rôle applicatif | D14 | 5, 6, 7 | Auto (intégration) | Tests d'intégration de Compliance (consommation des événements d'audit, droits du rôle `healthy_app`) | OK (09/12/2026) : intégration de Compliance sous WSL (13), journal en ajout seul |
| CT-12-021 | Synchronisation Keycloak : appartenances actives vers l'attribut `establishments` ; `mfa_required` suit `establishment_admin` ; rejouée depuis la DLQ sans effet de bord | D7 | 8 | Auto (intégration Keycloak) | Tests d'intégration de Staff (conteneur Keycloak, realm `professionals`) | OK (09/12/2026) : intégration de Staff avec Keycloak sous WSL (44) et `./mvnw -B verify` (23) |
| CT-12-022 | Parcours 3.2 de bout en bout sur la pile complète : inscription, profil, justificatifs, vérification, établissement, site, acte, vérification, état `published` | Chapeau § 3.2 | 10 | Auto (E2E) | `Healthy.E2E` (parcours 3.2) | OK (09/12/2026) : `PlatformJourneyE2ETests` sur la pile complète sous WSL (E2E 28) |
| CT-12-023 | Contrats d'événements : chaque événement publié ici est conforme à sa fiche (champs, classification, aucune donnée hors règle 6.3) | Catalogue § 4 (« Plateforme (itération 12) ») et § 6 | 5, 6, 7 | Auto (tests de contrat) | `PlatformEventContractTests` (Shared.ArchitectureTests : 19 événements, propriétés exactes et classification) ; routing keys vérifiées par les tests d'application de Staff (`PlatformFakes.Events`), Directory (`EstablishmentCommandTests`, `SiteSettingsAndReferentialCommandTests`) et Compliance (`VerificationDocumentAddedEventHandlerTests`) | OK (09/12/2026, local) : `PlatformEventContractTests` (Shared.ArchitectureTests) et routing keys vérifiées par service (voir colonne Test) |
| CT-12-024 | Écrans : portail pro et back-office lisibles et utilisables (états vides, erreurs traduites, `fr` et `en`) | Spécifications § 5 | 11, 12 | Manuel | Pas-à-pas ci-dessous | À jouer |
| CT-12-025 | Support : recherche d'un professionnel par e-mail (identité, statut, établissements, aucun justificatif) ; aucun résultat ; consultation au journal d'audit ; refusée sans `support` ni `platform_admin` | US-016 (comptes professionnels, D1), RG-019, POL-193 | 7, 12 | Auto (API, intégration) + Manuel | Tests API de Staff (`supportSearchProfessionals`), intégration (journal d'audit) ; pas-à-pas « Support » | Volet auto vert (09/12/2026, local), manuel à jouer |

## Pas-à-pas des cas manuels

**Pile et applications** (valeurs réelles, Task 13) :

1. Pile complète sous WSL (voir « Prérequis », point 1) : Gateway `http://localhost:5160/health` répond 200 ; Keycloak `http://localhost:8080` ; Mailpit `http://localhost:8025` ; console MinIO `http://localhost:9001` (identifiants de `.env.example`).
2. **Back-office** : `http://localhost:4300` (conteneur). **Portail pro** : non conteneurisé ; depuis `Healthy.Web`, `npx ng serve pro-portal` puis `http://localhost:4202` (port déclaré dans `angular.json` et dans les URI de redirection du client `healthy-pro-web`). Les deux applications visent la Gateway `http://localhost:5160`.
3. **Comptes de développement** (realm `professionals`, `docker/keycloak/realm-professionals.json`) : vérificatrice `platform-verifier`, administrateur de plateforme `platform-admin`, agent de support `platform-support` (mot de passe `pro-dev-password`, TOTP exigé pour les deux premiers : à la première connexion, scanner le QR code avec une application d'authentification sur téléphone (FreeOTP, Google Authenticator, Microsoft Authenticator) ; aux connexions suivantes, saisir le code à 6 chiffres qu'elle affiche ; application perdue : voir [RUNBOOKS](../../RUNBOOKS.md), « Code à usage unique (TOTP) ») ; le professionnel de la recette s'**inscrit** lui-même (lien « Inscription » de Keycloak, e-mail de vérification lu dans Mailpit).
4. Pièces à déposer : un PDF, un JPEG et un PNG de moins de 10 Mo, un fichier d'une autre nature renommé `.pdf`, un fichier de plus de 10 Mo (aucun jeu de fichiers n'est versionné ; les tests automatisés fabriquent leurs octets).

Les libellés ci-dessous sont ceux des écrans (français ; bascule `en` par le sélecteur de langue du bandeau).

### Inscription et profil (CT-12-001, 002, 004)
1. Ouvrir le portail pro, se connecter : sur l'écran Keycloak choisir l'inscription, saisir e-mail, nom, prénom et mot de passe. Ouvrir Mailpit, cliquer le lien de vérification de l'adresse, se reconnecter.
2. Menu **Mon profil** (« Mon profil professionnel ») : choisir profession et spécialités, saisir le numéro d'Ordre, **Enregistrer** (« Profil enregistré. »). Statut « Brouillon ».
3. **Soumettre pour vérification** sans pièce : un message nomme la pièce manquante. Dans « Justificatifs », tenter le fichier renommé `.pdf` et le fichier de plus de 10 Mo : refus avant envoi (type et taille). Déposer diplôme, pièce d'Ordre et pièce d'identité, puis soumettre : statut « Vérification en cours ».
4. Attendu : après l'enregistrement, le jeton suivant porte `professional_id` (le portail rafraîchit tout seul ; au-delà de 30 s un message « création en cours » s'affiche).

### Vérification d'un professionnel (CT-12-003, 012, 013)
1. Dans le back-office, se connecter en `platform-verifier`. Menu **Vérifications** : le professionnel figure dans la file (plus ancienne soumission d'abord) ; **Ouvrir le dossier**.
2. **Ouvrir (lien valable 5 minutes)** sur un justificatif : le fichier s'ouvre dans un nouvel onglet ; recopier le lien et le rouvrir après plus de 5 minutes : refus. Vérifier la ligne de lecture dans le journal d'audit (requête SQL de [RUNBOOKS](../../RUNBOOKS.md), action `read-document`).
3. **Refuser** sans motif : bouton bloqué (« Un motif est obligatoire pour refuser un dossier. »). Saisir un motif puis refuser : « Dossier refusé ».
4. Côté portail pro (rechargement) : bandeau « Votre profil a été refusé » avec le motif ; corriger, **Soumettre pour vérification** à nouveau. E-mail du refus visible dans Mailpit.
5. Retour back-office : **Valider** (« Dossier validé »). Mailpit : e-mail « profil vérifié ». Portail pro : statut « Vérifié » et badge « Profil vérifié ».

### Établissement (CT-12-005 à 008, 011, 017)
1. Menu **Mon établissement** : « Créer l'établissement » (un cabinet) ; l'utilisateur en devient administrateur ; le sélecteur d'établissement du bandeau affiche son **nom** après le rafraîchissement du jeton.
2. **Sites** : le formulaire n'apparaît qu'après **Ajouter un site** (**Annuler** le referme). Sans adresse ni point de repère, ou sans horaires : refusé localement (« Renseignez une adresse ou un point de repère. », horaires obligatoires). Avec commune, point de repère et horaires, position vide : accepté ; le formulaire se referme et le site apparaît en carte, nom et valeurs en gras (commune, point de repère, horaires). Essayer aussi « Utiliser ma position » ou latitude et longitude. Un site enregistré incomplet (avant RCT-12-10) porte la mention « Site incomplet ».
3. **Soumettre pour vérification** sans l'**Autorisation d'exercer** : refus nommant la pièce (et `directory.missing_site` sans site complet) ; déposer l'autorisation (pour un cabinet aussi : « Autorisation déposée. », RCT-12-08) puis soumettre : « Vérification en cours ».
4. Menu **Actes et tarifs** (aussi pour un `practitioner` non administrateur, qui n'y voit que le lien « Actes » et crée ses propres actes sans choisir de praticien) : créer un acte de 25 min à 15 000 XOF (accepté), 7 min (refusé : multiple de 5). Menu **Paramètres de l'établissement** : délai d'annulation de 100 h refusé (borne 72 h), 48 h accepté (« Paramètres enregistrés : une nouvelle version est en vigueur. »).
5. Back-office : valider l'établissement. Portail pro : statut « Vérifié » avec l'explication « vérifié, non publié » si aucun praticien vérifié n'est membre ; le créateur étant vérifié et `practitioner` du cabinet, constater « Publié ». E-mail « établissement vérifié » dans Mailpit.

### Invitation (CT-12-009, 010)
1. **Membres et invitations** : inviter un second professionnel par son e-mail (rôle `secretary`) ; essayer `practitioner` pour un professionnel non vérifié (refusé) ; essayer de retirer le rôle du seul administrateur (refusé).
2. Mailpit : ouvrir l'e-mail d'invitation, suivre le lien `http://localhost:4202/invitation/<jeton>`.
3. Se connecter avec un **autre** compte que le destinataire : refus (`404`). Se connecter avec le bon compte : **Accepter l'invitation** ; l'établissement apparaît dans le sélecteur après le rafraîchissement du jeton.

### Vérification d'un établissement (CT-12-014)
Back-office, **Vérifications** : refuser un établissement soumis avec un motif (e-mail aux administrateurs dans Mailpit, bandeau « Votre établissement a été refusé » côté portail), le corriger et le soumettre à nouveau, puis le valider.

### Suspension (CT-12-015)
Back-office en `platform-admin`, menu **Suspensions** : rechercher un professionnel puis un établissement (identifiant ou nom ; « Aucun résultat » pour un inconnu), **Suspendre** avec un motif (sans motif : refusé), avec puis sans l'option d'annulation des rendez-vous à venir ; le statut passe à « Suspendu », la publication est retirée ; **Lever la suspension** (« Suspension levée »).

### Référentiels (CT-12-016)
Menu **Référentiels** : choisir « spécialités », désactiver une spécialité ; elle n'est plus proposée dans le profil d'un nouveau professionnel mais reste affichée sur le profil de celui qui la porte. Réactiver.

### Support (CT-12-025)
En `platform-support` (ou `platform-admin`), menu **Support** : rechercher par e-mail un professionnel existant (identité, statut, établissements et rôles, aucun justificatif ni motif de refus) puis une adresse inconnue (« Aucun résultat ») ; contrôler la ligne `support-view` du journal d'audit (requête SQL de [RUNBOOKS](../../RUNBOOKS.md)). Sans rôle `support` : le menu est absent et l'accès direct est refusé.

### Écrans (CT-12-024) et menus par rôle
Parcourir chaque écran en `fr` puis `en` : états vides, erreurs traduites (essayer un doublon ou un fichier refusé), aucune couleur incohérente avec la charte. Vérifier que chaque menu du back-office disparaît sans son rôle (`verifier` : Vérifications ; `platform_admin` : Suspensions et Référentiels ; `support` : Support).

## Synthèse de la campagne

Au 10/12/2026 : **recette en cours** (préparée le 09/12/2026, Task 13).

| Volet | Constat |
| --- | --- |
| Cas automatisés (CT-12-004, 018 à 023 et volets automatiques des autres) | Verts en local : tests hors intégration des solutions touchées, intégration sous WSL aux points d'arrêt 2 et 3 (Shared 76, Directory 38, Compliance 13, Staff 44, Notification 42, Keycloak 23 tests d'intégration), E2E 28 verts sur la pile complète (parcours 3.2 compris), Vitest `pro-portal` 115, `shared` 202, `backoffice` 264, `Healthy.Mobile.Core.Tests` 97. **Résultat de la CI de la PR : à constater** après le push. |
| Cas manuels (volets navigateur, Mailpit, MinIO) | Joués OK le 10/12/2026 par l'utilisateur : « Vérification d'un professionnel » (CT-12-003, 012, 013) et « Établissement » (CT-12-005 à 008, 011, 017). **Encore à jouer** : les autres pas-à-pas ci-dessus. Anomalies RCT-12-07 à 10 corrigées (voir « Anomalies »), à revérifier après reconstruction des images ; CT-12-006 et 007, prononcés OK, sont à rejouer avec le nouveau formulaire de site. |
| Décision | Proposée dans la note de réalisation (« Décision de sortie proposée ») ; aucune clôture avant la recette et la CI verte. |


## Anomalies

Les anomalies constatées pendant la campagne et leur correction sont tracées dans la note de réalisation, section « Retours de recette » (RCT-12-01 à RCT-12-13). RCT-12-07 : au-delà de 5 minutes (durée du jeton d'accès), un appel d'API échouait avec « Vous n’êtes pas connecté ou votre session a expiré » alors que la session restait ouverte. Le jeton est désormais renouvelé avant chaque appel ; à revérifier en laissant un écran ouvert plus de 5 minutes avant une action.

À revérifier après reconstruction des images (Directory, portail pro) :

- RCT-12-08 : pour un cabinet, le dépôt de l'autorisation répondait « Élément introuvable » (type de pièce de professionnel envoyé) ; il est désormais accepté.
- RCT-12-09 : sites enregistrés affichés en carte, en gras, avec toutes les informations saisies ; formulaire d'ajout derrière « Ajouter un site ».
- RCT-12-10 : soumission refusée faute de site complet, alors que l'écran n'exigeait que le nom et la commune ; le formulaire exige désormais adresse ou point de repère et horaires, et un site incomplet est signalé. Les sites incomplets déjà enregistrés ne peuvent être ni modifiés ni supprimés (aucune route) : ajouter un site complet. Après mise à jour, reconstruire l'image `directory-api` : une image antérieure ne renvoie pas `complete` et fait afficher la mention à tort (constaté le 11/12/2026).
- RCT-12-11 : à la reconnexion au back-office, la page demandait « Code à usage unique » sans dire d'où vient ce code ; le libellé nomme désormais l'application d'authentification (appliqué à la pile de recette par l'API d'administration, voir RUNBOOKS).
- RCT-12-12 : le portail pro n'avait pas de fil d'Ariane ; il en affiche un sous l'en-tête (accueil, « Mon établissement », puis la sous-page), masqué sur l'accueil. À vérifier sur Mon profil, Mon établissement, Membres, Actes, Paramètres, en français et en anglais.
- RCT-12-13 : les rôles d'un membre s'affichaient en code (« establishment_admin, practitioner ») ; ils sont traduits dans « Membres et invitations », le sélecteur d'établissement et la recherche du support du back-office (rôles et statut).
