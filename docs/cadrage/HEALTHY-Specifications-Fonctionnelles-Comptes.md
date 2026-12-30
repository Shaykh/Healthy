# SENEYA – Spécifications fonctionnelles : comptes, établissements, vérification, back-office

- **Statut** : validées le 02/12/2026. Chapeau : [HEALTHY-Specifications-Fonctionnelles.md](HEALTHY-Specifications-Fonctionnelles.md).
- **Services** : Patient, Staff, Directory, Compliance ; Keycloak (realms patients et professionnels).

## 1. Périmètre

| Inclus (MVP) | Exclus |
| --- | --- |
| PAT-001 à 005, PAT-008 à 013, PAT-015 ; ADM-001, ADM-007, ADM-008, ADM-019, ADM-022, ADM-023 (ajoutés le 02/12/2026) ; PRO-001 à 007 ; ETA-001 à 003, ETA-005, ETA-010, ETA-011 ; ADM-002 à 008, ADM-015 (outil externe), ADM-020 ; CI-001, CI-002, CI-003 (déclaratif) | PAT-006, PAT-007, PAT-014 (phase 2) ; PRO-010 remplaçants (phase 2) ; ETA-004, 006 à 009, 012 à 022 hors accueil (phase 2) ; ADM-013 modération, ADM-016 à 018 (phase 2) |

## 2. Règles de gestion

| ID | Règle |
| --- | --- |
| RG-001 | Le numéro de téléphone d'un compte patient est un numéro ivoirien au format E.164 (`+225` suivi de 10 chiffres) ; il est **unique** parmi les comptes patients actifs. |
| RG-002 | Code OTP : 6 chiffres, valable 5 minutes, 3 essais ; au plus 5 envois par heure et par numéro ; au-delà, nouvel envoi impossible pendant 1 heure, avec un message qui le dit. |
| RG-003 | Un compte patient est ouvert par une personne d'au moins 18 ans ; un mineur n'existe que comme personne à charge. Le secrétariat crée un mineur **avec son responsable** (nom, prénom, téléphone, lien ; itération 18, P8). La date de naissance du responsable est obligatoire et il est représentant légal (P14). |
| RG-004 | Une personne à charge a au plus 2 responsables. Le **représentant légal** gère tout (rendez-vous, paiements, consentements) ; l'**aidant** gère rendez-vous et paiements, pas les consentements. **Itération 18 (P17 à P19)** : la limite de 2 vaut pour l'ajout par le secrétariat, la demande et la fusion. |
| RG-005 | Pour réserver, le profil du patient concerné doit contenir nom, prénom, date de naissance et sexe. |
| RG-006 | La couverture CMU ou d'assurance est **déclarative** au MVP : elle est enregistrée et affichée avec la mention « non vérifiée ». |
| RG-007 | Une demande de suppression de compte prend effet après 30 jours, annulables par une reconnexion ; les données administratives sont alors anonymisées ; les factures et paiements sont conservés selon les obligations légales. Une suppression est refusée tant que le compte est responsable légal d'une personne à charge sans autre responsable. |
| RG-008 | Un patient créé par un secrétariat (sans compte) est **non réclamé** ; si une personne s'inscrit ensuite avec le même téléphone et confirme nom et date de naissance, le dossier lui est rattaché. **Itération 18 (D2, P7)** : le rattachement a lieu à l'inscription, sur le même téléphone vérifié par code, avec nom, prénom et date de naissance identiques. À la création par un secrétariat, un dossier identique sur ces quatre données est lié à l'établissement ; sinon un nouveau dossier est créé ; la réponse est la même dans les deux cas. La fiche lue par l'établissement est réduite. Codes : `patient.invalid_registration`, `patient.invalid_phone`, `patient.underage` (400 ; mineur sans responsable ou responsable mineur), `patient.invalid_query` (400, recherche), `patient.not_found` (404, hors lien avec l'établissement). **Enfant (P17, P18)** : identique et déjà lié à l'établissement, `patient.possible_duplicate` (codes ajoutés : `patient.possible_duplicate`, `patient.not_a_dependent`, `patient.guardian_limit_reached`, 409) ; identique ailleurs, créé sans rien dire, et une demande de 30 jours est adressée aux représentants légaux des dossiers identiques ayant moins de 2 responsables (à leur inscription s'ils n'ont pas de compte). Accord : fusion, dossier du sollicité conservé, irréversible ; refus ou silence : dossiers séparés. Codes : `patient.guardian_request_not_found` (404), `patient.guardian_request_expired`, `patient.guardian_request_closed` (409). |
| RG-009 | À l'inscription, le patient accepte les conditions d'utilisation et le traitement de ses données (consentement versionné) ; sans ce consentement, il ne peut que rechercher. |
| RG-010 | Pour soumettre son profil, un professionnel renseigne profession, spécialités, numéro d'inscription à l'Ordre (si sa profession en a un) et dépose : diplôme, justificatif d'inscription à l'Ordre ou autorisation d'exercer, pièce d'identité. |
| RG-011 | Seul un professionnel **vérifié** peut être `practitioner` d'un établissement, avoir des actes réservables et apparaître dans l'annuaire. |
| RG-012 | Pour soumettre un établissement : au moins un site avec commune, adresse ou point de repère, position (ou commune seule si la position est inconnue), horaires, et l'autorisation d'ouverture ou d'exercice. |
| RG-013 | Un établissement n'est visible dans l'annuaire qu'une fois **vérifié** et s'il compte au moins un praticien vérifié membre actif. |
| RG-014 | Un refus de vérification (professionnel ou établissement) est toujours motivé ; l'intéressé corrige et soumet à nouveau. |
| RG-015 | Une suspension retire immédiatement le profil de l'annuaire et bloque les nouvelles réservations ; les rendez-vous déjà pris sont maintenus et l'établissement est prévenu, sauf décision contraire du `platform_admin` (annulation avec remboursement intégral). |
| RG-016 | Le professionnel qui crée un établissement en devient `establishment_admin` ; pour un cabinet individuel, il y est aussi `practitioner`. |
| RG-017 | Une invitation à rejoindre un établissement est envoyée par e-mail, expire au bout de 7 jours et prend effet à l'acceptation ; un établissement garde au moins un `establishment_admin`. |
| RG-018 | Tarifs en XOF entiers ; un acte a une durée de 5 à 240 minutes, multiple de 5. |
| RG-080 | Récupération d'accès : un patient qui a gardé son numéro se reconnecte par OTP (aucun mot de passe à récupérer). S'il a perdu son numéro, le support change le numéro après vérification d'identité (nom, date de naissance, un rendez-vous ou une facture récents) ; un SMS est envoyé à l'ancien et au nouveau numéro, toutes les sessions sont révoquées, l'opération est journalisée. |
| RG-081 | Les rôles de l'exploitant (`platform_admin`, `verifier`, `support`, `moderator`) sont attribués dans la console Keycloak du realm professionnels par un `platform_admin`, avec MFA obligatoire, et revus chaque trimestre ; il n'existe pas d'écran Seneya pour les attribuer au MVP. |
| RG-082 | Paramètres de la plateforme modifiables par `platform_admin` : bornes des paramètres d'établissement (chapeau § 5), durée de rétention du créneau pendant un paiement, délais de la liste d'attente, textes légaux en vigueur (versions des consentements). Toute modification est historisée. |
| RG-083 | Paramètres d'un établissement (chapeau § 5) : modifiables par `establishment_admin` dans les bornes de RG-082 ; une modification s'applique aux réservations futures, jamais aux rendez-vous déjà pris. |
| RG-084 | Indicateurs d'activité (ADM-001, ADM-019) : établissements et professionnels publiés, comptes patients, rendez-vous pris, honorés, annulés et manqués, paiements réussis et échoués, SMS envoyés ; présentés par jour et par commune dans un tableau de bord de supervision accessible aux `platform_admin`, sans donnée nominative. |
| RG-085 | Incidents techniques (ADM-022) : déclarés par les alertes de supervision ou par l'exploitant dans l'outil de suivi retenu avec le support (question ouverte Q6), avec gravité, impact sur les parcours, actions et clôture ; un incident de sécurité suit en plus la procédure de déclaration réglementaire. |
| RG-019 | Le support (`support`) voit les données administratives d'un compte (identité, téléphone masqué sauf les 2 derniers chiffres, statut, rendez-vous sans motif) ; toute consultation est journalisée. |

## 3. Cycle de vie de la vérification

```mermaid
stateDiagram-v2
  [*] --> draft
  draft --> pending: soumission (RG-010, RG-012)
  pending --> verified: validation (verifier)
  pending --> rejected: refus motivé (RG-014)
  rejected --> pending: nouvelle soumission
  verified --> suspended: suspension (platform_admin, RG-015)
  suspended --> verified: levée de la suspension
  verified --> published: établissement seulement, au moins un praticien vérifié (RG-013)
  published --> suspended
```

## 4. User stories

### US-001 — S'inscrire avec mon numéro de téléphone
**En tant que** patient **je veux** créer mon compte avec mon numéro et un code reçu par SMS **afin de** prendre rendez-vous sans retenir de mot de passe.
**Couvre** : PAT-001, PAT-002 · **Règles** : RG-001, RG-002, RG-003, RG-009 · **Politique** : POL-120 · **Contrats** : realm Keycloak « patients », `updateMyPatientProfile`, `getConsentRequirements`, `grantConsent` · `patient.registered`, `compliance.consent-granted`
**Critères d'acceptation**
- Étant donné un numéro valide jamais inscrit, quand je saisis le code reçu dans les 5 minutes, alors mon compte est créé et je complète mon profil.
- Étant donné un code erroné saisi 3 fois, quand je réessaie, alors je dois demander un nouveau code.
- Étant donné 5 envois dans l'heure, quand je demande un sixième code, alors l'envoi est refusé avec l'heure à laquelle je pourrai réessayer.
- Étant donné une date de naissance de moins de 18 ans, quand je valide mon profil, alors l'inscription est refusée avec un message qui invite un adulte à m'ajouter comme personne à charge.

### US-002 — Me reconnecter sur mon téléphone
**En tant que** patient **je veux** rouvrir l'application avec mon empreinte ou mon code de téléphone **afin de** ne pas recevoir un SMS à chaque fois.
**Couvre** : PAT-002, NFR-014 · **Règles** : RG-002 · **Politique** : – (Keycloak, appareil de confiance)
**Critères d'acceptation**
- Étant donné un appareil déjà connecté depuis moins de 90 jours, quand j'ouvre l'application, alors je déverrouille ma session par la biométrie ou le code de l'appareil, sans OTP.
- Étant donné un appareil révoqué ou inutilisé depuis plus de 90 jours, quand j'ouvre l'application, alors un nouvel OTP est exigé.

### US-003 — Compléter mon profil et ma couverture
**En tant que** patient **je veux** renseigner mon identité, mon adresse et ma carte CMU ou mon assurance **afin de** réserver plus vite et savoir où je suis couvert.
**Couvre** : PAT-004, PAT-005, PAT-010, PAT-011, PAT-012, CI-001, CI-003 · **Règles** : RG-005, RG-006 · **Politique** : POL-120 · **Contrats** : `getMyPatientProfile`, `updateMyPatientProfile` · `patient.profile-updated`
**Critères d'acceptation**
- Étant donné un profil sans sexe, quand je tente de réserver, alors on me demande de le compléter avant de continuer.
- Étant donné un numéro CMU saisi, quand j'affiche mon profil, alors il apparaît avec la mention « non vérifiée ».

### US-004 — Ajouter une personne à ma charge
**En tant que** patient **je veux** ajouter mon enfant ou un parent âgé **afin de** gérer ses rendez-vous.
**Couvre** : PAT-008, PAT-009, CI-002 · **Règles** : RG-003, RG-004 · **Politique** : POL-120 · **Contrats** : `addDependent`, `listMyDependents`, `updateDependent`, `removeDependent`, `addDependentGuardian` · `patient.dependent-added`, `patient.dependent-guardian-added`, `patient.dependent-updated`, `patient.dependent-removed`
**Critères d'acceptation**
- Étant donné un enfant ajouté comme représentant légal, quand je réserve, alors je peux choisir mon enfant comme patient.
- Étant donné une personne qui a déjà 2 responsables, quand un troisième tente de l'ajouter, alors la demande est refusée.
- Étant donné un aidant, quand il ouvre les consentements de la personne à charge, alors il ne peut pas les modifier.

### US-005 — Gérer mes consentements
**En tant que** patient **je veux** voir et retirer les consentements que j'ai donnés **afin de** garder la main sur mes données.
**Couvre** : PAT-013 · **Règles** : RG-004, RG-009 · **Politique** : POL-120 · **Contrats** : `listMyConsents`, `grantConsent`, `revokeConsent` · `compliance.consent-granted`, `compliance.consent-revoked`
**Critères d'acceptation**
- Étant donné un consentement au traitement des données retiré, quand je recherche, alors la recherche reste possible mais la réservation demande de le rétablir.

### US-006 — Demander la suppression de mon compte
**En tant que** patient **je veux** fermer mon compte **afin de** ne plus figurer sur la plateforme.
**Couvre** : PAT-015 · **Règles** : RG-007 · **Politique** : POL-120 · **Contrats** : `requestAccountDeletion` · `patient.deletion-requested`, `patient.deletion-cancelled`, `patient.account-deleted`
**Critères d'acceptation**
- Étant donné une demande confirmée, quand 30 jours passent sans reconnexion, alors mes données administratives sont anonymisées et je reçois un SMS de confirmation.
- Étant donné un rendez-vous futur, quand je demande la suppression, alors on me propose de l'annuler d'abord.

### US-007 — Créer mon profil professionnel et le soumettre
**En tant que** professionnel **je veux** décrire mon activité et déposer mes justificatifs **afin d'**être vérifié et visible.
**Couvre** : PRO-001 à PRO-004 · **Règles** : RG-010, RG-014 · **Politique** : POL-140 · **Contrats** : `getMyProfessionalProfile`, `updateMyProfessionalProfile`, `uploadVerificationDocument`, `submitProfessionalForVerification` · `staff.professional-submitted`
**Critères d'acceptation**
- Étant donné un profil sans justificatif d'inscription à l'Ordre, quand je soumets, alors la soumission est refusée en indiquant la pièce manquante.
- Étant donné un profil refusé, quand je le consulte, alors je vois le motif et je peux corriger puis soumettre à nouveau.

### US-008 — Créer mon établissement et ses sites
**En tant que** professionnel **je veux** déclarer mon cabinet ou ma clinique et ses lieux **afin d'**y recevoir des réservations.
**Couvre** : ETA-001, ETA-003, GEO-002, ANN-013, ANN-016 · **Règles** : RG-012, RG-016 · **Politiques** : POL-110, POL-111 · **Contrats** : `createEstablishment`, `getMyEstablishments`, `getEstablishment`, `updateEstablishment`, `addSite`, `listSites`
**Critères d'acceptation**
- Étant donné un établissement créé, quand je consulte mes établissements, alors j'en suis `establishment_admin`.
- Étant donné un site sans position mais avec commune et point de repère, quand je l'enregistre, alors il est accepté et apparaîtra dans les recherches par commune.

### US-009 — Soumettre mon établissement à la vérification
**En tant qu'**administrateur d'établissement **je veux** soumettre mon établissement **afin qu'**il soit publié.
**Couvre** : ETA-002 · **Règles** : RG-012, RG-013, RG-014 · **Politiques** : POL-111, POL-140 · **Contrats** : `submitEstablishmentForVerification`, `uploadVerificationDocument`
**Critères d'acceptation**
- Étant donné un établissement sans autorisation déposée, quand je soumets, alors la soumission est refusée en l'indiquant.
- Étant donné un établissement vérifié sans praticien vérifié membre, quand je consulte son statut, alors il est « vérifié, non publié » avec l'explication.

### US-010 — Inviter les membres de mon établissement et fixer leurs rôles
**En tant qu'**administrateur d'établissement **je veux** inviter praticiens et secrétaires **afin qu'**ils travaillent dans l'établissement.
**Couvre** : ETA-005, ETA-011, SEC-001, SEC-002 · **Règles** : RG-011, RG-016, RG-017 · **Politique** : POL-111 · **Contrats** : `inviteMember`, `listMembers`, `getInvitation`, `acceptInvitation`, `updateMemberRoles`, `revokeMembership` · `staff.membership-changed`, `staff.member-invited`
**Critères d'acceptation**
- Étant donné un professionnel non vérifié, quand je lui donne le rôle `practitioner`, alors c'est refusé (il peut être `secretary` ou `reception`).
- Étant donné le seul `establishment_admin`, quand on lui retire ce rôle, alors c'est refusé.
- Étant donné une invitation de plus de 7 jours, quand elle est ouverte, alors elle est expirée.

### US-011 — Définir mes actes et tarifs
**En tant que** praticien **je veux** définir mes motifs de consultation, leur durée et leur tarif **afin que** les patients réservent le bon créneau au bon prix.
**Couvre** : PRO-006, PRO-007, ANN-014, CI-008 · **Règles** : RG-018 · **Politique** : POL-141 · **Contrats** : `listActs`, `createAct`, `updateAct` · `staff.act-changed`
**Critères d'acceptation**
- Étant donné un acte de 25 minutes à 15 000 FCFA, quand un patient consulte ma fiche, alors il voit l'acte et le tarif.
- Étant donné une durée de 7 minutes, quand j'enregistre, alors c'est refusé (multiple de 5).

### US-012 — Vérifier ou refuser un professionnel
**En tant que** vérificatrice **je veux** examiner les justificatifs et décider **afin que** seuls de vrais professionnels exercent sur la plateforme.
**Couvre** : ADM-003, PRO-002, ANN-017 · **Règles** : RG-010, RG-011, RG-014 · **Politiques** : POL-190, POL-191 · **Contrats** : `listPendingProfessionalVerifications`, `getProfessionalForVerification`, `listVerificationDocuments`, `getVerificationDocument`, `verifyProfessional`, `rejectProfessional` · `staff.professional-verified`
**Critères d'acceptation**
- Étant donné un dossier en attente, quand je l'ouvre, alors je vois les justificatifs par des liens valables 5 minutes, et ma consultation est journalisée.
- Étant donné un refus sans motif, quand je valide, alors c'est refusé.
- Étant donné une validation, quand elle est enregistrée, alors le professionnel reçoit un e-mail et son badge « Profil vérifié » apparaît.

### US-013 — Vérifier ou refuser un établissement
**Couvre** : ADM-004, ETA-002 · **Règles** : RG-012 à RG-014 · **Politique** : POL-190 · **Contrats** : `listPendingEstablishmentVerifications`, `getEstablishmentForVerification`, `verifyEstablishment`, `rejectEstablishment` · `directory.establishment-verified`
**Critères d'acceptation**
- Étant donné un établissement validé avec un praticien vérifié, quand la validation est enregistrée, alors il apparaît dans l'annuaire dans les 2 minutes.

### US-014 — Suspendre un professionnel ou un établissement
**Couvre** : ADM-003, ADM-004, ADM-021 · **Règles** : RG-015 · **Politique** : POL-192 · **Contrats** : `suspendProfessional`, `suspendEstablishment` · `staff.professional-suspended`, `directory.establishment-suspended`
**Critères d'acceptation**
- Étant donné une suspension, quand un patient recherche, alors le profil n'apparaît plus et les créneaux ne sont plus réservables.
- Étant donné une suspension avec annulation demandée, quand elle est enregistrée, alors les rendez-vous futurs sont annulés, remboursés intégralement et les patients prévenus par SMS.

### US-015 — Gérer les référentiels
**En tant qu'**administrateur **je veux** gérer spécialités, communes et quartiers **afin que** la recherche reste à jour.
**Couvre** : ADM-005, ADM-006 · **Politiques** : POL-192, POL-100 · **Contrats** : `upsertReferential`, `listReferentials`
**Critères d'acceptation**
- Étant donné une spécialité désactivée, quand un patient recherche, alors elle n'est plus proposée, mais les profils qui l'ont gardent leur historique.

### US-016 — Assister un utilisateur
**En tant qu'**agent de support **je veux** retrouver un compte par téléphone ou e-mail **afin d'**aider la personne, sans voir ses données de santé.
**Couvre** : ADM-002, ADM-015 · **Règles** : RG-019 · **Politique** : POL-193 · **Contrats** : `supportSearchAccounts` et `supportGetAccount` (patients, itération 13), `supportSearchProfessionals` (professionnels, itération 12)
**Critères d'acceptation**
- Étant donné une recherche par téléphone, quand le compte existe, alors je vois identité, statut et rendez-vous sans motif ; la consultation est journalisée.

### US-017 — Choisir l'établissement au titre duquel j'agis
**En tant que** praticien exerçant dans deux établissements **je veux** basculer de l'un à l'autre **afin de** voir le bon agenda et les bons patients.
**Couvre** : AGE-004, ETA-003 · **Règles** : – · **Politique** : toutes celles d'établissement · **Contrats** : en-tête `X-Establishment-Id`
**Critères d'acceptation**
- Étant donné un établissement dont je ne suis pas membre, quand une requête le désigne, alors elle est refusée (`403`).
- Étant donné la bascule vers mon cabinet, quand j'ouvre l'agenda, alors seuls les rendez-vous du cabinet apparaissent.

### US-018 — Récupérer l'accès à mon compte
**En tant que** patient **je veux** retrouver mon compte après un changement de téléphone ou de numéro **afin de** ne pas perdre mes rendez-vous et mes proches.
**Couvre** : PAT-003 · **Règles** : RG-002, RG-080 · **Politiques** : POL-193 · **Contrats** : realm Keycloak « patients », `supportChangePatientPhone` · `patient.phone-changed`
**Critères d'acceptation**
- Étant donné un nouveau téléphone avec le même numéro, quand je me connecte, alors un OTP suffit et je retrouve tout.
- Étant donné un numéro perdu, quand le support a vérifié mon identité et saisi mon nouveau numéro, alors je reçois un SMS sur les deux numéros, mes anciennes sessions sont fermées et je me connecte avec le nouveau.
- Étant donné un nouveau numéro déjà utilisé par un autre compte, quand le support le saisit, alors c'est refusé.

### US-019 — Paramétrer les règles de mon établissement
**En tant qu'**administrateur d'établissement **je veux** régler l'horizon de réservation, les délais, l'acompte et le paiement sur place **afin d'**adapter la plateforme à mon organisation.
**Couvre** : ETA-009, ETA-010, PRO-006 · **Règles** : RG-082, RG-083 · **Politique** : POL-111 · **Contrats** : `getEstablishmentSettings`, `updateEstablishmentSettings` · `directory.establishment-settings-changed`
**Critères d'acceptation**
- Étant donné un délai d'annulation gratuite de 100 heures, quand j'enregistre, alors c'est refusé (borne de 72 heures).
- Étant donné un délai passé de 24 à 48 heures, quand un patient annule un rendez-vous pris avant la modification, alors l'ancien délai s'applique.

## 4 bis. Back-office d'exploitation (ajouté le 02/12/2026)

### US-080 — Suivre l'activité de la plateforme
**En tant qu'**administrateur **je veux** un tableau de bord des indicateurs d'activité **afin de** piloter le pilote.
**Couvre** : ADM-001, ADM-019 · **Règles** : RG-084 · **Politique** : rôle `platform_admin` (accès au tableau de bord de supervision par Keycloak) · **Contrats** : métriques métier `healthy.*` (DAT § 14), aucune API
**Critères d'acceptation**
- Étant donné un rendez-vous honoré, quand le tableau de bord se rafraîchit, alors l'indicateur du jour augmente, sans qu'aucun nom de patient ou de praticien n'apparaisse.
- Étant donné un utilisateur sans rôle `platform_admin`, quand il ouvre le tableau de bord, alors l'accès est refusé.

### US-081 — Gérer les comptes de l'exploitant
**En tant qu'**administrateur **je veux** attribuer et retirer les rôles de vérification, de support et de modération **afin que** chacun n'ait que les droits de sa fonction.
**Couvre** : ADM-007, ADM-008 · **Règles** : RG-081 · **Politique** : `platform_admin` (console Keycloak) · **Contrats** : realm Keycloak « professionnels »
**Critères d'acceptation**
- Étant donné un compte exploitant sans MFA, quand il se connecte au back-office, alors la configuration de la MFA est exigée.
- Étant donné un rôle retiré, quand le jeton suivant est émis (5 minutes au plus), alors les écrans correspondants ne sont plus accessibles.

### US-082 — Suivre les incidents
**En tant qu'**exploitant **je veux** enregistrer et suivre les incidents techniques **afin de** les résoudre et d'en garder la trace.
**Couvre** : ADM-022 · **Règles** : RG-085 · **Politique** : – (outil externe) · **Contrats** : alertes de supervision (DAT § 14)
**Critères d'acceptation**
- Étant donné une alerte de taux d'échec des paiements, quand elle se déclenche, alors un incident est ouvert dans l'outil de suivi avec le lien vers le tableau de bord.

### US-083 — Paramétrer la plateforme
**En tant qu'**administrateur **je veux** régler les bornes et les durées de la plateforme **afin d'**ajuster le service sans livrer de code.
**Couvre** : ADM-023 · **Règles** : RG-082 · **Politique** : POL-192 · **Contrats** : `getPlatformSettings`, `updatePlatformSettings`
**Critères d'acceptation**
- Étant donné une borne abaissée sous la valeur d'un établissement, quand elle est enregistrée, alors l'établissement est ramené à la nouvelle borne et son administrateur est prévenu.

### US-084 — Répondre à une demande de responsable (itération 18)
**En tant que** représentant légal **je veux** accepter ou refuser qu'une personne devienne second responsable de mon enfant **afin de** garder le contrôle de son dossier.
**Règles** : RG-003, RG-004, RG-008 · **Politique** : POL-120 · **Contrats** : `listMyGuardianRequests`, `acceptGuardianRequest`, `declineGuardianRequest` · `patient.guardian-requested`, `patient.merged`
**Critères d'acceptation**
- Étant donné une demande, quand je l'ouvre, alors je vois mon enfant, le prénom et l'initiale du demandeur, jamais d'établissement, et je suis averti qu'il verra les rendez-vous de l'enfant et gérera ses consentements, que chacun verra les rendez-vous pris par l'autre, et que l'accord est définitif (P21).
- Étant donné un refus ou mon silence pendant 30 jours (comptés de mon inscription si je n'avais pas de compte, P20), alors les dossiers restent séparés et le demandeur n'apprend rien.

### US-085 à US-089 — Réservées

## 5. Écrans

| Écran | Interface | Contenu principal | États particuliers |
| --- | --- | --- | --- |
| Inscription et OTP | App, web patient | Numéro, code à 6 chiffres (champ unique, collage automatique du SMS), compte à rebours | Code expiré, envois épuisés, numéro déjà inscrit (proposer la connexion) |
| Profil et proches | App, web patient | Identité, couverture (« non vérifiée »), liste des proches avec leur relation | Profil incomplet (bandeau d'information) |
| Demandes de responsable (itération 18) | App, web patient | Enfant concerné, prénom et initiale du demandeur, ce que l'accord permet (rendez-vous, paiements, factures, consentements) et son caractère définitif, « Accepter », « Refuser » | Aucune demande ; demande échue ou sans objet |
| Consentements | App, web patient | Liste, date, version, bouton de retrait | Aidant : lecture seule |
| Profil professionnel | Portail pro | Identité, profession, spécialités, justificatifs, statut de vérification | Refusé : motif en bandeau `danger` |
| Mon établissement | Portail pro | Informations, sites (carte, point de repère), membres, actes, statut | Vérifié non publié : explication |
| Vérifications | Back-office | File d'attente, dossier, justificatifs, décision | Aucun dossier : état vide « Aucune vérification en attente » |
| Support | Back-office | Recherche, fiche administrative | Aucun résultat |
