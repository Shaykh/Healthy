# Iteration 12 - RCT-12-14 : formulaires affichés à la demande

**Goal:** Dans les écrans du portail pro et du back-office, les informations sont d'abord affichées en lecture ; un formulaire n'apparaît qu'après un clic sur un bouton dédié (« Modifier… », « Ajouter… », « Inviter… », « Déposer… »), et se referme à l'annulation ou après un enregistrement réussi.
**Origine:** retour de recette du 11/12/2026 (« il serait mieux de n'afficher les formulaires qu'après click d'un bouton spécifique ») ; même principe que RCT-12-09 pour les sites (`siteFormOpen`, bouton « Ajouter un site », « Annuler »), qui sert de modèle.
**Architecture:** front seul (`Healthy.Web/projects/pro-portal`, `Healthy.Web/projects/backoffice`) ; aucun changement de contrat, de route, d'API ni de service. Pas de nouvelle dépendance.
**Reference executable:** `pro-portal/src/app/features/establishment/establishment.component.{ts,html,spec.ts}` (sites, RCT-12-09), `backoffice/src/app/features/referentials/referential-list/` (bouton « Ajouter » puis formulaire, déjà conforme).

## Règles communes (s'appliquent à chaque écran)

1. **Lecture d'abord** : à l'ouverture, l'écran affiche les données existantes en lecture (liste, carte ou liste de définitions `dl`), sans champ de saisie. Les valeurs vides sont signalées par un libellé (« Non renseigné »), jamais par un champ vide.
2. **Bouton dédié** : un bouton nomme l'action (« Modifier mon profil », « Ajouter un acte », …). S'il n'existe encore aucune donnée (profil ou établissement à créer), un message d'état vide et un bouton de création remplacent la lecture.
3. **Ouverture** : le clic affiche le formulaire **à la place** de la lecture (modification) ou sous la liste (ajout), pré-rempli avec les valeurs courantes pour une modification ; le bouton d'ouverture est masqué tant que le formulaire est ouvert. Le focus va au premier champ.
4. **Annuler** : un bouton « Annuler » (type `button`) referme le formulaire, **rétablit** les valeurs courantes (aucune saisie conservée) et rend le focus au bouton d'ouverture.
5. **Succès** : après un enregistrement réussi, le formulaire se referme et la lecture affiche les nouvelles valeurs (les messages de succès existants sont conservés).
6. **Échec** : une erreur de validation locale ou du serveur laisse le formulaire ouvert avec la saisie, et affiche l'erreur comme aujourd'hui.
7. **Un seul formulaire ouvert à la fois** par écran : en ouvrir un referme l'autre (sans enregistrer).
8. **Dépôt de fichier** : plus de champ `<input type="file">` visible en permanence. Un bouton (« Déposer », « Remplacer » si une pièce existe déjà) déclenche le sélecteur de fichier (champ masqué, `click()` programmatique, libellé accessible conservé sur le bouton). Les contrôles de type et de taille existants restent.
9. **Recherches** : un champ de recherche (Support, Suspensions) n'est pas un formulaire de saisie de données ; il reste affiché.
10. Libellés en **français et en anglais** (`public/i18n/{fr,en}.json`) ; réutiliser les libellés existants quand ils conviennent (« Annuler » : clé existante de l'écran ou nouvelle clé de l'application, pas de texte en dur). Aucune couleur en dur ; jetons `--hy-*` seulement.
11. **Signals** et `ChangeDetectionStrategy.OnPush` comme le reste du code ; pas de composant générique imposé : un signal `…FormOpen` par formulaire, comme `siteFormOpen`. Un petit utilitaire partagé n'est permis que s'il évite une vraie duplication et reste dans l'application concernée.

## Écrans concernés

| Écran | État actuel | Cible |
| --- | --- | --- |
| Portail pro, **Mon profil** (`features/profile`) | formulaire du profil toujours affiché ; un `input file` par justificatif | lecture du profil (nom, profession, numéro d'Ordre si exigé, téléphone, statut, motif de refus le cas échéant) + « Modifier mon profil » ; sans profil : message et « Créer mon profil » ; justificatifs : liste par type (déposé ou non) avec bouton « Déposer » / « Remplacer » (règle 8) |
| Portail pro, **Mon établissement** (`features/establishment`) | formulaire de création toujours affiché sans établissement ; formulaire des informations toujours affiché ; `input file` de l'autorisation visible | sans établissement : message et « Créer un établissement » ; informations en lecture + « Modifier les informations » ; sites : inchangé (déjà conforme) ; autorisation : liste des pièces déposées + « Déposer l'autorisation » (règle 8) |
| Portail pro, **Membres et invitations** (`features/establishment/members`) | formulaire d'invitation toujours affiché | liste + « Inviter un membre » ; formulaire refermé après l'envoi (message « Invitation envoyée » conservé) |
| Portail pro, **Actes et tarifs** (`features/establishment/acts`) | formulaire d'ajout toujours affiché | liste + « Ajouter un acte » ; refermé après l'ajout |
| Portail pro, **Paramètres** (`features/establishment/settings`) | formulaire toujours affiché | valeurs en vigueur en lecture (horizon, préavis, délai d'annulation, paiement sur place, acompte, rappels, version) + « Modifier les paramètres » ; refermé après l'enregistrement (nouvelle version affichée) |
| Back-office, **Suspensions** (`features/suspensions/suspension-search`) | à la sélection d'un compte non suspendu, formulaire de suspension affiché d'emblée | panneau du compte sélectionné + bouton « Suspendre » ; le formulaire n'apparaît qu'au clic ; « Lever la suspension » inchangé |

Hors périmètre (déjà conformes, à ne pas modifier) : référentiels (bouton « Ajouter »), refus d'une vérification (`rejecting()`), patients et personnel (dialogues et `editMode()`), recherche du support, invitation (simple bouton « Accepter »), web patient (aucun formulaire).

## Tâches

### Task 1: Portail pro, Mon profil

- [x] Step 1: Tests rouges dans `profile.component.spec.ts` : (a) profil existant : aucun champ de saisie du profil visible, valeurs affichées en lecture, bouton « Modifier mon profil » ; (b) clic : formulaire pré-rempli, bouton masqué ; (c) « Annuler » : formulaire fermé, saisie abandonnée (la réouverture montre les valeurs courantes) ; (d) enregistrement réussi : formulaire fermé, lecture à jour ; (e) erreur serveur : formulaire ouvert, saisie conservée ; (f) sans profil : message et « Créer mon profil », puis formulaire vide ; (g) justificatifs : aucun `input[type=file]` visible, bouton « Déposer » par type, « Remplacer » quand déposé, le clic déclenche le sélecteur (espionner `click()` du champ masqué), dépôt et erreurs de type et taille inchangés.
- [x] Step 2: Implémenter ; adapter les tests existants qui saisissaient directement dans le formulaire (ouvrir d'abord le formulaire, sans retirer aucune assertion ; justifier dans la note).
- [x] Step 3: `npx ng test pro-portal --watch=false --coverage` (branches 100 %), `npx ng lint`.

### Task 2: Portail pro, Mon établissement

- [x] Step 1: Tests rouges dans `establishment.component.spec.ts` : création derrière « Créer un établissement » ; informations en lecture puis « Modifier les informations » (ouvrir, annuler, succès, échec) ; un seul formulaire ouvert à la fois (ouvrir les informations referme le formulaire de site, et inversement) ; autorisation derrière « Déposer l'autorisation » (règle 8), pièces déposées listées.
- [x] Step 2: Implémenter ; les sites gardent leur comportement (RCT-12-09).
- [x] Step 3: mêmes validations que Task 1.

### Task 3: Portail pro, Membres, Actes, Paramètres

- [x] Step 1: Tests rouges dans `members.component.spec.ts`, `acts.component.spec.ts`, `settings.component.spec.ts` : formulaire masqué à l'ouverture, bouton dédié, annulation (saisie abandonnée), fermeture après succès, maintien ouvert sur erreur ; pour les paramètres, valeurs en vigueur en lecture.
- [x] Step 2: Implémenter.
- [x] Step 3: mêmes validations que Task 1 ; `npx ng build pro-portal`.

### Task 4: Back-office, Suspensions

- [x] Step 1: Tests rouges dans `suspension-search.component.spec.ts` : compte non suspendu sélectionné : bouton « Suspendre », pas de formulaire ; clic : formulaire ; « Annuler » : fermé et vidé ; succès : fermé ; changer de compte sélectionné referme le formulaire.
- [x] Step 2: Implémenter.
- [x] Step 3: `npx ng test backoffice --watch=false --coverage` (seuil des branches de `angular.json` respecté, et pas en dessous de la valeur actuelle, 75,87 %), `npx ng lint`, `npx ng build backoffice`.

### Task 5: Vérifications finales et trace

- [x] Step 1: `npx ng test shared --watch=false --coverage` (si `shared` est touché), `npx ng test pro-portal|backoffice --watch=false --coverage`, `npx ng lint`, `npx ng build pro-portal`, `npx ng build backoffice`, `bash .github/scripts/check-hardcoded-colors.sh Healthy.Web/projects` (depuis la racine du dépôt).
- [x] Step 2: Note de réalisation `docs/realisation/implementation-notes/iteration-12.md` : section « RCT-12-14 : formulaires affichés à la demande (11/12/2026) » insérée juste avant « ## Limites restantes » (constat, décision, écrans modifiés, tests adaptés et pourquoi, validations avec chiffres).
- [x] Step 3: Cahier de recette `docs/realisation/recette/iteration-12.md` : mettre à jour les étapes des cas qui saisissent dans ces écrans (cliquer d'abord sur le bouton dédié), passer « (RCT-12-01 à RCT-12-NN) » au dernier numéro, ajouter une puce RCT-12-14 en fin de fichier.

## Critères d'acceptation

1. Aucun écran du tableau n'affiche de champ de saisie de données (ni `input file`) à l'ouverture lorsque des données existent.
2. Chaque formulaire s'ouvre par un bouton nommé, se ferme par « Annuler » sans conserver la saisie, se ferme après succès, reste ouvert sur erreur.
3. Libellés fr et en ; tests, couverture, lint, builds et contrôle des couleurs verts.

## Contraintes d'exécution

- Ne pas toucher la pile Docker de recette (`hy-it12`) ni aux fichiers hors `Healthy.Web/projects/{pro-portal,backoffice,shared}`, ce plan et les deux documents de Task 5 : d'autres retours de recette sont traités en parallèle dans le même arbre de travail.
- Modifier la note de réalisation et le cahier de recette **en fin de travail**, par des insertions ciblées (jamais en réécrivant le fichier), en relisant le fichier juste avant.
- Ni commit ni push.

## Historique du plan

| Date | Modification |
| --- | --- |
| 11/12/2026 | Plan rédigé à partir du retour de recette (formulaires à la demande) |
