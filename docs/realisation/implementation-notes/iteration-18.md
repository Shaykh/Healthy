# Iteration 18 - Notes de realisation

Accueil et facturation sur place : le secrétariat réserve pour un patient, l'accueil enregistre les arrivées, le praticien mène le rendez-vous à son terme, l'établissement encaisse et clôture, le patient retrouve ses factures et ses reçus. Plan : [planning/iteration-18-accueil-et-facturation-sur-place.md](../../../planning/iteration-18-accueil-et-facturation-sur-place.md) ; cahier : [recette/iteration-18.md](../recette/iteration-18.md).

Rédigée avec l'assistance d'une IA (Claude Code) : **à relire**.

## Portée

US-039 c2 (volet secrétariat), US-042 à US-044, US-062, US-065 à US-067, reçu de US-063 ; RG-008, RG-042, RG-044, RG-046, RG-065 à RG-068 ; US-011 (écran des actes) ; « fil de la journée » ; reprises ANO-17-003 et 006. **Exclus** : agrégateur réel, export comptable et statistiques, abonnements, tiers payant CMU, appel du patient depuis la file, fusion de dossiers, chiffrement, charge et AIPD (itération 19).

## Décisions initiales

**Référence de base** : branche `iteration/18_accueil_et_facturation`, `0dadd1a710ac4e8acdc499b7fed3c39f0b4d6287` (`git rev-parse HEAD`). Au démarrage de la Task 1, l'arbre portait `planning/README.md` modifié et le plan de l'itération non suivi.

Décisions du plan (résumé ; le plan fait foi) :

| ID | Décision (résumé) |
| --- | --- |
| D1 | Billing refondu (établissement, double RLS, écritures en ajout seul) ; ancien agrégat, routes, deux événements et anciennes factures supprimés (sauvegarde avant) |
| D2 | Patient non réclamé créé par le secrétariat ; rattaché à l'inscription (téléphone, nom, date de naissance) ; aucune révélation d'un dossier hors établissement |
| D3 | Réservation par le secrétariat : sur place seul, sans consentement ni profil complet, hors délai minimal ; attestation journalisée |
| D4 | Projection `establishment_patients` ; lectures limitées à ces liens, consultation journalisée |
| D5 | Nom affiché dans les événements `patient.*`, projeté dans Appointment et Billing, purgé à la suppression |
| D6 | `arrived`, `in_consultation`, `completed`, `no_show` ; arrivée le jour même ; absence à partir de 15 minutes, praticien ou accueil |
| D7 | Sans rendez-vous : créneau libre en cours ou suivant, jamais hors plage |
| D8 | Facture en ligne sur `appointment.booked` et `payment.succeeded`, sur place à l'arrivée ; une par rendez-vous ; tarif nul : aucune |
| D9 | Annulation, acompte retenu, absence, remboursement : facture ramenée aux sommes reçues (à valider par la comptabilité) |
| D10 | Encaissement `cash`, `mobile_money`, `card`, partiel, jamais au-delà ; écriture inverse motivée, une fois ; le motif ne quitte pas Billing |
| D11 | Reçu PDF (PDFsharp/MigraDoc), facture soldée, sans acte ni motif |
| D12 | Clôture calculée à la lecture sur la date d'enregistrement (Abidjan), par site et moyen, en ligne à part |
| D13 | Reprise par `appointment.snapshot` et `payment.snapshot` ; `appointment.booked` et `payment.succeeded` jamais republiés |
| D14 | « Fil de la journée » selon la maquette ; bande de sept jours à la place de la vue Semaine |

Précisions du plan pour le contrat (30/12/2026) :

| N° | Précision |
| --- | --- |
| P1 | `getInvoice` et `reverseSettlement` (POL-170) ; motif obligatoire (500 caractères), rendu par `getInvoice` seulement, jamais au patient |
| P2 | Secrétariat : `patientId`, `patientInformed: true`, `on_site` ; `BookedByPatientId` facultatif dans les événements |
| P3 | POL-157 `DeclareNoShow` pour `markNoShow` |
| P4 | `getQueue` : `siteId` obligatoire |
| P5 | `DisplayName` additif sur quatre événements `patient.*` ; `patient.registered-by-establishment` porte aussi le téléphone |
| P6 | `billing.invoice.settled` : notification de l'application seulement |

Décisions de l'utilisateur (30/12/2026, tranchées) : une seule itération (≈ 18 j/h) ; attestation de l'agent pour D3 (validée par le DPO, CR du 18/12/2026) ; noms transmis par les événements (D5, même CR ; « Validation par CR au 18/12/2026 » ; CR non versé au dépôt) ; D9 à confirmer par la comptabilité ; anciennes factures supprimées après sauvegarde ; vue Semaine remplacée.

## État de Flux

**Flux n'est pas installé au 30/12/2026** (branche `deploy/recette` et contrôleurs absents du cluster k3s, selon le plan et la clôture de l'itération 17 ; non revérifié à cette tâche). La version de l'itération 17 a été déployée à la main sur k3s et recettée le 30/12/2026.

## Validations attendues

| Quand | Validation |
| --- | --- |
| Point d'arrêt 1 (Tasks 1 à 3) | Clients régénérés (seconde passe sans effet) ; compilation Angular ; tests et compilation du Core mobile ; couverture du contrat (Billing, Appointment, Patient, Payment, Gateway, Shared, sans Docker) ; **contrat validé par l'utilisateur** |
| Point d'arrêt 2 (Tasks 4, 5) | Unitaires des solutions touchées ; intégration sous WSL en une passe |
| Point d'arrêt 3 (Tasks 6, 7) | Idem, Billing ; PDF vérifié sous Linux |
| Point d'arrêt 4 (Tasks 8, 9) | Exploitation, portail pro ; rendu en image à 390, 768 et 1 280 pixels |
| Point d'arrêt 5 (Tasks 10, 11) | Web patient, mobile, jeu et E2E |
| Point d'arrêt 6 (Task 12) | Documentation, revue de fin, campagne, CI de la PR |

## Avancement

| Horodatage | Point |
| --- | --- |
| 30/12/2026 17:34 | Lecture du plan, des contrats et des modèles de l'itération 17 |
| 30/12/2026 17:38 | Task 1 : note créée ; analyse du contrat terminée, rédaction d'`openapi.yaml` |
| 30/12/2026 17:43 | `openapi.yaml` écrit, POL-157 déclarée, clients générés ; lint et builds Angular |
| 30/12/2026 17:52 | Catalogue, sécurité, DAT, spécifications, planning, cahier et matrice écrits ; seconde génération sans effet ; tests .NET |
| 30/12/2026 18:00 | Validations terminées ; point ouvert : specs Angular de `shared` et `pro-portal` (voir Task 3) |
| 30/12/2026 18:00 | Précisions P7 à P13 reçues ; specs Angular corrigées par le coordinateur |
| 30/12/2026 18:07 | Contrat complété (P7 à P13), clients régénérés, validations vertes |
| 30/12/2026 18:23 | Précisions P14 à P19 reçues |
| 30/12/2026 18:33 | Contrat complété, clients régénérés, validations vertes |

## Avancement Task 1 : trace de réalisation

- **Step 1** : cette note.
- **Step 2** : voir « État de Flux ».

## Avancement Task 2 : cahier de recette

- [Cahier](../recette/iteration-18.md) : CT-18-001 à 030 et lignes de l'itération dans la [matrice](../recette/matrice-tracabilite.md) (statut « Prévu »).
- **Step 1 non coché** : les écrans, les routes et le volet accueil et caisse du jeu n'existent pas ; **aucun pas-à-pas n'a été essayé**. Chacun est marqué « à essayer sur la pile avant la campagne ».

## Avancement Task 3 : contrat

Contrat seulement : **aucun code de service, aucune migration, aucun écran**.

- **OpenAPI** : `getInvoice` et `reverseSettlement` ajoutées (P1) ; routes de l'accueil, de l'agenda, des patients de l'établissement et de la facturation complétées (schémas, champs `required`, codes d'erreur).
- **Catalogue** : section « Plateforme (itération 18) » et § 6.2, § 6.3, journal d'audit ; retrait de `billing.invoice.created` et `.updated` annoncé pour la Task 6 (le code les publie encore). `PlatformEventContractTests` compare le code à une liste figée : aucun changement à ce stade.
- **Sécurité, DAT, spécifications, planning** : POL-157 (numéro libre), POL-130, 150, 152, 170 ; tables de Billing, `establishment_patients`, noms projetés, nouveaux statuts ; RG-008, 042, 044, 065, 066, D9 ; codes `billing.*` et `appointment.*` ; ligne 18 du planning (US-011).
- **Seul code écrit à la main** : constante `Policies.DeclareNoShow` (`POL-157`), exigée par `PolicyCoverageTests` (toute `x-policy` du contrat a sa constante). L'enregistrement de la politique (`AuthenticationServiceExtensions`) et sa ligne dans `PolicyCatalogueTests` restent à faire à la Task 5.
- **Clients** : régénérés (`ng-openapi-gen`, Kiota) ; seconde passe identique (544 fichiers comparés par empreinte). Kiota écrit en CRLF sous Windows : fichiers remis en LF. Routes non réalisées : aucune déclaration supplémentaire exigée par les tests.

### Validations de la première passe (30/12/2026)

| Commande | Résultat |
| --- | --- |
| `npx ng lint` (quatre projets) | Vert |
| `npx ng build` `backoffice`, `patient-web`, `pro-portal` | Verts (`shared` n'a pas de cible `build`) |
| `npx ng test backoffice --watch=false` | 390 réussis sur 390 |
| `npx ng test patient-web --watch=false` | 608 réussis sur 608 |
| `npx ng test shared` et `pro-portal` | **Échec de compilation des specs** (aucun test joué) |
| `dotnet test --filter "Category!=Integration"` | Shared 956, Billing 146, Appointment 552, Patient 380, Payment 105, Gateway 104 : 0 échec, 0 ignoré |
| `dotnet test` `Healthy.Mobile.Core.Tests`, `Healthy.Mobile.ArchitectureTests` | 744 et 91 réussis, 0 échec |
| `dotnet format` sur `Policies.cs` | Sans écart |

Non joués : tests d'intégration, applications MAUI, E2E.

### Specs Angular (réglé)

Les champs `required` d'`Appointment` cassaient la compilation de trois specs (`agenda-day.component.spec.ts`, `appointment-card.component.spec.ts`, `agenda.component.spec.ts`). L'agent coordinateur les a corrigées (jeux de données typés ou complétés, aucune assertion ni donnée volontairement incomplète changée) ; elles vont avec le commit du contrat.

### Validations finales (30/12/2026, après P7 à P13)

| Commande | Résultat |
| --- | --- |
| Génération des deux clients, deux passes | Identiques (550 fichiers comparés par empreinte, LF) |
| `npx ng test shared` / `pro-portal` | 375 sur 375 / 493 sur 493 |
| `npx ng build` `backoffice`, `patient-web`, `pro-portal` ; `npx ng lint` | Verts |
| `dotnet test` `Shared.Web`, `Shared.ArchitectureTests`, `Api.Tests` de Billing, Appointment, Patient, Payment, `Gateway.Tests` | 126, 177, 20, 51, 51, 16, 104 réussis, 0 échec |
| `Healthy.Mobile.Core.Tests` | 744 réussis, 0 échec |

`ng test` de `backoffice` et `patient-web` n'a pas été rejoué après P7 à P13 (vert à la première passe).

## Task 3, seconde passe : précisions P7 à P13

Les questions 1 à 9 de la première passe sont tranchées (P7 à P13 du plan ; la question 5 est retenue telle que recommandée : Appointment consomme `patient.registered-by-establishment` et s'appuie sur ses propres rendez-vous).

- **OpenAPI** : `listEstablishmentSlots` (`GET /api/v1/agenda/slots`, POL-153) ; `registerPatientForEstablishment` avec `guardian` (`EstablishmentGuardianInput`), `phone` facultatif au schéma (obligatoire pour un adulte) ; fiche réduite `EstablishmentPatient` pour la création et `getEstablishmentPatient` ; recherche sans `status` ; `Settlement.recordedBy`. Route Gateway de `/api/v1/agenda/slots` à ajouter à la Task 5.
- **Catalogue** : `DisplayName` et `Phone` facultatifs dans `patient.registered-by-establishment` (absents quand un dossier est lié, rien n'est modifié) ; événements de l'enfant et du responsable ; destinataires multiples et dédoublonnage par destinataire ; Billing consommateur de `directory.listing-changed` et `directory.site-changed` (rattrapage `rebuild-search --republish`, option existante, et `publish-sites`).
- **Sécurité, DAT, spécifications (RG-003, 008, 039, 044), cahier (CT-18-021 à 023, CT-18-002 complété) et matrice** mis à jour. Aucun pas-à-pas essayé.

### Questions de la seconde passe

R1 à R5 sont tranchées par P14 à P19 (voir la troisième passe).

## Task 3, troisième passe : précisions P14 à P19

- **OpenAPI** (121 opérations) : `cancelArrival`, `cancelNoShow`, `addEstablishmentPatientGuardian`, `listMyGuardianRequests`, `acceptGuardianRequest`, `declineGuardianRequest` ; `guardian.dateOfBirth` obligatoire ; `confirmNewPatient` ; `409` `patient.possible_duplicate` (`PossibleDuplicateProblem.candidates`, fiches liées à l'établissement seulement) ; natures de notification `invoice_settled` (P6, oubliée aux passes précédentes), `guardian_request`, `dependent_added`, `guardian_added` et champ `invoiceId`.
- **Catalogue** : `appointment.arrival-cancelled`, `appointment.noshow-cancelled`, `patient.guardian-requested`, `patient.merged`, `AddedByEstablishment`, `AddedByPatientId` facultatif, files, rejeu et ordre d'arrivée.
- **Sécurité, DAT, spécifications, cahier (CT-18-024 à 030), matrice** ; dans le plan, tableau des CT et étapes d'écran des Tasks 9 et 10 seulement. Aucun pas-à-pas essayé.

La demande (P18) et la fusion (P19) sont couvertes par le CR du DPO du 18/12/2026 (confirmation de l'utilisateur ; CR non versé au dépôt).

### Écarts avec l'existant, à traiter dans le code

| N° | Constat | Traitement proposé |
| --- | --- | --- |
| E1 | `patient.dependent-guardian-added` exige `AddedByPatientId` (contrat et code) ; un ajout par le secrétariat n'en a pas | Champ rendu facultatif au catalogue ; consommateurs adaptés avant le producteur |
| E2 | `patient.guardian-requested` naît d'une saisie d'établissement mais ne doit pas porter `EstablishmentId` dans son enveloppe (de même `patient.merged`) | Publier hors du contexte d'établissement ; test sur l'enveloppe |
| E3 | Les portées système d'Appointment et de Payment sont en lecture seule | `PatientMerge` en lecture ; écritures dans le contexte de chaque ligne |
| E4 | Après fusion, la limite de 3 rendez-vous (RG-035) peut être dépassée et deux inscriptions en liste d'attente coexister | Conserver les rendez-vous ; garder l'inscription la plus ancienne |

### Questions tranchées

**Contrat validé par l'utilisateur le 30/12/2026 (point d'arrêt 1)** ; les quatre recommandations ci-dessous sont retenues (P20 à P23 du plan).

| N° | Question | Recommandation |
| --- | --- | --- |
| S1 | Demande adressée à un responsable sans compte : les 30 jours courent-ils de la création (contrat actuel) ? Elle peut échoir avant son inscription | Faire courir les 30 jours de son inscription |
| S2 | Après la fusion, le demandeur est représentant légal (P14) : il gère aussi les consentements, et chacun voit les rendez-vous pris par l'autre | L'accepter et l'écrire sur l'écran d'accord (le contrat le demande) |
| S3 | `patient.guardian_limit_reached` à l'ajout par le secrétariat révèle que l'enfant a déjà deux responsables, peut-être ajoutés ailleurs | L'accepter : l'enfant est déjà lié à l'établissement |
| S4 | L'agent confirme « une autre personne » : faut-il quand même solliciter le responsable de l'enfant homonyme lié à l'établissement ? | Non |

### Validations de la troisième passe (30/12/2026)

| Commande | Résultat |
| --- | --- |
| Génération des deux clients, deux passes | Identiques (569 fichiers comparés par empreinte, LF) |
| `npx ng test` `shared`, `backoffice`, `patient-web`, `pro-portal` | 375, 390, 608, 493 réussis |
| `npx ng build` des trois applications ; `npx ng lint` | Verts |
| `dotnet test` `Shared.Web`, `Shared.ArchitectureTests` | 126 et 177 réussis |
| `dotnet test` `Api.Tests` Billing, Appointment, Patient, Payment, Notification, Compliance | 20, 51, 51, 16, 11, 19 réussis |
| `Healthy.Gateway.Tests`, `Healthy.Mobile.Core.Tests` | 104 et 744 réussis |

Aucun échec. Non joués : tests d'intégration, E2E, applications MAUI.

### Écarts au plan et règles ajoutées (à confirmer)

- Moyens d'encaissement renommés `cash`, `mobile_money`, `card` (D10), au lieu de `mobile_money_counter` et `card_counter` ; `online` pour le paiement en ligne.
- `rescheduleAppointment` est ouvert aux quatre rôles de POL-152 (praticien et remplaçant compris).
- `listInvoices` reçoit un paramètre `unpaid` (US-066).
- Une écriture inverse et un paiement en ligne ne sont pas annulables (`billing.settlement_not_reversible`).
- `billing.invoice.settled` n'est pas publié pour une facture créée par une reprise (D13, pas de notification rétroactive).
- `appointment.snapshot` et `payment.snapshot` : champs fixés ici, remboursements en liste (`RefundId`) pour éviter un double comptage.
- Nouveaux codes `appointment.invalid_query` et `appointment.site_not_found` pour `getQueue`.
- Le motif d'écriture inverse n'est lu que par `getInvoice` (P1) : les réponses d'écriture renvoient le détail de la facture sans lui.

La validation comptable de D9 reste attendue. Gateway : les routes `/api/v1/queue` et `/api/v1/billing/*` sont à ajouter aux tâches de code.
