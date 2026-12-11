# Iteration 12 - RCT-12-17 et RCT-12-18 : « Mon profil » pour les rôles non soignants, noms repris de l'inscription

**Goal:** (RCT-12-17) Un compte qui n'a que des rôles non soignants (secrétaire, accueil, facturation) n'est plus invité à choisir une profession ni à faire vérifier un profil : « Mon profil » et la tuile de l'accueil l'expliquent. (RCT-12-18) Le prénom et le nom saisis à l'inscription Keycloak pré-remplissent « Mon profil » : le professionnel ne les ressaisit pas.
**Origine:** retours de recette du 11/12/2026 (« il existe un rôle Secrétaire mais on ne peut pas choisir cette profession » ; « le professionnel saisit nom et prénom à l'inscription et doit les ressaisir dans Mon profil »). Décision de l'utilisateur : garder la liste des professions (rôle d'établissement, pas profession de santé : US-010, RG-010, RG-011), expliquer dans le portail.
**Prérequis:** RCT-12-16 ([plan](iteration-12-rct-12-16-presentation-des-ecrans.md)) terminé et commité : « Mon profil » et l'accueil y sont remis en forme ; ce plan s'applique sur cette version.
**Déjà fait (11/12/2026) :** `AuthService.givenName()` et `AuthService.familyName()` (`shared/auth/auth.service.ts`, claims `given_name` et `family_name` de la portée `profile`, rognés, `null` si vides) et leur test ; à réutiliser, sans les modifier.
**Architecture:** front seul (`Healthy.Web/projects/pro-portal`) ; aucun changement de contrat ni de service (le profil minimal créé par Staff à l'acceptation d'une invitation garde des noms vides ; le portail les pré-remplit).

## Règles

1. **Rôles non soignants** : `secretary`, `reception`, `establishment_billing`. Un compte est « non soignant seulement » quand Keycloak est actif, qu'il a au moins une appartenance (claim `establishments`) et qu'aucune de ses appartenances ne porte `practitioner`, `replacement` ou `establishment_admin`.
2. **Message** (fr) : « La vérification concerne les professionnels de santé qui reçoivent des patients. Si vous êtes secrétaire, à l'accueil ou à la facturation d'un établissement, vous n'avez rien à remplir ici. » ; (en) « Verification is for healthcare professionals who see patients. If you work as a secretary, at reception or in billing for an establishment, there is nothing to fill in here. »
3. **Pré-remplissage** : à l'ouverture du formulaire du profil, un prénom ou un nom vide est rempli avec `givenName()` / `familyName()` ; une valeur déjà enregistrée n'est jamais écrasée ; « Annuler » rétablit les valeurs enregistrées (vides comprises) ; rien n'est enregistré sans action de l'utilisateur.

## Tâches

### Task 1: RCT-12-17, « Mon profil » et accueil pour les rôles non soignants

- [x] Step 1: Tests rouges : (a) « Mon profil », tout compte : encadré d'information (règle 2) en tête de page, comme `NoticeComponent` `info` de RCT-12-16 ; (b) compte non soignant seulement sans profil : encadré seul, sans « Créer mon profil » ni justificatifs ; (c) compte non soignant seulement avec un profil déjà enregistré (ou minimal) : encadré, et le profil reste consultable et modifiable (pas de perte d'accès) ; (d) praticien, administrateur, compte sans appartenance, Keycloak désactivé : comportement actuel ; (e) accueil : la tuile « Mon profil » d'un compte non soignant seulement affiche le message court « Aucune vérification nécessaire pour votre rôle » au lieu de l'invitation à créer le profil.
- [x] Step 2: Implémenter (fonction `isNonClinicalOnly(memberships)` dans `pro-portal/src/app/core/`, testée seule) ; libellés fr et en.

### Task 2: RCT-12-18, noms repris de l'inscription

- [x] Step 1: Tests rouges dans `profile.component.spec.ts` : (a) sans profil, ouverture de « Créer mon profil » : prénom et nom pré-remplis depuis le jeton ; (b) profil minimal aux noms vides (acceptation d'invitation) : pré-remplis à l'ouverture de « Modifier mon profil » ; (c) profil aux noms enregistrés : jamais écrasés ; (d) jeton sans noms : champs vides comme aujourd'hui ; (e) « Annuler » puis réouverture : pré-remplissage refait, rien n'est envoyé au serveur sans enregistrement.
- [x] Step 2: Implémenter.

### Task 3: Vérifications et trace

- [x] Step 1: `npx ng test pro-portal --watch=false --coverage` (branches 100 %), `npx ng test shared --watch=false --coverage` (≥ 94 %), `npx ng lint`, `npx ng build pro-portal`, `bash .github/scripts/check-hardcoded-colors.sh Healthy.Web/projects`.
- [x] Step 2: Note de réalisation `docs/realisation/implementation-notes/iteration-12.md` : sections « RCT-12-17 » et « RCT-12-18 » juste avant « ## Limites restantes » (la section RCT-12-18 mentionne la partie `AuthService` faite le 11/12/2026, test `Given_NameClaims_When_SyncProfile_…`).
- [x] Step 3: Cahier de recette `docs/realisation/recette/iteration-12.md` : plage « (RCT-12-01 à RCT-12-NN) » au dernier numéro ; puces RCT-12-17 et RCT-12-18 en fin de fichier.

## Contraintes d'exécution

- Ne toucher que `Healthy.Web/projects/pro-portal`, ce plan et les deux documents de la Task 3 ; ne pas modifier `shared/auth` (déjà fait) ; ne pas toucher la pile Docker.
- Modifier la note et le cahier **en fin de travail**, par insertions ciblées, en relisant le fichier juste avant.
- Ni commit ni push.

## Historique du plan

| Date | Modification |
| --- | --- |
| 11/12/2026 | Plan rédigé à partir de deux retours de recette ; partie `AuthService` de RCT-12-18 réalisée ; exécution après RCT-12-16 (décision de l'utilisateur pour RCT-12-17) |
