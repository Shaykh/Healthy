# Cadrage de la plateforme Seneya

Ce dossier contient les documents de cadrage de l'évolution de Seneya (nom de code `Healthy`) vers une **plateforme de santé numérique ouverte aux patients et à plusieurs établissements**, pour la Côte d'Ivoire. Ils font foi pour cette évolution ; le code et les contrats (`docs/api-reference/`, `docs/events/`) s'y conforment.

- **Besoin** : [cahier des besoins v1.1](../besoins/cahier-besoins-plateforme-sante-ci.md) (434 exigences, méthode MoSCoW).
- **Point de départ** : [analyse d'écarts et hypothèses H1 à H8](../besoins/analyse-ecarts-et-hypotheses.md) ; solution issue des itérations 00 à 08 (microservices .NET 10, Gateway YARP, Keycloak, RabbitMQ et outbox, PostgreSQL, Dashboard Angular 22, CI complète).
- **Charte graphique** : [Healthy.DesignSystem](../../Healthy.DesignSystem/README.md) ([ADR 0003](../adr/0003-charte-graphique-et-jetons-de-design.md)).
- **Méthode** : skill *projet-de-a-a-z*, adaptée au dépôt existant (documents sous `docs/cadrage/`, trace de réalisation sous `docs/realisation/`, planning sous `planning/`).

## Objectifs

1. Permettre à un patient de **trouver un professionnel vérifié, prendre rendez-vous et payer** (Mobile Money ou sur place), depuis un smartphone Android modeste ou le web, avec confirmation et rappel par SMS.
2. Donner aux professionnels et aux établissements un **agenda et une gestion d'accueil** utilisables au quotidien.
3. Donner à l'exploitant de la plateforme un **back-office** de validation, de support et d'audit.
4. Poser un socle **multi-établissements, sécurisé et hébergé en Côte d'Ivoire** sur lequel les phases 2 à 4 du cahier (dossier médical, téléconsultation, ordonnances, partenaires) s'ajoutent sans refonte.

## Périmètre du MVP (hypothèse H5)

| Inclus | Exclus du MVP (phases suivantes) |
| --- | --- |
| Compte patient par téléphone et OTP SMS, personnes à charge, informations CMU déclaratives | Dossier médical, consultations, ordonnances (phase 2) |
| Annuaire vérifié : recherche par spécialité, commune, quartier, proximité, disponibilité, tarif, CMU | Téléconsultation (phase 2 ; vidéo LiveKit, H6) |
| Prise, modification, annulation de rendez-vous ; liste d'attente ; rendez-vous pour un proche | Laboratoires, imagerie, pharmacies, assurances (phase 3) |
| Agenda professionnel, secrétariat, accueil et file d'attente d'établissement | Vérification automatique des droits CMU (dépend de la CNAM) |
| Paiement en ligne via **un agrégateur agréé** et paiement sur place | Notifications push, opérateurs de paiement supplémentaires |
| Notifications SMS (confirmation, rappel, modification) et e-mail | IA, objets connectés, USSD (phase 4) |
| Back-office : validation des professionnels et établissements, référentiels, support, audit | Avis patients et référencement payant (prévus, encadrés par H4, après avis de l'Ordre) |

## Familles d'utilisateurs

| Famille | Qui | Interfaces | Identité |
| --- | --- | --- | --- |
| Patients | Patients, parents, accompagnants | App MAUI Patient (Android, iOS), web patient (Angular) | Realm Keycloak « patients » : téléphone + OTP SMS |
| Professionnels | Médecins, infirmiers, sages-femmes, secrétaires, remplaçants | Portail pro (Angular), app MAUI Pro, tablette | Realm Keycloak « professionnels » : MFA pour les comptes sensibles |
| Établissements | Directions, administratifs, accueil des cliniques et centres | Portail pro (mêmes écrans, menus selon le rôle) | Realm « professionnels » |
| Partenaires (phase 3) | Laboratoires, imagerie, pharmacies, assureurs | Portail pro | Realm « professionnels » |
| Exploitant | Administrateurs, support, modération | Back-office (Dashboard actuel, à faire évoluer) | Realm « professionnels » ou dédié (à trancher en phase 2) |

## Décisions de cadrage

Les hypothèses H1 à H8 de l'analyse d'écarts s'appliquent. Décisions complémentaires du 02/12/2026 :

| N° | Sujet | Décision | Alternatives écartées |
| --- | --- | --- | --- |
| C1 | Documents de cadrage | `docs/cadrage/HEALTHY-*.md` (architecture, DAT, guide de conception, sécurité, spécifications) ; `docs/SECURITE.md` actuel repris et étendu dans `HEALTHY-Securite.md` | Documents à la racine |
| C2 | Découpage des nouveaux domaines | **4 nouveaux services regroupés** : Référentiel (annuaire + établissements), Paiements, Télésanté (téléconsultation + ordonnances), Conformité (documents + consentements + couverture) ; découpage plus fin possible plus tard | Un service par domaine (15 au total) ; monolithe modulaire pour le neuf |
| C3 | Identité patient | **Keycloak conservé**, authenticator OTP SMS sous forme de SPI Java, deux realms (patients, professionnels) | OpenIddict (.NET) ; service OTP .NET avec token exchange |
| C4 | Pilote | **Abidjan, environ 50 structures, 300 praticiens, 50 000 patients la première année ; MVP visé en 6 mois** | Pilote de 10 structures en 3 mois ; lancement national |
| C5 | Paiement | **Un agrégateur de paiement agréé** derrière le port `IPaymentProvider` (Orange Money, MTN, Moov, Wave par un seul contrat) | Un opérateur en direct |
| C6 | Applications clientes | **2 apps MAUI** (Patient, Pro) et **3 apps Angular** (web patient, portail pro et établissement, back-office) dans un même workspace avec bibliothèques partagées | 1 app MAUI à bascule de profil et 2 apps Angular |
| C7 | Recherche de l'annuaire | **PostgreSQL + PostGIS** (plein texte et géographique) | OpenSearch |
| C8 | Réalisation | **Utilisateur + agents Claude** (orchestrateur Opus, implémenteur Sonnet, relecteur en contexte vierge), selon la méthode des itérations 00 à 08 | Équipe de 3 à 5 développeurs |
| C9 | Orchestration en production | **k3s** (Kubernetes léger) sur 3 nœuds au minimum chez l'hébergeur ivoirien | Docker Compose sur machines virtuelles ; choix selon l'offre de l'hébergeur |
| C10 | Licences AGPL-3.0 (MinIO, Grafana, Loki, Tempo) | **Acceptées** en usage interne, non modifié et non redistribué (exception documentée à la règle 8) | Services gérés de l'hébergeur ; exclusion de l'AGPL |
| C11 | Format des erreurs API | **Migration en une fois** dans l'itération du socle : extension `code` = code stable `<domaine>.<raison>`, extension `category` = catégorie actuelle ; Dashboard adapté dans le même lot | Ajout d'un champ `errorCode` sans rupture |
| C12 | Workspace web | **Dès l'itération 09** : le Dashboard devient `projects/backoffice` du workspace `Healthy.Web`, avant l'ajout du web patient et du portail pro | Workspace créé à part, fusion ultérieure |
| C13 | Marque et nom de code | **La marque devient Seneya (« pureté »)** le 02/12/2026, avec le logo « Rosée » (feuille et goutte de rosée, [ADR 0003](../adr/0003-charte-graphique-et-jetons-de-design.md) § 6) ; **le nom de code technique `Healthy` reste inchangé** (dépôt, solutions, namespaces, bases, files RabbitMQ, realms) pour éviter un renommage coûteux sans bénéfice pour l'utilisateur ; les noms des documents `HEALTHY-*.md` sont conservés pour ne casser aucun lien | Renommage complet du dépôt, des solutions et des identifiants techniques ; double marque Healthy et Seneya |

## Documents à produire

| Phase | Document | Statut |
| --- | --- | --- |
| 0 | Ce cadrage | ✅ validé le 02/12/2026 |
| 1 | [`HEALTHY-Architecture.md`](HEALTHY-Architecture.md) | ✅ validé le 02/12/2026 |
| 2 | [`HEALTHY-Architecture-Technique.md`](HEALTHY-Architecture-Technique.md), [`HEALTHY-Guide-Conception-Technique.md`](HEALTHY-Guide-Conception-Technique.md), [`HEALTHY-Securite.md`](HEALTHY-Securite.md), contrats [`openapi.yaml`](../api-reference/openapi.yaml) (68 opérations) et [catalogue d'événements](../events/catalogue-evenements.md) § 6, `CLAUDE.md` | ✅ validés le 02/12/2026 (C11, C12) |
| 3 | [`HEALTHY-Specifications-Fonctionnelles.md`](HEALTHY-Specifications-Fonctionnelles.md) et 4 domaines (Comptes, Annuaire, RendezVous, Paiement) : 46 US, 62 RG ; contrats complétés (74 opérations) | ✅ validées le 02/12/2026 |
| 4 | [`planning/README.md`](../../planning/README.md) § 4 bis (itérations 09 à 20, validé) ; [plan de l'itération 09](../../planning/iteration-09-socle-back-end-plateforme.md) | ✅ découpage et plan 09 validés le 02/12/2026 |

## Questions ouvertes

- Compilation et signature iOS (H8).
- Choix de l'agrégateur de paiement et de l'agrégateur SMS (contrats).
- Hébergeur en Côte d'Ivoire et plan de reprise associé (H2).
- Avis de l'Ordre des médecins sur les avis patients et le référencement payant (H4).
- Realm de l'exploitant : partagé avec les professionnels ou dédié (phase 2).
