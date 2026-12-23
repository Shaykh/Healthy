namespace Healthy.E2E.Tests.Seed;

/// <summary>Praticien fictif du jeu de recette : identité, spécialité et établissement d'exercice.</summary>
/// <param name="Index">Rang (1 à 12) ; fixe l'adresse e-mail et le numéro d'ordre fictifs.</param>
/// <param name="FirstName">Prénom fictif.</param>
/// <param name="LastName">Nom fictif.</param>
/// <param name="Gender"><c>female</c> ou <c>male</c>.</param>
/// <param name="Specialty">Code de spécialité du référentiel.</param>
public sealed record SeedProfessional(int Index, string FirstName, string LastName, string Gender, string Specialty)
{
    /// <summary>Adresse e-mail fictive (domaine réservé à la recette, jamais une adresse réelle).</summary>
    public string Email => $"seed.pro{Index:00}@recette.seneya.local";

    /// <summary>Numéro d'ordre fictif.</summary>
    public string OrderNumber => $"CI-SEED-P{Index:00}";

    /// <summary>Nom affiché dans l'annuaire.</summary>
    public string DisplayName => $"{FirstName} {LastName}";
}

/// <summary>Établissement fictif du jeu de recette, avec un seul site.</summary>
/// <param name="Index">Rang (1 à 6).</param>
/// <param name="Name">Nom.</param>
/// <param name="Kind">Type d'établissement du contrat.</param>
/// <param name="AdminIndex">Praticien qui crée l'établissement (administrateur et praticien).</param>
/// <param name="Commune">Code de commune.</param>
/// <param name="Neighbourhood">Code de quartier (référentiel <c>neighbourhoods</c>).</param>
/// <param name="Latitude">Latitude du site.</param>
/// <param name="Longitude">Longitude du site.</param>
/// <param name="Landmark">Point de repère.</param>
/// <param name="Conventioned">Établissement conventionné du catalogue CMU de recette.</param>
public sealed record SeedEstablishment(
    int Index, string Name, string Kind, int AdminIndex, string Commune, string Neighbourhood, double Latitude, double Longitude, string Landmark, bool Conventioned)
{
    /// <summary>Numéro de téléphone fictif (plan de recette : <c>+22507000002xx</c>).</summary>
    public string Phone => $"+22507000002{Index:00}";

    /// <summary>Identifiant légal fictif.</summary>
    public string LegalId => $"CI-SEED-E{Index:00}";
}

/// <summary>Appartenance de praticien : <paramref name="ProfessionalIndex"/> exerce dans <paramref name="EstablishmentIndex"/> avec un acte.</summary>
/// <param name="ProfessionalIndex">Rang du praticien.</param>
/// <param name="EstablishmentIndex">Rang de l'établissement.</param>
/// <param name="ActLabel">Libellé de l'acte.</param>
/// <param name="FeeXof">Tarif en francs CFA.</param>
/// <param name="DepositXof">Acompte en francs CFA.</param>
/// <param name="CmuCovered">Acte pris en charge par la CMU (affichage informatif).</param>
public sealed record SeedPractice(int ProfessionalIndex, int EstablishmentIndex, string ActLabel, int FeeXof, int DepositXof, bool CmuCovered);

/// <summary>Compte non praticien du jeu de recette (agenda, itération 15, D11) : rôle d'établissement porté dans l'établissement 1 (cabinet de Niangon).</summary>
/// <param name="Key">Clé courte ; fixe l'adresse e-mail.</param>
/// <param name="FirstName">Prénom fictif.</param>
/// <param name="LastName">Nom fictif.</param>
/// <param name="Role">Rôle d'établissement (<c>secretary</c>, <c>reception</c>, <c>establishment_admin</c>, <c>replacement</c>).</param>
public sealed record SeedStaffAccount(string Key, string FirstName, string LastName, string Role)
{
    /// <summary>Adresse e-mail fictive (domaine réservé à la recette).</summary>
    public string Email => $"seed.{Key}@recette.seneya.local";
}

/// <summary>Acte supplémentaire du jeu de recette (durée différente de 30 minutes).</summary>
/// <param name="ProfessionalIndex">Rang du praticien.</param>
/// <param name="EstablishmentIndex">Rang de l'établissement.</param>
/// <param name="Label">Libellé de l'acte.</param>
/// <param name="DurationMinutes">Durée en minutes.</param>
/// <param name="FeeXof">Tarif en francs CFA.</param>
public sealed record SeedExtraAct(int ProfessionalIndex, int EstablishmentIndex, string Label, int DurationMinutes, int FeeXof);

/// <summary>Plage hebdomadaire du jeu de recette (heures locales <c>Africa/Abidjan</c>, sans date de validité).</summary>
/// <param name="ProfessionalIndex">Rang du praticien.</param>
/// <param name="EstablishmentIndex">Rang de l'établissement (le seul site de l'établissement est utilisé).</param>
/// <param name="Weekday">1 = lundi à 7 = dimanche.</param>
/// <param name="StartTime">Début <c>HH:mm</c>.</param>
/// <param name="EndTime">Fin <c>HH:mm</c>.</param>
/// <param name="OnlineBooking">Plage réservable en ligne.</param>
/// <param name="ActLabels">Libellés des actes de la plage, dans l'établissement.</param>
public sealed record SeedRule(int ProfessionalIndex, int EstablishmentIndex, int Weekday, string StartTime, string EndTime, bool OnlineBooking, IReadOnlyList<string> ActLabels);

/// <summary>
/// Jeu de données D13 : 12 praticiens fictifs et 6 établissements sur 4 communes (Yopougon, Cocody, Marcory, Plateau). Praticien 3 exerce dans deux
/// établissements, praticien 12 est suspendu en fin de jeu, l'acte de pédiatrie du cabinet 1 a un acompte, les établissements 1 et 4 sont conventionnés.
/// Toutes les valeurs sont fictives.
/// </summary>
public static class RecetteDataSet
{
    /// <summary>Source affichée du catalogue CMU de recette.</summary>
    public const string CatalogSource = "FICTIF - jeu de recette Seneya, sans valeur officielle (aucune donnée de la CNAM)";

    /// <summary>Les douze praticiens.</summary>
    public static IReadOnlyList<SeedProfessional> Professionals { get; } =
    [
        new(1, "Aya", "Konaté", "female", "pediatrie"),
        new(2, "Yao", "Kouadio", "male", "medecine-generale"),
        new(3, "Fatou", "Traoré", "female", "cardiologie"),
        new(4, "Mariam", "Diallo", "female", "gynecologie-obstetrique"),
        new(5, "Koffi", "Assi", "male", "dermatologie"),
        new(6, "Serge", "Kacou", "male", "medecine-generale"),
        new(7, "Awa", "Coulibaly", "female", "pediatrie"),
        new(8, "Ibrahim", "Bamba", "male", "pediatrie"),
        new(9, "Nadège", "Ahoussou", "female", "ophtalmologie"),
        new(10, "Jean-Marc", "Yapi", "male", "medecine-interne"),
        new(11, "Salif", "Ouattara", "male", "cardiologie"),
        new(12, "Estelle", "Boni", "female", "pediatrie")
    ];

    /// <summary>Rang du praticien suspendu en fin de jeu.</summary>
    public const int SuspendedProfessionalIndex = 12;

    /// <summary>Les six établissements.</summary>
    public static IReadOnlyList<SeedEstablishment> Establishments { get; } =
    [
        new(1, "Cabinet de pédiatrie Niangon", "practice", 1, "yopougon", "yopougon-niangon", 5.3400, -4.0900, "Face à la pharmacie Niangon", true),
        new(2, "Clinique Les Palmiers", "clinic", 2, "yopougon", "yopougon-selmer", 5.3000, -4.0500, "Derrière le marché de Selmer", false),
        new(3, "Cabinet de cardiologie Riviera", "practice", 3, "cocody", "cocody-riviera-2", 5.3600, -3.9800, "Près du carrefour de la Riviera 2", false),
        new(4, "Centre médical Deux Plateaux", "medical_centre", 4, "cocody", "cocody-deux-plateaux", 5.3700, -3.9900, "À côté de la station Deux Plateaux", true),
        new(5, "Polyclinique de Marcory", "clinic", 5, "marcory", "marcory-zone-4", 5.2900, -3.9900, "Zone 4, rue des ateliers", false),
        new(6, "Cabinet du Plateau", "practice", 6, "plateau", "plateau-centre", 5.3200, -4.0200, "Près de la cathédrale", false)
    ];

    /// <summary>Appartenances : chaque praticien exerce dans au moins un établissement ; le praticien 3 dans deux.</summary>
    public static IReadOnlyList<SeedPractice> Practices { get; } =
    [
        new(1, 1, "Consultation de pédiatrie", 15000, 3000, true),
        new(2, 2, "Consultation de médecine générale", 10000, 0, true),
        new(3, 3, "Consultation de cardiologie", 25000, 0, false),
        new(4, 4, "Consultation de gynécologie", 20000, 0, true),
        new(5, 5, "Consultation de dermatologie", 18000, 0, false),
        new(6, 6, "Consultation de médecine générale", 12000, 0, false),
        new(7, 2, "Consultation de pédiatrie", 12000, 0, true),
        new(8, 4, "Consultation de pédiatrie", 15000, 0, true),
        new(9, 5, "Consultation d'ophtalmologie", 20000, 0, false),
        new(10, 6, "Consultation de médecine interne", 15000, 0, false),
        new(11, 5, "Consultation de cardiologie", 22000, 0, false),
        new(12, 1, "Consultation de pédiatrie", 14000, 0, true),
        new(3, 1, "Consultation de cardiologie", 24000, 0, false)
    ];

    /// <summary>Mot indiquant, dans le motif du blocage, qu'il vient du jeu de recette (le jeu le retrouve ainsi : idempotence).</summary>
    public const string BlockReason = "Jeu de recette : blocage (fictif)";

    /// <summary>Comptes non praticiens (D11) : un seul compte par rôle, tous dans l'établissement 1.</summary>
    public static IReadOnlyList<SeedStaffAccount> StaffAccounts { get; } =
    [
        new("secretary", "Mariame", "Sidibé", "secretary"),
        new("reception", "Rosine", "Gnahoré", "reception"),
        new("estadmin", "Lucien", "Brou", "establishment_admin"),
        new("replacement", "Paul", "Zadi", "replacement")
    ];

    /// <summary>Actes de durée différente : le praticien 1 propose 30 minutes (acte d'origine) et 45 minutes.</summary>
    public static IReadOnlyList<SeedExtraAct> ExtraActs { get; } =
    [
        new(1, 1, "Consultation de pédiatrie longue (45 min)", 45, 20000)
    ];

    /// <summary>
    /// Plages (D11) : praticien 3 sur deux établissements, plages adjacentes le lundi (08:00-12:00 puis 12:00-17:00) ; praticien 1 le mercredi avec ses deux actes ;
    /// praticien 7 le jeudi ; praticien 2 le mardi <b>non réservable en ligne</b> ; le praticien 6 n'a <b>aucune</b> plage.
    /// </summary>
    public static IReadOnlyList<SeedRule> Rules { get; } =
    [
        new(3, 3, 1, "08:00", "12:00", true, ["Consultation de cardiologie"]),
        new(3, 1, 1, "12:00", "17:00", true, ["Consultation de cardiologie"]),
        new(1, 1, 3, "08:00", "12:00", true, ["Consultation de pédiatrie", "Consultation de pédiatrie longue (45 min)"]),
        new(7, 2, 4, "09:00", "13:00", true, ["Consultation de pédiatrie"]),
        new(2, 2, 2, "08:00", "12:00", false, ["Consultation de médecine générale"])
    ];

    /// <summary>Rang du praticien sans plage.</summary>
    public const int ProfessionalWithoutRulesIndex = 6;

    /// <summary>Rang du praticien dont la seule plage n'est pas réservable en ligne.</summary>
    public const int OfflineOnlyProfessionalIndex = 2;

    /// <summary>Rang du praticien qui porte le blocage (mercredi, 10:00-11:00, au moins 14 jours après la date d'exécution).</summary>
    public const int BlockedProfessionalIndex = 1;
}
