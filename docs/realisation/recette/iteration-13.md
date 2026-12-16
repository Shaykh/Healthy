# Cahier de recette - Iteration 13 : Comptes patients et environnement de recette

Périmètre : fin d'inscription du patient (profil, âge minimal, consentements initiaux), couverture déclarative, proches et second responsable, consentements (retrait, rétablissement), demande de suppression de compte (annulation par reconnexion, anonymisation à l'échéance), support des comptes patients (recherche par téléphone, changement de numéro), SMS par Notification (simulateur dans Mailpit), synchronisation du claim `patient_id` ; reprises de l'itération 11 (REV-11-008, REV-11-011, CT-11-017, mesure sur appareil réel) ; environnement de recette k3s et déploiement continu. Plan : [planning/iteration-13-comptes-patients-et-recette.md](../../../planning/iteration-13-comptes-patients-et-recette.md) ; note : [implementation-notes/iteration-13.md](../implementation-notes/iteration-13.md) ; matrice : [matrice-tracabilite.md](matrice-tracabilite.md).

Statut de la campagne : **préparée** (Task 14, 14/12/2026) ; cas automatisés **Auto** (résultat constaté par la CI de la PR, ou validé en local, voir la note) ; cas manuels **À jouer** sur le cluster k3s. **Le cluster k3s est installé (v1.37.3+k3s1, WSL), déployé par images locales le 14/12/2026 (smoke test vert et restauration d'un pod constatés par l'agent), puis redéployé le 15/12/2026 depuis le commit `9112ecb` (smoke test vert)** ; le déploiement continu par Flux reste à prouver ; la procédure est dans [RUNBOOKS](../../RUNBOOKS.md), « Cluster de recette k3s et Flux ».

## Principe

- Les cas **manuels** (volets navigateur patient et back-office, Mailpit, application Patient sur émulateur ou appareil réel) sont joués par l'utilisateur **sur l'environnement de recette k3s** (D13), sauf les volets mobiles ; les autres sont **automatisés** : leur résultat est constaté par la CI de la PR (jobs `backend`, `integration`, `web`, `mobile`, `keycloak`, `k8s`, `e2e`).
- Chaque cas cite l'exigence (critère du plan, décision `D<n>`, US, règle de gestion) et la tâche qui le livre.
- Statuts : **Auto** (prouvé par un test automatisé, nom cité), **À jouer** (cas ou volet manuel), **À jouer après la fusion** (déploiement continu), puis OK, KO, Non joué (avec justification) une fois la campagne jouée. « Auto + À jouer » : volet automatisé prouvé, volet manuel à jouer.
- **Critères reportés** (D1), vérifiés à l'itération 16 : US-003 c1 (profil incomplet à la réservation ; ici l'indicateur `missingFields`), US-004 c1 (choix du proche à la réservation), US-005 c1 (réservation conditionnée au consentement ; ici statut et événements), US-006 c2 (rendez-vous futurs avant suppression), US-016 (rendez-vous sans motif). La matrice porte les renvois.
- Les SMS sont **simulés** (D8) : aucun SMS réel n'est envoyé ; ils se lisent dans Mailpit (voir « Prérequis », point 5).
- **Aucune donnée de santé** dans un événement, un journal ou un SMS de test ; numéros fictifs `+225 07 00 00 00 xx` seulement.

## Prérequis de l'environnement de recette

L'environnement de cette itération est le **cluster k3s** (D13, D14) ; installation, secrets, TLS et Flux : [RUNBOOKS](../../RUNBOOKS.md), « Cluster de recette k3s et Flux ». La pile locale ([environnement-recette-locale.md](environnement-recette-locale.md)) ne sert qu'aux volets mobiles (point 7). L'environnement ASP.NET du cluster est **`Staging`** (jamais `Production` : les simulateurs de SMS, de stockage et d'administration Keycloak y sont refusés).

1. **Accès depuis Windows** (à refaire après chaque redémarrage de WSL, l'adresse change) :
   - Relever l'adresse de l'Ingress, dans un terminal WSL : `kubectl -n kube-system get svc traefik -o jsonpath='{.status.loadBalancer.ingress[0].ip}'` (le 15/12/2026 : `172.17.243.7`). **`127.0.0.1` ne fonctionne pas** : WSL ne relaie pas vers Windows les ports 80 et 443 de l'Ingress (constaté : aucune réponse).
   - Ouvrir le Bloc-notes **en administrateur**, éditer `C:\Windows\System32\drivers\etc\hosts`, ajouter une ligne (adresse relevée) : `172.17.243.7 api.recette.seneya.local auth.recette.seneya.local backoffice.recette.seneya.local patient.recette.seneya.local pro.recette.seneya.local mail.recette.seneya.local s3.recette.seneya.local`, enregistrer, puis `ipconfig /flushdns`.
   - Importer l'autorité de recette (`C:\Cheick\healthy\deploy\tls\ca.crt`, non versionnée, générée par `deploy/scripts/create-tls-recette.sh`) dans les **racines de confiance**, dans un PowerShell sans droits d'administrateur : `Import-Certificate -FilePath C:\Cheick\healthy\deploy\tls\ca.crt -CertStoreLocation Cert:\CurrentUser\Root`, puis répondre **Oui** à l'avertissement de Windows. Par l'assistant (double-clic sur le fichier), choisir explicitement **Placer tous les certificats dans le magasin suivant** : *Autorités de certification racines de confiance* ; le choix automatique la range dans les *Autorités intermédiaires* et le navigateur garde son alerte (constaté le 15/12/2026). Fermer toutes les fenêtres du navigateur puis le rouvrir (Edge et Chrome lisent ce magasin ; Firefox : importer le fichier dans ses propres paramètres de certificats).
   - Vérifier : `https://api.recette.seneya.local/health` s'ouvre **sans alerte de certificat** et répond `Healthy` ; dans WSL, `bash deploy/scripts/smoke-recette.sh` est vert.

   | Application | URL |
   | --- | --- |
   | Web patient | `https://patient.recette.seneya.local` |
   | Back-office | `https://backoffice.recette.seneya.local` |
   | Mailpit (SMS simulés) | `https://mail.recette.seneya.local` |
   | Keycloak (simulateur d'OTP) | `https://auth.recette.seneya.local` |
   | Gateway | `https://api.recette.seneya.local` (santé : `/health`) |
   | Portail pro, MinIO | `https://pro.recette.seneya.local`, `https://s3.recette.seneya.local` (hors campagne) |

2. **Version testée** : images construites localement depuis le commit `9112ecb` de la branche `iteration/13_comptes_patients` et chargées dans k3s (`deploy/scripts/deploy-local-images.sh --build --restart`, 15/12/2026) ; le déploiement par Flux n'a lieu qu'après la fusion (CT-13-026, partie 1). Avant de jouer, dans WSL : `kubectl -n healthy get pods` (tous `Running` et prêts) et `kubectl -n healthy get jobs` (`migrations` à `Complete`). Reporter le commit dans le tableau « Campagne ».
3. **Comptes professionnels** (realm `professionals`, créés par l'import du realm de recette ; aucun utilisateur de développement ni client `healthy-e2e`, D13) : `recette-support` (rôle `support`), `recette-verifier` (rôle `verifier`, sert de compte **sans** droit de support), `recette-admin` (`platform_admin`, non utilisé ici). Mot de passe commun : `HEALTHY_RECETTE_PASSWORD` du fichier local **non versionné** `deploy/secrets.recette.env`, transmis hors dépôt. À la première connexion, Keycloak peut demander de configurer un code TOTP (application d'authentification) : suivre l'écran, voir [RUNBOOKS](../../RUNBOOKS.md), « Code à usage unique (TOTP) ». Les **comptes patients** n'existent pas à l'avance : voir « Jeu de données et ordre de jeu ».
4. **Code OTP d'un patient** (inscription et connexion) : aucun SMS réel n'est envoyé. Après avoir demandé le code, ouvrir dans un **autre onglet** `https://auth.recette.seneya.local/realms/patients/sms-simulator/messages?phone=%2B2250700000001` (remplacer la fin par le numéro joué ; `%2B` est le « + ») : la réponse liste les messages du numéro, **le plus récent en dernier** ; le code à 6 chiffres y figure. Il est valable **5 minutes** et accepte **3 essais** ; au-delà, redemander un code.
5. **SMS de Notification dans Mailpit** (D8) : ouvrir `https://mail.recette.seneya.local`. Les SMS (changement de numéro, suppression demandée, suppression effective) y arrivent comme des messages d'objet **« SMS »**, destinataire **numéro sans le « + »** suivi de `@sms.seneya.local`, par exemple `2250700000001@sms.seneya.local` ; texte brut ASCII de 160 caractères au plus. Filtrer avec la barre de recherche : `to:2250700000001@sms.seneya.local`. L'OTP de connexion n'y figure **pas** (point 4), et aucun SMS de bienvenue n'existe.
6. **Données** : fictives seulement (voir « Jeu de données ») ; aucune donnée réelle, aucune donnée de santé.
7. **Volets mobiles** (CT-13-023 mobile, CT-13-025 point 1, CT-13-014 en variante) : l'émulateur Android n'atteint pas l'Ingress de k3s et l'APK Release refuse le trafic en clair ; ces volets se jouent donc sur la **pile locale Compose** avec une compilation **Debug** sur émulateur, **en dernier** :
   1. Dans WSL, arrêter k3s (conflit de ports) : `sudo systemctl stop k3s && sudo /usr/local/bin/k3s-killall.sh`.
   2. Démarrer la pile locale avec Keycloak joignable depuis l'émulateur : `HEALTHY_KC_HOSTNAME=http://10.0.2.2:8080 docker compose -f docker-compose.yml -f docker-compose.full.yml up -d --build` (copie WSL du dépôt, voir [environnement-recette-locale.md](environnement-recette-locale.md)) ; le code OTP se lit alors à `http://localhost:8080/realms/patients/sms-simulator/messages?phone=%2B225…`.
   3. Émulateur démarré, sous Windows : `dotnet build Healthy.Mobile/src/Healthy.Mobile.Patient -f net10.0-android -c Debug -t:Run`.
   4. Après les volets mobiles : `docker compose -f docker-compose.yml -f docker-compose.full.yml down`, puis `sudo systemctl start k3s` ; attendre les pods prêts et refaire le smoke test.

   Les patients de la pile locale sont distincts de ceux du cluster : y inscrire de nouveau un patient (numéro `+225 07 00 00 00 01` possible). Mesure de démarrage sur **appareil réel** (APK Release, CT-13-025 point 3) : `pwsh Healthy.Mobile/scripts/measure-android.ps1`. Compilation iOS : `mobile-ios.yml` déclenché manuellement sur la branche (par l'utilisateur).
8. **Poste** : un navigateur avec **deux profils** (ou une fenêtre normale et une fenêtre privée) pour jouer deux patients en même temps ; un terminal WSL avec `kubectl` (journal d'audit, pods).

## Jeu de données et ordre de jeu

**Comptes patients** (fictifs ; chacun s'inscrit lui-même par OTP) :

| Code | Numéro (E.164) | Personne fictive | Rôle dans la campagne | Inscription |
| --- | --- | --- | --- | --- |
| P1 | `+2250700000001` | Aya KOUASSI, née le 14/03/1990 | Patiente principale ; représentante légale d'Awa et de Mariam ; son numéro est changé en P4 (CT-13-015) | Étape 1 (CT-13-001 à 003) |
| P2 | `+2250700000002` | Yao KOUASSI, né le 02/07/1988 | Second représentant légal d'Awa, aidant de Mariam ; joue la suppression et son annulation (CT-13-010, 011) | Étape 0 (préparation) |
| P5 | `+2250700000005` | Ama TRAORE, née le 21/11/1995 | Troisième responsable refusé (CT-13-007) ; numéro déjà utilisé (CT-13-016) | Étape 0 (préparation) |
| P4 | `+2250700000004` | (aucune) | Nouveau numéro de P1 (CT-13-015) : **ne pas inscrire** | Jamais |
| — | `+2250700000099` | (aucune) | Numéro sans compte (CT-13-007) : **ne pas inscrire** | Jamais |

Le numéro `+2250700000003` (patient sans lien) ne sert qu'aux tests automatisés d'isolation (CT-13-018).

**Proches** (créés par P1) : Awa KOUASSI, enfant, née le 12/05/2018 ; Koffi KOUASSI, parent, né le 01/01/1950 ; Mariam KOUASSI, enfant, née le 01/09/2020.

**Ordre de jeu** (chaque étape suppose les précédentes jouées ; ne pas sauter d'étape) :

| Étape | Cas | Compte(s) |
| --- | --- | --- |
| 0 | Préparation : inscription complète de P2 et P5 | P2, P5 |
| 1 | CT-13-002, 001, 003 | P1 |
| 2 | CT-13-004, 005 | P1 |
| 3 | CT-13-006, 007 | P1, P2, P5 |
| 4 | CT-13-008, 009 | P1, P2 |
| 5 | CT-13-010, 011 (et constat Mailpit de CT-13-020) | P1, P2 |
| 6 | CT-13-013 | `recette-support`, `recette-verifier` |
| 7 | CT-13-014 | P1 |
| 8 | CT-13-015, 016 (et constat Mailpit de CT-13-020) | `recette-support`, P1 |
| 9 | CT-13-023 (web et back-office) | P1, `recette-support` |
| 10 | Volets mobiles : CT-13-023 (mobile), CT-13-025 | pile locale (prérequis 7) |
| 11 | CT-13-026 partie 1 | après la fusion |

Pour rejouer la campagne depuis zéro, utiliser d'autres numéros fictifs (`+22507000001xx`) en conservant les rôles.

## Cas de test

| CT | Cas | Couvre | Tâche | Type | Profil | Test automatisé ou procédure | Statut |
| --- | --- | --- | --- | --- | --- | --- | --- |
| CT-13-001 | Fin d'inscription : profil créé au premier enregistrement, téléphone repris du compte, `patient.registered`, jeton suivant porteur de `patient_id` | US-001, D6 | 5, 6, 9, 10 | Auto (API, intégration Keycloak, E2E) + Manuel | Patiente principale | `ProfileAndDependentsTests.Given_NoProfile_When_FirstUpdate_Then_PatientIsCreatedWithTokenPhoneAndRegisteredIsPublished` et `PatientAccountTests.Given_AdultDetails_When_Registering_Then_PatientIsActiveWithPhoneOfTheAccount` (Patient), `IdentitySyncBrokerKeycloakTests.Given_PatientRegisteredOnTheBroker_When_TheConsumerRuns_Then_PatientIdIsInKeycloakAndInTheNextIssuedToken`, E2E `PatientAccountE2ETests.Given_NewPatient_When_RunningTheAccountJourney_Then_ProfileConsentsDependentAndDeletionCancellationWork` ; pas-à-pas « Inscription et profil » | Auto + OK |
| CT-13-002 | Date de naissance de moins de 18 ans refusée avec l'invitation à se faire ajouter comme proche | US-001 c4, RG-003 | 5, 10 | Auto (Domain, API) + Manuel | Patiente principale | `PatientAccountTests.Given_Seventeen_When_Registering_Then_Underage`, `ProfileAndDependentsTests.Given_Seventeen_When_FirstUpdate_Then_UnderageAndNothingIsStored`, `AccountsApiTests.Given_UnderageAdult_When_CreatingTheOwnProfile_Then_400Underage` (`patient.underage`) ; Vitest `OnboardingProfileComponent` (annexe) ; pas-à-pas « Inscription et profil » | Auto + OK |
| CT-13-003 | Consentements initiaux : textes affichés, `terms_of_use` et `data_processing` accordés ; sans eux, seule la recherche est proposée ; version inconnue refusée | RG-009, D4 | 7, 10 | Auto (API) + Manuel | Patiente principale | Compliance : `Given_VersionOtherThanInForce_When_Granting_Then_UnknownConsentVersion`, `Given_UnknownVersion_When_Granting_Then_BadRequest`, `ConsentsApiTests.Given_VersionNotInForce_When_Granting_Then_BadRequestWithStableCode`, `…Given_NoAuthentication_When_GettingRequirements_Then_CurrentTextsAreServed` ; mobile : `RegistrationGateTests` (reprise à l'étape des consentements) ; Vitest `OnboardingConsentsComponent` (annexe) ; pas-à-pas « Consentements initiaux » | Auto + OK |
| CT-13-004 | Profil sans sexe : `missingFields` le signale, bandeau « profil incomplet » | US-003 c1 (partiel, D1), RG-005 | 5, 10 | Auto (Domain, API, Vitest) + Manuel | Patiente principale | `ProfileAndDependentsTests.Given_ProfileWithoutGender_When_Reading_Then_MissingFieldsListsGender`, `Given_NoGender_When_ReadingMissingFields_Then_GenderIsListed` (Domain) ; Vitest `ProfileComponent` (annexe) ; pas-à-pas « Profil et couverture » | Auto + OK |
| CT-13-005 | Numéro CMU saisi : affiché avec la mention « non vérifiée » ; assurance avec assureur et échéance | US-003 c2, RG-006 | 5, 10 | Auto (API, Vitest) + Manuel | Patiente principale | `ProfileAndDependentsTests.Given_Coverages_When_Updating_Then_TheyAreDeclarativeAndNeverVerified`, `Given_UnknownCoverageKind_When_Updating_Then_Refused` ; Vitest `CoverageComponent` (annexe) ; pas-à-pas « Profil et couverture » | Auto + OK |
| CT-13-006 | Ajout d'un enfant comme représentant légal, d'un parent âgé comme aidant ; modification et retrait ; retrait refusé s'il laisse un mineur sans représentant légal | US-004, RG-003, RG-004 | 5, 10 | Auto (Domain, API) + Manuel | Patiente principale | `ProfileAndDependentsTests` : `Given_Minor_When_AddingDependent_Then_NewPersonWithoutAccountAndDependentAddedIsPublished`, `Given_LegalRepresentative_When_UpdatingDependent_Then_ChangedFieldNamesArePublished`, `Given_OnlyLegalRepresentativeOfAMinor_When_Removing_Then_LastLegalRepresentativeAndLinkKept` (`patient.last_legal_representative`), `Given_OtherLegalRepresentativePendingDeletion_When_Removing_Then_LastLegalRepresentativeAndLinkKept` (REV-13-007), `Given_CaregiverIsTheOnlyOtherGuardian_When_LegalRepresentativeRemoves_Then_LastLegalRepresentative`, `Given_Caregiver_When_Removing_Then_NeverBlocked` ; intégration `AccountsApiTests.Given_OtherLegalRepresentativePendingDeletion_When_RemovingTheLinkOrDeletingTheAccount_Then_409LastLegalRepresentativeAndBlockedByDependent` ; pas-à-pas « Proches » | Auto + OK |
| CT-13-007 | Second responsable ajouté par numéro ; troisième refusé ; numéro inconnu : réponse indistinguable | US-004 c2, RG-004, D3 | 5, 10 | Auto (Domain, API) + Manuel | Patiente principale, second responsable | `ProfileAndDependentsTests` : `Given_LegalRepresentative_When_AddingSecondGuardianByPhone_Then_LinkAndEventAreCreated`, `Given_TwoGuardians_When_AddingAThird_Then_LimitReached` (`patient.guardian_limit_reached`), `Given_UnknownNumberOrOutOfScopeDependent_When_AddingGuardian_Then_IdenticalNotFound`, `Given_PhoneOfAnAccountPendingDeletion_When_AddingAsSecondGuardian_Then_NotFoundAndNothingPublished` (REV-13-007 : un compte en attente de suppression n'est pas désignable) ; intégration `AccountsApiTests.Given_PhoneOfAnAccountPendingDeletion_When_AddingAsSecondGuardian_Then_404IndistinguishableFromUnknownAndNoLink`, `PatientsTableRlsTests.Given_GuardianCandidateSearch_When_PhoneOfPendingOrDeletedAccount_Then_OnlyAnActiveAccountIsReturned` ; pas-à-pas « Proches » | Auto + OK |
| CT-13-008 | Aidant : consentements du proche en lecture seule (modification refusée, `403` ou code dédié) ; représentant légal : modification permise | US-004 c3, RG-004, D5 | 7, 10 | Auto (API Compliance, intégration de la projection) + Manuel | Représentante légale, aidante | Compliance : `Given_Caregiver_When_GrantingForDependent_Then_ForbiddenRequiresLegalRepresentative`, `ConsentsApiTests.Given_LegalRepresentativeAndCaregiver_When_ActingForTheDependent_Then_OnlyTheRepresentativeCanWrite`, `…Given_DependentEvents_When_Consumed_Then_GuardianshipDrivesTheAccess` ; projection : `GuardianshipProjectionTests` (`Healthy.Shared.Infrastructure.IntegrationTests`) ; pas-à-pas « Consentements » | Auto + OK |
| CT-13-009 | Retrait puis rétablissement du consentement au traitement des données ; statut et événements publiés | US-005, D4 | 7, 10 | Auto (API, contrat d'événement) + Manuel | Patiente principale | `ConsentsApiTests.Given_PatientGrantsBothConsents_When_Listing_Then_CompleteAndEventsInOutbox`, `…Given_RevokedConsent_When_GrantedAgain_Then_HistoryKeptAndNewActiveRow`, Compliance `Given_MyActiveConsent_When_Revoking_Then_RevokedAndKept` ; contrat des événements : `PlatformEventContractTests` (`Healthy.Shared.ArchitectureTests`) ; pas-à-pas « Consentements » | Auto + OK |
| CT-13-010 | Demande de suppression : date d'effet à +30 jours, sessions fermées, SMS ; refus si seul représentant légal d'un proche | US-006, RG-007, D10 | 6, 8, 10 | Auto (Domain, API, intégration) + Manuel | Patiente principale, représentante légale seule | Patient : `Given_Account_When_RequestingDeletion_Then_PendingThirtyDaysAndEventPublished`, `Given_SoleLegalRepresentative_When_RequestingDeletion_Then_Blocked` (`patient.deletion_blocked_by_dependent`), `Given_PendingDeletion_When_RequestingAgain_Then_AlreadyRequested` (`patient.deletion_already_requested`), `Given_OtherLegalRepresentativePendingDeletion_When_RequestingDeletion_Then_BlockedByDependent` et `Given_OtherLegalRepresentativeActive_When_RequestingDeletion_Then_Accepted` (REV-13-007), `Given_TwoLegalRepresentativesBothDue_When_Processing_Then_OnlyTheLastOneAnonymisesTheMinor`, `Given_DeletionRequested_When_Syncing_Then_SessionsAreClosed` ; `AccountDeletionTests.Given_DeletionRequestedAndPhoneChanged_When_IdentityHandlersRun_Then_SessionsAreClosedAndThePhoneFollowsAndReplayIsHarmless` ; SMS : `SmsConsumersTests.Given_DeletionRequested_When_EventDeliveredTwice_Then_SingleSmsWithTheEffectiveDate` ; pas-à-pas « Suppression de compte » | Auto + OK |
| CT-13-011 | Reconnexion pendant le délai : demande annulée, bandeau affiché | RG-007, D10 | 6, 10 | Auto (intégration) + Manuel | Patiente principale | `AccountDeletionTests.Given_DeletionRequested_When_TheSameTokenCallsAgain_Then_ItStaysPendingAndAReconnectionCancelsIt` (la réponse de la première requête après reconnexion porte `deletionCancelledAt`, nul avant) ; domaine : `PatientAccountTests.Given_PendingDeletion_When_Cancelling_Then_ActiveAgain`, `Given_ActivePatientNeverCancelled_…`, `Given_CancelledThenRequestedAgain_…` ; pas-à-pas « Suppression de compte » (bandeau « suppression annulée » montré une fois par date `deletionCancelledAt`) | Auto + OK |
| CT-13-012 | Échéance atteinte (horloge avancée) : données anonymisées, compte Keycloak supprimé, SMS de confirmation, consentements conservés ; exécution unique avec deux instances | US-006 c1, RG-007, D10 | 6, 7, 8 | Auto (intégration) | Patiente de test (horloge injectée) | `AccountDeletionTests.Given_DueDeletion_When_TwoInstancesRunConcurrently_Then_TheAccountIsAnonymisedExactlyOnceAndKeycloakAccountIsDeleted`, `…Given_DueDeletion_When_ADependentHasAnotherGuardian_Then_OnlyTheOrphanDependentIsAnonymised` ; Application : `Given_DueAccountWithDependents_When_Processing_Then_AnonymisedLinksRemovedAndOnlySoleDependentAnonymised`, `Given_RowLockedByAnotherInstance_When_Processing_Then_NothingIsDone` ; Compliance : `ConsentsApiTests.Given_AccountDeletedEvent_When_Published_Then_ConsentsAreKept` ; Notification : `SmsConsumersTests.Given_AccountDeleted_When_EventDeliveredTwice_Then_ConfirmationSmsThenContactPurgedAndNoSecondSms` | Auto |
| CT-13-013 | Support : recherche par téléphone (identité, téléphone masqué sauf 2 chiffres, statut) ; aucun résultat ; consultation au journal d'audit ; refus sans `support` ni `platform_admin` | US-016 (patients), RG-019, POL-193 | 6, 12 | Auto (API, intégration) + Manuel | Agent de support | `AccountsApiTests.Given_Support_When_SearchingViewingAndChangingThePhone_Then_PhoneIsMaskedConflictIsRefusedAndAuditEventsAreInTheOutbox`, Application : `Given_Account_When_SupportViewsIt_Then_PhoneIsMaskedAndTheViewIsAudited`, `Given_NoMatch_When_SupportSearches_Then_EmptyListAndAuditWithoutThePhone`, `Given_UnknownAccount_When_SupportViewsIt_Then_NotFoundAndNothingIsAudited` ; journal : `AdminAuditConsumerTests.Given_SameEventDeliveredTwice_When_Consumed_Then_SingleAuditRow` ; Vitest `SupportPatientSearchComponent` (annexe) ; pas-à-pas « Support » | Auto + OK |
| CT-13-014 | Nouveau téléphone, même numéro : un OTP suffit, profil, proches et consentements retrouvés | US-018 c1 | 10, 11 | Manuel (appareil ou second navigateur) | Patiente principale | Pas-à-pas « Nouveau téléphone, même numéro » | OK |
| CT-13-015 | Numéro perdu : changement par le support, SMS aux deux numéros, anciennes sessions fermées, connexion avec le nouveau numéro, action au journal d'audit | US-018 c2, RG-080, D9 | 6, 8, 9, 12 | Auto (intégration, E2E) + Manuel | Patiente principale, agent de support | `Given_FreeNumber_When_SupportChangesPhone_Then_PhoneChangedAndAuditArePublishedAndResponseIsMasked`, `IdentitySyncBrokerKeycloakTests.Given_RealSessionAndPhoneDeletionEvents_When_ConsumersRun_Then_PhoneChangesSessionIsClosedAndKeycloakAccountIsDeleted`, `SmsConsumersTests.Given_PhoneChanged_When_EventDeliveredTwice_Then_OneSmsPerNumberAndTheContactHoldsTheNewNumber`, E2E `PatientAccountE2ETests.Given_RegisteredPatient_When_SupportChangesThePhone_Then_BothNumbersGetAnSmsAndOldSessionsAreRefused` ; pas-à-pas « Numéro perdu » | Auto + OK |
| CT-13-016 | Nouveau numéro déjà utilisé par un autre compte : refusé (`409`) | US-018 c3 | 6, 12 | Auto (API) + Manuel | Agent de support | `Given_NewPhoneOfAnotherActiveAccount_When_SupportChangesPhone_Then_ConflictAndNothingPublished` (`patient.phone_already_used`, `409`), `AccountsApiTests.Given_Support_When_SearchingViewingAndChangingThePhone_…` ; Vitest `SupportPatientSearchComponent.Given_PhoneAlreadyUsed409_…` ; pas-à-pas « Numéro perdu » | Auto + OK |
| CT-13-017 | Matrice des politiques des nouvelles routes (soi, proche représentant légal, aidant, autre patient : `404`, professionnel, rôle de plateforme, anonyme) ; égalité `x-policy` | POL-120, POL-193, POL-100 | 3, 5, 6, 7 | Auto (API, `ContractCoverageTests`) | Sans objet | `ContractCoverageTests.Given_ExposedRoutes_When_ComparedToContractAndLegacyList_Then_EveryRouteIsCoveredAndTheListStaysCurrent` (Patient, Compliance, Gateway), `PolicyCoverageTests` (`Healthy.Shared.Web.Tests`, politique d'une route égale à son `x-policy`) ; matrices : `ConsentsApiTests.Given_LegalRepresentativeAndCaregiver_…`, `Given_Caregiver_When_GrantingForDependent_Then_ForbiddenRequiresLegalRepresentative`, `Given_SupportRole_When_Listing_Then_OutOfScope`, `AccountsApiTests.Given_Support_When_SearchingViewingAndChangingThePhone_…` | Auto |
| CT-13-018 | Isolation : un patient ne lit ni n'écrit le profil, les proches ou les consentements d'un autre (RLS par `app.patient_id`, tests croisés entre deux patients) | P4, D6 | 5, 7 | Auto (intégration) | Patient sans lien | Patient : `PatientRlsIsolationTests` (`Coverages`, `DeletionRequests`, `Dependencies`), `PatientsTableRlsTests` (`Patients`, RLS forcée : `Given_TwoPatients_When_EachReadsPatients_…`, `…_BModifiesOrDeletes…`, `Given_ASubjectOnly_…`, `Given_FirstCall_…`, `Given_ADependentCreation_…`, `Given_NoPatientContext_When_InsertingAPerson_…`, `Given_GuardiansOfAChild_…`, `Given_PhoneOfAnotherAccount_When_SearchingByPhone_…`, `Given_PatientNumbers_…`, `Given_NoSystemScope_…`, `Given_ForcedRls_When_ReadingTheSupportView_…`, `Given_TheMigratedDatabase_…`), `PatientsRlsAccessPathsTests` (routes héritées, compteur annuel, routes `/me`, portée système) et `PatientSystemAccessArchitectureTests` ; Compliance : `ConsentsApiTests.Given_ConsentOfAnotherPatient_When_ReadingOrRevoking_Then_NotFoundAndRlsHidesTheRow` | Auto |
| CT-13-019 | Synchronisation Keycloak : `patient_id` posé, téléphone changé, sessions révoquées, compte supprimé ; rejeu depuis la DLQ sans effet de bord ; Keycloak indisponible : reprise puis DLQ | D6, D9, D10 | 4, 6 | Auto (intégration Keycloak) | Sans objet | `IdentityAdminKeycloakTests` (adaptateur contre l'image du dépôt) et `IdentitySyncBrokerKeycloakTests` (RabbitMQ réel et Keycloak réel) : `Given_PatientRegisteredOnTheBroker_When_TheConsumerRuns_Then_PatientIdIsInKeycloakAndInTheNextIssuedToken` (claim `patient_id` dans un jeton émis par le parcours OTP), `Given_RealSessionAndPhoneDeletionEvents_When_ConsumersRun_Then_PhoneChangesSessionIsClosedAndKeycloakAccountIsDeleted`, `Given_RealSession_When_LogoutAllSessionsIsCalled_Then_TheRefreshTokenIsRefusedAfterHavingWorked`, `Given_KeycloakDown_When_RegisteredIsConsumed_Then_RetriedThenDeadLetteredAndReplayedFromTheDlqAppliesTheEffectExactlyOnce` ; rejeu hors ordre (REV-13-002) : `Given_OlderPhoneChangedReplayed_When_Consumed_Then_KeycloakReceivesTheCurrentPhoneOfTheDatabase`, `Given_DeletionCancelled_When_DeletionRequestedIsReplayed_Then_NoSessionIsClosed`, et sur le courtier et Keycloak réels `Given_OlderPhoneChangedReplayedOnTheBroker_When_TheConsumerRuns_Then_KeycloakKeepsTheCurrentPhoneOfTheDatabase` | Auto |
| CT-13-020 | SMS : un SMS par événement de D8, au bon destinataire, aucun en double au rejeu, numéro masqué dans les journaux, gabarit sans donnée de santé | D8 | 8 | Auto (Notification, intégration) | Sans objet | `Healthy.Notification.Application.Tests` : `SmsTemplatesTests` (`Given_Template_When_Rendered_Then_AsciiOnlyAndAtMost160Characters`, `…_NoPhoneNumberNorHealthData`), `SmsDispatcherTests` (`Given_SmsAlreadySent_When_Replayed_Then_NothingIsSent`, `Given_SenderFailure_When_Sending_Then_ExceptionPropagatesAndNothingIsLogged`, `Given_SuccessAndFailure_When_Logging_Then_PhoneIsMaskedAndTextIsNeverLogged`), `SmsEventHandlersTests` (`Given_PhoneChanged_When_Handling_Then_BothNumbersGetAnSmsAndTheContactIsUpdated`, `Given_AccountDeleted_When_Handling_Then_SmsIsSentBeforeTheContactIsPurged`, `Given_PatientRegistered_When_Handling_Then_PhoneIsProjectedWithoutAnySms`) ; `Healthy.Notification.Infrastructure.Tests` : `SmsConsumedEventsContractTests`, `SmsInfrastructureTests` ; `Healthy.Notification.IntegrationTests` : `SmsConsumersTests` (`Given_PhoneChanged_When_EventDeliveredTwice_Then_OneSmsPerNumberAndTheContactHoldsTheNewNumber`, `Given_DeletionRequested_When_EventDeliveredTwice_Then_SingleSmsWithTheEffectiveDate`, `Given_AccountDeleted_When_EventDeliveredTwice_Then_ConfirmationSmsThenContactPurgedAndNoSecondSms`, `Given_SmsProviderDown_When_DeletionRequestedIsConsumed_Then_RetriedThenDeadLetteredWithoutLogOrSms`, `Given_PatientRegistered_When_Consumed_Then_PhoneIsProjectedAndNoWelcomeSmsIsSent`) ; contrôle manuel dans Mailpit lors de CT-13-010 et CT-13-015 (destinataire `<numéro sans +>@sms.seneya.local`, objet `SMS`) | Auto + OK |
| CT-13-021 | Parcours de bout en bout sur la pile complète : inscription, profil, consentements, proche, retrait d'un consentement, demande de suppression puis annulation ; support : recherche et changement de numéro | US-001 à 006, 016, 018 | 9 | Auto (E2E) | Sans objet | `Healthy.E2E.Tests.PatientAccountE2ETests` : `Given_NewPatient_When_RunningTheAccountJourney_Then_ProfileConsentsDependentAndDeletionCancellationWork` (inscription par OTP simulé, `patient.underage` puis profil valide, jeton rafraîchi jusqu'à `patient_id` en 30 s, `getConsentRequirements` puis `grantConsent` version `2026-12`, proche, retrait et rétablissement, suppression refusée tant que le proche existe puis acceptée, SMS lu dans Mailpit, reconnexion OTP : `deletionCancelledAt` renseigné), `Given_RegisteredPatient_When_SupportChangesThePhone_Then_BothNumbersGetAnSmsAndOldSessionsAreRefused` (recherche par téléphone masqué, `409`, SMS aux deux numéros, anciennes sessions refusées, connexion avec le nouveau numéro), `Given_PatientAccountRoutes_When_CalledWithoutToken_Then_TheGatewayRefusesWith401` ; routage : `Healthy.Gateway.Tests` (`PlatformRoutingTests`, `SupportRoutingTests.Given_PatientAccountPath_When_Proxying_Then_TheOwningServiceAnswers`) | Auto |
| CT-13-022 | Contrats d'événements : chaque événement publié ici conforme à sa fiche (champs, classification, règle 6.3 précisée) | Catalogue § 6 | 3, 5, 6, 7 | Auto (tests de contrat) | Sans objet | `Healthy.Shared.ArchitectureTests` (`PlatformEventContractTests` : `Given_PlatformEvent_When_ReadingPublicProperties_Then_TheyAreExactlyTheFieldsOfTheCatalogueCard`, `Given_PlatformEvent_When_ReadingClassification_Then_ItIsTheOneOfTheCatalogueCard`, 32 événements) ; côté consommateur Notification : `Healthy.Notification.Infrastructure.Tests.Sms.SmsConsumedEventsContractTests` (`Given_SmsEvent_When_ReadingTheSubscriptions_Then_QueueAndTypeAreThoseOfTheCatalogue`, `Given_PhoneEvents_When_ReadingTheirFields_Then_PhoneNumbersAppearInTheRegisteredAndChangedEventsOnly`) | Auto |
| CT-13-023 | Écrans `patient-web`, application Patient et Support du back-office lisibles et utilisables (états vides, erreurs traduites, `fr` et `en`, plein soleil et gros caractères sur mobile) | Spécifications § 5, D11 | 10, 11, 12 | Manuel | Patiente principale, agent de support | Pas-à-pas « Écrans et mobile » | OK |
| CT-13-024 | Limites d'OTP : plafond par adresse IP et plafond global refusés avec le message de RG-002 | REV-11-011 | 4 | Auto (JUnit, intégration Keycloak) | Sans objet | `Healthy.Keycloak/healthy-keycloak-sms-otp` : `SendCeilingsIT.Given_PerAddressCeiling_When_OneAddressRequestsManyNumbers_Then_RefusedAndForgedHeaderIgnored`, `…Given_TrustedProxy_When_ForwardedAddressesDiffer_Then_CeilingAppliesPerClientAddress`, `…Given_GlobalHourlyCeiling_When_ReachedByDifferentAddresses_Then_EveryoneRefused` ; JUnit : `ClientAddressResolverTest`, `OtpServiceTest.Given_SameAddress_When_LimitReachedAcrossNumbers_Then_RefusedWithRetryTimeAndNoSms` ; `./mvnw -B verify` | Auto |
| CT-13-025 | Mobile : jeton expiré rafraîchi une fois et requête rejouée ; compilation iOS (`mobile-ios.yml`) ; mesure de démarrage sur appareil réel | REV-11-008, CT-11-017, réserve de l'itération 11 | 11 | Auto (Core, `mobile-ios.yml`) + Manuel (appareil) | Utilisateur (appareil réel) | `Healthy.Mobile.Core.Tests` : `BearerTokenHandlerTests.Given_ExpiredAccessToken_When_Sending_Then_RefreshedOnceAndRetried` ; reprise d'inscription : `RegistrationGateTests.Given_ProfileButNoConsentEver_When_Evaluating_Then_NeedsConsents`, `…Given_ConsentsRevokedAfterRegistration_When_Evaluating_Then_CompleteAndNoRedirect`, `…Given_ConsentsStageResumed_When_Onboarding_Then_StartsAtConsentsWithTexts` ; `mobile-ios.yml` (manuel) ; mesure sur appareil réel ; pas-à-pas « Mobile » | Auto + OK |
| CT-13-026 | Recette k3s : fusion sur `develop`, images publiées, digests mis à jour sur `deploy/recette`, Flux applique, Job de migrations, smoke test vert ; restauration après suppression d'un pod | D13, D14 | 13 | Manuel (constat) + Auto (smoke test) | Utilisateur (accès au cluster) | `deploy/scripts/smoke-recette.sh`, `deploy/scripts/validate-k8s.sh` (job `k8s` de la CI : `kustomize build` + `kubeconform -strict`, Auto) ; pas-à-pas « Environnement k3s » | Partie 1 : À jouer après la fusion ; partie 2 : OK (constaté par l'agent le 14/12/2026 : smoke test vert, pod `patient-api` recréé et prêt en 15 s) |

## Pas-à-pas des cas manuels

Libellés en français (bascule `en` par le sélecteur **Langue** de l'en-tête). Règles de l'itération 12 à constater partout : formulaires affichés à la demande, messages de succès et d'erreur visibles sans défilement, champs obligatoires signalés, libellés et codes d'erreur traduits, fil d'Ariane sur le back-office. Un écart se note dans « Campagne » avec un identifiant `ANO-13-xxx` et se décrit dans « Anomalies ».

**Connexion d'un patient** (utilisée dans toutes les étapes) : ouvrir `https://patient.recette.seneya.local` : le site redirige vers l'écran de connexion Seneya (Keycloak) ; saisir le numéro au format international (`+2250700000001`), valider ; lire le code (prérequis 4), le saisir, valider. **Déconnexion** : bouton **Se déconnecter** de l'en-tête (à côté de « Connecté en tant que … »). Pour jouer deux patients **en même temps** sans se déconnecter, chaque patient a sa propre session de navigateur. Répartition conseillée : **P1** dans le profil de navigateur n° 1 (fenêtre normale), **P2** dans le profil n° 2 (Edge ou Chrome : *Ajouter un profil*), les autres connexions ponctuelles (P5, variantes de CT-13-014 et CT-13-015) dans une **fenêtre InPrivate** fermée après usage (toutes les fenêtres InPrivate ouvertes partagent la même session ; **Se déconnecter** puis une nouvelle connexion convient aussi).

### Étape 0 : préparation (P2, P5)

| # | Action | Résultat attendu |
| --- | --- | --- |
| 1 | Profil de navigateur n° 2 : connexion avec P2 (`+2250700000002`) | Le compte est créé ; accueil « Compte créé, inscription à terminer » ; **Terminer mon inscription** ouvre l'écran **Votre profil** |
| 2 | Saisir Prénom `Yao`, Nom `KOUASSI`, Date de naissance `02/07/1988`, Sexe `Homme` ; **Enregistrer et continuer** | L'écran **Vos consentements** s'ouvre (au-delà de 30 s, message « création en cours » puis **Continuer**) |
| 3 | Cocher **J'ai lu et j'accepte** pour les deux textes ; **Valider mes consentements** | Accueil avec la navigation **Mon profil**, **Mes proches**, **Mes consentements**, **Supprimer mon compte** |
| 4 | Fenêtre InPrivate : refaire 1 à 3 avec P5 (`+2250700000005`, `Ama TRAORE`, `21/11/1995`, `Femme`) ; fermer la fenêtre InPrivate | P5 inscrit et complet |

### CT-13-002, CT-13-001 : inscription et profil (étape 1, P1)

| # | Action | Résultat attendu |
| --- | --- | --- |
| 1 | Profil de navigateur n° 1 : connexion avec P1 (`+2250700000001`) ; **Terminer mon inscription** | Compte créé ; accueil « Compte créé, inscription à terminer », puis l'écran **Votre profil** ; **aucun menu de navigation** n'est affiché tant que l'inscription n'est pas terminée |
| 2 | Saisir Prénom `Aya`, Nom `KOUASSI`, Date de naissance `12/05/2010` (moins de 18 ans) ; **Enregistrer et continuer** | **CT-13-002** : refus affiché sous le formulaire : « Vous devez avoir 18 ans pour créer un compte. Un adulte peut ajouter cette personne comme proche depuis son propre compte. » ; on reste sur l'écran |
| 3 | Corriger la date en `14/03/1990` ; **laisser Sexe à « Non renseigné »** (utile pour CT-13-004) ; **Enregistrer et continuer** | **CT-13-001** : « Profil enregistré. » ; le téléphone affiché est `+2250700000001`, non modifiable ; l'écran **Vos consentements** s'ouvre (au-delà de 30 s : « création en cours » puis **Continuer**, qui finit par ouvrir l'étape suivante) |

### CT-13-003 : consentements initiaux (étape 1, P1)

| # | Action | Résultat attendu |
| --- | --- | --- |
| 1 | Sur **Vos consentements** : lire les deux textes (conditions d'utilisation, traitement des données personnelles) | Les deux textes sont affichés avec leur version `2026-12` |
| 2 | Sans rien cocher, **Valider mes consentements** | Refus avec un message ; on reste sur l'écran |
| 3 | Dans la barre d'adresse, ouvrir `https://patient.recette.seneya.local/profile` | Retour à l'écran des consentements (l'inscription n'est pas terminée) |
| 4 | Cocher les deux **J'ai lu et j'accepte** ; **Valider mes consentements** | « Consentements enregistrés. » ; accueil avec la navigation complète |
| 5 | **Mes consentements** | Les deux consentements « Accordé le <date> (version 2026-12) » |
| 6 | **Retirer** « Traitement des données personnelles », confirmer | Statut « Retiré » ; **aucune** redirection vers l'inscription ; bandeau « Consentement retiré » (« seule la recherche de professionnels est possible ») avec le lien **Gérer mes consentements** ; la navigation reste accessible |
| 7 | **Rétablir** ce consentement | « Consentement rétabli. » ; le bandeau disparaît |

Le refus d'une version inconnue n'est pas jouable à la main (le client n'envoie que la version en vigueur) : prouvé par les tests cités.

### CT-13-004, CT-13-005 : profil et couverture (étape 2, P1)

| # | Action | Résultat attendu |
| --- | --- | --- |
| 1 | **Mon profil** | **CT-13-004** : bandeau « Profil incomplet » listant **Sexe** et seulement lui |
| 2 | **Modifier mon profil** : Sexe `Femme`, Adresse `Rue des Jardins`, Commune (choisir dans la liste), contact d'urgence `Yao KOUASSI` `+2250700000002` ; **Enregistrer** | « Profil enregistré. » ; le bandeau disparaît |
| 3 | Section **Couverture** (dans **Mon profil**) : **Ajouter une couverture**, Type `CMU`, Numéro `CMU-000123` ; **Enregistrer** | **CT-13-005** : « Couverture ajoutée. » ; la ligne porte la mention « Non vérifiée » |
| 4 | **Ajouter une couverture**, Type `Assurance`, sans Assureur ; **Enregistrer** | Refus : « L'assureur est obligatoire pour une assurance. » |
| 5 | Assureur `Assurance Fictive`, Numéro `AF-42`, Valable jusqu'au `31/12/2027` ; **Enregistrer** | Ligne avec l'assureur, « Valable jusqu'au 31/12/2027 » et « Non vérifiée » |

### CT-13-006, CT-13-007 : proches (étape 3, P1, P2, P5)

| # | Action | Résultat attendu |
| --- | --- | --- |
| 1 | P1, **Mes proches** | « Vous n'avez pas encore de proche. » |
| 2 | **Ajouter un proche** : `Awa KOUASSI`, née le `12/05/2018`, Relation `Enfant`, cocher **Je suis son représentant légal** ; **Enregistrer** | **CT-13-006** : « Proche ajouté. » ; Awa apparaît, rôle « Représentant légal » |
| 3 | **Ajouter un proche** : `Koffi KOUASSI`, né le `01/01/1950`, Relation `Parent`, **sans** cocher la case ; **Enregistrer** | Koffi apparaît, rôle « Aidant » |
| 4 | Koffi, **Modifier** : Relation `Autre` ; **Enregistrer** | « Proche modifié. » ; la relation affichée change |
| 5 | Koffi, **Retirer**, confirmer | « Proche retiré. » ; Koffi disparaît de la liste |
| 6 | Awa, **Retirer**, confirmer | Refus traduit (dernier représentant légal d'un mineur, `patient.last_legal_representative`) ; Awa reste |
| 7 | Awa, **Ajouter un second responsable** : `+2250700000002`, Nature `Représentant légal` ; **Ajouter le responsable** | **CT-13-007** : « Second responsable ajouté. » |
| 8 | Profil n° 2 : P2, **Mes proches** | Awa apparaît chez P2, rôle « Représentant légal » |
| 9 | P1, Awa, **Ajouter un second responsable** : `+2250700000005` | Refus traduit : deux responsables au plus (`patient.guardian_limit_reached`) |
| 10 | P1, **Ajouter un proche** : `Mariam KOUASSI`, née le `01/09/2020`, `Enfant`, représentante légale ; puis Mariam, **Ajouter un second responsable** : `+2250700000099` | Mariam ajoutée ; pour le numéro sans compte : message générique « introuvable », **sans** indication sur l'existence du numéro ; noter le texte exact |
| 11 | Mariam, **Ajouter un second responsable** : `+2250700000002`, Nature `Aidant` | « Second responsable ajouté. » ; chez P2, Mariam apparaît avec le rôle « Aidant » |

### CT-13-008, CT-13-009 : consentements d'un proche (étape 4, P1, P2)

| # | Action | Résultat attendu |
| --- | --- | --- |
| 1 | P1, **Mes consentements**, Personne concernée : `Mariam KOUASSI` | « Aucun consentement enregistré. » ou liste « Non accordé » ; boutons **Accorder** visibles |
| 2 | **Accorder** « Traitement des données personnelles » | **CT-13-009** : « Consentement accordé. » ; statut « Accordé » |
| 3 | **Retirer**, confirmer | Statut « Retiré », date affichée ; la ligne reste dans **Historique** |
| 4 | **Rétablir** | « Consentement rétabli. » ; nouvelle ligne « Accordé » ; l'historique garde le retrait |
| 5 | P2, **Mes consentements**, Personne concernée : `Mariam KOUASSI` | **CT-13-008** : la liste est visible avec le message « Vous êtes aidant de ce proche… seul un représentant légal peut… » ; **aucun** bouton Accorder, Retirer ou Rétablir |
| 6 | P2, Personne concernée : `Awa KOUASSI` | Boutons présents (P2 est représentant légal d'Awa) |

Le refus d'un appel direct de l'aidant (`compliance.consent_requires_legal_representative`) et les événements publiés sont prouvés par les tests cités (CT-13-008, CT-13-022).

### CT-13-010, CT-13-011 : suppression de compte (étape 5, P1, P2)

| # | Action | Résultat attendu |
| --- | --- | --- |
| 1 | P1, **Supprimer mon compte** | Écran « Ce qui se passe » : effet à 30 jours, annulation par reconnexion, anonymisation, factures conservées |
| 2 | **Supprimer mon compte**, confirmer **Oui, supprimer mon compte** | **CT-13-010** : refus motivé, aucune date affichée (P1 est seule représentante légale de Mariam, `patient.deletion_blocked_by_dependent`) |
| 3 | P2, **Supprimer mon compte**, confirmer | Accepté (Awa garde P1, Mariam n'a P2 que comme aidant) : « Suppression demandée », date d'effet = aujourd'hui + 30 jours ; **Quitter** déconnecte P2 ; recharger la page ramène à l'écran de connexion |
| 4 | Mailpit, filtre `to:2250700000002@sms.seneya.local` | Un SMS d'objet « SMS » donnant la date d'effet et le moyen d'annuler ; aucune donnée de santé |
| 5 | P1, Awa, **Retirer**, confirmer | Refus (`patient.last_legal_representative`) : l'autre représentant légal est en attente de suppression (REV-13-007) |
| 6 | P1, **Ajouter un proche** `Koffi KOUASSI` (parent, aidant), puis **Ajouter un second responsable** : `+2250700000002` | Même message générique « introuvable » qu'à l'étape 3, n° 10 : un compte en attente de suppression n'est pas désignable |
| 7 | P1, Koffi, **Retirer** (remise en état) | Koffi retiré |
| 8 | P2 : connexion par OTP | **CT-13-011** : bandeau « Suppression annulée » (« … annulée par votre reconnexion le <date> … »), bouton **Fermer** ; **Mon profil**, **Mes proches** (Awa, Mariam) et **Mes consentements** intacts |
| 9 | **Fermer** le bandeau, recharger la page | Le bandeau ne revient pas |

L'anonymisation à l'échéance (CT-13-012) n'est pas jouée à la main (30 jours) : prouvée par les tests d'intégration.

### CT-13-013 : support, recherche d'un compte patient (étape 6)

| # | Action | Résultat attendu |
| --- | --- | --- |
| 1 | `https://backoffice.recette.seneya.local`, connexion `recette-support` (TOTP si demandé, prérequis 3) | Menu **Support** visible |
| 2 | **Support**, section **Comptes patients** : saisir `0700000001`, **Rechercher** | Message de format : « Format invalide : saisissez « + », l'indicatif du pays puis le numéro… » ; aucune recherche |
| 3 | Saisir `+2250700000001`, **Rechercher** | Une ligne : identité `Aya KOUASSI`, téléphone **masqué sauf les 2 derniers chiffres** (`…01`), statut « Actif » |
| 4 | **Voir la fiche** | Date de naissance, **Nombre de proches** (2 : Awa, Mariam), **Inscrit le**, téléphone masqué ; aucun détail des proches |
| 5 | Saisir `+2250700000099`, **Rechercher** | « Aucun compte patient pour ce numéro. » |
| 6 | Terminal WSL : `kubectl -n healthy exec postgres-0 -- psql -U postgres -d HealthyCompliance -c "SELECT occurred_at, action, subject_kind, subject_id FROM admin_audit_log ORDER BY occurred_at DESC LIMIT 10;"` | Des lignes `support-view` récentes : au moins une pour le compte de P1, une de sujet `none` pour la recherche sans résultat ; **le numéro saisi n'apparaît nulle part** |
| 7 | **Déconnexion** du back-office ; connexion `recette-verifier` | Pas de menu **Support** |
| 8 | Ouvrir `https://backoffice.recette.seneya.local/support` | Page « Accès refusé » |

### CT-13-014 : nouveau téléphone, même numéro (étape 7, P1)

| # | Action | Résultat attendu |
| --- | --- | --- |
| 1 | Fenêtre InPrivate (ou autre navigateur) : connexion avec P1 (`+2250700000001`) | Un seul code OTP suffit ; aucune étape d'inscription |
| 2 | **Mon profil**, **Mes proches**, **Mes consentements** ; fermer la fenêtre InPrivate | Profil complet (sexe, adresse, couvertures), Awa et Mariam, consentements accordés : tout est retrouvé |

Variante sur l'application Patient (pile locale, prérequis 7) : même résultat attendu.

### CT-13-015, CT-13-016 : numéro perdu (étape 8, `recette-support`, P1)

| # | Action | Résultat attendu |
| --- | --- | --- |
| 1 | P1 reste connectée dans le profil de navigateur n° 1 (ne pas fermer) | — |
| 2 | Back-office, `recette-support`, **Support**, **Comptes patients** : rechercher `+2250700000001`, **Voir la fiche**, **Changer le numéro** | Formulaire : **Nouveau numéro (format E.164)**, **Éléments d'identité vérifiés** |
| 3 | Nouveau numéro `+2250700000005`, Éléments `Date de naissance et nom vérifiés par téléphone` ; **Changer le numéro**, confirmer | **CT-13-016** : « Échec du changement de numéro », message traduit (numéro déjà utilisé, `409`, `patient.phone_already_used`) ; le formulaire reste ouvert ; aucun SMS dans Mailpit |
| 4 | Vider **Éléments d'identité vérifiés**, **Changer le numéro** | « Les éléments d'identité vérifiés sont obligatoires. » ; aucune confirmation proposée |
| 5 | Nouveau numéro `+2250700000004`, Éléments renseignés ; **Changer le numéro** | **CT-13-015** : fenêtre « Confirmer le changement de numéro » (« … deviendra +2250700000004, toutes les sessions seront fermées et les deux numéros recevront un SMS ») |
| 6 | Confirmer | « Numéro modifié » ; la fiche affiche le nouveau numéro masqué (`…04`) |
| 7 | Mailpit : filtres `to:2250700000001@sms.seneya.local` puis `to:2250700000004@sms.seneya.local` | Un SMS d'objet « SMS » à chacun des deux numéros, sans donnée de santé |
| 8 | Profil n° 1 (P1 connectée à l'étape 1) : recharger la page, ou attendre 5 minutes (durée de vie du jeton) puis ouvrir **Mon profil** | Retour à l'écran de connexion : l'ancienne session est fermée |
| 9 | Fenêtre InPrivate : connexion avec `+2250700000001` | Le compte d'Aya n'est **pas** retrouvé : le numéro, libéré, ouvre un **nouveau compte** et l'accueil propose de poursuivre l'inscription (comportement voulu : un numéro réattribué par l'opérateur doit pouvoir s'inscrire) ; ne pas poursuivre, fermer la fenêtre |
| 10 | Profil n° 1 : connexion avec `+2250700000004` | Profil d'Aya, proches et consentements retrouvés ; **Mon profil** affiche `+2250700000004` |
| 11 | Requête du journal d'audit (CT-13-013, n° 6) | Ligne `support-change-phone` pour le compte d'Aya |

Si le n° 9 crée un compte Keycloak sans profil pour `+2250700000001`, c'est sans incidence sur la suite ; le noter dans le commentaire de la campagne.

### CT-13-023 : écrans (étape 9, puis étape 10 pour le mobile)

| # | Action | Résultat attendu |
| --- | --- | --- |
| 1 | `patient-web` (P1, numéro `+2250700000004`) : parcourir **Mon profil** (avec **Couverture**), **Mes proches**, **Mes consentements**, **Supprimer mon compte** en `fr` | États vides et messages lisibles, aucun texte technique ni clé de traduction affichée, couleurs de la charte |
| 2 | Sélecteur **Langue** : `en` ; reparcourir | Tous les libellés et messages d'erreur sont traduits |
| 3 | Back-office, `recette-support`, **Support**, en `fr` puis `en` | Idem |
| 4 | Application Patient (pile locale, prérequis 7) : mêmes écrans | Idem, navigation par onglets utilisable |
| 5 | Réglages Android : taille de police au maximum ; reparcourir | Aucun texte tronqué ni bouton inaccessible |
| 6 | Luminosité au maximum, en extérieur ou thème à fort contraste | Textes lisibles, contrastes suffisants |

### CT-13-025 : mobile (étape 10)

| # | Action | Résultat attendu |
| --- | --- | --- |
| 1 | Application Patient (Debug, émulateur, pile locale) : connexion, ouvrir **Profil** ; attendre **plus de 5 minutes** (durée de vie du jeton d'accès) sans toucher l'application ; rouvrir **Profil** | Le profil s'affiche **sans** demande de reconnexion (jeton rafraîchi, REV-11-008) |
| 2 | Par l'utilisateur : déclencher `mobile-ios.yml` sur la branche dans GitHub Actions | Compilation verte (CT-11-017) ; un échec est consigné comme anomalie |
| 3 | Appareil réel, APK Release : `pwsh Healthy.Mobile/scripts/measure-android.ps1` | Mesure de démarrage consignée dans le commentaire de la campagne |

### CT-13-026 : environnement k3s

**Partie 1 : déploiement continu (À jouer après la fusion sur `develop`).** Exige la fusion de la PR, la publication des images sur GHCR et Flux amorcé sur le dépôt : actions réservées à l'utilisateur (procédure : [RUNBOOKS](../../RUNBOOKS.md), « Cluster de recette k3s et Flux »).

| # | Action | Résultat attendu |
| --- | --- | --- |
| 1 | Amorcer Flux (secrets Git en lecture et en écriture, branche `deploy/recette` créée) ; `flux get sources git` et `flux get kustomizations` | Tous `Ready` |
| 2 | Fusionner une PR sur `develop` ; relever l'heure | `images.yml` publie les 16 images |
| 3 | `flux get images all` | Digests de l'overlay de recette mis à jour par un commit de Flux **sur `deploy/recette`** (jamais sur `develop`) |
| 4 | `flux get kustomizations` ; `kubectl -n healthy get pods` | Révision appliquée ; pods prêts ; relever la durée totale (fusion à pods prêts) |
| 5 | `kubectl -n healthy get jobs` ; `bash deploy/scripts/smoke-recette.sh` | `migrations` à `Complete` ; smoke test vert |

**Partie 2 : restauration après suppression d'un pod (OK, constaté par l'agent le 14/12/2026 : pod `patient-api` supprimé à 18:10:47, nouveau pod prêt à 18:11:02, soit 15 s, smoke test vert).** À rejouer si besoin :

| # | Action | Résultat attendu |
| --- | --- | --- |
| 1 | `bash deploy/scripts/smoke-recette.sh` | Vert |
| 2 | `kubectl -n healthy delete pod -l app.kubernetes.io/name=patient-api` ; `kubectl -n healthy get pods -w` | Le pod est recréé et prêt |
| 3 | `https://api.recette.seneya.local/health` ; smoke test | 200 ; vert |

## Synthèse de la campagne

Statut : **jouée du 15 au 16/12/2026** sur le cluster k3s (volets web et back-office), sur la pile Compose locale avec l'émulateur Android (volets mobiles), sur un appareil Android réel (mesure de démarrage) et par `mobile-ios.yml` (compilation iOS). Seule la partie 1 de CT-13-026 (déploiement continu par Flux) reste à jouer : elle suppose la fusion de la branche.

| Volet | Constat |
| --- | --- |
| Cas automatisés (CT-13-012, 017 à 019, 021, 022, 024 ; volets automatisés des autres cas) | Prouvés par les tests cités ; CI locale complète verte sur `36b9a70` (16/12/2026), les étapes en échec pour cause d'environnement (verrous de fichiers, délais PostgreSQL sous charge) rejouées seules et vertes ; correctif ANO-13-007 vérifié ensuite par les tests Mobile.Core (250) et `dotnet format` ; preuve de référence : la CI de la PR |
| Cas manuels | 19 lignes de campagne jouées sur 20, toutes OK (voir « Campagne ») : CT-13-001 à 011, 013 à 016, 020, 023 (web, back-office, application Patient), 025 (jeton rafraîchi, compilation iOS, mesure sur appareil réel) |
| Anomalies | 7 anomalies et 1 évolution, toutes corrigées et rejouées OK : 1 bloquante (ANO-13-001), 3 majeures (ANO-13-002, 005, 007), 3 mineures (ANO-13-003, 004, 006) ; évolution EVO-13-001 décidée pendant la campagne et réalisée (web et mobile). Chaque correction a commencé par un test rouge |
| Mesure Android (CT-13-025) | Xiaomi M2007J20CG, Android 12 : Patient 31,7 Mo, 1 508 ms, 180,1 Mo ; Pro 29,9 Mo, 1 113 ms, 154,4 Mo ; budgets respectés (la mémoire de Patient est la plus proche de son budget de 200 Mo) |
| CT-13-026 (k3s) | Partie 1 : à jouer après la fusion (Flux, branche `deploy/recette`) ; partie 2 : OK (14/12/2026, 15 s) ; manifestes validés par le job `k8s` |
| Décision | **Proposée** : recette prononcée sans réserve bloquante, sous la seule réserve de CT-13-026 partie 1, à constater après la fusion. Décision à prendre par l'utilisateur |

Constats de fonctionnement retenus pendant la campagne (conformes, sans anomalie) : un numéro libéré par un changement de numéro ouvre un nouveau compte à la connexion suivante (CT-13-015 n° 9) ; l'application mobile montre une carte par consentement et ne détaille pas l'historique, que le web garde (ANO-13-007).

Limites connues : adaptateur HTTP de l'agrégateur SMS non branché (simulateur Mailpit), textes juridiques provisoires (version `2026-12`), cas E2E Directory à rétablir à l'itération 14 ; les volets mobiles se jouent sur la pile Compose locale, l'émulateur n'atteignant pas l'Ingress de k3s.

## Campagne

Une ligne par cas manuel ou volet manuel ; Statut : OK, KO (avec l'anomalie), Bloqué, Non joué (avec la raison). Version jouée : commit `9112ecb` (prérequis 2).

| CT | Volet joué | Statut | Joué par | Le | Anomalie | Commentaire |
| --- | --- | --- | --- | --- | --- | --- |
| CT-13-001 | Inscription et profil | OK | Utilisateur | 15/12/2026 | ANO-13-001 (corrigée avant le jeu) | Joué après le redéploiement de `patient-web` |
| CT-13-002 | Moins de 18 ans | OK | Utilisateur | 15/12/2026 | ANO-13-001 (corrigée avant le jeu) | Joué après le redéploiement de `patient-web` |
| CT-13-003 | Consentements initiaux, retrait et bandeau | OK | Utilisateur | 15/12/2026 | ANO-13-002 | Conforme au pas-à-pas ; remarque : le texte n'est pas montré au rétablissement (ANO-13-002) |
| CT-13-004 | Profil incomplet | OK | Utilisateur | 15/12/2026 |  |  |
| CT-13-005 | Couverture | OK | Utilisateur | 15/12/2026 |  |  |
| CT-13-006 | Proches | OK | Utilisateur | 15/12/2026 | ANO-13-003, ANO-13-004, EVO-13-001 (corrigées, rejoué) | Bouton grisé à deux responsables et détail du proche constatés |
| CT-13-007 | Second responsable | OK | Utilisateur | 15/12/2026 | ANO-13-003, ANO-13-004, EVO-13-001 (corrigées, rejoué) | Bouton grisé à deux responsables et détail du proche constatés |
| CT-13-008 | Aidant en lecture seule | OK | Utilisateur | 15/12/2026 | ANO-13-002 (corrigée avant le jeu) | Lecture du texte permise à l'aidant |
| CT-13-009 | Retrait et rétablissement | OK | Utilisateur | 15/12/2026 | ANO-13-002 (corrigée avant le jeu) | Texte montré avant rétablissement |
| CT-13-010 | Demande de suppression, SMS, REV-13-007 | OK | Utilisateur | 15/12/2026 |  |  |
| CT-13-011 | Annulation par reconnexion | OK | Utilisateur | 15/12/2026 |  |  |
| CT-13-013 | Recherche support et journal d'audit | OK | Utilisateur | 15/12/2026 | ANO-13-005, ANO-13-006 (corrigées, rejoué) | Lignes `support-view` en double du premier essai conservées (journal en ajout seul) |
| CT-13-014 | Même numéro, autre appareil | OK | Utilisateur | 16/12/2026 |  | Volet web ; variante mobile OK le 16/12/2026 (émulateur, pile locale) |
| CT-13-015 | Changement de numéro, SMS, sessions | OK | Utilisateur | 16/12/2026 |  | N° 9 : l'ancien numéro ouvre un nouveau compte (accueil « poursuivre l'inscription »), sans rien du compte d'Aya : conforme |
| CT-13-016 | Numéro déjà utilisé | OK | Utilisateur | 16/12/2026 |  |  |
| CT-13-020 | SMS dans Mailpit (constats des étapes 5 et 8) | OK | Utilisateur | 16/12/2026 |  |  |
| CT-13-023 | Écrans web et back-office (fr et en) | OK | Utilisateur | 16/12/2026 |  |  |
| CT-13-023 | Écrans de l'application Patient (étape 10) | OK | Utilisateur | 16/12/2026 |  | Pile Compose locale, émulateur Android 17 (Debug) |
| CT-13-025 | Jeton rafraîchi, iOS, mesure sur appareil | OK | Utilisateur | 16/12/2026 |  | Constaté le 16/12/2026 hors pas-à-pas : déverrouillage par le code de l'appareil (PIN) OK sur l'émulateur. N° 1 OK le 16/12/2026 (profil affiché sans reconnexion après plus de 5 minutes). N° 3 OK le 16/12/2026, `measure-android.ps1`, Xiaomi M2007J20CG, Android 12 (API 31), 5,5 Go de RAM, APK Release, 5 démarrages à froid : Patient APK 31,7 Mo, démarrage moyen 1 508 ms (1 339 à 2 144), PSS 180,1 Mo ; Pro APK 29,9 Mo, 1 113 ms (1 046 à 1 329), PSS 154,4 Mo ; budgets (40 Mo, 4 s, 200 Mo) respectés. N° 2 OK le 16/12/2026 : `mobile-ios.yml` n° 2 lancé à la main sur `iteration/13_comptes_patients`, vert en 2 min 7 s (Patient et Pro compilés pour le simulateur iOS). L'exécution planifiée n° 1 sur `develop` (14/12/2026) n'avait pas démarré : refus de GitHub pour la facturation du compte, sans lien avec le code |
| CT-13-026 | Partie 1 : déploiement continu | À jouer |  |  |  |  |

## Anomalies

Chaque anomalie est aussi décrite dans la note de réalisation, section « Retours de recette ».

| ANO | CT | Gravité | Description | Statut |
| --- | --- | --- | --- | --- |
| ANO-13-001 | Étape 0 (préparation), bloque tous les cas web patient | Bloquante | Après la connexion d'un nouveau patient, l'accueil de `patient-web` n'offre pas de lien « Terminer mon inscription » ni de menu. Console : `GET https://api.healthy.ci/api/v1/patients/me net::ERR_NAME_NOT_RESOLVED`. Cause : `patient-web` n'enregistrait pas `provideHealthyApi()` ; le client généré gardait l'URL `servers` d'`openapi.yaml` au lieu de la Gateway de `env.js` (même défaut que le back-office à l'itération 12). | Corrigée (test `appConfig (patient-web)` `Given_TheGeneratedApiClient_When_ACallIsMade_Then_ItTargetsTheGatewayWithTheBearerToken`, rouge puis vert) ; redéployée, étape 0 rejouée (OK) |
| ANO-13-002 | CT-13-003, CT-13-009 | Majeure | **Mes consentements** (web et application Patient) : **Accorder** et **Rétablir** enregistrent le consentement en un clic sans montrer le texte en vigueur, et un texte accepté ne peut pas être relu ; le consentement n'est donc pas éclairé au rétablissement. Décision de l'utilisateur (15/12/2026) : corriger web et mobile (lien « Lire le texte », texte montré avec « J'ai lu et j'accepte » avant d'accorder ou de rétablir). | Corrigée : web (Vitest, 6 tests rouges puis verts) redéployé le 15/12/2026, à rejouer avec CT-13-008 et 009 ; mobile (`ConsentsViewModelTests`, 6 tests) vérifié à l'étape 10 le 16/12/2026 (émulateur, pile locale) |
| ANO-13-003 | CT-13-006 (n° 6) | Mineure | Refus de retrait du dernier représentant légal affiché « Conflit avec l'état actuel des données. » au lieu du message traduit de `patient.last_legal_representative`. Cause : pour une opération à réponse `204`, le client généré lit la réponse en texte (`responseType: 'text'`) ; le problem+json arrivait en chaîne JSON et `httpErrorDetail` (`shared`) ne le décodait pas. Touche les cinq opérations à réponse vide (retrait d'un proche, d'un consentement…), web patient et back-office. | Corrigée (`httpErrorDetail` : `Given_AProblemJsonReadAsText_When_Formatted_Then_ItIsParsedAndTheCodeIsTranslated` rouge puis vert) ; `patient-web` et `backoffice` redéployés le 15/12/2026 ; rejouer CT-13-006 n° 6 |
| ANO-13-004 | CT-13-007 (étape 3, n° 10) | Mineure | Numéro sans compte : message bilingue « Élément introuvable. The resource was not found. ». Cause : le code partagé `access.out_of_scope` (404 indistinguable, D3) n'avait pas de traduction ; le client ajoutait alors le `detail` anglais du serveur au message du statut. | Corrigée (traductions fr et en ; `shared-translations.spec.ts` : chaque code d'erreur des comptes patients documenté dans `openapi.yaml` est traduit, rouge puis vert) ; applications web redéployées le 15/12/2026 |
| EVO-13-001 | CT-13-006, CT-13-007 | Évolution | « Ajouter un second responsable » actif alors que le proche a déjà deux responsables (refus seulement après envoi) ; pas de détail consultable d'un proche. Décision de l'utilisateur (15/12/2026) : faire maintenant, web et mobile (responsables de chaque proche dans `listMyDependents`, sans téléphone ; bouton désactivé avec explication ; détail du proche). | Réalisée (contrat `PatientProfile.guardians`, migration `20261215100000_DependentGuardiansFunction`, tests rouges puis verts : Application, intégration croisée, Vitest, mobile) ; déployée et validée le 15/12/2026 (CT-13-006 et 007 OK) ; mobile vérifié à l'étape 10 le 16/12/2026 (émulateur, pile locale) |
| ANO-13-005 | CT-13-013 | Majeure | Back-office, **Support › Comptes patients** : après **Voir la fiche**, le bouton reste actif et chaque clic relit la fiche (appel au serveur et nouvelle ligne `support-view` au journal d'audit) ; aucune manière évidente de lancer une nouvelle recherche. | Corrigée : bouton désactivé pour la fiche affichée (aucun nouvel appel), bouton **Nouvelle recherche** (vide le numéro, les résultats et la fiche, curseur dans le champ) ; tests Vitest par le DOM rouges puis verts ; redéployée le 15/12/2026 ; rejouer CT-13-013 |
| ANO-13-006 | CT-13-013 | Mineure | Bouton **Nouvelle recherche** non traduit après le déploiement. Cause : nginx des trois applications web servait `/i18n/*.json` (sans empreinte) avec `expires 1h` ; le navigateur gardait l'ancienne traduction une heure après chaque déploiement. | Corrigée : `location ^~ /i18n/` avec `Cache-Control: no-cache` (revalidation par ETag) dans les trois `nginx.conf` ; contrôle ajouté au smoke test (rouge sur les trois applications, puis vert) ; redéployées le 15/12/2026 |
| ANO-13-007 | Étape 10 (ANO-13-002 mobile) | Majeure | Application Patient, **Mes consentements** : après un retrait puis un rétablissement, le même consentement apparaît deux fois (en vigueur et retiré, chacun avec son action) ; chaque nouveau cycle ajoute une carte. Cause : une carte par enregistrement de l'historique au lieu d'une par nature (le web n'a pas le défaut). | Corrigée (`ConsentsViewModelTests`, 2 tests rouges puis verts) ; application réinstallée sur l'émulateur le 16/12/2026 ; rejouée le 16/12/2026 (une seule carte par consentement) |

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
