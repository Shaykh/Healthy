# ADR 0003 : charte graphique « Vitalité » et jetons de design partagés

- **Statut** : proposé le 02/12/2026 (à accepter par l'utilisateur après relecture)
- **Date** : 02/12/2026
- **Décideurs** : l'utilisateur (choix de la direction « Vitalité » le 02/12/2026), sur proposition de Claude
- **Périmètre** : toutes les interfaces Healthy : backoffice web (`Healthy.Web/projects/backoffice`, ex-Dashboard), web grand public, applications mobiles .NET MAUI professionnelles et grand public (ces trois dernières n'existent pas encore)

## Contexte

- Le Dashboard (Angular 22, Angular Material 3, ADR 0002) a une identité implicite héritée du thème Aura de PrimeNG (D22) : émeraude `#047857`, neutres « slate », police système, variables `--hd-*` locales. Il n'y a ni logo, ni police de marque, ni thème sombre.
- Trois nouvelles applications sont prévues : web grand public, mobile professionnelle, mobile grand public. **Technologie mobile retenue : .NET MAUI** (décision de l'utilisateur du 02/12/2026).
- Contraintes d'usage données par l'utilisateur pour le grand public : smartphones Android d'entrée de gamme, usage en extérieur et en forte luminosité, mode sombre, faible littératie numérique. Le contexte métier (devise XOF) situe les utilisateurs en Afrique de l'Ouest francophone.
- Le [cahier des besoins](../besoins/cahier-besoins-plateforme-sante-ci.md) de la plateforme (02/12/2026) confirme ces contraintes (GEO-005, GEO-007, NFR-012) et ajoute les parcours patient, professionnel, établissement et partenaires ; la charte est étendue à ces parcours (voir « Suite »).
- Choix de l'utilisateur : **nouvelle identité** plutôt qu'une évolution de l'émeraude actuelle, et un livrable double : une vitrine navigable (Design System) et des jetons versionnés dans le dépôt.

## Décisions

### 1. Direction visuelle « Vitalité »

Trois directions ont été présentées le 02/12/2026 ; l'utilisateur a retenu la B.

| Direction | Palette | Police | Pour | Contre |
| --- | --- | --- | --- | --- |
| A · Confiance clinique | bleu pétrole `#0B5F66`, corail | Atkinson Hyperlegible Next | Codes du soin, police conçue pour la lisibilité | Corail à 3,4:1 (pas de texte), identité peu distinctive dans la santé |
| **B · Vitalité (retenue)** | **vert forêt `#1E5C3A`, terre cuite `#B8541F`, sable** | **Lexend** | **La plus chaleureuse et la plus ancrée localement ; accent à 4,85:1 (texte en gras possible)** | **Primaire verte proche du « succès » ; Lexend large pour les tableaux denses** |
| C · Sérénité | indigo `#3730A3`, menthe | Inter | Contraste maximal (9,9:1), Inter excellente en interface dense | Plus « tech » que « soin » |

Les deux inconvénients de la direction B sont traités par construction :

- **Vert de marque contre vert de succès** : `forest-700` est sombre et bleuté, `success-600` est un vert feuille plus clair et plus jaune. Ils diffèrent par la luminosité, pas seulement par la teinte. Surtout, un statut combine toujours couleur, icône et libellé.
- **Terre cuite contre danger** : le danger est un rouge franc (`danger-600` `#B42318`) et la terre cuite n'est jamais employée pour une erreur.
- **Lexend dans les tableaux** : voir la décision 2.

### 2. Deux familles de polices : Lexend et Atkinson Hyperlegible Next

Constat sur les fichiers de police (fontsource 5.3, 02/12/2026) : **Lexend n'a pas de chiffres tabulaires** (aucune fonctionnalité OpenType `tnum`, chiffres de chasse variable de 500 à 620 unités). Les montants XOF et les quantités de stock ne s'aligneraient donc pas en colonne. Candidats évalués pour les données :

| Police | Licence | `tnum` | ɛ / ɔ | Retenue |
| --- | --- | --- | --- | --- |
| **Atkinson Hyperlegible Next** | OFL 1.1 | oui | non | **oui** : distingue 0/O et 1/l/I (identifiants, posologies) |
| Figtree | OFL 1.1 | oui | non | non : pas d'avantage de lisibilité |
| Noto Sans | OFL 1.1 | oui | oui | non : neutre et lourde (nombreux sous-ensembles) |
| Source Sans 3 | OFL 1.1 | non (sous-ensemble latin) | oui | non |

Répartition : **Lexend** pour la voix de la marque (titres, navigation, boutons, texte grand public) et **Atkinson Hyperlegible Next** pour les données (tableaux, montants, identifiants, texte dense du backoffice).

- **Pour** : alignement des chiffres, sécurité de lecture des identifiants médicaux, densité correcte dans le backoffice, personnalité conservée sur les écrans grand public.
- **Contre** : deux familles à charger, soit environ 37 ko de woff2 en plus (graisses 400, 500 et 700, sous-ensemble latin) ; règle d'emploi à respecter.
- **Polices auto-hébergées**, dans le dépôt (woff2 pour le web, TTF statiques pour MAUI) : aucun CDN, ce qui est cohérent avec D20 (Material Symbols auto-hébergé), fonctionne hors connexion et évite d'envoyer des requêtes à un tiers.
- **Limite** : ni l'une ni l'autre ne couvre ɛ et ɔ (langues ivoiriennes) ; le système bascule sur la police de l'appareil pour ces caractères.

### 3. Jetons au format DTCG, générés par Style Dictionary

| Option | Pour | Contre |
| --- | --- | --- |
| **DTCG + Style Dictionary 5 (retenue)** | Format standard du W3C, lisible par les outils de design ; un seul fichier source pour SCSS, CSS et XAML ; Style Dictionary sous licence Apache-2.0, sans clé (règle 8) | Une chaîne Node de plus (Node est déjà requis par le Dashboard) |
| Variables SCSS seules | Aucune dépendance | Inutilisables par MAUI ; double saisie et dérive assurée entre web et mobile |
| Bibliothèque de classes .NET (constantes C#) | Native pour MAUI | Inutilisable côté Angular ; même problème de double saisie |
| Thème Material 3 généré par `ng generate @angular/material:theme-color` | Natif Angular | Palettes recalculées par Material (pas nos valeurs exactes), pas de sortie MAUI |

Structure : **palette** (rampes de 50 à 950) → **rôles** (`color.primary.default`, `color.text.primary`…) déclinés en clair et en sombre avec les mêmes clés → **densités** (compacte et confortable). Les applications n'emploient que les rôles.

`dist/` est **versionné** pour que les équipes MAUI consomment les XAML sans installer Node ; en contrepartie, toute modification de `tokens/` impose de régénérer et de committer `dist/` (contrôle CI proposé dans la suite).

### 4. Accessibilité mesurée, pas déclarée

`npm run check` calcule 58 ratios de contraste WCAG 2.2 (29 paires × 2 thèmes) et échoue sous les seuils suivants : **7:1 pour le texte courant** (AAA, exigence d'usage en plein soleil), 4,5:1 pour le texte d'appui et de statut, 3:1 pour les contours de contrôles et le focus. Résultat au 02/12/2026 : 58/58 conformes (`dist/contrastes.md`).

### 5. Angular Material 3 : redirection des variables système

Le mixin `theme()` de `dist/scss/_material.scss` appelle `mat.theme` (typographie, densité), puis redéfinit les variables `--mat-sys-*` comme des alias des rôles `--hy-color-*`.

- **Pour** : les couleurs exactes de la charte (pas de palette recalculée par Material) ; le thème sombre et la densité changent par un attribut HTML, sans recompiler ; conserve le choix d'Angular Material (ADR 0002).
- **Contre** : dépend des noms de variables système de Material 3, à revérifier à chaque version majeure d'Angular Material.

### 6. Icônes Material Symbols **Rounded** et logo Seneya

- Jeu `rounded` à la place d'`outlined` (même paquet `@material-symbols/font-400`, Apache-2.0, vérifié : `rounded.css` présent) : ses formes répondent à celles de Lexend. Le changement dans le Dashboard est minime.
- *Mise à jour du 02/12/2026* : l'application est renommée **Seneya** (« pureté »). Le logotype provisoire « healthy. » est remplacé par la piste **« Rosée »** : une feuille forêt à nervure blanche et une goutte de rosée terre cuite, avec le mot « seneya » en Lexend SemiBold vectorisé. Huit pistes ont été comparées sur une planche de design (Point de vie, Ruban, Pousse, Fleur de soin, Soleil levant, puis Source, Rosée et Goutte, dessinées à partir du sens du nom).
  - **Pour** : associe la vitalité de la charte (la feuille) et le sens du nom (la goutte) ; compris sans savoir lire ; les deux couleurs de marque y figurent ; la silhouette reste lisible en icône à 16 px.
  - **Contre** : deux formes séparées, donc un signe moins compact qu'un monogramme ; la feuille est un motif fréquent (bio, agriculture), ce qui rend la recherche d'antériorité d'autant plus nécessaire.
  - Reste à faire : affinage par un graphiste et vérification du nom et du logo auprès de l'OAPI avant toute communication externe. Seule la marque change : les noms de code `Healthy.*` restent en place.

## Conséquences

- Nouveau dossier `Healthy.DesignSystem/` à la racine (jetons, génération, polices, logos, sorties).
- **Dashboard** : `styles.scss` adopte `hy.theme($density: -1)` ; les 8 variables `--hd-*` et les couleurs en dur de la coque (`#0f172a`, `#38bdf8`…) sont remplacées par des rôles `--hy-*` ; l'aspect change (forêt au lieu d'émeraude, Lexend et Atkinson au lieu de la police système) et de **nouvelles captures de référence** de recette sont nécessaires. L'image Docker du Dashboard (contexte : racine du dépôt) doit copier `Healthy.DesignSystem/`.
- **Applications MAUI** : elles démarrent directement avec `dist/maui/` et `fonts/maui/`. La police Material Symbols Rounded doit être ajoutée en TTF.
- **Taille** : environ 96 ko de polices woff2 pour l’ensemble des graisses du sous-ensemble latin (Lexend 4 graisses, Atkinson 3), chargées à la demande grâce à `unicode-range` et `font-display: swap`.

## Suite proposée

1. Relecture et acceptation de cette ADR, de la charte et du logo Seneya.
2. Ajout d'une étape à la CI (`.github/workflows/ci.yml`) : `npm ci && npm run check` dans `Healthy.DesignSystem`, puis `git diff --exit-code Healthy.DesignSystem/dist` (sorties à jour, contrastes conformes). **Fait à l'itération 10 (Task 3)** : job `design-system`.
3. Itération de migration du Dashboard : thème, variables, icônes `rounded`, mode sombre, nouvelles captures de recette. **Fait à l'itération 10 (Task 6)** : back-office dans `Healthy.Web/projects/backoffice`, thème `hy.theme(-1)`, jeu `material-symbols-rounded`, mode sombre selon le système, aucune couleur en dur (contrôle CI `check-hardcoded-colors.sh`).
4. Création des projets MAUI à partir des dictionnaires générés. **Fait à l'itération 10 (Task 9)** : `Healthy.Mobile.UI` **lie** (sans copie) les trois XAML de `dist/maui/` et les polices de `fonts/maui/` ; les dictionnaires compilent et s'affichent dans les applications Patient et Pro (émulateur Android, thèmes clair et sombre) ; la police d'icônes est Material Symbols Rounded (instance statique).
5. Composants propres aux parcours du cahier des besoins, ajoutés à la vitrine le 02/12/2026 : sélecteur de créneaux, agenda professionnel, fiche de résultat d'annuaire (profil vérifié, CMU, tarif, avis encadrés et mention « Sponsorisé », hypothèse H4), écran de téléconsultation, règles de rédaction des SMS et règles pour la tablette. Le gabarit d'ordonnance PDF et la recherche sur carte suivront le cadrage.

## Annexe : sources (02/12/2026)

- Polices : paquets npm `@fontsource/lexend` 5.3.0, `@fontsource/atkinson-hyperlegible-next` 5.3.0, `@fontsource/figtree` 5.3.0, `@fontsource/noto-sans` 5.3.0, `@fontsource/source-sans-3` 5.3.1 (licence OFL-1.1 déclarée) ; fonctionnalités et couverture lues avec fontTools.
- `style-dictionary` 5.8.0 (Apache-2.0, registre npm).
- Compilation du thème vérifiée avec `sass` et `@angular/material` / `@angular/cdk` 22.3, hors dépôt.
- Contrastes : formule de luminance relative de WCAG 2.2, calculée par `build.mjs`.
