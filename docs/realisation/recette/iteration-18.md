# Cahier de recette - Iteration 18 : Accueil et facturation sur place

Périmètre : réservation et déplacement par le secrétariat, patient non réclamé, arrivée et file d'attente, consultation et absence, factures, encaissements et écritures inverses, reçus, clôture de la journée, modification d'un acte, « fil de la journée », reprises de l'application Patient.

Statut de la campagne : **à jouer**. **Aucun essai n'a été fait** : au 30/12/2026, seul le contrat est écrit (Tasks 1 à 3 du [plan](../../../planning/iteration-18-accueil-et-facturation-sur-place.md)) ; les routes, les écrans et le jeu de données de l'accueil et de la caisse n'existent pas encore. Cahier rédigé avec l'assistance d'une IA (Claude Code) : à relire.

## Principe

- **Où jouer** : campagne web sur la **pile Compose locale** ; volets mobiles sur un **téléphone réel en USB** contre la même pile ; cluster k3s **après la fusion**.
- Chaque cas cite l'exigence et la tâche qui le livre. Statuts : **À jouer**, puis OK, KO, Non joué (avec justification).
- **Données fictives** seulement : aucun nom, numéro ni montant réel.
- Résultat d'un cas : une ligne au tableau « Campagne » ; un écart : une ligne au tableau « Anomalies ».

## Points d'attention (à lire avant de commencer)

1. **Pas-à-pas non essayés** : ils sont écrits d'après les spécifications et le contrat. Chacun est **à essayer sur la pile avant la campagne** et corrigé avant d'être confié (leçon d'ANO-17-002 et 004) : libellés des écrans, comptes et données du jeu.
2. **Jeu de données** : le volet accueil et caisse (patient non réclamé, rendez-vous du jour, factures impayée, partielle et soldée) arrive à la Task 11.
3. **Heure d'Abidjan** (UTC+0) : en hiver le poste a une heure d'avance, en été deux. L'arrivée n'est acceptée que le jour même, l'absence à partir de 15 minutes après l'heure prévue.
4. **Clôture** : une journée passée ne se joue à la main que sur des écritures du jeu ou de la veille ; le reste est prouvé par les tests à horloge simulée.
5. **Effets différés** : factures, SMS et notifications arrivent après quelques secondes ; recharger avant de conclure.
6. **Paiement en ligne** : mêmes numéros payeurs simulés qu'au [cahier 17](iteration-17.md#points-dattention-à-lire-avant-de-commencer) (succès `+2250700001000`).
7. **Codes de connexion, limite de débit, TOTP** : voir les cahiers [16](iteration-16.md#points-dattention-à-lire-avant-de-commencer) et [17](iteration-17.md#points-dattention-à-lire-avant-de-commencer).

## Avant de commencer (pile locale)

### Adresses

| Application | Adresse | Sert à |
| --- | --- | --- |
| Web patient | `http://localhost:4201` | patients |
| Portail pro | `http://localhost:4202` | accueil, caisse, clôture, agenda, actes |
| Back-office | `http://localhost:4300` | assistance, supervision |
| Mailpit | `http://localhost:8025` | lire les SMS simulés |
| Keycloak (console) | `http://localhost:8080/admin` | comptes |
| Gateway (état) | `http://localhost:5160/health` | doit répondre 200 |

La migration de Billing supprime les anciennes factures (D1) : sauvegarder la base avant, sur un environnement existant (runbook à écrire à la Task 8).

### Bloc 0. Préparation

Docker n'est disponible que sous WSL. Si une pile d'une autre copie du dépôt existe encore, même arrêtée, la retirer d'abord (sans `-v` : ses volumes sont gardés). Dans un terminal WSL :

```bash
P=$(docker inspect -f '{{index .Config.Labels "com.docker.compose.project"}}' healthy-postgres) && docker compose -p "$P" down
rsync -a --delete --exclude bin --exclude obj --exclude node_modules --exclude .git /mnt/c/Cheick/healthy/ ~/hs-it18/
cd ~/hs-it18
docker compose -f docker-compose.yml -f docker-compose.full.yml up -d --build
curl http://localhost:5160/health
```

Si k3s tourne (conflit de ports) : `sudo systemctl stop k3s && sudo /usr/local/bin/k3s-killall.sh`. Puis, sous Windows (Git Bash), charger le jeu :

```bash
E2E__SeedEnabled=true E2E__AuthMode=Keycloak E2E__GatewayBaseUrl=http://localhost:5160 \
E2E__KeycloakBaseUrl=http://localhost:8080 E2E__KeycloakTokenUrl=http://localhost:8080/realms/professionals/protocol/openid-connect/token \
E2E__MailpitBaseUrl=http://localhost:8025 \
  dotnet test Healthy.E2E/Healthy.E2E.slnx --filter "Category=Seed"
```

Connexion patient : code lu à `http://localhost:8080/realms/patients/sms-simulator/messages?phone=%2B2250700000001`.

### Comptes

Professionnels : mot de passe `seed-pro-password-1` (comptes `seed.*@recette.seneya.local`), `pro-dev-password` (comptes `platform-*`) ; valeurs de développement seulement.

| Repère | Rôle | Compte et donnée |
| --- | --- | --- |
| **P1** | Patiente avec une fille (Emma) | `+2250700000001` (Aya Kouassi, fictive) |
| **P2** | Autre patient, sans lien | `+2250700000002` |
| **N** | Appelant sans compte (fictif) | à créer pendant la campagne : « Test Appelant », `+2250700009001`, né le 01/01/1990 |
| **SEC** | `secretary` | `seed.secretary@recette.seneya.local` |
| **ACC** | `reception` | `seed.reception@recette.seneya.local` |
| **PRA** | `practitioner` | praticien du jeu, à désigner au premier essai |
| **F** | `establishment_billing` | `seed.billing@recette.seneya.local` |
| **ADM** | `establishment_admin` | `seed.estadmin@recette.seneya.local` |

L'établissement de chaque compte du jeu est à vérifier au premier essai : les cas de bout en bout demandent les comptes sur le **même** établissement.

## Ordre de jeu

| Bloc | Cas | Comptes |
| --- | --- | --- |
| 0 | Préparation : pile et jeu chargés | tous |
| 1. Secrétariat | CT-18-001, 003, 004, 021, 022 | SEC, N, P2 |
| 2. Accueil et consultation | CT-18-005, 006 | ACC, PRA |
| 3. Factures et caisse | CT-18-008, 009, 010, 011, 012 | F, ACC, P1 |
| 4. Reçus et clôture | CT-18-013, 014 | P1, F |
| 5. Actes et agenda | CT-18-017, 018 | PRA, ADM |
| 6. Application Patient | CT-18-019 | P1 (téléphone) |
| 7. Journée complète | CT-18-020 | SEC, ACC, PRA, F, N |
| 8. Erreurs de saisie | CT-18-024, 025 | ACC, PRA, F |
| 9. Demandes de responsable et fusion | CT-18-026, 028, 029 | SEC, P1, P2 |

## Cas de test

« Auto » : tests **à écrire** par la tâche indiquée ; aucun n'existe au 30/12/2026.

| CT | Cas | Couvre | Tâche | Type | Test automatisé ou procédure | Statut |
| --- | --- | --- | --- | --- | --- | --- |
| CT-18-001 | Appelant inconnu : création, réservation, SMS de confirmation | US-042 c1, RG-044, D2, D3 | 4, 5, 9 | Auto (E2E) + Manuel | E2E ; bloc 1 | À jouer |
| CT-18-002 | Patient d'un autre établissement invisible ; dossier identique lié sans le révéler (réponse identique, fiche réduite) | US-042 c2, D2, D4, P7 | 4 | Auto | Tests croisés de Patient | À jouer |
| CT-18-003 | Inscription d'une personne non réclamée : dossier rattaché ; nom ou date différents : aucun rattachement | RG-008 | 4 | Auto + Manuel | Tests de Patient ; bloc 1 | À jouer |
| CT-18-004 | Bloquer ou déplacer : conflit refusé, déplacement par le secrétariat | US-039 c2, D6 | 5, 9 | Auto + Manuel | Tests d'Appointment ; bloc 1 | À jouer |
| CT-18-005 | Arrivée et file d'attente triée ; arrivée un autre jour refusée ; patient sans rendez-vous | US-043, RG-046, D7 | 5, 9 | Auto + Manuel | Tests d'Appointment ; bloc 2 | À jouer |
| CT-18-006 | Absence refusée à 14 minutes, acceptée à 15 ; démarrage et fin ; transitions interdites | US-044, RG-041, RG-042 | 5, 9 | Auto (horloge simulée) + Manuel | Tests d'Appointment ; bloc 2 | À jouer |
| CT-18-007 | Facture à l'arrivée ; numérotation par établissement sans doublon en concurrence | RG-065, D8 | 6 | Auto | Tests d'intégration de Billing | À jouer |
| CT-18-008 | Facture d'un paiement en ligne (tarif, acompte), dans les deux ordres d'arrivée ; rejeu et reprise | RG-065, D8, D13 | 6 | Auto + Manuel | Tests de Billing ; bloc 3 | À jouer |
| CT-18-009 | 15 000 FCFA : 10 000 puis 5 000 ; dépassement refusé, y compris en concurrence | US-065 c1, D10 | 7, 9 | Auto + Manuel | Tests de Billing ; bloc 3 | À jouer |
| CT-18-010 | Écriture inverse motivée ; origine visible ; journal non modifiable | US-065 c2, RG-066 | 7, 9 | Auto + Manuel | Tests de Billing ; bloc 3 | À jouer |
| CT-18-011 | Filtre « impayées » | US-066 | 7, 9 | Auto + Manuel | Tests de Billing et du portail ; bloc 3 | À jouer |
| CT-18-012 | Annulation, acompte retenu, absence, remboursement : état de la facture | D9 | 6 | Auto + Manuel | Tests de Billing ; bloc 3 | À jouer |
| CT-18-013 | Reçu PDF pour moi et pour ma fille ; facture étrangère : `404` ; sans acte ni motif | US-062, US-063, RG-067 | 7, 10 | Auto + Manuel | Tests de Billing ; bloc 4 | À jouer |
| CT-18-014 | Clôture par moyen et par site ; journée passée inchangée après une écriture inverse | US-067, RG-068, D12 | 7, 9 | Auto (horloge simulée) + Manuel | Tests de Billing ; bloc 4 | À jouer |
| CT-18-015 | Isolation par établissement et par patient sur chaque table ; politiques, `x-policy`, Gateway | POL-130, 131, 150 à 157, 170 | 4 à 7 | Auto (croisé, architecture) | Tests de chaque service et de la Gateway | À jouer |
| CT-18-016 | Événements conformes ; noms purgés à la suppression du compte ; aucun nom dans les journaux | D5, catalogue | 4 à 7 | Auto | Tests de contrat et d'intégration | À jouer |
| CT-18-017 | Modifier un acte ; les rendez-vous pris gardent leur montant | US-011, ANO-17-002 | 9 | Auto + Manuel | Tests du portail ; bloc 5 | À jouer |
| CT-18-018 | « Fil de la journée » : blocs libres, « Hors plage », annulés repliés, filtre de site, clavier, lecteur d'écran, thème sombre, `en` | D14, ANO-17-005 | 9, 10 | Auto + Manuel (web, téléphone) | Specs Angular, tests Core ; bloc 5 | À jouer |
| CT-18-019 | Application Patient : liens vers les fiches, non lues, factures et reçu | ANO-17-003, 006, US-062 | 10 | Auto (Core) + Manuel (téléphone) | Tests Core ; campagne mobile | À jouer |
| CT-18-020 | Journée complète : réservation, arrivée, consultation, encaissement, reçu, clôture | US-042 à 044, 065, 067 | 11 | Auto (E2E) + Manuel | `ReceptionDayE2ETests` ; bloc 7 | À jouer |
| CT-18-021 | Créneaux du secrétariat : sans délai minimal, créneau en cours, plage non réservable en ligne, fiche non publiée ; suspension bloquante | US-039 c2, D7, P10 | 5, 9 | Auto + Manuel | Tests d'Appointment ; bloc 1 | À jouer |
| CT-18-022 | Enfant créé avec son responsable ; SMS à chaque responsable actif, une fois chacun | RG-003, RG-039, P8, P9 | 4, 5 | Auto + Manuel | Tests de Patient et de Notification ; bloc 1 | À jouer |
| CT-18-023 | Auteur de chaque encaissement ; noms de l'établissement et du site sur le reçu et la clôture | P11, P12 | 6, 7 | Auto + Manuel | Tests de Billing ; blocs 3 et 4 | À jouer |
| CT-18-024 | Annulation d'une arrivée, sans puis avec encaissement ; nouvelle arrivée : même numéro de facture | P16, RG-041, RG-065 | 5, 6, 9 | Auto + Manuel | Tests d'Appointment et de Billing ; bloc 8 | À jouer |
| CT-18-025 | Annulation d'une absence le jour même, tarif rétabli ; refusée le lendemain ou si le créneau est repris | P16, RG-042 | 5, 6, 9 | Auto (horloge simulée) + Manuel | Tests d'Appointment et de Billing ; bloc 8 | À jouer |
| CT-18-026 | Homonyme dans l'établissement : refus « doublon possible », ajout du responsable ou confirmation ; troisième responsable refusé | P17, RG-004 | 7 bis, 9 | Auto + Manuel | Tests de Patient ; bloc 9 | À jouer |
| CT-18-027 | Enfant connu ailleurs : aucune réponse à l'établissement ni au demandeur ne le révèle ni ne signale la demande | P18, D2 | 7 bis | Auto | Tests de Patient (réponses comparées) | À jouer |
| CT-18-028 | Demande : ce que voit le responsable ; refus et silence de 30 jours laissent les dossiers séparés ; sans compte, délai compté de l'inscription ; « autre personne » confirmée : aucune demande à l'homonyme de l'établissement | P18, P20, P21, P23, US-084 | 7 bis, 10 | Auto (horloge simulée) + Manuel | Tests de Patient ; bloc 9 | À jouer |
| CT-18-029 | Accord et fusion : rendez-vous, factures, paiements, envois, consentements sous le dossier conservé ; rejeu sans effet ; événement tardif résolu | P19 | 7 bis | Auto + Manuel | Tests de Patient, Appointment, Billing, Payment, Notification, Compliance ; bloc 9 | À jouer |
| CT-18-030 | Fusion avec deux rendez-vous qui se chevauchent : les deux sont conservés ; isolation entre établissements après fusion | P19, RG-035 | 7 bis | Auto (croisé) | Tests d'intégration d'Appointment et de Billing | À jouer |

## Pas-à-pas des cas manuels

Tous les pas-à-pas ci-dessous sont **à essayer sur la pile avant la campagne** (point d'attention 1).

### Bloc 1. Secrétariat (CT-18-001, 003, 004)

| # | Action | Résultat attendu |
| --- | --- | --- |
| 1 | SEC, portail pro, « Accueil » : rechercher `+2250700009001` | Aucun patient |
| 2 | Créer le patient N | Patient créé, sans autre information que celles saisies |
| 3 | Choisir un praticien, un acte et un créneau ; confirmer **sans** cocher l'information du patient | Refus : l'attestation est obligatoire |
| 4 | Cocher l'attestation et confirmer | Rendez-vous « Confirmé », paiement sur place seul ; SMS de confirmation dans Mailpit (`2250700009001@sms.seneya.local`), sans acte ni motif |
| 5 | Inscrire N au web patient avec le même téléphone, mais une autre date de naissance (CT-18-003) | Nouveau compte sans le rendez-vous |
| 6 | Avec un second appelant créé de la même façon (autre numéro fictif), s'inscrire avec les mêmes téléphone, nom, prénom et date de naissance | Le rendez-vous apparaît dans « Mes rendez-vous » |
| 7a | SEC : réserver le créneau en cours, puis une plage non réservable en ligne, chez un praticien à fiche non publiée (CT-18-021) | Créneaux proposés et réservation acceptée ; praticien suspendu : aucun créneau |
| 7b | SEC : créer un enfant fictif avec son responsable (`+2250700009002`), réserver pour lui (CT-18-022) | Enfant et responsable créés ; SMS au responsable, aucun à l'enfant |
| 7c | Réserver par le secrétariat pour Emma, avec un second responsable actif | Un SMS à **chaque** responsable, sans doublon |
| 7 | SEC, agenda : bloquer une période qui contient un rendez-vous (CT-18-004) | Refus tant que le rendez-vous n'est ni annulé ni déplacé |
| 8 | Déplacer le rendez-vous sur un créneau occupé, puis sur un créneau libre | Refus, puis déplacement et SMS |

### Bloc 2. Accueil et consultation (CT-18-005, 006)

| # | Action | Résultat attendu |
| --- | --- | --- |
| 1 | ACC, « Accueil » : marquer « Arrivé » deux rendez-vous du jour, le plus tardif d'abord | File du site ordonnée par heure de rendez-vous, puis d'arrivée |
| 2 | Tenter « Arrivé » sur un rendez-vous d'un autre jour | Commande absente ou refus explicite |
| 3 | Patient sans rendez-vous : prendre le créneau libre en cours ou suivant | Rendez-vous créé dans une plage, puis arrivée possible |
| 4 | PRA : « Démarrer », puis « Terminer » | États « En consultation », puis « Terminé » ; le rendez-vous quitte la file |
| 5 | Déclarer « Absent » un rendez-vous dont l'heure est passée de moins de 15 minutes, puis à 15 minutes | Refus, puis « Absent » |
| 6 | Sur un rendez-vous terminé ou absent | Aucune autre transition proposée |

### Bloc 3. Factures et caisse (CT-18-008 à 012)

| # | Action | Résultat attendu |
| --- | --- | --- |
| 1 | P1 paie en ligne un rendez-vous (tarif entier, puis un autre avec acompte) ; F, « Caisse » | Une facture par rendez-vous : « Soldée », puis « Partiellement payée » avec le solde |
| 2 | Sur une facture de 15 000 FCFA à payer sur place : encaisser 10 000 (espèces), puis tenter 6 000 | Solde 5 000 ; dépassement refusé |
| 2b | Ouvrir le détail de la facture (CT-18-023) | Auteur de chaque encaissement affiché à l'établissement, jamais au patient |
| 3 | Encaisser 5 000 (Mobile Money) | Facture « Soldée » ; notification dans l'application du patient, sans SMS |
| 4 | Annuler le dernier encaissement avec un motif | Écriture inverse ajoutée, encaissement d'origine visible, solde de 5 000 ; motif lisible au détail |
| 5 | P1 : « Mes paiements et reçus » sur la même facture | Aucun motif affiché |
| 6 | Filtre « impayées » (CT-18-011) | Seules les factures au solde positif |
| 7 | Annuler un rendez-vous payé, annuler hors délai un rendez-vous à acompte, déclarer absent un rendez-vous à payer sur place (CT-18-012) | Facture annulée et écriture inverse ; facture ramenée à l'acompte et soldée ; facture annulée si rien n'a été reçu |

### Bloc 4. Reçus et clôture (CT-18-013, 014)

| # | Action | Résultat attendu |
| --- | --- | --- |
| 1 | P1, web patient : télécharger le reçu d'une facture soldée, puis celui d'Emma | PDF au nom du patient concerné : numéro, établissement, date, montant en FCFA, moyens ; ni acte ni motif |
| 1b | Lire le reçu, puis la clôture (CT-18-023) | Noms de l'établissement et du site lisibles |
| 2 | P2 : ouvrir l'adresse du reçu de P1 | Introuvable |
| 3 | F, « Clôture » du jour | Totaux par moyen de paiement et par site, paiements en ligne à part, nombre de factures |
| 4 | Annuler par écriture inverse un encaissement d'un jour passé, puis relire la clôture de ce jour et celle du jour | Journée passée inchangée ; l'écriture inverse compte aujourd'hui |

### Bloc 5. Actes et agenda (CT-18-017, 018)

| # | Action | Résultat attendu |
| --- | --- | --- |
| 1 | PRA ou ADM, « Actes » : modifier le libellé, la durée, le tarif et l'acompte d'un acte | Fiche publique à jour ; un rendez-vous déjà pris garde son montant |
| 2 | Agenda : vue jour, bande des sept jours, vue mois | « Fil de la journée » : une section par praticien, blocs libres, « Hors plage », annulés repliés |
| 3 | Choisir un site | Plages **et** rendez-vous filtrés |
| 4 | Clavier seul, puis lecteur d'écran, thème sombre, langue `en` | Toutes les commandes accessibles et lisibles |

### Bloc 7. Journée complète (CT-18-020)

| # | Action | Résultat attendu |
| --- | --- | --- |
| 1 | SEC réserve pour un appelant ; ACC enregistre son arrivée ; PRA mène la consultation ; F encaisse ; le patient inscrit télécharge le reçu ; F lit la clôture | Chaque étape visible à la suivante ; la clôture inclut l'encaissement |

### Bloc 8. Erreurs de saisie (CT-18-024, 025)

| # | Action | Résultat attendu |
| --- | --- | --- |
| 1 | ACC : « Arrivé » sur un rendez-vous à payer sur place, puis annuler l'arrivée | Retour à « Confirmé », sorti de la file ; facture annulée |
| 2 | « Arrivé » de nouveau | Facture rouverte, **même numéro** |
| 3 | F encaisse une partie ; ACC annule l'arrivée | Facture et encaissement conservés |
| 4 | Déclarer « Absent », puis annuler l'absence le jour même | « Confirmé » ; tarif rétabli sur la facture |
| 5 | Sur un rendez-vous d'un jour passé | Annulation non proposée ou refusée |

### Bloc 9. Demandes de responsable et fusion (CT-18-026, 028, 029)

Préparation (données fictives) : P1 a sa fille Emma ; noter la date de naissance d'Emma dans le jeu.

| # | Action | Résultat attendu |
| --- | --- | --- |
| 1 | SEC d'un établissement **où Emma a un rendez-vous** : créer « Emma » (même nom et date) avec P2 pour responsable | « Doublon possible » : la fiche réduite d'Emma, rien d'autre |
| 2 | « Autre personne » : confirmer ; puis recommencer avec un autre nom fictif et « Ajouter à l'enfant existant » | Nouveau dossier ; puis P2 responsable d'Emma, P1 prévenue dans l'application |
| 3 | Avec une autre enfant fictive de P1, SEC d'un établissement **où elle est inconnue** : la créer avec un responsable B fictif | Création sans aucun message particulier ; B ne voit que son dossier |
| 4 | Représentant légal A (P1) : « Demandes » | Son enfant, prénom et initiale de B, avertissement ; aucun établissement |
| 5 | Refuser (premier essai) ; second essai : accepter | Refus : rien ne change pour B. Accord : un seul enfant chez A et B, rendez-vous réunis |
| 6 | SEC de l'établissement de B : rechercher l'enfant | Une seule fiche réduite, sans mention d'une fusion |

## Campagne mobile (téléphone réel en USB)

Mise en place : [cahier 15](iteration-15.md), « Campagne mobile », étapes 1 à 8, puis jeu du bloc 0. **À essayer avant la campagne.** Commandes (PowerShell, à la racine du dépôt) :

```powershell
& "$env:ANDROID_HOME\platform-tools\adb.exe" devices
& "$env:ANDROID_HOME\platform-tools\adb.exe" reverse tcp:5160 tcp:5160
& "$env:ANDROID_HOME\platform-tools\adb.exe" reverse tcp:8080 tcp:8080
dotnet build Healthy.Mobile/src/Healthy.Mobile.Patient -f net10.0-android -c Debug -p:HealthyDevHost=localhost -t:Run
dotnet build Healthy.Mobile/src/Healthy.Mobile.Pro -f net10.0-android -c Debug -p:HealthyDevHost=localhost -t:Run
```

| # | Application | Action | Résultat attendu |
| --- | --- | --- | --- |
| 1 | Patient (CT-18-019) | Depuis un rendez-vous, toucher le nom du praticien puis de l'établissement | Fiches ouvertes |
| 2 | Patient | Recevoir une notification, puis la lire | Pastille des non lues ; lue grisée |
| 3 | Patient | « Mes paiements et reçus » : ouvrir et partager un reçu | PDF lisible |
| 4 | Seneya Pro (CT-18-018) | Agenda du jour | « Fil de la journée », nom du patient |
| 4b | Patient (CT-18-028) | « Demandes » : ouvrir et refuser une demande fictive | Mêmes informations que sur le web |
| 5 | Seneya Pro | Couper la connexion (`adb reverse --remove tcp:5160`) et rouvrir l'agenda | Copie datée ; aucun nom de patient dans un cache non chiffré |

## Campagne

| CT | Date | Version testée | Testeur | Résultat | Anomalie | Commentaire |
| --- | --- | --- | --- | --- | --- | --- |
| – | – | – | – | – | – | – |

## Anomalies

| Anomalie | CT | Constat | Cause | Correction | Statut |
| --- | --- | --- | --- | --- | --- |
| – | – | – | – | – | – |

## Synthèse

Campagne non jouée. **Réserves connues avant la campagne** : le traitement de l'acompte retenu et de l'absence (D9) et les mentions obligatoires d'une facture et d'un reçu restent à valider par la comptabilité ; aucune donnée réelle avant cet avis.
