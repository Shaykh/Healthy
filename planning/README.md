# Planning – Healthy

Ce dossier **pilote** le travail : il découpe en itérations les 9 chantiers issus de l'analyse du 19/11/2026 ([docs/PLAN_DE_TRAVAIL.md](../docs/PLAN_DE_TRAVAIL.md)). Le code reste à sa place (`Healthy.*/`). La trace de réalisation (notes, revues, recette) est rangée dans [docs/realisation/](../docs/realisation/).

Méthode : skill **projet-de-a-a-z** (modèle SIPOL-CI), adapté à un projet existant.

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

## 5. Références

| Référence | Rôle |
| --- | --- |
| [docs/PLAN_DE_TRAVAIL.md](../docs/PLAN_DE_TRAVAIL.md) | Constats, identifiants de chantier (1.1, 4.3…), critères d'acceptation, journal des décisions |
| [README.md](../README.md) | Architecture, messagerie, configuration (fait foi jusqu'à l'itération 08) |
| [docs/RUNBOOKS.md](../docs/RUNBOOKS.md) | Procédures d'exploitation (DLQ, outbox) |
| `docs/events/catalogue-evenements.md` | Contrat asynchrone (créé à l'itération 00) |
| `CLAUDE.md` | Conventions et façon de travailler (créé à l'itération 00) |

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
