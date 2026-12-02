# Cahier des besoins fonctionnels — Plateforme de santé numérique pour la Côte d’Ivoire

**Méthode de priorisation : MoSCoW**  
**Version :** 1.1 (02/12/2026, voir l’historique en fin de document)  
**Périmètre :** plateforme multiplateforme de santé inspirée des services de Doctolib et adaptée au contexte ivoirien.

---

## 1. Vision générale du produit

L’objectif est de concevoir une plateforme numérique de santé qui facilite l’accès aux soins et centralise les interactions entre les patients, les professionnels de santé, les établissements, les laboratoires, les centres d’imagerie, les pharmacies et les organismes d’assurance maladie.

La plateforme ne doit pas être limitée à la prise de rendez-vous. Elle doit évoluer vers un écosystème de santé numérique couvrant notamment la recherche de soins, la réservation, la téléconsultation, le dossier médical, les prescriptions, les paiements et la coordination entre les acteurs du parcours de soins.

### 1.1. Espaces fonctionnels

| Espace | Utilisateurs principaux | Objectif |
|---|---|---|
| Application Patient | Patients et accompagnants | Rechercher des soins, prendre rendez-vous et gérer les informations de santé personnelles |
| Espace Professionnel | Médecins et autres professionnels de santé | Organiser l’activité, gérer les consultations et suivre les patients |
| Espace Établissement | Cliniques, centres médicaux et hôpitaux | Gérer les activités, les équipes, les agendas et les ressources |
| Espace Partenaires | Laboratoires, pharmacies, assurances et mutuelles | Interagir avec les patients et les professionnels |
| Back-office Administrateur | Équipe d’exploitation de la plateforme | Administrer, superviser et sécuriser l’écosystème |

### 1.2. Plateformes techniques ciblées

| Support | Utilisateurs | Priorité proposée |
|---|---|---|
| Application Android | Patients et professionnels | MUST |
| Application iOS | Patients et professionnels | MUST |
| Application Web responsive | Patients | MUST |
| Portail Web professionnel | Médecins, secrétaires et établissements | MUST |
| Back-office Web | Administrateurs | MUST |
| Interface tablette | Professionnels et établissements | SHOULD |
| Parcours USSD ou téléphonique assisté | Patients sans smartphone ou avec un accès Internet limité | COULD |

**Orientation pour la Côte d’Ivoire :** privilégier une expérience Android légère, une consommation réduite de données mobiles, les notifications SMS et des parcours de réservation assistée. L’accès aux soins ne doit pas dépendre exclusivement de l’installation d’une application ni d’une connexion Internet permanente.

### 1.3. Signification de MoSCoW

- **MUST HAVE** : fonctionnalité indispensable au lancement ou au fonctionnement sûr du produit.
- **SHOULD HAVE** : fonctionnalité importante, fortement recommandée, mais dont l’absence temporaire ne bloque pas nécessairement le lancement.
- **COULD HAVE** : fonctionnalité à valeur ajoutée pouvant être intégrée selon les moyens, les partenariats et les priorités.
- **WON’T HAVE (pour le périmètre initial)** : fonctionnalité explicitement exclue de la première version, mais éventuellement envisageable ultérieurement.

Les priorités de ce document décrivent le périmètre cible. Elles ne signifient pas que toutes les fonctionnalités MUST doivent être livrées dans une seule version : le déploiement est progressif (voir la section 12).

---

# 2. MUST HAVE — Fonctionnalités indispensables

Ce premier niveau constitue le socle du produit. Il doit permettre à un patient de trouver un professionnel, de prendre rendez-vous et d’accéder à ses informations, tandis que le professionnel peut gérer son activité médicale quotidienne.

## 2.1. Espace Patient — Gestion du compte et du profil

| ID | Fonctionnalité | Description |
|---|---|---|
| PAT-001 | Inscription | Création d’un compte à partir d’un numéro de téléphone mobile ou d’une adresse e-mail |
| PAT-002 | Authentification | Connexion sécurisée par téléphone, OTP SMS et mot de passe ou mécanisme biométrique du terminal |
| PAT-003 | Récupération du compte | Récupération de l’accès au compte par téléphone ou e-mail |
| PAT-004 | Profil personnel | Gestion du nom, prénom, date de naissance, sexe, adresse et coordonnées |
| PAT-005 | Identité | Enregistrement des informations de pièce d’identité lorsque nécessaire |
| PAT-006 | Photo de profil | Ajout ou modification de la photo personnelle |
| PAT-007 | Profil médical | Enregistrement du groupe sanguin, des allergies, des maladies chroniques et des antécédents médicaux déclarés |
| PAT-008 | Personnes à charge | Création de profils pour les enfants et les membres de la famille |
| PAT-009 | Représentant légal | Gestion des autorisations des parents ou représentants légaux pour les profils dépendants |
| PAT-010 | Contact d’urgence | Enregistrement d’une personne à contacter en cas d’urgence |
| PAT-011 | Informations CMU | Enregistrement du numéro de carte CMU et des informations d’affiliation |
| PAT-012 | Assurance complémentaire | Enregistrement des informations relatives à une mutuelle ou une assurance privée |
| PAT-013 | Consentements | Gestion du consentement relatif aux données médicales, aux téléconsultations et au partage des dossiers |
| PAT-014 | Historique du compte | Historique des connexions et principales activités du compte |
| PAT-015 | Suppression du compte | Possibilité de demander la fermeture du compte, sous réserve des obligations légales de conservation des données |

## 2.2. Espace Patient — Recherche et annuaire médical

Le moteur de recherche doit constituer l’une des principales portes d’entrée de la plateforme.

| ID | Fonctionnalité | Description |
|---|---|---|
| ANN-001 | Recherche de professionnels | Recherche d’un médecin ou d’un autre professionnel de santé |
| ANN-002 | Recherche par spécialité | Médecine générale, cardiologie, pédiatrie, gynécologie, dermatologie, ophtalmologie, dentisterie, etc. |
| ANN-003 | Recherche d’établissements | Recherche de cliniques, hôpitaux, centres médicaux et maternités |
| ANN-004 | Recherche géographique | Recherche par pays, ville, commune, quartier ou proximité géographique |
| ANN-005 | Géolocalisation | Affichage des professionnels proches de la position du patient, avec son autorisation |
| ANN-006 | Recherche par disponibilité | Affichage des professionnels ayant des créneaux libres |
| ANN-007 | Recherche par tarif | Filtrage par fourchette de prix de consultation |
| ANN-008 | Recherche par couverture | Filtrage des établissements acceptant la CMU, une mutuelle ou une assurance donnée |
| ANN-009 | Recherche par mode de consultation | Présentiel, téléconsultation ou visite à domicile |
| ANN-010 | Recherche par sexe | Possibilité de choisir un praticien homme ou femme |
| ANN-011 | Fiche professionnel | Présentation du profil, de la spécialité, des diplômes, de l’expérience et des coordonnées professionnelles |
| ANN-012 | Fiche établissement | Présentation de l’établissement, des services, des équipements et des professionnels |
| ANN-013 | Horaires | Affichage des horaires d’ouverture et des disponibilités |
| ANN-014 | Tarifs | Consultation des tarifs indicatifs et des éventuels suppléments |
| ANN-015 | Moyens de paiement acceptés | Affichage des moyens de paiement acceptés |
| ANN-016 | Informations pratiques | Adresse, itinéraire, parking, accessibilité et consignes de consultation |
| ANN-017 | Profils vérifiés | Identification visuelle des professionnels et établissements dont les justificatifs ont été validés |
| ANN-018 | Favoris | Ajout de médecins et établissements à une liste de favoris |
| ANN-019 | Avis patients | Publication et consultation d’avis vérifiés, dans le respect du secret médical. **Encadrement (H4)** : avis réservés aux patients ayant honoré un rendez-vous, portant uniquement sur l’accueil, la ponctualité, les explications reçues et les locaux, jamais sur l’acte médical ni sous forme de note globale du praticien ; modération préalable (ADM-013). À confirmer auprès de l’Ordre des médecins. |
| ANN-020 | Partage d’une fiche | Partage d’un profil professionnel avec un proche |

**Règle de contrôle :** un professionnel ne doit pas pouvoir se déclarer médecin ou spécialiste sans vérification de son identité professionnelle, de ses titres, de son autorisation d’exercer et, lorsque cela s’applique, de son inscription ordinale. La procédure de vérification doit être définie avec les autorités et ordres professionnels compétents.

## 2.3. Espace Patient — Prise de rendez-vous

| ID | Fonctionnalité | Description |
|---|---|---|
| RDV-001 | Consultation des disponibilités | Affichage des créneaux libres du professionnel |
| RDV-002 | Prise de rendez-vous en ligne | Réservation d’un créneau disponible |
| RDV-003 | Choix du motif | Sélection du motif de consultation |
| RDV-004 | Type de rendez-vous | Consultation initiale, suivi, contrôle, urgence non vitale, etc. |
| RDV-005 | Choix du lieu | Sélection d’un établissement ou d’un cabinet lorsque le professionnel exerce sur plusieurs sites |
| RDV-006 | Durée du rendez-vous | Gestion automatique de la durée selon le motif |
| RDV-007 | Rendez-vous pour un proche | Prise de rendez-vous pour un enfant ou une personne à charge |
| RDV-008 | Questionnaire préalable | Formulaire permettant au patient de renseigner les informations utiles avant le rendez-vous |
| RDV-009 | Ajout de documents | Transmission de résultats, ordonnances ou examens avant le rendez-vous |
| RDV-010 | Confirmation | Confirmation immédiate de la réservation lorsque le créneau est effectivement garanti |
| RDV-011 | Modification | Modification de la date ou de l’heure selon les règles de l’établissement |
| RDV-012 | Annulation | Annulation avec application des conditions définies par le professionnel |
| RDV-013 | Rappel | Rappels avant la consultation |
| RDV-014 | Historique | Consultation des rendez-vous passés, présents et futurs |
| RDV-015 | Liste d’attente | Inscription sur une liste d’attente lorsqu’aucun créneau n’est disponible |
| RDV-016 | Proposition de créneau libéré | Notification lorsqu’un créneau se libère |
| RDV-017 | Gestion des absences | Signalement d’un rendez-vous manqué |
| RDV-018 | Préparation de consultation | Affichage des documents et consignes à préparer avant le rendez-vous |
| RDV-019 | Ajout au calendrier | Synchronisation avec le calendrier du téléphone |
| RDV-020 | Itinéraire | Redirection vers une application de navigation pour rejoindre le lieu de consultation |
| RDV-021 | Partage du rendez-vous | Envoi des informations du rendez-vous à un proche |
| RDV-022 | Prise de rendez-vous assistée | Enregistrement par le secrétariat d’un rendez-vous pris par téléphone ou sur place |

## 2.4. Espace Patient — Téléconsultation

| ID | Fonctionnalité | Description |
|---|---|---|
| TEL-001 | Réservation à distance | Réservation d’une consultation vidéo |
| TEL-002 | Salle d’attente virtuelle | Accès à une salle d’attente avant la consultation |
| TEL-003 | Identification du patient | Vérification de l’identité du patient |
| TEL-004 | Consentement | Recueil et traçabilité du consentement à la téléconsultation |
| TEL-005 | Visioconférence | Consultation vidéo sécurisée entre patient et professionnel |
| TEL-006 | Mode audio | Possibilité de repli technique vers un échange audio lorsque le cadre médical le permet |
| TEL-007 | Qualité adaptative | Adaptation de la qualité audio et vidéo à la connexion disponible |
| TEL-008 | Partage de documents | Envoi et réception de documents pendant la consultation |
| TEL-009 | Chat sécurisé | Échange de messages textuels pendant la consultation |
| TEL-010 | Notifications | Notification du début et d’un éventuel retard de consultation |
| TEL-011 | Fin de consultation | Clôture de la session par le professionnel |
| TEL-012 | Compte rendu | Mise à disposition du compte rendu médical |
| TEL-013 | Prescription | Mise à disposition des prescriptions produites par le professionnel |
| TEL-014 | Paiement | Règlement de la téléconsultation |
| TEL-015 | Reprogrammation | Reprogrammation en cas d’interruption technique ou d’indisponibilité |
| TEL-016 | Historique | Historique des téléconsultations |

La téléconsultation doit être conçue conformément au cadre ivoirien applicable. Les textes à examiner comprennent notamment la loi n° 2019-677 du 23 juillet 2019, le décret n° 2018-361 du 29 mars 2018, la loi n° 2024-240 portant exercice de la médecine et le Code de déontologie médicale applicable. Leur version en vigueur et leur articulation devront être confirmées par un conseil juridique local avant le lancement.

## 2.5. Espace Patient — Dossier médical personnel

| ID | Fonctionnalité | Description |
|---|---|---|
| DMP-001 | Dossier médical numérique | Centralisation des informations médicales du patient |
| DMP-002 | Historique des consultations | Liste des consultations avec leurs comptes rendus |
| DMP-003 | Antécédents médicaux | Consultation des antécédents personnels et familiaux |
| DMP-004 | Allergies | Consultation des allergies connues |
| DMP-005 | Traitements | Historique des traitements prescrits et traitements déclarés en cours |
| DMP-006 | Ordonnances | Consultation et téléchargement des ordonnances |
| DMP-007 | Résultats de laboratoire | Consultation des résultats d’analyses |
| DMP-008 | Examens d’imagerie | Consultation des comptes rendus et documents d’imagerie |
| DMP-009 | Documents médicaux | Stockage des certificats, comptes rendus, courriers médicaux et autres documents |
| DMP-010 | Vaccination | Historique des vaccinations |
| DMP-011 | Suivi des constantes | Historique du poids, de la taille, de la tension, de la glycémie et autres constantes disponibles |
| DMP-012 | Suivi des maladies chroniques | Suivi du diabète, de l’hypertension et des autres maladies chroniques |
| DMP-013 | Suivi de grossesse | Historique des consultations et examens liés à une grossesse |
| DMP-014 | Partage médical | Partage temporaire et contrôlé du dossier avec un professionnel de santé |
| DMP-015 | Journal d’accès | Consultation de l’historique des accès au dossier médical |
| DMP-016 | Export du dossier | Téléchargement ou export du dossier médical dans un format exploitable |

## 2.6. Espace Patient — Paiement et facturation

| ID | Fonctionnalité | Description |
|---|---|---|
| PAY-001 | Paiement mobile money | Paiement via Orange Money, MTN Mobile Money et Moov Money, selon les contrats et API disponibles |
| PAY-002 | Paiement Wave | Paiement via Wave, sous réserve de contractualisation et de disponibilité technique |
| PAY-003 | Paiement par carte | Paiement par Visa, Mastercard et autres moyens compatibles |
| PAY-004 | Paiement sur place | Possibilité de réserver sans payer en ligne et de régler à l’accueil |
| PAY-005 | Paiement en espèces | Enregistrement du règlement en espèces par le professionnel ou le secrétariat |
| PAY-006 | Paiement anticipé | Possibilité de demander un acompte ou le paiement intégral lors de la réservation |
| PAY-007 | Confirmation du paiement | Confirmation automatique après retour vérifié du prestataire de paiement |
| PAY-008 | Historique des transactions | Consultation de tous les paiements effectués |
| PAY-009 | Factures et reçus | Téléchargement des justificatifs de paiement |
| PAY-010 | Remboursement | Gestion des remboursements selon les règles de l’établissement et du prestataire de paiement |
| PAY-011 | Historique des remboursements | Consultation de l’état des remboursements |
| PAY-012 | Tarification | Affichage du prix avant confirmation de réservation |
| PAY-013 | Paiement pour un proche | Possibilité de payer pour une personne à charge |

Les tarifs doivent être exprimés en franc CFA BCEAO (XOF). Les établissements doivent pouvoir conserver les paiements en espèces et les paiements sur place. Les intégrations de paiement devront être effectuées auprès de prestataires autorisés et contractualisés.

## 2.7. Espace Patient — Communication et notifications

| ID | Fonctionnalité | Description |
|---|---|---|
| COM-001 | Notifications push | Notifications mobiles |
| COM-002 | Notifications SMS | Confirmation, rappel et modification de rendez-vous |
| COM-003 | Notifications e-mail | Envoi des documents et notifications importantes |
| COM-004 | Messagerie patient-professionnel | Échanges sécurisés selon les règles définies par le professionnel |
| COM-005 | Messagerie patient-établissement | Échanges avec le secrétariat |
| COM-006 | Notifications de résultats | Information lorsque de nouveaux résultats sont disponibles |
| COM-007 | Notifications de traitement | Rappels concernant les traitements et prises de médicaments |
| COM-008 | Notifications de suivi | Rappels de consultation de contrôle et de suivi médical |
| COM-009 | Préférences | Choix des canaux et fréquence des notifications non obligatoires |
| COM-010 | Assistance | Accès au support technique et à l’assistance utilisateur |

---

# 3. MUST HAVE — Espace Professionnel de santé

Cet espace constitue l’outil de travail des professionnels. Il ne doit pas se limiter à un calendrier de rendez-vous : il doit couvrir l’organisation du cabinet, la prise en charge médicale et le suivi de la patientèle.

## 3.1. Gestion du compte professionnel

| ID | Fonctionnalité | Description |
|---|---|---|
| PRO-001 | Création du compte | Inscription d’un professionnel de santé |
| PRO-002 | Vérification professionnelle | Vérification des titres, diplômes, spécialités et autorisations nécessaires |
| PRO-003 | Profil professionnel | Gestion de la biographie et des informations professionnelles |
| PRO-004 | Gestion des spécialités | Déclaration des spécialités effectivement autorisées |
| PRO-005 | Gestion des lieux d’exercice | Déclaration de plusieurs cabinets ou établissements |
| PRO-006 | Gestion des tarifs | Paramétrage des tarifs de consultation et autres prestations |
| PRO-007 | Gestion des actes | Définition des différents motifs et actes proposés |
| PRO-008 | Gestion des disponibilités | Paramétrage des heures de consultation |
| PRO-009 | Gestion des absences | Congés, formations, indisponibilités et remplacements |
| PRO-010 | Gestion des remplaçants | Attribution temporaire d’un agenda à un remplaçant autorisé |

## 3.2. Gestion de l’agenda médical

| ID | Fonctionnalité | Description |
|---|---|---|
| AGE-001 | Agenda journalier | Visualisation des rendez-vous de la journée |
| AGE-002 | Agenda hebdomadaire | Visualisation des rendez-vous de la semaine |
| AGE-003 | Agenda mensuel | Vue mensuelle des consultations |
| AGE-004 | Multi-agendas | Gestion de plusieurs praticiens ou lieux de consultation |
| AGE-005 | Création manuelle | Ajout manuel d’un rendez-vous |
| AGE-006 | Modification | Modification d’un rendez-vous |
| AGE-007 | Annulation | Annulation par le professionnel ou son équipe |
| AGE-008 | Blocage de créneaux | Réservation de créneaux non accessibles à la réservation en ligne |
| AGE-009 | Gestion des durées | Durée configurable selon le motif |
| AGE-010 | Gestion des récurrences | Création de plages horaires répétitives |
| AGE-011 | Gestion des urgences | Créneaux réservés aux demandes prioritaires, selon les règles du cabinet |
| AGE-012 | Liste d’attente | Visualisation des patients en attente |
| AGE-013 | Retards | Signalement et gestion des retards |
| AGE-014 | Statuts | En attente, confirmé, arrivé, en consultation, terminé, annulé, absent |
| AGE-015 | Synchronisation | Synchronisation des modifications avec les agendas et applications connectés |

## 3.3. Gestion des patients

| ID | Fonctionnalité | Description |
|---|---|---|
| PATPRO-001 | Base patients | Répertoire des patients du professionnel |
| PATPRO-002 | Recherche | Recherche par nom, prénom, téléphone ou identifiant interne |
| PATPRO-003 | Création du patient | Création d’un dossier patient depuis le cabinet |
| PATPRO-004 | Détection des doublons | Détection des dossiers susceptibles de correspondre au même patient |
| PATPRO-005 | Fusion de dossiers | Fusion contrôlée de dossiers en doublon, avec traçabilité |
| PATPRO-006 | Historique patient | Consultation des précédentes consultations |
| PATPRO-007 | Antécédents | Accès aux informations médicales pertinentes selon les droits |
| PATPRO-008 | Allergies | Consultation des allergies déclarées ou documentées |
| PATPRO-009 | Documents | Ajout et consultation des documents médicaux |
| PATPRO-010 | Recherche multicritère | Recherche selon l’âge, la date de consultation, le motif et autres critères autorisés |
| PATPRO-011 | Export | Export des dossiers selon les droits et règles applicables |

## 3.4. Gestion des consultations

| ID | Fonctionnalité | Description |
|---|---|---|
| CON-001 | Ouverture de consultation | Démarrage d’une consultation à partir de l’agenda |
| CON-002 | Motif | Enregistrement du motif de consultation |
| CON-003 | Anamnèse | Saisie des symptômes et informations communiquées par le patient |
| CON-004 | Examen clinique | Saisie des observations et résultats de l’examen |
| CON-005 | Constantes | Enregistrement des constantes physiologiques |
| CON-006 | Diagnostic | Enregistrement du diagnostic par le praticien |
| CON-007 | Notes médicales | Rédaction des observations |
| CON-008 | Modèles | Utilisation de modèles personnalisés selon les spécialités |
| CON-009 | Documents joints | Ajout de photographies, fichiers et documents médicaux |
| CON-010 | Compte rendu | Génération d’un compte rendu de consultation |
| CON-011 | Historique des modifications | Traçabilité des modifications du compte rendu |
| CON-012 | Clôture | Validation et clôture de la consultation |
| CON-013 | Suivi | Programmation d’un rendez-vous de contrôle |

## 3.5. Ordonnances et prescriptions

| ID | Fonctionnalité | Description |
|---|---|---|
| ORD-001 | Prescription médicamenteuse | Création d’une ordonnance |
| ORD-002 | Catalogue médicaments | Recherche des médicaments dans un référentiel validé |
| ORD-003 | Posologie | Saisie des doses, fréquences et durées |
| ORD-004 | Renouvellement | Gestion des renouvellements autorisés |
| ORD-005 | Prescription d’examens | Prescription d’analyses biologiques et d’examens médicaux |
| ORD-006 | Prescription d’imagerie | Prescription de radiographie, échographie, scanner et autres examens |
| ORD-007 | Prescription de soins | Prescription de soins infirmiers, kinésithérapie ou autres soins paramédicaux |
| ORD-008 | Partage au patient | Transmission de l’ordonnance au dossier patient |
| ORD-009 | Génération PDF | Génération d’une ordonnance téléchargeable et imprimable |
| ORD-010 | Signature | Signature par le professionnel selon les exigences juridiques applicables |
| ORD-011 | Vérification | Identifiant ou QR code permettant de vérifier l’authenticité du document |
| ORD-012 | Historique | Historique des prescriptions établies |

## 3.6. Gestion administrative et financière du cabinet

| ID | Fonctionnalité | Description |
|---|---|---|
| FIN-001 | Gestion des honoraires | Paramétrage des honoraires |
| FIN-002 | Facturation | Génération d’une facture après consultation |
| FIN-003 | Encaissement | Enregistrement des paiements |
| FIN-004 | Paiement mobile | Suivi des règlements reçus par mobile money |
| FIN-005 | Gestion des espèces | Enregistrement des paiements en espèces |
| FIN-006 | Impayés | Suivi des factures non réglées |
| FIN-007 | Acomptes | Gestion des avances et soldes à payer |
| FIN-008 | Historique financier | Historique des règlements et factures |
| FIN-009 | Clôture journalière | Synthèse des recettes de la journée |
| FIN-010 | Statistiques | Chiffre d’affaires, honoraires et nombre de consultations |
| FIN-011 | Export comptable | Export des données financières |
| FIN-012 | Gestion des remboursements | Traitement des demandes de remboursement |

## 3.7. Organisation du cabinet et secrétariat

| ID | Fonctionnalité | Description |
|---|---|---|
| SEC-001 | Gestion des utilisateurs | Création de comptes secrétaires et assistants |
| SEC-002 | Gestion des rôles | Attribution de droits par fonction |
| SEC-003 | Gestion des appels | Enregistrement des demandes téléphoniques |
| SEC-004 | Prise de rendez-vous | Réservation pour le compte d’un patient |
| SEC-005 | Gestion des arrivées | Enregistrement des patients à leur arrivée |
| SEC-006 | Gestion des files d’attente | Visualisation des patients en attente |
| SEC-007 | Gestion des tâches | Attribution de tâches aux collaborateurs |
| SEC-008 | Gestion des documents | Gestion des documents administratifs |
| SEC-009 | Gestion des consignes | Configuration des consignes à transmettre aux patients |
| SEC-010 | Historique des opérations | Traçabilité des actions du personnel |

---

# 4. MUST HAVE — Espace Établissement de santé

Il doit être possible de gérer aussi bien un petit cabinet médical qu’un centre de santé comportant plusieurs spécialités.

| ID | Fonctionnalité | Description |
|---|---|---|
| ETA-001 | Création établissement | Enregistrement d’une clinique ou d’un centre de santé |
| ETA-002 | Vérification administrative | Contrôle des documents, autorisations et informations officielles |
| ETA-003 | Gestion des établissements | Gestion d’une ou plusieurs structures |
| ETA-004 | Gestion des services | Médecine générale, pédiatrie, maternité, chirurgie, laboratoire, etc. |
| ETA-005 | Gestion des praticiens | Affectation des médecins aux services |
| ETA-006 | Gestion des agendas | Consolidation des agendas des professionnels |
| ETA-007 | Gestion des salles | Affectation des salles de consultation |
| ETA-008 | Gestion des équipements | Gestion des ressources nécessaires à certains actes |
| ETA-009 | Gestion des créneaux | Paramétrage des disponibilités de chaque service |
| ETA-010 | Gestion des tarifs | Paramétrage des tarifs par service et par professionnel |
| ETA-011 | Gestion des secrétariats | Gestion du personnel administratif |
| ETA-012 | Accueil patient | Enregistrement des patients à leur arrivée |
| ETA-013 | File d’attente | Gestion des patients en attente par service |
| ETA-014 | Gestion des rendez-vous | Vue consolidée des rendez-vous de l’établissement |
| ETA-015 | Statistiques | Nombre de consultations, fréquentation et taux d’occupation |
| ETA-016 | Facturation | Gestion des règlements par patient et par service |
| ETA-017 | Gestion des remboursements | Gestion des remboursements et paiements à régulariser |
| ETA-018 | Gestion des conventions | Paramétrage des organismes et assurances partenaires |
| ETA-019 | Gestion CMU | Identification des prestations et services concernés par la CMU |
| ETA-020 | Gestion des réclamations | Enregistrement et suivi des réclamations patients |
| ETA-021 | Gestion des événements | Fermetures exceptionnelles, campagnes de dépistage et journées de soins |
| ETA-022 | Rapports d’activité | Génération des rapports d’activité de l’établissement |

## 4.1. Fonctionnalités spécifiques aux établissements hospitaliers

| ID | Fonctionnalité | Description |
|---|---|---|
| HOP-001 | Annuaire des services | Organisation des différents services hospitaliers |
| HOP-002 | Rendez-vous spécialisés | Gestion des consultations dans les différents services |
| HOP-003 | Admission | Enregistrement administratif des patients admis |
| HOP-004 | Consultations externes | Gestion du parcours des patients ambulatoires |
| HOP-005 | Orientation interne | Orientation d’un patient vers un autre service hospitalier |
| HOP-006 | Sortie | Enregistrement de la sortie et mise à disposition du compte rendu |
| HOP-007 | Statistiques hospitalières | Rapports sur la fréquentation et l’activité |
| HOP-008 | Ressources | Planification de ressources médicales et paramédicales |

Ces fonctions couvrent un premier niveau de gestion des parcours et des consultations. Elles ne constituent pas encore un système hospitalier complet de gestion des lits, des blocs opératoires et des stocks.

---

# 5. MUST HAVE — Back-office Administrateur de la plateforme

Le back-office est indispensable au fonctionnement de l’écosystème.

| ID | Fonctionnalité | Description |
|---|---|---|
| ADM-001 | Tableau de bord général | Vue globale de l’activité de la plateforme |
| ADM-002 | Gestion des patients | Recherche et assistance administrative sur les comptes patients |
| ADM-003 | Gestion des professionnels | Validation, suspension et gestion des comptes professionnels |
| ADM-004 | Gestion des établissements | Validation et gestion des établissements de santé |
| ADM-005 | Gestion des spécialités | Paramétrage du catalogue des spécialités |
| ADM-006 | Gestion des référentiels | Gestion des villes, communes et quartiers |
| ADM-007 | Gestion des rôles | Création et gestion des profils d’accès |
| ADM-008 | Gestion des habilitations | Attribution des permissions aux utilisateurs internes |
| ADM-009 | Gestion des paiements | Suivi des transactions et des commissions |
| ADM-010 | Gestion des abonnements | Gestion des abonnements professionnels et établissements |
| ADM-011 | Gestion des tarifs | Gestion des commissions et des frais de services |
| ADM-012 | Gestion des remboursements | Suivi des opérations financières |
| ADM-013 | Modération des avis | Modération des commentaires et signalements |
| ADM-014 | Gestion des réclamations | Suivi des demandes utilisateurs |
| ADM-015 | Support utilisateur | Gestion des tickets de support |
| ADM-016 | Notifications globales | Envoi de communications aux utilisateurs |
| ADM-017 | Gestion du contenu | Administration des pages publiques et actualités |
| ADM-018 | Gestion des campagnes | Gestion des campagnes de sensibilisation |
| ADM-019 | Statistiques | Indicateurs d’activité globale |
| ADM-020 | Journal d’audit | Traçabilité des actions administratives sensibles |
| ADM-021 | Détection des fraudes | Identification des comptes et comportements suspects |
| ADM-022 | Gestion des incidents | Enregistrement et suivi des incidents techniques |
| ADM-023 | Paramétrage général | Gestion des paramètres de la plateforme |
| ADM-024 | Gestion des partenaires | Gestion des prestataires et intégrations externes |

---

# 6. SHOULD HAVE — Fonctionnalités fortement recommandées

Ces fonctionnalités ne sont pas strictement indispensables au premier lancement, mais elles permettront d’atteindre un niveau de service comparable aux plateformes de santé avancées.

## 6.1. Fonctionnalités patients avancées

| ID | Fonctionnalité | Description |
|---|---|---|
| SPA-001 | Carte médicale numérique | Accès rapide aux informations médicales essentielles |
| SPA-002 | QR code patient | Identification rapide du dossier avec autorisation |
| SPA-003 | Partage temporaire | Génération d’un accès temporaire au dossier médical |
| SPA-004 | Carnet de vaccination avancé | Suivi des échéances vaccinales |
| SPA-005 | Suivi des enfants | Courbes de croissance, vaccinations et consultations pédiatriques |
| SPA-006 | Suivi de grossesse avancé | Calendrier des consultations et examens de grossesse |
| SPA-007 | Suivi du diabète | Enregistrement régulier des valeurs de glycémie |
| SPA-008 | Suivi de l’hypertension | Suivi des valeurs de tension artérielle |
| SPA-009 | Rappels de médicaments | Notifications relatives aux traitements |
| SPA-010 | Prévention personnalisée | Recommandations de dépistage et de prévention validées médicalement |
| SPA-011 | Éducation sanitaire | Publications et contenus pédagogiques |
| SPA-012 | Recherche de soins à domicile | Recherche de professionnels proposant des visites à domicile |
| SPA-013 | Assistance aux personnes âgées | Gestion facilitée des rendez-vous et dossiers d’un proche |
| SPA-014 | Rendez-vous pour entreprise | Gestion de rendez-vous dans le cadre d’une politique de santé au travail |
| SPA-015 | Historique des dépenses de santé | Consolidation des dépenses et justificatifs |

## 6.2. Coopération entre professionnels de santé

| ID | Fonctionnalité | Description |
|---|---|---|
| COO-001 | Annuaire professionnel | Recherche de confrères par spécialité et localisation |
| COO-002 | Messagerie sécurisée | Communication professionnelle entre soignants |
| COO-003 | Adressage patient | Orientation d’un patient vers un confrère |
| COO-004 | Lettre d’adressage | Création et transmission d’un courrier médical |
| COO-005 | Partage de dossier | Partage sécurisé d’informations médicales pertinentes |
| COO-006 | Demande d’avis médical | Sollicitation d’un avis spécialisé |
| COO-007 | Téléexpertise | Échange à distance entre professionnels sur un dossier patient |
| COO-008 | Gestion de cas | Collaboration entre plusieurs professionnels autour d’un patient |
| COO-009 | Réseau de professionnels | Constitution de réseaux médicaux et paramédicaux |
| COO-010 | Historique des échanges | Traçabilité des échanges professionnels |
| COO-011 | Répertoire des spécialistes | Identification de spécialistes pouvant recevoir un patient |
| COO-012 | Réorientation | Réorientation vers un autre professionnel lorsqu’un créneau ou une compétence manque |

## 6.3. Fonctionnalités avancées pour les professionnels

| ID | Fonctionnalité | Description |
|---|---|---|
| AVP-001 | Assistant téléphonique | Assistance automatisée à la gestion des appels |
| AVP-002 | Réponse automatique | Réponse aux questions administratives fréquentes |
| AVP-003 | Prise de rendez-vous automatique | Possibilité de réserver par téléphone avec un assistant conversationnel |
| AVP-004 | Dictée médicale | Transcription vocale des notes médicales |
| AVP-005 | Modèles intelligents | Suggestions de modèles de compte rendu selon la spécialité |
| AVP-006 | Préparation de consultation | Résumé des informations pertinentes avant le rendez-vous |
| AVP-007 | Gestionnaire de tâches | Gestion des tâches médicales et administratives |
| AVP-008 | Campagnes de suivi | Envoi de rappels aux patients nécessitant un suivi |
| AVP-009 | Relance automatique | Relance des patients n’ayant pas honoré un rendez-vous |
| AVP-010 | Analyse d’activité | Étude de la fréquentation et de l’activité du cabinet |
| AVP-011 | Gestion de remplacements avancée | Recherche et organisation des remplacements |
| AVP-012 | Gestion des prescriptions récurrentes | Préparation de renouvellements selon les règles métier |

## 6.4. Laboratoires d’analyses médicales

| ID | Fonctionnalité | Description |
|---|---|---|
| LAB-001 | Annuaire laboratoire | Recherche des laboratoires disponibles |
| LAB-002 | Prise de rendez-vous | Réservation d’un créneau de prélèvement |
| LAB-003 | Catalogue des examens | Consultation des examens disponibles |
| LAB-004 | Tarifs | Affichage des tarifs des examens |
| LAB-005 | Préparation | Transmission des consignes avant prélèvement |
| LAB-006 | Gestion des demandes | Réception des prescriptions médicales |
| LAB-007 | Enregistrement des prélèvements | Suivi des prélèvements réalisés |
| LAB-008 | Publication des résultats | Mise à disposition sécurisée des résultats |
| LAB-009 | Notification | Information du patient et du prescripteur de la disponibilité des résultats |
| LAB-010 | Paiement | Paiement des analyses |
| LAB-011 | Historique | Historique des analyses réalisées |
| LAB-012 | Contrôle des résultats | Validation des résultats par les personnes habilitées |

## 6.5. Centres d’imagerie médicale

| ID | Fonctionnalité | Description |
|---|---|---|
| IMG-001 | Annuaire imagerie | Recherche de centres d’imagerie |
| IMG-002 | Catalogue | Radiographie, échographie, scanner, IRM et autres examens |
| IMG-003 | Réservation | Réservation d’un examen |
| IMG-004 | Préparation | Consignes spécifiques avant l’examen |
| IMG-005 | Gestion des prescriptions | Réception et traitement des demandes |
| IMG-006 | Compte rendu | Mise à disposition des comptes rendus |
| IMG-007 | Images médicales | Accès aux images et téléchargement lorsque possible |
| IMG-008 | Historique | Consultation des examens précédents |
| IMG-009 | Paiement | Règlement des examens |

## 6.6. Pharmacies et médicaments

| ID | Fonctionnalité | Description |
|---|---|---|
| PHA-001 | Annuaire pharmacies | Recherche des pharmacies géographiquement proches |
| PHA-002 | Pharmacies de garde | Recherche des pharmacies de garde |
| PHA-003 | Horaires | Affichage des heures d’ouverture |
| PHA-004 | Vérification ordonnance | Présentation d’une ordonnance à une pharmacie partenaire |
| PHA-005 | Disponibilité | Consultation des disponibilités de médicaments déclarées par les pharmacies |
| PHA-006 | Réservation | Demande de réservation d’un médicament prescrit |
| PHA-007 | Disponibilité CMU | Identification des médicaments couverts et des pharmacies conventionnées, sous réserve d’une source de référence à jour |
| PHA-008 | Historique | Consultation des médicaments délivrés et documents associés, avec autorisation |
| PHA-009 | Rappel | Rappels de renouvellement ou de prise de médicaments |

## 6.7. Assurance maladie et mutuelles

| ID | Fonctionnalité | Description |
|---|---|---|
| ASS-001 | Annuaire des assureurs | Référencement des assurances et mutuelles partenaires |
| ASS-002 | Informations de couverture | Consultation des garanties déclarées |
| ASS-003 | Vérification des droits | Vérification de l’éligibilité via les interfaces autorisées |
| ASS-004 | Estimation du reste à charge | Estimation de la part non couverte |
| ASS-005 | Tiers payant | Gestion des paiements pris en charge par un organisme |
| ASS-006 | Demande de prise en charge | Transmission d’une demande à un assureur partenaire |
| ASS-007 | Suivi des remboursements | Suivi des remboursements et dossiers en cours |
| ASS-008 | Gestion des justificatifs | Stockage des factures et pièces justificatives |
| ASS-009 | Conventionnement | Gestion des établissements conventionnés |

## 6.8. Gestion commerciale et développement de la plateforme

| ID | Fonctionnalité | Description |
|---|---|---|
| BIZ-001 | Abonnements professionnels | Plusieurs offres d’abonnement pour les médecins |
| BIZ-002 | Abonnements établissements | Offres adaptées aux cliniques et centres médicaux |
| BIZ-003 | Gestion des commissions | Commission sur les prestations ou les réservations selon le contrat |
| BIZ-004 | Facturation périodique | Facturation mensuelle ou annuelle des abonnements |
| BIZ-005 | Codes promotionnels | Réductions et opérations commerciales |
| BIZ-006 | Programme de fidélité | Avantages et récompenses non médicaux |
| BIZ-007 | Tableau de bord professionnel | Analyse de visibilité et de fréquentation |
| BIZ-008 | Gestion des campagnes | Promotion de services et événements de prévention, sans ciblage publicitaire fondé sur les données médicales |
| BIZ-009 | Référencement professionnel | Options de visibilité clairement identifiées comme telles. **Encadrement (H4)** : mention « Sponsorisé » visible sur chaque résultat concerné, jamais mêlée au tri par pertinence ou par disponibilité ; aucune promesse de qualité médicale. À confirmer auprès de l’Ordre des médecins. |

---

# 7. COULD HAVE — Fonctionnalités innovantes et évolutions

Ces fonctionnalités pourraient faire de la plateforme un acteur particulièrement complet de la santé numérique en Afrique de l’Ouest.

## 7.1. Intelligence artificielle

| ID | Fonctionnalité | Description |
|---|---|---|
| IA-001 | Assistant patient | Aide administrative permettant d’orienter le patient vers le bon type de professionnel |
| IA-002 | Assistant de recherche | Recherche médicale simplifiée à partir de questions en langage naturel |
| IA-003 | Assistant de consultation | Aide à la rédaction de comptes rendus |
| IA-004 | Dictée intelligente | Conversion des notes vocales en compte rendu structuré |
| IA-005 | Traduction | Traduction des échanges en langues locales |
| IA-006 | Analyse des dossiers | Extraction d’informations utiles des documents médicaux |
| IA-007 | Détection des anomalies | Signalement de valeurs biologiques hors intervalles de référence, sous contrôle médical |
| IA-008 | Prévision d’activité | Prévision de la fréquentation et des besoins en personnel |
| IA-009 | Détection des rendez-vous à risque | Identification des patients susceptibles de ne pas se présenter |
| IA-010 | Recherche documentaire | Assistance aux professionnels dans la recherche documentaire médicale |

Les fonctions d’IA doivent rester des outils d’assistance. Elles ne doivent pas poser automatiquement un diagnostic ni remplacer la décision d’un professionnel de santé. Toute fonction pouvant relever d’un dispositif médical logiciel doit faire l’objet d’une analyse réglementaire spécifique.

## 7.2. Services de santé avancés

| ID | Fonctionnalité | Description |
|---|---|---|
| ADV-001 | Visite à domicile | Réservation de soins ou consultations à domicile |
| ADV-002 | Infirmier à domicile | Recherche et réservation d’infirmiers |
| ADV-003 | Sage-femme à domicile | Réservation de prestations compatibles avec les compétences et autorisations applicables |
| ADV-004 | Kinésithérapie à domicile | Réservation de séances de rééducation |
| ADV-005 | Transport sanitaire | Recherche d’un transport sanitaire adapté |
| ADV-006 | Ambulance | Demande de transport médicalisé auprès d’un partenaire habilité |
| ADV-007 | Suivi post-hospitalisation | Accompagnement numérique après une hospitalisation |
| ADV-008 | Télésurveillance | Suivi à distance de certaines constantes médicales |
| ADV-009 | Objets connectés | Connexion de tensiomètres, balances et glucomètres compatibles |
| ADV-010 | Dossier familial | Historique médical consolidé des membres d’une famille, avec gestion distincte des autorisations |

## 7.3. Assurance et financement des soins

| ID | Fonctionnalité | Description |
|---|---|---|
| FINX-001 | Assurance complémentaire numérique | Souscription auprès d’assureurs partenaires |
| FINX-002 | Micro-assurance santé | Offre de couverture santé via des partenaires habilités |
| FINX-003 | Paiement fractionné | Paiement échelonné auprès de partenaires financiers, si autorisé |
| FINX-004 | Devis médical | Génération de devis pour des prestations programmées |
| FINX-005 | Financement de soins | Mise en relation avec des partenaires de financement |
| FINX-006 | Budget santé familial | Suivi du budget médical familial |

## 7.4. Services de prévention et santé publique

| ID | Fonctionnalité | Description |
|---|---|---|
| PREV-001 | Campagnes nationales | Publication de campagnes de prévention |
| PREV-002 | Dépistage | Réservation de journées de dépistage |
| PREV-003 | Sensibilisation | Contenu relatif au paludisme, à l’hypertension, au diabète et à d’autres enjeux sanitaires |
| PREV-004 | Rappels vaccinaux | Notifications des échéances vaccinales |
| PREV-005 | Calendrier sanitaire | Publication du calendrier des campagnes de santé publique |
| PREV-006 | Statistiques agrégées | Indicateurs anonymisés à destination des acteurs autorisés |
| PREV-007 | Cartographie sanitaire | Cartographie des services et structures de santé |

## 7.5. Fonctionnalités communautaires et internationales

| ID | Fonctionnalité | Description |
|---|---|---|
| COMX-001 | Médecins de la diaspora | Recherche de professionnels autorisés à exercer dans le cadre prévu |
| COMX-002 | Téléconsultation internationale | Téléconsultation transfrontalière lorsque légalement autorisée |
| COMX-003 | Deuxième avis international | Mise en relation avec des spécialistes partenaires |
| COMX-004 | Traduction multilingue | Prise en charge progressive de langues locales |
| COMX-005 | Compte entreprise | Gestion de la santé des collaborateurs |
| COMX-006 | Espace ONG | Gestion des campagnes de santé des organisations partenaires |

---

# 8. WON’T HAVE — Hors périmètre du lancement initial

Il est important de préciser ce que le produit ne cherchera pas à faire dans sa première version. Cela évitera de transformer le projet en un système hospitalier, bancaire et pharmaceutique complet dès le départ.

| ID | Fonctionnalité exclue | Justification |
|---|---|---|
| WNT-001 | Diagnostic médical autonome par IA | La plateforme ne se substitue pas au médecin |
| WNT-002 | Prescription automatique sans validation médicale | La décision thérapeutique relève d’un professionnel habilité |
| WNT-003 | Fabrication ou distribution de médicaments | Activité réglementée distincte de la mise en relation |
| WNT-004 | Gestion complète des stocks pharmaceutiques | À confier à un logiciel métier ou partenaire spécialisé |
| WNT-005 | Gestion intégrale de la comptabilité hospitalière | Hors du périmètre du premier logiciel de gestion des parcours |
| WNT-006 | Gestion complète des blocs opératoires | Fonctionnalité hospitalière complexe à traiter ultérieurement |
| WNT-007 | Gestion complète des ressources humaines hospitalières | À confier à un système RH spécialisé |
| WNT-008 | Gestion bancaire et émission de monnaie électronique | Les paiements passent par des prestataires autorisés |
| WNT-009 | Vente de médicaments sans cadre pharmaceutique adapté | Respect de la réglementation pharmaceutique |
| WNT-010 | Publicité exploitant les données médicales | Incompatible avec le principe de confidentialité des données de santé |

---

# 9. Spécificités indispensables du marché ivoirien

Les caractéristiques suivantes doivent être traitées comme des exigences transversales. Elles différencient une simple copie de Doctolib d’une solution réellement adaptée à la Côte d’Ivoire.

## 9.1. Intégration de la Couverture Maladie Universelle (CMU)

La CMU doit être un élément central du parcours patient. Le panier de soins, les conditions d’affiliation, les règles de prise en charge, les établissements conventionnés et les éventuels restes à charge doivent être représentés dans la plateforme à partir de référentiels officiels et actualisés.

| ID | Fonctionnalité | Priorité |
|---|---|---|
| CI-001 | Enregistrement du numéro CMU | MUST |
| CI-002 | Enregistrement des ayants droit | MUST |
| CI-003 | Consultation des informations CMU | MUST |
| CI-004 | Affichage du statut de couverture | SHOULD |
| CI-005 | Vérification automatique des droits auprès de la CNAM | SHOULD |
| CI-006 | Référencement des établissements conventionnés | MUST |
| CI-007 | Référencement des pharmacies agréées | SHOULD |
| CI-008 | Affichage des prestations couvertes | MUST |
| CI-009 | Calcul du ticket modérateur | SHOULD |
| CI-010 | Gestion du tiers payant | SHOULD |
| CI-011 | Transmission électronique des demandes de prise en charge | COULD |
| CI-012 | Suivi des remboursements | COULD |

**Point d’attention :** la vérification automatique des droits, la facturation CMU et la télétransmission ne doivent pas être considérées comme disponibles par défaut. Elles nécessitent des conventions, des accès techniques et des validations auprès des organismes compétents, notamment la CNAM.

## 9.2. Adaptation aux moyens de paiement ivoiriens

Moyens de paiement à étudier et à intégrer selon les contrats et interfaces effectivement disponibles :

- Orange Money ;
- MTN Mobile Money ;
- Moov Money ;
- Wave ;
- cartes Visa et Mastercard ;
- espèces et paiement directement auprès de l’établissement.

La plateforme doit utiliser une architecture de paiement extensible permettant d’ajouter ou de remplacer un prestataire sans modifier les parcours métier. Les statuts de transaction, les notifications de paiement et les rapprochements doivent s’appuyer sur des preuves vérifiées côté serveur, et non uniquement sur le retour affiché par l’application mobile.

## 9.3. Adaptation à la géographie et aux usages

| ID | Exigence | Priorité |
|---|---|---|
| GEO-001 | Recherche par ville, commune et quartier | MUST |
| GEO-002 | Gestion des adresses avec points de repère | MUST |
| GEO-003 | Cartographie des établissements | MUST |
| GEO-004 | Interface en français | MUST |
| GEO-005 | Optimisation pour les connexions 3G/4G instables | MUST |
| GEO-006 | Notifications SMS | MUST |
| GEO-007 | Compatibilité avec les smartphones Android d’entrée de gamme | MUST |
| GEO-008 | Assistance téléphonique | SHOULD |
| GEO-009 | Interface en langues locales | COULD |
| GEO-010 | Réservation assistée par USSD | COULD |
| GEO-011 | Synchronisation différée des informations non transactionnelles | SHOULD |
| GEO-012 | Mode dégradé pour la saisie locale de certaines informations professionnelles | SHOULD |

Une réservation ne doit jamais être présentée comme confirmée lorsque sa disponibilité n’a pas été vérifiée sur le serveur. En revanche, la saisie locale et les opérations compatibles avec un fonctionnement différé peuvent être synchronisées ultérieurement, avec des règles explicites de résolution des conflits.

---

# 10. Exigences non fonctionnelles

Une plateforme de santé manipule des informations sensibles. Les exigences techniques, de sécurité, de disponibilité et de conformité doivent donc être intégrées dès la conception.

| ID | Exigence | Priorité |
|---|---|---|
| NFR-001 | Architecture multiplateforme | MUST |
| NFR-002 | API centralisée pour toutes les applications | MUST |
| NFR-003 | Authentification sécurisée | MUST |
| NFR-004 | Gestion des rôles et permissions | MUST |
| NFR-005 | Chiffrement des communications | MUST |
| NFR-006 | Chiffrement des données médicales stockées | MUST |
| NFR-007 | Journalisation des accès aux dossiers médicaux | MUST |
| NFR-008 | Traçabilité des modifications médicales | MUST |
| NFR-009 | Sauvegardes automatiques | MUST |
| NFR-010 | Plan de reprise après sinistre | MUST |
| NFR-011 | Disponibilité élevée | MUST |
| NFR-012 | Optimisation de la consommation de données mobiles | MUST |
| NFR-013 | Protection contre les accès non autorisés | MUST |
| NFR-014 | Gestion des sessions et des appareils de confiance | MUST |
| NFR-015 | Supervision et alertes techniques | MUST |
| NFR-016 | Architecture évolutive | MUST |
| NFR-017 | API documentées | SHOULD |
| NFR-018 | Interopérabilité avec des logiciels médicaux tiers | SHOULD |
| NFR-019 | Compatibilité avec HL7 FHIR | SHOULD |
| NFR-020 | Authentification multifacteur pour les comptes sensibles | SHOULD |
| NFR-021 | Tests de sécurité réguliers | MUST |
| NFR-022 | Gestion des incidents de sécurité | MUST |
| NFR-023 | Export de données dans des formats standards | SHOULD |
| NFR-024 | Supervision des paiements et rapprochement financier | MUST |
| NFR-025 | Support multilingue | COULD |

## 10.1. Conformité réglementaire

Le socle de conformité devra notamment examiner :

- la loi ivoirienne n° 2013-450 du 19 juin 2013 relative à la protection des données à caractère personnel ;
- la loi n° 2019-677 du 23 juillet 2019 portant orientation de la politique de santé publique ;
- la loi n° 2024-240 portant exercice de la médecine ;
- le décret n° 2018-361 du 29 mars 2018 portant réglementation de la télémédecine ;
- le Code de déontologie médicale applicable, ainsi que ses textes d’adoption et d’entrée en vigueur.

Cette liste constitue un point de départ et non un avis juridique exhaustif. Les textes en vigueur, leurs éventuelles modifications et les exigences sectorielles doivent être confirmés auprès de conseils juridiques locaux et des autorités compétentes avant la mise en production.

Mesures à prévoir :

1. Registre des traitements de données personnelles.
2. Cartographie des données collectées, utilisées, partagées et conservées.
3. Gestion explicite des consentements et des autres bases juridiques applicables.
4. Politique de conservation, d’archivage et de suppression des données.
5. Gestion des droits d’accès, de rectification et des autres droits des personnes concernées.
6. Étude des conditions d’hébergement et des transferts éventuels de données hors de Côte d’Ivoire.
7. Procédure de déclaration et de traitement des incidents de sécurité.
8. Séparation logique et contrôle d’accès strict entre données administratives et données médicales.
9. Traçabilité des accès aux dossiers et des actions des utilisateurs habilités.
10. Validation réglementaire des parcours de téléconsultation et des documents médicaux numériques.

---

# 11. Synthèse de la priorisation MoSCoW

| Domaine | Priorité principale | Éléments à retenir |
|---|---|---|
| Gestion des patients | MUST | Comptes, profils, personnes à charge, consentements |
| Annuaire médical | MUST | Recherche, filtres, profils et vérification des professionnels |
| Prise de rendez-vous | MUST | Disponibilités, réservation, annulation et rappels |
| Agenda professionnel | MUST | Gestion des créneaux, absences et rendez-vous |
| Gestion de cabinet | MUST | Patients, consultations, secrétariat et facturation |
| Dossier médical numérique | MUST | Historique, documents, prescriptions et partage contrôlé |
| Ordonnances | MUST | Création, signature conforme et vérification |
| Téléconsultation | MUST dans le périmètre cible | Réservation, consentement, session et compte rendu |
| Paiement mobile money | MUST | Paiement en ligne et suivi de transaction |
| Gestion des établissements | MUST | Services, équipes, agendas et accueil |
| Back-office | MUST | Administration, contrôle, support et audit |
| CMU | MUST pour le référencement et l’information ; intégrations à contractualiser | Couverture, conventionnement et prestations prises en charge |
| Coordination médicale | SHOULD | Adressage, messagerie et téléexpertise |
| Laboratoires | SHOULD | Rendez-vous, prélèvements et résultats |
| Imagerie médicale | SHOULD | Réservation, résultats et documents |
| Pharmacies | SHOULD | Annuaire, garde et disponibilité déclarée |
| Mutuelles et assurances | SHOULD | Droits, prise en charge et tiers payant |
| Assistant téléphonique | SHOULD | Assistance administrative et réservation assistée |
| Intelligence artificielle | COULD | Aide administrative et assistance aux professionnels |
| Objets connectés | COULD | Import de constantes et suivi à distance |
| Transport sanitaire | COULD | Recherche et mise en relation avec des partenaires habilités |
| Télésurveillance | COULD | Suivi de patients selon les indications et autorisations applicables |
| Micro-assurance | COULD | Offre proposée par des partenaires habilités |

Les priorités indiquent le niveau d’importance fonctionnelle ; elles ne préjugent ni de la faisabilité d’une intégration externe ni de la disponibilité d’un partenaire.

---

# 12. Stratégie de réalisation recommandée

Il est déconseillé de développer tous les modules simultanément. La plateforme doit être modulaire afin que les fonctionnalités puissent être activées progressivement.

## Phase 1 — MVP commercial

**Objectif :** mettre rapidement sur le marché une plateforme permettant de créer une relation entre patients et professionnels.

Périmètre proposé :

- applications patient Android, iOS et Web responsive ;
- annuaire médical vérifié ;
- recherche de professionnels et établissements ;
- prise de rendez-vous ;
- agenda professionnel ;
- notifications SMS et push ;
- paiements mobile money via un ou plusieurs prestataires contractualisés ;
- gestion des comptes professionnels et établissements ;
- back-office d’administration ;
- outils de support et de suivi des incidents.

## Phase 2 — Gestion médicale et téléconsultation

**Objectif :** transformer la plateforme de réservation en véritable solution de gestion médicale.

Périmètre proposé :

- dossier médical numérique ;
- gestion des consultations ;
- ordonnances et prescriptions ;
- gestion des factures et paiements ;
- téléconsultation ;
- messagerie sécurisée ;
- gestion des équipes médicales ;
- première intégration CMU, selon les accords et interfaces obtenus.

## Phase 3 — Écosystème de santé

**Objectif :** connecter les différents acteurs du système sanitaire.

Périmètre proposé :

- laboratoires d’analyses ;
- centres d’imagerie ;
- pharmacies ;
- mutuelles et assurances ;
- coordination entre professionnels ;
- gestion des demandes de prise en charge ;
- suivi médical avancé ;
- services de santé à domicile.

## Phase 4 — Innovation et extension

**Objectif :** faire évoluer la plateforme en écosystème de santé régional.

Périmètre proposé :

- intelligence artificielle ;
- assistance téléphonique intelligente ;
- télésurveillance ;
- objets connectés ;
- services pour les entreprises et ONG ;
- téléexpertise internationale lorsque permise ;
- extension progressive vers d’autres pays de l’UEMOA, après analyse réglementaire et opérationnelle pays par pays.

---

# 13. Principaux parcours utilisateurs à couvrir

Pour garantir que la liste des fonctionnalités se traduise réellement par des services utilisables, les parcours métier suivants devront être pris en charge.

## 13.1. Parcours — Un patient prend rendez-vous

1. Le patient ouvre l’application ou le site Web.
2. Il recherche un cardiologue à Abidjan.
3. Il compare les professionnels, leurs disponibilités et leurs tarifs.
4. Il sélectionne un créneau disponible.
5. Il renseigne son profil et ses informations de couverture.
6. Il choisit de payer en ligne ou sur place.
7. Il reçoit une confirmation et un rappel.
8. Il se présente au cabinet et effectue sa consultation.
9. Il retrouve son compte rendu et son éventuelle ordonnance dans son espace personnel.

## 13.2. Parcours — Un médecin réalise une téléconsultation

1. Le médecin ouvre son agenda.
2. Il consulte la liste des rendez-vous à distance.
3. Il ouvre le dossier médical du patient selon ses autorisations.
4. Le patient rejoint la salle d’attente virtuelle.
5. Le médecin lance la consultation vidéo.
6. Il rédige son compte rendu et sa prescription, le cas échéant.
7. Le patient reçoit les documents dans son espace personnel.

## 13.3. Parcours — Un patient réalise une analyse médicale

1. Le médecin prescrit une analyse.
2. Le patient consulte les laboratoires disponibles.
3. Il sélectionne un laboratoire et un créneau.
4. Il transmet sa prescription.
5. Il effectue son prélèvement.
6. Le laboratoire valide et publie le résultat.
7. Le patient et le prescripteur sont informés de la disponibilité du résultat, selon les autorisations et règles applicables.

## 13.4. Parcours — Un patient utilise la CMU

1. Le patient enregistre ses informations CMU.
2. Il recherche un établissement ou une pharmacie conventionnée.
3. Il consulte les prestations concernées.
4. L’établissement vérifie les droits auprès du dispositif habilité, lorsque l’intégration existe.
5. La prestation est facturée selon les règles de prise en charge applicables.
6. Le patient retrouve ses justificatifs et son reste à charge éventuel.

---

# 14. Positionnement produit et modèle économique

La plateforme ne doit pas être positionnée uniquement comme un « Doctolib ivoirien ». Son ambition devrait être de devenir une plateforme numérique facilitant l’accès aux soins, la prise de rendez-vous, la gestion médicale, la téléconsultation et les interactions entre les acteurs de la santé.

Quatre facteurs de différenciation sont particulièrement importants :

1. **Intégration de la CMU :** faciliter l’accès à l’information sur les prestations couvertes et, après contractualisation, les parcours de prise en charge.
2. **Mobile Money :** permettre aux patients de payer avec les moyens de paiement qu’ils utilisent quotidiennement.
3. **Centralisation du parcours médical :** relier médecins, cliniques, laboratoires, pharmacies et patients.
4. **Accessibilité :** concevoir un produit utilisable avec un smartphone modeste et une connexion Internet de qualité variable.

Orientations structurantes proposées :

| Sujet | Recommandation |
|---|---|
| Modèle de plateforme | Marketplace médicale + logiciels métiers pour les professionnels |
| Modèle économique | Abonnements professionnels/établissements + commissions éventuelles sur les transactions autorisées et contractualisées |
| Architecture | Plateforme modulaire, API-first et multi-établissements |
| Déploiement géographique | Démarrage dans une zone pilote, puis extension progressive en Côte d’Ivoire |
| Partenariats | Autorités, ordres professionnels, établissements, opérateurs de paiement, assureurs et partenaires techniques |

Une étude concurrentielle dédiée doit être menée avant le lancement afin d’identifier les initiatives ivoiriennes existantes, leurs offres, leurs partenariats et les possibilités d’interopérabilité ou de coopération.

---

# 15. Points à approfondir pour transformer ce document en cahier des charges détaillé

Ce document constitue un référentiel fonctionnel cible. Il devra être complété avant le développement par les travaux suivants :

1. **Ateliers métier :** valider les parcours avec des patients, médecins, secrétaires, établissements, laboratoires, pharmacies et organismes de couverture.
2. **Règles de gestion :** préciser les statuts, transitions, délais, conditions d’annulation, remboursements et cas d’exception.
3. **Rôles et permissions :** établir une matrice détaillée des droits par type d’utilisateur et par contexte d’accès.
4. **Modèle de données :** définir les principales entités, leurs relations, les règles de propriété et les politiques de conservation.
5. **Interopérabilité :** identifier les systèmes externes, API et référentiels disponibles ; préciser les contrats et autorisations nécessaires.
6. **Conformité :** faire valider les traitements de données de santé, l’hébergement, la télémédecine, les prescriptions et les paiements par des spécialistes locaux.
7. **Exigences non fonctionnelles mesurables :** définir les objectifs de disponibilité, de performance, de sauvegarde, de reprise et de sécurité.
8. **Critères d’acceptation :** rédiger des scénarios de tests fonctionnels et métier pour chaque exigence MUST et SHOULD.
9. **Plan de livraison :** découper le périmètre en versions, lots et incréments livrables.
10. **Étude concurrentielle et modèle économique :** confirmer la proposition de valeur, les segments clients, les tarifs et les coûts d’exploitation.

---

# 16. Références réglementaires et institutionnelles à vérifier

Les références ci-dessous constituent des pistes de vérification pour la phase de cadrage. Il convient de consulter les textes officiels dans leur version consolidée et de confirmer leur applicabilité avec les autorités et conseils compétents en Côte d’Ivoire.

- Autorité de Régulation des Télécommunications/TIC de Côte d’Ivoire (ARTCI) : protection des données à caractère personnel et formalités applicables aux traitements.
- Ministère chargé de la Santé : réglementation des professions, des établissements et des services de santé.
- Direction des Établissements Privés et des Professions Sanitaires (DEPPS) : formalités relatives aux établissements et professionnels de santé.
- Caisse Nationale d’Assurance Maladie (CNAM) : CMU, panier de soins, conventionnement et conditions de prise en charge.
- Loi n° 2013-450 du 19 juin 2013 relative à la protection des données à caractère personnel.
- Loi n° 2019-677 du 23 juillet 2019 portant orientation de la politique de santé publique.
- Décret n° 2018-361 du 29 mars 2018 portant réglementation de la télémédecine.
- Loi n° 2024-240 portant exercice de la médecine.
- Code de déontologie médicale applicable en Côte d’Ivoire.

**Avertissement :** ce document est un cahier de besoins fonctionnels préliminaire et ne constitue ni un avis juridique, ni une validation réglementaire, ni une spécification technique exhaustive. Les textes cités doivent être vérifiés dans leur version officielle et à jour avant toute décision de mise en œuvre.

---

## Conclusion

La recommandation est de faire de cette liste le référentiel fonctionnel cible du produit, puis de la transformer en cahier des charges détaillé intégrant les règles métier, les rôles et permissions, les dépendances entre modules, les critères d’acceptation et les exigences techniques et réglementaires.

---

## Historique des versions

| Version | Date | Modifications |
| --- | --- | --- |
| 1.0 | 02/12/2026 | Version initiale |
| 1.1 | 02/12/2026 | Identifiants commerciaux COM-101 à COM-109 renommés BIZ-001 à BIZ-009 (le préfixe COM désignait aussi la communication) ; encadrement des avis patients (ANN-019) et du référencement payant (BIZ-009) selon l’hypothèse H4 de [l’analyse d’écarts](analyse-ecarts-et-hypotheses.md) |
