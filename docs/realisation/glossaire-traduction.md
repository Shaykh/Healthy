# Glossaire de traduction (itération 08, D1)

> **Statut : validé par l'utilisateur le 30/11/2026**, propositions du § 6 retenues telles quelles. Ce glossaire fait foi pour toute traduction de l'itération 08 (Markdown et `///`).

Il fixe le vocabulaire et le style communs aux documents Markdown et aux commentaires de documentation XML (`///`). Il est établi à partir du vocabulaire réel du dépôt (commentaires `///`, README) et des documents déjà en français (`docs/SECURITE.md`, `docs/CHAINE_CI_CD.md`, `docs/events/catalogue-evenements.md`, `docs/RUNBOOKS.md`, ADR, notes de réalisation). Plan : [iteration-08-documentation-et-commentaires-fr.md](../../planning/iteration-08-documentation-et-commentaires-fr.md).

## 1. Ce qui n'est jamais traduit (D3, D8)

| Élément | Règle |
| --- | --- |
| Code, identifiants, noms de types et de membres | Inchangés, y compris dans la prose (`IOutboxWriter`, `ProcessedAtUtc`) ; mis en forme avec des accents graves en Markdown, `<c>` ou `<see cref>` en XML |
| Clés de configuration, variables d'environnement, routes, commandes, noms de files, d'exchanges et d'événements | Inchangés (`Authentication:Audience`, `/api/v1/patients`, `healthy.exchange`, `patient.created`) |
| Balises XML et références | Conservées telles quelles : `<see cref>`, `<paramref>`, `<typeparam>`, `<typeparamref>`, `<inheritdoc/>`, `<c>`, `<code>`, `<para>`, `<list>`, `<b>` |
| Messages de log et d'exception, messages d'erreur et de validation renvoyés par les API (D8) | Restent en anglais ; s'ils sont cités dans un texte français, ils sont entre guillemets français (« … ») ou en code |
| Noms propres et produits | Inchangés : RabbitMQ, PostgreSQL, Keycloak, Redis, YARP, Angular, Docker, GitHub, GHCR, Trivy, Semgrep, Testcontainers, xUnit, Shouldly, Moq, FluentValidation, Swagger, Dashboard |
| Identifiants de suivi | `AN-`, `REV-`, `CT-`, `POL-`, `D<n>` inchangés |

## 2. Termes conservés en anglais

Ils sont employés tels quels dans l'équipe, dans les noms de types du code ou dans les documents déjà en français ; les traduire créerait un décalage avec le code (recherche, lecture) sans gain de clarté. Genre en français entre parenthèses quand il compte pour l'accord.

| Terme | Justification |
| --- | --- |
| outbox (f.) | Patron nommé (`IOutboxWriter`, table `OutboxMessages`) ; « boîte d'envoi » est ambigu |
| inbox | Idem côté consommateur, s'il apparaît |
| DLQ, dead-letter | Sigle et notion RabbitMQ ; première occurrence d'un document : « file de messages en échec (dead-letter queue, DLQ) » |
| exchange (m.) | Objet RabbitMQ (« échange » prête à confusion) |
| routing key (f.) | Notion RabbitMQ, apparaît dans le catalogue des événements |
| binding | Objet RabbitMQ, lorsqu'il désigne la liaison exchange-file (tranché, § 6) |
| handler (m.) | Nom des types (`ICommandHandler`, `*Handler`) ; voir aussi § 6 pour « gestionnaire » |
| pipeline (m.) | Pipeline à décorateurs (Logging → Validation → Retry) |
| payload (m.) | Contenu d'un message ; les mots « corps » ou « contenu » restent possibles hors contexte messagerie |
| claim (m.) | Terme du jeton JWT (`docs/SECURITE.md`) ; voir § 6 pour le sens « idempotence » |
| circuit breaker (m.) | Patron nommé |
| health check (m.) | Terme du framework (`/health`, `IHealthCheck`) |
| rate limiting (m.) | Patron nommé |
| gateway (f.) | Employé en minuscules pour la notion ; **Gateway** (majuscule) quand il s'agit du service `Healthy.Gateway` |
| middleware (m.) | Terme du framework ASP.NET Core |
| endpoint (m.) | Terme du framework ; « point de terminaison » toléré pour une première occurrence |
| realm (m.) | Terme Keycloak (`docs/SECURITE.md`) |
| retry (m.) | Pour la file (`.retry`), le décorateur et le nom de configuration (`RetryDelays`) ; la notion générale reste « nouvelle tentative » (§ 3) |
| checks (m.), job (m.), workflow (m.), pull request / PR (f.), merge, commit, tag | Vocabulaire GitHub et Git, déjà employé dans `docs/CHAINE_CI_CD.md` |
| mock, fake, stub, spy | Vocabulaire de test (Moq) quand on désigne l'objet lui-même (voir « doublure » au § 3) |
| seed | Uniquement dans un nom de code ; en prose : « données d'amorçage » (§ 3) |
| DTO, API, JWT, CQRS, CRUD, SLA, TTL, HTTP, JSON, SQL, CI/CD, SBOM, SLSA | Sigles usuels, non développés sauf à la première occurrence d'un document |
| Domain Events, Value Object, Aggregate Root | Noms de patrons DDD **uniquement** comme intitulés de types ; en prose : « événement de domaine », « objet-valeur », « racine d'agrégat » (§ 3) |

Le catalogue des événements (`docs/events/catalogue-evenements.md`), document de référence antérieur à l'itération 08, conserve « clé de routage » : ce synonyme est toléré dans le catalogue, qui n'est pas modifié ; partout ailleurs (README, runbooks, `///`), on écrit « routing key ».

## 3. Termes traduits

| Anglais | Français retenu | Remarque |
| --- | --- | --- |
| queue | file (d'attente) | « file de retry », « file DLQ » ; ne pas confondre avec « file » (fichier, au sens ancien) |
| broker | courtier de messages | tranché (§ 6) : on peut écrire « RabbitMQ » quand il n'y a pas d'ambiguïté |
| publish / publisher | publier / producteur | côté consommation : « consommateur » ; `IMessagePublisher` reste en code (§ 6) |
| consumer | consommateur | |
| message | message | |
| retry (notion) | nouvelle tentative | « délais de nouvelle tentative » pour `RetryDelays` en prose |
| backoff | temporisation croissante | première occurrence : « temporisation croissante (backoff) » |
| lease | bail | « bail de l'outbox » (déjà employé dans `docs/RUNBOOKS.md`) |
| idempotent / idempotency | idempotent / idempotence | |
| processed message store | magasin des messages traités | tranché (§ 6) |
| token (JWT) | jeton | « jeton d'accès » |
| authentication / authorization | authentification / autorisation | |
| policy (autorisation) | politique d'autorisation (`POL-00x`) | on garde `policy` dans « `Authorize(Policy = …)` » |
| role | rôle | |
| soft delete | suppression logique | déjà employé dans les notes (AN-01) |
| seed data | données d'amorçage | |
| domain event | événement de domaine | |
| integration event | événement d'intégration | |
| value object | objet-valeur | |
| aggregate (root) | agrégat (racine d'agrégat) | |
| entity | entité | |
| repository | repository | tranché (§ 6) : « dépôt » est réservé à Git |
| unit of work | unité de travail | |
| command / query | commande / requête | |
| decorator | décorateur | |
| validator / validation | validateur / validation | |
| dispatcher | répartiteur | |
| request / response | requête / réponse | |
| container | conteneur | Docker |
| image | image | |
| build | build (m.) ou « compilation » | « build » pour la CI et Docker, « compilation » pour `dotnet build` en prose |
| deploy / deployment | déployer / déploiement | |
| fixture | fixture (f.) | terme xUnit, conservé ; en prose : « jeu d'essai » pour des données |
| test double | doublure (de test) | le terme est déjà employé dans les notes (« doublures en faux objets ») |
| coverage | couverture | |
| threshold | seuil | |
| ratchet | cliquet | déjà employé (« règle du cliquet ») |
| timeout | délai d'attente | « timeout » toléré dans un nom de code |
| default | par défaut / valeur par défaut | |
| optional | facultatif | |
| required | obligatoire, requis | |
| pagination / paged | pagination / paginé | |
| soft limit / hard limit | limite souple / limite stricte | |
| start-up | démarrage | « démarrage de l'application » |

## 4. Règles de style

### Général

- **Registre** : impersonnel pour les commentaires XML et la documentation technique (« Le service publie… », « Il faut… ») ; vouvoiement dans les procédures pas à pas destinées à un opérateur (« Lancez… », « Vérifiez… »), comme dans `docs/RUNBOOKS.md` ; jamais de tutoiement.
- **Ponctuation française** : espace avant `:`, `;`, `?`, `!` et à l'intérieur des guillemets français « … » ; espace simple (pas d'espace insécable : aucun document ni fichier source du dépôt n'en contient aujourd'hui, voir § 6, point 10) ; points de suspension `…` ou `...` sans espace avant.
- **Guillemets** : « … » pour les citations et les messages ; `"…"` seulement dans le code ou les attributs XML.
- **Majuscules** : seulement en début de phrase et pour les noms propres ; les intitulés de sections prennent une majuscule initiale seule (« Jobs et checks », pas « Jobs Et Checks ») ; les noms de services en code (`Healthy.Billing`) gardent leur casse, « le service Billing » aussi.
- **Listes** : une phrase par puce, point final seulement si la puce est une phrase complète ; chaque puce de la même liste suit la même forme.
- **Nombres, dates** : `30/11/2026` (jour/mois/année) ; séparateur de milliers : espace simple (« 3 803 ») ; décimale : virgule en prose (« 7,5 j/h »), point dans le code et les valeurs de configuration.
- **Anglicismes** : privilégier le français quand un terme courant existe (« consigner », « renvoyer », « acquitter » plutôt que « logger », « retourner », « acker ») ; « logguer » et « logger » acceptés en prose pour le verbe d'écriture des logs, comme dans les notes existantes.
- **Fidélité** : une traduction ne change ni le sens ni la portée ; une affirmation que le code contredit est corrigée (D4), pas traduite telle quelle. Les `///` anglais imprécis sont reformulés (D6), avec le même niveau de détail.

### Commentaires XML (`///`)

| Balise | Forme attendue | Exemple |
| --- | --- | --- |
| `<summary>` d'un type | Groupe nominal ou phrase décrivant le rôle, sans « Cette classe… » | « Gestionnaire de la commande de création d'un patient. » |
| `<summary>` d'une méthode | Verbe à la 3e personne du singulier : « Crée… », « Retourne… », « Obtient… », « Ajoute… », « Met à jour… », « Supprime… », « Vérifie… », « Calcule… », « Publie… », « Enregistre… », « Détermine si… » | « Crée une facture au statut brouillon. » |
| `<summary>` d'une propriété | « Obtient… » (lecture seule), « Obtient ou définit… » (lecture-écriture) ; pour un booléen : « Indique si… » | « Obtient l'identifiant du patient. » |
| `<summary>` d'un événement, d'une constante | « Nom de… », « Valeur de… », ou groupe nominal | « Nom de l'exchange des événements d'intégration. » |
| `<summary>` d'un test | Le nom `Given_When_Then` porte déjà le scénario ; le résumé explique le **pourquoi** ou le contrat vérifié, pas une paraphrase du nom | « Vérifie qu'une audience absente empêche le démarrage (AN-07-09). » |
| `<remarks>` | Phrases complètes, raisons et contraintes ; `<para>` pour séparer | |
| `<param name="x">` | Groupe nominal sans verbe, minuscule initiale non exigée, point final | « Identifiant du patient. » |
| `<typeparam name="T">` | Groupe nominal | « Type du résultat de la commande. » |
| `<returns>` | Groupe nominal ou « `true` si… ; sinon `false`. » ; pour `Result` : « Un succès, ou une erreur `NotFound` si… » | « Le patient, ou une erreur `NotFound` s'il n'existe pas. » |
| `<exception cref="X">` | « Levée lorsque… » ou « Si… » | « Levée lorsque `name` est `null`. » |
| `<value>` | Groupe nominal | |
| `<inheritdoc/>` | Conservé ; jamais traduit ni supprimé | |
| `<see langword="null"/>` | Conservé (`null`, `true`, `false`, `async` sont des mots-clés) | |

Règles complémentaires :

- une référence à un type ou membre passe par `<see cref>` ou `<c>` (jamais en texte brut anglais) ;
- les identifiants de suivi (`REV-02-001`, `AN-05`) restent dans le texte ;
- une phrase par ligne n'est pas exigée ; la longueur de ligne existante est respectée pour limiter le diff (D9) ;
- aucun commentaire n'est ajouté ni retiré par la traduction, sauf pour compléter `<param>` (CS1573, D13) et documenter les membres publics de `Healthy.Shared` (CS1591, D7).

### Markdown

- Intitulés de sections et phrases en français ; code, commandes et chemins en code ;
- tableaux : en-têtes en français, une cellule = une idée ; les chemins relatifs vers les documents sont conservés (D2 : aucun nom de fichier ne change) ;
- les diagrammes Mermaid (libellés des nœuds) sont traduits, pas leur syntaxe ;
- une affirmation technique est revérifiée contre le code (D4) ; ce qui n'est pas vérifiable est retiré ou marqué « à confirmer ».

## 5. Contrôle

`pwsh docs/realisation/scripts/controle-anglais.ps1 <dossier ou fichier>` liste les marqueurs anglais résiduels (D10). Les occurrences légitimes (termes du § 2, citations) sont justifiées dans `docs/realisation/scripts/controle-anglais.exceptions.txt`, avec une raison.

## 6. Points tranchés par l'utilisateur (30/11/2026)

| # | Question | Constat dans le dépôt | Proposition |
| --- | --- | --- | --- |
| 1 | « handler » ou « gestionnaire » | 1 904 occurrences de `handler` (types et prose) ; « gestionnaire » déjà présent (72 mots dans les `///`, 14 « gestionnaire d'… » dans les documents) | Garder « handler » (D1) pour les types CQRS et d'intégration ; « gestionnaire » seulement dans « gestionnaire d'exceptions » et les emplois non techniques ; harmoniser l'existant lors de la traduction |
| 2 | « broker » : « courtier » ou RabbitMQ | « courtier » : 85 occurrences, « broker » : 50 | « courtier de messages » à la première occurrence d'un document, puis « RabbitMQ » ou « le courtier » |
| 3 | « claim » : jeton JWT et réservation d'idempotence | « claim » désigne à la fois les claims JWT (32 occurrences) et le claim « en cours » du magasin d'idempotence | Garder « claim » dans les deux sens, avec précision au premier emploi (« claim JWT », « claim d'idempotence ») |
| 4 | « repository » ou « dépôt » | « dépôt » désigne déjà le dépôt Git (51 occurrences) ; `repository` : 876 occurrences, surtout des types | Garder « repository » pour le patron, réserver « dépôt » à Git |
| 5 | « publisher » : « producteur » ou « publieur » | « producteur » : 36 occurrences, « publieur » et « éditeur » : 0 | « producteur » (rôle), « publier » (verbe), `IMessagePublisher` en code |
| 6 | « processed message store » | « magasin » : 24 occurrences, `store` : 375 (types) | « magasin des messages traités » ; `ProcessedMessageStore` en code |
| 7 | « lease » : « bail » | « bail » : 45 occurrences (RUNBOOKS, outbox), `lease` : 103 (types, configuration) | « bail » en prose, `Lease` en code |
| 8 | « seed » | 16 occurrences, aucune traduction aujourd'hui | « données d'amorçage » en prose |
| 9 | « binding » | « liaison » : 11 occurrences, `binding` : 21 | « liaison » en prose, « binding » seulement pour l'objet RabbitMQ nommé dans le catalogue |
| 10 | Espace insécable | Aucun fichier du dépôt n'en utilise (constaté sur les quatre documents français de référence et les `.cs`) | Ne pas en introduire : espace simple partout, y compris dans le Markdown |
