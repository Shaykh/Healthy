# Cahier de recette - Iteration 13 : Comptes patients et environnement de recette

Périmètre : fin d'inscription du patient (profil, âge minimal, consentements initiaux), couverture déclarative, proches et second responsable, consentements (retrait, rétablissement), demande de suppression de compte (annulation par reconnexion, anonymisation à l'échéance), support des comptes patients (recherche par téléphone, changement de numéro), SMS par Notification (simulateur dans Mailpit), synchronisation du claim `patient_id` ; reprises de l'itération 11 (REV-11-008, REV-11-011, CT-11-017, mesure sur appareil réel) ; environnement de recette k3s et déploiement continu. Plan : [planning/iteration-13-comptes-patients-et-recette.md](../../../planning/iteration-13-comptes-patients-et-recette.md) ; note : [implementation-notes/iteration-13.md](../implementation-notes/iteration-13.md) ; matrice : [matrice-tracabilite.md](matrice-tracabilite.md).

Statut de la campagne : **préparée** (Task 2) ; cas **À jouer** ; pas-à-pas à confirmer aux Tasks 10 à 14 avec les libellés réels des écrans.

## Principe

- Les cas **manuels** (volets navigateur patient et back-office, Mailpit, application Patient sur émulateur ou appareil réel) sont joués par l'utilisateur **sur l'environnement de recette k3s** (D13), sauf les volets mobiles ; les autres sont **automatisés** : leur résultat est constaté par la CI de la PR (jobs `backend`, `integration`, `web`, `mobile`, `keycloak`, `k8s`, `e2e`).
- Chaque cas cite l'exigence (critère du plan, décision `D<n>`, US, règle de gestion) et la tâche qui le livre.
- Statuts : À jouer, OK, KO, Non joué (avec justification).
- **Critères reportés** (D1), vérifiés à l'itération 16 : US-003 c1 (profil incomplet à la réservation ; ici l'indicateur `missingFields`), US-004 c1 (choix du proche à la réservation), US-005 c1 (réservation conditionnée au consentement ; ici statut et événements), US-006 c2 (rendez-vous futurs avant suppression), US-016 (rendez-vous sans motif). La matrice porte les renvois.
- Les SMS sont **simulés** (D8) : aucun SMS réel n'est envoyé ; ils se lisent dans Mailpit (voir « Prérequis », point 5).
- **Aucune donnée de santé** dans un événement, un journal ou un SMS de test ; numéros fictifs `+225 07 00 00 00 xx` seulement.

## Prérequis de l'environnement de recette

Voir [environnement-recette-locale.md](environnement-recette-locale.md) pour la pile locale ; l'environnement de cette itération est le **cluster k3s** (D13, D14), procédure dans [RUNBOOKS](../../RUNBOOKS.md) (à compléter à la Task 13).

1. **URL de l'environnement k3s** : à préciser à la Task 13 (hôte de recette, joignable du réseau local, TLS par une autorité de recette : installer son certificat racine sur le poste ou accepter l'exception). Gabarit : Gateway `https://<hôte de recette>/health`, `patient-web`, `backoffice`, `pro-portal` et Mailpit sous le même hôte ou sous des sous-domaines (valeurs réelles à la Task 13). Vérifier d'abord `bash deploy/scripts/smoke-recette.sh https://<hôte de recette>` (vert).
2. **Déploiement** : la version testée est celle déployée par Flux depuis la branche `deploy/recette` (digests d'images) ; relever le digest ou le tag `sha-<court>` des images dans la note de campagne. Le Job de migrations est terminé (`kubectl -n <espace de recette> get jobs`).
3. **Comptes de recette** (realms sans utilisateurs ni client de développement, D13) : 
   - **patients** : aucun compte préexistant ; chaque patient de recette **s'inscrit lui-même** par son numéro fictif (`+225 07 00 00 00 01` patiente principale, `+225 07 00 00 00 02` second responsable ou aidante, `+225 07 00 00 00 03` patient sans lien (isolation), `+225 07 00 00 00 04` nouveau numéro de CT-13-015, `+225 07 00 00 00 05` numéro déjà utilisé de CT-13-016) ;
   - **professionals** : un agent de support (rôle `support`) et un administrateur de plateforme (`platform_admin`) créés par le script de secrets et d'amorçage de la Task 13 ; identifiants et TOTP transmis à l'utilisateur hors dépôt (voir [RUNBOOKS](../../RUNBOOKS.md), « Code à usage unique (TOTP) »).
4. **Code OTP** : en recette, le code à 6 chiffres envoyé à l'inscription ou à la connexion se lit par le simulateur de Keycloak (`GET /realms/patients/sms-simulator/messages?phone=<numéro>` si activé dans l'overlay de recette, sinon voir RUNBOOKS) ; **aucun SMS réel** tant que REV-11-011 et l'agrégateur ne sont pas en place.
5. **Lecture des SMS simulés dans Mailpit** (D8) : ouvrir Mailpit (URL de la Task 13) ; les SMS de Notification (changement de numéro, suppression demandée, suppression effective) y sont déposés comme des messages d'objet « SMS », destinataire `<numéro>@sms.seneya.local` (par exemple `+22507000001@sms.seneya.local`), texte brut en ASCII de 160 caractères au plus. Recherche : barre de Mailpit (`to:+22507000001@sms.seneya.local`) ou API `GET /api/v1/search?query=to:<destinataire>`. Aucun SMS de bienvenue n'existe.
6. **Jeux de données** : fictifs ; un enfant de moins de 18 ans (date de naissance fictive, par exemple 2018-05-12) et un parent âgé pour CT-13-006. Aucune donnée réelle.
7. **Volets mobiles** (CT-13-014, 023, 025) : application Patient (APK Release de la CI) sur **émulateur Android** (`HEALTHY_KC_HOSTNAME` adapté à l'hôte de recette) ou **appareil réel** fourni par l'utilisateur ; mesure de démarrage par `Healthy.Mobile/scripts/measure-android.ps1` sur l'appareil réel (CT-13-025). Compilation iOS : `mobile-ios.yml` déclenché manuellement sur la branche.
8. **Poste** : navigateur (deux profils ou une fenêtre privée pour jouer deux patients à la fois) ; sous WSL, Docker pour les cas automatisés d'intégration (copie du dépôt hors de `/mnt/c`, projet compose distinct, voir iteration-12).

## Cas de test

| CT | Cas | Couvre | Tâche | Type | Profil | Test automatisé ou procédure | Statut |
| --- | --- | --- | --- | --- | --- | --- | --- |
| CT-13-001 | Fin d'inscription : profil créé au premier enregistrement, téléphone repris du compte, `patient.registered`, jeton suivant porteur de `patient_id` | US-001, D6 | 5, 6, 9, 10 | Auto (API, intégration Keycloak, E2E) + Manuel | Patiente principale | `Healthy.Patient.Api.Tests` et `Healthy.Patient.IntegrationTests` (nom exact à compléter), parcours `Healthy.E2E` (nom exact à compléter) ; pas-à-pas « Inscription et profil » | À jouer |
| CT-13-002 | Date de naissance de moins de 18 ans refusée avec l'invitation à se faire ajouter comme proche | US-001 c4, RG-003 | 5, 10 | Auto (Domain, API) + Manuel | Patiente principale | `Healthy.Patient.Domain.Tests`, `Healthy.Patient.Api.Tests` (`patient.underage`, nom exact à compléter) ; pas-à-pas « Inscription et profil » | À jouer |
| CT-13-003 | Consentements initiaux : textes affichés, `terms_of_use` et `data_processing` accordés ; sans eux, seule la recherche est proposée ; version inconnue refusée | RG-009, D4 | 7, 10 | Auto (API) + Manuel | Patiente principale | `Healthy.Compliance.Api.Tests` (`compliance.unknown_consent_version`, nom exact à compléter) ; pas-à-pas « Consentements initiaux » | À jouer |
| CT-13-004 | Profil sans sexe : `missingFields` le signale, bandeau « profil incomplet » | US-003 c1 (partiel, D1), RG-005 | 5, 10 | Auto (Domain, API, Vitest) + Manuel | Patiente principale | `Healthy.Patient.Domain.Tests`, `Healthy.Patient.Api.Tests`, specs Vitest de `patient-web` (noms exacts à compléter) ; pas-à-pas « Profil et couverture » | À jouer |
| CT-13-005 | Numéro CMU saisi : affiché avec la mention « non vérifiée » ; assurance avec assureur et échéance | US-003 c2, RG-006 | 5, 10 | Auto (API, Vitest) + Manuel | Patiente principale | `Healthy.Patient.Api.Tests`, specs Vitest de `patient-web` (noms exacts à compléter) ; pas-à-pas « Profil et couverture » | À jouer |
| CT-13-006 | Ajout d'un enfant comme représentant légal, d'un parent âgé comme aidant ; modification et retrait ; retrait refusé s'il laisse un mineur sans représentant légal | US-004, RG-003, RG-004 | 5, 10 | Auto (Domain, API) + Manuel | Patiente principale | `Healthy.Patient.Domain.Tests`, `Healthy.Patient.Api.Tests` (`patient.last_legal_representative`, nom exact à compléter) ; pas-à-pas « Proches » | À jouer |
| CT-13-007 | Second responsable ajouté par numéro ; troisième refusé ; numéro inconnu : réponse indistinguable | US-004 c2, RG-004, D3 | 5, 10 | Auto (Domain, API) + Manuel | Patiente principale, second responsable | `Healthy.Patient.Domain.Tests`, `Healthy.Patient.Api.Tests` (`patient.guardian_limit_reached`, `404` identique, nom exact à compléter) ; pas-à-pas « Proches » | À jouer |
| CT-13-008 | Aidant : consentements du proche en lecture seule (modification refusée, `403` ou code dédié) ; représentant légal : modification permise | US-004 c3, RG-004, D5 | 7, 10 | Auto (API Compliance, intégration de la projection) + Manuel | Représentante légale, aidante | `Healthy.Compliance.Api.Tests` (`compliance.consent_requires_legal_representative`), `Healthy.Shared.Infrastructure.IntegrationTests` (projection) (noms exacts à compléter) ; pas-à-pas « Consentements » | À jouer |
| CT-13-009 | Retrait puis rétablissement du consentement au traitement des données ; statut et événements publiés | US-005, D4 | 7, 10 | Auto (API, contrat d'événement) + Manuel | Patiente principale | `Healthy.Compliance.Api.Tests`, `Healthy.Shared.ArchitectureTests` (contrat `compliance.consent-*`) (noms exacts à compléter) ; pas-à-pas « Consentements » | À jouer |
| CT-13-010 | Demande de suppression : date d'effet à +30 jours, sessions fermées, SMS ; refus si seul représentant légal d'un proche | US-006, RG-007, D10 | 6, 8, 10 | Auto (Domain, API, intégration) + Manuel | Patiente principale, représentante légale seule | `Healthy.Patient.Domain.Tests`, `Healthy.Patient.Api.Tests` (`patient.deletion_blocked_by_dependent`, `patient.deletion_already_requested`), `Healthy.Patient.IntegrationTests` (noms exacts à compléter) ; pas-à-pas « Suppression de compte » | À jouer |
| CT-13-011 | Reconnexion pendant le délai : demande annulée, bandeau affiché | RG-007, D10 | 6, 10 | Auto (intégration) + Manuel | Patiente principale | `AccountDeletionTests.Given_DeletionRequested_When_TheSameTokenCallsAgain_Then_ItStaysPendingAndAReconnectionCancelsIt` (la réponse de la première requête après reconnexion porte `deletionCancelledAt`, nul avant) ; domaine : `PatientAccountTests.Given_PendingDeletion_When_Cancelling_Then_ActiveAgain`, `Given_ActivePatientNeverCancelled_…`, `Given_CancelledThenRequestedAgain_…` ; pas-à-pas « Suppression de compte » (bandeau « suppression annulée » montré une fois par date `deletionCancelledAt`) | À jouer |
| CT-13-012 | Échéance atteinte (horloge avancée) : données anonymisées, compte Keycloak supprimé, SMS de confirmation, consentements conservés ; exécution unique avec deux instances | US-006 c1, RG-007, D10 | 6, 7, 8 | Auto (intégration) | Patiente de test (horloge injectée) | `Healthy.Patient.IntegrationTests`, `Healthy.Compliance.IntegrationTests`, `Healthy.Notification.IntegrationTests` (noms exacts à compléter) | À jouer |
| CT-13-013 | Support : recherche par téléphone (identité, téléphone masqué sauf 2 chiffres, statut) ; aucun résultat ; consultation au journal d'audit ; refus sans `support` ni `platform_admin` | US-016 (patients), RG-019, POL-193 | 6, 12 | Auto (API, intégration) + Manuel | Agent de support | `Healthy.Patient.Api.Tests`, `Healthy.Patient.IntegrationTests`, `Healthy.Compliance.IntegrationTests` (journal) (noms exacts à compléter) ; pas-à-pas « Support » | À jouer |
| CT-13-014 | Nouveau téléphone, même numéro : un OTP suffit, profil, proches et consentements retrouvés | US-018 c1 | 10, 11 | Manuel (appareil ou second navigateur) | Patiente principale | Pas-à-pas « Nouveau téléphone, même numéro » | À jouer |
| CT-13-015 | Numéro perdu : changement par le support, SMS aux deux numéros, anciennes sessions fermées, connexion avec le nouveau numéro, action au journal d'audit | US-018 c2, RG-080, D9 | 6, 8, 9, 12 | Auto (intégration, E2E) + Manuel | Patiente principale, agent de support | `Healthy.Patient.IntegrationTests`, `Healthy.E2E` (noms exacts à compléter) ; pas-à-pas « Numéro perdu » | À jouer |
| CT-13-016 | Nouveau numéro déjà utilisé par un autre compte : refusé (`409`) | US-018 c3 | 6, 12 | Auto (API) + Manuel | Agent de support | `Healthy.Patient.Api.Tests` (`patient.phone_already_used`, nom exact à compléter) ; pas-à-pas « Numéro perdu » | À jouer |
| CT-13-017 | Matrice des politiques des nouvelles routes (soi, proche représentant légal, aidant, autre patient : `404`, professionnel, rôle de plateforme, anonyme) ; égalité `x-policy` | POL-120, POL-193, POL-100 | 3, 5, 6, 7 | Auto (API, `ContractCoverageTests`) | Sans objet | `ContractCoverageTests` de Patient et Compliance, tests de matrice des politiques (noms exacts à compléter) | À jouer |
| CT-13-018 | Isolation : un patient ne lit ni n'écrit le profil, les proches ou les consentements d'un autre (RLS par `app.patient_id`, tests croisés entre deux patients) | P4, D6 | 5, 7 | Auto (intégration) | Patient sans lien | Patient : `PatientRlsIsolationTests` (`Coverages`, `DeletionRequests`, `Dependencies`), `PatientsTableRlsTests` (`Patients`, RLS forcée : `Given_TwoPatients_When_EachReadsPatients_…`, `…_BModifiesOrDeletes…`, `Given_ASubjectOnly_…`, `Given_FirstCall_…`, `Given_ADependentCreation_…`, `Given_NoPatientContext_When_InsertingAPerson_…`, `Given_GuardiansOfAChild_…`, `Given_PhoneOfAnotherAccount_When_SearchingByPhone_…`, `Given_PatientNumbers_…`, `Given_NoSystemScope_…`, `Given_ForcedRls_When_ReadingTheSupportView_…`, `Given_TheMigratedDatabase_…`), `PatientsRlsAccessPathsTests` (routes héritées, compteur annuel, routes `/me`, portée système) et `PatientSystemAccessArchitectureTests` ; Compliance : `ConsentsApiTests.Given_ConsentOfAnotherPatient_When_ReadingOrRevoking_Then_NotFoundAndRlsHidesTheRow` | À jouer |
| CT-13-019 | Synchronisation Keycloak : `patient_id` posé, téléphone changé, sessions révoquées, compte supprimé ; rejeu depuis la DLQ sans effet de bord ; Keycloak indisponible : reprise puis DLQ | D6, D9, D10 | 4, 6 | Auto (intégration Keycloak) | Sans objet | `IdentityAdminKeycloakTests` (adaptateur contre l'image du dépôt) et `IdentitySyncBrokerKeycloakTests` (RabbitMQ réel et Keycloak réel) : `Given_PatientRegisteredOnTheBroker_When_TheConsumerRuns_Then_PatientIdIsInKeycloakAndInTheNextIssuedToken` (claim `patient_id` dans un jeton émis par le parcours OTP), `Given_RealSessionAndPhoneDeletionEvents_When_ConsumersRun_Then_PhoneChangesSessionIsClosedAndKeycloakAccountIsDeleted`, `Given_RealSession_When_LogoutAllSessionsIsCalled_Then_TheRefreshTokenIsRefusedAfterHavingWorked`, `Given_KeycloakDown_When_RegisteredIsConsumed_Then_RetriedThenDeadLetteredAndReplayedFromTheDlqAppliesTheEffectExactlyOnce` | À jouer |
| CT-13-020 | SMS : un SMS par événement de D8, au bon destinataire, aucun en double au rejeu, numéro masqué dans les journaux, gabarit sans donnée de santé | D8 | 8 | Auto (Notification, intégration) | Sans objet | `Healthy.Notification.Application.Tests` : `SmsTemplatesTests` (`Given_Template_When_Rendered_Then_AsciiOnlyAndAtMost160Characters`, `…_NoPhoneNumberNorHealthData`), `SmsDispatcherTests` (`Given_SmsAlreadySent_When_Replayed_Then_NothingIsSent`, `Given_SenderFailure_When_Sending_Then_ExceptionPropagatesAndNothingIsLogged`, `Given_SuccessAndFailure_When_Logging_Then_PhoneIsMaskedAndTextIsNeverLogged`), `SmsEventHandlersTests` (`Given_PhoneChanged_When_Handling_Then_BothNumbersGetAnSmsAndTheContactIsUpdated`, `Given_AccountDeleted_When_Handling_Then_SmsIsSentBeforeTheContactIsPurged`, `Given_PatientRegistered_When_Handling_Then_PhoneIsProjectedWithoutAnySms`) ; `Healthy.Notification.Infrastructure.Tests` : `SmsConsumedEventsContractTests`, `SmsInfrastructureTests` ; `Healthy.Notification.IntegrationTests` : `SmsConsumersTests` (`Given_PhoneChanged_When_EventDeliveredTwice_Then_OneSmsPerNumberAndTheContactHoldsTheNewNumber`, `Given_DeletionRequested_When_EventDeliveredTwice_Then_SingleSmsWithTheEffectiveDate`, `Given_AccountDeleted_When_EventDeliveredTwice_Then_ConfirmationSmsThenContactPurgedAndNoSecondSms`, `Given_SmsProviderDown_When_DeletionRequestedIsConsumed_Then_RetriedThenDeadLetteredWithoutLogOrSms`, `Given_PatientRegistered_When_Consumed_Then_PhoneIsProjectedAndNoWelcomeSmsIsSent`) ; contrôle manuel dans Mailpit lors de CT-13-010 et CT-13-015 (destinataire `<numéro sans +>@sms.seneya.local`, objet `SMS`) | À jouer |
| CT-13-021 | Parcours de bout en bout sur la pile complète : inscription, profil, consentements, proche, retrait d'un consentement, demande de suppression puis annulation ; support : recherche et changement de numéro | US-001 à 006, 016, 018 | 9 | Auto (E2E) | Sans objet | `Healthy.E2E.Tests.PatientAccountE2ETests` : `Given_NewPatient_When_RunningTheAccountJourney_Then_ProfileConsentsDependentAndDeletionCancellationWork` (inscription par OTP simulé, `patient.underage` puis profil valide, jeton rafraîchi jusqu'à `patient_id` en 30 s, `getConsentRequirements` puis `grantConsent` version `2026-12`, proche, retrait et rétablissement, suppression refusée tant que le proche existe puis acceptée, SMS lu dans Mailpit, reconnexion OTP : `deletionCancelledAt` renseigné), `Given_RegisteredPatient_When_SupportChangesThePhone_Then_BothNumbersGetAnSmsAndOldSessionsAreRefused` (recherche par téléphone masqué, `409`, SMS aux deux numéros, anciennes sessions refusées, connexion avec le nouveau numéro), `Given_PatientAccountRoutes_When_CalledWithoutToken_Then_TheGatewayRefusesWith401` ; routage : `Healthy.Gateway.Tests` (`PlatformRoutingTests`, `SupportRoutingTests.Given_PatientAccountPath_When_Proxying_Then_TheOwningServiceAnswers`) | À jouer |
| CT-13-022 | Contrats d'événements : chaque événement publié ici conforme à sa fiche (champs, classification, règle 6.3 précisée) | Catalogue § 6 | 3, 5, 6, 7 | Auto (tests de contrat) | Sans objet | `Healthy.Shared.ArchitectureTests` (`PlatformEventContractTests` : `Given_PlatformEvent_When_ReadingPublicProperties_Then_TheyAreExactlyTheFieldsOfTheCatalogueCard`, `Given_PlatformEvent_When_ReadingClassification_Then_ItIsTheOneOfTheCatalogueCard`, 32 événements) ; côté consommateur Notification : `Healthy.Notification.Infrastructure.Tests.Sms.SmsConsumedEventsContractTests` (`Given_SmsEvent_When_ReadingTheSubscriptions_Then_QueueAndTypeAreThoseOfTheCatalogue`, `Given_PhoneEvents_When_ReadingTheirFields_Then_PhoneNumbersAppearInTheRegisteredAndChangedEventsOnly`) | À jouer |
| CT-13-023 | Écrans `patient-web`, application Patient et Support du back-office lisibles et utilisables (états vides, erreurs traduites, `fr` et `en`, plein soleil et gros caractères sur mobile) | Spécifications § 5, D11 | 10, 11, 12 | Manuel | Patiente principale, agent de support | Pas-à-pas « Écrans et mobile » | À jouer |
| CT-13-024 | Limites d'OTP : plafond par adresse IP et plafond global refusés avec le message de RG-002 | REV-11-011 | 4 | Auto (JUnit, intégration Keycloak) | Sans objet | `Healthy.Keycloak/healthy-keycloak-sms-otp` : tests JUnit et `…IT.java` (noms exacts à compléter), `./mvnw -B verify` | À jouer |
| CT-13-025 | Mobile : jeton expiré rafraîchi une fois et requête rejouée ; compilation iOS (`mobile-ios.yml`) ; mesure de démarrage sur appareil réel | REV-11-008, CT-11-017, réserve de l'itération 11 | 11 | Auto (Core, `mobile-ios.yml`) + Manuel (appareil) | Utilisateur (appareil réel) | `Healthy.Mobile.Core.Tests` (`BearerTokenHandlerTests.Given_ExpiredAccessToken_When_Sending_Then_RefreshedOnceAndRetried`), `mobile-ios.yml` ; pas-à-pas « Mobile » | À jouer |
| CT-13-026 | Recette k3s : fusion sur `develop`, images publiées, digests mis à jour sur `deploy/recette`, Flux applique, Job de migrations, smoke test vert ; restauration après suppression d'un pod | D13, D14 | 13 | Manuel (constat) + Auto (smoke test) | Utilisateur (accès au cluster) | `deploy/scripts/smoke-recette.sh`, job `k8s` de la CI ; pas-à-pas « Environnement k3s » | À jouer |

## Pas-à-pas des cas manuels

**Environnement** (valeurs réelles à la Task 13) : URL de `patient-web`, du back-office, de Mailpit et de la Gateway de l'environnement k3s (voir « Prérequis », point 1). Les libellés ci-dessous sont indicatifs, à confirmer aux Tasks 10 à 12 (français ; bascule `en` par le sélecteur de langue). Règles de l'itération 12 à constater partout : formulaires affichés à la demande, messages de succès et d'erreur visibles sans défilement, champs obligatoires signalés, libellés et codes d'erreur traduits, fil d'Ariane sur le web.

### Inscription et profil (CT-13-001, 002)
- **Profil** : patiente principale (`+225 07 00 00 00 01`). **Préconditions** : environnement déployé, smoke test vert, Mailpit ouvert.
1. Ouvrir `patient-web`, **Se connecter**, saisir le numéro ; lire le code dans le simulateur (prérequis 4), le saisir (champ unique à 6 chiffres) ; le compte est créé.
2. Fin d'inscription : l'écran de **profil** s'ouvre avant l'accès au reste. Saisir une date de naissance de moins de 18 ans : refus avec le message invitant un adulte à ajouter la personne comme proche (`patient.underage`).
3. Saisir une date de naissance adulte, nom, prénom, puis **Enregistrer** : le profil est créé ; le téléphone affiché est celui du compte (non modifiable dans le formulaire).
4. Attendu : le portail rafraîchit le jeton (message « création en cours » au-delà de 30 s) ; le jeton suivant porte `patient_id`.

### Consentements initiaux (CT-13-003)
- **Profil** : patiente principale. **Préconditions** : profil créé, aucun consentement.
1. L'écran des consentements affiche les textes `terms_of_use` et `data_processing` (version `2026-12`). Valider sans cocher : refus ; la navigation ne propose que la recherche.
2. Accorder les deux consentements : accès au reste de l'application. Sur **Consentements** : date et version affichées.
3. Contrôle de la version inconnue : cas automatisé seulement (le client n'envoie que la version en vigueur).
4. Retrait après l'inscription (D4) : sur **Consentements**, retirer `data_processing` : aucune redirection vers l'inscription, la navigation (profil, proches, consentements, suppression) reste accessible et un bandeau « Consentement retiré » (lien **Gérer mes consentements**) rappelle que seule la recherche est possible ; rétablir le consentement : le bandeau disparaît. La redirection vers `/onboarding/consents` ne joue que si les deux consentements n'ont jamais été accordés.

### Profil et couverture (CT-13-004, 005)
- **Profil** : patiente principale. **Préconditions** : profil créé sans sexe.
1. Écran **Profil** : bandeau « profil incomplet » listant le champ manquant (sexe). Renseigner sexe, adresse, commune (liste du référentiel), contact d'urgence : le bandeau disparaît.
2. Écran **Couverture** : saisir un numéro CMU : affiché avec la mention « non vérifiée ». Ajouter une assurance avec assureur et échéance : même mention.

### Proches (CT-13-006, 007)
- **Profil** : patiente principale (représentante légale), second responsable (`+225 07 00 00 00 02`, compte déjà inscrit). **Préconditions** : les deux comptes existent.
1. Écran **Proches**, **Ajouter un proche** (formulaire à la demande) : un enfant de moins de 18 ans, relation « enfant », représentant légal ; puis un parent âgé, aidant. Les deux apparaissent avec leur relation.
2. **Modifier** la relation d'un proche, puis **Retirer** le parent âgé (accepté). Tenter de retirer le dernier représentant légal de l'enfant : refus motivé (`patient.last_legal_representative`).
3. **Ajouter un second responsable** de l'enfant : saisir `+225 07 00 00 00 02` et la nature (représentant légal) : accepté. Tenter un troisième responsable : refus (`patient.guardian_limit_reached`).
4. Saisir un numéro sans compte (`+225 07 00 00 00 99`) : la réponse est identique à celle d'un numéro existant refusé (même message ; ne rien déduire de l'existence du numéro).

### Consentements (CT-13-008, 009)
- **Profil** : représentante légale, aidante (second compte, ajoutée comme aidante d'un proche). **Préconditions** : un proche avec les deux comptes rattachés.
1. Représentante légale, **Consentements**, sélection du proche : retirer son consentement au traitement des données (confirmation), constater le statut retiré et la date ; **Rétablir** : nouveau consentement accordé, l'historique est conservé. Pendant le retrait, aucune redirection vers l'inscription : navigation intacte et bandeau « Consentement retiré » (D4).
2. Aidante, mêmes écrans pour le même proche : la liste est visible, **aucun bouton** de retrait ni de rétablissement (lecture seule) ; un appel direct est refusé (`compliance.consent_requires_legal_representative`).
3. Contrôle des événements : cas automatisé (CT-13-022).

### Suppression de compte (CT-13-010, 011)
- **Profil** : patiente principale ; représentante légale seule d'un proche. **Préconditions** : un compte secondaire jetable pour la suppression effective.
1. Compte avec un proche dont il est la seule représentante légale : **Supprimer mon compte** : refus motivé (`patient.deletion_blocked_by_dependent`).
2. Compte sans proche ou avec un autre responsable : **Supprimer mon compte**, confirmation explicite ; l'écran affiche la date d'effet (+30 jours) ; la session est fermée. Mailpit : SMS à `<numéro>@sms.seneya.local` donnant la date d'effet et le moyen d'annuler.
3. Se reconnecter par OTP avant l'échéance : bandeau « suppression annulée » ; le profil, les proches et les consentements sont intacts ; une nouvelle demande est possible.
4. L'anonymisation à l'échéance (CT-13-012) n'est pas jouée à la main (30 jours) ; constat par les tests d'intégration.

### Support (CT-13-013)
- **Profil** : agent de support (`support`), puis un compte sans ce rôle. **Préconditions** : un patient inscrit (`+225 07 00 00 00 01`).
1. Back-office, menu **Support**, recherche patients : saisir le numéro en E.164 (format guidé) : la fiche affiche identité, téléphone **masqué sauf les 2 derniers chiffres**, statut, proches sans détail, date d'inscription. Saisir un numéro inconnu ou partiel : « Aucun résultat ».
2. Contrôler la ligne `support-view` du journal d'audit (requête SQL de [RUNBOOKS](../../RUNBOOKS.md)).
3. Sans rôle `support` ni `platform_admin` : le menu est absent et l'accès direct est refusé.

### Nouveau téléphone, même numéro (CT-13-014)
- **Profil** : patiente principale avec profil, un proche et ses consentements. **Préconditions** : appareil ou navigateur différent.
1. Sur un second navigateur (ou l'application Patient sur un autre appareil), se connecter avec le même numéro : un OTP suffit.
2. Attendu : profil, proches et consentements retrouvés sans nouvelle inscription.

### Numéro perdu (CT-13-015, 016)
- **Profil** : patiente principale (`+225 07 00 00 00 01`, connectée sur un navigateur), agent de support. **Préconditions** : un second compte (`+225 07 00 00 00 05`) existe.
1. Back-office, **Support** : ouvrir la fiche, **Changer le numéro**, saisir `+225 07 00 00 00 04` et les éléments vérifiés (obligatoires), confirmer.
2. Mailpit : un SMS à l'ancien et un SMS au nouveau numéro (`@sms.seneya.local`, prérequis 5).
3. La session ouverte de la patiente est fermée à sa prochaine requête ; connexion par OTP avec `+225 07 00 00 00 04` : profil, proches et consentements retrouvés. Ligne `support-change-phone` au journal d'audit.
4. Refaire un changement vers `+225 07 00 00 00 05` (déjà utilisé) : refus traduit (`409`, `patient.phone_already_used`), aucune modification.

### Écrans et mobile (CT-13-023)
Parcourir **Profil**, **Couverture**, **Proches**, **Consentements**, **Supprimer mon compte** sur `patient-web` et sur l'application Patient (émulateur ou appareil réel), puis la fiche Support du back-office, en `fr` puis `en` : états vides, erreurs traduites, aucune couleur hors charte ; sur mobile, gros caractères (taille de police système agrandie) et lisibilité en plein soleil (luminosité maximale, ou thème à fort contraste).

### Mobile (CT-13-025)
1. Application Patient, connexion ; laisser expirer le jeton d'accès (plus de 5 minutes) puis ouvrir **Profil** : la requête aboutit sans reconnexion (REV-11-008).
2. `mobile-ios.yml` déclenché manuellement sur la branche : compilation verte (CT-11-017) ; consigner l'échec éventuel comme anomalie de l'itération 11.
3. Sur appareil réel : `pwsh Healthy.Mobile/scripts/measure-android.ps1` ; consigner la mesure de démarrage.

### Environnement k3s (CT-13-026)
1. Après la fusion d'une PR sur `develop` : `images.yml` publie les images ; `flux get images all` puis `flux get kustomizations` montrent la mise à jour des digests sur `deploy/recette` et l'application par Flux ; relever la durée totale.
2. Le Job de migrations est `Complete` ; `bash deploy/scripts/smoke-recette.sh https://<hôte de recette>` est vert.
3. Supprimer un pod d'un service (`kubectl delete pod …`) : il est recréé et le service répond de nouveau (santé de la Gateway).

## Synthèse de la campagne

À renseigner à la Task 14 : volets automatisés (nombre de tests par solution, E2E, Vitest, JUnit), volets manuels (dates, joueur), anomalies (RCT-13-xx), limites (agrégateur SMS non branché, textes juridiques provisoires, mesure sur appareil réel) et décision de sortie proposée.

| Volet | Constat |
| --- | --- |
| Cas automatisés | À constater (CI de la PR) |
| Cas manuels | À jouer sur l'environnement k3s |
| Décision | En attente |

## Anomalies

Aucune à ce stade ; les anomalies de la campagne seront tracées dans la note de réalisation, section « Retours de recette » (RCT-13-01 et suivantes).

## Annexe : tests automatisés des tâches 10 à 12

| Cas | Tests (Vitest ou xUnit) |
| --- | --- |
| CT-13-002, 003 | `OnboardingProfileComponent` : `Given_ADateOfBirthUnder18_When_Saving_Then_TheInvitationToAddAsADependentIsShownOnScreenAndNothingIsSent`, `Given_TheClaimDoesNotAppearIn30Seconds_When_Saving_Then_CreationInProgressIsShownAndContinueRetriesThenOpensTheNextStep` ; `OnboardingConsentsComponent` : `Given_NothingAccepted_When_Submitting_Then_RefusedWithAMessageAndNoCall`, `Given_BothTextsAccepted_When_Submitting_Then_BothConsentsAreGrantedForTheDisplayedVersionAndTheAccessIsOpened` ; mobile : `OnboardingViewModelTests` |
| CT-13-004, 005 | `ProfileComponent` : `Given_AProfileWithoutSex_When_Rendered_Then_TheIncompleteBannerListsTheMissingField` ; `CoverageComponent` : `Given_CoveragesWithAndWithoutInsurerAndExpiry_When_Rendered_Then_EachIsShownWithTheNotVerifiedMention` ; mobile : `ProfileViewModelTests` |
| CT-13-006, 007 | `DependentsComponent` : `Given_TheLastLegalRepresentativeOfAMinor_When_Removing_Then_TheTranslatedRefusalIsShownAndTheDependentStays`, `Given_AThirdGuardian_When_Adding_Then_TheLimitRefusalIsTranslated`, `Given_APhoneWithoutAccount_When_Adding_Then_TheAnswerIsTheGenericNotFoundMessageWithoutRevealingAnything` ; mobile : `DependentsViewModelTests` |
| CT-13-008, 009 | `ConsentsComponent` : `Given_ADependentOfWhomIAmOnlyTheCarer_When_Selecting_Then_TheScreenIsReadOnlyWithoutAnyButton`, `Given_TheDataProcessingConsent_When_RevokingThenRestoring_Then_TheStatusFollowsAndTheHistoryIsKept` ; mobile : `ConsentsViewModelTests` |
| CT-13-010, 011 | `AccountDeletionComponent` : `Given_TheOnlyLegalRepresentativeOfADependent_When_Deleting_Then_TheMotivatedRefusalIsShownAndNoDateIsShown` ; `PatientSession` : `Given_ANewCancellationDate_When_Loading_Then_TheNoticeIsShownOnceForThatDate` ; mobile : `AccountDeletionViewModelTests` |
| REV-11-008 | `BearerTokenHandlerTests.Given_ExpiredAccessToken_When_Sending_Then_RefreshedOnceAndRetried`, `Given_SecondUnauthorized_When_Sending_Then_NoThirdAttempt` |
| CT-13-013, 015, 016, 025 (Support) | `SupportPatientSearchComponent` : `Given_ValidPhoneWithoutAccount_When_Searched_Then_ShowsNoResult`, `Given_ExistingAccount_When_Searched_Then_ShowsMaskedPhoneOnly`, `Given_NoIdentityCheck_When_Submitted_Then_BlockedNoConfirmationNoCall`, `Given_PhoneAlreadyUsed409_When_Submitted_Then_TranslatedErrorShownInTheFormAndFormStaysOpen` |
