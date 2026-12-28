# Cahier de recette - Iteration 17 : Paiement en ligne

Périmètre : réservation avec paiement en ligne (simulateur d'agrégateur), retenue de 15 minutes, confirmation après vérification, échec et nouvel essai, paiement tardif, montant et modes proposés, « Mes paiements », remboursements automatiques et manuels, « Paiements » au portail pro, supervision au back-office, rendez-vous vus par le support, menu du web patient sur petit écran, application Patient et Seneya Pro.

Statut de la campagne : **non commencée**. Cahier rédigé à la Task 2, **avant le code**, avec l'assistance d'une IA : à relire. Les écrans et le jeu n'existent pas encore : **aucune étape n'a été essayée sur la pile**. Les valeurs « à fixer (Task 11) » (comptes, numéros payeurs, actes, commandes) et les libellés entre guillemets sont à confirmer avec les écrans et le jeu D19 ; chaque étape devra être essayée sur la pile avant d'être confiée à l'utilisateur.

## Principe

- **Où jouer** : campagne web sur la **pile Compose locale** ; volets mobiles sur un **téléphone réel en USB** contre la même pile ; cluster k3s **après la fusion**.
- Chaque cas cite l'exigence et la tâche qui le livre. Statuts : **À jouer**, puis OK, KO, Non joué (avec justification).
- **Données fictives** seulement ; aucun vrai numéro payeur, aucune carte réelle. Aucun agrégateur réel n'est branché.
- Résultat d'un cas : une ligne au tableau « Campagne » ; un écart : une ligne au tableau « Anomalies ».

## Points d'attention (à lire avant de commencer)

1. **Interrupteur** : le paiement en ligne est désactivé par défaut (`Booking:OnlinePaymentEnabled`) ; la campagne le joue **activé**, sauf CT-17-009. Variable et commande exactes : à fixer (Task 8).
2. **Simulateur** : le résultat d'un paiement dépend du **numéro payeur** (succès, refus, sans réponse, succès tardif, remboursement refusé). Numéros : à fixer (Task 11).
3. **Retenue de 15 minutes** : les cas d'expiration et de paiement tardif demandent d'attendre ; ils sont regroupés au bloc 4.
4. **Rattrapage** : toutes les 2 minutes ; « en attente depuis plus de 30 minutes » ne se joue à la main que sur le paiement ancien du jeu (D19).
5. **Heure d'Abidjan** (UTC+0) : en hiver le poste a une heure d'avance, en été deux.
6. **Effets différés** : SMS, confirmation et remboursement arrivent après quelques secondes ; recharger avant de conclure.
7. **Codes de connexion** et **limite de débit** : voir le [cahier 16](iteration-16.md#points-dattention-à-lire-avant-de-commencer).
8. **TOTP** : aucune remise en état ne doit dépendre d'une commande bloquée par un TOTP enregistré pendant la campagne. Charger le jeu **avant** les connexions à second facteur.

## Avant de commencer (pile locale)

### Adresses

| Application | Adresse | Sert à |
| --- | --- | --- |
| Web patient | `http://localhost:4201` | patients |
| Portail pro | `http://localhost:4202` | facturation de l'établissement, agenda |
| Back-office | `http://localhost:4300` | supervision, assistance |
| Mailpit | `http://localhost:8025` | lire les SMS simulés |
| Keycloak (console) | `http://localhost:8080/admin` | comptes |
| Gateway (état) | `http://localhost:5160/health` | doit répondre 200 |

La base et le rôle de Payment sont à créer à la main sur un volume PostgreSQL déjà initialisé (procédure au [RUNBOOKS](../../RUNBOOKS.md), à écrire à la Task 8).

### Commandes utiles

À fixer (Tasks 8 et 11) puis essayer : chargement du jeu, activation de l'interrupteur, lecture des transactions et du journal, envoi d'une notification falsifiée, coupure de la notification du simulateur.

### Comptes (rôles ; identifiants à fixer, Task 11)

| Repère | Rôle | Situation attendue du jeu D19 |
| --- | --- | --- |
| **P1** | Patiente avec une fille | un rendez-vous payé, un remboursé, un en attente ancien |
| **P2** | Autre patient, sans lien | contrôle d'isolation |
| **A1** | Praticien d'un établissement avec acte à acompte | acte avec `depositXof` |
| **A2** | Établissement à pourcentage d'acompte | acte sans acompte |
| **A3** | Établissement **sans paiement sur place** | en ligne seulement |
| **F** | `establishment_billing` ou `establishment_admin` | « Paiements » du portail pro |
| **X** | `platform_admin` | supervision |
| **S** | `support` | rendez-vous d'un patient |

### Gestes répétés (libellés à confirmer)

- **G1. Réserver en ligne** : fiche du praticien, acte, créneau, **Réserver ce créneau**, choisir « Payer en ligne », **Confirmer**. Noter le code.
- **G2. Payer** : écran de paiement, choisir l'opérateur, saisir le numéro du scénario, **Payer**.
- **G3. Lire les SMS** : Mailpit, boîte `<numéro sans +>@sms.seneya.local`.
- **G4. Annuler** : « Mes rendez-vous », détail, **Annuler le rendez-vous**, lire le sort de la somme, confirmer.

### Cluster k3s (après la fusion)

Le déploiement continu n'est pas en place au 28/12/2026 (voir la [note](../implementation-notes/iteration-17.md#constats-de-lapres-fusion-de-literation-16-28122026)) : à vérifier avant ce volet. Base `HealthyPayment`, rôles et secrets à créer (runbook, Task 8).

## Ordre de jeu

| Bloc | Cas | Comptes |
| --- | --- | --- |
| 0 | Préparation : jeu chargé, interrupteur activé, P1 et P2 connectés | tous |
| 1. Conditions, montant, modes | CT-17-008, 009 | P1, A1 à A3 |
| 2. Paiement réussi et proche | CT-17-001, 002, 004, 010 | P1, P2 |
| 3. Échec et concurrence | CT-17-005 | P1 |
| 4. Expiration et paiement tardif | CT-17-006, 007 | P1, P2 |
| 5. Annulation et déplacement | CT-17-011 à 014 | P1, A1, X |
| 6. Remboursement et supervision | CT-17-015 à 017 | F, X |
| 7. Support | CT-17-019 | S |
| 8. Écrans | CT-17-025 | tous |

## Cas de test

« Auto » : prouvé par un test à écrire par la tâche citée ; le nom du test sera porté ici à la réalisation. Aucun test n'existe à ce jour.

| CT | Cas | Couvre | Tâche | Type | Statut |
| --- | --- | --- | --- | --- | --- |
| CT-17-001 | Réservation en ligne : « en attente de paiement », compte à rebours, créneau retiré de la fiche | US-031 c2, RG-034, D4 | 5, 9 | Auto + Manuel (bloc 2) | À jouer |
| CT-17-002 | Paiement validé : rendez-vous confirmé ; SMS dans la minute qui suit la notification, aucun avant | US-060 c1, RG-061, D3, D7 | 4, 5, 11 | Auto (E2E) + Manuel (bloc 2) | À jouer |
| CT-17-003 | Signature invalide, horodatage périmé, notification rejouée : aucune transition indue | US-060 c2, D7 | 4 | Auto | À écrire |
| CT-17-004 | Écran fermé pendant le paiement puis rouvert : état réel affiché (web, application) | US-060 c3, D17 | 9, 10 | Auto + Manuel (bloc 2, mobile) | À jouer |
| CT-17-005 | Échec, puis nouvel essai avec un autre opérateur ; paiement déjà en cours : second refusé | US-060 c4, RG-062, D8 | 4, 9 | Auto + Manuel (bloc 3) | À jouer |
| CT-17-006 | Sans paiement en 15 minutes : rendez-vous expiré, créneau libéré, liste d'attente servie | RG-034, D4 | 5 | Auto (horloge simulée) + Manuel (bloc 4) | À jouer |
| CT-17-007 | Paiement après expiration : créneau libre, confirmé ; créneau pris, remboursé et patient prévenu | RG-063, D9 | 5, 6 | Auto (concurrence) + Manuel (bloc 4) | À jouer |
| CT-17-008 | Montant : acompte de l'acte, pourcentage, tarif entier, arrondi, plafond ; figé après un changement de tarif | RG-060, D5 | 5 | Auto + Manuel (bloc 1) | À jouer |
| CT-17-009 | Modes proposés selon l'établissement et l'acompte ; interrupteur désactivé : comportement de l'itération 16 | US-061 c1, D6 | 5 | Auto + Manuel (bloc 1) | À jouer |
| CT-17-010 | Paiement pour ma fille, visible dans mon historique ; patient étranger : `404` | US-063, RG-004 | 4, 9 | Auto + Manuel (bloc 2) | À jouer |
| CT-17-011 | Annulation à 48 h : remboursement intégral et SMS ; annulation par la patiente d'un rendez-vous en attente de paiement : notification de l'application, **aucun SMS** (par l'établissement : SMS) | US-035 c1, US-064 | 6, 7 | Auto + Manuel (bloc 5) | À jouer |
| CT-17-012 | Annulation tardive : acompte retenu et annoncé avant confirmation ; tarif entier remboursé | US-035 c2, RG-036, D10 | 5, 6, 9 | Auto + Manuel (bloc 5) | À jouer |
| CT-17-013 | Déplacement : paiement reporté ; déplacer hors délai puis annuler ne rend pas l'acompte | US-036 c2, RG-037, D10 | 5 | Auto + Manuel (bloc 5) | À jouer |
| CT-17-014 | Annulation ou suspension par l'établissement ou la plateforme : remboursement intégral, SMS | US-064, RG-038, RG-064 | 6, 7 | Auto + Manuel (bloc 5) | À jouer |
| CT-17-015 | Remboursement manuel partiel puis total ; 20 000 sur 15 000 FCFA refusé ; deux demandes simultanées : plafond tenu ; motif relu par l'établissement, jamais par le patient ni la supervision | US-068, RG-072, D11 | 6, 9 | Auto (concurrence) + Manuel (bloc 6) | À jouer |
| CT-17-016 | Notification perdue : le rattrapage confirme ; en attente depuis plus de 30 minutes : signalé avec ses transitions | US-069, RG-070, D7, D15 | 4, 6 | Auto (horloge simulée) + Manuel (bloc 6) | À jouer |
| CT-17-017 | Remboursement refusé par l'agrégateur : trois essais, puis alerte | D11, D15 | 6 | Auto + Manuel (bloc 6) | À jouer |
| CT-17-018 | Journal des transitions non modifiable, source présente | RG-069, D1 | 4 | Auto (base) | À écrire |
| CT-17-019 | Support : rendez-vous sans acte ni motif ; consultation journalisée | US-016, RG-019, D16 | 7, 9 | Auto + Manuel (bloc 7) | À jouer |
| CT-17-020 | Isolation entre établissements et entre patients sur chaque table ; vues système limitées à leurs colonnes | D1, D15, D16 | 4, 6, 7 | Auto (croisé, architecture) | À écrire |
| CT-17-021 | Matrice des politiques, `x-policy`, `Idempotency-Key`, routes de la Gateway | POL-101, 120, 160 à 162, 192, 193 | 4, 6, 7 | Auto | À écrire |
| CT-17-022 | Événements conformes à leur fiche ; ni numéro payeur, ni motif, ni carte dans un événement, un journal ou un SMS ; champs réservés : `redirectUrl` au patient tant que la transaction est ouverte, motif à l'établissement, transitions et frais à la supervision ; `WasConfirmed` conforme | D13, catalogue | 4 à 7 | Auto | À écrire |
| CT-17-023 | Simulateur et secret par défaut refusés en Production | D2, D7 | 4 | Auto | À écrire |
| CT-17-024 | Parcours complet : réservation, paiement, déplacement, annulation, remboursement | US-031, 035, 036, 060, 064 | 11 | Auto (E2E) | À écrire |
| CT-17-025 | Écrans lisibles, `fr` et `en`, à 390 et 768 pixels et sur téléphone ; menu regroupé | D17, D18, ANO-16-010 | 9, 10 | Manuel (bloc 8, mobile) | À jouer |
| CT-17-026 | Hors connexion : paiement refusé, état du dernier paiement non présenté comme à jour | D17 | 10 | Auto (Core) + Manuel (téléphone) | À jouer |

## Pas-à-pas des cas manuels

**Toutes les étapes ci-dessous sont à essayer sur la pile avant la campagne (Task 11).**

### Bloc 1. Conditions, montant et modes (CT-17-008, 009)

| # | Action | Résultat attendu |
| --- | --- | --- |
| 1 | Fiche d'A1, acte avec acompte, un créneau | Avant la réservation : tarif, montant à payer en ligne égal à l'acompte, « acompte retenu en cas d'annulation tardive », délai ; les deux modes, avec la précision que l'acompte ne concerne que le paiement en ligne |
| 2 | Fiche d'A2, acte sans acompte | Montant = pourcentage du tarif, arrondi au franc supérieur |
| 3 | Acte sans acompte d'un établissement à 0 % | Montant = tarif entier ; « remboursé même hors délai » |
| 4 | Fiche d'A3 | « En ligne » seul |
| 5 | Réserver chez A1, faire modifier l'acompte de l'acte par son praticien, rouvrir le rendez-vous | Montant inchangé |
| 6 | Désactiver l'interrupteur (commande à fixer), rouvrir A1 et A3 | A1 : « Paiement sur place » seul, comme à l'itération 16 ; A3 : aucun créneau, message d'indisponibilité |
| 7 | **Remise en état** : réactiver l'interrupteur, rétablir l'acompte, annuler le rendez-vous de l'étape 5 | Jeu inchangé |

### Bloc 2. Paiement réussi et proche (CT-17-001, 002, 004, 010)

| # | Action | Résultat attendu |
| --- | --- | --- |
| 1 | P1 : G1 chez A1 | « En attente de paiement », compte à rebours de 15 minutes ; le créneau a disparu de la fiche ; aucun SMS (G3) |
| 2 | Fermer l'onglet, rouvrir « Mes rendez-vous », le rendez-vous | Même état, compte à rebours cohérent (CT-17-004) |
| 3 | G2 avec le numéro « succès » ; fermer pendant l'attente, rouvrir | État réel, puis « Confirmé » |
| 4 | Lire les SMS | SMS de confirmation dans la minute, un seul, sans acte ni motif |
| 5 | Agenda du praticien | Statut « En attente de paiement » avant l'étape 3, « Confirmé » après |
| 6 | P1 : réserver pour sa fille et payer ; « Mes paiements » | Les deux paiements, numéro masqué (CT-17-010) |
| 7 | P2 : ouvrir l'adresse du paiement de la fille | Page « introuvable » (`404`) |
| 8 | **Remise en état** : P1 annule les deux rendez-vous (à plus de 24 h) | Remboursements intégraux |

### Bloc 3. Échec et concurrence (CT-17-005)

| # | Action | Résultat attendu |
| --- | --- | --- |
| 1 | P1 : G1, puis G2 avec le numéro « refus » | Échec affiché avec « Réessayer » ; notification de l'application, **aucun SMS** |
| 2 | Changer d'opérateur, numéro « sans réponse » | Attente |
| 3 | Dans un second onglet, lancer un autre paiement | Refus : un paiement est déjà en cours |
| 4 | **Remise en état** : P1 annule le rendez-vous, encore en attente de paiement | Créneau libéré ; notification de l'application, **aucun SMS** d'annulation (CT-17-011) |

### Bloc 4. Expiration et paiement tardif (CT-17-006, 007)

| # | Action | Résultat attendu |
| --- | --- | --- |
| 1 | P2 s'inscrit sur la liste d'attente du praticien ; P1 : G1 sans payer ; attendre 16 minutes | « Expiré », créneau de nouveau public, offre à P2, notification d'expiration à P1, aucun SMS d'expiration |
| 2 | P1 : G1 puis G2 avec « succès tardif » ; laisser expirer sans reprendre le créneau | À la réception du succès : « Confirmé », SMS de confirmation |
| 3 | Recommencer, P2 réservant le créneau libéré avant le succès tardif | Rendez-vous de P1 non confirmé ; remboursement intégral, SMS et notification à P1 |
| 4 | **Remise en état** : annuler les rendez-vous créés, quitter la liste d'attente | Créneaux libres |

### Bloc 5. Annulation et déplacement (CT-17-011 à 014)

| # | Action | Résultat attendu |
| --- | --- | --- |
| 1 | Rendez-vous payé à plus de 48 h : G4 | « Vous serez remboursé intégralement » ; puis SMS de remboursement (CT-17-011) |
| 2 | Rendez-vous avec **acompte** à moins de 24 h : G4 | Avant confirmation : acompte non remboursé ; aucun remboursement ensuite (CT-17-012) |
| 3 | Même chose avec un **tarif entier** | Remboursement intégral |
| 4 | Rendez-vous payé par acompte, à moins de 24 h : **Déplacer** à la semaine suivante, puis annuler | Aucun nouveau paiement ; l'acompte reste retenu (CT-17-013) |
| 5 | A1 annule depuis l'agenda un rendez-vous payé, à moins de 24 h | Remboursement intégral, SMS (CT-17-014) |
| 6 | P1 : G1 sans payer ; A1 annule le rendez-vous en attente depuis l'agenda | SMS d'annulation et notification, aucun remboursement (CT-17-011) |
| 7 | **Remise en état** : aucun rendez-vous de ce bloc ne reste à venir | – |

La suspension avec annulation (CT-17-014) est prouvée par les tests ; la jouer à la main est facultatif et se fait en dernier.

### Bloc 6. Remboursement et supervision (CT-17-015 à 017)

| # | Action | Résultat attendu |
| --- | --- | --- |
| 1 | F : « Paiements », paiement de 15 000 FCFA, rembourser 20 000 | Refusé : dépasse le reste remboursable |
| 2 | Rembourser 5 000, motif « geste commercial » (aide de saisie : aucune donnée de santé) | « En cours » puis abouti ; paiement « Réussi » avec 5 000 remboursés ; rendez-vous maintenu ; SMS au patient |
| 3 | Rembourser 10 000 | Paiement « Remboursé » |
| 3 bis | F rouvre le paiement ; puis P1 le lit dans « Mes paiements » et X en supervision | Motif « geste commercial » visible de F seulement ; absent pour P1 et pour X (CT-17-015) |
| 4 | Paiement au numéro « remboursement refusé » : rembourser | Trois essais puis échec ; alerte en supervision (CT-17-017) |
| 5 | X : supervision, filtre des alertes | Le paiement ancien en attente est signalé ; son détail montre les transitions et leur source, frais et commission à 0, aucun nom de patient (CT-17-016) |
| 6 | Couper la notification du simulateur (commande à fixer), payer, attendre 2 à 3 minutes | Confirmé par le rattrapage, source « rattrapage » dans le détail |
| 7 | **Remise en état** : rétablir la notification, recharger le jeu (commande à fixer) | Jeu initial |

### Bloc 7. Support (CT-17-019)

| # | Action | Résultat attendu |
| --- | --- | --- |
| 1 | S : assistance, chercher P1 par son téléphone, volet « Rendez-vous » | Date, praticien, lieu, statut, code ; **aucun** acte, type, motif ni montant |
| 2 | Chercher un compte sans rendez-vous | Message neutre |
| 3 | Vérifier le journal d'audit (commande à fixer) | Consultation tracée avec l'auteur et la date |

### Bloc 8. Écrans (CT-17-025)

Parcourir paiement, « Mes paiements », « Paiements » (portail pro, back-office) et le volet support, en `fr` puis `en`, à 390, 768 et 1 280 pixels : rien ne déborde ; après une action, le message est visible sans défilement ; sous 40rem, le web patient regroupe ses liens sous un bouton « Menu » ; états vides et erreurs traduits.

## Campagne mobile (téléphone réel en USB)

Mise en place identique à celle du [cahier 15](iteration-15.md) (« Campagne mobile »). **À essayer avant la campagne.**

### Application Patient (CT-17-004, 025, 026)

| # | Action | Résultat attendu |
| --- | --- | --- |
| 1 | Réserver en ligne, payer avec « succès » | Attente puis « Confirmé » ; SMS dans Mailpit |
| 2 | Payer avec « sans réponse », tuer l'application, la rouvrir sur le rendez-vous | État réel, compte à rebours cohérent |
| 3 | Canal « carte » | La page de l'agrégateur simulé s'ouvre dans le navigateur du système ; le retour ne vaut pas preuve |
| 4 | « Mes paiements » | Liste par date, numéro masqué |
| 5 | Couper la Gateway, tenter de payer (CT-17-026) | Refus avec message de connexion nécessaire ; dernier état non présenté comme à jour |
| 6 | **Remise en état** : rétablir la redirection, annuler les rendez-vous créés | – |

### Seneya Pro

| # | Action | Résultat attendu |
| --- | --- | --- |
| 1 | Agenda avec un rendez-vous en attente de paiement | Statut « En attente de paiement » |
| 2 | Raccourci « Prochain rendez-vous » | Ouvre le prochain rendez-vous |

## Campagne

| CT | Date | Version testée | Testeur | Résultat | Anomalie | Commentaire |
| --- | --- | --- | --- | --- | --- | --- |

## Anomalies

| Anomalie | CT | Constat | Cause | Correction | Statut |
| --- | --- | --- | --- | --- | --- |

## Synthèse

Statut : **non jouée**. Limites connues à la conception : simulateur seul (aucune preuve sur un agrégateur réel) ; ni reçu ni facture (itération 18) ; paiement en ligne désactivé en Production ; avis du DPO (vue du support, conservation des transactions) et avis juridique (circuit des fonds) requis avant toute donnée réelle.
