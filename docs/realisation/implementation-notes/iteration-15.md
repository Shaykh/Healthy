# Iteration 15 - Notes de realisation

Agenda et disponibilités : plages récurrentes par site et par acte, blocages, créneaux libres calculés à la demande (sans réservation), agenda du portail pro et de l'application Seneya Pro (lecture), publication de la prochaine disponibilité vers l'annuaire. Services Appointment (modèle de la plateforme pour l'agenda) et Directory (un événement), Gateway ; portail pro, web patient, applications Patient et Pro. Plan : [planning/iteration-15-agenda-et-disponibilites.md](../../../planning/iteration-15-agenda-et-disponibilites.md) ; cahier de recette : [recette/iteration-15.md](../recette/iteration-15.md) ; matrice : [recette/matrice-tracabilite.md](../recette/matrice-tracabilite.md).

## Portée

Livrer US-039 (disponibilités), US-040 (blocages), US-041 (agenda, portail pro et Seneya Pro) et US-030 (créneaux visibles par la patiente, sans réservation) ; publier la prochaine disponibilité vers l'annuaire et vérifier de bout en bout les critères reportés de l'itération 14 (US-020 c2, US-022 c2, US-023 c1). Exclus : réservation, annulation, déplacement, liste d'attente, SMS et rappels (itération 16, y compris US-039 c2 volet « le secrétariat peut y réserver »), accueil et file d'attente (itération 18), refonte de l'ancien agrégat `Appointment` et retrait de ses routes (itération 16), gestion des plages et blocages dans Seneya Pro, périodes de remplacement (phase 2), agendas externes (phase 2), jours fériés automatiques.

## Decisions initiales

**Référence de base** : branche `iteration/15_agenda`, **déjà créée** avant l'implémentation à partir de `develop` ; le plan de l'itération y est commité en `3dcdc0878ad8cfa86dec72adcaba6c017eff2abf` (`docs(planning): write the iteration 15 plan (agenda and availability)`, `git rev-parse HEAD` au démarrage de la Task 1). **La référence de base du diff à relire est `3dcdc08`** (`git diff 3dcdc08`).

Décisions du plan (voir « Choix de cadrage » du plan, reprises telles quelles ; points ouverts tranchés par l'utilisateur le 21/12/2026) :

| ID | Décision (résumé) | Statut |
| --- | --- | --- |
| D1 | Ancien modèle `Appointment` conservé à côté ; nouvelles tables sous RLS, test croisé par table ; `legacy-endpoints.txt` inchangée | Task 4 |
| D2 | Contrat d'abord : `AvailabilityRule` complet, `deleteAvailabilityRule`, `unblockSlots`, filtres, fenêtre bornée des créneaux, codes `appointment.*`, extensions `conflicts` et `appointments` | **Livré (Task 3)** |
| D3 | Créneaux calculés, occupation matérialisée (`slots` : `held`, `booked`, `blocked`), contrainte d'exclusion `btree_gist`, identifiant UUID v5 déterministe ; écart du DAT consigné | Contrat et DAT (Task 3) ; code Task 5 |
| D4 | Projections d'Appointment (`acts`, `establishment_practitioners`, `booking_settings`, `sites`) ; `directory.site-changed` et commande de rattrapage `publish-sites` | Catalogue (Task 3) ; code Tasks 4 |
| D5 | Chevauchement entre établissements : vue système `professional_availability_windows`, verrou consultatif par praticien ; écart du DAT consigné | DAT (Task 3) ; code Task 5 |
| D6 | Blocages : période `blocked`, refus avec liste des rendez-vous (RG-045), chevauchement de blocages refusé | Contrat (Task 3) ; code Task 5 |
| D7 | Agenda et droits : `own-agenda` pour `practitioner` et `replacement`, tout l'établissement pour `secretary`, `reception`, `establishment_admin` ; POL-154 | Sécurité (Task 3) ; code Task 6 |
| D8 | Prochaine disponibilité par site, publiée seulement au changement, tâche horaire, table `next_availabilities` | Catalogue et DAT (Task 3) ; code Task 6 |
| D9 | Écrans « Disponibilités » et « Agenda » du portail pro | Task 7 |
| D10 | Créneaux sur les fiches patients (web, application Patient), sans réservation | Task 8 |
| D11 | Jeu de recette étendu (plages, praticien sans plage, plage non réservable, actes de 30 et 45 minutes, blocage) | Task 10 |
| D12 | Seneya Pro : connexion OIDC, établissement actif, agenda jour et semaine en lecture | Task 9 |
| D13 | Gateway : routes `slots-v1`, `agenda-v1`, `availability-rules-v1`, `NotYetRouted` réduite | Task 6 |
| D14 | Performance : 100 ms (créneaux, 7 jours), 300 ms (agenda, 10 praticiens, un mois) | Tasks 5 et 6 |
| D15 | Pile, CI et documentation | Task 11 |
| D16 | Traçabilité : matrice | **Livré (Task 1)** |
| D17 | Clôture des itérations 13 et 14 | **À relever par l'utilisateur au point d'arrêt 1** (Task 1 Step 4, case non cochée) |

### Réponses aux points ouverts (utilisateur, 21/12/2026)

| N° | Question | Décision |
| --- | --- | --- |
| 1 | Modèle des créneaux (D3) | Recommandation retenue : créneaux libres calculés à la demande, périodes occupées stockées sous contrainte d'exclusion, identifiant déterministe |
| 2 | Agenda dans l'application Pro (D12) | **Inclus** : connexion, établissement actif, agenda jour et semaine en lecture (Task 9, CT-15-021 et 022, ≈ 12,5 j/h) |
| 3 | Créneaux côté patient (D10) | Recommandation retenue : affichés sur la fiche dès cette itération, sans réservation |
| 4 | Rôle `replacement` (D7) | Recommandation retenue : son propre agenda seulement |

## Prérequis du poste

| Prérequis | Pour | Constat au 21/12/2026 |
| --- | --- | --- |
| Docker sous WSL, copie du dépôt hors de `/mnt/c` (par exemple `~/hs-it15`), projet compose distinct | Tests d'intégration (Testcontainers, PostgreSQL 19 avec `btree_gist`), pile complète, `Healthy.E2E` | Présent (constat des itérations 12 à 14) ; à utiliser à partir de la Task 4 |
| Cluster k3s de recette (un nœud) | Campagne web (portail pro, web patient), amorçage de Flux (D17) | Fourni par l'utilisateur ; Flux **non amorcé** à ce jour |
| **Téléphone Android réel en USB** (débogage USB, biométrie déclarée), `adb`, JDK 21 et charge de travail MAUI | Campagne mobile (CT-15-013, 021, 022) | À fournir (utilisateur) à la recette ; procédure : section « Campagne mobile » du cahier |
| Accès aux tuiles de carte | Cartes de l'annuaire (inchangé) | Réseau sortant requis |

## Validations attendues

| Quand | Validation |
| --- | --- |
| Task 1 | Note, matrice et section du `docs/realisation/README.md` ; référence de base consignée ; D17 relevée par l'utilisateur |
| Task 2 | Cahier de recette CT-15-001 à 022 rédigé |
| Task 3 | Clients Angular et Kiota régénérés et compilés ; `ContractCoverageTests` d'Appointment, Directory et de la Gateway verts ; YAML valide ; **contrat validé par l'utilisateur** |
| Tasks 4 et 5 | Point d'arrêt 2 (projections, `directory.site-changed`, plages, blocages, créneaux publics ; intégration en une passe sous WSL : Appointment, Directory) |
| Task 6 | Point d'arrêt 3 (agenda, prochaine disponibilité, Gateway, E2E anonyme) |
| Tasks 7 à 10 | Point d'arrêt 4 (portail pro, créneaux des fiches, Seneya Pro, jeu de recette, E2E) |
| Task 11 | Point d'arrêt 5 (documentation, `ci-local.sh`, campagne, revue de fin, PR) |

## Avancement des taches

| Tâche | Statut |
| --- | --- |
| Task 1 : trace de réalisation | Steps 1 à 3 faits ; **Step 4 (D17) non fait** : constats à relever par l'utilisateur (voir « Avancement Task 1 ») |
| Task 2 : cahier de recette | Step 1 fait (voir « Avancement Task 2 ») |
| Task 3 : contrat | Steps 1 à 5 faits ; contrat validé par l'utilisateur le 21/12/2026 (voir « Décisions de l'utilisateur au point d'arrêt 1 ») |
| Tasks 4 à 11 | À faire |

## Avancement Task 1 : trace de réalisation de l'itération 15

- **Step 1 : branche.** Branche `iteration/15_agenda` créée avant l'implémentation depuis `develop` ; référence de base `3dcdc0878ad8cfa86dec72adcaba6c017eff2abf` (voir « Decisions initiales »).
- **Step 2 : note et README.** Cette note ; section « Iteration 15 - Agenda et disponibilités » de [docs/realisation/README.md](../README.md) (contrats, décisions D1 à D17, ligne de statut « En cours »).
- **Step 3 : matrice.** Section « Iteration 15 » de [recette/matrice-tracabilite.md](../recette/matrice-tracabilite.md) (D16) : une ligne par critère d'US-030 et d'US-039 à US-041, les trois critères repris de l'itération 14 (US-020 c2, US-022 c2, US-023 c1, passés de « jusqu'à l'API » à « bout en bout »), les politiques, les événements, l'isolation, la performance et la clôture des itérations 13 et 14. **US-039 c2, volet « le secrétariat peut y réserver »** : renvoyé à l'itération 16. Les lignes de l'itération 14 qui renvoyaient à l'itération 15 (US-020 c2, US-022 c2, US-023 c1) gardent leur statut jusqu'à la livraison et pointent vers la section de l'itération 15.
- **Step 4 : D17, non fait.** CT-14-023 (run `images` vert sur `develop` après `a6472bb`) et CT-14-024 / CT-13-026 partie 1 (Flux) sont **à relever par l'utilisateur au point d'arrêt 1** ; aucun constat n'est inventé ici et **les itérations 13 et 14 ne sont pas déclarées closes** (`planning/README.md` et statuts du README de `docs/realisation/` inchangés sur ce point). Le cas est porté par CT-15-020 du cahier. Aucun code de l'itération 15 n'en dépend.

## Avancement Task 2 : cahier de recette

[recette/iteration-15.md](../recette/iteration-15.md) : CT-15-001 à CT-15-022, prérequis (jeu D11, comptes praticien, secrétaire, accueil, administrateur d'établissement, remplaçant), pas-à-pas des cas manuels (portail pro sur le cluster k3s, largeur tablette comprise), section **« Campagne mobile »** (téléphone réel en USB, `adb reverse`, pile locale) pour CT-15-013, 021 et 022, tableau de campagne, anomalies et synthèse vides. Les tests automatisés qui n'existent pas encore sont indiqués « à créer (Task N) » et leurs noms exacts seront reportés à la réalisation des Tasks 4 à 10. Libellés d'écrans déduits des spécifications § 5 (à confirmer aux Tasks 7 à 9). Les noms des comptes de rôle d'établissement (`secretary`, `reception`, `establishment_admin`, `replacement`) sont à fixer à la Task 10 (jeu D11).

## Avancement Task 3 : contrat

### Step 1 : `openapi.yaml`

D2 appliquée littéralement ; le YAML se lit sans erreur (103 opérations, `operationId` uniques). Toutes les opérations portent `x-service: Appointment`, `x-policy` et `x-abac` ; les erreurs sont des `problem+json` à code stable `appointment.*`.

| Opération | Changement |
| --- | --- |
| `listAvailableSlots` | `professionalId` et `actId` **obligatoires**, `siteId` facultatif ; fenêtre `from`-`to` par défaut de 7 jours, au plus 31 ; `400` `appointment.invalid_slot_query` ; route publique limitée en débit ; `Slot` : `actId` ajouté, seul `free` servi |
| `listAvailabilityRules` | filtres `professionalId` et `siteId` ; `404` ajouté |
| `createAvailabilityRule` | `409` `appointment.availability_overlap` (extension `conflicts`), `400` `appointment.invalid_availability_rule`, `403` et `404` ; `Idempotency-Key` conservée (déjà exigée) |
| `updateAvailabilityRule` | mêmes `409` et `400` ; `404` `appointment.availability_rule_not_found` |
| `deleteAvailabilityRule` (**nouvelle**, `DELETE /api/v1/availability-rules/{ruleId}`) | `204` ; POL-154 |
| `blockSlots` | `201` `Block` (au lieu de `200` `Slots`), `409` `appointment.block_has_appointments` (extension `appointments`), `409` `appointment.block_overlap` |
| `unblockSlots` (**nouvelle**, `DELETE /api/v1/slots/block/{blockId}`) | `204` ; POL-154 ; `404` `appointment.block_not_found` |
| `getAgenda` | `professionalIds` en liste séparée par des virgules, `siteId` ; `Agenda` : `availability`, `blocks`, `appointments` (vide jusqu'à l'itération 16) à la place de `blockedSlots` ; `403` `appointment.agenda_not_allowed`, `404` `appointment.professional_not_found` |

Schémas ajoutés : `Block`, `AgendaAvailability`, `AvailabilityConflict`, `ConflictingAppointment` ; `AvailabilityRule` complété (`establishmentId`, `actIds`, `onlineBooking`, `validFrom`, `validTo`) ; `Problem` : extensions `conflicts` et `appointments`.

### Step 2 : catalogue

[catalogue-evenements.md](../../events/catalogue-evenements.md) : fiche **`directory.site-changed`** (§ 4, « Plateforme (itération 15) » : `EstablishmentId`, `SiteId`, `Name`, `Active`, classification `internal`, producteur Directory, consommateur Appointment, commande `publish-sites`) ; fiche d'`appointment.slots-changed` précisée (producteur Appointment depuis l'itération 15, règle de publication de D8) ; § 6.2 : ligne `directory.site-changed`, consommateurs Appointment de `staff.act-changed`, `staff.membership-changed`, `staff.professional-profile-changed`, `staff.professional-suspended` et `directory.establishment-settings-changed` ; `appointment.slots-changed` reste « spécifié » jusqu'à la Task 6 (statut « Réalisé » posé à la livraison du producteur).

### Step 3 : sécurité et DAT

- [HEALTHY-Securite.md](../../cadrage/HEALTHY-Securite.md) : POL-154 complétée (`deleteAvailabilityRule`, `unblockSlots`) ; précisions D7 sous le § 4 (POL-153, POL-154, `replacement`) ; nouveau **§ 2.4 « Clients OIDC des applications mobiles »**, qui décrit `healthy-pro-mobile`.
- [HEALTHY-Architecture-Technique.md](../../cadrage/HEALTHY-Architecture-Technique.md) § 7 : tables d'Appointment (`availability_rules`, `slots` occupation seulement, `acts`, `establishment_practitioners`, `booking_settings`, `sites`, `next_availabilities`) et vue système `professional_availability_windows` ; paragraphe « Contrat de l'itération 15, écarts au présent document » (D3, D5, coexistence avec l'ancien agrégat, publication par site).

### Step 4 : clients régénérés

- Angular : `cd Healthy.Web; npm run generate:api` (ng-openapi-gen) : 104 modèles ; 4 fonctions modifiées, 2 nouvelles (`deleteAvailabilityRule`, `unblockSlots`), 4 nouveaux modèles (`Block`, `AgendaAvailability`, `AvailabilityConflict`, `ConflictingAppointment`) ; `npm ci` non rejoué (`node_modules` présent, génération sans erreur).
- .NET : `pwsh Healthy.Mobile/scripts/generate-api.ps1` (Kiota) : modèles et générateurs de requêtes des routes `slots`, `agenda` et `availability-rules`, `Slots/Block/Item/`, `kiota-lock.json` ; fichiers convertis en LF dans la copie de travail (règle `.gitattributes`).
- **Constat** : `git status --porcelain` liste environ 235 fichiers Kiota comme modifiés alors que `git diff` n'en voit que 11 par client : les autres ont le même contenu que l'index (régénération Windows en CRLF puis conversion en LF) ; seule une ligne de `git diff --name-only` fait foi. À reprendre à la régénération par la CI (`git diff --exit-code`).

### Step 5 : point d'arrêt 1

Validation du contrat par l'utilisateur avant tout code de service : voir « Points à valider au point d'arrêt 1 ».

## Ecarts au plan et constats de la préparation

1. **`healthy-pro-mobile` existe déjà** : le client public (PKCE S256, `ci.healthy.seneya.pro://callback`, audience `healthy-api`, mappers `establishments`, `professional_id`, `platform_roles`) est dans `docker/keycloak/realm-professionals.json` et dans `deploy/k8s/base/keycloak/realm-professionals.json` depuis l'itération 11 (D2 et D13 de l'itération 11). D12 et le livrable « Keycloak » parlent d'un client « ajouté aux exports » : la Task 9 se limite donc à ajuster la définition si nécessaire (décision sur `offline_access`, voir ci-dessous) et à vérifier `deploy/scripts/build-recette-realms.py`. **Aucun fichier de realm n'est modifié à ce point d'arrêt.**
2. **Pas de section « jetons/clients » dans la sécurité** : le plan (Task 3 Step 3) la suppose ; elle n'existait pas. Création du § 2.4 « Clients OIDC des applications mobiles » (clients `healthy-patient-mobile` et `healthy-pro-mobile`).
3. **`offline_access`** : l'itération 11 a retiré `offline_access` du realm `professionals` et renvoyé la décision pour `healthy-pro-mobile` à l'itération 15 (« avec une durée bornée », REV-11-004). Le § 2.4 décrit l'**état actuel** (aucun jeton hors ligne, session de 12 heures, jeton de rafraîchissement en `SecureStorage`, donc connexion à refaire au bout de 12 heures) ; l'octroi d'un jeton hors ligne à ce client a été **tranché par l'utilisateur le 21/12/2026 : refusé**, REV-11-004 maintenue.
4. **`own-agenda` et remplaçant** : la sécurité § 3 définit `own-agenda` comme « le praticien lui-même ou un praticien qu'il remplace sur la période » ; D7 limite `replacement` à son propre agenda faute de période de remplacement. Écart consigné dans la sécurité (précisions de l'itération 15).
5. **Directory** : seule la phrase « Aucun créneau avant l'itération 15 (D1) » de la description de la fiche praticien est remplacée (les créneaux sont servis par `listAvailableSlots`) ; aucun schéma de Directory ne change, donc aucun client n'est touché par ce point.
6. **Statuts de l'ancien modèle** : `Appointment.status` et `bookAppointment` ne sont pas modifiés ici (l'ajustement de `slotId` déterministe est prévu en tête de l'itération 16).

## Points à valider au point d'arrêt 1

Choix de forme faits à la rédaction du contrat (à confirmer par l'utilisateur) :

1. **`actIds` obligatoire** dans `AvailabilityRuleInput` (au moins un acte) : D2 ne dit pas ce que signifie une liste absente ; `onlineBooking` vaut `true` par défaut ; `validFrom` et `validTo` facultatifs (plage sans borne).
2. **Heures `HH:mm`** (`startTime`, `endTime`, motif `^([01][0-9]|2[0-3]):[0-5][0-9]$`) en heure locale d'Abidjan ; `weekday` de 1 (lundi) à 7 (dimanche).
3. **Codes d'erreur ajoutés au-delà de D2** : `appointment.availability_rule_not_found` (`updateAvailabilityRule`, `deleteAvailabilityRule`), `appointment.block_not_found` (`unblockSlots`), `appointment.invalid_block` (`blockSlots`, `to` non postérieur à `from`) ; `appointment.agenda_not_allowed` et `appointment.professional_not_found` appliqués aussi aux routes de plages et de blocages (D2 les prévoit pour `getAgenda`).
4. **`getAgenda`** : `professionalIds` en liste séparée par des virgules (`style: form`, `explode: false`) ; `from` et `to` obligatoires, 42 jours au plus, `400` `appointment.invalid_agenda_query` (décision du 21/12/2026) ; `professionalIds` absent : le praticien connecté, ou tous ceux de l'établissement pour le secrétariat, l'accueil et l'administrateur.
5. **`Agenda.availability`** : occurrences **datées** (`AgendaAvailability` : règle, praticien, site, `start`, `end`, `onlineBooking`), déroulées pour la période.
6. **Extensions de `Problem`** : `conflicts` (liste d'`AvailabilityConflict` : `weekday`, `startTime`, `endTime`, `sameEstablishment`) et `appointments` (liste de `ConflictingAppointment` : `id`, `start`), comme `missingDocuments`.
7. **`listAvailableSlots`** : un praticien ou un acte inconnu, non publié ou non réservable en ligne renvoie une liste vide (pas de `404`, pour ne rien révéler).
8. **`blockSlots`** répond `201` avec un `Block` (`Slot` n'est plus utilisé pour les blocages) ; l'ancien champ `Agenda.blockedSlots` disparaît (aucun consommateur : la route n'était pas servie).
9. **`healthy-pro-mobile` et jeton hors ligne** : voir « Ecarts au plan », point 3 ; tranché : pas de jeton hors ligne.
10. **Clôture des itérations 13 et 14** (D17) : constats CT-14-023 et CT-14-024 / CT-13-026 partie 1 à relever.

### Décisions de l'utilisateur au point d'arrêt 1 (21/12/2026)

1. **Contrat validé** avec les choix de forme 1 à 8 ci-dessus.
2. **`getAgenda`** : `from` et `to` **obligatoires**, fenêtre de **42 jours au plus** (vue mois sur 6 semaines), sinon `400` `appointment.invalid_agenda_query` (nouveau code, même forme que `appointment.invalid_slot_query`). Contrat et deux clients régénérés.
3. **`offline_access`** pour `healthy-pro-mobile` : **pas de jeton hors ligne**, la décision REV-11-004 est maintenue ; le § 2.4 de la sécurité reste juste (point 4 des choix de forme et point 3 des écarts sont tranchés).
4. **D17** : aucun constat pour l'instant (ni CT-14-023, ni CT-14-024 / CT-13-026 partie 1). Le point reste ouvert, à relever plus tard dans l'itération ; Task 1 Step 4 non cochée.
5. **Task 3 Step 5** cochée : validation du contrat consignée ici.

## Validations de la Task 3

Voir la section « Validations du point d'arrêt 1 » ci-dessous (résultats des commandes).

## Validations du point d'arrêt 1

Unitaires seulement (aucune intégration WSL à ce point d'arrêt, aucun code de service) :

| Commande | Résultat |
| --- | --- |
| `dotnet test Healthy.Appointment/Healthy.Appointment.slnx --filter "Category!=Integration"` | Vert (Application 114, Infrastructure 33, Architecture 13, Api 27, Domain inclus ; `ContractCoverageTests` vert : aucune route exposée ne manque au contrat) |
| `dotnet test Healthy.Gateway/Healthy.Gateway.slnx --filter "Category!=Integration"` | 82 sur 82 (dont `AnonymousRoutesContractTests` : `listAvailableSlots` reste dans `NotYetRouted`, routage à la Task 6) |
| `dotnet test Healthy.Directory/Healthy.Directory.slnx --filter "Category!=Integration"` | Vert (Domain 101, Application 99, Infrastructure 32, Architecture 17, Api 36) |
| `cd Healthy.Web; npm run generate:api` puis `npx ng test shared --watch=false` | 294 tests sur 294 (36 fichiers) |
| `npx ng build shared` | Sans objet : le projet `shared` est une bibliothèque sans cible `build` ; le client généré est compilé par `npx ng build pro-portal` et `npx ng build patient-web`, tous deux réussis |
| `pwsh Healthy.Mobile/scripts/generate-api.ps1`, `dotnet build Healthy.Mobile/src/Healthy.Mobile.Core`, `dotnet test Healthy.Mobile/tests/Healthy.Mobile.Core.Tests` | Génération réussie ; compilation 0 avertissement, 0 erreur ; 347 tests sur 347 |
| Lecture du YAML (`yaml.safe_load`), unicité des `operationId` | 103 opérations, aucun doublon |
| Liens relatifs des nouveaux documents | Valides (note, cahier ; seuls des liens déjà cassés vers `realm-healthy.json` du `README.md` de `docs/realisation/` préexistent) |

Aucun test existant modifié, supprimé ni affaibli ; aucun ajustement de `NotYetRouted` ni de `legacy-endpoints.txt` (inchangés, D1 et D13). `npm ci` non rejoué : `node_modules` présent, génération et tests sans erreur.

**Rejeu après les décisions du 21/12/2026** : voir la section « Rejeu après décisions » ci-dessous.

## Rejeu après décisions

Après `getAgenda` borné (`appointment.invalid_agenda_query`) : clients régénérés ; `npx ng test shared` 294/294 ; `npx ng build pro-portal` réussi ; Mobile.Core compilé (0 erreur) et 347/347 ; Appointment (Domain 68, Application 114, Infrastructure 33, Architecture 13, Api 27) et Gateway (82) verts.
