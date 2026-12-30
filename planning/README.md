# Planning – Seneya

Ce dossier **pilote** le travail : il découpe en itérations les 9 chantiers issus de l'analyse du 19/11/2026 ([docs/PLAN_DE_TRAVAIL.md](../docs/PLAN_DE_TRAVAIL.md)). Le code reste à sa place (`Healthy.*/`). La trace de réalisation (notes, revues, recette) est rangée dans [docs/realisation/](../docs/realisation/).

Méthode : skill **projet-de-a-a-z** (modèle SIPOL-CI), adapté à un projet existant.

> **Depuis le 02/12/2026**, le planning pilote aussi l'évolution vers la **plateforme de santé multi-établissements** : cadrage dans [docs/cadrage/](../docs/cadrage/README.md) (phases 0 à 3 validées), découpage du MVP au § 4 bis (itérations 09 à 20).

---

## 1. Adaptations au projet existant (hypothèses à valider)

| # | Hypothèse | Justification |
| --- | --- | --- |
| H1 | Les phases 0 à 3 (cadrage, architecture, documentation technique, spécifications fonctionnelles) **ne sont pas refaites**. Les documents existants (`README.md`, `docs/*.md`, README des services) servent de référence. | Le projet est en cours ; les 9 chantiers sont techniques et ne créent pas de nouvelles fonctionnalités métier. |
| H2 | Pas de dossier `realisation/` : le code reste dans `Healthy.*/`. Les notes de réalisation, revues et cahiers de recette vont dans `docs/realisation/`. | Déplacer le code casserait l'historique et les chemins de build. |
| H3 | Contrats : l'itération 00 crée le **catalogue d'événements** (`docs/events/catalogue-evenements.md`) à partir des tableaux du README. Le contrat REST reste l'OpenAPI **généré** par chaque service (pas de `openapi.yaml` de référence écrit à la main). | Les chantiers touchent fortement la messagerie, pas les routes REST. Écrire un OpenAPI de référence pour 7 services est hors périmètre. |
| H4 | Commits **en anglais**, convention existante (*Conventional Commits*, ex. `fix(messaging): use outbox id as stable MessageId`). Le numéro d'itération et les tâches figurent dans le corps : `Iteration NN (tasks x to y)`. Les documents du projet restent en français. | Cohérence avec l'historique du dépôt ; choix du projet (19/11/2026). |
| H5 | Une branche par itération depuis `develop` (`iteration/NN-<sujet>`), fusionnée par pull request après la recette. | Les itérations restent isolées et relisibles. |
| H6 | Recette : les chantiers n'ont pas de user stories. Les cas de test (`CT-NN-xxx`) sont dérivés des **critères d'acceptation** du plan de travail. La plupart sont automatisés ; les cas manuels couvrent la console RabbitMQ, Keycloak et le Dashboard. | Le skill dérive normalement la recette des US ; ici, les critères d'acceptation jouent ce rôle. |
| H7 | Réalisation : Opus orchestre et relit, un sous-agent Sonnet (`implementeur`) exécute, un sous-agent Opus en contexte vierge (`relecteur`) revoit. Les deux agents sont créés à l'itération 00. | Méthode du skill. |

---

## 2. Canevas d'une itération

Chaque fichier `iteration-NN-<sujet>.md` suit le canevas :

`Goal` · `Architecture` · `Tech Stack` · `Reference executable` · Analyse de l'itération précédente · Objectif · Périmètre (inclus / exclus, décisions D1..Dn) · Livrables · Tâches (fichiers, étapes cochables, commandes de vérification) · Dépendances · Critères d'acceptation · Tests et validations · Risques · Décision de sortie · Exécution proposée (points d'arrêt).

La **Task 1** de chaque itération crée `docs/realisation/implementation-notes/iteration-NN.md`. Les itérations dont le comportement est observable ont une tâche « cahier de recette » juste après, et une tâche « campagne de recette » en dernier.

> Les plans des itérations 02 et suivantes sont détaillés dès maintenant à la demande du projet. Conformément à la méthode, **chacun sera relu et ajusté juste avant sa réalisation**, en commençant par l'analyse de l'itération précédente.

---

## 3. Règles de planification

1. Une itération produit un incrément vérifiable, mergeable seul sur `develop`.
2. Le catalogue d'événements est mis à jour **avant** toute modification d'un événement, d'une file ou d'une garantie de livraison.
3. Les dépendances bloquantes sont levées avant le démarrage.
4. Les critères d'acceptation sont testables. Un correctif de bug commence par un test qui le reproduit (rouge), puis le corrige (vert).
5. Aucun test existant n'est supprimé ou affaibli sans justification écrite dans la note de réalisation.
6. Une itération n'est terminée que si ses validations sont exécutées ou ses écarts documentés.
7. Dépendances externes : licence libre (MIT, Apache 2.0, BSD) uniquement, sauf décision consignée.
8. Aucun commit sans relecture explicite de l'utilisateur ; un accord pour un lot ne vaut pas pour le suivant.

---

## 4. Découpage

| It. | Sujet | Chantiers couverts | Objectif | Dépend de | Statut |
| --- | --- | --- | --- | --- | --- |
| [00](iteration-00-socle-pilotage-et-tests.md) | Socle de pilotage et harnais de tests d'intégration | 5.B.1, socle méthode | `CLAUDE.md`, sous-agents, `docs/realisation/`, catalogue d'événements, projet de tests d'intégration Testcontainers partagé | – | ✅ Close le 19/11/2026 (revues 1 et 2, catalogue validé ; commits `7751928`, `a30780f`) |
| [01](iteration-01-messagerie-fiable.md) | Messagerie fiable (et CI minimale) | 1 (1.1 à 1.9), 5.B.4 à 5.B.6, 6.1 (socle) | CI GitHub Actions minimale d'abord ; `MessageId` stable, confirmation broker, DLQ rejouable, retry différé, outbox multi-instance, format JSON commun (1.8), exchange configurable (1.9) | 00 | ✅ **Close le 20/11/2026** : PR #3 fusionnée dans `develop` (`61bac0d`), CI verte ; revues 1 à 4 soldées (« Conforme ») ; réserves CT-01-003, 006 et 009 acceptées le 19/11/2026 ; runbook et catalogue validés ; reste à l'utilisateur : checks obligatoires sur `develop` |
| [02](iteration-02-idempotence-consommateurs.md) | Idempotence des consommateurs | 2, 5.B.7, 5.B.8, 7.2 à 7.4 | Effet métier unique par événement, store durable partout, échecs non silencieux | 01 | ✅ **Close le 20/11/2026** avec réserves : revue 1 soldée (`9617d20`) ; 946 tests unitaires et 57 tests d'intégration verts en local ; runbook et catalogue validés ; CT-02-007 non joué (réserve acceptée) ; PR #5 fusionnée (`302d7b1`), CI verte sur les PR suivantes (constat du 01/12/2026) |
| [03](iteration-03-autorisation-et-tests-api.md) | Autorisation et tests d'API | 3, 5.B.2, 5.B.3 | Policies toujours enregistrées, garde-fou production, tests `WebApplicationFactory` sur vrai PostgreSQL | 00, 01, 02 | ✅ **Close le 01/12/2026** : tests verts, PR #6 fusionnée (`f682e6f`), CI verte ; CT-03-006 joué OK le 01/12/2026 (rattrapage pendant la recette de l'itération 08) |
| [04](iteration-04-tests-architecture.md) | Tests d'architecture | 5.A | Règles de dépendance et conventions vérifiées en CI locale, avant la migration MediatR | 00 | ✅ **Close le 01/12/2026** : tâches 1 à 4 livrées, revues 1 et 2 traitées ; PR #7 fusionnée (`cf558e9`), CI verte (constat de l'utilisateur) |
| [05](iteration-05-remplacement-mediatr.md) | Remplacement de MediatR (bloc unique) | 4.1 à 4.10, 5.A.7 | Caractérisation, décorateurs, dispatcher ; Billing pilote puis 6 services ; MediatR supprimé et interdit | 02, 03, 04 | ✅ close le 25/11/2026 avec réserves : tâches 1 à 15 réalisées, revue de fin d'itération faite (D16), CI verte ; `Healthy.E2E` et anomalies AN-02, AN-03, AN-05 à AN-08 reportés à l'itération 06 ; PR #8 fusionnée dans `develop` (`c662ec9`) |
| [06](iteration-06-industrialisation.md) | Industrialisation, chaîne CI/CD et dette | 6 (6.1 complément à 6.11), 7.1, 7.5, 7.6, 7.7, 5.C.1, 5.C.2 ; anomalies AN-02, AN-03, AN-05 à AN-08 de l'itération 05 | CPM, `Directory.Build.props`, CI complète avec seuils de qualité, CodeQL, Dependabot, images GHCR scannées et attestées, release par tag, E2E déterministes, devise XOF, anomalies reportées corrigées | 05 | 🟡 tâches 1 à 13 réalisées (points d'arrêt 1 à 4) ; CodeQL remplacé par Semgrep CE et gitleaks (dépôt privé, D10) ; **non close** : validations après fusion dans `develop` (D16 : PR de test, images GHCR, pré-version) à faire par l'utilisateur |
| [07](iteration-07-migration-angular.md) | Migration Angular 19 → 22 et remplacement de PrimeNG par Angular Material (bloc unique) | 9.1 à 9.10, 5.C.3 | Filet de tests, 19 → 20 → 21, remplacement de PrimeNG par Angular Material + CDK sur Angular 21 (ADR 0002), puis 22, `@jsverse/transloco`, `@angular/build`, Vitest | – (parallélisable) | ✅ close le 30/11/2026 : tâches 1 à 12 réalisées, CI de la PR verte, recette prononcée OK par l'utilisateur le 30/11/2026 |
| [08](iteration-08-documentation-et-commentaires-fr.md) | Documentation et commentaires XML en français (bloc unique) | 8.1 à 8.3 ; reports de l'itération 07 (AN-07-01 à 03, AN-07-09, REV-07-018) | Correctifs reportés en tête ; 14 fichiers Markdown traduits et mis à jour ; ≈ 3 800 lignes `///` traduites (mesure du 30/11/2026) ; CS1591 (Shared) et CS1573 actifs | 06, 07 | ✅ **Close le 01/12/2026** : tâches 1 à 15 réalisées, revues de fin d'itération traitées, CI de la PR verte, recette jouée OK (CT-08-001 à 007, anomalies REV-08-011 et AN-08-01 corrigées pendant la séance) ; bilan final des 9 chantiers dans `docs/PLAN_DE_TRAVAIL.md` |

```mermaid
flowchart LR
  I00[00 Socle] --> I01[01 Messagerie] --> I02[02 Idempotence]
  I02 --> I03[03 Autorisation]
  I00 --> I04[04 Tests d'archi]
  I02 --> I05[05 Remplacement MediatR]
  I03 --> I05
  I04 --> I05
  I05 --> I06[06 Industrialisation]
  I07[07 Migration Angular] --> I08[08 Doc et XML en FR]
  I06 --> I08
```

**Parallélisation possible :**

- 04 peut se dérouler en parallèle de 01-02 ; 03 dépend de 02 depuis la révision de son plan (20/11/2026).
- 07 (front) est indépendante du backend et peut démarrer à tout moment.

**Charge indicative** (jours-homme, développement + revue + recette) :

| It. | 00 | 01 | 02 | 03 | 04 | 05 | 06 | 07 | 08 | Total |
| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
| j/h | 2 | 4,5 | 3 | 3 | 1,5 | 7 | 7 | 6 | 6 | **≈ 40** |

---

## 4 bis. Découpage du MVP de la plateforme (itérations 09 à 20)

Validé le 02/12/2026. Références : [cadrage](../docs/cadrage/README.md), [spécifications fonctionnelles](../docs/cadrage/HEALTHY-Specifications-Fonctionnelles.md) (US-xxx), [`openapi.yaml`](../docs/api-reference/openapi.yaml), [catalogue d'événements](../docs/events/catalogue-evenements.md) § 6.

**Adaptations propres à la plateforme** (elles complètent H1 à H7 du § 1) :

| # | Adaptation |
| --- | --- |
| P1 | Les phases 0 à 3 de la plateforme sont faites (`docs/cadrage/`) ; H1 ne s'applique plus aux itérations 09 et suivantes. |
| P2 | Le contrat REST de référence est désormais **écrit à la main** (`docs/api-reference/openapi.yaml`) ; H3 ne s'applique plus : le code s'y conforme et un test de couverture le vérifie (itération 09). |
| P3 | Les itérations qui livrent des US ont un cahier de recette dérivé de leurs critères d'acceptation ; la matrice `docs/realisation/recette/matrice-tracabilite.md` est créée à l'itération 11. |
| P4 | Chaque plan est rédigé juste avant sa réalisation, en commençant par l'analyse de l'itération précédente. |

| It. | Sujet | Contenu principal | US | Dépend de | Statut |
| --- | --- | --- | --- | --- | --- |
| [09](iteration-09-socle-back-end-plateforme.md) | Socle back-end de la plateforme | Rôles PostgreSQL séparés, contexte d'établissement (middleware, filtres EF, intercepteur RLS, tests d'architecture et croisés), format d'erreurs C11, enveloppe d'événements v2, idempotence, couverture OpenAPI, Gateway (établissement actif) ; ports et simulateurs reportés aux itérations consommatrices (D1) | – | 08 | ✅ **Close le 04/12/2026** : tâches 1 à 12 réalisées, revue de fin d'itération traitée (REV-09-001 à 009), CI de la PR verte (après correction des faux positifs `gitleaks` et `semgrep`), recette acceptée par l'utilisateur (CT-09-001 à 011) ; PR #52 fusionnée dans `develop` (`bf3785b`) |
| [10](iteration-10-socle-front-et-mobile.md) | Socle front et mobile | Workspace `Healthy.Web` (Dashboard migré en back-office, squelettes web patient et portail pro), `Healthy.Mobile` (Core, UI, Patient, Pro), thème Vitalité, clients générés, jobs CI Angular et MAUI | – | 09 | ✅ close le 07/12/2026 : tâches 1 à 11 réalisées, revue de fin d'itération traitée, recette prononcée OK par l'utilisateur (anomalie ANO-10-001 corrigée), CI de la PR verte ; CT-10-012 (premier déclenchement iOS) reporté à l'itération 11 |
| [11](iteration-11-identite.md) | Identité | Realms patients et professionnels, authenticator OTP SMS (Java), claims `establishments` et `patient_id`, politiques POL-1xx, `IAccessGuard`, identité de développement étendue | 001, 002, 017 | 09, 10 | ✅ close le 08/12/2026 : tâches 1 à 11 réalisées, revue de fin d'itération traitée (deux tours), CI de la PR verte, recette OK avec réserves (ANO-11-001 corrigée ; CT-11-017 iOS reporté et mesure sur appareil réel en réserve, à lever au plus tard à la recette de l'itération 13) ; reste à l'utilisateur : fusion de la PR, check `keycloak` obligatoire sur `develop` |
| [12](iteration-12-professionnels-et-etablissements.md) | Professionnels, établissements, vérification | Services Directory et Compliance (documents sur MinIO), extension de Staff, paramètres d'établissement, écrans portail pro et back-office | 007 à 015, 016 (comptes professionnels ; patients à l'itération 13), 019 | 11 | ✅ close le 11/12/2026 : tâches 1 à 13 réalisées, revue de fin d'itération traitée (deux tours), recette OK sans réserve (anomalies RCT-12-01 à 21 corrigées pendant la campagne), CI de la PR verte ; reste à l'utilisateur : fusion de la PR (D1 à D18) |
| [13](iteration-13-comptes-patients-et-recette.md) | Comptes patients et environnement de recette | Profil, proches, couverture, consentements, suppression, récupération d'accès ; cluster de recette k3s et déploiement continu | 001 c4, 003 à 006, 016 (comptes patients), 018 | 11 | 🟡 en recette : tâches 1 à 12 réalisées, 13 (images, manifestes, scripts, cluster k3s déployé et smoke test vert ; Flux à amorcer par l'utilisateur) et 14 (documentation, cahier) réalisées ; **non close** : Flux à amorcer et déploiement continu à prouver après la fusion (CT-13-026), recette manuelle, revue de fin d'itération |
| [14](iteration-14-annuaire.md) | Annuaire | Projection de recherche PostGIS, fiches, favoris, catalogue CMU, cartes ; **migration vers Keycloak 26** (reportée de l'itération 13, constat dans sa note du 16/12/2026) et clôture de l'itération 13 (CT-13-026 partie 1) | 020 à 028 | 12, 13 | 🟡 plan rédigé et points ouverts tranchés le 17/12/2026 ; démarrage sur validation du plan |
| [15](iteration-15-agenda-et-disponibilites.md) | Agenda et disponibilités | Règles, créneaux, chevauchement entre établissements, blocages, agenda | 030, 039 à 041 | 12 | 🟡 **recette prononcée sans réserve** (23/12/2026) : tâches 1 à 11 réalisées, campagne manuelle jouée (portail pro sur k3s, téléphone en USB ; 15 anomalies, 14 corrigées, ANO-15-014 reportée à l'itération 16), `ci-local.sh` complet et CI de la PR verts, revue de fin faite ; D17 (CT-15-020, clôture des itérations 13 et 14) non joué par décision de l'utilisateur ; reste la fusion de la PR |
| [16](iteration-16-reservation-et-notifications.md) | Réservation et notifications | Réservation, annulation, déplacement, liste d'attente, SMS et rappels, préférences ; **enrôlement TOTP sur téléphone** (report de la recette 15, ANO-15-014 : thème de connexion Keycloak du realm `professionals` avec un lien `otpauth://` « Ajouter à mon application d'authentification », parcours nominal d'enrôlement par le portail pro documenté dans l'e-mail d'invitation) ; **clés d'accès WebAuthn** pour le realm `professionals` (connexion par l'empreinte ou le visage du téléphone, sans code TOTP à saisir ; ANO-15-014, décision de l'utilisateur du 23/12/2026 ; mise à jour de `docs/cadrage/HEALTHY-Securite.md`) | 031 à 038, 045, 046 | 14, 15 | 🟡 fusionnée dans `develop` (PR #77, `addd065b`) : tâches 1 à 12 réalisées, revue de fin d'itération traitée, campagnes mobile et web jouées les 24 et 25/12/2026 (ANO-16-010 reportée à l'itération 17) ; **reste** : après-fusion (run `images`, Flux), campagne sur le cluster k3s, décision de clôture par l'utilisateur |
| [17](iteration-17-paiement-en-ligne.md) | Paiement en ligne | Service Payment, agrégateur (bac à sable), notifications signées, rattrapage, remboursements, supervision ; **report de l'itération 16** : rendez-vous d'un patient visibles par le support (date, praticien, lieu, statut ; sans acte ni motif ; consultation tracée ; avis du DPO) | 016 (rendez-vous), 060, 063, 064, 068, 069 | 16 | ✅ **close** (PR #78 fusionnée le 30/12/2026), recette acceptée avec trois réserves (29/12/2026) : revue traitée, campagne web et téléphone OK (13 anomalies, 12 corrigées, reports à l'itération 18), CI de la PR verte ; simulateur seul, adaptateur réel dans un lot séparé ; volet k3s déployé et recetté le 30/12/2026 ; reste Flux |
| [18](iteration-18-accueil-et-facturation-sur-place.md) | Accueil et facturation sur place | Arrivées, file d'attente, consultation, factures, encaissements, reçus, clôture ; **report de l'itération 17** (ANO-17-002) : écran du portail pro pour modifier un acte (libellé, durée, tarif, acompte, réservation en ligne), le contrat portant déjà `updateAct` (US-011, POL-141) ; **nouvel affichage de l'agenda professionnel** (ANO-17-005) : fil de la journée, au portail pro et dans Seneya Pro, selon la [maquette retenue](../docs/cadrage/maquettes/README.md), avec le filtre de site étendu aux rendez-vous | 042 à 044, 061, 062, 065 à 067 | 16 | ⬜ |
| 19 | Durcissement | OpenBao et chiffrement, charge, Android d'entrée de gamme, accessibilité, supervision ; back-office d'exploitation (tableau de bord d'activité, rôles de l'exploitant, incidents, paramètres de la plateforme) ; AIPD, préparation du test d'intrusion | 080 à 083 | 17, 18 | ⬜ |
| 20 | Mise en production du pilote | Cluster de production, plan de reprise testé, smoke tests, runbooks, stores, ouverture aux 50 structures | – | 19 | ⬜ |

```mermaid
flowchart LR
  I09[09 Socle back] --> I10[10 Socle front et mobile] --> I11[11 Identité]
  I11 --> I12[12 Pros et établissements]
  I11 --> I13[13 Comptes patients + recette]
  I12 --> I14[14 Annuaire]
  I13 --> I14
  I12 --> I15[15 Agenda]
  I14 --> I16[16 Réservation]
  I15 --> I16
  I16 --> I17[17 Paiement]
  I16 --> I18[18 Accueil et facturation]
  I17 --> I19[19 Durcissement]
  I18 --> I19
  I19 --> I20[20 Production pilote]
```

**Parallélisation possible** : 12 et 13, 14 et 15, 17 et 18.

**Charge indicative** (jours-homme) :

| It. | 09 | 10 | 11 | 12 | 13 | 14 | 15 | 16 | 17 | 18 | 19 | 20 | Total |
| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
| j/h | 6 | 8 | 7 | 9 | 8 | 6 | 6 | 8 | 8 | 6 | 8 | 6 | **≈ 86** |

**Ajout du 02/12/2026** : exigences MUST omises par les premières spécifications, intégrées au MVP (US-018 récupération d'accès, US-019 paramètres d'établissement, US-080 à US-083 back-office d'exploitation).

**Dépendances externes** : agrégateur SMS (simulateur en 11, contrat avant la recette de 13) ; hébergeur (13 pour la recette, repli sur un k3s local ; 20 pour la production) ; bac à sable de l'agrégateur de paiement (17) ; compte Apple et compilation iOS, H8 (fin de 10 pour la CI, 20 pour la publication).

## 4 ter. Après le MVP : versions 2 à 4 (itérations 21 à 51)

Proposée le 02/12/2026, à valider : [feuille de route après le MVP](feuille-de-route-post-mvp.md). Toutes les exigences du cahier hors MVP sont affectées, chacune à une seule itération ; chaque version commence par une itération de cadrage.

| Version | Itérations | Contenu | Charge (j/h) |
| --- | --- | --- | --- |
| 2 – Gestion médicale et téléconsultation | 21 (cadrage) à 32 | Dossier patient côté professionnel, consultations, ordonnances, dossier médical du patient, téléconsultation, messagerie et push, organisation des établissements, offre commerciale, avis encadrés (sous réserve de l'Ordre), première intégration CMU, mise en production | ≈ 83 |
| 3 – Écosystème de santé | 33 (cadrage) à 42 | Établissements hospitaliers, coordination entre professionnels, laboratoires, imagerie, pharmacies, assurances et tiers payant, suivi avancé des patients, outils avancés pour les professionnels, mise en production | ≈ 70 |
| 4 – Innovation et extension régionale | 43 (cadrage) à 51 | Accès sans smartphone (USSD, assistance téléphonique, langues locales), IA d'assistance, soins à domicile et transport, télésurveillance et objets connectés, financement des soins, prévention, entreprises et ONG, international, extension UEMOA | ≈ 60 |

---

## 5. Références

| Référence | Rôle |
| --- | --- |
| [docs/PLAN_DE_TRAVAIL.md](../docs/PLAN_DE_TRAVAIL.md) | Constats, identifiants de chantier (1.1, 4.3…), critères d'acceptation, journal des décisions |
| [README.md](../README.md) | Architecture, messagerie, configuration (fait foi jusqu'à l'itération 08) |
| [docs/RUNBOOKS.md](../docs/RUNBOOKS.md) | Procédures d'exploitation (DLQ, outbox) |
| `docs/events/catalogue-evenements.md` | Contrat asynchrone (créé à l'itération 00) |
| `CLAUDE.md` | Conventions et façon de travailler (créé à l'itération 00) |
| [docs/cadrage/](../docs/cadrage/README.md) | Cadrage de la plateforme : architecture, DAT, guide de conception, sécurité, spécifications fonctionnelles (font foi à partir de l'itération 09) |
| [docs/api-reference/openapi.yaml](../docs/api-reference/openapi.yaml) | Contrat REST de référence de la plateforme |

---

## 6. Statut

| Date | Événement |
| --- | --- |
| 19/11/2026 | Découpage et plans d'itération rédigés |
| 19/11/2026 | Hypothèses H1 à H7 validées ; D6 de l'itération 03 (`RequireStaffMember`) et devise XOF (itération 06) arbitrées |
| 19/11/2026 | Découpage corrigé : MediatR, Angular et documentation/XML chacun en un seul bloc ; 9 itérations (00 à 08). **Découpage validé** ; démarrage de l'itération 00 en attente du feu vert de l'utilisateur après relecture des plans |
| 19/11/2026 | **Itération 00 close** : revues 1 et 2 traitées (REV-00-001 à REV-00-017), catalogue d'événements validé ; commits `7751928` et `a30780f`. Défauts 1.8 et 1.9 rattachés à l'itération 01, qui peut démarrer |
| 19/11/2026 | Plan de l'itération 01 amendé avant démarrage (décisions D4, D5, D8 à D11, tests rendus déterministes, CT-01-007 à 010, quatre points d'arrêt) ; voir l'historique du plan |
| 19/11/2026 | Chaîne CI/CD mise à niveau : CI minimale intégrée à l'itération 01 (Task 1b, D12 à D15, cinq points d'arrêt) ; itération 06 étendue jusqu'au registre d'images (6.7 à 6.11) ; charge totale portée à ≈ 40 j/h |
| 19/11/2026 | **Itération 01 : tâches 9 à 11 réalisées** (commitées dans `3d89823` ; revues 1, 2 et 3 et corrections ensuite) : 816 tests unitaires et 12 tests d'intégration verts, migrations appliquées en local, runbook mis à jour, recette jouée sauf CT-01-006 (non exécuté). Clôture **en attente** : revue, commit sur accord, PR et première exécution de la CI |
| 20/11/2026 | **Itération 01 close** : PR #3 fusionnée dans `develop` (`61bac0d`) ; CI verte (`backend`, `integration`, `frontend`) ; réserves de recette acceptées ; l'itération 02 peut démarrer |
| 20/11/2026 | **Itération 02 démarrée** : tâches 1 à 4 réalisées (note, recette, contrat du catalogue, projets de tests d'intégration Billing, MedicalRecords et Notification avec tests rouges, CI) ; point d'arrêt 1 en attente de validation (D7 révisée, D8, D9 et contrat) ; blocage Billing signalé (migrations `InitialCreate` et `AddAppointmentIdToInvoices` sans attributs EF) |
| 20/11/2026 | **Itération 02 : tâches 1 à 10 réalisées et commitées** ; revue 1 traitée (REV-02-001 à 008, correctifs non commités) : Billing, MedicalRecords et Notification idempotents (index uniques, `SourceEventId`, store durable) ; 914 tests unitaires verts, intégration verte sous WSL (Shared 33, Billing 5, MedicalRecords 4, Notification 10) ; migrations appliquées en local ; runbook mis à jour (validation requise). Clôture **en attente** : CT-02-007 (manuel), revue, commit, CI |
| 20/11/2026 | **Itération 02 close** avec réserves : revue 1 soldée (`9617d20`), 946 tests unitaires et 57 tests d'intégration verts en local, runbook et catalogue validés ; CT-02-007 non joué (réserve acceptée) ; PR vers `develop` et CI à faire |
| 25/11/2026 | **Itération 05 close** avec réserves : MediatR remplacé par le pipeline CQRS à décorateurs dans les 7 services et Shared, règle 5.A.7 active ; anomalie AN-01 (numérotation après suppression logique) corrigée (D19) ; revue de fin d'itération faite (D16) ; 1230 tests unitaires et 249 d'intégration verts, CI verte (`backend`, `integration`, `frontend`) ; `Healthy.E2E` (D18) et anomalies AN-02, AN-03, AN-05 à AN-08 reportés à l'itération 06 ; PR vers `develop` à fusionner. L'itération 06 peut démarrer |
| 25/11/2026 | Itération 05 : PR #8 fusionnée dans `develop` (`c662ec9`) |
| 25/11/2026 | Plan de l'itération 06 relu et ajusté avant démarrage, au regard du dépôt : état constaté, choix ouverts tranchés en Task 1, Tasks 2, 3, 4 et 7 complétées, Task 13 (AN-05, AN-06, AN-07, numérotation concurrente) au point d'arrêt 1, décisions D16 et D17 ; voir l'historique du plan |
| 27/11/2026 | Plan de l'itération 07 relu et ajusté avant démarrage, au regard du dépôt après les itérations 03 et 06 : état de départ mis à jour, alignement de la CI (`angular-eslint` à chaque montée, job `frontend` sous Vitest, Node 24), retrait des exceptions d'audit npm (échéance du 31/12/2026), utilisateur de recette dans le realm, `ignore` Dependabot temporaire, décisions D8 à D14 ; voir l'historique du plan |
| 27/11/2026 | Itération 07 : PrimeNG 22 passe sous licence commerciale (clé obligatoire) ; Task 6 suspendue (lot conservé sur la branche locale `wip/07-angular-22-primeng-22`), étude et **ADR 0002 acceptée** (Angular Material + CDK, scénario a : remplacement dans l'itération 07 sur Angular 21, puis Angular 22 et Material 22) ; nouvelle Task 12 ; échéance d'audit reportée au 31/01/2027 (exceptions `brace-expansion` corrigées) ; points d'arrêt renumérotés ; voir le plan et la note de l'itération 07 |
| 27/11/2026 | Itération 07 réalisée (point d'arrêt 8) : Angular 22 + Angular Material 22, Vitest, zoneless et OnPush, audit npm à 0 vulnérabilité sans exception, bloc `ignore` Dependabot retiré ; recette à jouer et CI de la PR à constater ; voir la note de l'itération |
| 30/11/2026 | Plan de l'itération 08 relu et ajusté avant démarrage, au regard du dépôt : mesures refaites (≈ 3 800 lignes `///`, 172 CS1591 dans Shared, 25 CS1573), reports de l'itération 07 traités en lot dédié en tête (D11, test PKCE au backlog), `IncludeXmlComments` (D12), CS1573 (D13), `FRONTEND_ARCHITECTURE.md` réécrit (D14), constats de l'utilisateur pour le bilan final (D15), sept points d'arrêt ; voir l'historique du plan |
| 02/12/2026 | **Plateforme** : cadrage (phases 0 à 3) validé et commité (`00c8ccb`) ; découpage du MVP en itérations 09 à 20 validé (§ 4 bis) ; plan de l'itération 09 rédigé et validé |
| 02/12/2026 | MUST omis intégrés au MVP (US-018, US-019, US-080 à US-083 ; itérations 12, 13, 19 ; charge ≈ 86 j/h) ; feuille de route après le MVP proposée (itérations 21 à 51, versions 2 à 4, ≈ 213 j/h) |
| 04/12/2026 | Itération 09 close (PR #52 fusionnée, `bf3785b`) ; plan de l'itération 10 rédigé (D1 à D14) ; points ouverts tranchés par l'utilisateur (D12 iOS manuel et hebdomadaire, clients générés versionnés, taille de l'APK en avertissement, prérequis MAUI et appareil Android fournis par l'utilisateur) |
| 07/12/2026 | Itération 10 : recette prononcée OK par l'utilisateur. Anomalie ANO-10-001 (icône Seneya des onglets) corrigée. CT-10-011 mesuré sur un appareil de milieu de gamme (budgets tenus, mesure à refaire sur un entrée de gamme avant l'itération 19). CT-10-012 (premier déclenchement iOS) reporté à l'itération 11. Corrections de CI de la PR : tests d'architecture mobile sous Linux, healthcheck PostgreSQL en TCP, configuration `development` des squelettes web, test lié au temps de `Healthy.Shared`. CI de la PR verte : **itération 10 close** |
| 07/12/2026 | Plan de l'itération 11 rédigé ([iteration-11-identite.md](iteration-11-identite.md), D1 à D18) ; points ouverts 1 à 4 (D1 realm `healthy`, D17 découpage de US-001, D13 Pro mobile, D4 simulateur SMS) soumis à l'utilisateur |
| 07/12/2026 | Plan de l'itération 11 validé : points ouverts tranchés selon les recommandations (D1, D4, D13, D17) |
| 08/12/2026 | **Itération 11 close** : recette OK avec réserves (ANO-11-001 corrigée ; CT-11-017 reporté et mesure sur appareil réel en réserve, reprises au plus tard à la recette de l'itération 13, avec REV-11-008 et REV-11-011) ; CI de la PR verte après correction des jobs `keycloak`, `backend` et `semgrep`. Les itérations 12 et 13 peuvent démarrer |
| 08/12/2026 | Plan de l'itération 12 rédigé ([iteration-12-professionnels-et-etablissements.md](iteration-12-professionnels-et-etablissements.md), D1 à D18) : contrat complété avant tout code (D2), points ouverts tranchés par l'utilisateur : US-016 partielle ici (comptes professionnels ; comptes patients à l'itération 13), e-mails envoyés par Notification seule ; charge ≈ 11,5 j/h |
| 11/12/2026 | **Itération 12 close** : recette OK sans réserve (21 anomalies de recette RCT-12-01 à 21 corrigées pendant la campagne), revue de fin d'itération traitée, CI de la PR verte. Les itérations 13 à 16 peuvent s'appuyer sur les professionnels, établissements, appartenances, actes et paramètres |
| 11/12/2026 | Plan de l'itération 13 rédigé ([iteration-13-comptes-patients-et-recette.md](iteration-13-comptes-patients-et-recette.md), D1 à D17) : contrat complété avant tout code (D2), reprises de l'itération 11 (REV-11-008, REV-11-011, CT-11-017, mesure sur appareil réel) ; charge réestimée à ≈ 13 j/h ; points ouverts tranchés par l'utilisateur : second responsable par numéro (D3), extension de la table `patients` (D6), SMS simulés faute de contrat d'agrégateur (D8), environnement de recette k3s local conservé dans l'itération avec Flux CD (D13, D14) |
| 16/12/2026 | Correctifs du scan des images (runtime .NET 10.0.16, MinIO recompilé avec Go 1.26) et place disque des jobs `integration` et `e2e` ; **migration vers Keycloak 26 reportée à l'itération 14** (décision de l'utilisateur : 23 tests d'intégration du fournisseur en échec contre 26.8.3, causes dans `docs/realisation/implementation-notes/iteration-13.md`) |
| 17/12/2026 | Plan de l'itération 14 rédigé ([iteration-14-annuaire.md](iteration-14-annuaire.md), D1 à D17, ≈ 12 j/h) : Keycloak 26 en fin d'itération et Flux à amorcer pour clore l'itération 13 ; points ouverts tranchés par l'utilisateur : disponibilité vérifiée à l'itération 15 (D1), partage en rendu côté client (D11), carte aussi côté patient (D12), import JSON du catalogue CMU (D9) |
| 21/12/2026 | Plan de l'itération 15 rédigé ([iteration-15-agenda-et-disponibilites.md](iteration-15-agenda-et-disponibilites.md), D1 à D17, ≈ 10 j/h) : contrat de l'agenda complété avant tout code (D2), créneaux calculés et occupation sous contrainte d'exclusion (D3), événement `directory.site-changed` (D4), clôture des itérations 13 et 14 reprise en Task 1 (D17) ; points ouverts tranchés par l'utilisateur : créneaux calculés (D3), **connexion et agenda en lecture dans Seneya Pro** (D12, ≈ 12,5 j/h), créneaux sur les fiches dès cette itération (D10), `replacement` limité à son agenda (D7) |
| 23/12/2026 | Recette de l'itération 15 prononcée sans réserve ([cahier](../docs/realisation/recette/iteration-15.md)) : 15 anomalies relevées, 14 corrigées et validées ; ANO-15-014 (enrôlement et saisie TOTP sur téléphone) reportée à l'itération 16 avec les clés d'accès WebAuthn ; CT-15-020 non joué |
| 24/12/2026 | Plan de l'itération 16 rédigé ([iteration-16-reservation-et-notifications.md](iteration-16-reservation-et-notifications.md), D1 à D20, ≈ 17 j/h) : contrat de la réservation complété avant tout code (D2 : créneau désigné par praticien, site et début, conditions, liste d'attente, préférences) ; ANO-15-014 (thème TOTP, clés d'accès WebAuthn) ; points ouverts soumis à l'utilisateur : retrait de l'ancien agrégat, paiement sur place seul, nom du patient dans l'agenda, offre non exclusive, portée des clés d'accès ; tranchés le jour même selon les recommandations |
| 29/12/2026 | Itération 17 réalisée (Tasks 1 à 11 commitées, points d'arrêt 1 à 4) et documentée ; recette à jouer, revue de fin et CI de la PR à venir ; voir la [note](../docs/realisation/implementation-notes/iteration-17.md) |
| 29/12/2026 | Campagne de l'itération 17 jouée ([cahier](../docs/realisation/recette/iteration-17.md#synthèse)) : 19 cas manuels OK, 13 anomalies ; **recette acceptée avec trois réserves** par l'utilisateur (k3s à jouer après la fusion, lancement lent de l'application Patient, compte à rebours du web sensible à l'horloge du serveur) ; fusion de la PR #78 à venir |
| 30/12/2026 | **Itération 17 close** : PR #78 fusionnée ; version déployée sur le cluster k3s, contrôle automatique et recette manuelle courte OK ; Flux à faire |
| 30/12/2026 | Plan de l'itération 18 proposé ([iteration-18-accueil-et-facturation-sur-place.md](iteration-18-accueil-et-facturation-sur-place.md), D1 à D14, ≈ 18 j/h contre 6 au découpage) : six points tranchés par l'utilisateur le jour même (une seule itération) ; **plan validé**, tâches 1 à 3 démarrées |
