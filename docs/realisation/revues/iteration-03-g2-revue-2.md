# Iteration 03 - Groupe 2 (taches 4 et 5) - Revue 2 (contre-revue)

**Base** : `0adac27` (diff `git diff 0adac27` et fichiers non suivis ; rien n'est commité depuis la base) · **Relecteur** : sous-agent relecteur · **Verdict** : Corrections requises (mineures uniquement, documentaires et de présentation)

> Contre-revue réalisée le 20/11/2026 sur la branche `iteration/03_autorisation_tests_api`. Elle vérifie les points REV-03-011 à REV-03-015 de `iteration-03-g2-revue-1.md` (avec l'arbitrage de l'orchestrateur) et la section « Traitement de la revue 1 (groupe 2) » de `docs/realisation/implementation-notes/iteration-03.md` (`:202-212`). Les nouveaux points continuent la numérotation (REV-03-016 et suivants).

## Synthese

Les cinq points du tour 1 sont corrigés, et la correction de REV-03-015 est démontrée par un témoin rejoué par le relecteur. Aucune régression : le code, les tests, la note et `docs/SECURITE.md` sont cohérents entre eux. Il reste deux points mineurs, sans effet sur le comportement :

- la note de traitement ne donne pas le nouveau total des tests de Billing et ne consigne pas l'échec ponctuel du test de concurrence (REV-03-016) ;
- une ligne vide manque avant la classe imbriquée de `TestAuthenticationKitTests` (REV-03-017).

**Validations rejouées par le relecteur** (toutes vertes) :

| Commande | Résultat |
| --- | --- |
| `dotnet test Healthy.Shared/Healthy.Shared.slnx --filter "Category!=Integration"` (Windows) | 223 verts (Domain 51, Application 28, Infrastructure 130, Web 14) |
| `dotnet test Healthy.Gateway/Healthy.Gateway.slnx` (Windows) | 14 verts |
| WSL (`rsync -a --delete` vers `~/hs-it`), `Healthy.Billing.IntegrationTests`, `Category=Integration` | **21 verts** (17 du tour 1 + 4 : présence des hosted services, 2 cas de garde d'exchange, branche Keycloak) |
| WSL, `Healthy.MedicalRecords.IntegrationTests`, `Category=Integration` | 4 verts |
| WSL, `Healthy.Notification.IntegrationTests`, `Category=Integration` | 10 verts |
| WSL, `CreateInvoiceConcurrencyTests.Given_ConcurrentCreationsForSameAppointment_When_Creating_Then_SingleInvoiceNoExceptionAndLosersGetDuplicate` seul, **5 exécutions successives** | 5 vertes sur 5 |
| WSL, le même test, **3 processus lancés en parallèle** (charge) | 3 vertes sur 3 |

**Test de concurrence (itération 02).** L'échec signalé ne s'est pas reproduit : 8 exécutions vertes sur 8, dont 3 sous charge. Le groupe 2 n'en est vraisemblablement pas la cause :

- le test n'emprunte aucun chemin HTTP ni d'authentification. Il envoie `CreateInvoiceCommand` par MediatR, dans des portées DI de l'hôte (`CreateInvoiceConcurrencyTests.cs:38-42`) ;
- la seule différence introduite par le groupe 2 sur ce chemin est une seconde migration. `BillingScenario.StartAsync` migre explicitement (`BillingScenario.cs:55`), puis `ApiFactoryBase.CreateHost` migre à nouveau (`ApiFactoryBase.cs:80-84`). Cette seconde migration n'a rien à appliquer et se termine **avant** la construction de l'hôte, donc avant la course (`Lazy<Task>`, une exécution par fabrique). Elle ne s'exécute pas pendant les créations concurrentes ;
- le schéma de test et le retrait conditionnel des hosted services ne s'appliquent pas : la fabrique reçoit un courtier, et les services de messagerie restent présents comme avant.

L'échec ponctuel relève plutôt d'une sensibilité préexistante du test à la charge de la machine, par exemple un délai de connexion PostgreSQL ou un pool saturé avec 8 portées simultanées. Il n'est pas imputable au groupe 2. Il doit cependant être consigné (REV-03-016).

## Statut des points du tour 1

| Point | Statut | Preuve |
| --- | --- | --- |
| REV-03-011 | **Corrigé** | `ApiFactoryBase.cs:113-124` : le retrait dépend du seul paramètre `rabbitConnectionString` (`IsNullOrWhiteSpace`), la lecture du descripteur `IConfiguration` est supprimée. XML `:26` et note `:191` alignés. `grep -n "ImplementationInstance\|effective"` sur `ApiFactoryBase.cs` ne renvoie rien ; dans la note, les seules occurrences sont dans la section de traitement (`:206`), qui décrit la suppression. La contre-épreuve `Given_BrokerConnectionString_When_Starting_Then_MessagingHostedServicesArePresent` (`TestAuthenticationKitTests.cs:92-105`) est ajoutée et verte. |
| REV-03-012 | **Corrigé** | `ApiFactoryBase.cs:41`, `:51`, `:66-74` : `ValidateExchange`, évaluée à la construction, lève une `ArgumentException` (message en anglais, `paramName` `exchange`) si un courtier est fourni sans exchange, ou avec `healthy.exchange` (comparaison insensible à la casse). XML `:27`, `:32-33`. Test `Given_BrokerWithoutUniqueExchange_When_CreatingFactory_Then_Throws` (`TestAuthenticationKitTests.cs:107-113`, cas `""` et `healthy.exchange`) vert ; le rouge est consigné (note `:207`). La fabrique sans courtier (`:136-137`) passe `string.Empty` pour les deux paramètres et reste valide. |
| REV-03-013 | **Corrigé** | `AuthenticationServiceExtensions.cs:13` et `:18` sont en français ; `:31` reprend la formulation attendue (D2/D3) ; ligne vide `:91` avant le XML de `AddHealthyAuthorizationPolicies`. `grep -n "permissif\|Extensions for\|Configuration section key"` ne renvoie rien. |
| REV-03-014 | **Corrigé** | `docs/SECURITE.md:3`, `:35`, `:42`, `:99` reformulés pour l'état livré. `grep -n "sera ajoutée\|aujourd'hui\|état actuel\|la cible de"` ne renvoie rien. Cohérent avec `NotificationsController.cs:22`, `policies.ts` et `AddHealthyAuthorizationPolicies` (aucune `RequireAssertion`). |
| REV-03-015 | **Corrigé et démontré** | Test `Given_AuthorityConfigured_When_UsingTestScheme_Then_RolesHeaderDrivesAuthorization` (`TestAuthenticationKitTests.cs:115-134`) : 401 / 200 / 403, vert. La note (`:210`) indique que le témoin n'a pas été rejoué : **le relecteur l'a rejoué** (voir ci-dessous). |

**Témoin de REV-03-015, rejoué par le relecteur.** Il a été joué sur une copie jetable sous WSL (`~/hs-witness`, supprimée ensuite), sans toucher au dépôt. Le remplacement du schéma est neutralisé (`if (false && useTestAuthentication)` dans `ApiFactoryBase.cs:100`), puis les deux tests sont exécutés :

- `Given_NoRolesHeader_When_GetInvoices_Then_401` (branche Development) échoue **sur l'appel anonyme**. Sans le kit, l'identité de développement authentifie tout le monde ;
- `Given_AuthorityConfigured_…` **passe l'assertion anonyme (401)** et échoue sur `billing_staff` (attendu 200, obtenu 401). L'`Authority` passée par `WithWebHostBuilder` est donc bien prise en compte : c'est la branche JWT Bearer qui s'exécute, et c'est le schéma de test qui fait passer le test réel.

Remarque sans conséquence : le témoin proposé au tour 1 (retirer seulement `DefaultAuthenticateScheme` et `DefaultChallengeScheme`) n'aurait pas fait rougir le test. `DefaultScheme = Test` (`ApiFactoryBase.cs:105`) sert de repli à ces deux options. Le témoin pertinent est la neutralisation du bloc entier, rejouée ci-dessus.

## Points

### REV-03-016 — Note : total des tests de Billing non mis à jour et échec ponctuel du test de concurrence non consigné

**Gravite** : Mineur
**Emplacement** :

- `docs/realisation/implementation-notes/iteration-03.md:193` (« Billing.IntegrationTests **17 verts** ») ;
- section « Traitement de la revue 1 (groupe 2) », `:202-212`.

**Reference** :

- CLAUDE.md, Façon de travailler, règle 4 (tout constat ou écart est consigné dans la note, dans la même tâche) ;
- revue 1, REV-03-011 et REV-03-015 (vérifications sous WSL).

**Constat** :

- La section de traitement ajoute 4 tests à `Healthy.Billing.IntegrationTests`, mais ne donne aucun résultat d'ensemble après correction. Le seul total de la note reste `17 verts` (`:193`), alors que le projet compte désormais **21 tests**, tous verts (rejoué).
- L'échec ponctuel de `CreateInvoiceConcurrencyTests…LosersGetDuplicate`, observé sous charge pendant les corrections puis repassé au vert, n'apparaît nulle part dans la note (`grep -n -i "concurren"` ne renvoie que la ligne `:117`, antérieure).
- Le témoin de REV-03-015 est déclaré « non rejoué » (`:210`), alors qu'il l'est désormais (par le relecteur).

**Correction attendue** : dans la section « Traitement de la revue 1 (groupe 2) », ajouter :

1. une ligne « Validations après corrections » : Billing.IntegrationTests **21 verts**, MedicalRecords.IntegrationTests 4, Notification.IntegrationTests 10 (WSL), Shared 223 et Gateway 14 (Windows) ;
2. une ligne « Constat » sur l'échec ponctuel du test de concurrence. Elle indique :
   - l'observation : un échec sous charge pendant les corrections ;
   - la non-reproduction : 8 exécutions vertes sur 8 en contre-revue, dont 3 en parallèle ;
   - l'analyse : non imputable au groupe 2 (pas de chemin HTTP ni d'authentification ; seconde migration terminée avant la construction de l'hôte) ;
   - la suite : à surveiller, et à reprendre comme fragilité de l'itération 02 s'il se reproduit ;
3. à la ligne REV-03-015 : remplacer « Témoin de rouge non rejoué » par « Témoin rejoué en contre-revue (neutralisation du remplacement de schéma : rouge sur `billing_staff`, 401 au lieu de 200) ».

**Verification** :

- `grep -n "21 verts" docs/realisation/implementation-notes/iteration-03.md` renvoie une ligne de la section de traitement ;
- `grep -n -i "concurren" docs/realisation/implementation-notes/iteration-03.md` renvoie une ligne de cette même section ;
- `grep -n "non rejoué" docs/realisation/implementation-notes/iteration-03.md` ne renvoie plus rien.

**Decision** : A corriger

### REV-03-017 — `TestAuthenticationKitTests.cs` : ligne vide manquante avant la classe imbriquée

**Gravite** : Mineur
**Emplacement** : `Healthy.Billing/tests/Healthy.Billing.IntegrationTests/Api/TestAuthenticationKitTests.cs:134-135`
**Reference** : lisibilité, même règle de présentation que REV-03-013 (ligne vide entre deux membres).
**Constat** : l'accolade fermante du test `Given_AuthorityConfigured_…` (`:134`) est immédiatement suivie du XML `/// <summary>` de `NoBrokerBillingApiFactory` (`:135`). Le défaut vient de l'ajout du nouveau test en fin de classe.
**Correction attendue** : insérer une ligne vide entre `:134` et `:135`, en conservant les fins de ligne CRLF du fichier.
**Verification** : `sed -n '134,136p'` montre `}`, une ligne vide, puis `/// <summary>…` ; `file` indique toujours `with CRLF line terminators` ; le projet compile.

**Decision** : A corriger

## Points verifies sans remarque

- **Pas de régression de comportement.**
  - Les trois fabriques de l'itération 02 passent toujours un courtier et un exchange uniques (`MessagingTestNames`), donc la nouvelle garde ne les touche pas.
  - Les suites MedicalRecords (4) et Notification (10) restent vertes.
  - `BillingApiFactory` n'est plus `sealed` : c'est nécessaire à `NoBrokerBillingApiFactory`, et la note le consigne (`:193`).
- **Cohérence code, tests, note et contrat.**
  - Les descriptions de `ApiFactoryBase` (XML `:20-33`), de la note (`:191-192`, `:206-207`) et de `SECURITE.md` § 2, § 4 et § 5 concordent avec le code : retrait sur le seul paramètre, garde d'exchange, schéma de développement D2, garde D3, `POL-006` appliquée.
  - Le cahier de recette et la matrice ne sont pas affectés par les corrections : aucun nouveau CT, et les statuts de CT-03-001, 005 et 007 restent valables (verts).
- **Langue.**
  - XML et commentaires nouveaux en français (`ApiFactoryBase.cs:50`, `:113-114` ; `TestAuthenticationKitTests.cs:119`).
  - Message d'exception en anglais (`ApiFactoryBase.cs:71`).
- **Fins de ligne.** `ApiFactoryBase.cs`, `TestAuthenticationKitTests.cs`, `AuthenticationServiceExtensions.cs`, `SECURITE.md` et la note sont en UTF-8 CRLF (vérifié avec `file`).
- **Tests existants.** Aucun test n'est supprimé ni affaibli par les corrections : 4 tests sont ajoutés, et les assertions existantes sont inchangées.
- **CI.** Aucun nouveau projet d'intégration ; `ci.yml` n'est pas à modifier.

## Arbitrage de l'orchestrateur (20/11/2026)

REV-03-016 et REV-03-017 corrigés directement par l'orchestrateur (pas de troisième tour, limite de deux tours). Détail dans la note, section « Traitement de la revue 2 (groupe 2) ».
