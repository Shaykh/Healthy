# Iteration 12 - RCT-12-16 : présentation des écrans dans le style du tableau de bord

**Goal:** Les écrans du portail pro et les écrans du back-office livrés à l'itération 12 présentent leurs informations comme le tableau de bord du back-office : page titrée avec une introduction, sections en cartes Material à bordure, informations en grille de libellés et valeurs, statuts en badges colorés, listes en tableaux ou en cartes, états vides et erreurs mis en forme. L'accueil du portail pro devient un tableau de bord du professionnel.
**Origine:** retour de recette du 11/12/2026 (« l'affichage des informations laisse à désirer ; un design un peu comme celui du tableau de bord serait mieux »). Décision de l'utilisateur : passe faite maintenant, après RCT-12-14.
**Prérequis:** RCT-12-14 (formulaires à la demande, [plan](iteration-12-rct-12-14-formulaires-a-la-demande.md)) terminé : les vues en lecture et les boutons qu'il a créés sont mis en forme ici, sans changer leur comportement.
**Architecture:** front seul (`Healthy.Web/projects/{shared,pro-portal,backoffice}`) ; aucun changement de contrat, de route, d'API ni de service ; aucune nouvelle dépendance (Angular Material et la charte `Healthy.DesignSystem` suffisent).
**Reference executable:** `backoffice/src/app/features/admin/admin-dashboard/admin-dashboard.component.{html,scss}` (classes `hd-section`, `hd-kpi-row`, `hd-stat-card`, `hd-tag[data-severity]`, `hd-table-card`, `hd-loading`, `hd-error-card`) ; jetons dans `Healthy.DesignSystem/dist/css/healthy-tokens.css` (`--hy-color-*`, `--hy-space-*`, `--hy-radius-*`, `--hy-elevation-*`, `--hy-font-weight-*`) ; [ADR 0003](../docs/adr/0003-charte-graphique-et-jetons-de-design.md).

## Règles de présentation

1. **Page** : un en-tête de page (titre `h1`, introduction courte en `--hy-color-text-secondary`, lien de retour éventuel, actions de page à droite), puis des sections.
2. **Section** : carte Material `appearance="outlined"` avec un titre (`h2`) et, si utile, une action d'en-tête (par exemple « Modifier les informations » de RCT-12-14) alignée à droite du titre.
3. **Informations en lecture** : grille de libellés et valeurs (`dl`, deux colonnes sur grand écran, une sur petit écran), libellé en petites capitales comme `hd-stat-card__label`, valeur en texte principal ; valeur absente : « Non renseigné » en `--hy-color-text-muted`.
4. **Statuts** : badge (forme de `hd-tag`) avec une sévérité, et toujours un texte (jamais la couleur seule). Correspondance : `verified`, `published`, `active` → succès ; `pending_verification`, `pending`, `invited` → information ; `draft` → neutre ; `rejected`, `suspended` → danger ; `revoked`, `expired` → neutre.
5. **Listes** : données tabulaires (membres, actes, file des vérifications, référentiels, résultats de recherche) en `mat-table` dans une carte (comme `hd-table-card`) ; objets riches (sites, justificatifs) en grille de cartes. État vide : icône, message et, si une action existe, son bouton.
6. **Messages** : erreurs et confirmations dans un encadré coloré (`danger`, `success`, `info`, `warning`, conteneur et texte de la charte), en gardant `role="alert"` ou `role="status"` existants ; chargement comme `hd-loading`.
7. **Charte** : uniquement les rôles `--hy-*` (aucune couleur en dur, contrôle `check-hardcoded-colors.sh`) ; espacements `--hy-space-*` ; contraste conforme (`Healthy.DesignSystem/dist/contrastes.md`) ; mode sombre géré par les jetons.
8. **Accessibilité** : hiérarchie de titres (`h1` puis `h2`), `dl`/`dt`/`dd` pour les informations, tableaux avec `scope="col"`, focus visible, cibles tactiles `--hy-density-touch-target`.
9. **Comportement inchangé** : aucune règle métier, aucun appel d'API, aucun ordre d'action modifié ; les classes et attributs utilisés par les tests existants sont conservés autant que possible (sinon, adapter le sélecteur sans retirer d'assertion et le justifier dans la note).
10. Libellés nouveaux en **français et en anglais**.

## Tâches

### Task 1: Composants de présentation partagés (`shared/ui`)

- [x] Step 1: Tests rouges puis composants standalone, `OnPush`, exportés par `shared/ui/index.ts`, préfixe de sélecteur `app-ui-` comme `app-ui-breadcrumb` :
  - `PageHeaderComponent` (`title`, `intro` optionnel, `backLink` et `backLabel` optionnels ; contenu projeté `[actions]`) ;
  - `SectionCardComponent` (`title`, `intro` optionnel ; contenu projeté `[actions]` dans l'en-tête et contenu principal) ;
  - `InfoListComponent` (`items: { label: string; value: string | null | undefined }[]`, `emptyLabel`) rendant un `dl` en grille ;
  - `StatusBadgeComponent` (`label`, `severity: 'success' | 'info' | 'warning' | 'danger' | 'neutral'`) ;
  - `EmptyStateComponent` (`icon`, `message` ; contenu projeté pour l'action) ;
  - `NoticeComponent` (`severity`, contenu projeté ; `role` passé en entrée, `alert` par défaut pour `danger`, `status` sinon) ;
  - fonction `statusSeverity(status: string): Severity` appliquant la correspondance de la règle 4 (statut inconnu → `neutral`).
- [x] Step 2: `npx ng test shared --watch=false --coverage` (branches ≥ 94 %), `npx ng lint`.

### Task 2: Portail pro, accueil en tableau de bord

- [x] Step 1: Tests rouges dans `home.component.spec.ts` : tuiles (comme `hd-kpi-row`/`hd-stat-card`) « Mon profil » (statut de vérification en badge, lien vers `/profile`, invitation à créer le profil s'il n'existe pas) et « Mon établissement » (nom et statut de l'établissement actif en badge par `EstablishmentNamesService`, lien vers `/establishment`, invitation à créer s'il n'y en a pas) ; erreurs de chargement absorbées (tuile sans statut, lien conservé). Lectures : `getMyProfessionalProfile` (404 = pas de profil) et `getMyEstablishments`, déjà utilisées par le portail ; aucune nouvelle route.
- [x] Step 2: Implémenter ; remplacer le texte « Les services arrivent bientôt » par ces tuiles (garder titre et introduction).

### Task 3: Portail pro, écrans existants

- [x] Step 1: Appliquer les composants de la Task 1 à : Mon profil (informations, statut, motif de refus en encadré `danger`, justificatifs en cartes avec badge « Déposé » ou « À déposer »), Mon établissement (informations, statut, sites en grille de cartes, autorisation, liens d'administration en barre d'actions), vue de membre (`features/establishment/member`), Membres (tableau : e-mail, rôles, statut en badge, action), Actes (tableau), Paramètres (informations en lecture), Invitation (carte centrée), page introuvable.
- [x] Step 2: Adapter les tests (sélecteurs seulement, aucune assertion retirée) et ajouter ceux des badges (sévérité attendue par statut).
- [x] Step 3: `npx ng test pro-portal --watch=false --coverage` (branches 100 %), `npx ng lint`, `npx ng build pro-portal`.

### Task 4: Back-office, écrans de l'itération 12

- [x] Step 1: Appliquer les composants à : file des vérifications (tableau dans une carte, type et statut en badge), dossier de vérification (sections en cartes, informations en grille, justificatifs en liste avec action, décision dans une barre d'actions), suspensions (résultats en tableau, panneau du compte en carte, statut en badge), référentiels (tableau dans une carte), support (fiche du compte en carte, appartenances en tableau, statuts en badge).
- [x] Step 2: Adapter les tests comme en Task 3.
- [x] Step 3: `npx ng test backoffice --watch=false --coverage` (branches ≥ 75,87 %, valeur actuelle, seuil 75 % dans `angular.json`), `npx ng lint`, `npx ng build backoffice`.

Hors périmètre : tableau de bord du back-office (référence, inchangé), écrans hérités Patients et Personnel, web patient (page unique), application mobile.

### Task 5: Documentation, vérifications finales et trace

- [x] Step 1: `docs/FRONTEND_ARCHITECTURE.md` : section « Présentation des écrans » (règles 1 à 8, composants de `shared/ui`, correspondance des statuts) et règle : tout nouvel écran les utilise.
- [x] Step 2: `npx ng test shared|pro-portal|backoffice|patient-web --watch=false --coverage`, `npx ng lint`, `npx ng build pro-portal`, `npx ng build backoffice`, `npx ng build patient-web`, `bash .github/scripts/check-hardcoded-colors.sh Healthy.Web/projects` (depuis la racine).
- [x] Step 3: Note de réalisation `docs/realisation/implementation-notes/iteration-12.md` : section « RCT-12-16 : présentation des écrans (11/12/2026) » juste avant « ## Limites restantes ».
- [x] Step 4: Cahier de recette `docs/realisation/recette/iteration-12.md` : passer la plage « (RCT-12-01 à RCT-12-NN) » au dernier numéro ; puce RCT-12-16 en fin de fichier, avec les écrans à revoir visuellement (fr et en, clair et sombre).

## Critères d'acceptation

1. Les écrans listés utilisent en-tête de page, cartes de section, grille d'informations et badges de statut ; aucun paragraphe de données « à plat » ne subsiste.
2. L'accueil du portail pro montre l'état du profil et de l'établissement avec un accès direct à chacun.
3. Comportement inchangé : tous les tests existants passent, sans assertion retirée ; couverture, lint, builds et contrôle des couleurs verts.

## Contraintes d'exécution

- Ne pas toucher la pile Docker de recette (`hy-it12`) ni de fichiers hors `Healthy.Web/projects/{shared,pro-portal,backoffice}`, `docs/FRONTEND_ARCHITECTURE.md`, ce plan et les deux documents de la Task 5 : d'autres retours de recette sont traités en parallèle dans le même arbre de travail.
- Modifier la note de réalisation et le cahier de recette **en fin de travail**, par des insertions ciblées, en relisant le fichier juste avant.
- Ni commit ni push.

## Historique du plan

| Date | Modification |
| --- | --- |
| 11/12/2026 | Plan rédigé à partir du retour de recette (style du tableau de bord) ; exécution après RCT-12-14, décision de l'utilisateur |
