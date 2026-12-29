# Maquettes retenues

## Agenda professionnel : fil de la journée

Maquette : [agenda-fil-du-jour.html](agenda-fil-du-jour.html) (à ouvrir dans un navigateur ; statique, données fictives, réalisée avec l'assistance d'une IA). Choisie par l'utilisateur le 29/12/2026 parmi quatre propositions (grille horaire, fil de la journée, praticiens côte à côte, rubans de la semaine), à la suite d'ANO-17-005. À réaliser à l'**itération 18**, au portail pro **et** dans Seneya Pro.

**Décisions**

1. Une ligne par rendez-vous, groupée sous sa plage de disponibilité, qui devient un en-tête (nombre de rendez-vous, temps libre).
2. **Lignes alternées** pour suivre une ligne d'un bout à l'autre ; la couleur de fond ne porte aucune information, le statut garde couleur, icône et mot.
3. **Une période libre continue forme un seul bloc** : rendez-vous de 8 h à 8 h 30 puis rien avant 10 h 30, un bloc « 08:30–10:30 Libre 2 h ».
4. Annulés repliés en fin de plage, blocages distincts, repère « Maintenant », détail à côté de la liste (en volet sur petit écran).

**Contraintes connues**

- Aucun changement de contrat : le temps libre se calcule dans l'écran (plages, moins rendez-vous non annulés, moins blocages). Le mot est « Libre », jamais « réservable » : seul `GET /slots` fait foi.
- Un rendez-vous peut se trouver hors de toute plage (plage modifiée après la réservation) : prévoir un groupe « Hors plage ».
- `GetAgendaQueryHandler` applique `siteId` aux plages, pas aux rendez-vous : à corriger en même temps, par un test rouge d'abord.

**À trancher au plan de l'itération 18**

- Vue Semaine : la remplacer par la bande des sept jours avec leur nombre de rendez-vous, ou la garder à part.
- Plusieurs praticiens : une section par praticien.
- Durée minimale d'un bloc libre affiché (proposition : la durée de l'acte le plus court du praticien).
- À vérifier : clavier, lecteur d'écran, thème sombre, libellés anglais, essai avec un praticien et un secrétariat.
