# ADR 0001 : `Healthy.Shared` reste en `ProjectReference`

- **Statut** : accepté (itération 06, décision D5 ; évaluation du point 6.5 du plan de travail)
- **Date** : 26/11/2026
- **Décideurs** : équipe Healthy (utilisateur et orchestrateur de l'itération 06)

## Contexte

`Healthy.Shared` regroupe le code commun des sept services (CQRS à décorateurs, outbox, messagerie RabbitMQ, authentification, health checks, tests partagés). Chaque service le référence aujourd'hui par `ProjectReference`, ce qui a trois conséquences :

- une modification de Shared recompile et retraite les sept services dans la même solution de dépôt ;
- les composants ne sont pas déployables indépendamment au sens strict : une évolution incompatible de Shared se corrige en une seule fois dans tout le dépôt ;
- la version publiée du dépôt est unique (D13) : un tag `vX.Y.Z` produit les neuf images à la même version.

Le plan de travail (point 6.5) demandait d'évaluer la publication de Shared en packages NuGet versionnés. Aucun déploiement vers un environnement n'est défini à ce jour : la chaîne s'arrête au registre d'images (décision du 19/11/2026).

## Options

| Option | Avantages | Inconvénients |
| --- | --- | --- |
| **A. `ProjectReference` (retenue)** | Aucun feed à héberger ni à authentifier ; refactorisation atomique ; débogage direct dans Shared ; CI et Dockerfiles simples (contexte de build = racine du dépôt) | Pas de versionnage de Shared ; les services ne peuvent pas évoluer à des versions différentes de Shared ; tout changement de Shared déclenche la reconstruction de tous les services |
| B. NuGet interne (GitHub Packages ou autre feed privé) | Versionnage et publication indépendants ; services découplés | Feed à créer, authentifier (jeton de lecture dans la CI et les Dockerfiles) et sécuriser ; politique de version (SemVer de chaque package) ; cycle de publication avant chaque usage ; refactorisations en deux temps ; coût sans bénéfice tant qu'aucun service n'est déployé séparément |
| C. Sous-module Git ou dépôt séparé pour Shared | Versionnage par commit de Shared | Complexité de checkout (CI, Dockerfiles, poste de développement) ; fusions de pointeurs de sous-module ; aucun gain par rapport à l'option B |

## Décision

Conserver l'option A. `Healthy.Shared` reste référencé par `ProjectReference` ; aucun package NuGet n'est publié. Le versionnage du dépôt est unique (un tag SemVer pour les neuf images et la GitHub Release).

## Conséquences

- Les Dockerfiles des services utilisent la racine du dépôt comme contexte de build et copient `Healthy.Shared/src`.
- Le seuil de couverture de Shared est suivi à part (`.github/coverage-thresholds.json`) ; un changement de Shared exécute les tests des neuf solutions (job `backend` en matrice).
- Une évolution incompatible de Shared doit adapter les sept services dans la même pull request.

## Conditions de révision

Réexaminer cette décision avant la mise en production, ou dès que l'un des cas suivants se présente :

- une cible de déploiement est définie et exige de déployer ou de faire évoluer un service indépendamment des autres ;
- plusieurs équipes ou plusieurs dépôts consomment Shared ;
- la durée de la CI due à la reconstruction complète après chaque modification de Shared devient pénalisante (cible de l'itération 06 : moins de 20 minutes pour une PR) ;
- un service doit rester volontairement sur une ancienne version de Shared.

Dans ce cas, l'option B est la cible naturelle : publier d'abord les projets de Shared les plus stables (`Healthy.Shared.Domain`, `Healthy.Shared.Application`) sur un feed privé, avec SemVer propre à Shared.
