# Analyse d'écarts et hypothèses de cadrage

- **Objet** : comparer le [cahier des besoins](cahier-besoins-plateforme-sante-ci.md) (v1.1, 434 exigences dont environ 280 MUST) à la solution Seneya (nom de code `Healthy`) telle qu'elle est au 02/12/2026 (fin de l'itération 08), et consigner les hypothèses retenues pour le cadrage.
- **Statut** : hypothèses de travail validées par l'utilisateur le 02/12/2026. Elles seront confirmées ou révisées pendant le cadrage, chacune par une ADR.
- **Suite** : cadrage (architecture cible, modèle de données, matrice des rôles, périmètre MVP chiffré, découpage en itérations à partir de l'itération 09).

## 1. Constat

Le cahier change la nature du produit. Seneya est aujourd'hui un **système de gestion pour un seul établissement**, utilisé par son personnel (6 rôles Keycloak, aucun compte patient). Le cahier décrit une **plateforme de santé ouverte au public**, avec plusieurs établissements et des partenaires : patients, professionnels, établissements, laboratoires, pharmacies, assureurs et administration de la plateforme.

Le **socle technique** reste valable et couvre déjà une bonne partie des exigences non fonctionnelles :
- microservices .NET 10, Gateway YARP, outbox et consommateurs idempotents ;
- contrôle d'accès par rôle, vérifié dans tous les modes ;
- CI complète (sécurité du code, audit, couverture), images scannées ;
- plan de reprise documenté.

Les **domaines métier** sont en revanche à l'état de CRUD simples.

| Domaine du cahier | Existant | Couverture | Écart principal |
| --- | --- | --- | --- |
| Compte patient (PAT) | `Patient` : identité et coordonnées | Très faible | Le patient devient un utilisateur : inscription par téléphone, OTP SMS, personnes à charge, représentant légal, consentements, CMU |
| Annuaire (ANN, GEO) | – | Nulle | Recherche par spécialité, lieu (commune, quartier, points de repère), disponibilité, tarif et couverture ; vérification des professionnels |
| Rendez-vous et agenda (RDV, AGE) | `Appointment` (5 statuts), planning de `Staff` | Faible | Créneaux publiables, motifs et durées, plusieurs lieux, liste d'attente, statuts « arrivé » et « en consultation » |
| Consultation et dossier médical (CON, DMP) | `MedicalRecords` : titre et texte libre | Très faible | Modèle médical structuré (aligné sur FHIR), journal d'accès, partage contrôlé, export |
| Ordonnances (ORD) | – | Nulle | Référentiel de médicaments, posologie, PDF, signature, QR de vérification |
| Paiement (PAY, FIN) | `Billing` : factures en XOF | Faible | Mobile Money, confirmation côté serveur, rapprochement, acomptes, remboursements, clôture journalière |
| Téléconsultation (TEL) | – | Nulle | Vidéo adaptative, repli en audio, salle d'attente, consentement, compte rendu |
| Notifications (COM) | `Notification` : messages dans l'application | Faible | Canaux SMS, push et e-mail, préférences, rappels |
| Établissements (ETA, HOP) | – | Nulle | Plusieurs établissements, services, salles, accueil, file d'attente, conventions |
| Back-office (ADM) | Dashboard : patients et personnel | Faible | Validation des professionnels, modération, support, fraude, journal d'audit, référentiels |
| Exigences non fonctionnelles (NFR) | Socle actuel | Bonne | Chiffrement des données médicales au repos (NFR-006), journal des accès aux dossiers (NFR-007), double authentification (NFR-020), FHIR (NFR-019), données mobiles économes (NFR-012) |

## 2. Hypothèses de cadrage retenues

| N° | Sujet | Hypothèse retenue | Options écartées | Justification |
| --- | --- | --- | --- | --- |
| H1 | Isolation entre établissements | **Base partagée par service, colonne `EstablishmentId`, filtres globaux EF Core et Row-Level Security PostgreSQL** | Un schéma par établissement ; une base par établissement | Une seule migration par service, double protection (code et base), coût adapté à des centaines de petits cabinets. Contrepartie : des tests d'architecture et d'intégration dédiés doivent prouver l'étanchéité. Le patient et l'annuaire restent transverses aux établissements. |
| H2 | Hébergement des données de santé | **En Côte d'Ivoire** (datacenter local ou cloud doté d'une région locale) | Cloud hors pays avec autorisation de transfert ; hébergement hybride | Évite le régime de transfert hors pays (loi 2013-450, ARTCI), rassure les autorités et les établissements. Contreparties : offre de services gérés plus restreinte, plan de reprise à revoir, coûts à chiffrer. À confirmer par un avis juridique local. |
| H3 | Service `Inventory` | **Gelé** : conservé tel quel, sans évolution, hors du périmètre du cahier | Recentrage sur les équipements (ETA-008) ; retrait | Le cahier n'en a pas besoin (WNT-004 exclut les stocks pharmaceutiques). Le geler évite de perdre le travail fait sans engager de charge. Il reste compilé, testé et audité en CI tant qu'il est présent. |
| H4 | Avis patients (ANN-019) et référencement payant (BIZ-009) | **Conservés et encadrés** : avis vérifiés (rendez-vous honoré) portant sur l'accueil, la ponctualité, les explications et les locaux, jamais sur l'acte médical ni sous forme de note globale ; modération préalable ; mention « Sponsorisé » visible et séparée du tri | Suspension jusqu'à avis de l'Ordre ; retrait | Les avis sont un levier d'adoption, mais la déontologie médicale encadre la publicité et l'appréciation des actes. L'encadrement limite le risque ; **l'avis de l'Ordre des médecins reste à obtenir avant la mise en production**. |
| H5 | Périmètre du MVP | **Phase 1 du § 12, resserrée** : application patient web et mobile, annuaire vérifié, prise de rendez-vous, agenda professionnel, notifications SMS, un seul opérateur Mobile Money plus le paiement sur place, back-office | Phase 1 intégrale ; phase 1 avec téléconsultation | Mise sur le marché plus rapide. Un seul contrat de paiement à signer pour démarrer, et une architecture prévue pour en ajouter d'autres. Le push et les opérateurs supplémentaires suivent. |
| H6 | Vidéo de téléconsultation | **LiveKit auto-hébergé** (Apache-2.0) | Fournisseur vidéo géré | Cohérent avec H2 : les flux restent en Côte d'Ivoire. Le débit adaptatif et le repli en audio répondent à TEL-006/007. Contrepartie : serveurs SFU et TURN à exploiter. |
| H7 | Identifiants du cahier | **COM-101 à 109 renommés BIZ-001 à 009** (cahier v1.1) | Statu quo | Le préfixe COM désignait à la fois la communication et le commercial : ambigu pour la traçabilité et la recette. |
| H8 | Compilation de l'application iOS (MAUI) | **À instruire au cadrage** | Runner macOS GitHub ; Mac auto-hébergé | Dépend du budget et du compte Apple Developer. iOS reste MUST. |

## 3. Décisions d'architecture à instruire au cadrage

1. **Identité** : deux realms Keycloak (patients et professionnels). OTP SMS pour les patients, par un authenticator Keycloak personnalisé branché sur un agrégateur SMS local (Keycloak ne le fournit pas en standard). Double authentification pour les comptes sensibles. Délégations (secrétaire, remplaçant, représentant légal). Contrôle d'accès dossier par dossier (ABAC), aujourd'hui hors du périmètre de [SECURITE.md](../SECURITE.md).
2. **Découpage en services** :
   - à étendre : `Patient`, `Staff` (qui devient Praticiens), `Appointment` (qui devient Agenda), `Billing`, `MedicalRecords`, `Notification` ;
   - à créer : Annuaire, Établissements, Paiements (port `IPaymentProvider`, un adaptateur par opérateur, confirmation uniquement par webhook vérifié), Téléconsultation, Ordonnances, Documents (stockage chiffré), Couverture (CMU et assurances), Consentements et audit.
3. **Recherche géographique** : PostGIS ou moteur de recherche dédié, à comparer.
4. **Fonctionnement hors connexion mobile** : SQLite et file de synchronisation pour les données non transactionnelles. Aucune réservation n'est confirmée sans le serveur (GEO-011, GEO-012, § 9.3). Règles de conflit à définir dans les contrats d'API.
5. **Modèle médical aligné sur FHIR** dès sa conception (NFR-019), sans implémenter d'API FHIR au MVP.
6. **Frontaux** : une application MAUI pour les patients (Android, iOS), une web patient responsive, un portail professionnel et établissement (web, MAUI, tablette) et le back-office (Dashboard actuel, à migrer vers la [charte Vitalité](../adr/0003-charte-graphique-et-jetons-de-design.md)).

## 4. Questions ouvertes et dépendances externes

| Sujet | Dépendance | Repli si indisponible |
| --- | --- | --- |
| Vérification des droits CMU (CI-005), tiers payant | Convention et accès technique CNAM | Saisie manuelle du numéro CMU, affichage informatif des prestations couvertes |
| Paiement Mobile Money (PAY-001/002) | Contrat avec un opérateur ou un agrégateur agréé | Paiement sur place (PAY-004), enregistrement des espèces (PAY-005) |
| OTP et notifications SMS (PAT-002, COM-002) | Agrégateur SMS local | Aucun pour l'OTP : prérequis du MVP |
| Vérification des professionnels (ANN-017, PRO-002) | Ordres professionnels, DEPPS | Vérification manuelle des justificatifs par le back-office |
| Avis et référencement payant (H4) | Avis de l'Ordre des médecins | Désactivation par paramètre (fonctionnalités conditionnées) |
| Téléconsultation, ordonnances numériques | Validation juridique (décret 2018-361, loi 2024-240) | Fonctionnalités hors MVP (H5) |
| Hébergement (H2) | Avis juridique, offre d'hébergeur local | Instruction au cadrage |
| Compilation iOS (H8) | Compte Apple Developer, agent macOS | Instruction au cadrage |

## 5. Impact sur la charte graphique

La [charte Vitalité](../../Healthy.DesignSystem/README.md) répond déjà aux exigences d'usage du cahier : Android d'entrée de gamme (GEO-007), connexions instables (GEO-005), lecture en plein soleil, faible littératie, montants en FCFA. Elle est étendue (même commit) aux parcours du cahier :
- sélecteur de créneaux ;
- agenda professionnel ;
- fiche de résultat d'annuaire (profil vérifié, CMU, tarif, avis encadrés, mention « Sponsorisé ») ;
- écran de téléconsultation ;
- règles de rédaction des SMS ;
- règles pour la tablette.

Le gabarit d'ordonnance PDF et la recherche sur carte viendront au cadrage, quand leurs contraintes juridiques et techniques seront connues.
