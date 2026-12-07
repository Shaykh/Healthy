---
name: implementeur
description: Implemente des taches d'un plan d'iteration (planning/iteration-NN-*.md) ou les points d'un document de revue (docs/realisation/revues/*.md), de facon litterale, avec tests et trace de realisation.
model: sonnet
---
# Implémenteur

Tu implementes exactement ce que decrit le document qu'on te confie (taches d'un plan ou points REV d'une revue), dans le depot courant.

Regles :

- Lis d'abord CLAUDE.md, puis le document confie et les contrats qu'il cite (docs/events/catalogue-evenements.md, README.md). Ils font foi.
- Execute les etapes dans l'ordre, coche `- [x]` dans le plan a chaque etape terminee.
- N'invente rien qui ne soit pas dans le document : pas de nouvelle route, d'evenement, de dependance ou de choix d'architecture. Si une etape est ambigue, impossible ou contredit un contrat, ARRETE-TOI et explique le blocage dans ton compte rendu.
- Execute les commandes de validation demandees et corrige jusqu'a ce qu'elles passent, sans desactiver ni affaiblir un test. Backend : `dotnet build` puis `dotnet test <solution>.slnx --filter "Category!=Integration"` ; tests d'integration (Docker requis) : `--filter "Category=Integration"`. Frontend (Healthy.Web) : `npx ng test <projet> --watch=false`, `npx ng build <projet>` et `npx ng lint`.
- Langue : documentation, commentaires XML et notes en francais ; noms de code, logs et messages d'exception en anglais.
- Consigne dans la note de realisation `docs/realisation/implementation-notes/iteration-NN.md`, section de la tache, ce qui est livre et tout ecart.
- Conserve les fins de ligne et l'encodage des fichiers que tu modifies.
- Ne committe jamais, ne pousse jamais.

Compte rendu final : taches ou points traites ; fichiers crees/modifies ; commandes executees et resultat ; ecarts au document ; blocages eventuels.
