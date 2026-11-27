# ADR 0002 : bibliothèque de composants du Dashboard (remplacement de PrimeNG)

- **Statut** : accepté le 27/11/2026 (itération 07, Task 11, décision D16 ; décisions D17 à D22 de la note d'itération)
- **Date** : 27/11/2026
- **Décideurs** : l'utilisateur (décision du 27/11/2026), sur proposition de l'implémenteur et de l'orchestrateur de l'itération 07
- **Sources** : relevés du 27/11/2026 (registre npm, dépôts GitHub, archives npm des paquets, `angular.dev`), détaillés en annexe. Toute information non vérifiée est signalée « non vérifié ».

## Contexte

Le Dashboard Angular utilise PrimeNG (composants) et `@primeuix/themes` (thème Aura). La migration vers Angular 22 (itération 07, Task 6) exige PrimeNG 22. Constat du 27/11/2026 :

- **PrimeNG 22.1.5 et `@primeuix/themes` 3.1.1 ne sont plus sous licence MIT** : `LICENSE.md` « PrimeUI License », bibliothèques commerciales de PrimeTek, licence *Community* gratuite sous conditions (moins de 1 M USD de chiffre d'affaires, moins de 5 développeurs, moins de 10 employés, moins de 3 M USD de financement ; renouvellement annuel) ou licence *Commercial* payante ; **une clé est exigée** ; sans clé valide, `providePrimeNG` émet un avertissement console (« [PrimeUI] PrimeUI license is not configured. ») et injecte dans la page un bandeau rouge « Invalid PrimeUI License » (constaté au rendu, `#p-license-host`).
- PrimeNG 19.1.4, 20.4.0 et 21.1.10 (archives npm ouvertes) restent sous MIT, sans vérification de clé ; `@primeuix/themes` 2.0.3 est MIT. `primeicons` 7.0.0 est MIT ; `primeicons` 8.0.2 (septembre 2026) déclare « SEE LICENSE IN LICENSE.md » sans fichier de licence dans l'archive : non vérifié.
- La règle 8 de `docs/realisation/README.md` exige des dépendances sous licence libre (MIT, Apache 2.0, BSD) sauf décision consignée. L'utilisateur a décidé le 27/11/2026 (D16) de ne pas dépendre d'une bibliothèque commerciale ni d'une clé : Task 6 suspendue (lot conservé sur la branche locale `wip/07-angular-22-primeng-22`, commit `6006df2`), étude de remplacement (cette ADR).
- Le dépôt est revenu en Angular 21.2 + PrimeNG 21.1 (MIT).

## Besoin

Inventaire vérifié sur le code (branche Angular 21, 27/11/2026) : 10 gabarits `.html`, 11 fichiers `.ts` et 7 feuilles `.scss` touchent PrimeNG.

| Usage PrimeNG | Occurrences | Détail constaté |
| --- | --- | --- |
| `p-button` | 28 | `label`, `icon`, `severity` (`secondary` ×5, `danger` ×3), `[text]` (13), `[outlined]` (2), `[rounded]` (2), `[loading]` (2), `[disabled]`, `type`, `(onClick)` ; classe interne ciblée par `::ng-deep .shell__nav-btn.p-button` |
| `p-card` | 17 | gabarit `header` (7), classes ciblées (`.hd-overview-card .p-card-body` en `::ng-deep`) |
| `pInputText` | 13 | champs de formulaires réactifs et recherche |
| `p-table` | 4 | **2 tables serveur** (Patients, Staff : `[lazy]`, `[paginator]`, `[rows]`, `[totalRecords]`, `[first]`, `[loading]`, `[rowsPerPageOptions]="[10, 20, 50]"`, `[showCurrentPageReport]` avec libellé Transloco, `(onLazyLoad)` / `TableLazyLoadEvent`, `dataKey`, taille réduite), 2 tables simples (sondes du tableau de bord, planning d'un membre du personnel) ; gabarits `header`, `body`, `emptymessage`. **Aucun tri** (contrairement à l'hypothèse du plan : ni `sortable`, ni `pSortableColumn`), aucune sélection |
| `p-toolbar` | 2 | gabarits `start` et `end` |
| `p-tag` | 2 | `value` et `severity` (état de santé) |
| `p-dialog` | 2 | création Patient et Staff : `[modal]`, `[visible]` / `(visibleChange)`, largeur `min(32rem, 95vw)` / `min(40rem, 95vw)`, ni déplaçable ni redimensionnable |
| `p-confirm-dialog` + `ConfirmationService` | 2 + 2 appels | `message`, `header`, `icon`, `acceptButtonStyleClass: 'p-button-danger'`, `accept` |
| `p-toast` + `MessageService` | 1 + 21 appels `add` | `severity` (`success`, `error`), `summary`, `detail`, `life` (8000 ms sur les erreurs), `position="top-right"`, plusieurs messages empilables |
| `p-progress-spinner` | 1 | tableau de bord |
| `p-breadcrumb` + `MenuItem` | 1 | `[model]`, `[home]`, `homeAriaLabel`, `styleClass` ciblé par `::ng-deep` |
| Icônes `primeicons` (`pi pi-*`) | 27 | `icon="pi pi-…"` (boutons) et `MenuItem.icon` ; feuille `primeicons.css` dans `angular.json` (build et test) |
| Thème | 42 `var(--p-…)` dans 7 `.scss` | `--p-text-muted-color` (13), `--p-content-border-color` (9), `--p-content-border-radius` (6), `--p-red-500` (5), `--p-content-background` (5), `--p-text-color` (4) ; `providePrimeNG` avec le preset Aura |
| Utilitaires CSS (PrimeFlex, Tailwind) | aucun | `w-full` (15 occurrences) est défini à la main dans un `.scss` ; `justify-start` n'a aucune définition dans les feuilles de style du dépôt (sans effet) ; PrimeFlex n'est pas installé |
| Tests | 0 | aucun des 11 fichiers `.spec.ts` n'importe PrimeNG |

Comportements attendus (inchangés par le remplacement) : accessibilité (rôles et étiquettes WAI-ARIA, navigation au clavier des boutons, tableaux, boîtes de dialogue, fil d'Ariane), libellés via Transloco (FR/EN, y compris le libellé de pagination et les boutons de confirmation), thème clair seulement, composants standalone, compatibilité avec la détection par signaux et le zoneless (Task 9), taille du bundle initial (budget d'avertissement 1,1 Mo déjà dépassé : 1,26 Mo en Angular 21 + PrimeNG 21, seuil d'erreur 1,5 Mo).

## Options et candidats

Sources et méthode en annexe. Candidats écartés d'emblée : toute bibliothèque sous licence non libre, à clé de licence ou dont la licence a changé récemment sans garantie. Aucun des candidats ci-dessous n'a de mécanisme de clé de licence, de vérification de licence ni de télémétrie détecté dans son archive npm (recherche textuelle de `license-manager`, `verifyLicense`, `licenseKey`, « invalid license », `google-analytics`, `gtag`, `segment`, `mixpanel`, `sentry.io` : aucune occurrence), et la licence déclarée est identique sur la dernière version de chacune des quatre dernières versions majeures (relevé par version majeure ; l'historique intégral n'a pas été relu : non vérifié pour les versions intermédiaires). Aucun changement de licence annoncé n'a été trouvé dans les dépôts ; « non vérifié » pour les annonces hors dépôt.

| Candidat | Licence (registre + `LICENSE` du dépôt) | Dernière version (publication) | Pairs `@angular/core` | Verdict |
| --- | --- | --- | --- | --- |
| **Angular Material + CDK** | MIT (Google LLC, 2026) | 22.3.0 (18/11/2026) ; **21.2.14** (03/06/2026) | 22.x : `^22 \|\| ^23` ; **21.x : `^21 \|\| ^22`** | **Retenu** |
| NG-ZORRO (Ant Design) | MIT (Alibaba) | 22.2.1 (20/11/2026) ; 21.3.3 (18/07/2026) | `^22.0.0` ; 21.x : `^21.0.0` | Alternative, non retenu |
| Taiga UI | Apache-2.0 | 5.34.1 (24/11/2026) | `>=19.0.0` (+ pairs `@taiga-ui/*`, `@ng-web-apis/*`, `@maskito/*`) | Écarté (voir grille) |
| Spartan UI (`@spartan-ng/brain` + composants « helm ») | MIT | 1.11.0 (27/11/2026) ; 1.0.0 le 24/06/2026 | `>=21.0.0 <23.0.0` + `tailwindcss >=4`, `tw-animate-css`, `luxon` | Écarté (voir grille) |
| ng-bootstrap | MIT | 21.0.0 (22/06/2026) | `^22.0.0` ; 20.0.0 : `^21.0.0` | Écarté (voir grille) |
| Clarity (`@clr/angular`) | MIT (texte Broadcom, polices SIL OFL ; GitHub : licence « NOASSERTION ») | 18.5.1 (13/11/2026) | `^21.1.0 \|\| 22` | Écarté (voir grille) |
| ngx-bootstrap | MIT | 22.0.0 (12/08/2026) | `^22.0.0` | Non étudié en détail (même famille que ng-bootstrap, sans tableau) |
| PrimeNG 22 (Community) | PrimeUI License, clé obligatoire | 22.1.5 | `^22.1.0` | Exclu par D16 |
| PrimeNG 21 conservé | MIT | 21.1.10 | `^21.0.0` | Possible tant qu'Angular 21 est supporté (voir scénario b) |

### Grille comparative

| Critère | Angular Material + CDK | NG-ZORRO | Taiga UI | Spartan UI | ng-bootstrap | Clarity |
| --- | --- | --- | --- | --- | --- | --- |
| Gouvernance | Équipe Angular (Google) ; mêmes versions et dépôt que le CDK | Communauté (origine Ant Design / Alibaba) | Taiga Family (entreprise) | Mainteneur individuel à l'origine (copyright « Robin Goetz »), v1 en juin 2026 | Communauté ng-bootstrap | Broadcom (ex-VMware) |
| Suivi des majeures d'Angular | Même jour ou presque (22.0.0 le 03/06/2026) ; versions 21 compatibles 21 **et** 22 | Version N pour Angular N, pairs stricts `^N` (pas de version à cheval) | Pairs ouverts `>=19` | Pairs `>=21 <23` | Version N pour Angular N+1 (21.0.0 pour Angular 22, 22/06/2026) | Pairs `^21.1 \|\| 22` |
| Étoiles / issues ouvertes (GitHub) | 25 049 / 1 415 | 9 196 / 781 | 4 097 / 123 | 3 011 / 102 | 8 214 / 447 | 433 / 118 |
| Téléchargements npm (7 derniers jours) | 3 160 662 | 228 069 | 41 112 (`core`) | 134 597 | 775 881 | 38 608 |
| Dernière activité du dépôt | 27/11/2026 | 24/11/2026 | 27/11/2026 | 27/11/2026 | 22/06/2026 | 27/11/2026 |
| Installable avec Angular 22 (`npm install --dry-run`, dossier temporaire) | oui | oui | oui | oui | oui | non testé |
| Installable avec Angular 21 | oui (21.2.14) | oui (21.3.3) | oui **à condition de fixer `@angular/cdk@21`** (sinon ERESOLVE : pair `@angular/cdk >=19` sans plafond, npm choisit le CDK 22) | oui | oui (20.0.0) | non testé |
| Tableau (pagination serveur, taille de page, libellé) | `mat-table` + `mat-paginator` (`length`, `pageSize`, `pageSizeOptions`, événement `page`) ; libellé de plage via `MatPaginatorIntl` (à brancher sur Transloco) | `nz-table` : `nzFrontPagination`, `nzTotal`, `nzPageSizeOptions`, `nzShowTotal`, `(nzQueryParams)` | Tableau dans un paquet séparé (`@taiga-ui/addon-table`) ; pagination serveur à assembler | **Aucune primitive de tableau ni de pagination dans `@spartan-ng/brain`** (constaté dans l'archive) ; tableau « helm » : non vérifié ; `@tanstack/angular-table` 9.3.2 (MIT) serait à ajouter | `pagination` (constaté) ; **pas de composant de tableau** (aucun dossier dans l'archive : CSS Bootstrap) ; sélecteur de taille de page à écrire | `datagrid` (constaté), probablement plus lourd que le besoin (non mesuré) |
| Dialogue modal et confirmation | `MatDialog` ; **confirmation à écrire** (composant partagé) | `NzModalService` (+ `confirm`), `nz-popconfirm` | `TuiDialogService`, paquet `confirm` | `brain` : `dialog` et `alert-dialog` (constatés) ; composants « helm » : non vérifié | `modal` (constaté) : confirmation à écrire | Modal ; confirmation à écrire |
| Notifications empilables (toast) | `MatSnackBar` (**un seul message à la fois, file d'attente** : comportement différent de `p-toast`) | `NzMessageService` / notification (empilables) | `TuiAlertService` | `brain` : `sonner` (constaté) ; composant « helm » et `ngx-sonner` 3.1.0 (dernière publication 28/03/2025) : non vérifié pour Angular 22 | `toast` (constaté) : service à écrire | Alertes / toasts |
| Fil d'Ariane | **absent** (composant maison, ~1 composant ; aucun dossier `breadcrumb` dans l'archive) | `nz-breadcrumb` (constaté) | `breadcrumbs` (kit, constaté) | aucune primitive dans `brain` (constaté) | pas de composant (constaté) : classes CSS Bootstrap | non relevé |
| Tag / chip, carte, barre d'outils, spinner, bouton | `chips`, `card`, `toolbar`, `progress-spinner`, `button` (constatés dans l'archive) | `tag`, `card`, `layout`, `spin`, `button` (constatés) | `chip`, `badge` (kit), `loader`, `button` (core) (constatés) ; carte : non vérifié | `button`, `progress` dans `brain` ; spinner, carte, barre d'outils : non vérifié | classes Bootstrap ; `progressbar` | `button`, `card`, `badge` (constatés) |
| Icônes | `mat-icon` (police Material Symbols, Apache-2.0 `material-symbols` 0.49.0 ; ou SVG) ; **ou** `primeicons` 7.0.0 épinglé (MIT) | `@ant-design/icons-angular` | jeu d'icônes Taiga | Lucide (selon « helm ») | Bootstrap Icons | Clarity Icons |
| Thème | Material 3 (Sass `mat.theme`, variables CSS `--mat-sys-*`) | Variables de thème Ant Design (CSS `ng-zorro-antd.variable.css`) | Variables CSS Taiga | Tailwind 4 | Bootstrap (Sass) | Variables CSS Clarity |
| Dépendances d'outillage ajoutées | aucune | aucune | `@taiga-ui/*`, `@ng-web-apis/*`, `@maskito/*` (88 paquets installés au test, contre 12 à 13 pour Material) | Tailwind 4 + `tw-animate-css` + `luxon` ; code « helm » copié dans le dépôt, donc à maintenir | `bootstrap`, `@popperjs/core`, **`@angular/localize`** (pair obligatoire) | `@clr/ui`, `@angular/cdk` |
| Taille du bundle (prototype, Angular 21, production, voir ci-dessous) | **667,28 ko** (137,64 ko transférés) | **1,44 Mo** (243,47 ko) | non mesuré | non mesuré | non mesuré | non mesuré |
| Effort d'adoption estimé (jours-personne, hypothèse de l'auteur) | 9 à 12 | 7 à 10 | 10 à 13 | 12 à 15 | 11 à 14 | 12 à 15 |

**Raisons des écarts** : Taiga UI (tableau dans un paquet à part, pagination serveur à assembler, nombre de paquets et de pairs, paradigme propre : écart de conception marqué) ; Spartan UI (adopter Tailwind 4 pour tout le Dashboard, code des composants copié dans le dépôt et donc à maintenir, projet jeune : v1.0.0 en juin 2026, `ngx-sonner` non publié depuis mars 2025) ; ng-bootstrap (pas de tableau ni de sélecteur de taille de page : tout est à écrire, `@angular/localize` imposé) ; Clarity (écosystème de niche : 433 étoiles et 38 608 téléchargements hebdomadaires, datagrid surdimensionné) ; ces jugements d'opportunité sont ceux de l'auteur de l'ADR, les données chiffrées sont celles du relevé.

### Preuve de faisabilité (Step 4, jetable, hors dépôt)

Prototype d'un écran représentatif (barre d'outils avec champ et boutons, carte, tableau serveur paginé avec sélecteur de taille de page, tag, bouton d'action avec confirmation, dialogue de création, notification, spinner, fil d'Ariane quand le candidat le fournit), généré avec `@angular/cli@21`, **production, Angular 21.2**, dans `%TEMP%` (aucune ligne ajoutée au dépôt). Taille du **bundle initial** :

| Prototype | Initial brut | Initial transféré | Delta brut vs application vide |
| --- | --- | --- | --- |
| Application vide (Angular 21) | 91,97 ko | 27,55 ko | – |
| PrimeNG 21 (référence, thème Aura, `primeicons`) | 1,14 Mo | 215,45 ko | +1,05 Mo |
| **Angular Material 21** (thème prédéfini `azure-blue`) | **667,28 ko** | **137,64 ko** | **+575 ko** |
| NG-ZORRO 21 (CSS complet `ng-zorro-antd.min.css`) | 1,44 Mo | 243,47 ko | +1,35 Mo |

Limites du prototype : un seul écran, sans Transloco ni Keycloak ; Material sans fil d'Ariane ni icônes (police externe) ; NG-ZORRO sans optimisation du CSS ni des icônes. Extrapolation (non vérifiée par un build du Dashboard) : à périmètre égal, remplacer PrimeNG par Material ferait passer le bundle initial du Dashboard de 1,26 Mo à environ 0,8 Mo, **sous le seuil d'avertissement de 1,1 Mo** (D13) ; avec NG-ZORRO, le bundle augmenterait d'environ 0,3 Mo (à 1,5 Mo environ, au seuil d'erreur).

## Recommandation

**Angular Material + CDK**, pour ces raisons vérifiées :

1. **Licence et gouvernance** : MIT, équipe Angular, aucun mécanisme de clé ; un seul fournisseur pour Angular, le CDK et les composants ; versions publiées avec Angular (22.0.0 le 03/06/2026, 22.3.0 le 18/11/2026).
2. **Compatibilité sans rupture entre Angular 21 et 22** : `@angular/material@21.2.14` déclare `@angular/core ^21.0.0 || ^22.0.0` (idem 22.3.0 : `^22 || ^23`). La migration peut donc se faire **sur Angular 21 maintenant**, puis la Task 6 se réduit à la montée Angular 22 sans changement de bibliothèque (Material 21 → 22).
3. **Taille** : prototype à 667 ko contre 1,14 Mo pour PrimeNG et 1,44 Mo pour NG-ZORRO ; le budget du bundle redevient respecté (D13).
4. **Couverture** : tableau serveur paginé, dialogue, notification, spinner, chip, carte, barre d'outils, boutons. Manques à combler (petits, identifiés) : fil d'Ariane (1 composant maison, accessible, avec Transloco), dialogue de confirmation (composant partagé et service d'enveloppe), notifications empilées (`MatSnackBar` n'affiche qu'un message à la fois : service d'enveloppe à file ou composant dédié ; **différence de comportement à valider par l'utilisateur**).
5. **Écosystème et maintenance** : 25 049 étoiles, plus de 3,1 millions de téléchargements hebdomadaires, activité du dépôt le jour même.

**Alternative** : NG-ZORRO si l'utilisateur préfère un jeu complet (fil d'Ariane, message empilable, confirmation) : coût de bundle (+0,3 Mo), pairs stricts `^N` (changement de version de la bibliothèque à chaque majeure d'Angular), identité visuelle Ant Design.

Choix d'accompagnement (retenus par la décision ci-dessous) :

- **Icônes** : conserver `primeicons` **7.0.0 épinglé** (MIT, `^7.0.0` gardé sous Dependabot sans montée majeure, aucune vérification de clé) pour limiter le périmètre, ou passer à `mat-icon` (Material Symbols, Apache-2.0) ; `primeicons` 8.x est à éviter tant que sa licence n'est pas vérifiée.
- **Thème** : Material 3 (variables CSS `--mat-sys-*`), thème clair ; les 42 `var(--p-…)` sont remplacés par des variables du Dashboard (`--hd-*`) alimentées par le thème.
- **Pagination** : `MatPaginatorIntl` branchée sur Transloco (libellés FR/EN, libellé de plage).

## Conséquences

- **Bundle** : baisse attendue d'environ 0,45 Mo (prototype), à confirmer au build réel ; budget d'avertissement de 1,1 Mo potentiellement retrouvé.
- **Tests** : aucun test existant n'importe PrimeNG ; les 97 tests de la Task 2 restent. À ajouter : tests des composants et services maison (confirmation, notifications, fil d'Ariane, libellés du paginateur), de l'ordre d'une quinzaine de tests ; les composants de pages n'ont pas de tests aujourd'hui.
- **Recette** : l'aspect visuel change (Material remplace Aura) : les captures de référence Angular 19 ne sont plus comparables au pixel ; la recette CT-07-001 à 008 sert alors de contrôle fonctionnel, et de **nouvelles captures de référence** doivent être prises après la migration de bibliothèque pour la suite (Angular 22).
- **Thème** : 7 feuilles de style à réécrire (42 variables) et 4 sélecteurs `::ng-deep` ciblant des classes `.p-*` à remplacer (bouton de navigation du shell, fil d'Ariane, corps de carte).
- **i18n** : libellés du paginateur et des boutons de confirmation à fournir par Transloco ; pas de sélecteur de date dans le Dashboard : aucun adaptateur de dates nécessaire.
- **Zoneless (Task 9)** : `provideZonelessChangeDetection` est stable depuis Angular 20.2 (constaté : `@publicApi 20.2`) ; la compatibilité d'Angular Material avec le zoneless n'a pas été testée : non vérifié, à contrôler en Task 9. Dépendances restantes à `zone.js` : inchangées.
- **Dépendances** : retrait de `primeng` et `@primeuix/themes` (et de leurs entrées dans le bloc `ignore` temporaire de Dependabot, à retirer en Task 10) ; ajout de `@angular/material` et `@angular/cdk`.

## Plan de migration chiffré (hypothèses, jours-personne)

Périmètre : 10 gabarits, 11 fichiers `.ts`, 7 feuilles `.scss`, `app.config.ts`, `angular.json`, 73 éléments PrimeNG et 21 gabarits `pTemplate`.

| # | Tâche | Contenu | Fichiers | Effort |
| --- | --- | --- | --- | --- |
| A | Socle | Installer `@angular/material` et `@angular/cdk` (21) ; thème Material 3 ; variables `--hd-*` ; icônes ; retirer `providePrimeNG` | `package.json`, `angular.json`, `styles.scss`, `app.config.ts` | 1 |
| B | Composants partagés | `ConfirmDialogComponent` + service d'enveloppe (même signature que `ConfirmationService.confirm`), `NotificationService` (remplace `MessageService`, file d'attente), `AppBreadcrumb` maison, `MatPaginatorIntl` Transloco | 4 nouveaux fichiers + 4 specs | 2 |
| C | Shell et accès refusé | boutons de navigation, authentification, fil d'Ariane, toast | `admin-shell`, `app-breadcrumb`, `access-denied` | 1 |
| D | Patients | liste (tableau serveur, barre d'outils, dialogue de création), formulaire, détail (cartes, confirmation) | 3 composants, 6 fichiers | 2,5 |
| E | Staff | idem, plus tableau du planning | 3 composants, 6 fichiers | 2,5 |
| F | Tableau de bord | cartes, tag, spinner, tableau des sondes | 1 composant, 3 fichiers | 1 |
| G | Tests et recette | 15 tests nouveaux ; ajustement des 97 ; recette CT-07-001 à 008 ; nouvelles captures de référence | specs, `docs/realisation/recette/iteration-07.md` | 1,5 |
| H | Nettoyage | retrait de PrimeNG et du thème, Dependabot, audit, documentation de réalisation | `package.json`, `package-lock.json`, `.github/*`, notes | 0,5 |
| | **Total (Angular Material)** | | | **12 (fourchette 9 à 12)** |

Risques : tableau serveur (régression de pagination ou du libellé de plage) ; notifications empilées ; accessibilité des composants maison (fil d'Ariane, confirmation) ; dérive visuelle ; ampleur de la recette (aucune capture de référence valide pour Material). Atténuations : tests des composants maison, parcours de recette CT-07-003 et 004 sur chaque table, revue d'accessibilité manuelle (clavier, lecteur d'écran), captures de référence prises avant la montée Angular 22.

### Scénario (a) : dans l'itération 07, avant la reprise de la Task 6 (retenu)

- Task 12 du plan d'itération (insérée avant la reprise de la Task 6) : tâches A à H ci-dessus, **sur Angular 21** (Material 21.2.14).
- Task 6 reprise **sans PrimeNG ni `@primeuix/themes`** : `ng update` Angular 22, `@angular/material` et `@angular/cdk` en 22, TypeScript et lint ; effort réduit (environ 1 jour, hors recette). Les migrations de gabarits `pTemplate` / `styleClass` de la Task 6 deviennent sans objet.
- Tasks 7 à 10 inchangées, après la Task 6 (voir faisabilité sur Angular 21 ci-dessous).
- **Échéance** : au 27/11/2026, il reste environ 23 jours ouvrés jusqu'au 31/12/2026 (Noël déduit, autres congés non déduits) et environ 43 jusqu'au 31/01/2027. Charge cumulée estimée : remplacement 12 j (recette et nouvelles captures comprises) + Task 6 réduite 1 j + Tasks 7 à 10 environ 5 à 6 j (hypothèse non chiffrée par le plan) = **18 à 19 jours-personne**. Avec l'échéance d'audit d'origine (31/12/2026), la marge aurait été d'environ 4 jours ; **depuis la correction D19 (toutes les exceptions au 31/01/2027), la marge est d'environ 24 jours**, hors revue de fin d'itération, PR, CI et disponibilité de l'utilisateur pour la recette manuelle (chemin critique).

### Scénario (b) : itération dédiée, Angular 21 + PrimeNG 21 (MIT) conservés d'ici là (écarté)

- Itération 07 close sur Angular 21 : Tasks 7, 8, 9 (si D6 validée) et 10 sur Angular 21 ; Task 6 retirée de l'itération 07 (Angular 22 reporté).
- Nouvelle itération (09 ou 08bis) : remplacement de PrimeNG par Angular Material (tâches A à H, sur Angular 21) puis passage à Angular 22 (Task 6 réduite, 1 j).
- **Support d'Angular 21** (`angular.dev/reference/releases`, 27/11/2026) : sortie 19/11/2025, support actif terminé le 03/06/2026, **LTS (correctifs de sécurité) jusqu'en 06/2027** ; Angular 22 : support actif jusqu'en 06/2027, LTS jusqu'en 06/2028 ; Angular 23 prévu vers 06/2027. Le scénario (b) est donc supporté par Angular jusqu'à mi-2027, **PrimeNG 21 restant MIT mais sans garantie de correctifs** (dernière version de la branche 21 : 21.1.10 ; politique de maintenance de PrimeNG pour la 21 : non vérifié).
- **Échéance d'audit** : voir ci-dessous (indépendante du choix de bibliothèque).

### Échéance d'audit (corrigée par la décision D19)

`.github/audit-exceptions.md` contenait 21 exceptions sur la branche Angular 21 : 5 pour `brace-expansion` (réexamen **31/12/2026**) et 16 pour l'outillage de build (réexamen 31/01/2027). Constats :

- Les cinq avis `brace-expansion` ne sont pas résolus par la montée en Angular 22 (ils figuraient encore parmi les 20 exceptions restantes du lot suspendu de la Task 6) ; ils viennent de l'outillage (voir la chaîne détaillée à la section Décision, point 3), et non d'une dépendance d'exécution, contrairement à l'ancienne justification (« Dépendance d'exécution… correctif par la montée Angular 19 vers 22 »).
- **Correction faite le 27/11/2026** : justification réécrite (outillage de build, chaîne `eslint` → `minimatch` 3 → `brace-expansion` 1.1.12, absent de l'image du Dashboard) et réexamen au 31/01/2027 pour les cinq lignes ; format et colonnes conservés. Constat : 21 exceptions sur 21 sont désormais au 31/01/2027 (aucune au 31/12/2026) ; la contrainte du 31/12/2026 tombe, l'échéance effective de l'itération est le **31/01/2027**.
- La règle D12 de l'itération 07 (retrait des exceptions disparues, justification nouvelle et datée pour celles qui restent) s'applique en Task 10 ; la correction de fond (mise à jour de `brace-expansion` 1.x) n'est pas évaluée : à examiner alors.

### Tasks 7 à 10 sur Angular 21

| Task | Faisable sur Angular 21 ? | Constat (27/11/2026) |
| --- | --- | --- |
| 7 : builder `@angular/build` | **Oui** | `@angular/build` 21.2.31 expose les builders `application`, `dev-server`, `extract-i18n`, `karma`, `ng-packagr`, `unit-test` (`builders.json`) ; la migration facultative `use-application-builder` a été proposée par `ng update` en Angular 21 (Task 4) |
| 8 : Vitest | **Oui**, par `@angular/build:unit-test` | le builder `unit-test` existe en 21.2.31 (dépendance `vitest ^4.0.8`) ; le schematic `refactor-jasmine-vitest` existe dans `@schematics/angular` 21 ; la migration automatique « Karma vers Vitest » n'est proposée par `ng update` qu'en Angular 22 : la bascule se fait donc à la main (configuration du builder + schematic) |
| 9 : zoneless (D6) | **Oui** | `provideZonelessChangeDetection` stable depuis 20.2 ; avec Angular 21, le comportement de Material et de PrimeNG 21 en zoneless est **non vérifié** (à contrôler au prototype de la Task 9) ; la règle de lint `prefer-on-push-component-change-detection` n'existe qu'à partir d'`angular-eslint` 22 |
| 10 : audit, Dependabot, CI de bout en bout | **Oui** | indépendante de la version d'Angular ; exceptions à reconsidérer (voir plus haut) |

Dans le scénario (a), retenu, l'ordre est : remplacement de la bibliothèque (Angular 21), Task 6 réduite (Angular 22), Tasks 7 à 10. Dans le scénario (b), Tasks 7 à 10 sur Angular 21 d'abord, remplacement et Angular 22 ensuite ; dans les deux cas, la bibliothèque est remplacée **avant** le passage au zoneless si possible, pour ne tester la détection de changements qu'une fois.

## Décision

Décision de l'utilisateur du 27/11/2026 (numérotation de la note d'itération entre parenthèses) :

1. **Bibliothèque : Angular Material + CDK** (D17).
2. **Scénario (a)** (D18) : remplacement **dans l'itération 07, sur Angular 21**, puis reprise de la Task 6 réduite à la montée Angular 22 (migrations `ng update` du lot suspendu réutilisées : `ChangeDetectionStrategy.Eager`, `withXhr()`, diagnostics des `tsconfig`, TypeScript 6, `angular-eslint` 22, règle de lint consignée ; **sans** PrimeNG 22 ni `@primeuix/themes` 3), puis Tasks 7 à 10.
3. **Exceptions d'audit `brace-expansion`** (D19) : justification **corrigée** (outillage de build) et réexamen reporté au **31/01/2027**, comme les autres exceptions d'outillage. Chaîne constatée par `npm ls --package-lock-only brace-expansion` sur l'arbre Angular 21 : la version concernée par les cinq avis (`<=1.1.20`) est la copie hoistée `brace-expansion@1.1.12`, atteinte uniquement par `eslint@9.39.5` → `minimatch@3.1.5` ; les autres copies (5.1.0, via `@angular/cli` → `pacote` → `glob` / `minimatch` et `typescript-eslint`) ne sont pas concernées ; toutes sont marquées `dev` dans `package-lock.json` et absentes de l'image nginx (l'étage final du `Dockerfile` ne copie que `dist/healthy-dashboard/browser`). Correctif à examiner en Task 10 (`npm audit` indique qu'un correctif est disponible : `brace-expansion` 1.1.21 ou plus ; mise en œuvre non évaluée).
4. **Icônes** (D20) : `mat-icon` avec **Material Symbols**, police **auto-hébergée via npm** (aucun CDN externe) ; `primeicons` retiré.
5. **Notifications** (D21) : `MatSnackBar` accepté (un message à la fois, file d'attente) ; changement de comportement consigné et recetté.
6. **Aspect** (D22) : thème Material 3 proche de la palette actuelle ; la recette compare le comportement (CT-07-001 à 008) ; de nouvelles captures prises après la migration deviennent la référence.

L'option (b) (itération dédiée, Angular 21 + PrimeNG 21 conservés) est écartée. Le plan de migration retenu est détaillé ci-dessus (tâches A à H) et formalisé dans le plan d'itération sous la **Task 12** (5 commits verts : socle et composants communs, shell et tableau de bord, Patients, Staff, nettoyage), avec la Task 6 réduite ensuite.

## Annexe : sources et relevés (27/11/2026)

- Registre npm : `npm view <paquet> version license peerDependencies time` (`@angular/material`, `@angular/cdk`, `ng-zorro-antd`, `@taiga-ui/core`, `@taiga-ui/kit`, `@taiga-ui/addon-table`, `@spartan-ng/brain`, `@spartan-ng/cli`, `@ng-bootstrap/ng-bootstrap`, `@clr/angular`, `ngx-bootstrap`, `primeng`, `@angular/aria`, `@tanstack/angular-table`, `ngx-sonner`) ; dernière version de chacune des quatre dernières versions majeures (licence et pair `@angular/core`).
- Fichiers `LICENSE` des dépôts (`raw.githubusercontent.com`) : `angular/components` (MIT, Google LLC 2026), `NG-ZORRO/ng-zorro-antd` (MIT, Alibaba), `taiga-family/taiga-ui` (Apache 2.0), `ng-bootstrap/ng-bootstrap` (MIT), `spartan-ng/spartan` (MIT), `vmware-clarity/ng-clarity` (MIT, Broadcom, polices SIL OFL 1.1).
- API GitHub (`api.github.com/repos/<dépôt>`) : étoiles, issues ouvertes, dernière poussée ; API de téléchargements npm (`api.npmjs.org/downloads/point/last-week`).
- Archives npm téléchargées (`npm pack`) de `@angular/material`, `ng-zorro-antd`, `@spartan-ng/brain`, `@taiga-ui/core`, `@taiga-ui/kit`, `@ng-bootstrap/ng-bootstrap`, `@clr/angular` : recherche textuelle de mécanismes de licence et de télémétrie (aucune occurrence) ; archives `primeng` 19.1.4, 20.4.0, 21.1.10 (MIT, aucun `license-manager`) et 22.1.5 (PrimeUI License, `@primeui/license-manager`, `verifyLicense`, `showInvalidLicenseBanner`).
- Installabilité : `npm install --dry-run` dans un dossier temporaire hors dépôt, avec `@angular/{core,common,forms,router,platform-browser}` en 21 puis en 22 et chaque candidat (résultats dans la grille).
- Support d'Angular : `https://angular.dev/reference/releases` (versions 20 à 23).
- Prototypes de taille : projets générés par `@angular/cli@21` dans `%TEMP%`, `ng build` (production, budgets relevés pour ne pas échouer), valeur « Initial total » ; jetables, non commités.
- Code du Dashboard : recherche dans la branche `iteration/07_migration_angular` (Angular 21 + PrimeNG 21), commit `40220bd`.
