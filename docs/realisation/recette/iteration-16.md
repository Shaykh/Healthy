# Cahier de recette - Iteration 16 : Réservation et notifications

Périmètre : réservation d'un créneau pour soi ou pour un proche (paiement sur place seulement), « Mes rendez-vous », annulation et déplacement par la patiente, liste d'attente et offres, SMS de confirmation, de rappel, d'annulation, de déplacement et d'offre (simulateur lu dans Mailpit) et notifications de l'application, préférences de rappel, ajout au calendrier, rendez-vous dans l'agenda du portail pro et de Seneya Pro avec annulation par l'établissement (RG-045 de bout en bout), suspension d'un praticien ou d'un établissement, retrait de l'ancien modèle de rendez-vous, enrôlement TOTP sur téléphone et clés d'accès WebAuthn du realm `professionals` (ANO-15-014).

Statut de la campagne : **en cours** (cahier rédigé à la Task 2, puis aligné sur les écrans et le jeu livrés à la Task 11, avec l'assistance d'une IA : à relire). Statut « OK (local) » : test automatisé vert, résultat consigné dans la [note de réalisation](../implementation-notes/iteration-16.md) ; **le constat de la CI de la PR fait foi**, et il n'est pas encore fait. Les cas manuels non joués restent « À jouer ». Cahier repris le 25/12/2026 : chaque bloc donne les comptes, les liens et les commandes.

## Principe

- **Où jouer** : la campagne web se joue sur la **pile Compose locale** (section « Avant de commencer ») ; les volets mobiles sur un **téléphone réel en USB** contre la même pile (« Campagne mobile »). Le cluster k3s de recette se vérifie **après la fusion** (« Cluster k3s »).
- Chaque cas cite l'exigence (US, règle de gestion, décision `D<n>`) et la tâche qui le livre. Statuts : **Auto**, **À jouer**, puis OK, KO, Non joué (avec justification).
- Les libellés entre guillemets ou en gras sont ceux **affichés en français** ; un libellé différent à l'écran est une anomalie.
- **Données fictives** seulement. **Aucune donnée de santé** : ni les SMS, ni les notifications, ni les événements ne portent de motif ni de spécialité.
- Résultat d'un cas : une ligne au tableau « Campagne » ; un écart : une ligne au tableau « Anomalies » (étape, ce qui est affiché, ce qui était attendu, capture).

## Points d'attention (à lire avant de commencer)

1. **Heure d'Abidjan** : toutes les heures affichées et envoyées par SMS sont à l'heure d'Abidjan (UTC+0). En hiver, le poste a une heure d'avance (10:00 à Abidjan = 11:00 à Paris) ; en été, deux.
2. **Paiement sur place seul** : ni paiement en ligne, ni acompte, ni remboursement avant l'itération 17. Un établissement sans paiement sur place n'est pas réservable en ligne (D5).
3. **Agenda sans nom de patient** : il affiche « Patient » et le code du rendez-vous jusqu'à l'itération 18 (D9).
4. **Effets différés** : SMS, notifications, consentements, profils et offres arrivent **après quelques secondes** ; un SMS peut prendre 20 secondes. Attendre et recharger avant de conclure.
5. **Codes de connexion** : **5 par heure et par numéro** (RG-002) ; au-delà, « Trop de codes demandés » et une heure d'attente. Garder P1 et P2 connectés dans leur navigateur. Une pile créée après le 25/12/2026 accepte 50 codes par heure (développement seulement).
6. **Trois navigateurs séparés** (profils ou fenêtres privées) : **A** pour P1, **B** pour P2, **C** pour les professionnels. Deux comptes dans le même navigateur se remplacent.
7. **Limite de débit** des routes publiques : 100 requêtes par minute, puis `429` : attendre une minute.
8. **Trois rendez-vous au plus par praticien** : P1 en a déjà trois avec Aya Konaté ; pour elle, réserver avec Awa Coulibaly (`seed.pro07`).
9. **Remise en état** : chaque bloc finit par une ligne « Remise en état » ; ne pas la sauter, les blocs suivants en dépendent.

## Avant de commencer (pile locale)

### Adresses

| Application | Adresse | Sert à |
| --- | --- | --- |
| Web patient | `http://localhost:4201` | P1 et P2 |
| Portail pro | `http://localhost:4202` | praticiens, secrétariat |
| Back-office | `http://localhost:4300` | suspension d'un praticien |
| Mailpit | `http://localhost:8025` | lire les SMS et les e-mails |
| Keycloak (console) | `http://localhost:8080/admin` | second facteur, trace d'administration (`admin` / `admin`, valeurs de développement) |
| Gateway (état) | `http://localhost:5160/health` | doit répondre 200 |

Pile arrêtée : la démarrer selon le [README](../../../README.md) et le [RUNBOOKS](../../RUNBOOKS.md) (« Pile complète »), puis charger le jeu. Attention : recréer Keycloak efface les comptes ; il faut alors repartir de volumes neufs (`docker compose … down -v`, qui **supprime les données locales**) et recharger le jeu.

### Commandes utiles

Trois opérations n'ont pas d'écran. Les commandes se collent dans **PowerShell 7**, depuis la racine du dépôt.

**C1. Voir les rappels planifiés** (30 dernières lignes, à retrouver par le code du rendez-vous ; heures d'Abidjan) :

```powershell
'SELECT "Code", "Kind", "Status", "Attempts", "DueAt" FROM "ScheduledNotifications" ORDER BY "DueAt" DESC LIMIT 30;' | wsl docker exec -i -e PGPASSWORD=healthy_migrator_dev healthy-postgres psql -h 127.0.0.1 -U healthy_migrator -d HealthyNotification
```

**C2. Faire échouer tous les SMS**, puis rétablir l'envoi avec la même commande et `none` à la place de `provider_error` (`hs-it16-t10` : dossier et projet Compose de la campagne sous WSL, à adapter sur une autre pile) :

```powershell
wsl bash -c "cd ~/hs-it16-t10 && HEALTHY_SMS_FAILURE_MODE=provider_error docker compose -p hs-it16-t10 -f docker-compose.yml -f docker-compose.full.yml up -d --no-deps --no-build --wait notification-api"
```

**C3. Recharger le jeu de données** (une à deux minutes ; consomme un code de P1 et un de P2 ; ne change pas les adresses des fiches) :

```powershell
$env:E2E__SeedEnabled='true'; $env:E2E__AuthMode='Keycloak'; dotnet test Healthy.E2E/Healthy.E2E.slnx --filter "Category=Seed"
```

C3 se connecte par mot de passe seul : elle échoue (« Invalid user credentials ») dès que `platform-admin` ou un praticien du jeu a enregistré un TOTP, ce que demandent les blocs 8 et 10 et toute connexion d'un compte « TOTP : oui ». La jouer **avant** ces connexions, ou retirer d'abord l'identifiant `otp` de ces comptes dans la console Keycloak (realm **professionals**, **Users**, le compte, **Credentials**) ; il sera à enregistrer de nouveau à la connexion suivante.

### Comptes

**Patients** : sur le web patient, **Se connecter**, saisir le numéro, puis le code lu par le lien « Codes » (le **dernier** de la liste ; valable 5 minutes).

| Nom | Numéro | Lire | Situation |
| --- | --- | --- | --- |
| **P1**, Aya Kouassi | `+2250700000001` | [Codes](http://localhost:8080/realms/patients/sms-simulator/messages?phone=%2B2250700000001), [SMS](http://localhost:8025/search?q=to%3A2250700000001%40sms.seneya.local) | Trois rendez-vous à venir avec Aya Konaté, le mercredi à 8:00 ; un rendez-vous passé avec Nadège Ahoussou ; une fille, **Emma Kouassi** |
| **P2**, Moussa Ouedraogo | `+2250700000002` | [Codes](http://localhost:8080/realms/patients/sms-simulator/messages?phone=%2B2250700000002), [SMS](http://localhost:8025/search?q=to%3A2250700000002%40sms.seneya.local) | Inscrit sur la liste d'attente d'Aya Konaté ; sans lien avec Emma |

**Professionnels** : le nom d'un praticien ouvre sa fiche dans le web patient. Mot de passe `seed-pro-password-1`, identifiant `<compte>@recette.seneya.local` (exemple : `seed.pro07@recette.seneya.local`). « TOTP : oui » : à la première connexion, un QR code s'affiche ; le scanner avec l'application d'authentification du téléphone, puis saisir le code. La clé d'accès proposée ensuite est facultative (**Annuler**).

| Compte | Nom | Établissement | Rôle | TOTP | Particularité |
| --- | --- | --- | --- | --- | --- |
| `seed.pro01` | [Aya Konaté](http://localhost:4201/directory/professionals/c24ce295-f7d3-470f-99b3-e5a2e9127df8) | Cabinet de pédiatrie Niangon | Praticien, administrateur | oui | Mercredi 8:00-12:00 ; un blocage un mercredi de 10:00 à 11:00 |
| `seed.pro02` | [Yao Kouadio](http://localhost:4201/directory/professionals/88de22ce-92cb-46cf-91e5-034bddc870cd) | Clinique Les Palmiers | Praticien, administrateur | oui | Mardi 8:00-12:00, **non réservable en ligne** |
| `seed.pro03` | [Fatou Traoré](http://localhost:4201/directory/professionals/3d32eb67-f02b-4548-b0f4-65ac9b64fd9e) | Cabinet de cardiologie Riviera et Niangon | Praticien, administrateur | oui | Lundi, dans deux établissements |
| `seed.pro04` | [Mariam Diallo](http://localhost:4201/directory/professionals/e09af102-669b-47c7-9154-8b093a864dbd) | Centre médical Deux Plateaux | Praticien, administrateur | oui | Vendredi 8:00-12:00, établissement **sans paiement sur place** |
| `seed.pro06` | [Serge Kacou](http://localhost:4201/directory/professionals/55182d6d-d507-42b4-adbd-429019988617) | Cabinet du Plateau | Praticien, administrateur | oui | **Aucune plage** |
| `seed.pro07` | [Awa Coulibaly](http://localhost:4201/directory/professionals/91f9bce3-1815-4fb1-9458-1fc29255c0f8) | Clinique Les Palmiers | Praticien | non | Jeudi 9:00-13:00 : **praticienne à utiliser pour réserver** |
| `seed.pro09` | [Nadège Ahoussou](http://localhost:4201/directory/professionals/475f5ffd-a1fc-47ce-821b-c1d57919d91a) | Polyclinique de Marcory | Praticien | non | Rendez-vous passé de P1 |
| `seed.pro10` | [Jean-Marc Yapi](http://localhost:4201/directory/professionals/ff2f0bd2-796f-4af5-afd4-5383d8adcdf8) | Cabinet du Plateau | Praticien | non | Utilisé pour « Sessions fermées » |
| `seed.pro13` | [Akissi Nguessan](http://localhost:4201/directory/professionals/5bc2450d-255b-4493-81f7-7ba9a4ac7554) | Cabinet non publié (jeu de recette) | Praticien, administrateur | oui | **Fiche non publiée** |
| `seed.secretary` | Mariame Sidibé | Cabinet de pédiatrie Niangon | Secrétaire | non | Gère les agendas de l'établissement |
| `seed.reception` | Rosine Gnahoré | Cabinet de pédiatrie Niangon | Accueil | non | Lit les agendas |
| `seed.estadmin` | Lucien Brou | Cabinet de pédiatrie Niangon | Administrateur | oui | Invite des membres |
| `platform-admin` | (compte de développement) | | Administrateur de plateforme | oui | Identifiant sans domaine, mot de passe `pro-dev-password` |

Les adresses des fiches valent pour la pile chargée le 25/12/2026. Si elle est recréée avec une base vide, l'identifiant (fin de l'adresse) se relit dans la console Keycloak : realm **professionals**, **Users**, le compte, onglet **Attributes**, `professional_id`.

### Gestes répétés

- **G1. Ouvrir une fiche** : web patient, **Trouver un praticien**, saisir le nom (exemple : « Awa Coulibaly »), ouvrir la fiche du **praticien** (et non celle de son établissement). Ou suivre le lien du tableau « Comptes ».
- **G2. Choisir un créneau** : sur la fiche, section « Créneaux disponibles », choisir l'acte dans la liste **Acte** s'il y en a plusieurs, puis un jour (**Jours suivants** pour avancer), puis une heure.
- **G3. Réserver** : G1, G2, **Réserver ce créneau**, vérifier « Pour qui », puis **Confirmer le rendez-vous**. Noter le code `RV-XXXXXX`.
- **G4. Annuler** : **Mes rendez-vous**, **Voir le détail**, **Annuler le rendez-vous**, puis **Confirmer l’annulation**.
- **G5. Créer une plage temporaire** (navigateur C, `seed.pro07`) : **Agenda**, **Gérer les disponibilités**, **Ajouter une plage** ; Jour, Début, Fin, Site « Site principal », cocher « Consultation de pédiatrie » et « Réservable en ligne », **même date** dans « Valide à partir du » et « Valide jusqu’au » (elle doit tomber le jour choisi), **Enregistrer** : « Plage créée. ». Pour la retirer : **Supprimer** sur la même ligne.
- **G6. Lire les SMS** : lien « SMS » du tableau « Comptes », le plus récent en tête ; ou dans Mailpit la boîte `2250700000001@sms.seneya.local` (P1) ou `2250700000002@sms.seneya.local` (P2), **sans « + »**.
- **G7. Menu du compte patient** : bouton **Mon compte**, en haut à droite : Mon profil, Mes proches, Mes consentements, Préférences, Supprimer mon compte.

### Cluster k3s (après la fusion)

Prérequis de l'itération 15 (Ingress dans `hosts`, autorité `deploy/tls/ca.crt`, rôle `healthy_appointment_system`). Mêmes parcours, avec `https://patient.recette.seneya.local`, `https://pro.recette.seneya.local`, `https://auth.recette.seneya.local`, `https://mail.recette.seneya.local` et `https://api.recette.seneya.local/health`. Les liens et commandes de ce cahier ne visent que la pile locale. Migrations `AddBooking` d'Appointment et de Notification appliquées (**les rendez-vous de l'ancien modèle sont perdus**), rattrapages `republish-consents` puis `republish-profiles`, realm `professionals` réimporté ; mode échec des SMS par `kubectl` : [RUNBOOKS](../../RUNBOOKS.md).

## Ordre de jeu

Les blocs se jouent dans cet ordre ; chacun part du jeu remis en état par le précédent.

| Bloc | Cas | Navigateurs et comptes | Durée indicative |
| --- | --- | --- | --- |
| 0 | Préparation | A : P1 ; B : P2 ; C : `seed.pro07` | 10 min |
| 1. Conditions et refus | CT-16-005, 006, 008 | Fenêtre privée sans connexion | 10 min |
| 2. Réservation | CT-16-001, 002, 020, 021 (affichage) | A, B, C `seed.pro07` | 15 min |
| 3. Limites et proche | CT-16-004, 007 | A, C `seed.pro07` | 10 min |
| 4. Consentement et profil | CT-16-037, 038 | A | 10 min |
| 5. Mes rendez-vous | CT-16-012, 014 à 016, 018, 036, 039 | A, B, C `seed.secretary` | 20 min |
| 6. SMS, rappels, préférences | CT-16-009, 010, 014 (délai dépassé), 019 | A, C `seed.pro07` | 35 min, dont 20 d'attente |
| 7. Liste d'attente | CT-16-017 | A, B, C `seed.secretary` puis `seed.pro07` | 15 min |
| 8. Agenda, blocage, suspension | CT-16-021, 022 | A, B, C `seed.secretary` puis `platform-admin` | 15 min |
| 9. Écrans | CT-16-028 | A, C | 15 min |
| 10. Sessions et trace | CT-16-029 (e-mail), 030 (retrait), 032, 033 | C, D (quatrième navigateur) | 20 min |

**Bloc 0, préparation** : connecter P1 dans A : **Mes rendez-vous** montre trois rendez-vous à venir avec Aya Konaté et un passé avec Nadège Ahoussou (sinon C3) ; connecter P2 dans B, `seed.pro07` dans C ; noter le commit testé (`git rev-parse --short HEAD`).

**Note (itération 17)** : sur une pile où le paiement en ligne est activé (défaut de la pile Compose complète), quand les deux modes sont proposés, choisir « Paiement sur place » avant « Confirmer le rendez-vous » (aucun mode n'est présélectionné), ou couper le paiement en ligne (`HEALTHY_ONLINE_PAYMENT_ENABLED=false`, [cahier 17](iteration-17.md#points-dattention-à-lire-avant-de-commencer)). Les montants s'affichent désormais en « FCFA ».

## Cas de test

| CT | Cas | Couvre | Tâche | Type | Profil | Test automatisé ou procédure | Statut |
| --- | --- | --- | --- | --- | --- | --- | --- |
| CT-16-001 | Deux réservations simultanées du même créneau : une réussit, l'autre reçoit « Ce créneau vient d'être pris » et les créneaux suivants | US-031 c1, RG-032, D3 | 4, 7 | Auto (intégration, concurrence) + Manuel | P1, P2 | Test d'intégration de réservation concurrente (`23P01`, `alternatives`) ; bloc 2 | OK (25/12/2026) |
| CT-16-002 | Réservation sur place : rendez-vous confirmé, SMS de confirmation dans Mailpit, notification de l'application, rendez-vous dans l'agenda du praticien | US-031 c3, US-033, US-046, D3, D9 | 4, 6, 7, 10 | Auto (intégration, E2E) + Manuel | P1, `seed.pro01` | Tests d'intégration ; `BookingJourneyE2ETests` ; bloc 2 | OK (25/12/2026) |
| CT-16-003 | Même demande renvoyée avec la même `Idempotency-Key` : un seul rendez-vous | US-031 c4 | 4 | Auto (API, intégration) | Tests | Tests d'API et d'intégration d'idempotence | OK (local) |
| CT-16-004 | Quatrième rendez-vous futur avec le même praticien refusé avec un message ; deux rendez-vous qui se chevauchent dans deux établissements refusés | US-031 c5, RG-035, D4 | 4 | Auto (intégration croisée) + Manuel | P1 | Tests d'intégration (contrainte `appointments_patient_no_overlap`, verrou par patient) ; bloc 3 | OK (25/12/2026) |
| CT-16-005 | Paiement en ligne refusé ; établissement sans paiement sur place : réservation indisponible avec le message prévu | D5 | 4 | Auto (API) + Manuel | P1 | Tests d'API (`appointment.payment_mode_unavailable`, `appointment.not_bookable`) ; bloc 1 | OK (25/12/2026) |
| CT-16-006 | Créneau devenu invalide entre l'affichage et la réservation (bloqué, délai minimal passé, plage non réservable en ligne, fiche dépubliée, praticien suspendu, identifiant falsifié) : refusé | D3, D8, D10, REV-15-005 | 4, 5 | Auto (intégration) | Tests | Tests d'intégration de revalidation | OK (local) |
| CT-16-007 | Réservation pour ma fille : rendez-vous à son nom, SMS à moi ; pour un patient dont je ne suis pas responsable : `404` | US-032, RG-043, RG-004, D7 | 4, 6 | Auto (API, intégration) + Manuel | P1, P2 | Tests d'API ; bloc 3 | OK (25/12/2026) |
| CT-16-008 | Conditions affichées avant la réservation (tarif, paiement sur place, délai d'annulation gratuite) | RG-036, D2, D13 | 4, 7, 8 | Auto (Vitest, Core) + Manuel | Anonyme, P1 | Specs Vitest, tests Core ; bloc 1 | OK (25/12/2026) |
| CT-16-009 | Rappels : rendez-vous jeudi 9 h 30, SMS mercredi 18 h puis 2 h avant, sans motif ni spécialité ; rendez-vous annulé : aucun rappel ; déplacé : rappels replanifiés | US-033 c1, c2, RG-039, D11 | 6 | Auto (intégration, horloge simulée) + Manuel (rappel « 2 h » sur un rendez-vous proche) | P1 | Tests d'intégration de planification ; bloc 6 | OK (25/12/2026) |
| CT-16-010 | Échec d'envoi : trois essais puis `notification.delivery-failed` et métrique | US-033 c3, D11 | 6 | Auto (intégration) + Manuel (simulateur en mode échec) | P1 | Tests d'intégration ; bloc 6 | OK (25/12/2026) |
| CT-16-011 | Gabarits SMS : sans accents, 160 caractères au plus, sans motif ni spécialité, heure d'Abidjan | RG-039, RG-048 | 6 | Auto (Domain) | Tests | Tests de gabarits | OK (local) |
| CT-16-012 | Mes rendez-vous : les miens et ceux de mes enfants, à venir puis passés (web, application) | US-034 c1 | 4, 7, 8 | Auto (API, Vitest, Core) + Manuel | P1 | Tests d'API, Vitest, Core ; bloc 5 | OK (25/12/2026) |
| CT-16-013 | Application hors connexion : prochains rendez-vous en cache « Données du <date> » ; annulation refusée « Connexion nécessaire pour annuler » | US-034 c2, US-035 c3 | 8 | Auto (Core) + Manuel | P1 (téléphone) | Tests Core (cache daté, refus hors connexion) ; section « Campagne mobile » | OK (téléphone, 24/12/2026) |
| CT-16-014 | Annulation par la patiente avant et après le délai gratuit (avertissement affiché, aucun frais sans paiement en ligne) ; SMS ; période libérée, créneau de nouveau public | US-035, RG-036, D5 | 4, 6, 7 | Auto (intégration) + Manuel | P1 | Tests d'intégration ; blocs 5 et 6 | OK (25/12/2026) |
| CT-16-015 | Annulation par l'établissement depuis l'agenda : SMS au patient ; transition interdite (annuler un rendez-vous annulé) : `appointment.invalid_transition` | RG-038, RG-041, D9 | 4, 7 | Auto (API) + Manuel | `seed.secretary` | Tests d'API ; bloc 5 | OK (25/12/2026) |
| CT-16-016 | Déplacement : nouveau créneau pris entre-temps, échec et rendez-vous initial conservé ; déplacement réussi : ancien créneau libéré, SMS | US-036, RG-037, D3 | 4, 6, 7 | Auto (intégration) + Manuel | P1 | Tests d'intégration ; bloc 5 | OK (25/12/2026) |
| CT-16-017 | Liste d'attente : deux inscrits, créneau libéré, offre au premier ; sans réservation en 30 minutes, offre au second ; offre ouverte après réservation d'un autre : « créneau pris » ; inscription expirée ; retrait | US-037, RG-040, D12 | 5, 7 | Auto (intégration, horloge simulée) + Manuel | P1, P2 | Tests d'intégration ; bloc 7 | OK (25/12/2026) ; passage au second inscrit par les tests |
| CT-16-018 | Ajouter au calendrier : événement sans motif ni acte (application), fichier `.ics` (web) | US-038, D14 | 7, 8 | Auto (Core, Vitest) + Manuel | P1 | Tests Core et Vitest ; bloc 5 | OK (téléphone 24/12/2026, web 25/12/2026) |
| CT-16-019 | Préférences : rappels désactivés, aucun rappel, confirmation et annulation toujours envoyées ; SMS obligatoires signalés comme non désactivables | US-045, RG-049 | 6, 7 | Auto (intégration) + Manuel | P1 | Tests d'intégration ; bloc 6 | OK (25/12/2026) |
| CT-16-020 | Notifications de l'application : même information que le SMS ; marquer comme lue | US-046 | 6, 7 | Auto (API) + Manuel | P1 | Tests d'API ; bloc 2 | OK (25/12/2026) |
| CT-16-021 | Agenda (portail pro, Seneya Pro) : rendez-vous avec statut en couleur, icône et mot, « Patient » et code ; blocage d'une plage avec deux rendez-vous refusé avec leur liste, puis accepté après leur annulation | US-041 c2, US-040, RG-045, D9 | 5, 7, 8 | Auto (intégration, Vitest) + Manuel | `seed.pro01`, `seed.secretary` | Tests d'intégration, Vitest ; blocs 2 et 8 | OK (25/12/2026) |
| CT-16-022 | Suspension d'un praticien ou d'un établissement avec annulation demandée : rendez-vous à venir annulés, SMS ; sans annulation : plus de réservation, rendez-vous conservés | D10 | 5 | Auto (intégration) + Manuel (facultatif) | Tests, `platform-admin` | Tests d'intégration des suspensions ; bloc 8 | OK (local) |
| CT-16-023 | Isolation : rendez-vous d'un établissement invisibles depuis un autre ; d'un patient invisibles d'un autre patient ; portée patient figée | D6 | 4 | Auto (intégration croisée, architecture) | Tests | `BookingRlsAndConstraintTests` (établissements, patients, portée système), `PatientContextArchitectureTests`, `BookingArchitectureTests` | OK (local) |
| CT-16-024 | Matrice des politiques des routes nouvelles (anonyme, patient, responsable, autre patient, praticien, secrétaire, accueil, autre établissement) ; égalité `x-policy` ; `Idempotency-Key` ; routes de la Gateway | POL-100, POL-102, POL-120, POL-150 à POL-152 | 4, 5, 6 | Auto (API, `ContractCoverageTests`, Gateway) | Tests | `ContractCoverageTests` (Appointment, Notification), `Healthy.Gateway.Tests` | OK (local) |
| CT-16-025 | Contrats d'événements : `appointment.booked`, `appointment.cancelled.v2`, `appointment.rescheduled.v2`, `appointment.slot-released`, `notification.delivery-failed` conformes à leur fiche (aucun téléphone, motif ni texte libre) | Catalogue § 6 | 4, 5, 6 | Auto (tests de contrat) | Tests | `PlatformEventContractTests`, `EventClassificationRulesTests` | OK (local) |
| CT-16-026 | Ancien modèle retiré : routes `/api/appointments/...` absentes, `legacy-endpoints.txt` réduite, aucun événement `Appointment*IntegrationEvent` ancien | D1 | 4 | Auto (`ContractCoverageTests`, architecture) | Tests | `ContractCoverageTests`, tests d'architecture | OK (local) |
| CT-16-027 | Parcours de bout en bout : recherche, fiche, réservation, confirmation, Mes rendez-vous, déplacement, annulation, offre à l'inscrit | US-031 à US-037 | 10 | Auto (E2E) | Test | `BookingJourneyE2ETests` (job `e2e`) | OK (local) |
| CT-16-028 | Écrans (réservation, Mes rendez-vous, liste d'attente, notifications, préférences, agenda) lisibles, états vides et erreurs traduits, `fr` et `en`, web et téléphone | Spécifications § 5, D13 | 7, 8 | Manuel | P1, `seed.secretary` | Bloc 9 ; section « Campagne mobile » | OK sur téléphone (24/12/2026, `fr`) ; web et `en` à jouer ; web OK (25/12/2026), remarque ANO-16-010 |
| CT-16-029 | Enrôlement TOTP sur téléphone : bouton « Ajouter à mon application d'authentification » ouvre l'application avec le compte ; clé en secours ; e-mail d'invitation décrivant le parcours par ordinateur | ANO-15-014, D15 | 9 | Auto (rendu du gabarit) + Manuel (téléphone en USB) | `seed.estadmin` (nouveau compte invité) | Tests du gabarit de page et d'e-mail ; section « Campagne mobile » | OK (téléphone 24/12/2026, e-mail 25/12/2026) |
| CT-16-030 | Clé d'accès : enrôlement après une connexion par mot de passe et TOTP ; connexion suivante au portail pro et à Seneya Pro par l'empreinte, sans TOTP, claim `mfa_required` satisfait ; secours par mot de passe et TOTP ; clé retirée par le support | ANO-15-014, D16 | 9 | Auto (export du realm, fournisseur) + Manuel (téléphone en USB, ordinateur) | `seed.estadmin` | Tests de configuration du realm ; section « Campagne mobile » | OK (téléphone 24/12/2026) ; retrait par le support : TOTP OK (25/12/2026), clé d'accès par `SupportRemovalAuditIT` |
| CT-16-031 | « Mot de passe oublié » d'un compte avec TOTP : le code est demandé avant le nouveau mot de passe | D16, sécurité § 2.4 | 9 | Auto (Keycloak) + Manuel | `pro-estab-admin` | `ResetPasswordMfaIT` ; « Campagne mobile », clé d'accès, étape 8 | OK (24/12/2026) |
| CT-16-032 | Compte connecté par mot de passe seul qui devient administrateur d'établissement : sessions fermées, portail pro avec bandeau de reconnexion | Sécurité § 2.4 | 9, 10 | Auto (E2E, Keycloak, Staff) + Manuel | `seed.pro10`, `seed.estadmin` | `SecondFactorSessionE2ETests`, `SecondFactorPathsIT`, `KeycloakProfessionalIdentityAdminTests` ; bloc 10 | OK (25/12/2026) |
| CT-16-033 | Retrait d'un second facteur : trace d'administration (auteur, compte, date, adresse IP, sans contenu) | Sécurité § 7 | 9 | Auto (Keycloak) + Manuel | Support | `ProRealmConfigurationIT`, `SupportRemovalAuditIT` ; bloc 10 | OK (25/12/2026) |
| CT-16-034 | Copie hors connexion chiffrée, sans acte ni motif, à jour après un déplacement fait dans l'application | US-034 c2, REV-15-007 | 8 | Auto (Core) + Manuel | P1 (téléphone) | `AppointmentSecureCacheTests`, `AppointmentLocalTests`, `AppointmentCacheUpdateTests` ; « Campagne mobile », application Patient, étapes 7 et 8 | OK (24/12/2026) |
| CT-16-035 | Compte supprimé (et proche sans autre responsable) : rendez-vous à venir annulés, créneaux libérés, inscriptions closes, motifs effacés ; proche qui garde un responsable : inchangé | US-006, REV-16-009 | 5 | Auto (intégration) | Tests | `ReviewFixesTests`, `BookingApiTests`, `AccountDeletionTests` (Patient) | OK (local) |
| CT-16-036 | Motif d'annulation visible par le patient ou son responsable et par l'établissement, dans le détail d'un rendez-vous annulé seulement ; absent des listes, de l'agenda et du SMS | V11, REV-16-011 | 4, 7, 8 | Auto (API, Vitest, Core) + Manuel | P1, `seed.secretary` | Bloc 5, étapes 7 à 10 | OK (25/12/2026) |
| CT-16-037 | Consentement au traitement retiré : recherche possible, réservation refusée avec un lien pour le rétablir ; rétabli : réservation acceptée | US-005 c1, RG-009 | 4, 7, 8 | Auto + Manuel | P1 | Bloc 4, étapes 1 à 3 | OK (25/12/2026, web) |
| CT-16-038 | Profil sans sexe (soi ou proche) : réservation refusée, champ à compléter indiqué | US-003 c1, RG-005 | 4, 7, 8 | Auto + Manuel | P1 | Bloc 4, étapes 4 à 7 | OK (25/12/2026, web) |
| CT-16-039 | Suppression du compte avec un rendez-vous à venir : proposition de l'annuler d'abord, effet annoncé | US-006 c2 | 7, 8 | Auto + Manuel | P1 | Bloc 5, étape 6 | OK (25/12/2026) |

## Pas-à-pas des cas manuels

« G1 » à « G7 » renvoient aux « Gestes répétés ».

### Bloc 1. Conditions et refus (CT-16-005, 006, 008)

Fenêtre privée, **sans connexion**.

| # | Action | Résultat attendu |
| --- | --- | --- |
| 1 | Fiche d'[**Awa Coulibaly**](http://localhost:4201/directory/professionals/91f9bce3-1815-4fb1-9458-1fc29255c0f8) (`seed.pro07`, G1), choisir un créneau d'un jeudi (G2) | « Conditions de réservation » avant toute réservation : « Tarif : 12000 XOF », « Paiement sur place », annulation sans frais jusqu'à 24 h avant (CT-16-008) |
| 2 | Lire le texte au-dessus de **Réserver ce créneau**, puis cliquer sur ce bouton | « La réservation demande de vous connecter. », puis page de connexion par téléphone. Ne pas se connecter : revenir en arrière |
| 3 | Fiche de [**Mariam Diallo**](http://localhost:4201/directory/professionals/e09af102-669b-47c7-9154-8b093a864dbd) (`seed.pro04`, G1), section « Créneaux disponibles » | Aucun créneau et « Réservation en ligne bientôt disponible pour cet établissement. » (CT-16-005). Même message chez Serge Kacou (`seed.pro06`), qui n'a aucune plage |
| 4 | Fiche **non publiée** d'Akissi Nguessan : ouvrir [cette adresse](http://localhost:4201/directory/professionals/5bc2450d-255b-4493-81f7-7ba9a4ac7554) | « Cette fiche n'existe pas ou n'est plus publiée. » (CT-16-006) |

### Bloc 2. Réservation (CT-16-001, 002, 020, 021)

| # | Action | Résultat attendu |
| --- | --- | --- |
| 1 | A (P1) : fiche d'Awa Coulibaly, un créneau du prochain jeudi, **Réserver ce créneau** | « Récapitulatif du rendez-vous » : pour qui, praticien, lieu, date et heure, tarif, « Paiement sur place », « Conditions d’annulation » |
| 2 | **Confirmer le rendez-vous** ; noter le code | « Rendez-vous confirmé, code RV-XXXXXX. » (CT-16-002) |
| 3 | Attendre 20 secondes, puis lire les SMS de P1 (G6) | « Seneya : RDV RV-XXXXXX confirme le … a … avec Awa Coulibaly, Site principal. » : sans accent, 160 caractères au plus, ni motif ni spécialité |
| 4 | A : **Notifications** | Même contenu que le SMS, « Non lue » ; **Marquer comme lue** la fait passer en lue ; **Voir le rendez-vous** ouvre le détail (CT-16-020) |
| 5 | C (`seed.pro07`) : **Agenda**, **Semaine**, **Suivant** jusqu'à la semaine du rendez-vous | Rendez-vous avec statut en couleur, icône et mot (« Confirmé »), « Patient » et le code, **jamais le nom** (CT-16-021) |
| 6 | **Concurrence (CT-16-001)** : A et B ouvrent la fiche d'Awa Coulibaly et vont jusqu'au récapitulatif du **même** créneau, sans confirmer | Les deux récapitulatifs sont affichés |
| 7 | A confirme, **puis** B confirme | A : confirmé. B : « Ce créneau vient d’être pris. » et « Créneaux suivants » (trois au plus) |
| 8 | **Remise en état** : A annule les rendez-vous des étapes 2 et 7 (G4) | Les trois rendez-vous avec Aya Konaté restent seuls à venir |

### Bloc 3. Limites et proche (CT-16-004, 007)

| # | Action | Résultat attendu |
| --- | --- | --- |
| 1 | A (P1) : fiche d'**Aya Konaté** (`seed.pro01`), acte « Consultation de pédiatrie », un créneau d'un mercredi, réserver pour « Moi » et confirmer | « La limite de 3 rendez-vous à venir avec ce praticien est atteinte. Annulez-en un avant d’en réserver un autre. » |
| 2 | A : **Mes rendez-vous**, noter la date du premier rendez-vous avec Aya Konaté (un mercredi à 8:00) | |
| 3 | C (`seed.pro07`) : plage temporaire (G5) : Mercredi, 08:00 à 08:30, valide seulement à cette date | « Plage créée. » |
| 4 | A : fiche d'Awa Coulibaly, créneau de 8:00 de cette date, réserver pour « Moi » et confirmer | « Cette personne a déjà un rendez-vous à la même heure. » (deux établissements différents) |
| 5 | **Proche (CT-16-007)** : même créneau, « Pour qui » : **Emma Kouassi**, confirmer | Rendez-vous confirmé au nom d'Emma Kouassi |
| 6 | Lire les SMS de P1, puis de P2 (G6) | Le SMS est arrivé à P1 seulement |
| 7 | **Remise en état** : A annule le rendez-vous d'Emma (G4) ; C supprime la plage du mercredi (G5) | « Plage supprimée. » |

### Bloc 4. Consentement et profil (CT-16-037, 038)

| # | Action | Résultat attendu |
| --- | --- | --- |
| 1 | A (P1) : **Mon compte**, **Mes consentements**, personne « Moi-même », ligne « Traitement des données personnelles », **Retirer** et confirmer | « Consentement retiré. » ; bandeau « Sans vos consentements d'inscription, seule la recherche de professionnels est possible. » (CT-16-037) |
| 2 | Attendre 10 secondes ; fiche d'Awa Coulibaly, choisir un créneau, aller jusqu'à **Confirmer le rendez-vous** | La recherche et la fiche fonctionnent ; la réservation est refusée : « Pour réserver, vous devez accepter le traitement de vos données. La recherche et l’annulation restent possibles. » et le lien **Voir mes consentements** |
| 3 | Suivre ce lien, **Rétablir** le consentement, attendre 10 secondes, refaire la réservation | « Consentement rétabli. », puis rendez-vous confirmé |
| 4 | **Mon compte**, **Mon profil**, **Modifier mon profil**, Sexe : « Non renseigné », **Enregistrer** | « Profil enregistré. » et « Profil incomplet » avec « Sexe » (CT-16-038) |
| 5 | Attendre 10 secondes, réserver un autre créneau d'Awa Coulibaly pour « Moi » | « Le profil du patient doit être complété avant de réserver. », « Informations manquantes : » Sexe, lien **Compléter mon profil** |
| 6 | Suivre ce lien, Sexe : « Femme », **Enregistrer**, attendre 10 secondes, réserver | Rendez-vous confirmé |
| 7 | **Proche** : **Mon compte**, **Mes proches**, Emma, **Modifier**, Sexe « Non renseigné », **Enregistrer** ; réserver pour Emma | Refus, avec le lien **Compléter la fiche de ce proche** |
| 8 | **Remise en état** : Emma, Sexe « Femme » ; annuler les rendez-vous pris aux étapes 3 et 6 | Consentement accordé, deux profils complets |

### Bloc 5. Mes rendez-vous (CT-16-012, 014, 015, 016, 018, 036, 039)

| # | Action | Résultat attendu |
| --- | --- | --- |
| 1 | A (P1) : réserver un créneau d'Awa Coulibaly le jeudi (G3), à plus de 24 h ; noter le code. Ouvrir **Mes rendez-vous** | « À venir » : quatre rendez-vous, du plus proche au plus lointain ; « Passés et annulés » : dont Nadège Ahoussou ; filtre « Pour qui » (Moi, Emma Kouassi, Tout le monde) (CT-16-012) |
| 2 | **Voir le détail** du nouveau rendez-vous | Praticien, lieu, heure, tarif, « Paiement sur place », « Annulation sans frais jusqu’au … » ; **Annuler le rendez-vous**, **Déplacer**, **Ajouter au calendrier** |
| 3 | **Ajouter au calendrier**, ouvrir le fichier `.ics` téléchargé avec le Bloc-notes | Titre « Rendez-vous Seneya », praticien, lieu, début et fin ; **ni acte ni motif** (CT-16-018) |
| 4 | **Déplacer**, choisir une autre heure, **Confirmer le déplacement** ; puis lire les SMS de P1 (G6) | « Rendez-vous déplacé. », même code, SMS de déplacement ; sur la fiche, l'ancienne heure est de nouveau proposée (CT-16-016) |
| 5 | **Déplacement en échec** : A, **Déplacer**, choisir une heure **sans confirmer** ; B (P2) réserve cette même heure chez Awa Coulibaly ; A confirme | « Ce créneau vient d’être pris. » et « Votre rendez-vous initial est conservé. » ; B annule ensuite son rendez-vous |
| 6 | A : **Mon compte**, **Supprimer mon compte** | « Rendez-vous à venir (les vôtres et ceux de vos proches) : 4. Vous pouvez les annuler avant de demander la suppression. », lien **Mes rendez-vous** ; « Ce qui se passe » annonce l'annulation à 30 jours (CT-16-039). **Ne pas confirmer** la suppression |
| 7 | A : annuler le rendez-vous d'Awa Coulibaly (G4) avec le motif « Essai de recette » ; lire les SMS de P1 (G6) | « Rendez-vous annulé. », SMS d'annulation **sans le motif** ; l'heure est de nouveau proposée sur la fiche (CT-16-014) |
| 8 | A : **Mes rendez-vous**, « Passés et annulés », puis **Voir le détail** | Motif **absent de la liste**, présent dans le détail : « Motif de l’annulation : Essai de recette », « Annulé par vous ou votre responsable. » (CT-16-036) |
| 9 | C (`seed.pro07`) : **Agenda**, vue **Jour** à la date du rendez-vous, puis **Détail** sur la ligne « Annulé » | Motif absent de l'agenda, présent dans le panneau « Rendez-vous » |
| 10 | **Par l'établissement (CT-16-015)** : C, se déconnecter puis se connecter en `seed.secretary` ; **Agenda**, aller à la date du **troisième** (dernier) rendez-vous de P1 avec Aya Konaté ; **Détail**, motif « Essai du secrétariat », **Annuler le rendez-vous** et confirmer | « Rendez-vous annulé. », plus de bouton d'annulation ; SMS à P1 sans motif ; chez P1, détail : « Annulé par l’établissement. » et le motif |
| 11 | Lire les SMS de P2 (G6) | P2, inscrit sur la liste d'attente d'Aya Konaté, reçoit une offre pour ce créneau : normal, ne pas la prendre |
| 12 | **Remise en état** : A réserve de nouveau l'heure de l'étape 10 chez Aya Konaté | Trois rendez-vous à venir avec Aya Konaté |

### Bloc 6. SMS, rappels, préférences, échec d'envoi (CT-16-009, 010, 014, 019)

À jouer avant 21:00, heure d'Abidjan. Le rappel part **2 h avant** : la plage temporaire est placée 2 h 10 plus tard, pour n'attendre que 10 minutes.

| # | Action | Résultat attendu |
| --- | --- | --- |
| 1 | C (`seed.pro07`) : plage temporaire (G5) du **jour même**, début = heure d'Abidjan + 2 h 10 (arrondie à 5 minutes), fin = début + 1 h, valide aujourd'hui seulement. Exemple à 14:20 : 16:30 à 17:30 | « Plage créée. » |
| 2 | A (P1) : réserver le **premier** créneau (16:30 dans l'exemple) ; noter le code. Lancer C1 | Confirmation `sent` ; un rappel `scheduled` à 14:30 ; aucun rappel « veille 18 h », déjà passé |
| 3 | Attendre l'heure du rappel et 30 secondes ; lire les SMS de P1 (G6) et **Notifications** | SMS de rappel, sans motif ni spécialité, et notification de même contenu (CT-16-009) |
| 4 | A : détail de ce rendez-vous, **Annuler le rendez-vous** | Avertissement « Le délai d’annulation sans frais est dépassé. … aucun frais ne vous est demandé. » ; **Confirmer l’annulation** réussit (CT-16-014) |
| 5 | A : **Mon compte**, **Préférences** | « Rappels par SMS (la veille et 2 h avant le rendez-vous) » ; « SMS toujours envoyés » (confirmation, annulation, déplacement), « Ces SMS ne peuvent pas être désactivés. » ; **aucune ligne e-mail** |
| 6 | Décocher les rappels, **Enregistrer** ; réserver le **second** créneau (17:00) | « Préférences enregistrées. » ; SMS de **confirmation** reçu |
| 7 | Une minute après l'heure du rappel (15:00 dans l'exemple) : lancer C1 et lire les SMS de P1 (G6) | Rappel `cancelled`, **aucun SMS de rappel** (CT-16-019). Pendant l'attente, jouer les étapes 9 à 12 |
| 8 | A : annuler ce rendez-vous, puis réactiver les rappels et **Enregistrer** | SMS d'**annulation** reçu malgré la préférence |
| 9 | A : réserver chez Awa Coulibaly un **jeudi à 9:30** (à plus d'un jour) ; lancer C1 | Deux rappels `scheduled` : mercredi 18:00 et jeudi 7:30 |
| 10 | Déplacer ce rendez-vous à 11:00, puis relancer la commande ; l'annuler, puis la relancer | Déplacé : rappels à 18:00 la veille et 9:00 ; annulé : rappels `cancelled` |
| 11 | **Échec (CT-16-010)** : lancer C2 avec `provider_error` ; A réserve un créneau d'un jeudi ; attendre **7 minutes**, en relançant C1 | Confirmation : `Attempts` passe de 1 à 2 (après 1 minute) puis 3 (après 5 minutes), et `Status` à `failed` ; aucun SMS ni notification ; le rendez-vous reste visible |
| 12 | Lancer C2 avec `none` ; annuler le rendez-vous | SMS d'annulation reçu |
| 13 | **Remise en état** : C supprime la plage du jour (G5) | Rappels actifs, SMS normaux, plages du jeu seules |

### Bloc 7. Liste d'attente (CT-16-017)

Le bouton d'inscription apparaît quand un praticien **réservable** n'a plus de créneau sur les jours affichés. On vide donc un jeudi d'Awa Coulibaly par un blocage.

| # | Action | Résultat attendu |
| --- | --- | --- |
| 1 | C (`seed.pro07`) : **Agenda**, **Gérer les disponibilités**, **Ajouter un blocage** : le prochain jeudi, de 09:00 à 13:00, **Enregistrer** | « Blocage ajouté. » |
| 2 | A (P1) : fiche d'Awa Coulibaly, sans avancer dans les jours | « Aucun créneau disponible sur cette période. » et **Me prévenir quand un créneau se libère** |
| 3 | Cliquer sur ce bouton, laisser les dates vides, **M’inscrire** ; puis **Mes rendez-vous**, « Mes inscriptions » | « Vous êtes sur la liste d’attente. … » ; inscription visible |
| 4 | **Me retirer** et confirmer | « Inscription retirée. » |
| 5 | C : **Lever le blocage** | « Blocage levé. » ; créneaux de nouveau proposés |
| 6 | **Offre** : A annule son **dernier** rendez-vous avec Aya Konaté (noter date et heure) ; attendre 20 secondes ; lire les SMS de P2 et de P1 (G6) | P2 (déjà inscrit) reçoit un SMS d'offre avec un lien `/rendez-vous/offre/…` et une notification ; P1 ne reçoit que son annulation |
| 7 | A réserve aussitôt ce même créneau chez Aya Konaté ; puis B (P2) : **Notifications**, **Voir l’offre** | « Ce créneau a déjà été réservé. » : l'offre ne retient pas le créneau |
| 8 | A annule encore ce rendez-vous ; B ouvre la **nouvelle** offre | « Un créneau s’est libéré », « Offre valable jusqu’à … » (30 minutes) |
| 9 | B confirme | Rendez-vous confirmé pour P2 |
| 10 | Passage au second inscrit après 30 minutes | **Tests automatiques seulement** : le délai n'est pas réglable et le jeu n'a pas de troisième patient |
| 11 | **Remise en état** : B annule son rendez-vous ; C3 | Jeu rétabli : trois rendez-vous de P1, P2 inscrit |

### Bloc 8. Agenda, blocage, suspension (CT-16-021, 022)

| # | Action | Résultat attendu |
| --- | --- | --- |
| 1 | B (P2) : réserver chez Aya Konaté, « Consultation de pédiatrie », à 8:30 le jour du **premier** rendez-vous de P1 (qui est à 8:00) | Rendez-vous confirmé |
| 2 | C (`seed.secretary`) : **Agenda**, praticien « Aya Konaté », vue **Jour** à cette date ; puis vues **Semaine** et **Mois** | Deux rendez-vous à 8:00 et 8:30, « Confirmé », « Patient » et le code, jamais de nom ; compteurs dans le mois |
| 3 | **Gérer les disponibilités**, praticien « Aya Konaté », **Ajouter un blocage** à cette date, de 08:00 à 09:00, **Enregistrer** | **Refus** : « Rendez-vous à traiter avant de bloquer cette période : » et la liste des deux (CT-16-021) |
| 4 | **Retour à l’agenda**, annuler les deux rendez-vous (**Détail**, **Annuler le rendez-vous**), puis refaire l'étape 3 | « Blocage ajouté. » ; 8:00 et 8:30 ne sont plus proposés sur la fiche |
| 5 | **Lever le blocage** | Créneaux de nouveau proposés |
| 6 | **Suspension (CT-16-022)** : A réserve chez Awa Coulibaly. Fenêtre privée : `http://localhost:4300`, `platform-admin`, **Suspensions**, type « Professionnel », rechercher « Coulibaly », **Choisir**, motif « Essai de recette », cocher « Annuler et rembourser intégralement les rendez-vous à venir », **Suspendre** | « Suspension enregistrée » ; après quelques secondes, rendez-vous de P1 annulé et SMS d'annulation ; fiche d'Awa Coulibaly non publiée |
| 7 | Même écran : **Lever la suspension** | « Suspension levée » ; fiche et créneaux de retour après quelques secondes ; le rendez-vous reste annulé |
| 8 | **Remise en état** : aucune, les blocs 9 et 10 ne dépendent pas des rendez-vous de P1. Pour rejouer la campagne : C3, après avoir lu sa note (TOTP) | |

### Bloc 9. Écrans (CT-16-028)

| # | Action | Résultat attendu |
| --- | --- | --- |
| 1 | A : choisir **English** dans « Langue », puis ouvrir la fiche d'Awa Coulibaly, le récapitulatif, `/rendez-vous`, un détail, `/notifications`, `/preferences`, `/consents`, `/account-deletion` | Tout est traduit ; aucun texte technique (du type `appointments.mine.title`) ; noms, dates et heures corrects |
| 2 | C (`seed.secretary`) : **English**, puis `/agenda` et `/agenda/availability` | Idem |
| 3 | États vides : **Mes rendez-vous** de P2 ; agenda d'un dimanche | « Aucun rendez-vous à venir. » ; « Aucune plage ni rendez-vous ce jour. » |
| 4 | F12 puis Ctrl+Maj+M : largeur 390 (téléphone) puis 768 (tablette), sur les mêmes écrans | Rien ne se recouvre, aucun défilement horizontal, menu **Mon compte** utilisable, boutons lisibles |
| 5 | Fiche d'**Aya Konaté** : liste « Acte » et jours | L'acte « Consultation de pédiatrie longue (45 min) » s'affiche en entier ; jours en colonnes égales (ANO-16-006) |
| 6 | **Remise en état** : revenir en **Français** | |

### Bloc 10. Sessions fermées et trace d'administration (CT-16-029, 030, 032, 033)

Jean-Marc Yapi (`seed.pro10`), connecté par mot de passe seul, devient administrateur d'un établissement : sa session doit être fermée et le TOTP exigé.

| # | Action | Résultat attendu |
| --- | --- | --- |
| 1 | D (nouveau navigateur) : portail pro, `seed.pro10@recette.seneya.local` ; rester connecté | Connecté sans TOTP |
| 2 | C : `seed.estadmin` (TOTP) ; **Mon établissement**, **Membres et invitations**, **Inviter un membre** : `seed.pro10@recette.seneya.local`, rôle « Administrateur », **Envoyer l’invitation** | « Invitation envoyée à seed.pro10@recette.seneya.local. » |
| 3 | Mailpit : ouvrir l'e-mail « Invitation à rejoindre un établissement sur Seneya » adressé à `seed.pro10` | L'e-mail demande d'utiliser un **ordinateur** à la première connexion et de scanner le QR code avec le téléphone (CT-16-029) |
| 4 | Copier le lien de l'e-mail dans D, **Accepter l’invitation** ; garder l'onglet ouvert et naviguer de temps en temps | Dans les 5 minutes : « Votre session est terminée. Reconnectez-vous pour continuer : une double authentification peut vous être demandée. » (CT-16-032) |
| 5 | **Se reconnecter** | Mot de passe, puis enrôlement du TOTP ; enregistrer aussi une clé d'accès si le poste le permet (Windows Hello), sinon **Annuler** ; retour au portail |
| 6 | Ouvrir de nouveau le lien de l'invitation dans D | « Invitation déjà acceptée. » et **Ouvrir mon établissement** |
| 7 | **Retrait par le support (CT-16-030, 033)** : `http://localhost:8080/admin` (`admin` / `admin`), choisir le realm **professionals**, **Users**, `seed.pro10`, onglet **Credentials** : supprimer `otp` (et la clé d'accès s'il y en a une) ; onglet **Sessions** : **Logout all sessions** | Identifiants retirés, session de D fermée dans les 5 minutes |
| 8 | Console, **Events**, onglet **Admin events** | Une ligne par suppression (`users/…/credentials/…`) et une pour la fermeture des sessions (`users/…/logout`), avec auteur, date et adresse IP, **sans contenu** (CT-16-033) |
| 9 | D : se connecter de nouveau en `seed.pro10` | Mot de passe, puis **nouvel** enrôlement du TOTP |
| 10 | **Remise en état** : C (`seed.estadmin`), **Membres et invitations**, ligne `seed.pro10`, **Retirer** | « Membre retiré. » ; la trace d'administration, elle, se perd si Keycloak est recréé (condition avant production) |

## Campagne mobile (téléphone réel en USB)

Elle couvre **CT-16-013** (hors connexion), **CT-16-018** (calendrier), **CT-16-028** (écrans mobiles), **CT-16-029** (enrôlement TOTP) et **CT-16-030** (clé d'accès). Procédure de mise en place **identique à celle de l'itération 15** ([cahier 15](iteration-15.md), « Campagne mobile », étapes 1 à 10) : téléphone en débogage USB, arrêt de k3s, pile Compose (sans `HEALTHY_KC_HOSTNAME`), rôle `healthy_appointment_system`, jeu de données par `Seed` avec `E2E__GatewayBaseUrl=http://localhost:5160` (volet réservation compris), redirections `adb reverse tcp:5160 tcp:5160` et `adb reverse tcp:8080 tcp:8080` (à refaire après chaque reconnexion), installation des applications Debug (`-p:HealthyDevHost=localhost`), P1 inscrite par code SMS. **Pour la clé d'accès** : l'hôte Keycloak doit être `localhost` (contexte sécurisé, par `adb reverse`) ou l'hôte de recette en TLS reconnu par le téléphone ; l'identifiant de partie de confiance du realm est l'hôte de Keycloak (voir `HEALTHY-Securite.md`, § 2.4).

### Application Patient (CT-16-013, 018, 028 ; P1)

| # | Action | Résultat attendu |
| --- | --- | --- |
| 1 | Fiche de `seed.pro07`, choisir un acte et un créneau | « Récapitulatif » (personne, praticien, lieu, heure, tarif, « Paiement sur place. ») ; **Confirmer le rendez-vous** : « Rendez-vous confirmé », SMS dans Mailpit |
| 2 | **Mes rendez-vous** | À venir puis passés, par personne ; détail, **Annuler le rendez-vous**, **Déplacer**, **Ajouter à mon calendrier**, **Partager la fiche du praticien** |
| 3 | **Hors connexion (CT-16-013)** : fermer les rendez-vous, couper la Gateway fiche ouverte (le mode avion ne coupe pas `adb reverse` : voir les constats de méthode du cahier 15 : retirer la redirection de la Gateway **fiche ouverte**, puis rouvrir) | **Prochains rendez-vous** affichés avec « Données du <date> » ; appareil déverrouillé sans serveur : « Mes rendez-vous (hors connexion) » |
| 4 | Hors connexion, ouvrir un rendez-vous | « Connexion nécessaire pour annuler » et « Connexion nécessaire pour déplacer » |
| 5 | Rétablir la redirection, **Ajouter à mon calendrier** (CT-16-018) | Événement sans motif ni acte (titre « Rendez-vous Seneya », praticien, lieu, heure) ouvert par l'agenda du téléphone ou le partage |
| 6 | Notifications et préférences (« Recevoir les rappels de rendez-vous ») | Même contenu que le SMS ; aucune ligne e-mail |
| 7 | **CT-16-034** : en ligne, ouvrir « Mes rendez-vous », **Déplacer** un rendez-vous, puis couper la Gateway et rouvrir | La copie montre la **nouvelle** heure seulement ; ni acte, ni motif, ni montant |
| 8 | Se déconnecter, se reconnecter, sans Gateway pour la liste | La copie précédente est effacée |

### Seneya Pro (CT-16-021, 029, 030)

| # | Action | Résultat attendu |
| --- | --- | --- |
| 1 | Connexion de `seed.pro01`, onglet **Agenda**, vue **Semaine** | Rendez-vous en lecture : statut en couleur, icône et mot, « Patient » et le code |
| 2 | Compte neuf invité par e-mail (Mailpit) : ouvrir l'invitation | L'e-mail décrit le parcours nominal : première connexion sur **ordinateur**, QR code scanné par le téléphone |

#### TOTP et clé d'accès sur téléphone (CT-16-029, 030, 031)

Préalable : pile locale avec Keycloak **recréé** (`docker compose up -d --build --force-recreate keycloak` ; un realm existant n'est pas réimporté, voir le [RUNBOOKS](../../RUNBOOKS.md), « Réimport des realms Keycloak ») ; téléphone en USB, verrouillage par empreinte, Chrome à jour ; `HEALTHY_KC_HOSTNAME` par défaut.

| # | Action | Résultat attendu |
| --- | --- | --- |
| 1 | `adb reverse` pour les ports 8080, 4202, 5160 et 8025 | `adb reverse --list` montre les quatre |
| 2 | Chrome du téléphone : `http://localhost:4202`, `pro-estab-admin` / `pro-dev-password` (compte sans TOTP ; sinon le retirer) | Page d'enrôlement aux couleurs Seneya, **Ajouter à mon application d’authentification**, clé en secours, QR code |
| 3 | Toucher le bouton, revenir, saisir le code | L'application d'authentification propose « Seneya Pro » ; puis « Ajouter une clé d’accès (facultatif) » avec « Annuler » |
| 4 | **Enregistrer**, empreinte, nommer la clé | Retour au portail, connecté |
| 5 | Se déconnecter, choisir la clé d'accès, empreinte | Connecté sans mot de passe ni TOTP |
| 6 | Seneya Pro (APK Debug, `-p:HealthyDevHost=localhost`), clé d'accès puis empreinte | Retour dans l'application, agenda |
| 7 | Secours : identifiant et mot de passe | Code TOTP demandé, puis connecté, sans nouvelle proposition sur ce navigateur |
| 8 | **Mot de passe oublié** (CT-16-031), lien lu dans Mailpit | Code TOTP demandé avant le nouveau mot de passe |
| 9 | Retrait de la clé par le support ([RUNBOOKS](../../RUNBOOKS.md), « Téléphone perdu d'un professionnel ») | Connexion suivante par mot de passe et TOTP |
| 10 | APK Release (job `mobile`) | Aucun trafic en clair |

**Repli** : si à l'étape 6 la clé n'est pas proposée ou échoue alors que l'étape 5 réussit, consigner : clé d'accès au portail pro seulement, TOTP dans Seneya Pro.

**Recette** : le téléphone doit reconnaître le certificat de `auth.recette.seneya.local` ; le realm `professionals` du cluster doit être réimporté.

## Campagne

| CT | Date | Version testée | Testeur | Résultat | Anomalie | Commentaire |
| --- | --- | --- | --- | --- | --- | --- |
| CT-16-013 | 24/12/2026 | branche `iteration/16_reservation`, `f0ed6346`, pile locale, APK Debug | Utilisateur | OK |  | Liste datée, relue après redémarrage de l'application ; annulation et déplacement refusés hors connexion |
| CT-16-018 | 24/12/2026 | branche `iteration/16_reservation`, `f0ed6346`, pile locale, APK Debug | Utilisateur | OK (téléphone) |  | Événement ouvert dans l'agenda du téléphone |
| CT-16-028 | 24/12/2026 | branche `iteration/16_reservation`, `f0ed6346`, pile locale, APK Debug | Utilisateur | OK (téléphone, `fr`) | ANO-16-001 | Réservation, trois rendez-vous au plus, annulation, déplacement, notifications, préférences ; agenda de Seneya Pro : « Patient » et code |
| CT-16-028 | 25/12/2026 | `2d97fd62`, pile Compose locale | Utilisateur | OK (web, `fr` et `en`) | ANO-16-010 | Bloc 9 |
| CT-16-029 | 24/12/2026 | branche `iteration/16_reservation`, `f0ed6346`, pile locale, APK Debug | Utilisateur | OK (téléphone) |  | Le bouton ouvre l'application d'authentification avec « Seneya Pro » |
| CT-16-030 | 24/12/2026 | branche `iteration/16_reservation`, `f0ed6346`, pile locale, APK Debug | Utilisateur | OK (téléphone) |  | Clé d'accès acceptée dans Chrome et dans Seneya Pro : repli inutile. Étape 9 (retrait par le support) non jouée |
| CT-16-029 | 25/12/2026 | `2d97fd62`, pile Compose locale | Utilisateur | OK (e-mail) |  | Bloc 10, étape 3 |
| CT-16-030 | 25/12/2026 | `2d97fd62`, pile Compose locale | Utilisateur | Retrait par le support : OK (TOTP) |  | Bloc 10, étapes 7 et 9 ; aucune clé d'accès retirée à la main (couverte par `SupportRemovalAuditIT`) |
| CT-16-032 | 25/12/2026 | `2d97fd62`, pile Compose locale | Utilisateur | OK |  | Bloc 10, étapes 1 à 6 |
| CT-16-033 | 25/12/2026 | `2d97fd62`, pile Compose locale | Utilisateur | OK |  | Bloc 10, étape 8 ; suppression et fermeture des sessions tracées, sans contenu |
| CT-16-031 | 24/12/2026 | branche `iteration/16_reservation`, `f0ed6346`, pile locale, APK Debug | Utilisateur | OK |  | Code TOTP demandé avant le nouveau mot de passe |
| CT-16-034 | 24/12/2026 | branche `iteration/16_reservation`, `f0ed6346`, pile locale, APK Debug | Utilisateur | OK | ANO-16-002 | Nouvelle heure seule dans la copie ; après déconnexion, ni rendez-vous, ni code, ni session dans le stockage de l'application |
| CT-16-005 | 25/12/2026 | `1d2cc972`, pile Compose locale | Utilisateur | OK |  | Bloc 1, étape 3 : message prévu chez Mariam Diallo ; refus du paiement en ligne couvert par les tests |
| CT-16-006 | 25/12/2026 | `1d2cc972`, pile Compose locale | Utilisateur | OK |  | Bloc 1, étape 4 : fiche non publiée ; autres refus couverts par les tests |
| CT-16-008 | 25/12/2026 | `1d2cc972`, pile Compose locale | Utilisateur | OK |  | Bloc 1, étapes 1 et 2 : conditions affichées avant la connexion |
| CT-16-001 | 25/12/2026 | `605fe0b8`, pile Compose locale | Utilisateur | OK |  | Bloc 2, étapes 6 et 7 ; compte `+2250700000003`, créé pour le bloc, à la place de P1 (ANO-16-008) |
| CT-16-002 | 25/12/2026 | `605fe0b8`, pile Compose locale | Utilisateur | OK |  | Bloc 2, étapes 1 à 3 ; compte `+2250700000003` |
| CT-16-020 | 25/12/2026 | `605fe0b8`, pile Compose locale | Utilisateur | OK |  | Bloc 2, étape 4 ; compte `+2250700000003` |
| CT-16-021 | 25/12/2026 | `605fe0b8`, pile Compose locale | Utilisateur | OK (affichage) |  | Bloc 2, étape 5, portail pro ; refus du blocage au bloc 8 |
| CT-16-004 | 25/12/2026 | `a17fc6c8`, pile Compose locale | Utilisateur | OK |  | Bloc 3, étapes 1 à 4 |
| CT-16-007 | 25/12/2026 | `a17fc6c8`, pile Compose locale | Utilisateur | OK |  | Bloc 3, étapes 5 et 6 ; refus pour l'enfant d'un autre couvert par les tests |
| CT-16-037 | 25/12/2026 | `a17fc6c8`, pile Compose locale | Utilisateur | OK (web) |  | Bloc 4, étapes 1 à 3 ; compte `+2250700000003` |
| CT-16-038 | 25/12/2026 | `a17fc6c8`, pile Compose locale | Utilisateur | OK (web) |  | Bloc 4, étapes 4 à 7 ; compte `+2250700000003` ; volet « proche » joué avec un proche ajouté pour le cas |
| CT-16-012 | 25/12/2026 | `a17fc6c8`, pile Compose locale | Utilisateur | OK |  | Bloc 5, étapes 1 et 2 |
| CT-16-018 | 25/12/2026 | `a17fc6c8`, pile Compose locale | Utilisateur | OK (web) |  | Bloc 5, étape 3 |
| CT-16-016 | 25/12/2026 | `a17fc6c8` puis `aea431f1` (étape 5), pile Compose locale | Utilisateur | OK | ANO-16-009 (corrigée, revue) | Bloc 5, étapes 4 et 5 ; étape 5 rejouée après correction |
| CT-16-039 | 25/12/2026 | `aea431f1`, pile Compose locale | Utilisateur | OK (web) |  | Bloc 5, étape 6 ; suppression non confirmée |
| CT-16-014 | 25/12/2026 | `aea431f1`, pile Compose locale | Utilisateur | Avant le délai : OK |  | Bloc 5, étape 7 ; délai dépassé au bloc 6 |
| CT-16-036 | 25/12/2026 | `aea431f1`, pile Compose locale | Utilisateur | OK (web) |  | Bloc 5, étapes 7 à 10 |
| CT-16-015 | 25/12/2026 | `aea431f1`, pile Compose locale | Utilisateur | OK |  | Bloc 5, étape 10 ; transition interdite couverte par les tests |
| CT-16-009 | 25/12/2026 | `2d97fd62`, pile Compose locale | Utilisateur | OK |  | Bloc 6, étapes 1 à 3, 9 et 10 ; rappels `cancelled` après annulation constatés en base sur `RV-BCSTW5` (bloc 7) ; envoi constaté en base à l'heure prévue |
| CT-16-014 | 25/12/2026 | `2d97fd62`, pile Compose locale | Utilisateur | Délai dépassé : OK |  | Bloc 6, étape 4 |
| CT-16-019 | 25/12/2026 | `2d97fd62`, pile Compose locale | Utilisateur | OK |  | Bloc 6, étapes 5 à 8 ; étape 7 : rappel `cancelled` constaté en base, sans envoi |
| CT-16-010 | 25/12/2026 | `2d97fd62`, pile Compose locale | Utilisateur | OK |  | Bloc 6, étapes 11 et 12 ; trois essais puis `failed` constatés en base, envoi rétabli ensuite ; métrique couverte par les tests |
| CT-16-021 | 25/12/2026 | `2d97fd62`, pile Compose locale | Utilisateur | Blocage : OK |  | Bloc 8, étapes 1 à 5 |
| CT-16-022 | 25/12/2026 | `2d97fd62`, pile Compose locale | Utilisateur | OK |  | Bloc 8, étapes 6 et 7 ; annulations envoyées constatées en base ; C3 (étape 8) en échec, voir sa note |
| CT-16-017 | 25/12/2026 | `2d97fd62`, pile Compose locale | Utilisateur | OK |  | Bloc 7 ; étapes 1 à 5 jouées avec `seed.pro03` (Fatou Traoré) au lieu de `seed.pro07` ; étape 10 par les tests ; C3 reportée après le bloc 8 |

Téléphone : Xiaomi M2007J20CG, Android 12, Chrome 159.

## Anomalies

| Anomalie | CT | Constat | Cause | Correction | Statut |
| --- | --- | --- | --- | --- | --- |
| ANO-16-001 | CT-16-028 | Serveur injoignable et aucune copie locale : « Mes rendez-vous » affiche « aucun rendez-vous » | L'état vide ne distingue pas « rien à venir » de « rien de connu » | Message propre à l'absence de copie | Corrigé (tests Core) ; à revoir sur téléphone |
| ANO-16-002 | CT-16-034 | Après déconnexion, la dernière recherche et les favoris restent sur le téléphone | Cache de l'annuaire non effacé à la déconnexion | Effacement à la déconnexion | Corrigé (tests Core) ; à revoir sur téléphone |
| ANO-16-003 | Jeu `Seed` | Recherche d'un praticien sur deux sites : un site sans créneau peut être retenu ; le jeu échoue (« tooEarly ») | Choix du site par son nom, sans tenir compte de la prochaine disponibilité | Choix par disponibilité ou par distance selon le tri | Corrigé (intégration Directory), vérifié sur pile neuve le 24/12/2026 |
| ANO-16-004 | Jeu `Seed` | Échec au-delà de 5 minutes d'exécution | Jeton d'administration demandé une seule fois | Renouvellement du jeton | Corrigé (tests unitaires), vérifié sur pile neuve le 24/12/2026 |
| ANO-16-005 | CT-16-028 (web) | Web patient, connecté : le menu s'étale sur quatre lignes | Deux navigations de largeur égale, trois liens ajoutés à l'itération 16 | Écrans du compte regroupés dans un menu « Mon compte » ; navigation sous la première ligne sur écran étroit | Corrigé (Vitest, captures à trois largeurs) ; validé par l'utilisateur le 25/12/2026 |
| ANO-16-006 | CT-16-028 (web) | Fiche d'un praticien : l'acte choisi est coupé dans la liste, et le septième jour passe seul à la ligne | Largeur par défaut du champ ; jours de largeur variable | Champ sur toute la largeur (36rem au plus) ; jours en colonnes égales | Corrigé (captures, `fr` et `en`) ; à revoir par l'utilisateur |
| ANO-16-007 | Cahier (toute la campagne web) | Étapes impossibles à jouer sans deviner : adresse de la fiche non publiée absente, appels d'API sans commande, boîte Mailpit écrite avec « + », second facteur non annoncé ; liste d'attente décrite chez Serge Kacou, où le bouton n'apparaît pas | Cahier aligné sur les écrans, non rejoué pas à pas | Cahier repris, avec liens directs et trois commandes ; liste d'attente jouée sur un jeudi bloqué d'Awa Coulibaly | Corrigé le 25/12/2026 ; à confirmer pendant la campagne |
| ANO-16-008 | Campagne web, bloc 2 | P1 ne reçoit plus de code de connexion : quota de 5 par heure et par numéro atteint | Codes consommés par les essais du cahier ; limite par numéro fixe dans le code, même en développement | Option `max-sends-per-number` (5 par défaut), 50 sur la pile Compose | Corrigé (tests JUnit et intégration) ; effectif à la prochaine création de la pile |
| ANO-16-009 | CT-16-016 (bloc 5, étape 5) | Déplacement vers un créneau pris entre-temps : l'écran semble figé, seul le bouton se grise | Le message s'affiche en haut du panneau, sans couleur, hors de l'écran quand on clique sur le bouton du bas | Encadré d'avertissement entre le sélecteur et le bouton, qui reçoit le focus | Corrigé (Vitest) ; revu par l'utilisateur le 25/12/2026 |
| ANO-16-010 | CT-16-028 (bloc 9, étape 4) | Web patient sur écran étroit : le menu du haut s'affiche sur plusieurs lignes | Liens de navigation toujours affichés, avec retour à la ligne | Sur téléphone : bouton « Menu » regroupant les liens | Reporté à l'itération suivante (décision de l'utilisateur, 25/12/2026) ; rien ne se recouvre, menu utilisable |

## Synthèse

Statut : **campagne web et mobile jouée** les 24 et 25/12/2026 (campagne sur le cluster k3s non jouée). Cas automatisés (verts en local, CI de la PR à constater) : CT-16-003, 006, 011, 022 à 027, 035. Campagne mobile (24/12/2026) : 7 cas, réserves au tableau « Campagne ». Blocs 1 à 10 (25/12/2026) : tous les cas manuels web OK. Anomalie ouverte : ANO-16-010, reportée à l'itération suivante. Non joué à la main : passage au second inscrit après 30 minutes (CT-16-017) et retrait d'une clé d'accès par le support (CT-16-030), couverts par les tests automatiques. Décision : à prononcer par l'utilisateur à la clôture (revue de fin d'itération, CI de la PR verte).

Limites connues : paiement en ligne à l'itération 17 ; réservation et déplacement par le secrétariat, patients d'établissement (nom du patient dans l'agenda) à l'itération 18 ; aucun e-mail patient (préférence e-mail masquée) ; aucun rejeu d'un envoi en échec.
