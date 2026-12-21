# SENEYA – Spécifications fonctionnelles : annuaire

- **Statut** : validées le 02/12/2026. Chapeau : [HEALTHY-Specifications-Fonctionnelles.md](HEALTHY-Specifications-Fonctionnelles.md).
- **Services** : Directory (recherche, fiches, référentiels), Patient (favoris), Compliance (catalogue de couverture), Appointment (prochaine disponibilité).

## 1. Périmètre

| Inclus (MVP) | Exclus |
| --- | --- |
| ANN-001 à ANN-018, ANN-020 ; GEO-001 à GEO-004 ; CI-006, CI-008 | ANN-019 avis et BIZ-009 sponsorisation (après avis de l'Ordre, H4 : le contrat prévoit déjà le champ `sponsored`) ; laboratoires, imagerie, pharmacies (phase 3) |

## 2. Règles de gestion

| ID | Règle |
| --- | --- |
| RG-020 | Un professionnel apparaît dans l'annuaire s'il est vérifié, non suspendu, membre actif `practitioner` d'au moins un établissement publié, et a au moins un acte. Un établissement apparaît s'il est publié (RG-013). |
| RG-021 | Tri par défaut : prochaine disponibilité la plus proche, puis distance. Tri alternatif : distance, tarif. Les résultats sponsorisés (quand H4 sera levée) sont au plus 2, en tête, marqués « Sponsorisé », et jamais mêlés au tri. |
| RG-022 | Recherche géographique par commune et quartier, ou autour de la position de l'utilisateur **s'il l'autorise** (rayon par défaut 5 km, de 1 à 50 km). Sans position ni commune : Abidjan entier. |
| RG-023 | La recherche textuelle porte sur le nom, la spécialité et l'établissement ; elle ignore les accents et tolère une faute de frappe légère. |
| RG-024 | Filtres combinables : spécialité, commune, quartier, mode (présentiel, téléconsultation, domicile), sexe du praticien, tarif maximal, CMU acceptée, disponible avant une date. |
| RG-025 | Un tarif s'affiche « à partir de » le tarif d'acte le plus bas ; la fiche détaille chaque acte (durée, tarif, acompte, prise en charge CMU). |
| RG-026 | Le badge « Profil vérifié » (ou « Établissement vérifié ») n'apparaît que pour un profil vérifié par l'exploitant. |
| RG-027 | Les listes sont paginées par 20 ; l'app mobile demande des champs réduits et ne charge les images qu'à la demande (mode « données réduites »). |
| RG-028 | Un patient a au plus 50 favoris ; un favori dont le profil n'est plus publié reste visible, grisé, avec la mention « Indisponible ». |
| RG-029 | Les prestations couvertes par la CMU et les établissements conventionnés proviennent d'un référentiel importé par l'exploitant, daté ; la date de mise à jour est affichée. |

## 3. User stories

### US-020 — Chercher un professionnel par spécialité et par lieu
**En tant que** patient **je veux** chercher « pédiatre » à Yopougon **afin de** trouver un praticien proche.
**Couvre** : ANN-001 à ANN-004, GEO-001, GEO-004 · **Règles** : RG-020, RG-021, RG-022, RG-023, RG-027 · **Politique** : POL-100 · **Contrats** : `searchDirectory`, `listReferentials`
**Critères d'acceptation**
- Étant donné « pediatre » saisi sans accent, quand je cherche, alors les pédiatres sont trouvés.
- Étant donné la commune Yopougon, quand je cherche, alors seuls les résultats de Yopougon apparaissent, triés par prochaine disponibilité.
- Étant donné un professionnel suspendu, quand je cherche, alors il n'apparaît pas.

### US-021 — Chercher autour de moi
**En tant que** patient **je veux** voir les praticiens proches de ma position **afin de** limiter mes déplacements.
**Couvre** : ANN-005, GEO-003 · **Règles** : RG-022 · **Politique** : POL-100 · **Contrats** : `searchDirectory` (`lat`, `lon`, `radiusKm`)
**Critères d'acceptation**
- Étant donné que je refuse la géolocalisation, quand je cherche, alors on me propose de choisir ma commune.
- Étant donné ma position autorisée, quand je cherche, alors chaque résultat indique sa distance.

### US-022 — Filtrer les résultats
**Couvre** : ANN-006 à ANN-010, ANN-008, CI-006 · **Règles** : RG-024 · **Politique** : POL-100 · **Contrats** : `searchDirectory`
**Critères d'acceptation**
- Étant donné les filtres « CMU acceptée » et « tarif maximal 10 000 FCFA », quand je cherche, alors tous les résultats satisfont les deux.
- Étant donné « disponible avant vendredi », quand je cherche, alors chaque résultat a un créneau libre avant vendredi.

### US-023 — Consulter la fiche d'un professionnel
**En tant que** patient **je veux** voir les actes, les tarifs, les lieux et les prochains créneaux **afin de** choisir en confiance.
**Couvre** : ANN-011, ANN-013 à ANN-017 · **Règles** : RG-025, RG-026 · **Politique** : POL-100 · **Contrats** : `getProfessionalPublicProfile`, `listAvailableSlots`
**Critères d'acceptation**
- Étant donné un praticien exerçant dans deux établissements, quand j'ouvre sa fiche, alors je vois les deux lieux avec leurs créneaux.
- Étant donné un acte avec acompte, quand je le consulte, alors le montant de l'acompte est affiché.

### US-024 — Consulter la fiche d'un établissement
**Couvre** : ANN-012, ANN-015, ANN-016 · **Règles** : RG-025, RG-026 · **Politique** : POL-100 · **Contrats** : `getEstablishmentPublicProfile`
**Critères d'acceptation**
- Étant donné une clinique, quand j'ouvre sa fiche, alors je vois ses sites, horaires, point de repère, moyens de paiement et praticiens publiés.

### US-025 — Obtenir l'itinéraire
**Couvre** : ANN-016, RDV-020 · **Politique** : POL-100 · **Contrats** : aucun (lien vers l'application de navigation du téléphone)
**Critères d'acceptation**
- Étant donné un site avec position, quand je touche « Itinéraire », alors l'application de navigation s'ouvre sur le site ; sans position, l'adresse et le point de repère sont copiés.

### US-026 — Partager une fiche
**Couvre** : ANN-020 · **Politique** : POL-100 · **Contrats** : aucun (lien web public de la fiche)
**Critères d'acceptation**
- Étant donné une fiche, quand je la partage par WhatsApp ou SMS, alors le destinataire ouvre la fiche sur le web patient sans compte.

### US-027 — Gérer mes favoris
**Couvre** : ANN-018 · **Règles** : RG-028 · **Politique** : POL-120 · **Contrats** : `listMyFavorites`, `addFavorite`, `removeFavorite`
**Critères d'acceptation**
- Étant donné 50 favoris, quand j'en ajoute un, alors c'est refusé avec un message.
- Étant donné un favori dépublié, quand j'affiche mes favoris, alors il est grisé avec « Indisponible ».

### US-028 — Savoir ce que la CMU couvre et où
**En tant que** patient affilié à la CMU **je veux** savoir quelles prestations sont couvertes et quels établissements sont conventionnés **afin de** limiter mon reste à charge.
**Couvre** : CI-006, CI-008 · **Règles** : RG-029 · **Politique** : POL-100 · **Contrats** : `getCoverageCatalog`, `adminImportCoverageCatalog` (import par l'exploitant, itération 14)
**Critères d'acceptation**
- Étant donné le référentiel importé, quand je le consulte, alors sa date de mise à jour est affichée.

### US-029 — Réservée

## 4. Écrans

| Écran | Interface | Contenu principal | États particuliers |
| --- | --- | --- | --- |
| Recherche | App, web patient | Champ unique, raccourcis de spécialités en pictogrammes légendés, filtres, liste de résultats (composant PractitionerCard) | Aucun résultat : élargir le rayon ou la commune ; hors connexion : derniers résultats en cache, marqués comme tels |
| Fiche professionnel | App, web patient | Identité, badge vérifié, actes et tarifs, lieux, prochains créneaux (SlotPicker), itinéraire, partage, favori | Indisponible (dépublié) |
| Fiche établissement | App, web patient | Sites, horaires, point de repère, praticiens, moyens de paiement | – |
| Couverture CMU | App, web patient | Prestations couvertes, part restant à la charge du patient, établissements conventionnés | Référentiel absent : message d'information |
