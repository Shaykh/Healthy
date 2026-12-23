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
| Tasks 4 et 5 | Steps 1 à 5 faits ; point d'arrêt 2 validé et commité (`632d5cb`) ; Task 6 : point d'arrêt 3 validé et commité (`cf540f5`) |
| Task 6 | Steps 1 à 4 faits ; décisions validées par l'utilisateur le 22/12/2026 (voir « Décisions de l'utilisateur au point d'arrêt 3 ») ; Step 5 (point d'arrêt 3) : pile complète et E2E sous WSL |
| Tasks 7 à 10 | Faites ; point d'arrêt 4 validé et commité (`cd67684`) ; contrat complété par `getAgendaResources`, `onlineBooking` et authentification mobile mutualisée (voir « Point d'arrêt 4 ») |
| Task 11 | Step 1 (documentation, seuils de couverture) faite ; Step 2 (campagne manuelle, par l'utilisateur) et Step 3 (point d'arrêt 5, revue, PR) à faire |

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
3. **Codes d'erreur ajoutés au-delà de D2** : `appointment.availability_rule_not_found` (`updateAvailabilityRule`, `deleteAvailabilityRule`), `appointment.block_not_found` (`unblockSlots`), `appointment.invalid_block` (`blockSlots`, `to` non postérieur à `from`, ou motif de plus de 500 caractères après `Trim`, REV-15-004) ; `appointment.agenda_not_allowed` et `appointment.professional_not_found` appliqués aussi aux routes de plages et de blocages (D2 les prévoit pour `getAgenda`).
4. **`getAgenda`** : `professionalIds` en liste séparée par des virgules (`style: form`, `explode: false`) ; `from` et `to` obligatoires, 42 jours au plus, `400` `appointment.invalid_agenda_query` (décision du 21/12/2026) ; `professionalIds` absent : le praticien connecté, ou tous ceux de l'établissement pour le secrétariat, l'accueil et l'administrateur.
5. **`Agenda.availability`** : occurrences **datées** (`AgendaAvailability` : règle, praticien, site, `start`, `end`, `onlineBooking`), déroulées pour la période.
6. **Extensions de `Problem`** : `conflicts` (liste d'`AvailabilityConflict` : `weekday`, `startTime`, `endTime`, `sameEstablishment`) et `appointments` (liste de `ConflictingAppointment` : `id`, `start`), comme `missingDocuments`.
7. **`listAvailableSlots`** : un praticien inconnu, suspendu ou sans appartenance active de praticien, un acte inconnu, supprimé, d'un autre praticien ou non réservable en ligne renvoie une liste vide (pas de `404`, pour ne rien révéler) ; **aucun critère de publication de la fiche** n'est appliqué (REV-15-005, limite assumée : voir les corrections de la revue de fin 1).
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

## Avancement Task 4 : rôle système d'Appointment (provisionnement)

Rôle PostgreSQL **`healthy_appointment_system`** (LOGIN, NOSUPERUSER, NOBYPASSRLS), réservé à la lecture de la vue `professional_availability_windows` (D5), provisionné comme `healthy_directory_system` : `docker/postgres/init.sql` (variable psql `appointment_system_password`), `init.sh` (variable `HEALTHY_DB_APPOINTMENT_SYSTEM_PASSWORD`), nouveau `init-appointment.sql` (extension `btree_gist` créée en superutilisateur, `GRANT CONNECT` et `USAGE`), copies identiques sous `deploy/k8s/base/postgres/` (kustomization, StatefulSet) et contrôle `validate-k8s.sh` étendu ; `docker-compose.yml` et `docker-compose.full.yml` (`ConnectionStrings__AppointmentSystem`), `.env.example`, `deploy/secrets.recette.env.example`, `create-secrets-recette.sh` (clé obligatoire et générée par `--init`), déploiement k8s d'`appointment-api`, `appsettings.json` d'Appointment (mot de passe de développement `healthy_appointment_system_dev`), `run-migrations.sh` (chaîne factice, comme Directory). Fixture de test : `PostgreSqlFixture` crée le rôle (`AppointmentSystemRole`, `ToAppointmentSystemConnectionString`) et `CreateAppointmentDatabaseAsync` (base, `btree_gist`, droits de connexion). **Écart** : `ci.yml` ne mentionne pas le rôle de Directory, donc inchangé ; un déploiement existant doit recevoir la clé `HEALTHY_DB_APPOINTMENT_SYSTEM_PASSWORD` dans le Secret `healthy-secrets` et un volume PostgreSQL existant doit créer le rôle à la main (init.sh ne s'exécute qu'au premier démarrage). Validations : Shared construit, 745 tests unitaires verts (61, 61, 121, 502), `dotnet format --verify-no-changes` propre ; `kustomize` et `kubeconform` absents du poste, job `k8s` non rejoué (identité des copies vérifiée par `cmp`).

## Avancement Task 4 Step 3 : directory.site-changed

- **Événement** : `SiteChangedIntegrationEvent` (`directory.site-changed`, `internal`, champs `SiteId`, `Name`, `Active` ; établissement dans l'enveloppe), dans `Healthy.Shared.IntegrationEvents/Directory/`. Test de contrat : ajouté à `PlatformEventContractTests` (37 événements de plateforme, champs exactement ceux de la fiche du catalogue, aucune donnée personnelle ni adresse) ; compteur de `EventClassificationRulesTests` porté de 52 à 53.
- **Publication** : `AddSiteCommandHandler` écrit l'événement par `IOutboxWriter` avant l'unité de travail, donc dans la transaction de l'ajout du site (constructeur étendu de l'outbox ; l'assistant du test existant `AddSiteHandler()` est adapté, aucun test affaibli). Aucun événement si le site est refusé.
- **Écart au plan (modification, désactivation)** : Directory n'a **ni commande de modification ni désactivation de site** (seul `AddSite` existe ; `Site` n'a ni méthode de mise à jour ni drapeau d'activité). Rien n'est inventé : `Active` vaut toujours `true` aujourd'hui ; la publication à la modification et à la désactivation sera à brancher le jour où ces opérations existeront (le contrat de l'événement les prévoit déjà).
- **Rattrapage `publish-sites`** : `PublishSitesCommand` / `Handler` / `Validator`, lancé par `dotnet Healthy.Directory.Api.dll publish-sites` (même mécanisme que `rebuild-search`, sans serveur HTTP). Les établissements sont listés par la vue système `admin_establishment_search` (`IAdminEstablishmentSearchReader`), les sites lus et l'événement écrit sous le contexte de chaque établissement (`IEstablishmentContextAccessor.Use`), validé établissement par établissement. Idempotent (consommateur d'Appointment : upsert daté). Runbook : `docs/RUNBOOKS.md`.
- **Tests** (Application.Tests, `SiteSettingsAndReferentialCommandTests`) : événement en file à l'ajout ; aucun événement si le site est refusé ; `publish-sites` sur deux établissements (un événement par site, établissement et contexte corrects, une validation par établissement). Aucun test d'intégration nouveau.
- **Validations** : `dotnet build Healthy.Directory/Healthy.Directory.slnx` 0 erreur ; `dotnet test` hors intégration : Domain 101, Application 102, Infrastructure 32, Architecture 17, Api 36, tous verts ; `Healthy.Shared.ArchitectureTests` 144/144 ; `dotnet format --verify-no-changes` propre.

## Avancement Task 4 (Steps 1 et 2) : modèle de la plateforme dans Appointment

**Livré**
- **Domaine** (`Healthy.Appointment.Domain/Agenda/`) : `AvailabilityRule` (plage récurrente, `uuid[]` d'actes, validité), `OccupiedSlot` (table `Slots` : `held`, `booked`, `blocked`, D3), projections `AgendaAct`, `AgendaPractitioner`, `AgendaSite`, `BookingSettings`, `ProfessionalState`, `NextAvailability` (table créée maintenant, logique à la Task 6) ; fonctions pures `SlotCalculator`, `SlotId` (UUID v5), `AvailabilityWindow.Overlaps` ; ports `IAgendaRepository`, `IProfessionalWindowsReader`, `IProfessionalLock`, `OccupiedPeriodConflictException`.
- **Infrastructure** : `AppointmentDbContext` étendu (filtre global par établissement lu en direct, `IProcessedMessageStoreDbContext`, `btree_gist`), `AppointmentSystemDbContext` (rôle `healthy_appointment_system`, vue seulement), `AgendaRepository`, `ProfessionalWindowsReader`, `ProfessionalLock`, `AppointmentUnitOfWork` (23P01 traduit en `OccupiedPeriodConflictException`), six abonnements RabbitMQ (`appointment.staff.act-changed`, `.membership-changed`, `.professional-suspended`, `.professional-profile-changed`, `appointment.directory.establishment-settings-changed`, `.site-changed`).
- **Migration `20261221183322_AddAgenda`** (une seule) : tables `AvailabilityRules`, `Slots`, `Acts`, `EstablishmentPractitioners`, `BookingSettings`, `Sites`, `NextAvailabilities`, `ProfessionalStates`, `ProcessedIntegrationMessages` ; RLS forcée et politique `establishment_isolation` sur les sept tables d'établissement ; contrainte `slots_no_overlap` (`EXCLUDE USING gist ("ProfessionalId" WITH =, tstzrange("Start","End",'[)') WITH &&)`, sans condition d'établissement : RG-032, RG-033) ; vue `professional_availability_windows` (`security_invoker`, sept colonnes), droits `SELECT` de colonnes et politique `system_read_windows` pour le rôle système (`DO` conditionnel au rôle, comme Directory).
- **Tests** : Domain (`SlotCalculatorTests`, `AgendaDomainTests` : 34 tests), Infrastructure (`AgendaModelAndMigrationTests` : règle « toute table sous RLS sauf liste figée », contrainte d'exclusion sans établissement, vue à sept colonnes, grants en `SELECT` seulement), Architecture (`AgendaArchitectureTests` : le contexte système n'est utilisé que par son lecteur et la DI ; `professional_states` jamais exposée par l'API), intégration (voir plus bas).

**Décisions et écarts**
1. **Table transverse `professional_states`** (écart à D4, **validé par l'utilisateur le 21/12/2026** aux trois conditions du coordinateur) : `staff.professional-suspended` et `staff.professional-profile-changed` n'ont pas d'établissement, donc aucune ligne par établissement ne peut les recevoir sous RLS. Colonnes : identifiant du professionnel, nom affiché, suspension et son terme, dates d'événement ; hors RLS, **dans la liste des exceptions figée** par `AgendaModelAndMigrationTests` (`Appointments`, `OutboxMessages`, `ProcessedIntegrationMessages`, `ProfessionalStates`), lue seulement en interne (validation des plages, créneaux), jamais exposée (`AgendaArchitectureTests`) ; ajoutée au DAT § 7 (table et justification). La levée d'une suspension n'est portée que par son terme (`Until`) : `staff.professional-verified` n'est pas consommé (non prévu par D4).
2. **Noms de tables en PascalCase** (comme Directory et les migrations existantes d'Appointment), non en `snake_case` du DAT ; colonnes `EstablishmentId`, `ProfessionalId`… La vue garde le nom `professional_availability_windows` et des colonnes PascalCase, comme les vues de Directory.
3. **Clé de `AgendaPractitioner`** : identifiant de l'appartenance (clé d'idempotence de l'événement), index sur `(ProfessionalId)` et `(EstablishmentId)`, non l'unique `(establishment_id, professional_id)` du DAT : un professionnel peut avoir plusieurs appartenances successives (révoquée puis réinvitée). Le champ `display_name` du DAT est dans `ProfessionalState`.
4. **Règle 9.E.1** (`EntitiesWithEstablishmentIdAreScoped`) : deux **exceptions nommées** ajoutées dans `ArchitectureTests` d'Appointment, `AvailabilityWindow` (domaine) et `ProfessionalAvailabilityWindowRow` (ligne de la vue système) : ce sont des modèles de lecture de la vue, pas des entités persistées sous RLS ; la règle reste inchangée pour toute autre classe. Justification écrite (règle 5 de « Façon de travailler »).
5. **`ActRepublicationNoSideEffectTests` remplacé** (REV-14-003), sur consigne du coordinateur : le test « aucun consommateur de `staff.act-changed` » ne tient plus depuis D4. Les trois tests gardent l'intention d'origine (republier les actes ne touche ni rendez-vous ni périodes occupées) : seuls le consommateur et le câblage de l'abonnement dépendent de `ActChangedIntegrationEvent` ; ce consommateur ne dépend ni de l'agrégat `Appointment`, ni de `IAppointmentRepository`, ni de `OccupiedSlot`, et n'appelle (lecture de l'IL) aucune méthode de `IAgendaRepository` relative aux périodes occupées ni aux plages ; la clé de routage n'est liée que par le câblage et le consommateur. Le rejeu sans effet de bord est prouvé en plus par les tests du consommateur (CT-15-014). Aucun test supprimé sans remplacement.
6. **Verrou consultatif** : `pg_advisory_lock` de session sur une connexion tenue ouverte par le `DbContext` jusqu'après le `SaveChanges` (pas de transaction : la stratégie de reprise `EnableRetryOnFailure` interdit une transaction utilisateur hors stratégie), libéré explicitement avant le retour de la connexion au pool. Plan : « `pg_advisory_xact_lock` » ; écart de forme, même garantie de sérialisation.
7. **Route publique des créneaux** : sans établissement actif, l'établissement du praticien est retrouvé par la **vue système** (établissements où il a des plages), puis chaque lecture se fait sous `IEstablishmentContextAccessor.Use` ; les périodes occupées de tous ses établissements entrent dans le calcul. Aucune colonne supplémentaire de la vue.
8. **Tests écrits après le code** (écart au principe « test rouge d'abord » : Application et Infrastructure ont été écrites avant leurs tests dans cette session) ; les tests ont ensuite été vérifiés et tous passent ; l'ordre n'a pas pu être prouvé par un rouge préalable.
9. **`healthy.slnx` et fixtures** : `PostgreSqlFixture` crée le rôle système d'Appointment et `CreateAppointmentDatabaseAsync` (extension `btree_gist`, droits `CONNECT` et `USAGE`) ; `AgendaDatabase` des tests d'intégration migre sous `healthy_migrator`.

## Avancement Task 5 (Steps 1 à 4) : plages, blocages et créneaux publics

**Livré** : commandes `CreateAvailabilityRule`, `UpdateAvailabilityRule`, `DeleteAvailabilityRule`, `BlockSlots`, `UnblockSlots` ; requêtes `ListAvailabilityRules`, `ListAvailableSlots` ; `AgendaAccess` (404 `professional_not_found` puis 403 `agenda_not_allowed`, secrétariat et administrateur : tout l'établissement, praticien : lui-même) ; consommateurs des six événements ; `AvailabilityRulesController` (POL-154, `Idempotency-Key` sur la création) et `SlotsController` (anonyme, blocages POL-154) ; 56 tests Application, 5 tests Api.

**Décisions et écarts (fork Application/Api et suite)**
1. **Erreurs de forme portées par les handlers et le domaine, pas par FluentValidation** : le décorateur de validation répond toujours `common.validation`, alors que le contrat exige `appointment.invalid_availability_rule`, `appointment.invalid_block`, `appointment.invalid_slot_query`. Les validateurs existent (règle d'architecture) mais sont presque vides. Même traitement prévu pour `appointment.invalid_agenda_query` (Task 6).
2. **`AgendaAccess`** utilise des constantes de rôles locales (`Roles` est dans `Shared.Infrastructure`, que la couche Application ne référence pas) ; `IAccessGuard.IsOwnAgenda` n'est pas utilisé : il ignore `secretary` et répond 404 au lieu du 403 `appointment.agenda_not_allowed` du contrat.
3. **Heures** lues en `HH:mm` strict ; `GET /slots` lie ses paramètres en chaîne et répond `400` `appointment.invalid_slot_query` pour un UUID ou une date mal formés ; une date sans fuseau est lue comme UTC.
4. **`GET /slots`** porte `[AllowAnonymous]` (modèle de Directory), non `Policies.Public` : à confirmer côté Gateway à la Task 6.
5. **Établissement de l'acte** (créneaux publics) : le premier établissement du praticien où l'acte existe, non supprimé, réservable en ligne, avec une appartenance active de praticien ; paramètres de cet établissement (défauts 60 jours et 2 heures) ; sites inactifs exclus ; praticien suspendu : liste vide.
6. **Intégration** : `Healthy.Appointment.IntegrationTests/Agenda/` (nouveaux fichiers `AgendaDatabase`, `AgendaApiHost`, `AgendaRlsAndConstraintTests`, `AgendaApiTests`), dans le projet déjà présent au job `integration` de `ci.yml`. Couvre CT-15-001 (chevauchement entre établissements, adjacence, validités disjointes), 002 (concurrence, 5 tirages), 003, 004, 005, 006, 008, 009 (matrice des rôles), 011 (RLS croisée de chaque table, vue à sept colonnes, rôle système sans autre droit), et la mesure **CT-15-019 (créneaux)** (médiane de 15 appels, imprimée dans la sortie ; à lire pendant la passe WSL). Les consommateurs d'événements ne sont prouvés que par les tests unitaires (rejeu, événement ancien) : pas de test d'aller-retour RabbitMQ à ce point d'arrêt (CT-15-014 reste couvert en unitaire ; l'aller-retour est repris à la Task 6 avec `appointment.slots-changed`).

## Validations des Tasks 4 et 5 (unitaires, point d'arrêt 2)

| Commande | Résultat |
| --- | --- |
| `dotnet build healthy.slnx` | 0 erreur |
| `dotnet test Healthy.Appointment/Healthy.Appointment.slnx --filter "Category!=Integration"` | Domain 102, Application 179, Infrastructure 39, Architecture 17, Api 36 : tout vert |
| `dotnet test Healthy.Directory/Healthy.Directory.slnx --filter "Category!=Integration"` | Domain 101, Application 102, Infrastructure 32, Architecture 17, Api 36 : vert |
| `dotnet test Healthy.Shared/Healthy.Shared.slnx --filter "Category!=Integration"` | 61 + 61 + 144 + 121 + 502 : vert |
| `dotnet test Healthy.Gateway/Healthy.Gateway.slnx --filter "Category!=Integration"` | 82 sur 82 |
| `dotnet format` (Appointment, Directory, Shared) `--verify-no-changes` | propre |
| `dotnet ef migrations has-pending-model-changes` (Appointment) | aucun changement en attente |

Intégration : **non lancée** (passe WSL groupée par l'orchestrateur). Nouveaux tests d'intégration : `Healthy.Appointment.IntegrationTests` classes `AgendaRlsAndConstraintTests` et `AgendaApiTests` ; aucun nouveau test d'intégration côté Directory.

### Corrections après la passe d'intégration WSL du point d'arrêt 2

La première passe (51 sur 54) a montré trois échecs de `AgendaApiTests`. Les trois tests étaient rouges avant correction ; la suite d'intégration d'Appointment est maintenant verte (56 sur 56, dont 2 tests ajoutés).

1. **Anonyme accepté (201 au lieu de 401)** : défaut du **test**, pas du code. L'assistant `CreateRuleAsync(e, body, null)` faisait `as_ ?? Practitioner(...)` : l'anonyme était remplacé par un praticien. Les routes de règles portent bien POL-154 (au niveau de la classe) ; `POST block` et `DELETE block/{id}` portent POL-154 ; seul `GET /slots` est `[AllowAnonymous]`. Correction : l'assertion est conservée et envoie la requête sans identité (`SendAsAsync(null, ...)`).
2. **8 créneaux au lieu de 6 (RG-033, D3)** : la RLS cachait les périodes occupées du praticien dans les autres établissements. Correction : seconde **vue système figée** `professional_occupied_periods` (`security_invoker`, colonnes `ProfessionalId`, `Start`, `End` seulement : ni établissement, ni site, ni état, ni motif), droit `SELECT` par colonnes sur `"Slots"` et politique `system_read_occupied` pour le rôle `healthy_appointment_system` (migration `AddAgenda` modifiée en place : non fusionnée). Port `IProfessionalWindowsReader.ListOccupiedPeriodsAsync` (lecteur et contexte système existants, donc test d'architecture inchangé) ; `ListAvailableSlotsQueryHandler` lit les périodes de tous les établissements par ce port. `blockSlots` ne lit toujours que l'établissement actif ; un recoupement avec un autre établissement sort par la contrainte d'exclusion (`23P01`, réponse `block_overlap`), qui ne révèle que « occupé ». Tests de modèle, de migration (colonnes et droits figés) et d'intégration (colonnes de la vue, lecture inter-établissements, refus des colonnes de `Slots` hors vue) ajustés ; DAT § 7 : ligne ajoutée.
3. **`23P01 slots_no_overlap` dans le test de performance** : le jeu de données recoupait des périodes d'un même praticien. Périodes désormais disjointes (jour `i % 7`, décalage de `i / 7` demi-heures).

**CT-15-019 mesuré (WSL, deux passes)** : 7 jours, 2 établissements, 15 mesures, HTTP compris : médiane **14 ms** puis **13 ms** (max 19 ms), pour une cible de 300 ms.

## Avancement Task 6 (Steps 1 à 4) : agenda, prochaine disponibilité et Gateway

**Livré**
- **`getAgenda`** (D7) : `GetAgendaQuery` / `GetAgendaQueryHandler` (+ validateur vide, comme les autres requêtes de l'agenda), `AgendaController` (`GET /api/v1/agenda`, POL-153). `from` et `to` obligatoires, fenêtre de 42 jours au plus, sinon `400` `appointment.invalid_agenda_query` ; paramètres liés en chaîne (comme `listAvailableSlots`) pour que l'absence ou une mauvaise forme donne le code du contrat. Réponse : `availability` (plages déroulées par jour local `Africa/Abidjan` par `AgendaOccurrence.Expand`, y compris `onlineBooking = false`), `blocks`, `appointments` toujours vide. Lecture sous la RLS de l'établissement actif seulement (`IAgendaRepository.ListRulesAsync`, `ListBlocksAsync`) : rien d'un autre établissement n'est lu. Le filtre `siteId` s'applique aux plages ; un blocage n'a pas de site et reste affiché. Le paramètre `view` du contrat est accepté et ignoré (la vue est un choix d'affichage).
- **Droits de lecture** : `IAgendaAccess.ResolveReadScopeAsync` (nouvelle méthode, distincte de `EnsureCanManageAsync` qui sert POL-154) : `secretary`, `reception`, `establishment_admin` lisent tous les praticiens de l'établissement ou ceux demandés (chacun doit être praticien actif de l'établissement, sinon `404`) ; `practitioner` et `replacement` : leur agenda seulement (confrère de l'établissement : `403` `appointment.agenda_not_allowed`, praticien étranger : `404`, jugé avant le `403`) ; autre rôle : `403`. Pour son propre agenda aucune vérification d'appartenance n'est faite (un remplaçant n'a pas le rôle `practitioner` dans la projection).
- **Prochaine disponibilité** (D8) : `NextAvailabilityCalculator` (domaine, pur : recherche par fenêtres de sept jours, premier créneau libre réservable en ligne par site, tous actes réservables en ligne confondus), `NextAvailabilityRecalculator` (`INextAvailabilityRecalculator` : `RecomputeAsync`, `TryRecomputeAsync`, `RecomputeEstablishmentAsync`, `RecomputeEverywhereAsync`). Il compare la valeur calculée à la dernière publiée (`NextAvailabilities`, **table créée par `AddAgenda`, aucune nouvelle migration**) ; si elle change, il met à jour la ligne et écrit `appointment.slots-changed` par `IOutboxWriter` (jamais `IMessagePublisher`), dans le même enregistrement ; sans valeur ni ligne, rien n'est publié ; une valeur qui disparaît publie `NextAvailableAt = null`. Déclencheurs : création, modification, suppression de plage, blocage, levée (après l'enregistrement, variante `TryRecomputeAsync` qui journalise et avale l'erreur : une écriture déjà enregistrée n'échoue pas parce que le recalcul échoue) ; consommateurs de `staff.act-changed`, `staff.membership-changed` (praticien), `directory.establishment-settings-changed` et `directory.site-changed` (établissement entier), `staff.professional-suspended` (tous les établissements du praticien, lus par la vue système des plages) ; ces recalculs-là propagent l'erreur (rejeu par le courtier). `staff.professional-profile-changed` ne touche pas la disponibilité : aucun recalcul.
- **Tâche horaire** : `NextAvailabilityHostedService` (`BackgroundService`, `PeriodicTimer` d'une heure, `RunOnceAsync` appelable) enregistrée par `AddInfrastructureServices`, désactivable par `Agenda:NextAvailability:Enabled=false` (même modèle que `Patient:AccountDeletion:Enabled` ; les hôtes de test des classes d'intégration l'ont désactivée). Chaque couple (établissement, praticien) qui a au moins une plage (lu par la vue système des plages, nouvelle méthode `ListProfessionalEstablishmentsAsync` : mêmes colonnes) est traité dans sa portée de services, **sous le contexte de son établissement** posé avant la résolution du `DbContext`, par `NextAvailabilityRefresher` et `INextAvailabilityGate` (`NextAvailabilityGate`) : stratégie de reprise + transaction + `SELECT … FOR UPDATE SKIP LOCKED` sur les lignes `NextAvailabilities` du praticien (comme l'anonymisation de Patient) ; lignes existantes et toutes verrouillées : praticien ignoré ; aucune ligne : le travail s'exécute (l'index unique praticien-site protège d'une double création).
- **Gateway** (D13) : routes `slots-v1` (`GET /api/v1/slots`, **anonyme**, GET seulement), `slots-block-v1` (`/api/v1/slots/block/{**catch-all}` : `POST` et `DELETE`, protégé), `agenda-v1` (`/api/v1/agenda`), `availability-rules-v1` (`/api/v1/availability-rules/{**catch-all}`), toutes vers `appointment-api` ; `NotYetRouted` réduite au webhook de paiement. Les routes anonymes sont soumises à la limitation de débit par IP de la Gateway comme `directory-search` (test ajouté : 429 au-delà du plafond). Cohérence avec Appointment : `GET /slots` porte `[AllowAnonymous]` côté service et la route est `anonymous` côté Gateway ; `AnonymousRoutesContractTests` passe sans exception pour `listAvailableSlots`.
- **E2E** (`Healthy.E2E`, `GatewayE2ETests`) : `/api/v1/slots?...` ajouté au cas anonyme existant (jamais `401`, jamais `5xx`) ; `Gateway_ListAvailableSlots_WithoutToken_…` (praticien inconnu : `200` et liste vide ; requête mal formée : `400` `appointment.invalid_slot_query`) ; `Gateway_AgendaAndAvailabilityRules_WithoutToken_AreRefusedWith401` (mode Keycloak). **Ces tests ne sont pas ignorés** : comme les autres de `GatewayE2ETests`, ils s'exécutent contre la pile complète (job `e2e` de la CI ; `dotnet test Healthy.E2E/Healthy.E2E.slnx` avec la pile démarrée). **Non exécutés ici** (pas de pile). Le parcours complet CT-15-017 et le `Seed` étendu restent à la Task 10.

**Décisions et écarts**
1. **Deux enregistrements par écriture de l'agenda** : la plage (ou le blocage) est enregistrée, puis le recalcul lit la base et enregistre la valeur publiée avec l'événement. Une seule transaction exigerait que le calcul voie l'état non enregistré (la base ne le voit pas) ou une transaction utilisateur, que la stratégie de reprise (`EnableRetryOnFailure`) ne permet qu'en l'enveloppant, ce que les handlers n'ont pas. Conséquence : si le second enregistrement échoue, la valeur reste fausse jusqu'à la tâche horaire (qui l'a prévu : D8). L'événement et la ligne publiée, eux, sont bien dans la même transaction.
2. **La tâche horaire recalcule tous les couples (établissement, praticien) qui ont des plages**, pas seulement ceux dont la valeur est « échue » : une valeur nulle peut devenir non nulle sans événement (un créneau entre dans l'horizon), ce qu'un filtre sur les valeurs passées ne verrait pas. Le coût est le calcul seul ; rien n'est publié si la valeur est inchangée (prouvé en intégration : deux passages, un seul événement).
3. **Droits par `IAgendaAccess`, non `IAccessGuard`** (déjà consigné pour la Task 5, décision 2) : `IsOwnAgenda` ignore `secretary` et répond `404` au lieu du `403` du contrat.
4. **`AgendaArchitectureTests`** : la liste des classes d'Application autorisées à dépendre de `ProfessionalState` est élargie d'un motif (`NextAvailability`) ; le recalcul lit l'état de suspension. La règle (jamais exposée par l'API, jamais lue hors de ces classes) est inchangée.
5. **Tests Application existants adaptés, non affaiblis** : les constructeurs des cinq handlers de commande et des cinq consommateurs reçoivent le recalculateur (`AgendaWorld.Recalculator`, avec sa propre unité de travail pour que `UnitOfWork.Saves` des assertions existantes reste celui du handler testé).
6. **Tests écrits après le code** (écart au principe « test rouge d'abord ») pour le domaine, le recalculateur, `getAgenda`, la Gateway et l'intégration : la Gateway en particulier a reçu ses routes avant ses tests. Aucun rouge préalable n'a été prouvé. Le seul rouge observé est celui de la passe WSL (voir ci-dessous), causé par les tests eux-mêmes.
7. **Interlocuteur de Directory** : la chaîne complète Appointment vers Directory (plage créée, `next_available_at` mis à jour, tri et « disponible avant ») n'est pas rejouée ici : Directory est prouvé à l'itération 14 avec l'événement publié par le test, et Appointment publie désormais ce même type (`SlotsChangedIntegrationEvent`, mêmes options JSON) à travers le courtier, reçu et désérialisé par le test d'aller-retour. Le bout en bout réel est dans CT-15-012 et CT-15-017 de la Task 10 (E2E).
8. **Pas de nouvelle migration** : `next_availabilities` (créée par `AddAgenda`) suffit (index unique praticien-site, RLS).

**Aller-retour RabbitMQ** (`AgendaBrokerRoundTripTests`, limite n° 9 du point d'arrêt 2 reprise) : exchange unique, files des consommateurs pré-déclarées avec les arguments de l'hôte ; `directory.site-changed`, `staff.membership-changed`, `staff.act-changed` et `directory.establishment-settings-changed` publiés sur le courtier construisent les projections ; une plage créée par l'API fait publier `appointment.slots-changed` par l'outbox puis le processeur, reçu sur une file sonde (`NextAvailableAt` du lundi 08:00, établissement dans l'enveloppe) ; un `staff.act-changed` « non réservable en ligne » venu du courtier fait republier la valeur nulle. `IntegrationCollection` d'Appointment reçoit désormais `RabbitMqFixture` (conteneur démarré une fois pour la collection) ; la fabrique `AgendaApiFactory` accepte un courtier et un exchange.

### Mesures (D14, CT-15-019), passe WSL

| Mesure | Résultat |
| --- | --- |
| Créneaux, 7 jours, deux établissements, 15 mesures, HTTP en mémoire compris | médiane **30, 24 puis 13 ms** (max 41 ms), cible 100 ms côté service |
| Agenda, 10 praticiens, 31 jours, 460 occurrences de plages, 40 blocages, 20 000 périodes occupées, 15 mesures, HTTP en mémoire compris | médiane **20, 15 puis 11 ms** (max 38 ms), cible 300 ms |

`EXPLAIN (ANALYZE, BUFFERS)` des requêtes de périodes occupées (jeu ci-dessus, 2 000 périodes occupées et 20 blocages par praticien) :
- **Blocages de l'agenda** (`healthy_app`, sous la RLS ; 10 praticiens, 31 jours) : `Index Scan using "IX_Slots_EstablishmentId"` puis filtre sur l'état, la période et les praticiens (`Rows Removed by Filter: 20160`), 366 tampons, **5,2 ms**. Le plan lit toutes les périodes de l'établissement : correct à cette taille, croissant avec le volume. Piste **non réalisée** (migration) : un index partiel `("EstablishmentId", "Start") WHERE "State" = 'blocked'` si le volume de périodes occupées d'un établissement devient élevé (itération 16 et suivantes).
- **Périodes occupées d'un praticien sur 8 jours** (`healthy_appointment_system`, vue `professional_occupied_periods`) : `Bitmap Index Scan on "IX_Slots_ProfessionalId_Start"` (borne `Start <` seulement, 1 200 lignes lues, 1 103 écartées par le filtre sur `End`), 30 tampons, **0,4 ms**. L'index GiST de la contrainte d'exclusion n'est pas utilisé : la requête est écrite avec `Start < to AND from < End` et non avec l'opérateur `&&` sur `tstzrange("Start","End",'[)')`. À ce volume sans effet ; à réexaminer si le nombre de périodes passées d'un praticien grossit (réécriture en `&&` sur la vue, sans migration).

### Corrections après la première passe d'intégration WSL du point d'arrêt 3

La première passe (60 sur 64 ; la troisième et dernière : 64 sur 64) a montré quatre échecs, **tous dus à mes tests**, aucun au code : (1) le helper `NextMonday()` des nouveaux tests ajoutait toujours 7 jours, alors que le premier lundi à venir est à 1 à 7 jours : l'attendu (`lundi + 7 jours`) ne correspondait pas à la première disponibilité réelle (un mardi, le lundi suivant est à J+6) ; remplacé par « premier lundi à venir » ; (2) la deuxième passe a révélé un test dépendant du jour (une plage du mardi précède le lundi quand on exécute le test un mardi) : remplacée par une plage de l'après-midi du même lundi. L'hôte des anciens tests d'API démarrait aussi la tâche horaire (erreurs de connexion journalisées vers `localhost:5432`) : désactivée dans `AppointmentApiFactory`.

### Décisions de l'utilisateur au point d'arrêt 3 (22/12/2026)

1. **Deux enregistrements par écriture de l'agenda** (plage ou blocage, puis recalcul de la prochaine disponibilité et événement dans la même transaction) : retenu ; un échec du recalcul ne fait pas échouer l'écriture, la tâche horaire rattrape.
2. **Recalcul horaire de tous les couples (établissement, praticien) ayant des plages**, publication seulement au changement : retenu (l'horizon avance, une valeur nulle peut devenir non nulle sans événement).
3. **Aller-retour jusqu'à Directory** (tri et filtre de la recherche par `next_available_at`) : vérifié de bout en bout à la Task 10 (CT-15-012, CT-15-017) ; la publication par outbox et courtier est prouvée ici.
4. **Index partiel sur les périodes bloquées** : non réalisé (agenda d'un mois en 11 ms) ; reporté à l'itération 19 (performance).

### Correction trouvée par la pile complète du point d'arrêt 3 (22/12/2026)

La construction de l'image des migrations (`docker/migrations/Dockerfile`) échouait pour Appointment : « More than one DbContext was found ». Appointment a, depuis le point d'arrêt 2, un second contexte en lecture seule (`AppointmentSystemDbContext`, vues système, D5), comme Directory à l'itération 12. Le test rouge est la construction de l'image (job `e2e`, et `images` à la publication). Correction : `--context ${s}DbContext` pour Directory et Appointment dans le Dockerfile, `--context AppointmentDbContext` dans la commande de migration d'Appointment de `docs/RUNBOOKS.md`. Défaut introduit au point d'arrêt 2 (commit `632d5cb`), corrigé dans le lot du point d'arrêt 3.

## Point d'arrêt 4 (tâches 7 à 10)

### Contrat complété au point d'arrêt 4 : `getAgendaResources` (décision de l'utilisateur, 22/12/2026)

Le fork web a constaté que les écrans « Disponibilités » et « Agenda » ne peuvent lire ni les sites, ni les praticiens (nom affiché), ni les actes de l'établissement actif : `listSites`, `listMembers` et `listActs` sont réservés à d'autres politiques (POL-111, POL-141) que `practitioner`, `secretary` et `reception` n'ont pas. Décision de l'utilisateur : **route dédiée servie par Appointment**.

- **Contrat d'abord** : `GET /api/v1/agenda/resources` (`getAgendaResources`, tag Agenda, `x-service: Appointment`, POL-153, `x-abac: active-establishment, own-agenda`), schémas `AgendaResources`, `AgendaSite`, `AgendaPractitioner`, `AgendaAct` (ni tarif, ni e-mail, ni rôle) ; sécurité § 4 : `getAgendaResources` ajouté à POL-153. Aucune table nouvelle (projections existantes `Sites`, `EstablishmentPractitioners` + `ProfessionalStates`, `Acts`), donc pas de modification du DAT § 7.
- **Portée** : établissement actif, sous la RLS ; `practitioner` et `replacement` reçoivent eux-mêmes et leurs actes, `secretary`, `reception` et `establishment_admin` tout l'établissement ; `professionalId` facultatif (`403` `appointment.agenda_not_allowed` pour un confrère, `404` `appointment.professional_not_found` hors établissement, `400` `appointment.invalid_agenda_query` si mal formé). Sites actifs seulement, praticiens actifs et non suspendus, actes non supprimés.
- **Code** : `GetAgendaResourcesQuery` / `Handler` / `Validator` (droits par `IAgendaAccess.ResolveReadScopeAsync`, comme `getAgenda`), `AgendaController.GetResources`, quatre méthodes de lecture ajoutées à `IAgendaRepository` (actes de plusieurs praticiens ou de tout l'établissement, appartenances, sites, états de professionnels). **Gateway** : route `agenda-resources-v1` (chemin exact, protégée) ; la route `agenda-v1` garde son chemin exact.
- **Tests** : `GetAgendaResourcesQueryHandlerTests` (7 : portée par rôle, filtre sur un praticien, sites inactifs, praticien suspendu et acte supprimé exclus, autre établissement, rôle sans droit), `AgendaControllerTests` (3 nouveaux), `PlatformRoutingTests` (chemin routé vers `appointment-api`, route protégée), intégration WSL `Given_TwoEstablishments_When_ReadingTheAgendaResources_...` (rôles, `404` hors établissement, `400`, `401`, aucun site de l'autre établissement dans la réponse) : **vert (1 sur 1)**. `ContractCoverageTests` était rouge avant l'ajout au contrat (route exposée absente de `openapi.yaml`), puis vert. Pour le reste (handler, contrôleur, Gateway, intégration), **les tests ont été écrits en même temps que le code** : aucun rouge préalable prouvé.
- **Clients régénérés** (Angular et Kiota) ; seuls les fichiers attendus changent (hors fins de ligne).
- **Écart au plan** : le contrat est complété au point d'arrêt 4 (le plan prévoyait un contrat figé à la Task 3) ; consigné dans l'Historique du plan.

### Tâche 7 : portail pro, Disponibilités et Agenda (D9)

**Livré** : composants partagés `AgendaDay` (plages, blocages en pointillés avec le mot « Blocage », rendez-vous avec statut en couleur, icône et mot) et `SlotPicker` dans `shared/ui` ; fonctionnalité `agenda` du portail pro (Disponibilités : plages par jour, site, actes, « réservable en ligne », validité, création, modification, suppression, `409` affiché depuis `conflicts`, blocages listés, ajout et levée, refus RG-045 avec la liste des rendez-vous ; Agenda : jour, semaine, mois dans une fenêtre de 42 jours au plus, filtres praticien et site). Droits : praticien limité au sien, secrétariat et administration choisissent le praticien, `reception` en lecture seule (redirigé de `/agenda/availability`), `replacement` lit son agenda seulement. Sites, praticiens et actes lus par `getAgendaResources` (voir ci-dessus). `errors.appointment.*` (11 codes), `fr` et `en` complets, aucune couleur en dur, `Idempotency-Key` par l'intercepteur existant.

**Écarts** : la liste des blocages vient de `getAgenda` sur les 42 prochains jours (pas de route de liste dédiée) ; les heures d'un blocage saisies sont lues en UTC (Abidjan = UTC+0) ; test `Given_NoAgendaYet_...` de la fiche patient remplacé par 14 tests de créneaux (clé `directory.professional.noSlots` supprimée) ; tests des écrans et de `AgendaScope` écrits en même temps que le code (pas de rouge préalable prouvé), ceux des composants partagés d'abord.

### Tâche 8 : créneaux sur les fiches patients (D10)

- **Web patient** : acte choisi (liste si plusieurs, automatique si un seul), 7 jours ou 3 en « données réduites », hors connexion sans appel ni créneau conservé, « Réservation disponible prochainement » au choix d'un créneau.
- **Application Patient** : `IAvailabilityApi` / `AvailabilityApi` (seuls les créneaux `free` gardés), `SlotPickerViewModel` (7 ou 3 jours, fenêtre à partir de minuit d'Abidjan, aucune méthode de réservation, aucun cache : le constructeur n'accepte aucun `IDirectoryCache`), `SlotPickerView` MAUI (rôles `Hy…`, cibles de 44 points), section « Créneaux » de `ProfessionalPage`, textes `fr` et `en`.
- **Écart** : `PublicAct` n'expose pas `onlineBooking` ; la fiche propose tous les actes publiés (supposés réservables en ligne). À confirmer côté contrat (point à décider).

### Tâche 9 : Seneya Pro, connexion et agenda en lecture (D12)

- **Keycloak** : `healthy-pro-mobile` vérifié **sans modification** dans `docker/keycloak/` et `deploy/k8s/base/keycloak/` (public, PKCE S256, redirection `ci.healthy.seneya.pro://callback`, aucun secret, aucun `offline_access`) ; test de garde dans `Healthy.Mobile.ArchitectureTests`. `build-recette-realms.py --check` : rc 0. Pas de test d'intégration contre Keycloak : cas manuel CT-15-021.
- **Core** : `SessionPolicy.Decide(session, now, maxAge)` mutualisée (Patient 90 jours inchangé, Pro 12 heures), `ActiveEstablishmentService` et `ActiveEstablishmentHandler` (`X-Establishment-Id` sur chaque appel, claim `establishments`, choix mémorisé), `AgendaViewModel` en lecture seule (praticien et remplaçant : leur agenda ; secrétariat : choix du praticien par `getAgendaResources`), cache daté « Données du <date> » (un agenda par établissement), `EstablishmentChoiceViewModel`, `AgendaItemStyles` (9 statuts, icônes distinctes).
- **UI et Pro** : `AgendaDayView`, connexion OIDC (TOTP par la page Keycloak), biométrie, choix de l'établissement, onglets Agenda (jour, semaine) et Compte ; trafic en clair en Debug seulement, **APK Release sans `network_security_config` ni `usesCleartextTraffic`** (contrôle `aapt2`, comme le job `mobile`).
- **Écarts** : classes d'authentification **copiées** dans `Healthy.Mobile.Pro/Authentication/` (mutualiser dans UI aurait embarqué les bibliothèques d'authentification dans les deux applications) ; règle d'architecture D13 « Pro n'embarque aucune bibliothèque d'authentification » **remplacée** (seul test existant modifié, D12 la remplace) ; noms d'établissement lus à la fiche publique (le claim ne porte que des identifiants ; fiche non publiée : 8 premiers caractères de l'identifiant) ; contrôles MAUI et pages vérifiés par la compilation et une revue visuelle manuelle seulement ; codepoints d'icônes Material choisis à la main (à vérifier sur appareil) ; `ErrorCatalogSyncTests` impose que les `.resx` de Core recopient `errors` du web : à resynchroniser si le web change ces textes. Taille des APK (budget 40 Mo, avertissement seulement) : Patient 48,8 Mo, Pro 33,4 Mo.

### Tâche 10 : jeu de recette et E2E (D11), étapes 1 et 2

**Livré** : volet agenda du jeu `Seed` (`RecetteSeeder.Agenda.cs`), par l'API de la Gateway, idempotent : acte de 45 min (praticien 1, aux côtés de l'acte de 30 min), 5 plages (praticien 3 sur deux établissements en plages adjacentes le lundi 08:00-12:00 / 12:00-17:00, praticien 1 le mercredi, praticien 7 le jeudi, praticien 2 le mardi non réservable en ligne), praticien 6 sans plage, un blocage du praticien 1 (mercredi 10:00-11:00, à J+14 au moins), quatre comptes d'établissement 1 : `seed.secretary`, `seed.reception`, `seed.estadmin`, `seed.replacement` (`@recette.seneya.local`, mot de passe `seed-pro-password-1`, `E2E__SeedProPassword`). Les appels qui dépendent des projections d'Appointment sont repris jusqu'à 90 s ; les attentes sur Directory sont bornées par sondage (`SeedWait`).
**Tests** : `AgendaSeedTests` (catégorie `Seed`, 2 tests : créneaux et durées, blocage, tri par disponibilité, `availableBefore` strict, droits des comptes), `AgendaDataSetTests` (3, sans pile), `AgendaJourneyE2ETests` (CT-15-017, non ignoré, job `e2e` : plage, chevauchement `409`, créneaux, tri, filtre, blocage, levée ; US-020 c2 et US-022 c2 de bout en bout). Lancement : voir `docs/RUNBOOKS.md` (« Volet agenda du jeu de recette »).
**Écarts** : **aucun test E2E ou Seed n'a été exécuté** (pile complète à lancer par l'utilisateur sous WSL), donc attentes écrites d'après le code et jamais observées ; trois hypothèses à confirmer à la première exécution (400 et 404 de création de plage dus aux projections asynchrones, claim `practitioner` du créateur d'un cabinet, `DELETE` d'une plage inconnue en `404` pour `secretary` et `establishment_admin`) ; blocage daté (recréé si son mercredi est passé) ; `RecetteSeedTests` et `AgendaSeedTests` rejouent chacun le jeu complet.

## Validations du point d'arrêt 4

| Commande | Résultat |
| --- | --- |
| `dotnet test Healthy.Appointment/Healthy.Appointment.slnx --filter "Category!=Integration"` | vert (Domain 119, Application 227, Infrastructure 43, Architecture 17, Api 46) |
| `dotnet test Healthy.Gateway/Healthy.Gateway.slnx --filter "Category!=Integration"` | 88 sur 88 |
| Intégration WSL, `AgendaResources` | 1 sur 1 (la suite complète d'Appointment n'a pas été rejouée à ce point d'arrêt) |
| `npx ng lint` | propre |
| `npx ng test --coverage` shared / pro-portal / patient-web / backoffice | 328 / 393 / 360 / 353, seuils d'`angular.json` respectés |
| `npx ng build` pro-portal, patient-web, backoffice | réussis |
| `dotnet test` Mobile Core.Tests / ArchitectureTests | 435 sur 435 / 35 sur 35 |
| `dotnet format Healthy.Mobile/Healthy.Mobile.slnx --verify-no-changes` | propre |
| `dotnet build` Patient et Pro, `net10.0-android -c Release` | réussis (rapport du fork mobile ; contrôle d'absence de trafic en clair sur les deux APK) |
| `dotnet build Healthy.E2E/Healthy.E2E.slnx`, `dotnet format` | 0 avertissement, 0 erreur ; propre |
| `git status` | seuls les fichiers générés attendus (nouvelle route) changent |

## Décisions à faire valider (point d'arrêt 4)

1. `getAgendaResources` ajouté au contrat au PA4 (voir plus haut).
2. `PublicAct` sans `onlineBooking` : web et mobile proposent tous les actes publiés ; ajouter le champ au contrat ?
3. Authentification de Seneya Pro dupliquée plutôt que mutualisée, règle D13 remplacée.
4. Noms d'établissement de Seneya Pro lus à la fiche publique (fiche non publiée : identifiant tronqué).
5. Liste des blocages du portail pro tirée de `getAgenda` (pas de route de liste).

### Décisions de l'utilisateur du 22/12/2026 (fin du point d'arrêt 4) et lots A et B

Les décisions 1 à 5 « à faire valider » ci-dessus sont **acceptées** par l'utilisateur le 22/12/2026. Les décisions 2 et 3 sont **réalisées dans ce même point d'arrêt** (lots A et B) et remplacent les écarts correspondants des tâches 8 et 9. Les décisions 4 et 5 restent des limites assumées : noms d'établissement de Seneya Pro lus à la fiche publique (**repli sur les 8 premiers caractères de l'identifiant** si la fiche n'est pas publiée) ; blocages du portail pro tirés de `getAgenda` sur les 42 prochains jours (pas de route de liste).

**Lot A : `onlineBooking` sur `PublicAct` (D10)**
- **Aucune migration nouvelle** (écart à la consigne, qui en prévoyait une) : la colonne `OnlineBooking` de `PublicActs` existe depuis la migration `AddSearchProjection` (itération 14), alimentée par `staff.act-changed` ; le DAT § 7 la décrit déjà (`online_booking`). Il manquait l'exposition. `rebuild-search` recalcule depuis `PublicActs` : rien à renseigner ni à relancer après déploiement ; seul un environnement qui aurait perdu des `staff.act-changed` doit republier les actes (`republish-directory` de Staff), consigné dans `docs/RUNBOOKS.md`.
- Livré : `PublicAct.onlineBooking` au contrat (obligatoire), `PublicActResponse` et handler de la fiche praticien de Directory, clients Angular et Kiota régénérés, web patient et application Patient (`ActModel.OnlineBooking`, `SlotPickerViewModel`, boutons d'acte de `ProfessionalPage`) limités aux actes réservables en ligne.
- Tests : intégration Directory (acte non réservable exposé à `false`), 2 tests Vitest, 2 tests Core ; les deux constantes `ActModel` du test existant reçoivent `true` (adaptation, rien d'affaibli). Aucun rouge préalable observé (le test mobile ne compilait pas sans le champ).
- Validations : Directory hors intégration vert (Domain 101, Application 102, Infrastructure 32, Architecture 17, Api 36), intégration WSL 65 sur 65, `dotnet format` propre, `ng lint` propre, patient-web 362 sur 362 (seuils respectés) et build réussi. `ng test` de `shared` et `pro-portal` non relancés par le fork (seul patient-web lit `PublicAct`) : couverts par ma passe du point d'arrêt (328 et 393) avant ce lot, à reconfirmer par la CI.

**Lot B : authentification mobile mutualisée (D12)**
- Core interdit MAUI et les bibliothèques d'authentification (règle existante, inchangée) : l'authentification est donc écrite une seule fois dans **`Healthy.Mobile.UI/Authentication/`** (`OidcAuthenticationService`, `SecureStorageTokenStore`, `BiometricDeviceUnlock`, `WebAuthenticatorBrowser`, rendues `public`), utilisée par Patient et Pro avec leurs options propres (realm, client, redirection, durée de session 90 jours ou 12 heures). Les dossiers `Authentication/` de Patient et de Pro sont supprimés (il existait deux copies quasi identiques) ; les packages OidcClient et Biometric ne sont plus que dans UI ; chaque application garde sa `WebAuthenticationCallbackActivity`.
- Nouvelle option `HealthyAuthOptions.SessionStorageKey` : Patient garde `healthy.session` (valeur figée par un test : aucun patient déconnecté à la mise à jour), Pro `healthy.pro.session`.
- Règles d'architecture : seul UI embarque OidcClient et Biometric ; ni Patient ni Pro n'ont de dossier `Authentication`, n'implémentent `IAuthenticationService`, `ISecureTokenStore` ni `IDeviceUnlock`, ni n'appellent `OidcClient(`, `SecureStorage.Default`, `WebAuthenticator.Default`, `BiometricAuthenticationService`. Seul test existant adapté : la vérification des packages de Pro (`…Then_NoMap` : Duende et Plugin retirés de l'attendu, car portés par UI et couverts par la nouvelle règle ; « pas de Mapsui dans Pro » conservé). Rouge d'abord : 3 tests (clé de session, 2 règles).
- Cas manuel de non-régression Patient ajouté au cahier (Campagne mobile, étape 9).

**Validations rejouées en fin de point d'arrêt** (orchestrateur, pile complète) : E2E 55 sur 55 (dont `AgendaJourneyE2ETests`), Seed 4 sur 4 (`E2E__SeedEnabled=true`), intégration Appointment 65 sur 65, APK Release Patient 47 Mo et Pro 32 Mo compilés et sans trafic en clair (contrôle du job `mobile` rejoué). Fork lot B : Core.Tests 436, ArchitectureTests 38, `dotnet format` Mobile propre, builds Android Release Patient et Pro réussis, aapt2 OK ; fork lot A (avec ses ajouts) : Core.Tests 438, ArchitectureTests 38.

## Task 11, étape 1 : documentation et seuils de couverture (22/12/2026)

**Documentation alignée** : `CLAUDE.md` (puce « Agenda et disponibilités », commande de migration générique avec `--context <Service>DbContext`), `README.md` (Appointment, Gateway, Seneya Pro, migration d'Appointment avec `--context`), `Healthy.Appointment/README.md` (routes, rôle système, `Agenda:TimeZone`, `Agenda:NextAvailability:Enabled`, événements publiés et consommés), `Healthy.Mobile/README.md` (authentification mutualisée dans UI, clés de session), `docs/RUNBOOKS.md` (section « Agenda et disponibilités » : création du rôle `healthy_appointment_system` sur un volume ou un cluster déjà initialisé, rattrapage des sites, recalcul horaire, ligne sur `staff.act-changed` corrigée), catalogue (statuts « Réalisé » de `directory.site-changed`, de `appointment.slots-changed` et des consommateurs d'Appointment ; `ProfessionalStates` pour `staff.professional-suspended` et `staff.professional-profile-changed`), DAT § 7 (écarts 6 à 11 : verrou de session, noms PascalCase, clé de `establishment_practitioners`, deux vues système, lecture des périodes occupées, index partiel reporté), matrice (noms de tests réels, « bout en bout » pour US-020 c2, US-022 c2, US-023 c1), cahier (types, noms de tests, statuts « OK (CI) », prérequis de la campagne).

**Seuils de couverture** (cliquet, mesure comme la CI : `reportgenerator`, mêmes filtres, dans une copie isolée du dépôt car un testhost concurrent verrouillait les DLL de l'arbre commun et faussait la mesure d'Appointment) :

| Solution | Mesure | Seuil avant | Seuil après |
| --- | --- | --- | --- |
| Appointment | 90,1 % (2 272 lignes sur 2 522) ; **93,6 % (2 391 sur 2 554) après les corrections de la revue de fin 1** | 93 | 93 (inchangé, marge de 0,6 point) |
| Directory | 77,5 % | 77 | 77 |
| Gateway | 89,2 % | 88 | **89** |
| Shared | 70,09 % | 60 | **70** (marge de 0,09 point) |
| Mobile.Core | 97,1 % (2 786 sur 2 868) ; **98,4 % (2 828 sur 2 873) après les corrections de la revue de fin 1** | 98 | 98 (inchangé, marge de 0,4 point) |
| Web `backoffice` (`angular.json`) | lignes 91,67 %, branches 79,05 % | 91 / 77 | 91 / **79** |
| Web `shared` | lignes 99,25 %, branches 94,64 % | 99 / 94 | inchangés |
| Web `patient-web` | lignes 99,35 %, branches 100 % | 98 / 100 | **99** / 100 |
| Web `pro-portal` | lignes 99,6 %, branches 100 % | 98 / 100 | **99** / 100 |

Cause de la baisse d'Appointment : `AgendaRepository`, `NextAvailabilityGate`, `ProfessionalLock` et `ProfessionalWindowsReader` (SQL, verrous, vues système) ne sont exercés que par les tests d'intégration, ainsi que des branches des contrôleurs de plages et de blocages ; même situation que Patient à l'itération 14. Mobile.Core : le code d'agenda et d'établissement actif ajouté à la Task 9 n'est pas entièrement couvert. **Aucun seuil n'est baissé.**

## Corrections de la revue de fin 1 (22/12/2026)

Revue : [iteration-15-fin-revue-1.md](../revues/iteration-15-fin-revue-1.md) (REV-15-001 à 007 ; REV-15-008 corrigé par la Task 11 étape 1). Chaque correction a commencé par un test rouge, sauf REV-15-002 (texte SQL et documentation) et la couverture. Les tests d'intégration sont écrits et exécutés sous WSL (voir les validations plus bas).

### REV-15-001 (Majeur) : plages d'une appartenance révoquée

- **Cause** : `MembershipChangedIntegrationEventHandler` ne mettait à jour que la projection ; les plages et les blocages du praticien restaient dans la vue système et bloquaient en `409` ses nouvelles plages ailleurs (RG-033), sans que personne puisse les supprimer (`404` faute d'appartenance active).
- **Décision de l'utilisateur (22/12/2026)** : à la révocation, supprimer les plages **et** les blocages du praticien dans cet établissement, puis recalculer ; une suspension ne supprime rien.
- **Correction** : après application de l'événement, si le professionnel n'a plus d'appartenance **active de praticien** dans l'établissement (statut `revoked` ou `expired`, ou rôle `practitioner` retiré ; vérifié sur toutes ses appartenances de l'établissement par `IsActivePractitioner`), le consommateur supprime ses plages (`ListRulesAsync`, `RemoveRule`) et ses blocages (nouvelle méthode `IAgendaRepository.ListAllBlocksAsync`, passés et futurs, état `blocked` seulement ; les périodes réservées ou retenues, qui n'existent pas avant l'itération 16, ne sont jamais supprimées ici), enregistre, puis recalcule (publication par outbox seulement si la valeur change). Le rejeu et l'événement plus ancien sont sans effet. Règle reportée dans le catalogue (`staff.membership-changed`), le runbook (section « Agenda et disponibilités ») et le cahier (CT-15-014).
- **Tests** : `ProjectionConsumersTests` (révoqué et expiré : plages et blocages de l'établissement supprimés, ceux de l'autre établissement et d'un autre praticien intacts, rejeu sans effet ; rôle praticien retiré ; appartenance active : rien ; suspension : rien) ; intégration `AgendaApiTests.Given_ARevokedMembershipInOneEstablishment_When_CreatingTheSameHoursInAnother_Then_AcceptedAndTheOtherEstablishmentIsUntouched` (409 avant la révocation, 201 après, liste des plages et agenda du secrétariat de A sans le praticien, plages de B intactes).
- **Fichiers** : `MembershipChangedIntegrationEventHandler.cs`, `IAgendaRepository.cs`, `AgendaRepository.cs`, `AgendaFakes.cs`, `ProjectionConsumersTests.cs`, `AgendaApiTests.cs`, catalogue, `RUNBOOKS.md`, cahier.

### REV-15-002 (Majeur) : rôle système absent

- **Cause** : le bloc `DO` de `AddAgenda` sautait sans bruit les `GRANT` et les deux politiques quand le rôle n'existait pas.
- **Correction** : branche `ELSE RAISE WARNING 'healthy_appointment_system is missing: system grants skipped (see docs/RUNBOOKS.md, section Agenda)'`. **Modification en place de la migration commitée `AddAgenda`** : indispensable ici, car un avertissement n'a de sens que dans la migration qui saute les droits (une nouvelle migration idempotente n'aurait pu avertir qu'après coup et aurait dupliqué les politiques) ; la migration n'est appliquée que sur des postes de développement et sur la recette future, et l'itération n'est pas fusionnée (précédent du point d'arrêt 2) ; EF ne compare pas le contenu d'une migration appliquée, donc aucune action sur les bases déjà migrées (leur rattrapage est dans le runbook). Runbook : la procédure écrite à la Task 11 (ordre rôle, Secret, migrations ; SQL de rattrapage ; contrôle) est conservée et complétée par la recherche de l'avertissement dans le journal du Job `migrations`. Le prérequis de la campagne k3s (cahier, « Prérequis », point 1) la référence déjà.
- **Test** : `AgendaModelAndMigrationTests` vérifie la présence du `RAISE WARNING`.
- **Fichiers** : `20261221183322_AddAgenda.cs`, `AgendaModelAndMigrationTests.cs`, `RUNBOOKS.md`. **Non joué** : la procédure sur le cluster k3s (campagne, étape 2 de la Task 11).

### REV-15-003 : valeur publiée jamais corrigée après suppression de la dernière plage

- **Cause** : la tâche horaire ne parcourait que les couples de la vue des plages.
- **Correction** : `NextAvailabilityHostedService.RunOnceAsync` ajoute, pour chaque établissement connu de la vue, les praticiens qui ont une valeur publiée non nulle (`IAgendaRepository.ListProfessionalsWithPublishedValueAsync`, lue sous le contexte de l'établissement, donc sous RLS et sans nouveau droit du rôle système, par `NextAvailabilityRefresher.ListPublishedAsync`) ; un échec de cette lecture est journalisé et n'arrête pas la passe. **Limite** : un établissement qui n'a plus aucune plage n'est plus connu du rôle système, la reprise n'a pas lieu (limite 12).
- **Tests** : `NextAvailabilityHostedServiceTests` (praticien sans plage repris, échec de la lecture sans effet sur les autres, démarrage du service, échec de la première passe) ; intégration `AgendaReadAndAvailabilityTests.Given_AStoredValueWithoutAnyRule_When_TheHourlyTaskRuns_Then_NullIsPublished` (un collègue garde une plage dans l'établissement).
- **Fichiers** : `NextAvailabilityHostedService.cs`, `NextAvailabilityRefresher.cs`, `IAgendaRepository.cs`, `AgendaRepository.cs`, tests, runbook.

### REV-15-004 : motif de blocage de plus de 500 caractères

- **Constat nuancé** : `BlockSlotsCommandValidator` (`MaximumLength(500)`, motif non rogné) renvoyait déjà `400` `common.validation`, pas un `500` ; mais ce code diffère de `appointment.invalid_block` que promet le contrat pour un blocage invalide.
- **Correction (voie a, demandée par l'orchestrateur)** : la règle `MaximumLength(500)` est retirée du validateur ; `OccupiedSlot.CreateBlock` refuse un motif de plus de 500 caractères après `Trim` (`appointment.invalid_block`, constante `MaxReasonLength`), comme `to` avant `from` ; `BlockInput.reason` porte `maxLength: 500` au contrat. Clients : Angular inchangé ; Kiota : `kiota-lock.json` et `SlotsRequestBuilder.cs` (description de REV-15-005), repassés en LF (le script PowerShell écrit du CRLF sous Windows, la CI Linux du LF).
- **Tests** : Domain `Given_TooLongReason_When_CreatingABlock_Then_InvalidBlock` ; Application `Given_ReasonOver500Characters_When_Blocked_Then_InvalidBlockFromTheDomain` ; intégration `Given_AReasonOf501Characters_When_Blocking_Then_400InvalidBlock`.
- **Fichiers** : `OccupiedSlot.cs`, `BlockSlotsCommandValidator.cs`, `AgendaDomainTests.cs`, `BlockHandlersTests.cs`, `AgendaApiTests.cs`, `openapi.yaml`, client Kiota.

### REV-15-005 : promesse « non publié » de `listAvailableSlots`

- **Correction (contrat et note alignés sur le code, aucun critère nouveau)** : la description de `listAvailableSlots` énumère les critères réellement appliqués (praticien inconnu, suspendu ou sans appartenance active de praticien ; acte inconnu, supprimé, d'un autre praticien ou non réservable en ligne) et dit qu'aucun critère de publication de la fiche n'est appliqué ; choix de forme 7 de la note corrigé. **Limite assumée à soumettre à l'utilisateur** : ajouter le critère demanderait une projection `directory.listing-changed` dans Appointment (limite 13).
- **Vérification** : `ContractCoverageTests` d'Appointment vert ; client Angular sans écart, Kiota : description seulement.
- **Fichiers** : `openapi.yaml`, cette note, client Kiota.

### REV-15-006 : `Idempotency-Key` sans test

- **Tests** : `AgendaControllersTests.Given_CreationActions_When_Reflected_Then_TheyCarryIdempotent` (`[Idempotent]` sur `AvailabilityRulesController.Create` et `SlotsController.Block`) ; intégration `AgendaApiTests.Given_NoIdempotencyKey_When_CreatingARuleOrABlock_Then_400` (`idempotency.key_required`). Noms reportés dans CT-15-015. Aucun changement de code : l'attribut était présent.

### REV-15-007 : motif des blocages en clair dans le cache mobile

- **Correction** : `AgendaViewModel` ne mémorise plus le libellé (motif) des blocages (le mot « Blocage » suffit hors connexion ; en ligne le motif reste affiché) ; `SessionService` lève `SessionCleared` chaque fois que la session locale est effacée (déconnexion, expiration à 12 heures au démarrage ou au déverrouillage, session révoquée) et `MauiProgram` de Pro y branche `IAgendaCache.Clear()`. Pas de chiffrement : le motif n'est pas stocké.
- **Tests** (Core) : `Given_ABlockWithAReason_When_Cached_Then_TheReasonIsNotStored`, `Given_ExpiredOrRevokedOrClosedSession_When_Cleared_Then_SessionClearedIsRaised`, `Given_AValidSession_When_Deciding_Then_SessionClearedIsNotRaised`. Le branchement de `MauiProgram` n'est couvert que par le build Release de Pro.
- **Fichiers** : `AgendaViewModel.cs`, `SessionService.cs`, `Healthy.Mobile.Pro/MauiProgram.cs`, tests.

### Couverture unitaire (bloquante en CI)

Mesure comme la CI (`dotnet test --collect:"XPlat Code Coverage"`, `reportgenerator` aux mêmes filtres, **dans une copie isolée du dépôt**) : Appointment **90,1 % avant, 93,6 % après** (2 391 lignes sur 2 554 ; seuil 93), Mobile.Core **97,1 % avant, 98,4 % après** (2 828 sur 2 873 ; seuil 98). **Aucune exclusion nouvelle, aucun seuil baissé.** Tests ajoutés : `AgendaRepositoryTests` (base InMemory : filtres, ordre, établissement actif, valeurs publiées), `AgendaControllersFlowTests` (plages et blocages : `201` avec `Location`, `200`, `204`, problèmes `404` et `409`), tests de la tâche horaire (démarrage, échec de passe), de `UpdateAvailabilityRuleCommandHandler` (refus, heures, site et acte invalides), des consommateurs de profil et de suspension (état créé, événement plus ancien) ; Mobile.Core : erreurs et statuts de `AgendaApi`, index de cache corrompu, `GoToToday`, praticien sans identité, enregistrement de `AddActiveEstablishment`. Les classes purement SQL (`NextAvailabilityGate`, `ProfessionalLock`, `ProfessionalWindowsReader`) restent couvertes par l'intégration seule.

### Validations des corrections

| Commande | Résultat |
| --- | --- |
| `dotnet test Healthy.Appointment/Healthy.Appointment.slnx --filter "Category!=Integration"` | Domain 120, Application 239, Infrastructure 51, Architecture 17, Api 54 : tout vert |
| `dotnet test Healthy.Gateway/Healthy.Gateway.slnx --filter "Category!=Integration"` | 88 sur 88 |
| `dotnet test Healthy.Mobile/tests/Healthy.Mobile.Core.Tests` / `Healthy.Mobile.ArchitectureTests` | 456 sur 456 / 38 sur 38 |
| Intégration Appointment sous WSL | 69 sur 69 (65 avant la revue ; 4 tests ajoutés) |
| `dotnet format` Appointment et Mobile (`--verify-no-changes`) | propre |
| `dotnet build Healthy.Mobile.Pro -f net10.0-android -c Release` + `aapt2` | 0 erreur ; APK Pro 33 Mo, aucune référence à `networkSecurityConfig` ni `usesCleartextTraffic` |
| Clients régénérés | Angular sans écart ; Kiota : `kiota-lock.json` et `SlotsRequestBuilder.cs` |

## État constaté (22/12/2026, avant la recette)

- **Tâches 1 à 10 faites**, points d'arrêt 1 à 4 validés et commités (`cd67684`) ; Task 11 étape 1 faite ; campagne manuelle (étape 2) non jouée.
- **Exécutions locales** : E2E 55 sur 55 (dont `AgendaJourneyE2ETests`), `Seed` 4 sur 4, intégration Appointment 65 sur 65 (69 sur 69 après les corrections de la revue de fin 1) et Directory 65 sur 65, tests unitaires des solutions touchées verts, APK Release Patient (47 Mo) et Pro (32 Mo) sans trafic en clair. **`ci-local.sh` complet non rejoué** à cette étape (revue de fin et CI de la PR à venir).
- **Critères d'acceptation** : 1 à 7 prouvés par les tests automatisés (volets manuels à la campagne) ; **critère 8** : couverture d'Appointment (93,6 %) et de Mobile.Core (98,4 %) remise au-dessus du cliquet par les corrections de la revue de fin 1 (mesure dans une copie isolée) ; CI de la PR non encore vue.

## Limites restantes

1. **APK Patient au-delà de 40 Mo** (47 à 49 Mo) : avertissement du job `mobile`, non bloquant jusqu'à l'itération 19 ; Pro à 32 Mo.
2. **`onlineBooking` des fiches par rebuild** : la valeur provient de `PublicActs` ; un environnement qui a perdu des `staff.act-changed` doit exécuter `republish-directory` (runbook).
3. **Noms d'établissement dans Seneya Pro** lus à la fiche publique ; fiche non publiée : 8 premiers caractères de l'identifiant.
4. **Paramètre `view` de `getAgenda`** accepté et ignoré (choix d'affichage).
5. **Index partiel des périodes bloquées** non réalisé, reporté à l'itération 19 (agenda d'un mois en 11 à 20 ms).
6. **Rendez-vous vides** dans l'agenda jusqu'à l'itération 16 ; US-039 c2 volet secrétariat renvoyé à l'itération 16 ; refus de blocage avec liste prouvé par des périodes posées par les tests.
7. **Directory sans modification ni désactivation de site** : `directory.site-changed` n'est publié qu'à la création et par `publish-sites` ; `Active` vaut toujours `true`.
8. **Tests écrits après le code** à plusieurs étapes (Tasks 4 à 10), aucun rouge préalable prouvé ; consigné aux sections concernées.
9. **Deux enregistrements par écriture de l'agenda** (décision du 22/12/2026) ; la tâche horaire rattrape un recalcul échoué.
10. **Clôture des itérations 13 et 14 (D17)** toujours à constater par l'utilisateur (CT-15-020).
11. **Couverture** : Appointment (93,6 %) et Mobile.Core (98,4 %) au-dessus du cliquet après la revue de fin 1 ; `NextAvailabilityGate`, `ProfessionalLock`, `ProfessionalWindowsReader` et `AppointmentUnitOfWork` ne sont toujours exercés que par les tests d'intégration (aucune exclusion de couverture ajoutée).
12. **Prochaine disponibilité sans plage** : la tâche horaire ne parcourt que les établissements qui ont encore au moins une plage (la vue système est la seule lecture hors RLS) ; une valeur publiée non nulle d'un praticien dont la dernière plage a disparu dans un établissement **sans aucune autre plage** n'est reprise que par un recalcul explicite (REV-15-003, limite **acceptée par l'utilisateur le 22/12/2026**).
13. **Publication de la fiche** : `listAvailableSlots` ne vérifie pas que la fiche du praticien ou de l'établissement est publiée (REV-15-005) ; le critère demanderait une projection `directory.listing-changed` dans Appointment. Limite **acceptée par l'utilisateur le 22/12/2026**, critère reporté à l'itération 16 (réservation).

## Décision de sortie proposée

L'itération 15 est **en recette**, non close. Conditions restantes : (1) campagne manuelle jouée par l'utilisateur (cluster k3s reconstruit avec le rôle `healthy_appointment_system`, téléphone en USB) et décision de recette ; (2) revue de fin d'itération traitée ; (3) couverture d'Appointment et de Mobile.Core au-dessus du cliquet (faite, voir plus haut) ; CI de la PR verte et `ci-local.sh` complet ; (4) D17 constatée (CT-14-023, CT-14-024 et CT-13-026 partie 1). La fusion de la PR n'est proposée qu'à ces conditions.

### CI locale de fin d'itération

`scripts/ci-local/ci-local-wsl.sh` construit désormais la pile complète deux images à la fois (`COMPOSE_BAKE=false`, `COMPOSE_PARALLEL_LIMIT`, défaut 2), puis la démarre : la machine virtuelle WSL du poste (7 Go) a gelé au point d'arrêt 3 quand toutes les images se construisaient en parallèle.

Résultat de `ci-local.sh` (22/12/2026, arbre de travail avec les corrections de revue) : tests unitaires et couverture des 11 solutions au-dessus des seuils (Appointment 93,6 %, Shared 70 %, Gateway 89,2 %, Directory 77,4 %, Mobile.Core au-dessus de 98 %), web (client, builds, tests, lint, couleurs, favicon), mobile (Core, architecture, format, APK Release Patient et Pro sans trafic en clair), k8s, gitleaks, semgrep, keycloak, intégration des 10 solutions (dont Appointment 69/69, Directory 65/65), pile complète et E2E 55/55 : verts. Trois écarts, traités : (1) `AnonymousRateLimitingTests` de la Gateway en échec sous la charge du run parallèle (fenêtre de débit écoulée, `502` au lieu de `429`), 88/88 rejoué seul ; (2) audit NuGet : avis `GHSA-r5w3-c3gf-w53h` (YamlDotNet < 18.1.2, publié le 02/12/2026, dépendance de test de `Healthy.Shared.Testing`) : **YamlDotNet passé de 18.1.0 à 18.1.2** dans `Directory.Packages.props` (accord de l'utilisateur), plus aucun paquet vulnérable dans les 12 solutions, tests de Shared et Gateway verts ; (3) contrôle du client Kiota : écart attendu tant que la description de `listAvailableSlots` (REV-15-005) n'est pas commitée (`SlotsRequestBuilder.cs`, `kiota-lock.json`).

## Retour de recette : appartenances absentes d'Appointment (23/12/2026)

**Constat** (mise en place du cluster de recette, jeu D11) : le jeu `Seed` échouait sur la lecture des plages du praticien (`RecetteSeeder.Agenda.cs`, attente de 90 s). La projection `EstablishmentPractitioners` d'Appointment ne contenait que 4 appartenances : celles créées **avant** le déploiement de l'itération 15 n'y parviennent jamais (la file `appointment.staff.membership-changed` n'existait pas), et `republish-directory` ne republiait que les professionnels et les actes, contrairement à ce qu'indiquait le runbook (« Rattrapage des sites »).

**Correctif** (accord de l'utilisateur, test rouge d'abord) : `RepublishDirectoryCommandHandler` republie aussi un `staff.membership-changed` par appartenance, sous le contexte de son établissement (appartenances sous RLS) ; le bilan `RepublishDirectoryResult` porte le nombre d'appartenances, affiché par la commande. Les autres consommateurs (Directory, Notification `establishment_admins`, synchronisation Keycloak de Staff) recalculent par clé, sans envoi : la republication est sans effet de bord. Test : `RepublishDirectoryTests.Given_ExistingMemberships_When_Republishing_Then_OneMembershipChangedPerMembershipIsInTheOutbox` (rouge à la compilation, puis vert) ; tests unitaires de la solution Staff verts, `dotnet format` sans écart. Runbook mis à jour (« Annuaire : projection de recherche », étape 1).

**Mise en place de la recette (23/12/2026)** : clé `HEALTHY_DB_APPOINTMENT_SYSTEM_PASSWORD` ajoutée à `deploy/secrets.recette.env` et au Secret, rôle `healthy_appointment_system` créé avant la migration, Job `migrations` recréé (un Job terminé n'est pas réappliqué), `AddAgenda` appliquée avec les politiques `system_read_*`. Incident d'exploitation : après un redémarrage interne du kubelet, k3s comptait 45,8 CPU réservés sur 12 (`OutOfcpu` pour tout nouveau pod) ; résolu par `sudo systemctl restart k3s` (utilisateur). Jeu D11 lancé par le client temporaire `healthy-e2e` (procédure de l'itération 14, client supprimé et absence vérifiée) ; le TOTP de `recette-admin` a été retiré pour la connexion par mot de passe du jeu (décision de l'utilisateur), à reconfigurer à la prochaine connexion interactive. Le praticien 2 du jeu, suspendu pendant CT-14-012 (étape 5) et jamais réactivé, a été réactivé par `verifyProfessional` (`recette-verifier`, décision de l'utilisateur) ; jeu `Seed` ensuite à 4 sur 4.

## Retour de recette : en-tête du portail pro trop chargé (23/12/2026)

**Constat** (utilisateur, premier retour de la campagne) : l'en-tête du portail pro aligne la navigation, le sélecteur d'établissement, le nom de l'utilisateur, le bouton de déconnexion et le sélecteur de langue ; il est trop chargé.

**Correctif** (portail pro seul, sur indication de l'utilisateur ; le composant partagé `app-account-menu` et le web patient sont inchangés) : nouveau composant `hy-user-menu` (`pro-portal/src/app/layout/user-menu/`), un bouton qui porte le nom de l'utilisateur (« Mon compte » sans session) et déroule un panneau regroupant l'identité (« Connecté : … », clé partagée `auth.signedInAs`), la langue et la déconnexion (ou la connexion sans session ; sans Keycloak, la langue seule). Motif de divulgation accessible : `aria-expanded`, `aria-controls`, libellé « Menu du compte », Échap referme et rend le focus au bouton, clic à l'extérieur referme ; cibles tactiles à la hauteur de la densité, rôles de couleur seulement. Le sélecteur d'établissement reste visible dans l'en-tête (contexte de travail). Le choix de la langue quitte la coque pour le menu : ses deux tests (`ShellComponent`, changement de langue et langue non prise en charge) ouvrent désormais le menu avant de choisir, sans assertion retirée ; le test de rendu de la coque vérifie l'absence de sélecteur directement dans l'en-tête. Tests : `UserMenuComponent` (11 cas, écrits avant le composant : rouge à la compilation, puis verts) ; portail pro 404 tests verts, couverture au-dessus des seuils (branches à 100 %), lint et contrôle des couleurs sans écart, build de production vert. Clés de traduction `shell.userMenu.account` et `shell.userMenu.toggle` (fr, en). Cahier de recette revu le même jour (libellés, comptes, TOTP, identifiants du jeu, points d'attention ; cas CT-15-023 ; anomalies ANO-15-001 et ANO-15-002).

## Retour de recette : aucun créneau visible sur la fiche d'un praticien (23/12/2026)

**Constat** (utilisateur, pas-à-pas « Créneaux sur la fiche », CT-15-005) : aucun créneau sur la fiche d'Aya Konaté. Les données sont justes : sa seule plage est le mercredi 08:00–12:00 et l'API renvoie bien les créneaux du mercredi 30/12. Mais la fiche n'affiche que les 7 jours à partir d'aujourd'hui (du mercredi 23 au mardi 29), sans moyen d'aller plus loin. Un mercredi à partir de 09:30 (délai minimal de 2 heures), la plage du jour est épuisée et le mercredi suivant est hors de la fenêtre. Un patient aurait le même problème avec tout praticien qui ne consulte qu'un jour par semaine (ANO-15-004).

**Décision** (option retenue par l'utilisateur, plutôt que de corriger seulement le cahier) : boutons « Jours précédents » et « Jours suivants » sur le sélecteur de créneaux, sur le web patient et dans l'application Patient. Aucun changement de contrat : `listAvailableSlots` accepte déjà une fenêtre `from`-`to` quelconque, de 31 jours au plus.

- La fenêtre avance ou recule du nombre de jours affichés : 7, ou 3 en « données réduites ».
- Elle ne recule pas avant aujourd'hui et n'avance pas au-delà de **180 jours**, l'horizon maximal d'un établissement (`EstablishmentSettings.bookingHorizonDays`). Le serveur applique ensuite l'horizon propre à l'établissement (RG-030) : au-delà, il ne renvoie aucun créneau. La fiche publique n'expose pas cet horizon ; le borner plus finement demanderait une évolution du contrat, jugée inutile.
- Changer d'acte ou de fiche ramène la fenêtre à aujourd'hui. Un déplacement efface le créneau choisi. Une fenêtre passée (page restée ouverte la veille) revient à aujourd'hui.
- **Web** : composant partagé `SlotPickerComponent` (entrées `canGoBack` et `canGoForward`, sorties `previousWindow` et `nextWindow` ; l'appelant garde les bornes et relit les créneaux) et `ProfessionalProfileComponent`.
- **Mobile** : `SlotPickerViewModel` (`WindowStart`, `CanGoBack`, `CanGoForward`, `MoveWindowAsync`, constante `MaxHorizonDays` : le test de contrat refuse tout membre qui contient « Book ») et `ProfessionalPage`. Le libellé de la fenêtre devient « Créneaux du … au … » dès qu'elle ne commence plus aujourd'hui.

**Tests** (rouges d'abord) : `slot-picker.component.spec.ts` (4 cas), `professional-profile.component.spec.ts` (6 cas, dont la borne des 180 jours et les données réduites), `SlotPickerViewModelTests` (7 cas). Validations : `shared` 332 tests, `patient-web` 368 tests, `ng lint` et build `patient-web` sans erreur ; `Healthy.Mobile.Core.Tests` 463 tests, `Healthy.Mobile.ArchitectureTests` 38 tests, `dotnet format --verify-no-changes` sans écart, build Android de l'application Patient réussi (40 avertissements, autant qu'avant la modification).

## Retour de recette : libellé « Praticien » superposé dans l'agenda (23/12/2026)

**Constat** (utilisateur, écran Agenda de la secrétaire, ANO-15-006) : le libellé « Praticien » de la liste s'affiche par-dessus l'option « Tous les praticiens ». La liste « Site », rendue plus tard (après la lecture des sites), est correcte.

**Cause** : pour une liste native (`matNativeControl`), Angular Material ne fait flotter le libellé que si la première option a un texte. Au premier rendu, la traduction de cette option n'est pas encore chargée, et le champ n'est pas recalculé une fois le texte arrivé.

**Correctif** : `floatLabel="always"`, la convention déjà suivie par la recherche du web patient et le back-office, sur les listes natives des écrans Agenda (praticien, site) et Disponibilités (praticien ; jour et site du formulaire de plage). Les autres listes natives du portail pro et du web patient ne sont pas touchées : aucun défaut n'y a été constaté.

**Sans test rouge** (règle 5, justification) : le défaut tient à l'ordre de chargement des traductions dans le navigateur. Les tests chargent les traductions avant le rendu, si bien que le libellé y flotte avec ou sans correctif ; et `floatLabel` n'est pas lisible dans le DOM. Le constat se fait à l'écran (CT-15-018). Validations : `pro-portal` 404 tests, lint et build sans erreur.

## Retour de recette : acte unique non nommé sur la fiche (23/12/2026)

**Constat** (utilisateur, pas-à-pas « Créneaux sur la fiche », étape 6, ANO-15-007) : sur la fiche de Serge Kacou, qui n'a qu'un acte réservable en ligne, l'acte est bien choisi d'office et ses créneaux sont lus, mais rien ne dit lequel : pas de liste (attendu, D10) et aucune mention.

**Correctif** (web patient) : mention « Acte : _libellé_ » (`directory.professional.singleAct`) au-dessus des jours quand un seul acte est réservable en ligne. L'application Patient n'est pas modifiée : elle affiche un bouton par acte, mis en évidence quand il est choisi, y compris pour un acte unique.

**Tests** (rouge d'abord) : `professional-profile.component.spec.ts`, acte unique nommé sans liste, aucune mention avec plusieurs actes. Validations : `patient-web` 370 tests, lint et build sans erreur.

## Retour de recette : plantage au choix d'un acte dans l'application (23/12/2026)

**Constat** (utilisateur, campagne mobile, CT-15-013, ANO-15-009) : l'application Patient plante dès qu'on choisit un acte sur la fiche d'un praticien. Trace (`adb logcat`) : `InvalidCastException` dans `LineHeightElement.OnLineHeightChanged`, au `set_Style` de `ProfessionalPage.RefreshSlots`.

**Cause** : le bouton choisi reçoit le style `HyButton`. Dans la charte, `HyButton` est le style **typographique** du libellé d'un bouton (`TargetType="Label"`, avec `LineHeight`) ; le bouton principal est le style **implicite** de `Button`. Appliquer à un `Button` un style de `Label` lève l'exception. La même erreur figurait à six endroits, tous introduits à l'itération 15 (`cd67684`) : `ProfessionalPage` (Patient), `SlotPickerView` (composant partagé, choix d'un créneau), et dans Seneya Pro `AccountPage` (choix d'établissement) et `AgendaPage` (vues Jour et Semaine, praticien). La règle `MauiXamlRuntimeTests` (ANO-11-001) ne contrôlait que le XAML ; les tests du ViewModel ne chargent pas les styles.

**Correctif** : `ButtonStyles.Selection(bool chosen)` (`Healthy.Mobile.UI/Controls`) renvoie `null` pour le bouton choisi (le style implicite de bouton principal s'applique) et `HySecondaryButton` sinon ; les six usages passent par lui. Test rouge d'abord : `MauiXamlRuntimeTests.Given_CodeBehind_When_AStyleIsChosenAmongButtonStyles_Then_EveryKeyTargetsButton`, qui lit le code C# des projets mobiles et refuse, sur une même ligne, une clé de style de `Button` à côté d'une clé ciblant un autre type ; il signalait les six lignes. Validations : `Healthy.Mobile.ArchitectureTests` 39 tests, builds Android Patient et Pro réussis, `dotnet format --verify-no-changes` sans écart ; applications réinstallées sur le téléphone de recette.

## Retour de recette : fenêtre de créneaux sans dates dans l'application (23/12/2026)

**Constat** (utilisateur, campagne mobile, CT-15-013, ANO-15-010) : à l'ouverture de la fiche, le libellé « Créneaux des 7 prochains jours » ne dit pas quelles dates sont couvertes ; « Créneaux du … au … » n'apparaît qu'après « Jours suivants », et seulement au rafraîchissement suivant.

**Cause** : la page n'affichait les dates que hors de la première fenêtre (`CanGoBack`), et ne recalculait le libellé qu'aux changements de `WindowStart` ou de `WindowDays`, pas à celui de `CanGoBack`.

**Correctif** : libellé toujours daté, « Créneaux du _début_ au _fin_ », suivi de « (mode données réduites) » en 3 jours (clés `slots.window_range` et `slots.window_range_reduced` ; `slots.window_normal` et `slots.window_reduced` retirées, plus utilisées). `SlotPickerViewModel.WindowEnd` (dernier jour inclus) est notifié avec `WindowStart` et `WindowDays`, et `InitializeAsync` fixe la durée de la fenêtre avant le choix d'un acte. Tests (rouges d'abord) : `SlotPickerViewModelTests`, fenêtre connue avant tout choix d'acte (7 et 3 jours) et fin de fenêtre qui suit un déplacement. Validations : `Healthy.Mobile.Core.Tests` 466 tests, `Healthy.Mobile.ArchitectureTests` 39 tests, `dotnet format` sans écart ; application réinstallée.

## Retour de recette : hors connexion et bouton tronqué dans l'application (23/12/2026)

**Hors connexion (CT-15-013, étape 5)** : en mode avion, les créneaux restaient affichés. Pas de défaut de l'application : en recette par USB, `adb reverse` passe par le câble, que le mode avion ne coupe pas. La coupure a été simulée en retirant la redirection de la Gateway **fiche ouverte** (sans la Gateway, la fiche ne s'ouvre pas) : au déplacement suivant, « Hors connexion » et **Réessayer** s'affichent sans créneau ; la redirection rétablie, **Réessayer** rend les créneaux. Pas-à-pas du cahier complété.

**Bouton tronqué (ANO-15-011)** : « Jours précédents » s'affichait « Jours ». Les deux boutons de navigation étaient dans une `Grid` à deux colonnes : limité à une demi-largeur, le texte est tronqué par Android. La règle ANO-14-09 (`ButtonRowLayoutTests`) ne visait que `HorizontalStackLayout` et `FlexLayout` sans retour à la ligne ; elle refuse désormais aussi une grille à colonnes qui porte plusieurs boutons (rouge d'abord, sur cette seule grille). Premier correctif, `FlexLayout Wrap="Wrap"`, sans effet constaté par l'utilisateur : la cause n'est pas la rangée mais la largeur du bouton. Plus étroit que son texte, un bouton Android passe à la ligne sans que MAUI agrandisse sa hauteur : seule la première ligne reste visible (le bouton d'acte « Consultation de pédiatrie longue (45 min) » perd de même « (45 min) »). Correctif retenu : les deux boutons l'un sous l'autre, sur toute la largeur (`VerticalStackLayout`), où « Jours précédents » tient sur une ligne. Bouton d'acte (accord de l'utilisateur) : nouveau composant `SelectionButton` (`Healthy.Mobile.UI/Controls`), un cadre et un libellé qui passe à la ligne en grandissant, aux couleurs des boutons principal (choisi) et secondaire de la charte, état choisi annoncé aux lecteurs d'écran (`slots.act_chosen`, `slots.act_choose`) ; les actes sont listés un par ligne. Ce défaut de mesure ne se teste pas hors de l'appareil : le constat se fait à l'écran. Validations : `Healthy.Mobile.ArchitectureTests` 39 tests ; application réinstallée.

## Retour de recette : établissement affiché deux fois dans Seneya Pro (23/12/2026)

**Constat** (utilisateur, campagne mobile, CT-15-021 et 022, étape 3, ANO-15-012) : après fermeture, réouverture et déverrouillage, l'unique établissement de `seed.pro07` apparaît deux fois sur l'onglet **Compte**, avec un choix proposé.

**Cause** : au déverrouillage, `AccountPage` charge les établissements deux fois en même temps, depuis `OnAppearing` et depuis le changement d'état de la session (`State`). `EstablishmentChoiceViewModel.LoadAsync` vidait la liste puis y ajoutait chaque établissement après l'appel à l'annuaire : les deux chargements entrelacés cumulaient leurs résultats ; deux éléments, donc un choix proposé.

**Correctif** : chaque chargement construit sa liste à part et ne la publie que s'il est le plus récent (compteur de génération). Le double chargement de la page reste, inoffensif. Test rouge d'abord : `EstablishmentChoiceViewModelTests.Given_TwoOverlappingLoads_When_BothComplete_Then_EachEstablishmentIsListedOnce` (deux chargements retenus par une barrière puis libérés ensemble). Validations : `Healthy.Mobile.Core.Tests` 467 tests, `dotnet format` sans écart ; Seneya Pro redéployée.

## Retour de recette : plantage de Seneya Pro quand Keycloak est injoignable (23/12/2026)

**Constat** (utilisateur, campagne mobile, ANO-15-013) : Seneya Pro plante dès l'ouverture de l'onglet **Compte**. Trace : `InvalidOperationException: Error loading discovery document … Connection refused (localhost:8080)`, depuis `OidcAuthenticationService.RefreshAsync`, `SessionService.UnlockAsync`, `AccountViewModel.UnlockAsync`, `AccountPage.OnAppearing`. Les redirections `adb reverse` avaient disparu (reconnexion USB) : Keycloak était injoignable depuis le téléphone ; elles ont été reposées.

**Cause** : le déverrouillage prévoit l'état « indisponible » (`RefreshStatus.Unavailable`, erreur transitoire), mais la bibliothèque OIDC (Duende `OidcClient`) **lève une exception** quand elle ne peut pas lire le document de découverte, au lieu de renvoyer un résultat en erreur ; rien ne l'interceptait jusqu'à la page. Hors recette, un praticien qui rouvre l'application sans réseau aurait le même plantage. Même risque au rafraîchissement du jeton (`RefreshAccessTokenAsync`) et à la connexion.

**Correctif** (`SessionService`, authentification mutualisée de l'application Patient et de Seneya Pro) : une exception du fournisseur d'identité, hors annulation demandée, vaut « indisponible » au déverrouillage et au rafraîchissement, session conservée pour un nouvel essai, et « échec » à la connexion. Tests rouges d'abord (`SessionServiceTests`, fournisseur injoignable : déverrouillage, rafraîchissement, connexion). Validations : `Healthy.Mobile.Core.Tests` 470 tests, `Healthy.Mobile.ArchitectureTests` 39 tests, `dotnet format` sans écart ; applications redéployées. Cahier : l'étape des redirections rappelle de les reposer après une reconnexion USB.

## Retour de recette : enrôlement TOTP sur téléphone (23/12/2026)

**Constat** (utilisateur, campagne mobile, CT-15-021, ANO-15-014) : la connexion TOTP est trop complexe sur téléphone. À la première connexion, Keycloak affiche le QR code d'enrôlement dans le navigateur du téléphone, que l'application d'authentification ne peut pas scanner. La page est celle de Keycloak, sans thème : seul le lien « Impossible de scanner ? » permet de saisir la clé à la main.

**Décision de l'utilisateur** : pas de correctif dans cette itération. Le pas-à-pas de CT-15-021 donne deux façons de faire : enrôlement par le portail pro sur ordinateur (parcours nominal : QR code affiché à l'écran, scanné par le téléphone) ou saisie manuelle de la clé (secours). **Report à l'itération 16** (ligne du tableau de `planning/README.md`) : thème de connexion Keycloak du realm `professionals` avec un lien `otpauth://` « Ajouter à mon application d'authentification » sur téléphone, et parcours d'enrôlement par le portail pro décrit dans l'e-mail d'invitation. Une alternative au TOTP (clés d'accès, WebAuthn) relèverait d'une décision de sécurité (`docs/cadrage/HEALTHY-Securite.md`).

## Retour de recette : saisie TOTP et barre de l'agenda (23/12/2026)

**TOTP (ANO-15-014, complété)** : au-delà de l'enrôlement, la saisie du code à chaque connexion est jugée fastidieuse sur téléphone (quitter Seneya Pro, ouvrir l'application d'authentification, choisir le compte, retenir six chiffres, revenir). Aucune modification dans cette itération : la session de Seneya Pro dure 12 heures et se déverrouille par la biométrie, si bien que le code n'est demandé qu'à la connexion. **Décision de l'utilisateur (23/12/2026)** : clés d'accès WebAuthn de Keycloak pour le realm `professionals`, reportées à l'itération 16 (ligne du tableau de `planning/README.md`), avec la mise à jour de `docs/cadrage/HEALTHY-Securite.md` ; la durée de session reste de 12 heures (pas d'allongement, qui affaiblirait la sécurité).

**Barre de l'agenda (ANO-15-015)** : les boutons de vue et de navigation avaient le même aspect (web et mobile) et, sur le mobile, le choix du praticien n'était pas séparé du reste. Portail pro : bascule de vue en boutons accolés dont le choix actif est plein (jetons `--hy-color-primary-default`, `--hy-color-text-on-primary`, `--hy-radius-md`), navigation en boutons texte avec chevrons dans un groupe nommé (`agenda.nav.label`). Seneya Pro : praticiens dans une carte `HyCard`, chacun en `SelectionButton` pleine largeur ; bascule « Affichage » (`agenda.view.label`) en deux `SelectionButton` ; navigation réduite à ‹, « Aujourd'hui » et › (description lue par le lecteur d'écran : `agenda.previous`, `agenda.next`), dans un `FlexLayout` qui passe à la ligne (règle `ButtonRowLayoutTests`). Tests rouges d'abord : `Given_TheToolbar_When_Shown_Then_ViewButtonsFormASegmentedGroupDistinctFromTheTextNavigationButtons` (Vitest) et `AgendaPageLayoutTests` (architecture, lecture du XAML).

**Application Patient (ANO-15-015, complément du 23/12/2026)** : sur la fiche praticien, « Jours précédents » et « Jours suivants » avaient le même aspect que les créneaux non choisis (contour). Ils deviennent les chevrons ‹ et ›, aux deux bords d'un `FlexLayout` qui passe à la ligne, avec le libellé complet lu par le lecteur d'écran (`slots.previous`, `slots.next`) ; un libellé long sur deux boutons côte à côte serait tronqué par Android (ANO-15-011). Les créneaux sont regroupés dans une carte `HyCard`, affichée seulement quand il y en a. Test rouge d'abord : `ProfessionalPageSlotsLayoutTests`.

## CI complète en local avant la mise à jour de la PR (23/12/2026)

Passe `scripts/ci-local/ci-local.sh` sur `e06164f`. Deux écarts réels, corrigés :

- **Couverture des branches de patient-web (99,22 %, seuil 100 %)** : trois gardes de la navigation entre périodes de la fiche praticien (ANO-15-004) n'étaient pas exercées (demande hors bornes, recul avant aujourd'hui, fenêtre devenue passée). Quatre tests ajoutés à `professional-profile.component.spec.ts`, dont un sur l'horloge simulée (`vi.useFakeTimers({ toFake: ['Date'] })`) ; couverture revenue à 100 %.
- **Audit npm** : six alertes « high » publiées sur `domutils` 4.0.2, dépendance de compilation d'`@angular/build` (par `beasties`). `npm update domutils` la passe en 4.1.2 (avec `dom-serializer` 3.2.0) ; seul `package-lock.json` change, plus aucune alerte « high ».

Faux échecs d'environnement, rejoués seuls et verts : fichiers verrouillés par les compilations parallèles ou l'antivirus (tests Gateway et Shared, intégration Patient sous WSL), délai dépassé d'un test de `ProfileComponent` sous charge, client Kiota régénéré en CRLF sous Windows (contenu identique, `git diff --ignore-cr-at-eol` vide ; fichiers restaurés).
