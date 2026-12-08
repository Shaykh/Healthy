# Cahier de recette - Iteration 12 : Professionnels, établissements, vérification

Périmètre : comptes professionnels, profils et justificatifs, établissements, sites, membres et invitations, actes et tarifs, paramètres d'établissement, vérification et suspension en back-office, référentiels, support (comptes professionnels), journal d'audit des actions administratives ; services Directory et Compliance, extension de Staff, synchronisation des claims Keycloak, e-mails par Notification. Plan : [planning/iteration-12-professionnels-et-etablissements.md](../../../planning/iteration-12-professionnels-et-etablissements.md) ; note : [implementation-notes/iteration-12.md](../implementation-notes/iteration-12.md) ; matrice : [matrice-tracabilite.md](matrice-tracabilite.md).

Statut de la campagne : **cahier rédigé (Task 2), à jouer** : les statuts sont posés à la Task 13 (campagne) et à la clôture.

## Principe

- Les cas **manuels** (volets navigateur : portail pro, back-office, Mailpit) sont joués par l'utilisateur ; les autres sont **automatisés** : leur résultat est constaté par la CI de la PR (jobs `backend`, `integration`, `web`, `keycloak`, `e2e`).
- Chaque cas cite l'exigence (critère du plan, décision `D<n>`, US, règle de gestion) et la tâche qui le livre.
- Statuts : À jouer, OK, KO, Non joué (avec justification).
- **Critères reportés** (D1) : US-011 c1 (fiche publique, itération 14), US-013 (visibilité dans l'annuaire, 14), US-014 c1 (résultats et créneaux, 14 et 16) et c2 (annulation et remboursement, 16 et 17), US-019 c2 (délai à la réservation, 16) : ici, seuls l'API et les événements sont vérifiés ; la matrice porte les renvois.
- Les e-mails sont **lus dans Mailpit** (interface `http://localhost:8025` en pile locale, API `GET /api/v1/messages`).
- **Aucun justificatif, téléphone ni donnée de santé** dans un événement, un journal ou un e-mail de test.

## Prérequis de l'environnement de recette

Voir [environnement-recette-locale.md](environnement-recette-locale.md) ; points propres à cette itération (précisés à la Task 13 avec les valeurs réelles).

1. **Docker, donc sous WSL**, depuis une copie du dépôt hors de `/mnt/c` sans sorties de build, avec un projet compose distinct pour ne toucher à aucun conteneur existant :

   ```bash
   rsync -a --delete --exclude bin --exclude obj --exclude node_modules --exclude /Healthy.Web/dist --exclude .angular --exclude coverage --exclude target /mnt/c/Cheick/healthy/ ~/hs-it12/
   cd ~/hs-it12 && docker compose -p hy-it12 -f docker-compose.yml -f docker-compose.full.yml up -d --build
   ```

   Arrêt : `docker compose -p hy-it12 -f docker-compose.yml -f docker-compose.full.yml down -v`.
2. **Services de la pile** (Task 4 à 6 et 10) : PostGIS, RabbitMQ, Redis, Keycloak (realm `professionals` avec inscription, `verifyEmail` et SMTP vers Mailpit), **MinIO** (seau privé `healthy-verification-documents`), **Mailpit**, `directory-api`, `compliance-api`, `staff-api`, `notification-api`, Gateway.
3. **Justificatifs de test** : fichiers PDF, JPEG et PNG fournis dans `Healthy.E2E/TestData/` (Task 10), plus un fichier d'une autre nature renommé `.pdf` et un fichier de plus de 10 Mo pour les refus (CT-12-004).
4. **Utilisateurs de développement** (mots de passe de développement) : un professionnel inscrit par l'API de Keycloak (client `healthy-e2e`), une vérificatrice (`verifier`), un administrateur de plateforme (`platform_admin`), un agent de support (`support`) : voir `docker/keycloak/realm-professionals.json`.
5. **Ports et URL** : Gateway `http://localhost:5160`, portail pro et back-office (pas-à-pas de la Task 13), Mailpit `http://localhost:8025`, MinIO (URL publique configurée par `DocumentStore:PublicEndpoint`).

## Cas de test

| CT | Cas | Exigence | Tâche | Type | Test automatisé ou procédure | Statut |
| --- | --- | --- | --- | --- | --- | --- |
| CT-12-001 | Un professionnel s'inscrit (e-mail vérifié par Mailpit), crée son profil ; le jeton suivant porte `professional_id` | US-007, D7 | 4, 7, 8, 10, 11 | Auto (intégration Keycloak, E2E) + Manuel | Test d'inscription de `RealmClaimsIT`, test d'intégration de la synchronisation (Staff), parcours E2E 3.2 ; pas-à-pas « Inscription et profil » | À jouer |
| CT-12-002 | Soumission sans justificatif d'inscription à l'Ordre refusée en nommant la pièce manquante ; avec les trois pièces, statut `pending` | US-007 c1, RG-010 | 7, 11 | Auto (Domain, API) + Manuel | Tests Domain et API de Staff (`staff.missing_document`) ; pas-à-pas « Inscription et profil » | À jouer |
| CT-12-003 | Profil refusé : motif visible, correction puis nouvelle soumission | US-007 c2, RG-014 | 7, 11, 12 | Auto (API) + Manuel | Tests API de Staff (refus, nouvelle soumission) ; pas-à-pas « Vérification d'un professionnel » | À jouer |
| CT-12-004 | Justificatifs : PDF, JPEG, PNG de 10 Mo au plus acceptés ; autre type (signature) ou taille refusés ; dépôt pour un autre professionnel ou un établissement non administré : `404` | D4, D5 | 5 | Auto (API, intégration MinIO) | Tests API et d'intégration de Compliance (`compliance.unsupported_file_type`, `compliance.file_too_large`) | À jouer |
| CT-12-005 | Création d'un établissement : le créateur en est `establishment_admin` (et `practitioner` pour un cabinet s'il est vérifié) ; le claim `establishments` le reflète après rafraîchissement | US-008 c1, RG-016, D7, D9 | 6, 7, 8, 10, 11 | Auto (intégration, E2E) + Manuel | Consommateur de `directory.establishment-created` (Staff), synchronisation Keycloak, parcours E2E 3.2 ; pas-à-pas « Établissement » | À jouer |
| CT-12-006 | Site sans position avec commune et point de repère accepté | US-008 c2, RG-012 | 6, 11 | Auto (API) + Manuel | Tests API de Directory (`addSite`) ; pas-à-pas « Établissement » | À jouer |
| CT-12-007 | Soumission d'un établissement sans autorisation déposée refusée en l'indiquant | US-009 c1, RG-012 | 6, 11 | Auto (API) + Manuel | Tests API de Directory (`directory.missing_authorisation`, `directory.missing_site`) ; pas-à-pas « Établissement » | À jouer |
| CT-12-008 | Établissement vérifié sans praticien vérifié : « vérifié, non publié » avec l'explication ; publié dès qu'un praticien vérifié est membre actif ; revient à « vérifié » s'il le perd | US-009 c2, US-013, RG-013, D10 | 6, 11 | Auto (Domain, intégration) + Manuel | Tests Domain (cycle de vie), intégration (projection `establishment_practitioners`) ; pas-à-pas « Établissement » | À jouer |
| CT-12-009 | `practitioner` refusé à un professionnel non vérifié (`secretary`, `reception` acceptés) ; retrait du dernier `establishment_admin` refusé (par `updateMemberRoles` et par `revokeMembership`) ; retrait d'un membre et annulation d'une invitation ; invitation de plus de 7 jours expirée | US-010, RG-011, RG-017 | 7 | Auto (Domain, API) | Tests Domain et API de Staff (`staff.practitioner_requires_verification`, `staff.last_establishment_admin`, `staff.invitation_expired`, `revokeMembership`) | À jouer |
| CT-12-010 | Invitation reçue par e-mail, acceptée par le bon compte (un autre compte : `404`) ; l'établissement apparaît dans le sélecteur | US-010, D2, D8 | 7, 9, 10, 11 | Auto (API, E2E) + Manuel | Tests API de Staff (`getInvitation`, `acceptInvitation`), e-mail d'invitation (Notification), parcours E2E ; pas-à-pas « Invitation » | À jouer |
| CT-12-011 | Acte de 25 min à 15 000 XOF enregistré et listé ; 7 min refusées (multiple de 5), bornes 5 et 240 ; un praticien ne gère que ses actes, l'administrateur tous | US-011 c2 (c1 : API), RG-018, D13 | 7, 11 | Auto (Domain, API) + Manuel | Tests Domain et API de Staff (`staff.act_duration_invalid`, `own-agenda`) ; pas-à-pas « Établissement » | À jouer |
| CT-12-012 | File de vérification : dossier en attente, justificatifs ouverts par lien valable 5 minutes (expiré ensuite), lecture journalisée | US-012 c1, D4, D14 | 5, 12 | Auto (intégration) + Manuel | Tests d'intégration de Compliance (lien, journal) ; pas-à-pas « Vérification d'un professionnel » | À jouer |
| CT-12-013 | Refus sans motif refusé ; validation : e-mail au professionnel (Mailpit) et badge « Profil vérifié » | US-012 c2, c3, D8 | 7, 9, 11, 12 | Auto (API, Notification) + Manuel | Tests API de Staff (`verification.reason_required`), tests de Notification ; pas-à-pas « Vérification d'un professionnel » | À jouer |
| CT-12-014 | Validation et refus motivé d'un établissement, e-mail aux administrateurs | US-013, RG-014 | 6, 9, 12 | Auto (API) + Manuel | Tests API de Directory, tests de Notification ; pas-à-pas « Vérification d'un établissement » | À jouer |
| CT-12-015 | Suspension d'un professionnel ou d'un établissement : statut `suspended`, retrait de la publication, événement avec `cancelUpcomingAppointments` ; levée | US-014 c1 (partiel, D1), RG-015, D10 | 6, 7, 12 | Auto (intégration, contrat d'événement) + Manuel | Tests d'intégration et de contrat des événements de suspension ; pas-à-pas « Suspension » | À jouer |
| CT-12-016 | Spécialité désactivée : absente de `listReferentials` actifs, conservée sur les profils qui la portent | US-015, D15 | 6, 7, 12 | Auto (API) + Manuel | Tests API de Directory et de Staff (projection) ; pas-à-pas « Référentiels » | À jouer |
| CT-12-017 | Paramètres : 100 h de délai d'annulation refusées (borne 72 h) ; une modification crée une version et publie l'événement avec les valeurs effectives | US-019 c1 (c2 : D11), RG-083 | 6, 11 | Auto (API, contrat d'événement) + Manuel | Tests API de Directory (`directory.setting_out_of_bounds`), contrat de `directory.establishment-settings-changed` ; pas-à-pas « Établissement » | À jouer |
| CT-12-018 | Matrice des politiques des nouvelles routes (rôle dans l'établissement actif, autre établissement, rôle de plateforme, anonyme) ; égalité `x-policy` | POL-110, 111, 140, 141, 190 à 192 | 5, 6, 7 | Auto (API, `ContractCoverageTests`) | `ContractCoverageTests` de Compliance, Directory, Staff ; tests de matrice des politiques | À jouer |
| CT-12-019 | Isolation : tests croisés entre deux établissements sur `sites`, `establishment_settings`, `memberships`, `acts`, `establishment_practitioners` ; rôle système limité à la vue de la file | P4, D3 | 6, 7 | Auto (intégration, architecture) | Tests d'intégration croisés (Directory, Staff), test d'architecture du rôle système | À jouer |
| CT-12-020 | Journal d'audit : chaque validation, refus, suspension, levée et modification de référentiel y figure ; `UPDATE` et `DELETE` refusés au rôle applicatif | D14 | 5, 6, 7 | Auto (intégration) | Tests d'intégration de Compliance (consommation des événements d'audit, droits du rôle `healthy_app`) | À jouer |
| CT-12-021 | Synchronisation Keycloak : appartenances actives vers l'attribut `establishments` ; `mfa_required` suit `establishment_admin` ; rejouée depuis la DLQ sans effet de bord | D7 | 8 | Auto (intégration Keycloak) | Tests d'intégration de Staff (conteneur Keycloak, realm `professionals`) | À jouer |
| CT-12-022 | Parcours 3.2 de bout en bout sur la pile complète : inscription, profil, justificatifs, vérification, établissement, site, acte, vérification, état `published` | Chapeau § 3.2 | 10 | Auto (E2E) | `Healthy.E2E` (parcours 3.2) | À jouer |
| CT-12-023 | Contrats d'événements : chaque événement publié ici est conforme à sa fiche (champs, classification, aucune donnée hors règle 6.3) | Catalogue § 4 (« Plateforme (itération 12) ») et § 6 | 5, 6, 7 | Auto (tests de contrat) | Tests de contrat des événements de Staff, Directory, Compliance | À jouer |
| CT-12-024 | Écrans : portail pro et back-office lisibles et utilisables (états vides, erreurs traduites, `fr` et `en`) | Spécifications § 5 | 11, 12 | Manuel | Pas-à-pas ci-dessous | À jouer |
| CT-12-025 | Support : recherche d'un professionnel par e-mail (identité, statut, établissements, aucun justificatif) ; aucun résultat ; consultation au journal d'audit ; refusée sans `support` ni `platform_admin` | US-016 (comptes professionnels, D1), RG-019, POL-193 | 7, 12 | Auto (API, intégration) + Manuel | Tests API de Staff (`supportSearchProfessionals`), intégration (journal d'audit) ; pas-à-pas « Support » | À jouer |

## Pas-à-pas des cas manuels (ébauche, à compléter à la Task 13)

Les écrans, les URL et les identifiants de test sont figés par les Tasks 11 à 13 ; chaque pas-à-pas ci-dessous est complété avec les libellés réels et les captures utiles.

- **Inscription et profil** (CT-12-001, 002) : s'inscrire dans le portail pro ; lire l'e-mail de vérification dans Mailpit ; renseigner profession, spécialités, numéro d'Ordre ; tenter la soumission sans pièce d'Ordre (message nommant la pièce) ; déposer diplôme, pièce d'Ordre et pièce d'identité ; soumettre ; constater le statut « en attente ».
- **Vérification d'un professionnel** (CT-12-003, 012, 013) : en vérificatrice, ouvrir la file, ouvrir le dossier, ouvrir un justificatif (lien de 5 minutes, refusé au-delà) ; refuser sans motif (bloqué), refuser avec motif ; côté professionnel, lire le motif, corriger, soumettre à nouveau ; valider ; lire l'e-mail dans Mailpit ; constater le badge « Profil vérifié ».
- **Établissement** (CT-12-005 à 008, 011, 017) : créer un établissement, constater le rôle `establishment_admin` après rafraîchissement du jeton ; ajouter un site avec commune et point de repère seulement ; soumettre sans autorisation (refus) puis après dépôt ; créer un acte de 25 min à 15 000 XOF, refuser 7 min ; régler les paramètres (100 h refusées) ; constater « vérifié, non publié » puis « publié ».
- **Invitation** (CT-12-010) : inviter un second professionnel ; lire l'e-mail dans Mailpit ; ouvrir le lien avec un autre compte (refus), puis avec le bon compte ; constater l'établissement dans le sélecteur.
- **Vérification d'un établissement** (CT-12-014) : valider et refuser avec motif ; e-mail aux administrateurs.
- **Suspension** (CT-12-015) : suspendre avec et sans l'option d'annulation, lever la suspension.
- **Référentiels** (CT-12-016) : désactiver une spécialité ; vérifier la liste active et un profil qui la porte.
- **Support** (CT-12-025) : rechercher par e-mail un compte existant et un inconnu ; constater l'absence de justificatif ; contrôler la ligne du journal d'audit (requête SQL de `docs/RUNBOOKS.md`).

## Synthèse de la campagne

À renseigner à la Task 13 (Step 2).

## Anomalies

Aucune à ce stade.
