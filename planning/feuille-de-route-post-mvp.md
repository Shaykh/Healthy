# Feuille de route après le MVP (itérations 21 à 51)

- **Statut** : proposée le 02/12/2026, à valider.
- **Portée** : toutes les exigences du [cahier des besoins](../docs/besoins/cahier-besoins-plateforme-sante-ci.md) hors MVP (263 exigences, hors WON'T et exigences non fonctionnelles, ces dernières étant traitées en continu et dans les itérations de durcissement).
- **Règles** : choix de l'utilisateur du 02/12/2026 : **itérations numérotées pour tout** ; **une itération de cadrage au début de chaque version** (spécifications, contrats, ADR, validations juridiques), comme pour le MVP ; chaque plan d'itération est rédigé juste avant sa réalisation. La charge est indicative (jours-homme, méthode agents Claude) et sera revue à chaque cadrage de version.
- **Traçabilité** : chaque exigence hors MVP est affectée à **une seule** itération (contrôle automatique du 02/12/2026 : aucune omise, aucun doublon). Exception volontaire : COM-001 (notifications) est couverte dans le MVP pour la partie dans l'application (US-046) et dans l'itération 27 pour les notifications push.

## Vue d'ensemble

| Version | Itérations | Contenu | Charge (j/h) |
| --- | --- | --- | --- |
| Version 2 | 21 à 32 | Gestion médicale et téléconsultation : phase 2 du cahier (§ 12), MUST restants, SHOULD liés (CMU, organisation des établissements) | ≈ 83 |
| Version 3 | 33 à 42 | Écosystème de santé : phase 3 du cahier (SHOULD), plus les établissements hospitaliers (HOP, MUST) | ≈ 70 |
| Version 4 | 43 à 51 | Innovation et extension régionale : phase 4 du cahier (COULD) et assistance téléphonique | ≈ 60 |
| **Total** | 21 à 51 | | **≈ 213** |

```mermaid
flowchart LR
  MVP[MVP<br/>09 à 20] --> V2[Version 2<br/>21 à 32]
  V2 --> V3[Version 3<br/>33 à 42]
  V3 --> V4[Version 4<br/>43 à 51]
```

Les versions s'enchaînent, mais plusieurs itérations d'une même version sont parallélisables (colonne « Dépend de »). Les itérations conditionnées par un tiers (Ordre des médecins, CNAM, partenaires) peuvent glisser sans bloquer les autres.

## Version 2 – Gestion médicale et téléconsultation

Phase 2 du cahier (§ 12), MUST restants et SHOULD liés.

| It. | Sujet | Exigences du cahier | Dépend de | Charge (j/h) | Statut |
| --- | --- | --- | --- | --- | --- |
| 21 | Cadrage de la version 2 | Spécifications fonctionnelles de la version 2 (dossier médical, consultations, ordonnances, téléconsultation, messagerie, organisation des établissements, offre commerciale) ; ADR : modèle FHIR, signature des ordonnances, chiffrement des données de santé (OpenBao), accès d'urgence, LiveKit ; validation juridique (télémédecine, ordonnances numériques, conservation) ; contrats et plans | 20 | 5 | ⬜ |
| 22 | Dossier patient côté professionnel et profil médical | 15 exigences : DMP, PAT, PATPRO (détail ci-dessous) | 21 | 8 | ⬜ |
| 23 | Consultations | 15 exigences : CON, DMP, GEO (détail ci-dessous) | 22 | 8 | ⬜ |
| 24 | Ordonnances et prescriptions | 14 exigences : DMP, ORD (détail ci-dessous) | 23 | 8 | ⬜ |
| 25 | Dossier médical du patient | 13 exigences : DMP, RDV (détail ci-dessous) | 22, 24 | 8 | ⬜ |
| 26 | Téléconsultation | 16 exigences : TEL (détail ci-dessous) | 23, 24 | 10 | ⬜ |
| 27 | Messagerie et notifications avancées | 8 exigences : COM, PAT (détail ci-dessous) | 21 | 6 | ⬜ |
| 28 | Organisation des établissements | 24 exigences : ADM, AGE, ETA, FIN, GEO, PRO, SEC (détail ci-dessous) | 21 | 8 | ⬜ |
| 29 | Offre commerciale | 10 exigences : ADM, BIZ (détail ci-dessous) | 21 | 6 | ⬜ |
| 30 | Avis patients et référencement (sous réserve de l'Ordre) | ANN-019, BIZ-009, ADM-013 | 21 ; avis de l'Ordre | 4 | ⬜ |
| 31 | Première intégration CMU (selon conventions CNAM) | CI-004, CI-005, CI-007, CI-009, CI-010 | 21 ; convention CNAM | 6 | ⬜ |
| 32 | Version 2 : durcissement et mise en production | Analyse d'impact (AIPD) des traitements de données de santé, test d'intrusion, tests de charge, plan de reprise rejoué, recette de bout en bout, mise en production | 22 à 31 | 6 | ⬜ |

## Version 3 – Écosystème de santé

Phase 3 du cahier (SHOULD) et établissements hospitaliers (MUST).

| It. | Sujet | Exigences du cahier | Dépend de | Charge (j/h) | Statut |
| --- | --- | --- | --- | --- | --- |
| 33 | Cadrage de la version 3 | Spécifications de la version 3 (écosystème) ; ADR : interopérabilité HL7 FHIR et DICOM, échanges avec laboratoires, pharmacies et assureurs ; partenariats et conventions ; contrats | 32 | 5 | ⬜ |
| 34 | Établissements hospitaliers | 8 exigences : HOP (détail ci-dessous) | 33 ; 23, 28 | 8 | ⬜ |
| 35 | Coordination entre professionnels | 12 exigences : COO (détail ci-dessous) | 33 ; 22, 27 | 8 | ⬜ |
| 36 | Laboratoires d'analyses | 12 exigences : LAB (détail ci-dessous) | 33 ; 24, 25 | 8 | ⬜ |
| 37 | Imagerie médicale | 9 exigences : IMG (détail ci-dessous) | 33 ; 24, 25 | 7 | ⬜ |
| 38 | Pharmacies | 9 exigences : PHA (détail ci-dessous) | 33 ; 24 | 6 | ⬜ |
| 39 | Assurances, mutuelles et tiers payant | 11 exigences : ASS, CI (détail ci-dessous) | 33 ; 31 | 8 | ⬜ |
| 40 | Suivi des patients avancé | 15 exigences : SPA (détail ci-dessous) | 33 ; 25 | 8 | ⬜ |
| 41 | Outils avancés pour les professionnels | 7 exigences : AVP (détail ci-dessous) | 33 ; 23 | 6 | ⬜ |
| 42 | Version 3 : durcissement et mise en production | Durcissement, tests d'intrusion et de charge des interfaces partenaires, mise en production | 34 à 41 | 6 | ⬜ |

## Version 4 – Innovation et extension régionale

Phase 4 du cahier (COULD) et assistance téléphonique (SHOULD).

| It. | Sujet | Exigences du cahier | Dépend de | Charge (j/h) | Statut |
| --- | --- | --- | --- | --- | --- |
| 43 | Cadrage de la version 4 | Spécifications de la version 4 ; analyse réglementaire des fonctions d'IA (dispositif médical logiciel), des objets connectés et de la télésurveillance ; étude pays par pays pour l'UEMOA ; ADR | 42 | 5 | ⬜ |
| 44 | Accès sans smartphone et assistance téléphonique | AVP-001, AVP-002, AVP-003, GEO-010, GEO-009, COMX-004 | 43 | 8 | ⬜ |
| 45 | Assistance par intelligence artificielle | 12 exigences : AVP, IA (détail ci-dessous) | 43 ; analyse réglementaire (dispositif médical) | 10 | ⬜ |
| 46 | Soins à domicile et transport sanitaire | ADV-001, ADV-002, ADV-003, ADV-004, ADV-005, ADV-006 | 43 ; 26 | 6 | ⬜ |
| 47 | Télésurveillance, objets connectés, suivi post-hospitalisation | ADV-007, ADV-008, ADV-009, ADV-010 | 43 ; 25, 40 | 8 | ⬜ |
| 48 | Financement des soins | FINX-001, FINX-002, FINX-003, FINX-004, FINX-005, FINX-006 | 43 ; 39 | 6 | ⬜ |
| 49 | Prévention et santé publique | 7 exigences : PREV (détail ci-dessous) | 43 ; 40 | 5 | ⬜ |
| 50 | Entreprises, ONG et international | COMX-001, COMX-002, COMX-003, COMX-005, COMX-006 | 43 ; 26 | 6 | ⬜ |
| 51 | Version 4 : durcissement et extension régionale | Durcissement, conformité pays par pays, ouverture d'un second pays si décidé | 44 à 50 | 6 | ⬜ |

## Détail des exigences par itération

### Itération 22 – Dossier patient côté professionnel et profil médical

| Exigence | Libellé |
| --- | --- |
| PATPRO-001 | Base patients |
| PATPRO-002 | Recherche |
| PATPRO-003 | Création du patient |
| PATPRO-004 | Détection des doublons |
| PATPRO-005 | Fusion de dossiers |
| PATPRO-006 | Historique patient |
| PATPRO-007 | Antécédents |
| PATPRO-008 | Allergies |
| PATPRO-009 | Documents |
| PATPRO-010 | Recherche multicritère |
| PATPRO-011 | Export |
| PAT-007 | Profil médical |
| DMP-003 | Antécédents médicaux |
| DMP-004 | Allergies |
| DMP-015 | Journal d’accès |

### Itération 23 – Consultations

| Exigence | Libellé |
| --- | --- |
| CON-001 | Ouverture de consultation |
| CON-002 | Motif |
| CON-003 | Anamnèse |
| CON-004 | Examen clinique |
| CON-005 | Constantes |
| CON-006 | Diagnostic |
| CON-007 | Notes médicales |
| CON-008 | Modèles |
| CON-009 | Documents joints |
| CON-010 | Compte rendu |
| CON-011 | Historique des modifications |
| CON-012 | Clôture |
| CON-013 | Suivi |
| DMP-011 | Suivi des constantes |
| GEO-012 | Mode dégradé pour la saisie locale de certaines informations professionnelles |

### Itération 24 – Ordonnances et prescriptions

| Exigence | Libellé |
| --- | --- |
| ORD-001 | Prescription médicamenteuse |
| ORD-002 | Catalogue médicaments |
| ORD-003 | Posologie |
| ORD-004 | Renouvellement |
| ORD-005 | Prescription d’examens |
| ORD-006 | Prescription d’imagerie |
| ORD-007 | Prescription de soins |
| ORD-008 | Partage au patient |
| ORD-009 | Génération PDF |
| ORD-010 | Signature |
| ORD-011 | Vérification |
| ORD-012 | Historique |
| DMP-005 | Traitements |
| DMP-006 | Ordonnances |

### Itération 25 – Dossier médical du patient

| Exigence | Libellé |
| --- | --- |
| DMP-001 | Dossier médical numérique |
| DMP-002 | Historique des consultations |
| DMP-007 | Résultats de laboratoire |
| DMP-008 | Examens d’imagerie |
| DMP-009 | Documents médicaux |
| DMP-010 | Vaccination |
| DMP-012 | Suivi des maladies chroniques |
| DMP-013 | Suivi de grossesse |
| DMP-014 | Partage médical |
| DMP-016 | Export du dossier |
| RDV-008 | Questionnaire préalable |
| RDV-009 | Ajout de documents |
| RDV-018 | Préparation de consultation |

### Itération 26 – Téléconsultation

| Exigence | Libellé |
| --- | --- |
| TEL-001 | Réservation à distance |
| TEL-002 | Salle d’attente virtuelle |
| TEL-003 | Identification du patient |
| TEL-004 | Consentement |
| TEL-005 | Visioconférence |
| TEL-006 | Mode audio |
| TEL-007 | Qualité adaptative |
| TEL-008 | Partage de documents |
| TEL-009 | Chat sécurisé |
| TEL-010 | Notifications |
| TEL-011 | Fin de consultation |
| TEL-012 | Compte rendu |
| TEL-013 | Prescription |
| TEL-014 | Paiement |
| TEL-015 | Reprogrammation |
| TEL-016 | Historique |

### Itération 27 – Messagerie et notifications avancées

| Exigence | Libellé |
| --- | --- |
| COM-001 | Notifications push |
| COM-004 | Messagerie patient-professionnel |
| COM-005 | Messagerie patient-établissement |
| COM-006 | Notifications de résultats |
| COM-007 | Notifications de traitement |
| COM-008 | Notifications de suivi |
| PAT-006 | Photo de profil |
| PAT-014 | Historique du compte |

### Itération 28 – Organisation des établissements

| Exigence | Libellé |
| --- | --- |
| ETA-004 | Gestion des services |
| ETA-007 | Gestion des salles |
| ETA-008 | Gestion des équipements |
| ETA-015 | Statistiques |
| ETA-018 | Gestion des conventions |
| ETA-019 | Gestion CMU |
| ETA-020 | Gestion des réclamations |
| ETA-021 | Gestion des événements |
| ETA-022 | Rapports d’activité |
| SEC-007 | Gestion des tâches |
| SEC-008 | Gestion des documents |
| SEC-009 | Gestion des consignes |
| SEC-010 | Historique des opérations |
| PRO-010 | Gestion des remplaçants |
| AGE-015 | Synchronisation |
| FIN-004 | Paiement mobile |
| FIN-010 | Statistiques |
| FIN-011 | Export comptable |
| ADM-014 | Gestion des réclamations |
| ADM-016 | Notifications globales |
| ADM-017 | Gestion du contenu |
| ADM-018 | Gestion des campagnes |
| ADM-024 | Gestion des partenaires |
| GEO-008 | Assistance téléphonique |

### Itération 29 – Offre commerciale

| Exigence | Libellé |
| --- | --- |
| ADM-010 | Gestion des abonnements |
| ADM-011 | Gestion des tarifs |
| BIZ-001 | Abonnements professionnels |
| BIZ-002 | Abonnements établissements |
| BIZ-003 | Gestion des commissions |
| BIZ-004 | Facturation périodique |
| BIZ-005 | Codes promotionnels |
| BIZ-006 | Programme de fidélité |
| BIZ-007 | Tableau de bord professionnel |
| BIZ-008 | Gestion des campagnes |

### Itération 30 – Avis patients et référencement (sous réserve de l'Ordre)

| Exigence | Libellé |
| --- | --- |
| ANN-019 | Avis patients |
| BIZ-009 | Référencement professionnel |
| ADM-013 | Modération des avis |

### Itération 31 – Première intégration CMU (selon conventions CNAM)

| Exigence | Libellé |
| --- | --- |
| CI-004 | Affichage du statut de couverture |
| CI-005 | Vérification automatique des droits auprès de la CNAM |
| CI-007 | Référencement des pharmacies agréées |
| CI-009 | Calcul du ticket modérateur |
| CI-010 | Gestion du tiers payant |

### Itération 34 – Établissements hospitaliers

| Exigence | Libellé |
| --- | --- |
| HOP-001 | Annuaire des services |
| HOP-002 | Rendez-vous spécialisés |
| HOP-003 | Admission |
| HOP-004 | Consultations externes |
| HOP-005 | Orientation interne |
| HOP-006 | Sortie |
| HOP-007 | Statistiques hospitalières |
| HOP-008 | Ressources |

### Itération 35 – Coordination entre professionnels

| Exigence | Libellé |
| --- | --- |
| COO-001 | Annuaire professionnel |
| COO-002 | Messagerie sécurisée |
| COO-003 | Adressage patient |
| COO-004 | Lettre d’adressage |
| COO-005 | Partage de dossier |
| COO-006 | Demande d’avis médical |
| COO-007 | Téléexpertise |
| COO-008 | Gestion de cas |
| COO-009 | Réseau de professionnels |
| COO-010 | Historique des échanges |
| COO-011 | Répertoire des spécialistes |
| COO-012 | Réorientation |

### Itération 36 – Laboratoires d'analyses

| Exigence | Libellé |
| --- | --- |
| LAB-001 | Annuaire laboratoire |
| LAB-002 | Prise de rendez-vous |
| LAB-003 | Catalogue des examens |
| LAB-004 | Tarifs |
| LAB-005 | Préparation |
| LAB-006 | Gestion des demandes |
| LAB-007 | Enregistrement des prélèvements |
| LAB-008 | Publication des résultats |
| LAB-009 | Notification |
| LAB-010 | Paiement |
| LAB-011 | Historique |
| LAB-012 | Contrôle des résultats |

### Itération 37 – Imagerie médicale

| Exigence | Libellé |
| --- | --- |
| IMG-001 | Annuaire imagerie |
| IMG-002 | Catalogue |
| IMG-003 | Réservation |
| IMG-004 | Préparation |
| IMG-005 | Gestion des prescriptions |
| IMG-006 | Compte rendu |
| IMG-007 | Images médicales |
| IMG-008 | Historique |
| IMG-009 | Paiement |

### Itération 38 – Pharmacies

| Exigence | Libellé |
| --- | --- |
| PHA-001 | Annuaire pharmacies |
| PHA-002 | Pharmacies de garde |
| PHA-003 | Horaires |
| PHA-004 | Vérification ordonnance |
| PHA-005 | Disponibilité |
| PHA-006 | Réservation |
| PHA-007 | Disponibilité CMU |
| PHA-008 | Historique |
| PHA-009 | Rappel |

### Itération 39 – Assurances, mutuelles et tiers payant

| Exigence | Libellé |
| --- | --- |
| ASS-001 | Annuaire des assureurs |
| ASS-002 | Informations de couverture |
| ASS-003 | Vérification des droits |
| ASS-004 | Estimation du reste à charge |
| ASS-005 | Tiers payant |
| ASS-006 | Demande de prise en charge |
| ASS-007 | Suivi des remboursements |
| ASS-008 | Gestion des justificatifs |
| ASS-009 | Conventionnement |
| CI-011 | Transmission électronique des demandes de prise en charge |
| CI-012 | Suivi des remboursements |

### Itération 40 – Suivi des patients avancé

| Exigence | Libellé |
| --- | --- |
| SPA-001 | Carte médicale numérique |
| SPA-002 | QR code patient |
| SPA-003 | Partage temporaire |
| SPA-004 | Carnet de vaccination avancé |
| SPA-005 | Suivi des enfants |
| SPA-006 | Suivi de grossesse avancé |
| SPA-007 | Suivi du diabète |
| SPA-008 | Suivi de l’hypertension |
| SPA-009 | Rappels de médicaments |
| SPA-010 | Prévention personnalisée |
| SPA-011 | Éducation sanitaire |
| SPA-012 | Recherche de soins à domicile |
| SPA-013 | Assistance aux personnes âgées |
| SPA-014 | Rendez-vous pour entreprise |
| SPA-015 | Historique des dépenses de santé |

### Itération 41 – Outils avancés pour les professionnels

| Exigence | Libellé |
| --- | --- |
| AVP-006 | Préparation de consultation |
| AVP-007 | Gestionnaire de tâches |
| AVP-008 | Campagnes de suivi |
| AVP-009 | Relance automatique |
| AVP-010 | Analyse d’activité |
| AVP-011 | Gestion de remplacements avancée |
| AVP-012 | Gestion des prescriptions récurrentes |

### Itération 44 – Accès sans smartphone et assistance téléphonique

| Exigence | Libellé |
| --- | --- |
| AVP-001 | Assistant téléphonique |
| AVP-002 | Réponse automatique |
| AVP-003 | Prise de rendez-vous automatique |
| GEO-010 | Réservation assistée par USSD |
| GEO-009 | Interface en langues locales |
| COMX-004 | Traduction multilingue |

### Itération 45 – Assistance par intelligence artificielle

| Exigence | Libellé |
| --- | --- |
| IA-001 | Assistant patient |
| IA-002 | Assistant de recherche |
| IA-003 | Assistant de consultation |
| IA-004 | Dictée intelligente |
| IA-005 | Traduction |
| IA-006 | Analyse des dossiers |
| IA-007 | Détection des anomalies |
| IA-008 | Prévision d’activité |
| IA-009 | Détection des rendez-vous à risque |
| IA-010 | Recherche documentaire |
| AVP-004 | Dictée médicale |
| AVP-005 | Modèles intelligents |

### Itération 46 – Soins à domicile et transport sanitaire

| Exigence | Libellé |
| --- | --- |
| ADV-001 | Visite à domicile |
| ADV-002 | Infirmier à domicile |
| ADV-003 | Sage-femme à domicile |
| ADV-004 | Kinésithérapie à domicile |
| ADV-005 | Transport sanitaire |
| ADV-006 | Ambulance |

### Itération 47 – Télésurveillance, objets connectés, suivi post-hospitalisation

| Exigence | Libellé |
| --- | --- |
| ADV-007 | Suivi post-hospitalisation |
| ADV-008 | Télésurveillance |
| ADV-009 | Objets connectés |
| ADV-010 | Dossier familial |

### Itération 48 – Financement des soins

| Exigence | Libellé |
| --- | --- |
| FINX-001 | Assurance complémentaire numérique |
| FINX-002 | Micro-assurance santé |
| FINX-003 | Paiement fractionné |
| FINX-004 | Devis médical |
| FINX-005 | Financement de soins |
| FINX-006 | Budget santé familial |

### Itération 49 – Prévention et santé publique

| Exigence | Libellé |
| --- | --- |
| PREV-001 | Campagnes nationales |
| PREV-002 | Dépistage |
| PREV-003 | Sensibilisation |
| PREV-004 | Rappels vaccinaux |
| PREV-005 | Calendrier sanitaire |
| PREV-006 | Statistiques agrégées |
| PREV-007 | Cartographie sanitaire |

### Itération 50 – Entreprises, ONG et international

| Exigence | Libellé |
| --- | --- |
| COMX-001 | Médecins de la diaspora |
| COMX-002 | Téléconsultation internationale |
| COMX-003 | Deuxième avis international |
| COMX-005 | Compte entreprise |
| COMX-006 | Espace ONG |

## Dépendances externes et conditions

| Itération | Condition | Si elle n'est pas remplie |
| --- | --- | --- |
| 24, 26 | Validation juridique des ordonnances numériques et de la télémédecine (décret 2018-361, loi 2024-240) | Ordonnances imprimées signées à la main ; téléconsultation reportée |
| 26 | LiveKit en production (serveurs SFU et TURN chez l'hébergeur) | Report ; aucune solution de repli tierce (H2, H6) |
| 30 | Avis favorable de l'Ordre des médecins (H4) | Fonctionnalités laissées désactivées ou retirées |
| 31, 39 | Conventions et accès techniques CNAM, assureurs | Couverture déclarative (MVP) maintenue |
| 36 à 39 | Partenariats signés avec laboratoires, centres d'imagerie, pharmacies, assureurs | L'itération démarre avec un premier partenaire pilote |
| 44 | Opérateur USSD et numéro court | Assistance téléphonique humaine seule |
| 45, 47 | Analyse réglementaire « dispositif médical logiciel » | Fonctions limitées à l'aide administrative |
| 50, 51 | Analyse réglementaire pays par pays (UEMOA) | Côte d'Ivoire seule |

## Points de vigilance

- **Les exigences non fonctionnelles** (NFR-001 à 025) ne sont pas affectées à une itération : elles s'appliquent à toutes, avec des jalons explicites dans les itérations de durcissement (19, 32, 42, 51) ; NFR-019 (FHIR) est cadrée en 21 et réalisée en 22 à 25 et 34 à 39.
- **GEO-009 et NFR-025 (langues locales)** : regroupées en 44 ; la traduction des interfaces (Transloco, ressources MAUI) est prête dès le MVP, seules les langues manquent.
- **Version 3, itération 39** : le tiers payant (ASS-005, CI-010) suppose la première intégration CMU (31).
- **Établissements hospitaliers (HOP-001 à 008, MUST)** : placés en version 3 (itération 34) car le cahier les décrit comme un « premier niveau » de parcours hospitalier et que le pilote cible cabinets et cliniques ; à avancer en version 2 si un hôpital rejoint le pilote.
- **La charge de la version 4** est la moins fiable : elle dépend de partenaires et de cadres réglementaires encore inconnus.
