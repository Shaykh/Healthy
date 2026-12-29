# Iteration 17 - Fin d'itération (taches 1 a 11) - Revue 1

**Base** : `addd065b` ; périmètre : `git diff addd065b..4bfc4a6a` · **Relecteur** : sous-agent relecteur · **Verdict** : Corrections requises (0 Bloquant, 2 Majeurs, 5 Mineurs)

> Revue réalisée le 29/12/2026 sur la branche `iteration/17_paiement_en_ligne`, avec l'assistance d'une IA : à relire avant décision.
>
> - **Exécuté** : deux tests jetables, hors dépôt, sur les binaires Debug déjà compilés de Payment (aucun fichier source plus récent qu'eux). Ils prouvent REV-17-001 et REV-17-003. Dépôts, transaction et verrou y sont simulés en mémoire ; les gestionnaires, `PaymentSettlement`, le simulateur d'agrégateur et le service de fond sont les vrais.
> - **Non exécuté** : `dotnet build` et `dotnet test` des solutions, tests d'intégration, Docker, WSL, npm, mobile, E2E (poste chargé, consigne de la revue). Les autres points sont déduits du code. **Le run E2E du commit `4bfc4a6a` reste à confirmer** : le dernier connu, antérieur, échouait sur 14 tests (jeton de la fixture expiré).
> - **Références** : `planning/iteration-17-paiement-en-ligne.md` (D1 à D20), `openapi.yaml`, catalogue des événements, spécifications Paiement, `CLAUDE.md`, note de l'itération 17.
> - **Exclus** : code généré, `.Designer.cs`, snapshots EF, documentation de clôture (Task 12, en cours).
> - **Abréviations** : `HP` = `Healthy.Payment/src/Healthy.Payment`, `HA` = `Healthy.Appointment/src/Healthy.Appointment`.

## Synthese

Aucun point bloquant. Montants, plafond de remboursement, second encaissement, signature des notifications, RLS et politiques d'accès sont conformes à la lecture.

Les deux points majeurs touchent le même objectif : aucun paiement encaissé sans rendez-vous ni remboursement. Dans le premier, un client qui se déconnecte au mauvais moment fait classer en échec un paiement encaissé. Dans le second, un événement bloqué en file morte laisse un paiement encaissé sans effet, et la supervision ne le signale pas. Les deux demandent une coïncidence peu fréquente, mais rien ne les rattrape ensuite.

## Points

### REV-17-001 — Un paiement encaissé peut finir en échec si la requête d'initiation est interrompue

**Gravite** : Majeur
**Emplacement** : `HP.Application/Commands/InitiatePayment/InitiatePaymentCommandHandler.cs:91-136` ; `HP.Application/Commands/ReceivePaymentNotification/ReceivePaymentNotificationCommandHandler.cs:36-39` ; `HP.Application/Services/PaymentSettlement.cs:44` et `:82-84`
**Reference** : D7 (un paiement tardif n'est jamais perdu), US-060, critères 2 et 4
**Constat** : après l'accord de l'agrégateur, la réponse est enregistrée avec le jeton d'annulation de la requête HTTP. Si le client se déconnecte à cet instant, la transaction reste `initiated`, sans référence de l'agrégateur ni `redirectUrl`. La notification signée retrouve bien la transaction par la référence marchande, mais sa propre référence n'est pas transmise à `CheckAsync` : l'agrégateur est interrogé sans référence, et le simulateur répond `Unknown`. Après 2 minutes, le paiement passe en `failed` / `provider_error` et n'est plus jamais vérifié.

Résultat du test jetable :

```
after disconnect: Initiated ref=null
signed webhook: ok=True status=Initiated
polling: Failed/ProviderError next=null published=payment.failed refunds=0; aggregator: Succeeded 10000
```

Le client est débité, sans rendez-vous, remboursement ni alerte. Pour une carte, la page de paiement est aussi perdue. Limite : un agrégateur réel qui sait chercher par référence marchande éviterait la perte du statut, pas celle de `redirectUrl`.
**Correction attendue** : (1) enregistrer la réponse de l'agrégateur avec un jeton indépendant de la requête, borné par un délai ; (2) passer la référence de la notification signée à `CheckAsync` et l'utiliser quand la transaction n'en a pas.
**Verification** : deux tests d'abord rouges dans `Healthy.Payment.Application.Tests` : requête annulée juste après `InitiateAsync` → référence et `redirectUrl` enregistrées ; transaction sans référence puis notification signée d'un paiement réussi → `succeeded` et `payment.succeeded` publié.
**Decision** : Corrigé : soumission indépendante de la requête et bornée (30 s), référence de la notification signée utilisée pour la vérification.

### REV-17-002 — Un paiement réussi jamais appliqué au rendez-vous n'apparaît pas en supervision

**Gravite** : Majeur
**Emplacement** : `HP.Infrastructure/Persistence/SupervisionReader.cs:42` et `:88-89` ; `docs/RUNBOOKS.md:795`
**Reference** : objectif de l'itération (aucun encaissement sans rendez-vous ni remboursement), D15, US-069
**Constat** : l'alerte `success_not_applied` exige `UnappliedAt`, posé seulement quand Payment sait déjà que le succès n'est pas applicable (événement `appointment.payment-unapplied`, annulation connue, succès tardif). Si Appointment échoue à traiter `payment.succeeded`, le message part en file morte après trois reprises (environ 2 min 35). Le rendez-vous expire, le client reste débité, le paiement reste `succeeded` et aucune alerte n'est levée. De même, si `appointment.cancelled.v2` part en file morte côté Payment, le remboursement n'est jamais créé et rien ne le signale. Le runbook définit pourtant cette alerte comme « argent encaissé sans rendez-vous et non remboursé ». Déduit du code, non reproduit.
**Correction attendue** : au choix, à trancher par l'utilisateur.
- Complète : Payment consomme la confirmation du rendez-vous, garde la date d'application, et lève l'alerte pour un paiement `succeeded` ni appliqué ni remboursé après un délai fixé (catalogue d'abord). Le cas de l'annulation en file morte demande en plus la surveillance ci-dessous.
- Minimale : alerte d'exploitation sur les files mortes `appointment.payment.*` et `payment.appointment.*`, procédure de rejeu citée sous « Succès non appliqué », et inscription aux conditions avant mise en production.

**Verification** : option complète, test d'intégration : `payment.succeeded` publié sans confirmation → alerte présente dans `listPlatformPayments` une fois le délai passé, absente si la confirmation arrive. Option minimale : message forcé en file morte → alerte reçue, rejeu selon le runbook → rendez-vous confirmé ou remboursement créé.
**Decision** : Corrigé : option complète (confirmation consommée, `AppliedAt`, alerte après 15 minutes) et procédure de rejeu au RUNBOOKS ; l'annulation en file morte reste une limite consignée.

### REV-17-003 — Un délai HTTP dépassé arrête définitivement le rattrapage et les remboursements

**Gravite** : Mineur (latent : le simulateur ne fait pas d'appel HTTP ; à corriger avant tout agrégateur réel)
**Emplacement** : `HP.Infrastructure/Persistence/PaymentMaintenanceHostedService.cs:20` et `:35` ; `HP.Application/Services/PaymentReconciliation.cs:40` ; `HP.Application/Services/RefundFollowUp.cs:50`
**Reference** : D7
**Constat** : `HttpClient` signale un délai dépassé par `TaskCanceledException`, dérivée de `OperationCanceledException`. Les filtres la laissent passer et le service la prend pour l'arrêt de l'hôte : il se termine sans journal jusqu'au redémarrage. Test jetable : `calls=1 task=RanToCompletion`. Par ailleurs, un échec général du rattrapage saute le suivi des remboursements de la même passe (même `try`). `HA.Application/Booking/PaymentHoldExpiryService.cs:48` et `HA.Infrastructure/Persistence/PaymentHoldExpiryHostedService.cs:27` portent le même filtre.
**Correction attendue** : ne laisser passer l'annulation que si `cancellationToken.IsCancellationRequested` ; isoler les deux traitements dans deux blocs `try`.
**Verification** : test où le rattrapage lève `TaskCanceledException` : le suivi des remboursements est appelé et une seconde passe a lieu.
**Decision** : Corrigé : seule l'annulation de l'hôte interrompt, traitements isolés (Payment et Appointment).

### REV-17-004 — L'empreinte d'idempotence permet de retrouver le numéro payeur

**Gravite** : Mineur
**Emplacement** : `Healthy.Shared/src/Healthy.Shared.Web/Idempotency/IdempotencyFilter.cs:150-154`
**Reference** : D13 (numéro conservé masqué seulement)
**Constat** : le SHA-256 non salé du corps, numéro payeur compris, est gardé 24 heures à côté de la réponse, qui contient le rendez-vous, le canal et le numéro masqué. Qui lit Redis peut essayer les numéros possibles et retrouver le bon.
**Correction attendue** : remplacer l'empreinte par un HMAC avec un secret de configuration.
**Verification** : test : même corps et secrets différents → empreintes différentes ; tests d'idempotence existants inchangés et verts.
**Decision** : Corrigé : HMAC-SHA256 avec une clé dérivée du secret de notification.

### REV-17-005 — Montant de remboursement annoncé trop élevé après un remboursement partiel

**Gravite** : Mineur
**Emplacement** : `Healthy.Web/projects/patient-web/src/app/features/appointments/appointment-detail/appointment-detail.component.ts:305-313` ; `Healthy.Mobile/src/Healthy.Mobile.Core/ViewModels/AppointmentDetailViewModel.cs:91`
**Reference** : critère 4, D10, D17
**Constat** : l'écran d'annulation affiche « Vous serez remboursé intégralement » avec le montant payé en ligne, sans déduire un remboursement manuel antérieur. Exemple : 15 000 FCFA payés, 5 000 déjà remboursés ; l'écran annonce 15 000, le remboursement sera de 10 000.
**Correction attendue** : afficher le reste à rembourser à partir du paiement, ou une formule sans montant quand un remboursement partiel existe.
**Verification** : tests du composant web et du ViewModel avec 5 000 déjà remboursés : 15 000 n'est pas annoncé.
**Decision** : Corrigé : reste remboursable annoncé, formule sans montant si le paiement est illisible (web patient et application Patient).

### REV-17-006 — Remboursement d'un succès tardif absent de l'historique des transitions

**Gravite** : Mineur
**Emplacement** : `HP.Domain/PaymentTransaction.cs:161-163`
**Reference** : RG-069, US-069
**Constat** : pour un paiement `failed` encaissé tardivement, `ApplyRefund` sort avant d'écrire au journal, alors qu'un remboursement partiel ordinaire y est écrit. L'historique ne montre donc pas que l'argent a été rendu ; la ligne de remboursement existe bien par ailleurs.
**Correction attendue** : écrire une entrée de journal sans changer le statut.
**Verification** : test du domaine : succès tardif puis remboursement → entrée présente, statut toujours `failed`.
**Decision** : Corrigé : entrée au journal sans changement de statut.

### REV-17-007 — Deux tests existants modifiés sans trace dans la note

**Gravite** : Mineur
**Emplacement** : `docs/realisation/implementation-notes/iteration-17.md` (absents) ; commit `7b08580b`
**Reference** : `CLAUDE.md`, « Façon de travailler », points 4 et 5
**Constat** : `AgendaBrokerRoundTripTests` et `AgendaReadAndAvailabilityTests` changent de jour cible. Les assertions restent équivalentes, mais la justification n'est que dans le message de commit.
**Correction attendue** : ajouter ces deux classes au tableau des tests modifiés de la note, avec le motif.
**Verification** : `grep -n "AgendaBrokerRoundTripTests\|AgendaReadAndAvailabilityTests"` sur la note renvoie les deux lignes.
**Decision** : Corrigé : classes ajoutées au tableau des tests modifiés de la note.

## Points verifies sans remarque

Par lecture du code, sans exécution :

- **Argent** : une seule transaction ouverte et un seul paiement réussi par rendez-vous (index uniques partiels et verrou) ; montant calculé et figé par le serveur ; montant ou référence discordants jamais confirmés ; plafond de remboursement sous verrou ; second encaissement et succès tardif remboursés ; appel à l'agrégateur hors transaction.
- **Rendez-vous** : confirmation, expiration et annulation sérialisées ; reprise d'un créneau expiré sous `slots_no_overlap` ; suspension d'un professionnel, suppression de compte, déplacement et liste d'attente.
- **Sécurité** : signature HMAC en temps constant, fenêtre de 5 minutes, taille limitée ; simulateur et secret par défaut refusés en Production ; double RLS, rôle système en lecture seule, journal en ajout seul ; politiques et `404` hors portée ; aucune donnée sensible trouvée dans les événements, journaux et SMS lus.
- **Contrat** : routes et politiques de paiement, événements conformes aux fiches lues, champs ajoutés à `appointment.cancelled.v2` compatibles avec les anciens messages.
- **Écrans** : clés d'idempotence conservées ou renouvelées selon l'erreur, aucun mode présélectionné, hôte de `redirectUrl` vérifié.
- **Exploitation et CI** : interrupteur et simulateur limités à l'overlay de recette, rôles et secrets déclarés, groupes d'intégration, actions épinglées par SHA.
- **Tests existants** : aucun affaiblissement constaté dans les modifications lues.

**Peu ou pas couvert** : composants du back-office (seul le service est lu), HTML, SCSS et XAML, traductions complètes, jeu `Seed` de paiement en détail, schémas OpenAPI champ par champ, scripts `ci-local`, smoke test et `images.yml`, rendu visuel et téléphone réel.
